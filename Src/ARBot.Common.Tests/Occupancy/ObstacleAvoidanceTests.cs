using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ARBot.Common.Logs;
using ARBot.Common.Occupancy;
using ARBot.Common.Regulators;
using NUnit.Framework;

namespace ARBot.Common.Tests.Occupancy
{
    /// <summary>
    /// Objizdeni samostatne prekazky (<see cref="ObstacleAvoidance"/> + <see cref="LocalPathPlanner"/>):
    /// prednostne vpravo, drzeni strany, vcasne uhnuti a vetsi odstup. Vetsina testu je UZAVRENA SMYCKA -
    /// robot popojizdi po planech a mapa se kazdy krok stavi znovu. Registr: lp-vyhybani-citelne-pro-lidi.
    /// </summary>
    [TestFixture, Parallelizable(ParallelScope.All)]
    public class ObstacleAvoidanceTests
    {
        private const int N = 256;           // 256 * 5 cm = 12,8 m jako na robotu
        private const double Res = 0.05;
        private const double Half = 0.25;    // pulka prekazky [m]
        private static readonly DateTime T0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        private static LocalPlannerConfig Cfg() => new LocalPlannerConfig
        {
            SafeDist = 0.4, PrefDist = 0.8, MaxSpeed = 1.0, MaxAcceleration = 0.4,
            MaxRotationSpeed = Math.PI / 6, HorizonM = 25, AvoidPreferRight = true,
        };

        /// <summary>Mapa: cesta podel osy <paramref name="heading"/> o pulsirce <paramref name="road"/>,
        /// vedle ni trava, na ni ctvercove prekazky (souradnice podel/pricne, + = vlevo).</summary>
        private static OccupancyGrid Map(double rx, double ry, double heading, double road,
                                         params (double a, double l)[] obstacles)
        {
            var g = new OccupancyGrid(new OccupancyGridConfig { Size = N, Resolution = Res });
            g.Recenter(rx, ry);
            double c = Math.Cos(heading), s = Math.Sin(heading);
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    int cx = g.OriginX + i, cy = g.OriginY + j;
                    double x = g.CenterX(cx), y = g.CenterY(cy);
                    double a = x * c + y * s, l = -x * s + y * c;
                    bool obst = false;
                    foreach (var o in obstacles)
                        obst |= Math.Abs(a - o.a) <= Half && Math.Abs(l - o.l) <= Half;
                    if (obst) g.ObserveOccupied(cx, cy, 4f); else g.ObserveFree(cx, cy, 4f);   // 4 pozorovani naraz
                    g.ObserveRoad(cx, cy, Math.Abs(l) <= road ? 1f : 0f, 4f);
                }
            return g;
        }

        private sealed class Run
        {
            public readonly List<(double a, double l, int side, double gap, double obstA)> Steps = new();
            public int[] Sides => Steps.Select(s => s.side).Where(s => s != 0).Distinct().ToArray();
            public double MinGap => Steps.Min(s => s.gap);
        }

        /// <summary>Jizda po ceste k mrkvi 6 m pred robotem, krok 0,1 s pri 1 m/s.</summary>
        private static Run Drive(Func<double, (double a, double l)[]> obstacles, double heading = 0,
                                 double road = 2.0, bool avoid = true, double seconds = 9)
        {
            var cfg = Cfg();
            var planner = new LocalPathPlanner(N, cfg);
            var selector = new ObstacleAvoidance(cfg);
            double c = Math.Cos(heading), s = Math.Sin(heading), x = 0, y = 0, th = heading;
            var run = new Run();
            for (int k = 0; k < seconds * 10; k++)
            {
                double t = k * 0.1, a = x * c + y * s;
                var obst = obstacles(t);
                // Kamera vidi 5,5 m - co je dal, v mape neni.
                var g = Map(x, y, heading, road, obst.Where(o => o.a - Half - a < 5.5).ToArray());
                var f = new ClearanceField(g);
                f.Build(g);
                double gx = (a + 6) * c, gy = (a + 6) * s;
                var target = avoid ? selector.Update(g, x, y, gx, gy, T0.AddSeconds(t)) : null;
                var p = planner.Plan(g, f, x, y, th, gx, gy, double.NaN, target);
                if (target != null) selector.Commit(p.AvoidSide);

                double l = -x * s + y * c;
                double gap = obst.Length == 0 ? 99 : obst.Min(o => Math.Sqrt(
                    Math.Pow(Math.Max(0, Math.Abs(a - o.a) - Half), 2) + Math.Pow(Math.Max(0, Math.Abs(l - o.l) - Half), 2)));
                run.Steps.Add((a, l, p.AvoidSide, gap, obst.Length == 0 ? 99 : obst[0].a));
                if (!p.HasPath) continue;

                double left = 0.1;   // 0,1 m po draze
                for (int i = 1; i < p.WayPoints.Length && left > 1e-9; i++)
                {
                    double dx = p.WayPoints[i].X - x, dy = p.WayPoints[i].Y - y, d = Math.Sqrt(dx * dx + dy * dy);
                    if (d < 1e-9) continue;
                    double u = Math.Min(1, left / d);
                    x += dx * u; y += dy * u; th = Math.Atan2(dy, dx); left -= d * u;
                }
            }
            return run;
        }

