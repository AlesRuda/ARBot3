using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ARBot.Common.Common;
using ARBot.Common.Devices;
using ARBot.Common.Fusion;
using ARBot.Common.Localization;
using ARBot.Common.Logs;
using ARBot.Common.Models;
using ARBot.Common.Runtime;

namespace ARBot.Analyze
{
    public static partial class FusionReplayReport
    {
        /// <summary>
        /// <b>M8: kolik chyby reference z koridoru skonci v biasu kompasu</b> (<c>kompasab --jenm8</c>;
        /// otazka O4 ve fazi 2 doc/plan-ekf-chyby-senzoru.md). Ctyri casti, kazda proti necemu jinemu:
        /// <list type="number">
        /// <item><b>Prenos (znama odpoved):</b> fuze se prehraje s chybou azimutu mapy vnesenou do
        /// koridoru — usek pootoceny o δ kolem sveho stredu, takze se zmeni kurz i pricne merenie jako
        /// u skutecne chyby mapy. Vzory: vsude +δ, vsude +5° (linearita, Soft brana), ±δ podle useku
        /// (chyba se meni na prechodu); navic +δ jen do kurzu (jako natoceni kamery, pricne merenie
        /// ho stahuje zpet). Meri se, kolik z ni skonci v biasu a v kurzu — s koridorem, v mezerach
        /// bez nej a v klidu (prvnich 30 s stani a dal). Bez biasu (V0) i s nim (V1).</item>
        /// <item><b>Velikost chyby mezi useky, bez GPS:</b> skok <c>kurz koridoru − ∫gyro</c> na prechodu
        /// mezi useky. Kontrolou je tentyz skok uvnitr useku se stejnou stavbou oken (mezera, odstup
        /// 7 s od kraju useku kvuli pohledu kamery dopredu). Bias gyra za jizdy se bere z GPS (sklon
        /// <c>smer posunu − ∫gyro</c> pres celou jizdu), ne z mapy.</item>
        /// <item><b>Skok biasu na prechodu</b> ve V1 a ve V2 (bez koridoru, negativni kontrola).</item>
        /// <item><b>Spolecny posun</b> (natoceni kamer, otoceni mapy) proti GPS, ktery prechody nevidi.</item>
        /// </list>
        /// <para>Strojove radky <c>M8A|</c>, <c>M8T|</c>, <c>M8N|</c>, <c>M8C|</c>, <c>M8G|</c> jsou pro
        /// souhrn pres jizdy.</para>
        /// </summary>
        public static void RunCompassBiasM8(RecordFile rec, string ride, string mapOverride, double maxEdgeArg,
                                            double minSpeed, string setText, double deltaDeg)
        {
            var ctx = Prepare(rec, mapOverride, maxEdgeArg, setText);
            if (ctx == null) return;
            var c = ctx.C;
            var fbase = BuildFusionConfig(c, ctx.Origin);
            bool drove = GetB(c, "corridor", false) && GetB(c, "corridorsend", false);
            Console.WriteLine("koridor: " + string.Join(" ", new[] { "corridor", "corridorsend", "corridorheadingstd", "corridorhz",
                "corridorheadingslew", "corridorslew", "corridorseekback", "corridorposlimit", "corridorsingle", "assocfloorhdg",
                "assock", "assocfloorlong" }.Select(k => k + "=" + Get(c, k, "-"))) + Inv($"; maxedge {ctx.MaxEdge:F0} m"));
            if (!drove) { Console.WriteLine("M8: koridor do fuze nejde (corridor/corridorsend) - neni co merit."); return; }

            double d = Deg(deltaDeg);
            Action<FusionConfig> bc = f => f.CompassBiasState = true;
            Action<FusionConfig> nobc = f => f.CompassBiasState = false;   // V0 bez biasu i u zaznamu, ktery jel s nim
            Func<DateTime, long, double, double> glob = (t, w, a) => d, glob5 = (t, w, a) => Deg(5),
                seg = (t, w, a) => SignOfSegment(w, a) * d;
            var defs = new (string Name, bool Send, Action<FusionConfig> Tweak, Func<DateTime, long, double, double> Off, bool Only)[]
            {
                ("V0", true, nobc, null, false), ("V1", true, bc, null, false),
                ("V0+g", true, nobc, glob, false), ("V1+g", true, bc, glob, false), ("V1+g5", true, bc, glob5, false),
                ("V0+seg", true, nobc, seg, false), ("V1+seg", true, bc, seg, false),
                ("V0+h", true, nobc, glob, true), ("V1+h", true, bc, glob, true),
                ("V2", false, bc, null, false),
            };
            var vr = new Dictionary<string, Variant>();
            foreach (var df in defs)
                vr[df.Name] = RunVariant(df.Name, df.Send, c, ctx.Origin, ctx.Net, ctx.MaxEdge, ctx.Msgs,
                                         tweak: df.Tweak, headingOffset: df.Off, headingOffsetOnly: df.Only);
            Console.WriteLine("mereni kurzu z koridoru do fuze / prijatych cyklu: " + string.Join(", ",
                defs.Select(df => $"{df.Name} {vr[df.Name].Corridor.Out.Count(o => o.Heading)}/{vr[df.Name].Corridor.OkCycles.Count}"))
                + "; bez nalezeneho stredu useku: " + string.Join(", ", defs.Where(df => df.Off != null)
                    .Select(df => $"{df.Name} {vr[df.Name].Corridor.MidpointMissing}")));

            var s1 = vr["V1"].Samples;
            if (vr["V1"].Corridor.Out.Count(o => o.Heading) == 0 || s1.Count == 0)
            { Console.WriteLine("M8: V1 neposlal zadne merenie kurzu z koridoru - neni co merit."); return; }
            var rest = RestWindows(ctx.Msgs, fbase);
            int iJizda = s1.FindIndex(s => Math.Abs(s.V) >= fbase.GpsMinSpeed);
            DateTime tUsazeno = iJizda < 0 ? DateTime.MaxValue : s1[iJizda].T.AddSeconds(120);
            List<DateTime> Emise(string name) => vr[name].Corridor.Out.Where(o => o.Heading).Select(o => o.T).OrderBy(t => t).ToList();

            // ================================================================ 1. PRENOS
            string[] cats = { "koridor", "mezera 10-60 s", "mezera > 60 s", "klid < 30 s", "klid >= 30 s" };
            Console.WriteLine();
            Console.WriteLine(Inv($"M8-1 PRENOS VNESENE CHYBY AZIMUTU MAPY (usek pootoceny o delta = {deltaDeg:F1} deg; podil = zmena / delta; od 120 s po rozjezdu):"));
            Console.WriteLine("  kategorie podle OBOU variant: koridor = obe meri do 2 s, mezera = ani jedna; seg jen po >= 30 s stejneho znamenka");
            Console.WriteLine("  dvojice            kategorie           n     kurz: p50   p10   p90     bias: p50   p10   p90");
            void Radek(string pair, string cat, Stats th, Stats bb, bool bias)
            {
                if (th.Count == 0) return;
                string bt = bias ? Inv($"{bb.Median,8:F2} {bb.Percentile(10),5:F2} {bb.Percentile(90),5:F2}") : "       -     -     -";
                Console.WriteLine(Inv($"  {pair,-18} {cat,-17} {th.Count,5}   {th.Median,8:F2} {th.Percentile(10),5:F2} {th.Percentile(90),5:F2}   {bt}"));
                Console.WriteLine(Inv($"M8A|{ride}|{pair}|{cat}|{th.Count}|{th.Median:F4}|{th.Percentile(10):F4}|{th.Percentile(90):F4}|")
                                  + (bias ? Inv($"{bb.Median:F4}|{bb.Percentile(10):F4}|{bb.Percentile(90):F4}") : "nan|nan|nan"));
            }
            void Prenos(string inj, string bas, bool bias, bool stridane)
            {
                var outInj = vr[inj].Corridor.Out.Where(o => o.Heading).OrderBy(o => o.T).ToList();
                var tInj = outInj.Select(o => o.T).ToList();
                var tBas = Emise(bas);
                // Zacatek behu stejneho znamenka pro kazde merenie (u stridaneho vzoru).
                var odZnamenka = new DateTime[outInj.Count];
                for (int k = 0; k < outInj.Count; k++)
                    odZnamenka[k] = k > 0 && Math.Sign(outInj[k].Offset) == Math.Sign(outInj[k - 1].Offset) ? odZnamenka[k - 1] : outInj[k].T;
                var th = cats.ToDictionary(k => k, _ => new Stats("th"));
                var bb = cats.ToDictionary(k => k, _ => new Stats("b"));
                string[] lagy = { "0-10 s", "10-30 s", "30-60 s", "> 60 s" };
                var thL = lagy.ToDictionary(k => k, _ => new Stats("th")); var bbL = lagy.ToDictionary(k => k, _ => new Stats("b"));
                int nesouhlas = 0;
                foreach (var sb in vr[bas].Samples)
                {
                    if (sb.T < tUsazeno) continue;
                    int k = LastAtOrBefore(tInj, sb.T);
                    if (k < 0 || outInj[k].Offset == 0) continue;
                    if (!TryPoseAt(vr[inj].Samples, sb.T, out var si)) continue;
                    double teI = (sb.T - tInj[k]).TotalSeconds, teB = SinceLast(tBas, sb.T);
                    string cat = null;
                    var okno = rest.FirstOrDefault(r => sb.T >= r.From && sb.T <= r.To);
                    if (okno != null) cat = (sb.T - okno.From).TotalSeconds < 30 ? "klid < 30 s" : "klid >= 30 s";
                    else if (Math.Abs(sb.V) >= fbase.GpsMinSpeed)
                    {
                        if (teI <= 2 && teB <= 2) cat = "koridor";
                        else if (teI > 10 && teB > 10 && teI <= 60 && teB <= 60) cat = "mezera 10-60 s";
                        else if (teI > 60 && teB > 60) cat = "mezera > 60 s";
                        else if ((teI <= 2) != (teB <= 2)) nesouhlas++;
                    }
                    if (cat == null) continue;
                    double delta = outInj[k].Offset;
                    double rTh = Wrap(si.Th - sb.Th) / delta, rB = bias ? Wrap(si.Bc - sb.Bc) / delta : double.NaN;
                    double stabil = (tInj[k] - odZnamenka[k]).TotalSeconds;
                    if (stridane && cat == "koridor")
                    {
                        string lag = stabil < 10 ? lagy[0] : stabil < 30 ? lagy[1] : stabil < 60 ? lagy[2] : lagy[3];
                        thL[lag].Add(rTh); if (bias) bbL[lag].Add(rB);
                    }
                    if (stridane && stabil < 30) continue;
                    th[cat].Add(rTh); if (bias) bb[cat].Add(rB);
                }
                foreach (var cat in cats) Radek($"{inj}-{bas}", cat, th[cat], bb[cat], bias);
                if (stridane)
                    foreach (var lag in lagy) Radek($"{inj}-{bas}@{lag}", "koridor", thL[lag], bbL[lag], bias);
                if (nesouhlas > 0) Console.WriteLine($"  ({inj}: {nesouhlas} vzorku vynechano, jedna varianta meri a druha ne)");
            }
            Prenos("V0+g", "V0", false, false);
            Prenos("V1+g", "V1", true, false);
            Prenos("V1+g5", "V1", true, false);
            Prenos("V0+seg", "V0", false, true);
            Prenos("V1+seg", "V1", true, true);
            Prenos("V0+h", "V0", false, false);
            Prenos("V1+h", "V1", true, false);
            Console.WriteLine("  (kurz: kolik vnesene chyby je v kurzu; bias: kolik v biasu kompasu, zaporne = bias ji vyrovnava;");
            Console.WriteLine("   +seg@lag = odezva podle doby od zmeny znamenka na prechodu useku, jen s koridorem;");
            Console.WriteLine("   +h = vsude +delta jen do kurzu, jako natoceni kamery; klid se deli podle doby od zastaveni.)");

            // ================================================================ 2. VELIKOST CHYBY MEZI USEKY (bez GPS)
            var gy = ctx.Msgs.OfType<IMUState>().Where(m => m.HasAbsoluteHeading && m.AngularVelocity.HasValue)
                         .Select(m => (T: m.TimeStamp, W: (double)m.AngularVelocity.Value.Z)).OrderBy(g => g.T).ToList();
            double bRest = rest.Count > 0 ? Median(rest.Select(r => r.GyroMedian).ToList()) : double.NaN;
            var gT = new List<DateTime>(gy.Count); var gA = new List<double>(gy.Count); var gE = new List<int>(gy.Count);
            {
                double acc = 0; int epoch = 0;
                for (int i = 0; i < gy.Count; i++)
                {
                    if (i > 0)
                    {
                        double dt = (gy[i].T - gy[i - 1].T).TotalSeconds;
                        if (dt <= 0) continue;
                        if (dt > 0.5) epoch++;   // vypadek gyra: integral pres nej neplati
                        else acc += 0.5 * (gy[i].W + gy[i - 1].W) * dt;
                    }
                    gT.Add(gy[i].T); gA.Add(acc); gE.Add(epoch);
                }
            }
            (double A, int E) GyroRaw(DateTime t)
            {
                int k = LastAtOrBefore(gT, t);
                if (k < 0 || k + 1 >= gT.Count || gE[k] != gE[k + 1]) return (double.NaN, -1);
                double u = (t - gT[k]).TotalSeconds / (gT[k + 1] - gT[k]).TotalSeconds;
                return (gA[k] + u * (gA[k + 1] - gA[k]), gE[k]);
            }
            var gps = ctx.Msgs.OfType<GPSState>().Where(g => g.IsFixed && DefaultMeasurementMapper.PositionRejectReason(g, fbase) == null)
                         .OrderBy(g => g.TimeStamp)
                         .Select(g => { var q = ctx.Origin.ToLocal(g.Latitude, g.Longitude);
                                        return (T: g.TimeStamp, X: (double)q.X, Y: (double)q.Y, V: g.Speed ?? g.DynamicSpeed, Cog: g.DynamicOrientation); })
                         .ToList();
            var pts = HeadingPoints(gps, minSpeed);
            var pT = pts.Select(p => p.T).ToList();
            DateTime t00 = gT.Count > 0 ? gT[0] : default;

            // Bias gyra za jizdy z GPS: u = smer posunu - ∫gyro ma sklon -b (chyba GPS se nescita, takze
            // sklon pres celou jizdu je presny). Bloky 10 s (median), OLS v ramci epochy gyra.
            double drift;
            {
                var bl = new List<(int E, double Tc, double U)>();
                double prevU = double.NaN; int prevE = -1;
                var cur = new List<(double Tc, double U)>(); long curBlk = long.MinValue; int curE = -1;
                void Flush() { if (cur.Count >= 20) bl.Add((curE, cur.Average(x => x.Tc), Median(cur.Select(x => x.U).ToList()))); cur.Clear(); }
                foreach (var p in pts)
                {
                    var g = GyroRaw(p.T); if (g.E < 0) continue;
                    double u = p.Disp - g.A;
                    if (g.E == prevE && !double.IsNaN(prevU)) u = prevU + Wrap(u - prevU);
                    prevU = u; prevE = g.E;
                    double tc = (p.T - t00).TotalSeconds;
                    long blk = (long)Math.Floor(tc / 10);
                    if (blk != curBlk || g.E != curE) { Flush(); curBlk = blk; curE = g.E; }
                    cur.Add((tc, u));
                }
                Flush();
                double sxx = 0, sxy = 0;
                foreach (var grp in bl.GroupBy(b => b.E))
                {
                    var l = grp.ToList(); if (l.Count < 3) continue;
                    double mt = l.Average(x => x.Tc), mu = l.Average(x => x.U);
                    foreach (var x in l) { sxx += (x.Tc - mt) * (x.Tc - mt); sxy += (x.Tc - mt) * (x.U - mu); }
                }
                drift = sxx > 0 ? sxy / sxx : 0;
                // Meritko gyra proti GPS pres otocky: dvojice bloku 5-40 s od sebe s |zmenou smeru| > 30 deg.
                var sc = new List<double>();
                for (int i = 0; i < bl.Count; i++)
                    for (int j = i + 1; j < bl.Count && bl[j].Tc - bl[i].Tc <= 40; j++)
                    {
                        if (bl[j].E != bl[i].E || bl[j].Tc - bl[i].Tc < 5) continue;
                        var gi0 = GyroRaw(t00.AddSeconds(bl[i].Tc)); var gj0 = GyroRaw(t00.AddSeconds(bl[j].Tc));
                        if (gi0.E < 0 || gi0.E != gj0.E) continue;
                        double dG = gj0.A - gi0.A;                     // zmena ∫gyro (surove)
                        double dD = (bl[j].U - bl[i].U) + dG;          // u = Disp - ∫gyro => zmena smeru posunu
                        if (Math.Abs(dD) < Deg(30)) continue;
                        sc.Add((dG + drift * (bl[j].Tc - bl[i].Tc)) / dD);   // gyro bez biasu / GPS
                    }
                double sk = sc.Count > 0 ? Median(sc) : double.NaN;
                Console.WriteLine();
                Console.WriteLine("M8-2 CHYBA AZIMUTU MAPY MEZI USEKY BEZ GPS: skok (kurz koridoru - integral gyra) na prechodu mezi useky");
                Console.WriteLine(Inv($"  bias gyra za jizdy z GPS (sklon smer posunu - integral gyra, {bl.Count} bloku 10 s): {-drift * 180 / Math.PI * 3600:F0} deg/h; klidovy {bRest * 180 / Math.PI * 3600:F0} deg/h"));
                Console.WriteLine(Inv($"  meritko gyra proti GPS pres otocky > 30 deg: {(sk - 1) * 100:F2} % (n {sc.Count})"));
                Console.WriteLine(Inv($"M8G|{ride}|{-drift * 180 / Math.PI * 3600:F1}|{bRest * 180 / Math.PI * 3600:F1}|{sc.Count}|{(sk - 1) * 100:F3}"));
            }
            (double A, int E) GyroAt(DateTime t) { var g = GyroRaw(t); return (g.A + drift * (t - t00).TotalSeconds, g.E); }

            // Biny 0,5 s podle (useku, druhu koridoru); v kazdem indexu zustane jen prevazujici usek
            // (preskakovani na souseda by jinak trhalo prujezdy).
            var ok = vr["V0"].Corridor.OkCycles.OrderBy(o => o.T).ToList();
            DateTime tb0 = ok.Count > 0 ? ok[0].T : default;
            var cyk = ok.Select(o => (o, g: GyroAt(o.T), Bin: (long)Math.Floor((o.T - tb0).TotalSeconds / 0.5), Key: SegKey(o.WayId, o.SegAz)))
                        .Where(x => x.g.E >= 0).ToList();
            var dominant = cyk.GroupBy(x => x.Bin).ToDictionary(g => g.Key, g => g.GroupBy(x => x.Key).OrderByDescending(k => k.Count()).First().Key);
            var bins = cyk.Where(x => dominant[x.Bin].Equals(x.Key))
                          .GroupBy(x => (x.Bin, x.Key, x.o.Side))
                          .Select(g =>
                          {
                              var l = g.ToList();
                              if (l.Any(x => x.g.E != l[0].g.E)) return null;
                              double q0 = Conversions.NormalizeHalfOrientation(l[0].o.Z - l[0].g.A);
                              double z0 = l[0].o.Z;
                              return new M8Bin
                              {
                                  T = new DateTime((long)l.Average(x => (double)x.o.T.Ticks)), Idx = g.Key.Bin, Key = g.Key.Key,
                                  Way = l[0].o.WayId, Az = l[0].o.SegAz, Side = g.Key.Side, Epoch = l[0].g.E,
                                  Q = Median(l.Select(x => q0 + Conversions.NormalizeHalfOrientation(x.o.Z - x.g.A - q0)).ToList()),
                                  Z = Median(l.Select(x => z0 + Conversions.NormalizeHalfOrientation(x.o.Z - z0)).ToList()),
                              };
                          })
                          .Where(b => b != null).OrderBy(b => b.T).ToList();
            var runs = new List<List<M8Bin>>();
            foreach (var b in bins)
            {
                if (runs.Count > 0 && runs[^1][0].Key.Equals(b.Key) && (b.T - runs[^1][^1].T).TotalSeconds <= 5) runs[^1].Add(b);
                else runs.Add(new List<M8Bin> { b });
            }
            runs = runs.Where(r => r.Select(b => b.Idx).Distinct().Count() >= 6).ToList();
            var passes = new List<List<M8Bin>>();
            foreach (var r in runs)
            {
                if (passes.Count > 0 && passes[^1][0].Key.Equals(r[0].Key) && (r[0].T - passes[^1][^1].T).TotalSeconds <= 5) passes[^1].AddRange(r);
                else passes.Add(new List<M8Bin>(r));
            }
            Console.WriteLine(Inv($"  binu {bins.Count}, prujezdu useku (>= 3 s) {passes.Count}, ruznych useku {passes.Select(p => p[0].Key).Distinct().Count()}"));

            var v1 = vr["V1"].Samples; var v2 = vr["V2"].Samples;
            double BiasMedian(List<Sample> s, IEnumerable<M8Bin> w)
            {
                var l = new List<double>();
                foreach (var t in w.Select(b => b.T).Distinct()) if (TryPoseAt(s, t, out var q) && !double.IsNaN(q.Bc)) l.Add(q.Bc);
                if (l.Count < 5) return double.NaN;
                double r0 = l[0];
                return Median(l.Select(x => r0 + Wrap(x - r0)).ToList());
            }
            // Skok q mezi dvema okny (mod pi) z binu prevazujiciho druhu, kdyz je v obou oknech tentyz.
            (double S, bool Matched, CorridorSide Side) Skok(List<M8Bin> a, List<M8Bin> b)
            {
                if (a.Count == 0 || b.Count == 0) return (double.NaN, false, CorridorSide.None);
                var sa = a.GroupBy(x => x.Side).OrderByDescending(g => g.Count()).First();
                var sb = b.GroupBy(x => x.Side).OrderByDescending(g => g.Count()).First();
                bool matched = sa.Key == sb.Key && sa.Count() >= 0.7 * a.Count && sb.Count() >= 0.7 * b.Count;
                var qa = (matched ? sa : (IEnumerable<M8Bin>)a).Select(x => x.Q).ToList();
                var qb = (matched ? b.Where(x => x.Side == sa.Key) : b).Select(x => x.Q).ToList();
                if (qa.Count < 10 || qb.Count < 10) return (double.NaN, false, sa.Key);
                double ra = qa[0];
                double ma = Median(qa.Select(x => ra + Conversions.NormalizeHalfOrientation(x - ra)).ToList());
                double mb = Median(qb.Select(x => ma + Conversions.NormalizeHalfOrientation(x - ma)).ToList());
                return (mb - ma, matched, sa.Key);
            }
            List<M8Bin> Okno(List<M8Bin> p, DateTime od, DateTime az) => p.Where(x => x.T >= od && x.T < az).ToList();
            bool JednaEpocha(params List<M8Bin>[] w) => w.SelectMany(x => x).Select(x => x.Epoch).Distinct().Count() == 1;
            const double Pohled = 7, Okn = 15;   // odstup od kraje useku (kamera vidi ~7 m dopredu) a delka okna [s]

            var mezery = new List<double>();
            Console.WriteLine(Inv($"  prechody (okna {Okn:F0} s, {Pohled:F0} s od kraju useku; bias: okno pred proti 15-45 s po zacatku B):"));
            Console.WriteLine("     cas       cesta A -> B             dAz mapy  druh  shodny  mezera  otoceni   skok s   dbias V1  dbias V2");
            for (int i = 0; i + 1 < passes.Count; i++)
            {
                var A = passes[i]; var B = passes[i + 1];
                if (A[0].Key.Equals(B[0].Key)) continue;
                double gap = (B[0].T - A[^1].T).TotalSeconds;
                if (gap > 30) continue;
                var aw = Okno(A, A[^1].T.AddSeconds(-Pohled - Okn), A[^1].T.AddSeconds(-Pohled));
                var bw = Okno(B, B[0].T.AddSeconds(Pohled), B[0].T.AddSeconds(Pohled + Okn));
                if (!JednaEpocha(aw, bw)) continue;
                var (s, matched, side) = Skok(aw, bw);
                if (double.IsNaN(s)) continue;
                mezery.Add(gap);
                double turn = (GyroAt(bw[bw.Count / 2].T).A - GyroAt(aw[aw.Count / 2].T).A) * 180 / Math.PI;
                var bAfter = Okno(B, B[0].T.AddSeconds(15), B[0].T.AddSeconds(45));
                double db1 = double.NaN, db2 = double.NaN;
                if (bAfter.Select(x => x.Idx).Distinct().Count() >= 10)
                {
                    db1 = Wrap(BiasMedian(v1, bAfter) - BiasMedian(v1, aw)) * 180 / Math.PI;
                    db2 = Wrap(BiasMedian(v2, bAfter) - BiasMedian(v2, aw)) * 180 / Math.PI;
                }
                double dAz = Conversions.NormalizeHalfOrientation(B[0].Az - A[0].Az) * 180 / Math.PI;
                double sd = s * 180 / Math.PI;
                Console.WriteLine(Inv($"  {A[^1].T:HH:mm:ss}  {A[0].Way,10} -> {B[0].Way,-10}  {dAz,7:F1}   {SideName(side),-5} {(matched ? "ano" : "ne "),-6} {gap,5:F1}  {turn,7:F1}  {sd,7:F2}  {db1,8:F2}  {db2,8:F2}"));
                Console.WriteLine(Inv($"M8T|{ride}|{A[^1].T:HH:mm:ss}|{A[0].Way}|{B[0].Way}|{dAz:F2}|{SideName(side)}|{(matched ? 1 : 0)}|{gap:F1}|{turn:F2}|{sd:F3}|{db1:F3}|{db2:F3}"));
            }
            // Kontrola: pseudo-prechod uvnitr useku se stejnou stavbou oken; mezery se berou z prechodu teto jizdy.
            if (mezery.Count == 0) mezery.Add(5);
            int gi = 0;
            foreach (var p in passes)
            {
                for (DateTime x = p[0].T.AddSeconds(Pohled + Okn); ; x = x.AddSeconds(60))
                {
                    double g = mezery[gi++ % mezery.Count];
                    DateTime bStart = x.AddSeconds(Pohled + g);   // "zacatek B" pseudo-prechodu
                    if (bStart.AddSeconds(Pohled + Okn) > p[^1].T) break;
                    var aw = Okno(p, x.AddSeconds(-Okn), x);
                    var bw = Okno(p, bStart.AddSeconds(Pohled), bStart.AddSeconds(Pohled + Okn));
                    if (!JednaEpocha(aw, bw)) continue;
                    var (s, matched, side) = Skok(aw, bw);
                    if (double.IsNaN(s) || !matched) continue;
                    var bAfter = Okno(p, bStart.AddSeconds(15), bStart.AddSeconds(45));
                    double db1 = double.NaN, db2 = double.NaN;
                    if (bStart.AddSeconds(45) <= p[^1].T && bAfter.Select(b => b.Idx).Distinct().Count() >= 10)
                    {
                        db1 = Wrap(BiasMedian(v1, bAfter) - BiasMedian(v1, aw)) * 180 / Math.PI;
                        db2 = Wrap(BiasMedian(v2, bAfter) - BiasMedian(v2, aw)) * 180 / Math.PI;
                    }
                    double turn = (GyroAt(bw[bw.Count / 2].T).A - GyroAt(aw[aw.Count / 2].T).A) * 180 / Math.PI;
                    Console.WriteLine(Inv($"M8N|{ride}|{x:HH:mm:ss}|{p[0].Way}|{SideName(side)}|{s * 180 / Math.PI:F3}|{db1:F3}|{db2:F3}|{g:F1}|{turn:F2}"));
                }
            }
            Console.WriteLine("  (souhrn skoku, odhad chyby na usek s intervalem a sklon dbias/s dela souhrn pres jizdy z radku M8T/M8N)");

            // ================================================================ 4. SPOLECNY POSUN (GPS)
            Console.WriteLine();
            Console.WriteLine("M8-4 SPOLECNY POSUN KURZU KORIDORU proti smeru posunu GPS (median pres jizdu; natoceni kamer + otoceni mapy + chyba reference):");
            var bySide = new Dictionary<CorridorSide, Stats>();
            foreach (var b in passes.SelectMany(p => p))
            {
                int k = LastAtOrBefore(pT, b.T.AddSeconds(0.1));
                if (k < 0 || Math.Abs((pts[k].T - b.T).TotalSeconds) > 0.1) continue;
                if (!bySide.TryGetValue(b.Side, out var st)) bySide[b.Side] = st = new Stats("r");
                st.Add(Conversions.NormalizeHalfOrientation(b.Z - pts[k].Disp) * 180 / Math.PI);
            }
            var dop = new Stats("dop");
            foreach (var p in pts) if (p.Cog.HasValue) dop.Add(Wrap(p.Cog.Value - p.Disp) * 180 / Math.PI);
            foreach (var kv in bySide.OrderBy(k => k.Key))
            {
                Console.WriteLine(Inv($"  {SideName(kv.Key),-5} n {kv.Value.Count,5}  p50 {kv.Value.Median,6:F2}  robustni sd {Sd(kv.Value),5:F2} deg"));
                Console.WriteLine(Inv($"M8C|{ride}|{SideName(kv.Key)}|{kv.Value.Count}|{kv.Value.Median:F3}|{Sd(kv.Value):F3}|{dop.Median:F3}"));
            }
            Console.WriteLine(Inv($"  kontrola reference: Doppler - smer posunu p50 {dop.Median:F2}, robustni sd {Sd(dop):F2} deg (n {dop.Count})"));
        }

