using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ARBot.Analyze
{
    /// <summary>
    /// <b>Souhrn rozkladu posunu kurzu koridoru pres jizdy</b> (<c>rozkladsouhrn &lt;adresar&gt;</c>): cte
    /// vystupy <c>rozkladkoridoru</c> (jeden <c>*.txt</c> na jizdu) a z radku <c>KRW|</c>, <c>KRE|</c>,
    /// <c>KRM|</c>, <c>KRR|</c> spocita:
    /// <list type="bullet">
    /// <item>chybu smeru hrany po jizdach a stranach z modelu s pevnymi efekty jizdy
    /// <c>e = a_jizda + b·(|d| − 1,5 m) + L·κ + c·ω</c> nad surovym e (bez korekce paky): κ je zmena
    /// smeru cesty na metr, L ucinna paka. <c>a</c> je konstantni chyba smeru — natoceni kamery spolu
    /// s konstantnimi posuny segmentace a projekce, takze cist jde jen jeho ZMENA (napr. pred a po
    /// zmene montaze), ne absolutni hodnota. Zavislost na odstupu <c>b</c> natoceni neni;</item>
    /// <item>chybu azimutu mapy po usecich pres jizdy (opakovatelnost = vlastnost mapy);</item>
    /// <item>rozklad posunu po jizdach (diagnostika, ne overeni — viz <c>RunCorridorSplit</c>).</item>
    /// </list>
    /// Intervaly spolehlivosti jsou bootstrap pres jizdy. Viz tema <c>vid-kalibrace-kamer-bias</c>.
    /// </summary>
    internal static class RozkladSummary
    {
        private static readonly CultureInfo Ci = CultureInfo.InvariantCulture;

        private sealed class Okno { public string Ride, Side; public double E, AbsD, Omega, Road, K; public int Idx; }

        public static void Run(string folder)
        {
            if (folder == null || !Directory.Exists(folder)) { Console.Error.WriteLine($"rozkladsouhrn: adresar '{folder}' neexistuje."); return; }
            var W = new List<Okno>(); var M = new List<string[]>(); var R = new List<string[]>();
            foreach (var f in Directory.GetFiles(folder, "*.txt").OrderBy(x => x, StringComparer.Ordinal))
                foreach (var line in File.ReadLines(f))
                {
                    var p = line.Trim().Split('|');
                    // Surove e (p[6]) a zakriveni κ = Road/Δs [deg/m]: paka se odhaduje z dat, korekce
                    // stredem useku (p[7]) ji precenuje.
                    if (p[0] == "KRW" && p.Length >= 12)
                        W.Add(new Okno { Ride = p[1], Side = p[2], E = D(p[6]), Road = D(p[8]), K = D(p[8]) / D(p[4]),
                                         AbsD = D(p[10]), Omega = D(p[11]), Idx = W.Count });
                    else if (p[0] == "KRM") M.Add(p.Skip(1).ToArray());
                    else if (p[0] == "KRR") R.Add(p.Skip(1).ToArray());
                }
            int pred = W.Count;
            // Okna s otacenim nad 1 deg/s ven: na nich model selhava (casovy posun snimku a odometrie,
            // zbytek paky) a clen c·ω by pak tahal a ostatnich oken o stupne.
            W = W.Where(w => !double.IsNaN(w.E) && !double.IsNaN(w.AbsD) && !double.IsNaN(w.Omega) && !double.IsNaN(w.K) && Math.Abs(w.Omega) <= 1).ToList();
            var rnd = new Random(1);
            var rides = W.Select(w => w.Ride).Concat(R.Select(r => r[0])).Distinct().OrderBy(Datum).ThenBy(x => x, StringComparer.Ordinal).ToList();

            // ---------------- 1. kamera: pevne efekty jizdy
            Console.WriteLine($"1. CHYBA SMERU HRANY (kamera + segmentace + prolozeni), okna s otacenim <= 1 deg/s ({W.Count} z {pred});");
            Console.WriteLine("   model nad surovym e: e = a_jizda + b·(|d| - 1,5 m) + L·κ + c·ω s pevnymi efekty jizdy (κ = zmena smeru cesty [deg/m], L = ucinna paka [m])");
            var a = new Dictionary<(string, string), (double A, int N)>();
            var koef = new Dictionary<string, (double B, double L, double C)>();
            foreach (var side in new[] { "leva", "prava" })
            {
                var ws = W.Where(w => w.Side == side).ToList();
                var (b, ll, cc) = Fe(ws);
                var bb = new List<double>(); var lb = new List<double>(); var cb = new List<double>();
                var byRide = ws.GroupBy(w => w.Ride).ToDictionary(g => g.Key, g => g.ToList());
                var keys = byRide.Keys.OrderBy(x => x, StringComparer.Ordinal).ToList();
                for (int k = 0; k < 1000 && keys.Count > 1; k++)
                {
                    var l = Enumerable.Range(0, keys.Count).SelectMany(i => byRide[keys[rnd.Next(keys.Count)]].Select(w => new Okno { Ride = w.Ride + "#" + i, Side = w.Side, E = w.E, AbsD = w.AbsD, Omega = w.Omega, K = w.K, Road = w.Road, Idx = w.Idx })).ToList();
                    var (b1, l1, c1) = Fe(l); bb.Add(b1); lb.Add(l1); cb.Add(c1);
                }
                Console.WriteLine(string.Format(Ci, "  {0,-5} oken {1,4} ({2} jizd): b = {3,6:F2} deg/m odstupu (90% CI {4:F2}..{5:F2}), paka L = {6,5:F2} m ({7:F2}..{8:F2}), c = {9,6:F3} s (otaceni; {10:F3}..{11:F3}); CI bootstrap pres jizdy",
                    side, ws.Count, keys.Count, b, Pct(bb, 5), Pct(bb, 95), ll, Pct(lb, 5), Pct(lb, 95), cc, Pct(cb, 5), Pct(cb, 95)));
                koef[side] = (b, ll, cc);
                foreach (var rd in keys)
                {
                    var l = byRide[rd];
                    var res = l.Select(w => w.E - b * (w.AbsD - 1.5) - ll * w.K - cc * w.Omega).ToList();
                    a[(rd, side)] = (Median(res), l.Count);
                }
            }
            Console.WriteLine();
            Console.WriteLine("  po jizdach: a (konstantni chyba smeru pri |d| = 1,5 m, κ = 0, ω = 0; 90% interval z blokoveho bootstrapu po 4 sousednich oknech,");
            Console.WriteLine("  bez nejistoty koeficientu, tedy spise uzky), surovy median e, |d| p50; symetricka a antisymetricka slozka a");
            Console.WriteLine("  jizda               leva: a [90% CI]      e     |d|     prava: a [90% CI]      e     |d|     (aL+aR)/2  (aL-aR)/2");
            foreach (var rd in rides)
            {
                string Bunka(string side, out double aa)
                {
                    aa = double.NaN;
                    if (!a.TryGetValue((rd, side), out var x)) return "          -                       ";
                    var l = W.Where(w => w.Ride == rd && w.Side == side).OrderBy(w => w.Idx).ToList();
                    var (bS, lS, cS) = koef[side];
                    var res = l.Select(w => w.E - bS * (w.AbsD - 1.5) - lS * w.K - cS * w.Omega).ToList();
                    // Blokovy bootstrap: sousedni okna sdileji tutez hranu, nezavisla nejsou.
                    var bloky = Enumerable.Range(0, (res.Count + 3) / 4).Select(i => res.Skip(4 * i).Take(4).ToList()).ToList();
                    var boot = new List<double>();
                    for (int k = 0; k < 500; k++) boot.Add(Median(Enumerable.Range(0, bloky.Count).SelectMany(_ => bloky[rnd.Next(bloky.Count)]).ToList()));
                    aa = x.A;
                    return string.Format(Ci, "{0,6:F2} [{1,5:F2}..{2,5:F2}] {3,6:F2} {4,5:F2} (n {5,3})", x.A, Pct(boot, 5), Pct(boot, 95),
                        Median(l.Select(w => w.E).ToList()), Median(l.Select(w => w.AbsD).ToList()), x.N);
                }
                string sl = Bunka("leva", out double aL), sp = Bunka("prava", out double aR);
                Console.WriteLine(string.Format(Ci, "  {0,-18} {1}   {2}   {3,7:F2}  {4,7:F2}", rd, sl, sp, (aL + aR) / 2, (aL - aR) / 2));
            }
            foreach (var (nazev, cond) in new (string, Func<string, bool>)[] { ("pred 29. 9.", r => Datum(r) < 20260929), ("od 29. 9.", r => Datum(r) >= 20260929) })
            {
                var sym = rides.Where(cond).Select(r => a.TryGetValue((r, "leva"), out var l) && a.TryGetValue((r, "prava"), out var p) ? (l.A + p.A) / 2 : double.NaN).Where(x => !double.IsNaN(x)).ToList();
                var lv = rides.Where(cond).Select(r => a.TryGetValue((r, "leva"), out var l) ? l.A : double.NaN).Where(x => !double.IsNaN(x)).ToList();
                var pv = rides.Where(cond).Select(r => a.TryGetValue((r, "prava"), out var p) ? p.A : double.NaN).Where(x => !double.IsNaN(x)).ToList();
                Console.WriteLine(string.Format(Ci, "  {0,-12} symetricka slozka p50 {1,6:F2} (rozsah {2:F2}..{3:F2}, {4} jizd) | leva p50 {5:F2} | prava p50 {6:F2}",
                    nazev, Pct(sym, 50), sym.DefaultIfEmpty(double.NaN).Min(), sym.DefaultIfEmpty(double.NaN).Max(), sym.Count, Pct(lv, 50), Pct(pv, 50)));
            }

            // Zavislost na odstupu i MEZI jizdami: v ramci jizdy se |d| meni malo, takze FE ji skoro nevidi.
            // Tady se pocita z medianu jizd (jizda = jeden bod, aspon 10 oken) zvlast pro stav montaze.
            Console.WriteLine();
            Console.WriteLine("  ZAVISLOST NA ODSTUPU MEZI JIZDAMI (median e jizdy bez paky a otaceni proti medianu |d| jizdy, jizdy s >= 10 okny; jizda = 1 bod):");
            foreach (var side in new[] { "leva", "prava" })
                foreach (var (nazev, cond) in new (string, Func<string, bool>)[] { ("pred 29. 9.", r => Datum(r) < 20260929), ("od 29. 9.", r => Datum(r) >= 20260929), ("vsechny", r => true) })
                {
                    var body = W.Where(w => w.Side == side && cond(w.Ride)).GroupBy(w => w.Ride).Where(g => g.Count() >= 10)
                                .Select(g => (X: Median(g.Select(w => w.AbsD).ToList()),
                                              Y: Median(g.Select(w => w.E - koef[side].L * w.K - koef[side].C * w.Omega).ToList()), R: g.Key)).ToList();
                    if (body.Count < 2) { Console.WriteLine($"    {side,-5} {nazev,-12} jizd {body.Count} (malo)"); continue; }
                    double mx = body.Average(q => q.X), my = body.Average(q => q.Y);
                    double sxx = body.Sum(q => (q.X - mx) * (q.X - mx)), sxy = body.Sum(q => (q.X - mx) * (q.Y - my));
                    double bb = sxx > 0 ? sxy / sxx : double.NaN;
                    Console.WriteLine(string.Format(Ci, "    {0,-5} {1,-12} jizd {2}: sklon {3,6:F2} deg/m, pri |d| = 1,5 m {4,6:F2} deg | {5}",
                        side, nazev, body.Count, bb, my + bb * (1.5 - mx),
                        string.Join("  ", body.OrderBy(q => q.X).Select(q => string.Format(Ci, "{0} ({1:F2} m: {2:F2})", q.R, q.X, q.Y)))));
                }

            // ---------------- 2. mapa po usecich
            Console.WriteLine();
            Console.WriteLine("2. CHYBA AZIMUTU MAPY po usecich pres jizdy (prujezdy s |tetiva - Doppler| <= 1 deg; jizdy s |Doppler - posun| > 1 deg vynechany)");
            var spatnaRef = R.Where(r => Math.Abs(D(r[3])) > 1).Select(r => r[0]).ToHashSet();
            var mOk = M.Where(m => !spatnaRef.Contains(m[0]) && !double.IsNaN(D(m[6])) && Math.Abs(D(m[6])) <= 1).ToList();
            Console.WriteLine($"  prujezdu {M.Count}, z toho pouzitych {mOk.Count}; vynechane jizdy pro referenci: {string.Join(", ", spatnaRef.DefaultIfEmpty("-"))}");
            Console.WriteLine("  cesta          az   prujezdu  jizd   chyba mapy p50  robustni sd  (Doppler p50)   pred / od 29. 9.");
            foreach (var g in mOk.GroupBy(m => (m[2], (int)Math.Round(D(m[3]) / 10.0))).OrderBy(g => g.Key.Item1).ThenBy(g => g.Key.Item2))
            {
                var em = g.Select(m => D(m[7])).ToList(); var ed = g.Select(m => D(m[8])).ToList();
                var pre = g.Where(m => Datum(m[0]) < 20260929).Select(m => D(m[7])).ToList();
                var post = g.Where(m => Datum(m[0]) >= 20260929).Select(m => D(m[7])).ToList();
                Console.WriteLine(string.Format(Ci, "  {0,11} {1,6:F0} {2,8} {3,5}   {4,8:F2}      {5,8:F2}      {6,8:F2}       {7,6} / {8,6}",
                    g.Key.Item1, g.Key.Item2, em.Count, g.Select(m => m[0]).Distinct().Count(), Pct(em, 50), em.Count >= 3 ? Rsd(em) : double.NaN,
                    Pct(ed, 50), pre.Count > 0 ? Pct(pre, 50).ToString("F2", Ci) : "-", post.Count > 0 ? Pct(post, 50).ToString("F2", Ci) : "-"));
            }
            var all = mOk.Select(m => D(m[7])).ToList();
            Console.WriteLine(string.Format(Ci, "  vsechny pouzite prujezdy: p50 {0:F2}, robustni sd {1:F2}, |chyba| p90 {2:F2} deg", Pct(all, 50), Rsd(all), Pct(all.Select(Math.Abs).ToList(), 90)));

            // ---------------- 3. rozklad posunu po jizdach (diagnostika)
            Console.WriteLine();
            Console.WriteLine("3. ROZKLAD POSUNU PO JIZDACH [deg] (diagnostika: posun ~ chyba mapy - chyba smeru; oboustranny kurz nese symetrickou slozku)");
            Console.WriteLine("  jizda              posun proti GPS   chyba mapy (prujezdu)   kamera sym. a   mapa - kamera   Doppler - posun");
            foreach (var r in R.OrderBy(r => Datum(r[0])).ThenBy(r => r[0], StringComparer.Ordinal))
            {
                double sym = a.TryGetValue((r[0], "leva"), out var l) && a.TryGetValue((r[0], "prava"), out var p) ? (l.A + p.A) / 2 : double.NaN;
                double em = D(r[5]);
                Console.WriteLine(string.Format(Ci, "  {0,-18} {1,8:F2} (n {2,5})   {3,8:F2} ({4,3})          {5,7:F2}        {6,7:F2}         {7,7:F2}",
                    r[0], D(r[2]), r[1], em, r[4], sym, em - sym, D(r[3])));
            }
        }

        /// <summary>
        /// Pevne efekty jizdy: odecist prumery v jizde a OLS pro b (|d|), L (κ) a c (ω); po prvnim
        /// prolozeni se jednou oriznou rezidua nad 4 robustni sd v ramci jizdy.
        /// </summary>
        private static (double B, double L, double C) Fe(List<Okno> ws)
        {
            var l = ws.ToList();
            for (int it = 0; it < 2; it++)
            {
                var g = l.GroupBy(w => w.Ride).Where(x => x.Count() >= 3).ToList();
                var A = new double[3, 3]; var y = new double[3];
                foreach (var grp in g)
                {
                    double m0 = grp.Average(w => w.AbsD), m1 = grp.Average(w => w.K), m2 = grp.Average(w => w.Omega), me = grp.Average(w => w.E);
                    foreach (var w in grp)
                    {
                        double[] x = { w.AbsD - m0, w.K - m1, w.Omega - m2 };
                        double e = w.E - me;
                        for (int i = 0; i < 3; i++) { y[i] += x[i] * e; for (int j = 0; j < 3; j++) A[i, j] += x[i] * x[j]; }
                    }
                }
                var bet = Solve3(A, y);
                if (bet == null) return (double.NaN, double.NaN, double.NaN);
                if (it == 1) return (bet[0], bet[1], bet[2]);
                var keep = new List<Okno>();
                foreach (var grp in g)
                {
                    var res = grp.Select(w => (w, r: w.E - bet[0] * w.AbsD - bet[1] * w.K - bet[2] * w.Omega)).ToList();
                    double med = Median(res.Select(x => x.r).ToList()), sd = Rsd(res.Select(x => x.r).ToList());
                    keep.AddRange(res.Where(x => double.IsNaN(sd) || Math.Abs(x.r - med) <= 4 * Math.Max(sd, 0.5)).Select(x => x.w));
                }
                l = keep;
            }
            return (double.NaN, double.NaN, double.NaN);
        }

        /// <summary>Soustava 3×3 Gaussovou eliminaci s vyberem pivotu; null = singularni.</summary>
        private static double[] Solve3(double[,] a, double[] b)
        {
            var m = new double[3, 4];
            for (int i = 0; i < 3; i++) { for (int j = 0; j < 3; j++) m[i, j] = a[i, j]; m[i, 3] = b[i]; }
            for (int c = 0; c < 3; c++)
            {
                int p = c;
                for (int r = c + 1; r < 3; r++) if (Math.Abs(m[r, c]) > Math.Abs(m[p, c])) p = r;
                if (Math.Abs(m[p, c]) < 1e-12) return null;
                for (int j = 0; j < 4; j++) { var t = m[c, j]; m[c, j] = m[p, j]; m[p, j] = t; }
                for (int r = 0; r < 3; r++)
                {
                    if (r == c) continue;
                    double f = m[r, c] / m[c, c];
                    for (int j = c; j < 4; j++) m[r, j] -= f * m[c, j];
                }
            }
            return new[] { m[0, 3] / m[0, 0], m[1, 3] / m[1, 1], m[2, 3] / m[2, 2] };
        }

        /// <summary>Datum jizdy z nazvu zaznamu (yyyyMMdd-...); Kolo3b/Kolo4 = Robotour 19. 9. 2026.</summary>
        private static int Datum(string ride)
            => ride.StartsWith("Kolo", StringComparison.Ordinal) ? 20260919
               : ride.Length >= 8 && int.TryParse(ride.Substring(0, 8), NumberStyles.None, Ci, out int d) ? d : 0;

        private static double D(string s) => double.TryParse(s, NumberStyles.Float, Ci, out double d) ? d : double.NaN;

        private static double Pct(List<double> v, double p)
        {
            var s = v.Where(x => !double.IsNaN(x)).OrderBy(x => x).ToList();
            if (s.Count == 0) return double.NaN;
            double k = (s.Count - 1) * p / 100.0;
            int f = (int)Math.Floor(k), c = Math.Min(f + 1, s.Count - 1);
            return s[f] + (s[c] - s[f]) * (k - f);
        }

        private static double Median(List<double> v) => Pct(v, 50);
        private static double Rsd(List<double> v) => v.Count >= 3 ? (Pct(v, 84.13) - Pct(v, 15.87)) / 2 : double.NaN;
    }
}
