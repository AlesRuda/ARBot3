using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Threading;
using ARBot.Common.Common;
using ARBot.Common.Communication;
using ARBot.Common.Configuration;
using ARBot.Common.Coordinates;
using ARBot.Common.Devices;
using ARBot.Common.Fusion;
using ARBot.Common.Logs;
using ARBot.Common.Maps.OsmNav.Graph;
using ARBot.Common.Simulation;
using ARBot.Common.Maps.OsmNav.Navigation;
using ARBot.Common.Maps.OsmNav.Osm;
using ARBot.Common.Models;
using ARBot.Common.Occupancy;
using ARBot.Common.Regulators;
using ARBot.Common.Runtime;
using ARBot.Common.Vision;
using ARBot.Common.Vision.Nn;
using ARBot.HAL;

namespace ARBot.Robot
{
    /// <summary>Rezim behu aplikace (viz doc/record-replay.md).</summary>
    public enum Mode
    {
        /// <summary>Realne rizeni + zaznam.</summary>
        Run,
        /// <summary>Zobrazeni (prehravani) zaznamu.</summary>
        View
        /* , Simulate (odlozeno) */
    }

    /// <summary>
    /// Behove jadro aplikace (obdoba <see cref="ARBotHW"/> jako singleton <see cref="Current"/>).
    /// Drzi kořenovy zdroj zprav, graf zpracovani a scheduler; navenek vystavuje jediny
    /// <see cref="Stream"/> (verejny fan-out, raw ∪ derived), na ktery se pripojuji
    /// odberatele (UI dokumenty, telemetrie, zaznam).
    ///
    /// <para><b>Run:</b> koreny = <see cref="SensorMessageSource{TState}"/> nad senzory z
    /// <see cref="ARBotHW"/> -&gt; <see cref="RoleRouter"/> -&gt; (a) <see cref="Stream"/>,
    /// (b) zpracovani: vize (<see cref="BackProjectProcessor"/>), fuze
    /// (<see cref="FusionProcessor"/>) a periodicka ridici smycka (<see cref="ControlLoop"/>)
    /// pumovana <see cref="System.Threading.Timer"/>em pres <see cref="IScheduler"/>. Fuze i
    /// rizeni sdileji tentyz <see cref="AsyncFusionEngine"/>. Je-li pri Startu Run zadan
    /// <c>file</c>, pripoji se best-effort <see cref="RecordingTarget"/> na <see cref="Stream"/>.</para>
    ///
    /// <para><b>View:</b> koren = <see cref="FileMessageSource"/> -&gt; <see cref="Stream"/>
    /// (bez zpracovani). Navigaci (Play/Pause/Seek) resi krok 9.</para>
    ///
    /// <para>Životni cyklus: <see cref="Start"/> / <see cref="Stop"/> bez ziveho prepinani.
    /// Cile (odberatele) se startuji pred zdroji; pri Stop opacne (drain).</para>
    /// </summary>
    public sealed class ARBotRuntime
    {
        private static readonly Encoding Enc = Encoding.UTF8;

        private static ARBotRuntime current;
        /// <summary>Singleton instance.</summary>
        public static ARBotRuntime Current => current ??= new ARBotRuntime();

        /// <summary>Existuje uz instance? (Pro handler padu - <c>CrashLog</c> - ktery nesmi runtime
        /// zakladat jen proto, aby ho zastavil.)</summary>
        public static bool HasCurrent => current != null;

        /// <summary>
        /// Jak dlouho [ms] po pripraveni HW (<see cref="ARBotHW.WaitReady"/>) ceka bezobsluzny start
        /// Run (autorun v UI, <c>ARBot.Headless</c>), nez zavola <see cref="Start"/>. Je to na
        /// <b>ustaleni</b> senzoru (kamery a porty se otviraji lene, prvni snimky prichazeji az po
        /// chvili), ne bezpecnostni prodleva - skutecna pojistka je fyzicke nouzove zastaveni.
        /// Jedna konstanta pro oba spoustece, aby se chovaly stejne (doc/headless.md).
        /// </summary>
        public const int HwSettleMs = 3000;

        private readonly object gate = new object();
        private readonly RelaySource stream = new RelaySource();

        // Zdroje (koreny) - startuji se posledni, zastavuji prvni.
        private readonly List<MessageSource> sources = new List<MessageSource>();
        // Odberatele grafu / disposables k uklidu pri Stop (v poradi pripojeni).
        private readonly List<IDisposable> connections = new List<IDisposable>();
        // Stupne zpracovani (MessageTargety) - startuji pred zdroji, zastavuji po zdrojich.
        private readonly List<MessageTarget> stages = new List<MessageTarget>();

        private Timer schedTimer;
        private RecordingTarget recording;
        private TraceInfoBridge traceBridge;
        private FileMessageSource fileSource;
        /// <summary>Sberac metrik vykonu (parametr perf=); null, kdyz se nemeri.</summary>
        private ARBot.Common.Diagnostics.PerfCollector perf;
        /// <summary>Fuzni engine aktualniho behu (Run); ve View null. Drzi se kvuli teleportu
        /// simulovaneho robotu - viz <see cref="TeleportSimulatedRobot"/>.</summary>
        private AsyncFusionEngine fusionEngine;

        private Stream fileData;
        private Stream fileIndex;

        /// <summary>Co se zjistilo pri nacitani indexu otevreneho zaznamu (View); null mimo View.
        /// <see cref="IndexLoadReport.Damaged"/> = zaznam byl poskozeny a otevrela se jen jeho
        /// konzistentni cast.</summary>
        public IndexLoadReport IndexReport { get; private set; }
        private bool running;

        private ARBotRuntime() { }

        /// <summary>Aktualni rezim (platny mezi <see cref="Start"/> a <see cref="Stop"/>).</summary>
        public Mode Mode { get; private set; }

        /// <summary>Je runtime spusteny?</summary>
        public bool IsRunning => running;

        /// <summary>
        /// Poradove cislo sezeni - zvysi se pri kazdem <see cref="Start"/>. Odberatele, kteri si
        /// neco AKUMULUJI (stopa v mape, ...), podle nej poznaji, ze zacalo nove sezeni a maji
        /// zahodit stary obsah; jinak by se zaznam kreslil pres stopu z predchoziho behu.
        /// </summary>
        public int SessionId { get; private set; }

        /// <summary>Verejny fan-out proud (raw ∪ derived). Odberatele: <c>Stream.Connect(sink)</c>.</summary>
        public MessageSource Stream => stream;

        // LOGOVANI: co ma prezit Release, jde pres Trace.WriteLine - TraceInfoBridge je
        // zaregistrovany v Trace.Listeners a udela z toho Info na Stream (tedy i do zaznamu),
        // soucasne to dorazi do debug outputu. Debug.WriteLine je [Conditional("DEBUG")] a v Release
        // se vypusti BEZE STOPY, takze patri jen na vyvojarsky sum. Viz doc/record-replay.md.

        /// <summary>Kořenovy zdroj replay ve View (jinak null) - pro navigacni nastroj (krok 9).</summary>
        public FileMessageSource FileSource => fileSource;

        /// <summary>
        /// Cesta k zaznamu: ve View <b>prehravany</b> soubor, v Run soubor, do ktereho se
        /// <b>opravdu nahrava</b> (plni se az PO jeho zalozeni - od 6. 10. 2026, do te doby zustaval
        /// v Run <c>null</c> a runtime sam nevedel, kam pise; prov-zaznam-nevidet-ze-nebezi);
        /// <c>null</c> = bez zaznamu, duvod v <see cref="NoRecordReason"/>.
        ///
        /// <para>Telemetricky pohled a export GPX si nad souborem oteviraji vlastni read-only stream,
        /// ale jen spolu s <see cref="FileSource"/>, tedy jen ve View - rozepsany zaznam v Run
        /// necitaji.</para>
        /// </summary>
        public string RecordPath { get; private set; }

        /// <summary>
        /// V Run <b>proc se nenahrava</b> (<c>record=false</c>, ceka se na volbu mise, soubor nejde
        /// zalozit …), nebo <c>null</c>, kdyz se nahrava (cesta v <see cref="RecordPath"/>). Cte to
        /// stranka nahledu - beh bez zaznamu byl v terenu k nerozeznani od behu se zaznamem.
        /// </summary>
        public string NoRecordReason { get; private set; }

        /// <summary>
        /// <c>true</c> = nahravat se MELO, ale zaznam nejde zalozit (slozka, soubor) - porucha, ne
        /// volba. Stranka to ukazuje cervene, kdezto vypnuty zaznam jen oranzove.
        /// </summary>
        public bool RecordFailed { get; private set; }

        /// <summary>Bajtu zapsanych do datoveho souboru zaznamu v Run (rostouci = opravdu se nahrava).</summary>
        public long RecordBytes => recording?.BytesWritten ?? 0;

        /// <summary>
        /// Jak casto zaznam v Run dela <c>fsync</c> (vedle synchronizace hned po zalozeni a pri
        /// zastaveni). 5 s = pri vypadku napajeni prijde nanejvys tolik zaznamu; koren na zarizeni
        /// ma <c>commit=120</c>, takze bez toho az 2 minuty (17. 9. 2026 se po behu nenasel zadny .rec).
        /// </summary>
        public static readonly TimeSpan RecordSyncInterval = TimeSpan.FromSeconds(5);

        /// <summary>
        /// Vyssi ridici smycka (occupancy grid + lokalni planovani) v rezimu Run; jinak null.
        /// UI ji pres <see cref="LocalNavigator.SetGoal"/> zadava cil. Ve View NEbezi - jen se
        /// prehravaji zaznamenane <c>OccupancyGridMsg</c> / <c>LocalPlanMsg</c>
        /// (viz doc/occupancy-and-local-planning.md).
        /// </summary>
        public LocalNavigator Navigator { get; private set; }

        /// <summary>
        /// Cesta zaznamu pro <see cref="Start"/>, ktera znamena <b>„nenahravat, ani podle
        /// <c>record=</c>"</b>. Pouziva to headless ve fazi cekani na volbu mise: zaznam by tam
        /// rostl ~19 MB/s a nesl by jen stojiciho robota. Viz doc/plan-headless-provoz.md.
        /// </summary>
        public const string NoRecord = "";

        /// <summary>
        /// Spusti runtime v danem rezimu. <paramref name="file"/>: ve View cesta k zaznamu
        /// (povinne), v Run volitelna cesta k vystupnimu zaznamu (null = vzit z parametru
        /// <c>record=</c>, a kdyz ani ten neni, jet bez zaznamu; <see cref="NoRecord"/> =
        /// nenahravat bez ohledu na parametr).
        /// </summary>
        public void Start(Mode mode, string file = null)
        {
            // Hlidac zatuhnuti (14. 9. 2026). Arm je ZAMERNE pred zamkem: 14. 9. se runtime pri
            // volbe mise ze stranky zasekl nekde uvnitr teto metody (v journalu dobehlo
            // "corridor=false" a "mission=track" uz neprislo, pri beznych 5 ms mezi nimi) a stejne
            // dobre se da zatuhnout uz na cekani na `gate`, kdyz ho drzi predchozi Start. Obojim
            // pripadem zmlkne stranka, tedy jedine, co ma obsluha v terenu po ruce - proto si
            // dukaz musi porídit robot sam. Viz HangWatchdog.
            //
            // Jen Run: WireView nad gigabajtovym zaznamem stavi index, takze tam je dlouhy start
            // legitimni a hlidac by jen vyrabel falesne poplachy.
            using var hlidac = mode == Mode.Run
                ? HangWatchdog.Guard("Start(Run)", ParamRegistry.HangWatch.Value)
                : null;

            // Hlidac NATIVNICH volani RealSense v driverech kamer (24. 9. 2026): leva D435
            // v 20260923-143515.rec po restartu pipeline zatuhla a uz nikdy nic nehlasila. Limit je
            // tyz hangwatch= (0 = vypnuto), dump poridi HangWatchdog - driver runtime nevidi.
            ARBot.HAL.Devices.Camera.NativeCallWatch.LimitSec = ParamRegistry.HangWatch.Value;
            ARBot.HAL.Devices.Camera.NativeCallWatch.OnHang = co => HangWatchdog.DumpNow("kamera-" + co);

            lock (gate)
            {
                if (running) Stop();
                Mode = mode;
                SessionId++;   // odberatele si podle nej zahodi akumulovany obsah (viz SessionId)
                // Zaznam z profilu se bere JEN kdyz volajici cestu nepredal - tlacitko
                // "Run + zaznam" v UI tim profil prebiji. To poradi je zamerne: vyslovna
                // volba cloveka nad nastavenim, stejne jako prikazova radka nad profilem.
                // NoRecord (prazdny retezec) je treti moznost: "zadny zaznam, ani z parametru".
                if (mode == Mode.Run)
                {
                    // Zamer, ne vysledek: jestli se opravdu nahrava, rozhodne az WireRun (zalozeni
                    // souboru) - a teprve tam se to hlasi, uz s mostem do zaznamu.
                    string duvod = null;
                    bool selhalo = false;
                    string cesta = file == null ? RecordPathFromParams(out duvod, out selhalo)
                                 : file.Length == 0 ? null : file;
                    if (cesta == null && duvod == null)
                        duvod = "ceka se na volbu mise (zaznam zacne s misi)";
                    WireRun(cesta, duvod, selhalo);
                }
                else WireView(file);
                running = true;
            }
        }

        /// <summary>
        /// Cesta k zaznamu podle parametru <c>record=</c>, nebo <c>null</c> (bez zaznamu).
        ///
        /// <para><c>true</c> zalozi <c>records/yyyyMMdd-HHmmss.rec</c> v korenu repa - tedy
        /// tamtez a pod tymz jmenem jako tlacitko <i>Run + zaznam</i> v UI. Jina neprazdna
        /// hodnota se bere jako cesta (relativni proti korenu repa).</para>
        ///
        /// <para><b>Nacpak to je:</b> na zarizeni se aplikace pousti pres SSH profilem a
        /// k rozboru behu (<c>ARBot.Analyze</c>) je zaznam potreba - bez tohohle parametru
        /// se dal zapnout jen rucne z UI. Viz doc/configuration.md a doc/record-replay.md.</para>
        ///
        /// <para>Nepodari-li se zalozit slozka, zaznam se VYNECHA a jede se dal: chybejici
        /// zaznam je horsi diagnostika, ale nespusteny robot je horsi vysledek.</para>
        ///
        /// <para><b>Nic nehlasi</b> (od 6. 10. 2026): vola se pred <see cref="WireRun"/>, kdy most
        /// do zaznamu jeste nestoji, takze hlaska "beh se zaznamenava do …" koncila jen v journalu
        /// a rikala ZAMER - 17. 9. 2026 v journalu byla, soubor nikdy nevznikl. Vysledek hlasi
        /// <see cref="WireRun"/>; tady se jen vraci duvod, kdyz se nahravat nebude.</para>
        /// </summary>
        private static string RecordPathFromParams(out string noRecordReason, out bool failed)
        {
            noRecordReason = null;
            failed = false;
            string raw = (ParamRegistry.Record.Value ?? string.Empty).Trim();
            if (raw.Length == 0 || string.Equals(raw, "false", StringComparison.OrdinalIgnoreCase))
            {
                noRecordReason = raw.Length == 0 ? "record= neni nastavene" : "record=false";
                return null;
            }

            // DataRootOrBase, ne RootOrBase: pri nasazeni stinovou kopii (dataroot=) musi zaznam
            // skoncit v puvodnim adresari, ne u binarek, ktere se pri pristim startu prepisou.
            // Vetev s cestou jde pres Resolve, ktery uz datovy adresar respektuje - tahle si ho
            // skladala sama, a proto 5. 9. 2026 jako jedina psala jinam (nalezeno zkouskou).
            string path = string.Equals(raw, "true", StringComparison.OrdinalIgnoreCase)
                ? Path.Combine(RepoPaths.DataRootOrBase(), "records",
                               DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".rec")
                : RepoPaths.Resolve(raw);

            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
            }
            catch (Exception ex)
            {
                noRecordReason = $"slozku zaznamu nejde zalozit ({ex.Message})";
                failed = true;
                return null;
            }

            return path;
        }

        /// <summary>Zruseni snimku registru VN100 (<c>vnregs=</c>) pri <see cref="Stop"/>.</summary>
        private CancellationTokenSource vnSnapshotCts;

        /// <summary>Zastavi runtime a uvolni graf (zdroje prvni, pak stupne - drain).</summary>
        public void Stop()
        {
            lock (gate)
            {
                if (!running) return;

                // Snimek registru VN100 (vnregs=) na pozadi: dal uz necist (driver zustava).
                try { vnSnapshotCts?.Cancel(); } catch (ObjectDisposedException) { }
                vnSnapshotCts = null;

                // 0) Odpoj sber logu HNED - zbytek Stop() sam loguje a nema smysl to cpat
                //    do pipeline, ktera se prave rozebira. (Stop() mostu Detach zopakuje, je idempotentni.)
                try { traceBridge?.Detach(); } catch (Exception ex) { Trace.WriteLine($"ARBotRuntime.Stop: {ex}"); }
                traceBridge = null;

                // 1) Zastav zdroje (prestanou prichazet nove zpravy).
                foreach (var s in sources)
                    try { s.Stop(); } catch (Exception ex) { Trace.WriteLine($"ARBotRuntime.Stop: {ex}"); }
                sources.Clear();

                // 2) Zastav casovac scheduleru.
                schedTimer?.Dispose();
                schedTimer = null;

                // Supervizor zotaveni kamer ma vlastni vlakno - zastavit driv, nez se rozebere
                // graf, at nesahne na kamery uprostred boureni.
                try { CameraRecovery?.Dispose(); } catch (Exception ex) { Trace.WriteLine($"ARBotRuntime.Stop: {ex}"); }
                CameraRecovery = null;

                // Sberac metrik ma vlastni casovac, takze se zastavuje zvlast. Poradi je zamerne:
                // az PO casovaci scheduleru, ale PRED odpojenim grafu - aby posledni snimek jeste
                // mohl odejit do streamu.
                perf?.Dispose();
                perf = null;

                // 3) Odpoj propojeni grafu.
                for (int i = connections.Count - 1; i >= 0; i--)
                    try { connections[i].Dispose(); } catch (Exception ex) { Trace.WriteLine($"ARBotRuntime.Stop: {ex}"); }
                connections.Clear();

                // 4) Zastav stupne zpracovani (dojedou frontu - drain).
                for (int i = stages.Count - 1; i >= 0; i--)
                    try { stages[i].Stop(); } catch (Exception ex) { Trace.WriteLine($"ARBotRuntime.Stop: {ex}"); }
                stages.Clear();

                // 5) Zastav zaznam (flush).
                recording?.Stop();
                recording = null;

                // 6) Zavri soubory replay/zaznamu.
                fileSource = null;
                RecordPath = null;
                NoRecordReason = null;
                RecordFailed = false;
                CloseFiles();

                running = false;
            }
        }

        // ---------------- Run ----------------

        /// <summary>
        /// Pozadovany rezim hardwaru pro pristi <see cref="Start"/>(Run). Vychozi je
        /// <see cref="HwMode.Real"/>, s parametrem <c>virtualhw=true</c> pak <see cref="HwMode.Virtual"/>;
        /// za behu ho meni volba v menu.
        ///
        /// <para><b>Samotny start aplikace zadny HW nezaklada</b> - <c>ARBotHW</c> je po initu
        /// v <see cref="HwMode.None"/> a na kamery/porty se sahne az tady. Virtualni HW navic nejde
        /// zalozit driv, protoze potrebuje fuzi (zdroj pozy) a mapu. Viz doc/virtual-hw.md.</para>
        /// </summary>
        public HwMode RequestedHwMode { get; set; }
            = ParamRegistry.VirtualHw.Value ? HwMode.Virtual : HwMode.Real;

