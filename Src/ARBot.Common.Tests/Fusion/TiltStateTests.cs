using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using ARBot.Common.Common;
using ARBot.Common.Devices;
using ARBot.Common.Diagnostics;
using ARBot.Common.Fusion;
using ARBot.Common.Logs;
using ARBot.Common.Models;
using ARBot.Common.Runtime;
using MathNet.Numerics.LinearAlgebra;
using NUnit.Framework;

namespace ARBot.Common.Tests.Fusion
{
    /// <summary>
    /// Faze 5 (doc/plan-ekf-faze5-naklony.md, tema lok-ekf-pitch-roll-stav): geometrie svislice a kurzu
    /// z pole, svislice z akcelerometru (brana proti mediánu prumeru, odecteni dynamiky z kol), naklon
    /// jako stav EKF (kinematika, konvergence z akcelerometru), implicitni kurz z pole, mapper (vychozi
    /// proud beze zmeny), RobotStateMsg verze 4, mapovani klicu a hlidac svislice VPE.
    /// </summary>
    [TestFixture]
    public class TiltStateTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 11, 25, 12, 0, 0);
        private const double G = 10.5;                 // |a| VN100 je o ~7 % nad g, na brane nezalezi
        private static double D(double deg) => deg * Math.PI / 180;

        // Vektor sveta (ENU) v tele FLU pri kurzu th (matematicky), pitch p (nos nahoru) a roll r (pravy bok dolu).
        private static Vector3 Body(double wx, double wy, double wz, double th, double p, double r)
        {
            var f = (X: Math.Cos(th) * Math.Cos(p), Y: Math.Sin(th) * Math.Cos(p), Z: Math.Sin(p));
            var l0 = (X: -Math.Sin(th), Y: Math.Cos(th), Z: 0.0);
            var u0 = (X: -Math.Sin(p) * Math.Cos(th), Y: -Math.Sin(p) * Math.Sin(th), Z: Math.Cos(p));
            var l = (X: Math.Cos(r) * l0.X + Math.Sin(r) * u0.X, Y: Math.Cos(r) * l0.Y + Math.Sin(r) * u0.Y, Z: Math.Cos(r) * l0.Z + Math.Sin(r) * u0.Z);
            var u = (X: -Math.Sin(r) * l0.X + Math.Cos(r) * u0.X, Y: -Math.Sin(r) * l0.Y + Math.Cos(r) * u0.Y, Z: -Math.Sin(r) * l0.Z + Math.Cos(r) * u0.Z);
            return new Vector3((float)(wx * f.X + wy * f.Y + wz * f.Z), (float)(wx * l.X + wy * l.Y + wz * l.Z), (float)(wx * u.X + wy * u.Y + wz * u.Z));
        }

        // Pole v Praze: |B| 0,4896 G, sklon 66°, deklinace dec (magneticky sever o dec na vychod).
        private static Vector3 Pole(double th, double p, double r, double dec = 0)
        {
            double bh = 0.4896 * Math.Cos(D(66)), bv = 0.4896 * Math.Sin(D(66));
            return Body(bh * Math.Sin(dec), bh * Math.Cos(dec), -bv, th, p, r);
        }

        private static Vector3 Tize(double th, double p, double r) => Body(0, 0, G, th, p, r);

        [Test]
        public void Svislice_ZPitchRoll_SediSKonvenciTela()
        {
            var u = TiltMath.Up(D(5), D(-3));
            var b = Body(0, 0, 1, D(40), D(5), D(-3));
            Assert.Multiple(() =>
            {
                Assert.That(u.X, Is.EqualTo(b.X).Within(1e-6));
                Assert.That(u.Y, Is.EqualTo(b.Y).Within(1e-6));
                Assert.That(u.Z, Is.EqualTo(b.Z).Within(1e-6));
                var (p, r) = TiltMath.FromUp(u.X, u.Y, u.Z);
                Assert.That(p, Is.EqualTo(D(5)).Within(1e-12));
                Assert.That(r, Is.EqualTo(D(-3)).Within(1e-12));
            });
        }

        [TestCase(0.0, 0.0, 0.0)]
        [TestCase(30.0, 5.0, -3.0)]
        [TestCase(-120.0, -8.0, 10.0)]
        [TestCase(179.0, 2.0, 2.0)]
        public void KurzZPole_SeSpravnouSvisliciVratiKurz(double thDeg, double pDeg, double rDeg)
        {
            double dec = D(3.42);
            var m = Pole(D(thDeg), D(pDeg), D(rDeg), dec);
            double th = TiltMath.FieldHeading(m.X, m.Y, m.Z, D(pDeg), D(rDeg), dec);
            Assert.That(TiltMath.Wrap(th - D(thDeg)), Is.EqualTo(0).Within(1e-5));
        }

        [Test]
        public void KurzZPole_ChybaSvislice_JdeDoKurzuXTanSklonu()
        {
            // Kurz na sever (90°), svislice chybne naklonena o 3° na vychod (pravy bok dolu = +roll):
            // chyba kurzu ~ tan(66°) · 3° = 6,7°.
            var m = Pole(D(90), 0, 0);
            double th = TiltMath.FieldHeading(m.X, m.Y, m.Z, 0, D(3), 0);
            Assert.That(Math.Abs(TiltMath.Wrap(th - D(90))), Is.EqualTo(Math.Tan(D(66)) * D(3)).Within(D(0.3)));
        }

        [Test]
        public void SvisliceZAkcelerometru_VibraceBranuNezavrou()
        {
            // Brana porovnava |prumer za okno| s mediánem TEHOZ prumeru (ne okamzitych |f|, ktere vibrace
            // nafouknou o ~2 % a brana pak za jizdy pustila jen 11 % oken).
            var w = new AccelTiltWindow();
            var rnd = new Random(3);
            int platne = 0, n = 0;
            double sp = 0, sr = 0;
            for (int i = 0; i < 9000; i++)
            {
                var t = T0.AddSeconds(i * 0.01);
                w.AddWheels(t, 0);
                var f = Tize(0, D(4), D(-2)) + new Vector3((float)Gauss(rnd), (float)Gauss(rnd), (float)Gauss(rnd));
                var s = w.Add(t, f, Vector3.Zero);
                if (i > 6500) { n++; if (s.Valid) { platne++; sp += s.Pitch; sr += s.Roll; } }
            }
            Assert.That(platne / (double)n, Is.GreaterThan(0.7));
            Assert.That(sp / platne, Is.EqualTo(D(4)).Within(D(0.3)));
            Assert.That(sr / platne, Is.EqualTo(D(-2)).Within(D(0.3)));
        }

        [Test]
        public void SvisliceZAkcelerometru_DostrednaZrychleniOdectZKol()
        {
            // Leva zatacka 1,5 m/s a 0,5 rad/s: dostredive zrychleni 0,75 m/s² na +Y. Bez odecteni by se
            // svislice naklonila o ~4°, s odectenim zustane rovne.
            Run(true, out double rS);
            Run(false, out double rB);
            Assert.That(Math.Abs(rS), Is.LessThan(D(0.3)));
            Assert.That(Math.Abs(rB), Is.GreaterThan(D(3)));

            static void Run(bool comp, out double roll)
            {
                var w = new AccelTiltWindow(relGate: 0.5, compensateDynamics: comp);
                for (int i = 0; i < 7000; i++)
                {
                    var t = T0.AddSeconds(i * 0.01);
                    w.AddWheels(t, 1.5);
                    var f = Tize(0, 0, 0) + new Vector3(0, 0.75f, 0);
                    w.Add(t, f, new Vector3(0, 0, 0.5f));
                }
                roll = w.Last.Roll;
            }
        }

        private static FusionConfig TiltCfg() => new FusionConfig { TiltState = true };

        [Test]
        public void Rozlozeni_NaklonJdeZaChyboveStavy()
        {
            var l = StateLayout.From(new FusionConfig { CompassBiasState = true, TiltState = true });
            Assert.Multiple(() =>
            {
                Assert.That(l.CompassBias, Is.EqualTo(EKFModel.N));
                Assert.That(l.TiltPitch, Is.EqualTo(EKFModel.N + 1));
                Assert.That(l.GyroBiasY, Is.EqualTo(EKFModel.N + 6));
                Assert.That(l.Dim, Is.EqualTo(EKFModel.N + 7));
                Assert.That(l.ErrorStates().Select(e => e.Name), Is.EqualTo(new[] { StateLayout.CompassBiasName, StateLayout.GyroBiasXName, StateLayout.GyroBiasYName }));
                Assert.That(StateLayout.From(new FusionConfig()).HasTilt, Is.False);
            });
        }

        [Test]
        public void Naklon_KonvergujeZAkcelerometru()
        {
            var m = new EKFModel(TiltCfg());
            var L = m.Layout;
            for (int i = 0; i < 300; i++)
            {
                m.Predict(0.01);
                m.Update(new GyroRateMeasurement(L, 0, 0, 0, 0.02, 0.01, T0));
                if (i % 10 == 0) m.Update(new TiltMeasurement(L, D(5), D(-3), D(1), T0));
            }
            var s = m.Current(T0);
            Assert.Multiple(() =>
            {
                Assert.That(s.Pitch, Is.EqualTo(D(5)).Within(D(0.2)));
                Assert.That(s.Roll, Is.EqualTo(D(-3)).Within(D(0.2)));
                Assert.That(s.TiltSource, Is.EqualTo(TiltSource.Fusion));
                Assert.That(s.PitchStd, Is.LessThan(D(1)));
            });
        }

        [Test]
        public void Naklon_KinematikaZGyra()
        {
            // Nos nahoru rychlosti 0,1 rad/s: gyro y (osa vlevo) meri −0,1 rad/s. Za 1 s bez akcelerometru
            // pitch +0,1 rad.
            var m = new EKFModel(TiltCfg());
            var L = m.Layout;
            for (int i = 0; i < 100; i++)
            {
                m.Predict(0.01);
                m.Update(new GyroRateMeasurement(L, 0, -0.1, 0, 0.002, 0.01, T0));
            }
            Assert.That(m.Current(T0).Pitch, Is.EqualTo(0.1).Within(0.01));
        }

        [Test]
        public void KurzZPole_ImplicitniMereni_StahneKurzINaklon()
        {
            // Skutecnost: kurz 30°, pitch 5°, roll −3°. Stav zacina s kurzem 0 a bez naklonu. Linearizace
            // merenia je schvalne o 8° vedle - implicitni tvar ji vyrusi, rozhoduje naklon ve stavu.
            var cfg = TiltCfg();
            var m = new EKFModel(cfg);
            var L = m.Layout;
            var pole = Pole(D(30), D(5), D(-3), cfg.FieldHeadingOffsetRad);
            for (int i = 0; i < 2000; i++)
            {
                m.Predict(0.01);
                m.Update(new GyroRateMeasurement(L, 0, 0, 0, 0.02, 0.01, T0));
                if (i % 10 == 0) m.Update(new TiltMeasurement(L, D(5), D(-3), D(1), T0));
                if (i % 100 == 50)
                    m.Update(new FieldHeadingMeasurement(L, pole.X, pole.Y, pole.Z, D(13), D(-3), cfg.FieldHeadingOffsetRad, D(2), T0));
            }
            var s = m.Current(T0);
            Assert.That(TiltMath.Wrap(s.Theta - D(30)), Is.EqualTo(0).Within(D(0.5)));
            Assert.That(s.Pitch, Is.EqualTo(D(5)).Within(D(0.3)));
        }

        [Test]
        public void KurzZPole_JakobianNaklonuSediSDiferenci()
        {
            var L = StateLayout.From(TiltCfg());
            var pole = Pole(D(170), D(2), D(4));
            var meas = new FieldHeadingMeasurement(L, pole.X, pole.Y, pole.Z, 0, 0, 0, D(1), T0);
            var x = MathNet.Numerics.LinearAlgebra.Vector<double>.Build.Dense(L.Dim);
            x[EKFModel.ITh] = D(170); x[L.TiltPitch] = D(2); x[L.TiltRoll] = D(4);
            var H = meas.Jacobian(x);
            double e = 1e-6;
            var xp = x.Clone(); xp[L.TiltRoll] += e;
            var xm = x.Clone(); xm[L.TiltRoll] -= e;
            double num = TiltMath.Wrap(meas.Predict(xp)[0] - meas.Predict(xm)[0]) / (2 * e);
            Assert.That(H[0, L.TiltRoll], Is.EqualTo(num).Within(1e-3));
            Assert.That(Math.Abs(H[0, L.TiltRoll]), Is.LessThan(5), "zabalena diference u kurzu ~180° (bez ni 31 414)");
        }

        private static IMUState Imu(DateTime t, double th, double p, double r, double yawVn, double pVn, double rVn, Vector3 w = default, double polex = 1)
            => new IMUState(new YawPitchRoll((float)yawVn, (float)pVn, (float)rVn).ToQuaternion(YawPitchRoll.Euler.zxy))
            {
                TimeStamp = t,
                Acceleration = Tize(th, p, r),
                AngularVelocity = w,
                Magnetometer = Pole(th, p, r, D(3.42)) * (float)polex,
            };

        [Test]
        public void Mapper_VychoziKonfigurace_ProudBezeZmeny()
        {
            var mp = new DefaultMeasurementMapper(new FusionConfig());
            var src = new List<string>();
            for (int i = 0; i < 300; i++)
                src.AddRange(mp.ToMeasurements(Imu(T0.AddSeconds(i * 0.01), 0.5, 0, 0, 0.5, 0, 0)).Select(x => x.Source));
            Assert.That(src.Distinct().OrderBy(x => x), Is.EqualTo(new[] { "IMU/gyro", "IMU/heading" }));
            Assert.That(src.Count(x => x == "IMU/heading"), Is.EqualTo(3), "1 Hz jako dosud");
        }

        [Test]
        public void Mapper_SNaklonemAKurzemZPole()
        {
            var cfg = new FusionConfig { TiltState = true, CompassHeadingSource = ImuHeadingSource.Field };
            var mp = new DefaultMeasurementMapper(cfg);
            var vse = new List<IMeasurement>();
            for (int i = 0; i < 9000; i++)
            {
                var t = T0.AddSeconds(i * 0.01);
                vse.AddRange(mp.ToMeasurements(new MotorStateBase { TimeStamp = t }));
                vse.AddRange(mp.ToMeasurements(Imu(t, D(30), D(4), 0, D(80), 0, 0)));
            }
            var posledni = vse.Where(x => x.TimeStamp > T0.AddSeconds(70)).ToList();
            Assert.Multiple(() =>
            {
                Assert.That(posledni.Any(x => x.Source == "IMU/heading"), Is.False, "zdroj kurzu je jen jeden");
                Assert.That(posledni.Count(x => x.Source == "IMU/fieldheading"), Is.InRange(18, 21));
                Assert.That(posledni.Count(x => x.Source == "IMU/tilt"), Is.InRange(180, 201));
                Assert.That(posledni.Where(x => x.Source == "IMU/gyro").All(x => x is GyroRateMeasurement), Is.True);
                var fh = posledni.OfType<FieldHeadingMeasurement>().Last();
                Assert.That(TiltMath.Wrap(fh.Value[0] - D(30)), Is.EqualTo(0).Within(D(1)), "kurz z pole, ne VN yaw 80°");
            });
        }

        [Test]
        public void Mapper_KurzZPole_ZneplatnenaKalibrace_NicNevyda()
        {
            var cfg = new FusionConfig { CompassHeadingSource = ImuHeadingSource.Field };
            var mp = new DefaultMeasurementMapper(cfg);
            var vse = new List<IMeasurement>();
            for (int i = 0; i < 6000; i++)
            {
                var t = T0.AddSeconds(i * 0.01);
                vse.AddRange(mp.ToMeasurements(new MotorStateBase { TimeStamp = t }));
                vse.AddRange(mp.ToMeasurements(Imu(t, D(30), 0, 0, D(30), 0, 0, polex: 1.3)));
            }
            Assert.That(vse.Any(x => x.Source == "IMU/fieldheading" || x.Source == "IMU/heading"), Is.False);
        }

        // --- revize faze 5b (25. 11. 2026) ---

        private sealed class PruhlednyModel : EKFModel
        {
            public PruhlednyModel(FusionConfig c) : base(c) { }
            public MathNet.Numerics.LinearAlgebra.Vector<double> Krok(MathNet.Numerics.LinearAlgebra.Vector<double> x, double dt) => PredictState(x, dt);
            public Matrix<double> F(MathNet.Numerics.LinearAlgebra.Vector<double> x, double dt) => JacobianF(x, dt);
        }

        [Test]
        public void Naklon_KinematikaNaBoku_NedivergujeVRollu()
        {
            // Telesovy tvar: p' = -w_y cos r + w_z sin r. Puvodni tvar s psi' ~ x[IW] dal pri r 85°
            // a w_y 0,2 rad/s p' = -2,3 rad/s misto -0,017.
            var m = new PruhlednyModel(TiltCfg());
            var L = m.Layout;
            var x = MathNet.Numerics.LinearAlgebra.Vector<double>.Build.Dense(L.Dim);
            x[L.TiltRoll] = D(85); x[L.TiltRateY] = 0.2;
            var n = m.Krok(x, 0.01);
            Assert.That(n[L.TiltPitch] / 0.01, Is.EqualTo(-0.2 * Math.Cos(D(85))).Within(1e-6));
        }

        [TestCase(30.0, -20.0)]
        [TestCase(-30.0, 25.0)]
        public void Naklon_JakobianSediSDiferenci(double pDeg, double rDeg)
        {
            var m = new PruhlednyModel(TiltCfg());
            var L = m.Layout;
            var x = MathNet.Numerics.LinearAlgebra.Vector<double>.Build.Dense(L.Dim);
            x[EKFModel.IW] = 0.4; x[L.TiltPitch] = D(pDeg); x[L.TiltRoll] = D(rDeg);
            x[L.TiltRateX] = 0.15; x[L.TiltRateY] = -0.25;
            const double dt = 0.01, e = 1e-6;
            var F = m.F(x, dt);
            foreach (int radek in new[] { L.TiltPitch, L.TiltRoll })
                foreach (int sl in new[] { L.TiltPitch, L.TiltRoll, L.TiltRateX, L.TiltRateY })
                {
                    var xp = x.Clone(); xp[sl] += e;
                    var xm = x.Clone(); xm[sl] -= e;
                    double num = (m.Krok(xp, dt)[radek] - m.Krok(xm, dt)[radek]) / (2 * e);
                    Assert.That(F[radek, sl], Is.EqualTo(num).Within(1e-7), $"F[{radek},{sl}]");
                }
        }

        [Test]
        public void KurzZPole_VZatacce_KorekceZpozdeniPrumeru()
        {
            // Otaceni 0,3 rad/s: prumer pole za 0,5 s dava kurz ve stredu okna (o ω·W/2 = 4,3° pozadu),
            // s PhaseLag z gyra sedi na kurz v case posledniho vzorku.
            var w = new FieldWindow(0.5, 0, 0.1, 0.03, D(5));
            double om = 0.3, th = 0;
            for (int i = 0; i <= 300; i++)
            {
                th = om * i * 0.01;
                w.Add(T0.AddSeconds(i * 0.01), Pole(th, 0, 0, D(3.42)), om);
            }
            var (mx, my, mz) = w.Mean;
            double bez = TiltMath.FieldHeading(mx, my, mz, 0, 0, D(3.42));
            Assert.That(TiltMath.Wrap(th - bez), Is.EqualTo(om * 0.25).Within(D(0.3)), "bez korekce zaostava o ω·W/2");
            Assert.That(TiltMath.Wrap(bez + w.PhaseLag - th), Is.EqualTo(0).Within(D(0.1)));
        }

        [Test]
        public void Mapper_KurzZPole_VZatacceNezaostava()
        {
            var cfg = new FusionConfig { CompassHeadingSource = ImuHeadingSource.Field };
            var mp = new DefaultMeasurementMapper(cfg);
            var vse = new List<IMeasurement>();
            const double om = 0.3;
            for (int i = 0; i < 9000; i++)
            {
                var t = T0.AddSeconds(i * 0.01);
                double th = om * i * 0.01;
                vse.AddRange(mp.ToMeasurements(new MotorStateBase { TimeStamp = t }));
                vse.AddRange(mp.ToMeasurements(Imu(t, th, 0, 0, th, 0, 0, new Vector3(0, 0, (float)om))));
            }
            var fh = vse.OfType<FieldHeadingMeasurement>().Where(x => x.TimeStamp > T0.AddSeconds(70)).ToList();
            Assert.That(fh.Count, Is.GreaterThan(10));
            foreach (var m in fh)
                Assert.That(TiltMath.Wrap(m.Value[0] - om * (m.TimeStamp - T0).TotalSeconds), Is.EqualTo(0).Within(D(0.3)));
        }

        [Test]
        public void SvisliceZAkcelerometru_VzorekNaN_OknoNeotravi()
        {
            var w = new AccelTiltWindow();
            for (int i = 0; i < 7000; i++)
            {
                var t = T0.AddSeconds(i * 0.01);
                w.AddWheels(t, 0);
                var f = i == 6500 ? new Vector3(float.NaN, 0, 0) : Tize(0, D(4), D(-2));
                var wz = i == 6600 ? new Vector3(0, 0, float.NaN) : Vector3.Zero;
                w.Add(t, f, wz);
            }
            Assert.That(w.Last.Valid, Is.True, "NaN se do okna nezaradi");
            Assert.That(w.Last.Pitch, Is.EqualTo(D(4)).Within(D(0.1)));

            var pole = new FieldWindow(0.5, 0, 0.1, 0.03, D(5));
            for (int i = 0; i < 100; i++)
                pole.Add(T0.AddSeconds(i * 0.01), i == 50 ? new Vector3(0, float.NaN, 0) : Pole(0, 0, 0), 0);
            Assert.That(double.IsFinite(pole.Mean.X), Is.True);
        }

        [Test]
        public void SvisliceZAkcelerometru_TizeDolu_SeOdmitne()
        {
            // Konvence VirtualImu: f = (0, 0, -g). Bez brany vysel roll 180° a kurz z pole zrcadlove.
            var w = new AccelTiltWindow();
            for (int i = 0; i < 7000; i++)
            {
                var t = T0.AddSeconds(i * 0.01);
                w.AddWheels(t, 0);
                w.Add(t, new Vector3(0, 0, (float)-G), Vector3.Zero);
            }
            Assert.That(w.Last.Valid, Is.False);
            Assert.That(w.Last.Reason, Does.Contain("60"));

            var cfg = new FusionConfig { CompassHeadingSource = ImuHeadingSource.Field, TiltState = true };
            var mp = new DefaultMeasurementMapper(cfg);
            var vse = new List<IMeasurement>();
            for (int i = 0; i < 7000; i++)
            {
                var t = T0.AddSeconds(i * 0.01);
                vse.AddRange(mp.ToMeasurements(new MotorStateBase { TimeStamp = t }));
                var imu = Imu(t, D(30), 0, 0, D(30), 0, 0);
                imu.Acceleration = new Vector3(0, 0, (float)-G);
                vse.AddRange(mp.ToMeasurements(imu));
            }
            Assert.That(vse.Any(x => x.Source == "IMU/fieldheading" || x.Source == "IMU/tilt"), Is.False);
        }

        private sealed class Zachytac : System.Diagnostics.TraceListener
        {
            public readonly List<string> Radky = new List<string>();
            public override void Write(string message) { }
            public override void WriteLine(string message) { lock (Radky) Radky.Add(message); }
        }

        [Test]
        public void Mapper_KurzZPole_BezKol_NicNevyda_ADuvodJdeDoTrace()
        {
            var z = new Zachytac();
            System.Diagnostics.Trace.Listeners.Add(z);
            try
            {
                var mp = new DefaultMeasurementMapper(new FusionConfig { CompassHeadingSource = ImuHeadingSource.Field });
                var vse = new List<IMeasurement>();
                for (int i = 0; i < 3000; i++)
                    vse.AddRange(mp.ToMeasurements(Imu(T0.AddSeconds(i * 0.01), D(30), 0, 0, D(30), 0, 0)));
                Assert.That(vse.Any(x => x.Source == "IMU/fieldheading" || x.Source == "IMU/heading"), Is.False);
                lock (z.Radky)
                    Assert.That(z.Radky.Any(r => r.Contains("filtr svislice nenabehl") && r.Contains("chybi data kol")), Is.True);
            }
            finally { System.Diagnostics.Trace.Listeners.Remove(z); }
        }

        [Test]
        public void Mapper_KurzZPole_BehemMagcal_NicNevyda()
        {
            var cfg = new FusionConfig { CompassHeadingSource = ImuHeadingSource.Field };
            int Pocet(DefaultMeasurementMapper mp, Func<int, Message> navic)
            {
                int n = 0;
                for (int i = 0; i < 9000; i++)
                {
                    var t = T0.AddSeconds(i * 0.01);
                    var x = navic(i);
                    if (x != null) mp.ToMeasurements(x).ToList();
                    mp.ToMeasurements(new MotorStateBase { TimeStamp = t }).ToList();
                    n += mp.ToMeasurements(Imu(t, D(30), 0, 0, D(30), 0, 0)).Count(m => m.Source == "IMU/fieldheading");
                }
                return n;
            }
            // Runtime (mission=magcal) blokuje cely beh.
            var a = new DefaultMeasurementMapper(cfg) { FieldHeadingBlockedReason = "probiha mise magcal" };
            Assert.That(Pocet(a, _ => null), Is.EqualTo(0));
            // Prehravani: faze sberu blokuje, po zapisu se vydava znovu.
            var b = new DefaultMeasurementMapper(cfg);
            int poZapisu = Pocet(b, i => i == 0 ? new MagCalMsg { Phase = (int)ARBot.Common.Missions.MagCalPhase.Collecting }
                                       : i == 8000 ? new MagCalMsg { Phase = (int)ARBot.Common.Missions.MagCalPhase.Written } : null);
            Assert.That(poZapisu, Is.InRange(8, 11), "jen poslednich ~10 s po zapisu");
        }

        [Test]
        public void ZdrojeMereni_AbsolutniKurzZImu()
        {
            Assert.Multiple(() =>
            {
                Assert.That(MeasurementSources.IsAbsoluteImuHeading("IMU/heading"), Is.True);
                Assert.That(MeasurementSources.IsAbsoluteImuHeading("IMU/fieldheading"), Is.True);
                foreach (var s in new[] { "IMU/gyro", "IMU/gyroxy", "IMU/tilt", "Odo/rate", "Odo/still", "GPS/heading" })
                    Assert.That(MeasurementSources.IsAbsoluteImuHeading(s), Is.False, s);
            });
        }

        [Test]
        public void GyroVektor_Value0JeOsaZ_BezZJinyZdroj()
        {
            var L = StateLayout.From(TiltCfg());
            var g3 = new GyroRateMeasurement(L, 0.1, 0.2, 0.3, 0.02, 0.01, T0);
            var g2 = new GyroRateMeasurement(L, 0.1, 0.2, null, 0.02, 0.01, T0);
            var x = MathNet.Numerics.LinearAlgebra.Vector<double>.Build.Dense(L.Dim);
            x[EKFModel.IW] = 0.3; x[L.TiltRateX] = 0.1; x[L.TiltRateY] = 0.2;
            Assert.Multiple(() =>
            {
                Assert.That(g3.Source, Is.EqualTo("IMU/gyro"));
                Assert.That(g3.Value[0], Is.EqualTo(0.3));
                Assert.That((g3.Value - g3.Predict(x)).L2Norm(), Is.LessThan(1e-12));
                Assert.That(g3.WithZ(0.5).Value[0], Is.EqualTo(0.5));
                Assert.That(g3.WithZ(0.5).Value[1], Is.EqualTo(0.1));
                Assert.That(g2.Source, Is.EqualTo("IMU/gyroxy"));
                Assert.That((g2.Value - g2.Predict(x)).L2Norm(), Is.LessThan(1e-12));
            });
        }

        [Test]
        public void RobotStateMsg_Verze4_NeseNaklon_Verze3BezNej()
        {
            var msg = new RobotStateMsg(new RobotState { X = 1, TimeStamp = T0, Pitch = 0.05, Roll = -0.02, PitchStd = 0.01, RollStd = 0.02, TiltSource = TiltSource.Fusion });
            Assert.That(msg.Verze, Is.EqualTo(4));
            var zpet = Kolecko(msg, 4);
            Assert.Multiple(() =>
            {
                Assert.That(zpet.Pitch, Is.EqualTo(0.05));
                Assert.That(zpet.RollStd, Is.EqualTo(0.02));
                Assert.That(zpet.TiltSource, Is.EqualTo(TiltSource.Fusion));
                Assert.That(zpet.ToRobotState().Roll, Is.EqualTo(-0.02));
            });
            var v3 = Kolecko(new RobotStateMsg(new RobotState { X = 1, TimeStamp = T0, Pitch = 0.05 }) { Verze = 3 }, 3);
            Assert.That(v3.TiltSource, Is.EqualTo(TiltSource.None));
        }

        private static RobotStateMsg Kolecko(RobotStateMsg msg, int verze)
        {
            var ms = new MemoryStream();
            using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) msg.ToData(bw);
            ms.Position = 0;
            var zpet = new RobotStateMsg { Verze = verze };
            using (var br = new BinaryReader(ms, System.Text.Encoding.UTF8, leaveOpen: true)) zpet.FromData(br);
            Assert.That(ms.Position, Is.EqualTo(ms.Length));
            return zpet;
        }

        [Test]
        public void ImuState_Verze6_NeseSuroveZrychleniAStavVpe()
        {
            var imu = new IMUState(new YawPitchRoll(0.1f, 0, 0).ToQuaternion(YawPitchRoll.Euler.zxy))
            {
                TimeStamp = T0, AccelerationRaw = new Vector3(0.1f, 0.2f, 10.4f), VpeStatus = 0x00F3,
            };
            Assert.That(imu.Verze, Is.EqualTo(6));
            var z = KoleckoImu(imu, 6);
            Assert.That(z.AccelerationRaw, Is.EqualTo(new Vector3(0.1f, 0.2f, 10.4f)));
            Assert.That(z.VpeStatus, Is.EqualTo((ushort)0x00F3));
            // Zapisuje se vzdy nejnovejsi format; ze starsi verze (zaznamy do 25. 11. 2026) se pole
            // nectou a zustanou null - to kryje vetev FromData pro Verze < 6.
            Assert.That(new IMUState().AccelerationRaw, Is.Null);
        }

        private static IMUState KoleckoImu(IMUState msg, int verze)
        {
            var ms = new MemoryStream();
            using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true)) msg.ToData(bw);
            ms.Position = 0;
            var zpet = new IMUState { Verze = verze };
            using (var br = new BinaryReader(ms, System.Text.Encoding.UTF8, leaveOpen: true)) zpet.FromData(br);
            Assert.That(ms.Position, Is.EqualTo(ms.Length));
            return zpet;
        }

        [Test]
        public void Klice_ChybejiciKlic_StareChovani_ZadanyPrebira()
        {
            var a = new FusionConfig();
            TiltParams.Apply(a, k => null);
            Assert.That(a.TiltState, Is.False);
            Assert.That(a.CompassHeadingSource, Is.EqualTo(ImuHeadingSource.Vn));

            var mapa = new Dictionary<string, string> { ["ekftilt"] = "true", ["imuheadingsrc"] = "field", ["imufieldoffset"] = "5.3", ["imufieldbref"] = "0.47" };
            var b = new FusionConfig();
            TiltParams.Apply(b, k => mapa.TryGetValue(k, out var v) ? v : null);
            Assert.Multiple(() =>
            {
                Assert.That(b.TiltState, Is.True);
                Assert.That(b.CompassHeadingSource, Is.EqualTo(ImuHeadingSource.Field));
                Assert.That(b.FieldHeadingOffsetRad, Is.EqualTo(D(5.3)).Within(1e-12));
                Assert.That(b.FieldBRefG, Is.EqualTo(0.47));
            });
        }

        [Test]
        public void HlidacVpe_SvisliceVpeVedle_HlasiVpe_JinakNic()
        {
            var hlasky = new List<string>();
            var det = new VpeTiltDetector();
            for (int i = 0; i < 24000; i++)
            {
                var t = T0.AddSeconds(i * 0.01);
                det.Feed(new MotorStateBase { TimeStamp = t }, hlasky);
                // Prvni 2 minuty VPE sedi, pak ma pitch o 12° vedle (a VN yaw o tolik, kolik z toho plyne).
                double chyba = i < 12000 ? 0 : D(12);
                det.Feed(Imu(t, D(0), 0, 0, D(0), chyba, 0), hlasky);
                if (i == 11999) Assert.That(det.Class, Is.EqualTo(VpeTiltClass.Ok));
            }
            Assert.That(det.Class, Is.EqualTo(VpeTiltClass.Vpe), string.Join(" | ", hlasky));
            Assert.That(hlasky.Count, Is.EqualTo(1));
            Assert.That(det.Reading(T0.AddSeconds(240)).Text, Does.Contain("VPE"));
        }

        [Test]
        public void HlidacVpe_ZneplatnenaKalibrace_Brana()
        {
            var hlasky = new List<string>();
            var det = new VpeTiltDetector();
            for (int i = 0; i < 6000; i++)
            {
                var t = T0.AddSeconds(i * 0.01);
                det.Feed(new MotorStateBase { TimeStamp = t }, hlasky);
                det.Feed(Imu(t, 0, 0, 0, 0, 0, 0, polex: 1.3), hlasky);
            }
            Assert.That(det.Class, Is.EqualTo(VpeTiltClass.Brana));
        }

        private static double Gauss(Random r) => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());
    }
}
