using System;
using ARBot.Common.Configuration;
using ARBot.Common.Coordinates;

namespace ARBot.Common.Fusion
{
    /// <summary>
    /// Konfigurace fuzniho filtru - parametry modelu, procesniho sumu, vychozich
    /// kovarianci merenia, detekce smyku a okna historie.
    /// </summary>
    public class FusionConfig
    {
        /// <summary>
        /// Rozchod kol [m] - pro prepocet odometrie na uhlovou rychlost
        /// (<c>omega = (vR - vL) / WheelBase</c>).
        /// <para>Bere se z <see cref="Profile.Rozchod"/>, aby byl jeden zdroj pravdy: konfigurace
        /// se v provozu nikde neprepisuje, takze nesouhlas s profilem by znamenal trvalou
        /// systematickou chybu uhlove rychlosti (drive tu bylo natvrdo 0,5 proti profilovym
        /// 0,41 = -18 %).</para>
        /// </summary>
        public double WheelBase = Profile.Rozchod;

        // --- procesni sum (near-constant-velocity) ---
        /// <summary>Smerodatna odchylka linearniho zrychleni [m/s^2].</summary>
        public double SigmaAccel = 1.0;
        /// <summary>Smerodatna odchylka uhloveho zrychleni [rad/s^2].</summary>
        public double SigmaAngAccel = 2.0;
        /// <summary>Maly izotropni sum polohy [m^2/s] (numericky prah / boCni skluz).</summary>
        public double PositionNoiseFloor = 1e-4;

        // --- vychozi smerodatne odchylky merenia ---
        public double OdoSpeedStd = 0.05;      // [m/s]

        /// <summary>
        /// <b>Sigma uhlove rychlosti z kol</b> (<c>Odo/rate</c>) [rad/s]; parametr <c>odoratestd=</c>.
        ///
        /// <para><b>Do 11. 10. 2026 0,10.</b> S <see cref="SigmaAngAccel"/> 2 rad/s² naroste mezi
        /// merenimi (gyro 100 Hz a kola 91 Hz se stridaji po ~5 ms) nejistota ω o 0,02 (rad/s)²,
        /// tedy vic nez R kol (0,01). Rozhoduje proto posledni merenie: po merenii kol mela kola
        /// v posteriorni ω vahu 0,67 a nesla <b>24 %</b> integralu ω — ne ~3 %, jak rikal
        /// informacni podil (ten plati jen pro konstantni ω). Otoceni robotem rukou nebo prokluz
        /// tak sel do kurzu: 1. 10. −19°, 12. 9. az −52°, zatacky Kola 3b dohromady 120°.</para>
        ///
        /// <para><b>Proc 0,3:</b> rozdil kola − gyro ma sd 0,10–0,19 rad/s v jizde rovne
        /// a 0,17–0,29 v zatackach a k tomu systematicky smyk podvozku 3–7 % a prokluz, takze
        /// 0,10 jako bily sum je malo. Pri 0,3 nesou kola 5,9 % integralu; za vypadku gyra ω unesou
        /// dal (casova konstanta ~20 ms). <see cref="SigmaAngAccel"/> se nemeni — prirustky gyra za
        /// jizdy davaji 0,75–2,2 rad/s². Zmereno <c>ARBot.Analyze gyrokola</c> nad peti zaznamy,
        /// rozhodnuti autora 11. 10. 2026; doc/ekf-fusion.md, tema <c>lok-fuze-rucni-otoceni</c>.</para>
        /// </summary>
        public double OdoRateStd = 0.30;       // [rad/s]

        /// <summary>Hodnota <see cref="OdoRateStd"/> do 11. 10. 2026 — s ni jely vsechny starsi zaznamy
        /// (prehravani zaznamu bez klice <c>odoratestd</c> ji musi pouzit).</summary>
        public const double OdoRateStdLegacy = 0.10;

        public double GyroRateStd = 0.02;      // [rad/s]
        public double CompassHeadingStd = 0.05; // [rad]

        /// <summary>
        /// <b>Podlaha sigmy kurzu z kompasu [rad]</b> — sklada se KVADRATICKY s tim, co hlasi sam
        /// senzor (<c>YprU</c>). Nula = vypnuto (stare chovani).
        ///
        /// <para><b>Nacpak.</b> VN100 hlasi <c>YprU</c> (yaw 1 sigma) p50 <b>0,057-0,061 stupne</b>
        /// a <see cref="Runtime.DefaultMeasurementMapper"/> si to bere primo jako sigmu mereni
        /// <c>IMU/heading</c>. Jenze zmerena chyba proti GPS kurzu je <b>-4,90 / -2,79 stupne</b>
        /// (dva zaznamy 12. 9. 2026), tedy senzor je proti sve skutecne chybe <b>~60-90x
        /// presvedcenejsi</b>. Fuze proto kurz z kompasu <b>nevaži, prebira</b>
        /// (<c>odhad - IMU yaw</c> = 0,00 +- 0,06 stupne) a chyba jde 1:1 do mapy i do mrkve.</para>
        ///
        /// <para><b>Proc to YprU nemuze vedet.</b> Popisuje <b>kratkodoby sum</b> atitudoveho
        /// reseni, ne jeho <b>bias vuci severu</b>. Ten bias je v <b>telesovem ramci</b> (pootoceni
        /// senzoru proti podvozku, zbytek magneticke kalibrace, sikme jeti robotu) a ani otacenim,
        /// ani casem nezmizi — zmereno, ze pulrozdil mezi dvema opacnymi smery jizdy je jen
        /// +-1 stupen, takže to neni tvrde zelezo. Viz doc/imu-and-frames.md.</para>
        ///
        /// <para><b>Odkud vychozich 0,087 rad (5 stupnu):</b> RMS namereneho biasu ze dvou behu je
        /// 4,0 stupne, mezi behy kolisa o ~2 stupne a mistni porucha pole pridava jednotky stupnu
        /// (eta^2 0,17-0,19 rozptylu vysvetli MISTO). Zaokrouhleno nahoru na 5.</para>
        ///
        /// <para><b>Proc kvadraticky a ne maximem:</b> kdyz <c>YprU</c> vyskoci (magneticka
        /// porucha, rozjete VPE), sigma ma rust dal — podlaha ma tu informaci doplnit, ne prebit.</para>
        ///
        /// <para>⚠️ <b>Poctivy filtr z toho nebude, jen min nepoctivy.</b> Chyba kompasu je casove
        /// KORELOVANA (je to bias), a filtr ji bere jako bily sum, takže si ji ze 100 vzorku za
        /// sekundu "vyprumeruje" a hlasena nejistota kurzu spadne rad pod skutecnou chybu. Je to
        /// <b>tataz past jako u <see cref="GpsPosStd"/></b> a jedina skutecna lecba je <b>bias
        /// kompasu jako stav EKF</b> (otevreny ukol, viz doc/ekf-fusion.md). Tohle je mezikrok,
        /// ktery srovnava VAHY proti ostatnim referencim.</para>
        /// </summary>
        public double CompassHeadingStdFloor = Common.Conversions.Deg2Rad(CompassHeadingStdFloorDeg);