        private sealed class M8Bin
        {
            public DateTime T;
            public long Idx;
            public (long Way, int Az) Key;
            public long Way;
            public double Az, Q, Z;
            public CorridorSide Side;
            public int Epoch;
        }

        private static (long, int) SegKey(long way, double az)
        {
            int k = (int)Math.Round(az * 180 / Math.PI * 10);
            return (way, k >= 1800 ? k - 1800 : k);
        }

        private static string SideName(CorridorSide s) => s == CorridorSide.None ? "obe" : s == CorridorSide.Left ? "leva" : "prava";

        /// <summary>
        /// Znamenko vnesene chyby podle useku (cesta + azimut zaokrouhleny na 1°, hash splitmix64):
        /// chyba se meni na prechodu useku, sousedni kolinearni useky tehoz way ji maji stejnou.
        /// </summary>
        private static double SignOfSegment(long way, double az)
        {
            int ak = (int)Math.Round(az * 180 / Math.PI);
            if (ak >= 180) ak -= 180;
            unchecked
            {
                ulong z = (ulong)way * 31UL + (ulong)ak + 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                return (z & 1) == 0 ? 1 : -1;
            }
        }

        /// <summary>Index posledniho casu &lt;= t v serazenem seznamu, -1 = zadny.</summary>
        private static int LastAtOrBefore(List<DateTime> ts, DateTime t)
        {
            int lo = 0, hi = ts.Count - 1, r = -1;
            while (lo <= hi) { int m = (lo + hi) / 2; if (ts[m] <= t) { r = m; lo = m + 1; } else hi = m - 1; }
            return r;
        }

        private static double SinceLast(List<DateTime> ts, DateTime t)
        {
            int k = LastAtOrBefore(ts, t);
            return k < 0 ? double.PositiveInfinity : (t - ts[k]).TotalSeconds;
        }

        private static string Inv(FormattableString f) => f.ToString(CultureInfo.InvariantCulture);
    }
}
