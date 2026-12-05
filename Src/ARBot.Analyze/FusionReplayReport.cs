using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ARBot.Common.Common;
using ARBot.Common.Coordinates;
using ARBot.Common.Devices;
using ARBot.Common.Fusion;
using ARBot.Common.Localization;
using ARBot.Common.Logs;
using ARBot.Common.Maps.OsmNav.Graph;
using ARBot.Common.Maps.OsmNav.Osm;
using ARBot.Common.Models;
using ARBot.Common.Occupancy;
using ARBot.Common.Runtime;

namespace ARBot.Analyze
{
    /// <summary>
    /// <b>Offline A/B hranove lokalizace nad JEDNOU jizdou:</b> prehraje fuzi ze zaznamenanych
    /// senzoru dvakrat — jednou S korekcemi z koridoru, jednou BEZ nich — a obe trajektorie
    /// porovna nezavislymi meritky (odstup od site cest, rozdil od GPS, shoda pri opakovanem
    /// pruchodu). Nahrada za A/B dvema jizdami (<c>corridorsend=false</c> po teze trati), ktere
    /// srovnatelne nejsou: jine svetlo, jina poza, jiny provoz.
    ///
    /// <para><b>Jak:</b> ucinna konfigurace se vycte z logu zaznamu (Info), fuze se sklada jako
    /// v <c>ARBotRuntime.WireRun</c> (FusionConfig + <see cref="DefaultMeasurementMapper"/> +
    /// <see cref="AsyncFusionEngine"/>) a krmi se <b>v poradi indexu</b> (= poradi prichodu do
    /// zaznamu) vsemi <see cref="SensorStateBase"/> zpravami. Koridor se bere ze zprav
    /// <see cref="RoadCorridorMsg"/> (proložení v ramci robotu, obe varianty), ale
    /// <b>prirazeni k hrane a merenie do fuze se PREPOCITAVA proti prehravane poze v case
    /// snimku</b> — kopie logiky <c>CorridorLocalizer.Process / ProcessSingleEdge / Send</c>
    /// (stupen bere <c>CameraFrame</c>, ne hotovy koridor, a produkcni kod se nemeni).</para>
    ///
    /// <para><b>Aproximace:</b> (1) kompenzace pohybu mezi snimky obou kamer uz je v prolozeni
    /// ze zaznamu, tedy s RELATIVNIM pohybem z puvodni fuze (rozdil variant na desetinach sekundy
    /// zanedbatelny); (2) poradi zprav je poradi zapisu do zaznamu, ne presne poradi, v jakem
    /// je videl runtime; (3) dotaz na pozu (RobotStateMsg, koridor) se deje v miste zpravy
    /// v indexu; (4) u mise Robotour se inicializace polohy v depu emuluje ze zpravy
    /// <see cref="MissionMsg"/> (poloha depa, sigma = max(rozptyl fixu, 0,3 m)).</para>
    ///
    /// <para>Pouziti: <c>ARBot.Analyze fusionreplay zaznam.rec [--map=OSM/x.osm]
    /// [--maxedge=8] [--revisit=60] [--set=klic=hodnota;klic=hodnota]</c>. <c>--set</c> prepise
    /// hodnotu z logu (napr. <c>assocfloorlong=3</c> nad jizdou z doby pred nim). <c>--maxedge</c> vychozi podle data binarky v logu
    /// (8 m do 25. 9. 2026 vcetne, pak nekonecno).</para>
    /// </summary>
    public static partial class FusionReplayReport
    {
        private struct Sample
        {
            public DateTime T;
            public double X, Y, Th, V;
            /// <summary>Sigma polohy PODEL kurzu z kovariance filtru [m]; NaN = neni.</summary>
            public double SigmaAlong;
            /// <summary>Odometricka poza z prehravane fuze (blok 10); u zaznamu se neplni.</summary>
            public double OX, OY, OTh;
            /// <summary>Bias gyra z fuze a jeho sigma [rad/s] (<c>chybyab</c>); NaN = stav ho nema.</summary>
            public double Bg, BgStd;
            /// <summary>Bias kompasu z fuze a jeho sigma [rad] (<c>kompasab</c>); NaN = stav ho nema.</summary>
            public double Bc, BcStd;
        }

        private sealed class Emitted
        {
            public DateTime T;
            public bool Heading;
            public double Z, Sigma;
            /// <summary>Normala hrany (pricne merenie) a limit kroku; NaN = bez limitu.</summary>
            public double NX, NY, MaxStep = double.NaN;
            /// <summary>Cesta (OSM way) vitezne hrany a azimut jejiho useku mod pi [rad] (M4/M8 v
            /// <c>kompasab</c>; normala je orientovana podle kurzu, takze se smer bere bez orientace).</summary>
            public long WayId;
            public double SegAz = double.NaN;
            /// <summary>Druh koridoru: <see cref="CorridorSide.None"/> = oboustranny, jinak jedna hrana.</summary>
            public CorridorSide Side;
            /// <summary>Vnesena chyba v <see cref="Z"/> [rad] (<see cref="CorridorReplay.HeadingOffset"/>), jinak 0.</summary>
            public double Offset;
        }

        /// <summary>Ucinek jednoho odeslani koridoru na AKTUALNI pozu (pred / po vlozeni do fuze).</summary>
        private sealed class SendEffect
        {
            public DateTime T, Now;
            public double Perp, Along, DTheta, MaxLat;
        }

        /// <summary>Jedna varianta prehrani.</summary>
        private sealed class Variant
        {
            public string Name;
            public bool Send;
            public AsyncFusionEngine Engine;
            public DefaultMeasurementMapper Mapper;
            public CorridorReplay Corridor;
            public readonly List<Sample> Samples = new List<Sample>();
            public readonly List<(DateTime T, double X, double Y)> DepotInits = new List<(DateTime, double, double)>();
            public readonly List<SendEffect> Effects = new List<SendEffect>();
            public readonly List<FrameCheck> Frames = new List<FrameCheck>();
            public int FramesDropped;
        }

        /// <summary>Snimek kamery v poradi streamu: pred kterou zpravou <c>msgs</c> prisel.</summary>
        private struct FrameMark
        {
            public int Pos;
            public DateTime T;
            public string Name;
        }

        /// <summary>
        /// Poza v case snimku, jak ji vidi <c>LocalNavigator</c> (<c>GetStateAt(frame.TimeStamp)</c>
        /// v miste snimku ve streamu), a verdikt <see cref="PoseJumpDetector"/> postaru (cas pozadu
        /// se nekontroluje) a ponovu.
        /// </summary>
        private sealed class FrameCheck
        {
            public DateTime T;
            public string Name;
            public double Dt, Moved, TurnedDeg, V;
            public bool OldJump, NewJump;
        }

        // ------------------------------------------------------------------ konfigurace z logu

        /// <summary>Ucinna konfigurace z logu: klic -&gt; (hodnota, puvod).</summary>
        internal static Dictionary<string, (string Value, string Origin)> ReadConfig(RecordFile rec, out string version)
        {
            var cfg = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);
            version = null;
            var rx = new Regex(@"^\s+([A-Za-z_0-9]+)=(.*?)\s+\((default|profil|prikazova radka|zvoleno za behu)\)\s*$");
            bool inBlock = false;
            int cizich = 0;
            foreach (var e in rec.Index)
            {
                if (e.MsgName != "Info") continue;
                if (!(rec.Read(e) is Info info)) continue;
                string t = info.Message ?? string.Empty;
                if (version == null && t.StartsWith("ARBot verze:")) version = t;
                if (t.StartsWith("Konfigurace (ucinne hodnoty")) { inBlock = true; continue; }
                if (!inBlock) continue;
                var m = rx.Match(t);
                if (!m.Success)
                {
                    // Do bloku muze vpadnout radek z jineho vlakna (driver, Trace) - blok konci az po
                    // delsi rade cizich radku, ne po prvnim. Do 11. 10. 2026 se cteni na prvnim cizim
                    // radku ukoncilo; od odoratestd= (34. klic ze 115) by to zaznam s 0,3 tise prehralo
                    // s 0,10 (nalez kontroly).
                    if (cfg.Count > 0 && ++cizich > 200) break;
                    continue;
                }
                cizich = 0;
                if (!cfg.ContainsKey(m.Groups[1].Value))
                    cfg[m.Groups[1].Value] = (m.Groups[2].Value.Trim(), m.Groups[3].Value);
            }
            return cfg;
        }

        private static string Get(Dictionary<string, (string Value, string Origin)> c, string key, string fallback)
            => c.TryGetValue(key, out var v) && v.Value != "(nenastaveno)" ? v.Value : fallback;

