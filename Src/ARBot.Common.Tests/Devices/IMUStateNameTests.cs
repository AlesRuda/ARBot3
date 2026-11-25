using System.IO;
using ARBot.Common.Communication;
using ARBot.Common.Logs;
using ARBot.Common.Models;

namespace ARBot.Common.Tests.Devices
{
    /// <summary>
    /// <see cref="IMUState.Name"/> - jmeno zdroje mereni. Pridano 4. 9. 2026, protoze IMU muze byt
    /// v robotovi <b>vic</b> (VN100 i T265 jsou <c>IIMU</c>) a ze zpravy nebylo poznat, ze ktereho
    /// je: diagnostika „ktery senzor mlci" pak mluvila o „IMUState" bez puvodce. Zprava tim dostala
    /// verzi formatu 2 a musi umet precist i verzi 1 (starsi zaznamy jmeno nenesou).
    /// </summary>
    public class IMUStateNameTests
    {
        private static IMUState Vzorek() => new IMUState
        {
            Name = "VN100 IMU",
            TimeStamp = new System.DateTime(2026, 9, 4, 12, 34, 56),
            FrameNum = 42,
            Confidence = 0.75,
            Magnetometer = new System.Numerics.Vector3(1, 2, 3),
            AngularVelocity = new System.Numerics.Vector3(0.1f, 0.2f, 0.3f),
        };

        [Test]
        public void JeToPojmenovanaZprava()
        {
            Assert.That(Vzorek(), Is.InstanceOf<INamedMessage>(),
                        "podle jmena se pary zprava<->senzor v diagnostice (napr. webovy nahled)");
            Assert.That(((INamedMessage)Vzorek()).Name, Is.EqualTo("VN100 IMU"));
        }

        [Test]
        public void VerzeFormatuJe6()
            => Assert.That(IMUState.FormatVersion, Is.EqualTo(6),
                           "pridani pole = zvednuta verze, jinak by se stare zaznamy cetly spatne");

        [Test]
        public void RoundTrip_ZachovaSuroveIKompenzovanePole()
        {
            // Verze 4 (8. 9. 2026): bez suroveho pole by prolozeni kalibrace magnetometru dalo
            // korekci korekce - a ze zaznamu se to NEPOZNA. Viz doc/plan-vn100-kalibrace.md.
            var vzorek = Vzorek();
            vzorek.MagnetometerRaw = new System.Numerics.Vector3(0.12f, 0.05f, -0.22f);

            var zpet = Kolecko(vzorek);

            Assert.Multiple(() =>
            {
                Assert.That(zpet.MagnetometerRaw, Is.EqualTo(vzorek.MagnetometerRaw));
                Assert.That(zpet.Magnetometer, Is.EqualTo(vzorek.Magnetometer),
                            "kompenzovane pole musi zustat vedle suroveho, ne byt prepsane");
            });
        }

        [Test]
        public void RoundTrip_ZachovaGyroBezBiasuATeplotu()
        {
            // Verze 5 (24. 9. 2026): Gyro − UncompGyro je odhad biasu z filtru VN; bez nej nebylo
            // poznat, jestli drift kurzu 23. 9. byl gyro, nebo filtr.
            var vzorek = Vzorek();
            vzorek.AngularVelocity = new System.Numerics.Vector3(0.01f, -0.02f, 0.03f);
            vzorek.AngularVelocityRaw = new System.Numerics.Vector3(0.011f, -0.019f, 0.047f);
            vzorek.Temperature = 41.25;

            var zpet = Kolecko(vzorek);

            Assert.Multiple(() =>
            {
                Assert.That(zpet.AngularVelocityRaw, Is.EqualTo(vzorek.AngularVelocityRaw));
                Assert.That(zpet.AngularVelocity, Is.EqualTo(vzorek.AngularVelocity), "kompenzovane zustava vedle");
                Assert.That(zpet.Temperature, Is.EqualTo(41.25));
                Assert.That(vzorek.Clone().AngularVelocityRaw, Is.EqualTo(vzorek.AngularVelocityRaw));
                Assert.That(vzorek.Clone().Temperature, Is.EqualTo(41.25));
            });
        }

        [Test]
        public void Verze4_seCteBezGyraBezBiasuATeploty()
        {
            // Starsi zaznam (verze 4): za MagnetometerRaw uz nic neni.
            var vzorek = Vzorek();
            vzorek.MagnetometerRaw = new System.Numerics.Vector3(0.12f, 0.05f, -0.22f);
            vzorek.Verze = 4;
            var ms = new MemoryStream();
            using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
            {
                vzorek.ToData(bw);
            }
            // Ulozena data verze 5 zkratit o pole verze 5 (1 B priznak null + 1 B null) by bylo
            // krehke; misto toho se zapise v4 rucne: ToData zapisuje vzdy nejnovejsi format.
            var v4 = new MemoryStream(ms.ToArray(), 0, (int)ms.Length - 2);
            var zpet = new IMUState { Verze = 4 };
            using (var br = new BinaryReader(v4))
                zpet.FromData(br);

            Assert.That(zpet.MagnetometerRaw, Is.EqualTo(vzorek.MagnetometerRaw));
            Assert.That(zpet.AngularVelocityRaw, Is.Null);
            Assert.That(zpet.Temperature, Is.Null);
        }