        /// <summary>
        /// Vychozi podlaha sigmy kurzu ve <b>stupnich</b> — kanonicka hodnota, ze ktere se odvozuje
        /// jak <see cref="CompassHeadingStdFloor"/> (v radianech), tak default parametru
        /// <c>imuheadingstd=</c>. Psat ji dvakrat by znamenalo, ze se ty dve hodnoty jednou
        /// rozejdou a nikdo si toho nevsimne.
        /// </summary>
        public const double CompassHeadingStdFloorDeg = 5.0;

        /// <summary>
        /// <b>Nejmensi odstup mezi merenimi <c>IMU/heading</c> [s]</b>; 0 = neomezeno (kazdy vzorek).
        ///
        /// <para><b>Nacpak.</b> Podlaha <see cref="CompassHeadingStdFloor"/> srovnava, jak moc se
        /// veri JEDNOMU vzorku. Neresi ale to druhe: filtr bere vzorky jako <b>nezavisle</b>, takze
        /// ze 100 odectu za sekundu si informaci nascita stokrat — jenze chyba kompasu je
        /// <b>bias</b>, tedy pres cely beh temer konstantni, a sto odectu teze konstanty nese
        /// informaci <b>jednoho</b>.</para>
        ///
        /// <para><b>Zmereno 12. 9. 2026:</b> mistne zavisla cast chyby kompasu se pri 0,7 m/s obmeni
        /// za ~7 s (sd mezi bunkami 5 x 5 m byla 2,9-5,0 stupne), montazni a kalibracni cast se
        /// nedekoreluje nikdy. Vychozi <b>1 s</b> je proto konzervativni zacatek: pomer informace
        /// kompas : GPS kurz spadne z ~220 : 1 na ~2,2 : 1, ale kompas zustava kotvou. Data
        /// argumentuji spis pro 0,1 Hz; to je ale vetsi zmena chovani, takze az po zmereni.</para>
        ///
        /// <para>⚠️ <b>Skrti se JEN absolutni kurz, ne gyro.</b> <c>IMU/gyro</c> (uhlova rychlost)
        /// jde dal v plne kadenci a mezi odecty kompasu nese kurz prave ono — jeho chyba je
        /// prevazne BILA (angular random walk), takze u nej je predpoklad nezavislosti zhruba
        /// poctivy. Namereny klidovy bias gyra 0,1-62,6 stupne/h dela za sekundu nanejvys
        /// 0,017 stupne, tedy proti 5 stupnum biasu kompasu nic.</para>
        ///
        /// <para>Tataz lecba a tyz duvod jako <c>MapCorrelatorConfig.MinPeriod</c> (3 s) u korelace
        /// s mapou. Viz doc/ekf-fusion.md.</para>
        /// </summary>
        public double CompassHeadingMinPeriodSec = 1.0;

        /// <summary>
        /// Soft brana (NIS, chi^2(1)) na <c>IMU/heading</c>; 0 = zadna (vychozi, chovani do
        /// 24. 11. 2026). Zatim JEN pro A/B faze 2 (<c>ARBot.Analyze kompasab</c>, varianta V5),
        /// parametr nema. Reject se zamerne nenabizi: na merenii, ktere nese bias, by tvrda brana
        /// zahodila prave ta velka rezidua, ktera ma stav pojmout (tataz vada jako tvrdy gate
        /// korelace s mapou, doc/map-correlation-localization.md).
        /// </summary>
        public double CompassHeadingGate = 0;
        public double GpsPosStd = 1.5;         // [m]

