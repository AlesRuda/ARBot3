using System;
using System.Collections.Generic;
using System.Threading;
using ARBot.Common.Communication;
using ARBot.Common.Configuration;
using ARBot.Common.Devices;
using ARBot.Common.Fusion;
using ARBot.Common.Logs;
using ARBot.Common.Models;
using ARBot.Common.Regulators;

namespace ARBot.Common.Runtime
{
    /// <summary>
    /// Periodicky uzel pipeline: ridici smycka. Na pevne mrizce (<c>Profile.Ts</c>) pres
    /// <see cref="IScheduler"/> vzorkuje odhad stavu z <see cref="AsyncFusionEngine"/>
    /// (<see cref="AsyncFusionEngine.GetStateAt"/>), doplni Roll/Pitch z posledniho IMU,
    /// spocte <see cref="RegulatorResult"/> pro dojeti na pevny waypoint (MVP), zavola
    /// <c>motor.Drive(...)</c> a emituje <see cref="RobotStateMsg"/> + <see cref="DriveCommandMsg"/>.
    ///
    /// Uzel je zaroven <see cref="MessageProcessor"/> - odebira <see cref="IMUState"/> (kvuli
    /// Roll/Pitch) a <see cref="IMotorState"/> (kvuli nouzovemu zastaveni), odvozene zpravy vysila
    /// pres <see cref="MessageProcessor.Output"/>.
    /// Scheduler nema vlastni vlakno; takty pumpuje volajici pres <see cref="IScheduler.PumpDue"/>
    /// (v Run casovac s <c>clock.Now</c>) nebo pomocna metoda <see cref="Pump"/>.
    ///
    /// <para><b>Vizualni cesta (krok 3):</b> je-li zadan <see cref="ICameraPullSource"/>, smycka si na
    /// kazdem tiku pullne nejnovejsi snimky kamer (styl <c>GetLastMeasurement</c> - kdyz neni novy
    /// snimek, kamera se vynecha), vezme z nich grid pro rizeni a cely <see cref="CameraFrame"/>
    /// (raw + grid) forwardne na <see cref="MessageProcessor.Output"/> (a tim na Stream/zaznam/UI).
    /// Kamery uz proto NEjsou v pipeline pres <c>SensorMessageSource</c>. Zaznam je bezztratovy vzhledem
    /// k pouzitym datum: zaznamena se presne to, co rizeni realne vzorkovalo. Viz
    /// doc/plan-camera-vision-refactor.md.</para>
    /// </summary>
    public sealed class ControlLoop : MessageProcessor, Missions.IRegulatorHolder, IDriveHold
    {
        /// <summary>
        /// Drzena zastaveni (<see cref="StopHold"/>). Oddeluje „kam jet" (regulator) od „smim jet":
        /// vyssi smycky nastavuji regulator dal a o holdu nevedi. Viz doc/plan-drive-hold.md.
        /// </summary>
        private readonly DriveHoldRegistry holds = new DriveHoldRegistry();

        private readonly AsyncFusionEngine engine;
        private readonly IMotorControl motor;
        private readonly IClock clock;
        private readonly IScheduler scheduler;
        private readonly double wheelBase;
        private readonly ICameraPullSource cameras;   // volitelny pull kamer (krok 3); null = bez vize
        private readonly IDisposable registration;
        private readonly TimeSpan period;
        private readonly TimeSpan pathTimeout;

        // Posledni IMU (kvuli Roll/Pitch); ctou/zapisuji ruzna vlakna -> volatile reference.
        private volatile IMUState lastImu;

        // Posledni stav motoru (kvuli nouzovemu zastaveni a aktualni rychlosti kol); stejny
        // volatile vzor jako lastImu. null = stav motoru jeste nedosel (napr. DummyMotors bez
        // zdroje zprav) -> nouzove zastaveni se NEuplatnuje, robot normalne jede.
        private volatile IMotorState lastMotor;

