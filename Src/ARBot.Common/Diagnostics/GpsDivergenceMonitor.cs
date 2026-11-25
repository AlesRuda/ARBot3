using System;
using System.Collections.Generic;
using System.Globalization;
using ARBot.Common.Common;
using ARBot.Common.Communication;
using ARBot.Common.Devices;
using ARBot.Common.Fusion;
using ARBot.Common.Logs;
using ARBot.Common.Runtime;

namespace ARBot.Common.Diagnostics
{
    /// <summary>
    /// Nastaveni hlidace rozchodu GPS s pozou (<see cref="GpsDivergenceDetector"/>). Vychozi prahy
    /// jsou z prehrani nad zaznamy (<c>ARBot.Analyze gpsrozchod</c>, 25. 11. 2026), viz
    /// tema <c>lok-gps-rozchod-s-pozou</c> v doc/ukoly.yaml.
    /// </summary>
    public sealed class GpsDivergenceConfig
    {
        /// <summary>Okno medianu rozdilu fix - poza [s].</summary>
        public double WindowSec { get; set; } = 30;

        /// <summary>Nejmene sparovanych fixu v okne, nez se okno vyhodnoti.</summary>
        public int MinSamples { get; set; } = 30;

        /// <summary>Nejmensi casove rozpeti vzorku v okne [s] (kratsi okno jeste nic netvrdi).</summary>
        public double MinSpanSec { get; set; } = 20;

        /// <summary>Prah zacatku: median vzdalenosti fix - poza [m] (dolni mez prahu).</summary>
        public double OnM { get; set; } = 10;

        /// <summary>
        /// Prah zacatku na jednotku DOP [m]: ucinny prah je <c>max(OnM, OnPerDopM · median DOP)</c>.
        /// 0 = prah na DOP nezavisi. DOP je hodnota z <see cref="GPSState.Hdop"/> (u u-bloxu PDOP).
        /// </summary>
        public double OnPerDopM { get; set; } = 0;

        /// <summary>Jak dlouho musi median drzet nad prahem, nez se alarm ohlasi [s].</summary>
        public double OnSec { get; set; } = 30;

        /// <summary>Konec alarmu: median pod <c>OffRatio · prah</c> ...</summary>
        public double OffRatio { get; set; } = 0.6;

        /// <summary>... aspon tak dlouho [s].</summary>
        public double OffSec { get; set; } = 30;

        /// <summary>
        /// Skok pozy mezi dvema stavy fuze nad timhle (plus 3 m/s · Δt) [m] = nova inicializace polohy
        /// (prvni fix, depo mise): okno se zahodi a alarm skonci. Korekce z koridoru pod nej nespadnou:
        /// provozni profil je omezuje na 0,5 m/s (<c>corridorslew=</c>) a i bez limitu byly kroky
        /// koridoru na Robotouru 19. 9. 2026 0,6–4 m (doc/global-navigation-runtime.md).
        /// </summary>
        public double JumpResetM { get; set; } = 5;

        /// <summary>Po skoku pozy se tak dlouho nevyhodnocuje [s] (fuze se usazuje).</summary>
        public double HoldAfterResetSec { get; set; } = 5;

        /// <summary>Nejdelsi mezera mezi dvema stavy fuze, pres kterou se poza do casu fixu interpoluje [s].</summary>
        public double MaxPoseGapSec { get; set; } = 0.5;

        /// <summary>Jak dlouho fix ceka na stav fuze se stejnym nebo pozdejsim casem [s].</summary>
        public double MaxPendingSec { get; set; } = 2;

        /// <summary>
        /// Po jak dlouhe dobe bez vyhodnoceni stranka cisla neukazuje [s]. Stejne dlouha mezera mezi
        /// dvema sparovanymi fixy preusi drzeni nad prahem i pod nim: mezera nic nepozorovala, takze se
        /// do „drzi 30 s" nepocita.
        /// </summary>
        public double StaleSec { get; set; } = 5;
    }

