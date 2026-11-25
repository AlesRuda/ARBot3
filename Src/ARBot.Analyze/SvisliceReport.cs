using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using ARBot.Common.Coordinates;
using ARBot.Common.Devices;
using ARBot.Common.Logs;
using ARBot.Common.Models;

namespace ARBot.Analyze
{
    /// <summary>
    /// <b>Kurz z pole s vlastni svislici</b> (prikaz <c>svislice</c>, faze 5 planu chyb senzoru,
    /// kroky A0-3 az A0-6 a A0-8 specifikace doc/plan-ekf-faze5-naklony.md). Jen meri, fuzi
    /// nespousti. Kauzalni komplementarni filtr svislice (Mahony: gyro + smer tize z akcelerometru
    /// s odectenou dynamikou z kol <c>(v̇, v·ω_z, 0)</c>), z nej a z magnetometru kurz z pole
    /// <c>θ_F = π/2 − α − D</c> (tentyz vzorec jako <c>Vn100Report.FieldHeading</c>) a srovnani
    /// s VN yaw proti Doppler kurzu GPS na primych usecich (<c>FusionReplayReport.HeadingPoints</c>).
    /// <list type="number">
    /// <item><b>N1 senzor</b>: chyba proti Doppleru pro VN yaw, F (s branami pole), F bez bran,
    /// Fw (jen okno akcelerometru) a F0 (bez odecteni dynamiky); minutove mediany, kose dynamiky,
    /// harmonicke podle kurzu, autokorelace.</item>
    /// <item><b>Brany pole</b>: |B| proti pevne referenci kalibrace, proti mediánu za 60 s a sklon pole.</item>
    /// <item><b>Konvence</b>: svislice VPE z cisel <c>YPR()</c> ve ctyrech variantach znamenek proti
    /// akcelerometru v klidu, smernice naklonu.</item>
    /// <item><b>Hlidac</b>: δψ (prispevek chyby svislice VPE do kurzu), Δ = kurz z pole − VN yaw,
    /// tridy OK / VPE / POLE / BRANA po minutach.</item>
    /// <item><b>Vneseni</b> (<c>--vnes=acc:3:x</c>): otoceni zrychleni o zadany uhel kolem osy tela
    /// a posun kurzu z pole proti tan I · δ (zkouska znamenek a retezu).</item>
    /// </list>
    /// <para>Svislice VPE: <c>u = [sin p, sin r·cos p, cos r·cos p]</c> ve FLU (spec. § 5.1). Cisla jsou
    /// z prototypu specifikace prevedena do C#; zavazne jsou az po krocich A0 (spec. § 13).</para>
    /// </summary>
    public static class SvisliceReport
    {
        private static readonly CultureInfo Ci = CultureInfo.InvariantCulture;
        private const double Deg = 180.0 / Math.PI;

        /// <summary>Volby mereni (vychozi hodnoty podle specifikace § 5.2–5.4).</summary>
        public sealed class Volby
        {
            /// <summary>Zesileni korekce svislice z akcelerometru [1/s]; zmrazeno 25. 11. 2026 (spec. § 12.8).</summary>
            public double Kp = 1.0;
            /// <summary>Zesileni integratoru biasu gyra x/y [1/s²]; zmrazeno 25. 11. 2026.</summary>
            public double Ki = 0.01;
            /// <summary>Okno prumeru akcelerometru a magnetometru [s].</summary>
            public double OknoS = 0.5;
            /// <summary>Nasobek korekce zpozdeni prumeru pole (1 = jako kod, 0 = bez korekce; jen rozbor).</summary>
            public double LagK = 1.0;
            /// <summary>Posun reference [s]: kurz v case t − RefShift proti Doppleru v case t (hledani zpozdeni reference; jen rozbor).</summary>
            public double RefShift = 0.0;
            /// <summary>Konstanta kurzu z pole D (deklinace + montaz) [°].</summary>
            public double DeclDeg = 3.42;
            /// <summary>Nejmensi rychlost GPS pro referencni bod [m/s].</summary>
            public double MinSpeed = 0.8;
            /// <summary>Pevna reference |B| z kalibrace [G].</summary>
            public double BRef = 0.4896;
            /// <summary>Tolerance pevne brany |B| [podil].</summary>
            public double BRefTol = 0.10;
            /// <summary>Vneseni: "acc:&lt;stupne&gt;:x|y", jinak null.</summary>
            public string Vnes;
            /// <summary>Prah hlidace pro tridu VPE: median |δψ| za 60 s [°].</summary>
            public double HlidacVpeDeg = 6;
            /// <summary>Prah hlidace pro tridu POLE: median |Δ| za 60 s [°].</summary>
            public double HlidacPoleDeg = 8;
        }

        private struct Imu
        {
            public DateTime T;
            public Vector3 F, W;
            public Vector3? M;
            public double Yaw, Pitch, Roll;
        }

        /// <summary>Vysledek jednoho vzorku IMU (vsechny varianty).</summary>
        private sealed class Bod
        {
            public DateTime T;
            public double V = double.NaN, VDot = double.NaN, Wz, Yaw;
            public double ThF = double.NaN, ThFw = double.NaN, ThF0 = double.NaN, ThVpe = double.NaN;
            public bool BranaPevna = true, BranaKratka = true, BranaSklon = true, PoleOk;
            public double Bn = double.NaN, Incl = double.NaN;
            public double TiltDeg = double.NaN, TiltE = double.NaN, TiltN = double.NaN;
            public double Bx, By;
            public bool KlidKonvence, KorekceF, Korekce0;
            public double AccPitch = double.NaN, AccRoll = double.NaN, VpePitch, VpeRoll;
            public double FPitch = double.NaN, FRoll = double.NaN;
            public bool Gate => BranaPevna && BranaKratka && BranaSklon && PoleOk;
        }

        /// <summary>Komplementarni filtr svislice (spec. § 5.2), kauzalni, bez zamku.</summary>
        private sealed class Pozorovatel
        {
            private readonly bool gyro;
            private readonly double kp, ki;
            public bool Init;
            public double Ux, Uy, Uz = 1, Bx, By;
            private DateTime last;

            public Pozorovatel(bool gyro, double kp, double ki) { this.gyro = gyro; this.kp = kp; this.ki = ki; }

