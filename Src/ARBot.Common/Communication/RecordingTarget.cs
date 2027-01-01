using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ARBot.Common.Common;
using ARBot.Common.Devices;
using ARBot.Common.Logs;

namespace ARBot.Common.Communication
{
    /// <summary>
    /// Cil, ktery zapisuje proud zprav do datoveho souboru (<see cref="MessageWriter"/>)
    /// a soucasne plni sidecar index (<see cref="MessageIndexWriter"/>). Vlastni streamy
    /// NEzavira (vlastni je volajici).
    ///
    /// <para><b>Rezimy:</b> bez konfigurovanych limitu (default) je zaznam BEZZTRATOVY
    /// (offline). S per-typ limity je <b>best-effort</b>: pri nestihani se prebytecne
    /// zpravy zahazuji uz v <see cref="Post"/> (na vlakne producenta), aby fronta
    /// nebrzdila <c>Stream.Emit</c> ani ridici smycku. Typ bez limitu = neomezeny;
    /// limit 0 = zahodit vzdy.</para>
    ///
    /// <para><b>Dva casy:</b> <c>T_in</c> = cas porizeni (<see cref="IHasCaptureTime.CaptureTime"/>),
    /// <c>T_out</c> = cas prichodu na Stream (stampuje se v <see cref="Post"/> a protéká
    /// frontou v obalce <see cref="Envelope"/>), zapisuje se do indexu jako
    /// <see cref="IndexEntry.ArrivalTicks"/>. Do indexu jde i <see cref="IndexEntry.Name"/>
    /// z <see cref="INamedMessage"/>.</para>
    /// </summary>
    public sealed class RecordingTarget : MessageTarget
    {
        private readonly Stream data;
        private readonly Stream indexStream;          // muze byt null
        private readonly MessageWriter writer;
        private readonly MessageIndexWriter index;   // muze byt null
        private long seq;
        private long bytesWritten;

        // Trvanlivost (fsync) - viz konstruktor, parametr durableInterval.
        private readonly TimeSpan? durableInterval;
        private DateTime lastSync = DateTime.MinValue;
        private int durableSyncs;
        // Prubezny fsync bezi MIMO vlakno zapisu (viz SyncInBackground); null = zadny nebezi.
        private System.Threading.Tasks.Task pendingSync;

        // Per-typ retence: limits = konfigurovane limity (typ mimo mapu = neomezeny),
        // inflight = aktualni pocet zprav daneho typu ve fronte + prave zpracovavanych.
        private readonly Dictionary<string, int> limits;
        private readonly Dictionary<string, int> inflight;
        private readonly object countsLock = new object();

        // Vlastni pool kopii surovych snimku (krok 4): CameraFrame nese poolovane capture buffery kamery,
        // ktere se serializuji az POZDEJI na vlakne recorderu. V Post() (na vlakne producenta = tik) si
        // proto porizeme stabilni kopii; po zapisu (Consume) ji vratime. Vycerpani = best-effort drop.
        // 64 slotu = ~3 s dvou kamer po 10 sn/s (~100 MB, alokuji se az pri potrebe). Do 1. 1. 2027 jich
        // bylo 8 (~0,4 s) a kazde delsi zdrzeni disku snimky vynechalo, viz prov-zaznam-vynechava-snimky.
        internal const int FramePoolSlots = 64;
        private readonly CameraFramePool framePool = new CameraFramePool(FramePoolSlots);

        /// <summary>Skrcena hlaska o snimku vynechanem kvuli roztrzene kopii (13. 10. 2026) - jinak by byla
        /// mezera v zaznamu bez vysvetleni.</summary>
        private readonly ARBot.Common.Diagnostics.PoruchaHlasic kopieHlasic = new ARBot.Common.Diagnostics.PoruchaHlasic();

