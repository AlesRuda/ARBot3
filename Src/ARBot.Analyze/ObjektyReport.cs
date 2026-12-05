using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using ARBot.Common.Common;
using ARBot.Common.Communication;
using ARBot.Common.Coordinates;
using ARBot.Common.Devices;
using ARBot.Common.Vision;
using ARBot.Common.Vision.Detection;
using SkiaSharp;

namespace ARBot.Analyze
{
    /// <summary>
    /// <b>Co a na jakou vzdalenost dnesni kamery robotu vidi</b> (prikaz <c>objekty</c>, tema
    /// <c>vid-detekce-objektu</c>, 5. 12. 2026). Pusti predtrenovany detektor YOLOX (COCO, 80 trid:
    /// lide, psi, lavicky, kola, auta…) pres barevne snimky ze zaznamu a ke kazde detekci urci
    /// vzdalenost, vysku horni hrany a jestli je objekt <b>uriznuty</b> okrajem obrazu.
    ///
    /// <para><b>Proc:</b> D435 miri do zeme (sklon −20,2° / −18,6°, <c>Profile</c>), horni okraj barvy je
    /// jen par stupnu nad vodorovnou. Z geometrie vychazelo, ze clovek je cely v zaberu az od ~25 m
    /// (prava) / ~60 m (leva) a blizko jsou videt jen nohy - jestli s tim predtrenovany detektor neco
    /// udela, se da zjistit jen z realnych snimku. Rozhoduje to, jestli detekce objektu vystaci
    /// s dnesni montazi, nebo potrebuje dalsi kameru.</para>
    ///
    /// <para><b>Vzdalenost dvema cestami:</b> <b>H</b> = z hloubky - median vodorovne vzdalenosti
    /// bodu ve vnitrni polovine obdelniku (pres <see cref="ColorPixelTo3D"/>, dosah 0,6–8 m), z bodu
    /// aspon 0,1 m nad zemi, kdyz jich je dost (jinak vsech) - vnitrek obdelniku cloveka nebo lavicky
    /// trefuje i zem za nim. <b>Z</b> = spodni hrana obdelniku promitnuta na rovinu zeme
    /// (<see cref="ColorPixelTo3D.GroundPoint"/>), jen kdyz spodek neni uriznuty. Pouzije se H, jinak Z.
    /// Kde jsou obe, tiskne se jejich rozdil - rika, jak moc verit Z za dosahem hloubky.</para>
    ///
    /// <para>⚠️ <b>Projekce je ta ze zaznamu</b>, tedy jak pocital runtime: leva kamera ma do opravy
    /// <c>vid-leva-kamera-hlavni-bod</c> barvu proti hloubce posunutou o 23–28 px a jizdy od 29. 9. 2026
    /// maji obe D435 sklopene o ~2,4° vic, nez rika <c>Profile</c> (<c>hw-naklon-robotu-od-29-9</c>) -
    /// to jde do Z (prusecik se zemi) i do vysky horni hrany. ⚠️ Cas inference je z tohoto stroje (CPU),
    /// ne z robotu.</para>
    ///
    /// <para>Snimky se berou s krokem <c>--krok</c> sekund na kameru (vychozi 0,5 s): sousedni snimky
    /// 30 fps by jen opakovaly totez a YOLOX-S na CPU stoji desitky ms. Zamrzly stream (stejny obraz
    /// jako minule vybrany) se preskakuje.</para>
    /// </summary>
    public static class ObjektyReport
    {
        private static readonly CultureInfo Ci = CultureInfo.InvariantCulture;

        /// <summary>
        /// Jak blizko okraji obrazu [px] uz obdelnik plati za uriznuty. YOLOX hrany obdelniku regresi,
        /// neorezava je o okraj, takze objekt, ktery z obrazu vycniva, konci typicky par pixelu pred nim:
        /// nad Robotourem 2026 (5. 12. 2026) melo 1 657 z 11 231 detekci cloveka horni hranu 2–10 px
        /// pod okrajem (jen nohy), kdezto 11–20 px uz jen 763. 10 px = 2 % vysky 480.
        /// </summary>
        private const float OkrajPx = 10f;