        /// <summary>Pricna poloha robotu, kdyz byl poprve bliz nez <paramref name="before"/> pred prekazkou.</summary>
        private static double LateralBefore(Run r, double before)
            => r.Steps.First(s => s.obstA - Half - s.a < before).l;

        [TestCase(0.0)]
        [TestCase(0.7)]
        [TestCase(-2.4)]
        public void PrekazkaUprostred_ObjedeVpravo_VcasASOdstupem(double heading)
        {
            var r = Drive(_ => new[] { (6.0, 0.0) }, heading, road: 2.5);

            Assert.That(r.Sides, Is.EqualTo(new[] { AvoidanceTarget.Right }));
            Assert.That(r.MinGap, Is.GreaterThan(0.8), "zadany (mekky) odstup 1 m, stred robotu");
            Assert.That(LateralBefore(r, 1.5), Is.LessThan(-0.9), "1,5 m pred prekazkou uz je robot stranou");
            Assert.That(r.Steps[^1].a, Is.GreaterThan(7.5), "prekazku projel");
        }

        /// <summary>Prekazka mirne vpravo: nejrychlejsi draha by sla vlevo, preference ji da vpravo.</summary>
        [Test]
        public void PrekazkaMirneVpravo_PrestoVpravo_BezVolbyVlevo()
        {
            var s = Drive(_ => new[] { (6.0, -0.2) }, road: 2.5);
            var bez = Drive(_ => new[] { (6.0, -0.2) }, road: 2.5, avoid: false);

            Assert.That(s.Sides, Is.EqualTo(new[] { AvoidanceTarget.Right }));
            Assert.That(LateralBefore(s, 0.2), Is.LessThan(-1.0));
            Assert.That(LateralBefore(bez, 0.2), Is.GreaterThan(0.0), "puvodni chovani jde vlevo");
            Assert.That(bez.MinGap, Is.LessThan(s.MinGap - 0.2), "a tesneji");
        }

        [Test]
        public void VpravoNeniMisto_ObjedeVlevo()
        {
            // Prekazka zabira pravy okraj: mezi ni a travou 0,55 m - robot se nevejde (2 x 0,4).
            var r = Drive(_ => new[] { (6.0, -0.7) }, road: 1.5);

            Assert.That(r.Sides, Is.EqualTo(new[] { AvoidanceTarget.Left }));
            Assert.That(r.MinGap, Is.GreaterThan(0.4));
            Assert.That(r.Steps[^1].a, Is.GreaterThan(7.5));
        }

        /// <summary>V uzsim miste jede robot vpravo i s mensim odstupem - mekky odstup stranu nerozhoduje.</summary>
        [Test]
        public void VpravoJeUzsi_AleVejdeSe_ZustaneVpravo()
        {
            var r = Drive(_ => new[] { (6.0, -0.3) }, road: 1.8);

            Assert.That(r.Sides, Is.EqualTo(new[] { AvoidanceTarget.Right }));
            Assert.That(r.MinGap, Is.InRange(0.4, 0.9));
        }

        /// <summary>Clovek jde proti robotu a uhyba na tutez stranu: robot stranu nezmeni.</summary>
        [Test]
        public void ClovekUhneNaStejnouStranu_StranaSeDrzi()
        {
            var r = Drive(t => new[] { (9.0 - 0.5 * t, -Math.Min(0.4, Math.Max(0, t - 2) * 0.2)) }, road: 3.0);

            Assert.That(r.Sides, Is.EqualTo(new[] { AvoidanceTarget.Right }));
            Assert.That(r.MinGap, Is.GreaterThan(0.4));
        }

        /// <summary>Zvolena strana se zavre: drzeni nesmi znamenat stat nebo jet do prekazky.</summary>
        [Test]
        public void ZvolenaStranaSeZavre_PrejdeNaDruhou()
        {
            var r = Drive(t => t < 2.5 ? new[] { (7.0, 0.0) } : new[] { (7.0, -0.7), (7.0, -1.2) }, road: 2.0, seconds: 12);

            Assert.That(r.Sides, Is.EqualTo(new[] { AvoidanceTarget.Right, AvoidanceTarget.Left }));
            Assert.That(r.MinGap, Is.GreaterThan(0.38));
            Assert.That(r.Steps[^1].a, Is.GreaterThan(8.0));
        }