            /// <summary>Krok v case t; acc = smer tize z okna (jednotkovy), platne = smi se korigovat.</summary>
            public void Krok(DateTime t, Vector3 w, bool platne, double ax, double ay, double az)
            {
                double dt = Init ? (t - last).TotalSeconds : 0;
                if (Init && (dt <= 0 || dt > 0.5)) Init = false;     // skok casu nebo mezera = znovu
                last = t;
                if (!Init)
                {
                    if (!platne) return;
                    Ux = ax; Uy = ay; Uz = az; Bx = By = 0; Init = true;
                    return;
                }
                if (!gyro)
                {
                    if (platne) { Ux = ax; Uy = ay; Uz = az; }
                    return;
                }
                double ex = 0, ey = 0, ez = 0;
                if (platne)
                {
                    // e = u_acc × u
                    ex = ay * Uz - az * Uy; ey = az * Ux - ax * Uz; ez = ax * Uy - ay * Ux;
                }
                double wx = w.X - Bx + kp * ex, wy = w.Y - By + kp * ey, wz = w.Z + kp * ez;
                // u' = u × ω_c  -> otoceni u o uhel −|ω_c|·dt kolem ω_c (Rodrigues)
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
                if (platne) { Bx -= ki * ex * dt; By -= ki * ey * dt; }
            }
        }

        /// <summary>Spusti mereni nad zaznamem.</summary>
        public static void Run(RecordFile rec, string jmeno, Volby o)
        {
            var imu = new List<Imu>();
            var kola = new List<(DateTime T, double V)>();
            var gpsRaw = new List<GPSState>();
            foreach (var e in rec.Index)
            {
                if (e.MsgName != "IMUState" && e.MsgName != "MotorStateBase" && e.MsgName != "GPSState") continue;
                var m = rec.Read(e);
                switch (m)
                {
                    case IMUState i when i.HasAbsoluteHeading && i.Acceleration.HasValue && i.AngularVelocity.HasValue && i.Rotation.HasValue:
                        var ypr = i.YPR();
                        imu.Add(new Imu { T = i.TimeStamp, F = i.Acceleration.Value, W = i.AngularVelocity.Value, M = i.Magnetometer,
                                          Yaw = ypr.Yaw, Pitch = ypr.Pitch, Roll = ypr.Roll });
                        break;
                    case MotorStateBase mo when mo.HasMeasurement:
                        kola.Add((mo.TimeStamp, 0.5 * (mo.LeftWheelSpeed + mo.RightWheelSpeed)));
                        break;
                    case GPSState g when g.IsFixed:
                        gpsRaw.Add(g);
                        break;
                }
            }
            imu.Sort((a, b) => a.T.CompareTo(b.T));
            kola.Sort((a, b) => a.T.CompareTo(b.T));
            gpsRaw.Sort((a, b) => a.TimeStamp.CompareTo(b.TimeStamp));
            Console.WriteLine(string.Format(Ci, "Zaznam {0}: IMUState {1}, kola {2}, GPS fixu {3}", jmeno, imu.Count, kola.Count, gpsRaw.Count));
            if (imu.Count < 1000) { Console.WriteLine("SOUHRN;" + jmeno + ";malo IMU"); return; }
            Console.WriteLine(string.Format(Ci, "volby: Kp {0} 1/s, Ki {1} 1/s2, okno {2} s, D {3} deg, Bref {4} G +-{5:P0}, minspeed {6} m/s",
                o.Kp, o.Ki, o.OknoS, o.DeclDeg, o.BRef, o.BRefTol, o.MinSpeed));
            Console.WriteLine();

            var body = Zpracuj(imu, kola, o, null, 0);

            // Referencni body: Doppler kurz GPS na primych usecich (jako FusionReplayReport).
            var geo = gpsRaw.Count > 0 ? new GeoReference(new LLA(gpsRaw[0].Latitude, gpsRaw[0].Longitude, 0)) : null;
            var gps = gpsRaw.Select(g => { var p = geo.ToLocal(g.Latitude, g.Longitude);
                                           return (T: g.TimeStamp, X: (double)p.X, Y: (double)p.Y, V: g.Speed ?? g.DynamicSpeed, Cog: g.DynamicOrientation); }).ToList();
            var pts = FusionReplayReport.HeadingPoints(gps, o.MinSpeed);

            Brany(body);
            Konvence(body);
            var chyby = Chyby(body, pts, o.RefShift);
            Souhrn(jmeno, chyby, body);
            Harmonicke(chyby);
            Autokorelace(chyby);
            Hlidac(jmeno, body, o);
            Bias(body);
            Klopeni(jmeno, body);
            if (!string.IsNullOrEmpty(o.Vnes)) Vneseni(imu, kola, o, body);
        }

        // ---------------------------------------------------------------------------------
        // Hlavni pruchod: kauzalni okna, kola, tri pozorovatele, kurz z pole, brany.