        /// <summary>Nastaveni (prepinace prikazu).</summary>
        public sealed class Nastaveni
        {
            /// <summary>Cesta k modelu YOLOX (<c>.onnx</c>, <c>--model=</c>).</summary>
            public string Model;
            /// <summary>Odstup vybranych snimku jedne kamery [s] (<c>--krok=</c>).</summary>
            public double KrokS = 0.5;
            /// <summary>Prah skore detekce (<c>--prah=</c>); 0,3 jako demo YOLOX (onnx_inference.py: score_thr).</summary>
            public float Prah = 0.3f;
            /// <summary>Prah IoU pro NMS (<c>--nms=</c>); 0,45 jako demo YOLOX (nms_thr).</summary>
            public float Nms = 0.45f;
            /// <summary>Nejvic snimku na kameru a zaznam (<c>--limit=</c>), 0 = vsechny.</summary>
            public int Limit;
            /// <summary>Vlaken ONNX Runtime (<c>--vlakna=</c>).</summary>
            public int Vlakna = 4;
            /// <summary>Id trid COCO, ktere se pocitaji (<c>--tridy=</c>); null = vsechny.</summary>
            public HashSet<int> Tridy;
            /// <summary>Adresar pro snimky s obdelniky (<c>--png=</c>); null = neukladat.</summary>
            public string Png;
            /// <summary>Kolik epizod kazde tridy na kameru a zaznam ulozit jako PNG (<c>--pngnatridu=</c>).</summary>
            public int PngNaTridu = 3;
            /// <summary>Soubor CSV s radkem na detekci (<c>--csv=</c>); null = neukladat.</summary>
            public string Csv;
        }

        /// <summary>Jedna detekce s odvozenymi velicinami.</summary>
        private sealed class Det
        {
            public string Zaznam, Kamera;
            public double T;                  // s od zacatku zaznamu
            public ObjectDetection D;
            public int W, H;                  // rozmer snimku
            public bool Nahore, Dole, Bok;    // uriznuti okrajem obrazu
            public double DHloubka = double.NaN, DZem = double.NaN, Dist = double.NaN;
            public int BoduHloubky;
            public char Zdroj = '-';
            public double HorniHrana = double.NaN;
            public string Trida => CocoClasses.Name(D.ClassId);
        }

        private sealed class Kamera
        {
            public string Jmeno;
            public int Snimku, Zamrzle, BezRgb;
            public readonly List<double> Cas = new();
            public ulong PosledniOtisk;
            public readonly Dictionary<int, int> PosledniSnimekTridy = new();   // trida -> poradi snimku
            public readonly Dictionary<int, int> Epizody = new();
            public readonly Dictionary<int, int> SnimkuSTridou = new();
            public readonly Dictionary<int, int> UlozenoPng = new();
            public string Podpis;
            public ColorPixelTo3D Projektor;
            public int Horizont = int.MinValue;   // radek obrazu, od ktereho stredovy sloupec miri k zemi
        }

        /// <summary>
        /// Projde zaznamy, nad vybranymi barevnymi snimky pusti detektor a vypise souhrn na konzoli
        /// (po zaznamech a pres vsechny); volitelne CSV a PNG podle <paramref name="n"/>.
        /// </summary>
        public static void Run(IReadOnlyList<string> zaznamy, Nastaveni n)
        {
            if (string.IsNullOrWhiteSpace(n.Model) || !File.Exists(n.Model))
            {
                Console.Error.WriteLine($"Model neexistuje: {n.Model}. Stazeni (URL a SHA-256) je v models/README.md.");
                return;
            }
            if (n.Png != null) Directory.CreateDirectory(n.Png);

            using var det = new YoloxOnnxDetector(n.Model, n.Vlakna);
            Console.WriteLine(string.Format(Ci,
                "objekty: model {0} (vstup {1}x{2}, {3} trid, {4} vlakna), krok {5:F2} s na kameru, prah skore {6:F2}, NMS {7:F2}{8}",
                Path.GetFileName(n.Model), det.InputWidth, det.InputHeight, det.Classes, det.Threads,
                n.KrokS, n.Prah, n.Nms,
                n.Tridy == null ? "" : ", tridy " + string.Join(",", n.Tridy.Select(CocoClasses.Name))));
            Console.WriteLine("Vzdalenost: H = hloubka (0,6-8 m), Z = spodni hrana na rovine zeme; pouzije se H, jinak Z.");
            Console.WriteLine();

            StreamWriter csv = null;
            if (n.Csv != null)
            {
                csv = new StreamWriter(n.Csv, append: false);
                csv.WriteLine("zaznam;kamera;t_s;trida;skore;x1;y1;x2;y2;w_obr;h_obr;uriz_nahore;uriz_dole;uriz_bok;"
                              + "d_hloubka_m;bodu_hloubky;d_zem_m;d_m;zdroj;horni_hrana_m");
            }

            var vse = new List<Det>();
            var kameryVse = new List<Kamera>();
            try
            {
                foreach (var cesta in zaznamy)
                {
                    Console.WriteLine($"=== {cesta}");
                    try
                    {
                        using var rec = new RecordFile(cesta);
                        var (dety, kamery) = Jeden(rec, det, n, csv);
                        Vypis(dety, kamery, n);
                        vse.AddRange(dety);
                        kameryVse.AddRange(kamery);
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"  CHYBA: {ex.Message}");
                    }
                    Console.WriteLine();
                }
            }
            finally
            {
                csv?.Dispose();
            }

