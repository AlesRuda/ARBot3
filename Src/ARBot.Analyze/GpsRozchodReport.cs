using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ARBot.Common.Devices;
using ARBot.Common.Diagnostics;
using ARBot.Common.Fusion;
using ARBot.Common.Logs;
using ARBot.Common.Models;

namespace ARBot.Analyze
{
    /// <summary>
    /// <b>Rozchod GPS s pozou ze zaznamu</b> (prikaz <c>gpsrozchod</c>, tema <c>lok-gps-rozchod-s-pozou</c>):
    /// prehraje <see cref="GpsDivergenceDetector"/> — TYTEZ kod jako runtime — nad <c>GPSState</c>
    /// a <c>RobotStateMsg</c> ze zaznamu a vypise rozdeleni medianu rozdilu fix - poza (za jizdy
    /// a ve stani), epizody alarmu a hlasky do Trace. <c>--sweep=</c> zkusi vic prahu najednou,
    /// <c>--vnes=</c> pricte k fixum od zadaneho casu staly posun (zkouska soubezne ulice: za jak
    /// dlouho alarm prijde).
    ///
    /// <para>GPS se prevadi do runtimove ENU pres pocatek z <see cref="MapMsg"/> (tataz definice jako
    /// runtime, viz <c>PoseGpsReport</c>); brana kvality fixu (<c>gpsminsat=</c>, <c>gpsmaxdop=</c>)
    /// je ze zaznamu. Zaznam bez mapy se nevyhodnoti.</para>
    /// </summary>
    public static class GpsRozchodReport
    {
        private static readonly CultureInfo Ci = CultureInfo.InvariantCulture;

        private sealed class Vysledek
        {
            public readonly List<(DateTime T, string Text)> Radky = new List<(DateTime, string)>();
            public readonly List<(DateTime T, double Dist, double Along, double Cross, double Dop, double V)> Body =
                new List<(DateTime, double, double, double, double, double)>();
            public int Epizody;
            public double AktivniSec;
        }

