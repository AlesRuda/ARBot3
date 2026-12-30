using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ARBot.Common.Common;
using ARBot.Common.Communication;
using ARBot.Common.Devices;
using ARBot.Common.Coordinates;
using ARBot.Common.Logs;
using ARBot.Common.Maps.OsmNav.Navigation;
using ARBot.Common.Missions;
using ARBot.Common.Rendering;

namespace ARBot.Robot.Web
{
    /// <summary>
    /// <b>Stav pro webovy nahled</b> - odberatel <see cref="ARBotRuntime.Stream"/> s politikou
    /// „latest-wins" a <b>liznym renderem</b>: <see cref="Post"/> jen ulozi posledni zpravu daneho
    /// druhu, obrazky se kresli teprve v obsluze pozadavku. Kdyz se nikdo nekouka, nahled nestoji nic.
    ///
    /// <para><b>Kamera je vyjimka.</b> <see cref="CameraFrame"/> nese <b>poolovane</b> capture buffery,
    /// ktere kamera recykluje, takze si na nej nejde drzet referenci - musi se poridit kopie
    /// z <see cref="CameraFramePool"/> (tak to dela i <c>ImageDocument</c> v UI). Kopie se ale dela
    /// <b>jen kdyz o snimek nekdo v poslednich <see cref="CameraInterestSec"/> sekundach stal</b>
    /// (<see cref="NoteCameraInterest"/>); jinak se snimek zahodi bez kopirovani. Tim nahled bez
    /// publika nestoji ani memcpy - a to je podstatne, protoze rozpocet CPU na zarizeni neni znamy.</para>
    ///
    /// <para>Ostatni zpravy (<see cref="OccupancyGridMsg"/>, <see cref="RobotStateMsg"/>, …) si svoje
    /// pole alokuji samy (viz <c>OccupancyGrid.ToLogMessage</c>), takze u nich staci reference.</para>
    /// </summary>
    public sealed class WebStatus : IMessageSink
    {
        /// <summary>Jak dlouho po pozadavku na snimek se snimky jeste kopiruji [s].</summary>
        public const double CameraInterestSec = 10;
        /// <summary>Kolik bodu ujete drahy se pamatuje.</summary>
        private const int TrailCapacity = 600;
        /// <summary>Kratsi posun se do drahy nezapisuje [m].</summary>
        private const double TrailMinStepM = 0.1;

        private readonly object gate = new object();

        /// <summary>
        /// Kopie snimku v obehu. <b>Musi pokryt pocet kamer + jeden slot na vymenu:</b> drzi se
        /// posledni snimek z KAZDE kamery a novou kopii je potreba poridit driv, nez se stara vrati.
        ///
        /// <para>⚠️ Puvodni kapacita 2 byla vada: se dvema kamerami (Left, Right) po prvnim snimku
        /// z kazde uz nebyl volny slot, <see cref="CameraFramePool.Acquire"/> vracel <c>null</c>
        /// a vsechny dalsi snimky se ticho zahazovaly - obraz na strance zamrzl na prvnim snimku.
        /// Hlida to <c>DveKamery_SeObeAktualizuji</c>. Ctyri slavi tri kamery.</para>
        /// </summary>
        private readonly CameraFramePool framePool = new CameraFramePool(4);

        /// <summary>Kdy se naposled hlasilo vycerpani poolu - hlaska nejvys jednou za minutu.</summary>
        private DateTime lastPoolWarning = DateTime.MinValue;
        private readonly Dictionary<string, CameraFrame> cameras = new Dictionary<string, CameraFrame>();
        private readonly List<PlanViewPoint> trail = new List<PlanViewPoint>(TrailCapacity);

        /// <summary>
        /// Ujeta draha z odometricke pozy (ne z fuzovane — ta pri korekcich skace). Z ni se v hlavicce
        /// pocita „ujeto v misi" a prumerna rychlost. Plni se pod <c>gate</c>, viz <see cref="ARBot.Common.Diagnostics.Odometer"/>.
        /// </summary>
        private readonly ARBot.Common.Diagnostics.Odometer odometer = new ARBot.Common.Diagnostics.Odometer();

        /// <summary>
        /// Kdy naposled <b>vysla do streamu</b> zprava daneho druhu (klic = druh zpravy,
        /// u pojmenovanych zdroju i jmeno). Fan-out je synchronni na vlakne producenta, takze je to
        /// prakticky okamzik publikovani - ne cas porizeni (ten je o dobu zpracovani v pipeline starsi).
        ///
        /// <para>⚠️ <b>Cas se bere z <see cref="TimeBase.Now"/></b>, ne z <c>DateTime.Now</c> ani
        /// <c>UtcNow</c>: cela aplikace meri tou zakladnou (cas startu plus monotonni stopky, ktera
        /// <b>zamerne nesleduje skoky NTP</b>), takze razitka jsou srovnatelna a timeouty se
        /// nerozbiji pri synchronizaci hodin.</para>
        /// </summary>
        private readonly Dictionary<string, DateTime> lastMeasurement = new Dictionary<string, DateTime>();

        private OccupancyGridMsg grid;
        private RobotStateMsg state;
        private GlobalNavMsg nav;

        /// <summary>
        /// Posledni fix z GPS. <b>Kvuli kvalite signalu:</b> fuze poslouchá jen fix, ktery projde
        /// branou (druzice, DOP) - a bez tohohle udaje se ze stranky nedalo poznat, jestli robot
        /// vubec ma fix a proc se pripadne nepouziva. Nalezeno 6. 9. 2026, kdy odhad polohy ujel
        /// ~570 m, zatimco robot stal.
        /// </summary>
        private GPSState gps;
        private MissionMsg mission;

        /// <summary>
        /// Posledni stav mise Track. Drzi se kvuli <b>zonam na pudorysu</b>: zprava nese cely
        /// seznam mist (od verze 2), takze se z ni nakresli objezd jako celek, ne jen bod, na
        /// ktery se prave jede.
        /// </summary>
        private TrackMsg track;

        private FreeRunMsg freeRun;
        private LocalPlanMsg plan;
        private DateTime planAt;

        /// <summary>
        /// Posledni geometrie trasy globalni navigace a kdy prisla. Chodi ridceji nez ostatni
        /// (<c>GlobalNavigatorConfig.RouteMessagePeriod</c> = 2 s, nebo hned pri zmene trasy),
        /// proto se drzi dele - viz <see cref="RouteFreshSec"/>.
        /// </summary>
        private GraphNavigationMsg route;
        private DateTime routeAt;

        private PerfMsg perf;
        private MagCalMsg magCal;
        private DateTime cameraInterest = DateTime.MinValue;

        /// <summary>
        /// Posledni stav motoru a kdy prisel. <b>Kvuli nouzovemu zastaveni:</b> vyber mise ze
        /// stranky je povoleny jen pri DRZENEM stopu, takze se ta hodnota musi cist - a musi se
        /// vedet, jak je stara. Motor, ktery uz nehlasi, neni „stop neni stisknuty".
        /// </summary>
        private MotorStateBase motors;
        private DateTime motorsAt = DateTime.MinValue;

        /// <summary>
        /// Ceka proces na to, az mu nekdo vybere misi? Nastavuje aplikace (headless ve fazi A),
        /// stranka podle toho ukaze vyber misi.
        /// </summary>
        public bool AwaitingMission { get; set; }

        /// <summary>Nabizi aplikace vypnuti zarizeni? Stranka podle toho ukaze tlacitko Power off.</summary>
        public bool PowerOffAvailable { get; set; }

        /// <summary>
        /// Kamera, kterou stranka kresli, kdyz si zadnou nevybere (<c>/camera.jpg</c> bez <c>cam=</c>).
        /// <b>Ma to byt tataz kamera, ze ktere se cte QR kod</b> (jmeno jako v <c>QrScannerConfig</c>,
        /// porovnava se <see cref="ARBot.Common.Vision.Qr.QrScanner.CameraMatches"/>, tedy „Right"
        /// sedi i na „Right 740112071021"). Prazdne = prvni kamera, ktera poslala snimek.
        ///
        /// <para>Proc: do 19. 9. 2026 stranka brala <b>prvni kameru ve slovniku</b>, tedy tu, ktera
        /// poslala snimek driv - na robotu levou - kdezto QR se cte z prave. Obsluha na soutezi
        /// pak podle obrazku na telefonu ukazovala kod leve kamere (zaznam
        /// <c>20260919-092933.rec</c>: levou kameru kod trefil v 09:30:04, pravou az 09:31:25).
        /// Stranka je jediny nahled, ktery je u robota v terenu k dispozici, takze co ukazuje, tomu
        /// se kod ukazuje.</para>
        /// </summary>
        public string PreferredCameraName { get; set; }

        /// <summary>Snimek vychozi kamery — volat pod <c>gate</c>.</summary>
        private CameraFrame VychoziKamera()
        {
            if (!string.IsNullOrWhiteSpace(PreferredCameraName))
                foreach (var kv in cameras)
                    if (ARBot.Common.Vision.Qr.QrScanner.CameraMatches(kv.Key, PreferredCameraName))
                        return kv.Value;
            foreach (var kv in cameras) return kv.Value;
            return null;
        }

        /// <summary>
        /// Jak stara smi byt zprava od motoru, aby se z ni jeste cetl stav nouzoveho zastaveni [s].
        /// Tyz prah jako „ticho senzoru" na strance; motory hlasi radove desetkrat za sekundu,
        /// takze 3 s je velmi volne.
        /// </summary>
        public const double MotorFreshSec = 3;

        /// <summary>
        /// Jak stary smi byt lokalni plan, aby se jeste kreslil [s]. Planuje se nekolikrat za
        /// sekundu, takze 2 s je volne - a zaroven to znamena, ze po konci mise plan z obrazku
        /// ZMIZI. Zustat by nesmel: „co se robot chysta udelat" musi byt pravda, jinak by nahled
        /// ukazoval umysl, ktery uz neplati.
        /// </summary>
        public const double PlanFreshSec = 2;

        /// <summary>Totez pro trasu globalni navigace [s] - ta chodi jednou za 2 s, takze prah
        /// musi byt radove delsi nez u planu.</summary>
        public const double RouteFreshSec = 10;

        /// <summary>
        /// <c>null</c> = misi lze vybrat; jinak <b>duvod</b>, proc ne. Duvod je podstatny: obsluze
        /// u robota se nesmi jen zesednout tlacitko, musi vedet, co ma udelat.
        ///
        /// <para><b>Vyhodnocuje se i na serveru</b>, ne jen v JavaScriptu — klientska kontrola je
        /// pohodli, tahle je pojistka.</para>
        /// </summary>
        public string MissionBlockedReason()
        {
            lock (gate)
            {
                if (!AwaitingMission) return "mise uz bezi (zmena vyzaduje zastaveni)";
                if (!StavMotoruZnamy())
                    return "motory nehlasi stav - misi nelze vybrat";
                if (!motors.IsEmergencyStop) return "nejdriv stiskni nouzove zastaveni";
                return null;
            }
        }

        /// <summary>Posledni stav kalibrace magnetometru; <c>null</c> pri jine misi.</summary>
        public MagCalMsg MagCal { get { lock (gate) return magCal; } }

        /// <summary>
        /// <c>null</c> = kalibraci lze zapsat do senzoru; jinak <b>duvod</b>, proc ne.
        ///
        /// <para>Dve podminky: <b>hotove pokryti a pouzitelne prolozeni</b> (jinak by se zapsala
        /// nehotova kalibrace) a <b>drzene nouzove zastaveni</b> (do senzoru se nezapisuje, kdyz
        /// robot muze jet). Tataz zasada i tyz mechanismus jako
        /// <see cref="MissionBlockedReason"/>.</para>
        ///
        /// <para>⚠️ Duvod je podstatny, ne kosmeticky: obsluze u robota se nesmi jen zesednout
        /// tlacitko, musi vedet, co ma udelat. A ⚠️ <b>vyhodnocuje se na serveru</b> — skryte
        /// tlacitko neni pojistka.</para>
        ///
        /// <para>Viz doc/plan-vn100-kalibrace.md.</para>
        /// </summary>
        public string MagCalWriteBlockedReason()
        {
            lock (gate)
            {
                if (magCal == null) return "mise magcal nebezi";
                if (magCal.Phase != (int)ARBot.Common.Missions.MagCalPhase.Ready)
                    return string.IsNullOrEmpty(magCal.Verdict)
                        ? "kalibrace jeste neni hotova"
                        : magCal.Verdict;
                return BezpecnostniBrana();
            }
        }

        /// <summary>
        /// Duvod, proc nelze zapsat <b>jen tvrde zelezo</b>; <c>null</c> = lze.
        ///
        /// <para>Proti <see cref="MagCalWriteBlockedReason"/> je slabsi jen v tom, co zada od
        /// <b>dat</b> (staci urcena koule, nezada se pokryti naklonu ani elipsoida).
        /// <b>Bezpecnostni cast je TATAZ</b> a je to zamer — proto se cte ze spolecne
        /// <see cref="BezpecnostniBrana"/>, aby se ty dve vetve nemohly rozejit.</para>
        /// </summary>
        public string MagCalHardIronWriteBlockedReason()
        {
            lock (gate)
            {
                if (magCal == null) return "mise magcal nebezi";
                if (!magCal.CanWriteHardIron)
                    return string.IsNullOrEmpty(magCal.Verdict)
                        ? "tvrde zelezo jeste neni zmerene"
                        : magCal.Verdict;
                return BezpecnostniBrana();
            }
        }

        /// <summary>
        /// Spolecna cast obou bran: <b>drzene nouzove zastaveni</b> a cerstvy stav motoru.
        /// Vola se pod <c>gate</c>.
        /// </summary>
        private string BezpecnostniBrana()
        {
            if (!StavMotoruZnamy())
                return "motory nehlasi stav - zapis nelze povolit";
            if (!motors.IsEmergencyStop) return "nejdriv stiskni nouzove zastaveni";
            return null;
        }

