using System;
using System.IO;
using ARBot.Common.Fusion;
using MathNet.Numerics.LinearAlgebra;

namespace ARBot.Common.Logs
{
    /// <summary>
    /// Odvozena (mezivysledkova) zprava: fuzovany <see cref="RobotState"/> v danem case.
    /// Role "odvozene" - pri replay se regeneruje a diffuje, neni replay-vstup.
    /// </summary>
    [Serializable()]
    public class RobotStateMsg : Message, IHasCaptureTime
    {
        /// <summary>
        /// Format verze 4 (25. 11. 2026): naklon <see cref="Pitch"/>, <see cref="Roll"/>, jejich sigma
        /// a <see cref="TiltSource"/> (faze 5, doc/plan-ekf-faze5-naklony.md); ve verzich 1–3 naklon
        /// nebyl a cte se jako <see cref="Fusion.TiltSource.None"/>. Verze 3 (24. 11. 2026): pridane odhady chybovych stavu senzoru
        /// <see cref="SensorErrors"/> (doc/plan-ekf-chyby-senzoru.md). Verze 2 (4. 10. 2026):
        /// odometricka poza <see cref="OdomX"/>, <see cref="OdomY"/>, <see cref="OdomTheta"/>
        /// (lp-grid-odometricka-soustava).
        /// </summary>
        public const int FormatVersion = 4;

        /// <summary>Poloha na vychod [m].</summary>
        public double X;
        /// <summary>Poloha na sever [m].</summary>
        public double Y;
        /// <summary>Orientace [rad], matematicky.</summary>
        public double Theta;
        /// <summary>Rychlost ve smeru orientace [m/s].</summary>
        public double V;
        /// <summary>Uhlova rychlost [rad/s].</summary>
        public double Omega;
        /// <summary>Cas, ke kteremu stav plati.</summary>
        public DateTime TimeStamp;
        /// <summary>
        /// Kovariance stavu, muze byt null. Jadro 5x5; s chybovymi stavy senzoru vetsi
        /// (rozmer se zapisuje s matici, takze starsi i novejsi zpravy se ctou stejne).
        /// </summary>
        public Matrix<double> Covariance;
        /// <summary>Poloha v odometricke soustave na vychod [m] (viz <see cref="OdomPose"/>).</summary>
        public double OdomX;
        /// <summary>Poloha v odometricke soustave na sever [m].</summary>
        public double OdomY;
        /// <summary>Orientace v odometricke soustave [rad], matematicky.</summary>
        public double OdomTheta;
        /// <summary>
        /// Odhady chybovych stavu senzoru (viz <see cref="RobotState.SensorErrors"/>); <c>null</c>,
        /// kdyz je fuze nema nebo je zprava starsi nez verze 3.
        /// </summary>
        public SensorErrorEstimate[] SensorErrors;
        /// <summary>Predozadni naklon [rad], nos nahoru kladny (od verze 4).</summary>
        public double Pitch;
        /// <summary>Naklon do boku [rad], pravy bok dolu kladny (od verze 4).</summary>
        public double Roll;
        /// <summary>Sigma <see cref="Pitch"/> [rad]; NaN, kdyz naklon neni z fuze (od verze 4).</summary>
        public double PitchStd = double.NaN;
        /// <summary>Sigma <see cref="Roll"/> [rad]; NaN, kdyz naklon neni z fuze (od verze 4).</summary>
        public double RollStd = double.NaN;
        /// <summary>Odkud naklon je (od verze 4; starsi zpravy <see cref="Fusion.TiltSource.None"/>).</summary>
        public TiltSource TiltSource;

        /// <summary>
        /// Nese zprava odometrickou pozu? Ve verzi 1 neni — tam jsou <see cref="OdomX"/> atd. nuly
        /// a rozbor zaznamu je nesmi brat jako „robot stal v pocatku".
        /// </summary>
        public bool HasOdom => Verze >= 2;

        /// <summary>Cas porizeni = <see cref="TimeStamp"/>.</summary>
        DateTime IHasCaptureTime.CaptureTime => TimeStamp;

