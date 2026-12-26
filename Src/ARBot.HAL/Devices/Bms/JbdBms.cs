using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using ARBot.Common.Common;
using ARBot.Common.Devices;
using ARBot.Common.Diagnostics;

namespace ARBot.HAL.Devices.Bms
{
    /// <summary>
    /// BMS JBD přes sériový převodník, 9600 Bd (v robotu DP04S007 přes USB–UART, RS485 nemá —
    /// doc/hardware.md), nebo přes Bluetooth LE (<see cref="Ble.BleUart"/> nad týmž rozhraním
    /// <see cref="IUart"/>, rámce jsou tytéž; od 22. 12. 2026 výchozí na Pi) — doc/plan-bms-jbd.md. Jednou za
    /// <c>perioda</c> pošle dotaz 0x03 a 0x04 a vydá <see cref="BmsState"/>; po chybě komunikace
    /// zprávu BEZ měření. <b>Jen čtení</b> - jiné bajty na port nepíše.
    ///
    /// <para>Protože po chybě vydává zprávu (ne null), hlídání ticha v <see cref="SensorBase{TState}"/>
    /// výpadek nevidí - proto vlastní <see cref="IsError"/> podle počtu chyb po sobě. Výpadek a obnova
    /// jdou do <c>Trace</c> jednou (přechod), jednotlivé chyby škrceně přes <see cref="PoruchaHlasic"/>.</para>
    /// </summary>
    public class JbdBms : UartSensorBase<BmsState>, IBms
    {
        /// <summary>Kolik nepovedených cyklů po sobě je porucha.</summary>
        public const int ChybPoSobeProPoruchu = 3;

        private readonly TimeSpan perioda;
        private readonly TimeSpan odpovedDo;
        private readonly Action<string> report;
        private readonly PoruchaHlasic hlasic = new PoruchaHlasic();
        private readonly List<byte> rx = new List<byte>(128);
        private readonly byte[] tmp = new byte[128];
        private DateTime dalsiDotaz = DateTime.MinValue;
        private volatile int chybPoSobe;
        private bool hlasenVypadek;

        /// <param name="uart">Port převodníku USB–UART, u desky s RS485 i USB–RS485 (<see cref="JbdProtocol.BaudRate"/>),
        /// nebo <see cref="Ble.BleUart"/> pro Bluetooth LE.</param>
        /// <param name="perioda">Perioda dotazů; výchozí 1 s.</param>
        /// <param name="odpovedDo">Jak dlouho čekat na odpověď jednoho dotazu; výchozí 500 ms.</param>
        /// <param name="start">Spustit čtecí vlákno hned (test ho nechá stát a měří sám).</param>
        /// <param name="report">Kam hlásit výpadek a obnovu; null = <c>Trace.WriteLine</c>.</param>
        public JbdBms(IUart uart, TimeSpan? perioda = null, TimeSpan? odpovedDo = null,
                      bool start = true, Action<string> report = null)
            : base(uart)
        {
            this.perioda = perioda ?? TimeSpan.FromSeconds(1);
            this.odpovedDo = odpovedDo ?? TimeSpan.FromMilliseconds(500);
            this.report = report ?? (s => Trace.WriteLine(s));
            uart.ReadTimeout = 100;   // kratke cteni - odpoved hlida vlastni termin odpovedDo
            if (start) Start();
        }

        /// <inheritdoc/>
        public override string Name => "JbdBms";

        /// <inheritdoc/>
        public override bool IsError => base.IsError || chybPoSobe >= ChybPoSobeProPoruchu;

        /// <inheritdoc/>
        protected override BmsState GetMeasurement()
        {
            if (!PockejNaDalsiDotaz()) return null;

            var t = TimeBase.Now;
            byte[] d = Dotaz(JbdProtocol.RegBasic, out string chyba);
            JbdBasicInfo zakladni = null;
            if (d != null && !JbdProtocol.TryParseBasic(d, out zakladni, out var chybaZakladni))
                chyba = PopisChyby(chybaZakladni);
            if (zakladni != null)
            {
                var s = NaStav(zakladni, t);
                // Stav nabiti, proud a ochrany uz jsou platne. Napeti clanku je navic: kdyz se
                // nepovede (jiny firmware muze 0x04 vratit v jine delce), zprava vyjde bez nich -
                // jinak by jedna nerozebratelna odpoved vypnula i varovani podle procent.
                d = Dotaz(JbdProtocol.RegCells, out string chybaClanku);
                double[] napeti = null;
                if (d != null && !JbdProtocol.TryParseCells(d, zakladni.CellCount, out napeti, out var chybaNapeti))
                    chybaClanku = PopisChyby(chybaNapeti);
                if (napeti != null)
                    s.CellVoltages = napeti;
                else if (!stopRequired)
                    hlasic.Hlas($"{Name}: clanky", $"{Name}: {chybaClanku} - zprava bez napeti clanku");
                if (stopRequired) return null;
                Uspech();
                return s;
            }

            if (stopRequired) return null;
            Selhani(chyba ?? "neznama chyba");
            return BmsState.NoMeasurement(t);
        }