        /// <param name="dataStream">Datovy soubor (proud zprav).</param>
        /// <param name="indexStream">Sidecar index; null = bez indexu.</param>
        /// <param name="encoding">Kodovani (typicky UTF-8).</param>
        /// <param name="policy">Politika vstupni fronty; Block = bezztratove.</param>
        /// <param name="perTypeLimits">
        /// Volitelne per-typ limity (MsgName -&gt; max zprav v obehu). null / prazdne =
        /// bezztratovy rezim (zadne zahazovani). Best-effort: napr. Blob=2, ostatni vysoke.
        /// </param>
        /// <param name="durableInterval">
        /// Jak casto delat <c>fsync</c> souboru (<c>FileStream.Flush(true)</c>) pri prubeznem flushi;
        /// <c>null</c> = nikdy (jen spravovany <c>Flush()</c> do strankove cache, puvodni chovani).
        /// Prubezny bezi mimo vlakno zapisu, pri zastaveni se synchronizuje VZDY, kdyz je interval zadany. Plati jen pro
        /// <see cref="FileStream"/>. <b>Proc ne pri kazdem flushi:</b> <c>OnFlush</c> se vola po kazde
        /// davce zprav a zaznam tece az ~19 MB/s - fsync po davkach by stal vic nez zapis sam.
        /// Viz prov-zaznam-nevidet-ze-nebezi.
        /// </param>
        public RecordingTarget(Stream dataStream, Stream indexStream, Encoding encoding,
                               OverflowPolicy policy = OverflowPolicy.Block,
                               IReadOnlyDictionary<string, int> perTypeLimits = null,
                               TimeSpan? durableInterval = null)
            : base(policy)
        {
            data = dataStream ?? throw new ArgumentNullException(nameof(dataStream));
            this.indexStream = indexStream;
            this.durableInterval = durableInterval;
            var enc = encoding ?? Encoding.UTF8;
            writer = new MessageWriter(dataStream, enc);
            index = indexStream != null ? new MessageIndexWriter(indexStream, enc) : null;

            if (perTypeLimits != null && perTypeLimits.Count > 0)
            {
                limits = new Dictionary<string, int>(perTypeLimits.Count);
                foreach (var kv in perTypeLimits)
                    limits[kv.Key] = kv.Value;
                inflight = new Dictionary<string, int>();
            }
        }

        /// <summary>Pocet dosud zapsanych zprav.</summary>
        public long Count => seq;

        /// <summary>
        /// Bajtu zapsanych do datoveho souboru (bez indexu). Cte se z jineho vlakna (stranka
        /// nahledu: rostouci velikost = opravdu se nahrava), proto ne pres <c>data.Position</c>.
        /// </summary>
        public long BytesWritten => System.Threading.Interlocked.Read(ref bytesWritten);

        /// <summary>Snimku kamer nezaznamenanych proto, ze zapis nestihal (vycerpany pool kopii).</summary>
        public long FramesSkipped => framePool.ExhaustedDrops;

        /// <summary>DIAGNOSTIKA: kolikrat se soubor synchronizoval na disk (<c>fsync</c>).</summary>
        public int DurableSyncs => System.Threading.Volatile.Read(ref durableSyncs);

        /// <summary>
        /// Prijeti zpravy na vlakne producenta. Stampuje <c>T_out</c> a pri konfigurovanych
        /// limitech rozhoduje o zahozeni (drop) driv, nez se zprava dostane do fronty.
        /// </summary>
        public override void Post(Message msg)
        {
            if (msg == null) return;

            // CameraFrame nese poolovane capture buffery kamery (krok 4). Serializace probiha az na
            // vlakne recorderu (async fronta), takze si synchronne porizeme STABILNI poolovanou kopii,
            // nez kamera buffer recykluje. Vycerpani poolu = best-effort drop zaznamu tohoto snimku
            // (zadna alokace, RT se nebrzdi). Kopie se vraci po zapisu v Consume.
            if (msg is CameraFrame cf)
            {
                long roztrzenoPred = framePool.TornDrops;
                var copy = framePool.Acquire(cf);
                if (copy == null)
                {
                    // pool vyschl -> drop (best-effort); roztrzena kopie (kamera slot behem kopirovani
                    // prepisovala, verze slotu) -> drop a skrcena stopa do Trace.
                    if (framePool.TornDrops > roztrzenoPred)
                        kopieHlasic.Hlas("RecordingTarget: roztrzena kopie snimku",
                                         $"RecordingTarget: snimek {cf.Name} nezaznamenan - kamera slot behem kopirovani prepisovala (celkem {framePool.TornDrops})");
                    else
                        kopieHlasic.Hlas("RecordingTarget: zapis nestiha",
                                         $"RecordingTarget: snimek {cf.Name} nezaznamenan - zapis na disk nestiha, {FramePoolSlots} snimku uz ceka (celkem {framePool.ExhaustedDrops})");
                    return;
                }
                base.Post(new Envelope(copy, TimeBase.Now.Ticks));
                return;
            }

            long arrival = TimeBase.Now.Ticks;   // T_out (cas prichodu)

            // Per-typ retence (jen kdyz jsou limity nakonfigurovane). Typ mimo mapu = neomezeny.
            if (limits != null && limits.TryGetValue(msg.MsgName, out int limit))
            {
                lock (countsLock)
                {
                    inflight.TryGetValue(msg.MsgName, out int c);
                    if (c >= limit)
                        return;                  // zahozeni pri nestihani
                    inflight[msg.MsgName] = c + 1;
                }
            }

            base.Post(new Envelope(msg, arrival));
        }

