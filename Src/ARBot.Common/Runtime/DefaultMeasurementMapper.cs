using System;
using System.Collections.Generic;
using ARBot.Common.Coordinates;
using ARBot.Common.Devices;
using ARBot.Common.Fusion;
using ARBot.Common.Logs;
using ARBot.Common.Models;

namespace ARBot.Common.Runtime
{
    /// <summary>
    /// Vychozi prevod senzor -&gt; <see cref="IMeasurement"/> pro fuzni jadro.
    /// <list type="bullet">
    /// <item><see cref="IMUState"/> -&gt; kurz (<see cref="HeadingMeasurement"/>) + uhlova rychlost.</item>
    /// <item><see cref="GPSState"/> -&gt; poloha (<see cref="PositionMeasurement"/>) v lokalni ENU rovine,
    ///       volitelne rychlost.</item>
    /// <item><see cref="IMotorState"/> (odometrie) -&gt; dopredna rychlost <c>v</c> a uhlova rychlost
    ///       <c>omega</c> z rychlosti kol.</item>
    /// </list>
    /// Kamera se doplni pozdeji. Viz doc/ekf-fusion.md a doc/global-navigation-runtime.md.
    /// </summary>
    public sealed class DefaultMeasurementMapper : IMeasurementMapper
    {
        private readonly FusionConfig cfg;

        /// <summary>
        /// Fuze, ktere se hlasi inicializace polohy z prvniho pouzitelneho fixu; <c>null</c> =
        /// prevod jen na merenia (poloha se pak inicializuje jinde, typicky misi).
        /// </summary>
        private readonly AsyncFusionEngine engine;

        /// <summary>
        /// Razitko posledniho vydaneho <c>IMU/heading</c> (skrceni podle
        /// <see cref="FusionConfig.CompassHeadingMinPeriodSec"/>); <c>default</c> = jeste zadne.
        ///
        /// <para>Stav bez zamku je v poradku: <see cref="ToMeasurements"/> vola
        /// <c>FusionProcessor.Consume</c>, a to je <b>jedno konzumni vlakno</b> stupne.</para>
        /// </summary>
        private DateTime posledniKurz;

        /// <summary>
        /// Rozlozeni stavu fuze, do ktere merenia jdou — z modelu enginu, bez enginu z konfigurace
        /// (tataz cista funkce, kterou si ho spocte model). Rika, jestli gyro meri <c>ω + b_g</c>.
        /// </summary>
        private readonly StateLayout layout;

        // --- detekce klidu (Odo/still, FusionConfig.StillRateStd) ---
        // Stav bez zamku ze stejneho duvodu jako posledniKurz (jedno konzumni vlakno).

        /// <summary>Posledni vzorky osy Z gyra (cas, rad/s) za <see cref="FusionConfig.StillGyroWindowSec"/>.</summary>
        private readonly Queue<(DateTime T, double W)> gyroOkno = new Queue<(DateTime, double)>();
        private double gyroOknoSoucet;
        private DateTime gyroPosledni;
        /// <summary>Od kdy stoji obe kola; <c>default</c> = ted se toci.</summary>
        private DateTime kolaStojiOd;
        /// <summary>Cas posledniho vzorku kol (klid v case gyra se bere jen z cerstveho).</summary>
        private DateTime kolaPosledni;

        // --- faze 5: naklon a kurz z pole (doc/plan-ekf-faze5-naklony.md) ---
        // Zakladaji se jen s ekftilt= nebo imuheadingsrc=field; ve vychozi konfiguraci zustanou null
        // a proud merenii je tentyz jako do 25. 11. 2026. Stav bez zamku (jedno konzumni vlakno).

        /// <summary>Svislice z akcelerometru s odectenou dynamikou z kol.</summary>
        private AccelTiltWindow accTilt;
        /// <summary>Pole magnetometru za okno s branami.</summary>
        private FieldWindow pole;
        /// <summary>Komplementarni filtr svislice pro kurz z pole BEZ naklonu ve stavu.</summary>
        private TiltObserver svislice;
        /// <summary>Posledni platny odecet svislice z akcelerometru (linearizace kurzu z pole).</summary>
        private TiltSample posledniSvislice;
        /// <summary>Razitko posledniho <c>IMU/tilt</c> (skrceni <see cref="FusionConfig.TiltMeasMinPeriodSec"/>).</summary>
        private DateTime posledniNaklon;
        /// <summary>Hlaseni, proc se kurz z pole nevydal (skrcene, Trace).</summary>
        private readonly Diagnostics.PoruchaHlasic hlasicPole = new Diagnostics.PoruchaHlasic(TimeSpan.FromSeconds(10));
        /// <summary>Hlaseni, ze kurz z pole nema svislici nebo je vypnuty (skrcene, Trace; zvlast, aby ho nepremazaly brany pole).</summary>
        private readonly Diagnostics.PoruchaHlasic hlasicSvislice = new Diagnostics.PoruchaHlasic(TimeSpan.FromSeconds(10));
        /// <summary>Blokace kurzu z pole podle <see cref="MagCalMsg"/> ze zaznamu (prehravani); <c>null</c> = neblokuje.</summary>
        private string magcalBlok;

        /// <summary>
        /// Proc se kurz z pole (<c>imuheadingsrc=field</c>) nema vydavat; <c>null</c> = vydava se.
        /// Nastavuje runtime pri <c>mission=magcal</c>: mise vymaze registr 23 a pole je pak
        /// nekompenzovane. Pevna brana |B| to sama nezastavi — |e + b| se s orientaci meni a pasmo
        /// ±10 % protina (na magcal zaznamu 20260910-170809 propoustela ~55 % vzorku, revize faze 5b
        /// 25. 11. 2026). Pri prehravani tutez blokaci nastavi <see cref="MagCalMsg"/> ve fazi sberu.
        /// Cte se z konzumniho vlakna fuze; nastavuje se pred startem stupne.
        /// </summary>
        public string FieldHeadingBlockedReason { get; set; }

        /// <summary>
        /// Hlidac a pojistka biasu kompasu (<see cref="Diagnostics.CompassBiasGuard"/>): pred kazdym
        /// kurzem z kompasu zkontroluje alarm nad stavem fuze a s
        /// <see cref="FusionConfig.CompassBiasAlarmDrop"/> pri alarmu kurz nevyda. <c>null</c>, kdyz stav
        /// bias kompasu nema nebo mapper nema engine (neni z ceho cist stav). Stranka nahledu z nej cte
        /// <see cref="Diagnostics.CompassBiasGuard.Read"/>.
        /// </summary>
        public Diagnostics.CompassBiasGuard CompassBiasGuard { get; }

