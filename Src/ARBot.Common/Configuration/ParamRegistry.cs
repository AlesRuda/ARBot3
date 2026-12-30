using System;
using ARBot.Common.Regulators;
using System.Collections.Generic;
using System.Globalization;
using ARBot.Common.Missions;
using ARBot.Common.Vision.Synthetic;
using ARBot.Common.Fusion;
using ARBot.Common.Occupancy;

namespace ARBot.Common.Configuration
{
    /// <summary>
    /// Seznam VSECH konfiguracnich parametru aplikace - jedine misto, kde parametr vznika, a od
    /// 4. 9. 2026 i jedine misto, odkud se cte: kazdy parametr je verejne staticke pole typovaneho
    /// odkazu (<see cref="BoolParam"/>, <see cref="DoubleParam"/>, <see cref="StringParam"/>,
    /// <see cref="PathParam"/>), takze se cte <c>ParamRegistry.NoUart.Value</c>. Spatny klic se
    /// nepreloži, misto cteni najde <i>Find references</i>, a default je definovany presne jednou.
    ///
    /// <para><b>Jmeno pole = klic v PascalCase</b> (<c>no_uart</c> -&gt; <c>NoUart</c>,
    /// <c>st_images_active</c> -&gt; <c>StImagesActive</c>); shodu hlida
    /// <c>ParamRegistryGuardTests</c> reflexi. Popis, kategorie a validace jsou u deklarace, panel
    /// Konfigurace i zapis profilu jedou nad <see cref="All"/>.</para>
    ///
    /// <para><b>Defaulty z kodu se nepisou rucne:</b> co ma pravdu v <see cref="Profile"/>
    /// (<c>maxspeed</c>, <c>safedist</c>, porty UART) nebo v konfiguracni tride
    /// (<c>freerunlook</c> = <see cref="FreeRunConfig.LookaheadM"/>, <c>depotfix</c>,
    /// <c>depthnoise</c>/<c>grassrough</c>/<c>grassheight</c> = <see cref="SyntheticSceneOptions"/>),
    /// si registr pri startu PRECTE (<see cref="Fmt"/>). Driv tu byla textova kopie s varovanim
    /// "kdyz se zmeni tam, musi se zmenit i tady" - a presne to se 3. 9. 2026 delalo rucne. Porty
    /// UART byly "default z kodu podle detekce", ve skutecnosti jsou to konstanty podle platformy
    /// (<c>#if IsX64</c> / <c>IsARM64</c>) - ty ted bydli v <see cref="Profile"/>.</para>
    ///
    /// <para>Statická inicializace: pole se plni v poradi deklarace a kazde se pres <see cref="Add{T}"/>
    /// zapise do <see cref="All"/>, ktery je deklarovany jako prvni. <see cref="Profile"/> ani
    /// konfiguracni tridy na registr nesahaji, takze cyklus nevznika. Viz doc/configuration.md.</para>
    /// </summary>
    public static class ParamRegistry
    {
        private static readonly List<ParamDef> all = new List<ParamDef>();

        /// <summary>Vsechny parametry v poradi deklarace (kategorie po kategoriich).</summary>
        public static IReadOnlyList<ParamDef> All => all;

        private const string K_HW = "Hardware";
        private const string K_RIZENI = "Rizeni a planovani";
        private const string K_MAPA = "Mapy a svet";
        private const string K_FUZE = "Fuze a lokalizace";
        private const string K_VIZE = "Vize";
        private const string K_MISE = "Mise";
        private const string K_SIM = "Virtualni HW a simulace";
        private const string K_DIAG = "Diagnostika";
        private const string K_TEST = "Self-test a snimky";

        // CS1591 (verejny clen bez XML dokumentace) je pro deklarace parametru vypnuty ZAMERNE:
        // popis parametru je argument description u deklarace (ukazuje ho panel Konfigurace)
        // a druha kopie v XML komentari by se od nej casem rozesla.
        // Rozsah je jen tyhle deklarace (115 k 9. 11. 2026); metody pod nimi audit hlida dal.
        // Viz doc/plan-komentare-kodu.md, faze 2.
#pragma warning disable CS1591

        // --- Hardware -----------------------------------------------------------------
        public static readonly BoolParam NoUart = Bool("no_uart", "false", K_HW,
              "Preskoci UART senzory (IMU/GPS/motor). Odpojene drivery hazi vyjimky v tesne "
              + "smycce, coz zkresluje mereni vykonu vizualni cesty.");
        public static readonly DoubleParam MaxSpeed = Num("maxspeed", Fmt(Profile.MaxAllowedSpeed), K_HW,
              "Strop rychlosti jizdy [m/s]. Prenese se do Profile.MaxAllowedSpeed pri startu, "
              + "takze plati pro CELE rizeni naraz: driver motoru, rychlostni profil i "
              + "rychlostni obalku lokalniho planovace. Musi byt > 0; hodnota nad technicky "
              + "dosazitelnou rychlost se orizne (s hlaskou). Default je hodnota z Profile pro "
              + "tuto platformu.", ParamParsers.Kladne);
        public static readonly StringParam UartAHRS = Text("UartAHRS", Profile.PortAHRS, K_HW,
              "Seriovy port IMU (VN100). Default podle platformy (Profile.PortAHRS: Windows COM5, "
              + "OrangePI /dev/serial/by-id/...). Prazdny = senzor se nezaklada.");
        public static readonly StringParam UartMotor = Text("UartMotor", Profile.PortMotor, K_HW,
              "Seriovy port ridici jednotky motoru (SDC2160). Default podle platformy (Profile.PortMotor).");
        public static readonly StringParam UartGPS = Text("UartGPS", Profile.PortGPS, K_HW,
              "Seriovy port GPS (uBlox). Default podle platformy (Profile.PortGPS).");
        /// <summary>Cesta k chytre BMS: off / uart (port <see cref="UartBms"/>) / ble (adresa <see cref="BmsBle"/>).</summary>
        public static readonly StringParam Bms = Vycet("bms", Profile.BmsMode, new[] { "off", "uart", "ble" }, K_HW,
              "Cesta k chytre BMS JBD (jen cteni stavu baterie): 'ble' = Bluetooth LE na adresu bmsble= "
              + "(vychozi na Orange Pi od 22. 12. 2026), 'uart' = prevodnik na portu UartBms= (zalozni cesta; "
              + "vychozi jinde, s prazdnym UartBms= se BMS nezaklada), 'off' = BMS nezakladat. Pres BLE "
              + "drzi robot jedine spojeni, ktere BMS prijme, takze aplikace v mobilu se nepripoji - na "
              + "ni bms=off. Viz doc/plan-bms-jbd.md, doc/hardware.md.");
        /// <summary>Adresa Bluetooth BMS pro <c>bms=ble</c>.</summary>
        public static readonly StringParam BmsBle = Slozeny("bmsble", Profile.BmsBle, ParamParsers.BleAdresa, K_HW,
              "Adresa Bluetooth BMS pro bms=ble (AA:BB:CC:DD:EE:FF). Default podle platformy (Profile.BmsBle: "
              + "na Orange Pi BMS tohoto robotu, jinde prazdna = BMS se nezaklada). Spojeni se navazuje "
              + "az prvnim dotazem; kdyz BMS neni v dosahu, zkousi se znovu po 5 s az 60 s.");
        public static readonly StringParam UartBms = Text("UartBms", Profile.PortBms, K_HW,
              "Seriovy port chytre BMS JBD pro bms=uart (v robotu DP04S007 pres prevodnik USB-UART, RS485 "
              + "nema; 9600 Bd; zem UART je B-, takze galvanicky oddeleny prevodnik a pin 4 nikam - ma "
              + "12,7 V). Prazdny = BMS se nezaklada (vychozi na vsech platformach). Jen cteni. Viz "
              + "doc/plan-bms-jbd.md.");
        public static readonly DoubleParam BatWarn = Num("batwarn", "11.6", K_HW,
              "Prah varovani napeti baterie [V] - median za 5 s z motorove jednotky; pod nim cervena "
              + "radka v hlavicce stranky nahledu a hlaska do Trace (jen pri prechodu, navrat o 0,2 V "
              + "vys). 0 = nevarovat (napeti se ukazuje dal). Hodnota je v udajich JEDNOTKY, ne na "
              + "svorkach: 4 clanky LiFePO4, jednotka po nabiti hlasila 12,5 V, robot jezdil na 11,8 V "
              + "a na Robotouru 19. 9. 2026 vypnul na 10,0-10,6 V (prov-baterie-na-strance). "
              + "Start mise se neblokuje.", ParamParsers.Nezaporne);
        public static readonly DoubleParam BatWarnSoc = Num("batwarnsoc", "20", K_HW,
              "Prah varovani stavu nabiti baterie [%] podle BMS; pod nim cervena radka v hlavicce stranky "
              + "nahledu a hlaska do Trace (jen pri prechodu, navrat o 5 % vys). Plati, dokud chodi cerstva "
              + "data z BMS (bms=); bez nich se varuje podle napeti (batwarn=). 0 = nevarovat.",
              ParamParsers.BatWarnSoc);
        // Model magnetickeho pole v senzoru (8. 9. 2026). Je to NASTAVENI SENZORU (zapis do
        // registru 83 VN100), proto Hardware, ne Fuze - ta si jen odnasi dusledek v kurzu.
        public static readonly BoolParam NeoPixel = Bool("neopixel", "true", K_HW,
              "LED pasek WS2812 (36 LED: predni svetla, blinkry, brzda, couvani, nouzove "
              + "zastaveni) pres SPI /dev/spidev4.0 (pin 13) - jen na Orange Pi (Armbian), jinde se "
              + "ignoruje. Kdyz SPI nejde otevrit (overlay, prava), robot jede dal bez LED a duvod "
              + "je v Trace. false = pasek se nezaklada. Viz OrangePi5Ultra/POSTUP.md.");
        public static readonly BoolParam MagModel = Bool("magmodel", "true", K_HW,
              "Nastavit VN100 model magnetickeho pole podle polohy robota (registr 83), jednorazove "
              + "po prvnim kvalitnim fixu GPS. Bez nej drzi VN referenci natvrdo v registru 21 a ta "
              + "je pro nas MIMO: bez deklinace (kurz je magneticky, ne k pravemu severu, u nas o ~5 "
              + "stupnu) a se sklonem 60,9 misto ~65,7 stupne, proti kteremu VPE porovnava mereny "
              + "sklon. ⚠️ NEOVERENO NA HW; magmodel=false vrati chovani do 8. 9. 2026 (kvuli A/B). "
              + "Po nastaveni se kurz skokem zmeni o deklinaci a VPE se dotahuje ~100-170 s. "
              + "Viz doc/imu-and-frames.md.");

