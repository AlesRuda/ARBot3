using System;
using System.Collections.Generic;
using ARBot.Common.Logs;
using ARBot.Common.Regulators;

namespace ARBot.Robot
{
    /// <summary>Proc blinkr sviti (<see cref="TurnSignal.Reason"/>).</summary>
    public enum TurnSignalReason
    {
        /// <summary>Nesviti.</summary>
        None,
        /// <summary>Objizdeni prekazky na zvolene strane (<see cref="LocalPlanMsg.AvoidSide"/>).</summary>
        Obstacle,
        /// <summary>Odboceni na trase po mape (<see cref="GraphNavigationMsg"/>).</summary>
        Route,
        /// <summary>Naplanovana draha uhyba stranou (pojistka tam, kde trasa ani prekazka nic nerikaji).</summary>
        Path,
    }

    /// <summary>
    /// Rozhodne, na kterou stranu ma robot blikat, a to <b>dopredu</b> - podle toho, co chce udelat, ne podle
    /// prave prikazane rotace (<c>lp-vyhybani-citelne-pro-lidi</c>, zadani autora 26. 12. 2026). Strana:
    /// +1 vlevo, -1 vpravo, 0 nic.
    ///
    /// <para><b>Poradi duvodu:</b></para>
    /// <list type="number">
    /// <item><b>prekazka</b>: strana, kterou zvolil lokalni planovac; sviti, dokud robot neni vedle
    /// prekazky. Navrat za ni se neblika - je to jen dorovnani do puvodniho smeru,</item>
    /// <item><b>trasa</b>: nejblizsi zlom trasy po mape do <see cref="LeadSeconds"/> jizdy; sviti, dokud
    /// se robot nesrovna do smeru za zlomem,</item>
    /// <item><b>draha</b>: naplanovana lokalni draha miri stranou (FreeRun trasu nema). Prahy z mereni nad
    /// 4 jizdami 26. 12. 2026.</item>
    /// </list>
    ///
    /// <para><b>Stojici robot:</b> pri nouzovem a drzenem zastaveni neblika.</para>
    ///
    /// <para><b>Vlakna:</b> zpravy chodi z ruznych vlaken (navigace, ridici smycka), proto je vse pod
    /// vlastnim zamkem; nic ciziho se pod nim nevola. Cas je z razitek zprav, takze jde prehrat nad
    /// zaznamem.</para>
    /// </summary>
    public sealed class TurnSignal
    {
        /// <summary>Kolik sekund jizdy pred ZACATKEM odboceni se zacne blikat.</summary>
        public const double LeadSeconds = 4.0;
        /// <summary>O kolik drive nez ve zlomu trasy robot odbocovat zacina [m]: miri na mrkev pred sebou,
        /// takze roh reze (Robotour 2026, Kolo 4 - bez teto rezervy odboceni zacalo driv nez blikani).</summary>
        public const double CutCornerM = 3.0;
        /// <summary>Nejvetsi vzdalenost pred zlomem trasy, kde se zacne blikat [m].</summary>
        public const double LeadMaxM = 12.0;
        /// <summary>Nejmensi zmena smeru trasy, ktera je odboceni [rad] (merena pres <see cref="RouteChordM"/>
        /// pred zlomem a za nim).</summary>
        public const double RouteTurnRad = 35 * Math.PI / 180;
        /// <summary>Delka tetivy pro smer trasy [m] - oblouk z kratkych useku se bere jako jeden zlom.</summary>
        public const double RouteChordM = 3.0;
        /// <summary>Jak daleko za zlomem musi novy smer trasy jeste platit [m].</summary>
        public const double RouteNetM = 10.0;
        /// <summary>Jak daleko smi byt robot od trasy, aby se podle ni blikalo [m].</summary>
        public const double RouteMaxOffM = 10.0;
        /// <summary>Odchylka smeru drahy od smeru robotu, od ktere se blika [rad].</summary>
        public const double PathTurnRad = 20 * Math.PI / 180;
        /// <summary>Jak dlouho musi odchylka drahy trvat, nez se rozsviti [s].</summary>
        public const double PathConfirmSeconds = 0.5;
        /// <summary>Jak dlouho musi trvat zvolena strana objizdeni, nez se rozsviti [s].</summary>
        public const double ObstacleConfirmSeconds = 0.2;
        /// <summary>Jak dlouho musi trvat zadost o OPACNOU stranu, nez se blinkr prehodi [s].</summary>
        public const double SwitchSeconds = 0.5;
        /// <summary>O kolik musi draha uhnout na stranu objizdeni, aby se rozsvitilo [m]. Kdyz uz robot miri
        /// vedle prekazky, zadny manevr nechysta.</summary>
        public const double ObstacleShiftM = 0.3;
        /// <summary>Nejkratsi rozsviceni [s] = jeden cely prubeh animace (10 fazi po 3 x 50 ms).</summary>
        public const double MinOnSeconds = 1.5;
        /// <summary>Jak dlouho blinkr dosvecuje po zaniku duvodu [s] - preklene vypadek jednoho planu.</summary>
        public const double OffDelaySeconds = 0.5;
        /// <summary>Jak dlouho po prekazce se nebere draha (navrat do puvodniho smeru) [s].</summary>
        public const double AfterObstacleSeconds = 3.0;
        /// <summary>Starsi plan se nepouzije [s].</summary>
        public const double PlanMaxAgeSeconds = 1.0;

