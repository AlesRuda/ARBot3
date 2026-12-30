using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using ARBot.Common.Logs;
using ARBot.Common.Models;

namespace ARBot.Common.Calibration
{
    /// <summary>
    /// <b>Sberac kalibrace magnetometru.</b> Vzor <c>PerfCollector</c> → <c>PerfMsg</c>: sbira ze
    /// streamu a jednou za interval vyrobi zpravu metodou <see cref="ToLogMessage"/> (konvenci
    /// projektu vlastni konverzi domena, <c>Message</c> zustava pasivni DTO).
    ///
    /// <para><b>Cas z hodin DAT, ne stroje</b> — integrace gyra i kadence prolozeni se ridi
    /// razitky zprav, takze pri prehravani zaznamu a v testech znamena totez jako za behu.
    /// Stejna zasada jako <c>IMissionStatus.Elapsed</c>.</para>
    ///
    /// <para>⚠️ <b>Prolozeni se NEPOCITA pro kazdy vzorek</b> — je to SVD nad matici <c>n×10</c>.
    /// Jednou za <see cref="FitPeriod"/> a jen kdyz od posledne pribyla data.</para>
    ///
    /// <para>Viz doc/plan-vn100-kalibrace.md.</para>
    /// </summary>
    public sealed class MagCalCollector
    {
        /// <summary>Mezera v datech, pres kterou se uz uhlova rychlost neintegruje [s].</summary>
        private const double MaxGapSec = 0.5;

        private readonly MagCalCoverage coverage = new MagCalCoverage();
        private double yaw;
        private DateTime? tPrev;
        private DateTime tNextFit = DateTime.MinValue;
        private int samplesAtLastFit;
        /// <summary>Otoceni od posledniho prijateho vzorku [rad], vektorove (sum se vyrusi).</summary>
        private System.Numerics.Vector3 rotSinceSample;

        public MagCalCollector(double bRefG, TimeSpan? fitPeriod = null)
        {
            if (!(bRefG > 0)) throw new ArgumentOutOfRangeException(nameof(bRefG));
            BRefG = bRefG;
            FitPeriod = fitPeriod ?? TimeSpan.FromSeconds(1);
        }

        /// <summary>Referencni <c>|B|</c> [G] z registru 21.</summary>
        public double BRefG { get; }

        /// <summary>Jak casto se prepocitava prolozeni.</summary>
        public TimeSpan FitPeriod { get; }

        /// <summary>Stav registru 23 pri zacatku mise (dvanact cisel) — jen se nese do zpravy.</summary>
        public string Reg23Before { get; set; }

        public MagCalCoverage Coverage => coverage;

        /// <summary>Posledni uspesne prolozeni; <c>null</c>, dokud soustava neni urcena.</summary>
        public MagCalResult LastResult { get; private set; }

        /// <summary>
        /// Prolozeni <b>samotne koule</b> — jen tvrde zelezo; <c>null</c>, dokud se neurci.
        ///
        /// <para>Ma dvoji ulohu. Za prve <b>diagnostickou</b>: kdyz koule sedi a elipsoida ne,
        /// je pole konzistentni a chybi jen naklon; kdyz nesedi ani koule, menilo se behem
        /// mereni pole a otaceni nepomuze. Za druhe je to <b>pouzitelny vysledek</b>, ktery si
        /// obsluha muze odvezt z pole, kdyz na plnou kalibraci nedoslo.</para>
        /// </summary>
        public MagCalResult HardIronOnly { get; private set; }

        /// <summary>
        /// Podminenost z posledniho pokusu o prolozeni — <b>vyplnena i kdyz se neprolozilo</b>,
        /// protoze prave to je cislo, kterym se obsluze rika, jak daleko od hotova je.
        /// </summary>
        public double LastCondition { get; private set; } = double.PositiveInfinity;

        /// <summary>Poloha robota prave ted (radek mrizky), i kdyz stoji a vzorek se nebere; <c>-1</c> = nezname.</summary>
        public int CurrentRow { get; private set; } = -1;

        /// <summary>Odklon od svislice prave ted [deg], i kdyz robot stoji.</summary>
        public double CurrentTiltDeg { get; private set; } = double.NaN;

        /// <summary>Otoceni nasbirane integraci gyra [rad] — diagnostika.</summary>
        public double IntegratedYawRad => yaw;

