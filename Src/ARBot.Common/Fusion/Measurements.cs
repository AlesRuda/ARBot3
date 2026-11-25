using System;
using ARBot.Common.Common;
using MathNet.Numerics.LinearAlgebra;

namespace ARBot.Common.Fusion
{
    /// <summary>
    /// Merenie polohy [X, Y] (GPS, kamera pose, lokalni mapa).
    /// </summary>
    public class PositionMeasurement : IMeasurement
    {
        private readonly Vector<double> z;
        private readonly Matrix<double> r;
        public DateTime TimeStamp { get; }
        public string Source { get; }
        public double? GateThreshold { get; set; }
        public GateMode GateMode { get; set; } = GateMode.Reject;
        public double? MaxStep { get; set; }
        public double? MaxPositionStep { get; set; }

        public PositionMeasurement(double x, double y, double stdX, double stdY, DateTime t, string source)
        {
            z = Vector<double>.Build.DenseOfArray(new[] { x, y });
            r = Matrix<double>.Build.DenseOfDiagonalArray(new[] { stdX * stdX, stdY * stdY });
            TimeStamp = t;
            Source = source;
        }

        public Vector<double> Value => z;
        public Matrix<double> NoiseCovariance => r;

        public Vector<double> Predict(Vector<double> x)
            => Vector<double>.Build.DenseOfArray(new[] { x[EKFModel.IX], x[EKFModel.IY] });

        public Matrix<double> Jacobian(Vector<double> x)
        {
            var H = Matrix<double>.Build.Dense(2, x.Count);
            H[0, EKFModel.IX] = 1;
            H[1, EKFModel.IY] = 1;
            return H;
        }

        public Vector<double> Residual(Vector<double> z, Vector<double> hx) => z - hx;
    }

    /// <summary>
    /// Merenie orientace theta (kompas z VN100, GPS kurz, kamera). Reziduum je zabaleno do +-pi.
    /// Volitelne posunute o <b>bias kompasu</b>: <c>h(x) = theta + x[biasIndex]</c>
    /// (<see cref="StateLayout.CompassBias"/>); bias nese jen kompas, ne GPS kurz ani koridor.
    /// </summary>
    public class HeadingMeasurement : IMeasurement
    {
        private readonly Vector<double> z;
        private readonly Matrix<double> r;
        private readonly int biasIdx;
        public DateTime TimeStamp { get; }
        public string Source { get; }
        public double? GateThreshold { get; set; }
        public GateMode GateMode { get; set; } = GateMode.Reject;
        public double? MaxStep { get; set; }
        public double? MaxPositionStep { get; set; }

        /// <param name="theta">Namereny kurz [rad], matematicky.</param>
        /// <param name="std">Sigma merenia [rad].</param>
        /// <param name="t">Cas porizeni.</param>
        /// <param name="source">Nazev zdroje pro logovani a diagnostiku.</param>
        /// <param name="biasIndex">Index biasu kompasu ve stavu; -1 = merenie meri primo theta (vychozi).</param>
        public HeadingMeasurement(double theta, double std, DateTime t, string source, int biasIndex = -1)
        {
            biasIdx = biasIndex;
            z = Vector<double>.Build.Dense(1, Conversions.NormalizeOrientation(theta));
            r = Matrix<double>.Build.Dense(1, 1, std * std);
            TimeStamp = t;
            Source = source;
        }

        public Vector<double> Value => z;
        public Matrix<double> NoiseCovariance => r;

        /// <summary>
        /// Index biasu kompasu, o ktery je merenie posunute, nebo -1. Index za koncem stavu je chyba
        /// skladani - <see cref="Predict"/> a <see cref="Jacobian"/> pak hodi vyjimku.
        /// </summary>
        public int BiasIndex => biasIdx;

        public Vector<double> Predict(Vector<double> x)
            => Vector<double>.Build.Dense(1, biasIdx >= 0 ? x[EKFModel.ITh] + x[biasIdx] : x[EKFModel.ITh]);