        private static double GetD(Dictionary<string, (string Value, string Origin)> c, string key, double fallback)
            => double.TryParse(Get(c, key, null), NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : fallback;

        private static bool GetB(Dictionary<string, (string Value, string Origin)> c, string key, bool fallback)
            => bool.TryParse(Get(c, key, null), out bool b) ? b : fallback;

        /// <summary>Nastaveno mimo default? (Runtime prenasi do FusionConfig jen <c>IsSet</c>.)</summary>
        private static bool IsSet(Dictionary<string, (string Value, string Origin)> c, string key)
            => c.TryGetValue(key, out var v) && v.Origin != "default";

        /// <summary>FusionConfig presne jako <c>ARBotRuntime.ApplyGpsQualityParams</c> + <c>ApplyImuHeadingParams</c>
        /// + <c>ApplyOdoRateParam</c> + <c>ApplyErrorStateParams</c> (chybove stavy senzoru; zaznam bez
        /// klice jel bez nich). Ladici konstanty, ktere nejsou parametry, bere z teto binarky.</summary>
        internal static FusionConfig BuildFusionConfig(Dictionary<string, (string Value, string Origin)> c, GeoReference origin)
        {
            var f = new FusionConfig();
            if (IsSet(c, "gpsminsat")) f.GpsMinSatellites = (int)Math.Round(GetD(c, "gpsminsat", f.GpsMinSatellites));
            if (IsSet(c, "gpsmaxdop")) f.GpsMaxDop = GetD(c, "gpsmaxdop", f.GpsMaxDop);
            if (IsSet(c, "gpsposstd")) f.GpsPosStd = GetD(c, "gpsposstd", f.GpsPosStd);
            // gpsposstdmoving= je od 26. 11. 2026 (vychozi 0 = vypnuto); runtime ho prenasi jen IsSet.
            // Do 29. 11. tu chybel, takze jizda s nim by se prehrala bez nej.
            if (IsSet(c, "gpsposstdmoving")) f.GpsPosStdMoving = GetD(c, "gpsposstdmoving", f.GpsPosStdMoving);
            if (IsSet(c, "gpsdopsigma")) f.GpsScaleStdByDop = GetB(c, "gpsdopsigma", f.GpsScaleStdByDop);
            if (IsSet(c, "imuheadingstd")) f.CompassHeadingStdFloor = Conversions.Deg2Rad(GetD(c, "imuheadingstd", 5));
            if (IsSet(c, "imuheadinghz"))
            {
                double hz = GetD(c, "imuheadinghz", 1);
                f.CompassHeadingMinPeriodSec = hz > 0 ? 1.0 / hz : 0.0;
            }
            // odoratestd= vznikl 11. 10. 2026 a zmenil vychozi 0,10 na 0,30. Binarka bez nej jela
            // s 0,10, takze zaznam bez klice se musi prehrat s 0,10 (jinak by prehrani nesedelo na
            // zaznam). Klic, ktery v logu je, plati vzdy - i s puvodem "default" je to hodnota, se
            // kterou robot jel, a pozdejsi zmena vychozi hodnoty na ni nema vliv.
            f.OdoRateStd = c.ContainsKey("odoratestd") ? GetD(c, "odoratestd", f.OdoRateStd) : FusionConfig.OdoRateStdLegacy;
            // Chybove stavy senzoru (24. 11. 2026, vychozi vypnuto): zaznam bez klice jel bez nich.
            f.GyroBiasState = GetB(c, "ekfgyrobias", false);
            f.StillRateStd = GetB(c, "ekfstill", false) ? FusionConfig.StillRateStdDefault : 0;
            f.CompassBiasState = GetB(c, "ekfcompassbias", false);
            // Pojistka biasu kompasu (29. 11. 2026, vychozi true): zaznam bez klice jel bez ni, takze
            // vychozi tady je false - jinak by se varianty s biasem kompasu nad starymi zaznamy
            // (kompasab, kurzmedian, gpsduvera, naklonab) tise zmenily. Pojistku nad nimi zapne
            // --set=ekfcompassalarmdrop=true nebo varianta V1p v kompasab.
            f.CompassBiasAlarmDrop = GetB(c, "ekfcompassalarmdrop", false);
            // Faze 5: totez mapovani jako runtime (TiltParams); zaznam bez klice jel bez naklonu a s VN yaw.
            TiltParams.Apply(f, k => c.TryGetValue(k, out var v) ? v.Value : null);
            f.GeoReference = origin;
            return f;
        }

        /// <summary>CorridorLocalizerConfig presne jako v <c>ARBotRuntime.WireRun</c> (hodnoty z logu).</summary>
        private static CorridorLocalizerConfig BuildCorridorConfig(Dictionary<string, (string Value, string Origin)> c,
                                                                  bool send, double maxEdgeM)
        {
            double hz = GetD(c, "corridorhz", 0);
            var k = new CorridorLocalizerConfig
            {
                SendCorrections = send,
                SigmaLateralExtraM = GetD(c, "corridorstd", 0),
                SigmaHeadingExtraRad = Conversions.Deg2Rad(GetD(c, "corridorheadingstd", 0)),
                MinSendPeriodSec = hz > 0 ? 1.0 / hz : 0,
                SlewRateMps = GetD(c, "corridorslew", 0),
                SlewRateHeadingRadPerSec = Conversions.Deg2Rad(GetD(c, "corridorheadingslew", 0)),
                // Od 29. 9. 2026; starsi zaznam klice nema = robot jel se starym chovanim.
                SeekBackSec = GetD(c, "corridorseekback", 0),
                PositionSlewLimit = GetB(c, "corridorposlimit", false),
                MaxEdgeDistanceM = maxEdgeM,
            };
            k.Association = new EdgeAssociationConfig
            {
                Enabled = GetB(c, "assoc", true),
                Candidates = (int)GetD(c, "assock", 4),
                VetoRad = Conversions.Deg2Rad(GetD(c, "assocveto", 45)),
                SigmaLateralFloorM = GetD(c, "assocfloorlat", 3),
                // Podelny presah je od 29. 9. 2026; starsi zaznam klic nema = robot ho nepocital.
                SigmaLongitudinalFloorM = GetD(c, "assocfloorlong", 0),
                SigmaHeadingFloorRad = Conversions.Deg2Rad(GetD(c, "assocfloorhdg", 10)),
                Chi2Max = GetD(c, "assocchi2", 9.21),
                Chi2Margin = GetD(c, "assocmargin", 4),
            };
            k.Corridor.SingleEdge = GetB(c, "corridorsingle", false);
            k.SingleEdgeWidthStdM = GetD(c, "corridorsinglewidthstd", 1.0);
            return k;
        }

        // ------------------------------------------------------------------ koridor

        /// <summary>
        /// Kopie mapove poloviny <c>CorridorLocalizer</c> (Process za <c>CorridorSource</c>,
        /// ProcessSingleEdge, Send) nad koridorem ze zpravy. Drzi si vlastni odhad sirek
        /// a stav skrceni/limitu kroku — jako stupen v runtime.
        /// </summary>
        private sealed class CorridorReplay
        {
            private readonly RoadNetwork net;
            private readonly GeoReference origin;
            private readonly CorridorLocalizerConfig cfg;
            private readonly RoadWidthEstimator widths;
            private DateTime posledniOdeslani, posledniLimitCas;

            public readonly Dictionary<CorridorFixReason, int> Reasons = new Dictionary<CorridorFixReason, int>();
            public readonly List<Emitted> Out = new List<Emitted>();
            public readonly Stats PoseVsMsg = new Stats("poza pri snimku vs zprava [m]");
            public readonly Stats HdgVsMsg = new Stats("kurz pri snimku vs zprava [deg]");
            /// <summary>|kamera − mapa| pricne u cyklu, ktere dostaly hranu (Ok) [m].</summary>
            public readonly Stats LatDisagree = new Stats("|kamera - mapa| pricne [m]");
            // Prirazeni u prijatych cyklu (lok-koridor-pricna-brana: co pusti chi2, kdyz pricna
            // brana 1,5 m neni): skore viteze, odstup pozy od jeho osy a nejistota polohy z fuze.
            public readonly Stats OkChi2 = new Stats("chi2 viteze (Ok)");
            public readonly Stats OkAxisDist = new Stats("odstup pozy od osy viteze (Ok) [m]");
            public readonly Stats OkPoseSigma = new Stats("sigma polohy z fuze (Ok) [m]");
            /// <summary>Osa vitezne hrany u prijatych cyklu (kolmy prumet pozy + normala) - proti GPS.</summary>
            public readonly List<(DateTime T, double Ax, double Ay, double Nx, double Ny)> OkAxes =
                new List<(DateTime, double, double, double, double)>();

            /// <summary>
            /// Vypis JEDNOHO prirazeni (<c>--dumpassoc=</c>): od tohoto casu prvni prijaty cyklus,
            /// jehoz vitez lezi aspon <see cref="DumpMinAxisDist"/> od pozy. <c>null</c> = nevypisovat.
            /// </summary>
            public DateTime? DumpFrom;
            public double DumpMinAxisDist = 10;
            public AssocDump Dump;
            public GeoReference Origin => origin;
            public RoadNetwork Net => net;
            public CorridorLocalizerConfig Cfg => cfg;
            public int Usable, UsableSingle, ReasonSame, ReasonCompared, Throttled;
            public readonly Dictionary<(CorridorFixReason Rec, CorridorFixReason New), int> ReasonDiff =
                new Dictionary<(CorridorFixReason, CorridorFixReason), int>();

            /// <summary>Posilat pricnou korekci (rozbor: varianta „jen kurz" ji vypne).</summary>
            public bool SendLateral = true;

            /// <summary>
            /// <b>Vnesena chyba kurzu koridoru</b> [rad] podle casu merenia, cesty a azimutu useku (M8 v <c>kompasab</c>):
            /// pricte se k merenemu kurzu pred vlozenim do fuze; <c>null</c> = nic. Znamá odpoved, proti
            /// ktere se meri, kolik chyby reference skonci v biasu kompasu a v kurzu.
            /// </summary>
            public Func<DateTime, long, double, double> HeadingOffset;

            /// <summary>Vnesena chyba jen do kurzu (jako natoceni kamery); jinak se usek pootoci
            /// i pro pricne merenie (jako chyba azimutu v mape).</summary>
            public bool HeadingOffsetOnly;

            /// <summary>Kazdy prijaty cyklus (i ten, ktery skrceni neposle): cas, cesta, azimut useku mod pi,
            /// druh koridoru a kurz, ktery z nej plyne (bez <see cref="HeadingOffset"/>). Pro M8.</summary>
            public readonly List<(DateTime T, long WayId, double SegAz, CorridorSide Side, double Z)> OkCycles =
                new List<(DateTime, long, double, CorridorSide, double)>();

            public CorridorReplay(RoadNetwork net, GeoReference origin, CorridorLocalizerConfig cfg)
            {
                this.net = net; this.origin = origin; this.cfg = cfg;
                widths = new RoadWidthEstimator(cfg.WidthEstimator);
            }

            private void Count(CorridorFixReason r, RoadCorridorMsg m)
            {
                Reasons.TryGetValue(r, out int n); Reasons[r] = n + 1;
                var rec = (CorridorFixReason)m.FixReason;
                ReasonCompared++;
                if (rec == r) ReasonSame++;
                else { ReasonDiff.TryGetValue((rec, r), out int d); ReasonDiff[(rec, r)] = d + 1; }
            }

            public void Process(RoadCorridorMsg m, AsyncFusionEngine engine)
            {
                var rr = (CorridorFixReason)m.FixReason;
                if (rr == CorridorFixReason.NoPair || rr == CorridorFixReason.NoCorridor) return;
                bool two = m.CorridorReason == (byte)CorridorReason.Ok;
                bool single = !two && m.SingleSide != 0;
                if (!two && !single) return;   // NoPose z kompenzace apod. - koridor neni

                RoadCorridor corridor;
                if (two)
                {
                    corridor = new RoadCorridor
                    {
                        Reason = CorridorReason.Ok, Width = m.Width, Lateral = m.Lateral,
                        DirectionRad = m.DirectionRad, SigmaLateral = m.SigmaLateral,
                        SigmaDirectionRad = m.SigmaDirectionRad,
                    };
                    // CorridorSource: robot musi lezet uvnitr koridoru (na poze nezavisle).
                    if (Math.Abs(corridor.Lateral) > corridor.Width / 2 + cfg.MaxOutsideCorridorM)
                    {
                        Count(CorridorFixReason.OutsideCorridor, m);
                        return;
                    }
                }
                else
                {
                    corridor = new RoadCorridor
                    {
                        Reason = (CorridorReason)m.CorridorReason,
                        DirectionRad = m.DirectionRad, SigmaDirectionRad = m.SigmaDirectionRad,
                        SingleSide = (CorridorSide)m.SingleSide, EdgeOffset = m.EdgeOffset, EdgeSigma = m.EdgeSigma,
                    };
                    if (corridor.Reason == CorridorReason.Ok) corridor.Reason = CorridorReason.OneSideOnly;
                }
                Usable++;
                if (single) UsableSingle++;

                var pose = engine.GetStateAt(m.TimeStamp);
                if (pose == null) { Count(CorridorFixReason.NoPose, m); return; }
                if (m.HasPose)
                {
                    PoseVsMsg.Add(Math.Sqrt(Sq(pose.X - m.PoseX) + Sq(pose.Y - m.PoseY)));
                    HdgVsMsg.Add(Math.Abs(Conversions.NormalizeOrientation(pose.Theta - m.PoseTheta)) * 180 / Math.PI);
                }

                var assoc = EdgeAssociator.Associate(net, origin, pose, corridor, cfg.Association,
                                                     cfg.MaxEdgeDistanceM, single ? SingleEdgeWidth : null);
                if (assoc.Result != EdgeAssocResult.Ok)
                {
                    var a0 = assoc.Axis;
                    Count(assoc.Result switch
                    {
                        EdgeAssocResult.Ambiguous => CorridorFixReason.AmbiguousEdge,
                        EdgeAssocResult.NoCandidate => a0.Found && a0.DistanceM > cfg.MaxEdgeDistanceM
                                                       ? CorridorFixReason.EdgeTooFar : CorridorFixReason.EdgeMismatch,
                        _ => CorridorFixReason.NoEdge,
                    }, m);
                    return;
                }
                var axis = assoc.Axis;
                double lateral, sigmaLat;

                if (two)
                {
                    widths.Add(axis.WayId, corridor.Width);
                    bool trusted = widths.TryGetWidth(axis.WayId, out double estimate);
                    double mapW = trusted ? estimate : axis.WidthM;
                    if (!trusted) { Count(CorridorFixReason.WidthNotTrusted, m); return; }
                    if (Math.Abs(corridor.Width - mapW) > cfg.MaxWidthDisagreementM)
                    {
                        Count(CorridorFixReason.WidthDisagreement, m);
                        return;
                    }
                    lateral = corridor.Lateral;
                    sigmaLat = corridor.SigmaLateral;
                }
                else
                {
                    var (w, sw) = SingleEdgeWidth(axis);
                    lateral = corridor.SingleEdgeLateral(w);
                    sigmaLat = Math.Sqrt(corridor.EdgeSigma * corridor.EdgeSigma + sw * sw / 4);
                    if (Math.Abs(lateral) > w / 2 + cfg.MaxOutsideCorridorM + sw)
                    {
                        Count(CorridorFixReason.OutsideCorridor, m);
                        return;
                    }
                }

                Count(CorridorFixReason.Ok, m);
                LatDisagree.Add(Math.Abs(lateral - axis.Lateral));
                OkChi2.Add(assoc.Chi2);
                OkAxisDist.Add(axis.DistanceM);
                OkAxes.Add((m.TimeStamp, axis.AxisX, axis.AxisY, axis.NormalX, axis.NormalY));
                if (Dump == null && DumpFrom is DateTime df && m.TimeStamp >= df && axis.DistanceM >= DumpMinAxisDist)
                    Dump = AssocDump.Build(net, origin, pose, corridor, cfg, single ? SingleEdgeWidth : null,
                                           m.TimeStamp, assoc, single);
                var pc = pose.Covariance;
                if (pc != null && pc.RowCount > EKFModel.IY)
                    OkPoseSigma.Add(Math.Sqrt(0.5 * (pc[EKFModel.IX, EKFModel.IX] + pc[EKFModel.IY, EKFModel.IY])));
                {
                    double dz = Conversions.NormalizeHalfOrientation(axis.HeadingRelRad - corridor.DirectionRad);
                    OkCycles.Add((m.TimeStamp, axis.WayId, SegmentAzimuth(axis), SideOf(corridor),
                                  Conversions.NormalizePrimaryOrientation(pose.Theta, pose.Theta + dz)));
                }
                if (cfg.SendCorrections) Send(engine, m.TimeStamp, pose.Theta, axis, corridor, lateral, sigmaLat);
            }

            private (double WidthM, double StdM) SingleEdgeWidth(RoadAxisMatch axis)
            {
                if (widths.TryGetWidth(axis.WayId, out double learned))
                {
                    double mad = widths.DispersionOf(axis.WayId);
                    double std = double.IsNaN(mad) ? cfg.SingleEdgeLearnedWidthStdFloorM
                                                   : Math.Max(cfg.SingleEdgeLearnedWidthStdFloorM, mad);
                    return (learned, std);
                }
                return (axis.WidthM, cfg.SingleEdgeWidthStdM);
            }

            private void Send(AsyncFusionEngine engine, DateTime t, double poseTheta, RoadAxisMatch a,
                              RoadCorridor c, double lateral, double sigmaLateral)
            {
                if (!VydatMerenie(t)) { Throttled++; return; }
                double gate = Gating.ChiSquareThreshold(1);
                double dt = LimitDt(t);
                double? maxLat = cfg.SlewRateMps > 0 ? cfg.SlewRateMps * dt : (double?)null;
                double? maxHdg = cfg.SlewRateHeadingRadPerSec > 0 ? cfg.SlewRateHeadingRadPerSec * dt : (double?)null;
                if (posledniLimitCas == default || t > posledniLimitCas || JeSeek(t, posledniLimitCas))
                    posledniLimitCas = t;

                // Vnesena chyba mapy (M8): usek pootoceny o offset kolem sveho stredu. Otoci se normala
                // a primka prochazi stredem, takze pricne merenie s kurzem souhlasi jako u skutecne chyby
                // azimutu v mape (jen kurz by odpovidal natoceni kamery a pricny kanal by ho stahoval zpet).
                double segAz = SegmentAzimuth(a);
                double offset = HeadingOffset?.Invoke(t, a.WayId, segAz) ?? 0;
                double nX = a.NormalX, nY = a.NormalY, pX = a.AxisX, pY = a.AxisY;
                if (offset != 0 && !HeadingOffsetOnly)
                {
                    var mid = SegmentMidpoint(a, segAz);
                    if (mid.HasValue) { pX = mid.Value.X; pY = mid.Value.Y; } else MidpointMissing++;
                    double co = Math.Cos(offset), so = Math.Sin(offset);
                    nX = co * a.NormalX - so * a.NormalY;
                    nY = so * a.NormalX + co * a.NormalY;
                }

                if (SendLateral)
                {
                    double value = nX * pX + nY * pY + lateral;
                    double sLat = Nafoukni(sigmaLateral, cfg.SigmaLateralExtraM);
                    engine.Enqueue(new AxisOffsetMeasurement(nX, nY, value, sLat, t, cfg.MeasurementSource)
                    { GateThreshold = gate, GateMode = cfg.GateMode, MaxStep = maxLat,
                      MaxPositionStep = cfg.PositionSlewLimit ? maxLat : null });
                    Out.Add(new Emitted { T = t, Heading = false, Z = value, Sigma = sLat,
                                          NX = nX, NY = nY, MaxStep = maxLat ?? double.NaN,
                                          WayId = a.WayId, SegAz = segAz, Side = SideOf(c), Offset = offset });
                }

                if (cfg.SendHeading)
                {
                    double d = Conversions.NormalizeHalfOrientation(a.HeadingRelRad - c.DirectionRad);
                    double heading = Conversions.NormalizePrimaryOrientation(poseTheta, poseTheta + d);
                    if (offset != 0) heading = Conversions.NormalizeOrientation(heading + offset);
                    double sH = Nafoukni(c.SigmaDirectionRad, cfg.SigmaHeadingExtraRad);
                    engine.Enqueue(new HeadingMeasurement(heading, sH, t, cfg.MeasurementSource)
                    { GateThreshold = gate, GateMode = cfg.GateMode, MaxStep = maxHdg,
                      MaxPositionStep = cfg.PositionSlewLimit ? maxLat : null });
                    Out.Add(new Emitted { T = t, Heading = true, Z = heading, Sigma = sH,
                                          WayId = a.WayId, SegAz = segAz, Side = SideOf(c), Offset = offset });
                }
            }

            private double LimitDt(DateTime t)
            {
                double cap = Math.Max(cfg.SlewDtCapSec, cfg.SlewDtFloorSec);
                if (posledniLimitCas == default || JeSeek(t, posledniLimitCas)) return cap;
                double dt = (t - posledniLimitCas).TotalSeconds;
                return Math.Min(cap, Math.Max(cfg.SlewDtFloorSec, dt));
            }

            private bool JeSeek(DateTime t, DateTime posledni) => (posledni - t).TotalSeconds > cfg.SeekBackSec;

            /// <summary>Kolikrat se k vnesene chybe nenasel stred useku (pootoceni pak kolem bodu prumetu).</summary>
            public int MidpointMissing;

            /// <summary>
            /// Stred useku, ke kteremu patri osa <paramref name="a"/> (lokalni ENU [m]): hrana tehoz way,
            /// azimut do 0,3° (mod pi), bod prumetu do 0,3 m od primky, a z takovych ta, za jejimz koncem
            /// lezi nejmene. <c>RoadAxisMatch</c> hranu nenese, proto se hleda zpet.
            /// </summary>
            private (double X, double Y)? SegmentMidpoint(RoadAxisMatch a, double segAz)
            {
                (double X, double Y)? best = null; double bestOver = double.PositiveInfinity;
                foreach (var e in net.Edges)
                {
                    if (e.WayId != a.WayId) continue;
                    var p0 = origin.ToLocal(e.From.Location); var p1 = origin.ToLocal(e.To.Location);
                    double ex = p1.X - p0.X, ey = p1.Y - p0.Y, len = Math.Sqrt(ex * ex + ey * ey);
                    if (len < 1e-6) continue;
                    double az = Math.Atan2(ey, ex); if (az < 0) az += Math.PI; if (az >= Math.PI) az -= Math.PI;
                    if (Math.Abs(Conversions.NormalizeHalfOrientation(az - segAz)) > Deg(0.3)) continue;
                    ex /= len; ey /= len;
                    double ux = a.AxisX - p0.X, uy = a.AxisY - p0.Y;
                    if (Math.Abs(-ey * ux + ex * uy) > 0.3) continue;
                    double along = ex * ux + ey * uy;
                    double over = along < 0 ? -along : along > len ? along - len : 0;
                    if (over < bestOver) { bestOver = over; best = ((p0.X + p1.X) / 2, (p0.Y + p1.Y) / 2); }
                }
                return best;
            }

            /// <summary>Azimut useku mod pi [rad] z leve normaly: (nx, ny) = (-ey, ex), tedy (ex, ey) = (ny, -nx).
            /// Normala je orientovana podle kurzu robotu, proto bez orientace.</summary>
            private static double SegmentAzimuth(RoadAxisMatch a)
            {
                double az = Math.Atan2(-a.NormalX, a.NormalY);
                if (az < 0) az += Math.PI;
                if (az >= Math.PI) az -= Math.PI;
                return az;
            }

            private static CorridorSide SideOf(RoadCorridor c)
                => c.Reason == CorridorReason.Ok ? CorridorSide.None : c.SingleSide;

            private static double Nafoukni(double sigma, double prirazek)
                => prirazek > 0 ? Math.Sqrt(sigma * sigma + prirazek * prirazek) : sigma;

            private bool VydatMerenie(DateTime t)
            {
                double perioda = cfg.MinSendPeriodSec;
                if (!(perioda > 0)) return true;
                if (posledniOdeslani == default || JeSeek(t, posledniOdeslani)) { posledniOdeslani = t; return true; }
                if ((t - posledniOdeslani).TotalSeconds + 1e-9 < perioda) return false;
                posledniOdeslani = t;
                return true;
            }
        }

        private static double Sq(double x) => x * x;

        // ------------------------------------------------------------------ hlavni beh

        /// <summary>Spolecna priprava prehravani: konfigurace z logu, mapa, pocatek a zpravy v poradi indexu.</summary>
        private sealed class Ctx
        {
            public Dictionary<string, (string Value, string Origin)> C;
            public GeoReference Origin;
            public RoadNetwork Net;
            public double MaxEdge, RoadWidth;
            public List<Message> Msgs;
            public List<FrameMark> Frames;
            public List<Sample> Recorded;
        }

        // ------------------------------------------------------------------ A/B kompasu

        /// <summary>
        /// <b>A/B podlahy a skrceni kurzu z kompasu nad JEDNOU jizdou</b> (<c>lok-kompas-sigma-podlaha</c>).
        /// Fuze se prehraje ze zaznamenanych senzoru ve ctyrech variantach kompasu — podlaha sigmy
        /// <c>imuheadingstd</c> 5° / 0 (0 = jen <c>YprU</c> ze senzoru) krat skrceni
        /// <c>imuheadinghz</c> 1 Hz / 0 (neomezeno) — a kazda S korekcemi z koridoru (jak jelo) i BEZ nich
        /// (koridor kurz zamyka na azimut hrany a ucinek kompasu by schoval). Obe varianty vidi tataz
        /// data, takze rozdil je ucinek nastaveni, ne jine jizdy (rozhodnuti autora 29. 9. 2026).
        /// <para><b>Meritka</b> (za jizdy nad prahem rychlosti, primocare):</para>
        /// <list type="bullet">
        ///   <item><c>odhad − smer posunu GPS polohy</c> (tetiva ±1 s): NEZAVISLA reference — poloha jde
        ///   do fuze se sigmou 30 m, takze kurz prakticky neovlivni. Zvlast po smerech: bias kompasu
        ///   (zelezo) se s kurzem otaci, konstantni posun ne.</item>
        ///   <item><c>odhad − GPS kurz</c> (course over ground): GPS kurz sam do fuze vstupuje, takze
        ///   to neni nezavisle — tiskne se pro navaznost na drivejsi cisla.</item>
        ///   <item><c>odhad − IMU yaw</c>: jak moc fuze kompas prebira (dnes ~0 ± 0,06° = prebira).</item>
        /// </list>
        /// </summary>
        public static void RunCompassAB(RecordFile rec, string mapOverride, double maxEdgeArg, double minSpeed)
        {
            var ctx = Prepare(rec, mapOverride, maxEdgeArg, null);
            if (ctx == null) return;
            var c = ctx.C;
            var fbase = BuildFusionConfig(c, ctx.Origin);
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "jelo s: imuheadingstd={0:F1} deg, imuheadinghz={1}, koridor do fuze {2}",
                fbase.CompassHeadingStdFloor * 180 / Math.PI,
                fbase.CompassHeadingMinPeriodSec > 0 ? (1 / fbase.CompassHeadingMinPeriodSec).ToString("F1", CultureInfo.InvariantCulture) : "0 (neomezeno)",
                GetB(c, "corridor", false) && GetB(c, "corridorsend", false) ? "ano" : "NE"));

            // ---- reference
            var gps = ctx.Msgs.OfType<GPSState>().Where(g => g.IsFixed && DefaultMeasurementMapper.PositionRejectReason(g, fbase) == null)
                         .OrderBy(g => g.TimeStamp)
                         .Select(g => { var q = ctx.Origin.ToLocal(g.Latitude, g.Longitude);
                                        return (T: g.TimeStamp, X: (double)q.X, Y: (double)q.Y, V: g.Speed ?? g.DynamicSpeed, Cog: g.DynamicOrientation); })
                         .ToList();
            var imu = ctx.Msgs.OfType<IMUState>().Where(m => m.HasAbsoluteHeading && m.Rotation.HasValue)
                         .Select(m => (T: m.TimeStamp, Yaw: m.YPR()?.Yaw ?? double.NaN))
                         .Where(m => !double.IsNaN(m.Yaw)).OrderBy(m => m.T).ToList();
            var pts = HeadingPoints(gps, minSpeed);
            Console.WriteLine($"bodu mereni (GPS fix za jizdy >= {minSpeed:F1} m/s, primocare): {pts.Count}; IMU vzorku {imu.Count}");
            if (pts.Count < 20) { Console.WriteLine("malo bodu - zaznam bez jizdy nebo bez GPS"); return; }

            double ImuAt(DateTime t)
            {
                int lo = 0, hi = imu.Count - 1;
                if (hi < 0) return double.NaN;
                while (lo < hi) { int m = (lo + hi) / 2; if (imu[m].T < t) lo = m + 1; else hi = m; }
                if (lo > 0 && (t - imu[lo - 1].T) < (imu[lo].T - t)) lo--;
                return Math.Abs((imu[lo].T - t).TotalSeconds) < 0.05 ? imu[lo].Yaw : double.NaN;
            }

