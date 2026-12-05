using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ARBot.Common.Devices;
using ARBot.Common.Diagnostics;
using ARBot.Common.Fusion;
using ARBot.Common.Logs;
using ARBot.Common.Models;
using ARBot.Common.Runtime;

namespace ARBot.Analyze
{
    public static partial class FusionReplayReport
    {
        /// <summary>
        /// <b>A/B biasu kompasu jako stavu EKF nad JEDNOU jizdou</b> (<c>kompasab</c>; faze 2
        /// doc/plan-ekf-chyby-senzoru.md). Fuze se prehraje ze zaznamenanych senzoru ve variantach
        /// V0–V8 navrhu faze 2 (jak jelo, bias kompasu 4°/600 s, bez koridoru, bez zmrazeni ve stani,
        /// citlivost τ a σ, Soft brana, nafouknuta σ GPS kurzu, + bias gyra) a kazda vidi tataz data.
        ///
        /// <para><b>Meritka</b> (cislovani podle navrhu): M1 kurz proti smeru posunu GPS polohy
        /// (p50 / prumer / robustni sd / p90 |e| a rozdil proti V0), M2 rozpad po smerech jizdy
        /// (konstanta a pulrozdil sever–jih), M3 hold-out (v blocich bez GPS a bez koridoru, kompas
        /// zustava — predikce, ne fit), M6 kurz v dlouhych oknech klidu (pravda: nehybe se), M10 shoda
        /// V0 se zaznamem, M11 pocet alarmu <see cref="CompassBiasAlarm"/>, a odhad biasu po minutach
        /// proti empirickemu rozporu IMU yaw − smer posunu GPS.</para>
        ///
        /// <para>⚠️ Reference „smer posunu GPS polohy“ je ze stejneho prijimace jako GPS kurz, ze
        /// ktereho se bias uci; nezavisla je jen v hold-outu (M3) a v klidu (M6). Neměri se: M4
        /// (reference z koridoru), M7 (chyba po obratce), M9 (statistika koridoru), krizove X1/X2 —
        /// report to vypise. M8 meri <c>--jenm8</c> (<see cref="RunCompassBiasM8"/>).</para>
        /// </summary>
        public static void RunCompassBiasAB(RecordFile rec, string mapOverride, double maxEdgeArg,
                                            double minSpeed, double holdoutSec, string setText = null)
        {
            var ctx = Prepare(rec, mapOverride, maxEdgeArg, setText);
            if (ctx == null) return;
            var c = ctx.C;
            var fbase = BuildFusionConfig(c, ctx.Origin);
            bool drove = GetB(c, "corridor", false) && GetB(c, "corridorsend", false);
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "jelo s: ekfcompassbias={0}, imuheadingstd={1:F1} deg, imuheadinghz={2}, koridor do fuze {3}",
                fbase.CompassBiasState ? "true" : "false", fbase.CompassHeadingStdFloor * 180 / Math.PI,
                fbase.CompassHeadingMinPeriodSec > 0 ? (1 / fbase.CompassHeadingMinPeriodSec).ToString("F1", CultureInfo.InvariantCulture) : "0",
                drove ? "ano" : "NE"));

