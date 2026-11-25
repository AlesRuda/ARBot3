using System;
using ARBot.Common.Common;
using MathNet.Numerics.LinearAlgebra;

namespace ARBot.Common.Fusion
{
    /// <summary>
    /// <b>Gyro jako vektorove merenie</b> (faze 5b, doc/plan-ekf-faze5-naklony.md § 7): osy x a y meri
    /// rychlostni stavy naklonu <c>ω_x + b_x</c>, <c>ω_y + b_y</c> (<see cref="StateLayout.TiltRateX"/> …),
    /// osa z (volitelne) meri <c>ω + b_g</c> jadra jako <c>IMU/gyro</c> dnes. Jedno merenie = jeden uzel
    /// okna enginu; gyro x/y jako samostatne merenie by pridalo ~100 uzlu za sekundu.
    ///
    /// <para><b>Zdroj a poradi slozek:</b> se slozkou z je zdroj <c>IMU/gyro</c> a vektor
    /// <c>[ω_z, ω_x, ω_y]</c> — <c>Value[0]</c> je tedy osa z jako u skalarniho <c>IMU/gyro</c>
    /// (rozbory ji ctou, napr. <c>ARBot.Analyze gyrokola</c>). Bez slozky z (osy x, y vedle
    /// skalarniho gyra v klidu) je zdroj <c>IMU/gyroxy</c>, aby se s <c>IMU/gyro</c> nemichal. Do
    /// revize 25. 11. 2026 bylo poradi <c>[ω_x, ω_y, ω_z]</c> a oba tvary nesly <c>IMU/gyro</c>.</para>
    /// </summary>
    public sealed class GyroRateMeasurement : IMeasurement
    {
        private readonly int[] idx, bias;
        private readonly Vector<double> z;
        private readonly Matrix<double> r;

        /// <param name="layout">Rozlozeni stavu (musi mit naklon).</param>
        /// <param name="wx">Gyro x [rad/s, FLU].</param>
        /// <param name="wy">Gyro y [rad/s, FLU].</param>
        /// <param name="wz">Gyro z [rad/s, FLU]; <c>null</c> = merenie jen osy x a y.</param>
        /// <param name="stdXy">Sigma os x a y [rad/s].</param>
        /// <param name="stdZ">Sigma osy z [rad/s].</param>
        /// <param name="t">Cas porizeni.</param>
        public GyroRateMeasurement(StateLayout layout, double wx, double wy, double? wz, double stdXy, double stdZ, DateTime t)
        {
            if (layout == null || !layout.HasTilt) throw new ArgumentException("Rozlozeni stavu nema naklon.", nameof(layout));
            this.layout = layout; this.stdXy = stdXy; this.stdZ = stdZ;
            HasZ = wz.HasValue;
            int k = HasZ ? 3 : 2, o = HasZ ? 1 : 0;
            idx = new int[k]; bias = new int[k];
            z = Vector<double>.Build.Dense(k);
            r = Matrix<double>.Build.Dense(k, k);
            if (HasZ)
            {
                idx[0] = EKFModel.IW; bias[0] = layout.GyroBias;
                z[0] = wz.Value;
                r[0, 0] = stdZ * stdZ;
            }
            idx[o] = layout.TiltRateX; bias[o] = layout.GyroBiasX;
            idx[o + 1] = layout.TiltRateY; bias[o + 1] = layout.GyroBiasY;
            z[o] = wx; z[o + 1] = wy;
            r[o, o] = r[o + 1, o + 1] = stdXy * stdXy;
            TimeStamp = t;
        }

        private readonly StateLayout layout;
        private readonly double stdXy, stdZ;

        /// <summary>Nese merenie slozku z (pak je <c>Value[0]</c> = ω_z)?</summary>
        public bool HasZ { get; }

        /// <summary>Kopie s jinou slozkou z (rozbory s posunutym gyrem); bez slozky z vyjimka.</summary>
        public GyroRateMeasurement WithZ(double wz)
        {
            if (!HasZ) throw new InvalidOperationException("Merenie nema slozku z.");
            return new GyroRateMeasurement(layout, z[1], z[2], wz, stdXy, stdZ, TimeStamp)
            {
                GateThreshold = GateThreshold, GateMode = GateMode,
            };
        }

        /// <inheritdoc/>
        public DateTime TimeStamp { get; }
        /// <inheritdoc/>
        public string Source => HasZ ? "IMU/gyro" : "IMU/gyroxy";
        /// <inheritdoc/>
        public Vector<double> Value => z;
        /// <inheritdoc/>
        public Matrix<double> NoiseCovariance => r;
        /// <inheritdoc/>
        public double? GateThreshold { get; set; }
        /// <inheritdoc/>
        public GateMode GateMode { get; set; } = GateMode.Reject;
        /// <inheritdoc/>
        public double? MaxStep => null;

