using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using ARBot.Common;
using ARBot.Common.Common;
using ARBot.Common.Coordinates;
using ARBot.Common.Devices;
using ARBot.Common.Localization;
using ARBot.Common.Vision;

namespace ARBot.Analyze
{
    public static partial class FusionReplayReport
    {
        /// <summary>
        /// <b>Rozklad chyby smeru hran nad PREPOCTENYMI snimky, s opravenou projekci leve kamery</b>
        /// (<c>rozkladkoridoru --snimky</c>; tema <c>vid-leva-kamera-hlavni-bod</c>). Kazdy snimek kamery
        /// nese pixely hran, hloubkovy obraz a popis projekce, takze body hran jdou spocitat znovu
        /// (<see cref="ColorPixelTo3D"/>) a primka vlastni hrany kamery prolozit znovu
        /// (<see cref="CorridorFinder"/>): leva kamera levou hranu, prava pravou.
        /// <para>Varianty (S = diag(−1, −1, 1), Flip = hlavni bod (W−1−PPx, H−1−PPy)):</para>
        /// <list type="bullet">
        /// <item><b>S0</b> projekce jak jela — musi zopakovat body, ktere zapsal robot (kontrola);</item>
        /// <item><b>S1</b> leva: Flip barevne intrinsiky;</item>
        /// <item><b>S2</b> leva: S1 + extrinsiky barva–hloubka S·M·S;</item>
        /// <item><b>S3</b> leva: S2 + Flip hloubkove intrinsiky (cela oprava);</item>
        /// <item><b>R3</b> test se znamou odpovedi pres cely retez: tataz zmena vnesena do PRAVE kamery
        /// (ta je spravne), leva jak jela — ukaze znamenko a velikost ucinku na proklad.</item>
        /// </list>
        /// Prava kamera je v S1–S3 beze zmeny. Strojove radky <c>KRW|</c>/<c>KRE|</c> nesou jizdu ve tvaru
        /// <c>jizda@varianta</c>, takze je <c>rozkladsouhrn</c> zpracuje po variantach.
        /// <para>Zaznam se <c>swapproj=fixed</c> (od 24. 11. 2026) uz nese opravenou projekci leve kamery:
        /// S0 je pak oprava a S1–S3 by ji otocily podruhe, proto se pocita jen S0 a R3.</para>
        /// </summary>
        public static void RunCorridorSplitFrames(RecordFile rec, string ride, string mapOverride, double maxEdgeArg,
                                                  string setText, double windowM, int krok)
        {
            var ctx = Prepare(rec, mapOverride, maxEdgeArg, setText);
            if (ctx == null) return;
            var c = ctx.C;
            bool drove = GetB(c, "corridor", false) && GetB(c, "corridorsend", false);
            var v0 = RunVariant("V0", drove, c, ctx.Origin, ctx.Net, ctx.MaxEdge, ctx.Msgs,
                                tweak: f => f.CompassBiasState = false);
            var odo = new OdoTrack(v0.Samples);
            if (!odo.Ok) { Console.WriteLine("rozklad: prehrani nedalo odometrickou pozu."); return; }

            // Prolozeni jako za behu: prah inlieru z corridortol=, jedna hrana zapnuta (fituje se jen vlastni strana).
            var ccfg = new CorridorConfig { SingleEdge = true };
            string tol = Get(c, "corridortol", null);
            if (!string.IsNullOrWhiteSpace(tol))
            {
                var p = tol.Split(',');
                if (p.Length == 2 && double.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double a0)
                    && double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double a1))
                { ccfg.InlierThresholdM = a0; ccfg.InlierThresholdPerMeter = a1; }
            }
            var finder = new CorridorFinder(ccfg);