            // ---- varianty
            bool drove = GetB(c, "corridor", false) && GetB(c, "corridorsend", false);
            var rows = new List<(string Name, Func<DateTime, double> Heading)>();
            rows.Add(("IMU yaw (kompas sam)", t => ImuAt(t)));
            var rec0 = ctx.Recorded;
            rows.Add(("zaznam (runtime)", t => TryPoseAt(rec0, t, out var q) ? q.Th : double.NaN));
            var variants = new List<(string Name, List<Sample> S)>();
            foreach (bool send in drove ? new[] { true, false } : new[] { false })
                foreach (var (std, hz) in new[] { (5.0, 1.0), (0.0, 1.0), (5.0, 0.0), (0.0, 0.0) })
                {
                    string name = $"{(send ? "S kor." : "BEZ kor.")} {std:F0} deg / {(hz > 0 ? hz.ToString("F0", CultureInfo.InvariantCulture) + " Hz" : "neomez.")}";
                    var v = RunVariant(name, send, c, ctx.Origin, ctx.Net, ctx.MaxEdge, ctx.Msgs,
                                       tweak: f => { f.CompassHeadingStdFloor = std * Math.PI / 180; f.CompassHeadingMinPeriodSec = hz > 0 ? 1 / hz : 0; });
                    variants.Add((name, v.Samples));
                    var smp = v.Samples;
                    rows.Add((name, t => TryPoseAt(smp, t, out var q) ? q.Th : double.NaN));
                }

            // Kontrola meridla: varianta, ktera odpovida jizde, ma sedet na zaznam.
            {
                double hzLog = fbase.CompassHeadingMinPeriodSec > 0 ? 1 / fbase.CompassHeadingMinPeriodSec : 0;
                string match = $"{(drove ? "S kor." : "BEZ kor.")} {fbase.CompassHeadingStdFloor * 180 / Math.PI:F0} deg / {(hzLog > 0 ? hzLog.ToString("F0", CultureInfo.InvariantCulture) + " Hz" : "neomez.")}";
                var mv = variants.FirstOrDefault(x => x.Name == match);
                if (mv.S != null)
                {
                    var dh = new Stats("|kurz replay - zaznam| [deg]");
                    foreach (var r in rec0) if (TryPoseAt(mv.S, r.T, out var q)) dh.Add(Math.Abs(Wrap(q.Th - r.Th)) * 180 / Math.PI);
                    Console.WriteLine($"OVERENI MERIDLA (varianta '{match}' proti RobotStateMsg): " + dh.Line("deg"));
                }
                else Console.WriteLine($"OVERENI MERIDLA: varianta odpovidajici jizde ('{match}') neni mezi prehranymi.");
            }

