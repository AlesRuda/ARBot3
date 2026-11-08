using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ARBot.Common.Common;
using ARBot.Common.Configuration;
using ARBot.Common.Coordinates;
using ARBot.Common.Devices;
using ARBot.Common.Fusion;
using ARBot.Common.Localization;
using ARBot.Common.Logs;
using ARBot.Common.Models;

namespace ARBot.Analyze
{
    /// <summary>
    /// <b>Cim byl zpusoben posun pozy:</b> rozklad zmeny pozy fuze v okne na predikci z rychlosti
    /// a na korekce, a prirazeni kazde korekce meremi, ktere mezi dvema <c>RobotStateMsg</c>
    /// prislo (koridor / GPS). K tomu prubeh nesouladu kamery s mapou a GPS proti poze.
    ///
    /// <para><b>Jak:</b> mezi sousednimi <c>RobotStateMsg</c> (10 Hz) se pozice predpovi
    /// <see cref="OdomPose.Integrate"/> z prumeru fuzovanych <c>v</c>, <c>ω</c> obou zprav (odometrie mezi nimi rychlost meni) — tentyz
    /// vzorec jako predikce EKF — a co zbyde, je korekce. Rozklada se do ramce robotu (vpred /
    /// vlevo) a do ramce hrany, ke ktere koridor meril (podel / kolmo), protoze pricne meremi
    /// koridoru ma posouvat jen kolmo na hranu; slozka podel hrany je vazba v kovarianci.</para>
    ///
    /// <para><b>Aproximace:</b> fuze je fixed-lag smoother, takze meremi s casem snimku zmeni
    /// i stav, ze ktereho se predikovalo; korekce se tu pocita az na vystupu, tedy tak, jak ji
    /// videl grid. Prirazeni meremi je podle poradi v indexu zaznamu (ne podle okamziku vlozeni
    /// do filtru) — u korekce bez meremi v temze kroku se proto bere i krok predtim.</para>
    ///
    /// <para>Pouziti: <c>ARBot.Analyze skok zaznam.rec --from=s --to=s</c> (cas jako u
    /// <c>zasek</c>: t = 0 je prvni <c>LocalPlanMsg</c>), <c>--min=0.02</c> [m] vypsat jen kroky
    /// s korekci nad prahem. Vzniklo 1. 11. 2026 k dotazu autora, cim byl zpusoben skok pozy
    /// na konci Tracku 1. 10. 2026 (<c>lp-uvaznuti-v-zatackach</c>).</para>
    /// </summary>
    public static class SkokReport
    {
        private static readonly CultureInfo ci = CultureInfo.InvariantCulture;

        private sealed class Krok
        {
            public DateTime T;
            public double Dx, Dy, Dth;          // korekce ve svete [m], [rad]
            public double Vpred, Vlevo;         // korekce v ramci robotu [m]
            public RobotStateMsg S;
            public readonly List<MeasurementDiagMsg> Koridor = new List<MeasurementDiagMsg>();
            public readonly List<RoadCorridorMsg> Zpravy = new List<RoadCorridorMsg>();
            public int Gps;
        }

