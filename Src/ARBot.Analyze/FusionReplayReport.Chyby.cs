using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ARBot.Common.Devices;
using ARBot.Common.Fusion;
using ARBot.Common.Logs;
using ARBot.Common.Models;
using ARBot.Common.Runtime;

namespace ARBot.Analyze
{
    public static partial class FusionReplayReport
    {
        /// <summary>
        /// <b>A/B chybovych stavu senzoru nad JEDNOU jizdou</b> (<c>chybyab</c>; faze 1
        /// doc/plan-ekf-chyby-senzoru.md, tema <c>lok-bias-senzoru-jako-stav-ekf</c>). Fuze se
        /// prehraje ze zaznamenanych senzoru ve ctyrech variantach — jak jelo, + detekce klidu
        /// (<c>ekfstill</c>), + bias gyra (<c>ekfgyrobias</c>), oboji — a kazda vidi tataz data.
        ///
        /// <para><b>Meritka:</b></para>
        /// <list type="number">
        ///   <item>Kurz proti <b>smeru posunu GPS polohy</b> (jako <c>compassab</c>): nezavisla
        ///   reference, dokud GPS poloha jde do fuze se sigmou desitek metru.</item>
        ///   <item><b>Kurz bez absolutnich referenci</b>: od <c>t0</c> (polovina bodu mereni, nebo
        ///   <c>--dr=</c> sekund od zacatku) se zahodi absolutni kurz z IMU (<c>IMU/heading</c>,
        ///   <c>IMU/fieldheading</c>; <see cref="MeasurementSources.IsAbsoluteImuHeading"/>), cele GPS (poloha se
        ///   sigmou 30 m kurz po minutach taky drzi), koridor, <c>Odo/rate</c> a <c>VIO/yawrate</c>,
        ///   takze kurz nese jen integral gyra (<c>Odo/still</c> v klidu zustava, tam je ω = 0
        ///   pravda). Jeho ujizdeni proti smeru posunu GPS v °/min je primo chyba biasu gyra, se
        ///   kterym fuze integrovala — tady je videt, kolik odhad biasu dava.</item>
        ///   <item><b>Bias gyra v case</b> proti medianu kompenzovaneho gyra v oknech klidu (kola
        ///   stoji ≥ 2 s, gyro bez otaceni) — v klidu je gyro primo bias. S <c>ekfstill</c> se
        ///   z tychz oken bias uci, takze tam to neni nezavisle; za jizdy (mezi okny) ano.</item>
        /// </list>
        /// </summary>
        public static void RunSensorErrorAB(RecordFile rec, string mapOverride, double maxEdgeArg,
                                            double minSpeed, double drStartSec)
        {
            var ctx = Prepare(rec, mapOverride, maxEdgeArg, null);
            if (ctx == null) return;
            var c = ctx.C;
            var fbase = BuildFusionConfig(c, ctx.Origin);
            bool drove = GetB(c, "corridor", false) && GetB(c, "corridorsend", false);
            Console.WriteLine($"jelo s: ekfgyrobias={(fbase.GyroBiasState ? "true" : "false")}, "
                              + $"ekfstill={(fbase.StillRateStd > 0 ? "true" : "false")}, koridor do fuze {(drove ? "ano" : "NE")}");

            // ---- reference: smer posunu GPS polohy
            var gps = ctx.Msgs.OfType<GPSState>().Where(g => g.IsFixed && DefaultMeasurementMapper.PositionRejectReason(g, fbase) == null)
                         .OrderBy(g => g.TimeStamp)
                         .Select(g => { var q = ctx.Origin.ToLocal(g.Latitude, g.Longitude);
                                        return (T: g.TimeStamp, X: (double)q.X, Y: (double)q.Y, V: g.Speed ?? g.DynamicSpeed, Cog: g.DynamicOrientation); })
                         .ToList();
            var pts = HeadingPoints(gps, minSpeed);
            Console.WriteLine($"bodu mereni kurzu (GPS fix za jizdy >= {minSpeed:F1} m/s, primocare): {pts.Count}");
            if (pts.Count < 20) { Console.WriteLine("malo bodu - zaznam bez jizdy nebo bez GPS"); return; }

            // ---- okna klidu z kol + kompenzovane gyro v nich (nezavisle na mapperu)
            var rest = RestWindows(ctx.Msgs, fbase);
            Console.WriteLine($"okna klidu (kola stoji >= 2 s, gyro bez otaceni): {rest.Count}, "
                              + $"celkem {rest.Sum(r => (r.To - r.From).TotalSeconds):F0} s");
            foreach (var r in rest.Where(r => (r.To - r.From).TotalSeconds >= 10))
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "  {0:HH:mm:ss}-{1:HH:mm:ss} ({2,4:F0} s): gyro p50 {3,7:F1} deg/h (n {4})",
                    r.From, r.To, (r.To - r.From).TotalSeconds, r.GyroMedian * 180 / Math.PI * 3600, r.N));

