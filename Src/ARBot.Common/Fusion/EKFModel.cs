using System;
using System.Collections.Generic;
using ARBot.Common.Common;
using MathNet.Numerics.LinearAlgebra;

namespace ARBot.Common.Fusion
{
    /// <summary>
    /// Konkretni EKF model pozemniho diferencialniho podvozku.
    /// Jadro stavu x = [X, Y, theta, v, omega]:
    ///   X, Y     - poloha [m] (vychod, sever)
    ///   theta    - orientace [rad] (matematicky)
    ///   v        - rychlost ve smeru orientace [m/s]
    ///   omega    - uhlova rychlost [rad/s]
    /// Predikce je near-constant-velocity (v a omega jsou nahodna prochazka, jejich
    /// nejistota je dana zrychlenim v Q). Poloha a orientace se integruji z v, omega.
    ///
    /// <para>Za jadrem mohou byt <b>chybove stavy senzoru</b> podle <see cref="Layout"/> (od
    /// 24. 11. 2026, doc/plan-ekf-chyby-senzoru.md). Vychozi konfigurace zadny nema, takze stav ma
    /// <see cref="N"/> slozek. Bias gyra je nahodna prochazka (predikce ho nemeni, jen mu roste
    /// nejistota); bias kompasu je Gauss-Markov 1. radu, ktery ve stani stoji
    /// (<see cref="CompassBiasDecay"/>).</para>
    /// </summary>
    public class EKFModel : Ekf
    {
        /// <summary>
        /// Indexy jadra stavu a jeho delka. <see cref="N"/> je delka JADRA, ne celeho stavu —
        /// s chybovymi stavy je stav delsi (<see cref="StateLayout.Dim"/>).
        /// </summary>
        public const int IX = 0, IY = 1, ITh = 2, IV = 3, IW = 4, N = 5;

        // Mez pitch v kinematice naklonu (tan p, 1/cos^2 p): nad ni se tan p dal nezvetsuje
        // a derivace podle p je nulova. Robot s pitch 80° nejede; jde jen o to, aby predikce
        // nedivergovala, kdyz ho nekdo nese svisle (revize faze 5b, 25. 11. 2026).
        private const double MaxPitchKin = 80.0 * Math.PI / 180.0;

        private readonly FusionConfig cfg;

        /// <summary>Rozlozeni stavu (jadro + chybove stavy), spoctene z konfigurace pri vytvoreni.</summary>
        public StateLayout Layout { get; }

        /// <summary>
        /// Vytvori model. Stav startuje v nule s <c>P = I</c> v jadre; chybove stavy v nule
        /// s nejistotou z konfigurace (napr. <see cref="FusionConfig.GyroBiasInitStd"/>).
        /// </summary>
        public EKFModel(FusionConfig config = null)
            : this(new Init(config ?? new FusionConfig()))
        {
        }

        private EKFModel(Init init)
            : base(Vector<double>.Build.Dense(init.Layout.Dim), InitialCovariance(init))
        {
            cfg = init.Cfg;
            Layout = init.Layout;
            if (Layout.CompassBias >= 0 && !(cfg.CompassBiasTauSec > 0 && double.IsFinite(cfg.CompassBiasTauSec)))
                throw new ArgumentException("FusionConfig.CompassBiasTauSec musi byt kladne konecne cislo [s].");
        }

        /// <summary>Konfigurace a rozlozeni pro konstruktor (bazova trida je potrebuje driv nez pole).</summary>
        private sealed class Init
        {
            public readonly FusionConfig Cfg;
            public readonly StateLayout Layout;
            public Init(FusionConfig cfg) { Cfg = cfg; Layout = StateLayout.From(cfg); }
        }

        private static Matrix<double> InitialCovariance(Init init)
        {
            var p = Matrix<double>.Build.DenseIdentity(init.Layout.Dim);
            if (init.Layout.GyroBias >= 0)
                p[init.Layout.GyroBias, init.Layout.GyroBias] = init.Cfg.GyroBiasInitStd * init.Cfg.GyroBiasInitStd;
            if (init.Layout.CompassBias >= 0)
                p[init.Layout.CompassBias, init.Layout.CompassBias] = init.Cfg.CompassBiasInitStd * init.Cfg.CompassBiasInitStd;
            var L = init.Layout;
            if (L.HasTilt)
            {
                double a = init.Cfg.TiltInitStd, w = init.Cfg.TiltRateInitStd, b = init.Cfg.TiltGyroBiasInitStd;
                p[L.TiltPitch, L.TiltPitch] = p[L.TiltRoll, L.TiltRoll] = a * a;
                p[L.TiltRateX, L.TiltRateX] = p[L.TiltRateY, L.TiltRateY] = w * w;
                p[L.GyroBiasX, L.GyroBiasX] = p[L.GyroBiasY, L.GyroBiasY] = b * b;
            }
            return p;
        }

