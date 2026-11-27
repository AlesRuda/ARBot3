using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ARBot.Common.Devices;
using ARBot.Common.Logs;
using ARBot.Common.Models;
using ARBot.Common.Runtime;

namespace ARBot.Analyze
{
    public static partial class FusionReplayReport
    {
        /// <summary>
        /// <b>Kurz jako median zdroju proti EKF</b> (<c>kurzmedian</c>, dotaz autora 25. 11. 2026: pred
        /// fuzi robot bral kurz jako median pres VN100, GPS, koridor a T265). Napodobi ten zpusob nad
        /// zaznamem — v kazdem okamziku posledni platna hodnota kazdeho zdroje (yaw VN100 do 0,1 s,
        /// kurz GPS nad zemi do 0,3 s pri rychlosti ≥ prah, kurz z koridoru do 1 s) a z nich kruhovy
        /// median — a porovna ho s fuzi, jak jela (V0), a s fuzi bez GPS kurzu (V0-h). Od 25. 11. 2026
        /// i s biasem kompasu jako stavem EKF (V1, V1-h; <c>ekfcompassbias</c>, faze 2) a diagnosticky
        /// s podlahou σ kompasu 10° misto 5° (V0 k10): overuje, jestli median vyhrava tim, ze dava GPS
        /// kurzu vetsi vahu. A s biasem gyra a klidem (V2, faze 1) a s obema biasy (V3, V3-h, V3nk) —
        /// vyhodnoceni "zapnout biasy na robotu" (doc/plan-ekf-chyby-senzoru.md).
        ///
        /// <para><b>Reference musi byt nezavisla na vstupech:</b> varianty bez GPS (median VN + koridor,
        /// V0-h) se meri proti Doppler kurzu GPS na primych usecich, varianty s GPS (median vsech, V0)
        /// proti smeru posunu GPS polohy (ze souradnic, ne z Doppleru; jen zcasti nezavisla).
        /// <b>Plynulost:</b> na 10 Hz mrizce za jizdy |Δθ − ∫gyro| za 0,1 s — median prepina mezi zdroji
        /// a skace, coz rizeni (regulator, mrkev) citi.</para>
        ///
        /// <para>⚠️ <b>Blok 1 sam nadrzuje medianu</b> (adversarialni kontrola 25. 11. 2026): median bere
        /// GPS kurz z tehoz fixu, kolem ktereho se pocita tetiva reference Disp, a Disp ani Doppler
        /// nevidi kyvani tela, ktere EKF i VN z gyra sleduji. Proto bloky 3 (Disp + kyvani tela),
        /// 4 (kurz z koridoru, odhady bez koridoru), 5 (cela jizda, reference premostena gyrem mezi
        /// kotvami Disp, po kategoriich) a 6 (kvalita: M10, mnozstvi referenci). Souhrn pres jizdy:
        /// doc/skripty/kurzmedian/souhrn.py; vysledek doc/ekf-fusion.md.</para>
        ///
        /// <para>⚠️ Zjednoduseni: T265 je od 13. 9. 2026 odpojena, v mediánu neni. Kurz z koridoru je
        /// ze zaznamu (<c>PoseTheta − HeadingDisagreementRad</c>, tedy azimut hrany z mapy srovnany se
        /// smerem hrany z kamery), prirazeni hrany tedy delala fuze, ktera jela. Jak presne median
        /// pocital ARBot2 (zastaralost, prahy), v repu neni.</para>
        /// </summary>
        public static void RunMedianHeading(RecordFile rec, string jmeno, string mapOverride, double maxEdgeArg, double minSpeed)
        {
            var ctx = Prepare(rec, mapOverride, maxEdgeArg, null);
            if (ctx == null) return;
            var c = ctx.C;
            var fbase = BuildFusionConfig(c, ctx.Origin);
            bool drove = GetB(c, "corridor", false) && GetB(c, "corridorsend", false);

            var gpsRaw = ctx.Msgs.OfType<GPSState>().Where(g => g.IsFixed && DefaultMeasurementMapper.PositionRejectReason(g, fbase) == null)
                            .OrderBy(g => g.TimeStamp).ToList();
            var gps = gpsRaw.Select(g => { var q = ctx.Origin.ToLocal(g.Latitude, g.Longitude);
                                           return (T: g.TimeStamp, X: (double)q.X, Y: (double)q.Y, V: g.Speed ?? g.DynamicSpeed, Cog: g.DynamicOrientation); }).ToList();
            var pts = HeadingPoints(gps, minSpeed);
            var vn = ctx.Msgs.OfType<IMUState>().Where(m => m.HasAbsoluteHeading && m.Rotation.HasValue)
                         .Select(m => (T: m.TimeStamp, Th: (double)m.YPR().Yaw)).OrderBy(x => x.T).ToList();
            var gyro = ctx.Msgs.OfType<IMUState>().Where(m => m.HasAbsoluteHeading && m.AngularVelocity.HasValue)
                         .Select(m => (T: m.TimeStamp, W: (double)m.AngularVelocity.Value.Z)).OrderBy(x => x.T).ToList();
            var cog = gpsRaw.Where(g => g.DynamicOrientation.HasValue && (g.Speed ?? g.DynamicSpeed ?? 0) >= minSpeed)
                            .Select(g => (T: g.TimeStamp, Th: g.DynamicOrientation.Value)).ToList();
            var kor = ctx.Msgs.OfType<RoadCorridorMsg>()
                         .Where(k => k.FixReason == 0 && k.HasPose && double.IsFinite(k.HeadingDisagreementRad) && double.IsFinite(k.PoseTheta))
                         .Select(k => (T: k.TimeStamp, Th: Wrap(k.PoseTheta - k.HeadingDisagreementRad))).OrderBy(x => x.T).ToList();
            var kola = ctx.Msgs.OfType<MotorStateBase>().Where(m => m.HasMeasurement)
                          .Select(m => (T: m.TimeStamp, V: 0.5 * (m.LeftWheelSpeed + m.RightWheelSpeed))).OrderBy(x => x.T).ToList();
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "zdroje: VN yaw {0}, kurz GPS nad zemi (>= {1:F1} m/s) {2}, koridor {3}; referencnich bodu {4} (s Dopplerem {5}); koridor do fuze {6}",
                vn.Count, minSpeed, cog.Count, kor.Count, pts.Count, pts.Count(p => p.Cog.HasValue), drove ? "ano" : "NE"));
            if (pts.Count < 20 || vn.Count == 0) { Console.WriteLine("malo dat"); return; }