        /// <summary>
        /// Sigma polohy z GPS na jeden fix <b>za jizdy</b> [m]; parametr <c>gpsposstdmoving=</c>.
        /// 0 = vypnuto (vychozi): kazdy fix dostane <see cref="GpsPosStd"/> jako do 26. 11. 2026.
        /// Kladna hodnota plati, kdyz robot jede (kola se toci, nebo GPS hlasi rychlost aspon
        /// <see cref="GpsMinSpeed"/>); ve stani a kdyz o kolech nic nevime, zustava <see cref="GpsPosStd"/>.
        /// DOP se nasobi v obou pripadech (<see cref="GpsScaleStdByDop"/>).
        ///
        /// <para><b>Proc:</b> protifakt <c>ARBot.Analyze gpsduvera</c> (25. 11. 2026,
        /// doc/plan-ekf-faze3-gps.md): <c>gpsposstd</c> 10 misto 30 zlepsi polohu tam, kde chybi koridor
        /// (odstup od osy site p50 −0,29 m, p90 −0,90 m), ale ve stani se poza stahuje za korelovanou
        /// chybou GPS. Ve stani proto dnesni sigma, za jizdy mensi.</para>
        ///
        /// <para><b>Klid tu znamena jen „neposouva se“</b>, ne tentyz klid jako <c>Odo/still</c>: gyro
        /// se nepta, protoze otaceni na miste polohu nemeni. Kola stoji aspon
        /// <see cref="StillMinDurationSec"/>; GPS rychlost nad prahem klid rusi (davky nulovych rychlosti kol
        /// za jizdy, prenaseny robot).</para>
        /// </summary>
        public double GpsPosStdMoving = 0;

        /// <summary>
        /// Prvni fix inicializuje polohu se sigmou <b>vynasobenou DOP</b>
        /// (<c>DefaultMeasurementMapper.PositionStd</c>) misto holeho <see cref="GpsPosStd"/>. Vychozi
        /// <c>false</c> = chovani do 26. 11. 2026. Zatim JEN pro A/B (<c>ARBot.Analyze gpsduvera</c>),
        /// parametr nema. Nacpak: inicializace na slabem prvnim fixu (DOP 4–9,5, 16. a 27. 9. 2026) je
        /// dnes stejne sebejista jako na dobrem, kdezto dalsi fixy uz DOP nesou.
        /// </summary>
        public bool GpsInitStdByDop = false;
        public double GpsSpeedStd = 0.3;       // [m/s]

        // --- relativni yaw (T265 / VIO, 6. 9. 2026) ---
        //
        // T265 nema magnetometr: jeji yaw je o NEZNAMOU KONSTANTU vedle absolutniho kurzu, takze
        // jako kurz se poslat NESMI. Co pouzitelne je, je jeho ZMENA - tim se ta konstanta odecte.
        // Fuze proto z relativniho zdroje bere uhlovou rychlost spocitanou z rozdilu yaw.

        /// <summary>
        /// Delka okna, ze ktereho se pocita uhlova rychlost z rozdilu relativniho yaw [s].
        ///
        /// <para><b>Proc okno, a ne kazdy vzorek:</b> T265 dava pozu 200 Hz, takze derivovat vzorek
        /// po vzorku znamena delit sum yaw casem 5 ms — tedy ho zesilit dvestekrat. Na okne 0,5 s
        /// je z tehoz sumu <c>√2·sigma/0,5</c>, tedy o dva rady mensi cislo.</para>
        ///
        /// <para><b>Okna se NEPREKRYVAJI</b> (kotva se po kazdem mereni posune na soucasny vzorek):
        /// prekryvajici se okna by dala korelovana merenia a filtr by si nadsadil informaci. Tatáž
        /// past a tatáž lecba jako u korelace s mapou (<c>MinPeriod</c>), viz
        /// doc/map-correlation-localization.md.</para>
        /// </summary>
        public double RelYawWindowSec = 0.5;

        /// <summary>
        /// Sigma relativniho yaw z VIO [rad] — z ni vychazi sigma odvozene uhlove rychlosti jako
        /// <c>√2·RelYawStd / okno</c> (dva nezavisle odecty yaw na koncich okna).
        ///
        /// <para>Vychozich 0,002 rad (~0,1 stupne) je <b>odhad</b>, ne mereni: T265 hlasi kvalitu
        /// sledovani, ne sigmu yaw. Naostro se to musi nastavit z dat ze zarizeni — proto je to
        /// parametr a proto se do zaznamu ukladaji cela IMUState z T265.</para>
        /// </summary>
        public double RelYawStd = 0.002;

        // --- kvalita GPS fixu (6. 9. 2026) ---
        //
        // NACPAK: do teto zmeny brala fuze KAZDY fix, u ktereho GPSState.IsFixed rekl "ano",
        // a dala mu VZDY tutez sigmu GpsPosStd. Pocet druzic a DOP pritom GPSState nese - jen se
        // na ne nikdo nedival. Namereno na robotu 6. 9. 2026: odhad polohy ujel ~570 m jednim
        // smerem (~0,7 m/s), zatimco robot STAL a rychlost ve stavu byla nula - tedy polohu
        // netahla predikce, ale prave ta bezvyhradne prijimana mereni.
        //
        // Mise Robotour uz kriteria kvality ma (RobotourConfig.MinSatellites/MaxHdop pri armovani
        // depa), takze fuze byla jedine misto, kde se fix bral bez otazek.

        /// <summary>
        /// Nejmensi pocet druzic, pri kterem se poloha z GPS jeste pouzije; <c>0</c> = nekontrolovat.
        ///
        /// <para>Vychozi <b>4</b> je fyzikalni minimum pro 3D reseni, ne kriterium kvality — to dela
        /// <see cref="GpsMaxDop"/> a hlavne skalovani sigmy. Brana ma odstranit NESMYSL, ne vybirat
        /// dobre fixy: zahodit GPS uplne je horsi nez ji dat malou vahu. Prijimac, ktery pocet
        /// druzic nehlasi (0), branou projde — neznama hodnota neni spatna hodnota.</para>
        /// </summary>
        public int GpsMinSatellites = 4;

