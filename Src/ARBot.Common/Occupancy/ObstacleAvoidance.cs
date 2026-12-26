using System;
using System.Collections.Generic;

namespace ARBot.Common.Occupancy
{
    /// <summary>
    /// Prekazka, kterou ma plan objet na zvolene strane - vstup <see cref="LocalPathPlanner.Plan"/>.
    /// Vyrabi ji <see cref="ObstacleAvoidance"/>. Je to obdelnik v ramci NAJEZDU: podelna osa miri od
    /// robotu k cili, pricna je kladna VLEVO. Vse v metrech v soustave gridu.
    /// </summary>
    public sealed class AvoidanceTarget
    {
        /// <summary>Objezd vpravo (robot ma prekazku po leve ruce) - hodnota strany.</summary>
        public const int Right = -1;
        /// <summary>Objezd vlevo - hodnota strany.</summary>
        public const int Left = 1;

        /// <summary>Pocatek ramce najezdu = poloha robotu [m].</summary>
        public double OriginX, OriginY;
        /// <summary>Jednotkovy smer od robotu k cili.</summary>
        public double DirX, DirY;
        /// <summary>Podelny rozsah prekazky od robotu [m].</summary>
        public double AlongMin, AlongMax;
        /// <summary>Pricny rozsah prekazky [m], + = vlevo od spojnice robot-cil.</summary>
        public double LateralMin, LateralMax;
        /// <summary>O kolik se prekazka pro cenu odstupu protahuje smerem k robotu [m] - aby se robot
        /// presunul stranou vcas, ne az tesne pred ni.</summary>
        public double AheadM;
        /// <summary>Zadany odstup stredu robotu od prekazky [m] (mekky - cena, ne zakaz).</summary>
        public double PassDistM;
        /// <summary>Strana, ktera se ma zkusit prvni (<see cref="Right"/> / <see cref="Left"/>).</summary>
        public int PreferredSide = Right;
        /// <summary>O kolik smi byt zadana strana pomalejsi nez rychlejsi objezd [s].</summary>
        public double MaxExtraSeconds;
        /// <summary>Smi se druha strana uzavrit? False tesne u prekazky, kde uz by zakaz mohl zavrit robot.</summary>
        public bool HoldSide = true;

        /// <summary>Podelna souradnice bodu v ramci najezdu [m].</summary>
        public double Along(double x, double y) => (x - OriginX) * DirX + (y - OriginY) * DirY;
        /// <summary>Pricna souradnice bodu v ramci najezdu [m], + = vlevo.</summary>
        public double Lateral(double x, double y) => -(x - OriginX) * DirY + (y - OriginY) * DirX;

        /// <summary>Vzdalenost od prekazky protazene o <see cref="AheadM"/> k robotu [m]; uvnitr 0.</summary>
        public double Distance(double along, double lateral)
        {
            double a = Math.Max(0, Math.Max(AlongMin - AheadM - along, along - AlongMax));
            double l = Math.Max(0, Math.Max(LateralMin - lateral, lateral - LateralMax));
            return Math.Sqrt(a * a + l * l);
        }
    }

