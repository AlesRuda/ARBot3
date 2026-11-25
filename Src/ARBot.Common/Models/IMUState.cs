using ARBot.Common.Common;
using ARBot.Common.Devices;
using ARBot.Common.Logs;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace ARBot.Common.Models
{
    /// <summary>
    /// Mereni inercialni jednotky.
    /// </summary>
    /// <remarks>
    /// KONVENCE SOURADNICOVYCH SYSTEMU:
    /// - Surova inercialni mereni (Magnetometer, Acceleration, AngularAcceleration,
    ///   AngularVelocity) jsou v BODY framu senzoru (osy telesa: X vpred, Y vlevo, Z nahoru).
    /// - Navigacni veliciny (Translation, Velocity, Rotation) jsou v REFERENCNIM framu ZDROJE,
    ///   ktery NENI u vsech senzoru stejny:
    ///     * VN-100 IMU (ma magnetometr i akcelerometr): Rotation je ABSOLUTNI atitude v ENU
    ///       (sever z magnetometru, dolu z gravitace). Prevod z NED resi driver.
    ///     * T265 trekovaci kamera (NEMA magnetometr): vlastni VIO frame - pocatek pri startu,
    ///       gravitacne zarovnany, takze PITCH/ROLL jsou absolutni, ale YAW i poloha jsou jen
    ///       RELATIVNI (bez severu). Do ENU je nutne yaw/polohu teprve zarovnat (napr. pres
    ///       GPS kurz nebo kompas).
    /// Fuze proto z T265 bere pitch/roll absolutne, ale yaw a polohu jen jako relativni (delta),
    /// resp. az po zarovnani na ENU.
    /// </remarks>
    public class IMUState: SensorStateBase, ICloneable, IHistoryItem<IMUState>, INamedMessage
    {
        /// <summary>
        /// Udaje z magnetometru [BODY frame]. Surove pole senzoru.
        /// </summary>
        public Vector3? Magnetometer;
        /// <summary>
        /// <b>NEKOMPENZOVANE</b> magneticke pole [G, BODY frame] — tak, jak ho cidlo meri,
        /// <b>PRED</b> kompenzaci registrem 23. <c>null</c> u zdroju, ktere ho neposilaji
        /// (T265, virtualni IMU, zaznamy starsi nez format 4).
        ///
        /// <para><b>Nacpak.</b> <see cref="Magnetometer"/> je pole PO palubni kompenzaci, takze
        /// prolozeni kalibrace nad nim by dalo <b>korekci korekce</b> — a ze zaznamu se to
        /// NEPOZNA (elipsoida uz kompenzovanych dat je priblizne vycentrovana, coz je od dobreho
        /// zeleza nerozeznatelne). Se surovym polem je ten predpoklad odstranen konstrukcne
        /// a offline prolozeni jde udelat z KTERÉHOKOLI zaznamu, i kdyz je v senzoru kalibrace
        /// aktivni. Viz doc/plan-vn100-kalibrace.md.</para>
        /// </summary>
        public Vector3? MagnetometerRaw;
        /// <summary>
        /// Uhlova rychlost rad/s [BODY frame] <b>BEZ dynamickeho odhadu biasu</b> z filtru senzoru
        /// (VN100 <c>UncompGyro</c>: jen tovarni a uzivatelska kalibrace). <c>null</c> u zdroju,
        /// ktere ho neposilaji, a u zaznamu starsich nez format 5.
        ///
        /// <para><b>Nacpak (24. 9. 2026).</b> <see cref="AngularVelocity"/> z VN100 je
        /// kompenzovane odhadem biasu z palubniho filtru (VPE). 23. 9. 2026 ujel kurz o ~1 °/s a ze
        /// zaznamu nebylo poznat, jestli je to gyro, nebo chybny odhad biasu ve filtru. Rozdil
        /// <c>AngularVelocity − AngularVelocityRaw</c> je prave ten odhad.</para>
        /// </summary>
        public Vector3? AngularVelocityRaw;

        /// <summary>
        /// Zrychleni BEZ kompenzace z filtru VN (<c>UncompAccel</c>, ICD 2.4.2), merna sila v tele FLU
        /// [m/s²]; jen s <c>vnout=v6</c> (od verze 6), jinak <c>null</c>. <see cref="Acceleration"/> nese
        /// i dynamickou kompenzaci biasu z VPE, takze naklon proti nemu je zcasti sebereferencni
        /// (doc/imu-and-frames.md, „Rozbor 14. 10. 2026“).
        /// </summary>
        public Vector3? AccelerationRaw;

        /// <summary>
        /// Stav VPE (<c>VpeStatus</c>, ICD 2.5.1, novejsi nazev AhrsStatus): 16 bitu - kvalita atitudy,
        /// uroven magneticke a akceleracni poruchy, saturace. Jen s <c>vnout=v6</c> (od verze 6), jinak
        /// <c>null</c>. Bity dekoduje rozbor zaznamu, ne driver.
        /// </summary>
        public ushort? VpeStatus;
        /// <summary>
        /// Teplota senzoru [°C]; <c>null</c> = zdroj ji neposila (T265, virtualni IMU, format &lt; 5).
        /// Bias gyra na teplote zavisi - bez ni se drift biasu neda vysvetlit.
        /// </summary>
        public double? Temperature;
        /// <summary>
        /// Akcelerace v m/s^2 [BODY frame]. Surove mereni akcelerometru (vc. gravitace).
        /// </summary>
        public Vector3? Acceleration ;
        /// <summary>
        /// Uhlova akcelerace rad/s^2 [BODY frame].
        /// </summary>
        public Vector3? AngularAcceleration;
        /// <summary>
        /// Uhlova rychlost rad/s [BODY frame] (gyroskop). Slozka Z je rychlost staceni (yaw rate)
        /// pri rovinnem pohybu; pri naklonu je treba projekce pres pitch/roll.
        /// </summary>
        public Vector3? AngularVelocity;
        /// <summary>
        /// Posunuti od pocatecni pozice v metrech [referencni frame ZDROJE]. Typicky z T265 -
        /// pak je RELATIVNI k mistu startu (vlastni VIO frame), NENI to ENU.
        /// </summary>
        public Vector3? Translation;
        /// <summary>
        /// Rychlost v m/s [referencni frame ZDROJE]. Typicky z T265 (VIO frame), viz remarks tridy.
        /// </summary>
        public Vector3? Velocity;
        /// <summary>
        /// Atitude telesa. VN-100: ABSOLUTNI v ENU (sever z magnetometru). T265: gravitacne
        /// zarovnany VIO frame - pitch/roll absolutni, YAW relativni (bez severu). Viz remarks tridy.
        /// </summary>
        public Quaternion? Rotation;
        /// <summary>
        /// Odhad nejistoty orientace (1 sigma) v radianech jako [yaw, pitch, roll].
        /// Napr. z VN100 (attitude uncertainty / kovariance AHRS filtru). Slouzi jako
        /// zdroj kovariance mereni R pro fuzni filtr. null = neni k dispozici.
        /// </summary>
        public Vector3? OrientationUncertainty;

        DateTime IHistoryItem<IMUState>.TimeStamp { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

        /// <summary>
        /// Kvalita mereni 0- fail, 1-high  
        /// </summary>
        public double Confidence { get; set; }

        /// <summary>
        /// <b>Jmeno zdroje mereni</b> (napr. „VN100 IMU", „T265 925122110155", „VirtualIMU") -
        /// tatáž hodnota jako <see cref="ARBot.Common.Devices.ISensor.Name"/> toho senzoru.
        ///
        /// <para><b>Nacpak to je:</b> IMU muze byt v robotovi <b>vic</b> (VN100 i T265 jsou
        /// <c>IIMU</c>) a ze zpravy nebylo poznat, ze ktereho je - diagnostika „ktery senzor mlci"
        /// pak mluvila jen o „IMUState" bez puvodce. Pridano 4. 9. 2026 na zadani autora; kvuli tomu
        /// je verze formatu 2.</para>
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Je <see cref="Rotation"/> <b>absolutni v ENU</b> (yaw proti severu), nebo je yaw jen
        /// RELATIVNI k neznamemu pocatku?
        ///
        /// <para><b>Nacpak to je (6. 9. 2026):</b> VN100 ma magnetometr, takze jeho yaw je absolutni
        /// a smi se do fuze poslat jako <b>kurz</b>. T265 magnetometr NEMA — jeji yaw je relativni
        /// k orientaci pri startu pipeline, tedy o neznamou konstantu vedle. Poslat ho jako kurz by
        /// znamenalo <b>vnutit fuzi libovolne otoceny svet</b>; ze zpravy samotne to ale nebylo jak
        /// poznat, takze to musel vedet kazdy ctenar predem. Ted to rika zprava.</para>
        ///
        /// <para><b>Vychozi je <c>true</c></b> (absolutni) zamerne: tak se chovaly vsechny zdroje
        /// do teto zmeny a starsi zaznamy priznak nenesou. Kdo ho ma jinak, musi to rict — dnes
        /// jedine <c>T265TrackingCamera</c>.</para>
        ///
        /// <para><b>Pitch/roll je absolutni vzdy</b> (gravitace), i u T265 — priznak mluvi jen
        /// o yaw.</para>
        /// </summary>
        public bool HasAbsoluteHeading { get; set; } = true;

        /// <summary>
        /// Verze formatu serializace (viz doc/record-replay.md → Verzovani zprav).
        /// <b>2</b> = pribylo <see cref="Name"/>; verze 1 (starsi zaznamy) ho nenese a cte se dal.
        /// <b>3</b> = pribyl <see cref="HasAbsoluteHeading"/>; verze 1 a 2 ho nenesou a ctou se
        /// jako <c>true</c> — presne to totiz o svych zdrojich predpokladal kod do 6. 9. 2026.
        /// <b>4</b> = pribyl <see cref="MagnetometerRaw"/>; verze 1-3 ho nenesou a ctou se jako
        /// <c>null</c> (starsi zaznamy nekompenzovane pole opravdu neobsahuji).
        /// <b>5</b> = pribyly <see cref="AngularVelocityRaw"/> a <see cref="Temperature"/> (24. 9. 2026);
        /// starsi verze je nenesou a ctou se jako <c>null</c>.
        /// <b>6</b> = pribyly <see cref="AccelerationRaw"/> a <see cref="VpeStatus"/> (25. 11. 2026, faze 5,
        /// <c>vnout=v6</c>); starsi verze je nenesou a ctou se jako <c>null</c>.
        /// </summary>
        public const int FormatVersion = 6;

        /// <summary>
        /// Konstruktor
        /// </summary>
        public IMUState() : base(FormatVersion)
        {
        }

        /// <summary>
        /// Konstruktor
        /// </summary>
        public IMUState(Quaternion rotation) : this()
        {
            Rotation = rotation;
        }

        /// <summary>
        /// Konstruktor
        /// </summary>
        public IMUState(Quaternion rotation, Vector3 angularVelocity) : this()
        {
            Rotation = rotation;
            AngularVelocity = angularVelocity;
        }

        public IMUState Clone()
        {
            IMUState v = new IMUState();

            v.Acceleration = Acceleration;
            v.AngularAcceleration = AngularAcceleration;
            v.AngularVelocity = AngularVelocity;
            v.Confidence = Confidence;
            v.FrameNum = FrameNum;
            v.FramePickupPeriod = FramePickupPeriod;
            v.FrameReceivePeriod = FrameReceivePeriod;
            v.Rotation = Rotation;
            v.TimeStamp = TimeStamp;
            v.Translation = Translation;
            v.Velocity = Velocity;
            v.Magnetometer = Magnetometer;
            v.MagnetometerRaw = MagnetometerRaw;   // bez nej by se kalibrace prokladala z niceho
            v.AngularVelocityRaw = AngularVelocityRaw;
            v.AccelerationRaw = AccelerationRaw;   // verze 6 (vnout=v6)
            v.VpeStatus = VpeStatus;
            v.Temperature = Temperature;
            v.OrientationUncertainty = OrientationUncertainty;
            v.Name = Name;              // puvodce mereni se klonovanim nesmi ztratit
            v.HasAbsoluteHeading = HasAbsoluteHeading;   // jinak by se relativni yaw stal absolutnim

            return v;
        }

        object ICloneable.Clone()
        {
            return Clone();
        }

        /// <summary>
        /// Nevim co to presne je za operaci, ale je to zkopirovano z rs-pose-predict.cpp v samplech realsense
        /// </summary>
        /// <param name="v"></param>
        /// <returns></returns>
        Quaternion Exp(Vector3 v)
        {
            float x = v.X / 2;
            float y = v.Y / 2;
            float z = v.Z / 2;
            float th2 = x * x + y * y + z * z;
            float th = MathF.Sqrt(th2);
            float c = MathF.Cos(th);
            float s = th2 < 1e-9 ? 1 - th2 / 6 : MathF.Sin(th) / th;
            return new Quaternion(s * x, s * y, s * z, c);
        }
        /// <summary>
        /// Predikce budouciho stavu.
        /// </summary>
        /// <param name="ts">Pocet sekund do budoucna, kdy chci spocitat predikci</param>
        /// <returns></returns>
        public IMUState Predict(TimeSpan ts)
        {
            var s = Clone();
            float t = (float)ts.TotalSeconds;
            s.Translation = t * (t / 2 * s.Acceleration + s.Velocity) + s.Translation;
            s.Velocity = s.Velocity + t * s.Acceleration;
            Vector3 v = new Vector3();
            s.Rotation = Exp(t * (t / 2 * s.AngularAcceleration??v + s.AngularVelocity??v)) * s.Rotation;
            s.AngularVelocity = s.AngularVelocity + t * s.AngularVelocity;
            return s;
        }

        public override string ToString()
        {
            return string.Format("yaw={0}", YPR()?.Yaw);
        }

        private static Vector3? Interpolate(Vector3? prev, Vector3? next, float d)
        {
            if (next == null || prev == null)
                return null;
            return prev.Value + d * (next.Value - prev.Value);
        }

        /// <summary>
        /// K okamziku d provede predikci stavu a znich vezme stredni hodnotu.
        /// </summary>
        /// <param name="prev"></param>
        /// <param name="next"></param>
        /// <param name="d"></param>
        /// <returns></returns>
        public static IMUState InterpolateDynamic(IMUState prev, IMUState next, double d)
        {
            var s = next.Clone();
            var ts = (next.TimeStamp - prev.TimeStamp);

            var pp = prev.Predict(new TimeSpan((long)(ts.Ticks * d)));
            var pn = next.Predict(new TimeSpan((long)(ts.Ticks * (d - 1))));

            return InterpolateLinear(pp, pn, 0.5f);
        }

        /// <summary>
        /// Linearni imterpolace mezi dvama stavy
        /// </summary>
        /// <param name="prev"></param>
        /// <param name="next"></param>
        /// <param name="d"></param>
        /// <returns></returns>
        public static IMUState InterpolateLinear(IMUState prev, IMUState next, float d)
        {
            var s = next.Clone();
            s.Translation = Interpolate(prev.Translation, next.Translation, d);
            s.Velocity = Interpolate(prev.Velocity, next.Velocity, d);
            s.Acceleration = Interpolate(prev.Acceleration, next.Acceleration, d);
            s.Magnetometer = Interpolate(prev.Magnetometer, next.Magnetometer, d);

            if (prev.Rotation == null || next.Rotation == null)
                s.Rotation = null;
            else
                s.Rotation = Quaternion.Slerp(prev.Rotation.Value, next.Rotation.Value, d);
            s.AngularVelocity = Interpolate(prev.AngularVelocity, next.AngularVelocity, d);
            s.AngularAcceleration = Interpolate(prev.AngularAcceleration, next.AngularAcceleration, d);
            s.OrientationUncertainty = Interpolate(prev.OrientationUncertainty, next.OrientationUncertainty, d);

            return s;
        }

        public IMUState Interpolate(IMUState prev, IMUState next, float d)
        {
            return InterpolateLinear(prev, next, d);
        }


        /// <summary>
        /// Prevod na YPR
        /// </summary>
        /// <returns></returns>
        public YawPitchRoll YPR()
        {
            if (Rotation == null)
                return null;
            var ypr = new YawPitchRoll(Rotation.Value, YawPitchRoll.Euler.zxy);
//            ypr.TimeStamp = TimeStamp;
            return ypr;
        }

        public static Quaternion QuaternionFromRotationMatrix(Matrix4x4 matrix)
        {
            var num8 = (matrix.M11 + matrix.M22) + matrix.M33;
            Quaternion quaternion = new Quaternion();
            if (num8 > 0f)
            {
                var num = MathF.Sqrt((num8 + 1f));
                quaternion.W = num * 0.5f;
                num = 0.5f / num;
                quaternion.X = (matrix.M23 - matrix.M32) * num;
                quaternion.Y = (matrix.M31 - matrix.M13) * num;
                quaternion.Z = (matrix.M12 - matrix.M21) * num;
                return quaternion;
            }
            if ((matrix.M11 >= matrix.M22) && (matrix.M11 >= matrix.M33))
            {
                var num7 = MathF.Sqrt((((1f + matrix.M11) - matrix.M22) - matrix.M33));
                var num4 = 0.5f / num7;
                quaternion.X = 0.5f * num7;
                quaternion.Y = (matrix.M12 + matrix.M21) * num4;
                quaternion.Z = (matrix.M13 + matrix.M31) * num4;
                quaternion.W = (matrix.M23 - matrix.M32) * num4;
                return quaternion;
            }
            if (matrix.M22 > matrix.M33)
            {
                var num6 = MathF.Sqrt((((1f + matrix.M22) - matrix.M11) - matrix.M33));
                var num3 = 0.5f / num6;
                quaternion.X = (matrix.M21 + matrix.M12) * num3;
                quaternion.Y = 0.5f * num6;
                quaternion.Z = (matrix.M32 + matrix.M23) * num3;
                quaternion.W = (matrix.M31 - matrix.M13) * num3;
                return quaternion;
            }
            var num5 = MathF.Sqrt((((1f + matrix.M33) - matrix.M11) - matrix.M22));
            var num2 = 0.5f / num5;
            quaternion.X = (matrix.M31 + matrix.M13) * num2;
            quaternion.Y = (matrix.M32 + matrix.M23) * num2;
            quaternion.Z = 0.5f * num5;
            quaternion.W = (matrix.M12 - matrix.M21) * num2;

            return quaternion;

        }

        /// <inheritdoc/>
        public override Message Build() => new IMUState();

        /// <inheritdoc/>
        public override void ToData(BinaryWriter bw)
        {
            WriteMeta(bw);
            bw.Write(Name ?? string.Empty);   // verze 2
            bw.Write(HasAbsoluteHeading);     // verze 3
            bw.Write(Confidence);
            Write(bw, Magnetometer);
            Write(bw, Acceleration);
            Write(bw, AngularAcceleration);
            Write(bw, AngularVelocity);
            Write(bw, Translation);
            Write(bw, Velocity);
            Write(bw, Rotation);
            Write(bw, OrientationUncertainty);
            // Verze 4 se pripisuje na KONEC zamerne: pridani doprostred by posunulo vsechna
            // nasledujici pole a starsi zaznamy uz by se necetly.
            Write(bw, MagnetometerRaw);       // verze 4
            Write(bw, AngularVelocityRaw);    // verze 5
            Write(bw, Temperature);
            Write(bw, AccelerationRaw);       // verze 6
            Write(bw, VpeStatus.HasValue ? (double?)VpeStatus.Value : null);
        }

        /// <inheritdoc/>
        public override void FromData(BinaryReader br)
        {
            // Verzi nastavil MessageReader podle zaznamu - vetvime podle ni (viz doc/record-replay.md).
            ReadMeta(br);

            // Verze 1 jmeno zdroje nenese; zustane prazdne, aby se starsi zaznamy daly prehrat.
            Name = Verze >= 2 ? br.ReadString() : string.Empty;

            // Verze 1 a 2 priznak nenesou. true je spravna nahrada: do 6. 9. 2026 se yaw ze VSECH
            // zdroju bral jako absolutni, takze presne tak se ta data tehdy chovala.
            HasAbsoluteHeading = Verze < 3 || br.ReadBoolean();

            Confidence = br.ReadDouble();
            Magnetometer = ReadNullableVector3(br);
            Acceleration = ReadNullableVector3(br);
            AngularAcceleration = ReadNullableVector3(br);
            AngularVelocity = ReadNullableVector3(br);
            Translation = ReadNullableVector3(br);
            Velocity = ReadNullableVector3(br);
            Rotation = ReadNullableQuaternion(br);
            OrientationUncertainty = ReadNullableVector3(br);

            // Verze 1-3 nekompenzovane pole nenesou - a to je pravdive null, ne chybejici udaj:
            // driver ho tehdy ze senzoru vubec nevycital. Offline prolozeni kalibrace nad takovym
            // zaznamem tedy musi spadnout na kompenzovane pole a rict to (viz MagCalReport).
            MagnetometerRaw = Verze >= 4 ? ReadNullableVector3(br) : null;

            // Verze 1-4 gyro bez biasu ani teplotu nenesou - driver je tehdy nevycital.
            if (Verze >= 5)
            {
                AngularVelocityRaw = ReadNullableVector3(br);
                Temperature = ReadDouble(br);
            }
            else
            {
                AngularVelocityRaw = null;
                Temperature = null;
            }

            // Verze 1-5 nekompenzovany akcelerometr ani stav VPE nenesou.
            if (Verze >= 6)
            {
                AccelerationRaw = ReadNullableVector3(br);
                double? st = ReadDouble(br);
                VpeStatus = st.HasValue ? (ushort?)(ushort)st.Value : null;
            }
            else
            {
                AccelerationRaw = null;
                VpeStatus = null;
            }
        }
    }
}
