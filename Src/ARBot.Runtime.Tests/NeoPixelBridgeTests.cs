using System.Linq;
using System;
using ARBot.Common.Common;
using ARBot.Common.Logs;
using ARBot.Common.Missions;
using ARBot.HAL;
using ARBot.Robot;

namespace ARBot.Runtime.Tests
{
    /// <summary>
    /// Stav robota → LED pasek (<see cref="NeoPixelBridge"/>). Pravidla jsou prevzata z ARBot2
    /// (<c>State.cs</c>: couvani, brzda, blinkry z prikazu; <c>Program.cs</c>: Alert pri cekani
    /// na stisk stopu), takze testy hlidaji, ze se prenesla beze zmeny smyslu.
    /// </summary>
    public class NeoPixelBridgeTests
    {
        private sealed class NicNeposilej : INeoPixelDriver
        {
            public void Send(Color[] values) { }
        }

        private static readonly DateTime T0 = new DateTime(2026, 9, 28, 12, 0, 0);

        private static (NeoPixelProcessor Leds, NeoPixelBridge Most) Novy()
        {
            var leds = new NeoPixelProcessor(new NicNeposilej());
            return (leds, new NeoPixelBridge(leds));
        }

        private static DriveCommandMsg Jizda(double t, double v, double w = 0, bool held = false, bool estop = false)
            => new DriveCommandMsg { TimeStamp = T0.AddSeconds(t), Speed = v, RotationSpeed = w, Held = held, EmergencyStop = estop };

        [Test]
        public void Blinkry_PodleRotace_PlusJeVlevo()
        {
            var (leds, most) = Novy();
            most.Post(Jizda(0, 0.5, 0.3));
            Assert.That(leds.LeftBlinker, Is.True);
            Assert.That(leds.RightBlinker, Is.False);

            most.Post(Jizda(0.1, 0.5, -0.3));
            Assert.That(leds.LeftBlinker, Is.False);
            Assert.That(leds.RightBlinker, Is.True);

            most.Post(Jizda(0.2, 0.5, 0.1));   // pod prahem 0,2 rad/s
            Assert.That(leds.LeftBlinker || leds.RightBlinker, Is.False);
        }

        // ==================== Predni blikace (hw-neopixel-armbian) ====================

        /// <summary>
        /// Predni pasek zacina VPRAVO: pravy blikac jsou LED 0-4, levy 11-15, stopa bezi od stredu
        /// ke kraji. Zbytek pasku se nesmi zmenit.
        /// </summary>
        [TestCase(false, 7, "...........OO...", Description = "vlevo, faze 7: dve vnitrni LED")]
        [TestCase(true, 7, "...OO...........", Description = "vpravo zrcadlove")]
        [TestCase(false, 0, "...........OOOOO")]
        [TestCase(true, 0, "OOOOO...........")]
        [TestCase(false, 3, "..............OO", Description = "vnitrni uz zhasly, krajni sviti")]
        [TestCase(true, 5, "................")]
        public void PredniBlikace_StranaAPrubeh(bool vpravo, int faze, string ocekavano)
        {
            var modra = new Color(0, 0, 0xff);
            var px = new Color[36];
            for (int i = 0; i < px.Length; i++) px[i] = modra;

            NeoPixelProcessor.OverlayFrontBlinkers(px, vpravo, faze, !vpravo, faze);

            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < 16; i++) sb.Append(px[i].R == 0xff && px[i].G == 0x80 ? 'O' : '.');
            Assert.That(sb.ToString(), Is.EqualTo(ocekavano));
            for (int i = 0; i < 36; i++)
            {
                bool blikac = vpravo ? i < 5 : i >= 11 && i < 16;
                Assert.That(px[i].B, Is.EqualTo(blikac ? 0 : 0xff), $"LED {i}: blikac bez modre, zbytek nedotceny");
            }
        }

        private sealed class Zapis : INeoPixelDriver
        {
            public readonly System.Collections.Concurrent.ConcurrentQueue<Color[]> Snimky = new();
            public void Send(Color[] values) => Snimky.Enqueue((Color[])values.Clone());
        }