    /// <summary>
    /// Najde v gridu <b>samostatnou prekazku v primem smeru na cil</b> a drzi, na ktere strane se objizdi -
    /// zaklad vyhybani, kteremu lide rozumeji (<c>lp-vyhybani-citelne-pro-lidi</c>, rozhodnuti autora
    /// 26. 12. 2026: prednostne vpravo, vlevo jen kdyz vpravo neni misto; doc/decisions.md).
    ///
    /// <para><b>Prekazka</b> = souvisla skvrna kanalu HLOUBKY do <see cref="MaxObstacleM"/>; delsi (zed,
    /// plot, krovi) se nechava beznemu planovani a trava (semantika) se nepocita. Skvrny, mezi kterymi se
    /// neda projet (skupina lidi), se berou jako jedna.</para>
    ///
    /// <para><b>Drzeni strany:</b> prvni strana je vpravo, dal ta, kterou plan opravdu zvolil
    /// (<see cref="Commit"/>), a menit ji smi az vyrazne horsi prujezd (<see cref="HoldExtraSeconds"/>
    /// proti <see cref="PreferExtraSeconds"/>). Drzi se jen STRANA - draha se kazdy cyklus pocita cela
    /// znovu z aktualni mapy, takze se nejede proti dukazum.</para>
    ///
    /// <para><b>Vlakno:</b> stavova, jen vlakno <see cref="LocalNavigator"/>. Prahy nize jsou odhad,
    /// na zarizeni nemerene.</para>
    /// </summary>
    public sealed class ObstacleAvoidance
    {
        /// <summary>Nejvetsi rozmer samostatne prekazky [m].</summary>
        public const double MaxObstacleM = 1.5;
        /// <summary>Nejvetsi rozmer skupiny prekazek objizdene najednou [m].</summary>
        public const double MaxGroupM = 3.0;
        /// <summary>Nejmensi pocet bunek prekazky (mensi skvrna je spis sum).</summary>
        public const int MinCells = 8;
        /// <summary>Kolik planu po sobe musi prekazka v ceste byt, nez se podle ni zacne jednat.</summary>
        public const int ConfirmPlans = 3;
        /// <summary>O kolik smi byt preferovana strana pomalejsi pri PRVNI volbe [s]. Uz samotne otoceni
        /// na misto stoji 1-2 s; na Robotouru 2026 zmenil prah 2 / 5 / 10 s stranu jen u 3-5 prekazek ze
        /// 114 (26. 12. 2026, prehrani nad zaznamy), takze na presne hodnote nezalezi.</summary>
        public const double PreferExtraSeconds = 5.0;
        /// <summary>O kolik smi byt uz drzena strana pomalejsi, nez se od ni upusti [s].</summary>
        public const double HoldExtraSeconds = 10.0;
        /// <summary>Jak daleko pred prekazkou uz ma byt robot stranou [m].</summary>
        public const double MaxAheadM = 2.5;
        /// <summary>Jak dlouho se drzi prekazka, ktera v gridu zmizela [s] (vypadek snimku, slouceni skvrn).</summary>
        public const double LostSeconds = 0.5;

        // O kolik se smi prekazka mezi plany posunout, aby byla porad tataz [m].
        private const double TrackM = 0.7;
        // Pod timhle podelnym odstupem se druha strana uz nezavira [m].
        private const double HoldMinAheadM = 0.3;

        private readonly LocalPlannerConfig cfg;
        private readonly Queue<int> queue = new Queue<int>();
        private readonly List<int> cells = new List<int>();
        private readonly List<(double along, int idx)> hits = new List<(double, int)>();
        private byte[] mark = new byte[0];   // 0 = nevideno, 1 = v prave prohledavane skvrne, 2 = mala, 3 = velka

        private bool active;
        private int confirm;
        private int side;                    // 0 = plan stranu jeste nezvolil
        private double boxX0, boxX1, boxY0, boxY1;
        private DateTime lastSeen;

        /// <param name="config">Konfigurace planovace (odstupy).</param>
        public ObstacleAvoidance(LocalPlannerConfig config)
        {
            cfg = config ?? throw new ArgumentNullException(nameof(config));
        }

        /// <summary>Pulka sirky pruhu, ktery robot potrebuje na projeti plnou rychlosti [m].</summary>
        private double HalfLane => cfg.SafeDist + cfg.EdgeMarginM;

        /// <summary>Zapomene prekazku i stranu (smazani gridu, skok pozy).</summary>
        public void Reset()
        {
            active = false;
            confirm = 0;
            side = 0;
        }

        /// <summary>Strana, kterou plan opravdu jede (0 = nezvolil). Vola se po kazdem planu s prekazkou.</summary>
        public void Commit(int chosenSide)
        {
            if (active && chosenSide != 0) side = chosenSide;
        }

        /// <summary>Najde / dal sleduje prekazku v ceste; <c>null</c> = neni co objizdet.</summary>
        /// <param name="grid">Grid vycentrovany na robotu.</param>
        /// <param name="robotX">Poloha robotu v soustave gridu [m].</param>
        /// <param name="robotY">Poloha robotu v soustave gridu [m].</param>
        /// <param name="goalX">Cil v soustave gridu [m].</param>
        /// <param name="goalY">Cil v soustave gridu [m].</param>
        /// <param name="time">Cas snimku (TimeBase).</param>
        public AvoidanceTarget Update(OccupancyGrid grid, double robotX, double robotY,
                                      double goalX, double goalY, DateTime time)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            double dx = goalX - robotX, dy = goalY - robotY;
            double dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist < 1.0) { Reset(); return null; }
            var t = new AvoidanceTarget
            {
                OriginX = robotX, OriginY = robotY, DirX = dx / dist, DirY = dy / dist,
                PassDistM = Math.Max(cfg.AvoidPassDistM, HalfLane),
            };