        /// <param name="config">Konfigurace fuze (sigma merenia, <see cref="FusionConfig.GeoReference"/>).</param>
        /// <param name="engine">
        /// Volitelne fuzni jadro. Je-li zadane, mapper zaridi <b>fallback inicializaci polohy</b>
        /// z prvniho pouzitelneho GPS fixu (<see cref="AsyncFusionEngine.InitializePosition"/>) -
        /// pro rezimy bez mise (rucni jizda, ladeni, cil klikem v mape). Je to zamerne HLOUPEJSI
        /// varianta nez misni: neprumeruje a nepamatuje si depo, jen aby robot vedel, kde je.
        /// Viz doc/global-navigation-runtime.md.
        /// </param>
        public DefaultMeasurementMapper(FusionConfig config = null, AsyncFusionEngine engine = null)
        {
            cfg = config ?? new FusionConfig();
            this.engine = engine;
            layout = engine?.Model.Layout ?? StateLayout.From(cfg);
            if (layout.CompassBias >= 0 && engine != null)
                CompassBiasGuard = new Diagnostics.CompassBiasGuard(cfg.CompassBiasAlarmDrop);
        }

        /// <summary>
        /// Nepustit kurz z kompasu v case <paramref name="t"/>? Rozhoduje <see cref="CompassBiasGuard"/>
        /// nad stavem fuze v case mereni; bez hlidace vzdy <c>false</c>. Vola se az po skrceni
        /// (<see cref="VydatKurz"/>), takze stav se cte nejvys tou kadenci.
        /// </summary>
        private bool KompasVyrazen(DateTime t) => CompassBiasGuard != null && CompassBiasGuard.ShouldDrop(t, engine.GetStateAt);

        /// <inheritdoc/>
        public IEnumerable<IMeasurement> ToMeasurements(Message msg)
        {
            switch (msg)
            {
                case IMUState imu when !imu.HasAbsoluteHeading:
                    // RELATIVNI zdroj kurzu (T265: nema magnetometr, yaw je o neznamou konstantu
                    // vedle). Zpracovava se jinak - viz FromRelativeImu.
                    foreach (var m in FromRelativeImu(imu))
                        yield return m;
                    break;

                case IMUState imu:
                {
                    // Faze 5: svislice z akcelerometru a pole se vedou, jen kdyz je nekdo potrebuje.
                    bool naklonVeStavu = layout.HasTilt;
                    bool kurzZPole = cfg.CompassHeadingSource == ImuHeadingSource.Field;
                    TiltSample acc = default;
                    if ((naklonVeStavu || kurzZPole) && imu.Acceleration.HasValue && imu.AngularVelocity.HasValue)
                    {
                        accTilt ??= new AccelTiltWindow(cfg.FieldAccWindowSec, cfg.FieldAccGate, cfg.FieldDynAccMax,
                                                        cfg.FieldWheelWindowSec, cfg.FieldDynComp);
                        acc = accTilt.Add(imu.TimeStamp, imu.Acceleration.Value, imu.AngularVelocity.Value);
                        if (acc.Valid) posledniSvislice = acc;
                        if (kurzZPole && !naklonVeStavu)
                        {
                            svislice ??= new TiltObserver(cfg.FieldTiltKp, cfg.FieldTiltKi);
                            svislice.Step(imu.TimeStamp, imu.AngularVelocity.Value, acc);
                        }
                    }
                    if (kurzZPole && imu.Magnetometer.HasValue)
                    {
                        pole ??= new FieldWindow(cfg.FieldAccWindowSec, cfg.FieldBRefG, cfg.FieldBRefTol,
                                                 cfg.FieldBShortTol, cfg.FieldDipTolRad);
                        // Gyro z (kompenzovane) do okna kvuli zpozdeni prumeru v zatacce (FieldWindow.PhaseLag).
                        pole.Add(imu.TimeStamp, imu.Magnetometer.Value,
                                 imu.AngularVelocity.HasValue ? imu.AngularVelocity.Value.Z : double.NaN);
                    }

                    if (kurzZPole)
                    {
                        // Kurz z magnetometru MISTO yaw VN100 (zdroj je vzdy jen jeden - oba stoji
                        // na temz magnetometru). Tataz kadence a podlaha jako VN yaw i tataz pojistka
                        // biasu kompasu (kurz z pole nese b_c stejne).
                        if (VydatKurz(imu.TimeStamp) && !KompasVyrazen(imu.TimeStamp))
                        {
                            var fh = KurzZPole(imu.TimeStamp);
                            if (fh != null) yield return fh;
                        }
                    }
                    // Kurz z absolutni atitude (ENU): yaw = matematicka orientace.
                    else if (imu.Rotation.HasValue)
                    {
                        var ypr = imu.YPR();
                        // Pojistka biasu kompasu (CompassBiasGuard): pri alarmu kurz nejde do fuze.
                        if (ypr != null && VydatKurz(imu.TimeStamp) && !KompasVyrazen(imu.TimeStamp))
                        {
                            // S biasem kompasu ve stavu meri theta + b_c (FusionConfig.CompassBiasState);
                            // jen tohle merenie - GPS kurz a koridor jsou to, z ceho se b_c pozna.
                            var kurz = new HeadingMeasurement(ypr.Yaw, HeadingStd(imu),
                                                              imu.TimeStamp, "IMU/heading", layout.CompassBias);
                            if (cfg.CompassHeadingGate > 0)
                            {
                                kurz.GateThreshold = cfg.CompassHeadingGate;
                                kurz.GateMode = GateMode.Soft;
                            }
                            yield return kurz;
                        }
                    }

                    // Naklon ve stavu (faze 5b): smer tize z akcelerometru, nejvys 10 Hz.
                    if (naklonVeStavu && acc.Valid && VydatNaklon(imu.TimeStamp))
                    {
                        var tm = new TiltMeasurement(layout, acc.Pitch, acc.Roll, cfg.TiltAccStdFloor, imu.TimeStamp);
                        if (cfg.TiltMeasGate > 0) { tm.GateThreshold = cfg.TiltMeasGate; tm.GateMode = GateMode.Soft; }
                        yield return tm;
                    }
                    // Uhlova rychlost (yaw rate) z gyroskopu (slozka Z v BODY framu). S biasem gyra
                    // ve stavu meri omega + b_g (FusionConfig.GyroBiasState); bez nej layout.GyroBias = -1.
                    if (imu.AngularVelocity.HasValue)
                    {
                        PridejGyro(imu.TimeStamp, imu.AngularVelocity.Value.Z);
                        bool klid = JeKlid(imu.TimeStamp);
                        // V klidu jde PRED gyrem "omega = 0" v temze case. Bez nej by se bias neucil:
                        // omega je nahodna prochazka se SigmaAngAccel 2 rad/s^2, za 5 ms od posledniho
                        // merenia kol naroste jeji nejistota na ~0,14 rad/s a cteni gyra pak skonci
                        // v omega, ne v biasu (zisk biasu ~5e-5 na vzorek). V temze case je omega
                        // pripnuta na nulu a to, co gyro ukaze, je bias.
                        if (klid) yield return Klid(imu.TimeStamp);
                        // Syrove gyro (FusionConfig.GyroUseRaw, zatim jen A/B) meri jen merenie;
                        // klid se pozna z kompenzovaneho - syrove ma offset tisice °/h.
                        double w = cfg.GyroUseRaw && imu.AngularVelocityRaw.HasValue
                                   ? imu.AngularVelocityRaw.Value.Z : imu.AngularVelocity.Value.Z;
                        var gyro = ScalarStateMeasurement.AngularRate(
                            w, klid ? cfg.StillGyroStd : cfg.GyroRateStd,
                            imu.TimeStamp, "IMU/gyro", layout.GyroBias);
                        // V klidu i gyro s tvrdou branou: kdyz se robot zacne otacet (rukou, kola
                        // stoji), prumer gyra prepne klid az po par vzorcich a do te doby je omega
                        // pripnuta na nulu - cele cteni gyra (0,35 rad/s pri 20 °/s) by spadlo
                        // do biasu, kazdy vzorek az o ~0,005 rad/s. Odlehle cteni se zahodi.
                        if (klid) { gyro.GateThreshold = cfg.StillGate; gyro.GateMode = GateMode.Reject; }
                        if (!naklonVeStavu)
                        {
                            yield return gyro;
                        }
                        else
                        {
                            // S naklonem ve stavu meri gyro i osy x, y (rychlostni stavy naklonu). Za jizdy
                            // jedno 3-D merenie = jeden uzel okna; v klidu zustane osa z samostatne s tvrdou
                            // branou klidu (beze zmeny) a osy x, y jdou vedle ni.
                            var wv = cfg.GyroUseRaw && imu.AngularVelocityRaw.HasValue
                                     ? imu.AngularVelocityRaw.Value : imu.AngularVelocity.Value;
                            if (klid)
                            {
                                yield return gyro;
                                yield return new GyroRateMeasurement(layout, wv.X, wv.Y, null, cfg.TiltGyroXyStd, cfg.GyroRateStd, imu.TimeStamp);
                            }
                            else
                            {
                                yield return new GyroRateMeasurement(layout, wv.X, wv.Y, w, cfg.TiltGyroXyStd, cfg.GyroRateStd, imu.TimeStamp);
                            }
                        }
                    }
                    break;
                }

                case GPSState gps:
                    foreach (var m in FromGps(gps))
                        yield return m;
                    break;

                // Odometrie. IMotorState NENI SensorStateBase (je to rozhrani), takze se matchuje
                // az za GPSState/IMUState - MotorStateBase prochazi timto pripadem.
                case IMotorState odo:
                    foreach (var m in FromOdometry(odo, msg))
                        yield return m;
                    break;

                // Prehravani zaznamu mise magcal: ve fazi sberu je registr 23 vymazany (viz
                // FieldHeadingBlockedReason). Merenia z teto zpravy nejsou.
                case MagCalMsg mc:
                    magcalBlok = mc.Phase == (int)Missions.MagCalPhase.Collecting || mc.Phase == (int)Missions.MagCalPhase.Ready
                                 ? "probiha mise magcal (registr 23 vymazany, pole nekompenzovane)" : null;
                    break;
            }
        }

