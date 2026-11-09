using System;

namespace ARBot.Common.Regulators
{
    /// <summary>
    /// Lichoběžníkový (accel-limitovaný) kinematický profil diskrétního regulátoru — motory
    /// akcelerují konstantní hodnotou, zásah se mění v periodě <c>tSam</c>. Matematika je převzatá
    /// z <c>Regulator.Dist2Speed2</c> (třída <c>Regulator</c> je smazaná; shodu s ní hlídají golden
    /// hodnoty v testu <c>MotionProfileParityTests</c>, zachycené před jejím smazáním). Viz <c>doc/path-following.md</c>.
    /// </summary>
    public sealed class TrapezoidMotionProfile : IMotionProfile
    {
        private readonly double maxSpeed;
        private readonly double maxOrientationSpeed;
        private readonly double acceleration;
        private readonly double rozchod2;
        private readonly double stability;
        private readonly double tSam;

        /// <inheritdoc/>
        /// <remarks>Parametr <c>maxSpeed</c> konstruktoru, zkopírovaný při vzniku. Runtime
        /// (<c>ARBotRuntime</c>, jen při <c>motionprofile=trapezoid</c>) předává
        /// <see cref="Configuration.Profile.MaxAllowedSpeed"/> (po přenesení <c>maxspeed=</c>);
        /// <c>LocalPathPlanner</c> bez zadaného profilu bere <c>LocalPlannerConfig.MaxSpeed</c>,
        /// inicializovanou z téže hodnoty.</remarks>
        public double MaxSpeed => maxSpeed;
        /// <inheritdoc/>
        /// <remarks>Parametr <c>maxOrientationSpeed</c> konstruktoru; runtime předává
        /// <see cref="Configuration.Profile.MaxAllowedRotationSpeed"/>, <c>LocalPathPlanner</c>
        /// <c>LocalPlannerConfig.MaxRotationSpeed</c>.</remarks>
        public double MaxRotationSpeed => maxOrientationSpeed;
        /// <inheritdoc/>
        /// <remarks>Parametr <c>acceleration</c> konstruktoru; runtime předává
        /// <see cref="Configuration.Profile.MaxAcceleration"/>, <c>LocalPathPlanner</c>
        /// <c>LocalPlannerConfig.MaxAcceleration</c>. Rotace ho bere jako zrychlení kola na rameni
        /// <c>rozchod/2</c> (viz <see cref="Rot2RotSpeed"/>).</remarks>
        public double Acceleration => acceleration;

        /// <param name="maxSpeed">maximální dopredná rychlost [m/s]</param>
        /// <param name="maxOrientationSpeed">maximální rychlost otáčení [rad/s]</param>
        /// <param name="acceleration">zrychlení [m/s^2] (i decelerace)</param>
        /// <param name="rozchod">rozchod kol [m]</param>
        /// <param name="stability">koeficient vazby dopredné rychlosti na dobu rotace (viz <see cref="SpeedLimit"/>)</param>
        /// <param name="tSam">vzorkovací perioda diskrétního regulátoru [s]</param>
        public TrapezoidMotionProfile(double maxSpeed, double maxOrientationSpeed, double acceleration,
                                      double rozchod, double stability = 4, double tSam = 0.1)
        {
            this.maxSpeed = maxSpeed;
            this.maxOrientationSpeed = maxOrientationSpeed;
            this.acceleration = acceleration;
            this.rozchod2 = rozchod / 2.0;
            this.stability = stability;
            this.tSam = tSam;
        }

        /// <inheritdoc/>
        /// <remarks>
        /// Konstantní zrychlení: <c>t = |v_s − v_e|/a</c>, <c>s = (v_s + v_e)/2 · t = |v_s² − v_e²|/(2a)</c>.
        /// <para><b>Opraveno 8. 9. 2026</b> — do té doby to počítalo <c>(v_s − v_e)²/(2a)</c>, tedy
        /// dráhu rozjezdu z nuly na ROZDÍL rychlostí. Sedělo to jen pro <c>v_e = 0</c>; při
        /// <c>v_s = 0,8, v_e = 0,3, a = 0,5</c> vyšlo 0,25 místo 0,55. Produkční volání nemělo,
        /// pinnul ho jen charakterizační test. Že je správný tenhle tvar, potvrzuje i simulace
        /// diskrétní rampy (sedí na setiny milimetru) a inverze <see cref="Dist2MaxSpeed"/>.</para>
        /// </remarks>
        public double Speed2Dist(double startSpeed, double endSpeed)
        {
            return Math.Abs(startSpeed * startSpeed - endSpeed * endSpeed) / (2 * acceleration);
        }

        /// <inheritdoc/>
        /// <remarks>
        /// Diskrétní (<see cref="Compute"/>): z <paramref name="startSpeed"/> naplánuje trojúhelník
        /// „zrychli, pak zabrzdi na <paramref name="endSpeed"/>" po krocích periody <c>tSam</c>
        /// a vrátí jeho vrchol × 0,9, oříznutý na <see cref="MaxSpeed"/>;
        /// <see cref="RegulatorResult.RegulationTime"/> = počet kroků × <c>tSam</c> [s].
        /// <para>⚠️ Je to <b>jeden krok regulátoru, ne průběh <c>v(s)</c></b>: v <c>dist = 0</c> vrací
        /// nulu i při nenulovém <paramref name="endSpeed"/> (<c>Math.Sign</c>), takže použitý jako
        /// <c>v(s)</c> rozpadl i volnou plochu na 41 uzlů — na to je <see cref="Dist2MaxSpeed"/>
        /// (doc/occupancy-and-local-planning.md, „Dist2Speed na to NENÍ").</para>
        /// <para>Výchozí profil to od 25. 9. 2026 není (<c>motionprofile=trapezoid</c> ho vrací pro A/B):
        /// co je na tomhle zákonu špatně (pevný bod pod bezpečnou rychlostí, kvantování, žádné plné
        /// brzdění), popisuje <see cref="LatencyMotionProfile"/>; téma <c>lp-regulator-kmitani-rotace</c>.</para>
        /// </remarks>
        public RegulatorResult Dist2Speed(double dist, double startSpeed, double endSpeed)
        {
            return Compute(dist, startSpeed, endSpeed, maxSpeed, acceleration, tSam);
        }