        /// <summary>Počká na termín dalšího dotazu; false = žádost o zastavení.</summary>
        private bool PockejNaDalsiDotaz()
        {
            var now = TimeBase.Now;
            if (dalsiDotaz == DateTime.MinValue) dalsiDotaz = now;
            while (!stopRequired && TimeBase.Now < dalsiDotaz)
                Thread.Sleep(20);
            dalsiDotaz += perioda;
            if (dalsiDotaz < TimeBase.Now) dalsiDotaz = TimeBase.Now + perioda;   // nedohanet
            return !stopRequired;
        }

        /// <summary>Pošle dotaz a vrátí data odpovědi na TENTÝŽ registr, nebo null s důvodem.</summary>
        private byte[] Dotaz(byte reg, out string chyba)
        {
            chyba = null;
            rx.Clear();
            uart.Write(JbdProtocol.ReadRequest(reg));
            if (!uart.IsOpen)
            {
                // Port se neotevrel / BLE se nepripojilo: cekat na odpoved nema smysl a duvod je jiny
                // nez mlceni BMS (zapis nevyhazuje, podrobnost hlasi port sam).
                chyba = "spojeni s BMS neni (port zavreny / Bluetooth nepripojeny)";
                return null;
            }
            var konec = TimeBase.Now + odpovedDo;
            while (!stopRequired && TimeBase.Now < konec)
            {
                int n = uart.Read(tmp, 0, tmp.Length);
                if (n <= 0)
                {
                    Thread.Sleep(5);
                    continue;
                }
                for (int i = 0; i < n; i++) rx.Add(tmp[i]);

                while (true)
                {
                    var v = JbdProtocol.TryExtract(rx, out var frame, out var ch);
                    if (v == JbdExtractResult.NeedMoreData) break;
                    if (v == JbdExtractResult.Error)
                    {
                        chyba = PopisChyby(ch);
                        return null;
                    }
                    if (frame.Reg == reg) return frame.Data;
                    // Odpoved na jiny registr (opozdena z minuleho dotazu) - zahodit, cist dal.
                }
            }
            if (!stopRequired)
                chyba = $"BMS neodpovedela do {odpovedDo.TotalMilliseconds:0} ms (registr 0x{reg:X2})";
            return null;
        }

        /// <summary>
        /// Rozbor registru 0x03 → zpráva; napětí článků (0x04) doplní volající. Protokol
        /// <see cref="JbdProtocol"/> o <see cref="BmsState"/> neví (je anglicky a sdílený, viz
        /// hlavička JbdProtocol.cs), převod je proto tady.
        /// </summary>
        private static BmsState NaStav(JbdBasicInfo z, DateTime t) => new BmsState
        {
            TimeStamp = t,
            PackVoltage = z.PackVoltage,
            Current = z.Current,
            RemainingAh = z.RemainingAh,
            NominalAh = z.NominalAh,
            Cycles = z.Cycles,
            BalanceMask = z.BalanceMask,
            // Hodnoty bitu BmsProtection jsou bity registru ochran JBD (BmsProtection.cs).
            Protection = (BmsProtection)z.ProtectionFlags,
            SocPercent = z.SocPercent,
            ChargeFetOn = z.ChargeFetOn,
            DischargeFetOn = z.DischargeFetOn,
            Temperatures = z.Temperatures,
        };

        /// <summary>
        /// Český text chyby protokolu pro <c>Trace</c>. Protokol vrací jen kód a čísla (rozhodnutí
        /// autora 27. 12. 2026: log zůstává česky); znění je totéž, jaké do té doby skládal
        /// <see cref="JbdProtocol"/> sám.
        /// </summary>
        public static string PopisChyby(JbdError e) => e.Code switch
        {
            JbdErrorCode.BadChecksum => $"spatny kontrolni soucet odpovedi (registr 0x{e.Register:X2})",
            JbdErrorCode.ErrorStatus => $"BMS vratila chybovy stav 0x{e.Value:X2} (registr 0x{e.Register:X2})",
            JbdErrorCode.BasicTooShort => $"zakladni udaje: kratka data ({e.Length} B)",
            JbdErrorCode.InvalidCellCount => $"zakladni udaje: nesmyslny pocet clanku {e.Value}",
            JbdErrorCode.InvalidSensorCount => $"zakladni udaje: {e.Value} cidel v {e.Length} B",
            JbdErrorCode.InvalidSoc => $"zakladni udaje: stav nabiti {e.Value} %",
            JbdErrorCode.CellDataLength => $"napeti clanku: {e.Length} B pro {e.Value} clanku",
            // Kod, ktery pribyl v protokolu (i ve sdilene kopii) a tady text jeste nema.
            _ => $"chyba protokolu {e.Code} (registr 0x{e.Register:X2}, hodnota {e.Value}, delka {e.Length})",
        };

        private void Uspech()
        {
            if (hlasenVypadek)
            {
                report($"{Name}: BMS zase odpovida.");
                hlasenVypadek = false;
            }
            chybPoSobe = 0;
        }

        private void Selhani(string chyba)
        {
            hlasic.Hlas($"{Name}: {chyba}", $"{Name}: {chyba}");
            chybPoSobe++;
            if (chybPoSobe >= ChybPoSobeProPoruchu && !hlasenVypadek)
            {
                report($"{Name}: BMS neodpovida ({ChybPoSobeProPoruchu}x po sobe) - stav baterie neni znamy.");
                hlasenVypadek = true;
            }
        }
    }
}