        /// <summary>
        /// <b>Ma se z tohohle vzorku vydat absolutni kurz?</b> Skrceni na
        /// <see cref="FusionConfig.CompassHeadingMinPeriodSec"/>; 0 = kazdy vzorek.
        ///
        /// <para><b>Proc se skrti.</b> Filtr bere merenia jako nezavisla, ale chyba kompasu je
        /// <b>bias</b> — pres cely beh temer konstantni. Sto odectu teze konstanty za sekundu nese
        /// informaci JEDNOHO, takze filtr si ji nascital stokrat a kompas tim prehlasil vsechno
        /// ostatni. Tataz past a tataz lecba jako <c>MinPeriod</c> u korelace s mapou.</para>
        ///
        /// <para><b>Bere se POSLEDNI vzorek, ne prumer intervalu.</b> Prumerovani by srazilo bily
        /// sum (0,059 stupne), ale bias ne — a ten je o dva rady vetsi, takze by to byla prace
        /// zadarmo.</para>
        ///
        /// <para>⚠️ <b>Gyro se NESKRTI.</b> <c>IMU/gyro</c> jde dal v plne kadenci; jeho chyba je
        /// prevazne bila, takze u nej predpoklad nezavislosti zhruba plati. Kurz mezi odecty
        /// kompasu proto drzi gyro, ne odometrie.</para>
        ///
        /// <para><b>Skok casu vzad</b> (seek pri prehravani, novy zaznam) skrceni RESETUJE — jinak
        /// by se po skoku dozadu prestal kurz vydavat, dokud se cas nedotahne zpatky.</para>
        /// </summary>
        private bool VydatKurz(DateTime t)
        {
            double perioda = cfg.CompassHeadingMinPeriodSec;
            if (!(perioda > 0)) return true;
            if (posledniKurz == default || t < posledniKurz)
            {
                posledniKurz = t;
                return true;
            }
            if ((t - posledniKurz).TotalSeconds + 1e-9 < perioda) return false;
            posledniKurz = t;
            return true;
        }

        /// <summary>Ma se z tohohle vzorku vydat <c>IMU/tilt</c>? Skrceni na <see cref="FusionConfig.TiltMeasMinPeriodSec"/>.</summary>
        private bool VydatNaklon(DateTime t)
        {
            double perioda = cfg.TiltMeasMinPeriodSec;
            if (!(perioda > 0)) return true;
            if (posledniNaklon == default || t < posledniNaklon) { posledniNaklon = t; return true; }
            if ((t - posledniNaklon).TotalSeconds + 1e-9 < perioda) return false;
            posledniNaklon = t;
            return true;
        }

