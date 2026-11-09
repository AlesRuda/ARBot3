using System;

namespace ARBot.Common.Regulators
{
    /// <summary>
    /// Jednoduchý odmocninový kinematický profil: akční zásah = <c>√(a·d)</c> brzdná křivka (rychlost
    /// úměrná odmocnině zbývající vzdálenosti). Přebírá zákon z původního <c>SimplRegulator</c>,
    /// ale implementuje ho <b>konzistentně</b> podle kontraktu <see cref="IMotionProfile"/> (na rozdíl od
    /// <c>SimplRegulator.Control</c>, který rotaci počítal nekonzistentně). Viz <c>doc/path-following.md</c>.
    /// </summary>
    /// <remarks>
    /// <b>Omezení:</b> <see cref="Dist2Speed"/> ignoruje <c>startSpeed</c>/<c>endSpeed</c> — je to čistě
    /// polohový zákon brzdění do zastavení. Pro path controller (průjezd nenulovou rychlostí) je proto
    /// méně vhodný než <see cref="TrapezoidMotionProfile"/>; hodí se pro dojezd na bod.
    /// </remarks>
    public sealed class SqrtMotionProfile : IMotionProfile
    {
        private readonly double maxSpeed;
        private readonly double maxOrientationSpeed;
        private readonly double acceleration;
        private readonly double rozchod2;
        private readonly double stability;

        /// <inheritdoc/>
        /// <remarks>Parametr <c>maxSpeed</c> konstruktoru. Runtime tenhle profil nevytváří
        /// (<c>motionprofile=</c> zná jen <c>latency</c> a <c>trapezoid</c>), zakládají ho jen testy.</remarks>
        public double MaxSpeed => maxSpeed;
        /// <inheritdoc/>
        /// <remarks>Parametr <c>maxOrientationSpeed</c> konstruktoru.</remarks>
        public double MaxRotationSpeed => maxOrientationSpeed;
        /// <inheritdoc/>
        /// <remarks>Parametr <c>acceleration</c> konstruktoru. Rotace ho bere jako zrychlení kola
        /// na rameni <c>rozchod/2</c> (viz <see cref="Rot2RotSpeed"/>).</remarks>
        public double Acceleration => acceleration;

        /// <param name="maxSpeed">maximální dopredná rychlost [m/s]</param>
        /// <param name="maxOrientationSpeed">maximální rychlost otáčení [rad/s]</param>
        /// <param name="acceleration">zrychlení [m/s^2]</param>
        /// <param name="rozchod">rozchod kol [m]</param>
        /// <param name="stability">koeficient vazby dopredné rychlosti na dobu rotace (viz <see cref="SpeedLimit"/>)</param>
        public SqrtMotionProfile(double maxSpeed, double maxOrientationSpeed, double acceleration,
                                 double rozchod, double stability = 2)
        {
            this.maxSpeed = maxSpeed;
            this.maxOrientationSpeed = maxOrientationSpeed;
            this.acceleration = acceleration;
            this.rozchod2 = rozchod / 2.0;
            this.stability = stability;
        }

        /// <inheritdoc/>
        /// <remarks>
        /// Z VLASTNÍHO zákona profilu <c>v = √(a·d)</c> plyne <c>d = |v_s² − v_e²| / a</c> — tedy
        /// DVOJNÁSOBEK dráhy konstantní decelerace, protože tenhle profil brzdí dřív a měkčeji.
        /// <para><b>Opraveno 8. 9. 2026</b> — do té doby to počítalo <c>(v_s − v_e)²/(2a)</c>, což
        /// neodpovídalo ani pro <c>v_e = 0</c> (při <c>v_s = 0,8, a = 0,5</c> vyšlo 0,64 místo 1,28).
        /// Produkční volání nemělo, pinnul ho jen charakterizační test.</para>
        /// </remarks>
        public double Speed2Dist(double startSpeed, double endSpeed)
        {
            return Math.Abs(startSpeed * startSpeed - endSpeed * endSpeed) / acceleration;
        }

