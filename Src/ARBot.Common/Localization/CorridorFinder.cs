using System;
using System.Collections.Generic;
using System.Linq;
using ARBot.Common.Algorithms.ML;
using ARBot.Common.Common;

namespace ARBot.Common.Localization
{
    /// <summary>
    /// Najde <see cref="RoadCorridor"/> z hranicnich bodu cesty: RANSAC prolozi levou a pravou
    /// hranici primkou, v miste robotu se spocita <b>kolmice na cestu</b> a z pruseciku vyjde
    /// sirka cesty, pricna poloha robotu a odchylka osy.
    ///
    /// <para><b>Proc prave takhle.</b> Je to varianta, ktera se na predchozim robotu osvedcila
    /// (podnet autora) — na rozdil od <c>PathMapCorelator</c>, ktery se odladit nepodarilo, a na
    /// rozdil od plosne korelace, ktera plati za informaci, kterou vnitrek cesty nenese. Merene
    /// nad zaznamem 21. 8. 2026: pricna poloha sd 3 cm, smer sd 0,77°, sirka 2,01 m proti 2,00 m
    /// v mape, cena ~0,1 ms na snimek. Viz doc/map-correlation-localization.md.</para>
    ///
    /// <para><b>Bez stavu.</b> Trida nic nepamatuje: dostane dve sady bodu (typicky levou hranici
    /// z jedne kamery a pravou z druhe, parovane casem) a vrati jeden koridor. Parovani kamer
    /// i navazani na mapu patri do volajiciho stupne — diky tomu jde tohle testovat bez HW.</para>
    ///
    /// <para><b>Vstup je v ramci robotu</b> (X vpred, Y vlevo) — hranicni body uz metricke nese
    /// <c>PathEdge.LeftPoint</c>/<c>RightPoint</c>, dopoctene na vlakne kamery.</para>
    /// </summary>
    public sealed class CorridorFinder
    {
        private readonly CorridorConfig cfg;

        public CorridorFinder(CorridorConfig config = null)
        {
            cfg = config ?? new CorridorConfig();
        }

        /// <summary>Nastaveni, se kterym se hleda.</summary>
        public CorridorConfig Config => cfg;