    /// <summary>
    /// Odecet hlidace rozchodu GPS s pozou. Slozky jsou mediany pres okno; <b>znamenko: GPS minus
    /// poza</b>, podelne kladne = GPS pred pozou (ve smeru kurzu pozy), pricne kladne = GPS vlevo.
    /// </summary>
    public readonly struct GpsDivergenceReading
    {
        /// <summary>Zalozi odecet.</summary>
        public GpsDivergenceReading(bool valid, bool active, double distM, double alongM, double crossM,
                                    double thresholdM, double dop, double activeSec, string text)
        {
            Valid = valid;
            Active = active;
            DistM = distM;
            AlongM = alongM;
            CrossM = crossM;
            ThresholdM = thresholdM;
            Dop = dop;
            ActiveSec = activeSec;
            Text = text ?? string.Empty;
        }

        /// <summary>Je odecet z platneho a cerstveho okna?</summary>
        public bool Valid { get; }

        /// <summary>Probiha alarm (median drzel nad prahem aspon <see cref="GpsDivergenceConfig.OnSec"/>)?</summary>
        public bool Active { get; }

        /// <summary>Velikost medianu rozdilu fix - poza ve svete [m].</summary>
        public double DistM { get; }

        /// <summary>Median podelne slozky [m], kladne = GPS pred pozou.</summary>
        public double AlongM { get; }

        /// <summary>Median pricne slozky [m], kladne = GPS vlevo od pozy.</summary>
        public double CrossM { get; }

        /// <summary>Ucinny prah zacatku [m].</summary>
        public double ThresholdM { get; }

        /// <summary>Median DOP v okne (<c>NaN</c> = prijimac DOP nehlasi).</summary>
        public double Dop { get; }

        /// <summary>Jak dlouho alarm trva [s] (0, kdyz neprobiha).</summary>
        public double ActiveSec { get; }

        /// <summary>Text pro stranku nahledu, kdyz alarm probiha; jinak prazdny.</summary>
        public string Text { get; }
    }

    /// <summary>
    /// <b>Hlidac rozchodu GPS s pozou fuze</b> (tema <c>lok-gps-rozchod-s-pozou</c>, rozhodnuti autora
    /// 25. 11. 2026). Kazdy fix, ktery by fuze vzala (<see cref="DefaultMeasurementMapper.PositionRejectReason"/>),
    /// se sparuje s pozou fuze v case fixu (linearni interpolace mezi dvema <see cref="RobotStateMsg"/>)
    /// a do okna jde rozdil <c>fix − poza</c>. Kdyz median toho rozdilu drzi nad prahem aspon
    /// <see cref="GpsDivergenceConfig.OnSec"/>, jde do Trace hlaska; konec, kdyz drzi pod
    /// <c>OffRatio · prah</c> aspon <see cref="GpsDivergenceConfig.OffSec"/>. <b>Fuzi nemeni</b>, jen hlasi.
    ///
    /// <para><b>Proc:</b> s <c>gpsposstd=30</c> GPS pozu skoro netahne (podelnou polohu nese mrtvy
    /// odhad, pricnou koridor), takze se poza muze od GPS odnest o desitky metru a nikdo to nehlasi:
    /// jizda po soubezne ulici (spatne prirazena hrana), posun mapy, porucha GPS, drift odometrie nebo
    /// kompasu. Faze 3 planu doc/plan-ekf-chyby-senzoru.md by tenhle pripad take jen hlasila (alarm nad
    /// odhadem chyby GPS); autor ji odlozil a vzal jen tenhle hlidac, ktery stav EKF nepotrebuje.</para>
    ///
    /// <para><b>Median, ne prumer:</b> brana fixu hlida jen druh fixu, pocet druzic a DOP, takze
    /// jednotlivy ulet polohy s dobrym DOP projde. Prumer pres okno by z nekolika takovych udelal
    /// falesny alarm, median je odolny az do poloviny okna.</para>
    ///
    /// <para><b>Mezery:</b> mezera mezi sparovanymi fixy delsi nez <see cref="GpsDivergenceConfig.StaleSec"/>
    /// (brana fixy odmita, vypadek GPS, stavy fuze chybi) preusi drzeni nad prahem i pod nim. Okno se
    /// nezahazuje, aby se pri prerusovanem odmitani branou vubec naplnilo; za dalsich 30 s drzeni z nej
    /// stare vzorky stejne vypadnou. Trvani alarmu je cas od prvniho prekroceni do posledniho
    /// vyhodnoceni vcetne pripadnych mezer.</para>
    ///
    /// <para>Cas je razitko zprav (<see cref="TimeBase"/>), vola se z jednoho vlakna (stupen
    /// <see cref="GpsDivergenceMonitor"/>, v testech a v prehravani synchronne).</para>
    /// </summary>
    public sealed class GpsDivergenceDetector
    {
        private const double MaxRobotSpeed = 3.0;        // [m/s] jen pro mez skoku pozy
        private const double PoseKeepSec = 3.0;           // jak dlouho drzet historii poz [s]