            string[] sect = { "V (0)", "S (90)", "Z (180)", "J (270)" };
            Console.WriteLine();
            Console.WriteLine("KURZ PROTI REFERENCIM [deg]  (e = kurz - reference; p50 / prumer / sd / p90 |e|)");
            Console.WriteLine("  varianta                 n    vs. posun GPS polohy (nezavisle)      vs. GPS kurz (neni nezav.)        vs. IMU yaw            po smerech posunu: p50 e (n)");
            foreach (var (name, hf) in rows)
            {
                var eD = new Stats("d"); var eD2 = new Stats("d2"); var eC = new Stats("c"); var eC2 = new Stats("c2"); var eI = new Stats("i"); var eI2 = new Stats("i2");
                var aD = new Stats("ad"); var aC = new Stats("ac");
                var bySec = Enumerable.Range(0, 4).Select(_ => new Stats("s")).ToArray();
                foreach (var pt in pts)
                {
                    double h = hf(pt.T);
                    if (double.IsNaN(h)) continue;
                    double ed = Wrap(h - pt.Disp) * 180 / Math.PI;
                    eD.Add(ed); aD.Add(Math.Abs(ed));
                    int sIdx = (int)Math.Floor(Wrap(pt.Disp + Math.PI / 4) / (Math.PI / 2) + 4) % 4;   // V/S/Z/J po 90°
                    bySec[sIdx].Add(ed);
                    if (pt.Cog is double cog) { double ec = Wrap(h - cog) * 180 / Math.PI; eC.Add(ec); aC.Add(Math.Abs(ec)); }
                    double yi = ImuAt(pt.T);
                    if (!double.IsNaN(yi)) eI.Add(Wrap(h - yi) * 180 / Math.PI);
                }
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "  {0,-22} {1,5}   {2,6:F2} / {3,6:F2} / {4,5:F2} / {5,5:F2}     {6,6:F2} / {7,6:F2} / {8,5:F2} / {9,5:F2}    {10,6:F2} / {11,5:F2}     {12}",
                    name, eD.Count, eD.Median, eD.Mean, Sd(eD), aD.Percentile(90),
                    eC.Median, eC.Mean, Sd(eC), aC.Percentile(90), eI.Median, Sd(eI),
                    string.Join("  ", Enumerable.Range(0, 4).Select(k => bySec[k].Count == 0 ? $"{sect[k]} -" :
                        string.Format(CultureInfo.InvariantCulture, "{0} {1:F2} ({2})", sect[k], bySec[k].Median, bySec[k].Count)))));
            }
            Console.WriteLine("  (sd vs. posun GPS obsahuje i sum smeru posunu - u vsech variant stejny, takze rozdily mezi radky jsou ucinek kompasu)");
        }

        /// <summary>
        /// Body mereni kurzu ze <b>smeru posunu GPS polohy</b>: fix uprostred primocareho useku
        /// (tetiva −1 … +1 s, obe poloviny ≥ 0,8 m a smer se mezi nimi lisi o &lt; 5°), za jizdy nad
        /// <paramref name="minSpeed"/>. Spolecne pro <c>compassab</c> a <c>chybyab</c>.
        /// </summary>
        // internal: stejne referencni body kurzu pouziva i SvisliceReport (faze 5).
        internal static List<(DateTime T, double Disp, double? Cog)> HeadingPoints(
            List<(DateTime T, double X, double Y, double? V, double? Cog)> gps, double minSpeed)
        {
            var pts = new List<(DateTime T, double Disp, double? Cog)>();
            for (int i = 0, j0 = 0, j1 = 0; i < gps.Count; i++)
            {
                var g = gps[i];
                if (!(g.V >= minSpeed)) continue;
                while (j0 < i && (g.T - gps[j0].T).TotalSeconds > 1.0) j0++;
                if (j1 < i) j1 = i;
                while (j1 + 1 < gps.Count && (gps[j1 + 1].T - g.T).TotalSeconds <= 1.0) j1++;
                var a = gps[j0]; var b = gps[j1];
                if ((g.T - a.T).TotalSeconds < 0.8 || (b.T - g.T).TotalSeconds < 0.8) continue;
                double d1 = Math.Sqrt(Sq(g.X - a.X) + Sq(g.Y - a.Y)), d2 = Math.Sqrt(Sq(b.X - g.X) + Sq(b.Y - g.Y));
                if (d1 < 0.8 || d2 < 0.8) continue;
                double az1 = Math.Atan2(g.Y - a.Y, g.X - a.X), az2 = Math.Atan2(b.Y - g.Y, b.X - g.X);
                if (Math.Abs(Wrap(az2 - az1)) > 5 * Math.PI / 180) continue;
                pts.Add((g.T, Math.Atan2(b.Y - a.Y, b.X - a.X), g.Cog));
            }
            return pts;
        }

        private static double Wrap(double a) => Math.IEEERemainder(a, 2 * Math.PI);

        private static double Sd(Stats s)
        {
            // Stats nema rozptyl; z percentilu: robustni sd = (p84 - p16) / 2
            return s.Count < 3 ? double.NaN : (s.Percentile(84.13) - s.Percentile(15.87)) / 2;
        }

        /// <summary>
        /// Rozklad jednoho prirazeni hrany na kandidaty — tataz logika jako
        /// <see cref="EdgeAssociator.Associate"/> (veto azimutu, χ² pricne + kurz + podelny presah,
        /// slucovani na hypotezy), jen pro VIC kandidatu a s vypisem, proc kdo vypadl. Sedi to
        /// s produkcnim kodem jen do te doby, nez se jedno z toho zmeni — proto se vitez porovnava
        /// s vysledkem <c>Associate</c>.
        /// </summary>
        private sealed class AssocDump
        {
            public DateTime T;
            public double X, Y, Theta, SigLatX, SigLatY, SigTheta;
            public bool Single;
            public double CorLateral, CorWidth, CorDir, CorSigLat, CorSigDir;
            public EdgeAssociation Result;
            public readonly List<Cand> Cands = new List<Cand>();

            public sealed class Cand
            {
                public int Rank; public long WayId; public Edge Edge;
                public double Ax, Ay, Bx, By;   // usecka hrany v lokalni ENU
                public double Dist, AxisLat, HdgRelDeg, DHdgDeg, DLat, SigLat, Chi2Lat, Chi2Hdg, Chi2Long, Chi2;
                public bool InTopK, Vetoed;
                public string Note = "";
            }

            public static AssocDump Build(RoadNetwork net, GeoReference origin, RobotState pose, RoadCorridor corridor,
                                          CorridorLocalizerConfig lcfg, Func<RoadAxisMatch, (double WidthM, double StdM)> singleWidth,
                                          DateTime t, EdgeAssociation result, bool single)
            {
                var cfg = lcfg.Association;
                var d = new AssocDump
                {
                    T = t, X = pose.X, Y = pose.Y, Theta = pose.Theta, Single = single, Result = result,
                    CorLateral = corridor.Lateral, CorWidth = corridor.Width, CorDir = corridor.DirectionRad,
                    CorSigLat = corridor.SigmaLateral, CorSigDir = corridor.SigmaDirectionRad,
                };
                var P = pose.Covariance;
                double V(double ux, double uy) => P == null ? 0 : ux * ux * P[EKFModel.IX, EKFModel.IX]
                    + 2 * ux * uy * P[EKFModel.IX, EKFModel.IY] + uy * uy * P[EKFModel.IY, EKFModel.IY];
                d.SigLatX = Math.Sqrt(V(1, 0)); d.SigLatY = Math.Sqrt(V(0, 1));
                double varTh = P == null ? 0 : P[EKFModel.ITh, EKFModel.ITh];
                d.SigTheta = Math.Sqrt(varTh);

                var cands = net.NearestEdges(origin.ToLLA(pose.X, pose.Y), 16, 60);
                for (int i = 0; i < cands.Count; i++)
                {
                    var c = cands[i];
                    var ax = RoadAxis.Relate(origin, c.Edge, c.T, c.DistanceM, pose.X, pose.Y, pose.Theta);
                    var pa = origin.ToLocal(c.Edge.From.Location); var pb = origin.ToLocal(c.Edge.To.Location);
                    var k = new Cand { Rank = i + 1, WayId = c.Edge.WayId, Edge = c.Edge, Dist = c.DistanceM,
                                       Ax = pa.X, Ay = pa.Y, Bx = pb.X, By = pb.Y,
                                       InTopK = (cfg.Candidates == 0 || i < cfg.Candidates) && c.DistanceM <= lcfg.MaxEdgeDistanceM };
                    d.Cands.Add(k);
                    if (!ax.Found) { k.Note = "osa nenalezena"; continue; }
                    k.AxisLat = ax.Lateral; k.HdgRelDeg = ax.HeadingRelRad * 180 / Math.PI;
                    double dHdg = Conversions.NormalizeHalfOrientation(corridor.DirectionRad - ax.HeadingRelRad);
                    k.DHdgDeg = dHdg * 180 / Math.PI;
                    if (Math.Abs(dHdg) > cfg.VetoRad) { k.Vetoed = true; k.Note = "VETO azimutu"; continue; }
                    double lateral = corridor.Lateral, sigmaLat = corridor.SigmaLateral;
                    if (single && singleWidth != null)
                    {
                        var (w, sw) = singleWidth(ax);
                        lateral = corridor.SingleEdgeLateral(w);
                        sigmaLat = Math.Sqrt(corridor.EdgeSigma * corridor.EdgeSigma + sw * sw / 4);
                    }
                    k.DLat = lateral - ax.Lateral;
                    double varLat = Math.Max(V(ax.NormalX, ax.NormalY), Sq(cfg.SigmaLateralFloorM)) + Sq(sigmaLat);
                    double varHdg = Math.Max(varTh, Sq(cfg.SigmaHeadingFloorRad)) + Sq(corridor.SigmaDirectionRad);
                    k.SigLat = Math.Sqrt(varLat);
                    k.Chi2Lat = Sq(k.DLat) / varLat; k.Chi2Hdg = Sq(dHdg) / varHdg;
                    if (cfg.SigmaLongitudinalFloorM > 0 && ax.OverhangM > 0)
                        k.Chi2Long = Sq(ax.OverhangM) / Math.Max(V(ax.NormalY, -ax.NormalX), Sq(cfg.SigmaLongitudinalFloorM));
                    k.Chi2 = k.Chi2Lat + k.Chi2Hdg + k.Chi2Long;
                    if (!k.InTopK) k.Note = k.Rank > cfg.Candidates ? $"mimo {cfg.Candidates} nejblizsich" : "nad limitem odstupu";
                    else if (k.Chi2 > cfg.Chi2Max) k.Note = "chi2 nad prahem";
                }
                return d;
            }

            /// <summary>
            /// Obrazek okoli (100 x 100 m kolem pozy): sit cest, kandidati (vitez cervene, veto sede),
            /// poza z prehrani se smerem a 1σ, jeji draha ±15 s, poza ze zaznamu, GPS ±15 s.
            /// </summary>
            public void WriteSvg(string path, RoadNetwork net, GeoReference origin, List<Sample> gps,
                                 List<Sample> track, List<Sample> recorded, double half = 50, double trackSec = 15)
            {
                double px = 800 / (2 * half);     // obrazek 800 px
                double x0 = X - half, y1 = Y + half;
                string P(double x, double y) => F((x - x0) * px) + "," + F((y1 - y) * px);
                var sb = new System.Text.StringBuilder();
                int W = (int)(2 * half * px);
                sb.AppendLine($"<svg xmlns='http://www.w3.org/2000/svg' width='{W}' height='{W + 150}' viewBox='0 0 {W} {W + 150}' font-family='sans-serif' font-size='12'>");
                sb.AppendLine($"<rect width='{W}' height='{W + 150}' fill='white'/>");
                // mrizka po 10 m
                for (int i = 0; i <= (int)(2 * half / 10); i++)
                {
                    double v = i * 10 * px;
                    sb.AppendLine($"<line x1='{F(v)}' y1='0' x2='{F(v)}' y2='{W}' stroke='#eee'/><line x1='0' y1='{F(v)}' x2='{W}' y2='{F(v)}' stroke='#eee'/>");
                }
                bool In(double x, double y) => Math.Abs(x - X) < half * 1.5 && Math.Abs(y - Y) < half * 1.5;
                // sit
                foreach (var e in net.Edges)
                {
                    var a = origin.ToLocal(e.From.Location); var b = origin.ToLocal(e.To.Location);
                    if (!In(a.X, a.Y) && !In(b.X, b.Y)) continue;
                    sb.AppendLine($"<line x1='{P(a.X, a.Y).Split(',')[0]}' y1='{P(a.X, a.Y).Split(',')[1]}' x2='{P(b.X, b.Y).Split(',')[0]}' y2='{P(b.X, b.Y).Split(',')[1]}' stroke='#bbb' stroke-width='3'/>");
                }
                // kandidati
                foreach (var k in Cands)
                {
                    bool win = k.WayId == Result.Axis.WayId && Math.Abs(k.AxisLat - Result.Axis.Lateral) < 0.01;
                    string col = win ? "#d00" : k.Vetoed ? "#888" : k.InTopK ? "#e90" : "#69c";
                    string dash = k.Vetoed ? " stroke-dasharray='6,4'" : "";
                    var a = P(k.Ax, k.Ay).Split(','); var b = P(k.Bx, k.By).Split(',');
                    sb.AppendLine($"<line x1='{a[0]}' y1='{a[1]}' x2='{b[0]}' y2='{b[1]}' stroke='{col}' stroke-width='{(win ? 5 : 3)}'{dash}/>");
                    double mx = (k.Ax + k.Bx) / 2, my = (k.Ay + k.By) / 2;
                    if (In(mx, my))
                    {
                        var m = P(mx, my).Split(',');
                        sb.AppendLine($"<text x='{m[0]}' y='{m[1]}' fill='{col}' font-weight='bold'>#{k.Rank}</text>");
                    }
                }
                // GPS +-15 s
                foreach (var q in gps)
                {
                    if (Math.Abs((q.T - T).TotalSeconds) > trackSec || !In(q.X, q.Y)) continue;
                    var m = P(q.X, q.Y).Split(',');
                    bool now = Math.Abs((q.T - T).TotalSeconds) <= 0.1;
                    sb.AppendLine($"<circle cx='{m[0]}' cy='{m[1]}' r='{(now ? 6 : 2)}' fill='#0a0'/>");
                }
                // drahy +-15 s
                void Track(List<Sample> list, string col, string dash)
                {
                    var pts = list.Where(q => Math.Abs((q.T - T).TotalSeconds) <= trackSec).Select(q => P(q.X, q.Y));
                    sb.AppendLine($"<polyline points='{string.Join(" ", pts)}' fill='none' stroke='{col}' stroke-width='2'{dash}/>");
                }
                Track(recorded, "#a0a", " stroke-dasharray='4,3'");
                Track(track, "#03c", "");
                // poza + 1 sigma + smer
                var c0 = P(X, Y).Split(',');
                sb.AppendLine($"<ellipse cx='{c0[0]}' cy='{c0[1]}' rx='{F(SigLatX * px)}' ry='{F(SigLatY * px)}' fill='#03c' fill-opacity='0.08' stroke='#03c' stroke-dasharray='3,3'/>");
                var hd = P(X + 4 * Math.Cos(Theta), Y + 4 * Math.Sin(Theta)).Split(',');
                sb.AppendLine($"<line x1='{c0[0]}' y1='{c0[1]}' x2='{hd[0]}' y2='{hd[1]}' stroke='#03c' stroke-width='3'/>");
                sb.AppendLine($"<circle cx='{c0[0]}' cy='{c0[1]}' r='5' fill='#03c'/>");
                // legenda
                int ly = W + 18;
                string[] leg =
                {
                    $"{T:HH:mm:ss.fff}  vysledek {Result.Result}, chi2 {Result.Chi2:F2}, way {Result.Axis.WayId}  (mrizka 10 m)",
                    "modra: poza z prehrani (dnesni konfigurace), smer a 1 sigma; modra cara: jeji draha +-15 s",
                    "fialova carkovane: poza ze zaznamu (jak jelo); zelene: GPS +-15 s, velky bod = GPS v tomto okamziku",
                    "cervena: vitezna hrana; oranzova: mezi " + "kandidaty bez veta; seda carkovane: VETO azimutu; modrava: dal nez K nejblizsich",
                    "sede: ostatni sit; #n = poradi hrany podle vzdalenosti od pozy (viz vypis)",
                };
                foreach (var line in leg) { sb.AppendLine($"<text x='8' y='{ly}'>{System.Security.SecurityElement.Escape(line)}</text>"); ly += 18; }
                sb.AppendLine("</svg>");
                File.WriteAllText(path, sb.ToString());
            }

            public void Print(List<Sample> gps)
            {
                Console.WriteLine();
                Console.WriteLine($"VYPIS PRIRAZENI {T:HH:mm:ss.fff} ({(Single ? "jedna hrana" : "oboustranny koridor")}), vysledek {Result.Result}, chi2 {Result.Chi2:F2} / druhy {Result.Chi2Second:F2}, way {Result.Axis.WayId}");
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "  poza X={0:F1} Y={1:F1} kurz {2:F1} deg; sigma X {3:F2} m, Y {4:F2} m, kurz {5:F2} deg",
                    X, Y, Theta * 180 / Math.PI, SigLatX, SigLatY, SigTheta * 180 / Math.PI));
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "  koridor: pricne {0:F2} m (sigma {1:F2}), sirka {2:F2} m, smer v ramci robotu {3:F1} deg (sigma {4:F2})",
                    CorLateral, CorSigLat, CorWidth, CorDir * 180 / Math.PI, CorSigDir * 180 / Math.PI));
                var g = NearestGps(gps, T);
                if (g is Sample gg)
                    Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "  GPS ({0:F2} s): X={1:F1} Y={2:F1}, od pozy {3:F1} m",
                        (gg.T - T).TotalSeconds, gg.X, gg.Y, Math.Sqrt(Sq(gg.X - X) + Sq(gg.Y - Y))));
                Console.WriteLine("  #   way         odstup  osa.lat  dKurz[deg]  dLat[m]  sigmaLat  chi2 pric+kurz+pres = celkem   GPS primka/usecka  poznamka");
                foreach (var k in Cands)
                {
                    // Vzdalenost GPS od PRIMKY hrany (tak, jak ji pocita Relate) a od USECKY.
                    string gpsAx = "-";
                    if (g is Sample q)
                    {
                        double ex = k.Bx - k.Ax, ey = k.By - k.Ay, l = Math.Sqrt(ex * ex + ey * ey);
                        if (l > 1e-6)
                        {
                            double line = Math.Abs((-(ey) * (q.X - k.Ax) + ex * (q.Y - k.Ay)) / l);
                            double u = Math.Clamp(((q.X - k.Ax) * ex + (q.Y - k.Ay) * ey) / (l * l), 0, 1);
                            double seg = Math.Sqrt(Sq(k.Ax + u * ex - q.X) + Sq(k.Ay + u * ey - q.Y));
                            gpsAx = string.Format(CultureInfo.InvariantCulture, "{0:F1}/{1:F1}", line, seg);
                        }
                    }
                    Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                        "  {0,-3} {1,-11} {2,6:F1}  {3,7:F1}  {4,9:F1}  {5,7:F1}  {6,7:F2}   {7,5:F2}+{8,5:F2}+{9,5:F2} = {10,6:F2}   {11,8}   {12}{13}",
                        k.Rank, k.WayId, k.Dist, k.AxisLat, k.DHdgDeg, k.DLat, k.SigLat, k.Chi2Lat, k.Chi2Hdg, k.Chi2Long, k.Chi2,
                        gpsAx, k.WayId == Result.Axis.WayId && Math.Abs(k.AxisLat - Result.Axis.Lateral) < 0.01 ? "<- VITEZ " : "", k.Note));
                }
            }
        }

        private static string F(double v) => v.ToString("F1", CultureInfo.InvariantCulture);

        private static Sample? NearestGps(List<Sample> gps, DateTime t)
        {
            Sample? best = null;
            foreach (var q in gps)
                if (Math.Abs((q.T - t).TotalSeconds) <= 0.2 && (best == null || Math.Abs((q.T - t).TotalSeconds) < Math.Abs((best.Value.T - t).TotalSeconds)))
                    best = q;
            return best;
        }

        private static Ctx Prepare(RecordFile rec, string mapOverride, double maxEdgeArg, string setText)
        {
            var c = ReadConfig(rec, out string version);
            if (c.Count == 0)
            {
                Console.WriteLine("fusionreplay: v logu zaznamu neni blok ucinne konfigurace - neni podle ceho skladat fuzi.");
                return null;
            }
            Console.WriteLine(version ?? "(verze binarky v logu neni)");

            // --set=klic=hodnota[;klic=hodnota]: prehrat s JINOU konfiguraci, nez s jakou robot jel
            // (napr. assocfloorlong=3 nad zaznamem z doby pred nim). Varianta S pak se zaznamem
            // sedet nemusi - kontrola shody plati jen pro konfiguraci z logu.
            if (!string.IsNullOrWhiteSpace(setText))
            {
                foreach (var kv in setText.Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    int eq = kv.IndexOf('=');
                    if (eq <= 0) { Console.WriteLine($"fusionreplay: --set '{kv}' neni klic=hodnota."); return null; }
                    c[kv.Substring(0, eq).Trim()] = (kv.Substring(eq + 1).Trim(), "--set");
                }
                Console.WriteLine($"POZOR: konfigurace prepsana --set ({setText}) - shoda varianty S se zaznamem se neceka.");
            }

            // Limit odstupu hrany: 8 m do buildu 25. 9. 2026 vcetne (d193c12 ho 26. 9. vypnul).
            double maxEdge = maxEdgeArg;
            if (double.IsNaN(maxEdge))
            {
                var mb = version == null ? null : Regex.Match(version, @"build (\d{4}-\d{2}-\d{2})");
                maxEdge = mb != null && mb.Success
                          && string.CompareOrdinal(mb.Groups[1].Value, "2026-09-26") < 0 ? 8.0 : double.PositiveInfinity;
            }

            string mapPath = mapOverride ?? Get(c, "map", null);
            if (mapPath == null || !File.Exists(mapPath))
            {
                Console.WriteLine($"fusionreplay: mapa '{mapPath}' neexistuje (zadej --map=).");
                return null;
            }
            double roadWidth = GetD(c, "roadwidth", 3);
            RoadNetwork net;
            using (var fs = File.OpenRead(mapPath))
            {
                var data = OsmXmlReader.Read(fs);
                // mapprune= vznikl 19. 9. 2026; binarka bez nej v logu ostrovy nezahazovala.
                if (GetB(c, "mapprune", c.ContainsKey("mapprune")))
                    data = NetworkIslands.Prune(data, TravelProfile.Robot(), out var ostrovy);
                net = GraphBuilder.BuildNetwork(data, TravelProfile.Robot(), roadWidth);
            }

            // Pocatek: ze zaznamu (MapMsg) - tim se kreslily a pocitaly vsechny lokalni souradnice.
            MapMsg mapMsg = null;
            foreach (var e in rec.Index) if (e.MsgName == "Map") { mapMsg = rec.Read(e) as MapMsg; break; }
            var origin = mapMsg?.BuildOrigin() ?? net.ToLogMessage().BuildOrigin();
            var originNet = net.ToLogMessage().BuildOrigin();
            var dO = originNet.ToLocal(origin.Origin);
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "mapa {0}: {1} hran; pocatek ze zaznamu {2}, od pocatku nactene mapy {3:F3} m",
                mapPath, net.Edges.Count, mapMsg != null ? "ano" : "NE (z mapy)", Math.Sqrt(dO.X * dO.X + dO.Y * dO.Y)));

            Console.WriteLine();
            Console.WriteLine("KONFIGURACE Z LOGU (co se pouzilo):");
            foreach (var k in new[] { "gpsminsat", "gpsmaxdop", "gpsposstd", "gpsdopsigma", "imuheadingstd", "imuheadinghz",
                                      "corridor", "corridorsend", "corridorstd", "corridorheadingstd", "corridorhz",
                                      "corridorslew", "corridorheadingslew", "corridorseekback", "corridorposlimit", "corridorsingle", "corridorsinglewidthstd",
                                      "assoc", "assock", "assocveto", "assocfloorlat", "assocfloorlong", "assocfloorhdg", "assocchi2",
                                      "assocmargin", "mapcorr", "roadwidth", "mapprune", "mission", "start" })
                Console.WriteLine($"  {k}={Get(c, k, "(v logu neni)")}" + (c.TryGetValue(k, out var v) ? $"  ({v.Origin})" : ""));
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "  MaxEdgeDistanceM={0} (podle data binarky / --maxedge)", maxEdge));
            if (GetB(c, "mapcorr", false)) Console.WriteLine("  POZOR: mapcorr=true - korelace s mapou se NEPREHRAVA.");
            if (Get(c, "start", null) != null) Console.WriteLine("  POZOR: start= je nastaveno - inicializace pozy se NEPREHRAVA.");
            if (!GetB(c, "corridor", false) || !GetB(c, "corridorsend", false))
                Console.WriteLine("  POZOR: v jizde korekce z koridoru do fuze NESLY - varianta S je protifakticka.");
            Console.WriteLine();

            // Zpravy v poradi indexu.
            var wanted = new HashSet<string> { "IMUState", "GPSState", "MotorStateBase", "RoadCorridorMsg",
                                               "RobotStateMsg", "MeasurementDiagMsg", "MissionMsg" };
            var msgs = new List<Message>();
            var frames = new List<FrameMark>();
            var otherSensors = new Dictionary<string, int>();
            foreach (var e in rec.Index)
            {
                // Snimek se necte (jsou to gigabajty) - LocalNavigator z nej pro pozu potrebuje
                // jen cas porizeni, a ten nese index.
                if (e.MsgName == "CameraFrame")
                {
                    frames.Add(new FrameMark { Pos = msgs.Count, T = e.CaptureTime, Name = e.Name });
                    continue;
                }
                if (!wanted.Contains(e.MsgName))
                {
                    if (e.MsgName != "CameraFrame" && e.MsgName.Contains("State")) { otherSensors.TryGetValue(e.MsgName, out int n); otherSensors[e.MsgName] = n + 1; }
                    continue;
                }
                var m = rec.Read(e);
                if (m != null) msgs.Add(m);
            }
            foreach (var kv in otherSensors)
                Console.WriteLine($"  (typ {kv.Key} x{kv.Value} se neprehrava)");
            Console.WriteLine($"zprav k prehrani: {msgs.Count}");

            var recorded = msgs.OfType<RobotStateMsg>()
                               .Select(r => new Sample { T = r.TimeStamp, X = r.X, Y = r.Y, Th = r.Theta, V = r.V, SigmaAlong = double.NaN }).ToList();

            return new Ctx
            {
                C = c, Origin = origin, Net = net, MaxEdge = maxEdge, RoadWidth = roadWidth,
                Msgs = msgs, Frames = frames, Recorded = recorded,
            };
        }

        public static void Run(RecordFile rec, string mapOverride, double maxEdgeArg, double revisitSec,
                               string setText = null, string dumpAssoc = null, string svgPath = null,
                               double svgHalf = 50, double svgTrackSec = 15)
        {
            var ctx = Prepare(rec, mapOverride, maxEdgeArg, setText);
            if (ctx == null) return;
            var (c, origin, net, maxEdge, roadWidth) = (ctx.C, ctx.Origin, ctx.Net, ctx.MaxEdge, ctx.RoadWidth);
            var (msgs, frames, recorded) = (ctx.Msgs, ctx.Frames, ctx.Recorded);

            // --dumpassoc=auto | HH:mm:ss: vypis jednoho prirazeni, jehoz vitez je >= 10 m od pozy.
            DateTime? dumpFrom = null;
            if (!string.IsNullOrWhiteSpace(dumpAssoc) && recorded.Count > 0)
                dumpFrom = dumpAssoc == "auto" ? DateTime.MinValue
                         : TimeSpan.TryParse(dumpAssoc, CultureInfo.InvariantCulture, out var tod) ? recorded[0].T.Date + tod
                         : (DateTime?)null;
            var withC = RunVariant("S koridorem", true, c, origin, net, maxEdge, msgs, frames: frames, dumpFrom: dumpFrom);
            var noC = RunVariant("BEZ koridoru", false, c, origin, net, maxEdge, msgs);

            // ---------------- 1) overeni meridla
            Console.WriteLine();
            Console.WriteLine("1) OVERENI MERIDLA: varianta S koridorem proti zaznamenanym RobotStateMsg");
            PrintDiff("  poloha |replay - zaznam|", withC.Samples, recorded, out var worst);
            if (worst.HasValue)
                Console.WriteLine($"     nejvetsi rozdil v {worst.Value:HH:mm:ss.fff}");
            PrintDiffTimeline(withC.Samples, recorded);
            var cr = withC.Corridor;
            Console.WriteLine("  poza v case snimku proti poze ve zprave koridoru (runtime GetStateAt v tomze miste):");
            Console.WriteLine("    " + cr.PoseVsMsg.Line("m"));
            Console.WriteLine("    " + cr.HdgVsMsg.Line("deg"));
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "  verdikt koridoru shodny se zaznamem: {0} z {1} ({2:F1} %)",
                cr.ReasonSame, cr.ReasonCompared, cr.ReasonCompared > 0 ? 100.0 * cr.ReasonSame / cr.ReasonCompared : double.NaN));
            foreach (var kv in cr.ReasonDiff.OrderByDescending(k => k.Value).Take(6))
                Console.WriteLine($"    zaznam {kv.Key.Rec,-18} -> replay {kv.Key.New,-18} {kv.Value,6}");
            CompareDiag(msgs.OfType<MeasurementDiagMsg>().Where(d => d.Source == "Corridor").ToList(), cr.Out);
            if (withC.DepotInits.Count > 0)
                foreach (var d in withC.DepotInits)
                    Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                        "  (emulovana inicializace polohy v depu {0:HH:mm:ss}: X={1:F1} Y={2:F1})", d.T, d.X, d.Y));

            // ---------------- 2) koridor v obou variantach
            Console.WriteLine();
            Console.WriteLine("2) KORIDOR v obou variantach (koridor ze zpravy, prirazeni proti prehravane poze):");
            // GPS proti ose vitezne hrany: je to ulice, po ktere robot jel, nebo vedlejsi? (GPS je
            // s pozou nezavisla jen castecne, ale na 10 m rozliseni ulic staci.)
            var fcfg2 = BuildFusionConfig(c, origin);
            var gpsAx = msgs.OfType<GPSState>().Where(g => g.IsFixed && DefaultMeasurementMapper.PositionRejectReason(g, fcfg2) == null)
                            .OrderBy(g => g.TimeStamp)
                            .Select(g => { var q = origin.ToLocal(g.Latitude, g.Longitude); return new Sample { T = g.TimeStamp, X = q.X, Y = q.Y }; })
                            .ToList();
            foreach (var v in new[] { withC, noC })
            {
                var k = v.Corridor;
                int ok = k.Reasons.TryGetValue(CorridorFixReason.Ok, out int o) ? o : 0;
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "  {0,-13} pouzitelny koridor {1} (z toho jedna hrana {2}), Ok {3} ({4:F1} %), odeslano mereni {5} (skrceno {6})",
                    v.Name, k.Usable, k.UsableSingle, ok, k.Usable > 0 ? 100.0 * ok / k.Usable : double.NaN, k.Out.Count, k.Throttled));
                Console.WriteLine("      duvody: " + string.Join(", ", k.Reasons.OrderByDescending(p => p.Value).Select(p => $"{p.Key} {p.Value}")));
                Console.WriteLine("      " + k.LatDisagree.Line("m"));
                Console.WriteLine("      " + k.OkChi2.Line());
                Console.WriteLine("      " + k.OkAxisDist.Line("m"));
                Console.WriteLine("      " + k.OkPoseSigma.Line("m"));
                var ga = new Stats("|GPS - osa viteze| pricne (Ok) [m]");
                foreach (var a in k.OkAxes)
                {
                    int gi = Lower(gpsAx, a.T);
                    Sample? best = null;
                    foreach (int q in new[] { gi - 1, gi })
                        if (q >= 0 && q < gpsAx.Count && Math.Abs((gpsAx[q].T - a.T).TotalSeconds) <= 0.15
                            && (best == null || Math.Abs((gpsAx[q].T - a.T).TotalSeconds) < Math.Abs((best.Value.T - a.T).TotalSeconds)))
                            best = gpsAx[q];
                    if (best is Sample g) ga.Add(Math.Abs(a.Nx * (g.X - a.Ax) + a.Ny * (g.Y - a.Ay)));
                }
                Console.WriteLine("      " + ga.Line("m"));
            }
            Console.WriteLine("  (|kamera - mapa| je v S z velke casti inovace, kterou fuze sama stahuje - nezavisle je jen v BEZ.)");
            if (dumpFrom != null)
            {
                var dump = withC.Corridor.Dump;
                if (dump == null) Console.WriteLine("  VYPIS PRIRAZENI: zadny prijaty cyklus s vitezem >= 10 m od pozy (od zadaneho casu).");
                else
                {
                    dump.Print(gpsAx);
                    if (!string.IsNullOrWhiteSpace(svgPath))
                    {
                        dump.WriteSvg(svgPath, net, origin, gpsAx, withC.Samples, recorded, svgHalf, svgTrackSec);
                        Console.WriteLine($"  obrazek: {svgPath}");
                    }
                }
            }

            // ---------------- 3) A/B
            Console.WriteLine();
            Console.WriteLine("3) A/B - NEZAVISLA MERITKA (pravda neexistuje):");
            var gps = msgs.OfType<GPSState>().Where(g => g.IsFixed).OrderBy(g => g.TimeStamp).ToList();
            var fcfg = BuildFusionConfig(c, origin);
            var gpsOk = gps.Where(g => DefaultMeasurementMapper.PositionRejectReason(g, fcfg) == null).ToList();
            var gpsLocal = gpsOk.Select(g => { var p = origin.ToLocal(g.Latitude, g.Longitude); return (T: g.TimeStamp, X: (double)p.X, Y: (double)p.Y); }).ToList();
            Console.WriteLine($"   GPS fixu {gps.Count}, z toho projde kvalitou fuze {gpsOk.Count}");

            var rows = new List<(string Name, List<Sample> S)>
            {
                ("zaznam (runtime)", recorded), (withC.Name, withC.Samples), (noC.Name, noC.Samples),
            };
            Console.WriteLine("   Za jizdy (|v| > 0,2 m/s podle zaznamu):");
            Console.WriteLine("   varianta            n    od osy site p50/p90/max [m]   >polosirka  >2 m    |poza-GPS| p50/p90 [m]  pricne p50/p90 [m]  podelne p50/p90 [m]  opak.pruchod p50/p90 [m] (n)");
            var moving = new HashSet<DateTime>(recorded.Where(s => Math.Abs(s.V) > 0.2).Select(s => s.T));
            foreach (var (name, s) in rows)
            {
                var mv = s.Where(x => moving.Contains(x.T)).ToList();
                var road = RoadMetrics(net, origin, roadWidth, mv);
                var g = GpsMetrics(mv, gpsLocal);
                var rv = Revisit(mv, revisitSec);
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "   {0,-17} {1,5}   {2,5:F2} / {3,5:F2} / {4,6:F2}      {5,6:F1} %  {6,5:F1} %      {7,5:F2} / {8,5:F2}        {9,5:F2} / {10,5:F2}       {14,5:F2} / {15,5:F2}         {11,5:F2} / {12,5:F2} ({13})",
                    name, mv.Count, road.D.Median, road.D.Percentile(90), road.D.Max, road.OverHalf, road.Over2,
                    g.Tot.Median, g.Tot.Percentile(90), g.Lat.Median, g.Lat.Percentile(90),
                    rv.Median, rv.Percentile(90), rv.Count, g.Along.Median, g.Along.Percentile(90)));
            }
            // GPS sama jako reference pro opakovany pruchod a pro odstup od site.
            {
                var gs = gpsLocal.Select(g => new Sample { T = g.T, X = g.X, Y = g.Y }).ToList();
                var movingGps = gs.Where(x => NearestMoving(recorded, x.T)).ToList();
                var road = RoadMetrics(net, origin, roadWidth, movingGps);
                var rv = Revisit(movingGps, revisitSec);
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "   {0,-17} {1,5}   {2,5:F2} / {3,5:F2} / {4,6:F2}      {5,6:F1} %  {6,5:F1} %          -                   -                    -                {7,5:F2} / {8,5:F2} ({9})",
                    "GPS (reference)", movingGps.Count, road.D.Median, road.D.Percentile(90), road.D.Max,
                    road.OverHalf, road.Over2, rv.Median, rv.Percentile(90), rv.Count));
            }
            Console.WriteLine();
            Console.WriteLine("   S proti BEZ primo (tytez casy):");
            PrintDiff("   |S - BEZ|", withC.Samples, noC.Samples, out _);

            // Casovy prubeh: odstup od site po minutach.
            Console.WriteLine();
            Console.WriteLine("   Po minutach (za jizdy): od osy site p50 [m] a |poza-GPS| p50 [m]  -  zaznam | S | BEZ");
            var t0 = recorded.Count > 0 ? recorded[0].T : DateTime.MinValue;
            foreach (var grp in recorded.Where(s => moving.Contains(s.T)).GroupBy(s => (int)((s.T - t0).TotalSeconds / 60)))
            {
                var set = new HashSet<DateTime>(grp.Select(x => x.T));
                string cell(List<Sample> s)
                {
                    var sub = s.Where(x => set.Contains(x.T)).ToList();
                    var r = RoadMetrics(net, origin, roadWidth, sub);
                    var g = GpsMetrics(sub, gpsLocal);
                    return string.Format(CultureInfo.InvariantCulture, "{0,5:F2} {1,6:F2}", r.D.Median, g.Tot.Median);
                }
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "   {0,3} min  n={1,4}   {2}  |  {3}  |  {4}",
                    grp.Key, set.Count, cell(recorded), cell(withC.Samples), cell(noC.Samples)));
            }

            // ---------------- 4) rozbor podelne chyby
            var latOnly = RunVariant("jen pricne", true, c, origin, net, maxEdge, msgs, lateral: true, heading: false);
            var hdgOnly = RunVariant("jen kurz", true, c, origin, net, maxEdge, msgs, lateral: false, heading: true);
            var gpsCourse = gpsOk
                .Where(g => g.DynamicOrientation.HasValue && (g.Speed ?? g.DynamicSpeed ?? 0) >= 0.5)
                .Select(g => { var p = origin.ToLocal(g.Latitude, g.Longitude); return (T: g.TimeStamp, X: (double)p.X, Y: (double)p.Y, Course: g.DynamicOrientation.Value, V: g.Speed ?? g.DynamicSpeed ?? 0); })
                .ToList();
            AlongTrackAnalysis(new List<(string, List<Sample>)>
            {
                (withC.Name, withC.Samples), (latOnly.Name, latOnly.Samples),
                (hdgOnly.Name, hdgOnly.Samples), (noC.Name, noC.Samples),
            }, gpsCourse, moving);

            JumpAnalysis(recorded, withC.Samples, noC.Samples);
            EffectAnalysis(withC.Effects);
            GridResetAnalysis(withC);

            // ---------------- 8) podelne meritko pozy proti kolum, 9) proc
            var noGpsPos = RunVariant("BEZ GPS polohy", false, c, origin, net, maxEdge, msgs,
                                      keep: m => m.Source != "GPS/position");
            var odoImu = RunVariant("jen kola+IMU", false, c, origin, net, maxEdge, msgs,
                                    keep: m => !m.Source.StartsWith("GPS/", StringComparison.Ordinal));
            var odoSpeed = RunVariant("jen Odo/speed", false, c, origin, net, maxEdge, msgs,
                                      keep: m => m.Source == "Odo/speed");
            ScaleAnalysis(msgs, gpsLocal, new List<(string, List<Sample>)>
            {
                ("zaznam (runtime)", recorded), (withC.Name, withC.Samples), (noC.Name, noC.Samples),
                (noGpsPos.Name, noGpsPos.Samples), (odoImu.Name, odoImu.Samples), (odoSpeed.Name, odoSpeed.Samples),
            });
            OdoTimingAnalysis(msgs, BuildFusionConfig(c, origin));

            // ---------------- 10) odometricka poza: korekce v gridu a unik pres rychlosti
            var relOnly = RunVariant("jen kola+gyro", false, c, origin, net, maxEdge, msgs,
                                     keep: m => m.Source.StartsWith("Odo/", StringComparison.Ordinal)
                                             || m.Source == "IMU/gyro" || m.Source == "IMU/gyroxy" || m.Source == "VIO/yawrate");
            OdomAnalysis(withC, noC, relOnly, moving);
        }

        /// <summary>
        /// <b>Odometricka poza</b> (<c>lp-grid-odometricka-soustava</c>, faze 1, 4. 10. 2026):
        /// podklad pro rozhodnuti, jestli lokalni vrstvu prepnout do odometricke soustavy.
        ///
        /// <para><b>a) Kolik korekci se dnes promita do gridu.</b> Grid kotveny ve svete je
        /// kresleny pozou z fuze. Bunka zapsana pred W sekundami tam, kde robot byl, lezi vuci
        /// robotu spravne jen tehdy, kdyz se mezitim transformace odom → svet nezmenila.
        /// Meri se <c>|g(t) − T(t−W)·o(t)|</c>: kde je robot podle fuze ted, proti tomu, kde by
        /// byl, kdyby se od t−W nic neopravilo — tedy o kolik se mu obsah gridu z t−W posunul
        /// <b>bez pohybu</b>. Plus pootoceni (u bunky ve vzdalenosti r posun r·Δθ). Odometricka
        /// soustava tohle odstrani.</para>
        ///
        /// <para><b>b) Unik pres rychlosti</b> (podminka 3 navrhu): korekce polohy a kurzu
        /// posunou pres kovarianci i <c>v</c> a <c>ω</c> a integrator je nacita. Srovnava se posun
        /// odometricke pozy plne fuze s variantou krmenou JEN rychlostmi z kol a gyrem (bez
        /// GPS, kompasu, koridoru) za totez okno, v ramci pozy na jeho zacatku. ⚠️ Je to <b>horni
        /// mez</b> uniku: v rozdilu je i GPS rychlost, ktera je legitimni merenie rychlosti,
        /// a ruzna integrace driftu gyra.</para>
        /// </summary>
        private static void OdomAnalysis(Variant full, Variant noC, Variant rel, HashSet<DateTime> moving)
        {
            Console.WriteLine();
            Console.WriteLine("10) ODOMETRICKA POZA (lp-grid-odometricka-soustava): korekce v gridu a unik pres rychlosti");
            Console.WriteLine("   a) posun obsahu gridu proti robotu za okno W bez pohybu (zmena transformace odom -> svet), za jizdy:");
            Console.WriteLine("      varianta          W     n    posun p50/p90/p99/max [m]        >0,2 m  >0,5 m   pootoceni p50/p90/max [deg]   draha p50 [m]  posun/draha p50 [%]");
            var shift90 = new Dictionary<double, double>();
            foreach (double w in new[] { 5.0, 10.0 })
                foreach (var v in new[] { full, noC })
                {
                    var sh = new Stats("posun"); var rot = new Stats("pootoceni"); var path = new Stats("draha"); var ratio = new Stats("posun/draha");
                    int over02 = 0, over05 = 0;
                    var s = v.Samples;
                    for (int i = 0; i < s.Count; i++)
                    {
                        if (!moving.Contains(s[i].T)) continue;
                        if (!TryPoseAt(s, s[i].T.AddSeconds(-w), out var a)) continue;
                        var b = s[i];
                        // T(t−W) = transformace odom → svet na zacatku okna, aplikovana na o(t).
                        double dth = Conversions.NormalizeOrientation(a.Th - a.OTh);
                        double c = Math.Cos(dth), sn = Math.Sin(dth);
                        double tx = a.X - (c * a.OX - sn * a.OY), ty = a.Y - (sn * a.OX + c * a.OY);
                        double px = c * b.OX - sn * b.OY + tx, py = sn * b.OX + c * b.OY + ty;
                        double d = Math.Sqrt(Sq(b.X - px) + Sq(b.Y - py));
                        sh.Add(d);
                        if (d > 0.2) over02++;
                        if (d > 0.5) over05++;
                        rot.Add(Math.Abs(Conversions.NormalizeOrientation((b.Th - b.OTh) - (a.Th - a.OTh))) * 180 / Math.PI);
                        double dr = Math.Sqrt(Sq(b.OX - a.OX) + Sq(b.OY - a.OY));
                        path.Add(dr);
                        if (dr > 1) ratio.Add(100 * d / dr);
                    }
                    if (v == full) shift90[w] = sh.Percentile(90);
                    Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                        "      {0,-15} {1,4:F0} s {2,5}   {3,5:F2} / {4,5:F2} / {5,5:F2} / {6,6:F2}    {7,5:F1} % {8,5:F1} %    {9,5:F2} / {10,5:F2} / {11,6:F2}      {12,6:F2}         {13,5:F1}",
                        v.Name, w, sh.Count, sh.Median, sh.Percentile(90), sh.Percentile(99), sh.Max,
                        sh.Count > 0 ? 100.0 * over02 / sh.Count : double.NaN, sh.Count > 0 ? 100.0 * over05 / sh.Count : double.NaN,
                        rot.Median, rot.Percentile(90), rot.Max, path.Median, ratio.Median));
                }

            Console.WriteLine("   b) unik pres rychlosti: posun odometricke pozy za okno (v ramci pozy na zacatku okna),");
            Console.WriteLine($"      '{full.Name}' proti '{rel.Name}' (horni mez - obsahuje i GPS rychlost), za jizdy:");
            Console.WriteLine("        W     n    |rozdil posunu| p50/p90/max [m]   podelne p50/p90 [m]   rozdil otoceni p50/p90/max [deg]   p90 uniku / p90 posunu gridu");
            var relByT = new Dictionary<DateTime, Sample>();
            foreach (var x in rel.Samples) relByT[x.T] = x;
            foreach (double w in new[] { 5.0, 10.0 })
            {
                var dd = new Stats("rozdil"); var along = new Stats("podelne"); var dr = new Stats("otoceni");
                var s = full.Samples;
                for (int i = 0; i < s.Count; i++)
                {
                    if (!moving.Contains(s[i].T)) continue;
                    if (!TryPoseAt(s, s[i].T.AddSeconds(-w), out var a)) continue;
                    if (!relByT.TryGetValue(s[i].T, out var rb) || !relByT.TryGetValue(a.T, out var ra)) continue;
                    var (fx, fy, fth) = Local(a, s[i]);
                    var (rx, ry, rth) = Local(ra, rb);
                    dd.Add(Math.Sqrt(Sq(fx - rx) + Sq(fy - ry)));
                    along.Add(Math.Abs(fx - rx));
                    dr.Add(Math.Abs(Conversions.NormalizeOrientation(fth - rth)) * 180 / Math.PI);
                }
                double ratio = shift90.TryGetValue(w, out var g90) && g90 > 0 ? dd.Percentile(90) / g90 : double.NaN;
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "      {0,4:F0} s {1,5}   {2,6:F3} / {3,6:F3} / {4,6:F3}        {5,6:F3} / {6,6:F3}        {7,6:F3} / {8,6:F3} / {9,6:F3}              {10,6:F3}",
                    w, dd.Count, dd.Median, dd.Percentile(90), dd.Max, along.Median, along.Percentile(90),
                    dr.Median, dr.Percentile(90), dr.Max, ratio));
            }
            Console.WriteLine("   (a) je to, co odometricka soustava z gridu odstrani; (b) je to, co v ni zustane navic proti ciste odometrii.)");
        }

        /// <summary>Posun a otoceni odometricke pozy z <paramref name="a"/> do <paramref name="b"/> v ramci pozy <paramref name="a"/>.</summary>
        private static (double X, double Y, double Th) Local(Sample a, Sample b)
        {
            double c = Math.Cos(a.OTh), sn = Math.Sin(a.OTh);
            double dx = b.OX - a.OX, dy = b.OY - a.OY;
            return (c * dx + sn * dy, -sn * dx + c * dy, Conversions.NormalizeOrientation(b.OTh - a.OTh));
        }

        /// <summary>
        /// <b>Proc fuze z rychlosti kol ujede vic nez enkodery?</b> (<c>lok-fuze-poza-pred-koly</c>,
        /// zmereno 1. 10. 2026.) <c>SDC2160Ex</c> razitkuje vzorek na ZACATKU cteni a rychlost
        /// pocita jako <c>Δenkoder / Δrazitko</c>. Kontroler posila v pravidelne periode (enkoder
        /// pribyva rovnomerne), ale radky chodi po seriove lince v davkach, takze razitka maji
        /// vzor ~12 / 12 / 9 ms a vzorek po kratkem intervalu hlasi o ~35 % vyssi rychlost.
        /// Integral „hodnota plati ZPETNE" (jak vznikla) to vyrusi presne; EKF ale merenie drzi
        /// DOPREDU, takze vysokou rychlost pocita i pres nasledujicich 12 ms.
        /// <para>Blok tiskne: rozpad intervalu, integral rychlosti obema pravidly proti enkoderum,
        /// samotny EKF krmeny jen <c>Odo/speed</c> a protifakt: rychlost z enkoderu pres N vzorku
        /// (okno pres celou periodu davek chybu razitek vyrusi).</para>
        /// </summary>
        private static void OdoTimingAnalysis(List<Message> msgs, FusionConfig fcfg)
        {
            var raw = msgs.OfType<MotorStateBase>().Where(m => m.HasMeasurement).OrderBy(m => m.TimeStamp).ToList();
            Console.WriteLine();
            Console.WriteLine("9) RAZITKA ODOMETRIE: integral rychlosti kol proti enkoderum, EKF jen z Odo/speed:");
            if (raw.Count < 10) { Console.WriteLine("   malo vzorku motoru"); return; }
            double V(MotorStateBase m) => 0.5 * (m.LeftWheelSpeed + m.RightWheelSpeed);
            double E(MotorStateBase m) => 0.5 * (m.LeftEncoder + m.RightEncoder);

            var dts = new Stats("interval mezi vzorky [ms]");
            int nShort = 0, nLong = 0;
            var vShort = new Stats("s"); var vLong = new Stats("l");
            double back = 0, fwd = 0, enc = 0;
            for (int i = 1; i < raw.Count; i++)
            {
                double dt = (raw[i].TimeStamp - raw[i - 1].TimeStamp).TotalSeconds;
                dts.Add(dt * 1000);
                enc += E(raw[i]) - E(raw[i - 1]);
                if (dt <= 0 || dt > 1) continue;
                back += V(raw[i]) * dt;         // hodnota plati ZPETNE (jak ji driver spocetl)
                fwd += V(raw[i - 1]) * dt;      // hodnota plati DOPREDU (jak ji drzi EKF)
                // Za jizdy: rychlost po kratkem (< 10,5 ms) a po dlouhem intervalu, pomer k sousedum.
                if (i + 1 < raw.Count && V(raw[i - 1]) > 0.5 && V(raw[i + 1]) > 0.5)
                {
                    double around = 0.5 * (V(raw[i - 1]) + V(raw[i + 1]));
                    if (dt * 1000 < 10.5) { nShort++; vShort.Add(V(raw[i]) / around); }
                    else { nLong++; vLong.Add(V(raw[i]) / around); }
                }
            }
            Console.WriteLine($"   vzorku {raw.Count}; " + dts.Line("ms"));

            // Cas jednotky (MotorStateBase verze 4, radek T= ze skriptu): interval podle jednotky
            // a jak se od nej lisi interval razitek. Po oprave ma razitko jit s jednotkou (rozdil
            // ~0) a radek "pole rychlosti ze zpravy" nize vyjit ~1,000.
            int withDev = raw.Count(m => m.HasDeviceTime);
            if (withDev == 0)
                Console.WriteLine("   cas jednotky: zaznam ho nenese (skript bez radku T= nebo binarka pred 1. 10. 2026)");
            else
            {
                var dDev = new Stats("interval podle jednotky [ms]");
                var dDiff = new Stats("|interval razitek - interval jednotky| [ms]");
                for (int i = 1; i < raw.Count; i++)
                {
                    if (!raw[i].HasDeviceTime || !raw[i - 1].HasDeviceTime) continue;
                    long d = raw[i].DeviceTimeMs - raw[i - 1].DeviceTimeMs;
                    if (d < 0) d += 1_000_000_000;   // SDC2160Ex.DeviceTimeModulus
                    if (d > 1000) continue;          // mezera / restart jednotky
                    dDev.Add(d);
                    dDiff.Add(Math.Abs((raw[i].TimeStamp - raw[i - 1].TimeStamp).TotalMilliseconds - d));
                }
                Console.WriteLine($"   cas jednotky nese {withDev} z {raw.Count} vzorku");
                Console.WriteLine("   " + dDev.Line("ms"));
                Console.WriteLine("   " + dDiff.Line("ms"));
            }
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "   za jizdy: po intervalu < 10,5 ms {0} vzorku, rychlost / prumer sousedu p50 {1:F3}; po delsim {2}, p50 {3:F3}",
                nShort, vShort.Median, nLong, vLong.Median));
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "   draha: enkodery {0:F2} m | integral rychlosti zpetne {1:F2} m ({2:F4}) | dopredu {3:F2} m ({4:F4})",
                enc, back, back / enc, fwd, fwd / enc));

            // EKF jen z rychlosti: dnesni pole rychlosti (N = 1 je totez co Δenc/Δrazitko) a okno pres N vzorku.
            Console.WriteLine("   EKF jen z rychlosti kol (posun / enkodery):");
            foreach (int nWin in new[] { 0, 1, 2, 3, 6 })
            {
                var ekf = new EKFModel(fcfg);
                double x0 = ekf.X[EKFModel.IX];
                DateTime last = raw[0].TimeStamp;
                for (int i = Math.Max(1, nWin); i < raw.Count; i++)
                {
                    double v;
                    if (nWin == 0) v = V(raw[i]);
                    else
                    {
                        double dtw = (raw[i].TimeStamp - raw[i - nWin].TimeStamp).TotalSeconds;
                        if (dtw <= 0.001) continue;
                        v = (E(raw[i]) - E(raw[i - nWin])) / dtw;
                    }
                    double dt = (raw[i].TimeStamp - last).TotalSeconds;
                    if (dt > 0) ekf.Predict(dt);
                    last = raw[i].TimeStamp;
                    ekf.Update(ScalarStateMeasurement.Velocity(v, fcfg.OdoSpeedStd, raw[i].TimeStamp, "Odo/speed"));
                }
                double d = ekf.X[EKFModel.IX] - x0;
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "     {0,-44} {1,9:F2} m   {2:F4}",
                    nWin == 0 ? "pole rychlosti ze zpravy (dnes)" : $"z enkoderu pres {nWin} vzorky (okno)", d, d / enc));
            }
            Console.WriteLine("   (pomer > 1 = fuze z rychlosti ujede vic, nez kola skutecne ujela)");
        }

        /// <summary>
        /// <b>Ujede poza vic nez kola?</b> (<c>lok-fuze-poza-pred-koly</c>.) Na primych useku
        /// (okno 30 s, smer prvni a druhe poloviny podle GPS se lisi o &lt; 3 deg, tetiva GPS
        /// &gt;= 20 m) parovy pomer tetivy pozy a drahy z kol (integral <c>(vL + vR)/2</c>,
        /// overeny proti enkoderum) a integral <c>V</c> ze stavu v kazde variante prehrani.
        /// Varianta bez zdroje, ktery pomer zvedal, ma vyjit ~1,000.
        /// <para>Okna se NEVYBIRAJI podle pomeru pozy a kol (to dela <c>posegps</c>; useknuti
        /// zvedalo median, tady se ukazalo, ze jen o ~0,005).</para>
        /// </summary>
        private static void ScaleAnalysis(List<Message> msgs, List<(DateTime T, double X, double Y)> gps,
                                          List<(string Name, List<Sample> S)> variants)
        {
            Console.WriteLine();
            Console.WriteLine("8) PODELNE MERITKO: tetiva pozy / draha z kol na primych usecich (okno 30 s):");
            var wheels = msgs.OfType<MotorStateBase>().Where(m => m.HasMeasurement)
                             .Select(m => (T: m.TimeStamp, V: 0.5 * (m.LeftWheelSpeed + m.RightWheelSpeed),
                                           E: 0.5 * (m.LeftEncoder + m.RightEncoder)))
                             .OrderBy(w => w.T).ToList();
            // Enkoder (kumulativni draha) v case t: nejblizsi vzorek motoru.
            double EncAt(DateTime t)
            {
                int lo = 0, hi = wheels.Count - 1;
                while (lo < hi) { int m = (lo + hi) / 2; if (wheels[m].T < t) lo = m + 1; else hi = m; }
                if (lo > 0 && (t - wheels[lo - 1].T) < (wheels[lo].T - t)) lo--;
                return wheels[lo].E;
            }
            const double win = 30;
            var windows = new List<(DateTime A, DateTime B, double Wheel, double Gps, double Enc)>();
            for (int i = 0; i < gps.Count; i += 50)
            {
                var a = gps[i];
                int j = gps.FindIndex(i, g => g.T >= a.T.AddSeconds(win));
                if (j < 0) break;
                var b = gps[j];
                if ((b.T - a.T).TotalSeconds > win + 0.5) continue;
                var mid = gps[gps.FindIndex(i, g => g.T >= a.T.AddSeconds(win / 2))];
                double az1 = Math.Atan2(mid.Y - a.Y, mid.X - a.X), az2 = Math.Atan2(b.Y - mid.Y, b.X - mid.X);
                double dAz = Math.Abs(Math.IEEERemainder(az2 - az1, 2 * Math.PI)) * 180 / Math.PI;
                double cg = Math.Sqrt(Sq(b.X - a.X) + Sq(b.Y - a.Y));
                if (dAz > 3 || cg < 20) continue;
                double wk = 0;
                for (int k = 1; k < wheels.Count; k++)
                {
                    if (wheels[k].T <= a.T || wheels[k].T > b.T) continue;
                    double dt = (wheels[k].T - wheels[k - 1].T).TotalSeconds;
                    if (dt > 0 && dt < 0.1) wk += wheels[k].V * dt;
                }
                if (wk > 1) windows.Add((a.T, b.T, wk, cg, Math.Abs(EncAt(b.T) - EncAt(a.T))));
            }
            Console.WriteLine($"   primych oken {windows.Count}; draha z kol celkem {windows.Sum(w => w.Wheel):F0} m");
            if (windows.Count == 0) return;
            var kg = new Stats("kola / tetiva GPS");
            foreach (var w in windows) kg.Add(w.Wheel / w.Gps);
            Console.WriteLine("   " + kg.Line());
            var ew = new Stats("enkodery / integral rychlosti kol");
            foreach (var w in windows) ew.Add(w.Enc / w.Wheel);
            Console.WriteLine("   " + ew.Line());
            Console.WriteLine("   varianta             n    poza/kola p10 / p50 / p90      souhrn (soucet tetiv / soucet kol)   poza/tetiva GPS p50   integral V / kola p50");
            foreach (var (name, smp) in variants)
            {
                var r = new Stats("r"); var rg = new Stats("g"); var rv = new Stats("v");
                double sp = 0, sw = 0;
                foreach (var w in windows)
                {
                    if (!TryPoseAt(smp, w.A, out var pa) || !TryPoseAt(smp, w.B, out var pb)) continue;
                    double cp = Math.Sqrt(Sq(pb.X - pa.X) + Sq(pb.Y - pa.Y));
                    r.Add(cp / w.Wheel); rg.Add(cp / w.Gps);
                    sp += cp; sw += w.Wheel;
                    // Integral V ze stavu (lichobeznik pres vzorky varianty, ~10 Hz).
                    int i0 = Lower(smp, w.A), i1 = Lower(smp, w.B);
                    double iv = 0;
                    for (int k = Math.Max(1, i0 + 1); k <= Math.Min(i1, smp.Count - 1); k++)
                    {
                        double dt = (smp[k].T - smp[k - 1].T).TotalSeconds;
                        if (dt > 0 && dt < 0.5) iv += 0.5 * (smp[k].V + smp[k - 1].V) * dt;
                    }
                    rv.Add(iv / w.Wheel);
                }
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "   {0,-17} {1,5}    {2,6:F4} / {3,6:F4} / {4,6:F4}         {5,6:F4}                          {6,6:F4}             {7,6:F4}",
                    name, r.Count, r.Percentile(10), r.Median, r.Percentile(90), sw > 0 ? sp / sw : double.NaN, rg.Median, rv.Median));
            }
            Console.WriteLine("   (> 1 = poza ujede vic nez kola; varianta, ve ktere zmizi, ukaze zdroj.)");
        }

        /// <summary>
        /// <b>Smaze LocalNavigator pri skoku pozy grid?</b> (<c>lok-skok-pozy-nedetekce</c>.)
        /// Pro kazdy snimek kamery v poradi streamu poza <c>GetStateAt(cas snimku)</c> z varianty S
        /// (ta odpovida jizde) a verdikt <see cref="PoseJumpDetector"/> postaru a ponovu. Obe verze
        /// si pamatuji kazdou pozu, takze u snimku s <c>dt &gt; 0</c> rozhoduji shodne - lisit se
        /// mohou jen snimky s casem pozadu. Skoky pozy (blok 5) se pak paruji se smazanim gridu.
        /// <para><b>Aproximace:</b> runtime se pta az po zpracovani snimku ve fronte stupne,
        /// tedy o neco pozdeji - do fuze uz muze dorazit dalsi merenie.</para>
        /// </summary>
        private static void GridResetAnalysis(Variant v)
        {
            const double MatchSec = 0.5;
            var f = v.Frames;
            Console.WriteLine();
            Console.WriteLine("7) MAZANI GRIDU PRI SKOKU POZY (PoseJumpDetector v casech snimku, varianta S):");
            if (f.Count == 0) { Console.WriteLine("   zadny snimek"); return; }
            var back = f.Skip(1).Where(x => x.Dt <= 0).ToList();
            var backMs = new Stats("|dt| snimku s casem pozadu [ms]");
            foreach (var x in back) backMs.Add(-x.Dt * 1000);
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "   snimku {0} (bez pozy zahozeno {1}), s casem pozadu (dt <= 0) {2} ({3:F1} %)",
                f.Count, v.FramesDropped, back.Count, 100.0 * back.Count / Math.Max(1, f.Count - 1)));
            if (back.Count > 0) Console.WriteLine("   " + backMs.Line("ms"));
            foreach (var g in f.Skip(1).GroupBy(x => x.Name ?? "").OrderBy(g => g.Key))
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "     kamera {0,-22} snimku {1,6}, s casem pozadu {2,6}",
                    g.Key, g.Count(), g.Count(x => x.Dt <= 0)));

            int oldN = f.Count(x => x.OldJump), newN = f.Count(x => x.NewJump);
            int onlyNew = f.Count(x => x.NewJump && !x.OldJump), onlyOld = f.Count(x => x.OldJump && !x.NewJump);
            int pingPong = 0;
            for (int i = 1; i < f.Count; i++) if (f[i].NewJump && f[i - 1].NewJump) pingPong++;
            Console.WriteLine($"   smazani gridu: postaru {oldN}, ponovu {newN} (navic {onlyNew}, chybi {onlyOld}); dvakrat po sobe ponovu {pingPong}");

            // Skoky pozy podle RobotStateMsg (tez meritko jako blok 5): kolik z nich grid smazalo?
            var js = Jumps(v.Samples);
            int hitOld = js.Count(j => f.Any(x => x.OldJump && Math.Abs((x.T - j.T).TotalSeconds) <= MatchSec));
            int hitNew = js.Count(j => f.Any(x => x.NewJump && Math.Abs((x.T - j.T).TotalSeconds) <= MatchSec));
            Console.WriteLine($"   skoku pozy (blok 5) {js.Count}: grid smazan do {MatchSec:F1} s postaru u {hitOld}, ponovu u {hitNew}");

            var list = f.Where(x => x.NewJump).ToList();
            if (list.Count == 0) return;
            Console.WriteLine("   cas snimku    kamera                    dt[ms]  posun[m]  kurz[deg]   v     postaru");
            foreach (var x in list.Take(40))
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "   {0:HH:mm:ss.fff}  {1,-24} {2,7:F1}  {3,7:F2}  {4,8:F1}  {5,5:F2}   {6}",
                    x.T, x.Name, x.Dt * 1000, x.Moved, x.TurnedDeg, x.V, x.OldJump ? "ano" : "NE - spolknut"));
            if (list.Count > 40) Console.WriteLine($"   ... a dalsich {list.Count - 40}");
        }

        /// <summary>
        /// <b>Drzi limit kroku na poze, kterou vidi rizeni?</b> Pro kazde odeslani koridoru: posun
        /// AKTUALNI pozy (cas posledniho RobotStateMsg) mezi stavem pred vlozenim merenia a po nem,
        /// rozlozeny KOLMO k hrane (to limit omezuje, <c>MaxStep</c>) a PODEL ni (to neomezuje nic)
        /// a zmena kurzu. Merenie ma cas SNIMKU, takze se vklada do historie a ocas se prepocita.
        /// </summary>
        private static void EffectAnalysis(List<SendEffect> e)
        {
            Console.WriteLine();
            Console.WriteLine("6) UCINEK JEDNOHO ODESLANI KORIDORU NA AKTUALNI POZU (pred / po vlozeni, varianta S):");
            if (e.Count == 0) { Console.WriteLine("   zadne odeslani"); return; }
            var perp = new Stats("kolmo k hrane [m]"); var along = new Stats("podel hrany [m]");
            var dth = new Stats("|zmena kurzu| [deg]"); var lag = new Stats("stari snimku [s]");
            int over = 0, withLim = 0;
            foreach (var x in e)
            {
                perp.Add(x.Perp); along.Add(x.Along); dth.Add(Math.Abs(x.DTheta));
                lag.Add((x.Now - x.T).TotalSeconds);
                if (!double.IsNaN(x.MaxLat)) { withLim++; if (x.Perp > x.MaxLat * 1.05 + 0.01) over++; }
            }
            Console.WriteLine("   " + perp.Line()); Console.WriteLine("   " + along.Line());
            Console.WriteLine("   " + dth.Line()); Console.WriteLine("   " + lag.Line());
            Console.WriteLine($"   kolmy posun NAD limitem (MaxStep): {over} z {withLim} odeslani s limitem");
            Console.WriteLine("   nejvetsi posuny (kolmo + podel):");
            Console.WriteLine("   cas snimku    stari[s]  kolmo  limit  podel  dKurz[deg]");
            foreach (var x in e.OrderByDescending(x => x.Perp + x.Along).Take(15))
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "   {0:HH:mm:ss.f}   {1,6:F2}  {2,5:F2}  {3,5:F2}  {4,5:F2}   {5,7:F2}",
                    x.T, (x.Now - x.T).TotalSeconds, x.Perp, x.MaxLat, x.Along, x.DTheta));
        }

        /// <summary>
        /// <b>Skoky pozy: udelal je koridor?</b> Stejne meritko jako <c>ARBot.Analyze nav</c> blok 1
        /// (posun mezi po sobe jdoucimi pozami minus <c>|v|·dt + 0,05</c> nad 0,5 m), ale ve variante
        /// S koridorem i BEZ nej. Skok, ktery je i ve variante BEZ (do ±0,3 s), koridor nezpusobil
        /// — typicky usazovani pozy na GPS po startu. Casova souvislost s merenim koridoru nestaci:
        /// koridor posila 2× za sekundu, takze nejake jeho merenie je „tesne pred" skoro vzdy.
        /// </summary>
        private static void JumpAnalysis(List<Sample> recorded, List<Sample> withC, List<Sample> noC)
        {
            const double MatchSec = 0.3;
            var jr = Jumps(recorded); var js = Jumps(withC); var jb = Jumps(noC);
            bool In(List<(DateTime T, double D, double V, double Dir)> l, DateTime t)
                => l.Any(x => Math.Abs((x.T - t).TotalSeconds) <= MatchSec);

            Console.WriteLine();
            Console.WriteLine("5) SKOKY POZY (posun minus |v|*dt nad 0,5 m, jako nav blok 1): udelal je koridor?");
            Console.WriteLine($"   zaznam {jr.Count}, S koridorem {js.Count} (drah {js.Sum(x => x.D):F1} m), BEZ koridoru {jb.Count} (drah {jb.Sum(x => x.D):F1} m)");
            int shared = js.Count(x => In(jb, x.T));
            Console.WriteLine($"   ze skoku S je i ve variante BEZ (do {MatchSec:F1} s): {shared} -> koridor je NEZPUSOBIL; jen v S: {js.Count - shared}");
            if (js.Count == 0) return;
            Console.WriteLine("   cas           skok [m]    v    smer    i BEZ?");
            foreach (var x in js.Take(40))
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "   {0:HH:mm:ss.f}   {1,7:F2}  {2,5:F2}  {3,6:F0}    {4}",
                    x.T, x.D, x.V, x.Dir, In(jb, x.T) ? "ano" : "NE - koridor"));
            if (js.Count > 40) Console.WriteLine($"   ... a dalsich {js.Count - 40}");
        }

        /// <summary>Skoky pozy mezi po sobe jdoucimi vzorky: posun minus <c>|v|·dt + 0,05</c> nad 0,5 m.</summary>
        private static List<(DateTime T, double D, double V, double Dir)> Jumps(List<Sample> s)
        {
            const double JumpM = 0.5;
            var j = new List<(DateTime, double, double, double)>();
            for (int i = 1; i < s.Count; i++)
            {
                double dt = (s[i].T - s[i - 1].T).TotalSeconds;
                if (dt <= 0 || dt > 1.0) continue;
                double dx = s[i].X - s[i - 1].X, dy = s[i].Y - s[i - 1].Y, d = Math.Sqrt(dx * dx + dy * dy);
                if (d - (Math.Abs(s[i - 1].V) * dt + 0.05) > JumpM)
                    j.Add((s[i].T, d, s[i - 1].V, Math.Atan2(dy, dx) * 180 / Math.PI));
            }
            return j;
        }

        private static bool NearestMoving(List<Sample> rec, DateTime t)
        {
            int i = Lower(rec, t);
            if (i >= rec.Count) i = rec.Count - 1;
            if (i < 0) return false;
            return Math.Abs(rec[i].V) > 0.2 && Math.Abs((rec[i].T - t).TotalSeconds) < 0.2;
        }

        // ------------------------------------------------------------------ predstih pozy pred GPS

        /// <summary>
        /// <b>Predstih pozy pred GPS a oprava razitek odometrie</b> (prikaz <c>predstih</c>, temata
        /// <c>lok-koridor-hranova-lokalizace</c> a <c>lok-fuze-poza-pred-koly</c>).
        ///
        /// <para>1. 10. 2026 (binarka pred 9afb50c) byla poza s korekcemi koridoru soustavne PRED GPS
        /// (FreeRun p50 +6 m, Track az +11 m). Vysvetleni: razitka odometrie (vzor 12/12/9 ms)
        /// nadsazuji drahu z kol o ~1,9 %, koridor srazi podelnou sigmu a GPS se sigmou 30 m to
        /// nestahne. Oprava (cas z motorove jednotky) je v kodu, ale jizda s ni neni - tady se proto
        /// PREHRAJE: z casu prichodu se odhadne perioda jednotky, poskladaji se jeji tiky, projdou
        /// <see cref="DeviceClock"/> (tentyz kod jako driver) a rychlost se spocte z enkoderu pres
        /// interval jednotky (jako <c>SDC2160Ex</c>).</para>
        ///
        /// <para>Vysledek 11. 10. 2026: velky predstih s opravou mizi, ale mechanismus trva - koridor
        /// srazi podelnou sigmu a GPS se sigmou 30 m netahne, takze se hromadi zbytkove meritko kol
        /// (drift ~−0,2 m/min) a pocatecni posun. Proto blok se sklonem po usecich; rozhodnuti
        /// o <c>gpsposstd</c> / <c>corridorstd</c> zustava (protifakt pres <c>--set=gpsposstd=</c>).</para>
        /// </summary>
        public static void RunPredstih(RecordFile rec, string mapOverride, double maxEdgeArg, string setText)
        {
            var ctx = Prepare(rec, mapOverride, maxEdgeArg, setText);
            if (ctx == null) return;
            var (c, origin, net, maxEdge) = (ctx.C, ctx.Origin, ctx.Net, ctx.MaxEdge);
            var (msgs, frames, recorded) = (ctx.Msgs, ctx.Frames, ctx.Recorded);

            var fixedMsgs = FixOdometryTiming(msgs);
            if (fixedMsgs == null) return;

            var withC = RunVariant("S koridorem", true, c, origin, net, maxEdge, msgs, frames: frames);
            var withCFix = RunVariant("S kor., odo opr.", true, c, origin, net, maxEdge, fixedMsgs, frames: frames);
            var noC = RunVariant("BEZ koridoru", false, c, origin, net, maxEdge, msgs);
            var noCFix = RunVariant("BEZ kor., odo opr.", false, c, origin, net, maxEdge, fixedMsgs);

            Console.WriteLine();
            Console.WriteLine("1) OVERENI MERIDLA: varianta S koridorem proti zaznamenanym RobotStateMsg");
            PrintDiff("  poloha |replay - zaznam|", withC.Samples, recorded, out _);

            OdoTimingAnalysis(fixedMsgs, BuildFusionConfig(c, origin));
            Console.WriteLine("   (blok 9 NAD OPRAVENOU odometrii: radek \"pole rychlosti ze zpravy\" ma vyjit ~1,000)");

            var fcfg = BuildFusionConfig(c, origin);
            var gpsOk = msgs.OfType<GPSState>().Where(g => g.IsFixed && DefaultMeasurementMapper.PositionRejectReason(g, fcfg) == null)
                            .OrderBy(g => g.TimeStamp).ToList();
            var gpsLocal = gpsOk.Select(g => { var p = origin.ToLocal(g.Latitude, g.Longitude); return (T: g.TimeStamp, X: (double)p.X, Y: (double)p.Y); }).ToList();
            var gpsCourse = gpsOk
                .Where(g => g.DynamicOrientation.HasValue && (g.Speed ?? g.DynamicSpeed ?? 0) >= 0.5)
                .Select(g => { var p = origin.ToLocal(g.Latitude, g.Longitude); return (T: g.TimeStamp, X: (double)p.X, Y: (double)p.Y, Course: g.DynamicOrientation.Value, V: g.Speed ?? g.DynamicSpeed ?? 0); })
                .ToList();
            var moving = new HashSet<DateTime>(recorded.Where(s => Math.Abs(s.V) > 0.2).Select(s => s.T));
            var varianty = new List<(string Name, List<Sample> S)>
            {
                ("zaznam (runtime)", recorded), (withC.Name, withC.Samples), (withCFix.Name, withCFix.Samples),
                (noC.Name, noC.Samples), (noCFix.Name, noCFix.Samples),
            };
            AlongTrackAnalysis(varianty, gpsCourse, moving);
            SignedAlongByMinute(varianty, gpsCourse, moving);
            AlongDriftSlope(varianty, gpsCourse, moving);
            ScaleAnalysis(msgs, gpsLocal, varianty);
        }

        /// <summary>
        /// Prepise <c>MotorStateBase</c> tak, jak by je vyrobil driver po oprave 9afb50c (cas
        /// z motorove jednotky), nad zaznamem, ktery cas jednotky nenese. Vraci novy seznam zprav
        /// (tytez indexy), nebo <c>null</c>, kdyz neni co opravovat.
        ///
        /// <para><b>Predpoklad:</b> jednotka vzorkuje pravidelne (enkoder pribyva v kazdem vzorku
        /// o stejny kus, DeviceClock: „po 11 ms"); jitter je jen v case prichodu. Perioda se
        /// odhadne z casu prichodu (soucet intervalu / pocet period, zaokrouhleni intervalu na
        /// periody), a prevod na cas aplikace i interval dela <see cref="DeviceClock"/> jako
        /// v driveru.</para>
        ///
        /// <para><b>Ztracene vs. zdrzene vzorky.</b> Mezera v casech prichodu muze byt dvoji: linka
        /// vzorky ZDRZELA a pak je posle v davce (zadny nechybi, tik roste o jednu periodu na
        /// vzorek), nebo se vzorky ZTRATILY (tik poskoci o vic period). Rozhodne to, jestli posun
        /// <c>r = prichod − k·P</c> po mezere TRVALE vzroste: bere se minimum <c>r</c> pres okno
        /// <see cref="ZtrataOknoSec"/> dopredu (dorazena davka ma latenci zase malou, ztrata ne).
        /// Prvni verze brala kazdou mezeru jako ztratu - cas jednotky pak po zahlceni linky utekl
        /// dopredu o stovky ms a <c>DeviceClock</c> ho dohanel 0,5 ms/s (25. 9. latence p50 283 ms).</para>
        /// </summary>
        internal static List<Message> FixOdometryTiming(List<Message> msgs)
        {
            var idx = new List<int>();
            for (int i = 0; i < msgs.Count; i++)
                if (msgs[i] is MotorStateBase m && m.HasMeasurement) idx.Add(i);
            Console.WriteLine();
            Console.WriteLine("0) OPRAVA RAZITEK ODOMETRIE (emulace casu jednotky, 9afb50c):");
            if (idx.Count < 100) { Console.WriteLine("   malo vzorku motoru"); return null; }
            if (idx.Any(i => ((MotorStateBase)msgs[i]).HasDeviceTime))
            {
                Console.WriteLine("   zaznam uz nese cas jednotky - opravovat neni co (porovnej fusionreplay blok 9)");
                return null;
            }

            var a = idx.Select(i => ((MotorStateBase)msgs[i]).TimeStamp).ToList();
            // Perioda: nejdriv prumer kratkych intervalu, pak soucet / pocet period.
            var kratke = new List<double>();
            for (int k = 1; k < a.Count; k++)
            {
                double d = (a[k] - a[k - 1]).TotalMilliseconds;
                if (d > 0 && d < 30) kratke.Add(d);
            }
            double p = kratke.Average();
            for (int it = 0; it < 3; it++)
            {
                double sum = 0; long n = 0;
                for (int k = 1; k < a.Count; k++)
                {
                    double d = (a[k] - a[k - 1]).TotalMilliseconds;
                    if (d <= 0 || d > 1000) continue;
                    sum += d; n += Math.Max(1, (long)Math.Round(d / p));
                }
                p = sum / n;
            }

            // Tik jednotky k·P + ztracene periody: dopredne minimum posunu r = prichod − k·P.
            int nV = a.Count;
            var r = new double[nV];
            for (int k = 0; k < nV; k++) r[k] = (a[k] - a[0]).TotalMilliseconds - k * p;
            var mDopredu = new double[nV];
            var fronta = new LinkedList<int>();   // indexy s rostoucim r (monotonni fronta)
            for (int k = nV - 1; k >= 0; k--)
            {
                while (fronta.Count > 0 && r[fronta.Last.Value] >= r[k]) fronta.RemoveLast();
                fronta.AddLast(k);
                while ((a[fronta.First.Value] - a[k]).TotalSeconds > ZtrataOknoSec) fronta.RemoveFirst();
                mDopredu[k] = r[fronta.First.Value];
            }
            var ticky = new double[nV];
            double ztracenoPer = 0;
            for (int k = 0; k < nV; k++)
            {
                ticky[k] = k * p + (mDopredu[k] - mDopredu[0]);
                if (k > 0)
                {
                    // Interval jednotky aspon pul periody (drift odhadu nesmi obratit poradi).
                    if (ticky[k] < ticky[k - 1] + 0.5 * p) ticky[k] = ticky[k - 1] + 0.5 * p;
                    double navic = (ticky[k] - ticky[k - 1]) / p - 1;
                    if (navic > 0.5) ztracenoPer += navic;
                }
            }

            // ZTRACENE PERIODY PODLE ENKODERU (nalez kontroly 11. 10. 2026). Z casu prichodu nejde
            // poznat, KDE v davce po zaseku vzorky chybi - dopredne minimum je prida prvnimu vzorku
            // po mezere. 1. 10. 15:15:41-43 (zasek procesu 1,19 s, 33 ztracenych period) tak prvni
            // vzorek dostal 375 ms na 36,6 mm (0,1 m/s) a vzorek na konci davky, ktery ve skutecnosti
            // nese ztracene periody (301,7 mm), jednu periodu - 27,4 m/s. Ztracene periody se proto
            // v okoli udalosti (RozlozeniSec dopredu) rozdeli tem vzorkum, ktere nesou vic pohybu,
            // nez odpovida jedne periode (nad 1,5 × median prirustku v okoli). Kdyz enkoder misto
            // neukaze (robot stoji), zustane rozlozeni z casu prichodu.
            var enc = idx.Select(i => 0.5 * (((MotorStateBase)msgs[i]).LeftEncoder + ((MotorStateBase)msgs[i]).RightEncoder)).ToList();
            int presunuto = 0;
            for (int k = 1; k < nV; k++)
            {
                double navic = (ticky[k] - ticky[k - 1]) / p - 1;
                if (navic <= 0.5) continue;
                int j = k;
                while (j + 1 < nV && ticky[j + 1] - ticky[k] <= RozlozeniSec * 1000) j++;
                var de = new List<double>();
                for (int i = k; i <= j; i++) de.Add(Math.Abs(enc[i] - enc[i - 1]));
                var srt = de.OrderBy(x => x).ToList();
                double med = srt[srt.Count / 2];
                if (!(med > 1e-4)) continue;   // robot stoji - enkoder misto neukaze
                var prebytek = de.Select(x => Math.Max(0, x - 1.5 * med)).ToList();
                double sumPreb = prebytek.Sum();
                if (sumPreb < 0.5 * med * navic) continue;   // enkoder ztratu nevysvetli - nechat
                // Novy rozpis intervalu v [k, j]: kazdy vzorek perioda (k: bez navic) + ztracene
                // periody umerne prebytku pohybu. Soucet (tedy cas konce udalosti) se zachova.
                double celkem = ticky[j] - ticky[k - 1];
                double zbyva = celkem - (j - k + 1) * p;
                double t = ticky[k - 1];
                for (int i = k; i <= j; i++)
                {
                    t += p + zbyva * prebytek[i - k] / sumPreb;
                    ticky[i] = t;
                }
                ticky[j] = ticky[k - 1] + celkem;   // presne zachovat konec (zaokrouhleni)
                presunuto++;
                k = j;
            }

            var clock = new DeviceClock(1_000_000_000);
            var outMsgs = new List<Message>(msgs);
            int bezIntervalu = 0, mezer = 0;
            var lat = new List<double>();
            MotorStateBase prev = null;
            DateTime prevTs = default;
            for (int k = 0; k < idx.Count; k++)
            {
                var m = (MotorStateBase)msgs[idx[k]];
                if (k > 0 && (a[k] - a[k - 1]).TotalMilliseconds > 1.5 * p) mezer++;
                long tick = (long)Math.Round(ticky[k]) % 1_000_000_000;
                var mapped = clock.Map(tick, m.TimeStamp);
                DateTime ts = mapped?.Time ?? m.TimeStamp;
                if (mapped.HasValue) lat.Add(clock.LastLatencyMs);
                // Jako SDC2160Ex: interval jednotky, po (re)synchronizaci interval razitek.
                double dt = mapped?.DeltaMs is long dMs ? dMs / 1000.0
                          : prev != null ? (ts - prevTs).TotalSeconds : 0;
                if (!(mapped?.DeltaMs is long)) bezIntervalu++;
                double vl = 0, vr = 0;
                if (prev != null && dt > 0.001)
                {
                    vl = (m.LeftEncoder - prev.LeftEncoder) / dt;
                    vr = (m.RightEncoder - prev.RightEncoder) / dt;
                }
                outMsgs[idx[k]] = new MotorStateBase(m.IsEmergencyStop, m.LeftEncoder, m.RightEncoder, m.Voltage,
                                                     m.LeftMotorCurrent, m.RightMotorCurrent, vl, vr,
                                                     hasMeasurement: true, deviceTimeMs: mapped.HasValue ? tick : -1)
                                 { TimeStamp = ts };
                prev = m; prevTs = ts;
            }
            lat.Sort();
            double vMax = 0;
            foreach (int i in idx)
            {
                var mm = (MotorStateBase)outMsgs[i];
                vMax = Math.Max(vMax, Math.Max(Math.Abs(mm.LeftWheelSpeed), Math.Abs(mm.RightWheelSpeed)));
            }
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "   ztracene periody rozdeleny podle enkoderu u {0} udalosti; nejvetsi |rychlost kola| po oprave {1:F2} m/s",
                presunuto, vMax));
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "   vzorku {0}; odhadnuta perioda jednotky {1:F4} ms; mezer v prichodu (> 1,5 periody) {2}, z toho ztraceno" +
                " celkem {7:F0} period; synchronizaci hodin {3}; vzorku bez intervalu jednotky {4};" +
                " latence prichodu proti odhadu p50 {5:F1} / p99 {6:F1} ms",
                idx.Count, p, mezer, clock.Syncs, bezIntervalu,
                lat.Count > 0 ? lat[lat.Count / 2] : double.NaN, lat.Count > 0 ? lat[(int)(0.99 * (lat.Count - 1))] : double.NaN,
                ztracenoPer));
            return outMsgs;
        }

        /// <summary>
        /// <b>Sklon podelne chyby</b> [m/min] po usecich se stalym smerem jizdy (kurz z GPS do 45°
        /// od zacatku useku, aspon 2 min a 100 fixu): linearni regrese podelne odchylky se znamenkem
        /// na case. Zbytkova chyba meritka kol se s koridorem hromadi (GPS se sigmou 30 m ji podelne
        /// nestahne) a v souhrnnem medianu se schova, kdyz robot jezdi tam a zpet (meni se znamenko).
        /// Nalez kontroly 11. 10. 2026: s opravenou odometrii zbyva ~−0,16 m/min.
        /// </summary>
        private static void AlongDriftSlope(List<(string Name, List<Sample> S)> variants,
                                            List<(DateTime T, double X, double Y, double Course, double V)> gps,
                                            HashSet<DateTime> moving)
        {
            // Useky podle smeru (stejne pro vsechny varianty).
            var useky = new List<(int Od, int Do)>();
            int zac = 0;
            for (int k = 1; k <= gps.Count; k++)
            {
                bool konec = k == gps.Count
                             || Math.Abs(Conversions.NormalizeOrientation(gps[k].Course - gps[zac].Course)) > Math.PI / 4
                             || (gps[k].T - gps[k - 1].T).TotalSeconds > 5;
                if (!konec) continue;
                if (k - zac >= 100 && (gps[k - 1].T - gps[zac].T).TotalSeconds >= 120) useky.Add((zac, k - 1));
                zac = k;
            }
            Console.WriteLine();
            Console.WriteLine($"   Sklon podelne chyby po usecich se stalym smerem (>= 2 min, {useky.Count} useku) [m/min], + = poza utika dopredu:");
            Console.WriteLine("   varianta             median   vazeny prumer   min / max      useky (delka min: sklon)");
            var mv = variants.Select(v => v.S.Where(x => moving.Contains(x.T)).ToList()).ToList();
            for (int vi = 0; vi < variants.Count; vi++)
            {
                var sklony = new List<(double Sklon, double Min)>();
                foreach (var (od, dok) in useky)
                {
                    double sx = 0, sy = 0, sxx = 0, sxy = 0; int n = 0;
                    var t0 = gps[od].T;
                    for (int k = od; k <= dok; k++)
                    {
                        var g = gps[k];
                        if (!TryPoseAt(mv[vi], g.T, out var p)) continue;
                        double a = Math.Cos(g.Course) * (p.X - g.X) + Math.Sin(g.Course) * (p.Y - g.Y);
                        double t = (g.T - t0).TotalMinutes;
                        sx += t; sy += a; sxx += t * t; sxy += t * a; n++;
                    }
                    if (n < 50) continue;
                    double den = n * sxx - sx * sx;
                    if (!(den > 0)) continue;
                    sklony.Add(((n * sxy - sx * sy) / den, (gps[dok].T - t0).TotalMinutes));
                }
                if (sklony.Count == 0) { Console.WriteLine($"   {variants[vi].Name,-18} (zadny usek)"); continue; }
                var serazene = sklony.Select(x => x.Sklon).OrderBy(x => x).ToList();
                double vazeny = sklony.Sum(x => x.Sklon * x.Min) / sklony.Sum(x => x.Min);
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "   {0,-18} {1,7:F2}   {2,12:F2}   {3,6:F2} / {4,5:F2}   {5}",
                    variants[vi].Name, serazene[serazene.Count / 2], vazeny, serazene[0], serazene[serazene.Count - 1],
                    string.Join(", ", sklony.Select(x => string.Format(CultureInfo.InvariantCulture, "{0:F1}: {1:+0.00;-0.00}", x.Min, x.Sklon)))));
            }
        }

        /// <summary>Okoli udalosti se ztracenymi periodami, ve kterem se rozdeluji podle enkoderu [s casu jednotky].</summary>
        private const double RozlozeniSec = 2.0;

        /// <summary>Jak daleko dopredu se hleda, jestli posun po mezere trva (ztrata), nebo zmizi (zdrzeni) [s].</summary>
        private const double ZtrataOknoSec = 5.0;

        /// <summary>Podelna chyba se znamenkem (+ = poza PRED GPS) po minutach za jizdy, rozklad podle kurzu z GPS.</summary>
        private static void SignedAlongByMinute(List<(string Name, List<Sample> S)> variants,
                                                List<(DateTime T, double X, double Y, double Course, double V)> gps,
                                                HashSet<DateTime> moving)
        {
            Console.WriteLine();
            Console.WriteLine("   Po minutach: podelne se znamenkem p50 [m] (+ = poza PRED GPS), za jizdy");
            Console.WriteLine("   min    n   " + string.Join("  ", variants.Select(v => $"{v.Name,18}")));
            if (gps.Count == 0) return;
            var t0 = gps[0].T;
            var mv = variants.Select(v => v.S.Where(x => moving.Contains(x.T)).ToList()).ToList();
            foreach (var grp in gps.GroupBy(g => (int)((g.T - t0).TotalSeconds / 60)))
            {
                var bunky = new List<string>();
                int n = 0;
                for (int vi = 0; vi < variants.Count; vi++)
                {
                    var st = new Stats("");
                    foreach (var g in grp)
                    {
                        if (!TryPoseAt(mv[vi], g.T, out var p)) continue;
                        st.Add(Math.Cos(g.Course) * (p.X - g.X) + Math.Sin(g.Course) * (p.Y - g.Y));
                    }
                    n = Math.Max(n, st.Count);
                    bunky.Add(string.Format(CultureInfo.InvariantCulture, "{0,18:F2}", st.Median));
                }
                if (n < 10) continue;
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "   {0,3} {1,5}   {2}", grp.Key, n, string.Join("  ", bunky)));
            }
        }

        private static Variant RunVariant(string name, bool send, Dictionary<string, (string Value, string Origin)> c,
                                          GeoReference origin, RoadNetwork net, double maxEdge, List<Message> msgs,
                                          bool lateral = true, bool heading = true, List<FrameMark> frames = null,
                                          Func<IMeasurement, bool> keep = null, Action<FusionConfig> tweak = null,
                                          DateTime? dumpFrom = null, Action<AsyncFusionEngine> onEngine = null,
                                          Func<DateTime, long, double, double> headingOffset = null,
                                          bool headingOffsetOnly = false)
        {
            var fcfg = BuildFusionConfig(c, origin);
            tweak?.Invoke(fcfg);      // varianta konfigurace fuze (A/B kompasu) - mapper ji bere odtud
            var engine = new AsyncFusionEngine(new EKFModel(fcfg));
            onEngine?.Invoke(engine); // napr. odber verdiktu merenii (chybyab)
            var kcfg = BuildCorridorConfig(c, send, maxEdge);
            // Rozbor podelne chyby: ktera polovina mereni koridoru co dela. SendHeading je vlastnost
            // konfigurace (runtime ji ma taky), pricnou vypina jen replay.
            kcfg.SendHeading = kcfg.SendHeading && heading;
            var v = new Variant
            {
                Name = name, Send = send, Engine = engine,
                Mapper = new DefaultMeasurementMapper(fcfg, engine),   // CERSTVY mapper (je stavovy)
                Corridor = new CorridorReplay(net, origin, kcfg) { SendLateral = lateral, DumpFrom = dumpFrom,
                                                                   HeadingOffset = headingOffset,
                                                                   HeadingOffsetOnly = headingOffsetOnly },
            };
            bool depotSeen = false;
            DateTime lastPoseT = default;
            // Snimky: jako LocalNavigator.Process - GetStateAt(cas snimku), null = zahodit, jinak detektor.
            var detOld = new PoseJumpDetector { CheckBackwardTime = false };
            var detNew = new PoseJumpDetector();
            int fi = 0;
            RobotState prevFrame = null;
            for (int mi = 0; mi < msgs.Count; mi++)
            {
                for (; frames != null && fi < frames.Count && frames[fi].Pos <= mi; fi++)
                {
                    var fs = engine.GetStateAt(frames[fi].T);
                    if (fs == null) { v.FramesDropped++; continue; }
                    double fdx = prevFrame == null ? 0 : fs.X - prevFrame.X, fdy = prevFrame == null ? 0 : fs.Y - prevFrame.Y;
                    v.Frames.Add(new FrameCheck
                    {
                        T = frames[fi].T, Name = frames[fi].Name,
                        Dt = prevFrame == null ? double.NaN : (fs.TimeStamp - prevFrame.TimeStamp).TotalSeconds,
                        Moved = Math.Sqrt(fdx * fdx + fdy * fdy),
                        TurnedDeg = prevFrame == null ? 0 : Conversions.NormalizeOrientation(fs.Theta - prevFrame.Theta) * 180 / Math.PI,
                        V = fs.V,
                        OldJump = detOld.Check(fs.X, fs.Y, fs.Theta, fs.V, fs.Omega, fs.TimeStamp),
                        NewJump = detNew.Check(fs.X, fs.Y, fs.Theta, fs.V, fs.Omega, fs.TimeStamp),
                    });
                    prevFrame = fs;
                }
                var m = msgs[mi];
                switch (m)
                {
                    case SensorStateBase s:
                        foreach (var meas in v.Mapper.ToMeasurements(s))
                            if (keep == null || keep(meas)) engine.Enqueue(meas);
                        break;
                    case MagCalMsg mc:
                        // Faze mise magcal blokuje kurz z pole (registr 23 vymazany); merenia z ni nejsou.
                        foreach (var _ in v.Mapper.ToMeasurements(mc)) { }
                        break;
                    case RoadCorridorMsg rc:
                    {
                        // Ucinek na AKTUALNI pozu (cas posledniho RobotStateMsg): stav pred a po
                        // vlozeni merenia. Limit kroku plati v case SNIMKU - tady je videt, co z nej
                        // zbyde na poze, kterou vidi rizeni.
                        int before = v.Corridor.Out.Count;
                        var s0 = lastPoseT == default ? null : engine.GetStateAt(lastPoseT);
                        v.Corridor.Process(rc, engine);
                        if (s0 != null && v.Corridor.Out.Count > before)
                        {
                            var lat = v.Corridor.Out.Skip(before).FirstOrDefault(o => !o.Heading);
                            var s1 = engine.GetStateAt(lastPoseT);
                            if (lat != null && s1 != null)
                            {
                                double dx = s1.X - s0.X, dy = s1.Y - s0.Y;
                                double dth = s1.Theta - s0.Theta;
                                while (dth > Math.PI) dth -= 2 * Math.PI;
                                while (dth < -Math.PI) dth += 2 * Math.PI;
                                v.Effects.Add(new SendEffect
                                {
                                    T = lat.T, Now = lastPoseT,
                                    Perp = Math.Abs(dx * lat.NX + dy * lat.NY),
                                    Along = Math.Abs(-dx * lat.NY + dy * lat.NX),
                                    DTheta = dth * 180 / Math.PI, MaxLat = lat.MaxStep,
                                });
                            }
                        }
                        break;
                    }
                    case RobotStateMsg r:
                        lastPoseT = r.TimeStamp;
                        var st = engine.GetStateAt(r.TimeStamp);
                        if (st != null)
                        {
                            bool bg = st.TryGetSensorError(StateLayout.GyroBiasName, out var bge);
                            bool bc = st.TryGetSensorError(StateLayout.CompassBiasName, out var bce);
                            v.Samples.Add(new Sample
                            {
                                T = r.TimeStamp, X = st.X, Y = st.Y, Th = st.Theta, V = st.V,
                                SigmaAlong = SigmaAlong(st),
                                OX = st.OdomX, OY = st.OdomY, OTh = st.OdomTheta,
                                Bg = bg ? bge.Value : double.NaN, BgStd = bg ? bge.Std : double.NaN,
                                Bc = bc ? bce.Value : double.NaN, BcStd = bc ? bce.Std : double.NaN,
                            });
                        }
                        break;
                    case MissionMsg mm:
                        // RobotourMission.ArmingAtDepot: InitializePosition(prumer fixu, max(rozptyl, 0,3 m)).
                        if (mm.HasDepot && !depotSeen)
                        {
                            depotSeen = true;
                            var p = origin.ToLocal(LLA.FromDegrees(mm.DepotLatDeg, mm.DepotLonDeg));
                            double std = Math.Max(mm.HasFixInfo ? mm.FixSpreadM : 0, 0.3);
                            engine.InitializePosition(p.X, p.Y, std, mm.TimeStamp);
                            v.DepotInits.Add((mm.TimeStamp, p.X, p.Y));
                        }
                        else if (!mm.HasDepot) depotSeen = false;
                        break;
                }
            }
            return v;
        }

        /// <summary>Sigma polohy podel kurzu pozy: sqrt(uᵀ P u), u = (cos θ, sin θ).</summary>
        private static double SigmaAlong(RobotState st)
        {
            var p = st.Covariance;
            if (p == null || p.RowCount <= EKFModel.IY) return double.NaN;
            double ux = Math.Cos(st.Theta), uy = Math.Sin(st.Theta);
            double v = ux * ux * p[EKFModel.IX, EKFModel.IX] + 2 * ux * uy * p[EKFModel.IX, EKFModel.IY]
                     + uy * uy * p[EKFModel.IY, EKFModel.IY];
            return v > 0 ? Math.Sqrt(v) : double.NaN;
        }

        /// <summary>
        /// <b>Rozbor PODELNE chyby proti GPS</b> — proc vychazi s korekcemi z koridoru hur.
        ///
        /// <para>Tri veci, ktere tabulka A/B smichala:</para>
        /// <list type="bullet">
        /// <item><b>Smer rozkladu.</b> A/B rozklada rozdil podle kurzu TE KTERE pozy - varianty maji
        /// ruzny kurz, takze „podelne" neni u obou totez. Tady se rozklada podle <b>kurzu z GPS</b>
        /// (Doppler, fix nad 0,5 m/s) a se ZNAMENKEM: + = poza je PRED GPS.</item>
        /// <item><b>Latence GPS.</b> Razitko fixu je cas prijmu, poloha je starsi. Pri konstantni
        /// latenci L je poza pred GPS o v·L i kdyz je presna. Tiskne se casovy posun τ, pri kterem
        /// je varianta GPS nejbliz (GPS(t) proti poze(t − τ)): varianta, ktera GPS VERNE SLEDUJE,
        /// ma nejlepsi τ blizko 0 - ta presna ma τ ≈ L.</item>
        /// <item><b>Sila GPS.</b> Sigma polohy podel kurzu z kovariance filtru: kdyz ji koridor
        /// srazi (vazbami v P), GPS podelne tahne slabeji a chyba obvodu kola zustane.</item>
        /// </list>
        /// </summary>
        private static void AlongTrackAnalysis(List<(string Name, List<Sample> S)> variants,
                                               List<(DateTime T, double X, double Y, double Course, double V)> gps,
                                               HashSet<DateTime> moving)
        {
            Console.WriteLine();
            Console.WriteLine("4) PODELNA CHYBA PROTI GPS - rozbor (rozklad podle KURZU Z GPS, + = poza PRED GPS, jen za jizdy):");
            Console.WriteLine("   varianta             n    podelne se znam. p50 [m]  |podelne| p50/p90   |celkem| p50   podelne/v p50 [s]   nejlepsi posun tau [s] -> |celkem| p50   sigma podel z P p50/p90 [m]");
            foreach (var (name, s) in variants)
            {
                var mv = s.Where(x => moving.Contains(x.T)).ToList();
                var signed = new Stats(""); var abs = new Stats(""); var tot = new Stats(""); var casove = new Stats("");
                foreach (var g in gps)
                {
                    if (!TryPoseAt(mv, g.T, out var p)) continue;
                    double dx = p.X - g.X, dy = p.Y - g.Y;
                    double a = Math.Cos(g.Course) * dx + Math.Sin(g.Course) * dy;
                    signed.Add(a); abs.Add(Math.Abs(a)); tot.Add(Math.Sqrt(dx * dx + dy * dy));
                    if (g.V >= 0.5) casove.Add(a / g.V);
                }
                // Rozsah -5 .. +8 s (do 11. 10. 2026 -1 .. +2 s: varianty s velkym predstihem koncily na mezi).
                double bestTau = double.NaN, bestTot = double.MaxValue;
                for (int k = -50; k <= 80; k++)
                {
                    double tau = k * 0.1;
                    var st = new Stats("");
                    foreach (var g in gps)
                    {
                        if (!TryPoseAt(mv, g.T - TimeSpan.FromSeconds(tau), out var p)) continue;
                        st.Add(Math.Sqrt(Sq(p.X - g.X) + Sq(p.Y - g.Y)));
                    }
                    if (st.Count > 20 && st.Median < bestTot) { bestTot = st.Median; bestTau = tau; }
                }
                var sig = new Stats("");
                foreach (var x in mv) sig.Add(x.SigmaAlong);
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "   {0,-18} {1,5}         {2,6:F2}               {3,5:F2} / {4,5:F2}      {5,5:F2}          {10,6:F2}            {6,5:F1}  ->  {7,5:F2}                   {8,6:F2} / {9,6:F2}",
                    name, signed.Count, signed.Median, abs.Median, abs.Percentile(90), tot.Median,
                    bestTau, bestTot == double.MaxValue ? double.NaN : bestTot, sig.Median, sig.Percentile(90), casove.Median));
            }
            Console.WriteLine("   Cist: varianta, jejiz nejlepsi tau je blizko 0, GPS VERNE SLEDUJE (i s jeji latenci) - ne nutne");
            Console.WriteLine("   spravnou polohu. Mala sigma podel = GPS podelne skoro netahne. ⚠️ tau minimalizuje CELKOVOU");
            Console.WriteLine("   odchylku (i pricnou), takze jako latence GPS je slaby; \"podelne/v\" je podelna odchylka v sekundach");
            Console.WriteLine("   jizdy - u presne pozy by to byla latence GPS (razitko fixu = cas prijmu).");
        }

        /// <summary>Poza nejblizsi casu t (do 0,06 s) ze vzorku po ~0,1 s.</summary>
        private static bool TryPoseAt(List<Sample> s, DateTime t, out Sample p)
        {
            p = default;
            int i = Lower(s, t);
            int best = -1; double bd = 0.06;
            for (int k = Math.Max(0, i - 1); k <= Math.Min(s.Count - 1, i); k++)
            {
                double dt = Math.Abs((s[k].T - t).TotalSeconds);
                if (dt <= bd) { bd = dt; best = k; }
            }
            if (best < 0) return false;
            p = s[best];
            return true;
        }

        // ------------------------------------------------------------------ meritka

        private static int Lower(List<Sample> s, DateTime t)
        {
            int lo = 0, hi = s.Count;
            while (lo < hi) { int mid = (lo + hi) / 2; if (s[mid].T < t) lo = mid + 1; else hi = mid; }
            return lo;
        }

        private static void PrintDiff(string label, List<Sample> a, List<Sample> b, out DateTime? worstAt)
        {
            var byT = new Dictionary<DateTime, Sample>();
            foreach (var x in b) byT[x.T] = x;
            var dp = new Stats(label + " [m]");
            var dh = new Stats(label.Replace("poloha", "kurz") + " [deg]");
            double worst = -1; worstAt = null;
            foreach (var x in a)
            {
                if (!byT.TryGetValue(x.T, out var y)) continue;
                double d = Math.Sqrt(Sq(x.X - y.X) + Sq(x.Y - y.Y));
                dp.Add(d);
                dh.Add(Math.Abs(Conversions.NormalizeOrientation(x.Th - y.Th)) * 180 / Math.PI);
                if (d > worst) { worst = d; worstAt = x.T; }
            }
            Console.WriteLine(dp.Line("m"));
            Console.WriteLine(dh.Line("deg"));
        }

        private static void PrintDiffTimeline(List<Sample> a, List<Sample> b)
        {
            var byT = new Dictionary<DateTime, Sample>();
            foreach (var x in b) byT[x.T] = x;
            if (a.Count == 0) return;
            var t0 = a[0].T;
            Console.Write("     rozdil polohy po minutach (max v minute) [m]:");
            foreach (var g in a.Where(x => byT.ContainsKey(x.T)).GroupBy(x => (int)((x.T - t0).TotalSeconds / 60)))
            {
                double mx = g.Max(x => { var y = byT[x.T]; return Math.Sqrt(Sq(x.X - y.X) + Sq(x.Y - y.Y)); });
                Console.Write(string.Format(CultureInfo.InvariantCulture, " {0}:{1:F2}", g.Key, mx));
            }
            Console.WriteLine();
        }

        private static (Stats D, double OverHalf, double Over2) RoadMetrics(RoadNetwork net, GeoReference origin,
                                                                           double roadWidth, List<Sample> s)
        {
            var d = new Stats("od osy site");
            int half = 0, two = 0, n = 0;
            foreach (var x in s)
            {
                var cand = net.NearestEdges(origin.ToLLA(x.X, x.Y), 1);
                if (cand.Count == 0) continue;
                var e = cand[0];
                double wa = e.Edge.From.Width > 0 ? e.Edge.From.Width : roadWidth;
                double wb = e.Edge.To.Width > 0 ? e.Edge.To.Width : roadWidth;
                double w = wa + (wb - wa) * Math.Max(0, Math.Min(1, e.T));
                n++;
                d.Add(e.DistanceM);
                if (e.DistanceM > w / 2) half++;
                if (e.DistanceM > 2) two++;
            }
            return (d, n > 0 ? 100.0 * half / n : double.NaN, n > 0 ? 100.0 * two / n : double.NaN);
        }

        /// <summary>|poza − GPS| celkem, pricne a podelne (vuci kurzu pozy), GPS do 0,1 s od vzorku.</summary>
        private static (Stats Tot, Stats Lat, Stats Along) GpsMetrics(List<Sample> s, List<(DateTime T, double X, double Y)> gps)
        {
            var tot = new Stats("poza-GPS"); var lat = new Stats("pricne"); var along = new Stats("podelne");
            int j = 0;
            foreach (var x in s)
            {
                while (j < gps.Count - 1 && gps[j + 1].T <= x.T) j++;
                int best = -1; double bd = 0.1;
                for (int k = Math.Max(0, j - 1); k <= Math.Min(gps.Count - 1, j + 1); k++)
                {
                    double dt = Math.Abs((gps[k].T - x.T).TotalSeconds);
                    if (dt <= bd) { bd = dt; best = k; }
                }
                if (best < 0) continue;
                double dx = x.X - gps[best].X, dy = x.Y - gps[best].Y;
                tot.Add(Math.Sqrt(dx * dx + dy * dy));
                lat.Add(Math.Abs(-Math.Sin(x.Th) * dx + Math.Cos(x.Th) * dy));
                along.Add(Math.Abs(Math.Cos(x.Th) * dx + Math.Sin(x.Th) * dy));
            }
            return (tot, lat, along);
        }

        /// <summary>
        /// <b>Opakovany pruchod:</b> pro vzorek (po 1 m drahy) vzdalenost k nejblizsimu vzorku JINEHO
        /// pruchodu (casovy odstup nad <paramref name="minGapSec"/>), jen kdyz je do 10 m — jinak to
        /// misto podruhe navstivene neni. Robot jede po teze ceste, takze velky rozestup = chyba pozy
        /// (plus skutecny rozdil v pricne poloze jizdy, radove desitky cm).
        /// </summary>
        private static Stats Revisit(List<Sample> s, double minGapSec)
        {
            var st = new Stats("opakovany pruchod");
            var pts = new List<Sample>();
            foreach (var x in s)
                if (pts.Count == 0 || Math.Sqrt(Sq(x.X - pts[^1].X) + Sq(x.Y - pts[^1].Y)) >= 1.0) pts.Add(x);
            foreach (var p in pts)
            {
                double best = double.MaxValue;
                foreach (var q in s)
                {
                    if (Math.Abs((q.T - p.T).TotalSeconds) < minGapSec) continue;
                    double d = Sq(q.X - p.X) + Sq(q.Y - p.Y);
                    if (d < best) best = d;
                }
                best = Math.Sqrt(best);
                if (best < 10) st.Add(best);
            }
            return st;
        }

        /// <summary>
        /// Zaznamenana merenia koridoru (<c>measdiag=Corridor</c>) proti prepocitanym: shoda casu
        /// a hodnoty. Parovani podle razitka snimku a druhu (kurz ma |z| ≤ π a jde po pricnem).
        /// </summary>
        private static void CompareDiag(List<MeasurementDiagMsg> diag, List<Emitted> outList)
        {
            if (diag.Count == 0)
            {
                Console.WriteLine("  (zaznam nema MeasurementDiagMsg Corridor - hodnoty merenii nejde porovnat)");
                return;
            }
            var byT = outList.GroupBy(o => o.T).ToDictionary(g => g.Key, g => g.ToList());
            var recByT = diag.GroupBy(d => d.TimeStamp).ToDictionary(g => g.Key, g => g.ToList());
            int matchedT = 0;
            var dLat = new Stats("|dz| pricne [m]"); var dHdg = new Stats("|dz| kurz [deg]");
            foreach (var kv in recByT)
            {
                if (!byT.TryGetValue(kv.Key, out var mine)) continue;
                matchedT++;
                // Poradi v ramci casu: pricne, pak kurz (Send). Diag nese totez poradi po casech.
                var rl = kv.Value.Where(d => d.Z != null && d.Z.Length == 1).ToList();
                var ml = mine;
                for (int i = 0; i < Math.Min(rl.Count, ml.Count); i++)
                {
                    // Druh u zaznamu neznam - vezmi nejblizsi z mych stejneho casu.
                    var best = ml.OrderBy(o => o.Heading
                        ? Math.Abs(Conversions.NormalizeOrientation(o.Z - rl[i].Z[0]))
                        : Math.Abs(o.Z - rl[i].Z[0])).First();
                    if (best.Heading) dHdg.Add(Math.Abs(Conversions.NormalizeOrientation(best.Z - rl[i].Z[0])) * 180 / Math.PI);
                    else dLat.Add(Math.Abs(best.Z - rl[i].Z[0]));
                }
            }
            int recTimes = recByT.Count, myTimes = byT.Count;
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "  merenia do fuze: zaznam {0} ({1} snimku), replay {2} ({3} snimku), shodnych snimku {4}",
                diag.Count, recTimes, outList.Count, myTimes, matchedT));
            Console.WriteLine("    " + dLat.Line("m"));
            Console.WriteLine("    " + dHdg.Line("deg"));
        }
    }
}