        public static readonly BoolParam VnVelAid = Bool("vnvelaid", "false", K_HW,
              "Velocity aiding VN100: rychlost z kol (vL+vR)/2 do registru 50 (5 Hz, jen RAM), aby VPE "
              + "odecetla dynamicke zrychleni. Dnes se registr nezapisuje a VPE predpoklada v = 0 i za "
              + "jizdy; svislice VPE pritom v epizodach ujela o 6-48 st. Kdyz kola zmlknou na 1 s, zapise "
              + "se 0. Driver registr nuluje pri kazdem Configure() (prezije pad procesu) a vzdy pred VNWNV. "
              + "Pokus pro ladeni VPE (hw-vn100-vpe-ladeni), "
              + "⚠️ NEOVERENO NA HW. Viz doc/plan-ekf-faze5-naklony.md.");

        public static readonly BoolParam VnRegs = Bool("vnregs", "false", K_HW,
              "Pri startu precist registry VN100 (21, 23, 25, 26, 35-40, 44, 50, 51, 75, 83-85; jen "
              + "VNRRG, nic se nezapisuje) a vypsat je do Trace, tedy do zaznamu. Bez toho se o nastaveni "
              + "VPE pri jizde nevi nic (registry 36-38 nikdy nikdo necetl za behu). Trva desitky sekund "
              + "na pozadi. ⚠️ NEOVERENO NA HW. Tema hw-vn100-vpe-ladeni.");

        public static readonly StringParam VnOut = Vycet("vnout", "v5", new[] { "v5", "v6" }, K_HW,
              "Binarni vystup VN100: v5 = dosavadni (Accel, Gyro, Mag, UncompMag, UncompGyro, Temp, Ypr, "
              + "YprU; 96 B, 83 % linky), v6 = misto UncompMag (je shodne s Mag) nekompenzovany "
              + "akcelerometr UncompAccel a stav VPE VpeStatus (98 B, 85 %; IMUState verze 6). "
              + "⚠️ NEOVERENO NA HW. Tema hw-vn100-vpe-ladeni.");

        // --- Rizeni a planovani -------------------------------------------------------
        // Jak se robot ROZHODUJE, kudy a jak rychle jet - ne cim je osazeny. Do 12. 9. 2026 to
        // bylo pod Hardware, kde to nikdo nehledal (a 'smooth' tam vyslovene drhlo).
        // Pozor: kategorie musi zustat v All SOUVISLA, jinak ParamFile.Format vypise jeji
        // nadpis v profilu dvakrat. Hlida to ParamRegistryTests.
        public static readonly StringParam Envelope = Vycet("envelope", "directional", new[] { "directional", "radial" }, K_RIZENI,
              "Model rychlostniho stropu z odstupu od prekazek v lokalnim planovaci: 'directional' "
              + "(vychozi od 3. 9. 2026: podel prekazky uzka rampa, kolmo na ni brzdna draha) nebo "
              + "'radial' (puvodni jedina rampa SafeDist..PrefDist bez ohledu na smer - pro A/B).");
        public static readonly StringParam Smooth = Vycet("smooth", "time", new[] { "time", "passable" }, K_RIZENI,
              "Pravidlo, podle ktereho vyhlazovani drahy (string-pulling) prijima zkratky: 'time' "
              + "(vychozi od 8. 9. 2026: zkratka se prijme, jen kdyz nezhorsi jizdni cas) nebo "
              + "'passable' (puvodni: staci tvrdy odstup SafeDist podel usecky - pro A/B). "
              + "Puvodni pravidlo optimalizovalo DELKU, kdezto A* CAS, takze zahazovalo objizdku, "
              + "kterou cena koupila, a drahu pritisklo na mez prujezdnosti.");
        public static readonly BoolParam SmoothCorners = Bool("smoothcorners", "true", K_RIZENI,
              "Druhy pruchod vyhlazovani s poctivym casem ROHU (od 5. 10. 2026, jen pri smooth=time): "
              + "po sobe jdouci uzly se slouci do jedine usecky jete nejvyssi rychlosti, ktera se vejde pod "
              + "obalku, kdyz ji regulator odjede rychleji nez puvodni lomenou caru i s jejimi rohy "
              + "(strop rohu jako v PathPlanneru). Bez nej zustaly v uzkem sikmem pruchodu schody 45° po "
              + "bunkach a regulator na nich lezl 0,04-0,10 m/s pri obalce 0,6-0,9 "
              + "(lp-schody-v-uzine-regulator-brzdi). false = puvodni chovani (A/B). Tvrdy odstup SafeDist "
              + "se nemeni. NEOVERENO NA HW.");
        public static readonly StringParam MotionProfile = Vycet("motionprofile", "latency", new[] { "latency", "trapezoid" }, K_RIZENI,
              "Kinematicky profil regulatoru drahy (IMotionProfile): 'latency' (vychozi od 25. 9. 2026: "
              + "spojity zakon v = -a*L + sqrt((a*L)^2 + 2a*x + ve^2) se zpozdenim smycky L, viz "
              + "motionlatency=) nebo 'trapezoid' (puvodni diskretni profil z ARBot2 - pro A/B). "
              + "Puvodni profil se pri mrkvi ve stale vzdalenosti ustali hluboko pod bezpecnou rychlosti "
              + "(1,4 m -> 0,855 m/s), kvantuje prikaz a kdyz uz robot nestihne zastavit, nebrzdi naplno "
              + "- rotace z toho kmita ~3x za sekundu. Viz doc/path-following.md.");
        public static readonly DoubleParam MotionLatency = Num("motionlatency",
              Fmt(LatencyMotionProfile.DefaultLatency), K_RIZENI,
              "Zpozdeni ridici smycky L [s] pro motionprofile=latency: robot pocita s tim, ze zacne "
              + "brzdit az za L. U cile dava zakon zesileni 1/L - mensi L = ostrejsi rizeni, ale pod "
              + "skutecnym zpozdenim (~0,2-0,25 s: takt + mrtva doba + nabeh motoru) kmita a pri "
              + "dojezdu prejede cil (simulace 25. 9. 2026: L = 0,1 prejede o 8 cm, L <= 0,15 kmita "
              + "v zatacce vic nez puvodni profil). Musi byt > 0.", ParamParsers.Kladne);
        public static readonly StringParam LocalFrame = Vycet("localframe", "odom", new[] { "world", "odom" }, K_RIZENI,
              "Soustava lokalni vrstvy (occupancy grid, lokalni planovac, regulator drahy): 'odom' "
              + "(vychozi od 5. 10. 2026, pokyn autora: odometricka poza z fuze - spojita, korekce do ni "
              + "neskacou; svetovy cil se prevadi transformaci v case snimku, takze korekce posune cil, "
              + "ne prekazky) nebo 'world' (puvodni chovani: grid se kresli globalni pozou, takze kazda "
              + "korekce z GPS, koridoru nebo korelace posune jeho obsah proti robotu, ackoli se robot "
              + "nepohnul; v simulaci 5. 10. 2026 dva skoky 0,37 / 0,40 m z koridoru). "
              + "Zmereno nad jizdami 25. a 29. 9. 2026: korekce dnes posouvaji grid za 5 s p99 "
              + "1,4-2,1 m, max 4,3 m; cenou za 'odom' je drift odometrie (2-5 % drahy v zaznamech "
              + "pred skriptem 2.1). ⚠️ NEOVERENO NA HW. Viz doc/occupancy-and-local-planning.md.");
        public static readonly DoubleParam WedgeFill = Num("wedgefill",
              Fmt(new OccupancyIntegratorConfig().WedgeFillDeg), K_RIZENI,
              "Sirka KLINU mezi zornymi poli barevnych kamer [stupne], ve kterem se dopisuje "
              + "semantika interpolovana z okoli; 0 = vypnuto (puvodni chovani pro A/B). "
              + "Barva D435 ma pri 640x480 HFOV jen 55 stupnu a kamery jsou pootocene o +-29,3, "
              + "takze primo pred robotem zbyva mezera 3,7 stupne (0,19 m ve 3 m, 0,38 m v 6 m), "
              + "kde hloubka vidi, ale barva ne - bunka tam zustava Unknown a srazi to doprednou "
              + "rychlost. NEDOPLNUJE se konstanta 'sjizdne': interpoluje se z nejblizsich bunek "
              + "pricne vlevo a vpravo, geometrie se nedoplnuje nikdy a doplnenim nemuze vzniknout "
              + "prekazka. Viz doc/occupancy-and-local-planning.md.", ParamParsers.Nezaporne);
        public static readonly StringParam ColorShadow = Vycet("colorshadow", "height", new[] { "height", "first" }, K_RIZENI,
              "Okluzni pravidlo barvy v occupancy gridu - kde se semanticky kanal NEvzorkuje, protoze barva "
              + "v tom miste obrazu patri prekazce, ne zemi za ni. 'height' (vychozi od 10. 10. 2026, "
              + "rozhodnuti autora): prekazka zakryje jen pas za svym prstencem podle sve vysky a vysky "
              + "kamery, [e, e*H/(H-h)); vrchol prekazky MeanZ + sqrt(3)*StdZ (proti MaxZ ho jeden uletly "
              + "bod nerozhodi), vlastni prstenec prekazky se nestini. 'first' = puvodni chovani pro A/B: "
              + "od prvni prekazky v azimutu dal se barva nevzorkuje vubec. Zmereno nad 46 jizdami "
              + "(ARBot.Analyze okluze): 'first' zahodi 45,7 % barevnych vzorku, ktere by se jinak zapsaly, "
              + "'height' 32,8 % - stin vrha hlavne trava blizko robotu. Bez znale vysky kamery (zaznamy "
              + "pred verzi CameraFrame 4) plati 'first'. NEOVERENO NA HW. Viz "
              + "doc/occupancy-and-local-planning.md, 'Okluze'.");
        public static readonly DoubleParam SafeDist = Num("safedist", Fmt(Profile.SafeDist), K_RIZENI,
              "TVRDY minimalni odstup od prekazek [m] pro lokalni planovac: blize je neprujezdno. "
              + "Prenese se do Profile.SafeDist pri startu (stejne jako maxspeed). Musi byt > 0. "
              + "Kdyz je >= Profile.PrefDist, PrefDist se posune nad nej se zachovanym rozestupem "
              + "(s hlaskou), jinak by LocalPlannerConfig.Validate() shodil start. "
              + "Default je hodnota z Profile.", ParamParsers.Kladne);
        public static readonly StringParam AvoidSide = Vycet("avoidside", "right", new[] { "right", "off" }, K_RIZENI,
              "Objizdeni samostatne prekazky (clovek, lavicka; do 1,5 m): 'right' (vychozi od 26. 12. 2026) = "
              + "prednostne VPRAVO, vlevo jen kdyz vpravo neni misto nebo by to zdrzelo o vic nez 5 s; zvolena "
              + "strana se drzi, robot uhne uz par metru predem a s odstupem avoiddist=. 'off' = puvodni "
              + "chovani (nejrychlejsi draha bez ohledu na stranu) pro A/B. Tvrdy odstup safedist= se nemeni. "
              + "Viz ObstacleAvoidance, lp-vyhybani-citelne-pro-lidi. NEOVERENO NA HW.");
        public static readonly DoubleParam AvoidDist = Num("avoiddist",
              Fmt(new LocalPlannerConfig().AvoidPassDistM), K_RIZENI,
              "Zadany odstup STREDU robotu od objizdene prekazky [m] pri avoidside=right. Je mekky: v uzkem "
              + "miste jede robot bliz, az na safedist=. Musi byt > 0.", ParamParsers.Kladne);
        public static readonly StringParam Blinkers = Vycet("blinkers", "ahead", new[] { "ahead", "command" }, K_RIZENI,
              "Podle ceho blikaji LED blinkry: 'ahead' (vychozi od 26. 12. 2026) = dopredu podle planu - strana "
              + "objizdeni prekazky, odboceni na trase (4 s predem), jinak smer naplanovane drahy; "
              + "'command' = puvodni pravidlo z ARBot2 (prikazana rotace nad 0,2 rad/s). Viz TurnSignal, "
              + "lp-vyhybani-citelne-pro-lidi. NEOVERENO NA HW.");
        public static readonly DoubleParam CarrotRadius = Num("carrotradius", "0", K_RIZENI,
              "Polomer cilove zony BEZNE (prujezdni) mrkve [m]; 0 = mrkev je bod. Lokalni planovac "
              + "pak nemiri na presny stred, ale do zony - a A* vrati tu jeji bunku, ktera je "
              + "NEJLEVNEJSI NA DOJETI (geometricky nejblizsi bod zony muze lezet za prekazkou). "
              + "PRI DOJEZDU DO CILE se misto teto hodnoty pouzije dojezdovy polomer, protoze dojet "
              + "kamkoli do nej uz znamena dosazeny cil - to plati vzdy a timhle parametrem se "
              + "nevypina. Zmereno 14. 9. 2026: mrkev byla nedosazitelna v 52 % planu a robot u ni "
              + "zastavoval. Viz doc/occupancy-and-local-planning.md.", ParamParsers.Nezaporne);