        private readonly struct Poza
        {
            public Poza(DateTime t, double x, double y, double th) { T = t; X = x; Y = y; Th = th; }
            public readonly DateTime T;
            public readonly double X, Y, Th;
        }

        private readonly struct Fix
        {
            public Fix(DateTime t, double x, double y, double dop) { T = t; X = x; Y = y; Dop = dop; }
            public readonly DateTime T;
            public readonly double X, Y, Dop;
        }

        private readonly struct Vzorek
        {
            public Vzorek(DateTime t, double dx, double dy, double along, double cross, double dop)
            { T = t; Dx = dx; Dy = dy; Along = along; Cross = cross; Dop = dop; }
            public readonly DateTime T;
            public readonly double Dx, Dy, Along, Cross, Dop;
        }

        private readonly FusionConfig fusion;
        private readonly List<Poza> pozy = new List<Poza>();
        private readonly Queue<Fix> cekajici = new Queue<Fix>();
        private readonly Queue<Vzorek> okno = new Queue<Vzorek>();
        private readonly List<double> buf = new List<double>();

        private DateTime posledniVzorek, drzetDo, nadOd, podOd, aktivniOd;
        private bool aktivni;
        private double maxDist;

        private bool platne;
        private double dist = double.NaN, along = double.NaN, cross = double.NaN, prah = double.NaN, dop = double.NaN;

        /// <param name="fusion">Konfigurace fuze: brana kvality fixu a <see cref="FusionConfig.GeoReference"/>
        /// (cte se pri kazdem fixu, muze vzniknout az za behu). <c>null</c> = vychozi brana, bez
        /// reference se nic nevyhodnoti.</param>
        /// <param name="config">Prahy; <c>null</c> = vychozi.</param>
        public GpsDivergenceDetector(FusionConfig fusion, GpsDivergenceConfig config = null)
        {
            this.fusion = fusion;
            Config = config ?? new GpsDivergenceConfig();
        }

        /// <summary>Nastaveni.</summary>
        public GpsDivergenceConfig Config { get; }

        /// <summary>Cas posledniho vyhodnoceni okna (razitko fixu), <c>default</c> = zatim zadne.</summary>
        public DateTime LastEval { get; private set; }

        /// <summary>Probiha alarm?</summary>
        public bool Active => aktivni;

        /// <summary>Kolik sparovanych fixu je prave v okne.</summary>
        public int WindowCount => okno.Count;

        /// <summary>
        /// Zpracuje zpravu (<see cref="GPSState"/> nebo <see cref="RobotStateMsg"/>, ostatni ignoruje).
        /// Hlasky pro Trace prida do <paramref name="lines"/>.
        /// </summary>
        public void Feed(Message msg, List<string> lines)
        {
            if (msg is RobotStateMsg s) PridejPozu(s, lines);
            else if (msg is GPSState g) PridejFix(g, lines);
        }

        /// <summary>
        /// Odecet v case <paramref name="now"/>. Bez vyhodnoceni starsiho nez
        /// <see cref="GpsDivergenceConfig.StaleSec"/> je odecet neplatny (stare cislo by lhalo).
        /// </summary>
        public GpsDivergenceReading Reading(DateTime now)
        {
            bool cerstve = LastEval != default && (now - LastEval).TotalSeconds <= Config.StaleSec;
            double trva = aktivni ? (LastEval - aktivniOd).TotalSeconds : 0;
            if (!cerstve || !platne)
            {
                // Probihajici alarm nesmi ze stranky tise zmizet jen proto, ze GPS chvili nic nedava
                // (Trace konec neohlasil): ukaze se s poslednim cislem a poznamkou.
                string bezDat = aktivni
                    ? string.Format(CultureInfo.InvariantCulture,
                        "GPS nesouhlasí s pózou (naposledy {0:F0} m) už {1:F0} s — bez čerstvých fixů {2:F0} s",
                        dist, trva, LastEval == default ? 0 : (now - LastEval).TotalSeconds)
                    : null;
                return new GpsDivergenceReading(false, aktivni, double.NaN, double.NaN, double.NaN, prah, dop, trva, bezDat);
            }
            return new GpsDivergenceReading(true, aktivni, dist, along, cross, prah, dop, trva,
                                            aktivni ? TextStranky(trva) : null);
        }