            static double? Posledni(List<(DateTime T, double Th)> l, DateTime t, double maxAge)
            {
                int lo = 0, hi = l.Count - 1, k = -1;
                while (lo <= hi) { int m = (lo + hi) / 2; if (l[m].T <= t) { k = m; lo = m + 1; } else hi = m - 1; }
                if (k < 0 || (t - l[k].T).TotalSeconds > maxAge) return null;
                return l[k].Th;
            }
            static double Median(List<double> a)
            {
                if (a.Count == 0) return double.NaN;
                if (a.Count == 1) return a[0];
                // Kruhovy median: hodnota minimalizujici soucet uhlovych vzdalenosti (u dvou prumer).
                if (a.Count == 2) return Wrap(a[0] + Wrap(a[1] - a[0]) / 2);
                double best = double.NaN, bs = double.MaxValue;
                foreach (var x in a)
                {
                    double s = a.Sum(y => Math.Abs(Wrap(y - x)));
                    if (s < bs) { bs = s; best = x; }
                }
                return best;
            }
            double Med(DateTime t, bool sGps)
            {
                var a = new List<double>(3);
                var v = Posledni(vn, t, 0.1); if (v.HasValue) a.Add(v.Value);
                if (sGps) { var g = Posledni(cog, t, 0.3); if (g.HasValue) a.Add(g.Value); }
                var k = Posledni(kor, t, 1.0); if (k.HasValue) a.Add(k.Value);
                return Median(a);
            }