        // --- Mapy a svet --------------------------------------------------------------
        public static readonly PathParam Map = Cesta("map", null, K_MAPA,
              "OSM mapa, podle ktere robot jede (silnicni sit pro globalni navigaci).");
        public static readonly PathParam VisionMap = Cesta("visionmap", null, K_MAPA,
              "OSM mapa, ze ktere renderuji VIRTUALNI KAMERY - kdyz se lisi od map=, je "
              + "vnucena chyba v datech, ne v pozorovateli. Viz doc/virtual-hw.md.");
        public static readonly DoubleParam RoadWidth = Num("roadwidth", "3", K_MAPA,
              "Vychozi sirka cesty [m] pro useky, ktere ji v mape nemaji.");
        public static readonly BoolParam MapPrune = Bool("mapprune", "true", K_MAPA,
              "Zahodit z mapy OSTROVY site: komponenty souvislosti, ktere nejsou spojene s tou "
              + "nejvetsi (podle delky) pod profilem Robot. Robot se na ostrov nedostane, ale GPS ho "
              + "tam muze posadit - poza se pak prichyti na hranu ostrova a z ni nevede k zadnemu "
              + "cili trasa (soutez 19. 9. 2026: namesti spojene se siti jen schody, mise zamitala "
              + "kazdy QR kod 'nevede trasa'). Co se zahodilo, jde do Trace. false = puvodni sit.");
        public static readonly StringParam Start = Slozeny("start", null, ParamParsers.LatLonOrGps, K_MAPA,
              "Vychozi poloha: 'lat,lon[,kurzDeg]' ve stupnich, nebo 'gps' (pocka na prvni "
              + "pouzitelny fix a vypne hadani polohy z mapy).");
        public static readonly StringParam Goal = Slozeny("goal", null, s => ParamParsers.LatLon(s), K_MAPA,
              "Cil jizdy 'lat,lon' ve stupnich - protejsek ke start=. Bez nej robot pri "
              + "bezobsluznem behu stoji (regulator je null, coz je bezpecny stav).");

        // --- Fuze a lokalizace --------------------------------------------------------
        public static readonly BoolParam MapCorr = Bool("mapcorr", "false", K_FUZE,
              "Zapina korelaci occupancy gridu s mapou (odhad chyby polohy a kurzu). Ve "
              + "vychozim stavu vypnuta - stoji cele jadro. "
              + "Viz doc/map-correlation-localization.md.");
        // --- kvalita GPS fixu (6. 9. 2026) -----------------------------------------------
        // Do teto zmeny brala fuze kazdy fix, u ktereho GPSState.IsFixed rekl "ano", a vzdy
        // s tutez sigmou; pocet druzic a DOP se ignorovaly, i kdyz je zprava nese. Defaulty jsou
        // v FusionConfig, tady jen prebijeni z profilu / prikazove radky.
        public static readonly DoubleParam GpsMinSat = Num("gpsminsat", Fmt(new FusionConfig().GpsMinSatellites), K_FUZE,
              "Nejmensi pocet druzic, pri kterem se poloha z GPS jeste pouzije; 0 = nekontrolovat. "
              + "Je to fyzikalni minimum pro reseni, ne kriterium kvality - to dela gpsmaxdop= "
              + "a hlavne skalovani sigmy. Prijimac, ktery pocet druzic nehlasi, branou projde.");
        public static readonly DoubleParam GpsMaxDop = Num("gpsmaxdop", Fmt(new FusionConfig().GpsMaxDop), K_FUZE,
              "Nejvyssi pripustny DOP fixu; 0 = nekontrolovat. U-blox plni PDOP (prostorovy, "
              + "vzdy vetsi nez HDOP), takze prah je prisnejsi, nez by byl proti HDOP.");
        public static readonly DoubleParam GpsPosStd = Num("gpsposstd", Fmt(new FusionConfig().GpsPosStd), K_FUZE,
              "Sigma polohy z GPS na JEDEN fix [m] (dal se nasobi DOP, viz gpsdopsigma). "
              + "⚠️ Neni to presnost fixu, ale kolik informace se z nej smi vzit: chyba GPS je "
              + "casove KORELOVANA (stojici robot: dekorelacni cas T_d desitky sekund, 2. 9. 2026 "
              + "po kalibraci >= ~30-46 s podle tvaru autokorelace; za jizdy se chyba za 10 s zmeni "
              + "nejvys o ~0,3-0,8 m RMS - zmereno 13. 10. 2026), takze filtr, ktery bere 10 fixu "
              + "za sekundu jako nezavisle, nadsazuje informaci o radove stovky az tisice a stojicimu "
              + "robotu ujizdi poloha. Poctiva hodnota je sigma jednoho fixu nasobena "
              + "odmocninou z 2*f*T_d (jeden nezavisly vzorek na 2*T_d; 30 m odpovida T_d ~20 s pri "
              + "sigma fixu 1,5 m). Viz doc/ekf-fusion.md.");
        public static readonly DoubleParam GpsPosStdMoving = Num("gpsposstdmoving", Fmt(new FusionConfig().GpsPosStdMoving), K_FUZE,
              "Sigma polohy z GPS na jeden fix ZA JIZDY [m] (dal se nasobi DOP); 0 = vypnuto, "
              + "kazdy fix dostane gpsposstd. Kladna hodnota plati, kdyz se kola toci nebo GPS "
              + "hlasi rychlost aspon 0,3 m/s; ve stani zustava gpsposstd. Protifakt 25. 11. 2026 "
              + "(ARBot.Analyze gpsduvera): 10 misto 30 zlepsi polohu tam, kde chybi koridor, "
              + "ve stani by ale pozu tahala korelovana chyba GPS. Viz doc/plan-ekf-faze3-gps.md.");
        public static readonly BoolParam GpsDopSigma = Bool("gpsdopsigma", new FusionConfig().GpsScaleStdByDop ? "true" : "false", K_FUZE,
              "Nasobit sigma polohy z GPS hodnotou DOP (sigma = gpsposstd * max(1, DOP))? "
              + "Kvalita fixu je spojita velicina, takze slaby fix dostane malou vahu sam od sebe "
              + "misto rozhodovani prahem ano/ne.");

        public static readonly DoubleParam ImuHeadingStd = Num("imuheadingstd",
              Fmt(FusionConfig.CompassHeadingStdFloorDeg), K_FUZE,
              "Podlaha sigmy kurzu z kompasu ve STUPNICH; 0 = vypnuto (stare chovani). "
              + "Sklada se KVADRATICKY s tim, co hlasi sam senzor (YprU). "
              + "⚠️ VN100 hlasi YprU 0,06 stupne, ale jeho skutecna chyba proti GPS je 3-5 stupnu "
              + "(zmereno 12. 9. 2026, dva zaznamy) - tedy je ~60-90x presvedcenejsi, nez jaky je, "
              + "a fuze proto kurz NEVAZI, PREBIRA. YprU o tom vedet nemuze: popisuje kratkodoby "
              + "sum, ne bias vuci severu. ⚠️ Poctivy filtr z toho nebude, jen min nepoctivy - "
              + "bias je casove korelovany a filtr ho bere jako bily sum (tataz past jako "
              + "u gpsposstd). Skutecna lecba je bias kompasu jako stav EKF. "
              + "Viz doc/ekf-fusion.md a doc/imu-and-frames.md.",
              ParamParsers.ImuHeadingStd);

        public static readonly DoubleParam ImuHeadingHz = Num("imuheadinghz",
              Fmt(1.0 / new FusionConfig().CompassHeadingMinPeriodSec), K_FUZE,
              "Kadence absolutniho kurzu z kompasu do fuze [Hz]; 0 = neomezeno (kazdy vzorek, "
              + "tedy 100 Hz a stare chovani). ⚠️ Filtr bere merenia jako NEZAVISLA, ale chyba "
              + "kompasu je BIAS - pres cely beh temer konstantni (zmereno 12. 9. 2026: pulrozdil "
              + "mezi opacnymi smery jizdy jen -1 stupen). Sto odectu teze konstanty nese "
              + "informaci jednoho, takze filtr si ji nascital stokrat a kompas prehlasil vsechno "
              + "ostatni (pomer proti GPS kurzu ~220:1). ⚠️ Skrti se JEN absolutni kurz - gyro "
              + "(IMU/gyro) jde dal v plne kadenci a mezi odecty kompasu nese kurz prave ono, "
              + "protoze jeho chyba je prevazne bila. Tataz lecba jako MinPeriod u korelace "
              + "s mapou. Viz doc/ekf-fusion.md.", ParamParsers.ImuHeadingHz);

        public static readonly DoubleParam OdoRateStd = Num("odoratestd",
              Fmt(new FusionConfig().OdoRateStd), K_FUZE,
              "Sigma uhlove rychlosti z kol (Odo/rate) do fuze [rad/s]; 0.1 = chovani do "
              + "11. 10. 2026. ⚠️ S 0.1 nesla kola 24 % integralu uhlove rychlosti, ne ~3 %: mezi "
              + "merenimi (~5 ms) naroste nejistota omega vic nez R kol, takze rozhoduje posledni "
              + "merenie, a otoceni robotem rukou nebo prokluz sel do kurzu (1. 10. -19 stupnu, "
              + "12. 9. az -52). Rozdil kola - gyro ma sd 0,10-0,19 rad/s rovne a 0,17-0,29 "
              + "v zatackach. Pri 0.3 nesou kola 5,9 %, gyro zbytek; za vypadku gyra omega unesou "
              + "dal. Zmereno ARBot.Analyze gyrokola, viz doc/ekf-fusion.md.", ParamParsers.Kladne);

