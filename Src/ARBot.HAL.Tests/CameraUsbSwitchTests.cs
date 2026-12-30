using System;
using System.Collections.Generic;
using System.Linq;
using ARBot.HAL.Devices.Camera;
using NUnit.Framework;

namespace ARBot.HAL.Tests
{
    /// <summary>
    /// <see cref="CameraUsbSwitch"/> (<c>camerausb=</c>): prepina jen kdyz je potreba, neztrati kameru
    /// a selhani neshodi start. Chovani portu je podle mereni na robotu 30. 12. 2026
    /// (registr <c>hw-gps-slaba-po-prestavbe</c>).
    /// </summary>
    public class CameraUsbSwitchTests
    {
        /// <summary>Dve kamery; po povoleni portu zustane kamera na USB 2, dokud neprijde reset.</summary>
        private sealed class Porty : ICameraUsbPorts
        {
            public readonly Dictionary<string, int> Rychlost = new() { ["p2"] = 5000, ["p8"] = 5000 };
            public readonly HashSet<string> Vypnute = new();
            public bool MaUsb2 = true, Selze, ResetFunguje = true;
            public int Zapisu, Resetu, Ms;

            public IReadOnlyList<KameraUsb> Kamery() => Rychlost.Select(r => new KameraUsb(r.Key, r.Value, MaUsb2)).ToList();
            public IReadOnlyList<string> VypnutePorty() => Vypnute.ToList();
            public void NastavPort(string port, bool povolen)
            {
                if (Selze) throw new InvalidOperationException("bez prav");
                Zapisu++;
                if (povolen) { Vypnute.Remove(port); if (!Rychlost.ContainsKey(port)) Rychlost[port] = 5000; }
                else { Vypnute.Add(port); Rychlost[port] = 480; }
            }
            public void ResetKameryNaUsb2()
            {
                Resetu++;
                if (ResetFunguje) Rychlost[Rychlost.First(r => r.Value == 480 && !Vypnute.Contains(r.Key)).Key] = 5000;
            }
            public long CasMs => Ms;
            public void Cekej(int ms) => Ms += ms;
        }

        [Test]
        public void TamAZpet_ObeKamery()
        {
            var p = new Porty();
            Assert.That(CameraUsbSwitch.Apply(true, p), Is.True);
            Assert.That(p.Rychlost.Values, Is.All.EqualTo(480));
            Assert.That(CameraUsbSwitch.Apply(false, p), Is.True);
            Assert.That(p.Rychlost.Values, Is.All.EqualTo(5000));
            Assert.That(p.Vypnute, Is.Empty);
            Assert.That(p.Resetu, Is.EqualTo(2), "resetuje se po jedne");
        }

        /// <summary>Kamera, ktera pri prepnuti usnula, zmizi ze sbernice; dalsi start ji musi najit.</summary>
        [Test]
        public void ZtraceneKamery_SeVrati([Values] bool usb2)
        {
            var p = new Porty();
            p.Rychlost.Clear();
            p.Vypnute.UnionWith(new[] { "p2", "p8" });
            Assert.That(CameraUsbSwitch.Apply(usb2, p), Is.True);
            Assert.That(p.Rychlost.Values, Is.EqualTo(usb2 ? new[] { 480, 480 } : new[] { 5000, 5000 }));
        }

        [Test]
        public void ZadnaKamera_NeniUspech()
        {
            var p = new Porty();
            p.Rychlost.Clear();
            Assert.That(CameraUsbSwitch.Apply(true, p), Is.False);
        }

        [Test]
        public void KdyzUzJsouNaMiste_NicSeNedela()
        {
            var p = new Porty();
            CameraUsbSwitch.Apply(true, p);
            int zapisu = p.Zapisu, ms = p.Ms;
            Assert.That(CameraUsbSwitch.Apply(true, p), Is.True);
            Assert.That((p.Zapisu, p.Ms), Is.EqualTo((zapisu, ms)));
        }

        [Test]
        public void Usb3_KameraSpadlaSama_SeNeresetuje()
        {
            var p = new Porty();
            p.Rychlost["p2"] = 480;
            Assert.That(CameraUsbSwitch.Apply(false, p), Is.False);
            Assert.That((p.Resetu, p.Ms), Is.EqualTo((0, 0)));
        }

        [Test]
        public void BezDvojceUsb2_SePortNevypne()
        {
            var p = new Porty { MaUsb2 = false };
            Assert.That(CameraUsbSwitch.Apply(true, p), Is.False);
            Assert.That(p.Vypnute, Is.Empty);
        }

        [Test]
        public void SelhaniZapisu_NeshodiStart()
            => Assert.That(CameraUsbSwitch.Apply(true, new Porty { Selze = true }), Is.False);

        [Test]
        public void ResetNezabere_CekaniMaStrop()
        {
            var p = new Porty();
            CameraUsbSwitch.Apply(true, p);
            p.Ms = 0;
            p.ResetFunguje = false;
            Assert.That(CameraUsbSwitch.Apply(false, p, 14000), Is.False);
            Assert.That(p.Ms, Is.LessThanOrEqualTo(14000));
        }

        [Test]
        public void VyzadaneUsb2_VLoguNeniPorucha()
        {
            Assert.That(UsbLinkCheck.Popis("2.1", chceUsb2: true), Does.Not.Contain("POZOR"));
            Assert.That(UsbLinkCheck.Popis("2.1"), Does.Contain("POZOR"));
            Assert.That(UsbLinkCheck.Popis("3.2", chceUsb2: true), Does.Contain("POZOR"));
        }
    }
}