        public static void Run(RecordFile rec, double from, double to, double min, double[] useky = null)
        {
            DateTime t0 = DateTime.MinValue;
            foreach (var e in rec.Index)
                if (e.MsgName == "LocalPlanMsg" && rec.Read(e) is LocalPlanMsg p0) { t0 = p0.TimeStamp; break; }
            if (t0 == DateTime.MinValue) { Console.WriteLine("Zaznam nema LocalPlanMsg."); return; }
            DateTime wFrom = t0.AddSeconds(from), wTo = t0.AddSeconds(to);
            double T(DateTime t) => (t - t0).TotalSeconds;

            MapMsg map = null;
            GeoReference geo = null;
            var kroky = new List<Krok>();
            var gpsy = new List<(DateTime T, double X, double Y, double Hdop, int Sat, bool Fix, double Kurz, double Rychlost)>();
            var koridory = new List<RoadCorridorMsg>();
            var imu = new List<(DateTime T, double Yaw, double Wz, bool Abs)>();
            var kola = new List<(DateTime T, double L, double R)>();
            RobotStateMsg prev = null;
            Krok cur = new Krok();
            foreach (var e in rec.Index)
            {
                string n = e.MsgName;
                if (n == "Map" && map == null)
                {
                    if (rec.Read(e) is MapMsg mm) { map = mm; geo = mm.BuildOrigin(); }
                    continue;
                }
                if (e.CaptureTime < wFrom.AddSeconds(-1) || e.CaptureTime > wTo.AddSeconds(1)) continue;
                switch (n)
                {
                    case "RobotStateMsg" when rec.Read(e) is RobotStateMsg s:
                        if (prev != null && s.TimeStamp > prev.TimeStamp)
                        {
                            double dt = (s.TimeStamp - prev.TimeStamp).TotalSeconds;
                            var pr = new OdomPose(prev.X, prev.Y, prev.Theta).Integrate(0.5 * (prev.V + s.V), 0.5 * (prev.Omega + s.Omega), dt);
                            cur.T = s.TimeStamp; cur.S = s;
                            cur.Dx = s.X - pr.X; cur.Dy = s.Y - pr.Y;
                            cur.Dth = Math.IEEERemainder(s.Theta - pr.Theta, 2 * Math.PI);
                            double c = Math.Cos(s.Theta), sn = Math.Sin(s.Theta);
                            cur.Vpred = cur.Dx * c + cur.Dy * sn;
                            cur.Vlevo = -cur.Dx * sn + cur.Dy * c;
                            kroky.Add(cur);
                        }
                        prev = s;
                        cur = new Krok();
                        break;
                    case "MeasurementDiagMsg" when rec.Read(e) is MeasurementDiagMsg md:
                        if (md.Source != null && md.Source.StartsWith("Corridor")) cur.Koridor.Add(md);
                        break;
                    case "RoadCorridorMsg" when rec.Read(e) is RoadCorridorMsg rc:
                        koridory.Add(rc);
                        if (rc.EmittedLateral || rc.EmittedHeading) cur.Zpravy.Add(rc);
                        break;
                    case "IMUState" when rec.Read(e) is IMUState im:
                        {
                            var ypr = im.YPR();
                            if (ypr != null && im.AngularVelocity.HasValue)
                                imu.Add((im.TimeStamp, ypr.Yaw, im.AngularVelocity.Value.Z, im.HasAbsoluteHeading));
                        }
                        break;
                    case "MotorStateBase" when rec.Read(e) is MotorStateBase mot && mot.HasMeasurement:
                        kola.Add((mot.TimeStamp, mot.LeftWheelSpeed, mot.RightWheelSpeed));
                        break;
                    case "GPSState" when rec.Read(e) is GPSState g:
                        if (geo != null)
                        {
                            var p = geo.ToLocal(g.Latitude, g.Longitude);
                            gpsy.Add((g.TimeStamp, p.X, p.Y, g.Hdop, g.NumberOfSatellites, g.IsFixed,
                                      g.DynamicOrientation ?? double.NaN, g.DynamicSpeed ?? double.NaN));
                        }
                        cur.Gps++;
                        break;
                }
            }
            kroky.RemoveAll(k => k.T < wFrom || k.T > wTo);
            if (kroky.Count == 0) { Console.WriteLine("V okne neni zadna RobotStateMsg."); return; }

            Console.WriteLine(string.Format(ci, "t = 0 je prvni LocalPlanMsg {0:HH:mm:ss.fff}; okno {1:F1}–{2:F1} s ({3:HH:mm:ss.f}–{4:HH:mm:ss.f})",
                t0, from, to, wFrom, wTo));

            // --- 1) Korekce krok po kroku ---
            Console.WriteLine();
            Console.WriteLine(string.Format(ci, "1) KOREKCE POZY krok po kroku (zmena pozy minus predikce z v, omega; jen |korekce| >= {0:F2} m nebo >= 0,3 st.)", min));
            Console.WriteLine("   t[s]     cas          |dp|[m]  vpred  vlevo  dth[st]  kurz[st]  podel  kolmo(hrana)  mereni v kroku");
            double sx = 0, sy = 0, sth = 0;
            double sxK = 0, syK = 0, sxG = 0, syG = 0, sxN = 0, syN = 0;
            double sPodel = 0, sKolmo = 0;
            Krok last = null;
            foreach (var k in kroky)
            {
                sx += k.Dx; sy += k.Dy; sth += k.Dth;
                var zpr = k.Zpravy.Count > 0 ? k.Zpravy : (last?.Zpravy ?? new List<RoadCorridorMsg>());
                bool koridor = k.Koridor.Count > 0 || k.Zpravy.Count > 0
                               || (last != null && (last.Koridor.Count > 0 || last.Zpravy.Count > 0) && Math.Sqrt(k.Dx * k.Dx + k.Dy * k.Dy) >= min);
                if (koridor) { sxK += k.Dx; syK += k.Dy; }
                else if (k.Gps > 0) { sxG += k.Dx; syG += k.Dy; }
                else { sxN += k.Dx; syN += k.Dy; }

                // Ramec hrany z posledni odeslane zpravy koridoru (azimut hrany = kurz pozy + sklon hrany).
                double podel = double.NaN, kolmo = double.NaN;
                var rcm = zpr.LastOrDefault();
                if (rcm != null && rcm.HasPose)
                {
                    double az = rcm.PoseTheta + rcm.MapHeadingRelRad;
                    podel = k.Dx * Math.Cos(az) + k.Dy * Math.Sin(az);
                    kolmo = -k.Dx * Math.Sin(az) + k.Dy * Math.Cos(az);
                    if (koridor) { sPodel += podel; sKolmo += kolmo; }
                }

                double dp = Math.Sqrt(k.Dx * k.Dx + k.Dy * k.Dy);
                if (dp >= min || Math.Abs(k.Dth) * 180 / Math.PI >= 0.3)
                {
                    string mer = string.Join(" ", k.Koridor.Select(m => string.Format(ci, "K[{0} z={1:F2} NIS={2:F0} Rx{3:F0}{4}]",
                                                  m.Source.Replace("Corridor/", "").Replace("Corridor", "c"),
                                                  m.Z != null && m.Z.Length > 0 ? m.Z[0] : double.NaN, m.Nis, m.RInflation, m.StepLimited ? " lim" : "")));
                    if (k.Gps > 0) mer += (mer.Length > 0 ? " " : "") + "G" + k.Gps;
                    if (mer.Length == 0 && koridor) mer = "(koridor krok predtim)";
                    Console.WriteLine(string.Format(ci, "  {0,7:F1}  {1:HH:mm:ss.fff}  {2,6:F3}  {3,6:F3} {4,6:F3}  {5,6:F2}   {6,7:F1}  {7,6} {8,6}   {9}",
                        T(k.T), k.T, dp, k.Vpred, k.Vlevo, k.Dth * 180 / Math.PI, k.S.Theta * 180 / Math.PI,
                        double.IsNaN(podel) ? "" : podel.ToString("F3", ci), double.IsNaN(kolmo) ? "" : kolmo.ToString("F3", ci), mer));
                }
                last = k;
            }
            var kz = kroky[^1].S;
            double cz = Math.Cos(kz.Theta), sz = Math.Sin(kz.Theta);
            Console.WriteLine();
            Console.WriteLine(string.Format(ci, "   SOUCET korekci: ({0:F2}; {1:F2}) m = {2:F2} m, kurz {3:F1} st.; v ramci robotu na konci vpred {4:F2}, vlevo {5:F2} m",
                sx, sy, Math.Sqrt(sx * sx + sy * sy), sth * 180 / Math.PI, sx * cz + sy * sz, -sx * sz + sy * cz));
            Console.WriteLine(string.Format(ci, "   z toho kroky s koridorem ({0:F2}; {1:F2}) = {2:F2} m (podel hrany {3:F2}, kolmo {4:F2}), jen s GPS ({5:F2}; {6:F2}) = {7:F2} m, bez mereni ({8:F2}; {9:F2}) = {10:F2} m",
                sxK, syK, Math.Sqrt(sxK * sxK + syK * syK), sPodel, sKolmo, sxG, syG, Math.Sqrt(sxG * sxG + syG * syG), sxN, syN, Math.Sqrt(sxN * sxN + syN * syN)));

            // --- 2) Koridor v okne ---
            Console.WriteLine();
            Console.WriteLine("2) KORIDOR v okne (kazda zprava s odeslanim, jinak souhrn duvodu po 1 s)");
            Console.WriteLine("   t[s]     strana  way          az.hrany  kurz  hrana-kurz  kamera-mapa[m]  kurz kam-mapa[st]  chi2 / 2.");
            var duvody = new Dictionary<string, int>();
            DateTime dalsiSouhrn = wFrom.AddSeconds(1);
            void Souhrn(DateTime t)
            {
                if (duvody.Count == 0) return;
                Console.WriteLine(string.Format(ci, "  {0,7:F1}   bez odeslani: {1}", T(t), string.Join(", ", duvody.OrderByDescending(d => d.Value).Select(d => d.Key + " " + d.Value))));
                duvody.Clear();
            }
            foreach (var rc in koridory.Where(c => c.TimeStamp >= wFrom && c.TimeStamp <= wTo).OrderBy(c => c.TimeStamp))
            {
                while (rc.TimeStamp >= dalsiSouhrn) { Souhrn(dalsiSouhrn); dalsiSouhrn = dalsiSouhrn.AddSeconds(1); }
                if (!(rc.EmittedLateral || rc.EmittedHeading))
                {
                    string d = ((CorridorFixReason)rc.FixReason).ToString();
                    if (rc.FixReason == 1) d = "NoCorridor:" + ((CorridorReason)rc.CorridorReason);
                    duvody[d] = duvody.TryGetValue(d, out int c) ? c + 1 : 1;
                    continue;
                }
                double az = rc.PoseTheta + rc.MapHeadingRelRad;
                string strana = rc.SingleSide == 1 ? "leva" : rc.SingleSide == 2 ? "prava" : "obe";
                double lat = rc.SingleSide == 0 ? rc.LateralDisagreement : rc.LateralDisagreement;
                Console.WriteLine(string.Format(ci, "  {0,7:F1}   {1,-6} {2,-11}  {3,7:F1}  {4,6:F1}  {5,7:F1}     {6,7:F2}         {7,7:F1}         {8:F1} / {9:F1}{10}{11}",
                    T(rc.TimeStamp), strana, rc.WayId, az * 180 / Math.PI, rc.PoseTheta * 180 / Math.PI, rc.MapHeadingRelRad * 180 / Math.PI,
                    lat, rc.HeadingDisagreementRad * 180 / Math.PI, rc.AssocChi2, rc.AssocChi2Second,
                    rc.EmittedLateral ? "" : "  (jen kurz)", rc.EmittedHeading ? "" : "  (jen pricne)"));
            }
            Souhrn(wTo);

            // --- 3) GPS proti poze ---
            Console.WriteLine();
            Console.WriteLine("3) GPS PROTI POZE fuze (prumer fixu po 1 s; GPS - poza ve svete a v ramci robotu)");
            Console.WriteLine("   t[s]     GPS-poza x    y    vpred  vlevo   |   HDOP  druzic  fixu");
            for (DateTime a = wFrom; a < wTo; a = a.AddSeconds(1))
            {
                var g = gpsy.Where(x => x.T >= a && x.T < a.AddSeconds(1) && x.Fix).ToList();
                if (g.Count == 0) continue;
                double mx = 0, my = 0, mf = 0, ml = 0;
                foreach (var x in g)
                {
                    var s = kroky.OrderBy(k => Math.Abs((k.T - x.T).TotalSeconds)).First().S;
                    double dx = x.X - s.X, dy = x.Y - s.Y;
                    mx += dx; my += dy;
                    mf += dx * Math.Cos(s.Theta) + dy * Math.Sin(s.Theta);
                    ml += -dx * Math.Sin(s.Theta) + dy * Math.Cos(s.Theta);
                }
                int nG = g.Count;
                Console.WriteLine(string.Format(ci, "  {0,7:F1}    {1,6:F2} {2,6:F2}  {3,6:F2} {4,6:F2}   |   {5,4:F1}   {6,3}    {7,3}",
                    T(a), mx / nG, my / nG, mf / nG, ml / nG, g.Average(x => x.Hdop), (int)g.Average(x => x.Sat), nG));
            }

            // --- 4) Nejistota pozy na zacatku a na konci ---
            Console.WriteLine();
            Console.WriteLine("4) NEJISTOTA POZY ve fuzi (sigma z kovariance, v ramci robotu)");
            foreach (var k in new[] { kroky[0], kroky[^1] })
            {
                var P = k.S.Covariance;
                if (P == null || P.RowCount < 3) { Console.WriteLine("   kovariance ve zprave neni"); break; }
                double c = Math.Cos(k.S.Theta), s = Math.Sin(k.S.Theta);
                double pf = c * c * P[0, 0] + 2 * c * s * P[0, 1] + s * s * P[1, 1];
                double pl = s * s * P[0, 0] - 2 * c * s * P[0, 1] + c * c * P[1, 1];
                Console.WriteLine(string.Format(ci, "  {0,7:F1}  sigma vpred {1:F2} m, vlevo {2:F2} m, kurz {3:F2} st.",
                    T(k.T), Math.Sqrt(Math.Max(0, pf)), Math.Sqrt(Math.Max(0, pl)), Math.Sqrt(Math.Max(0, P[2, 2])) * 180 / Math.PI));
            }

            Kurzy(kroky, imu, kola, gpsy.Where(g => g.Fix).Select(g => (g.T, g.X, g.Y)).ToList(), T);
            if (useky != null && useky.Length >= 2) RozpocetKurzu(kroky, imu, kola, useky.Select(u => t0.AddSeconds(u)).ToArray(), T);

            // --- 6) Kurz fuze proti smeru pohybu ---
            Console.WriteLine();
            Console.WriteLine("6) KUDY ROBOT JEL: smer posunu pozy fuze, smer posunu GPS, kurz z Doppleru, kurz fuze a absolutni kurz VN100 (po 1 s, jen v pohybu > 0,3 m/s)");
            Console.WriteLine("   t[s]    ujel[m]  posun fuze  posun GPS  Doppler   kurz fuze  VN100   | fuze-Doppler  VN100-Doppler [st]");
            for (DateTime a = wFrom; a < wTo; a = a.AddSeconds(1))
            {
                var ka = kroky.Where(k => k.T >= a && k.T < a.AddSeconds(1)).ToList();
                var ga = gpsy.Where(g => g.Fix && g.T >= a && g.T < a.AddSeconds(1)).ToList();
                if (ka.Count < 2 || ga.Count < 2) continue;
                double ux = ka[^1].S.X - ka[0].S.X, uy = ka[^1].S.Y - ka[0].S.Y;
                double uj = Math.Sqrt(ux * ux + uy * uy);
                double dtk = (ka[^1].T - ka[0].T).TotalSeconds;
                if (dtk <= 0 || uj / dtk < 0.3) continue;
                double gx = ga[^1].X - ga[0].X, gy = ga[^1].Y - ga[0].Y;
                var dop = ga.Where(g => !double.IsNaN(g.Kurz) && g.Rychlost > 0.3).ToList();
                double dk = dop.Count == 0 ? double.NaN
                    : Math.Atan2(dop.Average(g => Math.Sin(g.Kurz)), dop.Average(g => Math.Cos(g.Kurz)));
                double fk = Math.Atan2(ka.Average(k => Math.Sin(k.S.Theta)), ka.Average(k => Math.Cos(k.S.Theta)));
                var ia = imu.Where(x => x.T >= a && x.T < a.AddSeconds(1)).ToList();
                double vk = ia.Count == 0 ? double.NaN : Math.Atan2(ia.Average(x => Math.Sin(x.Yaw)), ia.Average(x => Math.Cos(x.Yaw)));
                double D(double r) => r * 180 / Math.PI;
                double W(double r) => D(Math.IEEERemainder(r, 2 * Math.PI));
                Console.WriteLine(string.Format(ci, "  {0,7:F1}   {1,5:F2}    {2,7:F1}    {3,7:F1}   {4,7:F1}   {5,7:F1}  {6,7:F1}   |   {7,6:F1}      {8,6:F1}",
                    T(a), uj, D(Math.Atan2(uy, ux)), D(Math.Atan2(gy, gx)), D(dk), D(fk), D(vk), W(fk - dk), W(vk - dk)));
            }
        }

