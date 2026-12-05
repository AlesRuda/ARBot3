using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ARBot.Analyze
{
    /// <summary>
    /// Offline analyza zaznamu (<c>Records/*.rec</c>). Konzolovy nastroj — <b>zamerne
    /// v repozitari</b>: analyzatory se driv psaly jednorazove mimo projekt a kazde dalsi sezeni
    /// je muselo postavit znovu (viz doc/devlog.md, 23. 8. 2026). Namerene cislo je uzitecne jen
    /// tehdy, kdyz ho jde zopakovat — a u RANSACu, jehoz vysledek zavisi na losovani, to plati
    /// dvojnasob (od 30. 9. 2026 je seedovany, takze tentyz vstup da tentyz vysledek).
    ///
    /// <para>Pouziti: <c>ARBot.Analyze corridor &lt;zaznam.rec&gt; [--old-window=60]</c>.
    /// Bez cesty vezme nejnovejsi zaznam v <c>Records/</c>.</para>
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
            if (args.Length == 0) { Usage(); return 1; }

            string cmd = args[0].ToLowerInvariant();
            string path = args.Skip(1).FirstOrDefault(a => !a.StartsWith("--")) ?? Newest();
            double oldWindow = Arg(args, "--old-window", 60);

            // Cena kroku EKF podle rozmeru stavu (faze 5, A0-10) zaznam nepotrebuje.
            if (cmd == "ekfbench")
            {
                EkfBenchReport.Run(Text(args, "--n"), (int)Arg(args, "--iter", 200000));
                return 0;
            }

            // Mereni proti pravde zaznam nepotrebuje — cte adresar s testovaci sadou.
            if (cmd == "backproject" && Text(args, "--truth") != null)
            {
                BackProjectReport.Truth(Text(args, "--truth"),
                                        Text(args, "--model") ?? DefaultModel(),
                                        args.Any(a => a == "--bgr"),
                                        Text(args, "--png"),
                                        (byte)Arg(args, "--truththreshold", 128),
                                        args.Any(a => a == "--resizecenter"));
                return 0;
            }

            // Syntetika zaznam nepotrebuje — pravdu si generuje sama.
            if (cmd == "corridorfit" && args.Any(a => a == "--synth"))
            {
                CorridorFitReport.Synth((int)Arg(args, "--trials", 300),
                                        (int)Arg(args, "--rep", 12),
                                        Arg(args, "--gross", 0),
                                        Arg(args, "--huberk", 1.5),
                                        (int)Arg(args, "--regate", 2));
                return 0;
            }

            // Souhrn rozkladu posunu koridoru cte adresar s vystupy rozkladkoridoru, ne zaznam.
            if (cmd == "rozkladsouhrn")
            {
                RozkladSummary.Run(args.Skip(1).FirstOrDefault(a => !a.StartsWith("--")));
                return 0;
            }

            // Souhrn M8 pres jizdy cte adresar s vystupy kompasab --jenm8, ne zaznam.
            if (cmd == "m8souhrn")
            {
                M8Summary.Run(args.Skip(1).FirstOrDefault(a => !a.StartsWith("--")));
                return 0;
            }

            // Trasa nad mapou zaznam nepotrebuje - cte .osm.
            if (cmd == "route")
            {
                RouteReport.Run(Text(args, "--map"), Text(args, "--from"), Text(args, "--to"),
                                Arg(args, "--roadwidth", 3), !args.Any(a => a == "--noprune"));
                return 0;
            }

            // Montaz kamer z roviny zeme umi i vic zaznamu najednou (--adresar), proto pred otevrenim jednoho.
            if (cmd == "montaz")
            {
                List<string> zaznamy;
                MontazReport.Nastaveni nastaveni;
                try
                {
                    zaznamy = MontazReport.Zaznamy(path, Text(args, "--adresar"), Text(args, "--vynechat"));
                    nastaveni = new MontazReport.Nastaveni
                    {
                        Snimku = (int)Arg(args, "--snimku", 150),
                        VMin = Arg(args, "--vmin", 0.2),
                        WMax = Arg(args, "--wmax", 0.3),
                        Vse = args.Any(a => a == "--vse"),
                        RMin = Arg(args, "--rmin", 0.5),
                        RMax = Arg(args, "--rmax", 2.5),
                        MaxZ = Arg(args, "--maxz", 0.15),
                        KrokPx = (int)Arg(args, "--krok", 3),
                        Prah = Arg(args, "--prah", 0.03),
                        MinSnimkuJizdy = (int)Arg(args, "--minsnimku", 20),
                        PpOpraveno = args.Any(a => a == "--pp-opraveno"),
                        Od = Datum(Text(args, "--od")),
                        Do = Datum(Text(args, "--do")),
                        Csv = Text(args, "--csv"),
                    };
                }
                catch (Exception ex) when (ex is ArgumentException or IOException)
                {
                    Console.Error.WriteLine($"montaz: {ex.Message}");
                    return 1;
                }
                if (zaznamy.Count == 0) { Console.Error.WriteLine("Zadny zaznam nenalezen."); return 1; }
                MontazReport.Run(zaznamy, nastaveni);
                return 0;
            }

            // Detekce objektu umi vic zaznamu najednou (--adresar), stejne jako montaz.
            if (cmd == "objekty")
            {
                List<string> zaznamy;
                var tridy = (HashSet<int>)null;
                try
                {
                    zaznamy = MontazReport.Zaznamy(path, Text(args, "--adresar"), Text(args, "--vynechat"));
                    string seznam = Text(args, "--tridy");
                    if (seznam != null)
                    {
                        tridy = new HashSet<int>();
                        foreach (var t in seznam.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                        {
                            int id = ARBot.Common.Vision.Detection.CocoClasses.IdOf(t);
                            if (id < 0) throw new ArgumentException($"neznama trida '{t}' (jmena COCO, napr. person,bench,dog)");
                            tridy.Add(id);
                        }
                    }
                }
                catch (Exception ex) when (ex is ArgumentException or IOException)
                {
                    Console.Error.WriteLine($"objekty: {ex.Message}");
                    return 1;
                }
                if (zaznamy.Count == 0) { Console.Error.WriteLine("Zadny zaznam nenalezen."); return 1; }
                ObjektyReport.Run(zaznamy, new ObjektyReport.Nastaveni
                {
                    Model = Text(args, "--model") ?? ARBot.Common.Configuration.RepoPaths.Resolve("models/yolox/yolox_s.onnx"),
                    KrokS = Arg(args, "--krok", 0.5),
                    Prah = (float)Arg(args, "--prah", 0.3),
                    Nms = (float)Arg(args, "--nms", 0.45),
                    Limit = (int)Arg(args, "--limit", 0),
                    Vlakna = (int)Arg(args, "--vlakna", 4),
                    Tridy = tridy,
                    Png = Text(args, "--png"),
                    PngNaTridu = (int)Arg(args, "--pngnatridu", 3),
                    Csv = Text(args, "--csv"),
                });
                return 0;
            }

            if (path == null) { Console.Error.WriteLine("Zadny zaznam nenalezen."); return 1; }
            Console.WriteLine($"Zaznam: {path}");
            Console.WriteLine();

            using (var rec = new RecordFile(path))
            {
                switch (cmd)
                {
                    case "corridor": CorridorReport.Run(rec, oldWindow); return 0;
                    case "corridorfit":
                        CorridorFitReport.Replay(rec, (int)Arg(args, "--rep", 12),
                                                 (int)Arg(args, "--limit", 400),
                                                 Arg(args, "--huberk", 1.5),
                                                 (int)Arg(args, "--regate", 2),
                                                 Arg(args, "--truewidth", 0),
                                                 Arg(args, "--axisy", double.NaN));
                        return 0;
                    case "edgebias":
                        EdgeBiasReport.Run(rec, Arg(args, "--truewidth", 2.0),
                                           Arg(args, "--axisy", 0),
                                           (int)Arg(args, "--limit", 400));
                        return 0;
                    case "grid":
                        GridReport.Run(rec, (int)Arg(args, "--limit", 400),
                                       Arg(args, "--roadwidth", 2.0));
                        return 0;
                    case "sigma":
                        SigmaReport.Run(rec, Arg(args, "--truedx", double.NaN),
                                        Arg(args, "--truedy", double.NaN),
                                        Arg(args, "--skip", 0.0));
                        return 0;
                    case "corrections": CorrectionsReport.Run(rec); return 0;
                    case "freerun":
                        FreeRunReport.Run(rec, Arg(args, "--axisy", double.NaN),
                                          Arg(args, "--truewidth", 0));
                        return 0;
                    case "heading":
                        HeadingReferencesReport.Run(rec, args.Any(a => a == "--nogt"),
                                                    Text(args, "--csv"), Arg(args, "--bin", 60));
                        return 0;
                    case "dump": CorridorReport.Dump(rec); return 0;
                    case "occupancy": OccupancyReport.Run(rec); return 0;
                    case "probres":
                        // --mininliers = PEVNA brana pro srovnani (do 29. 9. 2026 profil 20),
                        // --inliers = brana v % radku jako runtime (corridorinliers=, vychozi z CorridorConfig).
                        ProbResolutionReport.Run(rec, (int)Arg(args, "--limit", 0), (int)Arg(args, "--skip", 0),
                                                 (int)Arg(args, "--size", 128), (int)Arg(args, "--mininliers", 20),
                                                 Arg(args, "--inliers", new ARBot.Common.Localization.CorridorConfig().MinInliersPercent));
                        return 0;
                    case "wedge":
                        // --wedgefill= a --maxspeed= bez zadani = hodnota ze zaznamu (vypis konfigurace).
                        WedgeReport.Run(rec, (int)Arg(args, "--limit", 300),
                                        Arg(args, "--wedgefill", double.NaN),
                                        Arg(args, "--wedgeconf",
                                            new ARBot.Common.Occupancy.OccupancyIntegratorConfig().WedgeFillConfidence),
                                        Arg(args, "--maxspeed", double.NaN));
                        return 0;
                    case "localplan":
                        LocalPlanReport.Run(rec, Arg(args, "--bin", 10), Arg(args, "--unreach", 0.3),
                                            Arg(args, "--from", double.NaN), Arg(args, "--to", double.NaN));
                        return 0;
                    case "envelope":
                        EnvelopeReport.Run(rec, Arg(args, "--bin", 20), Arg(args, "--maxlag", 0.6),
                                           Arg(args, "--safedist", double.NaN),
                                           Arg(args, "--maxspeed", double.NaN));
                        return 0;
                    case "poses": PoseStampReport.Run(rec, (int)Arg(args, "--limit", 400)); return 0;
                    case "log": LogReport.Run(rec, Text(args, "--filter"), (int)Arg(args, "--limit", 0)); return 0;
                    case "hold": HoldReport.Run(rec, Arg(args, "--before", 1.0), Arg(args, "--after", 3.0),
                                                args.Any(a => a == "--estop")); return 0;
                    case "cameras" when args.Any(a => a == "--vypadky"):
                        CameraFramesReport.RunEpisodes(rec, Arg(args, "--gap", 1.0), Arg(args, "--freeze", 1.0)); return 0;
                    case "cameras": CameraFramesReport.Run(rec, (int)Arg(args, "--limit", 400),
                                                            (int)Arg(args, "--skip", 0),
                                                            Text(args, "--png")); return 0;
                    case "gps":
                        // Brana a sigma GPS se ctou ze zaznamu (od 13. 10. 2026); --maxdop/--minsat/--posstd
                        // je prepisou. --kurz = zdroj kurzu mrtveho odhadu v A2b, --meritko=0 = zarovnani
                        // bez meritka (jako do 13. 10.), --brana=0 = A2b ze vsech platnych fixu (vychozi jen z pustenych branou).
                        GpsReport.Run(rec, Arg(args, "--minstand", 0),
                                      Arg(args, "--maxdop", 0), (int)Arg(args, "--minsat", 0),
                                      Arg(args, "--standtol", 0), Arg(args, "--minjizda", 0),
                                      Arg(args, "--mindraha", 0), Arg(args, "--posstd", 0),
                                      Text(args, "--kurz"), Arg(args, "--meritko", 1) != 0,
                                      Arg(args, "--brana", 1) != 0);
                        return 0;
                    case "vn100":
                        // --bref / --incl = referencni vektor pole z registru 21 (|B| a sklon).
                        // Cte se ZE SENZORU, tady je jen posledni prectena hodnota jako default:
                        // registr 21 (0,199158; 0,0119037; 0,447158) -> 0,4896 G a 65,95 deg
                        // (model pole magmodel=, vnprobe.sh 12. 9. 2026; default srovnan 29. 9.).
                        // Do 29. 9. tu byl stary registr 21 pred magmodel= (0,4818 G, 60,9 deg) -
                        // na zaznamy pred 8. 9. 2026 ho zadej rucne.
                        Vn100Report.Run(rec, Arg(args, "--bref", 0.4896), Arg(args, "--incl", 65.95),
                                      Arg(args, "--camwin", 3.0), Arg(args, "--camdead", 0.5));
                        return 0;
                    case "magcal":
                        // --bref = referencni |B| [G] z registru 21; default je posledni prectena
                        // hodnota senzoru (model pole) -> 0,4896 G, srovnano 29. 9. 2026 (drive
                        // 0,4818 z registru 21 pred magmodel=). Viz doc/plan-vn100-kalibrace.md.
                        MagCalReport.Run(rec, Arg(args, "--bref", 0.4896), Text(args, "--reg47"));
                        return 0;
                    case "backproject" when Text(args, "--compare") != null:
                        // Srovnavaci mrizka (vstup | histogram | modely) misto mereni.
                        BackProjectCompare.Run(rec, Text(args, "--compare"),
                                               (int)Arg(args, "--pocet", 4),
                                               Text(args, "--kamera"),
                                               Text(args, "--png"),
                                               args.Any(a => a == "--bgr"));
                        return 0;
                    case "backproject":
                        BackProjectReport.Run(rec,
                                              Text(args, "--model") ?? DefaultModel(),
                                              (int)Arg(args, "--limit", 100),
                                              (int)Arg(args, "--skip", 0),
                                              args.Any(a => a == "--bgr"),
                                              Text(args, "--png"));
                        return 0;
                    case "corridorstd":
                        {
                            string std = Text(args, "--std");
                            CorridorStdReport.Run(rec,
                                (Text(args, "--sigmas") ?? "0,0.1,0.3,0.5,1,2,5")
                                    .Split(',').Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray(),
                                Arg(args, "--jump", 0.5),
                                (Text(args, "--slew") ?? "0,0.1,0.2,0.3,0.5,1")
                                    .Split(',').Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray(),
                                std == null ? (double?)null : double.Parse(std, CultureInfo.InvariantCulture),
                                (Text(args, "--hslew") ?? "0,1,2,3,5,10,20")
                                    .Split(',').Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray());
                            return 0;
                        }
                    case "nav":
                        NavReport.Run(rec, Arg(args, "--jump", 0.5), (int)Arg(args, "--top", 25), Text(args, "--phi"));
                        return 0;
                    case "mission":
                        MissionReport.Run(rec, Text(args, "--camera"), Text(args, "--png"),
                                          (int)Arg(args, "--limit", 0));
                        return 0;
                    case "bumps":
                        BumpReport.Run(rec, Arg(args, "--ds", 0.01), Arg(args, "--minspeed", 0.15),
                                       Arg(args, "--maxlag", 2.0), Arg(args, "--madk", 3.0),
                                       Arg(args, "--refractory", 0.10),
                                       Arg(args, "--pairlo", 0.20), Arg(args, "--pairhi", 1.20),
                                       (int)Arg(args, "--top", 20), Arg(args, "--hp", 0.3),
                                       Text(args, "--from"), Text(args, "--to"),
                                       (int)Arg(args, "--detail", 0),
                                       Arg(args, "--straight", 10.0), Arg(args, "--rozvor", 0.35),
                                       (int)Arg(args, "--depth", 0));
                        return 0;
                    case "singleedge":
                        SingleEdgeReport.Run(rec, Text(args, "--map"), Arg(args, "--roadwidth", 3),
                                             Arg(args, "--bin", 30), Arg(args, "--maxskew", 400),
                                             Text(args, "--sweep"));
                        return 0;
                    case "assocwhy":
                        AssocWhyReport.Run(rec, Text(args, "--map"), Arg(args, "--roadwidth", 3),
                                           Arg(args, "--floorhdg", 5), Arg(args, "--margin", 4),
                                           Arg(args, "--singlestd", 1), Arg(args, "--maxedge", double.PositiveInfinity),
                                           Arg(args, "--floorlong", 3), Arg(args, "--jelfloorlong", 0),
                                           (int)Arg(args, "--jelk", 4), (int)Arg(args, "--k", 0));
                        return 0;
                    case "assocreplay":
                        AssocReplayReport.Run(rec, Text(args, "--map"), Arg(args, "--roadwidth", 3),
                                              Arg(args, "--maxedge", 8), Text(args, "--floors"),
                                              Text(args, "--margins"));
                        return 0;
                    case "posegps":
                        PoseGpsReport.Run(rec, Arg(args, "--bin", 10));
                        return 0;
                    case "compassab":
                        FusionReplayReport.RunCompassAB(rec, Text(args, "--map"), Arg(args, "--maxedge", double.NaN),
                                                        Arg(args, "--minspeed", 0.8));
                        return 0;
                    case "gpsduvera":
                        FusionReplayReport.RunGpsTrust(rec, System.IO.Path.GetFileNameWithoutExtension(path), Text(args, "--map"),
                                                       Arg(args, "--maxedge", double.NaN), Text(args, "--set"),
                                                       Text(args, "--var"));
                        return 0;
                    case "kurzmedian":
                        FusionReplayReport.RunMedianHeading(rec, System.IO.Path.GetFileNameWithoutExtension(path), Text(args, "--map"),
                                                            Arg(args, "--maxedge", double.NaN), Arg(args, "--minspeed", 0.8));
                        return 0;
                    case "naklonab":
                        FusionReplayReport.RunTiltAB(rec, System.IO.Path.GetFileNameWithoutExtension(path), Text(args, "--map"),
                                                     Arg(args, "--maxedge", double.NaN), Arg(args, "--minspeed", 0.8), Text(args, "--set"));
                        return 0;
                    case "kompasab":
                        // --jenm8: jen M8 (prenos chyby kurzu koridoru do biasu kompasu, skok na prechodu useku).
                        if (args.Contains("--jenm8"))
                            FusionReplayReport.RunCompassBiasM8(rec, System.IO.Path.GetFileNameWithoutExtension(path), Text(args, "--map"),
                                                                Arg(args, "--maxedge", double.NaN), Arg(args, "--minspeed", 0.8),
                                                                Text(args, "--set"), Arg(args, "--delta", 2));
                        else
                            FusionReplayReport.RunCompassBiasAB(rec, Text(args, "--map"), Arg(args, "--maxedge", double.NaN),
                                                                Arg(args, "--minspeed", 0.8), Arg(args, "--holdout", 60),
                                                                Text(args, "--set"));
                        return 0;
                    case "rozkladkoridoru":
                        // --snimky: body hran prepocitat ze snimku (s opravenou projekci leve kamery) a prolozit znovu.
                        if (args.Contains("--snimky"))
                        {
                            FusionReplayReport.RunCorridorSplitFrames(rec, System.IO.Path.GetFileNameWithoutExtension(path), Text(args, "--map"),
                                                                      Arg(args, "--maxedge", double.NaN), Text(args, "--set"),
                                                                      Arg(args, "--okno", 8), (int)Arg(args, "--krok", 1));
                            return 0;
                        }
                        FusionReplayReport.RunCorridorSplit(rec, System.IO.Path.GetFileNameWithoutExtension(path), Text(args, "--map"),
                                                            Arg(args, "--maxedge", double.NaN), Arg(args, "--minspeed", 0.8),
                                                            Text(args, "--set"), Arg(args, "--okno", 8), Arg(args, "--yawtest", 0));
                        return 0;
                    case "chybyab":
                        FusionReplayReport.RunSensorErrorAB(rec, Text(args, "--map"), Arg(args, "--maxedge", double.NaN),
                                                            Arg(args, "--minspeed", 0.8), Arg(args, "--dr", 0));
                        return 0;
                    case "fusionreplay":
                        FusionReplayReport.Run(rec, Text(args, "--map"), Arg(args, "--maxedge", double.NaN),
                                               Arg(args, "--revisit", 60), Text(args, "--set"),
                                               Text(args, "--dumpassoc"), Text(args, "--svg"),
                                               Arg(args, "--svghalf", 50), Arg(args, "--svgtrack", 15));
                        return 0;
                    case "drive":
                        DriveReport.Run(rec, Arg(args, "--maxspeed", double.NaN),
                                        Arg(args, "--from", 0), Arg(args, "--to", double.MaxValue));
                        return 0;
                    case "truth": TruthReport.Run(rec, Arg(args, "--skip", 20), Arg(args, "--bin", 60)); return 0;
                    case "zasek":
                        {
                            var zv = new ZasekReport.Volby
                            {
                                From = Arg(args, "--from", double.NaN),
                                To = Arg(args, "--to", double.NaN),
                                Png = Text(args, "--png"),
                                Radius = Arg(args, "--radius", 1.5),
                                Lookback = Arg(args, "--lookback", 120),
                                Frames = args.Any(a => a == "--frames"),
                                FrameStep = (int)Arg(args, "--framestep", 1),
                                SafeDist = Arg(args, "--safedist", 0.4),
                                EscapeMax = Arg(args, "--escapemax", 1.5),
                                EscapeCost = Arg(args, "--escapecost", 4.0),
                                MaxSpeed = Arg(args, "--maxspeed", 1.7),
                                Every = (int)Arg(args, "--every", 1),
                                SearchMax = Arg(args, "--searchmax", 8.0),
                                Traj = Arg(args, "--traj", 0),
                                Vzad = Arg(args, "--vzad", 3.0),
                            };
                            string at = Text(args, "--at");
                            if (!string.IsNullOrWhiteSpace(at))
                                zv.At.AddRange(at.Split(',').Select(s => double.Parse(s, CultureInfo.InvariantCulture)));
                            string det = Text(args, "--detail");
                            if (!string.IsNullOrWhiteSpace(det))
                                zv.Detail = det.Split(',').Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray();
                            ZasekReport.Run(rec, zv);
                            return 0;
                        }
                    case "skok":
                        SkokReport.Run(rec, Arg(args, "--from", 0), Arg(args, "--to", double.MaxValue), Arg(args, "--min", 0.02),
                                       Text(args, "--useky")?.Split(',').Select(u => double.Parse(u, CultureInfo.InvariantCulture)).ToArray());
                        return 0;
                    case "perf":
                        PerfReport.Run(rec, Text(args, "--from"), Text(args, "--to"),
                                       (int)Arg(args, "--top", 10), Arg(args, "--ticho", 0.2));
                        return 0;
                    case "battery":
                        BatteryReport.Run(rec, Arg(args, "--batwarn", double.NaN));
                        return 0;
                    case "odometer":
                        OdometerReport.Run(rec);
                        return 0;
                    case "uvazl":
                        UvazlReport.Run(rec);
                        return 0;
                    case "okluze":
                        OkluzeReport.Run(rec, (int)Arg(args, "--framestep", 5), (int)Arg(args, "--limit", 0));
                        return 0;
                    case "motory":
                        MotoryReport.Run(rec, Arg(args, "--maxv", 3.0), Arg(args, "--maxi", 40.0), (int)Arg(args, "--vypis", 10));
                        return 0;
                    case "kolize":
                        KolizeReport.Run(rec, (int)Arg(args, "--vypis", 50));
                        return 0;
                    case "zotaveni" when args.Any(a => a == "--kontext"):
                        ZotaveniReport.RunKontext(rec, Arg(args, "--max", 120.0));
                        return 0;
                    case "zotaveni":
                        ZotaveniReport.Run(rec, Arg(args, "--po", 3.0), Arg(args, "--max", 40.0), Arg(args, "--pred", 3.0));
                        return 0;
                    case "predstih":
                        FusionReplayReport.RunPredstih(rec, Text(args, "--map"), Arg(args, "--maxedge", double.NaN), Text(args, "--set"));
                        return 0;
                    case "svislice":
                    {
                        var v = new SvisliceReport.Volby();
                        v.Kp = Arg(args, "--kp", v.Kp);
                        v.Ki = Arg(args, "--ki", v.Ki);
                        v.OknoS = Arg(args, "--okno", v.OknoS);
                        v.LagK = Arg(args, "--lagk", v.LagK);
                        v.RefShift = Arg(args, "--refshift", v.RefShift);
                        v.DeclDeg = Arg(args, "--decl", v.DeclDeg);
                        v.MinSpeed = Arg(args, "--minspeed", v.MinSpeed);
                        v.BRef = Arg(args, "--bref", v.BRef);
                        v.BRefTol = Arg(args, "--breftol", v.BRefTol);
                        v.HlidacVpeDeg = Arg(args, "--vpe", v.HlidacVpeDeg);
                        v.HlidacPoleDeg = Arg(args, "--pole", v.HlidacPoleDeg);
                        v.Vnes = Text(args, "--vnes");
                        SvisliceReport.Run(rec, System.IO.Path.GetFileNameWithoutExtension(path), v);
                        return 0;
                    }
                    case "gpsrozchod":
                    {
                        var z = new ARBot.Common.Diagnostics.GpsDivergenceConfig();
                        z.WindowSec = Arg(args, "--okno", z.WindowSec);
                        z.OnM = Arg(args, "--prah", z.OnM);
                        z.OnPerDopM = Arg(args, "--prahdop", z.OnPerDopM);
                        z.OnSec = Arg(args, "--drzet", z.OnSec);
                        z.OffRatio = Arg(args, "--konec", z.OffRatio);
                        z.OffSec = Arg(args, "--konecs", z.OffSec);
                        GpsRozchodReport.Run(rec, System.IO.Path.GetFileNameWithoutExtension(path), z, Text(args, "--sweep"),
                                             Arg(args, "--vnes", 0.0), Arg(args, "--vnesod", 0.0), Arg(args, "--vnesaz", 0.0),
                                             (int)Arg(args, "--vypis", 30));
                        return 0;
                    }
                    case "prokluz":
                        ProkluzReport.Run(rec, Arg(args, "--abs", new ARBot.Common.Diagnostics.WheelSlipConfig().AbsThresholdRadS),
                                          Arg(args, "--rel", new ARBot.Common.Diagnostics.WheelSlipConfig().RelThreshold),
                                          Arg(args, "--minon", new ARBot.Common.Diagnostics.WheelSlipConfig().MinOnSec),
                                          Arg(args, "--okno", new ARBot.Common.Diagnostics.WheelSlipConfig().WindowSec),
                                          Arg(args, "--minuhel", new ARBot.Common.Diagnostics.WheelSlipConfig().MinAngleRad * 180 / Math.PI),
                                          args.Contains("--sweep"), (int)Arg(args, "--vypis", 30));
                        return 0;
                    case "gyrokola":
                        GyroKolaReport.Run(rec, Arg(args, "--delta", 0.02), Text(args, "--okna"), Text(args, "--set"),
                                           Text(args, "--sigmy"), Text(args, "--odostd"), (int)Arg(args, "--vypis", 25));
                        return 0;
                    case "gpskurz":
                        GpsKurzReport.Run(rec);
                        return 0;
                    case "projekce":
                        ProjekceReport.Run(rec, (int)Arg(args, "--vzorku", 20));
                        return 0;
                    case "prahy":
                        PrahyReport.Run(rec, (int)Arg(args, "--framestep", 5), Arg(args, "--lateral", 0.2),
                                        Arg(args, "--horizon", 5.5), Text(args, "--csv"),
                                        (int)Arg(args, "--priklady", 0), (int)Arg(args, "--prikladykrok", 50),
                                        Arg(args, "--planefit", double.NaN), Text(args, "--od"), Text(args, "--do"));
                        return 0;
                    case "types": Types(rec); return 0;
                    default: Usage(); return 1;
                }
            }
        }

        /// <summary>Jake zpravy zaznam obsahuje — prvni vec, kterou clovek u neznameho zaznamu chce.</summary>
        private static void Types(RecordFile rec)
        {
            Console.WriteLine($"Zprav v indexu: {rec.Index.Count}");
            foreach (var g in rec.Index.GroupBy(e => e.MsgName).OrderByDescending(g => g.Count()))
            {
                var names = g.Select(e => e.Name).Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList();
                Console.WriteLine($"  {g.Key,-28} {g.Count(),7}" +
                                  (names.Count > 0 ? "  [" + string.Join(", ", names) + "]" : ""));
            }
        }

        /// <summary>Retezcovy prepinac <c>--jmeno=hodnota</c>; <c>null</c> = nezadan.</summary>
        private static string Text(string[] args, string name)
        {
            var a = args.FirstOrDefault(x => x.StartsWith(name + "="));
            return a?.Substring(name.Length + 1);
        }

        private static double Arg(string[] args, string name, double fallback)
        {
            var a = args.FirstOrDefault(x => x.StartsWith(name + "="));
            return a != null && double.TryParse(a.Substring(name.Length + 1),
                                                NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
                   ? v : fallback;
        }

        /// <summary>Datum z prepinace (<c>2026-09-29</c>, <c>20260929</c>, i s casem); <c>null</c> = nezadano.</summary>
        private static DateTime? Datum(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            string[] formaty = { "yyyy-MM-dd", "yyyyMMdd", "yyyy-MM-dd HH:mm", "yyyy-MM-ddTHH:mm", "yyyyMMdd-HHmmss" };
            if (DateTime.TryParseExact(s, formaty, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return d;
            throw new ArgumentException($"neplatne datum '{s}' (napr. 2026-09-29)");
        }

        /// <summary>
        /// Vychozi model pro <c>backproject</c> — tentyz, jaky ma v defaultu <c>nnmodel=</c>.
        /// Resi se pres <see cref="ARBot.Common.Configuration.RepoPaths"/>, tedy proti koreni repa,
        /// ne proti pracovnimu adresari (nastroj se spousti z vlastniho <c>bin</c>).
        /// </summary>
        private static string DefaultModel()
            => ARBot.Common.Configuration.ParamRegistry.NnModel.Value;

        /// <summary>Nejnovejsi zaznam v <c>Records/</c> (hleda se i o par urovni vys — nastroj se
        /// spousti z vlastniho bin adresare).</summary>
        private static string Newest()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            for (int i = 0; i < 8 && dir != null; i++, dir = dir.Parent)
            {
                var records = new DirectoryInfo(Path.Combine(dir.FullName, "Records"));
                if (!records.Exists) continue;
                var f = records.GetFiles("*.rec").OrderByDescending(x => x.LastWriteTimeUtc).FirstOrDefault();
                if (f != null) return f.FullName;
            }
            return null;
        }

        private static void Usage()
        {
            Console.WriteLine("ARBot.Analyze <prikaz> [zaznam.rec] [prepinace]");
            Console.WriteLine();
            Console.WriteLine("  corridor   rozbor hranove lokalizace (duvody, presnost, zavislost");
            Console.WriteLine("             na parovacim rozestupu snimku)");
            Console.WriteLine("  corridorfit A/B mereni estimatoru prolozeni (osova / ortogonalni / Huber,");
            Console.WriteLine("             s prehradlovanim i bez). --synth meri proti ZNAME pravde,");
            Console.WriteLine("             nad zaznamem pak proti skutecnym bodum");
            Console.WriteLine("  edgebias   odchylka hranicnich bodu od ZNAMEHO okraje vozovky (podle");
            Console.WriteLine("             hranice, kamery a vzdalenosti) - hleda systematickou chybu");
            Console.WriteLine("  sigma      je sigma korelace s mapou poctiva? hlasena nejistota proti");
            Console.WriteLine("             skutecnemu rozptylu (--truedx/--truedy = znama odpoved) +");
            Console.WriteLine("             casova korelace mezi cykly (kolik merenii je nezavislych)");
            Console.WriteLine("  assocreplay co by udelalo prirazeni k hrane s jinou podlahou kurzu / odstupem:");
            Console.WriteLine("             prepocet EdgeAssociator nad zaznamenanymi cykly (--map=OSM/x.osm,");
            Console.WriteLine("             --floors=10,7,5,3, --margins=4, --maxedge=8 = hodnota z Robotouru)");
            Console.WriteLine("  assocwhy   proc je prirazeni k hrane nejednoznacne: kdo je druhy kandidat (jina cesta,");
            Console.WriteLine("             nebo sousedni usek tehoz) + protifakt s podelnym presahem (--map=, --floorhdg=5, --margin=4,");
            Console.WriteLine("             --maxedge=, --floorlong=3 protifakt, --jelfloorlong=0 s cim robot jel,");
            Console.WriteLine("             --k=0 kandidatu v protifaktu (0 = vsechny hrany), --jelk=4 s cim robot jel)");
            Console.WriteLine("  fusionreplay A/B hranove lokalizace nad JEDNOU jizdou: prehraje fuzi ze senzoru S korekcemi");
            Console.WriteLine("             z koridoru (prirazeni prepocitane proti prehravane poze) a BEZ nich, overi");
            Console.WriteLine("             shodu s RobotStateMsg a porovna odstup od site, GPS a opakovany pruchod");
            Console.WriteLine("             (konfigurace z logu; --map=, --maxedge= podle data binarky, --revisit=60,");
            Console.WriteLine("             --set=klic=hodnota;... prepise hodnotu z logu; --dumpassoc=auto|HH:mm:ss vypise");
            Console.WriteLine("             jedno prirazeni hrany se vsemi kandidaty, --svg=soubor.svg nakresli okoli,");
            Console.WriteLine("             --svghalf=50 polovina vyrezu [m], --svgtrack=15 drahy a GPS +-s)");
            Console.WriteLine("  chybyab    A/B biasu gyra a detekce klidu (ekfgyrobias, ekfstill; doc/plan-ekf-chyby-senzoru.md):");
            Console.WriteLine("             kurz proti smeru posunu GPS, kurz bez absolutnich referenci od --dr= (vychozi polovina");
            Console.WriteLine("             jizdy) a bias gyra proti oknum klidu (--map=, --maxedge=, --minspeed=0.8)");
            Console.WriteLine("  kompasab   A/B biasu kompasu jako stavu EKF (ekfcompassbias; faze 2): varianty V0-V8 (tau, sigma,");
            Console.WriteLine("             zmrazeni, Soft brana, sigma GPS kurzu, bez koridoru; V1p = V1 + pojistka ekfcompassalarmdrop),");
            Console.WriteLine("             M1 kurz proti posunu GPS a po");
            Console.WriteLine("             smerech, M3 hold-out (--holdout=60 s bez GPS a koridoru), M6 klid, M11 alarmy, bias");
            Console.WriteLine("             po minutach proti empirii (--map=, --maxedge=, --minspeed=0.8)");
            Console.WriteLine("             --jenm8: jen M8 = prenos vnesene chyby kurzu koridoru do biasu a kurzu (--delta=2),");
            Console.WriteLine("             chyba mezi useky bez GPS (skok kurz koridoru - integral gyra), skok biasu; --set= jako fusionreplay");
            Console.WriteLine("  m8souhrn   souhrn M8 pres jizdy: m8souhrn <adresar s vystupy kompasab --jenm8, jeden .txt na jizdu>");
            Console.WriteLine("  rozkladkoridoru  rozklad posunu kurzu koridoru: chyba smeru hran bez GPS a mapy (dd/ds = sin phi, korekce paky),");
            Console.WriteLine("             chyba azimutu mapy z GPS tetivy prujezdu (--okno=8 m, --yawtest=deg = test se znamou odpovedi, --set=)");
            Console.WriteLine("             --snimky: body hran ze snimku znovu, varianty projekce leve kamery S0 (jak jelo) / S1-S3 (oprava) / R3 (test), --krok=1");
            Console.WriteLine("  rozkladsouhrn    souhrn rozkladu pres jizdy: rozkladsouhrn <adresar s vystupy rozkladkoridoru>");
            Console.WriteLine("  compassab  A/B kompasu nad JEDNOU jizdou: podlaha sigmy imuheadingstd 5/0 x skrceni");
            Console.WriteLine("             imuheadinghz 1/0, s koridorem i bez; kurz proti smeru posunu GPS polohy (nezavisle),");
            Console.WriteLine("             GPS kurzu a IMU yaw, po smerech (--map=, --maxedge=, --minspeed=0.8)");
            Console.WriteLine("  singleedge co by dala JEDNA hrana cesty: prehraje snimky dnesnim CorridorFinderem");
            Console.WriteLine("             a kurz z jedne hrany porovna s GPS kurzem (--map=OSM/x.osm, --bin=30);");
            Console.WriteLine("             --sweep=25,20,15,10 = prah inlieru oboustranneho koridoru a jeho kvalita");
            Console.WriteLine("  truth      chyba pozy proti PRAVDE (simulace): pricna/podelna vuci skutecnemu smeru");
            Console.WriteLine("             jizdy, kurz, podil casu nad 0,5/1 m a co poslal koridor (--skip=20, --bin=60)");
            Console.WriteLine("  corrections co korekce z lokalizace SKUTECNE delaji, kdyz se pusti naostro:");
            Console.WriteLine("             velikost aplikovaneho kroku pozy (PoseJumpDetector), rozdeleni");
            Console.WriteLine("             NIS a gatingu podle zdroje, a chyba pozy proti ground truth");
            Console.WriteLine("  freerun    jela mise FreeRun v prave polovine koridoru? (--axisy/--truewidth");
            Console.WriteLine("             = skutecna osa a sirka cesty, pak se meri proti PRAVDE)");
            Console.WriteLine("  heading    absolutni reference kurzu vedle sebe (IMU yaw, GPS kurz, odhad");
            Console.WriteLine("             fuze). Nad zaznamem ZE ZARIZENI (bez ground truth) navic: zavislost");
            Console.WriteLine("             rozporu na kurzu (konstantni posun / otocene znamenko / zelezo),");
            Console.WriteLine("             koho odhad fuze nasleduje, kontrola GPS kurzu smerem posunu polohy");
            Console.WriteLine("             SUM GPS kurzu a jeho casova korelace proti gyru (rika, jaka");
            Console.WriteLine("             sigma kurzu je poctiva - viz gpsposstd), a rozbor SYROVEHO");
            Console.WriteLine("             magnetickeho pole (|B|, sklon, kurz z pole)");
            Console.WriteLine("  dump       CSV radek za kazdy cyklus koridoru (do souboru/rouru)");
            Console.WriteLine("  occupancy  lokalni mapa: cim je ktera bunka blokovana (geometrie/semantika)");
            Console.WriteLine("  probres    dopad rozliseni pravdepodobnosti (sit 128x128 vs plny snimek) na hranice");
            Console.WriteLine("             cesty, koridor a grid: tyz histogram na plnem a zmensenem snimku + sit");
            Console.WriteLine("             ze zaznamu (--size=128, --mininliers=20, --inliers=10, --limit=, --skip=)");
            Console.WriteLine("  wedge      je pred robotem KLIN bez semantiky? (zorna pole barvy se ve smeru");
            Console.WriteLine("             jizdy nemusi prekryvat) - rozpad Unknown podle priciny a podle");
            Console.WriteLine("             azimutu v telesovem ramci + o kolik by kvuli tomu klinu prisla");
            Console.WriteLine("             dopredna rychlost (VBrake dnes vs. \"staci potvrzena geometrie\");");
            Console.WriteLine("             --limit=<n> kolik gridu vzorkovat, --wedgefill=<st.> a");
            Console.WriteLine("             --wedgeconf=<0..1> pro A/B simulaci lecby (WedgeFiller), --maxspeed=<m/s>;");
            Console.WriteLine("             wedgefill a maxspeed bez zadani ze zaznamu (vypis konfigurace)");
            Console.WriteLine("  localplan  lokalni planovac v case: stavy planu, byla mrkev DOSAZITELNA");
            Console.WriteLine("             (|pozadovany - dosazeny cil|), rychlost planu vs. skutecna,");
            Console.WriteLine("             epizody nedosazitelne mrkve (--bin=<s>, --unreach=<m>, detail okna");
            Console.WriteLine("             --from=<s> --to=<s>; bez nich poslednich 20 s)");
            Console.WriteLine("  envelope   PROC plan predepsal takovou rychlost: rozpad rychlostni obalky");
            Console.WriteLine("             na cleny (odstup od prekazky / priblizovani k ni / hranice");
            Console.WriteLine("             potvrzene sjizdneho) a kolik casu robot lezl na podlaze.");
            Console.WriteLine("             Od LocalPlanMsg verze 2 cte rozpad ze zpravy, u starsich");
            Console.WriteLine("             zaznamu ho REKONSTRUUJE z gridu (--maxlag=, kontrola proti");
            Console.WriteLine("             MinClearanceM je ve vypisu). --safedist=/--maxspeed= prepisou");
            Console.WriteLine("             konfiguraci ze zaznamu (A/B \"co by bylo, kdyby\")");
            Console.WriteLine("  poses      poza porizeni ve snimcich + o kolik se hranice kreslila vedle");
            Console.WriteLine("             (cte cele snimky - na velkem zaznamu to trva, viz --limit)");
            Console.WriteLine("  hold       drzene zastaveni (StopHold): brzdeni pod holdem a rozjezd po uvolneni,");
            Console.WriteLine("             epizoda po epizode z DriveCommandMsg.Held (--before= / --after= [s] casova osa);");
            Console.WriteLine("             --estop = totez pro NOUZOVE zastaveni (rozjezd po uvolneni stopu)");
            Console.WriteLine("  log        textovy log aplikace ZE ZAZNAMU (zpravy Info z Trace);");
            Console.WriteLine("             --filter=<text> jen radky s podretezcem");
            Console.WriteLine("  cameras    chodi z kamer opravdu NOVE snimky? pocet ruznych obrazu a nejdelsi");
            Console.WriteLine("             serie totoznych (cte cele snimky - viz --limit, --skip);");
            Console.WriteLine("             --png=<prefix> ulozi prvni snimek kazde kamery jako PNG");
            Console.WriteLine("  corridorstd jak velke corridorstd= by zkrotilo skoky pozy: inovace koridoru a skutecny");
            Console.WriteLine("             krok pozy (overeni K=P/(P+R)), pricny procesni sum z rustu P, a 1-D");
            Console.WriteLine("             protifakticky replay pro kandidaty sigma (kroky, odchylka od zaznamu,");
            Console.WriteLine("             informace proti GPS); --sigmas=0,0.1,0.5,1,2,5  --jump=<m>;");
            Console.WriteLine("             blok 4 = tyz replay pro LIMIT KROKU corridorslew= (--slew=0,0.1,0.2,0.3,0.5,1 [m/s],");
            Console.WriteLine("             --std=<m> sigma pro ten blok, jinak corridorstd ze zaznamu);");
            Console.WriteLine("             blok 4b = totez pro KURZ corridorheadingslew= (--hslew=0,1,2,3,5,10,20 [st/s])");
            Console.WriteLine("  nav        globalni navigace za jizdy: SKOKY POZY (posun minus |v|*dt, s koridorem");
            Console.WriteLine("             a GPS v te chvili), stavy lokalniho planu a epizody uniku/uvaznuti,");
            Console.WriteLine("             UZAVIRANI HRAN (ClosureCount + GN) s odhadem detektoru A/B/C a preplanovani;");
            Console.WriteLine("             --jump=<m> prah skoku (0,5), --top=<n> radku");
            Console.WriteLine("  mission    mise Robotour ze zaznamu: casova osa fazi a stopu, servisni okna");
            Console.WriteLine("             (kdy skener QR vubec bezel) a prohnani skutecnych snimku zivym");
            Console.WriteLine("             dekoderem - rozlisi 'skener nebezel' od 'kod nebyl citelny';");
            Console.WriteLine("             --camera=<jmeno|prazdne=vsechny>, --png=<prefix>, --limit=<n>");
            Console.WriteLine("  route      vede po siti mapy trasa z A do B, a kdyz ne, PROC (komponenty");
            Console.WriteLine("             souvislosti, prichyceni, obe orientace startu) - totez, co dela");
            Console.WriteLine("             GlobalNavigator.Probe pri prijimani cile z QR; bez zaznamu:");
            Console.WriteLine("             --map=<osm> --from=lat,lon --to=lat,lon [--roadwidth=3] [--noprune]");
            Console.WriteLine("  gps        proc se stojicimu robotu hybe poloha: tahne ho GPS (efektivni");
            Console.WriteLine("             Kalmanovo zesileni), je chyba GPS casove korelovana, skace poza");
            Console.WriteLine("             nebo se plizi, a A/B useku, kde brana fix pustila proti odmitnutym");
            Console.WriteLine("             (--minstand=<s>; brana a sigma ze zaznamu, --maxdop=, --minsat=, --posstd=");
            Console.WriteLine("             je prepisou). A2b = dekorelacni cas ZA JIZDY proti mrtvemu odhadu");
            Console.WriteLine("             (--kurz=auto|gyro|gyroraw|fuze|kola|doppler, --meritko=0, --brana=0,");
            Console.WriteLine("             --minjizda=, --mindraha=)");
            Console.WriteLine("             s kalibraci meridla na teze geometrii");
            Console.WriteLine("  vn100      provereni samotneho VN100 ZE ZAZNAMU: co senzor tvrdi o sobe");
            Console.WriteLine("             (YprU), reaguje yaw na rozpor s vlastnim magnetometrem (zesileni");
            Console.WriteLine("             zpetne vazby), drift yaw proti poli a klidovy bias gyra.");
            Console.WriteLine("             Navic rozpad toho zesileni po kosich odchylky |B| a sklonu");
            Console.WriteLine("             od referencniho vektoru (--bref=/--incl= z registru 21) -");
            Console.WriteLine("             dusi VPE magnetometr pri nesouhlasu? NUTNA PODMINKA, NE DUKAZ");
            Console.WriteLine("             Blok 6 bias gyra z filtru VN, blok 7 |B| proti teplote senzoru");
            Console.WriteLine("             (po minutach a po kosich kurzu; od IMUState verze 5)");
            Console.WriteLine("  backproject vyplati se neuronova sit misto histogramu? cas obou prevodu");
            Console.WriteLine("             barva->pravdepodobnost nad snimky ZE ZAZNAMU a jak moc se lisi");
            Console.WriteLine("             jejich verdikt (--model=<.onnx>, --limit, --skip, --bgr,");
            Console.WriteLine("             --png=<prefix>). Cas je z TOHOTO stroje, ne z robota.");
            Console.WriteLine("             --truth=<adresar> meri obe metody proti RUCNE OZNACENE PRAVDE");
            Console.WriteLine("             (presnost, IoU, cesta pridana/zamlcena) misto vzajemne shody");
            Console.WriteLine("             --compare=<m1.onnx,m2.rknn> misto mereni udela SROVNAVACI OBRAZEK:");
            Console.WriteLine("             radek = snimek, sloupce = vstup, histogram a kazdy model");
            Console.WriteLine("             (--pocet=<n>, --kamera=<nazev>, --png=<soubor>)");
            Console.WriteLine("             S --truth=<adresar> meri obe metody proti RUCNE OZNACENE PRAVDE");
            Console.WriteLine("             (presnost, IoU, precision/recall) a zaznam nepotrebuje — sadu");
            Console.WriteLine("             vytahne Src/Colab/ExportTestSet.ipynb do models/testset/");
            Console.WriteLine("             (--truththreshold=N pro masky 0/1, vychozi 128 pro 0/255;");
            Console.WriteLine("             --resizecenter vzorkuje pri zmenseni stred bloku jako trenink)");
            Console.WriteLine("  bumps      hrboly pod robotem: najizdi na tutez nerovnost zadni pasivni");
            Console.WriteLine("             kolo o ROZVOR pozdeji nez predni naprava? Rozvor se hleda dvema");
            Console.WriteLine("             nezavislymi cestami - autokorelaci energie klopeni V DRAZE (bez");
            Console.WriteLine("             prahu) a parovanim spicek gyra. Pak: je klopeni dopredu vetsi,");
            Console.WriteLine("             kdyz smycka prave BRZDILA (prirozeny experiment pro reflex),");
            Console.WriteLine("             roste s rychlosti, a kolik casu ma smycka mezi obema razy.");
            Console.WriteLine("             --ds=<m> --minspeed=<m/s> --maxlag=<m> --madk=<k> --refractory=<m>");
            Console.WriteLine("             --hp=<s> sirka okna horni propusti (0 = bez ni, kontrolni beh)");
            Console.WriteLine("             --from=<HH:MM:SS|s> --to=<...> jen tenhle usek zaznamu - prumer");
            Console.WriteLine("             pres cely zaznam utopi par skutecnych zakopnuti mezi stovkami");
            Console.WriteLine("             metru bezne jizdy, takze kdyz clovek vi KDY, ma se ptat jen tam");
            Console.WriteLine("             --detail=<n> vypsat n nejsilnejsich udalosti i se SYROVYM prubehem");
            Console.WriteLine("             (rychlost klopeni proti UJETE DRAZE - dvojice razu se cte primo)");
            Console.WriteLine("             --rozvor=<m> ocekavany rozvor (vychozi 0,35) a --straight=<deg/s>");
            Console.WriteLine("             hranice prime jizdy: ostruha je mezi hnanymi koly a pri manevrovani");
            Console.WriteLine("             se vytaci, takze ozvena se ma cekat jen u PRICNYCH defektu a rovne");
            Console.WriteLine("             --depth=<n> BYLA NEROVNOST VIDET V HLOUBCE? precte n snimku a podiva");
            Console.WriteLine("             se, co polarni grid hlasil o MISTE, kde robot pozdeji zakopl, dokud");
            Console.WriteLine("             bylo jeste pred nim - proti kontrolni skupine obycejnych mist");
            Console.WriteLine("             --pairlo=<m> --pairhi=<m> --top=<n>");
            Console.WriteLine("  types      jake zpravy zaznam obsahuje a kolik jich je");
            Console.WriteLine("  zasek      PROC robot stoji v blokovane oblasti: bunka pod robotem (kanal, log-odds, EDT),");
            Console.WriteLine("             hledani uniku pravidly PlanEscape BEZ horizontu (jak daleko je vychod, zatarasila");
            Console.WriteLine("             ho geometrie?) + replay planovace, stari hodnot bunek ze snapshotu, skoky pozy,");
            Console.WriteLine("             globalni navigace a log; --from= --to= [s od 1. LocalPlanMsg], --at=t1,t2 okoli");
            Console.WriteLine("             robotu, --png=<prefix> pudorys + snimky kamer, --frames = prehrat snimky kodem");
            Console.WriteLine("             robota (kdy kamera bunku naposledy VIDELA + overeni gridu proti snapshotum),");
            Console.WriteLine("             --radius=1.5 --lookback=120 --safedist=0.4 --escapemax=1.5 --maxspeed=1.7 --every=1,");
            Console.WriteLine("             --detail=t1,t2 radkovy vypis pozy, IMU, prikazu a mereni koridoru v okne,");
            Console.WriteLine("             --traj=<s> trajektorie podle EKF a podle odometrie do pudorysu, --vzad=3 [m] vyrez za robotem");
            Console.WriteLine("  perf       stihalo rizeni? PerfMsg po sekundach: takty, ZAMESKANE takty, obsazenost periody,");
            Console.WriteLine("             zpozdeni taktu, CPU, verdikty (rozdeleni, po minutach, nejhorsi sekundy), stupne");
            Console.WriteLine("             pipeline (zahozene zpravy, fronty), jadra + MEZERY V PROUDECH z indexu (zasek procesu,");
            Console.WriteLine("             soubezne vypadky kamer); jen index a PerfMsg, zadne snimky. --from= --to=");
            Console.WriteLine("             (HH:MM:SS nebo s od zacatku), --top=10, --ticho=0.2 [s]");
            Console.WriteLine("  battery    napeti baterie: prehrani BatteryMonitor (dnesni kod) nad MotorStateBase.Voltage -");
            Console.WriteLine("             mediany po minutach, prechody varovani, jizda vs. stani, podle proudu motoru;");
            Console.WriteLine("             --batwarn=<V> (bez zadani ze zaznamu, jinak default dnesniho kodu)");
            Console.WriteLine("  odometer   ujeta draha: prehrani Odometer (dnesni kod) nad odometrickou pozou z RobotStateMsg");
            Console.WriteLine("             (u verze 1 integral v, omega), srovnani s fuzovanou polohou a GPS, useky mise Track");
            Console.WriteLine("  uvazl      robot stal pri jizde: prehrani StuckMonitor (dnesni kod, prahy 20 s / 60 s) -");
            Console.WriteLine("             epizody, priciny, radky do Trace; srovnani se StuckMsg ze zaznamu, ma-li je");
            Console.WriteLine("  okluze     okluzni pravidlo barvy: kolik barevnych vzorku zahodi stin za prvni prekazkou,");
            Console.WriteLine("             co ho vrha (vyska, velikost skvrny) a protifakty (stin podle vysky, ignorovat");
            Console.WriteLine("             male skvrny); replika overena proti integratoru. --framestep=5 --limit=0");
            Console.WriteLine("  kolize     nouzova zastaveni AbortedCollision: rychlost, draha, cil, odstup bunky pod robotem,");
            Console.WriteLine("             kontrola kolize zopakovana nad gridem ze zaznamu (lp-kolize-pri-stani); --vypis=50");
            Console.WriteLine("  montaz     vyska, sklon a naklon obou D435 z roviny zeme v hloubce (vid-kalibrace-kamer-bias): proti");
            Console.WriteLine("             Profile ze zaznamu, u leve kamery i s otocenym hlavnim bodem (vid-leva-kamera-hlavni-bod);");
            Console.WriteLine("             jeden zaznam, nebo --adresar=dir1;dir2 (vsechny *.rec, bez duplikatu) a souhrn pres jizdy;");
            Console.WriteLine("             --vynechat=jmeno1,jmeno2.rec (jmeno i s priponou, nebo cesta) --od=2026-09-29 --do=...");
            Console.WriteLine("             --snimku=150 --vmin=0.2 --wmax=0.3 --vse --rmin=0.5 --rmax=2.5 --maxz=0.15 --krok=3");
            Console.WriteLine("             --prah=0.03 --minsnimku=20 --csv=soubor; --pp-opraveno = zaznamy po oprave prevraceni PP");
            Console.WriteLine("  objekty    predtrenovany detektor YOLOX (COCO) nad barvou D435 (vid-detekce-objektu): co kamery vidi,");
            Console.WriteLine("             na jakou vzdalenost (hloubka, jinak spodni hrana na zemi) a jak casto je objekt uriznuty");
            Console.WriteLine("             okrajem obrazu; jeden zaznam nebo --adresar=dir1;dir2 --vynechat=... jako montaz;");
            Console.WriteLine("             --model=models/yolox/yolox_s.onnx (stazeni viz models/README.md) --krok=0.5 (s na kameru)");
            Console.WriteLine("             --prah=0.3 --nms=0.45 --limit=0 --vlakna=4 --tridy=person,dog,bench --csv=soubor");
            Console.WriteLine("             --png=adresar (snimky s obdelniky, --pngnatridu=3 epizody na tridu, kameru a zaznam)");
            Console.WriteLine("  zotaveni   casova osa kolem drzeneho zastaveni: snimky po kamerach, LocalNavigator (PerfMsg), grid,");
            Console.WriteLine("             plany i bez drahy, cil navigace, hlasky; t = 0 je uvolneni (lp-zastaraly-regulator-toci-na-miste);");
            Console.WriteLine("             --po=3 (s za prvnim planem s drahou), --max=40, --pred=3; --kontext = jen z hlasek: za kolik s");
            Console.WriteLine("             od recyklace kontextu RealSense se ktera kamera pripojila (CSV ZOTAVENI;...)");
            Console.WriteLine("  predstih   predstih pozy pred GPS a protifakt opravy razitek odometrie (cas jednotky, 9afb50c):");
            Console.WriteLine("             fuze S/BEZ koridoru s puvodni a opravenou odometrii, podelna chyba se znamenkem,");
            Console.WriteLine("             po minutach, tetiva pozy / kola; --map= --maxedge= --set=klic=hodnota");
            Console.WriteLine("  kurzmedian kurz jako median zdroju (VN yaw, GPS kurz, koridor; jak pred fuzi) proti EKF jak jela");
            Console.WriteLine("             a bez GPS kurzu: presnost proti nezavisle referenci a plynulost proti gyru; MED|, MEDJ|");
            Console.WriteLine("  gpsduvera  strop prinosu vetsi duvery v GPS polohu (gpsposstd 30/10/3, sum kol, bias kompasu; S i BEZ");
            Console.WriteLine("             koridoru) proti kamere vuci mape, ose site, opakovanemu pruchodu a stani; radky GD|");
            Console.WriteLine("             G10m/G5m = gpsposstdmoving (za jizdy 10/5, ve stani gpsposstd); --var=dnes,G10m,... vyber variant");
            Console.WriteLine("  naklonab   faze 5: A/B naklonu ve stavu EKF a kurzu z magnetometru (V0, V1 bias kompasu, T naklon,");
            Console.WriteLine("             F kurz z pole s filtrem, S kurz z pole s naklonem ve stavu, citlivost, -h bez GPS kurzu,");
            Console.WriteLine("             -nc bez koridoru) proti Doppler kurzu GPS; radky NA|...; --map= --maxedge= --minspeed= --set=");
            Console.WriteLine("  ekfbench   cena kroku EKF (predikce + skalarni mereni) podle rozmeru stavu, --n=5,7,9,11,13 --iter=200000");
            Console.WriteLine("             (jen pomer mezi rozmery na tomto stroji; zaznam nepotrebuje)");
            Console.WriteLine("  svislice   faze 5 (A0): kurz z pole s vlastni svislici (Mahony gyro + akcelerometr s odectenou");
            Console.WriteLine("             dynamikou z kol) proti VN yaw a Doppler kurzu GPS: brany pole, konvence svislice VPE,");
            Console.WriteLine("             N1 po minutach a kosich dynamiky, harmonicke, autokorelace, hlidac δψ/Δ, bias gyra;");
            Console.WriteLine("             --kp=1.0 --ki=0.01 --okno=0.5 --decl=3.42 --minspeed=0.8 --bref=0.4896 --breftol=0.10");
            Console.WriteLine("             --vpe=6 --pole=8 --vnes=acc:3:x|y (otoceni zrychleni, posun proti tan I * δ)");
            Console.WriteLine("  gpsrozchod hlidac rozchodu GPS s pozou (GpsDivergenceDetector, tentyz kod jako runtime): median");
            Console.WriteLine("             rozdilu fix - poza za jizdy a ve stani, po minutach, epizody alarmu; --sweep=6,8,10 prahy,");
            Console.WriteLine("             --okno=30 --prah=[m] --prahdop=[m/DOP] --drzet=30 --konec=0.6 --konecs=30 --vypis=30,");
            Console.WriteLine("             --vnes=<m> --vnesod=<s> --vnesaz=<deg ENU> staly posun fixu (zkouska soubezne ulice)");
            Console.WriteLine("  prokluz    hlidac prokluzu kol (WheelSlipDetector, tentyz kod jako runtime) nad IMU a motory:");
            Console.WriteLine("             epizody, souhrn po druzich, radky do Trace; --sweep = varianty prahu;");
            Console.WriteLine("             --abs= --rel= --minon= --okno= --minuhel=[deg] --vypis=30");
            Console.WriteLine("  gyrokola   vaha gyra a kol v uhlovem kanalu fuze: podil kol na ∫ω (filtr, protifakt +--delta=0.02 rad/s),");
            Console.WriteLine("             epizody otaceni (λ, ∫kola/∫gyro), varianty --sigmy=2,1,0.5,0.25 --odostd=0.1,0.3,1;");
            Console.WriteLine("             --okna=HH:mm:ss.f-HH:mm:ss.f[,...] --vypis=25 --set=klic=hodnota");
            Console.WriteLine("  gpskurz    kolik GPSState nese kurz VOZIDLA (Orientation, u-blox headVeh) a jak se lisi od kurzu pohybu");
            Console.WriteLine("  motory     vecne nesmyslne ramce motorove jednotky (rychlost, napeti, proud, vystrelek enkoderu)");
            Console.WriteLine("             --maxv=3 --maxi=40 --vypis=10");
            Console.WriteLine("  projekce   popis projekce kamer ze snimku: intrinsika hloubky a barvy, extrinsiky, orientace");
            Console.WriteLine("             kamery a uhel, o ktery by neprevraceny hlavni bod pootocil paprsky (--vzorku=20)");
            Console.WriteLine("  prahy      prahy klasifikace a sum polarniho gridu: bunky, pres ktere robot vzapeti projel");
            Console.WriteLine("             (maji byt Free), proti prahum podle vzdalenosti; replika overena proti zaznamu.");
            Console.WriteLine("             --framestep=5 --lateral=0.2 --horizon=5.5 --csv=<soubor> (pripisuje histogramy)");
            Console.WriteLine("             --priklady=<n> --prikladykrok=50 (vypis projetych prekazek k prohlidce);");
            Console.WriteLine("             --planefit=<m> pokus s rovinou zeme prolozenou z jineho dosahu (replika pak nesedi);");
            Console.WriteLine("             --od=HH:mm:ss --do=HH:mm:ss casove okno (cas dne snimku)");
            Console.WriteLine();
            Console.WriteLine("  --old-window=<ms>  hranice, na ktere se prijata merenia rozdeli (vychozi 60)");
            Console.WriteLine("  --limit=<n>        kolik snimku precist u poses/corridorfit (vychozi 400, 0 = vse)");
            Console.WriteLine("  --synth            corridorfit nad syntetickymi daty se znamou pravdou");
            Console.WriteLine("  --rep=<n>          kolikrat zopakovat kazdou variantu, pokazde s jinym seminkem");
            Console.WriteLine("                     RANSACu (vychozi 12; rozpeti = citlivost na losovani)");
            Console.WriteLine("  --trials=<n>       kolik syntetickych scen na opakovani (vychozi 300)");
            Console.WriteLine("  --gross=<0..1>     podil hrubych outlieru v syntetice (vychozi 0)");
            Console.WriteLine("  --huberk=<k>       kde zacina Huberovo potlaceni (vychozi 1,5 = nasobek");
            Console.WriteLine("                     tolerance bodu; POZOR, nad 1,0 je to no-op - vsechny");
            Console.WriteLine("                     inliery jsou uz z definice pod 1,0 tolerance)");
            Console.WriteLine("  --regate=<n>       kolik pruchodu prehradlovani u variant s nim (vychozi 2)");
            Console.WriteLine("  --truewidth=<m>    ZNAMA sirka cesty - presnost se pak meri proti ni, ne proti");
            Console.WriteLine("                     filtru sirky z RoadCorridorMsg (ten se z merenii uci, takze");
            Console.WriteLine("                     je mirne kruhovy). Pro OSM/SyntetickyRovny.osm: 2.0");
            Console.WriteLine("  --nogt             u heading: tvarit se, ze zaznam nenese ground truth - tedy");
            Console.WriteLine("                     jet touz cestou jako na realnem HW (overeni pristroje)");
            Console.WriteLine("  --csv=<cesta>      u heading: parovane vzorky (cas, IMU yaw, GPS kurz, rychlost,");
            Console.WriteLine("                     rozpor) do CSV - aby slo cislo overit i mimo tento nastroj");
            Console.WriteLine("  --skip=<s>         u sigma: zahodit prvnich <s> sekund. V SUROVE chybe je videt");
            Console.WriteLine("                     transient rozjezdu (odeznival z 0,50 na 0,05 m po 25 s), ale");
            Console.WriteLine("                     vetsina z nej je USAZUJICI SE FUZE, ne korelator - po jejim");
            Console.WriteLine("                     odecteni tam zadny transient neni a --skip obvykle netreba");
            Console.WriteLine("  --axisy=<m>        osa cesty je primka y=<m> podel +X v lokalnim ENU; se");
            Console.WriteLine("                     ground truth v zaznamu se tim overi i pricna poloha a kurz.");
            Console.WriteLine("                     Pro OSM/SyntetickyRovny.osm: 0");
            Console.WriteLine();
            Console.WriteLine("Bez cesty se vezme nejnovejsi *.rec v adresari Records/.");
        }
    }
}