        /// <summary>
        /// <b>Kurz z magnetometru</b> (faze 5, <c>imuheadingsrc=field</c>): pole za okno se svislici
        /// linearizace — s naklonem ve stavu posledni platna svislice z akcelerometru (merenie je pak
        /// implicitni a naklon bere ze stavu), bez nej komplementarni filtr <see cref="TiltObserver"/>.
        /// Nevyda nic, kdyz pole neprojde branou (<see cref="FieldWindow.Gate"/>); duvod jde skrcene do
        /// Trace. Na yaw VN100 se pri zavrene brane neprepina — ma jinou konstantu a vznikly by skoky;
        /// kurz mezitim drzi gyro.
        ///
        /// <para>⚠️ Mise <c>magcal</c> vymaze registr 23 (pole je pak nekompenzovane). Pevna brana |B|
        /// to NEZASTAVI: puvodni zduvodneni „tvrde zelezo ~0,28 G posune |B| daleko mimo ±10 %“ bralo
        /// bias vadneho exportu z ARBot2, ne zelezo robotu (0,12 G podle kalibrace z 11. 9. 2026),
        /// a |e + b| pasmo s orientaci protina (magcal zaznam 20260910-170809: brana zavrena jen ve
        /// 44,8 % vzorku). Vypina se proto vyslovne, <see cref="FieldHeadingBlockedReason"/>.</para>
        ///
        /// <para>Bez kurzu z pole je zdroj absolutniho kurzu z IMU prazdny (yaw VN100 se nepouzije),
        /// proto kazdy duvod, proc se nevydal, jde skrcene do Trace (CLAUDE.md: proc neco nejede).</para>
        /// </summary>
        private FieldHeadingMeasurement KurzZPole(DateTime t)
        {
            string blok = FieldHeadingBlockedReason ?? magcalBlok;
            if (blok != null)
            {
                hlasicSvislice.Hlas("blok", "Fuze: kurz z pole se nevydava - " + blok + ".");
                return null;
            }
            if (pole == null)
            {
                hlasicSvislice.Hlas("bez pole", "Fuze: kurz z pole se nevydava - IMU neposila magnetometr.");
                return null;
            }
            double ux, uy, uz, p0, r0;
            string accDuvod = accTilt == null ? "IMU neposila akcelerometr nebo gyro" : accTilt.Last.Reason ?? "-";
            // Robot nakloneny nad 60° (na boku, nesen): kurz z pole ani linearizace tam nedava smysl.
            // Bere se okamzita svislice okna (i neplatna), ne posledni platna.
            if (accTilt != null && accTilt.Last.Count > 0 && accTilt.Last.Uz < AccelTiltWindow.MinUpZ)
            {
                hlasicSvislice.Hlas("naklon", "Fuze: kurz z pole se nevydava - svislice z akcelerometru nad 60° od osy z.");
                return null;
            }
            if (layout.HasTilt)
            {
                if (posledniSvislice.T == default)
                {
                    hlasicSvislice.Hlas("nenabehla|" + accDuvod, "Fuze: kurz z pole se nevydava - svislice z akcelerometru jeste neprosla branou ("
                                                     + accDuvod + ").");
                    return null;
                }
                ux = posledniSvislice.Ux; uy = posledniSvislice.Uy; uz = posledniSvislice.Uz;
                p0 = posledniSvislice.Pitch; r0 = posledniSvislice.Roll;
            }
            else
            {
                if (svislice == null || !svislice.Initialized)
                {
                    hlasicSvislice.Hlas("nenabehla|" + accDuvod, "Fuze: kurz z pole se nevydava - filtr svislice nenabehl (akcelerometr: "
                                                     + accDuvod + ").");
                    return null;
                }
                double stari = (t - svislice.LastCorrection).TotalSeconds;
                if (cfg.FieldTiltMaxAgeSec > 0 && stari > cfg.FieldTiltMaxAgeSec)
                {
                    hlasicSvislice.Hlas("stara", string.Format(System.Globalization.CultureInfo.InvariantCulture,
                        "Fuze: kurz z pole se nevydava - svislice {0:F0} s bez korekce z akcelerometru (posledni duvod: {1}).", stari, accDuvod));
                    return null;
                }
                if (svislice.Uz < AccelTiltWindow.MinUpZ)
                {
                    hlasicSvislice.Hlas("naklon", "Fuze: kurz z pole se nevydava - naklon nad 60°.");
                    return null;
                }
                ux = svislice.Ux; uy = svislice.Uy; uz = svislice.Uz;
                p0 = svislice.Pitch; r0 = svislice.Roll;
            }
            string duvod = pole.Gate(t, ux, uy, uz, out double bn, out _);
            if (duvod != null)
            {
                hlasicPole.Hlas(duvod, string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "Fuze: kurz z pole se nepouziva - {0} (|B| {1:F3} G, reference {2:F3} G).", duvod, bn, cfg.FieldBRefG));
                return null;
            }
            var (mx, my, mz) = pole.Mean;
            double vlastni = cfg.FieldHeadingOwnStd, podlaha = cfg.CompassHeadingStdFloor;
            double std = podlaha > 0 ? Math.Sqrt(vlastni * vlastni + podlaha * podlaha) : vlastni;
            var m = new FieldHeadingMeasurement(layout, mx, my, mz, p0, r0, cfg.FieldHeadingOffsetRad, std, t, pole.PhaseLag);
            if (cfg.CompassHeadingGate > 0) { m.GateThreshold = cfg.CompassHeadingGate; m.GateMode = GateMode.Soft; }
            return m;
        }

        /// <summary>
        /// Sigma mereni <c>IMU/heading</c> [rad]: co hlasi senzor, <b>slozene kvadraticky
        /// s podlahou</b> <see cref="FusionConfig.CompassHeadingStdFloor"/>.
        ///
        /// <para>⚠️ <b>Tohle je to misto, kde si fuze rikala o slepou duveru.</b> Brala
        /// <c>YprU</c> primo, a VN100 hlasi 0,06 stupne, zatimco jeho skutecna chyba proti GPS je
        /// 3-5 stupnu (zmereno 12. 9. 2026) — tedy ~60-90x vic. Duvod neni vada senzoru: YprU
        /// popisuje jeho kratkodoby sum, ne bias vuci severu, a o tom senzor vedet nemuze.</para>
        ///
        /// <para><b>Kvadraticky, ne maximem:</b> kdyz <c>YprU</c> vyskoci, sigma ma rust dal.
        /// Podlaha 0 vraci stare chovani (pro A/B). Viz doc/ekf-fusion.md
        /// a doc/imu-and-frames.md.</para>
        /// </summary>
        private double HeadingStd(IMUState imu)
        {
            double vlastni = imu.OrientationUncertainty?.X ?? cfg.CompassHeadingStd;
            double podlaha = cfg.CompassHeadingStdFloor;
            if (!(podlaha > 0)) return vlastni;
            return Math.Sqrt(vlastni * vlastni + podlaha * podlaha);
        }