        /// <inheritdoc/>
        /// <remarks>
        /// <paramref name="startSpeed"/> ani <paramref name="endSpeed"/> se nepoužívají: zásah je čistě
        /// polohový <c>v = sign(d)·min(√(a·|d|), v_max)</c> (<see cref="SqrtLaw"/>), tedy vždy brzdění
        /// do zastavení v cíli, a v <c>dist = 0</c> vrací nulu.
        /// <see cref="RegulatorResult.RegulationTime"/> = <c>√(|d|/(4a))</c> [s]. Rozhraní to definuje
        /// jako jeden krok regulátoru, ne průběh rychlosti po dráze (viz
        /// <see cref="IMotionProfile.Dist2Speed"/>); brzdnou obálku dává <see cref="Dist2MaxSpeed"/>.
        /// </remarks>
        public RegulatorResult Dist2Speed(double dist, double startSpeed, double endSpeed)
        {
            return SqrtLaw(dist, maxSpeed, acceleration);
        }

        /// <inheritdoc/>
        /// <remarks>
        /// Strop plyne z VLASTNIHO zákona profilu (<c>v = √(a·d)</c>), ne z konstantní decelerace —
        /// jinak by nebyl horní mezí jeho zásahu. Nenulové <paramref name="endSpeed"/> křivku
        /// POSUNE (<c>√(v_e² + a·d)</c>), aby v cílovém bodě dala právě <c>v_e</c>; podrazit ji jen
        /// podlahou <c>max(v_e, √(a·d))</c> by rozbilo inverzi vůči <see cref="Speed2Dist"/>.
        /// </remarks>
        public double Dist2MaxSpeed(double dist, double endSpeed)
        {
            double d = Math.Abs(dist);
            return Math.Min(maxSpeed, Math.Sqrt(endSpeed * endSpeed + acceleration * d));
        }

        /// <inheritdoc/>
        /// <remarks>
        /// Odmocninový zákon na obvodu kola: úhel se převede na dráhu <c>beta·rozchod/2</c> se stropem
        /// <c>MaxRotationSpeed·rozchod/2</c> a výsledek zpět na rad/s. <paramref name="startRotSpeed"/>
        /// ani <paramref name="endRotSpeed"/> se nepoužívají — vždy dorovnání do klidu.
        /// </remarks>
        public RegulatorResult Rot2RotSpeed(double beta, double startRotSpeed, double endRotSpeed)
        {
            // Konzistentně jako TrapezoidMotionProfile: linearizace na bod ve vzdálenosti rozchod/2,
            // clamp maximální otáčivou rychlostí (přepočtenou na lineární), zpět na rad/s.
            var r = SqrtLaw(beta * rozchod2, maxOrientationSpeed * rozchod2, acceleration);
            return new RegulatorResult() { RegulationTime = r.RegulationTime, RotationSpeed = r.Speed / rozchod2 };
        }

        /// <inheritdoc/>
        /// <remarks>
        /// <c>min(speed, d/(stability·T_rot))</c>, kde <c>T_rot</c> je
        /// <see cref="RegulatorResult.RegulationTime"/> z <paramref name="rotationResul"/>; při
        /// <c>T_rot = 0</c> beze změny. Výchozí <c>stability</c> je tu 2, u
        /// <see cref="TrapezoidMotionProfile"/> a <see cref="LatencyMotionProfile"/> 4. Dvojka a čtyřka
        /// odpovídají původním <c>SimplRegulator</c> (2) a <c>Regulator</c> (4) z úvodního commitu
        /// (viz popis <see cref="PointRegulator"/>); důvod rozdílu zapsaný není.
        /// </remarks>
        public double SpeedLimit(double speed, double d, RegulatorResult rotationResul)
        {
            if (rotationResul.RegulationTime != 0)
                return Math.Min(speed, d / (stability * rotationResul.RegulationTime));
            return speed;
        }

        /// <summary>Odmocninový zákon: <c>v = sign(d)·min(√(4a·|d|)/2, v_max)</c>, čas = <c>√(|d|/(4a))</c>.</summary>
        public static RegulatorResult SqrtLaw(double dist, double maxSpeed, double acceleration)
        {
            double d = Math.Abs(dist);
            double v = Math.Sign(dist) * Math.Min(Math.Sqrt(4 * acceleration * d) / 2, maxSpeed);
            return new RegulatorResult() { Speed = v, RegulationTime = Math.Sqrt(d / (4 * acceleration)) };
        }
    }
}