        /// <summary>
        /// Koridor z hranicnich bodu v ramci robotu. Vzdy vraci vysledek - kdyz koridor nevznikl,
        /// je duvod v <see cref="RoadCorridor.Reason"/>.
        /// </summary>
        /// <param name="leftPoints">Body leve hranice cesty v ramci robotu [m]; null nebo malo bodu
        /// = leva strana chybi.</param>
        /// <param name="rightPoints">Body prave hranice cesty v ramci robotu [m]; null nebo malo bodu
        /// = prava strana chybi.</param>
        /// <param name="probRows">Vyska pravdepodobnostniho obrazu, ze ktereho hranice vzesly
        /// (jedna dvojice hran na radek). Brany v poctu inlieru se podle ni preskaluji
        /// (<see cref="CorridorConfig.MinInliersPercent"/>); 0 = neznama, plati absolutni
        /// <see cref="CorridorConfig.MinInliers"/> / <see cref="CorridorConfig.SingleEdgeMinInliers"/>.</param>
        public RoadCorridor Find(IReadOnlyList<Point2D> leftPoints, IReadOnlyList<Point2D> rightPoints,
                                 int probRows = 0)
        {
            int minInliers = cfg.EffectiveMinInliers(probRows);
            int singleMinInliers = cfg.EffectiveSingleEdgeMinInliers(probRows);

            var r = new RoadCorridor
            {
                PointsLeft = leftPoints?.Count ?? 0,
                PointsRight = rightPoints?.Count ?? 0,
            };

            if (r.PointsLeft < cfg.MinPoints && r.PointsRight < cfg.MinPoints)
            {
                r.Reason = CorridorReason.TooFewPoints;
                return r;
            }
            bool oneSide = r.PointsLeft < cfg.MinPoints || r.PointsRight < cfg.MinPoints;
            if (oneSide && !cfg.SingleEdge)
            {
                r.Reason = CorridorReason.OneSideOnly;
                return r;
            }

            // Pri jedne strane se prokládá jen ta, ktera ma body (Fit na malo bodech vrati null).
            var left = Fit(leftPoints);
            var right = Fit(rightPoints);
            r.InliersLeft = left.inliers; r.InliersRight = right.inliers;
            r.ResidualLeft = left.rms; r.ResidualRight = right.rms;

            // Usecky se ukladaji HNED - at je videt i to, co se za chvili zamitne.
            if (left.line != null)
            {
                r.HasLeftLine = true; r.LeftFrom = left.from; r.LeftTo = left.to;
                r.DirectionLeftRad = Normalize(left.line.Angle);
            }
            if (right.line != null)
            {
                r.HasRightLine = true; r.RightFrom = right.from; r.RightTo = right.to;
                r.DirectionRightRad = Normalize(right.line.Angle);
            }

            if (oneSide)
            {
                r.Reason = CorridorReason.OneSideOnly;
                TrySingleEdge(r, left, right, leftPoints, rightPoints, minInliers, singleMinInliers);
                return r;
            }
            if (left.line == null || right.line == null)
            {
                r.Reason = CorridorReason.TooFewPoints;
                TrySingleEdge(r, left, right, leftPoints, rightPoints, minInliers, singleMinInliers);
                return r;
            }
            if (left.inliers < minInliers || right.inliers < minInliers)
            {
                r.Reason = CorridorReason.TooFewInliers;
                TrySingleEdge(r, left, right, leftPoints, rightPoints, minInliers, singleMinInliers);
                return r;
            }

            // Smer koridoru: prumer smeru obou hranic (primka nema orientaci, proto se normalizuje
            // na +-90°). Odchylka obou smeru je zaroven kontrola, ze jde o koridor.
            double aL = Normalize(left.line.Angle), aR = Normalize(right.line.Angle);
            double parallelError = Normalize(aL - aR);
            r.ParallelErrorRad = Math.Abs(parallelError);
            if (r.ParallelErrorRad > cfg.MaxParallelErrorRad)
            {
                r.Reason = CorridorReason.NotParallel;
                return r;
            }
            double dir = Normalize(aL - parallelError / 2);
            r.DirectionRad = dir;

            // Kolmice na cestu v miste robotu: leva normala smeru. Offset primky podel te normaly
            // je znamenkova vzdalenost hranice od robotu (robot je v pocatku).
            double nx = -Math.Sin(dir), ny = Math.Cos(dir);
            double cL = Offset(left.line, nx, ny);
            double cR = Offset(right.line, nx, ny);
            if (cL < cR) { var t = cL; cL = cR; cR = t; }     // vyssi offset je leva hranice

            r.Width = cL - cR;
            r.Lateral = -(cL + cR) / 2;                        // + = robot vlevo od osy
            if (r.Width < cfg.MinWidthM || r.Width > cfg.MaxWidthM)
            {
                r.Reason = CorridorReason.WidthOutOfRange;
                return r;
            }

            // Honestni sigma z rozptylu reziduí.
            //
            // POZOR, zamerne se NEDELI sqrt(n): sousedni hranicni body pochazi ze sousednich radku
            // tehoz obrazu, takze si chybu detekce SDILEJI (stin, rozmazana hranice, tráva
            // prerustajici asfalt posunou celou hranici, ne jeden bod). Delenim sqrt(n) by vysla
            // milimetrova jistota z dat, ktera ji nemaji - presne ta vada, kterou ma tenhle
            // estimator na plosne korelaci nahradit. Podlaha sigma odpovida NAMERENE
            // opakovatelnosti (3 cm nad zaznamem 21. 8. 2026), tedy systematice, kterou rezidua
            // nevidi vubec.
            r.SigmaLateral = Math.Max(cfg.SigmaFloorM, (left.rms + right.rms) / 2);

            // Sigma smeru: rezidua na delce useku, ktery hranice pokryva (delsi usek = presnejsi smer).
            double spanL = Span(leftPoints), spanR = Span(rightPoints);
            double span = Math.Max(0.5, (spanL + spanR) / 2);
            r.SigmaDirectionRad = Math.Max(cfg.SigmaFloorRad,
                                           Math.Atan2((left.rms + right.rms) / 2, span));

            r.Reason = CorridorReason.Ok;
            return r;
        }

