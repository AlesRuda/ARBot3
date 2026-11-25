using System;
using System.Collections.Generic;
using System.Numerics;
using ARBot.Common.Common;
using ARBot.Common.Models;
using ARBot.HAL.Devices.AHRS;

namespace ARBot.HAL.Tests
{
    /// <summary>
    /// Syntetický round-trip test dekódování binárního paketu VN-100 (bez UARTu/HW).
    /// Ověřuje délku payloadu, extrakci polí a převod VN Ypr (azimut) → ENU/matematická
    /// orientace v Rotation, plus YprU → OrientationUncertainty.
    /// </summary>
    [TestFixture]
    public class VN100IMUBinaryTest
    {
        private sealed class ZapisUart : IUart
        {
            public readonly System.Collections.Concurrent.ConcurrentQueue<string> Written = new System.Collections.Concurrent.ConcurrentQueue<string>();
            public bool IsOpen => true;
            public int ReadTimeout { get; set; }
            public string ReadLine() { System.Threading.Thread.Sleep(5); return null; }
            public byte[] Read(int count) { System.Threading.Thread.Sleep(5); return Array.Empty<byte>(); }
            public int Read(byte[] buffer, int offset, int count) { System.Threading.Thread.Sleep(5); return 0; }
            public System.Threading.Tasks.Task<byte[]> ReadAsync(int count) => System.Threading.Tasks.Task.FromResult(Array.Empty<byte>());
            public string ReadAll() => null;
            public System.Threading.Tasks.Task<string> ReadLineAsync() => System.Threading.Tasks.Task.FromResult<string>(null);
            public void Write(byte[] buffer) { }
            public void WriteLine(string txt) => Written.Enqueue(txt);
            public void CancelRead() { }
        }

        [Test]
        public void Registr50_NulujeKonfiguraceIVzdyPredVnwnv()
        {
            // Registr 50 (vnvelaid=) je v RAM a prezije pad procesu: nuluje se pri kazdem
            // Configure() a pred VNWNV bezpodminecne (revize faze 5b, 25. 11. 2026).
            var u = new ZapisUart();
            var vn = new VN100IMUBinary(u);
            try
            {
                Assert.That(u.Written, Has.Some.StartsWith("$VNWRG,50,0.000,0.000,0.000*"));
                while (u.Written.TryDequeue(out _)) { }
                vn.SendCommand("VNWNV", TimeSpan.Zero);
                var l = u.Written.ToArray();
                int nula = Array.FindIndex(l, x => x.StartsWith("$VNWRG,50,0.000,0.000,0.000*"));
                int wnv = Array.FindIndex(l, x => x.StartsWith("$VNWNV"));
                Assert.That(nula, Is.GreaterThanOrEqualTo(0));
                Assert.That(wnv, Is.GreaterThan(nula));
            }
            finally { vn.Stop(); }
        }

        // groups: Imu (bit2 = 4) + Attitude (bit4 = 16) = 20
        private const byte Groups = 4 | 16;

        private static ushort[] Masks()
        {
            var m = new ushort[6];
            m[2] = 256 | 512 | 1024;   // Imu: Mag | Accel | Gyro
            m[4] = 2 | 256 | 512;      // Attitude: Ypr | YprU | YprRate
            return m;
        }

        private static byte[] Payload(Vector3 mag, Vector3 acc, Vector3 gyro,
                                      Vector3 yprDeg, Vector3 ypru, Vector3 yprRate)
        {
            var b = new List<byte>();
            void F(float f) => b.AddRange(BitConverter.GetBytes(f));
            void V(Vector3 v) { F(v.X); F(v.Y); F(v.Z); }
            // pořadí: Imu(Mag,Accel,Gyro) pak Attitude(Ypr,YprU,YprRate)
            V(mag); V(acc); V(gyro);
            V(yprDeg); V(ypru); V(yprRate);
            return b.ToArray();
        }

