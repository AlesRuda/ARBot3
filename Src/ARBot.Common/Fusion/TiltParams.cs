using System;
using System.Globalization;
using ARBot.Common.Common;
using ARBot.Common.Configuration;

namespace ARBot.Common.Fusion
{
    /// <summary>
    /// <b>Jedno mapovani klicu faze 5 na <see cref="FusionConfig"/></b> (<c>ekftilt</c>,
    /// <c>imuheadingsrc</c>, <c>imufieldoffset</c>, <c>imufieldbref</c>; doc/plan-ekf-faze5-naklony.md
    /// § 10). Vola ho runtime (<c>ARBotRuntime.ApplyErrorStateParams</c>, hodnoty z
    /// <c>ParamStore</c>) i prehravani (<c>FusionReplayReport.BuildFusionConfig</c>, hodnoty z vypisu
    /// konfigurace v zaznamu), aby se nemohly rozejit: klic zapomenuty v jedne ze dvou rucne
    /// kopirovanych funkci by v A/B pres <c>--set=</c> tise nic neudelal.
    ///
    /// <para><b>Chybejici klic = stare chovani</b> (zaznam bez klice jel s VN yaw a bez naklonu ve
    /// stavu), tedy vychozi hodnota <see cref="FusionConfig"/>.</para>
    /// </summary>
    public static class TiltParams
    {
        /// <summary>
        /// Prenese klice faze 5 do <paramref name="cfg"/>; <paramref name="raw"/> vraci surovou hodnotu
        /// klice, nebo <c>null</c>, kdyz neni. Musi byt pred vytvorenim <see cref="EKFModel"/>
        /// (rozlozeni stavu se spocte pri jeho vytvoreni).
        /// </summary>
        public static void Apply(FusionConfig cfg, Func<string, string> raw)
        {
            if (cfg == null || raw == null) return;
            // Klice z registru (ParamRegistry.*.Name), ne retezcove literaly: preklep se nepreloží
            // a straz ParamRegistryGuardTests vidi, ze se parametr cte.
            if (bool.TryParse(raw(ParamRegistry.EkfTilt.Name)?.Trim(), out bool tilt)) cfg.TiltState = tilt;
            string src = raw(ParamRegistry.ImuHeadingSrc.Name)?.Trim();
            if (!string.IsNullOrEmpty(src))
                cfg.CompassHeadingSource = string.Equals(src, "field", StringComparison.OrdinalIgnoreCase)
                    ? ImuHeadingSource.Field : ImuHeadingSource.Vn;
            if (double.TryParse(raw(ParamRegistry.ImuFieldOffset.Name)?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                cfg.FieldHeadingOffsetRad = Conversions.Deg2Rad(d);
            if (double.TryParse(raw(ParamRegistry.ImuFieldBRef.Name)?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double b))
                cfg.FieldBRefG = b;
        }

        /// <summary>Radek do Trace pri startu: co z faze 5 je zapnute.</summary>
        public static string Describe(FusionConfig cfg)
        {
            if (cfg == null) return string.Empty;
            string kurz = cfg.CompassHeadingSource == ImuHeadingSource.Field
                ? string.Format(CultureInfo.InvariantCulture,
                    "kurz z magnetometru s vlastni svislici ({0}; offset {1:F2} deg, brana |B| {2:F4} G +-{3:P0})",
                    cfg.TiltState ? "naklon ze stavu" : string.Format(CultureInfo.InvariantCulture, "komplementarni filtr Kp {0}, Ki {1}", cfg.FieldTiltKp, cfg.FieldTiltKi),
                    Conversions.Rad2Deg(cfg.FieldHeadingOffsetRad), cfg.FieldBRefG, cfg.FieldBRefTol)
                : "kurz z VN yaw";
            return string.Format(CultureInfo.InvariantCulture, "Fuze: naklon jako stav {0}; {1}.",
                cfg.TiltState ? "ANO (pitch, roll, w_x, w_y, biasy gyra x/y; IMU/tilt 10 Hz)" : "ne", kurz);
        }
    }
}