        // Odboceni je hotove: srovnano do noveho smeru, nebo uz daleko za zlomem.
        private const double AlignedRad = 15 * Math.PI / 180;
        private const double DoneM = 6.0;
        private const double TurnBackRad = 150 * Math.PI / 180;

        private readonly object gate = new object();
        private RobotStateMsg state;
        private LocalPlanMsg plan;
        private double[] rx = Array.Empty<double>(), ry = Array.Empty<double>(), rs = Array.Empty<double>();

        // Rozdelane odboceni (zlom trasy); side 0 = zadne.
        private int turnSide;
        private double turnX, turnY, turnDir;

        private int wanted;
        private DateTime wantedSince, obstacleUntil = DateTime.MinValue;

        private int side;
        private TurnSignalReason reason;
        private DateTime onSince, lastWanted;

        /// <summary>Proc blinkr sviti po poslednim <see cref="Update"/>.</summary>
        public TurnSignalReason Reason { get { lock (gate) return reason; } }

        /// <summary>Stav fuze (poza, rychlost).</summary>
        public void Post(RobotStateMsg msg) { lock (gate) state = msg; }

        /// <summary>Lokalni plan (draha a objizdena prekazka).</summary>
        public void Post(LocalPlanMsg msg) { lock (gate) plan = msg; }

        /// <summary>Trasa po mape; prazdna = zadna trasa.</summary>
        public void Post(GraphNavigationMsg msg)
        {
            var x = new List<double>();
            var y = new List<double>();
            if (msg?.Edges != null && msg.Vertexes != null)
            {
                int last = -1;
                foreach (var e in msg.Edges)
                {
                    // Uzavrene hrany (Collision) jsou v teze zprave, ale na trase nejsou.
                    if (!e.Path || e.Collision) continue;
                    if (e.From < 0 || e.To < 0 || e.From >= msg.Vertexes.Count || e.To >= msg.Vertexes.Count) break;
                    if (last >= 0 && e.From != last) break;
                    if (last < 0) { x.Add(msg.Vertexes[e.From].X); y.Add(msg.Vertexes[e.From].Y); }
                    x.Add(msg.Vertexes[e.To].X);
                    y.Add(msg.Vertexes[e.To].Y);
                    last = e.To;
                }
            }
            var s = new double[x.Count];
            for (int i = 1; i < s.Length; i++) s[i] = s[i - 1] + Math.Sqrt(Sq(x[i] - x[i - 1]) + Sq(y[i] - y[i - 1]));
            lock (gate) { rx = x.ToArray(); ry = y.ToArray(); rs = s; }
        }

        /// <summary>Rozhodne stranu pro tento takt (vola se s kazdym prikazem jizdy).</summary>
        /// <param name="now">Cas prikazu (TimeBase).</param>
        /// <param name="stopped">Robot je nouzove nebo drzene zastaveny.</param>
        /// <returns>+1 vlevo, -1 vpravo, 0 nic.</returns>
        public int Update(DateTime now, bool stopped)
        {
            lock (gate)
            {
                if (stopped || state == null)
                {
                    turnSide = wanted = side = 0;
                    reason = TurnSignalReason.None;
                    return 0;
                }

                int want = Wanted(now, out var why);
                if (want != wanted) { wanted = want; wantedSince = now; }
                bool minOn = (now - onSince).TotalSeconds >= MinOnSeconds;
                double confirm = side != 0 ? SwitchSeconds
                               : why == TurnSignalReason.Path ? PathConfirmSeconds
                               : why == TurnSignalReason.Obstacle ? ObstacleConfirmSeconds : 0;

                if (want != 0 && want == side)
                {
                    reason = why;
                    lastWanted = now;
                }
                else if (want != 0 && (now - wantedSince).TotalSeconds >= confirm && (side == 0 || minOn))
                {
                    side = want;
                    reason = why;
                    onSince = lastWanted = now;
                }
                else if (side != 0 && minOn && (now - lastWanted).TotalSeconds >= OffDelaySeconds)
                {
                    side = 0;
                    reason = TurnSignalReason.None;
                }
                return side;
            }
        }