        /// <inheritdoc/>
        public Vector<double> Predict(Vector<double> x)
        {
            var h = Vector<double>.Build.Dense(idx.Length);
            for (int i = 0; i < idx.Length; i++) h[i] = x[idx[i]] + (bias[i] >= 0 ? x[bias[i]] : 0);
            return h;
        }

        /// <inheritdoc/>
        public Matrix<double> Jacobian(Vector<double> x)
        {
            var H = Matrix<double>.Build.Dense(idx.Length, x.Count);
            for (int i = 0; i < idx.Length; i++) { H[i, idx[i]] = 1; if (bias[i] >= 0) H[i, bias[i]] = 1; }
            return H;
        }

        /// <inheritdoc/>
        public Vector<double> Residual(Vector<double> z, Vector<double> hx) => z - hx;
    }

    /// <summary>
    /// <b>Smer tize z akcelerometru</b> jako merenie naklonu (<c>IMU/tilt</c>, faze 5b): <c>z = [p, r]</c>
    /// z <see cref="AccelTiltWindow"/>, <c>h(x) = [x_p, x_r]</c>. Sigma je podlaha
    /// (<see cref="FusionConfig.TiltAccStdFloor"/>); zbytek dynamiky, ktery kompenzace z kol nechyti,
    /// je korelovany, proto se merenie posila nejvys <see cref="FusionConfig.TiltMeasMinPeriodSec"/>.
    /// </summary>
    public sealed class TiltMeasurement : IMeasurement
    {
        private readonly int ip, ir;
        private readonly Vector<double> z;
        private readonly Matrix<double> r;

        /// <param name="layout">Rozlozeni stavu (musi mit naklon).</param>
        /// <param name="pitch">Pitch [rad].</param>
        /// <param name="roll">Roll [rad].</param>
        /// <param name="std">Sigma obou slozek [rad].</param>
        /// <param name="t">Cas porizeni.</param>
        public TiltMeasurement(StateLayout layout, double pitch, double roll, double std, DateTime t)
        {
            if (layout == null || !layout.HasTilt) throw new ArgumentException("Rozlozeni stavu nema naklon.", nameof(layout));
            ip = layout.TiltPitch; ir = layout.TiltRoll;
            z = Vector<double>.Build.DenseOfArray(new[] { pitch, roll });
            r = Matrix<double>.Build.DenseDiagonal(2, std * std);
            TimeStamp = t;
        }

        /// <inheritdoc/>
        public DateTime TimeStamp { get; }
        /// <inheritdoc/>
        public string Source => "IMU/tilt";
        /// <inheritdoc/>
        public Vector<double> Value => z;
        /// <inheritdoc/>
        public Matrix<double> NoiseCovariance => r;
        /// <inheritdoc/>
        public double? GateThreshold { get; set; }
        /// <inheritdoc/>
        public GateMode GateMode { get; set; } = GateMode.Soft;
        /// <inheritdoc/>
        public double? MaxStep => null;

        /// <inheritdoc/>
        public Vector<double> Predict(Vector<double> x) => Vector<double>.Build.DenseOfArray(new[] { x[ip], x[ir] });

        /// <inheritdoc/>
        public Matrix<double> Jacobian(Vector<double> x)
        {
            var H = Matrix<double>.Build.Dense(2, x.Count);
            H[0, ip] = 1; H[1, ir] = 1;
            return H;
        }

        /// <inheritdoc/>
        public Vector<double> Residual(Vector<double> z, Vector<double> hx)
            => Vector<double>.Build.DenseOfArray(new[] { TiltMath.Wrap(z[0] - hx[0]), TiltMath.Wrap(z[1] - hx[1]) });
    }