        public static readonly BoolParam EkfGyroBias = Bool("ekfgyrobias", new FusionConfig().GyroBiasState ? "true" : "false", K_FUZE,
              "Bias gyra (osa Z) jako stav EKF: IMU/gyro pak meri omega + b_g a b_g je nahodna "
              + "prochazka. false = stav ho nema (chovani do 24. 11. 2026). Kompenzovane gyro VN100 "
              + "nese bias, ktery VPE odhaduje spatne - 1. 10. 2026 o ~100-180 st/h, tedy 20-30 "
              + "stupnu kurzu za 10 minut. Uci se hlavne v klidu, takze patri k ekfstill=true. "
              + "Vypnuto do A/B nad zaznamy (ARBot.Analyze chybyab, rozhodnuti autora). "
              + "Viz doc/plan-ekf-chyby-senzoru.md.");
        public static readonly BoolParam EkfStill = Bool("ekfstill", new FusionConfig().StillRateStd > 0 ? "true" : "false", K_FUZE,
              "Detekce klidu: kdyz obe kola stoji aspon 0,5 s a prumer gyra za 0,5 s je pod "
              + "0,5 st/s, jde do fuze misto Odo/rate merenie omega = 0 (Odo/still, sigma 0,002 "
              + "rad/s, tvrda brana). S ekfgyrobias=true je to merenie, ze ktereho se bias gyra "
              + "uci; bez nej jen drzi kurz stojiciho robotu. Podminka na gyro je kvuli otaceni "
              + "robotem rukou (kola stoji, robot se toci). false = chovani do 24. 11. 2026. "
              + "Viz doc/plan-ekf-chyby-senzoru.md.");

        public static readonly BoolParam EkfCompassBias = Bool("ekfcompassbias", new FusionConfig().CompassBiasState ? "true" : "false", K_FUZE,
              "Bias kompasu (yaw VN100) jako stav EKF: IMU/heading pak meri theta + b_c, b_c je "
              + "Gauss-Markov (4 st, 600 s), ve stani zmrazeny. Od theta ho oddeli jen GPS kurz za "
              + "jizdy a kurz koridoru, ktere bias nenesou. false = stav ho nema (chovani do "
              + "24. 11. 2026). Chyba kompasu je bias, ne bily sum (po kalibraci 18. 9. -2,5/-1,6 st, "
              + "mezi behy jina) a podlaha 5 st + 1 Hz ji stahne jen na 25-45 %. Vypnuto do A/B nad "
              + "zaznamy (ARBot.Analyze kompasab, rozhodnuti autora). Bias nad 15 st dele nez 10 s "
              + "hlasi Trace. Kurz ze start= pak do EKF nejde, prevezme ho kompas. "
              + "Viz doc/plan-ekf-chyby-senzoru.md.");

        public static readonly BoolParam EkfCompassAlarmDrop = Bool("ekfcompassalarmdrop", new FusionConfig().CompassBiasAlarmDrop ? "true" : "false", K_FUZE,
              "Pojistka biasu kompasu (jen s ekfcompassbias=true): kdyz bias kompasu drzi nad 15 st "
              + "dele nez 10 s (alarm), kurz z kompasu do fuze nejde a vrati se az koncem alarmu "
              + "(pod 10 st po 30 s); kurz mezitim drzi gyro, GPS kurz a koridor. Alarm se nad 20 "
              + "jizdami spustil jen pri skutecne poruse kompasu. false = alarm jen hlasi (Trace, "
              + "stranka nahledu). Viz doc/plan-ekf-chyby-senzoru.md.");

        public static readonly BoolParam EkfTilt = Bool("ekftilt", new FusionConfig().TiltState ? "true" : "false", K_FUZE,
              "Naklon (pitch, roll) jako stav EKF, nezavisly na svislici VPE ve VN100: predikce gyrem "
              + "x/y (rychlosti a biasy ve stavu), korekce smerem tize z akcelerometru s odectenou "
              + "dynamikou z kol (IMU/tilt 10 Hz). RobotState pak nese naklon z fuze a ControlLoop ho "
              + "neprepisuje poslednim IMU. Svislice VPE byla v epizodach 23. 9., 29. 9. a 1. 10. 2026 "
              + "o 6-48 st vedle. S imuheadingsrc=field z ni vznika i kurz z magnetometru. false = "
              + "chovani do 25. 11. 2026. Vypnuto do A/B nad zaznamy. Viz doc/plan-ekf-faze5-naklony.md.");

        public static readonly StringParam ImuHeadingSrc = Vycet("imuheadingsrc", "vn", new[] { "vn", "field" }, K_FUZE,
              "Zdroj absolutniho kurzu z IMU: vn = yaw VN100 (IMU/heading, chovani do 25. 11. 2026), "
              + "field = kurz z magnetometru s vlastni svislici (IMU/fieldheading; s ekftilt=true ze "
              + "stavu, bez nej z komplementarniho filtru). Yaw VN100 ujizdel o 15-180 st, kdyz se "
              + "rozesla svislice VPE (chyba x tan sklonu pole ~2,2); kurz z pole s vlastni svislici "
              + "tam drzel jednotky stupnu (ARBot.Analyze svislice). Sdili imuheadingstd, imuheadinghz "
              + "a ekfcompassbias. Pevna brana |B| (imufieldbref) kurz z pole vypne pri zneplatnene "
              + "kalibraci. Viz doc/plan-ekf-faze5-naklony.md.");

        public static readonly DoubleParam ImuFieldOffset = Num("imufieldoffset",
              Fmt(Math.Round(ARBot.Common.Common.Conversions.Rad2Deg(new FusionConfig().FieldHeadingOffsetRad), 4)), K_FUZE,
              "Konstanta D kurzu z magnetometru ve STUPNICH (theta = 90 - azimut - D): deklinace + "
              + "montaz. 3,42 = deklinace, kterou aplikuje VN (registr 21); s ni je kurz z pole totozny "
              + "s VN yaw, kdyz je VPE v poradku. Zbytek nese bias kompasu. Jen s imuheadingsrc=field. "
              + "Po prestavbe dilu z PLA premerit.");

        public static readonly DoubleParam ImuFieldBRef = Num("imufieldbref", Fmt(new FusionConfig().FieldBRefG), K_FUZE,
              "Pevna reference |B| kalibrace magnetometru [G] pro kurz z pole; pole mimo +-10 % = "
              + "zneplatnena kalibrace a kurz z pole se nevyda (14. 9. 2026 zelezo kabelu: |B| 0,56-0,70 G). "
              + "0 = brana vypnuta. Jen s imuheadingsrc=field. Po nove kalibraci prepsat (registr 21).",
              ParamParsers.Nezaporne);

        public static readonly BoolParam VpeWatch = Bool("vpewatch", "false", K_FUZE,
              "Hlidac svislice VPE ve VN100: vlastni svislice z gyra a akcelerometru proti svislici "
              + "VPE, z rozdilu prispevek do kurzu (delta psi = chyba x tan sklonu pole) a rozpor kurzu "
              + "z pole s VN yaw; tridy OK / VPE / POLE / BRANA do Trace a na stranku nahledu. Fuzi "
              + "nemeni. Vypnuto, dokud se nezmrazi prahy (doc/plan-ekf-faze5-naklony.md, § 6).");