        /// <summary>
        /// Nejvyssi pripustny DOP; <c>0</c> = nekontrolovat. Nad touhle hodnotou se poloha zahodi.
        ///
        /// <para>Vychozich <b>10</b> je bezna hranice mezi „slabym" a „spatnym" resenim. Pozor, co
        /// v tom cisle je: u-blox (<c>uBloxGps</c>) plni PDOP (prostorovy, vzdy >= HDOP), takze
        /// prah je prisnejsi, nez by byl proti HDOP. Hodnota 0 znamena „prijimac DOP nehlasi" a branou
        /// projde.</para>
        /// </summary>
        public double GpsMaxDop = 10.0;

        /// <summary>
        /// Skalovat sigma polohy z GPS podle DOP (<c>sigma = GpsPosStd * max(1, DOP)</c>)?
        ///
        /// <para>Tohle je ta <b>podstatna</b> cast: kvalita fixu je spojita velicina a DOP je presne
        /// ten nasobek, o ktery geometrie druzic zhorsuje presnost — takze slaby fix dostane malou
        /// vahu sam od sebe, misto aby se o nem rozhodovalo prahem ano/ne. <c>max(1, …)</c> proto,
        /// ze DOP pod 1 by sigmu zmensoval pod deklarovanou presnost prijimace.</para>
        /// </summary>
        public bool GpsScaleStdByDop = true;
        /// <summary>
        /// <b>PODLAHA</b> sigma kurzu z GPS [rad]. Skutecna sigma se pocita z rychlosti (viz
        /// <see cref="GpsCrossTrackStd"/>) a tohle je jeji fyzicky strop presnosti — pri vysoke
        /// rychlosti by jinak vysla libovolne mala, coz zadny prijimac neumi (multipath, antena,
        /// bocni skluz vozidla).
        /// </summary>
        public double GpsHeadingStd = 0.1;     // [rad]

        /// <summary>
        /// Smerodatna odchylka <b>pricne</b> slozky rychlosti z GPS [m/s] — z ni vychazi sigma
        /// kurzu jako <c>atan2(GpsCrossTrackStd, v)</c>.
        ///
        /// <para><b>Proc se sigma kurzu pocita, a ne zadava.</b> Kurz nad zemi neni merena velicina,
        /// je to <c>atan2</c> z vektoru rychlosti (tak ho pocita i <c>uBloxGps</c>). Jeho nejistota
        /// tedy <b>zavisi na rychlosti</b> a konstantni cislo by tu zavislost
        /// zahodilo: pri 0,5 m/s je to 31 stupnu, pri 3 m/s 5,7. Filtr by pri pomale jizde veril
        /// necemu skoro nahodnemu. Namereno 25. 8. 2026 nad simulaci: 12,2 stupne pri 0,5 m/s
        /// a 3,7 pri 3,0 — presne ta zavislost.</para>
        ///
        /// <para>Vychozi hodnota je stejna jako <see cref="GpsSpeedStd"/>: u prijimace, ktery resi
        /// rychlost z Dopplera, neni duvod cekat, ze pricna slozka je jinak presna nez podelna.</para>
        /// </summary>
        public double GpsCrossTrackStd = 0.3;  // [m/s]
        public double CameraPosStd = 0.1;      // [m]
        public double CameraHeadingStd = 0.03; // [rad]
        public double CameraSpeedStd = 0.1;    // [m/s]

        // --- detekce smyku ---
        /// <summary>Max fyzikalni zrychleni kola [m/s^2]; nad nim se predpoklada smyk/hrabani.</summary>
        public double MaxWheelAccel = 5.0;
        /// <summary>Nasobek R odometrie pri detekovanem smyku.</summary>
        public double SlipRScale = 100.0;

        /// <summary>Rychlost, pod kterou nedavame smysl kurzu/rychlosti z GPS [m/s].</summary>
        public double GpsMinSpeed = 0.3;

        /// <summary>
        /// Znamenko odometricke uhlove rychlosti: <c>omega = OdoOmegaSign * (vR - vL) / WheelBase</c>.
        /// Default <b>+1</b> je fyzikalne spravny (rychlejsi prave kolo = zatoceni vlevo = +CCW) a
        /// <b>shoduje se s predchozi generaci robotu</b>, ktera pocitala
        /// <c>OdometryRotationSpeed = (RightWheelSpeed - LeftWheelSpeed) / rozchod</c> - tedy tentyz
        /// vzorec vcetne znamenka. Prepinac tu zustava jen jako pojistka pro pripad zmeny polarity
        /// enkoderu driveru: kdyby odometricke omega slo proti gyroskopu, filtr by je proti sobe vazil
        /// a kurz by se rozjel. Overeni na zarizeni: otocit robotem na miste vlevo a porovnat znamenko
        /// s <c>IMUState.AngularVelocity.Z</c>.
        /// </summary>
        public double OdoOmegaSign = +1.0;

        // --- chybove stavy senzoru (doc/plan-ekf-chyby-senzoru.md, faze 1) ---

        /// <summary>
        /// <b>Bias gyra (osa Z tela) jako stav EKF</b>; parametr <c>ekfgyrobias=</c>, vychozi
        /// <c>false</c> = stav ho nema a filtr se chova jako do 24. 11. 2026.
        ///
        /// <para>S nim <c>IMU/gyro</c> meri <c>ω + b_g</c> a <c>b_g</c> je nahodna prochazka
        /// (<see cref="GyroBiasRandomWalk"/>). <b>Proc:</b> kompenzovane gyro VN100 nese bias, ktery
        /// VPE odhaduje spatne — 1. 10. 2026 ve FreeRunu o ~100–180 °/h, tedy 20–30° kurzu za 583 s
        /// (doc/ekf-fusion.md, „Za jizdy premereno“, bod 1). Kurz dnes drzi kompas, takze se to
        /// projevi, az kompasu prestane filtr slepe verit (faze 2 planu).</para>
        ///
        /// <para>Pozorovatelny je hlavne <b>v klidu</b> (<see cref="StillRateStd"/>): kola stoji,
        /// tedy ω = 0 a gyro meri primo bias. Za jizdy jen slabe z kompasu a GPS kurzu.</para>
        /// </summary>
        public bool GyroBiasState = false;

