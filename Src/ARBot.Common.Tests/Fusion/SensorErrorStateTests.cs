using System;
using System.IO;
using System.Linq;
using System.Numerics;
using ARBot.Common.Devices;
using ARBot.Common.Fusion;
using ARBot.Common.Logs;
using ARBot.Common.Models;
using ARBot.Common.Runtime;
using NUnit.Framework;

namespace ARBot.Common.Tests.Fusion
{
    /// <summary>
    /// <b>Chybove stavy senzoru ve fuzi, faze 0 a 1</b> (bias gyra a detekce klidu;
    /// doc/plan-ekf-chyby-senzoru.md, tema <c>lok-bias-senzoru-jako-stav-ekf</c>).
    ///
    /// <para>Hlida: (a) vychozi konfigurace stav NEMENI (5 slozek, gyro bez biasu, zadne
    /// <c>Odo/still</c>), (b) bias gyra se z klidu nauci a kurz stojiciho robotu pak neujizdi,
    /// (c) otaceni robotem rukou pres stojici kola se jako klid nebere, (d) zprava verze 3 nese
    /// odhady a verze 2 se cte dal.</para>
    /// </summary>
    [TestFixture]
    public class SensorErrorStateTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 11, 24, 12, 0, 0, DateTimeKind.Utc);

        private static FusionConfig BiasCfg(bool still = true) => new FusionConfig
        {
            GyroBiasState = true,
            StillRateStd = still ? FusionConfig.StillRateStdDefault : 0,
        };

        [Test]
        public void VychoziKonfigurace_StavMaPetSlozekABezBiasu()
        {
            var m = new EKFModel();
            Assert.Multiple(() =>
            {
                Assert.That(m.Layout.Dim, Is.EqualTo(EKFModel.N));
                Assert.That(m.X.Count, Is.EqualTo(5));
                Assert.That(m.P.RowCount, Is.EqualTo(5));
                Assert.That(m.Layout.GyroBias, Is.EqualTo(-1));
                Assert.That(m.Layout.HasErrorStates, Is.False);
                Assert.That(m.Current(T0).SensorErrors, Is.Null, "bez chybovych stavu nic neposilat");
            });
        }

        [Test]
        public void BiasGyra_JeZaJadremSPocatecniNejistotou()
        {
            var cfg = BiasCfg();
            var m = new EKFModel(cfg);
            Assert.Multiple(() =>
            {
                Assert.That(m.Layout.Dim, Is.EqualTo(6));
                Assert.That(m.Layout.GyroBias, Is.EqualTo(5), "jadro se nehybe, bias az za nim");
                Assert.That(m.P[5, 5], Is.EqualTo(cfg.GyroBiasInitStd * cfg.GyroBiasInitStd).Within(1e-15));
                Assert.That(m.P[4, 4], Is.EqualTo(1.0), "jadro startuje jako drive (P = I)");
                var st = m.Current(T0);
                Assert.That(st.TryGetSensorError(StateLayout.GyroBiasName, out var e), Is.True);
                Assert.That(e.Std, Is.EqualTo(cfg.GyroBiasInitStd).Within(1e-12));
            });
        }

        [Test]
        public void BiasGyra_NahodnaProchazkaVPredikci()
        {
            var cfg = BiasCfg();
            var m = new EKFModel(cfg);
            m.X[5] = 0.0004;
            double p0 = m.P[5, 5];
            m.Predict(10.0);
            Assert.Multiple(() =>
            {
                Assert.That(m.X[5], Is.EqualTo(0.0004), "predikce bias nemeni");
                Assert.That(m.P[5, 5] - p0, Is.EqualTo(cfg.GyroBiasRandomWalk * cfg.GyroBiasRandomWalk * 10.0).Within(1e-15));
            });
        }

        // Stojici robot: gyro 100 Hz s biasem a bilym sumem, kola ~91 Hz stoji. otaceni(t) = skutecna
        // uhlova rychlost tela pres stojici kola (otaceni rukou), vychozi zadna.
        private static AsyncFusionEngine StojiciRobot(FusionConfig cfg, double bias, double sec, out DefaultMeasurementMapper mapper,
                                                      Func<double, double> otaceni = null)
        {
            var e = new AsyncFusionEngine(new EKFModel(cfg), TimeSpan.FromSeconds(70));
            mapper = new DefaultMeasurementMapper(cfg, e);
            var rnd = new Random(7);
            int ig = 0, io = 0;
            while (true)
            {
                double tg = ig * 0.010, to = 0.003 + io * 0.011;
                if (tg > sec && to > sec) break;
                if (tg <= to)
                {
                    var t = T0.AddSeconds(tg); ig++;
                    double w = bias + (otaceni?.Invoke(tg) ?? 0) + 0.005 * Gauss(rnd);
                    var imu = new IMUState { Name = "VN100 IMU", TimeStamp = t, AngularVelocity = new Vector3(0, 0, (float)w) };
                    foreach (var meas in mapper.ToMeasurements(imu)) e.Enqueue(meas);
                }
                else
                {
                    var t = T0.AddSeconds(to); io++;
                    var odo = new MotorStateBase(false, 0, 0, 12, 0, 0, 0, 0) { TimeStamp = t };
                    foreach (var meas in mapper.ToMeasurements(odo)) e.Enqueue(meas);
                }
            }
            return e;
        }

        private static double Gauss(Random r)
            => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());

        [Test]
        public void Klid_BiasGyraSeNauci()
        {
            const double Bias = 0.0006;   // 124 °/h
            var e = StojiciRobot(BiasCfg(), Bias, 60, out _);
            var st = e.GetStateAt(T0.AddSeconds(59.9));
            Assert.That(st.TryGetSensorError(StateLayout.GyroBiasName, out var b), Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(b.Value, Is.EqualTo(Bias).Within(3 * b.Std), "odhad do 3 sigma");
                Assert.That(b.Std, Is.LessThan(0.25 * Bias), "za minutu klidu je bias zmereny");
                Assert.That(Math.Abs(st.Omega), Is.LessThan(1e-3), "stojici robot se neotaci (bez klidu by tu byl sum gyra)");
            });
        }

        [Test]
        public void BezKlidu_BiasGyraStojicimuRobotuOtaciKurz()
        {
            // Kontrola meridla k testu vyse: bez Odo/still je bias v klidu neodlisitelny od otaceni
            // (kola s sigmou 0,3 rad/s nic nerozhodnou), takze kurz ujizdi rychlosti biasu.
            const double Bias = 0.0006;
            var cfg = new FusionConfig();
            var e = StojiciRobot(cfg, Bias, 60, out _);
            double dth = e.GetStateAt(T0.AddSeconds(59.9)).OdomTheta - e.GetStateAt(T0.AddSeconds(9.9)).OdomTheta;
            Assert.That(dth, Is.GreaterThan(0.9 * Bias * 50 * 0.9), "dnesni chovani: kurz ujede o bias x cas");
        }

        [Test]
        public void Klid_KurzStojicihoRobotuNeujizdi()
        {
            const double Bias = 0.0006;
            var e = StojiciRobot(BiasCfg(), Bias, 60, out _);
            double dth = e.GetStateAt(T0.AddSeconds(59.9)).OdomTheta - e.GetStateAt(T0.AddSeconds(9.9)).OdomTheta;
            Assert.That(Math.Abs(dth), Is.LessThan(0.1 * Bias * 50), "s klidem kurz drzi");
        }

        [Test]
        public void OtaceniRukouPresStojiciKola_ZacatekNejdeDoBiasuAKlidHoDouci()
        {
            // Kalibrace kompasu: robot stoji, pak se 5 s toci rukou 20 °/s, kola v pozicni smycce stoji.
            // Na zacatku otaceni je omega pripnuta klidem; bez brany na gyru by cteni spadlo do biasu.
            // Nejhorsi je to brzy po zacatku klidu, kdy bias jeste neni nauceny (velka P biasu).
            // Zmereno 24. 11. 2026: skok biasu na prvnich vzorcich 0,35e-3 s branou, 2,4e-3 bez ni.
            // ⚠️ Pak bias pomalu tahnou kola: Odo/rate (sigma 0,3) hlasi ω = 0, ackoli se robot toci,
            // a pres korelaci ω s biasem to za 5 s dela dalsich ~+0,65e-3 (s vypnutymi koly 0).
            // To je vada lok-fuze-rucni-otoceni (kola o otaceni rukou nevi), ne klidu.
            const double Bias = 0.0006, Rot = 0.35;
            var e = StojiciRobot(BiasCfg(), Bias, 27, out _, t => t >= 1.5 && t < 6.5 ? Rot : 0);
            var pred = e.GetStateAt(T0.AddSeconds(1.49));
            var zacatek = e.GetStateAt(T0.AddSeconds(1.52));
            var konec = e.GetStateAt(T0.AddSeconds(7.0));
            var po = e.GetStateAt(T0.AddSeconds(26.9));
            Assert.That(pred.TryGetSensorError(StateLayout.GyroBiasName, out var b0), Is.True);
            zacatek.TryGetSensorError(StateLayout.GyroBiasName, out var b1);
            konec.TryGetSensorError(StateLayout.GyroBiasName, out var bk);
            po.TryGetSensorError(StateLayout.GyroBiasName, out var b2);
            double otoceni = konec.OdomTheta - pred.OdomTheta;
            Assert.Multiple(() =>
            {
                Assert.That(Math.Abs(b1.Value - b0.Value), Is.LessThan(5e-4), "zacatek otaceni brana do biasu nepustila");
                // Tah kol behem otaceni (zdokumentovany vyse, ~1e-3): hlida, aby potichu nenarostl.
                Assert.That(Math.Abs(bk.Value - b0.Value), Is.LessThan(1.5e-3), "tah kol behem otaceni");
                // Po otaceni se klid obnovi a bias se douci: bez klidu by sigma zustala ~6e-4.
                Assert.That(b2.Std, Is.LessThan(3e-4), "klid se po otaceni obnovil");
                Assert.That(Math.Abs(b2.Value - Bias), Is.LessThan(3e-4), "bias je po otaceni zpet");
                // Kola (sigma 0,3) nesou ~6 % ω a hlasi nulu, proto ne cele 1,75 rad.
                Assert.That(otoceni, Is.InRange(0.88 * Rot * 5, Rot * 5 + 0.02), "otoceni rukou je v kurzu");
            });
        }

        [Test]
        public void OtaceniRukou_BezBranyNaGyruBySePropsaloDoBiasu()
        {
            // Kontrola meridla k testu vyse: s branou vypnutou se zacatek otaceni do biasu propise.
            const double Bias = 0.0006, Rot = 0.35;
            var cfg = BiasCfg();
            cfg.StillGate = double.MaxValue;
            var e = StojiciRobot(cfg, Bias, 3, out _, t => t >= 1.5 && t < 6.5 ? Rot : 0);
            e.GetStateAt(T0.AddSeconds(1.49)).TryGetSensorError(StateLayout.GyroBiasName, out var b0);
            e.GetStateAt(T0.AddSeconds(1.52)).TryGetSensorError(StateLayout.GyroBiasName, out var b1);
            Assert.That(Math.Abs(b1.Value - b0.Value), Is.GreaterThan(2e-3));
        }

        [Test]
        public void Mapper_GyroNeseIndexBiasu()
        {
            var cfg = BiasCfg();
            var e = new AsyncFusionEngine(new EKFModel(cfg));
            var mapper = new DefaultMeasurementMapper(cfg, e);
            var imu = new IMUState { TimeStamp = T0, AngularVelocity = new Vector3(0, 0, 0.1f) };
            var gyro = mapper.ToMeasurements(imu).OfType<ScalarStateMeasurement>().Single(m => m.Source == "IMU/gyro");
            Assert.That(gyro.BiasIndex, Is.EqualTo(e.Model.Layout.GyroBias));

            var vychozi = new DefaultMeasurementMapper(new FusionConfig());
            var g0 = vychozi.ToMeasurements(imu).OfType<ScalarStateMeasurement>().Single(m => m.Source == "IMU/gyro");
            Assert.That(g0.BiasIndex, Is.EqualTo(-1), "bez stavu meri gyro primo ω");
        }

        // Pusti gyro a kola mapperem a vrati zdroje uhlove rychlosti z kol (Odo/rate | Odo/still) po case.
        private static (string Source, double T)[] OdoZdroje(FusionConfig cfg, Func<double, double> gyro,
                                                             Func<double, double> kola, double sec)
        {
            var mapper = new DefaultMeasurementMapper(cfg);
            var outList = new System.Collections.Generic.List<(string, double)>();
            int ig = 0, io = 0;
            while (true)
            {
                double tg = ig * 0.010, to = 0.003 + io * 0.011;
                if (tg > sec && to > sec) break;
                if (tg <= to)
                {
                    ig++;
                    mapper.ToMeasurements(new IMUState { TimeStamp = T0.AddSeconds(tg), AngularVelocity = new Vector3(0, 0, (float)gyro(tg)) }).ToList();
                }
                else
                {
                    io++;
                    double v = kola(to);
                    foreach (var m in mapper.ToMeasurements(new MotorStateBase(false, 0, 0, 12, 0, 0, v, v) { TimeStamp = T0.AddSeconds(to) }))
                        if (m.Source != "Odo/speed") outList.Add((m.Source, to));
                }
            }
            return outList.ToArray();
        }

        [Test]
        public void Mapper_KlidAzPoUstaleniKol()
        {
            var z = OdoZdroje(BiasCfg(), t => 0.0003, t => t < 2 ? 0.5 : 0.0, 4);
            Assert.Multiple(() =>
            {
                Assert.That(z.Where(x => x.T < 2).All(x => x.Source == "Odo/rate"), Is.True, "za jizdy Odo/rate");
                Assert.That(z.Where(x => x.T >= 2 && x.T < 2.45).All(x => x.Source == "Odo/rate"), Is.True,
                            "telo se po zastaveni houpe - klid az po StillMinDurationSec");
                Assert.That(z.Where(x => x.T > 2.6).All(x => x.Source == "Odo/still"), Is.True, "pak klid");
                Assert.That(z.GroupBy(x => x.T).All(g => g.Count() == 1), Is.True, "nikdy oboji naraz");
            });
        }

        [Test]
        public void Mapper_PoOtaceniRukouSeKlidVrati()
        {
            // gyro 0 -> 0,35 rad/s (2-4 s) -> 0, kola stoji: klid zmizi a po StillGyroWindowSec se vrati.
            var z = OdoZdroje(BiasCfg(), t => t >= 2 && t < 4 ? 0.35 : 0.0, t => 0.0, 6);
            Assert.Multiple(() =>
            {
                Assert.That(z.Where(x => x.T > 2.02 && x.T < 4).Any(x => x.Source == "Odo/still"), Is.False, "behem otaceni neni klid");
                Assert.That(z.Where(x => x.T > 4.6).All(x => x.Source == "Odo/still"), Is.True, "po otaceni se klid vrati");
            });
        }

        [Test]
        public void Mapper_NekonecneGyroKlidNevypneNavzdy()
        {
            // Jeden poskozeny vzorek gyra (NaN) nesmi otravit klouzavy prumer okna natrvalo.
            var z = OdoZdroje(BiasCfg(), t => t >= 3.0 && t < 3.005 ? double.NaN : 0.0, t => 0.0, 5);
            Assert.That(z.Where(x => x.T > 3.6).All(x => x.Source == "Odo/still"), Is.True);
        }

        [Test]
        public void Mapper_PoVypadkuKolSeKlidZnovuKvalifikuje()
        {
            // Kola stoji, pak 2 s bez dat z kol (vypadek jednotky): prvni vzorek po vypadku neni klid,
            // klid se uzna az po StillMinDurationSec.
            var cfg = BiasCfg();
            var mapper = new DefaultMeasurementMapper(cfg);
            var zdroje = new System.Collections.Generic.List<(string, double)>();
            for (int i = 0; i * 0.01 < 6; i++)
            {
                double t = i * 0.01;
                mapper.ToMeasurements(new IMUState { TimeStamp = T0.AddSeconds(t), AngularVelocity = new Vector3(0, 0, 0) }).ToList();
                if (t >= 2 && t < 4) continue;   // vypadek kol
                foreach (var m in mapper.ToMeasurements(new MotorStateBase(false, 0, 0, 12, 0, 0, 0, 0) { TimeStamp = T0.AddSeconds(t + 0.003) }))
                    if (m.Source != "Odo/speed") zdroje.Add((m.Source, t));
            }
            Assert.Multiple(() =>
            {
                Assert.That(zdroje.Where(x => x.Item2 > 1 && x.Item2 < 2).All(x => x.Item1 == "Odo/still"), Is.True, "pred vypadkem klid");
                Assert.That(zdroje.Where(x => x.Item2 >= 4 && x.Item2 < 4.45).All(x => x.Item1 == "Odo/rate"), Is.True, "po vypadku odpocet znovu");
                Assert.That(zdroje.Where(x => x.Item2 > 4.6).All(x => x.Item1 == "Odo/still"), Is.True, "pak zase klid");
            });
        }

        [Test]
        public void Mapper_OtaceniRukouPresStojiciKolaNeniKlid()
        {
            // Kalibrace kompasu: kola v pozicni smycce stoji, robot se toci 20 °/s.
            var z = OdoZdroje(BiasCfg(), t => 0.35, t => 0.0, 5);
            Assert.That(z.Any(x => x.Source == "Odo/still"), Is.False);
        }

        [Test]
        public void Mapper_BezEkfstillNikdyKlid()
        {
            var z = OdoZdroje(new FusionConfig { GyroBiasState = true }, t => 0.0, t => 0.0, 5);
            Assert.That(z.All(x => x.Source == "Odo/rate"), Is.True);
        }

        [Test]
        public void Klid_MaTvrdouBranu()
        {
            var cfg = BiasCfg();
            var m2 = new DefaultMeasurementMapper(cfg);
            ScalarStateMeasurement klid = null;
            for (int i = 0; i < 300 && klid == null; i++)
            {
                var t = T0.AddSeconds(i * 0.01);
                m2.ToMeasurements(new IMUState { TimeStamp = t, AngularVelocity = new Vector3(0, 0, 0) }).ToList();
                klid = m2.ToMeasurements(new MotorStateBase(false, 0, 0, 12, 0, 0, 0, 0) { TimeStamp = t.AddMilliseconds(3) })
                         .OfType<ScalarStateMeasurement>().FirstOrDefault(m => m.Source == "Odo/still");
            }
            Assert.That(klid, Is.Not.Null);
            Assert.Multiple(() =>
            {
                Assert.That(klid.GateMode, Is.EqualTo(GateMode.Reject));
                Assert.That(klid.GateThreshold, Is.EqualTo(cfg.StillGate));
                Assert.That(klid.BiasIndex, Is.EqualTo(-1), "klid meri skutecnou ω, ne ω + bias");
            });
        }

        [Test]
        public void RobotStateMsg_Verze3_NeseChyboveStavy()
        {
            var msg = new RobotStateMsg(new RobotState
            {
                X = 1, Y = 2, Theta = 0.3, TimeStamp = T0, OdomX = 3,
                SensorErrors = new[] { new SensorErrorEstimate(StateLayout.GyroBiasName, 0.0005, 0.0002) },
            }) { Verze = 3 };
            var zpet = Kolecko(msg, 3);
            Assert.Multiple(() =>
            {
                Assert.That(zpet.SensorErrors, Has.Length.EqualTo(1));
                Assert.That(zpet.SensorErrors[0].Name, Is.EqualTo(StateLayout.GyroBiasName));
                Assert.That(zpet.SensorErrors[0].Value, Is.EqualTo(0.0005));
                Assert.That(zpet.SensorErrors[0].Std, Is.EqualTo(0.0002));
                Assert.That(zpet.OdomX, Is.EqualTo(3));
                Assert.That(zpet.ToRobotState().TryGetSensorError(StateLayout.GyroBiasName, out _), Is.True);
            });
        }

        [Test]
        public void RobotStateMsg_Verze3_BezChybovychStavu()
        {
            var zpet = Kolecko(new RobotStateMsg(new RobotState { X = 1, TimeStamp = T0 }) { Verze = 3 }, 3);
            Assert.That(zpet.SensorErrors, Is.Null);
        }

        [Test]
        public void RobotStateMsg_Verze2_SeCteBezChybovychStavu()
        {
            var msg = new RobotStateMsg(new RobotState
            {
                X = 1, TimeStamp = T0, OdomY = 4,
                SensorErrors = new[] { new SensorErrorEstimate(StateLayout.GyroBiasName, 0.1, 0.1) },
            }) { Verze = 2 };
            var zpet = Kolecko(msg, 2);
            Assert.Multiple(() =>
            {
                Assert.That(zpet.SensorErrors, Is.Null, "verze 2 chybove stavy nenese");
                Assert.That(zpet.OdomY, Is.EqualTo(4));
            });
        }

        private static RobotStateMsg Kolecko(RobotStateMsg msg, int verze)
        {
            var ms = new MemoryStream();
            using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                msg.ToData(bw);
            ms.Position = 0;
            var zpet = new RobotStateMsg { Verze = verze };
            using (var br = new BinaryReader(ms, System.Text.Encoding.UTF8, leaveOpen: true))
                zpet.FromData(br);
            Assert.That(ms.Position, Is.EqualTo(ms.Length), "precteno vse, co se zapsalo");
            return zpet;
        }
    }
}