        private static List<Bod> Zpracuj(List<Imu> imu, List<(DateTime T, double V)> kola, Volby o, string vnesOsa, double vnesRad)
        {
            double dtMed = imu.Count > 10 ? imu.Skip(1).Take(5000).Select((s, i) => (s.T - imu[i].T).TotalSeconds).Where(x => x > 0).OrderBy(x => x).ElementAtOrDefault(2000) : 0.01;
            if (!(dtMed > 0)) dtMed = 0.01;
            int minPokryti = (int)Math.Ceiling(0.8 * o.OknoS / dtMed);
            double D = o.DeclDeg / Deg;

            var F = new Pozorovatel(true, o.Kp, o.Ki);
            var Fw = new Pozorovatel(false, 0, 0);
            var F0 = new Pozorovatel(true, o.Kp, o.Ki);

            var okno = new Queue<(DateTime T, double fx, double fy, double fz, double cx, double cy, double cz, bool dyn)>();
            double sfx = 0, sfy = 0, sfz = 0, scx = 0, scy = 0, scz = 0; int nDyn = 0;
            var oknoM = new Queue<(DateTime T, double x, double y, double z, double f)>();
            double smx = 0, smy = 0, smz = 0, smf = 0, faze = 0;

            // Mediany za 60 s z mediánu po sekundach (|f|, |m|, sklon pole).
            var sek = new Med60(); var sekM = new Med60(); var sekI = new Med60();

            var outv = new List<Bod>(imu.Count);
            int k = 0;
            DateTime tPrev = default;
            foreach (var s0 in imu)
            {
                var s = s0;
                if (vnesOsa != null) s.F = Otoc(s.F, vnesOsa, vnesRad);
                var b = new Bod { T = s.T, Yaw = s.Yaw, Wz = s.W.Z, VpePitch = s.Pitch, VpeRoll = s.Roll };
                if (tPrev != default && (s.T < tPrev || (s.T - tPrev).TotalSeconds > 0.5))
                {
                    okno.Clear(); sfx = sfy = sfz = scx = scy = scz = 0; nDyn = 0;
                    oknoM.Clear(); smx = smy = smz = smf = 0; faze = 0;
                }
                else if (tPrev != default && double.IsFinite(s.W.Z))
                    faze += s.W.Z * (s.T - tPrev).TotalSeconds;   // natoceni tela z gyra (zpozdeni prumeru pole)
                tPrev = s.T;

                // Kola: posledni vzorek do 0,2 s a linearni fit rychlosti za 0,3 s.
                while (k + 1 < kola.Count && kola[k + 1].T <= s.T) k++;
                double v = double.NaN, vdot = double.NaN;
                if (kola.Count > 0 && kola[k].T <= s.T && (s.T - kola[k].T).TotalSeconds <= 0.2)
                {
                    v = kola[k].V;
                    double st = 0, sv = 0, stt = 0, stv = 0; int n = 0;
                    for (int j = k; j >= 0 && (s.T - kola[j].T).TotalSeconds <= 0.3; j--)
                    {
                        double tt = (kola[j].T - s.T).TotalSeconds;
                        st += tt; sv += kola[j].V; stt += tt * tt; stv += tt * kola[j].V; n++;
                    }
                    double den = n * stt - st * st;
                    if (n >= 5 && den > 1e-9) vdot = (n * stv - st * sv) / den;
                }
                b.V = v; b.VDot = vdot;
                bool dynZnamo = double.IsFinite(v) && double.IsFinite(vdot);
                double adx = dynZnamo ? vdot : 0, ady = dynZnamo ? v * s.W.Z : 0;

                okno.Enqueue((s.T, s.F.X, s.F.Y, s.F.Z, s.F.X - adx, s.F.Y - ady, s.F.Z, dynZnamo));
                sfx += s.F.X; sfy += s.F.Y; sfz += s.F.Z; scx += s.F.X - adx; scy += s.F.Y - ady; scz += s.F.Z; if (dynZnamo) nDyn++;
                while (okno.Count > 0 && (s.T - okno.Peek().T).TotalSeconds > o.OknoS)
                {
                    var q = okno.Dequeue();
                    sfx -= q.fx; sfy -= q.fy; sfz -= q.fz; scx -= q.cx; scy -= q.cy; scz -= q.cz; if (q.dyn) nDyn--;
                }
                int nw = okno.Count;
                bool pokryti = nw >= minPokryti;
                // Okno bez kompenzace (F0, Fw) a s ni (F).
                double mfx = sfx / nw, mfy = sfy / nw, mfz = sfz / nw, mfn = Math.Sqrt(mfx * mfx + mfy * mfy + mfz * mfz);
                double mcx = scx / nw, mcy = scy / nw, mcz = scz / nw, mcn = Math.Sqrt(mcx * mcx + mcy * mcy + mcz * mcz);
                // Reference brany = median |PRUMERU za okno| za 60 s, ne median okamzitych |f|.
                // Specifikace (§ 5.2) mela okamzite |f|: vibrace za jizdy ho nafouknou o ~σ²/(2g), tedy
                // o ~2 % (namereno 25. 11. 2026: brana pak pustila za jizdy jen 11 % oken a filtr ujel
                // na gyru o 5-7 deg i na zdrave jizde 18. 9.).
                if (pokryti) sek.Add(s.T, mfn);
                double ref60 = sek.Median;
                bool refOk = double.IsFinite(ref60) && ref60 > 1;
                bool platne0 = pokryti && refOk && Math.Abs(mfn - ref60) <= 0.02 * ref60;
                double adyn = Math.Sqrt(adx * adx + ady * ady);
                bool platneF = pokryti && refOk && nDyn == nw && adyn <= 1.0 && Math.Abs(mcn - ref60) <= 0.02 * ref60;

                F.Krok(s.T, s.W, platneF, mcx / mcn, mcy / mcn, mcz / mcn);
                Fw.Krok(s.T, s.W, platneF, mcx / mcn, mcy / mcn, mcz / mcn);
                F0.Krok(s.T, s.W, platne0, mfx / mfn, mfy / mfn, mfz / mfn);
                b.Bx = F.Bx; b.By = F.By;
                b.KorekceF = platneF; b.Korekce0 = platne0;
                if (F.Init) { b.FPitch = Math.Asin(Math.Clamp(F.Ux, -1, 1)); b.FRoll = Math.Atan2(F.Uy, F.Uz); }

                // Konvence: klid a skoro bez otaceni, svislice z okna bez kompenzace.
                if (platne0 && Math.Abs(s.W.X) < 0.1 && Math.Abs(s.W.Y) < 0.1 && Math.Abs(s.W.Z) < 0.1
                    && (!double.IsFinite(v) || Math.Abs(v) < 0.05))
                {
                    b.KlidKonvence = true;
                    double ux = mfx / mfn, uy = mfy / mfn, uz = mfz / mfn;
                    b.AccPitch = Math.Asin(Math.Clamp(ux, -1, 1));
                    b.AccRoll = Math.Atan2(uy, uz);
                }

                // Magnetometr: kauzalni prumer, kurz z pole a brany.
                if (s.M is Vector3 m)
                {
                    oknoM.Enqueue((s.T, m.X, m.Y, m.Z, faze)); smx += m.X; smy += m.Y; smz += m.Z; smf += faze;
                    while (oknoM.Count > 0 && (s.T - oknoM.Peek().T).TotalSeconds > o.OknoS)
                    { var q = oknoM.Dequeue(); smx -= q.x; smy -= q.y; smz -= q.z; smf -= q.f; }
                    sekM.Add(s.T, Math.Sqrt(m.X * m.X + m.Y * m.Y + m.Z * m.Z));
                }
                int nm = oknoM.Count;
                if (nm >= minPokryti)
                {
                    double ax = smx / nm, ay = smy / nm, az = smz / nm, bn = Math.Sqrt(ax * ax + ay * ay + az * az);
                    // Prumer pole dava kurz ve stredu okna; + natoceni od stredniho casu vzorku do ted
                    // (jako FieldWindow.PhaseLag v kodu, revize faze 5b 25. 11. 2026).
                    double lag = o.LagK * (faze - smf / nm);
                    b.Bn = bn;
                    b.PoleOk = true;
                    if (F.Init)
                    {
                        b.ThF = PoleKurz(ax, ay, az, F.Ux, F.Uy, F.Uz, D, out double incl) + lag;
                        b.Incl = incl;
                        sekI.Add(s.T, incl);
                        double cp = Math.Cos(s.Pitch);
                        double vx = Math.Sin(s.Pitch), vy = Math.Sin(s.Roll) * cp, vz = Math.Cos(s.Roll) * cp;
                        b.ThVpe = PoleKurz(ax, ay, az, vx, vy, vz, D, out _) + lag;
                        double dot = Math.Clamp(vx * F.Ux + vy * F.Uy + vz * F.Uz, -1, 1);
                        b.TiltDeg = Math.Acos(dot) * Deg;
                        // Rozdil svislic (VPE − filtr) ve vodorovne rovine tela -> svet E/N podle kurzu.
                        double dfx = vx - F.Ux, dly = vy - F.Uy, psi = b.ThF;
                        b.TiltE = (dfx * Math.Cos(psi) - dly * Math.Sin(psi)) * Deg;
                        b.TiltN = (dfx * Math.Sin(psi) + dly * Math.Cos(psi)) * Deg;
                    }
                    if (Fw.Init) b.ThFw = PoleKurz(ax, ay, az, Fw.Ux, Fw.Uy, Fw.Uz, D, out _) + lag;
                    if (F0.Init) b.ThF0 = PoleKurz(ax, ay, az, F0.Ux, F0.Uy, F0.Uz, D, out _) + lag;

                    b.BranaPevna = Math.Abs(bn - o.BRef) <= o.BRefTol * o.BRef;
                    double m60 = sekM.Median;
                    b.BranaKratka = !double.IsFinite(m60) || Math.Abs(bn - m60) <= 0.03 * m60;
                    double i60 = sekI.Median;
                    b.BranaSklon = !double.IsFinite(i60) || !double.IsFinite(b.Incl) || Math.Abs(b.Incl - i60) <= 5 / Deg;
                }
                outv.Add(b);
            }
            return outv;
        }