            static bool BezGpsKurzu(ARBot.Common.Fusion.IMeasurement m) => m.Source != "GPS/heading" && m.Source != "GPS/speed";
            var v0 = RunVariant("V0 EKF jak jela", drove, c, ctx.Origin, ctx.Net, ctx.MaxEdge, ctx.Msgs).Samples;
            var v0h = RunVariant("V0-h EKF bez GPS kurzu", drove, c, ctx.Origin, ctx.Net, ctx.MaxEdge, ctx.Msgs, keep: BezGpsKurzu).Samples;
            var v1 = RunVariant("V1 EKF + bias kompasu", drove, c, ctx.Origin, ctx.Net, ctx.MaxEdge, ctx.Msgs,
                                tweak: f => f.CompassBiasState = true).Samples;
            var v1h = RunVariant("V1-h EKF + bias kompasu bez GPS kurzu", drove, c, ctx.Origin, ctx.Net, ctx.MaxEdge, ctx.Msgs,
                                 keep: BezGpsKurzu, tweak: f => f.CompassBiasState = true).Samples;
            var v0k10 = RunVariant("V0 k10 EKF s podlahou kompasu 10 deg", drove, c, ctx.Origin, ctx.Net, ctx.MaxEdge, ctx.Msgs,
                                   tweak: f => f.CompassHeadingStdFloor = 10 * Math.PI / 180).Samples;
            // Faze 1 (bias gyra + klid, ekfgyrobias + ekfstill) samostatne a s biasem kompasu (25. 11. 2026,
            // vyhodnoceni "ma smysl biasy zapnout na robotu").
            static void Gb(ARBot.Common.Fusion.FusionConfig f) { f.GyroBiasState = true; f.StillRateStd = ARBot.Common.Fusion.FusionConfig.StillRateStdDefault; }
            var v2 = RunVariant("V2 EKF + bias gyra a klid", drove, c, ctx.Origin, ctx.Net, ctx.MaxEdge, ctx.Msgs, tweak: Gb).Samples;
            var v3 = RunVariant("V3 EKF + bias gyra, klid a bias kompasu", drove, c, ctx.Origin, ctx.Net, ctx.MaxEdge, ctx.Msgs,
                                tweak: f => { Gb(f); f.CompassBiasState = true; }).Samples;
            var v3h = RunVariant("V3-h jako V3 bez GPS kurzu", drove, c, ctx.Origin, ctx.Net, ctx.MaxEdge, ctx.Msgs,
                                 keep: BezGpsKurzu, tweak: f => { Gb(f); f.CompassBiasState = true; }).Samples;
            double Ekf(List<Sample> s, DateTime t) => TryPoseAt(s, t, out var q) ? q.Th : double.NaN;

            var odhady = new List<(string Name, Func<DateTime, double> F, bool SGps)>
            {
                ("MEDIAN VN+GPS+koridor", t => Med(t, true), true),
                ("MEDIAN VN+koridor", t => Med(t, false), false),
                ("jen VN yaw", t => Posledni(vn, t, 0.1) ?? double.NaN, false),
                ("jen koridor", t => Posledni(kor, t, 1.0) ?? double.NaN, false),
                ("EKF jak jela (V0)", t => Ekf(v0, t), true),
                ("EKF bez GPS kurzu (V0-h)", t => Ekf(v0h, t), false),
                ("EKF + bias kompasu (V1)", t => Ekf(v1, t), true),
                ("EKF + bias bez GPS kurzu (V1-h)", t => Ekf(v1h, t), false),
                ("EKF kompas 10 deg (V0 k10)", t => Ekf(v0k10, t), true),
                ("EKF + bias gyra a klid (V2)", t => Ekf(v2, t), true),
                ("EKF + oba biasy (V3)", t => Ekf(v3, t), true),
                ("EKF + oba biasy bez GPS kurzu (V3-h)", t => Ekf(v3h, t), false),
            };