        /// <summary>
        /// Pocatecni sigma biasu gyra [rad/s]. 0,001 rad/s = 206 °/h: pokryje nejvetsi namerenou
        /// chybu kompenzovaneho gyra v klidu (176 °/h, 1. 10. 2026), bezne je 0,1–62,6 °/h.
        /// </summary>
        public double GyroBiasInitStd = 0.001;

        /// <summary>
        /// Nahodna prochazka biasu gyra [rad/s/√s]: za cas <c>t</c> se bias smi zmenit o
        /// <c>GyroBiasRandomWalk·√t</c>. 2·10⁻⁵ = ~33 °/h za minutu, ~100 °/h za 10 minut — rad
        /// zmeny, kterou VPE za jizdy nedotahla (1. 10. 2026). Je to odhad z jedne jizdy, ne
        /// mereni; ladi se A/B (<c>ARBot.Analyze chybyab</c>).
        /// </summary>
        public double GyroBiasRandomWalk = 2e-5;

        /// <summary>
        /// <b>Do fuze SYROVE gyro</b> (<see cref="Models.IMUState.AngularVelocityRaw"/>) misto
        /// kompenzovaneho; bez syroveho ve zprave (zaznamy pred 24. 9. 2026, jine IMU) se vezme
        /// kompenzovane. Zatim JEN pro A/B (<c>ARBot.Analyze chybyab</c>), parametr nema.
        ///
        /// <para><b>Proc to zkouset:</b> bias kompenzovaneho gyra neni stabilni — VPE si svuj odhad
        /// biasu za jizdy prepocitava, takze v klidu po startu je jiny nez o par minut pozdeji
        /// (29. 9. 2026: −260 °/h v klidu, ~−14 °/h za jizdy; zmereno <c>chybyab</c> 24. 11. 2026).
        /// Syrove gyro ma offset tisice °/h, ale meni se plynule s teplotou (~−185 °/h/°C)
        /// a referencni draha „kola + syrove gyro − bias z oken klidu" vysla 13. 10. 2026 nejlepe
        /// ze vsech (doc/ekf-fusion.md). Ma smysl jen s <see cref="GyroBiasState"/> a velkou
        /// <see cref="GyroBiasInitStd"/>. Detekce klidu dal bere kompenzovane gyro.</para>
        /// </summary>
        public bool GyroUseRaw = false;

        /// <summary>
        /// <b>Detekce klidu</b> [rad/s]; parametr <c>ekfstill=</c>. Kdyz obe kola stoji a gyro je
        /// v klidu (<see cref="StillGyroMaxRate"/>), posle mapper misto <c>Odo/rate</c> merenie
        /// <c>Odo/still</c>: ω = 0 s touto sigmou. 0 = vypnuto (vychozi, chovani do 24. 11. 2026).
        ///
        /// <para><b>Proc to neni jen <c>Odo/rate</c> s mensi sigmou:</b> kola stojici v pozicni
        /// smycce rikaji „robot se neotaci" mnohem presneji nez jedouci kola (smyk 3–7 %), ale jen
        /// dokud s robotem nikdo neotaci rukou (kalibrace kompasu, `lok-fuze-rucni-otoceni`) — proto
        /// podminka na gyro a tvrda brana <see cref="StillGate"/>.</para>
        ///
        /// <para>0,002 rad/s (0,11 °/s): telo stojiciho robotu se neotaci, ostatek jsou vibrace.
        /// S biasem gyra ve stavu je to merenie, ze ktereho se bias uci.</para>
        /// </summary>
        public double StillRateStd = 0;

        /// <summary>Hodnota <see cref="StillRateStd"/>, kterou nastavi <c>ekfstill=true</c> [rad/s].</summary>
        public const double StillRateStdDefault = 0.002;

        /// <summary>
        /// Kola „stoji", kdyz je rychlost obou pod touto mezi [m/s]. V pozicni smycce motorove
        /// jednotky je stojici kolo presne nula; mez jen odfiltruje kvantovani enkoderu.
        /// </summary>
        public double StillWheelMaxSpeed = 0.005;

        /// <summary>
        /// Kola musi stat aspon tak dlouho [s], nez se klid uzna — telo se po zastaveni jeste
        /// chvili houpe. Vyznam ma i opacny smer: rozjezd klid ukonci okamzite.
        /// </summary>
        public double StillMinDurationSec = 0.5;

        /// <summary>
        /// Gyro „je v klidu", kdyz <b>prumer</b> jeho osy Z pres posledni
        /// <see cref="StillGyroWindowSec"/> je v absolutni hodnote pod touto mezi [rad/s].
        /// 0,0087 rad/s = 0,5 °/s, tedy desetinasobek nejvetsiho nameraneho biasu (176 °/h =
        /// 0,05 °/s) a zlomek otaceni rukou (desitky °/s). Prumer, ne maximum: bily sum gyra
        /// v klidu je 0,2–0,5 °/s na vzorek, maximum ze sta vzorku by mez prekracovalo porad.
        /// </summary>
        public double StillGyroMaxRate = 0.0087;

        /// <summary>Okno prumeru gyra pro <see cref="StillGyroMaxRate"/> [s].</summary>
        public double StillGyroWindowSec = 0.5;