        /// <inheritdoc/>
        protected override void Consume(Message msg)
        {
            Message inner = msg;
            long arrival = 0L;
            if (msg is Envelope env)
            {
                inner = env.Inner;
                arrival = env.ArrivalTicks;
            }

            // Dekrement poctu v obehu (jen sledovane typy).n
            if (limits != null && limits.ContainsKey(inner.MsgName))
            {
                lock (countsLock)
                {
                    if (inflight.TryGetValue(inner.MsgName, out int c) && c > 0)
                        inflight[inner.MsgName] = c - 1;
                }
            }

            long offset = data.Position;
            writer.Write(inner);
            long len = data.Position - offset;
            System.Threading.Interlocked.Add(ref bytesWritten, len);
            if (index != null)
            {
                long capture = (inner is IHasCaptureTime h) ? h.CaptureTime.Ticks : 0L;   // T_in
                string name = (inner is INamedMessage nm) ? (nm.Name ?? string.Empty) : string.Empty;
                index.Write(new IndexEntry
                {
                    Seq = seq,
                    Offset = offset,
                    Length = (int)len,
                    CaptureTicks = capture,
                    ArrivalTicks = arrival,
                    MsgName = inner.MsgName,
                    Name = name
                });
            }
            seq++;

            // Poolovanou kopii snimku vratime zpet (no-op pro snimky mimo pool, napr. ostatni typy).
            if (inner is CameraFrame cf) framePool.Release(cf);
        }

        /// <inheritdoc/>
        protected override void OnFlush()
        {
            writer.Flush();
            index?.Flush();
            if (durableInterval.HasValue
                && (TimeBase.Now - lastSync) >= durableInterval.Value)
                SyncInBackground();
        }

        /// <inheritdoc/>
        protected override void OnStopped()
        {
            writer.Flush();
            index?.Flush();
            // Bezici fsync dobehne driv, nez volajici soubor zavre; chyby si hlasi sam.
            pendingSync?.Wait();
            if (durableInterval.HasValue) Sync();
        }

        /// <summary>
        /// Prubezny <c>fsync</c> mimo vlakno zapisu. <b>Proc:</b> <c>fsync</c> ceka, az disk zapise vsechno
        /// od minula. 31. 12. 2026 trval po ~28 GB zaznamu az 2,9 s a na vlakne zapisu tim kazdych 5 s zastavil
        /// zaznam, takze chybela ctvrtina snimku. Zapis do strankove cache bezi pri nem dal. Nejvys jeden
        /// najednou; kdyz predchozi jeste bezi, interval se preskoci.
        /// </summary>
        private void SyncInBackground()
        {
            if (pendingSync is { IsCompleted: false }) return;
            lastSync = TimeBase.Now;
            // Handle se bere TADY: vlastnost SafeFileHandle saha na stav FileStreamu, ktery patri vlaknu zapisu.
            var hd = (data as FileStream)?.SafeFileHandle;
            var hi = (indexStream as FileStream)?.SafeFileHandle;
            if (hd == null && hi == null) return;
            pendingSync = System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    if (hd != null) RandomAccess.FlushToDisk(hd);
                    if (hi != null) RandomAccess.FlushToDisk(hi);
                    System.Threading.Interlocked.Increment(ref durableSyncs);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Trace.WriteLine($"RecordingTarget: fsync zaznamu selhal: {ex.Message}");
                }
            });
        }

        /// <summary>
        /// <c>fsync</c> dat i indexu (jen <see cref="FileStream"/>). Selhani se hlasi do Trace
        /// a zaznam bezi dal - trvanlivost je pojistka, ne podminka zapisu.
        /// </summary>
        private void Sync()
        {
            lastSync = TimeBase.Now;
            bool any = false;
            try
            {
                if (data is FileStream fd) { fd.Flush(true); any = true; }
                if (indexStream is FileStream fi) { fi.Flush(true); any = true; }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine($"RecordingTarget: fsync zaznamu selhal: {ex.Message}");
                return;
            }
            if (any) System.Threading.Interlocked.Increment(ref durableSyncs);
        }

        /// <summary>
        /// Interni obalka nesouci zpravu spolu s casem prichodu (<c>T_out</c>) frontou
        /// z <see cref="Post"/> do <see cref="Consume"/> (jine vlakno). Nikdy se
        /// (de)serializuje - zapisuje se vzdy vnitrni <see cref="Inner"/>.
        /// </summary>
        private sealed class Envelope : Message
        {
            public readonly Message Inner;
            public readonly long ArrivalTicks;

            public Envelope(Message inner, long arrivalTicks) : base("RecordEnvelope", 1)
            {
                Inner = inner;
                ArrivalTicks = arrivalTicks;
            }

            public override void ToData(BinaryWriter bw)
                => throw new NotSupportedException("Envelope se neserializuje.");
            public override void FromData(BinaryReader br)
                => throw new NotSupportedException("Envelope se nedeserializuje.");
            public override Message Build()
                => throw new NotSupportedException("Envelope se nevytvari z katalogu.");
        }
    }
}
