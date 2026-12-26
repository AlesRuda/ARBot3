using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using ARBot.Common.Communication;
using ARBot.Common.Configuration;
using ARBot.Common.Coordinates;
using ARBot.Common.Devices;
using ARBot.Common.Fusion;
using ARBot.Common.Models;
using ARBot.Common.Logs;
using ARBot.Common.Regulators;
using ARBot.Common.Runtime;

namespace ARBot.Common.Occupancy
{
    /// <summary>
    /// „Vyssi ridici smycka": odebira <see cref="CameraFrame"/>, akumuluje z nich occupancy grid,
    /// planuje lokalni cestu k cili a vysledek atomicky preda nizsi smycce
    /// (<see cref="ControlLoop.Regulator"/>). Viz doc/occupancy-and-local-planning.md.
    ///
    /// <para><b>Vlakno:</b> je to <see cref="MessageProcessor"/>, takze vsechna prace (integrace, EDT,
    /// A*) bezi na jeho vlastnim vlakne fronty. Tik <c>ControlLoop</c> tim zustava deterministicky -
    /// planovac smi obcas trvat i 15 ms. Vstupni fronta je <see cref="OverflowPolicy.DropOldest"/>
    /// s malou kapacitou: kdyz planovac nestiha, je spravne zpracovat NEJNOVEJSI snimek a stare
    /// zahodit (stara mapa je horsi nez zadna).</para>
    ///
    /// <para><b>Poza:</b> pro KAZDY snimek zvlast se vyzada
    /// <see cref="AsyncFusionEngine.GetStateAt"/> v case <see cref="SensorStateBase.TimeStamp"/> toho snimku -
    /// jen tak se snimky obou kamer (jine casy grabu) zarovnaji do gridu na spravne misto. Kdyz fuze
    /// vrati <c>null</c> (snimek je starsi nez okno historie), snimek se ZAHODI: zapsat ho se spatnou
    /// pozou otravi mapu hur, nez kdyz jeden chybi.</para>
    ///
    /// <para><b>Soustava</b> (<see cref="Frame"/>, parametr <c>localframe=</c>): grid, plan
    /// i regulator pracuji bud ve svete (globalni poza), nebo v ODOMETRICKE soustave
    /// (<see cref="OdomPose"/>), kde korekce pozy obsah gridu proti robotu neposouvaji. Svetovy cil
    /// (<see cref="SetGoal"/>) se do lokalni soustavy prevadi u KAZDEHO snimku transformaci v jeho
    /// case, takze korekce posune cil, ne prekazky. Zpravy gridu a planu nesou transformaci do sveta.
    /// Viz doc/occupancy-and-local-planning.md.</para>
    ///
    /// <para><b>Zadny stary plan se nedrzi.</b> Kazdy cyklus se pocita cely znovu z aktualniho stavu
    /// gridu; drzet plan spocteny nad starsi mapou = jet proti dukazum, ktere robot uz ma. Stabilitu
    /// resi cena otoceni v <see cref="LocalPathPlanner"/>, ne lepivost v case.</para>
    /// </summary>
    public sealed class LocalNavigator : MessageProcessor, ARBot.Common.Runtime.ILocalGoalSink
    {
        private readonly AsyncFusionEngine engine;
        private readonly Func<string, ICameraProjection> depthProjectionResolver;
        private readonly Func<string, ICameraProjection> colorProjectionResolver;
        private readonly IPathPlanner pathPlanner;
        private readonly OccupancyGrid grid;
        private readonly OccupancyIntegrator integrator;

        /// <summary>Doplneni semantiky v klinu mezi zornymi poli barvy (<see cref="WedgeFiller"/>).</summary>
        private readonly WedgeFiller wedge;
        private readonly ClearanceField field;
        private readonly LocalPathPlanner planner;
        /// <summary>Volba a drzeni strany objezdu (<c>avoidside=right</c>); vznikne az s prvnim cilem.</summary>
        private ObstacleAvoidance avoidance;
        private readonly TimeSpan gridMsgPeriod;
        private readonly PoseJumpDetector poseJump = new PoseJumpDetector();

        /// <summary>Skrceni hlaseni o smazani gridu po skoku pozy (serie skoku nesmi zahltit Trace).</summary>
        private readonly ARBot.Common.Diagnostics.PoruchaHlasic jumpHlasic = new ARBot.Common.Diagnostics.PoruchaHlasic();

        /// <summary>Skrceni hlaseni o zahozeni drahy, kterou smycka uz nejede (krok (2c)) - pri
        /// stridani GoalUnsafe a planu by jinak slo do Trace az nekolikrat za sekundu.</summary>
        private readonly ARBot.Common.Diagnostics.PoruchaHlasic expiredHlasic = new ARBot.Common.Diagnostics.PoruchaHlasic();

        /// <summary>
        /// <b>Vlastni kopie snimku</b> (13. 10. 2026, <c>lp-navigator-zivy-slot-kamery</c>). Snimek z
        /// <c>ControlLoop</c> je ZIVY slot kamery (<see cref="CaptureFramePool"/>) a kamera ho po nekolika
        /// grabech prepise; navigator ho ale cte az ze sve fronty a po desitkach ms. Proto si v
        /// <see cref="Post"/> - synchronne na vlakne taktu, hned po predani - porizuje kopii z vlastniho
        /// poolu (stejny vzor jako zaznam a web) a vraci ji po zpracovani, resp. kdyz ji zahodi fronta.
        /// Kapacita = fronta + 1 rozpracovany + 1 porizovany v <see cref="Post"/> drive, nez fronta zahodi
        /// nejstarsi (zaklada konstruktor).
        /// </summary>
        private readonly CameraFramePool kopie;