        /// <summary>
        /// Prehraje hlidac nad zaznamem <paramref name="rec"/> s prahy <paramref name="zakl"/>;
        /// <paramref name="sweep"/> = carkou oddelene prahy zacatku [m] k porovnani,
        /// <paramref name="vnesM"/> &gt; 0 = staly posun fixu od <paramref name="vnesOdSec"/> smerem
        /// <paramref name="vnesAzDeg"/> (ENU, matematicky). Posledni radek <c>SOUHRN;...</c> je pro skripty.
        /// </summary>
        public static void Run(RecordFile rec, string jmeno, GpsDivergenceConfig zakl, string sweep,
                               double vnesM, double vnesOdSec, double vnesAzDeg, int vypis)
        {
            var konf = LogConfig.Read(rec);
            var f = new FusionConfig();
            f.GpsMaxDop = konf.Num("gpsmaxdop") ?? f.GpsMaxDop;
            f.GpsMinSatellites = (int)Math.Round(konf.Num("gpsminsat") ?? f.GpsMinSatellites);

            var msgs = new List<Message>();
            MapMsg map = null;
            foreach (var e in rec.Index)
            {
                if (e.MsgName != "Map" && e.MsgName != "GPSState" && e.MsgName != "RobotStateMsg") continue;
                var m = rec.Read(e);
                if (m is MapMsg mm) { map ??= mm; continue; }
                if (m != null) msgs.Add(m);
            }
            if (map == null) { Console.WriteLine($"SOUHRN;{jmeno};bez mapy"); return; }
            f.GeoReference = map.BuildOrigin();

            DateTime t0 = msgs.Count > 0 ? Cas(msgs[0]) : default;
            int nGps = msgs.Count(m => m is GPSState), nSt = msgs.Count(m => m is RobotStateMsg);
            int nPrijato = msgs.OfType<GPSState>().Count(g => ARBot.Common.Runtime.DefaultMeasurementMapper.PositionRejectReason(g, f) == null);
            Console.WriteLine(string.Format(Ci, "Zaznam {0}: mapa {1}, GPSState {2} (brana pusti {3}; gpsminsat={4}, gpsmaxdop={5}), RobotStateMsg {6}",
                jmeno, map.Name, nGps, nPrijato, f.GpsMinSatellites, f.GpsMaxDop, nSt));

            if (vnesM != 0)
            {
                // Staly posun fixu od casu vnesOdSec: soubezna ulice nebo posun mapy, ktery fuze neopravi.
                double az = vnesAzDeg * Math.PI / 180, ox = vnesM * Math.Cos(az), oy = vnesM * Math.Sin(az);
                foreach (var g in msgs.OfType<GPSState>())
                {
                    if ((g.TimeStamp - t0).TotalSeconds < vnesOdSec) continue;
                    var p = f.GeoReference.ToLocal(g.Latitude, g.Longitude);
                    var lla = f.GeoReference.ToLLA(p.X + ox, p.Y + oy);
                    g.Latitude = lla.Latitude;
                    g.Longitude = lla.Longitude;
                }
                Console.WriteLine(string.Format(Ci, "VNESENO: posun fixu {0:F1} m smerem {1:F0} deg (ENU) od {2:F0} s", vnesM, vnesAzDeg, vnesOdSec));
            }

            Console.WriteLine(string.Format(Ci,
                "prahy: okno {0} s, min. {1} fixu / {2} s, zacatek nad max({3} m; {4} m x DOP) {5} s, konec pod {6} x prah {7} s, skok pozy {8} m",
                zakl.WindowSec, zakl.MinSamples, zakl.MinSpanSec, zakl.OnM, zakl.OnPerDopM, zakl.OnSec, zakl.OffRatio, zakl.OffSec, zakl.JumpResetM));
            Console.WriteLine();

            var v0 = Prehraj(zakl, f, msgs);

            Console.WriteLine("1) MEDIAN ROZDILU GPS - POZA (okno " + zakl.WindowSec.ToString(Ci) + " s), vyhodnocena okna");
            Rozdeleni("   za jizdy (|v| > 0,3 m/s)", v0.Body.Where(b => Math.Abs(b.V) > 0.3).ToList());
            Rozdeleni("   ve stani (|v| <= 0,3)   ", v0.Body.Where(b => Math.Abs(b.V) <= 0.3).ToList());
            Rozdeleni("   vse                     ", v0.Body);
            if (v0.Body.Count > 0)
            {
                Console.WriteLine("   po minutach (max medianu v minute; podelne/pricne v tom okamziku):");
                foreach (var g in v0.Body.GroupBy(b => (int)((b.T - t0).TotalSeconds / 60)).OrderBy(g => g.Key))
                {
                    var mx = g.OrderByDescending(b => b.Dist).First();
                    Console.WriteLine(string.Format(Ci, "     {0,3}. min ({1:HH:mm}): max {2,6:F1} m  podelne {3,6:F1}  pricne {4,6:F1}  DOP {5,4:F1}  v {6,4:F2}",
                        g.Key, mx.T, mx.Dist, mx.Along, mx.Cross, mx.Dop, mx.V));
                }
            }
            Console.WriteLine();

            Console.WriteLine(string.Format(Ci, "2) EPIZODY ALARMU (vychozi prahy): {0}, celkem {1:F0} s", v0.Epizody, v0.AktivniSec));
            foreach (var r in v0.Radky.Take(vypis))
                Console.WriteLine(string.Format(Ci, "   {0:HH:mm:ss} (+{1,6:F0} s) {2}", r.T, (r.T - t0).TotalSeconds, r.Text));
            if (v0.Radky.Count > vypis) Console.WriteLine($"   ... a dalsich {v0.Radky.Count - vypis}");
            Console.WriteLine();

            var prahy = (sweep ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries)
                                               .Select(s => double.Parse(s, Ci)).ToList();
            if (prahy.Count > 0)
            {
                Console.WriteLine("3) VARIANTY PRAHU ZACATKU (ostatni vychozi): prah [m] -> epizody / s alarmu");
                foreach (double p in prahy)
                {
                    var c = Kopie(zakl); c.OnM = p;
                    var v = Prehraj(c, f, msgs);
                    Console.WriteLine(string.Format(Ci, "   OnM {0,5:F1}: {1,3} epizod, {2,6:F0} s", p, v.Epizody, v.AktivniSec));
                    Console.WriteLine(string.Format(Ci, "SWEEP;{0};{1};{2};{3:F0}", jmeno, p, v.Epizody, v.AktivniSec));
                }
                Console.WriteLine();
            }

            var jizda = v0.Body.Where(b => Math.Abs(b.V) > 0.3).Select(b => b.Dist).OrderBy(x => x).ToList();
            var stani = v0.Body.Where(b => Math.Abs(b.V) <= 0.3).Select(b => b.Dist).OrderBy(x => x).ToList();
            Console.WriteLine(string.Format(Ci, "SOUHRN;{0};oken {1};jizda p50 {2:F2} p90 {3:F2} p99 {4:F2} max {5:F2};stani p50 {6:F2} p90 {7:F2} max {8:F2};epizod {9};alarm {10:F0} s",
                jmeno, v0.Body.Count, Q(jizda, 0.5), Q(jizda, 0.9), Q(jizda, 0.99), jizda.Count > 0 ? jizda[^1] : double.NaN,
                Q(stani, 0.5), Q(stani, 0.9), stani.Count > 0 ? stani[^1] : double.NaN, v0.Epizody, v0.AktivniSec));
        }