        /// <inheritdoc/>
        /// <remarks>
        /// Konstantní decelerace: <c>√(v_e² + 2a·d)</c>, oříznuto na <see cref="MaxSpeed"/>. Diskrétní
        /// <see cref="Dist2Speed"/> je pod touhle křivkou (perioda vzorkování + rezerva 0,9), takže
        /// je to poctivá horní mez — hlídá <c>MotionProfileParityTests</c>.
        /// </remarks>
        public double Dist2MaxSpeed(double dist, double endSpeed)
        {
            if (dist <= 0) return Math.Min(maxSpeed, endSpeed);
            return Math.Min(maxSpeed, Math.Sqrt(endSpeed * endSpeed + 2.0 * acceleration * dist));
        }

        /// <inheritdoc/>
        /// <remarks>
        /// Tentýž diskrétní lichoběžník (<see cref="Compute"/>) na obvodu kola: úhel i obě rotační
        /// rychlosti se převedou na dráhu a rychlost na rameni <c>rozchod/2</c> (strop
        /// <c>MaxRotationSpeed·rozchod/2</c>) a výsledek zpět na rad/s. Na rozdíl od
        /// <see cref="LatencyMotionProfile"/> počítá zásah i dobu z aktuální
        /// <paramref name="startRotSpeed"/>, takže zákmit rotace prodlouží dobu a přes
        /// <see cref="SpeedLimit"/> trhne dopřednou rychlostí (rozbor jízd 25. 9. 2026 v popisu
        /// <see cref="LatencyMotionProfile"/>).
        /// </remarks>
        public RegulatorResult Rot2RotSpeed(double beta, double startRotSpeed, double endRotSpeed)
        {
            var ret = Compute(beta * rozchod2, startRotSpeed * rozchod2, endRotSpeed * rozchod2,
                              maxOrientationSpeed * rozchod2, acceleration, tSam);
            return new RegulatorResult() { RegulationTime = ret.RegulationTime, RotationSpeed = ret.Speed / rozchod2 };
        }

        /// <inheritdoc/>
        /// <remarks>
        /// <c>min(speed, d/(stability·T_rot))</c>, kde <c>T_rot</c> je
        /// <see cref="RegulatorResult.RegulationTime"/> z <paramref name="rotationResul"/>; při
        /// <c>T_rot = 0</c> beze změny. Výchozí <c>stability</c> = 4.
        /// </remarks>
        public double SpeedLimit(double speed, double d, RegulatorResult rotationResul)
        {
            if (rotationResul.RegulationTime != 0)
            {
                var sl = d / (stability * rotationResul.RegulationTime);
                return Math.Min(speed, sl);
            }
            return speed;
        }

        /// <summary>
        /// Diskrétní lichoběžníkový profil. Bit-identická kopie <c>Regulator.Dist2Speed2</c>
        /// (parita ověřena testem). <c>Regulator</c> je smazaný, chování teď drží golden hodnoty
        /// v <c>MotionProfileParityTests</c>.
        /// </summary>
        public static RegulatorResult Compute(double dist, double startSpeed, double endSpeed,
                                              double maxSpeed, double acceleration, double tSam)
        {
            double x = dist;
            if (x < 0)
            {
                x = -x;
                endSpeed = -endSpeed;
                startSpeed = -startSpeed;
            }

            double a = acceleration;
            double d = acceleration;
            double a2 = a * a;
            double d2 = d * d;
            double tSam2 = tSam * tSam;
            double ve = endSpeed;
            double ve2 = ve * ve;
            double vs = startSpeed;
            double vs2 = vs * vs;

            double ne = (Math.Sqrt(a2 * d2 * tSam2 - a2 * d * tSam * ve - a2 * d * tSam * vs + 2 * x * a2 * d + a2 * ve2 - a * d2 * tSam * ve - a * d2 * tSam * vs + 2 * x * a * d2 + a * d * ve2 + a * d * vs2 + d2 * vs2) - a * ve - d * ve + d2 * tSam) / (d * tSam * (a + d));
            if (Math.Abs(ne) > 2)
                ne = Math.Floor(ne);

            double vm = (ve + (ne - 1) * d * tSam) * 0.9;
            double ns = Math.Max(0, (vm - vs) / (a * tSam) + 1);

            if (vm < maxSpeed)
            {
                return new RegulatorResult() { Speed = vm * Math.Sign(dist), RegulationTime = (ns + ne) * tSam };
            }
            vm = maxSpeed;
            ne = (vm - ve) / (d * tSam) + 1;
            ns = (vm - vs) / (a * tSam) + 1;

            double xs = (ns * vs + ns * (ns - 1) / 2 * a * tSam) * tSam;
            double xe = (ne * ve + ne * (ne - 1) / 2 * d * tSam) * tSam;
            double nm = (x - xs - xe) / (vm * tSam);

            return new RegulatorResult() { Speed = vm * Math.Sign(dist), RegulationTime = (ns + nm + ne) * tSam };
        }
    }
}