        /// <summary>
        /// Jedno nastaveni <see cref="Regulator"/>. NOVY slot = cerstvy regulator (i kdyz je to tataz
        /// instance). Regulator a jeho cerstvost jsou tak JEDNA volatile reference: do 11. 10. 2026 to
        /// byly dva zapisy (regulator + priznak) a tik, ktery se vklinil mezi ne, videl regulator
        /// a cerstvost z ruznych nastaveni - novy posoudil podle stari stareho, nebo stary jel na takt
        /// jako cerstvy (nalez revize opravy (d), lp-kolize-pri-stani).
        /// </summary>
        private sealed class RegulatorSlot
        {
            public readonly IRegulator Reg;
            public RegulatorSlot(IRegulator reg) { Reg = reg; }
        }

        // Aktualni regulator (nizsi smycka jej jede; vyssi smycka jej atomicky prehazuje pres Regulator).
        private volatile RegulatorSlot slot;
        private RegulatorSlot tickSlot;          // slot, ktery tik naposledy prevzal (jen vlakno tiku)
        private DateTime lastRegulatorTick;      // cas prevzeti tickSlot (v case tiku)
        private double lastForward;              // posledni dopredna rychlost (pro nouzove dobrzdeni)

        // Slot, jehoz regulator smycka uz NEJEDE (viz IsDriving): zastaraly, dopredny prikaz po nem
        // dobrzdil na nulu a robot stal. Nastavuje ho tik; novy slot ho prekryje sam (porovnava se
        // identita slotu).
        private volatile RegulatorSlot spentSlot;

        // Skrceni hlaseni poruch taktu: takt jede ~10x/s, trvala porucha by jinak zaplavila Trace
        // a s nim i zaznam, ve kterem se ta porucha hleda. Hodiny jsou cas TAKTU (ne stroje), aby
        // to pri prehravani zaznamu i v testech vychazelo stejne.
        private DateTime hlaseniTik;
        private readonly Diagnostics.PoruchaHlasic hlasic;

        // Hlidac velkeho biasu kompasu tu byl do 29. 11. 2026 (jen Trace nad RobotStateMsg). Presunul
        // se do mapperu (DefaultMeasurementMapper.CompassBiasGuard), protoze pojistka ma kompas pri
        // alarmu vyradit z fuze, a to musi umet i prehravani zaznamu, ktere ControlLoop nespousti.
        // Dva hlidace by hlasily tutez epizodu dvakrat s ruznym casovanim.

        /// <summary>
        /// Regulator, ktery smycka jede (bodovy <see cref="PointRegulator"/> nebo dráhový <see cref="PathResult"/>).
        /// Nastavuje ho vyssi ridici smycka (mapa/OSM -> <see cref="IPathPlanner.Plan"/>); vymena je atomicka
        /// (volatile). <c>null</c> = zadny cil -> robot stoji (bezpecny stav). Kdyz se regulator dele nez
        /// <see cref="Profile.PathControlTimeOut"/> neaktualizuje, smycka nouzove dobrzdi po posledni trase.
        /// Viz doc/path-following.md.
        /// </summary>
        public IRegulator Regulator
        {
            get => slot?.Reg;
            set => slot = new RegulatorSlot(value);
        }