        /// <summary>Skrceni hlaseni o snimku, ktery se do navigace nedostal (kopie se nevesla nebo byla roztrzena).</summary>
        private readonly ARBot.Common.Diagnostics.PoruchaHlasic kopieHlasic = new ARBot.Common.Diagnostics.PoruchaHlasic();

        private readonly Stopwatch sw = new Stopwatch();
        private int cpuStartCyklu = -1;   // jadro na zacatku Process (do planu, viz CpuStart)
        private DateTime lastGridMsg;
        private DateTime lastFrameTime;
        private DateTime lastStatsLog;

        // Draha, po ktere robot prave jede (posledni predana). Kazdy cyklus se overuje proti
        // AKTUALNI mape - viz KontrolaKolize v Process.
        private RegulatorWayPoint[] activePath;

        /// <summary>Je aktivni draha UNIKEM z blokovane bunky? Pak se kolize posuzuje jen podle
        /// geometrie - viz PathCollides a doc/occupancy-and-local-planning.md.</summary>
        private bool activePathIsEscape;

        /// <summary>Regulator predany nizsi smycce spolu s <c>activePath</c> (<c>null</c> = draha se
        /// jen eviduje, bez IPathPlanneru). Podle nej se pta <see cref="Runtime.ControlLoop.IsDriving"/>,
        /// jestli smycka drahu jeste jede - viz krok (2c) v ProcessCore.</summary>
        private IRegulator activeRegulator;

        /// <summary>Zadost o zahozeni rozjete drahy (z jineho vlakna - viz <see cref="RequestPathReset"/>).
        /// Vyzvedne se na zacatku dalsiho tiku, aby se s <c>activePath</c> pracovalo jen na vlakne
        /// navigatoru.</summary>
        private volatile bool pathResetRequested;

        // Cil: nastavuje ho UI / globalni navigace z jineho vlakna -> pod zamkem (dve doubly nejde
        // menit atomicky).
        private readonly object goalLock = new object();
        private bool hasGoal;
        private double goalX, goalY;

        /// <summary>Je cil v lokalni soustave (<see cref="SetLocalGoal"/>), nebo ve svete
        /// (<see cref="SetGoal"/>)? Svetovy se prevadi u kazdeho snimku.</summary>
        private bool goalIsLocal;

        /// <summary>Transformace lokalni soustava → svet z posledniho zpracovaneho snimku
        /// (do zpravy gridu). Jen na vlakne navigatoru.</summary>
        private FrameTransform lastTransform;

        /// <summary>Sirka koridoru cesty v miste cile [m]; zatim jen ulozena (faze 4b).</summary>
        private double goalCorridorWidth;

        /// <summary>Polomer cilove zony pro AKTUALNI cil [m]; <c>NaN</c> = vzit vychozi
        /// z konfigurace planovace. Viz <see cref="SetGoal"/>.</summary>
        private double goalRadius = double.NaN;

        /// <summary>
        /// Soustava lokalni vrstvy (parametr <c>localframe=</c>, vychozi <see cref="LocalFrame.World"/>).
        /// Nastavit PRED spustenim a stejne jako <see cref="Runtime.ControlLoop.Frame"/> — regulator
        /// jede waypointy z teto soustavy, takze ho smycka musi krmit pozou v teze soustave.
        /// </summary>
        public LocalFrame Frame { get; set; } = LocalFrame.World;

        /// <summary>Occupancy grid, ktery smycka akumuluje (jen ke cteni zvenci - vlastni ho toto vlakno).</summary>
        public OccupancyGrid Grid => grid;

        /// <summary>Pole vzdalenosti k neprujezdnemu z posledniho cyklu.</summary>
        public ClearanceField Field => field;

        /// <summary>Konfigurace planovace.</summary>
        public LocalPlannerConfig PlannerConfig => planner.Config;

        /// <summary>
        /// Nizsi ridici smycka, ktere se predava naplanovany <see cref="IRegulator"/>.
        /// null = plan se jen emituje jako zprava (napr. v testech nebo pri ladeni bez jizdy).
        /// </summary>
        public ControlLoop ControlLoop { get; set; }

        /// <summary>Posledni vysledek planovani (diagnostika pro UI).</summary>
        public LocalPlanResult LastPlan { get; private set; }

        /// <summary>DIAGNOSTIKA: pocet zpracovanych snimku (zapsanych do mapy).</summary>
        public long ProcessedFrames { get; private set; }

        /// <summary>DIAGNOSTIKA: rozpad posledniho zapisu snimku do gridu (kde se ztraceji zapisy).</summary>
        public OccupancyIntegrator.IntegrateStats LastIntegrateStats => integrator.LastStats;

        /// <summary>
        /// Jak casto vypsat <see cref="LastIntegrateStats"/> do Debug outputu (podle casu snimku).
        /// <see cref="TimeSpan.Zero"/> = kazdy snimek, <see cref="TimeSpan.MaxValue"/> = nikdy.
        /// </summary>
        public TimeSpan IntegrateStatsLogPeriod { get; set; } = TimeSpan.FromSeconds(2);