        /// <summary>Kurz z pole [rad, matematicky ENU] ze svislice u (FLU) a pole m; incl = sklon pole.</summary>
        private static double PoleKurz(double mx, double my, double mz, double ux, double uy, double uz, double D, out double incl)
        {
            double mu = mx * ux + my * uy + mz * uz;
            double hx = mx - mu * ux, hy = my - mu * uy, hz = mz - mu * uz;
            double fx = 1 - ux * ux, fy = -ux * uy, fz = -ux * uz;
            double fn = Math.Sqrt(fx * fx + fy * fy + fz * fz);
            incl = Math.Atan2(-mu, Math.Sqrt(hx * hx + hy * hy + hz * hz));
            if (fn < 1e-6) return double.NaN;
            fx /= fn; fy /= fn; fz /= fn;
            double lx = uy * fz - uz * fy, ly = uz * fx - ux * fz, lz = ux * fy - uy * fx;
            double alfa = Math.Atan2(hx * lx + hy * ly + hz * lz, hx * fx + hy * fy + hz * fz);
            return Wrap(Math.PI / 2 - alfa - D);
        }

        private static Vector3 Otoc(Vector3 f, string osa, double uhel)
        {
            double c = Math.Cos(uhel), s = Math.Sin(uhel);
            return osa == "x"
                ? new Vector3(f.X, (float)(c * f.Y - s * f.Z), (float)(s * f.Y + c * f.Z))
                : new Vector3((float)(c * f.X + s * f.Z), f.Y, (float)(-s * f.X + c * f.Z));
        }

        /// <summary>Median za poslednich 60 s z mediánu po celych sekundach (kauzalni, levny).</summary>
        private sealed class Med60
        {
            private readonly List<double> buf = new List<double>();
            private readonly Queue<double> sekundy = new Queue<double>();
            private long sekunda = long.MinValue;
            public double Median { get; private set; } = double.NaN;

