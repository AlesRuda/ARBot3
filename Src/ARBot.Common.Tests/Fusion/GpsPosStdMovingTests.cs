using System;
using System.Collections.Generic;
using System.Linq;
using ARBot.Common.Common;
using ARBot.Common.Configuration;
using ARBot.Common.Coordinates;
using ARBot.Common.Devices;
using ARBot.Common.Fusion;
using ARBot.Common.Runtime;

namespace ARBot.Common.Tests.Fusion
{
    /// <summary>
    /// Sigma polohy z GPS za jizdy (<c>gpsposstdmoving=</c>, <see cref="FusionConfig.GpsPosStdMoving"/>)
    /// a inicializace se sigmou krat DOP (<see cref="FusionConfig.GpsInitStdByDop"/>). Hlida, ze vychozi
    /// konfigurace dava tentyz proud merenii jako do 26. 11. 2026, ze „jede“ plati jen pri dolozene jizde
    /// (kola nebo GPS rychlost) a ze sledovani kol nezmeni odometrii (zadne <c>Odo/still</c> bez
    /// <c>ekfstill=</c>). Registr: <c>lok-gps-vyssi-duvera-za-jizdy</c>.
    /// </summary>
    public class GpsPosStdMovingTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        private const double LatDeg = 49.2103, LonDeg = 16.5991;
        private const double Dop = 1.4;

        private static FusionConfig Cfg(double moving) => new FusionConfig
        {
            GeoReference = new GeoReference(LLA.FromDegrees(LatDeg, LonDeg)),
            GpsPosStd = 30,
            GpsPosStdMoving = moving,
        };

        private static GPSState Gps(DateTime t, double? speed = null) => new GPSState
        {
            Latitude = Conversions.Deg2Rad(LatDeg),
            Longitude = Conversions.Deg2Rad(LonDeg),
            Quality = GPSState.FixQuality.GpsFix,
            NumberOfSatellites = 9,
            Hdop = Dop,
            Speed = speed,
            TimeStamp = t,
        };

        private static MotorStateBase Odo(double v, DateTime t)
            => new MotorStateBase(false, 0, 0, 24, 0, 0, v, v) { TimeStamp = t };

        /// <summary>Kola s rychlosti <paramref name="v"/> po 10 ms od <paramref name="od"/> do <paramref name="do_"/> [s].</summary>
        private static void Kola(DefaultMeasurementMapper m, double v, double od, double do_, List<IMeasurement> out_ = null)
        {
            for (double s = od; s <= do_ + 1e-9; s += 0.01)
                foreach (var x in m.ToMeasurements(Odo(v, T0.AddSeconds(s))))
                    out_?.Add(x);
        }

        private static double SigmaFixu(DefaultMeasurementMapper m, GPSState g)
        {
            var pos = m.ToMeasurements(g).OfType<PositionMeasurement>().Single();
            return Math.Sqrt(pos.NoiseCovariance[0, 0]);
        }

        [Test]
        public void Parametr_JeVRegistru_AVychoziJeVypnuto()
        {
            Assert.That(ParamRegistry.GpsPosStdMoving.Name, Is.EqualTo("gpsposstdmoving"));
            Assert.That(ParamRegistry.GpsPosStdMoving.Value, Is.EqualTo(new FusionConfig().GpsPosStdMoving).Within(1e-12));
            Assert.That(new FusionConfig().GpsPosStdMoving, Is.EqualTo(0));
            Assert.That(new FusionConfig().GpsInitStdByDop, Is.False);
        }

        [Test]
        public void Vypnuto_ZaJizdyDostaneFixGpsPosStd()
        {
            var m = new DefaultMeasurementMapper(Cfg(0));
            Kola(m, 1.0, 0, 2);
            Assert.That(SigmaFixu(m, Gps(T0.AddSeconds(2), speed: 1.0)), Is.EqualTo(30 * Dop).Within(1e-9));
        }

        [Test]
        public void Zapnuto_KolaSeToci_SigmaZaJizdy()
        {
            var m = new DefaultMeasurementMapper(Cfg(10));
            Kola(m, 0.8, 0, 2);
            Assert.That(SigmaFixu(m, Gps(T0.AddSeconds(2))), Is.EqualTo(10 * Dop).Within(1e-9));
        }