        /// <summary>DIAGNOSTIKA: pocet snimku zahozenych proto, ze fuze neumela dat pozu v jejich
        /// case (starsi nez okno historie). Rostouci cislo = zpracovani nestiha nebo vypadla fuze.</summary>
        public long DroppedFrames { get; private set; }

        /// <summary>DIAGNOSTIKA: snimky, ktere se do navigace vubec nedostaly - kopie se nevesla do poolu
        /// (<see cref="CameraFramePool.ExhaustedDrops"/>) nebo kamera zdrojovy slot behem kopirovani
        /// prepisovala (<see cref="CameraFramePool.TornDrops"/>). Do <see cref="DroppedFrames"/> se nepocitaji.</summary>
        public long CopyExhaustedDrops => kopie.ExhaustedDrops;

        /// <inheritdoc cref="CopyExhaustedDrops"/>
        public long CopyTornDrops => kopie.TornDrops;

        /// <summary>
        /// O kolik smi poza pretect nad to, co vysvetli rychlost, nez se grid zahodi [m].
        /// Viz doc/map-correlation-localization.md ("Zpetna vazba na grid").
        /// </summary>
        public double PoseJumpToleranceM
        {
            get => poseJump.ToleranceM;
            set => poseJump.ToleranceM = value;
        }

        /// <summary>DIAGNOSTIKA: kolikrat se grid zahodil kvuli skoku pozy.</summary>
        public long GridResets { get; private set; }

        /// <summary>DIAGNOSTIKA: kolikrat se rozjeta draha zahodila proto, ze ji nizsi smycka uz nejela
        /// (dojeta zastarala draha, nebo regulator vymenil nekdo jiny) - viz krok (2c) v ProcessCore.</summary>
        public long ExpiredPaths { get; private set; }

        /// <param name="engine">Fuze - dotazuje se na pozu v case snimku.</param>
        /// <param name="depthProjections">Projekce HLOUBKOVEHO streamu per kamera
        /// (klic = <see cref="CameraFrame.Name"/>), s robot-centrickou orientaci. Muze vracet null,
        /// dokud kamera neni pripojena.</param>
        /// <param name="colorProjections">Projekce BAREVNEHO streamu per kamera; null = semanticky
        /// kanal se nezapisuje.</param>
        /// <param name="pathPlanner">Planovac drahy pro prevod waypointu na <see cref="IRegulator"/>;
        /// null = regulator se nesestavuje (jen zpravy).</param>
        /// <param name="gridConfig">Konfigurace occupancy gridu; null = vychozi.</param>
        /// <param name="plannerConfig">Konfigurace lokalniho planovace; null = vychozi.</param>
        /// <param name="integratorConfig">Konfigurace zapisu snimku; null = vychozi.</param>
        /// <param name="gridMessagePeriod">Jak casto emitovat <see cref="OccupancyGridMsg"/>
        /// (snapshot 128 KB); default 500 ms. <see cref="TimeSpan.Zero"/> = kazdy cyklus.</param>
        /// <param name="queueCapacity">Kapacita vstupni fronty snimku (DropOldest); default 4.</param>
        /// <param name="motionProfile">Kinematicky profil pro vyhlazovani drahy - MUSI byt tentyz, ktery
        /// dostal <paramref name="pathPlanner"/>, jinak planovac predpovida jinou rampu, nez regulator
        /// odjede. null = vychozi lichobeznikovy profil z <paramref name="plannerConfig"/>.</param>
        public LocalNavigator(AsyncFusionEngine engine,
                              Func<string, ICameraProjection> depthProjections,
                              Func<string, ICameraProjection> colorProjections = null,
                              IPathPlanner pathPlanner = null,
                              OccupancyGridConfig gridConfig = null,
                              LocalPlannerConfig plannerConfig = null,
                              OccupancyIntegratorConfig integratorConfig = null,
                              TimeSpan? gridMessagePeriod = null,
                              int queueCapacity = 4,
                              IMotionProfile motionProfile = null)
            : base(OverflowPolicy.DropOldest, queueCapacity)
        {
            kopie = new CameraFramePool(Math.Max(1, queueCapacity) + 2);
            this.engine = engine ?? throw new ArgumentNullException(nameof(engine));
            depthProjectionResolver = depthProjections ?? throw new ArgumentNullException(nameof(depthProjections));
            colorProjectionResolver = colorProjections;
            this.pathPlanner = pathPlanner;

            grid = new OccupancyGrid(gridConfig);
            integrator = new OccupancyIntegrator(grid, integratorConfig);
            var icfg = integrator.Config;
            wedge = new WedgeFiller(grid,
                        halfWidthRad: icfg.WedgeFillDeg * Math.PI / 180.0 / 2.0,
                        rangeM: icfg.WedgeFillRangeM,
                        maxGapM: icfg.WedgeFillMaxGapM,
                        confidence: icfg.WedgeFillConfidence);
            field = new ClearanceField(grid);
            planner = new LocalPathPlanner(grid.Size, plannerConfig, motionProfile);
            gridMsgPeriod = gridMessagePeriod ?? TimeSpan.FromMilliseconds(500);
        }