            bool swapFixed = string.Equals(Get(c, "swapproj", "legacy"), "fixed", StringComparison.OrdinalIgnoreCase);
            if (swapFixed)
                Console.WriteLine("rozklad --snimky: zaznam ma swapproj=fixed - leva kamera uz jela s opravenou projekci, S1-S3 se nepocitaji.");
            string[] varianty = swapFixed ? new[] { "S0", "R3" } : new[] { "S0", "S1", "S2", "S3", "R3" };
            var S = Matrix4x4.CreateScale(-1, -1, 1);
            var proj = new Dictionary<(string Cam, string Var), ColorPixelTo3D>();
            ColorPixelTo3D Proj(string cam, string v, CameraProjectionInfo p)
            {
                // Varianta, ktera danou kameru nemeni, je S0.
                bool zmena = cam == "Left" ? v is "S1" or "S2" or "S3" : v == "R3";
                string klic = zmena ? (cam == "Right" ? "S3" : v) : "S0";
                if (proj.TryGetValue((cam, klic), out var pr)) return pr;
                pr = klic switch
                {
                    "S1" => new ColorPixelTo3D(Flip(p.ColorIntrinsics), p.Intrinsics, p.CreateProjection(), p.ColorToDepth, p.DepthToColor),
                    "S2" => new ColorPixelTo3D(Flip(p.ColorIntrinsics), p.Intrinsics, p.CreateProjection(), S * p.ColorToDepth * S, S * p.DepthToColor * S),
                    "S3" => Plna(p),
                    _ => new ColorPixelTo3D(p.ColorIntrinsics, p.Intrinsics, p.CreateProjection(), p.ColorToDepth, p.DepthToColor),
                };
                proj[(cam, klic)] = pr;
                return pr;
            }
            ColorPixelTo3D Plna(CameraProjectionInfo p)
            {
                var dF = Flip(p.Intrinsics);
                var dp = new CameraProjection(dF, Flip(p.InverseIntrinsics ?? p.Intrinsics), Matrix4x4.Identity, Matrix4x4.Identity);
                dp.SetOrientation(p.Transformation);
                return new ColorPixelTo3D(Flip(p.ColorIntrinsics), dF, dp, S * p.ColorToDepth * S, S * p.DepthToColor * S);
            }

            // ---- jeden pruchod pres snimky skutecnych kamer za jizdy
            var vstup = rec.Index.Where(e => e.MsgName == "CameraFrame" && e.CaptureTicks > 0 && (e.Name ?? "").Contains(' '))
                                 .OrderBy(e => e.CaptureTicks).ToList();
            var obs = varianty.ToDictionary(v => v, _ => new Dictionary<CorridorSide, List<EdgeObs>>
            { [CorridorSide.Left] = new List<EdgeObs>(), [CorridorSide.Right] = new List<EdgeObs>() });
            int precteno = 0, shoda = 0, neshoda = 0, poradi = 0;
            var citac = new Dictionary<string, int>();
            foreach (var e in vstup)
            {
                string cam = (e.Name ?? "").Split(' ')[0];
                if (cam != "Left" && cam != "Right") continue;
                var t = new DateTime(e.CaptureTicks);
                double s = odo.S(t), v = odo.V(t), psi = odo.Psi(t);
                if (double.IsNaN(s) || double.IsNaN(psi) || !(v >= 0.3)) continue;   // jen za jizdy: cteni snimku je drahe
                citac.TryGetValue(cam, out int n); citac[cam] = n + 1;
                if (krok > 1 && n % krok != 0) continue;
                if (!(rec.Read(e) is CameraFrame f) || f.Projection?.ColorIntrinsics == null || f.ImageDepth == null || f.PathEdges == null) continue;
                precteno++;
                var side = cam == "Left" ? CorridorSide.Left : CorridorSide.Right;
                int probRows = f.ImageProbability?.Height ?? 128;
                foreach (var var in varianty)
                {
                    var pr = Proj(cam, var, f.Projection);
                    var pts = new List<Point2D>();
                    foreach (var ed in f.PathEdges)
                    {
                        int? px = side == CorridorSide.Left ? ed.Left : ed.Right;
                        if (!px.HasValue) continue;
                        var q = pr.ToRobot(px.Value, ed.Y, f.ImageDepth);
                        if (var == "S0")
                        {
                            // Kontrola: S0 = projekce jak jela, musi dat presne body zapsane robotem.
                            var zap = side == CorridorSide.Left ? ed.LeftPoint : ed.RightPoint;
                            if ((zap.A != 0) != (q.A != 0)) neshoda++;
                            else if (q.A != 0) { if (Math.Abs(zap.X - q.X) < 1e-4 && Math.Abs(zap.Y - q.Y) < 1e-4) shoda++; else neshoda++; }
                        }
                        if (q.A != 0) pts.Add(new Point2D(q.X, q.Y));
                    }
                    var empty = new List<Point2D>();
                    var r = side == CorridorSide.Left ? finder.Find(pts, empty, probRows) : finder.Find(empty, pts, probRows);
                    bool has = side == CorridorSide.Left ? r.HasLeftLine : r.HasRightLine;
                    if (!has) continue;
                    int inl = side == CorridorSide.Left ? r.InliersLeft : r.InliersRight;
                    double res = side == CorridorSide.Left ? r.ResidualLeft : r.ResidualRight;
                    double phi = side == CorridorSide.Left ? r.DirectionLeftRad : r.DirectionRightRad;
                    if (inl < 10 || res > 0.15 || Math.Abs(phi) > 20 * Math.PI / 180) continue;
                    var from = side == CorridorSide.Left ? r.LeftFrom : r.RightFrom;
                    var to = side == CorridorSide.Left ? r.LeftTo : r.RightTo;
                    var o = EdgeObs.Make(t, s, v, psi, phi, from.X, from.Y, to.X, to.Y);
                    if (side == CorridorSide.Left ? o.D <= 0 : o.D >= 0) continue;
                    obs[var][side].Add(o);
                }
            }
            Console.WriteLine(Inv($"snimku za jizdy prectenych {precteno} (krok {krok}); kontrola S0 proti bodum robota: shoda {shoda}, neshoda {neshoda} (ma byt 0)"));
            if (neshoda > 0) Console.WriteLine("  ⚠️ S0 nezopakovalo body robota - prepocet nepocita totez co runtime, vysledky variant jsou nespolehlive.");

