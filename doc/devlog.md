# DevLog — deníček vývoje

Chronologický **záznam postupu vývoje den po dni** — stručné shrnutí, *co* se ten den dělalo,
*proč* a *v jakém stavu* to skončilo. Slouží jako souvislý příběh projektu napříč sezeními
i lidmi (viz [CLAUDE.md](../CLAUDE.md), pravidlo „vše v repozitáři").

**Vztah k [decisions.md](decisions.md):** deník rozhodnutí drží *proč* u netriviálních
rozhodnutí (trvalé odůvodnění). DevLog drží *časovou osu* — co se který den udělalo, na čem se
pokračuje, co je otevřené. **Neduplikuj** — když den přinesl zásadní rozhodnutí, shrň ho jednou
větou a **odkaž** do `decisions.md`; detaily domény odkaž do příslušného `doc/*.md`.

## Jak psát záznamy (pravidla)

- **Jeden nadpis `## RRRR-MM-DD` na den práce.** Absolutní datum (ne „včera"). **Nejnovější nahoru**
  (nad tuto sekci s pravidly to nepatří — přidávej pod čáru níže, na začátek seznamu dnů).
- **Zapisuj na konci pracovního sezení** (nebo když dokončíš smysluplný kus). Když už dnešní
  datum má nadpis, **připiš k němu** další odrážku, nezakládej druhý.
- **Formát dne:** krátký souhrn v odrážkách. Doporučené položky (vynech, co nedává smysl):
  - **Hotovo:** co se dokončilo a ověřilo (build/testy/na zařízení).
  - **Rozpracováno / další krok:** kde se pokračuje příště. Od 17. 9. 2026 uváděj u tématu jeho
    id z registru [ukoly.yaml](ukoly.yaml) (např. `kompas-sigma-podlaha`), aby šel záznam dne
    spárovat se stavem v [ukoly.md](ukoly.md) — a stav změň **tam**, ne jen tady.
  - **Rozhodnutí:** jedna věta + odkaz do [decisions.md](decisions.md), pokud padlo zásadní rozhodnutí.
  - **Odkazy:** dotčené soubory, `doc/*.md`, commit (`git` hash), issue.
- **Stav ověření uváděj pravdivě** — co je odsimulované vs. co je nutné ověřit na HW (viz CLAUDE.md).
- **Obrázky: nový záznam = nový soubor.** Obrázek v `doc/media/`, na který se odkazuje starší záznam,
  se **nepřepisuje** (pokud o to není výslovně požádáno) — každý den/záznam má vlastní název souboru
  (např. `world-view-road-width.png`, ne znovu `world-view.png`). *Proč:* přepsáním se odkaz pod
  starším datem začne odkazovat na pozdější práci — stalo se, že pod 6. 8. byl `world-view.png`,
  který po úpravě 7. 8. ukazoval šířky cest, jež k 6. 8. neexistovaly. Když jeden obrázek sdílí víc
  záznamů, rozdělit na dva.
- **Čeština**, věcně a stručně (deník, ne esej). Nezapisuj to, co se dá vyčíst z gitu jedním
  příkazem — přidávej *kontext a záměr*, který v diffu není.

> **Pokyn pro Claude / asistenta:** DevLog průběžně **sám udržuj**. Na konci sezení, ve kterém
> vznikla smysluplná změna, přidej (nebo doplň) záznam pro dnešní den dřív, než skončíš. Starší
> sezení mohou být požádána o zpětné doplnění — chybějící dny klidně dorekonstruuj z git historie
> a označ je `(zpětně z gitu)`.

---

## 2027-01-01

- **Rozbor dlouhé jízdy 31. 12. 2026** (`records/AR800/20261231-132556.rec`, Track v Modřanech, regulérní
  pokus do [Robotour Marathonu](https://robotika.cz/competitions/robotour/marathon-5kmh/cs); výsledek se hlásí
  odkazem na GPS trasu a video, [trasa na OSM](https://www.openstreetmap.org/user/Ales%20Ruda/traces/12555461), [video](https://youtu.be/uMpTSZLUT4c)): 7,0 km podle GPS za 72,5 min, 5 km za 51,7 min, nejlepší hodina 5,84 km, 34 Wh.
  Žádné uváznutí, žádné uzavření hrany, `GoalUnsafe` 0 z 82 019 plánů.
- **Seká se obraz, mapa jede:** snímky chybí v záznamu, vykreslování je v pořádku. `fsync` na vlákně
  zápisu se od ~28 GB protáhl až na 2,9 s. Opraveno v kódu, na zařízení neběželo
  (`prov-zaznam-vynechava-snimky`).
- **Poloměr kola +2,5 %** (činitel 0,923 → 0,946): kola / tětiva GPS 0,975. Doppler dává jen +1,1 až
  2,1 %, takže ověřit další jízdou. Autor: nové pláště, staré byly nejspíš měkčí (`hw-prumer-kola-verze-800`).
- **Brzdová světla** svítí celou pěticí (`hw-brzdova-svetla-cela`), na robotu neověřeno.
- ⚠️ **Nouzové zastavení za jízdy samo přeskakuje:** 554 sepnutí, 429 z nich na jediný rámec; starší jízdy
  to nemají. Autor: známý problém, výkonové kontakty tlačítka při malém signálovém proudu oxidují; ~5 A oxid
  vypálí a kontakt pak nějaký čas funguje (`hw-nouzove-zastaveni-preskakuje`).
- **Objíždění vpravo poprvé na robotu** (tatáž jízda): 40 objíždění, 24 vpravo a 16 vlevo, začátek p50 3,5 m před
  překážkou; výpočet na velkých jádrech 20,1 ms proti 12,2 ms bez objíždění. Blinkry a odstup od lidí ověřené
  nejsou (`lp-vyhybani-citelne-pro-lidi`).
- **Kapacita v BMS opravená na 20 Ah** (autor), téma `hw-bms-kapacita` uzavřené. Na jízdě 31. 12. sedí pokles
  stavu nabití (13 %) na odebraný náboj (2,65 Ah).
- **Nastavení BMS přečtené** z vývojového PC přes BLE (jen čtení, robot byl vypnutý). Ochrany fungují, ale meze jsou
  volnější než u článků; tabulka v [hardware.md](hardware.md), autor pak meze zpřísnil podle specifikace EVE
  a nové čtení to potvrdilo. Stav nabití po změně skočil ze 49 na 41 %, srovná ho až plné nabití (`hw-bms-nastaveni`).
- **Rozpad USB z 23. 12. uzavřen** (`hw-usb-rozpad-23-12`): neopakoval se a silvestrovská jízda je bez výpadku.
- **ARBot vyhrál Robotour Marathon** ([výsledek](https://robotika.cz/competitions/robotour/marathon-5kmh/cs#270101): 5,84 km za 60 min, první robot přes 5 km za hodinu, výzva tím
  končí). Web: osm prvních míst, rekord 7,0 km, umístění a článek.
- **Registr:** podle záznamu uzavřeno 10 témat, 5 nových. Pomalé plány po probuzení běží na malých
  jádrech (p50 47,9 proti 13,4 ms), rozhodnutí o připnutí je na autorovi (`lp-vykon-retezu-na-arm`).
  `zasek` a `okluze` na záznamu s `localframe=odom` padají (`nast-analyze-grid-odom`).
- **Web:** článek [jizda-2026-12-31.html](../web/pages/jizda-2026-12-31.html) s grafy dráhy a rychlosti.
  Na [stavbě verze 800](../web/pages/stavba-800.html) přibyla dvojice T-800 a budka; fotka T-800 je cizí
  (Daniel Oberhaus, CC BY 2.0, upravená), popisek s autorem a licencí u ní musí zůstat.

## 2026-12-31

- **Příprava na jízdu v Modřanech:** `config/pi-provoz.cfg` přepnutý na `OSM/modrany2.osm` a
  `OSM/modrany2.track`, `maxspeed=` 0,8 → **1,7** m/s (jako před přestavbou). Nahráno na robota
  a služba restartována; profil i mapa se načetly, obě D435 běží po USB 2. **Nejelo se:** 1,7 m/s
  s verzí 800 a s kamerami na 15 sn/s venku ještě neběželo (`prov-usb2-kamery-venku`).
  Nasazen i aktuální program: do té doby měl robot binárku se starým rozchodem kol 0,41 m
  (`hw-rozchod-verze-800`).
- **Otevření záznamu** (`nast-otevreni-velkeho-zaznamu`): autor po testovací jízdě hlásil, že otevření
  padá na chybě. **File → Open byla od začátku prázdná metoda s TODO**; po kliknutí se jen zavřelo menu
  a do *Debug output* spadla hláška Avalonie „PlatformImpl is null, couldn't handle input“, která
  vypadala jako příčina. Poznalo se to z výpisu paměti běžící aplikace (příkaz *View* se vůbec
  nespustil). *Open…* teď dělá totéž co *Runtime → View…*. Cestou se našlo, že nad
  `20261231-132556.rec` (109 GB, 1,26 mil. zpráv) okno při otevření na 9–17 s zamrzne:
  čtení indexu se na každou položku ptalo systému na délku souboru.
  Index se teď čte **0,9–1,5 s** místo 8,4–9,8 s, položky jsou shodné. Když otevření selže, jde důvod
  do `Trace` a prázdné pohledy se neotevřou.

## 2026-12-30

- **Změřeno na robotu:** GPS ruší **USB 3 linka** kamer, ne kamery samy (`hw-gps-slaba-po-prestavbe`,
  `deploy/gpsusb.sh`). Stejný obraz z obou D435 přes tytéž kabely: po USB 3 šum 168–169 a 7–11 družic,
  po USB 2 šum 144–146 a 13–16 družic, tedy jako s vypnutými kamerami. Kabely PremiumCord nestačí.
- **Hotovo a na robotu vyzkoušeno:** přepínač `camerausb=3|2`; provozní profil jede po USB 2 na
  15 sn/s. GPS má se zapnutými kamerami i uvnitř paneláku 14–15 družic. Dvě pasti: spící kamera při
  přepnutí zmizí ze sběrnice a cesta zpět na USB 3 chce reset kamery ve zvláštním procesu
  ([hardware.md](hardware.md)). Po studeném zapnutí kamery naběhly samy, GPS uvnitř ani za
  4 min polohu neměla (šum v pořádku), u okna se chytla; autor to prozatím bere za funkční. Jízda a GPS venku neověřené.
- **Na robotu vyměněná jednotka `arbot.service`:** od září tam zůstala stará s `StartLimitBurst=5` / 300 s,
  protože `nasad.ps1` jednotku jen nahraje, ale do systému neinstaluje. Teď sedí s repozitářem.
- **Stránka náhledu:** půdorys / kamera / cesta drží vedle sebe (na mobilu celé pod tlačítky akcí),
  senzory jsou tabulka jméno | stav. Vyzkoušeno v simulaci, nasazeno na robota.
- **Teploty složeného robotu (stojí uvnitř, větrák desky běží trvale z 5 V):** SoC 35–37 °C v klidu, po minutě
  plné zátěže všech jader 45 °C (ještě mírně rostla) bez škrcení, po uvolnění za 5 s zpět na 38 °C; NVMe 34–38,
  obě D435 41–42, VN100 30, motorová jednotka 26–27, baterie 22 °C. Bez větráku měl SoC 63–65 °C.
  `pwmfan` desky hlásí 0, ale nic na něm nevisí. Neměřeno: motory a jednotka za jízdy, léto a slunce.

- **Web: verze 800 (`web-stavba-verze-800`).** Nová verze robotu má označení 800 (autor). Na stránce Verze
  přibyla sekce a vznikla podrobná stránka [stavba-800.html](../web/pages/stavba-800.html): důvody,
  součástky, uspořádání, fotky ze stavby a díly z PETG s odkazy na modely (`3D/*.3mf`). Fotky z telefonu
  jsou oříznuté a bez metadat, sériové číslo VN100 rozmazané. Číslo 800 je podle Terminátora T-800 (autor).
- **3D model na webu.** Prohlížeč [prohlizec.js](../web/assets/model/prohlizec.js) je vlastní, WebGL 2 bez
  knihoven; data z 3MF vyrábí `tools/model3d.py`. Modely jsou exportované ve společných souřadnicích
  sestavy, takže se nic neskládalo ručně; trubky, kola a ostruha jsou jen naznačené.
- **Rozchod kol po přestavbě nesedí (`hw-rozchod-verze-800`).** Rozměry od autora neodpovídaly 0,41 m
  v `Profile`. `gyrokola` nad první jízdou venku dává kola/gyro 0,932 proti 1,03–1,06 na starém podvozku,
  tedy skutečný rozchod ~0,37 m. Autor pak změřil 0,38 m mezi středy kol a `Profile.Rozchod` je opravený;
  na robotu s ním ještě nejelo. Rozbory záznamů verze PI teď mají otáčení z kol o ~8 % vedle.

## 2026-12-29

- **Hotovo:** první jízdy složeného robotu venku (Hviezdoslavova, `records/AR800`), profil přepnutý na
  `OSM/Hviezdoslavova.osm` a `maxspeed=0.8`, nasazeno. FreeRun 6 min: mrkev z koridoru 52 %, z jedné
  hrany 19 %, podle kurzu 29 %; od požadované čáry p50 0,13 m, p90 0,77 m; bez uváznutí.
- **Hotovo v kódu, na robotu neběželo:** kalibrace magnetometru říká, co udělat (`mise-magcal-pokyny`):
  jedna konkrétní poloha, po zápisu se dál nesbírá, stojící robot nepřidává vzorky, tlačítko „začít
  znovu". Testy HAL, Runtime i Common prošly, stránka ověřená v simulaci jen na začátku kalibrace.
- **Kalibrace z dneška:** zapsané jen tvrdé železo. Od nejlepší elipsoidy z týchž dat se liší v kurzu
  o ~1,2–1,5°. Po zápisu `|B|` 0,483 G, v jízdě o 8 min později 0,539 G: vodorovná složka stejná
  (~0,23 G), svislá o ~50 mG silnější po celé trase, zbytkový střed vodorovně 14 mG (řádově ±3°).
  Nejspíš železo pod místem kalibrace, nerozlišeno od změny na robotu. Kurz proti GPS změřit nešel.
- **Otevřené:** GPS viděla nejvýš 4 družice (`hw-gps-slaba-po-prestavbe`, `deploy/gpsprobe.py`; autor
  ji přemístí dál od kamer).
- **GPS ruší kamery D435, změřeno na robotu střídáním:** kamery vypnuté 10–13 družic, běžící 0, po
  vypnutí se do ~10 s vrátily; šum v pásmu +10 dB u 1575 MHz. Autorův odhad byl správný.
  Hýbání anténou s běžícími kamerami šum srazilo ze ~180 nejlépe na 141–154 (bez kamer ~139), VN100
  vliv nemá. Nové místo antény zatím vybrané není.
- **Přední LED pásek změřen na robotu** (`deploy/ledtest.py`): 4. LED má mrtvou zelenou (proto červený
  blinkr), 2. mrtvou modrou. Program je v pořádku, LED vyměnit (`hw-led-predni-ctvrta`).

## 2026-12-28

- **Hotovo:** na webu návod k aplikaci CellLedger, anglicky [cellledger/index.html](../web/cellledger/index.html)
  (arbot.cz/cellledger/, odkaz na něj má výpis na Google Play) a česky
  [cellledger/navod.html](../web/cellledger/navod.html), se snímky z mobilu v `cellledger/img/` (adresa
  BMS na nich rozmazaná). Zveřejnění povolil autor jako u zásad; text a snímky se píší v repozitáři
  CellLedger, sem se kopírují. V menu pod Kontaktem (`tools/menu.cs`, skupiny).
- **Hotovo:** na webu stránka [cellledger/privacy.html](../web/cellledger/privacy.html) se zásadami
  ochrany soukromí aplikace CellLedger, které Google Play vyžaduje u každé aplikace; zveřejnění
  na arbot.cz povolil autor. Text se píše v repozitáři CellLedger, sem se kopíruje. V menu je
  stránka pod Kontaktem (`tools/menu.cs`, skupiny); `ukoly.cs` + `menu.cs` bez dalších změn.

## 2026-12-27

- **Protokol JBD anglicky a bez `BmsState` (`hw-bms-jbd-driver`).** Na pokyn autora: `JbdProtocol.cs`,
  testy protokolu a z nich vytažené `JbdTestData.cs` (pomocné funkce a zachycené rámce DP04S007) jsou
  anglicky, protože jejich kopii používá jiný projekt autora (výjimka v [CLAUDE.md](../CLAUDE.md),
  popis kopie v [plan-bms-jbd.md](plan-bms-jbd.md)). Rozbor 0x03 vrací `JbdBasicInfo` s ochranami jako
  surovými bity a na `BmsState` ho převádí `JbdBms`. Chyby jsou kód `JbdError` místo textu; české
  znění pro `Trace` skládá driver (`PopisChyby`) a je stejné jako dřív (rozhodnutí autora). Bajty
  i vektory beze změny; dva nové testy driveru hlídají převod všech polí a text ke každému kódu
  chyby. Ověřeno buildem a testy x64; chování se nemění, na zařízení netřeba.

## 2026-12-26

- **Vyhýbání srozumitelné pro lidi (`lp-vyhybani-citelne-pro-lidi`).** S autorem probrané, kdy má robot
  blikat a uhýbat. Rozhodnuto: přednostně doprava ([decisions.md](decisions.md)). Změřeno na záznamech:
  na Robotouru míjel překážky středem p50 0,61 m a objíždění začalo p50 1,2 m před nimi, stranu přitom
  změnil jen u 11 %. Dnešní blinkr podle povelu je ze tří čtvrtin zbytečný a předstih má 0,5 s; směr
  naplánované cesty dá 0,8 s. Měřeno jednorázovými skripty.
- **Plánovač objíždí přednostně vpravo (`avoidside=`, `avoiddist=`).** Popis v
  [occupancy-and-local-planning.md](occupancy-and-local-planning.md). Přehrání Robotouru (114 překážek) našlo dvě
  vady první verze: přesměrovávala i kolem věcí, kterým se cesta v zatáčce vyhne sama, a kvůli odstupu uměla
  přejít zprava vlevo. Po opravě je odstup plánu p50 0,50 → 0,71 m, strana se ale změnila jen u několika
  překážek, protože vpravo většinou nebylo místo. Všechny testy x64 prošly, runtime v simulaci jede.
  Na robotu neběželo a výpočet je u těchto plánů dražší.
- **Blinkry blikají dopředu (`blinkers=`, `TurnSignal`).** Strana objíždění z plánu, odbočka na trase, jinak
  směr dráhy; popis a čísla v [occupancy-and-local-planning.md](occupancy-and-local-planning.md). Odbočky mají
  předstih p50 5,7–7,7 s a zbytečná byla 1 ze 14. Přehrání našlo tři vady první verze: trasa u křižovatky
  začínala vedlejší cestou a zlom vyšel falešně, blinkr přeskakoval ze strany na stranu a před rohem začínal
  pozdě, protože robot roh řeže. Na robotu neběželo.
- **Další krok:** nasadit, ověřit strany blinkrů a objetí osoby; na Pi změřit čas plánu.
- **Zdroje k protokolu JBD (`hw-bms-jbd-driver`).** Do [plan-bms-jbd.md](plan-bms-jbd.md), sekce „Protokol
  JBD", přibyly odkazy na veřejné popisy protokolu. Do té doby tam stálo jen „z veřejné dokumentace" bez
  odkazu. Oficiální stránku JBD nemá, PDF se šíří jako kopie. Nadpis už neříká „ověřit ve fázi 4", protože
  0x03/0x04/0x05 jsou ověřené na DP04S007 přes BLE od 22. 12. Další krok: v esphome-jbd-bms najít, co
  znamená 9 B navíc v odpovědi 0x03.
- **Nové články a špatná kapacita v BMS (`hw-bms-kapacita`).** V robotu jsou podle autora čtyři EVE
  C40 3,2 V / 20 Ah (256 Wh), ne WINA 15 Ah, jak stálo v [hardware.md](hardware.md); opraveno. BMS
  přitom má nastavených 60 Ah, takže by robot nevaroval před vybitím (varuje podle procent z BMS).
  Kapacitu BMS sama nezjistí, technologii taky ne, obojí je nastavení od výrobce. Další krok:
  nastavit 20 Ah a jednou plně nabít.

## 2026-12-25

- **Robot je složený, nová montáž VN100 a kamer (`hw-vn100-vzhuru-nohama`, `hw-naklon-robotu-od-29-9`).**
  VN100 je vzhůru nohama. První zápis registru 26 (jednotková matice) byl špatně, protože tíž ve stání
  nerozliší, kolem které osy je senzor otočený; chytila to zkouška rukou, robot skloněný dopředu a kamery
  jako nezávislá míra. Ve flash je teď `diag(-1,-1,1)` a klopení sedí s kamerami (−9,56° proti 9,7–9,9° dolů).
  Kamery přeměřeny s ostruhou vzadu a zapsány do `Profile`: proti dřívějšku nosem dolů o 2,0–2,3° a o 3 cm
  níž. Autor uvádí 1,8–2,5° podle natočení ostruhy, pro jízdu vpřed spíš 1,8°. Otočen i převod kalibrace
  magnetometru (`MagCalResult.FluToSensor`). Testy x64 prošly (2084 / 205 / 178).
- **Nasazeno 1.0.358** (z necommitnutého stromu; předtím 1.0.283 z 11. 10.). Po startu hlásí data všech šest
  senzorů včetně BMS přes Bluetooth (připojení 6,2 s, 99 %, 13,3 V). Jedno ukončení staré služby
  skončilo výpisem paměti (`prov-sigsegv-pri-stop`). Záloha staré binárky na robotu:
  `~/arbot-headless-zaloha-1.0.283`.
- **Pohon jede obráceně (`hw-pohon-obraceny-smer`).** Při pokusu změřit yaw kamer proti stěně dostala
  jednotka povel couvat a kola jela dopředu do stěny; enkodéry hlásily couvání, takže pojistka skriptu
  „jede dopředu“ nezabrala a zvýšený proud (6,6 A) byl nesprávně vyložen jako tření ostruhy. Zastavil to
  autor stop tlačítkem. Yaw kamer nezměřen. Příčina: prohozené strany pohonu (ručně otočené levé kolo
  změnilo jen kanál 1). Opraveno v `SDC2160Ex` (`VAR 3` kladně = vpřed, levé kolo `−C1`, pravé `+C2`),
  zatáčení se nemění; testy směru přidané, nasazeno 1.0.358.25515. Opraven i popis `difSpeed`: kladný je
  doleva, komentář tvrdil opak. S koly ve vzduchu ověřeno přímým
  povelem jednotce (kladné `VAR 3`, 0,1 m/s, 2 s): obě kola dopředu, +198 / +198 mm. Pod runtime a po zemi
  zatím ne.
- **Yaw kamer změřen proti skříni (`vid-kalibrace-kamer-bias`).** Po opravě směru robot sám odcouval 55 cm
  (proud do 2,2 A). Úhel mezi kamerami je 56,0°, `Profile` má 58°; po odečtení natočení z gyra (1,26°
  doleva) vychází ±28°. Tabulka v [traversability-grid.md](traversability-grid.md). `Profile.CameraYaw` 29 → 28°,
  nasazeno 1.0.358.26006.
- **LED pásek: první LED o snímek pozdě (`hw-neopixel-armbian`).** Autor si všiml, že běžící světlo u první
  LED zhasne; z videa je vidět, že ukazuje předchozí snímek. Za data přidán nulový závěr 120 B
  (`TrailingZeroBytes`), aby reset dostala i ona. V kódu a otestováno, na robotu zatím neběželo.
- **Přední blinkry (`hw-neopixel-armbian`).** Krajních 5 LED předního pásku bliká na straně zatáčení ve
  stejném kroku jako zadní, uprostřed běží dál KnightRider. Pásek začíná vpravo. V kódu a otestováno.
- **Rozpracováno / další krok:** krátká jízda pod runtime, pak venku `mission=magcal` a z první
  jízdy `montaz`.
- **Nabíjecí konektor: dvoupólové panelové náhrady (`hw-nabijeci-konektor`).** Powerpole má
  jednopólová pouzdra a do panelu potřebuje sadu dílů (Powerpole Pak), proto se hledal konektor
  dvoupólový sám od sebe. Podle katalogových listů výrobců: Weipu SP17 2B (15 A, 2,5 mΩ, IP68,
  šroubení, 500 spojení) a Neutrik XLR NC3FD-L-1 + NC3MXX (16 A, do 5 mΩ, západka, IP40, přes
  1 000 spojení). speakON by proudově stačil, ale Neutrik ho jako napájecí konektor výslovně
  zakazuje; Deutsch DT nemá proud v listu panelové řady. Doporučeno Weipu, pokud je zásuvka venku,
  jinak XLR; tabulka v [hardware.md](hardware.md), „Napájení — trakční baterie“. Weipu SP17 2B
  v Praze ve skladu není (jen TME zásilkou); v GME Praha je KLS W21 2pól (30 A, 1 mΩ podle
  listu KLS), elektricky lepší a větší.

## 2026-12-23

- **Po zapnutí se rozpadla USB (`hw-usb-rozpad-23-12`).** Stránka po startu nehlásila kamery, GPS
  ani VN100 a motorová jednotka blikala jako při nouzovém zastavení. Podle `dmesg` se rozbočovač
  s VN100 a GPS přihlásil až po 6 min, za 22 s spadl a pak se vrátil; jednotka na portu 2
  rozbočovače Genesys dostávala „disabled by hub (EMI?)“ a „unable to enumerate“; obě D435
  zatuhly v nativním `QueryDevices` (minidumpy v `logs/`, nerozebrané). Restart služby vrátil kamery
  a GPS. VN100 nedal z převodníku ani bajt na žádné rychlosti ani na dotaz, tedy vada za
  převodníkem. Jednotka přímo v desce i na portu 1 rozbočovače jela. Autor upravil kabeláž a po
  startu ve 22:30 je online všech pět senzorů včetně VN100. Za jízdy neověřeno.
- **Softwarové nálezy z toho dne (registr, neopraveno):** `prov-uart-mrtvy-port-po-usb` — `Uart`
  po odpojení USB port nezavře (`IsOpen` zůstane `true`), takže služba čte ze smazaného uzlu až
  do restartu; `prov-motor-odpojeny-hlasi-ok` — fail-rámce jednotky drží na stránce „OK“ a čerstvé
  stáří, i když od ní nepřišel rámec; `prov-sigsegv-pri-stop` — pět z deseti ukončení služby
  skončilo SIGSEGV, dvakrát až po „Runtime zastaven … Konec.“, a výpis nezůstal, protože apport
  drží nepřečtený report z 29. 9. a další zahazuje. Hláška „skript starší než 2.2“ byla falešná
  (jednotka chyběla); opravené je to od 11. 10. (`e429a40`), nasazená binárka 1.0.283 je starší.
  Poznámka k ladění USB v [hardware.md](hardware.md), „Sériové porty na Orange Pi“.
- **Roborun+ k motorové jednotce přes síť, bez rozebírání robotu — ověřeno.** Port jednotky na Pi
  vystavený přes `socat` na TCP 4001 (služba `arbot` zastavená) a Roborun+ v režimu TCP přečetl typ,
  firmware i konfiguraci; provoz je holý proud bajtů jako po sériové lince. Skript se tak dá nahrát
  bez přepojování kabelu (samotné nahrání nezkoušené). Past: po záložce *Run* skript v jednotce stál
  (`!r 0`) a služba ho sama nespouští — před odpojením *Script → Run/Restart*. Postup v
  [hardware.md](hardware.md), „Sériové porty na Orange Pi“; služba po zkoušce zpět, všech pět
  senzorů OK.
- **Nabíjecí konektor 5,5/2,5 mm se hřeje (`hw-nabijeci-konektor`).** Při nabíjení přes něj teče
  přes 5 A. Náhrady podle katalogových listů výrobců (ne prodejců, ti uvádějí u XT60 cokoli
  od 20 do 60 A): Powerpole PP15/45 (0,6–0,9 mΩ, stříbřené kontakty 10 000 spojení), XT60E1-M
  (20 A, ale jen 100 spojení), GlobTek JACK-L-PANEL-8A(R) (8 A, zůstane zástrčka nabíječky,
  až 30 mΩ). Doporučen Powerpole; tabulka v [hardware.md](hardware.md), „Napájení — trakční baterie“.
- **Rozpracováno / další krok:** `hw-bms-jbd-driver` — nasadit novou binárku (BMS přes Bluetooth,
  přinese i opravu falešné hlášky) a ověřit ve službě; `hw-usb-rozpad-23-12` — ověřit USB za jízdy;
  `hw-nabijeci-konektor` — vybrat a osadit konektor.

## 2026-12-22

- **BMS DP04S007 poprvé k zařízení (`hw-bms-jbd-driver` fáze 4) — bez odpovědi a se zničeným
  převodníkem.** K dispozici je galvanicky oddělený převodník s čipem PL2303HXA: na Windows ho
  ovladač Prolific 3.9.6.0 odmítá („PHASED OUT SINCE 2012") a v Microsoft Update Catalog není žádný,
  který by ho bral; na Orange Pi ho jádro vzalo hned
  (`/dev/serial/by-id/usb-Prolific_Technology_Inc._USB-Serial_Controller-if00-port0`).
  Na čtecí dotazy 0x03/0x04/0x05 nepřišel ani bajt — oddělená strana převodníku potřebuje napájení
  (autor). Při napájení z pinu 4 na J3 se ukázalo, že tam **není 5 V z listu V1.5, ale 12,7 V**,
  a oddělená strana shořela. USB strana a Pi v pořádku (převodník dál enumeruje, `dmesg` bez
  přetížení); jestli nedostal zabrat vstup RXD v BMS, neověřeno. Rešerše ze 7. 10. („VCC je plus
  baterie") měla pravdu, 10. 12. se podle listu vyhodnotila jako neplatná. Opraveno v
  [hardware.md](hardware.md), obou plánech BMS a registru; poučení: napětí pinu změřit před
  připojením, i když ho list uvádí.
- **Hotovo:** [deploy/bmsprobe.py](../deploy/bmsprobe.py) — jen čtecí dotazy JBD a smyčka pro kontrolu
  převodníku. Dosavadní `stty … & timeout 1 xxd` z runbooku přes `ssh` bez `-t` zatuhl: port se
  stane řídicím terminálem relace a čtení z jiné skupiny procesů dostane SIGTTIN.
- **BMS přes Bluetooth LE z Orange Pi — funguje.** Pi 5 Ultra má vestavěný Bluetooth; BMS se hlásí
  jako „ARBot" se službou 0xFF00 a na čtecí dotazy odpovídá stejnými rámci jako po UART
  ([deploy/bmsprobe_ble.py](../deploy/bmsprobe_ble.py), D-Bus BlueZ bez cizích knihoven). Skutečné
  rámce 0x03/0x04 jsou teď testovací vektory v `JbdProtocolTests` a náš parser je bere beze změny;
  0x03 má 9 B navíc za teplotou, význam neověřený. 13,08 V, −0,47 A, 38 %, články 3,269–3,270 V,
  model „DP04S007L4S60A". Ověřeno testy HAL (BMS 26/26). Bluetooth po měření zase vypnutý.
- **Bluetooth proti Wi-Fi — změřeno, nevadí.** Bluetooth je na témž čipu jako Wi-Fi AP (kanál 6,
  2,4 GHz), spojení s BMS má interval 48,75 ms (`btmon`). [deploy/wifibttest.py](../deploy/wifibttest.py)
  s mobilem na AP střídal vypnuto / spojení s BMS (čtení 1×/s) / LE sken: stahování p50 69,8 / 68,6 /
  69,7 Mbit/s (fáze s vypnutým BT samy 68,3–71,7), ping p50 3,0 ms ve všech, jen při skenu delší
  chvost (max 55 ms). Odhad z téhož dne, že sken vezme Wi-Fi velkou část času, tím padl. BMS pod
  plnou zátěží Wi-Fi odpověděla na všech 102 dotazů. Neměřeno v davu telefonů na soutěži.
- **Driver BMS přes Bluetooth (rozhodnutí autora, UART zůstává jako záloha).** Bluetooth se tváří
  jako sériový port (`BleUart : IUart` nad `IBleLink`, na Pi `BlueZLink` přes D-Bus BlueZ), takže
  `JbdBms` zůstal beze změny; jen bez spojení na odpověď nečeká. Volba `bms=off|uart|ble` (na Pi
  výchozí `ble`) a `bmsble=` adresa. Samostatným programem na Pi proti skutečné BMS: od vypnutého
  adaptéru první měření za 3,7–5,1 s, po `bluetoothctl disconnect` obnova za 2,1–3,2 s, nedostupná
  BMS = sken do 10 s a pak pauza 5, 10, 20 … 60 s; adaptér po ukončení zase vypnutý. Dvě věci se
  našly až na zařízení: (a) každé připojení stálo 5 s navíc — úklid po skenu se volal synchronně
  z async kódu na vlákně, které D-Bus doručuje odpovědi, a zablokoval si vlastní odpověď
  (`dbus-monitor`); (b) první dotaz po obnovení spojení zůstal bez odpovědi, proto 0,3 s po
  přihlášení k notifikacím. Ověřeno testy (HAL 205, Common 2 084, Runtime 178), buildem x64 i
  OrangePI a ratchetem komentářů ([plan-bms-jbd.md](plan-bms-jbd.md), [decisions.md](decisions.md)).
- **Rozpracováno / další krok:** `hw-bms-jbd-driver` — nasadit a ověřit BMS přes Bluetooth ve
  službě `arbot` (stránka, záznam, restart služby, provoz s kamerami a GPS), porovnat s mobilem.
  Jestli přežil UART BMS, se pořád neví.

## 2026-12-10

- **BMS v robotu je JBD-DP04S007, 60 A, deska verze 2.1, ne objednaná SP04S020** (autor; list
  v repu je pro V1.5). Katalogový list a 3D model
  jsou v repu od 8. 11. (`22b09ce`), ale plány, registr i komentáře dál psaly SP04S020 a připojení
  přes RS485 — to podle listu **DP04S007 nemá** (jen UART bez galvanického oddělení a Bluetooth,
  9600 Bd 8N1). Zapsáno do [hardware.md](hardware.md) („Napájení — trakční baterie": parametry
  z listu a co z nich plyne pro zapojení), poznámka do [plan-bms-jbd.md](plan-bms-jbd.md)
  a opravený runbook fáze 4 v [plan-bms-jbd-kroky.md](plan-bms-jbd-kroky.md). V kódu jen popis
  parametru `UartBms` a komentáře (`Profile`, `JbdBms`, `JbdProtocol`). Protokol JBD je týž, driver se
  nemění. Ověřeno buildem (HAL x64), testy konfigurace a BMS (193) a `komentare.cs --diff`.
- **Konektor UART z listu:** J3, HY2.0-4P s aretací — 1 GND, 2 RXD, 3 TXD, 4 VDD 5 V (ne plus
  baterie, to platilo z rešerše SP04S020). Zem UART je podle výrobce **B−** a port „nepodporuje
  komunikaci s nabíječkou ani zátěží"; deska má zvlášť B− a C− (spíná v záporné větvi), Pi visí na
  C−. Moje dřívější úvaha o dvou zemích je tím doložená: **převodník USB–UART musí být galvanicky
  oddělený.** Tabulka konektorů a zapojení v [hardware.md](hardware.md).
- **Rozpracováno / další krok:** `hw-bms-jbd-driver` fáze 4 — oddělený převodník USB–UART (FTDI),
  kabel HY2.0-4P, piny ověřit podle potisku desky 2.1 a multimetrem proti B−, změřit úroveň TXD,
  vyzkoušet, jestli jde zároveň aplikace v mobilu.

## 2026-12-05

- **Detekce objektů: offline měřidlo `ARBot.Analyze objekty`** (`vid-detekce-objektu`). Autor se
  ptal na řeč na NPU (stačí mu Vosk, nic se nedělalo) a na rozpoznání značek a sledování objektů.
  Místo odhadu z geometrie vznikl rozbor skutečných snímků: YOLOX-S (COCO, Apache-2.0 — YOLOv8 je
  AGPL, autor zvolil YOLOX a model mimo git, [decisions.md](decisions.md)) v `ARBot.Common/Vision/Detection`
  (dekodér bez ONNX Runtime, takže testovatelný a použitelný i pro NPU), `ColorPixelTo3D.ColorRay`
  / `GroundPoint` pro vzdálenost za dosahem hloubky.
  - **Hotovo:** build x64, `ARBot.Common.Tests` 2 074 / 0 selhalo / 4 přeskočené, ratchet
    komentářů OK. Rozbor nad 10 jízdami Robotouru 2026 (7 125 snímků): lidé na 53–58 % snímků,
    do 15 m jen po pás, do 4 m po kolena; celý člověk až od ~17 m (pravá) / ~35 m (levá); lavičky,
    psi, kola ano; roboty COCO nezná (jeden se ozval jako `truck`, malé u země vůbec); **značka ani
    jednou**. Z průmětu na zem je bez vychýlení, ale p90 chyby 62–84 % a předpokládá rovnou zem.
    Výsledky: [object-detection.md](object-detection.md).
  - **Past:** obdélníky YOLOX končí 2–10 px **před** okrajem obrazu (regrese, ne ořez), takže
    „uříznutý“ s prahem 1 px vyšel u lidí jen ze 55–69 %; práh je 10 px. A „neuříznutý nahoře“ není
    „celý“ — jsou to lidé v podřepu, sedící a ruce obsluhy.
  - **Rozpracováno / další krok:** rozhodnutí autora, jestli detekce má běžet za jízdy, a kamera na
    značky (`vid-detekce-objektu`). Na zařízení nic neběželo.

## 2026-11-29

- **VN100 v laboratoři: senzor přímo na PC, ladění VPE na stole** (`hw-vn100-vpe-ladeni`,
  `hw-vn100-akcelerometr-7pct`). Autor připojil sundaný VN100 k PC (COM7) a otáčel jím; vznikl
  nástroj [tools/vnbench.cs](../tools/vnbench.cs) (`probe`, `log` s živým hlášením uložených poloh
  a hlídačem výpadku dat, `fit`, `tau`), který **nikdy nepošle `VNWNV` ani `VNRFS`** — vše jen v RAM.
  - **Hotovo:** registry z flash přečtené (35–40 tovární, 84 identita, 75 = výstup v5 ve flash).
    **+7 % `|a|` je bias akcelerometru −0,770 m/s² v ose z (79 mg), ne měřítko** (18 směrů, RMS
    0,463 → 0,005 m/s²); registr 25 v RAM ověřený (`|a|` 10,550 → 9,803 m/s²). `UncompAccel` ve FW 3.0
    registr 25 nese (jako `UncompMag` registr 23). `AhrsStatus` v klidu bez rušení i při `|a|` −7,8 %.
    Otáčení rukou vyvolá na stole chybu svislice VPE 10–41° v klidu. Skok náklonu jen pro akcelerometr
    VPE dotahuje ~0,18 °/s přes odhad biasu gyra (3° za 18 s, 10° za 50–58 s) a **registry 35 ani 38
    ani bias akcelerometru to v klidu nemění**. Detail: [imu-and-frames.md](imu-and-frames.md),
    „Laboratoř 29. 11. 2026“.
  - **Registr 40** (autor: „zkus registr 40“; mimo ICD 3.1, ale popsaný ve VN-100 User Manual rev 2.45
    pro FW 3.0, kap. 7.3.5, který autor dohledal v ARBot2): první páka, která rychlostí korekce hýbe —
    `VAngularWalk` 6 → t90 32 s (tovární 8: 50–58 s), 10 → 70 s; `BaseTuning` vyšel nemonotónně
    (2 i 6 rychlejší, 6 s překmitem) a **protokol A-B-A to potvrdil** — tovární bloky shodné, přenos
    stavu není; tovární nastavení je ze změřených nejpomalejší. Registr je zpět na tovární hodnotě.
  - **Zapsáno do flash (autor: „zapiš trvale“):** registr 25 (kalibrace akcelerometru) a 40
    (`VAngularWalk` 6) přes nový `vnbench flash` — kontrola celé RAM proti flash (`VNWNV` ukládá celou
    RAM), explicitní hodnoty, zpětné čtení; ověřeno vypnutím senzoru (`|a|` 9,795 m/s²). Po zapnutí
    ~1–2 min NotTracking (ustaluje se kurz), pak Excellent. `vnrestore.sh` je od teď vypisuje.
    Rozhodnutí: [decisions.md](decisions.md), 29. 11. 2026.
  - **Rozpracováno / další krok:** ověřit obojí na robotu proti dřívějším jízdám; teplota biasu akcelerometru
    do flash a teplotní závislost biasu akcelerometru (`hw-vn100-akcelerometr-7pct`). Na robotu nic
    z toho neběželo; v RAM senzoru zůstala kalibrace registru 25 (vypnutí ji vrátí).

- **Pojistka biasu kompasu v kódu** (`lok-bias-senzoru-jako-stav-ekf`,
  [plan-ekf-chyby-senzoru.md](plan-ekf-chyby-senzoru.md), „Vyhodnocení pro provoz“; na pokyn autora):
  - `ekfcompassalarmdrop=` (`FusionConfig.CompassBiasAlarmDrop`, výchozí true, bez
    `ekfcompassbias=true` nedělá nic): při alarmu biasu kompasu (nad 15° po 10 s) kurz z kompasu
    (VN yaw i kurz z pole) do fúze nejde, zpět až koncem alarmu (pod 10° po 30 s).
  - Rozhoduje `CompassBiasGuard` v mapperu nad stavem fúze v čase měření (nejvýš 1× za sekundu).
    Hlídač se přestěhoval z `ControlLoop` do mapperu: pojistku tak zopakuje i přehrání záznamu
    a tutéž epizodu nehlásí dva hlídače s jiným časováním. Přehrání bez klíče ji bere jako vypnutou,
    takže dřívější A/B nad starými záznamy se nemění; `kompasab` má variantu V1p.
  - Stránka náhledu: bias kompasu a σ v tabulce, při alarmu řádek v hlavičce (s pojistkou oranžově,
    bez ní červeně), počet nepuštěných kurzů.
  - Přehrání (`kompasab`, 11 jízd, p90 kurzu proti posunu GPS): 23. 9. 13,83 → 5,27° a 29,79 →
    16,85°, 16. 9. 8,08 → 5,85°; 29. 9. a 1. 10. s alarmem −0,06 / −0,08°; pět zdravých jízd
    totožných s V1. 17. 9. (kompas nefunkční od začátku) nezachrání.
  - **Oprava mimochodem:** přehrání záznamu nečetlo `gpsposstdmoving=` (od 26. 11.), takže jízda
    s ním by se přehrála bez něj; `BuildFusionConfig` ho teď bere.
  - Testy Common 2060, Runtime 178, HAL 189; ratchet komentářů OK (x64 i OrangePI). Na zařízení
    neběželo.

## 2026-11-27

- **Výměna napájení z 22. 11. upřesněná: podle autora měnič 5 V, Pololu D24V90F5 → D42V110F5** (`hw-d435-primo-do-desky-reset`,
  `hw-d435-vypadky-za-provozu`). Autor: místo Pololu D24V90F5 (5 V, 9 A) je v robotu D42V110F5
  (5 V, 11 A). Do té doby v repu stálo jen „měnič 9 A z 12 V“ a „vyměněný zdroj“.
  - Parametry obou z webu výrobce jsou v [hardware.md](hardware.md), nová sekce „Napájení
    elektroniky — měnič 5 V“ (rešerše a druhé nezávislé čtení proti pololu.com). Při 12 V vstupu
    dá podle grafu výrobce D24V90F5 bez chladiče trvale ~8 A, D42V110F5 ~15,5 A; úbytek ~1,4 proti
    ~0,3 V při 9–10 A; ~470 kHz proti ~800 kHz se dvěma fázemi. Odezvu na skok zátěže neuvádí ani
    jeden, takže z katalogu neplyne, čím by resety dělal původní měnič, a zapsané to není.
  - **Opravený závěr z 11. 10.:** „příčinou je napájecí cesta *před měničem*“ (doplněno 12. 10.,
    `5a3a706`) z běhu na jiném zdroji neplynul (co ten zdroj byl, zapsané nebylo). Opraveno
    v hardware.md, registru a `OrangePi5Ultra/POSTUP.md`; u běhu 22. 11. je místo „zdroje“ měnič,
    kontrolní běh s hubem má jet na D42V110F5.
  - **Doplnil autor:** „jiný zdroj“ 11. 10. večer byl **originální USB-C zdroj k Orange Pi**, tedy
    mimo měnič; měnič se vyměnil 22. 11. asi půl hodiny před 3h během; kamery jsou od té doby
    v robotu přímo v desce. Tím se závěr z 11. 10. **obrací**: podezřelá je větev přes D24V90F5
    (měnič, nebo jeho přívod do desky), ne cesta před ním.
  - **Doplnil autor podruhé:** D24V90F5 vadný nebyl, jen jeho vlastnosti neodpovídaly požadavkům;
    22. 11. jel měnič ze 4 článků LiFePO4, tedy z baterie jako při resetech 11. 10.; nový měnič
    dává 4,98 V. Kroky registru k tomu, co se vyměnilo a proč, jsou tím uzavřené; která vlastnost
    D24V90F5 nestačila, zapsané není. Otevřená zůstává jízda na baterii
    (`hw-d435-primo-do-desky-reset`).

## 2026-11-26

- **Větší důvěra v GPS za jízdy: levný krok v kódu a přehraný v přesné podobě**
  (`lok-gps-vyssi-duvera-za-jizdy`, [plan-ekf-faze3-gps.md](plan-ekf-faze3-gps.md), sekce „Přesná
  podoba v kódu“):
  - **V kódu:** `gpsposstdmoving=` (`FusionConfig.GpsPosStdMoving`, výchozí 0 = vypnuto, proud měření
    beze změny). Robot „jede“, když se točí kola (čerstvý vzorek do 0,5 s, kola nestojí 0,5 s) nebo
    GPS hlásí rychlost ≥ 0,3 m/s. Gyro se proti § 5 specifikace nepta: otáčení na místě polohu nemění.
    Ve stání a bez kol platí `gpsposstd`. Stránka náhledu ukáže i σ za jízdy. Testy `GpsPosStdMovingTests`.
  - **Přehrání** (`gpsduvera --var=…`, 20 jízd; nová měřítka: skok po rozjezdu proti odometrické
    póze, kamera − mapa s filtrem kurzu a zvlášť jedna hrana, podíl nad 2 m od osy, stání po
    inicializaci, epizody hlídače rozchodu):
    - G10m dá bez koridoru od osy p50 −0,35 m, p90 −0,97 m (16–17 : 3), s koridorem p90 −0,21 m.
    - Ve stání je jako dnes (+0,005 m), G10 tam byl o 0,12 m horší.
    - Cena: skok po rozjezdu +0,03 m, Kolo 4 (GPS 7 m od cesty) 0,39 m. G5m je moc (Kolo 4 0,92 m
      proti koridoru, skok 1,1 m).
    - Bias kompasu se s G10m sčítá. Inicializace × DOP nemá účinek, parametr nevznikl.
    - Hlídač rozchodu hlásí 5 epizod místo 9 a z dat nejde rozlišit, kolik z toho je oslepnutí.
  - **Past v měřidle:** první verze skoku po rozjezdu brala prostý rozdíl póza − odometrie a vyšla
    3–28 m u všech variant. Odometrická póza má vlastní pootočený počátek, takže se její posun musí
    otočit o rozdíl kurzů.
  - Bez hold-outu (varianta i měření nad týmiž jízdami), přehrání starých záznamů, na zařízení
    neběželo. `gpsposstdmoving=10` do profilu je rozhodnutí autora.
  - Testy Common 2053, Runtime 177; ratchet komentářů OK.

## 2026-11-25

- **Fáze 3 plánu chyb senzorů (chyba GPS polohy jako stav EKF): specifikace a měření A0**
  (`lok-bias-senzoru-jako-stav-ekf`, `lok-gps-casova-korelace`,
  [plan-ekf-faze3-gps.md](plan-ekf-faze3-gps.md)). Specifikace vznikla panelem: čtyři návrhy, dvě
  oponentury a syntéza. Původní čísla plánu nesedí: σ 3–4 m je naměřená už při PDOP ~3,7 a model
  3,5 m / 40 s předpovídá změnu chyby 2,3 m za 10 s proti naměřeným ≤ 0,2–0,6 m. Návrh kotví
  dlouhodobou autoritu GPS na dnešní `gpsposstd=30`, takže zisk je jen v pásmu 10–100 s
  a čeká se malý. V kódu fúze nic.
  - **A0:** do `ARBot.Analyze gps` přibyl blok **A1c**: stání bez skoků pózy, dráha, výchylka
    a putování za 60 s. Původní A1 započítal do dráhy i inicializaci, Kolo 4 tak vyšlo 65 m/min.
    S `gpsposstd=30` GPS stojícího robota netahá, putování je 0,02–0,09 m za minutu (4 záznamy
    18.–19. 9.). Výjimkou je usazování po inicializaci: v Kole 4 1,9 m za 2,5 min.
  - **Rozhodnutí autora:** fáze 3 se odkládá a jde se na fázi 4 (měřítko odometrie). Ze specifikace
    se bere jen hlídač rozchodu GPS s pózou bez nového stavu ([decisions.md](decisions.md),
    25. 11. 2026).
- **Hlídač rozchodu GPS s pózou** (`lok-gps-rozchod-s-pozou`, [ekf-fusion.md](ekf-fusion.md)).
  `GpsDivergenceMonitor` páruje fixy, které by vzala fúze, s pózou v čase fixu a hlídá medián
  rozdílu za 30 s. Nad 10 m aspoň 30 s jde hláška do Trace a oranžový řádek na stránku náhledu,
  fúze se nemění. Medián, ne průměr: brána hlídá jen druh fixu, družice a DOP, takže jednotlivý
  úlet polohy projde.
  - **Prahy z přehrání** (`ARBot.Analyze gpsrozchod`, 33 záznamů s mapou, zaznamenané pózy):
    při 10 m 14 epizod, u 13 je příčina v repu doložená (porucha kurzu 23. 9., rozbitý kompas
    17. 9., obvod kola a razítka 25. 9., nejednoznačné přiřazení 29. 9., razítka 1. 10., špatná GPS
    19. 9. a 27. 9.). Záznamy bez epizody mají medián nejvýš 10,1 m, rezerva je tedy malá.
  - **Vnesený skok fixů o 24 m** (souběžná ulice, tři jízdy, dva směry): alarm vždy za 45 s.
    Postupný odjezd pózy přehrání bez nové fúze nezměří.
  - **Adversariální revize** (tři recenzenti, ke každému nálezu oponent): 12 potvrzených nálezů.
    V kódu: mezera ve fixech se počítala do „drží 30 s“ (test bez opravy padá na falešném alarmu),
    běžící alarm při výpadku GPS ze stránky tiše zmizel a skok pózy se po mezeře ve stavech fúze
    nekontroloval. Zbytek byly nepřesnosti v příčinách epizod. Přehrání s opraveným kódem dalo
    na všech záznamech totéž.
  - Ověřeno testy (17 nových; Common 2010, Runtime 175, HAL 184) a přehráním. Na zařízení
    neběželo.
- **Fáze 4 plánu chyb senzorů (měřítko odometrie): rozbor, stav teď nezavádět**
  (`lok-bias-senzoru-jako-stav-ekf`, [plan-ekf-chyby-senzoru.md](plan-ekf-chyby-senzoru.md)).
  Tři měření nad záznamy 10. 9.–1. 10. (`k_v` proti GPS, `k_ω` proti gyru, dopad do pózy), syntéza
  a dvě oponentury. Verdikt „jen kalibrace“ oponentury nezměnily, opravily ale část zdůvodnění.
  - `k_v` je na Modřanech konstanta: kola / tětiva GPS p50 0,999 (0,997–1,001). Činitel 0,923
    je odvozený z jedné z těch jízd, nezávislé jízdy po opravě dávají zbytek ~−0,2 %. Zatížení,
    povrch a jiná místa změřené nejsou.
  - Fúze dnes vidí hlavně vadu razítek (+1,9 %), oprava je v driveru a na robotu nejela. A/B stavu
    nad dnešními záznamy by ovládla právě ona, proto rozhodnout až po první jízdě s časem jednotky.
  - `k_ω` kinematicky ~1,00 (0,995 a 1,001). Těch „3–7 % víc otočení v zatáčkách“ z dokumentace
    jsou razítka v integrálu drženém dopředu a do 26. 9. starý obvod. Opraveno v `ekf-fusion.md`,
    v plánu, v registru a ve výpisu `gyrokola`.
  - **Rozhodnutí autora:** pokračovat fází 5; stav měřítka se teď nezavádí, hlídač měřítka kol se
    nedělá.
- **Fáze 5 plánu chyb senzorů (náklony): specifikace a měření A0**
  (`lok-ekf-pitch-roll-stav`, [plan-ekf-faze5-naklony.md](plan-ekf-faze5-naklony.md)). Panel čtyř
  návrhů, dvě oponentury a syntéza; prototypové skripty v `doc/skripty/faze5/`.
  - **Náklon dnes nikdo nečte** (`ControlLoop` ho doplní do `RobotState`, `RobotStateMsg` ho nenese
    a dál ho nic nepoužívá). Doslovná fáze 5 by tedy nic nezměnila a náklon z VPE by zdědil její chybu
    svislice 6–48°. Specifikace doporučuje **5a**: kurz z magnetometru s vlastní svislicí místo VN
    yaw (za parametrem, s `b_c`) a hlídač svislice VPE; **5b** (náklony ve stavu) jen podmíněně.
  - **A0** (`ARBot.Analyze svislice`, nový; `ekfbench`, nový): nad dev sadou extrém 23. 9. p90
    108° → 5°, zdravé jízdy o 0,3–0,6° horší než VN, 14. 9. (železo kabelů) pevná brána |B| zavřená
    celou jízdu, hlídač bez falešného poplachu. Konvence svislice VPE a znaménko roll ověřené na
    náklonech ±30° (10. 9.). Klopení za jízdy p99 2,1–3,1° (ve 3 m 0,11–0,16 m), EKF při rozměru
    13 ×3,1 proti 5.
  - **A0 našlo vadu ve specifikaci:** brána korekce porovnávala průměr zrychlení za okno s mediánem
    okamžitých |f|, které vibrace za jízdy nafouknou o ~2 %. Korekce pak platila za jízdy v 11 % oken
    a filtr ujel o 5–7° i na zdravé jízdě 18. 9.; po opravě tam v 75 % (na celé dev sadě 42–77 % oken,
    opraveno po revizi). Navržené zesílení je Kp 1,0 / Ki 0,01
    místo 0,1 / 0,002.
  - Test sada se neotevřela (předregistrace); výjimky jsou zapsané ve specifikaci (§ 2.6).
  - **Rozhodnutí autora:** 5b (náklony do EKF z vlastního gyra a akcelerometru, z nich kurz
    z magnetometru) a příprava ladění VPE ([decisions.md](decisions.md), 25. 11. 2026). Doslovné
    „náklony z VN100“ by převzalo chybu VPE; náklon v EKF autor chce i kvůli budoucímu reflexu proti
    překlopení.
- **Fáze 5b v kódu** (`lok-ekf-pitch-roll-stav`, `lok-kurz-z-pole-vlastni-svislice`, výchozí vypnuto):
  - stav `[p, r, ω_x, ω_y, b_x, b_y]` (`ekftilt=`), gyro x/y/z jedním měřením, směr tíže
    z akcelerometru (`IMU/tilt`), implicitní kurz z pole (`imuheadingsrc=field`), brány pole,
    `RobotStateMsg` verze 4 s náklonem a jeho původem, `ControlLoop` s náklonem z fúze;
  - hlídač svislice VPE (`vpewatch=`), řádek na stránce náhledu;
  - příprava ladění VPE: `vnvelaid=` (rychlost z kol do registru 50), `vnregs=` (snímek registrů do
    záznamu), `vnout=v6` (`VpeStatus` a `UncompAccel`, `IMUState` verze 6), zámek zápisu v driveru
    a registr 50 na nulu před `VNWNV`;
  - jedno mapování klíčů pro runtime i přehrávání (`TiltParams`).
  - **A/B nad dev sadou** (`ARBot.Analyze naklonab`): extrém 23. 9. kurz fúze p90 74 → 12,8°
    (bez GPS kurzu 75,5 → 22,3°), zdravé jízdy ±0,2°, samotný náklon ve stavu kurz nemění.
  - Ověřeno testy (Common 2031, Runtime 177, HAL 186), build x64 i OrangePI. Na zařízení neběželo.
- **Revize 5b před test sadou** (adversariální, 21 nálezů, 19 potvrzených, všechny opravené;
  [plan-ekf-faze5-naklony.md](plan-ekf-faze5-naklony.md) § 2.8):
  - kurz z pole zaostával v zatáčce o ω·W/2 (průměr pole dává kurz ve středu okna) — teď se přičítá
    natočení z gyra; kinematika náklonu v tělesovém tvaru (falešná singularita v roll ±90°); NaN
    v oknech; brána směru tíže (konvence `VirtualImu` dávala zrcadlový kurz); důvod nevydání kurzu
    z pole do Trace; blokace při `mission=magcal` (pevná brána ji nezaručovala); `IMU/gyroxy`;
    registr 50 na nulu při startu driveru a vždy před `VNWNV`; zámek čtení registrů; registr 75 hex;
  - opravené dokumentace: τ 5b je ~0,36 s, ne ~1 s (řídí ji CWNA, ne náhodná procházka; na kurz vliv
    nemá), zdůvodnění Kp 1, čísla v § 2.6;
  - **poučení z měřidla:** korekce zpoždění kurz z pole proti Doppler kurzu zhoršila — reference je
    vyhlazený a zpožděný kurz nad zemí (s posunem až 0,6 s se zlepšuje i VN yaw), takže N1 trestá
    každý okamžitý kurz. Ve fúzi opravy posunuly kurz o ±0,2°.
- **Test sada fáze 5 jednou** (§ 12.9): **(b) nesplněno → „neutrální“, nezapínat.** Na senzoru kurz
  z pole hrubé chyby VN odstraní (p90 77,6 → 6,7°, 20,6 → 6,1°, 19,6 → 7,5°), ale `143515` a `144638`
  kritérium nesplní a ve fúzi většinu zisku přinese už bias kompasu (V1); F+bc proti V1 o ≥ 20 % jen
  na 1 ze 4 epizod. Nesplněno i (g) (dostupnost 78 %, mezery až 36 s) a zčásti (i) (poplach za
  129 s). 5b je od 5a k nerozeznání. ⚠️ Negativní kontrola bez GPS kurzu: s kurzem z pole a zavřenou
  pevnou branou fúze kurz ztratí (p90 179°) — kdyby se zapínal, potřebuje zálohu.
- **Medián kurzu (způsob ARBot2) proti EKF** (`ARBot.Analyze kurzmedian`, 20 jízd, na dotaz autora;
  [ekf-fusion.md](ekf-fusion.md)), po něm na pokyn autora i **EKF s biasem kompasu (V1)**:
  - **První závěr „s GPS je medián přesnější (16 z 20)“ byl artefakt reference** — adversariální
    kontrola (tři agenti: přepočet statistiky, metodika, ověření V1) ukázala, že směr posunu GPS na
    přímých úsecích nadržuje mediánu (bere GPS kurz z téhož fixu, Disp nevidí kývání těla). Do
    `kurzmedian` přibyly férovější reference (Disp + kývání, kurz z koridoru, celá jízda přemostěná
    gyrem) a řádek kvality; souhrn `doc/skripty/kurzmedian/souhrn.py` (exaktní testy po jízdách).
    Čísla z C# se s nezávislým výpočtem agentů shodují.
  - **Výsledek:** na zdravých jízdách remíza (V1 s menším biasem, 9 z 10), na špatném kompasu V1
    lépe (přes celou jízdu p90 o 6,5°, kde medián nemá GPS kurz o 17°), plynulost EKF na všech 19
    jízdách. **EKF s biasem kompasu tedy přesnost mediánu dorovná a plynulost si nechá.**
  - ⚠️ V1 selže jen při nefunkčním kompasu (17. 9. `b_c` ujede na −147°). Původně tu stálo i 23. 9.
    (V1 od V0 přes 15° po 44–67 % jízdy) — večerní rozbor ukázal, že tam je vedle V0, ne V1.
- **Vyhodnocení biasů pro provoz** (na dotaz autora; [plan-ekf-chyby-senzoru.md](plan-ekf-chyby-senzoru.md),
  „Vyhodnocení pro provoz“): `kurzmedian` rozšířený o V2 (bias gyra + klid) a V3 (oba biasy) a čtyři
  nezávislé rozbory (důkazy, selhání, dopad na řízení, bias gyra).
  - **Bias gyra nezapínat:** neutrální na 19 jízdách; bias kompenzovaného gyra jede se změnou teploty
    (VPE nestíhá drift syrového gyra), mění se o stovky °/h za minuty a ke kurzu by stejně přidal jen
    ~0,2°, protože kurz drží kompas po 1 Hz.
  - **Bias kompasu ano, zkušební jízdou a s pojistkou:** lepší všude, kde je kompas vedle, i proti
    referenci nezávislé na fúzi; grid a regulátor se ho nedotknou; bez koridoru chyba pózy na špatném
    kompasu 2–8× menší. Pojistka „při alarmu nebrat kompas“ v emulaci srazí 23. 9. p90 z 31 na 9°.
    Před zapnutím: pojistka v kódu, `b_c` na stránce náhledu, jízda vzad, výkon na Pi, jízda po
    přestavbě dílů z PLA.
  - Fáze 3 a 4 nemají co zapnout, fáze 5 zůstává vypnutá.
- **Větší důvěra v GPS polohu** (na dotaz autora; `ARBot.Analyze gpsduvera`, souhrn
  `doc/skripty/gpsduvera/souhrn.py`, adversariální ověření čtyřmi agenty;
  [plan-ekf-faze3-gps.md](plan-ekf-faze3-gps.md), sekce „Protifakt“, téma `lok-gps-vyssi-duvera-za-jizdy`):
  - `gpsposstd` 10 zlepší polohu tam, kde chybí koridor (od osy sítě p50 −0,29 m, p90 −0,90 m, 16 : 3),
    až po ~2 minutách jízdy; s koridorem nic nemění. 3 je moc (Kolo 4: přetáhne pózu proti koridoru
    o 3–5 m), hlídač rozchodu s ním oslepne a podélně koridor nechrání.
  - GPS ve stání nebrat přesune cenu do skoku po rozjezdu; lepší je ve stání vrátit σ 30.
  - Stav chyby GPS (fáze 3) tenhle zisk z definice nedá (je to zisk z vyšší dlouhodobé autority GPS),
    zůstává odložená. Návrh levného kroku (10 za jízdy, 30 ve stání, inicializace se σ × DOP, hlídač
    s referencí z koridoru) v kódu není.
  - Testy Common 2043, HAL 189, Runtime 177; build x64 i OrangePI; ratchet komentářů OK. Na zařízení
    neběželo.

## 2026-11-24

- **Chyby senzorů jako stavy EKF: plán a fáze 0 a 1** (`lok-bias-senzoru-jako-stav-ekf`,
  [plan-ekf-chyby-senzoru.md](plan-ekf-chyby-senzoru.md)). Autor rozšířil záběr z VN100 na všechny
  senzory ve fúzi (gyro, kompas, GPS, odometrie) a rozhodl: po fázích, každý stav za parametrem
  a vypnutý do A/B, náklony jako poslední fáze ([decisions.md](decisions.md), 24. 11. 2026).
  - **Fáze 0, infrastruktura:**
    - `StateLayout`: chybové stavy za jádrem `[X, Y, θ, v, ω]`, jádro beze změny indexů;
    - měření posunuté o bias (`ScalarStateMeasurement.biasIndex`);
    - `RobotState.SensorErrors` a `RobotStateMsg` verze 3;
    - sloupce telemetrie `bias gyra [°/h]`;
    - A/B měřidlo `ARBot.Analyze chybyab`: kurz proti směru posunu GPS, kurz bez absolutních
      referencí od poloviny jízdy a bias proti gyru v oknech klidu. Sdílené body měření kurzu
      jsou vytažené do `HeadingPoints` (i pro `compassab`).
  - **Fáze 1, bias gyra a detekce klidu** (`ekfgyrobias=`, `ekfstill=`, obojí výchozí `false`).
    Testy našly dvě pasti:
    - klid jen v časech kol bias nenaučí, protože nejistota `ω` mezi měřeními naroste na
      ~0,14 rad/s; `Odo/still` proto jde i v čase každého vzorku gyra;
    - na začátku otáčení rukou by čtení gyra spadlo do biasu, proto má gyro v klidu tvrdou bránu
      (skok biasu 2,4 → 0,35·10⁻³ rad/s). Během otáčení bias dál táhnou kola
      (`lok-fuze-rucni-otoceni`).
  - **A/B nad pěti jízdami 18. 9.–1. 10.:** nezapínat.
    - Bias kompenzovaného gyra v klidu po startu je jiný než za jízdy (29. 9. −260 proti ~−14 °/h),
      VPE si ho přepočítává.
    - Kurz bez referencí: samotný bias třikrát lepší, dvakrát horší (1. 10. 1,59 → −0,09 °/min);
      s klidem dvakrát lepší, jednou horší (29. 9. 0,24 → 2,14 °/min), dvakrát stejný. Na běžném
      kurzu ≤ 0,45°.
    - Odhad biasu má poctivou σ (odchylka RMS ~0,8 σ), ale za jízdy jen 70–110 °/h.
    - Syrové gyro s náhodnou procházkou biasu je horší (teplota).
  - Ověřeno: testy (`SensorErrorStateTests`, celé sady pod x64) a přehráním záznamů. Výchozí
    konfigurace přehraje jízdu do 0,000° (p90) proti záznamu. Na robotu neběželo.
  - **Další krok rozhodne autor:** teplotní model syrového gyra (fáze 1b), nebo rovnou bias kompasu
    (fáze 2).
- **Fáze 2: bias kompasu jako stav EKF** (`ekfcompassbias=`, výchozí `false`; autor zvolil fázi 2
  před 1b). Plán: [plan-ekf-chyby-senzoru.md](plan-ekf-chyby-senzoru.md), fáze 2.
  - **Postup:**
    - návrh panelem: čtyři nezávislé návrhy (minimální, teorie odhadu, poruchové režimy,
      validace), dvě oponentury a syntéza;
    - implementace;
    - adversariální revize celého necommitnutého diffu (fáze 0–2): 4 oblasti, 4 skeptici,
      potvrzeno 16 vad, vše opraveno.
  - **Model:** `IMU/heading` měří `θ + b_c`. `b_c` je Gauss–Markov 4° / 600 s a ve stání se
    nepredikuje (bez zmrazení by pohltil drift gyra). Žádná nová brána ani ořez. Alarm
    `CompassBiasAlarm` hlásí nad 15° po 10 s do `Trace`, telemetrie má sloupce „bias kompasu“.
  - **A/B** (`ARBot.Analyze kompasab`, 12 jízd 18. 9.–1. 10.):
    - kde je kompas vedle, |p50| −1,2 až −2,8° (29. 9. `151634` 4,21 → 1,38°, 23. 9. `143515`
      1,84 → 0,01°), extrém 23. 9. `144934` p90 39 → 14°;
    - zdravé jízdy ±0,3°;
    - hold-out na jízdách s biasem 0,3–0,7× V0;
    - alarm jen na dvou poruchových jízdách;
    - τ i σ necitlivé, Soft brána nic, σ GPS kurzu ×2,5 horší.
    - ⚠️ Bez koridoru jedna regrese (27. 9. `172546` +1,44°) a hold-out zdravých jízd o 0,2–1,2°
      horší. **Podmíněně přijatelné, zapnutí rozhodne autor.**
  - **Revize našla i vady fáze 1:**
    - NaN z gyra natrvalo vypnul detekci klidu;
    - po výpadku kol se klid obnovil bez odpočtu;
    - `gyrokola` při posunu gyra zahodil index biasu (nově `ScalarStateMeasurement.WithValue`);
    - měřidlo `sd(z)` párovalo odhad s empirií z jiných okamžiků. Do opravy hlásilo „filtr je
      přehnaně jistý“ (až 3,1), po ní je 0,64–1,60.
  - **Nový nález:** `lok-gps-kurz-jizda-vzad` (rychlost z u-bloxu je bez znaménka, couvání by
    poslalo kurz o 180° vedle).
  - Ověřeno: testy (`CompassBiasStateTests`, `SensorErrorStateTests`, celé sady pod x64 1986 /
    184 / 175), build UI x64 a Headless OrangePI. Na robotu neběželo.
  - **Rozhodnutí autora k otevřeným otázkám:**
    - **zkušební jízda** s `ekfcompassbias=true` čeká, robot teď není funkční;
    - **O3:** kurz ze `start=` se zapnutým biasem nechat na kompasu. Runtime vloží jen polohu, do
      biasu pak jde ~0,5 % rozporu místo ~33 % (kurz z hrany nesouvisí s tím, kam robot míří,
      a může být o 180° vedle, to by bylo ~59° falešného biasu). Nový test, ověřeno během
      v simulaci;
    - **O4** (Schmidt pro koridor) chtěl autor vysvětlit. Rozbor: svůj účel nesplní, protože
      informace koridoru projde do biasu přes inovaci kompasu (statický model: chyba mapy v biasu
      1,77 → 1,58°; nezávislá kontrola čísla potvrdila). Silnější páka by byla chyba azimutu
      mapy jako stav. Návrh Schmidt nedělat a nejdřív změřit M8; rozhodne autor.
  - **M8 změřeno** (`kompasab --jenm8`, souhrn `m8souhrn`, 10 jízd se současným profilem
    koridoru).
    - **Postup:**
      - návrh měřidla prošel kritikou a byl přestavěn: přenos se měří se známou odpovědí, ne
        rozdílem V1 − V2, a velikost chyby bez GPS;
      - kód prošel revizí; vnesená chyba původně šla jen do kurzu a kontrola nebyla srovnatelná
        s přechody, obojí opraveno před měřením;
      - závěry prošly oponenturou; čísla seděla, šest ze sedmi tvrzení se zúžilo a tvrzení
        o souvislosti společného posunu s deformací držáků kamer bylo špatně.
    - **Výsledky:**
      - dokud koridor měří, nese kurz ~0,8 chyby mapy už bez biasu a `b_c` přidá +0,07;
      - `b_c` pojme ~0,4 chyby mapy a ~0,2 chyby typu natočení kamery;
      - škoda je v mezerách bez koridoru (p50 ~0,27 chyby) a po delším stání (0,11–0,86; tam kompas
        dál převádí kurz z koridoru do biasu);
      - chyba mezi úseky je jen horní mez ~0,3° (hlavní cesta v Modřanech) až 0,6–0,8° dohromady;
      - společný posun proti GPS je −0,6 až +3,3° na jízdu, příčina neznámá;
      - test skoku biasu na přechodu nemá sílu.
    - **Závěr pro O4:** Schmidt ani stav pro chybu mapy se nevyplatí. Větší možná škoda je
      společný posun; nejdřív zjistit jeho příčinu (yaw kamer). Rozhodne autor.
  - **Rozklad společného posunu kurzu koridoru na kameru a mapu** (`rozkladkoridoru`,
    `rozkladsouhrn`, 12 jízd; autor chtěl zkusit).
    - **Metoda:**
      - chyba směru hrany se měří bez GPS a bez mapy z `dd/ds = sin φ`;
      - chyba mapy z GPS tětivy průjezdu a odstupu hran, bez směru z kamery.
    - **Jak vznikla:**
      - kritika návrhu našla čtyři věci: páku zakřivení, závislost levé hrany na vzdálenosti, kontroly,
        které jsou algebraickými identitami, a míchání kamer;
      - oponentura výsledků našla přecenění páky (střed úsečky místo účinných ~3 m) a pád na jízdě
        bez pravé hrany. Obojí opraveno.
    - **Výsledky:**
      - na 1. 10. je posun +1,8° chyba směru hran, ne mapa;
      - mapa v Modřanech je nulová v mezích ~0,5°;
      - levá hrana má chybu −1,2 °/m vzdálenosti (není to natočení; kandidát
        `vid-leva-kamera-hlavni-bod`);
      - od 29. 9. jsou směry hran při stejné vzdálenosti níž (vpravo o 0,3–0,7°, vlevo o 1–2°;
        příčina otevřená, sklopení držáků to vysvětlit nemůže);
      - Kolo4 nejsou kamery.
    - Test se známou odpovědí ověřuje jen aritmetiku; co by otevřené body rozhodlo, je v
      `map-correlation-localization.md`.
  - **Oprava projekce levé kamery přehráním** (`rozkladkoridoru --snimky`; autor chtěl zkusit).
    Body hran se přepočítaly ze snímků; varianta „jak jelo“ zopakovala body robota bez jediné
    neshody na 12 jízdách.
    - **Oprava je správná:** hlavní bod barvy i hloubky `W−1−PP` a extrinsiky `S·M·S`. Ověřeno
      syntetickým snímkem přes skutečný `ColorPixelTo3D` (přímka do 0,14°, dnes o 1–5,6° vedle) a
      registrací barvy na hloubku na skutečných snímcích (dnes 23–28 px vedle, s opravou 3–6 px,
      pravá kamera 0–4 px).
    - **Hypotéza vyvrácená:** závislost chyby směru levé hrany na vzdálenosti oprava neodstraní,
      prohloubí ji (−1,33 → −1,78 °/m, párově −0,55, 90% CI −1,23 až −0,13). Vada sama přidává
      kladnou.
    - Zbývající kandidáti jsou chyba hloubky s dosahem, kalibrace levé jednotky a proložení na
      vzdálené hraně.
    - Oprava je potřebná kvůli registraci barvy s hloubkou a musí se spojit s přeměřením montáže.
  - **Oprava projekce levé kamery v driveru za parametrem** (`swapproj=legacy|fixed`, výchozí
    `legacy`; autor: „zaveď opravu za parametr“).
    - Výpočet je v novém `SwapProjection` (`ARBot.Common/Coordinates`). Drivery D435 pro Armbian
      i Windows ho volají jen u kamery se `Swap` a `SwapFix`; původní větev zůstala beze změny.
    - `ARBotHW` zapne `SwapFix` jen levé kameře a se `fixed` napíše řádek do `Trace`.
    - `SwapProjectionTests` (6 testů) na umělém snímku rovné země: body hloubky pod 1 mm, hrana
      do 0,3° a 2 cm; původní projekce o víc než 1° vedle. Zkoušel jsem tři neúplné opravy
      (bez extrinsik, vzorec `W−PP`, bez znaménka tangenciálního zkreslení): test padne u každé.
    - `montaz`, `projekce` a `rozkladkoridoru --snimky` poznají záznam se `swapproj=fixed`
      z výpisu konfigurace a nepřevracejí hlavní bod levé kamery podruhé.
    - Na zařízení neběželo. Zapnout patří spolu s přeměřením montáže.

## 2026-11-22

- **Výpadky D435 bez hubu přeměřené podruhé** (`hw-d435-vypadky-za-provozu`,
  `hw-d435-primo-do-desky-reset`). Autor v robotu vyměnil zdroj; s oběma kamerami přímo v desce
  (levá `fc000000`, pravá `fc400000`) deska nabootovala bez resetu, který 11. 10. přicházel při
  rozjezdu streamu.
  - Stojící robot ve fázi čekání, binárka 1.0.283.26181, vzorek journalu po minutě:
    **3 h, 0 zamrznutí ≥ 5 s, 0 restartů pipeline, 0 `QueryDevices selhalo`, 0 `NativeCallWatch`**,
    služba ani deska bez restartu, obě kamery celou dobu USB 3.2. SoC 33–38 °C (větrák jede).
  - S během 11. 10. večer je to 6,1 h bez hubu bez jediné události, proti 4,1 zamrznutí/h na hubu.
  - ⚠️ VN100 a GPS nebyly připojené (v `/dev/serial/by-id` jen Roboteq), journal má za 3 h
    ~4 400 škrcených hlášek o neotevřeném portu.
  - **Další krok:** kontrolní běh s kamerami na hubu na témž zdroji (oddělí hub od napájení),
    výpadky za jízdy a zapsat, co se ve zdroji vyměnilo.

## 2026-11-09

- **Komentáře v kódu, fáze 2 hotová** (`nast-komentare-kodu`,
  [plan-komentare-kodu.md](plan-komentare-kodu.md)). Šum je pryč z měření a CI hlídá, že se to
  nezhorší. CS1591 **3 025 → 1 301** (knihovny 1 005, UI 221, Analyze 75), vadných XML
  komentářů dál 0. C# kód knihoven se nezměnil (`--diff`: jen `#pragma`). Změnily se ale dva
  build soubory a přibyl jeden testovací soubor (níž).
  - **Testy mimo CS1591:** `NoWarn` pro projekty `*.Tests` v novém `Src/Directory.Build.targets`.
    V `Directory.Build.props` by testy přišly o výchozí `1701;1702` ze SDK. Vadné XML komentáře
    se v testech hlídají dál.
  - **`ParamRegistry`:** `#pragma warning disable CS1591` jen kolem 115 deklarací parametrů.
    Popis parametru je argument u deklarace a XML kopie by se rozešla. `TryGet` a `Validate`
    audit hlídá dál.
  - **Audit i pro OrangePi:** `tools/komentare.cs` navíc přeloží `ARBot.Headless` pod OrangePI
    a varování obou překladů sloučí. Kód pod `#if IsARM64`, tedy ten, co běží na robotu, x64
    nevidí. Přibyla 3 varování: porty UART v `Profile`.
  - **Ratchet v CI** (rozhodnutí 5): `tools/komentare.cs --check` a nový job `komentare`.
    - Neprojde, když proti `doc/komentare.md` z `HEAD` vzroste CS1591 v kterékoli knihovně
      nebo počet vadných XML komentářů v kterémkoli projektu. Vypíše i soubory, kde CS1591
      přibylo.
    - Pokles jen vyzve k přegenerování (`::warning`). Knihovna na nule nebo log bez varování
      je ale porucha měření a neprojde.
    - Job běží na Windows, protože laťka vzniká na vývojovém stroji a Linux ověřený není.
    - Pravidlo je i v `CLAUDE.md`: nový veřejný člen knihovny rovnou s XML dokumentací.
  - **Ověření čistým klonem (jako runner CI) našlo dvě vady mimo komentáře:**
    - `ARBot.Record.csproj` kopíroval `NativeLib.dll` bez `Exists`, takže celé řešení z čistého
      klonu nešlo postavit. CI ho nestavělo, proto to nikdo neviděl. Nový job by spadl hned
      napoprvé.
    - `.gitignore` pravidlem `[Ll]ogs/` schovával `Src/ARBot.Common.Tests/Logs/ImageMsgIoTest.cs`
      (11 testovacích případů, od 27. 7. 2026). V gitu ani v CI nikdy nebyl. Teď je vidět jako
      nový soubor a čeká na commit. ⚠️ Na Linuxu v CI ještě neběžel. PNG/JPEG jde přes
      SkiaSharp, který má nativní knihovnu i pro Linux.
  - **Nezávislá kontrola** (tři agenti) našla:
    - prázdnou hlavičku `historie.html`: po druhém `ukoly.cs` se nepustil `menu.cs`;
    - že ratchet bral poruchu měření jako pokles, tedy jako úspěch;
    - pár menších vad, všechny opravené (seznam v plánu).
  - **Ověřeno:**
    - build x64 i OrangePi a testy 1 956 / 184 / 175 (včetně `ImageMsgIoTest`);
    - generátory registru jsou idempotentní;
    - čistý klon se stejnou sadou souborů: `--check` „nic nevzrostlo“, `komentare.md` shodný
      s hlavním stromem;
    - záměrná regrese a `NoWarn` v knihovně neprošly.
    - Na GitHubu job poběží až po pushi.
    - ⚠️ `--diff` hlásí `ImageMsgIoTest.cs` jako nový soubor, což je pravda.
  - Commit `8a109fa`.
- **Komentáře: nálezy z fáze 1 a fáze 3, dávka 1** (`nast-komentare-kodu`, detail v plánu).
  CS1591 **1 301 → 1 179** (knihovny 884, UI 220, Analyze 75), vadných dál 0. `--diff`
  potvrdil, že se v 56 souborech změnily jen komentáře.
  - **Nálezy z fáze 1:** všech 17 se potvrdilo a je opravených. Popis `back`
    u `Transformation.Rotate` platil obráceně.
  - **Dávka 1** (107 členů): rozhraní z plánu už dokumentaci měla, takže šel jejich základ:
    - `Message`, tedy binární layout pomocníků, na kterém stojí kompatibilita `.rec`;
    - `SensorBase`: kdo píše které pole, pod jakým zámkem a z jakého vlákna;
    - `RegulatorWayPoint` v soustavě lokální vrstvy, profily pohybu a další.

    Za každým ze čtyř zapisovatelů šel nezávislý kontrolor. Opravil 16 chyb v nových komentářích
    a 5 v opravách nálezů: tvrzení širší než kód, „proč“ bez zdroje, převrácený směr převodu
    stupňů v `GPSState`.
  - **Druhé kolo** opravilo další lživé komentáře a dokumentaci, mimo jiné:
    - `record-replay.md` tvrdil, že načtená zpráva se dalším zápisem povýší na aktuální verzi.
      Nestane se to a šest tříd větví `ToData` podle verze.
    - `traversability-grid.md`: `prahy` neintegruje od času expozice.
    - `LocalPathPlanner` „u Partial se nezastavuje“: poslední uzel má rychlost 0 vždy.
    - Indexer `Image<T>` nealokuje, vrací sdílenou instanci.
  - **Tři vyšetřovatelé prošli 15 podezření na vady kódu.** Sedm se potvrdilo a v registru je
    sedm nových témat:
    - `nast-cteni-zaznamu-tiche-chyby`
    - `nast-prepis-nactene-zpravy-verze`
    - `nast-telemetrie-drop-neni-ztrata`
    - `prov-sensorbase-zivotni-cyklus`
    - `hw-kamera-dispose-po-timeoutu-stop`
    - `vid-gray16-values-orez`
    - `nast-prahy-cas-expozice-z-kotvy`

    Kód se neměnil, je to rozhodnutí autora. Žádná z vad se neprojevuje na robotu. Tři
    podezření byla vyvrácená a mrtvé členy uvnitř živých typů jsou krok k rozhodnutí.
  - **Ověřeno:** build x64 i OrangePi, testy 1 956 / 184 / 175 a audit (0 vadných; všechny nové
    `cref` platné). Kontrola proti HEAD skončila „kleslo“.

## 2026-11-08

- **Plán doplnění komentářů v `*.cs`** (pokyn autora; `nast-komentare-kodu`,
  [plan-komentare-kodu.md](plan-komentare-kodu.md)). Změřeno audit buildem
  (`-p:GenerateDocumentationFile=true`, x64): 3 365 veřejných členů bez XML dokumentace, z toho
  1 612 v testech a 219 v `ParamRegistry` a cizím `clipper.cs`; po vyjmutí šumu ~1 500. Horší je
  232 vadných XML komentářů (parametr, který metoda nemá, `cref` vedoucí nikam), protože lžou —
  ty jdou první. Komentáře jsou z ~95 % česky, diakritiku má jen 10 %. Před začátkem rozhodne
  autor o diakritice, rozsahu, testech, mrtvém kódu (`Storm32`, `ControlRegisterGPIO` nemají
  žádný odkaz) a ratchetu v CI. V kódu se nic neměnilo.
- **Fáze 0 hotová** (autor přijal návrhy; čeká jen rozhodnutí o `clipper.cs` a mrtvém kódu):
  - Pravidla „Komentáře v kódu“ jsou v `CLAUDE.md`: „proč“ jen se zdrojem, diakritika podle
    stylu souboru (nové soubory bez ní), XML dokumentace knihoven celá, UI a Analyze jen
    hlavičky, testy bez ní.
  - Přepínač `-p:ArbotDocAudit=true` (`Src/Directory.Build.props`).
  - Nový nástroj `tools/komentare.cs`:
    - Bez argumentu pustí audit build (~1 min, do `bin/audit`/`obj/audit`, protože csproj mají
      `OutputPath` natvrdo; běžná `ARBot.Common.dll` zůstala nedotčená) a vyrobí
      [komentare.md](komentare.md): 3 365 × CS1591, 232 vadných komentářů s odkazem na řádek,
      31 dlouhých metod bez komentáře mimo testy a 16 typů bez odkazu.
    - `--diff [ref]` porovná tokeny bez komentářů a chytí i `#if` a kód v neaktivní větvi.
      Ověřeno na dočasných úpravách `Color.cs` a `Profile.cs`, vrácených zpět.
  - První výčet typů bez odkazu měl dva falešné nálezy: použití uvnitř `#if IsX64` (pro parser
    neaktivní text) a `[ModuleInitializer]`. Opraveno; zakomentovaný kód se za odkaz dál
    nepočítá. Kód v `Src/` se nezměnil (`--diff` proti `HEAD`: OK).
- **Fáze 1: 232 vadných XML komentářů → 0** (x64 i OrangePi; detail v plánu):
  - Workflow: čtyři opravné dávky (87 souborů) a za každou nezávislý kontrolor, který našel
    a opravil 7 chyb. Ruční vzorek 15 souborů našel dvě další: `speedLimit` obou driverů
    `SDC2160` se ořezává na ±, ne jen vpřed.
  - Oprava neescapovaného `<=` v `CorrelationCovariance` odkryla 8 skrytých varování.
  - Větev `#else` v `NativeComputeUnit` (OrangePi) audit x64 nevidí, opravena zvlášť
    a ověřena auditem `ARBot.Headless` pro OrangePi.
  - Dvě vady nástroje `tools/komentare.cs`, obě opravené:
    - `--diff` parsoval bez symbolů a komentář pod `#if IsX64` hlásil jako změnu kódu. Teď
      parsuje pod víc sadami symbolů a dál chytá změnu kódu pod `#if IsX64`, změnu direktivy
      i kód ve vždy neaktivní větvi (ověřeno na dočasných úpravách).
    - Audit build byl inkrementální, takže projekty, které se nepřekládaly, nevypsaly
      varování. Druhý audit hlásil CS1591 jen 1 407, za Common a HAL. Teď `--no-incremental`.
  - Testy prošly: Common 1 956, HAL 184, Runtime 175.
  - Nálezy mimo rozsah (komentáře nesedící na kód, dokumentace u jiného členu, možná vada
    `FTDISpi.GetToken`) jsou sepsané v plánu, neopravené.
- **Smazán mrtvý kód, 32 souborů** (autor: „Clipper reálně není potřeba, ty nepoužité také
  odstraň“; rozhodnutí 4 plánu komentářů):
  - Smazáno všech 16 typů bez odkazu z výčtu `tools/komentare.cs` a ClipperLib s jediným
    nevolaným `Point2D.PolyUnion`.
  - Smazána i kaskáda, kterou mazaný kód jediný držel: vrstva FPGA ZBoardu z ARBot2
    (`RegisterFile`, `IMMR`, `IGPIO`, `IBus`, `GPIOEdge`, `ISonar`, `II2C`), `ServoBase`
    a `ServoDriverBase`, složka `HAL/NMEA` a `FTDISpi` + `FTDISpiToken`. S nimi reference
    a proprietární binárka `FTD2XX_NET.dll`.
  - Nepoužití předem nezávisle ověřili čtyři agenti (reflexe, konfigurace, nasazovací skripty,
    jiné platformy). Našli také dvě místa, která by bez úpravy spadla: `using ARBot.HAL.NMEA`
    by rozbil build a test `DokumentaceOdkazy` by spadl na odkazech v `komentare.md`.
  - Zmínky, které o smazaných driverech mluvily jako o živých, jsou upravené v kódu
    (`cref` na `VN100IMU`, popis `gpsmaxdop` v panelu Konfigurace, texty reportů) i v `doc/`.
    `world-view.md` přitom tvrdil, že souřadnice v `GPSState` jsou ve stupních, a to už od
    26. 8. neplatí.
  - Zakomentovaný kód se nemazal (`ARBotHW`: FTDI NeoPixel, `T265TrackingCameraNative`,
    `SndGenerator`; celý `MD23.cs`).
  - Ověřeno: build x64 i OrangePi, testy, druhé kolo výčtu 0 typů bez odkazu, 0 vadných
    komentářů, CS1591 3 364 → 3 025.

## 2026-11-01

- **Prezentace „Vývoj s AI jako spoluautorem" pro workshop Robotour** (na pokyn autora): 12 slajdů
  jako artefakt mimo repo, obsah z historie projektu (git, tento deník, `decisions.md`, registr).
  Dva grafy jsou z dat: autokorelace chyby GPS a průměrovací křivka ze stání 2. 9. 2026
  (`ARBot.Analyze gps records/20260902-222601.rec`, čísla shodná s [ekf-fusion.md](ekf-fusion.md));
  graf dvou póz je jen schéma.
- **`ARBot.Analyze zasek --traj=<s> --vzad=<m>`**: do půdorysu lokální mapy kreslí trajektorii podle
  EKF a podle odometrie (u záznamů bez `OdomX` dopočtenou `OdomPose.Integrate` z fúzovaných `v`, `ω`),
  obě zarovnané na začátku okna, a vypíše rozdíl konců. Vzniklo kvůli slajdu o skoku pózy, ale je to
  přímé měřidlo problému, který řeší `localframe=odom`. Nad `records/test/20261001-144638.rec`
  (`--at=2318 --traj=30 --vzad=6`): v 15:25:22,7, kdy začalo 132,5 s `RobotBlocked`, je robot podle
  odometrie **1,48 m dál podél směru jízdy a 0,48 m vpravo** než podle EKF — na volné cestě, kdežto
  EKF ho posadila do krajnice; bílá trajektorie má „zuby" jednotlivých korekcí. Ve světě je to
  posun (−1,53; +0,28) m, tedy na západ: kolmo doleva vůči cestě **za** zatáčkou (azimut 82°).
  V rámci robotu je to „vpředu", protože ho únik v tu chvíli otočil zpět k východu. Sedí to
  s „1,51 m doleva" z rozboru 7. 10. ([occupancy-and-local-planning.md](occupancy-and-local-planning.md)).
  V 15:25:16 (před korekcemi) je rozdíl 0,06 m. Build x64 Release; popis v
  [record-replay.md](record-replay.md).
- **Čím byl ten skok způsoben** (dotaz autora; `lp-uvaznuti-v-zatackach`,
  `lok-koridor-slepy-v-zatacce`). Nové měřidlo `ARBot.Analyze skok`: rozklad změny pózy na
  predikci a korekce krok po kroku, přiřazení měřením, GPS proti póze, mrtvý odhad z gyra, kol
  a VN100 a rozpočet kurzu po úsecích.
  - **Bezprostřední příčina:** sedm korekcí koridoru po 0,13–0,24 m (15:25:19,7–23,1), všechny
    kolmo na hranu za zatáčkou. Koridor tam po 5 s slepoty uviděl obě hrany a čtyřikrát po sobě
    naměřil +1,6 až +2,0 m.
  - **Korekce byly oprávněné:** GPS − póza se za 11 m výjezdu posunulo o 1,4 m a po korekcích se
    vrátilo na hodnotu z rovinky. Mrtvý odhad s kurzem z gyra se odtrhl o 1,3 m týmž směrem.
  - **Kořen je chyba kurzu 6–8° ven ze zatáčky**, ne podélný drift (ten dá ~0,2 m):
    - 14 s slepé zatáčky za jízdy převzal kurz kompas, jehož bias je tam ~3,7° vpravo
      (fúze − gyro −4,1°);
    - 35 s stání v zatáčce táhla měření kurzu z koridoru vychýlená tětivou dál doprava
      (−2,4° proti gyru, za kompas).
  - `localframe=odom` odstraní dopad na grid, chybu kurzu ne.

  Detail: [occupancy-and-local-planning.md](occupancy-and-local-planning.md), „Odkud se nesoulad
  1,5 m vzal". ⚠️ Rozbor jedné zatáčky jednoho záznamu; ostatních sedm epizod přeměřené není.

## 2026-10-14

- **Web problikával při každém obnovení** (hlášeno autorem; `web-pisma-problikavaji`). Příčina:
  písma z Google Fonts s `display=swap` — stránka se vykreslila záložním písmem a po stažení fontu
  překreslila, a protože každá rodina chodí zvlášť pro `latin` a `latin-ext` (čeština potřebuje
  obojí), klidně víckrát. Léčba: tři rodiny (Newsreader, Archivo, JetBrains Mono, SIL OFL 1.1)
  **hostuje web sám** v `web/assets/fonts/` (12 `woff2`, 384 kB, + licence), `@font-face`
  v `site.css` s `font-display: block` (rozhodnutí autora: radši počkat, než přepsat), a každá
  stránka v hlavičce **přednačítá** `latin` + `latin-ext` všech tří (šest `<link rel="preload">`,
  i v šabloně `historie.html` v `tools/ukoly.cs`). Ověřeno v prohlížeči nad lokálním serverem na
  všech 22 stránkách: písma hotová dřív než první vykreslení, z Google se nestahuje nic, nestahuje
  se nic mimo přednačtené (kromě řeckých/cyrilských subsetů JetBrains Mono tam, kde jsou takové
  znaky). `tools/menu.cs` nově **hlídá**, že stránka preload má a Google Fonts netahá (kód 1, CI
  `generovane-soubory`); ověřeno i negativně na kopii webu. Postup obnovy fontů a pravidlo pro
  novou stránku: [web/README.md](../web/README.md), sekce *Písma*. Zveřejněno (`fbc8605`) a na
  `arbot.cz` ověřené, že písma jdou z preloadu a z Google nic. ⚠️ Tři články se vzorci (MathJax
  z cdnjs) po načtení **přesazují vzorce** — jiný zdroj téhož dojmu, neřešeno, rozhodne autor
  (`web-mathjax-presazuje-vzorce`).

- **VN100: kurz neujíždí kvůli magnetometru, ale kvůli NÁKLONU VPE** (podnět autora „VPE je možné
  poladit, jsou tam filtry a masky"; `lok-freerun-kurz-staci-na-zapad`, nové `hw-vn100-vpe-ladeni`).
  Rozbor deseti záznamů 12. 9.–1. 10., celé ICD v3.1 a tři oponentury. V epizodách měřil magnetometr
  i akcelerometr správně; rozešla se svislice VPE s akcelerometrem (slabé epizody p50 12,7°,
  23. 9. FreeRun 37°, dobré jízdy 0,95°) a její východní složka jde do kurzu ×tan(66°) ≈ 2,24.
  Magnetometr VPE ve slabých epizodách neodstavila („K ≈ 0" z `vn100` je artefakt), vypadl jen
  23. 9. ve FreeRun. Pod tím leží syrové gyro s offsetem až 5 400 °/h při 51 °C a ~190 °/h/°C, za
  jehož teplotní změnou odhad biasu VPE zaostává — spolu s `|a|` +7 % to vypadá na vadnou tovární
  kalibraci, takže nejdřív dotaz na VectorNav. VPE nikdo nikdy neladil (36–38 tovární); „filtry
  a masky" v registru 85 VPE neovlivní; páka je kanál náklonu (35 TuningMode, 38, `51`) a bias
  gyra (84), ne magnetometr. Návrh postupu (nejdřív měřitelnost: `AhrsStatus` + `UncompAccel`
  místo `UncompMag`, snímek registrů do záznamu, `ARBot.Analyze vpe`; pokusy jen v RAM a až po
  opravě dílů z PLA) a provozní pasti z oponentury (`VNWNV` uloží celou RAM, `VNRST` za běhu
  ztratí binární výstup, souběh `ReadRegister`) jsou v [imu-and-frames.md](imu-and-frames.md),
  „Rozbor 14. 10. 2026". Na senzor se nic nezapisovalo, v kódu se nic neměnilo.

## 2026-10-13

- **Montáž obou D435 z roviny země** (bod 7 průzkumu, `vid-kalibrace-kamer-bias`). Nový
  `ARBot.Analyze montaz` (jádro `GroundPlaneMount` v `ARBot.Common/Vision`, 7 testů nad syntetickou
  zemí): z hloubky v každém snímku proloží rovinu země v rámci kamery a z normály spočte sklon, náklon
  a výšku; u levé kamery i s otočeným hlavním bodem (B = `W−1−PP`, C = dnešní vzorec driveru `W−PP`).
  Kontrola na virtuálním HW vrátí `Profile` na 0,01°. Nad 29 jízdami: **do 27. 9. levá −19,46°
  (Profile −20,2°, s opravou PP −19,06°), pravá −18,53° (Profile −18,6°)**, náklony a výšky sedí,
  hloubka se se vzdáleností nekřiví. ⚠️ **Mezi 27. a 29. 9. se obě D435 společně sklopily vůči zemi
  o ~2,4° (nos dolů)** — nové `hw-naklon-robotu-od-29-9`, ve stejném okně jako změna VN100. Tělo, nebo
  společný držák kamer, z dat nerozhodnuto: **VN100 to nepotvrzuje** (`YPR().Pitch` + = nos nahoru,
  medián se posunul o ~+2°, tedy opačně, a za jízdu závisí na trase). Výška kamer klesla jen o 3–4 mm
  a měřítko kol je po přepočtu změny `WheelRadius` z 26. 9. stejné do ~1 %, takže pokles hnané nápravy
  (podhuštění) to není. Revize (tři kola) našla: dnešní vzorec převrácení v driveru (`W−PP`) je o 1 px
  vedle, správně je `W−1−PP`; `--vynechat` neznal příponu ani absolutní cestu a kopie vynechaného
  záznamu pod jiným jménem (Kolo 1 je v `test/` i v `Robotour2026/`) by se otevřela; slévání
  virtuálních a skutečných kamer v souhrnu; CSV se při opakovaném běhu zdvojovalo; **první výklad
  VN100 měl obrácené znaménko** („naklonilo se tělo i s IMU"); nejistota absolutního sklonu levé
  kamery ~0,2° (práh, pásmo). Do `Profile` se nezapsalo nic — rozhodne autor.
- **Příčina sklopení kamer: horké auto a díly z PLA** (autor). Robot stál v horkém dni v autě a díly
  z PLA se zdeformovaly; předělají se a **`Profile` se upraví až po opravě** a novém přeměření
  (`montaz --od=`). Data tomu odpovídají (den přesně určit nejde, 28. 9. záznam nemá): VN100 má v poslední jízdě se starou montáží (27. 9. 17:30)
  nejvýš 30,8 °C, první jízda s novou (29. 9. 15:08) začíná na **54,5 °C** a jen chladne; 1. 10. se
  montáž už nezměnila, deformace je trvalá. Tím padá „na robotu se nic neměnilo" z 29. 9.
  (`hw-vn100-zmena-po-27-9`) — offset pole v tělese může být posunutými kabely ke kamerám (změřený
  hlavní zdroj železa), pokles `|B|` dál vysvětluje teplo (uvnitř jízdy 1. 10. −2,2 mG/°C).
  **Co neznámá montáž dělá s gridem** (spočteno, workflow s ověřovatelem): hloubková geometrie
  a hrany koridoru se skoro nepohnou (referenční rovina zvednutí země odstraní, čisté sklopení nemění
  směr hran), ale **sémantika je roztažená** — barva jde do gridu přes rovinu `z = 0`, pravá kamera
  bere barvu ve 3 m z 0,83 vzdálenosti a okraj cesty je o 0,3–0,5 m dál — a **stín podle výšky**
  (absolutní výšky) vychází do opravy delší. Dotčené závěry z jízd 29. 9. a 1. 10. jsou v registru
  označené; ověření `colorshadow=height` na zařízení čeká na opravu. Nerovnoběžnost hran koridoru
  sklopení nevysvětlí — mění znaménko i mezi dvěma jízdami 27. 9. pět minut po sobě (+2,65 / −2,87°).
  Nová sekce v `hardware.md`: díly z PLA nesnesou horké auto, po podezření na mechanickou změnu
  pustit `montaz`.
- **Výkon lokální navigace na Pi ze záznamů** (bod 8 průzkumu, `lp-vykon-retezu-na-arm`). Nový
  **blok 7 `ARBot.Analyze perf`** čte `LocalPlanMsg.ComputeMs` po plánech (chvost, histogram, po
  probuzení / navazující, po kamerách, cena dávky za takt, fronta, zpoždění plánu za zpracovaným
  snímkem, přepsané časy pořízení). Robot k tomu potřeba nebyl: všech 30 jízd (26 v `records/test`,
  4 v `records/Robotour2026`) jelo na Pi. Navigace dostává snímky **po dávkách jednou za takt**
  (smyčka si vezme nejnovější z každé kamery, levá první), takže rozpočet je ~100 ms na dvojici
  snímků — ne jeden výpočet za takt, jak předpokládal registr, ani 33 ms na snímek. Dávka stojí p50
  32–56 ms, p99 74–107 ms, nad 100 ms 0,1–3,4 % taktů; plán je za snímkem p50 57–83 ms. **První
  výsledek „levá kamera je 2× dražší“ byl omyl** — vyšetření (workflow s ověřovatelem: vzor v datech,
  přehrání na PC, kód) ukázalo, že drahý je **první snímek po probuzení navigátoru** (zhruba v polovině
  případů ~4,5×) a levá jde vždy první; pravá v taktu sama je stejně pomalá a na PC je práce pro obě
  stejná. Kandidát je malé jádro A55 nebo náběh frekvence, potvrdit jde jen na zařízení. Vedlejší
  nález `lp-navigator-zivy-slot-kamery`: navigace pracuje nad živým slotem kamery bez kopie, 3–23 %
  plánů nese čas pořízení jiného snímku; spolu se zásekem procesu 1,19 s vysvětluje případ
  „1 226 ms / zpoždění 1,1 ms“ z 1. 10. (1 226 ms je zásek, 1,1 ms přepsaný čas). Ověřovatelé
  bloku 7 našli tři vady párování plánu se snímkem (příliš široké okno, těsná tolerance shody,
  přepis před startem nepoznaný) — opraveny a přeměřeno. Opraveny komentáře `ComputeMs` (měří
  i GetStateAt, klín, regulátor a kontrolu kolize, wall-clock) a v `perf-monitoring.md` „zahozeno
  83 snímků“ (jsou to zprávy, `AvgMs` stupně je na zprávu). Měřeno na binárkách do 1. 10.; dnešní
  kód (odom, smoothcorners, colorshadow) na Pi neběžel.
- **Navigace si snímek kopíruje** (`lp-navigator-zivy-slot-kamery`, rozhodnutí autora: vlastní kopie
  ~1 ms je v pořádku, hlídat přepis během kopírování, větší pool). Kopie v `LocalNavigator.Post` na
  vlákně taktu (stejný vzor jako záznam a web), vrací se po zpracování, při zahození plnou frontou
  (nový `MessageTarget.OnDropped` — bez něj by DropOldest pool vyčerpal) i po zastavení (`PostCore`).
  Přepis hlídá **verze slotu** (seqlock): `CaptureFramePool.Next` lichá, `SensorBase` po zápisu metadat
  sudá, `CameraFramePool.Acquire` roztrženou kopii zahodí — i pro záznam a web. Capture pool 3 → 8 slotů.
  Do fronty navigace jen snímky. Ověřovatelé (souběh / pokrytí) potvrdili pořadí bariér i pro ARM
  a publikaci ve všech driverech; našli, že `Publish` musí až za metadata v `SensorBase` (přesunuto)
  a že **`Thread.GetCurrentProcessorId` .NET na Linuxu cachuje** — číslo jádra pro `LocalPlanMsg` v5
  (k rozhodnutí `CPUAffinity` / governor) se proto čte přes `sched_getcpu` (`AktualniJadro`). Testy
  souběhu a publikace ověřené mutací (bez kontroly verze / bez `Publish` padají). Na Pi neběželo.
- **Bod 9: tvrdé záseky D435 po kamerách ze záznamů** (`hw-vetev-usb-2-1-3`). Workflow: časová osa
  zapojení z dokumentace + `cameras --vypadky` a `log` nad 46 záznamy (5,1 h jízd) + vyhodnocení
  + ověřovatel. Po přesazení pravé z `2-1.3` (14. 9.) jsou všechny 4 tvrdé záseky na pravé (1,03/h,
  jako předtím na `2-1.3`), levá 0 — **zásek na portu nezůstal**. Spouštěč (zamrznutí) mají obě
  kamery stejně. **Ověřovatel přišel s vysvětlením, které sedí na všechna data včetně 12 z 12: pořadí
  výčtu.** `RealSenseShared.Query` končí první výjimkou a čtení streamující D435 hází „failed to set
  power state" (dokazuje to hledání odpojené T265), takže kamera, která je ve výčtu za streamující,
  se po restartu nenajde — do 13. 9. levá na `2-1.3`, pak pravá. Pravá se zasekla ve 4 ze 4 restartů
  se streamující levou a vrátila se sama ve 2 ze 2, kdy restartovaly obě. Že výčet jde podle portu, je
  odvozené; kabel ani porty 3–4 hubu vyloučené nejsou. Rozhodne výpis výjimky v `Query`, pravá na
  nižším portu, nebo `Query`, které výjimku jednoho zařízení přeskočí — rozhoduje autor.
  **Autor rozhodl pro opravu i zápis do Trace:** `RealSenseShared.Query` prochází zařízení přes nový
  `VycetZarizeni` (`ARBot.HAL`, 6 testů) — chyba jednoho zařízení se zapíše a hledá se dál, `null` jen
  když hledané nenašlo a něco hodilo. Trace říká, na kolikátém zařízení a v jakém kroku dotaz padl,
  a škrceně i „přeskočeno, hledané nalezeno“ — přesně případ, který dřív končil tvrdým zásekem.
  Na Pi neběželo; první jízda ukáže, jestli hypotéza sedí.
- **Bod 10: měřidlo `gps` opraveno a dekorelační čas GPS za jízdy přeměřen** (`lok-gps-casova-korelace`).
  Tři vady ze 7. 10. opravené: brána a σ GPS ze záznamu (`LogConfig`; `gpsposstd=30` z profilu, ne
  1,5 m z kódu), úsek A2b se dělí na přerušení dat (Track 1. 10. v 15:15:41, enkodéry tam skočily
  o 2 286 m) a mrtvý odhad bere kurz z gyra VN100 místo z rozdílu kol. Přibylo: pět referenčních drah
  vedle sebe (gyro, syrové gyro − bias z oken klidu, ω fúze, kola, **dráha z rychlosti GPS — Doppler**),
  `auto` volba hlavní, jemný odečet 1/e, **kalibrace měřidla Monte Carlo** na téže geometrii (i pro
  stání), mez rychlé složky z přírůstků, přírůstky za τ, jen fixy puštěné branou (27. 9. 17:25:
  22 fixů se skokem ~214 m). **Tři kola adversariálního ověření (9 ověřovatelů) našla v opravě
  i v závěrech podstatné vady — opravené týž den:** „strop" kalibrace byl jen konec tabulky a pásmo
  se trhalo šumem (teď obálky kvantilů, interpolované hrany, cenzura zdola i shora, plató, 96 pokusů);
  `auto` srovnávalo RMS nad různými úseky; **„selhání" syrového gyra 29. 9. byl artefakt** (v „klidu"
  se otáčelo rukou); ENU na kouli (teď WGS84); **násobek σ chyběl √2** (správně `σ·√(2·f·T_d)`);
  a závěry byly přestřelené — Doppler není čistá reference (vlastní rychlá chyba), **chyba reference
  posouvá `T_d` zbytku oběma směry** (14. 9. tytéž fixy 12,5 s proti Doppleru, 51,3 s proti gyru),
  „~40 s" 17. 9. nebyl drift, ale hrubý odečet ~26 s, a srovnávací stání bylo z 2. 9., ne 6. 9.
  **Co obstálo:** FreeRun 1. 10. „~60 s" měřilo drift mrtvého odhadu (zbytek proti kolům 19,7 m,
  proti Doppleru 0,86 m); **za 10 s se chyba GPS změní nejvýš o 0,3–0,8 m RMS** na 14 jízdách
  ≥ 300 s (rychlá složka ≤ ~0,3–0,7 m, při slabé GPS ~1,2–1,4 m) — 10 fixů za sekundu tedy není
  10 nezávislých měření; **při stání desítky sekund** (2. 9., 390 s: ≥ ~46 s pro AR(1), ~31 s pro
  hladší model — stání AR(1) zamítají v 11 z 28 případů; PreKolo ≥ ~59 s). `T_d` celé chyby za jízdy
  z těchto dat neplyne a jestli `gpsposstd=30` GPS přeceňuje, nerozhodnuto (při stání 2. 9. a mediánu
  DOP odpovídá `T_d` ~50 s). Další krok: „three-cornered hat" nad odometrií a Dopplerem.
  Vedlejší: kompenzované gyro jako reference selhalo 17. 9., 23. 9. 14:49 / 14:56 a 1. 10. (ve FreeRun
  odhad biasu VPE sleduje změnu skutečného biasu, ale je o ~100–180 °/h vedle,
  `lok-freerun-kurz-staci-na-zapad`), kola při prokluzu nezávisle na VN100.

## 2026-10-12

- **Po zotavení kamer se drží stop do prvního snímku; pokusy detektoru A se nulují pohybem**
  (rozhodnutí autora k výsledku bodu 6). Recyklace kontextu odpojí všechny kamery, takže stačí snímek
  kterékoli: `CameraRecoverySupervisor` se před zotavením přihlásí k událostem snímků obou D435
  (`PrvniSnimekKamery`, snímky ze starého kontextu se nepočítají) a pustí až po prvním, nejdéle za 30 s.
  Diagnostiku doby dotazů autor nechce. Čítač `recoveryCount` se nuluje ujetím `MinMotionM` od
  posledního pokusu, ať je detektor ozbrojený, nebo ne. Dvě kola revize přidala: pořadí kroků
  supervizoru do testovatelné `ZotavPodDrzenim` (bez testu by „počítat snímky až po zotavení" nic
  nehlídalo), čekání na snímek i po výjimce ze zotavení, `MinOdstup` od konce zotavení, ignorovat ruční
  zotavení zmáčknuté během zotavení, které zabralo, texty 10–25 s místo „pár sekund", nulování i při
  odzbrojeném detektoru a opravu staré vady v `Dispose` (pád procesu při `Stop` během zotavení).
  Po vypršení 30 s se pustí (stránka pak hlásí stání, detektor A se může ozbrojit) — vědomě.
  12 testů (10 + 2), mutace chycené. ⚠️ Na zařízení neběželo.
- **Proč po zotavení kamer 9–13 s nevzniká plán** (bod 6 průzkumu, `lp-zastaraly-regulator-toci-na-miste`).
  Nový `ARBot.Analyze zotaveni` (časová osa kolem držení: snímky po kamerách z indexu, `LocalNavigator`
  z `PerfMsg`, grid, všechny plány, cíl, hlášky; `--kontext` jen z hlášek přes všechny záznamy). Čtyři
  zotavení 16.–29. 9.: celá mezera je znovupřipojení kamer — od uvolnění do prvního snímku nepřijde
  jediný snímek, s prvním grid i plán do 0,06 s. Držení se uvolní hned po novém kontextu RealSense
  (záměr návrhu, který čekal „pár sekund"), D435 se připojí za 8,0–16,3 s. Kam se ten čas ztratí, ze
  záznamu nejde poznat. Nezávislé ověření opravilo můj první závěr („jedno dlouhé blokující volání"
  data nedokazují) i příklad k detektoru záseku. Doba sedí s počtem vláken, která se ptají přes
  sdílený zámek (dvě → ~8 s: 29. 9. i 13. 9., tři → 12–16 s), prokázané to ale není. Nová témata `prov-zotaveni-kamer-slepy-po-uvolneni`
  (držet do prvního snímku? diagnostika dotazů) a `nav-detektor-a-pokusy-bez-nulovani` (čítač pokusů
  se nenuluje), obě k rozhodnutí autora.

## 2026-10-11

- **LED pásek: zapojený na jiný pin, než kam šla data** (`hw-neopixel-armbian`, na robotu
  s osciloskopem). SPI0-M2 má MOSI na pinu 19 (GPIO1_B2, signál tam je), pásek je ale na **pinu 13
  = GPIO1_A1 = SPI4_MOSI_M2** — od 28. 9. driver posílal do pinu, kde nic nevisí, a `POSTUP.md`
  uváděl třetí, taky špatný pin (GPIO1_B1 = MISO; pořadí ve skupině pinctrl je CLK, MISO, MOSI).
  Na Pi přepnut overlay na `spi4-m2-cs0-spidev` (záloha `armbianEnv.txt.bak-20261011`), v kódu
  `/dev/spidev4.0`. Úroveň v pořádku (DIN u pásku 4,3 / 0,3 V). S 6,4 MHz pásek občas problikl
  jinou barvou — **vždy od první LED, pokaždé na jiném počtu**, tedy mezera uprostřed snímku;
  zhasnutý pásek neproblikl, jednička 4+4 chybu přesunula, **poloviční datový tok ji odstranil** →
  `PulseConfig.OrangePi` (3,2 MHz, 4 sub-bity, nula 1+3, jednička 2+2), test kryje předvolbu,
  kterou používá runtime. Opraveny `POSTUP.md`, `setup-orangepi.sh`, `spitest.sh` (druhý argument
  = zařízení), pravidlo udev a `deploy/README.md`.
  **Nasazeno na robota** (1.0.283.26181, na pokyn autora; profil se přepsal z repa, ale všech 23
  hodnot z profilu shodných): pásek jede (KnightRider ve fázi čekání). První verze nechávala občas
  **první LED rozsvícenou červeně** — sedí na ztracený první bit snímku (první LED čte data
  posunutá o bit = dvojnásobný jas, ostatní, většinou zhasnuté, nic nepoznají); léčba nulový úvod
  120 B před daty (`LeadingZeroBytes`, 307 µs = zároveň reset WS2812), pak v pořádku. Stavy za
  jízdy (brzda, blinkry, Alert) neověřené.

- **Skript 2.2 v motorové jednotce** (`hw-motor-rampa-jednotky`): autor nahrál, driver hlásí
  nouzovou rampu 1,00 m/s² shodnou s nastavením. Při nahrávání (jednotka odpojená) přišla
  **falešná** hláška „starý skript" — do kontroly se počítaly i neúspěšné rámce; opraveno + test
  (bez opravy selže). Tahle oprava na robotu ještě není. Nouzové zastavení za jízdy neověřené.

- **Měření výpadků D435 bez hubu se nedalo udělat: dvě kamery přímo v desce ji resetují**
  (`hw-d435-primo-do-desky-reset`, nové téma). Pád do 0,1 s po připojení pipeline obou kamer, na
  baterii 13 bootů za 9 min, na externím zdroji taky; jedna kamera přímo projde. Ustálený úbytek
  malý (4,90 → 4,85 V s jednou kamerou, měnič 9 A), takže krátký propad při skoku odběru — další
  krok kondenzátor u vstupu desky (autor). Vedle toho levá kamera přímo v desce naskočila jen na
  USB 2 se třemi kabely a SuperSpeed až s kabelem od hubu; `UsbLinkCheck` to poprvé ohlásil na
  zařízení. Služba se mezi pokusy zastavovala ručně (`systemctl stop`), aby se cyklus resetů
  nerozjel. Detail: [hardware.md](hardware.md), „Dvě D435 přímo v desce".
  **Večer na jiném zdroji obě kamery přímo v desce drží** — tedy napájecí cesta, ne kamery.
  A měření bez hubu proběhlo: **3,1 h stojícího robotu, 0 zamrznutí, 0 restartů pipeline,
  0 tvrdých záseků** (na hubu 28. 9. 4,1 zamrznutí/h). ⚠️ Zároveň ale jiný zdroj, bez motorové
  jednotky a bez větráku (SoC 63–65 °C) — hub od napájení odděluje až kontrolní běh na témž zdroji
  s hubem (`hw-d435-vypadky-za-provozu`).

- **Rozjetá dráha se kontroluje, jen dokud ji smyčka jede** (`lp-kolize-pri-stani`, varianta (d),
  pokyn autora): `ControlLoop.IsDriving` (regulátor je aktuální a není dojetý — zastaralý, dobrzděný
  na nulu, kola stála) a `LocalNavigator` dráhu, kterou smyčka nejede, zahodí místo kontroly
  (+ škrcená hláška do `Trace`). Nezávislá revize našla v první verzi vadu, kterou reprodukovala:
  dojetí se jen zapamatovalo, rotace se posuzovala každý takt znovu, takže po pohnutí kol smyčka zase
  točila podle dráhy, kterou už nikdo nehlídal. Teď je dojetý regulátor trvale mrtvý a nevolá se,
  a regulátor s čerstvostí se předávají jednou referencí („slot"; dva zápisy dovolovaly souběh).
  Druhé kolo revize potvrdilo invariant (`IsDriving` = `false` ⇒ smyčka posílá (0, 0)) a našlo starší
  díru v opravě z 5. 10.: zastaralý regulátor, jehož rotace drží kola v pohybu, se nezamkne a robot
  dotáčí podle staré dráhy — nové téma `lp-zastaraly-regulator-rotace-drzi-kola` (k rozhodnutí). Přehrání: samotná (d) odstraní 5 ze 13 falešných hlášek (dráhy
  staré 9–14 s, dojeté 0,5–0,6 s po předání), s (b) nezbude žádná, únikové dráhy se to netýká.
  Protifakt (d) v `kolize` napřed nezabral nic, protože bral i rotaci z příkazu — staré binárky
  u zastaralé dráhy točily. 13 testů (10 + 3), mutace je chytí (bez (2c) 2, bez zamknutí 7, bez
  netečnosti dojetého 2); předpoklady testů `Assert`, ne `Assume` (to by při rozbití jen přeskočilo).
  Rozhodnutí v [decisions.md](decisions.md). ⚠️ Na zařízení neběželo.

- **Kontrola kolize rozjeté dráhy má práh úniku** (`lp-kolize-pri-stani`, varianta (b), pokyn
  autora): jedno pravidlo `LocalPlannerConfig.TightClearance` = `SafeDist − buňka/2` pro plánovač
  i `PathCollision.Collides`. Přehrání nad záznamy: z 13 falešných „NOUZOVE ZASTAVENI" u běžné dráhy
  se nezopakuje žádné (se starým prahem 13); `kolize` teď místo protifaktu (b) ukazuje „postaru".
  6 testů, návrat ke starému prahu shodí 4. Rozhodnutí v [decisions.md](decisions.md). ⚠️ Na zařízení
  neběželo.

- **Falešné „NOUZOVE ZASTAVENI – kolize 0,00 m" ověřeno nad záznamy** (bod 5 průzkumu,
  `lp-kolize-pri-stani`). Nový `ARBot.Analyze kolize` u každé zprávy `AbortedCollision` zopakuje
  kontrolu kolize (tentýž `PathCollision.Collides`) nad gridem ze snímku. V záznamech 18 hlášek,
  všechny 0,00 m: 13 u běžné dráhy (Kolo 4, 18. 9.) — robot stál, zopakováno všech 13, trefa vždy
  buňka s odstupem 0,381–0,391 m (pásmo mezi prahem kolize 0,4 a prahem úniku 0,375 m; 6× pod
  robotem, 7× start staré dráhy), nikdy skutečná překážka, cíl vždy (případ „po ClearGoal" 0×),
  dráha 5× stará 9–14 s. Oprava (b) „práh kolize = práh úniku" by odstranila všech 13. U únikové
  dráhy (5) se i s výjimkou z 9. 10. zopakují 3, výjimka i pro start dráhy by pomohla v 1. Hlášky
  z 18. 9., vedené 9. 10. jako úniková dráha, byly běžná dráha. Nezávislá kontrola opravila první
  verzi měřidla (dráha podle času snímku místo pořadí zpracování, buňka robotu z `RobotStateMsg`
  místo ze startu plánovače) — závěr (b) platí, čísla se změnila. Neopraveno, rozhodne autor.

- **Předstih pózy před GPS způsobila razítka odometrie** (bod 4 průzkumu,
  `lok-koridor-hranova-lokalizace`). Nový `ARBot.Analyze predstih` napodobí nad starým záznamem opravu
  9afb50c (čas z motorové jednotky): perioda jednotky z časů příchodu (10,975–10,989 ms ve všech devíti
  jízdách), zdržené vs. ztracené vzorky podle trvalého posunu, ztracené periody rozdělené podle
  enkodéru, `DeviceClock`, rychlost přes interval jednotky. S opravou předstih mizí: 1. 10. FreeRun
  +6,2 → +0,1 m, Track +1,8 → −0,7 m (po minutách
  místo +10,9 / −9,5 do ±2,7 m), 29. 9. FreeRun +1,6 → +0,05 m; starší jízdy jen zmenší (obvod kola
  před 26. 9.). Zpoždění GPS je nejvýš desetiny sekundy, ne 2–3 m. Nezávislá kontrola opravila můj
  první závěr („rozhodnutí o `gpsposstd` odpadá"): mechanismus trvá — s opravou zbývá drift −0,2 až
  −0,3 m/min ze zbytkového měřítka kol a počáteční posun (Track 29. 9. −2,9 m); protifakt
  `gpsposstd=10` / `3` je zmenší (−1,1 / −0,6 m). Rozhodnutí zůstává na autorovi. Měřidlo přitom
  dostalo sklon podélné chyby po úsecích a latenci z podélné složky; první verze emulace brala každou
  mezeru jako ztrátu (25. 9. latence p50 283 ms) — opraveno před měřením; kontrola pak našla, že
  ztracené periody po záseku procesu 1. 10. padly na špatný vzorek (výstřelek 27 m/s) — rozděleny
  podle enkodéru, čísla se pohnula v setinách. ⚠️ Protifakt, ne jízda — potvrdit na první jízdě
  s binárkou ≥ 9afb50c.

- **`odoratestd=` a hlídač prokluzu kol** (`lok-fuze-rucni-otoceni`, pokyn autora po měření
  z 10. 10.): `OdoRateStd` je parametr s výchozí hodnotou 0,3 (kola nesou 5,9 % integrálu `ω` místo
  24 %), přehrávání starších záznamů zůstává na 0,10. Nový `WheelSlipMonitor` porovnává otáčení
  z kol s gyrem (okno 0,5 s, práh 0,15 rad/s + 25 %, aspoň 0,3 s a 10°) a hlásí prokluz do Trace,
  do záznamu (`WheelSlipMsg`), do hlavičky stránky náhledu a do telemetrie; fúzi nemění. Prahy
  z přehrání nad 50 záznamy (`ARBot.Analyze prokluz`): 74 epizod, 63 ve stání (otáčení rukou,
  uváznutí s hrabajícími koly), 11 za jízdy; varianty prahů 50–82. Nezávislá kontrola kódu
  (workflow, 4 pohledy + ověření) našla v první verzi skutečné vady — délku epizody nafukovaly
  vibrace gyra (0,15 s → 1,5 s), po mezeře 0,2 s se ztrácela i půlsekunda dat (úhel o 24 % menší),
  epizoda při úplném výpadku senzoru neskončila nikdy — a testy, které procházely ze špatného
  důvodu (poměrný práh ani brána 10° neměly test). Opraveno, 31 testů hlídače, každé pravidlo
  ověřeno mutací. Rozhodnutí v [decisions.md](decisions.md). ⚠️ Na zařízení neběželo.

## 2026-10-10

- **Okluzní pravidlo: výpočetní náročnost změřena** (`vid-inshadow-zahazuje-vzorky`, na otázku
  autora, proč volit mezi třemi pravidly se skoro stejným výsledkem): `okluze` tiskne časy za snímek.
  Stín podle výšky, totéž bez sebestínění i práh výšky vrhače mají dotaz na buňku O(1) jako dnes;
  stavba 4–8 µs proti 2,3 ms `Integrate` (62 728 snímků, Release na PC). Jediná nová závislost
  je rovina země z `CameraFrameProcessor` (proložit znovu ~66 µs). Rychlá varianta ověřena proti
  hrubé síle (21 neshod z 220 mil., všechny zaokrouhlení na hraně prstence). Náročnost tedy
  nerozhoduje; rozhodnutí o pravidle dál čeká na autora.
- **Výška vrhače pro stín podle výšky: `MaxZ`, ne průměr** (autorovi se stín podle výšky líbí
  nejvíc, navrhl `MeanZ`): průměr zachrání o 6,3 % zahozených víc, ale z 63 % za překážkami nad
  30 cm — body svislé plochy jsou v jednom prstenci, průměr je polovina výšky, stín je krátký
  a zapsala by se barva překážky. `MeanZ + √3·StdZ` (vrchol svislé plochy) = `MaxZ`, takže zbytek
  stínu nedělá šum v `MaxZ`, ale skutečně vysoké věci.
- **Rozhodnutí autora:** stín podle výšky s výškou vrhače `MeanZ + √3·StdZ` (robustnost proti
  ulétlému bodu, výsledek nad daty stejný jako `MaxZ`), bez sebestínění, viz
  [decisions.md](decisions.md).
- **Stín podle výšky v kódu** (`vid-inshadow-zahazuje-vzorky` → `v-kodu`): `OccupancyIntegrator`
  s `ColorShadowMode.Height` je výchozí a `colorshadow=first` vrací původní pravidlo. Dotaz na
  buňku je jedno čtení průběžného maxima konce stínu. Zahozeno 45,7 → **35,3 %** kandidátů;
  `okluze` ověřuje integrátor proti replice ve všech 62 728 snímcích 46 jízd.
- **Kontrola (3 recenzenti a ověřovatelé) našla v první verzi tři chyby:**
  - výšky nad proloženou rovinou místo absolutních (barva se vzorkuje v `z = 0` rámce robotu);
  - konec stínu od náběžné hrany prstence místo vnější;
  - `zasek` přehrával staré záznamy novým pravidlem (teď bere `colorshadow` ze záznamu).

  Testy: 8 nových a 5 záměrných chyb zachyceno; sady 1875 / 164 / 172 prošly.
  ⚠️ Na zařízení neběželo.
- **Prahy klasifikace a šum polárního gridu změřeny** (`vid-grid-prahy-realna-data`, nový
  `ARBot.Analyze prahy`, 46 záznamů): pravdou jsou buňky, přes které robot vzápětí projel.
  Falešné překážky 0,28 % (u robotu 0,17 %, za 3,5 m 1,2 %), polovinu dělá stoupání; u robotu ho
  spustí schod 1,5–2 cm, protože sousedé jsou 5 cm od sebe. Drsnost skoro nerozhoduje (práh 8–12×
  nad šumem). Odchylka roste od meze proložení roviny ve 2 m a rovina do 3,5 m ji ve 3–5 m sníží
  o 20–30 %. Kontrola (2 recenzenti a ověřovatelé) opravila první verzi závěrů: kruhový filtr čisté
  populace, dvakrát započtený záznam a hlavně výklad, že lineární růst odchylky není šum — šum
  hloubky se do výšky promítá právě lineárně. Rozhodnutí o prazích čeká na autora.
- **Kořeny a štěrk z Kola 3b proti prahům gridu** (`prahy --od= --do=`, nový ukazatel výčnělku
  buňky `MaxZ − MeanZ`, snímky přes `zasek --at= --png=`):
  - **Kořeny** prahy neoddělí. Do 1,5 m se místa zakopnutí v hloubce od asfaltu neliší a
    `MaxSlope` ×0,5 by dělal falešné překážky všude (asfalt 4,8 %).
  - **Hrubý štěrk**, kde robot na konci uvízl: do 1 m je `StdZ` 2× vyšší než na asfaltu. Práh
    drsnosti ×0,15 by označil 19 % jeho buněk proti 0,5 % dlažby, to ale grid nezablokuje.
    Síť z barvy bere štěrk jako cestu a hlídač uváznutí při prokluzu kol nezasáhne.
- **Rozhodnutí autora:** prahy gridu zůstávají, jak jsou, a pruh `Unknown` u robotu je přirozený
  artefakt stereo hloubky (neplatný okraj, kde se snímky dvou infra kamer nepřekrývají).
  `vid-grid-prahy-realna-data` → hotovo, viz [decisions.md](decisions.md).
- **Co dál přeměřit ze záznamů:** průzkum otevřených témat (6 agentů po oblastech a řazení podle
  přínosu) dal 10 kandidátů. Hotové jsou první dva:
  - **Hlavní bod levé D435 se nepřevrací** (nové `vid-leva-kamera-hlavni-bod`, nový příkaz
    `projekce`). `Intrinsics.Inverse()` vrací pro model bez zkreslení tentýž objekt, takže se
    převrácení v `CreateProjector` provede dvakrát a zruší. Barva levé kamery má tím paprsky
    o 2,0° svisle jinde a hloubka o −0,95° / +0,46°; ve všech záznamech od 2. 9. stejně.
    Oprava čeká na autora, protože kalibrace v `Profile` mohla být naladěná proti chybě.
  - **Střední nálezy auditu** (`gpskurz`, `motory`). `HeadVeh` je spící, kurz vozidla v žádném
    záznamu nepřišel. U prefixů `SDC2160Ex` končí posunutý řádek rámcem bez měření, ne špatnou
    hodnotou. Nesmyslné napětí (5–6 V, 16–18 V) pohltí medián hlídače baterie a rychlosti kol nad
    3 m/s jsou známá vada razítek.
- **Kurz vozidla z GPS opraven** (`prov-audit-druha-davka`, pokyn autora): `PVTMessage.HeadVeh`
  čte offset 84 místo 64 (do teď kurz pohybu). Kratší zpráva bez pole `headVeh` nesmí hlásit platný
  kurz. Převod je v `uBloxGps.VehicleHeadingFrom`; 4 nové testy, záměrná chyba (offset 64)
  zachycena, sady HAL 176 prošly. Spící vada, přijímač ten kurz dnes nehlásí; na zařízení neběželo.
- **Kola nesou ~24 % úhlové rychlosti fúze, ne ~3 %** (`lok-fuze-rucni-otoceni`, třetí bod
  průzkumu). Nový `ARBot.Analyze gyrokola` přehraje fúzi a měří podíl kol na ∫ω. Shodně vyšel
  zjednodušeným filtrem, protifaktem celého enginu i z událostí: při otáčení rukou s koly
  stojícími skončí v kurzu 23–24 % „nulového" otáčení kol (64 epizod 12. 9.; podíl je ve všech
  pěti záznamech stejný). Mechanismus: `Q` úhlové rychlosti za ~5 ms mezi měřeními je větší než `R` kol, takže
  vyhrává poslední měření. „Gyro přehlasuje kola ~30 : 1" byl informační podíl při `Q = 0`;
  opraveno v ekf-fusion.md, configuration.md, CLAUDE.md a v komentáři `SlipDetector`.
  Dopad: otočení rukou 1. 10. −19° v ∫ω, 12. 9. až −52°; zatáčky Kola 3b dohromady 120° (kola
  hlásí o 3–7 % víc otočení než tělo). Vadné je `OdoRateStd`, ne `SigmaAngAccel` — přírůstky gyra
  za jízdy dávají 0,75–2,2 rad/s², takže 2 je na horní hraně, ne nesmysl. `OdoRateStd` 0,3 srazí
  podíl na 5,9 %, 1,0 na 0,6 %. Neopraveno, rozhodne autor. Nezávislá kontrola měřidla (workflow,
  tři pohledy a ověření) našla dvě vady v třídění (otáčení na místě padalo do „stání" a stání se
  posuzovalo jen na začátku intervalu); opraveno, podíl kol se nezměnil.

## 2026-10-09

- **Okluzní pravidlo barvy změřeno** (`vid-inshadow-zahazuje-vzorky`): nový `ARBot.Analyze okluze`
  přehraje snímky a repliku smyčky integrátoru ověřuje v každém snímku proti `LastStats` (46 jízd,
  nesedí 0). Stín zahodí **45,7 %** barevných vzorků (22–97 % podle jízdy); `ColorShadowed` nadsazuje
  ~2×. Malé skvrny hypotézou nejsou (do 4 buněk 2,3 %); stín vrhá nízký rozsáhlý drsný povrch
  (tráva) blízko robotu a zahodí barvu daleko za ním, 67 % ztráty je tam, kde hloubka nedává nic.
  Stín podle výšky by ztrátu stáhl jen na ~34 %. Rozhodnutí o pravidle čeká na autora.
- **Koridor: chodník přiřazený k ulici prověřen** (`lok-koridor-chodnik-k-ulici`): replay dnešního
  `CorridorLocalizer` nad snímky z 18. 9. s provozním profilem (sedí na záznam do 2 mm), `assocwhy`,
  prevalence přes 28 záznamů, snímky. **Dnes se to stane taky** — jedna hrana s mapovou šířkou 3 m
  táhne pózu k ulici, pak se z chodníku naučí 1,3 m; únos trvá ~50 s místo 1,7 s a s krokem ≤ 0,49 m
  ho `PoseJumpDetector` nevidí, takže se neohlásí nic. Robot jel po NENAMAPOVANÉM pokračování
  chodníku (footway 437915594, dnes prohrává přiřazení jen přirážkou za podélný přesah). Druhý
  případ: Kolo4 nenamapovaná pěšinka u dlažby (šířka 3,3 → 0,67 m, 66 s na špatné ose). GPS to
  nerozezná (18. 9. stranila ulici). Opravena tvrzení z 7. 10. („R×1" je artefakt čtení,
  „jediný kandidát" jen kvůli tehdejšímu `maxedge`). **Autor téma odložil:** hlavní problém je
  chybná mapa, ta se opravovat nebude a rozumná léčba bez ní není ([decisions.md](decisions.md)).
- **Hlídač uváznutí po sloučení s dnešními commity** (`nav-uvaznuti-neohlasene`): nový stav
  `LocalMinimum` (slepý konec) bere hlídač jako „mrkev X m nedosažitelná", stejně jako dřívější
  `AlreadyAtGoal` s mrkví daleko — bez toho by hlásil „stav plánu LocalMinimum". Tím je slepý konec
  vidět i na stránce a v Trace (poznámka „stránka ani Trace stav zatím neukazují" níže už neplatí).
  Texty témat `nav-detektor-c-mrtvy` a `lp-kolize-pri-stani` srovnané se stavem po sloučení (kontrola
  kolize je teď v `PathCollision`, běžná dráha beze změny). Test 1 nový. ⚠️ Na zařízení neběželo.
  Druhá půlka téhož střetu: `AlreadyAtGoal` od 9. 10. znamená jen skutečný dojezd, kdežto hlídač ho
  u mrkve daleko bral jako slepý konec. Teď rozlišuje podle verze `LocalPlanMsg` (v4 = binárka
  s `LocalMinimum`): u nových záznamů je to dojezd (bez navigace konec jízdy, s jedoucí navigací
  nová příčina `PlanAtGoal` „plán hlásí dojezd k mrkvi"), starší záznamy dál podle dosaženého bodu.
  Přehrání 18. 9. beze změny. Testy 2 nové.
- **Údaje z BMS v telemetrickém pohledu** (`hw-bms-telemetrie`): v `TelemetryColumns` deset sloupců
  ze `BmsState` hned za motory — nabití [%], U [V], I [A] (+ nabíjení), zbývá [Ah], článek min/max,
  Δ článků [mV], teplota, ochrana (v tabulce český popis přes `BmsProtectionText`, v grafu schod;
  obecný vyčtový sloupec kombinace `[Flags]` neumí) a příznak „BMS bez měření". Zpráva bez měření
  i chybějící články/čidla dávají prázdno, ne nulu. Ověřeno buildem, testy telemetrie (39) a záznamem
  ze simulace `records/20261009-080953.rec` (12 zpráv `BmsState` za ~20 s, `ARBot.Analyze types`);
  ⚠️ v okně aplikace neproklikané (zůstává jako krok v registru).
- **Slepý konec už se netváří jako dojezd** (`lp-alreadyatgoal-lokalni-minimum`, varianta A podle
  autora): nový stav lokálního plánu `LocalMinimum` — mrkev nedosažitelná a nejbližší dosažitelná
  buňka je pod robotem. Dřív `LocalPathPlanner` takový `Partial` přepsal na `AlreadyAtGoal` bez
  ohledu na vzdálenost mrkve a `GlobalNavigator` měl detektor záseku vypnutý (18. 9. robot stál
  minuty u mrkve 7 m daleko). `AlreadyAtGoal` teď jen u `Ok`; navigace bere `LocalMinimum` jako
  platný plán, takže detektor A po `NoMotionSec` penalizuje/zavře hranu. Řízení beze změny (robot
  stojí jako dřív). `ARBot.Analyze zasek`/`nav` ho počítají jako stání. Testy Common 1 804 (3 nové),
  HAL 172, Runtime 161. ⚠️ Na HW neběželo; starší záznamy mají slepý konec pod `AlreadyAtGoal`;
  stránka ani Trace stav zatím neukazují (`nav-recovery-manevr`).
- **Smazání gridu po skoku pózy jde do Trace** (`lp-mazani-gridu-bez-stopy`): `PoseJumpDetector`
  si po skoku zapamatuje druh (posun / kurz / obojí), velikost, kolik z ní vysvětlí rychlost, `dt`
  a jestli šlo o snímek s časem pozadu; `LocalNavigator` zapíše
  „LocalNavigator: skok pozy - … [World] -> grid smazan (celkem N)" přes `PoruchaHlasic` (týž druh
  nejvýš jednou za 5 s, jiný hned). Detekce beze změny. Testy Common 1 809 (5 nových), HAL 172,
  Runtime 161. ⚠️ Na HW neběželo.
- **Kontrola kolize únikové dráhy vyjímá buňku pod robotem** (`lp-unik-kontrola-kolize-startu`):
  `LocalNavigator.PathCollides` vytažen do testovatelné `PathCollision.Collides` (beze změny chování
  běžné dráhy) a úniková dráha nově nevidí kolizi v buňce, na které robot stojí — stejné pravidlo
  jako `PlanEscape`. Dřív odtud falešné „NOUZOVE ZASTAVENI – kolize 0,00 m" a přerušený únik
  (1. 10. 3×, 18. 9. 4×). Přitom se ukázalo, že kontrola běží i ve stání (rezerva jedné buňky
  k brzdné dráze), takže se falešná kolize hlásila i u stojícího robotu; podmínka „robot stojí"
  v kódu byla mrtvá. Od `localframe=odom` má být geometrie pod robotem vzácná, zbývá prokluz kol
  a ruční přesun. Testy Common 1 815 (6 nových), HAL 172, Runtime 161. ⚠️ Na HW neběželo.

## 2026-10-08

- **Baterie (pokračování 6. 10.):** změřeno 7. 10. **3,29 V na článek** — články jsou vyrovnané,
  slabý článek jako příčina nízkého napětí z Roboteqa odpadá; zbývá porovnat svorky se stránkou
  (`hw-baterie-napeti-nizke`). Články jsou ale po ~10 letech nafouklé a se ztrátou kapacity, takže
  se mění za 4× WINA 15 Ah. Dnešní BMS je jednoduchá (vyvažuje, chrání, nic nehlásí); objednána
  chytrá **JBD-SP04S020 60 A**, k Orange Pi přes USB–RS485 (UART BMS má na pinu VCC plus baterie).
  Detail: [hardware.md](hardware.md), „Napájení — trakční baterie".
- **Návrh driveru BMS** (`hw-bms-jbd-driver`): [plan-bms-jbd.md](plan-bms-jbd.md), odsouhlasený
  autorem po částech. Jen vidět a zaznamenat, jen čtení, varování podle procent (`batwarnsoc=`)
  s návratem k napětí bez BMS; protokol (`JbdProtocol`) oddělený od driveru, aby šel otestovat bez HW.
- **Driver BMS hotový v kódu (fáze 1–3, `hw-bms-jbd-driver`)** podle
  [plan-bms-jbd-kroky.md](plan-bms-jbd-kroky.md): zpráva `BmsState` (+ `BmsProtection` s českým
  popisem) v katalogu záznamu; `JbdProtocol` (dotazy 0x03/0x04, hledání rámce včetně ozvěny
  a `0xDD` uprostřed dat, rozbor); driver `JbdBms` (jen čtení, po chybě zpráva bez měření, vlastní
  `IsError` po 3 chybách, výpadek/obnova do Trace jednou); parametr `UartBms=` (výchozí prázdný →
  BMS se nezakládá), `VirtualBms` + panel *Virtuální senzory* (nabití, proud, BMS ano/ne);
  `BatteryMonitor` varuje podle procent (`batwarnsoc=`, výchozí 20 %, hystereze 5 %), hlásí změny
  ochran, bez čerstvé BMS dál podle napětí; stránka náhledu: stav nabití, proud, články, teplota,
  kapacita, „baterie N % (práh M %) — NABÍT" a „BMS: ochrana — …". „BMS odpojila vybíjení" se
  vědomě neukazuje (s rozepnutým vybíjením nemá Orange Pi napájení). Testy Common 1 801, HAL 168,
  Runtime 161; ověřeno headless se simulovanou BMS (`batwarnsoc=90`). ⚠️ **Na zařízení neběželo** —
  BMS nedorazila, rozložení bajtů je z veřejné dokumentace (fáze 4). Telemetrický pohled údaje BMS
  neukazuje (sloupce jsou vyjmenované) → nové téma `hw-bms-telemetrie`.
  Nezávislá finální kontrola našla dvě vady, opravené s testy: (a) tichá nebo jen pomalá BMS by přes
  `Uart.ReportEx` psala do Trace každých 5 s celý zásobník `TimeoutException` (testovací port výjimku
  nehází, takže to testy neviděly) → `Uart.ReportReadTimeouts`, pro BMS vypnuté, VN100 beze změny;
  (b) nerozebratelná odpověď 0x04 zahodila i stav nabití z 0x03 → zpráva vyjde bez článků. Šest
  drobností odloženo (věrohodnost registru při hledání rámce, hlavička po zestárnutí BMS ad.).
  Testy po opravách: Common 1 801, HAL 172, Runtime 161.
- **FreeRun: naučená šířka u jedné hrany** (`mise-freerun-sirka-bez-naucene`, nalezeno 7. 10.):
  mise brala u jedné hrany jen mapovou šířku, tedy bez tagu `width` vždy 3 m (1. 10. koridor měřil
  3,69 m), ačkoli lokalizace tutéž šířku znala a `RoadWidthMapUpdater` ji propisoval do mapy.
  Teď FreeRun čte **tentýž odhad** (`CorridorLocalizer.Widths`) a naučená má přednost; sám do něj
  nepíše. První verze měla ve FreeRunu vlastní odhad — autor ji zamítl (mechanismus už běží, jen ho
  FreeRun nečetl). Při tom se našel **souběh**: odhad neměl zámek a updater ho četl z jiného vlákna;
  test, který čte právě zapisovanou cestu, bez zámku padá 3 z 3 → zámek. `FreeRunMsg` v3
  (`WidthLearned`), stránka „šířka naučená", `ARBot.Analyze freerun`. Testy Common 1 822, HAL 172,
  Runtime 161. ⚠️ Na zařízení neběželo. Detail [mission-freerun.md](mission-freerun.md).
- **Hlídač uváznutí** (`nav-uvaznuti-neohlasene`): průzkum (4 paralelní mapy + kritik) potvrdil, že
  stání nikdo neohlásí z konstrukce — detektor A se při střídání stavů plánu neozbrojí, C je mrtvý
  (`NoRoute` plánovač nevrací → `nav-detektor-c-mrtvy`), FreeRun navigaci nemá. Autor rozhodl
  (4 volby): stání při jízdě bez ohledu na stav plánu, 20 s „stojí" / 60 s „UVÁZL", jen ohlásit,
  bez výpočtu východu ([decisions.md](decisions.md)). Hotové: `StuckMonitor` (stupeň na Streamu,
  čas dat, klouzavé okno, hystereze, převažující příčina za 10 s), `StuckMsg`, `LocalPlanMsg` v4
  (vzdálenost mrkve, blokace buňky pod robotem), řádek v hlavičce stránky, sloupce telemetrie,
  `ARBot.Analyze uvazl`. Přehráno nad 50 záznamy: UVÁZL 5× (1. 10. 136 s, 18. 9. 148 + 167 s,
  Kolo4 278 s, 2. 9. 62 s), vždy oprávněně; první verze s kotvou místo okna blikala při plížení
  a hlásila příčinu podle posledního plánu — obojí opraveno podle dat. Přitom opraveno: odstup
  v tabulce stránky u plánu bez dráhy (`double.MaxValue`) a zastaralé údaje plánu. Nové nálezy:
  `lp-kolize-pri-stani`, `nav-doc-stavy-nesedi`. Nezávislá kontrola (4 pohledy, každý nález dva
  oponenti) potvrdila 4 drobné vady, opravené: FreeRun při výpadku kamer hlídač ukončil jako „jízda
  skončila" (teď „bez lokálního plánu"), telemetrie ukazovala u starých záznamů „None"/NaN a kombinaci
  hloubka+barva jako „3", koncová `StuckMsg` míchala okno s délkou epizody (teď `EpisodeSec`).
  Přehrání po opravách: tytéž epizody. Testy Common 1 850, HAL 172, Runtime 164.
  ⚠️ Na zařízení neběželo. Detail [global-navigation-runtime.md](global-navigation-runtime.md).

## 2026-10-07

- **Rozbor jízd 1. 10. 2026** (`records/test/20261001-144638.rec` Track Modřany 42 min při 1,7 m/s,
  `-152906.rec` FreeRun 10 min; binárka f848fdf, tedy ještě grid ve světě, bez `localframe=odom`,
  bez času z motorové jednotky). Dvě kola multiagentního rozboru se skeptiky; dotazy autora:
  - **Proč robot na konci stál v blokované oblasti** (`lp-uvaznuti-v-zatackach`): `RobotBlocked`
    132,5 + 42 s na volném asfaltu. Korekce koridoru (kroky 0,12–0,24 m, pod tolerancí
    `PoseJumpDetector`) posunuly pózu za 5–9 s o 1,5–1,9 m do pásu krajnice, který hloubka zapsala
    1–4 s předtím; `PlanEscape` přes geometrii nesmí (jen ze startovní buňky), východ ležel 0,5–0,9 m
    vpředu. Únik se dvakrát spustil a prohrál s korekcí. Všech 8 epizod stání té jízdy (445 s) bylo
    ve dvou 90° zatáčkách, 29 z 32 začátků úniku do 0,2 s po korekci koridoru. Hypotéza „mrkev padá
    do krajnice" vyvrácená (stála na GPS, které tam ujíždí o metry). Detail a obrázky:
    [occupancy-and-local-planning.md](occupancy-and-local-planning.md), sekce „Uváznutí na konci
    Tracku 1. 10. 2026".
  - **Proč žádný únikový manévr / vrtění na místě:** couvnutí a otočka neexistují
    (`nav-recovery-manevr`, odloženo 27. 8.), detektory globální navigace jsou při `RobotBlocked`
    odzbrojené a mise nemá timeout — a nic se ani neohlásí (`nav-uvaznuti-neohlasene`). Otočka by
    nepomohla: obsluha robotem otočila o 49° a pod půdorysem se nezměnila ani jedna buňka.
  - **Exponenciální zapomínání v gridu není a nikdy nebylo** — jen přepis novým pozorováním
    (clamp ±5), posun okna a smazání po skoku pózy; „volitelně pomalý decay" z návrhu 11. 8. se
    neimplementoval a 18. 8. byl zamítnut. Opraveny zavádějící komentáře o „krátké paměti"
    (`OccupancyGrid`, `OccupancyGridConfig`, `PoseJumpDetector`) a texty v
    [occupancy-and-local-planning.md](occupancy-and-local-planning.md) (i měřítko 0,05 místo 0,1
    a „couvání") a [map-correlation-localization.md](map-correlation-localization.md).
    Protifakt: rozpad nepozorovaných buněk geometrie s poločasem 10 s by konec Tracku vyřešil,
    30 s jen umožnil únik; únik přes půdorys r 0,3 / 0,4 / 0,6 m by našel východ ve 246 / 306 / 319
    z 319 snímků. Rozhoduje autor (`lp-uvaznuti-v-zatackach`, `lp-zapis-volna-pod-robotem` znovu
    otevřeno, protože jeho spouštěcí podmínka nastala).
- **18. 9. vysvětleno** (`lp-zasek-v-blokovane-mape` → `hotovo`): jiný jev — skutečný slepý konec
  chodníku, koridor přiřadil chodník k ulici 4,9 m vedle (`lok-koridor-chodnik-k-ulici`)
  a `AlreadyAtGoal` maskoval nedosažitelnou mrkev (`lp-alreadyatgoal-lokalni-minimum`).
- **Doměřené úkoly z jízd 1. 10.** — ověřeno na HW a uzavřeno (`hotovo`): `lok-koridor-skoky-pozy`,
  `lok-koridor-siroka-cyklostezka`, `lok-assoc-sousedni-usek`, `lok-prirazeni-hrany-chi2`,
  `nav-detektor-c-kaskada`, `mise-freerun-jedna-hrana`, `hw-gps-fixtime-rozbity`,
  `vid-segmentace-rozliseni-128`. Měřicí kroky přibyly u dalších ~20 témat (mj.
  `prov-zameskane-takty-windows`: na Pi taky, příčina je fáze časovače proti mřížce `Scheduler`u,
  dopad je latence ~100 ms; `vid-kalibrace-kamer-bias`: nerovnoběžnost hran NENÍ rozdíl yaw kamer;
  `hw-vn100-zmena-po-27-9`: −2,2 mG/°C uvnitř jízdy; `lp-regulator-kmitani-rotace`: kmitání rotace
  kleslo 6–9×, skoky rychlosti v Tracku ne).
- **Nové nálezy** (registr): `lok-koridor-slepy-v-zatacce`, `lp-unik-kontrola-kolize-startu`
  (falešné „kolize 0,00 m"), `lp-mazani-gridu-bez-stopy`, `lok-fuze-rucni-otoceni`,
  `prov-zasek-procesu-1s` (celý proces stál 1,19 s), `hw-motor-davka-po-zaseku`,
  `mise-freerun-sirka-bez-naucene`; souběžné výpadky obou D435 2,5–3,4 s (`hw-d435-vypadky-za-provozu`).
- **ARBot.Analyze** (`nast-analyze-zasek-perf`): nové `zasek`, `perf` (fáze 4
  [perf-monitoring.md](perf-monitoring.md)), `battery`, `odometer`, sdílený `LogConfig`; opraveny
  `wedge` (četl všechny snímky, rychlost 1,2 místo 1,7), `nav` (detektor C po 29. 9.),
  `corridor` (práh inlierů ze záznamu). Komentáře `Uart.cs` („timeout nikdy") a `TrackConfig`
  („zaseknutí hlídají detektory") opraveny podle nálezů. Build x64 bez chyb, testy Common 1 801,
  Runtime 158, HAL 143. ⚠️ Kódu robota se změny netýkají (jen komentáře); nic z toho na HW neběželo.
- **Další krok:** jízda s HEAD (`localframe=odom`, čas z jednotky) po téže trati v Modřanech a nad
  ní `zasek` / `localplan` v obou zatáčkách; rozhodnutí autora k `lp-uvaznuti-v-zatackach`,
  `lp-zapis-volna-pod-robotem`, `nav-uvaznuti-neohlasene`.

## 2026-10-06

- **Trakční baterie zdokumentována a vybrána náhrada** (`hw-baterie-napeti-nizke`): baterie jsou
  čtyři články WINA LiFePO4 3,2 V / 15 Ah (22 × 90 × 120 mm, 3C trvale) v prostoru
  92 × 65 × 285 mm, nabíječka pro LiFePO4 — do té doby to v repu nestálo nikde. Náhrada kus za kus
  jsou tytéž články (GWL); větší kapacita (20–24 Ah) jen zakázkovým balíkem 26650 4S6P, válcové
  20Ah CBAK mají jen 10 A trvale. **Nález:** napětí z Roboteqa nebylo v dokumentovaných záznamech
  nikdy nad 12,6 V, ačkoli 4S LiFePO4 má v klidu 13,0–13,3 V — buď odchylka měření, nebo slabý
  článek; rozhodne multimetr (balík na svorkách proti stránce, každý článek zvlášť). Detail:
  [hardware.md](hardware.md), „Napájení — trakční baterie".
- **Běžná jízda jednou rampou** (autor): zrušeno samostatné běžné brzdění — `VAR 8` ze skriptu
  jednotky 2.2, `MotorRamps.Deceleration` a `Profile.MaxDecceleration`; vše pro běžnou jízdu bere
  `Profile.MaxAcceleration` (rampy ve smyčce, brzdná obálka plánovače — pole přejmenováno na
  `LocalPlannerConfig.MaxAcceleration`, `ARBot.Analyze hold`). Zvlášť zůstává jen nouzové zastavení
  a watchdog (`VAR 9`, 1,0 m/s²). Důvod: symetrie změny rychlosti (rozhodnutí v
  [decisions.md](decisions.md)). Číselně beze změny (obě hodnoty byly 0,40). Testy Common 1 785,
  Runtime 151, HAL 143. ⚠️ Skript 2.2 je potřeba nahrát do jednotky a nouzové zastavení ověřit
  na robotu (`hw-motor-rampa-jednotky`).
- **Registr úkolů: neaktuální čekání.** Prošlo se všech 24 `ceka_na`; sedm bylo neaktuálních
  (téma čekalo na hotové, nebo hotové téma na otevřené) a odebralo se. `lp-grid-posun-pomalou-korekci`
  je `v-kodu` (léčba = výchozí `localframe=odom`, zbývá jízda na zařízení). `tools/ukoly.cs` teď
  takové čekání vypisuje jako `VAROVÁNÍ` (výstupy nerozbije) a `CLAUDE.md` ukládá dořešit je po
  každé změně stavu (pokyn autora); nad stavem před úklidem hlásí přesně těch sedm.
- **CI: nestabilní test `Gps_HlasiKurzNadZemi_KdyzRobotJede`** (spadl na Linuxu u `e70cdd5`, týž kód
  u `6f94362` prošel): závod mezi rozjezdem simulovaného robotu (`Advance(TimeBase.Now)` = rozjezd
  o nula sekund) a prvním fixem virtuální GPS — přišel-li fix dřív než ~0,3 ms, robot byl pod prahem
  kurzu 0,3 m/s. Test teď robota rozjede do plné rychlosti před startem GPS; totéž v
  `Gps_SumKurzuKlesaSRychlosti`. Dvě 15minutová selhání 5. 10. byla infrastruktura (úloha nedostala
  runner), ne kód.
- **Napětí baterie na stránce náhledu** (`prov-baterie-na-strance`, na Robotouru 19. 9. robot
  zastavil s vybitou baterií a stránka napětí neukazovala): `BatteryMonitor` (`ARBot.Common/Diagnostics`)
  jako stupeň runtime — medián 5 s (vzorky skáčou 5–17 V), hystereze 0,2 V, do Trace jen přechod;
  stránka: řádek „baterie [V]" a pod `batwarn=` (výchozí 11,6 V v údajích jednotky, 4 články LiFePO4)
  červené „baterie … — NABÍT" v hlavičce. Start mise se neblokuje (autor). Virtuální motory mají
  nastavitelné napětí (panel *Virtuální senzory*, výchozí 12,8 V místo 24 V). Testy Common 1 780,
  Runtime 154, HAL 143; ověřeno headless se simulací a `batwarn=13`. ⚠️ Na zařízení neběželo.
- **Je vidět, jestli a kam se nahrává** (`prov-zaznam-nevidet-ze-nebezi`, 17. 9. se po jízdě nenašel
  `.rec`): hláška o záznamu jde z `WireRun` až po založení souboru („ZAZNAM: beh se nahrava do …" /
  „BEZ ZAZNAMU - důvod" / „SELHAL") a je tím i v `.rec`; dřív se tiskl záměr před drátováním, jen do
  journalu. `RecordPath` i v Run, `NoRecordReason`, `RecordFailed`, `RecordBytes`; stránka má v hlavičce
  „záznam: cesta (N MB)" s rostoucí velikostí, jinak oranžově „BEZ ZÁZNAMU", červeně „ZÁZNAM SELHAL".
  Soubor, který nejde založit, už neshodí `Start`. `RecordingTarget` dělá `fsync` po založení, každých
  5 s a při zastavení (dřív jen `Flush()` do stránkové cache při `commit=120`). Testy Common 1 782,
  Runtime 156, HAL 143; ověřeno headless: čekání na misi → „BEZ ZÁZNAMU", FreeRun s `record=true` →
  cesta a MB rostou, hláška je v `.rec` i po tvrdém ukončení procesu. ⚠️ Na zařízení neběželo; proč
  17. 9. chybí běh 16:23–16:29, zůstává otevřené.
- **Ujetá dráha a průměrná rychlost mise na stránce** (`prov-ujeto-v-misi-na-strance`, přání autora):
  v hlavičce řádek „jízda: teď … m/s · ujeto … m · průměr … m/s (v pohybu … m/s)". Nový `Odometer`
  (`ARBot.Common/Diagnostics`) sčítá dráhu z **odometrické** pózy (fúzovaná skáče při korekcích);
  začátek mise = poslední vzorek − `Elapsed`, proto historie kontrolních bodů. Autor zvažoval dát
  ujetou dráhu do EKF vedle odometrické pózy — zamítnuto: `∫|v|dt` by při stání sčítal šum
  a začátek mise by fúze stejně neznala; pro rozbory by patřila spíš do `MissionMsg`. Ověření
  v simulaci našlo vadu: FreeRun měří čas od prvního snímku, tedy před první `RobotStateMsg`,
  a stránka hlásila „starší než historie" — podhodnocení se teď hlásí jen po zahození historie.
  Testy: `OdometerTests` 8, webové 96 (`WebStatus.MissionSource` je nový šev pro test).
  ⚠️ Na zařízení neběželo; headless FreeRun 19 m za 31 s sedí na půdorys.

## 2026-10-05

- **Zamítnut vizuální dojezd na QR kód** (`mise-vizualni-dojezd-na-cil`, autor): v Robotouru se
  kód ukazuje z mobilu nebo na papíře až zastavenému robotu, takže při příjezdu v obraze není.
  Téma v registru `zamitnuto`, odrážky z „Otevřených úkolů" v `robotour-mission.md`
  a `global-navigation-runtime.md` pryč, opravena věta „řešením je vizuální dojezd na QR kód".
  Rozhodnutí: [decisions.md](decisions.md).
- **Uzavřeno `mise-cil-dosazitelnost`** (autor: „už není aktuální") — téma `hotovo`: obě vady
  opravené 27. 8., dojezd na přichycený cíl z kódu nastal na Robotouru 19. 9.; nedosažitelný cíl se
  zamítne už při čtení kódu (obsluha ho ukáže znovu). Otevřené kroky (`NoRoute` za jízdy jako
  „číst znova", 15 m z dat) uzavřeny jako neaktuální, odrážky z „Otevřených úkolů"
  v `robotour-mission.md` pryč.
- **Příčná chyba sledování dráhy změřena na zařízení** (`lp-rychlostni-obalka-neridila`, poslední
  otevřený krok): nový blok v `ARBot.Analyze drive` nad jízdami 18. a 29. 9. — odchylka od dráhy
  p99 2,6–9,3 cm, nad `EdgeMarginM` 0,15 m v ≤ 0,44 % taktů, takže pásmo zůstává; robot pod
  `SafeDist` (0,19–0,70 % taktů) jen při odchylce pár mm, tedy kvůli změně mapy. Téma `hotovo`.
  Při tom nalezeno a opraveno, že `drive` přehrával regulátor napevno lichoběžníkovým profilem
  (`an-drive-pevny-profil`): u jízd od 25. 9. rekonstrukce neseděla, teď 99,7–99,9 %.
- **Držené zastavení ověřeno ze záznamů** (`lp-drzene-zastaveni-stophold` → `hotovo`): nový rozbor
  `ARBot.Analyze hold`. Ze čtyř epizod zotavení kamer dvě za jízdy (23. a 29. 9.) — brzdění rampou,
  stání za 0,27–0,35 s na 3–5 cm. Rozjezd po uvolnění ale rampou není a ukázal dvě nové vady:
  plán přišel až za 9–13 s a zastaralý regulátor mezitím točil robotem na místě −0,5 rad/s
  (29. 9. pak obsluha zmáčkla nouzové zastavení; `lp-zastaraly-regulator-toci-na-miste`), a příkaz
  rychlosti skáče bez rampy (0 → 0,57 m/s za takt), zrychlení omezuje až motorová jednotka
  (`lp-prikaz-rychlosti-bez-rampy`). Obojí čeká na rozhodnutí autora.
- **Rozhodnutí autora a oprava:** stojící robot na zastaralé dráze nerotuje — `ControlLoop` nuluje
  rotaci, když dráha zastarala, příkaz dobrzdil a kola stojí (5 nových testů; ⚠️ na zařízení
  neběželo). Skok příkazu rychlosti bez rampy je v pořádku (zamítnuto jako vada). `hold --estop`
  nad 9 jízdami: po uvolnění nouzového zastavení přijde plán za 0,05–0,4 s (po holdu 9–13 s), rozjezd
  je jinak stejný. Nové zjištění: rampa motorové jednotky je **1,04 m/s²** místo nastavených 0,40 —
  `ToUnits` počítá jednotky Roboteq `!AC`, ale `SDC2160Ex` je posílá skriptu, který je bere jinak
  (`hw-motor-rampa-jednotky`, rozhoduje autor). Rozhodnutí: [decisions.md](decisions.md).
- **Převod zrychlení pro skript motorové jednotky opraven** (autor): `MotorAcceleration.ToScriptUnits`
  (`1000·a / MaxTheoreticalSpeed`, 0,40 m/s² → 185 jednotek místo 482), `SDC2160Ex` ho používá.
  Testy HAL 138, Runtime 151. ⚠️ Důsledek: jednotka rozjíždí i brzdí pod nouzovým zastavením
  0,40 místo 1,04 m/s², brzdná dráha z 1,7 m/s ~3,6 m místo ~1,4 m — hodnota `MaxAcceleration`
  čeká na rozhodnutí autora. Na zařízení neběželo.
- **Rampy motorové jednotky zvlášť** (autor: oddělit běžnou akceleraci od nouzového zastavení):
  skript `RizeniDiffPodvozku.mbs` **2.2** — rozjezd (`VAR 1/2`), běžné brzdění (`VAR 8`), nouzové
  zastavení i watchdog (`VAR 9`, 1,0 m/s²), výchozí hodnoty ve skriptu (nula rampu nezmrazí),
  řádek `ED=`; hostitel `MotorRamps` / `IMotorControl.SetRamps`, `Profile.EmergencyDeceleration`,
  driver hlásí do Trace starý skript; simulace brzdí pod stopem nouzovou rampou. Test hlídá, že
  kopie skriptu u driveru = `.mbs` a že výchozí hodnoty ve skriptu = `Profile`. Testy HAL +5,
  Common +3. ⚠️ **Skript 2.2 je potřeba nahrát do jednotky a nouzové zastavení ověřit na robotu**;
  do té doby nenasazovat binárku s opraveným převodem. Rozhodnutí: [decisions.md](decisions.md).
- **Rozbor dvou skoků v simulaci** (`records/20261005-075416.rec`, `SyntetickyKoridor` +
  posunutá vizuální mapa, `roadwidthmap=true`, tehdy ještě `localframe=world`): póza skočila
  příčně o **0,37 m** (07:54:51.5, way 101) a **0,40 m** + 3° kurzu (07:56:14.1, way 104),
  odometrie za týž krok 0,09 / 0,03 m. Oba přesně na **prvním měření koridoru po
  `WidthNotTrusted`**: po 10 s resp. ~40 s bez příčného měření (`AmbiguousEdge`/`NoCorridor`)
  prošla celá nasbíraná odchylka (`dLat` 0,40 / −0,49 m) jedním krokem (`corridorslew=0`).
  Tatáž důvěra v šířku zároveň spustila přestavbu mapy (`RoadWidthMapUpdater`, 3,00 → 2,05 /
  2,61 m), takže v náhledu skočila i fialová cesta — pózou ale přestavba nehýbe (`mapcorr=false`).
  Oba skoky jsou správně v soustavě navigační mapy (přepočet z tabulky posunů `…Posunuty.osm`);
  `ARBot.Analyze nav` je nehlásí, práh má 0,5 m. Neprověřeno: way 101 (3 m) změřena na 2,0 m;
  kurz na západním konci při otáčení na místě ujede až o 14°.
- **`localframe=odom` je VÝCHOZÍ** (pokyn autora, `lp-grid-odometricka-soustava`): ve `world`
  by tytéž skoky posunuly grid i plán. `world` vrací původní chování. ⚠️ Na zařízení neběželo.
- **Proč graf rychlostního profilu ukazuje 0,6–0,9 m/s a robot jede 0,1** (`20261005-124937.rec`,
  12:50:42, zúžení 1 m): graf kreslí obálku occupancy plánovače, regulátor (`PathResult`) k ní přidá
  strop rohů — a plán v pásu `d ≥ SafeDist` širokém ~0,2 m „schoduje“ po buňkách 45°. Totéž ve
  `world`, s odometrickou soustavou to nesouvisí. Nové téma `lp-schody-v-uzine-regulator-brzdi`.
- **Druhý průchod vyhlazování s poctivým časem rohů** (`smoothcorners=`, výchozí true,
  `lp-schody-v-uzine-regulator-brzdi`): autor zvolil „vyhlazování s tolerancí", ale přehrání plánovače
  nad gridem ze záznamu ukázalo, že tvrdý odstup zkratku nezamítá — zamítala ji časová kontrola bez
  rohů a rampa vázaná na vjezdovou rychlost. `LocalPathPlanner.MergeCorners` proto nad výsledkem
  prvního průchodu slučuje uzly do úsečky jeté nejvyšší rychlostí pod obálkou, když je rychlejší než
  lomená čára včetně rohů (`PathPlanner.CornerSpeed`, nově sdílený; čas se zrychlením za rohem).
  Dvě slepé uličky chytily testy: rohy nad buňkami A\* (trestaly každou šikmou dráhu — skvrna)
  a čas bez zrychlení / strop minimem celé úsečky (jízda kolmo ke zdi). Nad gridem ze záznamu
  15 → 4 uzly, `VLimit` min 0,03 → 0,38 m/s; A/B simulace (130 s, cíl za zúžením) dojezd v okně
  30–40 s proti 50–60 s, odstup p50 0,427 proti 0,474 m, nikde pod `SafeDist`. Testy Common 1 766,
  Runtime 151, HAL 133. ⚠️ Na HW neběželo. Rozhodnutí: [decisions.md](decisions.md) 5. 10. 2026.

## 2026-10-04

- **Lokální vrstva v odometrické soustavě — fáze 2 `lp-grid-odometricka-soustava`** (v kódu,
  výchozí dál `world`): parametr `localframe=world|odom` nastaví `LocalNavigator` i `ControlLoop`
  (grid, plán a regulátor dostanou `RobotState.InFrame`). Světový cíl se převádí u každého snímku
  transformací v jeho čase (korekce = skok cíle, ne posun překážek); FreeRun posílá mrkev rovnou
  v lokální soustavě (`ILocalGoalSink.SetLocalGoal`), aby mezi snímkem a cílem neprotekla korekce.
  `OccupancyGridMsg` v2 a `LocalPlanMsg` v3 nesou soustavu + transformaci do světa, `InWorldFrame()`
  (grid převzorkovaný nejbližším sousedem) používá web, World pohled, korelátor (`EvidenceCloud`)
  i `ARBot.Analyze` (`RecordFile`; `drive` přehrává regulátor v soustavě plánu). Testy Common 1 775,
  Runtime 151, HAL 133; simulace FreeRun 40 s `world` / `odom`: proti pravdě stejně (−0,462 / −0,444 m,
  cíl −0,5), v `odom` plány 100 % `Ok`, transformace se korekcemi mění o desítky cm a grid na webu
  sedí. **Další krok:** jízda na zařízení s `localframe=odom`, pak rozhodnout výchozí. ⚠️ Na HW neběželo.
- **Odometrická póza ve fúzi — fáze 1 `lp-grid-odometricka-soustava`** (v kódu, nikdo ji zatím
  nepoužívá): `AsyncFusionEngine` nese v každém checkpointu (uzel i báze) `OdomPose` — integrál
  `v`, `ω` předchozího posteriorního stavu týmž vzorcem jako predikce, mimo `P` a mimo update;
  `Prune` ji zapeče do báze, out-of-sequence ji přepočítá, `InitializePosition/-Heading` ji
  nepřeruší (rozhodnutí autora). Ven v `RobotState.OdomX/OdomY/OdomTheta` (+ `OdomToWorld()`)
  a v `RobotStateMsg` **verze 2**; telemetrie `odom X/Y/theta`, `korekce posun/kurz`. 14 testů
  (`OdomPoseTests`); Common 1 758, Runtime 151, HAL 133, golden replay porovnává i odometrii.
  **Změřeno** (`fusionreplay` blok 10, tři jízdy 25. a 29. 9.): obsah gridu se dnes korekcemi
  posouvá proti robotu za 5 s p50 0,1–0,2 m (to je ale řádově drift odometrie, 2–5 % dráhy),
  **p99 1,4–2,1 m a max až 4,3 m** (skoky, hlavně od koridoru), pootočení p90 0,9–2,4°. Únik
  korekcí přes rychlosti do odometrické pózy ~1 % (p90 ≤ 9 mm za 10 s) — pojistka s vynulovanými
  řádky zisku na těch jízdách potřeba není. **Další krok:** posouzení autorem, pak fáze 2
  (`localframe=`). ⚠️ Na zařízení neběželo (do záznamu se dostane s příští binárkou).
- **Přiřazení hrany posuzuje všechny hrany, ne 4 nejbližší úseky** (návrh autora, `lok-assoc-velka-sigma-soubezna-ulice`
  → v kódu). Úseky se řadily podle vzdálenosti k úsečce a pevná 4 v husté síti vyřadila soupeře,
  kvůli kterému má vyjít „nejednoznačné". Teď χ² přes všechny průjezdné hrany
  (`RoadNetwork.EdgesWithin`, `assock=0`; 1–16 = staré chování pro A/B), slučování na hypotézy
  zůstává (sousední úsek rovné cesty má za uzlem přesah jen desítky cm). 3 nové testy; Common 1 744,
  Runtime 151, HAL 133. Přeměřeno offline nad 23 jízdami (`assocwhy --k=0` proti `--k=4`): špatných
  přiřazení −145, správných −152 (→ nejednoznačné). Nový projev: když blízké cesty vypadnou na směru,
  vyhraje sama vzdálenější (29. 9. +33, 23. 9. +6) — limit 4 dřív fungoval jako skrytý strop
  vzdálenosti. Rozhodnutí: [decisions.md](decisions.md); tabulka [map-correlation-localization.md](map-correlation-localization.md).
  ⚠️ Na zařízení neběželo.
- **`lp-grid-odometricka-soustava` — dva předpoklady opravené z dat:** odometrie chodí ~91 Hz,
  ne předpokládaných 20 Hz (odhad úniku korekcí přes rychlosti je tím konzervativní), a
  `SlipDetector` se nikde nevolá, takže prokluz odometrii nevyřazuje. Doplněno, že drift
  odometrické pózy v záznamech před nahráním skriptu 2.1 nese bias rychlosti z kol +1,9 %.
- **Prokluz kol fúze nepozná** (postřeh autora): měřená kola jsou hnaná a ve zpětné vazbě, takže
  sledují rampu příkazu bez ohledu na trakci — proto `SlipDetector` (práh na zrychlení kola) nemá
  smysl a nevolá se. Prokluz jde poznat jen proti nezávislé referenci; otáčení hlídá gyro (~30 : 1
  nad koly), dopřednou rychlost ale určují kola ~300 : 1 nad GPS, takže ustálený prokluz proteče do
  pózy celý. Zapsáno do [ekf-fusion.md](ekf-fusion.md), komentáře `SlipDetector` a tématu
  `lp-grid-odometricka-soustava`.

## 2026-10-01

- **Zamítnuto `vid-segmentace-pravda-d435`** (autor): tvrzení, že testovací sada segmentace je
  z jiné kamery, bylo chybné — robot jezdí se stejnými kusy D435 jako ARBot2. Sada se liší jen
  scénami a obdobím, nová anotovaná sada se pořizovat nebude. Opraveno i
  v [semantic-segmentation.md](semantic-segmentation.md). **Rozhodnutí:** [decisions.md](decisions.md), 1. 10. 2026.
- **`vid-inshadow-zahazuje-vzorky`**: nejdřív změřit nad skutečnými záznamy (číslo ze 14. 8. je
  ze simulace); stín podle výšky překážky by byl výpočetně zanedbatelný.
- **`vid-kalibrace-kamer-bias` upřesněno** (s autorem): chyba yaw kamery se při otočce překlápí
  jen u polohy vzdálených bodů, ne u kurzu — tam je na jedné cestě nerozlišitelná od pootočené
  hrany mapy. Rozliší to víc cest různých směrů, GPS stopa proti azimutu hrany a nerovnoběžnost
  levé a pravé hrany. Data z Robotouru 19. 9.; kroky v registru přepsané.
- **`lok-skok-pozy-nedetekce` změřeno a opraveno v kódu.** `PoseJumpDetector.Check` při snímku
  s časem pozadu skok nekontroloval a spolkl ho. Nový blok 7 `ARBot.Analyze fusionreplay` (póza
  v čase snímku v pořadí streamu, starý a nový detektor vedle sebe) nad Kolem 3b a 4: s časem
  pozadu chodí **22–23 % snímků**, téměř jen z pravé kamery; spolknutá byla **3 mazání gridu
  z 31**, všechna na skutečných skocích 0,55–0,98 m, a oprava žádné zbytečné nepřidala. **Grid se
  ale při skocích většinou mazal** (14/14 a 8/10 skoků i postaru, potvrzují to propady ve
  snapshotech `OccupancyGridMsg` ze skutečné jízdy), takže pozorování z 19. 9. tahle díra
  vysvětluje jen zčásti. Oprava: kontrola s `|dt|` (`CheckBackwardTime`, false = staré chování
  pro A/B), 4 nové testy, Common 1 732 zelených. ⚠️ Na zařízení neběželo.
- **`lok-fuze-poza-pred-koly`: příčina nalezena — razítka odometrie.** `SDC2160Ex` razítkuje vzorek
  na začátku čtení a rychlost počítá jako `Δenkodér / Δrazítko`; řádky chodí v dávkách (vzor
  12 / 12 / 9 ms), takže vzorek po krátkém intervalu hlásí 1,33× víc. Integrál „zpětně" to vyruší
  (enkodéry = 1,000), EKF ale měření drží dopředu a dráhu nadsadí o **1,85–1,92 %** (čtyři jízdy
  25. a 29. 9.). GPS ani koridor to nejsou (rozklad přehráním s vypínanými zdroji, `fusionreplay`
  blok 8). Výběr oken v `posegps` (podmínka na poměr pózy a kol) to nadsazoval jen o ~0,005 —
  `posegps` teď tiskne i čísla bez něj. Protifakt: rychlost z enkodérů přes 3 vzorky (~33 ms) dá
  1,0004–1,0022. Detail [ekf-fusion.md](ekf-fusion.md), měřidlo `fusionreplay` bloky 8 a 9.
- **Léčba v kódu: čas z motorové jednotky** (rozhodnutí autora, okno ve fúzi se nedělá —
  [decisions.md](decisions.md)). Skript Roboteq (`Src/RoboRun/RizeniDiffPodvozku.mbs`, verze 2.1;
  napoprvé se změna omylem dostala jen do kopie v komentáři driveru — primární je `.mbs`, autor)
  posílá před telemetrií `T=<ms>` (modulo 10⁹),
  `SDC2160Ex` z něj bere interval pro rychlost kol i razítko; převod na `TimeBase` dělá nový
  `DeviceClock` (minimum `příchod − čas jednotky`, stoupání omezené driftem, resync po restartu).
  `MotorStateBase` verze 4 (`DeviceTimeMs`), blok 9 `fusionreplay` ho umí vyhodnotit. Testy
  HAL 133 / Common 1 741 / Runtime 151, build celého řešení i Headless pro `OrangePI`.
  ⚠️ **Skript se musí nahrát do jednotky** (cesta nouzového zastavení) a vyjet; odsimulované je
  jen parsování a převod hodin, ne chování skutečné jednotky (že časovač běží po 1 ms a smyčka
  po 11 ms, je odvozené z průměru intervalů 11,002 ms).
- **`lok-kompas-sigma-podlaha` uzavřeno: A/B podlahy a škrcení kompasu změřeno offline.** Nový
  `ARBot.Analyze compassab` (příprava `fusionreplay` vytažená do sdíleného `Prepare`) nad 16 jízdami
  18.–29. 9.: zabírá jen kombinace 5° + 1 Hz (škrcení samo ≤ 0,2°, podlaha sama ≤ 0,3°, jen 18. 9. ~0,9°); kde je kompas vedle,
  chyba kurzu proti nezávislému směru posunu GPS polohy klesne na 25–45 % jeho biasu, kde je
  v pořádku, je to skoro neutrální. Táhne GPS kurz, koridor přidá nejvýš ~0,7°. Zbytek do 4° —
  dál cílem bias jako stav EKF. Tabulka [ekf-fusion.md](ekf-fusion.md).
- **`lok-koridor-pricna-brana` přeměřeno a uzavřeno** nad `20260917-160558.rec` (poslední jízda
  s bránou): bez brány Ok 16 → 73, χ² vítěze p50 0,91 / p90 6,61; s tehdejší konfigurací (bez
  limitu kroku) to ale udělalo skok 3,65 m a pózu 11 m od sítě, s dnešními pojistkami skoky zmizely.
  **Nový nález `lok-assoc-velka-sigma-soubezna-ulice`:** s neomezeným odstupem hrany a σ polohy
  ~7,5 m bere přiřazení souběžnou ulici 24,5 m od GPS (s limitem 8 m 0,17 m); v Modřanech se to
  neděje (σ pod 1 m, souběžná ulice není). `fusionreplay` blok 2 tiskne u přijatých cyklů χ²,
  odstup, σ polohy a |GPS − osa vítěze|. Detail [map-correlation-localization.md](map-correlation-localization.md).
- **Konkrétní případ souběžné ulice na mapě** (dotaz autora, jak může projít cesta 14 m daleko):
  nový výpis `fusionreplay --dumpassoc= --svg=`. Tři nejbližší hrany (spojky napříč) vyřadilo
  veto azimutu podle **rozbitého kurzu** (kompas 17. 9. +61°), vyhrála čtvrtá — jižní ulice — bez
  soupeře; severní ulice by dala Ambiguous, ale `assock=4` počítá segmenty a do kandidátů se
  nevešla. Téma `lok-assoc-velka-sigma-soubezna-ulice` přepsáno, obrázky
  `doc/media/assoc-prirazeni-20260917-160711-*.png`.

## 2026-09-30

- **Brána inlierů koridoru v procentech řádků** (`vid-segmentace-rozliseni-128` → v kódu, rozhodnutí
  autora): `corridorinliers=` a nový `corridorsingleinliers=`, obojí 10 % řádků pravděpodobnostního
  obrazu (síť 13 bodů, plný snímek 48, účinně ≥ 3); `corridormininliers=` zanikl, profil
  `pi-provoz.cfg` přepsán. `CorridorFinder.Find(…, probRows)` a `CorridorSource` bere výšku ze
  snímku; bez ní (testy, offline reporty) platí absolutních 25. `probres` má blok s procentní
  branou: histogram na plném a zmenšeném snímku teď dává totéž, síť v Modřanech 29. 9. Ok
  1,6 → 14,8 % a 0,4 → 7,2 % (25. 9. 29,6 → 56,5 %), na Hviezdoslavově ~24 → ~29 %. Simulace (FreeRun 75 s v headless,
  brána 48 bodů) netrpí: 96,5 % Ok proti 95,5 %. 6 nových testů; testy 1 725 / 151 / 129, build
  x64 i OrangePI. ⚠️ Na zařízení neběželo. **Rozhodnutí:** [decisions.md](decisions.md), 30. 9. 2026.
- **Kamery na USB 2.0 po bootu → uzavřeno** (`hw-kamery-usb2-po-bootu`, autor: od 2. 9. se
  neopakovalo a starty na baterii v principu proběhly při testech v terénu). Doloženo záznamy: všech 27 jízd 12.–29. 9. má snímky z obou D435 s barvou
  i hloubkou (na USB 2.0 by nejely obě), připojení v záznamu vždy `USB 3.2`, hláška o USB 2 nikde.
  Příčina neurčena; návrat by ohlásil `UsbLinkCheck`.
- **Růst paměti při marném dotazu na kameru → uzavřeno** (`hw-d435-query-pamet`, autor: od 6. 9.
  se neopakovalo). Sérii selhání dnes ukončí supervizor zotavení po ~15 dotazech a T265 se od 26. 9.
  nehledá. Vědomě ponechané riziko: po vzdání zotavení se kamera ptá dál 1×/s bez konce; backoff
  ani paměť procesu v `PerfMsg` autor nechce.
- **Hledání odpojené T265 → uzavřeno** (`hw-t265-odpojena-natrvalo`): T265 se od 26. 9. nezakládá.
  Záznamy: hlášek o T265 bylo v jízdách 14.–25. 9. 128–1 198 na záznam, od binárky `8587ff65`
  (27. a 29. 9.) nula.
- **Hlášky ze startu runtime jsou v záznamu** (`nast-hlasky-startu-do-zaznamu` → hotovo): most
  `Trace` → záznam se v `WireRun` zakládá a zapojuje hned za `WaitReady`, ne až po založení stupňů;
  verze a konfigurace jdou první, řádky z drátování čekají ve frontě mostu. V headless simulaci je
  v `.rec` všech 13 hlášek z drátování (mapa, počáteční póza, co se nezaložilo, brány koridoru,
  `mission=freerun: …`), které dřív šly jen na konzoli. Nový test; testy Common (most) a Runtime
  151 zelené, build OrangePI.
- **RANSAC je seedovaný** (`lok-ransac-nedeterministicky` → hotovo): `RANSAC<T>.Seed` (výchozí
  pevné, `null` = staré chování), generátor se zakládá při každém výpočtu, koridor bere
  `CorridorConfig.RansacSeed`. Tentýž vstup = tentýž koridor, replay hranové lokalizace je
  reprodukovatelný (dva běhy `corridorfit` nad `20260918-154028.rec` se liší jen časem na dvojici).
  `corridorfit --rep=` mění semínko v každém opakování, takže rozpětí dál měří citlivost na
  losování. 2 testy; testy 1 728 / 151, build OrangePI.
- **Náklon mimo fúzi — opraven zastaralý popis** (`lok-ekf-pitch-roll-stav`, upozornil autor):
  `IMUState` nese identitu zdroje už od 4. 9. (`Name`), registr, `ekf-fusion.md` i komentář
  v `ControlLoop` tvrdily opak. Smyčka ji ale nepoužívá (bere poslední došlé IMU); dnes nehrozí,
  zakládá se jen VN100. Otevřené zůstává obcházení fúze. Kód se neměnil (jen komentář).
  Mezikrok „brát náklon jen z IMU s absolutním kurzem" se rozepsal a na pokyn autora vrátil:
  náklony půjdou do EKF spolu s odhadem chyb senzorů (`lok-bias-senzoru-jako-stav-ekf`, nový krok).
- **Póza 12 m vedle cesty po zatáčce → uzavřeno** (`lok-koridor-noedge-po-zatacce`, autor): obvod kola
  opraven (29. 9. potvrzeno 0,999), 8m brána zrušená; podlaha χ² přiřazení zůstává.
- **Panel Konfigurace, mazání klíčů při uložení → hotovo** (`nast-panel-konfigurace-mazal-klice`):
  autor potvrdil, že uložení z panelu je v pořádku.
- **VN100 s běžící HSI po startu → hotovo** (`hw-vn100-hsi-run-ve-flash`): senzor srovnán (autor),
  `vnprobe.sh` 28. 9. četl registr 44 `0,1,5`.
- **Externí audit bezpečnostní vrstvy řízení → hotovo** (`prov-audit-bezpecnost-rizeni`): opravy
  K1/V1/K2/K3/V3 z 15. 9. autor ověřil na zařízení.
- **Půdorys náhledu se zónami → hotovo** (`prov-pudorys-umysl-a-zony`): autor potvrdil, že zóny
  o dojezdovém poloměru jsou na stránce na zařízení vidět.
- **Timeout jízdy k místu Tracku → hotovo** (`mise-track-timeout-delka-useku`): vypnutý timeout
  (26. 9.) autor ověřil na zařízení.
- **Pomalý FreeRun → hotovo** (`mise-freerun-pomala-mrkev-blizko`, autor: ověřeno OK). FreeRun 29. 9.
  s `freerunlook=5`: příkaz p50 1,67 m/s (25. 9. 0,81), rychlost fúze p50 1,49 m/s.

## 2026-09-29

- **Zamítnuto `nav-uzavreni-hran-pres-restart`** (autor): každý běh jede s čistou mapou, uzavřené
  hrany ani korekce lokalizace se přes restart nepřenášejí. Hranu mohla uzavřít umělá překážka,
  která příště nebude. **Rozhodnutí:** [decisions.md](decisions.md), 29. 9. 2026.
- Komentář u `Profile.WheelRadius` už neopakuje hodnotu koeficientu stlačení pneumatiky (uváděl
  0,94, v kódu je 0,923).
- **Délka trasy k cíli se měří od robotu** (`nav-delka-trasy` hotovo): `Router.Plan(from, out
  remainingM)` bere z první hrany jen část před robotem (`1 − t`, u obrácené orientace `t`).
  Dosud byla na startu nadhodnocená až o jednu hranu. Platí pro „zbývá do cíle" v `GlobalNavMsg`
  i pro délku ze zkoušky dosažitelnosti (Track, Robotour). 3 nové testy (oba směry jízdy,
  zpráva navigátoru), zpřísněn `Probe_GoalBehindRobot_IsReachable` (±25 m → ±1 m). Testy
  1 686 / 148 / 129; jediný pád `DeploySkriptyTests.SkriptyKonciPriPrvniChybe` na
  `deploy/spitest.sh` (commit `886e599`, bez `set -euo pipefail`) s touto změnou nesouvisí.
- **`nav-phi-obracena-hrana` ověřeno na robotu** (autor): testovací jízdy po Hviezdoslavově po
  opravě z 20. 9. prošly trasu s odbočkami bez penalizace správných cest. Záznamy nejsou v repu,
  `ARBot.Analyze nav` nad nimi neběžel. Zbylý krok o jitteru pózy v okně detektoru B je teď
  samostatné téma `nav-detektor-b-jitter-drahy`.
- **Ujetá dráha detektorů A a B bez skoků pózy** (`nav-detektor-b-jitter-drahy` → v kódu): krok je
  `min(|Δpóza|, |v|·dt)` s rychlostí ze stavu fúze (`GlobalNavigator.Step` dostal rychlost).
  Skoky pózy z korekcí už neplní okno B při stání a A je nebere jako pohyb; `|Δpóza|` ohraničí
  krok po výpadku zpráv. Odometrie kol zamítnuta kvůli prokluzu v písku (autor). 4 nové testy,
  dva z nich na starém chování padají. Testy 1 690 / 148 / 129, jediný pád dál `spitest.sh`.
  ⚠️ Na zařízení neběželo. Detail: [global-navigation-runtime.md](global-navigation-runtime.md).
- **Korelace occupancy gridu s mapou odložena celá** (autor): 7 otevřených a „v kódu" témat
  (`lok-korelace-gridu-s-mapou`, `-sigma-nepoctiva`, `-tri-podminky-naostro`, `-dekorelacni-cas`,
  `-eskalace-bez-shody`, `lok-tight-axis-angle-vychylena`, `lok-mapcorr-tvrdy-gate`) je
  `odlozeno`. Důvodem zastavení bylo, že cykly korelace nejsou nezávislé, protože sousední cykly
  korelují z téhož nahromaděného oblaku bodů; lokalizaci podle cesty dělá koridor. Poznámka i v hlavičce [map-correlation-localization.md](map-correlation-localization.md).
- **A/B podlahy kompasu (`lok-kompas-sigma-podlaha`) se udělá offline** (autor): dvě varianty
  fúze nad toutéž jízdou přes `ARBot.Analyze fusionreplay`, ne dvě jízdy. Bias kompasu se mezi
  běhy liší o ~2°, tedy řádově o tolik, kolik má podlaha změnit. Kroky v registru přepsané
  (rozšířit `fusionreplay`, pustit nad záznamy z 18. 9., 27. 9. a pozdějšími).
- **Rozbor jízd 29. 9. v Modřanech nad čtyřmi pozorováními autora** (`records/test/20260929-150844.rec`
  Track 430 s, `-151634.rec` FreeRun 395 s; mapa `OSM/modrany2.osm`).
  (1) **Obvod kola sedí**: kola / tětiva GPS na přímých úsecích 0,999 v obou (n = 58 a 28), úkol
  `lok-odometrie-obvod-kola` uzavřen. Vedlejší nález: **póza ujede o 1,1 % víc než kola**
  (tětiva pózy / tětiva GPS 1,011), měřidlo kol je v pořádku, příčina ve fúzi neprověřená
  (`lok-fuze-poza-pred-koly`).
  (2) **Korekce z koridoru opravdu nešly — kvůli nejednoznačnosti, ale ne s jinou cestou:**
  `AmbiguousEdge` 51 / 33 % cyklů a druhým kandidátem je v 99 % **úsek téže cyklostezky**
  46–51 m daleko. Příčná poloha se bere z nekonečné přímky úseku, takže ohyb ~1,7° dá v té
  vzdálenosti osu o metr vedle a při podlaze 3 m je to remíza. Póza mezitím ujela příčně o 10
  a 16 m. Protifakt s podélným přesahem v χ² srazí nejednoznačnost na desetinu a vybraná cesta
  sedí na GPS v 99,9 / 94,6 % (`lok-assoc-sousedni-usek`, nový `ARBot.Analyze assocwhy`).
  (3) **Šířka se nenaučila, protože nebylo z čeho**: oboustranný koridor jen 1,6 / 1,2 % snímků
  (a jeho šířky převážně nesmysl), do přiřazení došlo 89 a 20 cyklů. Nejednoznačnost to ještě
  zhoršila, ale sama by to nespravila (`lok-koridor-siroka-cyklostezka`).
  (4) **Mrkev v kolmém průmětu**: `RouteCarrot` bere hranu čtverce ±5,9 m kolem pózy, a když je
  póza od trasy dál, vrátí kolmý průmět; v Track ~100 s (odstup 6,5–9 m), z pohledu robotu kolmo
  za okraj cesty. Stav přitom zůstal `Driving` (práh `OffRoute` je 15 m) a detektor B pak zavřel
  celou cyklostezku (`nav-mrkev-kolmy-prumet`).
  Kód runtime se neměnil; léčba (2) a (4) čeká na rozhodnutí autora. Přibylo jen měřidlo
  `assocwhy` v `ARBot.Analyze`.
- **Nejednoznačnost přiřazení je regrese z 26. 9. a je opravená** (`lok-assoc-sousedni-usek` → v kódu).
  Úseky téže cesty 50 m daleko držel do 26. 9. mimo kandidáty limit `MaxEdgeDistanceM` 8 m
  (s ním sedí přepočet na starší záznamy 99,6–99,9 %). Léčba podle autora: **podélný přesah za
  konec úsečky do χ²** (`assocfloorlong=3`, 0 = nepočítá se), limit zůstává ∞. Nad 8 záznamy
  (Modřany, Hviezdoslavova, Robotour Kolo 3b/4) je přiřazených cyklů 2–30× víc, nově přiřazené
  leží u GPS v 99,6–100 %, dnes přiřazené změnily cestu jen v 9 cyklech 27. 9. (GPS nerozhodne).
  Skutečný `EdgeAssociator` dává tentýž verdikt jako měřidlo ve 100 %. Testy 1 705 / 148 / 129
  (jediný pád dál `spitest.sh`), build x64 i OrangePI. ⚠️ Na zařízení neběželo.
  **Rozhodnutí:** [decisions.md](decisions.md), 29. 9. 2026.
- **Mrkev se měří od kolmého průmětu robota na trasu** (`nav-mrkev-kolmy-prumet` → v kódu). Čtverec
  pro hledání mrkve v `RouteCarrot` je vystředěný na průmětu, ne na robotu: na trase beze změny,
  mimo ni leží mrkev půl mapy před průmětem a robot k trase najíždí šikmo (odstup 9 m: 57° místo
  90°) a postupuje. Platí i nad `OffRouteMaxM` — návrhová výjimka „nejbližší bod trasy“ se ruší
  (autor: mrkev má táhnout k cíli). 5 nových testů, 4 na starém kódu padají; testy 1 710 / 148 / 129
  (jediný pád dál `spitest.sh`), build x64 i OrangePI. ⚠️ Na zařízení neběželo.
  **Rozhodnutí:** [decisions.md](decisions.md), 29. 9. 2026.
- **Oprava φ z 20. 9. změřena nad záznamy** (`nav-phi-obracena-hrana`): přes sedm jízd s globální
  navigací 23.–29. 9. (Modřany, Hviezdoslavova 27. 9.) roste φ při jízdě po trase v 0–9 % 2s oken
  proti 46 / 57 % v Robotour Kolo 3b / 4. Zbylých 5 poplachů detektoru B má jiné příčiny: skok pózy
  o 157 m při startu GPS (27. 9., to řeší dnešní `min(|Δpóza|, |v|·dt)`), póza se od cíle skutečně
  vzdalovala nebo sjížděla z trasy u zablokovaného plánu, a mrkev v kolmém průmětu (29. 9.).
  Nový nález: **kaskáda detektoru C** 25. 9. — při 22,8 s `RobotBlocked` zavřel 15 hran téže
  cyklostezky za 21 s, až 78 m od robotu (`nav-detektor-c-kaskada`).
- **Detektor C nepočítá `RobotBlocked`** (pokyn autora, `nav-detektor-c-kaskada` → v kódu): série
  selhání je jen `NoRoute`, `RobotBlocked` ji vynuluje jako `EscapingBlocked`. 2 nové testy (oba na
  starém kódu padají); testy 1 712 / 148 / 129 (jediný pád dál `spitest.sh`), build OrangePI.
  Robota v blokované buňce vyprošťuje únikový manévr, který se zkouší každý cyklus plánování
  (25. 9. po 22,8 s `RobotBlocked` cestu ven našel). Na zařízení neběželo.
- **Hranová lokalizace přeměřena nad jízdami 29. 9.** (`lok-koridor-hranova-lokalizace`,
  `fusionreplay` dostal `--set=klíč=hodnota`, protože robot jel ještě s nejednoznačností
  přiřazení): s `assocfloorlong=3` je póza od osy sítě p50 0,25 / 0,59 m proti 1,75 / 4,85 m bez
  korekcí, příčně od GPS 1,49 / 0,62 proti 2,73 / 5,08 m (p90 2,0 proti 6,7 / 10,4). Podélná chyba
  je po opravě obvodu kola 1–2 m a s / bez se liší jen v řádu chyby GPS. Skutečný výpadek koridoru
  (Track po první minutě) ukázal, že s `gpsposstd=30` póza na GPS nespadne: 1,8 → 9,7 m za 6 min.
  Oba otevřené kroky tématu uzavřeny. ⚠️ S `assocfloorlong=3` na zařízení neběželo.
- **Skoky pózy s limitem kroku přeměřeny** (`lok-koridor-skoky-pozy`): 12 jízd s `corridorslew=0.5`,
  limit zasahuje, skoky jsou menší a řidší, ale zbyly a **všechny je dělá koridor** (nový blok 5
  `fusionreplay`: skoky S proti BEZ). Blok 6 (posun aktuální pózy jedním odesláním) našel dva úniky:
  (a) čas fixu jde ve 22–26 % zpráv o 10–20 ms zpět (dvě kamery) a `VydatMerenie` / `LimitDt` to
  berou jako seek — škrcení se obejde a limit dostane strop 1 s, takže dvě odeslání v jednom intervalu
  dají kolmý skok ~0,7 m; (b) limit hlídá jen krok podél osy měření, podél hrany se póza posune přes
  vazbu v kovarianci až o 4 m jedním měřením (po inicializaci z GPS).
- **Oba úniky opraveny** (pokyn autora, `lok-koridor-skoky-pozy` → v kódu): malý skok času zpět už
  není seek (`corridorseekback=1`), limit hlídá i normu posunu polohy (`MaxPositionStep`,
  `corridorposlimit=true`, i u měření kurzu). Přehrání 7 jízd: skoků od koridoru 0, přesnost stejná
  nebo lepší. 8 nových testů, testy 1 719 / 148 / 129, build OrangePI. ⚠️ Na zařízení neběželo.
  V `config/pi-provoz.cfg` nastaveno výslovně `corridorseekback=1` a `corridorposlimit=true`
  (pokyn autora; jsou to i výchozí hodnoty). **Rozhodnutí:** [decisions.md](decisions.md), 29. 9. 2026.
- **Krok „měřidlo `K_eff` podceňuje“ vyvrácen** (`lok-koridor-skoky-pozy`): čtyři dílčí skoky
  z Kola 3b 14:25:05 jsou čtyři samostatná měření koridoru, každé s vlastním krokem (2,45 / 1,63 /
  1,04 / 0,61 m podle `fusionreplay` bloku 6), ne jeden krok 5,83 m rozložený fúzí. Okno 50 ms
  v `corridorstd` měřilo správně; volbu `corridorslew` jde dnes zkoušet přímo `fusionreplay --set`.
- **CI znovu zelené: `deploy/spitest.sh` má `set -euo pipefail`** (padal na něm
  `DeploySkriptyTests.SkriptyKonciPriPrvniChybe` od `886e599`). Úklid dočasného souboru přes
  `trap … EXIT`, aby proběhl i při konci chybou. Vedlejší zisk: při nedostupném `/dev/spidev0.0`
  skript dřív v nekonečné smyčce vypisoval chyby, teď skončí hned s kódem 1 (ověřeno podstrčeným
  zařízením). Na Orange Pi znovu nespouštěno.
- **Jízdy 29. 9. z pohledu VN100, FreeRun a kamer** (doplnění k rozboru výš, jen registr).
  (1) **Blok 6 `vn100` odpověděl** (`lok-freerun-kurz-staci-na-zapad`): filtr VN odečítá v ose Z
  ~1 °/s a kompenzované gyro proti GPS kurzu sedí na ≤ 0,07 °/s, takže offset má syrové gyro
  a VPE ho odhaduje správně. Sloupec „syrové gyro ve stání“ je nepoužitelný (stání jen podle
  proudu motorů). (2) **Mezi 27. a 29. 9. se změnil stav VN100** (nové `hw-vn100-zmena-po-27-9`):
  `|B|` 0,461 / 0,467 proti 0,494–0,505 G, `IMU yaw − GPS kurz` −5,5 / +10,8° proti −3 až +1°,
  senzor 47–54 °C proti 28–36 °C. Na robotu se podle autora nic neměnilo (LED pásek byl i při
  kalibraci), teplotu způsobilo dlouhé stání na slunci. *(⚠️ 13. 10. 2026: „nic se neměnilo“ neplatí
  a teplo autor upřesnil na horké auto — díly z PLA se zdeformovaly, obě D435 sklopené o ~2,4°,
  `hw-naklon-robotu-od-29-9`.)* `|B|` leží přes šest záznamů na přímce
  ~−1,8 mG/°C, což by pokles vysvětlilo, uvnitř jízdy se to ale potvrdit nedá. Chyba kurzu je
  v Track hlavně posunutý směr pole (~3–4°), ve FreeRun hlavně VPE, které se za polem táhne.
  Hypotéza „ohřátí“ čeká na jízdu se studeným senzorem. Měří to nový `vn100` blok 7 (`|B|`
  proti teplotě po minutách a v koších kurzu). Výchozí reference `vn100` a `magcal` srovnána na
  dnešní registr 21 (`--bref=0.4896`, `--incl=65.95`; dřív 0,4818 G a 60,9° z doby před
  `magmodel=`, záznamy před 8. 9. je potřeba pouštět s nimi). (3) **FreeRun podle jedné hrany poprvé na
  zařízení** (`mise-freerun-jedna-hrana`): mrkev z jedné hrany v 70 % cyklů, rovně 30 %; jestli
  drží pravou polovinu, měřidlo neumí. (4) Jedno zamrznutí pravé D435 vrátil supervizor za 29 s
  (`hw-d435-vlakno-zatuhlo-po-restartu`).
- **Mise Track uzavřena** (`mise-track` → hotovo). `trackoffroad=50` je volba autora, neměří se.
  Hláška bez `track=` **reprodukovaná v headless simulaci**: výběr `track` ze stránky dostal 200,
  runtime se přestavěl i se záznamem, mise tiše nevznikla, stránka ukázala „mise: žádná" a volbu
  už nenabízela. Teď se výběr bez použitelného `track=` odmítne hned (409 s důvodem;
  `ARBotRuntime.MissionPickProblem` sdílí kontrolu se `Start`) a nezaložená mise z profilu nebo
  příkazové řádky se na stránce ukáže červeně „NEZALOŽENA — důvod" (`MissionNotCreatedReason`,
  JSON `missionFailed`, pro všechny mise). Opraveno i nenulování `TrackMission` při přestavbě
  runtime. 3 nové testy; testy Runtime 151, Common 1 719, build OrangePI. Obě cesty ověřené
  v headless (`virtualhw=true`, `map=OSM/Hviezdoslavova.osm`, `web=`) včetně vykreslení stránky.
  Ověření na Pi není potřeba (autor: stačí počítač). Detail: [track-mission.md](track-mission.md).
- **Dopad 128×128 na hranice cesty a grid změřen** (`vid-segmentace-rozliseni-128`, nový
  `ARBot.Analyze probres`): tentýž histogram na plném a zmenšeném snímku + síť ze záznamu, stejnou
  cestou `FindPathEdge` → `ColorPixelTo3D` → `CorridorFinder`; kontrola měřidla proti zapsaným
  hranám 0,000 (1,4 mil. bodů). Bodů je ~4× méně a **oboustranný koridor na široké cestě zabíjí
  pevná brána `corridormininliers=20`, ne kvalita bodů**: Modřany 29. 9. Ok 43 / 21 % na plném
  snímku, 4,8 / 3,8 % ve 128×128, síť 1,6 / 0,4 %; s branou přepočtenou na řádky (5) se histogram
  vrátí na úroveň plného snímku a síť dá 33 / 27 %. Na úzké Hviezdoslavově brána skoro nevadí.
  Přesnost z řidších bodů skoro netrpí (šířka 4–9 cm, příčně 2–4 cm, směr 0,4–0,7° p50). Grid:
  jeden řádek 128×128 ve 3–5 m pokrývá až ~5 buněk 5 cm. O bráně rozhodne autor (krok v registru).
  Detail: [semantic-segmentation.md](semantic-segmentation.md).

## 2026-09-28

- **Odstranění T265 a restarty D435 — průběžně z journalu Pi** (`hw-d435-vlakno-zatuhlo-po-restartu`).
  Journal služby sahá od 14. 9.; hranice je první start binárky `fea9f9b1` (26. 9. 11:29).
  S T265 17,5 h běhu, 56 restartů pipeline (3,2 / h); bez T265 zatím jen **1,2 h a 5 restartů**
  (4,1 / h). **Četnost zamrznutí se nezměnila**, to se čekalo (14. 9. s fyzicky odpojenou T265
  taky ne). **Změnilo se zotavení:** s T265 se do 5 s obnovilo 20 % (medián 33 s, 18× nad 40 s,
  7× se kamera neobnovila do konce služby, 6× `NativeCallWatch`); bez T265 **4 z 5 do 5 s**,
  jeden přes supervizor zotavení za 29 s, žádné zatuhnutí. Pravděpodobnost takového výsledku
  při starém chování ~0,7 %, jenže všech 5 je z jednoho rána a 4 jsou levá kamera — slibné,
  ne prokázané. Přeměřit po delším provozu: stejný rozbor nad journalem služby, páruje hlášky
  „restart pipeline“ a „pipeline pripojena“ téže kamery.

- **Jízdy 27. 9. (Hviezdoslavova, Track `20260927-172546` a FreeRun `-173033`, binárka už
  s opraveným obvodem kola) nerozhodnou ani obvod kola, ani podélnou chybu.** GPS startovala na
  3 družicích a ležela p50 **4,7 m / 4,3 m od osy cesty** (18. 9. na téže trati 0,4 m), jízdy
  měly 163 a 120 m a v každé bylo jen jedno přímé okno, takže `posegps` kola / tětiva
  1,018 / 1,022 při n = 1 nic nedokazuje (25. 9.: 63 oken). `fusionreplay` sedí na záznam
  p50 0,000 m. Protože GPS byla mimo, je podélná odchylka od ní k ničemu. Jinak ale ukazuje,
  co koridor dělá, když GPS ujede: póza zůstává na cestě (od osy p50 0,36 proti 3,58 m bez
  koridoru) a opakovaný průjezd týmž místem sedí na **0,49 m proti 5,58 m** (GPS sama 3,48 m).
  Oba kroky (`lok-odometrie-obvod-kola`, `lok-koridor-hranova-lokalizace`) zůstávají otevřené.
  Příště: delší jízda s rovinkami a GPS usazenou předem (≥ 10 družic).

- **LED pásek (NeoPixel) dotažen v softwaru, fyzicky zatím nesvítí** (`hw-neopixel-armbian`).
  `ARBotHW` na Orange Pi zakládá `ArmbianSpiNeoPixelDriver` nad `/dev/spidev0.0` (`neopixel=`,
  zkušební zápis hned při založení, porucha jde do `Trace` a robot jede dál). Nový
  `NeoPixelBridge` bere stav ze streamu podle pravidel ARBot2 (`State.cs`/`Program.cs`): couvání,
  brzda (pokles > 0,3 podržený 0,5 s + držené zastavení), blinkry nad ±0,2 rad/s, nouzové
  zastavení z `DriveCommandMsg`, přední `Alert` při čekání na stisk stopu. Stav mise bere ze
  zpráv, ne z mise (zámek, viz 17. 9.). `NeoPixelProcessor` dostal hlášení poruch a `Stop()`
  se zhasnutím. Pravidlo udev `deploy/99-arbot-spidev.rules` (spidev jen pro roota, služba
  běží pod `ales`), nainstalováno. 10 testů. Nasazeno: runtime posílá 20 snímků/s bez chyb,
  SPI jede 6,25 MHz, **pásek ale nesvítí**. DIN je na GPIO1_B2, což by podle pinoutu RK3588 byl
  MOSI (`POSTUP.md` uvádí B1). Na přeměření multimetrem `deploy/spitest.sh`.
  ⚠️ `nasad.ps1` při tom přepsal `pi-provoz.cfg` na robotu verzí z repa; autor potvrdil, že
  ručně upravený nebyl.

- **Registr 23 po nedokončené kalibraci ověřen na senzoru** (`hw-magcal-uncompmag-kompenzovany`
  → hotovo): `vnprobe.sh` před misí, `mission=magcal` ze stránky, ukončení tlačítkem Stop
  (autor), `vnprobe.sh` po. Journal: registr 23 vymazán 7:51:21, vrácen 7:51:45; senzor po misi
  shodný s výchozím stavem (registr 23 kalibrace ze 17. 9., registr 44 `0,1,5`). Pád procesu
  během mise ho z kódu nevrátí — téma `hw-magcal-reg23-po-padu`, autor rozhodl brát jako známé chování a neřešit (náprava: vypnout a zapnout robota; decisions.md).

- **Proč korekce z koridoru zhoršují podélnou chybu proti GPS** (`lok-koridor-hranova-lokalizace`):
  `fusionreplay` má blok 4 (podélně se znaménkem v kurzu z GPS, σ podél z kovariance,
  mezivarianty „jen příčné“ a „jen kurz“). Koridor podélně neměří, ale v zatáčkách dá filtru
  podélnou **jistotu** (Hviezdoslavova σ podél 2,23 → 0,39 m). S `gpsposstd=30` pak GPS podélně
  táhne ~30× slaběji a chyba z obvodu kola (+1,8 %, opraveno 26. 9.) zůstane stát. Kde má malou σ
  i varianta bez (Kolo 3b, inicializace v depu), korekce podélně pomáhají. Podélná jistota ze
  zatáček předpokládá přesnou mapu a nezávislá měření, takže je optimistická. Nic se neměnilo,
  další krok je přeměřit s opraveným obvodem kola. Detail:
  [map-correlation-localization.md](map-correlation-localization.md), „Proč korekce nad
  skutečnými jízdami zhoršují podélnou chybu“.

## 2026-09-27

- **Přesnost pózy s korekcemi z koridoru** (`lok-koridor-hranova-lokalizace`): A/B dvěma jízdami
  na robotu nejde (autor: jiné podmínky), takže dvě náhrady.
  - **Simulace proti pravdě**, nový `ARBot.Analyze truth`: provozní profil, Track Hviezdoslavova,
    prokluz 1,8 %, bias kompasu 3°, 2 × 2 běhy. Za jízdy je příčná chyba p50 **0,03 m s korekcemi
    proti 2,07 m bez**, kurz 0,2° proti 1,4°, podélná 1,2 proti 2,3 m. Simulace idealizuje mapu
    (= svět), okraj a šum.
  - **Přehrání fúze nad skutečnými jízdami**, nový `ARBot.Analyze fusionreplay`: měření koridoru
    se přepočítává proti přehrávané póze. Měřidlo sedí na záznam p50 0,000 m. Příčně od GPS
    jsou korekce lepší ve všech třech jízdách, ale o řád chyby GPS. **Podélně jsou ve dvou ze tří
    mírně horší**, proč, se neví (nový otevřený krok).
  - Nad Modřany s dnešním kódem bez limitu 8 m skončí 6 468 cyklů jako `AmbiguousEdge`.
  - Detail: [map-correlation-localization.md](map-correlation-localization.md), „Přesnost pózy
    s korekcemi z koridoru“. Simulační záznamy (~27 GB) jsou jen ve scratchpadu, v repu nejsou.

- **Zatuhnutí Avalonie při zavření menu → hotovo** (`ui-avalonia-deadlock-popup`): autor potvrdil,
  že se po upgradu na 12.0.5 při běžném používání už nestalo. Krok „UI na Armbianu“ odpadl,
  Avalonia UI se na Pi nenasazuje.

- **Čas fixu z u-bloxu opraven** (`hw-gps-fixtime-rozbity` → v-kodu). Ovladač skládal do
  `GPSState.FixTime` ITOW a sekundy počítal s hodinami `*60` místo `*3600` (i „9 dní"); na to
  doplácel panel GPS a hlavně **export GPX** (posun −07:45 místo +02:00, `Kolo3b.gpx` 21:40Z),
  což našla včerejší prověrka témat `v-kodu`. Místo opravy rozkladu se bere **UTC čas dne
  z UTC polí NAV-PVT** (`uBloxGps.FixTimeFrom`, bez `validTime` = neznámý) — tentýž význam jako
  u NMEA, bez 18 s GPS−UTC. `GPSState` **verze 3**; starší záznamy přepočítává jediná
  `GPSState.UtcTimeOfDay()`, kterou teď bere GPX, panel i `ARBot.Analyze gps` A0 (jeho vlastní
  kopie inverze zmizela). Opraven i `PVTMessage.Year` (offset 2 → 4, nepoužívalo se).
  Ověřeno: testy (Common 1 695, HAL 127, Runtime 140; nových 12), A0 nad `20260925-142428.rec`
  dá UTC 12:24:22 z uloženého „10.22:12:40" a posun hodin Pi 6,9 s. ⚠️ **Na zařízení neběželo**
  — že přijímač nastavuje `validTime` a UTC pole sedí, ukáže až první záznam verze 3.

- **Přiřazení k hraně přepočtené nad Robotourem** (`lok-prirazeni-hrany-chi2`): nový
  `ARBot.Analyze assocreplay` pustí `EdgeAssociator` znovu nad zaznamenanými cykly (koridor
  a póza ze zprávy, kovariance z `RobotStateMsg`, `MaxEdgeDistanceM = 8` z doby soutěže)
  s jinou podlahou kurzu a odstupem. Opakovat jízdu by A/B nebylo (autor: jiné světlo, póza,
  prostředí). Měřidlo sedí na záznam **100 %** (8 238 / 3 258 verdiktů, skóre na 0,000). Kontrola
  proti GPS se musela zmírnit na „do 2 m od nejbližší cesty“, protože u křižovatek se nejbližší
  id cesty láme a trestalo správný výběr. Výsledek: **`assocfloorhdg=5`** dá +10 % / +9 % přijatých
  cyklů a všechny nové jsou u GPS, 3° +28 % / +24 %. **Změněný vítěz** (autorův dotaz, „je to
  k lepšímu?“) se posuzuje GPS dráhou ±5 s proti osám obou hran: je to **vždy tatáž cesta, jen
  správnější úsek** zakřivené cesty v Kole 3b (stará osa 18–25° mimo kurz, nová 2–8°), verdikt
  5° 2 : 0, 3° 28 : 0, zbytek nerozhodnutý — obava, že na 3° rozhoduje podlaha místo dat, se
  nepotvrdila, ale je to jedno místo a dvě minuty jízdy. Autor upozornil, že u křižovatky
  vzdálenost nestačí (příčná ulice prochází tímtéž místem) — přibyla kontrola **směrem** (osa
  proti kurzu z GPS): nově přijaté nad 30° 0,0 %, změněný vítěz 5° 2 : 0, 3° 64 : 0. Příčná
  ulice je za vetem 45°, nejednoznačnost je mezi segmenty zakřivené cesty. **Autor rozhodl:
  výchozí `assocfloorhdg=5`** (`EdgeAssociationConfig`; registr parametru default nově čte odtud,
  místo aby ho opisoval). Test ze 16. 9. teď drží i cenu: při chybě kurzu 16° podlaha 5° správnou
  hranu zamítne. `assocreplay` má parametry z jízdy výslovně, jinak by se po změně defaultu
  ověřoval proti jiným hodnotám. ⚠️ Na zařízení neběželo. Nově přijaté
  v Kole 3b mají příčný nesouhlas ~6 m a je to skutečná chyba pózy. Viz rozhodnutí výš. Bod „přeměřit nad měřicí jízdou“ uzavřen jako nahrazený. Detail:
  [map-correlation-localization.md](map-correlation-localization.md), „Robotour 19. 9. 2026:
  přepočet přiřazení“.

## 2026-09-26

- **FreeRun jede i podle jedné hrany cesty** (autor; registr `mise-freerun-jedna-hrana`). Ve FreeRun
  `20260925-144658.rec` byla mrkev z koridoru jen ve 3 % cyklů, zbytek jel rovně podle kurzu:
  oboustranný koridor vznikl ve 2,7 % snímků, jedna hrana ale v 86 % a její směr seděl na GPS
  (p50 0,24°). Mise ji dosud záměrně ignorovala. Teď: se šířkou z mapy (cesta do 8 m od pózy
  a rovnoběžná s hranou do 20°) mrkev do středu pravé poloviny, bez ní ve směru hrany se zachovaným
  odstupem. `freerunsingle=` (výchozí true), `FreeRunMsg` verze 2, `ARBot.Analyze freerun` ukazuje
  rozpad. 13 nových testů, všechny testy 1 684 / 140, build x64 i OrangePI. ⚠️ Na zařízení
  neběželo. Detail: [mission-freerun.md](mission-freerun.md).
- **FreeRun: pravá polovina jen s odstupem od pravého kraje** (pravidlo autora). Požadovaná čára
  musí ležet aspoň `SafeDist + EdgeMarginM` (0,55 m) od pravého kraje, jinak se posune k ose,
  nejdál na střed: `min(Width/4, max(0, Width/2 − 0,55))`. Spojité (přepínač by při kolísající
  šířce přeskakoval), nad 2,2 m beze změny, pod 1,1 m střed; u pravé hrany bez šířky drží aspoň
  0,55 m. `FreeRunConfig.MinRightEdgeClearanceM` bere runtime z konfigurace plánovače. 5 nových
  testů, testy 1 689 / 140, build x64 i OrangePI. ⚠️ Na zařízení neběželo.
- **`corridormininliers=20` v `config/pi-provoz.cfg`** (pokyn autora): oboustranný koridor
  ve FreeRun `20260925-144658.rec` by vznikl ve 28 % snímků místo 2,7 % (šířka p50 3,61 m).

- **Pojistka zrychlení motorů ověřena na robotu** (`hw-pojistka-zrychleni-motoru` → hotovo): autor
  potvrdil, že `MotorAcceleration.ToUnits` se skriptem nahraným 30. 8. funguje na robotu dobře,
  rampa i nouzové zastavení.

- **Únik z blokované buňky → hotovo** (`lp-unik-z-blokovane-bunky`): ověření na robotu už bylo
  v Tracku 25. 9. (dvě epizody `EscapingBlocked`, obě vyjel), jen se nepromítlo do registru. Krok
  „zápis volna pod půdorysem do hloubky" vyčleněn jako odložené `lp-zapis-volna-pod-robotem` —
  případ z 18. 8. by nevyřešil a zápis podle chybné pózy by mazal skutečné překážky ve slepé zóně.

- **Překryv pravděpodobnosti cesty přes celý snímek ověřen na zařízení** (`vid-prob-overlay-128` →
  hotovo): autor potvrdil, že webový náhled (`?layer=prob`) kreslí vrstvu správně.

- **Výpadky kamer v Robotouru — podklad pro video Kola 3b** (nové `ARBot.Analyze cameras --vypadky`,
  časová osa mezer a zamrznutí přes celý záznam). **Kolo3b nemá ani jedno zamrznutí přes 5 s**
  (hlídka nezasáhla, v logu žádný restart pipeline), ale má **147 krátkých zamrznutí barvy**
  (≤ 1,1 s, p50 ~1 s, razítko z driveru stojí, obě kamery zhruba stejně, ~ každých 14 s, 23×
  obě naráz) a 39 mezer bez snímku 0,5–0,8 s; hustě kolem 14:32 před uvíznutím v písku. **Táž vada
  jako 25. 9. se stala už na Robotouru:** `Kolo3-navrat` 14:36:55 levá D435 → restart pipeline →
  nepřipojila se, mlčela do konce (172 s), návrat do depa na jednu kameru; v `Kolo3a` 14:06:30
  stejný restart doběhl za 2,7 s. Zapsáno do `hw-d435-vlakno-zatuhlo-po-restartu`.

- **Web: verze PI, 6. místo na Robotouru 2026.** Na stránce *Verze* nová sekce **Verze PI** (Orange Pi
  5 Ultra místo UP squared, odpojená T265 kvůli potížím s USB a konci výroby i podpory, přepsaný
  řídicí software) s pásem tří fotek: dvě z Robotouru 19. 9. (otočené podle EXIF, **bez metadat**,
  protože fotka z telefonu nese GPS polohu) a fotka desky Orange Pi. V tabulce výsledků nový
  řádek **PI** (2026, RT 6 → článek). Článek o Robotouru 2026: **6. místo** (dřív 7.), 13 bodů
  z 12 týmů, body po kolech 0 + 1 + 11 + 1 podle
  [live.robotour.cz](https://live.robotour.cz/competitions/2026/results), odkazy na obě výsledkové
  stránky. Do `.claude/launch.json` přibyla konfigurace `web-python` (na tomhle stroji chybí `npx`;
  Python 3.6 nezná `--directory`, proto `os.chdir`). Ověřeno v prohlížeči.
  Na pokyn autora vyměněna i **fotka v hero úvodní stránky**: verze PI před lunárním modulem
  u Planetária (výřez 720 × 900 z téže fotky, bez metadat) místo robotu U2 z obýváku.
  Do článku o Robotouru 2026 přibylo **video ze třetího kola** (`youtube-nocookie`, titulek podle
  skutečného názvu na YouTube „ARBot: Robotour 2026").

- **Zatuhlá levá D435 se 25. 9. opakovala dvakrát** (`143643` 14:40:12 barva, `144658` 15:08:12
  hloubka; registr `hw-d435-vlakno-zatuhlo-po-restartu`, zpět na `otevreno`). `NativeCallWatch`
  na zařízení zabral: po restartu pipeline se vrátil `Stop`, **`Dispose` ne**, minidumpy jsou na Pi.
  Kamera pak mlčela do konce záznamu (66 / 118 s), probral ji až restart procesu přes `/stop`.
  Oprava z 24. 9. tedy nestačila.
- **Dumpy přečtené (gdb na Pi):** `Dispose` visí v `polling_device_watcher::stop` a čeká na mutex
  hlídače zařízení, který je pořád zaměstnaný výčtem USB. Výčet živí **hon na odpojenou T265**:
  `QueryDevices()` přes všechny řady a čtení `Info` každé zařízení vytvoří a otevře, i D435. Uvolněnou
  levou D435 tak po `Stop` otevírá a zavírá ~1× za 1–2 s (kernel: nekonečné `Found UVC … 2-1.2`).
  Navržená léčba: dotaz s maskou produktové řady T200.
- **T265 driver se nezakládá** (pokyn autora; `ARBotHW.SetRealHW`, řádek zakomentovaný
  s odůvodněním). T265 je od 14. 9. odpojená a jediné, co driver dělal, byl ten hon. Zbytek kódu
  s `TrackingCamera == null` počítá. Build x64 i OrangePI, testy runtime 140. ⚠️ Na zařízení
  neběželo — ověří další zamrznutí kamery (má se vrátit bez `NativeCallWatch`).
- **Rozbor Track `20260925-142428.rec` nad třemi pozorováními autora** (nový
  `ARBot.Analyze posegps`: póza proti GPS podélně a příčně, měřítko kol, odstup od sítě, koridor
  a plán po 10s oknech; GPS se převádí do runtimové ENU přes počátek z `MapMsg`).
  (1) **Obvod kola je o ~1,8 % velký**: na přímých úsecích kola / tětiva GPS 1,018, Doppler / kola
  0,982; póza byla po ~740 m 12,5 m před GPS, kurz v pořádku (`lok-odometrie-obvod-kola`).
  (2) **Po zatáčce se podélná chyba změnila na příčnou** (póza 12 m severně od cesty) a koridor
  neměřil, protože hranu hledá jen do 8 m od pózy (`NoEdge` 80 s) (`lok-koridor-noedge-po-zatacce`).
  (3) Pozdní jednohranové korekce stáhly pózu o ~10 m za 30 s, **po 2 cm na snímek**, takže
  `PoseJumpDetector` grid nesmazal a robot skončil v buňkách zapsaných ze špatné pózy
  (`EscapingBlocked` 14:34:18–28) (`lp-grid-posun-pomalou-korekci`). **Konečné zastavení ale
  způsobil timeout mise** (600 s na úsek, trasa 1 118 m) (`mise-track-timeout-delka-useku`).
  Kód se neměnil, všechno čeká na rozhodnutí autora.
- **Rozhodnutí autora k rozboru:** obvod kola opravil sám (`WheelRadius` činitel 0,94 → 0,923);
  **timeout jízdy Tracku vypnut** (`TrackConfig.DrivingTimeoutSec = 0`, jako u Robotouru);
  **8m limit hledání hrany koridoru vypnut** (`MaxEdgeDistanceM = ∞`). ⚠️ Samo to velkou
  odchylku neopraví: χ² přiřazení s podlahou 3 m zamítne 12 m (χ² ≈ 16 > 9,21), takže místo
  `NoEdge` přijde `EdgeMismatch` — otevřená otázka v `lok-koridor-noedge-po-zatacce`. Posun do
  nesjízdného gridu řešil únikový manévr v obou epizodách za 6–10 s (`lp-grid-posun-pomalou-korekci`).

## 2026-09-25

- **Rozbor jízd 25. 9. (`records/test/20260925-*.rec`, tři Track a jeden FreeRun 23 min) nad
  třemi pozorováními autora.** Nový `ARBot.Analyze drive` přehrává regulátor dráhy takt po taktu
  nad zaznamenanými plány a stavy; se zaznamenaným příkazem se shoduje v 99,9 % taktů.
  (1) **Naučená šířka se do mapy nepropsala, protože `roadwidthmap=false`** (výchozí, ve všech čtyřech
  záznamech). Estimátor se ji naučil: 3,68 m proti mapovým 3 m, `WidthNotTrusted` 2,3 %
  (`lok-naucena-sirka-do-mapy`, nový krok „zapnout v profilu", rozhodnutí autora).
  (2) **FreeRun jede ~0,8 m/s při `maxspeed=1.7`**: plán končí v mrkvi 1,5 m před robotem a plánovač
  bere konec dráhy jako hranici potvrzeného, takže `VBrake` váže 97 % plánů na 1,22 m/s. Regulátor
  pak brzdí k poslednímu uzlu (p50 0,855) a vazba na rotaci má ve jmenovateli tutéž krátkou
  vzdálenost. Track téhož dne s mrkví ~5,6 m jede 1,70 m/s (`mise-freerun-pomala-mrkev-blizko`).
  (3) **Cukání dělá kmitání rotace**: diskrétní profil zaokrouhluje počet kroků, takže příkaz
  skáče po 0,045 m/s a 0,220 rad/s, znaménko rotace se mění 3× za sekundu při úhlu na cíl ~1°
  a 84 % skoků rychlosti > 0,1 m/s dělá vazba na dobu rotace (`lp-regulator-kmitani-rotace`).
  Léčba ani jednoho se nezačala, čeká na autora. Ve FreeRun vznikl oboustranný koridor jen ve 3 %
  cyklů. Popis reportu: [record-replay.md](record-replay.md).
- **Provozní profil: `roadwidthmap=true` a `freerunlook=3`** (pokyn autora, `config/pi-provoz.cfg`).
  Naučená šířka jde od teď do korelace i do kreslení. Mrkev FreeRun 3 m místo 1,5 m zvedá strop
  z brzdné obálky z 1,22 na ~1,73 m/s. ⚠️ Oprava týž den: skutečně se robot ustálí jen na
  **~1,3 m/s**, protože `TrapezoidMotionProfile.Compute` má při stálé vzdálenosti mrkve vlastní
  pevný bod (1,4 m → 0,855 m/s, což je přesně naměřený medián; viz rozbor `Compute` níže). Výchozí hodnoty v kódu se neměnily (simulace a krátké
  testovací mapy). Kmitání rotace zůstává otevřené. ⚠️ Na zařízení nejelo, ověří `drive` /
  `envelope` nad další jízdou FreeRun.
- **Kmitání rotace: příčina rozebraná** (`lp-regulator-kmitani-rotace`). `ARBot.Analyze drive` má
  nové bloky: model akčního členu ze záznamu (τ ~0,05 s, T ~0,08 s, K ~1,1, gyro i kola shodně,
  tedy motory jsou rychlé) a skok úhlu na cíl mezi takty (s novým plánem p90 4,5°, se starým
  1,8°). Buzením je přeplánování (uzly ve středech 5cm buněk, plán 16×/s), zesilovačem zákon
  `Rot2RotSpeed` (u nuly ~6 s⁻¹, schod 0,22 rad/s). Simulace uzavřené smyčky s naměřeným modelem
  realitu reprodukuje (3,14 proti 3,1 změnám znaménka/s). Lineární zóna u nuly (`k = 2,5`) v ní
  dá 1,24/s při mrkvi 1,4 m a 0,19/s při 3 m. Kód regulátoru se neměnil, čeká na rozhodnutí autora.
- **Rozbor `TrapezoidMotionProfile.Compute`** (na otázku autora, jestli je diskrétní model nutný).
  Vzorec plánuje **trojúhelník z aktuální rychlosti** (zrychlit z `vs`, pak zabrzdit na `ve`
  v celém `x`) a vrací jeho vrchol; rampu přitom dělá motorová jednotka sama (MicroBasic skript
  v `SDC2160Ex`). Tři důsledky: (a) **pevný bod** při stálé vzdálenosti cíle leží hluboko pod
  bezpečnou rychlostí — 1,4 m → 0,855 m/s (naměřený medián FreeRun), 3 m → 1,305, proti `√(2ax)`
  1,18 / 1,73; (b) **kvantování** po `0,9·a·tSam` = 0,045 m/s z `floor(ne)`; (c) **když už robot
  nestihne zastavit, nebrzdí naplno**: vrací kladnou rychlost ~0,6–0,9·`vs` (např. `x` = 2 cm,
  `vs` = 1,2 → 0,72), u rotace 1° při 0,5 rad/s k cíli 0,204 rad/s — přestřelení je tím dané.
  Fyzikálně oprávněná část diskrétnosti je jen **držení příkazu po jeden takt** (zastavit se dá
  nejdřív od dalšího taktu), a ta jde vyjádřit spojitě: `v = −a·L + √((a·L)² + 2a·x + ve²)`, kde
  `L` je zpoždění smyčky. Totéž dá u nuly konečné zesílení `1/L`, tedy lineární zónu z rozboru
  kmitání. Kód se neměnil.
- **Simulace profilu se zpožděním `L`** nad skutečnými `PathPlanner`/`PathResult` a naměřeným
  akčním členem. FreeRun s mrkví 3 m: dnes 1,305 m/s a 1,83 změny znaménka ω za sekundu,
  s `L = 0,4` 1,54 m/s a 0,20 (příčná odchylka rms 2,5 → 4,2 cm). Dojezd bez přejetí od `L = 0,2`,
  zatáčka 90° bez kmitu od `L = 0,3` a s `L = 0,4` s menší odchylkou než dnes. `L ≤ 0,15` je horší
  než dnešek. Čísla v registru (`lp-regulator-kmitani-rotace`), návrh `L = 0,4`, čeká na autora.
- **`LatencyMotionProfile` implementován a je výchozí** (pokyn autora, `L = 0,4 s`). Nová
  implementace `IMotionProfile`; `PathResult` a plánovač beze změny, volba v `ARBotRuntime`
  (`motionprofile=latency|trapezoid`, `motionlatency=`). Proti návrhu jedna oprava: `max(v_e, …)`,
  jinak by vzorec zpomaloval průjezd uzlem i robotu, který už jede `v_e`. 13 nových testů
  (`LatencyMotionProfileTests`: zákon, pevný bod, kvantování, `T_rot`, a simulace uzavřené smyčky
  s naměřeným akčním členem — FreeRun 1,83 → 0,20 změny znaménka ω/s, dojezd bez přejetí,
  zatáčka bez kmitu) a nový profil v testech kontraktu. Testy 1 670 / 140 / 121, build x64
  i OrangePI. ⚠️ Na zařízení neběželo; ověří A/B jízda nad `ARBot.Analyze drive`.
  **Rozhodnutí:** [decisions.md](decisions.md), 25. 9. 2026; popis [path-following.md](path-following.md).

- **`deploy\poweroff.bat`**: vypne robota z PC přes ssh. Nejdřív zastaví službu (uzavře
  záznam), pak `sudo /sbin/poweroff`, stejně jako tlačítko *Power off* na stránce. Nespouštěno,
  vypnulo by robota. Popis v [deploy/README.md](../deploy/README.md).
- **Registry VN100 přečtené na živém senzoru** (`deploy/vnprobe.sh`, nově i registr 43).
  Konfigurace VPE (35–38) a startovní bias gyra (43) jsou přesně podle exportu ARBot2, drift
  kurzu 23. 9. tedy nezpůsobila změna nastavení. **Registr 44 je ale `Run`** (registr
  `hw-vn100-hsi-run-ve-flash`): mise magcal ukládala do flash dřív, než vypnula palubní HSI.
  Opraveno pořadí + test (magcal 66), `vnrestore.sh` nově píše `44,0,1,5`. Senzor zatím
  srovnaný není, to je vědomý ruční zápis. Snímek registru 54 naznačuje, že filtr v ose Z
  odečítá bias gyra ~0,57 °/s, ale je to jeden vzorek a nejistý výklad. Rozhodne záznam
  s `UncompGyro`. Detail: [imu-and-frames.md](imu-and-frames.md).
- **Smazán legacy EKF z ARBot2** (do té doby jen `<Compile Remove>`): `Common/EKF.cs`,
  `EKFStep.cs`, `Models/EKFModel2*`, `EKFModel3*`, `EKFModelInput/Measurement`, starý modelový
  rámec `IModel`/`SimpleModel`/`ModelState(History)` a osiřelé `ARBot.Common.Tests1` (bez csproj,
  mimo `ARBot.slnx`). Náhradu, fúzi v `Fusion/`, kryjí testy a jezdí na robotu. Build x64 bez
  chyb, testy 1646 / 140 / 121 zelené. Následně pryč i `EKFStepMsg` a `IEKFStepInfo` (včetně
  registrace v `MessageCatalog`) a vyřazené `Driver/ARBotState(Collection)`: v ARBot3 je nikdo
  nevyráběl a v žádném ze 44 záznamů v `records/` nejsou. Detail: [ekf-fusion.md](ekf-fusion.md).
- **Smazán zbylý mrtvý kód z ARBot2** (134 souborů): všech 22 zbylých `<Compile Remove>` (Voronoi,
  RRT, `MapCorelator`, EdgeTPU/TF segmentace…), kód, který se kompiloval, ale v produkci ho nic
  nepoužívalo a neměl testy (`Navigations/*`, `SLAM/*`, `LocalMaps/*`, `KDTree/*`,
  `Algorithms/Graphs|Voronoi3|Simplification|EdgeTPU`, `Kabsch*`, `Collider`/`Collider2`,
  `PathEdgeFinder`, `History`, `Histogram`, `Performance`, TCP klient/server, `MessageQueue`,
  `ARBot.HAL/Devices/Lidar`…), projekt **`ARBot.HALZBoard`** (nikdo ho neodkazoval) a zprávy, které
  nikdo nevyráběl (`State`, `Marker`, `Module`, `Lidar`, `VFH`, `ICPMsg`, `ColliderMsg`,
  `PathEdgeMsg`). Kdyby byly v nějakém starém záznamu, přehrávání je přeskočí jako neznámý typ.
  Nechal se kód, který se používá jen v testech (`OsmNav/Colider`, `RoadWidthFilter`,
  `PointRegulator`…), protože u části z nich je to záměr. Build x64 i OrangePI (Headless) bez
  chyb, testy 1646 / 140 / 121 zelené; test odkazů v dokumentaci chytil pět odkazů na smazané
  soubory, opraveno. Dodatečně pryč i stará mapa `Maps/Map.cs` (+ `MapPoint`, `MapWay`,
  kolekce) a `MovingStat`: držel je jen nevolaný konstruktor `GraphNavigationMsg(Map, …)`, který
  šel taky pryč (formát zprávy beze změny). Konzolový `ARBot.Record` přibyl do `ARBot.slnx` (staví se jen pod x64,
  stejně jako `ARBot.Analyze`).
- **Identita VN100 v [hardware.md](hardware.md):** VN-100S-BB, FW 3.0.0.0, HW revize 7,
  S/N 100016133 (z exportu `.sencfg` z 8. 7.; autor potvrdil, že je to kus v robotu).
  Aktuální FW je v3.1.0.0 (březen 2023, autor), náš je o verzi pozadu. Jako příčina driftu
  kurzu z 23. 9. je to jen hypotéza (týž FW jel dobře 12. a 18. 9.); rozhodne jízda
  s `UncompGyro`. Krok přidán do `lok-freerun-kurz-staci-na-zapad`.
- **Zamítnuto `nav-zdroj-osm-dat`** (autor): původ výřezů `.osm` se evidovat nebude a pravidelná
  aktualizace není potřeba, jsou to podkladová data trati verzovaná v gitu.
  **Rozhodnutí:** [decisions.md](decisions.md), 25. 9. 2026.
- **`lp-koridor-trasy-jako-cena` čeká na `lok-freerun-kurz-staci-na-zapad`** (autor): měkká cena
  podle osy mapové cesty by při ujeté póze táhla robota mimo skutečnou cestu, takže až po
  vyřešení driftu kurzu. Doplněn popis, kde by pomohla (široké zpevněné plochy, slepá místa vidění).
- **Tabulky v [path-following.md](path-following.md) se nepřepisují na aktuální parametry**
  (autor; `lp-path-following-stara-cisla` uzavřeno): parametry jízdy se mění se schopnostmi
  robotu i podmínkami soutěže. U obou tabulek je teď sada parametrů (0,8 m/s, 0,2 m/s², π/6)
  a vzorce pro nejhorší případ (`Δ_max = v·ω³·b²/(96a²)`, `e_A,max = τ²·v·ω/8`). Přepočet
  ukázal, že při `maxspeed=1.7` dá součet ~11,7 mm, o málo víc než rezerva 10 mm. Nový záměr
  `nast-limity-jizdy-view`: pohled v aplikaci, který rozbor spočítá z účinné konfigurace.

## 2026-09-24

- **Export GPX: volba, jak oddělit GPS a fúzi** (autor; `nast-export-gpx`). File → Export GPX
  je teď podnabídka se čtyřmi volbami: obě stopy v jednom souboru, dva soubory (`-gps`,
  `-fuze`), jen GPS, jen fúze. Řada prohlížečů totiž ukáže jen první stopu. Záznam se čte
  jednou i pro dva soubory. 4 nové testy. V běžící aplikaci neproklikáno (aplikace běžela
  a držela DLL), jen přeloženo. Viz [record-replay.md](record-replay.md).
- **VN100: nahrává se i `UncompGyro` a teplota** (`IMUState` verze 5; registr
  `lok-freerun-kurz-staci-na-zapad`). `Gyro − UncompGyro` je odhad biasu z filtru VN, takže příště
  bude vidět, jestli drift dělá filtr, nebo gyro. Vyhodnocuje to `ARBot.Analyze vn100`, blok 6.
  Z výstupu se vyřadil nepoužívaný `YprRate`, jinak by linka 115 200 Bd byla na 94 % (takhle
  83 %). Testy HAL 121, Common 1 652, Runtime 140. Build x64 i OrangePI. ⚠️ Na zařízení
  neběželo.
- **Levá D435 v Track 143515 po restartu pipeline zatuhla natrvalo** (autor; registr
  `hw-d435-vlakno-zatuhlo-po-restartu`). Po hlášce „BARVA zamrzla → restart pipeline" už
  o kameře nepřišlo nic. Vlákno tedy zatuhlo v nativním volání RealSense a supervizor nezasáhl,
  protože kamera o pomoc nežádala. Jiná třída poruchy než 12.–18. 9. Opraveno podezřelé místo
  (hlídka bourala pipeline uvnitř `using (frames)`) a přidán `NativeCallWatch` (minidump přes
  `HangWatchdog.DumpNow`). Příčina dokázaná není. Testy HAL 119 (4 nové), Runtime 140, build
  x64 i OrangePI. ⚠️ Na zařízení neběželo. Detail: [hardware.md](hardware.md).
  **Rozhodnutí:** zatuhlé vlákno se neléčí, zapíše se jen důkaz. Restart služby by přerušil misi
  ([decisions.md](decisions.md), 24. 9. 2026).
- **Práh inlierů pro oboustranný koridor** (`ARBot.Analyze singleedge --sweep=`): při 25 projde
  v Modřanech 0,2 % a to málo je nesmysl (šířka ~1,3 m). Při 12–15 projde 6–19 %, šířka se
  soustředí na 4,9–5,3 m (cyklostezka je tedy ~5 m, mapa počítá 3 m) a kurz proti GPS má rsd
  1,4–2,6°. Na Hviezdoslavově kvalita beze změny. Výchozí hodnota zatím nezměněna, čeká na autora.
  Detail: [map-correlation-localization.md](map-correlation-localization.md).
- **Koridor měří i z JEDNÉ hrany** (`corridorsingle=`, `corridorsinglewidthstd=`; registr
  `lok-koridor-siroka-cyklostezka`). Autor: k poloze na cestě stačí jedna hrana a předpokládaná
  šířka, šířku to ale neurčí. ARBot2 to dělal taky (`PathEdgeFinder`: když dvojice nesedí, vezme
  hranu nejbližší směru mapy). Tam ale příčnou polohu posílal jen s naučenou šířkou a kurz z hran
  měl vypnutý. Rozhodnutí autora: použije se naučená šířka, jinak mapová s nejistotou šířky/2 v σ.
  Kurz se posílá vždy. `ARBot.Analyze singleedge` nad záznamy 23. 9.: jedna hrana je v 48–80 %
  snímků (oboustranný koridor v 0,1–0,2 %), kurz z ní proti GPS kurzu p50 −1,3 až +1,2°, sd
  2,4–4,9°. Ve FreeRun by tedy drift chytil. Testy 1 650 / 115 / 140 (13 nových). Stávající
  testy oboustranného koridoru mají jednu hranu vypnutou, protože osamocený první snímek teď dá
  měření. ⚠️ Na zařízení neběželo. Detail: [map-correlation-localization.md](map-correlation-localization.md).
- **Rozbor jízd z 23. 9. (Modřany): kurz ve FreeRun neujel kvůli koridoru, ale uvnitř VN100**
  (registr `lok-freerun-kurz-staci-na-zapad`, `lok-koridor-siroka-cyklostezka`). Robot jel na
  jih a VN yaw šel za 5 minut o ~180° **doleva (k východu)**, fúze s ním. Magnetické pole i GPS
  kurz přitom seděly. Od pole se odtrhlo atitudové řešení senzoru (VPE, K ≈ 0) a s ním i
  nahrávané gyro: to je `AngularRate` **kompenzované odhadem biasu z filtru VN**, drift až
  ~1 °/s. Koridor ve všech čtyřech záznamech nedal **ani jedno** přijaté měření (široká
  cyklostezka, 21–25 inlierů proti prahu 25), takže Track se neměl podle čeho korigovat a FreeRun
  jel „rovně“ po ujíždějícím kurzu. Hypotéza „korekce z mapy táhnou kurz“ tím padá. Do
  `ARBot.Analyze heading` přibyly bloky *DRIFT PROTI GYRU* a *SMĚR POSUNU PO KOŠÍCH*. Čísla jsou
  v [imu-and-frames.md](imu-and-frames.md), poslední sekce.
  **Další krok:** `deploy/vnprobe.sh` (registry 35/36/38/43/83), nahrávat i `UncompGyro`, pojistka
  ve fúzi na trvalý rozpor s GPS kurzem.
- **Nový nástroj „Profil scény“** (registr `nast-profil-sceny`, návrh
  [plan-profil-sceny.md](plan-profil-sceny.md)). Autor chtěl vidět profil 3D scény před robotem
  a rozhodl: nejdřív graf z(r) v azimutu gridu, 3D pohled později zvlášť, účel je ladění detekce
  terénu. Tools → Profil scény (`open=profile`) ukazuje surové body hloubky ze 16 sloupců
  azimutové buňky a přes ně buňky gridu: třídu, rovinu ± toleranci a MeanZ/StdZ/MaxZ. Pod myší
  řekne, které kritérium klasifikace buňka překročila. Jádro `SceneProfile` vysvětluje
  klasifikaci **tímtéž kódem** jako `CameraFrameProcessor`: fit roviny, odchylka a stoupání jsou
  kvůli tomu `internal static`, žádná kopie. Běží v Run i ve View, formát záznamu se neměnil.
- **Ověřeno:**
  - 5 nových testů + 1613 / 140 celkem,
  - nad záznamem `records/20260915-123520.rec` (simulace, 200 snímků): třída přepočtu sedí
    ve **všech 332 970 buňkách**. Počty bodů nesedí v 16 buňkách, vždy ±1 mezi sousedními
    prstenci. Je to zaokrouhlení nativní SIMD cesty na hraně prstence, součty za azimut sedí,
  - screenshot z aplikace přes nový `profileshot=true`
    ([střed](media/scene-profile-20260924.png), [azimut s překážkou](media/scene-profile-obstacle-20260924.png)).
    Na něm je vidět rozhraní hladké cesty a drsné trávy ve 2,2 m.
  - ⚠️ Odečítací okno pod myší na snímku není. **Nad terénním záznamem to neběželo.**
- **Export GPX** (registr `nast-export-gpx`, popis v
  [record-replay.md](record-replay.md#export-do-gpx-od-24-9-2026)): File → Export GPX… ve View
  uloží celý záznam jako dvě stopy.
  - „GPS“ jsou surové platné fixy.
  - „Fúze“ je póza převedená přes počátek mapy ze záznamu. Výpočet počátku se přesunul do
    `MapMsg.BuildOrigin()` a World pohled ho bere odtud, místo své kopie.
  - Čas je UTC s posunem odvozeným z GPS času. Razítka jsou místní čas nahrávajícího stroje bez
    zóny a Pi může běžet v jiné zóně.
  - **Ověřeno:** 9 testů, nad 5 záznamy (simulace) sedí fúzní stopa na polohu z `GlobalNavMsg`
    runtime na 0,000 m. ⚠️ Dialog uložení jsem neproklikal a na záznamu ze zařízení to neběželo,
    takže odvození UTC z u-bloxu je jen z testů.
- **Zatuhnutí aplikace při exportu GPX během replay** (registr `ui-avalonia-deadlock-popup`):
  **nebyla to chyba exportu.** Zásobníky zatuhlé instance (`dotnet-stack`, spuštěný jako
  správce, protože aplikace běžela se zvýšenými právy) ukázaly deadlock uvnitř Avalonie 12.0.3.
  UI vlákno při zavírání menu čekalo na zámek kompozitoru a vlákno kompozitoru ho drželo, zatímco
  čekalo na probuzení uspané render smyčky. Export se ani nespustil. Opraveno v Avalonii
  [#21591](https://github.com/AvaloniaUI/Avalonia/pull/21591), proto **Avalonia 12.0.3 → 12.0.5**.
  Build x64 i OrangePI prošel, aplikace běží ve View. ⚠️ Deadlock závisí na načasování, jeho
  zmizení je doložené opravou v Avalonii, ne opakovaným pokusem. Na zařízení nové UI neběželo.
  Poučení: „Windows hlásí, že okno odpovídá“ neznamená, že reaguje na vstup. Rozhodly až
  zásobníky, ne úvaha.
- **Kurz se na zpáteční jízdě FreeRun na jih stáčel na západ** (autor, jízda 23. 9.; registr
  `lok-freerun-kurz-staci-na-zapad`). Zatím jen rozbor kódu, záznam tu není. Normalizace kurzu
  z koridoru do EKF je v pořádku. Zjistil jsem, že **hranová lokalizace proti mapě běží i ve
  FreeRun**, protože se zakládá podle `corridor=`/`map=`, ne podle mise. Podezřelí jsou kompas
  (chyba závislá na kurzu) a přiřazení koridoru k cizí hraně. Čeká se na záznam.
- **Další krok:** projít Kolo3b z Robotouru v místě zakopnutí. Ukáže se, jestli hrbol v bodech
  je a pohltí ho agregace buňky, což je otevřený rozpor v `lp-drsnost-povrchu-rychlostni-strop`.

## 2026-09-23

- **Videozáznam: rozdělen na dvě úlohy** (na zadání autora). Včerejší úprava vedla obojí po jedné
  cestě, a to bylo špatně:
  - **Tlačítko ● MP4 v toolbaru jede zase podle HODIN**, i ve View — a je to záměr: *„je tam vidět,
    co dělá aplikace"*, jak stíhá kreslit a kde se zadrhne. Včerejší napojení na čas záznamu se
    odtud odebralo.
  - **Nový příkaz `Runtime → Uložit záznam do MP4`**: přehraje otevřený záznam **celý od začátku**
    rychlostí, kterou nese, a na jeho konci (`FileMessageSource.Completed`) nahrávání sám ukončí.
    Tady zůstává osa = čas záznamu a snímková frekvence ze záznamu, takže video má délku **záznamu**.
  - ⚠️ **Export převíjí na začátek** (`Pause` + `SeekTo(0)`), jinak by ve videu visel prvních pár
    sekund stav z předchozího přehrávání. Kvůli tomu musí `SeekTo` **nulovat počítání času
    záznamu** — bez toho by se `ReplayTime` porovnával s razítkem první zprávy *předchozího*
    přehrávání a po skoku na začátek by vyšel **záporný**.
  - ⚠️ `Completed` přichází z **přehrávacího vlákna**, kdežto `StopAsync` se musí volat z UI vlákna
    (dokončuje kódování a sahá na stav tlačítek) — odtud `Dispatcher.UIThread.Post`. A odhlásit se
    z události je nutné hned, jinak by se po dalším přehrání zastavovalo nahrávání, které už dávno
    neběží.
  - ⚠️ Export může trvat **déle**, než je záznam dlouhý (`RealTime` pacing zpoždění nedohání);
    výsledné video má přesto délku záznamu. Ověřeno překladem; ⚠️ **neproklikáno**.
    Soubory: `MainWindowViewModel.Capture.cs`, `MainWindow.axaml`, `FileMessageSource.cs`,
    [screen-capture.md](screen-capture.md).


## 2026-09-22

- **Záměr (registr `lp-drsnost-povrchu-rychlostni-strop`):** obtížně sjízdný povrch (hrbol,
  prasklina v asfaltu) jako spojitý rychlostní strop místo dnešní dvoustavové sjízdnosti. Rozbor
  nad kódem: polární grid drsnost už měří (`StdZ`, odchylka od roviny), kartézský grid ji zahazuje
  (nese jen `LOcc` / `LRoad`); obálka plánovače stropy skládá přes `min` a zpětná brzdná obálka jde
  přes `Dist2MaxSpeed`, takže třetí strop `VSurface` je levný na přidání. První krok je měření ze
  záznamů, ne kód — po zkušenosti s `VAlong` (7. 9.), který robota přibrzdil v 77 % plánů.
- **Rozhovor s autorem ten záměr přeostřil** (inspirace: kořeny na Robotouru, kde se robot jen
  těsně nepřeklopil): nebezpečí není otřes, ale **klopení dopředu při najetí ZADNÍHO pasivního kola**,
  tedy o rozvor později než ráz přední nápravy — a brzdění v tu chvíli klopný moment zvětšuje.
  Důsledky pro model: strop platí od `hrbol − brzdná dráha` po `hrbol + rozvor` a uvnitř je
  **plochý** (zpomalit před, projet konstantně, zrychlit až za); mapa si ho musí pamatovat i pod
  robotem a za ním. **Spodní mez strop nemá** — moje námitka „kolečko potřebuje hybnost" padla:
  kola regulovaná na polohu ho přes schod protlačí a na asfaltu neprokluzují (staticky vyjde
  potřebná síla `N·√(h(2r−h))/(r−h)`, pro schod do třetiny poloměru kolečka pod 1,5·N). Ground
  truth pro měření je **náklon z VN100, ne RMS zrychlení**, a podpis hrbolu je **dvojice špiček**
  (ráz, pak klopení v odstupu `rozvor / v`; odstup × rychlost musí dát rozvor = kontrola párování).
  ⚠️ Terénní záznamy z 18. a 19. 9. na vývojovém stroji nejsou (`records/test/` prázdný).
- **Nový záměr (registr `lp-reflex-klopeni-zadni-kolo`):** reflex nezávislý na mapě — první špička
  ohlašuje druhou předem, smyčka si naplánuje okno a v něm drží dolní mez příkazu
  `v + k·rampa·Δt` (`k = 0` zákaz brzdění, `k = 1` přidání; rampy jsou obě 0,50 m/s², takže je to
  v amplitudě symetrické — zákaz ale pomůže jen když by robot brzdil, přidání vždy). Ověřeno v kódu,
  že smyčka jede **na 100 ms** (`Profile.Ts`, `ARBotRuntime.cs`), ne na 100 Hz — to je kadence IMU;
  okno proto musí být 2–3 takty a prediktivní časovač je nutnost, ne vylepšení. Který `k` má smysl,
  rozhodne náklon při druhé špičce rozdělený podle znaménka derivace příkazu (přirozený experiment
  ze čtyř kol Robotouru). Zatím jen úvaha, autor: „takhle mi to dává smysl".
- **Rozpracováno / další krok:** zkopírovat terénní záznamy ze zařízení; měřidlo dvojic špiček
  v `ARBot.Analyze` (+ co polární grid v té buňce viděl, + znaménko derivace příkazu); podle
  výsledku go/no-go a návrh (`plan-*.md`).

- **Večer: měřidlo napsané a obojí změřeno — `ARBot.Analyze bumps`** (`BumpReport.cs`). Terénní
  záznamy ze zařízení nakonec kopírovat netřeba: soutěžní kola **na tomhle stroji jsou**
  (`records/Robotour2026/`), a Kolo3b jich nese nejvíc (799 m jízdy, 147 tisíc vzorků VN100).
  Měřeno nad Kolem 3b, Kolem 4 (287 m), Kolem 3a (103 m), Kolem 3-návrat (125 m) a Kolem 2 (18 m).
  - ❌ **`lp-reflex-klopeni-zadni-kolo`: přes celý záznam dvojice špiček NENÍ** — tři nezávislé testy,
    všechny záporné. Autokorelace energie klopení **v dráze** (bez prahů, 677 m) jen jednotvárně
    klesá 0,29 → 0,03 a na obvodu kola 0,508 m nemá nic; **průměr přes 521 nejsilnějších rázů**
    (citlivější, protože průměruje jen skutečné rázy) je hladký pokles 14,8× → ~2× **bez hrbolku**
    kdekoli mezi 0,15 a 2 m; a 91,3 % spárovaných špiček je **pod náhodou** (Poisson dá 93,7 %).
    Příčina: ráz přijde jednou za **0,51 m** — není to řada oddělených nárazů, ale **souvislá
    vibrace**, na které se nemá co spustit. Kolo4 to reprodukuje.
  - ❌ **A brzdění klopení nezhoršuje.** Přirozený experiment, o který si záměr říkal, proběhl:
    klopení dopředu p50 **1,27°** při brzdění proti **1,19°** při držení — jenže tentýž rozdíl
    vyjde i u **prvních** špiček (1,20 / 1,18), takže je to „na hrbolaté zemi se častěji brzdí",
    ne „brzdění klopí". Navíc **není co zachraňovat**: p50 1,2°, p90 2,7°, gyrem potvrzené maximum
    ~6°, a smyčka v tu chvíli brzdí jen v **6,8–11,5 %** případů. Téma přepnuto na `odlozeno`.
  - ⚠️ **Jediná cesta, jak ten záporný výsledek vysvětlit jinak, je konstrukční** a ze záznamu
    se nezodpoví: *jezdí zadní kolečko ve stopě hnaných kol?* Když je uprostřed, nad místo po
    hnaném kole (±0,205 m od osy) nikdy nenajede a ozvěna nemůže existovat z principu. Zbylo jako
    otevřený krok — je to pohled do podvozku, ne měření.
  - ✅ **`lp-drsnost-povrchu-rychlostni-strop`: go/no-go změřeno a záměr to PŘEFORMULOVALO.**
    Drsnost je vlastnost **úseku**, ne bodu: nejhorší pětimetrové okno je **2,5× drsnější než
    medián** a podobnost dvou míst klesá pomalu (r = **0,80** na 5 m, 0,65 na 10 m, 0,44 na 20 m,
    0,19 na 30 m, tedy dekorelační délka ~20 m). Původní go/no-go („korelace jen do ~1 m znamená,
    že robot nestihne brzdit") se tím ptá na špatnou věc — strop nemusí předpovídat *tenhle* kořen
    z hloubky na 1,5 m, dá se postavit **z IMU podle toho, po čem robot už projel**, a problém
    s dosahem hloubky zmizí.
  - ⚠️ **Podmínka, než se z toho stane kanál mapy:** normalizovat drsnost na jednotku **dráhy**.
    Dnešní RMS rychlosti klopení koreluje s rychlostí okna r = 0,134 nad Kolem 3b (jelo se skoro
    konstantně), ale **0,822 nad Kolem 4** (0,29–1,02 m/s) — bez normalizace by mapa drsnosti byla
    zčásti mapou rychlosti a strop by se honil za vlastním ocasem (zpomal → vypadá hladce →
    zrychli). Táž kruhovost jako u `camerapose=fusion`; měřidlo tu kontrolu tiskne samo.
  - ⚠️ **VN100 sráží rychlost klopení na 0,69×** (směrnice 0,689 / 0,692 / 0,693 ve třech
    záznamech), takže filtrovaný úhel krátký ráz spíš podhodnocuje; klopení se proto měří oběma
    cestami.
  - **Konvence ověřené, ne předpokládané.** `YawPitchRoll(q, Euler.zxy)` ukládá do pole `Pitch`
    úhel prostřední rotace (kolem X), což by při FLU byl náklon **do strany** — podle algebry by
    tedy jména polí neodpovídala fyzice. Rozhodla data: proti náklonu z gravitace vyjde
    `ypr.Pitch` ↔ klopení dopředu r = **0,971** a `ypr.Roll` ↔ do strany r = **0,987**, tedy jména
    sedí a rychlost klopení je `gyroY` (r = −0,92 proti ose X 0,04). ⚠️ Samotné „robot stojí" na
    ten test **nestačí** — v depu s ním hýbe obsluha a bez sekundového vyhlazení spadla korelace
    na 0,12.
  - ⚠️ **Dvě pasti zapsané do měřidla**, protože obě by tiše zkazily výsledek: obvod kola je
    **0,508 m**, tedy týž řád jako rozvor (periodický jev od kola vypadá jako ozvěna — rozliší
    ho harmonické, proto se tiskne celá křivka), a **procento spárovaných špiček nic neznamená**,
    když je špička každých 0,5 m a okno 1 m široké (proto se vedle něj tiskne poissonovská
    náhoda). Třetí past kousla při psaní: vzorkování energie do mřížky **nejbližším vzorkem**
    zahodí při 0,2 m/s čtyři pětiny dat, a podvzorkování širokopásmového signálu ho **zbělí**,
    tedy smaže právě tu ozvěnu, která se hledá — vzorkuje se průměrem přes buňku.
  - **Ověřeno:** `dotnet build -p:Platform=x64`, měřidlo proběhlo nad pěti záznamy. Dokumentace:
    [occupancy-and-local-planning.md](occupancy-and-local-planning.md) („Hrboly a klopení"),
    [record-replay.md](record-replay.md) (`bumps`), registr přegenerován.

- **Večer podruhé: autor upřesnil, KDY se zakopávalo — a závěr se tím ve dvou bodech obrátil.**
  Kořeny pod asfaltem, Kolo3b **14:12:20–14:13:00**. Do měřidla přibylo `--from=`/`--to=`
  (hodiny ze záznamu i sekundy), `--detail=<n>` se **syrovým průběhem** události a rozhodčí
  „vzdálenost proti času".
  - ⚠️ **Oprava vlastní chyby č. 1: klopení malé NENÍ.** Ráno tu stálo, že největší výchylky
    (18,06°, 10,72°) jsou artefakty, protože je gyro nepotvrzuje (0,82°, 0,00°). Bylo to
    **obráceně — vadná byla kontrolní veličina**: `GyroNoseDown` integrovala přes celé okno, takže
    se u **kmitavé** události fáze nosem nahoru a dolů vyrušily. Po opravě (integrál se při změně
    smyslu nuluje) gyro tytéž události potvrzuje: **14,09°** a **14,35°**, celozáznamové maximum
    **19,32°**, rozkmit vrchol-vrchol **19,78°**. Zakopnutí 14:12:52: robot se předními koly
    vyhoupne na **+9,7°**, za 0,75 s se sklopí na **−9,9°** a vrací se rychlostí −95 °/s, přičemž
    rychlost kol kolísá 0,30–0,86 m/s. Je to skutečné zakopnutí a sedí na to, co autor viděl.
    *Poučení: když se dvě měřidla téže věci rozejdou o řád, podezřelé je to složitější.*
  - ⚠️ **Oprava vlastní chyby č. 2: konvence se nesmí určovat z okna.** Na 40 s je klidových
    vzorků pár set, osy se v bloku 1 nerozliší a výběr padne na `ypr.Roll` a gyro X místo
    `ypr.Pitch` a gyro Y — varování se vytiskne, ale zbytek reportu už počítá ze špatné osy.
    Konvence se teď určuje vždy z **celého** záznamu a teprve pak se ořezává okno.
  - ⚠️ **Mezitímní závěr „v úseku s kořeny druhý vrchol JE na 0,25–0,30 m" byl ODVOLÁN ještě týž
    večer.** Vyšel z **jednoho** okna na **jedné** ose dráhy; se změnou okna nebo osy mizí (viz
    níž). Téma vráceno na `otevreno` s jinou otázkou než ráno — ne „naprogramovat reflex", ale
    „existuje spouštěč?".
  - ✅ **Co po opravě platí dál, a silněji:** brzdění klopení nezhoršuje (1,54° proti 1,42°, ale
    tentýž rozdíl i u **prvních** špiček 1,55 / 1,41, a na gyrem měřené veličině rozdíl **žádný**
    — 2,60 proti 2,64°), takže `k = 0` odpadá a smysl by měl jen `k = 1`. Rychlost na klopení
    nemá vliv v rozsahu, ve kterém se jelo (1,4–1,5° od 0,4 do 1,2 m/s).
  - ✅ **A jedna věc se obrátila ve prospěch reflexu:** časový rozpočet je pohodlný. Od prvního
    znatelného pohybu k nejhoršímu sklopení je **0,5–0,75 s**, tedy **5–7 taktů** stomilisekundové
    smyčky; ranní obava „okno musí být 2–3 takty" vycházela z odstupu špiček (p50 0,34 s), ale na
    velkých událostech je času víc.

- **Večer potřetí: autor doplnil geometrii podvozku — a předpověď, která z ní plyne, se
  nepotvrdila.** Zadní kolo je **volně otočná ostruha MEZI hnanými koly**, rozvor při přímé jízdě
  **~0,35 m**, při manévrování se mění; ostruha tedy nejede ve stopě předních kol, **ale většina
  problémových defektů je příčná nebo tak velká, že zasáhne všechna kola**. Z toho plyne ostrá
  předpověď — ozvěna **na 0,35 m**, jen u **příčných** defektů a při **přímé** jízdě. Do měřidla
  přibylo `--rozvor=`, `--straight=`, dělení událostí podle odezvy do strany a druhá, na prokluzu
  nezávislá **osa dráhy** (rychlost *před* událostí × čas).
  - ⚠️ **Nepotvrdilo se.** Ve třech drsných úsecích Kola 3b je hodnota na 0,35 m u podmnožiny
    „příčný + rovně" **1,18 / 0,80 / 0,54** proti pozadí 1,50 / 0,92 / 1,72 — tedy **nikde nad
    pozadím**, a to právě tam, kde má být ozvěna nejsilnější. Vrchol přitom putuje mezi 0,28 a
    1,70 m, což je chování šumu.
  - ⚠️ **Ale ani vyvráceno to není**, a stojí za to vědět proč: po podmínce zbývá **6–12** událostí
    na úsek; **osa dráhy je právě v okamžiku události nespolehlivá** (odometrie se integruje
    z týchž kol, která přes hrbol šplhají a prokluzují, náhradní osa zase nepočítá se skutečným
    zpomalením — dávají 0,28 proti 0,23 m a ani jedna není pravda); **rozvor sám není konstanta**,
    protože se ostruha vytáčí, takže se ozvěna rozmaže přes interval; a ostruha je **lehce
    zatížená**, takže její ráz může být prostě slabý.
  - ✅ **Další krok proto není další měření nad Robotourem, ale ZÁMĚRNÝ POKUS:** přejet **jednu
    známou příčnou překážku** (lať, práh) několikrát rovně při **0,4 a 1,1 m/s**. Poměr rychlostí
    2,75 oddělí ozvěnu (pevná vzdálenost) od kmitu karoserie (pevný čas) jednoznačně — v závodních
    datech byl poměr jen 1,38 a předpovědi obou hypotéz se lišily o 0,09 m, tedy pod rozlišením.
    Deset minut u robota nahradí libovolné množství dolování z 800 m závodní jízdy.
  - *Poučení k zápisu: mezitímní závěr z jednoho okna a jedné osy neměl vydržet do večera. Když
    vrchol nepřežije změnu výběru, není to nález.*

- **Večer počtvrté: „lze tu nerovnost poznat z hloubkové kamery?" — na 1–3 m NE.**
  - ⚠️ **Nejdřív oprava předpokladu, který jsem dnes dvakrát napsal:** tvrdil jsem, že to ze
    záznamu nejde, protože polární grid svou drsnost neposílá a chtělo by to replay snímků.
    **Omyl** — grid se ukládá **uvnitř `CameraFrame`** (`CameraFrame.Grid`, FormatVersion 2, od
    1. 8. 2026) i se `StdZ`, `MeanZ`, `MaxZ` a třídou buňky. Nemuselo se přehrávat nic.
  - **Nový blok 9 měřidla** (`bumps --depth=<n>`, `BumpDepthReport`): hrbol je v okamžiku, kdy na
    něj najede přední náprava, pod počátkem tělesového rámce, takže se v gridu z dřívějšího snímku
    hledá pás kolem `x = Δs`. ⚠️ **Bez pózy schválně** (v Kole 3b skákala až o 4 m), z pásu
    ±0,30 m se bere **nejhorší** buňka (kolo najede na nejvyšší věc v cestě, ne na průměr), výška
    se měří proti **mediánu téhož prstence v témže snímku**. A hlavně proti **kontrolní skupině**
    obyčejných míst — bez ní by „StdZ 0,4 cm" neznamenalo nic.
  - **Výsledek** (okno 14:12:20–14:13:00, 1 025 snímků s gridem, 17 událostí, 2 160 nahlédnutí
    proti 5 677 kontrolním): `StdZ` p90 poměr hrbol/kontrola **0,95 / 0,98 / 0,91 / 1,68 / 1,02**
    na 0,5–3,0 m — kolísá kolem 1,0 bez trendu a ukazatele si odporují (na 2,0–2,5 m `StdZ` 1,68×,
    ale nejvyšší bod 0,93×). Podíl buněk `Obstacle` 2,6 / 2,5 / 9,0 / 8,4 / 5,2 % proti kontrole
    8,6 / 4,4 / 4,9 / 1,2 / 1,1 %, tedy v nejbližším koši je **kontrola vyšší**.
    ⚠️ Koš 3,5–4,0 m (`StdZ` 10,6×) se **nesmí** číst jako „daleko je to vidět" — v pásu jsou tam
    skutečné překážky (zeleň, zeď, lidé).
  - ⚠️ **Zbývá nevysvětlený rozpor:** z náklonu plyne, že kola stoupla o **~6 cm** (9,7° při
    rozvoru 0,35 m) během ~0,13 m dráhy, a takový útvar by vidět být **měl**. Buď je párování
    místa hrubší, než se zdá (chyba dráhy, boční posun, buňka ~7 × 9 cm ve 2 m), nebo to `StdZ`
    nezachytí, protože útvar leží celý uvnitř jedné buňky a proložení roviny ho pohltí.
  - **Praktický důsledek pro `lp-drsnost-povrchu-rychlostni-strop`:** cesta „drsnost z IMU podle
    toho, po čem robot už projel" je zatím **jediná změřeně nosná**; předpověď z hloubky dopředu
    se na těchhle datech nepotvrdila. Rozhodne ji týž **pokus se známou překážkou**, který má
    rozhodnout i ozvěnu — tam se ví, kde překážka je, a párování přestane být zdrojem pochybností.

- **ImageView: pravděpodobnost jako MASKA místo šedivé vrstvy** (na zadání autora).
  Do teď se pravděpodobnost kreslila do překryvného slotu jako **šedotónový obraz** a posuvník
  měnil průhlednost **celé vrstvy najednou**. Důsledek: místa s nulovou pravděpodobností ležela
  přes podklad jako **černá plocha** a místa s jedničkou jako bílá — podklad byl tedy zastíněný
  všude stejně, a nejvíc zrovna tam, kde se nic neděje.
  Nově je overlay **jednolitá černá s alfa kanálem = pravděpodobnost** (p = 0 → úplně průhledné,
  p = 1 → plná maska, mezi tím lineárně). Posuvník zůstal jako `Opacity` obrázku v XAML, takže se
  **násobí** s alfou pixelu a výsledná krycí síla je `posuvník × p`; při jeho změně se tedy nic
  nepřepočítává, skládá to vrstva.
  - **Jen v překryvném slotu** — jako *podklad* zůstává pravděpodobnost šedivá: kdo si ji dá do
    panelu místo obrazu, chce ji vidět, ne černou masku nad ničím. `Render()` proto dostalo
    příznak `overlay` (`RenderSlot` ho odvodí ze slotu).
  - ⚠️ Bitmapa musí být `AlphaFormat.Unpremul`; `Opaque` (jako u ostatních vrstev) by alfu zahodilo
    a maska by byla plná plocha.
  - ⚠️ **Maska byla proti ARBot2 ROZMAZANÁ — a první vysvětlení bylo špatně.** Autor to poznal
    na snímku obrazovky („na ARBot2 bylo to pokrytí ostré"). Nejdřív se usoudilo na **rozlišení**
    (ARBot2 prý počítal histogram v plném rozlišení snímku, tady je síť 128×128 a Avalonia to při
    zvětšování vyhlazuje) a vypnulo se vyhlazování. **Autor to opravil:** ARBot2 jel na **téže
    síti** na Coralu, takže rozlišení bylo stejné a příčina musí být jinde.
  - ✅ **Skutečná příčina: ARBot2 měl masku BINÁRNÍ.** `TFSemanticSegmentation.cs` v něm zapisoval
    rovnou rozhodnutí `p.Value = probability[idx] < probability[idx+1] ? 255 : 0` — ne
    pravděpodobnost. `OnnxBackProject` tady naproti tomu vrací **spojitých 0..255** (normalizuje
    výstup součtem kanálů), takže maska přechází plynule a působí rozmazaně. Léčba je tedy
    **prahování při kreslení**, ne vypínání vyhlazování; to se vrátilo zpět, protože ARBot2 ho ve
    WPF taky nechal na výchozím nastavení a hrana z binární masky je ostrá sama o sobě.
  - **Práh je 128 a není to odhad:** síť končí sigmoidou a výstup se normalizuje součtem kanálů
    právě proto, aby práh 128 dal **totéž rozhodnutí** jako původní `out[0] < out[1]` z ARBot2
    (viz [semantic-segmentation.md](semantic-segmentation.md)). Prahování je tedy přesná
    reprodukce toho, co ARBot2 dělal už při výpočtu.
  - ⚠️ **Prahuje se jen ZOBRAZENÍ.** Spojitá pravděpodobnost je data a bere si ji occupancy grid;
    zahodit ji už při výpočtu by ochudilo všechny ostatní konzumenty kvůli vzhledu jednoho panelu.
  - **Přepínač `Práh masky 0,5`** (checkbox v ovládacím řádku, `MaskThresholdOn`, výchozí zapnuto):
    vypnuto = plynulé krytí, na kterém je vidět, **kde si síť není jistá** — což prah zahodí.
    ⚠️ Přepnutí mění **bitmapu**, ne jen průhlednost, takže si vynutí překreslení obou overlayů;
    spolehnout se na další snímek nejde, ve View (pauza) už žádný přijít nemusí a přepínač by
    vypadal jako nefunkční.
  - **Ověřeno překladem** (0 chyb `CS`/`AVLN`); kopírování výstupu selhalo, protože aplikace
    zrovna běžela.
  - **Barva prošla kolečkem černá → červená → černá.** Autor zkusil červenou, nelíbila se, a na
    jeho pokyn se koukalo do **ARBot2**, jak se to řešilo tam — a vyšlo najevo, že ARBot2 měl
    v `Image<T>.ToMask()` **položku po položce totéž**, co byla první verze tady: černá,
    alfa = pravděpodobnost, `PixelFormats.Bgra32` (ve WPF nepremultiplikovaná), skládané jako
    samostatný `<Image>` nad snímkem se `Stretch="Fill"`, `Opacity="0.5"` a
    `IsHitTestVisible="False"`. Jediný rozdíl v ARBot3 je, že těch 0,5 je na **posuvníku**.
    Polarita sedí taky: `BackProject.Process` v ARBot2 vrací vysokou hodnotu tam, kde barva sedí
    na naučený histogram **cesty**, takže maska ztmavovala cestu — stejně jako dnes.
    Barva je v pojmenovaných konstantách `MaskB/MaskG/MaskR`, takže je to jednořádková změna.
  - ⚠️ Pořadí složek je **B, G, R** (`Bgra8888`), takže záměna se pozná až na obrazovce; ověřeno
    proti `RenderEdgesOverlay`, kde je `Mark(…, 0xF0, 0xAF, 0x4C, …)` komentovaná jako *modrá*.
    Na `AlphaFormat` přitom záleží **až u nenulové barvy** — u černé zůstanou nuly nulami, ať se
    násobí čímkoli, takže by se špatný formát (`Premul`) projevil teprve při změně barvy.
  - **Ověřeno překladem** (`ARBot` x64, plný build) a kontrolou pořadí složek proti existujícímu
    kódu; ⚠️ **vizuálně neproklikáno**. Soubor:
    [ImageDocument.cs](../Src/ARBot/ViewModels/ImageDocument.cs), `RenderProbabilityMask`.

- **Záznam obrazovky do mp4: zrušen limit délky a srovnána rychlost videa** (na zadání autora —
  15minutový záznam ze soutěže, zítra hodinový maraton).
  - **Limit 10 minut u mp4 zrušen.** Technický důvod neměl: snímky tečou přes `FfmpegPipe` rovnou
    do kodéru jako surové BGRA, takže paměť je konstantní a roste jen soubor na disku. Byla to
    pojistka proti zapomenutému nahrávání. ⚠️ **U GIFu limit zůstává a zůstat musí** —
    `palettegen` potřebuje celý stream a drží si ho v paměti.
    `Mp4MaxSeconds` je teď `double.PositiveInfinity`; `Remaining` se kvůli tomu změnilo na
    `TimeSpan?` (`null` = bez stropu), protože `TimeSpan.FromSeconds(infinity)` **vyhodí výjimku**
    a vracet nulu by volající četl jako „hned konec" a vypsal by to uživateli.
  - ⚠️ **Hotové video bylo kratší než skutečnost a jelo zrychleně.** ffmpeg dostává `-framerate 15`
    a **věří mu**, takže každý přijatý snímek považuje za 1/15 s; snímkování ale běží na
    `DispatcherPriority.Background` a při vytížení UI se tiky zpozdí. **Změřeno:** 10 snímků za
    3,26 s reálného času dalo video **0,667 s**, tedy skoro pětinásobné zrychlení.
  - **Dvě slepé uličky, obě zamítnuté autorem, a obě poučné.** Nejdřív doplňovat chybějící snímky
    podle **stopek** — náhražka. Pak nechat razítka na ffmpegu
    (`-use_wallclock_as_timestamps 1 -vsync vfr`); ověřeno měřením, že to funguje (2,934 s místo
    0,667 s při nezměněných 10 snímcích), ale autor upřesnil, že **video má odpovídat ZÁZNAMU**,
    ne tomu, jak dlouho ho aplikace přehrávala. A to jsou dvě různé věci, protože
    `ReplayPacing.RealTime` zpoždění **nedohání** — přehrávání je reálný čas *nebo pomalejší*.
  - ✅ **Řešení: řídící veličinou je ČASOVÁ OSA, ne počet tiků.** `ScreenRecorder.Timeline` říká,
    kde na ní jsme, a na sekundu osy odejde přesně `fps` snímků: když se posunula míň než o snímek,
    snímek se vůbec nepořizuje; když o víc, chybějící se doplní kopiemi. V režimu View je tou osou
    **čas záznamu** — přibylo `FileMessageSource.ReplayTime` (razítko poslední přehrané zprávy
    proti první). V Run zdroj souboru není, osa zůstane `null` a měří se stopkami, což je tam
    správně.
  - ✅ **A autorův nápad odstranil i ty kopie:** délku a počet snímků nese samotný záznam, takže
    z nich jde spočítat **skutečná snímková frekvence** a nahrávat rovnou jí. Přibylo
    `FileMessageSource.FrameRate` (z indexu, bez čtení snímků) a `ScreenRecorder.FpsOverride`.
    Nad `Kolo2.rec` vyjde **8,5 sn/s** (997 snímků / 2 kamery / 58,6 s) — výchozích 15 fps tam
    tedy vymýšlelo skoro polovinu snímků. ⚠️ Počítá se **maximum přes kamery**, ne prostý počet
    `CameraFrame`: kamery jsou dvě, takže by frekvence vyšla dvojnásobná a video by běželo dvakrát
    rychleji. Frekvence se už jen snižuje pod výchozí hodnotu formátu.
  - ⚠️ **Novější ffmpeg by nepomohl** a není potřeba ho instalovat: surové video v rouře žádná
    razítka nenese, takže vlastní čas snímku se ffmpegu předat nedá v žádné verzi. Proto
    převzorkování na naší straně a pevné `-framerate`.
  - Ověřeno překladem a měřením chování ffmpegu proti známému časování (tabulka v
    [screen-capture.md](screen-capture.md)); ⚠️ **celá cesta z běžící aplikace nevyzkoušena** —
    před maratonem stojí za to nahrát minutu záznamu a porovnat délku videa s délkou toho úseku.
    Soubory: `ScreenRecorder.cs`, `FfmpegPipe.cs`, `FileMessageSource.cs`,
    `MainWindowViewModel.Capture.cs`.

- **Replay: posuvník poskakoval do stran a měl nad sebou místo navíc** (na zadání autora).
  - ⚠️ **Poskakování mělo konkrétní příčinu:** popiska vlevo od posuvníku je `Position/Maximum`
    a sedí ve sloupci `Auto`. Na **začátku** přehrávání se pořadí rychle mění 0 → 9 → 10 → 99 →
    100, tedy se mění i **šířka** textu, sloupec se přizpůsobuje a posuvník vedle něj se posouvá.
    Léčba: pořadí se doplní mezerami na šířku celkového počtu (`PadLeft`), font je monospace
    (Consolas), takže šířka je od té chvíle konstantní; změní se už jen při načtení jiného
    záznamu, kdy se mění `Maximum`. *Hezké na tom je, že se ta vada projeví jen v první vteřině —
    přesně tak ji autor taky popsal.*
  - **Místo nad posuvníkem**: výchozí Fluent styl si pro `Slider` bere 32 px a drážka je
    uprostřed, takže nad ní zbývá volno. Sraženo na `MinHeight="24"` (palec má 20 px, takže se
    neořízne) a okraje panelu zmenšeny (`8` → `8,4,8,8`, řádek `6` → `4`).
    ⚠️ Kdyby to pořád bylo moc, další krok jsou prostředky tématu `SliderPreContentMargin` /
    `SliderPostContentMargin` (rezervují místo na stupnici, kterou tady nepoužíváme) — ty se ale
    resolvují **až za běhu**, takže by se překlep neprojevil při překladu, a proto se na ně
    nesáhlo jako první.
  - Ověřeno překladem (0 chyb `CS`/`AVLN`); ⚠️ vizuálně neproklikáno.

- **ImageView: oba snímky se dotýkají** (na zadání autora — „lépe to odpovídá pohledu z robota",
  kde jsou kamery vedle sebe). ⚠️ **Nestačilo zrušit okraje mezi sloupci:** `Viewbox` se
  `Stretch="Uniform"` své dítě **centruje**, takže když je sloupec širší, než odpovídá poměru
  stran snímku, zbude prázdné místo po **obou** stranách každého snímku a mezera zůstane i při
  nulovém okraji. Léčba je **zarovnání k vnitřní hraně** — levý `Viewbox`
  `HorizontalAlignment="Right"`, pravý `Left`; snímky se tím potkají uprostřed a prázdné místo
  odejde na vnější kraje.
  - Popiska **pravého** panelu se posunula k pravému okraji: vlevo by po téhle změně seděla přímo
    na spoji a překrývala konec levého snímku. Obě popisky jsou teď ve vnějších rozích.
  - Ověřeno překladem; ⚠️ **vizuálně neproklikáno** — spoléhá se na to, že `Viewbox` s nastaveným
    `HorizontalAlignment` pořád škáluje na velikost buňky (měří dítě, spočítá `Uniform` škálu
    a vrátí zmenšenou velikost), jen ji zarovná jinam. To je chování, které stojí za to vidět.
    Soubor: [ImageDocumentView.axaml](../Src/ARBot/Views/ImageDocumentView.axaml).

## 2026-09-21

- **Večer: hodnota limitu zvolená z Robotouru** (`lok-koridor-skoky-pozy`, záznamy jsou na tomto
  stroji v `records/Robotour2026/`): `ARBot.Analyze corridorstd Kolo3b.rec / Kolo4.rec --slew=`
  → **`corridorslew=0.5`** (největší hodnota bez kalibrovaného kroku nad 0,3 m v obou záznamech;
  1,0 nechá v Kole 4 23 kroků do 0,46 m, 0,3 prodraží drift p50 0,21 → 0,37 / 0,19 → 0,77 m).
  Pro kurz přibyl **blok 4b** (`--hslew=`) a ukázal, že korekce kurzu z koridoru jsou **max 2°**
  (K p50 0,07) — **„−59°" u skoků z 19. 9. byl směr posunu, ne otočení pózy** (opraveno v docs
  i v komentáři analyzátoru); **`corridorheadingslew=3`** je pojistka na dlouhou mezeru bez
  koridoru, v replayi nestojí nic. Obojí v `config/pi-provoz.cfg`, výchozí v registru dál 0.
  ⚠️ Nález o měřidle: `K_eff` (okno 50 ms) krok podceňuje — skok 14:25:05 byl 4 dílčí skoky
  = 5,81 m za 1,6 s ≈ celé `K·ν`; fúze rozkládá, ne tlumí (otevřený krok v registru).
  ⚠️ Na zařízení s limitem nejelo. Detail:
  [map-correlation-localization.md](map-correlation-localization.md), „Změřeno nad Kolem 3b a 4".
- **Limit kroku korekce z koridoru** (`lok-koridor-skoky-pozy`): autorův návrh „korekce posílaná
  do EKF nesmí být větší než limit" rozpracován jako **rychlostní limit uvnitř filtru**:
  `IMeasurement.MaxStep` + `Ekf.UpdateStep` nafoukne `R` tak, aby krok podél osy měření vyšel
  přesně na `L = slew × Δt` (Δt od předchozího odeslání, ořez 0,02–1 s); měření se nezahazuje,
  zbytek inovace stáhnou další měření, `P` zůstane konzistentní. Parametry `corridorslew=` [m/s]
  a `corridorheadingslew=` [°/s], **výchozí 0 = dnešní chování**; kurz má vlastní limit, protože
  otočení pózy posouvá world-kotvený grid o `R·dθ`. `MeasurementDiagMsg` v3 (`RInflation`,
  `StepLimited`) + dva sloupce telemetrie. `ARBot.Analyze corridorstd --slew=` (blok 4) dělá týž
  kalibrovaný 1-D replay pro kandidáty limitu, `corrections` nový blok „limit kroku". Řetěz
  ověřen 45s simulací (1 310 měření v záznamu s v3, limit zasáhl 2×, blok 4 stropuje krok přesně
  na limit). ⚠️ **Nad Kolem 3b/4 neměřeno** (záznamy nejsou na tomto stroji) — hodnotu autor
  nastaví večer z logu; profil zatím 0. ⚠️ Na zařízení neběželo.
  Rozhodnutí (proč ne ořez inovace, ne σ, ne `PoseSlew`): [decisions.md](decisions.md).
  Testy Common 1 608 / Runtime 140 / HAL 115.
- **Nález `lok-skok-pozy-nedetekce`:** autor z náhledu webu a z měření ví, že `PoseJumpDetector`
  při skocích z 19. 9. **grid nesmazal** (robot se ocitl mimo sjízdnou oblast ve staré mapě).
  V kódu je vysvětlení: `Check` při `dt ≤ 0` (přehozená razítka snímků dvou kamer) pózu jen
  zapamatuje a skok nekontroluje. Zapsáno do registru, neopraveno (s limitem kroku detektor chránit
  nemusí; oprava chce nejdřív změřit podíl snímků s `dt ≤ 0`).
  Detail: [map-correlation-localization.md](map-correlation-localization.md), „Limit kroku korekce".
- **Registr: `mise-robotour` přepnuto `v-kodu` → `hotovo`** (`vyreseno` 19. 9. 2026). Commit
  `bcb5e09` z 20. 9. označil krok „Ověření na zařízení (fáze 7)" za hotový (Kolo3b: depo →
  nakládka → vykládka naostro, čtení QR v každém kole), ale stav tématu a věta „na zařízení mise
  neběžela" v popisu zůstaly staré. Do depa robot nedojel — to nese `nav-phi-obracena-hrana`,
  nálezy ze soutěže mají vlastní témata `mise-robotour-*`. Výstupy přegenerovány (`ukoly.cs`,
  `menu.cs`).
- **Registr: `lp-omega-dif-faktor-a-znamenko` uzavřeno** (`v-kodu` → `hotovo`, rozhodnutí autora):
  otevřený krok „změřit znaménko příkazové rotace `+ω` ve stoje" nahradila jízda — robot od 7. 9.
  venku sleduje dráhu (FreeRun, Track, Robotour) a s otočeným znaménkem by od ní zatáčel a regulátor
  by divergoval. Upraven komentář v `ControlLoop.OnTick` a sekce v
  [path-following.md](path-following.md) (rozbor nesrovnalosti zůstává jako záznam).
- **Audit registru: všech 85 otevřených a „v kódu" témat proti devlogu, docs a gitu** (na pokyn
  autora; šest paralelních průchodů po oblastech, změny aplikovány jen s konkrétním důkazem).
  - **Uzavřeno 8 témat** (`v-kodu`/`otevreno` → `hotovo`), všechna s důkazem z jízd 17.–20. 9.:
    `lp-robot-se-plazi-vyhlazovani` (18. 9. vCmd p50 1,0 m/s), `nav-osm-josm-action-delete`
    (`MapMsg` v záznamech z 19. 9. má 209 uzlů = síť po opravě), `lok-koridor-merici-rezim`
    (odtlumené hodnoty projety na Robotouru, rozbor 20. 9.), `lok-koridor-gating-a-gate-mimo-koridor`
    (Soft gate na zařízení: 1 404/1 404 přijato), `mise-robotour-bez-operatora` (Kolo3b),
    `mise-track-prichyceni-predem` (17./18. 9.; hlášený zásek má vlastní `prov-*` témata),
    `prov-start-po-rebootu` (boot 17. 9. 16:22 po vypnutí obsluhou, provoz 19. 9.),
    `prov-deadlock-mise-webstatus` (≥ 10 voleb mise ze stránky bez záseku — důkaz statistický).
  - **Posunuté kroky** bez uzavření: magcal mazání registru 23 na senzoru (17. 9.), `WedgeFiller`
    na zařízení (odvozeno z linie binárky, účinek nezměřen), zrušená příčná brána (inovace do
    6,1 m došly do fúze), čtení QR na stanovišti (19. 9.), `mapprune` (kód přijat ze servisní
    zóny od 2. kola), trasa a plán na stránce (17. 9.), web (Source = workflow, doména
    `arbot.cz` živá — ověřeno `gh api`, datum přepnutí nezapsané).
  - **Opravený fakt:** řádek `corridorsend=false` v profilu **byl** 15.–17. 9. (`0e34771`, měřicí
    jízda 16. 9. s ním jela) a odstranil ho autor v `8bf1081`; tvrzení „nikdy neplatilo"
    v `CLAUDE.md` a ve dvou tématech opraveno.
  - **Zastaralé `ceka_na`** na `hw-zelezo-od-kabelu-kamer` (hotovo 18. 9.) vyprázdněno u sedmi
    témat; `lok-korelace-tri-podminky-naostro` už nezablokuje koridor (šel naostro bez nich),
    závislosti přesměrovány na `lok-koridor-skoky-pozy`.
  - **Docs:** zastaralé „na zařízení neběželo" opraveno v `osm-nav.md` (JOSM, `mapprune`),
    `robotour-mission.md` (jméno kamery, `depothdop`, `mapprune`), `track-mission.md` a `CLAUDE.md`.
  - **Rozhodnutí autora týž den:** uzavřeno dalších pět — `lp-cil-astar-zona` (rozbor gridu
    přesunut do `lp-zasek-v-blokovane-mape`), `lok-sirka-odhad-bez-brany` (doladění prahů bez
    naléhavosti), `mise-qr-cteni` (doba dekódování škrtnuta), `mise-qr-jmeno-kamery` (autor řádek
    „na obrázku (čte QR)" na soutěži viděl); Google Sites zrušeny 18. 9., doména `arbot.cz` tedy na
    Pages nejpozději od té doby; článek „Tuhnutí MD23" a dva mrtvé odkazy se hledat nebudou
    („velká historie"), takže `web-arbot-cz-github-pages` je tím uzavřené.
  - `lok-koridor-prah-inlieru-prisny` uzavřeno rozhodnutím autora: `MinInliers` zůstává 25
    (20 dává podle měření z 18. 9. jen ~7 % koridorů navíc za horší šířku), A/B se nedělá.
  - **Zbývající otázky** (v registru nezměněno): `lok-gps-casova-korelace` (Kalmanovo zesílení 0,32/0,29 v popisu
    není v žádném dokumentu doložené, proti 0,0023 z 6. 9. je o dva řády výš);
    `hw-d435-query-pamet` (25 MB/dotaz proti 7 829 marným dotazům 14. 9. bez potíží).
  - **Mimo registr:** neverzovaný `models/ds_train/` (879 párů, 41 MB, originální trénovací sada
    z Drive z 7. 9.) není v `.gitignore` ani v `models/README.md`; fail-rámec motorů
    v `SDC2160Ex` nezanechává stopu v Trace; `PerfMsg` CPU procesu neodpovídá zátěži (14. 9.);
    uťatý záznam 18. 9. bez přiřazení k tématu.
- **Registr: `lp-regulator-zapadka-lookahead` uzavřeno** (`v-kodu` → `hotovo`, `vyreseno` 18. 9.):
  otevřený krok „potvrdit na zařízení, že robot dosáhne povolené rychlosti" už byl změřený 18. 9.
  v rámci `lp-robot-se-plazi-vyhlazovani` (`vCmd` p50 1,0 m/s při `maxspeed=1`), jen se nepřenesl
  do tohoto tématu. Zakomentovaná původní varianta regulátoru v kódu tím ztratila důvod zůstat;
  zatím neodstraněna.

## 2026-09-20

- **Rozbor jízd z Robotouru** (`records/Robotour2026/*`, nový `ARBot.Analyze nav`: skoky pózy,
  stavy lokálního plánu, uzavírání hran s odhadem detektoru, přeplánování, `--phi=` časová řada).
  Autorovy postřehy potvrzené a vysvětlené:
  - **„Zamítl pěknou cestu a přeplánoval" / „uzavřel všechny cesty" = chyba výpočtu φ**
    (`nav-phi-obracena-hrana`): `ComputePhi` bralo `1 − t` z hrany od `NearestNode`, ale
    `fix.CurrentEdge` byla její obrácená orientace, takže φ při jízdě po trase rostlo o 1 s/m
    a detektor B po každých 20 m penalizoval/uzavřel správnou hranu (Kolo3b 16×, Kolo4 9×, pokles
    φ −11…−20 s při plánu Ok). Ve 4. kole to vedlo trasu do úzké pěšinky a k uváznutí. **Opraveno**,
    regresní test oběma směry; uzavření/penalizace jdou nově do Trace (dřív nikam). ⚠️ Na zařízení
    neběželo.
  - **Skoky pózy na rovných úsecích jdou za koridorem** (`lok-koridor-skoky-pozy`): 14 z 14 (Kolo3b)
    a 9 z 9 (Kolo4) skoků 0,6–4 m do 0,1 s po přijatém měření `Corridor`, v sériích jedním směrem;
    koridor přijat 1 404 z 1 404, NIS max 443 (soft gate). Po skoku `EscapingBlocked`. Změřeno,
    neopraveno — léčba se má vybrat z dat.
  - Ověřeno na HW: armování s `depothdop=3` (HDOP 2,71 a 2,15), čtení QR v každém kole, poprvé celý
    průchod depo → nakládka → vykládka na skutečném robotu (Kolo3b).
  - **`corridorstd=` proměřeno** (nový `ARBot.Analyze corridorstd`, 1-D protifaktický replay
    kalibrovaný skutečnými kroky): kroky > 0,3 m zmizí při 0,5–1,0 m (Kolo3b 21 → 1 → 0), 5 m
    nepřidá nic a srazí informaci koridoru na 6× GPS; cena je pomalejší stažení driftu (odchylka
    p50 0,8–1,3 m). Inovace p50 0,06 m, ale 36 nad 2 m v sériích na téže hraně — koridor stáhl za
    jízdu 20–28 m driftu, je jediná příčná reference (GPS 30×HDOP). Hodnota v profilu nezměněna;
    správná léčba je rychlostní limit korekce. Detail: [map-correlation-localization.md](map-correlation-localization.md).
  - **Rychlostní limit korekce: rozepsán a týž den zahozen.** Návrh `PoseSlew` (offset na výstupu
    fúze mezi přesným stavem a pózou pro řízení, dotahovaný omezenou rychlostí; `RobotStateMsg` v2
    s offsetem) autor po rozboru zamítl: dvě pózy v systému by rozešly vizualizaci, `PoseAtCapture`,
    FreeRun i korekční zprávy, a offset nebyl funkcí času dotazu `GetStateAt(t)`. Kód vrácen do
    stavu před tím (`git checkout`), v repu nezůstalo nic. Léčba skoků zůstává otevřená
    v `lok-koridor-skoky-pozy`; před dalším kódem se má probrat varianta uvnitř filtru.
  Detail: [global-navigation-runtime.md](global-navigation-runtime.md), „Robotour 19. 9. 2026".
  Testy Common 1 603 / OsmNav 165 / Runtime 140.

- **Článek o Robotouru 2026 na web** (`web-clanek-robotour-2026`): `web/pages/robotour-2026.html`
  — předkolo (jméno kamery), 1. kolo (HDOP, ostrov), 2. kolo (baterie: medián 10,6 V, konec 10,0 V
  proti 12,1 V dopoledne a 12,5 V po nabití — změřeno z `MotorStateBase` v `Kolo2.rec`), 3. kolo
  (celé doručení, 830 m, 16 penalizací) a 4. kolo (9 penalizací, pěšinka) s vysvětlením z rozboru výše;
  snímek s QR kódem z pravé kamery (`assets/img/clanky/robotour-2026-qr.jpg`, z `mission --png`).
  Odkaz v seznamu článků na *Umístění v soutěžích*, stránka ve skupině v `tools/menu.cs`. Nový nález
  z toho: napětí baterie není na stránce náhledu a nic na něj nevaruje (`prov-baterie-na-strance`).

## 2026-09-19

- **Nález ze soutěže: skener QR na robotu nedostal jediný snímek** (`mise-qr-jmeno-kamery`).
  Otázka „proč robot v misi Robotour nepřečetl kód" nad `records/test/20260919-092933.rec`:
  mise prošla do `Servicing` za 5 s a stála v něm 239 s pod drženým stopem, `QrCodeMsg` v záznamu
  žádná — ale offline dekodér nad týmiž snímky čte kód v **725 z 3 957** (levá ~685×, pravá 40×).
  Příčina: skutečná D435 se jmenuje **`Right 740112071021`**, skener porovnával celé jméno
  s `Right`; virtuální kamera vrací holý název, takže simulace i testy procházely. Druhá past:
  stránka náhledu kreslila **první kameru ve slovníku** (levou), takže obsluha ukazovala kód levé
  kameře, zatímco se četlo z pravé (levá ho trefila 09:30:04, pravá 09:31:25).
- **Hotovo (v kódu, ⚠️ na zařízení neběželo):** `QrScanner.CameraMatches` (shoda na první slovo
  jména; 2 testy, 21 QR testů zelených), stránka náhledu kreslí kameru, ze které se čte QR
  (`WebStatus.PreferredCameraName`, řádek „na obrázku (čte QR)"), nový rozbor
  **`ARBot.Analyze mission`** (časová osa fází a stopu, servisní okna, snímky živým dekodérem,
  hlášení „k nastavené kameře se nehodí žádné jméno v záznamu"). Nouzové obejití bez binárky:
  `qrcamera=` (prázdné = všechny kamery). Detail: [robotour-mission.md](robotour-mission.md),
  „Skener na robotu nedostal jediný snímek".
- ✅ **Čtení kódu na robotu potvrzeno** dalšími záznamy téhož dopoledne (`20260919-100414`: 2 `QrCodeMsg`
  a kód přijat; `-101057`: 535; `-101903`: 195).
- **Nález 2: mise se 158 s nezarmovala** (`mise-robotour-depothdop`, `20260919-101546.rec`): kritérium
  je HDOP ≤ 2,0 + ≥ 6 družic nepřerušeně 5 s; mezi budovami byl HDOP 1,74–2,95 (p50 2,30), vyhovovalo
  4,7 % fixů, nejdelší série 3 s. „Sigma 60–70 m" na stránce je `gpsposstd × HDOP`, ne kritérium.
  **Hotovo (v kódu):** parametr `depothdop=` (default 2,0), `pi-provoz.cfg` = 3,0; blok 1b
  v `ARBot.Analyze mission` (HDOP percentily, % vyhovujících, nejdelší série pro 2,0/2,5/3,0/4,0).
- **Nález 3: kód se četl, mise ho zamítala a stránka to neukázala** (`mise-robotour-mapa-ostrov`,
  `-101057`, `-101903`): „nevede trasa (je mimo mapu?)" pro cíl, který je přesně uzel mapy. Podle
  `MapMsg` a `GlobalNavMsg` ze záznamu má síť **2 komponenty**; robot stál na náměstí
  (`highway=pedestrian` + `area=yes`, way 956523901), spojeném se sítí jen `steps`, které profil Robot
  nepouští. **Hotovo (v kódu):** stránka má řádky „QR kódy" a „kód ZAMÍTNUT" s důvodem, hláška říká
  „z místa, kde robot stojí … síť rozpojená", nový `ARBot.Analyze route` (komponenty, cesty ostrova,
  nejbližší dvojice uzlů) a blok 1c v `mission`. **Mapu musí spojit člověk v JOSM.** Testy: Common 344
  (mise + konfigurace), Runtime 140. Detail: [robotour-mission.md](robotour-mission.md).
- **Ostrov je skutečný** (autor: robot tam nevyjede, GPS ho tam posadila) → mapa se neopravuje,
  **ostrovy se zahazují při načtení** (`mapprune=`, výchozí true, `NetworkIslands`: komponenty pod
  profilem Robot přes sdílené uzly, nechá se ta s největší délkou cest v metrech; co se zahodilo, jde do
  Trace). Offline z pózy na náměstí: přichycení na chodník 2,4 m, cíl dosažitelný 393 m. Testy 5 + 324
  (OsmNav, konfigurace) + Runtime 140. `ARBot.Analyze route` dělá totéž (`--noprune` vypne).
- **Nasazeno a odjeto 2. kolo Robotouru** (autor) — po ~50 m došla baterie robota.
- **Změna pravidel Robotour: další nakládka po vykládce** (`mise-robotour-dalsi-nakladka`). Servisní
  okno u vykládky má zapnutý skener; přečtený kód = místo další nakládky, uvolnění stopu bez kódu =
  depo (`CodeExpected` vs. `CodeRequired`). Nové hlášení `MissionWait.QrCodeOrRelease` na stránce
  i v UI panelu, `MissionMsg` verze 7 (`Deliveries`, `NextPickupChosen`). Testy: mise 180 (3 nové,
  2 přepsané), Common 1 601, Runtime 140; buildy Headless i UI. ⚠️ Na zařízení neběželo.
- ✅ Průchod s další nakládkou **proklikán autorem v Avalonii na virtuálním HW**.
- ⚠️ **CI `generovane-soubory` spadlo** na commitu `53878fd`: po `tools/ukoly.cs` se nepustil
  `tools/menu.cs`, takže `web/pages/historie.html` šla do gitu s **prázdnou hlavičkou** bez menu.
  Opraveno přegenerováním v povinném pořadí (obojí je idempotentní, druhý běh nic nemění);
  pravidlo v CLAUDE.md teď oba kroky jmenuje.
- **Další krok:** nasadit binárku i profil; ověřit na robotu armování s `depothdop=3`, přijetí kódu
  z náměstí (`mapprune`), zobrazení zamítnutí na stránce a průchod vykládka → další nakládka.

## 2026-09-18
- **Menu webu má generátor** (`web-menu-generator`) — *z dotazu autora* („přišlo mi komplikované
  dávat menu na 22 míst a bude jich více“). Hlavička `<header class="sitehead">` byla opsaná
  v 21 HTML + v `tools/ukoly.cs`; `web/README.md` to vedlo jako vědomý dluh od 16. 9.
  - **Hotovo:** `tools/menu.cs` drží menu na jednom místě a přepisuje ten blok ve všech
    `web/**/*.html`. Z `tools/ukoly.cs` menu zmizelo — vypisuje prázdné
    `<header class="sitehead"></header>` a naplní ho až `menu.cs`, **pořadí je proto povinné**.
    CI job přejmenován na `generovane-soubory`: pustí obojí a pak
    `git diff --exit-code -- doc/ukoly.md web/`.
  - **Silné ověření převodu:** **první běh nepřepsal ani jeden z 21 souborů** — generátor vyrobil
    bajt po bajtu totéž, co tam bylo ručně. K tomu proklepnuté obě chování, kvůli kterým nástroj
    vzniká: změna jedné položky propadla do všech 21 stránek, a stránka, kterou `menu.cs` nezná,
    skončí kódem 1 a nepřepíše nic.
  - **Vedlejší zisk:** `class="on"` se přestalo udržovat ručně. Stránka bez vlastní položky
    v menu je zapsaná ve **skupině** (články o soutěžích, technické články) a zvýraznění vyrábí
    generátor — dřív to bylo pravidlo uložené jen v hlavě.
  - **Zamítnuto: Jekyll (`_layouts`) i skládání stránek až ve workflow.** Obojí by porušilo to
    hlavní, co o složce `web/` platí: **je přesně tím, co se publikuje**, takže se dá prohlédnout
    lokálně a rozbitý výstup se pozná před pushem, ne až na živém webu. Generátor tuhle vlastnost
    zachovává — v souborech pořád leží hotové HTML, jen ho nepíše ruka.
  - ⚠️ **Konce řádků se přebírají ze souboru**, ne natvrdo LF: `.gitattributes` má `* text=auto`,
    takže pracovní kopie je na Windows CRLF a na CI LF. Pevné `\n` by na Windows vyrobilo míchané
    konce řádků a CI by hlásilo rozdíl, který v repu není.
  - ⚠️ **CI to neběželo** (nepushováno), stejně jako u kroku z 17. 9.

- **Web: článek o regulátoru + skupina „Technické články"** (`web-clanek-regulator`) — na zadání
  autora („v podobném stylu jako *Model podvozku* a *Detekce kraje vozovky*").
  - **Stránka** `web/pages/regulator-sledovani-drahy.html`: rozdělení plánování/exekuce a proč ne
    proporcionální řízení; odvození poloměru oblouku vepsaného do rohu z tolerance uzlu
    (`R = ε·cos(θ/2)/(1−cos(θ/2))`), strop `v = ω_max·R`, brzdná obálka ze zpětného průchodu,
    exekuce každých 100 ms a převod `ω → dif` včetně té půlky. Vzorce (1)–(11), tři ručně psaná
    inline SVG (roh s obloukem, graf obálky, schéma zpětné vazby), souřadnice **dopočítané
    skriptem** z týchž vzorců, které stránka odvozuje.
  - **Pointa článku je západka z 14. 8. 2026**: omezovač `v ≤ d/(k·T_rot)` dostával
    `d = max(d_min, τ·v)`, tedy veličinu odvozenou z vlastního výstupu. Na stránce je ukázané,
    že větev `τ·v > d_min` je nesplnitelná, takže se soustava sesune na podlahu
    `d_min/(k·T_rot)` = **0,048 m/s** — přesně to naměřené — a že by se smyčka otevřela jen při
    `T_rot ≤ 75 ms`, tj. odchylce pod 2,3°.
  - ⚠️ **Čísla se nepřebírala z `path-following.md`, ale počítala z `Profile.cs` — a rozešla se**
    (`lp-path-following-stara-cisla`, nové téma): dokument má u tabulek „hodnoty z `Profile`",
    ale počítá s `v_max` 0,8 m/s a `a` 0,2 m/s², kdežto kód má **1,2 a 0,5**. Proto v článku
    vychází náběh rotace 3,2° (ne 8°) a zlom mezi limitem otáčení a `v_max` na 32° (ne ~40°).
    Závěry dokumentu tím nepadají, konkrétní čísla v obou tabulkách ale neplatí. **Neopraveno** —
    je to samostatná práce v `doc/`.
  - **Menu se přestalo prodlužovat s každým článkem** — *na pokyn autora* („dal bych to do
    vlastního menu, časem podobných článků bude víc"). *Model podvozku* a *Detekce kraje vozovky*
    z lišty zmizely, nahradil je rozcestník `pages/technicke-clanky.html` se třemi kartami; na
    článcích nese `class="on"` položka *Technické články*. Přepsáno mechanicky ve **21 HTML
    + generátoru** `tools/ukoly.cs`, `historie.html` přegenerovaná (diff nulový), na úvodní
    stránce dvě karty nahradila jedna. Zkontrolováno, že všech 355 lokálních odkazů na webu vede
    na existující soubor.
  - **Zamítnuto: rozbalovací podmenu v liště.** Lišta by rostla donekonečna, dropdown chce vlastní
    CSS a na dotykovém displeji se hover chová hůř; rozcestník stojí jednu kartu. *(Druhý tehdejší
    důvod — „menu je natvrdo ve 22 místech“ — padl ještě týž den, viz záznam o generátoru výš.
    Rozhodnutí na něm nestálo a platí dál.)*
  - **Ověřeno** proklikáním v prohlížeči (MathJax, SVG, tmavý podklad, průchod menu → rozcestník
    → článek). Kód robotu se nedotklo nic.

- **Příčná brána koridoru zrušena** (`lok-koridor-pricna-brana`) — vzniklo z dotazu autora
  „na kolik je nastaven parametr ovlivňující příčnou bránu?" nad `20260917-160558.rec`, kde
  koridor přijal 16 měření za 339 s.
  - **Nález:** `MaxLateralDisagreementM = 1,5 m` je **hardcoded konstanta bez klíče** — a hlavně
    testuje **doslova tutéž veličinu** jako `EdgeAssociator` o pár řádků výš (`dLat =
    corridor.Lateral − axis.Lateral`), jen pevným pravítkem místo χ² proti kovarianci pózy, a stojí
    **až za ním**. Nad tím záznamem zahazovala 81,8 % cyklů s hranou při σ polohy 3,73 m, tedy
    brána na 0,4 σ vlastní nejistoty.
  - **Námitka autora, která to rozhodla:** „když robot vidí, že je na cestě, je jediná otázka,
    jestli není v mapě lepší cesta — a to už řešíme; připustím-li, že GPS může dát víc než 5 m
    chybně, pak je práh 1,5 m příliš přísný." Sedí to: na otázku „která cesta" je od 16. 9.
    `EdgeAssociator`, na „jak velká odchylka" `GateMode.Soft` ve fúzi.
  - **Proč zrušit a ne přenastavit:** rozsah `dLat` je omezený konstrukcí (≲ 10 m), takže práh
    „jen jako pojistka" by byl mrtvý kód, a nižší řeže do živého. Autor: *„v tomhle případě bych
    to smazal rovnou, myslím si, že je to už překonané."*
  - **Hotovo:** brána i `MaxLateralDisagreementM` pryč (hodnota enumu `LateralDisagreement = 6`
    **zůstává** kvůli čtení starších `.rec`), report v `ARBot.Analyze corridor` překlopen na
    „nad bývalou branou" + varování u starších záznamů, tři testy otočené/nové. Build a testy
    pod `x64`: **1 577 / 140 / 115**.
  - **Vedlejší zisk:** odemklo se **učení šířky** — `widths.Add` stálo až za tou bránou, takže při
    póze mimo vozovku se estimátor nenaučil nic → `WidthNotTrusted` → hrana němá. Týž zámek, jaký
    se 15. 9. odstraňoval o patro níž.
  - **Rozhodnutí:** viz [decisions.md](decisions.md), 2026-09-18.
  - ⚠️ **Další krok:** přeměřit `ARBot.Analyze corridor` nad `20260917-160558.rec` (autor ho teď
    nemá po ruce) — zajímá kolik cyklů projde a jaké je rozdělení `AssocChi2`. **Na zařízení
    neběželo.**
- **Rozbor prvních jízd s korekcemi z koridoru NAOSTRO** (`records/test/20260918-154028.rec`,
  `-155329.rec`) — *zadání autora:* „robot se pěkně snapoval na koridor, prověř kvalitu koridoru
  a pozorování hrany cesty pomocí D435." Detail a tabulky:
  [map-correlation-localization.md](map-correlation-localization.md), sekce „První jízda
  s korekcemi z koridoru NAOSTRO (18. 9. 2026)".
  - **Koridor na zařízení funguje** (`lok-koridor-hranova-lokalizace`): `corridorsend=true` je
    v profilu od 17. 9. vědomě (commit `a44b4f4`), do fúze odešlo 2 821 + 2 889 měření, fúzí
    nezahozeno nic. **Za jízdy dá měření v 52–54 % cyklů** (rezidua 7 cm, ~43 inlierů na stranu,
    úsečky 7 m, překryv 6,6 m); ztráty `NotParallel` 15–17 % (rozevření p50 20°, obě strany
    stejně, zahozená populace má horší rezidua a šířku 1,8–2,3 m = proložení na jinou hranu,
    brána zahazuje správně), `TooFewInliers` 14–18 %, `OneSideOnly` 9–11 %. **Ve stání 0,6 %** —
    celkových 21 / 28 % je číslo o tom, kolik robot stál (7 min v prvním, 130 s ve druhém).
  - **Fúze se koridorem řídí** (`lok-kurz-koridor-prehlasovan-kompasem` → hotovo): `odhad − IMU
    yaw` z −0,01 ± 0,06° (12. 9.) na **+0,39 ± 1,88°** / −0,16 ± 4,05°, odhad je ke GPS kurzu
    blíž než kompas (−1,0° proti −3°). Koridor − GPS kurz p50 −0,95° / +0,25°, robustní sd
    2,4–2,6° proti σ proložení 0,6° → **4× optimistická** (potřetí totéž číslo, `corridorheadingstd`
    pořád 0). Přiřazení hrany (`lok-prirazeni-hrany-chi2`) na zařízení poprvé: nejednoznačných
    3 z 3 147, ale trať je jediná OSM cesta — **test to nebyl**.
  - ⚠️ **Přesnost pózy ověřená NENÍ a z těchhle záznamů být nemůže**: s korekcemi naostro je
    příčný nesouhlas (p50 0,06 m) self-konzistence, šířka se měří proti filtru, GPS má zbytek
    1,2–1,5 m. Potřeba A/B s `corridorsend=false` po téže trati, nebo pravda.
  - **Co D435 vidí u hrany** — nový blok *HRANICNI BODY PO KAMERE* v `ARBot.Analyze corridorfit`
    (po kameře a po minutách): **levá kamera dodává jen levou hranu, pravá jen pravou**, vlastní
    hrana chybí za jízdy v 1–6 % (L) a 1–15 % (R) snímků, ve stání/otáčení až 100 %. Výpadek jedné
    kamery vypne koridor celý.
  - **Estimátor proložení na reálných datech** (`lok-sirka-koridoru-plus-18-mm` → zamítnuto):
    `corridorfit --limit=0 --rep=3` nad 10 340 dvojicemi — LS/L1/Huber/Tukey `Ok` 3 176–3 232,
    rezidua 0,076–0,079 m, rozpětí se překrývají. Argument pro L1 ze simulace se na skutečné
    kameře **neprojevil**; `LeastSquares` zůstává.
  - **Vedlejší nálezy:** (a) první záznam — po dvou celých kolech Tracku (6 míst za 5 min,
    `mise-track`: seznam poprvé objetý včetně `repeat`) robot od ~320 s stál do konce
    (`EscapingBlocked`/`AlreadyAtGoal`, plán 5 cm, `Blocked` 50 %, 4× kolize 0,00 m) — nové téma
    `lp-zasek-v-blokovane-mape`, popsané, ne vysvětlené; (b) při tom stání zamrzla barva pravé
    D435 (15:47:17) a **supervizor zotavení ji podruhé na skutečné poruše vrátil za 32 s**
    (`lp-drzene-zastaveni-stophold`); (c) druhý záznam je **uťatý** (index bez konce, 229 B
    ztraceno) — proces skončil bez uzavření souboru; (d) `ARBot.Analyze gps` tiskl
    `MinClearance` p50 1,8·10³⁰⁸ (sentinel `MaxValue` = bez překážky) — opraveno filtrem.
  - `lok-koridorsend-nebyl-vypnuty` → hotovo opačně: bezpečný stav se do profilu nezapsal,
    zapsal se ostrý. `CLAUDE.md` odstavec o „měřicím režimu" přepsán. Build `ARBot.Analyze` OK;
    testy se kódu robotu netýkají (změny jen v `ARBot.Analyze` a dokumentaci).
- **Odtlumení koridoru pro soutěž 19. 9.** (`lok-koridor-merici-rezim`) — *pokyn autora:* „trošku
  nafouknout σ, takhle je asi moc silný". Do `config/pi-provoz.cfg` šlo **`corridorstd=0.1`,
  `corridorheadingstd=2.5`, `corridorhz=2`** (heading σ z naměřené robustní sd 2,4–2,6°; kadence
  je kompromis — dekorelační čas koridoru pořád změřený není). **A/B v simulaci** (5 × 60 s,
  `SyntetickyRovny`, prokluz 2 %, bias kurzu 3°): příčná chyba proti pravdě 0,003 → **0,018 m**
  (1 Hz 0,030, bez korekcí 0,84 m), kurz 0,13 → **0,41°** (bez korekcí 2,4°) — koridor drží pózu
  dál, jen ~15× méně tvrdě. ⚠️ Simulace má bílý šum, o korelované chybě hrany neříká nic; **na
  zařízení s tím nejelo** — profil se musí nasadit (`nasad.ps1`). Testy `CorridorDeweightTests`
  7/7. Detail: [map-correlation-localization.md](map-correlation-localization.md), „Odtlumení
  pro soutěž".
- **První jízda s kalibrovaným magnetometrem — vyhodnocení a úkoly, které na to čekaly**
  (*zadání autora*). Tabulka týmž měřidlem přes 12./14./17./18. 9.:
  [imu-and-frames.md](imu-and-frames.md), „Po NOVÉ kalibraci".
  - **Kalibrace ze 17. 9. drží** (`hw-zelezo-od-kabelu-kamer` → hotovo): zbytkové vodorovné
    železo **11–18 mG** proti 158–169 mG před ní, `|B|` na referenci, kabely statické (1–6 mG při
    zapnutí kamer). **VPE τ 28–53 s** proti 345 s (`hw-vn100-vpe-tahne-za-polem` → hotovo: po
    kalibraci je to konstanta senzoru, ne vada železa). `IMU − GPS kurz` **−2,5 / −1,6°**, sd
    ~4°, na protilehlých kurzech stejný — konstanta, ne železo, ale mezi běhy jiná (−3,4 / −1,1°)
    → bias je reálný a pomalu proměnný (`lok-bias-senzoru-jako-stav-ekf` má potvrzení z HW).
    Harmonický rozklad z téhle trati nejde (dva shluky kurzu). Akcelerometr +6,9 % a sklon 63°
    beze změny.
  - **Přeměřeno, co čekalo na kurz:** `lp-robot-se-plazi-vyhlazovani` — za jízdy robot **neleze**
    (1. uzel na podlaze 1 % proti 53 % ze 7. 9., `vCmd` p50 1,0 m/s, obálka za jízdy neváže nic);
    `lp-cil-astar-zona` — `GoalBlocked` 2 % / `GoalUnsafe` 2 % proti 24 / 19 % ze 14. 9., mrkev
    nedosažitelná 33 % proti 52 %; `lp-filtr-izolovanych-bunek` — `VAlong` váže jen ve stání,
    za jízdy 0 %, takže filtr není naléhavý; `lok-koridor-prah-inlieru-prisny` — s dobrým kurzem
    dá práh 20 jen **+6–7 %** koridorů (proti 4× ze 17. 9.) při horší nesmyslné šířce, výchozích
    25 zůstává. `assocfloorhdg` 10 → spíš 5° než 3° (změřeno, nezměněno před soutěží).
- **Soutěžní mapa v profilu a past z JOSM** (`nav-osm-josm-action-delete`) — *autor přepnul
  `config/pi-provoz.cfg` na `map=OSM/Robotour2026-ver1.osm`* (`track=` zakomentovaný, profil
  testem projde). Při kontrole mapy se ukázalo, že **JOSM nechává smazané objekty v souboru**
  s `action='delete'`: 142 z 195 cest a 2 127 uzlů, z cest s `highway` **57 z 95** — a
  `OsmXmlReader` je bral jako živou síť, takže by robot navigoval po cestách, které autor v mapě
  odstranil. **Opraveno:** čtečka smazaný uzel/cestu/relaci přeskočí (`action='modify'` bere
  normálně), test `Read_SkipsJosmDeletedObjects`, OsmNav testy 158/158. Mapa po opravě: 209 uzlů,
  226 hran (načteno v `ARBot.Headless`, simulace, `mission=robotour` nastartovala a čeká na fix).
  Totéž platí pro `modrany.osm`/`modrany1.osm`/`modrany_small.osm`; mapy z Overpassu atribut
  nemají. ⚠️ **Na zařízení neběželo** — nasazení soutěžního profilu vyžaduje i tuhle binárku.
  Zapsáno v [osm-nav.md](osm-nav.md).

## 2026-09-17
- **Web přejmenován z `docs/` na `web/`** — *na pokyn autora*. Vedle `doc/` (vývojová dokumentace)
  byla `docs/` (web) past: obě jména se pletou, a to i asistentovi při hledání soupisu úkolů.
  - **Hotovo:** `git mv docs web` (109 souborů), odkazy v `doc/prezentace-google-sites.md`,
    `web/README.md` (schéma, návod na zapnutí, `CNAME`) a komentář v `web/assets/site.css`.
    Odkazy uvnitř webu jsou relativní, ty se neměnily. Zmínky `docs/` ve starších záznamech
    tohoto deníku zůstávají (historie).
  - **Cena a řešení:** GitHub Pages v režimu *Deploy from a branch* umí jen `/` nebo `/docs`,
    jiné jméno nejde zadat. Proto nový workflow
    [.github/workflows/pages.yml](../.github/workflows/pages.yml) (`upload-pages-artifact`
    s `path: web` + `deploy-pages`, spouští se na push do `master` dotýkající se `web/`).
    Vedlejší zisk: až bude web něco generovat (stránka s historií úkolů, viz níž), patří ten
    krok do workflow a generované HTML se nemusí commitovat.
  - ⚠️ **Neověřeno:** workflow neběžel (nic se nepushovalo). Podle autora **Pages už je zapnuté
    a web běží** na `alesruda.github.io/ARBot3/` (doména `arbot.cz` zatím přepnutá není), tedy
    v režimu *branch* ze `/docs`. **Před pushem, nebo hned po něm, přepnout Settings → Pages →
    Source na *GitHub Actions*** — jinak GitHub po pushi nenajde `/docs` a web spadne, dokud se
    nepřepne. Přepnutí je bezpečné udělat napřed: starý obsah zůstane servírovaný, dokud ho
    první běh workflow nenahradí.
- **Registr úkolů projektu a stránka „Čím si projekt prošel"** — *dotaz autora:* jestli existuje
  přehledný checklist úkolů (stav, kdy nalezeno, kdy vyřešeno, popis, odkaz). **Neexistoval**;
  úkoly byly rozstrkané v sekcích „Otevřené úkoly" ~15 dokumentů, v „Rozpracováno / další krok"
  tohoto deníku, v checkboxech `plan-*.md` a v ⚠️/✅ odrážkách `CLAUDE.md`. Návrh a rozhodnutí:
  [plan-ukoly.md](plan-ukoly.md), [decisions.md](decisions.md) 17. 9.
  - **Hotovo:** zdroj [ukoly.yaml](ukoly.yaml) (hierarchie Oblast → Téma → Kroky, závislosti
    „čeká na" mezi tématy, stavy `otevreno` / `v-kodu` / `hotovo` / `odlozeno` / `zamitnuto`),
    generátor `tools/ukoly.cs` (jeden soubor C#, `dotnet run`, přísná validace: data, stavy,
    cykly závislostí, existence odkazovaných souborů), výstupy [ukoly.md](ukoly.md) a
    `web/pages/historie.html` (osa po měsících + strom po oblastech, **filtr podle stavu
    a hledání v textu** — na pokyn autora jediný JavaScript na webu, progresivní). Položka
    *Historie* v menu všech 18 stránek a karta v rozcestníku; CI krok `registr-ukolu`
    přegeneruje výstupy a porovná s commitem; pravidla v `CLAUDE.md` a v hlavičce tohoto
    deníku (u tématu uvádět id).
  - **Rekonstrukce od 23. 6. 2026:** devět agentů paralelně po obdobích DevLogu, každý vlastní
    fragment; sloučeno, čtyři duplicity napříč obdobími odstraněny (GPS stupně/radiány,
    akcelerometr +7 %, hlášky ze startu mimo záznam, zotavení kamer), 18 křížových závislostí
    doplněno z poznámek agentů. **Kontrola pokrytí proti `CLAUDE.md`** (další agent, ~110
    tvrzení): 5 chybějících témat doplněno (měření výkonu řízení, dekorelační čas korelace 3 s,
    past v měřidle σ, průřez koridorem 4b, odložený režim Simulate) + start po rebootu, 6 popisů
    opraveno tam, kde DevLog dokládá běh na zařízení (Track 12./14. 9., koridor 16. 9., síť na NPU
    od 12. 9.), 2 dvojice sloučeny a 11 opsaných kroků vyškrtnuto. **Sedm zastaralých tvrzení
    v `CLAUDE.md`** („na HW neověřeno“ u FreeRunu, Tracku, occupancy, segmentace; „čtvrt jádra“)
    opraveno. Výsledek po všech kolech: **193 témat**: otevřeno 39, v kódu 42, hotovo 103, odloženo 7,
    zamítnuto 2. ⚠️ Stavy jsou **rekonstrukce z DevLogu a CLAUDE.md**, ne nezávislé ověření —
    kde si dokumenty odporují (např. „na HW neověřeno" v hlavičce dokumentu proti doložené
    jízdě v DevLogu), rozhodoval novější záznam; sporné případy jsou vypsané v hlášeních
    agentů a stojí za autorův pohled: `mise-track` (v-kodu, ačkoli 12. 9. jel záznam z terénu),
    `mise-freerun` (hotovo podle jízd 7. a 12. 9.), `lp-regulator-sledovani-drahy` a
    `nav-globalni-navigace-runtime` (hotovo, protože robot s nimi venku jel).
  - **Sekce „Otevřené úkoly" v 18 dokumentech přepsané na odkazy do registru** (rozhodnutí 8
    plánu, agent): položka = `[název](ukoly.md#id)` + jedna věta, stav a data jen v registru.
    Z ~40 položek bez tématu se **devět skutečných úkolů** doplnilo do registru (vizuální dojezd,
    koridor jako cena v A*, zdroj `.osm`, uzavřené hrany přes restart, výkon řetězu na ARM, filtr
    izolovaných buněk, pravda k D435, rozlišení 128×128, eskalace bez shody s mapou) a tři jako
    kroky; zbytek jsou **nápady bez rozdělané práce** a v sekcích zůstávají označené
    `(bez tématu v registru)` — vědomě, registr má vést úkoly, ne přání.
  - **Tři opravy stavu od autora týž den** (věci, které DevLog nezapsal a věděl je jen on):
    nouzové zastavení ve firmwaru motorů (nahráno 30. 8., ověřeno), panely senzorů a Stop/Start
    senzoru z panelu (obojí za běhu funguje) — všechny tři `v-kodu` → `hotovo`. Přesně pro tenhle
    druh rozporu registr vznikl.
  - **Ověřeno:** generátor idempotentní, stránka prohlédnutá v prohlížeči (180 karet, 244 položek
    na ose, 0 rozbitých kotev, filtr i hledání fungují). ⚠️ CI krok neběžel (nic se nepushovalo).
  - **Oprava po nasazení:** na ose poskakovaly odkazy, protože kombinované štítky „nalezeno
    i vyřešeno“ byly širší než sloupec — řádek osy je teď mřížka s pevnými sloupci (datum | typ
    | téma), na úzkém displeji typ nad odkazem. Web už běží na `alesruda.github.io/ARBot3/`
    přes workflow (Pages přepnuté na *GitHub Actions*).
  - Lokální náhled webu: `.claude/launch.json` (`npx http-server web -p 8765`) — pomůcka
    pro prohlížeč v Claude, do gitu nepatří nutně.
- **Rozbor tří záznamů ze zařízení ze 17. 9.** — *zadání autora:* tři běhy (track před kalibrací
  magnetometru, kalibrace, a běh, při kterém robot zatuhl), zanalyzovat a doplnit registr.
  - **Zásek (`records/test/20260917-161234.rec`) je popsaný, ne vysvětlený** — nové téma
    `prov-zatuhnuti-za-behu-mise`. Runtime běžel normálně, v 16:12:38 obsluha uvolnila nouzové
    zastavení, mise Track odjela (3 místa přichycena, cíl 1/3, trasa 50 m) a **do 20 ms po té
    hlášce umlkly všechny zprávy najednou** — IMU ve 4,074 s záznamu, motory 4,078, GPS 4,068,
    obě kamery i řídicí smyčka. Dál žilo jediné vlákno: dotazování odpojené T265, jehož hlášky
    tekly do záznamu ještě 140 s. To sedí s tím, co obsluha viděla: stránka odpovídala, ale čas
    v ní neběžel.
  - **Co z toho plyne:** zásek **není v ovladačích**. Vlákno T265 je taky `SensorBase` a běželo
    dál; jediné, čím se liší, je, že **nic nepublikuje**. Všechna vlákna, která publikují, stojí.
    `Info` z `TraceInfoBridge` jde přímo na `Stream`, měření jdou navíc přes `RoleRouter` do
    `processing` (`RelaySource`, fan-out na vlákně producenta) — a to je společná větev všeho,
    co umlklo. Konkrétního blokujícího odběratele ze statického čtení vidět není (stupně mají
    `DropOldest`, `RecordingTarget` `DropNewest`), takže dál se pohne až ze zásobníků vláken.
  - ⚠️ **`HangWatchdog` nevystřelil a je to jeho mez, ne porucha:** hlídá jen `Start(Mode.Run)`,
    který skončil o 4 s dřív, takže token byl zahozený a minidump nevznikl. Doplněno i do
    `prov-zatuhnuti-start-hangwatchdog` jako nový krok (hlídač i na běžící smyčku).
  - **Kalibrace magnetometru se po zápisu sama znehodnotí** — nové téma `mise-magcal-sber-po-zapisu`.
    V záznamu `20260917-161759.rec` došla mise do **HOTOVO ve 48. s** (podmíněnost 330,
    `sd|B|` 0,0026 G) a držela ho 88 s; v 16:20:16 obsluha ťukla na zápis a **v 16:20:19, uvnitř
    toho zápisu, se proložení zhroutilo** (`sd|B|` → 0,0276 G, měřítko osy z 1,03 → 2,46, verdikt
    „NEPOUZITELNE … zacni znovu"). Příčina je v kódu: `MagCalMission.Consume` přidává každý
    `IMUState` bez ohledu na fázi a `MagnetometerRaw` je podle měření z 12. 9. pole
    **kompenzované** — proto si mise registr 23 před sběrem maže, jenže po zápisu už vymazaný
    není a fit míchá dvě soustavy. **Zapsaná kalibrace je v pořádku** (gate `Usable` drží,
    zapsalo se `1,092364 … −0,109534`); vada je v tom, že obsluha po úspěchu uvidí „NEPOUŽITELNÉ"
    a pokyn zahodit to, co právě vyšlo.
  - **Železo před kalibrací bylo horší než 14. 9.** (`hw-zelezo-od-kabelu-kamer`): `|B|` p50
    **0,693 G** proti referenčním 0,4897 (14. 9. 0,614), a kurz z kompasu fakticky náhodný —
    `IMU yaw − GPS kurz` sd **121°**, 2. harmonická 114°, ze tří modelů vyhrál „zamrzlý kompas".
    Chybuje IMU, ne GPS: `Doppler − směr posunu polohy` −1,8° ± 12,9°.
  - **„GPS byla o 3–4 metry ujetá" je potvrzené měřením** (`lok-gps-casova-korelace`): souvislá
    jízda 215 s / 96 m dala poprvé dekorelační čas **za jízdy ~40 s** a zbytek po zarovnání
    p50 **3,58 m** / p90 7,58 m; ze stání (55 s) odchylka fixu p50 9,68 m, max 17,3 m, průměrování
    nepomáhá (činitel nadsazení 10,6× při N = 100). Podmínky byly slabé: **4–6 družic, DOP 6,8–12**,
    tedy na hraně brány `gpsmaxdop=10`. Chyba té velikosti drží desítky sekund, takže nevypadá
    jako šum, ale jako posunutá stopa.
  - **Mise Track poprvé dojela na místo** (`mise-track`): 147 m k bodu 1/3 za 3 minuty, pak cíl
    2/3 a obsluha ji zastavila. Jelo se to ale s rozbitým kurzem, takže o chování po kalibraci
    to neříká nic.
  - **Chybějící záznam ze čtvrtého běhu** (*dotaz autora*) — příčinu určit nejde, ale zjistilo se,
    **proč to nejde určit**: nové téma `prov-zaznam-nevidet-ze-nebezi`. O nahrávání nemluví nic,
    co má obsluha v terénu po ruce. `RecordPathFromParams()` píše „beh se zaznamenava do …" do
    `Trace` **před** tím, než runtime stojí, takže hláška skončí jen v journalu a **do záznamu se
    z principu dostat nemůže** (táž past jako s účinnou konfigurací, opravená 5. 9.); při
    `record=false` se vrátí `null` **mlčky**, takže neexistuje ani ta řádka; `RecordPath` se plní
    jen ve `WireView`, takže v `Run` runtime ani neví, kam píše; a `WebStatus` o nahrávání nemá
    **ani slovo**. Běh, který se nenahrál, je tedy k nerozeznání od běhu, který se nahrál.
    Kandidáti na příčinu (rozhodne journal a volné místo na Pi): `record=` vypnuté, protože po
    `POST /stop` proces končí a systemd ho vrátí **s argumenty jednotky**, ne s těmi, kterými
    běžely předchozí tři (ty mají `dataroot=` z příkazové řádky) — nebo plný disk, za 15 minut
    se toho dne zapsalo 13,9 GB.
  - **Dohledáno přímo na robotu** (autor ho dal online) — a zmizelý záznam se vysvětlil, včetně
    **příčiny záseků**. `HangWatchdog` 17. 9. v 16:21:42 poprvé v provozu **vystřelil** a pořídil
    minidump; `dotnet-dump` nad ním ukazuje **ABBA deadlock**: vlákno volby mise drží zámek
    `TrackMission` (`StartMission` → `EnterPhase` → `EmitState` → `EmitDerived` →
    `RelaySource.Post` → `WebStatus.Post`) a čeká na zámek `WebStatus`, zatímco vlákno stránky
    drží `WebStatus` (`ToJson` → `AppendHead`) a čeká na `TrackMission` (`PhaseText`). Spouštěč
    je úplně běžný provoz — stránka se sama obnovuje a mise se z ní vybírá. Nové téma
    `prov-deadlock-mise-webstatus`; kořen je porušení pravidla, které si `RelaySource` sám píše
    (fan-out běží na vlákně producenta, takže se do něj nesmí s drženým zámkem).
    **Opravena moje vlastní chybná věta z dřívějška** („hlídač nechytil nic") — nechytil zásek
    ze 16:12, který přišel až PO `Start(Run)`, ale ten ze 16:21 chytil a vyřešil.
  - **Chybějící záznam jsou dva různé běhy.** Ten v 16:21:22 se do souboru nedostal vůbec: hláška
    „beh se zaznamenava do …" se tiskne v `RecordPathFromParams()` **před** `WireRun`, tedy
    **říká záměr, ne výsledek** — `Start(Run)` uvízl na deadlocku dřív, než se `FileStream`
    zakládá. Ten druhý (boot v 16:22:52, podle autora robota **chvíli řídil, a docela pěkně**,
    snímek obrazovky má čas **16:29**) nezanechal nic — a ⚠️ **vysvětlit se ho nepodařilo**.
    Journal toho bootu končí uprostřed výpisu v 16:23:24 bez vypínací sekvence, další boot je až
    18:28:13, služba `arbot` v něm nevypsala ani řádek a v datovém adresáři není mezi 16:22 a 18:28
    zapsaný ani bajt (plný disk to nebyl, 366 GB volných; hodiny jdou z RTC).
    ⚠️ **Moje první vysvětlení („tvrdé vypnutí + `commit=120`") autor vyvrátil a má pravdu:**
    `commit=120` plus chybějící `fsync` v `RecordingTarget.OnFlush` spolkne nanejvýš ~2 minuty,
    kdežto mezi posledním řádkem journalu a snímkem obrazovky je **5,5 minuty**. Zůstává to
    otevřené; chybějící `fsync` je ale vada i tak.
  - **Deadlock OPRAVEN** (`prov-deadlock-mise-webstatus`) — *na pokyn autora*. Z obou stran, ačkoli
    by jedna stačila: invariant má platit oběma směry. Mise skládá zprávu pod zámkem a **publikuje
    až mimo něj**; drží to `using` rozsah (`Publikace()` → `Vypust()`), takže se na to nedá
    zapomenout ani při `return` uprostřed zámku, a vnořená volání (`Abort` zevnitř `OnGlobalNav`)
    podle `Monitor.IsEntered` mlčí, aby publikoval vždy jen nejvnějšnější rozsah.
    `WebStatus.ToJson` si stav mise **ofotí před** svým zámkem (`NactiMisi`).
  - ⚠️ **Opravena moje vlastní mylná věta:** „`FreeRun`, `Robotour` i `MagCal` mají tentýž tvar" —
    neplatí. `FreeRunMission` ani `MagCalMission` (ani `MagCalCollector`) nemají zámek **žádný**,
    takže se jich to týkat nemůže; dotčené jsou jen `TrackMission` a `RobotourMission`.
  - **Ověřeno:** tři nové testy (`MisePublikujeMimoZamekTests` + jeden v rigu Robotouru) měří
    invariant tak, že odběratel si při každé zprávě sáhne z **jiného vlákna** na vlastnost mise —
    kdyby mise zámek držela, cteni se do limitu nestihne. **Prokázáno, že vadu chytají:** po
    dočasném vrácení publikace pod zámek spadly, po opravě prošly. Celé sady zelené
    (1587 / 140 / 115). ⚠️ Na zařízení to neběželo.
  - **Kvalita koridoru ze záznamu** (*dotaz autora*) — `corridor` report nad `20260917-160558.rec`:
    koridor prakticky nepracoval, **16 přijatých měření za 339 s (0,3 %)**. Ztrácí se to na dvou
    místech: proložení vyjde jen v **10,3 %** snímků (`TooFewInliers` 3 987) a z těch, co dostanou
    hranu, neprojde **81,8 %** příčnou bránou — jenže tam za to koridor nemůže, póza byla celou
    jízdu **2,5–4,5 m mimo mapovanou vozovku** (souhlasí se snímky obrazovky). Šířka je naopak
    dobrá: nesouhlas p50 −0,025 m, rezidua 0,072 m.
  - **Nález u toho: `corridorsend` nebyl vypnutý** (`lok-koridorsend-nebyl-vypnuty`). Úkol
    i `CLAUDE.md` tvrdí, že provozní profil běží v měřicím režimu s `corridorsend=false`
    („nulový vliv na řízení") a týž úkol vede jako OTEVŘENÝ krok „`corridorsend=true` až po
    opravě magnetometru". V `config/pi-provoz.cfg` ten řádek **není** a default je `true`, takže
    16 korekcí kurzu odešlo do fúze v běhu, kde měl koridor rozpor kurzu p50 **23,4°**. Poučení:
    „výchozí hodnota je bezpečná" tu neplatí — bezpečný stav se musí do profilu **napsat**.
  - **Práh inlierů proměřen a vystaven jako parametr** (`lok-koridor-prah-inlieru-prisny`). Nový
    blok *PRAH INLIERU* v reportu dopočítá geometrii z uložených úseček, takže **nový výjezd
    netřeba**. Nad dvěma záznamy vyšlo, že **práh 20 dá o 27 % víc koridorů A ZÁROVEŇ menší podíl
    nesmyslné šířky než dnešních 25** (1,7 proti 2,0 %) — závislost je **nemonotónní**, tedy práh
    tu vadu, proti které vznikl, vůbec neřídí. Přidán `corridormininliers=` (výchozí 25, beze změny
    chování); výchozí se nemění, dokud A/B neproběhne na robotu.
  - ⚠️ **Past v měřidle, kterou chytila až kontrola proti známé odpovědi:** offset hranice se musí
    měřit v **patě kolmice z počátku**, ne v konci úsečky — normála koridoru je průměr obou hranic,
    takže `n · p` se podél přímky mění (při 10° a několikametrové úsečce decimetry). První verze
    bloku byla vedle o p50 0,05 m / max 0,39 m a kontrola ji vrátila. Blok proto nejdřív dopočítá
    geometrii i pro cykly, kde koridor vznikl, a teprve když sedí na nulu, tiskne zbytek.
  - ⚠️ **Opraven flaky test:** `MisePublikujeMimoZamekTests` používal `Task.Run`, a při běhu celé
    sady je thread pool vytížený — jeden běh spadl, druhý prošel. Teď má vlastní vlákno (na pool
    nesahá) a limit 5 s; tři běhy sady po sobě zelené. Flaky test je horší než žádný.
  - **Zavřeno `hw-magcal-prvni-vyjezd`** (*na pokyn autora: „dnes kalibrace běžela"*). Tři vady
    z prvního výjezdu 10. 9. byly do té doby jen `v-kodu`; dnešní záznam ukazuje, že na senzoru
    **zabraly všechny tři**: pokrytí úplné (24/24 azimutů, 5 skupin náklonu, 4 odkloněné, na obě
    strany), skupiny klíčované **polohou robota** místo velikostí odklonu, a verdikt byl celou
    dobu **pokyn** („podlož robota na DRUHOU stranu"), ne diagnóza. HOTOVO ve 48. s, zápis do
    registru 23 i flash v 16:20:20. Poslední otevřený krok byl přesně „spustit na senzoru".
  - **Rozpracováno / další krok:** `prov-zatuhnuti-za-behu-mise` (tep ze `Scheduler`u do hlídače),
    `mise-magcal-sber-po-zapisu` (po `Written` přestat sbírat), `hw-zelezo-od-kabelu-kamer`
    (ověřit novou kalibraci záznamem — jízda po ní se **nenahrála**).

## 2026-09-16
- **Prověření záznamu `records/test/20260916-164926.rec`** (první jízda ze zařízení, kde hranová
  lokalizace vůbec běžela) — *dotaz autora: „zdá se mi, že nefungovaly korekce podle koridoru"*.
  - **Ano, nefungovaly — a byl to záměr profilu.** V účinné konfiguraci je
    `corridorsend=false (profil)`, tedy měřicí režim `config/pi-provoz.cfg` z 15. 9.: koridor se
    počítá a hlásí zprávou, ale do fúze neodešlo **0 ze 424** přijatých měření (a v záznamu není
    ani jeden `MeasurementDiagMsg`, ačkoli `measdiag=Corridor` byl zapnutý).
  - ⚠️ **Report tu otázku neuměl zodpovědět.** `FixReason = Ok` znamená „prošlo branami", ne
    „došlo to do fúze" — přesně ta záměna, na kterou už jednou dolehla plošná korelace.
    `ARBot.Analyze corridor` má proto nový blok *„Doslo to do fuze?"* z `EmittedLateral` /
    `EmittedHeading` / `DroppedByFusion`, které zpráva nese od verze 4, ale nikdo je netiskl.
  - **Nález ze záznamu:** šířka sedí (`|p50|` nesouhlasu 0,057 m), **poloha ne**.
  - ⚠️ **Oprava vlastního čísla z první odpovědi:** uvedl jsem příčný nesouhlas „p90 1,198 m" jako
    chybu polohy. Je to statistika nad **přijatými** měřeními, tedy **uťatá právě tou bránou**,
    kterou popisuje (1,5 m) — p90 větší než strop vyjít nemůže. Nad **všemi** 2 256 cykly, které
    na bránu došly, je `abs p50` **3,165 m**, p90 **6,632 m** a **76,2 %** je nad bránou; odstup
    pózy od nejbližší hrany p50 2,8–3,6 m, tedy póza byla většinu jízdy **mimo mapovanou vozovku**.
    Report teď tiskne obojí a u toho uťatého to říká.
  - **Proč je `Ok` jen 5,2 %** (dotaz autora) — nový **trychtýř** v reportu: ztráty jsou dvě a na
    sobě nezávislé. Koridor se **neproloží ze 70 %** snímků (`TooFewInliers` 3 383, `NotParallel`
    1 214, `OneSideOnly` 885) a z těch, co projdou, **76 %** neprojde příčnou bránou. Šířkové
    brány neberou skoro nic (78,8 % projde).
  - ⚠️ **Nový nález: polovina cyklů se páruje na PŘÍČNOU ulici.** U 1 114 z 2 256 (49,4 %) je
    `|nesouhlas kurzu|` v pásmu 60–180°. `RoadAxis.Match` bere `NearestEdge`, tedy nejbližší hranu
    **podle vzdálenosti** — kurz do výběru nevstupuje vůbec; při póze 3 m vedle vyhraje u
    křižovatky příčná ulice a šířková brána ji nechytí, protože v téhle mapě mají všechny cesty
    tutéž šířku 3 m (žádný tag `width`).
  - ✅ **Koridor jako reference kurzu je dobrý** (druhý dotaz autora): na hlavní cestě
    (227 vzorků, 55 %) `koridor − GPS kurz` = **+0,42° s robustní sd 2,30°**, kdežto
    `odhad fúze − GPS kurz` = **−7,46°** na týchž vzorcích. ⚠️ Ale σ z proložení hlásí **0,50°**
    proti naměřeným 2,30° — je tedy **5–15× optimističtější**, táž past jako `YprU` u kompasu.
    Je to první střízlivé číslo pro `corridorheadingstd=`.
  - ⚠️ **Kurz je pořád rozbitý:** `IMU yaw − GPS kurz` p50 **−18,0°** a chybuje IMU
    (`Doppler − směr posunu` −0,42°); `|B|` p50 **0,640 G** proti 0,4897 a rozpětí 0,157 G, tedy
    **železo od kabelů ke kamerám z 14. 9. přetrvává** a kalibrace z 11. 9. neúčinkuje.
  - **Další krok:** kabely do definitivní polohy → otočka na místě → `mission=magcal`; pak do výběru
    mapové hrany přidat shodu azimutu; teprve pak ladit prahy koridoru a pouštět `corridorsend=true`.
  - **`ARBot.Analyze corridor`** má nově trychtýř, neuťatou příčnou statistiku, rozpad „chyba pózy
    vs. špatně spárovaná hrana" a blok „koridor jako reference kurzu" (medián + robustní sd po
    OSM cestách, protože rozdělení je dvouvrcholové a průměr by tu příměs rozmazal).
- **Otázka autora: neměla by být příčná brána srovnatelná se skutečnou chybou GPS?**
  Autor doplnil, že robot startoval u **3. bodu tracku**, tedy na známém místě na cestě — takže
  chyba GPS je jistě větší než chyba koridoru a brána zamítá podle toho horšího z obou.
  **Premisa se ověřila měřením a argument platí.**
  - **Póza byla mimo vozovku už od PRVNÍHO cyklu:** odstup pózy od nejbližší mapové hrany
    p50 **4,08 m** v prvních 70 s (pološířka cesty ~1,6 m), přes jízdu 2–5 m, v pásmu 350–420 s
    p50 **5,13 m** / p90 7,17 m. Fúze si přitom hlásí σ polohy 3,73 m — brána 1,5 m je tedy
    **0,4 σ** vlastní nejistoty. Track: 3 místa přichycena, největší odstup 2,1 m, trasa 50 m.
  - ⚠️ **Našel se rozpor v návrhu:** práci „není to odlehlá hodnota?" už dělá `GateMode.Soft`
    (rozhodnuto 22. 8. 2026 z měření, `Reject` zahazoval 77 % korekcí) — ale **tvrdá brána 1,5 m
    stojí PŘED ní**, takže se k těm měřením měkký gating vůbec nedostane.
  - ⚠️ **Rozšířit samotnou příčnou bránu by ale byla chyba:** na 5 m projde 76 % cyklů, jenže
    skoro polovina je napárovaná na příčnou ulici — dnes je zahazuje právě ta úzká brána, tedy
    **omylem**. Nová tabulka „co by pustila jiná brána" v reportu: okno azimutu **±30° + příčná
    8 m dá 1 082 cyklů proti dnešním 538**, tedy 2× víc dat, a 95 % toho, co okno pustí, je pod
    8 m stejně. Azimut je na **poloze nezávislý**, takže na přiřazení k hraně patří on, ne příčná
    vzdálenost (tou se rozhoduje kruhem).
  - **Pořadí:** azimut do **výběru** hrany (ne jen jako filtr — `NearestEdge` vrací jedinou
    kandidátku, takže azimut umí špatné přiřazení jen zamítnout, ne opravit) → rozvolnit
    `MaxLateralDisagreementM` na násobek σ pózy. Magnetometr je podmínkou jen pro *zostření*, ne
    pro zavedení (viz níž).
- **Jak složit odchylku vzdálenosti a odchylku směru do jednoho čísla** (dotaz autora; robot je
  teď nedostupný, takže magnetometr počká, ale výběr hrany se udělat dá).
  - **Odpověď: nedělit váhami, ale sigmami** — `χ² = Δd²/σ²_d + Δφ²/σ²_φ`, tedy Mahalanobis se
    2 stupni volnosti. Váhy se tím nenastavují, **měří se**, a práh není odhad (5,99 / 9,21).
    Lineární kombinace by měla dva parametry, které nejde z ničeho odvodit — metry a stupně se
    sčítat nedají.
  - **Všechny čtyři σ jsou po ruce:** `RobotState.Covariance` cestuje s pózou i do záznamu,
    příčný směr je normála hrany (`σ² = nᵀ P_xy n`), koridor hlásí `SigmaLateral` a
    `SigmaDirectionRad`. `NearestEdge` je prostý průchod přes hrany, takže *k* kandidátů nestojí
    nic navíc.
  - ⚠️ **Naměřeno, že s hlášenými σ by to zamítlo všechno** (nový blok *PODKLAD PRO PRIRAZENI
    K HRANE*): filtr hlásí σ kurzu **1,10°**, zatímco skutečná chyba kurzu je 15–20°, takže
    **χ² kurzu vyjde p50 220,7** (p90 5 074) i na správné hraně. Táž past jako `YprU`, `gpsposstd`
    a `Reject` — v tomhle projektu už počtvrté.
  - ✅ **Léčba je podlaha na σ, ne jiná formule** (jako `imuheadingstd=` u kompasu): s podlahou
    kurzu **10°** spadne χ² kurzu na **p50 4,10** a rozdělení se rozestoupí — správná přiřazení
    kolem prahu, příčné ulice v chvostu (p90 82,8). Podlaha příčně má být ~3 m (σ pózy příčně
    hlásí p50 1,41 m, přitom póza stojí 3–4 m od vozovky). Po opravě magnetometru se podlaha
    kurzu sníží na ~3° a test se **zostří sám**.
  - **Dvě pojistky k tomu:** tvrdé veto na azimut (~±45°) před χ², protože kolmá ulice není
    „trochu mimo", ale kategoricky jiná cesta; a **odstup od druhého kandidáta** (Δχ² ≥ 4) —
    při nejednoznačnosti se nemá poslat nic, ne vybrat tu o chlup lepší. To je přímo ta situace
    „nemohl jsem si být jistý, jestli jsem na správné cestě", a robot ji má umět přiznat.
  - ⚠️ Šířka jako třetí člen do skóre patří, ale **v téhle mapě nerozliší nic** (žádný tag
    `width`, všechny cesty 3 m).
- ✅ **Přiřazení koridoru k hraně přes χ² NAIMPLEMENTOVÁNO** (na pokyn autora; robot není
  dostupný, ale magnetometr se čekat nemusel — podlaha σ kurzu tu vadu pojme).
  - **Nové:** `RoadNetwork.NearestEdges`, `RoadAxis.Relate`, `EdgeAssociator` +
    `EdgeAssociationConfig`, parametry `assoc*` (7), důvody `EdgeMismatch` / `AmbiguousEdge`,
    `RoadCorridorMsg` **verze 6** se skóre vítěze i druhého. `assoc=false` vrací staré chování.
  - ⚠️ **Past 1:** obousměrná cesta jsou dvě hrany se shodnou geometrií — bez sloučení by byl
    druhý kandidát týž kus asfaltu a **každé** přiřazení by vyšlo jako nejednoznačné.
  - ⚠️ **Past 2 (horší):** OSM cesta je rozdělená na segmenty a **kolineární soused dá přesně
    tutéž osu** (`Relate` počítá z přímky, ne z úsečky), takže by test nejednoznačnosti zamítl
    **každou rovnou cestu**. Proto se sbírají **hypotézy, ne hrany**; kritériem je výsledek, ne
    `WayId`.
  - ⚠️ **Past 3:** regresní test na převrácení kurzu musí přiřazení **vypnout** — s ním by ten
    cyklus padl už na veto azimutu a test by měřil součin obou pojistek, ne `Send()`.
  - **Ověřeno:** 1 584 / 140 / 115 testů pod `x64` (22 nových). **Regresní test vadu prokazatelně
    chytá** — po dočasném vrácení staré formule spadne (odhad se překlopí z −89° na +87,8°).
    **Běh v simulaci** (`ARBot.Headless`, `SyntetickyRovny.osm`, 71 s): zpráva verze 6,
    **845/855 cyklů `Ok`**, korekce se posílají, **žádný `AmbiguousEdge`**.
  - ⚠️ **Na zařízení neběželo** a **nad `20260916-164926.rec` to přeměřené není** — `ARBot.Analyze`
    záznam přes lokalizátor nepřehrává, takže odhad „2× víc měření" zůstává odhadem z rozdělení.
  - ⚠️ **Prahy jsou odhad** kromě `assocfloorhdg=10` (ze změřené chyby kurzu); `assocmargin`
    a `assocveto` jdou proladit offline ze skóre v záznamu, proto tam je.
- ⚠️ **Autor upozornil, že přímka nemá orientaci — a je to ŽIVÁ VADA v `CorridorLocalizer.Send()`.**
  Kamera vidí cestu, ale ne kterým směrem po ní jedeme; rozhodnout to umí jen kurz robotu.
  - Na **mapové** straně to `RoadAxis.Match` už dělá správně (hrana se překlopí podle kurzu, takže
    `HeadingRelRad` je konstrukcí v (−90°, 90°)). Na **kamerové** straně `DirectionRad` složený
    je, ale zorientovaný ne — a `Send()` je odečte **bez složení a bez rozhodnutí o smyslu**.
    U cesty zhruba kolmé na kurz tak do fúze jde kurz otočený až o 180°.
  - **Naměřeno: 40 ze 424 přijatých cyklů (9,4 %)** by padlo na opačnou stranu přímky.
    `HeadingMeasurement.Residual` to numericky ustojí, ale s `GateMode.Soft` se takové měření
    **nezahodí, jen odtlumí**. Dnes to nic nedělá jen proto, že `corridorsend=false`.
  - **Správně:** složit *nesouhlas* na ±90° (`Wrap180`) a **teprve pak** z něj udělat směr podle
    kurzu (`Orient`). `HeadingDisagreementRad` ukládat už složený.
  - ⚠️ **Cena:** jakmile smysl cesty rozhoduje kurz, koridor už nemůže říct „jsi otočený o 180°" —
    na převrácení je strukturálně slepý. Chytit ho umí jen **kurz z GPS** (Doppler je skutečný
    směr, ne přímka).
  - ✅ **Veto na azimut ±45° tu vadu zároveň odstiňuje:** práh orientace (90°) leží přesně tam,
    kde je rozhodnutí nejednoznačné, ale veto takový cyklus zamítne dřív, než se o smyslu vůbec
    rozhoduje.
  - ℹ️ **Rozbor přiřazení to nezměnilo** (ověřeno): po složení na ±90° vyšla pásma nesouhlasu
    kurzu beze změny (606 / 535 / 1 / 1114), takže oněch 49 % příčných ulic je skutečných.
    Srovnání s GPS se změnilo: sdružená robustní sd **7,62 → 4,28°**, tedy proložení je ~9×
    optimističtější, ne 15×; hlavní cesta beze změny (+0,42° / 2,30°).
  - **Odkazy:** [map-correlation-localization.md](map-correlation-localization.md) (sekce
    „První měřicí záznam koridoru ze zařízení"), [imu-and-frames.md](imu-and-frames.md),
    `Src/ARBot.Analyze/CorridorReport.cs`.
- **Nová úvodní stránka webu** (`docs/index.html`) — *na pokyn autora*; napsaná nejdřív jako
  `index-navrh.html` vedle živé, po schválení překlopená na ni (cesty byly schválně stejné,
  takže to bylo přejmenování, ne přepis odkazů).
  - **Co na staré stránce nesedělo:** hero a sekce „Co ARBot je" říkaly **totéž dvakrát**;
    nebylo tam jediné číslo ani snímek z reálné jízdy (jediný vizuál byl animovaný model);
    rozcestník kryl 3 stránky ze sedmi; sedm prvenství bylo schovaných za jedním odkazem.
  - **Hotovo:** hero s fotkou robotu a pásem čtyř čísel (`10×/s`, `2,7 ms`, `4,09 km`, `7×`),
    sekce „Co robot vidí" (segmentace z kamer + půdorys z webového náhledu), pás vítězství
    s osmou dlaždicí jako odkazem do tabulky, rozcestník na šest karet. Nové CSS `.hero-split`
    a `ul.wins`. Zdroje čísel jsou sepsané v [docs/README.md](../docs/README.md).
  - ⚠️ **Text tvrdil něco, co neplatí, a našlo se to až při česání:** stálo tam, že cílem bylo
    „to co dokáže mnohý hmyz" a že *„postupem času byl cíl přeformulován"* na soutěže. Autor
    upřesnil, že robot **vznikal od začátku pro Robotour** — a potvrzuje to i stránka *Verze*,
    kde si soutěž vybírá **dřív, než sestaví seznam součástek**. Nový text proto začíná
    Robotourem a vysvětluje ho jako simulaci doručování (soudek piva, cíl z QR kódu).
    *(Poučení: příběh projektu se ověřuje proti jeho vlastní dokumentaci, ne přepisuje.)*
  - ⚠️ **Rekord byl o tři roky starý.** Do pásu čísel jsem dal 1 595 m z Marathonu 2020; autor
    upozornil na **4,09 km z Marathonu 2023** (ověřeno na robotika.cz). Číslo nebylo špatně,
    jen zastaralé — a vypadalo by, že robot od té doby nic nedokázal.
  - **Model robotu z úvodu vypadl** (rozhodnutí autora): GIF je zastaralý a render z Fusionu 360
    zatím není. Soubor v repu zůstává, README to u něj říká.
  - **Fotka v hero je provizorium** — nejlepší dostupný snímek aktuálního robotu je z obýváku
    (výřez z `verze-u2-2019-05.jpg`). Fotka z terénu by stránku zvedla nejvíc.
  - **Ověřeno:** 321 lokálních odkazů v `docs/` sedí, sazba prohlédnutá na 1240 px i 390 px
    (mobil: jeden sloupec, žádný vodorovný scroll).
- **Články ze starého webu přenesené do `docs/`, odkazy v tabulce přesměrované dovnitř.**
  *Na pokyn autora*, hned po doplnění odkazů (odrážka níž) — tím je splacený dluh, který ty
  odkazy o pár hodin dřív založily: jedenáct z nich viselo na Google Sites, které se má zrušit.
  - **Hotovo:** 11 stránek v `docs/pages/` (`robotour-2009` … `robotem-rovne-2017`), 6 obrázků
    v `docs/assets/img/clanky/`, 6 videí jako `youtube-nocookie` iframe. Tabulka umístění na ně
    míří relativními odkazy; **na `arbot.cz/umístění-v-soutěžích/…` už neukazuje nic**.
    Ověřeno kontrolou všech 305 lokálních odkazů a obrázků v `docs/` (mimo `tel:` nechybí nic)
    a prohlédnutím stránek v prohlížeči nad lokálně servírovaným `docs/`.
  - **Znění je beze změn včetně překlepů** — je to archiv, ne redakce; upravená je jen typografie
    a struktura. Kdyby to autor chtěl jinak, je to jeden průchod textem.
  - ⚠️ **Obrázky nešly stáhnout dávkově:** Sites je servíruje přes **podepsané** adresy na
    `googleusercontent.com`, které po chvíli vracejí **403** — jedna z nich vypršela mezi
    vytažením a `curl`em. Adresa se musí přečíst a **hned** použít.
  - ⚠️ **`referrerpolicy="no-referrer"` na YouTube iframu rozbije přehrávač** (*Chyba 153*).
    Vypadá to jako zrušené video, přitom je to naše hlavička; chyceno až pohledem na stránku,
    ne kontrolou odkazů.
  - ⚠️ **Tři odkazy uvnitř článků byly mrtvé už na Sites** (kufr.cz, vosrk.cz, starý blog
    `arbot.cz/post/…`): text zůstal, odkaz ne. Wayback nebyl zkoušený do konce (archive.org
    vracel 429), takže je to otevřená možnost, ne vyvrácená.
  - **Rozpracováno / další krok:** ⏳ **dohledat starý blogový článek „Tuhnutí MD23"**
    (`arbot.cz/post/2012/04/02/Tuhnuti-MD23`, 2. 4. 2012) — autor ho zkusí najít v záloze;
    jinak Wayback, až archive.org pojede (teď hlásí *Temporarily Offline*, předtím 429).
    Až bude text k dispozici, přenést ho stejně jako ostatní a vrátit odkaz u slova „MD23"
    v článku [Robotour 2013](../docs/pages/robotour-2013.html). Totéž platí pro dva
    zbylé mrtvé odkazy (kufr.cz, vosrk.cz), ty ale nejsou naše.
  - ⚠️ **Vložené video se v `file://` nepřehraje** (*Chyba 153*) — stránka otevřená rovnou
    z disku nemá origin, takže ji YouTube odmítne; přes http(s) jede. Vypadá to jako rozbitý
    web, přitom je to jen způsob otevření. Od té chyby je popisek videa zároveň **odkazem na
    YouTube**, aby se k videu dalo dostat i tam, kde se přehrávač nenačte.
  - **Na stránce je i chronologický seznam článků** (*na pokyn autora*) — **všech 25 položek
    od 2025 po 2009**, ne jen přenesené články: ročníky 2018+ vedou na stránky pořadatelů
    (robotika.cz, ok1kpi.cz) a mají u sebe doménu, ať je poznat, že vedou pryč. Tabulka totiž
    odkazy **skrývá** — prolinkované je jen číslo umístění, takže bez seznamu se k článkům
    dostane jen ten, kdo na ta čísla zkusí kliknout. Pořadí uvnitř roku je podle termínů závodů
    (Robotour září → RoboOrienteering červen → Robotem rovně květen; termín RO ověřen na
    robotika.cz). Sazba seznamu je v `site.css` jako `ul.clanky` (rok ve vlastním sloupci,
    na úzkém okně se složí pod sebe).
  - ⚠️ **Web má teď 18 stránek s ručně opsanou hlavičkou** — dřívější varování v
    [docs/README.md](../docs/README.md) („kdyby jich mělo být výrazně víc, je čas na generátor")
    je tím překročené. Články vznikly jednorázovým skriptem, který se **záměrně nenechal v repu**
    (sváděl by k ruční úpravě, kterou by další běh přepsal); při první změně menu to bude
    osmnáct souborů.
- **Odkazy z původní tabulky umístění doplněné do webu** (`docs/pages/umisteni-v-soutezich.html`).
  Na Google Sites byla tabulka výsledků vložená jako blok HTML, který Sites servíruje uvnitř
  cizího rámečku — odtud se při převodu webu odkazy vytáhnout nepodařilo a v tabulce zbyla
  holá čísla. Teď jsou zpátky.
  - **Kde byly:** ne v rámečku, ale **escapované ve zdroji hostitelské stránky** (`&lt;table
    class="dataTable"&gt;…`). Rámeček je až to, co ten zdroj vykreslí — takže se na něj
    nemuselo sahat vůbec. *(Poučení: než začneš luštit iframe, prohledej zdroj rodičovské
    stránky na escapované HTML.)*
  - **Hotovo:** 22 odkazů — robotika.cz pro ročníky 2018–2023, staré články na Sites pro 2009–2017,
    a **jména robotů** (U2 / Z / SRV1) vedou na svou sekci stránky *Verze* (do `verze.html`
    se kvůli tomu doplnila `id` u tří nadpisů). Ověřeno v prohlížeči nad `docs/` servírovaným
    lokálně: tabulka se kreslí celá, rowspany sedí, odkazy mají tečkované podtržení a kotvy
    na *Verzi* skáčou správně.
  - ⚠️ **Odkazy do roku 2017 vedou na články na Google Sites** (`arbot.cz/umístění-v-soutěžích/…`,
    11 stránek, všechny dnes živé). Zruší-li se publikace Sites podle plánu v
    [docs/README.md](../docs/README.md), **rozbijí se všechny naráz** — jejich obsah je potřeba
    předtím přenést do `docs/`. Je to vědomý dluh, ne přehlédnutí; poznámka je i na stránce.
  - **Opraveno proti předloze:** ročník **2020 (RTM)** vedl na starém webu na *Marathon 2021*;
    správně je *Marathon 2020*, kde je ARBot v celoroční tabulce druhý (ověřeno na robotika.cz).
    Ročník **2023 (RT)** míří na českou verzi místo anglické.
  - **Nepřevzato vědomě:** RT 2019 zůstává na stránku ročníku, ne na jeho výsledkovou listinu —
    ta řadí ARBot na 4. místo, kdežto tabulka uvádí 3. Rozpor patří autorovi, ne tiché opravě.

## 2026-09-15
- **Virtuální magnetometr s vnuceným železem — kalibraci jde celou projít v simulaci.**
  *Na pokyn autora* („udělej 1 i 2" k návrhu). Do té změny `VirtualImu` neposílalo **ani pole,
  ani zrychlení**, takže `mission=magcal` v simulaci zahodila každý vzorek a řetěz mise →
  `MagCalMsg` → záznam → `ARBot.Analyze magcal` **nikdy neproběhl od začátku do konce**.
  Podrobně [virtual-hw.md](virtual-hw.md).
  - **Hotovo:** pole a gravitace z pózy (**z jedné rotace**), vnucené tvrdé i **plné symetrické**
    měkké železo (`MagSoftIron` bere 3 čísla = diagonálu i 6 = plnou matici — nadmnožina, aby se
    nemuselo rozhodovat), šum, náklon; `VirtualMagCalControl` s registry 21/23/44/47 v paměti;
    `SimulatedRobot.HandSpinRadPerSec`; ovládání v panelu *Tools → Virtuální senzory*.
    **12 nových testů, 1487 celkem.**
  - **Nejcennější kus je test od začátku do konce:** do simulace se vloží **známé** tvrdé
    (−0,274; −0,058; 0,076 G) a měkké (1,222/1,175/1,081 + nediagonální) železo, robotem se
    „otočí rukou" a mise musí vrátit **právě ta čísla**. To je jediná kontrola, která chytí záměnu
    rámců, obrácenou inverzi nebo špatné pořadí polí — chyby, které v jednotkových testech
    projdou, protože si obě strany platí tutéž konvenci.
  - **Ověřeno i za běhu** (`mission=magcal virtualhw=true map=OSM/HajeRovne.osm`): mise se
    založí, stránka ukazuje živý verdikt „chybí azimuty 15–345°; chybí náklon", `MagCalMsg` teče
    do záznamu (84 zpráv / 90 s) a offline report je přečte a postaví vedle svého přepočtu.
  - ⚠️ **Návrh dvakrát podcenil, co je nutné.** (a) Mise vyžadovala `VN100IMUBinary`, takže by se
    ve virtuálním HW **nezaložila vůbec** — proto to úložiště registrů. (b) **Rotaci nelze vyvolat
    motory:** mise zahodí regulátor a `ControlLoop` posílá `Drive(0,0)` **každý takt**; a posunout
    `Theta` napřímo nepomůže, protože kolektor počítá pokrytí z **integrovaného gyra**. Odtud
    „otáčení rukou" v `SimulatedRobot` — což je věcně správnější, při kalibraci opravdu motory
    stojí a robotem otáčí člověk.
  - **Náklon se zadává, nesimuluje** — `SimulatedRobot` je rovinný. Pro měření pokrytí to stačí;
    simulovat robota nakloněného na kopci je jiná úloha.
  - ⚠️ **Neověřuje to železo skutečného robota**, jen že náš řetěz najde, co do něj vložíme.
    **Terénní měření to nenahrazuje** — zvyšuje šanci, že první výjezd uspěje, protože se cestou
    nenajde chyba v kódu nebo v pokynech na stránce.
  - Past pro příště: `virtualhw=true` **bez `map=`** nevytvoří žádný HW („neni zadana zadna mapa
    → zadny HW") a stránka pak nemá ani jeden senzor. Stálo to jeden běh.

- **Kontrola kód ↔ komentáře ↔ dokumentace proti sobě** (na podnět autora: „je to už dost velký
  projekt a uhlídat, aby si to odpovídalo, není jednoduché"). Nešlo o čtení od oka — co šlo
  ověřit strojově, ověřilo se, a co se opravilo, to teď hlídá test.

  - **Mrtvé odkazy v dokumentaci.** Přesun runtime do vlastního projektu (4. 9. 2026,
    `Src/ARBot` → `Src/ARBot.Runtime`) nechal mrtvé odkazy na `ARBotRuntime.cs` v **šesti**
    doménových dokumentech; jedenáct dní si jich nikdo nevšiml. Opraveno, a přibyl
    `DokumentaceOdkazyTests` — každý odkaz `[text](cíl)` v živé dokumentaci musí vést na
    existující soubor. ⚠️ **`devlog.md` a `plan-*.md` se schválně nehlídají:** jsou to záznamy
    historie, kde je cesta pod starým datem správná pro to datum. Táž zásada, jakou má devlog
    v hlavičce u obrázků.
  - **`CLAUDE.md` si odporovala sama se sebou o třicet řádků:** u konfigurace stálo „systemd
    jednotka aplikace neexistuje" (stav k 1. 9.), o pár odrážek níž je popsaná jednotka `arbot`
    z 5. 9. Totéž dvakrát v `doc/configuration.md`, kde se z toho navíc vyvozovalo, že větev
    „pod systemd jen skonči" **nemá jak nastat** — přitom je to dnes živá cesta. Opraveno na
    obou místech.
  - **`doc/configuration.md` tvrdila 62 parametrů**, registr jich má **85** (`CLAUDE.md` to měla
    správně). Spočítáno ze zdroje — původních 62 je počet volání `Bool`/`Num`/`Text`, jenže
    přibyly továrny `Cesta`, `Vycet` a `Slozeny`.
  - **Dokumentace zneplatněná dnešními opravami** doplněna tam, kde popisovala staré chování:
    `ekf-fusion.md` (brána na konečnost a **proč na to gating nestačí** — `nis > práh` je pro
    `NaN` nepravdivé), `path-following.md` (fail-rámec patří do „neznámo"; `Stop()` teď posílá
    nulu — do dneška ji neposílal nikde, ačkoli dokumentace tvrdila opak),
    `record-replay.md` (razítka streamů v `TimeBase`, a že se rozbor zamrzlého streamu tím
    **nemění**, protože se kotví jen počátek), `configuration.md` (`autorun=true` s jedoucí misí
    nesmí být v uloženém profilu).

  ⚠️ **Co tím pokryté NENÍ:** hlídač umí jen „soubor existuje". Že komentář **popisuje to, co kód
  dělá**, strojově neověří nic — a právě na tom dnes stály dva omyly (V6 a V11). Jediná obrana,
  která zabrala, byla ta, že si autor přečetl, co jsem napsal.

- **Audit, druhá dávka — V4 až V13.** Autor rozhodl **V2 neřešit** (souhlas s rozborem: práh stáří
  měření by robota zastavil i v legitimních případech, chce to jeho číslo ze záznamu). Zbytek
  opraven, opět TDD — u každého nálezu nejdřív test, který na současném kódu spadne.
  Testy **1539 / 115 / 140**, build `x64` i `OrangePI`.

  - **V4 — tichý senzor se tvářil jako zdravý.** Po odpojení USB převodníku zůstane `sp.IsOpen`
    true, `Read` vrací 0 bajtů a ovladač vrátí `null` **bez výjimky**, takže `SensorBase.Process`
    nastavil `isError = false`. V Release tedy IMU/GPS mrtvé, stav zelený, v journalu ani řádek.
    Nově `SilentTimeout` (výchozí 5 s, měří se **od startu**, aby senzor dostal okno na náběh)
    a „nic neměřím" je chyba.
  - **V5 — `Stop()` mohl zatuhnout navždy.** `SensorBase.Stop()` čekal `task.Wait()` **bez
    timeoutu**; u-blox přitom točil `while (pos == null)` bez kontroly zastavení a `Uart` měl
    `ReadTimeout` = `Infinite` (a `Uart.Read(int)` si příznak zrušení na začátku každého volání
    **nuluje**, takže `CancelRead` odblokoval jen jedno čtení). ⚠️ Test to ukázal doslova —
    běh testů s vypnutou opravou **nedoběhl vůbec** a musel se zabít. Léčba na třech místech:
    `StopTimeout` (3 s, pak jen hlášení — vlákno senzoru nic neřídí, kdežto zatuhlý `Stop()`
    zastaví i řídicí smyčku), konečný `ReadTimeout` na UARTu a `stopRequired` ve smyčkách
    u-bloxu a motoru. `stopRequired` je nově `volatile`. Přitom se našlo, že motor při vypínání
    vydával **falešný fail-rámec** — teď vrací `null`, protože fail-rámec dnes brány mise čtou
    jako „neznámo".
  - **V6 — razítka kamer mimo `TimeBase`.** ⚠️ **Autor to rozporoval správně a já to měl vznést
    sám:** napsal jsem, že čas zařízení je „legitimní jiná základna". Není — všechen čas vychází
    z `TimeBase`. **T265** razítkovala `IMUState` (od 6. 9. teče do fúze jako `VIO/yawrate`)
    hodinami kamery, takže se měření buď zahazovala jako `TooOld`, nebo by posunula `tBase`
    a zahodila **VN100, GPS i odometrii**; opraveno na `TimeBase.Now` v obou HAL větvích.
    U **D435** jsou `RGBTimeStamp`/`DepthTimeStamp` jen forenzní pole (ověřeno: mimo ovladače
    je čte **jediné** místo v repu, `ARBot.Analyze`), zato slouží k poznání **zamrzlého streamu** —
    prosté `TimeBase.Now` by tu diagnostiku zabilo. Po dotazu autora zvolena varianta, kdy se
    ukotví jen **počátek** a přírůstky zůstávají z kamery (`DeviceClockAnchor`, 6 testů):
    pravidlo platí bez výjimky a zamrzlé razítko zůstane zamrzlé. `CalcTimeStamp` zrušen.
    Hlídá to `CasZTimeBaseTests` (sken Common/HAL/Runtime; kalendářní datum pro člověka a seed
    jsou povolené).
  - **V7 — datový závod na `GoalField`.** `Step` si pod zámkem bral jen **odkazy** a pak nad
    nimi počítal venku, zatímco `SetGoal` pole mutoval. Step běží na vlákně stupně navigace,
    `SetGoal` volá **mise** ze svého (Track při přechodu na místo, Robotour po QR kódu) — takže
    se to potkává v běžném provozu. Test to reprodukoval: `Collection was modified` přímo uvnitř
    `GoalField.NearestNode`. Výjimku by spolkl `MessageTarget`, cyklus navigace by **tiše vypadl**
    a robot by jel dál po poslední mrkvi. Celý cyklus je teď pod zámkem.
  - **V8 — porucha vize se tvářila jako odpojená kamera.** `FrameProcessor.Process` běžel uvnitř
    `try` snímací smyčky, jejíž `catch` hlásí „odpojeno", boří pipeline a jde do reconnectu —
    softwarová vada v ONNX/RKNN se tedy **přičítala k reálným výpadkům D435**, které se zrovna
    vyšetřují. Nově `CameraVisionStep`: snímek jde dál bez odvozených dat, porucha do `Trace`.
  - **V9 — služba se v crash loopu trvale odstavila.** `StartLimitBurst=5` nebyla pojistka, ale
    vypínač: šestý start skončil `start-limit-hit`, jednotka zůstala `failed` a `Restart=always`
    ji nevrátil — v terénu tedy **natrvalo**. Limit vypnut (`StartLimitIntervalSec=0`); je to
    bezpečné právě proto, že se robot bez výběru mise sám nerozjede, a deterministické příčiny
    (2, 3) dál odfiltruje `RestartPreventExitStatus`. Přidán rostoucí `RestartSec`.
  - **V10 — žádné CI, a čistý klon nešel postavit.** Reprodukováno klonem: `ARBot.Common.csproj`
    kopíroval `NativeLib.dll` **bez** `Condition="Exists"` (větev `OrangePI` ji měla, `x64` ne)
    a ta knihovna v gitu není. Opraveno; navíc `NativeLibAvailability` + `Assert.Ignore`, takže
    testy závislé na knihovně se **přeskočí** místo pádu na `DllNotFoundException` (dřív se
    musely ručně filtrovat). Ověřeno na stromě bez knihovny: **1481 prošlo / 62 přeskočeno /
    0 neúspěšných**. Přidán `.github/workflows/build-and-test.yml` (testy x64, build i publish
    `OrangePI`). ⚠️ **Při tom vznikla a hned se chytila vlastní regrese:** první podoba testu
    dostupnosti volala `ComputeFree(IntPtr.Zero)` a to nativní kód neustál — **shodilo to celý
    testovací host** (835 z 1543 testů a konec). Sonda je teď alokace 16 bajtů. Opraven i
    finalizér `NativeComputeUnit`, který volal P/Invoke bez `try` — neodchycená výjimka ve
    finalizéru ukončí proces.
  - **V11 — profil `pi-freerun.cfg`.** Audit hlásil rozpor: komentář sliboval „defenzivních
    0,1 m/s", hodnota byla `maxspeed=1`. ⚠️ **Opravil jsem to obráceně a autor to vrátil:**
    strop se v průběhu času vědomě **zvedl na 1 m/s** a zapomněl se přepsat komentář — takže
    autoritativní je **hodnota**, ne popis. Hodnota zůstává 1, přepsán je komentář. *(Poučení
    je totéž jako u V6 níž: u rozporu „popis vs. kód" se musí zeptat, která strana je ta
    pravda, ne to uhodnout. Udělal jsem tutéž chybu dvakrát v jednom sezení.)*
    Druhá polovina nálezu platí: `autorun=true` + `mission=freerun` znamenalo, že se robot
    po startu **rozjede sám** — což projekt zakazuje a co headless runtime jinak drží
    dvoufázovým během; nastaveno `autorun=false` (na jeden běh jde zapnout z příkazové řádky).
    Obojí hlídá `ProfilyBezpecnostTests` — a test na strop rychlosti je právě proti tomu
    zapomenutému přepsání: kouká na souvislý blok komentářů **těsně nad klíčem**, takže při
    další změně stropu upozorní, že se musí přepsat obojí.
  - **V12 — `vnrestore.sh` zapisoval do flash bez ptaní.** Bez `set -e` navíc po selhání
    dřívějšího příkazu uložil **polovičatý stav**. Nově `set -euo pipefail` ve všech skriptech
    `deploy/` a potvrzení „ANO" s výpisem toho, co se zapíše (`VNRESTORE_ASSUME_YES=1` pro dávku).
    ⚠️ Tím se rozbily příkazy v `deploy/README.md` — `ssh` bez `-t` nemá TTY, takže by skript
    odmítl; README opraveno na `ssh -t`. Hlídá `DeploySkriptyTests`.
  - **V13 — licence.** `LICENSE.txt` byl nevyplněná šablona MIT → doplněn rok a jméno. Vznikl
    `THIRD-PARTY-NOTICES.md` se soupisem cizích součástí. ⚠️ Tři proprietární binárky
    (`librknnrt.so`, `VectorNav.dll`, `FTD2XX_NET.dll`) jsou označené **(ověřit)** — jejich
    podmínky redistribuce se z repozitáře vyčíst nedají a je potřeba je potvrdit, než se
    z veřejného repa udělá distribuce. Otevřené zůstává i **atribuce OSM (ODbL)** tam, kde se
    mapa zobrazuje, a poznámka o změně v upravených souborech `Src/ThirdParty/Intel.RealSense`
    (Apache 2.0, čl. 4b).

- **Rozpracováno / další krok:** ⚠️ **na zařízení neběželo nic z obou dávek.** Nejblíž k ověření
  jsou V4/V5 (odpojit převodník za běhu a zkusit `systemctl stop`) a V6 (v záznamu z T265 musí
  přestat mizet měření). Ze STŘEDNÍCH nálezů auditu se zatím nesáhlo na nic — nejvíc z nich
  volají `PVTMessage.HeadVeh` (čte offset 64 místo 84), `uBloxGps` výpočet `FixTime` z ITOW
  a `SDC2160Ex`, který nekontroluje prefixy řádků (ztracený řádek = skok `Odo/speed` do fúze,
  kde na senzorová měření není gating).

- **Odkazy:** `ARBot.Common/Devices/SensorBase.cs`,
  `ARBot.Common/Algorithms/ComputeUnit/{NativeComputeUnit,NativeLibAvailability}.cs`,
  `ARBot.Common/Maps/OsmNav/Navigation/GlobalNavigator.cs`,
  `ARBot.HAL/Devices/Camera/{DeviceClockAnchor,CameraVisionStep}.cs`,
  `ARBot.HAL/Devices/Uart/Uart.cs`, `ARBot.HAL/Devices/GPS/uBlox/uBloxGps.cs`,
  `ARBot.HAL/Devices/MotorDriver/SDC2160Ex.cs`, `ARBot.HALArmbian|HALWindows/Devices/Camera/*`,
  `config/pi-freerun.cfg`, `deploy/{arbot.service,vnrestore.sh,vnprobe.sh,stin.sh,README.md}`,
  `LICENSE.txt`, `THIRD-PARTY-NOTICES.md`, `.github/workflows/build-and-test.yml`.

- **Audit projektu (externí, read-only) — opravena bezpečnostní vrstva řízení.** Autor dodal audit
  nad HEAD `0e34771`. Tři kritické a jeden vysoký nález jsem **ověřil přímo ve zdroji dřív, než se
  cokoli měnilo** — sedí všechny čtyři. Postup byl TDD: u každého nejdřív test, který na současném
  kódu **spadne**, a u NaN pojistek se navíc obě vrstvy dočasně vypnuly, aby bylo vidět, že testy
  drží skutečně je (a ne něco jiného). Testy 1528 / 138 / 105, build `x64` i `OrangePI`.

  - **K1 — výjimka v taktu řídicí smyčky se polykala a robot jel po posledním příkazu.**
    `ControlLoop.OnTick` neměl kolem výpočtu try/catch, `Scheduler.PumpDue` výjimku pustil dál
    (a **přeskočil zbytek dávky**) a v `ARBotRuntime` ji spolkl `Debug.WriteLine`, tedy v Release
    beze stopy. Trvale házející regulátor (NaN v póze, degenerovaný úsek) = žádné `Drive(0,0)`,
    poslední rychlost zůstala v motorové jednotce do zásahu jejího 500ms watchdogu. Teď výjimka
    znamená `Drive(0,0)` + `DriveCommandMsg` s nulami + hlášení do `Trace`; forward snímků zůstal
    **mimo** ten try, aby porucha řízení neoslepila zároveň záznam, ze kterého se hledá.
  - **V1 — `Stop()` nikdy neposlal motorům nulu.** `Drive(0,0)` byl v driveru jen v konstruktoru.
    Platilo pro SIGTERM, `/stop`, `/poweroff` i přestavbu runtime při volbě mise — dokumentace
    tvrdila opak. Nula je teď v `ControlLoop.Stop()` (runtime ji zastavuje jako stupeň), za
    odregistrováním taktu, aby po ní už nikdo neposlal nenulový příkaz. ⚠️ Tři existující testy
    měřily `motor.LastDif` **až po** `loop.Stop()` — odečet se posunul před něj, chování se
    nezměkčilo.
  - **K2 — brána „mise jen při drženém nouzovém zastavení" prošla s odpojeným motorovým UARTem.**
    `SDC2160Ex` po chybě vyrábí každých 500 ms fail-rámec s `IsEmergencyStop = true`; to je
    fail-safe pro **řídicí smyčku**, ne měření tlačítka — a rámec je *čerstvý*, takže kontrolu
    stáří projde. Automat Tracku i Robotouru se podle něj posunul do „čeká na uvolnění" a
    **obnovení linky s nestisknutým tlačítkem se přečetlo jako pokyn „jeď"**; v testu to skončilo
    ve fázi `Driving`, resp. otevřelo QR skener. Rozlišuje to `HasMeasurement` (existovalo, četlo
    ho **jediné** místo v repu): fail-rámec = „žádná zpráva", automat se nehne, obě serverové brány
    (`MissionBlockedReason`, zápis kalibrace do senzoru) blokují. Totéž v `StopHold.NoteMotorState`
    — nuly z fail-rámce nejsou měřené stání, a `CameraRecoverySupervisor` na tom čeká.
  - **K3 — jedno vadné měření otrávilo fúzi natrvalo.** `Ekf.UpdateStep` nekontroloval konečnost
    a **NaN projde i gatingem** (`nis > práh` je pro NaN nepravdivé), takže se zapekl do checkpointů
    i do `xBase/pBase`. Dvě vrstvy: brána v `AsyncFusionEngine.Enqueue` (NaN/∞ v hodnotě nebo v R se
    do okna vůbec nedostane — jinak by se přepočítával pořád dokola; počítadlo `DroppedNotFinite`
    + rozpad po zdrojích) a pojistka na **výsledek** kroku v `UpdateStep`, která chytí i singulární
    `S` (nulové R při `imuheadingstd=0` a `YprU=0` — MathNet tam nehází, vrací nekonečna).

- **V3 — diagnostika poruch z `Debug` do `Trace`** na cestách, které audit jmenoval: výjimka
  v `Consume` **kteréhokoli** stupně (`MessageTarget`), celý cyklus `LocalNavigator` + hláška
  „NOUZOVE ZASTAVENI - kolize", `Uart.ReportEx` (jediné místo, kde se hlásí, že port nejde otevřít),
  zahozené pakety VN100, čtení u-bloxu, mise Track/Robotour/FreeRun, `GlobalNavigator.Probe`,
  QR dekodér a kroky `ARBotRuntime.Stop()`. Protože to jsou **horké cesty** (takt 10×/s, rámce
  100×/s, snímky 30×/s), vznikl škrtič `ARBot.Common/Diagnostics/PoruchaHlasic.cs`: první výskyt
  celý, další až po 5 s i s počtem potlačených, jiný druh poruchy jde ven hned. ⚠️ Bez škrcení by
  trvalá porucha zaplavila `Trace` i záznam a narazila na strop `TraceInfoBridge.MaxPerSecond` —
  ztratila by se právě ta **první**, nejvíc vypovídající hláška.
  Hlídá to nový `DiagnostikaPoruchTests` (`DiagnostikaSenzoruTests` kryje jen složky `Devices`
  a jen vzorek `Debug.WriteLine($"{Name}: …`, takže žádné z těch míst neviděl) — a **rovnou našel
  dalších sedm** neošetřených v `ARBotRuntime`.

- **Rozpracováno / další krok:** ⚠️ **nic z toho neběželo na zařízení** — vše jen build, testy
  a rozbor zdroje. Z auditu zbývají zejména **V2** (fúze extrapoluje bez omezení; ztráta GPS+IMU
  při živých kamerách robota nezastaví), **V4/V5** (po odpojení převodníku driver nehlásí `IsError`;
  `Stop()` může zatuhnout na UARTu bez dat — kandidát na zatuhnutí `Start()` ze 14. 9.), **V6**
  (razítka D435/T265 ze systémových hodin, ne z `TimeBase`), **V9** (crash loop odstaví službu
  trvale), **V10** (žádné CI, čistý klon nejde postavit) a **V13** (licence a NOTICE).
  Zbylých ~25 míst s `Debug.WriteLine(ex)` je hlavně v UI projektu, kde vývojář panel
  *Debug output* vidí — proto nižší priorita; seznam v `DiagnostikaPoruchTests` je správné místo,
  kam je postupně přidávat.

- **Odkazy:** `ARBot.Common/Runtime/ControlLoop.cs`, `ARBot.Common/Runtime/StopHold.cs`,
  `ARBot.Common/Communication/MessageTarget.cs`, `ARBot.Common/Fusion/{Ekf,AsyncFusionEngine}.cs`,
  `ARBot.Common/Missions/{TrackMission,RobotourMission,FreeRunMission}.cs`,
  `ARBot.Common/Diagnostics/PoruchaHlasic.cs`, `ARBot.Common/Occupancy/LocalNavigator.cs`,
  `ARBot.HAL/Devices/Uart/Uart.cs`, `ARBot.Runtime/Web/WebStatus.cs`,
  `ARBot.Runtime/Robot/ARBotRuntime.cs`.

- **Zadání (teoretická otázka autora):** *co se stane, když se v současném nastavení zapnou korekce
  podle koridoru?* Rozbor z dokumentovaných σ a kadencí našel tři věci, které se do kódu propsaly.

- **Nález 1 — tvrzení „korekce kurzu je ve fúzi bezmocná" už NEPLATÍ.** Bylo naměřené 22. 8. 2026,
  tedy **před** `imuheadingstd=5` a `imuheadinghz=1` z 12. 9. Poměr informace `f/σ²` se překlopil
  z **kompas 220 : 1 nad koridorem** na **koridor ~150–1000 : 1 nad kompasem** — o pět řádů.
  Metoda reprodukuje obě dřívější publikovaná čísla (35 : 1 u korelace, ~200 : 1 u kurzu), takže
  sedí; samotný závěr je ale **výpočet, ne měření**. Opraveno v `CLAUDE.md`
  i [map-correlation-localization.md](map-correlation-localization.md).

- **Nález 2 — šířková brána koridoru se ptala dřív, než se bylo z čeho učit.** Porovnání
  s `widths.Estimate(...)` běželo **před** `widths.Update(...)`, a `Estimate` vrací při prvním
  kontaktu s hranou **mapovou** šířku — tedy u cest bez tagu `width` jen default `roadwidth=` (3 m).
  Na cestě širší než 4,5 m se první měření nepřijalo **nikdy**, filtr se nezaložil a hrana zůstala
  **němá navždy**. `OSM/Hviezdoslavova.osm` nemá **ani jeden** tag `width` (412 way), takže na
  vozovce by koridor nezměřil nic — a v `ARBot.Analyze corridor` by to vypadalo jako porucha
  detektoru (`WidthDisagreement`), ne jako zámek v pořadí bran.

- **Hotovo — `RoadWidthEstimator` (odhad šířky s verdiktem kvality).** Na podnět autora
  („neměl by ten odhad běžet bez filtru šířky a řešit kvalitu odhadu?") — a jeho rozdělení bylo
  lepší než původně navržené *medián z prvních N*, protože to je pořád **lepkavé**. Estimátor běží
  **bez brány**, drží okno posledních měření, polohu bere **mediánem** a kvalitu z **MAD**; dokud
  si měření nesednou, řekne „nevím" (`CorridorFixReason.WidthNotTrusted`) a do fúze se neposílá nic.
  Ze špatného začátku se sám opraví — to starý `RoadWidthFilter` neumí.
  ⚠️ **Padlo tím zdůvodnění u `WidthUpdateMaxDisagreementM`:** šířka je `Width = cL − cR` v rámci
  robotu, takže **na póze nezávisí vůbec** a chyba pózy se do ní dostat nemůže. Kvalitu proto měř
  **shodou měření mezi sebou**, ne shodou s mapou — a podmiňovat učení pózou na 0,3 m by vyrobilo
  **týž zámek**, který se odstraňoval. `RoadWidthFilter` i jeho testy zůstávají (pravidlo
  o migracích), jen je `CorridorLocalizer` nepoužívá.

- **Hotovo — odtlumení koridoru: `corridorstd=` / `corridorheadingstd=` / `corridorhz=`.** Táž
  léčba a týž důvod jako `gpsposstd` u GPS a `imuheadingstd` + `imuheadinghz` u kompasu: koridor
  měří snímek co snímek **týž fyzický okraj cesty**, takže jeho chyba je časově korelovaná.
  Sigmy se skládají **kvadraticky**, škrtí se **jen posílání** (ne výpočet — `RoadCorridorMsg`
  chodí dál v plné kadenci, aby šly prahy proladit offline ze záznamu), kvótu spotřebuje **jen
  úspěšné odeslání** a skok času vzad škrcení resetuje. **Výchozí 0 = dnešní chování schválně**:
  u `imuheadingstd` je default 5°, protože ten bias byl změřený, kdežto **dekorelační čas koridoru
  změřený není** — nenulový default by byl odhad vydávaný za znalost.

- **Hotovo — `config/pi-provoz.cfg` v měřicím režimu:** `corridor=true`, `corridorsend=false`,
  `measdiag=Corridor`. Plná zátěž, plná diagnostika do záznamu, **nulový vliv na řízení**; důvod je
  spočítaný — s `gpsposstd=30` (GPS má 400× méně informace) by příčná autorita koridoru byla řádu
  **10⁵–10⁶ : 1**. Odtlumovací parametry jsou v profilu **zakomentované**: nastaví se z prvního
  záznamu, ne odhadem.

- **Ověření:** `dotnet build` celého řešení a testy pod `x64` — **1499 / 105 / 125** zelených
  (24 nových: 9 estimátor, 7 důvěra v šířku, 7 odtlumení, plus úpravy stávajících).
  ⚠️ **Na zařízení neběželo nic.** Dva stávající testy se musely přepsat, protože popisovaly
  právě to chování, které se opravuje; `NesouhlasSirky_seNepusti` se přesunul do
  `CorridorWidthTrustTests` — na jediném cyklu se už vyjádřit nedá, protože dva nesouhlasné vzorky
  správně dávají „nevím", ne „nesouhlasí".

- **Rozpracováno / další krok:** pořídit **měřicí jízdu** a nad záznamem pustit
  `ARBot.Analyze corridor` — rozpad `FixReason` (platí předpověď, že převládne `WidthNotTrusted`
  nebo `WidthDisagreement`?), skutečná kadence a σ na reálném asfaltu, a z posloupnosti `Width`
  **doladit prahy kvality i škrcení offline**. Teprve potom `corridorsend=true`. Otevřené zůstává
  i to, co se vědomě odložilo: **zápis naučené šířky zpátky do mapy** (dnes ji vidí jen vlastní
  brány koridoru — ne `RoadScene`, ne kreslení, nepřežije restart) — vlastní spec, mimo jiné kvůli
  tomu, že `RoadScene` se staví i pro **virtuální kameru**, takže by se simulace začala dívat na
  vlastní odhad.

- **Odkazy:** `Src/ARBot.Common/Localization/{RoadWidthEstimator,RoadWidthEstimatorConfig,
  CorridorLocalizer,CorridorLocalizerConfig}.cs`, `Src/ARBot.Common/Configuration/{ParamRegistry,
  ParamParsers}.cs`, `Src/ARBot.Runtime/Robot/ARBotRuntime.cs`, `config/pi-provoz.cfg`,
  `Src/ARBot.Common.Tests/Localization/{RoadWidthEstimatorTests,CorridorWidthTrustTests,
  CorridorDeweightTests}.cs`; [map-correlation-localization.md](map-correlation-localization.md),
  sekce „Šířka cesty: odhad s verdiktem kvality" a „Odtlumení koridoru".

- **Hotovo — naučená šířka jde DÁL DO MAPY** (`roadwidthmap=`, výchozí `false`). Pokračování
  odpoledne: odhad šířky zůstával uvnitř `CorridorLocalizer`u a nedosáhl na `RoadScene` (tedy na
  korelaci s mapou, kde má jako jediný **algoritmický** dopad) ani na `MapMsg` (World pohled,
  webový půdorys). Návrh: [plan-naucena-sirka-do-mapy.md](plan-naucena-sirka-do-mapy.md),
  kroky [plan-naucena-sirka-do-mapy-kroky.md](plan-naucena-sirka-do-mapy-kroky.md).

  - **Překryv, ne přepis grafu.** `RoadWidthOverrides` je **neměnná** mapa `nodeId → šířka`, kterou
    konzumenti dostanou jako volitelný parametr. Přestavět `RoadNetwork` se zamítlo: `Node.Width`
    je `get`-only a síť drží kromě korelátoru i `GlobalNavigator`, `RoadAxis` a `TrackMission`,
    takže výměna sítě za běhu je **záměna identity toho, podle čeho robot jede**.
  - **Šířku nese UZEL, ne cesta** (rozhodnutí autora), takže převod používá **totéž pravidlo
    maxima jako `GraphBuilder`**. ⚠️ Chodník u vozovky tím podědí její šířku — **známá mez**, ne
    vada; léčbou by byla šířka per hrana a s ní `MapMsg` verze 2.
  - **Přestavuje `RoadWidthMapUpdater`**: tikem je `RoadCorridorMsg` ze streamu (chodí i u
    zamítnutých cyklů, takže netřeba časovač), daty **přímo estimátor** (zpráva nese naměřenou
    šířku, ne verdikt kvality per hrana). Práh 0,25 m **a** odstup 10 s; skok času vzad odstup
    resetuje. Scéna korelátoru se **atomicky zamění** (je neměnná) a `Process` si ji bere
    **jednou na začátku** — táž vada už jednou byla u pózy v `CorridorLocalizer.Process`.
  - ⚠️ **Oddělení od virtuální kamery je konstrukcí, ne kázní:** scéna rendereru se staví zvlášť
    v `ARBotHW` a nikdo jí překryv nepředá. Kdyby ho dostala, simulace by renderovala podle odhadu
    a koridor by měřil **sám sebe** — táž past jako `camerapose=fusion` (22. 8. 2026). Hlídají to
    dva testy, z toho jeden čte zdrojový text `ARBotHW.cs`.
  - **Perzistence vědomě NENÍ** (rozhodnutí autora): naučená šířka nepřežije restart. Kdyby
    přežívala, přežil by i špatný odhad — a už by ho nikdo nepřepsal měřením, protože šířková
    brána ho brání.

- **Ověření (druhá část dne):** build celého řešení a testy pod `x64` — **1509 / 105 / 134**
  zelených (19 nových). **Simulace projetá:** `roadwidthmap=true` nad `OSM/SyntetickyRovny.osm`
  → *„Naucena sirka cesty: mapa prestavena (9 uzlu, prestaveb celkem 1)"*; bez parametru se
  nezměnilo nic a v `Trace` je proč. ⚠️ **Na zařízení neběželo nic.**
  ⚠️ Mimochodem: ta mapa `width` tagy **má** (2 m), takže přestavbu spustil rozdíl mezi naměřenou
  a mapovou šířkou nad práh — přesně ten vedlejší produkt „tady je cesta jinak široká, než říká
  mapa", kvůli kterému to celé vzniklo.

- **Tři nálezy při psaní plánu**, které by jinak zastavily práci v půlce: `ARBot.Runtime.Tests`
  **nereferencuje** `ARBot.Common.Tests` (testovací scény tam nejsou → vlastní `TestRoadNetwork`),
  `ParamDef.Default` se čte přes `Param.Def`, a `mapPath` je lokální v **jiné** metodě, než kde se
  drátuje (jméno mapy se bere z `MapMessage?.Name`).

- **⚠️ Vada nalezená autorem hned při prvním proklikání — a navenek vypadala jako „nefunguje to".**
  Dvoumapový rig (`SyntetickyKoridor.osm` 3 m proti `SyntetickyKoridorPosunuty.osm` 2 m ve východní
  části), šířka jízdní mapy se **neaktualizovala**. Příčina byla v `RoadWidthOverrides.Build`:
  do maxima přispívala i cesta **bez** odhadu, a to svou **mapovou** hodnotou. Naučené **zúžení**
  se tím na každém sdíleném uzlu přehlasilo — a protože půlšířky segmentu se berou z jeho dvou
  **koncových uzlů**, zůstala celá naučená cesta široká všude, kde se dotýká jiné cesty, tedy
  prakticky na celé síti.

  **Léčba:** mapová šířka nezměřené cesty je **default, ne důkaz**, takže se maxima **neúčastní**.
  Šířka uzlu = maximum jen přes cesty, které **mají odhad**. Po opravě tentýž rig dá **4 přestavby**
  (2 → 3 → 5 → 7 uzlů, jak robot projíždí a učí se další cesty); před ní nebylo vidět nic.
  Drží to `RoadWidthOverridesTests.UzsiOdhadNaSdilenemUzlu_seNEZTRATI`.

  ⚠️ **Nový důsledek, který platí:** zúžení se propaguje i do **nezměřeného** souseda ve společném
  uzlu. Je to táž vlastnost jako dřív přiznané „chodník podědí šířku vozovky", jen opačným směrem;
  léčbou by byla šířka **per hrana** (a s ní `MapMsg` verze 2), ne úprava pravidla.

  ⚠️ **Past v testech, která to pustila dál:** test `UzsiOdhadNezMapa_uzelZuzi` používal
  `StraightEastRoad`, tedy **jedinou cestu bez sdílených uzlů** — a proto prošel. Zúžení se láme
  teprve na síti, kde se cesty stýkají; na to je teď test nad T-křižovatkou.

  ⚠️ **A vedlejší nález:** nad `SyntetickyRovny` rigem (obě mapy `width=2`) se přestavba spustí
  taky, ale rozdíl je **16 mm** (koridor měří 2,016 m proti mapovým 2,000) — tedy **pod pixelem**.
  Hláška přitom hlásí „9 uzlu", což zní jako událost. ✅ **Obojí opraveno týž den na pokyn autora:**
  (a) práh se teď porovnává proti **účinné** šířce — naposledy použité, a když se ještě
  nepřestavovalo, proti **mapové**; dřív se proti mapě neporovnávalo nikdy, takže první přestavbu
  spustila jakákoli důvěryhodná šířka. (b) Hláška nese **velikost** změny
  (`nejvetsi zmena 3,00 -> 2,00 m (o 1,00 m), 7 uzlu`), ne jen počet uzlů — z počtu nešlo poznat
  16 mm od 16 m, a přesně to autora poslalo hledat vadu tam, kde nebyla. Táž past jako u
  `CLEAR_HALT` (14. 9.) a u zón se třemi pixely.
  **Změřeno po opravě:** rig se **shodnými** šířkami obou map dá **0 přestaveb** (16 mm je pod
  prahem), rig s rozdílem 1 m přestavuje dál.

- **Rozpracováno / další krok:** prahy `RebuildThresholdM` 0,25 m a `MinRebuildPeriodSec` 10 s jsou
  **odhad**. Doladit je z prvního záznamu — jde to **offline**, protože celý mechanismus je čistá
  funkce posloupnosti `Width` z `RoadCorridorMsg`. A pořád platí to hlavní: **jestli korelaci
  naučená šířka pomůže, se tímhle nedozvíme** — `mapcorr` je ve výchozím stavu vypnutý a jeho tři
  podmínky platí dál. Tohle dodalo **předpoklad, ne výsledek**.

- **Odkazy (druhá část dne):** `Src/ARBot.Common/Maps/OsmNav/Graph/{RoadWidthOverrides,RoadScene,
  RoadNetwork}.cs`, `Src/ARBot.Common/Localization/MapCorrelator.cs`,
  `Src/ARBot.Runtime/Robot/{RoadWidthMapUpdater,ARBotRuntime}.cs`,
  `Src/ARBot.Common/Configuration/ParamRegistry.cs`,
  `Src/ARBot.Common.Tests/OsmNav.Tests/Graph/{RoadWidthOverridesTests,RoadSceneWidthOverrideTests}.cs`,
  `Src/ARBot.Common.Tests/Localization/MapCorrelatorSceneSwapTests.cs`,
  `Src/ARBot.Runtime.Tests/{TestRoadNetwork,RoadWidthMapUpdaterTests,RoadWidthVirtualCameraIsolationTests}.cs`.

- **Web — doplněny ročníky 2024 a 2025 do tabulky umístění v soutěžích.** Tabulka na
  `docs/pages/umisteni-v-soutezich.html` končila rokem 2023. Doplněno (oba roky robot U2):
  **2025** Robotem rovně 7., Robotour 4–5.; **2024** Robotem rovně 2.
  Řádek **2026** nevznikl — na Robotem rovně 2026 robot nejel a jiný výsledek za ten rok není.
  ⚠️ **Prázdné pole u Robotouru 2024 neznamená neúčast** — ten ročník se nekonal, byl zrušený
  kvůli povodním; legenda tabulky říká „prázdné = nezúčastnil se", takže to pod tabulkou
  musí být řečeno, jinak by číslo chybělo ze špatného důvodu.
  ⚠️ **Čísla i zdroje dodal autor; z prostředí, kde úprava vznikla, je ověřit nešlo** —
  `robotika.cz` i `ok1kpi.cz` tam blokovala síťová politika (`EGRESS_BLOCKED`), takže odkazy
  nejsou proklikané.
- **Umístění 2024 a 2025 jsou rovnou odkazy na výsledkové listiny** (pokyn autora) — místo
  odstavce s odkazy pod tabulkou. ⚠️ **Odkaz v buňce se NESMÍ obarvit jako odkaz:** `site.css`
  má `a{color:var(--accent)}` a týž accent už v téhle tabulce znamená **vítězství**
  (`td.win`), takže prolinkovaná sedmička by vypadala jako výhra. Řeší to
  `table.results td a{color:inherit}` + tečkované podtržení; v buňce s vítězstvím se accent
  přes `inherit` zdědí správně. Ověřeno v prohlížeči nad `docs/` (win zůstává accent, odkaz v buňce
  má barvu textu a tečkované podtržení).
- **Odkazy:** `docs/pages/umisteni-v-soutezich.html`, `docs/assets/site.css`,
  `docs/README.md` (rozsah v přehledu převzatých stránek 2009–2023 → 2009–2025).



**Kompas v záznamu ze 14. 9. je rozbitý — kalibrace z 11. 9. přestala účinkovat.** Na dotaz autora
(„směr robotu se pomalu ustaloval, je to nastavením nejistot v GPS a VN100?") rozbor
`records/test/20260914-170945.rec` a `20260914-170611.rec` proti `20260912-131024.rec`.

- **Odpověď na dotaz: ne.** `odhad − IMU yaw` je po minutách 0–4° se sd pod 1,5°, takže fúze kurz
  pořád **přebírá z kompasu**; `imuheadingstd=5` a `imuheadinghz=1` vazbu jen povolily (2,15° ± 8,60°
  proti dřívějším ±0,06°), nepřevzaly ji. A rozpor `IMU yaw − GPS kurz` se **vůbec neusazuje**
  (−11,7 → −14,3 → −31,4 → −15,2° po minutách) — ustalování by bylo klesající |rozpor|.
- **Skutečná příčina: nové tvrdé železo.** `∣B∣` při stání **0,614 G** proti referenčním 0,4897
  a proti **0,498 G** naměřeným 12. 9.; rozpětí přes záznam **0,177 G** (12. 9. 0,019 G, před kalibrací
  7. 9. 0,148 G), zbytkové tvrdé železo **0,481 G** proti 0,0023 G. Harmonické chyby kurzu
  3,6/2,9° → **12,8/8,1°**, `IMU yaw − GPS kurz` p50 **−15,6°** (sd 13,0°, rozsah −8 až −37°).
- **A odtud i to „pomalé ustalování":** VPE uvnitř senzoru se táhne za polem s `K` = 0,0029 1/s,
  tedy **τ = 345 s** (obě nahrávky ze 14. 9. shodně) proti řádově 0,2 1/s 12. 9. Potvrzuje to
  doměnku z 12. 9., že dlouhá konstanta je důsledek nezkalibrovaného železa (206 → 53 s) — teď je
  zpátky a horší. Je to **v senzoru**, naše nastavení nejistot na to nesahají.
- **Dva omyly, které opravílo až měření:** (a) „závislost `∣B∣` na proudu motorů" — vychází
  +0,00543 G/A v jednom běhu a **−0,01523 G/A v druhém** týž den, protože **η² = 0,927** odchylky
  vysvětlí sám kurz (robot jel s proudem jinam, než když stál); je to těleso, ne motory, a tedy
  kalibrovatelné. (b) dvanáctka z proložení koule (`[0,036; −0,154; −0,454] G`) je **nepoužitelná** —
  běžná jízda složku `z` neměří a podmíněnost 117 sama nestačí (táž past jako 10. 9.); vodorovná
  složka navíc nesedí s 1. harmonickou (0,158 proti ~0,044 G).
- **Třetí omyl, který si našel sám sebe:** širší okno u toho měření kamer nedá přesnější číslo,
  ale **špatné** — při `camwin=5,5` vyjde 22,7 mG, protože se do okna dostane 6° otočení robotu.
  Proto se ke každému řádku tiskne změna atitudy a blok si nespolehlivý řádek sám označí.
  ⚠️ A složka `z` tvrdého železa je v obou bězích nesmysl (−0,454 vs −0,722 G) — běžná jízda
  náklon nemá, takže `z` není měřená; z mediánu `|B|` vychází spíš ~−0,15 G.
- **Hotovo:** `ARBot.Analyze heading` má nový blok **„VYVOJ ROZPORU V CASE"** (`--bin=`, výchozí 60 s):
  po koších `IMU yaw − GPS kurz`, `odhad − GPS kurz` a `odhad − IMU yaw`. Třetí sloupec jde měřit
  i **ve stání**, takže je vidět i usazování po startu, kdy robot ještě čeká na uvolnění stopu.
  Report se na tuhle „model-free kontrolu" už dřív odkazoval (`vn100`, blok 2), ale netiskl ji.
  A `ARBot.Analyze vn100` má **blok 5 „JE POLE VAZANE NA KAMERY (JEJICH KABELY)"** (`--camwin=`,
  `--camdead=`): čte jen **index** (čas a jméno kamery, ne obrazy — jinak by to na 23 GB trvalo
  desítky minut) a k každému rozsvícení/zhasnutí kamery tiskne změnu **středního vektoru pole
  v tělese** (ne `|B|` — to je slepé na příspěvek kolmý na pole a plete se s kurzem) plus změnu
  atitudy jako kontrolu záměny s otáčením. Build čistý, `ARBot.Runtime.Tests` 125 zelených.
- **✅ Zdroj nalezen a zužený měřením: KABELY ke kamerám** (autor upřesnil, že 13. 9. se
  prohodily kabely, ne kamery, a že jsou možná moc blízko). **Není to jejich proud:** nový blok 5
  `ARBot.Analyze vn100` využije toho, že nahrávání začíná dřív než D435 — při rozsvícení obou kamer
  v 6,5 s se pole posune jen o **6,4 mG** při stojícím robotu (yaw 0,3°, náklon 0,0°), tedy **4 %**
  vodorovného offsetu ~160 mG. **Je to jejich železo** (stínění, konektory, feritové jádro):
  rušení je konstantní vektor v tělese (`sd(|B|)` po odečtení 0,0040 / 0,0203 G) a jeho vodorovná
  složka je v obou bězích téhož dne shodná — `(0,059; −0,157)` a `(0,036; −0,154) G`.
  Proti zemským 0,199 G to samo dá chybu kurzu až ±53°.
- **Rozpracované / další krok:** dát kabely do polohy, ve které mají zůstat, pak **minutový záznam
  s jednou otočkou na místě** (rozpětí `|B|` přes otočku: 12. 9. 0,019 G, teď 0,177 G) — a **teprve
  pak** `mission=magcal`, **s náklony na obě strany**.
  ⚠️ Nevysvětlený vedlejší nález: **klidový bias gyra −161 a −453 °/h** proti +13 °/h 12. 9.
  ⚠️ A platí to i zpětně: všechno, co se nad tímto záznamem měřilo (`localplan` ze 14. 9.),
  je měřeno **při rozbitém kurzu**.
- **Dotaz autora: byla za jízdy aplikována korekce na koridor? — NE, a ani se nepočítala.**
  Účinná konfigurace v záznamu má `corridor=false` i `mapcorr=false` (obojí *default*), takže se
  stupeň vůbec nezaložil; `corridorsend=true` na tom nic nemění — rozhoduje jen o tom, jestli
  **existující** stupeň posílá do fúze. Nezávislé potvrzení: v záznamu **není ani jedna**
  `RoadCorridorMsg` / `MapCorrelationMsg` (15 typů zpráv, `ARBot.Analyze types`) — kdyby stupeň
  běžel jen „na měření", zpráva by tam byla. Kurz tedy celých 13 minut neměl **žádnou** druhou
  referenci a šel z kompasu 1:1 do mapy i do mrkve.
- ⚠️ **Nález při tom: trasovací hlášky z drátování se do záznamu NEDOSTANOU.** `ARBotRuntime`
  zakládá `TraceInfoBridge` až **za** `BuildSensorSources`, takže řádky jako
  „*corridor=false: hranova lokalizace se nezaklada*" jsou v journalu, ale v `.rec` ne — u záznamu
  z terénu (kde je po ruce jen `.rec`) se tedy **nedá přečíst, proč** stupeň nevznikl; jde to jen
  odvodit z výpisu konfigurace a z chybějící zprávy. Je to táž třída mezery jako „účinná
  konfigurace se do záznamu nedostávala vůbec" (opraveno 5. 9.). Neopraveno.
- **A na ten test kabelů vzniklo živé měřidlo v UI** (žádost autora): dokument **IMU** má panel
  magnetometru — `|B|` a jeho **rozpětí** přes okno, **rozdíl X/Y/Z/`|B|` proti nule v mG**
  (*Vynulovat* = průměr posledního půl sekundy), **graf posledních 60 s** a řádek **„Klid"**.
  Postup je „robot stojí → Vynulovat → pohnout kabelem → přečíst rozdíl".
  ⚠️ **Bez řádku „Klid" by měřidlo lhalo:** pootočení o 1° udělá ve vodorovné složce ~3,5 mG,
  tedy víc než celý hledaný efekt (6,4 mG) — a **neznámá úhlová rychlost se počítá jako
  „neplatí"**, ne jako klid. Poučení je přímo z dnešního rozboru záznamu, kde širší okno dalo
  22,7 mG místo 6,4 právě tím, že do něj spadlo 6° otočení.
  **Hotovo:** `ARBot.Common/Diagnostics/MagTrace.cs` (v `Common` schválně — aby šla logika
  otestovat; **11 testů**, mj. že se vložené rušení vrátí zpátky a že otočení robotu shodí
  verdikt), `ARBot/Views/Controls/MagnetometerChartControl.cs`, panel v `IMUDocumentView.axaml`.
  Sbírá se **na vlákně senzoru**, ne až v UI — `IMUDocument` má backpressure a mezilehlá měření
  zahazuje, takže by statistika přes okno počítala jen z toho, co stihlo UI.
  ⚠️ **Ověřeno proklikáním v simulaci** (build, 1562 testů `Common`), **na skutečném VN100
  neběželo**. Obrázek: `doc/media/imu-magnetometr-2026-09-15.png`.
- **Panel po připomínkách autora přestavěný** (týž den): (a) **budíky jsou na jednom řádku
  s čísly** — dřív byly nad tabulkami a dokument byl vyšší než obrazovka; ušetřený prostor dostal
  graf (výška `*`). (b) **Graf po naplnení okna poskakoval** — dvě příčiny: časová osa se brala
  z **rozsahu dat** (dokud se buffer plní, měřítko se plynule mění a po naplnění skokem ustane) a
  svislá osa se počítala pokadždé znovu z maxima v okně (přeskakovala mezi stupni, když špička
  do okna vstoupila nebo z něj vypadla). Teď je časová osa **celé okno** kotvené na nejnovější
  vzorek a svislá má **hysterezi** (nahoru hned, dolů až pod polovinou).
- **⚠️ „`|B|` pořád ukazuje 0" není vada panelu, ale vlastnost simulace** (dotaz autora): šum
  `VirtualImu` sedí na **kurzu** (pole se počítá z už zašuměného headingu), takže vektor jen
  rotuje a jeho velikost je **konstrukcí konstantní** — složky šumí o ±10 mG a `|B|` stojí.
  ✅ **Vyzkoušet to teď jde**: `MagHardIronG` šlo dosud nastavit jen z kódu, teď je v panelu
  *Virtuální senzory* jako **tvrdé železo X/Y/Z [mG]**. Změřeno prokliknutím: skok 0 → 60 mG v X
  dá `|B|` **0,4818 → 0,5094 G**, rozpětí 0,0276 a `Rozdíl |B|` 13,6 mG. Železo se navíc teď
  počítá do `HasSystematicError` (a maže ho *Vynulovat chyby*) — je to táž třída chyby jako bias
  kurzu a stejně snadno se zapomene zapnutá.
- **⚠️ A ještě jedna past, kterou našlo až psaní té opravy:** referencí pro `|B|` **nesmí být
  délka referenčního vektoru** — bez nuly je referencí průměrný *vektor*, a `|průměr|` je při šumu
  vždy menší než průměr z `|·|`, takže by křivka `|B|` seděla mimo nulu o `σ²/(2|B|)`.
- **Zahozená odbočka (záměrně):** zkoušel jsem přidat `open=imu`, aby šel panel otevřít
  z profilu (na zařízení se aplikace dohlíží přes vzdálenou plochu z mobilu, kde je dvojklik do
  seznamu senzorů horsi než menu). Naráží to ale na životní cyklus: **virtuální senzory zakládá
  teprve `ARBotRuntime.Start`**, takze při startu žádná IMU ještě není a dokument senzoru se bez
  instance založit nedá; ani pollování to v simulaci nerozchodilo a příčinu jsem nedohledal.
  **Vráceno do původního stavu** — panel se otevírá dvojklikem v panelu *Sensors*.
- **Odkazy:** `Src/ARBot.Analyze/HeadingReferencesReport.cs`, `Src/ARBot.Analyze/Vn100Report.cs`,
  `Src/ARBot.Analyze/Program.cs`, `Src/ARBot.Runtime/Robot/ARBotRuntime.cs` (pořadí
  `BuildSensorSources` / `traceBridge`),
  [imu-and-frames.md](imu-and-frames.md) (sekce „Kalibrace přestala účinkovat").

---

## 2026-09-14

**Runtime zatuhl při volbě mise; z toho hlídač zatuhnutí (`HangWatchdog`).** Rozbor dvou záznamů
z jízdy na Hviezdoslavově + journalu ze zařízení.

- **Co se stalo:** ve 14 hodin běžela služba třikrát. Třetí proces se v 17:23:13 při volbě mise ze
  stránky **zasekl uvnitř `ARBotRuntime.Start(Mode.Run)`** — v journalu doběhlo `corridor=false`
  a `mission=track` už **nikdy**, ačkoli o dvě kola dřív bylo mezi nimi **5 ms**. Proces žil dál
  (vlákno T265 logovalo ještě dvě minuty), ale stránka umlkla; v 17:25:29 autor robota vypnul.
  Zásek je tedy mezi `TrackPlan.Load` a `track.StartMission()` v `ARBotRuntime.cs`.
- **Dva omyly po cestě, oba opravené měřením:** (a) „konec `.rec` = pád" — záznam zavírá `Stop()`,
  takže konec souboru o zatuhnutí neříká nic; (b) „deska spadla" — tvrdý konec journalu způsobilo
  vypnutí člověkem. Přisoudit si taky nešlo, že stránka umlkla kvůli zámku v `Start()`:
  `HandleMission` odpovídá hned a stránka se kreslí z `WebStatus`, ne zpod `gate` — **mechanismus
  zůstává neprokázaný**.
- **Hotovo:** `HangWatchdog` (`ARBot.Runtime/HangWatchdog.cs`) — sourozenec `CrashLog`: ten chytá
  pád, tenhle operaci, která neskončila vůbec. `Start(Mode.Run)` je obalený, po `hangwatch=`
  sekundách (výchozí 20) jde do `Trace` hlášení a vedle něj **minidump** (`createdump -n`) do
  `logs/hang-*.dmp`. Arm **před zámkem** (zatuhnout jde i na čekání na `gate`), **jen `Run`**
  (`WireView` staví index nad gigabajty), a když práce nakonec doběhne, hlídač to **dopíše**.
  Build čistý, **10 testů** (`HangWatchdogTests`) + sady 125 / 1468 / 105 zelené.
  ⚠️ **Na zařízení hlídač neběžel** — nasazení zbývá.
- **Proč zrovna hlídač, a ne odkaz na stránce:** v terénu je u robota jen mobil a při zatuhnutí je
  stránka právě to, co chybí. Důkaz si musí pořídit robot sám.
- **Nález, který našel až test:** jednotka má systemd výchozí `StartLimitBurst=5` /
  `StartLimitIntervalUSec=5min` — šestý start v tom okně skončí `start-limit-hit`, jednotka zůstane
  **`failed`** a `Restart=always` ji už **nevrátí**. Crash loop tedy robota v terénu odstaví
  natrvalo; dvě dnešní SIGSEGV při `Stop()` (16:44 a 17:09) říkají, že to není hypotéza.
  Viz [headless.md](headless.md).
- **Reprodukce od stolu: NEGATIVNÍ.** 32 kol volba mise → stop → restart (17 rychlých + 15 po 90 s,
  ~1,9 GB záznamu na kolo, obě D435 streamují) zásek nevyvolalo. Robot u toho stál pod drženým
  nouzovým zastavením — automat jde `AwaitingEStop` → `AwaitingEStopRelease` a `Depart()` se volá
  až při **uvolnění** stopu, takže se rozjet nemohl. První varianta měla vadu v sobě: kola po 5 s
  dala záznamy po **180 kB**, protože kamery naskočí až ~4 s po startu mise — netestovala tedy tu
  cestu, která selhala.
- **Rozpracováno / další krok:** nasadit hlídač (`deploy\nasad.ps1`) a nechat zásek chytit v běžném
  provozu. Nereprodukovaný zůstává rozdíl, který od stolu napodobit nejde: tehdy robot **jel**
  (mise odjela, 13 min jízdy, záznam 23,5 GB), kdežto v testu jen stál. Zvážit `StartLimitBurst=0`.
- **Odkazy:** `Src/ARBot.Runtime/HangWatchdog.cs`, `Src/ARBot.Runtime/Robot/ARBotRuntime.cs`,
  `Src/ARBot.Runtime.Tests/HangWatchdogTests.cs`, `ParamRegistry.HangWatch`,
  [headless.md](headless.md) (sekce „Hlídač zatuhnutí" a „Služba se po pěti restartech vzdá").

**Cíl A\* je ZÓNA, ne bod** („poloměr mrkve") — návrh autora po rozboru téhož dne.

- **Proč:** robot nedokázal dojet k prvnímu bodu trasy. Mrkev ležela v nedosažitelné oblasti,
  ačkoli **část cílové zóny dosažitelná byla** — a dojezdem do ní by se bod považoval za dosažený.
  Měřením (`ARBot.Analyze localplan` nad `records/test/20260914-170945.rec`, 14 827 plánů) to sedí:
  `Ok` jen **42,9 %**, `GoalBlocked` **24,2 %**, `GoalUnsafe` **19,0 %**; mrkev nedosažitelná
  (rozdíl > 0,30 m) v **52 %** plánů, p90 rozdílu **2,52 m**. Kde rozdíl vyskočil na 1,4–2,6 m, tam
  robot ujel **0,1–0,6 m za 10 s** místo 8–9 m — k prvnímu bodu jel 44 m **9,5 minuty**.
- **Co to dělalo:** cíl A\* byla jediná buňka (`ci == iG && cj == jG`). Když byla neprůjezdná,
  plán vedl na nejbližší bezpečnou buňku, stav `GoalBlocked` a `stopAtEnd` — robot tam **řízeně
  zastavil a čekal**, protože „další mrkev na tom nic nezmění". Globální vrstva přitom v zónách
  myslí už od 12. 9. (`GoalRadiusM`), jen se to do lokální nikdy nedostalo.
- **Hotovo:** test cíle je `Dist2Cells(...) ≤ R²` a A\* vrací **první vytaženou** buňku zóny, tedy
  **nejlevnější na dojetí podle svého kritéria (času)** — ne geometricky nejbližší (ta může ležet
  *za* překážkou, kvůli které je střed nedosažitelný). **Poloměr je vlastnost cíle**
  (`Plan(..., goalRadiusM)`, `ILocalGoalSink.SetGoal(...)`): průjezdní mrkev je bod
  (`carrotradius=`, výchozí 0), **při dojezdu** se použije dojezdový poloměr. Při `R = 0` se vše
  degeneruje přesně na dosavadní chování (drží to zvláštní test).
- **Tři pasti, které k tomu patří:** (a) **heuristika se musí měřit k okraji zóny** (`max(0, d − R)`),
  jinak je `h > 0` i na cílových buňkách a A\* vrátí dražší bod — *tiše horší dráha*, ne chyba;
  (b) zóna mrkve při dojezdu je menší než zóna dojezdu o rezervu `ArrivalZoneMarginM` (0,5 m,
  na pokyn autora) **a** o odstup mrkve od cíle, jinak by robot zastavil uvnitř zóny mrkve, ale
  vně zóny dojezdu a `Arrived` by nenastalo nikdy; (c) neprůjezdná **celá** zóna zůstává
  `GoalBlocked`, aby mrkev ve zdi nevypadala jako dojezd.
- **Ověřeno:** build (x64 i OrangePI), **12 nových testů** (10 × `LocalPlannerGoalZoneTests`,
  2 × `GlobalNavigatorTests`), sady **1480 / 125 / 105** zelené. ⚠️ **Na HW neběželo.**
- **Rozpracováno / další krok:** ⚠️ **není to lék na špatnou mapu** — `Blocked` buněk bylo v témže
  záznamu p50 27,7 % (max 51,0 %) při rozbitém kurzu, takže část „nedosažitelnosti" může být chyba
  gridu, kterou zóna **zakryje**. Ukazatelem je to p90 = 2,52 m: kdyby šlo jen o mrkev na kraji
  cesty, minulo by se to o decimetry. Podívat se na grid v těch okamžicích (`ARBot.Analyze grid`)
  a přeměřit `localplan` po nasazení. ⚠️ Pozor, **oba dnešní běhy selhaly jinak**: běh z 17:06
  skončil `NoRoute` (globální vrstva nenašla trasu po síti) — na to zóna nesahá.
- **Odkazy:** `LocalPathPlanner.cs`, `LocalPlannerConfig.cs`, `LocalNavigator.cs`,
  `ILocalGoalSink.cs`, `GlobalNavigator.cs`, `GlobalNavigatorConfig.cs`,
  `ParamRegistry.CarrotRadius`, [occupancy-and-local-planning.md](occupancy-and-local-planning.md)
  (sekce „Cílová zóna místo bodu").

**Dojezdové zóny jsou vidět i ve World pohledu** (pokyn autora).

- **Proč:** půdorys stránky náhledu je kreslil od 12. 9., ale v Avalonii vidět nebyly — ta logika
  seděla uvnitř `WebStatus`, tedy jen u webu.
- **Hotovo:** výběr zón vytažen do `ARBot.Common/Rendering/GoalZones.cs` (výstup v **LLA**, ať si
  převod udělá každý pohled sám: půdorys do lokální ENU, mapa do Mercatoru); `WebStatus` na něj
  přepojen, World pohled dostal vrstvu **Zóny** (`TrackMsg` / `MissionMsg`, jinak `GlobalNavMsg`)
  se zaškrtávátkem a tooltipem. Kopírovat logiku podruhé nešlo: nese dvě pravidla, která si na sebe
  už došlápla — kreslí se místo **přichycené** na síť a **zdroje se nemíchají**.
- **Dvě věci, které našlo až spuštění, ne čtení kódu:** (a) chybělo `zoneLayer.DataHasChanged()`,
  takže Mapsui vrstvu nepřekresloval; (b) **kružnice byla 3 pixely** — dojezdový poloměr 3 m při
  běžném zoomu 1,5 m/px, na podkladu neviditelný, a vypadalo to, jako by se zóny nekreslily vůbec.
  Diagnostika do souboru ukázala `zon=3 featur=3`, tedy že se kreslí správně a vada je jinde.
  Léčba: ke kružnici **značka ve středu** jako `SymbolStyle` (velká v pixelech bez ohledu na zoom) —
  tutéž past řeší půdorys prahem `MinZoneRadiusPx`.
- **Ověřeno:** build, **8 testů** `GoalZonesTests` + beze změny prošly dosavadní testy `WebStatus`
  (to je ta pojistka, že extrakce nic neposunula); sady **1488 / 125**. A hlavně **v běžící
  aplikaci** — simulace `mission=track` nad `OSM/Hviezdoslavova.osm`, snímek
  [world-view-zony-20260914.png](media/world-view-zony-20260914.png).
- **Odkazy:** `Src/ARBot.Common/Rendering/GoalZones.cs`, `Src/ARBot.Runtime/Web/WebStatus.cs`,
  `Src/ARBot/ViewModels/WorldViewDocument.cs`, `Src/ARBot/Views/WorldViewDocumentView.axaml`,
  [world-view.md](world-view.md) (sekce „Zóny, které mají být dosaženy").

**Ve View se ztrácela mapa ze záznamu — a vypadalo to jako tři vady.** Nahlásil autor při
přehrávání `20260914-170945.rec`.

- **Příznaky:** (1) nezobrazila se mapa ze záznamu, (2) naplánovaná trasa se pohybovala, ačkoli
  je to cesta po mapě, (3) červená značka globálního cíle neseděla na zónu track pointu 1.
- **Příčina je jedna.** `MapMsg` se publikuje **jednou při startu běhu**, takže je v záznamu
  jediná (ověřeno `ARBot.Analyze types`: `Map 1`), a `MessageSource.Connect` historii nepřehrává.
  `OpenRecord` přitom otevírá Replay, Obrázky a Robot-centric, **ale ne World** — kdo si ho otevřel
  ručně, byl už za tou jedinou zprávou. Bez mapy spadne `BuildGeoReference()` na nouzový počátek
  dopočtený z GPS fixu, a **ten se posouvá s každým fixem**, takže všechno kreslené v lokálním ENU
  plave. Přesně to slibuje komentář u toho fallbacku; jen to nikdo nespojil s příznakem.
- **Proč to bylo vidět až teď:** vrstva Zóny (přidaná týž den) se kreslí ze **zeměpisných**
  souřadnic, takže jako jediná v tom pohledu neplave — a rozestup zóny od značky cíle je přímo ta
  chyba počátku. Nová vrstva vadu nezpůsobila, **zviditelnila** ji.
- **Hotovo:** `ARBotRuntime.MapMessage` se plní i ve View (odchyt z přehrávaného streamu ve
  `WireView`). Ta vlastnost pro tohle vznikla a má to v komentáři — *„pohled otevřený až za běhu by
  ji jinak neuviděl"* — jenže se plnila jen v Run, takže ve View ta záruka tiše neplatila; World
  pohled si ji přitom už dřív vyzvedával. Navíc pohled **říká nahlas**, když jede na nouzovém
  počátku: `⚠ BEZ MAPY: počátek z GPS, lokální vrstvy plavou`.
- **Ověřeno:** build (x64 i OrangePI), sady 1488 / 125. ⚠️ **Scénář sám neověřen** — otevřít záznam
  a k němu World pohled je klikání, které odsud nezautomatizuju. Test by musel zakládat singleton
  runtime, což jiný test výslovně zakazuje (`HasCurrent is False`).
- **Kontrola diagnózy bez přestavby:** ve staré verzi stačilo **seeknout** (`SeekTo` rekonstruuje
  poslední zprávu na klíč, tedy i mapu) a všechno se srovnalo; krokování `Krok` ne, to stav
  nerekonstruuje.
- **Odkazy:** `Src/ARBot.Runtime/Robot/ARBotRuntime.cs` (`MapCapture`, `WireView`),
  `Src/ARBot/ViewModels/WorldViewDocument.cs` (`BuildInfo`),
  [world-view.md](world-view.md) (sekce „Ve View: mapa je v záznamu JEN JEDNOU").

**Ověřeno na robotu: odpojení T265 výpadky D435 nespravilo — a hypotéza `CLEAR_HALT` padla.**
Na dotaz autora, jestli se to odpojením zlepšilo. Žádná změna kódu, jen měření na zařízení.

- **Zadání bylo dávno v plánu** ([hardware.md](hardware.md), krok 2 „běh bez T265"). T265 je
  od 13. 9. večer fyzicky pryč (na sběrnici ani stopa), takže srovnání jde udělat přes hranici
  dvou dnů na témž runtime a týchž dvou D435. Vše na stojícím robotu bez mise; normalizováno
  na **dobu běhu služby**, ne na hodiny na hodinách.
- ❌ **`CLEAR_HALT` se nezměnil: 7,39/min s T265 → 7,10 a 7,85/min bez ní.** Čekalo se 72× dolů.
  Přepočteno na referenční okno 375 s to dá **~44** proti referenční **1** — ta dvojice čísel
  tedy nepochází z naší zátěže a neporovnává se s ní.
- ⚠️ **A hlavně: `CLEAR_HALT` u nás vůbec není podpis poruchy.** Teče **plynule 3–15 za minutu
  v každé minutě** obou kamer, kdežto zamrznutí streamu přijde jednou za ~17 minut — událost
  ~120× častější než porucha o poruše nic neříká. Jako měřidlo je **mrtvý**. Sedí k tomu, že
  zbylá trojice z #9191 (`EP not empty`, `refuse reset`, `enqueue URB`) má za 2,9 h běhu **nula**
  výskytů. **Poučení: než se podle čísla začne rozhodovat, změř ho i ve zdravém stavu** — tohle
  se rok vedlo jako nejsilnější stopa, aniž kdo ověřil jeho klidovou hodnotu.
- ❌ **Zamrzání streamu se nezměnilo:** 3,4/hod s T265 (19×) proti 3,6–4,2/hod bez ní (13×).
  Přesně ta porucha, kvůli které se T265 podezřívala, tedy trvá dál.
- ⚠️ **Tvrdé záseky klesly 2,3 → 1,4/hod, ale není to důkaz o USB:** 13. 9. si o zotavení říkala
  35× **sama T265** a každé strhlo kontextem i obě zdravé D435 — ubylo tedy nejspíš vynucených
  teardownů, ne rušení na sběrnici. Kód zotavení se navíc ten den několikrát měnil.
- ✅ **Co se naopak potvrdilo, je PORT.** Všechny 4 dnešní záseky jsou `Right`, a ta sedí na
  **`2-1.3`** — tedy na portu, kde bylo 13. 9. po prohození kamer 8 záseků z 8. **Bilance 12 z 12
  na `2-1.3`.** Přiřazení portu ke kameře je změřené: během 3,5minutového výpadku `Left` chodil
  `CLEAR_HALT` jen z `2-1.3` (kontrolní okno s oběma streamy 15 : 15).
- ⚠️ **Nález mimo zadání: runtime pořád hledá odpojenou T265 ~1×/s** a na každý pokus zapíše
  `QueryDevices selhalo: failed to set power state` — **7 829 řádků za 168 minut**. Zotavení to
  naštěstí nespouští (`everConnected` je false), ale dotaz jde přes **sdílený zámek**
  `RealSenseShared.Query`, tedy si každou sekundu sahá do cesty s oběma D435. Do journalu to
  zároveň zahltí všechno ostatní.
- ⚠️ **Druhý nález mimo zadání: SIGSEGV při `Stop()` je častý.** V reprodukčním testu (32 kol
  volba mise → stop → restart) **12 pádů**, a v 21:36–21:39 se `restart counter` dostal na **4**
  při systemd limitu **5** — tedy o jeden krok od `start-limit-hit`, po kterém `Restart=always`
  službu už nevrátí (viz [headless.md](headless.md)).
- **Rozpracováno / další krok:** už ne T265 ani backend/verze SDK, ale **fyzická větev `2-1.3`**
  (kabel, port mimo hub, jiná větev hubu). Vedle toho zvážit `StartLimitBurst=0` a nezakládat
  T265, když není na sběrnici.
- ▶️ **Večer autor robota vypnul a kameru z `2-1.3` přepnul na volný port téhož hubu** — tedy
  přesně ten další krok. Vyhodnotí se 15. 9. ⚠️ **Testuje to větev hubu, ne hub ani řadič**:
  když zásek zůstane, je podezřelý celý hub `2-1` (nebo řadič `xhci-hcd.7.auto`, tedy OTG
  `fc000000` přepnuté na host), ne jeden port.
- **Připraveno pro zítřek, aby se nedohledávalo znovu** ([hardware.md](hardware.md)):
  (a) **párování kamera ↔ USB sériové číslo** — v `/sys/…/serial` je jiné číslo než v logu
  (`Left 740112071040` = `828313020627`, `Right 740112071021` = `828313020236`), takže po
  přesazení jde port určit jedním příkazem místo oklikou přes výpadek pipeline;
  (b) **prahy, kdy „zlepšilo se to" něco znamená** — při výchozích 1,4 záseku/hod je nula za
  hodinu **bezcenná** (vyjde i beze změny ve čtvrtině případů), za 3 h už signál (p ≈ 1,5 %).
  Měřit **čistý běh služby**, ne hodiny na hodinách.
- **Odkazy:** [hardware.md](hardware.md) (sekce o `CLEAR_HALT` a test u robota),
  [decisions.md](decisions.md) 13. 9. 2026 (rozhodnutí o odpojení).

**Web arbot.cz na GitHub Pages: vzorce doplněné, přenos kompletní.**

- **Autor dodal zdrojový LaTeX** vzorců, které se ze Sites přečíst nedaly (byly v cizím rámečku
  a vodorovně oříznuté). Doplněno: podvozek **(9)–(13)** včetně dvou legend, detekce kraje
  **(4), (5)**. Obě stránky jsou tím přenesené celé; poznámky „chybí vzorec" jsou pryč.
- **Celá matematika je teď v jednom stylu** — `$$\begin{align}…\end{align}$$` s `\tag{n}`,
  tedy **čísluje MathJax podle značek**, ne CSS. Čísla proto sedí na původní web a zdroj
  v souboru zůstává čitelný LaTeX, který jde opravit textovým editorem.
- ⚠️ **Dvě pasti, obě zaznamenané v `docs/README.md`, protože obě kously:**
  (a) v konfiguraci MathJaxu musí být `inlineMath:[['\(','\)']]` se **dvěma** lomítky —
  s jedním JavaScript escape sekvenci spolkne, delimiterem se stane `(` a **vzorce v textu se
  vypíšou jako zdroj, zatímco blokové se sázejí**, což vypadá jako chyba v obsahu, ne v konfiguraci;
  (b) zalomení řádku uvnitř `align` je `\` a při generování přes skript se snadno ztratí jedno
  lomítko — řádky se pak slijí a `\tag` se rozhodí. Obojí chytne kontrola
  `document.querySelectorAll('mjx-merror').length` v prohlížeči.
- **Ověřeno v prohlížeči:** 24 vysázených výrazů na stránce o podvozku a 8 na detekci kraje,
  **0 chyb MathJaxu**. Široké vzorce ((9) a (13)) se posouvají uvnitř svého bloku, stránka
  se vodorovně neroluje.
- ⚠️ **Druhá věc, kterou našel autor, ne já: na stránce *Verze* byly čtyři KARUSELY** a v přenosu
  chyběly celé (30 fotek). Proč se přehlédly: v DOM je `<img>` jen šest, karuselové snímky jsou
  `background-image` na **skrytých divech** (0 × 0), takže je nenajde ani dotaz na `img`, ani
  doscrollování kvůli lazy-loadu. Najde je teprve průchod všech elementů přes
  `getComputedStyle(el).backgroundImage`. *(Poučení: u Sites nestačí hledat `img` — obrázek tam
  bývá pozadí.)*
- ⚠️ **Velikost jde vzít jen tu, kterou Sites vygenerovalo**: URL je podepsaná i s parametrem,
  takže `=w1600` nebo `=w1280` vrátí HTML chybovou stránku, kdežto `=w16383` z původního `srcset`
  projde. Originály jsou 2048 × 1536.
- **Na webu jsou z nich vodorovné pásy** (`<figure class="strip">`) — žádný JavaScript, jen
  `overflow-x:auto` a `scroll-snap`; klik otevře plnou velikost. Náhledy (výška 460 px, JPEG q82,
  Pillow) srazily 10,9 MB na **1,4 MB**; plné soubory se stahují až po kliknutí.
- ⚠️ **Náhledy musí mít v HTML `width`/`height`** — bez nich `loading="lazy"` obrázky do načtení
  nezaberou místo a pás se složí: naměřeno `scrollWidth` 615 px místo 1124, tedy tři čtvrtiny
  fotek mimo. Po doplnění rozměrů drží všechny čtyři pásy šířku ještě před načtením.
- **Vrátil se i odstavec „A jak to celé vypadá?"** — minule jsem ho vypustil právě proto, že za ním
  žádný obrázek nebyl; byl to uvozující text k prvnímu karuselu.
- ⚠️ **Na fotkách ze soutěže jsou lidé, včetně dítěte.** Jsou to autorovy vlastní snímky z jeho
  vlastního veřejného webu, takže se přenesly beze změny — ale při přechodu na novou doménu
  stojí za vědomé rozhodnutí, jestli tam mají být.
- **Sjednocena šířka obsahu na 1040 px** (pokyn autora: text byl v užším sloupci než obrázky a pásy,
  sjednotit na tu širší variantu). Mřížka v `site.css` má teď jedinou dráhu, `.wide` míří do téže
  a `.full` zůstává výjimkou pro hlavičku a patičku. Ověřeno měřením přes `getBoundingClientRect`
  na všech typech bloků (nadpis, odstavec, seznam, obrázek, pás, tabulka, karty, schéma,
  hero, patička): všechny **173–1213 px**, stránka se vodorovně neroluje.
- ⚠️ **Cena je délka řádku: ~104 znaků** proti typograficky pohodlným 55–65. Kompenzováno o stupeň
  větším písmem (19 → 20 px) a prokladem 1,62 → 1,68; regulátory (šířka, velikost písma) jsou
  popsané v `docs/README.md`, kdyby to bylo na čtení moc.
- ✅ **Vedlejší zisk: vzorce (9) a (13) se přestaly rolovat** — v užším sloupci přetékaly a musely
  se posouvat do stran, teď se všech pět bloků vejde.
- **Obrázky menší než sloupec se nenatahují přes 2× nativního rozlišení** (jinak změknou); strop je
  u obrázku jako `style="max-width:…"`. Zvláštní případ je snímek telefonu (600 × 1120) — přes celý
  sloupec by byl 1,9 m vysoký, drží tedy nativních 600 px. Tabulka stropů je v `docs/README.md`.
- **Web je natrvalo TMAVÝ na všech stránkách** (pokyn autora — chtěl černý podklad, jaký měla
  stránka *Jak to funguje*). Ze `site.css` zmizel `@media (prefers-color-scheme)` i `[data-theme]`,
  paleta je v jediném `:root` a `color-scheme:dark` přepne i posuvníky. Ověřeno s **emulací
  světlého systému**: pozadí zůstane `rgb(14,18,16)`, text `rgb(230,234,228)`.
- **Čtyři obrázky se kvůli tomu musely překreslit**, originály zůstávají v repu:
  - tři čárové kresby k podvozku — převod do HSL a **obrácení jen světlosti** (odstín a sytost
    zůstávají; prosté invertování RGB by převrátilo i barvy a světle modré tělo robota by zhnědlo).
    Skript: `docs/nastroje/prekresli-na-tmave.py`.
  - ⚠️ **První verze toho převodu byla vadná a našel to autor: „šikmé čáry mají špatný
    antialiasing“.** Příčina: pozadí jsem na barvu stránky přemapoval **prahem** (`<6`), což useklo
    přechodové pixely — u `podvozek-schema` zbylo z **16 865 pixelů měkkého okraje jen 256** (98 %
    pryč) a část pixelů vyšla tmavší než pozadí, takže kolem čar seděl ještě tmavý lem. Léčba je
    **spojité mapování světlosti** na rozsah `--ground` … `--ink`, bez jakéhokoli prahu; po opravě
    je přechodových pixelů 16 883, tedy **100 % původních**, a nejtmavší pixel sedí na pozadí.
    *(Poučení: u přebarvování obrázků je měřítkem počet přechodových pixelů, ne to, že pozadí
    „sedí“.)* Kontrola je popsaná v `docs/README.md`.
  - animovaný GIF s modelem robota **nešel invertovat** (žlutý robot by zmodral), takže se jen
    přepsala paleta: krémové pozadí `(255,255,229)` na barvu stránky, robot beze změny.
- ⚠️ **Tři pasti u toho GIFu:** (a) `int16` v numpy **přeteče** při počítání vzdálenosti barev
  (255² = 65 025) a výběr položek palety tiše vyjde jako NaN; (b) **nestačí globální paleta** —
  soubor má **72 lokálních palet**, jednu na snímek, takže po opravě jen globální byl první snímek
  správně a zbytek krémový; (c) **PIL vykreslí i nedotčený originál jako barevnou změť**, protože
  neskládá dílčí snímky — vypadá to jako by převod rozbil obrázek, a přitom je vadný jen ten náhled.
  Rozhodčí je prohlížeč a invariant „v celém souboru nezbyla jediná krémová položka“ (0 z 12 288).
  Paleta se proto přepisuje **přímo v bajtech souboru**; přeuložení přes PIL nafouklo 1,28 → 2,46 MB.
- **Obrázky užší než sloupec se vystředí** (další pokyn autora). ⚠️ **Strop `max-width` musí být
  na `<img>`, ne na `<figure>`:** s `margin:auto` na rámu se z něj stane shrink-to-fit blok a
  obrázek se scvrkne na vlastní šířku místo na strop (naměřeno 193 px místo 420).
- ✅ **A při tom se našla obecnější vada: `<img>` na webu neměly `width`/`height`.** Bez nich
  `loading="lazy"` obrázek do načtení nezabere místo — u pásů se to projevilo už dřív, tady se
  scvrkávaly i běžné rámy. Doplněno **všem 22 obrázkům** ze skutečných rozměrů souborů; layout je
  teď správný ještě před načtením a stránka nepodskakuje.
- ⚠️ **Přebarvování rastrů se ukázalo jako slepá ulička a autor to zastavil**: „furt to nevypadá
  dobře“. Tři schémata na stránce o podvozku jsou teď **ručně psané inline SVG** (stejná technika
  jako schémata na *Jak to funguje*) — barvy berou z palety, jsou ostrá v každém zvětšení a opraví
  se textovým editorem. Světlé originály ze Sites zůstávají jako předloha, `-dark` varianty
  a skript na přebarvování jsou smazané; přebarvuje se už jen animovaný GIF, kde kresba nepomůže.
  Robot má ve všech schématech **tutéž značku** (čtverec + dvě čáry jako kola, kolmé na směr jízdy)
  — na pokyn autora, ve druhém schématu kola nejdřív chyběla.
- ⚠️ **Druhé schéma bylo geometricky nesmyslné a autor to zachytil dvakrát**: oblouk měl
  představovat **otočení o 90°** a robot v kroku *k* měl mířit **nahoru**, ne doprava. Já měl
  všechny čtyři roboty natočené stejně, takže oblouk vycházel z *k* kolmo na jeho vlastní směr
  jízdy — tedy pohyb, který diferenciální podvozek neumí. Předloha to přitom ukazuje správně:
  robot *k* má kola po **stranách** (míří nahoru), zbylé tři nad a pod (míří doprava).
  Přepsáno s **počítanou** geometrií: `r = d/(π/2)`, takže délka oblouku přesně odpovídá ujeté
  vzdálenosti `d` (kontrola v generátoru vyšla 268,0 proti zadaným 268), *a* leží `d` nad *k*,
  *c* `d` vpravo a *b* v `(r, −r)`. *(Poučení: u schématu pohybu se dá orientace robotu odvodit
  z toho, kam vychází dráha — tečna k dráze JE směr jízdy.)*
  *(Poučení: u čárové kresby je levnější ji překreslit než převádět, a vyjde to líp.)*
- ⚠️ **V prvním schématu jsem otočil robota na špatnou stranu a našel to autor.** Robot v kroku
  *k+1* se točil **proti** směru hodinových ručiček, ačkoli jede doprava nahoru — tedy zatáčí
  doprava. Ověřeno měřením přímo v původním obrázku (`podvozek-schema.png`): nejvyšší roh čtverce
  leží **vlevo** od jeho středu a sklon levé hrany dá **23° po směru** hodinových ručiček; obě
  zkoušky souhlasí a souhlasí i s fyzikou. Opraveno na `rotate(22)`, oblouk \(\omega\) i jeho
  popisek přesunuty na druhou stranu. *(Poučení: u překreslovaného schématu se smysl otáčení dá
  z předlohy ZMĚŘIT, není to věc dojmu — a ověřit se má i tím, že kresba dává fyzikálně smysl.)*
- ✅ **Sečna vs. tečna je teď nakreslená POCTIVĚ.** Obrázek tvrdí, že mají skoro stejný sklon, tak
  se ω volilo tak, aby to platilo i v nakreslené geometrii: rozdíl je **1,5 %** a to číslo je
  v schématu napsané. První pokus měl ω větší, rozdíl 6,5 %, a čáry se viditelně rozbíhaly —
  obrázek by mluvil proti vlastnímu popisku.
- ✅ **Na stránku o podvozku přibyl závěr, který v původním odvození chyběl: „Směr je přesný,
  chybuje jen délka.“** Autor si při kontrole obrázku všiml, že činitel `sin(ω/2)/(ω/2)` vychází
  jak u rozdílu sklonů sečny a tečny, tak u chyby délky ve vztahu (13), a ptal se, jestli je to
  totéž. Je — a vysvětluje to **jeden integrál**, dopsaný jako nový vztah **(14)**: průměr
  jednotkového vektoru směru přes lineárně se otáčející úhel je
  `sinc(ω/2)·(cos(α+ω/2), sin(α+ω/2))`.
  - jeho **směr** je **přesně** α+ω/2 (ověřeno numericky na šest míst) — odtud „výpočet negeneruje
    úhlovou chybu“ ve větách (10)–(12);
  - jeho **velikost** je `sinc(ω/2)`, tedy o kolik je tětiva kratší než oblouk → vztah (13).
  Obrázek se sečnou a tečnou a vztah (13) proto **nepopisují dvě chyby, ale tutéž**, jednou čtenou
  přes složku vektoru a jednou přes jeho velikost. Jediná aproximace v (11) a (12) je, že se místo
  délky tětivy dosadí délka oblouku `T_s·v_k`.
- ⚠️ **Past v pojmech: ten činitel je poměr SKLONŮ, ne úhel mezi přímkami.** Poměr sklonů je
  `sinc(ω/2)` přesně a **nezávisle na α** (ověřeno pro α = 0/20/40/60° na devět desetinných míst);
  úhel je `arctan(m) − arctan(m·sinc)` pro `m = cos(α+ω/2)`, takže na α závisí, pro malá ω je
  zhruba `m/(1+m²)·ω²/24`, nejvýš `ω²/48` — a za vrcholem dokonce mění znaménko. Pro ω = 8° je
  nejvýš 0,023°. Na stránce je to jako orámovaná poznámka pod (14).
- **Třetí schéma dotaženo podle připomínek autora** (sečna vs. tečna): popisek osy *x* pod osu,
  svislice od bodů k ose **plnou** čarou, body α a α+ω dál od sebe a celé okno **posunuté doprava**
  — tím se sklon zmenšil ze 46,6° na 29,0° a **kolmá** vzdálenost obou přímek vzrostla ze 7,3
  na **10,8 px**, tedy o polovinu. Texty u přímek nahradila **značka rovnoběžnosti**: dvě svislé
  čárky na každé přímce, na sečně posunuté podél ní doprava, aby bylo vidět, která dvojice patří
  ke které přímce.
- ⚠️ **Přímky jsou nakreslené PŘESNĚ rovnoběžně, ačkoli matematicky nejsou.** Sečna a tečna se liší
  o činitel sin(ω/2)/(ω/2), při nakresleném ω tedy o 3,3 %. Druhá přímka se proto kreslí **sklonem
  sečny skrz bod křivky v α+ω/2** — je tak rovnoběžná z konstrukce, dotýká se křivky v označeném
  bodě, a od skutečné tečny se odchýlí o **0,57 px na 30 px délky**, což je pod rozlišením kresby.
  Popisek ten činitel přiznává, takže obrázek nelže ani ve zjednodušení.
- ⚠️ **Past, která zmršila popisky: `\alpha` v needitovaném Pythonu.** Generátor psal popisky do
  běžného `u'''...'''`, takže `\a` Python spolkl jako řídicí znak BEL a do stránky šlo `\(lpha\)`
  — MathJax hlásil „Math input error“. `\omega` přežilo jen náhodou (`\o` řídicí znak není), takže
  to vypadalo, že je chyba jen u alfy. **Používej `r'''...'''`**; kontrola je
  `document.querySelectorAll('mjx-merror').length` (po opravě 0 z 28 výrazů).
- ⚠️ **GitHub Pages pořád nejsou zapnuté** a `CNAME` schválně nevzniklo — postup je
  v `docs/README.md`. Do přepnutí domény **nerušit publikaci Google Sites**.

## 2026-09-13

**Řídicí smyčka umí DRŽENÉ ZASTAVENÍ (`StopHold`)** — návrh autora, fáze 1 hotová.

- **Proč:** robota šlo dosud zastavit jedině `Regulator = null`, jenže ta vlastnost nese „kam jet"
  i „smím jet" najednou a vyhrává ten, kdo psal poslední. Jakmile bude chtít robota dočasně
  podržet někdo jiný než mise (restart kamer po zaseknutí, servisní okno, recovery manévr), začne
  se o ni přetahovat. `StopHold` to rozděluje a je **počítaný** — robot stojí, dokud drží kdokoli.
- **Hotovo:** `IDriveHold` / `StopHold` / `DriveHoldRegistry` v `ARBot.Common/Runtime`, napojení
  v `ControlLoop`, `DriveCommandMsg` **verze 3** (`Held`). Brzdí se **rampou** `−MaxDecceleration·dt`
  jako u zastaralé dráhy, ne tvrdou nulou; nouzové zastavení zůstalo vedle a nedotčené.
- **Čtyři rozhodnutí, která stojí za zapsání** (detail v [plan-drive-hold.md](plan-drive-hold.md)):
  důvod je **povinný** a jde do logu i do zprávy (jinak „robot stojí a nikdo neví proč");
  **žádný finalizér** (uvolnění jen vědomé — kdyby token pouštěl GC, robot by se rozjel proto, že
  někomu vypadla reference); **neznámý stav motorů není stání**; mise se **nemigrují**, protože
  `Regulator = null` na konci mise znamená „už nikam nejedu", ne „chvíli počkej".
- ⚠️ **Test mě chytil při chybném odhadu, ne kód:** dobrzdění z 1,2 m/s při `MaxDecceleration`
  0,5 m/s² trvá **2,4 s = 120 taktů**, a já testu dal 30 — vypadalo to jako vada rampy, byla to
  aritmetika v testu.
- **Testy:** 15 nových (dva zdroje a pořadí uvolnění, idempotentní `Dispose`, stání bez motorů,
  rampa místo skoku, příznak ve zprávě, serializace v3, odzbrojení i opětovné ozbrojení detektoru
  záseku, držení v JSONu stránky i s pádem zdroje, tlačítko zotavení a jeho endpoint). Celkem
  `ARBot.Common.Tests` **1468**, `ARBot.Runtime.Tests` **115**, buildy `ARBot` (x64)
  i `ARBot.Headless` (OrangePI) čisté.
- **Fáze 2 hotová týž den:** detektor záseku v `GlobalNavigator` se odzbrojí i pod **drženým**
  stopem (`OnDriveCommand(emergencyStop, held)`; pole se přejmenovalo na `legitimniStani`, protože
  obojí znamená totéž — „robot stojí právem"). Bez toho by plánované zastavení po 10 s vypadalo
  jako zásek a robot by začal **zavírat hranu** kvůli tomu, že čekal na opravu kamery. Druhý test
  hlídá i opak: **po uvolnění se detektor zase ozbrojí**, jinak by jedno zastavení odzbrojilo
  zásek nadobro.
- **Stránka náhledu** má řádek **„zastaveno: …"** s důvody. Čte se ze **živé** smyčky
  (`WebStatus.HoldReasonsSource` jako šev kvůli testům), protože v `DriveCommandMsg` je jen
  příznak — texty by se ve zprávě opakovaly 10× za sekundu. Zdroj je v `try`: diagnostika nesmí
  shodit náhled (precedens z 6. 9.), a test to ověřuje vyhazující lambdou.
- ✅ **Fáze 3 hotová a POPRVÉ OVĚŘENÁ NA ROBOTU** (autor zapnul robota): `CameraRecoverySupervisor`
  po 15 selhaných dotazech vezme hold, počká na stání a recykluje sdílený RealSense `Context`.
  Ruční spuštění je tlačítkem **Zotavit kamery** (`POST /camerarecover`) — bez něj by se hypotéza
  dala ověřit jedině čekáním, až porucha přijde sama.
  Průběh na robotu (16:12): žádost → hold → „robot stojí" → obě D435 uvolnily handle za 2 s →
  kontext vyměněn → hold uvolněn → **obě kamery zpátky za 10 s**. Proces nespadl.
- ⚠️⚠️ **První verze na zařízení ZATUHLA a byla to moje chyba v návrhu.** Bourala pipeline přímo
  z vlákna supervizora; vlákno kamery přitom sedělo v `TryWaitForFrames` a souběžný
  `pipeline.Stop()` se **nevrátil**. `RecoverCameras` nedoběhla → **neuvolnil se `StopHold`** →
  robot stál, dokud jsem nerestartoval službu. Pipeline librealsense není bezpečná pro souběžný
  `Stop` a `Wait`. Léčba: `IRecoverableCamera` je teď **žádost a potvrzení**, kamera si pipeline
  zbourá sama ve své smyčce a zaparkuje se; supervizor čeká na potvrzení od všech (5 s), a když
  se nedočká, **kontextem nehne** — nativní pád je horší než mrtvá kamera.
- ✅ **Dvě věci na tom selhání jsou dobrá zpráva.** Chování bylo **bezpečné** (robot stál) a
  **vysvětlené** — stránka u toho psala „zastaveno: zotavení kamer", takže bylo hned vidět proč;
  přesně kvůli tomu je důvod u holdu povinný. A hlavně: v tom pokusu se **zdravá kamera po
  teardownu okamžitě zasekla** do známého „failed to set power state", kdežto s recyklací kontextu
  se obě vrátily za 10 s. Je to nepřímé, ale zatím nejsilnější doklad, že recyklace tu poruchu léčí.
- ✅✅ **A PAK TO PŘIŠLO SAMO — zotavení funguje na skutečné poruše.** V 16:49:55 zamrzla barva
  levé kamery, teardown, 15× `failed to set power state` (týž zásek, který dřív trval 343 s
  a 22 min), v 16:50:14 supervizor vzal hold, v 16:50:16 vyměnil kontext a **v 16:50:24 byly obě
  kamery zpátky**. Od zamrznutí do obnovy **29 s**; hold držel 2 s. Tím je hypotéza z 12. 9.
  („zaseknutý je náš proces, pomůže jen obdoba restartu služby") **změřená, ne odvozená**.
- ✅ **Zotavení vyšlo 5× z 5** (16:50, 17:05, 17:06, 17:15, 17:51), pokaždé za 28–29 s. Za 95 minut
  sledování 9 zamrznutí streamu.
- ⚠️ **Rozpad podle kamer je ale nápadný: levá 5 zamrznutí = 5 zaseknutí, pravá 4 zamrznutí = 4×
  samovolné zotavení za 2–4 s.** Na vzorku devíti už to není náhoda k odmávnutí (p ≈ 0,008) a ukazuje
  to na něco **fyzického** — port, kabel, větev hubu. Další krok: **prohodit kamery mezi porty**
  a vidět, jestli se porucha stěhuje s portem, nebo s kamerou.
- ⚠️ **Supervizor je obvaz, ne léčba příčiny.** Levá kamera v 17:05:35 naběhla po zotavení a **za
  13 s zamrzla znovu** → další zaseknutí → další zotavení. Za jízdy by to znamenalo zastavení
  na ~28 s každých pár minut. Pořád nesrovnatelně lepší než mrtvá kamera do konce běhu, ale
  vyřešené to není.
- ⚠️ **Robot u toho STÁL** (bez mise), takže hold neměl co brzdit —
  koordinace s bržděním je pořád jen z testů. A **mechanismus zásek to nevysvětluje, jen léčí**:
  proč teardown vede k zaseknutí jen asi ve 4 % případů (3 zaseknutí na 82 zamrznutí streamu),
  se neví.
- ⚠️ **Padl tím i můj vlastní návrh vstřikovat poruchu uměle** — autor se zeptal, jestli je umělá
  porucha prokazatelně totéž co skutečná, a při rozboru vyšlo najevo, že **není**: ta z 16:08
  běžela ve světě, kde uvnitř librealsense visel deadlock, a zasekla se napoprvé, kdežto skutečná
  se zasekne ve 4 % teardownů. Dobře, že se to neudělalo — měřilo by se něco jiného.
- **Autor večer prohodil kamery mezi USB porty** (ověřeno na sériových číslech). Hned nato se
  zasekla **„Right"**, tedy ta, která je teď na portu po zaseknuté — **porucha zůstala u portu,
  ne u kamery**. Po druhé epizodě (19:10, zase „Right") je bilance **8 tvrdých záseků z 8 na portu
  `2-1.3`**, ať na něm visí kterákoli kamera — podezřelý je tedy port/kabel/větev hubu, ne kamera.
  ⚠️ Pět z těch osmi je ale z doby, kdy se detekovala jen podoba A, takže poměr může být nadsazený.
  Zotavení zabralo ve všech třech epizodách po prohození (obnova 29–36 s) a brzda proti opakování
  se správně NEspustila — předchozí zotavení drželo 39 min, tedy úspěch.
- ⚠️ **T265 se při tom rozbila jinak a software ji nespraví:** připojí se, ale **nedává pózu**,
  vlastní hardware reset selže na `failed to set power state` a **nepomůže ani restart služby**.
  Je to dokumentovaný stav po zpackaném bootu — **chce to fyzicky odpojit a zapojit kameru**.
- **Hotovo:** T265 zapojena do zotavení (`IRecoverableCamera`), takže se před výměnou kontextu
  uvolní. Bez toho jí zůstaly zaseknuté handle a zotavení jí nepomohlo — ověřeno na robotu.
- ⚠️⚠️ **A hned z toho vznikla regrese, kterou jsem musel opravit.** Protože poruchu T265 recyklace
  **nelecí**, hlásila si o zotavení dokola a supervizor kvůli jedné vadné kameře **bral každých
  60 s dolů i obě zdravé D435** a pokaždé zastavil robota. Léčba: **odstup se po neúspěchu
  zdvojnásobuje** (60 s → 2 → 4 … max 15 min) plus hláška, co s tím. Ověřeno na robotu
  (*„predchozi zotaveni NEPOMOHLO (1x po sobe) - dalsi odstup 2 min"*).
  **Obecné poučení: lék, který oslepí všechny kamery naraz, se nesmí opakovat donekonečna** —
  a pojistka „aspoň 60 s", napsaná přesně proti tomuhle, na to nestačila.
- ⚠️⚠️ **A našla se DRUHÁ PODOBA téhož záseku, kterou zotavení nikdy nespustilo.** Levá kamera
  po zamrznutí zmlkla, ale v logu **nebyl ani jeden selhaný dotaz** — dotaz totiž projde a kameru
  jen *nenajde* (`uvcvideo` si ji vzal zpět, ověřeno přes `/sys/…/driver`). `RecoveryNeeded`
  přitom počítalo jen *selhané* dotazy, takže kamera zůstala mrtvá a **nebylo to nikde vidět**.
  Opraveno: počítá se **každý neúspěšný pokus o připojení**, a skutečně odpojený kabel od toho
  odliší `everConnected` (kamera, která nikdy nenaběhla, zotavení nespouští).
  **Poučení: „v logu nic" není totéž co „nic se neděje".**
- ✅ **T265 fyzicky přepojena (19:04) a je zdravá:** na sběrnici jako `8087:0b37` (tedy
  nabootovaná, ne Movidius), stáří zpráv 0,01 s a **žádné `5 s bez pozy`** — hlídka by při
  chybějící póze sepnula do 5 s, takže kamera dává i pózu, ne jen gyro. Potvrzuje to diagnózu:
  ten stav se softwarem spravit nedal, replug ano.
- ⚠️ **T265 se po replugu za 1,5 h zasekla znovu** a zotavení jí nepomáhá — takže i s backoffem
  by kvůli ní šly každých 15 min dolů i obě zdravé D435. Doplněno: po **třech marných zotaveních
  se to u dané kamery VZDÁ** (per kamera, samo se to zruší, až se chytne), robot jede dál bez ní
  a do logu jde pokyn k fyzickému přepojení. **Hláška nově jmenuje kameru**, která si o zotavení
  říká — do té doby v ní bylo natvrdo „typicky T265", tedy hádání zabudované do diagnostiky.
- ⚠️⚠️ **Brzda proti nekonečnému opakování mě stála TŘI pokusy a první dva jsem prohlásil za
  funkční po jediném pozorování.** (a) „další žádost do 3 minut" — **backoff si ten odstup sám
  natáhl** nad práh, takže se počítadlo pokaždé vynulovalo: 24 zotavení za hodinu, vzdání nikdy.
  (b) „chytla se mezitím aspoň na chvíli" — T265 se po každém zotavení na ~7 s **skutečně
  připojí** a teprve pak zjistí, že nedává pózu, takže zase reset. ✅ (c) Teď se neměří
  „pomohlo/nepomohlo", ale **přímo ta škoda**: 3 zotavení kvůli jedné kameře za 15 min → vzdát.
  **Kritérium, které popisuje škodu, nejde obejít tím, jak se porucha chová.** Ověřeno na robotu
  21:29:22 (vzdalo to T265 a od té doby klid).
- ✅ **Rozhodnutí autora: T265 se odpojí natrvalo** — dělá víc potíží než užitku, viz
  [decisions.md](decisions.md). Vedlejší přínos: je to zároveň dávno plánovaný test „běh bez T265"
  k hypotéze `CLEAR_HALT`.
- **Robot na noc vypnut** (`POST /poweroff`).
- **Rozpracováno / další krok:** nasbírat víc epizod po prohození portů
  a hlavně **zotavení za jízdy** (mise + přirozený výpadek).
- **Odkazy:** `Src/ARBot.Common/Runtime/StopHold.cs`, `Src/ARBot.Common/Runtime/ControlLoop.cs`,
  `Src/ARBot.Common/Maps/OsmNav/Navigation/GlobalNavigator.cs`, `Src/ARBot.Runtime/Web/WebStatus.cs`,
  `Src/ARBot.Runtime/Robot/CameraRecoverySupervisor.cs`, `Src/ARBot.HAL/Devices/Camera/IRecoverableCamera.cs`,
  [plan-drive-hold.md](plan-drive-hold.md), [path-following.md](path-following.md),
  [headless.md](headless.md).

**Mise Track přichycuje všechna místa předem** — na pokyn autora („body v track misi přichyť na
mapu, jinak se může stát, že leží daleko a nejsou dosažitelné").

- **Přichycení v misi už bylo**, ale dělalo se **až když na bod přišla řada**. Praktický důsledek:
  se seznamem, jehož druhé místo leží mimo síť, robot odjel na první a misi přerušil teprve tam —
  daleko od člověka, který ho poslal. Teď se všechna místa přichytí a zkontrolují **při odjezdu**,
  ještě než se robot pohne.
- **Dělitelnost, na které to stojí:** přichycení je čistá geometrie (nejbližší hrana), takže na
  poloze robota nezávisí; **dosažitelnost** ano, a ta se proto dál zkouší až u konkrétního bodu.
- ⚠️ **Vlastní vada, chycená až ověřením v simulaci:** nejdřív jsem přichycení dal do
  `StartMission` — jenže `IRouteProbe.Probe` počítá i dosažitelnost, takže **potřebuje pózu**,
  a při volbě mise žádná není. Vracel nuly, kontrola tiše prošla a do logu se vypsalo
  „3 mist prichyceno na sit, nejvetsi odstup **0,0 m**" i pro bod 372 m od cesty. Přesunuto do
  `Depart` a navíc se teď rozlišuje „odstup 0" od „**nepodařilo se přichytit**".
- **Ověřeno v simulaci** (`OSM/HajeRovne.osm` + seznam s bodem z Hviezdoslavovy): mise se
  **vůbec nerozjela** a rovnou napsala `misto 2/3 (50.0337431,14.5257403) lezi 372 m od site
  cest, limit je 50 m`. Testy 24 (tři nové: vadný bod se pozná při startu, jede se na přichycený
  bod, každé místo znovu zkouší dosažitelnost).
- ⚠️ **Atrapa v testech měnila odstup v čase**, což skutečná síť nedělá (odstup bodu od sítě je
  konstanta) — `FakeRoutes` teď umí odstup **podle konkrétního bodu**, takže test „vadný je druhý
  bod" měří to, co tvrdí.
- **Navazujici nalez autora ze snimku nahledu: „tohle nevypada prichycene."** Mel pravdu a byla to
  moje volba z predchoziho sezeni — pudorys kreslil zony na **surovych** souradnicich ze souboru,
  takze lezely vedle cesty, ackoli robot jede na jejich prumet. Duvod, proc to tehdy jinak neslo
  (prichyceni pro zbytek seznamu neexistovalo), padl prave dnesni zmenou. **`TrackMsg` je verze 3**
  a nese `SnappedLatitudes`/`SnappedLongitudes`; zony se kresli z nich, surova mista zustavaji ve
  zprave jako meritko toho, o kolik se cil posunul.
- **Hlaseni autora: „pri track uvolnim emergency stop a cele se to zasekne, prestane se
  aktualizovat cas."** ⚠️ **Nereprodukovano na jeho konfiguraci** (`config/track_hv.cfg`,
  `Hviezdoslavova.osm`): dvakrat, jednou i s poll kamery jako z prohlizece, bezelo pres dve minuty
  bez zadrhnuti, prichyceni vsech mist trvalo pod 200 ms.
- ⚠️ **Reprodukoval se ale JINY zasek, a ten ma prokazanou pricinu:** nad `HajeRovne.osm`
  (3771 uzlu cest) prestane stranka odpovidat uplne. V zasobnicich (`dotnet-stack report`) je
  `SyntheticFrameRenderer.Trace`, tedy **render virtualni kamery** — CPU je na doraz a web, ktery
  bezi na `BelowNormal` a serializuje spojeni, vypadne jako prvni. **Neni to zasek, je to
  vycerpane CPU**, a robot pritom jede dal.
- **Zmereno i na male mape:** simulace s virtualnim HW, zaznamem a nahledem stoji **~2,4 jadra**
  (294 s CPU za 124 s behu), zatimco `PerfMsg` hlasi 29,8 % — ten meri jinou veci nez celkovou
  zatez procesu. Simulace nad velkou mapou tedy **neni meritko vykonu robota**: na zelezu snimky
  dava D435 a render neexistuje.
- ⚠️ **Autor pozdeji hlasil, ze se to uz neprojevuje — coz NENI totez co vyresene.** Pricina se
  nenasla, mezitim se menil kod (prichyceni se presunulo do `Depart`, `TrackMsg` sel na verzi 3),
  takze to mohl byt soubeh i nechtena oprava. Kdyby se to vratilo, rozhodne to, **jaka mapa** to
  byla a jestli robot mezitim **jel dal** (pak je to vycerpane CPU, viz vyse) nebo stal.
- **Zapsan postup, jak to priste chytit** (dotnet-stack + `PerfMsg`) do
  [headless.md](headless.md); v misi zustava mereni doby prichyceni, ktere se do `Trace` ozve
  pri > 200 ms.
- **Odkazy:** `TrackMission.cs` (`SnapAllPoints`), `TrackMsg.cs` (verze 3), `WebStatus.cs`,
  `TrackMissionTests.cs`, `WebPreviewServerTests.cs`, [track-mission.md](track-mission.md).

---

**Klín mezi zornými poli barevných kamer: změřen, doplněn — a měřením se ukázalo, že rychlost
sráží něco jiného.** Podnět autora z terénu: „zorná pole RGB kamer se nepřekrývají, při jízdě rovně
vzniká úzký klín s hodnocením unknown a snižuje to dopřednou rychlost; navrhuji ho uměle nahrazovat
za sjízdné."

- **Nejdřív měřidlo, ne oprava:** nový příkaz **`ARBot.Analyze wedge`** (zorná pole z intrinsik
  v záznamu, rozpad buněk podle příčiny a azimutu, dopad na rychlost, simulace léčby).
- **Hypotéza POTVRZENA a kvantifikována** (nad `records/test/20260907-170728.rec`):
  barva má při 640×480 **55,0°** (katalogových 69 platí pro 16:9), hloubka 89,6°, montáž ±29,3°
  → **mezera 3,7°**, tedy 0,19 m ve 3 m a 0,38 m v 6 m. Grid to potvrzuje nezávisle: „chybí jen
  semantika" je ve směru jízdy **4,1 %** proti 1,4 % po stranách a **roste se vzdáleností**
  (3,5 % v 1 m → 7,3 % ve 4 m). Díra, na které se zastaví paprsek vpřed, je **0,10 m** široká —
  tedy přesně ten klín.
- **Léčba `WedgeFiller`** (`wedgefill=`, výchozí 6°, 0 = původní chování): buňce v klínu dopíše
  semantiku **interpolovanou z nejbližších buněk příčně vlevo a vpravo**. ⚠️ Vědomě **ne** konstanta
  „sjízdné", jak zněl návrh: ta by zapsala cestu i tam, kde je tráva nebo díra, a grid čte i korelace
  s mapou. Interpolace přes 19 cm mezeru mezi dvěma pozorováními téhož povrchu nové tvrzení nevyrábí.
  Čtyři pojistky (geometrie nikdy, měření se nepřepisuje, nutná podpora z obou stran, nemůže vzniknout
  překážka), každou hlídá test — **10 nových testů**.
- ⚠️ **První verze nedělala NIC (0,0 %) a chytilo to až měření.** Doplňovala jen buňky
  s `LRoad == 0`, jenže buňky v klínu mají většinou **slabý** vzorek z okraje zorného pole (kde
  `RoadConfidence` klesá), ne žádný. Podmínka je teď „je `Unknown` právě kvůli semantice" a vzorek
  se **přičítá**. Kryje to `BunkaSeSlabymVzorkem_SeTakyDoplni`.
- ⚠️ **Ale zisk je +0,8 % a je to celé.** `freeAhead` p50 2,20 → 2,32 m, průměr `VBrake`
  0,998 → 1,006 m/s. Důvod je v matematice obálky: `VBrake = √(2·a·s)` je při 2,2 m dávno na stropu
  `MaxSpeed`, takže 12 cm navíc nikde nic nepřidá. **A hlavně** — rozpad toho, na čem se paprsek
  vpřed doopravdy zastaví: **chybí geometrie 40,7 %**, překážka 26,0 %, **chybí semantika (klín)
  20,0 %**, překážka ze semantiky 6,7 %, chybí obojí 5,3 %. Mechanismus, který autor popsal, tedy
  existuje a je změřený, ale **hlavní brzda je dosah a hustota HLOUBKY**, ne barva.
- ⚠️ **OPRAVA TÉHOŽ DNE — „+0,8 %" bylo z nereprezentativního záznamu a autor to poznal z terénu.**
  Namítl, že v `20260912-125851.rec` k tomu dochází souvisle (12:59:24–12:59:38) a že to není
  jedno procento. Přeměřeno nad celým tím záznamem (1155 gridů) a **měl pravdu, jev je násobně
  větší**: klín je příčinou **72,6 %** zastavení paprsku (proti 20,0 % na záznamu ze 7. 9.),
  `freeAhead` p50 je **1,52 m** proti 4,58 m ze samotné geometrie, a **robot je pod 0,6 m/s
  ve 40,5 % vzorků proti 3,3 % bez semantiky**.
- ⚠️ **Poučení o měřidle, ne o robotu:** průměr `VBrake` přes běh je na tuhle otázku špatná
  veličina — většinu času je na stropu `MaxSpeed`, takže se v něm rozdíl rozpustí. Ptát se musí
  „**jak často robot leze**". A **jeden záznam není vzorek**: dva běhy z téhož robota se liší
  čtyřnásobně.
- ⚠️ **A jedna chyba byla přímo v měřidle:** nemodelovalo `FootprintRadiusM`, takže tvrdilo, že
  robot leze pod 0,2 m/s ve 39,7 % času. Po opravě je ten podíl **nulový**.
- **Léčba pak musela projít pěti opravami, každou našlo měření** (dřív ji vždycky vypnula vlastní
  opatrnost): doplňovat jen buňky bez vzorku → mají **slabý**, ne žádný; žádat **rozhodnutého**
  souseda → je jen v 17,3 % případů, slabý aspoň jeden v 78,6 %; **důvěra 0,5** → sousedé jsou
  sami těsně pod prahem, takže půlka na rozhodnutí nestačí; práh **0,5 m** → 16–20 % zastavení je
  blíž a krátká vzdálenost bolí nejvíc (`MinRangeM` = 0,3 m); **čistě úhlový klín** → ve 0,35 m je
  3,7° široké 1,8 cm, tedy míň než buňka, takže neprošla žádná. Každou opravu hlídá test (12 celkem).
- **Výsledek po opravách:** `freeAhead` p50 **1,52 → 2,22 m**, čas pod 0,6 m/s **40,5 → 33,9 %**,
  průměr `VBrake` 0,908 → 0,952 m/s. Tedy **asi pětina ztráty**, ne celá — zbytek je řetěz dalších
  děr. Širší klín to nespraví (12° → 34,1 %, 20° → 33,3 %, nasycuje se).
- **Rozpracováno / další krok:** zbylých ~30 p. b. ztráty proti stropu; jestli má smysl na klín
  sahat dál, rozhodne až běh na HW. Neměřený zůstává druhý kanál dopadu — cena A*
  (`UnknownCostFactor = 3`) ohýbá dráhu kolem klínu, což se na rychlosti neprojeví, ale na tvaru dráhy ano.
- **Ověřeno:** build + testy (1452 Common, 109 Runtime, 105 HAL). ⚠️ **Na zařízení neběželo.**
- **Odkazy:** `WedgeFiller.cs`, `WedgeFillerTest.cs`, `OccupancyIntegratorConfig.cs`,
  `LocalNavigator.cs`, `ParamRegistry.cs`, `Src/ARBot.Analyze/WedgeReport.cs`,
  [occupancy-and-local-planning.md](occupancy-and-local-planning.md) (nová sekce),
  [record-replay.md](record-replay.md).

---

**Popularizační stránka o softwaru robota** (`doc/prezentace.html`) — na pokyn autora, pro
prezentaci práce na webu.

- **Pro koho:** laik / středoškolák, spíš marketing než technický popis; pohled hodně shora.
  Celý řídicí řetězec jako **čtyři otázky, které si robot 10×/s odpovídá** (co je kolem mě →
  kde jsem → kudy → jak jet), k tomu mise, ovládání z telefonu, simulace a záznam.
- **Forma:** jeden samostatný HTML soubor bez závislostí (fonty z Google Fonts, jinak nic),
  světlé i tmavé téma, **čtyři ručně kreslené SVG schémata** (řídicí smyčka, obraz → mapa okolí,
  sloučení senzorů, šev skutečný vs. virtuální HW) a šest snímků z `doc/media/` — obrázky se
  **nepřidávaly ani nepřepisovaly**, použily se existující.
- **Čísla v textu jsou z měření vedených v repu** (88,2 % vs. 78,0 % u rozpoznání cesty, 2,7 ms
  na NPU, kurz 24° → 3° po kalibraci, plazení 0,05 → 0,49 m/s, zotavení kamery za 29 s,
  1 600+ testů). Sekce „Kde to dnes je“ přiznává, co je ověřené jen v simulaci.
- **Jak si ji pustit:** otevřít soubor v prohlížeči, nebo `doc/` servírovat staticky
  (obrázky se odkazují relativně jako `media/*`). Ověřeno v prohlížeči (kódování, obě témata,
  vykreslení všech čtyř SVG).
- **Podklad pro Google Sites** (`doc/prezentace-google-sites.md`) — doména **arbot.cz** míří na
  Google Sites a autor chce **nativní bloky Sites**, ne vložení stránky rámečkem. Soubor je přepis
  prezentace blok po bloku (13 sekcí, text k nakopírování, u každého obrázku jméno souboru
  a popisek). **Sites neumí tabulky ani SVG**, takže obě tabulky jsou přepsané na odrážky a čtyři
  schémata jsou vyexportovaná do PNG (`doc/media/prezentace-schema-*.png`, 1600 px, světlá paleta).
  Export dělá **headless Chrome** ze stejného SVG, ne snímek obrazovky — postup je na konci toho
  souboru. ⚠️ `--virtual-time-budget` je tam nutný, jinak se schéma vysází náhradním písmem,
  protože Chrome vyfotí stránku dřív, než dorazí font z Google Fonts.
- **Zjištěno k případnému opuštění Sites:** pro statickou stránku na vlastní doméně je zdarma
  **Azure Static Web Apps** (2 vlastní domény + TLS), kdežto **App Service F1 vlastní doménu ani
  vlastní certifikát neumí** — je to častá záměna. Nejlevnější na údržbu by byl GitHub Pages,
  protože repo na GitHubu už je. Nic z toho se zatím neudělalo, jen zjistilo.
- **Web arbot.cz převeden na GitHub Pages** (`docs/`) — autor zvolil GitHub Pages, doména se
  přepne později. `docs/index.html` + `docs/pages/*.html` + `docs/assets/` (sdílené `site.css`,
  obrázky); statické HTML bez frameworku a **s relativními odkazy**, takže web funguje jak na
  `alesruda.github.io/ARBot3/`, tak na doméně. Zapnutí a DNS: `docs/README.md`.
  **Soubor `CNAME` se schválně nezakládá** — jakmile vznikne, GitHub přesměruje adresu github.io
  na vlastní doménu, a dokud není hotové DNS, není web dostupný nikde.
- ⚠️ **Chyba v průzkumu, kterou našel autor:** pět ze sedmi stránek jsem ohlásil jako prázdné.
  Nebyly — **Google Sites dolévá obsah až po načtení**, a já četl DOM hned po `navigate`, takže
  se změnil jen titulek. Navíc obsah **není v `[role=main]`**. Správný postup: počkat,
  doscrollovat (kvůli lazy-loadu obrázků) a číst `document.body`. Skutečný obsah: popisy čtyř
  soutěží + tabulka výsledků 2009–2023, historie tří generací robota se 4 fotkami, dvě technické
  stránky se vzorci a 3 obrázky, kontaktní údaje.
- ⚠️ **Vzorce se přenést nedaly celé.** Jsou v blocích „vložený kód“, které Sites servíruje
  v **cizím rámečku** (`googleusercontent.com`): zdroj se zvenčí přečíst nedá (všech pět embedů
  na stránce sdílí jednu URL, obsah chodí přes `postMessage`) a v rámečku je navíc **vodorovně
  oříznutý i na původním webu**. Přepsané do MathJaxu je to, co šlo přečíst celé: podvozek
  **(1)–(8)**, detekce kraje **(1)–(3)**; na místě zbytku je v HTML červeně orámovaná poznámka.
  Zdroj musí autor vytáhnout z editoru Sites — **do té doby nerušit publikaci Sites**, je to
  jediný zdroj těch vzorců.
- **Prezentace se přestěhovala** z `doc/prezentace.html` do `docs/pages/prezentace.html` (sdílí
  sazbu se zbytkem webu). Obrázky webu jsou **kopie** z `doc/media/` v `docs/assets/img/`,
  protože GitHub Pages servíruje jen to, co leží uvnitř `docs/`.

## 2026-09-12

**Půdorys v headless náhledu: legenda k ujeté dráze a zóny, které mají být dosaženy** — obojí na
žádost autora („v legendě chybí popis modré čáry za robotem" a „kruhem zobrazit zóny, dobré pro
orientaci při dohledu na závod v terénu").

- **Hotovo — legenda:** přibyly položky **`draha`** (modrá, ujetá dráha) a **`zona`**. Ta první byla
  skutečná mezera: modrá čára za robotem byla jediná nepopsaná, a přitom se odstínem plete
  s azurovým lokálním plánem. Hlídá to `UjetaDrahaMaPolozkuVLegende`.
- **Hotovo — zóny:** `PlanViewZone` (střed, dojezdový poloměr, popisek, „je aktivní") a `DrawZones`
  — kružnice o **dojezdovém poloměru** s křížkem ve středu a popiskem. **Aktivní zóna plnou čarou,
  zbytek seznamu čárkovaně**; bez toho by nebylo poznat, které místo robot řeší teď.
- **Rozšířily se dvě zprávy** (bez toho to nešlo, jak autor předpokládal):
  - **`GlobalNavMsg` verze 2** nese `GoalRadiusM`. Souřadnice cíle zpráva měla, ale „jak blízko
    stačí dojet" bylo jen v konfiguraci navigátoru — tedy mimo data, takže ze záznamu se zóna
    nakreslit nedala. Posílá se **i bez cíle**: je to nastavení navigace, ne vlastnost cíle.
  - **`TrackMsg` verze 2** nese **celý seznam míst** (`AllLatitudes`/`AllLongitudes`), ne jen to
    aktuální — právě objezd jako celek je při dohledu potřeba vidět dopředu. V **každé** zprávě,
    protože odběratel náhledu je „latest-wins"; pole se počítají jednou v konstruktoru mise.
- ⚠️ **Při tom se našla past v `GlobalNavigator`u:** `navigatorOptions = null` se ukládal jako
  `null` a default si doplňoval až `Navigator`, takže čtení `navOptions` v `BuildMessage` padalo
  **v každém cyklu** (17 spadlých testů). Default se doplňuje už v konstruktoru.
- **Výběr zón:** zdroj je **mise**, když nějakou hlásí (`TrackMsg` = seznam míst, `MissionMsg` =
  depo / nakládka / vykládka podle fáze); teprve když mise místa nemá, kreslí se **cíl globální
  navigace**. ⚠️ Ty dva zdroje se **záměrně nesčítají** — cíl navigace je totéž místo
  **přichycené na síť**, takže by vedle sebe vyšly dvě kružnice pár metrů od sebe. Přednost má to,
  co zadal člověk.
- **Kreslí se nad gridem**, ačkoli podle pořadí „jak daleko dopředu údaj mluví" patří dozadu: grid
  je poloprůhledný a plné pole červených buněk by z kroužku udělalo nečitelnou skvrnu. Vědomá
  výjimka — čitelnost pro člověka je celý smysl té vrstvy.
- **Ověřeno:** build + testy (1442 Common, 109 Runtime) a **běh v simulaci**
  (`mission=track` nad `OSM/SyntetickyRovny.osm`, viz obrázek v [headless.md](headless.md)).
  ⚠️ **Na zařízení nic z toho neběželo.**
- **Seznamy `*.track` se přestěhovaly z `config/` do `OSM/`** (autor, týž den) — a je to
  správnější místo: seznam patří **ke konkrétní mapě**, protože jeho body musí ležet na její
  síti cest, kdežto v `config/` vypadal jako nastavení běhu volně kombinovatelné s jakoukoli
  mapou. Ukazuje na to **konkrétní nález z dneška:** hledal jsem hodinu, proč nejsou zóny na
  obrázku vidět — soubor pojmenovaný po Hájích nesl body z Hviezdoslavovy, tedy stovky metrů
  mimo výřez, a mise se po uvolnění stopu přerušila hláškou „*misto 1/3: lezi 272 m od site
  cest, limit je 50 m*". Ta hláška se čte jako porucha navigace, ne jako záměna souboru.
- **Změřeno a ověřeno jízdou:** body `OSM/Hviezdoslavova.track` leží **3,7 / 7,0 / 5,8 m** od
  sítě `OSM/Hviezdoslavova.osm` (mise hlásí přichycení o 2,1 a 0,4 m) a 91–155 m od startu;
  robot je v simulaci objel. Tytéž body jsou od `HajeRovne.osm` 367–389 m a od `haje.osm` 272 m.
  Přepisy v [track-mission.md](track-mission.md) a [CLAUDE.md](../CLAUDE.md) jsou podle těch čísel;
  historický záznam „Projeto v simulaci (8. 9. 2026)" zůstává s původní cestou a mapou, jen
  s poznámkou, že se soubor od té doby přesunul.
- **Odkazy:** `PlanViewRenderer.cs`, `WebStatus.cs`, `GlobalNavMsg.cs`, `TrackMsg.cs`,
  `TrackMission.cs`, `GlobalNavigator.cs`, `NavigatorOptions.cs`,
  [headless.md](headless.md) (nová sekce „Zóny, které mají být dosaženy"),
  [track-mission.md](track-mission.md), [global-navigation-runtime.md](global-navigation-runtime.md).

---

**Kurz z kompasu jde do fúze nejvýš jednou za sekundu (`imuheadinghz=`, cesta 2)** — na pokyn
autora; (3) *bias jako stav EKF* zůstává cílem, ale teď na něj není prostor.

- ⚠️ **Nejdřív oprava od autora: GPS běží 10 Hz, ne 5.** Změřeno ze záznamů (**9,9 Hz**), takže
  všechny včerejší přepočty byly **dvakrát vedle** a přitom vypadaly rozumně. `ARBot.Analyze heading`
  si ji teď počítá z mediánu rozestupů mezi fixy (`FixRateHz`) — a též na **dvou starších místech**,
  kde bylo 5 Hz natéčno už předtím. Opravená čísla: poměr kompas : GPS **223 : 1** (ne 440),
  počtivá σ GPS kurzu **83,1° / 28,6°** (ne 59,2 / 20,4).
- **Hotovo:** `FusionConfig.CompassHeadingMinPeriodSec` (výchozí **1 s**), parametr
  `imuheadinghz=` (**0 = neomezeno**, tedy přesně staré chování pro A/B). Bere se **poslední
  vzorek**, ne průměr intervalu — průměrování by srazilo bílý šum (0,059°), ale bias ne.
  Poměr kompas : GPS kurz tím spadne z **223 : 1** na **2,2 : 1**.
- ⚠️ **Škrtí se JEN absolutní kurz, ne gyro** (dotaz autora, jestli pak kurz mezi vzorky nese
  už jen odometrie — nenese). `IMU/heading` a `IMU/gyro` jsou dvě samostatná měření z též větve
  mapperu; úhlová rychlost jde dál v plné kadenci a její informaci nese ze **78 % gyro**, 19 %
  T265 (její σ je ale jen odhad) a jen **2,8 % odometrie**. Je to fyzikálně obhajitelné: chyba
  gyra je převážně **bílá**, takže u něj předpoklad nezávislosti zhruba platí. Naměřený klidový
  bias gyra (0,1–62,6 °/h) dělá za sekundu **0,017°** — za 600 s už ale 10,4°, a to je důvod,
  proč kompas nejde zahodit úplne.
- ⚠️ **Zlomil se tím `GoldenReplay_ReproducesControlLoopOutput` — a bylo to správně.** Škrcení
  udělalo z mapperu **stavový** objekt (pamatuje si razítko posledního kurzu) a ten test sdílel
  **jednu instanci** mezi živým během a přehráním, což produkce nedělá (mapper vzniká jednou na
  `ARBotRuntime`). Test má teď mapper na každý průchod zvlášť. Záruka record/replay je tím užší:
  stav je **čistou funkcí posloupnosti razítek**, takže dvě **čerstvé** instance dají totéž — hlídá
  `DvaMapperyNadToutezPosloupnosti_DajiTOTEZ`. Škrcení se navíc **resetuje při skoku času vzad**
  (seek), jinak by po něm kurz mlčel i celou minutu.
- **Testy:** 12 nových (celkem 28 v `KompasSigmaTests`) — kadence, „gyro se neškrtí", „0 = přesně
  staré chování", reset při skoku vzad, determinismus dvou mapperů, parser.
- **Ověřeno:** build `ARBot.slnx` pod `x64` čistý, testy **1435 / 104 / 105**. ⚠️ **Na HW to
  neběželo** — další krok je záznam s `imuheadinghz=1` a `=0` nad týmž úsekem. Data argumentují
  spíš pro **0,1 Hz** (místně závislá část chyby kompasu se při 0,7 m/s obmění za ~7 s), ale to je
  větší zásah — až po změření.
- **Odkazy:** `Src/ARBot.Common/Fusion/FusionConfig.cs`,
  `Src/ARBot.Common/Runtime/DefaultMeasurementMapper.cs`,
  `Src/ARBot.Common/Configuration/ParamRegistry.cs`, `ParamParsers.cs`,
  `Src/ARBot.Runtime/Robot/ARBotRuntime.cs`, `Src/ARBot.Analyze/HeadingReferencesReport.cs`,
  `Src/ARBot.Common.Tests/Fusion/KompasSigmaTests.cs`,
  `Src/ARBot.Common.Tests/Runtime/RecordReplayTests.cs`, [ekf-fusion.md](ekf-fusion.md).

**Odkud se bere σ kurzu z GPS — dotaz autora k poměru 440 : 1, a odpověď posunula i tu podlahu
výše.** Nový blok v `ARBot.Analyze heading` (*SUM KURZU Z GPS A JEHO KORELACE*) měří změnu kurzu
z GPS proti změně kurzu z **gyra** za okno různé délky — tedy totéž, čím se odvodilo `gpsposstd`.

- **Rozklad 223 : 1:** součin **22× z σ²** (0,410 rad proti 0,0873) a **10× z frekvence**
  (100 Hz proti 9,9 Hz — viz oprava níže). Samého 23,5° se týká jen ta první polovina.
- **Odkud 23,5°:** `σ = max(GpsHeadingStd, atan2(GpsCrossTrackStd, v))`, tedy `atan2(0,3; 0,7)`.
  To `0,3 m/s` je **předpoklad** („stejné jako `GpsSpeedStd`"), ověřený jen v simulaci.
- ⚠️ **Změřeno: chyba kurzu z GPS NENÍ bílý šum.** Sample-to-sample je jen **0,86–1,09°**
  (z toho by `GpsCrossTrackStd` vyšlo 0,007 m/s, tedy **45× méně**), ale s lagem **roste
  a usadí se** na **8,37° / 4,08°** při dekoračním čase **10 s / 5 s**. Měřit jen rozdíl
  sousedních fixů znamená σ dramaticky **podstřelit** — odečtením zmizí právě to pomalé.
- ✅ **Model je zhruba správně, ale ZE ŠPATNÉHO DŮVODU.** Počtivá σ pro filtr, který bere 5 Hz
  fixy jako nezávislé, je `σ·√(τ·f)` = **83,1° / 28,6°**, model dává **23,8° / 22,9°**. Není to
  tedy příčný šum rychlosti (ten je o řád menší), je to náhodou blízko informačně uškrcené σ.
  ⚠️ **Křehké:** `atan2(0,3; v)` škáluje s rychlostí, což platí pro bílou složku, ale
  korelovaná část tu závislost mít nemusí.
- ⚠️ **Důsledek pro dnešní podlahu σ kompasu: 5° je pořád řádově málo.** Chyba kompasu je bias
  prakticky konstantní přes celý běh (`τ ≳ 600 s`) a chodí 100 Hz, takže počtivá σ by byla
  `5°·√(600·100)` ≈ **1 200°** — jiný způsob, jak říct, že **konstantní bias nenese žádnou
  opakovatelnou absolutní informaci**. Poměr 223 : 1 ve prospěch kompasu je tedy **artefakt**
  toho, že se kompasu korelace ignoruje mnohem víc než GPS; při počtivém uškrcení obou by
  **GPS kurz kompas přebil**.
- **Rozpracováno / další krok:** rozhodnout, kterou cestou — (1) podlaha v desítkách stupňů
  (hrubé, ale konzistentní s `gpsposstd`), (2) snížit frekvenci `IMU/heading` (táž léčba jako
  `MinPeriod` u korelace s mapou), nebo (3) bias kompasu jako stav EKF. **Žádná zatím
  neprovedena** — je to velká změna chování.
- **Poznámka k měřidlu:** dekorační čas **nebrat jako „lag s největší σ"** — konec křivky má
  nejmíně dvojic, takže tam maximum padne skoro vždy a τ vyjde nadsazené (na obou záznamech to
  dávalo 40 s místo 5–10). Bere se **první lag, kde křivka dosáhne 90 % maxima**.
- **Ověřeno:** build `x64` čistý, spuštěno nad oběma jízdními záznamy.
- **Odkazy:** `Src/ARBot.Analyze/HeadingReferencesReport.cs`, [ekf-fusion.md](ekf-fusion.md).

**σ kurzu z kompasu dostala PODLAHU (`imuheadingstd=`, výchozí 5°)** — na pokyn autora, přímý
důsledek dnešního měření. `DefaultMeasurementMapper` bral jako σ měření `IMU/heading` **přímo**
`YprU` ze senzoru, tedy **0,059°**, zatímco skutečná chyba proti GPS je **−4,90° / −2,79°** —
senzor je proti sobě ~60–90× přesvědčenější a fúze proto kurz **nevážila, přebírala**.

- **Hotovo:** `FusionConfig.CompassHeadingStdFloor` (rad, kanonická hodnota je
  `CompassHeadingStdFloorDeg = 5`), sklada se s `YprU` **kvadraticky** — ne maximem, aby σ rostla
  dál, když `YprU` vyskočí při magnetické poruše. Parametr `imuheadingstd=` je ve **stupních**
  (převod na radiány je na okraji, v `ARBotRuntime.ApplyImuHeadingParams`); **0 = vypnuto**, tedy
  přesně staré chování pro A/B nad záznamy.
- **Odkud 5°:** RMS změřeného biasu ze dvou běhů je 3,99°, mezi běhy kolísá o ~2° a místní porucha
  pole přidává jednotky stupňů. Zaokrouhleno nahoru. Hlídá to strážný test, aby nikdo default
  nesrazil **pod** změřený bias.
- **Co to změní:** poměr informace kompas : GPS kurz spadne z **~3,2 × 10⁶ : 1** na **~440 : 1**
  (7 200×), takže ostatní reference konečně něco váží. ⚠️ **Kompas ale pořád vyhrává** — není to
  žádné „skončilo přebírání".
- ⚠️ **Počtivý filtr z toho NEBUDE, jen méně nepočtivý — a je to spočítané.** Chyba kompasu je
  **časově korelovaná** (je to bias), filtr ji bere jako bílý šum, takže si ji ze 100 vzorků za
  sekundu „vyprůměruje": ustálená σ kurzu ve filtru jde z ~0,06° jen na **~0,58°**, zatímco
  skutečná chyba je 3–5° — tedy pořád **~8× přehnaně sebejistý**. Je to **táž past jako
  u `gpsposstd`** a jediná skutečná léčba je **bias kompasu jako stav EKF** (otevřený úkol).
- **Testy (16 nových, `KompasSigmaTests`):** kvadratické skládání, „podlaha 0 = přesně staré
  chování", podlaha platí i bez `YprU` (ASCII driver), stráž na výchozí hodnotu proti změřenému
  biasu, shoda defaultu parametru s `FusionConfig`, a parser jednotek. ⚠️ **Parser odmítá hodnoty
  v (0; 0,1)** — `imuheadingstd=0.087` (myšleno radiány) by tiše nastavilo 0,087 **stupně**, což je
  méně než samo `YprU`, tedy by se podlaha fakticky vypla a nikdo by si toho nevšiml.
- **Ověřeno:** build `ARBot.slnx` pod `x64` čistý, testy **1422 / 104 / 105**.
  ⚠️ **Na HW to neběželo a dopad na jizdu změřený není** — další krok je záznam s `imuheadingstd=5`
  a `imuheadingstd=0` nad týmž úsekem a porovnat `odhad − IMU yaw` a `odhad − GPS kurz`.
- **Odkazy:** `Src/ARBot.Common/Fusion/FusionConfig.cs`,
  `Src/ARBot.Common/Runtime/DefaultMeasurementMapper.cs`,
  `Src/ARBot.Common/Configuration/ParamRegistry.cs`, `ParamParsers.cs`,
  `Src/ARBot.Runtime/Robot/ARBotRuntime.cs`,
  `Src/ARBot.Common.Tests/Fusion/KompasSigmaTests.cs`.

**Mise `magcal` si registr 23 před měřením vymaže a po nedokončení ho vrátí.** Přímý důsledek
dnešního rozboru kalibrace (záznam níž): `UncompMag` je kompenzovaný, takže mise sbírala už zkompenzované pole
a `WriteToSensor()` by do senzoru zapsala **reziduum** — tedy dosavadní dobrou kalibraci přepsala
maticí blízkou jednotkové. Autor vybral mazání (druhá cesta, skládání `C₁·C₀`, je zamítnutá:
potřebuje rámcovou transformaci mezi fitem a registrem a **ta už jednou kousla**).

- **Hotovo:** `MagCalMission.StartMission()` zapíše do registru 23 jednotku — **jen do RAM**, bez
  `SaveToFlash()`, takže výpadek napájení sám vrátí kalibraci z flash. `Stop()` ji přes nové
  `ObnovReg23()` **vrátí**, když se žádná nová nezapsala; po úspěšném zápisu už ne (a platí to
  i když pak selže flash — zahodit novou kalibraci kvůli tomu by bylo horší).
- **Když registr 23 nejde přečíst nebo vymazat, mise NEZAČNE** — nová fáze `MagCalPhase.NotCleared`
  (hodnota 5, přidaná na konec kvůli starším záznamům). Je to stejná zásada jako u nečitelného
  registru 21: „raději stát a říct to". Pořadí v `StartMission` je proto takové, že se registr 23
  řeší **před** zapnutím palubní HSI — po neúspěchu není co uklízet. Důvod se dostane na stránku
  (`IMissionStatus.PhaseText` jde do JSONu) i do logu.
- ✅ **Registr 44 se řešit nemusel** — `VnCommands` mu posílá `ApplyCompensation = ApplyDisable`,
  takže palubní HSI počítá jen do registru 47 a do výstupního pole nezasahuje. Druhá cesta
  kontaminace neexistuje.
- ✅ **Sběr dat to nerozbije** — pokrytí se klíčuje yawem integrovaným z gyra a náklonem
  z akcelerometru, ne atitudou senzoru; i když se po vymazání kurz rozjede, mapa pokrytí platí.
- **Testy (7 nových):** vymazání jen do RAM, obě větve „mise nezačne", návrat registru, jeho
  idempotence při dvojím `Stop()`, „po úspěšném zápisu se nevrací", „po neúspěšném zápisu se
  vrátí". Falešný senzor v testech má teď **nejednotkový** registr 23 (ten skutečný, zapsaný
  11. 9.) — s jednotkou by testy prošly i s rozbitou implementací.
- **Generátor syntetické otáčky se vytáhl do `MagCalSamples`** (sdílí ho `MagCalCollectorTests`
  a `MagCalMissionTests`): mise potřebuje stav `Usable`, aby šlo ověřit chování po zápisu, a ten
  se jinak než přes zprávy navodit nedá. Volající se měnit nemusel — `using static`.
- **Opraveno i měřidlo:** `ARBot.Analyze magcal` tvrdil „pole SUROVÉ → výsledek je ABSOLUTNÍ
  kalibrace nezávisle na registru 23". Neplatí to a byla to nebezpečná hláška; teď říká, že
  absolutní je to jen při jednotkovém registru 23, a jak se to pozná.
- **Ověřeno:** build celého `ARBot.slnx` pod `x64` čistý, `ARBot.Common.Tests` 1406 prošlo
  (4 přeskočené), `ARBot.HAL.Tests` 105 (1 přeskočený), `ARBot.Runtime.Tests` 104.
  ⚠️ **Na skutečném senzoru neběželo nic** — zápis do registru 23 je odsimulovaný
  (`VirtualMagCalControl`), takže na zařízení zbývá ověřit, že se registr opravdu vymaže a vrátí.
- **Odkazy:** `Src/ARBot.Common/Missions/MagCalMission.cs`,
  `Src/ARBot.Common/Missions/MagCalPhase.cs`, `Src/ARBot.Common/Missions/MissionSeams.cs`,
  `Src/ARBot.Analyze/MagCalReport.cs`, `Src/ARBot.Common.Tests/Calibration/MagCalSamples.cs`,
  [imu-and-frames.md](imu-and-frames.md), [plan-vn100-kalibrace.md](plan-vn100-kalibrace.md).

**Prověření kalibrace magnetometru a kurzu VN100 po zápisu z 11. 9. — kalibrace sedí, zbyl
konstantní posun −3,7° a našla se past, která by tu kalibraci při příštím měření smazala.**
Tři záznamy z terénu (`records/test/20260912-124738.rec` FreeRun, `20260912-125851.rec` mise
Track, `20260912-131024.rec` statické otáčení robotem rukou), nástroje `ARBot.Analyze magcal`,
`vn100` a `heading`. **Žádná změna kódu** — jen měření a zápis závěrů.

- **Kalibrace je dobrá.** Nad statickým otáčením (pokrytí úplné, 24/24 azimutů) proložení
  **zbytku** pole dá tvrdé železo **0,0023 G** (0,46 % `|B|`), `sd(|B|)` 0,0019 G a matici
  **I ± 0,004**. Rozpětí `|B|` přes otočku spadlo **0,148 → 0,019 G** (7,8×). Rušení od motorů
  je v šumu (**−0,0003 G/A** proti −0,0026 G/A ze 7. 9., znaménko se mezi běhy otáčí).
- **Kurz: z −24,0° na −3,6 / −3,1° (p50)**, harmonické 27,2/25,2° → 3,6/2,9°, `sd` 18,6 → 10,7
  resp. 5,1°. Že chybuje IMU a ne GPS, drží dál třetí cesta (`Doppler − směr posunu` 0,12 /
  −0,07°). **VPE se přestala táhnout minuty:** `K` 0,00485 → **0,0186 1/s**, tedy 206 s → **53 s**,
  a `kurz z pole − yaw` drží po celý běh 3,2–5,9° místo skoků na +46°.
- **Zbylých −3,7° není železo.** Rozpad podle směru jízdy (dva koše 180° od sebe) dá půlrozdíl
  jen ∓1° a **mezi běhy mění znaménko**; místo (koše 5 × 5 m) vysvětlí jen η² = 0,17–0,19
  rozptylu. Zbývá konstanta, kterou tímhle měřením **nejde rozložit** na pootočení senzoru /
  zbytek kalibrace / šikmé jetí — na to je potřeba průjezd téhož úseku s robotem otočeným o 180°.
- ⚠️ **Deklinace ten zbytek nevysvětlí** (dotaz autora): v konvenci projektu se magnetický
  kurz na pravý převádí **odečtením** deklinace, takže −4,9° jde na **−10,3°**, ne k nule. Že je GPS
  kurz k pravému severu, plyne z `Doppler − směr posunu polohy` = 0,12° — směr posunu se
  počítá ze zeměpisných souřadnic, tedy je k pravému severu z konstrukce. ⚠️ **Opravilo to i
  dřívější tvrzení**, že `kurz z pole − yaw` ≈ +3,7° *dokazuje* započtenou deklinaci: ty tři
  rozdíly jsou algebraicky závislé (součet je nula), takže nerozliší „aplikuje, zbytek −4,9°“ od
  „neaplikuje, zbytek −10,3°“. Rozhodne to **read-only čtení registru 21** (nenulová východní
  složka ~0,019 G) a zavře to i otázku sklonu níž.
- ✅ **Registry přečteny na živém senzoru týž den večer** (`deploy/vnprobe.sh`, read-only `VNRRG`;
  služba na chvíli zastavena a zase spuštěna). **Deklinace se aplikuje** — registr 83 má
  `UseMagModel=1`, registr 21 je `(0,199158; 0,0119037; 0,447158)`, tedy `|B|` **0,4896 G**, sklon
  **65,95°**, deklinace **3,42°**. ⚠️ **Vestavěný model VN je ale zastaralý o ~1,9°** (WMM pro
  Prahu 2026 dává ~5,3°, rozdíl odpovídá epoše ~2015), ačkoli senzor dostal rok 2026,693.
  Dopočítání zbytku deklinace by rozpor **zhoršilo** (−4,90 → −6,78°), takže zbytek v tělesovém
  rámci je o 1,9° **větší**, než se zdálo. ⚠️ **Znaménko je past** — v azimutu se chybějící 1,9°
  přičítá, ale v záznamu jsou obě veličiny v matematické orientaci (`90 − A`), což to překlopí;
  rozhodlo to až měření `kurz z pole − yaw` = +3,74 / +3,91° proti předpovědi +3,42° (opačné
  znaménko by dalo −3,42°). Detail v [imu-and-frames.md](imu-and-frames.md), bod 4b.
- ⚠️ **Registr 83 je ve FLASH, ačkoli ho `MagModelInit` záměrně zapisuje bez `VNWNV`** — perzistoval
  ho `vnrestore.sh --magcal` z 11. 9.; pozná se to na roku v registru (2026,693 = 11. 9.) a na tom,
  že přežil reboot Pi. Prakticky to nevadí (při prvním fixu se přepíše), ale **před prvním fixem
  teď každý běh jede na poloze a datu z 11. 9.** — a odpolední záznamy tedy měly model zapnutý
  od prvního vzorku.
- ✅ **Dvě další věci z téhož výpisu.** (a) Registr 25 (kompenzace akcelerometru) je **jednotkový
  s nulovým biasem** a registr 27 dá `|acc|` **10,524 m/s² = +7,3 %** — nezávislé potvrzení +6,9 %
  ze záznamů. (b) Registr 54 („surová měření" podle ICD) se od registru 27 liší jen o **0,0025 G**,
  kdežto registrem 23 by se lišil v X **4×** — třetí nezávislé potvrzení dnešního nálezu
  o `UncompMag`, tentokrát na železu.
- ⚠️ **Vedlejší nález:** `ARBot.Analyze` má defaulty `--bref=0.4818` a `--incl=60.9`, ale senzor
  hlásí **0,4896 G a 65,95°** — změna defaultů by ale posunula všechna dřívější měření, takže
  je to na rozhodnutí autora, ne vedlejší úprava.
- ⚠️ **Sklon pole je 62,3–63,2° proti WMM ~65,9°**, `|B|` sedí. Podezřelý je akcelerometr:
  `|a|` v klidu **10,487 m/s² proti g = 9,807** (+6,9 %), střed koule `z` **+0,264 m/s²**, a mezi
  `−acc` a „dolů" z atitudy je v klidu **1,89°**. Kalibrace akcelerometru (registr 25) je tím
  otevřený úkol. Pozn.: `magmodel` tuhle konkrétní neshodu **zvětšil** (registr 21 měl dřív 60,9°).
- ⚠️ **Past, kvůli které by se to celé zopakovalo:** `IMUState.MagnetometerRaw` (binární
  `UncompMag`) je **bit po bitu shodné** s kompenzovaným `Magnetometer` — tím se zavírá otázka
  otevřená 10. 9. Jenže `MagCalCollector` sbírá právě tohle pole a `MagCalMission.WriteToSensor()`
  zapisuje výsledek do registru 23 **přímo**, bez složení s `Reg23Before`. Druhé spuštění
  `mission=magcal` by dobrou kalibraci **přepsalo maticí blízkou jednotkové**. Léčba (registr 23
  na začátku mise vymazat, nebo výsledek skládat) je sepsaná, **záměrně neprovedená** — je to
  zásah do toho, co se zapisuje do senzoru.
- **Rozpracováno / další krok:** (1) rozhodnout léčbu bodu výše, než se `mission=magcal` pustí
  znovu; (2) průjezd s otočením o 180° kvůli rozložení té konstanty; (3) kalibrace akcelerometru;
  (4) případně `$VNWRG,35,1,0,0,0` a přeměřit `K`.
- **Odkazy:** [imu-and-frames.md](imu-and-frames.md) — sekce „Po kalibraci (12. 9. 2026)“
  s čísly a tabulkami; `Src/ARBot.Common/Missions/MagCalMission.cs`,
  `Src/ARBot.Common/Calibration/MagCalCollector.cs`, `Src/ARBot.Analyze/MagCalReport.cs`.

**Panel Konfigurace tiše mazal z profilu klíče shodné s defaultem — opraveno.** Autor načetl
`config/pi-provoz.cfg`, upravil pár hodnot, uložil — a z profilu zmizelo
`npumodel=models/Model61.1_opt.rknn`.

- **Příčina:** `ConfigurationDocument.ValuesToWrite()` zapisovalo **jen hodnoty odlišné od
  defaultu**, a `npumodel` má od 9. 9. 2026 v registru default právě `models/Model61.1_opt.rknn`.
  Profil ten model připínal **schválně** (v `pi-provoz.cfg` k tomu byl komentář s naměřenými
  čísly), takže po příští změně defaultu by robot na Pi tiše počítal jiným modelem.
- **Hotovo:** zapisují se i klíče, které už v konfiguraci **výslovně byly** — nový příznak
  `ParamRow.Explicitni` (původ ≠ `Default` při startu, resp. klíč byl v načteném profilu).
  Klíč z profilu se odstraní **vymazáním hodnoty** v tabulce. Build `ARBot` pod `x64` čistý,
  konfigurační testy v `ARBot.Common.Tests` prošly (124).
- ⚠️ **Netestuje to žádný test** — panel je ve `Src/ARBot` a ten nemá testovací projekt; ověřeno
  jen buildem a čtením kódu. Proklikat uložení v UI zbývá.
- ⚠️ **Druhá polovina té ztráty se neopravuje:** uložení z panelu přepíše soubor celý, takže
  z `pi-provoz.cfg` zmizely i **ručně psané komentáře** (proč `gpsposstd=30`, připravené řádky
  `#camerafps=15` a `#npumodel=models/Model96.2.rknn`). Komentáře skládá `ParamFile.Format` znovu
  z registru. Je to zapsané v [configuration.md](configuration.md); komentovaný profil se zatím
  musí editovat ručně, nebo si komentáře po uložení vrátit z gitu.
- ⚠️ **Druhý nález z téhož uložení: cesta ve WINDOWSOVÉM tvaru v profilu pro Pi.** Panel uložil
  `map=osm\haje.osm` — na Windows to funguje, na Linuxu je zpětné lomítko obyčejný znak ve jménu
  souboru a adresář se jmenuje `OSM`, takže by mapa na Pi **nebyla nalezena**. Stávající strážný
  test na existenci souboru to chytit nemohl (na Windows obojí existuje), proto přibyl
  `ProfilyVRepuTests.RelativniCestyVProfilechJsouPsaneProLinux` — ověřeno tím, že na obě vadné
  podoby (`osm\haje.osm` i `osm/haje.osm`) skutečně spadne. `config/pi-provoz.cfg` má teď
  `map=OSM/haje.osm` a `track=config/haje.track`, komentáře vrácené z gitu a `npumodel` zpátky.
- **Odkazy:** `Src/ARBot/ViewModels/ConfigurationDocument.cs`,
  `Src/ARBot.Common.Tests/Configuration/ProfilyVRepuTests.cs`, [configuration.md](configuration.md).

**Úklid kategorií v registru parametrů** (na pokyn autora: „`smooth` je v sekci Hardware, to není
dobře").

- **Hotovo:** nová kategorie **Řízení a plánování** (`K_RIZENI`) pro `envelope`, `smooth`
  a `safedist` — neříkají, čím je robot osazený, ale jak se rozhoduje, kudy a jak rychle jet.
  `maxspeed` zůstal v *Hardware* (mez stroje, jde i do driveru motorů) — kdyby to mělo být jinak,
  je to jednořádková změna.
- ⚠️ **Při tom se našla druhá vada téhož druhu:** `magmodel` měl kategorii *Hardware*, ale
  **deklaraci uprostřed bloku *Fúze***. `ParamFile.Format` píše nadpis při každé změně kategorie,
  takže rozdělený blok dá v profilu **dva stejné nadpisy** (a v panelu dvě skupiny téhož jména).
  Deklarace je přesunutá k ostatním; kategorie zůstala *Hardware*, protože je to zápis do
  registru 83 senzoru, ne parametr fúze.
- **Strážný test:** `ParamRegistryTests.KazdaKategorieJeSouvisla` — ověřeno tím, že na uměle
  rozdělenou kategorii skutečně spadne.
- **Testy:** celý `ARBot.Common.Tests` pod `x64` prošel (1391), `ARBot.Runtime.Tests` 102.
- **Odkazy:** `Src/ARBot.Common/Configuration/ParamRegistry.cs`,
  `Src/ARBot.Common.Tests/Configuration/ParamRegistryTests.cs`, [configuration.md](configuration.md).

**`cfg=` místo `config=` shodilo celý běh headless — a projevilo se to jako „motory nehlásí
nouzové zastavení".** Autor pustil `ARBot.Headless` s `virtualhw=true no_uart=true web=8080
webopen=true cfg=track_hv.cfg`.

- **Řetěz příčin (pět kroků):** `cfg` není známý klíč → tiše se **ignoroval** (jen varování,
  protože mezi argumenty jsou i cizí přepínače) → nenačetl se profil → nebyla `map=` →
  `TryEnableVirtualHW` **záměrně nezaložil žádný HW** (fallback na skutečné kamery by byl horší) →
  nejsou motory → stránka hlásí `estop=false` napořád, protože ten stav se čte **z motorů**.
  Tlačítko *Emergency stop* se přitom kreslilo (`virtualhw=true` na příkazové řádce platilo)
  a odpovídalo **„stisknuto"**.
- **Hotovo — příčina:** launch profil v `Src/ARBot.Headless/Properties/launchSettings.json` má
  `config=config/track_hv.cfg`.
- **Hotovo — aby to nešlo zopakovat:** klíč, který se **podobá** známému parametru, je nově
  **chyba při startu s návrhem** („myslel jsi 'config'?"), ne varovný řádek uprostřed výpisu
  konfigurace. Podobnost = překlep (Levenshtein ≤ 2) **nebo zkratka** (podposloupnost); samotná
  vzdálenost nestačí, `cfg` je od `config` vzdálené tři úpravy. Cizí argumenty se dál jen
  ignorují — to je jediný důvod, proč tu tvrdá chyba nebyla od začátku.
- **Hotovo — druhá tichá část:** `POST /virtualestop` bez virtuálního HW vracelo 200 „stisknuto",
  ačkoli nebylo co zastavit. Nově **409** s důvodem („typicky chybí `map=`").
- ✅ **Ověřeno skutečným během** (ne jen testy): headless s opraveným `config=` naběhl, profil se
  načetl, virtuální HW je aktivní, `POST /virtualestop?on=true` → `estop=true` a výběr mise se
  odemkl, `mission=track` → **robot jede** (v = 1,0 m/s, trasa 189 m, `offRoute` 0,008 m).
- ⚠️ **Při tom se našla past v pořadí kroků:** výběr mise runtime **přestaví**, a nová mise si
  stisk hlídá až od svého startu. Když se tlačítko na stránce uvolní hned po výběru, mise zastihne
  stop už uvolněný a čeká na *stisknutí* — robot stojí a vypadá to jako vada. S fyzickým tlačítkem
  to nehrozí. Zapsáno do [headless.md](headless.md): **drž stop, dokud stránka nenapíše
  „připravena k odjezdu"**.
- **Testy:** `ARBot.Common.Tests` 1394, `ARBot.Runtime.Tests` 102.
- **Odkazy:** `Src/ARBot.Common/Configuration/ParamStore.cs`,
  `Src/ARBot.Runtime/Web/WebPreviewServer.cs`, [configuration.md](configuration.md),
  [headless.md](headless.md).

**Na půdorysu v náhledu je nově vidět, co se robot chystá udělat** (žádost autora): **trasa
globální navigace** a **dráha z lokálního plánovače**.

- **Hotovo:** `PlanViewRenderer` umí `Route` (úseky trasy, fialová) a `LocalPlan` (waypointy
  plánovače, azurová, s kolečkem v každém uzlu); `WebStatus` je plní ze zpráv, které už stejně
  dostával — `GraphNavigationMsg` (hrany `Path`, souřadnice už v lokálním ENU) a `LocalPlanMsg`
  (`WayPoints`). Žádná nová zpráva, žádné sahání do běžících objektů: kreslí se **ze streamu**,
  takže na to vidí i offline nástroje.
- **Uzly plánu se kreslí schválně** — jejich rozestup je výsledek vyhlazování dráhy (`smooth=`),
  takže z obrázku je vidět, jestli plánovač dráhu slučuje, nebo ji seká na centimetry.
- ⚠️ **Obojí má práh stáří** (plán 2 s, trasa 10 s). Bez toho by po konci mise na půdorysu zůstal
  viset úmysl, který už neplatí — a náhled, který ukazuje neplatný úmysl, je horší než prázdný.
- **Legenda** vpravo dole, jen k tomu, co se doopravdy kreslí: po přidání dvou barev jich je na
  obrázku pět a bez popisu se daly jen hádat. Je v PNG, ne ve stránce, aby platila i na uloženém
  obrázku; bez diakritiky, protože písmo bere Skia ze systému a na zařízení není jisté, že nějaký
  font „á" má.
- ✅ **Ověřeno za skutečné jízdy** (simulace, mise Track, `OSM/Hviezdoslavova.osm`): obrázky
  [detail 40 m](media/headless-plan-view-20260912.png) a
  [přehled 200 m](media/headless-plan-view-prehled-20260912.png). ⚠️ **Na HW to neběželo.**
- **Testy:** 4 nové v `PlanViewRendererTests` (odstíny, jednouzlový plán se nekreslí, legenda jen
  k nakreslenému) a 2 v `WebPreviewServerTests` (celá cesta zpráva → PNG, a že se z trasy berou
  jen hrany `Path`).
- **Odkazy:** `Src/ARBot.Common/Rendering/PlanViewRenderer.cs`, `Src/ARBot.Runtime/Web/WebStatus.cs`,
  [headless.md](headless.md#co-se-na-půdorysu-kreslí-a-proč-zrovna-v-tomhle-pořadí).

**Výpadek levé kamery za jízdy rozebrán — a příčina je poprvé ZMĚŘENÁ, ne odvozená.** Záznam
`records/test/20260912-125851.rec` (mise Track) plus `dmesg` a `journalctl` z Orange Pi.

- **Řetěz:** zamrzla **hloubka** (barva chodila dál) → hlídka zbourala pipeline → o 3 s později si
  jádro vzalo kameru zpátky pod **`uvcvideo`** → `QueryDevices` házelo „failed to set power state"
  **300× / 343 s** až do restartu služby. Zařízení bylo přitom **zdravé** — v `dmesg` o něm za
  celou dobu ani řádka, druhá D435 a T265 jely bez přerušení.
- ✅ **Kamera se zasekla znovu při psaní rozboru, takže šlo LÉČBU VYZKOUŠET NA ŽIVÉ PORUŠE** —
  a obě přímé léčby **selhaly**: reset USB portu (`USBDEVFS_RESET`, bez rootu) i odpojení
  `uvcvideo` ze všech pěti rozhraní. `QueryDevices` házelo tutéž chybu dál. Přitom **jiný proces
  všech pět rozhraní zabral bez problému** — zařízení je tedy volné a zdravé.
- ⚠️ **Tím padla i moje první diagnóza.** Vypadalo to na `uvcvideo`, který si po zbourání pipeline
  vezme kameru zpět; je to ale **následek, ne příčina**. Zaseknutý je **náš proces** (vnitřní stav
  librealsense/libusb), a na ten se zvenčí nedosáhne — proto pomůže jen restart služby. Jediný
  zbylý kandidát na léčbu je **recyklace sdíleného `Context`**, tedy restart vizuální cesty uvnitř
  procesu.
- ⚠️ **Autorova vzpomínka byla obráceně** („vypadla RGB, hloubka jela"): zamrzla hloubka a barva
  jela. Z indexu záznamu je vidět, že po 13:03:36 nepřišel z Left **ani jeden** snímek — barvu
  zabilo až naše vlastní zbourání pipeline.
- **Dopad na řízení:** robot dojel po jedné kameře, `LocalPlanMsg` z 17,7 na 9,4 Hz.
- **Jak často:** 82 zamrznutí streamu v journalu, většina se sama zotaví za 2–13 s; slepá ulička
  je vzácná, ale dlouhá (T265 jednou 31 min).
- **Zbývá:** naimplementovat recyklaci kontextu. Žebříček (včetně dvou vyškrtnutých, změřeně
  nefunkčních cest) je v [hardware.md](hardware.md); **v kódu zatím není nic**.
- **Stav zařízení po pokusech:** `uvcvideo` vrácen zpět na všechna rozhraní, dočasné skripty
  z `/tmp` smazány. Levá kamera zůstala zaseknutá — probere ji až restart služby.
- **Odkazy:** [hardware.md](hardware.md), `Src/ARBot.HALArmbian/Devices/Camera/D435Camera.cs`,
  `Src/ARBot.HALArmbian/Devices/Camera/RealSenseShared.cs`.

---

## 2026-09-11

**Kalibrace magnetometru nasazena na robota** (na pokyn autora). Dvanáctka z 10. 9.
(`20260910-170809.rec`) je zapsaná v registru 23 a uložená do flash; služba běží. Kód se nakonec
**nezměnil**, ale cesta k tomu zjištění byla klikatá a je z ní víc poučení než z výsledku.

- **Hotovo — zápis** přes `deploy/vnrestore.sh --magcal <12 čísel>` (volba z 10. 9.), ověřený
  zpětným čtením. Před zápisem byl registr 23 vymazaný, registr 35 na `Absolute` a rámce v pořádku.
- ⚠️ **Registr 21 měl tovární `|B|` = 0,4818 G a registr 83 samé nuly** — robot byl uvnitř bez GPS
  fixu, takže `magmodel=` neměl podle čeho model pole zapsat. Čísla jsou normovaná na 0,4897 G
  (WMM), tedy na stav **venku po prvním fixu**; do té doby je reference o 1,6 % jinde.
- **Hotovo — konvence registru 23 je nově ZMĚŘENÁ, ne vyložená z ICD.** VN aplikuje `C·(m − b)`,
  tedy **tentýž vzorec** jako náš `Apply`, a `B` se zapisuje přímo. Drží to nové testy
  `MagCalVnBiasTests`. Tabulka měření a obě pasti: [decisions.md](decisions.md).
- ⚠️ **Dvakrát jsem se přitom spletl a dvakrát to stálo zbytečný zápis do senzoru.** Obojí je
  zapsané, protože past je v obou případech obecná:
  - **Jedna osa nestačí.** Bias `(0,2; 0; 0)` posune výstup o **+0,199 G**, ale `(0; 0,2; 0)`
    o **−0,202 G** — znaménko se liší podle osy, protože mezi kompenzací a výstupem leží
    **registr 26** (`diag(−1, 1, −1)`). Z osy X samotné vyjde „VN bias přičítá", což je opak
    pravdy, a vede to k „opravě" správného kódu na `−C·B`.
  - **Jednotková matice nerozliší `C·m − b` od `C·(m − b)`.** Rozhodlo teprve měření
    s `C[1,1] = 1,5`: posun **−0,304 G** sedí na `−C·b` (−0,30), ne na `−b` (−0,20).
- ✅ **Vzorec potvrzen i z ICD** (autor dohledal VN100 ICD v3.1.0.0, lokálně v `doc/Vectornav/`):
  `CalibratedMag = C · (MeasuredMag − B)`. **Měření a dokument se shodují.**
- ⚠️⚠️ **Registr 54 nedává surové pole, a je to v ROZPORU s ICD** — ten ho uvádí jako
  nekompenzovaná měření (proti registru **20 „Compensated IMU"**). Na našem senzoru se ale mění
  podle registru 23 **stejně jako 20**: při biasu `(0,3; 0; 0)` se oba posunuly o **+0,30 G**
  (změřeno dvakrát nezávisle). Surové se dostane jedině dočasným zápisem identity. Rozpor není
  vysvětlený; do té doby platí měření.
- ⚠️ **Naléhavý důsledek: je `UncompMag` v BINÁRNÍM výstupu taky kompenzovaný?** Na tom stojí
  offline kalibrace (`MagnetometerRaw` → fit). Do dneška to nevadilo, protože registr 23 byl
  prázdný; **teď v něm kalibrace je**, takže příští `mission=magcal` může běžet nad už
  kompenzovanými daty. Měří se to krátkým záznamem: `Magnetometer` proti `MagnetometerRaw`.
- ⚠️ **Dvě čtení magnetometru se smí porovnávat jen z téhož okamžiku**, a **uvnitř budovy se
  kalibrace ověřit nedá**: `|B|` surové se na stojícím robotu změnilo z 0,465 na 0,587 G během
  pár minut. První (chybný) výklad vznikl právě porovnáním registrů 27 a 54 s odstupem minut.
- ⚠️ **End-to-end test v simulaci tuhle třídu vady chytit nemůže**, ačkoli se o něm psalo jako
  o „jediné kontrole, která chytí obrácenou inverzi": kontroluje náš fit proti vloženému železu,
  ale `VirtualMagCalControl` registr 23 jen uloží do paměti a nikdy ho neaplikuje. Smyčka
  fit → registr → senzor → pole tam uzavřená není — **otevřený úkol**.
- **Ověřeno:** 55 testů `Calibration` (3 nové), build řešení. ⚠️ **Na robotu je kalibrace zapsaná,
  ale NEOVĚŘENÁ** — uvnitř to nejde. **Další krok: projet venku smyčku a změřit
  `ARBot.Analyze vn100`** (`IMU yaw − GPS kurz`) proti akceptačním kritériím fáze 1. Po zapnutí
  počítej s ~2–3 minutami, než se kurz dotáhne.
- ✅ **RÁMEC ZMĚŘEN — a byla to skutečná vada** (po dotazu „jak ověřit kalibraci"; je to úroveň 1
  toho postupu). Bias se do registru zapisoval **ve špatném rámci**: registr 23 se aplikuje před
  registrem 26, fit běží až za ním a za převodem FRD→FLU, mezi nimi je `diag(−1, −1, +1)`.
  Změřeno čistým biasem `+0,25` po osách (posun výstupu **+0,251 / −0,250 / +0,249**, křížové
  členy pod 0,002 G); odvození z kódu dalo tutéž diagonálu. `ToVnwrg23()` teď počítá
  `C_s = T·C·T`, `b_s = T·B` a je ověřeno numericky, že čidlo pak dá **na 0,0** totéž co `Apply`.
  ⚠️ **Bez toho měl bias v X a Y obrácené znaménko**, tedy offset se **přičítal** — o 0,22 G
  vodorovně, víc než vodorovná složka pole. **V tom stavu byla kalibrace pár hodin na robotu**;
  opravená je zapsaná včetně flash. Hlídají to dva nové testy.
- **Dvanáctka v dokumentaci se tím změnila** (`deploy/README.md`, plán) — ta starší má obrácená
  znaménka v X, Y a u mimodiagonálních členů se Z.
- **Odkazy:** `MagCalResult.ToVnwrg23`, `MagCalVnBiasTests`, `deploy/vnrestore.sh`,
  [decisions.md](decisions.md), [plan-vn100-kalibrace.md](plan-vn100-kalibrace.md),
  [deploy/README.md](../deploy/README.md).

**Výpadky kamer za provozu: rešerše místo kódu.** Autor přinesl otázku, jestli je odmlčení D435/T265
za provozu někde zdokumentované a jestli na to existuje řešení. **Žádná změna kódu** — celý den je
rozbor a jeho zápis.

- **Hotovo — rešerše:** je to cizí, dobře zdokumentovaný a **Intelem nevyřešený** problém
  ([#9191](https://github.com/IntelRealSense/librealsense/issues/9191) je otevřená, bez root cause).
  Naše léčba (detekce + zbourání pipeline + reconnect) je přesně to, k čemu ve vláknech všichni
  dojdou. Zápis: [hardware.md](hardware.md#výpadky-kamer-za-provozu--rozbor-11-9-2026-neověřeno-na-hw).
- **Hotovo — nejsilnější stopa je naše vlastní a ležela nevyužitá:** 1. 9. 2026 se změřilo, že po
  přidání T265 vyskočí `CLEAR_HALT` **z 1 na ~72**. Tehdy se to zapsalo jako „zhorší, ale nezasekne"
  a dál se s tím nic nedělalo — `USBDEVFS_CLEAR_HALT` je přitom **dmesg podpis** poruchy z #9191/#5412
  a ta samá hláška je u nás v dmesg z 31. 8. u zaseknuté pravé D435. Souběh s T265 tedy tutéž třídu
  chyby zmnožuje 72×.
- **Hotovo — dva podezřelí vyloučeni výpočtem:** propustnost (640×480 RGB + 480×270 hloubka @30 fps
  = ~420–570 Mbps pro obě kamery, tj. 13–18 % USB3 — Intelí varování o sdíleném řadiči na naše
  rozlišení nedosáhne) a **VN100 + GPS na témž hubu** (USB2 zařízení jdou na USB3 hubu přes
  transaction translator, po jiných vodičích než SuperSpeed; a je to ~9 kB/s).
- **Hotovo — opraven fakt, na kterém stálo rozhodování o verzi.**
  `build-and-platforms.md` tvrdil „T265 odebrán ve 2.50+" s otevřenou otázkou, jestli ho 2.53
  obslouží. Obojí špatně: `v2.53.1` má `src/tm2`, `BUILD_WITH_TM2` default `ON`, odebráno až
  ve **2.54.1** — a na zařízení T265 3. 9. nabootovala. Pravda o 2.50 je jiná: poslední
  **validovaná** verze. Sedíme tedy na stropu, nahoru ani dolů nemá smysl.
- **Hotovo — padl omyl „z RSUSB nemůžeme kvůli T265".** T265 není UVC zařízení, jde přes `src/tm2`
  nad libusb v **obou** backendech; `FORCE_RSUSB_BACKEND` řídí jen UVC cestu, tedy D435. Přechod na
  kernel backend by tedy T265 nevzal. ⚠️ Ověřeno ze struktury zdrojáků, **ne buildem**.
- **Rozhodnutí:** do vyjasnění dvou měření u robota se nesahá ani na backend, ani na verzi SDK —
  viz [decisions.md](decisions.md), 11. 9. 2026.
- **Rozpracováno / další krok — u robota, jako první:** (1) `lsusb -t`, jestli T265 sdílí řadič
  s hubem („samostatný port" ≠ samostatný řadič, každý USB3 port RK3588 má USB2 companion);
  (2) běh bez T265 se sledováním `CLEAR_HALT` proti referenci 1 / ~72. Teprve pak cokoli dalšího.
- **Hotovo — driver hlásí typ USB linky** (na pokyn autora, jediná změna kódu za den).
  `UsbLinkCheck` v `ARBot.HAL` (sdílené a otestované, jako `StreamFreezeWatch`), napojeno v obou
  kopiích `D435Camera`. Za „pipeline pripojena" přibude `USB 3.2`; na USB 2.0 **varování i s léčbou**
  (fyzický replug) — protože se tam hloubka a barva pro dvě kamery nevejdou. Neznámá hodnota
  **není poplach** (librealsense ji u některých zařízení nehlásí). Čtení je v `try`, aby
  diagnostika nemohla shodit připojení — poučení z 6. 9., kdy hlídka zamrzlého streamu shodila
  každý grab. **14 testů, celá sada HAL 105 zelených, staví x64 i OrangePI; na HW neběželo.**
- **Odkazy:** [hardware.md](hardware.md), [build-and-platforms.md](build-and-platforms.md),
  [decisions.md](decisions.md), [OrangePi5Ultra/POSTUP.md](../OrangePi5Ultra/POSTUP.md).

## 2026-09-10

**Zobrazení pravděpodobnosti cesty: 128×128 nesedělo na snímek.** Nahlásil autor při prohlížení
okna *Obrázky* („probability jsou čtvercové, ale reálně pokrývají celý barevný obrázek"). Síť počítá
ve 128×128 a pokrývá celých 640×480 — to je záměr a replika tréninku, jen se podle toho nekreslilo.

- **Vada 1 — overlay nesedí na podkladu.** Oba `Image` měly `Stretch="Uniform"`, které drží poměr
  stran **každého zvlášť**, takže podklad 4:3 a probability 1:1 dostaly různé měřítko i vycentrování:
  overlay kryl jen **prostřední 75 % šířky** obrazu. ⚠️ Samotné přepnutí na `Fill` to neopraví —
  natáhlo by overlay i na prázdno, které si podklad nechal po letterboxu. Léčba je **`Viewbox`
  s poměrem stran SCÉNY** a vnitřní `Grid` o jejích rozměrech, do kterého se oba obrázky kreslí
  `Fill`.
- **Vada 2 — odečet pod kurzorem, samostatná a stretchem neopravitelná.** Souřadnice se počítaly
  v pixelech **podkladu** (0–639, 0–479) a beze změny šly i overlayi 128×128, kde test
  `x >= layer.Width` vrátil null. Hodnota `p` se proto hlásila **jen v levém horním rohu 128×128 px**
  a i tam pro jiný bod scény (vodorovně 5×, svisle 3,75× vedle).
- **Léčba je jedna věc na dvou místech:** `ImageLayer` nese vedle vlastního rozlišení i
  **`SceneWidth`/`SceneHeight`** (co vrstva pokrývá; `0` = vlastní rozměr, tedy samostatný blob bez
  známého zdroje) a **`TryPixel`** škáluje **každou osu zvlášť** — táž konvence, jakou už měly
  `OccupancyIntegrator` (`probScaleX`/`probScaleY`) a `PathEdgeFinderItem`. **Řídicí cesta byla
  v pořádku**, zkreslení bylo jen v zobrazení. Kurzor teď obsluhuje vnitřní `Grid`, takže poloha
  z `e.GetPosition` **jsou** scénové pixely a code-behind nepřepočítává nic.
- **Vedlejší nález — webový náhled** (`?layer=prob`) měl tutéž třídu vady: JPEG šel v nativních
  128×128 a stránka s `img{width:100%}` vzala výšku z poměru souboru, takže byla scéna svisle
  natažená o třetinu. Pravděpodobnost se teď do rozměru barevného snímku **natáhne v obsluze
  požadavku** — pro řízení se dál čte nativní.
- **Popiska panelu hlásí `128×128 → 640×480`**, když se rozlišení a scéna liší. Bez toho si člověk
  myslí, že pravděpodobnost je snímek 128×128.
- **Ověřeno:** build celého řešení, testy 1384 (Common, z toho 7 nových) + 102 (Runtime, 3 nové)
  + 91 (HAL). **A za běhu**, ne jen unit testy: `selftest=true st_shot=true open=images virtualhw=true
  backproject=nn` — overlay leží na celém snímku ve správném poměru a popiska hlásí natažení
  ([obrázek](media/images-prob-overlay-20260910.png)). ⚠️ Kurzor za běhu proklikaný **není** (snímek
  myš neukáže), krytý je unit testy `TryPixel`. ⚠️ Webový náhled ověřen jen testem rozměru JPEG,
  na zařízení neběžel.
- ⚠️ **Změna chování u overlaye s jinou scénou než podklad** (grid sjízdnosti nad barevným
  podkladem, když má hloubka jiné rozlišení): natáhne se do scény podkladu, dřív se vycentroval
  s vlastním poměrem.
- **Odkazy:** `ImageLayer`, `MessageImageLayers`, `ImageDocument`, `ImageDocumentView`,
  `WebStatus.RenderCameraJpeg`, [Src/ARBot/Views/README.md](../Src/ARBot/Views/README.md).

**Kalibrace magnetometru: co našel první výjezd do terénu.** Autor zkusil `mission=magcal` na
robotu a **nedovedl ji do konce** — hlášky o azimutech i o náklonech zmizely, podmíněnost byla
~80 při prahu 10⁴, a stránka přesto pořád radila „otáčej dál". Z toho vyšly tři vady a jejich
opravy. Podrobně
[plan-vn100-kalibrace.md](plan-vn100-kalibrace.md#fáze-1b--co-našel-první-výjezd-10-9-2026).

- **Přečtena dokumentace VN100** (autor ji dal lokálně do `doc/Vectornav/`: TN002 kalibrace,
  TN004 rámce, ICD, manuál, datasheet). ⚠️ **Do repozitáře se NEcommitovala** — nese patičku
  *Proprietary & Confidential* a repozitář je veřejný; závěry jsou proto citované s číslem
  kapitoly, aby šly ověřit i bez těch souborů. Potvrdila konvenci registru 23 (ICD rov. 3.1 = náš
  `MagCalResult.Apply`), tvar verdiktu (pokrytí zvlášť, zbytky zvlášť) i to, že `ApplyCompensation
  = 1` znamená **Disable**, ne „true" (ICD tab. 3.57: Disable = 1, Enable = 3). **Našla ale dvě
  vady v našem zacházení s registrem 44** — obě opraveny:
  - **Nedělal se `Reset` před `Run`.** TN002 kap. 4.1 to má jako krok 1 a ICD říká proč: přechod
    Run → Off řešení **nemaže**. Registr 47 přitom bereme jako *nezávislou* kontrolu našeho
    proložení — bez resetu by v něm bylo řešení z minulé mise.
  - ⚠️ **Nedokončená mise nechala senzor v `Run`.** TN002 kap. 5.2 uvádí Mode = Run přímo mezi
    **příčinami ujíždějícího kurzu**. Vypínalo se jen po úspěšném zápisu — takže mise ukončená
    bez zápisu, tedy **přesně to, co se dnes v poli stalo**, senzor v Run nechala. Teď to řeší
    `MagCalMission.Stop()`.
- ⚠️ **Opraveno tvrzení v [imu-and-frames.md](imu-and-frames.md): „VPE se táhne za vlastním polem
  206 s, to kalibrace neopraví" bylo NEPODLOŽENÉ.** Manuál kap. 3.3.5 říká o Absolute Mode opak
  („causing the magnetic-based yaw to **slew over** to an erroneous heading estimate" při
  dlouhodobé poruše — a nezkalibrované tvrdé železo 0,28 G taková porucha je) a výslovně varuje,
  že bez platné HSI kalibrace *„the behavior of these heading modes… may not operate as
  expected"*. K tomu má registr 35 dvě **zapnuté** adaptivní vrstvy (`vnrestore.sh` píše
  `35,1,0,1,1`), o kterých manuál píše, že filtrování *„will inherently add some delay"* a ladění
  odhaduje nejistotu *„over an extended period of time"*. Kandidáti jsou tedy tři a dva z nich
  kalibrace odstraní. Pořadí kroků se nemění, ale „samostatná vada" neplatí, dokud se `K`
  nepřeměří. Levný rozhodovací pokus: `$VNWRG,35,1,0,0,0`.
- **Nálezy, které se NEimplementovaly** (jsou v plánu jako možnosti): VN umí **2D kalibraci**
  z pouhé rotace na rovině, pokud platforma zůstane do 5–10° od vodorovné — náš 3D fit to
  neumí a byla by to samostatná úloha; jejich profil pro 3D je **šest otáček kolem různých os**,
  psaný pro senzor v ruce, takže naše „rovina + dva protilehlé náklony" je vědomě jen náhražka;
  a existuje příkaz **Known Magnetic Disturbance** pro známé rušení od motorů.

- **Hotovo — proložení samotné KOULE** (`MagCalFit.TryFitSphere`, jen tvrdé železo). Odpovídá na
  otázku, kterou elipsoida položit neumí: *leží ta data vůbec na nějaké kouli?* Když ano a
  elipsoida přesto nejde, chybí **jen náklon**; když ne, **měnilo se během měření pole** a žádné
  otáčení to nespraví. Verdikt tím přestal být diagnóza a každá větev končí pokynem.
- ⚠️ **Měření hned našlo past, kterou návrh neměl:** rovinná rotace s měkkým železem projde
  podmíněností (538) **i** zbytkem (`sd|B|` = 0,0000) a vrátí bias vedle o **476 787 G** —
  proložením rovinné elipsy je koule o poloměru v řádu 10⁶ a normalizace tím poloměrem srovná
  zbytek k nule. Musela přibýt **třetí brána na velikost měřítka**.
- **Hotovo — zápis jen tvrdého železa** (`WriteHardIronOnly`, `POST /magcal/writehardiron`), aby
  se obsluha nevracela z pole s prázdnou. ⚠️ **Je to půlka práce a čísla to říkají:** odstraní se
  100 % tvrdého železa bez měkkého, 92 % při mírném, **80 %** při tom z referenčního exportu, ale
  jen **38 %** při patologickém. Viz [decisions.md](decisions.md).
- **Hotovo — mřížka pokrytí 24 × 5 místo půdorysu.** Řádek = poloha robota, sloupec = azimut,
  modrý rámeček = kde robot právě je. ⚠️ **Původní nápad (Mercator přes celý směr pole, 24 × 24)
  neprošel fyzikou:** při náklonech do 30° je dosažitelná jen ~pětina koule, takže by mapa byla
  trvale ze čtyř pětin červená. Druhá osa je proto **pět poloh robota**.
- **Hotovo — velikost odklonu pryč z klíče skupin.** Ruční náklon velikost neudrží (22° a 34°
  padly do různých skupin, každá poloprázdná) — přesně to obsluha v poli viděla jako „hláška
  zmizela a nic se nehnulo". Brána tím **neslábne**. Při tom se posunuly sektory o půl šířky
  (aby osy robota ležely v jejich středu) a pokyn teď **pojmenuje stranu** místo „podlož aspoň
  o 15°" člověku, který robota drží nakloněný o 34°.
- **Hotovo — `MagCalMsg` verze 2** (mřížka, aktuální buňka, čísla z koule); verze 1 se čte dál
  s prázdnou mřížkou. `ARBot.Analyze magcal` má nový blok „2) PROLOZENI KOULE".
- **Ověřeno:** 1552 testů (Common 1362, Runtime 99, HAL 91), z toho 12 nových na tuhle změnu.
  Stránka **proklikaná v prohlížeči** proti kanovanému stavu (rozdělané pokrytí i `HOTOVO`) —
  mapa se kreslí, půdorys se skrývá, částečné tlačítko se ukazuje jen když plná kalibrace nejde,
  v konzoli žádná chyba JS.
- ⚠️ **Na skutečném senzoru neběželo NIC z toho** — ani mapa, ani částečný zápis do flash.
  V simulaci to nešlo projít celé: otáčení rukou (`HandSpinRadPerSec`) jde nastavit jen z panelu
  Avalonie, ne z příkazové řádky, takže headless běh mřížku nenaplní.
- ✅ **Ranní záznam (`20260910-063617.rec`) je na disku a potvrdil hypotézu:** podmíněnost 79,9,
  vlastní čísla `A` **[−0,634; 0,046; 0,178]** — hyperboloid, ne elipsoida. `MagCalFit.TryFit`
  má nové přetížení s `out string duvod` (která ze tří bran za podmíněností spadla) a report ho
  tiskne; do té doby bylo jen `false`.
- **Druhý výjezd týž den odpoledne (`20260910-170809.rec`) — rozbor na pokyn autora** („prošel
  jsem všechna pole, podmíněnost jen 170, plná kalibrace nedostupná"). ⚠️ **Elipsoida se
  proložila** (podmíněnost 134,6; `sd|B|` 2 mG; půlky 0,63°; koule 2,9 mG = pole konzistentní),
  **verdikt shodil jediný práh: `sd(sklonu)` 2,09° proti 0,5°** — a ten neměří magnetometr, ale
  **akcelerometr**: rozptyl roste s dynamikou otáčení rukou (1,1° u klidných vzorků → 4,2° při
  `|acc|` 5–10 % mimo klid), **podlaha v úplném klidu je 0,42–0,46°**, a akcelerometr má
  **bias +0,27 m/s² v Z** (koule přes 9 583 klidných vzorků; známé „+7 %" je tedy měřítko +4,3 %
  plus bias, NE izotropní), který sám natočí svislici při náklonu 30–40° o ~1° — velikost
  rozdílů sklonu mezi řádky náklonu. Verdikt byl přitom znovu diagnóza bez pokynu a stránka
  nabídla jen horší výsledek (koule), než který odmítla. „170" = podmíněnost v 91. s, když vznikla
  třetí náklonová skupina. Slabé místo výsledku je `z` (půlky: `b_z` 0,063 vs 0,018 G).
  `ARBot.Analyze magcal` má nové bloky **7) ROZBOR SKLONU** (klidné vzorky, po řádcích,
  po azimutech, akcelerometr jako koule) a **8) PRŮBĚH V POLI** (řádek při každé změně verdiktu).
  Detail a **návrh úprav (neimplementováno, čeká na autora)**:
  [plan-vn100-kalibrace.md](plan-vn100-kalibrace.md#fáze-1c--co-našel-druhý-výjezd-10-9-2026-odpoledne-20260910-170809rec).
- **Ověřeno:** build `ARBot.Analyze` (Release x64), 38 testů `Calibration` v Common prošlo.
  Změny v `Common` jsou jen přidané přetížení a zveřejněný `MagCalCoverage.RowOf`.
- **Rozhodnutí (večer): rozptyl sklonu z brány VYŘAZEN**, jen diagnostika — viz
  [decisions.md](decisions.md). `Usable` a verdikt v `MagCalCollector` i offline verdikt
  v reportu už ho neznají; zbývající větev `sd(|B|)` končí pokynem. Nový test
  `HlucnyAkcelerometr_NeshodiKalibraci_SklonNeniBrana` (39 testů `Calibration` prošlo).
  Kalibrace z odpoledního záznamu je podle nových pravidel **POUZITELNÁ** — report to říká,
  v záznamu zůstává historický verdikt z pole. ⚠️ Na robotu s novým kódem zatím neběželo.
- **Kalibrace se zapíše ze záznamu, bez dalšího výjezdu** (připomněl autor): report s
  `--bref=0.4897` (registr 21 senzoru po `magmodel=`) dá 12 čísel za `VNWRG,23` a nová volba
  `deploy/vnrestore.sh --magcal <čísla>` je zapíše i do flash. Čísla i postup jsou v plánu
  (fáze 1c) a v [deploy/README.md](../deploy/README.md). ⚠️ **Nezapsáno** — ruční krok autora;
  skript na senzoru s touhle volbou neběžel (jen `bash -n` a kontrola tvaru argumentu).
- **Rozpracováno / další krok:** zapsat kalibraci (`--magcal`), počkat ~2–3 minuty na dotažení
  kurzu, projet smyčku a změřit `ARBot.Analyze vn100` proti akceptačním kritériím fáze 1.
  Otevřené: shoda půlek v `z` do verdiktu; **kalibrace akcelerometru** (bias 0,27 m/s² v Z,
  registr 25) jako samostatný úkol, viz [imu-and-frames.md](imu-and-frames.md).
- **Rozhodnutí:** tři, viz [decisions.md](decisions.md) — částečný zápis, klíčování pokrytí
  směrem místo velikostí, a mapa jako 24 × 5 poloh místo Mercatoru koule.
- **Odkazy:** `MagCalFit`, `MagCalCoverage`, `MagCalCollector`, `MagCalMission`, `MagCalMsg`,
  `WebStatus`, `WebPreviewServer`, `MagCalReport`,
  [plan-vn100-kalibrace.md](plan-vn100-kalibrace.md),
  [plan-vn100-kalibrace-kroky.md](plan-vn100-kalibrace-kroky.md).

---

## 2026-09-09

- **Rozbor Model61.1 a trénovacího notebooku** (zadání: co by šlo vylepšit, jaké jsou známé chyby,
  ověřit mrtvé neurony). Nic se nepřetrénovávalo — všechno je měření nad `Model61.1_float.onnx`
  a `models/testset`. Detaily: [semantic-segmentation.md](semantic-segmentation.md).
- **Hotovo — hlavní nález: polovina výpočtu modelu je zbytečná.** `112,5 → 57,2 MMAC (−49 %)`
  u Model61.1 a `3 837 → 2 125 (−45 %)` u Model96.2, při **nezměněném rozhodnutí na všech
  819 200 pixelech** sady (max rozdíl pravděpodobnosti 1,2 × 10⁻⁶ = šum float32). Dvě exaktní
  úpravy grafu: Conv 1×1 komutuje s nearest-`Resize` (spočítá se před zvětšením, 4× menší obraz)
  a dvě sousední Conv 1×1 bez nelinearity mezi nimi se slučují. Příčina je v architektuře —
  `GenericModel20` staví MobileNetV2 blok **bez residuálu** a s `expansion=1`, takže lineární
  bottleneck už nemá s čím sousedit a spojí se s `expand` dalšího bloku. Čas na Windows/ORT
  `3,29 → 2,09 ms` (Model96.2 `62,7 → 38,0 ms`). Nástroj: nový
  [`models/onnxopt.py`](../models/onnxopt.py) s `--check`, který ověřuje **shodu rozhodnutí**,
  ne shodu čísel.
- **Hotovo — mrtvé neurony ověřeny:** 28 ze 4 016 ReLU kanálů (0,70 %) je vždy nulových;
  prořezáním by se ušetřilo 1,7 % MMAC, tedy nic. Rozložení je ale výmluvné — v encoderu nula,
  v nejužších blocích dekodéru **3 z 16 (19 %)**. Silnější je redundance živých kanálů: z 16
  vstupů `final_conv` **stačí jeden** (ablace: 88,20 → 88,18 %), protože jsou to kopie téhož
  signálu (|r| p50 0,98, 97,2 % rozptylu v 1. hlavní komponentě). Bloky samotné odstranit
  **nelze** — zkusilo se, model se rozpadne na 13,6 %.
- **Hotovo — postprocessing přeměřen:** softmax místo normalizace součtem nedá nic (+0,02 p. b.),
  **flip-TTA je zamítnutá** (+0,07 p. b. za dvojnásobek ceny), práh 0,40 dá +0,45 p. b. přesnosti,
  **ale zhorší** falešně přidanou cestu ze 7,45 na 10,38 % — je to volba provozního bodu, ne
  oprava. Navíc změřeno, že hodnota, kterou occupancy fúze bere jako důvěru, **není kalibrovaná**
  (v pásmu 0,20–0,30 model tvrdí 26 %, cesta tam je v 1,6 % případů).
- **Hotovo — chyby v notebooku sepsané** (přečteno všech 76 cel): `sigmoid` + SCC (Keras to tiše
  srovná logaritmem), **validační sada = testovací sada** (0,9546 je výběrové maximum přes ~1000
  epoch, ne nezávislý odhad), dropout 0,2 uvnitř každého MobileNet bloku, `random_contrast`
  jen do 1,0, nearest resize obrázků. Plus latentní pasti: **`GenericModel25` je definovaný
  dvakrát s různými signaturami** (záleží na pořadí spuštění cel), QAT cela má `from_logits=True`
  nad sigmoidou, `SaveDataSet` prohání data `array_to_img`, který normalizuje rozsah — maska
  „všechno je cesta" z toho vyjde jako „nic není cesta".
- **Hotovo — optimalizovaný graf změřen měřidlem v repu** (`ARBot.Analyze backproject --truth`,
  x64 Release): **celý report je proti zdrojovému modelu shodný znak po znaku** — souhrn,
  všech 50 řádků per snímek i rozptylové percentily (Model61.1 88,16 % / IoU 0,844;
  Model96.2 95,35 % / IoU 0,935). Totéž nad **záznamem**, tedy nad jinými daty než testset.
  Čas celého převodu barva → pravděpodobnost: Model61.1 `3,614 → 2,423 ms` (−33 %),
  Model96.2 `62,4 → 37,8 ms` (−39 %); pro kontext int8 3,620 ms a histogram ~2,9 ms.
  ⚠️ Absolutně to **nejde srovnávat** s dřívějšími 11,3 / 6,9 / 8,0 ms ze 7. 9. (jiný stroj
  a záznam, dnes 3× nižší), relativní pořadí ale drží.
- **Mimochodem se našla nesrovnalost u Model96.2:** `Model96.2.onnx` (z `.tflite`) dává
  **96,80 %**, kdežto `Model96.2_float.onnx` (z `.h5`) jen **95,35 %** — a **jsou to jiné váhy,
  ne jiný převod** (dvě vrstvy, které jsou ve float v obou, se liší o 4,2 %). `.h5` v repu nese
  v názvu 0,9643, notebook u Model96.2 uvádí 0,9682, takže **lepší checkpoint v repu jako `.h5`
  není**. ⚠️ Tím vzniká otevřená otázka k NPU: dokumentace vede `_float.onnx` jako zdroj
  `Model96.2.rknn`, ale ta RKNN varianta má naměřeno 96,66 %, což je **víc než její údajný
  zdroj** — fp16 kvantizace model zlepšit nemůže. Bez Pi se to odsud nerozhodne.
- **Hotovo — nálezy promítnuté do notebooku** (`Src/Colab/SemanticSegmentation.ipynb`), každá
  změna s komentářem, proč to byla chyba; výstupy změněných cel smazané, u ostatních zachované.
  Opraveno: `random_contrast` do 1,2, obraz se zmenšuje `area` místo `nearest` (label zůstává
  `nearest`), **validace oddělená od testovací sady** (nová `fnVal` vyčleněná z tréninku
  s pevným seedem; `fnTest` se **nemění**, visí na něm `models/testset`), `SaveTFLite` float
  větev bez `Optimize.DEFAULT` a s pevným vstupním tvarem, `SaveDataSet` bez `array_to_img`,
  dvojí `GenericModel25` → pozdější přejmenovaná na `GenericModel25b`, QAT `from_logits=False`,
  mrtvá větev v `display()`, cely 68–70.
- **`GenericModel20` zůstala nedotčená** (je to definice Model61.1, změnou by se přestal dát
  postavit) — opravy architektury jsou v nové **`GenericModel27`**: residuální `Add` kde to jde,
  `project` se vynechá tam, kde je redundantní, **`expand` v dekodéru před `UpSampling2D`**
  (komutuje s ním), softmax místo sigmoidy, dropout výchozí 0.
- **Ověřeno bez TensorFlow** (na Pythonu 3.13 nejde) mockem Kerasu, který sleduje tvary a sčítá
  násobení: na konfiguraci Model61.1 vrátí u `GenericModel20` **přesně 112,5 MMAC**, tedy
  skutečnou cenu modelu → jeho číslům lze věřit. `GenericModel27` s **toutéž** konfigurací dá
  **60,1 MMAC (−47 %)**, tedy těsně nad 57,2, na které jde srazit hotový model přes `onnxopt.py`.
  ⚠️ **Mock vyvrátil dvě věci, které jsem předtím napsal do dokumentace**: dropout vrstev je
  **77**, ne ~36, a **při dvou blocích na stupeň nevznikne v encoderu ani jeden residuál**
  (poslední blok má stride 2, první mění šířku) — všech 7 je v dekodéru; encoderové začnou
  vznikat teprve při třech blocích, což stojí +70 %. Obě místa v dokumentaci opravena.
  ⚠️ **Z `GenericModel27` nebyl natrénován žádný model** — `Model105.1` je zakomentované volání.
- **Hotovo — optimalizované modely jsou v `models/` a ve výchozí konfiguraci** (na pokyn autora):
  `nnmodel=` má nově default **`models/Model61.1_int8_deq_opt.onnx`** místo `Model61.1_int8.onnx`.
  Vybraný podle měření všech pěti variant, protože vychází nejlépe na obou osách: **1,73 / 1,90 /
  1,72 ms** (tři běhy) proti **3,61 / 3,76 / 3,88** u dřívějšího defaultu, tedy **−54 % času**,
  a přesnost **88,22 %** proti 88,23 %, což je v šumu. Varianta z `_int8_deq` je z obou
  optimalizovaných rychlejší **i** přesnější než ta z `_float` (88,16 %, 2,39 ms).
  Do `models/` přidané `Model61.1_int8_deq_opt.onnx`, `Model61.1_float_opt.onnx`
  a `Model96.2_float_opt.onnx` (poslední dva jako zdroj pro budoucí `.rknn`).
- **Kryté dvěma novými testy** (ne jen python skriptem): `VychoziModelZRegistruExistujeAJdeNacist`
  — chytí model zapomenutý v repu nebo v nasazení, což by se jinak poznalo teprve na robotu
  a vypadalo jako porucha kamery; přeskočí se jen když v `models/` nejsou modely vůbec, ale
  **chybějící default při existujících modelech je chyba**. A
  `OptimalizovanyModelRozhodujeStejneJakoZdrojovy` — porovná výchozí model se zdrojovým, takže
  regrese v `onnxopt.py` selže v testech, ne jako *tiše horší segmentace*; měří **shodu
  rozhodnutí**, ne shodu čísel (přeskládaná aritmetika má jiný zaokrouhlovací šum). Testy
  zelené: **1347** (Common) + 91 (HAL) + 95 (Runtime), build x64 všech projektů čistý.
- ⚠️ **Nález bez vysvětlení:** `_int8_deq_opt` je o **27 % rychlejší** než `_float_opt`, ačkoli
  mají po optimalizaci **týž graf** (122 uzlů, stejné typy, 57,2 MMAC) a liší se jen ve třech
  bias tenzorech (224 hodnot ze 436 tisíc). Reprodukovatelné přes tři běhy, takže to není šum;
  hypotéza na **denormalizovaná čísla je vyvrácená měřením** (nula denormálů v obou). Nechává se
  jako naměřený fakt, ne jako vysvětlené chování.
- **Rozpracováno / další krok — zapsané jako nedodělek** do
  [semantic-segmentation.md](semantic-segmentation.md#otevřené-otázky) (na pokyn autora, včetně
  konkrétních příkazů): **optimalizované modely přeložit do RKNN, změřit výkon na Pi a případně
  nastavit `npumodel=`** — dnešní `.rknn` je z neoptimalizovaného modelu, protože `onnxopt.py`
  pracuje nad `.onnx`. Tři kroky: převod `_float_opt` → `.rknn` (rknn-toolkit2, Linux; ⚠️ zdrojem
  **musí** být `_float_opt`, ne `_int8_deq_opt`), měření přesnosti **i** času na Pi (⚠️ přesnost
  **přeměřit, ne předpokládat** — sloučení vah zvětšuje jejich rozsah a ubírá zaokrouhlení, takže
  kvantizace se může chovat jinak oběma směry; a ⚠️ **kolik z −49 % NPU využije, se neví**, plánuje
  si sám), a **teprve při lepším výsledku** zápis do konfigurace. Nejvíc je v tom pro **Model96.2**
  (44 ms, půlí snímkovou frekvenci) — tam se ale musí nejdřív vyjasnit, ze kterého checkpointu
  dnešní `.rknn` vlastně vznikl, jinak by se srovnávaly dva různé modely.
- **Druhý otevřený bod:** ⚠️ **na ARM je nový `nnmodel=` nezměřený a tam bylo pořadí variant
  OBRÁCENÉ** (int8 10,2 ms proti 16,1 u floatu, kdežto na x86 int8 prohrával) — extrapolace říká
  ~7,7 ms, ale je to extrapolace. Riziko je malé (výchozí `backproject=` je `hist`, na zařízení
  se jede `npu`), přesto přeměřit.
- **Odkazy:** [`models/onnxopt.py`](../models/onnxopt.py), [`models/README.md`](../models/README.md),
  [semantic-segmentation.md](semantic-segmentation.md) (sekce „Polovina toho výpočtu je zbytečná",
  „Mrtvé neurony", „Změřeno, co se z postprocessingu dá vytěžit", „Co v tom notebooku nesedí").
- **Optimalizované modely ověřené na Orange Pi a přeložené do RKNN** (zadání: „ověřit optimalizované
  ONNX na Pi a přeložit RKNN a taky je ověřit"). Tím se **zavírá nedodělek z dnešního rána**.
  Souhrnná tabulka všech variant (čas na Pi, přesnost, IoU, precision/recall, FP/FN) je
  v [semantic-segmentation.md](semantic-segmentation.md#-optimalizovaný-graf-na-npu-změřeno-9-9-2026).
- **Hotovo — NPU: −17 % času při nezměněné přesnosti.** `Model61.1_opt.rknn` (převod
  `_float_opt.onnx` přes `onnx2rknn.py`) dá na Pi **2,72 proti 3,27 ms** a **87,70 proti 87,71 %**
  (IoU 0,838 v obou). Přesnost se **musela přeměřit, ne předpokládat** — sloučení vah zvětšuje
  jejich rozsah, takže kvantizace se mohla pohnout oběma směry; nepohnula se.
  ⚠️ **Z −49 % ubraných násobení NPU využilo jen třetinu.** Zisk z optimalizace se tedy mezi CPU
  a NPU nepřenáší — RKNN si plánuje sám a úzkým hrdlem nemusí být násobička.
- **Rozhodnutí autora: výchozí je rychlost.** `npumodel=` je nově `models/Model61.1_opt.rknn`
  (i v `config/pi-provoz.cfg`). Druhý kandidát `Model61.1_opt_fp16.rknn` stojí přesně tolik, co
  stál starý model (3,33 ms), ale dá přesnost CPU modelu (**88,19 %**, zamlčená cesta 4,19 místo
  4,80 %) — zaplatí se to o 0,13 p. b. horší falešně přidanou cestou, což je pro robota ta horší
  chyba. Zůstává v repu pro A/B.
- **Hotovo — CPU cesta na ARM přeměřena** (druhý dnešní otevřený bod): nový `nnmodel=` vyhrává
  i tam, ale **mnohem těsněji: 9,35 proti 10,18 ms (−8 %)**, kdežto na x86 to bylo −54 %.
  ⚠️ **Extrapolace z počtu násobení (~7,7 ms) byla mimo.** Přesnost vyšla na Pi na setinu procenta
  stejně jako na Windows.
- **Hotovo — záhada „z čeho vznikl `Model96.2.rknn`" vyřešená.** Vedl se jako převod
  z `Model96.2_float.onnx` (95,35 %), ale měl naměřeno 96,66 %, tedy **víc než jeho údajný zdroj**.
  Rozhodlo přímé měření: `Model96.2.onnx` (větev z `.tflite`, 96,80 %) převedený na fp16 `.rknn`
  dá **96,66 %** a soubor má **na bajt tutéž velikost** (2 326 752 B). Zdrojem je tedy `.tflite`
  větev; −0,14 p. b. je cena fp16. **Dokumentace vedla špatný zdroj, měření sedělo.**
- ⚠️ **A ten důsledek je nepříjemný: u Model96.2 je optimalizace NEVYUŽITELNÁ.** `onnxopt.py` nad
  `Model96.2.onnx` najde **nulu** — ten ONNX je z **dynamic-range kvantovaného** `.tflite`, takže
  váhy konvolucí sedí za `DequantizeLinear` a vzor „Conv 1×1 s vahami v inicializátoru" se na ně
  nechytí (z téhož důvodu čítač hlásí 10,5 místo 3 837 MMAC). Optimalizovat jde jen horší `.h5`
  větev, kde se za **−12 % času (43,2 → 38,2 ms) platí −1,31 p. b. přesnosti** — nevýhodná výměna,
  takže **Model96.2 zůstává beze změny**. Těch −45 % půjde vytěžit teprve s float checkpointem
  těch lepších vah. ⚠️ **int8 ho pořád rozbíjí**, jen míň nápadně: 67,5 % místo dřívějších 37,8 %,
  ale precision 0,684 při recall 0,977 znamená „skoro všechno je cesta".
- **A/B za běhu runtime: dvakrát po 90 s, a rozdíl v něm vidět NENÍ.** Rozptyl `compute_ms` mezi
  běhy (±1,5 ms) je větší než celý očekávaný zisk (0,55 ms), takže tohle měření rozdíl neprokáže
  ani nevyvrátí — dokazuje jen, že model v runtime naběhne, obě D435 na něm jedou a nic
  neregreduje. Číslo o inferenci dává řízené offline měření. **Uvádět odsud „−0,5 ms i v runtime"
  by bylo přečtení šumu.** ⚠️ Vedlejší pozorování: snímková frekvence vyšla **21–22 sn/s proti 29
  ze 7. 9.** u **všech** variant včetně staré, při `compute_ms` 8,5 ms — kamera tedy dodala míň
  snímků (měřeno večer, delší expozice), zpracování by stíhalo 100 sn/s. Binárka je táž.
- **Úklid modelů:** `.rknn` z předchozího sezení byly netrackované a nedokumentované, takže se
  **převedly znovu** s doloženým zdrojem (a `Model61.1_opt.rknn` dal znovu 87,70 % — převod
  **není bitově reprodukovatelný** (jiný MD5), ale je reprodukovatelný **chováním**; kontrolovat
  se má měřidlem, ne hashem). Smazané: `Model96.2_opt.rknn` (int8, 67,5 % — na robota patřit
  nemá, `nasad.ps1` posílá všechny `.rknn`) a `Model96.2_tflite_opt.onnx` (onnxopt na něm nic
  nenajde, je to jen pomalejší kopie `Model96.2.onnx`).
- **Kryto testem** `VychoziNpuModelZRegistruExistuje` — výchozí `npumodel=` musí v repu existovat
  a být `.rknn`. Načíst se tady nedá (chce NPU a `librknnrt.so`), a **právě proto** má ta kontrola
  smysl: zapomenutý soubor by se poznal teprve na robotu a vypadal by jako porucha kamery.
  Testy zelené: **1359** (Common), build x64 čistý.
- **Rozpracováno / další krok:** ⚠️ **nikdy s tím nejelo** — všechna měření jsou ze stojícího
  robota, takže *jestli robotovi lepší segmentace prospěje*, změřené pořád není. U Model96.2
  zbývá sehnat float checkpoint těch lepších vah (jinak je −45 % nedosažitelných).
- **Odkazy:** [`config/pi-provoz.cfg`](../config/pi-provoz.cfg),
  [`Src/ARBot.Common/Configuration/ParamRegistry.cs`](../Src/ARBot.Common/Configuration/ParamRegistry.cs),
  [`Src/ARBot.Common.Tests/Vision/RknnBackProjectTest.cs`](../Src/ARBot.Common.Tests/Vision/RknnBackProjectTest.cs),
  [semantic-segmentation.md](semantic-segmentation.md), [`models/README.md`](../models/README.md).

## 2026-09-08

- **Nová mise Track: objezd míst ze souboru `*.track`.** *Na zadání autora* („bude se jmenovat
  Track, jejím vstupem bude soubor abc.track… robot postupně objede po mapě místa ze souboru,
  slovo repeat spustí soubor od začátku, pro jednotlivá místa najde nejbližší místo na mapě").
  Dokumentace: [track-mission.md](track-mission.md).
  - **Hotovo:** `TrackPlan` (čtení souboru), `TrackMission` (automat), `TrackPhase`,
    `TrackConfig`, `TrackMsg` do streamu i záznamu, napojení `mission=track` + `track=<cesta>`
    + `trackoffroad=`, ukázka `config/haje.track`. **36 nových testů, 1360 v `ARBot.Common.Tests`,
    build čistý (x64).**
  - **Zadání „najde nejbližší místo na mapě" je zároveň oprava vady**, ne kosmetika:
    `Navigator` měří dojezd proti **surovému** cíli, takže při odsazení větším než dojezdový
    radius by `Arrived` nenastalo **nikdy** a mise by u prvního bodu uvízla navždy (jízda k cíli
    timeout nemá). Past je dohledaná u Robotouru z 27. 8. 2026, takže se rovnou použil týž šev
    `IRouteProbe.Probe` → `SnappedTarget`.
  - **Přichycuje se u KAŽDÉHO bodu znovu**, ne jednou dopředu — trasa se počítá z aktuální polohy
    robota, a ta je u druhého bodu jiná.
  - **Rozhodnutí, která zadání nechalo otevřená** (a proč tak):
    **(a)** bod dál od sítě než `trackoffroad=` (50 m) misi **přeruší**, nepřeskočí se —
    přichycení samo žádný limit nemá, takže bod uprostřed pole 300 m od silnice se přichytí a
    robot by odjel jinam a **ohlásil dojezd**; tiché přeskočení by znamenalo jinou trasu, než
    člověk zadal, a poznalo by se to jen tím, co v ní **není**.
    **(b)** nesrozumitelný řádek je **chyba** (mise se nezaloží), stejná zásada jako u profilů.
    **(c)** `repeat` musí být **poslední** řádek — jinak by řádky za ním byly nedosažitelné.
    **(d)** souřadnice v souboru jsou ve **stupních** (soubor je okraj systému, dál se nese
    radián). **(e)** mezi body se **nezastavuje**, jen se přepne cíl.
  - **Bezpečnost: volba mise robota nerozjede.** Automat jde `Idle → AwaitingEStop` (čeká, až
    člověk nouzové zastavení **zmáčkne**) → `AwaitingEStopRelease` (a jeho **uvolnění** je pokyn
    „jed"). Drží to tedy sám automat, takže to platí i při zadání z příkazové řádky, ne jen při
    volbě ze stránky. Hlídají to tři testy.
  - **Samostatná mise, ne „Robotour bez QR":** Robotour kotví depo, čte kódy a otevírá servisní
    okno; Track nekotví, nikdo s ním v průběhu nemluví a nezastavuje. Ze dvou automatů by vznikl
    jeden s prázdnými větvemi. Společné je jen hlášení stavu — a to už rozhraní má
    (`IMissionStatus`), takže stránka i UI misi ukazují bez jediné změny; seznam misí na stránce
    se navíc bere z `ParamRegistry`, takže se `track` objevil sám.
  - ⚠️ **Příklad ze zadání neleží v žádné mapě v repu** — body (Praha, 50.0337/14.5257) jsou
    **367–389 m** od nejbližšího uzlu sítě `OSM/HajeRovne.osm`, tedy nad výchozím limitem; mise
    by je odmítla. Proto ukázka `config/haje.track` s body **na síti** (~90–130 m od startu).
  - ✅ **Projeto v simulaci** (`mission=track track=config/haje.track virtualhw=true
    map=OSM/HajeRovne.osm web=8099`, headless): mise stála 22 s a čekala na člověka, po uvolnění
    virtuálního stopu se rozjela, objela **všechna tři místa** (170–240 s na místo, trasy
    170–260 m) a po `repeat` začala **druhé kolo** — bez jediné výjimky v logu. Ověřilo se tím
    i to, že se mezi body **nezastavuje** (rychlost drží 1,2 m/s přes hranici bodu).
    ⚠️ Odstup od sítě vyšel u všech bodů 0,0 m, protože ukázka je záměrně z **uzlů cest** —
    limit `trackoffroad=` tedy prověřený není, jen jeho testy.
  - ⚠️ **Na zařízení to neběželo.** A pozor: kurz z VN100 je dnes desítky stupňů vedle
    ([imu-and-frames.md](imu-and-frames.md)), takže jízdu po mapě to na HW ovlivní.
  - **Necommitováno** (pravidlo „commit jen na výslovný pokyn").

- **Dvě měření, na která čekal záznam venkovní jízdy — a obojí vyšlo jinak, než plán čekal.**
  Na pokyn autora, který přinesl `records/test/20260907-170728.rec` na tenhle stroj (dosud
  lokálně nebyl). Odblokovalo to Task 3 krok 5 a levné ověření hypotézy o VPE; **Task 10 ani
  fáze 2 se nedotkly** — obojí potřebuje skutečný senzor.
  - **✅ Podmíněnost nad běžnou jízdou: 352,2** (`ARBot.Analyze magcal`, 45 185 vzorků VN100
    při 100 Hz, 452 s). Plné pokrytí azimutů — **24 z 24 košů, otočení gyrem 556°** — ale
    **žádný náklon** (0 z 2 odkloněných skupin, náklony jen na jednu stranu).
  - ⚠️ **Hlavní nález: podmíněnost jako brána nad reálnými daty NEFUNGUJE.** Syntetická rovinná
    rotace má 2,0 × 10⁸, skutečná jízda **352**, tedy **pět řádů níž a hluboko pod prahem 10⁴** —
    a přitom je výsledek nesmysl: `C[2,2] = 38,0` místo ~1,1, `sd(|B|)` po korekci **27×** nad
    prahem, `sd(sklonu)` **70×**, rozpůlení dat 47,8° proti prahu 2°. Jízda po nerovném terénu
    degenerovaný směr vyplní, ale **šumem**. Varování ve specifikaci („na reálných datech se
    mezera zúží") se naplnilo v plné síle.
  - ✅ **Brána přesto drží — jen ji nedrží podmíněnost:** verdikt `NEPOUZITELNE` vyšel z **košů
    pokrytí** a ze **zbytků**. Práh se proto **nemění** (naostro až podle rotačního testu, Task 10
    krok 10); zapsáno jako změřený fakt do `MagCalThresholds`, aby to nikdo nehádal znovu.
  - **Odpověď na „jak moc je rotační test potřeba":** velmi — ale ta lepší polovina je hotová
    samovolně. Obsluha bude v poli muset dodat hlavně **podložení na obě strany**, protože
    azimuty naplní i normální jízda.
  - ⚠️ **Vyšla přitom vada výkonu v jádře fáze 1, a byla by to vada MISE, ne reportu.** Report
    nad tím záznamem **vůbec nedoběhl**: `MagCalFit` počítal `Svd` nad maticí *m*×10 a MathNet
    k tomu tvoří **plnou `U` (*m*×*m*)** — 16 GB a čas v hodinách. Změřeno 1 200 vzorků 69 ms,
    3 000 462 ms, 6 000 1 929 ms, 12 000 **7 729 ms**. A `MagCalCollector` prokládá **1× za
    sekundu nad vším, co nasbíral**, při 100–200 Hz — takže by se `mission=magcal` **po minutě
    otáčení zadusila vlastním proložením**, na Orange Pi ještě dřív. Našlo by se to až v poli.
  - **Léčba: `MagCalFit.MaxFitSamples = 1500` s rovnoměrným ředěním** uvnitř `TryFit`. Smí se to
    proto, že **podmíněnost je na počtu vzorků invariantní** — změřeno **434,4 pro 60, 300,
    1 200, 3 000, 6 000 i 12 000 vzorků** téhož vstupu (rozdíl pod desetinu). **Zbytky a měřítko
    se dál počítají ze VŠECH** vzorků; ředí se jen soustava. Dva nové testy (invariance
    a shoda výsledku nad stropem).
  - **✅ Blok 2b v `ARBot.Analyze vn100`: rozpad zesílení `K` po koších odchylky od registru 21.**
    Levné ověření hypotézy „VPE dusí magnetometr při nesouhlasu s referencí", na které stojí
    třetí důvod pro `magmodel=true`. **Hypotéza oporu NEDOSTALA:** předpovídala monotónní
    **pokles** `K`, naměřený `K` s odchylkou `|B|` monotónně **roste** (−0,0012 → −0,0020 →
    +0,0027 → +0,0062 1/s) a u odchylky sklonu není monotónní vůbec.
  - ⚠️ **Vyvrácení to ale není, a je změřené proč:** podíl rozptylu odchylky `|B|`, který vysvětlí
    **kurz**, je **η² = 0,910** — odchylka je z 91 % funkcí kurzu (dělá ji tvrdé železo), takže
    „`K` klesá s odchylkou" a „`K` závisí na kurzu" jsou skoro **totéž měření**. Kontrolní rozpad
    podle kurzu dá `K` v rozpětí −0,0054 … +0,0219 1/s, tedy **širším** než rozpad podle odchylky.
    Report to takhle i tiskne (η², rozpad podle kurzu jako kontrola, sd chyby u každého koše kvůli
    regresnímu útlumu) — souhlasný výsledek by hypotézu nedokazoval taky.
  - **Pro `magmodel=` to nic nekácí:** ten třetí důvod byl od začátku označený jako hypotéza,
    zbývající dva (deklinace z WMM, nic neproměřeného se nebetonuje) platí dál a `magmodel=false`
    je pořád jeden přepínač A/B. **Přeměřit po kalibraci** má smysl: až tvrdé železo zmizí, spadne
    i η² a rozpad začne rozlišovat.
  - ⚠️ **Předpoklad, který ze dat ověřit nejde:** záznam je **formátu 3**, tedy surové pole nenese
    (`MagnetometerRaw` přibylo dnes), takže se prokládalo pole **kompenzované**. Platí to jen při
    jednotkovém registru 23 — podle [imu-and-frames.md](imu-and-frames.md) byl 7. 9. jednotkový,
    ale je to **z dokumentace, ne z dat**. Potvrdit `deploy/vnprobe.sh` (registr 23), až bude
    robot. Na `20260906-153657.rec` se prokládat **nesmí** (aktivní stará kalibrace z ARBot2 →
    korekce korekce).
  - **Odkazy:** [plan-vn100-kalibrace.md](plan-vn100-kalibrace.md) (tabulky obou měření),
    [plan-vn100-kalibrace-kroky.md](plan-vn100-kalibrace-kroky.md) (Task 3 kroky 5 a 5b),
    [imu-and-frames.md](imu-and-frames.md). Build čistý, testy zeleně (`ARBot.Common.Tests` 1318 = 1314 prošlo + 4 přeskočeno,
    `ARBot.HAL.Tests` 92, `ARBot.Runtime.Tests` 95), **necommitováno**.

- **Virtuální magnetometr s vnuceným železem — kalibraci jde celou projít v simulaci.**
  *Na pokyn autora* („udělej 1 i 2" k návrhu). Do té změny `VirtualImu` neposílalo **ani pole,
  ani zrychlení**, takže `mission=magcal` v simulaci zahodila každý vzorek a řetěz mise →
  `MagCalMsg` → záznam → `ARBot.Analyze magcal` **nikdy neproběhl od začátku do konce**.
  Podrobně [virtual-hw.md](virtual-hw.md).
  - **Hotovo:** pole a gravitace z pózy (**z jedné rotace**), vnucené tvrdé i **plné symetrické**
    měkké železo (`MagSoftIron` bere 3 čísla = diagonálu i 6 = plnou matici — nadmnožina, aby se
    nemuselo rozhodovat), šum, náklon; `VirtualMagCalControl` s registry 21/23/44/47 v paměti;
    `SimulatedRobot.HandSpinRadPerSec`; ovládání v panelu *Tools → Virtuální senzory*.
    **12 nových testů, 1487 celkem.**
  - **Nejcennější kus je test od začátku do konce:** do simulace se vloží **známé** tvrdé
    (−0,274; −0,058; 0,076 G) a měkké (1,222/1,175/1,081 + nediagonální) železo, robotem se
    „otočí rukou" a mise musí vrátit **právě ta čísla**. To je jediná kontrola, která chytí záměnu
    rámců, obrácenou inverzi nebo špatné pořadí polí — chyby, které v jednotkových testech
    projdou, protože si obě strany platí tutéž konvenci.
  - **Ověřeno i za běhu** (`mission=magcal virtualhw=true map=OSM/HajeRovne.osm`): mise se
    založí, stránka ukazuje živý verdikt „chybí azimuty 15–345°; chybí náklon", `MagCalMsg` teče
    do záznamu (84 zpráv / 90 s) a offline report je přečte a postaví vedle svého přepočtu.
  - ⚠️ **Návrh dvakrát podcenil, co je nutné.** (a) Mise vyžadovala `VN100IMUBinary`, takže by se
    ve virtuálním HW **nezaložila vůbec** — proto to úložiště registrů. (b) **Rotaci nelze vyvolat
    motory:** mise zahodí regulátor a `ControlLoop` posílá `Drive(0,0)` **každý takt**; a posunout
    `Theta` napřímo nepomůže, protože kolektor počítá pokrytí z **integrovaného gyra**. Odtud
    „otáčení rukou" v `SimulatedRobot` — což je věcně správnější, při kalibraci opravdu motory
    stojí a robotem otáčí člověk.
  - **Náklon se zadává, nesimuluje** — `SimulatedRobot` je rovinný. Pro měření pokrytí to stačí;
    simulovat robota nakloněného na kopci je jiná úloha.
  - ⚠️ **Neověřuje to železo skutečného robota**, jen že náš řetěz najde, co do něj vložíme.
    **Terénní měření to nenahrazuje** — zvyšuje šanci, že první výjezd uspěje, protože se cestou
    nenajde chyba v kódu nebo v pokynech na stránce.
  - Past pro příště: `virtualhw=true` **bez `map=`** nevytvoří žádný HW („neni zadana zadna mapa
    → zadny HW") a stránka pak nemá ani jeden senzor. Stálo to jeden běh.
- **VN100: `vnprobe.sh` čte registry 37/38 a model pole se nastavuje sám (`magmodel=`).**
  Dvě věci, které šly udělat i bez robota — *na pokyn autora* po otázce „už není nic, co by se
  dalo dělat bez něj".
  - **`deploy/vnprobe.sh` + registry 37 a 38** (VPE mag advanced tuning). Jedna položka ve
    smyčce; ubírá to jednu věc, na kterou se venku musí myslet, a fáze 2 tím bude podložená daty.
  - **`MagModelInit`** (`ARBot.Runtime`) zavolá `SetModelParams` (registr 83, model pole →
    deklinace) **jednorázově po prvním fixu, který projde branou kvality** — a to tímtéž
    verdiktem `DefaultMeasurementMapper.PositionRejectReason`, jaký používá fúze a náhled;
    druhá brána by se s tou první rozešla. **Bez `VNWNV`** záměrně: zápis je nestálý, takže se
    nastaví při každém běhu podle aktuální polohy a data a pravidlo „uložení do flash je vědomý
    ruční krok" zůstává nedotčené. 7 testů.
  - ⚠️ **Otáčí to zapsané rozhodnutí** „nenastavovat model, dokud se nezměří smyčka"
    ([imu-and-frames.md](imu-and-frames.md), 6. 9. 2026). Vědomě, ze tří důvodů: smyčka **je**
    projetá a rozebraná (chyba je 27,2°/25,2° z železa na těle, tedy o řád víc než deklinace);
    model si deklinaci **dopočítá z WMM**, nezabetonovává se neproměřené číslo; a přibyl důvod,
    který ten odstavec neznal — registr 21 znamená sklon **60,9°** proti ~**65,7°** pro ČR
    a **VPE porovnává měřený sklon proti té referenci**, takže i perfektní kalibrace může
    zůstat částečně udušená. Kandidát (a) fáze 2 se tím přesunul **před** terénní měření.
  - ⚠️ **Ten třetí důvod je hypotéza, ne zjištění** — jak silně VPE reaguje na *konstantní*
    odchylku sklonu, z dokumentace vyčíst nejde. **Na HW to neběželo**; `magmodel=false` vrací
    chování do 8. 9. 2026, takže A/B je jeden přepínač. **Co změřit:** `IMU yaw − GPS kurz` se
    má zlepšit **přesně o deklinaci** (~+5°); jiné číslo znamená, že se dvě chyby smíchaly —
    a přesně to ten původní odstavec hlídal.
  - 1482 testů, build čistý (x64).
- **Kalibrace magnetometru VN100 misí `magcal` — fáze 1 hotová v kódu, na HW neověřená.**
  *Na dotaz autora* („jak prověřit a opravit tu VN100? … VN100 má zabudovaný autokalibrační
  mechanismus, možná ten by šel použít, a nebo udělat HSI kalibraci — ta je dostupná v SW pro
  VN100, ale ten je jen pro win"). Spec a rozhodnutí:
  [plan-vn100-kalibrace.md](plan-vn100-kalibrace.md), kroky
  [plan-vn100-kalibrace-kroky.md](plan-vn100-kalibrace-kroky.md).
  - **Hotovo (tasky 1–9 z 10):** `MagCalFit` (proložení elipsoidy, symetrický rozklad, měřítko
    na registr 21), `MagCalCoverage` (koše azimutů a náklonů), `MagCalCollector` + `MagCalMsg`,
    `MagCalMission` (`mission=magcal`), čtení a zápis registrů 21/23/44/47 v driveru,
    `ARBot.Analyze magcal`, blok a tlačítko „zapsat do senzoru" na stránce náhledu.
    **39 nových testů, 1475 celkem, build čistý.**
  - **Proč mise a ne přepínač:** `magcal=true` vedle selektoru `mission=` byl přesně ten boolean,
    proti kterému je pravidlo v CLAUDE.md. Jako mise to navíc **ubralo** práci —
    `IMissionStatus.PhaseText` **je** ten živý ukazatel pokrytí (stránka stav mise už kreslí),
    záznam se rozjede volbou mise, a `IRegulatorHolder.Regulator = null` dá konstrukční záruku,
    že se robot nerozjede. Padl tím i chystaný parametr a změna headlessu.
  - **⚠️ Ohnula se vědomě nakreslená čára** „konfigurace senzoru se mění vědomě a ručně, ne
    vedlejším účinkem měření". Záměr té čáry (žádný zápis bez rozhodnutí člověka) platí dál —
    zápis jde jen na ťuknutí **pod drženým nouzovým zastavením**, gate je na serveru (409).
    Důvod: skriptová varianta znamenala notebook v poli, a to je věc, kvůli které se měření
    neudělá. Pojistka proti erozi: šev `IMagCalControl` umí **jen** registry 23 a 44, volá ho
    **jen** ta mise, obecné „zapiš jakýkoli registr" **záměrně neexistuje**.
  - **✅ Práh podmíněnosti byl odhadnut na 30 a bylo to o pět řádů mimo** — odmítal i dokonalá
    data. Změřeno: určená data **187–434**, neurčená **10⁷–10⁸**; nastaveno 10⁴ a tabulka je
    v kódu, aby to nikdo nehádal znovu.
  - **✅ Vypadlo z toho kritérium, které v návrhu nebylo: náklony musí být na OBĚ strany.** Dva
    náklony na tutéž stranu mají podmíněnost 4,7 × 10⁷, tedy skoro jako rovina (2,0 × 10⁸);
    teprve pár +/− ji srazí na 434. Koše se proto klíčují velikostí odklonu **i jeho směrem**
    a pokyn na stránce zní „podlož robota na DRUHOU stranu".
  - **✅ Sklon se počítal špatně** — z pole v **tělesovém** rámci, ale sklon je veličina
    **světová**: při náklonech vycházel rozptyl 11,2° i u perfektní kalibrace. Teď se sklápí
    gravitací a bez akcelerometru vrací `NaN`, ne tiše nesmyslné číslo. Táž past se pak
    zopakovala v testu (18,7°), proto syntetická data vznikají z **jedné** rotace pro pole
    i gravitaci.
  - **✅ Neurčenost není výjimka, je to normální stav sběru.** Fit vyhazoval výjimku místo aby
    vrátil podmíněnost, takže by stránka řekla „proložení selhalo" místo „podmíněnost 8e7,
    otáčej dál". Rozděleno na `TryFit` (podmíněnost vrací vždy) a `Fit` (vyhodí).
  - **✅ `UncompMag` v `vndotnetlib-0.4/VectorNav.dll` JE** (ověřeno překladem), takže surové
    pole jde do `IMUState.MagnetometerRaw` (**formát 4**) a předpoklad „registr 23 = identita"
    **padl konstrukčně** — offline proložení jde udělat z kteréhokoli budoucího záznamu.
    `UncompMag` je přitom **bit 1**, tedy v payloadu **před** `Mag`; záměna by tiše prohodila
    surové pole s kompenzovaným, proto na to je test.
  - **⚠️ Nezměřené, protože záznam nebyl:** „jaká je podmíněnost nad běžnými jízdními daty"
    nejde zjistit — **žádný z osmi lokálních záznamů magnetometr nenese** (všechny jsou ze
    simulace s virtuálním IMU). Potřebuje záznam z Pi; Pi nebylo k dispozici.
  - **Rozpracováno / další krok:** **task 10 = celé terénní měření** (odjet runbook, přeměřit
    smyčkou, vypnout a zapnout robota, nastavit prahy naostro podle naměřeného). Do
    `deploy/vnprobe.sh` ještě přidat registry **37 a 38** kvůli fázi 2. **Nic z fáze 1 neběželo
    na skutečném senzoru** — na Windows mise správně odmítne začít, protože registr 21
    neodpoví.
  - **Pro fázi 2 nález navíc:** `VnCommands.ReferenceVectorConfig` (registr 83, model pole
    → deklinace) je **hotový, s pořadím polí ověřeným proti odpovědi senzoru — a nikdo ho
    nevolá**. Kandidát (a) fáze 2 je z velké části napsaný. A registr 21 znamená sklon 60,9°,
    ačkoli pro ČR je ~65,7°, takže **reference je sama o ~5° vedle** a VPE proti ní měřený
    sklon porovnává.
  - **Necommitováno** (pravidlo „commit jen na výslovný pokyn").

- **✅ Dovysvětlen včerejší nález „robot se plazí, váže `VAlong`": může za to VYHLAZOVÁNÍ dráhy.**
  *Na dotaz autora* („plánování na gridu má přece počítat nejrychlejší cestu — možná za to může
  vyhlazování"). Odpověď je ano a je změřená, ne odhadnutá.
  - **Mechanismus:** A\* dráhu opravdu plánuje na jízdní čas, ale `StringPull` ji potom nahradí
    nejkratší legální lomenou čarou — `SegmentPassable` totiž volá `Passable()`, tedy **tvrdé
    `d ≥ SafeDist`, ne `VCost()`**. Odstup, který cena koupila, se tím zahodí a dráha se přitiskne
    zpátky na mez toho, co je ještě legální.
  - **Rozhodující experiment** (syntetická scéna, volný kanál 3,80 m jako v záznamu, jediná skvrna
    2×2 buňky 0,45 m stranou od spojnice): při `EdgeMarginM` = 2,0 jde A\* **objížďkou 4,59 m**
    místo 2,80 m, a **výstupem je pořád táž přímka** se dvěma uzly a odstupem 0,450 m. Na geometrii
    výsledné dráhy tedy cenová funkce **nemá vliv**. Sedí to i s tím, že v záznamu je medián
    nejmenšího odstupu 0,403 m = `√65·0,05`, tedy **první kvantum vzdálenostního pole nad
    `SafeDist`**.
  - **Násobič:** rychlost uzlu je minimum obálky přes oba sousední úseky a `PathResult.Control` ji
    drží **podél celého úseku**; po vyhlazení jsou úseky dlouhé metry, takže skvrna 10×10 cm srazí
    v experimentu celý 2,8m úsek z 1,00 na 0,33 m/s. Odtud i „vázající uzel je v p50 i p90 0,00 m
    od robota" — je to uzel 0, tedy celý první vyhlazený úsek.
  - **Třetí věc:** `VAlong` je útes — nad 0,55 m plocho (A\* nemá důvod jít dál), pod ní spad na
    nulu na 15 cm. Vyhlazení dráhu zaparkuje přesně do toho pásma.
  - **⚠️ Pořadí zůstává „nejdřív kurz" i po opravě níž.** Mechanismus je na kurzu nezávislý
    (změřen v simulaci nad přesnou mapou), ale **kolik z těch 0,403 m v terénu dělá on a kolik
    rozmazání gridu chybou kurzu, změřené není** — a rozdíl mezi „skvrna je tam právem" a „skvrna
    je duch" mění léčbu. Kandidáti (vyhlazovat proti ceně / odtlačit dráhu gradientem / filtr
    skvrn / širší rampa) jsou v otevřených úkolech.
  - **✅ Léčba naimplementována týž den na pokyn autora** (`smooth=`, výchozí `time`): `StringPull`
    přijme zkratku, jen když (a) se pod obálku vejde **rampa, kterou regulátor odjede** — drží strop
    vjezdového uzlu, dobrzdí na strop výjezdového — a (b) to **nezhorší jízdní čas** proti jemnému
    dělení po buňkách. Cena kroku v referenci je táž funkce jako v A\* (`VCost`), ale **bez**
    `UnknownCostFactor` a bez otočení (obojí je preference, ne čas); otočení se přičítá zvlášť na
    obou stranách. Reference navíc prochází **zpětnou brzdnou obálkou**, jinak by tvrdila, že se smí
    jet naplno až do buňky před skvrnou a tam skokem zpomalit.
  - **Druhá polovina té změny: strop uzlu = obálka V UZLU**, ne minimum přes obě sousední úsečky.
    Bez ní by první nefungovala — sloučený úsek by se celý jel rychlostí nejhoršího místa
    (`PathResult` bod 3b) a rampa by se nikdy neodjela. **`PathResult` se měnit nemusel**, rampa
    vzniká z už existující mechaniky `Speed` → `VLimit` → `Dist2Speed`. Vyměnil se tím ale
    bezpečnostní argument: dřív „každý vzorek zastropuje aspoň jeden uzel" (platí konstrukcí), teď
    „plánovač ověřil, že se rampa vejde pod obálku". Obě poloviny jsou pár, takže
    **`smooth=passable` a únik drží obojí staré**.
  - **Cesta k tomu byla přes slepou uličku, kterou stojí za to znát.** První verze počítala čas
    zkratky jako `délka / min(v)`. Bylo to *přesné* pro tehdejší stropy, ale znamenalo to, že se
    rychlost po úseku nesmí měnit vůbec: jízda **kolmo** k překážce (kde `VClosing` klesá s každou
    buňkou) dala **17 uzlů na 0,75 m**, tedy návrat ke schodům z A\*. Musela se zavést tolerance 5 %
    — magická konstanta. *Na návrh autora* ji nahradila rampa a tolerance šla pryč úplně: tam, kde
    obálka **je** brzdná křivka, vyjde rampa přesně jako jemné dělení. Táž dráha dá **4 uzly**.
  - ⚠️ **Past, která to málem shodila:** zbývající dráha v kontrole rampy se musí měřit **od středu
    buňky**, ne ze spojitého parametru úsečky. Obálka je funkce odstupu *buňky*, rampa je spojitá;
    při vzorkování po půl buňce se obě strany rozešly o **1–2 %** a rovnoměrné zpomalování se
    nesloučilo (14 uzlů). Vypadalo to na potřebu tolerance — byla to nekonzistence.
  - **Brzdný zákon se přestěhoval do `IMotionProfile`** (*na dotaz autora*, „doufám, že se to počítá
    přes `IMotionProfile`" → „měla by tam přibýt nová metoda"). Nová
    **`Dist2MaxSpeed(dist, endSpeed)`** = *„nejvyšší rychlost ve vzdálenosti `dist` před bodem, kde
    mám být na `endSpeed`"*. Týž vzorec se do té doby opisoval na **třech** místech — zpětný průchod
    v `PathPlanner`u, rychlostní obálka lokálního plánovače a moje předpověď rampy. Implementace
    v obou profilech (`SqrtMotionProfile` má vlastní zákon `√(a·d)`, ne konstantní deceleraci),
    volání z `PathPlanner`u i z `LocalPathPlanner`u, a **profil je tatáž instance** — `ARBotRuntime`
    ji vyrobí jednou a předá do `PathPlanner`u i (novým parametrem `motionProfile`) do
    `LocalNavigator`u. Čas rampy se integruje **přes vzorky**, ne uzavřeným vzorcem: ten by
    předpokládal konstantní deceleraci.
  - ⚠️ **Slepá ulička, kterou to nahradilo:** nejdřív jsem zkusil počítat `v(s)` voláním
    `Dist2Speed` po vzorcích. To je ale *jeden krok regulátoru* (diskrétní lichoběžník, perioda
    0,1 s, činitel 0,9, `startSpeed` = okamžitá rychlost robotu), v nule vrací nulu — **rozpadlo to
    i volnou plochu na 41 uzlů** a `RegulatorResult` je třída, takže to alokovalo (367 kB proti
    limitu 50 kB v testu).
  - ⚠️ **Invariant mezi oběma metodami má podmínku, a ta se našla až testem:** „příkaz nikdy
    nepřekročí strop" platí **jen dokud robot do místa vjíždí pod stropem**. Když už jede rychleji,
    regulátor vrací nejlepší možné brzdění, ne nesplnitelný strop — `Dist2Speed(0,05, v=0,4, v_e=0)`
    = **0,252** proti stropu 0,141, protože z 0,4 m/s se na pěti centimetrech zastavit nedá.
    Hlídá to `MotionProfileParityTests` (4 nové testy).
  - ✅ **`Speed2Dist` byl vadný a je opravený** (*autor: „ani jeden ze vzorců mi nesedí"*, s odkazem
    na popis metody — *„vzdálenost, na které robot zrychlí/zpomalí z v_s na v_e při `Acceleration`"*).
    Počítal `(v_s − v_e)²/(2a)`, tedy dráhu rozjezdu z nuly na **rozdíl** rychlostí. Seděl jen pro
    `v_e = 0`; při `v_s = 0,8, v_e = 0,3, a = 0,5` vracel **0,25 místo 0,55**. U `SqrtMotionProfile`
    neseděl ani pro `v_e = 0` (0,64 místo 1,28), protože jeho zákon `v = √(a·d)` dává `d = v²/a`.
    Správně: `|v_s² − v_e²|/(2a)` pro lichoběžník, `|v_s² − v_e²|/a` pro `Sqrt`. **Diskrétní simulace
    rampy sedí na fyzikální vzorec na setiny milimetru**, takže vzorkování v tom nehraje roli.
    Produkční volání metoda neměla, pinnul ji jen charakterizační test — ten se změnil vědomě.
  - ⚠️ **Přitom se ukázala vada v mé čerstvé `SqrtMotionProfile.Dist2MaxSpeed`:** napsal jsem
    `max(v_e, √(a·d))`, což `v_e` jen podráží podlahou místo posunutí křivky; správně `√(v_e² + a·d)`.
    Obojí teď drží invariant `Dist2MaxSpeed(Speed2Dist(v_s, v_e), v_e) == v_s`
    (`Speed2Dist_JePresnouInverziDist2MaxSpeed`). Produkce se to nedotklo — `SqrtMotionProfile` se
    nikde mimo testy neinstancuje.
  - ⚠️ **Vyplavalo přitom, že obálka a profil brzdí každý podle své konstanty** (`MaxDeceleration`
    v `LocalPlannerConfig` proti `IMotionProfile.Acceleration`). Dnes se shodují (obě 0,50), ale
    kdyby profil brzdil pomaleji, obálka se poruší **i bez slučování úseků** — `LocalPathPlanner`
    na to nově upozorní do `Trace`. Čísla se přestěhováním nezměnila.
  - **Naměřeno** (Release, x64), `passable` → `time`: skvrna 0,45 m stranou od spojnice
    `MinClearance` 0,450 → **0,600 m** a rychlost u robota 0,333 → **1,000**; realistická scéna
    (grid 256, koridor 3,8 m, osm skvrn 10×10 cm) 0,403 → **0,492 m** a **0,050 → 0,488 m/s**;
    jízda kolmo ke zdi 0,173 → **0,706 m/s**. Ta čísla před léčbou jsou **přesně mediány ze záznamu**
    `20260907-170728.rec`, takže scéna terén reprodukuje. **Plánování se zrychlilo** (1,84 →
    1,52 ms). ⚠️ **Uzlů je ale víc: 5 → 19** — zdraží to `PathPlanner` a nafoukne `LocalPlanMsg`,
    změřit na Pi.
  - **Jeden existující test bylo nutné upravit:** `Smerova_PodelOkrajeJedeRychlejiNezKolmoNaNej…`
    četl rychlost v uzlu 0 u dráhy mířící kolmo ke trávě. Nové vyhlazování tam dá **správně**
    0,706 m/s (odstup u robota 1,2 m) a strop 0,173 až u trávy, takže test je pinnutý na
    `smooth=passable` — zkouší **model obálky**, ne pravidlo vyhlazování.
  - **Hotovo:** `IMotionProfile.Dist2MaxSpeed` + obě implementace, `PathSmoothingMode`
    v `LocalPlannerConfig`, `BuildPathTimes` (+ zpětná brzdná obálka) / `ShortcutKeepsTime` /
    `RotationTime` a stropy po uzlech v `LocalPathPlanner`, `PathPlanner` zpětný průchod přes profil,
    parametr `smooth=`, sdílená instance profilu v `ARBotRuntime`, oprava `Speed2Dist` v obou
    profilech, **9 nových testů** (dva `TestCase` v obou režimech, kontrola invariantu rampy — bez té
    kontroly v plánovači padá — a čtyři na `Dist2MaxSpeed` včetně inverze). Build `x64`,
    **1265 testů `ARBot.Common` a 81 `ARBot.Runtime` zelených**. Na HW nic z toho neběželo.
  - **Změněné soubory:** `IMotionProfile`, `TrapezoidMotionProfile`, `SqrtMotionProfile`,
    `PathPlanner`, `LocalPathPlanner`, `LocalPlannerConfig`, `LocalNavigator`, `ParamRegistry`,
    `ARBotRuntime`, `LocalPathPlannerTest`, `MotionProfileParityTests` +
    [occupancy-and-local-planning.md](occupancy-and-local-planning.md) (nález, léčba, parametry,
    testy, otevřené úkoly), [path-following.md](path-following.md) (nová role bodu 3b + nová metoda
    profilu), [decisions.md](decisions.md), `CLAUDE.md`. **Necommitnuto.**

## 2026-09-07

- **Rozbor záznamu z venkovního testu FreeRun `20260907-170728.rec`** (452 s, ~105 m, `maxspeed=1`,
  `envelope=directional`, `backproject=hist`, `mapcorr=false`, `corridor=false`). Autor hlásil, že
  se robot **často zastavoval**, a měl podezření, že **kecá VN100**. Obojí se potvrdilo — a jsou to
  dvě různé věci, které spolu možná souvisí.

- **✅ Rozbor rychlostní obálky dotažen — a je teď PO UZLECH, ne jako minimum přes plán.**
  - **Nález (`ARBot.Analyze envelope`):** robot se nezastavoval, **plazil se**. Medián příkazované
    rychlosti **0,05 m/s** = podlaha `MinCostSpeed` (průměr 0,24 při stropu 1,0), a v **53,1 %**
    plánů je na podlaze **už první uzel**. Vázal skoro vždycky **`VAlong`** — odstup od překážky
    (77,2 % plánů, a **99,8 %** těch na podlaze); medián nejmenšího odstupu je **0,403 m**, tedy
    přesně `SafeDist`.
  - **Padla tím dosavadní hypotéza „plazí se skrz neověřený prostor"**, kvůli které vznikl
    `localplan` a 3. 9. půdorys robota: `VBrake` má p50 **1,00 m/s** a volno před robotem p50
    1,40 m — brzdná obálka nevázala (0,3 % případů na podlaze). Půdorys svou práci udělal.
  - **Proč po uzlech:** rozhodl to sloupec „vzdálenost vázajícího uzlu od robota" — p50 i **p90 je
    0,00 m**. Minimum přes plán by nerozlišilo „leze už od sebe" (zdrží) od „za dva metry se cesta
    zužuje" (nezdrží, dojede tam za půl sekundy a plán je jiný). *Na dotaz autora* se proto rozpad
    přesunul z plánových skalárů na **pole u každého waypointu**.
  - **Zpráva `LocalPlanMsg` verze 2** nese `EnvClearanceM`, `EnvClosing`, `EnvFreeAheadM`,
    `EnvVClearance`, `EnvVBrake` (pět `float` na uzel, zapisují se **uvnitř smyčky přes waypointy**,
    takže se délka nemůže rozejít s počtem uzlů). Minima přes plán (`MinVClear`, `SpeedLimitedBy`, …)
    jsou dnes **dopočítané vlastnosti** — jeden zdroj pravdy. Do verze 1 rozpad zůstával jen
    v `LocalPlanResult`, tedy v paměti běžící aplikace.
  - **Tenhle záznam je verze 1**, takže si ho `envelope` **rekonstruuje** z `OccupancyGridMsg`
    a waypointů (grid se ze zprávy postaví zpátky, EDT přepočítá, dráha navzorkuje stejně jako
    v `BuildWayPoints`). Aby to nebyla domněnka, **kontroluje se proti `MinClearanceM`**, které
    zpráva nese od verze 1 — sedí **do jedné buňky v 96,9 %**. Obálka se počítá s konfigurací
    **ze záznamu** (`safedist=`, `maxspeed=`, `envelope=` z `Info`).
  - **Co dává ten odstup:** 58,9 % geometrie (hloubka), 40,6 % semantika (barva). Souvislá skvrna
    p50 **29 buněk**, ale **41,5 % má ≤ 4 buňky** — izolovaný šum v mapě, který srazí rychlost
    stejně jako zeď. Volný kanál napříč dráhou u robota je přitom p50 **3,80 m** a kamerový koridor
    3,60 m (souhlasí), užší než potřebných 1,10 m je jen **0,8 %**. **Cesta je tedy široká; robot
    jen jede 0,4 m od něčeho blokovaného.**
  - ⚠️ **Proč jede tak blízko, změřené NENÍ** — a proto se nic neopravuje. Nejsilnější kandidát je
    chyba kurzu ze stejného záznamu (níž): rotuje jak mrkev FreeRunu, tak zápis do gridu, a při
    paměti gridu ~2,5 s se buňky zapsané při jiné chybě kurzu rozmazávají. **Nejdřív kurz, pak
    přeměřit** — ladit obálku nad mapou kreslenou špatným kurzem je ladění šumu. Tři odložené věci
    (filtr izolovaných buněk, nulový bod rampy pod `SafeDist`, vyšší podlaha při `closing = 0`) jsou
    v otevřených úkolech.
  - **Hotovo:** `EnvelopeReport`, `LocalPlanMsg` v2, rozpad po uzlech v `LocalPathPlanner`
    + `LocalPlanResult`, 2 nové testy. Build `x64` + **1265 testů `ARBot.Common` a 81
    `ARBot.Runtime` zelených**. Na HW nic nového nejelo — je to rozbor záznamu.
    (Pozn.: `ARBot.HALZBoard` má 12 chyb `CS0227` i před touhle změnou, ověřeno přes `git stash`.)
  - **Odkazy:** [occupancy-and-local-planning.md](occupancy-and-local-planning.md) (nález 7. 9.
    + verze 2 zprávy), [record-replay.md](record-replay.md) (příkaz `envelope`, verzování „pole na
    prvek"), `Src/ARBot.Analyze/EnvelopeReport.cs`.

- **⚠️ VN100 opravdu kecá — a po opravě registrů z 6. 9. je vada v ŽELEZE na robotu.**
  Autor měl pravdu; tenhle záznam je zároveň ta **projetá smyčka venku**, na kterou čekaly dva
  otevřené závěry z 6. 9. (146° kruhové sd kurzu, ~105 m jízdy).
  - `IMU yaw − GPS kurz`: p50 **−24,0°**, sd **18,6°**, rozsah −57,7 … +28,6°. Že chybuje IMU
    a ne GPS, rozhoduje **třetí nezávislá cesta**: `Doppler − směr posunu polohy` =
    **0,31° ± 6,19°**, zatímco `IMU yaw − směr posunu` = −13,5° ± 20,4°.
  - Fúze kurz **nevažuje, přebírá** (`odhad − IMU yaw` = −0,01° ± 0,06°), takže to jde 1:1 do mapy
    i do mrkve. Senzor si přitom hlásí `YprU` **0,151°**, tedy je **~120× přesvědčenější** než
    jaká je jeho skutečná chyba — a `DefaultMeasurementMapper` si to bere jako σ měření.
  - **Podpis železa:** 1. harmonická (tvrdé) **27,2°**, 2. harmonická (měkké) **25,2°**;
    `|B|` 0,363–0,511 G a sklon 46–83°, ačkoli obojí má být konstanta. Gyro je čisté
    (klidový bias **−4,6 °/h**).
  - ✅ **A kalibrace to spravit může, protože motory to skoro nejsou** — to byla reálná obava
    (rušení závislé na proudu není v tělesovém rámci konstantní, takže se otáčením nezměří).
    Do `vn100` proto přibyl **blok 4**, který páruje pole s proudem z `MotorStateBase`:
    **−0,00258 ± 0,00010 G/A** (25,7 σ, rozsah proudu 13,1 A) a `|B|` jízda − stání **−0,015 G**.
    Statisticky jisté, ale **desetina** celkového rozpětí 0,148 G — zbytek je **statické** železo,
    tedy přesně to, co hard/soft-iron kalibrace odečte.
  - ⚠️ **Druhá, oddělená vada: VPE se táhne za vlastním polem 206 s** (`K = 0,00485 ± 0,00074 1/s`).
    `kurz z pole − yaw` jde po minutách +10 / +2 / −10 / +1,5 / **+30 / +46 / +37** / +5°, takže po
    zatáčce je yaw desítky stupňů vedle i proti **svému vlastnímu** magnetometru. Kalibrace tohle
    neopraví. Poznámka „po zapnutí ~2 minuty" z 6. 9. tedy platí i **za jízdy**.
  - **Rozpracováno / další krok:** změřit **novou kalibraci magnetometru otáčením robotu** (ne
    stínění, ne přesun senzoru) a pak smyčku zopakovat. Do té doby je σ 0,15° u `IMU/heading`
    nesmysl dvakrát — jednou kvůli železu, jednou kvůli té časové konstantě.
  - **Odkazy:** [imu-and-frames.md](imu-and-frames.md) (sekce „Projetá smyčka venku"),
    `Src/ARBot.Analyze/Vn100Report.cs` (blok 4), `ARBot.Analyze heading --nogt --csv=`.

- **✅ ONNX inference změřena přímo na Orange Pi** — poslední velká neznámá u `backproject=nn`.
  Nástroj se dá publikovat pro ARM zvlášť (`dotnet publish Src/ARBot.Analyze -p:Platform=OrangePI
  -r linux-arm64`), i když je ze solution pro OrangePI vyloučený, takže se měřilo `ARBot.Analyze
  backproject` přímo na zařízení — nad záznamem z Pi i proti sadě s pravdou.
  - **Síť stojí 10,2 ms, tedy prakticky totéž co na vývojovém PC** (11,3 ms). Při dvou kamerách
    po 30 snímcích/s je to ~61 % **jednoho** jádra z osmi, asi **7,6 % celkového CPU** — únosné.
    Měřeno za běžící služby `arbot` (robot stál), tři běhy každé varianty, rozptyl pod 1 %.
  - ⚠️ **Na ARM je pořadí variant OBRÁCENÉ než na x86.** int8 **10,2** ms proti 15,0 (rozbalený
    do float) a 16,1 (float); na x86 int8 prohrával 11,3 : 6,9 : 8,0. Výchozí `int8` je tedy
    správně — ale **kdyby se vybíralo podle čísel z vývojového PC, vybralo by se špatně.**
    Tohle je přesně ten případ, kdy měření na cílové platformě není formalita.
  - **Přesnost je u všech tří variant stejná** (88,16–88,23 %), takže kvantizace nestojí prakticky
    nic — a mezi Pi a Windows vychází **na setinu procenta shodně**, tedy ORT dává na obou
    platformách tytéž výsledky. To je vedlejší, ale příjemné: ladit se dá doma.
  - **✅ A/B za skutečného běhu runtime** (na pokyn autora): služba `arbot` na dobu měření
    zastavena, `ARBot.Headless` puštěn ručně s provozním profilem (**bez mise** — robot stál),
    90 s na variantu, obě D435. Skript má pojistku, která službu vrátí i při chybě; po měření
    služba běží dál a žádný záznam nevznikl (fáze čekání se nenahrává — potvrzeno).
    - `compute_ms` celého zpracování snímku: **8,7 → 15,7 ms**, tedy **+6,2 až +7,0 ms**.
    - ⚠️ **Přírůstek je MENŠÍ než cena inference (10,2 ms)** — se sítí se ušetří jinde: odpadne
      histogram přes plný snímek (2,5 ms) a `PathEdges` běží nad 128×128 místo 640×480, tedy nad
      **24× méně body**. Přechod na síť je proto levnější, než by se z ceny inference čekalo.
    - **Snímky se neztrácejí**: 30 sn/s drží obě varianty (se sítí 29,8 proti 28,5 u histogramu).
      Řídicí smyčka si nestěžovala (`perfwarn=70` nepřekročen), alokace klesly (70 proti
      105 kB/snímek — menší pravděpodobnostní obraz). Obě kamery ~12 % CPU proti ~7 %.
  - ⚠️ **Nikdy s tím ale nejelo a nikdy to neřídilo** — všechna měření jsou ze stojícího robota.
    Že segmentace vypadá líp, ještě neznamená, že podle ní robot pojede líp.
- **Srovnávací obrázek: co která metoda vidí** (na přání autora). Nový režim
  `ARBot.Analyze backproject --compare=<modely>` udělá mřížku — řádek = snímek ze záznamu,
  sloupce = vstup, histogram a libovolný počet modelů. Snímky se berou **rozprostřené po celém
  záznamu**, ne první za sebou (ty jsou při 30 sn/s prakticky totožné). Panely jsou v rozlišení
  **sítě** (128×128 i s deformací poměru stran), protože přesně tohle model vidí; zvětšují se
  nejbližším sousedem, aby nevznikl dojem hladkosti, který v datech není.

  ![Pět snímků z levé D435 (venkovní záznam), pro každý čtyři panely: vstup, sjízdnost z histogramu barev, z Model61.1 a z Model96.2](media/segmentace-srovnani-20260907.png)

  *Levá D435, `records/test/20260906-082403.rec`. Bílá = sjízdné.* Čísla řeknou, **o kolik** se
  metody liší; tenhle obrázek říká **čím**:
  - **Histogram zrní.** Na asfaltu jsou roztroušené černé pixely (kamínky, listí, stíny) a hranice
    trávy je roztřepená — rozhoduje se totiž per-pixel podle barvy, bez ohledu na okolí.
  - **Obě sítě dávají souvislou plochu** s měkkým přechodem na hranici.
  - **⚠️ Třetí řádek je ten důležitý: člověk na cestě.** Histogram jeho nohy prakticky nevidí
    (jsou skoro bílé, tedy „sjízdné"), Model61.1 je naznačí a Model96.2 je označí zřetelně.
    Přesně tenhle typ chyby čísla o přesnosti schovají — v celkovém IoU je pár set pixelů nohou
    nepodstatných, pro robota je to překážka, do které pojede.
  - **Čtvrtý řádek (šero, listí, keře)** je naopak scéna, kde jsou nejisté všechny tři.

- **Provozní profil `pi-provoz.cfg` zapnul NPU a přibyl `camerafps=`** (na pokyn autora).
  - Profil má nově **`backproject=npu` + `npumodel=models/Model61.1.rknn`**. Ověřeno na Pi:
    runtime si model najde sám z profilu, obě kamery nastartují na NPU a frekvence zůstane
    27,2 sn/s — tedy zapnutí sítě nic nestojí. V profilu je i **připravený zakomentovaný blok**
    pro Model96.2 s `camerafps=15`.
  - **`camerafps=`** (6 / 15 / 30 / 60) nastavuje frekvenci **přímo na kameře** (`EnableStream`),
    ne zahazováním hotových snímků. Povolené hodnoty hlídá registr při startu: na jinou hodnotu
    RealSense pipeline **nenastartuje** a vypadalo by to jako porucha kamery, ne jako překlep
    v profilu. Výchozí hodnota bydlí v `Profile.CameraFps`, protože `Common` na `HAL`
    nereferencuje a default se má psát jen jednou.
  - Naměřeno: `camerafps=15` dá 14,3 / 12,9 sn/s proti 27,2 při 30. S Model96.2 pak 14,8 sn/s
    proti 16,8 při 30. ⚠️ **Parametr propustnost NEZVYŠUJE** — při 30 se skoro polovina snímků
    zahodí, při 15 se zpracuje skoro všechno, ale výsledek je *o dva snímky nižší*. Zisk je
    v tom, že se nevytěžuje USB, dekódování a zápis prací, která se zahodí.
  - ⚠️ **Past, na kterou jsem naletěl:** po `nasad.ps1 -NoRestart` je ve stínové kopii ještě
    **stará binárka** (`stin.sh` ji obnovuje až při startu služby), takže ruční spuštění
    z `~/arbot-headless-run` měří něco jiného, než se právě nasadilo — `camerafps` se „neprojevil",
    ačkoli kód byl správně. Zapsáno do [deploy/README.md](../deploy/README.md).

- **✅ Model96.2 otestován na NPU: 96,66 % za 44 ms — ale za polovinu snímkové frekvence.**
  Autor dodal podklady (`.tflite`, `_int16.tflite`, Keras `.h5`). Model je **34× dražší** než
  Model61.1 (3 837 proti 112,5 MMAC).
  - **Na CPU 637 ms — nepoužitelné. Na NPU 44 ms, tedy 14,5× rychleji.** Tohle je ten dřív jen
    tušený argument pro NPU, teď podložený: bez něj by se Model96.2 nedal ani uvažovat.
  - **Přesnost 96,66 % / IoU 0,953** proti 87,71 % / 0,838 u Model61.1 — a hlavně **falešně
    přidaná cesta klesla ze 7,9 % na 2,0 %**, což je pro robota to podstatné číslo.
  - ⚠️ **Za běhu runtime to ale půlí snímkovou frekvenci**: `compute_ms` 65,6 / 54,4 ms a
    **16,5 sn/s proti 29**. Jestli to řízení vadí, se z těch dat říct nedá — nikdy s tím nejelo.
  - ⚠️ **int8 kvantizace tenhle model ROZBIJE**: 22,4 ms (2× rychleji), ale přesnost spadne na
    **37,83 % / IoU 0,187** (recall 0,209 — přestane poznávat cestu). `optimization_level=2`,
    které RKNN samo doporučuje, na tom nic nezmění. Není to chyba naší cesty — týž postup dá
    u Model61.1 87,71 %. Autorova varianta `_int16.tflite` to naznačovala předem: int16 aktivace
    se dělají právě tehdy, když int8 nestačí. **Na NPU musí běžet fp16.**
  - **Mezera „naměřeno vs. notebook" u tohohle modelu mizí**: notebook 0,9682, checkpoint v názvu
    0,9643, naše měření **0,9680** — při průchodu toutéž cestou jako 61.1.
- **✅ Tím se uzavřela mezera 88,2 vs 95,5 % u Model61.1: jiná trénovací sada.** Vysvětlení podal
  autor — sada se v čase měnila, takže Model61.1 (únor 2021) byl trénován i testován na jiných
  datech než dnešní `models/testset`. Sedí to se dvěma věcmi: `fnTest` v notebooku obsahuje id
  z **června 2022** (model je z února 2021) a **Model96.2 mezeru nemá**, ačkoli šel toutéž cestou —
  kdyby chyba byla v ní, projevila by se u obou. ⚠️ **Je to vysvětlení, ne důkaz**; dohledat by to
  šlo jen z časů modelu a datasetu v LabelBoxu a **rozhodnutí autora je nedohledávat to**.
  Praktický důsledek zůstává: u Model61.1 se nesmí tvrdit „dává 95 %".
  - **`models/keras2onnx.py`** (nový): `Model96.2.tflite` totiž **není float** (35× `DequantizeLinear`
    v ONNX = dynamic-range kvantizace, stejně jako u 61.1) a RKNN takový model odmítne kvantizovat.
    Skutečné float váhy jsou jen v `.h5`, odtud export s pevným tvarem `(1,128,128,3)`.
  - Do `onnx2rknn.py` přibyl `--optlevel` a ošetření **dynamické dávky** (`?` → 1; bez toho by
    vznikl model s dávkou 0). `tflite2onnx.py --check` uměl jen kvantovaný vstup a na float modelu
    padal — opraveno.

- **✅ NPU cesta hotová a změřená: `backproject=npu`, 3,3 ms proti 10,2 ms na CPU.** Na pokyn
  autora. Implementace [`RknnBackProject`](../Src/ARBot.Common/Vision/Nn/RknnBackProject.cs) přes
  P/Invoke na `librknnrt.so`, převod modelu [`models/onnx2rknn.py`](../models/onnx2rknn.py).
  - **Za běhu runtime stojí NPU proti histogramu jen +1,2 až +1,5 ms** (`compute_ms` 8,1 → 9,3 ms),
    kdežto CPU síť +8,3 ms. Obě kamery dohromady ~0,57 jádra proti 0,99 (CPU síť) a 0,49 (histogram).
    Každá kamera dostane **vlastní jádro NPU** (`rknn_set_core_mask`, maska 1 a 2).
  - **Přesnost se prakticky nezměnila**: 87,71 % / IoU 0,838 proti 88,23 % / 0,846 u CPU int8.
    ⚠️ Kalibrační sada byla tatáž, na které se pak měřilo — RKNN model měl mít výhodu, a přesto je
    o půl procenta horší; jinou označkovanou sadu nemáme.
  - **Tři věci, které nejsou z dokumentace RKNN zjevné** a stály nejvíc času:
    (a) zdrojem **musí být float model** — u kvantovaného TFLite RKNN hlásí `std_values are ignored`
    a odmítne kvantizaci, vstup pak chce už kvantovaný (tedy magické konstanty v C#, přesně to,
    čemu se celá vrstva vyhýbá); (b) **RKNN umí u ONNX jen NCHW** a náš NHWC model hlásí matoucí
    hláškou *„len of mean_values … expect 128!"* (bere výšku za počet kanálů) — skript proto vloží
    `Transpose` a přepíše vstup grafu; (c) **normalizaci dělá NPU**, takže `FillInput` posílá syrové
    bajty 0..255, ne 0..1 jako u ONNX — záměna by byla tichá vada, hlídá to test.
  - ⚠️ **Padlo dřívější doporučení psát C++ shim** do `libNativeLib.so`. Z celého `rknn_api` stačí
    pět volání a dvě malé struktury; shim by znamenal cross-compile navíc a nic by nezjednodušil.
  - **✅ Nasazování doplněno** (na pokyn autora): `nasad.ps1` teď posílá **modely** (`*.onnx`,
    `*.rknn`) do datového adresáře — tedy tam, proti čemu se `nnmodel=`/`npumodel=` řeší, takže
    výchozí cesty sedí bez zadávání — a **`librknnrt.so`** vedle binárek, odkud si ji vezme
    stínová kopie. Knihovna je nově v repu (`Src/ThirdParty/RKNN`, 7,7 MB) ze stejného důvodu jako
    RealSense DLL: bez ní nejde nasadit funkční celek. **Z `models/` se posílá jen to, co robot
    čte** — zdrojové `.tflite`, testovací sada a převodní skripty zůstávají doma (7,2 MB místo 16).
    Ověřeno celým řetězem: smazal jsem ručně nakopírované soubory, pustil `nasad.ps1`, restartoval
    službu a runtime našel model na výchozí cestě a obě kamery nastartovaly na NPU.
    ⚠️ **Verze `librknnrt.so` a toolkitu se musí měnit naráz** (obojí 2.3.2) — jinak `rknn_init`
    selže, nebo hůř projde a počítá nesmysly.
  - ⚠️ U NPU je **vyšší rozptyl** (p90 24,4 ms proti 18,6 u CPU), medián ale drží; příčina
    nedohledaná.
  - Tím se posunul argument pro NPU: není to léčba současné sítě (10,2 ms na CPU bylo únosných),
    ale **prostor pro dražší model** — `Model96.2` z notebooku je ~20–30× dražší, na CPU tedy
    nepoužitelný, na NPU to vyjít může. Změřené to není.

- **✅ NPU driver na Pi JE — a dosavadní návod, jak to ověřit, byl špatný.** V dokumentu stálo
  „ověřit `ls /dev/rknpu*`", jenže RKNPU se vystavuje jako **DRM render node**
  (`/dev/dri/renderD129`, `DRIVER=RKNPU`), takže tahle kontrola by hlásila „driver chybí", ačkoli
  je v jádře natvrdo (`CONFIG_ROCKCHIP_RKNPU=y` — proto ho nenajde ani `lsmod`). NPU běží na
  1 GHz (`/sys/class/devfreq/fdab0000.npu`). Chybí jediné: userspace `librknnrt.so`.
  Opraveno v [semantic-segmentation.md](semantic-segmentation.md#další-krok-npu).
  - Tím se posunul i **argument pro NPU**: není to už čas téhle sítě (10,2 ms na CPU je únosných),
    ale **strop** — `Model96.2` je ~20–30× dražší, tedy na CPU nepoužitelný. NPU je podmínka pro
    lepší model, ne léčba současného.

- **Segmentace změřena na venkovním záznamu** (`records/test/20260906-082403.rec`) — na pokyn
  autora, protože včerejší čísla byla ze simulace a z nočního záznamu.
  - **Levá (funkční) kamera: shoda s histogramem 89,6 %** (p50), síť hlásí 70–75 % sjízdné plochy
    proti 80–85 % histogramu. **Rozdíl je vidět až na skutečném asfaltu**: histogram rozhoduje
    per-pixel podle barvy, takže uprostřed cesty **zrní** a hranice trávy je roztřepená; síť dá
    souvislou plochu s měkkým přechodem. V simulaci tenhle rozdíl vidět není (jednolitě šedá cesta).

    ![Vlevo vstup z levé D435, uprostřed sjízdnost z histogramu barev (zrní uprostřed cesty, roztřepená hranice trávy), vpravo síť Model61.1 (souvislá plocha, měkký přechod)](media/backproject-nn-vs-hist-20260907.png)

    *Vlevo vstup, uprostřed histogram, vpravo síť* — složený snímek z
    `ARBot.Analyze backproject --png` nad `records/test/20260906-082403.rec`; rozbor
    v [semantic-segmentation.md](semantic-segmentation.md#jak-měřit).
  - ⚠️ **Není to verdikt „síť je lepší"** — ground truth k záznamu není. Na zarostlé ploše bez
    zjevné cesty (`--skip=2000`) je síť **nerozhodná** (výstup kolem 0,5), zatímco histogram tvrdí
    80 % sjízdné; která odpověď je správná, se z těch dat nepozná.
  - **Report rozdělen podle kamer** a počítá **kolik různých obrazů** kamera dodala. Vzniklo to
    tak, že první čísla vypadala podezřele stabilně (p50 ≈ p90 ≈ max) — v tom záznamu má pravá
    D435 zamrzlý barevný stream (1 různý obraz ze 60, viz [hardware.md](hardware.md), 6. 9.),
    takže **průměr přes obě kamery mísil živá data s jedinou fotkou**. Report na to teď upozorní.
  - `--png` ukládá **jeden složený obrázek** (vstup | histogram | síť) místo tří souborů.
- **`models/` je v gitu** (rozhodnutí autora). Bez modelů by `backproject=nn` na čerstvé pracovní
  kopii nešlo ani spustit, ani přeměřit. `.gitattributes` dostal `*.tflite`/`*.onnx` jako
  `binary` a `*.py` jako `eol=lf` — `tflite2onnx.py` se pouští ve WSL a se shebangem a CRLF by
  hlásil „bad interpreter", stejně jako už dřív `*.sh`.
- **`D435_GrabsFrame_WithExpectedResolution` se bez kamery přeskočí** (na pokyn autora). Test už
  `Assert.Ignore` měl, ale jen pro selhání konstruktoru — a ten na Windows **nevyhodí výjimku ani
  bez kamery** (pipeline se rozjíždí na pozadí a selže až pak), takže test padal na každém stroji
  bez D435 a hlásil poruchu tam, kde žádná není. Teď se přeskočí i když do 5 s nedorazí snímek.
- **Do repa přidán trénovací notebook** `Src/Colab/SemanticSegmentation.ipynb` (autor) — tím se
  poprvé dá dohledat, *jak* Model61.1 vznikl. Rozbor se zapisuje do
  [semantic-segmentation.md](semantic-segmentation.md); nejdůležitější je, že **zkreslení poměru
  stran a `v/255` v RGB nejsou naše volba, ale replika tréninku**, takže se nesmí „opravovat", a že
  **Model61.1 nebyl nejlepší model** (0,9546 proti 0,9682 u Model96.2) — vybral ho tehdejší
  omezení, že po kvantizaci musel běžet na Google Coralu.
- **Kvalita segmentace se poprvé dá měřit proti pravdě** — dosud šla měřit jen *shoda* sítě
  s histogramem, což neřekne, která se mýlí (na venkovním záznamu je shoda 89,6 % stejně dobře
  vysvětlitelná chybou jedné jako druhé).
  - **`ARBot.Analyze backproject --truth=<adresar>`** (záznam nepotřebuje): přesnost per-pixel,
    **IoU**, precision/recall pro síť i histogram, souhrnně i per snímek, `--png` uloží srovnání
    **nejhoršího** snímku (vstup | pravda | histogram | síť) — průměr neřekne, *jak* se metoda mýlí.
  - **Jádro měření je `SegmentationMetrics` v `Common`, ne v nástroji** (9 testů), protože špatně
    počítaná metrika se neprojeví jako chyba, ale jako výsledek, který vypadá rozumně — tuhle past
    projekt zaplatil u korelace s mapou, kde měřidlo připisovalo korelátoru chybu fúze.
    Proto se tiskne i IoU a rozpad na *cestu přidanou, kde není* / *cestu zamlčenou*: **přesnost
    per-pixel sama je zrádná** — při 80 % sjízdné plochy má „všechno je cesta" přesnost 0,80.
  - **Měří se na rozměru výstupu sítě** s pravdou zmenšenou nejbližším sousedem, jak to dělal
    notebook — jinak by čísla nebyla srovnatelná s jeho 0,9546. Histogram se měří i v plném
    rozlišení, protože to je jeho skutečný provozní bod.
  - **`Src/Colab/ExportTestSet.ipynb`** vytáhne z LabelBoxu tu pevnou 50snímkovou sadu do
    `models/testset/` (formát a proč 0/255 místo 0/1: `models/testset/README.md`). Vlastní
    notebook schválně **bez TensorFlow** — velký notebook je z roku 2022 a dnešní Colab má
    Keras 3, kde se staré `.h5` váhy nenačtou; export dat se toho nemá týkat. Verze
    `labelbox[data]==3.*` je připnutá, protože `label_generator()` ve verzi 4+ neexistuje.
  - ✅ **Sada je v repu (50/50) a poprvé víme, KDO se mýlí** — ne jen jak moc se metody
    rozcházejí. Na rozměru sítě: **síť přesnost 88,2 % / IoU 0,846** proti **histogramu
    78,0 % / 0,752**, při triviální hranici „všechno je cesta" **68,7 %**. Rozhoduje ta
    správná chyba: histogram **vymýšlí cestu, kde není, 2,6× častěji** (FP 20,3 % proti
    7,9 % plochy), což je u robota ta nebezpečná strana. Jeho lepší recall (0,975 proti
    0,943) je jen důsledek toho, že říká „cesta" skoro všude.
  - ⚠️ **Síť ale vyšla o 7,3 p. b. horší, než tvrdí notebook** (88,2 proti 95,5 %) — a to
    zůstává **nevysvětlené**. **Do vyřešení se nesmí tvrdit, že model dává 95 %.** Histogram
    naopak vyšel 78,0 % proti ~80 % z notebooku, což potvrzuje celý měřicí řetěz.
    - Hypotéza „95,5 % je z trénovací sady" **ověřena a vyvrácena**: `Trainer.Train` ukládá do
      jména vah `val_sparse_categorical_accuracy` a `validation_data` je `test_dataset`, tedy
      **právě těch 50 snímků**. Je to ale **maximum přes epochy**, takže ta sada slouží i jako
      validační — číslo je vychýlené výběrem nejlepší epochy (desetiny bodu, ne sedm).
    - **Nový hlavní podezřelý:** není známo, **z kterého checkpointu `Model61.1_int8.tflite`
      vznikl** — `SaveTFLite` exportuje právě načtený model a poslední stav notebooku načítá
      váhy **Model96.2**. Ten `.tflite` tedy nemusí být checkpoint s 0,9546 vůbec.
    - ⚠️ **Referenční float model v repu není žádný:** `Model61.1.tflite` má nejen dynamické
      tvary, ale i **int8 váhy** — `SaveTFLite` ho vyrábí s `optimizations=[Optimize.DEFAULT]`
      bez `representative_dataset`, což je dynamic-range kvantizace. Dokumentace o něm psala
      „float"; opraveno.
    - ✅ **Float model změřen — kvantizace to NENÍ.** `Model61.1_float.onnx` (z `.h5`, jehož
      jméno to číslo nese) dá **88,16 %** proti int8 **88,23 %**; rozdíl 0,07 p. b. a float je
      o vlásek *horší*. **Pět hypotéz je tím zamítnutých měřením** (kvantizace, jiný checkpoint,
      naše rekonstrukce sady, pořadí kanálů, vzorkování při zmenšení, „novější snímky jsou
      těžší") — tabulka je v [semantic-segmentation.md](semantic-segmentation.md). Mezera stojí.
      Zbývá změřit to **jejich kódem** (`ModelAccuracy` v Colabu); pokud dá taky 88 %, pak to
      číslo **nepatří k téhle sadě** — `fnTest` obsahuje id z **června 2022**, ačkoli model je
      z **února 2021**, takže tehdejší testovací sada byla nutně jiná a nelze ji zrekonstruovat.
    - ✅ **Náš export sady je věrný:** na **originálním `ds_train`** z Drive vyjde 88,15 %, na našem
      exportu 88,16 %. Přidán `--truththreshold=` — originál má masky **0/1**, náš export 0/255,
      a při prahu 128 by originál vyšel celý nesjízdný, tedy nesmyslná čísla.
    - ✅ **RGB potvrzeno měřením, ne jen odvozením:** RGB 88,2 % proti BGR **77,2 %**.
    - ⚠️ **„Síť vyhrává" neplatí napříč sadou:** na `ck*` (32 snímků, 2019–21) má síť
      87,4 % / IoU 0,812 proti histogramu 71,2 % / 0,659, ale na `cl4*` (18 snímků, 2022) je
      **histogram nepatrně lepší** (90,3 / 0,899 proti 89,6 / 0,886). Celkovou výhru táhne
      starší, rozmanitější část sady.
    - **Léčba dynamických tvarů:** vznikají tím, že `TFLiteConverter.from_keras_model` neznal
      vstupní tvar, takže cílovou velikost každého z pěti `UpSampling2D` počítá za běhu
      (`Shape → StridedSlice → Mul → ResizeNN`). V hotovém souboru to opravit nejde — musí se
      **exportovat z Kerasu s pevným `tf.TensorSpec((1,128,128,3))`**. Hotové to má nový
      [`Src/Colab/ExportFloatModel.ipynb`](../Src/Colab/ExportFloatModel.ipynb), který vezme
      `.h5` s **tím správným checkpointem** a **ověří, že tvary jsou statické** (počet zbylých
      `Shape`/`Slice` uzlů + běh na šumu), místo aby to tvrdil. Změří se pak **týmž měřidlem**
      jako int8, takže obě čísla budou srovnatelná nejen sadou, ale i kódem.
  - **Nejhorší snímek vysvětluje mechanismus** ([obrázek](media/truth-ckhfbvg54001g3r63mnib1vhv.png)):
    listnatý lesní podklad, pravda „nic není sjízdné", histogram tvrdí 93 % — suché listí mu
    padá do barev cesty. Zároveň je to důkaz, že ta nulová maska je správná, ne rozbitá.
  - **Histogram v plném rozlišení dá 78,2 %**, tedy proti 128×128 rozdíl v šumu — zmenšení na
    rozměr sítě ho na téhle metrice nestojí nic (o přesnosti hranic to nevypovídá).
  - Ověřeno předtím i na **syntetickém páru se známou odpovědí** (šedá cesta / zelená tráva,
    pravda 50 %): síť IoU 0,999, histogram 0,984.
  - ⚠️ **`--truth=` se rozvinulo proti pracovnímu adresáři**, takže z `bin\...\net10.0` se
    `models/testset` nenašlo, ačkoli výchozí model se už proti kořeni repa řeší
    (`RepoPaths`). Jeden přepínač tedy byl relativní k jinému místu než druhý. Opraveno
    přes `RepoPaths.Resolve`; hláška o neexistujícím adresáři teď říká i to, proti čemu
    se cesta řešila.
  - ⚠️ **Sám jsem do toho helperu na klíč napsal tichý fallback a hned to stálo hledání.**
    `except Exception: pass` kolem `userdata.get` plus fallback na `getpass` znamenalo, že když
    tajemství nebylo dostupné, `getpass` v Colabu vrátil **`dict`**, ten se poslal LabelBoxu jako
    `api_key` a přišlo **„Invalid API key"** — tedy hláška o špatném klíči v situaci, kdy žádný
    klíč nebyl. Hodinu by se ověřoval klíč, který je v pořádku. Léčba: helper **nepolyká výjimky**
    (vypíše, co `userdata` řeklo), **přijme jen neprázdný `str`** a **interaktivní dotaz nemá
    vůbec** — v „Run all" je prompt horší než jasná chyba. Opraveno v obou notebooících.
    Připomínka, že pravidlo o tichém fallbacku z [CLAUDE.md](../CLAUDE.md) není o cizím kódu.
  - ⚠️ **Legacy LabelBox API je vypnuté, takže velký notebook si data stáhnout neumí.** Když
    se klíč konečně dostal na server, `lb.get_project()` **prošel** (klíč je v pořádku
    a oprávnění *Project lead* stačí) a spadlo až `project.label_generator()` na
    `GraphQL validation error` — ten dotaz na serveru **neexistuje**. Připnutí SDK na 3.x proto
    nepomáhá; změnila se serverová strana, ne klient. Export je přepsaný na dnešní
    `project.export()` → `ExportTask` → `get_buffered_stream()` (API dohledané v dokumentaci,
    ne z hlavy) a masky se tahají s `client.headers`. Cela 9 velkého notebooku je označená
    jako nefunkční — důsledek: **trénink se dnes nedá zopakovat jedním kliknutím**.
  - ⚠️ **Dnešní LabelBox klíče nejsou JWT** (47 znaků, neprůhledný token), kdežto ten z roku
    2022 JWT byl. Moje diagnostika z toho udělala „!! tohle není klíč", což byl **planý poplach
    z mého předpokladu**. Teď oba formáty rozlišuje a u neprůhledného říká rovnou, že se
    z hodnoty nepozná nic a rozhodne až přihlášení.
  - ✅ **Těch 50 jmen jsou id LABELŮ**, ne data rows — zjištěno tím, že export proto zkouší
    `data_row.id`, `data_row.external_id` i `label.id` a **počítá, které pole zabralo**
    (bez toho by neúspěšný filtr vypadal jako prázdný projekt). Potvrdil to i chybový stream,
    kde se naše jména objevila jako `label_id`.
  - ⚠️ **Autorizační hlavička nepatří na podepsané URL.** Masky sedí na `api.labelbox.com`
    a `client.headers` potřebují; **snímky** jsou na podepsané URL do cloud storage, kde ta
    hlavička způsobí chybovou odpověď — a ta spadne až v PIL jako „cannot identify image file",
    tedy **o dva kroky dál, než je příčina**. Stahování teď volí hlavičky podle hostu a při
    neobrázku vypíše prvních 200 B odpovědi.
  - ⚠️ **Část našich testovacích labelů se z LabelBoxu nevyexportuje** —
    `SchemaInconsistencyException`: mají anotaci nástrojem, který dnes **není v ontologii**
    projektu (ontologie má 4 schema id, chybí nejméně 5 dalších). Opravit to jde jen
    v LabelBoxu (připojit nástroj k ontologii), jinak bude sada menší — a pak už **není přesně
    ta**, na které vznikla čísla 0,9546 / ~0,80, což se musí u srovnání říct. Kolika snímků se
    to týká, teď notebook vypíše číslem.
  - ⚠️ **Přitom se opravila chyba v čerstvé dokumentaci:** psal jsem, že runtime jede na
    `RoadProbabilityNew`. Nejede — `ARBotRuntime.BuildBackProject()` i všechna měřidla berou
    `RoadProbability` a ta „New" tabulka je **nepoužitá**. Jméno „New" neznamená „aktuální".
- ⚠️ **V tom notebooku byl natvrdo LabelBox API klíč s platností do roku 2042** a pravidlo „vše
  v repozitáři" v [CLAUDE.md](../CLAUDE.md) přihlašovací údaje nevyjímalo — teď je tam výjimka
  a klíč se čte z **Colab Secrets** / proměnné prostředí (`LABELBOX_API_KEY`, helper
  `LabelBoxApiKey()` v cele 9, padá hláškou místo tichého `None`). Zachránilo to jen to, že soubor
  ještě **nebyl commitnutý**, takže se obešlo přepisování historie; klíč autor přesto zneplatnil
  a vydal nový — **4 týdny platnosti, oprávnění Project lead, ne Admin** (notebook z LabelBoxu
  jen exportuje jeden projekt, na to Admin nepotřebuje). Zkrácena i podepsaná URL exportu
  v zakomentovaném řádku (expirovala 2020, tedy neškodná, ale mate).

## 2026-09-06

- **Sémantická segmentace sjízdnosti neuronovou sítí (`backproject=nn`)** — druhá implementace
  `IBackProject` vedle histogramu barev. Vzniklo z dotazu autora, jak dělat inferenci modelu
  z `models/` efektivně na Orange Pi 5 Ultra. Podrobně:
  [semantic-segmentation.md](semantic-segmentation.md).
  - **Nejdřív se muselo zjistit, co ten model vlastně je** — rozparsováním TFLite flatbufferu:
    U-Net s MobileNetV2 bloky, vstup `[1,128,128,3]`, výstup `[1,128,128,2]`, **112,5 MMAC**.
    Klíčový nález: **float varianta má dynamické tvary** (deklarovaný výstup `[1,1,1,2]` je
    placeholder), takže se převést nedá — použitelná je jen `Model61.1_int8.tflite`.
  - **Zvolen ONNX Runtime**, ne TFLite runtime: jeden NuGet nese nativku pro win-x64 i linux-arm64,
    takže v simulaci i na robotu běží **týž kód**. Ověřeno publishem pro OrangePI — v `-r linux-arm64`
    je správné `libonnxruntime.so` (24,5 MB), publish naroste 45 → **70 MB**.
  - **Předzpracování se našlo v ARBot2** (`EdgeTPUDll/EdgeTPU.cpp`) — pořadí kanálů **RGB**
    a `v/255`. Bez toho zdroje by to byl odhad: model má vstupní kvantizaci
    `scale=0,00452 zp=9`, tedy posílat syrové bajty 0..255 by byl systematický posun, který by
    se projevil jen jako trochu horší segmentace.
  - **Kvantizace se schovala dovnitř modelu** (`models/tflite2onnx.py` zahodí úvodní
    `DequantizeLinear` a závěrečný `QuantizeLinear`): float na hranici, int8 uvnitř. C# strana pak
    nemá žádné magické konstanty a `OnnxBackProject` kvantované I/O **odmítá** — jinak by
    špatná konstanta byla tichá vada, ne chyba.
  - **Výstup se normalizuje součtem kanálů**, aby práh 128 dal totéž rozhodnutí jako původní
    `out[0] < out[1]`. Model končí sigmoidou, takže součet kanálů není 1 (naměřeno 0,85–1,18) —
    bez normalizace by se rozhodnutí lišila. Hlídá to test.
  - **Hotovo a ověřeno na Windows:** 14 testů (integrační se přeskočí, když model chybí), build
    x64 i publish OrangePI, běh `ARBot.Headless virtualhw=true backproject=nn` (síť se založí
    dvakrát — po jedné na kameru), chybějící model **shodí start** s hláškou v crash logu místo
    tichého návratu k histogramu.
  - **Měřidlo `ARBot.Analyze backproject`** — čas obou převodů nad snímky ze záznamu a shoda
    jejich verdiktu. Nad `records/20260823-182213.rec` (Release, 80 snímků): síť **11,3 ms**
    (int8) / **6,9 ms** (float) proti **2,4 ms** histogramu, **shoda rozhodnutí 97,4 %**.
    Uložené PNG potvrzuje, že síť kopíruje hranici cesty správně.
  - ⚠️ **Shoda 97,4 % je kontrola implementace, ne důkaz kvality** — na simulované scéně se šedou
    cestou a zelenou trávou má histogram snadnou úlohu. První pokus o měření nad záznamem ze
    zařízení (`20260902-222601.rec`) skončil shodou 41 %, než se ukázalo, že je natočený **za tmy**
    (histogram tam označí 92 % plochy za sjízdnou) — pro porovnání kvality je nepoužitelný.
  - **Rozpracováno / další krok:** (1) **změřit na Orange Pi** — jediné číslo, které rozhoduje;
    na vývojovém PC stojí síť při dvou kamerách po 30 fps 68 % jednoho jádra. (2) Zjistit, jestli
    je na ARM rychlejší int8 nebo float varianta (na x86 vyhrává float). (3) Změřit dopad menšího
    rozlišení (128×128 proti plnému snímku) na hranice cesty a occupancy grid. (4) Teprve pak
    případně NPU (RK3588) — postup je v dokumentu.
  - ⚠️ **Z `models/` během dne zmizel `Model61.1_int8_edgetpu.tflite`**, který tam ráno byl.
    Pro ONNX cestu je bez užitku (kompilát pro Coral se nekonvertuje) a originál je v ARBot2,
    odkud se modely kopírovaly.

- **`nasad.ps1` nasazuje i `config/` a `OSM/`** (na přání autora). Do té doby se profily a mapy
  nenasazovaly vůbec a musely se kopírovat ručně — a poznalo se to až tím, že se změna
  v profilu na robotu neprojevila, ačkoli skript hlásil úspěch. Přesně to hrozilo
  s `gpsposstd=30`.
  - **Kopírují se do datového adresáře `~/arbot`**, ne vedle binárek — tedy tam, odkud je
    aplikace čte. Původní námitka v komentáři („dvě kopie týchž map by matly, která se
    používá") tím platí dál, jen se řeší nasazením na to jediné správné místo.
  - ⚠️ **Repo vyhrává**, takže ruční úprava na robotu se přepíše. Aby nezmizela potichu,
    skript před kopií porovná MD5 a **vypíše soubory, které se liší**. Vypnout `-NoData`,
    jiný cíl `-DataDir`. Záznamy a logy se netýkají — rozbaluje se jen `config/` a `OSM/`.
  - **Ověřeno lokálně**: PowerShell parser bez chyb, sběr hashů dá 21 souborů se stejnými
    relativními cestami, jaké vrací `md5sum` na Pi, a `tar` zabalí `config/` + `OSM/` do
    2,8 MB. **Na robotu nespuštěno** — došla mu baterie.
  - CRLF v profilech nevadí, `ParamFile` dělá `TrimEnd('\r')` (ověřeno, byla to obava).

- **Prozatímní léčba ujíždějící polohy: `gpsposstd` jako parametr a nafouknutí na 30 m.**
  Na návrh autora („není to ideální, ale rychlé"). Sigma polohy z GPS byla natvrdo pole ve
  `FusionConfig`, ačkoli na klíč `gpsposstd` odkazoval popis `gpsdopsigma` — teď je to skutečný
  parametr, takže jde do účinné konfigurace, a tedy i do záznamu, a dá se A/B měřit z příkazové
  řádky.
  - **Násobek není odhad:** `K ∝ 1/σ`, takže `τ = 1/(K·f) ∝ σ` — nafouknutí σ o `m` prodlouží
    časovou konstantu m-krát. Aby `N` korelovaných vzorků neslo informaci jednoho, je
    `σ_eff = σ·√N`; při `N = 10 Hz × 40 s = 400` vychází **20×**, tedy `gpsposstd` 1,5 → **30 m**.
    Předpoklad: `τ` 57 s → ~19 min, drift 5,5 → ~0,28 m/min, hlášená `P` z 0,074 m na řádově metr.
  - **Jen v `config/pi-provoz.cfg`, ne jako default** — virtuální GPS v simulaci má šum bílý,
    takže tam by nafouknutí odhad zhoršilo.
  - ⚠️ **Násobek je změřený jen pro stání**; za jízdy `T_d` neznáme, takže tam může být moc.
    Příznak: globální navigace se začne opožďovat. A **neřeší to příčinu** — správně je decimace
    nebo offset GPS jako stav EKF.
  - **Pro tenhle problém je to možná lepší než decimace:** drží korekce plynulé a drobné, kdežto
    decimace by je dávala v periodických větších krocích a world-kotvený grid snáší plíživý posun
    líp než skoky.
  - **Neověřeno na datech** — je to predikce z modelu. Ověřit `ARBot.Analyze gps` nad novým
    záznamem ze stání: drift a `τ` se mají posunout právě o ten násobek.
  - **Odkazy:** [ekf-fusion.md](ekf-fusion.md#prozatímní-řešení-nafouknutá-gpsposstd-2026-09-06),
    [configuration.md](configuration.md), `GpsPosStdTests` (4 testy).

- **⚠️ „V náhledu chybí tlačítko Power off" — dvě různé příčiny a jedna ošklivá past.**
  Z hlášení autora. Tlačítko přitom bylo hotové i nasazené.
  - **Na Windows se neukazuje záměrně:** `poweroffcmd` má na Windows default `null`, takže
    `onPowerOff` je `null`, `PowerOffAvailable=false` a skript tlačítko skryje. Stránka běží bez
    hesla a nemá umět vypnout vývojový stroj. Vyzkoušet to lokálně jde přes
    `poweroffcmd=cmd /c echo test`.
  - **⚠️ Na robotu dostupné BYLO** (`status.json` hlásil `"poweroff":true`) — autor jen měl
    **otevřenou záložku z doby před nasazením**. Náhled je jednostránková aplikace: načte se
    jednou a dál už jen dotazuje stav. Po nasazení tedy v otevřené záložce běží **stará stránka
    a starý skript**, zatímco **hlavička ukazuje novou verzi** — ta se totiž čte ze stavu, ne ze
    stránky. Chybějící tlačítko pak vypadá jako nenasazená funkce a hlavička u toho lže.
    `Cache-Control: no-store` s tím nic nenadělá, protože se nic znovu nenačítá.
  - **Jak se to ověřilo bez robota** (došla mu baterie): stránka se vytáhla z konstanty
    `WebStatus.Html`, podstrčil se jí přesně ten JSON, který robot v 15:42:59 hlásil, a načetla
    se v prohlížeči — tlačítko se ukázalo. Tím padly hypotézy „chybí v HTML" i „cache".
  - **Léčba:** do stránky se otiskne **verze binárky, která ji poslala** (`@VERZE_STRANKY@`
    v `ToHtml`), skript ji porovnává s verzí ze stavu a při neshodě ukáže oranžové varování
    a **jednou** se sám přenačte. Pojistka je v `sessionStorage`, aby se to nemohlo zacyklit,
    kdyby server dál posílal starou verzi. Ověřeno v prohlížeči na obou případech.
  - **Dva strukturální testy nad vygenerovanou stránkou**, protože ten řetěz (HTML tlačítko →
    `id` → obsluha ve skriptu → příznak v JSONu) nedržel pohromadě nic než pozornost: každé
    `getElementById('x')` musí mít `id="x"` a každé `onclick="f()"` musí mít `function f(`.
    Jedno chybějící `id` shodí obsluhu odpovědi výjimkou a stránka pak **tiše ukazuje stará
    čísla** — táž třída poruchy jako ztracený escape z 5. 9. Runtime 81 testů (+5).
  - **Rozhodnutí autora:** na Windows nechat tlačítko **mizet**, nezešedlovat s důvodem.
  - **Odkazy:** `Src/ARBot.Runtime/Web/WebStatus.cs`,
    `Src/ARBot.Runtime.Tests/Web/WebStatusHtmlTests.cs`, [headless.md](headless.md).

- **⚠️ Kurz z VN100 je o −59° vedle — a před čtyřmi dny byl správně.** Z pozorování autora
  „kurz robotu nesouhlasí s jeho reálným kurzem podle mapy“, měřeno nad
  `records/test/20260906-082403.rec`. Celý rozbor v
  [imu-and-frames.md](imu-and-frames.md) (sekce *Kurz z VN100 byl 6. 9. 2026 o −59° vedle*).
  - **Změřeno:** `IMU yaw − GPS kurz` = **−59,2°** (688 vzorků nad 0,3 m/s). Je to
    **konstantní posun**, ne otočené znaménko: robot jel tam a zpět a rozpor byl před otáčkou
    −60,3°, po ní −58,3°. **Chyba není v GPS** (Doppler sedí na směr posunu polohy na +2,9°,
    tedy dvě nezávislé větve přijímače), **není v našem kódu** (v cestě VN100 se od 2. 9.
    změnilo jen přidání `Name`) a **není v gyru** (rozpor se otáčkou o 180° nezměnil).
  - **Klíčové srovnání:** týž senzor měl 2. 9. (`20260902-230138.rec`) rozpor **−0,25° ± 4,3°**.
    Není to tedy vlastnost montáže ani převodu rámců — mezi 2. a 6. 9. se změnilo něco
    **na senzoru nebo na robotu**.
  - **Kde vada není:** samotné magnetické pole je v obou záznamech téměř stejné (`|B|` p50
    0,446 → 0,436 G, sklon 59,6° → 61,6°) a **kurz přepočtený z pole** je proti GPS +12,7°
    resp. −5,6°, tedy řádově deklinace. Rozdíl *kurz z pole − yaw ze senzoru* přitom vyskočil
    z +18,8° na +58,4°. → **Magnetometr měří skoro totéž, ale atitudové řešení VN100 se od
    něj odtáhlo.** Přepočet je ověřený proti **zdravému** senzoru: v `records/20260902-222601.rec`
    (41 916 vzorků) je `kurz z pole − yaw` **+4,25° ± 8,2°**, tedy řádově deklinace.
  - **Dopad:** fúze kurz **neváží, přebírá** — `odhad − IMU yaw` = **−0,01° ± 0,21°**.
    Chyba kompasu jde 1:1 do `RobotState.Theta`, tedy do mapy, mrkve i korelace s mapou.
  - **Neprokázáno:** proč se řešení VN odtáhlo. Kandidáti k **read-only** ověření přes `VNRRG`:
    registr 35 (VPE heading mode — Relative by dal přesně takový konstantní offset od zapnutí),
    44 (HSI mode), 23, 26. A **měkké železo není vyloučené**: záznam má jen dva směry o 180°,
    kde je od konstantního posunu nerozlišitelné (dvě periody na otáčku). **Další krok: projet
    smyčku** přes všech osm oktantů a report pustit znovu. Software se zatím neopravuje —
    offset v kódu by zabetonoval hodnotu, která se sama změnila.
  - **Vedlejší nález:** medián `|a|` je **10,51 m/s²** v obou záznamech, tedy **7,2 % nad *g***;
    sklon pole 61–62° proti tabulkovým ~66°. Na kurz to přímo nemá vliv, ale kalibrace senzoru
    to nezlepšuje.
  - **Nástroj:** `ARBot.Analyze heading` dostal čtyři bloky pro záznam **bez ground truth** (tedy
    ze zařízení) — závislost rozporu na kurzu (tři modely + harmonický rozklad, který se
    **odmítá počítat** pod 5 z 8 oktantů), koho odhad fúze následuje, kontrola GPS kurzu
    směrem posunu polohy a rozbor syrového pole (`|B|`, sklon, kurz z pole) — plus `--csv=`.
    Report také **přestal číst snímky kamer**: průchod 12GB záznamem trvá **1,3 s místo minut**.
  - **Prověření senzoru ze záznamu** (nový příkaz **`ARBot.Analyze vn100`**, na dotaz autora
    „jsi schopen tu VN100 nějak prověřit?“ — senzor není připojený k vývojovému stroji, ale
    záznam nese všechno, co poslal):
    - **Senzor si je jistý — a to je sám o sobě nález.** `YprU` (jeho vlastní 1σ pro yaw) je
      **0,233°** (p50, max 0,671°), zatímco skutečná chyba je 59°. Na 2. 9. to bylo 0,053–0,139°,
      takže zhoršení **zaznamenal**, jen řádově jinak. A protože `DefaultMeasurementMapper` bere
      `OrientationUncertainty.X` **přímo jako σ měření `IMU/heading`**, je to i vysvětlení, proč
      fúze kurz přebírá 1:1 — senzor si řekl o důvěru 0,23° a dostal ji.
    - **Zpětná vazba od magnetometru je slabá i tam, kde je.** Zesílení `K` z regrese
      `(Δyaw/Δt − ω_z)` na `(kurz z pole − yaw)`: `20260902-225743` **+0,0021 ± 0,00044 1/s
      (4,8σ)**, tedy časová konstanta **~480 s**; `20260906-082403` **+0,00018 ± 0,00035
      (0,5σ)**. ⚠️ **Neříká se „vazba se vypnula“** — liší se to jen na ~2σ a regresní útlum
      tlačí `K` k nule. Pevně platí: časová konstanta je **řádu minut**, takže **kurz při
      náběhu ovládá celý běh** — a `heading` to vidí model-free (rozpor po minutách
      −54/−61/−61/−49/−59, tedy **neklesal**).
    - **Klidový bias gyra** je −35 až +25 °/h, tedy na 59° za 5 minut ani zdaleka nestačí:
      **chyba není nabraná za běhu, ale už při náběhu.**
    - **Dvě pasti při psaní reportu**, obě z toho, že kurz z pole je sám vadný: proklad driftu
      přes celou dobu vydal **812 °/h** (ačkoli rozpor proti GPS 5 minut stál) — po otáčce
      o 180° skočí chyba pole, ne yaw; a `K` je kvůli šumu ve vysvětlující proměnné jen
      **horní odhad**. Obojí je v kódu i v dokumentaci pojmenované.
    - **Na registry to nestačí** (35 VPE heading mode, 44 HSI, 23, 26) — v záznamu nejsou,
      chce to připojený senzor a read-only `VNRRG`. Na vývojovém stroji je COM5 vidět jako
      *Unknown* (odpojený), takže živě to teď nejde.
  - **✅ PŘÍČINA NALEZENA na živém senzoru** (autor připojil robota kabelem a dal souhlas
    zastavit headless). Nový read-only skript **`deploy/vnprobe.sh`** přečte registry přes
    `VNRRG` a dá je vedle referenčního exportu `vn100-2026-7-8-nastavei z arbot2.sencfg`
    v kořeni repa. **Ze čtrnácti registrů se liší právě dva — a oba jsou kurzově kritické:**
    - **35 (VPE Basic Control): `1,1,1,1` místo `1,0,1,1`**, tedy heading mode **`Relative`
      místo `Absolute`** (SDK v repu: `Absolute=0, Relative=1, Indoor=2`). V *Relative* není
      yaw kurz k severu, ale k tomu, kde senzor naběhl — což vysvětluje úplně všechno
      naměřené: konstantní posun nezávislý na kurzu, stálý během jízdy, jiný mezi sezeními,
      a nulová zpětná vazba od magnetometru.
    - **23 (Magnetometer Compensation): jednotková matice a nulový bias** místo matice
      s diagonálou 1,08–1,22 a biasu **−0,274 G** (což je víc než polovina zemského pole).
      Potvrzuje to sám senzor: registr 27 (kompenzované pole) a 54 (syrové) hlásí **totéž**,
      takže se nekompenzuje nic, a onboard HSI je vypnuté (reg 44 `Off`). Odtud i `|B| =
      0,400 G` proti referenci 0,482 G v registru 21.
    - **Rámce jsou v pořádku** (reg 26 `diag(−1,1,−1)` sedí s exportem), stejně jako VPE
      tuning a referenční vektory. Vypadá to na **částečný factory reset** mezi 2. a 6. 9.;
      čím a kdy, se určit nedá.
    - ⚠️ **Poctivě:** *v tu chvíli* yaw na pole seděl (reg 27 dal `−51,86°`, z jeho pole
      a zrychlení vychází `−51,9°`). Není to protidůkaz — v *Relative* se kurz při náběhu
      z magnetometru inicializuje a robot od zapnutí **stál**, takže neměl kde nabrat rozdíl.
      Rozejde se to až otáčením.
    - ⚠️ **Neopraveno.** Oprava je zápis `VNWRG,35` + `VNWRG,23` a `VNWNV` do flash — to je
      záměrně mimo diagnostiku a čeká na pokyn. Navíc hodnoty z exportu jsou **rok staré**
      (z ARBot2), takže obnovit je je jen první krok; kalibraci je správně **změřit znovu**
      otáčením robotu — touž smyčkou, kterou stejně chce `heading`.
    - **Dvě pasti při psaní skriptu:** `stty ... min 0 time 0` udělá čtení neblokující, takže
      `cat` skončí hned na EOF (první běh zachytil **jeden bajt** a vypadalo to, že senzor
      mlčí) — správně je `min 1 time 0`. A po zastavení služby zůstává senzor v **binárním**
      režimu, takže ASCII odpovědi jsou utopené v ~9 kB/s dat a musí se tahat `grep -ao` přes
      celý vzorek; řádkový grep čtyři z nich minul.
  - **✅ OPRAVENO A ZAPSÁNO DO FLASH** (na pokyn autora; ten doplnil, že kalibraci
    magnetometru **vymazal záměrně** — VN100 mimo robota hlásila špatný směr, což sedí,
    protože kalibrace popisuje železo *kolem senzoru na robotu*. Na heading mode si
    nevzpomněl.) Nový skript **`deploy/vnrestore.sh`** (na rozdíl od `vnprobe.sh`
    **zapisuje**): reg 35 → `1,0,1,1`, reg 23 → kalibrace z exportu, `VNWNV` do flash.
    - **Že to opravdu zabralo, je vidět na chování, ne jen na zpětném čtení:** kurz se po
      zápisu **rozjel** z azimutu −51° přes −76 / −96 / −117 a **za ~100 s se usadil na
      −128,5°**. V *Relative* by se nehnul. Praktický důsledek: **po zapnutí potřebuje kurz
      řádově dvě minuty, než se srovná** — sedí to s časovou konstantou „řádu minut"
      naměřenou ze záznamu.
    - ⚠️ **Že je ta kalibrace správná, prokázané NENÍ.** Kurz se jejím zapnutím otočil
      o ~78° a stojící robot nemá proti čemu to rozhodnout. Po kompenzaci `|B| = 0,549 G`
      proti referenci 0,482 G (+14 %) a sklon 55,6° proti 60,9°; bez ní 0,400 G (−17 %)
      a 63,3°. Ani jedno nesedí — jenže **měřeno uvnitř budovy**, kde pole deformuje stavba.
      **Rozhodne až jízda venku** (autor ji plánuje) a `ARBot.Analyze heading` / `vn100`.
    - ⚠️ Trvalost je ověřená jen zpětným čtením (registr se čte z RAM); skutečný test je
      vypnout a zapnout robota. A `VNWNV` uložil i to, co do RAM zapsal driver při startu
      (ADOR=0, binární výstup 1) — neškodné, ale flash se tím s exportem rozešla.
  - **Odkazy:** [imu-and-frames.md](imu-and-frames.md),
    [record-replay.md](record-replay.md#heading-nesedí-absolutní-reference-kurzu),
    [record-replay.md](record-replay.md#vn100-prověření-samotného-senzoru-ze-záznamu),
    [deploy/README.md](../deploy/README.md), `deploy/vnprobe.sh`, `deploy/vnrestore.sh`,
    `Src/ARBot.Analyze/HeadingReferencesReport.cs`, `Src/ARBot.Analyze/Vn100Report.cs`.

- **⚠️ Regrese z téhož dne: hlídka zamrzlého streamu shodila KAŽDÝ grab z obou D435.**
  Našlo se to náhodou při kontrole robota po zápisu do VN100 — v journalu se obě kamery
  dokola odpojovaly a připojovaly.
  - **Změřeno:** na buildu `b41bd45` **0 reconnectů za 26 minut**, na `2b7bf5f` (nasazeném
    o dvě minuty později) **85 za 10 minut** na obou kamerách — a ani jeden snímek.
  - **Příčina:** `GetDataRGB`/`GetDataGray` frame **uvolní** (`using (f)`, je to i v jejich
    dokumentačním komentáři), ale `freezeWatch.Check(...)` četl `colorFrame.Timestamp`
    **až za nimi** → `ObjectDisposedException('VideoFrame')` při každém snímku.
  - **Proč to bylo těžké přiřadit:** výjimku chytá společný handler a hlásí ji jako
    „cteni snimku selhalo (**odpojeno?**)", takže to vypadá na USB nebo kabel. A v journalu
    **není ani jedna hláška „zamrzla"** — hlídka sama nikdy nespustila, jen ji shodilo
    čtení, které si k ní přidalo.
  - **Léčba:** razítka se čtou **dokud frame žije** (`rawColorStamp` / `rawDepthStamp`) a do
    hlídky jdou ta. Obě platformy (`HALArmbian` i `HALWindows`), build `x64` i `OrangePI`
    zelený, HAL testy 65/66 (padá jen `D435_GrabsFrame`, který chce fyzickou kameru).
    **Na zařízení neověřeno** — chce to nasadit `deploy\nasad.ps1`.
  - **Poučení, které stojí za zapamatování:** hlídka poruchy si přidala **nové čtení
    zdroje, o kterém nevěděla, že už je uvolněný** — a udělala tím horší poruchu, než
    kterou měla hlídat. Diagnostika nesmí sahat na data, jejichž životnost neřídí.
  - **✅ Ověřeno na zařízení** (autor nasadil a jel venku), po bězích v journalu:

    | běh | `disposed` | reconnectů | `power state` | špička paměti |
    |---|---|---|---|---|
    | starý build `2b7bf5f` bez opravy | **102** | 103 | 3 | 132 MB |
    | s opravou (běh, který umřel) | **0** | 3 | **93** | **1,8 GB** |
    | s opravou (běh po restartu) | **0** | 3 | 0 | ~140 MB |

- **⚠️ Druhý nález z téhož venkovního testu: když se D435 nedá znovu vyčíst, proces sežere
  paměť a umře.** Levá kamera po nasazení nenaběhla a `RealSenseShared.Query` hlásil
  **`QueryDevices selhalo: failed to set power state`** ~0,7×/s.
  - **Změřeno:** běh s **93** takovými selháními vyšplhal na **1,8 GB**, zatímco běhy bez
    nich stojí na **130–140 MB**. To je zhruba **25 MB na jeden neúspěšný dotaz**.
  - ⚠️ **Korekce původního závěru:** ten běh **nespadl** — restart si vyvolal autor
    (tlačítko *Terminate*), takže `Scheduled restart job` v journalu je následek, ne pád.
    Tvrzení „runtime umře do ~2 minut" tedy **naměřené není**; naměřený je jen ten růst
    paměti. Jestli by to skončilo pádem, se neví.
  - **Kde vada NENÍ:** managed strana `Query` je v pořádku — `DeviceList` i každý `Device`
    jsou v `using`. Když ale `QueryDevices()` **hodí výjimku**, roste to na nativní straně,
    takže léčba nebude „něco dozavírat", ale **přestat se ptát každou sekundu** (backoff).
  - **Po restartu služby levá kamera naběhla** a od té chvíle je 0 chyb všech tří druhů —
    zásek je tedy přechodný.
  - **Neopraveno** — nález z běhu, ne úkol tohohle sezení.

- **Kvalita GPS ve fúzi a vypínání robota ze stránky.** Vzniklo z pozorování autora, že „robot
  hrozně moc cestuje s GPS": na náhledu ujela poloha na −570 m, **zatímco robot stál**.
  - **Diagnóza:** drift ~0,7 m/s soustavně jedním směrem, ale `v` ve stavu **nula** — a protože
    `EKFModel.PredictState` posouvá polohu jen o `v·dt`, nemohla ji hýbat predikce. Zbývala měření,
    tedy GPS. V kódu se pak ukázalo, že `DefaultMeasurementMapper` bral **každý** fix s `IsFixed`
    a dával mu **vždy** sigmu 1,5 m; počet družic a DOP `GPSState` nese, ale nikdo se na ně nedíval.
    Mise Robotour přitom kritéria kvality dávno má (armování depa) — fúze byla jediné místo bez nich.
  - **⚠️ Druhý nález v cestě GPS:** `uBloxGps` jen **přetypovával** `fixType` (UBX-NAV-PVT) na
    `FixQuality` (z NMEA GGA), ačkoli ty výčty spolu nesouvisejí. **Samotný mrtvý odhad** (bez
    družic) se tak tvářil jako platný `GpsFix` — a přesně takové řešení ujíždí jedním směrem, když
    robot stojí; naopak **GNSS + mrtvý odhad** (dobré řešení) se zahazovalo. Převod je teď výslovný.
  - **Léčba ve fúzi:** sigma se násobí DOP (`gpsdopsigma=`, to je ta podstatná část — kvalita je
    spojitá veličina) plus volná brána na družice a DOP (`gpsminsat=` 4, `gpsmaxdop=` 10). **Neznámá
    hodnota není špatná hodnota** — přijímač, který je nehlásí, projde. Verdikt je veřejná statická
    funkce, aby ji sdílela fúze i stránka.
  - **GPS na stránce:** fix, družice, DOP, sigma — nebo „GPS se NEPOUŽÍVÁ" s důvodem. Přibylo proto,
    že ze stránky **nešlo poznat ani to, jestli robot má fix**; muselo se to hledat čtením kódu.
  - **Power off** (pokyn autora): `POST /poweroff` zastaví runtime a pak vypne desku příkazem
    z `poweroffcmd=` (na Windows prázdný, tlačítko se neukáže). Odpověď se posílá **až po pokusu**,
    aby se selhání dozvěděla obsluha.
  - **Ověřeno na Windows** v simulaci (1 211 testů Common, 76 Runtime, 58 HAL + 1 pád
    `D435_GrabsFrame`, který chce fyzickou kameru; build `x64` i `OrangePI`): stránka ukazuje GPS
    fix/družice/DOP/sigmu, s `gpsmaxdop=0.5` se fix odmítne a je to vidět na stránce i v logu
    (rate limit funguje — z 5 fixů/s zbyly 2 hlášky za 20 s).
  - **⚠️ Neověřeno na zařízení a příčina těch 570 m NENÍ potvrzená.** Robot byl v době opravy
    vypnutý, takže se neví, co přijímač tehdy hlásil — je možné, že fix vypadal dobře a příčina je
    jinde. Právě proto ta kvalita přibyla do náhledu. Vypínání taky nezkoušeno na skutečné desce.
  - **Odkazy:** [ekf-fusion.md](ekf-fusion.md#kvalita-gps-fixu-brána-a-sigma-podle-dop-2026-09-06),
    [decisions.md](decisions.md) (tři záznamy), `SystemPower`, `UBloxFixQualityTests`,
    `GpsKvalitaTests`.

- **⚠️ Zamrzlý barevný stream pravé D435** — z pozorování autora „z pravé kamery chodí pořád stejný
  snímek". Kvůli tomu vznikl nový rozbor **`ARBot.Analyze cameras`** (kolik různých obrazů, nejdelší
  série totožných, razítka streamů, `--skip` na konec záznamu, `--png` na uložení snímku).
  - **Nález nad `20260906-082403.rec`** (11 min): `Right 740112071021` má **1 různý barevný obraz ze
    100**, zatímco hloubka jede (100 různých) — a je to **týž obraz od začátku do konce** (otisk
    `9843eac7a2c6d82f`). `Left` je v pořádku ve všech třech vrstvách. Zamrzlý snímek je **skutečná
    fotka**, ne černo — stream se rozjel a pak se zastavil.
  - **Kde vada je:** stojí i **razítko** barevného snímku, zatímco hloubkové běží. Driver kopíruje
    obojí každý grab z téhož framesetu, takže librealsense vrací pořád tentýž barevný snímek —
    **naše kopie je v pořádku**, vada je v librealsense / na USB / v senzoru.
  - **Není to trvalé:** táž kamera 2. 9. 2026 (`20260902-225743.rec`) dodávala 60 různých ze 60.
  - **⚠️ Aplikace to nepozná** — snímky chodí 10 Hz, `IsError` hlásí OK, na stránce svítí kamera
    zeleně se stářím 12 ms, a přitom „cesta z RGB", occupancy grid i mise FreeRun běží nad nehybnou
    fotkou. Signál k detekci v datech **je** (stojící `RGBTimeStamp`), jen ho nikdo nečte.
  - **Léčba (pokyn autora: „ať se to snaží probrat"):** `StreamFreezeWatch` v `ARBot.HAL` hlídá
    razítka streamů a při stání delším než **5 s** driver **zboří pipeline** — příště ji nastartuje
    znovu, stejnou cestou jako u zaseknutého streamu bez snímků. Během reconnectu kamera **hlásí
    chybu**, což je žádoucí: porucha je konečně vidět místo klamného OK. Práh je volný schválně
    (pomalá expozice v šeru dělá opakované snímky, ale razítko se hýbe). Logika je společná pro
    obě platformy a má **7 testů** na podvrženém čase; `FrozenStreamRestarts` se vede zvlášť od
    `StallRestarts`, protože „snímky nechodí" a „snímky chodí, ale jsou stejné" jsou jiné poruchy.
    **Neověřeno na zařízení** — jestli se kamera restartem probere, ukáže až běh na robotu.
  - **Odkazy:** [hardware.md](hardware.md), [record-replay.md](record-replay.md#cameras-chodí-z-kamer-opravdu-nové-snímky),
    `Src/ARBot.Analyze/CameraFramesReport.cs`.

- **⚠️ T265 nebyla vůbec napojená do pipeline — a po napojení se řeší relativní yaw.** Z pozorování
  autora „také se nehlásila T265": v záznamu o ní **není ani zmínka**.
  - **Příčina není v kameře:** `ARBotHW` ji zakládá bezpodmínečně, ale `BuildSensorSources` drátoval
    jen `hw.IMU`, `hw.GPS` a `hw.Motor` — **`hw.TrackingCamera` nikde**. Kamera běžela, otáčela
    pipeline, soupeřila na USB s oběma D435 a její `MeasurementArived` **nikdo neodebíral**: data
    neměla kam téct. Na stránce se přitom ukazovala jako senzor se stářím „—", tedy jako porucha.
    **Tím padá domněnka z 3. 9. „T265 by přidala 200 Hz"** — nepřidala by nic ani při plné funkčnosti.
  - **Napojeno** (pokyn autora „měla by se používat, pokud naběhne"). Není to ale jednořádková
    oprava: T265 nemá magnetometr, takže její yaw je o **neznámou konstantu** vedle severu a naivní
    napojení by ho poslalo do fúze jako kurz — tedy **vnutilo filtru libovolně otočený svět**.
  - **Řešení:** `IMUState.HasAbsoluteHeading` (verze formátu **3**; starší záznamy se čtou jako
    `true`, přesně tak se tehdy chovaly). Z relativního zdroje se **kurz neposílá vůbec** a místo
    něj jde do fúze **úhlová rychlost z rozdílu yaw** — v rozdílu se neznámá konstanta odečte.
    Počítá se na **nepřekrývajícím se okně** 0,5 s: derivovat pózu 200 Hz vzorek po vzorku znamená
    zesílit šum dvěstěkrát, a překrývající se okna by dala korelovaná měření (tatáž past jako
    u `MapCorrelator.MinPeriod`). Vlastní surový gyroskop z téhož zdroje se **nepřidává** — byl by
    to týž pohyb podruhé.
  - **Absolutní kurz z T265 takhle nevznikne, a je to záměr:** využít její nízký drift znamená
    přidat do stavu EKF **offset yaw**, což je otevřený úkol gatovaný měřením na železe. Do té doby
    se celá `IMUState` z T265 ukládá do záznamu, aby se ten offset dal změřit offline.
  - **Vedlejší nález:** log v záznamu **začíná až Runem** (most se připojuje v `Start`), takže
    diagnostika hardwaru ze startu do `.rec` nikdy nedojde — stejná třída mezery jako u konfigurace
    5. 9. Kvůli tomu vznikl příkaz **`ARBot.Analyze log`** (textový log ze záznamu); dokumentace
    tvrdila od začátku, že je log součástí nahrávky, ale **nebylo ho čím přečíst**.
  - **Ověřeno:** 1 225 testů Common (+14), 76 Runtime, 65 HAL; build `x64` i `OrangePI`; běh
    v simulaci beze změny chování. **Neověřeno na zařízení** — v simulaci T265 není, takže celá ta
    cesta zatím běžela jen v testech. `RelYawStd` je odhad, ne měření. Rychlost z T265 (`Velocity`)
    se zatím nepoužívá.
  - **Odkazy:** [ekf-fusion.md](ekf-fusion.md#t265-vio-relativní-yaw-se-používá-jako-úhlová-rychlost-2026-09-06),
    [hardware.md](hardware.md), `RelativniYawTests`, `Src/ARBot.Analyze/LogReport.cs`.

- **⚠️ Ta obnovená kalibrace magnetometru je HORŠÍ NEŽ ŽÁDNÁ — a je to změřené.** Autor
  s ní vyjel ven, kurz nesouhlasil („robot směřuje na západ, reálně spíš na sever"), a záznam
  z té jízdy (`20260906-153657.rec`, freerun) to potvrdil čísly.
  - **Srovnání dvou záznamů z téhož dne, `IMU yaw − GPS kurz`:**

    | | konfigurace | střední rozpor | **sd jednoho vzorku** |
    |---|---|---|---|
    | `20260906-082403` | bez kalibrace, heading `Relative` | −59,2° | **9,7°** |
    | `20260906-153657` | s kalibrací, heading `Absolute` | −12,6° | **118,3°** |

    Bez kalibrace kompas **otáčení sledoval** (sd 9,7°) a měl jen konstantní posun z toho
    `Relative`. S kalibrací **nesleduje vůbec** — a v modelech vyhrává `yaw = konst`
    (zbytek 61,5° proti 97,3° u konstantního posunu), tedy **„zamrzlý kompas"**.
  - **Proč: ten hard-iron bias je větší než signál.** Export nese `B = (−0,274; −0,058; 0,076) G`,
    tedy vodorovně **0,280 G**, zatímco vodorovná složka zemského pole je jen **~0,20 G**
    (0,48 G při sklonu ~65°). Když to železo na dnešním robotu není, vnese kompenzace do měření
    **body-fixed vektor silnější než samotné pole** — výsledný vektor pak míří pořád skoro
    stejným směrem vůči tělu robota, takže hlášený kurz na otáčení přestane reagovat.
    Přesně to ten model `yaw = konst` říká.
  - **Potvrzuje to i pole samo:** s kalibrací `|B|` p50 **0,553 G** (0,460–0,608) proti
    referenci 0,482 G a sklon p50 **55,7°** v rozsahu 46–87°. Obojí má být konstanta.
  - **Autor měl tedy pravdu, když ji mazal** — jen to nesouviselo s tím, že byla VN100 mimo
    robota; ta kalibrace prostě neplatí pro dnešní železo. **Správná konfigurace je
    `Absolute` + VYMAZANÁ kompenzace** (v `deploy/vnrestore.sh` přibylo `--clearmag`),
    a novou kalibraci změřit otáčením robotu.
  - **✅ Provedeno na pokyn autora** (`vnrestore.sh --clearmag` + `VNWNV`): reg 23 zpět na
    jednotkovou matici a nulový bias, reg 35 zůstal `Absolute`. A **potvrdilo se to hned
    třemi nezávislými způsoby**:
    1. Ze **syrového pole** hned po zápisu (reg 27) vychází magnetický azimut **−2,2°**,
       tedy prakticky **sever**.
    2. Kurz ze senzoru se na to za **~170 s dotáhl** — z −108° přes −94 / −58 / −16 až na
       **−2 až −3°**, kde se usadil.
    3. Sedí to s tím, co autor viděl fyzicky („reálně spíš na sever").
    Pole bez kompenzace: `|B| = 0,427 G` proti referenci 0,482 (−11 %), sklon 55,0°.
  - ⚠️ **Absolutní přesnost tím prokázaná není** — souhlas kurzu s *vlastním* polem říká jen,
    že VPE počítá, co má. Kolik ten kompas skutečně chybuje, ukáže až **projetá smyčka**
    a `ARBot.Analyze heading` (rozpor proti GPS kurzu). Ranní záznam bez kompenzace dával
    sd 9,7°, což je hrubý odhad, co čekat.
  - **Co z toho platí i tak:** oprava heading mode byla správná a je prokázaná nezávisle —
    `odhad − IMU yaw = −0,02° ± 0,09°` a yaw sleduje pole (`kurz z pole − yaw` −11° ± 42°),
    takže VPE absolutní kurz opravdu dělá. Chybný je vstup, ne režim.

- **⚠️ Vada v `ARBot.Analyze` samotném: reporty míchaly DVĚ IMU.** Od napojení T265 (téhož dne)
  nese záznam `IMUState` ze **dvou zdrojů** a `heading` i `vn100` braly oba, ačkoli T265 hlásí
  yaw jen **relativní**. Nad prvním takovým záznamem to vydalo `sd 88,9°` a hlavně
  `odhad − IMU yaw = −148°`, což vypadalo jako porucha fúze — a nebyla. Po filtru podle
  **`IMUState.HasAbsoluteHeading`** (ne podle jména) je `odhad − IMU yaw` zase
  **−0,02° ± 0,09°**. Reporty teď zdroje **vypisují** včetně toho, který se vynechal.
  *Poučení: záznam přestal být jednozdrojový a nikdo to analyzátoru neřekl.*

- **Deklinace: zjištěno, že se nezapočítává nikde — a opraven nástroj, kterým to půjde zapnout.**
  Z dotazu autora („umí VN100 kompenzovat deklinaci, je v těch −2° započtená?").
  - **Odpověď je ne**, a je přečtená ze senzoru: registr **21** (referenční pole) má
    **východní složku 0**, registr **83** má **model pole vypnutý**. Hlášený yaw je tedy azimut
    k **magnetickému** severu. Náš kód ji nepřidává taky — `DefaultMeasurementMapper` bere
    `ypr.Yaw` tak, jak je, a `Profile.DeklinaceDeg` je nula, která **se v ostrém kódu
    nepoužívá nikde**. U nás jde řádově o **+5° na východ**.
  - **⚠️ `SetModelParams` (jediné místo, které by model zapnulo) nikdy nemohl fungovat** — a
    nikdo si toho nevšiml, protože ho nikdo nevolal. Tři nezávislé chyby: posílal `VNRRG`
    (**čtecí** příkaz) místo `VNWRG`; formátoval přes `{0:N3}`, což vkládá **oddělovač tisíců**
    (výška 1234,5 m → `1,234.500`, tedy čárka doprostřed čárkami odděleného příkazu); a posílal
    souřadnice v **radiánech**, ačkoli VN čeká **stupně**.
  - **Opraveno a připraveno na obě verze driveru** (pokyn autora „až na to dojde, tuhle metodu
    použijeme"): sestavení příkazu je ve společném **`VnCommands`** — dva drivery se tím
    nerozejdou, tak jako se rozešel `SetModelParams`, který byl jen v ASCII verzi, zatímco na
    robotu běží ta binární. Volá se přes nové rozhraní **`IMagneticModel`** (ne přes `IIMU` —
    to implementuje i T265, která magnetometr nemá).
  - **9 testů** (`VnCommandsTest`) porovnává výsledný řetězec znak po znaku bez UARTu; každá
    z těch tří pastí má vlastní test, včetně kontroly nezávislosti na kultuře vlákna.
  - **Nevolá to zatím nikdo, a je to záměr** — model potřebuje polohu, takže smysl to má až po
    prvním kvalitním fixu GPS. A zápis je nestálý; trvale až `VNWNV`, což je ruční krok.
  - **Doporučení do zápisu: nenastavovat naslepo.** Deklinace je vázaná na svět, zbytkové tvrdé
    železo na tělo robota — konstantní člen, který `ARBot.Analyze heading` nad projetou smyčkou
    vytiskne, je **obojí dohromady**. Nejdřív změřit, pak nastavit.
  - **Ověřeno:** HAL testy 74/75 (padá jen `D435_GrabsFrame`, který chce fyzickou kameru),
    build `x64` i `OrangePI` zelený. **Na senzoru nespuštěno.**
  - **Odkazy:** [imu-and-frames.md](imu-and-frames.md), `Src/ARBot.HAL/Devices/AHRS/VnCommands.cs`,
    `Src/ARBot.HAL/IMagneticModel.cs`, `Src/ARBot.HAL.Tests/VnCommandsTest.cs`.

- **Změřeno, proč se stojícímu robotu hýbe poloha — nový `ARBot.Analyze gps`.** Na pokyn autora
  („rozhodnutí by mělo být podložené měřením"). Celý rozbor v
  [ekf-fusion.md](ekf-fusion.md#gps-táhne-stojícího-robota-změřeno-2026-09-06), popis nástroje
  v [record-replay.md](record-replay.md#gps-proč-se-stojícímu-robotu-hýbe-poloha).
  - **Trik, na kterém to celé stojí:** stojící robot dává **pravdu zadarmo** — skutečná poloha
    je konstanta, takže odchylka fixu od průměru segmentu je čistá chyba GPS, bez ground truth.
    Stání se přitom pozná **z enkodérů**, ne z `V` fúze; jinak by bylo měření kruhové.
  - **Data:** `records/20260902-222601.rec`, **390 s stání**. Oba záznamy z 6. 9. mají stání
    nula (robot celou dobu jel) — report to řekne sám rozdělením posunu kol.
  - **Potvrzeno, že GPS táhne:** při nehybných kolech se odhad pohybuje **5,5 m/min**, efektivní
    Kalmanovo zesílení 0,0023/0,0013 (R² 0,81/0,75) při **10 Hz** opravách, tedy časová
    konstanta **τ = 57 s** proti 240 s stání. A `P` je nepoctivá o řády: filtr hlásí σ polohy
    **0,074 m**, zatímco odhad ujede 5,5 m za minutu.
  - **⚠️ Můj předregistrovaný práh „K ≥ 0,05" byl špatně škálovaný** a musel se opravit: `K` je
    zesílení na **jednu opravu**, takže závisí na kadenci. Naměřené `K ≈ 0,002` by podle něj
    znamenalo „GPS netáhne", ačkoli odhad ujíždí. Rozhoduje **τ**, ne `K`.
  - **Hlavní nález je v časové korelaci:** chyba fixu má p50 **4,4 m**, ρ = 0,77 při 10 s,
    0,38 při 25 s a 0,12 při 40 s ⇒ **dekorelační čas `T_d` ≈ 40 s**. A **průměrovací křivka je
    plochá** — sd průměru ze 100 fixů je 3,448 m proti 3,461 m z jednoho, tedy **průměrování
    nepomůže vůbec** (činitel nadsazení 10,0× a rostoucí). Filtr přitom bere 10 takových vzorků
    za sekundu jako nezávislé. **Táž past, jakou má projekt zaplacenou u `MapCorrelator`**, jen
    s desetkrát delší konstantou. ⇒ **Decimace je nejsilnější páka** (faktor ~400), `Q ∝ v` je
    opodstatněné, ale samo nestačí; utažení brány tenhle případ nechytí (DOP byl 3–9, pod prahem).
  - **⚠️ Tři vady v samotném měřidle**, které se našly až při čtení výstupu (dotaz autora „jak
    jsi spočítal sd na jednom vzorku?"): řádek `N = 1` **není měření**, ale normalizační bod
    (činitel 1,00 vyjde z definice) — teď je tak popsaný; bloky a lagy se počítaly přes **slitý**
    seznam obou segmentů, takže překračovaly 32s mezeru mezi nimi (po opravě ρ@10 s 0,78 → 0,77,
    činitel 9,92 → 9,96×); a **sweep lagů končil na 25 s**, kde je ρ těsně nad 1/e, takže report
    hlásil „delší než měřené okno" a odpověď ležela hned za koncem tabulky. Po prodloužení na
    80 s vyšlo `T_d ≈ 40 s`. Report teď navíc sám tiskne, že je to **spodní odhad** (odečtením
    průměru segmentu se odečte i stejnosměrná složka — odtud záporná ρ na 60 s) a že stojí jen
    na **~10 nezávislých vzorcích**.
  - **Póza se plíží, neskáče:** `PoseJumpDetector` nehlásí **ani jeden** skok při žádném prahu
    až po 0,05 m — při 10 Hz je krok jen ~8 mm. Grid se tedy nikdy nezahazuje, **jen rozmazává**,
    a nápad „posouvat origin místo `Clear()`" na tenhle problém nemá vliv.
  - **⚠️ Co se změřit NEPODAŘILO:** A/B „fix přijat vs. odmítnut" nevzniklo — brána v tomhle
    záznamu prošla vždy. **Není tedy potvrzené, že za artefakty v gridu může opravdu GPS**; je
    potvrzené jen to, že GPS hýbe pózou. Na uzavření řetězu je potřeba **cílený záznam ze stání
    tam, kde DOP kolísá kolem prahu**. Report to sám hlásí jako důvod pro nový záznam, ne jako
    vadu nástroje.
  - **Blok A2b (dekorelační čas ZA JÍZDY) — výsledek je „na tohle nejsou data", a je to
    doložené.** Na dotaz autora, jestli ta perioda platí i za jízdy (bál se, že dat bude málo —
    měl pravdu). Metoda: mrtvý odhad z enkodérů (kurz z **rozdílu kol**, ne z fúze), tuhé
    zarovnání na dráhu z GPS (2D Procrustes), autokorelace zbytku.
    - **Nejdelší souvislý úsek jízdy napříč všemi záznamy je 45 s / 17,5 m**; ostatní 34 s /
      2,8 m a 32 s / 3,1 m. Robot jezdí popojeď‑stůj, takže se úseky rozpadají.
    - **Kontrola ukázala, že by to číslo stejně nic neznamenalo:** táž data ze stání dají
      na celých segmentech `T_d ≈ 40 s`, ale **nakrájená na 34s okna jen ≈ 10 s** — okno zkrátí
      zdánlivý dekorelační čas **4×**. Jízda vydala 10 s (45s okna) a 5 s (34s okno), tedy
      **k nerozeznání od artefaktu**.
    - **⚠️ První verze verdiktu z toho vyvodila opak** („zkrácené stání drží déle než jízda ⇒
      rozdíl je skutečný"), protože porovnávala jízdu proti zkrácenému stání. Správně se musí
      porovnávat **zkrácené stání proti CELÝM segmentům téhož stání**. Opraveno.
    - **Potřeba: souvislá jízda 5–10 minut bez zastavení.**
    - **Vedlejší, ale použitelný výsledek:** po zarovnání zbyde na 25 m jízdy odchylka **p50
      0,52 m**, zatímco absolutní chyba polohy je 4,4 m. Tedy **GPS zná na desítkách sekund tvar
      trajektorie na půl metru, i když je o metry vedle** — což je právě informace, kterou
      decimace zahazuje a kterou by uměl využít offset GPS jako stav EKF.
    - **Dvě chyby v samotném A2b, obě nalezené tím, že nic nenašel:** test „jede" jsem postavil
      na průměru kol `(L+R)/2`, jenže **otočení na místě má ΔL = −ΔR**, takže se průměr nehne
      a manévrující robot vypadal jako stojící — v 11minutovém záznamu z jízdy nenašel ani jeden
      úsek. A hlášku „nelze měřit" nedoprovázel žádný důvod, takže byla k nerozeznání od vady
      nástroje; teď tiskne tabulku úseků s dobou, dráhou, počtem fixů a verdiktem.
  - **Neměřeno:** kvalita krátkodobého dead reckoningu (rozhodovala by o odom rámci pro grid) —
    A2b sice mrtvý odhad staví, ale jeho zbytek míchá chybu GPS s driftem odometrie, takže je to
    horní mez obojího, ne měření driftu.
  - **Odkazy:** `Src/ARBot.Analyze/GpsReport.cs`, [ekf-fusion.md](ekf-fusion.md),
    [record-replay.md](record-replay.md).

- **Poloha ujíždí, když robot stojí — je to GPS a gate to zastaví.** Z pozorování autora.
  Změřeno na stojícím robotu (`v = 0`) po 10 s:
  - dokud fix **projde** (5–6 družic, DOP 8,8–9,2), odhad ujede **~1 m za 30 s**;
  - jakmile ho gate **odmítne** (DOP 19,9 → 82,5), poloha **zamrzne na centimetr**
    (−5,74; 2,77 třikrát po sobě).
  - **Mechanismus:** `PositionStd` je `1,5 m × DOP` ≈ 13 m, jenže při 5 Hz se měření
    průměrují a odhad se k (bloudícímu) fixu stáhne během desítek sekund. Nulová rychlost
    polohu **nepřipne** — ZUPT omezuje rychlost, ne polohu.
  - **Není to vada gate, ale jeho nastavení:** `gpsmaxdop=10` je na tohle místo volné
    (4–6 družic, DOP 9–80). Utáhnout `gpsmaxdop` / `gpsminsat` v `config/pi-provoz.cfg` je
    jednořádková změna — za cenu toho, že se tam GPS nepoužije vůbec. **Neměněno**, je to
    rozhodnutí o provozu, ne oprava.

## 2026-09-05

- **Headless v provozu — fáze 4 hotová a poprvé ověřená na robotu** podle
  [plan-headless-provoz.md](plan-headless-provoz.md) (návrh i tasky vznikly týž den). Doména je
  v [headless.md](headless.md) a [deploy/README.md](../deploy/README.md), **šest rozhodnutí**
  v [decisions.md](decisions.md). Cíl: robot se zapne, sám nastartuje aplikaci, **stojí** a čeká,
  až mu člověk z mobilu vybere misi.
  - **Verze binárky** (`Src/Directory.Build.props`, `BuildInfo`): `1.0.<dní od 2026-01-01>.<půlsekund
    od půlnoci>` + git hash a příznak `dirty`. Razítkuje se **jen s `-p:ArbotStamp=true`**, jinak by
    se při každém buildu překládalo celé řešení. Jde do crash logu, úvodního výpisu, záznamu i na
    stránku.
  - **Hlášení stavu misí** — `IMissionStatus` + `MissionWait` („čeká se na: kvalitní fix GPS / QR
    kód / stisknutí stopu…"). Do zprávy to **nešlo**: u Robotour je to čistá funkce fáze, kterou
    `MissionMsg` už nese, takže se to dopočítá i pro **starší** záznamy a formát se neměnil.
  - **Dvoufázový běh a výběr mise z webu** — bez `mission=` se Run spustí bez mise a **bez záznamu**
    (~19 MB/s by čekání zaplnilo disk), stránka nabídne misi a projde jen při **drženém nouzovém
    zastavení** (gate i na serveru). Volba jde do `ParamStore` s novým původem `Runtime`, aby ji
    nesl záznam.
  - **`dataroot=`, zámek jedné instance, systemd a nasazení** stínovou kopií (`deploy/`): binárky
    běží z kopie bokem, data zůstávají v původním adresáři, **restart služby = nasazení nové verze**.
  - **Ověřeno na Orange Pi** (Armbian, aarch64, .NET 10.0.9): služba `arbot` `enabled`,
    `systemctl stop` → SIGTERM → `Stop()` za **7 ms** (padla otevřená otázka z fáze 2, jestli
    `PosixSignalRegistration` na ARM funguje), zámek (ruční běh vedle služby → kód 3), náhled
    **včetně textu měřítka** (fonty SkiaSharpu na ARM) a živého snímku z D435, verze v hlavičce
    i v crash logu, CPU **6,2 %** ve fázi čekání. Na Windows 1 200 testů Common a 72 Runtime.
  - **Sedm vad nalezených při ověřování**, z toho čtyři jen na zařízení: chybějící `libNativeLib.so`
    (pád při startu), **zdvojený journal** (`DefaultTraceListener` píše na Linuxu do syslogu),
    architektura „x64" v crash logu na ARM64, rozbitý `tar | ssh` v PowerShellu — a dál
    **konfigurace se do záznamu nikdy nedostávala** (most se připojuje až po jejím výpisu),
    `record=true` psal do repa i s `dataroot=`, a `Start` nenuloval mise, takže by po druhém startu
    hlásil obě.
  - **⚠️ Robot spadl na SIGSEGV**, když byl na Pi zároveň otevřený *RealSense Viewer* (bere si D435
    i T265). Souvislost není prokázaná, jen časově sedí. `CrashLog` nativní pád nezachytí — zůstal
    jen záznam v journalu a core dump. Služba se po opakovaných pádech sama vzdala
    (`StartLimitBurst=5`), což je správně.
  - **Úpravy stránky na přání autora** (týž den): název a identita běhu **na jeden řádek** (verze
    a čas vpravo); při výpadku se místo hlášky na konci stránky **zčervená hlavička** a název se
    změní na „ARBot - neodpovídá"; tlačítka **Emergency stop** a **Terminate** v liště, přičemž
    virtuální stop je nově vidět **po celou dobu běhu** — dřív mizel s panelem výběru mise, takže
    Robotour by v simulaci neprošel ani prvním servisním oknem.
  - **Rozpracováno / další krok:** projít celou misi na zařízení (stisk stopu → výběr → uvolnění →
    jízda), ověřit start po skutečném rebootu a zkusit, jestli se pád opakuje bez RealSense Viewru.
  - **Odkazy:** `Src/Directory.Build.props`, `BuildInfo`, `SingleInstanceLock`, `IMissionStatus`,
    `MissionStatusText`, `ARBot.Runtime/Web/*`, `deploy/*`, `config/pi-provoz.cfg`.

## 2026-09-04

- **Webový náhled headless — fáze 3 hotová** podle [plan-headless-web.md](plan-headless-web.md)
  (návrh i tasky vznikly týž den), doména v [headless.md](headless.md), dvě rozhodnutí
  v [decisions.md](decisions.md). Autor gate „až po ověření fáze 2 na zařízení" **vědomě přeskočil** —
  na HW to teď nešlo vyzkoušet, takže je návrh postavený tak, aby náhled bez publika nestál nic.
  - **Kreslení do `ARBot.Common/Rendering`:** `PlanViewRenderer` (půdorys: occupancy grid pod sítí
    cest, póza, mrkev, ujetá dráha, měřítko) a `OccupancyPng` **přesunutý** z `WorldViewDocument`
    (UI ho teď volá odtud — jedno místo, testy, a vidí na to i `ARBot.Analyze`). Při přesunu se
    opravila vada: `handle.Free()` nebyl ve `finally`, takže při výjimce v kódování unikal připnutý
    `GCHandle`. `ImageMsg.EncodeJpeg/EncodePng` jsou nově veřejné obálky nad existujícím kodérem.
  - **HTTP do `ARBot.Runtime/Web`:** `HttpMini` (GET/POST parser oddělený od socketu), `WebStatus`
    (latez-wins odběratel streamu + stránka a JSON), `WebPreviewServer` (`TcpListener`, jedno vlákno
    s prioritou `BelowNormal`). Cesty `/`, `/world.png`, `/camera.jpg`, `/status.json`, `POST /stop`.
    Zapíná parametr `web=<port>` (0 = vypnuto, výchozí), validátor odmítne privilegovaný port
    **při startu**.
  - **Dva nálezy, které změnily návrh.** `BackProjectProcessor` se v runtime vůbec nekonstruuje
    (potvrdil autor), takže **`ImageMsg` do streamu nechodí** a náhled bere `CameraFrame.ImageRGB`;
    jeho práci dnes dělá `CameraFrameProcessor` a výsledek nese `CameraFrame.ImageProbability` —
    z čehož vznikla vrstva **„cesta z RGB"** (`?layer=prob`), tedy přímo ten kanál, který jde do
    occupancy gridu. A `HttpListener` na Windows bez admin práv **neumí jiný prefix než localhost**
    (naměřeno), proto vlastní server.
  - **Líný render** je jádro věci: `Post` jen uloží referenci, kreslí se teprve na požadavek a snímek
    kamery se **bez zájmu ani nekopíruje** (`CameraFrame` nese poolované buffery, kopie jde přes
    `CameraFramePool`). Naměřeno **13,9 % CPU bez publika proti 14,3 % s obnovovanou stránkou**.
  - **Ověřeno na Windows** (1 155 testů Common, 29 Runtime, build `x64` i `OrangePI`): stránka
    proklikaná v prohlížeči včetně přepínače vrstvy a **tlačítka Zastavit** (proces skončil kódem 0,
    `Stop()` 4 ms); mise FreeRun jela správně (odchylka −0,491 m proti −0,500, koridor 2,017 m).
    404, 405 na `GET /stop`, kód 2 na neplatný port, obsazený port robota nezastaví.
  - **Úpravy stránky na přání autora** (týž den, po prvním proklikání): **jeden obrázek** místo dvou
    s přepínačem **půdorys | kamera | cesta** vlevo nad ním a tlačítkem **Zastavit vpravo**;
    **volba měřítka 2 / 10 / 50 m** (délka úsečky, výřez je její čtyřnásobek — `?scale=`, u kamery
    se skupina skryje); a **stav senzorů**, který si autor vyžádal jako „zda nejsou v chybě".
    Senzor, jeho stav a věk jeho poslední zprávy jsou na **jednom údaji** (`Left: OK/75ms`) —
    spárované podle **rozhraní** senzoru (`ICamera` / `IIMU` / `IGPS` / `IMotorControl`), protože
    jméno senzoru a druh zprávy se neshodují (`VirtualIMU` posílá `IMUState`); u kamer se rozlišuje
    ještě jménem. Chyba je červeně, měření starší 3 s oranžově. Kvůli tomu přibylo
    `ARBotHW.HasCurrent`: čtení `Current` jinak instanci **založí a spustí init hardwaru**, což
    náhled dělat nesmí (a v testech by sahal na skutečný HW).

    ![Webový náhled headless — půdorys, senzory, stav](media/headless-web-nahled.png)

  - ⚠️ **Nalezena a opravena vada: obraz na stránce zamrzl na prvním snímku.** Pool kopií snímků
    (`CameraFramePool`) měl kapacitu **2**, ale kamery jsou **dvě** — po prvním snímku z každé už
    nebyl volný slot, `Acquire` vracel `null` a všechny další snímky se **tiše zahazovaly**. Testy
    to nechytily, protože posílaly jen jeden snímek z jedné kamery. Léčba: kapacita **4** (počet
    kamer + rezerva na výměnu) a **hláška do `Trace` při vyčerpání** — právě ta tichost byla to
    nejhorší. Hlídá `DveKamery_SeObeAktualizuji`, který nejdřív padal (40 místo 200).
  - **Launch profily pro headless** (`Src/ARBot.Headless/Properties/launchSettings.json`, devět
    profilů jako obdoba UI: virtuální HW, FreeRun na rovné mapě i v koridoru, se záznamem, Robotour,
    dvě mapy s korelací, a jeden **bez náhledu** jako baseline CPU). Profily s náhledem mají
    **`webopen=true`**, nový parametr, který po nastartování serveru otevře stránku v prohlížeči;
    výchozí je vypnuto, protože na zařízení bez displeje nemá kde vyskočit.
    ⚠️ **`launchBrowser` v launchSettings to neumí** — naměřeno: `dotnet run` u konzolové aplikace
    tu vlastnost ignoruje (počet procesů prohlížeče se nezměnil, `commandLineArgs` z profilu se
    použily). Je to vlastnost web projektů; i kdyby ji VS respektovalo, otevřelo by prohlížeč hned
    při startu, tedy dřív než server naslouchá (headless čeká na HW plus 3 s). Zapsáno
    v [headless.md](headless.md) i s pastí, že **nenačtený profil spustí `dotnet run` s reálným HW**.
  - ⚠️ **Opravena geometrie sítě cest na půdorysu** (nalezl autor pohledem na náhled): kreslila se
    jednou čarou o šířce `max` z obou uzlů, ale skutečná mapová „pravda" (`RoadScene`) je **kapsle
    s lineárně interpolovanou polosirkou** (`From.Width * 0,5` → `To.Width * 0,5`), takže rozšiřující
    se cesta má být **trychtýř**. Na mapě s nálevkou to neodpovídalo. Teď se kreslí trapéz mezi uzly
    plus kruh v každém uzlu o poloměru jeho polosirky — dohromady kapsle, a v křižovatce se hrany
    hladce napojí, protože uzel sdílejí. Hlídají `RozsirujiciSeCestaJeTRYCHTYR_NeKonstantniPruh`
    a `SirkaPasuOdpovidaSirceCestyVMetrech`. **Nebyla to výkonová optimalizace, jen zjednodušení**;
    cena je zanedbatelná (CPU 14,2 % v klidu, 15,8 % při deseti překreslení půdorysu za sekundu).
  - **`IMUState` dostal `Name`** (jméno zdroje měření, verze zprávy **2**) na zadání autora: IMU může
    být v robotovi víc (VN100 i T265 jsou `IIMU`) a ze zprávy nebylo poznat, ze kterého je, takže
    diagnostika mluvila o „IMUState" bez původce. Jméno plní driver (`state.Name = Name;`, šest míst:
    VN100 textový i binární, virtuální IMU, tři T265), `Clone()` ho přenáší a `FromData` čte jen při
    `Verze >= 2`, takže starší záznamy se dál přehrají. Testy `IMUStateNameTests` (6).
  - ⚠️ **Sjednocení času na `TimeBase.Now`** (pokyn autora „ať celá aplikace měří stejně") našlo
    **čtyři místa, která míchala dvě časové základny**: latence `wait` v `CameraFrameProcessor`
    (`DateTime.Now` proti razítku z `TimeBase`), hodiny `PerfCollector`u (`PerfMsg` do záznamu),
    výchozí hodiny `TraceInfoBridge` (zprávy `Info` v záznamu) a start mise v `RobotourMission`
    (a tím `ElapsedSec`). `TimeBase` schválně nesleduje skoky NTP, takže rozdíl se po synchronizaci
    hodin rozjede a proti `UtcNow` je posunutý o offset zóny. Razítka senzorů byla z `TimeBase`
    správně už dřív, včetně virtuálních. Pravidlo je teď v [CLAUDE.md](../CLAUDE.md), rozhodnutí
    v [decisions.md](decisions.md).
  - **Na OrangePi neběželo.** Nejnejistější místo je, jestli SkiaSharp na Armbianu nakreslí text
    měřítka (fonty) — seznam v [headless.md](headless.md).
- **Runtime bez UI — fáze 1 a 2 hotové** podle [plan-runtime-headless.md](plan-runtime-headless.md),
  doména v [headless.md](headless.md), dvě rozhodnutí v [decisions.md](decisions.md).
  - **Fáze 1:** nový projekt **`ARBot.Runtime`** (knihovna mezi HAL a aplikacemi, `x64;x86;OrangePI`);
    `git mv` `Robot/ARBotRuntime.cs`, `ARBotHW.cs`, `NeoPixelProcessor.cs`, `VirtualHWOptions.cs`
    a `CrashLog.cs` z `Src/ARBot`, namespace beze změny. Podmíněné reference HAL, `FTD2XX_NET` a `None`
    položky `config/`, `OSM/` přešly do knihovny; `ARBot.csproj` referencuje jen runtime. Bootstrap
    z `Program.Main` je **`RuntimeBootstrap.TryConfigure`** (těla `ApplyMaxSpeed/SafeDist` doslova).
    Dvě věci, se kterými plán nepočítal: `CrashLog` a `ARBotRuntime.BuildCatalog` musely být `public`
    (jiná assembly) a `Debug.WriteLine`/`Trace.WriteLine` **nejdou předat jako delegát** (`[Conditional]`),
    předávají se lambdou. Strážní test `KazdyParametrSeVAplikaciNekdeCte` po přesunu padl (skenoval jen
    `Src/ARBot`) → skenuje `ARBot`, `ARBot.Runtime`, `ARBot.Headless`. Nový `ARBot.Runtime.Tests` (4 testy,
    jen x64). Past 3 (kopírování `config/`/`OSM/` z knihovny do výstupu exe) **ověřena smazáním a rebuildem**.
  - **Fáze 2:** konzolový **`ARBot.Headless`** (`x64;OrangePI`, žádný NuGet): `ConsoleTraceListener` →
    `CrashLog.Install` → `TryConfigure` (chyba = stderr + kód 2) → úvodní řádek s výstrahou u mise →
    `WaitReady` + `ARBotRuntime.HwSettleMs` (konstanta přesunutá z autorunu, jedna pro oba) →
    `Start(Run)` → Ctrl+C / `SIGTERM` / `SIGHUP` → `Stop()` → 0. `autorun=` se ignoruje s hláškou.
  - **Ověření (Windows):** build `x64` i `OrangePI` bez chyb, `ARBot.Common.Tests` 1131 = baseline,
    UI self-test s virtuálním HW + `mission=robotour` + `open=robotour` Run→Stop exit 0. Headless
    `virtualhw=true mission=freerun record=…` 25 s: mise jela 0,80 m/s, Ctrl+C → **`Stop()` 4 ms**, kód 0,
    záznam 476 MB čitelný `ARBot.Analyze types` (5 034 zpráv, `RobotStateMsg`, `FreeRunMsg`, `PerfMsg`).
    `config=neexistuje.cfg` → kód 2. Publish `-r linux-arm64` projde (45 MB; `libNativeLib.so` v něm
    z tohoto stroje není — stav před změnou, `.so` se staví ve WSL).
  - **Na OrangePi nic neběželo** — první spuštění je na autorovi (seznam v [headless.md](headless.md):
    start přes ssh, `config/`+`OSM/` u aplikace, Ctrl+C uzavře záznam, CPU z `PerfMsg` proti UI).
    Fáze 3 (webový náhled) se navrhne až po tom.
- **`open=` otevře vyjmenované pohledy hned po startu** (`open=world,telemetry`; poslední je aktivní
  záložka). Na přání autora: na zařízení se na běžící misi dohlíží přes vzdálenou plochu z mobilu a menu
  se tam prakticky nedá ovládat; self-test to uměl (`st_world`…), ale jen v rámci měření. Funguje pro
  všechny pohledy z menu *Tools*, jména drží `ParamParsers.ViewNames` v `Common`, takže **neznámé jméno
  odmítne registr už při startu**. Kód `MainWindowViewModel.OpenViews.cs` (týmiž metodami jako menu,
  dedup + aktivace zůstávají), testy `OpenParamTests`, popis
  v [configuration.md](configuration.md#otevření-pohledů-po-startu-open). Registr má 59 parametrů.
- **Parametry se čtou typovanými odkazy `ParamRegistry.NoUart.Value`; `Program.GetParam*` zrušeno.**
  Idea autora („při registraci si uložit referenci a ptát se na její Value"). Jméno pole = klíč
  v PascalCase (rozhodnutí autora), default jen v `ParamDef` — i ten z kódu se čte, ne opisuje
  (`Profile`, `FreeRunConfig`, `RobotourConfig`, `SyntheticSceneOptions`, `MapCorrelatorConfig`); porty
  UART se ukázaly být konstanty podle platformy, ne detekce → `Profile.PortAHRS…`, `no_uart` řeší
  `SetRealHW` podmínkou (a hlásí do `Trace`, ne `Debug`). Místo výpisu parametru při každém čtení se
  po složení `ParamStore` vypíše celá účinná konfigurace s původem. Přepsáno 63 míst v 8 souborech,
  `DefaultFromCode`/`CheckDefault`/`ReadDouble`/`TryReadMeters` pryč. Strážný test hlídá jméno pole
  reflexí, mrtvé parametry a návrat `GetParam`; `ParamHandleTests` typované čtení. Rozhodnutí
  v [decisions.md](decisions.md), popis v [configuration.md](configuration.md).
  Ověřeno snímkem ze self-testu se `st_world=false` a `open=world,telemetry`: obě záložky otevřené,
  Telemetrie aktivní. Při té příležitosti **hláška o neplatné hodnotě z příkazové řádky nese důvod
  z parseru** (dřív jen „není platná hodnota typu String", což u `open=world,mapa` nic neřeklo) —
  profil to uměl už dřív, teď obě cesty stejně.

## 2026-09-03

- **Nová krátká testovací mapa `OSM/SyntetickyRovny2m.osm` — rovný úsek 2 m × 1,5 m.** Na zadání
  autora; zmenšená sestra `SyntetickyRovny.osm` (160 m × 2 m): stejný počátek (uzel 1 na
  50.029 / 14.52), stejná osa `y = 0`, šířka zadaná explicitně na každém z 5 uzlů po 0,5 m, aby
  mezi uzly nevznikla nálevka. Souřadnice spočítané inverzí `GeoReference.ToLLA` (WGS84 přes
  ECEF) — kontrolní hodnoty pro 20 m a 160 m vyšly na 9 desetinných míst shodně s 160m mapou,
  takže je to týž převod, který používá aplikace. Doména: [virtual-hw.md](virtual-hw.md).
  - **Test `SyntetickeMapyTests` zobecněn na parametrizovaný** (`RovneMapy`: soubor, délka, šířka,
    rozestup uzlů), takže obě rovné mapy hlídají tytéž testy — geometrie, konstantní šířka na uzlech
    i mezi nimi (`RoadScene.IsRoad`, vzorek po čtvrtině rozestupu), žádná křižovatka. Přibyl test,
    že **střed obálky uzlů leží v polovině délky a na uzlu** — tam robot startuje
    (`BuildOriginFromMap`), u 2m mapy je to x = 1 m. Další rovná mapa = jeden řádek v `RovneMapy`.
    14 testů, celá sada `ARBot.Common.Tests` 1087 OK.
  - ⚠️ **Past, která kousla hned:** do hlavičky mapy jsem napsal příkaz s `--truewidth`, a XML
    komentář **dvojitou pomlčku zakazuje** — `OsmXmlReader` mapu odmítl a všech 6 testů nad ní
    padlo. Volby `ARBot.Analyze` se proto v hlavičkách map píší slovy.
  - **Stav ověření:** mapa se čte a staví do sítě stejnou cestou jako v aplikaci (test), ale
    **běh aplikace nad ní zatím nikdo nepustil** (render virtuální kamery, koridor). Pro jízdu
    není: robot startuje ve středu, má před sebou 1 m cesty; je to kulisa pro statická měření
    na užší cestě s koncem v dohledu kamery.
  - Launch profil „ARBot - kratka rovna mapa 2 x 1,5 m + koridor" v `Src/ARBot/Properties/launchSettings.json`
    (virtuální HW, `corridor=true`, cíl = východní konec).
  - **Mrkev mise FreeRun na poloviční vzdálenost:** výchozí `FreeRunConfig.LookaheadM` **3,0 → 1,5 m**
    (a s ním default `freerunlook` v registru a tabulka v [mission-freerun.md](mission-freerun.md)).
    Na pokyn autora; dosavadní měření FreeRunu v dokumentaci (−0,503 m proti −0,500) jsou ještě
    s 3 m a **s 1,5 m se nepřeměřilo** — kratší lookahead znamená ostřejší srovnávání a možné kmitání,
    viz komentář u `LookaheadM`. `freerunlook=3` vrátí staré chování.
  - **`safedist=` je nový parametr registru** (kategorie Hardware, hned za `maxspeed`): přenáší se
    v `Program.Main` do `Profile.SafeDist` stejným mechanismem jako `maxspeed`. Když je nad
    `PrefDist`, posune se `PrefDist` nad něj se zachovaným rozestupem, jinak by `Validate()` plánovače
    shodil start. Popis v [configuration.md](configuration.md#bezpečný-odstup-safedist), test
    `SafeDistParamTests`. Vzniklo z rozboru „mrkev v nesjízdné oblasti": autor ladil odstup
    přepisováním kódu a **s 0,7 m robot přesto dojel k hranici trávy** — příčinou není odstup, ale
    **úniková zóna** (`EscapeRadius` 0,5 m kolem aktuální buňky) slevující odstup, která se posouvá
    s robotem, takže k okraji se dá doplížit po buňce. Nedosažitelný cíl se navíc hlásí jako
    `Partial` a na konci cesty jako `AlreadyAtGoal`. **Rozhodnutí o léčbě je otevřené**
    (návrh: stavy `GoalBlocked`/`GoalUnsafe`, v únikové zóně nepovolit zmenšování odstupu, reakce
    ponechat producentovi mrkve).
  - **Eskapovací zóna zrušena, těsný start = únik s hysterezí, nové stavy `GoalBlocked`/`GoalUnsafe`.**
    Rozhodnutí a alternativy v [decisions.md](decisions.md) (3. 9. 2026), mechanismus
    v [occupancy-and-local-planning.md](occupancy-and-local-planning.md). Regresní test na plížení
    (`CilZaOkrajemCesty_RobotSeNikdyNedopliziPodSafeDist`) simuluje šest cyklů „dojel jsem, kam plán
    vedl" a hlídá, že se robot nedostane pod `SafeDist`. `GlobalNavigator` bere nové stavy zatím jako
    `Partial`; **reakce mise/navigace na nedosažitelnou mrkev zůstává k rozhodnutí.** Ověřeno jen
    testy, v simulaci ani na HW ne.
  - **World pohled: úseky plánu obarvené stropem rychlosti + graf „rychlost vs. vzdálenost" vlevo dole.**
    Na přání autora — tooltip nad pohybujícími se úseky byl k ničemu. Model `PlanSpeedProfile`
    v `Common` (testy), kreslení `PlanSpeedProfileControl`, škála `SpeedPalette` společná pro mapu
    i graf. Popis v [world-view.md](world-view.md#lokální-plán-obarvený-rychlostí-a-rychlostní-profil-3-9-2026).
    Ověřeno buildem, testy modelu a **snímkem ze self-testu** (`virtualhw` + FreeRun na rovné mapě,
    `st_world=true st_shot=true`): [world-view-speed-profile.png](media/world-view-speed-profile.png). První
    umístění vlevo dole se při nízkém okně překrývalo s panelem vrstev, proto je graf vpravo dole nad
    informačním rámečkem. ⚠️ **Graf hned něco ukázal:** plán FreeRunu je jediný úsek k mrkvi 1,5 m
    před robotem se stropem **~0,3 m/s** v nule (odstup 0,50 m při `SafeDist` 0,4 / `PrefDist` 0,8 dá
    `VClear` = 0,3) klesajícím na 0 na konci (mrkev je „cíl", tak se k ní
    brzdí), ale robot jede **0,85 m/s** — skoro trojnásobek stropu prvního uzlu. Buď nižší smyčka strop prvního
    uzlu nectí, nebo ho robot nikdy nestihne dojet, protože mrkev každý cyklus popojede. **Neprozkoumáno.**
    Rozpad obálky
    (odstup vs. brzdná obálka) do zprávy plánu pořád nejde — další krok.
  - **⚠️ NÁLEZ: rychlostní obálka lokálního plánovače se v přímé jízdě VŮBEC NEUPLATŇUJE — nižší
    smyčka ignoruje strop startovního uzlu.** Změřeno záznamem `20260903-132131` (FreeRun, rovná
    mapa, 385 plánů): strop 1. uzlu **0,30 m/s** (p50 i p90), příkazová rychlost **0,855 m/s**,
    rychlost fúze 0,855 m/s. Mechanismus, potvrzený kódem: `LocalPathPlanner.BuildWayPoints` dává
    strop uzlu *k* z odstupu na obou sousedních úsecích a **spoléhá, že každý vzorek zastropuje
    aspoň jeden uzel**; u dvoubodového plánu (robot → mrkev, což je v FreeRunu 100 % plánů) je
    poslední uzel `Speed = 0` (zastavení na mrkvi), takže odstupový strop prvního úseku žije **jen
    v uzlu 0**. Jenže `PathPlanner.Plan` startovní uzel bere jako „start = v_max, skutečná rychlost
    je runtime" a `PathResult.Control` iteruje **jen uzly před robotem** (`k = seg + 1 …`), takže
    `VLimit[0]` se nikdy nečte. Rychlost pak řídí jen brzdná parabola k nule na mrkvi
    (`Compute(1,84 m, ve = 0)` = 0,95 m/s, faktor 0,9 uvnitř) a vazba na dobu rotace → 0,86 m/s.
    Mrkev každý cyklus popojede, takže robot jede trvale na brzdné parabole a k mrkvi nikdy nedojede.
    U vícebodových plánů to zachraňuje uzel 1 (jeho okno odstupu kryje i úsek 0), ale i tam platí
    strop až *při příjezdu* do uzlu, ne podél úseku. **Důsledek pro bezpečnost:** `VClear`
    (boční odstup) a `VBrake` (hranice potvrzeného terénu) dnes na prvním úseku nic neřídí; „robot
    leze" z dřívějších rozborů muselo mít jinou příčinu (vazba na rotaci). Návrh léčby: v `Control`
    stropovat `vCmd` i `VLimit[seg]` (strop uzlu, ze kterého se právě odjíždí) — pro producenty bez
    stropu (`Speed = 0` → bez stropu) se nic nezmění. **Opraveno týž den:** `PathResult.Control` stropuje i `WayPoints[seg].Speed`, tedy vlastní strop
    uzlu, ze kterého se právě odjíždí; strop z geometrie rohu (`VLimit`) se schválně nepřenáší, ten
    platí jen při průjezdu uzlem — u otočky je nula a robot by po ní už nevyjel. Testy
    `StropStartovnihoUzlu_*`, `StropUzluPlatiPodelCelehoUseku_*` (před opravou 0,738 a 0,648/0,800
    m/s místo 0,3), `BezStropuNaStartu_*`. **Důsledek: FreeRun na rovné mapě teď pojede ~0,3 m/s
    místo 0,86 — je to poprvé, co obálka skutečně řídí.** Přeměřeno hned (záznam `20260903-140224`,
    420 plánů): strop 1. uzlu p50 0,300, **příkazová rychlost p50 0,300**, fúze 0,270 m/s — robot jede
    přesně na stropu. ⚠️ **Vedlejší efekt:** prvních ~10 s po startu robot **leze 0,05 m/s** (podlaha
    `MinCostSpeed`), protože „volno" po dráze je 0 — grid ještě nemá před robotem potvrzeně `Free`
    buňky a brzdná obálka drží podlahu; za 10 s ujel 0,68 m. Dřív to nebylo vidět, protože se obálka
    ignorovala. Je to chování podle návrhu („ploužení prostor dosvítí"), ale 10 s je dlouho — stojí za
    pohled, proč se buňky před robotem potvrzují tak pomalu. Zbývá rozhodnout
    (0,3 m/s při odstupu 0,5 m od trávy je možná zbytečně pomalé — `VClear` bere sémanticky
    blokovanou trávu jako zeď — **to je ale zadání soutěže**, ne vada: náraz do zdi i vjezd na trávu
    znamenají konec; pro jiné soutěže případně konfigurace). Autor k tomu navrhuje jiný model rampy:
    **jiná podélná a jiná kolmá rychlost** (riziko u okraje je kolmá složka, podél okraje je skoro
    nulová). Rampa se propisuje i do **ceny hran A*** (`VCost`) a do `MaxPositionError`, takže by se
    měnila na obou místech. Dohodnuté pořadí: nejdřív přeměřit FreeRun s funkční obálkou, pak model. Rozbor: `ARBot.Analyze localplan`.
  - **Proč robot na 2m mapě leze 0,05 m/s prakticky pořád** (záznam `20260903-144008`, 295 plánů):
    tři příčiny naskládané na sebe, každá sama stačí na podlahu `MinCostSpeed`.
    1. **Mrkev je v trávě nebo těsně u ní:** koridor se na 1 m zbývající cesty detekuje jen ve 4 %
       cyklů, mrkev jde tedy rovně 1,5 m před robota — za konec cesty (`GoalBlocked` 76 %). Když se
       koridor chytí, leží mrkev ve čtvrtině šířky = 0,375 m od trávy, tj. **pod `SafeDist` 0,4**
       (`GoalUnsafe` 23 %). Plán proto vždy končí na buňce s odstupem přesně 0,400 (naměřeno p50),
       kde `VClear` = 0.
    2. **Strop úseku je minimum přes celý úsek:** dvoubodový plán má jediný úsek a jeho strop bere
       nejhorší odstup kdekoli na něm — tedy ten koncový. Robot pak leze od začátku, místo aby
       k okraji dobrzďoval. Návrh: `LocalPathPlanner` dělit dlouhé úseky mezi-uzly (např. po 0,5 m),
       aby obálka mohla podél dráhy klesat; `PathPlanner` zpětným průchodem drží konzistenci.
    3. **„Volno" po dráze je 0** (p50 0,000, max 0,399): buňka pod robotem a těsně před ním není
       `Free`. `Free` vyžaduje potvrzení OBĚMA kanály (hloubka i barva), a kamery se sklonem ~20° dolů
       zem těsně před robotem nevidí — slepá zóna ~0,5 m, kterou robot musí nejdřív přejet (na dlouhé
       mapě proto prvních 10 s ploužení: 10 s × 0,05 m/s). Na krátké mapě na ni při 0,6 m zbývající
       dráhy nikdy nedojde. `Free` buněk je 1,08 % gridu = přesně plocha 1 × 1,5 m cesty.
    Závěr: 2m mapa je kratší než lookahead + `SafeDist` + slepá zóna, takže se na ní podle návrhu
    NEDÁ jet — je to kulisa pro statická měření, ne pro jízdu (viz její hlavička). Pro jízdu na
    úzké cestě je podstatný bod 1: odsazení mise `Width/4` musí respektovat `SafeDist`.
  - **Rozjezd bez 10 s ploužení: půdorys robota je pro brzdnou obálku sjízdný.** Nový
    `LocalPlannerConfig.FootprintRadiusM` (0,3 m): vzorky dráhy pod robotem se při výpočtu „volna"
    berou jako sjízdné, pokud nejsou `Blocked`; grid se nemění, únik z trávy zůstává ploužení. Fakt
    (robot tam stojí), ne domněnka o slepé zóně. Testy `SlepaZonaPredRobotem_*`, `PudorysVTrave_*`.
    Popis a zamítnuté alternativy v [occupancy-and-local-planning.md](occupancy-and-local-planning.md).
    **Přeměřeno** (záznam `20260903-151825`, dlouhá mapa, 388 plánů): volno po dráze **min 1,41 m**
    (dřív p50 0 v prvním okně), první okno 0–10 s jede 0,30 m/s a ujede **3,11 m místo 0,68**;
    ploužení při rozjezdu zmizelo celé, ne jen zkrátilo — slepá zóna je tedy kratší než půdorys 0,3 m.
    Celá sada 1110 OK. Na 2m mapě to nepomůže (tam drží podlahu odstup u konce cesty, viz výše).
  - **Směrový model rychlostního stropu z odstupu** (`envelope=directional`, výchozí; `radial` = původní
    pro A/B): podél překážky úzká rampa `EdgeMarginM` 0,15 m nad `SafeDist`, kolmo brzdná dráha k `SafeDist`
    dělená rychlostí přibližování (záporný průmět směru dráhy do gradientu pole odstupů). Uzel dostává
    minimum obálky přes vzorky okna; tatáž funkce je cena hran A*. Rozhodnutí a rizika (šířka pásma je
    odhad ze simulace, na HW přeměřit) v [decisions.md](decisions.md); mechanismus
    v [occupancy-and-local-planning.md](occupancy-and-local-planning.md#vzdálenostní-pole-a-rychlostní-stropy).
    **A/B na dlouhé mapě** (FreeRun, 25 s): směrový `20260903-153917` — strop 1. uzlu **0,800 m/s**
    (= 1,2 · 0,1/0,15), příkaz 0,80, fúze 0,80, ujeto 7,15 m za prvních 10 s; radiální `20260903-153947`
    — 0,30/0,30/0,30, ujeto 3,06 m. Odstup na dráze v obou 0,500 m. **Příčná chyba sledování proti
    pravdě** při 0,8 m/s: poslední čtvrtina −0,518 m (požadováno −0,500), rozptyl min −0,522 / max
    −0,508; radiální −0,511 m. Tedy ~2 cm proti pásmu 0,15 m — osminásobná rezerva, na HW přeměřit.
    Testy `Smerova_*` + `Obalka_KonfiguraceAValidace`. Opraven i zastaralý popis defaultu `safedist`
    v registru (0,4 m, ne 0,7).
  - Odkazy: `OSM/SyntetickyRovny2m.osm`, `Src/ARBot.Common.Tests/OsmNav.Tests/SyntetickeMapyTests.cs`.

## 2026-09-03

- **Robot běžel po bootu 20 hodin pozadu — příčina `fake-hwclock`, opraveno na zařízení.** Doména:
  [OrangePi5Ultra/POSTUP.md](../OrangePi5Ultra/POSTUP.md), krok 11.
  - Systémový čas 2. 9. 23:05 při skutečném 3. 9. 18:58; **RTC `hym8563` přitom sedělo na sekundy**
    a jádro z něj čas při bootu nastavilo správně. Hned poté ho přepsal `fake-hwclock-load`
    posledním hodinovým zápisem z `/etc/fake-hwclock.data` (21:00 UTC, těsně před vybitím baterie).
    Ve verzi 0.14 `load` s výchozím `FORCE=false` obnoví uložený čas **vždy**, i když je v minulosti.
    Balík je pro stroje bez RTC a na téhle desce nemá co dělat; robot navíc k NTP běžně nemá cestu.
  - **Oprava:** `fake-hwclock-load.service` zamaskovaná, `fake-hwclock-save.timer/.service` vypnuté,
    čas nastaven z RTC bez čekání na reboot. **Ověřeno rebootem:** `Local time` = `RTC time`, proti
    PC rozdíl 2 s. Krok přidán do `setup-orangepi.sh` (2b), aby to při reinstalaci nekouslo znovu.
  - Důsledek pro data: záznamy z dnešního dne před opravou by měly včerejší jméno i razítka;
    včerejší `20260902-222601.rec` je v pořádku (vznikl před vybitím, kdy čas ještě seděl).
- **Nový záchyt pádů se vyplatil týž večer: první pád je rozebraný do řádku kódu — a s ním se
  vysvětlilo, proč T265 nedává pózu.** Doména: [hardware.md](hardware.md), drivery
  `Src/ARBot.HALArmbian/Devices/Camera/{D435Camera,T265TrackingCamera}.cs`.
  - **Pád 22:26:46, SIGSEGV** (exit 139, minidump `~/arbot/logs/core-738961-*.dmp`, kern.log
    „fatal signal 11", jednotka `app-FreeRun@…` status 139). `gdb` nad dumpem: vlákno „.NET Long
    Running" → `rs2_query_devices_ex` → `rs_backend::query_usb_devices` →
    **`librealsense::platform::tm_boot` (tm2/tm-boot.h:25)** — `dev->open(0)` na zařízení, které
    mezi enumerací a otevřením zmizelo. Přesně v tu chvíli (22:26:46.84) se T265 přehlásila
    z Movidius `03e7:2150` na `8087:0b37`, tj. **dobootovala firmware**. Race v librealsense 2.53.1:
    `tm_boot` neošetří null z `create_usb_device`.
  - **Proč k tomu u nás dochází:** každý ze tří driverů (Left, Right, T265) má **vlastní `Context`**
    a volá `ctx.QueryDevices()` (`DevicePresent`, perioda 1 s / při timeoutu). V RSUSB backendu
    **každý `query_devices` spouští `tm_boot`**, který nabootovanou-nenabootovanou T265 zkusí
    nahrát firmwarem. Tři kontexty = tři konkurenční bootery téže T265 + dotazy nad běžícími
    streamy („failed to set power state", viděno už 1. 9.).
  - **T265 póza nikdy nepřišla — ani dnes, ani 1. 9.** V záznamech je `IMUState` **100 Hz** (jen
    VN100; T265 by přidala 200 Hz). Info zprávy dnes: `T265: pipeline pripojena` → za 1 s
    `kamera odpojena (timeout + zarizeni chybi)` → dokola `QueryDevices selhalo: failed to set
    power state`. „OK" v panelu Sensors z 31. 8. bylo jen „pipeline se otevřela", ne „chodí
    snímky". Viewer na Pi ukazuje totéž: gyro/accel jedou, pose „No Frames Received" — T265 je po
    zpackaném bootu / pádu klienta v zaseknutém stavu (známé chování, chce fyzické odpojení).
  - **Vedlejší:** `realsense-viewer` s RSUSB backendem při otevřeném okně každou sekundu odvazuje a
    znovu váže `uvcvideo` na obou D435 (770× za 7 min v dmesg) — polling device watcher. Neškodné,
    ale mate při čtení dmesg.
  - **Na pokyn autora opraveno v `ARBot.HALArmbian`** (doména: [hardware.md](hardware.md), sekce
    „RealSense: jeden kontext"): nový `RealSenseShared` — jeden `Context` pro všechny drivery,
    všechny `QueryDevices` pod jedním zámkem (`Query`, vrací `bool?`, `null` = dotaz selhal ≠
    odpojeno), `BootT265` nabootuje T265 synchronně v konstruktoru `T265TrackingCamera` (před
    D435, strop 10 s). T265 dostala práh timeoutů jako D435 (`StallTimeoutsBeforeRestart` = 5,
    `StallRestarts`) — dřív se první timeout + selhaný dotaz rovnaly „odpojena". `OnDevicesChanged`
    se nepoužil (polling zůstal, jen serializovaný) — menší změna, stejný účinek na race.
    Build HALArmbian i ARBot pro OrangePI projde, `DiagnostikaSenzoruTests` zelené; **na zařízení
    neověřeno, nenasazeno** (publish dělá autor z VS). Před testem T265 odpojit a zapojit.
- **T265 nedává pózu ani po opravě driverů — příčina je v kameře/scéně, ne v aplikaci: firmware
  hlásí `SLAM_ERROR Vision`.** Postup a důkazy (sonda `/tmp/t265probe.cpp` na Pi, C++ přímo nad
  librealsense 2.53.1 s DEBUG logem; zdroj v scratchpadu sezení, do repa nepatří — je jednorázová):
  - Nová verze driverů na Pi nasazená (`RealSenseShared` v dll), T265 po replugu nabootovala
    (Movidius → T265 za 13 s od startu aplikace), `pipeline pripojena`, pak „5 s bez pozy … restart
    pipeline" — driver se chová, jak má; póza jen nechodí. `IMUState` pořád 100 Hz (jen VN100).
  - **Intel `rs-pose` bez naší aplikace: 20 s nic.** Sonda: `hardware_reset` funguje (T265 zpět
    za 5 s, firmware nahraje `tm_boot`), pipeline start OK („Activated 1/5 streams", Pose @ 200 Hz),
    0,5 s po startu **`SLAM_ERROR Vision`** z firmware a **0 pose snímků za 15 s**. S gyro+accel:
    **gyro 200 Hz a accel 62 Hz chodí bez chyby**, póza 0 → datová cesta po USB je v pořádku,
    on-device VIO nerozjede vidění.
  - **Fisheye přes USB 2 librealsense odmítá** („Streaming T265 video over USB 2.1 is unreliable,
    please use USB 3 or only stream poses"), takže obraz z rybích ok se na tomhle portu ověřit nedá.
    Teploty v normě (ASIC 41 °C, IMU 32 °C), auto exposure zapnutá.
  - Dvě pasti při sondování, zapsané pro příště: (a) **objekt `rs2::device` drží USB interface 0**
    — pipeline pak dostane `RS2_USB_STATUS_BUSY`/„Unable to open device interface"; pustit ho před
    `pipeline.start` (náš driver to dělá správně, `using` v `Query`); (b) proces zabitý uprostřed
    streamu (SIGPIPE z `head`) nechá T265 ve stavu „T265 is running!" a další start selže — léčí
    `hardware_reset`, který driver dnes **nevolá** (kandidát: při `EscalatingRestart`).
  - **Rozřešeno autorem: v místnosti byla tma.** VIO bez obrazu nenastartuje, odtud
    `SLAM_ERROR Vision`. Test pózy za světla je na 4. 9. Kdyby ani za světla nešla, zbývá test na
    USB 3 (i za cenu dočasného odpojení jedné D435) a pohled na rybí oka ve vieweru.
  - **Hardware reset doplněn do driveru** (na návrh autora): `RealSenseShared.HardwareResetT265`
    (reset pod zámkem, pak `BootT265`), v `T265TrackingCamera` se volá při „T265 is running / busy"
    ze `Start` a po 3 restartech pipeline po sobě bez pózy; nejvýš 1× za 60 s (`HardwareResets`).
    Build OrangePI projde, `DiagnostikaSenzoruTests` zelené; **na zařízení neověřeno, nenasazeno**.
- **Pády aplikace na Pi („chvilku běží a zmizí") se nedaly dohledat — teď už půjdou.** Doména:
  [OrangePi5Ultra/POSTUP.md](../OrangePi5Ultra/POSTUP.md), krok 12.
  - **Proč nezůstala stopa:** journal `volatile`; `/var/log` v RAM a po vybití baterie chyběl celý
    poslední boot; aplikace spuštěná z terminálu (výjimka .NET jde na jeho stderr); core dumpy
    nevznikaly a jádro o pádu procesu mlčí. V přeživších logách (22:10–22:50) o aplikaci ani jádru
    nic — žádný OOM, žádný segfault.
  - **Na robotovi:** trvalý journal (`journald.conf.d/10-arbot-persistent.conf`, na disk přes symlink
    `/var/log/journal`), `kernel.print-fatal-signals=1`, spouštěcí skript `~/arbot/run-arbot.sh`
    (stdout+stderr do `logs/arbot-<datum>.log`, exit kód, minidump .NET) a položka v menu na něj.
    Totéž v `setup-orangepi.sh` (krok 2c) a skript v repu (`OrangePi5Ultra/run-arbot.sh`).
  - **V aplikaci:** `CrashLog` (`Src/ARBot/CrashLog.cs`) — `AppDomain.UnhandledException`,
    `UnobservedTaskException` a výjimka z hlavní smyčky Avalonie → `logs/crash-<datum>.log` a pokus
    dopsat záznam (`ARBotRuntime.Stop()` s limitem 5 s, nový `ARBotRuntime.HasCurrent`). Build x64
    projde; **pád v aplikaci vyvolaný nebyl**, chování handleru na zařízení neověřeno.
  - Mimochodem: apport jeden pád dotnetu zachytil (1. 9. 20:18, SIGSEGV) — ale šlo o pokusný
    `rec.dll` v `/tmp/rec`, ne o ARBot.
- **RustDesk 3× „vytuhl" (černá obrazovka, nešlo se přihlásit) — nejpravděpodobnější příčina je
  zámek obrazovky KDE, ne RustDesk.** Sezení na Pi běží headless na Waylandu (HDMI odpojené,
  „There are no outputs - creating placeholder screen"). KDE má výchozí `Autolock` po **5 minutách**
  nečinnosti: v obou dnešních bootech se `kscreenlocker_greet` objevil přesně 5 min po přihlášení
  (`LockedHint=yes` právě teď) a RustDesk na Waylandu zamykací/přihlašovací obrazovku **neumí
  zobrazit ani ovládat** (známé omezení). Doba „chvíli běží, pak černo" sedí. Druhotné: uživatelské
  UI RustDesku spadlo 2. 9. 21:49 na SIGSEGV v `gtk_window_is_maximized` (flutter window manager),
  to se ale netýká server procesu. Logy RustDesku: `~/.local/share/logs/RustDesk/`, service
  `/root/.local/share/logs/RustDesk/service/`. **Na pokyn autora zámek vypnut** (`Autolock=false`,
  `LockOnResume=false` v `kscreenlockerrc`, sezení odemčeno), krok 2d v `setup-orangepi.sh`,
  POSTUP.md krok 13. Zda tím freezy zmizí, ukáže až další den provozu.
- **Dva záznamy z večera 2. 9. nešly otevřít ve View (`EndOfStreamException` v `MessageIndex.Read`)
  — index se teď opraví ze samotných dat.** Doména: [record-replay.md](record-replay.md), sekce
  „Poškozený záznam". Baterie došla uprostřed záznamu: data přežila až na useknutý poslední snímek,
  sidecar `.idx` u `225830` obsahoval 4 517 položek ukazujících za konec dat, u `230138` naopak
  o 1 409 zpráv zaostal. `MessageIndex.Load/LoadFile` čte sidecar tolerantně, ověří ho proti datům
  a zbytek dopočítá skenem hlaviček rámců; opravený `.idx` zapíše na disk (původní → `.idx.bad`).
  Napojeno do View (`WireView`, `ARBotRuntime.IndexReport`) i `ARBot.Analyze`. 7 nových testů,
  celá sada 1 132 zelená. **Oba záznamy jsou opravené a otevřou se** (4 816 a 6 987 zpráv).
- **Zadání průzkumu FreeRun ve stísněných podmínkách** — viz
  [plan-freerun-stisnene-podminky.md](plan-freerun-stisnene-podminky.md) (commit `9d5886a`); katalog
  pro čtení záznamu sjednocen (commit `19fa2df`).

## 2026-09-02

- **Kamery se na Orange Pi neohlásily — příčina je fyzická (USB 2.0 místo 3.0), a cestou se našla
  slepota v diagnostice.** Doména: [hardware.md](hardware.md),
  [POSTUP.md](../OrangePi5Ultra/POSTUP.md).
  - **Obě D435 se vyčetly jen na USB 2.0** (`speed=480`, `Usb Type Descriptor: 2.1`); 1. 9. byly
    obě na 5000M na témže hubu a týchž portech. Hub sám je na USB3 sběrnici vyčtený na 5000M,
    takže linka **deska↔hub je v pořádku** — nenaskočily SuperSpeed linky **hub↔kamera**.
  - **Na USB 2.0 je konfigurace aplikace nesplnitelná** (změřeno jako matice na jedné kameře):
    hloubka Z16 480×270@30 **+** barva 640×480@30 nejde ani jako RGB8, ani jako YUYV; jen barva
    jede (23,8 fps), jen hloubka se otevře ale dodá 0 snímků. Robot potřebuje obojí, takže se
    neohlásila ani jedna — **není to propustnost při dvou kamerách**, selže i jedna samotná.
  - **Kernel si na SuperSpeed linku ani jednou nestěžoval** — žádné „Cannot enable. Maybe the USB
    cable is bad?", žádné `-71`, žádný nadproud. Hub tam SuperSpeed zařízení **vůbec nedetekoval**.
  - ✅ **Vyřešeno týž den: po odpojení a připojení kamer jedou obě na USB 3.0** (`speed=5000`,
    v dmesg `new SuperSpeed USB device`, **nula** `-71` i „Cannot enable" — těch 83 „USB disconnect"
    je jen samo přepojování). Změřeno hned potom **skutečným driverem**: obě kamery s konfigurací
    aplikace usazené na **30/30 fps**, obě OK, nula zásekových restartů.
  - ⚠️ **POZOR na příčinu — první vysvětlení bylo ŠPATNÉ.** Nabízelo se, že jde o *nedovřený
    konektor* (SS kontakty v USB3-A zásuvce leží hlouběji než ty USB2, takže nedotlačená zástrčka
    dá čistě fungující USB2 bez chyby v logu). **Autor to vyvrátil:** s konektory od předchozího
    dne nemanipuloval, byly zasunuté nadoraz — přepnutí způsobilo teprve odpojení a znovupřipojení.
    Skutečný jev je tedy **netrénovaná SuperSpeed linka při bootu**, která zůstane dole, dokud ji
    nepřinutí hotplug. Mechanicky je zapojení v pořádku.
  - **Otevřené a operačně důležité:** tohle se může **opakovat po každém restartu** — a pak jsou
    kamery po bootu mrtvé, dokud k nim někdo fyzicky nepřijde, což je u robota v terénu
    nepoužitelné. **Jak často to nastává, není změřeno** (žurnál historii bootů nedrží, jeden boot
    dal 5 Gbps a jiný ne, takže je to nejspíš občasné).
    - ⚠️ **Postřeh autora, který mění návrh měření:** teplý `reboot` nechá hub i kamery
      **napájené**, takže USB3 PHY se inicializuje jinak než při **zapnutí ze studena**. Jev se
      může vázat právě na zapnutí — pak série úspěšných teplých restartů **nedokazuje nic**.
      Měřit obojím způsobem a držet zvlášť.
    - **Změřeno týž večer, na nabíječce: 6× dobře, 0× špatně.** Robotu došla baterie, autor ho
      připojil na nabíječku a ethernet — čímž vznikl **studený start zadarmo**. Ten dal
      `5000/5000` (`new SuperSpeed` už 7,3 s po bootu) a **pět teplých restartů po něm taky**.
      Restarty to tedy **nereprodukují**.
    - **Nová hypotéza, kterou to otevřelo: napájení.** Selhání nastalo, když robot jel na baterii,
      která krátce nato došla. Ze záznamů toho odpoledne: napětí **11,7–12,3 V a klesající**
      (medián 12,20 → 12,10 → 12,00 v pořadí běhů), zatímco 1. 9. při funkčních kamerách hlásil
      Roboteq 12,3–12,6 V. SuperSpeed je na kvalitu napájení citlivější než USB2 a selhává přesně
      takhle — tiše, bez chyby v logu. **Není to důkaz** (n=1 na straně selhání, hub se navíc hlásí
      jako self-powered a motor jel celou dobu bez chybového rámce), ale je to jediná stopa, která
      sedí na obojí. **Rozhodne až měření na baterii** — tedy nabít, odpojit nabíječku a zopakovat
      sérii.
    - Léčba, kdyby se potvrdila: porty hubu mají v sysfs `disable`, takže softwarová obdoba
      přepojení jde **bez instalace čehokoli** (`uhubctl` není potřeba) — ale nejdřív ručně ověřit,
      že se kamera vždycky vrátí, než se to pověsí na start systému.
  - **Zavádějící mezistav, na který se dá naletět:** první chyba z librealsense byla
    `failed to set power state` — a to kvůli USB **autosuspend** (`power/control=auto`, oba
    senzory `suspended`). Po `power/control=on` zmizela a objevila se ta skutečná (nesplnitelná
    kombinace formátů). Instalovaná realsense udev pravidla autosuspend **neřeší**. Na systému
    Pi jsem nic nezměnil natrvalo (hodnota se vrátila na `auto`).
- ⚠️ **`ARBot.Analyze` nikdy nepřečetl motorová data — a málem z toho vznikl vymyšlený závěr.**
  Při hledání napětí baterie v záznamu hlásil nástroj **0 motorových rámců**, přestože index
  ukazuje 8381 `MotorStateBase`. První čtení bylo „všechny rámce jsou bez měření", z čehož skoro
  vznikl závěr, že v tom běhu nefungoval **ani motor**. Ve skutečnosti se **ani jeden rámec
  nedeserializoval**.
  - **Příčina:** `RecordFile` v analyzátoru si katalog zpráv skládal sám a **rozešel se**
    s `ARBotRuntime.BuildCatalog` — chyběl mu `MotorStateBase`. Chybějící typ v katalogu se
    projeví tak, že index zprávu ukazuje, ale `Read` vrátí `null`, takže se záznam tváří, **jako
    by ten senzor vůbec neexistoval**. Je to zákeřné: nevypadá to na chybu nástroje, ale na
    chybějící data. Týž soubor přitom na tuhle past **v komentáři varoval** — kousla už jednou
    u `GPSState` (25. 8. 2026, stála hodinu).
  - **Léčba strukturální, ne jednořádková:** nové `MessageCatalog.RecordDefaults()`
    (= `CommonDefaults` + `GPSState` + `MotorStateBase` + `CameraFrame`) volají **oba** konzumenti,
    takže se rozejít nemůžou. Do `CommonDefaults` se to záměrně neslučuje — ten je základ pro
    libovolného konzumenta, kdežto tohle je výslovně „katalog pro čtení záznamu".
  - **Nový test `RecordCatalogTests`** hlídá dvěma způsoby: jmenovitě stavy zařízení a hlavně
    **reflexí každou** zprávu z `ARBot.Common`, kterou lze vyrobit bez parametrů. Ta silná verze
    by oba dosavadní případy chytila sama, aniž by si někdo musel vzpomenout doplnit jméno.
    Seznam výjimek je **prázdný** a chce ke každé položce důvod. Ověřeno dočasným odregistrováním
    `MotorStateBase` — test spadl a typ pojmenoval.
  - **Skutečná data z opraveného nástroje:** ve všech třech dnešních záznamech je **0 rámců bez
    měření**, motor tedy jel celou dobu v pořádku; napětí 11,7–12,3 V (viz hypotéza o napájení výš).
- **Opravena slepota v diagnostice senzorů (`Debug` → `Trace`).** Ze snímku panelu *Debug output*
  bylo vidět, že o nefunkčních kamerách tam **není ani řádek** — protože `D435Camera` hlásí své
  chyby přes `Debug.WriteLine`, což je `[Conditional("DEBUG")]`, a na zařízení běží **Release**.
  Kdyby driver hlásil přes `Trace`, byla by příčina známá za pár sekund místo hodiny měření zvenčí.
  - Převedeno 31 hlášení: `D435Camera` a `T265TrackingCamera` v **obou** HAL (8 + 7 na každý)
    a **obecná chybová cesta všech senzorů** v `SensorBase` (tam je to nejdražší — bez ní se
    u nefunkčního senzoru nedozvíš vůbec nic). Throttling v `SensorBase` (první chyba a pak každá
    64.) platí dál, takže proud nezaplaví.
  - **Vývojářské dumpy zůstaly v `Debug`** — výpis intrinsik kamery (`Debug.WriteLine(name + …)`)
    je ladicí pomůcka, ne diagnostika poruchy.
  - **Nový strážný test `DiagnostikaSenzoruTests`** hlídá obě strany: že se v ovladačích
    nevyskytuje `Debug.WriteLine($"{Name}…` (tedy hlášení o stavu senzoru v Debug) a že ty hlášky
    v ovladačích kamer **vůbec jsou** — jinak by první test prošel triviálně a slepota byla zpátky.
    Že chytá, ověřeno dočasnou regresí (spadl a pojmenoval soubor i řádek).
  - **Zúžení testu, které si vynutil sám test:** `T265TrackingCameraNative.cs` nemá diagnostiku
    vůbec (0 `WriteLine`) — je to zakomentovaná varianta, `ARBotHW` ji nevytváří, takže se
    z hlídání vyjmula podle přesného jména, ne `StartsWith`.
  - **Konvence zapsána do [CLAUDE.md](../CLAUDE.md)**, protože ta past kousla už dvakrát (poprvé
    u hlášky o zahozeném měření ve fúzi, 20. 8. 2026).
  - **Ověřeno, včetně zařízení:** build x64 i OrangePI zelený, testy **1089 zelených**. A hlavně
    **na Pi z RELEASE buildu** — driver tam vypsal `pipeline pripojena.` u obou kamer. V Release
    je `Debug.WriteLine` vykompilovaný pryč, takže je to přímý důkaz, že oprava funguje právě tam,
    kde na ní záleží. (Ověřeno malým programem nad Release ARM knihovnami, ne celou aplikací.)

- **O vývoji EKF nebylo vidět nic — a přitom data tekla celou dobu.** Na dotaz „jak by šlo
  pozorovat vývoj EKF" se při průzkumu ukázalo, že `RobotStateMsg.Covariance` (5×5 `P`) jde na
  Stream i do záznamu **od začátku**, ale v [TelemetryColumns.cs](../Src/ARBot/Telemetry/TelemetryColumns.cs)
  z ní nebyl **ani jeden sloupec**. Nebyla to tedy chybějící data, ale nezobrazená.
  Doména: [ekf-fusion.md](ekf-fusion.md) → „Jak filtr pozorovat", [telemetry-view.md](telemetry-view.md).
  - **Šest nových sloupců** do tabulky i grafu: `σ polohy`, `σx`, `σy`, `σ kurzu`, `σv`, `σω`.
    Protože se neposílá nic navíc, **funguje to zpětně nad staršími záznamy**.
  - **`σ polohy` = √(Pxx+Pyy)** je jedno číslo do grafu na otázku „roste mi nejistota?"; kterým
    směrem, řeknou `σx`/`σy`. **Není to poloosa elipsy** — ta by brala v úvahu i korelaci obou os
    a patří do panelu, ne do tabulky.
  - **Výpočet je v `ARBot.Common/Fusion/StateSigma.cs`, ne v lambdě sloupce** (6 testů). Dva důvody:
    je to doménová matematika nad kovariancí, ne formátování; a `TelemetryColumns` žije v projektu
    `ARBot`, na který `ARBot.Common.Tests` **nevidí**, takže v lambdě by to bylo neotestovatelné.
  - **Chybějící kovariance = prázdný sloupec, ne nula** — nula by lhala „filtr si je jistý".
    `StateSigma` vrací `null` i při malé matici a při **záporném rozptylu** (rozpadlá kovariance),
    protože NaN by se v grafu tvářil jako platná hodnota.
  - **Přepínač Azimut se na σ neuplatňuje** a je to v kódu i poznámkou u `Mark(...)`: σ je velikost
    odchylky, ne orientace.
  - **Ověřeno strojově i to, co by jinak musel proklikat člověk:** jednorázový headless test
    (mimo repozitář) postavil `RobotStateMsg` se známým `P` a přečetl hodnoty všech šesti sloupců
    včetně převodu na stupně a včetně prázdna při `Covariance = null`. Testy 1076/1076, build x64
    i OrangePI čistý. **Panel s tím nikdo neproklikal** a **na zařízení to neběželo.**
- **Zjištění k dalším krokům (od autora, zapsáno místo domněnky):** `EKFStepMsg` **není** správná
  cesta k vnitřku filtru. Engine je **asynchronní s okny historie a zpětnými opravami**, takže
  „jeden krok" v něm nemá odpovídající věc; ta zpráva popisuje synchronní krok klasického EKF
  (pozůstatek z ARBot2, nikdo ji neposílá). Případné zveřejnění vnitřku je tedy úkol na **nový tvar
  zprávy**, nejspíš „aktuální koncový stav". Objem není argument proti: měření chodí ~100 Hz (IMU),
  ale proti obrázkům je to šum.
- **Zamčená a soukromá branka byla průjezdná — opraveno.** Vada nalezená mimochodem při včerejším
  rozboru bariér: `TravelProfile.BlocksNode` testoval **jen** tag `barrier`, kdežto `BlockedAccess`
  se uplatňoval jen na **cesty** v `AcceptsWay`. Uzel `barrier=gate` + `access=private` tedy
  plánovač bral jako průchozí. Detail: [osm-nav.md](osm-nav.md).
  - **Není to teoretické:** `haje.osm` 1×, `Piestany.osm` 2×, `Bratislava.osm` 10× brána
    s `access=private`. Po opravě přibylo blokovaných uzlů **ležících na průjezdné cestě**:
    haje 1, Piestany 1, modrany 1, Bratislava 4, HajeRovne 0.
  - **`BlocksNode` blokuje nově trojí:** nepřekonatelná bariéra (beze změny), `locked=yes`
    (podle OSM „obvykle zamčeno, bez klíče se neprojde" — robot klíč nemá) a `BlockedAccess`,
    tedy **týž seznam a táž politika jako u cest**. `access=customers`/`destination` neblokují,
    stejně jako u cest.
  - **Dvě omezení záměrně:** posuzují se jen uzly **s tagem `barrier`** (jinak by se síť rozpojila
    tam, kde překážka není), a **brána bez omezení dál neblokuje** — na křížení plotu s cestou je
    `gate` právě tou cestou skrz.
  - **Sémantika `locked` ověřena na wiki OSM**, ne odhadnuta. Platí pro **všechny** profily, ne jen
    pro robota — zamčená brána není průjezdná pro nikoho.
  - **Ověřeno:** 5 nových testů, **celá sada zelená (1070)**, build x64 i OrangePI čistý.
    Mimochodem sjednoceno rozpoznávání „ano" (`yes`/`true`/`1`) do `IsYes`, které dosud existovalo
    jen v `IsOneway`.
- **Zkušební profily s úmyslně vadnými hodnotami dělaly sadu červenou.** `ProfilyVRepuTests`
  skenuje `config/*.cfg` **na disku**, takže viděl i necommitnutý `config/profil.cfg` s `start=asd`
  (pozůstatek ladění validace z 31. 8.) a hlásil ho jako vadu profilu. Ověřeno odložením změn
  (`git stash`), že to **nesouviselo** s opravou bariér výš. Autor ty profily smazal, v `config/`
  zůstaly jen verzované `pi-freerun.cfg` a `simulace-freerun.cfg`.
  - **Latentně to zůstává:** stačí jeden zapomenutý pokusný profil vedle verzovaných a sada je
    červená, aniž by v repu bylo cokoli špatně. Kdyby to začalo obtěžovat, řešení je omezit test na
    **verzované** soubory (`git ls-files`) nebo pokusné profily pojmenovat vzorem, který
    `.gitignore` i test přeskočí. Teď se s tím nic nedělá — na skutečnou vadu v `config/` ten test
    upozorní správně a to je jeho účel.
- **První FreeRun na železe ve stísněných podmínkách (`records/20260902-222601.rec`, 417 s) skončil
  nárazem — rozbor z dat, žádná změna chování.** Nový příkaz `ARBot.Analyze localplan` (stavy plánu
  v čase, `|požadovaný − dosažený cíl|`, délka plánu, dosah potvrzeného, rychlost 1. uzlu proti
  příkazované, podíl nouzového stopu, min. odstup proti `SafeDist`, resety gridu, skoky pózy;
  `--from/--to` detail okna). Doména: [occupancy-and-local-planning.md](occupancy-and-local-planning.md),
  [mission-freerun.md](mission-freerun.md), [path-following.md](path-following.md).
  - **Koridor byl jen ve 2 % cyklů** (180 z 7 672, šířka 0,5–1,0 m), zbytek „drž kurz" — mrkev tedy
    ležela skoro celou dobu **3 m přímo vpřed bez ohledu na terén**.
  - **Mrkev nedosažitelná v 97 % plánů** (rozdíl požadovaný − dosažený cíl p50 0,89 m, p90 2,49 m).
    Fallback „jeď alespoň co nejblíž" z toho dělal dvě věci: (a) **detour 8–24 m skrz `Unknown`**
    (délka plánu p50 8,3 m, p90 22 m, `HorizonM` 25) pro mrkev 3 m daleko a o 0,3 m nedosažitelnou;
    (b) když detour nebyl, **pahýl 0,5 m k nejbližší buňce u čela překážky** — a přesně ten robot jel
    v jediném úseku s uvolněným stopem (233–267 s, příkaz 0,10 m/s, min. odstup **0,05 m**).
  - **Eskapovací zóna (`EscapeRadius` 0,5 m) byla trvale aktivní:** ve stísněném prostoru je robot
    pořád do 0,5 m od `Blocked`, takže 52 % plánů vedlo s odstupem **pod `SafeDist`** (min 0,00 m).
    Relaxace navržená pro „odjet od zdi, u které jsem zaparkoval" tak dovolila plánovat půdorysem
    robota skrz překážku.
  - **Potvrzeně sjízdný dosah = 0 m ve 100 % plánů** (1. uzel vždy na podlaze 0,05 m/s). Poslední
    grid: `Free` 1,2 %, `Blocked` 15,1 % (téměř vše geometrie), `Unknown` 83,7 %; v čase `Free`
    4–12 %. Nelze z dat oddělit, zda podlahu drží `VBrake` (nic `Free` po dráze) nebo `VClear`
    (při `maxspeed=0.1` dá rampa 0,4–0,8 m rychlost ≥ 0,05 až od odstupu 0,6 m) — `MinVClear/MinVBrake`
    do `LocalPlanMsg` nejdou, jen do Debug outputu.
  - ⚠️ **Podlaha 0,05 m/s NENÍ strop úseku, ale rychlost příjezdu do uzlu.** `PathPlanner` bere
    `Speed` waypointu jako strop **v uzlu** a `PathResult.Control` mezi uzly jede od `MaxSpeed` a
    brzdí tak, aby do dalšího uzlu **dojel** na jeho strop. Naměřeno: plán 0,05, příkaz 0,10 (= celý
    `maxspeed`). Při skutečném stropu 1,2 m/s by „plouživý" úsek skrz neznámo robot projel skoro
    plnou rychlostí — invariant „nejeď rychleji, než z čeho zastavíš na hranici potvrzeného" tedy
    mezi uzly **neplatí**. Doc occupancy-and-local-planning.md tvrdí opak; opravit až s léčbou.
  - Vedlejší: nouzový stop aktivní 92 % času (autor ho držel), `RobotBlocked` souvisle 110–125 s,
    žádný reset gridu ani skok pózy > 0,3 m (póza při stání jitteruje 9 mm/0,1 s — proto se v rozboru
    měří čistý posun, ne součet kroků).
  - **Rozhodnutí zatím žádné — vzniklo zadání průzkumu pro další sezení:**
    [plan-freerun-stisnene-podminky.md](plan-freerun-stisnene-podminky.md) (hypotézy A–F, navržené
    pořadí oprav, kritéria hotovo). Kandidáti: fallback při nedosažitelné mrkvi vracet jako selhání
    (ne pahýl / detour), eskapovací zónu omezit na skutečný únik, `Speed` waypointu udělat stropem
    úseku, a nad tím vrstva „před robotem není sjízdno → zastav a rotuj ke sjízdnému".

## 2026-09-01

- **Profil pro FreeRun na Orange Pi — a cestou se ukázalo, že profily na zařízení vůbec
  nefungovaly.** Vzniklo [`config/pi-freerun.cfg`](../config/pi-freerun.cfg); doména:
  [mission-freerun.md](mission-freerun.md), [configuration.md](configuration.md).
  - **Vlastní profil je krátký** (`mission=freerun`, `record=true`) a hlavní obsah jsou komentáře
    o tom, **co se záměrně nenastavuje**: `map=` mise nepotřebuje, `corridor=` je hranová
    lokalizace **proti mapě** (mise má vlastní `CorridorSource` a na tom stupni nezávisí),
    `mapcorr=` bez mapy nemá co dělat, `start=` bez mapy není z čeho hádat. Ověřeno v kódu
    (`ARBotRuntime`, case „freerun"), ne odhadnuto — navigátor se navíc zakládá bezpodmínečně,
    takže mise opravdu naskočí.
  - **Nový parametr `record=`** (na žádost autora): `true` založí při startu režimu Run
    `records/yyyyMMdd-HHmmss.rec`, jinak se hodnota bere jako cesta. Do té doby se záznam dal
    zapnout **jen ručně z UI**, což na zařízení pouštěném přes SSH nešlo — a bez záznamu nejde
    běh rozebrat přes `ARBot.Analyze`. Řeší to jedno místo (`ARBotRuntime.Start`), takže platí
    bez ohledu na to, odkud se Run spustil; cesta předaná volajícím (tlačítko *Run + záznam*)
    profil přebíjí.
  - ⚠️ **Profily na zařízení do dneška nefungovaly a doc to tvrdil opačně.** `configuration.md`
    psal, že fallback na `AppContext.BaseDirectory` znamená „totéž zadání funguje na vývojovém
    stroji i na zařízení". Na Pi ale v `~/arbot` **není `.git` ani `config/` ani `OSM/`** (ověřeno),
    takže `config=config/pi-freerun.cfg` ukazovalo na neexistující soubor = **chyba při startu**.
    Léčba: `ARBot.csproj` kopíruje `config/*.cfg` **a `OSM/*.osm`** (na výzvu autora) do build
    outputu. OSM je ~30 MB v 17 souborech — poznamenáno, jak to případně zúžit.
  - **Nový strážný test `ProfilyVRepuTests`:** každý `config/*.cfg` musí projít registrem a každá
    hodnota typu `Path` musí ukazovat na existující soubor (registr kontroluje jen **tvar** cesty).
    Že test skutečně chytá, jsem ověřil dočasným vadným profilem — spadl na neznámém klíči,
    neplatné hodnotě výčtu i na neexistující mapě.
  - **Ověřeno:** build x64 i OrangePI zelený, testy **1065 zelených**. Profil jsem načetl
    **v prostředí Pi bez repa** malým programem nad ARM knihovnou: `RootOrBase()` spadl na adresář
    aplikace, profil se našel a `ParamStore.Build` ho vzal s nulou varování
    (`mission=freerun`, `record=true` z profilu, ostatní z defaultů).
  - **Nový parametr `autorun=`** (druhá žádost autora): spustí režim **Run** sám po startu
    aplikace, po `WaitReady` a ~3 s ustálení — stejným postupem jako self-test, takže se v UI
    neklikne nic. Skládá se s `record=` (autostart volá `RunMode()`, záznam řeší
    `ARBotRuntime.Start`), a při `selftest=true` se **ignoruje** a zapíše proč (self-test si Run
    spouští sám, druhý start by první zastavil).
    ⚠️ **Se zapnutou misí se robot rozjede sám**, bez dalšího pokynu; zastaví ho jen nouzové
    zastavení nebo *Stop*. Ta prodleva je na **ustálení, ne bezpečnostní** — a je to tak napsané
    i v profilu a v dokumentaci, aby si to nikdo nevyložil jako pojistku.
  - **Nový parametr `maxspeed=` a odstranění mrtvého pole** (třetí žádost autora, který se ptal,
    jestli jde omezit rychlost).
    - **Nešlo.** Rychlost drží `Profile.MaxAllowedSpeed = 1,2 m/s`, statické pole v kódu;
      `Profile` v registru [záměrně není](configuration.md) kvůli odvozeným statickým polím.
    - ⚠️ **`FreeRunConfig.MaxSpeedMps` byl mrtvý.** Měl popis „strop rychlosti mise" i validaci,
      ale **nikdo ho nečetl** — a číst ho ani nešlo: šev do lokální vrstvy je
      `SetGoal(worldX, worldY, corridorWidthM)` a kanál pro rychlost tam není. Vypadalo to jako
      hotová funkce, přitom nastavit ho nedělalo nic. **Odstraněno** i s řádkem v dokumentaci.
    - **`maxspeed=` nastavuje `Profile.MaxAllowedSpeed` v `Program.Main`**, tedy před složením
      runtime. Musí to být tam: hodnotu čtou tři místa **při vzniku objektu** (driver motoru
      a `TrapezoidMotionProfile` v konstruktoru, `LocalPlannerConfig.MaxSpeed` inicializátorem
      pole), takže cokoli vzniklé dřív by drželo starou hodnotu a strop by platil jen zčásti —
      u bezpečnostního omezení nejhorší možný výsledek. Test to drží doložené.
    - **Past s odvozenými poli se tím neotvírá** — z `MaxAllowedSpeed` nic nederivuje
      (`MaxTheoreticalSpeed` se počítá z obvodu kola a otáček); i na to je test. Zbytek `Profile`
      zůstává mimo registr.
    - **Nekladnou hodnotu odmítne registr** (nový parser `ParamParsers.Kladne`), hodnota nad
      technicky dosažitelnou rychlost se **ořízne s hláškou** — odmítnout kvůli optimistickému
      číslu start robota v terénu by bylo horší než ho zpomalit.
    - **V profilu je `maxspeed=0.1`** (na pokyn autora), tedy ~1/10 kroku chůze: robota jde
      dohnat a zastavit rukou. V kódu zůstává 1,2.
    - **Falešný poplach, který se cestou vyloučil:** `LocalPlannerConfig.PrefDist` (odstup, od
      kterého se rychlost neomezuje) **nepochází** z `MaxSpeed`, ale z `Profile.PrefDist` — nízký
      strop tedy odstupy od překážek neposouvá. Zbývá jen mírný vedlejší efekt: `MinCostSpeed`
      (0,05) je pevná a při stropu 0,1 je to polovina maxima místo ~4 %, takže se v ceně plánování
      smrskne rozdíl mezi „sotva průjezdné" a „volné". Neřešeno, jen zaznamenáno.
  - **Neověřeno:** že s tím profilem aplikace na Pi skutečně nastartuje a FreeRun pojede —
    to chce nasadit nový build (**starý build profil odmítne**, protože `record=` a `autorun=`
    jsou pro něj neznámé klíče, a to je tvrdá chyba při startu; totéž `maxspeed=`). A hlavně: **FreeRun na HW nikdy
    neběžel**, robot se s ním rozjede. Doporučený první pokus je `autorun=false` na příkazové
    řádce a Run naklikat ručně, až senzory hlásí OK a kurz se usadil.
- **Hláška fúze „zahozeno mereni starsi nez okno historie" byla zavádějící — opraveno.** Autor si
  na snímku všiml, že fúze zahazuje odometrii **zpožděnou o 7 ms**, přestože okno je **3000 ms**,
  a správně pojal podezření na hlášku. Podezření potvrzeno testem, ne úvahou
  ([DroppedTooOldReasonTests](../Src/ARBot.Common.Tests/Fusion/DroppedTooOldReasonTests.cs)):
  - **V ustáleném běhu se měření 7 ms za nejnovějším nezahodí** — projde, je hluboko uvnitř okna.
  - **Po inicializaci se zahodí** — a to **stejně při okně 3 s jako 60 s**. Rozhoduje totiž
    podmínka `m.TimeStamp <= tBase`, tedy **základ filtru**, ne okno. Před základ se dostat nejde,
    protože tam není stav; velikost okna na tom nic nezmění.
  - **Není to vada fúze, chování je správné.** Vadná byla jen hláška — a hned ve dvou věcech.
    (a) Vinila **okno**, které s rozhodnutím nemělo co dělat; nově obě situace rozlišuje
    (`starsi nez okno historie … merenie doslo POZDE` vs. `starsi nez zaklad filtru …
    OKNO ZA TO NEMUZE`). (b) **Na druhou vadu upozornil autor:** slovo „opozdeno" tvrdí, že
    měření došlo pozdě — ve druhém případě ale opožděné být vůbec nemuselo, jen **základ filtru
    byl postaven až za ním**. Tím se hledání chyby posílalo do doručování měření místo k `tBase`.
    Teď se píše „je o N ms starsi nez tBase … Merenie NEMUSELO byt opozdene" a test na to slovo
    přímo hlídá zákaz.
  - **Proč to chodí v párech `Odo/speed` + `Odo/rate`:** `SDC2160Ex` bere razítko na začátku
    `GetMeasurement` a pak čte čtyři řádky, takže jeho měření je o ~7–9 ms starší než okamžik
    zařazení. Hned po inicializaci pózy tedy první motorový rámec nutně propadne.
  - **Dvě různá `tBase` v jednom výpisu nejsou reinicializace:** `AsyncFusionEngine` se zakládá
    při každém Start a panel *Debug output* se mezi běhy nemaže. Skutečný signál problému by bylo,
    kdyby hlášky chodily i po prvních sekundách běhu s krátkou historií.
  - **Ověřeno:** 5 nových testů (včetně dvou na znění hlášky přes `Trace`), celá sada
    **1062 zelených** 2× po sobě, build x64 i OrangePI čistý. Upraven i
    `TraceInfoBridgeTest` — opíral se o staré znění, které bylo nesprávné i v jeho vlastním
    scénáři (2 s před `tBase` při prázdném bufferu). Doména: [ekf-fusion.md](ekf-fusion.md).
- **Problémová pravá D435 dořešená: vada byla na fyzické vrstvě, plus dvě vady v našem kódu.**
  Navázáno na hlášení z 31. 8. („T265 naběhla a pravá kamera se odmlčela"). Rozbor:
  [decisions.md](decisions.md), fyzická stránka [POSTUP.md](../OrangePi5Ultra/POSTUP.md).
  - **Co je naopak zdravé:** dvě D435 na jednom USB3 hubu jely **120 s i 375 s na 30/30 fps,
    nula timeoutů**. Hub je tedy neuškrtil. **T265 do toho měřitelně zasahuje**, ale zásek
    sama nezpůsobí: `CLEAR_HALT` vyskočí z 1 na ~72 a kamery prvních ~100 s kolísají na
    20–30 fps. Zásek po ~75 minutách pod plnou zátěží aplikace se reprodukovat **nepodařilo**.
  - **Vada 1 (náš kód): zaseknutá kamera se tvářila zdravě navždy.** Při timeoutu se ptáme
    `DevicePresent()`; kamera ale z USB nezmizela (v `dmesg` žádné odpojení), takže se pipeline
    nezbourala, `connected` zůstalo true a `IsError` hlásil **OK**. Nově se počítají po sobě
    jdoucí timeouty a po třech (~3 s bez snímku při požadovaných 30/s) se pipeline restartuje;
    `Teardown` shodí `connected`, takže panel poctivě ukáže CHYBA. Přidána diagnostická
    vlastnost `StallRestarts`.
  - **Vada 2 (náš kód, našla se až při ověřování): selhání dotazu na USB se vydávalo za
    odpojení.** `DevicePresent()` volá `ctx.QueryDevices()`, a to nad běžícími streamy umí samo
    spadnout na `failed to set power state` — což se hlásilo jako „kamera odpojena", takže by se
    šlo hledat kabel u kamery, která je na místě. `DevicePresent()` je teď **`bool?`**
    (`null` = nepodařilo se zjistit) a ptá se **až po překročení prahu**, ne při každém timeoutu.
  - **Vada 3 (fyzická, ta hlavní): port 4 hubu měl vadné spojení.** Pravá D435 nepřežila USB
    reset — `device not accepting address, error -71` pro adresy 4 až 8, pak `USB disconnect`,
    a rebind hubu skončil `unable to enumerate USB device`. Softwarově se vrátit nedala.
    **Autor kamery fyzicky přepojil** (tutéž kameru do jiného portu hubu) a od té chvíle jsou
    obě na 5 Gbps a 40 s streamu bez jediné chyby. **Vada tedy jde za portem 4 nebo za kabelem,
    který v něm byl, ne za kamerou.** `-71` je zároveň rozlišovací znak: dřívější problém
    s řetězem dvou hubů se projevoval *bez* jakékoli chyby kernelu.
  - **Co jsem cestou rozbil, ať se to neopakuje:** ten USB reset měl jen napodobit zásek
    (na zdravém zařízení zůstane zařízení vyčtené) — tady vyhodil pravou kameru ze sběrnice
    natrvalo a následný unbind/rebind hubu dostal do nefunkčního stavu i levou. Bez fyzického
    přepojení se z toho nešlo dostat. Zapsáno do POSTUP.md jako varování.
  - **T265 se po nabootování hlásí jiným USB ID** (`03e7:2150` Movidius před bootem →
    `8087:0b37` po něm). Proto ta střídavá hlášení „Error booting T265" / „T265 naběhla" —
    není to porucha, je to fáze.
  - **Ověřeno:** build x64 i OrangePI zelený. Na zařízení: nová větev proběhne (s uměle
    zkráceným timeoutem `StallRestarts` roste, `IsError` = CHYBA, pipeline se znovu chytne),
    s produkčním nastavením obě kamery 40 s na 30 fps a nula zásekových restartů.
    **Neověřeno:** že to zachrání skutečný zásek v běžící aplikaci — ten se nepodařilo vyvolat.
  - **První stabilní běh všech senzorů na OrangePi** (snímek od autora):

    ![Všech šest senzorů OK na OrangePi](media/orangepi-sensors-first-stable-run.png)

    Panel *Sensors* hlásí **OK u všech šesti** — VN100 IMU, SDC2160Ex, uBloxGps, **T265** i
    **obě D435**; poprvé tedy jede i T265 zároveň s oběma kamerami. Vpravo dokument *Obrázky*
    s RGB a překryvem pravděpodobnosti z obou kamer (640×480). Mimochodem je na snímku vidět
    i **potvrzení opravy času**: razítko snímku `21:17:21.068` sedí na systémové hodiny 21:17 —
    před opravou `TimeBase` byl čas o hodiny napřed (viz [decisions.md](decisions.md), 31. 8.).
  - **Potvrzeno autorem týž den: aplikace běží stabilně.** Nasazený build opravu **obsahuje**
    (ověřeno v DLL), takže to je skutečný test opraveného driveru. V `dmesg` od přepojení
    **nula** `-71` i odpojení, `CLEAR_HALT` jen 21 při rozjezdu. Nejpravděpodobnější čtení:
    skutečnou vadu odstranilo **fyzické přepojení**, kód je záchranná síť, která zatím nemusela
    zasáhnout.
  - **Zbývající slepé místo:** `StallRestarts` ani hlášky driveru **nejsou nikde vidět** —
    `Debug.WriteLine` jde do panelu *Debug output*, ne do souboru (dnešní `~/*.log` mají 0 B),
    takže zpětně nelze zjistit, jestli záchrana někdy zasáhla. Kdyby se zásek vrátil, stálo by
    za to `StallRestarts` vystavit v panelu senzorů nebo do `PerfMsg`.

- **Hotovo: měření výkonu řízení, fáze 1 a 2** podle
  [plan-perf-monitoring.md](plan-perf-monitoring.md) — 23 nových testů, celkem **1040 zelených**
  (baseline 1017), build x64 i OrangePI čistý. Doména: [perf-monitoring.md](perf-monitoring.md).
- **Měření sedí ve `Scheduler`u, ne v časovači, který ho pumpuje.** Je to jediné místo, které zná
  *plánovaný* i *skutečný* čas taktu, takže zpoždění spočítá zadarmo; a protože callback samo volá,
  změří na témže místě i dobu práce a jádro (`Thread.GetCurrentProcessorId`). Časovač o svém
  zpoždění neví nic. Bez nastaveného odběratele (`Metrics == null`) je cena měření jeden test na
  null za takt.
- **Sběrač má vlastní časovač, ne řídicí mřížku.** Kdyby visel na scheduleru, přestal by posílat
  přesně ve chvíli, kdy se nestíhá — tedy když je nejvíc potřeba; nezávislý časovač navíc zachytí
  i případ, kdy řízení stojí úplně. Posílá `PerfMsg` 1×/s do streamu, takže totéž jde současně
  do UI i do záznamu a nic se nemusí párovat.
- **Zahozené zprávy stupňů se do dneška nepočítaly vůbec** — stupeň s politikou
  `DropOldest`/`DropNewest` mohl tiše ztrácet data a nikdo to nepoznal. Počítat je přímo nejde:
  `TryWrite` vrací **`true` i když se něco zahodilo** (kanál zahodí *jinou* zprávu). Odvozuje se
  proto z bilance `zapsané − vyzvednuté − délka fronty`, v pořadí odečtů, které může jen
  podhodnotit — měření zahození nikdy nevymyslí.
- ⚠️ **První měření hned něco našlo, a je to nález, ne uklizený řádek:** 10 s simulace na Windows
  → **3–4 zameškané takty za sekundu**, zpoždění taktu avg 65–86 ms a max ~108 ms při periodě
  100 ms, **zatímco vlastní práce taktu trvá pod 1 ms**. Brzdí tedy *časovač*, ne řídicí kód.
  Tím **padla podmínka, kterou si spec sama položila** pro dva odložené nálezy (dohánění
  zameškaných taktů; krok rampy dobrzdění počítaný z periody místo ze skutečného odstupu) —
  „pokud naměříme nulu, je to akademické". Nula to není.
- **Rozpracováno / další krok:** ani jeden z těch dvou nálezů se **neopravuje**. Číslo je
  z Windows, kde hrubé rozlišení `System.Threading.Timer` samo stačí jako vysvětlení, a měnit
  politiku dohánění (tedy brzdné chování robota) podle čísla z vývojového stroje by byla táž chyba
  jako měnit ji podle domněnky. **První krok je přeměřit totéž na OrangePi** a teprve podle toho
  nastavit `perfwarn` (dnes odhad 70 %). Pak fáze 3 (teplota, frekvence, CPU stroje — přes HAL)
  a fáze 4 (`ARBot.Analyze perf`).
- **Panel *Tools → Výkon* autor proklikal** (téhož dne, „zdá se to být OK") — tím je plán
  odškrtaný celý. Automatem ověřený panel není; bez člověka šel ověřit jen build se statickou
  kontrolou bindingů (všechny šablony a sloupce mají `x:DataType`).
  - **Verdikt je na Windows červený (`NESTÍHÁ`) a je to správně** — plyne ze zameškaných taktů
    níž, ne z vady panelu. Zapsáno i do specu, aby to příště nikoho nezmátlo: plán u toho kroku
    čekal „verdikt je zelený", což na tomhle stroji nastat nemůže.
- **Neověřeno:** běh na zařízení; cena měření (že `perf=true` sama nezhorší obsazenost);
  rozpad po jádrech (big.LITTLE je vlastnost cílového HW, test pokrývá jen agregaci).
- ⚠️ **Mapa se načítala profilem CHODCE, a mýlila se v obou směrech naráz.** Našel to autor v
  náhledu: „parsování OSM vynechá modrou čárkovanou cestu". Modře čárkovaně kreslí OSM
  `highway=cycleway` — a ten `TravelProfile.Pedestrian()` neměl v `AllowedHighways`, takže ho
  `AcceptsWay` tiše zahazoval. Netýkalo se to jen náhledu: **týmž profilem se sestavovala
  navigační mapa z `map=`**, podle které robot jede. Detail: [osm-nav.md](osm-nav.md).
  - **Změřeno, ne odhadnuto:** `haje.osm` má 387 cest a zahazovalo se z nich **9 cyklostezek**
    (plus 1 `service` s `access=private`, což je správně) — tedy **jediná systematická ztráta**.
    Jinde totéž: `HajeRovne.osm` 21, `Piestany.osm` 13, `modrany.osm` 36. Ostatní zahozené
    (dálnice, přivaděče, nástupiště) jsou vyloučené právem.
  - **Opačný směr téže vady:** `steps` se naopak **přijímal** (9 cest na `haje.osm`, 37 na
    `HajeRovne.osm`), takže plánovač mohl vést trasu po schodech, které kolový robot nevyjede.
    Pro robota nebezpečnější než chybějící cyklostezka.
  - **Seznam bariér u chodce míří vedle dat** (na dotaz autora, jestli parsování řeší závory
    a betonové pilíře). `BlocksNode` se dívá **jen na uzly**, ale `Pedestrian().BlockingBarriers`
    obsahuje `wall` a `fence` — a ty jsou v obou změřených souborech **výhradně cesty**. Nad těmi
    daty tedy neblokoval nic (není to vlastnost kódu — `fence` na uzlu by zablokoval), zatímco
    bodové bariéry, které tam skutečně jsou, v seznamu chybí: `gate` (11 na `haje.osm`, 19 na
    `HajeRovne`), `bollard`, `block`, `lift_gate`.
    - **Pozor na formulaci, na kterou autor upozornil:** chybět v grafu **není totéž co nevidět je**.
      Fyzickou překážku robot vnímá kamerami a řeší lokální vyhýbání; z grafu plyne jen to, že přes
      ten uzel plánovač trasu vést *smí*. A `barrier=gate` neznamená „zavřeno" — spousta bran je
      průchozích.
  - **Léčba: nový `TravelProfile.Robot()`** (6 testů), kterým načítají **obě** cesty —
    `ARBotRuntime.ReadNetwork` i náhled ve World pohledu. Cyklostezky dovnitř, schody ven, bariéry
    jen ty **opravdu nepřekonatelné** (`stile`, `turnstile`, `kissing_gate`, `cycle_barrier`).
    `Pedestrian()`/`Car()`/`Bicycle()` zůstávají beze změny.
  - **Závory a sloupky se ZÁMĚRNĚ neblokují** — rozchod robota je 0,41 m, takže mezerou projede;
    `gate` navíc neznamená „zavřeno"; a blokovat je všechny by v parku plném bran síť rozpojilo.
    Cena je opačná: plánovač může vést trasu skrz opravdu zavřenou bránu a robot tam dojede
    a zastaví. **Je to úsudek, ne měření** — na skutečném místě patří ověřit, že se robot brankami
    protáhne, a případně `gate` doplnit.
  - **Dopad, se kterým se počítá:** přibyly hrany, takže se změnilo i to, proti čemu koreluje
    occupancy grid (`RoadScene.IsRoad`) — čísla v
    [map-correlation-localization.md](map-correlation-localization.md) se můžou posunout.
- **World pohled: mapa načtená z panelu je nově NÁHLED, ne přepis navigační sítě.** Vyšlo to
  z otázky „co znamená ten starý úkol *sjednotit mapu s WorldViewDocument*". Odpověď: mapa se do
  aplikace dostávala dvěma nezávislými cestami — runtime (`map=` → `RoadNetwork` → `MapMsg` do
  streamu) a tlačítko *Načíst OSM mapu…*, které si soubor parsovalo samo. Detail:
  [world-view.md](world-view.md).
  - ⚠️ **Skutečná vada byla šířka cest:** runtime bere `roadwidth=` (výchozí **3 m**), panel měl
    natvrdo **2 m**. Týž soubor tedy měl v panelu jinak široké pásy než mapa, podle které robot
    jede — a komentář u `ARBotRuntime.ReadNetwork` přitom slibuje opak („tatáž pro navigační
    i vizuální mapu"). Panel teď čte `roadwidth=` a **použitou šířku píše do stavového řádku**,
    takže je vidět, když si ji člověk přetočí.
  - **Zadání upřesnil autor:** smyslem tlačítka je **„vizualizovat to, co dostane robot, dřív než
    to dostane"**. To rozhodlo zbytek — náhled musí být vidět **vedle** navigační sítě, ne místo ní,
    jinak nejde porovnat. Vznikla proto **čtvrtá mapová vrstva** (zelený obrys, `SetPreviewMap`)
    souměrná s „Mapa (vize)": mimo stream i mimo záznam. *Načíst* navigační síť nepřepisuje,
    *Smazat* maže jen náhled.
  - **Panel přeuspořádán** (zadání autora): *Podklad* nahoru, *Mapa (OsmNav)* dolů, cesta k MBTiles
    a *Uložit výřez* se ukazují podle volby v nabídce. Z nabídky podkladu zmizelo **„Bez podkladu"** —
    dělalo přesně totéž jako odškrtnutý checkbox, tedy dvě ovládání pro jeden stav.
  - **Ověřeno:** build bez `AVLN2000` (nové bindingy `OfflineBaseMapSelected` /
    `OnlineBaseMapSelected` se přeložily), testy 1046/1046, a **autor panel proklikal** — nové
    uspořádání i načtení mapy vypadá OK. **Na zařízení to neběželo.**
  - **Část se ověřila strojově** headless testem přes `Avalonia.Headless.NUnit` (jednorázově,
    mimo repozitář): že se šířka bere z `roadwidth=`, že v nabídce podkladu není „Bez podkladu",
    že se podmíněné sekce řídí volbou v combu a že náhled jde načíst i smazat. Bez toho by to
    všechno musel proklikat člověk — viz „Avalonia umí headless testy" níž.
- **Konfigurace: *Uložit a restartovat* je funkční** (ověřil autor, na Windows). Byla to poslední neověřená
  položka panelu z 31. 8., takže **panel Konfigurace je proklikaný celý**.
  - **Na zařízení to pořád neběželo** a zrovna u restartu na tom záleží: **systemd jednotka
    aplikace neexistuje**, takže větev „pod systemd jen skonči" nemá na Pi jak nastat a chování
    tam může být jiné než na Windows. Zůstává otevřené.
- **Odchylka od plánu:** práh `perfwarn` **nečte `PerfCollector` sám** přes `ParamStore`, jak plán
  navrhoval, ale předává se mu konstruktorem z `ARBotRuntime`. Plánovaná varianta by nechala
  `ParamRegistryGuardTests` trvale červený (strážce skenuje jen `Src/ARBot`) a porušila konvenci,
  že `ARBot.Common` na konfiguraci nesahá.
- **Avalonia umí headless testy a na našem kódu to funguje — zatím jen ověřeno, nic zavedeno.**
  Otázka autora zněla, jestli by to zmenšilo nutnost jeho účasti při testování UI. Ověřeno spikem
  mimo repozitář (`Avalonia.Headless.NUnit` **12.0.3**, přesně na naši Avalonii 12.0.3):
  - **Vykreslí se skutečný vizuální strom.** Panel *Výkon* nakrmený `PerfMsg` vydal
    `NESTÍHÁ | Obsazenost periody | 32 % (max 92 %) | …` — tedy přesně to, co jinak ověřuje člověk.
  - **`DataGrid` se plně materializuje** (řádky, hlavičky, `StringFormat`) a **je dosažitelná
    i RECYKLACE kontejnerů**: 53 řádků *Konfigurace* v nízkém okně → materializovaných 5–7, po
    `ScrollIntoView` **5 kontejnerů znovupoužitých**. To je mechanismus vady z 31. 8. (skrytý
    ComboBox v recyklovaném řádku přepisoval `Value`) — takový test by ji chytil a hlídal.
  - **Cena:** `Avalonia.Headless.NUnit` chce **NUnit ≥ 4.5.1**, projekt pinuje 4.3.2; a je potřeba
    nový projekt s referencí na `ARBot`.
  - ⚠️ **Past, na kterou jsem sám narazil:** první pokus o scroll (`ScrollViewer.Offset`) **neudělal
    nic** a test přesto prošel, protože porovnával seznamy různé délky. Hlavní riziko celého směru
    jsou **UI testy, které projdou naprázdno**. Léčba: asertovat i předpoklad („recyklovaných > 0").
    Kdyby se to zavádělo, patří to jako pravidlo do [Views/README.md](../Src/ARBot/Views/README.md).
  - **Neumí:** skutečné pixely, chování okenního správce, HW. World pohled s Mapsui se ale headless
    postavil, což předem jisté nebylo.
- **Upřesnění stavu ověření na Pi (od autora).** Při rekapitulaci otevřených úkolů jsem dva
  z nich uvedl jako otevřené neprávem — **oba už byly zavřené a jen o tom nebyla zmínka tam, kde
  jsem četl**:
  - **Oprava `TimeBase` (100× rychlý čas) je ověřená v běžící aplikaci na Pi a funguje.**
  - **`T265` už v chybě není** (naběhla 31. 8.). Otevřený je místo toho jiný jev: **pravá D435 se
    po ~4600 s odmlčí** (`USBDEVFS_CLEAR_HALT`, sedí na dřív zapsaný řetěz dvou USB hubů).
  - **Kde jsem se spletl:** obojí stálo v záznamu **31. 8.**, jenže uprostřed — a **pozdější
    odrážky téhož dne to zavíraly**. Přečetl jsem odrážku „Rozpracováno / další krok" jako
    aktuální stav, ačkoli byla vyřešená o pár odstavců níž ve stejném dni. (Napoprvé jsem ji
    dokonce datoval do 28. 8.; celý blok je jeden den, řádky 95–385.)
  - **Poučení pro příště:** „Rozpracováno / další krok" **není** seznam otevřených úkolů — je to
    stav k okamžiku zápisu, a přebít ho může i **odrážka o kus níž v témže dni**. Rekapitulace
    otevřených věcí se musí číst **celá a odshora dolů**, ne grepem na „další krok". Do obou
    dotčených míst je proto dopsáno, čím se to uzavřelo.
- **Odkazy:** `Src/ARBot.Common/Diagnostics/*`, `Logs/PerfMsg.cs`, `Runtime/Scheduler.cs`,
  `Communication/MessageTarget.cs`, `Configuration/ParamRegistry.cs` (`perf`, `perfwarn`),
  `Src/ARBot/Robot/ARBotRuntime.cs`, `Src/ARBot/ViewModels/PerformanceDocument.cs`,
  `Src/ARBot/Views/PerformanceDocumentView.axaml`.

## 2026-08-31

- **Konfigurace aplikace: registr parametrů, profily ze souboru a panel.** Dosud se aplikace
  konfigurovala **výhradně z příkazové řádky** a klíč nikde neexistoval jako věc — byl to string
  literál na místě čtení, takže nešlo vypsat, co lze nastavit, a překlep tiše propadl na výchozí
  hodnotu. Nové `ARBot.Common/Configuration`: `ParamDef` + `ParamRegistry` (51 klíčů s typem,
  popisem a kategorií), `ParamFile` (profil `klíč=hodnota`), `ParamStore` (precedence
  **default → profil → příkazová řádka**, evidence **původu** hodnoty). Spec:
  [configuration.md](configuration.md), postup: [plan-configuration.md](plan-configuration.md).
  - **Zadání upřesnil autor:** ladění za běhu ani kalibrace (`Profile`) **nejsou cílem** — bolelo
    „nechci psát dlouhou příkazovou řádku přes SSH" a „nevím, jaké parametry existují". Tím odpadla
    nejdražší část (živé přepínání) i past s odvozenými statickými poli v `Profile`.
  - **`Program.GetParam*` si nechalo signaturu** a jen uvnitř přestalo sahat na
    `Environment.GetCommandLineArgs()`. Důsledek: **žádné z ~50 míst čtení se neměnilo** — migrace
    je tím levná a nemá kde se tiše rozejít.
  - **Tvrdé chyby místo tichého defaultu.** Neznámý klíč nebo neplatná hodnota v profilu zastaví
    aplikaci **před startem GUI** (`Environment.Exit(2)`); na příkazové řádce je neznámý klíč jen
    varování, protože mezi `args` jsou i cizí argumenty Avalonie. Ověřeno za běhu.
  - **Strážný test** skenuje `Src/ARBot` a porovnává klíče se seznamem **obousměrně**. Musel umět
    **šest vzorů, ne čtyři**: `ARBotRuntime` má vlastní `ReadDouble`/`TryReadMeters`, které
    `GetParam` volají s **proměnnou**. Třetí test hlídá, aby se ta nepřímost nerozšířila jinam.
    Prošel napoprvé — registr byl úplný.
  - **Tři výchozí hodnoty se daly snadno uhodnout špatně**, protože nejsou u volání, ale
    v konfiguračních třídách: `freerunlook` je **3,0** (ne 2), `depotfix` **5,0** (ne 10) a
    `depthnoise` **0,003** — ne nula, jak název svádí. Kontrola shody defaultu (`CheckDefault`)
    je proto v Debug buildu **výjimka**; zároveň musí přeskakovat volání, která default nepředávají
    vůbec (`GetParam("mission")`), jinak by aplikace v Debug vůbec nenastartovala.
  - **Sloupce `DataGrid`u dostaly `x:DataType`** — bez něj se binding resolvuje až za běhu a překlep
    ve jménu by byl **tichý**, protože hlášky oblasti `Binding` jsou ve `FilteredTraceLogSink`
    odfiltrované. Ověřeno schválným překlepem: build padne na `AVLN2000`.
  - **Nález mimo zadání:** `ARBotHW.cs` slibovala v komentáři parametr `hw=real`, který v kódu
    **nikdy neexistoval** (režim určuje `virtualhw=`) — opraveno. A **systemd jednotka aplikace
    neexistuje** (`setup-orangepi.sh` řeší jen síť), takže větev „pod systemd jen skonči" v tlačítku
    *Uložit a restartovat* zatím nikdy nenastane; je to obrana do budoucna.
  - **Vedlejší oprava:** nový namespace `ARBot.Common.Tests.Configuration` zastínil zkratku
    `Configuration.Profile` v `SyntheticSceneTraversabilityTests` — tam se plně kvalifikovalo.
  - **Validace výčtů a složených hodnot** (návrh autora: „lambda `Parse` na `ParamDef`, vracející
    kromě hodnoty i případnou chybu"). Vzniklo z toho, že profil uložený z panelu obsahoval
    `start=asd` — typ `String` přijme cokoliv, takže nesmysl prošel až do runtimu, kde se zahodil
    s hláškou. `ParamDef` teď umí **`AllowedValues`** (výčet: `mission`, `mapcorrgate`,
    `camerapose` — nese i informaci pro UI, panel z něj může udělat rozbalovací seznam)
    a **`Parse`** vracející důvod odmítnutí.
    - **Podmínka, bez které by to nic neřešilo:** lambda musí volat **týž kód, jaký použije
      runtime**, jinak by jen přesunula dvojí definici formátu jinam. Proto vzniklo
      `ARBot.Common/Configuration/ParamParsers.cs` a `ARBotRuntime.TryParsePair` i rozbor `start=`
      na něj **delegují**. Regex (původní úvaha) by tuhle vlastnost mít nemohl a navíc by neuměl
      meze — `wheelslip` chce dvě **kladná** čísla.
    - **Změna chování:** hodnota, kterou runtime dosud jen zahodil s hláškou (`wheelslip=0,1`),
      teď zastaví start. Záměr — tiše ignorovaná hodnota je tatáž past jako překlep v klíči.
      Ověřeno na běhu: tři vady naráz, každá s tím, co se čekalo. Platné složené hodnoty
      (`goal=`, `poseerror=`, `imubias=`, `wheelslip=1.0,0.98`) prošly bez regrese.
    - **Rozbalovací seznamy v panelu** (dokončeno tentýž den): sloupec *Hodnota* je
      `DataGridTemplateColumn`, který u parametru s výčtem ukáže `ComboBox` a jinak `TextBox`
      (přepíná se viditelnost dvou prvků, ne dva sloupce — jinak by tabulka měla dva sloupce
      „Hodnota", z nichž je vždy jeden prázdný).
      - **Podmínkou byla kanonizace** (`ParamDef.Canonical`), a našla se právě až tady: validace
        výčtu je case-insensitive, takže `mission=NONE` z profilu projde, ale seznam porovnává
        **přesně** — nevybral by nic, ukázal prázdno a při uložení by se hodnota **ztratila**.
        Ověřeno za běhu profilem s `mission=FREERUN` a `camerapose=TRUTH`.
    - **Směr, který tím vznikl** (autorův): až se bude `Program.GetParam*` upravovat, jde ho
      opustit a číst přes `ParamStore` — parsování, validace i prezentace by pak byly na jednom
      místě pro celou aplikaci.
  - **Chyby ve vstupních polích jako STANDARD APLIKACE** (zadal autor): vadné pole má **červený
    rámeček** a důvod řekne **bublina** u něj; sloupec „Chyba" z tabulky zrušen (bral místo
    a odsouval hlášku daleko od pole, kterého se týkala). Vzhled drží nový
    `Styles/Validation.axaml` zapojený v `App.axaml`; ViewModel jen hlásí chyby přes
    **`INotifyDataErrorInfo`** — Avalonia zbytek udělá sama. Konvence zapsána do
    [Views/README.md](../Src/ARBot/Views/README.md).
    - `INotifyDataErrorInfo`, ne `IDataErrorInfo` (autorův námět): ten druhý neumí oznámit změnu
      chyby, takže by rámeček zůstal viset i po opravě hodnoty.
    - Tři věci se musely ověřit ve zdroji, ne odhadnout: pseudotřída **`:error` existuje**
      a nastavuje se **na pole**, ne na `DataValidationErrors` (dokumentace tvrdila opak);
      `DataValidationErrors.Errors` je `IEnumerable`, takže `[0]` v XAML **neprojde překladem**
      (odtud `ValidationErrorsConverter`); a **prázdná `ErrorTemplate` na poli nestačí** k potlačení
      textu pod polem — nastavuje se na pole, ale vnitřní `InlineDataValidationContentControl` si ji
      odtud nevezme, takže se přepisuje celá `ControlTemplate` (zbude jen `PART_ContentPresenter`).
      Nahlásil autor snímkem, když text pod polem zůstal.
    - Bublina vyskočí i při **zaostření** pole, ne jen při najetí myší (na žádost autora). Stálo to
      dvě mylné hypotézy a rozhodl až diagnostický výpis:
      - **Ne setterem ve stylu** (`:error:focus` → `ToolTip.IsOpen`): služba bublin nastavuje
        `IsOpen` jako **lokální hodnotu** (při odjetí myši zapíše `false`) a ta má vyšší prioritu
        než setter ze stylu. Proto `Views/ValidationToolTip.cs`, které `IsOpen` nastavuje také
        lokálně.
      - **Doladění vzhledu podle autora:** chyba mění jen **barvu** rámečku, ne jeho tloušťku —
        `BorderThickness="2"` zvyšovalo pole o 2 px a řádky tabulky při psaní **poskakovaly**.
        A `ToolTip.VerticalOffset` (výchozí **20**) se dal na nulu, aby bublina seděla horní hranou
        na spodku pole místo aby překrývala další řádek.
      - **Podmínka zobrazení je jeden výraz nad stavem, ne řetěz událostí** (na námět autora):
        `HasErrors && (IsFocused || IsPointerOver)`. První verze dělala `GotFocus → ukaž` /
        `LostFocus → schovej` **vedle** vestavěné služby bublin, která totéž dělala pro myš, a ty
        dva mechanismy si stav přepisovaly — odjetí myši zavřelo bublinu i u zaostřeného pole.
        Vestavěná služba je proto na těch polích vypnutá (`ToolTip.ServiceEnabled`).
      - ⚠️ **Skutečná příčina byla `ToolTip.Placement`.** Výchozí hodnota je `PlacementMode.Pointer`
        — bublina se otevírá **u kurzoru myši**, ne u prvku. Při hoveru to sedí, při zaostření se
        otevřela tam, kde zrovna byla myš (jinde v tabulce nebo mimo okno), takže to vypadalo, že
        se neotevřela vůbec. Diagnostika přitom hlásila `IsFocused=True HasErrors=True Tip=je ->
        IsOpen:=True` — celý řetěz fungoval. Léčba: `BottomEdgeAlignedLeft`, tedy pod polem;
        stejně u hoveru i u focusu.
  - **Tlačítka na standardní *Uložit* / *Uložit jako…*** (na žádost autora). *Uložit* zapíše do
    známé cesty bez ptaní a zeptá se jen tehdy, když žádná není; *Uložit jako…* se ptá vždy.
    Zavření dialogu ukládání **zruší** — nespadne na náhradní cestu, jinak by „Zrušit" tiše někam
    zapsalo. Pole s cestou zůstalo: je to informace, kam *Uložit* půjde, a zároveň jediný způsob,
    jak profil určit v prostředí bez správce souborů.
  - **Načtení profilu z panelu** (na žádost autora). Dialogem vybraný `.cfg` naplní tabulku; nic
    nespouští. Dvě rozhodnutí, která nejsou samozřejmá: co v profilu **není**, se vrací na výchozí
    (jinak by tabulka ukazovala směs neodpovídající žádné skutečné konfiguraci), a *Původ* se
    přepíše na **„profil (načteno)"** — běžící aplikace jede pořád se starou konfigurací, takže
    „profil" by tiše lhal.
    - Při tom se vytáhla **validace profilu do `ParamRegistry.Validate()`** — panel si ji nejdřív
      zduplikoval, což je past: kdyby se pravidla rozešla, panel by načetl profil, který start
      odmítne. Vedlejší zisk: profil teď hlásí **všechny vady naráz**, ne první
      (`neznamy parametr 'mapcor'; 'mapcorr=ano' neni platna hodnota typu Bool`), takže se
      neopravuje po jedné se startem mezi tím.
  - **Bublina s popisem na řádku tabulky** (na žádost autora: sloupec *Popis* je úzký a delší popis
    v něm není vidět celý). Je na **celém řádku**, ne jen nad tím sloupcem — popis je potřeba
    zrovna při psaní do sloupce *Hodnota*. Vedle popisu nese i **typ**, který v tabulce vlastní
    sloupec nemá. Binding je opět staticky kontrolovaný (`x:DataType` na `Style`) a ověřený
    schválným překlepem; při té příležitosti nahrazen zastaralý `TextBox.Watermark`
    za `PlaceholderText`.
- **Stav:** 1015 testů zelených (bylo 941, přibylo 74), build `ARBot` i `ARBot.Common` pod `x64` bez
  chyb. Aplikace ověřena bezobslužným self-testem s profilem.
- **Panel autor proklikal** týž den: tabulka, rozbalovací seznamy u výčtů, editace hodnot,
  *Načíst profil…* i *Uložit* — vzniklý profil má komentáře s popisy, nadpisy kategorií a jen
  hodnoty odlišné od výchozích.
  - ⚠️ **Nalezena vada, která ZTRÁCELA DATA** (nahlásil autor snímkem: `virtualhw` měl prázdnou
    hodnotu, přestože *Původ* hlásil „prikazova radka" a aplikace s virtuálním HW běžela).
    Buňka *Hodnota* měla **dva prvky nad sebou** (`ComboBox` + `TextBox`) přepínané `IsVisible`,
    oba obousměrně navázané na tutéž `Value`. Když `DataGrid` při **virtualizaci** recykloval
    kontejner z řádku *s* výčtem na řádek *bez* něj, dostal skrytý `ComboBox` prázdný
    `ItemsSource`, svou hodnotu v něm nenašel, nastavil `SelectedItem = null` — a binding to
    **zapsal zpátky do `Value`**. Uložený profil pak tu hodnotu už neobsahoval.
    - **Léčba:** dva typy řádků (`ChoiceParamRow` / `TextParamRow`) a šablona vybíraná Avalonií
      podle typu, takže v buňce je vždy **právě jeden** prvek a `ComboBox` nikdy nedostane
      prázdný seznam.
    - **Reprodukci našel autor:** *nemaximalizované* okno + scroll na dotčený řádek; v
      maximalizovaném se recyklace nekoná a vada se neprojeví. Bez toho pozorování by se hledala
      dlouho — dvě předchozí hypotézy (editační režim bez šablony; poškozená data ve `ParamStore`)
      **snímky i testem vyvrátil**. Rozhodl až diagnostický výpis v setteru `Value`, který ukázal
      `:= '<null>'` až po scrollu.
    - **Ověřit proklikem** — automatický test na to není (UI chování při virtualizaci).
- **Autor vše proklikal a potvrdil** („super vše funguje k mé spokojenosti") — včetně opravy ztráty
  hodnoty při scrollu a nového hlášení chyb ve vstupních polích.
- **Rozpracováno / další krok:** neověřené zůstává jediné ***Uložit a restartovat*** (jen build se
  statickou kontrolou bindingů). Nic z toho neběželo **na zařízení**. *(Tlačítko ověřil autor
  1. 9. 2026 — funguje. Na zařízení to pořád neběželo, viz záznam 1. 9.)*

- **Sériové porty periferií na Orange Pi — změřeno na zařízení.** Do dneška byl v `ARBotHW.Init`
  pro ARM64 jen odhad `PortAHRS = "/dev/ttyS0"` a **motor s GPS neměly port vůbec** (`null`), takže
  by je `SetRealHW` na Pi nezaložil. Nový skript
  [`OrangePi5Ultra/find-serial-ports.sh`](../OrangePi5Ultra/find-serial-ports.sh) je najde pasivně
  (inventura `by-id`/`lsusb`/živých `ttyS*` + posluch bez zápisu do portů) a vypíše hotové
  `Uart*=` parametry. Výsledek a souvislosti: [hardware.md](hardware.md).
  - **Všechny tři visí na USB, žádný onboard UART se nepoužívá:** VN100 přes převodník CP2102
    (`ttyUSB0`, skutečný UART 115200), Roboteq a u-blox mají vlastní USB CDC (`ttyACM0`/`ttyACM1`).
    **`/dev/ttyS0` na RK3588 vůbec neexistuje** — jediný živý `ttyS*` je `ttyS7` a drží si ho
    bluetooth. Odhad byl tedy nejen neověřený, ale rovnou špatný.
  - **Do kódu se zapsala jména z `/dev/serial/by-id`, ne `ttyACM0`.** Čísla uzlů se přidělují
    podle pořadí enumerace USB, takže prohození GPS a motoru je reálné — a bylo by **tiché**,
    protože oba jsou `ttyACM*` a oba se otevřou.
  - **Motor po startu pasivně mlčí** (0 B na všech rychlostech) — Roboteq začne posílat telemetrii
    `DI= / C= / V= / A=` teprve po prvním přijatém bajtu. Není to závada a reálný driver to
    nepozná, protože `SDC2160Ex` hned v konstruktoru posílá `^ECHOF 1`. Ověřeno dotazem `?FID`
    (`Roboteq v1.7 SDC2XXX 10/13/2016`, baterie 12,0 V).
  - **VN100 potvrzen dekódováním, ne jen přítomností dat:** 177 z 199 rozestupů mezi synchronizačním
    `0xFA` je přesně **80 B**, což na bajt sedí na konfiguraci driveru (mag+accel+gyro 36 B +
    ypr+yprU+yprRate 36 B + 8 B hlavička a CRC), při ~100 Hz tedy 8000 B/s — naměřeno 7988 B/s.
  - **Dvě chyby v prvním běhu skriptu, obě opravené a okomentované:** (a) `stty ... speed 115200`
    je **dotaz**, ne nastavení, takže celý příkaz padal na „invalid argument" a *všechny* porty se
    tvářily jako mrtvé — baud se zadává holým číslem; (b) detekce VN100 podle **četnosti** `0xFA`
    zamítala i platný stream (práh „aspoň 1 z 60" proti skutečnému rozestupu 80). Teď se hledá
    **periodicita**, ne četnost — četnost je nepoužitelná z obou stran, protože v náhodném šumu
    je `0xFA` jeden z 256 a v platném streamu se navíc vyskytuje uvnitř floatů.
  - **Ověřeno:** build x64 i OrangePI zelený, testy 1026/1026. **Na zařízení** je ověřená detekce
    portů a navíc to, že je `System.IO.Ports` přes `by-id` cestu **skutečně otevře a čte** (stejná
    cesta jako v `Uart`: 8060 B/s z IMU, 12,4 kB/s z GPS, telemetrie z motoru) — to byla reálná
    past, protože `SerialStream` na Unixu jméno portu validuje. Neověřené zůstává, že s nimi
    **nastartuje celá aplikace** a senzory pojedou v běhu; app se schválně nespouštěla, aby
    nemohla dát povel motorům.

- **Aplikace poprvé běžela na Orange Pi — a rovnou vydala vážnou vadu: čas šel 100× rychleji.**
  Po nasazení hlásily všechny tři UART senzory OK (VN100, SDC2160Ex, uBloxGps), takže porty výše
  sedí; kamery `Left`/`Right` taky OK, `T265` CHYBA. Autor si všiml, že levá kamera hlásí **0,3 Hz,
  ale čísla snímků přibývají desítkami za sekundu**.
  - **Příčina není v kameře:** `TimeBase.Now` sčítalo `Stopwatch.ElapsedTicks` (surové tiky
    v jednotkách `Stopwatch.Frequency`) s tiky `DateTime` (100 ns). Na Windows je QPC shodou
    okolností 10 MHz, takže se to nikdy neprojevilo; na Linux/ARM64 je Frequency **1 GHz**.
    Změřeno na zařízení: stará varianta postupuje **100,0×**, opravená **1,0×**, a „kamera 30 Hz
    by se hlásila jako 0,30 Hz". Rozbor a důsledky: [decisions.md](decisions.md).
  - **Druhá stopa vedla ke stejnému místu:** overlay ukazoval čas snímku **07:12** proti systémovým
    22:46 — po ~5 minutách běhu byla razítka o ~8 hodin napřed. Sedí to na 100× i časově.
  - **Opraveno** v `TimeBase` (`sw.Elapsed.Ticks`) a stejná záměna i v `Performance.ToString()`
    (převod přes `Stopwatch.Frequency` místo `new TimeSpan(surové_tiky)`).
  - **Dosah:** z `TimeBase` se razítkuje na 45 místech včetně všech senzorů, takže hodiny byly
    aspoň konzistentní — ale `dt` mezi měřeními bylo 100× větší, což rozbíjí predikci EKF,
    integraci rychlosti i regulaci. **Záznamy pořízené na Pi před opravou nejsou použitelné
    jako měření.**
  - **Ověřeno:** build x64 i OrangePI zelený, testy **1028/1028** (dva nové v
    `TimeBaseTests.cs`). Oprava je proměřená na zařízení jako izolovaný kód; **v běžící aplikaci
    na Pi ověřená není** — chce to nasadit znovu a podívat se, jestli kamera hlásí ~30 Hz.
    - ✅ **Doplněno 1. 9. 2026: ověřeno, běží.** Oprava času je potvrzená **v běžící aplikaci
      na Pi** (autor). Tahle věta zachycuje stav uprostřed dne a **nesmí se číst jako otevřený
      úkol** — přečetl jsem ji tak 1. 9. a odvodil z ní neexistující vadu.
  - **Rozpracováno / další krok:** znovu nasadit na Pi a ověřit frekvence a časy v běhu; zvlášť
    zůstává **`T265` v chybě**. *(Obojí vyřešeno ještě **týž den**, viz odrážky níž: aplikace na Pi
    běžela s reálnými drivery — `uBloxGps` 9,99 Hz, IMU 8022 B/s, motor 386 řádků/s — a `T265`
    naběhla. Otevřená je místo toho pravá D435, která se po ~4600 s odmlčí.)*
    Nedořešená je i souvislost s poolem snímků: `CaptureFramePool`
    recykluje 3 sloty bez evidence vlastnictví, takže UI drží referenci na objekt, který jí
    vlákno kamery přepisuje — po opravě času je potřeba zkontrolovat, jestli se čísla v overlayi
    ještě rozcházejí.

- **Tři pozorování autora z běhu na Pi — dvě vady, jedno normální chování.**
  - **Motor blikal napětím mezi 12 V a 0 V.** Dvě příčiny nad sebou. (a) `SDC2160Ex.GetMeasurement`
    má na sesbírání čtveřice řádků rozpočet **500 ms měřený přes `TimeBase`** — se stonásobně
    rychlým časem to bylo **5 ms reálných**, takže skoro každý cyklus skončil jako `fail`. Řeší to
    oprava `TimeBase` výše. (b) **Nezávisle na tom to špatně zobrazoval panel:** chybový rámec má
    podle kontraktu `IMotorState.HasMeasurement` platný **jen `IsEmergencyStop`**, všechno ostatní
    jsou nuly, které nikdo neměřil — `MotorControlDocument` je ale vypisoval jako hodnoty. Teď
    poslední naměřené hodnoty zůstávají a chybějící měření se přizná v řádku „Snímek". Bez (b)
    by 0 V problikávalo dál při každém vypadlém řádku.
  - **Řádek „Snímek" (číslo, Hz, čas) motoru opravdu chyběl** — `MotorControlDocument` tu vlastnost
    vůbec neměl. Doplněn jednotně s kamerou, IMU a GPS; údaje drží `SensorStateBase`, ne rozhraní
    `IMotorState`, takže se na něj přetypovává. **GPS ho naopak má** (`GpsDocumentView.axaml`,
    řádek „Snímek") — jen není ve spodním pruhu jako u kamery, ale jako další řádek tabulky.
  - **GPS ~1 Hz není závada:** `uBloxGps` rychlost přijímače **vůbec nenastavuje**, takže jede
    podle svého flashe a u-blox má ve výchozím stavu 1 Hz. Kdyby bylo potřeba víc, musí se poslat
    `CFG-RATE` (nebo přenastavit přijímač zvlášť) — dnes to kód neumí.
  - **Ověřeno:** build x64 i OrangePI zelený, testy 1028/1028; binding nového řádku ověřen
    schválným překlepem (build padne na `AVLN2000`). **Na zařízení neověřeno** — chce to nasadit
    a podívat se, jestli napětí drží a řádek se plní.

- **Panely senzorů: slepené údaje rozpadnuty do vlastních buněk + sdílený control „Snímek".**
  Autor hlásil, že údaje na obrazovce **poskakují a špatně se čtou**, protože jich je víc
  v jednom `TextBlock`u. Příčina není font — je neproporcionální; mění se **počet znaků**
  (číslo snímku přeteče o řád, frekvence z „0.8" na „30.0"), takže se posune všechno za tím
  údajem. Léčba: každá hodnota má vlastní buňku **pevné šířky** se zarovnáním doprava.
  - Rozpadnuto: `IMUDocument` (vektory X/Y/Z a kvaternion byly po třech i čtyřech chlpech
    v jednom bloku, teď mají sloupce se záhlavím), `GpsDocument` (lat+lon, kvalita+fix,
    kurz+zdroj, m/s+km/h), `CameraDocument` (rozlišení+režim v overlayi).
  - **Řádek „Snímek" je nově sdílený control** `SensorFrameInfoControl` (na návrh autora) —
    kreslí číslo, frekvenci a čas na **pevné souřadnice**, takže se sloupce nemohou posunout
    z principu, a je na jednom místě místo čtyřikrát opsaného gridu. ViewModel předává
    **syrové** hodnoty (`FrameNum`/`FramePeriod`/`FrameTime`) a Hz i formátování si dělá
    control. Používají ho všechny čtyři dokumenty senzorů; `Label=""` skryje popisek pro
    overlay v kameře, `Note` nese „bez měření" u motoru. Konvence zapsána do
    [Views/README.md](../Src/ARBot/Views/README.md).
  - **Ověřeno:** build x64 i OrangePI zelený, testy 1028/1028, bindingy jsou staticky
    kontrolované (`x:DataType`). **Vzhled na zařízení neproklikán.**
  - **Oprava po zpětné vazbě z běhu (GPS panel poskakoval dál):** pevné šířky samy nestačily,
    layout jsem si rozbil dvěma způsoby. (a) `SensorFrameInfoControl` seděl **uvnitř** tabulky
    přes `Grid.ColumnSpan="4"`, takže se jeho šířka rozpouštěla do `Auto` sloupců a při každé
    změně textu vpravo se dorovnávala v **prvním** sloupci — tom s popisky — a posunula celý
    sloupec hodnot. Control teď stojí mimo tabulku, ve `StackPanel`u (v `MotorControlDocument`
    totéž preventivně). (b) Sloupce s jednotkou a doplňkem byly `Auto` a obsahují proměnlivý
    text (`(4.4 km/h)` → `(12.3 km/h)`, název kvality fixu) — dostaly pevnou šířku. `Auto`
    zůstalo jen u popisků, které se nemění. Obě pasti zapsány do
    [Views/README.md](../Src/ARBot/Views/README.md). **Opět neproklikáno na zařízení.**
  - **Můj `TimeBase` test byl náhodně červený** (jednou z pěti běhů celé sady) — startoval
    `Stopwatch` zvlášť od prvního čtení `TimeBase.Now`, takže pauza plánovače mezi nimi se
    započítala jen jedněm hodinám. Teď se obojí čte těsně za sebou, měří se pětkrát a bere se
    medián; 3× celá sada po sobě zelená (1028/1028).
- **GPS ztrácela 92 % měření — nalezeno, změřeno a opraveno.** Autor hlásil většinou 0,8 Hz
  a občasný skok na 3,2 Hz se skokem v čísle snímku. Autor aplikaci vypnul, takže šlo změřit
  přijímač i driver proti sobě na volném portu. Rozbor: [decisions.md](decisions.md).
  - **Přijímač jede na 10 Hz, ne na 1 Hz:** NAV-PVT **9,90 Hz** (rozestupy medián 100 ms,
    min 92, max 107) plus **199 NMEA vět/s** (13,1 kB/s), z toho ~170/s jsou GSV/GSA
    o viditelných družicích, které driver vůbec nepoužívá. Předchozí odhad „1 Hz je u-blox
    default" byl **mimo** — bylo to hádání z počtu `b5 62` v odposlechu, ne měření.
  - **Příčina:** `Uart.Read(int)` sahal na port po **jednom bajtu** a při prázdném portu spal
    10 ms — takže se za jedno probuzení zpracoval jeden bajt. UBX parser přitom čte po bajtech
    i všechny ty nepoužité NMEA věty.
  - **Změřeno vedle sebe na zařízení:** staré čtení **0,88 NAV-PVT/s**, s bufferem **10,09/s**.
    To „0,88" sedí na autorem pozorovaných 0,8 Hz na desetinu. Občasný skok na 3,2 Hz byl týž
    jev z druhé strany — parser se občas trefil do naplněného bufferu a dodal dvě měření hned
    za sebou.
  - **Oprava:** `Read(int)` si při probuzení vezme všechno, co v portu je, do vnitřního
    bufferu (8 kB); smyčka i spánek zůstaly. **Skutečný driver `uBloxGps` po opravě dodává
    9,99 Hz** (ověřeno na zařízení reálnými DLL, ne replikou).
  - **Past, která se tím zavedla a je ošetřená:** co leží ve vnitřním bufferu, už není v portu.
    `Read(buf,off,len)`, `ReadLine()` i `ReadAll()` proto nejdřív vybírají jeho obsah — jinak
    by `ReadLine()` přečetl řádek bez začátku. Dnes styly nikdo nemíchá (u-blox `Read(int)`,
    VN100 `Read(buf,off,len)`, motor `ReadLine()`), ale tiše se to rozejít nesmí.
  - **Ověřeno na zařízení, že se zbylé dvě cesty nerozbily:** IMU 8022 B/s s rozestupem `0xFA`
    po 80 B, motor 386 řádků/s včetně `DI=`. **Unit test není** — `Uart` je natvrdo nad
    `SerialPort`; testovatelné by to bylo až po zavedení švu.
  - **Nabízí se navíc, neuděláno:** vypnout v přijímači NMEA (ušetřilo by 87 % dat). Je to ale
    konfigurace cizího zařízení v jeho flash, kdežto vada byla v našem čtení.
- **Kamery:** T265 naběhla a pravá D435 se odmlčela. V `dmesg` je vidět, že `usb 2-1.4`
  (pravá) po t≈4608 s přestala hlásit cokoli, zatímco `2-1.2` (levá) jede dál; **odpojená
  není**, obě ale opakovaně dostávají `USBDEVFS_CLEAR_HALT` (zaseknutý stream endpoint).
  Sedí to na dřív zapsanou příčinu „řetěz dvou USB hubů" ([decisions.md](decisions.md),
  29. 8.) — jen teď přibyla zátěž od T265. Neřešeno.

## 2026-08-30

- **Sdílené připojení už nebere notebooku internet.** Nález autora: po zapojení robota kabelem
  přišel počítač o internet. Příčina: `ipv4.method=shared` posílá v DHCP i volby 3 (router)
  a 6 (DNS), takže notebook dostal **druhou výchozí trasu** přes robota — a Windows si ji vybraly,
  protože drátový adaptér má nižší metriku (WiFi měla 50). Provoz pak skončil na robotu, který
  v režimu `eth-direct` žádný uplink nemá. Ta brána tam přitom nemá co dělat **nikdy**:
  `eth-direct` se aktivuje právě tehdy, když v síti není DHCP.
  - Léčba: `/etc/NetworkManager/dnsmasq-shared.d/no-default-route.conf` s `dhcp-option=3`
    a `dhcp-option=6` (prázdná hodnota = neposílat). NM ten adresář předává sdílenému `dnsmasq`
    jako `--conf-dir` (ověřeno v binárce), `dnsmasq --test` konfiguraci bere.
    Zapsáno i do `setup-orangepi.sh`.
  - AP `arbot` se to **netýká** — má vlastní `dnsmasq`, a tam brána smysl dává (mobil jde přes
    robota na internet, když má robot uplink kabelem).
  - **Neověřeno:** vlastní účinek. Robot byl v tu chvíli v `eth-dhcp` (zapojený do routeru),
    takže se to projeví až při dalším přepojení kabelu do notebooku.

- **`RizeniDiffPodvozku.mbs` nahrán do motorové jednotky** — tím padá první půlka staršího úkolu
  („nahrát a ověřit na zařízení", viz 26. 8.). Skript dostal na začátku `print("Version 2.0\r")`
  jako značku, podle které jde poznat, co v jednotce běží. Ověřeno, že hostiteli nevadí:
  zapojený `SDC2160Ex` se resynchronizuje na `DI=`, starší `SDC2160` navíc dělá `ReadAll()`.
  **Zbývá ověřit chování na robotu** — hlavně nouzové zastavení z 11. 8. (rotace se nuluje až při
  `curSpeed = 0`, watchdog odlišen od e-stopu). Změna `.mbs` zatím není commitnutá.

- **RealSense: vyřešeno — v cestě D435 nesmí být řetěz dvou hubů.** Příznaky (T265 se nezobrazí vůbec,
  D435 hlásí „no frames received") vypadaly na softwarovou vadu, ale hardware byl v pořádku.
  Obě D435 visely za řetězem **dvou** USB3 hubů; `rs-enumerate-devices` se zaseklo
  (`futex_wait_queue`) dřív, než se dostalo na T265, v logu `failed to claim usb interface,
  RS2_USB_STATUS_NO_DEVICE/IO` → `acquire_power failed` a v `dmesg` opakované odpojení obou
  kamer i reset hubu — **bez jediné chyby kernelu**.
  - **Změřeno** (`rs-bench`, 5 běhů, počítá se výpis všech 3 kamer + návratový kód):
    obě za řetězem dvou hubů **0/5**, jedna přímo a druhá za řetězem **0/5**, obě přímo
    na kořenových portech **10/10**, a nakonec **obě za jedním napájeným hubem 10/10**.
    V obou funkčních zapojeních nula událostí odpojení v `dmesg`. T265 zůstala na USB2.
    **Vadí tedy až dva huby za sebou, ne hub sám** — což je dobře, protože přímé zapojení
    do desky se do konstrukce robota nevešlo. Robot jede na jednom napájeném hubu.
  - **Obraz ve vieweru potvrzen autorem** po přepojení na jeden napájený hub. Souběžný stream
    tím pádem funguje; propustnost sdílené 5Gb/s linky ale **změřená není** (z příkazové řádky
    to nesestavíš — `rs-data-collect` neumí vybrat kameru podle sériového čísla a Python
    bindings jsou v buildu vypnuté). Kdyby propustnost někdy nestačila, řešením je rozdělit
    D435 na dva různé kořenové porty, ne vracet se k řetězu hubů.
  - **Klíčové vodítko:** selhávala pokaždé **jiná** D435 (`...021` / `...040`), takže to nebyl
    vadný kus, ale souboj o zdroj při současné inicializaci. A `rs-hello-realsense` přitom
    z jedné kamery **snímky dostával** — jednotlivě fungovaly celou dobu.
  - **Dvě zamítnuté hypotézy, obě moje:** *napájení* (kernel nehlásil nadproud ani chyby linku
    a smyčka běžela jen za běhu librealsense) a *`uvcvideo`* — odpojení jeho rozhraní, a i
    celého zařízení od `usb` ovladače, dalo jen **1 úspěšný běh z 5**, což byla náhoda, ne
    oprava; ohlásil jsem ji předčasně kvůli chybě v měřicím skriptu (`kod=0` četl výsledek
    `grep`, ne `rs-enumerate-devices`). `uvcvideo` je v tomhle kernelu `builtin`.
  - Diagnostický skript zůstal na desce jako `/usr/local/sbin/rs-bench`; postup i tabulka
    měření jsou v [POSTUP.md](../OrangePi5Ultra/POSTUP.md) kroku 9.

## 2026-08-29

- **Síť robota přestavěna na soutěžní provoz: vlastní AP + ethernet s pádem na přímé spojení.**
  Zadání: na soutěži není router, ale je potřeba se k robotu dostat z notebooku i z mobilu,
  a zároveň stahovat velké objemy dat (na WiFi pomalé). Přestavba měla proběhnout tak, aby
  se neztratila všechna spojení najednou.
  - **Hotovo a ověřeno rebootem:** WiFi `wlan0` je AP **`arbot`** (2,4 GHz kanál 6, WPA2-CCMP,
    robot `192.168.7.1`, NM `shared` → vlastní `dnsmasq` s rozsahem `.10–254` a MASQUERADE).
    Ethernet má dva profily podle priority: `eth-dhcp` (100) vezme adresu z místní sítě,
    a když DHCP do 20 s nepřijde, NM spadne na `eth-direct` (50) — `shared` na `192.168.66.1`,
    tedy **robot rozdává adresu notebooku**, v terénu se nic nenastavuje ručně.
    Po rebootu naskočilo obojí správně (AP aktivní v 15,9 s od startu).
  - **Postup byl vedený přes ethernet**, aby zásah do WiFi nemohl přeříznout spojení; profily
    se nemazaly, jen přečíslovaly priority, a před každým riskantním krokem běžela
    `systemd-run --on-active` pojistka na návrat ethernetu. Zálohy v `/root/net-backup/`.
  - **Rozhodnutí:** AP vylučuje klientský režim — deska umí jen jedno podle backendu NM
    (`iwd` neumí AP, `wpa_supplicant` 2.11 neumí klienta s `bcmdhd`). Obojí na desce vyzkoušeno,
    viz [decisions.md](decisions.md). Robot proto bere internet po kabelu.
  - **Past, která by se projevila až po rebootu:** systém je řízený **netplanem** a ten
    u AP profilu zahodil `ipv4.method: shared` — AP by vysílalo, ale klient by nedostal adresu.
    Doplněno ručně do `passthrough:`, ověřeno po restartu.
  - **Ověřeno dodatečně týž den: `eth-direct` funguje end-to-end** — po přepojení kabelu
    do notebooku dostal notebook `192.168.66.71` z robotího `dnsmasq`, robot je na `192.168.66.1`.
  - **AP nakonec běží na `hostapd`, ne přes NetworkManager.** Přes NM to vypadalo hotově
    (`type AP`, SSID vidět), ale klient se nepřipojil: `WLC_E_DEAUTH_IND(6) reason=17`.
    V logu se našlo přiznání samotného `wpa_supplicant` — *„nl80211 driver interface is not
    designed to be used with ap_scan=2; this can result in connection failures"*. Jeho AP režim
    je náhražka; pro nl80211 (a pro tenhle Broadcom čip i v Androidu) je určený `hostapd`.
    Po přepnutí prošel mobil handshake i DHCP **na první pokus** (`AP-STA-CONNECTED`,
    `pairwise key handshake completed (RSN)`, `DHCPACK 192.168.7.240`).
    **Slepá ulička cestou:** vypnutí PMF (`wifi-sec.pmf 1`) odstraní z logu
    `wl_cfg80211_external_auth`, ale `reason=17` zůstává — nepomůže.
    Uspořádání: `wlan0` je z NM vyjmuté (`unmanaged-devices`), `hostapd` má drop-in
    čekající na SDIO zařízení, a adresu + DHCP + NAT drží `arbot-ap-net.service`.
    Zaplatila se tím i pojistka z dopoledne — `hostapd` se instaloval, dokud byl internet.
  - **Regulační doména vyřešena mimochodem:** `hostapd` přijal `country_code=CZ`
    (`iw reg get` → `country CZ: DFS-ETSI`), takže odpadla výchozí world doména `country 00`.
  - **Dvě pasti navíc:** dnsmasq v `arbot-ap-net.service` musí mít `--except-interface=lo`,
    jinak si vezme i `127.0.0.1:53`. A **restart NetworkManageru nechá viset jeho vlastní
    `dnsmasq`**, který pak drží `192.168.66.1:53` — `eth-direct` se kvůli tomu točil ve smyčce
    (32 aktivací za minutu) a spravilo to až zabití osiřelého procesu.
  - **Test rebootem s `hostapd` prošel:** `hostapd` i `arbot-ap-net` naskočily samy
    (`enabled`/`active`), `wlan0` je `unmanaged` s `192.168.7.1`, ethernet spadl na `eth-direct`.
    **AP je k dispozici 9,8 s po startu** — to je ta cesta, na které na soutěži záleží.
  - **Ethernet trval po startu 74 s, zkráceno na 12 s.** Původní `dhcp-timeout 20` + `retries 2`
    znamenaly dva marné pokusy. Samotné zkrácení timeoutu nestačilo — profil čeká i na
    **IPv6 RA (~30 s)**, který ten IPv4 timeout přebije, takže pokus stál 32 s. Teprve
    `ipv6.method ignore` (IPv6 tu k ničemu není) srazilo pád na **12 s**. Výsledná trojice je
    `dhcp-timeout 10`, `retries 1`, `ipv6.method ignore`. **Cena:** v síti s pomalým DHCP může
    robot spadnout na `eth-direct`, i když měl dostat adresu — vrací se to `nmcli con up eth-dhcp`.
    *Pozor na měření:* první pokus vyšel „1 s", ale to byl artefakt — `eth-dhcp` byl po startu
    už zablokovaný jako selhavší, takže se vůbec nezkusil.
  - **`setup-orangepi.sh` přepsán podle nové konfigurace.** Krok 3 dělá AP na `hostapd`
    (config, `unmanaged-wlan0.conf`, drop-in čekající na SDIO, `arbot-ap-net.service`),
    krok 4 zakládá ethernetové profily s doladěnými parametry a ošetřuje **obě pasti** —
    kontrolu `ipv4.method: shared` v netplan YAMLu a zabití osiřelého `dnsmasq` po restartu NM.
    Ethernetové zařízení se detekuje (`nmcli`), ne hardcoduje. `ufw` teď pouští Sambu i z podsítí
    AP a přímého kabelu — jinak by přes ně sdílení nešlo. Klientský profil VatNet skript jen
    **připraví a nezapíná**. Heslo k AP se zadává interaktivně, v repu není.
    **Ověřeno jen staticky** (`bash -n` + vygenerování `arbot-ap-net.service` a `hostapd.conf`
    ze skriptu a porovnání s tím, co na robotu běží — shoda). Celý běh ověří až reinstalace.
  - **Rozpracováno / další krok:** ty tři ethernetové parametry jsou ověřené za běhu a v uloženém
    keyfilu (`[ipv6] method=ignore`), ale **ne rebootem** — těch 12 s je zatím měřeno vynuceným
    pokusem, ne startem.
  - **Odkazy:** [OrangePi5Ultra/POSTUP.md](../OrangePi5Ultra/POSTUP.md) kroky 3 a 4 (přepsané),
    [decisions.md](decisions.md).

## 2026-08-27

> ### 📌 PŘEDÁNÍ STAVU (konec sezení 27. 8. 2026)
>
> **Poslední commit: `af9649a`** (Mise Robotour: UI panel, QR do virtuální kamery, GPSState
> v radiánech). **Vše z 27. 8. je NEZACOMMITOVANÉ** — 19 změněných souborů + 1 nový
> (`Src/ARBot.Common.Tests/OsmNav.Tests/Routing/GoalFieldSplitLengthTests.cs`). Autor commity
> schvaluje sám (viz CLAUDE.md), takže **první věc na začátku dalšího sezení je se ho zeptat, jestli
> to commitnout** — než se na to začne nabalovat další práce.
> > ✅ **Vyřízeno v navazujícím sezení téhož dne:** autor commit schválil (jedním commitem, dělit
> > nechtěl) → `898202a`.
>
> **Stav ověření (platí pro pracovní kopii, ne pro commit):** `ARBot.Common.Tests` 929 prochází,
> `ARBot.HAL.Tests` 47, build `Src/ARBot.slnx -p:Platform=x64` i `ARBot.Common -p:Platform=OrangePI`
> bez chyb, bezobslužný běh `mission=robotour` projde. **Vše nad simulací, na HW NEOVĚŘENO.**
>
> **Mise Robotour: fáze 2–5 hotové**, celý průchod se dá v simulaci proklikat (panel *Tools → Mise
> Robotour* + přepínač stopu ve *Virtuálních senzorech* + „Postavit QR kód"). Zbývá **fáze 6**
> (přežití restartu: stavový soubor `logs/mission-state.json` + opt-in obnovení depa) a **fáze 7**
> (ověření na HW). Zadání obojího je v [robotour-mission.md](robotour-mission.md).
> > ❌ **Fáze 6 zrušena** v navazujícím sezení téhož dne — autor: „mise nemusí přežít restart".
> > Zbývá tedy jen fáze 7 (HW). Viz [decisions.md](decisions.md).
>
> **Otevřené úkoly, které vznikly během sezení** (v pořadí, jak bych je bral):
> 1. **Chybová větev driveru se tváří jako měření.** `SDC2160Ex` při selhání parsování vyrábí
>    `MotorStateBase(true, 0, 0, …)`, takže fúze dostane „stojím", i když se robot může pohybovat.
>    Rozlišovat se má „měření vs. zástupný rámec po chybě", ne stop → chce příznak v
>    `MotorStateBase` (a verzi zprávy). Projeví se **jen na reálném železe**.
> 2. ~~**Zkouška dosažitelnosti neověřuje vzdálenost cíle od sítě.**~~ ✅ **Hotovo v navazujícím
>    sezení téhož dne** (pokyn autora) — cíl se přichycuje na cestu a odstup se porovnává
>    s `MaxTargetOffRoadM`. Viz záznam níže.
> 3. **Délka trasy je na začátku nadhodnocená** o část první hrany (`Router.Plan` vrací celé hrany).
>    U cíle je od 27. 8. přesná. Popsáno u `GlobalNavMsg.RouteLengthM`.
> 4. **Úspěšnost čtení QR na skutečném stanovišti není naměřená** — testy dokazují cestu, ne
>    čitelnost (kód kóduje týž ZXing, který ho čte). Patří do fáze 7.
> 5. **`MaxSpreadM = 2,5 m` je jediná hodnota v armování volená úsudkem.** Panel naměřený rozptyl
>    vypisuje, takže stačí odečíst číslo z běhu a nastavit ho z dat.
> 6. **QR kód se čte v depu, ale podle zadání tam nikdo neinteraguje** — nezodpovězená otázka
>    autorovi z 26. 8. Možná má být kód s místem nakládky až u odesílatele; to by změnilo
>    posloupnost zastavení.
>
> **Dvě pasti, na které se dá v tomhle kódu narazit znovu** (obojí zapsáno i u kódu):
> `ARBotRuntime.Current` existuje dřív než jeho stupně (stupeň hledej znovu, ne v konstruktoru), a
> `GPSState.Latitude/Longitude` jsou **radiány** — `LLA.FromDegrees` na ně je tichá vada, která už
> dvakrát prošla.

- **Projití seznamu otevřených úkolů bez vazby na HW** (autor si ho vyžádal a rozhodl o položkách):
  - **Chybový rámec driveru se odlišuje příznakem, ne stopem — opraveno.** `IMotorState` má
    `HasMeasurement`, `MotorStateBase` je verze 3, oba drivery ho v chybové větvi staví na `false`
    a mapper z takového rámce nevyrobí měření. Stop z něj platí dál (fail-safe). Ověřeno i tím, že
    **bez opravy ten test padá**; projeví se to ale jen na železe (virtuální motory chybovou větev
    nemají). Viz [decisions.md](decisions.md).
  - **„Koridor trasy jako cena v A\*" byl v seznamu popsaný zavádějícím způsobem** (podnět autora:
    *„to se mi nezdá, při odbočování jsem viděl, jak se vyhýbá"*). Má pravdu: robot se cesty **drží
    sám** — hlídá to semantický kanál z vize (mimo cestu = `Blocked`) a cena neznáma (3×), a jsou
    na to testy už od dřív. Přibyly dva, které to přibíjejí přesněji: zkratka přes neznámo se
    nebere, i když je kratší — a **bez semantiky z vize plán nemá důvod držet se cesty**, což je
    ten zbytek úkolu. Otevřené tedy zůstává jen „kde vize okraj cesty nevidí, mapa se ho nezastane".
  - **„Nerovnoběžnost ~11° za jízdy" žádná vada nebyla** (domněnka autora: *„nebyl to problém
    trychtýře?"* — a sedí). Je to **nálevka v testovací mapě**: rozšíření 1 → 3 m na délce 10 m dává
    přesně 11,42°, naměřeno 11,3°. V dokumentu to bylo vyřešené už od 24. 8., jenže **hlavička
    úkolu pořád tvrdila „neopraveno"** a já ji vzal za bernou minci. Hlavička přepsaná, u bodu je
    teď varování — je to **potřetí**, co v tomhle souboru nadpis přežil vlastní vyřešení.
  - **Rozhodnuto k dalším třem:** `NoRoute` na cíl z QR = neplatný cíl → číst znova (dnes `Abort`,
    **zbývá naimplementovat**); QR v depu ukazuje obsluha, takže současný průběh je v pořádku
    (uzavřená otázka z 26. 8.); `FitMode = OrthogonalL1` **čeká na měření na HW** — to zešikmení je
    artefakt drsnosti trávy v simulaci a na skutečné kameře se může ztratit v šumu; recovery manévr
    zůstává na seznamu s **nízkou** prioritou.

- **Fáze 6 (přežití restartu) zrušena** — autor: „mise nemusí přežít restart". Nic z ní nebylo
  napsané, takže se jen škrtl plán; původní návrh zůstal v dokumentu složený, kdyby se to vracelo.
  **Zbývá tedy jen fáze 7 (HW).** Důsledek, se kterým se počítá: po restartu se jede od začátku a
  `ArmingAtDepot` postaví **nové** depo tam, kde robot stojí — kdo restartuje uprostřed trasy, musí
  s robotem nejdřív zpátky do depa. Viz [decisions.md](decisions.md).

- **Průchod misí v simulaci proklikán autorem — „vše funguje jak má"** (27. 8. 2026), a z toho tři
  drobnosti do UI:
  - **QR kód se staví na 1,0 m místo 1,2 m.** Naměřeno, ne zvoleno: z 1,2 m se kód **nepřečetl**.
    Vzdálenost řídí, kolik pixelů na modul zbyde po projekci a podvzorkování scanneru, takže dál =
    menší modul = dekodér neuspěje. Když se kód nedaří přečíst, tohle je první věc, kterou zkusit.
  - **Tlačítka s hotovými kódy stanovišť** (nakládka `geo:50.029,14.5208`, vykládka
    `geo:50.029,14.5214`) — vypisovat je pokaždé ručně byla jediná zdlouhavá část průchodu. Kód se
    jen zapíše do pole, **staví se pořád zvlášť**: jinak by tlačítko dělalo dvě věci naráz a překlep
    by nešel opravit. Jsou vázané na současnou testovací mapu, proto pole zůstává editovatelné.
  - **Nouzové zastavení je červené tlačítko, ne zaškrtávátko.** Funkčně beze změny (`ToggleButton`
    nad touž vlastností) — je to jediné ovládání v simulaci, které má protějšek na skutečném stroji,
    takže má vypadat jako on. **Aretaci ukazuje tvar, ne jen text:** uvolněná hlava je vystouplá
    (větší, světlejší, vrhá stín), zaaretovaná zapuštěná (menší, tmavší, vnitřní stín). Šablona je
    minimální (jen `ContentPresenter`), aby z Fluent tlačítka nezbyl zaoblený obdélník kolem houby.
  - **Zástupný prázdný dokument z doku pryč** (`Document1` s titulkem „Document"). Byla to prázdná
    záložka, kterou nešlo ničím naplnit a jen překážela vedle World / Images / mise. Dok teď začíná
    prázdný a plní se tím, co obsluha otevře; `AddDockable` s prázdným seznamem počítá. Ověřeno
    bezobslužným během (`selftest=true`, 12 s, 8094 snímků, čistý konec).
  - **Mimochodem se tím opravilo předvyplnění kódu:** počítalo cíl „50 m severně od depa", což je na
    rovné testovací mapě 50 m **od cesty** — dnešní limit `MaxTargetOffRoadM` (15 m) by ho zamítal
    pokaždé. Předvyplňuje se teď kód nakládky. Předvyplnění, které vždycky selže, je horší než
    hodnota vázaná na mapu.

- **„Cíl 50.029,14.5204 je zamítnutý, ale podle mapy vypadá dosažitelně" — a autor měl pravdu.**
  Hlášku vyrobila zkouška dosažitelnosti, ne dnešní limit odstupu od cesty.
  - **Naměřeno:** cíl je **49,5 m západně** a 0,9 m od osy cesty — tedy na cestě, ale **za robotem**
    (θ = −0,2°, míří na východ).
  - **Příčina:** `NearestNode` mapmatchne polohu na nejbližší **orientovanou** hranu; na obousměrné
    cestě jsou oba směry geometricky totožné, takže rozhoduje pořadí hran, **ne kurz robota**. Když
    padne na směr od cíle, je cost-to-goal nekonečná, protože otočka na téže cestě není v grafu
    přechod (`GraphBuilder` U-turn vynechává).
  - **Jenže jet se tam dá** — `Navigator.Update` i `Router` obě orientace zkoušejí a berou levnější.
    Ověřeno testem: táž pozice a týž cíl daly `Driving` a mrkev správným směrem, zatímco zkouška
    hlásila „nedosažitelné". **Zkouška byla pesimističtější než jízda, kterou má předpovědět** —
    nejhorší možný směr chyby, protože zamítne dobrý cíl a obsluha nemá co opravit.
  - **Léčba:** `Probe` bere minimum cost-to-goal přes hranu **i její reverzní**. Vážené porovnání
    jako v `Navigator` tu netřeba — to řeší, *kterým* směrem jet, ne jestli to jde.
  - Vada je z 26. 8., kdy `Probe` vznikla; s přichycováním níže nesouvisí. Regresní test
    `Probe_GoalBehindRobot_IsReachable`, rozhodnutí v [decisions.md](decisions.md).

- **Cíl mise se přichycuje na cestu; co je daleko od sítě, je nedosažitelné** (pokyn autora,
  navazující sezení). Uzavírá to otevřený úkol č. 2 z předání výše.
  - **Nebyla to jen chybějící kontrola — byl to zásek.** `GoalField.InsertGoal` si cíl na hranu
    přichytil vždycky (rozřízl ji průmětem), ale `GoalField.GoalPoint` zůstával **surový** a právě
    proti němu měří `Navigator` dojezd. Cíl odsazený od osy cesty víc než o `ArrivalRadiusMeters`
    (3 m) by tedy **nikdy** neohlásil `Arrived`: robot dojede na cestu, zastaví se u průmětu a čeká
    — a jízda k cíli nemá timeout, takže napořád. QR kód na stanovišti bude odsazený skoro vždycky.
  - **Řešení:** `Probe` vrací `SnappedTarget` + `OffRoadM`, mise jezdí na průmět a odstup porovnává
    s novým `MaxTargetOffRoadM` (15 m). Měří síť, **posuzuje mise** — stejné dělení jako u parseru
    `geo:`: „co je ještě přijatelné" je pravidlo úlohy, ne vlastnost grafu.
  - **Proč samotné přichycení nestačí:** `NearestEdge` limit nemá, takže se přichytí i cíl 300 m
    od silnice a vyjde jako dosažitelný — robot by odjel jinam, než kde člověk stojí, a **ohlásil
    dojezd**. To je horší než zásek, protože to vypadá jako úspěch.
  - **15 m je z úsudku, ne z dat** (druhá taková hodnota vedle `MaxSpreadM`) — proto odstup teď jde
    do záznamu (`MissionMsg` **verze 6**) a vypisuje ho panel; nastavit se má z prvních běhů.
  - **Verze 6 mění význam** `AcceptedLatDeg/LonDeg`: od ní je to cíl **přichycený**, ve verzích 2–5
    surový. Bajty tytéž → pozná se to jen podle čísla verze; surová souřadnice zůstává
    v `AcceptedCodeText`.
  - **Vědomě neřešeno:** `goal=lat,lon` z příkazové řádky a depo se nepřichycují, takže `goal=` mimo
    cestu má pořád starý problém s dojezdem. Změnit `GoalPoint` na průmět by změnilo význam dojezdu
    všem uživatelům `GoalField` naráz.
  - **7 nových testů** (936 celkem), oba buildy čisté. Rozhodnutí: [decisions.md](decisions.md).

- **„Robot na mapě zběsile poskakuje po přijetí QR kódu" — a nebyla to mise.** Autorova úvaha byla
  správná: přijetí cíle se pózy nemá dotýkat a nedotýká se. Naměřeno, že fúze je při jízdě zdravá
  (běh s `goal=`, bez mise: chyba pózy p50 **0,164 m**, 2 skoky ze 399), takže problém byl jen tam,
  kde se drží stop.
  - **Příčina:** `DefaultMeasurementMapper` pod nouzovým zastavením odometrii **zahazoval**. Fúze tak
    v servisním okně neměla **žádnou vazbu na rychlost** (stav má `v` i `ω`), rychlost driftovala
    a polohu tahal šum GPS (σ 1,5 m). Za desítky sekund stání se odhad rozešel o metry.
  - **Autor to zdůvodnění vyvrátil** a měl pravdu: řídicí jednotka má pod stopem příkaz **stát**
    a motory jsou řízené pozičně ve zpětné vazbě, takže kola nemohou hlásit nic než nulu; a odnesení
    robota je stejně možné bez stopu, takže se tím ty dva stavy nerozliší. K tomu ještě upřesnil, že
    **tlačení robota na tom nic nemění** — poziční smyčka se s tlakem pere a polohu dorovnává, takže
    enkodéry ukážou výchylku a návrat, ne čistý posun (mé první znění tvrdilo, že odometrie posun
    odhalí, což je nepřesné; opraveno v kódu i v decisions.md). Výjimka **zrušena** —
    odometrie teče normálně. Ušetřilo to i mnou navrhované zero-velocity update s novou σ k ladění:
    reálná odometrie nulu hlásí sama a svou σ už má. Viz [decisions.md](decisions.md).
  - **Zbývající děra, kterou to odhalilo:** chybová větev driveru vyrábí `MotorStateBase(true, 0, …)`,
    takže po selhání parsování dostane fúze „stojím". Není to regrese (před zavedením té výjimky to
    platilo taky), ale rozlišovat se má „měření vs. zástupný rámec po chybě", ne stop. Otevřený úkol.
  - **Mimochodem nalezeno:** `WorldViewDocument` měl jedno přehlédnuté `LLA.FromDegrees(lastGps…)`
    z přechodu na radiány. Opraveno — ale symptom to nevysvětlovalo (je to záložní počátek pro běh
    bez mapy, a ten se s načtenou mapou nepoužije).

## 2026-08-26
- **„Mise Robotour přestala ukazovat kameru" — dvě příčiny, jedna z nich obecná** (hlásil autor
  27. 8.):
  - **`IsActive` zamrzlo dokumentům mimo `DocumentDock`.** `DockFactory` procházel při změně
    aktivního tabu jen `DocumentDock.VisibleDockables`, takže dokument vytažený do **vlastní
    dokovací skupiny** už aktualizaci nedostal a zůstal na poslední hodnotě — když byl tehdy aktivní
    jiný tab, měl `IsActive == false` **natrvalo** a gate render navždy vypnul. Handler teď prochází
    **celý dokovací strom**. Týká se každého panelu, který na `IsActive` gatuje (i `ImageDocument`),
    takže to nebyla vada mise.
  - **Okno viditelnosti náhledu bylo moc úzké.** Vázal jsem ho na `Servicing`, tedy na držený stop —
    ale mířit kódem se musí **už předtím** (`AwaitingEStop`), a zrušením potvrzování se `Servicing`
    zkrátil na okamžik. Náhled teď běží po celou dobu servisního okna tam, kde se čte kód, a řádek
    pod obrazem říká, co se právě děje. Skenování se nerozšířilo — to řídí mise, výhradně pod stopem.
- **Opraveny délky hran u cílového splitu** (dotaz autora „jak přesně funguje dosažitelnost v mapě?"
  — při odpovědi se to našlo). `GoalField.InsertGoal` rozřízne hranu nejbližší cíli a vloží dočasný
  uzel; obě půlky dostávaly správnou **cenu**, ale `LengthMeters` **nulu**. Délka trasy se přitom
  počítá jako součet `LengthMeters`, takže **poslední úsek k cíli se nezapočítal vůbec** a chyba
  rostla s délkou rozříznuté hrany. Test: robot u `n1`, cíl 30 m za `n2` → dřív 100 m, teď 130 m.
  - **Nebyla to vada mise** — týž součet dělá `GlobalNavMsg.RouteLengthM`, takže „vzdálenost do cíle"
    byla v záznamu podhodnocená odjakživa. Oprava platí pro všechny.
  - **Zbývá známá nepřesnost na druhém konci:** `Router.Plan` vrací **celé** hrany, takže první se
    započítá i tou částí, která je už za robotem. Je to vlastnost toho, že trasa je seznam hran, ne
    polyline; zapsáno u `RouteLengthM`.
  - Při čtení se ukázalo i to, že **dosažitelnost neověřuje vzdálenost cíle od sítě** (`NearestEdge`
    nemá limit), takže cíl uprostřed pole projde. Autor to zatím řešit nechtěl → otevřený úkol.
- **Zrušeno potvrzování cíle — mise běží bez operátora** (rozhodnutí autora). Úloha je simulace
  autonomního delivery procesu: jediní, kdo s robotem interagují, jsou odesílatel a odběratel, a to
  jen **QR kódem a stop tlačítkem**. Potvrzovací tlačítko tedy modelovalo někoho, kdo v úloze není.
  - Změna se nezastavila u UI: **uvolnění stopu se stalo plnohodnotným signálem**. U vykládky
    znamená „vyloženo" (do `Servicing` se tam vůbec nechodí), a uvolnění **bez** přečteného kódu
    znamená „člověk odešel" → zpět na `AwaitingEStop`. **Nikdy neodjede bez cíle.**
  - Zesílit musel i invariant „skenuje se výhradně pod drženým stopem": dřív se `Servicing` opouštěl
    potvrzením, teď v něm jde stop pustit, takže se scanner vypíná na tom přechodu. Má vlastní test.
  - **Váha pojistek se přesunula na strojové kontroly** — proto je dobře, že těsně předtím vznikl
    `RejectReason`; bez viditelného zamítnutí by teď nebylo jak poznat, že kód neprošel.
  - `MissionMsg` verze 5: totéž kolo polí dřív znamenalo „nabídnutý cíl", teď „**přijatý**". Bajty
    tytéž, takže se stará verze pozná jen podle čísla. Detail: [decisions.md](decisions.md).
- **Autor panel používal dál a našel, že „kód se nepřečte"** — přečetl se, ale **zamítl**:
  - **Zamítnutí bylo neviditelné.** Autor zkusil cíl ~71 km daleko, mise ho správně zamítla
    (`MaxTargetDistanceM` = 2000 m) — a protože to panel nikde neřekl, vypadalo to, že se kód vůbec
    nepřečetl. **Tatáž vada jako u GPS fixu**, jen o dva stavy dál: `MissionMsg` je verze 4 a nese
    **důvod zamítnutí** (nesrozumitelný / příliš daleko / bez trasy) i text, který se zamítl. Tři
    důvody se z pohledu obsluhy chovají stejně, ale znamenají úplně jiné řešení. Přijatý kód důvod
    maže, aby nestrašil.
  - **Deska s kódem se mazala hned po postavení** (zelený text probliknul, kód se v obraze mihl).
    Auto-odebrání se spouštělo, kdykoli *existoval* nějaký nabídnutý cíl — takže s jedním
    nepotvrzeným cílem každý nový kód zmizel do sekundy (perioda `MissionMsg`). Teď se porovnává
    **text** té konkrétní desky, a odebírá se i po **zamítnutí** (jinak by ji scanner čtl a zamítal
    dál a čítač by rostl). „QR skáče v různých vzdálenostech" byl důsledek: každé nové kliknutí
    stavělo desku podle aktuální (mezitím posunuté) pózy.
- **Autor panel používal a nahlásil další tři věci** (26. 8. pozdě odpoledne):
  - **Kód sice byl vidět, ale zkosený.** Stavěl jsem desku „1,5 m vpravo" a normálou ji mířil na
    **střed robota** — ale pravá kamera je stočená o **29° vpravo** a skloněná o 18,6° dolů, takže
    deska přesně 90° vpravo byla nejdřív **mimo výhled** a po přiblížení zkosená. Směr se teď bere
    z **montážní matice kamery** (`QrBillboard.InFrontOfCamera`), takže je deska kolmá na pohled.
    Test s **reálnou** `Profile.RightCameraTransform` by tu vadu byl chytil — ten původní používal
    vlastní, dopředu koukající kameru. Deska zůstává svislá: sklon 18,6° zkrátí obraz o 5 %, což je
    proti 13 % z vodorovného zkosení zanedbatelné.
  - **Tlačítka nečitelná a obsah nebyl na středu.** Vznikl jeden společný styl
    (`Src/ARBot/Styles/Buttons.axaml`) a všechna tlačítka v `Views/` na něj přešla — do té doby měla
    **čtyři různé paddingy** a barvy jen tam, kde si na to někdo vzpomněl. Zvlášť řešený je
    **zakázaný stav**: výchozí Fluent má u `:disabled` skoro nulový kontrast, a u ovládání mise je
    to nejčastější stav.
  - **A hned na to moje přestřelka:** styl mířil na `Selector="Button"`, tedy na **všechna** tlačítka
    v aplikaci, a přebarvil i **chrom dokovacího systému**. Nahlásil autor. Teď je to **pojmenovaný**
    styl (`Classes="btn …"`) — globální selektor na typ nemá jak odlišit naše tlačítko od tlačítka
    uvnitř šablony třetí strany.
- **Tři úpravy panelu podle autora, který s ním pracoval** (26. 8. večer):
  - **Tlačítka nahoru a výrazná.** Obsluha je mačká se stopem v ruce; hledat je na konci dlouhého
    panelu (a ještě šedá na šedé) nešlo.
  - **Náhled kamery, ze které se čte kód** — jen v servisním okně a jen když je panel vidět
    (gate na `IsActive`, jinak by skrytý tab choval `WriteableBitmap` na pozadí). Bez obrazu se
    nedá poznat, jestli je kód vůbec ve výhledu.
  - **QR kód do virtuální kamery** (autorův návrh: „nějaký příkaz virtuální kameře — zobraz image na
    tomhle místě, a až se přečte, zruší se"). Vznikl `SyntheticBillboard` = svislá deska s texturou;
    renderer je paprskový, takže to je jen průsečík se svislou rovinou a parametr podél paprsku jde
    **přímo porovnat** s vodorovnými rovinami. `QrBillboard.Create` z textu vyrobí kód.
    **Uzavírá to poslední mezeru v průchodu misí v simulaci** — vedený otevřený úkol z původního
    návrhu. Test jde celou cestou: scéna → render → dekodér kód **přečte zpátky**.
    - **Kreslí se jen do barvy, ne do hloubky** (rozhodnutí): je to vizuální značka, ne překážka —
      jinak by se objevila v occupancy gridu a zkreslila přesně to, co se v simulaci měří. Hlídá to
      test (hloubka se přidáním desky nesmí změnit).
    - Při tom jsem vystavil `ARBotHW.ActiveVirtualScene`: kamery renderují z instance, která
      **nemusí** být `VirtualScene`, a psaní do té druhé je tichá vada — už jednou stála půl dne
      (24. 8.). Nechtěl jsem na to sázet.
- **Mise uvízla v armování a odhalilo to záměnu jednotek — `GPSState` je teď v RADIÁNECH.**
  Autor pustil misi a ohlásil „robot se nedočká GPS fixu". Příčina: `GPSState.Latitude/Longitude`
  byly ve **stupních**, ale mise z nich stavěla `new LLA(...)`, což čeká **radiány**. Body v okně
  fixů pak byly desítky radiánů od sebe, rozptyl vyšel astronomický a okno se **vždy** zamítlo.
  - **Moje testy vadu potvrzovaly**, protože si jejich pomocník `Gps()` převáděl na radiány taky —
    zakódoval tutéž domněnku jako testovaný kód. Po opravě pomocníka padlo **12 testů** naráz.
  - **Rozhodnutí autora: změnit jednotku na radiány** místo opravy jednoho volajícího. Podstata
    není „radiány jsou lepší", ale *ať je nejpřirozenější zápis správný* — `DefaultMeasurementMapper`
    na tu past musel mít varovný komentář a já do ní stejně spadl. Převod se přesunul na okraje
    (drivery dovnitř, UI/telemetrie zpátky na stupně), dotčeno 8 souborů, `VirtualGps` se
    zjednodušila. `GPSState` verze 2, staré záznamy se převádějí. Viz [decisions.md](decisions.md).
  - **Změna jednotky je zrádnější než přidání pole** (bajty se nemění, takže starý záznam se pozná
    jen podle verze, a `50` „radiánů" je platné číslo) — zapsáno jako pravidlo do
    [record-replay.md](record-replay.md).
- **A z toho vyplynulo, co v panelu opravdu chybělo: PROČ se nepokračuje.** Autor se musel zeptat,
  protože panel umí jen „čeká se na kvalitní fix". `MissionMsg` verze 3 proto nese kvalitu fixu
  (družice, HDOP, rozptyl okna, jeho limit i počet vzorků) a panel z toho skládá větu — a rozlišuje
  tři různé důvody: fix nedorazil / nesplňuje kritéria / fixy jsou rozházené. Rozptyl se počítá
  **průběžně**, ne teprve u plného okna, aby obsluha 5 s nehádala.
- **Autor panel pustil a hned našel dvě moje vady** (26. 8. odpoledne) — obojí vidět na první
  obrazovce, ani jednu by testy nenašly:
  - **Panel tvrdil „mise neběží“, i když běžela, a tlačítka zůstala mrtvá.** ViewModel si uložil
    `ARBotRuntime.Current.RobotourMission` **v konstruktoru**, ale runtime je singleton, který
    existuje už při prvním přístupu, zatímco stupně vznikají teprve v `Build()`, tedy při **Run**.
    Panel otevřený dřív si uložil `null` natrvalo. Zrádné je, že `Stream` je `readonly` pole
    singletonu a Run přežije, takže **zprávy chodily a panel se plnil správně** — nefungovalo jen
    ovládání. Léčba: stupeň se hledá znovu při každém použití. Zapsáno jako past do
    `Src/ARBot/Views/README.md`.
  - **„čas mise 63923354561 s“** — `now − default(DateTime)`, protože nespuštěná mise nemá od čeho
    měřit. **Není to kosmetika:** ta hodnota tekla i do `MissionMsg`, takže by ji měl v sobě záznam.
    Opraveno u zdroje (0, dokud mise nezačala) a panel v `Idle` ukazuje „—“. Dva nové testy.
- **A ještě jednou tentýž flaky vzor v mém testu** (jako 25. 8. u šumu kurzu): test virtuálního stopu
  tvrdil, že přepnutí platí „hned v nejbližším měření". Motory ale běží na vlastním vlákně, takže ve
  frontě může ležet vzorek vyrobený *před* přepnutím — assert byl závod a napodruhé spadl. Teď tvrdí
  „do jednoho vzorkovacího období s rezervou", což je to, na čem na tom kódu skutečně záleží.
- **Vada, kterou našel test: mise by se v depu nezarmovala NIKDY.** `MaxSpreadM` z návrhu (1,0 m) je
  **pod nominálním šumem GPS** (σ = 1,5 m v simulaci i u spotřebního přijímače ve stoje), takže by
  i normální fix okno zamítl. A statistika byla špatná sama o sobě: brala **největší** odchylku, a ta
  s rostoucím *n* **roste** i u dokonalého gaussovského šumu — delší čekání by kritérium
  *přitvrzovalo*. Teď je to **RMS** (konverguje k σ senzoru) s prahem 2,5 m; tatáž veličina se hlásí
  filtru jako `std`, a to vědomě jako šum **jednoho vzorku**, ne `σ/√n` — průměrování stahuje
  náhodnou část šumu, ne bias fixu. Viz [decisions.md](decisions.md).
- **Rozpracováno / další krok:** ⚠️ **celý průchod misí v UI zatím nikdo neproklikal** — panel je
  napsaný, aplikace s ním běží (bezobslužný 15s běh, 15× `MissionMsg`, nic nespadlo) a automat má
  27 testů, ale samotné UI je ověřené jen kompilací (aplikace nemá testovací projekt). A hlavně:
  **QR kód ve virtuální kameře není**, takže krok se čtením kódu se v simulaci neprojde — vedený
  otevřený úkol, který zmiňoval už původní návrh. Pořadí dál: **fáze 6** (přežití restartu),
  **fáze 7** (HW). Neuzavřené drobnosti: ROI scanneru vědomě nepostaveno (spekulativní parametr),
  změření dekódování na OrangePI, a **úspěšnost čtení kódu na skutečném stanovišti není naměřená**.
  Mise se vědomě **nedá spustit z příkazové řádky** — robot, který vyrazí bez člověka, je
  nebezpečný (tatáž úvaha jako u obnovení po restartu).
- **Odkazy (fáze 5):** `Src/ARBot/ViewModels/RobotourMissionDocument.cs`,
  `Src/ARBot/Views/RobotourMissionDocumentView.axaml`, `Src/ARBot.HAL/Devices/VirtualSensorOptions.cs`,
  `Src/ARBot.HAL/Devices/MotorDriver/VirtualMotors.cs`, [virtual-hw.md](virtual-hw.md),
  `Src/ARBot/Views/README.md`.
- **Odkazy:** `Src/ARBot.Common/Missions/` (`RobotourMission`, `RobotourConfig`, `RobotourPhase`,
  `MissionState`, `MissionSeams`, `GeoUriTargetParser`, `IMissionTargetParser`),
  `Src/ARBot.Common/Vision/Qr/`, `Src/ARBot.Common/Logs/{MissionMsg,QrCodeMsg}.cs`,
  `Src/ARBot.Common.Tests/Missions/`, `Src/ARBot.Common.Tests/Vision/`,
  [robotour-mission.md](robotour-mission.md), [decisions.md](decisions.md).

## 2026-08-26

- **Mise Robotour: naimplementováno jádro** (fáze 2–4 z [robotour-mission.md](robotour-mission.md)).
  Návrh byl hotový a rozhodnutý od 11. 8., takže se nic nevymýšlelo znovu — jen se realizoval, a
  na dvou místech se ukázalo, že návrh nešel dodržet doslova.
  - **Fáze 2 — čtení QR:** `QrScanner` jako samostatný stupeň (`DropOldest`, kapacita 1) vedle mise,
    **vypnutý dokud ho mise nezapne**, `QrCodeMsg` do záznamu, převod BGR32 → Y800 bez
    `System.Drawing` s podvzorkováním výběrem pixelů.
  - **Fáze 3 — `geo:` parser:** `GeoUriTargetParser` podle ARBot2. Sanity checky zůstaly **v misi**,
    parser je čistě `string → LLA?`. Dosažitelnost cíle počítá nová `GlobalNavigator.Probe` nad
    **vlastním, zahoditelným** `GoalField`, takže zkouška nesahá na aktivní cíl.
  - **Fáze 4 — automat:** `RobotourMission` (depo → nakládka → vykládka → depo), servisní okno
    jako opakovaně použitý podautomat, dvoufázové zastavení na stanovišti, timeouty jen u stavů bez
    člověka, `MissionMsg` při každé změně fáze i periodicky. Napojeno na `mission=robotour`.
  - **54 nových testů**, celá sada `ARBot.Common.Tests` zelená (877). Build x64 i **OrangePI** čistý.
- **Rozhodnutí: dekodér je ZXing.Net, ne ZBar** — jedna věta: binding `zbar-sharp` z ARBot2 nebyl
  na stroji k dispozici a ZXing je čistě managed, takže **fáze 1 („nativní `libzbar` na obě
  platformy" + její ověření na zařízení) celá zmizela**. Detail a co se tím platí:
  [decisions.md](decisions.md), 26. 8. 2026.
- **Dvě vady, které našly testy a kompilátor** (obojí by se za jízdy hledalo mnohem hůř):
  - **Mísení hodin:** `Start()` bral `DateTime.UtcNow`, ale automat měří v časech **zpráv** — při
    přehrávání záznamu i v testech se hodiny rozejdou a `ArmingAtDepot` vypršel *okamžitě*. Léčba:
    čas se **ukotví až prvním údajem**, a dokud ukotvený není, žádný timeout neběží.
  - **Kolize `Start()`/`Stop`** se zděděnými `MessageTarget.Start()`/`Stop()`, které spouští
    **vlákno stupně** (CS0114/CS0108 po prvním buildu aplikace). Splést je = buď mise, která se sama
    rozjede, nebo stupeň, který nikdy nezačne odebírat zprávy. Odtud `StartMission()` a `CurrentStop`.
- **Převod na šedou se přesunul z mise na `Image`** (podnět autora). Vznikl jako `QrImage.ToGray`
  pro čtení QR, ale nic na něm není QR-specifické, takže je to teď `Image<T>.ToGray(downscale)`;
  `QrImage` zrušeno (byl by to jen průchod). 11 testů v `ImageToGrayTests`, mimo jiné pixel typy,
  které scanner nikdy nevidí.
- **A na to navázalo: `IPixel` dostal kanály `R`/`G`/`B`** (druhý podnět autora). Zobecněný `ToGray`
  nejdřív čtl barvu z `Values` jako „`[0]` je R" — a to pro dnešní typy **náhodou vychází**, protože
  `Values` se plní z pojmenovaných vlastností, takže `BGR` i `RGB` dávají `[R,G,B]` navzdory
  obrácenému rozložení v paměti. Rozhraní ale u `Values` neslibuje ani délku, ani pořadí, takže by
  YUV/HSV pixel podstrčil `[Y,U,V]`, jas by z toho vyšel jako nesmysl a **nikde by to nespadlo**.
  Detail a proč ne `Color` (alokuje na každý pixel): [decisions.md](decisions.md).
  - **Přitom se našla existující konvence, kterou jsem měl poprvé špatně:** `Gray16.Color` /
    `Gray32.Color` berou **nejvyšší bajt** (škálování), ne saturaci na 255. Kanály se s tím srovnaly
    — jinak by tentýž pixel hlásil jinou barvu přes `R` a jinou přes `Color.R`. `ToGray` je tím
    o větev kratší a **šedý zdroj projde přesně**, protože váhy BT.601 dávají rovných 1000.
- **Fáze 5 — UI panel mise** (*Tools → Mise Robotour*), a tím **je mise poprvé spustitelná**.
  Panel ukazuje fázi, **na co se čeká**, stav stopu, přečtený kód s odvozeným cílem (souřadnice,
  vzdálenost od depa, délka trasy), zapamatované cíle, čítače, a má Start / Potvrdit / Přerušit.
  Stav čte ze `MissionMsg` na Streamu, ne z instance mise — panel tím funguje i **při přehrávání
  záznamu**; příkazy potřebují živou misi a když neběží, panel to řekne v UI a tlačítka zakáže.
  - **`MissionMsg` verze 2:** přidán **nabídnutý cíl** včetně délky trasy. Bez toho by se do záznamu
    nikdy nedostal údaj, na základě kterého obsluha cíl potvrdila — délku počítá zkouška
    dosažitelnosti a nikde jinde v záznamu není.
  - **Nouzové zastavení v simulaci** (`VirtualSensorOptions.EmergencyStop`, přepínač v panelu
    virtuálních senzorů): `VirtualMotors` hlásily příznak **natvrdo `false`**, takže servisní okno —
    na kterém stojí celý handshake — se v simulaci nedalo projít vůbec. Kola to nezastavuje samo,
    o to se stará `ControlLoop`, takže robot dobrzdí rampou jako na železe.

## 2026-08-25

- **Otevřený úkol č. 1 „honestní σ" poprvé ZMĚŘEN — a opraven.** Dosud se vědělo *že* je σ korelace
  s mapou nepoctivá, ne *o kolik*. Autor to vybral jako věc, kterou dotáhnout, protože gatuje celou
  funkci: dokud σ lže, je ladění zbytku leštění vypnuté věci.
  - **Přístroj: `ARBot.Analyze sigma`.** Kamery renderují z **tuze posunuté** mapy
    (`visionmap=SyntetickyRovnyPosunuty.osm`), takže korelátor má **známou odpověď** a jde spočítat
    skutečný rozptyl jeho chyby. To je test č. 1 z fáze 4, který nikdy nikdo neudělal — a přesně
    k tomu ta tuhá dvojnice včera vznikla.
  - **Tři kontroly, bez kterých by čísla nic neznamenala** (poučení z včerejška): robot za běh
    nikam neujel (příčně 0,027 m), takže vnucený posun byl stálý; těsná osa vyšla přesně **90°**,
    tedy tam, kam patří; a `Dx` je vždy 0,000 — podélná složka je správně nepozorovatelná.
  - **Naměřeno:** hlášená σ je **1,43× optimističtější** než skutečný rozptyl. A inverze
    z 20. 8. se potvrdila: nejmenší oblak (2 000–5 000 buněk) hlásil σ **0,0838 m**, tedy největší
    jistotu ze všech, zatímco jeho skutečná chyba byla 0,225 m proti 0,100 m u velkého oblaku.
    **Byl si nejjistější tam, kde se nejvíc mýlil.**
  - **Oprava — váha informativního důkazu.** Skóre je normovaný podíl, takže o velikosti vzorku neví
    nic a σ z jeho zakřivení × konstantní `α` taky ne. Doplněn počet buněk, které při posunu o krok
    derivace **změní verdikt** (`CorrelationScorer.InformativeWeight`); `α` se jím škáluje, takže
    `σ ~ 1/√w_inf` — přesně jak se chová směrodatná odchylka podílu. Naměřeno, že `w_inf` je jen
    **33 %** buněk a kolísá **374 až 17 436** (47×), tedy přesně ta veličina, ke které byla σ slepá.
  - **Výsledek:** inverze **pryč** — slabý důkaz teď hlásí σ 0,1954 m proti 0,1036 u silného, a ty
    patologicky malé oblaky (3 724 buněk) zahodí strop σ sám, jak 20. 8. předvídáno. Celková
    optimističnost 1,43× → **1,28×**.
  - **Není to další ruční práh** (čehož se dokumentace bojí právem): je to přeparametrizování té
    konstanty, která tam už byla. `α` bylo implicitně považováno za nezávislé na množství důkazu,
    což je u podílu chyba; součin `α · w_ref` je jedna konstanta stejně jako bylo `α`.
  - **Co to neřeší:** zbylých 1,28× je **časová korelace mezi cykly** (sousední cyklus koreluje
    z téhož nahromaděného oblaku) — chyba není jen v hodnotě σ, ale i v počtu měření, kterými se
    dělí. A odhalilo se **systematické vychýlení +0,10 m** (medián 0,50 proti pravdě 0,40), což je
    přesnost, ne nejistota — samostatná, dosud nezkoumaná vada.
  - **Nezapnuto** (`ReferenceInformativeWeight = 0`, zapíná se `mapcorrref=15000`): reference je
    kalibrovaná na tuhle scénu a rozlišení gridu. `MapCorrelationMsg` verze 3 nese `InformativeWeight`.
- **Vyřešen otevřený úkol z 22. 8.** — „sbíhající se hranice na rovném úseku, koridor se tam vypne
  stoprocentně", vedený jako *skutečná vada*. Vadou nebyl: ten úsek rovný není. Počátek ENU je střed
  obálky uzlů (`mapX = −11,5`), takže `appX −2..−8` je celé uvnitř **nálevky** (úsek D, 1 → 3 m na
  10 m), která předpovídá 11,42° proti naměřeným 11,3° — shoda na 1 %. Vysvětluje to i to, proč tam
  bylo *víc* inlierů než u přijatých cyklů.
- **Ověřeno:** `dotnet build Src/ARBot.slnx -p:Platform=x64` bez chyb, **799 + 43 testů** prochází
  (nově `HonestniSigma_ReferenceSkalujeSigmuOdmocninou`). Vše nad simulací, **na HW neověřeno**.

- **Večer, druhé sezení: reference je fyzikální veličina a honestní σ je výchozí.**
  **Odemčen výchozí stav — a bez jediného nového magického čísla.** Ranní oprava se nemohla zapnout,
  protože reference byla v **počtech buněk**, a ten počet je vázaný na rozlišení gridu. Měřeno na
  téže scéně, jen jinak hustou mříží nad **týmž výřezem světa** (to je celý trik toho měření):
  surová váha **1 536 proti 6 144** (přesně 4×), takže σ by při jiném rozlišení vyšla **poloviční**.
  Buněk je čtyřikrát víc, ale robot nevidí ani o kousek víc — jsou to tytéž hloubkové pixely
  rozkrájené jemněji. Léčba: násobit **plochou buňky**, tedy měřit důkaz v **m²·log-odds**
  (`InformativeEvidence`, dřív `InformativeWeight`). Po opravě 15,36 m²·log-odds a σ 0,1768 m
  v obou rozlišeních — **shoda na tři desetinná místa**, ne „v toleranci".
- **Spadla u toho druhá, dávno přiznaná past — sama.** Dokumentace kovariance dosud varovala, že
  `α` a `HessianStepM` „se ladí spolu a změna kroku přepočítá všechny sigmy" (skóre je „tent", takže
  `σ ~ √h`). Se škálováním podle informativního důkazu to **mizí**: pásmo informativních buněk má
  šířku `2h`, takže důkazu je taky ~`h` a obě závislosti se vykrátí. Naměřeno: bez škálování
  σ 0,1342 → 0,1897 m při kroku 0,30 → 0,60 (přesně √2), se škálováním **0,1768 m v obou**.
  Proto se důkaz plochou buňky **násobí**, ale krokem derivace se **schválně nenormuje** — to `h`
  v něm je nosný člen, ne nedodělek.
- **Rozhodnutí: zapnout naostro** (`ReferenceInformativeEvidence = 37,5`; autorovo rozhodnutí na
  doporučení). Odůvodnění: součin `Alpha · reference` nastavuje jen absolutní škálu, přesně jako
  předtím `Alpha` sama, takže zapnutím **nevzniká žádná nová vazba na scénu** — jen σ začne vědět
  o množství důkazu. Nechat to za přepínačem by znamenalo, že kdo zapne `mapcorr=true` a zapomene
  `mapcorrref=`, měří **známo rozbitý** estimátor. Detail v
  [decisions.md](decisions.md#2026-08-25--honestní-σ-korelace-je-výchozí-a-její-reference-je-fyzikální-veličina).
- **Dvě pasti zavřené naschvál**, protože obě by byly tiché: `Validate()` odmítne referenci nad
  1 000 m²·log-odds (stará hodnota `15000` z příkazové řádky by jinak dala dvacetkrát větší σ a
  všechna měření by spadla pod strop), a `MapCorrelationMsg` **verze 4** hodnotu z verze 3 při čtení
  **zahodí** — bajty jsou tytéž, jednotky ne.
- **Ověřeno:** build `x64` bez chyb, **803 + 43 testů** prochází (nově
  `HonestniSigma_ReferenceNezavisiNaRozliseniGridu`, `…NaKrokuDerivace`,
  `Validate_ReferenceVeStarychJednotkach_Vyhodi`,
  `InformativniDukaz_PrezijeSerializaci_AVerze3SeZahodi`). **Bez jediného nového záznamu** — změna
  je při 5 cm exaktní přeparametrizování, takže se dala celá změřit syntetickými scénami. Nad
  simulací, **na HW neověřeno**.
- **Rozpracováno / další krok** *(k tomuto bodu viz pokračování níž — časová korelace i to vychýlení
  se týž den změřily)*:
  - Volitelně **druhá scéna** pro absolutní škálu: `Alpha · reference` je pořád kalibrované na
    syntetické rovné scéně.
  - `MinEvidenceCells` (400) a `SigmaFloorM` (0,05 m) zůstávají vázané na rozlišení gridu — tatáž
    vada, jen v prahu, kde nic neškáluje.
- **Odkazy:** `Src/ARBot.Analyze/SigmaReport.cs` (nový),
  `Src/ARBot.Common/Localization/CorrelationScorer.cs`, `EvidenceCloud.cs`,
  `CorrelationCovariance.cs`, `MapCorrelatorConfig.cs`, `Src/ARBot.Common/Logs/MapCorrelationMsg.cs`,
  [map-correlation-localization.md](map-correlation-localization.md), [decisions.md](decisions.md).

- **Pozdě večer, třetí sezení: časová korelace změřena — a našla se past v samotném měřidle.**
  Úkol byl „zbylých 1,28× je časová korelace, potřeba efektivní počet nezávislých měření". Skončilo
  to jinak a lépe: **korelace je krátká a vyřešitelná odstupem, a to „zbylé" optimističnosti vůbec
  nebylo korelátorovo.**
- **Past: měřidlo účtovalo korelátoru vlastní chybu fúze.** Korelátor hlásí posun proti **odhadu**
  pózy („skutečná poloha = odhad + `d`"), takže správná odpověď proti tuze posunuté mapě není
  konstantní posun mapy, ale `(−posun mapy) + (pravda − odhad)`. Druhý člen v `sigma` chyběl — a není
  malý: podél těsné osy p50 **0,105 m**, max 0,61 m. Po jeho odečtení (tři běhy): systematický posun
  **0,191 → 0,018 / 0,025 / 0,024 m**, poměr skutečný/hlášený **1,43× → 1,03 / 1,10 / 1,17×**.
  Padají tím **dvě dosud vedené vady** — „σ je optimistická" a „systematické vychýlení +0,10 m"
  (otevřený úkol č. 3). To vychýlení bylo vychýlení **fúze**, které korelátor hlásil **správně**.
  Vodítkem byla reprodukovatelnost surového čísla na čtyři desetinná místa (0,1911–0,1917 na třech
  bězích): takhle se chová systematický jev pipeline, ne šum estimátoru.
- **Lepší metrika poctivosti: `sd(z)`, `z = chyba / σ TOHO cyklu`.** Poměr souhrnného rozptylu
  k *mediánu* σ míchá hrušky s jabky — σ se cyklus od cyklu mění 3× (0,095–0,296 m) a velké chyby
  padají právě na cykly s velkou σ. Naměřeno **0,78–0,87**, tedy σ je o ~15 % **konzervativní**.
  Opačné znaménko, než se celý den věřilo.
- **Časová korelace: krátká a fyzikální.** ρ(1) = 0,44–0,66, ρ(2) už kolem nuly. Činitel nadsazení
  informace 1,88–2,44, **dekorelační čas 2,85 / 2,93 / 3,31 s** — a to při periodách cyklu
  lišících se o 42 % (1,17 / 1,56 / 1,66 s). **Stejný čas při různém vzorkování** je ten důkaz, že
  je to konstanta scény (paměť gridu ~2,5 s), ne artefakt měření.
- **Rozhodnutí: `MinPeriod` 400 ms → 3 s** (autorovo rozhodnutí na doporučení). Každé měření je pak
  nezávislé **konstrukcí**, ne opravným součinitelem — ověřeno dvěma běhy: ρ(1) **záporná**
  (−0,23 / −0,29), činitel nadsazení **1,00**. Detail v
  [decisions.md](decisions.md#2026-08-25--odstup-korelací-je-dekorelační-čas-3-s-ne-ochrana-proti-hustým-snapshotům).
- **Mimochodem se opravil o řádek špatný údaj o ceně:** cyklus korelace stojí **1,31 s** (medián,
  oblak 45 000 buněk), tedy **celé jádro** — nikoli „~126 ms, čtvrt jádra", jak stálo v CLAUDE.md
  i v komentáři runtime. Při odstupu 3 s je to ~40 %. A ta 400ms hranice byla v praxi **mrtvá**:
  cyklus trvá 1,3 s, takže se nikdy neuplatnila.
- **Dvě pasti v mém vlastním přístroji, opravené hned:** autokorelace se utínala na hranici okna
  a tvářila se jako hotové číslo (teď hlásí „DOLNÍ HRANICE", když se korelace v okně nerozpadla),
  a efektivní počet měření při záporné ρ̄ dělil skoro nulou a vypsal 1,3·10¹⁰.
- **Ověřeno:** build `x64` bez chyb, **806 + 43 testů** prochází (nově
  `Vychozi_OdstupKorelaciPokryvaDekorelacniCas`,
  `PozaProtiKtereSeKorelovalo_JdeDoZpravy_AStaryZaznamJiNema`,
  `Process_NeseSPozouProtiKtereKoreloval`). Osm záznamů po ~1 GB vyrobeno a **po analýze smazáno**
  (3× před změnou odstupu, 2× po, 3× s pózou ve zprávě). Nad simulací, **na HW neověřeno**.
- **Póza cestuje ve zprávě (verze 5), a ta aproximace byla v pořádku.** Dohledávat odhad pózy podle
  razítka byla ta past, tak se odstranila u zdroje: `MapCorrelationMsg` nese `PoseX/PoseY/PoseTheta`
  + `HasPose` — pózu, **proti které se korelovalo**. Konvence i odůvodnění stejné jako u
  `RoadCorridorMsg.PoseX` (párování podle razítka nepřežije seek; `GetStateAt` vrací pózu
  z fixed-lag smootheru). Report teď tiskne rozdíl obou cest, takže se dá říct, o kolik se dřív
  lhalo: **p50 0,000–0,004 m, max 0,035 m** — tedy skoro nic, závěry platí beze změny. Tři běhy
  s exaktní pózou: vychýlení 0,007 / 0,023 / 0,007 m, `sd(z)` 0,70 / 0,86 / 0,81, činitel nadsazení
  1,00. *(Poučení: než se stará aproximace vymění, vyplatí se nechat obě cesty vedle sebe a nechat
  přístroj vytisknout rozdíl — jinak se nikdy nedozvíš, jestli to za tu práci stálo.)*
- **σ je 1,25× konzervativní — a vědomě se to neopravuje.** Přes pět běhů `sd(z) = 0,70–0,87`
  (~0,80), takže by se `Alpha` formálně mělo vynásobit 0,64. Neděláme to: zmenšit σ znamená
  **zvětšit autoritu** korelátoru proti GPS, a přesně tu ty tři podmínky gatují — utahovat ji těsně
  před „pustit naostro" je opačný směr. Navíc `|z| > 2` vyšlo u 0–8 % cyklů (čeká se ~5 %), tedy
  **chvosty jsou v pořádku**, jen jádro je užší. **Podmínka č. 1 „honestní σ" je tím splněná**
  v konzervativním směru; naostro dál gatují podmínky 2 a 3.
- **Ještě později: korekce poprvé pustit naostro a změřit, co dělají.** Nový přístroj
  `ARBot.Analyze corrections` (aplikovaný krok pózy provozním `PoseJumpDetector`em, gating a NIS
  podle zdroje včetně σ z `DiagR`, chyba pózy proti ground truth). Cíl byl dát podmínkám 2 a 3
  **naměřený základ** místo odhadu. Vyšly z toho tři věci, jedna z nich zásadní.
- **⚠️ Tvrdý gate byl VADA — korekce dělaly výsledek horší, než když se nekorigovalo vůbec.**
  Scéna, kde je co opravovat (mapa vidění = mapa jízdy, `wheelslip=1.03,0.97 imubias=3,0.2`), dva
  běhy na variantu, příčná chyba pózy p50: **bez korekcí 0,674 / 0,675 m → tvrdý gate 0,847 /
  0,816 m → soft gate 0,589 / 0,636 m.** Tvrdý gate zamítal **42–46 %** korekcí (NIS p50 3,6, p90
  až 124).
  **Není to vada korelátoru** — ověřeno zvlášť, že chybu pózy hlásí správně (vlastní chyba
  0,02–0,06 m, `sd(z)` 0,74). Innovace je velká, protože **chyba pózy je velká**; tvrdý gate ale
  zamítá podle velikosti innovace, takže vyhodí právě ty velké korekce, které jsou potřeba, a co
  projde, je vybrané podle toho, že už souhlasí. `GateMode.Soft` je teď výchozí
  (`mapcorrgate=reject` vrátí staré chování). Dokumentace to navrhovala už od rozvahy o přímé
  korekci — jen to nikdo nezměřil.
- **Podmínka 2 (rychlostní limit) nemá naměřenou naléhavost.** Přetok pózy nad to, co vysvětlí
  rychlost: p50 0,000 m, **p90 0,016 m**, a max 0,780 m i oba „skoky" `PoseJumpDetector`u jsou
  **totožné s během bez korekcí** — je to usazování po startu, ne korekce. Pozor ale: ten scénář
  netestuje **velké `P`** (GPS tepe každých 200 ms), tedy právě případ, kterého se návrh bál.
- **Podmínka 3 je naopak naměřeně NUTNÁ.** Nad tuze posunutou mapou se zapnutými korekcemi se póza
  odtáhla **o velikost lži v mapě** (příčná chyba 0,098 → 0,367 m) a **GPS si toho vůbec nevšimla**:
  NIS 1,46 → 1,36 (oboje na mediánu χ²(2) = 1,386, tedy dokonale konzistentní) a nezamítla ani jedno
  z 210 měření. **Proč být nemohla:** σ z `DiagR` je **GPS 1,500 m proti MapCorr 0,088 m** — 290×
  ve váze, a submetrový odtah je čtyřikrát menší než šum GPS. „Nezávislá kontrola" je slepá právě
  na té škále, na které korelace pracuje. Strop musí být na **kumulovaném** nesouhlasu, ne na
  jednotlivém měření.
  *(Ten trojnásobek chyby v posunuté mapě NENÍ vada — tam je správné chování odejít od pravdy o
  posun mapy. Proto se „pomohly korekce?" nedá měřit nad posunutou mapou; to už je druhá past
  téhož druhu za den.)*
- **Strop je nízký, dokud se neopraví kurz.** Zisk soft gatingu je jen 6–13 % a zbytková chyba
  ~0,6 m. Chyba kurzu zůstala **3,0°** ve všech variantách, tedy přesně na vnuceném `imubias=3` —
  kurzový bias drift znovu vyrábí rychleji, než ho příčná korekce stahuje.
- **Ověřeno:** build `x64` bez chyb, **807 + 43 testů** prochází (nově `Vychozi_KorekceSeGatujiSoft`).
  Deset dalších záznamů vyrobeno a po analýze smazáno. Nad simulací, **na HW neověřeno**.
- **Rozpracováno / další krok:**
  - **Bezmocná korekce kurzu** je teď na řadě: je to strop celé funkce, ne detail. Naměřeno, že
    kurz zůstává na vnuceném biasu i se zapnutými korekcemi.
  - **Podmínka 3** (strop na kumulovaný nesouhlas s GPS) — se soft gatingem její váha vzrostla.
  - **Podmínka 2** — proměřit v běhu **bez GPS**, tedy s velkým `P`; jen tam má šanci se ukázat.
  - **`sd(z)` na víc scénách** (odbočka, šikmá cesta) — dosud jen syntetická rovná.
  - **`TightAxisAngle` vychýlená ~6,3°** zůstává nedotčená.
- **Podnět autora: „odhadovat chyby jednotlivých senzorů jako stavy v EKF".** Souvisí s tím, že
  dnešní strop je bezmocná korekce kurzu. První námitka byla, že bias kompasu potřebuje absolutní
  referenci kurzu, a tou by byla korelace s mapou — která má vlastní vadu, takže by ten stav mohl
  pojíst chybu korelátoru. **Autor tu námitku zrušil jednou větou:** „IMU vrací absolutní směr
  a GPS při dostatečné rychlosti taky, už z toho musí jít detekovat, že ty reference nesedí."
  Sedělo to, a ukázalo to čtyři věci:
  - `GPSState.Orientation` / `DynamicOrientation` **existuje** a reálné drivery ho plní (`NmeaGps`
    z VTG, `uBloxGps` jako `atan2` z vektoru rychlosti).
  - **Fúze ho nepoužívala vůbec** — mapper z GPS bral jen polohu a rychlost.
  - **Virtuální GPS ho nehlásila vůbec**, takže v simulaci to nešlo ani detekovat. Chyběl vysílač,
    ne detektor.
  - `TelemetryColumns` přitom `theta` / `IMU yaw` / `GPS kurz` už řadí vedle sebe jako jeden typ
    úhlu. Někdo to zamýšlel.
- **Doplněno: virtuální GPS hlásí kurz nad zemí.** Šum se přidává do **příčné složky rychlosti**,
  ne jako konstantní „šum kurzu ve stupních" — kurz je `atan2` z vektoru rychlosti, takže jeho
  nejistota klesá s rychlostí. Naměřeno **12,2° při 0,5 m/s a 3,7° při 3,0 m/s**. Bere se **pravý**
  kurz (ground truth), ne odhad — jinak by to byla kruhová reference, tatáž past jako
  `camerapose=fusion`.
- **Změřeno, že rozpor JDE poznat bez mapy** (`ARBot.Analyze heading`, nový): IMU yaw je od pravdy
  **+2,99°**, GPS kurz **+0,20°** (šum 5,02°), rozpor `IMU − GPS` **+2,87°**. Na rozlišení 3σ stačí
  **~30 vzorků, tedy 6 s jízdy**. A hlavně: **odhad sedí na IMU na 100 %** — kompas kurz
  *definuje*, ne váží.
- **Zapojeno `GPS/heading` do fúze** (varianta A: druhá reference, žádné nové stavy).
  `σ = max(GpsHeadingStd, atan2(GpsCrossTrackStd, v))`, práh na rychlost, přednost má dvouantenový
  kurz vozidla. Jízda vzad je vyloučená — kurz nad zemí je při ní o 180° jinde a rychlost z NMEA je
  bez znaménka.
- **⚠️ A samo NESTAČÍ, a je to změřené.** `GPS/heading` teče (204 měření za běh, všechna přijatá),
  ale chyba kurzu zůstala **2,98°** a odhad na IMU **100 %**. Poměr vah: σ 0,017 rad při 100 Hz
  proti 0,245 rad při 5 Hz = **208× na vzorek × 20× v kadenci ≈ 4 000:1**; i při σ srovnané
  s naměřeným šumem (5,0°) zbývá **~520:1**. **Jádro je v tom, co σ kompasu popisuje** — 0,017 rad
  je jeho krátkodobý šum, ne jeho bias. Filtr proto věří kompasu na 1°, i když se trvale mýlí o 3°,
  a žádné množství nevychýlené ale hlučnější reference to nepřeváží. **Sčítat víc referencí problém
  neřeší; musí se změnit, co ta σ znamená.** Rozbor: [ekf-fusion.md](ekf-fusion.md).
- **Past, která stála hodinu:** `GPSState` nebyl v katalogu zpráv `ARBot.Analyze`, i když `IMUState`
  tam je. `types` hlásilo 225 GPS zpráv, ale `Read` vracel `null` — tvářilo se to jako chybějící
  senzor v simulaci, a málem jsem hledal vadu ve `VirtualGps`, která tam nebyla. Opraveno
  a okomentováno.
- **Ověřeno:** build `x64` bez chyb, **812 + 46 testů** prochází (nově pět testů mapperu na
  `GPS/heading` a tři na kurz virtuální GPS). Nad simulací, **na HW neověřeno**.
- **Varianta B (bias senzorů jako stavy EKF) zapsána jako otevřený úkol — s gatem „nejdřív potvrdit
  na HW".** Autorovo rozhodnutí, a je správné: ten 3° bias kompasu **vnutil člověk** parametrem
  `imubias=3`, takže jestli ho skutečný VN100 v téhle montáži má, je empirická otázka o tom železe.
  Když ne, je celý úkol zbytečná složitost ve stavovém vektoru, na kterém visí všechno ostatní.
  Zadání i postup měření: [ekf-fusion.md](ekf-fusion.md).
- **Kvůli tomu gatu doděláno, aby přístroj fungoval i BEZ ground truth** — tedy na zařízení, kde
  pravda neexistuje. `heading` pak tiskne rozpor `IMU yaw − GPS kurz`: střední hodnotu, šum a kolik
  vzorků je potřeba na 3σ. Pravdu k tomu nikdo nepotřebuje, stačí dvě nezávislé absolutní referencie.
  Bez téhle úpravy by report na HW skončil hned první větou — a to je právě ten běh, pro který má
  smysl. **Podmínka pořízení: smyčka nebo aspoň dva různé kurzy**, protože bias magnetometru se
  s kurzem otáčí (je vázaný na tělo), zatímco chyba v převodu rámců ne (je vázaná na svět) — bez
  otočení se to nerozliší.
- **A ta HW cesta je ověřená proti známé odpovědi**, ne jen napsaná: přepínač `--nogt` zahodí pravdu
  ze simulačního záznamu a pustí tentýž kód, co poběží na zařízení. Ohlásil střední rozpor **2,78°**
  proti vnucenému **2,99°** (shoda do 0,2°) a potřebu 29 vzorků = 5,8 s. *Jinak by na HW jel kód,
  který nikdo nikdy neproměřil — a to je přesně ten druh věci, kterou se pak hledá den.*
- **Mise FreeRun hotová.** Autor vybral misi jako další věc (reálné HW zatím nefunguje, takže
  HW-gatované úkoly jsou zaparkované) a vložil před `RobotourMission` jednodušší misi: držet se
  v **pravé polovině** koridoru, překážkám se vyhýbat lokální mapou, **bez mapové navigace**; když
  koridor není, držet kurz. Pro homologaci a přesun mezi stanovišti. Zadání i rozbor:
  [mission-freerun.md](mission-freerun.md).
  - **Klíč k tomu, proč je ta mise malá:** je to **producent mrkve** a šev už existoval —
    `ILocalGoalSink.SetGoal`. Occupancy grid, A\*, odstupy i rychlostní obálka se použily
    **nezměněné**. Navíc `SetGoal` má parametr `corridorWidthM`, na který dosud nikdo nebyl zdrojem;
    FreeRun ho má přirozeně.
  - **Musel se ale vytáhnout `CorridorSource`.** `CorridorLocalizer` mapu **vyžaduje** (výjimka na
    null `RoadNetwork`), ale párování dvou kamer, kompenzace pohybu mezi snímky a `CorridorFinder`
    v něm jsou mapově nezávislé — a FreeRun potřebuje právě je. Duplikovat párování by bylo špatně:
    je to ta nejchytřejší část toho kódu a stála nejvíc měření. Extrakce prošla **bez změny chování**
    (existující testy koridoru zelené bez úpravy).
  - **Naměřeno proti pravdě, dva běhy.** Na `SyntetickyRovny.osm` je osa `y = 0` a šířka 2 m, takže
    pravda říká −0,5 m. Vyšlo **−0,502 / −0,503 m** (poslední čtvrtina běhu −0,503 / −0,505,
    rozptyl ±2 cm), koridor dostupný u **618 z 619** a **578 z 579** cyklů.
  - **Konfigurace: selektor `mission=none|freerun|robotour`**, ne booleovský přepínač — mise se
    vylučují a dvě zapnuté zároveň by si přepisovaly mrkev. Neznámá hodnota **skončí hlášením**, ne
    tichým ignorováním. Jediná ladicí konstanta je lookahead (`freerunlook=`).
  - **Rozhodnutí autora, která formovala návrh:** koridor je *preference* (překážka vyhraje, do
    plánovače se nesahá); odsazení *proporcionální* (`Width/4`, ne pevný odstup od hrany — ten by na
    1m cestě poslal robota vlevo od osy); bez koridoru *hned* držet kurz (ne podržet poslední
    koridor — to je zapsané jako známá léčba, kdyby to cukalo); ukončení jen obsluhou.
  - **`MissionController` se bude jmenovat `RobotourMission`** a dělá se po FreeRunu. Společnou
    abstrakci misí nezavádíme, dokud existuje jedna — až vznikne druhá, teprve se ukáže, co je
    opravdu společné.
  - **Dva profily v `launchSettings.json`** (na autorovu žádost): rovná mapa pro měření proti pravdě
    a `SyntetickyKoridor.osm` jako těžší scéna. Ta druhá je tam schválně — koridor je dostupný jen
    u **53 % cyklů** (281 z 534), takže se protestuje i záložní cesta „drž kurz", a přesnost je o řád
    horší (odchylka p90 0,44 m proti 0,001 m p50 na rovné mapě). Šířka se tam mění 0,78–3,45 m, takže
    se s ní hýbe i požadovaná čára. **Je to jediné místo, kde má smysl ladit lookahead** — na rovné
    mapě je regulační odchylka pod centimetrem. *(Pozn.: `map=` je potřeba i bez mapové navigace,
    protože z ní renderuje virtuální kamera; na HW ne.)*
  - **Vlastní vada, opravená hned:** můj test šumu kurzu virtuální GPS tvrdil *přesný* poměr 6× při
    ~40 vzorcích a navíc sbíral vzorky během rozjezdu, kdy je při nízké rychlosti šum obrovský —
    tedy tatáž chyba „měřit transient", jakou jsem ráno našel u σ. Realizovaný poměr kolísal 2,8–3,3
    a assert byl flaky. Test teď tvrdí **směr** (rychleji je výrazně přesněji); přesnou σ hlídá
    mapper, kde na ní záleží.
- **Odkazy (FreeRun):** `Src/ARBot.Common/Missions/` (nové: `FreeRunMission`, `FreeRunConfig`,
  `FreeRunResult`), `Src/ARBot.Common/Localization/CorridorSource.cs` (nový),
  `Src/ARBot.Common/Logs/FreeRunMsg.cs` (nový), `Src/ARBot.Analyze/FreeRunReport.cs` (nový),
  `CorridorLocalizer.cs`, `ARBotRuntime.cs`, [mission-freerun.md](mission-freerun.md).
- **Odkazy:** `Src/ARBot.Analyze/HeadingReferencesReport.cs` (nový), `RecordFile.cs`,
  `Src/ARBot.Common/Runtime/DefaultMeasurementMapper.cs`, `Src/ARBot.Common/Fusion/FusionConfig.cs`,
  `Src/ARBot.HAL/Devices/GPS/VirtualGps.cs`, `Src/ARBot.HAL/Devices/VirtualSensorOptions.cs`,
  [ekf-fusion.md](ekf-fusion.md), [record-replay.md](record-replay.md).
- **Odkazy (časová korelace):** `Src/ARBot.Analyze/TimeCorrelationReport.cs` (nový), `SigmaReport.cs`,
  `Src/ARBot.Analyze/Program.cs`, `Src/ARBot.Common/Localization/MapCorrelatorConfig.cs`,
  `Src/ARBot/Robot/ARBotRuntime.cs`,
  [map-correlation-localization.md](map-correlation-localization.md), [decisions.md](decisions.md),
  [record-replay.md](record-replay.md).

## 2026-08-24

- **Podnět „RANSAC má méně vážit vzdálené a odlehlé body“ — z třech kandidátů obstál jeden.**
  Otázka přišla z jiné session, autor u ní hned správně odhadl, že problém bude spíš v lineární
  regresi nad inliery ve `CorridorFinder.Fit` než v RANSACu samém. Vážení podle *vzdálenosti* už
  propadlo 23. 8., takže se prověřovaly tři jiné hypotézy — a ta formulace míchá dvě různá
  kritéria: „vzdálený“ (dálka od robotu) a „odlehlý“ (velké rezidum) nejsou totéž.
  - **Přehradlování konsenzuální sady (LO-RANSAC) — potvrzeno, zapnuto.** Sada vznikala proti
    hypotéze ze tří bodů a po proložení se s lepší přímkou už nepřehradlovala. Dvě iterace
    `přelož → přehradluj` srazily chybu šířky proti mapě v **p90 o 8–15 %** na **čtyřech záznamech
    ze čtyř**, bez selekčního efektu (počet přijatých cyklů totožný) a za 0,072 → 0,087 ms na
    dvojici. Nové výchozí `CorridorConfig.RegatePasses = 2`.
  - **Ortogonální regrese (TLS) — zamítnuto.** Vada je skutečná (osová regrese minimalizuje rezidua
    podél osy, hradlování i sigma měří kolmou vzdálenost, a ta osová větev je u ±45° nespojitá), ale
    **numericky bezvýznamná**: chyba šířky o chlup *horší* ve třech ze čtyř záznamů, na sweepu
    35–55° rozdíl nejhorší chyby směru 0,021° vs 0,018°. Při základně řádu metrů a šumu řádu
    centimetrů dají oba estimátory skoro tutéž přímku. Přepínač `FitMode` v kódu zůstal.
  - **Huberova váha na reziduu — zamítnuto, a našla se u toho vada mého vlastního návrhu.** Rezidua
    se normalizují vlastní tolerancí bodu (aby se netrestala dálka), ale hradlování pouští do sady
    jen body pod 1,0 násobku tolerance — takže při `k = 1,5` je Huber **principiálně no-op**. Měření
    to potvrdilo (k nerozeznání od neváženého, 1,4× dražší). Pod 1,0 už zabere, ale `k = 0,4` dalo
    nerovnoběžnost 1,75° místo 3,39° **za cenu 90 přijatých cyklů místo 112** — výměna výtěžku za
    self-konzistenci, na záznamech s mapou žádné zlepšení přesnosti.
- **Nový přístroj `ARBot.Analyze corridorfit`.** `corridor` čte hotové `RoadCorridorMsg` (měří tedy,
  co běželo tehdy), takže se s ním změna estimátoru měřit nedá. `corridorfit` koridor **počítá
  znovu** z metrických bodů, které v záznamu už jsou (`CameraFrame.PathEdges`, formát ≥ 5) — bez
  spouštění aplikace a bez přepočtu z hloubky. Umí i `--synth` proti známé pravdě.
- **Tři metodické věci, které stály čas a platí obecně** (podrobně v
  [map-correlation-localization.md](map-correlation-localization.md)):
  - **Rezidua nejsou přesnost.** Přehradlování rezidua mírně **zhorší** (0,0713 → 0,0720 m) a
    přesnost proti mapě zlepší. Kdyby se ladilo na rezidua, tahle změna by se zamítla.
  - **Méně přijatých při lepší geometrii není zlepšení**, dokud to nepotvrdí nezávislá reference —
    přísnější filtr vybere snadné snímky a self-konzistenční čísla se zlepší „sama“.
  - **Poolované percentily lžou.** Přes všechna opakování ukazovaly u přehradlování na syntetice
    „−12 % chyby směru“; po rozpadu na jednotlivá opakování se rozpětí překryla a zbylo nic.
    Syntetika navíc vůbec nediskriminovala (práh 3σ pustí prakticky vše, 300/300 `Ok`) — rozdíly
    se objevily až nad záznamem.
- **Gate rovnoběžnosti: prošetřeno, zůstává jak je — ale zjistilo se, že `20260822-100403` je
  vychýlený benchmark.** Autor se ptal, jestli se měření nezahazuje právě na rozšiřujícím se úseku
  syntetického koridoru. Zahazuje: úsek D je násypka 1 m → 3 m na 10 m, hranice se rozbíhají o
  `2·atan(1/10)` = **11,42°** proti prahu 10°, takže se zamítne vždy. Nad `20260822-100403` je to
  pásmo 10–14° celých **51 z 258 cyklů** a má rezidua **0,0376 m proti 0,0778 u přijatých** — nejsou
  to špatná proložení. **Rozhodla ale druhá autorova výhrada: reálné cesty jsou typicky konstantní
  šířky**, takže násypka je vlastnost testovací mapy, ne případ k ladění. Ověřeno číselně —
  rozšíření 0,25 / 0,5 / 1,0 m na 10 m dá 1,4 / 2,9 / 5,7°, tedy projde s rezervou; zamítne to až
  syntetických 2 m na 10 m. Na cestě konstantní šířky je navíc nerovnoběžnost **čistý signál kvality
  proložení** (konstantní úseky dávají p50 1,0–2,4°, práh 10° je volná pojistka), takže gate dělá
  přesně to, co má. **Můj předchozí návrh gate uvolnit beru zpět** — dokumentace opravena, aby
  příští sezení nešlo po slepé stopě.
  - **Co z toho zůstává užitečné:** 20 % cyklů toho záznamu je nemeasurovatelných z důvodu, který
    v realitě nenastane, takže **statistiky nad ním jsou vychýlené** a nemá se používat jako „těžký"
    referenční záznam. Tím padá i otevřená výhrada u `RegatePasses` (zhoršení nerovnoběžnosti
    3,45° → 4,7° bylo měřeno právě tam, a na násypce není nerovnoběžnost metrikou kvality).
  - **Kruhová varianta zapsána jako past:** gatovat proti `RoadAxisMatch.HeadingRelRad` znamená
    gatovat proti odhadnutému kurzu, tedy proti tomu, co má koridor opravovat.
- **Nová testovací mapa `OSM/SyntetickyRovny.osm` — 5× víc měření a 60 s bez jediného zamítnutí.**
  Krok „delší rovná testovací mapa", odložený od 23. 8. Jeden rovný úsek, **160 m, konstantní
  šířka 2,0 m**, žádná křižovatka, žádný slepý konec, žádná změna šířky — takže cokoli, co nad ní
  vyjde jako nerovnoběžnost hranic, je chyba proložení, ne geometrie cesty.
  - **Naměřeno** (70s bezobslužný běh, `selftest=true st_record=true`, záznam `20260824-113019`):
    **921 přijatých koridorů z 962 cyklů (95,7 %)**, z toho **0–60 s je 100 % Ok** (822 cyklů, ani
    jeden zamítnutý). Chyba šířky proti mapě p50 **0,002 m** (p90 0,007), příčný nesouhlas p50
    **0,001 m**, nerovnoběžnost p50 **0,086°**, rezidua 0,027 m, inlierů ~267/270. Proti staré mapě
    (178 měření za 40 s, nerovnoběžnost p50 1,0–2,4°) je to 5× víc měření, nerovnoběžnost o řád níž
    a hlavně **statistika, která není vybíraná**. Záznam navíc nese `GroundTruthMsg`, takže je vidět
    i skutečná chyba lokalizace: poloha p50 0,074 m, kurz p50 0,119°.
  - **Netriviální věc, kterou to odhalilo:** robot startuje ve **středu obálky uzlů** — počátek
    lokální ENU roviny zakládá `ARBotRuntime.BuildOriginFromMap` jako střed bounding boxu sítě.
    Z mapy dlouhé *L* je tedy ve směru jízdy k dispozici jen *L/2*. První verze byla 80 m a robot
    vždy dojel přesně na 40 m a otočil se — což vypadalo jako vada navigace, ale byl to korektní
    příjezd do cíle. Pravidlo pro další mapy: na *N* sekund čisté jízdy při rychlosti *v* je potřeba
    cesta dlouhá `2·(N·v + 10 m)` (těch 10 m je dohled kamery za konec).
  - **Dvojnice `OSM/SyntetickyRovnyPosunuty.osm` je TUHÁ translace** (+0,60 m východ, −0,40 m sever)
    pro `visionmap=`. Tím se **zavírá otevřený bod z 20. 8.**: `SyntetickyKoridorPosunuty.osm` má
    posun náhodný per uzel, takže `MapCorrelator` nad ním nemá jednu správnou odpověď. Tady ji má:
    korelace musí najít `(dx, dy) = (−0,60, +0,40) m, φ = 0`. To je falsifikovatelná předpověď.
  - **Mapy jsou hlídané testem** (`SyntetickeMapyTests`, 7 testů): že je cesta přesně rovná,
    konstantní šířky **i mezi uzly** (přes `RoadScene.IsRoad`, tedy tak, jak ji vidí kamera), že má
    zadanou délku, žádnou křižovatku, a že posunutá dvojnice je od originálu **tímtéž vektorem
    u všech uzlů**. Souřadnice se čtou přes `OsmXmlReader` + `GeoReference`, ne ručním přepočtem.
    Mapa je měřicí přístroj, takže si zaslouží hlídání jako kód — obě vlastnosti se u staré mapy
    nedodržely a stálo to práci.
  - Souřadnice spočítány přes `GeoReference.ToLLA` na 9 desetinných míst (zpětný převod
    zaokrouhlených hodnot sedí na **0,05 mm**; při 8 místech by to bylo 0,53 mm).
  - Přidány profily v `launchSettings.json` a časová pásma v `ARBot.Analyze corridor` se už berou
    **z délky záznamu** — bylo tam natvrdo 40 s, takže se u 70s jízdy posledních 30 s netisklo,
    a právě tam koridor propadal.
- **Přeměření estimátorů nad novou mapou: rozdíl je NULOVÝ, a odhalilo to +18 mm chybu šířky.**
  Nová mapa umožnila zpřesnit i referenci: dosud se přesnost šířky měřila proti
  `RoadCorridorMsg.MapWidth`, což **není šířka z mapy**, ale výstup `RoadWidthFilter.Estimate` —
  filtr, který se z měření **učí**. Nad rovnou mapou je šířka známá (2,000 m) a osa je `y = 0`, takže
  `corridorfit --truewidth=2.0 --axisy=0` měří **proti pravdě** (příčně a kurz proti
  `GroundTruthMsg`; kamery renderují z ground truth, takže chyba proti pravdě je chyba *měření*).
  - **Všech šest variant estimátoru vyšlo bit za bit stejně** (Ok 921, |šířka−pravda| 0,0176 /
    0,0238 m, |příčně−pravda| 0,0030 / 0,0055 m, |kurz−pravda| 0,079°). Není to vada nástroje —
    s `--huberk=0.25` se čísla pohnou. Mechanismus: **inlierů 270 při 265–270 bodech**, takže inliery
    jsou *všechny* body, konsenzuální krok je no-op a každá varianta se redukuje na „prolož přímku
    všemi body". Ze stejného důvodu **zmizel nedeterminismus RANSACu** (`Ok` 921–921 přes
    12 opakování) — disciplína „12 opakování" je potřeba jen na těžkých datech.
  - **Tím se oslabuje podpora pro `RegatePasses = 2`**, kterou jsem dopoledne zapsal: jeho jediné
    příznivé měření (−8 až −15 % v chvostu) bylo proti tomu **filtru**, tedy proti mírně kruhové
    referenci. Necháno zapnuté — koncepčně správnější algoritmus, na čistých datech neškodí a stojí
    ~0 — ale v `CorridorConfig` i dokumentaci je teď napsané, že podložené to tak není.
  - **Nový nález: šířka má systematickou odchylku +18 mm** (měřeno 2,018 m proti pravdě 2,000).
    Proti filtru přitom vycházelo 0,002 m, takže **filtr tu odchylku schoval devítinásobně** —
    přesně ta kruhovost, teď vyčíslená. Příčná poloha a kurz jsou naopak v pořádku: 3,0 mm a 0,079°.
  - ~~**Negativní zjištění:** hlučnější proložení se simulačními parametry nevyrobí.~~ **Neplatí** —
    ty parametry se vůbec neuplatňovaly, viz záznam o `VirtualHWOptions.Scene` níž. Sweep šumu je
    potřeba zopakovat; o jeho vlivu na rezidua se zatím neví nic.
- **Těch +18 mm dohledáno: nejmenší kvadráty sledují průměr, medián sedí správně.** Nový analyzátor
  `ARBot.Analyze edgebias` převede každý hranový bod přes ground truth pózu do ENU a porovná ho se
  známým okrajem `y = ±1,0 m` (256 302 bodů).
  - **Surové body chybu nemají**: součet mediánů −0,9 mm, tedy implikovaná šířka 1,999 m. Ale
    rozdělení je **zešikmené** (p10 −0,011, p90 +0,046, dlouhý chvost *ven* z cesty), takže součet
    **průměrů** je **+13,3 mm** — a proložení nejmenšími kvadráty sleduje průměr, ne medián. Zbytek
    k +18 mm dodá hradlování, které ustřihne vnitřní chvost. Proto se to dřív nenašlo: měřilo se
    mediánem („medián sedí na okraji v každé vzdálenosti", 23. 8.) a to platí — proložení ale medián
    nepoužívá.
  - **Ověřeno opravou.** Huber s měřítkem z **MAD** (ne z tolerance): chyba šířky proti pravdě
    0,0176 → **0,0061 m** (−65 %), p90 0,0238 → **0,0098** (−59 %), kurz 0,079 → 0,072°, a přijatých
    cyklů o 4 **víc** (žádný selekční efekt). Replikuje se nad starou mapou: `104759` 0,0369 →
    **0,0231** m a nerovnoběžnost 2,40° → **1,07°**; `105031` 0,0072 → **0,0046** m. Tři záznamy ze
    dvou map. Cena 0,087 → 0,302 ms na dvojici.
  - **Proč původní Huber nezabral — moje chyba v návrhu z rána.** Normalizoval rezidua **tolerancí**
    inlieru, a ta je záměrně volná (na 5 m 0,85 m), takže centimetrová rezidua v jejích jednotkách
    vyjdou ~0,05 — hluboko pod jakýmkoli `k`, váha nikdy nezabere. Odtud nový přepínač
    `CorridorConfig.HuberUsesTolerance`. Mechanismus fixuje test
    `ZesikmenySum_vychyliNejmensiKvadraty_aleNeHuberSMAD` (LS 11,6 mm, Huber s tolerancí 11,6 mm,
    Huber s MAD 0,7 mm).
  - **A zase totéž poučení:** rezidua se přitom **zhoršila** (0,0271 → 0,0280), zatímco přesnost se
    ztrojnásobila. Kdo ladí na rezidua, tuhle opravu zamítne.
  - **Nezapnuto** — `FitMode` zůstává `LeastSquares`. Není to o ceně (0,3 ms je ~0,2 % jádra při
    7 Hz), ale o tom, že je to změna aktivního estimátoru na základě tří záznamů z jednoho
    simulátoru. Čeká na rozhodnutí.
- **Dotažení: proložení, které cílí medián (L1), je výrazně nejlepší.** Autorova otázka „nebylo by
  tedy lepší použít proložení, které respektuje medián?" — ano, a měřením o hodně. Huberova váha má
  v chvostu vliv **omezený, ale nenulový** (`k·s/|r|`), takže jednostranný chvost pořád tahá; proto
  u ní zbylo 6 mm. Přidány `LineFitMode.OrthogonalL1` (IRLS s vahou `1/|r|`, tedy minimalizace
  součtu absolutních odchylek) a `OrthogonalTukey` (redescendující, chvost utne úplně).
  - **Proti pravdě** (`20260824-113019`): vychýlení šířky LS **+17,6 mm** → Huber MAD +6,1 →
    **L1 +1,4 mm** (−92 %). A proti učebnicové intuici **klesl i rozptyl** (0,0111 → 0,0029), takže
    to není výměna vychýlení za rozptyl — u zešikmeného těžkochvostého šumu je L1 lepší v obojím.
    Příčná poloha 3,0 → **0,8 mm**, kurz 0,079 → 0,069°, nerovnoběžnost 0,082 → 0,064°, přijatých
    o 5 víc. Cena 0,14 → 0,66 ms na dvojici (~0,5 % jádra při 7 Hz).
  - **Zbytek 1,4 mm je předpovězený:** mediány odchylek bodů jsou −1,8 a +0,9 mm, součet −0,9 mm,
    takže dokonalé mediánové proložení má skončit ~0,9 mm od pravdy. Mechanismus je tím uzavřený
    kvantitativně.
  - **Tukey není lepší** — vychýlení o chlup nižší (0,9 mm), ale utne chvost úplně, takže stojí na
    méně bodech a je nestabilnější: rozptyl 0,0056 proti 0,0029 a nerovnoběžnost 0,113° proti 0,064°.
    Pro tenhle šum je Huber příliš mírný a Tukey příliš tvrdý; L1 je mezi nimi správně.
  - **Nad starými záznamy vypadá L1 „horší"**, ale referencí je tam filtr šířky, který se to
    vychýlení naučil — opravený estimátor se s ním musí rozejít právě o těch ~18 mm, a přesně to se
    stalo. Rozptyl je i tam u L1 nejmenší z celé sady.
  - Test `L1_cili_median_ne_prumer`: na sadě, kde je průměr odchylek 14 mm a medián 0, dá LS 15,5 mm
    a L1 **0,0 mm**.
- **🐞 Nalezena a opravena vada: celá scéna simulace byla z UI i z příkazové řádky MRTVÁ.**
  Autor hlásil, že sjízdnost nevidí trávu — nejdřív při 1 m, pak ani při 0,15 m, ani při 0,25 m.
  Tři moje hypotézy padly (tráva nad výškou kamery, fit referenční roviny prokládaný trávou,
  nativní SIMD transform); u druhé mě autor správně zastavil, že si mechanismus domýšlím —
  měření pak ukázalo, že do fitu jde 591 buněk z cesty proti 162 z trávy, tedy cesta dominuje.
  - **Skutečná příčina:** `VirtualHWOptions.Scene` měla výchozí `new SyntheticSceneOptions()`, takže
    `options.Scene ?? VirtualScene` v `ARBotHW.SetVirtualHW` **nikdy** nespadl na sdílenou instanci.
    Kamery renderovaly s výchozí scénou, zatímco `grassheight=` / `grassrough=` / `depthnoise=` se
    tiše zapisovaly do `ARBotHW.VirtualScene`, ze kterého nikdo nerenderoval. Parser přitom hodnotu
    přijal a vypsal, takže to vypadalo funkčně. `Sensors` tu vadu nemá (výchozí hodnotu nemá), proto
    prokluz kol a biasy IMU z panelu fungovaly.
  - **Jak se to našlo:** až měřením toho, co v běhu skutečně vzniklo. Nový `ARBot.Analyze grid` čte
    polární grid **serializovaný ve snímcích**, tedy přesně to, co vidělo UI. Buňky v trávě měly
    `MeanZ` p50 **−0,001 m** při nastavené trávě 0,25 m — což vyloučilo klasifikaci a ukázalo výš,
    do renderu. Po opravě `MeanZ` **0,247 m** a v trávě **90 163 `Obstacle` proti 456 `Free`**
    (dřív 547 proti 120 501).
  - **Poučení, které stálo nejvíc:** tři hypotézy jsem postavil na úvaze a všechny byly špatné.
    Rozhodlo teprve měření *výstupu běžící aplikace*, ne knihovny — moje testy celou dobu procházely,
    protože renderer si options berou přímo a tu vadu v zapojení minou.
  - `SetVirtualHW` teď vypisuje, **s čím se opravdu renderuje** (sdílená vs. vlastní instance
    + efektivní hodnoty), aby taková regrese byla vidět hned. Unit test nejde — na `ARBot.csproj`
    neodkazuje žádný testovací projekt.
- **Opraveno taky: `RenderColor` se choval, jako by tráva byla papír bez výšky.** Na podnět autora
  („za vysokou trávou se může schovat sjízdná cesta") — protínal jen rovinu vozovky `z = 0`, takže
  vyvýšená tráva **nezakrývala cestu za sebou** a `grassheight=` neměla na vizuální cestu
  (probability → `PathEdges` → koridor) žádný vliv. Teď používá tentýž `Trace` jako hloubka (obě
  roviny včetně svislé stěny), jen bez omezení dosahu — barevná kamera vidí až k horizontu.
  Na křižovatce je zaclonění odbočky vidět na snímku [grass-occlusion.png](media/grass-occlusion.png).
  - **Cena: 2,2× pomalejší render** (89 → 40 snímků za 15 s). Proto je pro `grassheight=0` **a**
    `grassrough=0` rychlá cesta s jedním průsečíkem, ekvivalentní původnímu kódu — výchozí stav
    nestojí nic navíc (136 snímků za 15 s), platí jen ten, kdo trávu zvedne.
  - **Past při psaní testu:** na rovné cestě zaclonit nelze (paprsek podél osy trávu nikdy nemine)
    a tráva musí být **pod** úrovní kamery. Test proto staví robota 4 m vedle 2m cesty; první verze
    testu selhala právě na tomhle (128 pixelů vozovky → 0 až po opravě geometrie).
  - **Opravena i ta hláška** „Scéna je dokonalá rovina" — počítala se jen ze šumu hloubky a drsnosti,
    takže tvrdila „dokonalá rovina" i při metr vysoké trávě. Není to kosmetika: při vyvýšené trávě
    **není** zpětná projekce hranic exaktní, protože hraniční pixel může trefit svislou stěnu trávy
    místo okraje vozovky. Opraveno na obou místech (banner v panelu `IsIdealPlane` i `Trace` z
    `ApplySceneParams`, kde je nově i druhá varianta hlášky „vozovka rovná, ale tráva vyvýšená"),
    plus `OnGrassHeightMChanged` teď banner přepočítá — dřív se při změně výšky neaktualizoval.
    Stejné tvrzení opraveno i v komentářích u `ARBotHW.VirtualScene` a v `virtual-hw.md`.
  - **Vizuální potvrzení celého řetězu:** [grass-traversability.png](media/grass-traversability.png)
    — robot-centrický pohled s trávou 0,40 m: tráva po obou stranách červená (překážka), koridor
    cesty zelený (sjízdný). Přesně to, co autor od `grassheight=` čekal a co půl dne nešlo.
- **Vliv šumu scény doměřen — a vysvětluje to těch +18 mm.** Sweep nad `SyntetickyRovny.osm` proti
  pravdě (`--truewidth=2.0 --axisy=0`), 30s běhy, tráva v rovině. Rezidua p50 / znaménkové vychýlení
  šířky u LS / u L1:
  - `0 / 0` → 0,0093 m, **−0,0017**, −0,0005
  - `0,003 / 0,03` (výchozí) → 0,0269 m, **+0,0170**, +0,0012
  - `0,02 / 0,03` → 0,0296 m, +0,0166, +0,0098
  - `0,003 / 0,12` → 0,0856 m, **+0,0542**, **+0,0009**
  - `0,02 / 0,12` → 0,0866 m, +0,0549, +0,0143
  - **Drsnost trávy je dominantní, šum hloubky téměř nic.** `depthnoise` 6,7× nahoru změní rezidua
    z 0,0269 na 0,0296; `grassrough` 4× nahoru je vyhodí na 0,0856. Podlaha přesnosti koridoru je
    tedy daná **tvarem okraje trávy**, ne hloubkovým senzorem.
  - **Vychýlení šířky je způsobené drsností a škáluje s ní** (−1,7 / +17,0 / +54,2 mm), šum hloubky
    na něj nemá vliv. Tím se uzavírá kauzální řetěz z dopoledne: drsná tráva → zešikmené rozdělení
    odchylek → LS sleduje průměr → šířka větší. **Bez šumu je vychýlení −1,7 mm**, takže v geometrii
    samotné žádné není.
  - **L1 to sráží tím víc, čím je hůř:** +54,2 → **+0,9 mm** (60×), nerovnoběžnost 0,427° → 0,068°.
    Jediné, co neopraví, je šum hloubky — ten je symetrický, tedy to není zešikmení; při
    `depthnoise=0.02` vychýlení L1 stoupne na +9,8 až +14,3 mm.
  - **Důsledek:** ono „+18 mm" je **velikost artefaktu simulace** při výchozí drsnosti, ne předpověď
    pro HW. Přenáší se mechanismus a léčba, ne to číslo. Argument pro `OrthogonalL1` je tím ale
    výrazně silnější — při realistické drsnosti je to rozdíl 54 mm vs 1 mm.
  - **Vedlejší efekt mé opravy `RenderColor`:** se zapnutou drsností jde barva pomalejší dvourovinnou
    cestou, takže běh dá ~350–370 dvojic proti 560 při nulovém šumu. Rychlá cesta se uplatní jen při
    `grassheight=0` **a** `grassrough=0`.
- **Rozpracováno / další krok:**
  - **Rozhodnout o `FitMode = OrthogonalL1`** (vychýlení šířky −92 %, rozptyl −74 %, příčně −73 %,
    a všechno ostatní taky lepší). Nezapnuto — je to změna aktivního estimátoru podložená jedním
    simulátorem; skutečná hranice trávy se může chovat jinak. `OrthogonalHuber` +
    `HuberUsesTolerance = false` je slabší varianta téhož.
  - ~~**Odkud je zešikmení** hranových odchylek~~ — **dohledáno**: z **drsnosti trávy**, vychýlení
    s ní škáluje a bez šumu je nulové. Zbývá jen to, jestli se skutečná tráva chová stejně.
  - ~~**Doměřit `RegatePasses`**~~ — **doměřeno a vráceno na 0.** Nad hlučnými daty
    (`grassrough=0.12`, rezidua 0,0853 m), tedy přesně tam, kde mělo smysl mít, je to **no-op**:
    LS vychýlení 0,0544 vs 0,0544, L1 0,0010 vs 0,0010, Tukey 0,0016 vs 0,0016. A je jasné proč —
    práh inlieru `0,10 + 0,15·r` je **10× volnější než rezidua** (na 5 m 0,85 vs 0,085 m), takže
    hradlování nemá co vyloučit a sada je vždy 266 z ~270 bodů. Zabralo by to jen při hrubých
    outlierech nebo po utažení prahu. **Moje dopolední zapnutí bylo chybné** — stálo na měření proti
    filtru šířky, tedy na kruhové referenci. Přepínač v kódu zůstává.
  - **Přehradlování je podložené na konstantních úsecích** (čtyři záznamy, šířka z mapy 2,00 m).
    Původní výhrada — zhoršení nerovnoběžnosti nad `20260822-100403` — padá: ten záznam je vychýlený
    násypkou a na násypce není nerovnoběžnost metrikou kvality. Doměřit to na **konstantním, ale
    skutečně těžkém** záznamu (dropouty, stín, tráva) s mapovou referencí zůstává otevřené.
  - Zůstávají priority z 23. 8.: **delší rovná testovací mapa** a tři podmínky, než se korekce
    pustí naostro. `corridor=` i `mapcorr=` jsou pořád vypnuté.
- **Ověřeno:** `dotnet build Src/ARBot.slnx -p:Platform=x64` bez chyb, **783 testů prošlo** (nově
  `LineFitTests`, 9 testů, plus tři testy přehradlování v `CorridorFinderTests`). Vše měřeno nad
  záznamy, **na HW neověřeno** (a nemá to tam co změnit — koridor je vypnutý).
- **Odkazy:** `Src/ARBot.Common/Common/LineFit.cs` (nový),
  `Src/ARBot.Common/Localization/CorridorFinder.cs`, `CorridorConfig.cs`,
  `Src/ARBot.Analyze/CorridorFitReport.cs` (nový),
  [map-correlation-localization.md](map-correlation-localization.md),
  [record-replay.md](record-replay.md).

## 2026-08-23

- **Hranice se kreslily jednou pózou pro obě kamery — a stálo to až 2 m.** Autor se ptal, proč
  kreslený koridor nesedí s lokální mapou. Odpověď měla tři části a jen jedna z nich byla vada.
  - **Vada:** vrstva promítala *všechno* „poslední známou" pózou a čas snímku (`Ts`) používala
    jen k vyřazení zastaralé kamery. Kamery přitom nejsou svázané a jejich snímky jsou až 400 ms
    od sebe. Naměřeno (pózy dohledané z `RobotStateMsg`, tedy **podhodnoceně**): posun mezi pózami
    obou kamer p50 0,037 m, ale rozdíl **kurzu** p90 3,2° a max 12,3° — a kurz se s dálkou násobí,
    takže na dosahu proložení 8 m dělá chyba kreslení **p50 0,15 m, p90 0,61 m, max 2,03 m**.
  - **Ne vada, ale past:** vrstva promítala **ground truth**, kdykoli byla k dispozici, zatímco
    occupancy grid se plní **odhadem z fúze**. Ty dvě vrstvy se tedy nemohly krýt ani principiálně,
    a na reálném robotu by se to chovalo jinak než na virtuálu. Autorův návrh (EKF podle razítka
    a pózu do zprávy) tohle řeší v obojím — ground truth zůstává jako volitelný přepínač.
  - **Ne vada, ale mez:** hraniční body jdou zpětnou projekcí přes **měřenou hloubku**, semantický
    kanál gridu dopředu na **rovinu země**. Dvě různé geometrie; splynou až s `depthnoise=0`.
  - **Seek rozhodl, kam póza patří.** Autor upozornil, že po seeku může být problém dohledat
    zprávy, které k sobě patří — a je to horší, než to znělo: rekonstrukce stavu dodá poslední
    zprávu pro každý klíč `(MsgName, Name)`, tedy dva snímky s **různými časy**, ale jen **jednu**
    `RoadCorridorMsg` a jeden `RobotStateMsg`. Párování podle razítka je tím strukturálně nemožné
    a historie póz ve view taky (není z čeho interpolovat). A runtime pole nestačí: nalezené rámce
    se čtou náhodně z offsetu a emitují přímo na `Stream`, takže neprojdou zpracováním. **Póza tedy
    musí být serializovaná ve zprávě.**
  - **Hotovo:** `CameraFrame` verze 6 (`PoseAtCaptureX/Y/Theta` + `HasPose`), `RoadCorridorMsg`
    verze 5 (táž trojice), lambda `ICamera.EstimatedPoseAt` pro **obě** kamery (autorův návrh —
    `VirtualCamera` už takovou lambdu měla, jen renderovací), World vrstva promítá per snímek,
    přepínač „Hranice ze skutečné pózy". Plus CLI `depthnoise=` / `grassrough=` / `grassheight=`
    a tytéž tři posuvníky v panelu *Virtuální senzory* (platí hned, renderer čte tutéž instanci).
  - **Dvě lambdy, ne jedna** — a to je podstatné: `camerapose=` je **renderovací** póza (výchozí
    ground truth), `EstimatedPoseAt` je **metadatum** a vždy odhad z fúze. Kdyby se to slilo,
    stampovala by se na virtuálu skutečnost a na reálu odhad.
  - **Odmítnuté kroky, ať se nezkouší znovu:** *vyřadit hloubku z integrátoru* — hranice v mapě je
    už dnes čistě semantická (z 35 097 blokovaných buněk blokuje geometrie **0**, všech 65 přechodů
    `Free↔Blocked` je semantických), a navíc `Free` vyžaduje **oba** kanály pod prahem, takže bez
    geometrie by robot neměl po čem jet (na to přišel autor). *Párování zpráv podle razítka*
    a *historie póz ve view* — obojí zabíjí seek.
  - **Ověřeno:** build celého řešení pod `x64`, testy 782 (Common) + 43 (HAL) zelené; nové testy na
    stampování pózy (5), serializaci (3) a nesení pózy u zamítnutého cyklu (2). **Běh aplikace
    ověřený není** — plumbing je pokrytý testy, ale nový záznam s verzí 6 jsem nepořídil.
  - **Odkazy:** [virtual-hw.md](virtual-hw.md#póza-v-metadatech-snímku--jiná-lambda-než-renderovací-23-8-2026),
    [record-replay.md](record-replay.md#seek-určuje-kde-smí-póza-být-23-8-2026),
    [world-view.md](world-view.md#vrstva-hranice-cesty-póza-z-každého-snímku-23-8-2026).

- **Šířkový nesouhlas: žádná regrese — měřilo se proti filtru, ne proti mapě.** První bod
  rozcestníku vyřešen, a vyšel jinak, než jak byl zapsán.
  - **Kamera proti mapě souhlasí na centimetry.** První přijaté měření na každé cestě je jediné,
    kde `MapWidth` je opravdu mapová hodnota (dál už je to filtr): way 105 mapa 2,000 / kamera
    1,971; way 103 1,000 / 0,993; way 104 1,482 / **1,489**. Šířku tedy kamera měří správně.
  - **Celý nesouhlas je z jedné cesty.** `way 104` dala \|šířka\| p50 **0,266 m** (90 měření),
    `way 103` 0,043 a `way 105` 0,030. Na way 104 se koridor **skutečně rozšiřuje** (měřená šířka
    roste monotónně 1,489 → 3,049 m): šířka uzlu je v `GraphBuilder` **maximum** ze šířek okolních
    cest, takže na styku 1m a 3m cesty se úzká cesta rozevírá. Render i mapová strana to
    interpolují stejně, proto souhlasí — jenže **filtr** (`α = 0,05`) za rampou trvale zaostává
    o `Δ/α`, tady 0,35 m, a naposled naměřeno 0,347 m. Zapsáno jako test
    `NaRozsirujiciSeCeste_filtrTrvaleZaostava`.
  - **Proč to mezi běhy skočilo:** změnil se jen **podíl** cyklů uvnitř toho rozevření —
    33/159 (21 %) proti 90/178 (51 %). Oba běhy měly okno 400 ms i kompenzaci pohybu; lišila se
    rychlost kamer (6,8 vs 10 Hz).
  - **Dvě slepé uličky vyvráceny**, ať se nezkouší znovu: *cena širšího okna* — trend jde naopak
    (0–20 ms: 0,213 m, 200–300 ms: 0,014 m) a zlom u 120 ms je ostrý, tedy podpis zavádějící
    proměnné (fáze kamer se přes běh posouvá, takže pásma rozestupu jsou pásma místa na trase);
    *chyba `Reproject`* — pak by chyba s rozestupem rostla, a pásmo 0–20 ms se nekompenzuje vůbec
    a je stejně špatné jako kompenzovaná.
  - **Menší, než to vypadalo:** šířkový nesouhlas slouží jen jako gate, do fúze nejde — chyba
    polohy zůstala p50 0,027 m. Zaostání filtru jen ukrajuje z rozpočtu gate.
  - **Opraveno i pojmenování:** `RoadCorridorMsg.WidthDisagreement` a `CorridorFix` tvrdily
    „kamera minus mapa"; je to kamera minus **filtr**. Přesně tohle to číslo dva dny mystifikovalo.
  - **Poučení, které stojí za víc než ten nález:** osm běhů téže konfigurace z téhož dopoledne
    dalo \|šířka\| p50 v rozsahu **0,028–0,259 m**. Rozptyl mezi běhy byl větší než rozdíl, který
    se zkoumal — jedno číslo z jednoho běhu tady nerozhoduje o ničem.
  - **Odkazy:** [map-correlation-localization.md](map-correlation-localization.md#šířkový-nesouhlas-byl-zaostávání-filtru-ne-regrese-23-8-2026).

- **Analyzátory záznamu jsou od teď v repozitáři** (`Src/ARBot.Analyze`, v `ARBot.slnx` pro `x64`).
  Předchozí sezení je psalo ve scratchpadu a zapsalo do devlogu „recept", jak je postavit znovu —
  což je přiznání, že to bylo špatně: pravidlo „vše v repozitáři" platí i na měřicí nástroje.
  U `RANSAC`u, který je nedeterministický, je opakovatelnost měření podmínka, ne komfort.
  - `corridor` = rozbor hranové lokalizace (důvody, přesnost, rozpad po rychlosti, po čase na
    trase, po OSM cestě a po párovacím rozestupu), `dump` = CSV řádek za cyklus, `types` = co
    záznam obsahuje.
  - `RecordFile` drží to, co na čtení záznamu není zřejmé: **čte se přes index** (sekvenční
    `Read()` skončí na prvním `CameraFrame`, protože neznámá zpráva vrátí `null`, ale stream se
    už posunul) a **katalog musí `CameraFrame` doregistrovat** (`CommonDefaults()` ho nemá).
    Index navíc nese jméno kamery i čas pořízení, takže **párování snímků jde zrekonstruovat**
    bez čtení gigabajtů obrazu — na tom stojí celý rozpad podle rozestupu.
  - **Odkazy:** [record-replay.md](record-replay.md#offline-analýza-záznamu-arbotanalyze).

- **Kamery jely 6,8 Hz místo 30, protože 71 % času generovaly šum.** Autor si vyžádal prozkoumat
  pomalost snímků — a číslo bylo překvapivě jednoznačné.
  - **Měření jednoho snímku** (hloubka 480×270 + barva 640×480): vše zapnuto **93 ms**, bez
    barevného šumu 37 ms, **bez veškerého šumu 27 ms**. Šum tedy stál 66 z 93 ms. Největší
    položkou barevný šum — volá se **třikrát na pixel**, celkem ~1,5 M normálních vzorků na snímek.
  - **`DeterministicNoise.Gaussian` počítal Box–Mullera ze dvou hashů** (8× `Mix` + `Log` + `Sqrt`
    + `Cos`) = **38 ns na vzorek**. Nahrazeno **kvantilovou tabulkou** (prvek *i* = inverzní
    distribuční funkce v (i+0,5)/N, Acklam, staví se jednou při startu): jeden hash + čtení z pole.
    4096 položek = 16 kB kvůli L1 — s 65536 (256 kB) to bylo 12 ns místo 7 kvůli výpadkům cache.
  - **Výsledek:** `Gaussian` 38 → **7 ns**, snímek 93 → **51 ms**, kamery **6,8 → 10,0 Hz**.
    Na hranové lokalizaci (táž 40s trasa): `NoPair` **20 → 1**, přijatých měření **159 → 178**,
    chyba polohy p50 0,046 → **0,036 m**, chyba kurzu 0,40 → **0,23°**.
  - **Pozor:** `Gaussian` vrací jiné hodnoty než dřív (jiná realizace téhož rozdělení), takže
    starší záznamy mají jiný šum. Vlastnost, na které záleží — čistá funkce vstupů — platí dál.
  - **Slepá ulička, kterou stojí za to zaznamenat:** nejdřív jsem podezíral `RoadScene.IsRoad`
    (101 ns/volání, 2× na pixel). Zmenšení buňky mřížky ho zlevnilo skoro na polovinu, ale render
    se **vůbec nezměnil** — extrapolace „2 volání × 101 ns = 88 ms" byla špatně, protože paprsky
    nad horizontem se dotazu vůbec nedočkají. Mřížka vrácena na 10 m.
  - **Zbývá:** ani 10 Hz není 30; render bez šumu je pořád 27 ms. Nabízí se paralelizace po řádcích
    (na OrangePI ale bere výkon řídicí smyčce) a líné počítání drsnosti trávy (~7 ms).
  - **Odkazy:** [virtual-hw.md](virtual-hw.md#rychlost-renderu-šum-byl-71--práce-23-8-2026).


- **`NoPair` vyřešen kompenzací pohybu mezi snímky — a měření se ztrojnásobilo.** Autor zkusil
  léčit 56% `NoPair` oknem 500 ms: *„v cca 50 % případů nepřijdou snímky do 60 ms, to je
  nepoužitelný"*. Měření ukázalo, že příčina je jinde.
  - **Snímky jsou blízko sebe:** k *nejbližšímu* snímku druhé kamery je p50 **21 ms**, max 136 ms,
    do 60 ms se vejde 86 %. Jenže `TryPair` se dívá **jen dozadu** (`lastByCamera`), takže
    rozhoduje rozestup k *předchozímu* snímku — při periodě 147 ms a náhodné fázi rovnoměrně
    0–147 ms, tedy do 60 ms jen ~40 %. Odtud těch 56 %.
  - **Širší okno samo je past:** při 1,2 m/s a 400 ms je to 0,48 m posunu mezi snímky, takže by se
    nerovnoběžnost vyrobila z ničeho — přesně ta veličina, kterou zkoumáme.
  - **`CorridorLocalizer.Reproject`** převede body druhé kamery do rámce aktuálního snímku podle
    **rozdílu** obou póz. Vstupuje jen relativní pohyb za desetiny sekundy (prakticky odometrie),
    takže měření zůstává nezávislé na chybě lokalizace. Tři testy (stojící světový bod, identita
    při stejné póze, tam a zpět).
  - **Výsledek** (táž 40s trasa): `NoPair` 260 → **20**, `Ok` 76 → **159** (16 % → 55 % cyklů),
    a `NotParallel` **kleslo** 110 → 81 — dvojice jsou po přepočtu konzistentnější. Šířka 1,98 m
    proti mapovým 1,98, příčný nesouhlas 0,010 m.
  - **Vedlejší nález, neřešeno:** kamery dodávají jen **6,8 Hz**, ačkoli `VirtualCameraOptions`
    říká 30 Hz. Na plný takt by byl rozestup ≤ 17 ms a párování by nebyl problém vůbec.
  - **Pád vrstvy hranic při přehrávání — odloženo jako nereprodukovatelné.** Diagnostika doplněná
    do `catch` dala v okamžiku pádu `featur=395 null=0 bezExtentu=0 nekonecnych=0`, takže obsahem
    featur to není. Tytéž featury z téhož záznamu prohnané **skutečným Mapsui** offline: 322 cyklů,
    nula pádů — takže ani daty. Rozbor IL `GetExtent` (74 B) ukazuje **jediné nechráněné
    dereferencování — argument**; ten přichází z `MemoryLayer._localFeatures`, kam se zapisuje jen
    výsledek `ToArray()` a nikdy null. Chování navíc **není deterministické**: na témž místě
    záznamu jednou nastane a jednou ne, a objevilo se i jinde. Vypadá to na **souběh na straně
    Mapsui**. Po dohodě s autorem odloženo; platí pojistka (`try/catch` → vrstva se vypne a důvod
    je v rámečku). Detail: [world-view.md](world-view.md).
  - **Odkazy:** [map-correlation-localization.md](map-correlation-localization.md#nopair-kamery-nejsou-svázané-párování-se-dívalo-jen-dozadu-23-8-2026).


- **Proložené přímky vidět v mapě — a ukázalo se, že většina zamítnutí je správně.** Autor:
  „furt tomu pořádně nerozumím, nedokážu si to představit" — a navrhl kreslit detekované
  linearizace ve World pohledu **bez ohledu na to, jak dopadlo jejich vzájemné vyhodnocení**.
  - `RoadCorridorMsg` verze 4 nese obě proložení jako **úsečky v rámci robotu**
    (`LeftFrom/LeftTo`, `RightFrom/RightTo`, konce dané rozsahem inlierů). Plní se **hned po
    proložení**, ještě před jakoukoli kontrolou — u zamítnutých cyklů jsou nejzajímavější.
    Starší záznamy se čtou dál.
  - Ve World pohledu je kreslí vrstva „Hranice cesty": přijatý cyklus plnou tlustou čarou,
    zamítnutý tenčí a průhlednější.
  - **Přijaté** vypadají jak mají: `L (0,4; 1,0) → (4,8; 1,1)`, `P (0,2; −1,0) → (7,9; −1,2)`,
    nerovnoběžnost 2,5°. **Zamítnuté jsou skoro kolmé:** `L (1,7; 3,3) → (9,0; 0,3)` proti
    `P (0,8; −0,1) → (2,1; 2,2)`, 83,5°. Ta „pravá" hranice běží od osy doleva — je to **příčná
    hrana křižovatky**, ne okraj koridoru.
  - **Rozpad podle polohy na trase to potvrdil:** křižovatka (X 0..+4) 29 zamítnutí, slepý konec
    (X −12..−10) 49, tedy **78 ze 110 tam, kde koridor prostě neexistuje**. Na rovném úseku
    (X −8..−10) je nově **0 zamítnutí** — předtím tam bylo 100 %.
  - **Přeformulování problému:** není to „koridor za jízdy nefunguje", ale „**testovací trasa je
    ze ~40 % křižovatka a slepý konec**". Na měření kvality lokalizace je potřeba delší rovný
    úsek, nebo statistiku počítat jen tam, kde koridor podle mapy existovat může.
  - **Hned nato: „žádnou linearizaci nevidím".** Autor měl vrstvu zapnutou, body viděl, přímky ne —
    a měl pravdu, že to vypadá jako vada. Příčina: běžel bez `corridor=`, které je výchozí `false`,
    takže se stupeň hranové lokalizace vůbec nezaložil. Body nese `CameraFrame` a tečou pořád,
    proložení počítá až ten stupeň. **Prázdná vrstva musí mít vysvětlení v UI**, ne jen řádek
    v Debug outputu — proto je v rámečku vpravo dole
    `Hranice: <n> b. ze <k> kamer, prolozeni: ano / ceka se / NENI (corridor=false)`.
    Ověřeno oběma běhy: [bez corridor=](media/road-edges-nocorridor-20260823.png) hlásí
    `NENI (corridor=false)`, [s corridor=true](media/road-edges-fitlines-20260823.png) `ano`
    a přímky jsou vidět.
  - **A hned další vada, kterou autor našel:** ve World byla vidět jen **jedna** hranice, zatímco
    v Obrázcích obě. Prozradil to řádek v rámečku — `ze 1 kamer`. `Flush` běží z `Dispatcher`u
    a mezi dva snímky téže kamery se vejde, takže ve frontě je často jen jedna; moje
    `edgesByCam.Clear()` tu druhou pokaždé smazalo. Teď se přepisuje **per kameru** a zastaralé
    záznamy se zahazují až při kreslení, proti času nejnovějšího snímku (ne proti hodinám — kvůli
    přehrávání). Ověřeno: `ze 2 kamer`, obě hranice i proložení vidět.
  - **Odkazy:** [map-correlation-localization.md](map-correlation-localization.md#jak-ty-proložené-přímky-vypadají-23-8-2026).


- **Práh inlieru RANSACu úměrný vzdálenosti bodu.** Autorův návrh: `NotParallel` neřešit ořezáním
  dosahu, ale upravit vyhodnocovací funkci `Distances` — RANSAC měřil všechny body týmž metrem,
  což platí jen kdyby měly stejnou nejistotu.
  - **Implementováno** jako přetížení `RANSAC.LinearRegresion` s `Func<Point2D, double>` místo
    konstanty; `CorridorConfig.InlierThresholdPerMeter` (výchozí 0,05 m/m), nula = původní chování.
    Za běhu `corridortol=konstanta,přírůstek`.
  - **⚠️ RANSAC je nedeterministický** — `Compute` používá neseedovaný `new Random()`, takže tentýž
    vstup dá pokaždé jiný výsledek (±8 přijatých ze 421 dvojic). Než mi to došlo, vyvodil jsem
    z jednotlivých běhů **dva závěry, které neplatily**. Všechna čísla níž jsou průměr z 12
    opakování. Vedlejší důsledek: **replay hranové lokalizace není reprodukovatelný**, což jde proti
    zbytku projektu (`DeterministicNoise`, `ComparisonTarget`). Neopraveno, jen zapsáno.
  - **Se správným měřením práh funguje, jen ho bylo málo.** Optimum je **0,15 m/m**, ne 0,05:
    `Ok` 158,9 → **175,8**, `NotParallel` 244,8 → **230,9**, a rozpětí se s původním stavem
    nepřekrývají. Nad 0,20 se to prudce láme (práh projde i nesmysl).
  - **Velikost vzorku pro hypotézu je bez vlivu.** Autor upozornil, že je to parametr RANSACu
    (v `Fit` byl natvrdo 3). Vzorek 2 až 50: `Ok` 162,2 při 20 bodech, tedy plný překryv s původním
    stavem. Má to důvod — výsledná přímka se prokládá **přes celou konsenzuální sadu**, takže šum
    vzorku se do ní nepromítne. Parametr zůstal (bylo to magické číslo) a hlídá to test.
  - **Vážené proložení 1/σ² taky ne — a vím proč.** Autor se ptal, jestli jsem zkoušel srazit vliv
    vzdálených bodů na finální regresi. Zkoušel, dvakrát: poprvé slabě (jako σ jsem vzal práh, poměr
    vah 1 m : 8 m jen 11:1), podruhé se sweepem síly až 54:1. **Žádné nastavení nepomohlo, silnější
    vážení naopak škodí.** Vzdálené body jsou sice nejistější, ale jsou to zároveň jediné, co určuje
    **směr** přímky — jejich potlačením se zkrátí efektivní základna a směr zašumí víc, než kolik se
    získá. Implementace vrácena, poznatek zapsán.
  - **Závěr:** funguje jen práh (+11 % přijatých), zbytek ne. `NotParallel` tím neizmizí — vstupní
    množiny bodů v ~55 % dvojic skutečně popisují nerovnoběžné přímky. Další krok je podívat se na
    konkrétní selhávající pózu těmi novými vrstvami.
  - **Dva testy:** hranice s rostoucím rozptylem — škálovaný práh udrží víc vzdálených bodů než
    jednotný; a nula se musí chovat přesně jako dřív.
  - **Odkazy:** [map-correlation-localization.md](map-correlation-localization.md#otevřené-úkoly).


- **Oprava mého tvrzení o levé kameře + výpadky jsou vidět.** Autor poslal snímek z běhu, kde obě
  kamery vidí cestu srovnatelně (383 vs 361 řádků), a namítl, že žádné výpadky na levé kameře
  nevidí. Měl pravdu v obojím.
  - **Zobecnění „levá kamera často nevidí cestu" bylo z jednoho snímku** a neplatí. Přes celý
    záznam (221 vs 216 snímků) dávají obě kamery **343 a 311 řádků na snímek** — rozdíl je
    zanedbatelný. Ta jedna póza, ze které jsem to vyvodil, byla výjimka, ne pravidlo.
  - **Výpadky ale existují a je jich hodně:** **18–36 %** detekovaných sloupců nemá metrický bod
    (`LeftPoint.A == 0`), a to na obou kamerách stejně (levá 17,6 / 32,1 %, pravá 19,3 / 30,8 %).
    Nejsou u horizontu, jak by se čekalo — medián řádku výpadku 230 proti 243 u platných, tedy
    rozprostřené po celém obraze.
  - **Proč nebyly vidět:** kreslily se jako 3px tečka jiné barvy, při 50% průhlednosti overlaye
    okem nerozeznatelná od sousedních platných značek. **Není to chyba dat ani vrstvy, ale
    čitelnosti.** Výpadky se teď kreslí jako **široká vodorovná čára** a hlavně je jejich **počet
    v popisce panelu** („374 řádků, 286 značek, **51 bez bodu**"). Číslo v popisce je to, co
    otázku zodpoví bez zírání do pixelů.
  - **Mimochodem se tím vysvětlil i nižší počet značek než řádků:** 35 % řádků `PathEdge` nemá ani
    jeden sloupec, takže na 383 řádků vyjde ~280 značek. Souřadnice jsou přitom v pořádku —
    probability i RGB jsou 640×480 (měřítko 1:1) a **žádný sloupec ani řádek nepadne mimo obraz**.
  - **Dohledáno týž den: šev na hranici dělá drsnost trávy.** `SyntheticFrameRenderer.Trace`
    přijme zásah roviny vozovky jen když bod leží **na cestě**, a zásah roviny trávy jen když
    **není** — a `GrassRoughnessM` (3 cm) obě roviny rozdvojí, takže u paprsků mířících na hranici
    padne zásah vozovky těsně ven a zásah trávy těsně dovnitř. Neprojde ani jeden →
    `Surface.None` → hloubka 0 v tenké čáře podél celé hranice. Izolováno měřením: s drsností 0
    je pod horizontem **0 nul**, s 3 cm jich je **744**; šum hloubky s tím nemá nic společného.
    Rozpad příčin přes celý záznam (103 503 sloupců): platný bod 75,5 %, **hloubka 0 22,9 %**,
    dál než 8 m 1,6 %, zbytek nula. Je to **vada simulace**, ne detektoru — skutečná kamera tenhle
    šev nemá, vozovka a tráva jsou táž rovina.
  - **Opraveno — chyběla svislá stěna.** Můj první návrh („vzít bližší zásah") autor zamítl: vedl by
    k tomu, že se tráva rendruje blíž, než je. Správně je fyzika — tráva má výšku, takže na okraji
    cesty stojí **svislá stěna** a paprsek do ní narazí. `Trace` ji dopočítá bisekcí na `IsRoad`
    mezi oběma průsečíky; zásah leží **vždy mezi nimi**, takže se tráva blíž rendrovat nemůže.
  - **Výsledek** (tentýž běh, 40 s): sloupců s platným bodem **75,5 % → 96,7 %**, chybějící hloubka
    **22,9 % → 1,3 %**, příčný nesouhlas přijatých koridorů 0,024 → **0,007 m**, naměřená šířka
    2,02 → **1,98 m** (mapa 1,99), `TooFewInliers` 18 → 4, chyba polohy p50 0,151 → **0,055 m**.
  - **Ale `NotParallel` stoupl ze 79 na 115.** Zaplněné díry přidaly body i ve vzdálené —
    rozptýlené — části hranice. Odstranění artefaktu je správně, hlavní problém (vážit body podle
    vzdálenosti) to ale neřeší, spíš ho vytáhlo na světlo.
  - **Musel jsem upravit jeden starší test:** `RenderDepth_OffRoad_UnprojectsOntoGrassPlane` tvrdil,
    že každý platný pixel leží na jedné ze dvou rovin. To platilo jen dokud stěna neexistovala —
    teď leží tenká čára pixelů mezi nimi. Přidány dva nové testy (žádné díry z drsnosti; stěna leží
    mezi rovinami, ověřeno analytickou mezí `s(h)/s(0) = (eye.Z − h)/eye.Z`).
  - **Odkazy:** [virtual-hw.md](virtual-hw.md#svislá-stěna-na-rozhraní-cesty-a-trávy-23-8-2026).
  - **Odkazy:** [media/road-edges-image-20260823.png](media/road-edges-image-20260823.png),
    [Src/ARBot/Views/README.md](../Src/ARBot/Views/README.md).

- **⚠️ Nedodělek z posledního měření: šířkový nesouhlas vyskočil.** V běhu po zrychlení kamer je
  `|šířkový nesouhlas| p50 = 0,230 m`, zatímco před rozšířením párovacího okna to bylo **0,046 m**.
  Ostatní ukazatele se přitom zlepšily (příčný nesouhlas 0,007 m, chyba polohy 0,036 m). **Je to
  buď reálná cena okna 400 ms, nebo chyba v kompenzaci pohybu** — nezkoumáno, protože došel čas.
  Zaznamenáno záměrně: je to regrese po mé vlastní změně a nesmí zapadnout.
  - **Dořešeno téhož dne (viz záznam nahoře): ani jedno.** Měří se proti filtru šířky, ne proti
    mapě, a to, co vyskočilo, je jeho zaostávání na cestě, která se skutečně rozšiřuje. Obě
    hypotézy v této odrážce jsou vyvrácené — nechávám je tu, protože ta úvaha byla rozumná
    a stojí za to vidět, čím se vyvrátila.

- **Rozpracováno / další krok** (pořadí je doporučení, ne dogma):
  1. ~~**Ověřit ten šířkový nesouhlas**~~ — **hotovo**, nebyla to regrese (viz záznam výše).
     Vedlejší produkt: analyzátory jsou teď v repozitáři, takže krok 2 se dá měřit hned.
  2. **Udělat delší rovnou testovací mapu.** `SyntetickyKoridor.osm` je ze ~40 % křižovatka
     a slepý konec, takže se statistika pořád počítá i nad místy, kde koridor existovat nemá
     (viz [map-correlation-localization.md](map-correlation-localization.md#jak-ty-proložené-přímky-vypadají-23-8-2026)).
     Práce na půl hodiny, zpřesní všechno další měření.
  3. **Tři podmínky, než korekce pustit naostro** (honestní σ, rychlostní limit, strop na nesouhlas
     s GPS — viz [decisions.md](decisions.md)). Tohle gatuje celou funkci: dokud se nesplní,
     zůstává `corridor=false` a všechno ostatní je leštění vypnuté věci.
  4. **Kurz do EKF** — odloženo. Korekce kurzu z koridoru je bezmocná (IMU ji přehlasuje ~200:1),
     ale příčnou složku fúze bere a poloha se drží na 3,6 cm, takže to nemusí být potřeba.
  5. **Reálný HW** — nic z hranové lokalizace není ověřené na D435, extrinsiky neměřené.

  Drobnosti kdykoli: **naseedovat `RANSAC`** (dnes `new Random()` → replay není reprodukovatelný
  a měření potřebuje 12 opakování; **navíc je testovací sada nestabilní** — z pěti plných běhů
  23. 8. jeden spadl s jedním selháním a čtyři byly zelené 777/777. Který test to byl, se nezjistilo:
  tichý logger jméno nevypsal a znovu se to neobjevilo. Zaseedování je nejpravděpodobnější léčba),
  **kamery z 10 na 30 Hz** (render bez šumu je pořád 27 ms/snímek;
  nabízí se paralelizace po řádcích, na OrangePI ale bere výkon řídicí smyčce) a odložený
  [pád Mapsui](world-view.md).

- **Jak se to všechno měřilo** (aby to příště nebylo od nuly). Analyzátory záznamů jsou jednorázové
  ve scratchpadu, mimo repozitář — nová session je nemá. Recept:
  - čtení záznamu: `MessageIndex.Read(idx, Encoding.UTF8)` → pro každý `IndexEntry` nastavit
    `stream.Position = e.Offset` a `MessageReader.Read()`. **Sekvenční čtení nefunguje** —
    `Read()` vrátí `null` u neznámého typu a skončí na prvním `CameraFrame`.
  - katalog: `MessageCatalog.CommonDefaults()` **plus `c.Register(new CameraFrame())`** (tu
    registruje jinak až HAL/app).
  - chyba lokalizace = `GroundTruthMsg − RobotStateMsg` se **shodným razítkem** (obojí z téhož tiku).
  - `RoadCorridorMsg` verze 4 nese i úsečky proložení, takže jde offline pouštět skutečný
    `CorridorFinder` nad zaznamenanými body a porovnávat varianty na **týchž datech**.
  - **RANSAC je nedeterministický** → každou variantu měřit aspoň 12× a porovnávat rozpětí,
    ne jedno číslo. Rozptyl je ±8 přijatých ze 421 dvojic.
  - živé A/B mezi běhy je zavádějící: přijaté cykly padnou pokaždé jinam po trase.

## 2026-08-22

- **Hranice cesty vidět v UI — a tím i vysvětlení, proč koridor padá.** Autor navrhl zobrazit
  detekované hranice v pohledu Obrázky i ve World, aby šla vizuálně ověřit konkrétní problémová
  póza; k tomu jsem přidal svou variantu (porovnat body proti mapě přes ground truth). Obojí
  ukázalo na totéž.
  - **Obrázky:** overlay `"<kamera>/Hranice"` nad barevným snímkem (modrá = levá, oranžová = pravá,
    fialová = sloupec detekovaný, ale bez metrického bodu). Rendruje se **jen když je vrstva
    vybraná** — jinak by každý snímek alokoval ~1 MB bitmapu pro nikoho.
  - **World:** vrstva „Hranice cesty" (výchozí vypnuto). Body se promítají **ground truth pózou**,
    když je k dispozici — jinak by se do obrázku přičetla i chyba lokalizace a nebylo by poznat,
    jestli je vedle detektor, nebo odhad pózy. Ověřeno snímkem
    ([media/road-edges-world-20260822.png](media/road-edges-world-20260822.png)): stopy se s dálkou
    viditelně rozbíhají a vzdálené konce vypadávají z vozovky.
  - **Měření proti mapě (12 631 bodů z rovného úseku) rozhodlo:** medián odchylky od okraje
    vozovky **sedí na nule v každé vzdálenosti** (+0,01 m na 1 m, +0,01 m na 5 m, −0,07 m na 10 m),
    ale **rozptyl roste** — p10/p90 z ±0,05 m na 1 m na −0,63/+0,40 m na 10 m. **Není to ohyb, je
    to rostoucí rozmazání.** Tím padá i „symetrické sbíhání" jako geometrický jev: bylo to jen
    volba RANSACu mezi rozptýlenými vzdálenými body.
  - **Proč to shodí koridor:** RANSAC má jeden práh inlierů (0,10 m) pro celou hranici. Do 1 m je
    uvnitř skoro všechno, nad 3 m většina bodů mimo. S dost vzdálenými body se chytí náhodného
    zarovnání a směr je pak libovolný — odtud „delší hranice = víc zamítnutí".
  - **Náprava, která z toho plyne:** vážit hraniční body podle vzdálenosti (nebo dosah omezit).
    Blízké pásmo je přesné na 2 cm, vzdálené na půl metru, a dnes se s nimi zachází stejně.
  - **Overlay v Obrázcích byl napoprvé rozbitý** (nahlásil autor: „ve world body vidím, v image
    ne") — dvě chyby v mé větvi. (a) Hranice se zpracovávaly **před** rozkladem na vrstvy, takže
    `AssignBaseLayer("<kamera>/RGB")` běžel dřív, než ta vrstva byla v `Layers`; combobox si
    `SelectedItem` mimo `ItemsSource` srazí na `null` a zhasne i podklad. (b) Při líném rendrování
    je při **prvním** výběru `prerendered` prázdný, takže slot zůstal prázdný až do dalšího snímku
    — a ve View už žádný přijít nemusí. Opraveno: ingest až za rozkladem + dorenderování
    z posledních hranic při výběru. Do popisky přibyl **počet vykreslených značek**, aby bylo hned
    poznat, jestli je prázdno kvůli vrstvě, nebo kvůli datům.
    Ověřeno snímkem ([media/road-edges-image-20260822.png](media/road-edges-image-20260822.png)):
    pravá kamera 373 řádků / 594 značek přesně na okraji vozovky, levá v tom okamžiku jen 22 řádků
    (mířila do trávy). **Pozor, to je jedna póza, ne vlastnost levé kamery** — viz oprava 23. 8.
  - **Další dvě věci, na které jsem narazil:** `MemoryLayer` kreslí pod každou featuru svůj výchozí
    bílý symbol (nutné `Style = null`, jinak je z toho kaše) a snímky jsou poolované, takže `Post`
    musí body kopírovat hned.
  - **Odkazy:** [Src/ARBot/Views/README.md](../Src/ARBot/Views/README.md),
    [map-correlation-localization.md](map-correlation-localization.md#otevřené-úkoly).


- **Ohyb hranice: test hypotézu vyvrátil.** Na autorův podnět („ohyb by mělo jít ověřit nějakým
  testem") vznikl `BoundaryStraightnessTests` — dokonale rovná hranice na rovné zemi, promítnutá
  skutečnou montáží kamer a zpětně přepočtená přes `ColorPixelTo3D`.
  - **Projekce neohýbá nic:** směr do 1°, body do 5 cm od přímky, směr nezávisí na dosahu
    (blízká část vs. celá se liší o < 1°) a `CorridorFinder` z toho udělá koridor s nerovnoběžností
    pod 2° a šířkou 2,00 m. **Moje včerejší „vedoucí hypotéza" (systematická chyba zpětné projekce
    rostoucí s dosahem) tím padá.**
  - **Kde selhání skutečně je:** ne u křižovatky — tam to funguje (36 z 39 přijato) — ale na
    **rovném otevřeném úseku**, a to stoprocentně (0 z 29 přijato, ustáleně 11,3°). Slepý konec
    cesty dává 55° a zamítá se správně.
  - **Syrová data ze záznamu** (`PathEdge.LeftPoint/RightPoint` v `CameraFrame`): body **neleží na
    přímce** — odchylka p50 0,45 m u stojícího robota a 1,28 m za jízdy. Hranice se vějířovitě
    rozbíhá; na rovném úseku je pravá v pásmu 5–6 m na Y = −4,0 m, ačkoli cesta je 2 m široká.
    Chyba dosahu by bod posunula *podél* paprsku, tady se mění směr → **špatný sloupec z detektoru
    hran**, ne špatná hloubka.
  - **Omezení dosahu vypadá slibně, ale zatím to důkaz není:** offline přepočet skutečným
    `CorridorFinder`em dá se stropem 3 m nerovnoběžnost 1,1° proti 3,6° bez stropu, jenže tentýž
    přepočet **nereprodukuje ostrý běh** (36 % přijatých proti 0 % naživo, šířka 3,0 m proti
    mapovým 2,0 m). Než se z toho udělá závěr, musí offline dávat tatáž čísla jako běh.
  - **Další krok:** porovnat sloupce z detektoru hran s pravdivým okrajem syntetické scény po
    řádcích — ukáže se, od kterého řádku se rozchází.
  - **Odkazy:** `Src/ARBot.Common.Tests/Vision/BoundaryStraightnessTests.cs`,
    [map-correlation-localization.md](map-correlation-localization.md#otevřené-úkoly).


- **Proč koridor za jízdy skoro nic nepošle.** Za 40 s jízdy dalo měření jen 35 ze 411 cyklů (8 %).
  Rozpad ukázal, že se za tím číslem schovávají **tři různé věci** a jen jedna je vada.
  - **`NoPair` ~60 %** — druhá kamera nemá snímek v okně 60 ms. Zdaleka největší ztráta a **není
    specifická pro jízdu**, stejný podíl má i stojící robot.
  - **Stání v cíli na konci cesty** (18 z 40 s běhu) — hranice se symetricky **rozbíhají**
    (levá −29°, pravá +27°), málo inlierů. Zamítnutí je správně, cesta tam končí; do statistiky
    „za jízdy" to ale nepatří, protože robot nejede. Časová osa to oddělila okamžitě.
  - **Vada: symetrické sbíhání ~11° za plné rychlosti.** V úseku 12–20 s (1,2 m/s, rovná cesta)
    sedí nerovnoběžnost ustáleně na 10,8–11,4° — **těsně nad prahem 10°** — a koridor se vypne
    úplně. Levá +5,1°, pravá −6,2°, mapa hlásí cestu rovně vpřed. Inlierů je přitom **víc** než
    u přijatých cyklů (231/226 proti 167/126).
  - **Hypotéza:** hraniční body se s dálkou ohýbají dovnitř (chyba zpětné projekce hloubky na zem).
    Nasvědčuje tomu závislost na délce hranice: 4,4° a 20 % zamítnutí při 60–119 inlierech proti
    **11,2° a 69 %** při 240–299. Vyšlo by z toho, že **koridor selhává právě když vidí cestu
    nejlépe**. Párovací okno 60 ms to vysvětlit nemůže — posun vpřed směr přímky nemění a otočení
    mezi snímky je ~0,1°.
  - **Doplněná diagnostika:** `RoadCorridorMsg` v2 nese `ParallelErrorRad`, v3 i
    `DirectionLeftRad`/`DirectionRightRad` (starší záznamy se čtou dál, chybějící pole = 0).
    Telemetrie: `kor nerovnobeznost`, `kor hranice L`, `kor hranice P`. Bez nich se ze záznamu
    nedalo zjistit ani jak moc, ani která strana — otázka by se jinak nedala zodpovědět.
  - **Další krok:** omezit dosah hraničních bodů a zjistit, jestli sbíhání zmizí. Zvednout práh
    `MaxParallelErrorRad` by byla jen zametení pod koberec — sbíhavost by se promítla do měřené
    šířky a osy.
  - **Odkazy:** [map-correlation-localization.md](map-correlation-localization.md#otevřené-úkoly).
    Záznamy `20260822-230119`, `20260822-230538`.


- **`goal=lat,lon` — a první měření za jízdy.** Přímý důsledek rozboru kurzu: cíl šel dosud zadat
  jen Ctrl+klikem ve World pohledu, takže **každý bezobslužný běh měřil stojící robot**. Parametr
  jde stejnou cestou jako klik (`GlobalNavigator.SetGoal(LLA)`); bez mapy padne přímo lokálnímu
  plánovači, nesmysl se ignoruje s hláškou.
  - **Ověřeno:** bez parametru ujeto 0,00 m, s ním **16,3 m** po síti k zadanému uzlu.
  - **Prokluz kol je tím konečně ověřený za běhu:** při `wheelslip=1.0,0.98` hlásí enkodéry
    **17,89 m** proti skutečně ujetým **17,71 m** — odometrie o ~1 % přestřeluje, přesně jak má.
  - **A/B za jízdy vyšlo zašuměné.** Medián chyby polohy 0,268 m bez korekcí vs. **0,130 m** s nimi,
    jenže po třetinách je obrázek smíšený (v poslední třetině je běh *bez* korekcí lepší) a obě
    jízdy ujedou jinou dráhu, takže v tomtéž čase nejsou na tomtéž místě. Silnější tvrzení než
    „korekce za jízdy neškodí a nejspíš pomáhají" z těch dvou běhů netahám; na čisté měření by se
    muselo srovnávat proti ujeté dráze, ne proti času.
  - **Nový otevřený úkol:** za jízdy propadne většina cyklů koridoru — `FixReason=Ok` jen 34 z 426
    (8 %) proti ~90 u stojícího robota. Neprozkoumáno.
  - **Odkazy:** [virtual-hw.md](virtual-hw.md#ab-za-jízdy-22-8-2026),
    [map-correlation-localization.md](map-correlation-localization.md) (fáze 4 přestala být
    blokovaná). Záznamy `20260822-224847` (jen cíl), `20260822-224944/225028` (A/B s prokluzem).


- **Rozbor kurzu — a oprava vlastního chybného závěru.** Autor si vyžádal prozkoumat, proč korekce
  z koridoru chybu kurzu nezmenšila. Vyšly z toho tři věci, jedna z nich nepříjemná.
  - **Robot v žádném z těch běhů nejel.** Ujetá dráha podle ground truth i podle enkodérů je
    **0,00 m**: self-test spustí Run, ale cíl navigace nikdo nezadá (`goal=lat,lon` **neexistuje**),
    takže `Regulator` zůstane `null` a robot stojí. Tvrzení z dopoledního zápisu, že „chybu vyrábí
    prokluz pravého kola o 2 % a bias gyra", je **chybné** — stojící kolo nemá jak proklouznout.
    Chyba polohy 0,30 m je čistě šum GPS; prozradilo to, že vychází ve všech bězích na tři desetinná
    místa **stejně**, ať se nastaví cokoli. **Prokluz kol tím zůstává za běhu neověřený.**
  - **Kurz nebylo co opravovat.** `VirtualImu` hlásí **absolutní** kurz s bílým šumem σ = 1° při
    100 Hz → efektivní σ = 1/√100 = **0,1°**, a naměřeno 0,12°. Bias gyra se v kurzu neprojeví,
    protože absolutní měření přehlasuje integrovanou rychlost.
  - **A když je co opravovat, koridor je přehlasovaný ~200:1.** Běh s `imubias=5,0`: koridor chybu
    změří správně (4,8° proti skutečným 5°) a pošle ji, ale fúze zůstane na **4,96°**. Sedí to na
    dvě desetinná místa přes informační toky, když se započítá, že **`GateMode.Soft` nafoukne σ
    koridoru z 0,5° na 2,45°** (NIS 92, práh χ²(1) = 3,84 → `w ≈ 24`). **Soft gating je u velkých
    chyb sebemařící:** čím větší skutečná chyba, tím slabší korekce.
  - **Důkaz, že korekce kurzu funguje:** tentýž bias 5° s oslabeným kompasem (`imunoise=10,0.5`)
    → chyba kurzu **4,76° bez korekcí vs. 0,58° s nimi**, a dál klesá. Rozbité není nic, jen váhy.
  - **Důsledek pro HW:** VN100 dává yaw taky absolutně, ale jeho chyba je bias korelovaný v čase,
    ne bílý šum. Aby korekce kurzu měla na robotu šanci, musí být σ kompasu podstatně větší než
    jeho krátkodobý šum, nebo musí bias kurzu přibýt do stavu EKF.
  - **Přidáno:** `imunoise=` a `gpsnoise=` (šum z příkazové řádky — bez nich nejde bezobslužně
    měřit, které měření které přehlasuje).
  - **Odkazy:** [virtual-hw.md](virtual-hw.md#kurz-proč-ho-koridor-neopraví-22-8-2026),
    [map-correlation-localization.md](map-correlation-localization.md).
    Záznamy `20260822-222733/222807` (bias kurzu), `20260822-223146/223220` (slabý kompas).


- **Simulace konečně umí driftovat — a měření chyby je v záznamu.** Autorova diagnóza: „spousta
  problémů plyne z mého rozhodnutí přišpendlit virtuální kameru a GPS na EKF; nevyřešilo by to
  spojení se `SimulatedRobot`?". Zčásti seděla: **GPS na odhadu nikdy nevisela** (`VirtualGps` čte
  ground truth od začátku), na odhadu visela jen kamera — a léčba (`camerapose=truth`) vznikla
  ráno téhož dne, jenže jako nevýchozí volba.
  - **`camerapose=truth` je nově default.** Výchozím režimem simulace byl do teď ten, ve kterém
    lokalizaci **změřit nelze**; kamera přišroubovaná k odhadu je navíc fyzikální nesmysl. Starší
    běhy jely na `fusion` — kdo je reprodukuje, zadá to explicitně.
  - **Samotné přepnutí nestačilo.** Model pohybu je ideální (žádný prokluz, odometrie hlásí přesné
    rychlosti kol) a IMU hlásí **absolutní** kurz + bílý šum. Všechny chyby měly nulovou střední
    hodnotu → odhad kolem pravdy jen šumí a **nikam nedriftuje**. Případ, který má hranová
    lokalizace léčit, v simulaci vůbec nevznikal. Doplněn **prokluz kol** (`wheelslip=vlevo,vpravo`)
    a **bias kurzu a gyra** (`imubias=`); oba jsou systematické, neprůměrují se pryč.
  - **`SimulatedRobot` nově rozlišuje nominál od skutečnosti:** enkodéry a rychlosti kol hlásí, co
    kolo udělalo (to je vstup odometrie), poloha / `Speed` / `AngularSpeed` jsou po prokluzu (to měří
    GPS a gyro). Rozdíl mezi nimi *je* ta chyba, kterou má fúze najít. Asymetrický prokluz dělá drift
    kurzu, i když odometrie tvrdí, že se jede rovně.
  - **Ground truth do záznamu (`GroundTruthMsg`).** Bez něj by se konvergence dala posoudit zase jen
    proti vnucené známé hodnotě — odhad v záznamu byl, skutečnost nikde. Emituje ho `ControlLoop`
    na témže tiku a se **stejným razítkem** jako `RobotStateMsg`, takže rozdíl obou zpráv v jednom
    taktu je přímo chyba odhadu. V telemetrii přibylo 6 sloupců (`truth …`, `prokluz L/P`).
  - **Panel Tools → Virtuální senzory:** šum, systematické chyby a **živá chyba lokalizace**
    (skutečnost, odhad, rozdíl, n / průměr / RMS / max). Klesající RMS = korekce konvergují.
  - **A/B za běhu:** dva self-testy po 30 s se záznamem, jediný rozdíl `corridorsend=`. Chyba
    polohy (ze záznamu jako `GroundTruthMsg − RobotStateMsg`) **p50 0,304 m bez korekcí vs.
    0,027 m s nimi**. Chyba kurzu zůstala v obou bězích stejná (0,12°).
    Záznamy `20260822-124317.rec` (s) a `20260822-124551.rec` (bez).
  - **Ověřeno:** `ARBot.Common.Tests` 764/0, `ARBot.HAL.Tests` 38/0 (+1 přeskočený), build `x64`
    i `OrangePI`, dva běhy aplikace. **Panel „Virtuální senzory" za běhu neotevřen** (self-test ho
    neotevírá) — jen překlad.
  - **Rozhodnutí:** [decisions.md](decisions.md) 2026-08-22.
  - **Odkazy:** [virtual-hw.md](virtual-hw.md#systematické-chyby-prokluz-kol-a-bias-imu-22-8-2026),
    `Src/ARBot.Common/Simulation/SimulatedRobot.cs`, `Src/ARBot.Common/Logs/GroundTruthMsg.cs`,
    `Src/ARBot/ViewModels/VirtualSensorsDocument.cs`.


- **Hranová lokalizace za běhu: dvě vady a jedna vlastnost testovacího rigu.** Autor se zeptal,
  jestli jsou ta měření vidět v telemetrii (v okně filtru řádků `RoadCorridorMsg` nenašel). Filtr se
  staví z toho, co v záznamu opravdu je, takže chyběl proto, že `corridor=` je default `false` —
  ale při ověřování vyplavaly dvě skutečné vady.
  - **Chybělo počítadlo `kor zahozeno fuzi`** (`RoadCorridorMsg.DroppedByFusion`) — příznak
    „poslali jsme" není totéž jako „došlo to". Stejná past, kvůli které se počítadlo dělalo
    u plošné korelace. Plní se u každého cyklu, i neúspěšného.
  - **Gating zahazoval 77 % korekcí.** S `Reject` prošlo 65 z 280 měření (NIS p50 10, max 196)
    a nesouhlas s mapou neklesal vůbec. Není to vada gatingu — měření tvrdí 3 cm jistoty a přitom
    nesouhlasí o 55 cm. Přepnuto na **`GateMode.Soft`**, jak předepisuje rozhodnutí z 20. 8.:
    268 z 268 přijato.
  - **Chyběl gate „jsem uvnitř koridoru".** Stupeň hlásil platné měření i při příčné poloze 2,1 m
    od osy koridoru **širokého 2 m** — metr mimo cestu. Doplněn `MaxOutsideCorridorM`
    → `CorridorFixReason.OutsideCorridor` (v tom běhu 137 cyklů).
  - **A/B `corridorsend=`, které to vysvětlilo:** bez korekcí se robot od osy vzdálí na 0,87 m
    (to dělá lokální plánovač), s korekcemi na 1,44 m (bez gatu 2,11) a vypadne z cesty. **Není to
    chyba znaménka:** kamery renderují z posunuté mapy, korekce posadí pózu na *vizní* mapu
    a plánovač pak jede vedle skutečné cesty přesně o rozdíl map. Rozdíl proto zůstává konstantní.
  - **Důsledek pro testování:** ani dvě mapy, ani `poseerror=` nemohou ověřit **konvergenci** —
    oba rigy vkládají chybu do *pozorování*, ne do pózy. Na to je potřeba jedna mapa + posunutý
    `start=`. **Zatím neuděláno.**
  - **Nastane totéž na reálné trase?** (dotaz autora) Ano, v jednom ze dvou případů. Při **chybě
    pózy** (drift) je rozdíl skutečně chyba pózy a korekce konverguje — pro to estimátor je. Při
    **chybě mapy** (OSM osa vedle o metry, `width` odhad — na reálném OSM normální stav) rozdíl
    chyba pózy *není*, korekce posadí pózu do mapového rámce a mrkev pak míří vedle skutečné cesty.
    Rig dvou map je věrný model právě toho druhého případu. Estimátor je rozlišit nemůže (rozdíl je
    *chyba pózy + chyba mapy*, jedno pozorování to neoddělí) — umí to jen něco nezávislého na mapě,
    tedy GPS, čímž přestává být třetí podmínka z decisions.md volitelná. Bezpečnostní důsledek:
    konstantní posun rámce lokálnímu plánování nevadí (grid i póza jsou posunuté stejně), vadí až
    to, když globální mrkev přebije lokální vrstvu — a přesně to se v tom běhu stalo.
  - **Ověřeno:** `ARBot.Common.Tests` **744/0** (3 nové testy: gate mimo koridor, robot u kraje
    ještě smí, výchozí gating je Soft), registr telemetrie 83 sloupců s unikátními záhlavími,
    4 běhy aplikace v Release.
  - **Odkazy:** [map-correlation-localization.md](map-correlation-localization.md#za-běhu-22-8-2026-dvě-vady-a-jedna-vlastnost-rigu).

- **`camerapose=truth`: rig, který konečně umí měřit lokalizaci — a oba testy vyšly.** Virtuální
  kamera renderovala z **odhadu fúze**, takže chyba odhadu pro ni byla neviditelná (posun odhadu
  posune i obraz — dokumentace to věděla, viz „Co virtuální HW ukázat NEMŮŽE"). Reálná kamera je
  ale přišroubovaná k robotu, ne k odhadu. Nový parametr `camerapose=fusion|truth` (default
  `fusion`, aby se nezměnil význam dřívějších experimentů) renderuje ze `SimulatedRobot`.
  - **Test 1 — konverguje korekce na chybu pózy?** Jedna mapa, chybu vyrobí sám šum GPS a drift.
    Bez korekcí odhad ujede na −0,30 m (sd 0,21); s korekcemi drží **0,001 m (sd 0,007)**. Robot
    přitom fyzicky jede středem koridoru. **Ano, konverguje.**
  - **Test 2 — udrží lokální vrstva robota na cestě při špatné mapě?** Dvě mapy + `camerapose=truth`,
    takže měřená příčná poloha je fyzická. Robot jede 0,56 m mimo osu (mrkev sleduje osu špatné
    mapy), ale uvnitř dvoumetrového koridoru, a korekce na tom nezmění nic (0,560 → 0,561 m);
    `OutsideCorridor` nepadl ani jednou. **Ano, udrží** — v rámci chyby mapy 0,56 m proti pološířce
    1 m. Při chybě OSM v řádu metrů to ověřené není.
  - **Oprava mého dřívějšího čtení:** v dvoumapových bězích s `camerapose=fusion` vypadalo, že
    korekce robota vytlačují z cesty (příčná poloha 2,1 m v koridoru širokém 2 m). To nebyla fyzická
    poloha — kamera byla ukotvená k odhadu, takže to číslo měřilo posun *pohledu*. S fyzikálně
    správným rigem robot na cestě zůstává.
  - **Odkazy:** [virtual-hw.md](virtual-hw.md#z-které-pózy-kamery-renderují-camerapose-22-8-2026),
    [map-correlation-localization.md](map-correlation-localization.md#camerapose-a-dva-testy-které-díky-němu-jdou-22-8-2026).

## 2026-08-21

- **Cesty k mapám v `launchSettings.json` jsou relativní.** Profily měly absolutní
  `C:\work\projekty\ARBot3\OSM\...` (viz past popsaná dříve dnes), což je nepřenositelné mezi
  pracovními kopiemi. Řešení není v JSONu, ale v runtime: `map=` a `visionmap=` čtou novou
  `Program.GetParamPath`, která **relativní cestu řeší proti kořenu repa** (složka s `.git`,
  stejný postup jako u `logs/` a `records/`); absolutní cesta se nechá. Profily teď mají
  `map=OSM\SyntetickyKoridor.osm`.
  - **Ověřeno za běhu:** self-test (`st_seconds=6`, `virtualhw=true`, relativní `map=` +
    `visionmap=`) spuštěný z `%USERPROFILE%` — tedy z pracovního adresáře mimo repo — rozjel
    virtuální kamery (33/34 snímků), takže mapa se našla. Build `x64` bez chyb.
  - **Dluh:** hledání kořene repa je teď ve čtyřech kopiích (`Program`, `SelfTest.LogsDir`,
    `ARBotRuntime.DiagCsvPath`, `MainWindowViewModel.RepoRootOrBase`) — sjednotit na
    `Program.RepoRootOrBase` při nejbližším doteku těch míst.

- **Spike: korelace z hran místo z plochy.** Autorův podnět — plošná korelace platí za informaci,
  kterou vnitřek cesty nenese; stačí detekovat hranici cesty a porovnat ji s mapou. Autor doplnil,
  že `PathMapCorelator` se na starém robotu **odladit nepodařilo**, ale spolehlivě fungovalo
  RANSAC proložení hranic přímkou + kolmice v místě robotu (šířka, příčná poloha, odchylka osy) —
  což je přesně to, co `PathEdgeFinder` umí a co dnes nikdo nevolá. Spike nad
  `records/20260821-095328.rec`: **příčná poloha sd 3 cm, směr sd 0,77°, rezidua 4 cm**, koridor na
  50 % snímků (277 z 559). Proti plošné variantě (σ 0,150 m / 1,85–4,34° *odvozené ze zakřivení
  skóre*) je to naměřená opakovatelnost, ne odhad.
  - **Tři překážky, které spike odkryl:** rovinná projekce hloubku ignoruje a u horizontu vyhodí
    body na stovky metrů; `ColorPixel23D` **na ARM neexistuje** (vyhazuje `NotSupportedException`),
    takže je potřeba managed přepočet hloubky; a každá kamera vidí jen jednu stranu cesty, takže
    koridor se musí skládat z obou.
  - **Krok 2 (znaménková geometrie + mapa) vyšel.** Podezření na chybu znaménka se potvrdilo;
    po opravě čísla sednou **absolutně**: naměřená šířka koridoru 2,01 m ± 0,06 proti 2,00 m
    v mapě, rezidua proti **vizní** mapě p50 −0,01 m / −0,59° (sd 0,03 m / 0,71°), a vnucený
    rozdíl map se najde jako **0,51 m ± 0,03 m**. Plošná korelace tutéž veličinu hlásila jako
    `dx` 0,35–0,50 m se σ 0,150 m — pětkrát horší rozptyl a 8× nižší kadence. Cena **~0,1 ms
    na snímek** (projekce 0,02 + dva RANSACy 0,06) proti 62–104 ms plošného skenu.
  - **Krok 3: kód v repozitáři.** `ColorPixelTo3D` (managed náhrada `ColorPixel23D`, které
    **v NativeLib vůbec není** — cesta byla mrtvá na všech platformách, ne jen na ARM; extrinsiky
    color↔depth jsou vstup, ne vynechaná věc, ale HAL je do Common nepouští, takže na reálném HW
    neověřeno), `PathEdge.LeftPoint/RightPoint` s metrickým bodem v rámci robotu (počítá vlákno
    kamery, `CameraFrame` layout **v5**, starší záznamy se čtou dál) a nový bezstavový
    `CorridorFinder` → `RoadCorridor`.
  - **Dvě věci, které vyplavaly z testů:** po RANSACu je potřeba proložit přes inliery — RANSAC
    hledá *konsenzus* a vrací model z minimálního vzorku, proložení konsenzuální sady je práce
    volajícího (bez něj nesla přímka šum tří bodů, nad šumem 5 cm to dělalo 5 cm chybu). Doplnění
    nejmenších čtverců zpřesnilo šířku na sd 0,023 m a směr na 0,31°. A σ se **záměrně nedělí √n**:
    sousední hraniční body si chybu detekce sdílejí, takže dělením by vyšla milimetrová jistota —
    přesně ta vada, kterou má estimátor nahradit.
  - **Extrinsiky color↔depth protaženy HALem.** Kamera je znala, ale neměly kudy vylézt: Windows
    `D435CameraProjection` je držel v privátních polích jen pro nativní `ColorPixel23D`, **ARM
    varianta je v konstruktoru zahazovala úplně** (prázdné tělo) a oba předávaly bázi
    `Matrix4x4.Identity`, takže i serializovaný popis projekce tvrdil „žádná transformace".
    `CameraProjectionInfo` teď nese `ColorIntrinsics` + `ColorToDepth`/`DepthToColor`
    (`CameraProjection.SetColorAlignment`), plní to Windows i ARM D435 (konverze `Extrinsic2Transform`
    už v repu byla) a virtuální kamera (identita = zarovnané streamy). Jde to i do záznamu, takže
    offline přepočet nepotřebuje živou kameru.
  - **`D435CameraProjection` zrušena v obou variantách.** Autorův postřeh: podtřídy neobsahovaly nic
    než konstruktor a `override TransformBack(points, depth)`, a ten nefungoval nikde (Windows volal
    `ColorPixel23D`, které v `NativeLib` není; ARM vyhazoval `NotSupportedException`). Místo tichého
    propadu na bázi — která hloubku **ignorovala** a promítala na rovinu země, u horizontu stovky
    metrů — se podle autorova návrhu **opravila báze**: `CameraProjection.TransformBack(points, depth)`
    hloubku používá (báze má tabulku směrů, montáž i nově barevnou intrinsiku s extrinsikami),
    přepočet drží `ColorPixelTo3D` a báze si ho cachuje. Vedlejší efekt: `PathEdgeFinder` tím
    přestal být závislý na nativní knihovně (neoživujeme ho, ale už není mrtvý z tohoto důvodu).
    Zkompilováno pro `x64` i `OrangePI`.
  - **Ověřeno:** `CorridorFinder` z repa nad `20260821-095328.rec` dává 277 koridorů z 560, šířka
    p50 1,986 m (sd 0,023), σ příčně 0,030 m, cena 0,072 ms/snímek. Sady **709/0** a **35/0**,
    build `x64` bez chyb.
  - **Krok 4: napojení na mapu a měření do fúze.** `ColorEdgeProjector` přejmenován na
    **`ColorPixelTo3D`** (autorův postřeh — nedělá nic „edge", a od opravy báze ho používá i obyčejný
    `TransformBack`; nový název drží vazbu na původní nativní `ColorPixel23D`). Nové:
    `RoadAxis` (mapová protistrana — odstup pózy od osy hrany, sklon, šířka, normála),
    `RoadWidthFilter` (odhad šířky per hrana) a stupeň `CorridorLocalizer`, který páruje kamery,
    srovná koridor s mapou a pošle **dvě skalární měření** — příčné podél normály mapové osy
    a kurz. Podélná složka se neposílá vůbec, takže žádné stropy σ ani test nejednoznačnosti.
    Zpráva `RoadCorridorMsg` + **16 telemetrických sloupců**. Přepínače `corridor=` (default false)
    a `corridorsend=` pro A/B se stejnou zátěží.
  - **Doplněno na dotaz „jsou ta měření vidět v telemetrii?"** — chybělo počítadlo
    `kor zahozeno fuzi` (`RoadCorridorMsg.DroppedByFusion`), tedy přesně ta past, kvůli které se
    počítadlo dělalo u plošné korelace: příznak „poslali jsme" není totéž jako „došlo to". Plní se
    u každého cyklu, i neúspěšného. Registr sloupců ověřen (83 sloupců, unikátní záhlaví, hodnoty
    se ze zprávy skutečně čtou); verdikty jednotlivých měření jsou za `measdiag=Corridor`.
  - **Jedna past, na kterou je test:** hrany sítě jsou orientované, takže bez srovnání směru hrany
    s kurzem robotu by se levá a pravá strana občas prohodily a znaménko příčné korekce by
    přeskakovalo.
  - **Ověřeno:** celý řetěz z repa nad `20260821-095328.rec` (póza ze záznamu vložená do fúze,
    `corridorsend=false`): 286 měření z 562 snímků, **rozdíl příčně p50 0,541 m** (spike offline
    dával 0,51), směr 0,84°, šířka −0,028 m. Sady **741/0** a **35/0**, build `x64` bez chyb.
  - **Neověřeno:** kvalita hranice na reálných datech (záznam je z virtuálních kamer), křižovatka
    (koridor tam zaniká), jednostranná viditelnost, extrinsiky reálné D435 a **běh za provozu** —
    stupeň je napojený, ale s `corridor=true` jsem aplikaci nespouštěl.
  - **Odkazy:** [map-correlation-localization.md](map-correlation-localization.md#směr-z-hran-místo-z-plochy--spike-21-8-2026).
    Kód spiku je jednorázový, mimo repozitář (scratchpad).

- **Stop/Start jednotlivého senzoru v panelu Sensors** — a k tomu zrušené skryté `Start()`
  v `SensorBase.GetLastMeasurement()`.
  - **Jádro problému:** vyzvednutí měření senzor **spustilo**, takže zastavit senzor nešlo vůbec —
    pull kamer v runtime nebo detailní okno v UI ho do jednoho tiku zapnuly zpátky. Návrh na to
    měl zámek („vypnuto" jako stav, který `Start()` respektuje); autorův dotaz *„co zrušit Start
    v GetLastMeasurement?"* byl lepší. Při ověřování se ukázalo, že to `Start()` bylo **redundantní**:
    každý senzor (virtuální i reálný, u kamer přes `Init()`) se spouští ve svém konstruktoru. Můj
    odhad, že to rozbije čtyři dokumenty a čtyři testy, byl mylný — nerozbilo to nic.
  - **Hotovo:** `IControllableSensor` (Start/Stop/IsRunning) implementuje `SensorBase`; `MD23`
    a `DummyMotors` ho zámyslně nemají (žádná smyčka na pozadí), takže se u nich tlačítko neukáže.
    Řádek panelu má `ToggleCommand`, stav `OK` / `STOP` / `CHYBA`. U motorů se před zastavením
    posílá `Drive(0,0)`.
  - **Rozhodnutí:** vypnutí **nepřežije** start runtime (pipeline si senzory spouští sama) — na
    žádost autora, aby nevznikal další skrytý stav. Vypínat se má až za běhu.
  - **Ověřeno:** `ARBot.Common.Tests` **686 prošlo / 0 selhalo** (6 nových testů na životní cyklus
    senzoru), `ARBot.HAL.Tests` 35/0 bez úprav, build `x64`. Logika řádku ověřena headless proti VM
    z aplikace (11 kontrol: Stop→STOP, nulová rychlost jen při zastavení, znovuspuštění,
    neovladatelný senzor bez tlačítka). **Neověřeno za běhu: vykreslení tlačítka v panelu** —
    panel je připnutý a kliknutí v Avalonii nejde zautomatizovat, potřebuje jeden pohled.
  - **Odkazy:** [Views/README.md](../Src/ARBot/Views/README.md#stopstart-jednotlivého-senzoru-21-8-2026).

- **Přístroje do fúze + A/B: gating není zácpa, korekce se přijímají a přesto nekonvergují.**
  Doplněny tři věci, které při ranním rozboru chyběly (zadání „pusť se do toho"):
  - **`MeasurementDiagMsg` se konečně publikuje** (verze 2, `FusionProcessor` za parametrem
    `measdiag=`; `true`/`*` = vše, jinak seznam podřetězců zdroje, typicky `measdiag=MapCorr`).
    Nese navíc **verdikt** `Accepted` / `GatedOut` / `TooOld` — samo „nepřijato" nerozliší „přišlo
    pozdě" od „zamítl gating", a to jsou dvě různé diagnózy. Verdikt se hlásí až když uzel vypadne
    z okna historie (do té doby se přepočítává), `TooOld` hned.
  - **`MapCorrelationMsg.DroppedByFusion`** (verze 2, vždy, bez parametru) + telemetrický sloupec
    „korel zahozeno fuzi" — kumulativní počet korekcí zahozených pro stáří. Právě proto, že past
    byla „`Reason = Ok` svítí a do fúze nedojde nic".
  - **`mapcorrsend=`** — přepínač posílání korekcí z příkazové řádky, aby šlo měřit A/B se stejnou
    zátěží. Drát `fusion.Output → stream` mimochodem nikdy neexistoval (fúze dosud neemitovala nic),
    takže první A/B běh byl naprázdno; doplněno.
  - **Výsledek A/B** (2× 30 s, Release, dvě mapy, jediný rozdíl `mapcorrsend=`): 146 korekcí,
    **126 přijato (86 %)**, 20 zamítl gating (NIS až 11,3), **0 zahozeno pro stáří**. Hlášený
    posun přitom klesl jen z 0,411 na 0,376 m (8 %), zatímco bez korekcí drží 0,40 m; trajektorie
    se mezi běhy rozešla o 1,9 m. Takže: **gating to nebrzdí** a korekce **autoritu mají**, ale
    hlášený posun nekonverguje — zbývá vysvětlení, že důkazní oblak je z devíti desetin historie
    zapsaná staršími pózami. Lék je stejný jako na rostoucí cenu cyklu: omezit paměť důkazů
    (okno kolem robotu). 14 % zamítnutých gatingem je navíc třetí nezávislý doklad, že σ korelace
    je moc optimistická.
  - **Ověřeno:** sada `ARBot.Common.Tests` **680 prošlo / 0 selhalo** (13 nových testů, jeden
    z nich rovnou opravil můj chybný model prahu zahození — `tBase` není „nejnovější mínus okno",
    viz doc), `ARBot.HAL.Tests` 35/0, build `x64` Debug i Release bez chyb, telemetrická tabulka
    postavena nad záznamem (4 947 řádků) — nové sloupce registr nerozbily.
  - **Odkazy:** [map-correlation-localization.md](map-correlation-localization.md#přístroje-verdikt-měření-a-zpětná-vazba-o-zahození),
    záznamy `records/20260821-095328.rec` (A) a `…-095415.rec` (B).

- **Rozbor záznamu `20260821-085733.rec`: zahazování korekcí a poměr vlivu proti GPS.** Autorův
  odhad („zahazuje se to kvůli latenci, 1:400 nebude reálné, korelace chodí řídce") vyšel ve všech
  třech bodech, ale první má jinou příčinu, než to vypadá. Měřeno nad indexem záznamu a dekódovanými
  `MapCorrelationMsg`/`Info`, plus kontrolní běh v Release (`20260821-090853.rec`).
  - **Zahazování potvrzeno:** 12 měření z 5 posledních 6 cyklů, opoždění 3 031–3 225 ms proti oknu
    3 000 ms. **Ale ten záznam je Debug build** (pozná se po hlášce `Run + zaznam do:` z
    `Debug.WriteLine`), a skórovací smyčka je v Debugu ~6,8× dražší na buňku (36 vs 5,3 µs).
    V Release stejná scéna: 53 cyklů, latence p50 179 ms, **0 zahozených**.
  - **Co zůstává i v Release:** důkazních buněk je 17 400 (v Debug běhu 48 800) a roste s ujetou
    dráhou — devět desetin důkazu je historie zapsaná staršími pózami. Na ARM to je právě to pásmo,
    kde latence přeskočí o celou periodu snapshotu. Strop na počet buněk je potřeba bez ohledu na build.
  - **1:400 → ~35:1** (těsná osa; ~18:1 volná): σ GPS 2,12 m je 2D radiální proti 1D osovému měření
    korelace (per osu je 1,5), naměřená σ korelace je 0,150 ne 0,105, a hlavně se nepočítala kadence
    (GPS 5 Hz vs korelace 1,74 Hz). Oprava zapsána do [decisions.md](decisions.md).
  - **Otevřené:** 158 přijatých měření za 30 s a hlášený posun přesto neklesá (`dx` drží 0,35–0,50 m).
    Nejde rozhodnout, jestli je to dlouhý chvost historie v gridu, nebo gating — protože
    `MeasurementDiagMsg` se **nikde nepublikuje** (jen je v katalogu), `DroppedTooOld` není
    v telemetrii a `SendCorrections` nemá parametr, takže A/B „stejná zátěž bez korekcí" nejde spustit.
  - **Odkazy:** [map-correlation-localization.md](map-correlation-localization.md#naměřeno-21-8-2026-debug-vs-release-nad-dvěma-záznamy).

- **Korelátor zapnutý v profilech virtuálního HW** (`mapcorr=true` i v profilu bez `visionmap=`).
  Default v kódu zůstává `false` — rozhodnutí z 20. 8. platí (korelátor nic neřídí a stojí ~čtvrt
  jádra), zapnuto je to jen tam, kde se právě testuje. `SendCorrections` je `true` už z defaultu,
  takže korekce jdou do fúze; **pozor, tři podmínky z [decisions.md](decisions.md) pro pouštění
  korekcí naostro nejsou splněné** — v simulaci je to na testování, ne k jízdě na reálném HW.
  - **Ověřeno za běhu:** self-test 10 s s `mapcorr=true` a záznamem → v indexu **16
    `MapCorrelationMsg`** (proti 18 `OccupancyGridMsg`), tj. stupeň se opravdu zakládá a publikuje.
    Testovací záznam smazán.

- **Posunutá kopie syntetické testovací mapy.** Nový soubor
  [OSM/SyntetickyKoridorPosunuty.osm](../OSM/SyntetickyKoridorPosunuty.osm) — kopie
  `SyntetickyKoridor.osm`, ve které je každý uzel náhodně posunutý proti originálu
  (rovnoměrně v kruhu o poloměru **max 1 m**, skutečný posun 0,66–0,99 m). Šířky uzlů ani
  topologie cest se nemění, mění se jen geometrie — koridor už tedy nemá přesně pravoúhlé
  zlomy ani přesně zadané délky.
  - **Načpak to je:** druhá mapa pro testovací sestavu korelace (jedna mapa do renderu
    virtuální kamery, druhá do korelátoru) — místo vnucené chyby pózy, viz záznam 19. 8.
  - **Jak je to spočítané:** posun se aplikuje v lokálních metrech a zpět do LLA se převádí
    přesnou kopií `GeoReference.ToLLA` (WGS84 přes ECEF), aby souřadnice seděly na to, co
    počítá aplikace. Generátor byl jednorázový skript mimo repozitář; **tabulka posunů
    (orig x/y → dx/dy → nové x/y) i seed jsou zapsané v hlavičce vzniklého `.osm`**, takže
    soubor je reprodukovatelný a jde z něj odečíst zavedená chyba.
  - **Ověřeno:** validní XML, `<way>` bloky bit-shodné s originálem, posun každého uzlu po
    zaokrouhlení lat/lon na 8 desetinných míst stále ≤ 1 m. **Nezkoušeno za běhu aplikace.**

- **Dvě mapy pro test korelátoru: `visionmap=`** (dokončení návrhu z 20. 8. — [virtual-hw.md](virtual-hw.md#dvě-mapy--vnucená-chyba-do-mapy-pro-kameru)).
  Virtuální kamery renderují z mapy z nového parametru `visionmap=<cesta.osm>`, když je zadaný, jinak
  dál z `map=`. Vnucená chyba je tím **v datech**, ne v pozorovateli — tedy to, co `poseerror=` dát
  nemohl (posunutí odhadu posune i obraz, smyčka je kruhová).
  - **Jak:** `ARBotRuntime.VisionRoadNetwork` / `VisionMapMessage` vedle navigační sítě;
    `CameraRoadNetwork = VisionRoadNetwork ?? RoadNetwork` jde do `VirtualHWOptions.Network`, odkud si
    ho bere `RoadScene`. Do fúze, navigace ani korelace vizuální síť **nevstupuje**.
  - **Proti návrhu:** návrh počítal s posunutým počátkem téže sítě (jeden řádek); vyšlo z toho
    **druhý `.osm`**, protože umí libovolnou deformaci, ne jen translaci, a vnucená chyba je pak
    zapsaná v souboru (reprodukovatelná, odečitatelná). Dvojice
    `SyntetickyKoridor.osm` + `SyntetickyKoridorPosunuty.osm` je tím rovnou hotová sestava.
  - **Počátek lokální ENU roviny určuje dál jen `map=`.** `visionmap=` na něj nesahá — jinak by se
    lišil počátek, ve kterém se počítá, od toho, který se zaznamená. Důsledek: `visionmap=` bez `map=`
    virtuální HW nerozjede, a to je záměr.
  - **Do streamu ani do záznamu nejde** (žádost). Záznam má popisovat, co robot věděl a viděl, ne
    kulisu; druhá `MapMsg` ve streamu by navíc přepsala navigační (odběratelé drží poslední podle typu)
    a ve View by z ní vyšel jiný počátek. World view si ji proto bere přímo z runtime
    (`WorldViewDocument.SetVisionMap`) — při otevření a při změně sezení, takže ji dostane i pohled
    otevřený před Startem.
  - **Nová vrstva „Mapa (vize)"** ve World pohledu: navigační síť fialový pás, vizuální mapa **oranžová
    kontura** nad ním; mezera *je* vnucená chyba. Obrázek: [visionmap-world-view.png](media/visionmap-world-view.png).
  - **Narazil jsem na to, že Mapsui 5.1 výplň polygonu nevypne** — `VectorStyle.Fill = null` ani
    `new Brush(alfa 0)` nepomůže, ploška se vykreslí **bíle** a navigační síť pod ní zmizí (dvě verze
    snímku to ukázaly). Řešení: z tvaru se bere `Geometry.Boundary` a kreslí se jako `VectorStyle.Line`.
  - **Přidán `st_world=true`** do self-testu (otevře World a nechá ho aktivní), aby se mapové vrstvy
    daly ověřit a nasnímat bezobslužně — jinak by na to nebyla cesta.
  - **Ověřeno za běhu** (`x64`, self-test, žádný HW): A/B se stejným `map=`, jednou bez `visionmap=`
    a jednou s ním → robot-centrický grid se prokazatelně liší, zopakované A je identické (takže to
    není šum renderu). Snímek World pohledu ukazuje obě mapy s rozestupem ≈ 1 m. Build `x64` i `OrangePI`.
  - **Po prvním spuštění hlásilo `virtualni HW: mapa neni k dispozici (parametr map=) -> zadny HW`** —
    nešlo o vadu kódu, ale o **argumenty**: v `launchSettings.json` se slepily dva příkazové řádky, takže
    `map=` bylo dvakrát a `Program.GetParam` bere **první** výskyt (cesta `D:\Work\...` z jiného stroje);
    druhá, relativní `map=OSM/...` se navíc řeší proti pracovnímu adresáři, ne proti repu. Reprodukováno
    (0 snímků proti 21 s opravenými argumenty). Opraveno: absolutní cesty + samostatný profil
    „virtualni HW + dve mapy (visionmap)". A hláška teď říká, **co přesně** chybí
    (`DescribeMissingMapReason`) — nenalezená `map=` vs. `visionmap=` bez `map=` vs. žádná mapa.
  - **Otevřené:** posun uzlů v `SyntetickyKoridorPosunuty.osm` je **náhodný per uzel**, ne tuhá
    translace — `MapCorrelator` hledá jedno 3-DOF `(dx, dy, φ)` na celý grid, takže tady nemá jednu
    správnou odpověď a dostane vážený kompromis podle úseků právě v gridu. Na falsifikovatelnou
    předpověď „`d` → vnucený posun" je potřeba mapa posunutá **jako celek**; posunuté uzly zkoušejí
    spíš robustnost proti deformaci. Viz [map-correlation-localization.md](map-correlation-localization.md).

## 2026-08-20

- **„Při řídkém důkazu propustí hlídač volnou osu" — dohledáno a rozhodnuto NEOPRAVOVAT zvlášť.**
  Vypadalo to na samostatnou vadu; po změření je to **třetí stopa téhož problému** jako otevřený
  úkol č. 1. Beze změny kódu, jen měření a dokumentace.
  - **Co se změřilo:** profil skóre podél volné osy nad skutečnými snapshoty gridu ze záznamu
    (stejným kódem jako robot, nástroj mimo repozitář). Skóre podél volné osy **není ploché** —
    klesá vždy, ale u malého oblaku výrazně strměji: při posunu 2,5 m spadne na 0,58 (2 214 buněk)
    proti 0,82 (18 465 buněk).
  - **Není to o řídkosti.** Hustota je ve všech případech shodná (~230 buněk/m², ~57 % zaplnění)
    a podíl buněk mimo cestu taky (59–65 %). Rozhoduje **prostorový rozsah**, hlavně napříč:
    2,20 m proti 10,84 m — a 2,20 m je *méně než šířka cesty*. Pojmenování „řídký důkaz" bylo tedy
    od začátku špatné.
  - **Mechanismus:** u velkého oblaku leží většina buněk daleko od okraje cesty. Ty souhlasí
    u každého kandidáta, nic neurčují a jen **ředí procento** — posun s ním hne málo, konkurent
    zůstane u vrcholu, hlídač správně zhasne. Malý oblak žádnou nudnou buňku nemá, takže posun
    procentem hne hodně a hlídač propustí. Skóre se nezhoršilo proto, že by malý oblak věděl víc,
    ale proto, že nemá co ředit.
  - **Proč je to tentýž problém:** skóre je **normalizované**, takže o množství důkazu za sebou
    neví nic — a σ z jeho zakřivení (× konstantní `α`) to nemůže vědět taky. Proto vyjde pro malý
    oblak σ **menší** (0,1412 proti 0,23–0,29 m): větší jistota tam, kde je podkladu nejmíň. Jako
    s anketou — tři dotázaní se stoprocentní shodou vypadají lépe než tři tisíce s 94 %.
  - **Rozhodnutí (autor):** připsat k úkolu č. 1 a neřešit zvlášť. Až se σ naučí počítat, kolik
    informativního důkazu za ní stojí, případ zmizí sám (velká σ → strop σ podélnou osu potlačí →
    hlídač marže není potřeba). Opravovat to teď zvlášť by znamenalo přidat další ruční práh, což
    dokumentace projektu sama zakazuje. Naléhavost nízká: korekce vypnuté, nastane to jednou za pět
    běhů na jediný cyklus, hodnota byla správná — *ale* ve virtuálním HW je hodnota přišpendlená
    cirkularitou renderu, takže to není důkaz správnosti, jen absence protidůkazu.
  - **Vyzkoušeno a nefunguje:** poměrové přeformulování hlídače (marže volné osy proti marži určené
    osy na tomtéž oblaku, aby se ředění vykrátilo) — poměr vyjde 0,27 proti 0,10–0,13, takže rozumný
    práh problémový cyklus pustí taky. Zapsáno, ať se to nezkouší znovu.
  - **Odkazy:** [map-correlation-localization.md](map-correlation-localization.md) →
    „Proč malý oblak obelže hlídač" (obrázky obou oblaků, tabulka, mechanismus, nejlevnější pojistka
    kdyby byla potřeba dřív). Bez commitu.

- **Latence korekce proti oknu historie EKF** (podnět autora: „v .rec jsem viděl, že korelace trvá
  cca 800 ms, vzhledem k 1s oknu u EKF je to dost na hraně"). Měl pravdu a to číslo situaci ještě
  podceňovalo. Beze změny kódu, jen měření a dokumentace.
  - **Naměřeno** z indexu záznamu (`ArrivalTicks − CaptureTicks`): celá latence korekce je
    v **Debugu p50 1 427 ms** (max 1 807), tedy **51 z 55 korekcí by EKF zahodil** jako starší než
    okno 1 s. V Release p50 194 ms (max 294), nic nad oknem — rezerva ~3,4×.
  - **⚠️ Zahození je neviditelné:** `Enqueue` starší měření zahodí a jen zaloguje `Debug.WriteLine`,
    což je `[Conditional("DEBUG")]` → v Release neprojde nikam a počítadlo neexistuje. Telemetrie
    přitom dál hlásí `Reason = Ok`, takže by to vypadalo, že funkce jede. Před měřením na OrangePI
    je potřeba to zviditelnit, jinak měření nic nerozliší.
  - **Proč je Debug/Release rozdíl tak velký:** izolovaně (tentýž snapshot, shodné skóre) trvá
    `CorrelationScorer.Scan` 523–583 ms v Debugu proti 118–131 ms v Release = **4,3×**. Je to
    vlastnost tvaru práce: horká smyčka udělá ~10–12 M iterací a v každé třikrát sáhne do pole přes
    property a zavolá `TryIsRoad`. Release to inlinuje a drží lokály v registrech, Debug má
    z každého přístupu skutečné volání (`DisableOptimizations`).
  - **Důležitější než ten poměr:** latence se zhorší **víc** než výpočet (7,4× proti 5,5×), protože
    v Debugu cyklus (696 ms) přeteče periodu snapshotu (500 ms) → využití 1,39 → fronta se zasytí.
    Ověřeno aritmeticky: 228 + 696 = 924 ms proti naměřeným 1 427, rozdíl ≈ jedna perioda čekání.
    **Návrhový důsledek:** cíl není „cyklus pod 1 s", ale „cyklus pohodlně pod 500 ms" — při
    přiblížení k periodě snapshotu se okno prolomí skokem, ne postupně.
  - **Odkazy:** [map-correlation-localization.md](map-correlation-localization.md) → „Latence korekce
    proti oknu historie EKF". Bez commitu.

- **Zviditelnění zahazovaných měření ve fúzi** (rozhodnutí autora po předchozí odrážce). Sada
  **666 prošlo, 4 skipy, 0 selhalo**, build 0 chyb.
  - **Hotovo:** `AsyncFusionEngine.DroppedTooOld` a `DroppedTooOldBySource()` — počítadlo měření
    zahozených jako starší než okno historie, rozpadlé podle `Source` (aby šlo odlišit podezřelé
    „MapCorr" od běžného opozdělého GPS fixu). `Diagnostics()` to ukázat nemůže: zahozené měření do
    bufferu nikdy nevstoupí. Hláška o zahození jde nově přes **`Trace.WriteLine`**, takže dorazí do
    záznamu i v Release. +5 testů na počítadlo, +1 integrační (zahození → `Info` v proudu).
  - **`ARBotRuntime.Log` NEvznikla** — autor to zamítl správně: nepřidávala by mechanismus, jen
    jméno, a `ARBot.Common` na aplikační vrstvu sahat nesmí, takže právě tam, kde to bylo potřeba,
    by se použít nedala. Platí jedno pravidlo pro obě vrstvy: `Trace.WriteLine`. Zapsáno do
    [record-replay.md](record-replay.md) i s tabulkou „kdy Trace a kdy Debug".
  - **Ověřeno mimochodem:** `TRACE` je definované i v Release (doplňuje ho SDK), přestože
    `ARBot.Common.csproj` ho explicitně uvádí jen v Debug konfiguraci — zkontrolováno na příkazové
    řádce překladače (`/define:TRACE;IsX64;RELEASE;...`).
  - **⚠️ Nedořešeno:** hlášky ze **startu** (načtení mapy, `poseerror=`, vložení počáteční pózy) do
    záznamu pořád nedorazí — most se připojuje až na konci `WireRun`, o ~170 řádků wiringu později.
    Převedl jsem je na `Trace.WriteLine`, ale bez přesunu zapojení mostu (nebo pufrování) jdou jen
    do debug outputu. Popsáno v [record-replay.md](record-replay.md).
  - **Opravena latentní vada testu**, kterou to odhalilo: `AsyncFusionEngineConcurrencyTests`
    tvrdil uvnitř spotřebitele `Assert.That(rs, Is.Not.Null)`, tedy že spotřebitel vždy stihne
    zůstat v okně 1 s, zatímco producent žene 25 s modelového času co nejrychleji. Při zatížení
    stroje producent vyhraje, staré časy se prořežou a `GetStateAt` **správně** vrátí `null` — test
    pak padal podle vytížení CPU (2 ze 3 běhů celé sady; izolovaně vždy prošel). Deklarovaný záměr
    testu je „bez výjimky a bez deadlocku", takže tvrzení bylo mimo jeho vlastní kontrakt. Nově se
    null toleruje a místo toho se hlídá `answered > 0`, aby test nezhloupl na „všechno null, nic se
    neověřilo". Sada 5× po sobě zelená. *Poznámka: na pomalejším stroji (OrangePI, CI) by to padalo
    i beze mne.*


- **Korekce zapnuté, okno EKF na 3 s — a hláška o zahození doplněná** (autor zapnul
  `MapCorrelatorConfig.Enabled = true` a `FusionConfig.HistoryWindow = 3 s`, v logu ale dál viděl
  zahazování `MapCorr`). Sada **667 prošlo, 4 skipy, 0 selhalo**, build 0 chyb.
  - **Z logu šlo hned vyloučit okno jako příčinu:** `MapCorr @ 11:59:21.196 (tBase=11:59:21.628)` je
    proti `tBase` staré jen **432 ms**, ne 3 s. Protože `tBase ≈ nejnovější měření − okno`, znamená
    to, že korekce byla opožděná o ~3,4 s — tedy latence, ne velikost okna. Prodloužení okna proto
    nemohlo pomoct a při větším okně navíc roste přepočítávaný ocas.
  - **Hláška teď nese typ, hodnotu a hlavně O KOLIK bylo pozdě** (žádost autora „bylo by pěkné říct
    i jaké měření bylo zahozeno"):
    `[Fusion] zahozeno merenie starsi nez okno historie: AxisOffsetMeasurement 'MapCorr' @ 11:59:21.196
    z=[12.345] - opozdeno o 3804 ms za nejnovejsim (11:59:25.000), okno je 3000 ms (tBase=11:59:21.900)`.
    Typ je podstatný: z korelace chodí **tři různá** měření (dvě osová + kurz). „Opozdeno o N ms
    proti oknu W ms" je akční číslo — řekne, jestli pomůže větší okno nebo rychlejší výpočet.
  - **Test odhalil skutečnou vadu v mém kódu:** hláška sahala na `nodes[Count-1]`, ale `Initialize*`
    uzly promaže, takže buffer je prázdný i u inicializovaného filtru → index −1. V provozu by to
    shodilo první opožděné měření po inicializaci. Opraveno (`nodes.Count > 0 ? … : tBase`) a
    pokryto testy pro obě větve (prázdný i neprázdný buffer).
  - **Aktualizován test i dokumentace:** `Vychozi_JeVypnuty` → `Vychozi_MaZapnuteKorekce` (ten test
    je tam schválně, aby stav přepínače byl vědomé rozhodnutí; teď nese datum a důvod). Srovnána
    čtyři místa v `CLAUDE.md` a specifikaci, která ještě tvrdila „korekce jsou vypnuté".
  - **Nejakutnější otevřená vada při zapnutých korekcích:** chybí **tvrdý limit korekce za cyklus** —
    `MaxOffsetM` omezuje naměřený posun, ne aplikovaný krok, takže při malé σ proti velkému `P` může
    filtr aplikovat skoro dva metry v jednom updatu. Vyzdviženo ve specifikaci.
  - **Odkazy:** [AsyncFusionEngine.cs](../Src/ARBot.Common/Fusion/AsyncFusionEngine.cs),
    [map-correlation-localization.md](map-correlation-localization.md). Bez commitu.

- **Ovlivňují korekce polohu robota? — změřeno nad `20260820-122026.rec`** (pozorování autora:
  „v Release to nezahazuje, ale nezdá se mi, že by korelace ovlivňovaly pozici robota"). Měl pravdu,
  a příčina je v zadání experimentu, ne v korelátoru. Beze změny kódu, jen měření a dokumentace.
  - **Naměřeno:** korekci poslalo **67 ze 67** cyklů (všechny tři složky), ale stav zareagoval aspoň
    30 % tvrzeného posunu jen **3×**. Součet tvrzených posunů 10,41 m proti 1,83 m skutečných do
    250 ms (17,6 %, a většina z toho je jízda, ne odezva).
  - **První korekce se aplikovala** — stav uskočil v jednom 100 ms tiku přesně o tvrzených 0,800 m
    (zesílení ≈ 1, `P` bylo po startu volné). Od druhé už jemná stopa v 10 Hz nemá v okamžiku
    korekce **žádnou nespojitost**.
  - **Vyvrácena moje vlastní obava:** vyslovil jsem hypotézu, že ta jedna přijatá korekce mohla filtr
    zamknout mimo pravdu. Neplatí — systematický posun stavu proti GPS je **0,141 m** při standardní
    chybě průměru **0,152 m** (šum virtuální GPS σ = 2,12 m, 194 fixů). Tedy v šumu; filtr jede na
    GPS a zůstává na pravdě.
  - **Ten experiment vyjít nemůže, a je to vlastnost zadání.** Chyba pózy byla vnucená z UI virtuální
    kamery, ale je **fiktivní** — virtuální GPS měří simulovaného robota, tedy pravdu, a tu chybu
    popírá. Správně fungující filtr *má* dát přednost GPS. Ta jedna korekce, co prošla, odtlačila
    odhad 0,8 m **od** pravdy a GPS ho vytáhla zpět. Navíc se hlášený posun nemůže vynulovat ani
    principiálně: kamera renderuje z odhadu, takže posunutí odhadu posune i obraz — proto `Dx` stojí
    konstantně na 0,800. Na ověření, že korekce pracují, musí být korelace jediná absolutní
    reference: zhoršit/vypnout GPS (což je i skutečný účel funkce), nebo vnutit tutéž chybu i GPS,
    nebo měřit nad reálným záznamem.
  - **Proč od druhé nic — hypotéza, ne fakt:** gating. σ ≈ 0,10 m, první korekce prošla při velkém
    `P`, ale **tím ho sama stáhla** na ~σ²; pak `S = P + R ≈ 2σ²` a posun 0,28 m dá NIS ≈ 3,5–3,6
    proti prahu 3,84. Strukturální past: **sebejistý korelátor tvrdící velkou chybu si ji sám
    zamkne** — čím větší chybu najde, tím spolehlivěji ji gate zamítne.
  - **⚠️ Potvrdit to nelze** — v záznamu není NIS ani příznak přijetí. `MeasurementDiagMsg` přitom
    nese přesně `Source`, `Z`, `DiagR`, `Nis`, `Accepted`, ale **nikdo ji nepublikuje**; je to mrtvý
    DTO. Zapojit ji je doporučený další krok.
  - **Mimochodem:** `MapMsg` drží souřadnice ve **stupních** (`LatDeg`), zatímco `RoadNetwork` uzly
    v **radiánech** (`LLA.FromDegrees` v `GraphBuilder`) — na tom si při analýze záznamu snadno
    naběhnout (mně se to stalo). `GPSState.Latitude/Longitude` jsou stupně.
  - **Odkazy:** [map-correlation-localization.md](map-correlation-localization.md) → „Co virtuální HW
    o funkčnosti korekcí ukázat nemůže". Bez commitu.

- **Návrhová rozvaha: korelace jako odhad posunu mapa↔GPS** (úvaha autora: „GPS může kecat, mapa může
  být špatně nakreslená do tvaru i polohy — to pozorování kamerou je vlastně to nejpřesnější, co se
  týče pozice robota vůči cestě"). **Zapsáno jako návrh k rozhodnutí, kód nedotčen** — viz
  [decisions.md](decisions.md).
  - **Jádro:** kamera neměří polohu, měří **vztah k cestě**. Podporují to naměřená čísla z 19. 8.:
    příčná chyba nalezena s přesností jednotek **milimetrů**, podélná na přímé cestě **vůbec**.
    Dnešní `(Dx, Dy)` slévá tři věci: polohu robota napříč cestou, tvar cesty v mapě a umístění celé
    mapy vůči GNSS rámci.
  - **Návrh autora:** nový stav filtru — aditivní posun `d` mezi rámcem GPS a rámcem mapy, krmený
    korelací. Obě role, které autor chce, padnou na dvě složky s různou observovatelností: napříč
    pořád, podél jen na struktuře (odbočka, ohyb) — tedy „odbočení zpřesní pozici" je doslova
    observovatelnost podélné složky.
  - **Co jsem k tomu přidal:** atribuce (mapa vs. GPS) není potřeba ani možná — `d` je prostě
    transformace, která srovná GPS s mapou. Aplikovat ho **na mapu, ne na robota**, aby póza
    a ukotvení gridu neskákaly (jinak se vrátí kolo „skok pózy → zahodit grid → divná σ"). A do EKF
    místo vedle něj, protože rozdělení „chyba je v GPS" vs. „v mapě" pak vypadne z kovariancí samo
    místo ručního pravidla. Rozhodující konstanta je **procesní šum na `d`**.
  - **Rozpouští to gating** naměřený téhož dne: filtr zamítá to, co neumí vysvětlit; jak nesouhlas
    dostane stav, přestane být odlehlý a stane se z něj informace.
  - **Námitka autora a její vyřešení:** „když posuneš mapu, musím dostat novou mapovou zprávu".
    Platí na naivní čtení, ale `MapMsg` má **jediného konzumenta** — `WorldViewDocument` (kreslení).
    Řídicí cesta bere in-process `RoadNetwork`. Graf se tedy nepřeposílá nikdy; `d` jsou **dva
    doubly** v `RobotStateMsg` (verze +1) a konzumenti si posun přičtou sami.
  - **Dvě námitky autora, obě věcné, obě zapsané:** (1) *posun ovlivní naplánovanou trasu i lokální
    plán* — míří na slabinu mého triku „aplikovat na mapu": ten zachrání grid, ale **mrkev se posune
    tak jako tak**, a mrkev robota řídí. Přeprodal jsem to. Trasa jako posloupnost hran se ale nemění
    (topologie); mění se „na které hraně jsem", což je právě to, co má korelace spravit. Léčba je
    rychlostní limit na Δ`d` — a to je ten „tvrdý limit korekce za cyklus" z otevřených úkolů, jen
    aplikovaný na posun, kde sedí lépe. (2) *bude se to blbě prezentovat* — UI je řešitelné a zlepší
    to (kreslit **použitou** mapu; zbylá mezera proti podkladu OSM je přímo ten posun, dnes nevidět),
    ale **pojmová cena je trvalá**: dva rámce, a každé číslo musí říct, ve kterém je.
  - **Zaostřené rozhodnutí:** ty námitky jsou cena stavového řešení. Jednodušší varianta „příčný
    offset jen do lokální navigace, EKF obejít" je **neplatí** — proto je doporučená jako **první
    krok** a stavová až po měření nesouhlasu GPS↔mapa na **reálném** záznamu. Zatím nevíme, jestli
    stavové řešení řeší problém, který v praxi máme, nebo problém, který si umíme představit.
  - **Důsledek pro plán:** otevřený úkol č. 1 (σ slepá k množství důkazu) tímhle nabývá na
    důležitosti — rozdělení mezi pózou a `d` řídí poměr rozptylů. A dokud se o návrhu nerozhodne,
    nemá smysl dolaďovat současné chování korekcí.

- **Korelace se ve výchozím stavu vůbec nepočítá** (`mapcorr=false`) **a `Enabled` → `SendCorrections`**
  (podnět autora: „vzhledem k tomu, že se to zatím nepoužívá, mi přijde zbytečné i korelaci počítat —
  lze to nějak jednoduše vypnout?"). Odpověď byla: **nešlo**, a přepínač, který tak zní, to nedělal.
  - **Nález:** `MapCorrelatorConfig.Enabled` se testuje **až za celým výpočtem** — přeskočí jen
    `SendMeasurements`. Sken, rastr, důkazní seznam i kovariance se spočítaly vždycky, takže
    `false` neuspořilo **nic**. Sám jsem na tu záměnu naletěl: psal jsem „korekce jsou vypnuté" ve
    chvíli, kdy korelátor spaloval 126 ms na cyklus (~čtvrt jádra na x64, na ARM víc).
  - **Hotovo:** parametr `mapcorr=true/false` (default **false**) rozhoduje, jestli se ten stupeň
    v `WireRun` vůbec založí — při `false` nevznikne ani vlákno, ani fronta, ani rastr. A přejmenování
    `Enabled` → `SendCorrections`, aby dva různé přepínače měly dvě různá jména; u obou je v kódu
    i v dokumentaci napsané, že „posílat" není totéž jako „počítat".
  - **Ověřeno za běhu:** bez parametru **0** `MapCorrelationMsg` v záznamu (grid se publikuje dál,
    21 zpráv), s `mapcorr=true` jich je 21. Build 0 chyb, sada **667 prošlo, 4 skipy, 0 selhalo**.
  - **Proč default false:** korelátor dnes nic neřídí (korekce jsou neúčinné — viz odrážky výš),
    telemetrii nikdo nečte a návrh je pod revizí, takže jediné, co produkuje, je zátěž. Kdo se
    k tomu vrátí, zapne si to parametrem; stav je navíc z každého záznamu poznat na první pohled
    (přítomnost `MapCorrelationMsg`).
  - **Odkazy:** [map-correlation-localization.md](map-correlation-localization.md) (tabulka „dva
    přepínače"), [CLAUDE.md](../CLAUDE.md). Bez commitu.

- **Rozvaha: korelace přes FFT?** (dotaz autora). Zapsáno do specifikace k otevřenému úkolu č. 1,
  kód nedotčen. Závěr: **jako zrychlení téhož nejspíš prohraje, jako jiný estimátor by vyhrála.**
  - **Proč ne rychlost:** FFT dá korelaci pro *všechny* posuny, ale dnešní sken je postavený na tom,
    že je nechce — hierarchicky (1 325 kandidátů proti 512² = 262 144), řídce (`Stride = 4`, ~5 150
    z 20 600 buněk) a v okně ±50 buněk. Rotace navíc zůstane vnější smyčkou (FFT umí translaci),
    normalizace „buňka mimo rastr se přeskočí včetně jmenovatele" potřebuje **druhou** korelaci
    s maskou, a kvůli cyklické konvoluci je potřeba padding 456² → 512².
  - **Proč možná ano:** dala by celou **plochu skóre** místo tří sond Hessiánu. Přímo je to
    nedostupné (~210 M vyhodnocení, odhadem ~1,9 s na jeden úhel), FFT to zvládne čtyřmi
    transformacemi. Míří to na tři největší otevřené vady naráz: vychýlenou `TightAxisAngle` (změřit
    směr hřebene místo fitu kvadratiky na „tent"), heuristický hlídač nejednoznačnosti (detekovat
    vícemodálnost pořádně) — a hlavně ten **jmenovatel pro každý posun**, který FFT musí spočítat
    kvůli normalizaci, **je efektivní množství důkazu**, tedy přesně ta veličina, ke které je σ dnes
    slepá.
  - **Nepřeprodávat:** FFT dá lepší *měření* plochy, ne lepší *model*. Že skóre není věrohodnost, je
    vada modelu, ne vzorkování.
  - **Cena:** `MathNet.Numerics` je už referencovaná, ale její FFT je managed a na tohle
    pravděpodobně moc pomalá → nativní knihovna, tedy nová externí závislost i pro ARM64.
  - **Kdy:** ne dřív, než padne rozhodnutí o přestavbě. Když vyhraje „příčný offset do lokální
    navigace", hledání se scvrkne skoro na jednorozměrné a FFT je zbytečná.
  - **Fourier-Mellin (návrh autora):** rotaci opravdu **odděluje** a je asi 5× lacinější než FFT na
    každý úhel — námitku „rotace zůstane vnější smyčkou" to boří. Pro tenhle problém tomu ale stojí
    v cestě čtyři věci: (1) **částečné překrytí** — spektra budou dominovaná nosiči (vějíř proti
    hranici rastru), ne strukturou cesty, což je známý režim selhání FMT; (2) **rotace a translace
    jsou tu skutečně provázané** (malá rotace kolem vzdáleného bodu vypadá jako příčný posun) a
    stávající návrh tu vazbu záměrně marginalizuje — nezávislý odhad by ji zahodil; (3) odhad by
    běžel na **jiném kritériu** (magnituda zahazuje fázi; normalizaci ani „přeskoč buňku mimo rastr"
    v |F| vyjádřit nelze); (4) **úhlové rozlišení na hraně** (potřeba 0,5°, FMT typicky 0,5–1°
    a při částečném překrytí horší).
  - **Kde FMT naopak sedí:** jako **hrubý inicializátor pro široký záběr**. Dnešní záchytný rozsah je
    jen ±2,5 m a ±8°, takže po delším výpadku GNSS nebo po přenesení robota hierarchický sken
    principiálně nedosáhne a korelátor mlčí. Jeden výstřel, široký rozsah, nízká přesnost — a sken to
    dojemní. Je to zároveň chybějící kus otevřeného úkolu „eskalace stavu *lokalizace nepodložená
    mapou*", kam jsem to připsal jako kandidáta.
  - **Odkazy:** [map-correlation-localization.md](map-correlation-localization.md) → „Korelace přes
    FFT" (včetně FMT) a otevřený úkol o eskalaci. Bez commitu.

- **Oprava návrhu testovací sestavy: dvě mapy** (úvaha autora: „problém je tedy v systematické chybě,
  kterou zavádí posunutá kamera — správnější by bylo mít dvě mapy, jednu na které naviguje robot
  a druhou posunutou/zdeformovanou, co vidí kamera"). **Návrh, neimplementováno**; zapsáno.
  - **Proč je to lepší:** `poseerror` vnucuje chybu do „kameriny představy o tom, kde je", což
    fyzikálně **neexistuje** — a protože kamera renderuje z odhadu, posunutí odhadu posune i obraz.
    Odtud ten kruh (`Dx` stálo celý běh na 0,800). Posunutá mapa je naproti tomu **reálný jev**
    (mis-georeferencovaná OSM), takže vnucení chyby tam měří skutečnou hypotézu.
  - **Klíčový důsledek:** hlášený posun zůstane konstantní, ale z *poctivého* důvodu — posunutou mapu
    nelze spravit posunutím robota. Stane se z něj **pravda pro `d`** a jde ověřit falsifikovatelná
    předpověď: `d` zkonverguje k vnucenému posunu, póza zůstane na GPS.
  - **Cena:** jeden řádek. Scéna pro kamery vzniká v `ARBotHW.SetVirtualHW` jako
    `new RoadScene(options.Network, options.Origin)`; stačí posunutý počátek
    (`new GeoReference(origin.ToLLA(-dx, -dy))`). Levnější než `VirtualPoseError`, který jsem dnes
    napsal. Rotace taky levná, obecná deformace chce klonovat síť.
  - **Past:** posun držet **pod polovinou šířky cesty** — grid sleduje kameru, mrkev pravou mapu,
    a při velkém posunu se dostanou do konfliktu (mrkev tahá tam, kde grid říká „mimo cestu").
  - **Tři experimenty, tři místa vnucení** (zapsáno jako tabulka): póza kamery → korelátor odchylku
    *najde* (hotovo, mm); **GPS** → korekce *opraví lokalizaci* (chybí); **mapa pro kameru** → `d`
    *identifikuje posunutou mapu* (chybí). `poseerror` tedy nebyl zbytečný, umí jen první řádek.
  - **A k tomu výpočet nemožnosti + `GateMode.Soft`:** při `Reject` se velký posun absorbovat **nedá**
    — pro 0,8 m a σ 0,105 m vychází „neuskočit" jako σ < 0,135 m a „projít gatingem" jako σ > 0,395 m,
    tedy protiřečící si podmínky. Vysvětluje to naměřené „67 poslaných, 3 zareagovaly" lépe než moje
    hypotéza o zamčení `P`: není to nastavení, je to struktura. Kandidát `GateMode.Soft`
    (`R' = R × NIS/prah`) v kódu **už je** a jeho komentář slibuje přesně tu postupnou absorpci;
    korelační měření jsou dnes na `Reject`. Výměna rizik, ne výhra.
  - **Odkazy:** [virtual-hw.md](virtual-hw.md) → „Dvě mapy",
    [map-correlation-localization.md](map-correlation-localization.md) → tabulka tří experimentů
    a výpočet nemožnosti, [decisions.md](decisions.md).

- **Revize návrhu: přímá korekce pózy stačí, stav pro posun se odkládá** (otázka autora: „je potřeba
  vůbec odhadovat pomocí EKF ten posun? nestačilo by se vrátit k přímému zásahu? ano, bude se
  přetahovat GPS s kamerou, vadí to?"). Vadí to méně, než jsem tvrdil, a stavová varianta stojí víc,
  než jsem přiznával — **závěr v `decisions.md` jsem otočil**. Dokumentace, kód nedotčen.
  - **„Přetahování" není kmitání** — jsou to dvě měření téže veličiny a filtr je zváží podle σ. Poměr
    vah z naměřených hodnot `(2,12/0,105)² ≈ 400`, takže korelace přehlasuje GPS ~400:1 a póza sedne
    na mapu. Nic neosciluje.
  - **A to je pro jízdu žádoucí:** mrkev, trasa i cíle misí jsou mapově relativní, takže póza
    v mapovém rámci dává správnou mrkev vůči cestě. K tomu argument, který jsem dřív nedomyslel —
    **absolutní přesnost je stejně omezená chybou mapy**, takže oddělovat rámce se vyplatí jen
    s použitím pro absolutní polohu, které nejde přes mapu. U tohohle robota takové není.
  - **Jediná vážná ztráta:** při 400:1 přestává být GPS nezávislou kontrolou, takže záchyt na souběžné
    cestě dva metry vedle si unese pózu a nikdo to nezastaví. Jde to ale koupit zpět **levněji než
    stavem** — explicitní strop na nesouhlas s GPS, jedna podmínka v `SendMeasurements`.
  - **Tři podmínky, než to pustit naostro:** honestní σ (jinak přehlasuje GPS na základě jistoty,
    kterou si nezasloužila — to je skutečný problém, ne přetahování), rychlostní limit na aplikovanou
    korekci, a ten strop na nesouhlas s GPS. Plus `GateMode.Soft` místo `Reject`: u přímé korekce je
    nesouhlas **přechodný** (póza se posune do mapového rámce a inovace klesne k nule), takže stačí
    projít tím přechodem — stav k tomu potřeba není.
  - **Co jsem přeceňoval:** (1) „paměť přes výpadky dá jen stav" — po dopočtu slabé, po korekci je `P`
    utažené, jeden GPS fix má zesílení ~0,0025 a korekce odtéká na škále **desítek sekund**;
    (2) výhoda „aplikovat posun na mapu" — zachrání grid, ale mrkev se posune tak jako tak;
    (3) prezentovatelnost — u přímého zásahu problém vůbec nevzniká, takže autorova námitka nakonec
    argumentuje **pro** jednodušší variantu.
  - **Co platí dál:** observovatelnost dvou složek (napříč pořád, podél jen na struktuře), že atribuce
    mapa vs. GPS není potřeba ani možná, ověření dvěma mapami, a výpočet nemožnosti u `Reject`.
  - **Kdy by stav byl potřeba:** až bude použití pro absolutní polohu nezávislou na mapě (návrat do
    depa podle GNSS, hlášení polohy mimo mapový rámec, fúze s jiným zdrojem mapy).
  - **Odkazy:** [decisions.md](decisions.md) (přepsaný zápis, revize označená),
    [map-correlation-localization.md](map-correlation-localization.md) (otevřený úkol přepsán na „tři
    podmínky"), [CLAUDE.md](../CLAUDE.md).

- **Chybná kalibrace kamer je bias, který systém integruje** (závěr autora z dnešního zkoumání).
  Zapsáno; kód nedotčen. Je to **nejhorší případ** už vedené aproximace „časová korelace mezi cykly".
  - **Mechanismus:** chyba extrinsiky posune celý bodový oblak, tedy i grid. Korelátor to naměří jako
    chybu pózy — a protože ta chyba **není odeznívající, ale dokonale korelovaná napříč všemi cykly**,
    zatímco filtr měření bere jako nezávislá, efektivní σ klesá jako `σ/√N` a bias **vyhraje vahou
    počtu**. Výsledek není šum kolem pravdy, ale **posunutá póza držená s falešnou jistotou**.
  - **Naměřený poměr, který mění pohled na celou úlohu:** korelátor nachází příčnou chybu na **5 mm**,
    ale yaw kalibrovaný na 1° zavádí při dohledu 3–6 m **5–10 cm**. Tedy **o řádek víc než vlastní šum
    korelace** — kalibrace je pravděpodobně **dominantní chybový člen**, ne korelátor. Ta
    pětimilimetrová přesnost je bezcenná, pokud extrinsika není dobrá na desetiny stupně.
  - **Rozpad podle složky:** yaw 1° → *L·ε*, tedy 5–10 cm; chyba translace → **1:1**; pitch/roll 1° →
    jen ~`h·δ` = 9 mm, protože hloubka se *měří* a rotací skutečných 3D bodů se vodorovná složka
    posune málo (mění to ale klasifikaci, a tedy zdánlivé okraje cesty — nekvantifikováno).
  - **Padá to do téhož koše** jako posunutá mapa a bias GPS: tři přispěvatelé, jeden pozorovatelný jev,
    z jednoho měření neoddělitelní. Potvrzuje to „neatribuovat, ohraničit" — strop na nesouhlas s GPS
    (podmínka 3) chytá i tohle, takže dělá dvojí službu.
  - **Rozlišovací znak, který jde změřit hned:** bias z montáže je vázaný na **tělo**, takže se
    s kurzem **otáčí**; posun mapy je vázaný na **svět**, takže ne. Stačí robota otočit nebo nechat
    projet smyčku a sledovat hlášený nesouhlas ve světových souřadnicích. Nepotřebuje to nic nového.
  - **Odkazy:** [map-correlation-localization.md](map-correlation-localization.md) → „Chybná kalibrace
    kamer" + řádek v tabulce rizik, [traversability-grid.md](traversability-grid.md) (varování u
    robot-centrické transformace — pro detekci překážek stačí hrubá, pro korelaci ne).

## 2026-08-19

- **Korelace occupancy gridu s mapou — zapojení do runtime a telemetrie** (poslední díl dvanáctidílného
  plánu [plan-map-correlation.md](plan-map-correlation.md), viz [map-correlation-localization.md](map-correlation-localization.md)).
  - **Hotovo:** `ARBotRuntime.MapCorrelator` — nový korelátor vedle `GlobalNavigator` v `WireRun`,
    stejný vzor (guard `RoadNetwork != null && fusionConfig.GeoReference != null`, vlastní vlákno nad
    snapshotem occupancy gridu z `LocalNavigator.Output`, ne nad celým `Stream`). Do
    `TelemetryColumns` přibyla sekce `korel …` (17 sloupců: posun, kurz, skóre, oba konkurenty,
    sigmy, směr určené osy, počet buněk, příznaky odeslání korekcí, důvod, doba výpočtu). Ověřeno
    buildem celého řešení (`dotnet build Src/ARBot.slnx -p:Platform=x64`, 0 chyb) a celou sadou
    (`dotnet test Src/ARBot.Common.Tests -p:Platform=x64` — **631 passed, 4 skipped, 0 failed**).
  - **Finální whole-branch review a její oprava (téhož dne):** review nad celou prací našla šest
    nálezů, které per-task review vidět nemohly, protože každá viděla jen svůj výřez. Podstatné:
    fronta korelátoru (`capacity 2`) nesla i `LocalPlanMsg` při 10–30 Hz, takže při delším cyklu
    tiše vytlačila snapshot gridu; práh nejednoznačnosti porovnával skóre měřená ve **dvou různých
    bodech** (naměřeno 0,8583 místo zamýšlených 0,9000); `SigmaLoose = +∞`, což je na přímé cestě
    **normální** hodnota, rozbíjelo autoscale grafu telemetrie — tedy právě té metody, na které
    stojí ladění ve fázi 4; a marže rastru neuvažovala **rotaci** kandidáta, takže u extrémních
    kandidátů se zahazovaly převážně nesouhlasné buňky a jejich skóre se nadhodnocovalo.
    Přidáno osm testů, mezi nimi tři, které dosud chyběly: že korekce **posune pózu ke skutečnosti**
    (naměřeno Y 0,0000 → 0,6679 proti pravdě 0,7 — obrácení znaménka by dosud prošlo celou sadou),
    že remíza na přímé cestě vyhrává **středem okna** (`Dx` = 0,000, dřív okraj −2,4 m), a že šikmá
    cesta podélnou osu **nepošle**.
  - **Runtime nález (autor si telemetrii zkusil zobrazit):** řada s korelacemi spadla na
    `ArgumentException`. Příčina byla v mém kódu: `MapCorrelationReason` je `: byte` (aby se do
    zprávy vešel na jeden bajt), ale sdílený helper `Enum<T,TEnum>` v `TelemetryColumns` předával
    `Enum.IsDefined` vždy `int` — a to vyžaduje shodu s **podkladovým** typem výčtu. Všechny starší
    výčtové sloupce (`GlobalNavStatus`, `LocalPlanStatus`, `GPSState.FixQuality`) mají standardní
    `int`, takže ta past ležela v `TelemetryColumns` nepovšimnutá a odhalilo ji teprve spuštění.
    Opraven **helper**, ne můj výčet — převod se přesunul do
    `ARBot.Common/Telemetry/EnumPresentation.cs` (vedle `AnglePresentation`), kde ho jde pokrýt
    testy: `byte` i `int` výčet, celý výčet po hodnotách, neznámá hodnota, hodnota mimo podkladový
    typ. Sada 640 testů, 636 prošlo. Poučení: čtrnáct review to nenašlo, protože **UI vrstva nemá
    testovací projekt** — `TelemetryColumns` žije v `Src/ARBot`, na který žádný test neukazuje.
  - **Odsimulované / zbývá ověřit:** samotný běh aplikace (Run, virtuální i reálný HW) s mapou a
    zapnutým korelátorem se nespouštěl — jen kompilace a testy nad `ARBot.Common`. Telemetrické
    sloupce se v běžící aplikaci nezobrazily.
  - **Záměrně beze změny:** `MapCorrelatorConfig.Enabled` zůstává `false` — korelátor počítá a hlásí,
    ale nic neřídí, dokud se nevyřeší otevřená vada „falešná podélná jistota na cestě pod úhlem
    k osám gridu" (viz `map-correlation-localization.md` → Otevřené úkoly).
  - **Rozpracováno / další krok:** fáze 4 (ladění `α`, prahů a σ nad záznamy a virtuálním HW) a
    fáze 5 (měření na OrangePI) nejsou implementační kroky plánu, jsou to měřicí úkoly nad hotovým
    základem.

- **Korelace s mapou — první skutečné spuštění aplikace** (navazuje na předchozí odrážku; **beze
  změny kódu**, jen měření a dokumentace). Dvakrát 40 s s virtuálním HW nad `OSM/HajeRovne.osm`
  (`selftest=true st_record=true virtualhw=true`), Debug i Release; výsledky vytaženy ze záznamu
  diagnostickým nástrojem mimo repozitář.
  - **Korelátor běží a hlásí:** 69 `MapCorrelationMsg` za 40 s, všechny `Reason = Ok`. Proti známé
    pravdě vyšlo `Dx = Dy = 0,000 m`, `Phi = 0,00°` — na správné póze si tedy chybu nevymýšlí.
    Pozor na cirkularitu: `korel skore` ≈ 0,996 je vysoké i proto, že virtuální kamera renderuje
    z **téže** mapy, proti které se koreluje.
  - **Pád na `: byte` výčtu je ověřeně opravený.** Průchod skutečného registru `TelemetryColumns.All`
    přes celý záznam — 64 sloupců × 4 457 řádků, 168 419 neprázdných buněk — proběhl **bez jediné
    výjimky**, `korel duvod` vrací `Ok`. To je právě ta cesta, která se minule sesypala; formátování
    výčtu se volá až při zobrazení (`TelemetryColumn.TextAt`), takže stavba řádků ji sama nepokryje.
  - **Vada „falešná podélná jistota" potvrzena za běhu a zpřesněna.** `SigmaLoose` vyšla konečná
    (≈ 0,32 m) ve **všech 69 cyklech**, ani jednou `+∞` — a to při určené ose 93,6°, tedy cestě jen
    ~3,6° mimo osu gridu. Předpoklad „na přímé cestě bývá `korel sig+` = `+∞`" tedy v praxi neplatí
    skoro nikdy. Hlídač konkurenta podélnou korekci zadržel v 68 z 69 cyklů, ale **v prvním cyklu
    selhal** — a to je nový spouštěč: při řídkém důkazu (5 195 buněk) je konkurent ještě
    rozlišitelný, odstup 0,1456 projde prahem 0,10 a pošle se podélná korekce s **nejmenší σ
    z celého běhu** (0,2481 m). Selhává tedy tam, kde je odhad nejmíň podložený; `MinEvidenceCells`
    proti tomu nechrání. Deterministické, Debug i Release shodně.
  - **Doba cyklu změřena:** Release 126,5 ms průměr / 169,9 max (69 ze 70 snapshotů), Debug 696 ms /
    829 max (55 ze 70, 21 % zahodil `DropOldest`). Poučení pro další měření: **Debug číslo je
    bezcenné**, je 5,5× pomalejší a sám přeteče periodu snapshotu. Odhad „na ARM 100–200 ms"
    v komentáři u fronty v `ARBotRuntime` je nejspíš optimistický — 126 ms je z desktopového x64.
  - **Nový otevřený úkol:** bezobslužný běh **neumí zadat cíl** (jen Ctrl+klik v mapě), takže robot
    vždy stojí a všechna tři měřitelná kritéria fáze 4 zůstávají nedosažitelná bez ruční jízdy.
  - **Odkazy:** [map-correlation-localization.md](map-correlation-localization.md) — doplněn Stav,
    naměřená doba cyklu v sekci rizik, rozšířený otevřený úkol č. 1 a nový úkol o cíli.
    Bez commitu (pravidlo CLAUDE.md).

- **Umělá chyba pózy pro virtuální kameru — korelace poprvé měřená proti známé pravdě**
  (návrh autora: „pro virtuální kameru udělejme speciální nástroj, který umožní nastavit umělou
  chybu; tu by pak měl reportovat korelátor").
  - **Proč to bylo potřeba:** při ověřování za běhu (odrážka výš) se ukázalo, že `Dx = Dy = 0`
    ve virtuálním HW **nic nedokazuje** — kamera renderuje z `engine.GetStateAt(t)` a occupancy
    grid se ukotvuje touž pózou, takže nula je strukturální a vyšla by i rozbitému korelátoru.
    Předchozí formulace v dokumentaci ji četla jako „end-to-end test znamének"; opraveno.
  - **Mechanismus:** do renderovací cesty se vlepí známý posun (`PoseAt = t =>
    hw.VirtualPoseError.Apply(engine.GetStateAt(t))`). Obsah gridu se proti mapě posune o `−e`, což
    je totéž, jako by robot stál na `odhad + e` — a protože korelátor hlásí „skutečná = odhad + D",
    musí vyjít `D = e`. `VirtualCamera` se **nemění vůbec**; GPS a IMU dál měří pravdu, aby známá
    odpověď nezmizela.
  - **Hotovo:** [`VirtualPoseError`](../Src/ARBot.Common/Simulation/VirtualPoseError.cs) v `Common`
    (čistá funkce, 14 testů — znaménka FLU→ENU, neměnnost vstupního stavu, parsování nezávislé na
    národním prostředí), sdílená instance na `ARBotHW`, parametr `poseerror=vpřed,vlevo[,stupně]`,
    a `VirtualCameraDocument` dědící z `CameraDocument` (panel vedle náhledu, očekávané vedle
    naměřených z `MapCorrelationMsg`). Sada **650 prošlo, 4 skipy, 0 selhalo**.
  - **Naměřeno — korelátor obstál:** příčná chyba 0,5 m vlevo → hlášeno 0,5050 m; 0,5 m vpravo →
    −0,4972 m; kurz 3° → `Phi` 3,00°; čistě podélná chyba 0,5 m → příčná složka 0,0000 m (podélnou
    na přímé cestě najít nelze a korelátor si ji **nevymýšlí**). Chyba jednotky milimetrů — poprvé
    je doložené správné znaménko i velikost.
  - **Dva nové nálezy, oba z téhož rozbitého fitu Hessiánu:**
    1. `TightAxisAngle` je soustavně vychýlená o **−6,3°** proti kolmici na cestu. Kdo podle ní
       rozkládá hlášený posun, dostane u velké podélné nejednoznačnosti o 40 % víc (0,695 m místo
       0,505 m) — na tohle jsem sám naletěl, než jsem rozklad převedl na kurz robotu.
    2. **První cyklus je chybný soustavně a přitom se odesílá:** osa je odchýlená o −51° až −89°,
       takže „lépe určená osa" míří skoro podél cesty, a hlášená příčná složka má u obou posunů
       **opačné znaménko** než pravda (−0,484 místo +0,500). Od druhého cyklu (≥ 7 000 buněk) je
       vše v pořádku. `MinEvidenceCells = 400` je proti tomu bezcenné.
  - **Ověření UI:** `Src/ARBot` nemá testovací projekt, tak jsem view nechal projít layoutem mimo
    okno (`AppBuilder…SetupWithoutStarting`) — vazby drží obousměrně. Při té příležitosti se chytla
    past: `NumericUpDown.Value` je `decimal?`, takže vlastnosti musí být `decimal` (jinak by to
    selhalo až za běhu); `WorldViewDocument` to tak dělá už dávno.
  - **Odkazy:** [virtual-hw.md](virtual-hw.md#umělá-chyba-pózy-poseerror) (mechanismus, parametr),
    [map-correlation-localization.md](map-correlation-localization.md) (tabulka měření, varování
    u `TightAxisAngle`, zpřesněný úkol č. 1), [Views/README.md](../Src/ARBot/Views/README.md).
    Bez commitu.

- **Proč je první korelace chybná — příčina dohledána, pojistka rozšířena o rotaci**
  (dotaz autora: „není mi jasné, proč je první korelace chybná, to přece musí mít nějaký důvod").
  Měl pravdu — „řídký důkaz" z předchozí odrážky byla souběžná okolnost, ne příčina.
  - **Příčina:** grid je znečištěný. `InitializePosition` inicializuje jen X/Y, **kurz ne**, takže
    startuje na 0 a ke skutečným −170° dojde až přes `HeadingMeasurement`. `LocalNavigator` mezitím
    fúzuje snímky do world-ukotveného gridu — s kurzem u nuly se ukládají skoro obráceně. A pojistka
    na přesně tento případ (`PoseJumpDetector`, v komentáři „obsah gridu je na spatnem miste")
    byla **o jeden argument krátká**: dostávala jen polohu a `v`, takže rotace o 170° u stojícího
    robotu dala `moved ≈ 0` a skok nehlásila.
  - **Jak se to dokázalo:** vykreslení důkazního seznamu z prvního snapshotu (nástroj mimo
    repozitář). Leží **za** robotem (0,75–5 m) jako zorný kužel s vrcholem u robota mířící dozadu —
    u robota úzký, dál širší, tedy zápis proběhl s kurzem blízko 0°. Od druhého snapshotu je kužel
    normálně vpřed. Třída „cesta" v prvním snapshotu zabírá **5,00 m** napříč proti pozdějším
    přesně **3,00 m** (= `roadwidth`), což je na tři metry široké cestě nemožné, pokud jsou buňky
    umístěné konzistentně. Posun to vysvětlit neumí (odhad se hýbe o ~1,4 m); kužel otočí jen rotace.
  - **Hotovo:** `PoseJumpDetector.Check(x, y, theta, v, omega, t)` — hlídá i rotaci proti novému
    `ToleranceRad` (default 5°, zvoleno tak, aby při dohledu ~6 m odpovídalo `ToleranceM` = 0,5 m).
    Úmyslně **změna podpisu, ne přetížení**: že šla zavolat verze slepá ke kurzu, byla ta vada.
    Úhel se normalizuje přes `Conversions.NormalizeOrientation` — bez toho by přechod přes ±180°
    hlásil skok pokaždé, když robot míří na západ (a tam na `HajeRovne` míří). +6 testů, sada
    **656 prošlo, 4 skipy, 0 selhalo**.
  - **Sama pojistka symptom NESUNDALA:** první cyklus byl pořád chybný ve **2 ze 4 běhů** (týž
    příkaz dvakrát dal jednou −0,492 správně, jednou +0,394 s opačným znaménkem). Souběh, protože
    detektor je *per-krok*: první volání zakládá referenci a skok hlásit nemůže, a plynulá
    konvergence kurzu se pod toleranci 5° za krok schová. Zásah zůstává správný nezávisle na tom —
    abrupt skok kurzu byl pro pojistku slepý plošně, ne jen při startu.

  - **Opraveno chybné tvrzení v dokumentaci:** ve „Zpětná vazba na grid" stálo, že „korekce kurzu
    grid nijak nepoškodí: je world-kotvený, jeho obsah se nerotuje". První část platí, závěr ne —
    a vada plyne přesně z toho. Že se obsah **nerotuje**, je zdroj problému: buňky zapsané starým
    kurzem zůstanou ležet, takže vůči novým zápisům jsou posunuté o `R · dTheta`. Rotace grid
    poškodí **víc** než posun stejné velikosti, ne méně.
  - **Dvě poznámky pro další měření:** v **Release** buildu jsou `Debug.WriteLine` kompilačně
    odstraněné, takže záznam neobsahuje žádné `Info` — logy jdou vytáhnout jen z Debug běhu.
    A `MapMsg` v záznamu **je**, jen se `MsgName` jmenuje `Map` (dřívější poznámka o jeho absenci
    byla omyl ve způsobu hledání).
  - **Odkazy:** [PoseJumpDetector.cs](../Src/ARBot.Common/Occupancy/PoseJumpDetector.cs),
    [LocalNavigator.cs](../Src/ARBot.Common/Occupancy/LocalNavigator.cs),
    [map-correlation-localization.md](map-correlation-localization.md). Bez commitu.

- **Kurz se v EKF inicializuje — první korelace je poprvé správná** (rozhodnutí autora ze tří
  navržených cest: „pokud znám kurz, tak proč ho neinicializovat; ARBotRuntime o inicializaci hned
  posílá měření směru, aby se to srovnalo — takhle to bude umět rovnou EKF"). Viz
  [decisions.md](decisions.md).
  - **Hotovo:** `AsyncFusionEngine.InitializeHeading(theta, std, t)` jako obdoba
    `InitializePosition`; sdílené jádro obou v jednom privátním `InitializeAxesLocked`, aby se
    nemohly rozejít. `ARBotRuntime.InitializeStartPose` ji volá místo `HeadingMeasurement`.
    Kdo kurz nezná (GPS fix ho nenese), posílá ho dál jako měření — ta cesta zůstává.
    +5 testů, sada **661 prošlo, 4 skipy, 0 selhalo**.
  - **Test, který to odůvodňuje:** při `P0 = I` je σ kurzu 1 rad (57°), takže startovní měření
    o 170° vedle má NIS ~8,7 proti χ²(1; 0,95) = 3,84 — se zapnutým gatingem se **zahodí**. Tatáž
    latentní past, jakou u polohy popisuje `FarAwayFix_WithGating_WouldBeRejected`. Do teď to
    nebylo vidět jen proto, že prahy gatingu nikdo nenastavuje.
  - **Naměřeno:** vnucená chyba −0,5 m napříč, čtyři běhy → první cyklus −0,487 / −0,481 / −0,487 /
    −0,479 m (chyba 1,3–2,1 cm), určená osa −6,3 až −6,8° místo −51 až −89°, `korel os+` zhasnutý.
    Před opravou chybný ve 3 ze 3. Ustálený stav nedotčen (0,5048 proti 0,5000 m).
  - **Zbývá:** po zahození gridu se objeví cyklus s ~2 000 buňkami, kde `korel os+` svítí, byť
    hodnota je správná. Není to regrese — a po doměření (viz další odrážka) se ukázalo, že to není
    ani samostatná vada.


## 2026-08-18

- **Srovnání dokumentace se skutečností** (podnět autora: „máme někde seznam věcí k řešení?").
  Seznam úkolů je záměrně u domén (`Otevřené úkoly` v devíti docs), souhrn nikde — při sbírání
  vyplavaly **čtyři zastaralé položky**, opraveno:
  - `osm-nav.md`: „napojení na řídicí smyčku — zatím neimplementováno" → hotové (fáze 0–4).
  - `world-view.md`: vrstvy Trasa/graf/Značky/Mapa už nejsou *dormantní* — runtime zprávy emituje;
    opravena i tabulka vrstev a poznámka pod ní.
  - `global-navigation-runtime.md`: „`OSM/` je mimo git" → je verzované; otevřené zůstává jen to,
    odkud se výřezy berou.
  - `record-replay.md`: „duplicitní rozchod 0,5 vs 0,41" → **vyřešeno** už dříve,
    `FusionConfig.WheelBase = Profile.Rozchod` (ověřeno v kódu).
- **Ruční proklikání telemetrického UI** (autor): flyouty, filtr řádků, přehazování sloupců,
  dvojklik = seek i ovládání grafu myší — chová se to podle očekávání. Stavová tabulka
  v [telemetry-view.md](telemetry-view.md) srovnána, položka „proklikat myší" z „Co zbývá" vypadla.

- **World pohled: Shift + klik přesune simulovaného robota** (žádost autora) — vývojářská pomůcka
  na zkoušení scénářů bez restartu běhu, vedle existujícího Ctrl + klik = cíl. Detail:
  [virtual-hw.md](virtual-hw.md).
  - Podstatné je, že se **nemění jen poloha**: srovnat se musí naráz ground truth simulace, **fúze**
    (`InitializePosition` — jinak by EKF držel starou polohu a přetahoval se) a **rozjetá dráha**
    (vede odjinud; regulátor se nuluje hned, dráhu zahodí navigátor na svém vlákně přes nový
    `LocalNavigator.RequestPathReset`). Na tu poslední část je test.
  - **Kurz zůstává** a **occupancy grid se nečistí** (rozhodnutí autora) — integrátor ho na novou
    pózu vycentruje sám při dalším snímku. Trajektorie se při skoku > 2 m začne kreslit znovu.
  - Platí jen v Run s virtuálním HW; jinak runtime vrátí `false` a napíše důvod do Debug outputu.
  - **Ověřeno:** build `x64`, 535 testů. **Za běhu neověřeno** — neklikal jsem.

- **Lokální plánovač: únik z blokované buňky** (myšlenka autora — robot uvázne, když se na `Blocked`
  buňku dostane). Návrh v [occupancy-and-local-planning.md](occupancy-and-local-planning.md).
  - **Rozbor záznamu rozhodl, kudy do toho.** V `20260818-093903.rec` robot 5 s (47 plánů) hlásil
    `RobotBlocked` až do konce záznamu. Buňka pod ním: `LOcc = −4,85` (hloubka na **záporném** dorazu
    = jistě volno), `LRoad = +5,00` (barva na **kladném** dorazu = jistě mimo cestu). Nejbližší
    nezablokovaná buňka **0,05 m**. Nebyla to překážka, ale okraj cesty.
  - **Relaxaci gridu jsme zamítli**: `LRoad` sedí na clampu, robot stojí, a buňku pod sebou dopředu
    hledící kamera nikdy neuvidí — evidence-based zapomínání se nemá o co opřít. Časový decay by
    nechal vyblednout i skutečné překážky.
  - **Dělicí čára je kanál, ne vzdálenost:** ven se smí přes semanticky blokované buňky (z trávy na
    cestu), přes geometricky blokované nikdy. Výchozí buňka je výjimka — robot na ní stojí.
  - Cílem úniku není cíl mise, ale nejbližší buňka průjezdná běžným pravidlem; hledá se uniformní
    cenou do `EscapeMaxLength` (1,5 m), jinak `RobotBlocked` (bloudit mimo cestu je horší než stát).
    Rychlost srazí brzdná obálka sama — únik je popojetí krokem.
  - Dvě návaznosti: `PathCollides` posuzuje únikovou dráhu **jen podle geometrie** (jinak by ji hned
    zahodil), a `EscapingBlocked` v `GlobalNavigator` **není selhání plánu** (jinak by uváznutí
    nakonec zavřelo hranu, která je v pořádku) — na obojí je test.
  - **Ověřeno:** 6 nových testů, celkem 534 zelených, build `x64`. Regresní test drží, že běžné
    plánování přes `Blocked` dál nevede. **Za běhu neověřeno** — v aplikaci to neběželo.
  - **Odloženo (krok 3 z návrhu):** zapisovat pod půdorysem robotu důkaz „volno" do kanálu hloubky.
    Do semantického kanálu psát nelze — robot by se naučil, že cesta je všude, kam zabloudí.

- **Sjednocené směrové údaje v telemetrii** (pozorování autora: „jednou mají nulu na severu,
  podruhé v matematickém smyslu"). Nově platí jedno pravidlo: **uloženo je vždy matematicky ve
  stupních**, převod na azimut dělá až zobrazení. Sloupec k tomu nese `AngleKind`
  (`Heading` / `Rate` / `None`) a v liště je přepínač **Azimut** pro celou tabulku najednou.
  - **Proč i `Rate`:** kdyby se přepínaly jen kurzy, byl by ve světovém režimu kompasový kurz vedle
    zatáčení „doleva kladně" — tatáž past, jen posunutá. Ve světové konvenci se proto úhlovým
    rychlostem obrací znaménko. `IMU pitch`/`roll` jsou náklony, ne kurzy — těch se to netýká.
  - **Co to opravilo:** `GPS azimut` se převáděl na azimut už při čtení ze zprávy, kdežto `theta`
    a `IMU yaw` zůstávaly matematické — tabulka tedy míchala dvě konvence. Sloupec se jmenuje
    `GPS kurz` a vrací matematickou orientaci jako ostatní.
  - Převod je na jednom místě (`AnglePresentation.Present`) a sedí v `TelemetryColumn.ValueAt`
    a `TextAt`, takže ho podědí i graf (řady se táhnou přes `ValueAt`). Data se nemění, surová
    hodnota zůstává na `RawValueAt`.
  - Klasifikace je v registru pohromadě (`TelemetryColumns.Mark`) a **neznámé záhlaví hodí výjimku** —
    po přejmenování sloupce se příznak nemůže tiše ztratit.
  - Přepínač je v liště **tabulky i grafu**; graf data nevlastní, jen o přepnutí požádá tabulku
    (`WorldAnglesRequested`), ta přepočítá řady a pošle je zpátky — obě okna tedy nikdy neukazují
    jinou konvenci a graf zůstává kreslítkem nad hotovými řadami.
  - **Ověřeno:** 13 nových testů (převodní tabulka, obě konvence v tabulce, řada grafu jde za
    tabulkou), celkem 528 zelených, build `x64`. **Za běhu neověřeno** — přepínač jsem neklikal.

- **Pojistka na zrychlení motorů — na hostovi, ne ve skriptu** (diskuse s autorem: „`acceleration<=0`
  je technicky nesmysl"). Souhlas, ale s ostřejším důvodem: i kdyby pojistka ve skriptu zafungovala,
  robota **nezastaví** — při nulovém zrychlení je rampa mrtvá, takže `reqSpeed=0` nemá čím zabrat
  a vynulování rotace jen sebere zatáčení. Zpřesnění k nule: nebezpečná není nula od začátku
  (to se robot nerozjede), ale nula, která přijde **za jízdy**. U záporné hodnoty má autor pravdu
  bez výhrad — rampa diverguje od cíle až na saturaci, tedy plná rychlost opačným směrem.
  - Skutečná díra byla na hostovi: `SetAcceleration` v obou driverech posílal hodnotu bez kontroly
    (záporná prošla, malá se zaokrouhlila na nulu — `v = 1182·a`, takže pod 0,00043 m/s² nula).
    Nově společný [`MotorAcceleration.ToUnits`](../Src/ARBot.HAL/Devices/MotorDriver/MotorAcceleration.cs):
    bere velikost, nikdy neposílá nulu (minimum 1) a clampování hlásí do Debug outputu. 5 testů.
  - Z komentáře u skriptu (a tím i z `.mbs`) vypadl slib pojistky, která tam není a nepomohla by;
    místo něj je tam napsaný **předpoklad** `acceleration > 0` a odkaz, kdo ho hlídá.

- **Opravena dynamika virtuálního robotu** (navazuje na rozbor výše). `SimulatedRobot` rampoval
  každé kolo zvlášť; nově drží stav v `(dopředná, rozdíl)`, každá složka má svou rampu a při
  saturaci **ustupuje dopředná rychlost, rotace se drží** — přesně jako skutečný řadič
  (`RizeniDiffPodvozku.mbs`, totéž v `SDC2160.Drive`). Simulace navíc poprvé má strop rychlosti kola
  (`VirtualHWOptions.MaxWheelSpeed`, default `Profile.MaxTheoreticalSpeed`), který dosud neměla vůbec.
  - **TDD doloženo:** regresní test na starém modelu vrací 0,0 rad/s místo 0,428 (rozdíl kol zmražen)
    a saturační test pustil kolo na 1,3 m/s při stropu 1,0. Po opravě 6/6 zelených, celkem 515 + 30.
  - **Rozhodnutí nedělat 50/50:** referencí je skutečný řadič a ten dává rotaci absolutní přednost;
    kompromis by simulaci rozešel s robotem jiným způsobem. Detail: [virtual-hw.md](virtual-hw.md).
- **`RizeniDiffPodvozku.mbs` dosynchronizován** ze skriptu v komentáři `SDC2160Ex.cs` — ten byl
  novější (změna nouzového zastavení z 11. 8.: rotace se nuluje až při `curSpeed = 0`, rozlišení
  watchdogu od e-stopu, oprava „tisicanach" → „tisicinach"). Výpočetní jádro bylo shodné.
  **Do jednotky se to musí nahrát a ověřit na zařízení** — soubor sám chování robota nezmění.
  - **Nález při synchronizaci:** komentář slibuje pojistku `acceleration<=0` v cestě nouzového
    zastavení, ale v kódu skriptu není. Neopravováno — je to firmware a bezpečnostní cesta.

- **Rozbor dynamiky virtuálního robotu** (pozorování autora: při požadavku −30 a +30 °/s nejsou
  směrnice `theta` symetrické; záznam `20260818-093903.rec`). **Kořenová příčina nalezena:**
  `SimulatedRobot.Step` omezuje zrychlení **per kolo**, takže když jsou saturovaná obě, rozdíl
  rychlostí kol (a tím `ω`) se zmrazí. Detail v [virtual-hw.md](virtual-hw.md).
  - Data z obou oken: fúze, odometrie i sklon `theta` **spolu souhlasí** (vpravo −30,0 / −30,0 /
    −30,0 °/s; vlevo +5,8 / +5,8 / +5,8) — chyba tedy není ve fúzi ani v měření, ale v tom, že kola
    nevykonala příkaz.
  - Nešlo o asymetrii vlevo/vpravo: při zatáčce doleva smyčka **současně** poručila skok rychlosti
    1,20 → 0,17 m/s; obě kola šla na dorazovou deceleraci 0,5 m/s² a rozdíl zůstal 2 s zmražený na
    0,041 m/s. Při zatáčce doprava byl rozdíl ustavený dřív, než kola narazila do limitu.
  - **Neopraveno záměrně** — oprava je rozhodnutí o modelu (rampovat zvlášť `v` a rozdíl kol) nebo
    o řídicí smyčce, a napřed je potřeba vědět, jak rampuje skutečný driver.
  - **Vedlejší nález:** XML dokumentace `DriveCommandMsg.Dif` tvrdí `dif = RotationSpeed * Rozchod`,
    ale v záznamu i v `IMotorControl` platí `dif = omega * rozchod / 2`. Dokumentace zprávy lže.
- **Telemetrie: odometrická rychlost a rychlost otáčení** (`odo v`, `odo omega` z `MotorStateBase`) —
  právě ta dvojice, která šla srovnat s `cmd v`/`cmd omega` a s `v`/`omega` z fúze. Registr má 47 sloupců.

- **Telemetrie: doplněny senzorové zprávy** (žádost autora) — `MotorStateBase` (rychlosti kol,
  kumulativní enkodéry, napětí baterie, proudy motorů, `HW STOP`, zahozené vzorky), `IMUState`
  (yaw/pitch/roll z kvaternionu, `gyro z`, `acc x`/`acc z`, důvěra, zahozené vzorky) a rozšířená
  `GPSState` (výška, rychlost, azimut). Registr má teď 45 sloupců ze 7 typů zpráv.
- **Proč to stálo za to:** teprve s těmito sloupci jde v jedné tabulce srovnat řetěz
  *příkaz → skutečnost*: `cmd omega` (co chtěla smyčka) → `gyro z` (co naměřilo IMU) → `omega`
  (co z toho udělala fúze), nebo `cmd v` → `kolo L`/`kolo R`.
- **Jedna úprava jádra registru:** `Num<T>` teď bere `Func<T, double?>` místo `Func<T, double>` —
  senzorová pole jsou nullable (`Vector3?`, `Quaternion?`, `double?`) a chybějící hodnota musí
  zůstat chybějící, ne nula. Existující sloupce se nezměnily (`double` se na `double?` převede sám).
- **Cena, kterou je dobré znát:** senzory chodí mnohem častěji než řídicí smyčka, takže na testovacím
  záznamu vyrostl počet řádků z 2 806 na 21 556 a sken z 29 na 71 ms. Filtr **Řádky ▾** to řeší —
  nechá zakládat řádky jen vybraným typům, hodnoty ostatních se dál drží z minula.
- **Zjištění ze záznamu:** IMU v tom běhu dodává jen orientaci, úhlovou rychlost a důvěru —
  `Acceleration` je `null` (serializace ho přenáší, driver ho neplní), takže `acc x`/`acc z` zůstávají
  prázdné. Prázdná buňka správně znamená „nikdy nepřišlo", ne nulu.
- **Ověřeno:** build `x64`, testy (512 zelených) a sken skutečného záznamu — motory i IMU plní
  hodnoty (enkodér 117,1 m, baterie 24,0 V, yaw 115,6°, gyro z 0,92 °/s). **Neověřeno za běhu**
  v UI (nová jsou jen data v registru, mechanismus tabulky je týž).

## 2026-08-17

- **Telemetrický pohled: čitelnost, tooltipy a chybějící synchronizace s přehráváním** (zpětná vazba
  autora z prvního spuštění nad reálným záznamem). Sloupec času byl užší než `HH:mm:ss.fff`, takže
  ořezával **milisekundy** — u telemetrie zrovna to podstatné (130 px, typ zprávy 155 px). Záhlaví
  je větším písmem (14) a hodnoty v buňkách se svisle centrují jako čas, aby se řádek četl jako
  jeden celek; detail řádku je z 11/12 na 13/14. Nově má každý sloupec v registru **`Description`** —
  vysvětlení údaje, které se ukáže jako tooltip na záhlaví i na řádku detailu (záhlaví musí zůstat
  zkratka, význam patří jinam). **Synchronizace kurzor přehrávání → řádek** přitom nebyla vůbec
  implementovaná, jen opačný směr (dvojklik = seek): dokument teď polluje `FileMessageSource.Cursor`
  a vybírá poslední už přehraný řádek (scrolluje jen když výběr udělalo přehrávání). Vedlejší
  oprava: `Cursor` je `Seq` **následující** zprávy, takže se pozice v `ReplayNavTool` opravila o
  jednu a jeho časovač běží pořád — jinak by slider po skoku z tabulky ujel o řádek a o skoku odjinud
  by se vůbec nedozvěděl. Ověřeno buildem (`x64`) a testy (516 zelených); **UI za běhu neověřeno**.
  Viz [telemetry-view.md](telemetry-view.md).
- **Navazující drobnosti z téhož pohledu:** `fi` (cost-to-goal) se zobrazuje na **3 desetinná
  místa** — na `F1` vypadalo zamrzle, protože se mezi takty mění o zlomky sekundy. A **HDOP byl
  v celém záznamu nula**: není to chyba telemetrie, ale `VirtualGps`, který ho vůbec nenastavoval
  (že jde o simulaci, prozradí i konstantních 12 družic a stále `GpsFix`). Doplněn `GpsHdop = 0,9`
  do `VirtualSensorOptions` — stejná kosmetika jako počet družic, simulace geometrii družic
  nemodeluje. **Starší záznamy ze simulace mají v HDOP dál nulu.** Na reálném HW je hodnota
  namapovaná správně (uBlox `PVT.pDOP`, NMEA `GGA[7]`). Viz [virtual-hw.md](virtual-hw.md).
- **[telemetry-view.md](telemetry-view.md) srovnán se skutečností** — byl pořád psaný jako návrh
  v budoucím čase, i když fáze 1 stojí. Nová tabulka **Stavu** a sekce **Co zbývá** oddělují hotové
  od slíbeného; opraveno několik tvrzení, která v kódu neplatila: skener si sidecar `*.idx` sám
  **nečte** (bere hotový index z runtime), seznam sloupců neodpovídal registru (uváděl `Forvard`
  a „expandované buňky", které nikdy nevznikly), a **výběr sloupců ani filtr řádků nejsou
  implementované**, přestože je dokument popisoval jako součást UI. Doplněno chování, na které
  se přišlo až při čtení kódu: u slitého řádku platí `Seq` **první** zprávy taktu (seek míří na
  začátek taktu), `Truncated` se nehlásí, když za stropem už nic sledovaného není, poškozený rámec
  sken nezastaví, a skener filtruje jen podle `MsgName` (`Name` řeší až builder). Testů je **14**,
  ne 15, jak tvrdil plán.
- **Oprava nalezená tou revizí: tabulka se držela prvního záznamu.** Sken běžel jen v konstruktoru
  dokumentu, takže po otevření **jiného** záznamu zůstaly v tabulce staré řádky (a `Seq` z nich
  ukazovaly do cizího souboru — dvojklik by skákal jinam, než uživatel čte). Stejná díra platila
  obráceně: telemetrie otevřená **dřív než záznam** už se nikdy nenaplnila. Nově týž časovač, který
  hlídá kurzor přehrávání, porovnává i `RecordPath` + referenci na `FileMessageSource` a při změně
  přeskenuje; výsledek zastaralého skenu se zahodí podle jeho `CancellationTokenSource`, aby
  nepřepsal tabulku nového záznamu. Ověřeno buildem a testy (516), **za běhu neověřeno**.
- **Dotažena fáze 1 telemetrie + udělána fáze 2 (grafy).** Výběr viditelných sloupců a filtr řádků
  podle typu zakládající zprávy (obojí návrh sliboval a chybělo) jsou dvě tlačítka s flyoutem ve
  stavovém řádku; filtruje se **jen zobrazení**, data zůstávají celá. Filtrovaná kolekce se vyměňuje
  celá — u desetitisíc řádků by jednotlivé notifikace tabulku na vteřiny zastavily.
- **Graf telemetrických řad** (`TelemetryChartDocument` + `TelemetryChartControl`): řada se vytahuje
  z tabulky jako **jen skutečné příchody** (`TelemetrySeries` v `ARBot.Common`, 5 testů) — držené
  hodnoty jsou opakování bez informace a schod/rampa se dá nakreslit i tak. Dvě rozhodnutí proti
  původnímu návrhu: (a) místo „volitelně druhé osy Y" má **každá řada vlastní měřítko**, protože dvě
  osy stačí na dvě řady a v grafu jsou metry, °/s i stav výčtu; osa Y s čísly se kreslí, jen když je
  zapnutá jedna řada. (b) Kreslí se **vlastním `Control.Render`**, ne knihovnou — data už jsou v poli,
  projekt kreslené controly má a balíček by přinesl další nároky na verzi Avalonie (přesně ten
  problém, co má `Avalonia.Controls.DataGrid`). Hustá data se kreslí jako obálka min/max po pixelech.
  Klik do grafu skáče v přehrávání, kurzor přehrávání je svislá čára a legenda ukazuje hodnotu v tom
  místě. Build `x64`, testy 521 zelených; **kreslení ani ovládání myší za běhu neověřeno**.
  Drobnost pro příště: emoji mimo BMP (📈) rozbije build C# souboru bez BOM — BMP znaky (▶, ⏸, ▾)
  fungují.
- **Zpětná vazba k telemetrii a grafu (4 body autora), všechny hotové:** (1) sloupce tabulky jde
  **přehazovat myší** (mapa sloupců drží reference, ne pozice, takže to nic nerozbije); (2) přidání
  údaje do grafu je i **ikonou přímo v záhlaví sloupce** — svázanou obousměrně s přepínačem ve
  flyoutu, aby se ovladače nerozešly; ikona je nakreslená geometrie, protože symboly grafu nemusí
  být v použitém fontu; (3) graf umí **lupu na ose Y** (Ctrl+kolečko) — zoomuje se v normalizované
  ose společné všem řadám, aby jejich vzájemné porovnání zůstalo platné, a popisky osy procházejí
  týmž přepočtem, takže po přiblížení nelžou; (4) **odečítátko hodnot pod myší** (obdoba trackeru
  z OxyPlotu): svislá čára, tečka na každé křivce a rámeček s hodnotou **každé** viditelné řady —
  u schodu poslední příchod, u rampy interpolace (`InterpolatedAt`, +1 test).
- **K OxyPlotu** (autor ho historicky používal a chválí): zůstáváme u vlastního kreslení, protože
  oficiální `OxyPlot.Avalonia` cílí na Avalonii 11 a pro dvanáctku je jen neoficiální fork se 162
  staženími — na produkční závislost robota málo. Zdůvodnění a podmínky přehodnocení jsou
  v [decisions.md](decisions.md). Build `x64`, testy 522 zelených; **UI za běhu neověřeno**.
- **Snímky telemetrie a grafu do deníčku** — a s nimi první běh celé věci. Přibyl parametr
  `telemetryshot=true` (obdoba `worldshot=true`): otevře poslední záznam se sidecar indexem ve
  `records/`, počká na sken, posune přehrávání doprostřed, uloží snímek tabulky, pak zapne tři
  údaje do grafu a uloží snímek grafu. Bezobslužně a reprodukovatelně — snímky featury se tím dají
  kdykoli pořídit znovu ([MainWindowViewModel.TelemetryShot.cs](../Src/ARBot/ViewModels/MainWindowViewModel.TelemetryShot.cs)).

  ![Telemetrická tabulka](media/telemetry-view.png)

  Tabulka nad reálným záznamem: milisekundy se vejdou, záhlaví je čitelné a nese ikonu grafu,
  hodnoty jsou svisle na střed, vpravo detail se stářím údajů. Vybraný řádek (22:45:35.949)
  odpovídá kurzoru přehrávání v Replay panelu (`Seq` 3065) — **synchronizace funguje**.

  ![Graf telemetrie](media/telemetry-chart.png)

  Graf tří řad (`v`, `cmd v`, `omega`) s kurzorem přehrávání a legendou, která u každé řady ukazuje
  hodnotu v místě kurzoru a rozsah řady.
- **Nález ze snímku: čas řádku není monotónní.** Na obrázku tabulky jsou dvě sousední `LocalPlanMsg`
  s klesajícím T_in (35.243 → 35.195) a `GPSState` proložené mimo pořadí. Je to logické — řádky jdou
  v pořadí **záznamu** (T_out), ale čas řádku je čas **pořízení** (T_in) a každá zpráva putuje
  pipeline jinak dlouho. Tabulce to nevadí, ale **řada v grafu je osa X** a musí být rostoucí, jinak
  by křivka dělala klikyháky a půlení v `ValueAtTime` vracelo nesmysly. `TelemetrySeries.From` proto
  řadu setřídí (jen když je potřeba), +1 test. Opraveno dřív, než to stihlo někoho zmást — v grafu
  na snímku je to vidět nebylo, protože `LocalPlanMsg` v něm zapnutý není.
- **Replay panel se dokuje k Debug outputu, ne mezi dokumenty** (žádost autora). Dosud vznikal jako
  další záložka v `DocumentDock`, takže při jeho aktivaci zmizel obrazový dokument — a přitom se na
  replay kroky člověk dívá právě kvůli obrázkům. Nově jde do téhož (spodního) doku jako Debug output;
  když tam Debug output není (zavřený / připnutý / vytažený do plovoucího okna), nadokuje se dolů
  samostatně stejnou cestou jako `ReopenTool(..., Alignment.Bottom)`. Vedlejší oprava: při otevření
  **dalšího** záznamu se starý panel (navázaný na už zavřený `FileMessageSource`) zahodí a vytvoří
  nový — dřív se jen aktivoval ten starý s neplatným zdrojem. Viz [record-replay.md](record-replay.md).
- **Tooltip na úseky lokálního plánu ve World pohledu** (žádost autora). Plán byl jen modrá čára —
  parametry, které ji určily, nešly v mapě zjistit vůbec. Najetím kamkoli na čáru se teď ukáže popis
  úseku `k → k+1`: hlavička plánu (stav, počet bodů, délka, cena, min. odstup, doba výpočtu), délka
  úseku, kumulativní vzdálenost od robota, směr v ENU a předepsaná rychlost + tolerance polohy v obou
  koncích. Hit-test je na **úsečku** (waypointy se nekreslí, míří se na čáru) a běží až po bodových
  značkách, aby jim popis úseku nepřebil jejich vlastní tooltip. Viz [world-view.md](world-view.md).
- **Tooltipy i pro `GraphNavigationMsg` a `GlobalNavMsg`** (navazující žádost). Hrany trasy/grafu
  dostaly vlastní popis (OSM `WayId`, druh hrany včetně **uzavřených/penalizovaných**, délka, azimut,
  šířka cesty, uzly, vzdálenost k cíli když je spočtená). `GlobalNavMsg` žádnou geometrii nemá — cíl
  i mrkev už kreslí Značky — takže se z něj skládá **hlavička** připojená ke všemu, co globální
  navigace vyrobila (značky + hrany trasy): stav, cíl, vzdálenost od sítě, zbývající trasa, φ, počet
  uzavření, mrkev, čas cyklu. World pohled si tím poprvé bere `GlobalNavMsg` ze streamu.
- **Doplněna i síť OsmNav** (`MapMsg`, vrstva „Mapa"). Tím mají tooltip všechny tři úrovně
  navigace: síť → globální trasa (`GraphNavigationMsg`) → lokální plán (`LocalPlanMsg`).
  U sítě je trefou **pás cesty** (kreslí se v metrické šířce, tak se na ni i míří) a text se skládá
  až při trefě — desetitisíce hran, předpočítané řetězce by byly megabajty. Hledá se poslední:
  pás leží pode vším, jinak by přebil trasu i plán, které po něm vedou.
- **Zdokumentován `GraphNavigationMsg`** (žádost autora) — XML komentáře u třídy, vrcholu, hrany
  i konstruktorů + sekce „Zprávy s víc producenty" v [record-replay.md](record-replay.md).
  Jádro věci: je to **obecný kontejner**, který plní čtyři různí producenti a **každý jinak** —
  souřadnice jsou jednou lokální ENU (`GlobalNavigator`), jindy složky ECEF (starší `Maps.Map`);
  `Edge.Length` je jednou metr, jindy váha; `Vertex.Distance` platí jen při `DistanceCalculated`.
  Verze 1 vs 2 se liší jediným polem (`HightLight`).
- **Šířky a pořadí navigačních vrstev ve World pohledu** (z fotky autora: modrý plán byl schovaný
  pod zelenou trasou). Plán se kreslil **pod** trasou a byl užší → zmizel. Nově se kreslí od nejširší
  po nejužší (síť → trasa → plán) a šířky jsou odvozené z jedné konstanty: plán 3 px, hrana trasy
  1,5× plán, zvýrazněná cesta 2× plán. Pořadí hledání tooltipu kopíruje pořadí vykreslení (při shodě
  vyhrává plán).
- **Při tom vyšlo najevo:** uzavřené/penalizované hrany se kreslí **šedě jako zbytek grafu** —
  `GlobalNavigator` je posílá s `Collision=true`, ale vykreslování rozlišuje jen `HightLight`/`Path`
  (komentář v `BuildRouteMessage` slibuje odlišenou barvu). Zatím to řeší jen tooltip; barvu jsem
  neměnil, protože o to nikdo nežádal.
- **Ověřeno:** build `x64`. **Neověřeno:** vzhled a chování za běhu (vše je čistě UI, bez testů —
  aplikace nemá testovací projekt).
- **Nový telemetrický pohled — fáze 1** (žádost autora: vidět stav robota, řídicí zásahy a údaje
  z dalších zpráv *pohromadě* a srovnané v čase). Návrh v [telemetry-view.md](telemetry-view.md),
  kroky v [plan-telemetry-view.md](plan-telemetry-view.md).
  - **Stojí na indexu záznamu, ne na odběru `Stream`u.** Index má čas u *každé* zprávy (`ArrivalTicks`
    stampuje `RecordingTarget`, `CaptureTicks` je 0 u zpráv bez `IHasCaptureTime`), takže je to jediné
    místo s úplnou časovou osou. Navíc dovolí **přeskočit obrázky bez čtení** — sken čte jen typy,
    které mají sloupec.
  - **Řádek = jedna zpráva**, zprávy se shodným časem se slévají. Na skutečném záznamu se 4833
    registrovaných zpráv slilo do 2806 řádků, tedy póza a řídicí zásah z jednoho taktu skutečně
    padnou na jeden řádek. **Kotvicí typ zprávy se ukázal jako zbytečný** (autorova otázka „proč to
    potřebuju" byla oprávněná) — zjednodušeno.
  - **„Právě přišlo" se neukládá**, plyne ze změny času hodnoty (`ValueTicks[r] != ValueTicks[r-1]`) —
    nemůže se to s daty rozejít. V tabulce je to tučně, v detailu jako stáří v ms.
  - **Jádro v `ARBot.Common/Telemetry`** (15 testů, celá sada 505 zelená), registr sloupců v UI
    vrstvě — jednotky a formát nepatří do domény. Přidat údaj = jeden řádek v registru.
  - **Ověřeno i na reálném záznamu**: 27 541 zpráv v indexu, sken **29 ms**, 2806 řádků.
  - **Neověřeno:** UI za běhu — aplikace se rozběhne, ale tabulku jsem neotevřel (vyžaduje kliknutí
    Runtime → View… a Tools → Telemetrie). Nová závislost `Avalonia.Controls.DataGrid` **12.0.0**;
    novější verze vynucují Avalonia ≥ 12.0.5, což projekt nemá.
  - Chybí ve zprávách: *max. povolená rychlost z plánovače* (`LocalPlanResult` ji zná, `LocalPlanMsg`
    ji nepřenáší) a *plánované odbočení* (neexistuje nikde) — obojí je samostatný krok.

## 2026-08-16

- **Toolbar pro snímek obrazovky a videozáznam okna** (žádost autora). Pod menu přibyl pruh
  s tlačítky **Snímek** / **● MP4** / **● GIF**; výstup jde do `doc/media/` jako `shot-*.png`
  a `rec-*.mp4|gif` (nové vzory v `doc/media/.gitignore` — je to pracovní výstup; co má zůstat
  v deníčku, se přejmenuje na popisný název).
- **Většina schopností už v repu byla** — `ScreenCapture`, `Ffmpeg`, `GifWriter` z self-testu.
  Chyběla jen interaktivní cesta k nim: dosud šly použít výhradně parametry z příkazové řádky
  (`selftest=true st_shot=…`), tedy s ukončením aplikace na konci.
- **Nové je průběžné kódování:** self-test ukládá každý snímek jako PNG do dočasné složky a kóduje
  až nakonec — pro záznam bez předem známé délky se to nehodí. `FfmpegPipe` proto drží běžící ffmpeg
  a posílá mu surové BGRA na stdin (`-f rawvideo`): konstantní paměť i disk, na UI vlákně zbyde jen
  kopie pixelů. Zápis do roury má vlastní vlákno a frontu na 8 snímků; při nestíhání se snímek zahodí,
  aby se UI nikdy nezablokovalo. Buffery se recyklují (jinak megabajty alokací na snímek).
- **Limity a auto-stop:** mp4 15 fps/1280 px/10 min, GIF 8 fps/800 px/60 s (GIF je omezenější,
  protože `palettegen` si drží celý stream v paměti). Po limitu se záznam sám uloží — zapomenuté
  nahrávání nemá zaplnit disk. Bez ffmpegu funguje GIF přes vestavěný zapisovač, mp4 to odmítne
  s hláškou.
- **Ověřeno za běhu na Windows/x64** (tlačítka odkliknuta přes UI Automation): PNG, GIF i mp4 vzniknou,
  popisky tlačítek se přepínají na Stop, druhý formát je během záznamu zamčený, hláška ukazuje délku,
  počet snímků a zbývající čas. Výsledný mp4 zkontrolován ffmpegem (1280x642, h264, 15 fps).
  **Neověřeno:** Armbian/OrangePI (`Ffmpeg.Find()` hledá jen `ffmpeg.exe` → tam bude nutné
  `ARBOT_FFMPEG`) a fallback bez ffmpegu.
- **Doplněno na žádost autora:** jméno uloženého souboru je v toolbaru **odkaz** (otevře ho
  v přidružené aplikaci) a přibyla **ikona složky** (otevře `doc/media/` a soubor v ní označí).
  Kvůli tomu se cesta oddělila od textu hlášky (`RecordingResult.Path` vs. `Message`).
  Otevírání je v `ShellOpen` (Windows `explorer /select`, Linux `xdg-open`) a ikona je vektorová
  (`PathIcon`), ne emoji — na Armbianu nemusí být emoji font.
- **První ostré použití** (autor) — simulované odbočení ve World pohledu na virtuálním HW.
  Záznam je pořízený právě novým tlačítkem **● GIF**, takže je v něm vidět i toolbar sám:
  vlevo nahoře přepnuté **■ Stop GIF** a průběžná hláška `● REC gif · … · zbývá … s`.

  ![Simulované odbočení: World pohled s OSM podkladem, virtuální HW (VirtualMotors/GPS/IMU), robot
  projíždí zatáčku po trase; nahoře toolbar v režimu záznamu](media/SimulovaneOdboceni.gif)

- **Odkazy:** [doc/screen-capture.md](screen-capture.md) (nový),
  `Src/ARBot/Diagnostics/{ScreenRecorder,FfmpegPipe,ShellOpen}.cs`,
  `Src/ARBot/ViewModels/MainWindowViewModel.Capture.cs`, `Src/ARBot/Views/MainWindow.axaml`,
  ukázka [media/SimulovaneOdboceni.gif](media/SimulovaneOdboceni.gif).

- **`GreatCircle` bere `Ellipsoid`; vzdálenosti sjednoceny na WGS84** (žádost autora, navazuje na
  zjištění u syntetické mapy). Místo haversinu na pevné kouli R = 6 371 000 m počítá geodetiku
  (Vincentyho inverzní úloha) na zvoleném modelu, výchozí je `Wgs84` — tedy tentýž, se kterým
  pracuje `GeoReference` i fúze. Pro `a == b` se vzorec sám degeneruje na obyčejný great-circle,
  takže koule zůstává dostupná (`Ellipsoid.Sphere`, nebo `new Ellipsoid(r, r)` pro přesně původní
  chování). `LLA.Distance(Ellipsoid, …)` na `GreatCircle` deleguje — dřív měla vlastní haversine
  s poloměrem `SemiMajorAxis`, takže „WGS84" tam znamenalo kouli o rovníkovém poloměru.
- **Efekt:** délky hran v grafu teď sedí na metrický svět. Na syntetickém koridoru vychází
  `graf 9.800 / ENU 9.800` a `10.000 / 10.000` (dřív `9.770` a `9.969`). Test konzistence
  `GeoReferenceTests.LocalDistance_MatchesGreatCircle` šlo zpřísnit z „do 0,1 %" na 1 mm.
  Nových 10 testů v `GreatCircleEllipsoidTests`; celá sada `ARBot.Common.Tests` (506) zelená.
- **Kam se nešlo a proč:** `LLA.ProjectOntoSegment` dál počítá na střední kouli. Měřítko se při
  projekci na úsečku vykrátí, takže přesnější poloměry nic nezpřesní — jen posunou poslední bity
  vráceného bodu, a na těch visí degenerovaný split cílové hrany (cíl přesně v uzlu). Pokus to
  „taky sjednotit" shodil regresní test `GoalFieldSplitTests.DeadEndGoal_RobotOnGoalSegment_FiniteCost`,
  tak jsem to vrátil a nechal u toho poznámku v kódu. Podrobně v [decisions.md](decisions.md).
- **`Ellipsoid.Eccentricity` → `Flattening`.** Ta vlastnost počítá `1 − b/a`, což je **zploštění**
  (WGS84 ≈ 0,00335), ne excentricita (`e = sqrt(1 − b²/a²)` ≈ 0,0818) — jméno lhalo o řád.
  Nikde se nepoužívala, takže přejmenování bylo bez rizika; `EccentricitySquared` (`e² = 1 − b²/a²`)
  je naopak správně a zůstává. `GreatCircle` teď bere `f` odtud místo vlastního přepočtu.

- **Replay (`ReplayNavTool`): kompaktnější ovládání, víc místa pro grid.** Tři řádky nad sebou
  (textová pozice / posuvník / tlačítka) se složily do **jednoho**: `poradi/celkem`, roztahovací
  posuvník a tlačítka vpravo. **Play a Pauza je jedno přepínací tlačítko** (`TogglePlay`,
  popisek z `PlayPauseText`) — třetí stav neexistuje, takže dvě tlačítka byla zbytečná.
  Textová pozice ukazuje **jen `poradi/celkem`**; typ zprávy a čas z ní zmizely, protože jsou
  vidět na vybraném řádku gridu a jen braly místo. V gridu je **čas jako druhý sloupec** hned za
  `Seq` (pořadí sloupců: Seq, Čas, Typ, Jméno). Ušetřily se dva řádky výšky.
- **Replay: skok na předchozí/následující zprávu téhož proudu** (`◀◀ Stejná` / `Stejná ▶▶`).
  „Stejná" znamená shodnou dvojici **`(MsgName, Name)`** — tedy tutéž identitu proudu, jakou
  používá `FileMessageSource.SeekTo` při rekonstrukci stavu. Díky tomu krokování drží *jednu*
  kameru a nepřepíná se mezi levou a pravou. Když už tím směrem žádná taková zpráva není,
  tlačítko nedělá nic (zůstane na místě). **Ověřeno nad záznamem `20260816-134136.rec`**
  (27 246 zpráv): z `5428 MotorStateBase` dvě stisknutí → `5432` → `5434`, obojí `MotorStateBase`,
  s přeskočením proložených `IMUState` / `RobotStateMsg` / `DriveCommandMsg`; zpět na `5432`.
  Při ověření se ukázalo, že sloupec Čas byl úzký a `HH:mm:ss.fff` přetékal do typu — rozšířen.

- **ImageDocument: hodnota pixelu pod kurzorem.** Při ukazování myší do panelu se ve spodním
  informačním boxu objeví třetí řádek `[x,y] <podklad> | <overlay>` — tedy hodnota ze **stejného
  místa v obou vrstvách naráz** (RGB proti pravděpodobnosti sjízdnosti, hloubka v mm). Přepočet
  pozice na pixel dělá View, protože závisí na `Stretch="Uniform"` (obraz je vycentrovaný
  a olemovaný prázdnem); ViewModel jen čte z `registry`, tedy z téhož zdroje, ze kterého se panel
  kreslí. Grid sjízdnosti se rasterizuje zvlášť a v registry není, u něj se hodnota nehlásí.
  **Ověřeno:** vozovka `RGB 131,125,132 | p 251`, tráva `RGB 61,138,62 | p 0` — sedí na čísla
  z diagnostického testu (`probability vozovky = 254`, `travy = 0`). Hodí se rovnou na ladění
  sémantického kanálu occupancy gridu (viz níže).

- **Tři drobnosti v UI** (hlášené autorem, všechny ověřené za běhu nad virtuálním HW):
  - **Overlay nad pravou kamerou ukazoval `left/probability`.** `AutoSelect` dával *tutéž*
    probability vrstvu do obou overlayů (bral první, co dorazila). Nově se overlay páruje
    s **kamerou svého panelu** (`EnsureDefaultOverlays` + `FindOverlayFor`) — a protože pořadí
    příchodu vrstev není zaručené, dělá se to až po zpracování snímku, ne při objevení vrstvy.
    Při ověření se ukázala i druhá polovina problému: **panely samotné se přiřazovaly podle pořadí
    příchodu**, takže vlevo klidně byla pravá kamera. Teď rozhoduje jméno kamery (`AssignBaseLayer`).
  - **Panel senzorů je po startu sbalený** do auto-hide proužku na levé hraně (`PinDockable`
    v konstruktoru `MainWindowViewModel`, až po `InitLayout` — pinování pracuje se živým stromem)
    a má **pevnou šířku 300 px**. Šířku řídí dvě různé věci podle stavu: připnutý panel
    `SetPinnedBounds` (v pixelech), rozbalený `Proportion` doku — a ta se navíc normalizuje mezi
    sourozenci, takže není podílem šířky okna (změřeno na okně 1424 px: 0,35 → 370 px,
    0,50 → 475 px). Proporce je zkalibrovaná tak, aby rozbalený panel vyšel stejně široký jako
    vysunutý proužek, jinak by při odepnutí poskočil. Obě hodnoty jsou konstanty v `DockFactory`;
    při té příležitosti zmizelo natvrdo psané `0.25` v `ReopenTool`, kvůli kterému měl panel po
    znovuotevření z menu jinou šířku než po startu.
  - **World view otevřený před Startem poskakoval.** Příčina: Mapsui navigační volání
    (`CenterOnAndZoomTo`, `ZoomToBox`) při nepřipraveném viewportu **nezahodí ani nevyhodí výjimku,
    ale odloží si ho** a přehraje později (`Executing postponed call …`). Zařadila se tak dvě
    odložená volání za sebou a po připojení viewportu se provedla hned po sobě; `initialCentered`
    se navíc nastavil už při odložení, takže pojistka „centruj jen jednou" neplatila. Nově se
    necentruje, dokud `ViewportReady()` nehlásí nenulový viewport, a centrování na mapu se zkouší
    i v dalších cyklech (mapa přijde jen jednou). **Ověřeno:** v Debug outputu je po opravě
    `Executing postponed call` **0×** (dřív 2×: `ZoomToBox` + `CenterOn`).

- **Syntetická testovací mapa `OSM/SyntetickyKoridor.osm`** (zadání autora): koridor 10 m na západ
  (šířka 3 m, úsek A) → pravoúhlý zlom na sever 2,5 m (šířka 2 m, B) → zlom na západ 3 m
  (šířka 1 m, C) → 10 m, ve kterých se rozšíří zpět na 3 m (D). Z konce úseku B pokračuje ještě
  10 m na sever, šířka 2 m (E) — z uzlu 5 je tedy **křižovatka tvaru T**. Slouží k testu průjezdu
  zúžením, pravoúhlými rohy a odbočení z průchozího koridoru do úzké boční větve.
  *(Zadání vznikalo ve třech krocích — severní úsek nejdřív 1 m, pak 2,5 m, nakonec přibyla
  větev E; mapa se pokaždé přegenerovala, ne ručně přepsala.)*
- **Co si vyžádalo pozornost:** šířka v OsmNav **není vlastností úseku, ale uzlu** — uzel dostane
  maximum ze šířek cest, které jím vedou, a mezi uzly se lineárně interpoluje
  (`GraphBuilder.cs`, `RoadScene.cs`). Naivní mapa se 4 uzly by proto 1m zúžení vůbec neměla:
  rohové uzly by převzaly širší hodnotu a koridor by se jen plynule přeléval. Řešeno tagem
  `width` **na každém uzlu** (ten má přednost před cestami, takže mapa vypadá stejně bez ohledu
  na výchozí šířku, která se navíc liší podle způsobu načtení — 2,0 m ve World view vs. 3,0 m
  u `map=`) a uzly 0,2 m před rohy, aby si úseky udržely šířku po celé délce.
- **Na křižovatce (uzel 5) to platí obráceně** než v rohu: nese šířku **průchozího** koridoru
  B→E (2 m), ne nejužší větve. S 1 m podle odbočky C by robot jedoucí z B na sever do E našel
  na křižovatce falešné zúžení, které tam fyzicky není. Zúžení na 1 m proto začíná až uzlem 8,
  0,2 m západně od křižovatky.
- **Rozhodnutí u poslední části:** „rozšíří se na 3 m ve délce 10 m" je čteno jako **nálevka** —
  šířka roste rovnoměrně po celých 10 m (uzel 1 m → uzel 3 m). Kdyby šlo o skokové rozšíření
  a rovný 10m úsek, stačí změnit `width` uzlu 6 na 3 a přidat uzel 0,2 m za ním — popsáno
  v komentáři přímo v souboru.
- **Ověřeno:** souřadnice vyrobeny přímo přes `GeoReference.ToLLA` (přesná inverze převodu, který
  aplikace používá) a mapa načtena zpět reálným `OsmXmlReader` + `GraphBuilder`: v lokálním ENU
  vycházejí vzdálenosti 9,800 / 0,200 / 2,300 / 0,200 / 3,000 / 10,000 m a šířky 3/3/2/2/1/1/3 m
  přesně. Mapa načtena i v aplikaci (`virtualhw=true map=…`) — World view koridor vykreslil.
- **Vedlejší zjištění:** `GreatCircle` počítal s koulí R = 6371000 m, zatímco `GeoReference`
  s elipsoidem WGS84, takže délky hran v grafu vycházely ve směru východ–západ na naší šířce
  asi o 0,3 % kratší (10,000 m v ENU = 9,969 m v grafu). Týkalo se to všech map stejně, včetně
  reálných OSM dat. **Opraveno tentýž den — viz níže.**

## 2026-08-14

- **Volba hardwaru v menu + čistý šev `ARBotHW`.** Návrh autora: po startu aplikace neběží žádný HW,
  v menu jde přepnout Reálný/Virtuální. Vyšlo to z pozorování, že po přechodu Run → View zůstaly
  viset virtuální kamery.
- **Nalezená příčina toho pozorování:** šev byl **jednosměrný**. `SetRealHW` zakládal kamery jen
  `if (LeftCamera == null)`, ale po `SetVirtualHW` ta pole null nejsou — skutečné kamery se tedy už
  nikdy nevrátily a virtuální běžely dál (renderovaly na pozadí i ve View).
- **Hotovo:** `HwMode` (None/Real/Virtual) + `SetNoHW()`, který uvolní kamery **i UART porty**
  (bez toho by je `SetRealHW` nemohl znovu otevřít). `SetRealHW`/`SetVirtualHW` ho volají na začátku,
  takže přepnutí je čisté v obou směrech. `Init()` už HW nezakládá — jen zjistí porty. Založení řídí
  `ARBotRuntime.RequestedHwMode` (výchozí `Real`, s `virtualhw=true` pak `Virtual`) až v `Start(Run)`;
  `Start(View)` HW uvolní. Menu `Runtime → Hardware` (radio, aktivní jen se zastaveným runtime).
- **Rozhodnutí:** samostatný parametr `hw=` se nezavádí — `virtualhw=true` stačí a „žádný HW" je
  stav po startu, ne volba parametru. A **bez mapy virtuální HW nespadne na reálný**, ale zůstane
  `None`: při žádosti o simulaci se nesmí nečekaně rozjet skutečné kamery.
- **Hotovo (World view):** (a) ve View se počátek ENU dopočítá ze **zaznamenané `MapMsg`** stejným
  pravidlem jako `BuildOriginFromMap`. Bez toho `MapOrigin == null` → záložní varianta, ve které
  platí `origin + póza == GPS`, takže kreslená poloha degenerovala na surový fix a stopa se rozskákala
  (projevilo se jen na čerstvě puštěné aplikaci — po Run tam `MapOrigin` z předchozího běhu zůstal).
  (b) `ARBotRuntime.SessionId` se zvyšuje při každém `Start` a `WorldViewDocument` podle něj zahodí
  akumulovaný stav — jinak se záznam kreslil přes stopu z předchozího běhu.
- **Ověřeno:** `ARBot.Common.Tests` 481 ✓, `ARBot.HAL.Tests` 30 ✓, aplikace se přeloží pro `x64`
  i `OrangePI`. **Neověřeno:** cokoliv se skutečnými kamerami (na vývojovém stroji nejsou) — tedy
  `SetRealHW` po `SetNoHW`, znovuotevření UART portů a chování menu za běhu.
- **Odkazy:** `Src/ARBot/Robot/{ARBotHW,ARBotRuntime}.cs`,
  `Src/ARBot/ViewModels/{MainWindowViewModel,WorldViewDocument}.cs`,
  `Src/ARBot/Views/MainWindow.axaml`, [doc/virtual-hw.md](virtual-hw.md).
- **Debugovací výstup teče do záznamu (`Trace` → zpráva `Info`).** Návrh autora: napojit
  `Trace.Listeners` na existující zprávu `Info`, aby šlo pustit reálnou aplikaci (i na HW), a pak si
  debug hlášky přečíst z nahrávky — místo posílání výpisů z okna Debug output ručně. Zkracuje to
  ladicí cyklus na jeden běh.
- **Hotovo:** `Info` povýšena na **verzi 2** (přibyl čas, oblast a úroveň; `FromData` se větví podle
  `Verze`, takže staré záznamy se čtou dál). Nový `TraceInfoBridge` (`MessageProcessor` s frontou
  `DropOldest` a vlastním vláknem) + `TraceLogContext` (thread-static obálka, kterou
  `FilteredTraceLogSink` doplní oblast/úroveň Avalonie). Zapojení v `ARBotRuntime` (Start/Stop).
  Čtení bez GUI: `[Explicit]` nástroj `RecordingDumpTest` (cesta v `ARBOT_RECORD`).
- **Filtruje se až při čtení, ne na vstupu** — do proudu jde všechno včetně hlášek Avalonie/Mapsui,
  aby se nic neztratilo; oblast a úroveň slouží k filtrování nad záznamem.
- **Dvě věci, které test odhalil a bez kterých by to nefungovalo:**
  - **Smyčka log → `Info` → odběratel → log.** Thread-static potlačení pokryje jen synchronní
    odběratele; ten s vlastní frontou loguje z jiného vlákna. Bez tvrdého stropu `MaxPerSecond`
    vyrobil test **přes 24 000 zpráv za 200 ms**. Strop navrhované chování „nic nezahazovat" trochu
    porušuje, ale bez něj se to nedá pustit.
  - **`.gitignore` má `[Ll]ogs/`**, takže nová složka `Src/ARBot.Common.Tests/Logs/` byla tiše
    ignorovaná a testy by se nikdy nedostaly do commitu (existující `Src/ARBot.Common/Logs/` přežívá
    jen díky už sledovaným souborům). Testy přesunuty do `.../Diagnostics/`.
- **Vedlejší nález:** `LocalNavigatorTest.PrekazkaNaRozjeteDraze_ZpusobiNouzoveZastaveni` padal —
  **není to regrese téhle práce**, ale důsledek změny `Profile.MaxDecceleration` 0,30 → 0,50
  z předchozího commitu (ta, co v commit message figuruje jako „nevznikla v tomto sezení a není
  pokryta testy"). `PathCollides` kontroluje dráhu jen na vzdálenost závazku
  `v²/(2·a) + v·Ts + rozlišení`; při v = 0,5 m/s to je 0,52 m pro deceleraci 0,30, ale jen 0,35 m
  pro 0,50 — a zeď měl test natvrdo v 0,8 m, kde odstup klesá pod `SafeDist` až od 0,4 m. Chování je
  správné (silnější brzda = kratší závazek = kratší dohled), brittle byl test; zeď přesunuta na 0,5 m,
  aby seděla pro obě hodnoty, s vysvětlením v komentáři.
- **Ověřeno:** `ARBot.Common.Tests` 481 ✓ (9 nových), `ARBot.HAL.Tests` 30 ✓, aplikace se přeloží.
  **Neověřeno:** běh v aplikaci a skutečné čtení záznamu z reálného běhu.
- **Odkazy:** `Src/ARBot.Common/Logs/{Info,TraceInfoBridge,TraceLogContext}.cs`,
  `Src/ARBot/{FilteredTraceLogSink.cs,Robot/ARBotRuntime.cs}`,
  `Src/ARBot.Common.Tests/Diagnostics/*`, [doc/record-replay.md](record-replay.md).
- **Vyšetřeno: „occupancy grid přichází prázdný".** Hlášení znělo, že v `OccupancyGridMsg` jsou
  pole `Occ` a `Road` samé nuly, i když kamery evidentně cestu vidí. Postup byl shora dolů po
  řetězu, ne hádáním:
  1. `logs/traversability-timing-*.csv` z běhu ukázal `cells=1680` u každého snímku → **polární
     grid se počítá**, vstup do agregace existuje.
  2. Napsán offline test celého runtime řetězu (viz níže) → **agregace i převod na zprávu jsou
     v pořádku**, chyba tedy nebyla v `ARBot.Common/Occupancy`.
  3. Diagnostika přidaná do `OccupancyIntegrator`/`LocalNavigator` z běžící aplikace potvrdila,
     že se grid **plní i za běhu** (`touched=9470`, `occ=8619`, `road=3771`, `drop=0`).
- **Dvě skutečné příčiny (obě opraveny / vysvětleny):**
  - **Vrstva „Lokální mapa" se nevykreslovala.** `occupancyLayer` je `MemoryLayer`, který má
    ve výchozím stavu `Style = VectorStyle`, ale plní se `RasterFeature` (PNG rastr). Mapsui to
    jen zalogovalo (`VectorStyleRenderer can not render feature of type 'Mapsui.Layers.RasterFeature'`
    — ten WARN byl v Debug outputu celou dobu vidět) a vrstva zůstala neviditelná. Opraveno
    explicitním `Style = new RasterStyle()`. *(Pozn.: `RasterStyle` v Mapsui 5.1.0 existuje, jen
    není v XML dokumentaci balíčku — proto se hůř hledal.)*
  - **„Samé nuly" v debuggeru byl klamný pohled.** Zapsané buňky leží v kuželu **před** robotem,
    tj. uprostřed pole; první stovky prvků `Occ`/`Road` jsou jihozápadní roh gridu, kam kamera
    nevidí. V měření je první nenulový prvek až na indexu **5239 z 65536** — pohled na začátek
    pole v debuggeru tedy ukáže nuly zcela právem. Zadokumentováno testem, ať to příště nikoho
    nesvede.
- **Hotovo:** diagnostika `OccupancyIntegrator.IntegrateStats` (`LastStats`) — počitadla podél celé
  cesty zápisu (chybějící projekce → buňky mimo zorné pole → azimut/prstenec → samé `Unknown` →
  stín → zápis), vypisovaná z `LocalNavigator` do Debug outputu jednou za 2 s
  (`IntegrateStatsLogPeriod`). Když bude grid někdy opravdu prázdný, první nula v tom řádku rovnou
  řekne, který článek selhal.
- **Hotovo:** nový test `VirtualHwOccupancyTest` — celý řetěz `VirtualCamera` → `CameraFrameProcessor`
  → `OccupancyIntegrator` → `OccupancyGrid` → `ToLogMessage()` **bez GUI**, se stejnými montážními
  transformacemi z `Profile` a stejným přetypováním projekcí jako v `ARBotRuntime`; varianty
  managed/nativní transform a robot v počátku i desítky metrů od něj se záporným kurzem. Dosavadní
  `OccupancyIntegratorTest` používaly umělou projekci a robota v počátku, takže tuhle kombinaci
  (a hlavně *složení* dílů) nepokrývaly.
- **Ověřeno:** buildy x64 zelené; `ARBot.Common.Tests` 469 ✓, `ARBot.HAL.Tests` 28 ✓.
  **Neověřeno:** vykreslení vrstvy v běžící aplikaci po opravě stylu (nutné potvrdit okem) a
  celé chování na reálném HW.
- **Navazující nález (tentýž den): `CameraProjection.Transform` počítal posunutí kamery dvakrát.**
  Po zviditelnění vrstvy bylo vidět, že plocha **mimo cestu se neoznačuje jako nesjízdná**, i když
  probability je počítaná správně. Postup měření (vše offline, nad `RoadScene.IsRoad` jako ground truth):
  1. LUT `BackProject.RoadProbability` rozlišuje barvy scény správně (vozovka 128,128,128 → **254**,
     tráva 60,140,60 → **0**) — chyba tedy nebyla v klasifikaci barvy.
  2. Příčný profil: barva se překlápí na trávu až v `y ≈ 3,9 m`, ačkoli scéna má okraj v `y = 2,0 m`,
     a to **nezávisle na vzdálenosti** → translace, ne chyba perspektivy.
  3. Round-trip `pixel → zem → pixel` (renderer vs. `Transform`): chyba **~95 px**, blízké body
     `Transform` dokonce zahodil jako „mimo obraz".
- **Příčina:** `rotationWorld2Cam` je inverze **celé** transformace včetně translace (viz `SetOrientation`,
  kde se `M41..M43` před inverzí vrací zpět), a `Vector3.Transform` translaci matice uplatňuje. Ruční
  `x - offset.X, y - offset.Y, -offset.Z` ji tedy započítalo **podruhé**. Chyba je úměrná posunutí kamery
  (`Profile.LeftCameraOff`, výška 0,52 m) — proto se projevila hlavně v řádku obrazu.
  **Platí i pro reálný HW**, ne jen pro simulaci: `OccupancyIntegrator` přes `Transform` vzorkuje *oba*
  kanály a `PathEdgeFinder` jím promítá body cesty.
- **Proč to testy nechytly:** `PolarGridLookupTest` `CameraProjection.Transform` vůbec nevolá — má vlastní
  referenční `GroundToPixel`, a to pro kameru **bez postranního posunutí**, kde je dvojí odečet neškodný.
  Reálná metoda tak nikdy nebyla pokrytá s nenulovým offsetem.
- **Hotovo:** oprava v `CameraProjection.Transform` (původní řádky ponechány zakomentované do ověření
  na HW, viz CLAUDE.md) + dva regresní testy: `ProjekceTamZpet_JeInverzniKRenderu` (round-trip < 0,5 px;
  před opravou ~95 px) a `MimoCestu_JeZeSemantikyNesjizdne` (věcné očekávání nad ground truth scény).
  Měřeno: mimo cestu **647 správně / 0 špatně** (před opravou 741 vzorků, z toho 4 správně).
- **Třetí nález téhož dne: World view kreslil polohu ve dvou různých rámcích.** Z obrázku vypadalo, že
  lokální plán nevychází z robota, ale „z ideální pozice uprostřed cesty". Ve skutečnosti plán vycházel
  správně — z **fúzované pózy** (přes `BuildGeoReference()`, při načtené mapě pevný `MapOrigin`), zatímco
  **značka robota a trajektorie se kreslily ze surového GPS**. Rozestup byl přesně aktuální chyba fixu.
  Oranžové „klubko" v mapě nebyla dráha robota, ale stopa surových fixů — práh `MinTrackStepMeters`
  (0,5 m) propouští právě jen šumové výchylky. Značka navíc míchala zdroje: poloha z GPS, kurz z fúze.
  **Opraveno:** poloha i stopa jdou z fúzované pózy přes tentýž `GeoReference` jako plán a occupancy;
  surové fixy zůstávají jako samostatná vypínatelná vrstva **„Surové GPS"** (výchozí vypnuto) — rozestup
  od značky robota je teď čitelná diagnostika kvality fixu. Detail:
  [world-view.md → Jeden rámec pro všechna lokální data](world-view.md).
  **Neověřeno:** vzhled v běžící aplikaci (nutné potvrdit okem).
- **Drobnost k tomu:** žlutý cíl lokálního plánu neměl tooltip (modrá „mrkev" ve Značkách ho měla).
  Doplněn — popisy se nově drží ve dvou seznamech (`markerTips` pro Značky, `planTips` pro Lokální
  plán), protože se obě vrstvy přestavují nezávisle a jeden společný by si přepisovaly. `FindMarkerTip`
  navíc hledá **jen ve viditelných vrstvách** (dřív by popisek vyskočil i nad vypnutou vrstvou).
- **Čtvrtý nález: robot jede 0,1 m/s, i když je povoleno 1,2 m/s.** Příčinu se podařilo najít až
  měřením v běžící aplikaci — dvě mé hypotézy předtím padly (viz níže), obě proto, že jsem je stavěl
  na offline testu s jednou kamerou a stojícím robotem místo na reálném běhu.
  Postup byl „shora dolů" po stupních, každý stupeň s vlastním číslem z logu:
  1. occupancy grid: `free=3955 unknown=534 blocked=70` — mapa v pořádku;
  2. rychlostní obálka plánovače: `v=1,20 VClear=1,20 VBrake=1,20 freeAhead=5,3 m` — **nesráží**;
  3. `PathPlanner`: `vLimit[0]=1,20`, dráha rovná 6 m, `nejostrejsiRoh=0°` — **nesráží**;
  4. regulátor: `vCmd=0,95 -> v=0,05 m/s, beta=-11,9°, Trot=0,786 s, lookahead=0,15 m` — **zde**.
- **Příčina:** `IMotionProfile.SpeedLimit` váže dopřednou rychlost na dobu dorovnání rotace:
  `v ≤ d / (stability · T_rot)`, kde `stability = 4` a `d` je vzdálenost k lookahead bodu. Dosazeno:
  `0,15 / (4 · 0,786) = 0,048 m/s` — sedí na setinu.
  **Strukturální problém:** `d = max(LookaheadMin, LookaheadTime · v)` se počítá z AKTUÁLNÍ rychlosti,
  takže omezovač závisí na vlastním výstupu. Při nízké rychlosti je `d` zaražené na podlaze 0,15 m →
  strop zůstává nízký → rychlost nízká. Je to západka, ze které se soustava sama nedostane; aby při
  `T_rot = 0,786 s` vyšlo 1,2 m/s, musel by být lookahead 3,8 m.
  Druhý faktor je `MaxAllowedRotationSpeed = π/6` (jen **30°/s**) — proto trvá dorovnání pouhých 12°
  celých 0,79 s.
- **Opraveno (návrh autora):** cílem řízení je nově **nejbližší UZEL DRÁHY před robotem** — z něj se
  bere směr i vzdálenost, do které se váže dopředná rychlost. Dřív se mířilo na *virtuální* bod na
  ideální trase ve vzdálenosti `max(LookaheadMin, LookaheadTime·v)`; ten drží menší boční odchylku,
  ale počítá se z aktuální rychlosti, takže omezovač závisel na vlastním výstupu → západka.
  Autorova formulace: *„musím mířit na bod dráhy před sebou a zároveň uvažovat vzdálenost k němu;
  virtuální bod na ideální trase sice zmenší odchylku, ale blokuje rychlost — kde potřebuju přesný
  průjezd, nasekám waypointy blízko sebe."* Sedí to i s tím, že se dráha přeplánovává každý snímek
  z aktuální pózy, takže se boční odchylka vynuluje sama.
  **Nutný detail:** uzel blíž než `L_d` se musí přeskakovat — jinak je azimut k bodu „pod robotem"
  špatně podmíněný a vzdálenost jde k nule, což by robota zastavilo na každém uzlu.
  Zbývající délka celé dráhy by nešla: na dojezd už je brzdná obálka o krok dřív, byla by to duplicita.
  *(`distToNext` se v `Control` počítalo už předtím a nikde se nepoužívalo — původní návrh tedy
  nejspíš mířil sem.)* Původní varianta ponechána zakomentovaná do ověření na HW.
  Hlídají dva testy, oba ověřené tak, že bez opravy padají: `Straight_ReachesFullSpeed`
  (bez opravy **0,19 z 0,80 m/s**) a `ManyCollinearWaypoints_DoesNotStallAtEach` (bez přeskakování
  uzlů **0,62 z 0,80 m/s** a padají i rohové testy).
  **Neověřeno na HW ani v aplikaci.** Detail a co zbývá viz [path-following.md](path-following.md).
- **Hotovo (diagnostika, zůstává v repu):** `LocalNavigator` vypisuje do Debug outputu čtyři řádky —
  rozpad zápisu snímku (`IntegrateStats`), stavy buněk v koridoru **v rámci robota**, rozpad rychlostní
  obálky (`LocalPlanResult.MinFreeAheadM/MinVClear/MinVBrake` + `SpeedLimitedBy`) a rozpad posledního
  zásahu regulátoru (`PathResult.LastVCmd/LastSpeed/LastBeta/LastRotTime/LastLookahead`). Bez těchto
  čísel se problém hádal třikrát špatně; s nimi byl nalezený na jeden běh.
- **Poučení:** diagnostiku regulátoru je nutné číst z **odcházející** instance při výměně — ta nová
  ještě neřídila (napoprvé z toho byly samé nuly). A minimum přes uzly dráhy musí vynechat poslední
  uzel (tam je zastavení z definice) a inicializovat se z `PositiveInfinity`, ne z `MaxValue`
  (`+Inf < MaxValue` neplatí → vypsalo se `1,8e308`).
- **Otevřené (obojí zapsáno mezi úkoly, neřešeno — mimo rozsah tohoto ladění):**
  - `CameraProjection.TransformBack` vypadá na stejnou třídu chyby (v měření vracel `false` pro
    většinu pixelů a nesmyslné souřadnice pro zbytek); používá ho `TargetPoly` →
    [imu-and-frames.md → Otevřený úkol: ověřit `TransformBack`](imu-and-frames.md).
  - Okluzní pravidlo `InShadow` zahazuje většinu barevných vzorků (`shadow ≈ 5 200` z ~12 000) →
    [occupancy-and-local-planning.md → Otevřené úkoly](occupancy-and-local-planning.md).
- **Odkazy:** `Src/ARBot.Common/Occupancy/{OccupancyIntegrator,LocalNavigator}.cs`,
  `Src/ARBot.Common/Coordinates/CameraProjection.cs`, `Src/ARBot/ViewModels/WorldViewDocument.cs`,
  `Src/ARBot.HAL.Tests/VirtualHwOccupancyTest.cs`,
  [doc/occupancy-and-local-planning.md](occupancy-and-local-planning.md), [doc/world-view.md](world-view.md),
  [doc/imu-and-frames.md](imu-and-frames.md).

## 2026-08-13

- **Globální navigace, fáze 2 a 3** podle [global-navigation-runtime.md](global-navigation-runtime.md).
  Robot teď jede k cíli po OSM síti a trasa je vidět v mapě.
  - **`RouteCarrot`** — jádro celé vrstvy: mrkev je *poslední bod trasy uvnitř lokální mapy*,
    počítáno od průmětu robota k **prvnímu** výstupu. První výstup a ne poslední proto, že kdyby se
    trasa z mapy vynořila a zase vrátila, byl by pozdější kus s robotem nespojený a lokální plánovač
    by cíl na něm neobsloužil. Čistá funkce, 4 testy.
  - **`GlobalNavigator`** (`MessageProcessor`, odebírá jen `RobotStateMsg`, ne celý Stream) —
    póza → LLA → `Navigator.Update` → mrkev → `ILocalGoalSink.SetGoal`. Stavy `NoGoal`/`Driving`/
    `GoalInMap`/`Arrived`/`OffRoute`/`NoRoute`, nová `GlobalNavMsg` (v katalogu → do záznamu a do View).
    8 testů nad syntetickou sítí, bez gridu i bez HW.
  - **Trasa do `GraphNavigationMsg`** při změně trasy nebo jednou za `RouteMessagePeriod` — rozsvítí
    se vrstva „Trasa / graf". Ctrl+klik nově míří do globální vrstvy jako LLA (kus fáze 5 předtažený,
    jinak by nešlo fáze 2–3 vyzkoušet).
  - **`ILocalGoalSink`** dán do `ARBot.Common/Runtime`, ne do `Occupancy` — aby `OsmNav`
    a `Occupancy` na sobě nezávisely, jak návrh vyžaduje.
  - **Změny parametrů podle návrhu:** `LocalPlannerConfig.HorizonM` 6 → **25 m** (není to radius, ale
    délka dráhy; mrkev na okraji mapy je vzdušně 5,9 m, ale cesta k ní přes bludiště klidně 30 m),
    `NavigatorOptions.ArrivalRadiusMeters` 12 → **3 m**.
  - Past při psaní testů: síť je **edge-based**, takže přechody jsou odbočení a musí se registrovat
    `AddTurn` — bez nich trasa neexistuje. Testovací síť to zpočátku neměla a hlásila `NoRoute`.
- **Fáze 4 — detektory záseku a uzavírání hran.** Vrstva si teď sama zavírá cesty, které se ukážou
  jako neprůchozí.
  - **Potenciál φ** = `(1−t)·cena zbytku hrany + cost-to-goal`. Klesá i když robot překážku
    **objíždí** (pole je goal-rooted) — proti vzdušné vzdálenosti, která při objíždění roste,
    je to poctivá míra postupu.
  - **`ProgressWindow`** běží proti **ujeté dráze**, ne času: když robot stojí, okno se neposouvá
    a detektor bloudění se vůbec neuplatní (od stání je detektor A).
  - **A** (nehýbu se) je vypnutý pod `EmergencyStop` a bez platného plánu — jinak by každé zmáčknutí
    stopu za jízdy po 10 s vyrobilo falešný zásek a robot by začal zavírat hrany kvůli tomu, že u něj
    někdo stál. `DriveCommandMsg` nese `EmergencyStop` a chodí po `loop.Output`, takže to nechtělo
    žádné nové drátování.
  - **B** (bloudím) → soft penalizace (hrana jen zdraží), při opakování na téže hraně uzavření.
  - **C** (přehrazeno) → `CloseRoad` hrany **i reverzní** — fyzická zábrana blokuje oba směry.
  - Seznam uzavření je klíčovaný `(WayId, From, To)`, tedy **trvalou identitou** — `Edge.Index`
    platí jen pro jednu instanci sítě. TTL vrací uzavření na soft penalizaci, po `MaxClosures`
    je trvalé. Uzavřené hrany jdou do mapy jako `Collision`.
- **Neověřeno:** běh v aplikaci. Zbývá recovery manévr (couvnutí/otočka — neexistuje, takže A umí
  jen počkat a pak zavřít), průřez koridorem (4b) a ověření na HW (fáze 6).
- **Rebuild na čistém klonu + oprava `build_all.bat`.** Po smazání a novém klonu chyběla
  `NativeLib.dll`; postavena. Skript sám padal na `'cmake' is not recognized` — CMake není
  v systémové `PATH` (je jen ten z VS a přidá ho až `vcvars64.bat`, který skript nevolal) a druhá
  půlka hlásila chyby WSL, protože distro Ubuntu na stroji není. Nejhorší bylo, že skript nakonec
  vypsal „HOTOVO! Zkontrolujte složku /bin." i když nepostavil nic. Nově si VS najde přes `vswhere`,
  ARM64 část se s vysvětlením přeskočí a souhrn říká pravdu (`[OK]`/`[CHYBÍ]` + nenulový exit).
  Past při psaní: `wsl` u chybějící distribuce vrací **-1**, ale `if errorlevel 1` znamená „≥ 1",
  takže záporný kód propadne jako úspěch — všechny kontroly teď porovnávají s nulou.
  - **`RealSense 2.0/` je nově v gitu** → aplikace jde poprvé přeložit i pro `x64`.

- **Mapa se zobrazuje ve world view.** `WorldViewDocument` `MapMsg` uměl už dřív, chyběl druhý
  konec: runtime svou načtenou síť do Streamu neposílal. `ARBotRuntime.MapMessage` se publikuje
  na konci `WireRun` (kdy je připojený i záznam → mapa se přehraje ve View) a pohled otevřený
  až za běhu si ji vyzvedne z runtime (Stream zprávy nepřehrává).

- **Virtuální motory, GPS a IMU — uzavřená simulační smyčka.** Nad ground-truth modelem
  `SimulatedRobot` (`ARBot.Common/Simulation`) přibyly `VirtualMotors`, `VirtualGps` a `VirtualImu`
  v `ARBot.HAL`. Model je ideální + rampa zrychlení; motory jsou **přesná inverze odometrie**
  v `DefaultMeasurementMapper`, takže `omega`, které fúze spočítá, je to, které chtěl regulátor.
  Zapnutí `virtualhw=true` teď vymění i motory/GPS/IMU, start řeší `start=lat,lon[,kurz]`
  s fallbackem na přichycení k nejbližší hraně sítě. Detail: [virtual-hw.md](virtual-hw.md).
  - **Integrace pohybu:** koncová rychlost dělala z rampy dvojnásobnou dráhu, lichoběžník zase
    při velkém kroku rozmazal rychlou rampu přes celý interval → integruje se po 5 ms krocích.
  - **Ověřeno testem uzavřené smyčky** přes skutečný `AsyncFusionEngine`: po jízdě rovně
    i v oblouku je chyba odhadu polohy ~0,2 m a kurzu ~0,01 rad.

- **Opraveno: `FusionConfig.WheelBase` bylo natvrdo 0,5 m** proti profilovým `Profile.Rozchod`
  = 0,41 m a nikde se nesesouhlasovalo (přiřazení existovalo jen ve třech testech). Odometrická
  úhlová rychlost tím byla systematicky podhodnocená o 18 % — **i na reálném robotu**. Nově se
  bere z profilu, regresi hlídá `FusionConfigDefaultsTests`.

- **Opravený závod ve `VirtualMotors`:** baseline enkodéru držené v poli přepisoval
  `GetMeasurement` dřív, než báze stav zveřejnila, takže vyzvednutí v tom okně spárovalo přírůstek
  s časem jiného vzorku (projevovalo se jako občas padající test v plné sadě). Nově se baseline
  posouvá o přírůstek nesený přímo vyzvednutým stavem. **Stejnou strukturu má i `SDC2160Ex`.**

- **Opraveno: odometrie hlásila nulovou rychlost, když ji nikdo nevyzvedával.**
  `MotorStateBase.LeftWheelSpeed` se počítala jako `LeftEncoder / FramePickupPeriod`, jenže
  `FramePickupPeriod` závisí na `GetLastMeasurement()` — a ten v runtime nevolá nikdo,
  `MotorSource` jen odebírá událost. Bez otevřeného okna motorů tak do EKF teklo trvale
  `Velocity(0)` a `AngularRate(0)`; s otevřeným se rychlost počítala přes interval překreslování
  UI. **Týkalo se to i reálného robota.**
  - **Řešení (`MotorStateBase` verze 2):** rychlost kol je vlastní pole, které plní driver ze
    svého vzorkovacího intervalu, a enkodéry jsou kumulativní. Rychlost je tak vlastnost měření
    v jeho čase, ne vlastnost odběru, a mezi oběma cestami odběru nezůstal žádný sdílený stav.
    Upraveny `SDC2160Ex` i `SDC2160`. Zpětně: záznamy verze 1 se načtou, ale rychlosti v nich
    nejsou (enkodér je tam přírůstek a doba vyzvednutí se neserializovala).
  - Zajímavost: přesně takhle to dělal původní zakomentovaný driver `MD23` — odchýlil se až
    `SDC2160Ex`.

- **`start=` inicializuje EKF, ne jen simulaci.** Známá počáteční poloha jde přes
  `AsyncFusionEngine.InitializePosition` rovnou do filtru (kurz jako `HeadingMeasurement`) —
  **platí i pro reálný HW**, kde vím, kam jsem robota postavil. `start=gps` je výslovná volba
  „počkej na fix" (dosud tichý fallback), v simulaci nemá smysl a spadne zpět na přichycení
  k cestě. Bez zadání se na reálném HW nic nemění.

- **První běh se simulovaným HW** (screenshot uživatele): senzory hlásí OK, robot jede po mapě.
  Tři nálezy:
  - **Robot se kreslil otočený o 180°** — `RobotGlyph.Draw` převádí obrys z původní WPF konvence
    (osa Y dolů) přes `lym = -ly`, ale world view si ten výpočet rozkopíroval a převod v něm chyběl,
    přestože komentář tvrdil „shodne s RobotGlyph". Opraveno zavedením společné `RobotGlyph.ToWorld()`,
    kterou teď volají oba pohledy — duplikace byla příčinou, proč se to mohlo rozejít.
    **Netestováno** (žádný testovací projekt nereferencuje `ARBot`).
  - **„Trasa / graf" zůstává prázdná** — čeká na `GraphNavigationMsg`, kterou nikdo neemituje;
    globální navigace zatím neexistuje. Ctrl+klik nastavuje cíl *lokálního* plánovače, ten se kreslí
    do vrstvy „Lokální plán".
  - **Poskakování polohy** je očekávané: virtuální GPS sype σ = 1,5 m a `FusionConfig.GpsPosStd`
    je taky 1,5, takže filtr nepřehání důvěru — jen 1,5 m při 5 Hz je vidět, když robot skoro stojí.

- **Poznamenáno k dořešení:** diagnostika EKF do streamu a záznamu — viz
  [ekf-fusion.md](ekf-fusion.md) → „Otevřený úkol: diagnostika EKF do streamu a záznamu".
  Zpráva `MeasurementDiagMsg` k tomu už existuje i je v katalogu, jen ji nikdo neplní.

- **Ověřeno:** `ARBot.Common.Tests` 447/4, `ARBot.HAL.Tests` 23/1, aplikace se sestaví pro `x64`
  i `OrangePI`. **Neověřeno:** běh aplikace se simulovaným HW po opravě natočení robota.

## 2026-08-12

- **Zprovoznění repa na čistém počítači.** `NativeLib.dll` nešla vybuildit — `build_all.bat` hlásil
  „cmake is not recognized". Příčina nebyla v projektu: VS 2022 Community bylo nainstalované jen
  s .NET workloady, takže chyběl Windows SDK, `vcvarsall.bat` i C++ CMake tools (MSVC toolset
  14.44 tam paradoxně byl jako závislost, ale bez SDK je k ničemu). Po doinstalování komponent
  postavena `Src/NativeFuncs/bin/NativeLib.dll` dokumentovaným postupem (`vcvars64` →
  `cmake --preset windows-x64`). Druhá půlka `build_all.bat` (ARM64 `.so` přes WSL) padá — WSL
  distro Ubuntu na stroji není; pro běh na Windows není potřeba.
  - **Stále chybí složka `RealSense 2.0/`** v rootu repa (není v gitu, jako NativeLib). Bez ní se
    nesestaví `ARBot.HALWindows` → ani `ARBot` pro `x64`. Doplní se z jiného počítače.
  - Repo bylo vlastněné `BUILTIN\Administrators` (klon z elevated shellu) → `git` hlásil *dubious
    ownership*; srovnáno přes `safe.directory`.

- **Virtuální HW: `VirtualCamera` jako náhrada D435.** Nová simulace, která místo snímání renderuje
  RGB + hloubku z načtené OsmNav mapy a pózy robota — účel je vývoj vizuální cesty bez hardwaru
  a reprodukovatelné testy. Návrh i popis: [virtual-hw.md](virtual-hw.md).
  - **Rozvrstvení:** `RoadScene` + `SyntheticFrameRenderer` (čistá geometrie/rasterizace) v
    `ARBot.Common/Vision/Synthetic`, `VirtualCamera` (slupka `ICamera`) v **`ARBot.HAL`** — bez
    platformní závislosti a **bez Intel.RealSense**, takže jde postavit i tam, kde `HALWindows` ne.
  - **Klíčové rozhodnutí:** kamera si vyrobí syntetické pinhole intrinsics a **tutéž instanci
    `CameraProjection` použije k renderování i vrátí z `CreateProjector()`**. Rasterizace je psaná
    jako přesná inverze rozbalení ve `CameraFrameProcessor` (`Vector3.Transform(ray*d, Transformation)`),
    takže neshoda v hloubkové cestě je skutečná chyba, ne artefakt simulace. Hlídá to round-trip test.
  - **Model světa:** dvě vodorovné roviny (vozovka `z=0`, tráva `z=GrassHeight`), na pixel jeden
    paprsek, vyhrává bližší platný zásah — z toho vypadne i správná okluze hrany vozovky. Šum je
    čistá funkce `(seed, snímek, pixel, kanál)`, ne sekvence `Random` → snímek je bitově
    reprodukovatelný nezávisle na počtu vláken.
  - **Šev v `ARBotHW`:** `SetRealHW()` (default, volá se z `Init`) / `SetVirtualHW(VirtualHWOptions)`.
    `ARBotRuntime` ho volá **až za** vytvořením `AsyncFusionEngine`, takže `PoseAt = t =>
    engine.GetStateAt(t)` jde předat rovnou v opcích. Zapíná se `virtualhw=true` + `map=<cesta.osm>`;
    best-effort (chybějící mapa simulaci nezapne, nikdy neshodí start). Runtime nově drží síť
    v `RoadNetwork`/`MapOrigin` — první krok k otevřenému úkolu z [osm-nav.md](osm-nav.md).
  - **`GeoReference` si kamera nezakládá** — dostane ji hotovou. Při té příležitosti zjištěno, že
    `FusionConfig.GeoReference` je dnes **deklarované, ale nezadrátované** (nikdo ho nečte ani
    nenastavuje; komentář slibuje GPS adapter, který neexistuje). Runtime ho při zapnutí simulace
    naplní, aby mapa i fúze počítaly od stejného počátku.
- **Nález k ladění vize:** klasifikátor polárního gridu povoluje `MaxHeightDev(r) = 0,03 + 0,02·r`,
  takže **výchozí tráva 0,10 m je překážkou jen do ~3,5 m**; při 0,25 m je nesjízdná v celém dosahu
  gridu. Není to chyba geometrie (round-trip sedí) — je to vlastnost klasifikátoru, viz
  [virtual-hw.md](virtual-hw.md).
- **Ověřeno:** `ARBot.Common.Tests` 422 prošlo / 4 přeskočeno, `ARBot.HAL.Tests` 15 / 1, obojí `x64`.
  Celá aplikace se sestaví pro `OrangePI` (tj. i drátování se překládá). **Neověřeno:** běh aplikace
  se simulovanými kamerami a `x64` build — čeká na `RealSense 2.0/`.
- **Rozpracováno / další krok:** sjednotit mapu s `WorldViewDocument` (UI si ji pořád načítá vlastní
  cestou); drsnost trávy hashovat podle světové polohy místo pixelu (dnes mezi snímky „bliká");
  virtuální GPS a IMU do stejného ševu.

- **`RealSense 2.0/` doplněna do gitu** (řeší „stále chybí složka" výše — na čistém stroji už není
  co dohledávat z jiného počítače). Složka nebyla ignorovaná omylem: build-output pravidla `x64/` /
  `x86/` v `.gitignore` chytala i její podadresáře. Doplněny negace `!RealSense 2.0/x64/` a `x86/`.
  - **Do gitu jen DLL** (`Intel.Realsense.dll` + `realsense2.dll` pro obě platformy, ~56 MB) — to je
    vše, co `ARBot.HALWindows.csproj` referencuje. Doprovodné `*.pdb` (~200 MB) zůstávají mimo git:
    jsou to debug symboly nativní knihovny, k buildu ani běhu nepotřebné, a `x64/realsense2.pdb`
    má 104 MB, tedy nad 100MB limitem GitHubu — přes LFS by se to protlačit dalo, ale za cenu
    čtvrtiny LFS kvóty a povinného `git-lfs` při klonování (i na OrangePI). Vyloučí je pravidlo
    `*.pdb`, které v `.gitignore` už bylo.
  - Odkazy: [build-and-platforms.md](build-and-platforms.md) (sekce *Externí závislosti*), `.gitignore`.

- **Implementována fáze 0 mise: nouzové zastavení v `ControlLoop`** (zadání:
  [robotour-mission.md](robotour-mission.md)). Smyčka nově odebírá i `IMotorState` (`MotorStateBase` je
  `IPrimaryMessage`, takže do `Consume` už tekla — jen se zahazovala) a při `IsEmergencyStop` posílá
  `Drive(0, stojí ? 0 : rotace)` podle pravidla „rotaci nuluj až ve stoje". `DriveCommandMsg` dostal
  příznak `EmergencyStop` (**FormatVersion 1 → 2**; v1 záznamy se čtou dál, příznak zůstane `false`),
  aby v záznamu bylo vidět *proč* byla nula; přidána diagnostická property `ControlLoop.LastMotorState`.
  Odometrie se pod stopem do fúze **nepouští**.
- **Implementována fáze 0 globální navigace: GPS a odometrie do EKF** (zadání:
  [global-navigation-runtime.md](global-navigation-runtime.md)).
  - `AsyncFusionEngine.InitializePosition(x, y, std, t)` + `IsPositionInitialized` + vystavená
    `GeoReference`. Inicializace navíc **vynuluje korelace polohy se zbytkem stavu** a **zahodí měření
    starší než `t`** (novější přepočítá z nového základu).
  - `DefaultMeasurementMapper`: `GPSState` → `PositionMeasurement` (+ `GPS/speed` nad `GpsMinSpeed`),
    odometrie → `Odo/speed` a `Odo/rate` (`v = (vL+vR)/2`, `ω = (vR−vL)/rozchod`). **První použitelný
    fix polohu inicializuje**, další už jen korigují.
  - Načtení mapy **osamostatněno od `virtualhw`**: `map=<cesta.osm>` nastaví `RoadNetwork` + `MapOrigin`
    a založí z něj `FusionConfig.GeoReference` — počátek daný mapou potřebuje i reálný běh, ne jen
    simulace (a je stejný napříč běhy i záznamy). `virtualhw=true` už jen vymění kamery. Mapper i model
    dostávají **tutéž** instanci `FusionConfig`, jinak by se referenční bod rozešel.
- **Dvě věci našly testy, ne úvaha:**
  1. **`GPSState` je ve STUPNÍCH** (u-blox posílá `1e-7 deg`), `LLA` v radiánech. První verze mapperu
     stupně předávala jako radiány — přesně ta tichá fatální chyba, o jaké si píšeme u
     `InvariantCulture`. Hlídá to test `Gps_IsInterpretedAsDegrees_NotRadians` (fix v počátku roviny
     musí dát lokální `[0,0]`).
  2. **Odůvodnění inicializace polohy v návrhu bylo nepřesné.** Tvrdilo, že vzdálený první fix „gating
     zahodí" — gating se ale uplatní **jen když má měření nastavený `GateThreshold`**, což dnes nikdo
     nedělá. Skutečnost: dnes se fix *přijme*, ale `K = P/(P+R) ≈ 0,31`, takže se stav k pravdě plazí
     sekundy a mezitím se do gridu zapisují pózy stovky metrů mimo; **a jakmile se prahy zapnou, fix se
     opravdu zahodí a filtr robota nenajde nikdy.** Inicializace je potřeba v obou světech. Oba scénáře
     mají po testu a dokument je opravený.
- **Zapsán otevřený úkol: znaménko rotace ověřit na zařízení** — [path-following.md](path-following.md)
  („Převod ω → `dif`"), s odkazem z komentáře v `ControlLoop.OnTick`. Nesrovnalost je jen papírová:
  `rotationSpeed` je +CCW (vlevo), ale `Drive` dokumentuje `dif>0` jako pravé otáčení a `SDC2160Ex`
  ještě posílá `−CalcSpeed(dif)`; výsledek závisí i na tom, které kolo je motor 1. Z kódu se to
  rozhodnout **nedá**. **Autorův odhad: komentář `dif>0 = vpravo` je správný a nesrovnalost je jen
  zdánlivá** (předchozí generace jela s `+ω·Rozchod/2` bez přehození a fungovala). Zkouška je jedna a
  rozhodne obojí: zadat malé `+ω` při nulové rychlosti, vidět kam se robot otočí, a týmž pokusem
  porovnat odometrické `ω` proti `IMUState.AngularVelocity.Z`. Naslepo se to opravovat nemá — je to
  příkazová cesta a otočené znaménko znamená zatáčení od dráhy místo k ní.
- **Opraven faktor 2 v převodu ω → `dif`** (`ControlLoop`). Bylo `dif = rotationSpeed * wheelBase`,
  správně je **`/ 2`**: `dif` je **offset na kolo**, ne rozdíl rychlostí kol, takže
  `vR − vL = ω·rozchod = 2·dif`. Robot by tedy zatáčel **dvakrát rychleji, než regulátor chce**.
  Shodují se na tom tři nezávislé zdroje: (a) předchozí generace
  (`Drive(ReqSpeed, ReqRotationSpeed * Rozchod / 2)`), (b) `TrapezoidMotionProfile`, který používá
  `rozchod2 = rozchod/2` jako rameno pro převod ω ↔ rychlost kola, (c) MicroBasic skript driveru
  (`motor1 = −(curSpeed+curRotSpeed)`, `motor2 = curSpeed−curRotSpeed` — dif se k jednomu kolu přičte
  a od druhého odečte). `ControlLoop` je jediné místo v repu, kde se ω na `dif` převádí. Přidán test
  `RotationSpeed_ToDif_IsHalfWheelBase`; dva existující testy ten starý faktor **kódovaly**, takže
  byly upraveny — a doplněn komentář do `IMotorControl.Drive`, že `difSpeed` je offset na kolo.
  *(Nesahal jsem na **znaménko** — to je zvlášť a patří k ověření na zařízení.)*
- **Znaménko odometrického ω potvrzeno předchozí generací:** `(RightWheelSpeed − LeftWheelSpeed) / rozchod`,
  tedy přesně to, co je implementované (`OdoOmegaSign = +1`). Přepínač zůstává jen jako pojistka pro
  případ jiné polarity enkodérů; formulace v kódu opravena z „NEOVĚŘENO" na „shodné s předchozí generací".
- **Ověřeno:** `ARBot.Common.Tests` **454/458** pod x64 (4 přeskočené jsou původní; nově +16 fúzních
  testů, +4 testy nouzového zastavení, +1 test převodu ω→dif), `ARBot.HAL.Tests` 15/16, build `ARBot`
  (x64) i `ARBot.HALArmbian` (OrangePI) zeleno. **Na zařízení neověřeno nic** — GPS ani motory v běhu
  nebyly a upravený MicroBasic skript není nahraný.

## 2026-08-11

- **Occupancy + lokální plánování dotaženo do runtime.** Přidán `LocalNavigator` (vyšší řídicí smyčka
  jako `MessageProcessor` na vlastním vlákně): odebírá `CameraFrame` z `ControlLoop.Output`, pro **každý
  snímek zvlášť** si vyžádá pózu z EKF v čase jeho pořízení, zapíše do gridu, přepočte EDT, naplánuje
  a hotový `IRegulator` atomicky předá do `ControlLoop.Regulator`. Fronta `DropOldest` — když plánovač
  nestíhá, zpracuje se nejnovější snímek. Zapojeno v `ARBotRuntime.WireRun` (+ `BuildColorProjectionResolver`
  pro semantický kanál, `ARBotRuntime.Navigator` pro UI).
- **`AsyncFusionEngine.GetStateAt` vrací `null` mimo okno historie** místo tiché „nejlepší snahy"
  (bazový, až o sekundu starý stav). `ControlLoop` na `null` zastaví (bezpečný stav), `LocalNavigator`
  snímek zahodí. Hranice okna sama je uvnitř — dotaz přesně na `tBase` platí, jinak by první tik
  zbytečně zastavil (odhalil to existující test `OnTick_CallsDrive_AndEmitsDerivedMessages`).
- **Zprávy + vizualizace:** `OccupancyGridMsg` (oba kanály v lokálním pořadí, 2 Hz) a `LocalPlanMsg`
  (cíl, waypointy, stav, odstup, doba výpočtu) — obojí do záznamu, takže ve View jde zpětně vidět, co
  robot věděl a kudy chtěl jet. Vrstvy jsou ve **world pohledu** (viz revize níže), occupancy jako
  rastr (PNG → `MRaster`), plán jako čára + cíl; cíl se zadává **Ctrl + klikem** do mapy.
- **Revize po review — dvě opravy:** (a) vrstvy původně šly do robot-centrického pohledu, kde by se
  world-kotvená akumulovaná mapa s každou zatáčkou **otáčela**; přesunuty do world pohledu, kde leží
  pevně a sedí na podklad. (b) „plán bez dráhy regulátor nepřepisuje" byla **bezpečnostní díra** —
  mapa se mezitím změnila a na rozjeté trase už mohla být překážka, přičemž watchdog dobrzdí až za
  500 ms (+ ~1 m brzdné dráhy). Nově se rozjetá dráha každý cyklus ověřuje proti aktuální mapě a při
  kolizi v dosahu brzdné dráhy se řízení zahodí okamžitě (`AbortedCollision`). Rozhodnutí:
  [decisions.md 2026-08-11](decisions.md).
- **Testy chytily samy sebe:** tři testy navigátoru procházely **naprázdno** — pomocná metoda volala
  `MessageTarget.Stop()`, který frontu trvale uzavře (`TryComplete`), takže druhý „pump" v testu tiše
  nedělal nic a asserty typu „nic se nezměnilo" platily triviálně. Přepsáno na `Session` (start jednou,
  stop až na konci) + počítadla `ProcessedFrames`/`DroppedFrames`, na která se dá deterministicky čekat.
  Ověřeno i opačně: s vypnutou kolizní kontrolou test skutečně padá.
- **Zaznamenán otevřený úkol: Pitch/Roll patří do stavu EKF.** `ControlLoop.Consume` bere Roll/Pitch
  z „posledního došlého" `IMUState`, který **nenese identitu zdroje** (`IMUState` není `INamedMessage`),
  takže při dvou IMU (VN100 + T265) není poznat od kterého vzorek je a mezi tiky to může přeskakovat
  mezi čidly s jinou montáží a kvalitou. Navíc to obchází fúzi — bez gatingu, bez kovariance a bez
  dopředikování do času tiku, zatímco zbytek `RobotState` fúzovaný je. Návrh řešení + kontrola dopadu
  v [ekf-fusion.md](ekf-fusion.md); odkazy doplněny i do [imu-and-frames.md](imu-and-frames.md) a do
  XML komentářů u `ControlLoop.Consume` a `RobotState.Pitch`. **Neopraveno** (je to zásah do stavového
  vektoru filtru).
- **Ověřeno:** `ARBot.Common.Tests` **415/415** pod x64, build ARBot (x64) i HALArmbian (OrangePI) zeleno,
  self-test (`selftest=true st_seconds=8 no_uart=true`) potvrdil, že runtime s novým uzlem čistě
  nastartuje, vykresluje (59 renderů) a skončí. **Kamery nejsou namontované** → celý řetěz je
  odsimulovaný nad syntetickou kamerou; výkon na OrangePI zbývá změřit.
- **Globální oprava typu `Word` → `World`.** Historický překlep se táhl přes celou vizuální/geometrickou
  cestu (`WordPoints`, `WordPointsCount`, `WordObstaclePoints*`, `WordPoint`/`WordPoint2D`,
  `CameraToWordTransform`, `WordToWordTransform`, `rotationWord2Cam`) — 300 výskytů ve 28 souborech
  včetně `NativeFuncs` (`.cpp`/`.hpp`, komentáře v `.asm`/`.S`) a dvou `doc/*.md`. Přejmenováno jen
  tam, kde `Word` znamenalo *svět*; **nedotčeno** zůstalo 16bitové „word" v `MMR`/`IMMR`,
  `dword`/`word ptr` v assembleru, „odvození ve wordu" v `SimpleModel` (Word dokument) a `ThirdParty`.
  Jde o čistě jmenné přejmenování — `ComputeInfo` je `LayoutKind.Sequential` (jména polí ABI neovlivní)
  a binární formáty zpráv (`PathEdgeMsg`) se nemění. Stejným tahem opraven i překlep
  `Trasnformation` → `Transformation` (`IModelState`, `RobotState`, `ModelState`, `EKFModel3State`).
  **Ověřeno:** `ARBot.Common.Tests` 419/419 pod x64, build `ARBot.Common` i `ARBot` (x64) zeleno.
- **Návrh dalšího kroku: OsmNav v runtime + mise Robotour (zatím jen na papíře, žádný kód).** Rozdělen
  na dvě vrstvy nad `LocalNavigatorem` a zapsán do dvou nových dokumentů:
  [global-navigation-runtime.md](global-navigation-runtime.md) (`GlobalNavigator` — LLA cíl, trasa po
  OSM síti, metadata o postupu úseků, detekce záseku/bloudění/přehrazené cesty, uzavírání hran) a
  [robotour-mission.md](robotour-mission.md) (`MissionController` — depo → nakládka → vykládka → depo,
  čtení QR z pravé kamery). Klíčová rozhodnutí návrhu: **globální vrstva předává dolů „mrkev" na trase
  (~5 m), ne cílový bod** (vzdálený cíl si `LocalPathPlanner` promítá po přímce na hranici gridu, což by
  mířilo přes domy); **postup se měří jediným potenciálem** φ = zbytek hrany + cost-to-goal ze `GoalFieldu`
  (klesá i při objíždění, na rozdíl od vzdušné vzdálenosti); **tři oddělené detektory** (nehýbu se /
  nepostupuju / přehrazeno) s eskalací soft-penalizace → `CloseRoad` obou směrů + TTL; **overlay uzavření
  přežije změnu cíle**, takže návrat do depa nezajede do téže slepé uličky. Znovupoužívá se `MapMsg`
  a `GraphNavigationMsg` (world pohled je už kreslí).
- **Nález při analýze: GPS ani odometrie nejsou napojené na fúzi.** `DefaultMeasurementMapper` mapuje jen
  `IMUState` (kurz + gyro), `PositionMeasurement` nikdo nevyrábí a `FusionConfig.GeoReference` nikdo
  nenastavuje ani nečte (world pohled si ji sestavuje ad hoc z posledního fixu a `RobotStateMsg`).
  Stav EKF `[X, Y, θ, v, ω]` tedy nemá **žádné** měření polohy ani rychlosti — pro globální navigaci je
  to **blokující prerekvizita** (fáze 0 v novém dokumentu). Doplněno i do
  [ekf-fusion.md](ekf-fusion.md) souvislosti („zbývá: SensorAdapters").
- **Revize návrhu po diskusi (šest změn, všechny věcné):**
  1. **Mrkev jde až na okraj lokální mapy**, ne 5 m dopředu (poslední bod trasy uvnitř gridu, po
     *prvním* výstupu z něj) — jinak je lokální plánovač krátkozraký a v bludišti vjede do slepé
     odbočky, o které occupancy grid **už ví**. Důsledek: `LocalPlannerConfig.HorizonM` je **limit
     délky dráhy** (ne radius), takže z 6 m na **25 m** — cesta k bodu 6 m daleko může mít v bludišti
     30 m a plán by se utínal. Parametr `FinalApproachM` tím zanikl: „cíl uvnitř gridu ⇒ mrkev = cíl".
  2. **`RoadNetwork` je property `ARBotRuntime`** (+ `GlobalNavigator`); mapa se načítá **parametrem
     příkazové řádky `osm=`** (soutěž musí startovat bez klikání) nebo z UI, které o stavbu požádá
     runtime a jen odebírá `MapMsg`.
  3. **Návrat do depa je normální `SetGoal(depo)`**, nikoli `ClearGoal` — v textu se to pletlo
     s interním `GoalField.ClearGoal()`. `Cancel()` teď znamená výhradně „přestaň jezdit".
  4. **Počátek ENU roviny se bere ze OSM mapy** (střed bboxu), ne z prvního GPS fixu: je znám před
     fixem, je stejný napříč běhy i záznamy a nemůže se za běhu posunout. Důsledek pro EKF: první
     `PositionMeasurement` musí stav **inicializovat**, ne jen korigovat (jinak by grid skočil).
  5. **Čtení QR = handshake s nouzovým zastavením.** Robot dojede a stojí; obsluha zmáčkne
     nouzové zastavení, **teprve pak** se zapne scanner; přečtený cíl obsluha v UI **potvrdí**
     (s odvozenými souřadnicemi, vzdáleností a délkou trasy) a pak stop uvolní. Jeden opakovaně
     použitý podautomat „servisní okno" pro všechna tři zastavení. `IMotorState.IsEmergencyStop`
     **už existuje** a teče ve `MotorStateBase`, takže je to jen odběr zprávy. Zametání otočkou za
     kódem **zamítnuto** — pod nouzovým zastavením se robot nesmí hýbat a u něj stojí člověk. Nouzové
     zastavení za jízdy → `Paused` a po uvolnění se pokračuje k témuž cíli (ne `Aborted`).
  6. **Dekodér QR = ZBar** (binding `zbar-sharp` z ARBot2 → `Src/ThirdParty/ZBar/`), ne ZXing.Net:
     v předchozí generaci se osvědčil. Dvě povinné odchylky od původního kódu: **nepoužívat
     `System.Drawing`** (`ToBitmap()`/`Scan(System.Drawing.Image)` je na Armbianu nedostupné — místo
     toho surové **Y800** přes `ZBar.Image.Data`, což je i rychlejší) a zajistit `libzbar` na obou
     platformách (`DllImportResolver` kvůli `libzbar.so.0`). Formát kódu je `geo:` a parser se portuje
     1:1 včetně sufixů `n/s/e/w` a **`InvariantCulture`** (pod `cs-CZ` by `49.2103` → 492103; má na to
     test).
- **Druhá revize (upřesnění zadání):**
  1. **`GeoReference` se zakládá v rámci načtení mapy** (`ARBotRuntime` vyplní `FusionConfig.GeoReference`),
     takže první `PositionMeasurement` už ji má; fallback „z prvního fixu" zůstává pro běh bez mapy —
     přesně jak to `FusionConfig` už dnes popisuje.
  2. **Nalezen konkrétní důsledek počátku uprostřed mapy:** `EKFModel` startuje s `P0 = DenseIdentity(5)`,
     tedy σ = 1 m pro polohu, a gating je χ² (2 DOF, 0,95 → ≈ 6,0). První fix stovky metrů od nuly dá
     `NIS ≈ 2,7·10⁴` → `Reject` ho **zahodí** a filtr robota nikdy nenajde. Fáze 0 proto musí obsahovat
     **inicializaci stavu z prvního přijatého měření polohy** (nastavit `X, Y` a blok `P` na `R`,
     gating pro toto jedno měření vynechat). Latentní chyba už dnes — neprojeví se jen proto, že GPS
     do filtru nevstupuje vůbec.
  3. **Nouzové zastavení řeší `ControlLoop`, ne stavový automat mise:** drží si poslední
     `IsEmergencyStop` (`MotorStateBase` už do `Consume` teče, jen se zahazuje) a nuluje rychlost;
     **všechny ostatní smyčky běží dál**, takže watchdog nevyprší, plán je pořád aktuální a po uvolnění
     regulátor plynule pokračuje. Stav `Paused` z předchozí verze návrhu tím **zanikl** (a mapa se
     mezitím dál plní). Dopad: detektor záseku „nehýbu se" musí být pod stopem **vypnutý**, jinak by
     stání u nakládky vyrobilo falešný zásek a zavíralo hrany v mapě. Přidána fáze 0 mise — je to malý
     samostatný kus, užitečný i bez mise.
  4. **Čtení kódů potvrzeno:** dvě čtení — v depu (místo nakládky) a na místě nakládky (místo
     vykládky); na vykládce už se nečte nic a jede se na zapamatované depo.
- **Třetí revize (dotažení tří detailů):**
  1. **Inicializace polohy je funkce fúze, volaná misí:** `AsyncFusionEngine.InitializePosition(x, y, std, t)`
     + `IsPositionInitialized` místo „první měření se chová jinak". `MissionController` ve stavu
     `ArmingAtDepot` čeká na nepřerušeně kvalitní fix (`IsFixed`/`NumberOfSatellites`/`Hdop`) po
     `DepotFixSec`, fixy z okna **zprůměruje** (robot stojí) a **rozptyl** okna použije jako `std` i jako
     kontrolu kvality. Depo je tím nejpřesněji zaměřený bod mise — a je to jediný cíl, který nepřijde
     z QR kódu. Pro běh bez mise má `ARBotRuntime` hloupější fallback (první vyhovující fix).
  2. **`Arrived` stojí na póze z EKF a na toleranci `NavigatorOptions.ArrivalRadiusMeters`**, která se
     nastavuje podle toho, že **stanoviště je větší než chyba dojezdu** (12 → **3 m**). Zrušena
     podmínka „a musí stát" i ruční tlačítko „jsem na místě" z předchozí verze — obojí bylo řešení
     problému, který neexistuje. Zastavení na stanovišti je dvoufázové: `Cancel()` (řízené dobrzdění
     existující cestou přes watchdog, dráha se přitom pořád hlídá proti mapě) a `Regulator = null`
     teprve až robot stojí; tvrdá varianta zůstala pro `Aborted`.
  3. **Vzorec pro stop:** `Drive(0, aktuální rychlost == 0 ? 0 : požadovaná rotace)` — jedno pravidlo
     pro obě situace: dokud se kola točí, zůstává rotace (dobrzdění je **řízené**), a jak robot stojí,
     je poslední odeslaný příkaz `(0, 0)`, takže po uvolnění stopu není žádný transient. Tím padla moje
     otázka „nulovat i rotaci?" — odpověď je „ano, ale až ve stoje". Rychlost se bere z motorů
     ne z fúze; chybějící stav motorů = počítá se jako stojící.
  4. **Bez epsilonu — porovnává se na přesnou nulu.** `MotorStateBase.LeftWheelSpeed` je
     `LeftEncoder / FramePickupPeriod`, kde `LeftEncoder` je **přírůstek** enkodéru za rámec
     (`SDC2160Ex` posílá `leftEnc - lastLeftEnc`) — není to filtrovaná ani derivovaná hodnota, takže
     když se nepohnul ani tik, je to přesně 0,0. Motory jsou řízené pozičně ve zpětné vazbě, takže
     „nepohnul se ani tik" znamená „stojí". Parametr `EStopSpeedEps` tím zanikl.
  5. **Nález: řadič si nouzové zastavení ošetřuje sám** — MicroBasic skript v SDC2160 (v hlavičce
     `SDC2160Ex.cs`) při `di3=0` nuloval `reqSpeed` **i** `reqRotSpeed`; `curSpeed`/`curRotSpeed`
     k nule dojedou přes svou `acceleration`, tedy pozvolna (varianta s okamžitým `curSpeed=0` je
     záměrně zakomentovaná). Rotaci ale nuloval hned, takže dobrzdění bylo vždy „rovně" a hostitelské
     pravidlo by se k motorům nedostalo. Řadič je ten, kdo skutečně brzdí — hostitelská změna
     v `ControlLoop` drží konzistenci softwaru s realitou (`DriveCommandMsg`, žádný zastaralý příkaz,
     „stání není zásek") a funguje i pro `DummyMotors`/simulaci.
- **Změna firmwaru motorové jednotky (jediná dnešní změna kódu).** Skript v `SDC2160Ex.cs` upraven na
  totéž pravidlo jako host: `if di3=0 then reqSpeed=0; if curSpeed=0 or acceleration<=0 then reqRotSpeed=0`.
  `curSpeed=0` je dosažitelné **přesně** (celočíselná rampa končí clampem `curSpeed=1000*reqSpeed`);
  pojistka `acceleration<=0` uzavírá jedinou cestu k nekonečné otočce na místě (nenastavená `VAR 1` ⇒
  rampa nepostupuje ⇒ `curSpeed` nuly nikdy nedosáhne). **Watchdog (500 ms) zůstal záměrně jiný** —
  nuluje obě složky hned, protože u mrtvého hosta je poslední rotační příkaz zastaralý a slepé zatočení
  při dojezdu je horší než dojezd rovně. Předchozí varianta je ve skriptu zachovaná zakomentovaná
  (pravidlo „nemazat starou implementaci, dokud novou nepotvrdí ověření").
  **Ověřeno: build `ARBot.HAL` (x64) zeleno — nic víc ověřit nešlo.** Skript je *zdroj*, ne kompilovaný
  kód: do jednotky se nahrává zvlášť (Roborun+ / MicroBasic), takže **dokud se nenahraje, chování robota
  se nemění**. Na zařízení je nutné ověřit: stop rovně → zastaví rovně; stop v zatáčce → dotočí,
  zastaví a **netočí se na místě**; uvolnění → plynule pokračuje; zabitý host → obě složky na nulu.
- **Rozpracováno / další krok:** fáze 0 mise (nouzové zastavení v `ControlLoop` — malý samostatný kus)
  a fáze 0 globální navigace (GPS + odometrie do EKF, `GeoReference` z mapy, `InitializePosition`).

## 2026-08-10

- **Návrh occupancy gridu a lokálního plánování (zatím jen na papíře).** Probrán celý řetěz od
  `CameraFrame` po `RegulatorWayPoint[]`: kartézský grid 5 cm kotvený ve světě (kruhový buffer,
  posun bez rotace), **dva rovnocenné kanály** `LOcc` (z hloubky) + `LRoad` (z RGB) jako log-odds
  ve `sbyte`, distance transform pro odstupy, A\* s cenou = jízdní čas + čas otočení, string-pulling
  na waypointy s `MaxPositionError` = skutečná volná rezerva. Klíčové: „skrz neznámo se smí plánovat,
  ale nesmí se do něj vjet" se neřeší zvláštním pravidlem, ale invariantem *nejeď rychleji, než z čeho
  zastavíš na hranici potvrzeně průjezdného*. Hystereze plánu zamítnuta (držet plán nad starší mapou =
  riziko kolize); stabilita se řeší započtením otočení do ceny. Zadání implementace v novém
  [occupancy-and-local-planning.md](occupancy-and-local-planning.md) (9 fází), rozhodnutí v
  [decisions.md 2026-08-10](decisions.md). **Kód zatím žádný** — příští krok je fáze 1 (`OccupancyGrid`).
- **Implementováno algoritmické jádro occupancy + lokálního plánování** (`Src/ARBot.Common/Occupancy/`):
  `OccupancyGrid` (kruhový buffer, dva log-odds kanály v `sbyte`), `OccupancyIntegrator` (gather zápis
  obou kanálů z `CameraFrame`), `ClearanceField` (exaktní EDT Felzenszwalb–Huttenlocher),
  `LocalPathPlanner` (A\*, string-pulling → `RegulatorWayPoint[]`) + tři konfigurace. `Profile.PrefDist`
  = 0,8 m. `CameraFrame` **FormatVersion 3 → 4** (serializovaný popis projekce `CameraProjectionInfo`).
  Ověřeno: `ARBot.Common.Tests` **399/399** pod x64, build ARBot (x64) i HALArmbian (OrangePI) zeleno.
  Zbývá napojení na runtime (`LocalNavigator`, zprávy, vizualizace, cíl z UI) a **ověření výkonu na HW**.
- **Návrh se při implementaci opravil: azimutové hranice gridu jsou geometricky neproveditelné.**
  U sklopené kamery není sloupec obrazu konstantním azimutem — azimut pozemního bodu se na jednom
  sloupci mění s řádkem skoro o celou šířku buňky, takže jediná hodnota na hranici je systematicky
  špatná. Odhalil to test, který hranice měl ověřit. Místo nich se azimut hledá **projekcí bodu země
  do obrazu a odečtením sloupce**, což mapování z `BuildGrid` invertuje přesně (stejný vzor už
  používá `PathEdgeFinder`). Rozhodnutí: [decisions.md 2026-08-10](decisions.md).
- **Dvě chyby nalezené při implementaci (opraveny):** (a) `CameraProjection.Transform` promítal i body
  **za** kamerou — chybí kontrola `Z > 0`, perspektivní dělení záporným Z převrátí znaménka, takže bod
  4 m za robotem vyšel jako pixel před ním (latentní i pro `PathEdgeFinder`); (b) `CameraFramePool.CopyInto`
  nekopíroval nově přidané pole rámce, takže `Projection` se do záznamu nedostala — pool je na přidávání
  polí do `CameraFrame` systematicky náchylný, stojí za pozornost při každém dalším poli.
- **Oprava `CameraProjection` — záměna přetížení `ToDistort(int,int)` / `(float,float)`.** Dvě chyby
  najednou: (a) konstruktor plnil `toDistortCache` přes int přetížení, které četlo *právě plněnou,
  ještě prázdnou* cache → cache zůstala **celá nulová** a `UnDistort<T>(Image<T>)` vracel konstantní
  obraz; (b) větev „mimo rozsah" volala sama sebe (nekonečná rekurze) a navíc škálovala `Fx/PPx`
  podruhé. Bez živého dopadu — `UnDistort` nikdo mimo `CameraProjection` nevolá a hloubková cesta
  (`camera2DToCamera3DCache`) se plní přímým výpočtem. Nalezeno při přípravě serializace projekce do
  `CameraFrame`. Ověřeno: nové testy proti původnímu kódu selžou, s opravou projdou; `ARBot.Common.Tests`
  pod x64 **328/328**. Odkazy: `Src/ARBot.Common/Coordinates/CameraProjection.cs`,
  `Src/ARBot.Common.Tests/Common/CameraProjectionDistortTest.cs`.

## 2026-08-09

- **PathEdges do `CameraFrame` (oprava zahazovaného výpočtu).** Revize odvozených entit snímku odhalila,
  že `cu.PathEdges(...)` v `D435Camera` výsledek odjakživa zahazovalo a `PathEdgeFinder` (bez call-situ
  v runtime) si hrany počítal duplicitně sám. Výpočet přesunut do `CameraFrameProcessor` (volitelný
  `IComputeUnit`, **bez fallbacku**), výsledek nově v `CameraFrame.PathEdges` a serializuje se s rámcem
  (**FormatVersion 3**, čtecí větve v1/v2 zachovány). `PathEdgeFinder.Process` bere předem spočtené
  `Items[].Edges`; pooly (`CaptureFramePool`/`CameraFramePool`) hrany nulují/předávají referencí jako
  `Grid`. `ARBotRuntime` dává procesoru per-kamera `NativeComputeUnit`. Rozhodnutí + odůvodnění:
  [decisions.md 2026-08-09](decisions.md). Ověřeno: build x64 + OrangePI (HALArmbian) zeleno, testy
  `ARBot.Common.Tests` 326/326 (nové: roundtrip v3 s hranami, čtení v2 bez hran, procesor s fake
  `IComputeUnit` vč. škálování do RGB). **Na HW neověřeno** (výkon nativního `FindPathEdge` na vlákně
  kamery per snímek — sledovat `compute_ms` v traversability CSV).
- **Úklid `D435Camera`: odstraněna kamerová `BackProject` větev** (obě HAL). Mrtvý dev kód — probability
  i hrany počítá `CameraFrameProcessor`; s větví odešla i property `BackProject`, `resizedColorImage`
  a zakomentovaný zbytek `cu.PathEdges` (nová cesta už potvrzena testy). Následně odstraněno i pole `cu`
  a konstruktory s `IComputeUnit` (žádný volající je nepředával; hlavní konstruktor je nyní
  `D435Camera(string sn, CameraSettings rgb)`). Build x64 (ARBot, Record, HAL.Tests) + OrangePI zeleno.

## 2026-08-07

- **Šířka cesty v mapě (proměnná, přes šířku v uzlu).** Do `OsmNav.Graph.Node` přidána `Width` [m] —
  cesta tak může být na začátku/konci různě široká (interpolace podél hrany) a v křižovatce se hrany
  **hladce napojí** (sdílí šířku uzlu). `GraphBuilder.BuildNetwork(..., defaultWidthMeters=2.0)`: šířku
  uzlu spočítá jako **max přes incidentní cesty** (default, nebo z OSM tagu `width`/`est_width` — parsuje
  metry; uzel s vlastním `width` tagem má přednost). Přeneseno do `MapMsg.MapNode.WidthMeters`. Render ve
  World: cesty jako **vyplněné pásy proměnné šířky** (lichoběžník na hranu + kotouč v uzlu), vše
  **sjednoceno** (`MultiPolygon.Union()`) → uniformní průhlednost + jeden vnější obrys; šířka [m] × `1/cos(lat)`
  (Mercator). V panelu pole **„Šířka cesty [m]"** (`DefaultRoadWidthMeters`, `NumericUpDown`) se uplatní
  při načtení. Ověřeno: OsmNav testy 76/76, screenshot (vzorová `.osm`: obvod `width=6`, diagonály default 2
  → viditelný taper + hladké křižovatky). Build x64 zeleno.

  ![Mapa z OsmNav se šířkami cest: obvod (OSM width=6 m) široký, diagonály se zužují k prostřednímu uzlu (default 2 m), hladké křižovatky](media/world-view-road-width.png)

- **Fix UI: panel „Mapa a vrstvy" přetékal.** Tělo panelu (`ScrollViewer`) mělo pevný `MaxHeight=440`,
  takže na nižším okně obsah přetékal pod mapu bez scrollbaru. Nově se `MaxHeight` odvíjí od výšky mapy
  (`$parent[Grid].Bounds.Height` − chrome, přes `SubtractConverter`) → scrollbar naskočí přesně, když se
  obsah nevejde; jinak se panel roztáhne dle obsahu. Ověřeno screenshotem na zmenšeném okně.
- **Sjednocení převodu domény→zpráva na konvenci `ToLogMessage()`.** `MapMsg` (viz 2026-08-06) původně
  konvertoval statickou tovární metodou `MapMsg.FromRoadNetwork(RoadNetwork)`. Přepsáno na projektovou
  konvenci: konverzi vlastní **doména** — `RoadNetwork.ToLogMessage()` → `MapMsg`; `MapMsg` je zpět čisté
  pasivní DTO (nezná `RoadNetwork`, odpadla závislost `Logs → Graph`). Konvenci jsem zaznamenal do
  [architecture.md](architecture.md) (sekce „Převod doménového stavu na zprávu") a [CLAUDE.md](../CLAUDE.md).
  Build x64 zeleno.

## 2026-08-06

- **World (geo) pohled — nový dokovatelný dokument `WorldViewDocument`.** Analogie robot-centrického
  pohledu, ale v geografickém rámci nad mapovým podkladem. Menu **Tools → World**.

  ![World pohled: OSM podklad, robot jako metrický tvar, trajektorie, sbalovací panel vrstev](media/world-view.png)

  *(Screenshot pořízen bezobslužně režimem `worldshot=true` — otevře World, nakrmí syntetickou
  trajektorií + polohou nad Prahou, hluboko přiblíží na robota a uloží `doc/media/world-view.png`.)*
  - **Hotovo (odsimulováno x64, build zeleno):**
    - Mapový engine **Mapsui** (`Mapsui.Avalonia12` 5.1.0 + `Mapsui.Nts` + `BruTile.MbTiles`) — ověřena
      kompatibilita s Avalonia 12.0.3 (dedikovaný balíček `Mapsui.Avalonia12`).
    - Přepínatelný **podklad**: OSM online / offline MBTiles / žádný. Vypnutí podkladu (nebo zdroj `None`)
      **nevytvoří žádnou dlaždicovou vrstvu** ⇒ na OrangePI žádné pokusy o internet; na ARM (`#if IsARM64`)
      je i výchozí podklad `None`.
    - **Vrstvy** (vypínatelné): poloha+kurz (`GPSState`+`RobotStateMsg`), trajektorie (GPS stopa),
      trasa/graf a značky (`GraphNavigationMsg`). Backpressure „latest-wins" jako u ostatních dokumentů.
    - View hostuje Mapsui `MapControl` v code-behind (mimo design-time), ovládací panel + info v XAML
      (compiled bindings ověřeny buildem).
  - **Poznámka k datům:** `GraphNavigationMsg` se zatím na `Stream` neemituje (OsmNav není napojen na
    řídicí smyčku) → vrstvy trasa/graf/značky jsou připravené, ale prázdné, dokud data nepotečou.
    Poloha + trajektorie fungují živě (GPS + `RobotStateMsg` přes `ControlLoop.EmitDerived`).
  - **Nutno ověřit na zařízení:** Mapsui renderuje přes SkiaSharp — na ARM64 ověřit nativní SkiaSharp assety.
  - **Rozhodnutí:** volba Mapsui (vs. vlastní tile control) — viz [decisions.md](decisions.md).
  - **Odkazy:** `Src/ARBot/ViewModels/WorldViewDocument.cs`, `Src/ARBot/Views/WorldViewDocumentView.axaml(.cs)`,
    menu v `MainWindowViewModel`/`MainWindow.axaml`, [doc/world-view.md](world-view.md).
  - **Doplněk:** ovládací panel je **sbalovací** (přepínač „☰ Mapa a vrstvy", stav `PanelExpanded`), aby
    nebránil pohledu na mapu. Přidán **vestavěný export výřezu do MBTiles** (tlačítko „⬇ Uložit výřez jako
    MBTiles"): stáhne dlaždice OSM aktuálního výřezu z13–19 a zapíše `.mbtiles` (`sqlite-net`), s tvrdým
    stropem počtu dlaždic (5000), throttlingem a User-Agent (OSM tile usage policy). Slouží k rychlému
    pořízení offline podkladu bez externích nástrojů. Odsimulováno x64 (build zeleno); reálné stahování
    a chování okna neověřeno tady (GUI).
  - **Fix (runtime):** `sqlite-net` (z `BruTile.MbTiles`) padal při prvním `SQLiteConnection` na
    `You need to call SQLitePCL.raw.SetProvider()` — bundle balíček se transitivně nepřitáhl. Řešeno
    jednorázovou explicitní inicializací `SQLitePCL.raw.SetProvider(new SQLite3Provider_e_sqlite3())`
    (`EnsureSqliteProvider`) před zápisem exportu i před čtením offline MBTiles. Ověřeno koncově izolovaným
    konzolovým testem s týmiž verzemi balíčků (SQLitePCLRaw 3.0.2). Pozn.: na ARM64 ověřit nativní
    `e_sqlite3` assety na zařízení.
  - **Vizualizace mapy z OsmNav (`MapMsg`):** nová zpráva `MapMsg` (uzly v LLA stupních + hrany) +
    konverze ze sítě (obousměrné hrany se deduplikují na jednu úsečku). Registrována v
    `MessageCatalog`. World dokument má vrstvu **„Mapa (síť)"** (jedna `MultiLineString` featura, efektivní
    i pro velkou síť; přestavuje se jen při nové mapě) a tlačítko **„Načíst OSM mapu…"** (`LoadOsmMapAsync`:
    `.osm` → `OsmXmlReader` → `GraphBuilder` pěší profil → `RoadNetwork` → `MapMsg` → vrstva, parsování na
    pozadí). Souřadnice jsou geografické → kreslí se přímo (bez zarovnávání lokálního rámce). Ověřeno
    screenshotem (worldshot načte malou vzorovou `.osm` síť). OsmNav zatím na Stream `MapMsg` neemituje —
    vrstva ožije i z runtime, až se OsmNav napojí; teď se plní ručním načtením. Panel zvětšen → tělo je
    rolovatelné (ScrollViewer).
  - **Robot jako tvar + hluboký zoom:** robot se v mapě kreslí jako **metrický polygon** ze sdíleného
    `RobotGlyph.OutlineMeters` (místo trojúhelníku) — orotovaný o kurz, převedený do Mercatoru s korekcí
    `1/cos(lat)` (reálná velikost, škáluje se se zoomem). Povoleno **hlubší přiblížení** nad rámec dlaždic
    (`OverrideZoomBounds`, ~z23), protože ~0,5 m robot je při běžném zoomu subpixelový. `RobotGlyph` dostal
    veřejný `OutlineMeters` (jediný zdroj tvaru). Build x64 zeleno, `WorldViewDocument` bez varování.

## 2026-08-04

- **Integrace `Maps/OsmNav` do `ARBot.Common` + testy.** Do projektu nakopírován modul OSM navigace
  z jiného projektu (`Maps/OsmNav/…`: Geo, Graph, Osm, Routing, Navigation, Colider) a jeho testy.
  Zaintegrováno do stávajících projektů (žádný samostatný `.csproj` — SDK globbing).
  - **Hotovo:**
    - Přemapování namespaců podle konvence odvozené od cesty: `OsmNav.Core.Geo/Graph`, `OsmNav.Osm/Routing/
      Navigation` a odchylný `Colider` → `ARBot.Common.Maps.OsmNav.{Geo,Graph,Osm,Routing,Navigation,Colider}`.
    - Zdroj neměl `ImplicitUsings` (cílový projekt je taky nemá) → doplněny explicitní `using` (System,
      Collections.Generic, Linq; +System.IO u `OsmXmlReader`) a `#nullable enable` do souborů s nullable anotacemi.
    - Testy převedeny z **xUnit → NUnit** (74 testů, 22 souborů): `[Fact]→[Test]`, `Assert.Equal(…,N)→
      Assert.That(…, Is.EqualTo(…).Within(1e-N))`, `Assert.Single`, `Contains/DoesNotContain`, `False/Empty/
      InRange/Same/…`. Konverzní část paralelizována přes subagenty s jednotnou převodní tabulkou.
    - **Kolize jmen `Point2D`:** existuje `ARBot.Common.Point2D` v kořenovém namespace; ten podle pravidel
      C# přebíjí `using`-importovaný `…OsmNav.Colider.Point2D` (file-scoped namespace testů je vnořen pod
      `ARBot.Common`). Dočasně vyřešeno přesunem `using …OsmNav.Colider;` **pod** `namespace …;` (viz níže,
      poté zrušeno sloučením typů).
    - Odstraněny přenesené build artefakty (`obj/`, `bin/`).
  - **Ověřeno:** `dotnet build` + `dotnet test` pod `x64` — OsmNav 74/74 prošlo; celá sada 316 passed /
    4 skipped / 0 failed. Čistě algoritmické (bez HW), na zařízení netřeba ověřovat.

- **Sjednocení `Point2D` (float) — provedeno.** Místo dvou planárních bodových typů ponechán sdílený
  `ARBot.Common.Point2D` (float) a OsmNav double-verze smazána. Vyžádalo si to přepis `MotionArc` do
  algebry bod/vektor (`Point2D` pozice + `Vector2D` posun), a to **bez alokací** — `Vector2D` je class,
  tak se posuny/rotace/vzdálenosti počítají v lokálních `double` (helpery `Offset`/`Rotate`/`Hypot`).
  Přesnostní kompromis (float u téměř rovných oblouků, ~mm) je vědomý a funkčně neškodný. Detaily a *proč*
  viz [decisions.md](decisions.md) (záznam 2026-08-04). Kolize jmen tím definitivně zmizela (workaround v testech vrácen).
  `Point2DTests` přepsán na sdílenou algebru. **Ověřeno x64:** OsmNav 76/76, celá sada 318 / 4 skip / 0 fail.

- **Sjednocení `Point2DF` → `Point2D` — provedeno.** Odstraněn druhý float bodový typ (`Point2DF`),
  který sloužil jen jako blittable nosič pro nativní interop (`Depth2XYZ`/`DepthTransform*`/`Segment2`)
  a tabulku `Camera2DToCamera3D`. Bezpečné: identický nativní layout (ABI beze změny), žádné operátory
  ani `.Distance` se nepoužívaly, přesnost stejná (oba float). Upraveny `ICameraProjection`/`CameraProjection`,
  `NativeComputeUnit`, `HALWindows/D435CameraProjection`; `HALArmbian` dědí → beze změny (ARM build netřeba).
  Detaily viz [decisions.md](decisions.md) (2026-08-04). **Ověřeno x64:** Common + HALWindows build zeleno,
  testy 318 / 4 skip / 0 fail (nativní interop testy s `Point2D[]` prošly).

- **Doménová dokumentace OsmNav — hotová.** Přidán [osm-nav.md](osm-nav.md) (mapa kódu + stav integrace +
  shrnutí `Colideru`, který PDF nepokrývá) a odkaz z [CLAUDE.md](../CLAUDE.md) rozcestníku. Dokument
  nedupluje autoritativní [OsmNav-popis.pdf](OsmNav-popis.pdf) (návrh routing/navigation strany) — odkazuje
  na něj a doplňuje pohled z kódu (klikací odkazy na typy, konvence, otevřené úkoly).
  - **Další krok:** začlenění do řídicí smyčky (`ControlLoop`): zdroj polohy → `Navigator` → regulátor
    ([path-following.md](path-following.md)) + `Colider` jako brzda; zdroj `.osm` dat a `Obstacle` seznamu.
  - **Odkazy:** `Src/ARBot.Common/Maps/OsmNav/`, `Src/ARBot.Common.Tests/OsmNav.Tests/`, `doc/osm-nav.md`.

- **Sjednocení geo: OsmNav `GeoPoint`/`GeoMath` → `LLA` — provedeno.** Odstraněn vlastní geotyp OsmNav
  (stupně, value struct) ve prospěch systémového `LLA` (radiány), který produkuje lokalizace (GPS/EKF) a
  používají mapy/`ARBotState` — čistý šev pro pozdější napojení na řídicí smyčku. Haversine → `GreatCircle.Distance`
  (numericky identické), projekce na úsek → **double** equirectangular (`GeoReference.ToLocal` vrací float
  `Point2D` → shazovalo oracle testy, proto vlastní double; finálně jako `LLA.ProjectOntoSegment`).
  Přidán `LLA.FromDegrees`. Dotčeno 6 zdrojů + testy. Detaily viz [decisions.md](decisions.md) (2026-08-04).
  **Ověřeno x64:** OsmNav 76/76, celá sada 321 / 4 skip / 0 fail; HALWindows build zeleno.

- **`ProjectOntoSegment` přesunut do `LLA` + názvosloví geometrie sjednoceno.** Na přání „věci na jednom
  místě" projekce přesunuta z `GeoSegment` (smazán) do `LLA` (instanční, vedle `Distance`). Při té
  příležitosti opraven matoucí název `Intersect` = *projekce* (ne průsečík): `MapWay.Intersect` a
  `NavigationBase.Intersect` → `ProjectOntoLine`; `Intersection` (Line2D/LineSegment2D = skutečný průsečík)
  a `Graph.Intersect` (jiná doména) beze změny. Konvence: `ProjectOntoLine`/`ProjectOntoSegment` vs
  `Intersection`. Detaily [decisions.md](decisions.md) (2026-08-04). **Ověřeno x64:** 321 / 4 skip / 0 fail, `ARBot` build zeleno.

- **Doplněn skalární operátor `*` do `ARBot.Common.Point2D`** (float i double, komutativně — parity
  s existujícím `/`; byl i v původním OsmNav `Point2D`). `MotionArc` **záměrně zůstává** na `double`
  mezivýpočtech (jedno zaokrouhlení na float až při uložení pozice → přesnější u `d − Radius`), nový
  operátor přes něj tedy nevede; je k dispozici pro obecné použití. Testy v `Common/Point2D.cs` /
  `Tests/Point2DTest.cs`. **Ověřeno x64:** 321 / 4 skip / 0 fail.

## 2026-08-02

- **Nový regulátor sledování dráhy (Fáze 1–5 z 6).** Návrh přediskutován do detailu, pak realizace.
  Cíl: vést robota **dráhou z waypointů**, projet každý uzel v rámci `ε` (`MaxPositionError`) **max.
  rychlostí** (bez zastavování v uzlech). Architektura: plán (geometrie rohů + brzdná obálka) + exekuce
  (feedforward + přeplánování z `IModelState`), **žádná proporcionální steering smyčka** (ta v tomto
  setupu kmitá).
  - **Hotovo (build + 237 testů zeleno pod x64):**
    - Fáze 1 — `IRegulator.Control` narovnán na jeden waypoint (pryč `MaxWayPoints`/pole), přesná
      dokumentace dnešního chování. Staré regulátory beze změny.
    - Fáze 2 — `IMotionProfile` + `TrapezoidMotionProfile` (matematika z `Regulator`), 5 **paritních** testů.
    - Fáze 3 — `IPathPlanner.Plan` → `PathResult`: rohy kruhovým obloukem `R=ε·cos(θ/2)/(1−cos(θ/2))`
      (osekání na ½ úseku), vrcholové stropy, **zpětná brzdná obálka** (dopředný průchod se nepočítá).
      9 testů vč. příkladu 2 m + 10 cm.
    - Fáze 4 — `PathResult.Control`: lokalizace + lookahead `L_d=τ_look·v` + zásah přes profil. 4 **simulační**
      testy (přímka, 90° roh, start natočený pryč, S-dráha) — průjezd v ε, dojezd/stop, nekmitá.
    - Fáze 5 — `ControlLoop.Path` jako settable property (atomická výměna vyšší smyčkou), watchdog
      (`Profile.PathControlTimeOut` → dobrzdění po poslední trase), `null` = stání. `ARBotRuntime` + testy
      přepnuty; +2 testy (stání, watchdog).
  - **Rozhodnutí:** feedforward místo pure-pursuit, oblouk místo klotoidy, jen zpětná obálka, `τ_look≈3·Ts`,
    property-based path swap — viz [decisions.md](decisions.md) (2026-08-02).
  - **Další krok:** Fáze 6 (tento zápis + decisions + odkaz z CLAUDE.md — hotovo). **Otevřené / čeká na HW:**
    ověření dynamiky motorů, sweep `τ_look ∈ {0,2;0,3;0,5 s}` na record/replay + selftestu, a **vyšší smyčka
    (plánovač trasy z mapy/OSM)**, která bude `ControlLoop.Path` reálně plnit — zatím robot stojí.
  - **Odkazy:** [path-following.md](path-following.md), `Src/ARBot.Common/Regulators/*`,
    `Src/ARBot.Common/Runtime/ControlLoop.cs`, `Src/ARBot.Common/Configuration/Profile.cs`.

- **Sjednocení regulátorů (navazuje).** `IRegulator` splynul s `IPathController` (jedno rozhraní
  `Control(IModelState)+IsFinished`, cíl drží regulátor uvnitř). `PointRegulator` (bodový, přes
  `IMotionProfile`) **nahradil** `Regulator` i `SimplRegulator` — ty **smazány** po důkazu parity;
  vznikl `SqrtMotionProfile` (odmocninový zákon konzistentně). `ControlLoop.Path` → `ControlLoop.Regulator`.
  Nižší smyčka teď transparentně reguluje na bod (`PointRegulator`) i na dráhu (`PathResult`). Build + 242
  testů zeleno (parita překlopena na golden/closed-form). Viz [decisions.md](decisions.md) (2026-08-02, sjednocení).

## 2026-08-01

- **Robot-centrický pohled: konec překrývajících se buněk.** Buňky polárního gridu se v
  [`RobotCentricControl`](../Src/ARBot/Views/Controls/RobotCentricControl.cs) kreslily jako **čtverec
  u těžiště** se stranou = radiální tloušťka prstence → u robota se překrývaly (šířka čtverce ≥ 5 cm
  je u malých vzdáleností mnohem víc než azimutová rozteč sousedních buněk) a přes vnitřní hranici
  do předchozího prstence (těžiště je posunuté k bližší hraně). **Datový překryv to nebyl** — grid je
  čistá partice. **Hotovo:** buňka se teď kreslí jako svůj skutečný půdorys = **mezikruhová výseč**
  (radiální pásmo z `RadialEdges` × azimutový slot), výseče se díky sdíleným hranicím dokonale skládají.
  Azimutové úhly grid neukládá → renderer je **rekonstruuje z ložisek buněk** (bez změny datového modelu
  / serializace, funguje i ve View/replay); fallback na čtverce při málo datech. Ověřeno buildem (x64,
  clean compile); vizuální kontrola na živém běhu čeká (app v době úpravy běžela). Detail v
  [traversability-grid.md](traversability-grid.md#vizualizace-robot-centrický-pohled). Rozhodnutí
  renderer-only rekonstrukce vs. ukládat `AzimuthEdges` do gridu — zvolena rekonstrukce (menší zásah).
- **Analýza + rozhodnutí (bez kódu):** root-cause GC pauz (200–455 ms, ~13 % snímků) — porovnáním se
  starým **ARBot2** (WPF/.NET 4.8) zjištěno, že nejde o framework ani recyklaci bufferů (starý app taky
  `new`oval per snímek), ale o **architekturu**: starý byl pull + synchronní + jeden živý frame + málo
  vláken (nízký churn), nový je push async fan-out + frame v mnoha frontách + hodně vláken (vysoký
  dlouho žijící LOH churn).
- **Rozhodnutí (návrh):** přejít na **synchronní vlákno-per-kamera** vizuální cestu — `ICameraFrameProcessor`
  volaný v kameře, grid v `CameraFrame`, kamery pullované `ControlLoop`em, **poolované buffery + kopie
  s release** (klíč: GC tlak ≠ memcpy — zisk je v recyklaci, ne ve vyhýbání se kopiím; robot vždy
  nahrává + UI = dva async odběratelé, každý má vlastní pool kopií). → [decisions.md 2026-08-01](decisions.md).
- **Další krok:** implementace inkrementálně dle sekvence v rozhodnutí (1: `ICameraFrameProcessor` + grid
  v `CameraFrame`; 2: konzumenti na `CameraFrame.Grid`; 3: pull přes `ControlLoop`; 4: pooling + kopie).
- **Kroky 1–2 hotové** (čistý agent) — `ICameraFrameProcessor`/`CameraFrameProcessor`, grid v `CameraFrame`
  (v2), konzumenti přepnutí. Změřeno na HW: **`wait` avg 37→13 ms** (mizí fronta), `compute` teď měří
  BackProject+grid dohromady (~51 ms p50), **GC špičky trvají** (max ~494 ms) — cíl kroku 4 (pooling).
  Otevřeno: udělat **BackProject volitelný**, pokud je jen pro viz (~25 ms/snímek). Detaily v
  [plan-camera-vision-refactor.md](plan-camera-vision-refactor.md).
- **Hotovo (krok 1+2 dle [plan-camera-vision-refactor.md](plan-camera-vision-refactor.md)):** grid je nyní
  součástí `CameraFrame` (`PolarTraversabilityGrid`, bez dědičnosti `Message`); `CameraFrame` FormatVersion
  **1→2** (grid serializován uvnitř rámce, `FromData` větví v1=bez gridu / v2=s gridem — staré `.rec` čitelné).
  Nový `ICameraFrameProcessor`/`CameraFrameProcessor` počítá **synchronně na vlákně kamery** probability
  (`ImageProbability`) i polární grid — jádro `BuildGrid` přeneseno 1:1 z `DepthTraversabilityProcessor`
  (včetně nativní SIMD cesty). `D435Camera` (obě platformy) dostala `FrameProcessor` a volá ho v
  `GetMeasurement`. `WireRun`: staré async stupně `BackProjectProcessor` + `DepthTraversabilityProcessor`
  **vyřazeny z grafu**, procesor nastaven kamerám; konzumenti (`RobotCentricDocument`/`Control`,
  `ImageDocument`) čtou `frame.Grid`. `PolarTraversabilityGridMsg` + `DepthTraversabilityProcessor`
  **smazány** (logika ověřena přenesenými testy `CameraFrameProcessorTest` vč. `NativeTransform_MatchesManaged`),
  odebrán z `MessageCatalog`. `BackProjectProcessor` **ponechán** (používá `ARBot.Record`). Diagnostický CSV
  přesunut do procesoru, per-kamera (`traversability-timing-<kamera>.csv`).
- **Ověřeno:** build x64 (app + oba testovací projekty) i OrangePI (HALArmbian) zelený; testy **222** zelených
  (Common 210/4 skip, HAL 12/1 skip). **Neověřeno na HW** (agent nemá kameru) — vizuální shoda gridu/overlaye
  v UI a latence v `logs/*.csv` je **HW brána** dle plánu (kroky 3–4 = pull + pooling ještě nezačaty).
- **Rozhodnutí (od člověka):** **BackProject (probability) je vstup pro řízení robota** → počítá se vždy,
  nedělá se z něj volitelný/on-demand výpočet (uzavírá otevřenou otázku „jen viz vs. řízení"). →
  [decisions.md 2026-08-01](decisions.md).
- **Krok 3 hotový** (dle [plan-camera-vision-refactor.md](plan-camera-vision-refactor.md)): kamery **vyňaty**
  z grafu (`SensorMessageSource`); `ControlLoop` je na tiku **pulluje** přes nové rozhraní `ICameraPullSource`
  (Common, drží směr závislostí — implementaci `HwCameraPullSource` naplní `ARBotRuntime` čtením
  `ARBotHW.Current` za běhu) a **celý `CameraFrame`** (raw + grid) forwardne na `Stream` pro záznam/UI.
  Pull vrací null, když není nový snímek. Nový test `ControlLoopTests.OnTick_PullsCameras_AndForwardsFrameToOutput`.
- **Krok 4 hotový** (kontrakt potvrzen člověkem — varianta „per-consumer pool + release"): `CaptureFramePool`
  (triple-buffer v obou `D435Camera` — recyklované RGB/Depth buffery místo `new` per grab; `CameraFrameProcessor`
  recykluje probability i resize buffer, prob je tak per-slot triple-bufferovaná). Každý async odběratel
  (`RecordingTarget`, `ImageDocument`) má **vlastní `CameraFramePool`**: v `Post()` synchronně memcpy do
  poolované kopie (grid předán referencí — je per-snímek immutable), po zpracování `Release`; vyschnutí poolu =
  best-effort drop. `RobotCentricDocument` kopii nedělá (čte jen grid). Unit testy `CameraFramePoolTest`.
- **Ověřeno:** build **x64 i OrangePI** (app) zelený; testy **217** zelených (Common + 6 nových pool/pull testů).
  **HW ověření pod zátěží stále čeká** (agent nemá kameru) — **klíčová brána kroku 4**: `logs/traversability-
  timing-*.csv` bez periodických 200–455 ms špiček (churn ~0) a integrita záznamu ve View (obraz i grid bez
  tearingu). Dokud neproběhne, je krok 4 „hotový v kódu", ne „ověřený".
- **Root-cause 200 ms záseků NALEZEN na HW** (uživatel pustil sw, špičky v `compute_ms` přetrvaly: max 345 ms,
  ~11 % snímků >100 ms; `wait_ms` malý ~13 ms → pull funguje). Pooling kamerových bufferů (krok 4) nepomohl,
  protože **churn byl jinde**: **`MessageWriter.Write` serializoval KAŽDOU zprávu přes novou `MemoryStream` +
  `ms.ToArray()`** — u `CameraFrame` (~1,8 MB nekomprimované) to bylo několik **LOH** alokací na snímek
  (~90 MB/s při 16 fps) na vlákně recorderu → periodická blokující gen2 GC pauzující i vlákno kamery uprostřed
  `Process`. **Fix:** `MessageWriter` serializuje do **jedné znovupoužité `MemoryStream`** a zapisuje přímo
  z `GetBuffer()` (0 alokací/zprávu; wire formát beze změny — 29 record/replay testů zelených). Navíc
  doplněno **poolování transientů v `BuildGrid`** (`acc` ~79 KB, `dev`, `List` bodů roviny) — sekundární
  churn na vlákně kamery. **Ponaučení:** pooling image bufferů je zbytečný, dokud serializace re-alokuje
  celý snímek; **serializace byla dominantní zdroj (40×).** → [decisions.md 2026-08-01](decisions.md).
- **Ověřeno po fixu:** build x64 i OrangePI zelený, testy **217** zelené. **Znovu ověřit na HW pod zátěží**
  (`logs/*.csv`): očekáváme zmizení periodických >100 ms špiček v `compute_ms`.
- **DEFINITIVNÍ DIAGNÓZA na HW (GC instrumentace).** Do diagnostického CSV doplněny sloupce
  `cam_alloc_kb` (alokace vlákna kamery v `Process`), `proc_alloc_kb` (všechna vlákna) a `gen2`
  (proběhla-li gen2 GC). Čistý běh (1665 snímků, UART senzory vypnuté, robot-centric otevřené, bez
  záznamu, bez interakce): **`compute_avg` 40,5 ms, gen2 = 0 na VŠECH snímcích, jen 0,24 % >100 ms
  (vše warmup seq 0).** `cam_alloc_kb` po warmupu **58 KB/snímek** (jen `grid.Cells`, gen0) — pooling
  probability potvrzen (358→58 KB od seq 3). **Ustálená cesta kamera→procesor je čistá.**
- **Root-cause záseků = dva tranzientní přispěvatelé, ne ustálený churn:** (1) **odpojené UART senzory**
  (IMU/GPS/motor) házely výjimky v těsné smyčce — `Debug.WriteLine(ex.ToString())` alokoval stack-trace
  string na jejich vláknech → periodický gen2 (uživatel potvrdil: vypnutí zkrátilo záseky, `wait` 14→1,2 ms);
  (2) vyšší alokační tlak před poolingem (acc 79 KB + prob 300 KB/snímek) tlačil gen2 — teď poolnuto.
- **Zpevnění (produkce):** `SensorBase` error smyčka — exponenciální backoff (mrtvý senzor polluje ~1×/s
  místo 50×/s) + throttlované logování `ex.Message` (ne `ex.ToString()`) → odpojený/spadlý senzor za běhu
  už nealokuje ani nežere CPU. `RobotCentricControl` cachuje štětce (bylo až 1650 `new SolidColorBrush`/
  render) + pera. Build+testy zelené.
- **Stav:** ustálený churn cíleně vyřešen (gen2=0). Zbývá 58 KB/snímek (`grid.Cells`, gen0, žádná gen2) —
  ponecháno; poolování gridu by vyžadovalo kopii u konzumentů za marginální zisk.
- **Self-test harness** (návrh uživatele) — bezobslužné, reprodukovatelné měření výkonu: parametr
  `selftest=true` → aplikace sama otevře zadaná okna, pustí Run, po `st_seconds` zastaví, zapíše souhrn
  z CSV do `logs/selftest-result.txt` a ukončí se. Parametrizovatelné varianty (`st_record`, `st_images`,
  `st_robot`, `no_uart`) → A/B měření bez ruční obsluhy. Kód: `Src/ARBot/Diagnostics/SelfTest.cs`,
  `MainWindowViewModel.SelfTest.cs`; přepínač `no_uart` v `ARBotHW`. Návod + doporučené varianty:
  [selftest.md](selftest.md). Build x64 i OrangePI zelený.
- **Diagnostiku lze vypnout** parametrem `diag=false` (soutěž) — vypne CSV i GC měření na vlákně kamery
  (`ARBotRuntime` nepředá cestu CSV; `CameraFrameProcessor` pak neměří `DateTime.Now`/GC).
- **Změřeno agentem (self-test, 5 variant à 20 s, `no_uart` kde uvedeno):** `compute avg` 19–23 ms,
  **>100 ms = 0 % ve VŠECH variantách**, max ≤ 48 ms — periodické 200–1098 ms záseky **pryč**. `gen2`
  během Process: baseline/record/uart = **1** (⇒ fix `MessageWriter` i zpevnění `SensorBase` potvrzeny),
  **images = 12, full = 52** — jediný zbývající churn je `WriteableBitmap` per snímek v `ImageDocument`
  (zvýší gen2 při otevřeném okně Images, ale zatím **bez** >100 ms špičky). Další optimalizace (nepovinná):
  recyklace `WriteableBitmap` (TODO ve `Views/README.md`).
- **Ověřeno počítadly (ne jen analýza):** doplněna diag počítadla UI (`ImageDocument.DiagFramesIngested/
  DiagBitmapsCreated`, `RobotCentricControl.DiagRenders`) do souhrnu self-testu. Potvrzeno: v `images`
  variantě `ImageDocument` reálně tvořil ~397 `WriteableBitmap`/15 s → to je zdroj gen2. Zároveň odhaleno,
  že churnoval **i jako neviditelný tab na pozadí** (VM `Ingest` neběží přes Avalonia `Control.Render`,
  takže není frameworkem gatován viditelností).
- **Self-test umí screenshot + video** (návrh uživatele) — pro ilustrace do deníčku. `st_shot=true`
  vyrenderuje hlavní okno do PNG (`ScreenCapture` přes Avalonia `RenderTargetBitmap`); `st_video=true`
  nahraje krátké video. **Video pipeline:** je-li k dispozici **ffmpeg** (auto-detekce PATH → Shotcut →
  winget → override), vytvoří se **komprimovaný GIF** (palettegen, ~117 KB) nebo **mp4**
  (`st_video_format=mp4`, ~34 KB) — obojí ověřeno vytažením snímku zpět. Bez ffmpeg fallback na
  **vestavěný `GifWriter`** (nekomprimovaný LZW s periodickým Clear kódem — korektní, jen velký;
  ověřeno přes GDI+). Ukázka (robot-centrický grid s živými daty z levé kamery):

  ![Robot-centrický grid sjízdnosti (self-test screenshot)](media/robot-centric-grid.png)

- **#1 hotové — gate renderu na viditelnost tabu.** `DocumentBase.IsActive` (nastavuje `DockFactory`
  z `ActiveDockableChanged` = aktivní tab `DocumentDock`); `ImageDocument` si **nejnovější vždy pamatuje**
  (`pending`, poolovaná kopie, 0 GC), ale **renderuje jen když je aktivní**; při zviditelnění
  (`OnActiveChanged`) hned vyrenderuje zapamatovaný snímek. **Změřeno:** Images na pozadí = **0 bitmap,
  gen2=1** (dřív 397/23); Images aktivní = renderuje (387 bitmap) živě i on-show. `RobotCentric` gate
  nepotřebuje (jeho render běží přes `Control.Render`, Avalonia ho gatuje sama). Self-test má nový přepínač
  `st_images_active`. Build x64 i OrangePI + 217 testů zelené.

## 2026-07-30

- **Hotovo:** polární grid sjízdnosti **zapojen do runtime pipeline** — v **Run** ho počítá graf
  (`DepthTraversabilityProcessor`; projekce se sestavuje **líně z připojené kamery** +
  `Profile.Left/RightCameraTransform`), ve **View** se grid jen **přehrává** ze záznamu (nepřepočítává).
  Build + testy zelené (x64, 206/4 skip).
- **Hotovo:** robot-centrická **vizualizace** — dokument přejmenován z `Traversability*` na obecný
  `RobotCentricDocument`/`RobotCentricControl` (plátno pro budoucí robot-centrické vrstvy — RGB
  sjízdnost, okraje vozovky); tvar robotu vytažen do sdíleného `RobotGlyph` (parametr orientace →
  použitelný i pro world view). Ptačí pohled: robot dole, vpřed nahoru, buňky dle třídy + důvěra.
- **Hotovo:** **overlay gridu přes depth** v `ImageDocument` jako vrstva `"<kamera>/Traversability"`
  (rasterizace z `PolarTraversabilityGridMsg` do velikosti depth, per-pixel alfa) — bez samostatného
  obrázku tříd v záznamu, zarovnání přes `ColumnsPerCell` × `RadialEdge.Row`.
- **Hotovo:** `RadialEdges` rozšířeny z `float` na `RadialEdge {Range, Row}` (řádek depth obrazu, kde
  se hranice láme) → umožní kreslit overlay bez zpětné projekce. Drobná optimalizace: `RadialBin`
  půlením intervalu místo lineárně (volá se na každý pixel).
- **Ověřeno na živé kameře** (kamera připojená): overlay i robot-centrický pohled už zobrazují data;
  prahy klasifikace, šumový model a přesnost zarovnání řádků se teprve doladí.
- **Ladění dle zpětné vazby z HW:** oprava orientace robotu v `RobotGlyph` (WPF Y↓ → math Y↑, byl
  vzhůru nohama); vizualizace ukazují **stáří zprávy** (Δ = teď − `TimeStamp`) pro diagnostiku latence;
  vstup `DepthTraversabilityProcessor` přepnut na **`DropOldest`/kap. 2** (neomezená fronta rostla a
  grid se zpožďoval za realtime — best-effort viz stupeň má počítat vždy nejnovější snímek).
- **Ladění #2:** robot je dozadu delší než dopředu (počátek = osa otáčení) → `RobotGlyph` publikuje
  `Forward/Rear/SideExtentMeters`, `RobotCentricControl` nechá dole místo na zadní dosah (nebyl vidět
  celý). Přidána diagnostika latence: `PolarTraversabilityGridMsg.ComputeMs` (NEserializovaná doba
  `BuildGrid`) zobrazená vedle Δ → k odlišení vlastního výpočtu od čekání ve frontě / GC pauz.
  Bimodální Δ (30↔500 ms) ukazuje na **GC pauzy** z alokací per-snímek, ne na TPL (stupně běží na
  dedikovaných `LongRunning` vláknech, ne na threadpoolu) — potvrdit `ComputeMs` a pak řešit alokace.
  Čísla na obrazovce skáčou a nejdou spárovat → `DepthTraversabilityProcessor` navíc píše **CSV log**
  `logs/traversability-timing.csv` (sloupce `seq;capture;camera;wait_ms;compute_ms;cells`; `wait` =
  pořízení→start výpočtu, tj. fronta/hopy/GC) — `logs/` je už v `.gitignore`.
- **Diagnóza z CSV (448 vzorků, 1 kamera):** `compute` podlaha ~16–50 ms (75 % < 50 ms), ale ~8 %
  snímků špička 200–455 ms s NÍZKÝM `wait` → pauza padá dovnitř výpočtu; špičky periodické ~každých 5 s
  = **Gen2/LOH GC** z per-snímek alokací (image buffery kamer ~1,5 MB/snímek → LOH). Není to TPL.
- **Experiment Server GC — ZAMÍTNUT:** zkusil jsem `ServerGarbageCollection=true` (x64). Data z CSV to
  **zhoršila** (compute avg 50→66 ms, >100 ms z 8 % na 20 %, bimodální rozdělení se rozmazalo do
  spojitého ocasu 0–500 ms) — background GC vlákna při mnoha stupních pipeline přesytila CPU, výpočetní
  vlákno je častěji odscheduleno (wall-clock compute roste). Vráceno na **Workstation + Concurrent**
  (default). Trvalé řešení špiček je **snížit alokace** (pooling image bufferů v driveru kamery), ne
  měnit GC režim; pro headroom na 2 kamery navíc nativní depth→pointcloud (`DepthTransform2Impl`).
- **Krok A — nativní depth→pointcloud (hotovo):** `PolarGridConfig.UseNativeTransform` = `DepthTransform2Impl`
  (SIMD) se **znovupoužitým** `Point4D[]` bufferem místo managed per-pixel transformu (žádná alokace/snímek).
  Z asm ověřeno: **mm→m interně** + výstup v **opačném pořadí** (`cloud[len-1-p]`) — ošetřeno indexem.
  **Ekvivalence managed↔native** ověřena testem (`BuildGrid_NativeTransform_MatchesManaged`); v runtime
  zapnuto, managed cesta ponechána jako fallback. Zbývá: pooling bufferů kamer (krok B) na GC špičky.
- **Dopad A (změřeno z CSV):** CPU cena výpočtu klesla ~3× — `compute_ms` **min 16→5 ms**, mode <30 ms,
  205 snímků <10 ms (managed nikdy pod 16). Ale **wall-clock avg/ocas beze změny** (~52 ms avg, ~13 %
  >100 ms, max 483) — dominuje **GC** (špičky mají vysoký `compute`, NÍZKÝ `wait` → pauza padá dovnitř
  výpočtu). A tedy dal headroom (2 kamery), latenční ocas spraví až krok B (alokace bufferů kamer).
- **Rozhodnutí:** View = jen přehrávání gridu (přepočet ze záznamu odložen — živé intrinsics se
  nezaznamenávají), Run = živé intrinsics. → [decisions.md 2026-07-29](decisions.md) (doplněno 2026-07-30).
- **Zavedení DevLogu** — tenhle deníček + pravidla + odkaz z CLAUDE.md.
- **Odkazy:** `Src/ARBot/Robot/ARBotRuntime.cs`, `Src/ARBot/ViewModels/{RobotCentricDocument,ImageDocument}.cs`,
  `Src/ARBot/Views/Controls/{RobotCentricControl,RobotGlyph}.cs`, `Src/ARBot/Views/RobotCentricDocumentView.axaml*`,
  `Src/ARBot.Common/Vision/{PolarTraversabilityGridMsg,PolarGridConfig,DepthTraversabilityProcessor}.cs`,
  [doc/traversability-grid.md](traversability-grid.md).

- **Hotovo (zapojení prezentace senzorů):** dokumenty GPS/motory/kamera zapojeny do panelu Sensors
  přes `CreateSensorDocument` (`MainWindowViewModel`), aktualizován
  [Views/README.md](../Src/ARBot/Views/README.md). (Jediné dnešní kusy dané senzorové práce —
  `MainWindowViewModel`+`README` mají mtime 07-30; zbytek vznikl dřív, viz níže.)
- **Oprava datace DevLogu:** senzorová/HAL práce byla nejdřív omylem zapsaná celá pod 07-30;
  **zpětně rozdělena k reálným datům podle časů změn souborů** — 07-12/13 (Armbian porty + prezentace
  senzorů, commit `16490f9`), 07-21 (D435 hot-plug), 07-24 (senzory v `ARBotHW`), 07-25 (dokumenty).
- **Ověření (celé senzorové práce):** buildy x64 i OrangePI zelené; na HW zbývá ověřit hot-plug,
  načtení net40 `VectorNav.dll` na ARM64, podporu T265 v nativní librealsense 2.53 (T265 v 2.50+
  odebrán — riziko), rovnoměrnost GPS a `System.IO.Ports` na Armbianu.

## 2026-07-29 _(zpětně z gitu)_

- **Hotovo:** návrh a implementace **polárního gridu sjízdnosti** z hloubkové kamery
  (`DepthTraversabilityProcessor`: depth → point cloud → polární grid → `PolarTraversabilityGridMsg`),
  robot-centrický a per-kamera; geometrie + klasifikace ověřeny syntetickým testem.
- **Rozhodnutí:** klíčová návrhová rozhodnutí (robot-centrický, per-kamera, azimut = konstantní
  počet sloupců, radiální Δr, confidence + edge range). → [decisions.md 2026-07-29](decisions.md).
- **Odkazy:** `Src/ARBot.Common/Vision/{DepthTraversabilityProcessor,PolarTraversabilityGridMsg,PolarGridConfig}.cs`,
  `Src/ARBot.Common.Tests/Vision/`, [doc/traversability-grid.md](traversability-grid.md).

## 2026-07-28 _(odhad — práce v pracovním stromu, bez vlastního commitu; HEAD na `4c69ea8`)_

- **Hotovo (record/replay runtime dotažen do Run+View):** `ARBotRuntime` (jeden veřejný `Stream`,
  režimy Run/View, `Start/Stop`), `RoleRouter`+`RelaySource` (router přes `IPrimaryMessage`), přesun
  `IMotorControl` → `ARBot.Common.Devices` + `DummyMotors`, **thread-safe `AsyncFusionEngine`**
  (fúze i řízení běží paralelně, žádná umělá serializace), `RobotState : IModelState`,
  **best-effort záznam** (per-typ drop v `Post`, `T_out`/`Name` v `MessageIndex`), `IScheduler`+
  `ControlLoop` (řízení jako periodický uzel; fúze přestala tikat — `PumpTicks` odstraněn),
  `FileMessageSource.SeekTo` (index-aware) + migrace `ImageDocument` na odběr `Stream`u.
  Build x64 + testy zelené. Detail v [doc/record-replay.md](record-replay.md).
- **Rozhodnutí:** řízení běží **nezávisle na měřeních** (periodická smyčka nad schedulerem vzorkuje
  odhad EKF přes `GetStateAt(t_k)`, funguje i při výpadku měření); fúze jen agreguje/predikuje.
- **Hotovo (dokumentace):** [doc/record-replay.md](record-replay.md) rozšířen o **„Implementační
  kontrakt"** (skeletony API, rozhodnutí, gotchas, pořadí kroků, výchozí volby); rozsah **Run+View**,
  **Simulate odložen** s hookem `T_in`+`T_out` v záznamu. Návrh prověřen opakovaným review z čistého kontextu.
- **Oprava repa:** `.gitignore` omylem ignoroval **zdrojový** `Src/ARBot.Common/Logs/` (VS pravidlo
  `[Ll]ogs/`) → celý message model (`Message`, `Blob`, `RobotStateMsg`, …) nebyl trackovaný; přidána
  negace `!Src/ARBot.Common/Logs/` a soubory přidány do gitu (build z čistého klonu teď projde).
- **Hotovo (record/replay UI dotažení):** `ImageDocument` — **oddělený overlay pro levou a pravou
  kameru** (`LeftOverlay*`/`RightOverlay*`, vlastní výběr vrstvy i info; průhlednost sdílená).
- **Hotovo:** **ReplayNavTool** — během Play se aktualizuje slider i textová pozice (poll `Cursor`
  `DispatcherTimer`em + napojen `Completed`); přidán **virtualizovaný grid** záznamů z indexu
  (Seq / typ / jméno / čas), klik na řádek = seek, výběr synchronní se sliderem (`ScrollIntoView`
  sleduje přehrávání). `IndexEntry` pole → **auto-properties** (binding přímo do gridu bez VM řádků).
- **Hotovo:** stavově podmíněné příkazy **Run/View/Stop** (Run/View jen v klidu, Stop jen za běhu).
- **Rozhodnutí:** `CameraFrame` se zaznamenává **bez komprese** (`None`) — šetří CPU; ~1,8 GB/min
  (2× D435 @10 Hz) se na NVMe vejde na hodiny (dost pro testy i soutěžní jízdu). Komprese zůstává
  připravená (`ImageMsg.Compression` Jpeg/Png/Deflate) k zapnutí, když bude potřeba šetřit místo.
- **Ověřeno:** build x64 0 chyb; testy Common 201 / HAL 12 zelené (živě v aplikaci zatím neověřeno).
- **Odkazy:** `Src/ARBot/ViewModels/{ImageDocument,ReplayNavTool,MainWindowViewModel}.cs`,
  `Src/ARBot/Views/{ImageDocumentView,ReplayNavToolView}.axaml*`,
  `Src/ARBot.Common/Communication/MessageIndex.cs`, `Src/ARBot.Common/Devices/CameraFrame.cs`.

## 2026-07-27 _(zpětně z gitu)_

- **Hotovo:** record/replay — serializace `ImageMsg` + `CameraFrame`, responzivita UI
  (backpressure „latest-wins + Background flush"), stavové příkazy Run/View. Commit `4c69ea8`.
- **Rozhodnutí:** `Blob` → `ImageMsg`; verzování zpráv (`Message.Verze`); Run rozdělen na
  „Run without log / Run and log". → [decisions.md 2026-07-25](decisions.md).
- **Odkazy:** [doc/record-replay.md](record-replay.md).

## 2026-07-25 _(zpětně, dle časů změn souborů)_

- **Hotovo:** dokumenty **prezentace senzorů** — `GpsDocument`, `MotorControlDocument`,
  `CameraDocument` (ViewModely, mirror `IMUDocument`). Kamerový dokument s přepínačem **RGB/hloubka**
  (Gray16 → grayscale). Obnova **událostí `MeasurementArived`** (ne pollováním `DispatcherTimer`em)
  → rovnoměrné zobrazení, jak data chodí z driveru. (Views náčrtem už ~07-11/12, ViewModely zde.)
- **Odkazy:** `Src/ARBot/ViewModels/{GpsDocument,MotorControlDocument,CameraDocument}.cs`.

## 2026-07-24 _(zpětně z gitu)_

- **Hotovo:** vytvoření **řídicí smyčky** a **zárodku systému zpráv** (pipeline
  `MessageSource`/`Target`, role, taps) s podporou vizualizace. Commity `50b5660`, `b714d9a`.
- **Rozhodnutí:** řídicí smyčka + UART odolné vůči nedostupným portům. → [decisions.md 2026-07-25](decisions.md).
- **Odkazy:** [doc/record-replay.md](record-replay.md), [doc/architecture.md](architecture.md).
- **Hotovo (senzory v `ARBotHW`):** sjednocené wiring VN100/GPS/motorů (port přes parametr) + větev pro
  **OrangePI** (VN100 přes sdílený `Uart` — System.IO.Ports jede i na Linux/ARM, ne `UartNative`);
  kamerové vlastnosti přetypovány na rozhraní `ICamera`/`IIMU` (příprava překladu app pro ARM).
  → `Src/ARBot/Robot/ARBotHW.cs`.

## 2026-07-21 _(zpětně, dle časů změn souborů)_

- **Hotovo:** **D435 odolná proti hot-plugu** (obě platformy) — lazy (re)connect ve smyčce, detekce
  odpojení přes `Context.QueryDevices` + timeout `TryWaitForFrames`, `Teardown` pipeline zahodí a
  znovu vytvoří, `IsError` = `!connected`, bez busy-loopu (stejný vzor jako T265 z 07-12/13).
- **Odkazy:** `Src/ARBot.{HALWindows,HALArmbian}/Devices/Camera/D435Camera.cs`.

## 2026-07-13 _(zpětně z gitu)_

- **Hotovo:** dotažení portů na Armbianu a prezentace senzorů v UI. Commit `16490f9`.
- **Hotovo (VN100 na OrangePI):** `VectorNav.dll` je **MSIL/AnyCPU managed** (ne x64/Windows) →
  reference povolena i pro `OrangePI`, VN100 soubory se přestaly z ARM buildu vylučovat (`ARBot.HAL.csproj`).
- **Hotovo (T265 na Armbian):** `T265TrackingCamera` zduplikován do HALArmbian (jako D435, wrapper
  RealSense 2.53). ⚠ T265 byl v librealsense 2.50+ odebrán — reálnou podporu v 2.53 nutno ověřit na HW.
- **Hotovo (HAL kamery/senzory):** **T265 odolná proti hot-plugu** (lazy reconnect; odpojení se u T265
  projeví jen timeoutem, ne výjimkou → kontrola přítomnosti + zahození pipeline); **GPS „blokové" čtení**
  opraveno (`UBXMessage.Parse` četl payload částečně `Read(buf,0,len)` → desync; nově blokující
  `u.Read(len)`, plynulých ~10 Hz); rozhraní `IGPS`/`IMotorControl` dostaly `MeasurementArived`,
  `ICamera : ISensor`.
- **Odkazy:** `Src/ARBot.HAL/ARBot.HAL.csproj`, `Src/ARBot.{HALWindows,HALArmbian}/Devices/Camera/T265TrackingCamera.cs`,
  `Src/ARBot.HAL/Devices/GPS/uBlox/UBXMessage.cs`, `Src/ARBot.HAL/{IGPS,IMotorControl,ICamera}.cs`.

## 2026-07-11 _(zpětně z gitu)_

- **Hotovo:** restrukturalizace projektu. Commit `960f97c`.

## 2026-07-10

- **Hotovo (VN100 / IMU):** druhý driver `VN100IMUBinary` (binární výstup VN-100) — navíc čte
  **attitude uncertainty (YprU)** → `IMUState.OrientationUncertainty` (zdroj kovariance R pro
  orientaci ve fúzi). Vyjasněny **souřadnicové framy**: body **FLU**, world **ENU** + matematická
  orientace. Montáž VN100 (X vzad) + uložená **reference frame rotation `diag(-1,1,-1)`** → výstup
  robotem zarovnaný FRD/NED; driver převádí (yaw azimut→ENU math, gyro/accel/mag FRD→FLU). Decode
  ověřen syntetickým paketem, framy read-only diagnostikou (`VNRRG`, COM5@115200, reg 26 ve flash).
- **Hotovo (UI):** `IMUDocument` — kompas + umělý horizont kreslené z kvaternionu, ostatní číselně;
  vlastní controly `CompassControl`/`ArtificialHorizonControl` + sdílený `SensorStatusControl`
  (indikátor `ISensor`). Otevírání detailu **dvojklikem** v panelu Sensors (mapování senzor→dokument,
  rozšiřitelné).
- **Hotovo (refaktor UI):** `DocumentBase`/`ToolBase` s `ViewType` (`IViewProvider`); `ViewLocator`
  tvoří view podle typu → **inline DataTemplaty z `App.axaml` nahrazeny samostatnými `UserControl`y**
  ve `Views/` (design-time náhled přes `Design.DataContext`, `Design.IsDesignMode` guardy).
- **Hotovo (dokumentace):** `CLAUDE.md` rozcestník + doménové `doc/*.md` + `Views/README.md`.
- **Rozhodnutí:** IMU frame se řeší **na senzoru** (reference frame rotation), ne SW offsetem;
  `SensorAdapters` + řídicí smyčka patří do aplikace `ARBot` (potřebují Common i HAL).
- **Ověření:** build x64 + Fusion/HAL testy zelené; VN100 čtení ověřeno na HW (heading OK po factory
  resetu — dřívější „180° na severu" byla stará konfigurace senzoru, ne chyba kódu).
- **Odkazy:** commity `b36c698`, `76c8b89`, `6491ddd`; [doc/imu-and-frames.md](imu-and-frames.md),
  [Src/ARBot/Views/README.md](../Src/ARBot/Views/README.md).

## 2026-07-08

- **Hotovo:** do EKF přidán **NIS + gating** odlehlých měření; klíčový je **měkký režim (Soft)** —
  místo tvrdého zahození se odlehlému měření nafoukne `R` (`R'=R·NIS/práh`), takže se filtr z dlouhého
  výpadku (např. GPS) **vždy zotaví** (tvrdý `Reject` umí trvale zaseknout — „lockout"). Bezstavové →
  skládá se s replayem. Testy (lockout recovery) zelené. Commit `069071c`.
- **Odkazy:** `Src/ARBot.Common/Fusion/{Gating,Ekf}.cs`, [doc/ekf-fusion.md](ekf-fusion.md).

## 2026-07-07

- **Hotovo:** **EKF senzorická fúze** napsaná od nuly (`ARBot.Common/Fusion`) — generický `Ekf`
  (predikce/korekce, Joseph form, čisté `PredictStep`/`UpdateStep` pro replay) → `EKFModel`
  `[X,Y,θ,v,ω]` (near-constant-velocity, `Q(dt)` škáluje s časem; **v,ω jako stavy** → robustní vůči
  smyku), měřicí modely per senzor, `AsyncFusionEngine` (zpracování dle **času pořízení**, checkpointy
  + líný přepočet, out-of-sequence přes replay, okno ~1 s, `GetStateAt` do budoucna i rekonstrukce
  minulosti), `SlipDetector`, `GeoReference` (LLA→ENU). MathNet, čistě managed (ARM-safe). Testy zelené (x64).
- **Kontext:** legacy EKF nekompiloval (chybějící `Matrix`, vazby na WPF) — přepis hlavně kvůli
  **lepšímu asynchronnímu zpracování** senzorů s různými kmitočty a latencí (kamery) místo pevného 10 Hz taktu.
- **Rozhodnutí:** `v`/`ω` jsou stavy (ne vstup) kvůli smyku; adaptivní odhad R/Q z reziduí **odložen**
  (je stavový, konfliktní s bezstavovým replayem → zatím jen NIS gating).
- **Hotovo (souběžně — HAL reorg + UI diagnostika + Armbian NeoPixel; commit `ee60186`):** větší dávka
  napříč HAL a UI (zpětně dohledáno pickaxe — celé sezení skončilo v jednom commitu, navazující sezení
  soubory dál upravovala 07-10/11/13/27):
  - **HAL reorganizace:** kamery/joystick/NeoPixel přesunuty do `Devices/{Camera,Joystick,NeoPixel}`,
    **namespace sjednoceny s adresářovou strukturou** (RootNamespace `ARBot.HAL`; `RealSenseNativeResolver`
    → `ARBot.HAL`), opraveni konzumenti (`D435TestDocument`, `D435CameraTest`).
  - **Panel Debug output:** dokovací nástroj `DebugOutputTool` + `RelayTraceListener` napojený na
    `Trace.Listeners`; v `Program.cs` `.LogToTrace()` nahrazeno `FilteredTraceLogSink`, který přeposílá logy
    Avalonie do Trace, ale **filtruje oblast `Binding`** — jinak by panel zaplavily neškodné binding-warningy
    z Dock.Avalonia themy (bindí na volitelné, běžně null `DockCapabilityPolicy`/`OriginalOwner`). Diagnostika
    D435 na Armbianu: `DiagCam` (log do souboru) → `Debug.WriteLine` (jde teď i do panelu).
  - **Panel Sensors + menu Tools:** `SensorStatusTool` zobrazuje `ARBotHW.Current.Sensors` (jméno + `IsError`,
    barevný indikátor, periodický refresh); přidáno menu **Tools → Sensors overview** (`OpenSensors`).
  - **Dock UX:** robustní (znovu)otevírání panelu ve všech stavech (viditelný / pinnutý / skrytý / v plovoucím
    okně / zavřený) **bez duplikátů** — dokování vůči stabilnímu `DocumentDock` přes `SplitToDock`. Zprovozněna
    **plovoucí okna** (`DefaultHostWindowLocator = () => new HostWindow()` v `DockFactory.InitLayout`) — bez toho
    se vytažený nástroj „ztratil". Chování Docku (collapse rozpouští proporcionální dok, hide vs. remove, pinned
    kolekce) dohledáno dekompilací Dock `FactoryBase`.
  - **Armbian NeoPixel (WS2812):** doimplementován `ArmbianSpiNeoPixelDriver` — přes `/dev/spidev0.0`;
    `System.Device.Spi.SpiDevice` **vstupuje jako parametr** (vlastník = volající), `WriteData` pošle buffer
    sub-bitů jedním zápisem; balíček `System.Device.Gpio`. SPI na Pi viz
    [OrangePi5Ultra/POSTUP.md](../OrangePi5Ultra/POSTUP.md) (overlay `spi0-m2-cs0-spidev`, DIN→SPI0_MOSI).
  - **Komentáře:** doplněny do `NeoPixelProcessor` (animační smyčka LED — blinkry, KnightRider, Alert).
  - **Ověření:** buildy zelené (ARBot x64, HALArmbian OrangePI, HAL.Tests). Na HW/později zbývá: NeoPixel
    časování (`PulseConfig` vs. SPI clock) a reálný běh na Pi; v samotné appce je `IsX64` nedefinováno (blok
    v `ARBotHW.Init()` se nepřekládá) → panel Sensors je na vývojovém stroji bez HW prázdný / „CHYBA".
  - **Odkazy:** `Src/ARBot/ViewModels/{DebugOutputTool,RelayTraceListener,SensorStatusTool,DockFactory,MainWindowViewModel}.cs`,
    `Src/ARBot/FilteredTraceLogSink.cs`, `Src/ARBot/{Program.cs,App.axaml}`, `Src/ARBot/Views/MainWindow.axaml`,
    `Src/ARBot/Robot/NeoPixelProcessor.cs`, `Src/ARBot.HALArmbian/Devices/NeoPixel/ArmbianSpiNeoPixelDriver.cs`,
    `Src/ARBot.{HALWindows,HALArmbian}/Devices/{Camera,Joystick}/*` (namespace).
- **Odkazy:** `Src/ARBot.Common/Fusion/*`, `Src/ARBot.Common.Tests/Fusion/`, commity `fc3eb47` (EKF),
  `ee60186` (HAL+UI), [doc/ekf-fusion.md](ekf-fusion.md).

## 2026-07-05 _(doplněno zpětně)_

- **Hotovo:** **D435 kamera běží v ARBot aplikaci na reálném Orange Pi** — živý RGB stream, ověřeno
  na HW (`ed02517`). Funkční celý řetězec `OrangePI` → `HALArmbian` → wrapper 2.53 →
  `librealsense2.so` + `libNativeLib.so`.
- **Platforma `OrangePI`** (Armbian/ARM64) + přepínač `IsARM64` (stejný styl jako `IsX64`/`IsX86`)
  napříč `ARBot`, `ARBot.HAL`, `ARBot.HALArmbian`, `ARBot.Common`, `ThirdParty/Intel.RealSense`
  (v `ARBot.slnx` vč. vyloučení Windows-only projektů). Platforma **nemění managed výstup** (portable
  IL) — jen přepíná define + výběr HAL; app se na Pi nasazuje framework-dependent (`dotnet ARBot.dll`).
- **Platform-dedikovaný HAL:** `OrangePI` → `HALArmbian` (RealSense **2.53**), jinak `HALWindows`
  (**2.47**). *Proč dvě verze wrapperu:* managed `Intel.RealSense.dll` musí verzí odpovídat native
  `librealsense2.so` — dle `rs.h` je zaručeně ABI-kompatibilní jen rozdíl v *patch*; 2.47↔2.53 je
  *minor* (riziko „api version mismatch" / tichého driftu struktur `rs2_intrinsics`/`extrinsics`).
  ARM wrapper 2.53 proto zkompilován ze zdrojů `librealsense v2.53.1` do net10.0
  (`ThirdParty/Intel.RealSense`) — cmake C# bindings jsou Visual-Studio-only.
- **D435Camera** portována do `HALArmbian`; `RealSenseNativeResolver` mapuje P/Invoke jména na Linuxu
  (`realsense2`→`librealsense2.so`, `NativeLib.dll`→`libNativeLib.so`).
- **Ladění GUI:** D435 dokument nejdřív nezobrazoval obraz → `DllNotFoundException('NativeLib.dll')`
  při zpracování snímku (aplikaci chyběl resolver — měly ho jen testy) → resolver doplněn do
  `HALArmbian`. Přidán i overlay s číslem snímku pro rychlou vizuální diagnostiku.
- **Build fixy pro ARM:** `FTDISpi.handle` pod `#if IsX64`, `VectorNav`/`VN100IMU` jen mimo `OrangePI`
  (Windows-only HW s knihovnou mimo repo).
- **HW test:** nový `ARBot.HAL.Tests` — headless integrační test D435 (`[Category("Hardware")]`,
  graceful skip bez kamery).
- **Rozhodnutí:** platform-dedikovaný HAL + dvě verze RealSense wrapperu podle cílové platformy.
- **Odkazy:** `ed02517`, `Src/ARBot.HALArmbian/*`, `Src/ThirdParty/Intel.RealSense/`,
  `Src/ARBot/ARBot/{App.axaml,ViewModels/D435TestDocument.cs}`, `OrangePi5Ultra/POSTUP.md`,
  [doc/build-and-platforms.md](build-and-platforms.md).

## 2026-07-03 _(doplněno zpětně)_

- **Hotovo:** **NUnit testy pro `NativeComputeUnit`** (P/Invoke vrstva nad `NativeLib`) + oprava
  warningu CA1060 (P/Invoke deklarace přesunuty do vnořené `NativeMethods`) (`92449d7`).
- **Oprava nativní knihovny** (odhaleno testy):
  - **x64:** doplněn chybějící `EXPORT` u `TransformPoint4DImpl`, `Depth2XYZImpl`, `XYZ2PlaneImpl`,
    `ClearAggregateImpl` v `asm_win_x64.asm` — nebyly v exportech DLL (runtime `EntryPointNotFound`;
    latentní bug i v `D435CameraProjection`).
  - `CalcPlaneParams` v `native_funcs.cpp` — ochrana proti singularitě (`d==0`), shoda s managed
    `PlaneParams.Calc()`.
  - **ARM (`asm_linux_arm64.S`):** hlavně **špatná calling convention** — psáno x86-stylem místo
    AAPCS64 (float/double v jiných registrech, HFA `Point4D`, `float r` v `s0`) u `XYZ2PlaneImpl`
    a `AggregateObstaclesImpl`; + `×32` offset bug v `ClearAggregateImpl`/`ExtractObstaclesImpl`.
- **Ověřeno:** x64 Windows, ARM přes **Docker/QEMU** i **reálný Orange Pi** (32 passed, 4 skip).
- **Nález:** `NativeComputeUnit.Segment` cesta padá na x64 (`AccessViolation`), třída se v produkci
  nepoužívá a není `IDisposable` → Segment testy ponechány `[Ignore]`.
- **Odkazy:** `92449d7`, `Src/ARBot.Common.Tests/NativeComputeUnitTest.cs`, `Src/NativeFuncs/*`.

## 2026-07-02 _(doplněno zpětně)_

- **Hotovo (D435 Test v UI):** menu **Test → „D435 Test"** otevře **Dock dokument** napojený na
  `D435Camera(sn=null)` a zobrazuje **RGB stream** (`CameraFrame.ImageRGB` BGR32 → Avalonia
  `WriteableBitmap`, aktualizace na UI vlákně přes `Dispatcher.UIThread`). App `ARBot` nově referencuje
  `ARBot.HALWindows` a **zůstává `net10.0`** (cross-platform buildable — HALWindows je taky `net10.0`).
  `e094112`. Výchozí bod pro následné portování kamery na ARM (viz 07-05).
- **Hotovo (nasazení nativní knihovny):** `NativeLib.dll` (z `NativeFuncs/bin`) se **kopíruje do
  outputu** (transitivně do app/HALWindows/testů) — jinak P/Invoke za běhu hlásil `DllNotFoundException`.
  Řešeno `<None CopyToOutputDirectory>` v `ARBot.Common.csproj`.
- **Hotovo (sjednocení kamer na `SensorBase`):** `ICamera` sjednoceno se `SensorBase` — `ImageGrabed`
  → **`MeasurementArived`** (`EventHandler<CameraFrame>`); `D435Camera : SensorBase<CameraFrame>,
  ICamera`, `T265TrackingCamera : SensorBase<IMUState>, IIMU`, `T265TrackingCameraNative` **samostatně**
  `SensorBase<IMUState>` (blokující `GetMeasurement` nad `T265Grab`, už nedědí z managed T265). Odpadl
  duplikovaný task/loop/`GetLastMeasurement`/`Dispose`; smazán `ImageGrabedEventArgs`. Kamery tak mají
  bookkeeping (`FrameNum`/periody) i `MeasurementArived` zdarma z base.
- **Ověření:** build + testy zelené (x64); **na reálné kameře zde neověřeno** (živý stream ověřen až
  v navazujícím sezení při ARM portu, `ed02517`).
- **Odkazy:** `Src/ARBot/ARBot/ViewModels/{D435TestDocument,DockFactory,MainWindowViewModel}.cs`,
  `Src/ARBot.HAL/ICamera.cs`, `Src/ARBot.HALWindows/{D435Camera,T265TrackingCamera,T265TrackingCameraNative}.cs`,
  `Src/ARBot.Common/ARBot.Common.csproj`, [doc/build-and-platforms.md](build-and-platforms.md).

## 2026-06-30 _(doplněno zpětně)_

- **Hotovo (zprovoznění HAL vrstvy):** projekty `HAL`/`HALWindows`/`HALZBoard`/`HALArmbian` zařazeny do
  buildu (`ARBot.slnx`); doplněny `<Platforms>AnyCPU;x64;x86</Platforms>` — bez nich VS projekty
  **přeskakoval** („Skipped": solution x64 → projekt neměl x64 konfiguraci) a nevznikaly DLL. `3833705`.
- **Hotovo (přesuny do HAL):** NMEA zprávy `Common → HAL`; `Uart` do **sdíleného HAL** na
  **`System.IO.Ports`** (cross-platform → netřeba rozhazovat per-platforma); `using HAL` →
  `using ARBot.HAL` (sjednocení namespace). Reference FTD2XX_NET, Intel.RealSense (+ kopie nativní
  `realsense2.dll`), vndotnetlib.
- **Hotovo (WPF → System.Numerics):** kamery (D435, T265), `VN100IMU` a `CameraProjection` přepsány
  z WPF `System.Windows.Media.Media3D` (`Matrix3D`/`Vector3D`/`Quaternion`) na `System.Numerics`
  (`Matrix4x4`/`Vector3`/`Quaternion`) — app i HAL tak netáhnou WPF.
- **Hotovo (`MeasurementArived`):** událost přidána do `IIMU`; `SensorBase` dostal hook `OnMeasurement`,
  který ji vyvolává (VN100IMU a další senzory ji tím mají zadarmo).
- **Hotovo (UI scaffolding):** `MainWindow` menu (File/Utils/Test) + **dokovací engine Dock 12**
  (`DockFactory`, `DockControl`, `DockFluentTheme`).
- **Hotovo (HALWindows štíhlejší):** `net10.0-windows` → **`net10.0`** (WPF už netřeba) — aby app mohla
  HALWindows referencovat a **zůstat cross-platform**; odebrány nepoužívané reference (AForge,
  Microsoft.CSharp, System.Net.Http, System.Data.DataSetExtensions, Bytecode, UsbWrapper). `521db4b`.
- **Ověření:** build celého solution x64 zelený. RealSense/SharpDX/FTDI jsou Windows-only až za běhu.
- **Pozn.:** tohle byl **první** bring-up HAL; hlubší reorganizace (kamery/joystick/NeoPixel do
  `Devices/*`, další sjednocení namespace) proběhla v navazujícím sezení (`ee60186`, 07-07).
- **Odkazy:** `Src/ARBot/ARBot.slnx`, `Src/ARBot.HAL*/*`,
  `Src/ARBot/ARBot/{App.axaml,Views/MainWindow.axaml,ViewModels/*}`, [doc/architecture.md](architecture.md).

## 2026-06-24 _(doplněno zpětně)_

- **Hotovo (odstranění vlastní `Common.Matrix`):** smazána home-grown třída `ARBot.Common.Common.Matrix`
  (~2000 ř. netestovaného kódu); živí uživatelé přepsáni na **MathNet.Numerics** / **System.Numerics** —
  `ECEF` (už nededí z Matrix, čistý 3-vektor), `Transformation` (3×3/3×1 → `Matrix<double>`), `ICP`,
  `Intrinsics`, `MapWay`, `IEKFStepInfo` + `EKFStepMsg` (`Matrix<double>`, wire-format logu zachován).
  Mrtvý generický EKF framework (`EKF.cs`/`EKFStep.cs`) vyloučen z buildu. `d772350`, `a379776`.
- **Hotovo (migrace testů na NUnit):** staré VS/MSTest testy (`Point2DTest`, `Line2DTest`,
  `ConversionsTest`) převedeny na **NUnit** (constraint model `Assert.That`), přejmenovány do schématu
  `Metoda_Scenar_Ocekavani` a okomentovány; nový `Vector2DTest`; do `Point2D` doplněna value-rovnost
  (`IEquatable`, `==`/`!=`) + explicitní konverze na `Matrix<double>`. Charakterizační testy
  `Transformation`/`ECEF` přeneseny z legacy `Tests1` jako síť před migrací.
- **Rozhodnutí:** vlastní `Matrix` → **MathNet** (mikro-benchmark: MathNet ~2,5× rychlejší i na malých
  EKF maticích 6/13, prověřené dekompozice, méně údržby); pro fixní 3D geometrii zůstává System.Numerics.
- **Ověření:** build x64 + testy zelené (86 na tomto stavu).
- **Odkazy:** `Src/ARBot.Common/Coordinates/{ECEF,Transformation,Intrinsics}.cs`,
  `Src/ARBot.Common/SLAM/ICP.cs`, `Src/ARBot.Common/Logs/{EKFStepMsg,Message}.cs`,
  `Src/ARBot.Common.Tests/*Test.cs`.

## 2026-06-23 _(zpětně z gitu)_

- **Hotovo:** úvodní commit a **založení repa** (`.gitattributes`/`.gitignore`/README/LICENSE).
  `98d6c14`, `9b1be0e`.
- **Hotovo (OS/device bring-up Orange Pi 5 Ultra — Armbian/KDE; ops, mimo repo):** zprovozněna cílová
  HW platforma pro ARBot.

  ![OrangePi 5 Ultra, 8GB, Cooler](media/OrangePiUltra_Top.jpg)
  ![OrangePi 5 Ultra, NVME Disk 512 GB](media/OrangePiUltra_Bottom.jpg)
  
  Práce běžela napříč **~06-17→06-23** (rekonstrukce z časů souborů a Pi logů;
  v gitu jen anchor 06-23 — `setup-orangepi.sh` mtime + úvodní commit). V repu je z toho jen
  `OrangePi5Ultra/setup-orangepi.sh` + `POSTUP.md` — **idempotentní recovery celého setupu** pro případ
  reinstalace.
  - **RealSense SDK:** `librealsense` **2.53.1** zkompilován ze zdrojů (poslední verze s D435 **i** T265 —
    T265 odebrán v 2.54.1), RSUSB backend, flagy pro **GCC 15 / CMake 4** (`-DCMAKE_POLICY_VERSION_MINIMUM=3.5`,
    `-include cstdint`). **D435 i T265 ověřené na reálném HW** (`rs-enumerate-devices`). → podklad pro
    app-side 07-05 (D435 v appce) a 07-13 (T265 na Armbianu).
  - **USB:** „mrtvý" USB3-A port = OTG řadič (`fc000000`) default v peripheral režimu → overlay
    **`dwc3-host`** (OTG→host), port oživen a ověřen kamerou na USB3. 3. USB3 řadič `fcd00000` je natrvalo
    disabled (sdílí combo-PHY s onboard 2.5G ethernetem, `pcie@fe180000`) — ne vada, nechán být.
  - **SPI pro NeoPixel:** overlay `spi0-m2-cs0-spidev` → `/dev/spidev0.0` (WS2812 přes MOSI = GPIO1_B1).
    → podklad pro app-side `ArmbianSpiNeoPixelDriver` (07-08).
  - **GPU:** overlay `panthor-gpu` (Mali-G610/Valhall; panfrost ho neumí) → konec softwarového renderingu
    (`kwin_wayland` ~198 %→~11 % CPU).
  - **Síť/služby:** WiFi na backend **`iwd`** (wpa_supplicant 2.11 × Rockchip `bcmdhd` FullMAC = selhání
    WPA2 handshake) + systemd drop-in „počkej na `wlan0`" (SDIO race při bootu); Samba share (nahrávání
    appky / čtení logů); RustDesk direct-IP access (offline, port 21118); .NET 10 SDK; `nvtop`.
    WiFi-only kvůli ESET falešnému „ARP poisoning" při dual-homingu (ethernet+WiFi na jedné podsíti).
  - **Overlay háček:** overlaye `rk3588-*.dtbo` (dwc3-host, spi0) × `overlay_prefix=rockchip-rk3588` →
    nutno zkopírovat pod `rockchip-rk3588-*.dtbo`, jinak je Armbian tiše přeskočí (setup skript to řeší).
  - **Pozn.:** `POSTUP.md` byl později doplněn jinou session (mtime 07-03); `setup-orangepi.sh` zůstal
    z tohoto bring-upu (mtime 06-23).
- **Odkazy:** `OrangePi5Ultra/setup-orangepi.sh`, `OrangePi5Ultra/POSTUP.md`; návazné app-side dny
  07-05 (D435 v appce), 07-08 (NeoPixel driver), 07-13 (T265/VN100 na Armbianu).
