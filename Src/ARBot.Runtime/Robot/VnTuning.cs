using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ARBot.Common.Communication;
using ARBot.Common.Devices;
using ARBot.Common.Logs;
using ARBot.Common.Models;
using ARBot.HAL;

namespace ARBot.Robot
{
    /// <summary>
    /// <b>Velocity aiding VN100</b> (<c>vnvelaid=</c>, faze 5, tema hw-vn100-vpe-ladeni): rychlost z kol
    /// <c>(vL + vR)/2</c> do registru 50, nejvys <see cref="Hz"/>krat za sekundu, aby VPE odecetla
    /// dynamicke zrychleni. Registr drzi posledni hodnotu neomezene, proto se pri tichu kol (zadny
    /// platny vzorek 1 s, hodiny z <see cref="IMUState"/>) a pri zastaveni zapise 0.
    /// ⚠️ Na senzoru neovereno; je to pokus k ladeni VPE, ne lecba.
    /// </summary>
    public sealed class VnVelocityAiding : MessageTarget
    {
        /// <summary>Kadence zapisu [Hz] (5 Hz × ~35 B = +1,5 % linky 115 200 Bd).</summary>
        public const double Hz = 5;

        private readonly IVnTuning vn;
        private DateTime posledniZapis, posledniKola;
        private double posledniV;

        /// <param name="vn">IMU s pristupem k registrum.</param>
        public VnVelocityAiding(IVnTuning vn) : base(OverflowPolicy.DropOldest, 256)
        {
            this.vn = vn ?? throw new ArgumentNullException(nameof(vn));
        }

        /// <inheritdoc/>
        protected override void Consume(Message msg) => Process(msg);

        /// <summary>Zpracuje zpravu synchronne (testy); runtime ji vola z konzumniho vlakna stupne.</summary>
        public void Process(Message msg)
        {
            if (msg is MotorStateBase m && m.HasMeasurement && m.TimeStamp != default)
            {
                posledniKola = m.TimeStamp;
                if (posledniZapis != default && m.TimeStamp >= posledniZapis
                    && (m.TimeStamp - posledniZapis).TotalSeconds < 1.0 / Hz) return;
                posledniZapis = m.TimeStamp;
                posledniV = 0.5 * (m.LeftWheelSpeed + m.RightWheelSpeed);
                vn.SetVelocityAiding(posledniV);
            }
            else if (msg is IMUState i && posledniV != 0 && posledniKola != default
                     && (i.TimeStamp - posledniKola).TotalSeconds > 1.0)
            {
                // Kola zmlkla: rychlost v registru by platila dal - radsi 0 (VPE dnes bezi s v = 0).
                posledniV = 0;
                vn.SetVelocityAiding(0);
                Trace.WriteLine("vnvelaid: kola 1 s bez dat - registr 50 VN100 vynulovan.");
            }
        }

        /// <summary>Zastaveni: registr 50 na 0.</summary>
        protected override void OnStopped() => vn.SetVelocityAiding(0);
    }

    /// <summary>
    /// <b>Snimek registru VN100 do zaznamu</b> (<c>vnregs=</c>, tema hw-vn100-vpe-ladeni): po startu na
    /// pozadi precte registry (jen <c>VNRRG</c>) a vypise je do Trace, tedy pres TraceInfoBridge do
    /// zaznamu. Bez toho se o nastaveni VPE pri jizde nevi nic. ⚠️ Na senzoru neovereno.
    /// </summary>
    public static class VnRegisterSnapshot
    {
        /// <summary>
        /// Ctene registry: reference pole a tize (21), kalibrace mag / acc (23, 25), rotace ramce (26),
        /// VPE (35–40: 37, 39 a 40 jsou mimo ICD 3.1, FW 3.0 je ma), kalibrace pole (44), velocity
        /// aiding (50, 51), binarni vystup (75), model pole (83), kalibrace gyra (84), filtrovani (85).
        /// </summary>
        public static readonly int[] Registers = { 21, 23, 25, 26, 35, 36, 37, 38, 39, 40, 44, 50, 51, 75, 83, 84, 85 };

        /// <summary>Spusti cteni na pozadi po <paramref name="delay"/> (most Trace -> zaznam uz musi bezet).</summary>
        public static Task Start(IVnTuning vn, TimeSpan delay, CancellationToken ct = default)
            => Task.Run(() =>
            {
                try
                {
                    if (ct.WaitHandle.WaitOne(delay)) return;
                    Trace.WriteLine("VN100: snimek registru (vnregs=true) zacina.");
                    foreach (var (reg, v) in vn.ReadRegisters(Registers))
                    {
                        if (ct.IsCancellationRequested) return;
                        // Registr 75 je v ASCII hexadecimalne (krome delitele frekvence) - vypisuje se
                        // stejne, aby sel primo porovnat s ICD a s prikazem v Configure().
                        Trace.WriteLine(v == null
                            ? string.Format(CultureInfo.InvariantCulture, "VN100 registr {0}: neodpovedel", reg)
                            : string.Format(CultureInfo.InvariantCulture, "VN100 registr {0}: {1}", reg,
                                            string.Join(",", v.Select((x, i) => reg == 75 && i != 1
                                                ? ((long)x).ToString("X", CultureInfo.InvariantCulture)
                                                : x.ToString("G9", CultureInfo.InvariantCulture)))));
                    }
                    Trace.WriteLine("VN100: snimek registru hotov.");
                }
                catch (Exception ex)
                {
                    Trace.WriteLine("VN100: snimek registru selhal: " + ex);
                }
            }, ct);
    }
}