        /// <summary>
        /// Jede smycka regulator <paramref name="reg"/>? <c>false</c>, kdyz uz neni aktualni (vymenil ho
        /// nekdo jiny, nebo je <c>null</c>), nebo kdyz je <b>dojety</b>: zastaraly (dele nez
        /// <see cref="Profile.PathControlTimeOut"/> bez obnovy), dopredny prikaz po nem dobrzdil na
        /// nulu a kola stala (neznamy stav motoru = stoji). Dojety regulator je pro tik <b>mrtvy</b>:
        /// posila (0, 0) bez ohledu na nej, i kdyz se kola pak znovu pohnou (strceni, tik enkoderu,
        /// vypadkovy ramec motoru), dokud nepride NOVE nastaveni <see cref="Regulator"/>.
        ///
        /// <para>Pro <see cref="Occupancy.LocalNavigator"/>: kontrola kolize rozjete drahy ma smysl,
        /// jen dokud ji smycka jede - jejim jedinym zasahem je zahodit regulator, a u dojeteho to
        /// nic nezmeni (oprava (d), lp-kolize-pri-stani, 11. 10. 2026). Proto musi byt „dojety"
        /// TRVALE (revize 11. 10. 2026: puvodne se jen zapamatoval, ale nulovani rotace se kazdy takt
        /// posuzovalo znovu, takze po pohnuti kol smycka zase tocila podle drahy, kterou uz nikdo
        /// nehlidal).</para>
        /// </summary>
        public bool IsDriving(IRegulator reg)
        {
            var s = slot;
            return reg != null && s != null && ReferenceEquals(s.Reg, reg) && !ReferenceEquals(spentSlot, s);
        }

        /// <summary>
        /// Soustava, ve ktere regulator dostava pozu (parametr <c>localframe=</c>). Musi byt TATAZ
        /// jako <see cref="Occupancy.LocalNavigator.Frame"/>: draha je z lokalni vrstvy, takze
        /// v odometricke soustave ji regulator musi porovnavat s odometrickou pozou. Do
        /// <see cref="RobotStateMsg"/> jde dal cely stav (globalni i odometricka poza).
        /// </summary>
        public LocalFrame Frame { get; set; } = LocalFrame.World;

        /// <inheritdoc/>
        public StopHold StopRequest(string duvod) => holds.StopRequest(duvod);

        /// <inheritdoc/>
        public bool IsHeld => holds.IsHeld;

        /// <inheritdoc/>
        public System.Collections.Generic.IReadOnlyList<string> HoldReasons => holds.HoldReasons;

        /// <summary>
        /// DIAGNOSTIKA: posledni stav motoru, ktery smycka prevzala (podle nej se uplatnuje nouzove
        /// zastaveni a posuzuje, zda kola stoji). <c>null</c> = zadny stav jeste nedosel.
        /// </summary>
        public IMotorState LastMotorState => lastMotor;

        /// <summary>
        /// Volitelny zdroj SKUTECNE pozy (ground truth) - nenulovy jen pri virtualnim HW.
        /// Kdyz je nastaveny, smycka emituje <see cref="Logs.GroundTruthMsg"/> na temze tiku a se
        /// stejnym casem jako <see cref="RobotStateMsg"/>, takze rozdil obou zprav v jednom taktu
        /// je primo chyba odhadu (viz doc/virtual-hw.md).
        ///
        /// <para>Zamerne <c>Func</c>, a ne odkaz na simulovaneho robota: ridici smycka nema duvod
        /// vedet o simulaci, a virtualni HW se da za behu zapnout i vypnout (funkce smi vratit
        /// <c>null</c> - pak se nic neemituje).</para>
        /// </summary>
        public Func<DateTime, Logs.GroundTruthMsg> GroundTruthAt { get; set; }