        [Test]
        public void BezSurovehoPole_ZustaneNull()
        {
            // T265 a virtualni IMU nekompenzovane pole neposilaji; null je pravdiva odpoved.
            Assert.That(Kolecko(Vzorek()).MagnetometerRaw, Is.Null);
        }

        [Test]
        public void Clone_PreneseSurovePole()
        {
            var vzorek = Vzorek();
            vzorek.MagnetometerRaw = new System.Numerics.Vector3(0.12f, 0.05f, -0.22f);

            Assert.That(vzorek.Clone().MagnetometerRaw, Is.EqualTo(vzorek.MagnetometerRaw),
                        "fuze a historie klonuji stavy - bez tohohle by se pole cestou ztratilo");
        }

        [Test]
        public void Clone_PreneseVerzi6()
        {
            var vzorek = Vzorek();
            vzorek.AccelerationRaw = new System.Numerics.Vector3(0.1f, -0.2f, 10.4f);
            vzorek.VpeStatus = 0x1234;
            var k = vzorek.Clone();
            Assert.That(k.AccelerationRaw, Is.EqualTo(vzorek.AccelerationRaw));
            Assert.That(k.VpeStatus, Is.EqualTo(vzorek.VpeStatus), "pole verze 6 se pri klonovani nesmi ztratit (revize faze 5b)");
        }

        /// <summary>Serializace a zpet - jedno misto pro vsechny round-trip testy.</summary>
        private static IMUState Kolecko(IMUState vzorek)
        {
            var ms = new MemoryStream();
            using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                vzorek.ToData(bw);

            ms.Position = 0;
            var zpet = new IMUState();
            using (var br = new BinaryReader(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                zpet.FromData(br);
            return zpet;
        }

        [Test]
        public void RoundTrip_ZachovaPriznakAbsolutnihoKurzu()
        {
            // Verze 3 (6. 9. 2026): bez tohohle priznaku by se relativni yaw z T265 dostal do fuze
            // jako ABSOLUTNI kurz a vnutil by filtru libovolne otoceny svet.
            var vzorek = Vzorek();
            vzorek.HasAbsoluteHeading = false;

            var ms = new MemoryStream();
            using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                vzorek.ToData(bw);

            ms.Position = 0;
            var zpet = new IMUState();
            using (var br = new BinaryReader(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                zpet.FromData(br);

            Assert.That(zpet.HasAbsoluteHeading, Is.False);
        }

        [Test]
        public void VychoziJeAbsolutniKurz()
            => Assert.That(new IMUState().HasAbsoluteHeading, Is.True,
                           "tak se chovaly vsechny zdroje do 6. 9. 2026; kdo ma yaw relativni, musi to rict");

        [Test]
        public void Clone_PreneseAbsolutnostKurzu()
        {
            var vzorek = Vzorek();
            vzorek.HasAbsoluteHeading = false;

            Assert.That(vzorek.Clone().HasAbsoluteHeading, Is.False,
                        "fuze a historie klonuji stavy - klonovanim by se z relativniho yaw stal absolutni");
        }

        [Test]
        public void RoundTrip_ZachovaJmenoIZbytek()
        {
            var vzorek = Vzorek();

            var ms = new MemoryStream();
            using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                vzorek.ToData(bw);

            ms.Position = 0;
            var zpet = new IMUState();
            using (var br = new BinaryReader(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                zpet.FromData(br);

            Assert.Multiple(() =>
            {
                Assert.That(zpet.Name, Is.EqualTo("VN100 IMU"));
                Assert.That(zpet.TimeStamp, Is.EqualTo(vzorek.TimeStamp));
                Assert.That(zpet.FrameNum, Is.EqualTo(42u));
                Assert.That(zpet.Confidence, Is.EqualTo(0.75));
                Assert.That(zpet.Magnetometer, Is.EqualTo(vzorek.Magnetometer));
                Assert.That(zpet.AngularVelocity, Is.EqualTo(vzorek.AngularVelocity));
            });
        }

        [Test]
        public void PrazdneJmeno_ProjdeRoundTripem()
        {
            var ms = new MemoryStream();
            using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                new IMUState().ToData(bw);   // Name = null

            ms.Position = 0;
            var zpet = new IMUState();
            using (var br = new BinaryReader(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                zpet.FromData(br);

            Assert.That(zpet.Name, Is.Empty, "null jmeno se uklada jako prazdny retezec");
        }

        [Test]
        public void Clone_PreneseJmeno()
        {
            Assert.That(Vzorek().Clone().Name, Is.EqualTo("VN100 IMU"),
                        "fuze a historie klonuji stavy - bez tohohle by se puvodce cestou ztratil");
        }

        [Test]
        public void JeVReplayKatalogu()
        {
            // Katalog mapuje jmeno zpravy na prototyp; bez toho by se zaznam neprehral.
            var katalog = MessageCatalog.RecordDefaults();
            Assert.That(katalog.Contains(nameof(IMUState)), Is.True);
            Assert.That(katalog.ToPrototypeMap()[nameof(IMUState)], Is.InstanceOf<IMUState>());
        }
    }
}