        /// <summary>Konfigurace, se kterou model vznikl (sdilena instance, ne kopie).</summary>
        public FusionConfig Config => cfg;

        /// <summary>
        /// Utlum Gauss-Markova biasu kompasu za krok <paramref name="dt"/> ze stavu
        /// <paramref name="x"/> (pred krokem): <c>a = exp(-dt/tau)</c>, ve stani (<c>|v| &lt;
        /// GpsMinSpeed</c> a <see cref="FusionConfig.CompassBiasFreezeAtRest"/>) <c>a = 1</c>
        /// a <c>Frozen = true</c> (ani procesni sum). Jedno misto pro predikci, jakobian i Q,
        /// aby se nemohly rozejit. Derivace prepinace podle v je skoro vsude nulova, do jakobianu
        /// se nedava. Zmrazuje se jen predikce - merenia (kompas, GPS kurz vozidla) bias menit
        /// mohou i ve stani.
        /// </summary>
        private (double A, bool Frozen) CompassBiasDecay(Vector<double> x, double dt)
        {
            if (cfg.CompassBiasFreezeAtRest && Math.Abs(x[IV]) < cfg.GpsMinSpeed) return (1.0, true);
            return (Math.Exp(-dt / cfg.CompassBiasTauSec), false);
        }

        protected override Vector<double> PredictState(Vector<double> x, double dt)
        {
            double th = x[ITh], v = x[IV], w = x[IW];
            double b = th + w * dt / 2.0;   // stredni orientace behem kroku (exaktnejsi oblouk)
            var n = x.Clone();               // bias gyra (nahodna prochazka) zustane
            n[IX] = x[IX] + v * Math.Cos(b) * dt;
            n[IY] = x[IY] + v * Math.Sin(b) * dt;
            n[ITh] = th + w * dt;
            n[IV] = v;
            n[IW] = w;
            if (Layout.CompassBias >= 0)
                n[Layout.CompassBias] = CompassBiasDecay(x, dt).A * x[Layout.CompassBias];
            if (Layout.HasTilt)
            {
                // Eulerova kinematika ZYX v TELESOVEM tvaru (FLU; pitch + nos nahoru, roll + pravy
                // bok dolu; z FRD p = w_x, q = -w_y, r = -w_z):
                //   p' = -w_y cos r + w_z sin r,   r' = w_x - (w_y sin r + w_z cos r) tan p
                // s w_z = x[IW] (gyro z tela). Do 25. 11. 2026 tu byl tvar se svetovym psi'
                // (p' = -w_y / cos r + psi' cos p tan r), ktery je presny jen se skutecnym psi';
                // s dosazenym x[IW] mel falesnou singularitu v r = ±90° (revize faze 5b: r 85°,
                // w_y 0,2 rad/s dalo p' -2,3 misto -0,017 rad/s). Singularita zbyla jen v p = ±90°;
                // tan p je proto omezeny na ±MaxPitchKin (mimo provozni rozsah, robot tam nejezdi).
                // Rychlosti w_x, w_y jsou stavy (meri je gyro), biasy zustanou.
                double p = x[Layout.TiltPitch], r = x[Layout.TiltRoll];
                double wx = x[Layout.TiltRateX], wy = x[Layout.TiltRateY];
                double cr = Math.Cos(r), sr = Math.Sin(r), tp = Math.Tan(Math.Clamp(p, -MaxPitchKin, MaxPitchKin));
                n[Layout.TiltPitch] = p + dt * (-wy * cr + w * sr);
                n[Layout.TiltRoll] = r + dt * (wx - (wy * sr + w * cr) * tp);
            }
            return n;
        }