        /// <summary>
        /// Sigma gyra (<c>IMU/gyro</c>) v klidu [rad/s] misto <see cref="GyroRateStd"/>. 0,008 rad/s
        /// = 0,46 °/s je horni okraj bileho sumu stojiciho gyra (prirustky 0,3–0,7 °/s za 10 ms,
        /// doc/ekf-fusion.md, "Kola nesou ~24 %"); jizdni 0,02 je v klidu ~2–5× pesimisticke a bias
        /// by se s nim ucil 6–25× pomaleji. Za jizdy jsou vibrace o rad vetsi, tam plati 0,02.
        /// </summary>
        public double StillGyroStd = 0.008;

        /// <summary>
        /// Tvrda brana merenia <c>Odo/still</c> a <c>IMU/gyro</c> v klidu (NIS, χ²(1); 10,83 = 0,999).
        /// Merenie s vetsim NIS se zahodi: kdyz se robot pres stojici kola presto otaci (rukou),
        /// nesmi se to naucit jako bias. Na gyru je potreba hlavne na zacatku otaceni, nez ho
        /// zachyti prumer gyra (<see cref="StillGyroMaxRate"/>).
        /// </summary>
        public double StillGate = 10.83;

        // --- bias kompasu (doc/plan-ekf-chyby-senzoru.md, faze 2) ---

        /// <summary>
        /// <b>Bias kompasu (yaw VN100) jako stav EKF</b>; parametr <c>ekfcompassbias=</c>, vychozi
        /// <c>false</c> = stav ho nema (chovani do 24. 11. 2026).
        ///
        /// <para>S nim <c>IMU/heading</c> meri <c>θ + b_c</c>. Jine merenia kurzu (<c>GPS/heading</c>,
        /// koridor, korelace s mapou) ho nenesou a jsou jedine, z ceho se da <c>b_c</c> od θ oddelit.
        /// Model je Gauss–Markov 1. radu (<see cref="CompassBiasSteadyStd"/>,
        /// <see cref="CompassBiasTauSec"/>), ve stani zmrazeny (<see cref="CompassBiasFreezeAtRest"/>).</para>
        ///
        /// <para><b>Proc:</b> chyba kompasu je bias, ne bily sum. Po kalibraci 18. 9. 2026 −2,5 / −1,6°
        /// a mezi dvema behy 13 min po sobe jina (−3,4 proti −1,1°), A/B 1. 10. 2026: podlaha 5° + 1 Hz
        /// stahne chybu jen na 25–45 % biasu (doc/ekf-fusion.md). Navrh a oponentura:
        /// doc/plan-ekf-chyby-senzoru.md, faze 2.</para>
        /// </summary>
        public bool CompassBiasState = false;

        /// <summary>
        /// Ustalena sigma biasu kompasu [rad] (Gauss–Markov). 4° = RMS medianu „kompas sam“ pres
        /// 14 jizd 3,77° (A/B 1. 10. 2026, doc/ekf-fusion.md) a RMS zmereneho biasu 3,99° (12. 9.).
        /// Bez informace se k ni nejistota vraci a odhad doznivava k nule, tedy k dnesnimu chovani.
        /// </summary>
        public double CompassBiasSteadyStd = Common.Conversions.Deg2Rad(4.0);

        /// <summary>Pocatecni sigma biasu kompasu [rad]; stejna jako <see cref="CompassBiasSteadyStd"/>.</summary>
        public double CompassBiasInitStd = Common.Conversions.Deg2Rad(4.0);

        /// <summary>
        /// Casova konstanta Gauss–Markova biasu kompasu [s]. 600 s: chyba kompasu drzi po minutach
        /// (`kurz z pole − yaw` 3,2–4,8° po minutach, τ ≳ 600 s, doc/ekf-fusion.md „Dusledek pro
        /// podlahu σ kompasu“). Data rozhoduji jen mezi 300 a 600 s; ladi se A/B
        /// (<c>ARBot.Analyze kompasab</c>).
        /// </summary>
        public double CompassBiasTauSec = 600;

        /// <summary>
        /// <b>Ve stani bias kompasu nepredikovat</b> (bez utlumu a bez procesniho sumu), kdyz je
        /// odhad rychlosti pod <see cref="GpsMinSpeed"/>. Zatim bez parametru, jen pro A/B.
        ///
        /// <para>⚠️ Zmrazena je jen PREDIKCE. Merenia ho ve stani menit dal mohou: kompas deli
        /// inovaci mezi θ a <c>b_c</c> podle jejich kovariance (po <c>InitializeHeading</c> se tak
        /// ve stani dotahne ~33 % rozporu, test <c>InitializeHeading_UnikDoBiasu…</c>; runtime proto
        /// se zapnutym <c>b_c</c> kurz ze <c>start=</c> nevklada, otazka O3 v
        /// doc/plan-ekf-chyby-senzoru.md), stejne jako GPS kurz vozidla nebo koridor, kdyz ve stani
        /// prijdou.</para>
        ///
        /// <para><b>Proc:</b> ve stani neni <c>b_c</c> pozorovatelny — GPS kurz pod 0,3 m/s nevznika
        /// a koridor ve stani skoro ne. Kompas sam meri jen soucet θ + b_c, takze bez zmrazeni by
        /// <c>b_c</c> pohltil drift gyra (simulace navrhu: 176 °/h a 900 s stani 4,96° bez
        /// zmrazeni, 0,88° se zmrazenim, 0,67° dnes) a Gauss–Markov by odhad k nule vracel prave
        /// tehdy, kdy o nem nikdo nic nevi.</para>
        /// </summary>
        public bool CompassBiasFreezeAtRest = true;

