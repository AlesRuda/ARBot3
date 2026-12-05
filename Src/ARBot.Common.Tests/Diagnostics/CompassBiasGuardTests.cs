using System;
using System.Linq;
using System.Numerics;
using ARBot.Common.Diagnostics;
using ARBot.Common.Fusion;
using ARBot.Common.Models;
using ARBot.Common.Runtime;
using NUnit.Framework;

namespace ARBot.Common.Tests.Diagnostics
{
    /// <summary>
    /// Pojistka biasu kompasu (<see cref="CompassBiasGuard"/>, <c>ekfcompassalarmdrop=</c>; faze 2
    /// doc/plan-ekf-chyby-senzoru.md, tema lok-bias-senzoru-jako-stav-ekf): pri alarmu biasu kompasu
    /// (nad 15° po 10 s) kurz z kompasu do fuze nejde a vrati se az koncem alarmu (pod 10° po 30 s);
    /// bez pojistky alarm jen hlasi; stav fuze se cte nejvys jednou za sekundu; mapper hlidace zaklada
    /// jen s biasem kompasu ve stavu a s enginem a pri alarmu kurz opravdu nevyda.
    /// </summary>
    [TestFixture]
    public class CompassBiasGuardTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 11, 29, 12, 0, 0);
        private static double Deg(double d) => d * Math.PI / 180;

        private static RobotState Stav(DateTime t, double biasDeg) => new RobotState
        {
            TimeStamp = t,
            SensorErrors = new[] { new SensorErrorEstimate(StateLayout.CompassBiasName, Deg(biasDeg), Deg(1.2)) },
        };

        // Volani jako z mapperu: kazdych 0,1 s, bias podle casu od T0.
        private static bool[] Prubeh(CompassBiasGuard g, double doS, Func<double, double> biasDeg)
        {
            int n = (int)Math.Round(doS * 10);
            var out_ = new bool[n + 1];
            for (int k = 0; k <= n; k++)
                out_[k] = g.ShouldDrop(T0.AddSeconds(k * 0.1), t => Stav(t, biasDeg((t - T0).TotalSeconds)));
            return out_;
        }

        [Test]
        public void Pojistka_VyradiKurzPoAlarmuAVratiHoKoncem()
        {
            var g = new CompassBiasGuard(dropHeading: true);
            // 20° do 12 s, pak 5°: alarm od ~10 s, konec ~30 s po poklesu (~42 s).
            var d = Prubeh(g, 60, s => s < 12 ? 20 : 5);
            int prvni = Array.IndexOf(d, true), posledni = Array.LastIndexOf(d, true);
            var r = g.Read();
            Assert.Multiple(() =>
            {
                Assert.That(d.Take(95).Any(x => x), Is.False, "pred 10 s nad prahem se nevyrazuje");
                Assert.That(prvni * 0.1, Is.EqualTo(10).Within(1.1), "zacatek alarmu");
                Assert.That(posledni * 0.1, Is.EqualTo(42).Within(1.1), "konec alarmu 30 s po poklesu pod 10°");
                Assert.That(d.Skip(prvni).Take(posledni - prvni + 1).All(x => x), Is.True, "mezi tim vyrazuje porad");
                Assert.That(r.Alarm, Is.False);
                Assert.That(r.Dropping, Is.False);
                Assert.That(r.Text, Is.Empty);
                Assert.That(r.DroppedHeadings, Is.EqualTo(posledni - prvni + 1));
                Assert.That(r.BiasDeg, Is.EqualTo(5).Within(1e-9));
            });
        }

        [Test]
        public void Pojistka_CteniBehemAlarmu()
        {
            var g = new CompassBiasGuard(dropHeading: true);
            Prubeh(g, 25, s => -23.4);
            var r = g.Read();
            Assert.Multiple(() =>
            {
                Assert.That(r.Valid && r.Alarm && r.Dropping, Is.True);
                Assert.That(r.BiasDeg, Is.EqualTo(-23.4).Within(1e-9));
                Assert.That(r.StdDeg, Is.EqualTo(1.2).Within(1e-9));
                Assert.That(r.AlarmSec, Is.EqualTo(15).Within(1.1));
                Assert.That(r.Text, Does.StartWith("BIAS KOMPASU -23.4° (σ 1.2°), alarm 15 s"));
                Assert.That(r.Text, Does.Contain("kompas vyřazen z fúze"));
            });
        }

        [Test]
        public void BezPojistky_AlarmJenHlasi()
        {
            var g = new CompassBiasGuard(dropHeading: false);
            var d = Prubeh(g, 30, s => 20);
            var r = g.Read();
            Assert.Multiple(() =>
            {
                Assert.That(d.Any(x => x), Is.False, "kurz jde do fuze vzdy");
                Assert.That(r.Alarm, Is.True);
                Assert.That(r.Dropping, Is.False);
                Assert.That(r.DroppedHeadings, Is.EqualTo(0));
                Assert.That(r.Text, Does.Contain("pojistka vypnutá"));
            });
        }

        [Test]
        public void StavFuzeSeCteNejvysJednouZaSekundu()
        {
            var g = new CompassBiasGuard(dropHeading: true);
            int dotazu = 0;
            for (int k = 0; k <= 50; k++)
                g.ShouldDrop(T0.AddSeconds(k * 0.1), t => { dotazu++; return Stav(t, 3); });
            int predSeekem = dotazu;
            g.ShouldDrop(T0.AddSeconds(2), t => { dotazu++; return Stav(t, 3); });
            Assert.Multiple(() =>
            {
                Assert.That(predSeekem, Is.EqualTo(6), "0, 1, 2, 3, 4, 5 s");
                Assert.That(dotazu, Is.EqualTo(predSeekem + 1), "cas zpet (seek) kontrolu vynuti");
            });
        }

        [Test]
        public void NeznamyStavNeboStavBezBiasu_NicNemeni()
        {
            var g = new CompassBiasGuard(dropHeading: true);
            for (int k = 0; k <= 300; k++)
                Assert.That(g.ShouldDrop(T0.AddSeconds(k * 0.1), t => k % 2 == 0 ? null : new RobotState { TimeStamp = t }), Is.False);
            Assert.That(g.Read().Valid, Is.False);
        }

        // Stojici robot s biasem kompasu 30° ve stavu od zacatku a kompasem, ktery tomu odpovida
        // (kurz + bias = yaw), takze bias zustane (ve stani je zmrazeny). IMU 10 Hz, kompas 1 Hz.
        // Vraci casy [s], kdy mapper vydal IMU/heading.
        private static (double[] Kurzy, DefaultMeasurementMapper Mapper) StojiSBiasem(bool pojistka, double sec)
        {
            var cfg = new FusionConfig { CompassBiasState = true, CompassBiasAlarmDrop = pojistka };
            var model = new EKFModel(cfg);
            var imu0 = new IMUState { TimeStamp = T0, Rotation = Quaternion.Identity, AngularVelocity = Vector3.Zero };
            double yaw = imu0.YPR().Yaw;
            model.X[model.Layout.CompassBias] = Deg(30);
            model.X[EKFModel.ITh] = yaw - Deg(30);
            var e = new AsyncFusionEngine(model);
            var mapper = new DefaultMeasurementMapper(cfg, e);
            var kurzy = new System.Collections.Generic.List<double>();
            for (int k = 0; k <= sec * 10; k++)
            {
                var t = T0.AddSeconds(k * 0.1);
                var imu = new IMUState { TimeStamp = t, Rotation = Quaternion.Identity, AngularVelocity = Vector3.Zero };
                foreach (var m in mapper.ToMeasurements(imu))
                {
                    if (m.Source == "IMU/heading") kurzy.Add(k * 0.1);
                    e.Enqueue(m);
                }
            }
            return (kurzy.ToArray(), mapper);
        }

        [Test]
        public void Mapper_PriAlarmuKompasNevyda()
        {
            var (s, ms) = StojiSBiasem(pojistka: true, sec: 40);
            var (bez, mb) = StojiSBiasem(pojistka: false, sec: 40);
            Assert.Multiple(() =>
            {
                Assert.That(ms.CompassBiasGuard, Is.Not.Null);
                Assert.That(s.Count(x => x < 9.5), Is.GreaterThanOrEqualTo(9), "do alarmu kompas jde (1 Hz)");
                Assert.That(s.Count(x => x > 11.5), Is.EqualTo(0), "od alarmu kompas nejde");
                Assert.That(ms.CompassBiasGuard.Read().Dropping, Is.True);
                Assert.That(ms.CompassBiasGuard.Read().BiasDeg, Is.EqualTo(30).Within(1), "bias ve stani drzi");
                Assert.That(bez.Count(x => x > 11.5), Is.GreaterThanOrEqualTo(27), "bez pojistky kompas jde dal");
                Assert.That(mb.CompassBiasGuard.Read().Alarm, Is.True, "alarm hlasi i bez pojistky");
            });
        }

        [Test]
        public void Mapper_HlidacJenSBiasemKompasuAEnginem()
        {
            var bc = new FusionConfig { CompassBiasState = true };
            Assert.Multiple(() =>
            {
                Assert.That(new DefaultMeasurementMapper(new FusionConfig(), new AsyncFusionEngine(new EKFModel(new FusionConfig()))).CompassBiasGuard,
                            Is.Null, "vychozi konfigurace bez biasu kompasu");
                Assert.That(new DefaultMeasurementMapper(bc).CompassBiasGuard, Is.Null, "bez enginu neni z ceho cist stav");
                Assert.That(new DefaultMeasurementMapper(bc, new AsyncFusionEngine(new EKFModel(bc))).CompassBiasGuard.DropHeading,
                            Is.True, "pojistka je vychozi");
                Assert.That(new FusionConfig().CompassBiasAlarmDrop, Is.True);
                Assert.That(ARBot.Common.Configuration.ParamRegistry.EkfCompassAlarmDrop.Value, Is.True);
            });
        }
    }
}