            if (zaznamy.Count > 1)
            {
                Console.WriteLine($"=== SOUHRN pres {zaznamy.Count} zaznamu");
                Vypis(vse, kameryVse, n);
            }
            if (n.Csv != null) Console.WriteLine($"CSV: {n.Csv}");
        }

        private static (List<Det>, List<Kamera>) Jeden(RecordFile rec, YoloxOnnxDetector det, Nastaveni n, StreamWriter csv)
        {
            string jmenoZaznamu = Path.GetFileNameWithoutExtension(rec.Path);
            var snimky = rec.Index.Where(e => e.MsgName == "CameraFrame").ToList();
            var dety = new List<Det>();
            var kamery = new Dictionary<string, Kamera>(StringComparer.Ordinal);
            if (snimky.Count == 0)
            {
                Console.WriteLine("  zadny CameraFrame");
                return (dety, kamery.Values.ToList());
            }
            long t0 = rec.Index.Where(e => e.CaptureTicks > 0).Select(e => e.CaptureTicks).DefaultIfEmpty(0).Min();
            long krok = (long)(n.KrokS * TimeSpan.TicksPerSecond);

            // Vyber s krokem ZVLAST za kameru (podle jmena v indexu), pak zpet v case.
            var vybrane = new List<IndexEntry>();
            foreach (var g in snimky.GroupBy(e => e.Name ?? ""))
            {
                long posledni = long.MinValue;
                int pocet = 0;
                foreach (var e in g.OrderBy(e => e.CaptureTicks))
                {
                    if (posledni != long.MinValue && e.CaptureTicks - posledni < krok) continue;
                    vybrane.Add(e);
                    posledni = e.CaptureTicks;
                    if (n.Limit > 0 && ++pocet >= n.Limit) break;
                }
            }
            vybrane.Sort((a, b) => a.CaptureTicks.CompareTo(b.CaptureTicks));

            var sw = new Stopwatch();
            var celkem = Stopwatch.StartNew();
            int poradi = 0;
            foreach (var e in vybrane)
            {
                if (!(rec.Read(e) is CameraFrame f)) continue;
                string jm = PrvniSlovo(f.Name ?? e.Name ?? "(bez jmena)");
                if (!kamery.TryGetValue(jm, out var k)) kamery[jm] = k = new Kamera { Jmeno = jm };
                if (f.ImageRGB == null) { k.BezRgb++; continue; }
                ulong otisk = Otisk(f.ImageRGB.Data);
                if (k.Snimku > 0 && otisk == k.PosledniOtisk) { k.Zamrzle++; continue; }
                k.PosledniOtisk = otisk;
                k.Snimku++;
                poradi++;

                sw.Restart();
                var nalezene = det.Detect(f.ImageRGB, n.Prah, n.Nms);
                k.Cas.Add(sw.Elapsed.TotalMilliseconds);
                if (n.Tridy != null) nalezene = nalezene.Where(d => n.Tridy.Contains(d.ClassId)).ToList();

                var proj = Projektor(k, f.Projection);
                double t = (e.CaptureTicks - t0) / (double)TimeSpan.TicksPerSecond;
                var snimekDet = new List<Det>();
                foreach (var d in nalezene)
                {
                    var x = Spocti(d, f, proj);
                    x.Zaznam = jmenoZaznamu;
                    x.Kamera = jm;
                    x.T = t;
                    snimekDet.Add(x);
                    if (csv != null) Radek(csv, x);
                }
                dety.AddRange(snimekDet);

                // Epizody: trida v tehle kamere, ktera ve PREDCHOZIM vybranem snimku nebyla, zaklada novou.
                bool ulozit = false;
                foreach (int c in snimekDet.Select(x => x.D.ClassId).Distinct())
                {
                    k.SnimkuSTridou[c] = k.SnimkuSTridou.GetValueOrDefault(c) + 1;
                    bool nova = !k.PosledniSnimekTridy.TryGetValue(c, out int p) || p != k.Snimku - 1;
                    k.PosledniSnimekTridy[c] = k.Snimku;
                    if (!nova) continue;
                    k.Epizody[c] = k.Epizody.GetValueOrDefault(c) + 1;
                    if (n.Png != null && k.UlozenoPng.GetValueOrDefault(c) < n.PngNaTridu)
                    {
                        k.UlozenoPng[c] = k.UlozenoPng.GetValueOrDefault(c) + 1;
                        ulozit = true;
                    }
                }
                if (ulozit) UlozPng(n.Png, jmenoZaznamu, jm, t, f.ImageRGB, snimekDet);
            }
            Console.WriteLine(string.Format(Ci, "  {0} snimku zpracovano za {1:F0} s", poradi, celkem.Elapsed.TotalSeconds));
            return (dety, kamery.Values.ToList());
        }