        /// <summary>
        /// <b>Pojistka biasu kompasu</b>; parametr <c>ekfcompassalarmdrop=</c>. Plati jen s
        /// <see cref="CompassBiasState"/>: kdyz alarm biasu kompasu (|b_c| nad 15° po 10 s) bezi,
        /// kurz z kompasu do fuze nejde, zpet az koncem alarmu (pod 10° po 30 s). Dela to
        /// <see cref="Diagnostics.CompassBiasGuard"/> v mapperu. <c>false</c> = alarm jen hlasi.
        ///
        /// <para><b>Proc vychozi true:</b> bias kompasu se podle rozboru 25. 11. 2026 ma zapinat jen
        /// s touto pojistkou (doc/plan-ekf-chyby-senzoru.md, „Vyhodnoceni pro provoz“), a bez
        /// <c>ekfcompassbias=true</c> nedela nic, takze vychozi beh se nemeni. Prehravani zaznamu
        /// bez klice ji bere jako vypnutou (binarka ji tehdy nemela).</para>
        /// </summary>
        public bool CompassBiasAlarmDrop = true;

        // --- faze 5: naklon a kurz z magnetometru (doc/plan-ekf-faze5-naklony.md) ---

        /// <summary>
        /// <b>Naklon jako stav EKF</b> (faze 5b); parametr <c>ekftilt=</c>, vychozi <c>false</c> = stav
        /// naklon nema a <c>ControlLoop</c> ho dal bere z posledniho IMU (chovani do 25. 11. 2026).
        ///
        /// <para>Stav dostane <c>[p, r, ω_x, ω_y, b_x, b_y]</c> (<see cref="StateLayout.TiltPitch"/> …):
        /// predikce Eulerovou kinematikou z rychlostnich stavu, ktere meri gyro x/y
        /// (<see cref="GyroRateMeasurement"/>), a korekce smerem tize z akcelerometru s odectenou
        /// dynamikou z kol (<see cref="TiltMeasurement"/>). <b>Na svislici VPE (VN100) nezavisi</b>:
        /// ta byla v epizodach 23. 9., 29. 9. a 1. 10. 2026 vedle o 6–48° a VN yaw s ni o 15–180°
        /// (doc/imu-and-frames.md, „Rozbor 14. 10. 2026“). Se <see cref="CompassHeadingSource"/>
        /// = Field z ni vznika i kurz z magnetometru.</para>
        /// </summary>
        public bool TiltState = false;

        /// <summary>
        /// Zdroj absolutniho kurzu z IMU; parametr <c>imuheadingsrc=vn|field</c>, vychozi
        /// <see cref="ImuHeadingSource.Vn"/> = yaw VN100 jako do 25. 11. 2026. <see cref="ImuHeadingSource.Field"/>
        /// = kurz z magnetometru s vlastni svislici (<see cref="FieldHeadingMeasurement"/>): s naklonem ve
        /// stavu ze stavu, bez nej z komplementarniho filtru v mapperu (<see cref="TiltObserver"/>).
        /// Zdroj je vzdy jen jeden (oba stoji na temz magnetometru), sdili podlahu
        /// <see cref="CompassHeadingStdFloor"/>, skrceni <see cref="CompassHeadingMinPeriodSec"/>
        /// a bias kompasu <see cref="CompassBiasState"/>.
        /// </summary>
        public ImuHeadingSource CompassHeadingSource = ImuHeadingSource.Vn;

        /// <summary>
        /// Konstanta D kurzu z pole [rad] (<c>imufieldoffset=</c> ve stupnich), <c>θ_F = π/2 − α − D</c>.
        /// 3,42° = deklinace, kterou dnes aplikuje VN (registr 21, vnprobe 12. 9. 2026); s ni je kurz
        /// z pole totozny s VN yaw, kdykoli je VPE konzistentni (pole − yaw +3,49° 18. 9., +3,64° 25. 9.).
        /// Zbytek (montaz, zbytkove zelezo) nese bias kompasu.
        /// </summary>
        public double FieldHeadingOffsetRad = Common.Conversions.Deg2Rad(3.42);

        /// <summary>
        /// Pevna reference |B| kalibrace [G] (<c>imufieldbref=</c>); ≤ 0 = pevna brana vypnuta.
        /// 0,4896 G z registru 21 (12. 9. 2026). Pole mimo ±<see cref="FieldBRefTol"/> = zneplatnena
        /// kalibrace (14. 9. 2026 zelezo kabelu: |B| 0,56–0,70 G, brana zavrena 100 % jizdy).
        /// Po nove kalibraci prepsat.
        /// </summary>
        public double FieldBRefG = 0.4896;

        /// <summary>Tolerance pevne brany |B| [podil].</summary>
        public double FieldBRefTol = 0.10;

        /// <summary>Tolerance |B| proti mediánu za 60 s [podil] (mistni poruchy pole).</summary>
        public double FieldBShortTol = 0.03;

        /// <summary>Tolerance sklonu pole proti mediánu za 60 s [rad].</summary>
        public double FieldDipTolRad = Common.Conversions.Deg2Rad(5.0);

        /// <summary>Okno prumeru akcelerometru a magnetometru [s].</summary>
        public double FieldAccWindowSec = 0.5;

        /// <summary>Okno fitu rychlosti kol pro v̇ [s].</summary>
        public double FieldWheelWindowSec = 0.3;

        /// <summary>Brana svislice z akcelerometru: |prumer f| proti mediánu za 60 s [podil].</summary>
        public double FieldAccGate = 0.02;

