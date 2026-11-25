using System.Collections.Generic;

namespace ARBot.Common.Fusion
{
    /// <summary>
    /// Rozlozeni stavoveho vektoru <see cref="EKFModel"/>: jadro <c>[X, Y, θ, v, ω]</c> na pevnych
    /// indexech <see cref="EKFModel.IX"/> az <see cref="EKFModel.IW"/> a za nim volitelne
    /// <b>chybove stavy senzoru</b> (bias gyra, pozdeji bias kompasu, chyba GPS polohy, meritko
    /// odometrie). Co ve stavu je, rika <see cref="FusionConfig"/>; vychozi konfigurace nema zadny
    /// chybovy stav, takze stav ma 5 slozek a filtr se chova jako do 24. 11. 2026.
    ///
    /// <para><b>Proc samostatna trida.</b> Indexy chybovych stavu potrebuje model (predikce,
    /// <c>Q</c>), mapper (merenie gyra meri <c>ω + b_g</c>) i rozbory zaznamu. Kdyby si je kazdy
    /// pocital sam, staci jedna nesrovnalost a merenie by sahlo na cizi slozku stavu. Rozlozeni se
    /// proto spocte jednou z konfigurace a <see cref="EKFModel.Layout"/> ho nese dal.</para>
    ///
    /// <para><b>Jadro se nikdy nehybe.</b> <see cref="StateSigma"/>, telemetrie i starsi zaznamy
    /// pocitaji s <c>IX=0 … IW=4</c>; chybove stavy jdou az za ne.</para>
    ///
    /// <para>Plan a duvody: doc/plan-ekf-chyby-senzoru.md, tema registru
    /// <c>lok-bias-senzoru-jako-stav-ekf</c>.</para>
    /// </summary>
    public sealed class StateLayout
    {
        /// <summary>Jmeno biasu gyra (osa Z tela) v <see cref="RobotState.SensorErrors"/>; hodnota v rad/s.</summary>
        public const string GyroBiasName = "gyro_bias";

        /// <summary>Jmeno biasu kompasu (yaw VN100) v <see cref="RobotState.SensorErrors"/>; hodnota v rad.</summary>
        public const string CompassBiasName = "compass_bias";

        /// <summary>Jmeno biasu gyra osy X tela (s naklonem ve stavu, faze 5b); hodnota v rad/s.</summary>
        public const string GyroBiasXName = "gyro_bias_x";

        /// <summary>Jmeno biasu gyra osy Y tela (s naklonem ve stavu, faze 5b); hodnota v rad/s.</summary>
        public const string GyroBiasYName = "gyro_bias_y";

        /// <summary>Pocet slozek stavu (jadro + chybove stavy).</summary>
        public int Dim { get; }

        /// <summary>
        /// Index biasu gyra (osa Z tela, rad/s; <c>IMU/gyro</c> meri <c>ω + b_g</c>),
        /// nebo -1, kdyz ho stav nema (<see cref="FusionConfig.GyroBiasState"/>).
        /// </summary>
        public int GyroBias { get; }

        /// <summary>
        /// Index biasu kompasu (rad; <c>IMU/heading</c> meri <c>θ + b_c</c>), nebo -1, kdyz ho stav
        /// nema (<see cref="FusionConfig.CompassBiasState"/>). Jde az za biasem gyra.
        /// </summary>
        public int CompassBias { get; }

        /// <summary>
        /// Index pitch [rad] (nos nahoru kladny, konvence VN100, <see cref="TiltMath"/>), nebo -1, kdyz
        /// stav naklon nema (<see cref="FusionConfig.TiltState"/>, faze 5b). Za nim nasleduje v tomto
        /// poradi roll, rychlosti ω_x a ω_y tela a biasy gyra x a y.
        /// </summary>
        public int TiltPitch { get; }

        /// <summary>Index roll [rad] (pravy bok dolu kladny), nebo -1.</summary>
        public int TiltRoll { get; }