        /// <summary>
        /// Nastavi cil lokalniho planovani [m, world ENU]. Volatelne z jineho vlakna (UI).
        /// Cil dal nez grid se orizne na jeho hranici - jede se jeho smerem.
        /// </summary>
        /// <param name="worldX">Cil, souradnice X (vychod) [m, world ENU].</param>
        /// <param name="worldY">Cil, souradnice Y (sever) [m, world ENU].</param>
        /// <param name="corridorWidthM">
        /// Sirka koridoru cesty v miste cile [m]; zatim se jen prijima (test prurezu koridorem
        /// je faze 4b v doc/global-navigation-runtime.md). 0 = neresit.
        /// </param>
        /// <param name="goalRadiusM">Polomer cilove zony pro tento cil [m]; <c>NaN</c> (vychozi) =
        /// vzit vychozi z konfigurace planovace (<see cref="LocalPlannerConfig.GoalRadiusM"/>).</param>
        public void SetGoal(double worldX, double worldY, double corridorWidthM = 0,
                            double goalRadiusM = double.NaN)
        {
            StoreGoal(worldX, worldY, corridorWidthM, goalRadiusM, local: false);
        }

        /// <summary>
        /// Nastavi cil v soustave <see cref="Frame"/> (u <see cref="LocalFrame.World"/> totez co
        /// <see cref="SetGoal"/>). Pro producenty, kteri cil pocitaji vuci robotu (FreeRun) — svetovy
        /// cil by se prevadel transformaci z jineho snimku a korekce mezi nimi by ho posunula.
        /// </summary>
        public void SetLocalGoal(double x, double y, double corridorWidthM = 0,
                                 double goalRadiusM = double.NaN)
            => StoreGoal(x, y, corridorWidthM, goalRadiusM, local: true);

        private void StoreGoal(double x, double y, double corridorWidthM, double goalRadiusM, bool local)
        {
            lock (goalLock)
            {
                goalX = x;
                goalY = y;
                goalCorridorWidth = corridorWidthM;
                goalRadius = goalRadiusM;
                goalIsLocal = local;
                hasGoal = true;
            }
        }

        /// <summary>
        /// Zrusi cil. Robot prestane dostavat novy plan a nizsi smycka po
        /// <c>Profile.PathControlTimeOut</c> nouzove dobrzdi po posledni trase (RIZENE dobrzdeni,
        /// ne tvrde zastaveni). Posledni draha se pritom porad hlida proti mape - kdyby na ni behem
        /// dobrzdovani prekazka prece jen byla, rizeni se zahodi okamzite. Jakmile robot dobrzdi
        /// a stoji, draha se zahodi (smycka ji uz nejede, viz <see cref="Runtime.ControlLoop.IsDriving"/>).
        /// </summary>
        public void ClearGoal()
        {
            lock (goalLock)
                hasGoal = false;
        }

        /// <summary>Aktualni cil, nebo null — tak, jak byl zadan (svetovy z <see cref="SetGoal"/>,
        /// lokalni z <see cref="SetLocalGoal"/>).</summary>
        public (double X, double Y)? Goal
        {
            get
            {
                lock (goalLock)
                    return hasGoal ? ((double, double)?)(goalX, goalY) : null;
            }
        }

        /// <inheritdoc/>
        /// <summary>
        /// Snimek se do fronty nevklada sam, ale jeho kopie z vlastniho poolu (viz <c>kopie</c>) - porizena
        /// TED, na vlakne producenta (takt), dokud je slot kamery cerstvy. Kdyz se kopie nevejde nebo je
        /// roztrzena (kamera slot prave prepisovala), snimek se do navigace nedostane a jde o tom skrcena
        /// hlaska do Trace. <b>Jine zpravy se do fronty nevkladaji vubec</b> (13. 10. 2026): z
        /// <c>ControlLoop.Output</c> sem chodi i <c>RobotStateMsg</c> a <c>DriveCommandMsg</c> (a v simulaci
        /// <c>GroundTruthMsg</c>), ktere <see cref="Consume"/> stejne zahodi - ve fronte o 4 mistech ale
        /// vytlacovaly snimky.
        /// </summary>
        public override void Post(Message msg)
        {
            if (msg is CameraFrame cf)
            {
                long vycerpano = kopie.ExhaustedDrops, roztrzeno = kopie.TornDrops;
                var c = kopie.Acquire(cf);
                if (c == null)
                {
                    // Trace, ne Debug: vysvetluje, proc navigace snimek vynechala (viz CLAUDE.md).
                    string druh = kopie.TornDrops > roztrzeno ? "roztrzena kopie (kamera slot behem kopirovani prepisovala)"
                                : kopie.ExhaustedDrops > vycerpano ? "pool kopii vycerpan"
                                : "kopie se nepovedla";
                    kopieHlasic.Hlas("LocalNavigator: kopie snimku " + druh,
                                     $"LocalNavigator: snimek {cf.Name} vynechan - {druh} (celkem vycerpano {kopie.ExhaustedDrops}, roztrzeno {kopie.TornDrops})");
                    return;
                }
                if (!PostCore(c)) kopie.Release(c);   // navigator zastaven -> kopii vratit
                return;
            }
            // Ostatni zpravy navigator nepotrebuje (Consume je zahodi) - do fronty nejdou.
        }

        /// <summary>Kopii snimku, kterou zahodila plna fronta, vratit do poolu (jinak by ho DropOldest vycerpal).</summary>
        protected override void OnDropped(Message msg)
        {
            if (msg is CameraFrame cf) kopie.Release(cf);
        }