        public static readonly BoolParam MapCorrSend = Bool("mapcorrsend", "true", K_FUZE,
              "Posilat korekce z korelace do fuze, nebo je jen merit.");
        public static readonly StringParam MapCorrGate = Vycet("mapcorrgate", "soft", new[] { "soft", "reject" }, K_FUZE,
              "Hradlovani korekci: 'soft' (vychozi) nebo 'reject'. Tvrde hradlo zahazuje "
              + "prave ty velke korekce, ktere jsou potreba - zmereno, ze delalo vysledek horsi.");
        public static readonly DoubleParam MapCorrRef = Num("mapcorrref",
              Fmt(new Localization.MapCorrelatorConfig().ReferenceInformativeEvidence), K_FUZE,
              "Referencni informativni dukaz [m^2 * log-odds] pro skalovani sigma korelace. "
              + "0 vrati konstantni alfa pro A/B srovnani. Default = MapCorrelatorConfig.");
        public static readonly BoolParam RoadWidthMap = Bool("roadwidthmap", "false", K_FUZE,
              "Propsat NAUCENOU SIRKU cesty z koridoru do mapy: do RoadScene korelatoru a do "
              + "MapMsg (World pohled, webovy pudorys). Vyzaduje corridor=true. ⚠️ Vychozi "
              + "vypnuto - bez toho by se zmereny odhad zacal propisovat do korelace driv, nez "
              + "kdokoli videl jediny zaznam ze zarizeni. ⚠️ Scenu VIRTUALNI KAMERY to nedostane "
              + "nikdy: jinak by simulace renderovala cestu podle odhadu a koridor by meril SAM "
              + "SEBE (tataz past jako camerapose=fusion). ⚠️ Sirku nese UZEL, ne cesta, takze "
              + "tam, kde se chodnik dotyka vozovky, podedi chodnik jeji sirku - znama mez. "
              + "Viz doc/plan-naucena-sirka-do-mapy.md.");
        public static readonly BoolParam Corridor = Bool("corridor", "false", K_FUZE,
              "Zapina hranovou lokalizaci (poloha a kurz z okraju koridoru proti mape).");
        public static readonly BoolParam CorridorSend = Bool("corridorsend", "true", K_FUZE,
              "Posilat mereni z hranove lokalizace do fuze, nebo je jen merit.");
        // --- Odtlumeni koridoru (15. 9. 2026) ------------------------------------------------
        //
        // Tataz lecba a tyz duvod jako gpsposstd u GPS a imuheadingstd + imuheadinghz u kompasu:
        // filtr bere merenia za NEZAVISLA, jenze koridor meri snimek co snimek TYZ fyzicky okraj
        // cesty, takze jeho chyba je casove korelovana.
        //
        // ⚠️ Vychozi 0 = dnesni chovani, a to SCHVALNE. U imuheadingstd je default 5°, protoze ten
        // bias byl zmereny; dekorelacni cas koridoru zmereny NENI, takze nenulovy default by byl
        // odhad vydavany za znalost. Nastavit se to ma z dat: estimator i skrceni jsou funkce
        // posloupnosti Width/sigma z RoadCorridorMsg, ktera je v zaznamu i u zamitnutych cyklu.
        public static readonly DoubleParam CorridorStd = Num("corridorstd", "0", K_FUZE,
              "Prirazek k sigme PRICNE POLOHY z koridoru [m]; sklada se kvadraticky s tou "
              + "z prolozeni. 0 = zadne nafouknuti (stare chovani pro A/B). ⚠️ Koridor hlasi "
              + "sigmu z reziduí prolozeni s podlahou 3 cm, jenze snimek co snimek meri TYZ okraj "
              + "cesty - jeho chyba je tedy casove korelovana a filtr si informaci nascita "
              + "vickrat, nez v datech je. Tataz past jako u gpsposstd a imuheadingstd. "
              + "Viz doc/map-correlation-localization.md.", ParamParsers.CorridorStd);
        public static readonly DoubleParam CorridorHeadingStd = Num("corridorheadingstd", "0", K_FUZE,
              "Prirazek k sigme KURZU z koridoru [stupne]; sklada se kvadraticky s tou "
              + "z prolozeni. 0 = zadne nafouknuti. ⚠️ Kurz z koridoru je kurz vuci AZIMUTU OSM "
              + "HRANY - chyba, se kterou je cesta v mape nakreslena, jde primo do kurzu robotu. "
              + "Viz doc/map-correlation-localization.md.", ParamParsers.CorridorHeadingStd);
        public static readonly DoubleParam CorridorHz = Num("corridorhz", "0", K_FUZE,
              "Kadence merenii z koridoru DO FUZE [Hz]; 0 = neomezeno (kazdy cyklus, tedy az "
              + "~20/s pri 10Hz smycce a dvou kamerach). ⚠️ Skrti se jen POSILANI, ne vypocet - "
              + "RoadCorridorMsg chodi dal v plne kadenci, takze ARBot.Analyze corridor ani A/B "
              + "pres corridorsend= nic neztrati. Tataz lecba jako MinPeriod u korelace s mapou "
              + "(3 s, zmereno) a imuheadinghz u kompasu (1 Hz, zmereno); u koridoru zmereno "
              + "NENI. Viz doc/map-correlation-localization.md.", ParamParsers.CorridorHz);
        // --- Limit kroku korekce z koridoru (21. 9. 2026) -----------------------------------
        //
        // Na Robotouru 19. 9. 2026 prisel kazdy skok pozy (0,6-4 m) do 0,1 s po prijatem mereni
        // koridoru: filtr stahl nahromadeny drift v jednom kroku a robot se skokem ocitl v blokovane
        // casti gridu. Sigma (corridorstd) skoky odstrani jen za cenu, ze drift zustane (zmereno
        // 20. 9. 2026); limit kroku dovoli rychle stazeni driftu BEZ skoku. Filtr ho drzi
        // nafouknutim R (Ekf.UpdateStep, IMeasurement.MaxStep), takze zustane konzistentni.
        // Vychozi 0 = dnesni chovani; hodnota se nastavuje z dat (ARBot.Analyze corridorstd --slew=).
        public static readonly DoubleParam CorridorSlew = Num("corridorslew", "0", K_FUZE,
              "Rychlostni limit PRICNE korekce z koridoru [m/s]; 0 = bez limitu. Na jedno mereni "
              + "smi poza pricne uhnout nejvys corridorslew × Δt (Δt = odstup od predchoziho "
              + "mereni koridoru, 0,02 az 1 s). Merenie se NEZAHAZUJE, jen se velka inovace "
              + "rozlozi na vic mereni (filtr nafoukne R). ⚠️ S corridorhz= se to sklada: pri "
              + "2 Hz je limit na mereni polovina teto hodnoty. Viz doc/map-correlation-localization.md.",
              ParamParsers.CorridorSlew);
        public static readonly DoubleParam CorridorHeadingSlew = Num("corridorheadingslew", "0", K_FUZE,
              "Rychlostni limit korekce KURZU z koridoru [stupne/s]; 0 = bez limitu. Grid je "
              + "kotveny ve svete, takze otoceni pozy o dθ posune jeho obsah o R·dθ - proto ma kurz "
              + "vlastni limit. Viz doc/map-correlation-localization.md.",
              ParamParsers.CorridorHeadingSlew);
        public static readonly BoolParam CorridorPosLimit = Bool("corridorposlimit", "true", K_FUZE,
              "Hlidat corridorslew i CELY posun polohy jednim merenim koridoru (i u merenia kurzu), "
              + "ne jen krok podel osy merenia. Pres vazby v kovarianci posunulo jedno pricne merenie "
              + "pozu o 3,98 m PODEL cesty pri limitu 0,25 m (Track 27. 9. 2026). false = chovani do "
              + "29. 9. 2026 (A/B). Bez corridorslew nema ucinek.");
        public static readonly DoubleParam CorridorSeekBack = Num("corridorseekback", "1", K_FUZE,
              "Skok casu snimku koridoru ZPET vetsi nez tohle [s] je seek (novy zaznam, prehravani) "
              + "a skrceni corridorhz i limit corridorslew zacnou znovu. Mensi skok je prehozene "
              + "poradi snimku dvou kamer (22-26 % zprav, o 10-20 ms) a bere se jako Δt = 0. "
              + "0 = kazdy skok zpet je seek (chovani do 29. 9. 2026: ctvrtina odeslani obesla "
              + "skrceni i limit a delala kolme skoky ~0,7 m).", ParamParsers.CorridorSeekBack);
        // --- Prirazeni koridoru k hrane site (16. 9. 2026) -----------------------------------
        //
        // Do 16. 9. 2026 se brala prosta NEJBLIZSI hrana a kurz do vyberu nevstupoval vubec.
        // Nad records/test/20260916-164926.rec se pak POLOVINA cyklu (1 114 z 2 256) parovala na
        // PRICNOU ulici - pri chybe polohy 3-4 m u krizovatky vyhraje jina cesta a sirkova brana
        // ji nechyti, protoze v te mape nema zadna cesta tag width (vsechny 3 m).
        //
        // Skore je Mahalanobisova vzdalenost, ne linearni kombinace: metry a stupne se scitat
        // nedaji, ale po deleni vlastni sigmou je soucet bezrozmerny chi-kvadrat se dvema stupni
        // volnosti - vahy tim zmizi a prah ma zname rozdeleni. Viz doc/map-correlation-localization.md.
        public static readonly BoolParam Assoc = Bool("assoc", "true", K_FUZE,
              "Vybirat hranu site pro koridor podle CHI-KVADRATU pres vic kandidatu (pricna "
              + "odchylka + azimut), misto prosté nejblizsi hrany. ⚠️ false vraci chovani do "
              + "16. 9. 2026, kdy se POLOVINA cyklu parovala na pricnou ulici - je to pro A/B "
              + "se stejnou zatezi, ne provozni volba.");
        public static readonly DoubleParam AssocK = Num("assock", "0", K_FUZE,
              "Kolik nejblizsich hran se pri prirazeni posoudi; 0 = VSECHNY (od 4. 10. 2026). "
              + "Kandidati se radi podle chi-kvadratu, takze pevny pocet nejblizsich useku muze "
              + "vyradit soupere, kvuli kteremu ma prirazeni rict 'nejednoznacne'. Obe hrany "
              + "obousmerne cesty se pocitaji za JEDNU. Kladne cislo (driv 4) jen pro A/B.",
              ParamParsers.AssocK);
        public static readonly DoubleParam AssocVeto = Num("assocveto", "45", K_FUZE,
              "TVRDE VETO na azimut pri prirazeni hrany [stupne]: kandidat, jehoz sklon se od "
              + "videneho koridoru lisi o vic, se neposuzuje vubec. ⚠️ Je vedle chi-kvadratu "
              + "schvalne - soucet by dovolil, aby vyborna pricna shoda vykompenzovala spatny "
              + "uhel, jenze kolma ulice neni 'trochu mimo', je to jina cesta. ✅ Navic odstinuje "
              + "nespojitost rozhodnuti 'kterym smerem cesta vede', ktera je prave u 90 stupnu.",
              ParamParsers.AssocVeto);
        public static readonly DoubleParam AssocFloorLat = Num("assocfloorlat", "3", K_FUZE,
              "PODLAHA sigmy pricne polohy pri prirazeni [m]; sklada se s kovarianci pozy pres "
              + "maximum, ne kvadraticky. ⚠️ Bez ni prirazeni zdedi optimismus filtru: nad "
              + "20260916-164926.rec hlasi fuze sigmu pricne p50 1,41 m, pritom poza stoji 3-4 m "
              + "od vozovky. 0 = bez podlahy (stare chovani pro A/B).", ParamParsers.AssocFloorLat);
        public static readonly DoubleParam AssocFloorLong = Num("assocfloorlong",
              Fmt(new ARBot.Common.Localization.EdgeAssociationConfig().SigmaLongitudinalFloorM), K_FUZE,
              "PODLAHA sigmy podelne polohy pri prirazeni [m] pro PODELNY PRESAH: usek, za jehoz "
              + "koncem poza lezi o d metru, dostane k chi-kvadratu (d / sigma)^2. Pricna poloha se "
              + "pocita z PRIMKY useku, takze sousedni usek teze cesty zalomeny o 1-2 stupne mel "
              + "50 m od robotu osu o metr vedle a delal nejednoznacnost - 29. 9. 2026 v Modranech "
              + "51 % cyklu AmbiguousEdge a do fuze nic. ⚠️ 0 = presah se NEPOCITA (chovani do "
              + "29. 9. 2026 pro A/B), ne 'bez podlahy' jako u assocfloorlat.",
              ParamParsers.AssocFloorLong);
        public static readonly DoubleParam AssocFloorHdg = Num("assocfloorhdg",
              Fmt(Math.Round(new ARBot.Common.Localization.EdgeAssociationConfig().SigmaHeadingFloorRad * 180 / Math.PI, 6)), K_FUZE,
              "PODLAHA sigmy kurzu pri prirazeni [stupne]. ⚠️ Nad 20260916-164926.rec hlasi fuze "
              + "sigmu kurzu 1,10 stupne, zatimco skutecna chyba kurzu je 15-20 (nezkalibrovany "
              + "magnetometr) - chi-kvadrat kurzu pak vyjde p50 220 i na SPRAVNE hrane a zamitlo "
              + "by se uplne vsechno. Do 27. 9. 2026 bylo 10; po kalibraci magnetometru (chyba "
              + "kurzu za jizdy 2-4 stupne) 5 - prepocet nad Robotourem (ARBot.Analyze "
              + "assocreplay) dal +10 % prirazenych cyklu, zadny na pricnou ulici. 3 uz je pod "
              + "chybou kurzu. Tataz lecba jako imuheadingstd u kompasu.",
              ParamParsers.AssocFloorHdg);
        public static readonly DoubleParam AssocChi2 = Num("assocchi2", "9.21", K_FUZE,
              "Strop chi-kvadratu pro prijeti hrany pri prirazeni. Pro 2 stupne volnosti je "
              + "5,99 = 95 % a 9,21 = 99 %.", ParamParsers.AssocChi2);
        public static readonly DoubleParam AssocMargin = Num("assocmargin", "4", K_FUZE,
              "O kolik musi nejlepsi kandidat porazit DRUHEHO, aby bylo prirazeni jednoznacne "
              + "(rozdil chi-kvadratu; 4 je pomer verohodnosti ~7:1). Kdyz nevyhraje dost, "
              + "cyklus skonci jako AmbiguousEdge a NEPOSLE SE NIC - vybrat tu o chlup lepsi by "
              + "znamenalo hadat, po ktere ceste robot jede. 0 = test vypnuty.",
              ParamParsers.AssocChi2);
        public static readonly StringParam CorridorTol = Slozeny("corridortol", null,
              ParamParsers.Pair("konstanta,prirustekNaMetr", minA: 0, minB: 0, aStrict: true), K_FUZE,
              "Prah inlieru RANSACu ve tvaru 'konstanta,prirustekNaMetr' [m]. Vzdalena hranice "
              + "je radove nejistejsi nez blizka, takze jeden prah pro vsechny body je spatne.");
        public static readonly DoubleParam CorridorInliers =
              Num("corridorinliers", Fmt(new ARBot.Common.Localization.CorridorConfig().MinInliersPercent), K_FUZE,
              "Nejmensi pocet inlieru RANSACu, aby hranice cesty platila (oboustranny koridor), "
              + "v PROCENTECH RADKU pravdepodobnostniho obrazu: hranice davaji jednu dvojici hran "
              + "na radek, takze sit 128x128 da ~4x mene bodu nez histogram 640x480 a pevny pocet "
              + "by byl vazany na rozliseni (29. 9. 2026: pevnych 20 zabilo koridor v Modranech "
              + "skoro cely). 10 % = sit 13 bodu, plny snimek 48. Ucinne nejmene 3 body. "
              + "0 = pevnych 25 bodu (chovani s absolutni branou). Viz ARBot.Analyze probres.",
              ParamParsers.CorridorInliersPercent);
        public static readonly DoubleParam CorridorSingleInliers =
              Num("corridorsingleinliers", Fmt(new ARBot.Common.Localization.CorridorConfig().SingleEdgeMinInliersPercent), K_FUZE,
              "Totez jako corridorinliers= pro merenie z JEDNE hrany: nejmensi pocet inlieru jedine "
              + "hrany v procentech radku pravdepodobnostniho obrazu. Preskaluje se stejne "
              + "(rozhodnuti autora 30. 9. 2026); do te doby pevnych 25 bodu. 0 = pevnych 25 bodu.",
              ParamParsers.CorridorInliersPercent);
        // --- Merenie z JEDNE hrany (24. 9. 2026) ----------------------------------------------
        //
        // Na siroke cyklostezce v Modranech (23. 9. 2026) nedal oboustranny koridor ze 4 zaznamu
        // ani jedno merenie - vzdalenejsi hranici kamera vidi ridce. Kurz z jedne hrany na sirce
        // nezavisi; pricna poloha pres predpokladanou sirku ano (naucenou, jinak mapovou s vetsi
        // sigmou - rozhodnuti autora). Viz doc/map-correlation-localization.md.
        public static readonly BoolParam CorridorSingle = Bool("corridorsingle", "true", K_FUZE,
              "Merenie z JEDNE hrany cesty, kdyz oboustranny koridor nevznikne (druha strana "
              + "chybi nebo ma malo inlieru, vcetne vypadku druhe kamery). Do fuze jde kurz "
              + "(smer hrany proti mapove ose - na sirce nezavisi) a pricna poloha pres "
              + "predpokladanou sirku: naucenou z oboustrannych merení, jinak mapovou s nejistotou "
              + "corridorsinglewidthstd=. ⚠️ Chyba mapove sirky je BIAS - poloha se ustali posunuta "
              + "o jeji polovinu. false = chovani do 24. 9. 2026 (jen oboustranny koridor).");
        public static readonly DoubleParam CorridorSingleWidthStd = Num("corridorsinglewidthstd",
              Fmt(new ARBot.Common.Localization.CorridorLocalizerConfig().SingleEdgeWidthStdM), K_FUZE,
              "Nejistota (1 sigma) MAPOVE sirky cesty [m] pro pricnou polohu z jedne hrany, dokud "
              + "sirka neni naucena z oboustrannych merení. Do sigmy pricne polohy jde polovinou "
              + "(1 m -> aspon 0,5 m). U cest bez tagu width je mapova sirka jen roadwidth=.",
              ParamParsers.CorridorSingleWidthStd);
        public static readonly StringParam MeasDiag = Text("measdiag", null, K_FUZE,
              "Diagnostika mereni ve fuzi: 'true' nebo '*' pro vsechna mereni (stovky za "
              + "sekundu), jinak filtr na zdroj mereni.");