        public Matrix<double> Jacobian(Vector<double> x)
        {
            var H = Matrix<double>.Build.Dense(1, x.Count);
            H[0, EKFModel.ITh] = 1;
            if (biasIdx >= 0) H[0, biasIdx] = 1;
            return H;
        }

        public Vector<double> Residual(Vector<double> z, Vector<double> hx)
            => Vector<double>.Build.Dense(1, Conversions.NormalizeOrientation(z[0] - hx[0]));
    }

    /// <summary>
    /// Merenie jedne skalarni slozky stavu podle indexu (rychlost v, uhlova rychlost omega),
    /// volitelne posunute o <b>chybovy stav senzoru</b>: <c>h(x) = x[idx] + x[biasIndex]</c>
    /// (gyro meri <c>ω + b_g</c>, viz <see cref="StateLayout.GyroBias"/>).
    /// Pouzij tovarni metody <see cref="Velocity"/> a <see cref="AngularRate"/>.
    /// </summary>
    public class ScalarStateMeasurement : IMeasurement
    {
        private readonly int idx;
        private readonly int biasIdx;
        private readonly Vector<double> z;
        private readonly Matrix<double> r;
        public DateTime TimeStamp { get; }
        public string Source { get; }
        public double? GateThreshold { get; set; }
        public GateMode GateMode { get; set; } = GateMode.Reject;
        public double? MaxStep { get; set; }
        public double? MaxPositionStep { get; set; }

        /// <param name="stateIndex">Index merene slozky stavu.</param>
        /// <param name="value">Namerena hodnota v jednotkach slozky.</param>
        /// <param name="std">Sigma merenia.</param>
        /// <param name="t">Cas porizeni.</param>
        /// <param name="source">Nazev zdroje pro logovani a diagnostiku.</param>
        /// <param name="biasIndex">Index chyboveho stavu, o ktery je merenie posunute; -1 = zadny
        /// (vychozi, merenie meri primo slozku stavu).</param>
        public ScalarStateMeasurement(int stateIndex, double value, double std, DateTime t, string source,
                                      int biasIndex = -1)
        {
            idx = stateIndex;
            biasIdx = biasIndex;
            z = Vector<double>.Build.Dense(1, value);
            r = Matrix<double>.Build.Dense(1, 1, std * std);
            TimeStamp = t;
            Source = source;
        }

        public Vector<double> Value => z;
        public Matrix<double> NoiseCovariance => r;

        /// <summary>
        /// Index chyboveho stavu, o ktery je merenie posunute, nebo -1. Index za koncem stavu je
        /// chyba skladani (mapper a model maji jine rozlozeni) — <see cref="Jacobian"/> pak hodi
        /// vyjimku, nic se tise neprehlizi.
        /// </summary>
        public int BiasIndex => biasIdx;

        public Vector<double> Predict(Vector<double> x)
            => Vector<double>.Build.Dense(1, biasIdx >= 0 ? x[idx] + x[biasIdx] : x[idx]);

        public Matrix<double> Jacobian(Vector<double> x)
        {
            var H = Matrix<double>.Build.Dense(1, x.Count);
            H[0, idx] = 1;
            if (biasIdx >= 0) H[0, biasIdx] = 1;
            return H;
        }

        public Vector<double> Residual(Vector<double> z, Vector<double> hx) => z - hx;

        /// <summary>
        /// Kopie merenia s jinou hodnotou; vsechno ostatni (slozka stavu, index biasu, sigma, cas,
        /// zdroj, brana, limity kroku) zustava. Pro protifakty v rozborech (napr. posun gyra
        /// v <c>ARBot.Analyze gyrokola</c>), kde nove postavene merenie ztracelo index biasu
        /// a branu klidu.
        /// </summary>
        public ScalarStateMeasurement WithValue(double value)
            => new ScalarStateMeasurement(idx, value, Math.Sqrt(r[0, 0]), TimeStamp, Source, biasIdx)
            {
                GateThreshold = GateThreshold, GateMode = GateMode, MaxStep = MaxStep, MaxPositionStep = MaxPositionStep,
            };