        /// <summary>Projektor barva -> robot pro kameru; prestavi se, kdyz se projekce ve snimku zmeni.</summary>
        private static ColorPixelTo3D Projektor(Kamera k, CameraProjectionInfo p)
        {
            if (p?.ColorIntrinsics == null || p.Intrinsics == null) return null;
            var c = p.ColorIntrinsics;
            string podpis = string.Format(Ci, "{0},{1},{2},{3},{4},{5}|{6}|{7}",
                c.Width, c.Height, c.Fx, c.Fy, c.PPx, c.PPy, p.Transformation, p.ColorToDepth);
            if (podpis != k.Podpis)
            {
                k.Podpis = podpis;
                k.Projektor = new ColorPixelTo3D(c, p.Intrinsics, p.CreateProjection(), p.ColorToDepth, p.DepthToColor);
                // Horizont podle montaze ze zaznamu (Profile): prvni radek stredoveho sloupce, ktery miri dolu.
                k.Horizont = c.Height;
                for (int y = 0; y < c.Height; y++)
                {
                    k.Projektor.ColorRay(c.Width / 2.0, y, out _, out var dir);
                    if (dir.Z < 0) { k.Horizont = y; break; }
                }
            }
            return k.Projektor;
        }

        private static Det Spocti(ObjectDetection d, CameraFrame f, ColorPixelTo3D proj)
        {
            int w = f.ImageRGB.Width, h = f.ImageRGB.Height;
            var x = new Det
            {
                D = d, W = w, H = h,
                Nahore = d.Y1 <= OkrajPx,
                Dole = d.Y2 >= h - OkrajPx,
                Bok = d.X1 <= OkrajPx || d.X2 >= w - OkrajPx,
            };
            if (proj == null) return x;

            // H: body vnitrni poloviny obdelniku, 7x7.
            if (f.ImageDepth != null)
            {
                var nad = new List<double>();
                var vsechny = new List<double>();
                for (int i = 0; i < 7; i++)
                    for (int j = 0; j < 7; j++)
                    {
                        int u = (int)(d.X1 + d.Width * (0.25 + 0.5 * i / 6.0));
                        int v = (int)(d.Y1 + d.Height * (0.25 + 0.5 * j / 6.0));
                        var p = proj.ToRobot(u, v, f.ImageDepth);
                        if (p.A == 0) continue;
                        double r = Math.Sqrt(p.X * p.X + p.Y * p.Y);
                        vsechny.Add(r);
                        if (p.Z > 0.1f) nad.Add(r);
                    }
                var pouzit = nad.Count >= 5 ? nad : vsechny;
                if (pouzit.Count >= 5)
                {
                    x.DHloubka = Median(pouzit);
                    x.BoduHloubky = pouzit.Count;
                }
            }

            // Z: spodni hrana na rovine zeme.
            if (!x.Dole)
            {
                var g = proj.GroundPoint((d.X1 + d.X2) / 2.0, d.Y2);
                if (g.A != 0)
                {
                    double r = Math.Sqrt(g.X * g.X + g.Y * g.Y);
                    if (r < 200) x.DZem = r;
                }
            }

            if (!double.IsNaN(x.DHloubka)) { x.Dist = x.DHloubka; x.Zdroj = 'H'; }
            else if (!double.IsNaN(x.DZem)) { x.Dist = x.DZem; x.Zdroj = 'Z'; }

            // Vyska horni hrany: paprsek stredu horni hrany ve vodorovne vzdalenosti objektu od robotu.
            if (!double.IsNaN(x.Dist))
            {
                proj.ColorRay((d.X1 + d.X2) / 2.0, d.Y1, out var o, out var dir);
                double a = dir.X * dir.X + dir.Y * dir.Y;
                double b = 2 * (o.X * dir.X + o.Y * dir.Y);
                double c = o.X * o.X + o.Y * o.Y - x.Dist * x.Dist;
                double disc = b * b - 4 * a * c;
                if (a > 1e-9 && disc >= 0)
                {
                    double tt = (-b + Math.Sqrt(disc)) / (2 * a);
                    if (tt > 0) x.HorniHrana = o.Z + tt * dir.Z;
                }
            }
            return x;
        }