        protected override Matrix<double> JacobianF(Vector<double> x, double dt)
        {
            double v = x[IV], w = x[IW];
            double b = x[ITh] + w * dt / 2.0;
            double cb = Math.Cos(b), sb = Math.Sin(b);
            var F = Matrix<double>.Build.DenseIdentity(x.Count);   // chybove stavy: jednotkove

            // X' = X + v cos(b) dt
            F[IX, ITh] = -v * sb * dt;
            F[IX, IW] = -v * sb * dt * dt / 2.0;
            F[IX, IV] = cb * dt;
            // Y' = Y + v sin(b) dt
            F[IY, ITh] = v * cb * dt;
            F[IY, IW] = v * cb * dt * dt / 2.0;
            F[IY, IV] = sb * dt;
            // theta' = theta + w dt
            F[ITh, IW] = dt;
            // v' = v, omega' = omega -> jednotkove (uz z identity)
            // b_c' = a b_c (Gauss-Markov; ve stani a = 1)
            if (Layout.CompassBias >= 0)
                F[Layout.CompassBias, Layout.CompassBias] = CompassBiasDecay(x, dt).A;
            if (Layout.HasTilt)
            {
                int ip = Layout.TiltPitch, ir = Layout.TiltRoll;
                double p = x[ip], r = x[ir], wy = x[Layout.TiltRateY];
                double cr = Math.Cos(r), sr = Math.Sin(r);
                bool vRozsahu = Math.Abs(p) < MaxPitchKin;
                double pc = Math.Clamp(p, -MaxPitchKin, MaxPitchKin);
                double tp = Math.Tan(pc), dtp = vRozsahu ? 1.0 / (Math.Cos(pc) * Math.Cos(pc)) : 0.0;
                double a = wy * sr + w * cr;               // w_y sin r + w_z cos r
                // p_n = p + dt (-w_y cos r + w_z sin r)
                F[ip, ir] = dt * a;
                F[ip, Layout.TiltRateY] = -dt * cr;
                // r_n = r + dt (w_x - a tan p)
                F[ir, ip] = -dt * a * dtp;
                F[ir, ir] = 1 - dt * (wy * cr - w * sr) * tp;
                F[ir, Layout.TiltRateX] = dt;
                F[ir, Layout.TiltRateY] = -dt * sr * tp;
                // Vazba na x[IW] (∂p'/∂ω = sin r, ∂r'/∂ω = -cos r tan p, obe ~ naklon) se do
                // jakobianu vedome nedava: naklon tak nemeni kovarianci jadra, dokud ho s kurzem
                // nespoji merenie (kurz z pole).
            }
            return F;
        }

        protected override Matrix<double> ProcessNoise(Vector<double> x, double dt)
        {
            // Spojity bily sum zrychleni (CWNA) mapovany pres aktualni orientaci.
            double th = x[ITh];
            double c = Math.Cos(th), s = Math.Sin(th);
            double sa2 = cfg.SigmaAccel * cfg.SigmaAccel;
            double sal2 = cfg.SigmaAngAccel * cfg.SigmaAngAccel;
            double dt2 = dt * dt, dt3 = dt2 * dt;

            var Q = Matrix<double>.Build.Dense(x.Count, x.Count);

            // linearni kanal: podelna poloha + v
            double qpp = sa2 * dt3 / 3.0;   // rozptyl polohy podel smeru jizdy
            double qpv = sa2 * dt2 / 2.0;   // krizovy clen poloha-rychlost
            double qvv = sa2 * dt;          // rozptyl rychlosti
            double floor = cfg.PositionNoiseFloor * dt;

            Q[IX, IX] = qpp * c * c + floor;
            Q[IY, IY] = qpp * s * s + floor;
            Q[IX, IY] = Q[IY, IX] = qpp * c * s;
            Q[IX, IV] = Q[IV, IX] = qpv * c;
            Q[IY, IV] = Q[IV, IY] = qpv * s;
            Q[IV, IV] = qvv;

            // uhlovy kanal: theta + omega
            Q[ITh, ITh] = sal2 * dt3 / 3.0;
            Q[ITh, IW] = Q[IW, ITh] = sal2 * dt2 / 2.0;
            Q[IW, IW] = sal2 * dt;

            // chybove stavy: bias gyra nahodna prochazka, bias kompasu Gauss-Markov (diskretni tvar
            // drzi ustalenou sigmu: P' = a^2 P + s^2 (1 - a^2) -> s^2), ve stani bez sumu
            if (Layout.GyroBias >= 0)
                Q[Layout.GyroBias, Layout.GyroBias] = cfg.GyroBiasRandomWalk * cfg.GyroBiasRandomWalk * dt;
            if (Layout.CompassBias >= 0)
            {
                var (a, frozen) = CompassBiasDecay(x, dt);
                double s2 = cfg.CompassBiasSteadyStd * cfg.CompassBiasSteadyStd;
                Q[Layout.CompassBias, Layout.CompassBias] = frozen ? 0.0 : s2 * (1.0 - a * a);
            }
            if (Layout.HasTilt)
            {
                // Rychlosti w_x, w_y: CWNA (jako uhlovy kanal jadra), uhly jsou jejich integral
                // (p' ~ -w_y, r' ~ +w_x) plus vlastni nahodna prochazka (nemodelovane chyby).
                double st2 = cfg.TiltAngAccelStd * cfg.TiltAngAccelStd;
                double rw2 = cfg.TiltAngleRandomWalk * cfg.TiltAngleRandomWalk;
                int ip = Layout.TiltPitch, ir = Layout.TiltRoll, iwx = Layout.TiltRateX, iwy = Layout.TiltRateY;
                Q[ip, ip] = st2 * dt3 / 3.0 + rw2 * dt;
                Q[ir, ir] = st2 * dt3 / 3.0 + rw2 * dt;
                Q[ip, iwy] = Q[iwy, ip] = -st2 * dt2 / 2.0;
                Q[ir, iwx] = Q[iwx, ir] = st2 * dt2 / 2.0;
                Q[iwx, iwx] = Q[iwy, iwy] = st2 * dt;
                double b2 = cfg.TiltGyroBiasRandomWalk * cfg.TiltGyroBiasRandomWalk * dt;
                Q[Layout.GyroBiasX, Layout.GyroBiasX] = Q[Layout.GyroBiasY, Layout.GyroBiasY] = b2;
            }

            return Q;
        }