        private int Wanted(DateTime now, out TurnSignalReason why)
        {
            var p = plan != null && Math.Abs((now - plan.TimeStamp).TotalSeconds) <= PlanMaxAgeSeconds ? plan : null;

            // Zlom trasy se sleduje i behem objizdeni, jinak by po nem nebylo znat rozdelane odboceni.
            TrackRouteTurn();

            if (p != null && p.AvoidSide != 0)
            {
                obstacleUntil = now.AddSeconds(AfterObstacleSeconds);
                bool lit = side == p.AvoidSide && reason == TurnSignalReason.Obstacle;
                if (p.AvoidDistanceM > 0 && (lit || PathShift(p) >= ObstacleShiftM))
                {
                    why = TurnSignalReason.Obstacle;
                    return p.AvoidSide;
                }
            }

            if (turnSide != 0)
            {
                why = TurnSignalReason.Route;
                return turnSide;
            }

            int d = p != null && now >= obstacleUntil ? PathDirection(p) : 0;
            why = d != 0 ? TurnSignalReason.Path : TurnSignalReason.None;
            return d;
        }

        /// <summary>O kolik [m] draha uhne na stranu objizdeni proti primemu smeru robotu, nez mine prekazku.</summary>
        private double PathShift(LocalPlanMsg p)
        {
            if (p.WayPoints == null) return 0;
            var r = state.ToRobotState().InFrame(p.Frame);
            double c = Math.Cos(r.Theta), s = Math.Sin(r.Theta), max = 0;
            foreach (var w in p.WayPoints)
            {
                double dx = w.X - r.X, dy = w.Y - r.Y;
                max = Math.Max(max, p.AvoidSide * (dy * c - dx * s));
                // Uzly byvaji daleko od sebe, proto se konci az prvnim uzlem ZA zacatkem prekazky.
                if (dx * c + dy * s > p.AvoidDistanceM) break;
            }
            return max;
        }

        /// <summary>Najde nejblizsi zlom trasy pred robotem a drzi ho, dokud neni odboceno.</summary>
        private void TrackRouteTurn()
        {
            double x = state.X, y = state.Y;
            if (FindRouteTurn(x, y, out int s, out double tx, out double ty, out double dir))
            {
                turnSide = s; turnX = tx; turnY = ty; turnDir = dir;
            }
            else if (turnSide != 0)
            {
                // Zlom uz neni pred robotem: bud se prave projizdi (trasa zacina az za nim), nebo zmizel
                // prepocitanim trasy. Oboji konci srovnanim do smeru, nebo vzdalenosti od zlomu.
                double d2 = Sq(x - turnX) + Sq(y - turnY);
                if (rs.Length < 2 || d2 > DoneM * DoneM || Turned(turnSide, turnDir))
                    turnSide = 0;
            }
        }

        private bool FindRouteTurn(double x, double y, out int s, out double tx, out double ty, out double dir)
        {
            s = 0; tx = ty = dir = 0;
            if (rs.Length < 2) return false;

            if (!Project(rx, ry, rs, x, y, 40, out double s0, out double off) || off > RouteMaxOffM) return false;

            double lead = Math.Min(LeadMaxM, CutCornerM + Math.Max(0, state.V) * LeadSeconds);
            // Hleda se o tetivu dal nez predstih: zlom se pres tetivu projevi uz pred sebou, ale plati az
            // jeho nejostrejsi misto.
            double end = Math.Min(s0 + lead + RouteChordM, rs[rs.Length - 1] - 1);
            double best = 0, peak = 0;
            for (double a = s0; a <= end; a += 0.25)
            {
                double turn = RouteTurnAt(a);
                if (Math.Abs(turn) < RouteTurnRad || (best > 0 && Math.Sign(turn) != s))
                {
                    if (best > 0) break;    // prvni zlom ma prednost pred dalsim
                    continue;
                }
                if (Math.Abs(turn) <= best) continue;
                best = Math.Abs(turn);
                s = Math.Sign(turn);
                peak = a;
            }
            if (best == 0 || peak > s0 + lead) return false;

            // Uskok (preskok na soubeznou cestu a zpet do puvodniho smeru) odboceni neni.
            double net = Norm(Direction(rx, ry, rs, peak + RouteChordM, peak + RouteNetM)
                              - Direction(rx, ry, rs, Math.Max(0, peak - RouteChordM), peak));
            if (s * net < RouteTurnRad / 2 && Math.Abs(net) < TurnBackRad
                && peak + RouteChordM < rs[rs.Length - 1] - 1) return false;

            At(rx, ry, rs, peak, out tx, out ty);
            dir = Direction(rx, ry, rs, peak, peak + RouteChordM);
            return !Turned(s, dir);
        }