        protected override void Consume(Message msg)
        {
            if (!(msg is CameraFrame frame)) return;

            // Trace, ne Debug: Debug.WriteLine je [Conditional("DEBUG")], takze v Release (a ten
            // bezi na zarizeni) by po selhani CELEHO cyklu lokalni navigace nezustala zadna stopa
            // - robot by jen prestal planovat a zvenku by to vypadalo jako vadna kamera.
            // Viz CLAUDE.md.
            try { Process(frame); }
            catch (Exception ex) { Trace.WriteLine($"LocalNavigator: cyklus selhal: {ex}"); }
            finally { kopie.Release(frame); }   // vlastni kopie (Post) zpet do poolu; cizi snimek Release ignoruje
        }

        private void Process(CameraFrame frame)
        {
            sw.Restart();
            cpuStartCyklu = ARBot.Common.Diagnostics.AktualniJadro.Cislo();

            // (1) Poza v case PORIZENI TOHOTO snimku (per kamera zvlast). null = mimo okno historie
            //     -> snimek zahodit, spatna poza by mapu otravila.
            var state = engine.GetStateAt(frame.TimeStamp);
            if (state == null)
            {
                DroppedFrames++;
                return;
            }

            // Poza v soustave lokalni vrstvy (u World tentyz objekt) a transformace do sveta
            // v case TOHOTO snimku - prevadi svetovy cil dovnitr a zpravy ven.
            var frameKind = Frame;
            var pose = state.InFrame(frameKind);
            var toWorld = state.ToWorldTransform(frameKind);

            // Skok pozy (korekce z korelace s mapou, znovuzachyceni GPS, konvergence kurzu po
            // startu) znamena, ze obsah gridu je na spatnem miste. V odometricke soustave skoky
            // z korekci nevznikaji z konstrukce, detektor tam hlida jen poruchu. Zahodit je bezpecnejsi i
            // levnejsi nez resamplovat. Kurz se predava spolu s polohou: grid je world-kotveny,
            // takze jeho obsah posouva i ROTACE (o R*dTheta), a to i kdyz robot stoji.
            if (poseJump.Check(pose.X, pose.Y, pose.Theta, pose.V, pose.Omega, pose.TimeStamp))
            {
                grid.Clear();
                avoidance?.Reset();
                GridResets++;
                // Stopa do Trace (lp-mazani-gridu-bez-stopy): do 9. 10. 2026 se jen zvysilo
                // pocitadlo a smazani se dohledavalo z propadu znamych bunek ve snapshotech.
                // Skrceno: tyz druh skoku nejvys jednou za 5 s, jiny druh hned.
                jumpHlasic.Hlas("LocalNavigator: skok pozy " + poseJump.LastJumpKind,
                                $"LocalNavigator: {poseJump.LastJumpDescription} [{frameKind}] -> grid smazan (celkem {GridResets})");
            }

            // Pocitadlo az PO dokonceni cele prace - jinak by pozorovatel (UI, test) videl
            // "zpracovano" driv, nez je grid a plan hotovy.
            try { ProcessCore(frame, pose, toWorld); }
            finally { ProcessedFrames++; }
        }

        /// <summary>Ma navigator rozjetou drahu - takovou, kterou nizsi smycka jeste jede (nebo ji
        /// jen eviduje bez smycky)? (Diagnostika a testy.)</summary>
        public bool HasActivePath => activePath != null;

        /// <summary>
        /// Zahodi rozjetou drahu (pri dalsim tiku). Pouziva se, kdyz se robot octne JINDE, nez
        /// pro co byla draha spoctena - typicky po teleportu ve World pohledu (Shift + klik, viz
        /// doc/virtual-hw.md). Bez toho by nizsi smycka jela dal po draze, ktera vede odjinud.
        ///
        /// <para>Ve svetove soustave se grid resit nemusi: integrator ho na novou pozu vycentruje sam
        /// pri dalsim snimku (nove vstoupivsi pruhy vynuluje). V odometricke se ale teleport do
        /// odometrie nepromitne (ta integruje rychlosti) - grid by zustal na miste pod robotem,
        /// proto se tam smaze.</para>
        /// </summary>
        public void RequestPathReset() => pathResetRequested = true;