        /// <summary>
        /// Vime o stavu nouzoveho zastaveni neco <b>zmereneho</b>? Vola se pod <c>gate</c>.
        ///
        /// <para>Nestaci cerstvost: driver po chybe (odpojeny USB prevodnik, neparsovatelna
        /// odpoved) vyrabi kazdych 500 ms nahradni ramec, ktery je cerstvy a ma
        /// <c>IsEmergencyStop = true</c> — jenze to je fail-safe pro <b>ridici smycku</b>
        /// (at robot stoji), ne mereni tlacitka. Bez teto kontroly by se obe brany otevrely
        /// prave v okamziku, kdy o robotu nevime nic. Viz <c>IMotorState.HasMeasurement</c>.</para>
        /// </summary>
        private bool StavMotoruZnamy()
            => motors != null
            && motors.HasMeasurement
            && (TimeBase.Now - motorsAt).TotalSeconds <= MotorFreshSec;

        /// <summary>Jmena kamer, ze kterych uz snimek prisel (diagnostika a vyber vrstvy).</summary>
        public string[] CameraNames
        {
            get { lock (gate) { var k = new string[cameras.Count]; cameras.Keys.CopyTo(k, 0); return k; } }
        }

        /// <summary>
        /// Rekni, ze o snimky kamery ma nekdo zajem (vola server pri kazdem <c>/camera.jpg</c>,
        /// i kdyz snimek jeste neni - jinak by se prvni snimek nikdy nezkopiroval).
        /// </summary>
        public void NoteCameraInterest()
        {
            lock (gate) cameraInterest = TimeBase.Now;
        }

        // --- IMessageSink: bezi na vlakne producenta, MUSI byt neblokujici a skoupe na alokace. ---
        public void Post(Message msg)
        {
            if (msg == null) return;

            // Vek mereni: kazda zprava od senzoru (IMUState, GPSState, MotorStateBase, CameraFrame)
            // dedi ze SensorStateBase. Senzor, ktery hlasi OK a pritom uz nic neposila, je ta horsi
            // porucha - a bez tohohle by nebyla videt.
            if (msg is SensorStateBase)
            {
                string druh = msg is INamedMessage nm && !string.IsNullOrEmpty(nm.Name)
                    ? msg.GetType().Name + ":" + nm.Name
                    : msg.GetType().Name;

                // TimeBase, ne DateTime.Now - tou zakladnou meri cela aplikace (viz lastMeasurement).
                var kdy = TimeBase.Now;
                lock (gate) lastMeasurement[druh] = kdy;
            }

            switch (msg)
            {
                case CameraFrame cf: PostCamera(cf); return;
                case OccupancyGridMsg og: lock (gate) { grid = og; } return;
                case RobotStateMsg rs: PostState(rs); return;
                case GlobalNavMsg gn: lock (gate) { nav = gn; } return;
                case GPSState gs: lock (gate) { gps = gs; } return;
                case MissionMsg mm: lock (gate) { mission = mm; } return;
                case TrackMsg tm: lock (gate) { track = tm; } return;
                case FreeRunMsg fr: lock (gate) { freeRun = fr; } return;
                case LocalPlanMsg lp: lock (gate) { plan = lp; planAt = TimeBase.Now; } return;
                case GraphNavigationMsg gr: lock (gate) { route = gr; routeAt = TimeBase.Now; } return;
                case PerfMsg pm: lock (gate) { perf = pm; } return;
                case MagCalMsg mc: lock (gate) { magCal = mc; } return;
                case MotorStateBase ms: lock (gate) { motors = ms; motorsAt = TimeBase.Now; } return;
            }
        }

        private void PostCamera(CameraFrame cf)
        {
            // Bez zajmu se snimek ani nekopiruje - to je cely trik, jak nahled bez publika nic nestoji.
            lock (gate)
            {
                if ((TimeBase.Now - cameraInterest).TotalSeconds > CameraInterestSec) return;
            }

            long roztrzenoPred = framePool.TornDrops;
            var copy = framePool.Acquire(cf);
            if (copy == null && framePool.TornDrops > roztrzenoPred)
                return;   // kamera slot behem kopirovani prepisovala - jen tento snimek (verze slotu), dalsi projde
            if (copy == null)
            {
                // Drop je best-effort, ale NE ticho: presne tenhle stav (vycerpany pool) drzel
                // obraz zamrzly na prvnim snimku a hodinu se hledalo, proc se stranka neaktualizuje.
                lock (gate)
                {
                    if ((TimeBase.Now - lastPoolWarning).TotalSeconds >= 60)
                    {
                        lastPoolWarning = TimeBase.Now;
                        System.Diagnostics.Trace.WriteLine(
                            $"WebStatus: pool kopii snimku je vycerpany ({framePool.Capacity} slotu, "
                            + $"{framePool.InUseCount} obsazenych) -> snimek zahozen a NAHLED ZAMRZNE. "
                            + "Kapacita musi byt pocet kamer + 1.");
                    }
                }
                return;
            }

            string key = cf.Name ?? string.Empty;
            CameraFrame old = null;
            lock (gate)
            {
                cameras.TryGetValue(key, out old);
                cameras[key] = copy;
            }
            if (old != null) framePool.Release(old);   // vraceni do poolu mimo zamek
        }

        private void PostState(RobotStateMsg rs)
        {
            lock (gate)
            {
                state = rs;
                // Zprava verze 1 odometrii nenese (nuly) - pak aspon fuzovana poloha.
                if (rs.HasOdom) odometer.Add(rs.TimeStamp, rs.OdomX, rs.OdomY, rs.V);
                else odometer.Add(rs.TimeStamp, rs.X, rs.Y, rs.V);

                if (trail.Count == 0)
                {
                    trail.Add(new PlanViewPoint(rs.X, rs.Y));
                    return;
                }
                var last = trail[trail.Count - 1];
                double dx = rs.X - last.X, dy = rs.Y - last.Y;
                if (dx * dx + dy * dy < TrailMinStepM * TrailMinStepM) return;

                if (trail.Count >= TrailCapacity) trail.RemoveAt(0);
                trail.Add(new PlanViewPoint(rs.X, rs.Y));
            }
        }

        /// <summary>
        /// Nakresli pudorys z posledniho stavu. <c>null</c> = nepodarilo se.
        /// </summary>
        /// <param name="scaleBarM">Pozadovana delka meritkove usecky [m] - z ni se pocita vyrez
        /// (usecka je jeho ctvrtina, viz <see cref="PlanViewRenderer.SpanForScaleBar"/>). Stranka
        /// tim prepina priblizeni; nesmyslna hodnota spadne na 10 m.</param>
        public byte[] RenderPlanView(double scaleBarM = 10)
        {
            PlanViewInput input;
            lock (gate)
            {
                input = new PlanViewInput
                {
                    Grid = grid,
                    Network = ARBotRuntime.HasCurrent ? ARBotRuntime.Current.RoadNetwork : null,
                    Origin = ARBotRuntime.HasCurrent ? ARBotRuntime.Current.MapOrigin : null,
                    HasPose = state != null,
                    PoseX = state?.X ?? 0,
                    PoseY = state?.Y ?? 0,
                    PoseTheta = state?.Theta ?? 0,
                    Trail = trail.ToArray(),
                    LocalPlan = LocalPlanPoints(),
                    Route = RouteSegments(),
                    Zones = ZonesLocked(ARBotRuntime.HasCurrent ? ARBotRuntime.Current.MapOrigin : null),
                };

                // Mrkev: globalni navigace ji ma jako CarrotX/Y, mise FreeRun jako GoalX/Y.
                if (nav != null && nav.HasCarrot)
                {
                    input.HasCarrot = true; input.CarrotX = nav.CarrotX; input.CarrotY = nav.CarrotY;
                }
                else if (freeRun != null)
                {
                    input.HasCarrot = true; input.CarrotX = freeRun.GoalX; input.CarrotY = freeRun.GoalY;
                }
            }
            // Grid do svetove soustavy (u localframe=odom prevzorkovani; u world tentyz objekt).
            // Az ZA zamkem a jen pri kresleni - lini render: bez publika se neprevzorkovava.
            input.Grid = input.Grid?.InWorldFrame();
            return PlanViewRenderer.Render(input, new PlanViewOptions
            {
                SpanM = PlanViewRenderer.SpanForScaleBar(scaleBarM),
            });
        }

        /// <summary>
        /// <b>Zony, ktere ma robot dosahnout</b> [m, lokalni ENU] — mista mise i s dojezdovym
        /// polomerem; <c>null</c>, kdyz zadne nejsou nebo neni pocatek lokalni roviny.
        ///
        /// <para><b>Nac to je:</b> pri dohledu nad zavodem v terenu je z pudorysu potreba poznat,
        /// kam robot MUSI dojet — mrkev rika jen, kam miri v pristich metrech.</para>
        ///
        /// <para>Zdroj je <b>mise</b>, kdyz nejakou hlasi: <c>TrackMsg</c> nese cely seznam mist,
        /// <c>MissionMsg</c> depo / nakladku / vykladku. Teprve kdyz mise zadna mista nema
        /// (FreeRun, <c>goal=</c> z prikazove radky, bezni bez mise), kresli se <b>cil globalni
        /// navigace</b>. Ty dva zdroje se schvalne NEMICHAJI: cil navigace je totiz misto mise
        /// <b>prichycene na sit cest</b>, takze by vedle sebe vysly dve kruznice par metru od sebe
        /// a nikdo by nevedel, ktera je ta, na ktere zalezi.</para>
        ///
        /// <param name="origin">Pocatek lokalni ENU roviny (<c>ARBotRuntime.MapOrigin</c>);
        /// <c>null</c> = zony se nakreslit nedaji, protoze mista mise jsou v LLA.</param>
        /// </summary>
        public PlanViewZone[]? Zones(GeoReference origin)
        {
            lock (gate) return ZonesLocked(origin);
        }

        /// <summary>
        /// Telo <see cref="Zones"/>; volat jen pod <c>gate</c>.
        ///
        /// <para><b>Vyber zon delá <see cref="GoalZones"/></b> (od 14. 9. 2026), tady uz zbyva jen
        /// prevod LLA → lokalni ENU. Pravidla „kresli se PRICHYCENE misto" a „zdroje se nemichaji"
        /// si na sebe uz jednou dosahla, takze je nesmi mit dva pohledy kazdy po svem — World pohled
        /// v Avalonii kresli zony z tehoz vyberu.</para>
        /// </summary>
        private PlanViewZone[]? ZonesLocked(GeoReference origin)
        {
            if (origin == null) return null;

            var zony = GoalZones.Select(track, mission, nav);
            if (zony.Count == 0) return null;

            var vysledek = new PlanViewZone[zony.Count];
            for (int i = 0; i < zony.Count; i++)
            {
                var z = zony[i];
                var p = origin.ToLocal(z.LatRad, z.LonRad);
                vysledek[i] = new PlanViewZone(p.X, p.Y, z.RadiusM, z.Label, z.Active);
            }
            return vysledek;
        }

        /// <summary>
        /// Waypointy posledniho lokalniho planu jako lomena cara [m, world ENU]; <c>null</c>, kdyz
        /// plan neni, je stary (<see cref="PlanFreshSec"/>) nebo planovani neuspelo (bez uzlu).
        ///
        /// <para>Volat jen pod <c>gate</c>.</para>
        /// </summary>
        private PlanViewPoint[]? LocalPlanPoints()
        {
            var wp = plan?.WayPoints;
            if (wp == null || wp.Length < 2) return null;
            if ((TimeBase.Now - planAt).TotalSeconds > PlanFreshSec) return null;

            // Waypointy jsou v soustave lokalni vrstvy (localframe=), pudorys je ve svete.
            var t = plan.Transform;
            var body = new PlanViewPoint[wp.Length];
            for (int i = 0; i < wp.Length; i++)
            {
                var (x, y) = t.ToWorld(wp[i].X, wp[i].Y);
                body[i] = new PlanViewPoint(x, y);
            }
            return body;
        }

        /// <summary>
        /// Useky trasy globalni navigace [m, lokalni ENU]; <c>null</c>, kdyz trasa neni nebo je
        /// stara (<see cref="RouteFreshSec"/>).
        ///
        /// <para>Berou se jen hrany <b>trasy</b> (<c>Path</c>) - zprava nese i uzavrene a
        /// penalizovane hrany (<c>Collision</c> + <c>Graph</c>), a ty na pudorysu znamenaji neco
        /// jineho nez „tudy pojedu". Souradnice uz jsou v lokalnim ENU, prevod tedy zadny:
        /// plni je <c>GlobalNavigator.BuildRouteMessage</c>.</para>
        ///
        /// <para>Volat jen pod <c>gate</c>.</para>
        /// </summary>
        private PlanViewSegment[]? RouteSegments()
        {
            var g = route;
            if (g?.Edges == null || g.Vertexes == null || g.Edges.Count == 0) return null;
            if ((TimeBase.Now - routeAt).TotalSeconds > RouteFreshSec) return null;

            var useky = new List<PlanViewSegment>(g.Edges.Count);
            foreach (var e in g.Edges)
            {
                if (!e.Path) continue;
                if (e.From < 0 || e.To < 0 || e.From >= g.Vertexes.Count || e.To >= g.Vertexes.Count)
                    continue;
                var a = g.Vertexes[e.From];
                var b = g.Vertexes[e.To];
                useky.Add(new PlanViewSegment(a.X, a.Y, b.X, b.Y));
            }
            return useky.Count > 0 ? useky.ToArray() : null;
        }

