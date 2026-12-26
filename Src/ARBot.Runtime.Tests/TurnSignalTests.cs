using System;
using System.Collections.Generic;
using ARBot.Common.Common;
using ARBot.Common.Logs;
using ARBot.Common.Regulators;
using ARBot.HAL;
using ARBot.Robot;

namespace ARBot.Runtime.Tests
{
    /// <summary>
    /// Blinkry dopredu (<see cref="TurnSignal"/>, lp-vyhybani-citelne-pro-lidi): kdy se rozsviti, na kterou
    /// stranu a kdy zhasnou. Robot v testech jede na vychod (kurz 0), +1 = vlevo, -1 = vpravo.
    /// </summary>
    public class TurnSignalTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 12, 26, 12, 0, 0);

        private static DateTime T(double t) => T0.AddSeconds(t);

        private static RobotStateMsg Stav(double t, double x, double y = 0, double theta = 0, double v = 1)
            => new RobotStateMsg { TimeStamp = T(t), X = x, Y = y, Theta = theta, V = v };

        private static LocalPlanMsg Plan(double t, int strana, double dalka, params (double X, double Y)[] body)
        {
            var w = new RegulatorWayPoint[body.Length];
            for (int i = 0; i < w.Length; i++) w[i] = new RegulatorWayPoint { X = body[i].X, Y = body[i].Y, Speed = 1 };
            return new LocalPlanMsg { TimeStamp = T(t), AvoidSide = (sbyte)strana, AvoidDistanceM = dalka, WayPoints = w };
        }

        /// <summary>Trasa po mape z lomene cary; <paramref name="zavrena"/> prida uzavrenou hranu mimo trasu.</summary>
        private static GraphNavigationMsg Trasa(bool zavrena, params (double X, double Y)[] body)
        {
            var v = new List<GraphNavigationMsg.Vertex>();
            var e = new List<GraphNavigationMsg.Edge>();
            foreach (var b in body) v.Add(new GraphNavigationMsg.Vertex { X = b.X, Y = b.Y });
            for (int i = 1; i < body.Length; i++) e.Add(new GraphNavigationMsg.Edge(null) { From = i - 1, To = i, Path = true });
            if (zavrena)
            {
                v.Add(new GraphNavigationMsg.Vertex { X = 5, Y = 0 });
                v.Add(new GraphNavigationMsg.Vertex { X = 5, Y = 30 });
                e.Add(new GraphNavigationMsg.Edge(null) { From = v.Count - 2, To = v.Count - 1, Collision = true, Graph = true });
            }
            return new GraphNavigationMsg(0, 0, 0, 0, null, null, v, e);
        }

        /// <summary>Jizda rovne na vychod rychlosti 1 m/s; vrati x, kde se blinkr poprve rozsvitil (NaN = nikdy).</summary>
        private static double PrvniRozsviceni(TurnSignal s, double odX, double doX, out int strana)
        {
            strana = 0;
            for (double t = 0; odX + t <= doX; t += 0.1)
            {
                s.Post(Stav(t, odX + t));
                strana = s.Update(T(t), false);
                if (strana != 0) return odX + t;
            }
            return double.NaN;
        }

        // ==================== trasa po mape ====================

        [TestCase(1)]
        [TestCase(-1)]
        public void Odbocka_BlikaCtyriSekundyPredem_AZhasnePoSrovnani(int strana)
        {
            var s = new TurnSignal();
            s.Post(Trasa(false, (0, 0), (30, 0), (30, strana * 40)));

            double x = PrvniRozsviceni(s, 10, 30, out int prvni);
            Assert.That(prvni, Is.EqualTo(strana));
            Assert.That(x, Is.EqualTo(23).Within(0.4), "4 s pri 1 m/s + 3 m rezervy, zlom trasy je na x = 30");
            Assert.That(s.Reason, Is.EqualTo(TurnSignalReason.Route));

            // V zatacce sviti dal, i kdyz trasa uz zacina az za zlomem.
            s.Post(Trasa(false, (30, 0), (30, strana * 40)));
            s.Post(Stav(30, 30, 0, strana * 0.7));
            Assert.That(s.Update(T(30), false), Is.EqualTo(strana), "robot jeste neni srovnany");

            // Srovnano do noveho smeru: dosviti a zhasne.
            for (double t = 30.1; t < 32; t += 0.1)
            {
                s.Post(Stav(t, 30, strana * (t - 30), strana * Math.PI / 2));
                s.Update(T(t), false);
            }
            Assert.That(s.Update(T(32), false), Is.Zero);
        }

        [Test]
        public void Odbocka_RychlejsiRobotBlikaZVetsiDalky()
        {
            var s = new TurnSignal();
            s.Post(Trasa(false, (0, 0), (30, 0), (30, 40)));
            s.Post(Stav(0, 20, v: 1));
            Assert.That(s.Update(T(0), false), Is.Zero, "10 m pred zlomem pri 1 m/s jeste ne");
            s.Post(Stav(0.1, 20, v: 2));
            Assert.That(s.Update(T(0.1), false), Is.EqualTo(1), "pri 2 m/s uz ano");
        }

        /// <summary>Tahly oblouk cesty (90 stupnu na 47 m, jako Modrany 1. 10. 2026) odboceni neni.</summary>
        [Test]
        public void TahlyOblouk_Neblika()
        {
            var body = new List<(double, double)> { (0, 0), (10, 0) };
            for (int d = 10; d <= 90; d += 10)
                body.Add((10 + 30 * Math.Sin(d * Math.PI / 180), 30 - 30 * Math.Cos(d * Math.PI / 180)));
            var s = new TurnSignal();
            s.Post(Trasa(false, body.ToArray()));
            for (int d = 0; d <= 80; d += 2)
            {
                double a = d * Math.PI / 180;
                s.Post(Stav(d * 0.1, 10 + 30 * Math.Sin(a), 30 - 30 * Math.Cos(a), a));
                Assert.That(s.Update(T(d * 0.1), false), Is.Zero, $"v oblouku {d} st.");
            }
        }

        [Test]
        public void UskokTrasy_Neblika()
        {
            var s = new TurnSignal();
            s.Post(Trasa(false, (0, 0), (15, 0), (15, 4), (40, 4)));
            Assert.That(PrvniRozsviceni(s, 5, 14, out _), Is.NaN);
        }

        /// <summary>
        /// Robotour 2026, Kolo 3b: u krizovatky se robot prichytil na vedlejsi cestu, trasa zacinala usekem,
        /// po kterem nejel, a zlom v ni nebyl odboceni.
        /// </summary>
        [Test]
        public void TrasaZacinaVedlejsiCestou_RobotJedeRovne_Neblika()
        {
            var s = new TurnSignal();
            s.Post(Trasa(false, (10, -13), (10, 0), (40, 0)));
            Assert.That(PrvniRozsviceni(s, 7, 14, out _), Is.NaN);
        }

        [Test]
        public void UzavrenaHranaVeZpraveTrasy_NeniOdbocka()
        {
            var s = new TurnSignal();
            s.Post(Trasa(true, (0, 0), (60, 0)));
            Assert.That(PrvniRozsviceni(s, 0, 20, out _), Is.NaN);
        }

        // ==================== prekazka ====================

        private static readonly (double, double)[] ObjezdVpravo = { (0, 0), (3, -1), (5, -1), (8, 0) };

        [Test]
        public void Prekazka_BlikaNaStranuObjezdu_DokudNeniVedle_ANavratNeblika()
        {
            var s = new TurnSignal();
            int Takt(double t, int strana, double dalka)
            {
                s.Post(Stav(t, 0));
                s.Post(Plan(t, strana, dalka, ObjezdVpravo));
                return s.Update(T(t), false);
            }

            Takt(0, -1, 4);
            Assert.That(Takt(0.3, -1, 3.7), Is.EqualTo(-1));
            Assert.That(s.Reason, Is.EqualTo(TurnSignalReason.Obstacle));
            for (double t = 0.4; t < 3.9; t += 0.1) Assert.That(Takt(t, -1, 4 - t), Is.EqualTo(-1), $"t = {t:F1}");

            // Vedle prekazky zhasne a navrat (draha miri vlevo) se nehlasi.
            for (double t = 4; t < 7; t += 0.1)
            {
                s.Post(Stav(t, 0));
                s.Post(Plan(t, t < 4.5 ? -1 : 0, 4 - t, (0, 0), (2, 1.5), (4, 3)));
                int strana = s.Update(T(t), false);
                Assert.That(strana, Is.Not.EqualTo(1), $"navrat, t = {t:F1}");
                if (t > 4.7) Assert.That(strana, Is.Zero, $"t = {t:F1}");
            }
        }

        [Test]
        public void Prekazka_RobotUzMiriVedle_Neblika()
        {
            var s = new TurnSignal();
            for (double t = 0; t < 2; t += 0.1)
            {
                s.Post(Stav(t, 0));
                s.Post(Plan(t, -1, 4 - t, (0, 0), (8, 0)));
                Assert.That(s.Update(T(t), false), Is.Zero);
            }
        }

        /// <summary>Jeden plan s opacnou stranou blinkr neprehodi, trvala zmena ano.</summary>
        [Test]
        public void ZmenaStrany_AzKdyzTrva()
        {
            var s = new TurnSignal();
            int Takt(double t, int strana)
            {
                s.Post(Stav(t, 0));
                s.Post(Plan(t, strana, 4, (0, 0), (3, strana), (6, strana)));
                return s.Update(T(t), false);
            }
            double t = 0;
            for (; t < 2; t += 0.1) Takt(t, -1);
            Assert.That(Takt(t, 1), Is.EqualTo(-1), "jeden plan");
            Assert.That(Takt(t += 0.1, -1), Is.EqualTo(-1));
            for (int i = 0; i < 8; i++) Takt(t += 0.1, 1);
            Assert.That(Takt(t += 0.1, 1), Is.EqualTo(1), "trvala zmena");
        }

        // ==================== draha, stani, zastaraly plan ====================

        [Test]
        public void Draha_UhybaVlevo_BlikaAzPoPotvrzeni()
        {
            var s = new TurnSignal();
            int Takt(double t)
            {
                s.Post(Stav(t, 0));
                s.Post(Plan(t, 0, double.NaN, (0, 0), (1, 0), (3, 2)));
                return s.Update(T(t), false);
            }
            Assert.That(Takt(0), Is.Zero);
            Assert.That(Takt(0.3), Is.Zero);
            Assert.That(Takt(0.6), Is.EqualTo(1));
            Assert.That(s.Reason, Is.EqualTo(TurnSignalReason.Path));
        }

        [Test]
        public void Zastaveni_ZhasneHned_AZastaralyPlanSeNepouzije()
        {
            var s = new TurnSignal();
            s.Post(Stav(0, 0));
            s.Post(Plan(0, -1, 4, ObjezdVpravo));
            s.Update(T(0), false);
            Assert.That(s.Update(T(0.3), false), Is.EqualTo(-1));
            Assert.That(s.Update(T(0.4), true), Is.Zero, "nouzove / drzene zastaveni");

            for (double t = 1.5; t < 3; t += 0.1) Assert.That(s.Update(T(t), false), Is.Zero, "plan je starsi nez 1 s");
        }

        // ==================== napojeni do LED ====================

        private sealed class NicNeposilej : INeoPixelDriver
        {
            public void Send(Color[] values) { }
        }

        /// <summary>Most s blinkry dopredu bere zpravy ze streamu a na prikazanou rotaci uz nereaguje.</summary>
        [Test]
        public void Most_BlikaPodlePlanu_NePodlePovelu()
        {
            var leds = new NeoPixelProcessor(new NicNeposilej());
            var most = new NeoPixelBridge(leds, new TurnSignal());
            DriveCommandMsg Povel(double t, double w) => new DriveCommandMsg { TimeStamp = T(t), Speed = 1, RotationSpeed = w };

            most.Post(Stav(0, 0));
            most.Post(Povel(0, 0.5));
            Assert.That(leds.LeftBlinker || leds.RightBlinker, Is.False, "jen povel, plan nic");

            most.Post(Trasa(false, (0, 0), (3, 0), (3, -40)));
            most.Post(Povel(0.1, 0.5));
            Assert.That(leds.RightBlinker, Is.True, "odbocka vpravo, i kdyz povel toci vlevo");
            Assert.That(leds.LeftBlinker, Is.False);
        }
    }
}