        private void ProcessCore(CameraFrame frame, RobotState pose, FrameTransform toWorld)
        {
            lastTransform = toWorld;
            if (pathResetRequested)
            {
                pathResetRequested = false;
                activePath = null;
                activePathIsEscape = false;
                activeRegulator = null;
                if (Frame == LocalFrame.Odom) grid.Clear();
                avoidance?.Reset();

                var loopToStop = ControlLoop;
                if (loopToStop != null) loopToStop.Regulator = null;   // null = stat (bezpecny stav)
            }

            // (2) Zapis do gridu (grid se pritom vycentruje na robota).
            var depthProj = depthProjectionResolver(frame.Name ?? string.Empty);
            var colorProj = colorProjectionResolver?.Invoke(frame.Name ?? string.Empty);
            integrator.Integrate(frame, depthProj, colorProj, pose.X, pose.Y, pose.Theta);

            // (2b) Klin mezi zornymi poli barvy - doplneni semantiky interpolaci z okoli.
            // ⚠️ Musi byt AZ ZA zapisem snimku a PRED stavbou pole vzdalenosti: doplnuje se z toho,
            // co uz v gridu je, a plan se pak pocita z doplneneho gridu. Viz WedgeFiller.
            wedge.Fill(pose.X, pose.Y, pose.Theta);

            lastFrameTime = frame.TimeStamp;

            // (2c) Draha, kterou nizsi smycka uz NEJEDE, se zahodi (oprava (d), lp-kolize-pri-stani,
            //      11. 10. 2026, rozhodnuti autora). Kontrola kolize v kroku (6) ma jediny zasah -
            //      zahodit regulator - a u drahy, kterou smycka nejede, to nic nezmeni: bud uz
            //      regulator neni jeji (vymenil ho nekdo jiny, null = stat), nebo je dojety
            //      (zastaraly, dobrzdeny na nulu a robot stoji - smycka posila (0, 0) bez ohledu
            //      na nej). Kontrolovat ji dal jen vyrabelo falesne „NOUZOVE ZASTAVENI - kolize"
            //      u robotu, ktery uz stal: v zaznamech 5 ze 13 hlasek nad drahou starou 9-14 s.
            //      Pokud se po ni jeste dobrzduje, smycka ji jede a kontrola bezi dal.
            //      Bez smycky nebo bez regulatoru (testy, ladeni) se nevi -> draha zustava.
            if (activePath != null && activeRegulator != null)
            {
                var loopNow = ControlLoop;
                if (loopNow != null && !loopNow.IsDriving(activeRegulator))
                {
                    bool vymenen = !ReferenceEquals(loopNow.Regulator, activeRegulator);
                    activePath = null;
                    activePathIsEscape = false;
                    activeRegulator = null;
                    ExpiredPaths++;
                    // Stopa do Trace (skrcene): bez ni by na zarizeni nesla odlisit „draha zahozena,
                    // kontrola nebezela" od „kontrola bezela a nic nenasla" - v zaznamu by bylo obojí ticho.
                    string druh = vymenen ? "regulator vymenil nekdo jiny" : "dojeta (zastarala, dobrzdena, kola stoji)";
                    expiredHlasic.Hlas("LocalNavigator: draha " + (vymenen ? "vymenena" : "dojeta"),
                                       $"LocalNavigator: rozjeta draha zahozena - nizsi smycka ji nejede ({druh}), kontrola kolize nad ni konci (celkem {ExpiredPaths})");
                }
            }

            // (3) Bez cile a bez rozjete drahy neni co resit - mapa se ale akumuluje dal.
            double gx, gy;
            bool goal, goalLocal;
            double gr;
            lock (goalLock) { goal = hasGoal; gx = goalX; gy = goalY; gr = goalRadius; goalLocal = goalIsLocal; }
            // Svetovy cil do lokalni soustavy transformaci v case TOHOTO snimku: korekce pozy se
            // tak projevi skokem cile (A* preplanuje), ne posunem prekazek.
            if (goal && !goalLocal) (gx, gy) = toWorld.ToLocal(gx, gy);
            if (!goal && activePath == null)
            {
                LogIntegrateStats(frame, pose);
                EmitGridIfDue(frame.TimeStamp);
                return;
            }

            // (4) Pole vzdalenosti - vzdy cele znovu z AKTUALNIHO stavu gridu.
            field.Build(grid);

            LocalPlanResult plan = null;
            bool handedOver = false;

            if (goal)
            {
                // Objizdeni samostatne prekazky na drzene strane (avoidside=). Drzi se jen strana,
                // draha se i tak pocita cela znovu.
                AvoidanceTarget target = null;
                if (planner.Config.AvoidPreferRight)
                {
                    avoidance ??= new ObstacleAvoidance(planner.Config);
                    target = avoidance.Update(grid, pose.X, pose.Y, gx, gy, frame.TimeStamp);
                }
                plan = planner.Plan(grid, field, pose.X, pose.Y, pose.Theta, gx, gy, gr, target);
                if (target != null) avoidance.Commit(plan.AvoidSide);
                plan.TimeStamp = frame.TimeStamp;

                // (5) Predani nizsi smycce.
                if (plan.HasPath && pathPlanner != null)
                {
                    try
                    {
                        var regulator = pathPlanner.Plan(plan.WayPoints);
                        lastPathDiag = DescribePath(regulator);
                        var loop = ControlLoop;
                        if (loop != null)
                        {
                            // Diagnostiku ODEBRAT z odchazejiciho regulatoru: ten uz ridil (Control
                            // bezel na 50 Hz), kdezto na novem jeste nic neprobehlo a byly by tam nuly.
                            lastControlDiag = ControlBreakdown(loop.Regulator);
                            loop.Regulator = regulator;
                        }
                        activePath = plan.WayPoints;
                        activePathIsEscape = plan.Status == LocalPlanStatus.EscapingBlocked;
                        activeRegulator = loop != null ? regulator : null;
                        handedOver = true;
                    }
                    catch (Exception ex)
                    {
                        // Degenerovana draha (nulovy usek apod.) - radeji nic nez spatny regulator.
                        // Trace, ne Debug: bez toho by v Release nebylo poznat, ze robot jede dal
                        // po STARE draze proto, ze planovani spadlo (a ne proto, ze nema kam jet).
                        Trace.WriteLine($"LocalNavigator: PathPlanner.Plan selhal: {ex}");
                    }
                }
                else if (plan.HasPath)
                {
                    activePath = plan.WayPoints;   // bez IPathPlanneru jen evidujeme (testy/ladeni)
                    activePathIsEscape = plan.Status == LocalPlanStatus.EscapingBlocked;
                    activeRegulator = null;
                    handedOver = true;
                }
            }

            // (6) Novy plan nevznikl -> robot jede dal po POSLEDNI draze. Sama o sobe uz nemusi byt
            //     platna: mapa se mezitim zmenila a muze na ni byt prekazka. Watchdog nizsi smycky
            //     dobrzdi az po Profile.PathControlTimeOut (500 ms) a z 0,8 m/s je brzdna draha
            //     dalsi ~1 m - to je pozde. Proto se draha KAZDY CYKLUS overuje proti aktualni mape
            //     a pri kolizi v dosahu brzdne drahy se rizeni zahazuje OKAMZITE (robot stoji).
            //     Jen dokud ji smycka jede - dojetou zahodil krok (2c).
            if (!handedOver && activePath != null && PathCollides(activePath, pose, activePathIsEscape, out double hitDist))
            {
                var loop = ControlLoop;
                if (loop != null) loop.Regulator = null;   // ControlLoop: null = stat (bezpecny stav)
                activePath = null;
                activePathIsEscape = false;
                activeRegulator = null;

                // Trace, ne Debug: tohle je jedina hlaska, ktera vysvetluje, PROC navigator zahodil
                // regulator a robot zastal. V Release by po ni nezustala stopa a v zaznamu by bylo
                // jen "najednou stoji". Viz CLAUDE.md.
                Trace.WriteLine($"LocalNavigator: NOUZOVE ZASTAVENI - kolize {hitDist:F2} m na aktualni draze");
                plan ??= new LocalPlanResult { RequestedGoalX = gx, RequestedGoalY = gy };
                plan.Status = LocalPlanStatus.AbortedCollision;
                plan.TimeStamp = frame.TimeStamp;
                plan.MinClearanceM = hitDist;
            }

            sw.Stop();
            if (plan != null)
            {
                plan.ComputeMs = sw.Elapsed.TotalMilliseconds;
                // Jadro na zacatku a konci (RK3588: 0-3 A55, 4-7 A76) - rozlisi pomaly prvni snimek
                // po probuzeni na malem jadru od nabehu frekvence (lp-vykon-retezu-na-arm).
                plan.CpuStart = cpuStartCyklu;
                plan.CpuEnd = ARBot.Common.Diagnostics.AktualniJadro.Cislo();
                LastPlan = plan;
                var planMsg = plan.ToLogMessage();
                planMsg.Frame = Frame;
                planMsg.Transform = toWorld;
                EmitDerived(planMsg);
            }
            LogIntegrateStats(frame, pose);   // az tady - at je v logu AKTUALNI plan, ne minuly
            EmitGridIfDue(frame.TimeStamp);
        }