        /// <param name="engine">Fuzni engine (dotazovany na tiku).</param>
        /// <param name="motor">Motory (Run: realny driver, Simulate: <see cref="DummyMotors"/>).</param>
        /// <param name="clock">Hodiny (zdroj "ted" pro <see cref="Pump"/>).</param>
        /// <param name="scheduler">Scheduler periodickych taktu.</param>
        /// <param name="period">Perioda taktu; default <c>Profile.Ts</c> ms.</param>
        /// <param name="wheelBase">Rozchod kol pro prepocet <c>dif = RotationSpeed * rozchod / 2</c>
        /// (dif je offset na kolo - viz OnTick); default <c>Profile.Rozchod</c>.</param>
        /// <param name="cameras">Volitelny pull kamer (krok 3): na kazdem tiku se pullnou nejnovejsi
        /// snimky a cely <see cref="CameraFrame"/> se forwardne na <see cref="MessageProcessor.Output"/>.
        /// null = smycka kamery nepulluje (napr. testy nebo bezvize rezim).</param>
        /// <param name="pathTimeout">Timeout zastaralosti drahy; default <c>Profile.PathControlTimeOut</c> ms.</param>
        public ControlLoop(AsyncFusionEngine engine, IMotorControl motor,
                           IClock clock, IScheduler scheduler,
                           TimeSpan? period = null, double? wheelBase = null,
                           ICameraPullSource cameras = null, TimeSpan? pathTimeout = null)
        {
            this.engine = engine ?? throw new ArgumentNullException(nameof(engine));
            this.motor = motor ?? throw new ArgumentNullException(nameof(motor));
            this.clock = clock;
            this.scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
            this.wheelBase = wheelBase ?? Profile.Rozchod;
            this.cameras = cameras;
            this.period = period ?? TimeSpan.FromMilliseconds(Profile.Ts);
            this.pathTimeout = pathTimeout ?? TimeSpan.FromMilliseconds(Profile.PathControlTimeOut);
            // Hodiny skrtice = cas TAKTU (nastavuje ho Hlas), ne hodiny stroje.
            hlasic = new Diagnostics.PoruchaHlasic(hodiny: () => hlaseniTik);

            registration = scheduler.Register(this.period, OnTick);
        }

        /// <summary>Vhodny helper pro Run: napumpuje scheduler aktualnim casem hodin.</summary>
        public void Pump()
        {
            if (clock != null)
                scheduler.PumpDue(clock.Now);
        }

        /// <inheritdoc/>
        /// <remarks>
        /// OTEVRENY UKOL (registr <c>lok-ekf-pitch-roll-stav</c>): tady vyhrava "posledni doslé" IMU.
        /// <see cref="IMUState"/> identitu zdroje od 4. 9. 2026 nese (<see cref="IMUState.Name"/>),
        /// ale tenhle kod ji nepouziva - pri dvou IMU by Roll/Pitch mohly mezi tiky preskakovat mezi
        /// cidly s jinou montazi a kvalitou. Dnes nehrozi: od 26. 9. 2026 se zaklada jen VN100 (T265
        /// ne). Navic to obchazi fuzi (bez gatingu, bez kovariance, bez dopredikovani do casu tiku).
        /// Spravne reseni: mit pitch/roll ve STAVU EKF a brat je z <see cref="RobotState"/> jako
        /// ostatni slozky - pak tento Consume i <see cref="lastImu"/> zmizi. Mezikrok vyberem IMU
        /// podle jmena/kurzu autor 30. 9. 2026 zamitl; naklony pujdou do EKF spolu s odhadem chyb
        /// senzoru. Viz doc/ekf-fusion.md → "Pitch/Roll patri do stavu EKF".
        /// </remarks>
        protected override void Consume(Message msg)
        {
            // Ridici smycka odebira posledni IMU (kvuli Roll/Pitch) a posledni stav motoru
            // (kvuli nouzovemu zastaveni - viz OnTick).
            if (msg is IMUState imu)
                lastImu = imu;
            else if (msg is IMotorState motorState)
                lastMotor = motorState;
        }