        [Test]
        public void PayloadLength_MatchesConfiguredFields()
        {
            // Mag+Accel+Gyro = 3×12, Ypr+YprU+YprRate = 3×12
            Assert.That(VN100IMUBinary.PayloadLength(Groups, Masks()), Is.EqualTo(3 * 12 + 3 * 12));
        }

        [Test]
        public void DecodePacket_ExtractsFieldsAndConvertsYawToEnu()
        {
            var mag = new Vector3(1, 2, 3);
            var acc = new Vector3(4, 5, 6);
            var gyro = new Vector3(7, 8, 9);
            var yprDeg = new Vector3(0, 5, -3);   // yaw=0 (sever), pitch=5°, roll=-3°
            var ypru = new Vector3(10, 20, 30);   // stupně (1σ)

            var payload = Payload(mag, acc, gyro, yprDeg, ypru, Vector3.Zero);
            var s = VN100IMUBinary.DecodePacket(Groups, Masks(), payload);

            // VN výstup FRD → projektové FLU: negace Y a Z
            Assert.That(s, Is.Not.Null);
            Assert.That(s.Magnetometer, Is.EqualTo(new Vector3(mag.X, -mag.Y, -mag.Z)));
            Assert.That(s.Acceleration, Is.EqualTo(new Vector3(acc.X, -acc.Y, -acc.Z)));
            Assert.That(s.AngularVelocity, Is.EqualTo(new Vector3(gyro.X, -gyro.Y, -gyro.Z)));

            // yaw azimut 0 (sever) → matematická orientace π/2 (sever); pitch/roll zpět round-tripem
            var y = s.YPR();
            Assert.That(y.Yaw, Is.EqualTo(Math.PI / 2).Within(1e-3));
            Assert.That(y.Pitch, Is.EqualTo(Conversions.Deg2Rad(5)).Within(1e-3));
            Assert.That(y.Roll, Is.EqualTo(Conversions.Deg2Rad(-3)).Within(1e-3));

            // YprU (stupně) → radiány
            Assert.That(s.OrientationUncertainty, Is.Not.Null);
            var u = s.OrientationUncertainty.Value;
            Assert.That(u.X, Is.EqualTo(Conversions.Deg2Rad(10)).Within(1e-6));
            Assert.That(u.Y, Is.EqualTo(Conversions.Deg2Rad(20)).Within(1e-6));
            Assert.That(u.Z, Is.EqualTo(Conversions.Deg2Rad(30)).Within(1e-6));
        }

        // --- Nekompenzovane pole (UncompMag) pro kalibraci magnetometru --------------------
        // Viz doc/plan-vn100-kalibrace.md.

        /// <summary>
        /// Masky vcetne <c>UncompMag</c>. ⚠️ <c>UncompMag</c> je <b>bit 1 (hodnota 2)</b>, tedy
        /// v payloadu lezi PRED <c>Mag</c> (256), <c>Accel</c> (512) a <c>Gyro</c> (1024) —
        /// pole se radi podle bitu, ne podle poradi, v jakem je clovek napsal do konfigurace.
        /// </summary>
        private static ushort[] MasksSUncompMag()
        {
            var m = new ushort[6];
            m[2] = 2 | 256 | 512 | 1024;   // Imu: UncompMag | Mag | Accel | Gyro
            m[4] = 2 | 256 | 512;          // Attitude: Ypr | YprU | YprRate
            return m;
        }

        [Test]
        public void PayloadLength_SUncompMag_JeODvanactVetsi()
        {
            Assert.That(VN100IMUBinary.PayloadLength(Groups, MasksSUncompMag()),
                        Is.EqualTo(4 * 12 + 3 * 12),
                        "kdyby FieldSize UncompMag neznal, vratilo by -1 a paket by se zahazoval");
        }