        /// <summary>
        /// Merenia z IMU, ktere <b>nema absolutni kurz</b> (dnes T265 / VIO): jeho yaw je
        /// o <b>neznamou konstantu</b> vedle severu, takze jako kurz se poslat NESMI — fuze by si
        /// tim vnutila libovolne otoceny svet.
        ///
        /// <para><b>Co se z nej tedy vezme:</b> jeho ZMENA. V rozdilu dvou odectu yaw se ta neznama
        /// konstanta <b>odecte</b>, takze <c>(yaw₂ − yaw₁)/Δt</c> je poctiva uhlova rychlost — a je
        /// to rychlost z VIO, tedy dorovnana obrazem, ne surovy integrujici gyroskop.</para>
        ///
        /// <para><b>Proc na okne, a ne vzorek po vzorku:</b> T265 dava pozu 200 Hz. Derivovat vzorek
        /// po vzorku znamena delit sum yaw casem 5 ms, tedy ho <b>zesilit dvestekrat</b>; na okne
        /// <see cref="FusionConfig.RelYawWindowSec"/> je z tehoz sumu o dva rady mensi cislo.
        /// <b>Okna se neprekryvaji</b> — kotva se po kazdem mereni posune na soucasny vzorek —
        /// protoze prekryvajici se okna davaji korelovana merenia a filtr by si nadsadil informaci
        /// (tatáž past jako u korelace s mapou, viz doc/map-correlation-localization.md).</para>
        ///
        /// <para><b>Surovy gyroskop z tehoz zdroje se ZAMERNE nepridava:</b> byl by to tyz fyzikalni
        /// pohyb podruhe, takze by si filtr tu informaci spocital dvakrat. Bere se to lepsi z obou —
        /// rozdil yaw z VIO.</para>
        ///
        /// <para><b>Absolutni kurz z tohohle zdroje nikdy nevznikne.</b> Kdyby byl potreba (a je to
        /// ten pravy zpusob, jak nizky drift T265 vyuzit), musi se do stavu EKF pridat <b>offset
        /// yaw</b> - to je otevreny ukol „chyby senzoru jako stavy EKF" (viz doc/ekf-fusion.md)
        /// a je gatovany merenim na zarizeni, ne domnenkou.</para>
        /// </summary>
        private IEnumerable<IMeasurement> FromRelativeImu(IMUState imu)
        {
            // Kvalita sledovani 0 = VIO ztraceno; taková poza nerika nic (a po znovunalezeni muze
            // yaw skocit, takze i rozdil je nesmysl).
            if (imu.Confidence <= 0) { relYaw.Remove(KlicZdroje(imu)); yield break; }

            var ypr = imu.Rotation.HasValue ? imu.YPR() : null;
            if (ypr == null) yield break;

            string klic = KlicZdroje(imu);
            if (!relYaw.TryGetValue(klic, out var kotva))
            {
                relYaw[klic] = (ypr.Yaw, imu.TimeStamp);
                yield break;                       // prvni vzorek jen ukotvi okno
            }

            double dt = (imu.TimeStamp - kotva.Cas).TotalSeconds;
            if (dt < cfg.RelYawWindowSec)
                yield break;                       // okno jeste neuplynulo

            // Nova kotva = soucasny vzorek: okna se tim neprekryvaji.
            relYaw[klic] = (ypr.Yaw, imu.TimeStamp);

            // Cas smi jen tect dopredu; skok zpet (nova pipeline, prehravani) okno zahodi.
            if (dt <= 0) yield break;

            double rate = ARBot.Common.Common.Conversions.NormalizeOrientation(ypr.Yaw - kotva.Yaw) / dt;

            // Dva nezavisle odecty yaw na koncich okna -> sigma rozdilu je √2·sigma_yaw.
            double std = Math.Sqrt(2.0) * cfg.RelYawStd / dt;
            yield return ScalarStateMeasurement.AngularRate(rate, std, imu.TimeStamp,
                                                            "VIO/yawrate");
        }

        /// <summary>Klic zdroje pro kotvu okna — v robotovi muze byt relativnich IMU vic.</summary>
        private static string KlicZdroje(IMUState imu) => imu.Name ?? string.Empty;

        /// <summary>Kotvy oken relativniho yaw: jmeno zdroje -> (yaw, cas) posledniho odectu.</summary>
        private readonly Dictionary<string, (double Yaw, DateTime Cas)> relYaw =
            new Dictionary<string, (double, DateTime)>(StringComparer.Ordinal);

        /// <summary>
        /// <b>Proc se poloha z tohohle fixu nepouzije</b>, nebo <c>null</c>, kdyz je v poradku.
        ///
        /// <para>Verejne staticke schvalne: totez vyhodnoceni potrebuje <b>webovy nahled</b>
        /// (aby obsluha u robota videla, ze GPS neni brana a proc) a testy. Dva ruzne kusy kodu,
        /// ktere by si na tuhle otazku odpovidaly samy, se driv nebo pozdeji rozejdou.</para>
        ///
        /// <para>Prahy jsou v <see cref="FusionConfig"/> a <b>neznama hodnota nikdy neznamena
        /// spatna</b>: prijimac, ktery pocet druzic nebo DOP nehlasi (nula), branou projde.</para>
        /// </summary>
        public static string PositionRejectReason(GPSState gps, FusionConfig cfg)
        {
            if (gps == null) return "neni fix";
            cfg ??= new FusionConfig();

            if (!gps.IsFixed)
                return $"neplatny fix ({gps.Quality})";

            if (cfg.GpsMinSatellites > 0 && gps.NumberOfSatellites > 0
                && gps.NumberOfSatellites < cfg.GpsMinSatellites)
                return $"malo druzic ({gps.NumberOfSatellites} < {cfg.GpsMinSatellites})";

            if (cfg.GpsMaxDop > 0 && gps.Hdop > 0 && gps.Hdop > cfg.GpsMaxDop)
                return $"vysoky DOP ({gps.Hdop:F1} > {cfg.GpsMaxDop:F1})";

            return null;
        }

        /// <summary>
        /// Sigma polohy z GPS [m]: <see cref="FusionConfig.GpsPosStd"/> vynasobena DOP, kdyz ho
        /// prijimac hlasi a je to zapnute. Verejna ze stejneho duvodu jako
        /// <see cref="PositionRejectReason"/> — nahled ukazuje, s jakou vahou se fix bere.
        /// </summary>
        public static double PositionStd(GPSState gps, FusionConfig cfg) => PositionStd(gps, cfg, moving: false);