            int n = grid.Size * grid.Size;
            if (mark.Length != n) mark = new byte[n]; else Array.Clear(mark, 0, n);

            // 1) Uz sledovana prekazka - nejblizsi mala skvrna u jejiho posledniho mista.
            bool seen = active && FindNearLast(grid);
            if (active && !seen && !((time - lastSeen).TotalSeconds <= LostSeconds)) Reset();

            // 2) Nova prekazka v primem smeru: kdyz se zadna nesleduje, nebo je znatelne bliz nez ona.
            double trackedAlong = double.PositiveInfinity;
            if (active) { SetBox(t); trackedAlong = t.AlongMin; }
            if (FindInLane(grid, t, dist, trackedAlong - 0.5))
            {
                if (active) Reset();
                active = true;
                seen = true;
            }
            if (!active) return null;
            if (seen)
            {
                lastSeen = time;
                confirm++;
            }

            SetBox(t);
            // Projeta, nebo uz daleko stranou -> konec objizdeni.
            if (t.AlongMax < -0.3 || t.AlongMin > dist
                || t.LateralMin > t.PassDistM + HalfLane || t.LateralMax < -t.PassDistM - HalfLane)
            {
                Reset();
                return null;
            }
            if (confirm < ConfirmPlans) return null;

            t.AheadM = Math.Max(0, Math.Min(MaxAheadM, t.AlongMin - 1.5));
            t.PreferredSide = side != 0 ? side : AvoidanceTarget.Right;
            t.MaxExtraSeconds = side != 0 ? HoldExtraSeconds : PreferExtraSeconds;
            t.HoldSide = t.AlongMin > HoldMinAheadM;
            return t;
        }

        /// <summary>Prepocte obdelnik prekazky (osy gridu) do ramce najezdu.</summary>
        private void SetBox(AvoidanceTarget t)
        {
            // Stred a polomery v osach gridu -> obalka v natocenem ramci. U sikmeho najezdu je o malo
            // vetsi nez prekazka; tvrdy odstup se stejne bere z pole odstupu, ne odsud.
            double cx = (boxX0 + boxX1) / 2, cy = (boxY0 + boxY1) / 2;
            double hx = (boxX1 - boxX0) / 2, hy = (boxY1 - boxY0) / 2;
            double a = t.Along(cx, cy), l = t.Lateral(cx, cy);
            double ha = Math.Abs(t.DirX) * hx + Math.Abs(t.DirY) * hy;
            double hl = Math.Abs(t.DirY) * hx + Math.Abs(t.DirX) * hy;
            t.AlongMin = a - ha; t.AlongMax = a + ha;
            t.LateralMin = l - hl; t.LateralMax = l + hl;
        }

        private static bool Geometry(OccupancyGrid g, int i, int j)
            => (g.BlockReasonAt(g.LocalIndex(i, j)) & CellBlockReason.Geometry) != 0;

        private bool FindNearLast(OccupancyGrid g)
        {
            double cx = (boxX0 + boxX1) / 2, cy = (boxY0 + boxY1) / 2, best = double.MaxValue;
            double nx0 = 0, nx1 = 0, ny0 = 0, ny1 = 0;
            Range(g, boxX0 - TrackM, boxX1 + TrackM, boxY0 - TrackM, boxY1 + TrackM,
                  out int i0, out int i1, out int j0, out int j1);
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    if (mark[i + j * g.Size] != 0 || !Geometry(g, i, j)) continue;
                    if (!Flood(g, i, j, out double x0, out double x1, out double y0, out double y1)) continue;
                    double ex = (x0 + x1) / 2 - cx, ey = (y0 + y1) / 2 - cy, d = ex * ex + ey * ey;
                    if (d < best) { best = d; nx0 = x0; nx1 = x1; ny0 = y0; ny1 = y1; }
                }
            if (best == double.MaxValue) return false;
            Merge(g, nx0, nx1, ny0, ny1);
            return true;
        }

        private bool FindInLane(OccupancyGrid g, AvoidanceTarget t, double goalDist, double nearerThan)
        {
            hits.Clear();
            for (int j = 0; j < g.Size; j++)
                for (int i = 0; i < g.Size; i++)
                {
                    double x = g.CenterX(g.OriginX + i), y = g.CenterY(g.OriginY + j);
                    if (Math.Abs(t.Lateral(x, y)) >= HalfLane) continue;
                    double a = t.Along(x, y);
                    if (a <= HoldMinAheadM || a >= goalDist || a >= nearerThan || !Geometry(g, i, j)) continue;
                    hits.Add((a, i + j * g.Size));
                }
            hits.Sort();
            foreach (var (_, idx) in hits)
            {
                if (mark[idx] != 0) continue;
                if (!Flood(g, idx % g.Size, idx / g.Size, out double x0, out double x1, out double y0, out double y1))
                    continue;
                Merge(g, x0, x1, y0, y1);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Prida k prekazce male skvrny, mezi nimiz a prekazkou robot neprojede (skupina lidi), a vysledek
        /// ulozi jako sledovany obdelnik. Skupina delsi nez <see cref="MaxGroupM"/> se uz nerozsiruje.
        /// </summary>
        private void Merge(OccupancyGrid g, double x0, double x1, double y0, double y1)
        {
            double gap = 2 * HalfLane;
            for (bool grown = true; grown;)
            {
                grown = false;
                Range(g, x0 - gap, x1 + gap, y0 - gap, y1 + gap, out int i0, out int i1, out int j0, out int j1);
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        if (mark[i + j * g.Size] != 0 || !Geometry(g, i, j)) continue;
                        if (!Flood(g, i, j, out double a0, out double a1, out double b0, out double b1)) continue;
                        double nx0 = Math.Min(x0, a0), nx1 = Math.Max(x1, a1);
                        double ny0 = Math.Min(y0, b0), ny1 = Math.Max(y1, b1);
                        if (Math.Max(nx1 - nx0, ny1 - ny0) > MaxGroupM) continue;
                        x0 = nx0; x1 = nx1; y0 = ny0; y1 = ny1;
                        grown = true;
                    }
            }
            boxX0 = x0; boxX1 = x1; boxY0 = y0; boxY1 = y1;
        }

        private static void Range(OccupancyGrid g, double x0, double x1, double y0, double y1,
                                  out int i0, out int i1, out int j0, out int j1)
        {
            i0 = Math.Max(0, g.CellX(x0) - g.OriginX);
            i1 = Math.Min(g.Size - 1, g.CellX(x1) - g.OriginX);
            j0 = Math.Max(0, g.CellY(y0) - g.OriginY);
            j1 = Math.Min(g.Size - 1, g.CellY(y1) - g.OriginY);
        }

        /// <summary>
        /// Obejde skvrnu od bunky (mezera do 1 bunky se preskoci). <c>false</c> = moc velka nebo moc mala.
        /// Prohledavani se u velke skvrny utne; kdyz se k jejimu zbytku dojde odjinud, narazi na jeji
        /// znacku a zbytek je taky velky - zed se tak nerozpadne na „male prekazky".
        /// </summary>
        private bool Flood(OccupancyGrid g, int si, int sj,
                           out double x0, out double x1, out double y0, out double y1)
        {
            int size = g.Size;
            int maxCells = (int)Math.Ceiling(MaxObstacleM / g.Resolution);
            int i0 = si, i1 = si, j0 = sj, j1 = sj;
            bool big = false;
            queue.Clear();
            cells.Clear();
            queue.Enqueue(si + sj * size);
            mark[si + sj * size] = 1;
            while (queue.Count > 0 && !big)
            {
                int c = queue.Dequeue();
                cells.Add(c);
                int ci = c % size, cj = c / size;
                if (ci < i0) i0 = ci; if (ci > i1) i1 = ci;
                if (cj < j0) j0 = cj; if (cj > j1) j1 = cj;
                if (i1 - i0 + 1 > maxCells || j1 - j0 + 1 > maxCells) { big = true; break; }
                for (int dj = -2; dj <= 2 && !big; dj++)
                    for (int di = -2; di <= 2; di++)
                    {
                        int i = ci + di, j = cj + dj;
                        if ((uint)i >= (uint)size || (uint)j >= (uint)size) continue;
                        int k = i + j * size;
                        if (mark[k] == 3) { big = true; break; }
                        if (mark[k] != 0 || !Geometry(g, i, j)) continue;
                        mark[k] = 1;
                        queue.Enqueue(k);
                    }
            }
            byte m = big ? (byte)3 : (byte)2;
            foreach (int c in cells) mark[c] = m;
            foreach (int c in queue) mark[c] = m;
            double h = g.Resolution / 2;
            x0 = g.CenterX(g.OriginX + i0) - h; x1 = g.CenterX(g.OriginX + i1) + h;
            y0 = g.CenterY(g.OriginY + j0) - h; y1 = g.CenterY(g.OriginY + j1) + h;
            return !big && cells.Count >= MinCells;
        }
    }
}
