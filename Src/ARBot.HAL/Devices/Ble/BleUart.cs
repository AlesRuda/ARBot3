using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ARBot.Common.Common;
using ARBot.Common.Diagnostics;

namespace ARBot.HAL.Devices.Ble
{
    /// <summary>
    /// <see cref="IUart"/> nad spojenim Bluetooth LE (<see cref="IBleLink"/>): zapis jde do zapisove
    /// charakteristiky, notifikace se skladaji do prijimaci fronty a <see cref="Read(byte[],int,int)"/>
    /// z ni cte jako z portu. Driver nad tim (<c>JbdBms</c>) tak nevi, jestli mluvi pres prevodnik,
    /// nebo pres Bluetooth - a UART zustava zalozni cestou (doc/plan-bms-jbd.md).
    ///
    /// <para><b>Pripojeni je line a s pauzou.</b> Spojeni se navazuje az pri zapisu (prvni dotaz
    /// driveru), po ztrate spojeni hned pri dalsim zapisu a po neuspechu az po pauze, ktera roste
    /// (<c>prvniPauza</c> az <c>maxPauza</c>). Pripojeni zahrnuje sken, a ten se nema tocit dokola,
    /// kdyz je BMS mimo dosah nebo ji drzi mobil. Zmereno 22. 12. 2026: sken Wi-Fi AP na temze cipu
    /// propustnost nebere, jen prodlouzi chvost odezvy (doc/hardware.md).</para>
    ///
    /// <para><b>Zapis nevyhazuje</b> (jako <see cref="ARBot.HAL.Devices.Uart.Uart.Write(byte[])"/>): bez spojeni se dotaz zahodi,
    /// <see cref="IsOpen"/> je false a driver to pozna podle toho. Zmeny stavu spojeni jdou do
    /// <c>Trace</c> jednou (prechod), opakovane neuspechy pripojeni skrcene pres
    /// <see cref="PoruchaHlasic"/>.</para>
    ///
    /// <para>Vlakna: <see cref="Write"/>, <see cref="Read(byte[],int,int)"/> a pripojovani jen ze
    /// cteciho vlakna senzoru; notifikace a ztrata spojeni prichazeji z vlakna knihovny BLE.</para>
    /// </summary>
    public sealed class BleUart : IUart, IDisposable
    {
        private readonly IBleLink link;
        private readonly string name;
        private readonly TimeSpan prvniPauza;
        private readonly TimeSpan maxPauza;
        private readonly Action<string> report;
        private readonly Func<DateTime> hodiny;
        private readonly PoruchaHlasic hlasic = new PoruchaHlasic();
        private readonly Queue<byte> rx = new Queue<byte>(256);
        private readonly object rxLock = new object();
        private CancellationTokenSource cts = new CancellationTokenSource();
        private volatile bool readCancel;
        private volatile bool disposed;
        private volatile bool spojeno;   // nase uspesne pripojeni; ztrata se hlasi jen z nej
        private TimeSpan pauza;
        private DateTime dalsiPokus = DateTime.MinValue;

        /// <param name="link">Spojeni BLE; <see cref="BleUart"/> ho vlastni a pri Dispose odpoji.</param>
        /// <param name="name">Jmeno pro hlasky (napr. <c>"BmsBle"</c>).</param>
        /// <param name="prvniPauza">Pauza po prvnim neuspesnem pripojeni; vychozi 5 s.</param>
        /// <param name="maxPauza">Strop pauzy (zdvojnasobuje se); vychozi 60 s.</param>
        /// <param name="report">Kam hlasit zmeny stavu; null = <c>Trace.WriteLine</c>.</param>
        /// <param name="hodiny">Hodiny pro pauzy mezi pokusy (test); null = <see cref="TimeBase.Now"/>.
        /// Cekani ve <see cref="Read(byte[],int,int)"/> jde vzdy podle skutecneho casu.</param>
        public BleUart(IBleLink link, string name = "Ble", TimeSpan? prvniPauza = null,
                       TimeSpan? maxPauza = null, Action<string> report = null, Func<DateTime> hodiny = null)
        {
            this.hodiny = hodiny ?? (() => TimeBase.Now);
            this.link = link ?? throw new ArgumentNullException(nameof(link));
            this.name = name;
            this.prvniPauza = prvniPauza ?? TimeSpan.FromSeconds(5);
            this.maxPauza = maxPauza ?? TimeSpan.FromSeconds(60);
            this.report = report ?? (s => Trace.WriteLine(s));
            pauza = this.prvniPauza;
            link.Received += OnReceived;
            link.Disconnected += OnDisconnected;
        }

        /// <summary>Zda je spojeni navazane (pred prvnim dotazem a po ztrate spojeni false).</summary>
        public bool IsOpen => !disposed && link.IsConnected;

        /// <summary>Jak dlouho <see cref="Read(byte[],int,int)"/> ceka na data [ms]; zaporne = bez omezeni.</summary>
        public int ReadTimeout { get; set; } = 500;

        /// <summary>
        /// Posle bajty; kdyz spojeni neni, nejdriv ho zkusi navazat (jen kdyz uplynula pauza po
        /// minulem neuspechu). Bez spojeni bajty zahodi - nevyhazuje.
        /// </summary>
        public void Write(byte[] buffer)
        {
            if (disposed || buffer == null || buffer.Length == 0) return;
            if (!link.IsConnected && !Pripoj()) return;
            try
            {
                link.Write(buffer);
            }
            catch (Exception ex)
            {
                hlasic.Hlas($"{name}: zapis", $"{name}: zapis do {link.Address} selhal: {ex.Message}");
                link.Disconnect();
                OnDisconnected();
            }
        }