        /// <summary>
        /// Zakoduje posledni snimek dane kamery do JPEG. <paramref name="cam"/> null nebo prazdne =
        /// prvni, ktera je k dispozici. <c>null</c> = zadny snimek (server vrati 204).
        ///
        /// <para><paramref name="layer"/> = <c>"prob"</c> posle misto RGB
        /// <see cref="CameraFrame.ImageProbability"/>, tedy <b>pravdepodobnost cesty z RGB</b> - to,
        /// co robot povazuje za cestu jeste pred fuzi do mapy (plni <c>CameraFrameProcessor</c>, cte
        /// <c>OccupancyIntegrator</c>). Je to <c>Image&lt;Gray&gt;</c> (step 1), takze do JPEG jde
        /// tymz kodekem bez prevodu. Cokoliv jineho = RGB.</para>
        ///
        /// <para>⚠️ <b>Pravdepodobnost se natahne na rozmer barevneho snimku.</b> Sit pocita ve
        /// <b>128×128</b>, ale pokryva cely snimek <b>640×480</b> (squash 4:3 → 1:1 je replika
        /// treninku, viz doc/semantic-segmentation.md). Bez natazeni ji stranka - kde ma
        /// <c>img{width:100%}</c>, tedy vysku z pomeru souboru - ukazuje jako ctverec, takze je
        /// scéna svisle natazena o tretinu a nesedi na to, co je videt v RGB vrstve
        /// (nalez 10. 9. 2026). Deje se to az tady, v obsluze pozadavku: <c>ImageProbability</c>
        /// se pro RIZENI cte v nativnim rozliseni a prevzorkovat ho do streamu by bylo horsi
        /// nez jen jinak nakreslit nahled.</para>
        /// </summary>
        public byte[] RenderCameraJpeg(string cam, string layer)
        {
            CameraFrame frame = null;
            lock (gate)
            {
                if (!string.IsNullOrEmpty(cam)) cameras.TryGetValue(cam, out frame);
                else frame = VychoziKamera();
            }
            if (frame == null) return null;

            bool prob = string.Equals(layer, "prob", StringComparison.OrdinalIgnoreCase);
            ARBot.Common.Common.Image img = prob ? frame.ImageProbability : frame.ImageRGB;
            if (img == null) return null;

            try
            {
                if (prob && frame.ImageRGB != null
                    && (img.Width != frame.ImageRGB.Width || img.Height != frame.ImageRGB.Height))
                {
                    var full = new Image<Gray>(frame.ImageRGB.Width, frame.ImageRGB.Height);
                    full.Resize(frame.ImageProbability);
                    img = full;
                }
                return ImageMsg.EncodeJpeg(img);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine($"WebStatus: kodovani snimku selhalo: {ex.Message}");
                return null;
            }
        }

        /// <summary>Stav jako JSON - tentyz obsah, jaky ma tabulka na strance.</summary>
        public string ToJson(bool running)
        {
            var sb = new StringBuilder(512);

            // ⚠️ Stav mise se cte PRED nasim zamkem, ne pod nim. Jeho vlastnosti (PhaseText,
            // WaitingFor, Elapsed) berou zamek MISE, takze sahat na ne s drzenym `gate` znamena
            // poradi zamku "WebStatus -> mise" - a mise publikuje zpravy, tedy drzi svuj zamek
            // a chce nas. Presne tak 17. 9. 2026 zatuhl runtime pri volbe mise. Snimek to poradi
            // rozplete: drzime vzdy jen jeden zamek. Viz doc/headless.md.
            var mise = NactiMisi();
            // Hlidac uvaznuti take PRED zamkem - ma vlastni zamek a poradi "WebStatus -> cizi
            // objekt" se tu uz jednou vymstilo (viz vyse).
            var stuck = Stuck();
            // Hlidac prokluzu taky PRED zamkem (vlastni zamek, viz vyse).
            var slip = Slip();
            // Hlidac rozchodu GPS s pozou taky PRED zamkem (vlastni zamek, viz vyse).
            var gpsDiv = GpsDivergence();
            // Hlidac svislice VPE taky PRED zamkem.
            var vpe = VpeTilt();
            // Hlidac biasu kompasu taky PRED zamkem (vlastni zamek).
            var bc = CompassBias();

            lock (gate)
            {
                sb.Append('{');
                sb.Append("\"running\":").Append(running ? "true" : "false");
                AppendHead(sb, mise, stuck, slip, gpsDiv, vpe, bc);
                Num(sb, "x", state?.X); Num(sb, "y", state?.Y); Num(sb, "theta", state?.Theta);
                Num(sb, "v", state?.V); Num(sb, "omega", state?.Omega);
                // Udaje planu jen z CERSTVEHO planu (jinak by po vypadku kamer zustala stara cisla)
                // a odstup jen skutecny: AlreadyAtGoal bez drahy nese double.MaxValue, ktery by se
                // v tabulce vypsal jako 309mistne cislo.
                bool planFresh = plan != null && (TimeBase.Now - planAt).TotalSeconds <= PlanFreshSec;
                Num(sb, "planLength", planFresh ? plan.LengthM : (double?)null);
                Num(sb, "clearance", planFresh && plan.MinClearanceM < 1e3 ? plan.MinClearanceM : (double?)null);
                Num(sb, "offRoute", nav?.OffRouteDist); Num(sb, "routeLength", nav?.RouteLengthM);
                Num(sb, "cpu", perf?.ProcessCpuPct);
                // Napeti baterie (median za 5 s) - vedle kvality GPS, tedy mezi udaji o stavu
                // robotu, ne pohybu. Neznamo (motory nehlasi) se nevypisuje vubec, ne jako 0.
                var bat = Battery();
                if (bat.HasValue && double.IsFinite(bat.Value.Volts))
                    sb.Append(",\"battery\":").Append(bat.Value.Volts.ToString("0.00", CultureInfo.InvariantCulture));
                // Udaje z BMS (hw-bms-jbd-driver) - jen kdyz je jeji mereni cerstve, jinak radky chybi.
                if (bat?.Bms is ARBot.Common.Devices.BmsState bmsMer)
                {
                    sb.Append(",\"batterySoc\":").Append(bmsMer.SocPercent.ToString(CultureInfo.InvariantCulture));
                    sb.Append(",\"batteryCurrent\":").Append(bmsMer.Current.ToString("0.0", CultureInfo.InvariantCulture));
                    if (bmsMer.CellVoltages.Length > 0)
                        Str(sb, "batteryCells", string.Format(CultureInfo.InvariantCulture,
                            "{0:0.000}–{1:0.000} V (Δ {2:0} mV)", bmsMer.CellMinV, bmsMer.CellMaxV,
                            (bmsMer.CellMaxV - bmsMer.CellMinV) * 1000));
                    if (double.IsFinite(bmsMer.TempMaxC))
                        sb.Append(",\"batteryTemp\":").Append(bmsMer.TempMaxC.ToString("0.0", CultureInfo.InvariantCulture));
                    Str(sb, "batteryAh", string.Format(CultureInfo.InvariantCulture,
                        "{0:0.0} / {1:0.0} Ah, {2} cyklů", bmsMer.RemainingAh, bmsMer.NominalAh, bmsMer.Cycles));
                }
                AppendGps(sb);
                // Median rozdilu GPS - poza za okno hlidace (lok-gps-rozchod-s-pozou): ukazuje se
                // i bez alarmu, aby obsluha videla, jak blizko prahu je.
                if (gpsDiv.HasValue && gpsDiv.Value.Valid)
                    Num(sb, "gpsRozchod", Math.Round(gpsDiv.Value.DistM, 1));
                // Bias kompasu ze stavu fuze (jen s ekfcompassbias=true) i bez alarmu, aby obsluha
                // videla, jak daleko je od prahu 15°. Pocet vyrazenych kurzu jen, kdyz nejaky byl.
                if (bc.HasValue && bc.Value.Valid)
                {
                    Num(sb, "compassBias", Math.Round(bc.Value.BiasDeg, 1));
                    Num(sb, "compassBiasStd", Math.Round(bc.Value.StdDeg, 1));
                    if (bc.Value.DroppedHeadings > 0)
                        sb.Append(",\"compassDropped\":").Append(bc.Value.DroppedHeadings);
                }
                if (perf != null) sb.Append(",\"missedTicks\":").Append(perf.MissedTicks);
                if (mission != null)
                {
                    // Faze a uplynuly cas jsou v hlavicce (a to i pro FreeRun, ktery MissionMsg
                    // neposila) - tady zustava jen to, co jinde neni.
                    Str(sb, "missionCode", mission.AcceptedCodeText);
                    Str(sb, "missionAbort", mission.AbortReason);
                    // Zamitnuty kod a PROC. Do 19. 9. 2026 stranka ukazovala jen "ceka se na QR kod",
                    // i kdyz se kod cetl 10x za sekundu a mise ho pokazde zamitla (soutez, cil
                    // 50.1038082,14.4240751: "na cil nevede po siti zadna trasa") - obsluha si
                    // myslela, ze se kod NECTE. Kod, ktery se precetl a neprosel, je jina porucha
                    // nez kod, ktery kamera nevidi, a stranka je jediny nahled v terenu.
                    if (mission.CodesRead > 0)
                        Str(sb, "missionCodes", $"precteno {mission.CodesRead}x, zamitnuto {mission.CodesRejected}x");
                    if (!string.IsNullOrEmpty(mission.RejectReason))
                        Str(sb, "missionReject", $"{mission.RejectReason} [{mission.RejectedCodeText}]");
                }
                if (freeRun != null)
                {
                    sb.Append(",\"corridor\":").Append(freeRun.FromCorridor ? "true" : "false");
                    Num(sb, "corridorWidth", freeRun.Width);
                    Num(sb, "lateral", freeRun.Lateral);
                }
                // Jmena kamer pod tymz zamkem - property CameraNames by brala zamek znovu.
                if (cameras.Count > 0)
                {
                    var jmena = new string[cameras.Count];
                    cameras.Keys.CopyTo(jmena, 0);
                    Str(sb, "cameras", string.Join(",", jmena));
                    // Ktera z nich je na obrazku - a je to tataz, ze ktere se cte QR (viz
                    // PreferredCameraName). Obsluha tak vi, ktere kamere kod ukazat.
                    Str(sb, "cameraShown", VychoziKamera()?.Name);
                }

                AppendSensors(sb);
                sb.Append('}');
            }
            return sb.ToString();

            void Num(StringBuilder b, string name, double? v)
            {
                if (v.HasValue) b.Append(",\"").Append(name).Append("\":").Append(Fmt(v.Value));
            }
            void Str(StringBuilder b, string name, string v)
            {
                if (!string.IsNullOrEmpty(v))
                    b.Append(",\"").Append(name).Append("\":\"")
                     .Append(v.Replace("\\", "\\\\").Replace("\"", "\\\"")).Append('"');
            }
        }

        /// <summary>
        /// <b>Hlavicka stranky</b> do JSON (klic <c>head</c>): verze binarky, datum buildu, mise,
        /// jeji faze a na co ceka, doba behu aplikace a systemovy cas.
        ///
        /// <para><b>Nacpak to je:</b> ze stranky musi jit poznat, <b>ktera binarka</b> na robotu bezi
        /// (nasazuje se casto a z rozpracovane kopie), jestli se proces mezitim nerestartoval
        /// (doba behu) a proc se nic nedeje (na co mise ceka). Viz doc/plan-headless-provoz.md.</para>
        ///
        /// <para>Mise se cte ze <b>ziveho</b> objektu (<see cref="ARBotRuntime.CurrentMission"/>),
        /// ne ze zpravy: stav je videt hned, jeste nez prijde prvni <c>MissionMsg</c>, a plati
        /// stejne pro obe mise. Na <c>ARBotRuntime.Current</c> se saha jen pres <c>HasCurrent</c> -
        /// cteni te vlastnosti by runtime jinak zalozilo.</para>
        ///
        /// <para><b>Casy:</b> doba behu je z <see cref="TimeBase.Uptime"/> (monotonni, bez skoku
        /// NTP), zatimco <c>now</c> je <b>systemovy</b> cas - jediny udaj, kde je spravne
        /// <c>DateTime.Now</c>, protoze je to kalendarni cas pro cloveka (viz CLAUDE.md).</para>
        /// </summary>
        private void AppendHead(StringBuilder sb, MiseSnimek mise, ARBot.Common.Diagnostics.StuckReading? stuck,
                                ARBot.Common.Diagnostics.WheelSlipReading? slip = null,
                                ARBot.Common.Diagnostics.GpsDivergenceReading? gpsDiv = null,
                                ARBot.Common.Diagnostics.VpeTiltReading? vpe = null,
                                ARBot.Common.Diagnostics.CompassBiasGuardReading? bc = null)
        {
            var b = BuildInfo.Current;
            sb.Append(",\"head\":{");
            sb.Append("\"version\":\"").Append(Escape(b.IsDev ? b.Version + "-dev" : b.Version)).Append('"');
            if (b.GitHash.Length > 0)
                sb.Append(",\"git\":\"").Append(Escape(b.GitHash + (b.IsDirty ? "-dirty" : string.Empty))).Append('"');
            if (b.BuildTimeUtc.HasValue)
                sb.Append(",\"build\":\"")
                  .Append(b.BuildTimeUtc.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture))
                  .Append(" UTC\"");

            sb.Append(",\"uptime\":").Append(Fmt(TimeBase.Uptime.TotalSeconds));
            sb.Append(",\"now\":\"").Append(DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture)).Append('"');

            if (!mise.Je)
            {
                sb.Append(",\"mission\":\"\"");
                // Zadana mise, ktera NEVZNIKLA, neni „zadna mise": obsluha musi videt, ze se neco
                // pokazilo a proc - v terenu ma jen tuhle stranku, ne journal.
                if (!string.IsNullOrEmpty(mise.Nezalozena))
                    sb.Append(",\"missionFailed\":\"").Append(Escape(mise.Nezalozena)).Append('"');
            }
            else
            {
                sb.Append(",\"mission\":\"").Append(Escape(mise.Nazev)).Append('"');
                sb.Append(",\"phase\":\"").Append(Escape(mise.Faze)).Append('"');
                sb.Append(",\"missionElapsed\":").Append(Fmt(mise.Uplynulo.TotalSeconds));

                // Prazdny retezec u "neceka se na nic" je zamer: stranka pak radek vubec neukaze,
                // misto aby psala "ceka se na: nic".
                if (mise.Ceka.Length > 0) sb.Append(",\"waiting\":\"").Append(Escape(mise.Ceka)).Append('"');

                AppendMissionDistance(sb, mise.Uplynulo);
            }

            // Okamzita rychlost do hlavicky - v tabulce dole je taky, ale tam ji obsluha s mobilem
            // nevidi. Fuzovana v [m/s], zaporna = couva.
            if (state != null && double.IsFinite(state.V))
                sb.Append(",\"speed\":").Append(state.V.ToString("0.00", CultureInfo.InvariantCulture));

            // ZAZNAM do hlavicky: kam se nahrava a kolik uz je zapsano (rostouci cislo = zapis bezi),
            // nebo proc se nenahrava. Obsluha v terenu ma jen tuhle stranku.
            var rec = Record();
            if (rec.HasValue)
            {
                if (!string.IsNullOrEmpty(rec.Value.Path))
                {
                    sb.Append(",\"record\":\"").Append(Escape(rec.Value.Path)).Append('"');
                    sb.Append(",\"recordMB\":")
                      .Append((rec.Value.Bytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture));
                }
                else
                {
                    sb.Append(",\"recordOff\":\"").Append(Escape(rec.Value.NoRecordReason ?? "bez záznamu")).Append('"');
                    if (rec.Value.Failed) sb.Append(",\"recordFailed\":true");
                }
            }