        /// <summary>
        /// Oboustranny koridor nevznikl — zkusi se <b>merenie z jedne hrany</b>. Vznikne jen tehdy,
        /// kdyz spolehlive (<see cref="CorridorConfig.SingleEdgeMinInliers"/>) projde PRAVE JEDNA
        /// strana a druha je slaba (pod <see cref="CorridorConfig.MinInliers"/>) nebo chybi.
        /// Dve silne strany, ktere na sebe nesedi, sem nechodi vubec (volajici to nevola).
        ///
        /// <para><see cref="RoadCorridor.Reason"/> se NEMENI — dal rika, proc oboustranny koridor
        /// nevznikl; jedna hrana je vedlejsi vysledek v <see cref="RoadCorridor.SingleSide"/>. Diky
        /// tomu FreeRun (sirka, pricna poloha) ani statistiky oboustranneho koridoru nic nevidi.</para>
        /// </summary>
        private void TrySingleEdge(RoadCorridor r,
                                   (Line2D line, int inliers, double rms, Point2D from, Point2D to) left,
                                   (Line2D line, int inliers, double rms, Point2D from, Point2D to) right,
                                   IReadOnlyList<Point2D> leftPoints, IReadOnlyList<Point2D> rightPoints,
                                   int minInliers, int singleMinInliers)
        {
            if (!cfg.SingleEdge) return;

            bool leftGood = left.line != null && left.inliers >= singleMinInliers;
            bool rightGood = right.line != null && right.inliers >= singleMinInliers;
            bool leftWeak = left.line == null || left.inliers < minInliers;
            bool rightWeak = right.line == null || right.inliers < minInliers;

            // Obe dobre (jde jen pri SingleEdgeMinInliers < MinInliers): neni jak rozhodnout,
            // ktera plati.
            if (leftGood && rightGood) return;

            CorridorSide side;
            if (leftGood && rightWeak) side = CorridorSide.Left;
            else if (rightGood && leftWeak) side = CorridorSide.Right;
            else return;

            var fit = side == CorridorSide.Left ? left : right;
            var pts = side == CorridorSide.Left ? leftPoints : rightPoints;

            double dir = Normalize(fit.line.Angle);
            double nx = -Math.Sin(dir), ny = Math.Cos(dir);

            r.SingleSide = side;
            r.DirectionRad = dir;
            r.EdgeOffset = Offset(fit.line, nx, ny);
            // Stejna sigma jako u oboustranneho koridoru, jen z jedne strany (viz Find:
            // zamerne bez deleni sqrt(n)).
            r.EdgeSigma = Math.Max(cfg.SigmaFloorM, fit.rms);
            r.SigmaDirectionRad = Math.Max(cfg.SigmaFloorRad,
                                           Math.Atan2(fit.rms, Math.Max(0.5, Span(pts))));
        }

        private sealed class Holder { public Point2D P; public bool Inlier; }