        /// <summary>Ukonci probihajici alarm (zastaveni runtime) a ohlasi to.</summary>
        public void Flush(List<string> lines, string proc)
        {
            if (!aktivni) return;
            aktivni = false;
            nadOd = podOd = default;
            lines.Add(string.Format(CultureInfo.InvariantCulture,
                "GPS: rozchod s pozou ukoncen - {0} (trval {1:F0} s, nejvic {2:F1} m).",
                proc, (LastEval - aktivniOd).TotalSeconds, maxDist));
        }

        private void PridejPozu(RobotStateMsg s, List<string> lines)
        {
            if (!double.IsFinite(s.X) || !double.IsFinite(s.Y) || !double.IsFinite(s.Theta)) return;
            var t = s.TimeStamp;
            if (t == default) return;
            if (pozy.Count > 0)
            {
                var p = pozy[pozy.Count - 1];
                double dt = (t - p.T).TotalSeconds;
                if (dt < -1e-3)
                {
                    Reset(t, "cas zpet (seek)", lines);
                }
                else if (dt <= 0)
                {
                    return;                                   // tentyz cas podruhe
                }
                else
                {
                    // Skok se kontroluje i po mezere ve stavech fuze (mez roste s Δt): inicializace
                    // polohy behem mezery by jinak nechala v okne vzorky proti stare poze.
                    double d = Math.Sqrt((s.X - p.X) * (s.X - p.X) + (s.Y - p.Y) * (s.Y - p.Y));
                    if (d > Config.JumpResetM + MaxRobotSpeed * dt)
                        Reset(t, string.Format(CultureInfo.InvariantCulture, "skok pozy {0:F1} m (inicializace polohy)", d), lines);
                    else if (dt > 2.0)
                    {
                        // Mezera ve stavech fuze: pres ni se neinterpoluje. Okno zustava, je casove;
                        // drzeni preusi mezera ve vzorcich (PridejVzorek).
                        pozy.Clear();
                        cekajici.Clear();
                    }
                }
            }
            pozy.Add(new Poza(t, s.X, s.Y, s.Theta));
            int zahodit = 0;
            while (zahodit < pozy.Count - 2 && (t - pozy[zahodit].T).TotalSeconds > PoseKeepSec) zahodit++;
            if (zahodit > 0) pozy.RemoveRange(0, zahodit);
            Sparuj(lines);
        }

        private void PridejFix(GPSState g, List<string> lines)
        {
            if (DefaultMeasurementMapper.PositionRejectReason(g, fusion) != null) return;
            var geo = fusion?.GeoReference;
            if (geo == null || g.TimeStamp == default) return;
            var p = geo.ToLocal(g.Latitude, g.Longitude);
            if (!double.IsFinite(p.X) || !double.IsFinite(p.Y)) return;
            cekajici.Enqueue(new Fix(g.TimeStamp, p.X, p.Y, g.Hdop > 0 ? g.Hdop : double.NaN));
            // Fixy, na ktere poza neprijde (stavy fuze zmlkly), nesmi rust donekonecna.
            while (cekajici.Count > 0 && (g.TimeStamp - cekajici.Peek().T).TotalSeconds > Config.MaxPendingSec)
                cekajici.Dequeue();
            Sparuj(lines);
        }

        /// <summary>Sparuje cekajici fixy s pozou v jejich case (interpolace mezi sousednimi stavy).</summary>
        private void Sparuj(List<string> lines)
        {
            while (cekajici.Count > 0)
            {
                var f = cekajici.Peek();
                if (pozy.Count == 0 || f.T > pozy[pozy.Count - 1].T) break;   // poza v case fixu jeste neni
                cekajici.Dequeue();
                if (f.T < pozy[0].T) continue;                                // starsi nez historie

                int lo = 0, hi = pozy.Count - 1;                              // posledni poza s T <= f.T
                while (lo < hi) { int m = (lo + hi + 1) / 2; if (pozy[m].T <= f.T) lo = m; else hi = m - 1; }
                var a = pozy[lo];
                var b = lo + 1 < pozy.Count ? pozy[lo + 1] : a;
                double span = (b.T - a.T).TotalSeconds;
                if (span > Config.MaxPoseGapSec) continue;
                double u = span > 0 ? (f.T - a.T).TotalSeconds / span : 0;
                double x = a.X + u * (b.X - a.X), y = a.Y + u * (b.Y - a.Y);
                double th = a.Th + u * Math.IEEERemainder(b.Th - a.Th, 2 * Math.PI);
                PridejVzorek(f.T, f.X - x, f.Y - y, th, f.Dop, lines);
            }
        }