        /// <summary>Kolize rozjete drahy s aktualni mapou - viz <see cref="PathCollision.Collides"/>.</summary>
        private bool PathCollides(RegulatorWayPoint[] path, RobotState pose, bool escapePath,
                                  out double hitDistance)
            => PathCollision.Collides(grid, field, planner.Config, path, pose.X, pose.Y, pose.V,
                                      escapePath, out hitDistance);

        /// <summary>
        /// Vypise rozpad zapisu snimku do gridu (viz <see cref="OccupancyIntegrator.IntegrateStats"/>)
        /// do Debug outputu - jen obcas, aby to nezahltilo okno.
        /// </summary>
        private void LogIntegrateStats(CameraFrame frame, RobotState pose)
        {
            var period = IntegrateStatsLogPeriod;
            if (period == TimeSpan.MaxValue) return;
            if (frame.TimeStamp - lastStatsLog < period) return;
            lastStatsLog = frame.TimeStamp;

            Debug.WriteLine($"Occupancy[{frame.Name}] {integrator.LastStats} "
                            + $"origin=({grid.OriginX},{grid.OriginY}) frames={ProcessedFrames} drop={DroppedFrames} "
                            + $"klin={wedge.LastFilled}");
            Debug.WriteLine("  " + CorridorStates(pose) + "  " + PlanEnvelope());
            Debug.WriteLine("  " + lastPathDiag + $"  poza: v={pose.V:F2} m/s");
            Debug.WriteLine("  " + lastControlDiag);
        }

        /// <summary>
        /// Zastoupeni stavu bunek v koridoru PRED robotem (pas 2 m siroky, 0,3-6 m dopredu, v ramci
        /// robotu). Jen <see cref="CellState.Free"/> posouva hranici brzdne obalky, takze kdyz robot
        /// leze, je tohle prvni cislo, na ktere se divat. <c>bezBarvy</c> = z Unknown ty, ktere nemaji
        /// zadny vzorek semantiky (<c>LRoad == 0</c>) - ty se Free nemuzou stat, at je hloubka
        /// potvrdi jakkoliv.
        /// </summary>
        private string CorridorStates(RobotState pose)
        {
            double cosH = Math.Cos(pose.Theta), sinH = Math.Sin(pose.Theta);
            int free = 0, unknown = 0, blocked = 0, bezBarvy = 0;

            for (int j = 0; j < grid.Size; j++)
            {
                for (int i = 0; i < grid.Size; i++)
                {
                    int cx = grid.OriginX + i, cy = grid.OriginY + j;
                    double dx = grid.CenterX(cx) - pose.X, dy = grid.CenterY(cy) - pose.Y;
                    double fwd = dx * cosH + dy * sinH;          // dopredu v ramci robotu
                    double side = -dx * sinH + dy * cosH;        // doleva
                    if (fwd <= 0.3 || fwd > 6.0 || Math.Abs(side) > 1.0) continue;

                    switch (grid.State(cx, cy))
                    {
                        case CellState.Free: free++; break;
                        case CellState.Blocked: blocked++; break;
                        default:
                            unknown++;
                            if (grid.LogOddsRoad(cx, cy) == 0f) bezBarvy++;
                            break;
                    }
                }
            }
            return $"koridor: free={free} unknown={unknown} (bezBarvy={bezBarvy}) blocked={blocked}";
        }