        /// <inheritdoc/>
        protected override (int X, int Y)? PositionIndices => (IX, IY);

        protected override void NormalizeState(Vector<double> x)
        {
            x[ITh] = Conversions.NormalizeOrientation(x[ITh]);
            // Bias kompasu je uhel: pri poruse (v extremu navrhu 151 stupnu) nesmi pretect pres +-pi.
            if (Layout.CompassBias >= 0 && x.Count > Layout.CompassBias)
                x[Layout.CompassBias] = Conversions.NormalizeOrientation(x[Layout.CompassBias]);
            if (Layout.HasTilt && x.Count > Layout.TiltRoll)
            {
                x[Layout.TiltPitch] = Conversions.NormalizeOrientation(x[Layout.TiltPitch]);
                x[Layout.TiltRoll] = Conversions.NormalizeOrientation(x[Layout.TiltRoll]);
            }
        }

        /// <summary>
        /// Vytvori typovany pohled na zadany (x, P) v case t. Chybove stavy (jsou-li) jdou do
        /// <see cref="RobotState.SensorErrors"/>; bez nich zustane <c>null</c>.
        /// </summary>
        public RobotState ToRobotState(Vector<double> x, Matrix<double> P, DateTime t)
        {
            var s = new RobotState
            {
                X = x[IX],
                Y = x[IY],
                Theta = Conversions.NormalizeOrientation(x[ITh]),
                V = x[IV],
                Omega = x[IW],
                TimeStamp = t,
                Covariance = P,
                SensorErrors = SensorErrors(x, P),
            };
            // Naklon ze stavu (faze 5b); bez nej ho doplni ControlLoop z posledniho IMU.
            if (Layout.HasTilt && x.Count >= Layout.Dim)
            {
                s.Pitch = x[Layout.TiltPitch];
                s.Roll = x[Layout.TiltRoll];
                s.PitchStd = P != null && P.RowCount > Layout.TiltPitch ? Math.Sqrt(Math.Max(0, P[Layout.TiltPitch, Layout.TiltPitch])) : double.NaN;
                s.RollStd = P != null && P.RowCount > Layout.TiltRoll ? Math.Sqrt(Math.Max(0, P[Layout.TiltRoll, Layout.TiltRoll])) : double.NaN;
                s.TiltSource = TiltSource.Fusion;
            }
            return s;
        }

        /// <summary>Chybove stavy jako odhady; <c>null</c>, kdyz je stav nema.</summary>
        private SensorErrorEstimate[] SensorErrors(Vector<double> x, Matrix<double> P)
        {
            if (!Layout.HasErrorStates || x.Count < Layout.Dim) return null;
            var list = new List<SensorErrorEstimate>();
            foreach (var (name, i) in Layout.ErrorStates())
            {
                double var = P != null && P.RowCount > i ? P[i, i] : double.NaN;
                list.Add(new SensorErrorEstimate(name, x[i], var >= 0 ? Math.Sqrt(var) : double.NaN));
            }
            return list.ToArray();
        }

        /// <summary>Aktualni instancni stav jako RobotState.</summary>
        public RobotState Current(DateTime t) => ToRobotState(X, P, t);

        /// <summary>Nastavi pocatecni pozici a orientaci robota.</summary>
        public void SetPose(double x, double y, double theta)
        {
            X[IX] = x;
            X[IY] = y;
            X[ITh] = Conversions.NormalizeOrientation(theta);
        }
    }
}
