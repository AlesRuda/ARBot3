using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ARBot.Common.Common;
using ARBot.Common.Configuration;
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
        /// <b>Rozklad spolecneho posunu kurzu koridoru na chybu smeru hran a chybu azimutu mapy</b>
        /// (<c>rozkladkoridoru</c>; tema <c>vid-kalibrace-kamer-bias</c>, navazuje na M8 ve fazi 2
        /// doc/plan-ekf-chyby-senzoru.md). Dve casti, kazda z jine informace:
        /// <list type="number">
        /// <item><b>Chyba smeru hrany (kamera, proloženi) bez GPS a bez mapy.</b> Kazda hrana nese smer
        /// φ a odstup d od robotu podel sve leve normaly; pri jizde plati dd/ds = sin φ_skutecne.
        /// Natoceni kamery primku otoci kolem kamery (1,6 cm pred a 10 cm vedle pocatku), takze d se
        /// zmeni jen o milimetry, kdezto φ o celou chybu. V oknech ~8 m jizdy:
        /// <c>e = [∫ sin φ ds − Δd − x̄·Road] / Δs</c>, kde x̄ je tezite primky pred robotem a Road
        /// zmena smeru cesty (odometricky kurz + zmena φ): primka je tecna v x̄, ne v robotu, a na
        /// zakrivene ceste by jinak zakriveni vypadalo jako chyba kamery. ⚠️ x̄ jako stred useku
        /// (~4,5 m) paku precenuje — data davaji ucinnou paku ~2,7–3 m (tezite inlieru je bliz, protoze
        /// hustota bodu s dosahem klesa), proto <c>rozkladsouhrn</c> bere surove e a paku odhaduje
        /// z dat (clen se zakrivenim). Bere se jen primka kamery,
        /// ktera zpravu spustila (jmeno snimku v indexu), φ i d se robustne cisti klouzavym medianem
        /// a beh se deli na skoku d (prechod na jinou caru). s a kurz jsou z odometricke pozy
        /// prehrane fuze (integral fuzovaneho ω), ne primo z gyra VN100.</item>
        /// <item><b>Chyba azimutu mapy bez smeru z kamery:</b> v prujezdu useku je skutecny smer
        /// cesty = smer GPS tetivy (zacatek–konec) + asin(Δd/Δs) z odstupu hran; chyba mapy = azimut
        /// useku − tento smer. Kontrolou reference je tataz vec s Dopplerem misto tetivy.</item>
        /// </list>
        /// <para>Kontroly typu „chyba mapy z leve = z prave hrany“ nebo „oboustranny = prumer“ jsou
        /// algebraicke identity (φ se vykrati), proto se netisknou jako overeni. Overeni jsou: test se
        /// znamou odpovedi (<c>--yawtest=</c>: primky leve kamery pootocene o δ kolem kamery),
        /// opakovatelnost chyby mapy po usecich pres jizdy a zmena chyby smeru pri zmene montaze.</para>
        /// <para>Strojove radky <c>KRW|</c> (okno), <c>KRE|</c> (jizda, strana), <c>KRM|</c> (prujezd
        /// useku) a <c>KRR|</c> (posun proti GPS) sbira <c>rozkladsouhrn</c>.</para>
        /// </summary>
        public static void RunCorridorSplit(RecordFile rec, string ride, string mapOverride, double maxEdgeArg,
                                            double minSpeed, string setText, double windowM, double yawTestDeg)
        {
            var ctx = Prepare(rec, mapOverride, maxEdgeArg, setText);
            if (ctx == null) return;
            var c = ctx.C;
            var fbase = BuildFusionConfig(c, ctx.Origin);
            bool drove = GetB(c, "corridor", false) && GetB(c, "corridorsend", false);
            var v0 = RunVariant("V0", drove, c, ctx.Origin, ctx.Net, ctx.MaxEdge, ctx.Msgs,
                                tweak: f => f.CompassBiasState = false);
            var smp = v0.Samples.Where(x => !double.IsNaN(x.OX) && !double.IsNaN(x.OTh)).ToList();
            if (smp.Count < 10) { Console.WriteLine("rozklad: prehrani nedalo odometrickou pozu."); return; }

            // ---- draha s(t), odometricky kurz psi(t) (rozvinuty) a rychlost z prehrane fuze
            var sT = new List<DateTime>(); var sS = new List<double>(); var sPsi = new List<double>(); var sV = new List<double>();
            {
                double acc = 0, psi = smp[0].OTh;
                for (int i = 0; i < smp.Count; i++)
                {
                    if (i > 0)
                    {
                        if (smp[i].T <= smp[i - 1].T) continue;
                        double dx = smp[i].OX - smp[i - 1].OX, dy = smp[i].OY - smp[i - 1].OY;
                        double step = Math.Sqrt(dx * dx + dy * dy);
                        acc += smp[i].V >= 0 ? step : -step;
                        psi += Wrap(smp[i].OTh - smp[i - 1].OTh);
                    }
                    sT.Add(smp[i].T); sS.Add(acc); sPsi.Add(psi); sV.Add(smp[i].V);
                }
            }
            double Interp(List<double> y, DateTime t)
            {
                int k = LastAtOrBefore(sT, t);
                if (k < 0 || k + 1 >= sT.Count || (sT[k + 1] - sT[k]).TotalSeconds > 0.5) return double.NaN;
                double u = (t - sT[k]).TotalSeconds / (sT[k + 1] - sT[k]).TotalSeconds;
                return y[k] + u * (y[k + 1] - y[k]);
            }
            double SAt(DateTime t) => Interp(sS, t);
            double PsiAt(DateTime t) => Interp(sPsi, t);
            double VAt(DateTime t) { int k = LastAtOrBefore(sT, t); return k < 0 ? double.NaN : sV[k]; }

            // ---- ktera kamera zpravu spustila: snimek se stejnym casem porizeni v indexu
            var spoustec = new Dictionary<long, CorridorSide>();
            foreach (var e in rec.Index.Where(e => e.MsgName == "CameraFrame" && e.CaptureTicks > 0))
            {
                string jm = (e.Name ?? "").Split(' ')[0];
                var side = jm.Equals("Left", StringComparison.OrdinalIgnoreCase) ? CorridorSide.Left
                         : jm.Equals("Right", StringComparison.OrdinalIgnoreCase) ? CorridorSide.Right : CorridorSide.None;
                if (side == CorridorSide.None) continue;
                spoustec[e.CaptureTicks] = spoustec.TryGetValue(e.CaptureTicks, out var p) && p != side ? CorridorSide.None : side;
            }

            // ---- pozorovani hran: jen primka kamery, ktera zpravu spustila
            var corr = ctx.Msgs.OfType<RoadCorridorMsg>().OrderBy(m => m.TimeStamp).ToList();
            const int MinInl = 10; const double MaxRes = 0.15, MaxPhi = 20 * Math.PI / 180;
            var obs = new Dictionary<CorridorSide, List<EdgeObs>> { [CorridorSide.Left] = new List<EdgeObs>(), [CorridorSide.Right] = new List<EdgeObs>() };
            int bezSpoustece = 0, znam = 0, mimo = 0;
            long lastTicks = long.MinValue;
            foreach (var m in corr)
            {
                if (m.TimeStamp.Ticks == lastTicks) continue;   // znovu vydana LastFix se starym casem
                lastTicks = m.TimeStamp.Ticks;
                if (!spoustec.TryGetValue(m.TimeStamp.Ticks, out var side) || side == CorridorSide.None) { bezSpoustece++; continue; }
                double s = SAt(m.TimeStamp), v = VAt(m.TimeStamp), psi = PsiAt(m.TimeStamp);
                if (double.IsNaN(s) || double.IsNaN(psi) || !(v >= 0.3)) continue;
                bool has = side == CorridorSide.Left ? m.HasLeftLine : m.HasRightLine;
                if (!has) continue;
                int inl = side == CorridorSide.Left ? m.InliersLeft : m.InliersRight;
                double res = side == CorridorSide.Left ? m.ResidualLeft : m.ResidualRight;
                if (inl < MinInl || res > MaxRes) continue;
                double phi = side == CorridorSide.Left ? m.DirectionLeftRad : m.DirectionRightRad;
                if (Math.Abs(phi) > MaxPhi) { mimo++; continue; }
                double fx = side == CorridorSide.Left ? m.LeftFromX : m.RightFromX, fy = side == CorridorSide.Left ? m.LeftFromY : m.RightFromY;
                double tx = side == CorridorSide.Left ? m.LeftToX : m.RightToX, ty = side == CorridorSide.Left ? m.LeftToY : m.RightToY;
                var o = EdgeObs.Make(m.TimeStamp, s, v, psi, phi, fx, fy, tx, ty);
                if (side == CorridorSide.Left ? o.D <= 0 : o.D >= 0) { znam++; continue; }   // hrana na spatne strane
                obs[side].Add(o);
            }
            Console.WriteLine(Inv($"pozorovani hran vlastni kamery (inliery >= {MinInl}, rezidua <= {MaxRes:F2} m, |φ| <= 20°, v >= 0,3 m/s): leva {obs[CorridorSide.Left].Count}, prava {obs[CorridorSide.Right].Count}; bez spoustece {bezSpoustece}, na spatne strane {znam}, |φ| > 20° {mimo}"));

            // ================================================================ 1. CHYBA SMERU HRANY
            Console.WriteLine();
            Console.WriteLine(Inv($"1. CHYBA SMERU HRANY bez GPS a bez mapy, okna {windowM:F0} m: e = [∫ sin φ ds − Δd − x̄·Road]/Δs [deg]; kladne = namereny smer pootoceny proti smeru hodinovych rucicek"));
            var eSide = new Dictionary<CorridorSide, double>();
            void Strana(CorridorSide side, List<EdgeObs> data, string tag, bool tisknoutOkna)
            {
                var cist = Vycistit(data);
                var wins = OknaHrany(cist, windowM);
                var e = new Stats("e"); var eRaw = new Stats("r"); var eRovna = new Stats("q"); var eMalyPohyb = new Stats("p");
                foreach (var w in wins)
                {
                    e.Add(w.ECorr); eRaw.Add(w.ERaw);
                    if (Math.Abs(w.Road) < 2) eRovna.Add(w.ECorr);
                    if (Math.Abs(w.DdDs) <= 0.03) eMalyPohyb.Add(w.ECorr);
                    if (tisknoutOkna)
                        Console.WriteLine(Inv($"KRW|{ride}|{SideName(side)}|{w.T0:HH:mm:ss}|{w.Ds:F2}|{w.DdDs:F4}|{w.ERaw:F3}|{w.ECorr:F3}|{w.Road:F2}|{w.XBar:F2}|{w.AbsD:F2}|{w.Omega:F3}"));
                }
                double paka = wins.Count >= 3 ? Slope(wins.Select(w => (w.Road * Math.PI / 180 / w.Ds, w.ERaw * Math.PI / 180)).ToList()) : double.NaN;
                if (tisknoutOkna) eSide[side] = e.Count >= 5 ? e.Median : double.NaN;
                Console.WriteLine(Inv($"  {tag,-12} oken {e.Count,4}: p50 {e.Median,6:F2}  robustni sd {Sd(e),5:F2}  (bez korekce paky {eRaw.Median,6:F2}) | rovna cesta n {eRovna.Count} p50 {eRovna.Median:F2} | |Δd/Δs| <= 0,03 n {eMalyPohyb.Count} p50 {eMalyPohyb.Median:F2} | paka z regrese {paka:F2} m proti x̄ p50 {Median(wins.Select(w => w.XBar).DefaultIfEmpty(double.NaN).ToList()):F2} m"));
                if (tisknoutOkna)
                    Console.WriteLine(Inv($"KRE|{ride}|{SideName(side)}|{e.Count}|{e.Median:F3}|{Sd(e):F3}|{eRaw.Median:F3}|{eRovna.Count}|{eRovna.Median:F3}|{paka:F3}"));
            }
            foreach (var side in new[] { CorridorSide.Left, CorridorSide.Right })
                Strana(side, obs[side], SideName(side), true);
            Console.WriteLine(Inv($"  symetricka slozka (e_L + e_R)/2 {(eSide[CorridorSide.Left] + eSide[CorridorSide.Right]) / 2:F2}, antisymetricka (e_L - e_R)/2 {(eSide[CorridorSide.Left] - eSide[CorridorSide.Right]) / 2:F2} deg (na oboustranny kurz pusobi jen symetricka)"));
            if (yawTestDeg != 0)
            {
                // Test se znamou odpovedi: primky leve kamery pootocene o δ kolem jeji polohy na robotu.
                double dl = yawTestDeg * Math.PI / 180;
                var cam = Profile.LeftCameraOff;
                var rot = obs[CorridorSide.Left].Select(o => o.Rotated(dl, cam.X, cam.Y)).ToList();
                Console.WriteLine(Inv($"  TEST: primky leve kamery pootocene o {yawTestDeg:F1} deg kolem kamery - leva ma vyjit o {yawTestDeg:F1} vys, prava beze zmeny:"));
                Strana(CorridorSide.Left, rot, "leva+test", false);
            }

            // ================================================================ 2. CHYBA AZIMUTU MAPY (GPS tetiva + odstup hran)
            var gpsAll = ctx.Msgs.OfType<GPSState>().Where(g => g.IsFixed && DefaultMeasurementMapper.PositionRejectReason(g, fbase) == null)
                            .OrderBy(g => g.TimeStamp)
                            .Select(g => { var q = ctx.Origin.ToLocal(g.Latitude, g.Longitude);
                                           return (T: g.TimeStamp, X: (double)q.X, Y: (double)q.Y, V: g.Speed ?? g.DynamicSpeed ?? 0, Cog: g.DynamicOrientation); })
                            .ToList();
            var gT = gpsAll.Select(g => g.T).ToList();
            Console.WriteLine();
            Console.WriteLine("2. CHYBA AZIMUTU MAPY bez smeru z kamery: azimut useku - (smer GPS tetivy prujezdu + asin(Δd/Δs) z odstupu hran) [deg]");
            Console.WriteLine("     cas       cesta        az   delka  trvani  tetiva-Doppler  hran   chyba mapy (tetiva)  (Doppler)");
            var cistAll = new Dictionary<CorridorSide, List<EdgeObs>> { [CorridorSide.Left] = Vycistit(obs[CorridorSide.Left]), [CorridorSide.Right] = Vycistit(obs[CorridorSide.Right]) };
            var runs = Pruchody(v0.Corridor.OkCycles.OrderBy(o => o.T).ToList());
            var mapy = new Stats("m"); var mapyD = new Stats("d");
            foreach (var r in runs)
            {
                double s0 = SAt(r.T0), s1 = SAt(r.T1), p0 = PsiAt(r.T0), p1 = PsiAt(r.T1);
                if (double.IsNaN(s0) || double.IsNaN(s1) || s1 - s0 < 15 || (r.T1 - r.T0).TotalSeconds < 15) continue;
                if (Math.Abs(p1 - p0) > 10 * Math.PI / 180) continue;   // velka otocka v prujezdu: tetiva neni smer jizdy
                var fixy = gpsAll.Where(g => g.T >= r.T0 && g.T <= r.T1).ToList();
                var a = fixy.Where(g => (g.T - r.T0).TotalSeconds <= 2).ToList();
                var b = fixy.Where(g => (r.T1 - g.T).TotalSeconds <= 2).ToList();
                if (a.Count < 5 || b.Count < 5) continue;
                double ax = Median(a.Select(g => g.X).ToList()), ay = Median(a.Select(g => g.Y).ToList());
                double bx = Median(b.Select(g => g.X).ToList()), by = Median(b.Select(g => g.Y).ToList());
                double lg = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
                if (lg < 10) continue;
                double chord = Math.Atan2(by - ay, bx - ax);
                var cogs = fixy.Where(g => g.Cog.HasValue && g.V >= minSpeed).Select(g => g.Cog.Value).ToList();
                double dop = cogs.Count >= 10 ? Math.Atan2(cogs.Average(Math.Sin), cogs.Average(Math.Cos)) : double.NaN;
                // Odstup hran: zmena d mezi zacatkem a koncem prujezdu (median v prvnich a poslednich 2 m).
                var phiT = new List<double>();
                foreach (var side in new[] { CorridorSide.Left, CorridorSide.Right })
                {
                    var o = cistAll[side].Where(x => x.T >= r.T0 && x.T <= r.T1).ToList();
                    var oa = o.Where(x => x.S - s0 <= 2).ToList(); var ob = o.Where(x => s1 - x.S <= 2).ToList();
                    if (oa.Count < 5 || ob.Count < 5) continue;
                    double dsr = Median(ob.Select(x => x.S).ToList()) - Median(oa.Select(x => x.S).ToList());
                    if (dsr < 10) continue;
                    double dd = Median(ob.Select(x => x.D).ToList()) - Median(oa.Select(x => x.D).ToList());
                    if (Math.Abs(dd) > 1.5) continue;
                    phiT.Add(Math.Asin(Math.Max(-1, Math.Min(1, dd / dsr))));
                }
                if (phiT.Count == 0) continue;
                double phiMean = phiT.Average();
                double az = r.SegAz; if (Math.Abs(Wrap(az - chord)) > Math.PI / 2) az += Math.PI;
                double em = Conversions.NormalizeHalfOrientation(az - (chord + phiMean)) * 180 / Math.PI;
                double emD = double.IsNaN(dop) ? double.NaN : Conversions.NormalizeHalfOrientation(az - (dop + phiMean)) * 180 / Math.PI;
                double cd = double.IsNaN(dop) ? double.NaN : Wrap(chord - dop) * 180 / Math.PI;
                mapy.Add(em); mapyD.Add(emD);
                Console.WriteLine(Inv($"  {r.T0:HH:mm:ss}  {r.Way,11} {r.SegAz * 180 / Math.PI,6:F1}  {lg,6:F1}  {(r.T1 - r.T0).TotalSeconds,5:F0}   {cd,8:F2}       {phiT.Count}     {em,8:F2}            {emD,7:F2}"));
                Console.WriteLine(Inv($"KRM|{ride}|{r.T0:HH:mm:ss}|{r.Way}|{SegKey(r.Way, r.SegAz).Item2}|{lg:F1}|{(r.T1 - r.T0).TotalSeconds:F0}|{cd:F3}|{em:F3}|{emD:F3}|{phiT.Count}"));
            }
            Console.WriteLine(Inv($"  prujezdu {mapy.Count}: chyba mapy p50 {mapy.Median:F2} (robustni sd {Sd(mapy):F2}), s Dopplerem p50 {mapyD.Median:F2} deg"));

            // ================================================================ 3. POSUN PROTI GPS (pro srovnani s M8)
            var pts = HeadingPoints(gpsAll.Select(g => (g.T, g.X, g.Y, (double?)g.V, g.Cog)).ToList(), minSpeed);
            var pT = pts.Select(p => p.T).ToList();
            var dopc = new Stats("dop");
            foreach (var p in pts) if (p.Cog.HasValue) dopc.Add(Wrap(p.Cog.Value - p.Disp) * 180 / Math.PI);
            var rAll = new Stats("r"); long lastBin = long.MinValue;
            foreach (var o in v0.Corridor.OkCycles.OrderBy(o => o.T))
            {
                long bin = o.T.Ticks / TimeSpan.FromSeconds(0.5).Ticks;
                if (bin == lastBin) continue;
                int k = LastAtOrBefore(pT, o.T.AddSeconds(0.1));
                if (k < 0 || Math.Abs((pts[k].T - o.T).TotalSeconds) > 0.1) continue;
                rAll.Add(Conversions.NormalizeHalfOrientation(o.Z - pts[k].Disp) * 180 / Math.PI);
                lastBin = bin;
            }
            Console.WriteLine();
            Console.WriteLine(Inv($"3. POSUN kurzu koridoru proti smeru posunu GPS (jako M8-4, vsechny druhy): p50 {rAll.Median:F2} (n {rAll.Count}); Doppler - posun {dopc.Median:F2} deg"));
            Console.WriteLine(Inv($"KRR|{ride}|{rAll.Count}|{rAll.Median:F3}|{dopc.Median:F3}|{mapy.Count}|{mapy.Median:F3}|{mapyD.Median:F3}"));
        }

        private sealed class EdgeObs
        {
            public DateTime T;
            public double S, V, Psi, Phi, D, XBar, Fx, Fy, Tx, Ty;

            public static EdgeObs Make(DateTime t, double s, double v, double psi, double phi, double fx, double fy, double tx, double ty)
            {
                // d podel leve normaly n = (-sin φ, cos φ); x̄ = stred usecky promitnuty na smer primky.
                double d = -Math.Sin(phi) * fx + Math.Cos(phi) * fy;
                double xbar = Math.Cos(phi) * (fx + tx) / 2 + Math.Sin(phi) * (fy + ty) / 2;
                return new EdgeObs { T = t, S = s, V = v, Psi = psi, Phi = phi, D = d, XBar = xbar, Fx = fx, Fy = fy, Tx = tx, Ty = ty };
            }

            /// <summary>Tataz primka pootocena o <paramref name="dl"/> kolem bodu (cx, cy) v ramci robotu.</summary>
            public EdgeObs Rotated(double dl, double cx, double cy)
            {
                double co = Math.Cos(dl), si = Math.Sin(dl);
                (double, double) R(double x, double y) => (cx + co * (x - cx) - si * (y - cy), cy + si * (x - cx) + co * (y - cy));
                var (fx, fy) = R(Fx, Fy); var (tx, ty) = R(Tx, Ty);
                return Make(T, S, V, Psi, Phi + dl, fx, fy, tx, ty);
            }
        }

        private sealed class SplitWindow
        {
            public DateTime T0;
            public double Ds, DdDs, ERaw, ECorr, Road, XBar, AbsD, Omega;
        }

        /// <summary>
        /// Robustni cisteni: klouzavy median φ a d pres ±0,5 m drahy; vzorky dal nez 3° / 0,2 m od
        /// nej se zahodi (primka na jinem rysu, vjezd, odbocka).
        /// </summary>
        private static List<EdgeObs> Vycistit(List<EdgeObs> o)
        {
            var s = o.OrderBy(x => x.S).ToList();
            var res = new List<EdgeObs>(s.Count);
            int lo = 0, hi = 0;
            for (int i = 0; i < s.Count; i++)
            {
                while (s[i].S - s[lo].S > 0.5) lo++;
                while (hi + 1 < s.Count && s[hi + 1].S - s[i].S <= 0.5) hi++;
                if (hi - lo + 1 < 3) continue;
                var w = s.Skip(lo).Take(hi - lo + 1).ToList();
                double mp = Median(w.Select(x => x.Phi).ToList()), md = Median(w.Select(x => x.D).ToList());
                if (Math.Abs(s[i].Phi - mp) > 3 * Math.PI / 180 || Math.Abs(s[i].D - md) > 0.2) continue;
                res.Add(s[i]);
            }
            return res;
        }

        /// <summary>
        /// Okna ~<paramref name="windowM"/> jizdy. Beh se deli na mezere drahy &gt; 1 m a na skoku rezidua
        /// <c>d − ∫ sin φ ds</c> o vic nez 0,15 m (prechod na jinou caru). Na koncich median v 1,5 m.
        /// </summary>
        private static List<SplitWindow> OknaHrany(List<EdgeObs> o, double windowM)
        {
            var res = new List<SplitWindow>();
            // behy
            var behy = new List<List<EdgeObs>>();
            List<EdgeObs> cur = null; double rez = 0;
            for (int k = 0; k < o.Count; k++)
            {
                bool novy = cur == null || o[k].S - cur[^1].S > 1.0;
                if (!novy)
                {
                    var p = cur[^1];
                    // Rezidum (d - d0) - ∫ sin φ ds se mezi sousednimi vzorky meni jen sumem; skok = jiny rys.
                    double r2 = rez + 0.5 * (Math.Sin(p.Phi) + Math.Sin(o[k].Phi)) * (o[k].S - p.S);
                    double residNew = (o[k].D - cur[0].D) - r2, residPrev = (p.D - cur[0].D) - rez;
                    if (Math.Abs(residNew - residPrev) > 0.15) novy = true;
                    else rez = r2;
                }
                if (novy) { cur = new List<EdgeObs>(); behy.Add(cur); rez = 0; }
                cur.Add(o[k]);
            }
            foreach (var b in behy)
            {
                int i = 0;
                while (i < b.Count)
                {
                    int j = i;
                    while (j + 1 < b.Count && b[j + 1].S - b[i].S <= windowM) j++;
                    double ds = b[j].S - b[i].S;
                    if (ds >= 0.75 * windowM)
                    {
                        var a = b.Skip(i).Take(j - i + 1).Where(x => x.S - b[i].S <= 1.5).ToList();
                        var z = b.Skip(i).Take(j - i + 1).Where(x => b[j].S - x.S <= 1.5).ToList();
                        if (a.Count >= 5 && z.Count >= 5)
                        {
                            double sA = Median(a.Select(x => x.S).ToList()), sB = Median(z.Select(x => x.S).ToList());
                            double dd = Median(z.Select(x => x.D).ToList()) - Median(a.Select(x => x.D).ToList());
                            double integ = 0;
                            for (int k = i; k < j; k++)
                            {
                                double q0 = Math.Max(b[k].S, sA), q1 = Math.Min(b[k + 1].S, sB);
                                if (q1 > q0) integ += 0.5 * (Math.Sin(b[k].Phi) + Math.Sin(b[k + 1].Phi)) * (q1 - q0);
                            }
                            double dsAB = sB - sA;
                            if (dsAB >= 0.5 * windowM && Math.Abs(dd) <= 1.5)
                            {
                                double road = (Median(z.Select(x => x.Psi + x.Phi).ToList()) - Median(a.Select(x => x.Psi + x.Phi).ToList()));
                                double xbar = Median(b.Skip(i).Take(j - i + 1).Select(x => x.XBar).ToList());
                                double eRaw = (integ - dd) / dsAB;
                                double eCorr = eRaw - xbar * road / dsAB;
                                double dt = (z[z.Count / 2].T - a[a.Count / 2].T).TotalSeconds;
                                res.Add(new SplitWindow
                                {
                                    T0 = b[i].T, Ds = dsAB, DdDs = dd / dsAB,
                                    ERaw = eRaw * 180 / Math.PI, ECorr = eCorr * 180 / Math.PI, Road = road * 180 / Math.PI,
                                    XBar = xbar, AbsD = Math.Abs(Median(b.Skip(i).Take(j - i + 1).Select(x => x.D).ToList())),
                                    Omega = dt > 0 ? (Median(z.Select(x => x.Psi).ToList()) - Median(a.Select(x => x.Psi).ToList())) / dt * 180 / Math.PI : double.NaN,
                                });
                            }
                        }
                    }
                    i = j + 1;
                }
            }
            return res;
        }

        private sealed class SegRun { public DateTime T0, T1; public long Way; public double SegAz; }

        /// <summary>Souvisle prujezdy useku z prirazenych cyklu (v kazdem 0,5 s binu jen prevazujici usek).</summary>
        private static List<SegRun> Pruchody(List<(DateTime T, long WayId, double SegAz, CorridorSide Side, double Z)> ok)
        {
            if (ok.Count == 0) return new List<SegRun>();
            DateTime t0 = ok[0].T;
            var dom = ok.GroupBy(o => (long)Math.Floor((o.T - t0).TotalSeconds / 0.5))
                        .Select(g => g.GroupBy(o => SegKey(o.WayId, o.SegAz)).OrderByDescending(k => k.Count()).First().First())
                        .OrderBy(o => o.T).ToList();
            var res = new List<SegRun>();
            SegRun cur = null; (long, int) curKey = default; int n = 0;
            foreach (var o in dom)
            {
                var key = SegKey(o.WayId, o.SegAz);
                if (cur != null && key.Equals(curKey) && (o.T - cur.T1).TotalSeconds <= 5) { cur.T1 = o.T; n++; continue; }
                if (cur != null && n >= 6) res.Add(cur);
                cur = new SegRun { T0 = o.T, T1 = o.T, Way = o.WayId, SegAz = o.SegAz }; curKey = key; n = 1;
            }
            if (cur != null && n >= 6) res.Add(cur);
            return res;
        }
    }
}
