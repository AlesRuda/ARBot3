using System;

namespace ARBot.Common.Fusion
{
    /// <summary>
    /// <b>Geometrie naklonu a kurzu z pole</b> (faze 5 doc/plan-ekf-faze5-naklony.md, § 5.1 a § 5.3).
    /// Jedno misto pro mapper, model EKF, hlidac svislice VPE a rozbory zaznamu.
    ///
    /// <para><b>Konvence:</b> telo FLU (x vpred, y vlevo, z nahoru), naklony jako VN100 (aerospace
    /// ZYX v ramci FRD): pitch <c>p</c> kladny = nos nahoru, roll <c>r</c> kladny = pravy bok dolu.
    /// Svislice (jednotkovy vektor NAHORU v tele) je <c>u = [sin p, sin r·cos p, cos r·cos p]</c>.
    /// Overeno daty 25. 11. 2026: na zaznamu 20260910-170809 (naklony rukou ±30°) sedi svislice
    /// z akcelerometru v klidu na tuhle konvenci na 0,02° (p50), varianty s otocenym znamenkem
    /// dávají 11–66° (ARBot.Analyze svislice, blok 2).</para>
    ///
    /// <para><b>Kurz z pole</b> <c>θ_F = π/2 − α − D</c>: α je uhel vodorovne slozky pole od osy
    /// „vpred“ smerem doleva, D konstanta (deklinace + montaz; v konvenci projektu se magneticky
    /// kurz na pravy prevadi ODECTENIM D, viz CLAUDE.md). Vzorec je tentyz jako
    /// <c>Vn100Report.FieldHeading</c> a <c>HeadingReferencesReport.Magnetometer</c> v Analyze.</para>
    /// </summary>
    public static class TiltMath
    {
        /// <summary>Svislice nahoru v tele FLU z pitch a roll [rad].</summary>
        public static (double X, double Y, double Z) Up(double pitch, double roll)
        {
            double cp = Math.Cos(pitch);
            return (Math.Sin(pitch), Math.Sin(roll) * cp, Math.Cos(roll) * cp);
        }

        /// <summary>Pitch a roll [rad] z (nejen jednotkove) svislice nahoru v tele FLU.</summary>
        public static (double Pitch, double Roll) FromUp(double ux, double uy, double uz)
        {
            double n = Math.Sqrt(ux * ux + uy * uy + uz * uz);
            if (!(n > 0)) return (double.NaN, double.NaN);
            return (Math.Asin(Math.Clamp(ux / n, -1, 1)), Math.Atan2(uy, uz));
        }

        /// <summary>
        /// Kurz z pole [rad, matematicky ENU, zabaleny do ±π] z pole <c>m</c> (v tele FLU, libovolne
        /// jednotky) a svislice <c>u</c> (jednotkova, FLU); <paramref name="declination"/> = D [rad].
        /// <paramref name="inclination"/> = sklon pole pod vodorovnou rovinu [rad] (kladny = pole
        /// miri do zeme). <c>NaN</c>, kdyz je svislice rovnobezna s osou vpred.
        /// </summary>
        public static double FieldHeading(double mx, double my, double mz, double ux, double uy, double uz,
                                          double declination, out double inclination)
        {
            double mu = mx * ux + my * uy + mz * uz;
            double hx = mx - mu * ux, hy = my - mu * uy, hz = mz - mu * uz;
            inclination = Math.Atan2(-mu, Math.Sqrt(hx * hx + hy * hy + hz * hz));
            double fx = 1 - ux * ux, fy = -ux * uy, fz = -ux * uz;
            double fn = Math.Sqrt(fx * fx + fy * fy + fz * fz);
            if (fn < 1e-6) return double.NaN;
            fx /= fn; fy /= fn; fz /= fn;
            double lx = uy * fz - uz * fy, ly = uz * fx - ux * fz, lz = ux * fy - uy * fx;
            double alfa = Math.Atan2(hx * lx + hy * ly + hz * lz, hx * fx + hy * fy + hz * fz);
            return Wrap(Math.PI / 2 - alfa - declination);
        }

        /// <summary>Kurz z pole se svislici danou pitch a roll [rad].</summary>
        public static double FieldHeading(double mx, double my, double mz, double pitch, double roll, double declination)
        {
            var u = Up(pitch, roll);
            return FieldHeading(mx, my, mz, u.X, u.Y, u.Z, declination, out _);
        }

        /// <summary>Uhel zabaleny do ±π.</summary>
        public static double Wrap(double a) => Math.IEEERemainder(a, 2 * Math.PI);
    }
}