        /// <summary>RANSAC prolozeni primkou + rezidua a pocet inlieru.</summary>
        private (Line2D line, int inliers, double rms, Point2D from, Point2D to) Fit(IReadOnlyList<Point2D> pts)
        {
            if (pts == null || pts.Count < cfg.MinPoints) return (null, 0, 0, default, default);

            var holders = new List<Holder>(pts.Count);
            for (int i = 0; i < pts.Count; i++) holders.Add(new Holder { P = pts[i] });

            // Prah inlieru roste se vzdalenosti bodu - blizka hranice je presna na centimetry,
            // vzdalena na decimetry az pul metru. Viz CorridorConfig.InlierThresholdPerMeter.
            // Velikost vzorku pro jednu hypotezu - viz CorridorConfig.ModelSamplePoints. Nesmi
            // presahnout pocet bodu, jinak RANSAC nema z ceho losovat.
            int sample = Math.Max(2, Math.Min(cfg.ModelSamplePoints, holders.Count));

            var line = cfg.InlierThresholdPerMeter > 0
                ? RANSAC.LinearRegresion(holders, sample, ThresholdAt, 0.99, h => h.P, h => h.Inlier = true, cfg.RansacSeed)
                : RANSAC.LinearRegresion(holders, sample, cfg.InlierThresholdM, 0.99, h => h.P, h => h.Inlier = true, cfg.RansacSeed);
            if (line == null) return (null, 0, 0, default, default);

            // RANSAC hleda KONSENZUS - vrati model z minimalniho vzorku, ktery ma nejvic inlieru.
            // To je jeho uloha, ne vada; prolozeni pres nalezenou konsenzualni sadu je prace
            // volajiciho. Bez nej nese primka sum tech tri bodu (nad syntetickym sumem 5 cm to
            // delalo 5 cm chybu pricne polohy), a rezidua by se meřila proti spatne primce.
            var inliers = holders.Where(h => h.Inlier).Select(h => h.P).ToList();
            if (inliers.Count >= 2)
            {
                // POZOR, vazeni 1/sigma^2 PODLE VZDALENOSTI bodu tu zamerne neni: bylo zmereno
                // (23. 8. 2026) a vysledek ZHORSILO. Vzdalene body jsou sice nejistejsi, ale
                // zaroven jsou to jedine, co urcuje SMER primky - jejich potlacenim se zkrati
                // efektivni zakladna a smer zesumi vic, nez kolik se ziska. Huberova vaha
                // (FitMode = OrthogonalHuber) je jina vec - potlaci bod, ktery NESOUHLASI, ne bod,
                // ktery je daleko. Viz LineFit a doc/map-correlation-localization.md.
                var refined = LineFit.Fit(inliers, cfg.FitMode, HuberScale, cfg.HuberK);
                if (refined != null) line = refined;

                // PREHRADLOVANI: sada vznikla proti hypoteze ze ModelSamplePoints bodu, tedy proti
                // primce se sumem. Prolozena primka je lepsi, takze se s ni vyplati sadu vybrat
                // znovu - pribere body, ktere hruba hypoteza minula, a tim prodlouzi zakladnu.
                // Prah sadu shora omezuje, takze to konverguje; zastavi se i pri zadne zmene.
                //
                // Nova sada se nejdriv jen spocita a teprve pak potvrdi - kdyz vyjde degenerovana
                // (prolozeni uteklo), zustane platny predchozi stav, ne trosky posledniho pokusu.
                for (int pass = 0; pass < cfg.RegatePasses; pass++)
                {
                    var again = new List<Point2D>(holders.Count);
                    foreach (var h in holders)
                        if (line.Distance(h.P) < ThresholdAt(h.P)) again.Add(h.P);

                    if (again.Count < 2) break;
                    bool changed = again.Count != inliers.Count;

                    var next = LineFit.Fit(again, cfg.FitMode, HuberScale, cfg.HuberK);
                    if (next == null) break;

                    inliers = again;
                    line = next;
                    if (!changed) break;                   // sada se prestala menit
                }

                // Hlasena sada musi odpovidat POSLEDNI primce, ne te z RANSACu - z ni se pocitaji
                // rezidua, dosah usecky a hlavne pocet inlieru, na kterem stoji gate MinInliers.
                if (cfg.RegatePasses > 0)
                {
                    var last = new List<Point2D>(holders.Count);
                    foreach (var h in holders)
                        if (line.Distance(h.P) < ThresholdAt(h.P)) last.Add(h.P);
                    if (last.Count >= 2) inliers = last;
                }
            }

            double sum = 0;
            int n = 0;
            foreach (var p in inliers)
            {
                double d = line.Distance(p);
                sum += d * d;
                n++;
            }

            // Koncove body usecky: krajni inliery promitnute NA primku. Kreslit nekonecnou primku
            // by v mape nic nereklo - podstatne je, ktery usek hranice vlastne videla.
            var (from, to) = Extent(line, inliers);

            return (line, n, n == 0 ? 0 : Math.Sqrt(sum / n), from, to);
        }

