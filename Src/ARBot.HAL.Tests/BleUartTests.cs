using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ARBot.Common.Devices;
using ARBot.HAL.Devices.Ble;
using ARBot.HAL.Devices.Bms;

namespace ARBot.HAL.Tests
{
    /// <summary>
    /// BMS pres Bluetooth LE: <see cref="BleUart"/> nad nahradnim spojenim - skladani notifikaci,
    /// line pripojeni s pauzou, ztrata spojeni, zastaveni - a driver <see cref="JbdBms"/> nad nim se
    /// skutecnymi ramci DP04S007 rozsekanymi po 20 B jako z BMS (hw-bms-jbd-driver).
    /// </summary>
    public class BleUartTests
    {
        private sealed class FakeLink : IBleLink
        {
            public string Address => "A5:C2:3A:5A:C0:B4";
            public string ConnectDetail => "";
            public bool IsConnected { get; set; }
            public int Connects;
            public int Disconnects;
            public bool Disposed;
            public Func<CancellationToken, bool> OnConnect = _ => true;
            public Func<byte[], IEnumerable<byte[]>?> Odpovez = _ => null;
            public readonly List<byte[]> Zapsano = new List<byte[]>();
            public event Action<byte[]>? Received;
            public event Action? Disconnected;

            public void Connect(CancellationToken ct)
            {
                Connects++;
                if (!OnConnect(ct)) throw new InvalidOperationException("nenalezena");
                IsConnected = true;
            }

            public void Disconnect()
            {
                Disconnects++;
                IsConnected = false;
            }

            public void Write(byte[] data)
            {
                if (!IsConnected) throw new InvalidOperationException("nepripojeno");
                Zapsano.Add(data.ToArray());
                var o = Odpovez(data);
                if (o != null) foreach (var c in o) Received?.Invoke(c);
            }

            public void Notify(byte[] d) => Received?.Invoke(d);

            public void Spadni()
            {
                IsConnected = false;
                Disconnected?.Invoke();
            }

            public void Dispose() => Disposed = true;
        }

        private sealed class TestBms : JbdBms
        {
            public TestBms(IUart uart, List<string>? hlasky = null)
                : base(uart, perioda: TimeSpan.Zero, odpovedDo: TimeSpan.FromMilliseconds(300),
                       start: false, report: s => hlasky?.Add(s)) { }
            public BmsState Zmer() => GetMeasurement();
        }

        /// <summary>Ramec po kusech jako notifikace BMS (MTU 23 -> 20 B uzitecnych dat).</summary>
        private static IEnumerable<byte[]> Po20(byte[] ramec)
        {
            for (int i = 0; i < ramec.Length; i += 20)
                yield return ramec.Skip(i).Take(20).ToArray();
        }

        private static IEnumerable<byte[]>? SkutecnaBms(byte[] dotaz) => dotaz[2] switch
        {
            0x03 => Po20(JbdProtocolTests.SkutecnyZakladni),
            0x04 => Po20(JbdProtocolTests.SkutecneClanky),
            _ => null,
        };

        private sealed class Hodiny
        {
            public DateTime Ted = new DateTime(2026, 12, 22, 12, 0, 0);
            public DateTime Now() => Ted;
        }

        [Test]
        public void Read_SkladaNotifikaceVPoradi()
        {
            var link = new FakeLink { IsConnected = true };
            using var u = new BleUart(link, report: _ => { }) { ReadTimeout = 0 };
            link.Notify(new byte[] { 1, 2, 3 });
            link.Notify(new byte[] { 4, 5 });

            var b = new byte[10];
            int n = u.Read(b, 0, 4);
            int m = u.Read(b, 4, 10 - 4);

            Assert.That(n, Is.EqualTo(4));
            Assert.That(m, Is.EqualTo(1));
            Assert.That(b.Take(5), Is.EqualTo(new byte[] { 1, 2, 3, 4, 5 }));
        }

        [Test]
        public void Read_BezDat_VratiNulaPoTimeoutu()
        {
            using var u = new BleUart(new FakeLink { IsConnected = true }, report: _ => { }) { ReadTimeout = 50 };
            var t = DateTime.UtcNow;
            Assert.That(u.Read(new byte[4], 0, 4), Is.EqualTo(0));
            Assert.That(DateTime.UtcNow - t, Is.GreaterThanOrEqualTo(TimeSpan.FromMilliseconds(40)));
        }

        [Test]
        public void Read_PrijdouDataBehemCekani_Vrati()
        {
            var link = new FakeLink { IsConnected = true };
            using var u = new BleUart(link, report: _ => { }) { ReadTimeout = 2000 };
            var t = Task.Run(() => u.Read(new byte[4], 0, 4));
            Thread.Sleep(50);
            link.Notify(new byte[] { 7 });
            Assert.That(t.Wait(1000), Is.True);
            Assert.That(t.Result, Is.EqualTo(1));
        }