        /// <summary>
        /// Je vysledek pouzitelny k zapisu do senzoru? <b>Vsechny</b> podminky zaroven: pokryti
        /// uplne (vcetne naklonu na obe strany), prolozeni urcene, <c>sd(|B|)</c> pod prahem,
        /// pole se behem mereni nemenilo.
        ///
        /// <para>⚠️ <b>Rozptyl sklonu od 10. 9. 2026 branou NENI</b> — rozhodnuti autora nad
        /// zaznamem <c>20260910-170809.rec</c>, kde shodil jinak bezvadnou kalibraci (2,09°
        /// proti prahu 0,5°). Sklon se sklapi surovym akcelerometrem, a ten pri otaceni robotem
        /// rukou meri dynamiku, ne jen gravitaci: rozptyl rostl s odchylkou <c>|acc|</c> od
        /// klidu (1,1° → 4,2°), podlaha v uplnem klidu byla 0,42–0,46° a akcelerometr ma bias
        /// 0,27 m/s² v ose Z. Merilo se tim tedy neco jineho nez magnetometr. Cislo se dal
        /// pocita a nese do zpravy jako <b>diagnostika</b>. Viz doc/decisions.md.</para>
        ///
        /// <para>Shodu prvni a druhe poloviny dat kontroluje <b>offline</b> report — za behu by
        /// to znamenalo tri SVD misto jednoho a je to jen doplnkove kriterium.</para>
        /// </summary>
        public bool Usable
            => LastResult != null
               && coverage.Complete
               && LastResult.Condition <= MagCalThresholds.MaxCondition
               && LastResult.SdMagnitudeG <= MagCalThresholds.MaxSdMagnitudeG
               && !FieldChanged;

        /// <summary>
        /// <b>Menilo se behem mereni pole?</b> Pozna se na tom, ze data nelezi ani na kouli.
        ///
        /// <para>Je to jedina vada, kterou <b>nespravi zadne otaceni</b> — robot musi stat na
        /// jednom miste dal od kovu. Proto ma ve verdiktu prednost pred pokynem k otaceni.</para>
        ///
        /// <para>⚠️ Nerozhoduje se, dokud koule neni urcena: na zacatku sberu (rovina, malo
        /// vzorku) by to bylo tvrzeni z niceho.</para>
        /// </summary>
        public bool FieldChanged
            => HardIronOnly != null
               && HardIronOnly.SdMagnitudeG > MagCalThresholds.MaxSphereSdMagnitudeG;

        /// <summary>
        /// Da se zapsat aspon kalibrace tvrdeho zeleza? <b>Slabsi brana nez</b>
        /// <see cref="Usable"/> — nezada pokryti naklonu ani urcenost elipsoidy, ale porad
        /// zada, aby data lezela na kouli.
        /// </summary>
        public bool CanWriteHardIron => HardIronOnly != null && !FieldChanged;

        /// <summary>
        /// O kolik se po korekci lisi <c>|B|</c> na rovine od naklonenych poloh [G]; <c>NaN</c>, dokud
        /// neni elipsoida nebo oboji. Nenulovy rozdil = pole je jine u zeme nez nad ni, tedy zelezo
        /// pod robotem — a to zadne dalsi otaceni nespravi, jen jine misto.
        /// </summary>
        public double FlatOffsetG { get; private set; } = double.NaN;

        private double RozdilRoviny()
        {
            if (LastResult == null) return double.NaN;
            double rovina = 0, naklon = 0; int nr = 0, nn = 0;
            for (int i = 0; i < coverage.Mag.Count; i++)
            {
                double b = LastResult.Apply(coverage.Mag[i]).Length();
                if (MagCalCoverage.RowOf(coverage.Acc[i], out _) == 0) { rovina += b; nr++; }
                else { naklon += b; nn++; }
            }
            return nr == 0 || nn == 0 ? double.NaN : rovina / nr - naklon / nn;
        }

        /// <summary>Pokyn k dalsi poloze podle <see cref="MagCalCoverage.NextStep"/>.</summary>
        private static string Pokyn(int radek) => radek switch
        {
            0 => "postav robota na rovinu a otoc ho dokola",
            1 => "zvedni PREDEK o 25-30 stupnu a otoc robota dokola",
            2 => "zvedni LEVOU stranu o 25-30 stupnu a otoc robota dokola",
            3 => "zvedni ZAD o 25-30 stupnu a otoc robota dokola",
            _ => "zvedni PRAVOU stranu o 25-30 stupnu a otoc robota dokola",
        };