        // --- Vize ----------------------------------------------------------------------
        // Vycet MUSI odpovidat switchi v ARBotRuntime.BuildBackProject.
        public static readonly StringParam BackProject = Vycet("backproject", "hist", new[] { "hist", "nn", "npu" }, K_VIZE,
              "Prevod barvy na pravdepodobnost sjizdnosti: 'hist' (vychozi, zpetna projekce "
              + "z histogramu barev - bezi vzdy a nic nepotrebuje), 'nn' (semanticka segmentace "
              + "neuronovou siti pres ONNX Runtime na CPU, model zada nnmodel=) nebo 'npu' (tataz "
              + "sit na NPU RK3588 pres librknnrt.so, model zada npumodel= - JEN na Orange Pi). "
              + "Sit pocita v mensim rozliseni nez histogram, takze meni i hustotu dat pro "
              + "occupancy grid a hranice cesty. Viz doc/semantic-segmentation.md.");
        // Vychozi je OPTIMALIZOVANY graf (models/onnxopt.py, 9. 9. 2026): tentyz model s
        // odstranenym vypoctem, ktery na vysledku nic nemeni - 112,5 -> 57,2 MMAC pri
        // NEZMENENEM ROZHODNUTI na vsech 819 200 pixelech models/testset. Varianta "_int8_deq"
        // je zvolena proto, ze je z obou opt variant rychlejsi I presnejsi (1,74 proti 2,47 ms
        // a 88,22 proti 88,16 %); "int8" v nazvu znamena, ze pochazi z kvantovaneho .tflite,
        // ale pocita se ve floatu. ⚠️ Ta cisla jsou z WINDOWS x64. Na Orange Pi PREMERENO
        // 9. 9. 2026 a vyhrava taky, ale mnohem tesneji: 9,35 proti 10,18 ms (-8 %, na x86
        // -54 %). Extrapolace z poctu nasobeni cekala ~7,7 ms a byla MIMO - zisk z optimalizace
        // se mezi x86 a ARM neprenasi. Stare chovani vrati nnmodel=models/Model61.1_int8.onnx.
        // Viz doc/semantic-segmentation.md a models/README.md.
        public static readonly PathParam NnModel = Cesta("nnmodel", "models/Model61.1_int8_deq_opt.onnx", K_VIZE,
              "Model semanticke segmentace (.onnx) pro backproject=nn. Vstup [1,H,W,3] float 0..1, "
              + "vystup [1,H,W,C] float - prevod z TFLite dela models/tflite2onnx.py, exaktni "
              + "optimalizaci grafu models/onnxopt.py. Vychozi je optimalizovana varianta: pulka "
              + "vypoctu puvodniho modelu je zbytecna (dve 1x1 konvoluce za sebou bez nelinearity, "
              + "a 1x1 konvoluce za nearest-Resize, ktera s nim komutuje), takze 112,5 -> 57,2 MMAC "
              + "a na Windows 3,8 -> 1,74 ms PRI STEJNEM ROZHODNUTI. Na Orange Pi je zisk mensi "
              + "(10,18 -> 9,35 ms); stare chovani vrati models/Model61.1_int8.onnx.");
        // Vychozi je OPTIMALIZOVANY graf (models/onnxopt.py -> models/onnx2rknn.py), ZMERENO
        // na Orange Pi 9. 9. 2026: 3,27 -> 2,72 ms (-17 %) pri NEZMENENE presnosti
        // (87,70 proti 87,71 % na models/testset). Z -49 % nasobeni tedy NPU vyuzije jen
        // tretinu - planuje si sam, takze se to muselo zmerit, ne odhadnout.
        // Alternativa models/Model61.1_opt_fp16.rknn stoji tolik, co stal STARY default
        // (3,33 ms), ale ma presnost CPU modelu (88,19 %, IoU 0,845, zamlcena cesta 4,19
        // proti 4,80 %) - je to volba provozniho bodu, ne oprava, proto neni vychozi.
        // Stare chovani vrati npumodel=models/Model61.1.rknn.
        public static readonly PathParam NpuModel = Cesta("npumodel", "models/Model61.1_opt.rknn", K_VIZE,
              "Model pro backproject=npu (.rknn). Vlastni parametr, ne sdileny s nnmodel=, aby "
              + "nesel omylem podstrcit .onnx do NPU cesty a naopak. Prevod dela models/onnx2rknn.py "
              + "z FLOAT .onnx (nikdy z kvantovaneho); vstup je uint8 0..255, normalizaci si dela "
              + "NPU podle mean/std z prevodu. Vychozi je optimalizovana varianta (onnxopt.py): "
              + "na Orange Pi 2,72 proti 3,27 ms pri stejne presnosti. Presnejsi, ale za cenu "
              + "puvodniho casu je models/Model61.1_opt_fp16.rknn (88,19 proti 87,70 %).");
        public static readonly DoubleParam CameraFps = Num("camerafps", Fmt(Profile.CameraFps), K_VIZE,
              "Snimkova frekvence kamer D435 [sn/s]. Povolene jsou jen hodnoty, ktere kamera zna "
              + "(6, 15, 30, 60) - na jinou pipeline nenastartuje a vypadalo by to jako porucha. "
              + "Snizit se hodi, kdyz segmentace nestiha: Model96.2 na NPU stoji ~44 ms na snimek, "
              + "takze pri 30 sn/s klesne skutecna frekvence na ~16. Vypnuti vysoke frekvence uz "
              + "NA KAMERE je lepsi nez zahazovat hotove snimky - usetri to USB, dekodovani "
              + "i zaznam. Viz doc/semantic-segmentation.md.", ParamParsers.CameraFps);
        public static readonly StringParam CameraUsb = Vycet("camerausb", "3", new[] { "3", "2" }, K_VIZE,
              "Linka kamer D435: 3 = USB 3 (vychozi), 2 = USB 2. USB 3 linka kamer rusi GPS: zmereno "
              + "30. 12. 2026 na robotu stejnym obrazem pres tytez kabely, USB 3 zvedne sum u 1575 MHz "
              + "o ~6 dB, USB 2 o nic. Na USB 2 dat i camerafps=15. Prepina se pri startu vypnutim portu "
              + "USB 3 pod kamerou (sudo, jen Orange Pi, par sekund navic). Vypnuti drzi do camerausb=3 "
              + "nebo restartu desky. Kazda kamera musi mit vlastni radic USB 2. Viz doc/hardware.md.");
        public static readonly StringParam SwapProj = Vycet("swapproj", "legacy", new[] { "legacy", "fixed" }, K_VIZE,
              "Projekce leve D435, jejiz obraz driver otaci o 180 stupnu (Swap). 'legacy' (vychozi) = "
              + "puvodni projekce: prevraceni hlavniho bodu se v ni zrusi a barevna intrinsika "
              + "s extrinsikami barva-hloubka zustanou surove, takze barva a hloubka leve kamery jsou "
              + "proti sobe posunute o 23-28 px. 'fixed' = hlavni bod barvy i hloubky (W-1-PP) "
              + "a extrinsiky S*M*S (ARBot.Common/Coordinates/SwapProjection.cs), posun 3-6 px "
              + "(prehrani 24. 11. 2026, rozkladkoridoru --snimky). Montaz v Profile je namerena proti "
              + "'legacy' (sklon leve kamery vychazi s 'fixed' o +0,40 stupne jinak), proto zapinat "
              + "spolu s premerenim montaze (ARBot.Analyze montaz). Prava kamera ani virtualni kamery "
              + "se nemeni. NEOVERENO NA HW. Viz doc/traversability-grid.md.");
        public static readonly StringParam NnChannels = Vycet("nnchannels", "rgb", new[] { "rgb", "bgr" }, K_VIZE,
              "Poradi barevnych kanalu na vstupu site. 'rgb' (vychozi) je poradi z ARBot2 "
              + "(EdgeTPUDll/EdgeTPU.cpp). Prepinac je tu na A/B: na sedivé ceste a zelene trave "
              + "se obe poradi lisi jen o jednotky procent, takze omyl by nebyl videt jako chyba.");