        /// <summary>
        /// Jeden takt ridici smycky v case <paramref name="tk"/> (bod mrizky).
        ///
        /// <para>⚠️ <b>Vypocet je obaleny try/catch a vyjimka znamena <c>Drive(0,0)</c>.</b> Bez toho
        /// vypadne takt jeste PRED <c>motor.Drive</c>, vyjimka projde <see cref="Scheduler.PumpDue"/>
        /// (kde navic preskoci zbytek davky) az do casovace runtime a tam se spolkne — trvale
        /// hazejici regulator (NaN v poze, degenerovany usek) by tedy znamenal: zadny prikaz, zadna
        /// stopa, a <b>posledni rychlost zustane v motorove jednotce</b>, dokud ji nesrazi jeji
        /// vlastni 500ms watchdog (rampou, ne tvrdou nulou). Bezpecny stav je stat.</para>
        ///
        /// <para>Forward snimku je <b>mimo</b> ten try: porucha rizeni nesmi zaroven oslepit zaznam,
        /// ze ktereho se ta porucha bude dohledavat.</para>
        /// </summary>
        private void OnTick(DateTime tk)
        {
            // Vize: pullni nejnovejsi snimky kamer (grid pro rizeni; cely ramec na Stream). Pullujeme
            // NA ZACATKU tiku, aby rizeni melo k dispozici nejcerstvejsi grid. Forward na Stream az
            // po vypoctu rizeni (viz nize), aby zaznam mel prirozene poradi: snimek -> stav -> prikaz.
            IReadOnlyList<CameraFrame> frames = null;
            // Trace, ne Debug: v Release (a ten bezi na zarizeni) by po vypadku vize nezustala stopa.
            try { frames = cameras?.PullLatest(); }
            catch (Exception ex) { Hlas(tk, "pull snimku selhal", ex); }

            try { Rizeni(tk); }
            catch (Exception ex) { ZastavPoVyjimce(tk, ex); }

            if (frames != null)
                for (int i = 0; i < frames.Count; i++)
                    ForwardFrame(frames[i]);
        }

