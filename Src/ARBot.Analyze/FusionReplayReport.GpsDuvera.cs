using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ARBot.Common.Devices;
using ARBot.Common.Diagnostics;
using ARBot.Common.Fusion;
using ARBot.Common.Logs;
using ARBot.Common.Models;
using ARBot.Common.Runtime;

namespace ARBot.Analyze
{
    public static partial class FusionReplayReport
    {
        /// <summary>
        /// <b>Strop prinosu vetsi duvery v GPS polohu</b> (<c>gpsduvera</c>, dotaz autora 25. 11. 2026: „bias
        /// polohy GPS by umoznil zvednout duveru v GPS a jemneji merit polohu pri jizde“). Pred zavedenim
        /// stavu chyby GPS (faze 3, doc/plan-ekf-faze3-gps.md) se zmeri, co da uz samotne zvyseni duvery:
        /// fuze se prehraje s <c>gpsposstd</c> 30 (dnes) / 10 / 3, s poctivejsim sumem kol
        /// (<see cref="FusionConfig.OdoSpeedStd"/> 0,25 m/s misto 0,05 — dnes filtr veri, ze drahu zna na
        /// ~4 cm za minutu, a prirustky GPS by skoncily v chybovem stavu misto v poze) a s biasem
        /// kompasu, kazda s koridorem i bez nej. Pokud ani silna GPS pricne nepomuze, stav ε nepomuze taky.
        /// Varianty "fs" navic ve stani (podle kol) GPS polohu nedostanou — levna nahrada toho, co by ve
        /// stani udelal stav chyby GPS.
        ///
        /// <para><b>Odometrie s opravenymi razitky</b> (emulace casu jednotky, <c>FixOdometryTiming</c>,
        /// tentyz kod jako <c>predstih</c>): zaznamy pred 9afb50c nadsazuji drahu z kol o ~1,9 %, dnesni
        /// binarka ne. Bez opravy by podelne vysledky meril artefakt.</para>
        ///
        /// <para><b>Meritka</b> (pravda neexistuje, proto nekolik nezavislych):</para>
        /// <list type="number">
        ///   <item><b>Kamera − mapa pricne:</b> pricna poloha z kamer vuci okrajum cesty (na poze nezavisi)
        ///   proti pricne poloze pozy varianty vuci ose hrany mapy, na cyklech s prijatym koridorem.
        ///   Nezavisle jen u variant BEZ koridoru; u S je koridor vstupem.</item>
        ///   <item><b>Od osy site</b> a podil mimo polovinu sirky cesty (robot jede po ceste).</item>
        ///   <item><b>Opakovany pruchod</b> tymz mistem (konzistence pozy).</item>
        ///   <item><b>Stani:</b> robot stoji (|v| &lt; 0,02 m/s podle zaznamu aspon 30 s), kazdy pohyb pozy je
        ///   chyba — cena duvery v GPS, jejiz chyba je korelovana desitky sekund.</item>
        ///   <item><b>Kurz proti kurzu z koridoru</b> (jen BEZ).</item>
        ///   <item>|poza − GPS| celkem, pricne a podelne — neni nezavisle (GPS je vstup), jen pro orientaci.</item>
        /// </list>
        /// <para>Strojove radky <c>GD|jizda|varianta|meritko|n|p50|p90|navic</c>, souhrn
        /// doc/skripty/gpsduvera/souhrn.py.</para>
        /// </summary>
        public static void RunGpsTrust(RecordFile rec, string jmeno, string mapOverride, double maxEdgeArg, string setText,
                                       string varianty = null)
        {
            var ctx = Prepare(rec, mapOverride, maxEdgeArg, setText);
            if (ctx == null) return;
            var (c, origin, net, maxEdge, roadWidth) = (ctx.C, ctx.Origin, ctx.Net, ctx.MaxEdge, ctx.RoadWidth);
            var recorded = ctx.Recorded;
            var msgs = FixOdometryTiming(ctx.Msgs);
            bool opraveno = msgs != null;
            msgs ??= ctx.Msgs;
            Console.WriteLine(opraveno ? "odometrie: razitka opravena emulaci casu jednotky"
                                       : "odometrie: BEZ opravy razitek (zaznam uz nese cas jednotky, nebo oprava nesla)");

            var fbase = BuildFusionConfig(c, origin);
            var gpsOk = msgs.OfType<GPSState>().Where(g => g.IsFixed && DefaultMeasurementMapper.PositionRejectReason(g, fbase) == null)
                            .OrderBy(g => g.TimeStamp).ToList();
            var gpsLocal = gpsOk.Select(g => { var p = origin.ToLocal(g.Latitude, g.Longitude); return (T: g.TimeStamp, X: (double)p.X, Y: (double)p.Y); }).ToList();
            var kor = ctx.Msgs.OfType<RoadCorridorMsg>().Where(k => k.FixReason == 0 && k.HasPose).OrderBy(k => k.TimeStamp).ToList();
            var moving = new HashSet<DateTime>(recorded.Where(s => Math.Abs(s.V) > 0.2).Select(s => s.T));
            // Cykly koridoru jen za jizdy (nejblizsi zaznamenany stav do 0,2 s jede).
            var korJizda = kor.Where(k => NearestMoving(recorded, k.TimeStamp)).ToList();
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "gpsposstd ze zaznamu {0}; GPS fixu {1}; prijatych cyklu koridoru {2} (za jizdy {3}); vzorku za jizdy {4}",
                fbase.GpsPosStd, gpsOk.Count, kor.Count, korJizda.Count, moving.Count));
            if (moving.Count < 300) { Console.WriteLine("malo jizdy"); return; }