        // --- Mise ----------------------------------------------------------------------
        // Vycet MUSI odpovidat switchi v ARBotRuntime - kdyz pribude mise, patri i sem.
        public static readonly StringParam Mission = Vycet("mission", "none", new[] { "none", "freerun", "robotour", "magcal", "track" }, K_MISE,
              "Vyber mise: none | freerun | robotour | magcal | track. Mise se vylucuji, proto "
              + "selektor a ne booleovske prepinace - dve zaroven by si prepisovaly mrkev. "
              + "magcal NEJEZDI: robot stoji a meri si kalibraci magnetometru, kdyz s nim clovek "
              + "otaci rukou (viz doc/plan-vn100-kalibrace.md). track objizdi mista ze souboru "
              + "zadaneho v track= (viz doc/track-mission.md).");
        public static readonly StringParam Track = Text("track", null, K_MISE,
              "Soubor se seznamem mist pro misi track (napr. abc.track): jeden bod na radek jako "
              + "'sirka,delka' ve STUPNICH, volitelne posledni radek 'repeat' = jezdit dokola. "
              + "Relativni cesta se resi proti datovemu adresari (dataroot=). Nesrozumitelny "
              + "radek je CHYBA, ne tiche preskoceni - jinak by robot objel jinou trasu, nez je "
              + "v souboru. Viz doc/track-mission.md.");
        public static readonly DoubleParam TrackOffRoad = Num("trackoffroad", Fmt(new TrackConfig().MaxPointOffRoadM), K_MISE,
              "Nejvetsi pripustny odstup mista ze souboru .track od site cest [m]. Bod, ktery je "
              + "dal, misi PRERUSI (nepreskoci se) - prichyceni samo zadny limit nema, takze bez "
              + "nej by robot odjel nekam jinam a ohlasil dojezd. Default = "
              + "TrackConfig.MaxPointOffRoadM.");
        public static readonly DoubleParam FreeRunLook = Num("freerunlook", Fmt(new FreeRunConfig().LookaheadM), K_MISE,
              "Lookahead mrkve mise FreeRun [m] - jedina skutecna ladici konstanta te mise. "
              + "Default = FreeRunConfig.LookaheadM.");
        public static readonly BoolParam FreeRunSingle = Bool("freerunsingle", "true", K_MISE,
              "Klade FreeRun mrkev i podle JEDINE viditelne hrany cesty? Se sirkou z mapy (je-li "
              + "mapa a jeji cesta u robotu rovnobezna s hranou) jde mrkev doprostred prave poloviny, "
              + "bez ni ve smeru hrany se zachovanym zmerenym odstupem. false = jen oboustranny "
              + "koridor, jinak rovne podle kurzu (chovani do 26. 9. 2026). Zmereno 25. 9.: jedna "
              + "hrana v 86 % snimku, obe jen v 2,7 %. Viz doc/mission-freerun.md.");
        public static readonly DoubleParam DepotFix = Num("depotfix", Fmt(new RobotourConfig().DepotFixSec), K_MISE,
              "Jak dlouho [s] musi fix v depu neprerusene vyhovovat, nez se mise Robotour "
              + "zarmuje. Default = RobotourConfig.DepotFixSec.");
        public static readonly DoubleParam DepotHdop = Num("depothdop", Fmt(new RobotourConfig().MaxHdop), K_MISE,
              "Nejvyssi HDOP, se kterym fix v depu VYHOVUJE pro armovani mise Robotour (spolu "
              + "s druzicemi >= 6, neprerusene depotfix= sekund, pak RMS rozptyl <= 2,5 m). "
              + "Default = RobotourConfig.MaxHdop. Sigma polohy na strance nahledu je "
              + "gpsposstd x HDOP, tedy pri gpsposstd=30 odpovida prah 2,0 sigme 60 m. Na soutezi "
              + "19. 9. 2026 byl HDOP mezi budovami 2,0-2,95 pri 12-16 druzicich a mise se 158 s "
              + "nezarmovala - viz doc/robotour-mission.md.");
        public static readonly BoolParam AutoRun = Bool("autorun", "false", K_MISE,
              "Spustit rezim Run sam po startu aplikace, bez klikani v UI. Na zarizeni se "
              + "aplikace pousti pres SSH profilem, kde neni co klikat. POZOR: je-li zapnuta "
              + "mise, ROBOT SE ROZJEDE bez dalsiho pokynu - zastavi ho jen nouzove zastaveni "
              + "nebo Stop v UI. Ignoruje se pri selftest=true (ten si Run spousti sam).");
        public static readonly StringParam QrCamera = Text("qrcamera", null, K_MISE,
              "Kamera, ze ktere se cte QR kod. Prazdna hodnota znamena VSECHNY kamery.");

        // --- Virtualni HW a simulace ---------------------------------------------------
        public static readonly BoolParam VirtualHw = Bool("virtualhw", "false", K_SIM,
              "Misto skutecneho HW zalozi simulovane senzory (kamery renderovane z mapy).");
        public static readonly StringParam CameraPose = Vycet("camerapose", "truth", new[] { "truth", "fusion" }, K_SIM,
              "Z ceho renderuji virtualni kamery: 'truth' (ground truth - chyba odhadu je pak "
              + "meritelna) nebo 'fusion' (kamera prisroubovana k odhadu chybu strukturalne "
              + "skryva).");
        public static readonly StringParam PoseError = Slozeny("poseerror", null, ParamParsers.PoseError, K_SIM,
              "Umela chyba pozy 'vpred,vlevo[,stupne]' - vnuti do renderu znamy posun, takze "
              + "korelace s mapou ma proti cemu merit.");
        public static readonly StringParam WheelSlip = Slozeny("wheelslip", null,
              ParamParsers.Pair("vlevo,vpravo", minA: 0, minB: 0, aStrict: true, bStrict: true), K_SIM,
              "Systematicky prokluz kol 'vlevo,vpravo' (1 = ideal; neprumeruje se pryc, "
              + "na rozdil od bileho sumu).");
        public static readonly StringParam ImuBias = Slozeny("imubias", null, ParamParsers.Pair("kurzDeg,gyroDegZaS"), K_SIM,
              "Systematicky bias IMU 'kurzDeg,gyroDegZaS' - pomalu rostouci chyba kurzu.");
        public static readonly StringParam ImuNoise = Slozeny("imunoise", null,
              ParamParsers.Pair("kurzDeg,gyroDegZaS", minA: 0, minB: 0), K_SIM,
              "Sum simulovaneho IMU 'kurzDeg,gyroDegZaS' (sigma).");
        public static readonly StringParam GpsNoise = Slozeny("gpsnoise", null,
              ParamParsers.Pair("polohaM,rychlostMps", minA: 0, minB: 0), K_SIM,
              "Sum simulovane GPS 'polohaM,rychlostMps' (sigma).");
        public static readonly DoubleParam DepthNoise = Num("depthnoise", Fmt(new SyntheticSceneOptions().DepthNoiseM), K_SIM,
              "Sum hloubky syntetickeho obrazu [m]. 0 = exaktni zpetna projekce hranic. "
              + "Default = SyntheticSceneOptions.", ParamParsers.Nezaporne);
        public static readonly DoubleParam GrassRough = Num("grassrough", Fmt(new SyntheticSceneOptions().GrassRoughnessM), K_SIM,
              "Drsnost travy [m]. Ridi rezidua prolozeni koridoru - je to podlaha presnosti "
              + "dana tvarem okraje travy, ne hloubkovym senzorem. Default = SyntheticSceneOptions.",
              ParamParsers.Nezaporne);
        public static readonly DoubleParam GrassHeight = Num("grassheight", Fmt(new SyntheticSceneOptions().GrassHeightM), K_SIM,
              "Vyska travy nad vozovkou [m]. Nenulova rusi exaktnost zpetne projekce hranic. "
              + "Default = SyntheticSceneOptions.", ParamParsers.Nezaporne);