        /// <param name="recordFile">Kam nahravat; <c>null</c> = bez zaznamu.</param>
        /// <param name="noRecordReason">Proc se nenahrava (pri <paramref name="recordFile"/> = null).</param>
        /// <param name="recordFailed">Nahravat se melo, ale uz priprava selhala (slozka).</param>
        private void WireRun(string? recordFile, string? noRecordReason = null, bool recordFailed = false)
        {
            // Pockej na dokonceni asynchronniho initu ARBotHW pred dratovanim grafu.
            var hw = ARBotHW.Current;
            hw.WaitReady();

            // Realny HW jde zalozit hned; virtualni az za fuzi a mapou (viz TryEnableVirtualHW nize).
            if (RequestedHwMode == HwMode.Real && hw.Mode != HwMode.Real)
                hw.SetRealHW();
            else if (RequestedHwMode == HwMode.None && hw.Mode != HwMode.None)
                hw.SetNoHW();

            // Most Trace -> Info (do zaznamu) HNED na zacatku dratovani, ne az na konci. Do 30. 9.
            // 2026 se zapojoval az po zalozeni vsech stupnu, takze hlasky ze samotneho dratovani -
            // nactena mapa, pocatecni poza, "mission=track: ... nastartovana", "corridor=false:
            // ... nezaklada", brany koridoru - sly jen na konzoli a do journalu, v .rec nebyly
            // (registr nast-hlasky-startu-do-zaznamu). Radky se zatim jen radi do fronty mostu
            // (kanal existuje od konstruktoru, drop nejstarsich pri 512); odeslou se, az se stupen
            // spusti - to uz je Output pripojeny na Stream a stoji zaznam. Az za WaitReady schvalne:
            // cekani na HW muze trvat a chybove hlasky kamer by frontu vytlacily.
            traceBridge = new TraceInfoBridge();
            traceBridge.Attach();

            // Verze binarky a ucinna konfigurace DO ZAZNAMU, jako PRVNI radky behu. RuntimeBootstrap
            // je vypisuje pred startem runtime, kdy most jeste nestoji, takze zaznam je do 5. 9. 2026
            // NEOBSAHOVAL. ~110 radku, dohromady s hlaskami z dratovani pod stropem
            // TraceInfoBridge.MaxPerSecond (200).
            Trace.WriteLine("ARBot verze: " + BuildInfo.Current.Popis());
            foreach (var line in ParamStore.Current.DescribeAll())
                Trace.WriteLine(line);

            // Sdileny fuzni engine (fuze i rizeni jej sdili - thread-safe).
            var fusionConfig = new FusionConfig();
            ApplyGpsQualityParams(fusionConfig);
            ApplyImuHeadingParams(fusionConfig);
            ApplyOdoRateParam(fusionConfig);
            ApplyErrorStateParams(fusionConfig);
            FusionConfig = fusionConfig;
            var engine = new AsyncFusionEngine(new EKFModel(fusionConfig));
            fusionEngine = engine;   // drzime kvuli teleportu robotu (viz TeleportSimulatedRobot)

            // Odhad pozy do METADAT snimku (CameraFrame.PoseAtCaptureX) - pro realny i virtualni HW
            // stejne. Nastavuje se az tady, protoze realny HW se zaklada driv nez engine; setter
            // lambdu rozda i uz zalozenym kameram. NENI to renderovaci poza virtualnich kamer
            // (ta jde z camerapose=, viz BuildCameraPose).
            hw.EstimatedPoseAt = engine.GetStateAt;
            // Mapper dostava TUTEZ instanci konfigurace jako model (zapisuje do ni GeoReference,
            // kdyz ji nezalozila mapa) a engine kvuli fallback inicializaci polohy z prvniho
            // pouzitelneho GPS fixu. Viz doc/global-navigation-runtime.md.
            var mapper = new DefaultMeasurementMapper(fusionConfig, engine);
            CompassBiasGuard = mapper.CompassBiasGuard;   // stranka nahledu (null bez biasu kompasu)

            // Mapa (parametr map=): sit + pocatek lokalni ENU roviny. Musi byt PRED prvnim merenim
            // polohy, aby fuze pocitala od pocatku danem mapou, ne od prvniho fixu.
            LoadMapIfSpecified(fusionConfig);

            // Znama pocatecni poza (parametr start=) jde rovnou do EKF - plati i pro realny HW.
            // Bez zadani se hada jen v simulaci (prichycenim na sit), jinak inicializuje prvni fix.
            bool virtualHw = ParamRegistry.VirtualHw.Value;
            var startPose = InitializeStartPose(engine, fusionConfig.GeoReference,
                                                allowSnapToRoad: virtualHw);

            // Virtualni HW (kamery renderovane z mapy) - az ZA vytvorenim enginu, aby slo predat
            // zdroj pozy primo v opcich. Viz doc/virtual-hw.md.
            TryEnableVirtualHW(hw, engine, fusionConfig, startPose);

            var clock = new SystemClock();
            var scheduler = new Scheduler();

            // Mereni vykonu rizeni (parametr perf=). Sberac ma VLASTNI casovac, ne ridici mrizku -
            // jinak by prestal posilat prave kdyz se nestiha. Prah varovani se cte TADY (a ne
            // uvnitr sberace): ARBot.Common na konfiguraci nesaha. Viz doc/perf-monitoring.md.
            if (ParamRegistry.Perf.Value)
            {
                perf = new ARBot.Common.Diagnostics.PerfCollector(
                    TimeSpan.FromMilliseconds(Profile.Ts),
                    TimeSpan.FromSeconds(1),
                    stream,
                    // TimeBase, ne DateTime.UtcNow: PerfMsg nese From/To do zaznamu vedle mereni
                    // razitkovanych z TimeBase, takze telemetrie by je jinak ukazala posunute
                    // o offset zony. Viz CLAUDE.md.
                    () => TimeBase.Now,
                    ParamRegistry.PerfWarn.Value);
                scheduler.Metrics = perf.Metrics;
            }

            // LED pasek: stav robota (prikaz jizdy, nouzove zastaveni, na co ceka mise) ze streamu.
            // Pasek zaklada ARBotHW jen na Orange Pi; tady se jen pripoji a pri Stop odpoji, pricemz
            // most vrati klidovy stav (jinak by po zastaveni svitil posledni blinkr). Viz NeoPixelBridge.
            if (hw.NeoPixel != null)
            {
                var neoBridge = new NeoPixelBridge(hw.NeoPixel,
                    ParamRegistry.Blinkers.Value == "ahead" ? new TurnSignal() : null);
                var neoConn = stream.Connect(neoBridge);
                connections.Add(new DisposeBoth(neoConn, neoBridge));
            }

            // Motory: realny driver z ARBotHW, jinak DummyMotors (dev bez HW).
            IMotorControl motor = hw.Motor ?? (IMotorControl)new DummyMotors();

            // Vizualni cesta (krok 3): kamery uz nejsou v pipeline pres SensorMessageSource; ridici
            // smycka si je na tiku PULLNE pres injektovanou abstrakci (Common nesmi referencovat
            // HAL/app) a cely CameraFrame forwardne na Stream. Zdroj cte ARBotHW.Current za behu.
            var cameraPull = new HwCameraPullSource(hw);

            // Ridici smycka jede naplanovanou drahu (ControlLoop.Path); dokud ji vyssi smycka
            // (mapa/OSM -> IPathPlanner.Plan) nenastavi, Path je null -> robot stoji (bezpecny stav).
            // Viz doc/path-following.md.
            var loop = new ControlLoop(engine, motor, clock, scheduler,
                                       period: TimeSpan.FromMilliseconds(Profile.Ts),
                                       cameras: cameraPull);

            // Ground truth do zaznamu (jen virtualni HW): bez nej se chyba lokalizace ze zaznamu
            // spocitat neda - odhad tam je (RobotStateMsg), skutecnost nikde. Zdroj se cte za behu,
            // takze prezije i prepnuti rezimu HW. Viz doc/virtual-hw.md.
            loop.GroundTruthAt = t => ARBotHW.Current?.SimulatedRobot?.ToLogMessage(t);

            stages.Add(loop);

            var fusion = new FusionProcessor(engine, mapper);
            stages.Add(fusion);

            // Diagnostika merenii (parametr measdiag=): u kazdeho merenia verdikt fuze - NIS,
            // prijeti gatingem, nebo "prislo pozde". Vypnuto by default, protoze merenii chodi
            // stovky za sekundu. Hodnoty: true/* = vse, jinak seznam podretezcu zdroje oddeleny
            // carkou (napr. measdiag=MapCorr). Viz doc/map-correlation-localization.md.
            ConfigureMeasurementDiagnostics(fusion);

            // Vize: probability (barva -> pravdepodobnost) + polarni grid sjizdnosti z hloubky se
            // pocitaji SYNCHRONNE na vlakne kamery pres CameraFrameProcessor a zapisuji se PRIMO do
            // CameraFrame (frame.ImageProbability, frame.Grid). Nahrazuje drivejsi asynchronni stupne
            // BackProjectProcessor + DepthTraversabilityProcessor (viz doc/plan-camera-vision-refactor.md).
            // Projekce se sestavuje LINE z pripojene kamery (Profile.Left/RightCameraTransform) pres
            // stavajici lazy resolver; dokud kamera neni pripojena, grid se preskoci. Grid je nyni
            // soucasti CameraFrame -> tece na Stream a do zaznamu spolu s ramcem; ve View se prehraje.
            var gridCfg = new PolarGridConfig { UseNativeTransform = true };   // nativni SIMD transform (viz ekvivalencni test)
            var projectionResolver = BuildDepthProjectionResolver(hw);
            var colorProjectionResolver = BuildColorProjectionResolver(hw);
            // Diagnostika (traversability-timing CSV + GC merani na vlakne kamery) je volitelna: pro
            // soutezni jizdu ji lze vypnout parametrem diag=false (vypne co neni potreba). Default on.
            bool diag = ParamRegistry.Diag.Value;
            int cameraIndex = 0;
            foreach (var s in hw.Sensors)
            {
                if (s is ICamera cam)
                {
                    // Vypocetni jednotka jen pro PathEdges (nativni FindPathEdge je bezstavovy -
                    // agregacni pole jednotky se nepouziva, proto minimalni rozmery). Per kamera
                    // vlastni instance: procesor bezi na vlakne sve kamery.
                    var cu = new ARBot.Common.Algorithms.ComputeUnit.NativeComputeUnit(
                        1, 1, 1, 0, 0, 0.1f, null);
                    // Prevod barvy na pravdepodobnost: histogram, nebo neuronova sit (backproject=).
                    // Vlastni instance pro KAZDOU kameru - viz BuildBackProject.
                    var bp = BuildBackProject(cameraIndex++);
                    var fp = new CameraFrameProcessor(
                        projectionResolver, gridCfg,
                        backProject: bp,
                        computeUnit: cu,
                        diagnosticsCsvPath: diag ? DiagCsvPath($"traversability-timing-{FileToken(cam.Name)}.csv") : null,
                        // Barevna projekce jen kvuli intrinsice pro prepocet hranic cesty do metru
                        // (PathEdge.LeftPoint/RightPoint) - viz doc/map-correlation-localization.md.
                        colorProjectionResolver: colorProjectionResolver);
                    cam.FrameProcessor = fp;
                    // Pri Stop: odpoj procesor od kamery (prestane pocitat) a zavri jeho diagnostiku.
                    var c = cam;
                    connections.Add(new ActionDisposable(() =>
                    {
                        c.FrameProcessor = null;
                        fp.Dispose();
                        (bp as IDisposable)?.Dispose();   // sit drzi nativni session ONNX Runtime
                    }));
                }
            }

            // Vstup zpracovani (fan-out primarnich zprav do stupnu). Vize uz neni v grafu -> jen fuze + rizeni.
            var processing = new RelaySource();
            connections.Add(processing.Connect(fusion));
            connections.Add(processing.Connect(loop));

            // Fuze emituje jen kdyz je zapnuta diagnostika merenii (measdiag=) - jinak je jeji
            // vystup trvale prazdny. Drat sem ale patri vzdy, at neni "zapnuto a nic nechodi".
            connections.Add(fusion.Output.Connect(stream));

            // Model magnetickeho pole v senzoru (registr 83) - jednorazove po prvnim kvalitnim
            // fixu. Odebira PRIMARNI zpravy, protoze potrebuje GPSState; do streamu nic neposila,
            // je to jen jednorazovy zapis do senzoru. Viz MagModelInit.
            if (ParamRegistry.MagModel.Value)
            {
                var magModel = ARBotHW.Current.IMU as ARBot.HAL.IMagneticModel;
                if (magModel == null)
                    Trace.WriteLine("magmodel=true, ale IMU model pole neumi ("
                                    + (ARBotHW.Current.IMU?.Name ?? "null")
                                    + ") -> kurz zustava magneticky.");
                else
                    connections.Add(processing.Connect(new MagModelInit(magModel, fusionConfig)));
            }
            else
            {
                Trace.WriteLine("magmodel=false: model pole se nenastavuje, kurz z VN100 zustava "
                                + "MAGNETICKY (u nas o ~5 stupnu proti pravemu severu).");
            }

            // Ladeni VPE (faze 5, hw-vn100-vpe-ladeni; obe vychozi vypnuto, na HW neovereno):
            // vnvelaid = rychlost z kol do registru 50, vnregs = snimek registru VN do zaznamu.
            var vnTuning = ARBotHW.Current.IMU as IVnTuning;
            if (ParamRegistry.VnVelAid.Value)
            {
                if (vnTuning == null)
                    Trace.WriteLine("vnvelaid=true, ale IMU registr 50 neumi (" + (ARBotHW.Current.IMU?.Name ?? "null") + ").");
                else
                {
                    var aiding = new VnVelocityAiding(vnTuning);
                    stages.Add(aiding);
                    connections.Add(processing.Connect(aiding));
                    Trace.WriteLine("vnvelaid=true: rychlost z kol do registru 50 VN100 (5 Hz, jen RAM).");
                }
            }
            if (ParamRegistry.VnRegs.Value)
            {
                if (vnTuning == null)
                    Trace.WriteLine("vnregs=true, ale IMU registry cist neumi (" + (ARBotHW.Current.IMU?.Name ?? "null") + ").");
                else
                {
                    // Token zrusi Stop(): jinak by snimek bezel dal souběžne s dalsim behem (instance
                    // driveru prezije prestavbu runtime) a psal do jeho zaznamu (revize faze 5b).
                    vnSnapshotCts?.Cancel();
                    vnSnapshotCts = new CancellationTokenSource();
                    VnRegisterSnapshot.Start(vnTuning, TimeSpan.FromSeconds(5), vnSnapshotCts.Token);
                }
            }

            // Vyssi ridici smycka: occupancy grid + lokalni planovani. Bezi na VLASTNIM vlakne
            // (MessageProcessor), takze tik ControlLoop zustava deterministicky. Odebira snimky z
            // loop.Output (ridici smycka je forwarduje po pullu), pozu si bere z fuze v case
            // PORIZENI snimku, a hotovy regulator atomicky preda zpet do loop.Regulator.
            // Viz doc/occupancy-and-local-planning.md.
            //
            // envelope= voli model rychlostniho stropu z odstupu (smerovy vs. radialni) - A/B prepinac,
            // vychozi smerovy. Config vznika TADY (po Program.Main), takze uz vidi safedist= v Profile.
            var plannerCfg = new LocalPlannerConfig();
            string envelope = ParamRegistry.Envelope.Value;
            plannerCfg.Envelope = string.Equals(envelope, "radial", StringComparison.OrdinalIgnoreCase)
                ? SpeedEnvelopeMode.Radial : SpeedEnvelopeMode.Directional;
            if (plannerCfg.Envelope == SpeedEnvelopeMode.Radial)
                Trace.WriteLine("envelope=radial: puvodni radialni rampa rychlosti z odstupu (A/B).");

            // smooth= voli pravidlo pro prijeti zkratky pri vyhlazovani drahy - A/B prepinac,
            // vychozi cenove poctive (zkratka smi zkratit, ne zpomalit).
            string smooth = ParamRegistry.Smooth.Value;
            plannerCfg.Smoothing = string.Equals(smooth, "passable", StringComparison.OrdinalIgnoreCase)
                ? PathSmoothingMode.Passable : PathSmoothingMode.TimeAware;
            if (plannerCfg.Smoothing == PathSmoothingMode.Passable)
                Trace.WriteLine("smooth=passable: puvodni vyhlazovani jen podle tvrdeho odstupu (A/B).");
            // smoothcorners= druhy pruchod vyhlazovani s poctivym casem rohu (jen pri smooth=time).
            // Rezerva tolerance pro roh musi byt tataz, jakou dostane PathPlanner nize.
            plannerCfg.SmoothCorners = ParamRegistry.SmoothCorners.Value;
            plannerCfg.CornerEpsilonMargin = Profile.PathEpsilonMargin;
            if (!plannerCfg.SmoothCorners)
                Trace.WriteLine("smoothcorners=false: vyhlazovani bez druheho pruchodu pres rohy (A/B).");

            // avoidside=/avoiddist= objizdeni samostatnych prekazek prednostne vpravo (ObstacleAvoidance).
            plannerCfg.AvoidPreferRight = ParamRegistry.AvoidSide.Value == "right";
            plannerCfg.AvoidPassDistM = ParamRegistry.AvoidDist.Value;
            Trace.WriteLine(plannerCfg.AvoidPreferRight
                ? $"avoidside=right: samostatne prekazky se objizdeji prednostne vpravo, odstup {plannerCfg.AvoidPassDistM:F2} m."
                : "avoidside=off: strana objezdu se nevybira, jen nejrychlejsi draha (A/B).");

            // wedgefill= sirka klinu mezi zornymi poli barvy, ve kterem se dopisuje semantika
            // interpolaci z okoli (0 = vypnuto, puvodni chovani). Viz WedgeFiller.
            // colorshadow= okluzni pravidlo barvy ('first' = puvodni, A/B). Viz ColorShadowMode.
            var integratorCfg = new OccupancyIntegratorConfig
            {
                WedgeFillDeg = ParamRegistry.WedgeFill.Value,
                ColorShadow = string.Equals(ParamRegistry.ColorShadow.Value, "first", StringComparison.OrdinalIgnoreCase)
                    ? ColorShadowMode.FirstObstacle : ColorShadowMode.Height,
            };
            if (integratorCfg.WedgeFillDeg <= 0)
                Trace.WriteLine("wedgefill=0: klin mezi zornymi poli barvy se nedoplnuje (A/B).");
            if (integratorCfg.ColorShadow == ColorShadowMode.FirstObstacle)
                Trace.WriteLine("colorshadow=first: barva se za prvni prekazkou v azimutu nevzorkuje vubec (puvodni pravidlo, A/B).");

            // motionprofile= vybira kinematicky profil regulatoru drahy. Vychozi 'latency' je spojity
            // zakon se zpozdenim smycky (motionlatency=); 'trapezoid' vraci puvodni diskretni profil
            // pro A/B. Regulator (PathResult) i planovac jsou pro oba stejne. Viz
            // doc/path-following.md, "Profil se zpozdenim smycky".
            IMotionProfile motionProfile;
            if (ParamRegistry.MotionProfile.Value == "trapezoid")
            {
                motionProfile = new TrapezoidMotionProfile(
                    Profile.MaxAllowedSpeed, Profile.MaxAllowedRotationSpeed,
                    Profile.MaxAcceleration, Profile.Rozchod);
                Trace.WriteLine("motionprofile=trapezoid: puvodni diskretni profil regulatoru (A/B).");
            }
            else
            {
                motionProfile = new LatencyMotionProfile(
                    Profile.MaxAllowedSpeed, Profile.MaxAllowedRotationSpeed,
                    Profile.MaxAcceleration, Profile.Rozchod, ParamRegistry.MotionLatency.Value);
            }

            var navigator = new LocalNavigator(
                engine,
                depthProjections: name => projectionResolver(name) as ICameraProjection,
                colorProjections: BuildColorProjectionResolver(hw),
                plannerConfig: plannerCfg,
                integratorConfig: integratorCfg,
                // TYZ profil jde do PathPlanneru i do vyhlazovani drahy: planovac pri slucovani useku
                // predpovida rampu, kterou regulator odjede, takze dve ruzne instance by znamenaly,
                // ze se overuje jina rampa, nez ktera se pojede.
                pathPlanner: new PathPlanner(motionProfile,
                    Profile.PathEpsilonMargin, Profile.LookaheadTime, Profile.LookaheadMin),
                motionProfile: motionProfile)
            {
                ControlLoop = loop,
            };

            // localframe= soustava lokalni vrstvy. Navigator i smycka MUSI mit tutez: draha je
            // v soustave gridu a regulator ji porovnava s pozou, kterou mu da smycka.
            // Viz doc/occupancy-and-local-planning.md.
            var localFrame = ParamRegistry.LocalFrame.Value == "odom" ? LocalFrame.Odom : LocalFrame.World;
            navigator.Frame = localFrame;
            loop.Frame = localFrame;
            if (localFrame == LocalFrame.Odom)
                Trace.WriteLine("localframe=odom: grid, lokalni plan a regulator v ODOMETRICKE soustave "
                                + "(korekce pozy obsah gridu neposouvaji; cil se prevadi transformaci).");
            Navigator = navigator;
            stages.Add(navigator);

            // Supervizor zotaveni kamer. Hold si bere ze ZIVE smycky pres funkci: smycka se pri
            // vyberu mise prestavuje, takze drzet si referenci by znamenalo drzet tu starou.
            CameraRecovery = new CameraRecoverySupervisor(ARBotHW.Current, () => Navigator?.ControlLoop);
            connections.Add(loop.Output.Connect(navigator));
            connections.Add(navigator.Output.Connect(stream));

            // Globalni navigace: trasa po OSM siti + "mrkev" pro lokalni vrstvu. Bez mapy nevznikne.
            // Odebira POUZE RobotStateMsg z ridici smycky (ne cely Stream - tam tecou CameraFrame
            // s ~1 MB obrazu). Viz doc/global-navigation-runtime.md.
            if (RoadNetwork != null && fusionConfig.GeoReference != null)
            {
                var globalNavCfg = new GlobalNavigatorConfig
                {
                    // Polovina hrany occupancy gridu - aby globalni vrstva nemusela znat occupancy.
                    LocalMapHalfExtentM = new OccupancyGridConfig().Size
                                          * new OccupancyGridConfig().Resolution / 2.0,
                    // Zona BEZNE mrkve. Dojezd do cile si polomer bere z dojezdoveho vzdy,
                    // bez ohledu na tenhle parametr - viz GlobalNavigator.CarrotRadius().
                    CarrotRadiusM = ParamRegistry.CarrotRadius.Value,
                };
                var globalNav = new GlobalNavigator(
                    RoadNetwork, fusionConfig.GeoReference, navigator, globalNavCfg);

                // Do zaznamu, protoze to meni GEOMETRII jizdy: pri dojezdu se od 14. 9. 2026 miri
                // do cilove zony, ne na presny stred. Bez tehle radky by se pri rozboru starsiho
                // a novejsiho zaznamu nedalo poznat, ktera pravidla ktery beh mel.
                Trace.WriteLine($"carrotradius={globalNavCfg.CarrotRadiusM:F2}: polomer bezne "
                                + "(prujezdni) mrkve. Pri DOJEZDU do cile se misto nej pouzije "
                                + $"dojezdovy polomer zmenseny o rezervu {globalNavCfg.ArrivalZoneMarginM:F2} m.");

                GlobalNavigator = globalNav;
                stages.Add(globalNav);
                // Z ridici smycky: RobotStateMsg (hodinky cyklu) + DriveCommandMsg (nouzove
                // zastaveni - pod nim se nesmi hlasit zasek). Z lokalni vrstvy: LocalPlanMsg
                // (jak se ji dari planovat - detektor prehrazene cesty).
                connections.Add(loop.Output.Connect(globalNav));
                connections.Add(navigator.Output.Connect(globalNav));
                connections.Add(globalNav.Output.Connect(stream));
            }

            // Cil z prikazove radky (goal=lat,lon) - az ZA zalozenim globalni navigace, aby se dal
            // predat rovnou jí.
            ApplyGoalParam(fusionConfig.GeoReference);

            // Korelace occupancy gridu s mapou: z posunu mezi semantikou (LRoad) a vozovkou podle
            // OSM se odhadne chyba polohy a kurzu. Vlastni vlakno nad snapshotem gridu, takze tik
            // LocalNavigatoru zustava nedotceny. Nezna trasu - mapovou pravdou je cela sit.
            // Viz doc/map-correlation-localization.md.
            // Parametr mapcorr rozhoduje, jestli se ten stupen VUBEC zalozi. Vychozi false: korelator
            // dnes nic nerididi (viz decisions.md, navrh na prestavbu na posun mapa<->GPS), takze by
            // jen spaloval cas.
            //
            // KOLIK PRESNE (zmereno 25. 8. 2026, drive se verilo "~126 ms, ctvrt jadra"): jeden cyklus
            // stoji 1,31 s (median, oblak 45 000 bunek) — tedy CELE jadro, desetkrat vic, nez rikal
            // starsi odhad. Pri odstupu MapCorrelatorConfig.MinPeriod = 3 s to vychazi na ~40 %
            // jadra na x64; na ARM vic. Merit to umi ARBot.Analyze sigma (radek "doba vypoctu cyklu").
            //
            // POZOR na zamenu s MapCorrelatorConfig.SendCorrections - to je "posilat do fuze",
            // ne "pocitat".
            bool mapCorr = ParamRegistry.MapCorr.Value;
            if (!mapCorr)
            {
                Trace.WriteLine("mapcorr=false: korelace s mapou se nezaklada (nepocita se). "
                                + "Zapnout lze parametrem mapcorr=true.");
            }
            else if (RoadNetwork == null || fusionConfig.GeoReference == null)
            {
                Trace.WriteLine("mapcorr=true, ale neni mapa (parametr map=) -> korelace se nezaklada.");
            }

            if (mapCorr && RoadNetwork != null && fusionConfig.GeoReference != null)
            {
                // mapcorrsend= rozhoduje, jestli se spocitane korekce POSILAJI do fuze (vypocet
                // bezi dal a zprava se emituje). Dva prepinace, dva ucely: mapcorr= "pocitat
                // vubec", mapcorrsend= "posilat". Bez toho nesla zmerit skutecna autorita korelace
                // — A/B "stejna zatez, jen bez korekci". Viz doc/map-correlation-localization.md.
                bool sendCorrections = ParamRegistry.MapCorrSend.Value;
                if (!sendCorrections)
                    Trace.WriteLine("mapcorrsend=false: korelace pocita a hlasi zpravou, "
                                    + "ale do fuze neposila nic.");

                var correlator = new ARBot.Common.Localization.MapCorrelator(
                    engine,
                    new RoadScene(RoadNetwork, fusionConfig.GeoReference),
                    // mapcorrref= meni referenci pro skalovani sigma podle mnozstvi INFORMATIVNIHO
                    // dukazu („honestni sigma"). Od 25. 8. 2026 vecer je to VYCHOZI chovani, takze
                    // parametr uz slouzi hlavne k A/B: mapcorrref=0 vrati puvodni konstantni Alpha.
                    // POZOR NA JEDNOTKY: m²·log-odds, ne pocet bunek. Stara hodnota z prikazove
                    // radky (15000) skonci vyjimkou z Validate, ne tichym nesmyslem.
                    // mapcorrgate=reject vrati puvodni TVRDY gate. Vychozi je Soft, protoze nad
                    // driftem se zmerilo, ze tvrdy gate zahazuje 42-46 % korekci a vysledek je
                    // HORSI nez nekorigovat vubec (pricna chyba 0,674 -> 0,847 m), zatimco se Soft
                    // je lepsi (0,589 m). Viz MapCorrelatorConfig.GateMode.
                    new ARBot.Common.Localization.MapCorrelatorConfig
                    {
                        SendCorrections = sendCorrections,
                        ReferenceInformativeEvidence = ParamRegistry.MapCorrRef.Value,
                        GateMode = string.Equals(ParamRegistry.MapCorrGate.Value, "reject",
                                                 StringComparison.OrdinalIgnoreCase)
                                   ? ARBot.Common.Fusion.GateMode.Reject
                                   : ARBot.Common.Fusion.GateMode.Soft,
                    },
                    // Fronta musí unést plán z celého jednoho cyklu korelace (na ARM 100–200 ms
                    // proti periodě plánu 33 ms), jinak by DropOldest vytlačil zařazený snapshot.
                    queueCapacity: 16);

                MapCorrelator = correlator;
                stages.Add(correlator);
                // Napojeno na výstup lokální vrstvy, ne na celý Stream — tam tečou CameraFrame
                // s ~1 MB obrazu. Tímhle výstupem chodí OccupancyGridMsg (snapshot, 500 ms)
                // i LocalPlanMsg (každý tik plánovače, 10–30 Hz); korelátor si snapshot vybírá
                // až v Consume a plány zahazuje.
                connections.Add(navigator.Output.Connect(correlator));
                connections.Add(correlator.Output.Connect(stream));
            }

            // Hranova lokalizace: koridor z hranic cesty v obraze (PathEdge metricke body) proti
            // ose cesty z mapy -> pricna korekce a kurz. Parametr corridor= rozhoduje, jestli se
            // stupen vubec zaklada; corridorsend= jestli posila merenia do fuze (A/B se stejnou
            // zatezi). Viz doc/map-correlation-localization.md.
            bool corridorOn = ParamRegistry.Corridor.Value;
            // Novy graf = nova lokalizace (tyz duvod jako u misi nize): bez toho by po Stop + Start
            // bez lokalizace zustala reference na stary stupen a jeho odhad sirky by dal cetl
            // RoadWidthMapUpdater i FreeRun.
            CorridorLocalizer = null;
            if (!corridorOn)
            {
                Trace.WriteLine("corridor=false: hranova lokalizace se nezaklada. "
                                + "Zapnout lze parametrem corridor=true.");
            }
            else if (RoadNetwork == null || fusionConfig.GeoReference == null)
            {
                Trace.WriteLine("corridor=true, ale neni mapa (parametr map=) -> hranova lokalizace "
                                + "se nezaklada.");
            }
            else
            {
                bool send = ParamRegistry.CorridorSend.Value;
                if (!send)
                    Trace.WriteLine("corridorsend=false: koridor se pocita a hlasi zpravou, "
                                    + "ale do fuze neposila nic.");

                // Odtlumeni (corridorstd= / corridorheadingstd= / corridorhz=): vychozi 0 = dnesni
                // chovani. Sigmy se skladaji KVADRATICKY s tou z prolozeni, skrceni omezuje jen
                // POSILANI do fuze (zprava chodi dal v plne kadenci, at jde prahy proladit ze
                // zaznamu). Viz doc/map-correlation-localization.md.
                double corridorHz = ParamRegistry.CorridorHz.Value;
                var corridorCfg = new ARBot.Common.Localization.CorridorLocalizerConfig
                {
                    SendCorrections = send,
                    SigmaLateralExtraM = ParamRegistry.CorridorStd.Value,
                    SigmaHeadingExtraRad = Conversions.Deg2Rad(ParamRegistry.CorridorHeadingStd.Value),
                    MinSendPeriodSec = corridorHz > 0 ? 1.0 / corridorHz : 0,
                    // Limit kroku (corridorslew= / corridorheadingslew=): velka inovace se rozlozi
                    // na vic mereni misto skoku pozy. Vychozi 0 = bez limitu.
                    SlewRateMps = ParamRegistry.CorridorSlew.Value,
                    SlewRateHeadingRadPerSec = Conversions.Deg2Rad(ParamRegistry.CorridorHeadingSlew.Value),
                    SeekBackSec = ParamRegistry.CorridorSeekBack.Value,
                    PositionSlewLimit = ParamRegistry.CorridorPosLimit.Value,
                };

                // Prirazeni koridoru k hrane site (assoc*): nejblizsi hrana nemusi byt ta spravna
                // - pri chybe polohy nekolika metru vyhraje u krizovatky pricna ulice. Skore je
                // chi-kvadrat z pricne odchylky a azimutu, obe delene svoji sigmou s PODLAHOU,
                // plus podelny presah za konec usecky (assocfloorlong, od 29. 9. 2026).
                // Viz doc/map-correlation-localization.md.
                corridorCfg.Association = new ARBot.Common.Localization.EdgeAssociationConfig
                {
                    Enabled = ParamRegistry.Assoc.Value,
                    Candidates = (int)ParamRegistry.AssocK.Value,
                    VetoRad = Conversions.Deg2Rad(ParamRegistry.AssocVeto.Value),
                    SigmaLateralFloorM = ParamRegistry.AssocFloorLat.Value,
                    SigmaLongitudinalFloorM = ParamRegistry.AssocFloorLong.Value,
                    SigmaHeadingFloorRad = Conversions.Deg2Rad(ParamRegistry.AssocFloorHdg.Value),
                    Chi2Max = ParamRegistry.AssocChi2.Value,
                    Chi2Margin = ParamRegistry.AssocMargin.Value,
                };
                corridorCfg.Association.Validate();
                if (!corridorCfg.Association.Enabled)
                    Trace.WriteLine("assoc=false: koridor se vztahuje k NEJBLIZSI hrane site "
                                    + "(chovani do 16. 9. 2026, kdy se polovina cyklu parovala "
                                    + "na pricnou ulici).");

                // Prah inlieru RANSACu: corridortol=konstanta,prirustekNaMetr. Vzdalena hranice je
                // radove nejistejsi nez blizka, takze jeden prah pro vsechny body je spatne - viz
                // CorridorConfig.InlierThresholdPerMeter. Parametr je tu proto, aby se ta hodnota
                // dala ZMERIT bezobsluznym A/B, ne uhodnout.
                string tol = ParamRegistry.CorridorTol.Value;
                if (!string.IsNullOrWhiteSpace(tol))
                {
                    if (TryParsePair(tol, out double abs, out double perM) && abs > 0 && perM >= 0)
                    {
                        corridorCfg.Corridor.InlierThresholdM = abs;
                        corridorCfg.Corridor.InlierThresholdPerMeter = perM;
                        Trace.WriteLine($"corridortol={tol}: prah inlieru {abs:F3} m + {perM:F3} m na metr "
                                        + "vzdalenosti bodu.");
                    }
                    else
                    {
                        Trace.WriteLine($"corridortol={tol} se neda rozebrat (cekam 'konstanta,prirustek', "
                                        + "konstanta kladna) -> vychozi prah.");
                    }
                }
                // Nejmensi pocet inlieru, aby hranice platila. Stejny duvod jako u corridortol:
                // je to nejvetsi ztratova brana prolozeni a vychozi hodnota je naladena na
                // starsim zaznamu odjinud, takze musi jit PROMERIT, ne hadat.
                //
                // Od 30. 9. 2026 v PROCENTECH RADKU pravdepodobnostniho obrazu (corridorinliers=,
                // corridorsingleinliers=), ne v bodech: hranice davaji jednu dvojici hran na radek,
                // takze pevny pocet byl vazany na rozliseni (sit 128x128 ~4x mene bodu nez plny
                // snimek). Viz CorridorConfig.MinInliersPercent a ARBot.Analyze probres.
                corridorCfg.Corridor.MinInliersPercent = ParamRegistry.CorridorInliers.Value;
                corridorCfg.Corridor.SingleEdgeMinInliersPercent = ParamRegistry.CorridorSingleInliers.Value;
                Trace.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "corridorinliers={0} %, corridorsingleinliers={1} % radku pravdepodobnostniho obrazu "
                    + "(sit 128 radku: {2} / {3} bodu, plny snimek 480: {4} / {5}).",
                    corridorCfg.Corridor.MinInliersPercent, corridorCfg.Corridor.SingleEdgeMinInliersPercent,
                    corridorCfg.Corridor.EffectiveMinInliers(128), corridorCfg.Corridor.EffectiveSingleEdgeMinInliers(128),
                    corridorCfg.Corridor.EffectiveMinInliers(480), corridorCfg.Corridor.EffectiveSingleEdgeMinInliers(480)));