        /// <summary>Popis posledni predane drahy (naplni se pri predani regulatoru).</summary>
        private string lastPathDiag = "-";

        /// <summary>
        /// Co z drahy udelal <see cref="IPathPlanner"/>: stropy rychlosti v uzlech
        /// (<see cref="PathResult.VLimit"/>) a nejostrejsi roh. Rychlost v rohu je
        /// <c>MaxRotationSpeed * polomer</c>, kde polomer plyne z tolerance
        /// <see cref="RegulatorWayPoint.MaxPositionError"/> - ostry roh na uzke tolerance ji tedy
        /// srazi bez ohledu na to, co predepsal occupancy planovac. Zpetny pruchod brzdnou obalkou
        /// pak nizkou rychlost roztahne i pred roh. Viz doc/path-following.md.
        /// </summary>
        private static string DescribePath(IRegulator regulator)
        {
            if (!(regulator is PathResult pr) || pr.VLimit == null || pr.VLimit.Length == 0)
                return "draha: -";

            // Posledni uzel se vynechava: tam je zastaveni z definice (konec drahy) a jeho polomer
            // je nekonecno - minimum by vzdycky vyslo tam a nic by nereklo.
            int n = pr.VLimit.Length;
            // rMin z NEKONECNA, ne z MaxValue: polomer rovneho useku je +Inf a "+Inf < MaxValue"
            // neplati, takze by minimum zustalo na MaxValue a vypsalo se jako 1,8e308.
            double vMin = pr.VLimit[0], turnMax = 0, rMin = double.PositiveInfinity;
            for (int i = 0; i < n - 1; i++)
            {
                if (pr.VLimit[i] < vMin) vMin = pr.VLimit[i];
                if (pr.TurnAngle[i] > turnMax) turnMax = pr.TurnAngle[i];
                if (pr.CornerRadius[i] < rMin) rMin = pr.CornerRadius[i];
            }
            string polomer = double.IsInfinity(rMin) ? "rovna" : $"{rMin:F2} m";
            return $"draha: uzlu={n} delka={pr.TotalLength:F1} m vLimit[0]={pr.VLimit[0]:F2} "
                 + $"vLimitMin={vMin:F2} m/s nejostrejsiRoh={turnMax * 180.0 / Math.PI:F0}° minPolomer={polomer}";
        }

        /// <summary>
        /// Rozpad posledniho zasahu regulatoru: co z predepsane rychlosti zbylo po vazbe na dobu
        /// rotace (<c>IMotionProfile.SpeedLimit</c>: <c>v &lt;= d / (stability * T_rot)</c>, kde
        /// <c>d</c> je vzdalenost k lookahead bodu). Cte se z regulatoru, ktery prave drzi ridici
        /// smycka - ten uz je odtikany na 50 Hz, takze hodnoty jsou aktualni.
        /// </summary>
        private static string ControlBreakdown(IRegulator regulator)
        {
            if (!(regulator is PathResult pr)) return "regulator: -";
            return $"regulator: vCmd={pr.LastVCmd:F2} -> v={pr.LastSpeed:F2} m/s  "
                 + $"beta={pr.LastBeta * 180.0 / Math.PI:F1}° Trot={pr.LastRotTime:F3} s  "
                 + $"cil=uzel[{pr.LastTargetIndex}] ve {pr.LastLimitDist:F2} m (prah preskoku "
                 + $"{pr.LastLookahead:F2} m)";
        }

        /// <summary>Rozpad posledniho zasahu regulatoru (naplni se pri vymene regulatoru).</summary>
        private string lastControlDiag = "regulator: -";

        /// <summary>Rozpad rychlostni obalky posledniho planu - ktery clen srazi rychlost.</summary>
        private string PlanEnvelope()
        {
            var p = LastPlan;
            if (p == null || !p.HasPath) return "plan: zadny";
            return $"plan: v={p.MinWayPointSpeed:F2} m/s (podlaha {planner.Config.MinCostSpeed:F2}), "
                 + $"VClear={p.MinVClear:F2} VBrake={p.MinVBrake:F2} freeAhead={p.MinFreeAheadM:F2} m, "
                 + $"vaze {p.SpeedLimitedBy}";
        }

        /// <summary>Emituje snapshot gridu, kdyz od posledniho uplynula <see cref="gridMsgPeriod"/>.</summary>
        private void EmitGridIfDue(DateTime now)
        {
            if (now - lastGridMsg < gridMsgPeriod) return;
            lastGridMsg = now;
            var msg = grid.ToLogMessage(lastFrameTime);
            msg.Frame = Frame;
            msg.Transform = lastTransform;
            EmitDerived(msg);
        }
    }
}