        /// <summary>Vlastni vypocet taktu (vse mezi odhadem stavu a odeslanim prikazu).</summary>
        private void Rizeni(DateTime tk)
        {
            RobotState rs = engine.GetStateAt(tk);
            if (rs == null)
            {
                // Fuze neumi rict, kde robot je (tik je mimo okno historie - napr. po dlouhem
                // vypadku senzoru nebo zaseknuti smycky). Bezpecny stav = stat; radit podle
                // neznamé pozy je horsi nez nejet.
                lastForward = 0;
                motor.Drive(0, 0);
                return;
            }

            // Roll/Pitch: s naklonem ve stavu EKF (ekftilt=, faze 5b) jsou z fuze a zustanou. Bez nej
            // je doplnime z posledniho IMU jako do 25. 11. 2026 (stara cesta se nemaze, dokud novou
            // nepotvrdi A/B; doc/plan-ekf-faze5-naklony.md § 8).
            if (rs.TiltSource != Fusion.TiltSource.Fusion)
            {
                var imu = lastImu;
                var ypr = imu?.YPR();
                if (ypr != null)
                {
                    rs.Pitch = ypr.Pitch;
                    rs.Roll = ypr.Roll;
                    rs.TiltSource = Fusion.TiltSource.LastImu;
                }
            }

            // Rizeni regulatorem (Regulator). Vyssi smycka (mapa/OSM) jej nastavuje a obnovuje;
            // grid(y) z frames budou jeho vstupem. null = zadny cil -> stani; zastaraly regulator ->
            // nouzove dobrzdeni po posledni trase. Viz doc/path-following.md.
            var s = slot;
            if (!ReferenceEquals(s, tickSlot)) { tickSlot = s; lastRegulatorTick = tk; }
            var reg = s?.Reg;
            bool spent = reg != null && ReferenceEquals(spentSlot, s);

            double forvard = 0, rotationSpeed = 0;
            bool stale = false;
            // Dojety regulator se uz ani nevola: jeho prikaz by se stejne zahodil (blok nize posle
            // (0, 0)), a volani by jen vyrabelo zavadejici stopu - vyjimku z regulatoru, ktery nikdo
            // nejede, nebo diagnostiku (PathResult.Last*) prikazu, ktery do motoru nesel.
            if (reg != null && !spent)
            {
                var r = reg.Control(rs.InFrame(Frame));
                rotationSpeed = r.RotationSpeed;
                if (tk - lastRegulatorTick > pathTimeout)
                {
                    // Zastarala draha: rizeni (smer) z posledni trasy, dopredna rychlost rampou k nule.
                    stale = true;
                    double decel = Profile.MaxAcceleration * period.TotalSeconds;
                    forvard = Math.Max(0, lastForward - decel);
                }
                else
                {
                    forvard = r.Speed;
                }
            }
            // Drzene zastaveni (StopHold): dopredna rychlost rampou k nule, smer z regulatoru se
            // drzi dal - stejne jako u zastarale drahy a ze stejneho duvodu (brzdit v zatacce po
            // posledni trase je lepsi nez pustit rizeni). Je to mechanismus pro PLANOVANE udalosti
            // (restart kamer, servisni okno), takze brzdi rampou; nouzove zastaveni nize zustava
            // tvrde a nedotcene. Viz doc/plan-drive-hold.md.
            holds.NoteMotorState(lastMotor);
            bool held = holds.IsHeld;
            if (held)
            {
                double decelHold = Profile.MaxAcceleration * period.TotalSeconds;
                forvard = Math.Max(0, lastForward - decelHold);
                if (holds.Standing == true) rotationSpeed = 0;
            }

            // Zastarala draha a robot UZ STOJI: rotace z regulatoru se nuluje. Smer z posledni trasy
            // ma smysl, dokud se po ni dobrzduje (zatacka za jizdy); jakmile je dopredny prikaz na
            // nule a kola stoji, je to otaceni na miste k draze, ktera uz neplati. Nalezeno
            // 5. 10. 2026 v 20260929-151634.rec: po uvolneni holdu (zotaveni kamer) prisel novy plan
            // az za 8,7 s a robot se mezitim tocil na miste -0,5 rad/s, az obsluha zmackla nouzove
            // zastaveni (lp-zastaraly-regulator-toci-na-miste, rozhodnuti autora).
            // Neznamy stav motoru (bez mereni) se bere jako stani: podle naseho prikazu robot stoji
            // a k neplatne draze ho otacet neni proc. Platny plan s nulovou rychlosti (otoceni na
            // miste z planovace) se NETYKA - to je zamer, ne zbytek stare drahy.
            //
            // Tentyz stav znamena, ze smycka regulator uz NEJEDE (IsDriving): slot se zamkne jako dojety
            // a od pristiho taktu se regulator ani nevola (vetev vyse), takze je mrtvy TRVALE - i kdyz
            // se kola pak pohnou. Bez toho by po strceni nebo tiku enkoderu zacal znovu tocit na miste
            // a samo by se to udrzelo (otaceni kola roztoci), zatimco LocalNavigator by jeho drahu uz
            // nehlidal (lp-kolize-pri-stani, oprava (d); nalez revize 11. 10. 2026).
            if (stale && forvard <= 0 && holds.Standing != false)
            {
                rotationSpeed = 0;
                spentSlot = s;
            }

            // Nouzove zastaveni: dopredna rychlost na nulu, rotace az kdyz robot SKUTECNE stoji.
            // Dokud se kola jeste toci, ma smysl drzet zatoceni podle regulatoru (jako kdyz se brzdi
            // v zatacce); jak robot stoji, rotaci nulujeme, aby se netocil na miste - a posledni
            // odeslany prikaz je (0,0), takze po uvolneni stopu nevznika zadny transient.
            //
            // Porovnava se na PRESNOU nulu, bez epsilonu: MotorStateBase.LeftWheelSpeed je
            // prirustek enkoderu / FramePickupPeriod (SDC2160Ex posila leftEnc - lastLeftEnc), tedy
            // nefiltrovana hodnota, ktera je pri nulovem prirustku presne 0. Motory jsou navic
            // rizene pozicne ve zpetne vazbe, takze "nepohnul se ani tik" znamena "stoji".
            //
            // Skutecne brzdeni (a bezpecnost) resi radic motorove jednotky, ktery na temze signalu
            // dela totez (MicroBasic skript v SDC2160Ex.cs). Tady jde o konzistenci softwaru
            // s realitou: DriveCommandMsg nesmi tvrdit "jedu", kdyz robot stoji, posledni odeslany
            // prikaz nesmi byt zastaraly a vyssi vrstvy musi vedet, ze stani neni zasek.
            // Viz doc/robotour-mission.md.
            var mot = lastMotor;
            bool emergencyStop = mot != null && mot.IsEmergencyStop;
            if (emergencyStop)
            {
                forvard = 0;
                bool standing = mot == null || (mot.LeftWheelSpeed == 0 && mot.RightWheelSpeed == 0);
                if (standing) rotationSpeed = 0;
            }

            lastForward = forvard;

            // dif je OFFSET NA KOLO, ne rozdil rychlosti kol: driver ho k jednomu kolu pricte a od
            // druheho odecte (MicroBasic skript: motor1 = -(curSpeed+curRotSpeed),
            // motor2 = curSpeed-curRotSpeed). Plati tedy vR - vL = omega*rozchod = 2*dif, takze
            // dif = omega * rozchod / 2. Bez pulky by robot zataceL DVAKRAT rychleji, nez regulator
            // chce. Totez pulkovani ma predchozi generace (Drive(ReqSpeed, ReqRotationSpeed*Rozchod/2))
            // i TrapezoidMotionProfile (rozchod2 = rozchod/2 jako rameno pro prepocet omega <-> kolo).
            //
            // ZNAMENKO: rotationSpeed je +CCW (vlevo), ale IMotorControl.Drive dokumentuje dif>0 jako
            // PRAVE otaceni a SDC2160Ex jeste posila -CalcSpeed(dif). Z kodu se to rozhodnout neda
            // (zalezi i na tom, ktere kolo je motor 1). Prokazane JIZDOU: robot od 7. 9. 2026 venku
            // sleduje drahu (FreeRun, Track, Robotour) - s otocenym znamenkem by zatacel od drahy
            // a regulator by divergoval. Uzavreno 21. 9. 2026, viz doc/path-following.md
            // -> "Znamenko rotace: prokazano jizdou".
            double dif = rotationSpeed * wheelBase / 2.0;
            motor.Drive(forvard, dif);

            EmitDerived(new RobotStateMsg(rs));

            // Ground truth (jen virtualni HW) - se STEJNYM casem jako RobotStateMsg, aby rozdil
            // obou zprav v jednom taktu byl primo chyba odhadu. Viz GroundTruthAt.
            var truthSource = GroundTruthAt;
            if (truthSource != null)
            {
                try
                {
                    var truth = truthSource(rs.TimeStamp);
                    if (truth != null) EmitDerived(truth);
                }
                catch (Exception ex) { Hlas(tk, "zdroj skutecnosti (ground truth) selhal", ex); }
            }

            EmitDerived(new DriveCommandMsg
            {
                Speed = forvard,
                RotationSpeed = rotationSpeed,
                Forvard = forvard,
                Dif = dif,
                EmergencyStop = emergencyStop,
                Held = held,
                TimeStamp = tk
            });
        }