            const double OdoPoctive = 0.25;
            // "fs" = GPS poloha se ve stani nebere (levna nahrada stavu chyby GPS: ve stani chybu GPS nikdo
            // neodlisi od pohybu, viz V0fs ve specifikaci faze 3). Stani podle kol jako by ho videl runtime:
            // vsechny vzorky kol za posledni 1 s pod 0,02 m/s.
            var kolaT = msgs.OfType<MotorStateBase>().Where(m => m.HasMeasurement)
                            .Select(m => (T: m.TimeStamp, V: Math.Max(Math.Abs(m.LeftWheelSpeed), Math.Abs(m.RightWheelSpeed))))
                            .OrderBy(x => x.T).ToList();
            bool Stoji(DateTime t)
            {
                int lo = 0, hi = kolaT.Count - 1, k = -1;
                while (lo <= hi) { int m = (lo + hi) / 2; if (kolaT[m].T <= t) { k = m; lo = m + 1; } else hi = m - 1; }
                if (k < 0 || (t - kolaT[k].T).TotalSeconds > 0.2) return false;
                for (int i = k; i >= 0 && (t - kolaT[i].T).TotalSeconds <= 1.0; i--)
                    if (kolaT[i].V >= 0.02) return false;
                return true;
            }
            Func<IMeasurement, bool> bezGpsVeStani = m => !(m.Source == "GPS/position" && Stoji(m.TimeStamp));
            var defs = new List<(string Name, Action<FusionConfig> Tweak, Func<IMeasurement, bool> Keep)>
            {
                ("dnes", null, null),
                ("G10", f => f.GpsPosStd = 10, null),
                ("G3", f => f.GpsPosStd = 3, null),
                ("G3o", f => { f.GpsPosStd = 3; f.OdoSpeedStd = OdoPoctive; }, null),
                ("dnes+bc", f => f.CompassBiasState = true, null),
                ("G3o+bc", f => { f.GpsPosStd = 3; f.OdoSpeedStd = OdoPoctive; f.CompassBiasState = true; }, null),
                ("G10fs", f => f.GpsPosStd = 10, bezGpsVeStani),
                ("G3fs", f => f.GpsPosStd = 3, bezGpsVeStani),
                ("G3fs+bc", f => { f.GpsPosStd = 3; f.CompassBiasState = true; }, bezGpsVeStani),
                // Presna podoba levneho kroku (26. 11. 2026): za jizdy gpsposstdmoving, ve stani gpsposstd ze
                // zaznamu (30). Rozhoduje mapper (DefaultMeasurementMapper.JedeProGps), ne emulace.
                ("G10m", f => f.GpsPosStdMoving = 10, null),
                ("G5m", f => f.GpsPosStdMoving = 5, null),
                ("G10m+bc", f => { f.GpsPosStdMoving = 10; f.CompassBiasState = true; }, null),
                ("G10m+di", f => { f.GpsPosStdMoving = 10; f.GpsInitStdByDop = true; }, null),
            };
            if (!string.IsNullOrWhiteSpace(varianty))
            {
                var chci = new HashSet<string>(varianty.Split(',').Select(x => x.Trim()), StringComparer.Ordinal);
                defs = defs.Where(d => chci.Contains(d.Name)).ToList();
                Console.WriteLine("varianty: " + string.Join(", ", defs.Select(d => d.Name)));
            }
            var runs = new List<(string Name, bool S, List<Sample> Samples, List<(DateTime T, double X, double Y)> Depo)>();
            foreach (var d in defs)
                foreach (bool s in new[] { true, false })
                {
                    var rv = RunVariant(d.Name, s, c, origin, net, maxEdge, msgs, keep: d.Keep, tweak: d.Tweak);
                    runs.Add((d.Name + (s ? " S" : " BEZ"), s, rv.Samples, rv.DepotInits));
                }