        public RobotStateMsg() : base("RobotStateMsg", FormatVersion)
        {
        }

        public RobotStateMsg(RobotState s) : this()
        {
            X = s.X;
            Y = s.Y;
            Theta = s.Theta;
            V = s.V;
            Omega = s.Omega;
            TimeStamp = s.TimeStamp;
            Covariance = s.Covariance;
            OdomX = s.OdomX;
            OdomY = s.OdomY;
            OdomTheta = s.OdomTheta;
            SensorErrors = s.SensorErrors;
            Pitch = s.Pitch;
            Roll = s.Roll;
            PitchStd = s.PitchStd;
            RollStd = s.RollStd;
            TiltSource = s.TiltSource;
        }

        /// <summary>Typovany pohled na obsah zpravy.</summary>
        public RobotState ToRobotState() => new RobotState
        {
            X = X,
            Y = Y,
            Theta = Theta,
            V = V,
            Omega = Omega,
            TimeStamp = TimeStamp,
            Covariance = Covariance,
            OdomX = OdomX,
            OdomY = OdomY,
            OdomTheta = OdomTheta,
            SensorErrors = SensorErrors,
            Pitch = Pitch,
            Roll = Roll,
            PitchStd = PitchStd,
            RollStd = RollStd,
            TiltSource = TiltSource,
        };

        public override void ToData(BinaryWriter bw)
        {
            bw.Write(X);
            bw.Write(Y);
            bw.Write(Theta);
            bw.Write(V);
            bw.Write(Omega);
            Write(bw, TimeStamp);
            bw.Write(Covariance != null);
            if (Covariance != null)
                Write(bw, Covariance);
            if (Verze >= 2)
            {
                bw.Write(OdomX);
                bw.Write(OdomY);
                bw.Write(OdomTheta);
            }
            if (Verze >= 3)
            {
                int n = SensorErrors?.Length ?? 0;
                bw.Write(n);
                for (int i = 0; i < n; i++)
                {
                    bw.Write(SensorErrors[i].Name ?? "");
                    bw.Write(SensorErrors[i].Value);
                    bw.Write(SensorErrors[i].Std);
                }
            }
            if (Verze >= 4)
            {
                bw.Write((byte)TiltSource);
                bw.Write(Pitch);
                bw.Write(Roll);
                bw.Write(PitchStd);
                bw.Write(RollStd);
            }
        }

        public override void FromData(BinaryReader br)
        {
            X = br.ReadDouble();
            Y = br.ReadDouble();
            Theta = br.ReadDouble();
            V = br.ReadDouble();
            Omega = br.ReadDouble();
            TimeStamp = ReadDateTime(br);
            if (br.ReadBoolean())
                Covariance = ReadMatrixDouble(br);
            // Verze 1 odometrii nenese - zustava 0 (a HasOdom = false).
            if (Verze >= 2)
            {
                OdomX = br.ReadDouble();
                OdomY = br.ReadDouble();
                OdomTheta = br.ReadDouble();
            }
            // Verze 1 a 2 chybove stavy nenesou - zustava null.
            if (Verze >= 3)
            {
                int n = br.ReadInt32();
                if (n > 0)
                {
                    SensorErrors = new SensorErrorEstimate[n];
                    for (int i = 0; i < n; i++)
                        SensorErrors[i] = new SensorErrorEstimate(br.ReadString(), br.ReadDouble(), br.ReadDouble());
                }
            }
            // Verze 1 az 3 naklon nenesou - zustava TiltSource.None.
            if (Verze >= 4)
            {
                TiltSource = (TiltSource)br.ReadByte();
                Pitch = br.ReadDouble();
                Roll = br.ReadDouble();
                PitchStd = br.ReadDouble();
                RollStd = br.ReadDouble();
            }
        }

        public override Message Build() => new RobotStateMsg();

        public override string ToString()
            => string.Format("RobotStateMsg X={0:F2} Y={1:F2} th={2:F3} v={3:F2} w={4:F3}", X, Y, Theta, V, Omega);
    }
}