            var gps = ctx.Msgs.OfType<GPSState>().Where(g => g.IsFixed && DefaultMeasurementMapper.PositionRejectReason(g, fbase) == null)
                         .OrderBy(g => g.TimeStamp)
                         .Select(g => { var q = ctx.Origin.ToLocal(g.Latitude, g.Longitude);
                                        return (T: g.TimeStamp, X: (double)q.X, Y: (double)q.Y, V: g.Speed ?? g.DynamicSpeed, Cog: g.DynamicOrientation); })
                         .ToList();
            var pts = HeadingPoints(gps, minSpeed);
            var imu = ctx.Msgs.OfType<IMUState>().Where(m => m.HasAbsoluteHeading && m.Rotation.HasValue)
                         .Select(m => (T: m.TimeStamp, Yaw: m.YPR()?.Yaw ?? double.NaN))
                         .Where(m => !double.IsNaN(m.Yaw)).OrderBy(m => m.T).ToList();
            Console.WriteLine($"bodu mereni kurzu (GPS fix za jizdy >= {minSpeed:F1} m/s, primocare): {pts.Count}; IMU vzorku {imu.Count}");
            if (pts.Count < 20) { Console.WriteLine("malo bodu - zaznam bez jizdy nebo bez GPS"); return; }
            double ImuAt(DateTime t)
            {
                int lo = 0, hi = imu.Count - 1;
                if (hi < 0) return double.NaN;
                while (lo < hi) { int m = (lo + hi) / 2; if (imu[m].T < t) lo = m + 1; else hi = m; }
                if (lo > 0 && (t - imu[lo - 1].T) < (imu[lo].T - t)) lo--;
                return Math.Abs((imu[lo].T - t).TotalSeconds) < 0.05 ? imu[lo].Yaw : double.NaN;
            }

            // ---- varianty
            // V1 a odvozene varianty bez pojistky (ekfcompassalarmdrop) i nad zaznamem, ktery jel s ni,
            // aby V1 znamenalo vzdy totez; pojistku meri V1p (29. 11. 2026).
            void Bc(FusionConfig f) { f.CompassBiasState = true; f.CompassBiasAlarmDrop = false; }
            var defs = new List<(string Name, bool Send, Action<FusionConfig> Tweak, string Base)>
            {
                ("V0 jak jelo", drove, null, null),
                ("V1 bc 4/600", drove, f => Bc(f), "V0 jak jelo"),
                ("V1p bc + pojistka", drove, f => { Bc(f); f.CompassBiasAlarmDrop = true; }, "V1 bc 4/600"),
                ("V3 bez zmrazeni", drove, f => { Bc(f); f.CompassBiasFreezeAtRest = false; }, "V0 jak jelo"),
                ("V4 tau 300", drove, f => { Bc(f); f.CompassBiasTauSec = 300; }, "V0 jak jelo"),
                ("V4 tau 1800", drove, f => { Bc(f); f.CompassBiasTauSec = 1800; }, "V0 jak jelo"),
                ("V4 sigma 2.5", drove, f => { Bc(f); f.CompassBiasSteadyStd = f.CompassBiasInitStd = Deg(2.5); }, "V0 jak jelo"),
                ("V4 sigma 6", drove, f => { Bc(f); f.CompassBiasSteadyStd = f.CompassBiasInitStd = Deg(6); }, "V0 jak jelo"),
                ("V5 soft 10.83", drove, f => { Bc(f); f.CompassHeadingGate = 10.83; }, "V0 jak jelo"),
                ("V6 GPS sigma x2.5", drove, f => { Bc(f); f.GpsCrossTrackStd *= 2.5; f.GpsHeadingStd *= 2.5; }, "V0 jak jelo"),
                ("V8 + gyro + klid", drove, f => { Bc(f); f.GyroBiasState = true; f.StillRateStd = FusionConfig.StillRateStdDefault; }, "V0 jak jelo"),
            };
            if (drove)
            {
                defs.Insert(2, ("V0n bez koridoru", false, null, null));
                defs.Insert(3, ("V2 bc bez koridoru", false, f => Bc(f), "V0n bez koridoru"));
            }
            var runs = new Dictionary<string, List<Sample>>();
            foreach (var d in defs)
                runs[d.Name] = RunVariant(d.Name, d.Send, c, ctx.Origin, ctx.Net, ctx.MaxEdge, ctx.Msgs, tweak: d.Tweak).Samples;

            Console.WriteLine();
            {
                var dh = new Stats("|kurz replay - zaznam| [deg]");
                foreach (var r in ctx.Recorded)
                    if (TryPoseAt(runs["V0 jak jelo"], r.T, out var q)) dh.Add(Math.Abs(Wrap(q.Th - r.Th)) * 180 / Math.PI);
                Console.WriteLine("M10 OVERENI MERIDLA (V0 proti RobotStateMsg): " + dh.Line("deg"));
            }