        /// <summary>Zmena smeru trasy v miste a [rad], tetivou pred nim a za nim; u zacatku trasy 0.</summary>
        private double RouteTurnAt(double a)
        {
            double b0 = Math.Max(0, a - RouteChordM);
            return a - b0 < 0.5 ? 0
                 : Norm(Direction(rx, ry, rs, a, a + RouteChordM) - Direction(rx, ry, rs, b0, a));
        }

        /// <summary>
        /// Je robot uz natoceny do smeru za zlomem? Pta se SKUTECNEHO smeru robotu, ne trasy: u krizovatky
        /// se robot umi prichytit na vedlejsi cestu a trasa pak zacina usekem, po kterem robot nejede
        /// (Robotour 2026, Kolo 3b) - zlom by vysel, i kdyz robot pojede rovne.
        /// </summary>
        private bool Turned(int s, double dir)
        {
            double rest = Norm(dir - state.Theta);
            // Blizko 180 stupnu znamenko nic nerika.
            return Math.Abs(rest) < TurnBackRad && s * rest < AlignedRad;
        }

        /// <summary>Kam uhyba lokalni draha v nejblizsich 2 s (aspon 2 m) proti smeru robotu.</summary>
        private int PathDirection(LocalPlanMsg p)
        {
            var w = p.WayPoints;
            if (w == null || w.Length < 2) return 0;
            var r = state.ToRobotState().InFrame(p.Frame);
            var x = new double[w.Length];
            var y = new double[w.Length];
            var s = new double[w.Length];
            for (int i = 0; i < w.Length; i++)
            {
                x[i] = w[i].X; y[i] = w[i].Y;
                if (i > 0) s[i] = s[i - 1] + Math.Sqrt(Sq(x[i] - x[i - 1]) + Sq(y[i] - y[i - 1]));
            }
            if (!Project(x, y, s, r.X, r.Y, double.PositiveInfinity, out double s0, out _)) return 0;
            double look = Math.Max(2.0, 2.0 * state.V), end = s[s.Length - 1];
            for (double a = s0; a <= s0 + look && end - a >= 0.5; a += 0.25)
            {
                double d = Norm(Direction(x, y, s, a, a + 1.0) - r.Theta);
                if (Math.Abs(d) > PathTurnRad) return Math.Sign(d);
            }
            return 0;
        }

        // ---------------- lomena cara ----------------

        private static bool Project(double[] x, double[] y, double[] s, double px, double py, double maxS,
                                    out double at, out double off)
        {
            double best = double.MaxValue;
            at = 0;
            for (int i = 1; i < s.Length && s[i - 1] <= maxS; i++)
            {
                double dx = x[i] - x[i - 1], dy = y[i] - y[i - 1], l = s[i] - s[i - 1];
                if (l < 1e-6) continue;
                double u = Math.Max(0, Math.Min(1, ((px - x[i - 1]) * dx + (py - y[i - 1]) * dy) / (l * l)));
                double d = Sq(px - x[i - 1] - u * dx) + Sq(py - y[i - 1] - u * dy);
                if (d < best) { best = d; at = s[i - 1] + u * l; }
            }
            off = Math.Sqrt(best);
            return best < double.MaxValue;
        }

        private static void At(double[] x, double[] y, double[] s, double a, out double px, out double py)
        {
            int n = s.Length;
            px = x[n - 1]; py = y[n - 1];
            for (int i = 1; i < n; i++)
            {
                if (a > s[i] || s[i] <= s[i - 1]) continue;
                double u = Math.Max(0, (a - s[i - 1]) / (s[i] - s[i - 1]));
                px = x[i - 1] + u * (x[i] - x[i - 1]);
                py = y[i - 1] + u * (y[i] - y[i - 1]);
                return;
            }
        }

        private static double Direction(double[] x, double[] y, double[] s, double a, double b)
        {
            At(x, y, s, a, out double x0, out double y0);
            At(x, y, s, b, out double x1, out double y1);
            return Math.Atan2(y1 - y0, x1 - x0);
        }

        private static double Sq(double v) => v * v;

        private static double Norm(double a) => Math.IEEERemainder(a, 2 * Math.PI);
    }
}