        private static void Vypis(List<Det> dety, List<Kamera> kamery, Nastaveni n)
        {
            foreach (var g in kamery.GroupBy(k => k.Jmeno).OrderBy(g => g.Key))
            {
                var cas = g.SelectMany(k => k.Cas).ToList();
                var horizonty = g.Select(k => k.Horizont).Where(h => h != int.MinValue).Distinct().OrderBy(h => h).ToList();
                Console.WriteLine(string.Format(Ci,
                    "  kamera {0,-8} snimku {1,6}, zamrzlych preskoceno {2}, bez RGB {3}; inference p50 {4:F0} ms, p90 {5:F0} ms (tento stroj){6}",
                    g.Key, g.Sum(k => k.Snimku), g.Sum(k => k.Zamrzle), g.Sum(k => k.BezRgb), P(cas, 50), P(cas, 90),
                    horizonty.Count == 0 ? "" : "; horizont podle montaze v radku " + string.Join("/", horizonty)));
            }
            if (dety.Count == 0)
            {
                Console.WriteLine("  zadna detekce");
                return;
            }

            Console.WriteLine();
            Console.WriteLine("  trida          kamera    det snimku epiz skore  vzdal p10/p50/p90/max [m]   H/Z  vyska px  horni hrana  uriznute [%]");
            Console.WriteLine("                                          p50                              [%]   p50       p50 [m]    nahore dole bok");
            foreach (var g in dety.GroupBy(x => (x.Trida, x.Kamera)).OrderByDescending(g => g.Count()))
            {
                var ks = kamery.Where(k => k.Jmeno == g.Key.Kamera).ToList();
                int cid = g.First().D.ClassId;
                int snimku = ks.Sum(k => k.SnimkuSTridou.GetValueOrDefault(cid));
                int epiz = ks.Sum(k => k.Epizody.GetValueOrDefault(cid));
                var dist = g.Where(x => !double.IsNaN(x.Dist)).Select(x => x.Dist).ToList();
                int sH = g.Count(x => x.Zdroj == 'H'), sZ = g.Count(x => x.Zdroj == 'Z');
                Console.WriteLine(string.Format(Ci,
                    "  {0,-14} {1,-7} {2,5} {3,6} {4,4} {5,5:F2}  {6,5} {7,5} {8,5} {9,5}  {10,3:F0}/{11,-3:F0} {12,6:F0}     {13,6}      {14,4:F0} {15,4:F0} {16,4:F0}",
                    g.Key.Trida, g.Key.Kamera, g.Count(), snimku, epiz,
                    Median(g.Select(x => (double)x.D.Score).ToList()),
                    F(P(dist, 10)), F(P(dist, 50)), F(P(dist, 90)), F(dist.Count == 0 ? double.NaN : dist.Max()),
                    100.0 * sH / g.Count(), 100.0 * sZ / g.Count(),
                    Median(g.Select(x => (double)x.D.Height).ToList()),
                    F(Median(g.Where(x => !double.IsNaN(x.HorniHrana)).Select(x => x.HorniHrana).ToList())),
                    100.0 * g.Count(x => x.Nahore) / g.Count(), 100.0 * g.Count(x => x.Dole) / g.Count(),
                    100.0 * g.Count(x => x.Bok) / g.Count()));
            }

            // Cely vs. uriznuty nahore: od jake vzdalenosti je objekt v zaberu cely?
            Console.WriteLine();
            Console.WriteLine("  CELY vs. URIZNUTY NAHORE (vzdalenost [m]; 'nejblizsi cely' = nejmensi vzdalenost detekce, ktera nahore neni uriznuta)");
            foreach (var g in dety.GroupBy(x => (x.Trida, x.Kamera)).Where(g => g.Count() >= 3).OrderByDescending(g => g.Count()))
            {
                var cele = g.Where(x => !x.Nahore && !double.IsNaN(x.Dist)).Select(x => x.Dist).ToList();
                var uriz = g.Where(x => x.Nahore && !double.IsNaN(x.Dist)).Select(x => x.Dist).ToList();
                Console.WriteLine(string.Format(Ci,
                    "  {0,-14} {1,-7} cele n={2,4} p10 {3,5} p50 {4,5} nejblizsi {5,5}   uriznute n={6,4} p50 {7,5} p90 {8,5}",
                    g.Key.Trida, g.Key.Kamera, cele.Count, F(P(cele, 10)), F(P(cele, 50)),
                    F(cele.Count == 0 ? double.NaN : cele.Min()), uriz.Count, F(P(uriz, 50)), F(P(uriz, 90))));
            }

            // Hloubka vs. zem tam, kde jsou obe.
            var obe = dety.Where(x => !double.IsNaN(x.DHloubka) && !double.IsNaN(x.DZem)).ToList();
            if (obe.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine("  ZEM - HLOUBKA tam, kde jsou obe (jak verit Z za dosahem hloubky; kladne = Z vychazi dal) [m]");
                foreach (var g in obe.GroupBy(x => x.Kamera).OrderBy(g => g.Key))
                {
                    var r = g.Select(x => x.DZem - x.DHloubka).ToList();
                    var rel = g.Select(x => (x.DZem - x.DHloubka) / x.DHloubka * 100).ToList();
                    Console.WriteLine(string.Format(Ci,
                        "  {0,-8} n={1,5}  p10 {2,6:F2}  p50 {3,6:F2}  p90 {4,6:F2}   relativne p50 {5,5:F1} %  p90 |rel| {6,5:F1} %",
                        g.Key, r.Count, P(r, 10), P(r, 50), P(r, 90), P(rel, 50),
                        P(rel.Select(Math.Abs).ToList(), 90)));
                }
            }
        }