        /// <summary>
        /// Sigma polohy z GPS [m] pro robot, ktery jede (<paramref name="moving"/>) nebo stoji: za jizdy
        /// <see cref="FusionConfig.GpsPosStdMoving"/>, kdyz je zapnuta, jinak
        /// <see cref="FusionConfig.GpsPosStd"/>; DOP se nasobi v obou pripadech.
        /// </summary>
        public static double PositionStd(GPSState gps, FusionConfig cfg, bool moving)
        {
            cfg ??= new FusionConfig();
            double zaklad = moving && cfg.GpsPosStdMoving > 0 ? cfg.GpsPosStdMoving : cfg.GpsPosStd;
            if (gps == null || !cfg.GpsScaleStdByDop || gps.Hdop <= 0)
                return zaklad;

            return zaklad * Math.Max(1.0, gps.Hdop);
        }

        // Posledni hlaseny duvod a kdy - aby serie zahozenych fixu nezaplavila log, ale zmena
        // duvodu se ohlasila hned (jina porucha = jina informace).
        private string posledniDuvod;
        private DateTime posledniHlaseni = DateTime.MinValue;

        private void HlasZahozenyFix(string duvod, GPSState gps)
        {
            var ted = ARBot.Common.Common.TimeBase.Now;
            bool zmena = !string.Equals(duvod, posledniDuvod, StringComparison.Ordinal);
            if (!zmena && (ted - posledniHlaseni).TotalSeconds < 10) return;

            posledniDuvod = duvod;
            posledniHlaseni = ted;
            System.Diagnostics.Trace.WriteLine(
                $"GPS: poloha se nepouziva - {duvod} (druzic {gps?.NumberOfSatellites}, DOP {gps?.Hdop:F1}).");
        }

        /// <summary>
        /// GPS -&gt; poloha v lokalni ENU rovine (+ volitelne rychlost). Bez platneho fixu nebo bez
        /// <see cref="FusionConfig.GeoReference"/> nevznikne nic.
        /// </summary>
        private IEnumerable<IMeasurement> FromGps(GPSState gps)
        {
            string duvod = PositionRejectReason(gps, cfg);
            if (duvod != null)
            {
                // Do Trace, ne do Debug: v Release na zarizeni by po tomhle jinak nezustala stopa
                // (pravidlo v CLAUDE.md). Rate limit proto, ze GPS chodi 5x za sekundu a zahozene
                // fixy chodi v serii - zajima nas, ZE se zahazuje a proc, ne kazdy jednotlivy.
                HlasZahozenyFix(duvod, gps);
                yield break;
            }

            // GPSState.Latitude/Longitude jsou RADIANY, tedy tatáž jednotka jako LLA (od 26. 8. 2026).
            // Do te doby to byly stupne a tohle misto na to muselo mit varovani - viz GPSState.Latitude.
            var lla = new LLA(gps.Latitude, gps.Longitude, gps.Altitude);

            // Bez referencniho bodu nelze LLA prevest na metry. Fallback: zaloz ho z tohoto fixu
            // (rezim bez mapy a bez mise - viz ctor).
            var geoRef = cfg.GeoReference;
            if (geoRef == null)
            {
                if (engine == null)
                    yield break;                       // pocatek zalozi nekdo jiny (mapa / mise)
                geoRef = new GeoReference(lla);
                cfg.GeoReference = geoRef;
            }

            var local = geoRef.ToLocal(lla);

            // Prvni pouzitelny fix polohu INICIALIZUJE (nastavi stav), dalsi ji uz jen koriguji.
            // Bez toho by gating prvni fix zahodil - viz AsyncFusionEngine.InitializePosition.
            if (engine != null && !engine.IsPositionInitialized)
            {
                engine.InitializePosition(local.X, local.Y,
                                          cfg.GpsInitStdByDop ? PositionStd(gps, cfg) : cfg.GpsPosStd, gps.TimeStamp);
                yield break;                           // stav uz polohu ma, korekce by byla nadbytecna
            }

            double posStd = PositionStd(gps, cfg, cfg.GpsPosStdMoving > 0 && JedeProGps(gps));
            yield return new PositionMeasurement(local.X, local.Y,
                                                 posStd, posStd,
                                                 gps.TimeStamp, "GPS/position");

            // Rychlost z GPS ma smysl az nad prahem - pri stani je to sum.
            if (gps.Speed.HasValue && gps.Speed.Value >= cfg.GpsMinSpeed)
                yield return ScalarStateMeasurement.Velocity(gps.Speed.Value, cfg.GpsSpeedStd,
                                                             gps.TimeStamp, "GPS/speed");

            // KURZ Z GPS - DRUHA ABSOLUTNI REFERENCE (25. 8. 2026).
            //
            // Nacpak: do teto zmeny mela fuze JEDINOU absolutni referenci kurzu (IMU/heading
            // z magnetometru), takze bias kompasu nemela proti cemu zmerit. Namereno, ze pri
            // imubias=3 zustane chyba kurzu na 3,0 stupne a odhad sedi na IMU na 100 % - kompas
            // kurz DEFINUJE, ne vazi. GPS kurz pritom zna a je NEVYCHYLENY (+0,20 stupne proti
            // pravde pri sumu 5,02). Viz doc/ekf-fusion.md a doc/map-correlation-localization.md.
            foreach (var m in FromGpsHeading(gps)) yield return m;
        }

        /// <summary>
        /// Kurz z GPS jako merenie. Dva zdroje, ktere NEJSOU totez:
        ///
        /// <list type="bullet">
        ///   <item><b><see cref="GPSState.Orientation"/></b> = skutecny kurz VOZIDLA (dvouantennovy
        ///   prijimac, <c>uBlox HeadVeh</c>). Plati i pri stani a nezavisi na rychlosti, takze ma
        ///   prednost a sigma je konstantni.</item>
        ///   <item><b><see cref="GPSState.DynamicOrientation"/></b> = kurz NAD ZEMI (course over
        ///   ground) z vektoru rychlosti. Pouziva se az nad prahem rychlosti a sigma se pocita
        ///   z rychlosti.</item>
        /// </list>
        ///
        /// <para><b>Jizda vzad je vylouceny stav.</b> Kurz nad zemi je pri jizde vzad o 180 stupnu
        /// jinde nez kurz vozidla, a rychlost nad zemi (u-blox <c>GroundSpeed</c>) je BEZ ZNAMENKA,
        /// takze to z fixu nejde poznat.
        /// Proto se pozaduje kladna rychlost nad prahem: radeji zadne merenie nez merenie 180 stupnu
        /// vedle. (Kdyby robot jezdil vzad delsi dobu, musel by znamenko dodat stav fuze.)</para>
        /// </summary>
        private IEnumerable<IMeasurement> FromGpsHeading(GPSState gps)
        {
            // Kurz VOZIDLA - prednost, plati i pri stani.
            if (gps.Orientation.HasValue)
            {
                yield return new HeadingMeasurement(gps.Orientation.Value, cfg.GpsHeadingStd,
                                                    gps.TimeStamp, "GPS/heading");
                yield break;
            }

            if (!gps.DynamicOrientation.HasValue) yield break;

            // Rychlost se bere z fixu; DynamicSpeed je dopoctena z poloh, takze je horsi, ale
            // lepsi nez nic. Bez rychlosti nejde sigma spocitat, takze se merenie vynecha.
            double? v = gps.Speed ?? gps.DynamicSpeed;
            if (!v.HasValue || v.Value < cfg.GpsMinSpeed) yield break;

            // sigma = atan2(pricny sum, rychlost), zdola omezena fyzickym stropem prijimace.
            double std = Math.Max(cfg.GpsHeadingStd, Math.Atan2(cfg.GpsCrossTrackStd, v.Value));
            yield return new HeadingMeasurement(gps.DynamicOrientation.Value, std,
                                                gps.TimeStamp, "GPS/heading");
        }