        /// <summary>Zapise text a <c>\n</c> (ASCII).</summary>
        public void WriteLine(string txt) => Write(Encoding.ASCII.GetBytes((txt ?? "") + "\n"));

        /// <summary>
        /// Precte az <paramref name="count"/> prijatych bajtu; kdyz zadne nejsou, ceka nejvys
        /// <see cref="ReadTimeout"/>. Vraci pocet (0 = nic neprislo nebo zruseno).
        /// </summary>
        public int Read(byte[] buffer, int offset, int count)
        {
            readCancel = false;
            var konec = ReadTimeout < 0 ? DateTime.MaxValue : TimeBase.Now.AddMilliseconds(ReadTimeout);
            lock (rxLock)
            {
                while (rx.Count == 0 && !readCancel && !disposed)
                {
                    var zbyva = konec - TimeBase.Now;
                    if (zbyva <= TimeSpan.Zero) return 0;
                    Monitor.Wait(rxLock, zbyva > TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1) : zbyva);
                }
                int n = 0;
                while (n < count && rx.Count > 0) buffer[offset + n++] = rx.Dequeue();
                return n;
            }
        }

        /// <summary>Precte presne <paramref name="count"/> bajtu; nestihne-li to, <see cref="TimeoutException"/>.</summary>
        public byte[] Read(int count)
        {
            var b = new byte[count];
            int n = 0;
            var konec = TimeBase.Now.AddMilliseconds(Math.Max(0, ReadTimeout));
            while (n < count)
            {
                int k = Read(b, n, count - n);
                n += k;
                if (n < count && (readCancel || TimeBase.Now >= konec))
                    throw new TimeoutException($"{name}: precteno {n} z {count} B");
            }
            return b;
        }

        /// <summary>Asynchronni <see cref="Read(int)"/> (na vlakne z poolu).</summary>
        public Task<byte[]> ReadAsync(int count) => Task.Run(() => Read(count));

        /// <summary>Neni podporovano - BLE vede binarni protokol.</summary>
        public string ReadLine() => throw new NotSupportedException($"{name}: cteni po radcich BLE neumi");

        /// <summary>Neni podporovano - BLE vede binarni protokol.</summary>
        public string ReadAll() => throw new NotSupportedException($"{name}: cteni po radcich BLE neumi");

        /// <summary>Neni podporovano - BLE vede binarni protokol.</summary>
        public Task<string> ReadLineAsync() => throw new NotSupportedException($"{name}: cteni po radcich BLE neumi");

        /// <summary>Odblokuje cekajici cteni i rozbehnute pripojovani (zastaveni senzoru).</summary>
        public void CancelRead()
        {
            readCancel = true;
            try { cts.Cancel(); } catch (ObjectDisposedException) { }
            lock (rxLock) Monitor.PulseAll(rxLock);
        }

        /// <summary>Odpoji zarizeni a uvolni spojeni.</summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            CancelRead();
            link.Received -= OnReceived;
            link.Disconnected -= OnDisconnected;
            link.Disconnect();
            link.Dispose();
            cts.Dispose();
        }

        /// <summary>Pokus o pripojeni, pokud uz uplynula pauza; true = spojeni stoji.</summary>
        private bool Pripoj()
        {
            var now = hodiny();
            if (now < dalsiPokus) return false;
            if (cts.IsCancellationRequested)
            {
                cts.Dispose();
                cts = new CancellationTokenSource();
            }
            lock (rxLock) rx.Clear();
            var t0 = TimeBase.Now;
            try
            {
                link.Connect(cts.Token);
                pauza = prvniPauza;
                dalsiPokus = DateTime.MinValue;
                spojeno = true;
                report($"{name}: pripojeno k {link.Address} za {(TimeBase.Now - t0).TotalSeconds:0.0} s{Detail()}.");
                return true;
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested)
            {
                link.Disconnect();
                return false;   // zastaveni senzoru, ne porucha
            }
            catch (Exception ex)
            {
                link.Disconnect();
                dalsiPokus = hodiny() + pauza;
                hlasic.Hlas($"{name}: pripojeni",
                    $"{name}: pripojeni k {link.Address} selhalo: {ex.Message}{Detail()} - dalsi pokus za {pauza.TotalSeconds:0} s");
                pauza = pauza + pauza > maxPauza ? maxPauza : pauza + pauza;
                return false;
            }
        }

        private string Detail() => string.IsNullOrEmpty(link.ConnectDetail) ? "" : $" ({link.ConnectDetail})";

        private void OnReceived(byte[] data)
        {
            if (data == null || data.Length == 0) return;
            lock (rxLock)
            {
                foreach (var b in data) rx.Enqueue(b);
                Monitor.PulseAll(rxLock);
            }
        }

        private void OnDisconnected()
        {
            // Jen ztrata NASEHO spojeni: odpojeni po nepovedenem pokusu (link.Disconnect v Pripoj)
            // muze prijit taky jako udalost a nesmi vynulovat pauzu.
            if (disposed || !spojeno) return;
            spojeno = false;
            report($"{name}: spojeni s {link.Address} ztraceno - pri dalsim dotazu se pripoji znovu.");
            dalsiPokus = DateTime.MinValue;   // po ztrate zkusit hned, pauza az po neuspechu
        }
    }
}