        [Test]
        public void Pripojuje_AzPrvnimZapisem()
        {
            var link = new FakeLink();
            var hlasky = new List<string>();
            using var u = new BleUart(link, report: hlasky.Add);

            Assert.That(link.Connects, Is.EqualTo(0), "konstruktor se nepripojuje");
            Assert.That(u.IsOpen, Is.False);
            u.Write(new byte[] { 0xDD });

            Assert.That(link.Connects, Is.EqualTo(1));
            Assert.That(u.IsOpen, Is.True);
            Assert.That(link.Zapsano.Single(), Is.EqualTo(new byte[] { 0xDD }));
            Assert.That(hlasky.Single(), Does.Contain("pripojeno k A5:C2:3A:5A:C0:B4"));
        }

        [Test]
        public void NeuspesnePripojeni_PauzaSeZdvojnasobujeAzKeStropu()
        {
            var link = new FakeLink { OnConnect = _ => false };
            var h = new Hodiny();
            using var u = new BleUart(link, prvniPauza: TimeSpan.FromSeconds(5), maxPauza: TimeSpan.FromSeconds(12),
                                      report: _ => { }, hodiny: h.Now);
            var dotaz = new byte[] { 0xDD };

            u.Write(dotaz);                       // pokus 1, pak pauza 5 s
            Assert.That(link.Connects, Is.EqualTo(1));
            h.Ted += TimeSpan.FromSeconds(4.9);
            u.Write(dotaz);
            Assert.That(link.Connects, Is.EqualTo(1), "v pauze se nepripojuje");
            h.Ted += TimeSpan.FromSeconds(0.2);
            u.Write(dotaz);                       // pokus 2, pak pauza 10 s
            Assert.That(link.Connects, Is.EqualTo(2));
            h.Ted += TimeSpan.FromSeconds(9.9);
            u.Write(dotaz);
            Assert.That(link.Connects, Is.EqualTo(2));
            h.Ted += TimeSpan.FromSeconds(0.2);
            u.Write(dotaz);                       // pokus 3, pak pauza 12 s (strop, ne 20)
            Assert.That(link.Connects, Is.EqualTo(3));
            h.Ted += TimeSpan.FromSeconds(12.1);
            u.Write(dotaz);
            Assert.That(link.Connects, Is.EqualTo(4));
            Assert.That(link.Zapsano, Is.Empty, "bez spojeni se nic nezapsalo");
        }

        [Test]
        public void UspesnePripojeni_VratiPauzuNaZacatek()
        {
            int pokus = 0;
            var link = new FakeLink { OnConnect = _ => ++pokus >= 3 };
            var h = new Hodiny();
            using var u = new BleUart(link, prvniPauza: TimeSpan.FromSeconds(5), report: _ => { }, hodiny: h.Now);

            u.Write(new byte[] { 1 });            // selze, pauza 5
            h.Ted += TimeSpan.FromSeconds(6);
            u.Write(new byte[] { 1 });            // selze, pauza 10
            h.Ted += TimeSpan.FromSeconds(11);
            u.Write(new byte[] { 1 });            // povede se
            Assert.That(u.IsOpen, Is.True);

            link.Spadni();
            link.OnConnect = _ => false;
            u.Write(new byte[] { 1 });            // po ztrate hned, selze -> pauza zase 5 s
            Assert.That(link.Connects, Is.EqualTo(4));
            h.Ted += TimeSpan.FromSeconds(5.1);
            u.Write(new byte[] { 1 });
            Assert.That(link.Connects, Is.EqualTo(5), "pauza zacina znovu od prvni");
        }

        [Test]
        public void ZtrataSpojeni_PriDalsimZapisuSePripojiHned()
        {
            var link = new FakeLink();
            var hlasky = new List<string>();
            var h = new Hodiny();
            using var u = new BleUart(link, report: hlasky.Add, hodiny: h.Now);
            u.Write(new byte[] { 1 });

            link.Spadni();
            Assert.That(u.IsOpen, Is.False);
            u.Write(new byte[] { 2 });

            Assert.That(link.Connects, Is.EqualTo(2));
            Assert.That(link.Zapsano.Count, Is.EqualTo(2));
            Assert.That(hlasky.Count(s => s.Contains("ztraceno")), Is.EqualTo(1));
        }