        [Test]
        public void DecodePacket_SUncompMag_NEPROHODI_SuroveAKompenzovanePole()
        {
            // ⚠️ TOHLE je ten podstatny test. UncompMag lezi v payloadu PRED Mag, takze zamena
            // by tise prohodila surove pole s kompenzovanym — a prolozeni kalibrace by pak
            // pracovalo nad uz zkompenzovanymi daty, tedy delalo "korekci korekce". Vypadalo by
            // to verohodne a bylo by to spatne.
            var magRaw = new Vector3(0.12f, 0.05f, -0.22f);
            var mag = new Vector3(1, 2, 3);
            var acc = new Vector3(4, 5, 6);
            var gyro = new Vector3(7, 8, 9);

            var b = new List<byte>();
            void F(float f) => b.AddRange(BitConverter.GetBytes(f));
            void V(Vector3 v) { F(v.X); F(v.Y); F(v.Z); }
            // Poradi podle BITU: UncompMag(2), Mag(256), Accel(512), Gyro(1024), pak Attitude.
            V(magRaw); V(mag); V(acc); V(gyro);
            V(new Vector3(0, 5, -3)); V(new Vector3(10, 20, 30)); V(Vector3.Zero);

            var s = VN100IMUBinary.DecodePacket(Groups, MasksSUncompMag(), b.ToArray());

            Assert.That(s, Is.Not.Null);
            Assert.Multiple(() =>
            {
                // Oboji prochazi TYMZ prevodem FRD -> FLU: reference frame rotation (reg 26)
                // plati na kompenzovane i nekompenzovane pole.
                Assert.That(s.MagnetometerRaw,
                            Is.EqualTo(new Vector3(magRaw.X, -magRaw.Y, -magRaw.Z)));
                Assert.That(s.Magnetometer, Is.EqualTo(new Vector3(mag.X, -mag.Y, -mag.Z)));
                Assert.That(s.Acceleration, Is.EqualTo(new Vector3(acc.X, -acc.Y, -acc.Z)));
                Assert.That(s.AngularVelocity, Is.EqualTo(new Vector3(gyro.X, -gyro.Y, -gyro.Z)));
            });
        }

        [Test]
        public void DecodePacket_BezUncompMag_ZustaneSurovePoleNull()
        {
            // Starsi konfigurace (a T265 nebo virtualni IMU) surove pole neposilaji.
            var payload = Payload(new Vector3(1, 2, 3), new Vector3(4, 5, 6), new Vector3(7, 8, 9),
                                  new Vector3(0, 5, -3), new Vector3(10, 20, 30), Vector3.Zero);

            var s = VN100IMUBinary.DecodePacket(Groups, Masks(), payload);

            Assert.That(s.MagnetometerRaw, Is.Null);
            Assert.That(s.Magnetometer, Is.Not.Null, "kompenzovane pole tam ale byt musi");
        }

        // --- Gyro bez biasu z filtru a teplota (24. 9. 2026) ---------------------------------

        /// <summary>
        /// Dnesni konfigurace driveru. Poradi v payloadu je podle BITU: UncompMag (2),
        /// UncompGyro (8), Temp (16), Mag (256), Accel (512), Gyro (1024); Attitude Ypr (2), YprU (256).
        /// </summary>
        private static ushort[] MasksDnes()
        {
            var m = new ushort[6];
            m[2] = 2 | 8 | 16 | 256 | 512 | 1024;
            m[4] = 2 | 256;
            return m;
        }

        private static ushort[] MasksV6()
        {
            var m = new ushort[6];
            m[2] = 4 | 8 | 16 | 256 | 512 | 1024;   // UncompAccel, UncompGyro, Temp, Mag, Accel, Gyro
            m[4] = 1 | 2 | 256;                     // VpeStatus, Ypr, YprU
            return m;
        }

        [Test]
        public void PayloadLength_V6_98BajtuPaketu()
        {
            // vnout=v6 (faze 5): misto UncompMag (12 B) UncompAccel (12 B) a VpeStatus (2 B); paket 98 B.
            Assert.That(VN100IMUBinary.PayloadLength(Groups, MasksV6()), Is.EqualTo(64 + 26));
        }