        /// <summary>
        /// Odometrie z rychlosti kol: <c>v = (vL + vR)/2</c>, <c>omega = (vR - vL)/rozchod</c>
        /// (matematicky smysl, +CCW - rychlejsi prave kolo znamena zatoceni vlevo).
        ///
        /// <para>Vzorec i znamenko jsou <b>shodne s predchozi generaci robotu</b>
        /// (<c>OdometryRotationSpeed = (RightWheelSpeed - LeftWheelSpeed) / rozchod</c>). Pojistka pro
        /// pripad jine polarity enkoderu je <see cref="FusionConfig.OdoOmegaSign"/>.</para>
        ///
        /// <para><b>Nouzove zastaveni se NEROZLISUJE</b> (od 27. 8. 2026). Do te doby se pod nim
        /// odometrie zahazovala s oduvodnenim „kola stoji, ale robot muze byt tlacen, a hlavne je to
        /// stav, kdy do nej clovek zasahuje". <b>Autor to vyvratil:</b> ridici jednotka ma pod stopem
        /// prikaz STAT a motory jsou rizene pozicne ve zpetne vazbe, takze kola nemohou vyrobit nic
        /// jineho nez nulu — stop odometrii nijak nezhorsuje. A ze robota muze clovek zvednout a
        /// prenest, plati stejne BEZ stisknuteho stopu, takze tim se ty dva stavy nerozlisi.</para>
        ///
        /// <para><b>Tlaceni robota to nemeni</b> (upresneni autora): pozicni smycka drzi polohu, takze
        /// se s tlakem <b>pere a dorovnava ji</b> — enkodery ukazou vychylku a navrat, ne cisty posun.
        /// Odometrie tedy pod stopem ani netvrdi „jedu", ani neprozradi, ze robot byl posunut; chova
        /// se stejne jako bez stopu. Neni to argument pro ani proti, jen dalsi dukaz, ze <b>stop
        /// v tomhle nic nemeni</b>.</para>
        ///
        /// <para>Cena toho zahazovani byla vysoka: pod drzenym stopem nemela fuze <b>zadnou vazbu na
        /// rychlost</b>, takze polohu tahal sum GPS a odhad se za desitky sekund rozesel o metry.
        /// Projevilo se to jako „robot na mape zbesile poskakuje" v misi Robotour — prvni veci, ktera
        /// stop drzi dlouho (servisni okno). Viz doc/ekf-fusion.md.</para>
        /// </summary>
        private IEnumerable<IMeasurement> FromOdometry(IMotorState odo, Message msg)
        {
            // Zastupny ramec po chybe driveru NENI merenie: SDC2160 pri nedostupnem portu nebo
            // neparsovatelne odpovedi vraci nuly a stop=true (fail-safe). Stop z nej plati, cisla
            // ne - a "v = 0" poslane fuzi prave v okamziku, kdy o robotu nevime nic, je horsi nez
            // zadne merenie: robot muze jet ze setrvacnosti. Rozliseni musi byt priznakem, ne
            // stopem - pod stopem je nula plnohodnotne merenie (viz vyse).
            if (!odo.HasMeasurement)
                yield break;

            // Cas porizeni: MotorStateBase je SensorStateBase, takze ma TimeStamp.
            var t = (msg as SensorStateBase)?.TimeStamp ?? default;
            if (t == default)
                yield break;

            double vL = odo.LeftWheelSpeed, vR = odo.RightWheelSpeed;
            double v = 0.5 * (vL + vR);
            // Faze 5: dynamika z kol pro svislici z akcelerometru (vlastni buffer, nezavisly na ekfstill).
            if (layout.HasTilt || cfg.CompassHeadingSource == ImuHeadingSource.Field)
            {
                accTilt ??= new AccelTiltWindow(cfg.FieldAccWindowSec, cfg.FieldAccGate, cfg.FieldDynAccMax,
                                                cfg.FieldWheelWindowSec, cfg.FieldDynComp);
                accTilt.AddWheels(t, v);
            }
            double omega = cfg.OdoOmegaSign * (vR - vL) / cfg.WheelBase;

            yield return ScalarStateMeasurement.Velocity(v, cfg.OdoSpeedStd, t, "Odo/speed");

            // V klidu misto Odo/rate presnejsi "robot se neotaci" (viz JeKlid). Neposilaji se
            // obe: je to tataz informace z tychz kol, filtr by si ji zapocital dvakrat.
            AktualizujKola(vL, vR, t);
            if (JeKlid(t))
                yield return Klid(t);
            else
                yield return ScalarStateMeasurement.AngularRate(omega, cfg.OdoRateStd, t, "Odo/rate");
        }

        /// <summary>Merenie "robot se neotaci" (<c>Odo/still</c>) s tvrdou branou.</summary>
        private ScalarStateMeasurement Klid(DateTime t)
            => new ScalarStateMeasurement(EKFModel.IW, 0.0, cfg.StillRateStd, t, "Odo/still")
               { GateThreshold = cfg.StillGate, GateMode = GateMode.Reject };