            // ---- M1 + M2
            string[] sect = { "V", "S", "Z", "J" };
            (Stats E, Stats A, Stats[] Sec) Score(List<Sample> s)
            {
                var e = new Stats("e"); var a = new Stats("a");
                var sec = Enumerable.Range(0, 4).Select(_ => new Stats("s")).ToArray();
                foreach (var pt in pts)
                {
                    if (!TryPoseAt(s, pt.T, out var q)) continue;
                    double ed = Wrap(q.Th - pt.Disp) * 180 / Math.PI;
                    e.Add(ed); a.Add(Math.Abs(ed));
                    sec[(int)Math.Floor(Wrap(pt.Disp + Math.PI / 4) / (Math.PI / 2) + 4) % 4].Add(ed);
                }
                return (e, a, sec);
            }
            var scores = defs.ToDictionary(d => d.Name, d => Score(runs[d.Name]));
            Console.WriteLine();
            Console.WriteLine("M1 KURZ PROTI SMERU POSUNU GPS POLOHY [deg] (e = kurz - reference) a M2 PO SMERECH (p50 e; pro dvojici protilehlych smeru konstanta = prumer, pulrozdil = pulka rozdilu)");
            Console.WriteLine("  varianta               n     p50    prumer    sd   p90|e|   dp50  dp90|e|   V          S          Z          J          V/Z konst pulr   S/J konst pulr");
            foreach (var d in defs)
            {
                var (e, a, sec) = scores[d.Name];
                string dp = "     -       -";
                if (d.Base != null && scores.TryGetValue(d.Base, out var b0))
                    dp = string.Format(CultureInfo.InvariantCulture, "{0,7:F2} {1,7:F2}", Math.Abs(e.Median) - Math.Abs(b0.E.Median), a.Percentile(90) - b0.A.Percentile(90));
                double M(int k) => sec[k].Count >= 5 ? sec[k].Median : double.NaN;
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "  {0,-20} {1,5}  {2,6:F2}  {3,6:F2}  {4,5:F2}  {5,6:F2}  {6}  {7}   {8,6:F2} {9,5:F2}   {10,6:F2} {11,5:F2}",
                    d.Name, e.Count, e.Median, e.Mean, Sd(e), a.Percentile(90), dp,
                    string.Join(" ", Enumerable.Range(0, 4).Select(k => sec[k].Count < 5 ? "     -    " :
                        string.Format(CultureInfo.InvariantCulture, "{0,6:F2}({1,4})", sec[k].Median, Math.Min(9999, sec[k].Count)))),
                    (M(0) + M(2)) / 2, (M(0) - M(2)) / 2, (M(1) + M(3)) / 2, (M(1) - M(3)) / 2));
            }
            Console.WriteLine("  (dp50 = |p50| - |p50| zakladu (V0, u variant bez koridoru V0n); zaporne = lepsi. Rozliseni reference ~0,5-1 deg na jizdu.)");

            // ---- M6 okna klidu >= 60 s
            var rest = RestWindows(ctx.Msgs, fbase).Where(r => (r.To - r.From).TotalSeconds >= 60).ToList();
            Console.WriteLine();
            Console.WriteLine($"M6 KURZ V OKNECH KLIDU >= 60 s (pravda: kurz se nehybe): {rest.Count} oken, |posun kurzu| [deg] median / max");
            if (rest.Count > 0)
                foreach (var d in defs)
                {
                    var dd = new List<double>();
                    foreach (var r in rest)
                        if (TryPoseAt(runs[d.Name], r.From, out var a0) && TryPoseAt(runs[d.Name], r.To, out var a1))
                            dd.Add(Math.Abs(Wrap(a1.Th - a0.Th)) * 180 / Math.PI);
                    Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "  {0,-20} {1,6:F2} / {2,6:F2}", d.Name,
                        dd.Count == 0 ? double.NaN : Median(dd), dd.Count == 0 ? double.NaN : dd.Max()));
                }

            // ---- M11 alarmy
            Console.WriteLine();
            Console.Write("M11 ALARMY (bias kompasu > 15 deg po 10 s):");
            foreach (var d in defs)
            {
                var alarm = new CompassBiasAlarm();
                int n = 0;
                foreach (var s in runs[d.Name])
                {
                    if (double.IsNaN(s.Bc)) break;
                    var txt = alarm.Check(new RobotState { TimeStamp = s.T, SensorErrors = new[] { new SensorErrorEstimate(StateLayout.CompassBiasName, s.Bc, s.BcStd) } });
                    if (txt != null && alarm.Active) n++;
                }
                if (runs[d.Name].Count > 0 && !double.IsNaN(runs[d.Name][0].Bc)) Console.Write($"  {d.Name}: {n}");
            }
            Console.WriteLine();

            // ---- M3 hold-out
            if (holdoutSec > 0)
            {
                Console.WriteLine();
                Console.WriteLine($"M3 HOLD-OUT: bloky {holdoutSec:F0} s se vsim / {holdoutSec:F0} s BEZ GPS a bez koridoru (kompas zustava), dve faze posunute o blok; median |e| [deg] podle casu od zacatku bloku");
                DateTime tStart = gps[0].T;
                var hoDefs = defs.Where(d => d.Name.StartsWith("V0 ") || d.Name.StartsWith("V1 ") || d.Name.StartsWith("V4 tau")).ToList();
                var bins = new[] { (0.0, 30.0), (30.0, 60.0), (60.0, 1e9) };
                foreach (var d in hoDefs)
                {
                    var perBin = bins.Select(_ => new List<double>()).ToArray();
                    foreach (double offset in new[] { 0.0, holdoutSec })
                    {
                        bool Hold(DateTime t)
                        {
                            double u = (t - tStart).TotalSeconds + offset;
                            return u >= 0 && (u % (2 * holdoutSec)) >= holdoutSec;
                        }
                        double SinceHold(DateTime t) => ((t - tStart).TotalSeconds + offset) % (2 * holdoutSec) - holdoutSec;
                        var msgs = ctx.Msgs.Where(m => !(m is RoadCorridorMsg rc && Hold(rc.TimeStamp))).ToList();
                        var s = RunVariant(d.Name, d.Send, c, ctx.Origin, ctx.Net, ctx.MaxEdge, msgs,
                                           keep: m => !(Hold(m.TimeStamp) && m.Source.StartsWith("GPS/")), tweak: d.Tweak).Samples;
                        foreach (var pt in pts)
                        {
                            if (!Hold(pt.T) || !TryPoseAt(s, pt.T, out var q)) continue;
                            double since = SinceHold(pt.T);
                            for (int k = 0; k < bins.Length; k++)
                                if (since >= bins[k].Item1 && since < bins[k].Item2) perBin[k].Add(Math.Abs(Wrap(q.Th - pt.Disp)) * 180 / Math.PI);
                        }
                    }
                    Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "  {0,-20} {1}", d.Name,
                        string.Join("  ", Enumerable.Range(0, bins.Length).Where(k => bins[k].Item2 < 1e8 || perBin[k].Count > 0).Select(k =>
                            string.Format(CultureInfo.InvariantCulture, "{0:F0}-{1}: {2,6:F2} (n {3})", bins[k].Item1,
                                bins[k].Item2 > 1e8 ? "" : bins[k].Item2.ToString("F0", CultureInfo.InvariantCulture),
                                perBin[k].Count == 0 ? double.NaN : Median(perBin[k]), perBin[k].Count)))));
                }
            }

            // ---- odhad biasu po minutach (V1) proti empirickemu rozporu
            Console.WriteLine();
            Console.WriteLine("BIAS KOMPASU V1 PO MINUTACH [deg]: odhad / sigma a empiricky rozpor IMU yaw - smer posunu GPS, oboji v TYCHZ bodech jizdy (p50);");
            Console.WriteLine("  z = (odhad - emp) / sqrt(sigma^2 + SE^2), SE = robustni sd / sqrt(n_eff), n_eff = max(1, pokryti / 20 s); minuty s pokrytim < 20 s se vynechaji");
            var v1 = runs["V1 bc 4/600"];
            if (v1.Count > 0)
            {
                DateTime first = v1[0].T, last = v1[^1].T;
                var zs = new List<double>();
                for (DateTime b = first; b < last; b = b.AddMinutes(1))
                {
                    DateTime bEnd = b.AddMinutes(1);
                    // Odhad i empirie v tychz bodech jizdy - median odhadu pres celou minutu by michal
                    // stani (zmrazeny odhad) s jizdou, ze ktere je empirie.
                    var par = new List<(double Bc, double Sg, double Emp)>();
                    foreach (var p in pts)
                    {
                        if (p.T < b || p.T >= bEnd || !TryPoseAt(v1, p.T, out var q) || double.IsNaN(q.Bc)) continue;
                        double em = Wrap(ImuAt(p.T) - p.Disp) * 180 / Math.PI;
                        if (double.IsNaN(em)) continue;
                        par.Add((q.Bc * 180 / Math.PI, q.BcStd * 180 / Math.PI, em));
                    }
                    var s = v1.Where(x => x.T >= b && x.T < bEnd && !double.IsNaN(x.Bc)).ToList();
                    if (s.Count == 0) continue;
                    // Pokryti: GPS fixy jsou 10 Hz, takze bod jizdy ~ 0,1 s. Jeden nezavisly vzorek
                    // reference na 2 tau, tau GPS kurzu ~10 s (doc/ekf-fusion.md, 12. 9. 2026).
                    double pokryti = par.Count * 0.1;
                    string empTxt = "        -";
                    double bc = par.Count > 0 ? Median(par.Select(x => x.Bc).ToList()) : Median(s.Select(x => x.Bc * 180 / Math.PI).ToList());
                    double sg = par.Count > 0 ? Median(par.Select(x => x.Sg).ToList()) : Median(s.Select(x => x.BcStd * 180 / Math.PI).ToList());
                    if (pokryti >= 20)
                    {
                        double em = Median(par.Select(x => x.Emp).ToList());
                        var es = new Stats("e"); foreach (var x in par) es.Add(x.Emp);
                        double nEff = Math.Max(1, pokryti / 20);
                        double se = Sd(es) / Math.Sqrt(nEff);
                        double z = (bc - em) / Math.Sqrt(sg * sg + se * se);
                        zs.Add(z);
                        empTxt = string.Format(CultureInfo.InvariantCulture, "{0,7:F2} ({1,4}, n_eff {2:F1})  z {3,5:F2}", em, par.Count, nEff, z);
                    }
                    Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "  {0,4:F0}  {1:HH:mm:ss}  {2,7:F2} / {3,5:F2}   {4}",
                        (b - first).TotalMinutes, b, bc, sg, empTxt));
                }
                if (zs.Count >= 3)
                {
                    var zst = new Stats("z"); foreach (var z in zs) zst.Add(z);
                    Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "  sd(z) {0:F2} pres {1} minut (poctive ~1; < 0,6 filtr pesimisticky, > 1,6 prehnane jisty)",
                        Math.Sqrt(zs.Sum(z => z * z) / zs.Count), zs.Count));
                }
            }

            Console.WriteLine();
            Console.WriteLine("NEMERI SE (zatim): M4 reference z koridoru, M7 chyba po obratce, M9 statistika koridoru, krizove X1/X2. M8: kompasab --jenm8.");
        }

        private static double Deg(double deg) => deg * Math.PI / 180;
    }
}