        // --- Diagnostika ---------------------------------------------------------------
        public static readonly StringParam Open = Slozeny("open", null, ParamParsers.Views, K_DIAG,
              "Pohledy, ktere se otevrou hned po startu, oddelene carkou (napr. 'world,telemetry'); "
              + "posledni je aktivni zalozka. Znama jmena: " + string.Join(", ", ParamParsers.ViewNames)
              + ". Nezavisle na selftest= (st_world/st_robot/st_images jsou jen pro mereni) i autorun=. "
              + "Na zarizeni ovladanem pres vzdalenou plochu z mobilu je menu prakticky neovladatelne - "
              + "profil tak otevre, co ma obsluha videt.");
        public static readonly BoolParam Diag = Bool("diag", "true", K_DIAG,
              "Diagnosticke stupne v pipeline (vetsi objem zprav ve streamu i v zaznamu).");
        public static readonly BoolParam Perf = Bool("perf", "true", K_DIAG,
              "Meri, jestli ridici smycka stiha svou periodu (zprava PerfMsg 1x za sekundu). "
              + "Viz doc/perf-monitoring.md.");
        public static readonly StringParam DataRoot = Text("dataroot", null, K_DIAG,
              "Datovy adresar: proti nemu se resi VSECHNY relativni cesty (zaznamy, logy, profily, "
              + "mapy) misto korene repa / adresare aplikace. Pro nasazeni stinovou kopii - binarky "
              + "bezi z kopie bokem, data zustavaji v puvodnim adresari. Jen z PRIKAZOVE RADKY: "
              + "profil se hleda az podle nej. Prazdne = dosavadni chovani.");
        public static readonly StringParam Record = Text("record", null, K_DIAG,
              "Zaznam behu pri startu rezimu Run: 'true' zalozi records/yyyyMMdd-HHmmss.rec "
              + "v korenu repa, jinak se hodnota bere jako CESTA k .rec souboru (relativni "
              + "se resi proti korenu). Prazdne nebo 'false' = bez zaznamu. Tlacitko "
              + "'Run + zaznam' v UI ma prednost - vyslovna volba cloveka prebiji profil.");
        public static readonly DoubleParam PerfWarn = Num("perfwarn", "70", K_DIAG,
              "Obsazenost periody [%], od ktere se hlasi varovani. Hodnota je zatim odhad - "
              + "naostro se nastavi az podle prvniho mereni na zarizeni.");
        // 20 s je zamerne O RADY vic nez namerena skutecnost (Start(Run) trva desitky ms): hlidac
        // ma chytat ZATUHNUTI, ne pomalost. Falesny poplach by stal minidump a radek v journalu,
        // ktery by pristi patrani svedl ze stopy.
        public static readonly DoubleParam HangWatch = Num("hangwatch", "20", K_DIAG,
              "Kolik sekund nejvyse smi trvat start rezimu Run (ARBotRuntime.Start), nez se to "
              + "povazuje za zatuhnuti: do journalu jde hlaseni a vedle nej minidump procesu "
              + "(logs/hang-*.dmp) se zasobniky vsech vlaken. Je to jedina stopa, kterou robot "
              + "v terenu porizuje SAM - pri zatuhnuti prestane odpovidat stranka, tedy to jedine, "
              + "co ma obsluha u robota po ruce. 0 = vypnuto. Viz doc/headless.md.",
              ParamParsers.Nezaporne);
        // Vychozi prikaz je PLATFORMNI: na Windows je vypinani desky nesmysl (tam se simuluje),
        // takze je funkce vypnuta a stranka tlacitko vubec neukaze. Tataz zasada jako u portu
        // UART v Profile - default podle platformy, ne jedna hodnota pro obe.
        public static readonly StringParam PowerOffCmd = Text("poweroffcmd",
              OperatingSystem.IsWindows() ? null : "sudo /sbin/poweroff", K_DIAG,
              "Prikaz, kterym stranka nahledu VYPNE CELE ZARIZENI (ne jen aplikaci). Prazdna "
              + "hodnota funkci vypina a tlacitko se neukaze. Robot na souteži nema klavesnici ani "
              + "displej a vytazeni napajeni za behu znamena useknuty zaznam; aplikace proto nejdriv "
              + "zastavi runtime a teprve pak da systemu pokyn k vypnuti.");
        public static readonly BoolParam WebOpen = Bool("webopen", "false", K_DIAG,
              "Po nastartovani nahledu otevrit stranku ve vychozim prohlizeci. Pro vyvoj na Windows "
              + "(launch profil); na zarizeni bez displeje nechat vypnute - prohlizec tam nema kde "
              + "vyskocit. Bez web= se ignoruje. Viz doc/headless.md.");
        public static readonly DoubleParam Web = Num("web", "0", K_DIAG,
              "Port weboveho nahledu v ARBot.Headless (0 = vypnuto). Stranka ukaze snimek kamery, "
              + "pravdepodobnost cesty z RGB, pudorys s lokalni mapou a stav mise a nabidne zastaveni "
              + "robota. Posloucha na VSECH rozhranich BEZ HESLA - kdokoli v siti muze robota zastavit "
              + "(rozjet ne). V UI aplikaci se ignoruje. Viz doc/headless.md.", ParamParsers.WebPort);

        // --- Self-test a snimky --------------------------------------------------------
        public static readonly BoolParam SelfTest = Bool("selftest", "false", K_TEST,
              "Bezobsluzny self-test: otevre okna, spusti Run, pocka, ulozi souhrn a skonci. "
              + "Viz doc/selftest.md.");
        public static readonly StringParam StName = Text("st_name", "baseline", K_TEST,
              "Jmeno mereni v souhrnnem CSV - odlisuje vetve A/B.");
        public static readonly DoubleParam StSeconds = Num("st_seconds", "30", K_TEST, "Delka mereni [s].");
        public static readonly BoolParam StRecord = Bool("st_record", "false", K_TEST, "Zaznamenavat beh do .rec souboru.");
        public static readonly BoolParam StImages = Bool("st_images", "false", K_TEST, "Otevrit okno Images.");
        public static readonly BoolParam StImagesActive = Bool("st_images_active", "false", K_TEST,
              "Nechat okno Images aktivni (vykresluje se, tedy zatezuje).");
        public static readonly BoolParam StRobot = Bool("st_robot", "true", K_TEST, "Otevrit robot-centricky pohled.");
        public static readonly BoolParam StWorld = Bool("st_world", "false", K_TEST, "Otevrit World pohled.");
        public static readonly PathParam StOut = Cesta("st_out", null, K_TEST, "Soubor se souhrnem mereni (CSV).");
        public static readonly BoolParam StShot = Bool("st_shot", "false", K_TEST, "Ulozit snimek okna na konci mereni.");
        public static readonly BoolParam StVideo = Bool("st_video", "false", K_TEST, "Poridit videozaznam okna.");
        public static readonly DoubleParam StVideoSeconds = Num("st_video_seconds", "5", K_TEST, "Delka videozaznamu [s].");
        public static readonly DoubleParam StVideoFps = Num("st_video_fps", "8", K_TEST, "Snimkova frekvence videozaznamu.");
        public static readonly DoubleParam StVideoScale = Num("st_video_scale", "3", K_TEST,
              "Delitel rozliseni videozaznamu (3 = tretinova sirka i vyska).");
        public static readonly StringParam StVideoFormat = Text("st_video_format", null, K_TEST, "Format videa: mp4 nebo gif.");
        public static readonly PathParam Ffmpeg = Cesta("ffmpeg", null, K_TEST,
              "Cesta k ffmpeg. Bez nej se pouzije nahradni cesta bez roury.");
        public static readonly BoolParam TelemetryShot = Bool("telemetryshot", "false", K_TEST,
              "Bezobsluzny snimek telemetrickeho pohledu nad zaznamem.");
        public static readonly PathParam TsRec = Cesta("ts_rec", null, K_TEST,
              "Zaznam pro telemetryshot. Bez nej se vezme nejnovejsi indexovany zaznam.");
        public static readonly BoolParam WorldShot = Bool("worldshot", "false", K_TEST,
              "Bezobsluzny snimek World pohledu.");
        public static readonly BoolParam ProfileShot = Bool("profileshot", "false", K_TEST,
              "Bezobsluzny snimek profilu sceny nad zaznamem (zaznam z ts_rec, jinak nejnovejsi indexovany).");
#pragma warning restore CS1591

        // config= sam do registru NEPATRI - neni to nastaveni aplikace, ale volba, ODKUD se
        // nastaveni bere. Kdyby v registru byl, sel by zapsat do profilu a profil by mohl
        // ukazat na jiny profil.

        // ============================== dotazy ==============================

        /// <summary>Najde parametr podle jmena, case-insensitive.</summary>
        public static bool TryGet(string name, out ParamDef def)
        {
            def = null;
            if (string.IsNullOrWhiteSpace(name)) return false;
            foreach (var d in all)
            {
                if (string.Equals(d.Name, name.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    def = d;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Overi dvojice z profilu proti registru a vrati VSECHNY nalezene vady (prazdny seznam =
        /// v poradku). Vraci vycet, ne prvni chybu, aby sly opravit najednou.
        ///
        /// <para>Je to <b>jedine misto, kde jsou pravidla platnosti profilu</b> - pouziva ho
        /// <see cref="ParamStore.Build"/> pri startu i panel Konfigurace pri nacteni. Kdyby to
        /// byla dve mista, mohl by panel nacist profil, ktery aplikace pri startu odmitne.</para>
        /// </summary>
        public static List<string> Validate(IEnumerable<KeyValuePair<string, string>> pairs)
        {
            var vady = new List<string>();
            if (pairs == null) return vady;

            foreach (var pair in pairs)
            {
                if (!TryGet(pair.Key, out var def))
                {
                    vady.Add($"neznamy parametr '{pair.Key}'");
                    continue;
                }
                var vysledek = def.Validate(pair.Value);
                if (!vysledek.Ok)
                    vady.Add($"'{pair.Key}={pair.Value}': {vysledek.Error}");
            }
            return vady;
        }

        // ============================== deklarace ==============================

        /// <summary>Zapise popis do <see cref="All"/> a vrati odkaz - deklarace je jeden vyraz.</summary>
        private static T Add<T>(T p) where T : Param
        {
            all.Add(p.Def);
            return p;
        }

        /// <summary>Default z kodu v textove podobe (InvariantCulture, "R" - bez ztraty presnosti).</summary>
        private static string Fmt(double v) => v.ToString("R", CultureInfo.InvariantCulture);

        private static BoolParam Bool(string name, string def, string category, string description)
            => Add(new BoolParam(new ParamDef { Name = name, Type = ParamType.Bool, Default = def,
                                                Category = category, Description = description }));

        /// <summary>Cislo; <paramref name="parse"/> pridava omezeni rozsahu (napr. <see cref="ParamParsers.Kladne"/>).</summary>
        private static DoubleParam Num(string name, string def, string category, string description,
                                       Func<string, ParamParseResult> parse = null)
            => Add(new DoubleParam(new ParamDef { Name = name, Type = ParamType.Double, Default = def,
                                                  Parse = parse, Category = category, Description = description }));

        private static StringParam Text(string name, string def, string category, string description)
            => Add(new StringParam(new ParamDef { Name = name, Type = ParamType.String, Default = def,
                                                  Category = category, Description = description }));

        private static PathParam Cesta(string name, string def, string category, string description)
            => Add(new PathParam(new ParamDef { Name = name, Type = ParamType.Path, Default = def,
                                                Category = category, Description = description }));

        /// <summary>Parametr s uplnym vyctem povolenych hodnot (panel z nej muze udelat seznam).</summary>
        private static StringParam Vycet(string name, string def, string[] hodnoty,
                                         string category, string description)
            => Add(new StringParam(new ParamDef { Name = name, Type = ParamType.String, Default = def,
                                                  AllowedValues = hodnoty,
                                                  Category = category, Description = description }));

        /// <summary>Parametr se slozenou hodnotou; <paramref name="parse"/> je TYZ kod, jaky
        /// pouzije runtime pri skutecnem cteni (viz <see cref="ParamParsers"/>).</summary>
        private static StringParam Slozeny(string name, string def,
                                           Func<string, ParamParseResult> parse,
                                           string category, string description)
            => Add(new StringParam(new ParamDef { Name = name, Type = ParamType.String, Default = def,
                                                  Parse = parse,
                                                  Category = category, Description = description }));
    }
}