        private static Vysledek Prehraj(GpsDivergenceConfig c, FusionConfig f, List<Message> msgs)
        {
            var det = new GpsDivergenceDetector(f, c);
            var vys = new Vysledek();
            var lines = new List<string>();
            double v = 0;
            DateTime posledni = default, zacatek = default;
            bool bylo = false;
            foreach (var m in msgs)
            {
                if (m is RobotStateMsg s) v = s.V;
                lines.Clear();
                det.Feed(m, lines);
                foreach (var l in lines) vys.Radky.Add((det.LastEval, l));
                if (det.LastEval != posledni)
                {
                    posledni = det.LastEval;
                    var r = det.Reading(posledni);
                    if (r.Valid) vys.Body.Add((posledni, r.DistM, r.AlongM, r.CrossM, r.Dop, v));
                }
                if (det.Active && !bylo) { vys.Epizody++; zacatek = det.LastEval; }
                if (!det.Active && bylo) vys.AktivniSec += (det.LastEval - zacatek).TotalSeconds;
                bylo = det.Active;
            }
            if (bylo) vys.AktivniSec += (det.LastEval - zacatek).TotalSeconds;
            return vys;
        }

        private static void Rozdeleni(string nadpis, List<(DateTime T, double Dist, double Along, double Cross, double Dop, double V)> b)
        {
            if (b.Count == 0) { Console.WriteLine(nadpis + ": zadna okna"); return; }
            var d = b.Select(x => x.Dist).OrderBy(x => x).ToList();
            var a = b.Select(x => Math.Abs(x.Along)).OrderBy(x => x).ToList();
            var c = b.Select(x => Math.Abs(x.Cross)).OrderBy(x => x).ToList();
            Console.WriteLine(string.Format(Ci, "{0}: n {1,6}  |d| p50 {2,5:F2} p90 {3,5:F2} p99 {4,5:F2} max {5,6:F2} m   |podelne| p90 {6,5:F2}  |pricne| p90 {7,5:F2}",
                nadpis, b.Count, Q(d, 0.5), Q(d, 0.9), Q(d, 0.99), d[^1], Q(a, 0.9), Q(c, 0.9)));
        }

        private static double Q(List<double> s, double q)
        {
            if (s.Count == 0) return double.NaN;
            return s[Math.Clamp((int)Math.Floor(q * (s.Count - 1)), 0, s.Count - 1)];
        }

        private static DateTime Cas(Message m) => m switch
        {
            GPSState g => g.TimeStamp,
            RobotStateMsg s => s.TimeStamp,
            _ => default,
        };

        private static GpsDivergenceConfig Kopie(GpsDivergenceConfig z) => new GpsDivergenceConfig
        {
            WindowSec = z.WindowSec, MinSamples = z.MinSamples, MinSpanSec = z.MinSpanSec, OnM = z.OnM,
            OnPerDopM = z.OnPerDopM, OnSec = z.OnSec, OffRatio = z.OffRatio, OffSec = z.OffSec,
            JumpResetM = z.JumpResetM, HoldAfterResetSec = z.HoldAfterResetSec, MaxPoseGapSec = z.MaxPoseGapSec,
            MaxPendingSec = z.MaxPendingSec, StaleSec = z.StaleSec,
        };
    }
}