        /// <summary>Krajni body sady promitnute na primku (podle polohy podel jejiho smeru).</summary>
        private static (Point2D from, Point2D to) Extent(Line2D line, IReadOnlyList<Point2D> pts)
        {
            if (pts == null || pts.Count == 0) return (default, default);

            var dir = line.Angle;
            double ux = Math.Cos(dir), uy = Math.Sin(dir);

            double min = double.MaxValue, max = double.MinValue;
            Point2D a = default, b = default;
            foreach (var p in pts)
            {
                var q = line.ProjectOntoLine(p);
                double t = q.X * ux + q.Y * uy;
                if (t < min) { min = t; a = q; }
                if (t > max) { max = t; b = q; }
            }
            return (a, b);
        }

        /// <summary>
        /// Meritko rezidui pro Huberovu vahu: <see cref="ThresholdAt"/> (tolerance bodu), nebo
        /// <c>null</c> = meritko si vezme <see cref="LineFit"/> z MAD rezidui.
        ///
        /// <para>Prah je zamerne velmi volny (na 5 m 0,85 m), takze v jeho jednotkach jsou rezidua
        /// radove 0,05 a Huber pri zadnem rozumnem <c>k</c> nezabere. Viz
        /// <see cref="CorridorConfig.HuberUsesTolerance"/>.</para>
        /// </summary>
        private Func<Point2D, double> HuberScale
            => cfg.HuberUsesTolerance ? ThresholdAt : (Func<Point2D, double>)null;

        /// <summary>
        /// Prah inlieru pro dany bod: konstanta z blizkeho pole plus prirustek na metr vzdalenosti
        /// od robotu. Bod je v ramci robotu, takze vzdalenost je proste jeho norma.
        /// </summary>
        private double ThresholdAt(Point2D p)
            => cfg.InlierThresholdM
               + cfg.InlierThresholdPerMeter * Math.Sqrt(p.X * p.X + p.Y * p.Y);

        /// <summary>Offset primky podel normaly (n · p pro libovolny bod p na primce).</summary>
        private static double Offset(Line2D line, double nx, double ny)
        {
            var p = line.ProjectOntoLine(new Point2D(0, 0));
            return nx * p.X + ny * p.Y;
        }

        /// <summary>Delka useku, ktery body pokryvaji (nejvzdalenejsi dvojice v ose X i Y).</summary>
        private static double Span(IReadOnlyList<Point2D> pts)
        {
            if (pts == null || pts.Count < 2) return 0;
            double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
            foreach (var p in pts)
            {
                if (p.X < minX) minX = p.X;
                if (p.X > maxX) maxX = p.X;
                if (p.Y < minY) minY = p.Y;
                if (p.Y > maxY) maxY = p.Y;
            }
            double dx = maxX - minX, dy = maxY - minY;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>Normalizace uhlu primky na (−90°, 90°] — primka nema orientaci.</summary>
        private static double Normalize(double a)
        {
            while (a > Math.PI / 2) a -= Math.PI;
            while (a <= -Math.PI / 2) a += Math.PI;
            return a;
        }
    }
}