        /// <summary>
        /// <b>7) Rozpocet kurzu po usecich:</b> o kolik se otocila fuze, kolik z toho je integral jeji
        /// <c>ω</c> (predikce) a kolik korekce kurzu (meremi: kompas, koridor), proti integralu gyra,
        /// kol a zmene absolutniho kurzu VN100. Rozdil „ω fuze − gyro" je podil kol ve fuzi
        /// (<c>odoratestd=</c>), „korekce" je to, co pridala meremi kurzu.
        /// </summary>
        private static void RozpocetKurzu(List<Krok> kroky, List<(DateTime T, double Yaw, double Wz, bool Abs)> imu,
                                          List<(DateTime T, double L, double R)> kola, DateTime[] hranice, Func<DateTime, double> T)
        {
            Console.WriteLine();
            Console.WriteLine("7) ROZPOCET KURZU po usecich [st]: zmena kurzu fuze = integral omega fuze + korekce; proti gyru, kolum a VN100");
            Console.WriteLine("   usek [s]          ujel[m]  fuze   int.omega  korekce |  gyro   kola   VN100 | omega-gyro  fuze-gyro  fuze-VN100");
            double D(double r) => r * 180 / Math.PI;
            for (int u = 0; u + 1 < hranice.Length; u++)
            {
                var ks = kroky.Where(k => k.T >= hranice[u] && k.T <= hranice[u + 1]).ToList();
                if (ks.Count < 2) continue;
                double om = 0, kor = 0, uj = 0, dth = 0;
                for (int i = 1; i < ks.Count; i++)
                {
                    var a = ks[i - 1].S; var b = ks[i].S;
                    double dt = (b.TimeStamp - a.TimeStamp).TotalSeconds;
                    double d = Math.IEEERemainder(b.Theta - a.Theta, 2 * Math.PI);
                    double o = 0.5 * (a.Omega + b.Omega) * dt;
                    dth += d; om += o; kor += d - o;
                    uj += Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
                }
                DateTime ta = ks[0].T, tb = ks[^1].T;
                double gy = 0, kl = 0, vn = 0;
                for (int i = 1; i < imu.Count; i++)
                    if (imu[i].T > ta && imu[i].T <= tb)
                    {
                        gy += imu[i].Wz * (imu[i].T - imu[i - 1].T).TotalSeconds;
                        vn += Math.IEEERemainder(imu[i].Yaw - imu[i - 1].Yaw, 2 * Math.PI);
                    }
                for (int i = 1; i < kola.Count; i++)
                    if (kola[i].T > ta && kola[i].T <= tb)
                        kl += (kola[i].R - kola[i].L) / Profile.Rozchod * (kola[i].T - kola[i - 1].T).TotalSeconds;
                Console.WriteLine(string.Format(ci, "   {0,7:F1}-{1,7:F1}   {2,6:F1}  {3,6:F1}   {4,6:F1}   {5,6:F1}  | {6,6:F1} {7,6:F1} {8,6:F1} |   {9,6:F1}     {10,6:F1}     {11,6:F1}",
                    T(ta), T(tb), uj, D(dth), D(om), D(kor), D(gy), D(kl), D(vn), D(om - gy), D(dth - gy), D(dth - vn)));
            }
        }