                // Merenie z JEDNE hrany (corridorsingle= / corridorsinglewidthstd=): na siroke
                // ceste oboustranny koridor nevznika (Modrany 23. 9. 2026: ani jedno merenie).
                corridorCfg.Corridor.SingleEdge = ParamRegistry.CorridorSingle.Value;
                corridorCfg.SingleEdgeWidthStdM = ParamRegistry.CorridorSingleWidthStd.Value;
                if (!corridorCfg.Corridor.SingleEdge)
                    Trace.WriteLine("corridorsingle=false: koridor meri jen z OBOU hran "
                                    + "(chovani do 24. 9. 2026).");

                var corridor = new ARBot.Common.Localization.CorridorLocalizer(
                    engine, RoadNetwork, fusionConfig.GeoReference, corridorCfg);

                CorridorLocalizer = corridor;
                stages.Add(corridor);
                // Snimky kamer forwarduje ridici smycka po pullu (stejny zdroj jako LocalNavigator).
                connections.Add(loop.Output.Connect(corridor));
                connections.Add(corridor.Output.Connect(stream));
            }

            // NAUCENA SIRKA CESTY DO MAPY: prekryv sirek do RoadScene korelatoru a do MapMsg
            // (World pohled, webovy pudorys). Graf site se NEMENI.
            //
            // ⚠️ Scena VIRTUALNI KAMERY se stavi zvlast v ARBotHW a prekryv NEDOSTANE - kdyby ho
            // dostala, simulace by renderovala cestu podle odhadu a koridor by meril SAM SEBE
            // (tataz past jako camerapose=fusion). Hlida to RoadWidthVirtualCameraIsolationTests.
            // Viz doc/plan-naucena-sirka-do-mapy.md.
            if (!ParamRegistry.RoadWidthMap.Value)
            {
                Trace.WriteLine("roadwidthmap=false: naucena sirka do mapy nejde (vychozi stav). "
                                + "Zapnout lze parametrem roadwidthmap=true.");
            }
            else if (CorridorLocalizer == null || RoadNetwork == null || fusionConfig.GeoReference == null)
            {
                Trace.WriteLine("roadwidthmap=true, ale neni odkud brat sirky (corridor=false nebo "
                                + "chybi mapa) -> updater se nezaklada.");
            }
            else
            {
                var widthUpdater = new RoadWidthMapUpdater(
                    RoadNetwork, fusionConfig.GeoReference, CorridorLocalizer.Widths,
                    s => { if (MapCorrelator != null) MapCorrelator.Scene = s; },
                    m => { MapMessage = m; stream.Publish(m); },
                    new RoadWidthMapUpdaterConfig(),
                    MapMessage?.Name);

                stages.Add(widthUpdater);
                connections.Add(stream.Connect(widthUpdater));
            }

            // MISE. Vylucuji se, takze se nevybiraji booleovskymi prepinaci jako ostatni stupne, ale
            // jednim selektorem mission=. Dve mise zapnute zaroven by si prepisovaly mrkev a neslo
            // by poznat, ktera vyhrala. Viz doc/mission-freerun.md.
            string mission = (ParamRegistry.Mission.Value ?? "none").Trim().ToLowerInvariant();

            // Novy graf = nove mise. Bez tohoto by po Stop + Start s JINOU misi zustala viset ta
            // predchozi a CurrentMission by hlasila obe (typ dohledany 5. 9. 2026; do te doby
            // se druhy Start s jinou misi nikde nedelal, s vyberem mise z webu uz ano).
            FreeRunMission = null;
            RobotourMission = null;
            // Bez tohohle by po zastaveni zustala mrtva reference a stranka by nabizela
            // „Zapsat do senzoru" proti misi, ktera uz nebezi.
            MagCalMission = null;
            // Chybel tu do 29. 9. 2026: po Stop + Start s jinou (nebo nezalozenou) misi by stranka
            // dal hlasila Track, ktery uz nebezi.
            TrackMission = null;
            MissionNotCreatedReason = null;

            switch (mission)
            {
                case "":
                case "none":
                    break;

                case "freerun":
                    if (navigator == null)
                    {
                        MisiNelzeZalozit(mission, "neni lokalni navigator");
                        break;
                    }

                    var freeRunCfg = new ARBot.Common.Missions.FreeRunConfig();
                    // freerunlook= je JEDINA skutecna ladici konstanta mise (viz FreeRunConfig).
                    double look = ParamRegistry.FreeRunLook.Value;   // default = FreeRunConfig.LookaheadM
                    if (look != freeRunCfg.LookaheadM)
                    {
                        freeRunCfg.LookaheadM = look;
                        Trace.WriteLine($"freerunlook={look:F2}: lookahead mrkve mise FreeRun.");
                    }

                    // Mise ma VLASTNI CorridorSource, ne ten z CorridorLocalizeru: jeho stupen
                    // vubec nemusi byt zalozeny (corridor=false je vychozi) a hlavne vyzaduje mapu,
                    // kterou FreeRun nema. Parovani snimku je bezstavove vuci mape, takze dva
                    // zdroje vedle sebe si nevadi.
                    // freerunsingle= mrkev i podle JEDINE hrany; sirku k ni bere NAUCENOU (tentyz odhad
                    // lokalizace, ze ktereho cte i RoadWidthMapUpdater), jinak z mapy - obe jen s nactenou
                    // mapou (bez mapy drzi zmereny odstup od hrany). Viz FreeRunConfig.UseSingleEdge.
                    freeRunCfg.UseSingleEdge = ParamRegistry.FreeRunSingle.Value;
                    // Odstup pozadovane cary od praveho kraje cesty: tatáz mez, od ktere planovac
                    // pusti plnou rychlost podel prekazky (SafeDist + EdgeMarginM), aby sledovala
                    // i safedist=. Viz FreeRunConfig.MinRightEdgeClearanceM.
                    freeRunCfg.MinRightEdgeClearanceM = plannerCfg.SafeDist + plannerCfg.EdgeMarginM;
                    if (!freeRunCfg.UseSingleEdge)
                        Trace.WriteLine("freerunsingle=false: FreeRun jede jen podle oboustranneho koridoru (A/B).");
                    Func<RobotState, ARBot.Common.Localization.RoadCorridor, ARBot.Common.Localization.RoadAxisMatch?> freeRunRoad = null;
                    var freeRunNet = RoadNetwork;
                    var freeRunGeo = fusionConfig.GeoReference;
                    if (freeRunNet != null && freeRunGeo != null)
                        freeRunRoad = (p, c) => ARBot.Common.Missions.FreeRunMission.MapRoadAt(
                            freeRunNet, freeRunGeo, p, c, freeRunCfg);

                    // Naucena sirka: odhad lokalizace (mise z nej jen cte). Bez lokalizace neni
                    // naucena sirka nikde - ani v mape - a mise bere mapovou.
                    var freeRunWidths = CorridorLocalizer?.Widths;
                    if (freeRunRoad != null && freeRunWidths == null && freeRunCfg.UseSingleEdge)
                        Trace.WriteLine("mission=freerun: sirka u jedine hrany jen z MAPY - naucenou "
                                        + "dava lokalizace koridoru (corridor=true).");

                    var freeRun = new ARBot.Common.Missions.FreeRunMission(
                        engine, navigator,
                        new ARBot.Common.Localization.CorridorSource(engine),
                        freeRunCfg, mapRoad: freeRunRoad, learnedWidths: freeRunWidths);

                    FreeRunMission = freeRun;
                    stages.Add(freeRun);
                    // Snimky kamer forwarduje ridici smycka po pullu (tyz zdroj jako LocalNavigator).
                    connections.Add(loop.Output.Connect(freeRun));
                    connections.Add(freeRun.Output.Connect(stream));
                    Trace.WriteLine("mission=freerun: jizda v prave polovine koridoru, bez mapy "
                                    + $"(lookahead {freeRunCfg.LookaheadM:F2} m).");
                    break;

                case "robotour":
                    // Soutezni mise: depo -> nakladka -> vykladka -> depo, cile z QR kodu.
                    // Ridi GLOBALNI navigaci (LLA cile), takze bez mapy nema co zadavat.
                    if (GlobalNavigator == null)
                    {
                        MisiNelzeZalozit(mission, "neni globalni navigace (chybi mapa map= nebo GeoReference)");
                        break;
                    }

                    var robotourCfg = new ARBot.Common.Missions.RobotourConfig();
                    // Jediny parametr, ktery se ladi bez prekladu: jak dlouho musi fix v depu
                    // neprerusene vyhovovat. Zbytek jsou bezpecnostni stropy z dokumentu.
                    double depotFix = ParamRegistry.DepotFix.Value;   // default = RobotourConfig.DepotFixSec
                    if (depotFix != robotourCfg.DepotFixSec)
                    {
                        robotourCfg.DepotFixSec = depotFix;
                        Trace.WriteLine($"depotfix={depotFix:F1}: okno kvalitniho fixu v depu.");
                    }
                    // Prah HDOP pro armovani: 19. 9. 2026 na soutezi byl HDOP mezi budovami 2,0-2,95
                    // a mise s vychozim 2,0 stala 158 s v ArmingAtDepot. Viz doc/robotour-mission.md.
                    double depotHdop = ParamRegistry.DepotHdop.Value;
                    if (depotHdop != robotourCfg.MaxHdop)
                    {
                        robotourCfg.MaxHdop = depotHdop;
                        Trace.WriteLine($"depothdop={depotHdop:F1}: nejvyssi HDOP fixu, ktery v depu vyhovuje.");
                    }

                    // Scanner QR je SAMOSTATNY stupen vedle mise - mise o kamerach nic nevi, jen
                    // odebira QrCodeMsg. Vypnuty je do chvile, nez ho mise zapne (a ta ho zapina
                    // vyhradne pod drzenym nouzovym zastavenim).
                    var qrCfg = new ARBot.Common.Vision.Qr.QrScannerConfig();
                    string qrCam = ParamRegistry.QrCamera.Value;
                    if (qrCam != null)
                    {
                        qrCfg.CameraName = qrCam;
                        Trace.WriteLine(string.IsNullOrWhiteSpace(qrCam)
                            ? "qrcamera= (prazdne): skenuji se VSECHNY kamery."
                            : $"qrcamera={qrCam}: kod se cte z teto kamery.");
                    }

                    var qrScanner = new ARBot.Common.Vision.Qr.QrScanner(
                        new ARBot.Common.Vision.Qr.ZXingQrDecoder(), qrCfg);
                    QrScanner = qrScanner;
                    stages.Add(qrScanner);
                    // Snimky kamer forwarduje ridici smycka po pullu (tyz zdroj jako LocalNavigator).
                    connections.Add(loop.Output.Connect(qrScanner));
                    connections.Add(qrScanner.Output.Connect(stream));

                    var robotour = new ARBot.Common.Missions.RobotourMission(
                        GlobalNavigator, engine, fusionConfig.GeoReference,
                        control: loop, scanner: qrScanner,
                        parser: new ARBot.Common.Missions.GeoUriTargetParser(),
                        routes: GlobalNavigator, config: robotourCfg);

                    RobotourMission = robotour;
                    stages.Add(robotour);
                    // Mise potrebuje GPS (fix v depu) a stav motoru (nouzove zastaveni) primo ze
                    // zdroju, precteny kod ze scanneru a hlaseni Arrived/NoRoute z globalni vrstvy.
                    connections.Add(qrScanner.Output.Connect(robotour));
                    connections.Add(GlobalNavigator.Output.Connect(robotour));
                    connections.Add(robotour.Output.Connect(stream));
                    // Primarni merenia (GPSState pro fix v depu, MotorStateBase pro nouzove
                    // zastaveni) - tentyz sev, jakym je bere ridici smycka.
                    connections.Add(processing.Connect(robotour));
                    // Mise se rozjizdi SAMA (5. 9. 2026, pokyn autora). Do te doby ji spoustelo
                    // JEDINE tlacitko "Start mise" v UI panelu, takze v headless (kde panel neni)
                    // zustala navzdy v Idle a robot stal - pritom uvodni radek hlasil "robot se
                    // rozjede bez dalsiho pokynu". Nalezeno 5. 9. 2026 diky radku stavu na strance.
                    //
                    // Bezpecne to je proto, ze auto-start robota NEROZJEDE: automat jde
                    // Idle -> ArmingAtDepot (ceka na kvalitni fix) -> AwaitingEStop (ceka, az clovek
                    // ZMACKNE nouzove zastaveni). Prvni pohyb tedy porad vyzaduje cloveka u robota,
                    // ktery stop stiskne a zase uvolni. Tlacitko v UI zustava - StartMission() mimo
                    // Idle nic nedela, takze uz jen restartuje misi, ktera skoncila.
                    robotour.StartMission();
                    Trace.WriteLine("mission=robotour: automat depo -> nakladka -> vykladka -> depo. "
                                    + "Mise nastartovana; ceka na kvalitni fix a pak na stisk nouzoveho zastaveni.");
                    break;

                case "magcal":
                    // Sev pro cteni a zapis registru: na zeleze binarni VN100, v simulaci
                    // uloziste v pameti. Bez toho druheho by se mise ve virtualnim HW vubec
                    // nezalozila a proceduru by neslo proklikat ani otestovat od zacatku do
                    // konce - viz doc/plan-vn100-kalibrace.md.
                    ARBot.Common.Missions.IMagCalControl magCtl = null;
                    if (ARBotHW.Current.IMU is ARBot.HAL.Devices.AHRS.VN100IMUBinary vn)
                        magCtl = new ARBot.HAL.Devices.AHRS.VnMagCalControl(vn);
                    else if (ParamRegistry.VirtualHw.Value)
                    {
                        magCtl = new ARBot.HAL.Devices.AHRS.VirtualMagCalControl(
                            ARBotHW.Current.VirtualSensors);
                        Trace.WriteLine("mission=magcal ve VIRTUALNIM HW: registry jsou v pameti, "
                                        + "do zadneho senzoru se nezapisuje. Overuje se tim NAS "
                                        + "retez, ne chovani VN100.");
                    }

                    if (magCtl == null)
                    {
                        MisiNelzeZalozit(mission, "neni binarni VN100 (IMU je "
                                                  + (ARBotHW.Current.IMU?.Name ?? "null")
                                                  + ") ani virtualni HW");
                        break;
                    }

                    var magcal = new ARBot.Common.Missions.MagCalMission(magCtl, loop);

                    // Mise vymaze registr 23: kurz z pole (imuheadingsrc=field) by sel z nekompenzovaneho
                    // pole a pevna brana |B| ho nezastavi (revize faze 5b, 25. 11. 2026). Bez kurzu
                    // z pole se nic nemeni. Yaw VN100 (vychozi zdroj) stoji na temz poli, ale jeho
                    // vypnuti by menilo vychozi chovani - samostatne tema, rozhodne autor.
                    if (fusionConfig.CompassHeadingSource == ImuHeadingSource.Field)
                    {
                        mapper.FieldHeadingBlockedReason = "probiha mise magcal (registr 23 vymazany, pole nekompenzovane)";
                        Trace.WriteLine("mission=magcal: kurz z pole (imuheadingsrc=field) se po dobu mise do fuze nevydava.");
                    }

                    MagCalMission = magcal;
                    stages.Add(magcal);
                    // Mise potrebuje IMUState, ne snimky kamer -> pripojuje se na fan-out
                    // PRIMARNICH zprav, ne na vystup ridici smycky.
                    connections.Add(processing.Connect(magcal));
                    connections.Add(magcal.Output.Connect(stream));

                    // Startuje sama (jako Robotour). Bezpecne to je proto, ze mise regulator
                    // ZAHODI a nikdy ho nenastavi - robot se nemuze rozjet konstrukcne.
                    magcal.StartMission();

                    // Hlasit "meri", kdyz mise nezacala, by byla nepravda - a prave takove
                    // hlaseni se pak hleda hodinu (viz nalez z 2. 9. 2026 o kamerach).
                    Trace.WriteLine(magcal.Phase == ARBot.Common.Missions.MagCalPhase.Collecting
                        ? "mission=magcal: robot STOJI a meri kalibraci magnetometru. Otacej s nim "
                          + "rukou podle pokynu na strance; zapis do senzoru je tlacitko pod "
                          + "drzenym nouzovym zastavenim."
                        : $"mission=magcal: mise NEZACALA ({magcal.Phase}) - " + magcal.PhaseText);
                    break;

                case "track":
                    // Objezd mist ze souboru .track. Ridi GLOBALNI navigaci (LLA cile), takze
                    // bez mapy nema co zadavat - stejne jako Robotour.
                    if (GlobalNavigator == null)
                    {
                        MisiNelzeZalozit(mission, "neni globalni navigace (chybi mapa map= nebo GeoReference)");
                        break;
                    }

                    string trackRaw = ParamRegistry.Track.Value;
                    // ⚠️ Vadny seznam je duvod misi NEZALOZIT, ne jezdit podle jeho citelne casti:
                    // robot by objel jinou trasu, nez clovek zadal, a poznalo by se to jen tim, co
                    // v ni NENI. Tataz kontrola bezi uz pri vyberu mise ze stranky (TrackPlanProblem).
                    string trackProblem = TrackPlanProblem(out var trackPlan);
                    if (trackProblem != null)
                    {
                        MisiNelzeZalozit(mission, trackProblem);
                        break;
                    }

                    var trackCfg = new ARBot.Common.Missions.TrackConfig();
                    double trackOffRoad = ParamRegistry.TrackOffRoad.Value;
                    if (trackOffRoad != trackCfg.MaxPointOffRoadM)
                    {
                        trackCfg.MaxPointOffRoadM = trackOffRoad;
                        Trace.WriteLine($"trackoffroad={trackOffRoad:F0}: limit odstupu mista "
                                        + "od site cest.");
                    }

                    var track = new ARBot.Common.Missions.TrackMission(
                        GlobalNavigator, trackPlan, control: loop,
                        routes: GlobalNavigator, config: trackCfg);

                    TrackMission = track;
                    stages.Add(track);
                    // Mise potrebuje stav motoru (nouzove zastaveni) primo ze zdroju a hlaseni
                    // Arrived/NoRoute z globalni vrstvy.
                    connections.Add(GlobalNavigator.Output.Connect(track));
                    connections.Add(processing.Connect(track));
                    connections.Add(track.Output.Connect(stream));

                    // Startuje sama (jako Robotour). Bezpecne to je proto, ze auto-start robota
                    // NEROZJEDE: automat jde Idle -> AwaitingEStop (ceka, az clovek ZMACKNE
                    // nouzove zastaveni) -> AwaitingEStopRelease (a jeho uvolneni je pokyn "jed").
                    // Prvni pohyb tedy porad vyzaduje cloveka u robota.
                    track.StartMission();
                    Trace.WriteLine($"mission=track: {trackPlan} ze souboru '{trackRaw}'. "
                                    + "Mise nastartovana; ceka na STISK a pak UVOLNENI nouzoveho "
                                    + "zastaveni.");
                    break;

                default:
                    // Tise ignorovat neznamou misi by znamenalo "mise nebezi, i kdyz si ji nekdo
                    // pral" - a to je presne ten druh chyby, ktery se pak hleda na soutezi.
                    MisiNelzeZalozit(mission, "neznama mise (znam none|freerun|robotour|magcal|track)");
                    break;
            }

            // Odvozene vystupy stupnu -> Stream.
            connections.Add(loop.Output.Connect(stream));

            // Router: primarni -> Stream i processing; odvozene -> jen Stream.
            var router = new RoleRouter(stream, processing);

            // Volitelny zaznam (best-effort) jako odberatel Stream. Bloby nizky limit.
            //
            // VYSLEDEK, ne zamer (od 6. 10. 2026, prov-zaznam-nevidet-ze-nebezi): RecordPath se plni
            // az po zalozeni souboru a hlaska jde do Trace TADY - most do zaznamu uz stoji, takze je
            // i v samotnem .rec. Zalozeni, ktere selze, robota nezastavi (chybejici zaznam je horsi
            // diagnostika, nespusteny robot horsi vysledek), ale DUVOD je videt na strance.
            if (!string.IsNullOrEmpty(recordFile))
            {
                try
                {
                    fileData = new FileStream(recordFile, FileMode.Create, FileAccess.Write, FileShare.Read);
                    fileIndex = new FileStream(recordFile + ".idx", FileMode.Create, FileAccess.Write, FileShare.Read);
                    // fsync hned po zalozeni: soubor (a jeho polozka v adresari) musi existovat i po
                    // vypadku napajeni v prvnich minutach - koren ma commit=120.
                    ((FileStream)fileData).Flush(true);
                    ((FileStream)fileIndex).Flush(true);
                }
                catch (Exception ex)
                {
                    CloseFiles();
                    noRecordReason = $"soubor zaznamu nejde zalozit ({ex.Message})";
                    recordFailed = true;
                    recordFile = null;
                }
            }

            if (!string.IsNullOrEmpty(recordFile))
            {
                // ImageMsg (odvozene RGB JPEG + backproject) best-effort (limit 2). CameraFrame je
                // MERENI (primarni) - zaznamenava se VZDY (mimo mapu = neomezeny, bezztratova fronta);
                // obrazy uvnitr jsou uz komprimovane (RGB Jpeg, Prob Png, Depth Deflate - viz CameraFrame.ToData).
                var limits = new Dictionary<string, int> { ["ImageMsg"] = 2 };
                recording = new RecordingTarget(fileData, fileIndex, Enc,
                                                OverflowPolicy.DropNewest, limits,
                                                durableInterval: RecordSyncInterval);
                connections.Add(stream.Connect(recording));
                RecordPath = recordFile;
                NoRecordReason = null;
                RecordFailed = false;
                Trace.WriteLine($"ZAZNAM: beh se nahrava do {recordFile}");
            }
            else
            {
                RecordPath = null;
                NoRecordReason = noRecordReason ?? "bez zaznamu";
                RecordFailed = recordFailed;
                Trace.WriteLine($"ZAZNAM: {(recordFailed ? "SELHAL" : "BEZ ZAZNAMU")} - {NoRecordReason}");
            }

            // Kořenove zdroje ze senzoru ARBotHW (robustni: chybejici senzor se preskoci).
            BuildSensorSources(hw, router);

            // NAPETI BATERIE: median z motorove jednotky a varovani pod batwarn= (do Trace jen pri
            // prechodu stavu, stranka nahledu cte tentyz objekt). Na Robotouru 19. 9. 2026 robot
            // zastavil s vybitou baterii a stranka napeti vubec neukazovala (prov-baterie-na-strance).
            Battery = new ARBot.Common.Diagnostics.BatteryMonitor(ParamRegistry.BatWarn.Value,
                                                                  warnSoc: ParamRegistry.BatWarnSoc.Value);
            if (Battery.WarnVolts <= 0)
                Trace.WriteLine("batwarn=0: na napeti baterie se nevaruje (jen se ukazuje).");
            stages.Add(Battery);
            connections.Add(stream.Connect(Battery));

            // HLIDAC UVAZNUTI: robot ma jet (cil navigace / FreeRun), nedrzi ho STOP ani hold, a stoji.
            // Jen hlasi - od 20 s "stoji", od 60 s "UVAZL" - do Trace, do zaznamu (StuckMsg) a na
            // stranku nahledu (cte tentyz objekt). Do 8. 10. 2026 uvaznuti nehlasil nikdo: navigace
            // i mise rikaly "jede" a robot stal do zasahu obsluhy (nav-uvaznuti-neohlasene).
            Stuck = new ARBot.Common.Diagnostics.StuckMonitor();
            stages.Add(Stuck);
            connections.Add(stream.Connect(Stuck));
            connections.Add(Stuck.Output.Connect(stream));

            // HLIDAC PROKLUZU KOL: uhlova rychlost z kol proti gyru (tentyz vzorec a rozchod jako
            // Odo/rate ve fuzi). Jen hlasi - skoncene epizody do Trace (skrcene), WheelSlipMsg do
            // zaznamu a radek na stranku nahledu; fuzi nemeni. Do 11. 10. 2026 nesla kola 24 %
            // integralu omega a prokluz i otoceni rukou sly do kurzu bez jedineho hlaseni
            // (lok-fuze-rucni-otoceni).
            Slip = new ARBot.Common.Diagnostics.WheelSlipMonitor(
                ARBot.Common.Diagnostics.WheelSlipConfig.From(FusionConfig));
            stages.Add(Slip);
            connections.Add(stream.Connect(Slip));
            connections.Add(Slip.Output.Connect(stream));

            // HLIDAC ROZCHODU GPS S POZOU: median rozdilu fix - poza (fixy, ktere by vzala fuze)
            // za 30 s drzi nad prahem -> Trace a radek na strance nahledu; fuzi nemeni. S gpsposstd=30
            // GPS pozu skoro netahne, takze jizda po soubezne ulici, posun mapy nebo drift odometrie
            // by jinak nebyly videt nikde. Misto faze 3 planu chyb senzoru (odlozena, rozhodnuti autora
            // 25. 11. 2026), viz lok-gps-rozchod-s-pozou.
            GpsDivergence = new ARBot.Common.Diagnostics.GpsDivergenceMonitor(FusionConfig);
            stages.Add(GpsDivergence);
            connections.Add(stream.Connect(GpsDivergence));

            // HLIDAC SVISLICE VPE (vpewatch=, vychozi vypnuto do zmrazeni prahu): vlastni svislice
            // z gyra a akcelerometru proti svislici VPE ve VN100; tridy OK / VPE / POLE / BRANA do Trace
            // a na stranku nahledu. Fuzi nemeni. Svislice VPE byla v epizodach o 6-48 st vedle a VN yaw
            // s ni o 15-180 st (doc/plan-ekf-faze5-naklony.md § 6). Slouzi i jako zivy ukazatel pro
            // pokusy s ladenim VPE (hw-vn100-vpe-ladeni).
            if (ParamRegistry.VpeWatch.Value)
            {
                VpeTilt = new ARBot.Common.Diagnostics.VpeTiltMonitor(FusionConfig);
                stages.Add(VpeTilt);
                connections.Add(stream.Connect(VpeTilt));
            }

            // Most Trace -> Info: debugovaci vystup (Debug.WriteLine i logy Avalonie) tece do Stream,
            // takze se ULOZI DO ZAZNAMU a da se precist zpetne - i z behu na zarizeni, kde k oknu
            // Debug output nikdo nesedi. Zalozeny a zapojeny do Trace je uz od zacatku dratovani
            // (radky ceka ve fronte); tady se jen pripoji na Stream a spusti se se stupni, kdy uz
            // stoji zaznam i dokumenty. Viz doc/record-replay.md.
            stages.Add(traceBridge);
            connections.Add(traceBridge.Output.Connect(stream));

            // --- Start: cile pred zdroji ---
            foreach (var st in stages) st.Start();
            recording?.Start();

            // Casovac scheduleru: pravidelne pumpuje ridici smycku (~Profile.Ts).
            // Reentrancni pojistka: System.Threading.Timer callbacky se pri pomalem Pump()
            // (napr. blokujici zapis na nedostupny UART) jinak PREKRYVAJI a zahlti threadpool.
            // Guard zajisti, ze v jednom okamziku bezi nejvyse jeden Pump; zameskane takty
            // dozene Scheduler pri pristim tiku.
            int periodMs = Math.Max(1, Profile.Ts);
            int pumping = 0;
            schedTimer = new Timer(_ =>
            {
                if (Interlocked.Exchange(ref pumping, 1) == 1)
                    return; // predchozi tik jeste bezi
                // Trace, ne Debug: tohle je POSLEDNI zachytka pod ridici smyckou. Debug.WriteLine je
                // [Conditional("DEBUG")], takze v Release (a ten bezi na zarizeni) by po poruche
                // rizeni nezustala zadna stopa. Samotne zastaveni robota resi ControlLoop.OnTick,
                // ktery si vyjimku osetruje sam; sem uz se dostane jen to, co je mimo nej.
                try { loop.Pump(); }
                catch (Exception ex) { Trace.WriteLine($"ARBotRuntime: takt ridici smycky selhal: {ex}"); }
                finally { Volatile.Write(ref pumping, 0); }
            }, null, periodMs, periodMs);

            if (perf != null)
            {
                foreach (var s in stages)
                    perf.AddStage(s);
                perf.Start();
            }

            foreach (var s in sources) s.Start();

            // Mapa na Stream az uplne nakonec - to uz je pripojeny zaznam i otevrene dokumenty,
            // takze ji world view vykresli a soucasne se ulozi do zaznamu (prehraje se ve View).
            if (MapMessage != null)
                stream.Publish(MapMessage);
        }

        /// <summary>
        /// Silnicni sit nactena pri startu (parametr <c>map=</c>) - mapa, podle ktere se robot
        /// naviguje a se kterou koreluje occupancy grid. Sdilena: cte ji navigace, world view
        /// a (kdyz neni <c>visionmap=</c>) i render virtualnich kamer. null = bez mapy.
        /// </summary>
        public RoadNetwork RoadNetwork { get; private set; }

        /// <summary>
        /// Pocatek lokalni ENU roviny odpovidajici <see cref="RoadNetwork"/>. null = bez mapy.
        /// </summary>
        public GeoReference MapOrigin { get; private set; }

        /// <summary>
        /// Nactena mapa jako zprava pro world view. Publikuje se na <see cref="Stream"/> na konci
        /// dratovani (odtud i do zaznamu, takze se prehraje i ve View), ale drzi se **i potom** -
        /// Stream zpravy neprehrava, takze pohled otevreny az za behu by ji jinak neuvidel.
        /// null = bez mapy.
        /// </summary>
        public MapMsg MapMessage { get; private set; }

        /// <summary>
        /// Zachyti <see cref="MapMsg"/> z prehravaneho zaznamu do <see cref="MapMessage"/> — aby
        /// ve View platila tataz zaruka jako v Run: „pohled otevreny az za behu mapu dostane".
        ///
        /// <para>Je to jen odchyt, nic se tu nekresli ani neprepocitava; <see cref="Post"/> chodi
        /// z vlakna prehravace, takze se jen priradi reference (MapMsg se po vzniku nemeni).</para>
        /// </summary>
        private sealed class MapCapture : IMessageSink
        {
            private readonly ARBotRuntime rt;

            public MapCapture(ARBotRuntime runtime) => rt = runtime;

            public void Post(Message msg)
            {
                if (msg is MapMsg m) rt.MapMessage = m;
            }
        }

        /// <summary>
        /// Silnicni sit pro RENDER virtualnich kamer (parametr <c>visionmap=</c>). null = neni zadana,
        /// kamery renderuji z <see cref="RoadNetwork"/>.
        ///
        /// <para><b>Nac to je:</b> kamery pak vidi JINOU mapu, nez podle ktere se robot naviguje
        /// a nez se kterou koreluje occupancy grid - tedy znama, kontrolovana nesrovnalost mezi
        /// "svetem" a "mapou". Je to druha (a cistsi) cesta k temuz, co dela umela chyba pozy
        /// (<c>poseerror=</c>): tam se posouva pozorovatel, tady svet. Viz doc/virtual-hw.md
        /// a doc/map-correlation-localization.md.</para>
        ///
        /// <para>Do fuze, navigace ani korelace tato sit NEVSTUPUJE - je jen zdrojem obrazu.</para>
        /// </summary>
        public RoadNetwork VisionRoadNetwork { get; private set; }

        /// <summary>
        /// <see cref="VisionRoadNetwork"/> jako zprava pro world view (aby bylo videt, jak daleko
        /// je "svet" od mapy).
        ///
        /// <para><b>Zamerne se NEPUBLIKUJE na <see cref="Stream"/></b> - a tedy ani do zaznamu.
        /// Zaznam ma popisovat, co robot vedel a videl, ne kulisu, ve ktere jsme ho zkouseli;
        /// druha <c>MapMsg</c> ve streamu by navic prepsala tu navigacni (odberatele si drzi
        /// posledni podle typu) a rozhodila pocatek lokalni ENU roviny ve View. World view si ji
        /// proto vyzvedava primo z runtime.</para>
        ///
        /// <para>null = <c>visionmap=</c> neni zadana nebo se nepovedlo nacist.</para>
        /// </summary>
        public MapMsg VisionMapMessage { get; private set; }

        /// <summary>
        /// Sit, ze ktere skutecne renderuji virtualni kamery: <see cref="VisionRoadNetwork"/>,
        /// kdyz je zadana, jinak navigacni <see cref="RoadNetwork"/>.
        /// </summary>
        public RoadNetwork CameraRoadNetwork => VisionRoadNetwork ?? RoadNetwork;

        /// <summary>
        /// Globalni navigace (trasa po OSM siti). null = bez mapy nebo mimo rezim Run.
        /// Vystavena UI pro zadani cile. Viz doc/global-navigation-runtime.md.
        /// </summary>
        public GlobalNavigator GlobalNavigator { get; private set; }

        /// <summary>
        /// Supervizor zotaveni kamer (zaseknuty reconnect -> recyklace RealSense kontextu, pod
        /// drzenym zastavenim). <c>null</c>, dokud runtime nebezi. Viz doc/plan-drive-hold.md.
        /// </summary>
        public CameraRecoverySupervisor CameraRecovery { get; private set; }

        /// <summary>
        /// Korelace occupancy gridu s mapou (odhad chyby polohy). Bez mapy nevznikne.
        /// Viz doc/map-correlation-localization.md.
        /// </summary>
        public ARBot.Common.Localization.MapCorrelator MapCorrelator { get; private set; }

        /// <summary>
        /// Hranova lokalizace: koridor z hranic cesty v obraze proti ose cesty z mapy
        /// (parametr <c>corridor=true</c>). Bez mapy nevznikne.
        /// Viz doc/map-correlation-localization.md.
        /// </summary>
        public ARBot.Common.Localization.CorridorLocalizer CorridorLocalizer { get; private set; }

        /// <summary>
        /// Napeti baterie (median z motorove jednotky) a varovani pod <c>batwarn=</c>; <c>null</c>
        /// pred prvnim startem. Cte ho stranka nahledu. Viz prov-baterie-na-strance.
        /// </summary>
        public ARBot.Common.Diagnostics.BatteryMonitor Battery { get; private set; }

        /// <summary>
        /// Hlidac uvaznuti (robot stoji pri jizde) - stranka nahledu z nej cte radek „stojí / UVÁZL".
        /// Viz nav-uvaznuti-neohlasene.
        /// </summary>
        public ARBot.Common.Diagnostics.StuckMonitor Stuck { get; private set; }

        /// <summary>
        /// Hlidac prokluzu kol (otaceni z kol nesouhlasi s gyrem) - stranka nahledu z nej cte radek
        /// „PROKLUZ kol". Viz lok-fuze-rucni-otoceni.
        /// </summary>
        public ARBot.Common.Diagnostics.WheelSlipMonitor Slip { get; private set; }

        /// <summary>
        /// Hlidac rozchodu GPS s pozou fuze - stranka nahledu z nej cte radek „GPS nesouhlasí s pózou"
        /// a median rozdilu. Viz lok-gps-rozchod-s-pozou.
        /// </summary>
        public ARBot.Common.Diagnostics.GpsDivergenceMonitor GpsDivergence { get; private set; }

        /// <summary>
        /// Hlidac svislice VPE (jen s <c>vpewatch=true</c>, jinak <c>null</c>) - stranka nahledu z nej
        /// cte radek „VPE: svislice vedle“. Viz doc/plan-ekf-faze5-naklony.md § 6.
        /// </summary>
        public ARBot.Common.Diagnostics.VpeTiltMonitor VpeTilt { get; private set; }

        /// <summary>
        /// Hlidac a pojistka biasu kompasu z mapperu fuze (jen s <c>ekfcompassbias=true</c>, jinak
        /// <c>null</c>) - stranka nahledu z nej cte bias, jeho sigmu a stav alarmu. Viz
        /// doc/plan-ekf-chyby-senzoru.md, faze 2.
        /// </summary>
        public ARBot.Common.Diagnostics.CompassBiasGuard CompassBiasGuard { get; private set; }

        /// <summary>Bezici mise FreeRun, nebo <c>null</c> (viz <c>mission=</c>).</summary>
        public ARBot.Common.Missions.FreeRunMission FreeRunMission { get; private set; }

        /// <summary>
        /// Bezici mise Robotour, nebo <c>null</c> (viz <c>mission=</c>). Mise <b>ceka na „Start"</b> —
        /// sama se nerozjede. Viz doc/robotour-mission.md.
        /// </summary>
        public ARBot.Common.Missions.RobotourMission RobotourMission { get; private set; }

        /// <summary>
        /// Bezici mise <c>magcal</c> (kalibrace magnetometru), nebo <c>null</c> (viz
        /// <c>mission=</c>). Vystavena webu kvuli tlacitku „Zapsat do senzoru".
        ///
        /// <para>Zaklada se <b>jen s binarnim VN100</b> — v simulaci a s jinym IMU nema co merit.
        /// Viz doc/plan-vn100-kalibrace.md.</para>
        /// </summary>
        public ARBot.Common.Missions.MagCalMission MagCalMission { get; private set; }

        /// <summary>
        /// Bezici mise <c>track</c> (objezd mist ze souboru), nebo <c>null</c> (viz
        /// <c>mission=</c> a <c>track=</c>). Viz doc/track-mission.md.
        /// </summary>
        public ARBot.Common.Missions.TrackMission TrackMission { get; private set; }

        /// <summary>
        /// <b>Proc zadana mise NEVZNIKLA</b> (napr. <c>"track: track= ... neni zadany"</c>), nebo
        /// <c>null</c> — mise bezi, nebo zadna zadana nebyla. Nastavuje <c>Start</c>.
        ///
        /// <para><b>Nacpak:</b> do 29. 9. 2026 sla tahle informace jen do <c>Trace</c>, takze stranka
        /// nahledu po vyberu <c>track</c> bez <c>track=</c> ukazala „mise: zadna" — obsluha u robota
        /// s telefonem nevidela, ze se neco pokazilo, natoz co. Journal na miste k dispozici neni.</para>
        /// </summary>
        public string MissionNotCreatedReason { get; private set; }

        /// <summary>Mise se nezaklada: duvod do <c>Trace</c> (na zarizeni bezi Release) i na stranku.</summary>
        private void MisiNelzeZalozit(string mission, string duvod)
        {
            MissionNotCreatedReason = mission + ": " + duvod;
            Trace.WriteLine($"mission={mission}: {duvod} -> mise se nezaklada.");
        }

        /// <summary>
        /// Da se z <c>track=</c> nacist seznam mist? <c>null</c> = ano (<paramref name="plan"/> je
        /// nacteny), jinak duvod pro cloveka.
        ///
        /// <para>Jedna kontrola pro dve mista: zakladani mise ve <c>Start</c> a <b>vyber mise ze
        /// stranky</b> (<see cref="MissionPickProblem"/>). Kdyby si ji kazde psalo samo, rozesly by se
        /// — a stranka by pustila volbu, kterou runtime pak tise odmitne.</para>
        /// </summary>
        public static string TrackPlanProblem(out ARBot.Common.Missions.TrackPlan plan)
        {
            plan = null;
            string raw = ParamRegistry.Track.Value;
            if (string.IsNullOrWhiteSpace(raw))
                return "track= (soubor se seznamem mist) neni zadany - patri do profilu "
                       + "(config=) nebo na prikazovou radku, za behu ho zmenit nejde";
            try
            {
                plan = ARBot.Common.Missions.TrackPlan.Load(RepoPaths.Resolve(raw));
                return null;
            }
            catch (Exception ex)
            {
                return $"soubor track='{raw}' nejde pouzit: {ex.Message}";
            }
        }

        /// <summary>
        /// Kontrola <b>pred vyberem mise ze stranky</b>: <c>null</c> = mise pujde zalozit (co se da
        /// overit bez prestavby runtime), jinak duvod. Vyber mise prestavi runtime a zapne zaznam;
        /// kdyby mise pak nevznikla, zustal by robot stat s bezicim zaznamem a stranka uz by volbu
        /// nenabizela — navrat je jen restartem sluzby. Odmitnout volbu hned (409 s duvodem) nechava
        /// proces cekat na jinou.
        ///
        /// <para>Overuje jen to, co za behu zmenit nejde a co se da zjistit bez HW: <c>track=</c>
        /// u mise track. Chybejici mapa, VN100 apod. se ukazou az ze <see cref="Start"/> pres
        /// <see cref="MissionNotCreatedReason"/>.</para>
        /// </summary>
        public static string MissionPickProblem(string mission)
        {
            if (string.Equals(mission?.Trim(), "track", StringComparison.OrdinalIgnoreCase))
                return TrackPlanProblem(out _) is string duvod ? "mise track: " + duvod : null;
            return null;
        }

        /// <summary>
        /// Konfigurace fuze slozeneho behu, nebo <c>null</c> (runtime jeste nebezel). Cte ji webovy
        /// nahled, aby mohl ukazat, s jakymi prahy kvality se GPS posuzuje - a hlavne aby to byly
        /// TYTEZ prahy, jake pouziva fuze.
        /// </summary>
        public FusionConfig FusionConfig { get; private set; }

        /// <summary>
        /// <b>Bezici mise jako hlaseni stavu</b>, nebo <c>null</c> (zadna mise). Odpovi „jaka mise,
        /// v jake fazi a na co ceka" bez znalosti konkretni mise — pouziva to webovy nahled
        /// (doc/plan-headless-provoz.md).
        ///
        /// <para>Je to <b>pocitana</b> vlastnost nad <see cref="FreeRunMission"/>,
        /// <see cref="RobotourMission"/>, <see cref="MagCalMission"/> a
        /// <see cref="TrackMission"/>, ne dalsi pole: mise se vylucuji, takze nemuze byt co
        /// nastavit navic ani co zapomenout vynulovat.</para>
        ///
        /// <para>⚠️ <b>Pribude-li mise, patri i sem</b> — jinak by o ni stranka ani UI nevedely.
        /// U <c>magcal</c> je to podstatne: jeji <c>PhaseText</c> JE ten zivy ukazatel pokryti,
        /// podle ktereho obsluha u robota otaci (viz doc/plan-vn100-kalibrace.md); u
        /// <c>track</c> nese cislo mista a kolo (doc/track-mission.md).</para>
        /// </summary>
        public ARBot.Common.Missions.IMissionStatus CurrentMission
            => (ARBot.Common.Missions.IMissionStatus)FreeRunMission
               ?? (ARBot.Common.Missions.IMissionStatus)RobotourMission
               ?? (ARBot.Common.Missions.IMissionStatus)MagCalMission
               ?? TrackMission;

        /// <summary>
        /// Scanner QR kodu, nebo <c>null</c>. Zaklada se jen s misi Robotour a je <b>vypnuty</b>,
        /// dokud ho mise nezapne (a ta ho zapina vyhradne pod drzenym nouzovym zastavenim).
        /// </summary>
        public ARBot.Common.Vision.Qr.QrScanner QrScanner { get; private set; }

        /// <summary>
        /// Zapne diagnostiku merenii ve fuzi podle parametru <c>measdiag=</c>, pokud je zadany.
        ///
        /// <para>Hodnoty: <c>false</c> / nezadano = vypnuto (vychozi); <c>true</c> nebo <c>*</c> =
        /// vsechna merenia; cokoli jineho = seznam <b>podretezcu</b> nazvu zdroje oddeleny carkou,
        /// napr. <c>measdiag=MapCorr</c> nebo <c>measdiag=MapCorr,GPS</c>.</para>
        ///
        /// <para><b>Proc ne vzdycky.</b> Merenii chodi stovky za sekundu (IMU 100 Hz, odometrie
        /// 50 Hz, GPS 5 Hz), takze zapnute naplocho by to zaplavilo stream, zaznam i telemetricky
        /// pohled. Filtr na zdroj je proto pravidlo, ne vyjimka.</para>
        /// </summary>
        private static void ConfigureMeasurementDiagnostics(FusionProcessor fusion)
        {
            string spec = ParamRegistry.MeasDiag.Value;
            if (string.IsNullOrWhiteSpace(spec)) return;
            if (bool.TryParse(spec, out bool all))
            {
                if (!all) return;
                fusion.EnableMeasurementDiagnostics();
                Trace.WriteLine("measdiag=true: publikuji se MeasurementDiagMsg pro VSECHNA merenia "
                                + "(stovky za sekundu - jen pro ladeni).");
                return;
            }
            if (spec.Trim() == "*")
            {
                fusion.EnableMeasurementDiagnostics();
                Trace.WriteLine("measdiag=*: publikuji se MeasurementDiagMsg pro vsechna merenia.");
                return;
            }

            var needles = spec.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            fusion.EnableMeasurementDiagnostics(source =>
            {
                if (source == null) return false;
                foreach (var n in needles)
                    if (source.Contains(n, StringComparison.OrdinalIgnoreCase)) return true;
                return false;
            });
            Trace.WriteLine($"measdiag={spec}: publikuji se MeasurementDiagMsg pro zdroje obsahujici "
                            + string.Join(" | ", needles) + ".");
        }

        /// <summary>
        /// Nacte silnicni sit z parametru <c>map=&lt;cesta.osm&gt;</c> do <see cref="RoadNetwork"/> a
        /// zalozi z ni <see cref="MapOrigin"/> (stred obalky uzlu) jako pocatek lokalni ENU roviny.
        ///
        /// <para>Zamerne <b>nezavisi na <c>virtualhw</c></b>: sit i pocatek potrebuje i realny beh
        /// (globalni navigace, world view), a pocatek dany mapou je lepsi nez pocatek z prvniho fixu -
        /// je znamy pred fixem a je stejny napric behy i zaznamy. Viz doc/global-navigation-runtime.md.</para>
        ///
        /// <para>Chyba nacteni nesmi shodit start: bez mapy se jen jede dal (pocatek pak zalozi
        /// fallbackem GPS adapter z prvniho platneho fixu).</para>
        ///
        /// <para>Nakonec zkusi jeste <see cref="LoadVisionMapIfSpecified"/> - mapu pro render
        /// virtualnich kamer (<c>visionmap=</c>), ktera muze byt jina nez tato.</para>
        /// </summary>
        private void LoadMapIfSpecified(FusionConfig fusionConfig)
        {
            string mapPath = ParamRegistry.Map.Value;
            if (string.IsNullOrWhiteSpace(mapPath))
            {
                LoadVisionMapIfSpecified();
                return;
            }
            if (!File.Exists(mapPath))
            {
                Trace.WriteLine($"map={mapPath} neexistuje -> beh bez mapy.");
                LoadVisionMapIfSpecified();
                return;
            }

            try
            {
                RoadNetwork = ReadNetwork(mapPath);

                MapOrigin = BuildOriginFromMap(RoadNetwork);
                if (MapOrigin == null)
                {
                    Trace.WriteLine("map: sit neobsahuje zadne uzly -> beh bez mapy.");
                    RoadNetwork = null;
                    LoadVisionMapIfSpecified();
                    return;
                }

                // Pokud uz pocatek nekdo urcil, respektujeme ho (viz doc/virtual-hw.md).
                if (fusionConfig.GeoReference == null)
                    fusionConfig.GeoReference = MapOrigin;

                MapMessage = RoadNetwork.ToLogMessage(Path.GetFileName(mapPath));
                Trace.WriteLine($"map={mapPath}: {MapMessage.Nodes.Count} uzlu, {MapMessage.Edges.Count} hran.");
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"map: nacteni mapy selhalo -> beh bez mapy. {ex}");
                RoadNetwork = null;
                MapOrigin = null;
                MapMessage = null;
            }

            LoadVisionMapIfSpecified();
        }

        /// <summary>
        /// Nacte silnicni sit z parametru <c>visionmap=&lt;cesta.osm&gt;</c> do
        /// <see cref="VisionRoadNetwork"/> - mapu, ze ktere renderuji virtualni kamery (misto
        /// navigacni <c>map=</c>). Bez parametru se nedeje nic a kamery renderuji z <c>map=</c>.
        ///
        /// <para><b>Nesaha na pocatek lokalni ENU roviny.</b> Ten dal urcuje jen <c>visionmap=</c>
        /// nezavisla mapa z <c>map=</c> (nebo prvni GPS fix) - jinak by se lisil pocatek, ve kterem
        /// se pocita, od toho, ktery se zaznamena, a vsechna lokalni data by se ve View kreslila
        /// posunuta. Dusledek: <c>visionmap=</c> bez <c>map=</c> virtualni HW nerozjede (nema
        /// pocatek); to je zamer, protoze rozdil obou map je prave to, co se meri.</para>
        ///
        /// <para>Chyba nacteni nesmi shodit start - jen se zapise do ladeni a kamery renderuji
        /// z navigacni mapy. Viz doc/virtual-hw.md.</para>
        /// </summary>
        private void LoadVisionMapIfSpecified()
        {
            string path = ParamRegistry.VisionMap.Value;
            if (string.IsNullOrWhiteSpace(path))
                return;
            if (!File.Exists(path))
            {
                Trace.WriteLine($"visionmap={path} neexistuje -> kamery renderuji z map=.");
                return;
            }

            try
            {
                var network = ReadNetwork(path);
                if (BuildOriginFromMap(network) == null)
                {
                    Trace.WriteLine("visionmap: sit neobsahuje zadne uzly -> kamery renderuji z map=.");
                    return;
                }

                VisionRoadNetwork = network;
                VisionMapMessage = network.ToLogMessage(Path.GetFileName(path));
                Trace.WriteLine($"visionmap={path}: {VisionMapMessage.Nodes.Count} uzlu, "
                                + $"{VisionMapMessage.Edges.Count} hran - kamery renderuji z TETO mapy.");
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"visionmap: nacteni selhalo -> kamery renderuji z map=. {ex}");
                VisionRoadNetwork = null;
                VisionMapMessage = null;
            }
        }

        /// <summary>
        /// Precte <c>.osm</c> a sestavi sit profilem ROBOTA. Vychozi sirka cesty (pro cesty bez tagu
        /// <c>width</c>) je z parametru <c>roadwidth=</c> - tatáž pro navigacni i vizualni mapu, aby
        /// se obe mapy lisily jen tim, cim se lisi jejich soubory.
        ///
        /// <para>Do 1. 9. 2026 se tu pouzival <c>TravelProfile.Pedestrian()</c>, ktery tise zahazoval
        /// cyklostezky a naopak pripoustel schody - viz <see cref="TravelProfile.Robot"/>.</para>
        /// </summary>
        private static RoadNetwork ReadNetwork(string path)
        {
            double defaultWidth = ParamRegistry.RoadWidth.Value;
            using (var fs = File.OpenRead(path))
            {
                var data = OsmXmlReader.Read(fs);
                var profile = TravelProfile.Robot();
                // Ostrovy site pryc (mapprune=, vychozi true): 19. 9. 2026 GPS posadila robota na
                // namesti spojene se siti jen schody, poza se prichytila na jeho hranu a mise
                // zamitala kazdy cil "nevede trasa". Viz NetworkIslands a doc/robotour-mission.md.
                if (ParamRegistry.MapPrune.Value)
                {
                    data = NetworkIslands.Prune(data, profile, out var ostrovy);
                    Trace.WriteLine($"Mapa {Path.GetFileName(path)}: {NetworkIslands.Describe(ostrovy)}");
                }
                return GraphBuilder.BuildNetwork(data, profile, defaultWidth);
            }
        }

        /// <summary>
        /// Vysvetli, proc se nepovedlo zalozit virtualni HW - aby hlaska mirila na skutecnou pricinu
        /// (chybejici/nenalezena <c>map=</c> vs. <c>visionmap=</c> bez <c>map=</c>) a ne obecne
        /// "mapa neni k dispozici". Viz doc/virtual-hw.md.
        /// </summary>
        private string DescribeMissingMapReason(FusionConfig fusionConfig)
        {
            string mapPath = ParamRegistry.Map.Value;
            string visionPath = ParamRegistry.VisionMap.Value;

            if (CameraRoadNetwork == null)
            {
                if (string.IsNullOrWhiteSpace(mapPath) && string.IsNullOrWhiteSpace(visionPath))
                    return "neni zadana zadna mapa (parametr map=)";
                return $"zadnou mapu se nepovedlo nacist (map={mapPath ?? "<nezadano>"}, "
                       + $"visionmap={visionPath ?? "<nezadano>"}) - viz radky 'map:' / 'visionmap:' vyse. "
                       + "Pozor na relativni cesty: resi se proti pracovnimu adresari, ne proti repozitari";
            }

            if (fusionConfig.GeoReference == null)
            {
                if (VisionRoadNetwork != null && RoadNetwork == null)
                    return "je zadana jen visionmap=, ta ale zamerne nezaklada pocatek lokalni ENU "
                           + "roviny - doplnit map= (navigacni mapu)";
                return "neni pocatek lokalni ENU roviny (mapa se nenactla a neni ani GPS fix)";
            }

            return "mapa neni k dispozici (parametr map=)";
        }

        /// <summary>
        /// Kdyz je zadano <c>virtualhw=true</c>, vymeni kamery za simulovane renderovane z mapy
        /// nactene v <see cref="LoadMapIfSpecified"/> - konkretne z <see cref="CameraRoadNetwork"/>,
        /// tedy z <c>visionmap=</c>, kdyz je zadana, jinak z <c>map=</c>. Bez mapy nebo pri chybe zustava realny HW
        /// (jen zaznam do ladeni) - simulace nesmi shodit start aplikace. Viz doc/virtual-hw.md.
        /// </summary>
        private void TryEnableVirtualHW(ARBotHW hw, AsyncFusionEngine engine, FusionConfig fusionConfig,
                                        (double X, double Y, double Theta)? startPose)
        {
            if (RequestedHwMode != HwMode.Virtual) return;

            if (CameraRoadNetwork == null || fusionConfig.GeoReference == null)
            {
                // Zamerne NE fallback na realny HW: pri zadosti o simulaci se nesmi necekane
                // rozjet skutecne kamery. Zustane HwMode.None (nic).
                //
                // Hlaska musi rict, CO presne chybi. Puvodni "mapa neni k dispozici (parametr map=)"
                // svadela na spatnou stopu ve dvou castych pripadech: (a) cesta v map= neexistuje
                // (typicky preklep nebo relativni cesta - ta se resi proti pracovnimu adresari, ne
                // proti repu), (b) zadana je jen visionmap=, ktera zamerne pocatek roviny nezaklada.
                Trace.WriteLine("virtualni HW: " + DescribeMissingMapReason(fusionConfig) + " -> zadny HW.");
                return;
            }

            // Umela chyba pozy z prikazove radky (poseerror=vpred,vlevo[,stupne]) - kvuli
            // reprodukovatelnemu bezobsluznemu mereni korelace. V UI ji lze menit za behu
            // nastrojem nad virtualni kamerou. Viz doc/virtual-hw.md.
            string poseError = ParamRegistry.PoseError.Value;
            if (!string.IsNullOrWhiteSpace(poseError))
            {
                if (VirtualPoseError.TryParse(poseError, out var parsed))
                {
                    hw.VirtualPoseError.CopyFrom(parsed);
                    Trace.WriteLine($"poseerror={poseError}: vpred {parsed.ForwardM:F3} m, "
                                    + $"vlevo {parsed.LeftM:F3} m, kurz {parsed.HeadingRad * 180.0 / Math.PI:F2} deg.");
                }
                else
                {
                    Trace.WriteLine($"poseerror={poseError} se neda rozebrat -> bez umele chyby.");
                }
            }

            ApplySensorErrorParams(hw);
            ApplySceneParams(hw);

            try
            {
                // Simulovany robot stoji TAM, kde si mysli fuze - obojí z tehoz zdroje.
                var start = startPose ?? (0.0, 0.0, 0.0);

                hw.SetVirtualHW(new VirtualHWOptions
                {
                    // Kamery renderuji z visionmap=, kdyz je zadana - tedy z JINE mapy, nez podle
                    // ktere se robot naviguje a se kterou koreluje occupancy grid. Viz
                    // doc/virtual-hw.md a VisionRoadNetwork.
                    Network = CameraRoadNetwork,
                    Origin = fusionConfig.GeoReference,
                    // Sem se vlepuje umela chyba pozy: kamera renderuje z pozy POSUNUTE proti te,
                    // kterou se ukotvuje occupancy grid, takze korelace s mapou dostane znamou
                    // nenulovou odpoved. Bez nastaveni chyby vraci Apply tentyz stav (zadna rezie).
                    // Viz doc/virtual-hw.md a doc/map-correlation-localization.md.
                    PoseAt = BuildCameraPose(hw, engine),
                    StartX = start.X,
                    StartY = start.Y,
                    StartTheta = start.Theta,
                });
            }
            catch (Exception ex)
            {
                Trace.WriteLine($"virtualhw: zapnuti simulovaneho HW selhalo -> zustava realny HW. {ex}");
            }
        }

        /// <summary>
        /// Chyby a sum simulovanych senzoru z prikazove radky - <c>wheelslip=vlevo,vpravo</c>
        /// (prokluz kol, 1 = ideal), <c>imubias=kurzDeg,gyroDegZaSekundu</c>,
        /// <c>imunoise=kurzDeg,gyroDegZaSekundu</c> a <c>gpsnoise=polohaM,rychlostMps</c>.
        ///
        /// <para><b>Proc to existuje.</b> Bily sum GPS a IMU ma nulovou stredni hodnotu, takze
        /// chyba odhadu jen kolisa a nikam neroste. Prokluz kol a bias gyra jsou systematicke -
        /// vyrobi <b>rostouci</b> chybu polohy a kurzu, tedy prave ten pripad, ktery ma hranova
        /// lokalizace lecit. Bez nich se chyba musela vnucovat rucne (<c>poseerror=</c>), coz je
        /// znama odpoved, ne skutecna uloha. Viz doc/virtual-hw.md.</para>
        ///
        /// <para>Nesmysl se ignoruje s hlaskou - vadny parametr nesmi shodit start aplikace
        /// (stejna zasada jako u <c>map=</c>, <c>start=</c> a <c>poseerror=</c>).</para>
        /// </summary>
        /// <summary>
        /// Vzhled a sum simulovane SCENY z prikazove radky — <c>depthnoise=</c> [m] (sum hloubky),
        /// <c>grassrough=</c> [m] (drsnost travy) a <c>grassheight=</c> [m] (vyska travy nad
        /// vozovkou). Nula kazdou slozku vypina.
        ///
        /// <para><b>Nacpak to je.</b> Hranice cesty se do metru prepocitavaji zpetnou projekci pres
        /// <b>merenou hloubku</b>, zatimco semanticky kanal occupancy gridu se promita dopredu na
        /// <b>rovinu zeme</b>. To jsou dve rozdilne geometrie a jejich rozdil je hlavni pricina toho,
        /// ze se nakreslene hranice s hranici v lokalni mape nekryjí. S <c>depthnoise=0</c>,
        /// <c>grassrough=0</c> <b>a <c>grassheight=0</c></b> je scena dokonala rovina, oba smery
        /// splynou a zbyva jen casovani pozy — takze se ta pricina da izolovat a zmerit.
        /// Viz doc/virtual-hw.md.</para>
        ///
        /// <para><b>Pozor:</b> vypnout hloubku uplne nejde — plánovac by nemel po cem jet. <c>Free</c>
        /// vyzaduje OBA kanaly pod prahem, takze bez geometrie by zadna bunka nebyla sjizdna. Proto
        /// se hloubka nevyrazuje, jen se z ni dela ideálni rovina. Viz
        /// doc/occupancy-and-local-planning.md.</para>
        ///
        /// <para>Nesmysl se ignoruje s hlaskou (stejna zasada jako u <c>wheelslip=</c>).</para>
        /// </summary>
        private static void ApplySceneParams(ARBotHW hw)
        {
            var scene = hw.VirtualScene;

            // Defaulty parametru jsou hodnoty ze SyntheticSceneOptions, takze staci prepsat zadane;
            // nezapornost hlida registr (ParamParsers.Nezaporne) uz pri startu.
            if (ParamRegistry.DepthNoise.IsSet) scene.DepthNoiseM = ParamRegistry.DepthNoise.Value;
            if (ParamRegistry.GrassRough.IsSet) scene.GrassRoughnessM = ParamRegistry.GrassRough.Value;
            if (ParamRegistry.GrassHeight.IsSet) scene.GrassHeightM = ParamRegistry.GrassHeight.Value;

            // Vyska travy patri do podminky taky: pri vyvysene trave NENI zpetna projekce hranic
            // exaktni, protoze hranicni pixel muze trefit svislou stenu travy misto okraje vozovky.
            // Do 24. 8. 2026 se pocitala jen z sumu a drsnosti, takze hlaska tvrdila "dokonala
            // rovina" i pri metr vysoke trave.
            if (scene.DepthNoiseM <= 0 && scene.GrassRoughnessM <= 0 && scene.GrassHeightM <= 0)
                Trace.WriteLine("Scena je dokonala rovina (depthnoise=0, grassrough=0, grassheight=0): "
                                + "zpetna projekce hranic je exaktni, takze hranice maji sednout "
                                + "na hranici v lokalni mape.");
            else if (scene.DepthNoiseM <= 0 && scene.GrassRoughnessM <= 0)
                Trace.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "Scena ma rovnou vozovku, ale trava je vyvysena (grassheight={0} m): zpetna "
                    + "projekce hranic NENI exaktni - hranicni pixel muze trefit stenu travy.",
                    scene.GrassHeightM));
        }

        private static void ApplySensorErrorParams(ARBotHW hw)
        {
            var sensors = hw.VirtualSensors;

            string slip = ParamRegistry.WheelSlip.Value;
            if (!string.IsNullOrWhiteSpace(slip))
            {
                if (TryParsePair(slip, out double left, out double right) && left > 0 && right > 0)
                {
                    sensors.LeftWheelSlip = left;
                    sensors.RightWheelSlip = right;
                    Trace.WriteLine($"wheelslip={slip}: prokluz kol vlevo {left:F4}, vpravo {right:F4} "
                                    + "(1 = ideal; odometrie hlasi nominal, robot jede jinak).");
                }
                else
                {
                    Trace.WriteLine($"wheelslip={slip} se neda rozebrat (cekam dve kladna cisla "
                                    + "'vlevo,vpravo') -> bez prokluzu.");
                }
            }

            // Sum senzoru z prikazove radky. Duvod: sum urcuje, jak SILNE dane merenie ve fuzi je,
            // takze bez nej nejde bezobsluzne zmerit, ktere merenie ktere prehlasuje. Konkretne
            // sigma kurzu z IMU rozhoduje o tom, jestli ma korekce kurzu z koridoru vubec sanci -
            // viz doc/virtual-hw.md, „Kurz: proc ho koridor neopravi".
            string imuNoise = ParamRegistry.ImuNoise.Value;
            if (!string.IsNullOrWhiteSpace(imuNoise))
            {
                if (TryParsePair(imuNoise, out double headDeg, out double gyroDeg)
                    && headDeg >= 0 && gyroDeg >= 0)
                {
                    sensors.ImuHeadingNoiseRad = Conversions.Deg2Rad(headDeg);
                    sensors.ImuGyroNoiseRad = Conversions.Deg2Rad(gyroDeg);
                    Trace.WriteLine($"imunoise={imuNoise}: sigma kurzu {headDeg:F2} deg, "
                                    + $"sigma gyra {gyroDeg:F3} deg/s.");
                }
                else
                {
                    Trace.WriteLine($"imunoise={imuNoise} se neda rozebrat (cekam dve nezaporna cisla "
                                    + "'kurzDeg,gyroDegZaS') -> vychozi sum.");
                }
            }

            string gpsNoise = ParamRegistry.GpsNoise.Value;
            if (!string.IsNullOrWhiteSpace(gpsNoise))
            {
                if (TryParsePair(gpsNoise, out double posM, out double speedMps)
                    && posM >= 0 && speedMps >= 0)
                {
                    sensors.GpsPositionNoiseM = posM;
                    sensors.GpsSpeedNoiseMps = speedMps;
                    Trace.WriteLine($"gpsnoise={gpsNoise}: sigma polohy {posM:F2} m, "
                                    + $"sigma rychlosti {speedMps:F3} m/s.");
                }
                else
                {
                    Trace.WriteLine($"gpsnoise={gpsNoise} se neda rozebrat (cekam dve nezaporna cisla "
                                    + "'polohaM,rychlostMps') -> vychozi sum.");
                }
            }

            string bias = ParamRegistry.ImuBias.Value;
            if (!string.IsNullOrWhiteSpace(bias))
            {
                if (TryParsePair(bias, out double headingDeg, out double gyroDegPerSec))
                {
                    sensors.ImuHeadingBiasRad = Conversions.Deg2Rad(headingDeg);
                    sensors.ImuGyroBiasRadPerSec = Conversions.Deg2Rad(gyroDegPerSec);
                    Trace.WriteLine($"imubias={bias}: kurz {headingDeg:F3} deg, gyro "
                                    + $"{gyroDegPerSec:F4} deg/s (systematicka chyba, neprumeruje se pryc).");
                }
                else
                {
                    Trace.WriteLine($"imubias={bias} se neda rozebrat (cekam 'kurzDeg,gyroDegZaS') -> bez biasu.");
                }
            }

            hw.ApplyVirtualSensorOptions();
        }

        /// <summary>Rozebere dvojici cisel oddelenou carkou; vzdy invariantni kultura, aby tentyz
        /// prikazovy radek delal totez na ceskem i anglickem stroji.</summary>
        private static bool TryParsePair(string text, out double a, out double b)
        {
            // Implementaci drzi ARBot.Common.Configuration.ParamParsers, protoze TYZ kod pouziva
            // registr pri validaci (panel i start aplikace). Kdyby to byla dve mista, mohl by
            // panel prijmout hodnotu, kterou runtime zahodi. Viz doc/configuration.md.
            return ARBot.Common.Configuration.ParamParsers.TryPair(text, out a, out b);
        }

        /// <summary>
        /// Z ktere pozy renderuji virtualni kamery — parametr <c>camerapose=</c>.
        ///
        /// <para><b>`fusion` (vychozi, dosavadni chovani):</b> kamera renderuje z <b>odhadu</b>
        /// fuze. Ma to jeden zasadni dusledek: <b>chyba odhadu je pro kameru neviditelna</b> —
        /// posun odhadu posune i obraz, takze korelace i koridor hlasi tentyz nesouhlas nezavisle
        /// na tom, kde filtr je. Konvergenci korekci proto v tomhle rezimu <b>nelze zmerit</b>
        /// (viz doc/map-correlation-localization.md, „Co virtualni HW ukazat NEMUZE") a chybu je
        /// nutne vnucovat do pozorovani (<c>poseerror=</c>, <c>visionmap=</c>).</para>
        ///
        /// <para><b>`truth`:</b> kamera renderuje ze <b>ground truth</b>
        /// (<see cref="ARBot.Common.Simulation.SimulatedRobot"/>), tedy tak, jak to dela realna
        /// kamera — je prisroubovana k robotu, ne k odhadu. Chyba odhadu se tim stane
        /// <b>meritelnou</b>: GPS sum a drift odometrie vyrobi skutecnou chybu lokalizace, kterou
        /// ma koridor odstranit, a da se merit, jestli klesa.</para>
        ///
        /// <para><b>Vychozi je <c>truth</c></b> (od 22. 8. 2026). Puvodne to byl <c>fusion</c>, aby
        /// se nezmenil vyznam drivejsich experimentu, jenze tim byl vychozi rezim simulace ten,
        /// ve kterem lokalizaci <b>nelze zmerit</b> - kamera prisroubovana k odhadu je fyzikalni
        /// nesmysl a chybu odhadu strukturalne skryva. Merit se ma ve vychozim stavu; kdo chce
        /// stare chovani, zada <c>camerapose=fusion</c>.</para>
        /// </summary>
        private static Func<DateTime, ARBot.Common.Fusion.RobotState> BuildCameraPose(
            ARBotHW hw, ARBot.Common.Fusion.AsyncFusionEngine engine)
        {
            string mode = ParamRegistry.CameraPose.Value;
            if (string.Equals(mode, "truth", StringComparison.OrdinalIgnoreCase))
            {
                Trace.WriteLine("camerapose=truth: virtualni kamery renderuji z ground truth "
                                + "(SimulatedRobot), takze chyba odhadu je pro ne viditelna.");
                return t =>
                {
                    var r = hw.SimulatedRobot;
                    if (r == null) return null;
                    r.Read(out double x, out double y, out double theta, out _, out _, out _, out _);
                    return hw.VirtualPoseError.Apply(
                        new ARBot.Common.Fusion.RobotState { X = x, Y = y, Theta = theta, TimeStamp = t });
                };
            }

            if (!string.Equals(mode, "fusion", StringComparison.OrdinalIgnoreCase))
                Trace.WriteLine($"camerapose={mode}: necekana hodnota (ocekavam fusion|truth) "
                                + "-> pouzivam fusion.");
            return t => hw.VirtualPoseError.Apply(engine.GetStateAt(t));
        }

        /// <summary>
        /// Cil jizdy z prikazove radky - <c>goal=lat,lon</c> (stupne, protejsek k
        /// <c>start=lat,lon[,kurzDeg]</c>).
        ///
        /// <para><b>Proc to existuje.</b> Cil se dosud dal zadat <b>jen mysi</b> (Ctrl + klik ve
        /// World pohledu), takze bezobsluzny self-test spustil Run, ale robot **stal** - regulator
        /// zustal <c>null</c>, coz je bezpecny stav "nevim kam". Kazde mereni za jizdy proto
        /// vyzadovalo cloveka u mysi a nedalo se reprodukovat. Nalezeno 22. 8. 2026 pri rozboru
        /// kurzu: vsechny dosavadni A/B behy mely ujetou drahu 0,00 m, takze prokluz kol nemel jak
        /// se projevit. Viz doc/virtual-hw.md.</para>
        ///
        /// <para><b>Kam cil jde.</b> Stejnou cestou jako klik v mape (odberatel v UI, ktery
        /// otevira world pohled): kdyz bezi globalni navigace, dostane ji ona
        /// jako LLA a krmi lokalni vrstvu mrkvi po trase; bez mapy se preda primo lokalnimu
        /// planovaci v lokalni ENU rovine. Nesmysl se ignoruje s hlaskou - vadny parametr nesmi
        /// shodit start aplikace (stejna zasada jako u <c>map=</c> a <c>start=</c>).</para>
        /// </summary>
        /// <summary>
        /// Prenese parametry kvality GPS (<c>gpsminsat=</c>, <c>gpsmaxdop=</c>, <c>gpsdopsigma=</c>)
        /// do <see cref="FusionConfig"/>. Bez zadani plati hodnoty z kodu.
        ///
        /// <para><b>Nacpak to je:</b> do 6. 9. 2026 brala fuze kazdy fix, u ktereho
        /// <c>GPSState.IsFixed</c> rekl "ano", a vzdy s tutez sigmou - pocet druzic a DOP
        /// <c>GPSState</c> nese, ale nikdo se na ne nedival. Na robotu se to projevilo tak, ze
        /// odhad polohy ujel ~570 m jednim smerem, zatimco robot stal.
        /// Viz doc/ekf-fusion.md a doc/configuration.md.</para>
        /// </summary>
        private static void ApplyGpsQualityParams(FusionConfig cfg)
        {
            if (ParamRegistry.GpsMinSat.IsSet)
            {
                cfg.GpsMinSatellites = (int)Math.Round(ParamRegistry.GpsMinSat.Value);
                Trace.WriteLine($"gpsminsat={cfg.GpsMinSatellites}: fix s mensim poctem druzic se do fuze nepustí"
                                + (cfg.GpsMinSatellites <= 0 ? " (0 = kontrola vypnuta)." : "."));
            }

            if (ParamRegistry.GpsMaxDop.IsSet)
            {
                cfg.GpsMaxDop = ParamRegistry.GpsMaxDop.Value;
                Trace.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "gpsmaxdop={0:F1}: fix s vyssim DOP se do fuze nepustí{1}",
                    cfg.GpsMaxDop, cfg.GpsMaxDop <= 0 ? " (0 = kontrola vypnuta)." : "."));
            }

            if (ParamRegistry.GpsPosStd.IsSet)
            {
                cfg.GpsPosStd = ParamRegistry.GpsPosStd.Value;
                Trace.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "gpsposstd={0:F1} m: sigma polohy z GPS na jeden fix (dal se nasobi DOP).",
                    cfg.GpsPosStd));
            }

            if (ParamRegistry.GpsPosStdMoving.IsSet)
            {
                cfg.GpsPosStdMoving = ParamRegistry.GpsPosStdMoving.Value;
                Trace.WriteLine(cfg.GpsPosStdMoving > 0
                    ? string.Format(CultureInfo.InvariantCulture,
                        "gpsposstdmoving={0:F1} m: sigma polohy z GPS za jizdy (ve stani gpsposstd={1:F1} m).",
                        cfg.GpsPosStdMoving, cfg.GpsPosStd)
                    : "gpsposstdmoving=0: sigma polohy z GPS stejna za jizdy i ve stani (gpsposstd).");
            }

            if (ParamRegistry.GpsDopSigma.IsSet)
            {
                cfg.GpsScaleStdByDop = ParamRegistry.GpsDopSigma.Value;
                Trace.WriteLine($"gpsdopsigma={cfg.GpsScaleStdByDop}: sigma polohy z GPS "
                                + (cfg.GpsScaleStdByDop ? "se nasobi DOP." : "je konstantni bez ohledu na DOP."));
            }
        }

        /// <summary>
        /// Prenese parametry kurzu z kompasu: <c>imuheadingstd=</c> (podlaha sigmy, ve STUPNICH)
        /// do <see cref="FusionConfig.CompassHeadingStdFloor"/> (v RADIANECH) a
        /// <c>imuheadinghz=</c> (kadence) do
        /// <see cref="FusionConfig.CompassHeadingMinPeriodSec"/> (v SEKUNDACH).
        ///
        /// <para><b>Nacpak to je:</b> do 12. 9. 2026 brala fuze jako sigmu mereni
        /// <c>IMU/heading</c> primo <c>YprU</c> ze senzoru, tedy <b>0,06 stupne</b> — zatimco
        /// skutecna chyba kurzu proti GPS je <b>3-5 stupnu</b>. Filtr proto kurz z kompasu
        /// nevazil, ale prebiral, a jeho chyba sla 1:1 do mapy i do mrkve.
        /// Viz doc/ekf-fusion.md, doc/imu-and-frames.md a doc/configuration.md.</para>
        ///
        /// <para>⚠️ Prevod stupne -&gt; radiany je <b>tady</b>, na okraji: konfigurace fuze je
        /// uvnitr cela v radianech (pravidlo projektu). Rozsah hlida
        /// <c>ParamParsers.ImuHeadingStd</c>.</para>
        /// </summary>
        private static void ApplyImuHeadingParams(FusionConfig cfg)
        {
            if (ParamRegistry.ImuHeadingStd.IsSet)
            {
                cfg.CompassHeadingStdFloor = Conversions.Deg2Rad(ParamRegistry.ImuHeadingStd.Value);
                Trace.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "imuheadingstd={0:F1} deg: podlaha sigmy kurzu z kompasu{1}",
                    ParamRegistry.ImuHeadingStd.Value,
                    cfg.CompassHeadingStdFloor > 0
                        ? " (sklada se kvadraticky s YprU ze senzoru)."
                        : " VYPNUTA - bere se holy YprU, tedy ~0,06 deg proti skutecne chybe 3-5 deg."));
            }

            if (ParamRegistry.ImuHeadingHz.IsSet)
            {
                double hz = ParamRegistry.ImuHeadingHz.Value;
                cfg.CompassHeadingMinPeriodSec = hz > 0 ? 1.0 / hz : 0.0;
                Trace.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    hz > 0
                        ? "imuheadinghz={0:F2}: absolutni kurz z kompasu jde do fuze nejvys jednou"
                          + " za {1:F2} s (gyro se NESKRTI a bezi dal v plne kadenci)."
                        : "imuheadinghz=0: skrceni kurzu z kompasu VYPNUTE - kazdy vzorek, tedy"
                          + " stare chovani, pri kterem si filtr informaci z biasu nascita stokrat.",
                    hz, cfg.CompassHeadingMinPeriodSec));
            }
        }

        /// <summary>
        /// Prenese <c>odoratestd=</c> (sigma uhlove rychlosti z kol) do
        /// <see cref="FusionConfig.OdoRateStd"/>. Vychozi 0,3 je primo v <see cref="FusionConfig"/>;
        /// do 11. 10. 2026 bylo 0,10 a kola nesla 24 % integralu ω (doc/ekf-fusion.md,
        /// lok-fuze-rucni-otoceni).
        /// </summary>
        private static void ApplyOdoRateParam(FusionConfig cfg)
        {
            if (!ParamRegistry.OdoRateStd.IsSet) return;
            cfg.OdoRateStd = ParamRegistry.OdoRateStd.Value;
            Trace.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "odoratestd={0:F2} rad/s: sigma uhlove rychlosti z kol do fuze{1}", cfg.OdoRateStd,
                cfg.OdoRateStd <= FusionConfig.OdoRateStdLegacy
                    ? " - kola tim nesou aspon 24 % integralu omega (stare chovani)."
                    : "."));
        }

        /// <summary>
        /// Prenese <c>ekfgyrobias=</c>, <c>ekfstill=</c> a <c>ekfcompassbias=</c> (chybove stavy
        /// senzoru ve fuzi, faze 1 a 2 doc/plan-ekf-chyby-senzoru.md) do <see cref="FusionConfig"/>. Musi byt PRED vytvorenim
        /// <see cref="EKFModel"/> — rozlozeni stavu se spocte pri jeho vytvoreni.
        /// </summary>
        private static void ApplyErrorStateParams(FusionConfig cfg)
        {
            cfg.GyroBiasState = ParamRegistry.EkfGyroBias.Value;
            cfg.StillRateStd = ParamRegistry.EkfStill.Value ? FusionConfig.StillRateStdDefault : 0;
            cfg.CompassBiasState = ParamRegistry.EkfCompassBias.Value;
            cfg.CompassBiasAlarmDrop = ParamRegistry.EkfCompassAlarmDrop.Value;
            // Faze 5 (ekftilt, imuheadingsrc, imufieldoffset, imufieldbref): totez mapovani jako
            // prehravani zaznamu (TiltParams), aby se A/B a runtime nerozesly.
            var faze5 = new Param[] { ParamRegistry.EkfTilt, ParamRegistry.ImuHeadingSrc,
                                      ParamRegistry.ImuFieldOffset, ParamRegistry.ImuFieldBRef };
            TiltParams.Apply(cfg, k => Array.Find(faze5, p => p.Name == k)?.Raw);
            if (cfg.TiltState || cfg.CompassHeadingSource != ImuHeadingSource.Vn)
                Trace.WriteLine(TiltParams.Describe(cfg));
            if (cfg.GyroBiasState || cfg.StillRateStd > 0 || cfg.CompassBiasState)
                Trace.WriteLine(string.Format(CultureInfo.InvariantCulture,
                    "Fuze: bias gyra jako stav {0}, detekce klidu {1}, bias kompasu jako stav {2}.",
                    cfg.GyroBiasState ? "ANO" : "ne",
                    cfg.StillRateStd > 0 ? $"ANO (Odo/still, sigma {cfg.StillRateStd:G3} rad/s)" : "ne",
                    cfg.CompassBiasState
                        ? $"ANO (Gauss-Markov {Conversions.Rad2Deg(cfg.CompassBiasSteadyStd):F1} deg / {cfg.CompassBiasTauSec:F0} s, ve stani zmrazeny; "
                          + (cfg.CompassBiasAlarmDrop
                              ? "pojistka ANO - pri alarmu biasu kompas do fuze nejde)"
                              : "pojistka VYPNUTA (ekfcompassalarmdrop=false) - alarm jen hlasi)")
                        : "ne"));
        }

        private void ApplyGoalParam(GeoReference origin)
        {
            string goal = ParamRegistry.Goal.Value;
            if (string.IsNullOrWhiteSpace(goal)) return;

            if (!TryParsePair(goal, out double lat, out double lon))
            {
                Trace.WriteLine($"goal={goal} se neda rozebrat (cekam 'lat,lon' ve stupnich) -> bez cile.");
                return;
            }

            var target = LLA.FromDegrees(lat, lon);

            if (GlobalNavigator != null)
            {
                GlobalNavigator.SetGoal(target);
                Trace.WriteLine($"goal={goal}: cil predan globalni navigaci (trasa po siti).");
                return;
            }

            if (origin == null)
            {
                Trace.WriteLine($"goal={goal}: neni pocatek lokalni ENU roviny (chybi map= i GPS fix) "
                                + "-> bez cile.");
                return;
            }

            if (Navigator == null)
            {
                Trace.WriteLine($"goal={goal}: neni lokalni navigator -> bez cile.");
                return;
            }

            // Bez mapy neni po cem trasovat - cil jde primo lokalnimu planovaci, stejne jako klik
            // v mape pri nenactene siti. Za horizontem occupancy gridu to nikam nedojede.
            var p = origin.ToLocal(target);
            Navigator.SetGoal(p.X, p.Y);
            Trace.WriteLine($"goal={goal}: bez mapy -> cil primo lokalnimu planovaci "
                            + $"({p.X:F1}, {p.Y:F1}) m od pocatku roviny.");
        }

        /// <summary>
        /// Urci pocatecni pozu simulovaneho robota v lokalni ENU rovine.
        /// <para>Parametr <c>start=lat,lon[,kurzDeg]</c> ma prednost. Bez nej se robot prichyti na
        /// nejblizsi hranu site od pocatku roviny a natoci se podel ni - vzdy tedy stoji na ceste
        /// a kamera hned neco vidi. Viz doc/virtual-hw.md.</para>
        /// </summary>
        private bool TryResolveStartPose(GeoReference origin, bool allowSnapToRoad,
                                         out double x, out double y, out double theta)
        {
            x = 0; y = 0; theta = 0;
            if (origin == null) return false;

            LLA where = null;
            double? explicitHeading = null;

            var start = ParamRegistry.Start.Value;

            // start=gps: polohu urci az prvni pouzitelny fix (DefaultMeasurementMapper zavola
            // InitializePosition). Je to vyslovna volba tehoz, co se jinak deje jako fallback -
            // navic tim vypina hadani polohy z mapy. V simulaci nema smysl: virtualni GPS hlasi
            // polohu simulovaneho robota, ktery by musel odnekud startovat.
            if (string.Equals(start, "gps", StringComparison.OrdinalIgnoreCase))
            {
                if (!allowSnapToRoad)
                {
                    Trace.WriteLine("start=gps: pocatecni polohu urci prvni GPS fix.");
                    return false;
                }

                Trace.WriteLine("start=gps nema pri virtualhw smysl (virtualni GPS mari simulovaneho "
                                + "robota) -> pouzivam prichyceni na nejblizsi cestu.");
                start = null;
            }

            if (!string.IsNullOrWhiteSpace(start))
            {
                // Rozbor drzi ParamParsers - tentyz kod validuje hodnotu uz pri startu, takze sem
                // vadny tvar normalne vubec nedojde. Vetev se zachovava pro jistotu (a pro beh
                // s hodnotou zadanou jinudy nez pres ParamStore). Viz doc/configuration.md.
                if (ARBot.Common.Configuration.ParamParsers.TryLatLonHeading(
                        start, out double lat, out double lon, out double? hdgDeg))
                {
                    where = LLA.FromDegrees(lat, lon);
                    if (hdgDeg.HasValue)
                        explicitHeading = Conversions.Deg2Rad(hdgDeg.Value);
                }
                else
                {
                    Trace.WriteLine($"start={start}: necekany format (ocekavam lat,lon[,kurz]) -> ignoruji.");
                }
            }

            // Bez zadani ma smysl hadat polohu jen v simulaci (na realnem HW robot nestoji tam,
            // kde je stred mapy) - jinak zustane inicializace na prvnim GPS fixu.
            if (where == null)
            {
                if (!allowSnapToRoad || RoadNetwork == null) return false;
                where = origin.Origin;
            }

            var local = origin.ToLocal(where);
            x = local.X;
            y = local.Y;

            // Prichyceni na sit: poloha na ose cesty a kurz podel ni. Zadany kurz ma prednost,
            // prichyceni pak jen srovna polohu na cestu.
            LLA proj = null;
            var edge = RoadNetwork?.NearestEdge(where, out _, out proj, out _);
            if (edge != null && proj != null)
            {
                var snapped = origin.ToLocal(proj);
                x = snapped.X;
                y = snapped.Y;

                var a = origin.ToLocal(edge.From.Location);
                var b = origin.ToLocal(edge.To.Location);
                theta = Math.Atan2(b.Y - a.Y, b.X - a.X);
            }

            if (explicitHeading.HasValue)
                theta = explicitHeading.Value;

            return true;
        }

        /// <summary>Nejistota zadane pocatecni polohy [m] - "vim, kam jsem robota postavil".</summary>
        private const double StartPositionStd = 1.0;

        /// <summary>Nejistota zadaneho pocatecniho kurzu [rad] (~6 stupnu).</summary>
        private const double StartHeadingStd = 0.1;

        /// <summary>
        /// Zna-li se pocatecni poza, vlozi ji rovnou do EKF (<see cref="AsyncFusionEngine.InitializePosition"/>)
        /// misto cekani na prvni GPS fix. Plati <b>i pro realny HW</b> - kdyz vim, kam jsem robota
        /// postavil, nema smysl to filtru tajit; nasledna merenia polohu jen koriguji.
        /// <para>V simulaci ma jeste jeden efekt: kamera bere pozu z fuze, takze bez inicializace
        /// by nedodavala snimky az do prvniho fixu.</para>
        /// <para>Kurz se vklada jen bez biasu kompasu ve stavu; s <c>ekfcompassbias=true</c> ho
        /// prevezme kompas (viz komentar u volani <c>InitializeHeading</c>).</para>
        /// </summary>
        /// <returns>Poza, kterou dostane i simulovany robot; null = pocatek neni znam.</returns>
        private (double X, double Y, double Theta)? InitializeStartPose(
            AsyncFusionEngine engine, GeoReference origin, bool allowSnapToRoad)
        {
            if (!TryResolveStartPose(origin, allowSnapToRoad, out double x, out double y, out double theta))
                return null;

            var t = TimeBase.Now;
            engine.InitializePosition(x, y, StartPositionStd, t);

            // Kurz se INICIALIZUJE stejne jako poloha (od 19. 8. 2026; drive se jen posilal jako
            // merenie). Kdyz kurz znam, nema smysl ho filtru tajit a nechat ho k nemu dojit pres
            // merenie: pri P0 = I je sigma kurzu 1 rad, takze merenie o 170 deg vedle by po zapnuti
            // gatingu spadlo pod prah. A dokud kurz nekonvergoval, zapisoval LocalNavigator do
            // world-kotveneho occupancy gridu bunky se spatnym kurzem - prvni korelace s mapou pak
            // vysla s opacnym znamenkem. Viz doc/map-correlation-localization.md.
            //
            // VYJIMKA: s biasem kompasu ve stavu (ekfcompassbias=) se kurz NEINICIALIZUJE, necha se na
            // kompasu (rozhodnuti autora 24. 11. 2026, otazka O3 v doc/plan-ekf-chyby-senzoru.md).
            // Kompas meri theta + b_c, takze rozpor mezi startem a kompasem si filtr rozdeli podle
            // P_bb / (P_tt + P_bb): pri sigma 0,1 rad jde ve stani do b_c ~33 % rozporu, pri sigma
            // z P0 (1 rad) ~0,5 %. A kurz z hrany nesouvisi s tim, kam robot miri: z obou smeru
            // obousmerne cesty vyhraje NearestEdge ten, jehoz From lezi severneji (ProjectOntoSegment
            // bere meritko delky z cos sirky From, presna shoda vzdalenosti skoro nenastane), tedy
            // prakticky smer od severu k jihu. Robot otoceny na sever ho ma o ~180° vedle (~59°
            // falesneho biasu). Brana na IMU/heading ve vychozim stavu neni, takze kompas kurz
            // prevezme hned prvnim odectem; grid je od 5. 10. 2026 v odometricke soustave.
            // Cena: kdyz kompas neprijde vubec (porucha VN100), zahodi se i rucne zadany kurz
            // a kurz zustane neznamy (sigma 1 rad) do prvniho GPS kurzu.
            bool kurzDoFuze = engine.Model.Layout.CompassBias < 0;
            if (kurzDoFuze)
                engine.InitializeHeading(theta, StartHeadingStd, t);

            Trace.WriteLine($"start: X={x:F1} Y={y:F1} theta={Conversions.Rad2Deg(theta):F0} deg -> "
                + (kurzDoFuze ? "vlozeno do EKF."
                              : "do EKF jen poloha, kurz necham na kompasu (ekfcompassbias=true)."));
            return (x, y, theta);
        }

        /// <summary>
        /// Pocatek lokalni roviny ze stredu obalky uzlu mapy - aby lokalni souradnice zustaly male
        /// (equirectangular projekce je presna jen v okoli pocatku). Vraci null pro prazdnou sit.
        /// </summary>
        private static GeoReference BuildOriginFromMap(RoadNetwork network)
        {
            double minLat = double.MaxValue, maxLat = double.MinValue;
            double minLon = double.MaxValue, maxLon = double.MinValue;
            bool any = false;

            foreach (var e in network.Edges)
                foreach (var n in new[] { e.From, e.To })
                {
                    any = true;
                    if (n.Location.Latitude < minLat) minLat = n.Location.Latitude;
                    if (n.Location.Latitude > maxLat) maxLat = n.Location.Latitude;
                    if (n.Location.Longitude < minLon) minLon = n.Location.Longitude;
                    if (n.Location.Longitude > maxLon) maxLon = n.Location.Longitude;
                }

            if (!any) return null;

            return new GeoReference(new LLA((minLat + maxLat) / 2, (minLon + maxLon) / 2, 0));
        }

        /// <summary>
        /// Sestavi prevod barvy na pravdepodobnost sjizdnosti podle parametru <c>backproject=</c>:
        /// <c>hist</c> = zpetna projekce z histogramu barev (<see cref="BackProject"/>, vychozi),
        /// <c>nn</c> = semanticka segmentace neuronovou siti (<see cref="OnnxBackProject"/>).
        ///
        /// <para><b>Kazda kamera dostava vlastni instanci.</b> <c>Process</c> bezi synchronne na
        /// vlakne sve kamery a obe implementace drzi predalokovane buffery, takze jedna sdilena
        /// instance by si mezi kamerami prepisovala data.</para>
        ///
        /// <para><b>Chybejici nebo vadny model je chyba pri startu, ne tichy navrat k histogramu.</b>
        /// Stejny duvod jako u neznameho klice v profilu (viz doc/configuration.md): tichy fallback
        /// by znamenal, ze A/B mereni site by nenapozorovane merilo histogram.</para>
        /// </summary>
        /// <param name="cameraIndex">
        /// Poradi kamery. U NPU z nej plyne, ktere jadro dostane: RK3588 ma tri a kdyz by obe
        /// kamery jely na jednom, stoji si frontu. U ostatnich cest se nepouziva.
        /// </param>
        private static IBackProject BuildBackProject(int cameraIndex)
        {
            bool npu = ParamRegistry.BackProject.Is("npu");
            if (!npu && !ParamRegistry.BackProject.Is("nn"))
                return new BackProject(BackProject.RoadProbability);

            string path = npu ? ParamRegistry.NpuModel.Value : ParamRegistry.NnModel.Value;
            var channels = ParamRegistry.NnChannels.Is("bgr") ? NnChannelOrder.Bgr : NnChannelOrder.Rgb;
            // Jadra NPU jsou bitova maska 1/2/4; kamera 0 dostane prvni, kamera 1 druhe.
            int coreMask = npu ? 1 << (cameraIndex % 3) : 0;

            var nn = NnBackProject.Open(path, channels, coreMask: coreMask);
            Trace.WriteLine($"backproject={(npu ? "npu" : "nn")}: {System.IO.Path.GetFileName(path)}, vstup "
                            + $"{nn.InputWidth}x{nn.InputHeight}, vystup {nn.OutputWidth}x{nn.OutputHeight}"
                            + $"x{nn.OutputChannels}, kanaly {channels}"
                            + (npu ? $", jadro NPU maska {coreMask}" : string.Empty)
                            + ". Pravdepodobnostni obraz je tim v jinem rozliseni nez pri "
                            + "backproject=hist (plny snimek).");
            return nn;
        }

        /// <summary>
        /// Vrati resolver projekci hloubkovych kamer pro <see cref="CameraFrameProcessor"/>:
        /// mapuje <see cref="CameraFrame.Name"/> na <see cref="IDepthCameraProjection"/> s robot-centrickou
        /// orientaci (<see cref="Profile.LeftCameraTransform"/> / <see cref="Profile.RightCameraTransform"/>).
        /// Projekce se sestavuje LINE (kamera se pripojuje az v pozadi smycce a <c>CreateDepthProjector</c>
        /// vyzaduje pripojenou pipeline) a cachuje; dokud kamera neni pripojena, vraci null.
        /// </summary>
        private static Func<string, IDepthCameraProjection> BuildDepthProjectionResolver(ARBotHW hw)
        {
            var xforms = new List<(ICamera cam, Matrix4x4 transform)>();
            if (hw.LeftCamera != null) xforms.Add((hw.LeftCamera, Profile.LeftCameraTransform));
            if (hw.RightCamera != null) xforms.Add((hw.RightCamera, Profile.RightCameraTransform));

            var cache = new Dictionary<string, IDepthCameraProjection>();
            // Skrceni: dokud kamera neni pripojena, hazi to pri KAZDEM snimku (~30/s).
            var hlasic = new ARBot.Common.Diagnostics.PoruchaHlasic();
            return name =>
            {
                if (cache.TryGetValue(name, out var p)) return p;
                foreach (var (cam, tf) in xforms)
                {
                    if (cam.Name != name) continue;
                    try
                    {
                        var proj = cam.CreateDepthProjector();   // vyhodi, dokud kamera neni pripojena
                        proj.SetOrientation(tf);
                        cache[name] = proj;
                        return proj;
                    }
                    catch (Exception ex)
                    {
                        // Trace, ne Debug: bez toho v Release nezustane stopa po tom, proc kamera
                        // nedodava hloubkovy grid. Skrceno - hazi to pri kazdem snimku.
                        hlasic.Hlas("DepthProjector|" + name + "|" + ex.GetType().FullName,
                                    $"DepthProjector '{name}' zatim nedostupny: {ex.Message}");
                        return null;   // zkusi se znovu pri pristim snimku
                    }
                }
                return null;
            };
        }

        /// <summary>
        /// Vrati resolver projekci BAREVNEHO streamu kamer (klic = <see cref="CameraFrame.Name"/>)
        /// s robot-centrickou orientaci - pro semanticky kanal occupancy gridu (bod zeme -&gt; pixel
        /// probability). Stejny lazy vzor jako <see cref="BuildDepthProjectionResolver"/>: dokud
        /// kamera neni pripojena, vraci null a kanal se preskoci.
        /// </summary>
        private static Func<string, ICameraProjection> BuildColorProjectionResolver(ARBotHW hw)
        {
            var xforms = new List<(ICamera cam, Matrix4x4 transform)>();
            if (hw.LeftCamera != null) xforms.Add((hw.LeftCamera, Profile.LeftCameraTransform));
            if (hw.RightCamera != null) xforms.Add((hw.RightCamera, Profile.RightCameraTransform));

            var cache = new Dictionary<string, ICameraProjection>();
            // Skrceni: dokud kamera neni pripojena, hazi to pri KAZDEM snimku (~30/s).
            var hlasic = new ARBot.Common.Diagnostics.PoruchaHlasic();
            return name =>
            {
                if (cache.TryGetValue(name, out var p)) return p;
                foreach (var (cam, tf) in xforms)
                {
                    if (cam.Name != name) continue;
                    try
                    {
                        var proj = cam.CreateProjector();   // vyhodi, dokud kamera neni pripojena
                        proj.SetOrientation(tf);
                        cache[name] = proj;
                        return proj;
                    }
                    catch (Exception ex)
                    {
                        // Trace, ne Debug: bez toho v Release nezustane stopa po tom, proc kamera
                        // nedodava barvu. Skrceno - hazi to pri kazdem snimku.
                        hlasic.Hlas("ColorProjector|" + name + "|" + ex.GetType().FullName,
                                    $"ColorProjector '{name}' zatim nedostupny: {ex.Message}");
                        return null;   // zkusi se znovu pri pristim snimku
                    }
                }
                return null;
            };
        }

        /// <summary>Sestavi zdroje pro dostupne senzory a pripoji je na router.</summary>
        private void BuildSensorSources(ARBotHW hw, RoleRouter router)
        {
            // Kamery (CameraFrame) uz NEJSOU zdrojem v pipeline: od kroku 3 je ridici smycka pulluje
            // (viz HwCameraPullSource) a cely ramec forwardne na Stream. Ostatni senzory (IMU/GPS/motor)
            // jdou dal pres router/Stream.

            // IMU (IMUState).
            if (hw.IMU != null)
            {
                var imu = hw.IMU;
                var src = new SensorMessageSource<IMUState>(
                    h => imu.MeasurementArived += h, h => imu.MeasurementArived -= h);
                connections.Add(src.Connect(router));
                sources.Add(src);
            }

            // T265 (IMUState z VIO). ⚠️ Do 6. 9. 2026 tady NEBYLA - kamera se v ARBotHW zakladala,
            // bezela, otacela pipeline, ale jeji MeasurementArived nikdo neodebiral, takze jeji data
            // NEMELA KAM TECT: ani do fuze, ani do streamu, ani do zaznamu. Na strance se pritom
            // ukazovala jako senzor (s vekem „—"), takze to vypadalo jako porucha kamery.
            // Nalezeno pri rozboru zaznamu 20260906-082403.rec, kde o T265 neni ani zminka.
            //
            // Jeji yaw je RELATIVNI (nema magnetometr) - o tom, ze se nesmi pouzit jako kurz, uz
            // rozhoduje priznak IMUState.HasAbsoluteHeading a DefaultMeasurementMapper.
            if (hw.TrackingCamera != null)
            {
                var vio = hw.TrackingCamera;
                var src = new SensorMessageSource<IMUState>(
                    h => vio.MeasurementArived += h, h => vio.MeasurementArived -= h);
                connections.Add(src.Connect(router));
                sources.Add(src);
            }

            // GPS (GPSState).
            if (hw.GPS != null)
            {
                var gps = hw.GPS;
                var src = new SensorMessageSource<GPSState>(
                    h => gps.MeasurementArived += h, h => gps.MeasurementArived -= h);
                connections.Add(src.Connect(router));
                sources.Add(src);
            }

            // BMS (BmsState) - jen pro stranku, zaznam a BatteryMonitor; nic se podle ni neridi.
            if (hw.Bms != null)
            {
                var bms = hw.Bms;
                var src = new SensorMessageSource<BmsState>(
                    h => bms.MeasurementArived += h, h => bms.MeasurementArived -= h);
                connections.Add(src.Connect(router));
                sources.Add(src);
            }

            // Motory (IMotorState je rozhrani, ne SensorStateBase -> vlastni zdroj).
            if (hw.Motor != null)
            {
                var src = new MotorSource(hw.Motor);
                connections.Add(src.Connect(router));
                sources.Add(src);
            }
        }

        // ---------------- View ----------------

        private void WireView(string file)
        {
            if (string.IsNullOrEmpty(file))
                throw new ArgumentException("View vyzaduje cestu k zaznamu.", nameof(file));

            // Prehravani zaznamu zadny hardware nepotrebuje - uvolnit ho. Bez toho po prechodu
            // Run -> View zustaly viset kamery z predchoziho behu (u virtualnich i renderovani
            // na pozadi), coz matlo panel Sensors i zralo vykon.
            try { ARBotHW.Current.SetNoHW(); }
            catch (Exception ex) { Trace.WriteLine($"ARBotRuntime: uvolneni HW pred View selhalo: {ex}"); }

            var catalog = BuildCatalog();
            fileData = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
            RecordPath = file;   // telemetricky pohled si nad tymz souborem otevre vlastni stream

            // Sidecar index (*.idx) - pro navigaci/seek (krok 9). Overuje se proti datum a pri
            // poskozeni (useknuty zapis, nuly, polozky za koncem dat - typicky po vypadku napajeni
            // uprostred zaznamu) se dopocita skenem dat a opraveny zapise vedle zaznamu. Bez indexu
            // se postavi cely ze skenu. Drive tu useknuty index shodil cele otevreni zaznamu
            // (EndOfStreamException), pritom data byla v poradku. Viz MessageIndex.Load.
            List<IndexEntry> index = MessageIndex.LoadFile(file, Enc, catalog.ToPrototypeMap(),
                                                           repairSidecar: true, out var indexReport);
            IndexReport = indexReport;
            if (indexReport.Damaged)
                Trace.WriteLine("ARBotRuntime.WireView: " + indexReport);

            fileSource = new FileMessageSource(fileData, Enc, catalog,
                                               FileMessageSource.ReplayPacing.RealTime, index: index);
            sources.Add(fileSource);

            // Koren -> Stream (bez zpracovani).
            connections.Add(fileSource.Connect(stream));

            // Mapa ze ZAZNAMU do MapMessage (14. 9. 2026). Ta vlastnost existuje presne proto, aby
            // ji dostal i pohled otevreny AZ ZA BEHU (Stream zpravy neprehrava) - jenze plnila se
            // jen v Run z nactene mapy, takze ve View ta zaruka tise neplatila.
            //
            // ⚠️ A stalo to presne to, co slibuje komentar u BuildGeoReference: v zaznamu je
            // MapMsg JEDINA (na zacatku), OpenRecord World pohled neotevira, takze kdo si ho
            // otevrel rucne, mapu uz nikdy nedostal. Bez mapy spadne pocatek lokalni ENU roviny na
            // nouzovou variantu dopoctenou z GPS fixu - a ta se posouva s KAZDYM fixem, takze
            // trasa, occupancy, plan i znacky ve World pohledu PLAVOU. Hlasilo se to jako tri
            // ruzne vady ("nevidim mapu", "trasa se hybe", "cil nesedi na zonu"), a byla to jedna.
            MapMessage = null;   // novy zaznam muze mit jinou mapu, nebo zadnou
            connections.Add(stream.Connect(new MapCapture(this)));

            // Ve View se prehrava rovnou; navigacni nastroj muze prepnout na Paused + Seek.
            fileSource.Start();
        }

        /// <summary>
        /// Presune SIMULOVANEHO robota na zadane misto (Shift + klik ve World pohledu - vyvojarska
        /// pomucka pro zkouseni scenaru bez restartu behu). Vraci false, kdyz to nema smysl:
        /// v rezimu View, s realnym HW nebo bez bezicí simulace.
        ///
        /// <para><b>Kurz se nemeni</b> - klik dava jen polohu. Menit se musi TROJE naraz, jinak si
        /// to odporuje:</para>
        /// <list type="number">
        /// <item><description><b>Ground truth</b> simulace (odtud merí virtualni senzory).</description></item>
        /// <item><description><b>Fuze</b> - stejnou cestou jako startovni poza
        /// (<c>InitializePosition</c>). Bez toho by EKF drzel starou polohu a s teleportem se
        /// pretahoval.</description></item>
        /// <item><description><b>Rozjeta draha</b> - vede odjinud, takze se zahodi (regulator se
        /// vynuluje uz tady, aby robot stal hned, ne az za jeden takt navigatoru).</description></item>
        /// </list>
        ///
        /// <para>Occupancy grid se NEcisti: integrator ho na novou pozu vycentruje sam pri dalsim
        /// snimku a nove vstoupivsi pruhy vynuluje. Viz doc/virtual-hw.md.</para>
        /// </summary>
        /// <param name="x">Cilova poloha [m, lokalni ENU].</param>
        /// <param name="y">Cilova poloha [m, lokalni ENU].</param>
        public bool TeleportSimulatedRobot(double x, double y)
        {
            lock (gate)
            {
                var sim = ARBotHW.Current?.SimulatedRobot;
                if (!running || Mode != Mode.Run || sim == null || fusionEngine == null)
                {
                    Debug.WriteLine("teleport: nema smysl (neni Run s virtualnim HW).");
                    return false;
                }

                sim.X = x;
                sim.Y = y;

                var t = TimeBase.Now;
                fusionEngine.InitializePosition(x, y, StartPositionStd, t);

                var nav = Navigator;
                if (nav != null)
                {
                    var loop = nav.ControlLoop;
                    if (loop != null) loop.Regulator = null;   // null = stat (bezpecny stav)
                    nav.RequestPathReset();
                }

                Debug.WriteLine($"teleport: robot na X={x:F2} Y={y:F2} "
                                + $"(kurz {Conversions.Rad2Deg(sim.Theta):F0} deg zustava).");
                return true;
            }
        }

        /// <summary>
        /// Katalog prototypu zprav pro replay (Common + zarizeni). <b>Internal</b>, protoze tentyz
        /// katalog potrebuje i telemetricky sken - kdyby cetl s jinym, nektere typy by neznal
        /// (viz doc/telemetry-view.md).
        /// </summary>
        public static MessageCatalog BuildCatalog() => MessageCatalog.RecordDefaults();

        // ---------------- pomocne ----------------

        /// <summary>
        /// Cesta k diagnostickemu CSV logu ve slozce <c>logs/</c> v korenu repa (fallback build output).
        /// Prepisuje se pri kazdem Startu (append:false v processoru). null pri selhani.
        /// </summary>
        private static string DiagCsvPath(string fileName)
        {
            try
            {
                var dir = new DirectoryInfo(AppContext.BaseDirectory);
                while (dir != null)
                {
                    string git = Path.Combine(dir.FullName, ".git");
                    if (Directory.Exists(git) || File.Exists(git)) break;
                    dir = dir.Parent;
                }
                string root = dir?.FullName ?? AppContext.BaseDirectory;
                string logs = Path.Combine(root, "logs");
                return Path.Combine(logs, fileName);
            }
            catch { return null; }
        }

        /// <summary>Bezpecny token do nazvu souboru z nazvu kamery (mezery/neplatne znaky -> '_').</summary>
        private static string FileToken(string name)
        {
            if (string.IsNullOrEmpty(name)) return "cam";
            var chars = name.ToCharArray();
            foreach (var bad in Path.GetInvalidFileNameChars())
                for (int i = 0; i < chars.Length; i++)
                    if (chars[i] == bad) chars[i] = '_';
            for (int i = 0; i < chars.Length; i++)
                if (char.IsWhiteSpace(chars[i])) chars[i] = '_';
            return new string(chars);
        }

        /// <summary>IDisposable, ktery pri <see cref="Dispose"/> zavola predanou akci (uklid pri Stop).</summary>
        private sealed class ActionDisposable : IDisposable
        {
            private Action action;
            public ActionDisposable(Action action) => this.action = action;
            public void Dispose()
            {
                var a = action;
                action = null;
                try { a?.Invoke(); } catch (Exception ex) { Trace.WriteLine($"ARBotRuntime: odpojeni ze streamu selhalo: {ex}"); }
            }
        }

        private void CloseFiles()
        {
            try { fileData?.Dispose(); } catch (Exception ex) { Trace.WriteLine($"ARBotRuntime: zavreni souboru zaznamu selhalo: {ex}"); }
            try { fileIndex?.Dispose(); } catch (Exception ex) { Trace.WriteLine($"ARBotRuntime: zavreni indexu zaznamu selhalo: {ex}"); }
            fileData = null;
            fileIndex = null;
        }

        /// <summary>
        /// Pull kamer pro ridici smycku (krok 3): implementace <see cref="ICameraPullSource"/> nad
        /// <see cref="ARBotHW"/>. Cte <c>hw.Sensors</c> ZA BEHU (podchyti prip. (od|při)pojeni kamer
        /// pres CameraStart/CameraStop) a z kazde kamery vyzvedne nejnovejsi nevyzvednuty snimek
        /// (<see cref="ICamera.GetLastMeasurement"/> - vraci null, kdyz neni novy snimek).
        ///
        /// <para>Tim se zachova smer zavislosti <c>Common ← HAL ← app</c>: <see cref="ControlLoop"/>
        /// v Common zna jen rozhrani <see cref="ICameraPullSource"/>, konkretni cteni HW je zde v app.</para>
        /// </summary>
        private sealed class HwCameraPullSource : ICameraPullSource
        {
            private readonly ARBotHW hw;
            // Skrceni: pullne se na KAZDEM taktu (~10x/s) a vadna kamera hazi pokazde.
            private readonly ARBot.Common.Diagnostics.PoruchaHlasic hlasic = new ARBot.Common.Diagnostics.PoruchaHlasic();
            public HwCameraPullSource(ARBotHW hw) => this.hw = hw ?? throw new ArgumentNullException(nameof(hw));

            public IReadOnlyList<CameraFrame> PullLatest()
            {
                List<CameraFrame> frames = null;
                // ToArray: hw.Sensors se muze za behu menit (CameraStart/Stop na jinem vlakne);
                // snapshot zabrani "collection modified" pri iteraci.
                foreach (var s in System.Linq.Enumerable.ToArray(hw.Sensors))
                {
                    if (s is ICamera cam)
                    {
                        CameraFrame f = null;
                        // Trace, ne Debug: bez toho v Release nezustane stopa po tom, ze kamera
                        // hazi - navenek to vypada jako "nedodava snimky". Viz CLAUDE.md.
                        try { f = cam.GetLastMeasurement(); }
                        catch (Exception ex) { hlasic.Hlas($"HwCameraPullSource: {cam.Name}", ex); }
                        if (f != null) (frames ??= new List<CameraFrame>(2)).Add(f);
                    }
                }
                return (IReadOnlyList<CameraFrame>)frames ?? Array.Empty<CameraFrame>();
            }
        }

        /// <summary>
        /// Zdroj zprav nad motorem: udalost <c>MeasurementArived</c> nese <see cref="IMotorState"/>
        /// (rozhrani, ne <see cref="SensorStateBase"/>), proto nelze pouzit
        /// <see cref="SensorMessageSource{TState}"/>. Emituje jen stavy, ktere jsou
        /// <see cref="Message"/> (realny driver posila <see cref="MotorStateBase"/>).
        /// </summary>
        private sealed class MotorSource : MessageSource
        {
            private readonly IMotorControl motor;
            private EventHandler<IMotorState> handler;

            public MotorSource(IMotorControl motor) => this.motor = motor;

            public override void Start()
            {
                if (handler != null) return;
                handler = (s, state) => { if (state is Message m) Emit(m); };
                motor.MeasurementArived += handler;
            }

            public override void Stop()
            {
                if (handler == null) return;
                motor.MeasurementArived -= handler;
                handler = null;
            }
        }
    }
}