        /// <summary>
        /// Odpoved na vyjimku ve vypoctu taktu: <b>zastavit</b> a nechat stopu.
        ///
        /// <para>Prikaz jde do motoru i do <see cref="DriveCommandMsg"/>, aby zaznam netvrdil „jedu",
        /// kdyz robot ma stat — tataz zasada jako u nouzoveho zastaveni ve smycce.</para>
        /// </summary>
        private void ZastavPoVyjimce(DateTime tk, Exception ex)
        {
            lastForward = 0;

            // Poradi je zamerne: nejdriv motory (to je ta bezpecnostni cast), teprve pak hlaseni
            // a zprava. Kdyby Drive sam hazel (mrtvy UART), stopa se stejne porizuje nize.
            try { motor.Drive(0, 0); }
            catch (Exception ex2) { Hlas(tk, "po vyjimce v taktu nejde zastavit motory", ex2); }

            Hlas(tk, "vyjimka ve vypoctu taktu -> Drive(0,0)", ex);

            try
            {
                EmitDerived(new DriveCommandMsg
                {
                    Speed = 0, RotationSpeed = 0, Forvard = 0, Dif = 0,
                    EmergencyStop = false, Held = false, TimeStamp = tk
                });
            }
            catch (Exception ex3) { Hlas(tk, "po vyjimce v taktu nejde emitovat prikaz", ex3); }
        }