        private static void Radek(StreamWriter csv, Det x)
        {
            csv.WriteLine(string.Join(";",
                x.Zaznam, x.Kamera, x.T.ToString("F2", Ci), x.Trida, x.D.Score.ToString("F3", Ci),
                x.D.X1.ToString("F0", Ci), x.D.Y1.ToString("F0", Ci), x.D.X2.ToString("F0", Ci), x.D.Y2.ToString("F0", Ci),
                x.W, x.H, x.Nahore ? 1 : 0, x.Dole ? 1 : 0, x.Bok ? 1 : 0,
                C(x.DHloubka), x.BoduHloubky, C(x.DZem), C(x.Dist), x.Zdroj, C(x.HorniHrana)));
        }

        /// <summary>Obrazek snimku s obdelniky, tridou, skore a vzdalenosti - na kontrolu okem.</summary>
        private static void UlozPng(string adresar, string zaznam, string kamera, double t, Image<BGR32> img, List<Det> dety)
        {
            try
            {
                // Ctvrty bajt BGR32 je vypln (casto 0) a Skia ho pri kresleni bere jako alfu i u Opaque
                // obrazu - snimek by byl pruhledny (PNG vyslo cele bile). Kopie s alfou 255.
                var pixely = (byte[])img.Data.Clone();
                for (int i = 3; i < pixely.Length; i += 4) pixely[i] = 255;
                var info = new SKImageInfo(img.Width, img.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
                var handle = GCHandle.Alloc(pixely, GCHandleType.Pinned);
                SKImage obraz;
                try { obraz = SKImage.FromPixelCopy(info, handle.AddrOfPinnedObject(), info.RowBytes); }
                finally { handle.Free(); }
                using (obraz)
                using (var surface = SKSurface.Create(new SKImageInfo(img.Width, img.Height, SKColorType.Bgra8888, SKAlphaType.Premul)))
                using (var ramecek = new SKPaint { Style = SKPaintStyle.Stroke, StrokeWidth = 2, Color = SKColors.Yellow, IsAntialias = true })
                using (var pozadi = new SKPaint { Style = SKPaintStyle.Fill, Color = new SKColor(0, 0, 0, 170) })
                using (var text = new SKPaint { Color = SKColors.Yellow, IsAntialias = true })
                using (var font = new SKFont { Size = 13 })
                {
                    var c = surface.Canvas;
                    c.DrawImage(obraz, 0, 0);
                    foreach (var x in dety)
                    {
                        c.DrawRect(new SKRect(x.D.X1, x.D.Y1, x.D.X2, x.D.Y2), ramecek);
                        string popis = string.Format(Ci, "{0} {1:F2}{2}", x.Trida, x.D.Score,
                            double.IsNaN(x.Dist) ? "" : string.Format(Ci, " {0:F1} m {1}", x.Dist, x.Zdroj));
                        float sirka = font.MeasureText(popis);
                        float y = Math.Max(14f, x.D.Y1);
                        c.DrawRect(new SKRect(x.D.X1, y - 14, x.D.X1 + sirka + 4, y), pozadi);
                        c.DrawText(popis, x.D.X1 + 2, y - 3, SKTextAlign.Left, font, text);
                    }
                    using var snap = surface.Snapshot();
                    using var data = snap.Encode(SKEncodedImageFormat.Png, 100);
                    string tridy = string.Join("+", dety.Select(x => x.Trida.Replace(' ', '_')).Distinct());
                    string jmeno = string.Format(Ci, "{0}-{1}-t{2:00000.0}-{3}.png", zaznam, kamera, t, tridy);
                    jmeno = string.Join("_", jmeno.Split(Path.GetInvalidFileNameChars()));
                    File.WriteAllBytes(Path.Combine(adresar, jmeno), data.ToArray());
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"PNG se neulozilo: {ex.Message}");
            }
        }

        /// <summary>Prvni slovo jmena kamery (<c>Right 740112071021</c> -> <c>Right</c>), jako <c>QrScanner.CameraMatches</c>.</summary>
        private static string PrvniSlovo(string jmeno)
        {
            int i = jmeno.IndexOf(' ');
            return i > 0 ? jmeno.Substring(0, i) : jmeno;
        }

        private static ulong Otisk(byte[] data)
        {
            ulong h = 14695981039346656037UL;
            // Kazdy 7. bajt staci: hleda se shoda celeho obrazu, ne podobnost.
            for (int i = 0; i < data.Length; i += 7) { h ^= data[i]; h *= 1099511628211UL; }
            return h;
        }

        private static double Median(List<double> v) => P(v, 50);

        private static double P(List<double> v, double p)
        {
            if (v == null || v.Count == 0) return double.NaN;
            var s = v.OrderBy(x => x).ToList();
            double idx = p / 100.0 * (s.Count - 1);
            int lo = (int)Math.Floor(idx), hi = (int)Math.Ceiling(idx);
            return lo == hi ? s[lo] : s[lo] + (s[hi] - s[lo]) * (idx - lo);
        }

        private static string F(double v) => double.IsNaN(v) ? "-" : v.ToString("F1", Ci);

        private static string C(double v) => double.IsNaN(v) ? "" : v.ToString("F2", Ci);
    }
}