            // Stani: souvisle useky |v| < 0,02 m/s aspon 30 s (prvnich 5 s se vynecha).
            var stani = new List<(DateTime A, DateTime B)>();
            {
                DateTime? od = null; DateTime prev = default;
                foreach (var s in recorded)
                {
                    bool st = Math.Abs(s.V) < 0.02;
                    if (st && od == null) od = s.T;
                    if (!st && od != null)
                    {
                        if ((prev - od.Value).TotalSeconds >= 35) stani.Add((od.Value.AddSeconds(5), prev));
                        od = null;
                    }
                    prev = s.T;
                }
                if (od != null && (prev - od.Value).TotalSeconds >= 35) stani.Add((od.Value.AddSeconds(5), prev));
            }
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "useku stani >= 30 s: {0} ({1:F0} s celkem)",
                stani.Count, stani.Sum(u => (u.B - u.A).TotalSeconds)));
            // Konce stani aspon 10 s, po kterych robot do 3 s jede (skok po rozjezdu).
            var rozjezdy = new List<DateTime>();
            {
                DateTime? od = null; DateTime prev = default;
                foreach (var s in recorded)
                {
                    bool st = Math.Abs(s.V) < 0.02;
                    if (st && od == null) od = s.T;
                    if (!st && od != null)
                    {
                        if ((prev - od.Value).TotalSeconds >= 10 && NearestMoving(recorded, prev.AddSeconds(3))) rozjezdy.Add(prev);
                        od = null;
                    }
                    prev = s.T;
                }
            }
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "rozjezdu po stani >= 10 s: {0}", rozjezdy.Count));
            var gpsMsgs = msgs.OfType<GPSState>().OrderBy(g => g.TimeStamp).ToList();

            void Radek(string var, string met, Stats st, string navic = "")
            {
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "   {0,-14} {1,-22} n {2,6}  p50 {3,7:F3}  p90 {4,7:F3}  {5}",
                    var, met, st.Count, st.Median, st.Percentile(90), navic));
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "GD|{0}|{1}|{2}|{3}|{4:F4}|{5:F4}|{6}",
                    jmeno, var, met, st.Count, st.Median, st.Percentile(90), navic));
            }
            // Jedno cislo (podil, pocet): p50 = p90 = hodnota, n = pocet podkladu.
            void RadekCislo(string var, string met, int n, double hodnota)
            {
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "   {0,-14} {1,-22} n {2,6}  hodnota {3,8:F3}",
                    var, met, n, hodnota));
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "GD|{0}|{1}|{2}|{3}|{4:F4}|{4:F4}|",
                    jmeno, var, met, n, hodnota));
            }

            Console.WriteLine();
            Console.WriteLine("MERITKA (za jizdy |v| > 0,2 m/s podle zaznamu; stani zvlast)");
            foreach (var (name, sKor, samples, depo) in runs)
            {
                var mv = samples.Where(x => moving.Contains(x.T)).ToList();

                // 1) kamera − mapa pricne; navic jen cykly, kde zaznamenany kurz souhlasi s koridorem
                //    do 20° (jinak je pricna poloha z kamer v jine soustave nez osa hrany), a zvlast
                //    oboustranny koridor a jedna hrana (ta nese sirku z odhadu nebo z mapy).
                var km = new Stats("kamera-mapa"); var kmz = new Stats("kamera-mapa so znamenkem");
                var kmh = new Stats("hd<20"); var kmo = new Stats("obe"); var kmj = new Stats("jedna");
                foreach (var k in korJizda)
                {
                    double lcam = k.SingleSide == 0 ? k.Lateral : k.SingleLateral;
                    if (!double.IsFinite(lcam) || !TryPoseAt(samples, k.TimeStamp, out var q)) continue;
                    double az = k.PoseTheta + k.MapHeadingRelRad;
                    double nx = -Math.Sin(az), ny = Math.Cos(az);
                    double mapLat = k.MapLateral + (q.X - k.PoseX) * nx + (q.Y - k.PoseY) * ny;
                    double d = lcam - mapLat;
                    km.Add(Math.Abs(d)); kmz.Add(d);
                    if (!(Math.Abs(k.HeadingDisagreementRad) < 20 * Math.PI / 180)) continue;
                    kmh.Add(Math.Abs(d));
                    (k.SingleSide == 0 ? kmo : kmj).Add(Math.Abs(d));
                }
                Radek(name, "kamera-mapa pricne", km, string.Format(CultureInfo.InvariantCulture, "p50se {0:F3}", kmz.Median));
                Radek(name, "kamera-mapa hd20", kmh);
                Radek(name, "kamera-mapa obe hd20", kmo);
                Radek(name, "kamera-mapa jedna hd20", kmj);

                // 2) od osy site
                var road = RoadMetrics(net, origin, roadWidth, mv);
                Radek(name, "od osy site", road.D, string.Format(CultureInfo.InvariantCulture, "mimo {0:F2}%", road.OverHalf));
                RadekCislo(name, "od osy nad 2 m %", road.D.Count, road.Over2);

                // 3) opakovany pruchod
                Radek(name, "opakovany pruchod", Revisit(mv, 60));

                // 4) stani: drift [m/min], max vychylka [m] po usecich - az po inicializaci polohy (prvni
                //    vzorek mimo pocatek) a po inicializaci z depa (teleport) s odstupem 5 s.
                var drift = new Stats("drift"); var vych = new Stats("vychylka");
                DateTime init = samples.FirstOrDefault(x => x.X != 0 || x.Y != 0).T;
                foreach (var (a0, b) in stani)
                {
                    var a = a0;
                    if (init != default && a < init.AddSeconds(5)) a = init.AddSeconds(5);
                    foreach (var di in depo) if (di.T.AddSeconds(5) > a && di.T <= b) a = di.T.AddSeconds(5);
                    if ((b - a).TotalSeconds < 20) continue;
                    var u = samples.Where(x => x.T >= a && x.T <= b).ToList();
                    if (u.Count < 10) continue;
                    double min = (u[^1].T - u[0].T).TotalMinutes;
                    double dx = u[^1].X - u[0].X, dy = u[^1].Y - u[0].Y;
                    drift.Add(Math.Sqrt(dx * dx + dy * dy) / Math.Max(min, 0.5));
                    vych.Add(u.Max(x => Math.Sqrt(Sq(x.X - u[0].X) + Sq(x.Y - u[0].Y))));
                }
                Radek(name, "stani drift m/min", drift);
                Radek(name, "stani vychylka m", vych);

                // 4b) skok po rozjezdu: korekce pozy proti odometricke poze (integral fuzovanych v, ω,
                //     mimo update) za prvnich 10 s po konci stani — co do pozy vnesla GPS a koridor.
                //     Odometricka poza ma vlastni pocatek a otoceni (nezacina v kurzu sveta), proto se
                //     jeji posun otoci o rozdil kurzu na zacatku okna; prosty rozdil (p − o) by rostl
                //     s ujetou drahou (prvni verze 26. 11. 2026 tak namerila 3–28 m u vsech variant).
                var skok = new Stats("skok");
                foreach (var tb in rozjezdy)
                {
                    if (!TryPoseAt(samples, tb, out var p0) || !TryPoseAt(samples, tb.AddSeconds(10), out var p1)) continue;
                    if (init != default && tb < init.AddSeconds(5)) continue;
                    double dth = p0.Th - p0.OTh, cs = Math.Cos(dth), sn = Math.Sin(dth);
                    double odx = p1.OX - p0.OX, ody = p1.OY - p0.OY;
                    double ex = (p1.X - p0.X) - (cs * odx - sn * ody), ey = (p1.Y - p0.Y) - (sn * odx + cs * ody);
                    skok.Add(Math.Sqrt(ex * ex + ey * ey));
                }
                Radek(name, "skok po rozjezdu m", skok);

                // 4c) hlidac rozchodu GPS s pozou (GpsDivergenceDetector, tentyz kod jako runtime) nad pozou
                //     varianty: kolik epizod a jak dlouho by hlasil.
                {
                    var det = new GpsDivergenceDetector(fbase);
                    var lines = new List<string>();
                    int ep = 0; double akt = 0; bool bylo = false; DateTime zac = default;
                    int gi = 0;
                    foreach (var x in samples)
                    {
                        for (; gi < gpsMsgs.Count && gpsMsgs[gi].TimeStamp <= x.T; gi++) { lines.Clear(); det.Feed(gpsMsgs[gi], lines); }
                        lines.Clear();
                        det.Feed(new RobotStateMsg { X = x.X, Y = x.Y, Theta = x.Th, V = x.V, TimeStamp = x.T }, lines);
                        if (det.Active && !bylo) { ep++; zac = det.LastEval; }
                        if (!det.Active && bylo) akt += (det.LastEval - zac).TotalSeconds;
                        bylo = det.Active;
                    }
                    if (bylo) akt += (det.LastEval - zac).TotalSeconds;
                    RadekCislo(name, "rozchod epizod", ep, ep);
                    RadekCislo(name, "rozchod alarm s", ep, akt);
                }

                // 5) kurz proti koridoru (informativne i u S)
                var kk = new Stats("kurz-koridor");
                foreach (var k in korJizda)
                {
                    if (!double.IsFinite(k.HeadingDisagreementRad) || !TryPoseAt(samples, k.TimeStamp, out var q)) continue;
                    double ref_ = k.PoseTheta - k.HeadingDisagreementRad;
                    kk.Add(Math.Abs(Wrap(q.Th - ref_)) * 180 / Math.PI);
                }
                Radek(name, "kurz-koridor deg", kk);

                // 6) |poza − GPS| (neni nezavisle)
                var g = GpsMetrics(mv, gpsLocal);
                Radek(name, "poza-GPS celkem", g.Tot);
                Radek(name, "poza-GPS pricne", g.Lat);
                Radek(name, "poza-GPS podelne", g.Along);
            }
        }
    }
}