        /// <summary>Zapamatuje si, od kdy stoji obe kola (pro <see cref="JeKlid"/>).</summary>
        private void AktualizujKola(double vL, double vR, DateTime t)
        {
            // Kola sleduje i sigma GPS za jizdy (JedeProGps); Odo/still dal vydava jen JeKlid.
            if (!(cfg.StillRateStd > 0) && !(cfg.GpsPosStdMoving > 0)) return;
            bool kolaStoji = Math.Abs(vL) < cfg.StillWheelMaxSpeed && Math.Abs(vR) < cfg.StillWheelMaxSpeed;
            // Mezera v datech kol (vypadek jednotky, skok casu vpred pri prehravani) odpocet
            // zacina znovu - behem ni mohl nekdo robotem pohnout a telo se po polozeni houpe.
            if (kolaPosledni != default && (t - kolaPosledni).TotalSeconds > StillWheelMaxAgeSec)
                kolaStojiOd = default;
            // Skok casu vzad (seek) zacina pocitani znovu.
            if (!kolaStoji || (kolaStojiOd != default && t < kolaStojiOd))
                kolaStojiOd = kolaStoji ? t : default;
            else if (kolaStojiOd == default)
                kolaStojiOd = t;
            kolaPosledni = t;
        }

        /// <summary>
        /// Jak stary smi byt posledni vzorek kol, aby z nej plynul klid v case gyra [s]. Kola chodi
        /// ~91 Hz; vypadek motorove jednotky klid ukonci (radeji zadny klid nez klid z doby, kdy
        /// o kolech nic nevime).
        /// </summary>
        private const double StillWheelMaxAgeSec = 0.1;

        /// <summary>
        /// Jak stary smi byt posledni vzorek kol v case GPS fixu, aby z nej plynulo „jede“ [s]. Volnejsi
        /// nez <see cref="StillWheelMaxAgeSec"/>: razitko fixu je cas prijmu a ve zpracovani muze
        /// predbehnout nebo zaostat za koly o desetiny sekundy. Starsi vzorek = o kolech nic nevime.
        /// </summary>
        private const double GpsWheelMaxAgeSec = 0.5;

        /// <summary>
        /// <b>Jede robot v case fixu?</b> (sigma polohy za jizdy, <see cref="FusionConfig.GpsPosStdMoving"/>).
        /// Ano, kdyz GPS hlasi rychlost aspon <see cref="FusionConfig.GpsMinSpeed"/>, nebo kdyz je posledni
        /// vzorek kol cerstvy (<see cref="GpsWheelMaxAgeSec"/>) a kola nestoji aspon
        /// <see cref="FusionConfig.StillMinDurationSec"/>. Bez cerstvych kol a bez rychlosti z GPS
        /// <b>ne</b> — neznamy stav dostane dnesni sigmu, nova duvera plati jen tam, kde je jizda dolozena.
        ///
        /// <para><b>Gyro se nepta</b> (jinak nez § 5 specifikace faze 3, doc/plan-ekf-faze3-gps.md): otaceni
        /// na miste polohu nemeni, takze pro sigmu polohy je klid „neposouva se“. Rychlost z GPS klid rusi
        /// kvuli davkam nulovych rychlosti kol za jizdy (<c>hw-motor-davka-po-zaseku</c>) a prenasenemu robotu.</para>
        /// </summary>
        private bool JedeProGps(GPSState gps)
        {
            if (gps.Speed is double s && s >= cfg.GpsMinSpeed) return true;
            if (kolaPosledni == default || Math.Abs((gps.TimeStamp - kolaPosledni).TotalSeconds) > GpsWheelMaxAgeSec)
                return false;
            if (kolaStojiOd == default) return true;          // kola se toci
            return (gps.TimeStamp - kolaStojiOd).TotalSeconds < cfg.StillMinDurationSec;
        }

        /// <summary>Zaradi vzorek gyra do okna prumeru pro detekci klidu.</summary>
        private void PridejGyro(DateTime t, double w)
        {
            if (!(cfg.StillRateStd > 0)) return;
            // Nekonecny vzorek (poskozeny ramec) do okna nepatri: klouzavy soucet by zustal NaN
            // navzdy (NaN - NaN = NaN) a klid by se uz nikdy nepotvrdil. Engine takove merenie
            // zahodi sam (DroppedNotFinite).
            if (!double.IsFinite(w)) return;
            // Skok casu vzad (seek pri prehravani) okno zahodi, jinak by v nem visely vzorky
            // z budoucnosti.
            if (gyroOkno.Count > 0 && t < gyroOkno.Peek().T) { gyroOkno.Clear(); gyroOknoSoucet = 0; }
            gyroOkno.Enqueue((t, w));
            gyroOknoSoucet += w;
            gyroPosledni = t;
            while (gyroOkno.Count > 0 && (t - gyroOkno.Peek().T).TotalSeconds > cfg.StillGyroWindowSec)
                gyroOknoSoucet -= gyroOkno.Dequeue().W;
        }

        /// <summary>
        /// <b>Je robot v case <paramref name="t"/> v klidu?</b> Obe kola stoji aspon
        /// <see cref="FusionConfig.StillMinDurationSec"/> (a posledni vzorek kol je cerstvy, do
        /// <see cref="StillWheelMaxAgeSec"/>) a prumer gyra za posledni
        /// <see cref="FusionConfig.StillGyroWindowSec"/> je pod <see cref="FusionConfig.StillGyroMaxRate"/>.
        /// Vypnuto, kdyz <see cref="FusionConfig.StillRateStd"/> = 0. Vola se v case kol i v case gyra.
        ///
        /// <para><b>Proc i podminka na gyro.</b> Kola stojici v pozicni smycce neprozradi, ze se
        /// robotem otaci rukou (kalibrace kompasu `mission=magcal`, 1. 10. 2026 v 15:27:34) — kdyby se
        /// v takove chvili poslalo ω = 0, naucil by se filtr otaceni rukou jako bias gyra. Prumer
        /// gyra prepne az po par vzorcich; zacatek otaceni do te doby zachyti tvrda brana na gyru
        /// v klidu (<see cref="FusionConfig.StillGate"/>). ⚠️ <b>Otaceni POMALEJSI nez mez</b>
        /// (&lt; 0,5 °/s) projde obojim a nauci se jako bias — mez je proto desetinasobek nejvetsiho
        /// nameraneho biasu, ne vic.</para>
        ///
        /// <para>Gyro bez vzorku v okne (vypadek, zadne IMU) klid nepotvrdi.</para>
        /// </summary>
        private bool JeKlid(DateTime t)
        {
            if (!(cfg.StillRateStd > 0)) return false;
            if (kolaStojiOd == default || t < kolaStojiOd) return false;
            if (Math.Abs((t - kolaPosledni).TotalSeconds) > StillWheelMaxAgeSec) return false;
            if ((t - kolaStojiOd).TotalSeconds < cfg.StillMinDurationSec) return false;

            if (gyroOkno.Count == 0) return false;
            if (Math.Abs((t - gyroPosledni).TotalSeconds) > cfg.StillGyroWindowSec) return false;
            return Math.Abs(gyroOknoSoucet / gyroOkno.Count) < cfg.StillGyroMaxRate;
        }
    }
}