        /// <summary>Index uhlove rychlosti tela kolem osy X (FLU) [rad/s], nebo -1.</summary>
        public int TiltRateX { get; }

        /// <summary>Index uhlove rychlosti tela kolem osy Y (FLU) [rad/s], nebo -1.</summary>
        public int TiltRateY { get; }

        /// <summary>Index biasu gyra osy X [rad/s] (gyro x meri <c>ω_x + b_x</c>), nebo -1.</summary>
        public int GyroBiasX { get; }

        /// <summary>Index biasu gyra osy Y [rad/s], nebo -1.</summary>
        public int GyroBiasY { get; }

        private StateLayout(int dim, int gyroBias, int compassBias, int tilt)
        {
            Dim = dim;
            GyroBias = gyroBias;
            CompassBias = compassBias;
            TiltPitch = tilt;
            TiltRoll = tilt >= 0 ? tilt + 1 : -1;
            TiltRateX = tilt >= 0 ? tilt + 2 : -1;
            TiltRateY = tilt >= 0 ? tilt + 3 : -1;
            GyroBiasX = tilt >= 0 ? tilt + 4 : -1;
            GyroBiasY = tilt >= 0 ? tilt + 5 : -1;
        }

        /// <summary>Ma stav naklon (faze 5b)?</summary>
        public bool HasTilt => TiltPitch >= 0;

        /// <summary>
        /// Rozlozeni podle konfigurace. Je to cista funkce konfigurace v okamziku volani —
        /// <see cref="EKFModel"/> si ho spocte pri vytvoreni a zmena konfigurace potom uz stav
        /// nezmeni.
        /// </summary>
        public static StateLayout From(FusionConfig cfg)
        {
            int n = EKFModel.N;
            int gyro = -1, compass = -1, tilt = -1;
            if (cfg != null && cfg.GyroBiasState) gyro = n++;
            if (cfg != null && cfg.CompassBiasState) compass = n++;
            if (cfg != null && cfg.TiltState) { tilt = n; n += 6; }
            return new StateLayout(n, gyro, compass, tilt);
        }

        /// <summary>Ma stav nejaky chybovy stav senzoru?</summary>
        public bool HasErrorStates => Dim > EKFModel.N;

        /// <summary>
        /// Chybove stavy jako dvojice (jmeno, index) v poradi ve stavu — pro vypis do
        /// <see cref="RobotState.SensorErrors"/> a do zpravy.
        /// </summary>
        public IEnumerable<(string Name, int Index)> ErrorStates()
        {
            if (GyroBias >= 0) yield return (GyroBiasName, GyroBias);
            if (CompassBias >= 0) yield return (CompassBiasName, CompassBias);
            if (GyroBiasX >= 0) yield return (GyroBiasXName, GyroBiasX);
            if (GyroBiasY >= 0) yield return (GyroBiasYName, GyroBiasY);
        }
    }

    /// <summary>
    /// Odhad jednoho chyboveho stavu senzoru z fuze: hodnota a jeji smerodatna odchylka
    /// v jednotkach stavu (bias gyra v rad/s, bias kompasu v rad). Jmena jsou konstanty v
    /// <see cref="StateLayout"/>.
    /// </summary>
    public readonly struct SensorErrorEstimate
    {
        /// <summary>Jmeno stavu (napr. <see cref="StateLayout.GyroBiasName"/>).</summary>
        public string Name { get; }
        /// <summary>Odhad v jednotkach stavu.</summary>
        public double Value { get; }
        /// <summary>Smerodatna odchylka odhadu (odmocnina diagonaly P) v jednotkach stavu.</summary>
        public double Std { get; }

        /// <summary>Vytvori odhad.</summary>
        public SensorErrorEstimate(string name, double value, double std)
        {
            Name = name;
            Value = value;
            Std = std;
        }
    }
}