        /// <summary>Nejvetsi odectene dynamicke zrychleni, se kterym se svislice jeste bere [m/s²].</summary>
        public double FieldDynAccMax = 1.0;

        /// <summary>Odecitat dynamiku z kol (vypnuti jen pro A/B).</summary>
        public bool FieldDynComp = true;

        /// <summary>Kp komplementarniho filtru svislice bez naklonu ve stavu [1/s] (sweep 25. 11. 2026).</summary>
        public double FieldTiltKp = 1.0;

        /// <summary>Ki komplementarniho filtru svislice [1/s²].</summary>
        public double FieldTiltKi = 0.01;

        /// <summary>
        /// Nejvetsi stari posledni korekce svislice z akcelerometru [s], se kterou se kurz z pole BEZ
        /// naklonu ve stavu jeste vyda; 0 = bez omezeni. Bez korekce filtr svislice jede jen na
        /// kompenzovanem gyru x/y, jehoz bias VPE nedotahuje (spec. § 4: 200–450 °/h, tedy svislice
        /// 3–7° za minutu a kurz z pole ×2,25) — a do revize 25. 11. 2026 se o tom nikde nehlasilo.
        /// 30 s je odhad (za tu dobu nejvys ~2–4° svislice), ne mereni.
        /// </summary>
        public double FieldTiltMaxAgeSec = 30.0;

        /// <summary>Vlastni sigma kurzu z pole [rad]; sklada se kvadraticky s <see cref="CompassHeadingStdFloor"/>.</summary>
        public double FieldHeadingOwnStd = Common.Conversions.Deg2Rad(0.3);

        /// <summary>Pocatecni sigma naklonu ve stavu [rad].</summary>
        public double TiltInitStd = Common.Conversions.Deg2Rad(10.0);

        /// <summary>Pocatecni sigma rychlosti ω_x, ω_y [rad/s].</summary>
        public double TiltRateInitStd = 0.5;

        /// <summary>
        /// CWNA uhloveho zrychleni kolem os x, y [rad/s²·√s] (navrh 5b). <b>Tenhle clen, ne
        /// <see cref="TiltAngleRandomWalk"/>, urcuje, jak rychle naklon sleduje akcelerometr:</b> i pri
        /// gyru 100 Hz z nej na uhlu zbude <c>σ²·dt_gyro²/12</c> ≈ 2,1·10⁻⁴ rad²/s, asi 8× vic nez
        /// nahodna prochazka. S vychozimi hodnotami (5; rw 0,005; gyro 100 Hz se σ 0,02 rad/s;
        /// <c>IMU/tilt</c> 10 Hz se σ 1°) vychazi casova konstanta ~0,36 s (ustaleny Kalman, revize
        /// faze 5b 25. 11. 2026), tedy ~3× rychlejsi nez komplementarni filtr s Kp 1 (τ 1 s). τ ~1 s
        /// by dalo 0,5 (0,97 s) az 1 (0,89 s). Clen roste s periodou gyra (dt²), takze cislo plati
        /// jen pri teto kadenci.
        /// </summary>
        public double TiltAngAccelStd = 5.0;

        /// <summary>
        /// Nahodna prochazka naklonu [rad/√s] (nemodelovane chyby predikce). Na rychlost sledovani
        /// akcelerometru ma maly vliv (0,002 → τ 0,375 s, 0,02 → 0,225 s pri vychozim
        /// <see cref="TiltAngAccelStd"/>); puvodni tvrzeni „ridi to, τ ~1 s jako u Kp 1“ zanedbavalo
        /// CWNA clen a neplatilo (revize faze 5b, 25. 11. 2026).
        /// </summary>
        public double TiltAngleRandomWalk = 0.005;

        /// <summary>Nahodna prochazka biasu gyra x, y [rad/s/√s] (navrh 5b; 300 s ≈ 360 °/h).</summary>
        public double TiltGyroBiasRandomWalk = 1e-4;

        /// <summary>Pocatecni sigma biasu gyra x, y [rad/s].</summary>
        public double TiltGyroBiasInitStd = 0.005;

        /// <summary>Sigma gyra x, y [rad/s].</summary>
        public double TiltGyroXyStd = 0.02;

        /// <summary>Podlaha sigmy merenia <c>IMU/tilt</c> [rad].</summary>
        public double TiltAccStdFloor = Common.Conversions.Deg2Rad(1.0);

        /// <summary>Nejkratsi odstup merenia <c>IMU/tilt</c> [s] (10 Hz).</summary>
        public double TiltMeasMinPeriodSec = 0.1;

        /// <summary>Mekka brana χ²(2) merenia <c>IMU/tilt</c> (99,9 %); ≤ 0 = bez brany.</summary>
        public double TiltMeasGate = 13.82;

        /// <summary>Okno historie = max kompenzovatelna latence.</summary>
        public TimeSpan HistoryWindow = TimeSpan.FromSeconds(3);

        /// <summary>
        /// Referencni bod lokalni ENU roviny - misto, kde plati [X, Y] = [0, 0].
        /// Pokud je null, GPS adapter ji zalozi z prvniho platneho fixu.
        /// </summary>
        public GeoReference GeoReference;
    }

    /// <summary>Zdroj absolutniho kurzu z IMU (<see cref="FusionConfig.CompassHeadingSource"/>, <c>imuheadingsrc=</c>).</summary>
    public enum ImuHeadingSource
    {
        /// <summary>Yaw VN100 (<c>IMU/heading</c>), chovani do 25. 11. 2026.</summary>
        Vn = 0,
        /// <summary>Kurz z magnetometru s vlastni svislici (<c>IMU/fieldheading</c>), faze 5.</summary>
        Field = 1,
    }
}