        [Test]
        public void OdpojeniPoNeuspesnemPokusu_NevynulujePauzu()
        {
            // Implementace muze po vlastnim Disconnect ohlasit i udalost - pauza musi platit dal.
            var link = new FakeLink { OnConnect = _ => false };
            var h = new Hodiny();
            var hlasky = new List<string>();
            using var u = new BleUart(link, report: hlasky.Add, hodiny: h.Now);
            u.Write(new byte[] { 1 });
            link.Spadni();
            u.Write(new byte[] { 1 });

            Assert.That(link.Connects, Is.EqualTo(1));
            Assert.That(hlasky, Has.None.Contains("ztraceno"), "spojeni nikdy nestalo");
        }

        [Test]
        public void ChybaZapisu_SpojeniSeZahodiAPriDalsimSePripoji()
        {
            var link = new FakeLink();
            var h = new Hodiny();
            using var u = new BleUart(link, report: _ => { }, hodiny: h.Now);
            u.Write(new byte[] { 1 });
            link.Odpovez = _ => throw new InvalidOperationException("WriteValue selhal");

            u.Write(new byte[] { 2 });
            Assert.That(u.IsOpen, Is.False);
            Assert.That(link.Disconnects, Is.EqualTo(1));

            link.Odpovez = _ => null;
            u.Write(new byte[] { 3 });
            Assert.That(link.Connects, Is.EqualTo(2));
        }

        [Test]
        public void CancelRead_UkonciCekajiciCteni()
        {
            using var u = new BleUart(new FakeLink { IsConnected = true }, report: _ => { }) { ReadTimeout = -1 };
            var t = Task.Run(() => u.Read(new byte[4], 0, 4));
            Thread.Sleep(50);
            u.CancelRead();
            Assert.That(t.Wait(1000), Is.True);
            Assert.That(t.Result, Is.EqualTo(0));
        }

        [Test]
        public void CancelRead_PrerusiPripojovani_BezPauzy()
        {
            var link = new FakeLink
            {
                OnConnect = ct =>
                {
                    ct.WaitHandle.WaitOne(5000);
                    ct.ThrowIfCancellationRequested();
                    return true;
                },
            };
            var h = new Hodiny();
            using var u = new BleUart(link, report: _ => { }, hodiny: h.Now);
            var t = Task.Run(() => u.Write(new byte[] { 1 }));
            Thread.Sleep(50);
            u.CancelRead();
            Assert.That(t.Wait(1000), Is.True, "zastaveni nesmi cekat na pripojeni");

            link.OnConnect = _ => true;
            u.Write(new byte[] { 2 });
            Assert.That(link.Connects, Is.EqualTo(2), "zruseni neni porucha - zadna pauza");
            Assert.That(u.IsOpen, Is.True);
        }

        [Test]
        public void Dispose_OdpojiAUvolniSpojeni()
        {
            var link = new FakeLink();
            var u = new BleUart(link, report: _ => { });
            u.Write(new byte[] { 1 });
            u.Dispose();

            Assert.That(link.IsConnected, Is.False);
            Assert.That(link.Disposed, Is.True);
            Assert.That(u.IsOpen, Is.False);
            u.Write(new byte[] { 2 });
            Assert.That(link.Connects, Is.EqualTo(1), "po Dispose uz nic");
        }

        [Test]
        public void JbdBms_PresBle_SkutecneRamcePo20B()
        {
            var link = new FakeLink { Odpovez = SkutecnaBms };
            using var u = new BleUart(link, report: _ => { });
            var s = new TestBms(u).Zmer();

            Assert.That(s.HasMeasurement, Is.True);
            Assert.That(s.SocPercent, Is.EqualTo(38));
            Assert.That(s.PackVoltage, Is.EqualTo(13.08).Within(1e-9));
            Assert.That(s.Current, Is.EqualTo(-0.47).Within(1e-9));
            Assert.That(s.CellVoltages, Is.EqualTo(new[] { 3.270, 3.270, 3.269, 3.269 }).Within(1e-9));
            Assert.That(link.Zapsano.Select(z => z[2]), Is.EqualTo(new byte[] { 0x03, 0x04 }));
        }

        [Test]
        public void JbdBms_BezSpojeni_ZpravaBezMereniHnedAPoTrechVypadek()
        {
            var link = new FakeLink { OnConnect = _ => false };
            var hlasky = new List<string>();
            using var u = new BleUart(link, prvniPauza: TimeSpan.Zero, report: _ => { });
            var bms = new TestBms(u, hlasky);

            var t = DateTime.UtcNow;
            for (int i = 0; i < JbdBms.ChybPoSobeProPoruchu; i++)
                Assert.That(bms.Zmer().HasMeasurement, Is.False);

            Assert.That(DateTime.UtcNow - t, Is.LessThan(TimeSpan.FromMilliseconds(250)),
                        "bez spojeni se na odpoved neceka");
            Assert.That(bms.IsError, Is.True);
            Assert.That(hlasky.Single(), Does.Contain("BMS neodpovida"));
        }
    }
}
