using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ARBot.Common.Devices;
using ARBot.Common.Fusion;
using ARBot.Common.Runtime;

namespace ARBot.Analyze
{
    public static partial class FusionReplayReport
    {
        /// <summary>
        /// <b>A/B naklonu ve stavu EKF a kurzu z magnetometru nad JEDNOU jizdou</b> (<c>naklonab</c>, faze 5
        /// doc/plan-ekf-faze5-naklony.md § 12). Fuze se prehraje ze zaznamenanych senzoru ve variantach:
        /// V0 jak jelo, V1 + bias kompasu, T naklon ve stavu (kurz dal z VN yaw), F kurz z pole
        /// s komplementarnim filtrem (5a), S kurz z pole s naklonem ve stavu (5b), kazda i s biasem
        /// kompasu, a citlivost 5b na nahodnou prochazku naklonu a podlahu sigmy akcelerometru.
        /// Varianty „-h“ jsou bez <c>GPS/heading</c> a <c>GPS/speed</c> (reference je z tehoz prijimace),
        /// „-nc“ bez koridoru.
        ///
        /// <para><b>Meritka:</b> chyba kurzu fuze proti Doppler kurzu GPS (R_D) na primych usecich
        /// (<see cref="HeadingPoints"/>): p50, robustni sd, p90 |e|, rozpeti minutovych medianu a rozdil
        /// proti zakladu (V0, resp. V1 u variant s biasem); M10 shoda V0 se zaznamem. Radky
        /// <c>NA|…</c> jsou pro souhrn pres vic zaznamu.</para>
        /// </summary>
        public static void RunTiltAB(RecordFile rec, string jmeno, string mapOverride, double maxEdgeArg, double minSpeed, string setText = null)
        {
            var ctx = Prepare(rec, mapOverride, maxEdgeArg, setText);
            if (ctx == null) return;
            var c = ctx.C;
            var fbase = BuildFusionConfig(c, ctx.Origin);
            bool drove = GetB(c, "corridor", false) && GetB(c, "corridorsend", false);
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "jelo s: ekfcompassbias={0}, ekftilt={1}, imuheadingsrc={2}, koridor do fuze {3}",
                fbase.CompassBiasState, fbase.TiltState, fbase.CompassHeadingSource, drove ? "ano" : "NE"));

            var gps = ctx.Msgs.OfType<GPSState>().Where(g => g.IsFixed && DefaultMeasurementMapper.PositionRejectReason(g, fbase) == null)
                         .OrderBy(g => g.TimeStamp)
                         .Select(g => { var q = ctx.Origin.ToLocal(g.Latitude, g.Longitude);
                                        return (T: g.TimeStamp, X: (double)q.X, Y: (double)q.Y, V: g.Speed ?? g.DynamicSpeed, Cog: g.DynamicOrientation); })
                         .ToList();
            var pts = HeadingPoints(gps, minSpeed).Where(p => p.Cog.HasValue).ToList();
            Console.WriteLine($"bodu Doppler kurzu (>= {minSpeed:F1} m/s, primocare): {pts.Count}");
            if (pts.Count < 20) { Console.WriteLine("malo bodu - zaznam bez jizdy nebo bez GPS"); return; }