            Console.WriteLine();
            Console.WriteLine(Inv($"CHYBA SMERU HRANY nad prepoctenymi snimky (okna {windowM:F0} m; surove e bez korekce paky, paku odhaduje rozkladsouhrn) [deg]:"));
            Console.WriteLine("  varianta  strana  pozorovani  oken   e p50   x̄ p50   |d| p50");
            foreach (var var in varianty)
                foreach (var side in new[] { CorridorSide.Left, CorridorSide.Right })
                {
                    var wins = OknaHrany(Vycistit(obs[var][side]), windowM);
                    foreach (var w in wins)
                        Console.WriteLine(Inv($"KRW|{ride}@{var}|{SideName(side)}|{w.T0:HH:mm:ss}|{w.Ds:F2}|{w.DdDs:F4}|{w.ERaw:F3}|{w.ECorr:F3}|{w.Road:F2}|{w.XBar:F2}|{w.AbsD:F2}|{w.Omega:F3}"));
                    var st = new Stats("e"); foreach (var w in wins) st.Add(w.ERaw);
                    Console.WriteLine(Inv($"  {var,-8}  {SideName(side),-6}  {obs[var][side].Count,10}  {wins.Count,4}  {st.Median,6:F2}  {Median(wins.Select(w => w.XBar).DefaultIfEmpty(double.NaN).ToList()),6:F2}  {Median(wins.Select(w => w.AbsD).DefaultIfEmpty(double.NaN).ToList()),6:F2}"));
                }
            Console.WriteLine("  (S0 jak jelo, S1 barevny hlavni bod, S2 + extrinsiky, S3 cela oprava leve kamery; R3 = tataz zmena vnesena do prave kamery)");
        }

        /// <summary>Kopie intrinsiky s hlavnim bodem pro obraz otoceny o 180°: (W−1−PPx, H−1−PPy).</summary>
        private static Intrinsics Flip(Intrinsics i) => new Intrinsics
        {
            Width = i.Width, Height = i.Height, Fx = i.Fx, Fy = i.Fy, Model = i.Model,
            Coeffs = i.Coeffs != null ? (float[])i.Coeffs.Clone() : new float[5],
            PPx = i.Width - 1 - i.PPx, PPy = i.Height - 1 - i.PPy,
        };

        /// <summary>Draha s(t), rozvinuty odometricky kurz ψ(t) a rychlost z prehrane fuze (odometricka poza).</summary>
        private sealed class OdoTrack
        {
            private readonly List<DateTime> t = new List<DateTime>();
            private readonly List<double> s = new List<double>(), psi = new List<double>(), v = new List<double>();
            public bool Ok => t.Count >= 10;

            public OdoTrack(List<Sample> samples)
            {
                var smp = samples.Where(x => !double.IsNaN(x.OX) && !double.IsNaN(x.OTh)).ToList();
                if (smp.Count == 0) return;
                double acc = 0, ps = smp[0].OTh;
                for (int i = 0; i < smp.Count; i++)
                {
                    if (i > 0)
                    {
                        if (smp[i].T <= smp[i - 1].T) continue;
                        double dx = smp[i].OX - smp[i - 1].OX, dy = smp[i].OY - smp[i - 1].OY, step = Math.Sqrt(dx * dx + dy * dy);
                        acc += smp[i].V >= 0 ? step : -step;
                        ps += Wrap(smp[i].OTh - smp[i - 1].OTh);
                    }
                    t.Add(smp[i].T); s.Add(acc); psi.Add(ps); v.Add(smp[i].V);
                }
            }

            private double Interp(List<double> y, DateTime x)
            {
                int k = LastAtOrBefore(t, x);
                if (k < 0 || k + 1 >= t.Count || (t[k + 1] - t[k]).TotalSeconds > 0.5) return double.NaN;
                double u = (x - t[k]).TotalSeconds / (t[k + 1] - t[k]).TotalSeconds;
                return y[k] + u * (y[k + 1] - y[k]);
            }

            public double S(DateTime x) => Interp(s, x);
            public double Psi(DateTime x) => Interp(psi, x);
            public double V(DateTime x) { int k = LastAtOrBefore(t, x); return k < 0 ? double.NaN : v[k]; }
        }
    }
}
