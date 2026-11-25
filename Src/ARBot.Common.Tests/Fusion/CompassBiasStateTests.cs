using System;
using System.Linq;
using System.Numerics;
using ARBot.Common.Common;
using ARBot.Common.Coordinates;
using ARBot.Common.Devices;
using ARBot.Common.Diagnostics;
using ARBot.Common.Fusion;
using ARBot.Common.Models;
using ARBot.Common.Runtime;
using NUnit.Framework;

namespace ARBot.Common.Tests.Fusion
{
    /// <summary>
    /// <b>Bias kompasu jako stav EKF, faze 2</b> (doc/plan-ekf-chyby-senzoru.md, tema
    /// <c>lok-bias-senzoru-jako-stav-ekf</c>).
    ///
    /// <para>Hlida: (a) rozlozeni stavu a to, ze bias nese JEN <c>IMU/heading</c> (GPS kurz ne),
    /// (b) Gauss–Markov za jizdy a zmrazeni ve stani, (c) ze se konstantni bias kompasu za jizdy
    /// s GPS kurzem nauci a kurz pak sedi na pravdu misto na kompas, (d) ze ve stani s driftujicim
    /// gyrem bias stoji, (e) zdokumentovany unik pri <c>InitializeHeading</c> (otevrena otazka O3
    /// v doc/plan-ekf-chyby-senzoru.md, faze 2), (f) hlidac <see cref="CompassBiasAlarm"/>.</para>
    /// </summary>
    [TestFixture]
    public class CompassBiasStateTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 11, 24, 12, 0, 0, DateTimeKind.Utc);
        private static double Deg(double d) => d * Math.PI / 180;

        private static FusionConfig Cfg(bool gyro = false) => new FusionConfig { CompassBiasState = true, GyroBiasState = gyro };

        [Test]
        public void Rozlozeni_KompasZaGyrem()
        {
            Assert.Multiple(() =>
            {
                var a = StateLayout.From(Cfg());
                Assert.That(a.Dim, Is.EqualTo(6));
                Assert.That(a.CompassBias, Is.EqualTo(5));
                Assert.That(a.GyroBias, Is.EqualTo(-1));
                var b = StateLayout.From(Cfg(gyro: true));
                Assert.That(b.Dim, Is.EqualTo(7));
                Assert.That(b.GyroBias, Is.EqualTo(5));
                Assert.That(b.CompassBias, Is.EqualTo(6));
                Assert.That(b.ErrorStates().Select(e => e.Name),
                            Is.EqualTo(new[] { StateLayout.GyroBiasName, StateLayout.CompassBiasName }));
                Assert.That(StateLayout.From(new FusionConfig()).CompassBias, Is.EqualTo(-1), "vychozi bez biasu kompasu");
            });
        }

        [Test]
        public void TauMusiBytKladne()
        {
            var cfg = Cfg();
            cfg.CompassBiasTauSec = 0;
            Assert.Throws<ArgumentException>(() => new EKFModel(cfg));
        }

        [Test]
        public void GaussMarkov_ZaJizdyDoznivaAvStaniStoji()
        {
            var cfg = Cfg();
            var m = new EKFModel(cfg);
            int ib = m.Layout.CompassBias;
            m.X[ib] = Deg(3);
            double p0 = m.P[ib, ib];

            // stani (v = 0): ani hodnota, ani nejistota
            m.Predict(100);
            Assert.That(m.X[ib], Is.EqualTo(Deg(3)).Within(1e-15), "ve stani zmrazeno");
            Assert.That(m.P[ib, ib], Is.EqualTo(p0).Within(1e-15));

            // jizda: b' = a b, P' = a^2 P + s^2 (1 - a^2)
            m.X[EKFModel.IV] = 1.0;
            m.P[ib, ib] = Deg(1) * Deg(1);
            double dt = 60, a = Math.Exp(-dt / cfg.CompassBiasTauSec), s2 = cfg.CompassBiasSteadyStd * cfg.CompassBiasSteadyStd;
            double pPred = a * a * m.P[ib, ib] + s2 * (1 - a * a);
            m.Predict(dt);
            Assert.That(m.X[ib], Is.EqualTo(a * Deg(3)).Within(1e-12));
            Assert.That(m.P[ib, ib], Is.EqualTo(pPred).Within(1e-12));
        }

        [Test]
        public void BezZmrazeni_DoznivaIveStani()
        {
            var cfg = Cfg();
            cfg.CompassBiasFreezeAtRest = false;
            var m = new EKFModel(cfg);
            m.X[m.Layout.CompassBias] = Deg(3);
            m.Predict(600);
            Assert.That(m.X[m.Layout.CompassBias], Is.EqualTo(Deg(3) * Math.Exp(-1)).Within(1e-12));
        }

        [Test]
        public void BiasKompasuSeBaliNaPlusMinusPi()
        {
            var m = new EKFModel(Cfg());
            m.X[m.Layout.CompassBias] = 3.5;
            m.Predict(0.01);
            Assert.That(m.X[m.Layout.CompassBias], Is.EqualTo(3.5 - 2 * Math.PI).Within(1e-9));
        }

        [Test]
        public void Mapper_BiasNeseJenKompas()
        {
            var cfg = Cfg();
            var lla = new LLA(Deg(50.0), Deg(14.4), 0);
            cfg.GeoReference = new GeoReference(lla);
            var e = new AsyncFusionEngine(new EKFModel(cfg));
            var mapper = new DefaultMeasurementMapper(cfg);
            var imu = new IMUState { TimeStamp = T0, Rotation = Quaternion.Identity, AngularVelocity = Vector3.Zero };
            var kompas = mapper.ToMeasurements(imu).OfType<HeadingMeasurement>().Single(m => m.Source == "IMU/heading");
            Assert.That(kompas.BiasIndex, Is.EqualTo(e.Model.Layout.CompassBias));

            var gps = new GPSState
            {
                Latitude = Deg(50.0), Longitude = Deg(14.4), Quality = GPSState.FixQuality.GpsFix,
                NumberOfSatellites = 9, Hdop = 0.9, Speed = 1.0, DynamicOrientation = 0.3, TimeStamp = T0,
            };
            var gk = mapper.ToMeasurements(gps).OfType<HeadingMeasurement>().Single(m => m.Source == "GPS/heading");
            Assert.That(gk.BiasIndex, Is.EqualTo(-1), "GPS kurz bias kompasu nenese - je to kotva");

            var vychozi = new DefaultMeasurementMapper(new FusionConfig());
            Assert.That(vychozi.ToMeasurements(imu).OfType<HeadingMeasurement>().Single().BiasIndex, Is.EqualTo(-1));
        }

        // Jizda rovne 1 m/s s pravym kurzem Theta: kompas 1 Hz s biasem (sigma jako v mapperu:
        // podlaha 5°), GPS kurz 10 Hz se sigmou atan2(0,3; 1) a bilym sumem, gyro 100 Hz nula,
        // rychlost z kol 91 Hz. Vraci engine na konci.
        private static AsyncFusionEngine Jizda(FusionConfig cfg, double theta, double compassBias, double sec, bool gpsKurz = true)
        {
            var e = new AsyncFusionEngine(new EKFModel(cfg), TimeSpan.FromSeconds(sec + 10));
            var rnd = new Random(11);
            double sGps = Math.Atan2(cfg.GpsCrossTrackStd, 1.0);
            int ib = e.Model.Layout.CompassBias;
            double sKompas = cfg.CompassHeadingStdFloor;
            for (int k = 0; k * 0.01 <= sec; k++)
            {
                double t = k * 0.01;
                var ts = T0.AddSeconds(t);
                e.Enqueue(ScalarStateMeasurement.AngularRate(0, cfg.GyroRateStd, ts, "IMU/gyro"));
                if (k % 11 == 3) e.Enqueue(ScalarStateMeasurement.Velocity(1.0, cfg.OdoSpeedStd, ts.AddMilliseconds(3), "Odo/speed"));
                if (k % 100 == 0) e.Enqueue(new HeadingMeasurement(theta + compassBias, sKompas, ts, "IMU/heading", ib));
                if (gpsKurz && k % 10 == 5) e.Enqueue(new HeadingMeasurement(theta + 0.1 * Gauss(rnd), sGps, ts, "GPS/heading"));
            }
            return e;
        }

        private static double Gauss(Random r)
            => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());

        [Test]
        public void ZaJizdy_SeBiasKompasuNauciAKurzSediNaPravdu()
        {
            const double Theta = 0.5, Bias = 0.07;   // 4°
            var s = Jizda(Cfg(), Theta, Bias, 300).GetStateAt(T0.AddSeconds(299.9));
            Assert.That(s.TryGetSensorError(StateLayout.CompassBiasName, out var b), Is.True);
            var s0 = Jizda(new FusionConfig(), Theta, Bias, 300).GetStateAt(T0.AddSeconds(299.9));
            Assert.Multiple(() =>
            {
                Assert.That(b.Value, Is.EqualTo(Bias).Within(Math.Max(3 * b.Std, Deg(1))), "bias nauceny");
                Assert.That(b.Std, Is.LessThan(Deg(2)), "za 5 minut jizdy s GPS kurzem je bias zmereny");
                Assert.That(Math.Abs(s.Theta - Theta), Is.LessThan(Deg(1)), "kurz sedi na pravdu");
                Assert.That(Math.Abs(s0.Theta - Theta), Is.GreaterThan(Deg(1)),
                            "kontrola: bez stavu kurz tahne kompas (dnesni chovani)");
            });
        }

        [Test]
        public void BezGpsKurzu_BiasZustavaNaPrioru()
        {
            // Jen kompas: theta + b_c neoddelitelne, bias se nauci jen nepatrne (GM prior).
            var s = Jizda(Cfg(), 0.5, 0.07, 300, gpsKurz: false).GetStateAt(T0.AddSeconds(299.9));
            s.TryGetSensorError(StateLayout.CompassBiasName, out var b);
            Assert.That(Math.Abs(b.Value), Is.LessThan(Deg(1)), "bez nezavisle reference se bias nevymysli");
        }

        [Test]
        public void VeStani_DriftujiciGyroBiasKompasuNepohne()
        {
            // Stani 600 s: gyro s biasem 176 °/h (1. 10. 2026), kompas drzi kurz 1 Hz, kola stoji.
            var cfg = Cfg();
            var e = new AsyncFusionEngine(new EKFModel(cfg), TimeSpan.FromSeconds(700));
            int ib = e.Model.Layout.CompassBias;
            double gyroBias = Deg(176) / 3600;
            for (int k = 0; k * 0.01 <= 600; k++)
            {
                var ts = T0.AddSeconds(k * 0.01);
                e.Enqueue(ScalarStateMeasurement.AngularRate(gyroBias, cfg.GyroRateStd, ts, "IMU/gyro"));
                if (k % 11 == 3) e.Enqueue(ScalarStateMeasurement.Velocity(0, cfg.OdoSpeedStd, ts.AddMilliseconds(3), "Odo/speed"));
                if (k % 100 == 0) e.Enqueue(new HeadingMeasurement(0.0, cfg.CompassHeadingStdFloor, ts, "IMU/heading", ib));
            }
            e.GetStateAt(T0.AddSeconds(599.9)).TryGetSensorError(StateLayout.CompassBiasName, out var b);
            Assert.That(Math.Abs(b.Value), Is.LessThan(Deg(0.2)), "ve stani bias stoji, drift gyra jde do kurzu jako dnes");
        }

        [Test]
        public void InitializeHeading_UnikDoBiasuJeZdokumentovany()
        {
            // Otazka O3 (doc/plan-ekf-chyby-senzoru.md, faze 2): kurz zadany zvenci (sigma 0,1 rad)
            // a kompas trvale o 30° vedle, robot stoji. Prvni odecet posle do b_c
            // P_bb / (P_tt + P_bb + R) = 0,00487 / (0,01 + 0,00487 + 0,00762) = 22 % rozporu, dalsi
            // odecty ve stani to dotahnou k P_bb / (P_tt + P_bb) = 33 % (b_c je ve stani zmrazeny jen
            // v predikci). Runtime proto se zapnutym b_c kurz ze start= nevklada (autor 24. 11. 2026;
            // test nize kryje jen engine, vetev v runtime je overena behem v simulaci). Tenhle test
            // drzi chovani enginu pro jakehokoli jineho volajiciho.
            var cfg = Cfg();
            var e = new AsyncFusionEngine(new EKFModel(cfg), TimeSpan.FromSeconds(70));
            int ib = e.Model.Layout.CompassBias;
            e.InitializeHeading(0.0, 0.1, T0);
            e.Enqueue(new HeadingMeasurement(Deg(30), cfg.CompassHeadingStdFloor, T0.AddMilliseconds(10), "IMU/heading", ib));
            e.GetStateAt(T0.AddMilliseconds(10)).TryGetSensorError(StateLayout.CompassBiasName, out var b);
            double prvni = b.Value / Deg(30);
            double ocekavany = cfg.CompassBiasInitStd * cfg.CompassBiasInitStd
                / (0.01 + cfg.CompassBiasInitStd * cfg.CompassBiasInitStd + cfg.CompassHeadingStdFloor * cfg.CompassHeadingStdFloor);
            // Stani 60 s: gyro 0 (100 Hz) drzi ω, kompas 1 Hz.
            for (int k = 2; k * 0.01 <= 60; k++)
            {
                var ts = T0.AddSeconds(k * 0.01);
                e.Enqueue(ScalarStateMeasurement.AngularRate(0, cfg.GyroRateStd, ts, "IMU/gyro"));
                if (k % 100 == 0) e.Enqueue(new HeadingMeasurement(Deg(30), cfg.CompassHeadingStdFloor, ts, "IMU/heading", ib));
            }
            e.GetStateAt(T0.AddSeconds(60)).TryGetSensorError(StateLayout.CompassBiasName, out var b60);
            double ustaleny = b60.Value / Deg(30);
            Assert.Multiple(() =>
            {
                Assert.That(prvni, Is.EqualTo(ocekavany).Within(0.01), "prvni odecet");
                Assert.That(ustaleny, Is.InRange(0.28, 0.36), "ustaleny unik ve stani ~33 %");
            });
        }

        [Test]
        public void BezInicializaceKurzu_KompasPrevezmeKurzADoBiasuJdeJenZlomek()
        {
            // O3, rozhodnuti (b): se zapnutym b_c runtime vlozi jen polohu a kurz necha na kompasu.
            // Sigma kurzu je pak z P0 (1 rad), takze do b_c jde P_bb / (P_tt + P_bb) = 0,00487 / 1,00487
            // ~0,5 % rozporu. 170° (kurz z hrany muze byt opacny, nez kam robot miri) da ~0,8°.
            var cfg = Cfg();
            var e = new AsyncFusionEngine(new EKFModel(cfg), TimeSpan.FromSeconds(70));
            int ib = e.Model.Layout.CompassBias;
            e.InitializePosition(0.0, 0.0, 1.0, T0);
            for (int k = 1; k * 0.01 <= 60; k++)
            {
                var ts = T0.AddSeconds(k * 0.01);
                e.Enqueue(ScalarStateMeasurement.AngularRate(0, cfg.GyroRateStd, ts, "IMU/gyro"));
                if (k % 100 == 1) e.Enqueue(new HeadingMeasurement(Deg(170), cfg.CompassHeadingStdFloor, ts, "IMU/heading", ib));
            }
            var s = e.GetStateAt(T0.AddSeconds(60));
            s.TryGetSensorError(StateLayout.CompassBiasName, out var b);
            Assert.Multiple(() =>
            {
                Assert.That(Math.Abs(b.Value), Is.LessThan(Deg(1.5)), "do biasu jde jen zlomek rozporu");
                Assert.That(Conversions.NormalizeOrientation(s.Theta + b.Value - Deg(170)), Is.EqualTo(0).Within(Deg(0.5)),
                            "kurz + bias sedi na kompas");
                Assert.That(Math.Abs(Conversions.NormalizeOrientation(s.Theta - Deg(170))), Is.LessThan(Deg(1.5)),
                            "kurz prevzal kompas");
            });
        }

        [Test]
        public void Alarm_ZacatekPo10sNad15AKonecPo30sPod10()
        {
            var alarm = new CompassBiasAlarm();
            RobotState S(double t, double deg) => new RobotState
            {
                TimeStamp = T0.AddSeconds(t),
                SensorErrors = new[] { new SensorErrorEstimate(StateLayout.CompassBiasName, Deg(deg), Deg(1)) },
            };
            Assert.Multiple(() =>
            {
                Assert.That(alarm.Check(new RobotState { TimeStamp = T0 }), Is.Null, "stav bez biasu nic nedela");
                Assert.That(alarm.Check(S(0, 20)), Is.Null);
                Assert.That(alarm.Check(S(9.9, 20)), Is.Null, "pred 10 s nic");
                Assert.That(alarm.Check(S(10.1, -20)), Does.Contain("bias kompasu"), "znamenko nerozhoduje");
                Assert.That(alarm.Active, Is.True);
                Assert.That(alarm.Check(S(11, 20)), Is.Null, "jedna hlaska na zacatek");
                Assert.That(alarm.Check(S(12, 5)), Is.Null);
                Assert.That(alarm.Check(S(20, 12)), Is.Null, "nad prahem konce se pocitani nuluje");
                Assert.That(alarm.Check(S(21, 5)), Is.Null);
                Assert.That(alarm.Check(S(50.9, 5)), Is.Null, "pred 30 s pod prahem nic");
                Assert.That(alarm.Check(S(51.1, 5)), Does.Contain("konec"));
                Assert.That(alarm.Active, Is.False);
            });
        }
    }
}