        /// <summary>
        /// Cela smycka: predni blikac bezi ve stejnem kroku jako zadni, oranzova se nepropise do dosvitu
        /// KnightRider a pri nouzovem zastaveni predek neblika.
        /// </summary>
        [Test]
        public void PredniBlikac_SoubezneSeZadnim_BezStopVDosvitu()
        {
            var zapis = new Zapis();
            var leds = new NeoPixelProcessor(zapis);
            leds.StartTask();
            leds.LeftBlinker = true;
            System.Threading.Thread.Sleep(1200);
            leds.LeftBlinker = false;
            System.Threading.Thread.Sleep(300);
            leds.EmergencyStop = true;
            leds.LeftBlinker = true;
            System.Threading.Thread.Sleep(300);
            leds.Stop();

            static bool Oranzova(Color c) => c.R == 0xff && c.G == 0x80;
            int spolecne = 0;
            foreach (var s in zapis.Snimky)
            {
                // Zadni levy blikac 21..25 (vnitrni..krajni), predni 11..15; vpravo se neblika.
                bool majak = false;
                for (int i = 21; i < 26; i++) majak |= s[i].B == 0xff;
                for (int i = 0; i < 5; i++)
                {
                    Assert.That(Oranzova(s[11 + i]), Is.EqualTo(!majak && Oranzova(s[21 + i])), "predek = zadek");
                    if (Oranzova(s[11 + i])) spolecne++;
                }
                for (int i = 0; i < 16; i++)
                    Assert.That(s[i].G == 0 || Oranzova(s[i]), Is.True, "ztlumena oranzova = propsala se do dosvitu");
            }
            Assert.That(spolecne, Is.GreaterThan(5), "blikac se vubec rozsvitil");
        }

        [Test]
        public void Couvani_ZapornaRychlost()
        {
            var (leds, most) = Novy();
            most.Post(Jizda(0, -0.2));
            Assert.That(leds.Backward, Is.True);
            most.Post(Jizda(0.1, 0.2));
            Assert.That(leds.Backward, Is.False);
        }

        [Test]
        public void Brzda_PriPrudkemPoklesu_DrziSePulSekundy()
        {
            var (leds, most) = Novy();
            most.Post(Jizda(0, 1.0));
            most.Post(Jizda(0.1, 0.6));   // pokles 0,4 > 0,3
            Assert.That(leds.Break, Is.True);
            most.Post(Jizda(0.4, 0.6));
            Assert.That(leds.Break, Is.True, "0,3 s po poklesu jeste sviti");
            most.Post(Jizda(0.7, 0.6));
            Assert.That(leds.Break, Is.False, "po 0,5 s zhasne");
        }

        [Test]
        public void Brzda_PozvolnePlynuleZpomaleniNeRozsviti()
        {
            var (leds, most) = Novy();
            most.Post(Jizda(0, 1.0));
            most.Post(Jizda(0.1, 0.8));
            Assert.That(leds.Break, Is.False);
        }

        [Test]
        public void Brzda_PriDrzenemZastaveni()
        {
            var (leds, most) = Novy();
            most.Post(Jizda(0, 0.0, held: true));
            Assert.That(leds.Break, Is.True);
        }

        [Test]
        public void NouzoveZastaveni_ZPrikazuJizdy()
        {
            var (leds, most) = Novy();
            most.Post(Jizda(0, 0, estop: true));
            Assert.That(leds.EmergencyStop, Is.True);
            most.Post(Jizda(0.1, 0));
            Assert.That(leds.EmergencyStop, Is.False);
        }

        [Test]
        public void PredniSvetla_AlertKdyzMiseCekaNaStiskStopu()
        {
            var (leds, most) = Novy();
            most.Post(new MissionMsg { Phase = (int)RobotourPhase.AwaitingEStop });
            Assert.That(leds.FrontLights, Is.EqualTo(NeoPixelProcessor.FrontLightsEnum.Alert));

            most.Post(new MissionMsg { Phase = (int)RobotourPhase.DrivingToPickup });
            Assert.That(leds.FrontLights, Is.EqualTo(NeoPixelProcessor.FrontLightsEnum.KnightRider));
        }

        [Test]
        public void Dispose_VratiKlidovyStav()
        {
            var (leds, most) = Novy();
            most.Post(Jizda(0, -0.5, 0.5, held: true, estop: true));
            most.Post(new MissionMsg { Phase = (int)RobotourPhase.AwaitingEStop });
            most.Dispose();
            Assert.Multiple(() =>
            {
                Assert.That(leds.Backward || leds.Break || leds.LeftBlinker || leds.RightBlinker || leds.EmergencyStop, Is.False);
                Assert.That(leds.FrontLights, Is.EqualTo(NeoPixelProcessor.FrontLightsEnum.KnightRider));
            });
        }

        /// <summary>
        /// Brzda sviti celou petici (do 1. 1. 2027 jen dvema krajnimi LED). Na strane, ktera blika, zustavaji
        /// cervene jen krajni dve, aby byla videt oranzova stopa; pri couvani jsou vnitrni tri bile.
        /// </summary>
        [TestCase(false, false, 5)]
        [TestCase(false, true, 2)]
        [TestCase(true, false, 2)]
        public void Brzda_PocetCervenychLed(bool couva, bool blika, int cervenych)
        {
            var leds = new NeoPixelProcessor(new NicNeposilej()) { Break = true, Backward = couva };
            var barvy = Enumerable.Range(0, 5).Select(i => leds.RearColor(0, 5, i, blika)).ToList();
            var cervena = barvy[4];
            Assert.That(cervena.R, Is.GreaterThan(0));
            Assert.That(barvy.Count(b => b.R == cervena.R && b.G == cervena.G && b.B == cervena.B), Is.EqualTo(cervenych));
        }
    }
}