        [Test]
        public void Zapnuto_KolaStojiDeleNezMinimum_SigmaVeStani()
        {
            var m = new DefaultMeasurementMapper(Cfg(10));
            Kola(m, 0.8, 0, 1);
            Kola(m, 0, 1.01, 3);
            Assert.That(SigmaFixu(m, Gps(T0.AddSeconds(3))), Is.EqualTo(30 * Dop).Within(1e-9));
        }

        [Test]
        public void Zapnuto_TesnePoZastaveni_PoradSigmaZaJizdy()
        {
            // Kola stoji 0,2 s < StillMinDurationSec 0,5 s: telo dojizdi, robot se jeste posouva.
            var m = new DefaultMeasurementMapper(Cfg(10));
            Kola(m, 0.8, 0, 1);
            Kola(m, 0, 1.01, 1.2);
            Assert.That(SigmaFixu(m, Gps(T0.AddSeconds(1.2))), Is.EqualTo(10 * Dop).Within(1e-9));
        }

        [Test]
        public void Zapnuto_KolaStoji_AleGpsRychlostNadPrahem_SigmaZaJizdy()
        {
            // Davka nulovych rychlosti kol za jizdy nebo prenaseny robot: rozhodne GPS rychlost.
            var m = new DefaultMeasurementMapper(Cfg(10));
            Kola(m, 0, 0, 3);
            Assert.That(SigmaFixu(m, Gps(T0.AddSeconds(3), speed: 0.6)), Is.EqualTo(10 * Dop).Within(1e-9));
            Assert.That(SigmaFixu(m, Gps(T0.AddSeconds(3.1), speed: 0.1)), Is.EqualTo(30 * Dop).Within(1e-9));
        }

        [Test]
        public void Zapnuto_BezKol_SigmaVeStani()
        {
            var m = new DefaultMeasurementMapper(Cfg(10));
            Assert.That(SigmaFixu(m, Gps(T0.AddSeconds(1))), Is.EqualTo(30 * Dop).Within(1e-9),
                        "o kolech nic nevime -> dnesni sigma, ne duvera za jizdy");
        }

        [Test]
        public void Zapnuto_ZastaraleKola_SigmaVeStani()
        {
            var m = new DefaultMeasurementMapper(Cfg(10));
            Kola(m, 0.8, 0, 1);
            Assert.That(SigmaFixu(m, Gps(T0.AddSeconds(1.6))), Is.EqualTo(30 * Dop).Within(1e-9),
                        "posledni vzorek kol starsi nez 0,5 s -> vypadek jednotky, ne jizda");
        }

        [Test]
        public void Zapnuto_OdometrieBezOdoStill_ProudKolBezeZmeny()
        {
            var vyp = new List<IMeasurement>(); var zap = new List<IMeasurement>();
            var a = new DefaultMeasurementMapper(Cfg(0));
            var b = new DefaultMeasurementMapper(Cfg(10));
            Kola(a, 0.5, 0, 1, vyp); Kola(a, 0, 1.01, 3, vyp);
            Kola(b, 0.5, 0, 1, zap); Kola(b, 0, 1.01, 3, zap);
            Assert.That(zap.Select(x => x.Source), Is.EqualTo(vyp.Select(x => x.Source)));
            Assert.That(zap.Any(x => x.Source == "Odo/still"), Is.False, "Odo/still jen s ekfstill=");
            for (int i = 0; i < vyp.Count; i++)
                Assert.That(zap[i].Value[0], Is.EqualTo(vyp[i].Value[0]));
        }

        [Test]
        public void InicializaceSeSigmouKratDop_JenKdyzZapnuto()
        {
            foreach (bool dop in new[] { false, true })
            {
                var cfg = Cfg(10); cfg.GpsInitStdByDop = dop;
                var engine = new AsyncFusionEngine(new EKFModel(cfg));
                var m = new DefaultMeasurementMapper(cfg, engine);
                foreach (var x in m.ToMeasurements(Gps(T0))) engine.Enqueue(x);
                Assert.That(engine.IsPositionInitialized, Is.True);
                double ocekavano = dop ? 30 * Dop : 30;
                Assert.That(engine.Model.P[EKFModel.IX, EKFModel.IX], Is.EqualTo(ocekavano * ocekavano).Within(1e-6));
            }
        }
    }
}
