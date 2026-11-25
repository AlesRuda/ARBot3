using System;
using System.Collections.Generic;
using System.Linq;
using ARBot.Common.Coordinates;
using ARBot.Common.Devices;
using ARBot.Common.Diagnostics;
using ARBot.Common.Fusion;
using ARBot.Common.Logs;
using NUnit.Framework;

namespace ARBot.Common.Tests.Diagnostics
{
    /// <summary>
    /// Hlidac rozchodu GPS s pozou (<see cref="GpsDivergenceDetector"/>, tema lok-gps-rozchod-s-pozou):
    /// median rozdilu fix - poza za okno, alarm po drzeni nad prahem, konec s hysterezi, odolnost proti
    /// uletum fixu, reset pri inicializaci polohy a znamenka podelne / pricne slozky.
    /// </summary>
    [TestFixture]
    public class GpsDivergenceMonitorTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 11, 25, 10, 0, 0);

        private static FusionConfig Fuze() => new FusionConfig { GeoReference = GeoReference.FromDegrees(50.0, 14.4) };

        // Robot jede rovne na vychod 1 m/s; stav fuze 10 Hz, fix 10 Hz o 50 ms posunuty (interpolace).
        // posun(t) = (dx, dy) fixu proti poze [m], sum(t, i) = dalsi pricteny posun.
        private static List<string> Jizda(GpsDivergenceDetector det, double odS, double doS,
                                          Func<double, (double X, double Y)> posun,
                                          Func<double, int, (double X, double Y)> sum = null,
                                          Func<double, (double X, double Y)> poza = null,
                                          GPSState.FixQuality kvalita = GPSState.FixQuality.GpsFix, int druzic = 12)
        {
            var radky = new List<string>();
            var geo = Fuze().GeoReference;
            for (int i = 0; ; i++)
            {
                // Cas z indexu, ne scitanim po 0,1 s (zaokrouhleni by posouvalo hranice o vzorek).
                double t = odS + i * 0.1;
                if (t >= doS - 1e-9) break;
                var p = poza?.Invoke(t) ?? (t, 0.0);
                det.Feed(new RobotStateMsg { X = p.X, Y = p.Y, Theta = 0, V = 1, TimeStamp = T0.AddSeconds(t) }, radky);
                double tf = t + 0.05;
                var pf = poza?.Invoke(tf) ?? (tf, 0.0);
                var o = posun(tf);
                var s = sum?.Invoke(tf, i) ?? (0, 0);
                var lla = geo.ToLLA(pf.X + o.X + s.X, pf.Y + o.Y + s.Y);
                det.Feed(new GPSState
                {
                    Latitude = lla.Latitude, Longitude = lla.Longitude, Quality = kvalita,
                    NumberOfSatellites = druzic, Hdop = 1.6, TimeStamp = T0.AddSeconds(tf),
                }, radky);
            }
            return radky;
        }

        [Test]
        public void SoubeznaUlice_HlasiPoOknuADrzeni()
        {
            var det = new GpsDivergenceDetector(Fuze());
            var radky = Jizda(det, 0, 200, t => t >= 60 ? (0, -24) : (0, 0));

            Assert.That(radky.Count, Is.EqualTo(1), string.Join("\n", radky));
            Assert.That(radky[0], Does.Contain("24.0 m"));
            Assert.That(radky[0], Does.Contain("vpravo"));
            Assert.That(det.Active, Is.True);
            // Median se preklopi v pulce okna (15 s), pak 30 s drzeni.
            var r = det.Reading(det.LastEval);
            Assert.That(r.Valid && r.Active, Is.True);
            Assert.That(r.CrossM, Is.EqualTo(-24).Within(0.01));
            Assert.That(r.AlongM, Is.EqualTo(0).Within(0.01));
            Assert.That(r.ActiveSec, Is.EqualTo(200 - 60 - 15).Within(1.0));
            Assert.That(r.Text, Does.Contain("vpravo"));
        }

        [Test]
        public void SoubeznaUlice_ZacatekPresneZaOknoADrzeni()
        {
            var det = new GpsDivergenceDetector(Fuze());
            Jizda(det, 0, 104, t => t >= 60 ? (0, 24) : (0, 0));
            Assert.That(det.Active, Is.False);
            Jizda(det, 104, 107, t => (0, 24));
            Assert.That(det.Active, Is.True);
        }

        [Test]
        public void PodelnyPosun_GpsPredPozou()
        {
            var det = new GpsDivergenceDetector(Fuze());
            var radky = Jizda(det, 0, 120, t => (15, 0));
            Assert.That(radky.Count, Is.EqualTo(1));
            Assert.That(radky[0], Does.Contain("15.0 m pred"));
            Assert.That(det.Reading(det.LastEval).AlongM, Is.EqualTo(15).Within(0.01));
        }

        [Test]
        public void SumGpsPodPrahem_Nehlasi()
        {
            var det = new GpsDivergenceDetector(Fuze());
            var rnd = new Random(7);
            // Pomaly posun 6 m (korelovana chyba GPS) a bily sum 3 m na kazdem fixu.
            var radky = Jizda(det, 0, 600, t => (6 * Math.Sin(t / 60.0), 4 * Math.Cos(t / 45.0)),
                              (t, i) => (3 * Gauss(rnd), 3 * Gauss(rnd)));
            Assert.That(radky, Is.Empty);
            Assert.That(det.Reading(det.LastEval).Valid, Is.True);
        }

        [Test]
        public void UletyFixu_MedianNehlasi()
        {
            var det = new GpsDivergenceDetector(Fuze());
            // Kazdy treti fix 200 m vedle - prumer by vysel ~67 m, median zustane u nuly.
            var radky = Jizda(det, 0, 300, t => (0, 0), (t, i) => i % 3 == 0 ? (200, 0) : (0, 0));
            Assert.That(radky, Is.Empty);
            Assert.That(det.Reading(det.LastEval).DistM, Is.LessThan(1));
        }

        [Test]
        public void KonecAlarmu_PoOknuAOffSec()
        {
            var det = new GpsDivergenceDetector(Fuze());
            var radky = Jizda(det, 0, 120, t => (0, 24));
            Assert.That(det.Active, Is.True);
            radky.AddRange(Jizda(det, 120, 300, t => (0, 0)));
            Assert.That(det.Active, Is.False);
            Assert.That(radky.Count, Is.EqualTo(2));
            Assert.That(radky[1], Does.Contain("skoncil"));
        }

        [Test]
        public void SkokPozy_UkonciAlarmAZahodiOkno()
        {
            var det = new GpsDivergenceDetector(Fuze());
            var radky = Jizda(det, 0, 120, t => (0, 24));
            Assert.That(det.Active, Is.True);
            // Nova inicializace polohy: poza skoci o 100 m, fixy uz s pozou souhlasi.
            radky.AddRange(Jizda(det, 120, 130, t => (0, 0), poza: t => (t + 100, 0)));
            Assert.That(det.Active, Is.False);
            Assert.That(radky[1], Does.Contain("skok pozy"));
            // Po resetu se 5 s nevyhodnocuje a okno se plni znovu.
            Assert.That(det.WindowCount, Is.LessThan(60));
        }

        [Test]
        public void PomalaKorekce_NeniSkok()
        {
            var det = new GpsDivergenceDetector(Fuze());
            // Koridor posouva pozu nejvys 0,5 m/s - zadny reset, alarm trva.
            Jizda(det, 0, 120, t => (0, 24));
            var radky = Jizda(det, 120, 140, t => (0, 24), poza: t => (t, 0.5 * (t - 120)));
            Assert.That(radky.Any(r => r.Contains("skok")), Is.False);
            Assert.That(det.Active, Is.True);
        }

        [Test]
        public void CasZpet_Reset()
        {
            var det = new GpsDivergenceDetector(Fuze());
            Jizda(det, 0, 120, t => (0, 24));
            var radky = Jizda(det, 10, 12, t => (0, 24));
            Assert.That(det.Active, Is.False);
            Assert.That(radky[0], Does.Contain("cas zpet"));
        }

        [Test]
        public void FixyMimoBranu_SeNepocitaji()
        {
            var det = new GpsDivergenceDetector(Fuze());
            Assert.That(Jizda(det, 0, 120, t => (0, 24), kvalita: GPSState.FixQuality.Invalid), Is.Empty);
            Assert.That(det.WindowCount, Is.EqualTo(0));
            Assert.That(Jizda(det, 120, 240, t => (0, 24), druzic: 3), Is.Empty);
            Assert.That(det.WindowCount, Is.EqualTo(0));
        }

        [Test]
        public void BezGeoReference_NicNevyhodnoti()
        {
            var det = new GpsDivergenceDetector(new FusionConfig());
            Assert.That(Jizda(det, 0, 120, t => (0, 24)), Is.Empty);
            Assert.That(det.LastEval, Is.EqualTo(default(DateTime)));
        }

        [Test]
        public void Odecet_ZestarneBezFixu()
        {
            var det = new GpsDivergenceDetector(Fuze());
            Jizda(det, 0, 60, t => (0, 3));
            var t = det.LastEval;
            Assert.That(det.Reading(t).Valid, Is.True);
            Assert.That(det.Reading(t).DistM, Is.EqualTo(3).Within(0.01));
            Assert.That(det.Reading(t.AddSeconds(det.Config.StaleSec + 0.5)).Valid, Is.False);
        }

        [Test]
        public void PrahNaDop_ZvedaPrah()
        {
            var det = new GpsDivergenceDetector(Fuze(), new GpsDivergenceConfig { OnPerDopM = 10 });
            // DOP 1,6 x 10 m = 16 m > 12 m posunu.
            Assert.That(Jizda(det, 0, 120, t => (0, 12)), Is.Empty);
            Assert.That(det.Reading(det.LastEval).ThresholdM, Is.EqualTo(16).Within(1e-9));
        }

        [Test]
        public void Monitor_HlasiPresReportAZastaveniUkonci()
        {
            var hlasky = new List<string>();
            var mon = new GpsDivergenceMonitor(Fuze(), report: hlasky.Add);
            var geo = Fuze().GeoReference;
            for (int i = 0; i < 1200; i++)
            {
                double t = i * 0.1;
                mon.Process(new RobotStateMsg { X = t, Y = 0, Theta = 0, TimeStamp = T0.AddSeconds(t) });
                var lla = geo.ToLLA(t, 24);
                mon.Process(new GPSState
                {
                    Latitude = lla.Latitude, Longitude = lla.Longitude, Quality = GPSState.FixQuality.GpsFix,
                    NumberOfSatellites = 12, Hdop = 1.6, TimeStamp = T0.AddSeconds(t),
                });
            }
            Assert.That(hlasky.Count, Is.EqualTo(1));
            Assert.That(mon.Read(T0.AddSeconds(120)).Active, Is.True);
            Assert.That(mon.Read(T0.AddSeconds(120)).Text, Does.Contain("vlevo"));

            // Zastaveni stupne (OnStopped) probihajici alarm ukonci a ohlasi.
            mon.Start();
            mon.Stop();
            Assert.That(hlasky.Count, Is.EqualTo(2));
            Assert.That(hlasky[1], Does.Contain("runtime se zastavuje"));
            Assert.That(mon.Read(T0.AddSeconds(120)).Active, Is.False);
        }

        [Test]
        public void MezeraVeFixech_PreruseDrzeni()
        {
            var det = new GpsDivergenceDetector(Fuze());
            // Vylet GPS o 12 m (17 s), median se preklopi v pulce okna; pak 27 s brana odmita vsechno
            // a po mezere uz GPS sedi. Bez preruseni drzeni by mezera „drzela nad prahem" a alarm by
            // vznikl jen ze starych vzorku.
            var radky = Jizda(det, 0, 60, t => (0, 0));
            radky.AddRange(Jizda(det, 60, 77, t => (0, 12)));
            radky.AddRange(Jizda(det, 77, 104, t => (0, 12), kvalita: GPSState.FixQuality.Invalid));
            radky.AddRange(Jizda(det, 104, 200, t => (0, 0)));
            Assert.That(radky, Is.Empty, string.Join(" | ", radky));
        }

        [Test]
        public void BeziciAlarm_PresVypadekGps_ZustaneNaStranceAKonciAzPoDatech()
        {
            var det = new GpsDivergenceDetector(Fuze());
            var radky = Jizda(det, 0, 120, t => (0, 24));
            Assert.That(det.Active, Is.True);
            radky.AddRange(Jizda(det, 120, 180, t => (0, 24), kvalita: GPSState.FixQuality.Invalid));
            var r = det.Reading(T0.AddSeconds(180));
            Assert.That(r.Active, Is.True);
            Assert.That(r.Valid, Is.False);
            Assert.That(r.Text, Does.Contain("bez čerstvých fixů"));
            // Po vypadku: okno se plni 20 s, pak 30 s pod 6 m.
            radky.AddRange(Jizda(det, 180, 225, t => (0, 0)));
            Assert.That(det.Active, Is.True);
            radky.AddRange(Jizda(det, 225, 240, t => (0, 0)));
            Assert.That(det.Active, Is.False);
            Assert.That(radky.Count, Is.EqualTo(2), string.Join(" | ", radky));
        }

        [Test]
        public void SkokPozyPoMezereStavu_Reset()
        {
            var det = new GpsDivergenceDetector(Fuze());
            var radky = Jizda(det, 0, 120, t => (0, 24));
            Assert.That(det.Active, Is.True);
            // 5 s bez stavu fuze a bez fixu, pak poza o 100 m jinde (inicializace polohy).
            radky.AddRange(Jizda(det, 125, 130, t => (0, 0), poza: t => (t + 100, 0)));
            Assert.That(det.Active, Is.False);
            Assert.That(radky[1], Does.Contain("skok pozy"));
        }

        private static double Gauss(Random r)
            => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());
    }
}