        /// <summary>
        /// <b>Verdikt pro cloveka</b>: co udelat dal, nebo ze je hotovo.
        ///
        /// <para>Poradi je zamerne — nejdriv <b>pokyn</b> (co chybi v pokryti), pak diagnoza
        /// (podminenost, zbytky). Obsluha stoji u robota a potrebuje vedet, co ma delat.</para>
        ///
        /// <para>⚠️ <b>Kazda vetev musi koncit tim, co ma clovek UDELAT.</b> Puvodne tu byla
        /// veta „podminenost 80 (prah 10000) — otacej dal a pridej naklon", ktera si protirecila
        /// (80 je hluboko pod prahem) a radila jedinou vec, ktera pomoct nemohla. Stalo to
        /// obsluze cely vyjezd 10. 9. 2026: pokryti bylo kompletni, prolozeni presto selhalo
        /// a stranka porad rikala „otacej". Rozliseni prinesla teprve <b>koule</b>
        /// (<see cref="HardIronOnly"/>) — viz doc/plan-vn100-kalibrace.md.</para>
        /// </summary>
        public string Verdict
        {
            get
            {
                if (coverage.Mag.Count < MagCalFit.MinSamples) return "POKRACUJ: " + Pokyn(0) + ".";

                // PRVNI, jeste pred pokrytim: tuhle vadu neopravi zadne otaceni, takze poslat
                // cloveka otacet by byla ztrata casu.
                if (FieldChanged)
                    return string.Format(CultureInfo.InvariantCulture,
                        "ZNOVU: pole se behem mereni menilo (rozptyl {0:F3} G, prah {1:F3})."
                        + " Postav robota na JEDNO misto dal od kovu (auto, plot, armatura)"
                        + " a stiskni Zacit znovu.",
                        HardIronOnly.SdMagnitudeG, MagCalThresholds.MaxSphereSdMagnitudeG);

                string chybi = coverage.MissingText();
                if (chybi.Length > 0)
                    // Jeden pokyn, ne seznam vseho, co chybi; ten zustava v MissingText.
                    return coverage.FilledAzimuthBins < MagCalThresholds.AzimuthBins || coverage.NextStep <= 0
                        ? "POKRACUJ: " + Pokyn(0) + " (" + chybi.Split(';')[0] + ")."
                        : "POKRACUJ: dalsi naklon - " + Pokyn(coverage.NextStep) + ".";

                if (LastResult == null || LastResult.SdMagnitudeG > MagCalThresholds.MaxSdMagnitudeG)
                {
                    // Dokud zbyva poloha, rekne se KTERA. „Podloz vys nebo na dalsi stranu"
                    // nechalo obsluhu 29. 12. 2026 hadat (registr mise-magcal-pokyny).
                    int dalsi = coverage.NextStep;
                    if (dalsi >= 0)
                        return (HardIronOnly != null ? "POKRACUJ: tvrde zelezo zmereno, mekke jeste ne. "
                                                     : "POKRACUJ: jeste to nestaci. ")
                               + "Ted " + Pokyn(dalsi) + ".";

                    // Vsech pet poloh hotovo: dalsi otaceni uz nic neprida, takze rict proc a co ted.
                    string proc = Math.Abs(FlatOffsetG) > MagCalThresholds.MaxRowOffsetG
                        ? string.Format(CultureInfo.InvariantCulture,
                            "pole na rovine je o {0:F0} mG {1} nez v naklonu, takze pod robotem je"
                            + " nejspis zelezo (armatura, kanal, potrubi)",
                            Math.Abs(FlatOffsetG) * 1000, FlatOffsetG < 0 ? "slabsi" : "silnejsi")
                        : LastResult == null
                            ? "z dat nejde urcit tvar pole"
                            : string.Format(CultureInfo.InvariantCulture,
                                "pole neni na tomhle miste stejne (rozptyl {0:F1} mG, prah {1:F0})",
                                LastResult.SdMagnitudeG * 1000, MagCalThresholds.MaxSdMagnitudeG * 1000);
                    return "NEPOUZITELNE: vsechny polohy mas, ale " + proc + ". Dalsi otaceni tady"
                           + " nepomuze: jdi na JINE misto (nejlip trava, par metru od aut, plotu a"
                           + " budov) a stiskni Zacit znovu."
                           + (CanWriteHardIron ? " Nebo zapis aspon tvrde zelezo." : string.Empty);
                }
                // Rozptyl sklonu tu vetev NEMA - od 10. 9. 2026 je jen diagnostika (viz Usable).
                return "HOTOVO";
            }
        }