            static bool BezGpsKurzu(ARBot.Common.Fusion.IMeasurement m) => m.Source != "GPS/heading" && m.Source != "GPS/speed";
            void Bc(FusionConfig f) => f.CompassBiasState = true;
            void Fld(FusionConfig f) => f.CompassHeadingSource = ImuHeadingSource.Field;
            void Tilt(FusionConfig f) => f.TiltState = true;
            var defs = new List<(string Name, bool Send, Action<FusionConfig> Tweak, Func<ARBot.Common.Fusion.IMeasurement, bool> Keep, string Base)>
            {
                ("V0 jak jelo", drove, null, null, null),
                ("V1 bc", drove, f => Bc(f), null, "V0 jak jelo"),
                ("T naklon", drove, f => Tilt(f), null, "V0 jak jelo"),
                ("F pole", drove, f => Fld(f), null, "V0 jak jelo"),
                ("F+bc", drove, f => { Fld(f); Bc(f); }, null, "V1 bc"),
                ("S pole+naklon", drove, f => { Fld(f); Tilt(f); }, null, "V0 jak jelo"),
                ("S+bc", drove, f => { Fld(f); Tilt(f); Bc(f); }, null, "V1 bc"),
                ("S+bc rw 0.002", drove, f => { Fld(f); Tilt(f); Bc(f); f.TiltAngleRandomWalk = 0.002; }, null, "V1 bc"),
                ("S+bc rw 0.02", drove, f => { Fld(f); Tilt(f); Bc(f); f.TiltAngleRandomWalk = 0.02; }, null, "V1 bc"),
                // Rychlost sledovani akcelerometru ridi CWNA TiltAngAccelStd, ne rw (revize 25. 11. 2026):
                // 5 -> tau ~0,36 s, 1 -> ~0,9 s, 0,5 -> ~1 s (jako Kp 1 u 5a).
                ("S+bc sa 1", drove, f => { Fld(f); Tilt(f); Bc(f); f.TiltAngAccelStd = 1.0; }, null, "V1 bc"),
                ("S+bc sa 0.5", drove, f => { Fld(f); Tilt(f); Bc(f); f.TiltAngAccelStd = 0.5; }, null, "V1 bc"),
                ("S+bc acc 0.5", drove, f => { Fld(f); Tilt(f); Bc(f); f.TiltAccStdFloor = Deg(0.5); }, null, "V1 bc"),
                ("S+bc acc 3", drove, f => { Fld(f); Tilt(f); Bc(f); f.TiltAccStdFloor = Deg(3); }, null, "V1 bc"),
                ("V1-h", drove, f => Bc(f), BezGpsKurzu, null),
                ("F+bc-h", drove, f => { Fld(f); Bc(f); }, BezGpsKurzu, "V1-h"),
                ("S+bc-h", drove, f => { Fld(f); Tilt(f); Bc(f); }, BezGpsKurzu, "V1-h"),
            };
            if (drove)
            {
                defs.Add(("V1-nc", false, f => Bc(f), null, null));
                defs.Add(("F+bc-nc", false, f => { Fld(f); Bc(f); }, null, "V1-nc"));
                defs.Add(("S+bc-nc", false, f => { Fld(f); Tilt(f); Bc(f); }, null, "V1-nc"));
            }
            var runs = new Dictionary<string, List<Sample>>();
            foreach (var d in defs)
                runs[d.Name] = RunVariant(d.Name, d.Send, c, ctx.Origin, ctx.Net, ctx.MaxEdge, ctx.Msgs, keep: d.Keep, tweak: d.Tweak).Samples;

            Console.WriteLine();
            {
                var dh = new Stats("|kurz replay - zaznam| [deg]");
                foreach (var r in ctx.Recorded)
                    if (TryPoseAt(runs["V0 jak jelo"], r.T, out var q)) dh.Add(Math.Abs(Wrap(q.Th - r.Th)) * 180 / Math.PI);
                Console.WriteLine("M10 OVERENI MERIDLA (V0 proti RobotStateMsg): " + dh.Line("deg"));
            }

            (Stats E, Stats A, List<double> Min) Score(List<Sample> s)
            {
                var e = new Stats("e"); var a = new Stats("a");
                var minuty = new Dictionary<long, Stats>();
                foreach (var pt in pts)
                {
                    if (!TryPoseAt(s, pt.T, out var q)) continue;
                    double ed = Wrap(q.Th - pt.Cog.Value) * 180 / Math.PI;
                    e.Add(ed); a.Add(Math.Abs(ed));
                    long mk = pt.T.Ticks / TimeSpan.TicksPerMinute;
                    if (!minuty.TryGetValue(mk, out var st)) minuty[mk] = st = new Stats("m");
                    st.Add(ed);
                }
                return (e, a, minuty.Values.Where(st => st.Count >= 50).Select(st => st.Median).ToList());
            }
            var scores = defs.ToDictionary(d => d.Name, d => Score(runs[d.Name]));
            Console.WriteLine();
            Console.WriteLine("N2 KURZ FUZE PROTI DOPPLER KURZU GPS [deg] (e = kurz - reference)");
            Console.WriteLine("  varianta            n     p50    sd    p90|e|  min.rozpeti   d|p50|  dp90|e|   (d = proti zakladu; zaporne = lepsi)");
            foreach (var d in defs)
            {
                var (e, a, mins) = scores[d.Name];
                string dp = "     -        -";
                double dp50 = double.NaN, dp90 = double.NaN;
                if (d.Base != null && scores.TryGetValue(d.Base, out var b0))
                {
                    dp50 = Math.Abs(e.Median) - Math.Abs(b0.E.Median);
                    dp90 = a.Percentile(90) - b0.A.Percentile(90);
                    dp = string.Format(CultureInfo.InvariantCulture, "{0,7:F2}  {1,7:F2}", dp50, dp90);
                }
                double rozp = mins.Count > 0 ? mins.Max() - mins.Min() : double.NaN;
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "  {0,-17} {1,5}  {2,6:F2}  {3,5:F2}  {4,6:F2}   {5,9:F2}   {6}",
                    d.Name, e.Count, e.Median, Sd(e), a.Percentile(90), rozp, dp));
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "NA|{0}|{1}|{2}|{3:F2}|{4:F2}|{5:F2}|{6:F2}|{7:F2}|{8:F2}",
                    jmeno, d.Name, e.Count, e.Median, Sd(e), a.Percentile(90), rozp, dp50, dp90));
            }
            Console.WriteLine("  (Doppler kurz je ze stejneho prijimace jako GPS/heading ve fuzi; nezavisle jsou jen varianty -h.)");
        }
    }
}