    /// <summary>
    /// <b>Kurz z magnetometru</b> (<c>IMU/fieldheading</c>, faze 5). Hodnota <c>z</c> je kurz z pole se
    /// svislici linearizace <c>(p₀, r₀)</c> (svislice z akcelerometru nebo z komplementarniho filtru
    /// v mapperu). Ma-li stav naklon (5b), je merenie implicitni:
    /// <c>h(x) = θ + b_c + z − ψ(m, x_p, x_r)</c>, takze reziduum je <c>ψ(m, x_p, x_r) − θ − b_c</c>
    /// a filtr dostane vazbu naklon–kurz (∂h/∂p, ∂h/∂r z centralni diference ZABALENE do ±π; u kurzu
    /// 180° by nezabalena vysla 31 414 misto 0). Bez naklonu ve stavu je to obycejne merenie kurzu
    /// <c>θ + b_c</c> s hodnotou <c>z</c>.
    ///
    /// <para><b>Zpozdeni prumeru:</b> pole je prumer za okno a dava kurz ve stredu okna; razitko je
    /// konec okna. Ke kurzu z pole se proto pricita <c>lag</c> = natoceni tela od stredniho casu
    /// vzorku do razitka (<see cref="FieldWindow.PhaseLag"/>, z gyra) — jinak by v zatacce 0,3 rad/s
    /// zaostaval o 4,3° (revize faze 5b, 25. 11. 2026). Konstanta, do jakobianu nevstupuje.</para>
    /// </summary>
    public sealed class FieldHeadingMeasurement : IMeasurement
    {
        private const double Krok = 1e-4;   // krok centralni diference [rad]
        private readonly int ip, ir, bc;
        private readonly double mx, my, mz, decl, lag;
        private readonly Vector<double> z;
        private readonly Matrix<double> r;

        /// <param name="layout">Rozlozeni stavu.</param>
        /// <param name="mx">Pole v tele FLU, slozka x (prumer za okno).</param>
        /// <param name="my">Slozka y.</param>
        /// <param name="mz">Slozka z.</param>
        /// <param name="pitch0">Pitch linearizace [rad].</param>
        /// <param name="roll0">Roll linearizace [rad].</param>
        /// <param name="declination">Konstanta D [rad] (<see cref="FusionConfig.FieldHeadingOffsetRad"/>).</param>
        /// <param name="std">Sigma [rad].</param>
        /// <param name="t">Cas porizeni.</param>
        /// <param name="lag">Natoceni tela [rad, + CCW] od stredniho casu prumeru pole do <paramref name="t"/>.</param>
        public FieldHeadingMeasurement(StateLayout layout, double mx, double my, double mz, double pitch0, double roll0,
                                       double declination, double std, DateTime t, double lag = 0)
        {
            ip = layout?.HasTilt == true ? layout.TiltPitch : -1;
            ir = layout?.HasTilt == true ? layout.TiltRoll : -1;
            bc = layout?.CompassBias ?? -1;
            this.mx = mx; this.my = my; this.mz = mz; decl = declination;
            this.lag = double.IsFinite(lag) ? lag : 0;
            z = Vector<double>.Build.Dense(1, Conversions.NormalizeOrientation(Psi(pitch0, roll0)));
            r = Matrix<double>.Build.Dense(1, 1, std * std);
            TimeStamp = t;
        }

        /// <inheritdoc/>
        public DateTime TimeStamp { get; }
        /// <inheritdoc/>
        public string Source => "IMU/fieldheading";
        /// <inheritdoc/>
        public Vector<double> Value => z;
        /// <inheritdoc/>
        public Matrix<double> NoiseCovariance => r;
        /// <inheritdoc/>
        public double? GateThreshold { get; set; }
        /// <inheritdoc/>
        public GateMode GateMode { get; set; } = GateMode.Reject;
        /// <inheritdoc/>
        public double? MaxStep => null;
        /// <summary>Je merenie zavisle na naklonu ve stavu (5b)?</summary>
        public bool UsesTiltState => ip >= 0;

        private double Psi(double p, double rr) => TiltMath.FieldHeading(mx, my, mz, p, rr, decl) + lag;

        /// <inheritdoc/>
        public Vector<double> Predict(Vector<double> x)
        {
            double h = x[EKFModel.ITh] + (bc >= 0 ? x[bc] : 0);
            if (ip >= 0) h += TiltMath.Wrap(z[0] - Psi(x[ip], x[ir]));
            return Vector<double>.Build.Dense(1, Conversions.NormalizeOrientation(h));
        }

        /// <inheritdoc/>
        public Matrix<double> Jacobian(Vector<double> x)
        {
            var H = Matrix<double>.Build.Dense(1, x.Count);
            H[0, EKFModel.ITh] = 1;
            if (bc >= 0) H[0, bc] = 1;
            if (ip >= 0)
            {
                double p = x[ip], rr = x[ir];
                H[0, ip] = -TiltMath.Wrap(Psi(p + Krok, rr) - Psi(p - Krok, rr)) / (2 * Krok);
                H[0, ir] = -TiltMath.Wrap(Psi(p, rr + Krok) - Psi(p, rr - Krok)) / (2 * Krok);
            }
            return H;
        }

        /// <inheritdoc/>
        public Vector<double> Residual(Vector<double> z, Vector<double> hx)
            => Vector<double>.Build.Dense(1, Conversions.NormalizeOrientation(z[0] - hx[0]));
    }
}
