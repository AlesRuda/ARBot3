using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ARBot.Analyze
{
    /// <summary>
    /// <b>Souhrn M8 pres jizdy</b> (<c>m8souhrn &lt;adresar&gt;</c>): cte vystupy <c>kompasab --jenm8</c>
    /// (jeden <c>*.txt</c> na jizdu) a z jejich strojovych radku <c>M8A|</c>, <c>M8T|</c>, <c>M8N|</c>,
    /// <c>M8C|</c>, <c>M8G|</c> spocita souhrn: prenos vnesene chyby mapy do kurzu a biasu kompasu po
    /// kategoriich, chybu azimutu mezi useky bez GPS s intervalem spolehlivosti (bootstrap pres jizdy),
    /// sklon skoku biasu proti skoku chyby (permutacni test) a spolecny posun proti GPS.
    /// <para>Interval spolehlivosti je pres jizdy, ne pres prechody: prechody jedne jizdy sdileji
    /// mapu, kamery i stav filtru, takze nezavisle nejsou. Viz doc/plan-ekf-chyby-senzoru.md, faze 2, O4.</para>
    /// </summary>
    internal static class M8Summary
    {
        private static readonly CultureInfo Ci = CultureInfo.InvariantCulture;

        public static void Run(string folder)
        {
            if (folder == null || !Directory.Exists(folder)) { Console.Error.WriteLine($"m8souhrn: adresar '{folder}' neexistuje."); return; }
            var A = new List<string[]>(); var T = new List<string[]>(); var N = new List<string[]>();
            var C = new List<string[]>(); var G = new List<string[]>();
            foreach (var f in Directory.GetFiles(folder, "*.txt").OrderBy(x => x, StringComparer.Ordinal))
                foreach (var line in File.ReadLines(f))
                {
                    var l = line.Trim();
                    var dst = l.StartsWith("M8A|") ? A : l.StartsWith("M8T|") ? T : l.StartsWith("M8N|") ? N
                            : l.StartsWith("M8C|") ? C : l.StartsWith("M8G|") ? G : null;
                    dst?.Add(l.Split('|').Skip(1).ToArray());
                }
            var rnd = new Random(1);

            // ---------------- 1. prenos
            Console.WriteLine("1. PRENOS vnesene chyby azimutu mapy (podil zmeny / delta): median pres jizdy vazeny poctem vzorku, [rozsah medianu jizd], pocet jizd");
            var pairs = new List<string> { "V0+g-V0", "V1+g-V1", "V1+g5-V1", "V0+seg-V0", "V1+seg-V1", "V0+h-V0", "V1+h-V1" };
            foreach (var v in new[] { 0, 1 }) foreach (var lag in new[] { "0-10 s", "10-30 s", "30-60 s", "> 60 s" }) pairs.Add($"V{v}+seg-V{v}@{lag}");
            string[] cats = { "koridor", "mezera 10-60 s", "mezera > 60 s", "klid < 30 s", "klid >= 30 s" };
            Console.WriteLine("  dvojice                 kategorie          kurz  [rozsah]       jizd    bias  [rozsah]");
            foreach (var pr in pairs)
                foreach (var cat in cats)
                {
                    var rows = A.Where(r => r[1] == pr && r[2] == cat).ToList();
                    if (rows.Count == 0) continue;
                    var th = rows.Select(r => (V: D(r[4]), W: int.Parse(r[3], Ci))).ToList();
                    var b = rows.Select(r => (V: D(r[7]), W: int.Parse(r[3], Ci))).Where(x => !double.IsNaN(x.V)).ToList();
                    string bt = b.Count == 0 ? "     -" : string.Format(Ci, "{0,6:F2} [{1,5:F2}..{2,5:F2}]", WMed(b), b.Min(x => x.V), b.Max(x => x.V));
                    Console.WriteLine(string.Format(Ci, "  {0,-23} {1,-15} {2,6:F2} [{3,5:F2}..{4,5:F2}] {5,3}   {6}",
                        pr, cat, WMed(th), th.Min(x => x.V), th.Max(x => x.V), rows.Count, bt));
                }
            Console.WriteLine();
            foreach (var (vzor, popis) in new[] { ("g", "vsude +delta, chyba mapy"), ("h", "vsude +delta jen do kurzu, jako natoceni kamery") })
            {
                Console.WriteLine($"  PO JIZDACH, co pridava bias kompasu: kurz V1 - V0 ({popis}), n vzorku V1:");
                Console.WriteLine("  jizda               " + string.Join("", cats.Select(k => k.PadRight(17))));
                foreach (var rd in A.Select(r => r[0]).Distinct().OrderBy(x => x, StringComparer.Ordinal))
                {
                    string Bunka(string cat)
                    {
                        var a1 = A.FirstOrDefault(r => r[0] == rd && r[1] == $"V1+{vzor}-V1" && r[2] == cat);
                        var a0 = A.FirstOrDefault(r => r[0] == rd && r[1] == $"V0+{vzor}-V0" && r[2] == cat);
                        if (a1 == null || a0 == null) return "        -        ";
                        return string.Format(Ci, "{0,6:F2} (n {1,5})", D(a1[4]) - D(a0[4]), int.Parse(a1[3], Ci)).PadRight(17);
                    }
                    Console.WriteLine($"  {rd,-18}  " + string.Join("", cats.Select(Bunka)));
                }
            }

            // ---------------- 2. chyba mezi useky bez GPS
            Console.WriteLine();
            Console.WriteLine("2. CHYBA AZIMUTU MAPY MEZI USEKY bez GPS (skok kurz koridoru - integral gyra; shodny druh koridoru)");
            var nul = N.Where(r => !double.IsNaN(D(r[4]))).ToList();
            var sn = nul.Select(r => D(r[4])).ToList();
            List<string[]> Tr(Func<string[], bool> cond) => T.Where(r => r[6] == "1" && !double.IsNaN(D(r[9])) && cond(r)).ToList();
            foreach (var (nazev, cond) in new (string, Func<string[], bool>)[]
                     {
                         ("otoceni < 10 deg (HLAVNI)", r => Math.Abs(D(r[8])) < 10),
                         ("vsechny prechody", r => true),
                         ("otoceni > 30 deg", r => Math.Abs(D(r[8])) > 30),
                         ("jina cesta (way)", r => r[2] != r[3]),
                         ("|dAz mapy| > 3 deg", r => Math.Abs(D(r[4])) > 3),
                     })
            {
                var trs = Tr(cond);
                var st = trs.Select(r => D(r[9])).ToList();
                if (st.Count < 3) { Console.WriteLine($"  {nazev,-26} n {st.Count} (malo)"); continue; }
                double a = Rsd(st), bN = Rsd(sn);
                double sig = Math.Sqrt(Math.Max(0, (a * a - bN * bN) / 2));
                var (lo, hi) = BootSigma(trs, nul, rnd);
                Console.WriteLine(string.Format(Ci,
                    "  {0,-26} n {1,3} ({2} jizd)  p50 {3,6:F2}  rsd {4,5:F2}  |s| p90 {5,5:F2} | uvnitr useku n {6,3} rsd {7,5:F2}  => sd chyby na usek {8:F2} deg (90% CI {9:F2}..{10:F2})",
                    nazev, st.Count, trs.Select(r => r[0]).Distinct().Count(), Pct(st, 50), a, Pct(st.Select(Math.Abs).ToList(), 90),
                    sn.Count, bN, sig, lo, hi));
            }
            Console.WriteLine("  po jizdach: prechody (otoceni < 10 deg) / uvnitr useku, robustni sd a max |s|:");
            foreach (var rd in T.Select(r => r[0]).Concat(N.Select(r => r[0])).Distinct().OrderBy(x => x, StringComparer.Ordinal))
            {
                var st = Tr(r => r[0] == rd && Math.Abs(D(r[8])) < 10).Select(r => D(r[9])).ToList();
                var sr = nul.Where(r => r[0] == rd).Select(r => D(r[4])).ToList();
                Console.WriteLine(string.Format(Ci, "  {0,-18} prechodu {1,3} rsd {2,5} | uvnitr {3,3} rsd {4,5} | max |s| {5,5}",
                    rd, st.Count, st.Count >= 3 ? Rsd(st).ToString("F2", Ci) : "-", sr.Count, sr.Count >= 3 ? Rsd(sr).ToString("F2", Ci) : "-",
                    st.Count > 0 ? st.Max(Math.Abs).ToString("F1", Ci) : "-"));
            }

            // ---------------- 3. skok biasu
            Console.WriteLine();
            Console.WriteLine("3. SKOK BIASU na prechodu proti skoku chyby s (prechody s otocenim < 10 deg; V2 bez koridoru = negativni kontrola)");
            var trb = Tr(r => Math.Abs(D(r[8])) < 10 && !double.IsNaN(D(r[10])));
            foreach (var (nazev, y) in new (string, Func<string[], double>)[]
                     { ("V1", r => D(r[10])), ("V2", r => D(r[11])), ("V1-V2", r => D(r[10]) - D(r[11])) })
            {
                var xy = trb.Select(r => (X: D(r[9]), Y: y(r))).Where(p => !double.IsNaN(p.Y)).ToList();
                double b = Slope(xy);
                int cnt = 0, P = 2000;
                var ys = xy.Select(p => p.Y).ToList();
                for (int k = 0; k < P; k++)
                {
                    Shuffle(ys, rnd);
                    if (Math.Abs(Slope(xy.Select((p, i) => (p.X, ys[i])).ToList())) >= Math.Abs(b)) cnt++;
                }
                var byr = trb.GroupBy(r => r[0]).ToDictionary(g => g.Key, g => g.Select(r => (X: D(r[9]), Y: y(r))).Where(p => !double.IsNaN(p.Y)).ToList());
                var keys = byr.Keys.OrderBy(x => x, StringComparer.Ordinal).ToList();
                var bs = new List<double>();
                for (int k = 0; k < 2000 && keys.Count > 0; k++)
                {
                    var l = Enumerable.Range(0, keys.Count).SelectMany(_ => byr[keys[rnd.Next(keys.Count)]]).ToList();
                    double v = Slope(l); if (!double.IsNaN(v)) bs.Add(v);
                }
                Console.WriteLine(string.Format(Ci, "  {0,-6} n {1,3}, sklon dbias/s {2,6:F3} (90% CI {3,6:F3}..{4,6:F3}, bootstrap pres jizdy), permutacni p {5:F3}",
                    nazev, xy.Count, b, Pct(bs, 5), Pct(bs, 95), cnt / (double)P));
            }
            var db1 = trb.Select(r => Math.Abs(D(r[10]))).ToList();
            var dbn = N.Select(r => D(r[5])).Where(x => !double.IsNaN(x)).Select(Math.Abs).ToList();
            Console.WriteLine(string.Format(Ci, "  |dbias V1| na prechodu: p50 {0:F2} p90 {1:F2} deg (n {2}); uvnitr useku: p50 {3:F2} p90 {4:F2} (n {5})",
                Pct(db1, 50), Pct(db1, 90), db1.Count, Pct(dbn, 50), Pct(dbn, 90), dbn.Count));

            // ---------------- 4. spolecny posun
            Console.WriteLine();
            Console.WriteLine("4. SPOLECNY POSUN kurzu koridoru proti smeru posunu GPS [deg] (p50 / robustni sd / n) a kontrola Doppler - posun");
            foreach (var rd in C.Select(r => r[0]).Distinct().OrderBy(x => x, StringComparer.Ordinal))
            {
                var rows = C.Where(r => r[0] == rd).ToList();
                Console.WriteLine($"  {rd,-18} " + string.Join("  ", rows.Select(r => string.Format(Ci, "{0,-5} {1,6:F2}/{2,5:F2}/{3,4}", r[1], D(r[3]), D(r[4]), r[2])))
                                  + string.Format(Ci, "   Doppler {0,5:F2}", D(rows[0][5])));
            }

            // ---------------- 5. gyro
            Console.WriteLine();
            Console.WriteLine("5. GYRO: bias za jizdy z GPS / klidovy [deg/h], meritko proti GPS pres otocky > 30 deg [%] (n)");
            foreach (var r in G)
                Console.WriteLine(string.Format(Ci, "  {0,-18} {1,7} / {2,7}   meritko {3,7} % (n {4})", r[0], r[1], r[2], r[4], r[3]));
        }

        private static double D(string s) => double.TryParse(s, NumberStyles.Float, Ci, out double d) ? d : double.NaN;

        private static double Pct(List<double> v, double p)
        {
            var s = v.Where(x => !double.IsNaN(x)).OrderBy(x => x).ToList();
            if (s.Count == 0) return double.NaN;
            double k = (s.Count - 1) * p / 100.0;
            int f = (int)Math.Floor(k), c = Math.Min(f + 1, s.Count - 1);
            return s[f] + (s[c] - s[f]) * (k - f);
        }

        /// <summary>Robustni sd = (p84 - p16) / 2.</summary>
        private static double Rsd(List<double> v) => v.Count >= 3 ? (Pct(v, 84.13) - Pct(v, 15.87)) / 2 : double.NaN;

        /// <summary>Median vazeny poctem vzorku jizdy (kazda jizda ma vahu n).</summary>
        private static double WMed(List<(double V, int W)> v)
        {
            var s = v.Where(x => !double.IsNaN(x.V)).OrderBy(x => x.V).ToList();
            if (s.Count == 0) return double.NaN;
            double tot = s.Sum(x => (double)x.W), acc = 0;
            foreach (var x in s) { acc += x.W; if (acc >= tot / 2) return x.V; }
            return s[^1].V;
        }

        private static double Slope(List<(double X, double Y)> xy)
        {
            var l = xy.Where(p => !double.IsNaN(p.X) && !double.IsNaN(p.Y)).ToList();
            if (l.Count < 3) return double.NaN;
            double mx = l.Average(p => p.X), my = l.Average(p => p.Y);
            double sxx = l.Sum(p => (p.X - mx) * (p.X - mx)), sxy = l.Sum(p => (p.X - mx) * (p.Y - my));
            return sxx > 0 ? sxy / sxx : double.NaN;
        }

        private static void Shuffle(List<double> l, Random r)
        {
            for (int i = l.Count - 1; i > 0; i--) { int j = r.Next(i + 1); (l[i], l[j]) = (l[j], l[i]); }
        }

        /// <summary>90% interval odhadu sd chyby na usek, bootstrap pres jizdy (prechody i kontrola dane jizdy spolu).</summary>
        private static (double Lo, double Hi) BootSigma(List<string[]> trs, List<string[]> nul, Random rnd)
        {
            var rt = trs.GroupBy(r => r[0]).ToDictionary(g => g.Key, g => g.Select(r => D(r[9])).ToList());
            var rn = nul.GroupBy(r => r[0]).ToDictionary(g => g.Key, g => g.Select(r => D(r[4])).ToList());
            var keys = rt.Keys.Union(rn.Keys).OrderBy(x => x, StringComparer.Ordinal).ToList();
            var est = new List<double>();
            for (int k = 0; k < 2000; k++)
            {
                var ks = Enumerable.Range(0, keys.Count).Select(_ => keys[rnd.Next(keys.Count)]).ToList();
                var st = ks.SelectMany(x => rt.TryGetValue(x, out var l) ? l : new List<double>()).ToList();
                var sn = ks.SelectMany(x => rn.TryGetValue(x, out var l) ? l : new List<double>()).ToList();
                if (st.Count < 3 || sn.Count < 3) continue;
                double a = Rsd(st), b = Rsd(sn);
                est.Add(Math.Sqrt(Math.Max(0, (a * a - b * b) / 2)));
            }
            return (Pct(est, 5), Pct(est, 95));
        }
    }
}