        /// <summary>
        /// Hlaseni poruchy taktu do <c>Trace</c>, <b>skrcene</b>.
        ///
        /// <para>⚠️ Skrceni neni kosmetika: takt jede desetkrat za sekundu, takze trvala porucha by
        /// jinak zaplnila <c>Trace</c> (a tim i zaznam, ze ktereho se hleda pricina) a narazila na
        /// strop <c>TraceInfoBridge.MaxPerSecond</c> — prvni, tedy nejzajimavejsi, hlaska by se
        /// v zaplave ztratila. Prvni vyskyt jde ven vzdy a cely; dalsi az po periode
        /// <see cref="Diagnostics.PoruchaHlasic"/> i s poctem potlacenych.</para>
        ///
        /// <para>Meri se casem TAKTU, ne hodinami stroje — pri prehravani zaznamu i v testech to
        /// pak vychazi stejne.</para>
        /// </summary>
        private void Hlas(DateTime tk, string co, Exception ex)
        {
            hlaseniTik = tk;
            hlasic.Hlas("ControlLoop: " + co, ex);
        }

        /// <summary>
        /// Forwardne surovy snimek kamery na <see cref="MessageProcessor.Output"/> (-> Stream). Nejde
        /// o odvozeny vysledek vypoctu, ale o pruchozi surove mereni; <see cref="MessageProcessor.Output"/>
        /// se ale pripojuje jen na Stream (ne do grafu zpracovani), takze je to bezpecny forward.
        /// </summary>
        private void ForwardFrame(CameraFrame frame)
        {
            if (frame != null) EmitDerived(frame);
        }

        /// <summary>
        /// Zastavi smycku — a <b>zastavi motory</b>.
        ///
        /// <para>⚠️ <b>Ta druha pulka je podstatna.</b> Odregistrovanim taktu prestanou chodit prikazy,
        /// ale <b>posledni odeslana rychlost zustane v motorove jednotce</b> a robot jede dal, dokud
        /// ji nesrazi jeji vlastni 500ms watchdog — rampou, ne tvrdou nulou. Tudy jde SIGTERM,
        /// <c>/stop</c>, <c>/poweroff</c> i prestavba runtime pri volbe mise (<c>ARBotRuntime.Stop()</c>
        /// zastavuje smycku jako stupen zpracovani), takze „ukoncit aplikaci" musi znamenat „stat".</para>
        ///
        /// <para>Poradi: nejdriv odregistrovat takt (aby uz nikdo neposlal nenulovy prikaz PO nasi
        /// nule), pak nula, teprve pak <c>base.Stop()</c> — ten dojizdi frontu zprav.</para>
        /// </summary>
        public override void Stop()
        {
            registration?.Dispose();

            lastForward = 0;
            try { motor.Drive(0, 0); }
            catch (Exception ex)
            {
                // Trace, ne Debug: pri vypnuti na zarizeni je tohle jedina stopa po tom, ze se
                // robota nepodarilo zastavit softwarove.
                System.Diagnostics.Trace.WriteLine($"ControlLoop.Stop: motory nejde zastavit: {ex}");
            }

            base.Stop();
        }
    }
}