        private void PridejVzorek(DateTime t, double dx, double dy, double th, double vzDop, List<string> lines)
        {
            if (t < drzetDo) return;
            if (okno.Count > 0 && t < posledniVzorek) return;                // fix mimo poradi
            // Mezera bez pozorovani preusi drzeni nad prahem i pod nim (viz StaleSec).
            if (posledniVzorek != default && (t - posledniVzorek).TotalSeconds > Config.StaleSec)
                nadOd = podOd = default;
            double c = Math.Cos(th), sn = Math.Sin(th);
            okno.Enqueue(new Vzorek(t, dx, dy, dx * c + dy * sn, -dx * sn + dy * c, vzDop));
            posledniVzorek = t;
            while (okno.Count > 0 && (t - okno.Peek().T).TotalSeconds > Config.WindowSec) okno.Dequeue();
            Vyhodnot(t, lines);
        }

        private void Vyhodnot(DateTime t, List<string> lines)
        {
            LastEval = t;
            if (okno.Count < Config.MinSamples || (t - okno.Peek().T).TotalSeconds < Config.MinSpanSec)
            {
                platne = false;
                if (!aktivni) nadOd = default;
                return;
            }

            double mx = Median(v => v.Dx), my = Median(v => v.Dy);
            along = Median(v => v.Along);
            cross = Median(v => v.Cross);
            dop = Median(v => v.Dop);
            dist = Math.Sqrt(mx * mx + my * my);
            prah = Math.Max(Config.OnM, Config.OnPerDopM * (double.IsFinite(dop) ? dop : 0));
            platne = true;

            if (!aktivni)
            {
                if (dist <= prah) { nadOd = default; return; }
                if (nadOd == default) { nadOd = t; return; }
                if ((t - nadOd).TotalSeconds < Config.OnSec) return;
                aktivni = true;
                aktivniOd = nadOd;
                podOd = default;
                maxDist = dist;
                lines.Add(string.Format(CultureInfo.InvariantCulture,
                    "GPS: poloha z GPS nesouhlasi s pozou fuze o {0:F1} m uz {1:F0} s (median {2:F0} s: GPS je {3} a {4}, DOP {5}) - "
                    + "spatne prirazena cesta (soubezna ulice), posun mapy, porucha GPS, nebo drift odometrie ci kompasu. Fuze se nemeni.",
                    dist, (t - nadOd).TotalSeconds, Config.WindowSec, Podelne(along, false), Pricne(cross, false),
                    double.IsFinite(dop) ? dop.ToString("F1", CultureInfo.InvariantCulture) : "?"));
                return;
            }

            if (dist > maxDist) maxDist = dist;
            if (dist >= Config.OffRatio * prah) { podOd = default; return; }
            if (podOd == default) { podOd = t; return; }
            if ((t - podOd).TotalSeconds < Config.OffSec) return;
            aktivni = false;
            nadOd = default;
            lines.Add(string.Format(CultureInfo.InvariantCulture,
                "GPS: rozchod s pozou skoncil ({0:F1} m pod {1:F1} m uz {2:F0} s; trval {3:F0} s, nejvic {4:F1} m).",
                dist, Config.OffRatio * prah, Config.OffSec, (t - aktivniOd).TotalSeconds, maxDist));
        }

        private void Reset(DateTime t, string proc, List<string> lines)
        {
            if (aktivni)
            {
                aktivni = false;
                lines.Add(string.Format(CultureInfo.InvariantCulture,
                    "GPS: rozchod s pozou ukoncen - {0} (trval {1:F0} s, nejvic {2:F1} m).",
                    proc, (LastEval - aktivniOd).TotalSeconds, maxDist));
            }
            pozy.Clear();
            cekajici.Clear();
            okno.Clear();
            nadOd = podOd = default;
            platne = false;
            posledniVzorek = default;
            drzetDo = t.AddSeconds(Config.HoldAfterResetSec);
        }