            public void Add(DateTime t, double x)
            {
                if (!double.IsFinite(x)) return;
                long s = t.Ticks / TimeSpan.TicksPerSecond;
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

        // ---------------------------------------------------------------------------------
        // Bloky vystupu.

        private static void Brany(List<Bod> body)
        {
            var sPole = body.Where(b => b.PoleOk).ToList();
            Console.WriteLine("1) BRANY POLE (vzorky s polem v okne)");
            if (sPole.Count == 0) { Console.WriteLine("   zaznam nenese magnetometr"); Console.WriteLine(); return; }
            var bn = new Stats("|B|"); foreach (var b in sPole) bn.Add(b.Bn);
            var incl = new Stats("sklon"); foreach (var b in sPole) incl.Add(b.Incl * Deg);
            Console.WriteLine(string.Format(Ci, "   |B| p1 {0:F3}  p10 {1:F3}  p50 {2:F3}  p90 {3:F3}  p99 {4:F3} G;  sklon pole p10 {5:F1}  p50 {6:F1}  p90 {7:F1} deg",
                bn.Percentile(1), bn.Percentile(10), bn.Median, bn.Percentile(90), bn.Percentile(99), incl.Percentile(10), incl.Median, incl.Percentile(90)));
            double n = sPole.Count;
            Console.WriteLine(string.Format(Ci, "   zavreno: pevna {0:P1}, kratka (60 s, 3 %) {1:P1}, sklon (5 deg) {2:P1}; kurz z pole vydan {3:P1} vzorku",
                sPole.Count(b => !b.BranaPevna) / n, sPole.Count(b => !b.BranaKratka) / n, sPole.Count(b => !b.BranaSklon) / n,
                sPole.Count(b => b.Gate && double.IsFinite(b.ThF)) / n));
            // Nejdelsi zavreni pevne brany.
            double nej = 0, cur = 0; DateTime prev = default;
            foreach (var b in sPole)
            {
                double dt = prev == default ? 0 : Math.Min(0.5, (b.T - prev).TotalSeconds);
                prev = b.T;
                cur = b.BranaPevna ? 0 : cur + dt;
                if (cur > nej) nej = cur;
            }
            Console.WriteLine(string.Format(Ci, "   nejdelsi souvisle zavreni pevne brany {0:F0} s", nej));
            Console.WriteLine();
        }

        private static void Konvence(List<Bod> body)
        {
            var k = body.Where(b => b.KlidKonvence && double.IsFinite(b.AccPitch)).ToList();
            Console.WriteLine("2) KONVENCE SVISLICE VPE (klid, |w| < 0,1 rad/s): uhel mezi svislici z akcelerometru a z YPR()");
            if (k.Count < 100) { Console.WriteLine(string.Format(Ci, "   malo vzorku klidu ({0})", k.Count)); Console.WriteLine(); return; }
            var var4 = new (string N, int Sp, int Sr)[] { ("[ sin p, sin r cos p, cos r cos p]", 1, 1), ("p obracene", -1, 1), ("r obracene", 1, -1), ("p i r obracene", -1, -1) };
            Console.WriteLine("   varianta                              |  vse p50  |r|<5 p50 |  |r|>=10 p50 | |p|>=10 p50 | n");
            foreach (var vv in var4)
            {
                var st = new Stats("u"); var s1 = new Stats("u"); var s2 = new Stats("u"); var s3 = new Stats("u");
                foreach (var b in k)
                {
                    double p = vv.Sp * b.VpePitch, r = vv.Sr * b.VpeRoll, cp = Math.Cos(p);
                    double vx = Math.Sin(p), vy = Math.Sin(r) * cp, vz = Math.Cos(r) * cp;
                    double cpa = Math.Cos(b.AccPitch);
                    double ax = Math.Sin(b.AccPitch), ay = Math.Sin(b.AccRoll) * cpa, az = Math.Cos(b.AccRoll) * cpa;
                    double ang = Math.Acos(Math.Clamp(vx * ax + vy * ay + vz * az, -1, 1)) * Deg;
                    st.Add(ang);
                    if (Math.Abs(b.VpeRoll) * Deg < 5) s1.Add(ang);
                    if (Math.Abs(b.VpeRoll) * Deg >= 10) s2.Add(ang);
                    if (Math.Abs(b.VpePitch) * Deg >= 10) s3.Add(ang);
                }
                Console.WriteLine(string.Format(Ci, "   {0,-37} | {1,8:F2}  | {2,8:F2} | {3,11:F2} | {4,10:F2} | {5} / {6} / {7}",
                    vv.N, st.Median, s1.Median, s2.Median, s3.Median, st.Count, s2.Count, s3.Count));
            }
            double rP = Reg(k.Select(b => (b.VpePitch * Deg, b.AccPitch * Deg)).ToList(), out double sP);
            double rR = Reg(k.Select(b => (b.VpeRoll * Deg, b.AccRoll * Deg)).ToList(), out double sR);
            var pr = new Stats("p"); foreach (var b in k) pr.Add(b.VpePitch * Deg);
            var rr = new Stats("r"); foreach (var b in k) rr.Add(b.VpeRoll * Deg);
            Console.WriteLine(string.Format(Ci, "   smernice naklon z akcelerometru ~ naklon VPE: pitch {0:F3} (r {1:F3}), roll {2:F3} (r {3:F3});  rozsah VPE pitch {4:F1}..{5:F1}, roll {6:F1}..{7:F1} deg",
                sP, rP, sR, rR, pr.Percentile(1), pr.Percentile(99), rr.Percentile(1), rr.Percentile(99)));
            Console.WriteLine();
        }

        private sealed class Chyba
        {
            public DateTime T;
            public double Ref, E, VOmega, VDot;
        }

        private static Dictionary<string, List<Chyba>> Chyby(List<Bod> body, List<(DateTime T, double Disp, double? Cog)> pts, double posun = 0)
        {
            var r = new Dictionary<string, List<Chyba>>
            {
                ["VN yaw"] = new List<Chyba>(), ["F"] = new List<Chyba>(), ["F bez bran"] = new List<Chyba>(),
                ["Fw okno"] = new List<Chyba>(), ["F0 bez dyn"] = new List<Chyba>(), ["pole+VPE"] = new List<Chyba>(),
            };
            int j = 0;
            foreach (var p in pts)
            {
                var tq = p.T.AddSeconds(-posun);
                while (j + 1 < body.Count && body[j + 1].T <= tq) j++;
                var b = body[j];
                if (b.T > tq || (tq - b.T).TotalSeconds > 0.05) continue;
                double refTh = p.Cog ?? p.Disp;
                double vo = double.IsFinite(b.V) ? Math.Abs(b.V * b.Wz) : double.NaN;
                double vd = double.IsFinite(b.VDot) ? Math.Abs(b.VDot) : double.NaN;
                void Pridej(string k, double th)
                {
                    if (double.IsFinite(th)) r[k].Add(new Chyba { T = p.T, Ref = refTh, E = Wrap(th - refTh), VOmega = vo, VDot = vd });
                }
                Pridej("VN yaw", b.Yaw);
                if (b.Gate) Pridej("F", b.ThF);
                Pridej("F bez bran", b.ThF);
                Pridej("Fw okno", b.ThFw);
                Pridej("F0 bez dyn", b.ThF0);
                Pridej("pole+VPE", b.ThVpe);
            }
            Console.WriteLine(string.Format(Ci, "3) REFERENCE: {0} bodu Doppler kurzu GPS (>= rychlost, prime useky)", pts.Count));
            Console.WriteLine();
            return r;
        }

        private static void Souhrn(string jmeno, Dictionary<string, List<Chyba>> ch, List<Bod> body)
        {
            Console.WriteLine("4) N1 SENZOR: kurz − Doppler kurz GPS [deg] (|p50| = |median e|, sd = (p84 − p16)/2)");
            Console.WriteLine("   zdroj        |     n |   p50 |   sd  | p90|e| | min.: n  |med|p50 |med|p90 rozpeti | p90|e| vw<0,1  0,1-0,3  >0,3  |v'|>0,2 | dostupnost");
            int nVn = ch["VN yaw"].Count;
            foreach (var kv in ch)
            {
                var l = kv.Value;
                if (l.Count == 0) { Console.WriteLine(string.Format(Ci, "   {0,-12} | zadne body", kv.Key)); continue; }
                var e = new Stats("e"); foreach (var c in l) e.Add(c.E * Deg);
                var ae = new Stats("|e|"); foreach (var c in l) ae.Add(Math.Abs(c.E) * Deg);
                var min = l.GroupBy(c => c.T.Ticks / TimeSpan.TicksPerMinute).Where(g => g.Count() >= 100)
                           .Select(g => { var s = new Stats("m"); foreach (var c in g) s.Add(c.E * Deg); return s.Median; }).ToList();
                var am = new Stats("m"); foreach (var x in min) am.Add(Math.Abs(x));
                double rozp = min.Count > 0 ? min.Max() - min.Min() : double.NaN;
                double Kos(Func<Chyba, bool> f) { var s = new Stats("k"); foreach (var c in l.Where(f)) s.Add(Math.Abs(c.E) * Deg); return s.Count >= 30 ? s.Percentile(90) : double.NaN; }
                double b1 = Kos(c => c.VOmega < 0.1), b2 = Kos(c => c.VOmega >= 0.1 && c.VOmega <= 0.3), b3 = Kos(c => c.VOmega > 0.3), b4 = Kos(c => c.VDot > 0.2);
                double sd = e.Count >= 3 ? (e.Percentile(84.13) - e.Percentile(15.87)) / 2 : double.NaN;
                double dost = nVn > 0 ? (double)l.Count / nVn : double.NaN;
                Console.WriteLine(string.Format(Ci, "   {0,-12} | {1,5} | {2,5:F2} | {3,5:F2} | {4,6:F2} | {5,4}  {6,7:F2} {7,8:F2} {8,7:F2} | {9,6:F2} {10,8:F2} {11,6:F2} {12,8:F2} | {13:P1}",
                    kv.Key, l.Count, e.Median, sd, ae.Percentile(90), min.Count, am.Median, am.Percentile(90), rozp, b1, b2, b3, b4, dost));
                Console.WriteLine(string.Format(Ci, "N1|{0}|{1}|{2}|{3:F2}|{4:F2}|{5:F2}|{6}|{7:F2}|{8:F2}|{9:F2}|{10:F2}|{11:F2}|{12:F2}|{13:F2}|{14:F3}",
                    jmeno, kv.Key, l.Count, e.Median, sd, ae.Percentile(90), min.Count, am.Median, am.Percentile(90), rozp, b1, b2, b3, b4, dost));
            }
            Console.WriteLine();
        }

        private static void Harmonicke(Dictionary<string, List<Chyba>> ch)
        {
            Console.WriteLine("5) HARMONICKE PODLE KURZU: e = c + a1 cos + b1 sin + a2 cos2 + b2 sin2 (nejmensi ctverce)");
            foreach (var kv in ch)
            {
                var l = kv.Value;
                if (l.Count < 200) continue;
                int sektory = l.Select(c => (int)Math.Floor((Wrap(c.Ref) + Math.PI) / (Math.PI / 4))).Distinct().Count();
                var A = new double[5, 5]; var y = new double[5];
                foreach (var c in l)
                {
                    double[] x = { 1, Math.Cos(c.Ref), Math.Sin(c.Ref), Math.Cos(2 * c.Ref), Math.Sin(2 * c.Ref) };
                    for (int i = 0; i < 5; i++) { y[i] += x[i] * c.E; for (int j = 0; j < 5; j++) A[i, j] += x[i] * x[j]; }
                }
                var bta = Resit(A, y);
                if (bta == null) { Console.WriteLine(string.Format(Ci, "   {0,-12} singularni (sektoru {1}/8)", kv.Key, sektory)); continue; }
                Console.WriteLine(string.Format(Ci, "   {0,-12} c {1,6:F2}  1. harm {2,5:F2}  2. harm {3,5:F2} deg  (sektoru 45 deg pokryto {4}/8)",
                    kv.Key, bta[0] * Deg, Math.Sqrt(bta[1] * bta[1] + bta[2] * bta[2]) * Deg, Math.Sqrt(bta[3] * bta[3] + bta[4] * bta[4]) * Deg, sektory));
            }
            Console.WriteLine();
        }

        private static void Autokorelace(Dictionary<string, List<Chyba>> ch)
        {
            Console.WriteLine("6) AUTOKORELACE CHYBY PO SEKUNDACH (rho pri zpozdeni [s]; T_d = prvni zpozdeni s rho < 1/e)");
            int[] lagy = { 1, 2, 5, 10, 20, 30, 60, 120 };
            foreach (var k in new[] { "VN yaw", "F", "Fw okno" })
            {
                var l = ch[k];
                if (l.Count < 200) continue;
                var sek = l.GroupBy(c => c.T.Ticks / TimeSpan.TicksPerSecond).ToDictionary(g => g.Key, g => g.Average(c => c.E));
                double mean = sek.Values.Average();
                double var0 = sek.Values.Average(x => (x - mean) * (x - mean));
                var sb = new System.Text.StringBuilder();
                int td = -1;
                foreach (int lag in lagy)
                {
                    double s = 0; int n = 0;
                    foreach (var kv in sek)
                        if (sek.TryGetValue(kv.Key + lag, out double y2)) { s += (kv.Value - mean) * (y2 - mean); n++; }
                    double rho = n >= 20 && var0 > 0 ? s / n / var0 : double.NaN;
                    sb.Append(string.Format(Ci, "  {0}s {1:F2}", lag, rho));
                    if (td < 0 && rho < 1 / Math.E) td = lag;
                }
                Console.WriteLine(string.Format(Ci, "   {0,-8}{1}   T_d <= {2}", k, sb, td < 0 ? "> 120 s" : td + " s"));
            }
            Console.WriteLine();
        }

        private static void Hlidac(string jmeno, List<Bod> body, Volby o)
        {
            Console.WriteLine(string.Format(Ci, "7) HLIDAC SVISLICE VPE po sekundach: δψ = pole(filtr) − pole(VPE), Δ = F − VN yaw; VPE: med|δψ|60 > {0} deg 30 s (konec < {1} deg 60 s), POLE: med|Δ|60 > {2} deg 60 s",
                o.HlidacVpeDeg, o.HlidacVpeDeg / 2, o.HlidacPoleDeg));
            var sek = body.Where(b => double.IsFinite(b.ThF) && double.IsFinite(b.ThVpe))
                          .GroupBy(b => b.T.Ticks / TimeSpan.TicksPerSecond)
                          .Select(g => (S: g.Key, Tilt: Med(g.Select(b => b.TiltDeg)), Dpsi: Med(g.Select(b => Wrap(b.ThF - b.ThVpe) * Deg)),
                                        Delta: Med(g.Select(b => Wrap(b.ThF - b.Yaw) * Deg)), Brana: g.Count(b => !b.BranaPevna) > g.Count() / 2,
                                        TiltE: Med(g.Select(b => b.TiltE)), V: Med(g.Select(b => b.V))))
                          .OrderBy(x => x.S).ToList();
            if (sek.Count < 60) { Console.WriteLine("   malo dat"); Console.WriteLine(); return; }

            // Regrese Δ na δψ (za jizdy).
            var par = sek.Where(x => double.IsFinite(x.V) && Math.Abs(x.V) > 0.3).Select(x => (x.Dpsi, x.Delta)).ToList();
            double rr = Reg(par, out double sl);
            Console.WriteLine(string.Format(Ci, "   regrese Δ ~ δψ za jizdy: smernice {0:F2}, r {1:F2} (n {2} s)", sl, rr, par.Count));

            string trida = "OK"; long nadVpe = -1, podVpe = -1, nadPole = -1, branaOd = -1;
            var poplachy = new List<(long S, string Co)>();
            var tridaSek = new Dictionary<long, string>();
            var okno = new Queue<(long S, double D, double De)>();
            foreach (var x in sek)
            {
                okno.Enqueue((x.S, Math.Abs(x.Dpsi), Math.Abs(x.Delta)));
                while (okno.Peek().S <= x.S - 60) okno.Dequeue();
                double mD = Med(okno.Select(q => q.D)), mDe = Med(okno.Select(q => q.De));
                if (x.Brana) { if (branaOd < 0) branaOd = x.S; } else branaOd = -1;
                bool brana = branaOd >= 0 && x.S - branaOd >= 10;

                if (trida != "VPE")
                {
                    if (mD > o.HlidacVpeDeg) { if (nadVpe < 0) nadVpe = x.S; } else nadVpe = -1;
                    if (nadVpe >= 0 && x.S - nadVpe >= 30) { trida = "VPE"; podVpe = -1; poplachy.Add((x.S, "VPE")); }
                }
                else
                {
                    if (mD < o.HlidacVpeDeg / 2) { if (podVpe < 0) podVpe = x.S; } else podVpe = -1;
                    if (podVpe >= 0 && x.S - podVpe >= 60) { trida = "OK"; nadVpe = -1; }
                }
                if (trida != "VPE")
                {
                    if (mDe > o.HlidacPoleDeg) { if (nadPole < 0) nadPole = x.S; } else nadPole = -1;
                    bool pole = nadPole >= 0 && x.S - nadPole >= 60;
                    string nova = brana ? "BRANA" : pole ? "POLE" : "OK";
                    if (nova != trida && nova != "OK") poplachy.Add((x.S, nova));
                    trida = nova;
                }
                tridaSek[x.S] = trida;
            }

            Console.WriteLine("   min. | |naklon VPE−filtr| p50 | vychodni p50 | δψ p50 | Δ p50 | epizoda (naklon > 5) | trida na konci minuty");
            long s0 = sek[0].S;
            int epizodMin = 0, vpeMinEpiz = 0, vpeMinZdrave = 0;
            long prvniEpizoda = -1;
            foreach (var g in sek.GroupBy(x => (x.S - s0) / 60))
            {
                double t = Med(g.Select(x => x.Tilt)), te = Med(g.Select(x => x.TiltE)), dp = Med(g.Select(x => x.Dpsi)), de = Med(g.Select(x => x.Delta));
                bool epiz = t > 5;
                string tr = tridaSek[g.Last().S];
                if (epiz) { epizodMin++; if (prvniEpizoda < 0) prvniEpizoda = g.First().S; if (g.Any(x => tridaSek[x.S] == "VPE")) vpeMinEpiz++; }
                else if (g.Any(x => tridaSek[x.S] == "VPE")) vpeMinZdrave++;
                Console.WriteLine(string.Format(Ci, "   {0,4} | {1,22:F2} | {2,12:F2} | {3,6:F2} | {4,5:F2} | {5,-20} | {6}", g.Key, t, te, dp, de, epiz ? "ANO" : "", tr));
            }
            string zpozd = "—";
            if (prvniEpizoda >= 0)
            {
                var p = poplachy.FirstOrDefault(q => q.Co == "VPE" && q.S >= prvniEpizoda - 60);
                zpozd = p.Co == null ? "bez poplachu" : (p.S - prvniEpizoda).ToString(Ci) + " s";
            }
            Console.WriteLine(string.Format(Ci, "   poplachy: {0}", poplachy.Count == 0 ? "zadne" : string.Join(", ", poplachy.Select(q => string.Format(Ci, "{0} v +{1} s", q.Co, q.S - s0)))));
            Console.WriteLine(string.Format(Ci, "   minut s epizodou (naklon > 5 deg) {0}, z nich s tridou VPE {1}; minut bez epizody s tridou VPE {2}; zpozdeni prvniho poplachu VPE od prvni epizody {3}",
                epizodMin, vpeMinEpiz, vpeMinZdrave, zpozd));
            Console.WriteLine(string.Format(Ci, "N8|{0}|{1}|{2}|{3}|{4}|{5}", jmeno, epizodMin, vpeMinEpiz, vpeMinZdrave, zpozd,
                string.Join(",", poplachy.Select(q => q.Co + "@" + (q.S - s0)))));
            Console.WriteLine();
        }

        private static void Bias(List<Bod> body)
        {
            var bx = new Stats("bx"); var by = new Stats("by");
            foreach (var b in body.Where((b, i) => i % 100 == 0)) { bx.Add(b.Bx * Deg * 3600); by.Add(b.By * Deg * 3600); }
            Console.WriteLine(string.Format(Ci, "8) BIAS GYRA x/y Z FILTRU [deg/h]: x p10 {0:F0} p50 {1:F0} p90 {2:F0};  y p10 {3:F0} p50 {4:F0} p90 {5:F0}",
                bx.Percentile(10), bx.Median, bx.Percentile(90), by.Percentile(10), by.Median, by.Percentile(90)));
            var jizda = body.Where(b => double.IsFinite(b.V) && Math.Abs(b.V) > 0.3).ToList();
            if (jizda.Count > 0)
                Console.WriteLine(string.Format(Ci, "   korekce z akcelerometru platna za jizdy: F (s dynamikou) {0:P1}, F0 (bez) {1:P1}; ve stani F {2:P1}",
                    jizda.Count(b => b.KorekceF) / (double)jizda.Count, jizda.Count(b => b.Korekce0) / (double)jizda.Count,
                    body.Count(b => !(double.IsFinite(b.V) && Math.Abs(b.V) > 0.3) && b.KorekceF) / (double)Math.Max(1, body.Count - jizda.Count)));
            Console.WriteLine();
        }

        /// <summary>
        /// A0-9: dynamicke klopeni za jizdy (odchylka od mediánu v 2s kosi) a z nej vyskova chyba bodu
        /// ve 3 m. Spotrebitel naklonu pro 5b by byl, kdyby p99 dalo vic nez 0,1 m (spec. A0-9).
        /// </summary>
        private static void Klopeni(string jmeno, List<Bod> body)
        {
            var j = body.Where(b => double.IsFinite(b.V) && Math.Abs(b.V) > 0.3).ToList();
            Console.WriteLine("10) DYNAMICKE KLOPENI ZA JIZDY (|naklon − median 2s kose|; vyska bodu ve 3 m = 3 m · sin)");
            if (j.Count < 1000) { Console.WriteLine("   malo jizdy"); Console.WriteLine(); return; }
            void Radek(string co, Func<Bod, double> f)
            {
                var st = new Stats(co);
                foreach (var g in j.GroupBy(b => b.T.Ticks / (2 * TimeSpan.TicksPerSecond)))
                {
                    double m = Med(g.Select(f));
                    if (!double.IsFinite(m)) continue;
                    foreach (var b in g) { double x = f(b); if (double.IsFinite(x)) st.Add(Math.Abs(x - m) * Deg); }
                }
                double p99 = st.Percentile(99);
                Console.WriteLine(string.Format(Ci, "   {0,-12} p50 {1,5:F2}  p90 {2,5:F2}  p99 {3,5:F2} deg  -> ve 3 m p99 {4:F3} m",
                    co, st.Median, st.Percentile(90), p99, 3 * Math.Sin(p99 / Deg)));
                Console.WriteLine(string.Format(Ci, "N9|{0}|{1}|{2:F2}|{3:F2}|{4:F3}", jmeno, co, st.Percentile(90), p99, 3 * Math.Sin(p99 / Deg)));
            }
            Radek("pitch VPE", b => b.VpePitch);
            Radek("pitch filtr", b => b.FPitch);
            Radek("roll VPE", b => b.VpeRoll);
            Radek("roll filtr", b => b.FRoll);
            Console.WriteLine();
        }

        private static void Vneseni(List<Imu> imu, List<(DateTime T, double V)> kola, Volby o, List<Bod> zaklad)
        {
            var p = o.Vnes.Split(':');
            if (p.Length != 3 || p[0] != "acc" || (p[2] != "x" && p[2] != "y")) { Console.WriteLine("--vnes: ocekavam acc:<deg>:x|y"); return; }
            double del = double.Parse(p[1], Ci) / Deg;
            var v = Zpracuj(imu, kola, o, p[2], del);
            // Ustalene: vynechat prvnich 60 s (filtr se k vnesenemu naklonu stahuje s τ 1/Kp).
            var t0 = zaklad[0].T.AddSeconds(60);
            foreach (var (nazev, sel) in new (string, Func<Bod, double>)[] { ("F (filtr)", b => b.ThF), ("Fw (okno)", b => b.ThFw) })
                VneseniFit(zaklad, v, t0, del, p[2], nazev, sel);
            Console.WriteLine("   (osa x = naklon do boku -> posun ~ sin(yaw), osa y = naklon vpred -> posun ~ cos(yaw); znamenko fazi rika smer)");
            Console.WriteLine();
        }

        private static void VneseniFit(List<Bod> zaklad, List<Bod> v, DateTime t0, double del, string osa, string nazev, Func<Bod, double> sel)
        {
            var pary = new List<(double Psi, double D)>();
            var incl = new Stats("i");
            for (int i = 0; i < zaklad.Count && i < v.Count; i++)
            {
                if (zaklad[i].T < t0 || !double.IsFinite(sel(zaklad[i])) || !double.IsFinite(sel(v[i]))) continue;
                if (i % 10 != 0) continue;
                pary.Add((zaklad[i].Yaw, Wrap(sel(v[i]) - sel(zaklad[i]))));
                incl.Add(zaklad[i].Incl);
            }
            if (pary.Count < 100) { Console.WriteLine("9) VNESENI " + nazev + ": malo dat"); return; }
            var A = new double[3, 3]; var y = new double[3];
            foreach (var q in pary)
            {
                double[] x = { 1, Math.Cos(q.Psi), Math.Sin(q.Psi) };
                for (int i = 0; i < 3; i++) { y[i] += x[i] * q.D; for (int j = 0; j < 3; j++) A[i, j] += x[i] * x[j]; }
            }
            var b = Resit(A, y);
            double I = incl.Median;
            double ocek = Math.Tan(I) * del * Deg;
            double amp = b == null ? double.NaN : Math.Sqrt(b[1] * b[1] + b[2] * b[2]) * Deg;
            // Jednoparametrovy fit bez konstanty (osa x: posun = A·sin yaw, osa y: A·cos yaw) — lepe
            // podmineny nez tri parametry, kdyz jizda pokryva jen par smeru (Track tam a zpet).
            double sxy = 0, sxx = 0;
            foreach (var q in pary) { double g = osa == "x" ? Math.Sin(q.Psi) : Math.Cos(q.Psi); sxy += g * q.D; sxx += g * g; }
            double a1 = sxx > 0 ? sxy / sxx * Deg : double.NaN;
            Console.WriteLine(string.Format(Ci, "9) VNESENI {0}: zrychleni otoceno o {1:F1} deg kolem osy {2} tela; 1-parametrovy fit A {3:F2} deg -> pomer {4:F3}",
                nazev, del * Deg, osa, a1, a1 / (Math.Tan(incl.Median) * del * Deg)));
            Console.WriteLine(string.Format(Ci, "   posun kurzu z pole = c + a cos(yaw) + b sin(yaw): c {0:F2}, a {1:F2}, b {2:F2} deg; amplituda {3:F2} deg proti tan I * δ = {4:F2} deg (I {5:F1} deg) -> pomer {6:F3}",
                b?[0] * Deg, b?[1] * Deg, b?[2] * Deg, amp, ocek, I * Deg, amp / ocek));
        }

        // ---------------------------------------------------------------------------------

        private static double Wrap(double a) => Math.IEEERemainder(a, 2 * Math.PI);

        private static double Med(IEnumerable<double> xs)
        {
            var l = xs.Where(double.IsFinite).OrderBy(x => x).ToList();
            if (l.Count == 0) return double.NaN;
            return l.Count % 2 == 1 ? l[l.Count / 2] : 0.5 * (l[l.Count / 2 - 1] + l[l.Count / 2]);
        }

        /// <summary>OLS y ~ x: vraci korelaci, smernice do <paramref name="slope"/>.</summary>
        private static double Reg(List<(double X, double Y)> p, out double slope)
        {
            var q = p.Where(t => double.IsFinite(t.X) && double.IsFinite(t.Y)).ToList();
            slope = double.NaN;
            if (q.Count < 10) return double.NaN;
            double mx = q.Average(t => t.X), my = q.Average(t => t.Y);
            double sxx = q.Sum(t => (t.X - mx) * (t.X - mx)), syy = q.Sum(t => (t.Y - my) * (t.Y - my)), sxy = q.Sum(t => (t.X - mx) * (t.Y - my));
            if (sxx <= 0 || syy <= 0) return double.NaN;
            slope = sxy / sxx;
            return sxy / Math.Sqrt(sxx * syy);
        }

        private static double[] Resit(double[,] A, double[] y)
        {
            int n = y.Length;
            var M = new double[n, n + 1];
            for (int i = 0; i < n; i++) { for (int j = 0; j < n; j++) M[i, j] = A[i, j]; M[i, n] = y[i]; }
            for (int c = 0; c < n; c++)
            {
                int piv = c;
                for (int r = c + 1; r < n; r++) if (Math.Abs(M[r, c]) > Math.Abs(M[piv, c])) piv = r;
                if (Math.Abs(M[piv, c]) < 1e-9) return null;
                for (int j = 0; j <= n; j++) { double t = M[c, j]; M[c, j] = M[piv, j]; M[piv, j] = t; }
                for (int r = 0; r < n; r++)
                {
                    if (r == c) continue;
                    double f = M[r, c] / M[c, c];
                    for (int j = c; j <= n; j++) M[r, j] -= f * M[c, j];
                }
            }
            var x = new double[n];
            for (int i = 0; i < n; i++) x[i] = M[i, n] / M[i, i];
            return x;
        }
    }
}