        /// <summary>
        /// Prida vzorek. Vraci <c>true</c>, kdyz se prave prepocitalo prolozeni — tedy kdy ma
        /// smysl poslat zpravu.
        /// </summary>
        public bool Add(IMUState imu)
        {
            if (imu == null) return false;

            // ⚠️ V robotu je IMU vic a T265 posila RELATIVNI yaw. Michat dve ruzne nuly by dalo
            // nesmysl - stejny duvod jako ve Vn100Report.
            if (!imu.HasAbsoluteHeading) return false;

            var pole = imu.MagnetometerRaw ?? imu.Magnetometer;
            if (pole == null || imu.Acceleration == null || imu.AngularVelocity == null) return false;

            bool beru = true;   // prvni vzorek a prvni po mezere se berou vzdy
            if (tPrev.HasValue)
            {
                double dt = (imu.TimeStamp - tPrev.Value).TotalSeconds;
                // Mezera v datech: integrace by pres ni nasbirala otoceni, ktere se nestalo.
                if (dt > 0 && dt < MaxGapSec)
                {
                    yaw += imu.AngularVelocity.Value.Z * dt;
                    rotSinceSample += imu.AngularVelocity.Value * (float)dt;
                    // Robot stoji: tentyz bod by jen pridal vahu, viz MinSampleRotationDeg.
                    beru = rotSinceSample.Length() >= MagCalThresholds.MinSampleRotationDeg * Math.PI / 180.0;
                }
            }
            tPrev = imu.TimeStamp;
            CurrentRow = MagCalCoverage.RowOf(imu.Acceleration.Value, out double odklon);
            CurrentTiltDeg = odklon;

            if (beru)
            {
                coverage.Add(yaw, pole.Value, imu.Acceleration.Value);
                rotSinceSample = default;
            }

            if (imu.TimeStamp < tNextFit) return false;
            tNextFit = imu.TimeStamp + FitPeriod;

            // Stojici robot prolozeni nezmeni, ale zprava jde dal - stranka ukazuje zivy naklon,
            // a hned po startu pokyn, co delat (jinak by do prvniho otoceni byla prazdna).
            if (coverage.Mag.Count < MagCalFit.MinSamples || coverage.Mag.Count == samplesAtLastFit) return true;
            samplesAtLastFit = coverage.Mag.Count;
            try
            {
                bool ok = MagCalFit.TryFit(coverage.Mag, BRefG, out var r, out double cond,
                                           coverage.Acc);
                LastCondition = cond;
                LastResult = ok ? r : null;

                // Koule se proklada VZDY, ne jen kdyz elipsoida selze: jeji zbytek je to,
                // cim se pozna menici se pole, a to je vada i tehdy, kdyz elipsoida vyjde.
                HardIronOnly = MagCalFit.TryFitSphere(coverage.Mag, BRefG, out var koule, out _,
                                                      coverage.Acc)
                    ? koule : null;
                FlatOffsetG = RozdilRoviny();
                return true;
            }
            catch (ArgumentException ex)
            {
                // Diagnostika do Trace, ne Debug: v Release na zarizeni by po poruse nezustala
                // zadna stopa (pravidlo projektu).
                Trace.WriteLine("MagCal: prolozeni selhalo - " + ex.Message);
                return false;
            }
        }

        /// <inheritdoc cref="MagCalMsg"/>
        public MagCalMsg ToLogMessage() => new MagCalMsg
        {
            Condition = LastResult?.Condition ?? LastCondition,
            SdMagnitudeG = LastResult?.SdMagnitudeG ?? 0,
            SdInclinationDeg = LastResult?.SdInclinationDeg ?? double.NaN,
            Vnwrg23 = LastResult?.ToVnwrg23() ?? string.Empty,
            Verdict = Verdict,
            MissingText = coverage.MissingText(),
            FilledAzimuthBins = coverage.FilledAzimuthBins,
            TiltGroups = coverage.TiltGroups,
            TiltedGroups = coverage.TiltedGroups,
            HasOppositeTilts = coverage.HasOppositeTilts,
            Samples = coverage.Mag.Count,
            Grid = coverage.Grid().Select(r => r.Counts).ToArray(),
            CurrentRow = CurrentRow,
            CurrentAzimuthBin = coverage.CurrentAzimuthBin,
            CurrentTiltDeg = CurrentTiltDeg,
            SphereSdMagnitudeG = HardIronOnly?.SdMagnitudeG ?? double.NaN,
            SphereVnwrg23 = HardIronOnly?.ToVnwrg23() ?? string.Empty,
            CanWriteHardIron = CanWriteHardIron,
            BRefG = BRefG,
            Reg23Before = Reg23Before ?? string.Empty,
            TimeStamp = tPrev ?? default,
        };
    }
}