        private double Median(Func<Vzorek, double> val)
        {
            buf.Clear();
            foreach (var v in okno)
            {
                double x = val(v);
                if (double.IsFinite(x)) buf.Add(x);
            }
            if (buf.Count == 0) return double.NaN;
            buf.Sort();
            int n = buf.Count;
            return n % 2 == 1 ? buf[n / 2] : 0.5 * (buf[n / 2 - 1] + buf[n / 2]);
        }

        private string TextStranky(double trva)
            => string.Format(CultureInfo.InvariantCulture,
                "GPS nesouhlasí s pózou o {0:F0} m už {1:F0} s (GPS je {2} a {3})",
                dist, trva, Podelne(along, true), Pricne(cross, true));

        private static string Podelne(double a, bool diakritika)
            => string.Format(CultureInfo.InvariantCulture, "{0:F1} m {1}", Math.Abs(a),
                             a >= 0 ? (diakritika ? "před" : "pred") : "za");

        private static string Pricne(double c, bool diakritika)
            => string.Format(CultureInfo.InvariantCulture, "{0:F1} m {1}", Math.Abs(c),
                             c >= 0 ? "vlevo" : "vpravo");
    }

    /// <summary>
    /// <b>Hlidac rozchodu GPS s pozou</b> jako stupen na Streamu (vzor <see cref="BatteryMonitor"/>):
    /// cte <see cref="GPSState"/> a <see cref="RobotStateMsg"/>, zacatek a konec alarmu hlasi do Trace
    /// (dve hlasky na epizodu, skrceni neni potreba) a stranka nahledu cte stav z tehoz objektu
    /// (<see cref="Read()"/>). Logika je v <see cref="GpsDivergenceDetector"/>.
    /// </summary>
    public sealed class GpsDivergenceMonitor : MessageTarget
    {
        private readonly GpsDivergenceDetector detector;
        private readonly Action<string> report;
        private readonly object gate = new object();
        private readonly List<string> lines = new List<string>();

        /// <param name="fusion">Konfigurace fuze (brana fixu a geograficka reference), viz
        /// <see cref="GpsDivergenceDetector(FusionConfig, GpsDivergenceConfig)"/>.</param>
        /// <param name="config">Prahy; <c>null</c> = vychozi.</param>
        /// <param name="report">Kam hlasit radky; <c>null</c> = <c>Trace.WriteLine</c>.</param>
        public GpsDivergenceMonitor(FusionConfig fusion, GpsDivergenceConfig config = null, Action<string> report = null)
            // GPS 10 Hz a stav fuze 10 Hz, ale ze Streamu tece vsechno (IMU 100 Hz, kola, snimky):
            // zahozena zprava se projevi jen jako chybejici vzorek v okne.
            : base(OverflowPolicy.DropOldest, 512)
        {
            detector = new GpsDivergenceDetector(fusion, config);
            this.report = report ?? (s => System.Diagnostics.Trace.WriteLine(s));
        }

        /// <summary>Nastaveni.</summary>
        public GpsDivergenceConfig Config => detector.Config;

        /// <summary>Zpracuje zpravu synchronne (testy, prehravani). Radky jdou do Trace mimo zamek.</summary>
        public void Process(Message msg)
        {
            string[] toReport = null;
            lock (gate)
            {
                lines.Clear();
                detector.Feed(msg, lines);
                if (lines.Count > 0) toReport = lines.ToArray();
            }
            // Mimo zamek - hlaseni muze tect do streamu (TraceInfoBridge).
            if (toReport != null) foreach (var l in toReport) report(l);
        }

        /// <summary>Odecet v case <paramref name="now"/> (viz <see cref="GpsDivergenceDetector.Reading"/>).</summary>
        public GpsDivergenceReading Read(DateTime now)
        {
            lock (gate) return detector.Reading(now);
        }

        /// <summary>Odecet ted (<see cref="TimeBase.Now"/>).</summary>
        public GpsDivergenceReading Read() => Read(TimeBase.Now);

        /// <inheritdoc/>
        protected override void Consume(Message msg)
        {
            if (msg is GPSState || msg is RobotStateMsg) Process(msg);
        }

        /// <summary>Zastaveni: probihajici alarm se ukonci a ohlasi do Trace.</summary>
        protected override void OnStopped()
        {
            string[] toReport = null;
            lock (gate)
            {
                lines.Clear();
                detector.Flush(lines, "runtime se zastavuje");
                if (lines.Count > 0) toReport = lines.ToArray();
            }
            if (toReport != null) foreach (var l in toReport) report(l);
        }
    }
}