        /// <summary>Merenie rychlosti v (odometrie, GPS speed, kamera).</summary>
        public static ScalarStateMeasurement Velocity(double v, double std, DateTime t, string source)
            => new ScalarStateMeasurement(EKFModel.IV, v, std, t, source);

        /// <summary>
        /// Merenie uhlove rychlosti omega (gyro, odometrie, kamera). <paramref name="biasIndex"/>
        /// = index biasu ve stavu (<see cref="StateLayout.GyroBias"/>), kdyz senzor meri
        /// <c>ω + b</c>; -1 = merenie bez biasu.
        /// </summary>
        public static ScalarStateMeasurement AngularRate(double w, double std, DateTime t, string source,
                                                         int biasIndex = -1)
            => new ScalarStateMeasurement(EKFModel.IW, w, std, t, source, biasIndex);
    }

    /// <summary>
    /// Merenie polohy PODEL JEDNE OSY: <c>h(x) = u . p</c>, kde <c>u</c> je jednotkovy vektor osy
    /// a <c>p = (X, Y)</c>. Viz doc/map-correlation-localization.md.
    ///
    /// <para><b>K cemu:</b> korelace s mapou zna polohu dobre v jednom smeru a spatne v kolmem
    /// (na prime ceste napric ano, podel ne). <see cref="PositionMeasurement"/> ma R jen
    /// DIAGONALNI v osach sveta, takze otocenou anizotropni kovarianci nepobere. Dve tato merenia
    /// po vlastnich osach kovariance to resi exaktne - a "podel nevim" je vyjadreno tim, ze se ta
    /// osa posle s velkou sigmou nebo vubec, ne trikem s nekonecnem.</para>
    /// </summary>
    public class AxisOffsetMeasurement : IMeasurement
    {
        private readonly Vector<double> z;
        private readonly Matrix<double> r;
        private readonly double ax;
        private readonly double ay;

        public DateTime TimeStamp { get; }
        public string Source { get; }
        public double? GateThreshold { get; set; }
        public GateMode GateMode { get; set; } = GateMode.Reject;
        public double? MaxStep { get; set; }
        public double? MaxPositionStep { get; set; }

        /// <param name="axisX">Slozka osy na vychod (nemusi byt normovana).</param>
        /// <param name="axisY">Slozka osy na sever (nemusi byt normovana).</param>
        /// <param name="value">Namerena projekce polohy na osu [m].</param>
        /// <param name="std">Sigma merenia [m].</param>
        /// <param name="t">Cas porizeni.</param>
        /// <param name="source">Nazev zdroje pro logovani.</param>
        public AxisOffsetMeasurement(double axisX, double axisY, double value, double std,
                                     DateTime t, string source)
        {
            double len = Math.Sqrt(axisX * axisX + axisY * axisY);
            if (!(len > 0) || double.IsNaN(len) || double.IsInfinity(len))
                throw new ArgumentException("Osa merenia musi byt nenulovy konecny vektor.", nameof(axisX));

            ax = axisX / len;
            ay = axisY / len;
            z = Vector<double>.Build.Dense(1, value);
            r = Matrix<double>.Build.Dense(1, 1, std * std);
            TimeStamp = t;
            Source = source;
        }

        public Vector<double> Value => z;
        public Matrix<double> NoiseCovariance => r;

        public Vector<double> Predict(Vector<double> x)
            => Vector<double>.Build.Dense(1, ax * x[EKFModel.IX] + ay * x[EKFModel.IY]);

        public Matrix<double> Jacobian(Vector<double> x)
        {
            var H = Matrix<double>.Build.Dense(1, x.Count);
            H[0, EKFModel.IX] = ax;
            H[0, EKFModel.IY] = ay;
            return H;
        }

        public Vector<double> Residual(Vector<double> z, Vector<double> hx) => z - hx;
    }
}