        /// <summary>
        /// <b>5) Kurz a mrtvy odhad z jednotlivych zdroju:</b> od zacatku okna se integruje kurz
        /// z gyra a z kol (zarovnany na kurz fuze na zacatku) a vedle nej absolutni kurz VN100;
        /// s kazdym kurzem a fuzovanou rychlosti se pak napocita mrtvy odhad polohy. Rekne, jestli
        /// predikce fuze (= poza bez korekci) jela jinam nez gyro nebo kola, a ktery z nich sedi na GPS.
        /// </summary>
        private static void Kurzy(List<Krok> kroky, List<(DateTime T, double Yaw, double Wz, bool Abs)> imu,
                                  List<(DateTime T, double L, double R)> kola, List<(DateTime T, double X, double Y)> gps,
                                  Func<DateTime, double> T)
        {
            Console.WriteLine();
            Console.WriteLine("5) KURZ A MRTVY ODHAD ze zdroju (od zacatku okna; poloha = fuzovana v s danym kurzem, zarovnano na pozu fuze na zacatku)");
            if (imu.Count < 2 || kroky.Count < 2) { Console.WriteLine("   malo dat"); return; }
            var s0 = kroky[0].S;
            double Deg(double r) => r * 180 / Math.PI;
            double Wrap(double r) => Math.IEEERemainder(r, 2 * Math.PI);

            // Kurz z gyra a z kol v case kazdeho kroku.
            double thG = s0.Theta, thW = s0.Theta;
            int ii = imu.FindIndex(x => x.T >= s0.TimeStamp), kk = kola.FindIndex(x => x.T >= s0.TimeStamp);
            if (ii < 1) ii = 1;
            if (kk < 1) kk = 1;
            double yaw0 = imu[ii - 1].Yaw;
            var dr = new Dictionary<string, (double X, double Y)>
            {
                ["predikce"] = (s0.X, s0.Y), ["gyro"] = (s0.X, s0.Y), ["kola"] = (s0.X, s0.Y), ["VN100"] = (s0.X, s0.Y),
            };
            double thP = s0.Theta;
            Console.WriteLine("   t[s]   kurz: fuze  gyro  kola  VN100 [st]   | mrtvy odhad minus poza fuze [m]: predikce  gyro  kola  VN100 | GPS-poza [m]");
            DateTime dalsi = s0.TimeStamp;
            for (int k = 1; k < kroky.Count; k++)
            {
                var a = kroky[k - 1].S; var b = kroky[k].S;
                double dt = (b.TimeStamp - a.TimeStamp).TotalSeconds;
                for (; ii < imu.Count && imu[ii].T <= b.TimeStamp; ii++)
                    thG += imu[ii].Wz * (imu[ii].T - imu[ii - 1].T).TotalSeconds;
                for (; kk < kola.Count && kola[kk].T <= b.TimeStamp; kk++)
                    thW += (kola[kk].R - kola[kk].L) / Profile.Rozchod * (kola[kk].T - kola[kk - 1].T).TotalSeconds;
                double thV = s0.Theta + Wrap(imu[Math.Min(ii, imu.Count) - 1].Yaw - yaw0);
                double v = 0.5 * (a.V + b.V);
                thP += 0.5 * (a.Omega + b.Omega) * dt;
                foreach (var (key, th) in new[] { ("predikce", thP), ("gyro", thG), ("kola", thW), ("VN100", thV) })
                {
                    var p = dr[key];
                    dr[key] = (p.X + v * Math.Cos(th) * dt, p.Y + v * Math.Sin(th) * dt);
                }
                if (b.TimeStamp < dalsi && k != kroky.Count - 1) continue;
                dalsi = b.TimeStamp.AddSeconds(1);
                string Rel(string key) { var p = dr[key]; return string.Format(ci, "({0,5:F2};{1,5:F2})", p.X - b.X, p.Y - b.Y); }
                var g = gps.Where(x => Math.Abs((x.T - b.TimeStamp).TotalSeconds) < 0.5).ToList();
                string gs = g.Count == 0 ? "" : string.Format(ci, "({0,5:F2};{1,5:F2})", g.Average(x => x.X) - b.X, g.Average(x => x.Y) - b.Y);
                Console.WriteLine(string.Format(ci, "  {0,7:F1}   {1,6:F1} {2,6:F1} {3,6:F1} {4,6:F1}   | {5} {6} {7} {8} | {9}",
                    T(b.TimeStamp), Deg(b.Theta), Deg(thG), Deg(thW), Deg(thV), Rel("predikce"), Rel("gyro"), Rel("kola"), Rel("VN100"), gs));
            }
        }
    }
}