            Console.WriteLine();
            Console.WriteLine("1) PRESNOST [deg] (e = odhad - reference; s GPS proti smeru posunu GPS polohy, bez GPS proti Doppler kurzu)");
            Console.WriteLine("   odhad                       reference       n    p50    sd    p90|e|  dostupnost");
            foreach (var o in odhady)
            {
                var e = new Stats("e"); var a = new Stats("a");
                int n = 0, mam = 0;
                foreach (var p in pts)
                {
                    double r = o.SGps ? p.Disp : (p.Cog ?? double.NaN);
                    if (!double.IsFinite(r)) continue;
                    n++;
                    double th = o.F(p.T);
                    if (!double.IsFinite(th)) continue;
                    mam++;
                    double ed = Wrap(th - r) * 180 / Math.PI;
                    e.Add(ed); a.Add(Math.Abs(ed));
                }
                string refn = o.SGps ? "posun GPS" : "Doppler";
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "   {0,-32} {1,-11} {2,6} {3,6:F2} {4,5:F2} {5,7:F2}  {6,8:P1}",
                    o.Name, refn, e.Count, e.Median, Sd(e), a.Percentile(90), n > 0 ? mam / (double)n : double.NaN));
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "MED|{0}|{1}|{2}|{3}|{4:F2}|{5:F2}|{6:F2}|{7:F3}",
                    jmeno, o.Name, refn, e.Count, e.Median, Sd(e), a.Percentile(90), n > 0 ? mam / (double)n : double.NaN));
            }

            // Plynulost na 10 Hz mrizce za jizdy (kola > 0,3 m/s): |Δθ − ∫gyro| za 0,1 s.
            Console.WriteLine();
            Console.WriteLine("2) PLYNULOST za jizdy: |Δodhad − ∫gyro| za 0,1 s [deg]; skok = nad 3 deg");
            Console.WriteLine("   odhad                          n      p90     p99   skoku/min");
            DateTime t0 = vn[0].T, tEnd = vn[^1].T;
            double GyroInt(DateTime a, DateTime b)
            {
                int lo = 0, hi = gyro.Count - 1, k = 0;
                while (lo <= hi) { int m = (lo + hi) / 2; if (gyro[m].T <= a) { k = m; lo = m + 1; } else hi = m - 1; }
                double s = 0;
                for (int i = k; i < gyro.Count && gyro[i].T < b; i++)
                {
                    DateTime x0 = gyro[i].T < a ? a : gyro[i].T;
                    DateTime x1 = i + 1 < gyro.Count && gyro[i + 1].T < b ? gyro[i + 1].T : b;
                    if (x1 > x0) s += gyro[i].W * (x1 - x0).TotalSeconds;
                }
                return s;
            }
            double Kola(DateTime t)
            {
                int lo = 0, hi = kola.Count - 1, k = -1;
                while (lo <= hi) { int m = (lo + hi) / 2; if (kola[m].T <= t) { k = m; lo = m + 1; } else hi = m - 1; }
                return k < 0 || (t - kola[k].T).TotalSeconds > 0.3 ? double.NaN : kola[k].V;
            }
            foreach (var o in odhady)
            {
                var j = new Stats("j"); int skoky = 0; double minuty = 0;
                double prev = double.NaN;
                for (var t = t0; t < tEnd; t = t.AddSeconds(0.1))
                {
                    double th = o.F(t);
                    double v = Kola(t);
                    if (double.IsFinite(prev) && double.IsFinite(th) && double.IsFinite(v) && Math.Abs(v) > 0.3)
                    {
                        double d = Math.Abs(Wrap(th - prev - GyroInt(t.AddSeconds(-0.1), t))) * 180 / Math.PI;
                        j.Add(d); minuty += 0.1 / 60;
                        if (d > 3) skoky++;
                    }
                    prev = th;
                }
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "   {0,-32} {1,7} {2,7:F2} {3,7:F2} {4,9:F2}",
                    o.Name, j.Count, j.Percentile(90), j.Percentile(99), minuty > 0 ? skoky / minuty : double.NaN));
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "MEDJ|{0}|{1}|{2}|{3:F2}|{4:F2}|{5:F2}",
                    jmeno, o.Name, j.Count, j.Percentile(90), j.Percentile(99), minuty > 0 ? skoky / minuty : double.NaN));
            }

            // ---------------------------------------------------------------- 3)-6) ferovejsi reference
            // Adversarialni kontrola 25. 11. 2026 nasla, ze reference Disp (smer posunu GPS) z bloku 1
            // NADRZUJE medianu: median bere GPS kurz z TEHOZ fixu, kolem ktereho se pocita tetiva
            // reference, a Disp ani Doppler nevidi kyvani tela v okne ±1 s (EKF a VN ho z gyra sleduji,
            // proti Disp se jim to pocita jako chyba). A body HeadingPoints jsou jen primocare useky
            // nad 0,8 m/s, tedy prave tam, kde median GPS kurz ma. Bloky 3-5 to obchazeji kazdy jinak.
            double[] gT = gyro.Select(x => (x.T - t0).TotalSeconds).ToArray();
            var gC = new double[gyro.Count];
            for (int i = 1; i < gyro.Count; i++)
            {
                double dt = gT[i] - gT[i - 1];
                gC[i] = gC[i - 1] + (dt > 0 && dt < 0.5 ? gyro[i - 1].W * dt : 0);
            }
            // Integral gyra z do casu t [rad] (relativni; jen rozdily maji vyznam).
            double Gi(DateTime t)
            {
                double s = (t - t0).TotalSeconds;
                int lo = 0, hi = gT.Length - 1, k = -1;
                while (lo <= hi) { int m = (lo + hi) / 2; if (gT[m] <= s) { k = m; lo = m + 1; } else hi = m - 1; }
                if (k < 0 || s - gT[k] > 0.5) return double.NaN;
                return gC[k] + gyro[k].W * (s - gT[k]);
            }
            // Kyvani tela v case T: θ_gyro(T) − prumer θ_gyro pres tetivu reference [T−1, T+1] (konstantni
            // bias gyra se ve stredu okna rusi).
            double Kyvani(DateTime t)
            {
                double g0 = Gi(t), s = 0; int n = 0;
                for (int i = -10; i <= 10; i++) { double g = Gi(t.AddSeconds(i * 0.1)); if (double.IsFinite(g)) { s += g; n++; } }
                return n >= 15 && double.IsFinite(g0) ? g0 - s / n : double.NaN;
            }
            static (int N, double P50, double Sd, double P90) Skore(IEnumerable<double> chyby)
            {
                var e = new Stats("e"); var a = new Stats("a");
                foreach (var x in chyby) if (double.IsFinite(x)) { double d = x * 180 / Math.PI; e.Add(d); a.Add(Math.Abs(d)); }
                return (e.Count, e.Median, Sd(e), a.Percentile(90));
            }

            // 3) Disp opravena o kyvani tela.
            Console.WriteLine();
            Console.WriteLine("3) PROTI Disp OPRAVENE O KYVANI TELA (Disp + θ_gyro(T) − prumer θ_gyro za ±1 s), varianty s GPS");
            foreach (var o in odhady.Where(o => o.SGps))
            {
                var s = Skore(pts.Select(p => { double w = Kyvani(p.T); return Wrap(o.F(p.T) - (p.Disp + w)); }));
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "   {0,-32} n {1,6}  p50 {2,6:F2}  sd {3,5:F2}  p90|e| {4,6:F2}",
                    o.Name, s.N, s.P50, s.Sd, s.P90));
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "MEDW|{0}|{1}|{2}|{3:F2}|{4:F2}|{5:F2}", jmeno, o.Name, s.N, s.P50, s.Sd, s.P90));
            }

            // 4) Reference nezavisla na GPS i na VN: kurz z koridoru (azimut hrany mapy srovnany se
            // smerem hrany z kamery). Hodnoti se jen odhady, ktere koridor NEPOUZIVAJI.
            Console.WriteLine();
            Console.WriteLine("4) PROTI KURZU Z KORIDORU (body HeadingPoints s koridorem do 0,2 s a |gyro| < 3 deg/s); odhady BEZ koridoru");
            {
                var v0nk = drove ? RunVariant("V0nk EKF bez koridoru", false, c, ctx.Origin, ctx.Net, ctx.MaxEdge, ctx.Msgs).Samples : v0;
                var v1nk = drove ? RunVariant("V1nk EKF + bias bez koridoru", false, c, ctx.Origin, ctx.Net, ctx.MaxEdge, ctx.Msgs,
                                              tweak: f => f.CompassBiasState = true).Samples : v1;
                var v3nk = drove ? RunVariant("V3nk EKF + oba biasy bez koridoru", false, c, ctx.Origin, ctx.Net, ctx.MaxEdge, ctx.Msgs,
                                              tweak: f => { Gb(f); f.CompassBiasState = true; }).Samples : v3;
                double Med2(DateTime t)
                {
                    var a = new List<double>(2);
                    var v = Posledni(vn, t, 0.1); if (v.HasValue) a.Add(v.Value);
                    var g = Posledni(cog, t, 0.3); if (g.HasValue) a.Add(g.Value);
                    return Median(a);
                }
                double GyroAt(DateTime t)
                {
                    int lo = 0, hi = gyro.Count - 1, k = -1;
                    while (lo <= hi) { int m = (lo + hi) / 2; if (gyro[m].T <= t) { k = m; lo = m + 1; } else hi = m - 1; }
                    return k < 0 ? double.NaN : gyro[k].W;
                }
                var kb = pts.Select(p => (p.T, p.Disp, K: Posledni(kor, p.T, 0.2)))
                            .Where(x => x.K.HasValue && Math.Abs(GyroAt(x.T)) < 3 * Math.PI / 180).ToList();
                var refB = Skore(kb.Select(x => Wrap(x.Disp - x.K.Value)));
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "   bodu {0}; reference sama: Disp − koridor p50 {1:F2} sd {2:F2} deg (velky posun nebo sd = vadny koridor, jizdu nehodnotit)",
                    kb.Count, refB.P50, refB.Sd));
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "MEDKREF|{0}|{1}|{2:F2}|{3:F2}", jmeno, kb.Count, refB.P50, refB.Sd));
                if (kb.Count >= 30)
                    foreach (var (nm, f) in new (string, Func<DateTime, double>)[]
                             {
                                 ("MEDIAN VN+GPS (bez koridoru)", Med2), ("EKF bez koridoru (V0nk)", t => Ekf(v0nk, t)),
                                 ("EKF + bias bez koridoru (V1nk)", t => Ekf(v1nk, t)), ("EKF + oba biasy bez koridoru (V3nk)", t => Ekf(v3nk, t)),
                                 ("jen VN yaw", t => Posledni(vn, t, 0.1) ?? double.NaN),
                             })
                    {
                        var s = Skore(kb.Select(x => Wrap(f(x.T) - x.K.Value)));
                        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "   {0,-32} n {1,6}  p50 {2,6:F2}  sd {3,5:F2}  p90|e| {4,6:F2}",
                            nm, s.N, s.P50, s.Sd, s.P90));
                        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "MEDK|{0}|{1}|{2}|{3:F2}|{4:F2}|{5:F2}", jmeno, nm, s.N, s.P50, s.Sd, s.P90));
                    }
            }

            // 5) Cela jizda: reference premostena gyrem mezi kotvami Disp (kotva z obou stran do 5 s),
            // ref(t) = θ_gyro(t) + offset kotev (Disp − θ_gyro) linearne mezi nimi. Kategorie: REF = do
            // 0,05 s od kotvy, COG = median ma GPS kurz, ale neni u kotvy, BEZ = median bez GPS kurzu.
            Console.WriteLine();
            Console.WriteLine("5) CELA JIZDA proti referenci premostene gyrem mezi kotvami Disp (do 5 s z obou stran), 10 Hz za jizdy (kola > 0,3 m/s)");
            {
                var kot = new List<(DateTime T, double Off)>();
                double predOff = double.NaN;
                foreach (var p in pts)
                {
                    double g = Gi(p.T);
                    if (!double.IsFinite(g)) continue;
                    double off = p.Disp - g;
                    if (double.IsFinite(predOff)) off = predOff + Wrap(off - predOff);   // rozbaleni
                    kot.Add((p.T, off)); predOff = off;
                }
                // Chyba premosteni: zmena offsetu mezi kotvami 2-5 s od sebe (drift gyra + sum Disp).
                var drift = new Stats("d");
                for (int i = 0, j = 0; i < kot.Count; i++)
                {
                    while (j < kot.Count && (kot[j].T - kot[i].T).TotalSeconds < 2) j++;
                    if (j < kot.Count && (kot[j].T - kot[i].T).TotalSeconds <= 5) drift.Add(Math.Abs(kot[j].Off - kot[i].Off) * 180 / Math.PI);
                }
                var kat = new Dictionary<string, List<(DateTime T, double R)>> { ["REF"] = new(), ["COG"] = new(), ["BEZ"] = new(), ["VSE"] = new() };
                int ka = 0;
                for (var t = t0; t < tEnd && kot.Count >= 2; t = t.AddSeconds(0.1))
                {
                    double v = Kola(t);
                    if (!(Math.Abs(v) > 0.3)) continue;
                    while (ka + 1 < kot.Count && kot[ka + 1].T <= t) ka++;
                    if (kot[ka].T > t || ka + 1 >= kot.Count) continue;
                    var a = kot[ka]; var b = kot[ka + 1];
                    double da = (t - a.T).TotalSeconds, db = (b.T - t).TotalSeconds;
                    if (da > 5 || db > 5) continue;
                    double g = Gi(t);
                    if (!double.IsFinite(g)) continue;
                    double w = (b.T - a.T).TotalSeconds > 0 ? da / (b.T - a.T).TotalSeconds : 0;
                    double r = g + a.Off + w * (b.Off - a.Off);
                    string k = Math.Min(da, db) <= 0.05 ? "REF" : Posledni(cog, t, 0.3).HasValue ? "COG" : "BEZ";
                    kat[k].Add((t, r)); kat["VSE"].Add((t, r));
                }
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "   kotev {0}; bodu REF {1} / COG {2} / BEZ {3}; chyba premosteni 2-5 s |Δoffset| p50 {4:F2} p90 {5:F2} deg",
                    kot.Count, kat["REF"].Count, kat["COG"].Count, kat["BEZ"].Count, drift.Median, drift.Percentile(90)));
                foreach (var kn in new[] { "REF", "COG", "BEZ", "VSE" })
                {
                    if (kat[kn].Count < 30) continue;
                    foreach (var o in odhady.Where(o => o.Name != "jen koridor"))
                    {
                        var s = Skore(kat[kn].Select(x => Wrap(o.F(x.T) - x.R)));
                        if (s.N < 30) continue;
                        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "   {0} {1,-32} n {2,6}  p50 {3,6:F2}  sd {4,5:F2}  p90|e| {5,6:F2}",
                            kn, o.Name, s.N, s.P50, s.Sd, s.P90));
                        Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "MEDB|{0}|{1}|{2}|{3}|{4:F2}|{5:F2}|{6:F2}",
                            jmeno, kn, o.Name, s.N, s.P50, s.Sd, s.P90));
                    }
                }
            }

            // 6) Kvalita jizdy pro souhrn: M10 (V0 proti zaznamu) a mnozstvi referenci.
            {
                var dh = new Stats("m10");
                foreach (var r in ctx.Recorded)
                    if (TryPoseAt(v0, r.T, out var q)) dh.Add(Math.Abs(Wrap(q.Th - r.Th)) * 180 / Math.PI);
                int minut = pts.GroupBy(p => p.T.Ticks / TimeSpan.TicksPerMinute).Count(gr => gr.Count() >= 200);
                Console.WriteLine();
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "6) KVALITA: M10 |V0 − zaznam| p90 {0:F3} deg (n {1}); referencnich bodu {2}, minut s >= 20 s referenci {3}",
                    dh.Percentile(90), dh.Count, pts.Count, minut));
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "MEDQ|{0}|{1:F3}|{2}|{3}", jmeno, dh.Percentile(90), pts.Count, minut));
            }
        }
    }
}