            // VAROVANI BATERIE do hlavicky - tam obsluha s mobilem kouka, tabulka je az dole.
            // S BMS v procentech (batwarnsoc=), bez ni v napeti z motoru (batwarn=).
            var bat = Battery();
            if (bat.HasValue && bat.Value.Level == ARBot.Common.Diagnostics.BatteryLevel.Low)
            {
                string text = bat.Value.Bms is ARBot.Common.Devices.BmsState bl
                    ? string.Format(CultureInfo.InvariantCulture, "{0} % (práh {1:0} %)", bl.SocPercent, BatteryWarnSoc())
                    : string.Format(CultureInfo.InvariantCulture, "{0:0.0} V (práh {1:0.0} V)", bat.Value.Volts, BatteryWarnVolts());
                sb.Append(",\"batteryLow\":\"").Append(Escape(text)).Append('"');
            }
            // Zasah ochrany BMS (napr. mraz pri nabijeni) - cervene, s duvodem. "Odpojene vybijeni"
            // se neukazuje: s rozepnutym vybijenim nema Orange Pi napajeni (plan-bms-jbd.md).
            if (bat?.Bms is ARBot.Common.Devices.BmsState bp && bp.Protection != ARBot.Common.Devices.BmsProtection.None)
                sb.Append(",\"bmsProtection\":\"")
                  .Append(Escape(ARBot.Common.Devices.BmsProtectionText.Popis(bp.Protection))).Append('"');

            // ROBOT STOJI PRI JIZDE (hlidac uvaznuti): v hlavicce, protoze navigace i mise v tu chvili
            // hlasi "jede" a obsluha s mobilem jinak nepozna, ze ceka zbytecne. Text sklada C#
            // (tentyz jde do Trace), stranka jen vybarvi: 1 = stoji (oranzove), 2 = UVAZL (cervene).
            if (stuck.HasValue && stuck.Value.Level != ARBot.Common.Diagnostics.StuckLevel.None)
            {
                sb.Append(",\"stuck\":\"").Append(Escape(stuck.Value.Text)).Append('"');
                sb.Append(",\"stuckLevel\":").Append((int)stuck.Value.Level);
            }

            // PROKLUZ KOL (hlidac prokluzu): otaceni z kol nesouhlasi s gyrem - kola hrabou, smyk,
            // nebo s robotem nekdo otaci rukou. Probihajici oranzove, nedavno skonceny (do 30 s)
            // jen jako informace - epizoda trva typicky 1-2 s a stranka se obnovuje po sekunde.
            // Text sklada C# (WheelSlipDetector), stranka jen vybarvi.
            if (slip.HasValue && slip.Value.Text.Length > 0)
            {
                sb.Append(",\"slip\":\"").Append(Escape(slip.Value.Text)).Append('"');
                if (slip.Value.Recent) sb.Append(",\"slipRecent\":true");
            }

            // GPS NESOUHLASI S POZOU (hlidac rozchodu): median rozdilu fix - poza drzi nad prahem.
            // S gpsposstd=30 GPS pozu skoro netahne, takze jizda po soubezne ulici nebo drift
            // odometrie by jinak nebyly videt (lok-gps-rozchod-s-pozou). Text sklada C#, stranka
            // jen vybarvi oranzove.
            if (gpsDiv.HasValue && gpsDiv.Value.Active && gpsDiv.Value.Text.Length > 0)
                sb.Append(",\"gpsDiv\":\"").Append(Escape(gpsDiv.Value.Text)).Append('"');

            // SVISLICE VPE (hlidac, jen s vpewatch=true): trida jina nez OK oranzove. Text sklada C#.
            if (vpe.HasValue && vpe.Value.Valid && vpe.Value.Text.Length > 0)
                sb.Append(",\"vpeTilt\":\"").Append(Escape(vpe.Value.Text)).Append('"');

            // BIAS KOMPASU (alarm, jen s ekfcompassbias=true): kompas a GPS kurz/koridor si odporuji.
            // S pojistkou je kompas mimo fuzi (oranzove - pojistka zasahla), bez ni cervene, protoze
            // fuze se pak ridi kompasem, o kterem se vi, ze je vedle. Text sklada C#.
            if (bc.HasValue && bc.Value.Alarm && !string.IsNullOrEmpty(bc.Value.Text))
            {
                sb.Append(",\"compassAlarm\":\"").Append(Escape(bc.Value.Text)).Append('"');
                if (!bc.Value.Dropping) sb.Append(",\"compassAlarmNoDrop\":true");
            }