        /// <summary>Dva lide vedle sebe, mezi kterymi se neprojede, jsou jedna prekazka.</summary>
        [Test]
        public void SkupinaLidi_ObjedeSeCelaVpravo()
        {
            var r = Drive(_ => new[] { (6.0, 0.45), (6.0, -0.45) }, road: 3.0);

            Assert.That(r.Sides, Is.EqualTo(new[] { AvoidanceTarget.Right }));
            Assert.That(r.MinGap, Is.GreaterThan(0.8));
        }

        /// <summary>Nejrychlejsi draha vede zadanou stranou: strana se nesmi zmenit, ani kdyz objezd
        /// s odstupem prekroci casovy limit (nalez z prehrani Kola 3b, 26. 12. 2026).</summary>
        [Test]
        public void NejrychlejsiJeVpravo_NikdyNepredejeVlevo()
        {
            var cfg = Cfg();
            var g = Map(0, 0, 0, 3.0, (3.0, 0.2));
            var f = new ClearanceField(g);
            f.Build(g);
            var t = new AvoidanceTarget
            {
                DirX = 1, AlongMin = 2.75, AlongMax = 3.25, LateralMin = -0.05, LateralMax = 0.45,
                PassDistM = 1.0, AheadM = 1.25, MaxExtraSeconds = -1000,
            };
            var p = new LocalPathPlanner(N, cfg).Plan(g, f, 0, 0, 0, 6, 0, double.NaN, t);
            Assert.That(p.AvoidSide, Is.EqualTo(AvoidanceTarget.Right));
        }

        [Test]
        public void PrekazkaMimoSmerJizdy_NicSeNeobjizdi()
        {
            var r = Drive(_ => new[] { (6.0, 1.2) }, road: 3.0);

            Assert.That(r.Sides, Is.Empty);
            Assert.That(r.Steps.Max(s => Math.Abs(s.l)), Is.LessThan(0.1), "jede rovne");
        }

        /// <summary>Zed pres cestu neni samostatna prekazka - ani po kouskach, kdyz se prohledavani utne.</summary>
        [Test]
        public void DlouhaZed_NeniPrekazkaKObjeti()
        {
            var g = Map(0, 0, 0, 3.0, Enumerable.Range(0, 12).Select(k => (3.0, -2.75 + 0.5 * k)).ToArray());
            var sel = new ObstacleAvoidance(Cfg());
            for (int k = 0; k < 6; k++)
                Assert.That(sel.Update(g, 0, 0, 4.8, 0, T0.AddSeconds(0.1 * k)), Is.Null);
        }

        /// <summary>Jednotlive problesknuti v mape objizdeni nespusti, vypadek na chvili ho nezrusi.</summary>
        [Test]
        public void PotvrzeniAVypadek()
        {
            var s = Map(0, 0, 0, 3.0, (4.0, 0.0));
            var bez = Map(0, 0, 0, 3.0);
            var sel = new ObstacleAvoidance(Cfg());
            Assert.That(sel.Update(s, 0, 0, 4.8, 0, T0), Is.Null);
            Assert.That(sel.Update(s, 0, 0, 4.8, 0, T0.AddSeconds(0.1)), Is.Null);
            Assert.That(sel.Update(s, 0, 0, 4.8, 0, T0.AddSeconds(0.2)), Is.Not.Null);
            sel.Commit(AvoidanceTarget.Left);
            var drzi = sel.Update(bez, 0, 0, 4.8, 0, T0.AddSeconds(0.5));
            Assert.That(drzi?.PreferredSide, Is.EqualTo(AvoidanceTarget.Left));
            Assert.That(sel.Update(bez, 0, 0, 4.8, 0, T0.AddSeconds(0.9)), Is.Null);
        }

        [Test]
        public void PlanMsg_Verze6_NeseObjizdenouPrekazku_Verze5NeznaJi()
        {
            var m = new LocalPlanResult
            {
                TimeStamp = T0, AvoidSide = AvoidanceTarget.Right, AvoidDistanceM = 3.5, AvoidX = 1.25, AvoidY = -2,
                WayPoints = new[] { new RegulatorWayPoint(), new RegulatorWayPoint { X = 1 } },
            }.ToLogMessage();
            LocalPlanMsg Znovu(int verze)
            {
                m.Verze = verze;
                using var ms = new MemoryStream();
                using (var bw = new BinaryWriter(ms, Encoding.UTF8, true)) m.ToData(bw);
                ms.Position = 0;
                var z = new LocalPlanMsg { Verze = verze };
                z.FromData(new BinaryReader(ms));
                Assert.That(ms.Position, Is.EqualTo(ms.Length));
                return z;
            }
            var v6 = Znovu(6);
            Assert.That((v6.AvoidSide, v6.AvoidDistanceM, v6.AvoidX, v6.AvoidY), Is.EqualTo(((sbyte)-1, 3.5, 1.25, -2.0)));
            var v5 = Znovu(5);
            Assert.That(v5.AvoidSide, Is.EqualTo(0));
            Assert.That(double.IsNaN(v5.AvoidX), Is.True);
        }
    }
}