        [Test]
        public void DecodePacket_V6_NEPROHODI_SuroveAKompenzovaneZrychleni_AStavVpe()
        {
            var accRaw = new Vector3(0.3f, -0.2f, -10.4f);
            var gyroRaw = new Vector3(0.011f, 0.022f, 0.047f);
            var mag = new Vector3(1, 2, 3);
            var acc = new Vector3(4, 5, 6);
            var gyro = new Vector3(0.01f, 0.02f, 0.03f);

            var b = new List<byte>();
            void F(float f) => b.AddRange(BitConverter.GetBytes(f));
            void V(Vector3 v) { F(v.X); F(v.Y); F(v.Z); }
            V(accRaw); V(gyroRaw); F(38.5f); V(mag); V(acc); V(gyro);
            b.AddRange(BitConverter.GetBytes((ushort)0x1234));
            V(new Vector3(0, 5, -3)); V(new Vector3(10, 20, 30));

            var s = VN100IMUBinary.DecodePacket(Groups, MasksV6(), b.ToArray());

            Assert.That(s, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(s.AccelerationRaw, Is.EqualTo(new Vector3(accRaw.X, -accRaw.Y, -accRaw.Z)));
                Assert.That(s.Acceleration, Is.EqualTo(new Vector3(acc.X, -acc.Y, -acc.Z)));
                Assert.That(s.VpeStatus, Is.EqualTo((ushort)0x1234));
                Assert.That(s.MagnetometerRaw, Is.Null, "v6 UncompMag neposila");
                Assert.That(s.OrientationUncertainty.Value.X, Is.EqualTo(Conversions.Deg2Rad(10)).Within(1e-6));
            });
        }

        [Test]
        public void PayloadLength_Dnes_96BajtuPaketu()
        {
            // 5 vektoru × 12 + teplota 4 = 64; Ypr + YprU = 24. Paket = 8 B rezie + 88 = 96 B,
            // tedy 9 600 B/s pri 100 Hz na lince 115 200 Bd (~11 520 B/s): 83 %.
            Assert.That(VN100IMUBinary.PayloadLength(Groups, MasksDnes()), Is.EqualTo(64 + 24));
        }

        [Test]
        public void DecodePacket_UncompGyroATeplota_NEPROHODI_Gyro()
        {
            var magRaw = new Vector3(0.12f, 0.05f, -0.22f);
            var gyroRaw = new Vector3(0.011f, 0.022f, 0.047f);
            var mag = new Vector3(1, 2, 3);
            var acc = new Vector3(4, 5, 6);
            var gyro = new Vector3(0.01f, 0.02f, 0.03f);

            var b = new List<byte>();
            void F(float f) => b.AddRange(BitConverter.GetBytes(f));
            void V(Vector3 v) { F(v.X); F(v.Y); F(v.Z); }
            V(magRaw); V(gyroRaw); F(38.5f); V(mag); V(acc); V(gyro);
            V(new Vector3(0, 5, -3)); V(new Vector3(10, 20, 30));

            var s = VN100IMUBinary.DecodePacket(Groups, MasksDnes(), b.ToArray());

            Assert.That(s, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(s.AngularVelocityRaw, Is.EqualTo(new Vector3(gyroRaw.X, -gyroRaw.Y, -gyroRaw.Z)));
                Assert.That(s.AngularVelocity, Is.EqualTo(new Vector3(gyro.X, -gyro.Y, -gyro.Z)));
                Assert.That(s.Temperature, Is.EqualTo(38.5).Within(1e-6));
                Assert.That(s.MagnetometerRaw, Is.EqualTo(new Vector3(magRaw.X, -magRaw.Y, -magRaw.Z)));
                Assert.That(s.Magnetometer, Is.EqualTo(new Vector3(mag.X, -mag.Y, -mag.Z)));
                Assert.That(s.OrientationUncertainty.Value.X, Is.EqualTo(Conversions.Deg2Rad(10)).Within(1e-6));
            });
        }

        [Test]
        public void DecodePacket_NoOrientation_ReturnsNull()
        {
            // jen Imu skupina, žádná orientace (Ypr)
            var m = new ushort[6];
            m[2] = 512;   // jen Accel
            var payload = new byte[12];
            Assert.That(VN100IMUBinary.DecodePacket(4, m, payload), Is.Null);
        }
    }
}
