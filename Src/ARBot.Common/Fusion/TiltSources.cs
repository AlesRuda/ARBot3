using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace ARBot.Common.Fusion
{
    /// <summary>
    /// Svislice z akcelerometru za okno (faze 5, doc/plan-ekf-faze5-naklony.md § 5.2): kauzalni prumer
    /// mernne sily <c>f</c> za <see cref="WindowSec"/> s odectenym dynamickym zrychlenim z kol
    /// <c>a_dyn = (v̇, v·ω_z, 0)</c> (FLU; v leve zatacce pri jizde vpred +Y). Vysledek je smer tize
    /// nahoru v tele a z nej pitch a roll v konvenci <see cref="TiltMath"/>.
    ///
    /// <para><b>Brana:</b> okno se pouzije, jen kdyz pokryva aspon 80 % sve delky, dynamika je znama
    /// a |a_dyn| ≤ <see cref="MaxDynAcc"/>, a |prumer f| se od klouzaveho medianu TEHOZ prumeru za 60 s
    /// lisi nejvys o <see cref="RelGate"/>. ⚠️ Reference je median prumeru za okno, ne median
    /// okamzitych |f|: vibrace za jizdy okamzitou velikost nafouknou o ~σ²/(2g), asi o 2 %, a brana
    /// pak pustila jen 11 % oken (zmereno 25. 11. 2026, ARBot.Analyze svislice). Reference neni g,
    /// protoze |a| VN100 je trvale o 7 % vys (tema hw-vn100-akcelerometr-7pct).</para>
    ///
    /// <para><b>Smer tize:</b> okno se svislici odklonenou od osy z tela o vic nez 60°
    /// (<see cref="MinUpZ"/>) je neplatne. Robot tam nejezdi (i nakloneny rukou pri magcal ma
    /// u_z ≈ 0,77) a hlavne to chyti vstup v konvenci „tize dolu“ (<c>VirtualImu</c> posila
    /// f = (0, 0, −g)): bez brany vysel roll 180° a kurz z pole zrcadlove (revize faze 5b,
    /// 25. 11. 2026). Nad 60° navic nedava smysl kurz z pole ani linearizace naklonu.</para>
    ///
    /// <para><b>Vzorek s NaN</b> (v f nebo v gyru z) se do okna nezaradi a odecet je neplatny:
    /// klouzave soucty by jinak zustaly NaN natrvalo (NaN − NaN = NaN). Driver VN100 zahazuje jen
    /// paket s NaN v kurzu, ne v akcelerometru.</para>
    ///
    /// <para>Kauzalni a bez zamku: vola ho jedno konzumni vlakno (mapper fuze, hlidac). Skok casu
    /// vzad nebo mezera nad 0,5 s okno vyprazdni. Odecet nese razitko konce okna; prumer odpovida
    /// stredu okna, takze pri klopeni je naklon o ~W/2 zpozdeny (vedome priblizeni, rychle zmeny
    /// naklonu nese gyro).</para>
    /// </summary>
    public sealed class AccelTiltWindow
    {
        /// <summary>Nejmensi slozka z svislice nahoru (cos 60°), pod kterou je okno neplatne.</summary>
        public const double MinUpZ = 0.5;

        private readonly Queue<(DateTime T, double X, double Y, double Z, double Ax, double Ay, bool Dyn)> okno =
            new Queue<(DateTime, double, double, double, double, double, bool)>();
        private double sx, sy, sz, sax, say;
        private int nDyn;
        private DateTime posledni;
        private readonly Queue<(DateTime T, double V)> kola = new Queue<(DateTime, double)>();
        private readonly RollingMedian60 ref60 = new RollingMedian60();

        /// <param name="windowSec">Delka okna [s].</param>
        /// <param name="relGate">Brana na velikost prumeru proti mediánu za 60 s [podil].</param>
        /// <param name="maxDynAcc">Nejvetsi odectene dynamicke zrychleni [m/s²].</param>
        /// <param name="wheelWindowSec">Okno linearniho fitu rychlosti kol pro v̇ [s].</param>
        /// <param name="compensateDynamics">Odecitat dynamiku z kol (vypnuti jen pro A/B).</param>
        public AccelTiltWindow(double windowSec = 0.5, double relGate = 0.02, double maxDynAcc = 1.0,
                               double wheelWindowSec = 0.3, bool compensateDynamics = true)
        {
            WindowSec = windowSec; RelGate = relGate; MaxDynAcc = maxDynAcc;
            WheelWindowSec = wheelWindowSec; CompensateDynamics = compensateDynamics;
        }

        /// <summary>Delka okna [s].</summary>
        public double WindowSec { get; }
        /// <summary>Brana na velikost prumeru [podil].</summary>
        public double RelGate { get; }
        /// <summary>Nejvetsi dynamicke zrychleni, se kterym se okno jeste pouzije [m/s²].</summary>
        public double MaxDynAcc { get; }
        /// <summary>Okno fitu rychlosti kol [s].</summary>
        public double WheelWindowSec { get; }
        /// <summary>Odecita se dynamika z kol?</summary>
        public bool CompensateDynamics { get; }

        /// <summary>Posledni odecet okna (i neplatny: <see cref="TiltSample.Valid"/> = false).</summary>
        public TiltSample Last { get; private set; }

        /// <summary>Prida rychlost kol <c>(vL + vR)/2</c> [m/s] v case <paramref name="t"/>.</summary>
        public void AddWheels(DateTime t, double v)
        {
            if (!double.IsFinite(v)) return;
            if (kola.Count > 0 && t < kola.Last().T) kola.Clear();
            kola.Enqueue((t, v));
            while (kola.Count > 0 && (t - kola.Peek().T).TotalSeconds > 2.0) kola.Dequeue();
        }

        /// <summary>
        /// Prida vzorek akcelerometru <paramref name="f"/> (FLU, merna sila, v klidu +g nahoru) a gyra
        /// <paramref name="w"/> (rad/s, FLU); vraci odecet okna (platny, jen kdyz prosel branou).
        /// </summary>
        public TiltSample Add(DateTime t, Vector3 f, Vector3 w)
        {
            if (!double.IsFinite(f.X) || !double.IsFinite(f.Y) || !double.IsFinite(f.Z) || !double.IsFinite(w.Z))
            {
                Last = new TiltSample(t, false, Last.Ux, Last.Uy, Last.Uz, Last.Pitch, Last.Roll, Last.DynAcc, okno.Count, "vzorek NaN");
                return Last;
            }
            if (posledni != default && (t < posledni || (t - posledni).TotalSeconds > 0.5))
            {
                okno.Clear(); sx = sy = sz = sax = say = 0; nDyn = 0;
            }
            posledni = t;

            bool dyn = DynamikaKol(t, out double v, out double vdot);
            double ax = 0, ay = 0;
            if (CompensateDynamics && dyn) { ax = vdot; ay = v * w.Z; }
            okno.Enqueue((t, f.X, f.Y, f.Z, ax, ay, dyn));
            sx += f.X; sy += f.Y; sz += f.Z; sax += ax; say += ay; if (dyn) nDyn++;
            while (okno.Count > 0 && (t - okno.Peek().T).TotalSeconds > WindowSec)
            {
                var q = okno.Dequeue();
                sx -= q.X; sy -= q.Y; sz -= q.Z; sax -= q.Ax; say -= q.Ay;
                if (q.Dyn) nDyn--;
            }
            int n = okno.Count;
            DateTime prvni = okno.Peek().T;

            double mx = sx / n, my = sy / n, mz = sz / n;
            double mn = Math.Sqrt(mx * mx + my * my + mz * mz);
            double cx = mx - sax / n, cy = my - say / n, cz = mz;
            double cn = Math.Sqrt(cx * cx + cy * cy + cz * cz);
            bool pokryti = n >= 5 && (t - prvni).TotalSeconds >= 0.8 * WindowSec;
            if (pokryti) ref60.Add(t, mn);
            double r = ref60.Median;
            double adyn = Math.Sqrt(sax / n * (sax / n) + say / n * (say / n));
            string duvod =
                !pokryti ? "malo vzorku"
                : !(double.IsFinite(r) && r > 1 && cn > 1) ? "bez reference |f|"
                : cz / cn < MinUpZ ? "svislice nad 60° od osy z (tize dolu?)"
                : CompensateDynamics && nDyn != n ? "chybi data kol"
                : adyn > MaxDynAcc ? "dynamika nad mez"
                : Math.Abs(cn - r) > RelGate * r ? "|f| mimo branu"
                : null;
            var (p, rl) = TiltMath.FromUp(cx, cy, cz);
            Last = new TiltSample(t, duvod == null, cx / cn, cy / cn, cz / cn, p, rl, adyn, n, duvod);
            return Last;
        }

        /// <summary>Rychlost a jeji derivace z kol v case t (posledni vzorek do 0,2 s, fit za okno).</summary>
        private bool DynamikaKol(DateTime t, out double v, out double vdot)
        {
            v = vdot = double.NaN;
            if (kola.Count == 0) return false;
            var last = kola.Last();
            if (last.T > t || (t - last.T).TotalSeconds > 0.2) return false;
            v = last.V;
            double st = 0, sv = 0, stt = 0, stv = 0; int n = 0;
            foreach (var k in kola)
            {
                double dt = (k.T - t).TotalSeconds;
                if (dt < -WheelWindowSec || dt > 0) continue;
                st += dt; sv += k.V; stt += dt * dt; stv += dt * k.V; n++;
            }
            double den = n * stt - st * st;
            if (n < 3 || !(den > 1e-12)) return false;
            vdot = (n * stv - st * sv) / den;
            return true;
        }
    }

    /// <summary>Odecet svislice z akcelerometru (<see cref="AccelTiltWindow"/>).</summary>
    public readonly struct TiltSample
    {
        /// <summary>Vytvori odecet.</summary>
        public TiltSample(DateTime t, bool valid, double ux, double uy, double uz, double pitch, double roll, double dynAcc, int count,
                          string reason = null)
        {
            T = t; Valid = valid; Ux = ux; Uy = uy; Uz = uz; Pitch = pitch; Roll = roll; DynAcc = dynAcc; Count = count;
            Reason = valid ? null : reason;
        }
        /// <summary>Cas posledniho vzorku okna.</summary>
        public DateTime T { get; }
        /// <summary>Prosel odecet branou (§ 5.2)?</summary>
        public bool Valid { get; }
        /// <summary>Svislice nahoru v tele (jednotkova, FLU), slozka x.</summary>
        public double Ux { get; }
        /// <summary>Slozka y svislice.</summary>
        public double Uy { get; }
        /// <summary>Slozka z svislice.</summary>
        public double Uz { get; }
        /// <summary>Pitch [rad] (nos nahoru kladny).</summary>
        public double Pitch { get; }
        /// <summary>Roll [rad] (pravy bok dolu kladny).</summary>
        public double Roll { get; }
        /// <summary>Velikost odecteneho dynamickeho zrychleni [m/s²].</summary>
        public double DynAcc { get; }
        /// <summary>Pocet vzorku v okne.</summary>
        public int Count { get; }
        /// <summary>Proc odecet neprosel branou (pro Trace); <c>null</c> u platneho.</summary>
        public string Reason { get; }
    }

    /// <summary>
    /// Pole magnetometru za okno s branami (faze 5, § 5.4): pevna reference |B| z kalibrace,
    /// kratka porucha proti mediánu |B| za 60 s a sklon pole proti mediánu za 60 s. Kauzalni, bez
    /// zamku (jedno konzumni vlakno).
    ///
    /// <para>⚠️ <b>Zpozdeni prumeru v zatacce:</b> pole se v tele otaci s kurzem, takze prumer za okno
    /// dava kurz ve STREDU okna, ne v case posledniho vzorku — pri otaceni ω zaostava o ω·W/2
    /// (0,3 rad/s pri W 0,5 s = 4,3°; revize faze 5b, 25. 11. 2026). Razitko zustava na konci okna
    /// (bitova shoda jadra, spec. § 1 bod 10); misto toho okno integruje gyro z a
    /// <see cref="PhaseLag"/> rika, o kolik se telo od stredniho casu vzorku pootocilo. Kurz z pole
    /// v case posledniho vzorku = kurz z <see cref="Mean"/> + <see cref="PhaseLag"/>.</para>
    ///
    /// <para>Vzorek pole s NaN se zahodi (soucty by jinak zustaly NaN natrvalo).</para>
    /// </summary>
    public sealed class FieldWindow
    {
        private readonly Queue<(DateTime T, double X, double Y, double Z, double F)> okno = new Queue<(DateTime, double, double, double, double)>();
        private double sx, sy, sz, sf, faze;
        private DateTime posledni;
        private readonly RollingMedian60 b60 = new RollingMedian60();
        private readonly RollingMedian60 i60 = new RollingMedian60();

        /// <param name="windowSec">Delka okna [s].</param>
        /// <param name="bRef">Pevna reference |B| [G]; ≤ 0 = pevna brana vypnuta.</param>
        /// <param name="bRefTol">Tolerance pevne brany [podil].</param>
        /// <param name="shortTol">Tolerance proti mediánu |B| za 60 s [podil].</param>
        /// <param name="dipTolRad">Tolerance sklonu pole proti mediánu za 60 s [rad].</param>
        public FieldWindow(double windowSec, double bRef, double bRefTol, double shortTol, double dipTolRad)
        {
            WindowSec = windowSec; BRef = bRef; BRefTol = bRefTol; ShortTol = shortTol; DipTolRad = dipTolRad;
        }

        /// <summary>Delka okna [s].</summary>
        public double WindowSec { get; }
        /// <summary>Pevna reference |B| [G].</summary>
        public double BRef { get; }
        /// <summary>Tolerance pevne brany.</summary>
        public double BRefTol { get; }
        /// <summary>Tolerance kratke brany.</summary>
        public double ShortTol { get; }
        /// <summary>Tolerance sklonu [rad].</summary>
        public double DipTolRad { get; }

        /// <summary>Prumer pole v okne (FLU, G), slozky x, y, z; NaN bez dat.</summary>
        public (double X, double Y, double Z) Mean { get; private set; } = (double.NaN, double.NaN, double.NaN);

        /// <summary>
        /// Natoceni tela kolem z [rad, + CCW] od stredniho casu vzorku okna do casu posledniho vzorku
        /// (z integralu gyra z, viz <c>wz</c> u <see cref="Add"/>); 0 bez gyra.
        /// </summary>
        public double PhaseLag { get; private set; }

        /// <summary>
        /// Prida vzorek pole <paramref name="m"/> [G, FLU] a rychlost otaceni tela kolem z
        /// <paramref name="wz"/> [rad/s, FLU] (kompenzovane gyro; NaN = bez korekce zpozdeni).
        /// </summary>
        public void Add(DateTime t, Vector3 m, double wz = double.NaN)
        {
            if (!double.IsFinite(m.X) || !double.IsFinite(m.Y) || !double.IsFinite(m.Z)) return;
            bool mezera = posledni != default && (t < posledni || (t - posledni).TotalSeconds > 0.5);
            if (mezera)
            {
                okno.Clear(); sx = sy = sz = sf = 0; faze = 0;
            }
            else if (posledni != default && double.IsFinite(wz))
            {
                faze += wz * (t - posledni).TotalSeconds;
            }
            posledni = t;
            okno.Enqueue((t, m.X, m.Y, m.Z, faze)); sx += m.X; sy += m.Y; sz += m.Z; sf += faze;
            while (okno.Count > 0 && (t - okno.Peek().T).TotalSeconds > WindowSec)
            { var q = okno.Dequeue(); sx -= q.X; sy -= q.Y; sz -= q.Z; sf -= q.F; }
            int n = okno.Count;
            Mean = (sx / n, sy / n, sz / n);
            PhaseLag = faze - sf / n;
            // PhaseLag nezavisi na posunu vsech fazi o konstantu; jednou za cas se proto faze vrati
            // k nule, aby soucet nerostl s celkovym otocenim za beh.
            if (Math.Abs(faze) > 1000)
            {
                double o = faze; faze = 0; sf -= o * n;
                var l = okno.ToArray(); okno.Clear();
                foreach (var q in l) okno.Enqueue((q.T, q.X, q.Y, q.Z, q.F - o));
            }
            b60.Add(t, Math.Sqrt(m.X * m.X + m.Y * m.Y + m.Z * m.Z));
        }

        /// <summary>
        /// Posoudi okno se svislici <paramref name="ux"/>…: vraci <c>null</c>, kdyz pole projde vsemi
        /// branami, jinak duvod (pro Trace). <paramref name="t"/> = cas (pro median sklonu).
        /// </summary>
        public string Gate(DateTime t, double ux, double uy, double uz, out double bNorm, out double dip)
        {
            var (mx, my, mz) = Mean;
            bNorm = Math.Sqrt(mx * mx + my * my + mz * mz);
            dip = double.NaN;
            if (!double.IsFinite(bNorm) || okno.Count < 5) return "pole: malo vzorku";
            double mu = mx * ux + my * uy + mz * uz;
            double hn = Math.Sqrt(Math.Max(0, bNorm * bNorm - mu * mu));
            dip = Math.Atan2(-mu, hn);
            i60.Add(t, dip);
            if (BRef > 0 && Math.Abs(bNorm - BRef) > BRefTol * BRef) return "pole: |B| mimo kalibraci";
            double m60 = b60.Median;
            if (double.IsFinite(m60) && Math.Abs(bNorm - m60) > ShortTol * m60) return "pole: kratka porucha |B|";
            double d60 = i60.Median;
            if (double.IsFinite(d60) && Math.Abs(dip - d60) > DipTolRad) return "pole: sklon mimo";
            return null;
        }
    }

    /// <summary>
    /// <b>Komplementarni filtr svislice</b> (Mahony nad jednim vektorem, faze 5 § 5.2): propagace
    /// gyrem <c>u̇ = u × (ω − b̂)</c>, korekce ze svislice akcelerometru <c>e = u_acc × u</c>,
    /// <c>ω_c = ω − b̂ + Kp·e</c>, integrator <c>b̂ ← b̂ − Ki·e·dt</c> (jen x, y). Vychozi zesileni
    /// Kp 1,0 1/s a Ki 0,01 1/s² jsou ze sweepu nad dev sadou (ARBot.Analyze svislice, 25. 11. 2026,
    /// doc/plan-ekf-faze5-naklony.md § 2.6): s puvodnim Ki 0,002 bias gyra nedohoni a extrem 23. 9.
    /// necha p90 12–16°; s Ki 0,01 je extrem lepsi pri NIZSIM Kp (Kp 0,1 p90 3,7°, Kp 0,05 1,9°),
    /// ale zdrave jizdy horsi (Kolo3b Kp 0,1 7,9°, Kp 0,05 8,3° proti 5,4° pri Kp 1) — Kp 1 vybraly
    /// zdrave jizdy, ne extrem. Kauzalni a bez zamku. Mezera nad 0,5 s nebo skok casu vzad = nova
    /// inicializace.
    /// </summary>
    public sealed class TiltObserver
    {
        private DateTime last;

        /// <param name="kp">Zesileni korekce [1/s].</param>
        /// <param name="ki">Zesileni integratoru biasu [1/s²].</param>
        public TiltObserver(double kp = 1.0, double ki = 0.01) { Kp = kp; Ki = ki; }

        /// <summary>Zesileni korekce [1/s].</summary>
        public double Kp { get; }
        /// <summary>Zesileni integratoru [1/s²].</summary>
        public double Ki { get; }
        /// <summary>Je filtr inicializovany?</summary>
        public bool Initialized { get; private set; }
        /// <summary>Svislice nahoru v tele, slozka x.</summary>
        public double Ux { get; private set; }
        /// <summary>Slozka y.</summary>
        public double Uy { get; private set; }
        /// <summary>Slozka z.</summary>
        public double Uz { get; private set; } = 1;
        /// <summary>Odhad biasu gyra x [rad/s].</summary>
        public double BiasX { get; private set; }
        /// <summary>Odhad biasu gyra y [rad/s].</summary>
        public double BiasY { get; private set; }
        /// <summary>Cas posledniho kroku s platnou korekci z akcelerometru (vcetne inicializace); default = zadny.</summary>
        public DateTime LastCorrection { get; private set; }

        /// <summary>Pitch [rad] ze svislice.</summary>
        public double Pitch => TiltMath.FromUp(Ux, Uy, Uz).Pitch;
        /// <summary>Roll [rad] ze svislice.</summary>
        public double Roll => TiltMath.FromUp(Ux, Uy, Uz).Roll;

        /// <summary>Krok v case <paramref name="t"/> s gyrem <paramref name="w"/> a odectem akcelerometru.</summary>
        public void Step(DateTime t, Vector3 w, in TiltSample acc)
        {
            if (!double.IsFinite(w.X) || !double.IsFinite(w.Y) || !double.IsFinite(w.Z)) return;
            double dt = Initialized ? (t - last).TotalSeconds : 0;
            if (Initialized && (dt <= 0 || dt > 0.5)) Initialized = false;
            last = t;
            if (!Initialized)
            {
                if (!acc.Valid) return;
                Ux = acc.Ux; Uy = acc.Uy; Uz = acc.Uz; BiasX = BiasY = 0; Initialized = true;
                LastCorrection = t;
                return;
            }
            double ex = 0, ey = 0, ez = 0;
            if (acc.Valid)
            {
                ex = acc.Uy * Uz - acc.Uz * Uy; ey = acc.Uz * Ux - acc.Ux * Uz; ez = acc.Ux * Uy - acc.Uy * Ux;
            }
            double wx = w.X - BiasX + Kp * ex, wy = w.Y - BiasY + Kp * ey, wz = w.Z + Kp * ez;
            double wn = Math.Sqrt(wx * wx + wy * wy + wz * wz);
            if (wn > 1e-12)
            {
                double kx = wx / wn, ky = wy / wn, kz = wz / wn, th = -wn * dt;
                double c = Math.Cos(th), s = Math.Sin(th), kd = kx * Ux + ky * Uy + kz * Uz;
                double cx = ky * Uz - kz * Uy, cy = kz * Ux - kx * Uz, cz = kx * Uy - ky * Ux;
                double nx = Ux * c + cx * s + kx * kd * (1 - c);
                double ny = Uy * c + cy * s + ky * kd * (1 - c);
                double nz = Uz * c + cz * s + kz * kd * (1 - c);
                double n = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                Ux = nx / n; Uy = ny / n; Uz = nz / n;
            }
            if (acc.Valid) { BiasX -= Ki * ex * dt; BiasY -= Ki * ey * dt; LastCorrection = t; }
        }
    }

    /// <summary>
    /// Kauzalni median za poslednich 60 s z mediánu po celych sekundach (levny: kazdou sekundu
    /// seradi nejvys 60 cisel). Pro brany svislice a pole.
    /// </summary>
    public sealed class RollingMedian60
    {
        private readonly List<double> buf = new List<double>();
        private readonly Queue<double> sekundy = new Queue<double>();
        private long sekunda = long.MinValue;

        /// <summary>Median za poslednich 60 uzavrenych sekund; NaN, dokud zadna neni.</summary>
        public double Median { get; private set; } = double.NaN;

        /// <summary>Prida hodnotu v case <paramref name="t"/>.</summary>
        public void Add(DateTime t, double x)
        {
            if (!double.IsFinite(x)) return;
            long s = t.Ticks / TimeSpan.TicksPerSecond;
            if (s < sekunda) { sekundy.Clear(); buf.Clear(); Median = double.NaN; }
            if (s != sekunda)
            {
                if (buf.Count > 0)
                {
                    buf.Sort();
                    sekundy.Enqueue(buf[buf.Count / 2]);
                    while (sekundy.Count > 60) sekundy.Dequeue();
                    var l = sekundy.OrderBy(v => v).ToList();
                    Median = l[l.Count / 2];
                }
                buf.Clear();
                sekunda = s;
            }
            buf.Add(x);
        }
    }
}
