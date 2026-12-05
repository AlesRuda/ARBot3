using System;
using System.Diagnostics;
using System.Globalization;
using ARBot.Common.Common;
using ARBot.Common.Fusion;

namespace ARBot.Common.Diagnostics
{
    /// <summary>
    /// <b>Hlidac velkeho biasu kompasu ve fuzi</b> (faze 2 doc/plan-ekf-chyby-senzoru.md). Kdyz odhad
    /// biasu kompasu (<see cref="StateLayout.CompassBiasName"/>) drzi nad <see cref="OnDeg"/> aspon
    /// <see cref="OnSec"/>, napise do <see cref="Trace"/>, ze si kompas a absolutni reference kurzu
    /// (GPS kurz, koridor) odporuji; konec ohlasi, kdyz odhad drzi pod <see cref="OffDeg"/> aspon
    /// <see cref="OffSec"/>. <b>Sam chovani fuze nemeni</b> — jen hlasi; pojistku (kompas pri alarmu
    /// do fuze nepoustet) dela <see cref="CompassBiasGuard"/>, ktery ho pouziva.
    ///
    /// <para><b>Proc:</b> bias kompasu za zdrave jizdy je jednotky stupnu (RMS 3,77° pres 14 jizd,
    /// A/B 1. 10. 2026). Desitky stupnu znamenaji poruchu — epizodu chyby naklonu VPE ve VN100
    /// (doc/imu-and-frames.md, „Rozbor 14. 10. 2026“) nebo zelezo u senzoru (kabely kamer, 14. 9.),
    /// a ta by jinak nebyla videt nikde: fuze ji tise pohlti do stavu. Prahy 15° / 10 s jsou z navrhu
    /// faze 2: nad zaznamy 18. 9.–1. 10. by alarm spustila jen porucha 23. 9.; prah 10° by se spustil
    /// i na zdravem startu.</para>
    ///
    /// <para>Ven jdou jen dve hlasky na epizodu (zacatek a konec), takze skrceni neni potreba. Cas je
    /// razitko stavu (<see cref="TimeBase"/>). Instance neni vlaknove bezpecna, vola se z jednoho
    /// vlakna: v runtime od 29. 11. 2026 z konzumniho vlakna fuze pres <see cref="CompassBiasGuard"/>
    /// (do te doby z taktu rizeni v <c>ControlLoop</c>).</para>
    /// </summary>
    public sealed class CompassBiasAlarm
    {
        /// <summary>Prah zacatku alarmu [°].</summary>
        public const double OnDeg = 15;
        /// <summary>Jak dlouho musi odhad drzet nad <see cref="OnDeg"/> [s].</summary>
        public const double OnSec = 10;
        /// <summary>Prah konce alarmu [°].</summary>
        public const double OffDeg = 10;
        /// <summary>Jak dlouho musi odhad drzet pod <see cref="OffDeg"/> [s].</summary>
        public const double OffSec = 30;

        private DateTime nadOd, podOd;
        private bool aktivni;

        /// <summary>Je alarm prave aktivni?</summary>
        public bool Active => aktivni;

        /// <summary>
        /// Text pripojeny za hlasku o zacatku alarmu (<c>null</c> = nic). Pouziva ho
        /// <see cref="CompassBiasGuard"/>, aby v jedne hlasce stalo i to, ze kompas jde z fuze ven.
        /// </summary>
        public string StartNote { get; set; }

        /// <summary>Text pripojeny za hlasku o konci alarmu (<c>null</c> = nic).</summary>
        public string EndNote { get; set; }

        /// <summary>
        /// Zpracuj stav fuze. Vraci text hlasky, ktera prave sla do <see cref="Trace"/>, nebo
        /// <c>null</c>. Stav bez biasu kompasu (vychozi konfigurace) nic nedela.
        /// </summary>
        public string Check(RobotState rs)
        {
            if (rs == null || !rs.TryGetSensorError(StateLayout.CompassBiasName, out var b)) return null;
            double deg = Math.Abs(Conversions.Rad2Deg(b.Value));
            if (!double.IsFinite(deg)) return null;
            var t = rs.TimeStamp;

            if (!aktivni)
            {
                if (deg <= OnDeg) { nadOd = default; return null; }
                if (nadOd == default || t < nadOd) { nadOd = t; return null; }
                if ((t - nadOd).TotalSeconds < OnSec) return null;
                aktivni = true;
                podOd = default;
                return Hlas(string.Format(CultureInfo.InvariantCulture,
                    "Fuze: bias kompasu {0:F1} deg (sigma {1:F1}) drzi nad {2:F0} deg uz {3:F0} s - kompas a GPS kurz/koridor si odporuji (porucha VPE nebo zelezo u senzoru?).",
                    Conversions.Rad2Deg(b.Value), Conversions.Rad2Deg(b.Std), OnDeg, (t - nadOd).TotalSeconds)
                    + (string.IsNullOrEmpty(StartNote) ? string.Empty : " " + StartNote));
            }

            if (deg >= OffDeg) { podOd = default; return null; }
            if (podOd == default || t < podOd) { podOd = t; return null; }
            if ((t - podOd).TotalSeconds < OffSec) return null;
            aktivni = false;
            nadOd = default;
            return Hlas(string.Format(CultureInfo.InvariantCulture,
                "Fuze: bias kompasu zpet pod {0:F0} deg ({1:F1} deg) - konec rozporu kompasu.",
                OffDeg, Conversions.Rad2Deg(b.Value))
                + (string.IsNullOrEmpty(EndNote) ? string.Empty : " " + EndNote));
        }

        private static string Hlas(string text)
        {
            Trace.WriteLine(text);
            return text;
        }
    }
}