            // Syrove gyro jen kdyz ho zaznam nese (IMUState od 24. 9. 2026).
            bool maSyrove = ctx.Msgs.OfType<IMUState>().Any(m => m.AngularVelocityRaw.HasValue);
            var variants = new List<(string Name, bool Bias, bool Still, bool Raw)>
            {
                ("jak jelo", fbase.GyroBiasState, fbase.StillRateStd > 0, false),
                ("+ klid", fbase.GyroBiasState, true, false),
                ("+ bias gyra", true, fbase.StillRateStd > 0, false),
                ("bias + klid", true, true, false),
            };
            if (maSyrove) variants.Add(("SYROVE+b+k", true, true, true));
            else Console.WriteLine("(zaznam nenese syrove gyro - varianta SYROVE se vynecha)");
            void Tweak(FusionConfig f, bool bias, bool still, bool raw)
            {
                f.GyroBiasState = bias;
                f.StillRateStd = still ? FusionConfig.StillRateStdDefault : 0;
                f.GyroUseRaw = raw;
                // Offset syroveho gyra je tisice °/h (14. 10. 2026: az 5 400 °/h pri 51 °C).
                if (raw) f.GyroBiasInitStd = 0.03;
            }

            // ---- 1. kurz za bezneho prehrani
            var runs = new List<(string Name, Variant V, int StillOk, int StillGated)>();
            foreach (var (name, bias, still, raw) in variants)
            {
                int ok = 0, gated = 0;
                var v = RunVariant(name, drove, c, ctx.Origin, ctx.Net, ctx.MaxEdge, ctx.Msgs,
                                   tweak: f => Tweak(f, bias, still, raw),
                                   onEngine: e => e.OnMeasurement = mi =>
                                   {
                                       // Jen konecne verdikty; TooOld (pred zakladem filtru) neni brana.
                                       if (mi.Source != "Odo/still") return;
                                       if (mi.Verdict == MeasurementVerdict.Accepted) ok++;
                                       else if (mi.Verdict == MeasurementVerdict.GatedOut) gated++;
                                   });
                runs.Add((name, v, ok, gated));
            }

            Console.WriteLine();
            {
                var dh = new Stats("|kurz replay - zaznam| [deg]");
                foreach (var r in ctx.Recorded)
                    if (TryPoseAt(runs[0].V.Samples, r.T, out var q)) dh.Add(Math.Abs(Wrap(q.Th - r.Th)) * 180 / Math.PI);
                Console.WriteLine("OVERENI MERIDLA (varianta 'jak jelo' proti RobotStateMsg): " + dh.Line("deg"));
            }