            AppendMissionPick(sb);
            AppendMagCal(sb);
            sb.Append('}');
        }

        /// <summary>
        /// <b>Ujeto v misi a prumerna rychlost</b> do hlavicky (klice <c>missionDist</c> [m],
        /// <c>missionAvg</c> [m/s] = draha / doba mise, <c>missionMovingAvg</c> [m/s] = draha / cas
        /// v pohybu). Vola se pod <c>gate</c>.
        ///
        /// <para>Dva prumery schvalne: doba mise zahrnuje i stani (servisni okna Robotouru, cekani
        /// na fix, drzene zastaveni), takze prumer pres ni rika „jak rychle mise postupuje",
        /// kdezto prumer v pohybu „jak rychle robot jede". Ten druhy se ukazuje az po 1 s jizdy,
        /// jinak by z drobku vysel nesmysl.</para>
        ///
        /// <para>Zacatek mise je <c>posledni vzorek − Elapsed</c> — oba casy jsou z hodin dat
        /// (razitka zprav), takze se nemichaji zakladny. Dokud mise nezacala (<c>Elapsed</c> 0),
        /// nevypisuje se nic.</para>
        /// </summary>
        private void AppendMissionDistance(StringBuilder sb, TimeSpan uplynulo)
        {
            double sec = uplynulo.TotalSeconds;
            if (!(sec > 0) || odometer.LastTime == default) return;

            var r = odometer.Since(odometer.LastTime - uplynulo);
            sb.Append(",\"missionDist\":").Append(r.DistanceM.ToString("0.0", CultureInfo.InvariantCulture));
            sb.Append(",\"missionAvg\":").Append((r.DistanceM / sec).ToString("0.00", CultureInfo.InvariantCulture));
            if (r.MovingSec >= 1)
                sb.Append(",\"missionMovingAvg\":")
                  .Append((r.DistanceM / r.MovingSec).ToString("0.00", CultureInfo.InvariantCulture));
            // Mise starsi nez historie pocitadla (12 h) - cislo je podhodnocene a stranka to musi rict.
            if (r.Truncated) sb.Append(",\"missionDistTruncated\":true");
        }

        /// <summary>
        /// Do hlavicky to, co potrebuje <b>vyber mise</b>: jestli se ceka na volbu, ktere mise jsou
        /// na vyber, stav nouzoveho zastaveni a pripadny duvod, proc vybirat nejde.
        ///
        /// <para>Seznam misi se bere z <b>registru parametru</b>
        /// (<c>ParamRegistry.Mission.Def.AllowedValues</c>), takze nova mise se objevi na strance
        /// tim, ze se prida do registru — zadny druhy seznam, ktery by se rozesel.</para>
        ///
        /// <para><c>virtualhw</c> rika strance, jestli ma ukazat prepinac <b>virtualniho</b>
        /// nouzoveho zastaveni. Se skutecnym hardwarem se neukazuje a server ho odmita: dalkove
        /// ovladani stopu na skutecnem robotu je presne to, co tu nikdy nesmi byt.</para>
        /// </summary>
        /// <summary>
        /// Blok kalibrace magnetometru. Poradi udaju je zamerne: <b>nejdriv pokyn</b>
        /// (<c>magcalVerdict</c>, co udelat dal), pak cisla. Obsluha stoji u robota a potrebuje
        /// vedet, co ma delat, ne diagnozu. Viz doc/plan-vn100-kalibrace.md.
        /// </summary>
        private void AppendMagCal(StringBuilder sb)
        {
            MagCalMsg m;
            lock (gate) m = magCal;
            if (m == null) return;

            sb.Append(",\"magcal\":{");
            sb.Append("\"verdict\":\"").Append(Escape(m.Verdict ?? string.Empty)).Append('"');
            sb.Append(",\"missing\":\"").Append(Escape(m.MissingText ?? string.Empty)).Append('"');
            sb.Append(",\"azimuths\":").Append(m.FilledAzimuthBins);
            sb.Append(",\"azimuthBins\":")
              .Append(ARBot.Common.Calibration.MagCalThresholds.AzimuthBins);
            sb.Append(",\"tilts\":").Append(m.TiltGroups);
            sb.Append(",\"tilted\":").Append(m.TiltedGroups);
            sb.Append(",\"opposite\":").Append(m.HasOppositeTilts ? "true" : "false");
            sb.Append(",\"samples\":").Append(m.Samples);
            sb.Append(",\"condition\":").Append(Fmt(m.Condition));
            sb.Append(",\"sdMag\":").Append(Fmt(m.SdMagnitudeG));
            sb.Append(",\"sdIncl\":").Append(Fmt(m.SdInclinationDeg));
            sb.Append(",\"brefG\":").Append(Fmt(m.BRefG));
            sb.Append(",\"vnwrg23\":\"").Append(Escape(m.Vnwrg23 ?? string.Empty)).Append('"');
            sb.Append(",\"sphereSd\":").Append(Fmt(m.SphereSdMagnitudeG));
            sb.Append(",\"sphereVnwrg23\":\"")
              .Append(Escape(m.SphereVnwrg23 ?? string.Empty)).Append('"');

            // Mrizka pokryti - to hlavni, co obsluha na strance potrebuje: kde uz byla
            // a kam jeste musi robota natocit.
            sb.Append(",\"grid\":[");
            var g = m.Grid ?? System.Array.Empty<int[]>();
            for (int i = 0; i < g.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append('[');
                var r = g[i] ?? System.Array.Empty<int>();
                for (int j = 0; j < r.Length; j++)
                {
                    if (j > 0) sb.Append(',');
                    sb.Append(r[j].ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
                sb.Append(']');
            }
            sb.Append(']');
            sb.Append(",\"rowLabels\":[");
            for (int i = 0; i < ARBot.Common.Calibration.MagCalCoverage.RowLabels.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append('"').Append(Escape(ARBot.Common.Calibration.MagCalCoverage.RowLabels[i])).Append('"');
            }
            sb.Append(']');
            sb.Append(",\"next\":").Append(ARBot.Common.Calibration.MagCalCoverage.NextRow(m.Grid));
            sb.Append(",\"written\":").Append(
                m.Phase == (int)ARBot.Common.Missions.MagCalPhase.Written ? "true" : "false");
            sb.Append(",\"row\":").Append(m.CurrentRow);
            sb.Append(",\"bin\":").Append(m.CurrentAzimuthBin);
            sb.Append(",\"tiltDeg\":").Append(Fmt(m.CurrentTiltDeg));
            sb.Append(",\"minPerBin\":").Append(ARBot.Common.Calibration.MagCalThresholds.MinPerAzimuthBin);
            sb.Append(",\"minTiltDeg\":")
              .Append(Fmt(ARBot.Common.Calibration.MagCalThresholds.MinTiltDeg));

            // Duvod, PROC nelze zapsat - bez nej by obsluha videla jen sede tlacitko.
            string duvod = MagCalWriteBlockedReason();
            sb.Append(",\"canWrite\":").Append(duvod == null ? "true" : "false");
            if (duvod != null)
                sb.Append(",\"writeBlocked\":\"").Append(Escape(duvod)).Append('"');

            // ... a totez pro castecny zapis (jen tvrde zelezo).
            string duvodHi = MagCalHardIronWriteBlockedReason();
            sb.Append(",\"canWriteHardIron\":").Append(duvodHi == null ? "true" : "false");
            if (duvodHi != null)
                sb.Append(",\"hardIronBlocked\":\"").Append(Escape(duvodHi)).Append('"');
            sb.Append('}');
        }

        /// <summary>
        /// Zdroj duvodu <b>drzenych zastaveni</b> (<c>StopHold</c>). Vychozi cte z bezici ridici
        /// smycky; test si podstrci vlastni (stejny sev jako <see cref="PowerOffAvailable"/>).
        ///
        /// <para>Cte se ze ZIVEHO objektu, ne ze zprav: <c>DriveCommandMsg</c> nese jen priznak,
        /// protoze texty by se v ni opakovaly 10x za sekundu.</para>
        /// </summary>
        public Func<System.Collections.Generic.IReadOnlyList<string>> HoldReasonsSource { get; set; }
            = HoldReasonsZRuntime;

        /// <summary>
        /// Zdroj stavu <b>baterie</b> (<see cref="ARBot.Common.Diagnostics.BatteryMonitor"/>). Vychozi
        /// cte tentyz objekt, ktery hlasi prechody do Trace - stranka a Trace se tak nerozejdou; test
        /// si podstrci vlastni. Viz prov-baterie-na-strance.
        /// </summary>
        public Func<ARBot.Common.Diagnostics.BatteryMonitor> BatterySource { get; set; } = BatteryZRuntime;

        private static ARBot.Common.Diagnostics.BatteryMonitor BatteryZRuntime()
            => ARBotRuntime.HasCurrent ? ARBotRuntime.Current.Battery : null;

        /// <summary>
        /// Zdroj hlidace <b>uvaznuti</b> (<see cref="ARBot.Common.Diagnostics.StuckMonitor"/>). Vychozi
        /// cte tentyz objekt, ktery hlasi do Trace; test si podstrci vlastni. Viz nav-uvaznuti-neohlasene.
        /// </summary>
        public Func<ARBot.Common.Diagnostics.StuckMonitor> StuckSource { get; set; } = StuckZRuntime;

        private static ARBot.Common.Diagnostics.StuckMonitor StuckZRuntime()
            => ARBotRuntime.HasCurrent ? ARBotRuntime.Current.Stuck : null;

        /// <summary>Stav hlidace uvaznuti, nebo <c>null</c> (zadny hlidac). Nesmi shodit stranku.</summary>
        private ARBot.Common.Diagnostics.StuckReading? Stuck()
        {
            try
            {
                return StuckSource?.Invoke()?.Read();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine("WebStatus: cteni hlidace uvaznuti selhalo: " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// Zdroj hlidace <b>prokluzu kol</b> (<see cref="ARBot.Common.Diagnostics.WheelSlipMonitor"/>).
        /// Vychozi cte tentyz objekt, ktery hlasi do Trace; test si podstrci vlastni. Viz lok-fuze-rucni-otoceni.
        /// </summary>
        public Func<ARBot.Common.Diagnostics.WheelSlipMonitor> SlipSource { get; set; } = SlipZRuntime;

        private static ARBot.Common.Diagnostics.WheelSlipMonitor SlipZRuntime()
            => ARBotRuntime.HasCurrent ? ARBotRuntime.Current.Slip : null;

        /// <summary>Stav hlidace prokluzu, nebo <c>null</c> (zadny hlidac). Nesmi shodit stranku.</summary>
        private ARBot.Common.Diagnostics.WheelSlipReading? Slip()
        {
            try
            {
                return SlipSource?.Invoke()?.Read();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine("WebStatus: cteni hlidace prokluzu selhalo: " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// Zdroj hlidace <b>rozchodu GPS s pozou</b> (<see cref="ARBot.Common.Diagnostics.GpsDivergenceMonitor"/>).
        /// Vychozi cte tentyz objekt, ktery hlasi do Trace; test si podstrci vlastni. Viz lok-gps-rozchod-s-pozou.
        /// </summary>
        public Func<ARBot.Common.Diagnostics.GpsDivergenceMonitor> GpsDivergenceSource { get; set; } = GpsDivergenceZRuntime;

        private static ARBot.Common.Diagnostics.GpsDivergenceMonitor GpsDivergenceZRuntime()
            => ARBotRuntime.HasCurrent ? ARBotRuntime.Current.GpsDivergence : null;

        /// <summary>Stav hlidace rozchodu GPS, nebo <c>null</c> (zadny hlidac). Nesmi shodit stranku.</summary>
        private ARBot.Common.Diagnostics.GpsDivergenceReading? GpsDivergence()
        {
            try
            {
                return GpsDivergenceSource?.Invoke()?.Read();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine("WebStatus: cteni hlidace rozchodu GPS selhalo: " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// Zdroj hlidace <b>svislice VPE</b> (<see cref="ARBot.Common.Diagnostics.VpeTiltMonitor"/>, jen s
        /// <c>vpewatch=true</c>). Test si podstrci vlastni.
        /// </summary>
        public Func<ARBot.Common.Diagnostics.VpeTiltMonitor> VpeTiltSource { get; set; } = VpeTiltZRuntime;

        private static ARBot.Common.Diagnostics.VpeTiltMonitor VpeTiltZRuntime()
            => ARBotRuntime.HasCurrent ? ARBotRuntime.Current.VpeTilt : null;

        /// <summary>
        /// Zdroj hlidace a pojistky <b>biasu kompasu</b> (<see cref="ARBot.Common.Diagnostics.CompassBiasGuard"/>,
        /// jen s <c>ekfcompassbias=true</c>). Vychozi cte tentyz objekt, ktery rozhoduje ve fuzi; test si
        /// podstrci vlastni. Viz doc/plan-ekf-chyby-senzoru.md, faze 2.
        /// </summary>
        public Func<ARBot.Common.Diagnostics.CompassBiasGuard> CompassBiasSource { get; set; } = CompassBiasZRuntime;

        private static ARBot.Common.Diagnostics.CompassBiasGuard CompassBiasZRuntime()
            => ARBotRuntime.HasCurrent ? ARBotRuntime.Current.CompassBiasGuard : null;

        /// <summary>Stav hlidace biasu kompasu, nebo <c>null</c>. Nesmi shodit stranku.</summary>
        private ARBot.Common.Diagnostics.CompassBiasGuardReading? CompassBias()
        {
            try
            {
                return CompassBiasSource?.Invoke()?.Read();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine("WebStatus: cteni hlidace biasu kompasu selhalo: " + ex.Message);
                return null;
            }
        }

        /// <summary>Stav hlidace svislice VPE, nebo <c>null</c>. Nesmi shodit stranku.</summary>
        private ARBot.Common.Diagnostics.VpeTiltReading? VpeTilt()
        {
            try
            {
                return VpeTiltSource?.Invoke()?.Read();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine("WebStatus: cteni hlidace svislice VPE selhalo: " + ex.Message);
                return null;
            }
        }

        /// <summary>Odecet baterie, nebo <c>null</c> (zadny monitor). Nesmi shodit stranku.</summary>
        private ARBot.Common.Diagnostics.BatteryReading? Battery()
        {
            try
            {
                return BatterySource?.Invoke()?.Read();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine("WebStatus: cteni baterie selhalo: " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// Stav zaznamu pro hlavicku: cesta, kam se OPRAVDU nahrava, a pocet zapsanych bajtu
        /// (rostouci velikost = zapis bezi), nebo duvod, proc se nenahrava, a jestli je to porucha.
        /// </summary>
        public readonly record struct RecordInfo(string Path, long Bytes, string NoRecordReason, bool Failed);

        /// <summary>
        /// Zdroj stavu zaznamu. Vychozi cte bezici runtime; test si podstrci vlastni. Do 6. 10. 2026
        /// stranka o nahravani nemela ani slovo a beh bez zaznamu byl v terenu k nerozeznani od behu
        /// se zaznamem (prov-zaznam-nevidet-ze-nebezi).
        /// </summary>
        public Func<RecordInfo?> RecordSource { get; set; } = RecordZRuntime;

        private static RecordInfo? RecordZRuntime()
        {
            if (!ARBotRuntime.HasCurrent) return null;
            var r = ARBotRuntime.Current;
            if (r.RecordPath == null && r.NoRecordReason == null) return null;   // runtime nebezi v Run
            return new RecordInfo(r.RecordPath, r.RecordBytes, r.NoRecordReason, r.RecordFailed);
        }

        private RecordInfo? Record()
        {
            try { return RecordSource?.Invoke(); }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine("WebStatus: cteni stavu zaznamu selhalo: " + ex.Message);
                return null;
            }
        }

        /// <summary>Prah varovani baterie [V] z monitoru (pro text varovani), nebo NaN.</summary>
        private double BatteryWarnVolts()
        {
            try { return BatterySource?.Invoke()?.WarnVolts ?? double.NaN; }
            catch { return double.NaN; }
        }

        /// <summary>Prah varovani podle BMS [%] z monitoru (pro text varovani), nebo NaN.</summary>
        private double BatteryWarnSoc()
        {
            try { return BatterySource?.Invoke()?.WarnSocPercent ?? double.NaN; }
            catch { return double.NaN; }
        }

        private static System.Collections.Generic.IReadOnlyList<string> HoldReasonsZRuntime()
            => ARBotRuntime.HasCurrent ? ARBotRuntime.Current.Navigator?.ControlLoop?.HoldReasons : null;

        /// <summary>Duvody drzeni, nebo <c>null</c>. Nesmi shodit stranku - proto <c>try</c>.</summary>
        private System.Collections.Generic.IReadOnlyList<string> HoldReasons()
        {
            try
            {
                return HoldReasonsSource?.Invoke();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine("web: cteni drzenych zastaveni selhalo: " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// Zdroj stavu mise pro test; <c>null</c> (vychozi) = bezici runtime
        /// (<see cref="ARBotRuntime.CurrentMission"/>). Tentyz sev jako <see cref="BatterySource"/>.
        /// </summary>
        public Func<ARBot.Common.Missions.IMissionStatus> MissionSource { get; set; }

        /// <summary>
        /// Snimek stavu mise porizeny <b>mimo nas zamek</b> — viz <see cref="ToJson"/>.
        /// Retezce nikdy nejsou <c>null</c>, aby se s nimi dalo pracovat pod zamkem bez dalsich
        /// dotazu na misi.
        /// </summary>
        private readonly struct MiseSnimek
        {
            public readonly bool Je;
            public readonly string Nazev;
            public readonly string Faze;
            public readonly TimeSpan Uplynulo;
            public readonly string Ceka;

            /// <summary>
            /// Proc zadana mise nevznikla (<see cref="ARBotRuntime.MissionNotCreatedReason"/>), nebo
            /// <c>null</c>. Ma smysl jen pri <c>Je == false</c>.
            /// </summary>
            public readonly string Nezalozena;

            public MiseSnimek(string nazev, string faze, TimeSpan uplynulo, string ceka)
            {
                Je = true;
                Nazev = nazev ?? string.Empty;
                Faze = faze ?? string.Empty;
                Uplynulo = uplynulo;
                Ceka = ceka ?? string.Empty;
                Nezalozena = null;
            }

            public MiseSnimek(string nezalozena)
            {
                this = default;
                Nezalozena = nezalozena;
            }
        }

        /// <summary>
        /// Precte stav bezici mise. <b>Volat jen bez drzeneho <see cref="gate"/></b> — kazda
        /// z ctenych vlastnosti bere zamek mise. Porucha se hlasi a vraci se prazdny snimek:
        /// stranka je v terenu jedine, co obsluha ma, takze nesmi spadnout kvuli misi.
        /// </summary>
        private MiseSnimek NactiMisi()
        {
            try
            {
                if (MissionSource != null)
                {
                    var t = MissionSource();
                    return t == null ? default
                        : new MiseSnimek(t.MissionName, t.PhaseText, t.Elapsed,
                                         ARBot.Common.Missions.MissionStatusText.WaitText(t.WaitingFor));
                }
                if (!ARBotRuntime.HasCurrent) return default;
                var m = ARBotRuntime.Current.CurrentMission;
                if (m == null) return new MiseSnimek(ARBotRuntime.Current.MissionNotCreatedReason);
                return new MiseSnimek(m.MissionName, m.PhaseText, m.Elapsed,
                                      ARBot.Common.Missions.MissionStatusText.WaitText(m.WaitingFor));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine("WebStatus: cteni mise selhalo: " + ex.Message);
                return default;
            }
        }

        private void AppendMissionPick(StringBuilder sb)
        {
            bool estop;
            lock (gate) estop = motors != null && motors.IsEmergencyStop
                                && (TimeBase.Now - motorsAt).TotalSeconds <= MotorFreshSec;

            sb.Append(",\"estop\":").Append(estop ? "true" : "false");

            // virtualhw se hlasi VZDY, ne jen pri vyberu mise: tlacitko virtualniho nouzoveho
            // zastaveni je v liste a musi byt po celou dobu behu. Robotour potrebuje stisk
            // a uvolneni stopu na KAZDEM stanovisti, takze kdyby zmizelo s panelem vyberu mise,
            // neslo by v simulaci projit ani prvni servisni okno (nalezeno 5. 9. 2026).
            if (ARBot.Common.Configuration.ParamRegistry.VirtualHw.Value) sb.Append(",\"virtualhw\":true");
            if (PowerOffAvailable) sb.Append(",\"poweroff\":true");

            // DRZENA ZASTAVENI (StopHold): robot muze stat i bez nouzoveho zastaveni a bez konce
            // mise - treba po dobu restartu kamer. Bez teto radky by to na strance vypadalo jako
            // zasek a clovek by hledal poruchu. Viz doc/plan-drive-hold.md.
            var duvody = HoldReasons();
            if (duvody != null && duvody.Count > 0)
            {
                sb.Append(",\"holds\":[");
                for (int i = 0; i < duvody.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append('"').Append(Escape(duvody[i])).Append('"');
                }
                sb.Append(']');
            }

            if (!AwaitingMission) return;

            sb.Append(",\"pick\":[");
            var hodnoty = ARBot.Common.Configuration.ParamRegistry.Mission.Def.AllowedValues;
            bool prvni = true;
            if (hodnoty != null)
            {
                foreach (var h in hodnoty)
                {
                    // "none" na vyber neni: bez mise se nejezdi (rozhodnuti autora 5. 9. 2026).
                    if (string.IsNullOrEmpty(h) || string.Equals(h, "none", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (!prvni) sb.Append(',');
                    prvni = false;
                    sb.Append('"').Append(Escape(h)).Append('"');
                }
            }
            sb.Append(']');

            string duvod = MissionBlockedReason();
            if (duvod != null) sb.Append(",\"pickBlocked\":\"").Append(Escape(duvod)).Append('"');
        }

        /// <summary>
        /// <b>Kvalita GPS fixu</b> do JSON. Bez toho se ze stranky nedalo poznat, jestli robot vubec
        /// ma fix — a kdyz odhad polohy 6. 9. 2026 ujel ~570 m, zatimco robot stal, muselo se to
        /// hledat ctenim kodu. Ted je videt druh fixu, pocet druzic, DOP, sigma, se kterou fuze
        /// polohu bere, a <b>duvod</b>, kdyz ji nebere vubec.
        ///
        /// <para>Verdikt „bere / nebere" pocita <see cref="ARBot.Common.Runtime.DefaultMeasurementMapper"/> — tatáz
        /// funkce, kterou se ridi fuze. Druhy vypocet na strance by se driv nebo pozdeji rozesel
        /// s tim, co se deje uvnitr.</para>
        /// </summary>
        private void AppendGps(StringBuilder sb)
        {
            GPSState g;
            lock (gate) g = gps;
            if (g == null) return;

            var cfg = FuzeKonfigurace();
            sb.Append(",\"gpsFix\":\"").Append(Escape(g.Quality.ToString())).Append('"');
            sb.Append(",\"gpsSat\":").Append(g.NumberOfSatellites);
            Num(sb, "gpsDop", g.Hdop > 0 ? g.Hdop : (double?)null);

            string duvod = ARBot.Common.Runtime.DefaultMeasurementMapper.PositionRejectReason(g, cfg);
            if (duvod != null)
                sb.Append(",\"gpsOdmitnuto\":\"").Append(Escape(duvod)).Append('"');
            else
            {
                Num(sb, "gpsStd", ARBot.Common.Runtime.DefaultMeasurementMapper.PositionStd(g, cfg));
                // Za jizdy jina sigma (gpsposstdmoving=); gpsStd je pak ta ve stani.
                if (cfg.GpsPosStdMoving > 0)
                    Num(sb, "gpsStdJizda", ARBot.Common.Runtime.DefaultMeasurementMapper.PositionStd(g, cfg, moving: true));
            }

            void Num(StringBuilder b, string name, double? v)
            {
                if (v.HasValue && double.IsFinite(v.Value))
                    b.Append(",\"").Append(name).Append("\":")
                     .Append(v.Value.ToString("0.###", CultureInfo.InvariantCulture));
            }
        }

        /// <summary>
        /// Konfigurace fuze z beziciho runtime, nebo vychozi. Na <c>ARBotRuntime.Current</c> se saha
        /// jen pres <c>HasCurrent</c> — cteni te vlastnosti by runtime jinak zalozilo.
        /// </summary>
        private static ARBot.Common.Fusion.FusionConfig FuzeKonfigurace()
        {
            try
            {
                if (ARBotRuntime.HasCurrent && ARBotRuntime.Current.FusionConfig != null)
                    return ARBotRuntime.Current.FusionConfig;
            }
            catch (Exception ex) { System.Diagnostics.Trace.WriteLine("WebStatus: cteni konfigurace fuze selhalo: " + ex.Message); }
            return new ARBot.Common.Fusion.FusionConfig();
        }

        /// <summary>
        /// Pole <c>sensors</c> do JSON: pro kazdy senzor z <see cref="ARBotHW"/> jeho jmeno a
        /// <see cref="ARBot.Common.Devices.ISensor.IsError"/>, plus vek posledniho mereni toho druhu,
        /// pokud ho jde priradit. Pod tim pole <c>measurements</c> se vsemi druhy zprav od senzoru
        /// a jejich vekem - senzor, ktery hlasi OK a nic neposila, je jinak nevidet.
        ///
        /// <para><b>Vola se pod zamkem</b> <see cref="gate"/> (kvuli <see cref="lastMeasurement"/>).
        /// Na <c>ARBotHW.Current</c> se saha jen kdyz uz instance existuje - cteni te vlastnosti ji
        /// jinak zaklada a spousti init hardwaru.</para>
        /// </summary>
        private void AppendSensors(StringBuilder sb)
        {
            var now = TimeBase.Now;
            var sparovane = new HashSet<string>(StringComparer.Ordinal);

            sb.Append(",\"sensors\":[");
            bool prvni = true;
            if (ARBotHW.HasCurrent)
            {
                try
                {
                    foreach (var s in ARBotHW.Current.Sensors)
                    {
                        if (s == null) continue;

                        // Vek mereni toho senzoru: klic se odvodi z JEHO ROZHRANI, ne ze jmena
                        // (jmena senzoru a druhy zprav se neshoduji - "VirtualIMU" vs "IMUState").
                        string klic = KlicMereni(s);
                        double? vek = null;
                        if (klic != null && lastMeasurement.TryGetValue(klic, out var kdy))
                        {
                            vek = (now - kdy).TotalSeconds;
                            sparovane.Add(klic);
                        }

                        if (!prvni) sb.Append(',');
                        prvni = false;
                        sb.Append("{\"n\":\"").Append(Escape(s.Name ?? "?")).Append("\",\"e\":")
                          .Append(s.IsError ? "true" : "false").Append(",\"age\":")
                          .Append(vek.HasValue ? Fmt(vek.Value) : "null").Append('}');
                    }
                }
                catch (Exception ex)
                {
                    // Seznam senzoru se meni za behu (SetRealHW/SetVirtualHW) - kolize nesmi shodit stranku.
                    System.Diagnostics.Trace.WriteLine("WebStatus: cteni senzoru selhalo: " + ex.Message);
                }
            }
            sb.Append(']');

            // Mereni, ke kteremu se zadny senzor nenasel (HW jeste nestoji, nebo se senzor odebral) -
            // at se udaj neztrati. Pri slozenem HW je tenhle seznam prazdny.
            sb.Append(",\"measurements\":[");
            prvni = true;
            foreach (var kv in lastMeasurement)
            {
                if (sparovane.Contains(kv.Key)) continue;
                if (!prvni) sb.Append(',');
                prvni = false;
                double vek = (now - kv.Value).TotalSeconds;
                sb.Append("{\"n\":\"").Append(Escape(kv.Key)).Append("\",\"age\":").Append(Fmt(vek)).Append('}');
            }
            sb.Append(']');
        }

        /// <summary>
        /// Klic do <see cref="lastMeasurement"/> pro dany senzor - podle jeho <b>rozhrani</b>, protoze
        /// jmeno senzoru a druh zpravy se neshoduji (<c>VirtualIMU</c> posila <c>IMUState</c>).
        ///
        /// <para>U <b>kamer a IMU</b> se rozlisuje i jmenem, protoze jich muze byt v robotovi vic
        /// (Left/Right, VN100 i T265) - proto <see cref="ARBot.Common.Models.IMUState.Name"/>
        /// (pribylo 4. 9. 2026, verze zpravy 2). GPS a motor jsou po jednom, tam staci druh.
        /// Jmeno musi byt <b>tataz hodnota</b> jako <c>ISensor.Name</c>, jinak se par nenajde
        /// a vek se ukaze zvlast v <c>measurements</c>.</para>
        /// </summary>
        private static string KlicMereni(ARBot.Common.Devices.ISensor s) => s switch
        {
            ARBot.HAL.ICamera c => nameof(CameraFrame) + ":" + (c.Name ?? string.Empty),
            ARBot.HAL.IIMU i => nameof(ARBot.Common.Models.IMUState) + ":" + (i.Name ?? string.Empty),
            ARBot.HAL.IGPS => nameof(ARBot.Common.Devices.GPSState),
            ARBot.HAL.IBms => nameof(ARBot.Common.Devices.BmsState),
            ARBot.Common.Devices.IMotorControl => nameof(ARBot.Common.Devices.MotorStateBase),
            _ => null,
        };

        private static string Escape(string v)
            => v.Replace("\\", "\\\\").Replace("\"", "\\\"");

        private static string Fmt(double v)
            => double.IsFinite(v) ? v.ToString("0.###", CultureInfo.InvariantCulture) : "null";

        /// <summary>
        /// Stranka nahledu. Zadne externi zdroje - Pi je offline.
        ///
        /// <para><b>Do stranky se otiskne VERZE BINARKY, ktera ji poslala</b>, a skript ji pak
        /// porovnava s verzi ze <c>/status.json</c>. Nac to je: nahled je jednostrankova
        /// aplikace - nacte se jednou a dal uz jen dotazuje stav. Po nasazeni nove verze tedy
        /// v otevrene zalozce bezi <b>PORAD STARA STRANKA A STARY SKRIPT</b>, zatimco hlavicka
        /// ukazuje novou verzi (ta se cte ze stavu). Vysledek: chybejici tlacitka vypadaji jako
        /// nenasazena funkce.</para>
        ///
        /// <para>Naslapnuto 6. 9. 2026: autor hlasil, ze v nahledu neni tlacitko <i>Power off</i>,
        /// ackoli bylo nasazene a <c>/status.json</c> hlasil <c>poweroff:true</c> - jen mel
        /// zalozku otevrenou z doby pred nasazenim. <c>Cache-Control: no-store</c> tomu nezabrani,
        /// protoze se nic znovu nenacita.</para>
        /// </summary>
        public string ToHtml()
        {
            var b = BuildInfo.Current;
            return Html.Replace("@VERZE_STRANKY@", Escape(b.IsDev ? b.Version + "-dev" : b.Version));
        }

        private const string Html = @"<!doctype html>
<html lang=""cs""><head><meta charset=""utf-8"">
<meta name=""viewport"" content=""width=device-width, initial-scale=1"">
<title>ARBot - náhled</title>
<style>
 body{background:#14181c;color:#e6e9ec;font:14px system-ui,sans-serif;margin:0;padding:12px}
 h1{font-size:16px;margin:0;white-space:nowrap}
 /* Hlavicka na JEDEN radek: vlevo nazev, vpravo identita behu (verze, build, doba, cas).
    space-between drzi udaje u praveho okraje; na uzkem displeji se skupina zalomi pod nazev
    misto vodorovneho scrollu. */
 .hlava{color:#9aa0a6;font-size:12px;display:flex;flex-wrap:wrap;justify-content:space-between;
        align-items:baseline;gap:2px 12px;margin-bottom:6px;max-width:520px;
        padding:3px 6px;border-radius:4px}
 .hlava .info{display:flex;flex-wrap:wrap;gap:2px 10px;justify-content:flex-end}
 .hlava b{color:#c9cdd2;font-weight:600}
 /* Nedostupny server: cervena hlavicka a zmeneny nazev. Drive to byla veta na POSLEDNIM radku
    stranky, kam clovek u robota nedohledne - hlaska o tom, ze nic nefunguje, patri nahoru. */
 .hlava.chyba{background:#4a1d1d}
 .hlava.chyba h1{color:#ff6b6b}
 /* Stav mise: to je naopak to hlavni, co clovek u robota cte. */
 .mise{font-size:14px;margin-bottom:10px;max-width:520px}
 .mise .ceka{color:#ffb74d;font-weight:600}
 .mise .chyba{color:#ff6b6b;font-weight:700}
 /* Vyber mise: ukazuje se JEN dokud se na volbu ceka. Ramecek proto, aby bylo na prvni pohled
    videt, ze tohle je jediny ukon, ktery se od cloveka ceka. */
 .volba{max-width:520px;border:1px solid #2a2f35;border-radius:6px;padding:10px;margin-bottom:10px;
        background:#1a2026}
 .volba h2{margin:0 0 8px}
 .volba button{background:#2e7d32;padding:8px 14px;font-size:14px;font-weight:600;margin:0 6px 6px 0}
 .volba button[disabled]{background:#37474f;color:#7c848c}
 .volba .duvod{color:#ffb74d;font-size:13px;margin-top:4px}
 /* MAPA POKRYTI kalibrace. Radek = poloha robota, sloupec = azimut. Kresli se jako tabulka,
    ne obrazek: na telefonu je ostra, nestoji nic za rendering a nemusi se prenaset. */
 table.pokryti{border-collapse:collapse;margin:8px 0}
 .volba .pokyn{font-size:18px;font-weight:600;line-height:1.35;color:#ffb74d;margin-bottom:6px}
 .volba .pokyn.ok{color:#81c784}
 .volba button.znovu{background:#1565c0}
 .volba .cisla{font-size:12px;color:#9aa4ad;margin-top:8px;overflow-wrap:anywhere}
 table.pokryti tr.ted th{color:#ffb74d;font-weight:700}
 table.pokryti td,table.pokryti th{padding:0;font-size:11px;font-weight:400}
 table.pokryti th{text-align:right;padding-right:6px;color:#9aa4ad;white-space:nowrap}
 table.pokryti td.b{width:13px;height:13px;border:1px solid #12171c}
 /* Tri stavy kose. Cervena = zadny vzorek, zluta = neco, zelena = dost.
    ⚠️ Rozliseni NESMI stat jen na barve - bunka, kde robot prave je, ma navic RAMECEK, takze
    se pozna i pri slunci na displeji nebo s poruchou barvocitu. Zamerne ramecek a ne krouzek
    uvnitr: bunka ma 13 px, do kterych se nic mensiho citelne nevejde. */
 td.b0{background:#5a1f1f}
 td.b1{background:#7a6320}
 td.b2{background:#2e7d32}
 td.tady{outline:2px solid #64b5f6;outline-offset:-1px}
 tr.hotovy th{color:#81c784}
 .pokryti-popis{font-size:12px;color:#9aa4ad;margin-top:2px}
 /* Virtualni nouzove zastaveni (jen pri virtualhw=true) je v LISTE vedle Terminate, ne v panelu
    vyberu mise: panel po volbe mise zmizi, ale Robotour potrebuje stisk a uvolneni stopu na KAZDEM
    stanovisti - jinak by se v simulaci nedalo projit ani prvni servisni okno. */
 button.estop{background:#37474f;padding:6px 9px;font-size:12px;font-weight:600}
 /* Drzeny stop je oranzovy, ne cerveny: cervena patri destruktivnimu Terminate a dve cervena
    tlacitka vedle sebe by se pletla. Oranzova je tatáz barva jako u radku ceka-se-na a u ticha
    senzoru. */
 button.estop.drzi{background:#e65100}
 .akce{display:flex;gap:5px;flex-wrap:wrap}
 /* Vypnuti CELE desky - tmavsi nez Terminate, aby se ta dve tlacitka nepletla: Terminate ukonci
    proces (systemd ho vrati), tohle vypne zarizeni a robot uz sam nenabehne. */
 button.vyp{background:#4a148c;padding:6px 10px;font-size:12px;font-weight:600}
 /* Stara stranka v otevrene zalozce - musi byt videt na prvni pohled, protoze se projevuje
    jen tim, ze neco CHYBI, a to clovek sam od sebe nehleda. */
 .stara{background:#ff6f00;color:#000;padding:8px;margin:8px 0;border-radius:4px;font-weight:600}
 /* Lista nad obrazkem: prepinace vlevo, akce vpravo, sirka jako obrazek. Kdyz se nevejdou na
    jeden radek, jdou prepinace CELE na dalsi radek POD akce (proto wrap-reverse, v HTML jsou prvni). */
 .lista{display:flex;justify-content:space-between;align-items:center;gap:8px;
        flex-wrap:wrap-reverse;max-width:520px;margin-bottom:8px}
 .prepinace{display:flex;gap:4px;align-items:center;flex-wrap:wrap}
 .mezera{width:2px}
 button{border:0;border-radius:4px;color:#fff;font:inherit;white-space:nowrap}
 button.prep{background:#37474f;padding:5px 8px;font-size:13px}
 button.prep.akt{background:#1565c0}
 /* Meritko ma smysl jen u pudorysu - u kamery se skryva. */
 button.mer.skryto{display:none}
 button.stop{background:#c62828;padding:6px 10px;font-size:12px;font-weight:600;flex-shrink:0}
 img{width:100%;max-width:520px;display:block;background:#0b0e11;border:1px solid #2a2f35;
     margin-bottom:10px}
 table{border-collapse:collapse;font-variant-numeric:tabular-nums}
 td{padding:2px 10px 2px 0}
 td:first-child{color:#9aa0a6}
 #stav{color:#9aa0a6;margin-top:8px}
 h2{font-size:13px;color:#9aa0a6;margin:14px 0 6px;font-weight:600}
 /* Senzory: tabulka jmeno | stav - OK zelene, chyba cervene, ticho oranzove. */
 #senzory td:first-child{color:#e6e9ec;font-weight:600}
 .sen.ok{color:#4caf50}
 .sen.err{background:#4a1d1d;color:#ff6b6b}
 .sen.ticho{background:#4a3a1d;color:#ffb74d}
 #senzory td.sen{padding-left:8px;border-radius:3px}
</style></head><body>
<div class=""hlava"" id=""hlava""><h1 id=""nazev"">ARBot - náhled</h1><div class=""info"" id=""info""></div></div>
<div class=""mise"" id=""mise""></div>
<div class=""volba"" id=""volba"" style=""display:none""></div>
<div class=""volba"" id=""magcal"" style=""display:none""></div>
<div class=""lista"">
 <div class=""prepinace"" id=""prepinace"">
  <button class=""prep akt"" id=""b-world"" onclick=""vrstva('world')"">půdorys</button>
  <button class=""prep"" id=""b-rgb"" onclick=""vrstva('rgb')"">kamera</button>
  <button class=""prep"" id=""b-prob"" onclick=""vrstva('prob')"">cesta</button>
  <span class=""mezera""></span>
  <button class=""prep mer"" id=""m-2"" onclick=""meritko(2)"">2 m</button>
  <button class=""prep mer akt"" id=""m-10"" onclick=""meritko(10)"">10 m</button>
  <button class=""prep mer"" id=""m-50"" onclick=""meritko(50)"">50 m</button>
 </div>
 <div class=""akce"">
  <button class=""estop"" id=""vstop"" style=""display:none"" onclick=""virtStopPrepni()"">Emergency stop</button>
  <button class=""estop"" id=""kamery"" onclick=""zotavKamery()"">Zotavit kamery</button>
  <button class=""stop"" onclick=""zastavit()"">Terminate</button>
  <button class=""vyp"" id=""vypnout"" style=""display:none"" onclick=""vypnout()"">Power off</button>
 </div>
</div>
<div class=""stara"" id=""stara"" style=""display:none""></div>
<img id=""obraz"" alt=""náhled"">
<h2>senzory</h2>
<table id=""senzory""></table>
<h2>stav</h2>
<table id=""tab""></table>
<div id=""stav"">spojuji se...</div>
<script>
var popisky={running:'běží',x:'X [m]',y:'Y [m]',theta:'kurz [rad]',v:'rychlost [m/s]',omega:'omega [rad/s]',
 planLength:'plán [m]',clearance:'odstup [m]',offRoute:'mimo trasu [m]',routeLength:'trasa [m]',
 cpu:'CPU procesu [%]',missedTicks:'zameškané takty',battery:'baterie [V] (z BMS, jinak medián 5 s z motorů)',
 batterySoc:'baterie [%] (BMS)',batteryCurrent:'proud baterie [A] (+ nabíjení)',batteryCells:'články',
 batteryTemp:'teplota BMS [°C]',batteryAh:'kapacita',
 gpsFix:'GPS fix',gpsSat:'GPS družic',gpsDop:'GPS DOP',gpsStd:'GPS sigma polohy [m]',gpsStdJizda:'GPS sigma polohy za jízdy [m]',
 gpsOdmitnuto:'GPS se NEPOUŽÍVÁ',gpsRozchod:'GPS proti póze [m] (medián 30 s)',
 compassBias:'bias kompasu [°] (alarm nad 15)',compassBiasStd:'sigma biasu kompasu [°]',compassDropped:'kurzů z kompasu vyřazeno',
 missionCode:'kód',missionAbort:'přerušeno',missionCodes:'QR kódy',missionReject:'kód ZAMÍTNUT',
 corridor:'koridor',corridorWidth:'šířka koridoru [m]',
 lateral:'odchylka [m]',cameras:'kamery',cameraShown:'na obrázku (čte QR)'};
// Jeden obrazek, tri vrstvy: pudorys | kamera (RGB) | cesta z RGB (ImageProbability).
// Kdyz se kouka na pudorys, o snimky kamery se vubec nezada - a server je proto ani nekopiruje.
var vrstvaObrazu='world';
// Meritko = delka usecky v pudorysu [m]; vyrez je jeji ctyrnasobek (resi server).
var meritkoM=10;
function vrstva(v){
 vrstvaObrazu=v;
 ['world','rgb','prob'].forEach(function(k){
  document.getElementById('b-'+k).className='prep'+(k===v?' akt':'');
 });
 var jePudorys = v==='world';
 [2,10,50].forEach(function(m){
  var b=document.getElementById('m-'+m);
  b.className='prep mer'+(m===meritkoM?' akt':'')+(jePudorys?'':' skryto');
 });
 tik();
}
function meritko(m){
 meritkoM=m;
 [2,10,50].forEach(function(k){
  document.getElementById('m-'+k).className='prep mer'+(k===m?' akt':'');
 });
 tik();
}
function tik(){
 var t=Date.now();
 document.getElementById('obraz').src = vrstvaObrazu==='world'
   ? '/world.png?scale='+meritkoM+'&t='+t
   : '/camera.jpg?layer='+vrstvaObrazu+'&t='+t;
 fetch('/status.json').then(function(r){return r.json()}).then(function(d){
  var h='';
  for(var k in d){
   if(k==='sensors'||k==='measurements'||k==='head')continue;   // vykresluji se zvlast
   h+='<tr><td>'+(popisky[k]||k)+'</td><td>'+d[k]+'</td></tr>';
  }
  document.getElementById('tab').innerHTML=h;
  document.getElementById('senzory').innerHTML=senzoryHtml(d);
  hlavicka(d.head||{});
  verzeStranky(d.head||{});
  vyberMise(d.head||{});
  kalibrace(d.head||{});
  akce(d.head||{});
  document.getElementById('stav').textContent=d.running?'runtime běží':'runtime zastaven';
 }).catch(nedostupny);
}
// Server neodpovida. Hlasi se to HLAVICKOU (cervena, zmeneny nazev), ne vetou na konci stranky:
// tam ji clovek u robota nevidi, a zbytek stranky mezitim ukazuje posledni znama - tedy uz
// neplatna - cisla. Verze a build v hlavicce zustavaji (ty nezestarnou), zivé udaje mizi.
function nedostupny(){
 document.getElementById('hlava').className='hlava chyba';
 document.getElementById('nazev').textContent='ARBot - neodpovídá';
 var zive=document.getElementById('zive');
 if(zive) zive.textContent='';
 document.getElementById('stav').textContent='';
}
// Doba behu jako h:mm:ss - vterinami se to necte a dny na robotu nehrozi.
function doba(s){
 if(s===null||s===undefined) return '—';
 s=Math.floor(s);
 var h=Math.floor(s/3600), m=Math.floor(s%3600/60), v=s%60;
 return h+':'+('0'+m).slice(-2)+':'+('0'+v).slice(-2);
}
// Hlavicka odpovida na otazku, co tu vlastne bezi: verze binarky (a z ceho se stavela), jak dlouho
// proces bezi (poznam restart) a kolik je hodin. Pod tim stav mise - to je to, co clovek stojici
// u robota cte jako prvni: jaka mise, v jake fazi a NA CO SE CEKA.
// Verze binarky, ktera POSLALA tuhle stranku. Porovnava se s verzi ze stavu - viz ToHtml.
var VERZE_STRANKY='@VERZE_STRANKY@';
// Bezi v otevrene zalozce stara stranka? Pak v ni chybi tlacitka, ktera nova verze pridala,
// a clovek u robota to nema jak poznat - hlavicka totiz ukazuje verzi ze STAVU, tedy tu novou.
// Jednou se stranka prenacte sama; kdyby to nepomohlo, zustane aspon viditelne varovani.
function verzeStranky(h){
 var v=h.version;
 if(!v || !VERZE_STRANKY || v===VERZE_STRANKY) return;
 var el=document.getElementById('stara');
 if(el){
  el.style.display='';
  el.textContent='Tahle stránka je ze starší verze ('+VERZE_STRANKY+'), robot běží '+v
                +'. Načti ji znovu (F5) — jinak v ní chybí novější ovládání.';
 }
 // Prenacist SMI JEN JEDNOU na danou verzi. Priznak musi prezit reload (proto sessionStorage),
 // jinak by se stranka pri jakemkoli selhani - treba kdyby server dal poslal starou verzi -
 // zacyklila v nekonecnem prenacitani a robot by zustal bez ovladani.
 var klic='arbot-reload-'+v;
 try{
  if(!sessionStorage.getItem(klic)){ sessionStorage.setItem(klic,'1'); location.reload(); }
 }catch(e){ /* soukrome okno apod. - zustane aspon varovani vyse */ }
}
function hlavicka(h){
 // Zive udaje (doba behu, cas) jsou ve vlastnim spanu, aby sly pri vypadku smazat a nezustaly
 // na strance jako neplatna cisla; verze a build tam mohou zustat, ty nezestarnou.
 var t='<span><b>verze</b> '+(h.version||'?')+(h.git?' ('+h.git+')':'')+'</span>';
 if(h.build) t+='<span><b>build</b> '+h.build+'</span>';
 t+='<span id=""zive""><b>běží</b> '+doba(h.uptime)+(h.now?' &nbsp;<b>čas</b> '+h.now:'')+'</span>';
 document.getElementById('hlava').className='hlava';
 document.getElementById('nazev').textContent='ARBot - náhled';
 document.getElementById('info').innerHTML=t;

 var m='';
 if(!h.mission&&h.missionFailed){
  // Zadana mise nevznikla - to neni zadna mise, robot stoji z duvodu, ktery clovek musi videt.
  m='<b>mise:</b> <span class=""chyba"">NEZALOŽENA</span> — '
   +h.missionFailed.replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;')
   +'<br><span class=""ceka"">oprav konfiguraci a restartuj (Terminate, službu vrátí systemd)</span>';
 }else if(!h.mission){
  m='<b>mise:</b> žádná';
 }else{
  m='<b>mise:</b> '+h.mission+(h.phase?' — '+h.phase:'')
   +(h.missionElapsed!==undefined?' ('+doba(h.missionElapsed)+')':'');
  if(h.waiting) m+='<br><span class=""ceka"">čeká se na: '+h.waiting+'</span>';
 }
 // Jizda: okamzita rychlost vzdy, ujeto a prumery jen za bezici mise. Prumer pres celou dobu
 // mise zahrnuje i stani (servisni okna, cekani), prumer v pohybu jen jizdu - proto oba.
 var j=[];
 if(h.speed!==undefined) j.push('teď <b>'+h.speed+'</b> m/s');
 if(h.missionDist!==undefined){
  var dm=h.missionDist;
  j.push('ujeto <b>'+(dm>=1000?(dm/1000).toFixed(2)+' km':dm.toFixed(0)+' m')+'</b>'
        +(h.missionDistTruncated?' (a víc — starší než historie)':''));
  j.push('průměr '+h.missionAvg+' m/s'
        +(h.missionMovingAvg!==undefined?' (v pohybu '+h.missionMovingAvg+' m/s)':''));
 }
 if(j.length) m+=(m?'<br>':'')+'<b>jízda:</b> '+j.join(' · ');
 // Drzene zastaveni je vlastni radek, ne soucast stavu mise: robot muze stat i bez mise
 // (treba pri restartu kamer) a clovek musi videt DUVOD, ne jen ze se nehybe.
 if(h.holds&&h.holds.length)
  m+=(m?'<br>':'')+'<span class=""ceka"">zastaveno: '+h.holds.join(', ')+'</span>';
 // Robot stoji pri jizde (hlidac uvaznuti): navigace i mise v tu chvili hlasi jede, takze bez
 // tohohle radku obsluha nepozna, ze robot uvazl. 1 = stoji (muze se vyresit samo), 2 = UVAZL.
 if(h.stuck)
  m+=(m?'<br>':'')+'<span class=""'+(h.stuckLevel>=2?'chyba':'ceka')+'"">'
   +h.stuck.replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;')+'</span>';
 // Prokluz kol (kola nesouhlasi s gyrem): probihajici oranzove, nedavno skonceny obycejne.
 if(h.slip)
  m+=(m?'<br>':'')+(h.slipRecent?'<span>':'<span class=""ceka"">')
   +h.slip.replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;')+'</span>';
 // Svislice VPE (hlidac, vpewatch=true): oranzove, jen hlasi.
 if(h.vpeTilt)
  m+=(m?'<br>':'')+'<span class=""ceka"">'
   +h.vpeTilt.replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;')+'</span>';
 // GPS nesouhlasi s pozou (hlidac rozchodu): oranzove, jen hlasi - fuze se nemeni.
 if(h.gpsDiv)
  m+=(m?'<br>':'')+'<span class=""ceka"">'
   +h.gpsDiv.replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;')+'</span>';
 // Bias kompasu (alarm): s pojistkou oranzove (kompas je mimo fuzi), bez ni cervene.
 if(h.compassAlarm)
  m+=(m?'<br>':'')+'<span class=""'+(h.compassAlarmNoDrop?'chyba':'ceka')+'"">'
   +h.compassAlarm.replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;')+'</span>';
 // Vybita baterie: v hlavicce, cervene - na Robotouru 19. 9. robot zastavil s vybitou baterii
 // a stranka napeti vubec neukazovala. Start mise se neblokuje, rozhoduje obsluha.
 if(h.batteryLow)
  m+=(m?'<br>':'')+'<span class=""chyba"">baterie '+h.batteryLow+' — NABÍT</span>';
 if(h.bmsProtection)
  m+=(m?'<br>':'')+'<span class=""chyba"">BMS: ochrana — '+h.bmsProtection+'</span>';
 // Zaznam: kam se nahrava a kolik MB (roste = zapis bezi), nebo proc ne. Porucha cervene,
 // vypnuty zaznam (record=false, cekani na misi) oranzove.
 var esc=function(s){return String(s).replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;');};
 if(h.record)
  m+=(m?'<br>':'')+'<b>záznam:</b> '+esc(h.record)+' ('+h.recordMB+' MB)';
 else if(h.recordOff)
  m+=(m?'<br>':'')+'<span class=""'+(h.recordFailed?'chyba':'ceka')+'"">'
   +(h.recordFailed?'ZÁZNAM SELHAL':'BEZ ZÁZNAMU')+' — '+esc(h.recordOff)+'</span>';
 document.getElementById('mise').innerHTML=m;
}
// Vyber mise. Ukazuje se JEN kdyz proces na volbu ceka (head.pick); jinak je panel pryc, aby
// nesvadel k prekliknuti za jizdy. Tlacitka jsou zesedla, dokud neni drzene nouzove zastaveni -
// a VZDY je videt DUVOD: obsluze u robota nestaci, ze tlacitko nejde zmacknout.
function vyberMise(h){
 var el=document.getElementById('volba');
 if(!h.pick){ el.style.display='none'; return; }
 el.style.display='';

 var blok=h.pickBlocked;
 var t='<h2>vyber misi</h2>';
 // Jmeno mise jde do data-atributu a obsluha se navesi az potom. Skladat onclick do retezce
 // by znamenalo apostrofy v apostrofech uvnitr C# verbatim retezce - presne tam se 5. 9. 2026
 // ztratil escape a CELY skript pak spadl na SyntaxError (stranka zustala na ""spojuji se...
 // "" a nefungovalo uz vubec nic, ani obrazek).
 h.pick.forEach(function(m){
  t+='<button data-mise=""'+m+'""'+(blok?' disabled':'')+'>'+m+'</button>';
 });
 if(blok) t+='<div class=""duvod"">'+blok+'</div>';
 el.innerHTML=t;

 Array.prototype.forEach.call(el.querySelectorAll('button[data-mise]'),function(b){
  b.onclick=function(){ zvolMisi(b.getAttribute('data-mise')); };
 });
}
// Virtualni nouzove zastaveni v liste: viditelne po CELOU dobu behu v simulaci (ne jen pri vyberu
// mise) a barvou hlasi, jestli je drzene. Stav se cte z posledniho /status.json, takze tlacitko
// prepina proti tomu, co robot skutecne hlasi - ne proti tomu, co si stranka pamatuje.
var estopDrzen=false;
function akce(h){
 document.getElementById('vypnout').style.display = h.poweroff ? '' : 'none';
 var b=document.getElementById('vstop');
 b.style.display = h.virtualhw ? '' : 'none';
 if(!h.virtualhw) return;
 estopDrzen = !!h.estop;
 b.className = 'estop' + (estopDrzen ? ' drzi' : '');
}
function virtStopPrepni(){ virtStop(!estopDrzen); }
// Zotaveni kamer: robot se pritom zastavi a OSLEPNE (kontext sdileji vsechny kamery) a stoji, dokud
// se nektera nepripoji (od 12. 10. 2026 drzeni do prvniho snimku, celkem 10-25 s), takze potvrzeni -
// je to zasah do jizdy, ne prepnuti zobrazeni.
function zotavKamery(){
 if(!confirm('Zotavit kamery? Robot se zastaví, oslepne a stojí, dokud se kamery nepřipojí znovu (obvykle 10–25 s).'))return;
 fetch('/camerarecover',{method:'POST'}).then(function(r){
  return r.text().then(function(txt){ alert(txt); tik(); });
 });
}
// Vypnuti zarizeni. Dva rozdilne ukony vedle sebe, takze potvrzeni MUSI rict, ktery z nich to je:
// Terminate proces vrati systemd, po Power off robot sam nenabehne a musi se zapnout rukou.
function vypnout(){
 if(!confirm('VYPNOUT CELÉ ZAŘÍZENÍ? Robot se sám nezapne — bude ho potřeba zapnout ručně.'))return;
 fetch('/poweroff',{method:'POST'}).then(function(r){
  return r.text().then(function(txt){
   if(r.ok){ document.getElementById('nazev').textContent='ARBot - vypíná se'; }
   else alert('Vypnout se nepodařilo: '+txt);
  });
 }).catch(function(){ document.getElementById('nazev').textContent='ARBot - vypíná se'; });
}
// Kalibrace magnetometru (mise magcal). Panel se ukazuje JEN kdyz mise bezi.
//
// Poradi udaju je zamerne: NEJDRIV POKYN (co udelat dal), pak cisla. Obsluha stoji venku
// u robota, otaci s nim rukou a potrebuje vedet, co ma delat - ne diagnozu. A u tlacitka je
// VZDY videt DUVOD, proc nejde zmacknout; sede tlacitko bez vysvetleni cloveka zastavi.
// Viz doc/plan-vn100-kalibrace.md.
function kalibrace(h){
 var el=document.getElementById('magcal');
 var k=h.magcal;
 // Behem kalibrace se pudorys SKRYVA a na jeho misto nastupuje mapa pokryti. Robot stoji,
 // takze pudorys nerika nic, a na telefonu by mapu pokryti odsunul pod okraj obrazovky -
 // presne to, kvuli cemu obsluha v poli nevedela, kam robota natocit.
 zobraz('obraz',!k);
 zobraz('prepinace',!k);
 if(!k){ el.style.display='none'; return; }
 el.style.display='';

 var t='<h2>kalibrace magnetometru</h2>';
 // Pokyn velky a jednou - na telefonu venku se cte jen on.
 t+='<div class=""pokyn'+((k.written||k.canWrite)?' ok':'')+'"">'+(k.verdict||'')+'</div>';
 if(!k.written) t+=mapaPokryti(k);

 if(!k.written){
  t+='<button id=""zapsat""'+(k.canWrite?'':' disabled')+'>zapsat do senzoru</button>';
  // Druhe tlacitko JEN kdyz plna kalibrace jeste nejde - jinak by nabizelo horsi vysledek
  // vedle lepsiho a nekdo by na nej omylem sahl.
  if(!k.canWrite)
   t+='<button id=""zapsatHi""'+(k.canWriteHardIron?'':' disabled')+'>zapsat jen tvrdé železo</button>';
  // Duvod sedeho tlacitka, ale ne podruhe totez, co uz stoji nahore.
  if(k.writeBlocked&&k.writeBlocked!==k.verdict) t+='<div class=""duvod"">'+k.writeBlocked+'</div>';
  if(!k.canWrite&&k.hardIronBlocked&&k.hardIronBlocked!==k.verdict&&k.hardIronBlocked!==k.writeBlocked)
   t+='<div class=""duvod"">jen tvrdé železo: '+k.hardIronBlocked+'</div>';
  if(!k.canWrite&&k.canWriteHardIron)
   t+='<div class=""pokryti-popis"">Jen tvrdé železo odstraní posun od magnetů a železa v robotu, '
     +'ne zkreslení tvaru pole. Chyba kurzu se zmenší, ale nezmizí.</div>';
 }
 t+='<button class=""znovu"" id=""znovu"">začít znovu</button>';

 t+='<div class=""cisla""><div>azimuty <b>'+k.azimuths+'/'+k.azimuthBins+'</b>'
   +' &nbsp;náklony <b>'+k.tilts+'</b> (odkloněné '+k.tilted+', na obě strany '
   +(k.opposite?'ano':'<b>NE</b>')+')'
   +' &nbsp;vzorků '+k.samples+'</div>';
 t+='<div>podmíněnost <b>'+cislo(k.condition)+'</b>'
   +' &nbsp;sd|B| '+cislo(k.sdMag)+' G'
   +' &nbsp;sd sklonu '+cislo(k.sdIncl)+'&deg;'
   +' &nbsp;|B|ref '+cislo(k.brefG)+' G</div>';
 if(k.vnwrg23) t+='<div>'+k.vnwrg23+'</div>';
 t+='</div>';
 el.innerHTML=t;

 // Obsluha se navesuje az po vlozeni HTML - skladat onclick do retezce znamena apostrofy
 // v apostrofech uvnitr C# verbatim retezce, a presne tam se 5. 9. 2026 ztratil escape
 // a CELY skript spadl na SyntaxError.
 var b=document.getElementById('zapsat');
 if(b) b.onclick=zapsatKalibraci;
 var bh=document.getElementById('zapsatHi');
 if(bh) bh.onclick=zapsatTvrdeZelezo;
 var bz=document.getElementById('znovu');
 if(bz) bz.onclick=zacitZnovu;
}
function zobraz(id,ano){
 var e=document.getElementById(id);
 if(e) e.style.display=ano?'':'none';
}
// MAPA POKRYTI - to hlavni, co obsluha u robota potrebuje: KAM ho jeste natocit.
//
// Radek = poloha robota (rovina a ctyri smery podlozeni), sloupec = azimut po 15 stupnich.
// Cervena = zadny vzorek, zluta = neco, zelena = dost. Modry krouzek = kde robot prave je.
//
// Proc ne koule / Mercator pres cely smer pole: pri naklonech do 30 stupnu je fyzicky
// dosazitelna jen asi petina koule, takze by mapa byla trvale ze ctyr petin cervena a hnala
// obsluhu za pokrytim, ktere ziskat nejde - a kriterium ho ani nechce.
// Viz doc/plan-vn100-kalibrace.md.
function mapaPokryti(k){
 if(!k.grid||!k.grid.length) return '';
 var t='<table class=""pokryti""><tr><th></th>';
 for(var j=0;j<k.grid[0].length;j++)
  t+='<th style=""text-align:center;padding:0"">'+((j%6===0)?(j*15+'&deg;'):'')+'</th>';
 t+='</tr>';
 for(var i=0;i<k.grid.length;i++){
  var r=k.grid[i], dost=0;
  for(var j2=0;j2<r.length;j2++) if(r[j2]>=k.minPerBin) dost++;
  var hotovy=dost>=r.length/2;
  var ted=i===k.next&&!k.canWrite;
  t+='<tr class=""'+(hotovy?'hotovy':(ted?'ted':''))+'""><th>'
    +(hotovy?'&#10003; ':(ted?'&#9654; ':''))+(k.rowLabels[i]||('řádek '+i))+'</th>';
  for(var j3=0;j3<r.length;j3++){
   var stav=r[j3]>=k.minPerBin?2:(r[j3]>0?1:0);
   var tady=(i===k.row&&j3===k.bin)?' tady':'';
   t+='<td class=""b b'+stav+tady+'"" title=""'+r[j3]+' vzorků""></td>';
  }
  t+='</tr>';
 }
 t+='</table>';
 t+='<div class=""pokryti-popis"">modrý rámeček = kde robot právě je'
   +(isFinite(k.tiltDeg)?(', náklon <b>'+k.tiltDeg.toFixed(0)+'&deg;</b>'
     +(k.tiltDeg<k.minTiltDeg?' (na řádek podložení je potřeba aspoň '
        +k.minTiltDeg.toFixed(0)+'&deg;)':'')):'')
   +'</div>';
 return t;
}
// Nekonecno a NaN se na strance nesmi ukazat jako ""Infinity""/""NaN"" - podminenost je pred
// prvnim uspesnym prolozenim nekonecna a sd sklonu je NaN bez akcelerometru.
function cislo(v){
 if(v===null||v===undefined||!isFinite(v)) return '—';
 var a=Math.abs(v);
 if(a!==0&&(a<0.001||a>=100000)) return v.toExponential(2);
 return a>=100 ? v.toFixed(0) : (a>=1 ? v.toFixed(2) : v.toFixed(4));
}
function zacitZnovu(){
 if(!confirm('Zahodit naměřená data a začít kalibraci znovu?'))return;
 posliZapis('/magcal/restart');
}
function zapsatKalibraci(){
 if(!confirm('Zapsat naměřenou kalibraci do senzoru a uložit do flash?\n'
   +'Kurz se pak ~2 minuty dorovnává.'))return;
 posliZapis('/magcal/write');
}
// ⚠️ Potvrzeni MUSI rict, ze je to jen pulka prace - jinak si obsluha odveze z pole pocit,
// ze je zkalibrovano, a chyba kurzu zustane.
function zapsatTvrdeZelezo(){
 if(!confirm('Zapsat JEN TVRDÉ ŽELEZO?\n\n'
   +'Měkké železo se nezměřilo, takže se chyba kurzu jen zmenší, nezmizí.\n'
   +'Přepíše se tím kalibrace v senzoru včetně flash.'))return;
 posliZapis('/magcal/writehardiron');
}
function posliZapis(cesta){
 fetch(cesta,{method:'POST'}).then(function(r){
  return r.text().then(function(txt){
   alert(r.ok?txt:'Nejde to: '+txt);
   tik();
  });
 });
}
function zvolMisi(m){
 if(!confirm('Spustit misi '+m+'? Robot se rozjede po uvolnění nouzového zastavení.'))return;
 fetch('/mission?m='+encodeURIComponent(m),{method:'POST'}).then(function(r){
  return r.text().then(function(txt){ if(!r.ok) alert('Misi nelze spustit: '+txt); tik(); });
 });
}
function virtStop(on){
 fetch('/virtualestop?on='+on,{method:'POST'}).then(function(){ tik(); });
}
// Senzory: jeden udaj = jmeno, stav z HW (ISensor.IsError) a vek posledni jeho zpravy,
// tedy radek tabulky Left | OK/432ms. Chyba je cervene, ticho oranzove; prah 3 s je volny
// zamerne - GPS jde 5 Hz a kamery pod 30, takze kratsi by plane strasil.
function vekText(a){
 if(a===null||a===undefined) return '—';
 return a<1 ? Math.round(a*1000)+'ms' : a.toFixed(1)+'s';
}
function senzoryHtml(d){
 var h='';
 (d.sensors||[]).forEach(function(s){
  var ticho = s.age===null || s.age===undefined || s.age>3;
  var cls = s.e ? 'err' : (ticho ? 'ticho' : 'ok');
  h+='<tr><td>'+s.n+'</td><td class=""sen '+cls+'"">'+(s.e?'CHYBA':'OK')+'/'+vekText(s.age)+'</td></tr>';
 });
 // Mereni bez senzoru (HW jeste nestoji nebo se senzor odebral) - stav neznamy.
 (d.measurements||[]).forEach(function(m){
  h+='<tr><td>'+m.n+'</td><td class=""sen '+(m.age>3?'ticho':'ok')+'"">—/'+vekText(m.age)+'</td></tr>';
 });
 return h||'<tr><td>žádné senzory ani měření</td></tr>';
}
function zastavit(){
 if(!confirm('Zastavit robota a ukončit proces? Pod systemd se za pár sekund vrátí a bude čekat na misi.'))return;
 fetch('/stop',{method:'POST'}).then(function(){
  document.getElementById('stav').textContent='zastaveno';
 });
}
tik(); setInterval(tik,1000);
</script></body></html>";
    }
}