            Console.WriteLine();
            Console.WriteLine("1. KURZ PROTI SMERU POSUNU GPS POLOHY [deg]  (e = kurz - reference; p50 / prumer / sd / p90 |e|)");
            foreach (var (name, v, ok, gated) in runs)
            {
                var e = new Stats("e"); var a = new Stats("a");
                foreach (var pt in pts)
                {
                    if (!TryPoseAt(v.Samples, pt.T, out var q)) continue;
                    double ed = Wrap(q.Th - pt.Disp) * 180 / Math.PI;
                    e.Add(ed); a.Add(Math.Abs(ed));
                }
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "  {0,-12} n {1,5}   {2,6:F2} / {3,6:F2} / {4,5:F2} / {5,5:F2}   Odo/still prijato {6}, zahozeno branou {7}",
                    name, e.Count, e.Median, e.Mean, Sd(e), a.Percentile(90), ok, gated));
            }

            // ---- 2. kurz bez absolutnich referenci od t0
            DateTime tStart = ctx.Msgs.Count > 0 ? ctx.Msgs.Min(m => (m as SensorStateBase)?.TimeStamp ?? DateTime.MaxValue) : default;
            // Vychozi t0 = polovina bodu mereni: prvni pulku jizdy se fuze uci (jak jela), druhou
            // integruje jen gyro. Do t0 vsechno jako v jizde, od t0 bez kompasu, bez CELEHO GPS
            // (poloha se sigmou 30 m kurz po minutach taky drzi), bez koridoru a bez Odo/rate (kola
            // nesou ~6 % ω a v zatackach o 3-7 % preotaci, to by sum zakrylo). Odo/still zustava:
            // v klidu je ω = 0 pravda.
            DateTime t0 = drStartSec > 0 ? tStart.AddSeconds(drStartSec) : pts[pts.Count / 2].T;
            Console.WriteLine();
            Console.WriteLine($"2. KURZ BEZ ABSOLUTNICH REFERENCI od {t0:HH:mm:ss} (do t0 jak jelo; od t0 bez absolutniho kurzu z IMU (IMU/heading, IMU/fieldheading), GPS, koridoru a Odo/rate)");
            Console.WriteLine("   e = kurz - smer posunu GPS; median za minutu od t0 a sklon (nejmensi ctverce) = chyba biasu, se kterou fuze integrovala");
            var msgsDr = ctx.Msgs.Where(m => !(m is RoadCorridorMsg rc && rc.TimeStamp >= t0)).ToList();
            var drRows = new List<(string Name, List<(double Min, double E)> E)>();
            foreach (var (name, bias, still, raw) in variants)
            {
                var v = RunVariant(name, drove, c, ctx.Origin, ctx.Net, ctx.MaxEdge, msgsDr,
                                   keep: m => m.TimeStamp < t0 || (!MeasurementSources.IsAbsoluteImuHeading(m.Source) && m.Source != "Odo/rate"
                                                                   && m.Source != "VIO/yawrate" && !m.Source.StartsWith("GPS/")),
                                   tweak: f => Tweak(f, bias, still, raw));
                int i0 = v.Samples.FindIndex(x => x.T >= t0);
                var at0 = i0 >= 0 ? v.Samples[i0] : default;
                if (i0 >= 0 && !double.IsNaN(at0.Bg))
                    Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "   {0}: bias gyra v t0 {1:F1} +- {2:F1} deg/h",
                        name, at0.Bg * 180 / Math.PI * 3600, at0.BgStd * 180 / Math.PI * 3600));
                var list = new List<(double Min, double E)>();
                foreach (var pt in pts)
                {
                    if (pt.T < t0 || !TryPoseAt(v.Samples, pt.T, out var q)) continue;
                    list.Add(((pt.T - t0).TotalMinutes, Wrap(q.Th - pt.Disp) * 180 / Math.PI));
                }
                drRows.Add((name, list));
            }
            int maxMin = drRows.Max(r => r.E.Count == 0 ? 0 : (int)Math.Floor(r.E.Max(x => x.Min)));
            Console.Write("  varianta       sklon [deg/min] (≈ deg/h biasu /60)");
            for (int k = 0; k <= Math.Min(maxMin, 14); k++) Console.Write($"  {k,3}. min");
            Console.WriteLine();
            foreach (var (name, list) in drRows)
            {
                Console.Write(string.Format(CultureInfo.InvariantCulture, "  {0,-12} {1,9}            ", name,
                    list.Count < 10 ? "-" : Slope(list).ToString("F2", CultureInfo.InvariantCulture)));
                for (int k = 0; k <= Math.Min(maxMin, 14); k++)
                {
                    var s = list.Where(x => x.Min >= k && x.Min < k + 1).Select(x => x.E).ToList();
                    Console.Write(s.Count == 0 ? "         -" : string.Format(CultureInfo.InvariantCulture, " {0,9:F1}", Median(s)));
                }
                Console.WriteLine();
            }
            Console.WriteLine("  (sklon 1 deg/min = 60 deg/h chyby biasu; rozptyl kolem nej je sum smeru posunu GPS)");

            // ---- 3. bias gyra v case
            Console.WriteLine();
            Console.WriteLine("3. BIAS GYRA Z FUZE [deg/h] po minutach (p50 odhadu / sigma) a gyro v oknech klidu v te minute");
            var withBias = runs.Where(r => r.V.Samples.Any(s => !double.IsNaN(s.Bg))).ToList();
            if (withBias.Count == 0) { Console.WriteLine("  (zadna varianta stav nema)"); return; }
            DateTime first = withBias[0].V.Samples[0].T;
            DateTime last = withBias[0].V.Samples[^1].T;
            Console.Write("  minuta  cas      ");
            foreach (var r in withBias) Console.Write($"  {r.Name,-20}");
            Console.WriteLine("  gyro v klidu");
            for (DateTime b = first; b < last; b = b.AddMinutes(1))
            {
                DateTime bEnd = b.AddMinutes(1);
                Console.Write($"  {(b - first).TotalMinutes,5:F0}  {b:HH:mm:ss}");
                foreach (var r in withBias)
                {
                    var s = r.V.Samples.Where(x => x.T >= b && x.T < bEnd && !double.IsNaN(x.Bg)).ToList();
                    Console.Write(s.Count == 0 ? "  -                   " : string.Format(CultureInfo.InvariantCulture,
                        "  {0,8:F1} / {1,7:F1}   ", Median(s.Select(x => x.Bg * 180 / Math.PI * 3600).ToList()),
                        Median(s.Select(x => x.BgStd * 180 / Math.PI * 3600).ToList())));
                }
                var rw = rest.Where(x => x.From < bEnd && x.To > b).ToList();
                Console.WriteLine(rw.Count == 0 ? "  -" : "  " + string.Join(", ", rw.Select(x =>
                    string.Format(CultureInfo.InvariantCulture, "{0:F1} ({1:F0} s)", x.GyroMedian * 180 / Math.PI * 3600, (x.To - x.From).TotalSeconds))));
            }
        }

        /// <summary>Okno klidu: kola stoji, gyro bez otaceni; median kompenzovaneho gyra Z [rad/s].</summary>
        private sealed class RestWindow
        {
            public DateTime From, To;
            public double GyroMedian;
            public int N;
        }

        /// <summary>
        /// Okna, kdy obe kola stoji aspon 2 s (s 0,5 s rezervou po zastaveni), a median osy Z
        /// kompenzovaneho gyra v nich. Okno se vyradi, kdyz prumer gyra za kterychkoli 0,5 s prekroci
        /// mez klidu (<see cref="FusionConfig.StillGyroMaxRate"/>) — robotem se otacelo rukou. Je to
        /// tataz podminka jako detekce klidu v mapperu; median pres cele okno by kratke otoceni
        /// o desitky stupnu prehlidl.
        /// </summary>
        private static List<RestWindow> RestWindows(List<Message> msgs, FusionConfig f)
        {
            var still = new List<(DateTime From, DateTime To)>();
            DateTime? od = null, posledni = null;
            foreach (var m in msgs.OfType<MotorStateBase>())
            {
                if (!m.HasMeasurement) continue;
                bool st = Math.Abs(m.LeftWheelSpeed) < f.StillWheelMaxSpeed && Math.Abs(m.RightWheelSpeed) < f.StillWheelMaxSpeed;
                if (st) { od ??= m.TimeStamp; posledni = m.TimeStamp; }
                else
                {
                    if (od.HasValue && (posledni.Value - od.Value).TotalSeconds >= 2.5)
                        still.Add((od.Value.AddSeconds(0.5), posledni.Value));
                    od = null;
                }
            }
            if (od.HasValue && (posledni.Value - od.Value).TotalSeconds >= 2.5)
                still.Add((od.Value.AddSeconds(0.5), posledni.Value));

            var gyro = msgs.OfType<IMUState>().Where(m => m.HasAbsoluteHeading && m.AngularVelocity.HasValue)
                           .Select(m => (T: m.TimeStamp, W: (double)m.AngularVelocity.Value.Z)).OrderBy(g => g.T).ToList();
            var outList = new List<RestWindow>();
            int gi = 0;
            foreach (var (from, to) in still)
            {
                while (gi < gyro.Count && gyro[gi].T < from) gi++;
                var w = new List<double>();
                for (int k = gi; k < gyro.Count && gyro[k].T <= to; k++) w.Add(gyro[k].W);
                if (w.Count < 50) continue;
                double med = Median(w);
                if (Math.Abs(med) > f.StillGyroMaxRate) continue;
                if (OtaceniVOkne(gyro, gi, to, f)) continue;
                outList.Add(new RestWindow { From = from, To = to, GyroMedian = med, N = w.Count });
            }
            return outList;
        }

        /// <summary>Prekroci prumer gyra za kterychkoli <see cref="FusionConfig.StillGyroWindowSec"/> mez klidu?</summary>
        private static bool OtaceniVOkne(List<(DateTime T, double W)> gyro, int from, DateTime to, FusionConfig f)
        {
            double sum = 0; int lo = from;
            for (int k = from; k < gyro.Count && gyro[k].T <= to; k++)
            {
                sum += gyro[k].W;
                while ((gyro[k].T - gyro[lo].T).TotalSeconds > f.StillGyroWindowSec) sum -= gyro[lo++].W;
                int n = k - lo + 1;
                if (n >= 10 && Math.Abs(sum / n) > f.StillGyroMaxRate) return true;
            }
            return false;
        }

        private static double Median(List<double> v)
        {
            if (v.Count == 0) return double.NaN;
            var s = v.OrderBy(x => x).ToList();
            int n = s.Count;
            return n % 2 == 1 ? s[n / 2] : 0.5 * (s[n / 2 - 1] + s[n / 2]);
        }

        /// <summary>Sklon nejmensich ctvercu e(t) [deg/min].</summary>
        private static double Slope(List<(double Min, double E)> p)
        {
            double mx = p.Average(x => x.Min), my = p.Average(x => x.E);
            double sxy = p.Sum(x => (x.Min - mx) * (x.E - my)), sxx = p.Sum(x => (x.Min - mx) * (x.Min - mx));
            return sxx > 0 ? sxy / sxx : double.NaN;
        }
    }
}
