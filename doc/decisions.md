# Deník rozhodnutí (decisions log)

Chronologický záznam **netriviálních rozhodnutí** na projektu — hlavně to, co by se jinak
„zahrabalo" a čeho se v kódu nedá vyčíst *proč*. Slouží jako sdílená paměť napříč sezeními
i lidmi (viz [CLAUDE.md](../CLAUDE.md), pravidlo „vše v repozitáři").

**Jak přispívat:** nové rozhodnutí přidej **nahoru** do sekce „Rozhodnutí" jako krátký blok:
*co* se rozhodlo, *proč* (kontext / alternativy), *důsledky* a *odkazy* (soubory, doc).
Absolutní datum (ne „minulý týden"). Detailní doménovou dokumentaci nech v příslušném
`doc/*.md`; sem patří jen rozhodnutí + odůvodnění + odkaz.

---

## Rozhodnutí

### 2026-12-26 — Robot uhýbá překážkám přednostně doprava

**Co:** když je překážku možné objet z obou stran, robot jede vpravo; vlevo jen když vpravo není
místo. Zvolenou stranu drží. (Rozhodnutí autora, zatím neprogramováno.)

**Proč:** lidé mají s předstihem vědět, co robot udělá, a stálá strana se dá naučit čekat. Sedí to
s jízdou v pravé polovině cesty (FreeRun). Zamítnutá varianta: pokaždé volnější strana.

**Důsledky:** robot občas pojede vpravo, i když by to vlevo bylo kratší nebo volnější.

**Odkazy:** registr `lp-vyhybani-citelne-pro-lidi` (i s měřením dnešního stavu).

### 2026-12-22 — BMS přes Bluetooth LE jako `IUart`, UART zůstává jako záloha

**Co:** chytrá BMS JBD-DP04S007 se na Orange Pi čte přes vestavěný Bluetooth (`bms=ble`, na Pi
výchozí), ne přes UART. Bluetooth je pod driverem schovaný jako sériový port: `BleUart : IUart`
nad rozhraním `IBleLink`, které na Pi plní `BlueZLink` (BlueZ přes D-Bus). `JbdBms` ani protokol
se nemění. UART jde vrátit `bms=uart` (port z `UartBms=` jako dřív). Rozhodnutí autora: driver
přes Bluetooth, UART zachovat pro případ, že se Bluetooth ukáže jako problematický.

**Proč:** UART na J3 potřebuje galvanicky oddělený převodník s napájením oddělené strany vztaženým
k B−; první převodník zničilo 12,7 V z pinu 4 a jestli vstup RXD v BMS přežil, se neví. Bluetooth
nepotřebuje převodník ani vodič k B− a Wi-Fi AP na témž čipu změřeně nezpomalí (−1,7 % propustnosti,
v rozptylu). Bluetooth jako `IUart` proto, že `JbdBms` s dotazem, hledáním rámce a hláškami je
hotový a otestovaný — vlastní transport v driveru by znamenal druhou kopii téže logiky. D-Bus přes
`Tmds.DBus.Protocol` 0.92.0, protože tutéž verzi už do projektu tahne Avalonia (žádná nová
nativní závislost); zamítnuto volat `bluetoothctl` nebo Python (`bleak` na Pi není, a parsovat
výstup nástroje je křehké).

**Důsledky:** BMS přijme jen jedno spojení — když ji drží robot, aplikace v mobilu se nepřipojí;
na nastavování ochran je potřeba `bms=off` nebo zastavit službu. Bluetooth zapíná a vypíná
`BlueZLink` sám (jen když ho zapnul on). Na Windows BLE není, `bms=ble` tam BMS nezaloží.
Kód je ověřený na Pi samostatným programem proti skutečné BMS (připojení 3,7–5,1 s, obnova po
výpadku 2,1–3,2 s), ve službě `arbot` neběžel.

**Odkazy:** [plan-bms-jbd.md](plan-bms-jbd.md), „Bluetooth LE"; `Src/ARBot.HAL/Devices/Ble/`,
`Src/ARBot.HALArmbian/Devices/Ble/BlueZLink.cs`; registr `hw-bms-jbd-driver`.

### 2026-12-05 — Detektor objektů YOLOX-S (Apache-2.0), ne YOLOv8; stažený model mimo git

**Co:** pro offline rozbor „co a na jakou vzdálenost kamery vidí“ (`ARBot.Analyze objekty`,
registr `vid-detekce-objektu`) se použil předtrénovaný **YOLOX-S** z oficiálního releasu Megvii
(`yolox_s.onnx`, 0.1.1rc0, COCO, 80 tříd). Model leží v `models/yolox/`, **do gitu nejde**
(`.gitignore`); URL a SHA-256 jsou v [models/README.md](../models/README.md). Rozhodnutí autora.

**Proč:** repo je veřejné pod **MIT**. YOLOv8/YOLO11 od Ultralytics jsou **AGPL-3.0** — s modelem
v repu nebo na robotu by se licence střetla; k převodu do ONNX by navíc byl potřeba `ultralytics`
a `torch`. YOLOX je Apache-2.0 a ONNX vydává přímo. Ze tří hotových variant (Nano 3,7 MB / mAP 25,8,
Tiny 20 MB / 32,8, S 36 MB / 40,5) S, protože otázka „na jakou vzdálenost“ stojí na malých
objektech, kde jsou malé modely nejslabší. Mimo git proto, že oficiální soubor jde kdykoli stáhnout
znovu — kdežto `Model61.1`/`Model96.2` jsou naše převody, které jdou zopakovat jen s TensorFlow,
a proto verzované jsou (7. 9. 2026).

**Důsledky:** čistá pracovní kopie `objekty` nespustí, dokud se model nestáhne (hláška odkáže na
README). COCO nezná popelnice, roboty ani dopravní značky kromě `stop sign` — na ty by byl potřeba
jiný model nebo vlastní učení. YOLOX je i v Rockchip model zoo, takže pozdější cesta na NPU zůstává
otevřená.

**Odkazy:** [object-detection.md](object-detection.md); `Src/ARBot.Common/Vision/Detection/`.

### 2026-11-29 — VN100 trvale s kalibrací akcelerometru (registr 25) a VAngularWalk 6 (registr 40)

**Co:** do flash senzoru (S/N 100016133, FW 3.0.0.0) se zapsala kalibrace akcelerometru
`25 = 1.00050,-0.00080,0.00006,-0.00080,1.00047,-0.00105,0.00006,-0.00105,1.00263,0.0559,0.0053,0.7704`
(bias 79 mg v ose z, v rámci čidla) a `40 = 6,6,6,4,4,4,0,0,0` (VPE Gyro Basic Tuning, `VAngularWalk`
6 místo továrních 8). Rozhodnutí autora po laboratorním měření týž den: „zapiš trvale, uvidíme, co to
provede na robotu“ — tedy **ověření porovnáním s dřívějšími jízdami**, ne A/B v RAM.

**Proč:** `|a|` +7 % na robotu je bias, ne měřítko (18 směrů na stole, RMS 0,463 → 0,005 m/s²);
VPE dotahuje náklon k akcelerometru jen ~0,18 °/s přes odhad biasu gyra a registry 35/38 to nemění,
`VAngularWalk` 6 to zrychlí na t90 32 s (tovární 48–62 s, potvrzeno A-B-A). Registr 40 je mimo ICD 3.1,
popisuje ho VN-100 User Manual rev 2.45 pro FW 3.0 (kap. 7.3.5).

**Důsledky:** za jízdy se svislice VPE víc řídí akcelerometrem, takže může víc přebírat dynamické
zrychlení — to je riziko, které má ukázat jízda. Rozbory, které braly `|a|` +7 % jako vlastnost
senzoru, platí jen pro záznamy do 29. 11. 2026. Návrat: zapsat tovární hodnoty (`25` identita, `40 =
8,8,8,4,4,4,0,0,0`) stejnou cestou (`tools/vnbench.cs flash` s upravenými cíli) — **ne** `VNRFS`, ten
by vrátil i HeadingMode Relative a smazal registr 23. Zápis šel jen přes kontrolu celé RAM proti flash,
protože `VNWNV` ukládá celou RAM (tak se dřív do flash dostal registr 83 a HSI = Run).

**Odkazy:** [imu-and-frames.md](imu-and-frames.md), „Laboratoř 29. 11. 2026“; [tools/vnbench.cs](../tools/vnbench.cs);
registr `hw-vn100-akcelerometr-7pct`, `hw-vn100-vpe-ladeni`.

### 2026-11-25 — Fáze 5 jako 5b: náklony do EKF z vlastního gyra a akcelerometru, a k tomu ladění VPE

**Co:** náklony (pitch, roll) jdou do stavu EKF jako vlastní odhad z gyra x/y a směru tíže
z akcelerometru (s odečtenou dynamikou z kol), **nezávislý na svislici VPE** ve VN100; z něj se počítá
kurz z magnetometru (`imuheadingsrc=field`) a hlídač svislice VPE. K tomu příprava pokusů s laděním
VPE pro první jízdu (`vnvelaid=`, `vnregs=`, `vnout=v6`). Vše za parametry, výchozí vypnuto.
Rozhodnutí autora 25. 11. 2026; specifikace [plan-ekf-faze5-naklony.md](plan-ekf-faze5-naklony.md).

**Proč:** doslovné „náklony z VN100 do stavu“ by nic nezměnilo (náklon dnes nikdo nečte) a převzalo by
chybu svislice VPE (6–48° v epizodách). Náklon škodí přes kurz VN yaw (chyba × tan sklonu pole ≈ 2,2).
Autor chce náklony v EKF kvůli budoucím spotřebitelům (reflex proti překlopení potřebuje spolehlivý
absolutní pitch) a zároveň zkusit, jestli VPE nejde opravit nastavením (VPE nikdo neladil, za jízdy
skoro nevěří akcelerometru, registr 50 se nikdy nezapisoval). Panel doporučoval nejdřív 5a bez stavu;
A0 ukázal, že vlastní svislice epizody opraví (23. 9. 108° → 5° na senzoru).

**Důsledky:** `RobotStateMsg` verze 4, `IMUState` verze 6 (jen s `vnout=v6`), 8 nových klíčů.
Zapnutí 5b rozhodne autor po test sadě se schválenými kritérii. Stará cesta náklonu (`lastImu`) se
nemaže, dokud novou nepotvrdí A/B.

### 2026-11-25 — Fáze 3 (korelovaná chyba GPS jako stav EKF) se odkládá, bere se jen hlídač rozchodu

**Co:** fáze 3 plánu [plan-ekf-chyby-senzoru.md](plan-ekf-chyby-senzoru.md) se po kroku A0
odkládá a pokračuje se fází 4 (měřítko odometrie). Specifikace
[plan-ekf-faze3-gps.md](plan-ekf-faze3-gps.md) zůstává v repozitáři. Ze specifikace se bere jen
hlídač rozchodu GPS s pózou (fáze 3b), a to **bez nového stavu**: místo odhadu `ε̂` měří vyhlazený
rozdíl fixu a pózy. Rozhodnutí autora; téma `lok-bias-senzoru-jako-stav-ekf`, hlídač
`lok-gps-rozchod-s-pozou`.

**Proč:** dlouhodobá autorita GPS zůstává ve specifikaci kotvená na dnešní `gpsposstd=30`, takže
čekaný zisk je jen v pásmu 10–100 s (odhad +13–19 % informace o kurzu, 0,2–0,8° na jízdách
s vychýleným kompasem). A0 ukázal, že s `gpsposstd=30` GPS stojícího robota netahá, takže
samostatná oprava stání potřeba není. Proti tomu stojí deset měřicích kroků, implementace a A/B
nad záznamy, přičemž na robotu se nic neověří (24. 11. 2026 nefunkční). Hlídač chytí nejhorší
případ, který fáze 3 jen hlásí (jízda po souběžné ulici), a funguje i s dnešním modelem.

**Důsledky:** `gpsposstd=30` platí dál a podélnou polohu dál nese hlavně mrtvý odhad. Fáze 4
proto nemůže počítat s tím, že GPS poloha změří měřítko kol; `k_v` musí jít z `GPS/speed`.
Odkazy: [plan-ekf-faze3-gps.md](plan-ekf-faze3-gps.md) (A0), [devlog.md](devlog.md) 25. 11. 2026.

### 2026-11-24 — Oprava projekce levé D435 jde za parametr, výchozí je původní projekce

**Co:** oprava otočené projekce levé kamery (hlavní bod barvy i hloubky `W−1−PP`, extrinsiky
barva–hloubka `S·M·S`) je v driveru za parametrem `swapproj=`. Výchozí `legacy` je dosavadní
projekce, `fixed` oprava. Rozhodnutí autora; téma `vid-leva-kamera-hlavni-bod`.

**Proč:** oprava je ověřená přehráním (barva a hloubka dnes nesedí o 23–28 px, s opravou o 3–6 px).
Montáž v `Profile` je ale změřená proti původní projekci: s opravou vychází sklon levé kamery
o +0,40° jinak. Zapnout opravu bez přeměření montáže by vyměnilo jednu chybu za jinou. Montáž se
navíc má zapsat až po opravě dílů z PLA (`hw-naklon-robotu-od-29-9`).

**Důsledky:** záznam nese opravené hodnoty v popisu projekce a `swapproj=` ve výpisu konfigurace.
Nástroje, které hlavní bod levé kamery převracejí samy (`montaz`, `rozkladkoridoru --snimky`), se
podle toho řídí. Původní větev driveru se nemaže, dokud oprava neběží na zařízení.
Odkazy: [traversability-grid.md](traversability-grid.md), `ARBot.Common/Coordinates/SwapProjection.cs`.

### 2026-11-24 — S biasem kompasu ve stavu se kurz ze `start=` nechává na kompasu

**Co:** se zapnutým `ekfcompassbias=` vloží runtime ze `start=` do EKF jen polohu. Kurz, z hrany
i zadaný, nevkládá a nechá ho na kompasu. Bez `ekfcompassbias=` se nemění nic. Rozhodnutí autora,
otázka O3 ve fázi 2 [plan-ekf-chyby-senzoru.md](plan-ekf-chyby-senzoru.md).

**Proč:** kompas měří kurz + bias, takže rozpor mezi zadaným kurzem a kompasem si filtr rozdělí
podle nejistot. Se σ 0,1 rad z `InitializeHeading` jde ve stání do biasu ~33 % rozporu. Kurz
z hrany navíc nesouvisí s tím, kam robot míří (z obou směrů obousměrné cesty vyhraje prakticky
vždy ten od severu k jihu), takže může být o 180° vedle a do biasu by šlo ~59°. Bez inicializace
(σ kurzu 1 rad) jde do biasu ~0,5 %.

**Cena:** když kompas nepřijde vůbec, zahodí se i ručně zadaný kurz a kurz zůstane neznámý do
prvního GPS kurzu. Provozní profil `start=` nemá.
Ověřeno testy a během v simulaci, na zařízení neběželo.

### 2026-11-24 — Chyby senzorů jako stavy EKF: po fázích, každý stav vypnutý do A/B

**Co:** chybové stavy senzorů ve fúzi (bias gyra, bias kompasu, korelovaná chyba GPS polohy,
měřítko odometrie) se zavádějí **po fázích**. Každý stav má vlastní parametr s výchozím
**vypnuto** a zapne se až po offline A/B nad záznamy z robotu (`ARBot.Analyze chybyab`).
Náklony (pitch/roll) jsou poslední fáze téhož plánu. Rozhodnutí autora; téma
`lok-bias-senzoru-jako-stav-ekf`.

**Proč:** jedna velká změna by v A/B nešla rozložit na to, co pomohlo a co uškodilo. Stav navíc
nese všechno ostatní, takže vypnutý stav musí dát přesně dnešní výsledek. Hned první fáze ukázala,
že to opatrnost nebyla zbytečná: bias kompenzovaného gyra se nechová jako pomalá náhodná procházka
a zapnutý stav by na jedné až dvou z pěti jízd kurz bez referencí zhoršil.

**Důsledky:** `RobotStateMsg` verze 3 nese odhady chybových stavů. Jádro stavu `[X, Y, θ, v, ω]`
zůstává na indexech 0–4. Parametry `ekfgyrobias=`, `ekfstill=` a `ekfcompassbias=` jsou výchozí
`false`.
Plán, čísla a další krok: [plan-ekf-chyby-senzoru.md](plan-ekf-chyby-senzoru.md).

### 2026-10-12 — Po zotavení kamer držet stop do prvního snímku; pokusy detektoru A nulovat pohybem

**Co:** (1) `CameraRecoverySupervisor` drží `StopHold` po recyklaci kontextu RealSense, dokud kterákoli
D435 nepošle snímek (nejdéle 30 s), ne jen do recyklace. (2) Čítač pokusů detektoru záseku A
(`GlobalNavigator.recoveryCount`) se nuluje, jakmile robot ujede `MinMotionM`. Rozhodnutí autora
(`prov-zotaveni-kamer-slepy-po-uvolneni`, `nav-detektor-a-pokusy-bez-nulovani`).

**Proč:**
- **Slepá doba byla mimo držení.** Recyklace odpojí všechny kamery a D435 se připojí až za 8–16 s
  (`ARBot.Analyze zotaveni`, 4 zotavení 16.–29. 9.); robot do té doby „smí jet" bez jediného snímku,
  stránka ukazuje „jede" a detektor A se může ozbrojit (jede-li navigace s cílem a poslední plán byl
  platný; ze čtyř epizod jen 23. 9., kde chybělo ~0,7–1,0 s do započtení pokusu).
  Stačí snímek **kterékoli** kamery — s ním naběhne grid i plán (do 0,06 s).
- **Timeout 30 s, ne nekonečno:** supervizor zaseknutý v čekání by nemohl zkusit další zotavení.
  Po vypršení robot bez snímků stojí dál, ale už mimo držení — stránka od 20 s hlásí stání, od 60 s
  „UVÁZL", a za podmínek výše se ozbrojí detektor A, který po 45 s stání může hranu uzavřít; vzácný
  případ, vědomě ponechaný. Výjimka ze zotavení čekání na snímek nepřeskočí.
- **Diagnostiku doby dotazů autor nechce** — příčina 8–16 s zůstává nezměřená.
- **Čítač:** `MaxRecoveries` má omezovat pokusy v jednom stání, ne za celý běh — tři stání na téže
  hraně hodiny od sebe ji tvrdě uzavřela. Nuluje se pohybem, ať je detektor ozbrojený, nebo ne (i únik
  při odzbrojeném detektoru); až vznikne manévr zotavení, jeho pohyb se počítat nesmí.

**Cena:** po zotavení robot stojí o 8–17 s déle **pod držením** místo mimo něj (fyzicky stál i dřív —
dnešní kód zastaralou dráhu nejede); supervizor je v té době zaneprázdněný. Robot, který se pohne
o 0,5 m a znovu uvízne, začne pokusy od nuly. Na zařízení neběželo. Detail:
[plan-drive-hold.md](plan-drive-hold.md).

### 2026-10-11 — Rozjetá dráha se kontroluje, jen dokud ji řídicí smyčka jede

**Co:** `LocalNavigator` zahodí rozjetou dráhu a přestane ji kontrolovat proti mapě, jakmile ji
`ControlLoop` nejede: regulátor vyměnil někdo jiný, nebo je dojetý (zastaralý, dopředný příkaz
dobrzděný na nulu, kola stála). Rozhoduje `ControlLoop.IsDriving`. Dojetý regulátor je pro smyčku
**trvale mrtvý** — posílá (0, 0), i když se kola pak pohnou, dokud nepřijde nový. Rozhodnutí autora
(`lp-kolize-pri-stani`, varianta d).

**Proč:**
- **Kontrola nemá u takové dráhy žádný zásah.** Jejím jediným zásahem je zahodit regulátor; smyčka
  ale už posílá (0, 0) bez ohledu na něj. Kontrola jen vyráběla „NOUZOVE ZASTAVENI – kolize"
  u robotu, který dávno stál — v záznamech 5 ze 13 hlášek nad dráhou starou 9–14 s.
- **Pravidlo drží smyčka, ne navigátor.** Navržená podoba „dráha starší než `PathControlTimeOut`
  + dobrzdění" by v navigátoru zopakovala timeout smyčky jiným časem (razítka snímků chodí ve
  20–25 % mimo pořadí) a dobu dobrzdění by odhadovala. Smyčka ví přesně, kdy dráhu přestala jet —
  ve stejném stavu, ve kterém od 5. 10. nuluje rotaci.

- **Dojetí musí být vynucené, ne jen zapamatované** (nález revize týž den, reprodukovaný): první verze
  si dojetí jen poznamenala, ale nulování rotace posuzovala každý takt znovu — po pohnutí kol smyčka
  zase točila podle dráhy, kterou navigátor už nehlídal. Bez trvalé netečnosti by (d) bezpečnost
  zhoršila. Zároveň se regulátor a jeho čerstvost předávají jednou volatile referencí („slot"),
  protože dva zápisy dovolovaly taktu posoudit nový regulátor podle stáří starého.

**Cena:** na bezpečnosti žádná — kontrola mizí jen tam, kde by její zásah nic nezměnil; dokud se po
dráze dobrzďuje nebo kola dojíždějí, běží dál. **Změna chování smyčky:** dojetý regulátor se už
nevolá a nezačne točit, když se kola pohnou (strčení, tik enkodéru) — dřív v tom případě znovu točil
na místě. Točení, které si zastaralý regulátor udrží sám (rotace drží kola v pohybu, takže „stojí"
nenastane), tím vyřešené **není** — samostatný nález `lp-zastaraly-regulator-rotace-drzi-kola`; tam
`IsDriving` zůstává `true` a kontrola kolize běží. Regulátor ve smyčce zůstává.
Bez smyčky (testy, nástroje) se nemění nic. Na zařízení neběželo. Detail:
[occupancy-and-local-planning.md](occupancy-and-local-planning.md).

### 2026-10-11 — Kontrola kolize rozjeté dráhy má týž práh jako únik plánovače

**Co:** `PathCollision.Collides` hlásí kolizi běžné dráhy pod `SafeDist − buňka/2` (0,375 m) nebo
v `Blocked`, ne už pod `SafeDist` (0,4 m). Je to jedno pravidlo
`LocalPlannerConfig.TightClearance`, které volá i plánovač (pod ním se ze startu uniká). Rozhodnutí
autora (`lp-kolize-pri-stani`, varianta b).

**Proč:**
- **Dva prahy pro totéž.** V pásmu 0,375–0,4 m plánovač plánoval běžně, ale kontrola staré dráhy
  hlásila kolizi v 0,00 m — v záznamech 13× (Kolo 4, 18. 9.), robot stál nebo se plazil (do
  0,06 m/s, 12× pod 0,05), trefa vždy buňka 0,381–0,391 m, nikdy skutečná překážka
  (`ARBot.Analyze kolize`).
- **Ostatní varianty:** nekontrolovat stojící robot by odstranilo 12 ze 13, ale vzalo by ochranu při
  rozjezdu; mazat dráhu se zrušením cíle by neodstranilo nic (cíl byl vždy).

**Cena:** dráhu, kterou plánovač v cyklu nenahradil, kontrola za jízdy nezastaví na buňce v pásmu
0,375–0,4 m — zastaví až na další, bližší buňce, a vede-li dráha jen podél takové buňky, nezastaví
vůbec. Pásmo dává jen odstup √58 nebo √61 buňky (pole je exaktní euklidovské), tedy u rohu nebo
samostatné buňky překážky; podél rovné stěny se nemění nic. Plánovač by takovou dráhu sám
nenaplánoval (mimo start žádá aspoň `SafeDist`); data za jízdy nejsou (všech 18 hlášek do 0,07 m/s).
Na zařízení neběželo. Detail: [occupancy-and-local-planning.md](occupancy-and-local-planning.md).

### 2026-10-11 — Sigma úhlové rychlosti z kol 0,3 a rozdíl gyro / kola se hlásí jako prokluz

**Co:** `OdoRateStd` je parametr `odoratestd=` s výchozí hodnotou **0,3** (do teď 0,10 natvrdo),
`SigmaAngAccel` zůstává 2. Rozdíl otáčení z kol a z gyra hlásí nový hlídač `WheelSlipMonitor`
(Trace, `WheelSlipMsg`, hlavička stránky) — **jen hlásí, fúzi nemění**. Rozhodnutí autora
(`lok-fuze-rucni-otoceni`).

**Proč:**
- **Kola nesla 24 % integrálu `ω`, ne ~3 %.** S procesním šumem `SigmaAngAccel` 2 rad/s² naroste
  nejistota `ω` mezi měřeními (~5 ms) víc, než je `R` kol, takže vyhrává poslední měření.
  Změřeno třemi cestami nad pěti záznamy (`ARBot.Analyze gyrokola`); otočení rukou 1. 10. dalo
  v kurzu −19°, 12. 9. až −52°.
- **Vadné bylo `OdoRateStd`, ne `SigmaAngAccel`.** Rozdíl kola − gyro má sd 0,10–0,19 rad/s
  v jízdě rovně a 0,17–0,29 v zatáčkách a k tomu systematický smyk 3–7 %; přírůstky gyra za jízdy
  dávají 0,75–2,2 rad/s², takže 2 sedí. Při 0,3 nesou kola 5,9 %, za výpadku gyra `ω` unesou dál.
- **Prokluz z kol samotných poznat nejde** (jsou hnaná a ve zpětné vazbě), jen proti gyru —
  a fúze ho tiše vstřebávala. Hlásit ho je levné a obsluha i rozbor záznamu vidí, kdy kola lhala.
- **Proč jen hlásit:** s 0,3 je dopad prokluzu na kurz malý (10° rozdílu ≈ 0,6° kurzu) a nafukovat
  `R` kol za prokluzu by byl další stavový mechanismus ve fúzi bez změřené potřeby.

**Důsledky:** záznamy bez klíče `odoratestd` se přehrávají s 0,10 (`FusionConfig.OdoRateStdLegacy`).
Prahy hlídače jsou z přehrání nad 50 záznamy (74 epizod, z toho 11 za jízdy; varianty 50–82).
Na zařízení neběželo. Detail: [ekf-fusion.md](ekf-fusion.md).

### 2026-10-10 — Prahy klasifikace polárního gridu zůstávají, jak jsou

**Co:** po změření nad 46 záznamy (`ARBot.Analyze prahy`, `vid-grid-prahy-realna-data`) se
prahy ani šumový model gridu sjízdnosti nemění. Rozhodnutí autora.

**Proč:**
- **Málo falešných překážek.** Na zemi, přes kterou robot vzápětí projel, je jich 0,28 %, do 2 m
  od robotu 0,15–0,17 %. Plazení a stání robota v terénu tedy nezpůsobují prahy.
- **Každá možná změna má cenu, která převáží zisk:**
  - spodní mez vzdálenosti sousedů u stoupání by zároveň ubrala skutečné hrany;
  - rovina proložená do 3,5 m zlepší dálku, ale zhorší okolí robotu;
  - přitvrzená drsnost mění i váhy důvěry;
  - užší prstence zvednou počet `Unknown`.
- **Kořeny ani hrubý štěrk** z Kola 3b úpravou prahů řešit nejde. Kořeny hloubka do 1,5 m
  od asfaltu nerozliší. Štěrk je rozlišitelný jen do 1 m a v jedné buňce z pěti, což grid
  nezablokuje.
- **Pruh `Unknown` bokem od dráhy** je přirozený artefakt stereo hloubky (neplatný okraj, kde
  se snímky dvou infra kamer nepřekrývají), ne výpadek.

Přehlédnuté překážky (falešně volné buňky) tím změřené nejsou; projetá dráha je neodhalí.

### 2026-10-10 — Okluze barvy: stín podle výšky vrhače, výškou `MeanZ + √3·StdZ`, bez sebestínění

**Co:** okluzní pravidlo v `OccupancyIntegrator` se změnilo (`vid-inshadow-zahazuje-vzorky`,
`colorshadow=height` je výchozí, `first` vrací původní).
- **Dřív:** barva se zahodila všude od první překážky v azimutu dál.
- **Teď:** překážka s vrcholem `zT` v prstenci s vnější hranou `e` zakryje zem jen do
  `e·Cz/(Cz − zT)`, kde `Cz` je výška kamery. Obě výšky jsou absolutně v rámci robotu.
- **Výška vrhače** je `MeanZ + √3·StdZ`, ne `MaxZ`.
- **Bez sebestínění:** vlastní prstenec překážky se nestíní.

Rozhodnutí autora; vnější hranu a absolutní výšky doplnila kontrola.

**Proč:** původní pravidlo zahodí 45,7 % barevných vzorků, nové 35,3 % (46 jízd). Stavba stojí
~10 µs na snímek a dotaz na buňku zůstává jedno čtení z pole. Je to geometrie bez prahu, kdežto
práh výšky vrhače (nad 15 cm) zachrání podobně, ale je to další číslo k ladění.
- **Absolutní výšky, ne nad proloženou rovinou země:** barva se vzorkuje v bodě `(x, y, 0)` rámce
  robotu. O tom, jestli pixel ukazuje překážku, proto rozhoduje paprsek k tomuto bodu. Výšky nad
  rovinou by konec stínu posunuly poměrem `(Cz − c)/Cz`. První verze to měla špatně a našla to
  kontrola. Rovina tím odpadla úplně, a s ní i snímky, kde se proloží špatně (1,5 %).
- **Vnější hrana prstence, ne náběžná:** vrchol může ležet kdekoli v prstenci. Náběžná hrana by
  stín zkrátila až o šířku prstence a do zakryté země by se zapsala barva překážky.
- **Bez sebestínění:** zachrání víc (22,7 proti 19,9 % zahozených). Prstenec překážky se stejně
  potvrdí jako překážka z hloubky.
- **`MeanZ` zamítnuto měřením:** body svislé plochy leží v jednom prstenci, takže průměr je
  polovina výšky a stín vychází krátký. Zem, kterou by průměr „zachránil“ navíc (4,6 %
  zahozených), leží ze 63 % za překážkou nad 30 cm, tedy zakrytá; zapsala by se barva překážky.
- **Proč ne `MaxZ`:** jeden ulétlý bod ho rozhodí celý. `MeanZ + √3·StdZ` je u svislé plochy
  s rovnoměrně rozloženými body přesně její vrchol (`h/2 + √3·h/√12`) a jeden bod ho posune jen
  o `(z − průměr)·√(3/n)`. Nad 46 jízdami dávají oba totéž (22,7 proti 22,7 % zahozených),
  takže jde o pojistku, ne o zisk.
- U buňky s body ve dvou hladinách vyjde nad `MaxZ`. Stín je pak delší, což je bezpečný směr.

### 2026-10-09 — Souběžný nenamapovaný pás (chodník u ulice) se neléčí, téma odloženo

**Co:** `lok-koridor-chodnik-k-ulici` se odkládá. Koridor dál smí přiřadit úzký pás, který v mapě
chybí, k souběžné mapové cestě a táhnout k ní pózu; mapa se kvůli tomu neopravuje. Rozhodnutí autora.

**Proč:** příčinou je **chybná mapa** — robot jel po nenamapovaném pokračování chodníku (18. 9.)
a nenamapované pěšince (Kolo4). Bez mapy na to není rozumná léčba: na póze nezávislý rozlišovač
„chodník × ulice 3–5 m vedle" chybí (GPS má v těch místech bias 2–6 m a 18. 9. stranila ulici),
brány na odchylku od pózy nebo NIS by vrátily zámek z 15./18. 9. a vzaly koridoru stahování
skutečného driftu (Kolo3b 4–6 m, Modřany 9 m), a ostatní nabízené opravy (věrohodnost šířky
podle třídy OSM, opora v ujeté dráze, jedna hrana jen s naučenou šířkou, detektor překlopení
šířky) pokrývají každá jen část případů nebo berou legitimní korekce.

**Důsledky:** únos zůstává možný a dnes je tichý (~50 s, kroky pod tolerancí detektoru skoku,
nic se nehlásí). Vrátit se k tomu, až se objeví znovu v jízdě nebo vznikne nezávislý důkaz
„pás není celá cesta" (obrubník/schod v hloubce na hraně koridoru).

**Odkazy:** `lok-koridor-chodnik-k-ulici` (rozbor 9. 10. 2026),
[map-correlation-localization.md](map-correlation-localization.md).

### 2026-10-08 — Uváznutí: hlídat stání při jízdě (ne stav plánu), 20 s / 60 s, jen ohlásit

**Co:** samostatný stupeň `StuckMonitor` hlídá, jestli robot, který **má jet** a nedrží ho STOP ani
hold, neujel 0,5 m. Od 20 s hlásí „stojí", od 60 s „UVÁZL — zásah obsluhy": stránka náhledu, Trace,
`StuckMsg` do záznamu. Nic nepřerušuje ani nezavírá. Příčinu pojmenuje lokální plán; „východ
X m směrem Y" se zatím nepočítá. Rozhodnutí autora (4 volby, všechny doporučené).

**Proč:** (1) **stání, ne stav plánu** — Kolo4 (19. 9.) uvázlo na 268 s v „platném" `GoalUnsafe`,
hlídání postavené na `RobotBlocked`/`AlreadyAtGoal` by ho minulo, a stavy se střídají ~19×/s.
(2) **dva prahy** — žádný jeden práh v datech čistě neodděluje: samo vyřešená stání trvala až ~50 s,
všechna nad 60 s byla skutečná uváznutí, ale obsluha dvě ukončila už po 32 a 39 s; oranžové „stojí"
od 20 s je ukáže, červené UVÁZL od 60 s nemá v datech planý poplach. (3) **jen ohlásit** — trvá
rozhodnutí z 27. 8. (zastavit a ohlásit; přerušení mise je na soutěži horší než čekání) a rozšířit
uzavírání hran na stání se už dvakrát vymstilo (25. 9. kaskáda 15 uzavření, 14. 9. NoRoute → Abort).
(4) **samostatný stupeň, ne globální navigace** — ta ve FreeRunu nemá cíl a bez mapy neexistuje.

**Důsledky:** `LocalPlanMsg` verze 4 (kde robot stojí), nová `StuckMsg`, řádek v hlavičce stránky,
`ARBot.Analyze uvazl` (přehrání téhož kódu nad záznamem: nad 50 záznamy UVÁZL 5× a vždy oprávněně).
Detektory A/B/C se nemění — jejich vady jsou samostatná témata (`nav-detektor-c-mrtvy`).

**Odkazy:** [global-navigation-runtime.md](global-navigation-runtime.md) („Hlídač uváznutí"),
`nav-uvaznuti-neohlasene`, `ARBot.Common/Diagnostics/StuckMonitor.cs`.

### 2026-10-06 — Přiřazení hrany: při rozbitém kurzu se bere hrana, která vyšla nejlépe

**Co:** když blízké cesty vypadnou na azimutovém vetu nebo χ² kurzu a zbude jediná vzdálenější
cesta, přiřazení ji **přijme** (vyhraje bez soupeře). Kód se nemění — přesně tak se chová od
4. 10. (`assock=0`). Rozhodnutí autora.

**Proč:** blízké cesty vypadávají jen tehdy, když je kurz rozbitý (železo, nezkalibrovaný
kompas), a **rozbitý kurz se za jízdy poznat nedá** — jinak by se léčil přímo. Oslabit veto
nebo χ² kurzu by znamenalo platit za tenhle případ i v jízdách s dobrým kurzem, kde veto
spolehlivě odřezává kolmé ulice.

**Důsledky:** vědomě přijaté riziko — offline přes 23 jízd to dělá +33 špatných přiřazení
29. 9. a +6 23. 9. (`lok-assoc-velka-sigma-soubezna-ulice`). Proti tažení pózy na špatnou cestu
zůstává limit kroku koridoru (`corridorslew=`, `corridorposlimit=`) a škrcení `corridorhz=`.

**Odkazy:** `EdgeAssociator`, `lok-assoc-velka-sigma-soubezna-ulice`, rozhodnutí 4. 10. 2026 níže.

### 2026-10-06 — Běžná jízda jednou rampou: `VAR 8` a `MaxDecceleration` zrušeny

**Co:** samostatné běžné brzdění se ruší — ve skriptu jednotky (`VAR 8`), v `MotorRamps`
(`Deceleration`) i v kódu (`Profile.MaxDecceleration`; pole brzdné obálky plánovače je teď
`LocalPlannerConfig.MaxAcceleration`). Pro běžnou jízdu platí **jen `Profile.MaxAcceleration`**
(rozjezd i brzdění, plánovač, rampy ve smyčce); zvlášť zůstává nouzové zastavení (`VAR 9`).
**Proč (autor):** s různou rampou pro rozjezd a brzdění by změna rychlosti nebyla symetrická —
kdyby se rampovalo po kolech, kolo, které zrychluje, a kolo, které zpomaluje, by nedošla cíle
současně a robot by nejel po oblouku. Skript sice rampuje po složkách (tam to nenastane), ale
samostatné brzdění nic nepřinášelo (obě hodnoty 0,40) a svádělo k nesouměrnému nastavení.
**Odkazy:** registr `hw-motor-rampa-jednotky`, [hardware.md](hardware.md).

### 2026-10-05 — Rampy motorové jednotky zvlášť: běžná jízda a nouzové zastavení

**Co:** skript jednotky 2.2 má pro dopřednou složku vedle běžné rampy (`VAR 1`) zvlášť brzdění pod
nouzovým zastavením i watchdogem (`VAR 9`); hostitel je nastavuje `IMotorControl.SetRamps`
(`MotorRamps`: `MaxAcceleration` 0,40 / `EmergencyDeceleration` 1,0 m/s²). *(Původně i běžné brzdění
`VAR 8` — 6. 10. zrušeno, viz výš.)*
**Proč (autor, „oddělit akceleraci při běžném provozu od nouzového zastavení"):** běžná jízda má být
plynulá a sedět na model plánovače, nouzové zastavení má zastavit co nejdřív, co dovolí trakce
a náklad — jedna hodnota je kompromis špatný na obě strany; oprava převodu by jinak prodloužila
brzdnou dráhu pod stopem z ~1,4 na ~3,6 m. **Jak a proč tam:** nouzová rampa je ve **skriptu**,
protože nouzové zastavení (`DI3`) i watchdog obsluhuje jednotka sama, i když hostitel mlčí; skript
má **výchozí hodnoty** (nula v proměnné rampu nezmrazí — po restartu jednotky by jinak brzdění
záviselo na tom, jestli host stihl nastavení poslat) a hlásí účinnou nouzovou rampu řádkem `ED=`,
podle kterého driver pozná starý skript. 1,0 m/s² je hodnota ozkoušená v září, ne změřené
maximum. **Odkazy:** `Src/RoboRun/RizeniDiffPodvozku.mbs`, `SDC2160Ex.SetRamps`, `MotorRamps`,
[hardware.md](hardware.md), registr `hw-motor-rampa-jednotky`. ⚠️ Skript do jednotky nahraje autor
a nouzové zastavení se musí ověřit na robotu.

### 2026-10-05 — Zrychlení do skriptu motorové jednotky v jeho jednotkách

**Co:** `SDC2160Ex.SetAcceleration` posílá skriptu `MotorAcceleration.ToScriptUnits` =
`1000·a / MaxTheoreticalSpeed` (tisíciny plného rozsahu za sekundu, jak skript deklaruje), ne
`ToUnits` (0,1 ot/min za s, jednotky nativního `!AC`). **Proč (autor):** rampa jednotky byla 2,6×
strmější, než říká `Profile.MaxAcceleration` (0,40 → 1,04 m/s², změřeno ze záznamů), takže číslo
v profilu nepopisovalo skutečnost. **Důsledky:** robot se bude rozjíždět i pod nouzovým zastavením
brzdit **0,40 m/s²** místo 1,04 — brzdná dráha jednotky z 1,7 m/s ~3,6 m místo ~1,4 m.
`MaxAcceleration` zůstal 0,40; jakou hodnotu chceme doopravdy, rozhoduje autor
(`hw-motor-rampa-jednotky`). ⚠️ Na zařízení neběželo.

### 2026-10-05 — Zastaralá dráha: stojící robot se netočí; příkaz rychlosti bez rampy smí zůstat

**Co (1):** když je dráha zastaralá (regulátor se neobnovil déle než `PathControlTimeOut`), dopředný
příkaz dobrzdil na nulu a kola stojí, řídicí smyčka **nuluje i rotaci**. **Proč (autor):** „plán je
starý a robot zastavil, nevidím důvod, proč by měl rotovat." Záznam 29. 9. (`20260929-151634.rec`):
po uvolnění holdu (zotavení kamer) chyběl plán 8,7 s a robot se točil na místě −0,5 rad/s k dráze
z doby před holdem, až obsluha zmáčkla nouzové zastavení. Neznámý stav motorů se bere jako stání;
platný plán s nulovou rychlostí (otočení na místě z plánovače) se netýká.

**Co (2):** příkaz dopředné rychlosti se ve smyčce **nerampuje** — skok 0 → 1,5 m/s za takt je
přípustný, rozjezd omezí motorová jednotka (autor). Měření k tomu ukázalo, že rampa jednotky je
2,6× strmější, než říká `Profile.MaxAcceleration` (převod jednotek pro `SDC2160Ex`), a to je
samostatná otázka (`hw-motor-rampa-jednotky`).

**Odkazy:** `Src/ARBot.Common/Runtime/ControlLoop.cs`, `ControlLoopTests.ZastaralaDraha_*`,
registr `lp-zastaraly-regulator-toci-na-miste`, `lp-prikaz-rychlosti-bez-rampy`,
[plan-drive-hold.md](plan-drive-hold.md).

### 2026-10-05 — Vizuální dojezd na QR kód zamítnut: kód se ukazuje až zastavenému robotu

**Co:** téma `mise-vizualni-dojezd-na-cil` (poslední ~3 m k stanovišti řídit podle polohy
a velikosti QR kódu v obraze) se ruší. **Proč (autor):** takhle Robotour nefunguje — QR kód
při příjezdu v obraze není, obsluha ho ukazuje z mobilu nebo vytištěný na papíře až **po
zastavení** robota. Mise to tak má i v kódu: skener je zapnutý jen ve stavu `Servicing` pod
drženým nouzovým zastavením. Návrh vznikl v srpnu 2026 z představy, že kód stojí na stanovišti
jako značka. **Důsledky:** stanoviště zůstává zóna o dojezdovém poloměru (3 m); kdyby byla menší
než chyba dojezdu, léčba je v lokalizaci. Odkazy: [robotour-mission.md](robotour-mission.md),
registr `mise-vizualni-dojezd-na-cil`.

### 2026-10-05 — Výchozí `localframe=odom` a druhý průchod vyhlazování s poctivým časem rohů

**Co (1):** lokální vrstva pracuje ve výchozím stavu v **odometrické** soustavě (`localframe=odom`,
pokyn autora); `world` vrací původní chování. **Proč:** v simulaci 5. 10. (`20261005-075416.rec`)
posunulo první měření koridoru po naučení šířky úseku pózu skokem 0,37 / 0,40 m — a ve `world`
s ní i grid a plán. Na zařízení zatím nejelo; potvrdit nebo vrátit po první jízdě
(`lp-grid-odometricka-soustava`).

**Co (2):** vyhlazování dráhy má druhý průchod `MergeCorners` (`smoothcorners=`, výchozí true):
uzly prvního průchodu se sloučí do úsečky jeté nejvyšší rychlostí pod obálkou, když ji regulátor
odjede rychleji než původní lomenou čáru **včetně jejích rohů** (`PathPlanner.CornerSpeed`, nově
sdílený). Autor zvolil variantu „vyhlazování s tolerancí" před „strop rohu v obálce plánovače"
a „jen zobrazit `VLimit` v grafu".

**Proč takhle a ne tolerancí kolem bezpečných buněk:** přehrání plánovače nad gridem ze záznamu
ukázalo, že schody nedrží tvrdý odstup (zkratka byla průjezdná), ale časová kontrola prvního
průchodu, která rohy neviděla, a rampa vázaná na vjezdovou rychlost. Tolerance by nezměnila nic.
Počítat rohy nad buňkami A\* je špatně (rastr šikmé čáry má rohy všude) — musí se počítat nad tím,
co první průchod opravdu vyrobí.

**Důsledky:** v úzkém šikmém průjezdu 15 → 4 uzly, nejnižší strop regulátoru 0,03 → 0,38 m/s;
v simulaci dojezd o ~18 s dřív. Tvrdý odstup `SafeDist` beze změny, ale dráha jede v úzkém pásu
blíž okraji (p50 odstupu 0,427 proti 0,474 m). Bezpečnost sloučeného úseku stojí na tom, že
`PathResult` drží `WayPoints[k].Speed` podél celého úseku — strop vjezdového uzlu je obálka
v nejhorším místě, kde by rampa jinak obálku překročila. ⚠️ Na zařízení neběželo.

**Odkazy:** `LocalPathPlanner.MergeCorners`, `PathPlanner.CornerSpeed`,
[occupancy-and-local-planning.md](occupancy-and-local-planning.md) („Druhý průchod"),
`lp-schody-v-uzine-regulator-brzdi`.

### 2026-10-04 — Přiřazení hrany posuzuje všechny hrany, ne 4 nejbližší úseky

**Co:** `EdgeAssociator` bere do χ² **všechny** průjezdné hrany sítě (`assock=0`, nový výchozí),
slučuje je na hypotézy a řadí podle χ². Pevný počet 4 nejbližších úseků padl. Návrh autora
(„úseky řadit podle χ², magickou 4 dát pryč"); `assock=4` zůstává jen pro A/B.

**Proč:** Test nejednoznačnosti má smysl jen tehdy, když vidí každého soupeře, který může výsledek
změnit. „4 nejbližší" se počítalo po **úsecích mezi sousedními uzly OSM** a podle vzdálenosti
k úsečce, takže v husté síti zabraly místa krátké spojky vyřazené vetem a soupeř zmizel
(17. 9. Hviezdoslavova: vyhrála ulice 15 m od pózy, souběžná v 19 m by dala „nejednoznačné").
Poloměr si χ² určí sám (`|poloha v koridoru| + √(Chi2Max + Chi2Margin)·σ`), výpočetně je to
zanedbatelné. Slučování na hypotézy zůstává nutné: sousední úsek téže rovné cesty má podélný
přesah jen o kus za uzlem, takže přirážka ho od vítěze neoddělí.

**Důsledky (offline přes 23 jízd, otevřená smyčka nad zaznamenanými pózami):** špatných přiřazení
(vítěz dál než 2 m od GPS) −145 (−12 %), správných −152 (−0,26 %, skončila jako nejednoznačná).
Dva nové projevy, oba změřené: (a) hned po startu, kdy má póza nejistotu desítek metrů, je
nejednoznačná i správná cesta (27. 9.: soupeř 34 m daleko s χ² 1,4); (b) když blízké cesty
vypadnou na směru (χ² ~70, rozbitý kurz), vyhraje sama vzdálenější cesta těsně pod prahem —
29. 9. +33, 23. 9. +6 špatných. Limit 4 dřív fungoval jako skrytý strop vzdálenosti. ⚠️ Na zařízení
neběželo. Detail: [map-correlation-localization.md](map-correlation-localization.md).

**Odkazy:** `Src/ARBot.Common/Localization/EdgeAssociator.cs`, `RoadNetwork.EdgesWithin`,
`EdgeAssociationConfig.Candidates`, `lok-assoc-velka-sigma-soubezna-ulice`.

### 2026-10-01 — Odometrie bere čas z motorové jednotky, ne okno rychlosti ve fúzi

**Co:** Proti nadsazené dráze z kol (`lok-fuze-poza-pred-koly`, +1,9 %) se razítko vzorku
a interval pro rychlost kol berou z **hodin motorové jednotky**: skript v Roboteq posílá před každým
blokem telemetrie řádek `T=<ms>` a `SDC2160Ex` ho převádí na `TimeBase` (`DeviceClock`).
Rozhodnutí autora; varianta „rychlost z enkodérů přes okno ~33 ms ve fúzi" se **dělat nebude**.

**Proč:** Příčinou je razítko z času příchodu — Roboteq posílá po USB CDC v dávkách (vzor
12 / 12 / 9 ms při vzorkování po 11 ms) a rychlost `Δenc / Δrazítko` nese jitter linky. Okno
ve fúzi by následek zakrylo (offline ověřeno 1,0004–1,0022) a za cenu ~16 ms zpoždění rychlosti;
čas jednotky odstraní příčinu a opraví i načasování odometrie vůči IMU. Razítko až při příchodu
řádku `DI=` by dávkování linky nechalo.

**Důsledky:** Skript se musí **nahrát do jednotky** (cesta nouzového zastavení → ověřit na
zařízení). Je zpětně kompatibilní oběma směry: starý driver řádek `T=` přeskočí, nový driver bez
něj jede po staru. `MotorStateBase` je **verze 4** (`DeviceTimeMs`, surový čas jednotky), aby šel
převod hodin ověřit nad záznamem. Staré záznamy zůstávají s vadou (fúze z nich přehraná dál
nadsazuje ~1,9 %). Ověření po jízdě: `ARBot.Analyze fusionreplay`, blok 9 („pole rychlosti ze
zprávy" ~1,000).

**Odkazy:** `Src/RoboRun/RizeniDiffPodvozku.mbs` (skript, verze 2.1 — primární zdroj; kopie
v komentáři driveru), `Src/ARBot.HAL/Devices/MotorDriver/SDC2160Ex.cs` (parsování),
`Src/ARBot.Common/Devices/DeviceClock.cs`, [ekf-fusion.md](ekf-fusion.md).

### 2026-10-01 — Kvalita segmentační sítě se dál neověřuje novou anotovanou sadou

**Co:** Téma `vid-segmentace-pravda-d435` (pořídit anotovanou sadu snímků z D435 z roku 2026) je
zamítnuté. Měřítkem kvality sítě zůstává 50snímková sada `models/testset` (síť 88,2 % / IoU 0,846,
histogram 78,0 %). Rozhodnutí autora.

**Proč:** Téma stálo na chybném předpokladu, že sada je z **jiné kamery**. Robot jezdí se
**stejnými kusy D435** jako ARBot2, ze kterého sada pochází, takže se liší jen scénami a obdobím
(2019–2022). Rozpor „naměřeno na sadě vs. neznámé na dnešních datech" tím odpadá a aktuální
anotované snímky k dispozici nejsou.

**Důsledky:** Chování sítě za jízdy (rozmazání, expozice, stíny) proti pravdě změřené zůstává
nezměřené; na zarostlé ploše je síť dál nerozhodná. Kalibrace výstupu (teplota/Platt) se může
dělat nad stávající sadou.

### 2026-09-30 — Brána inlierů koridoru v procentech řádků pravděpodobnostního obrazu

**Co:** Nejmenší počet inlierů hranice se udává v **procentech řádků** pravděpodobnostního obrazu,
ze kterého hranice vzešly: `corridorinliers=` (oboustranný koridor) a nový `corridorsingleinliers=`
(jedna hrana), výchozí i v provozním profilu **10 %** (síť 128 řádků → 13 bodů, plný snímek 480 →
48), účinně nejméně 3 body. `corridormininliers=` (absolutní počet) zanikl. Rozhodnutí autora,
včetně toho, že se stejně přeškáluje i brána jedné hrany a dostane parametr.

**Proč:** `FindPathEdge` dává jednu dvojici hran na řádek, takže počet bodů je vázaný na rozlišení
— síť 128×128 jich dá ~4× méně než histogram 640×480. Pevných 20 bodů pak na široké cyklostezce
zabilo oboustranný koridor skoro celý (Modřany 29. 9.: síť 1,6 / 0,4 % Ok), ačkoli přesnost
z řidších bodů skoro netrpí (`ARBot.Analyze probres`). Dřívější snížení 25 → 20 (26. 9.) pomohlo
jen tam, kde hrany měly 20–25 inlierů. Alternativy: pevné číslo pro síť (by se rozešlo s histogramem
a simulací) nebo počet „na 480 řádků" (autor dal přednost procentu). Hodnota 10 % leží uprostřed
pásma 12–15 bodů na síti, které měření v Modřanech 23. 9. označilo za bezpečné (pod 10 roste
rozptyl šířky a kurzu).

**Důsledky:** Histogram na plném a zmenšeném snímku dává s touž bránou stejný výsledek. Síť
v Modřanech 29. 9.: Ok 1,6 → 14,8 % (Track), 0,4 → 7,2 % (FreeRun), 25. 9. FreeRun 29,6 → 56,5 %;
na Hviezdoslavově ~24 → ~29 %.
Jedna hrana je o něco volnější než dřív (13 místo 25 bodů na síti). Bez výšky obrazu (testy, offline
reporty) platí dál absolutních 25; `0 %` v parametru vrací absolutní bránu. Simulace (brána 48)
netrpí. Na zařízení neběželo. Viz [semantic-segmentation.md](semantic-segmentation.md),
[map-correlation-localization.md](map-correlation-localization.md); registr
`vid-segmentace-rozliseni-128`.

### 2026-09-29 — Limit kroku z koridoru hlídá celý posun polohy a malý skok času zpět není seek

**Co:** (1) `CorridorLocalizer` bere skok času fixu zpět za seek jen nad `corridorseekback=` (1 s);
menší je Δt ≈ 0 (škrcení neposlat, limit podlaha). (2) Limit `corridorslew` omezuje i normu posunu
polohy jedním měřením (`IMeasurement.MaxPositionStep`, `corridorposlimit=true`), u příčného
i kurzového měření. Rozhodnutí autora.

**Proč:** Po zavedení limitu 21. 9. skoky pózy nezmizely a přehrání ukázalo, že je dělá koridor
dvěma úniky: čtvrtina odeslání obcházela škrcení i limit, protože čas fixu dvou kamer jde o pár ms
zpět (kolmé skoky ~0,7 m), a limit hlídal jen krok podél osy měření, zatímco vazba v kovarianci
posunula pózu až o 4 m podél cesty. Alternativa „zvětšit σ koridoru“ byla zamítnutá už 20. 9.
(drift zůstane).

**Důsledky:** V přehrání 7 jízd nezbyl žádný skok od koridoru, přesnost stejná nebo lepší, do fúze
jde o 25–35 % méně měření (ta nad kvótu). Oba parametry mají hodnotu pro staré chování (`0` /
`false`) pro A/B a přehrání starých záznamů. Na zařízení neběželo. Viz
[map-correlation-localization.md](map-correlation-localization.md), „Limit na zařízení a dva
úniky“; registr `lok-koridor-skoky-pozy`.

### 2026-09-29 — Mrkev se měří od kolmého průmětu robota na trasu, i mimo trasu

**Co:** `RouteCarrot` vystředí čtverec ±`CarrotHalfExtentM` (5,9 m) na **kolmém průmětu** robota na
trasu místo na robotu; mrkev je dál „první výstup trasy ze čtverce“. Platí pro jakýkoli odstup,
i nad `OffRouteMaxM` (15 m), kde zůstává jen hlášení `OffRoute`. Rozhodnutí autora.

**Proč:** Cílem je **omezit možnost, aby se robot snadno rozhodl pro špatný směr** (autor); pózu to
opravovat nemá. Se čtvercem kolem robotu se při odstupu nad 5,9 m vracel průmět samotný — robot měl jet
kolmo na trasu, nepostupoval a detektor B zavřel hranu (Track 29. 9. 2026). Kolmý průmět netáhne
ani k cíli, ani od něj; mrkev před průmětem táhne po trase směrem k cíli a robot se k ní sbíhá
šikmo. Alternativa „mrkev ve vzdálenosti L po trase“ by v zatáčkách mrkev zkrátila proti dnešku
a oslabila pravidlo „mrkev až na okraji mapy“ (A\* má využít celou známou mapu). Návrhová výjimka
„nad 15 m nejbližší bod trasy“ se ruší: i tam má mrkev táhnout k cíli.

**Důsledky:** Na trase beze změny. Mimo ni mrkev často leží za okrajem lokální mapy a lokální
plánovač ji ořízne (`Partial`). Špatnou **pózu** to neřeší a řešit nemá (to je lokalizace) — mrkev
jen i pak ukazuje po trase směrem k cíli, ne kolmo do strany. Na zařízení neběželo.
Viz [global-navigation-runtime.md](global-navigation-runtime.md), „Mimo trasu“; registr
`nav-mrkev-kolmy-prumet`.

### 2026-09-29 — Přiřazení hrany penalizuje podélný přesah za konec úsečky (`assocfloorlong=3`), limit hledání hrany zůstává ∞

**Co:** Kandidát na „hranu, po které jedu“, za jehož koncem úsečky póza leží o `d` metrů, dostane
k χ² přirážku `(d / σ)²`, `σ = max(kovariance pózy podél hrany, assocfloorlong)`, výchozí 3 m;
`0` = přesah se nepočítá. `MaxEdgeDistanceM` zůstává nekonečno. Rozhodnutí autora.

**Proč:** Příčná poloha se bere z přímky úseku, takže vzdálený sousední úsek téže cesty zalomený
o 1–2° vypadal jako cesta o metr vedle a přiřazení končilo jako nejednoznačné (29. 9. v Modřanech
51 % cyklů, póza ujela o 10 m). Do 26. 9. to maskoval limit 8 m. Alternativy: **vrátit 8 m**
(vrátí slepotu při velké odchylce a nespraví zatáčky), **slučovat úseky téže cesty** (nepomůže při
změně id cesty a hrozí výběr extrapolované osy), **zvětšit toleranci slučování** (sloučí i skutečné
souběžné cesty). Přesah řeší příčinu: úsek, vedle kterého robot nestojí, se hlásí jen extrapolací.
Podlaha 3 m je stejná úvaha jako `assocfloorlat` — σ z fúze je optimistická.

**Důsledky:** Přepočet nad 8 záznamy: přiřazených cyklů 2–30× víc, nově přiřazené u GPS 99,6–100 %,
změněná cesta jen v 9 cyklech z 2 101 (27. 9., GPS nerozhodne), ztráta do 1,4 %. Cena: podélný
drift pózy nad ~6 m za zatáčkou penalizuje i správný úsek. Na zařízení neběželo.
Viz [map-correlation-localization.md](map-correlation-localization.md), „Podélný přesah“;
registr `lok-assoc-sousedni-usek`.

### 2026-09-29 — Každý běh začíná s čistou mapou: uzavřené hrany ani korekce lokalizace se přes restart nepřenášejí

**Co:** Stav navigační vrstvy (hrany sítě uzavřené nebo penalizované za jízdy) ani stav
lokalizace (naladěná korekce z korelace s mapou, naučené šířky cest) se **neukládají** a po
restartu aplikace se neobnovují. Každý běh jede s čistou mapou a filtr startuje od GPS. Téma
`nav-uzavreni-hran-pres-restart` je zamítnuté. Rozhodnutí autora.

**Proč:** Hrana se uzavírá kvůli tomu, co robot na místě zažil, a to bývá dočasné. Důvodem mohou
být **umělé překážky** (na soutěži je staví pořadatelé), které příště na místě nebudou.
Přenesené uzavření by pak robota posílalo objížďkou kolem něčeho, co už neexistuje, a nikdo by
ho neodemkl. Stejná úvaha platí u naučené šířky cesty (proto nemá perzistenci ani ona, viz
`plan-naucena-sirka-do-mapy.md`). Navazuje na rozhodnutí z 27. 8. 2026, že mise restart
přežít nemusí.

**Důsledky:** Po pádu nebo restartu uprostřed soutěžní jízdy se robot může vrátit do téže slepé
uličky a musí si ji uzavřít znovu. Kdyby se to v provozu ukázalo jako problém, otevře se nové
téma s podmínkou, jak přenesené uzavření expiruje.

### 2026-09-28 — Pád procesu během kalibrace magnetometru: známé chování, neřešit
Mise `magcal` si na dobu sběru vymaže registr 23 v RAM senzoru a zapne palubní HSI; `Stop()`
obojí vrací při každém řádném ukončení (ověřeno na senzoru 28. 9.). Při pádu procesu se nevrátí
a senzor zůstane bez kalibrace až do ztráty napájení. **Rozhodnutí (autor):** brát jako známé
chování a dál neřešit. Mise se spouští vědomě, u robota stojí člověk a pád právě v ní je
nepravděpodobný. Náprava je vypnout a zapnout robota. Zamítnuté léčby: varování při startu
runtime, když je registr 23 jednotkový; reset senzoru (`$VNRST`) při startu ovladače.
Odkazy: [plan-vn100-kalibrace.md](plan-vn100-kalibrace.md), registr `hw-magcal-reg23-po-padu`.

### 2026-09-25 — Regulátor dráhy: spojitý profil se zpožděním smyčky místo diskrétního `TrapezoidMotionProfile`
Robot ve FreeRun jel 0,855 m/s při povolených 1,7 a cukal (rotace měnila znaménko ~3× za sekundu).
Obojí má kořen v diskrétním profilu převzatém z ARBot2: plánuje trojúhelník z aktuální rychlosti
(pevný bod pod bezpečnou rychlostí), kvantuje příkaz a když robot nestihne zastavit, nebrzdí
naplno. **Rozhodnutí (autor):** nová implementace `IMotionProfile` — `LatencyMotionProfile`,
`v = max(v_e, −a·L + √((a·L)² + 2a·x + v_e²))` se zpožděním smyčky **`L = 0,4 s`**, výchozí hned.
- **Mění se jen profil, ne regulátor** — `PathResult`, `PathPlanner` i vyhlazování drah jsou beze
  změny; kontrakt „`Dist2Speed` ≤ `Dist2MaxSpeed`" platí (člen `−a·L`).
- **Upřesňuje rozhodnutí 2. 8. 2026** (časově optimální profil místo proporcionálního řízení):
  daleko od cíle zůstává časově optimální křivka, jen u cíle má zákon konečné zesílení `1/L`.
  Nekonečné zesílení časově optimálního zákona u nuly kmitá se skutečným zpožděním stejně jako
  proporcionální řízení s velkým ziskem.
- **`T_rot` z klidu, ne z měřené ω** — jinak zákmit rotace trhá dopřednou rychlostí přes vazbu.
- **`L` ze simulace, ne z měření na HW**: naměřené zpoždění ~0,2–0,25 s, 0,4 s je rezerva na
  zpoždění fúze. Pod ~0,15 s je chování horší než původní.
- Původní profil zůstává (`motionprofile=trapezoid`) do potvrzení jízdou (pravidlo projektu).
**Odkazy:** [path-following.md](path-following.md) („Profil se zpožděním smyčky"),
`Src/ARBot.Common/Regulators/LatencyMotionProfile.cs`, testy `LatencyMotionProfileTests`,
registr `lp-regulator-kmitani-rotace`. **Stav:** v kódu, na zařízení neběželo.

### 2026-09-25 — Původ výřezů `.osm` se neeviduje a nepravidelně se neaktualizují

**Co:** U map v `OSM/` se **nezapisuje** původ (JOSM / Overpass), oblast ani datum stažení a pro
výřezy se **nezavádí žádná pravidelná aktualizace**. Téma `nav-zdroj-osm-dat` je zamítnuté.
Rozhodnutí autora.

**Proč:** Výřezy jsou podkladová data konkrétní trati. Jsou verzované v gitu, takže jejich
podoba i změny jsou dohledatelné tam. Když se trať změní nebo je potřeba nová oblast, stáhne se
nebo upraví nový výřez; evidence původu by nic z toho nezjednodušila. Druhá část původního
tématu (kdy stavět síť a cílové pole) byla rozhodnutá už v návrhu (síť vlastní runtime, jedno
pole na misi).

**Důsledky:** Stáří výřezu proti skutečnosti se nesleduje. Ručně upravené mapy z JOSM dál nesou
`action=` a čtečka smazané objekty přeskakuje (`nav-osm-josm-action-delete`).

### 2026-09-24 — Zatuhlé vlákno kamery: jen zapsat důkaz, NEléčit restartem služby

**Co:** Když `NativeCallWatch` zjistí, že vlákno kamery visí v nativním volání RealSense (limit
`hangwatch=`, 20 s), zapíše do `Trace`, ve kterém volání, a pořídí minidump — a **víc nedělá**.
Robot jede dál bez té kamery; kamera se vrátí až při dalším restartu služby (ručním nebo z jiné
příčiny). Rozhodnutí autora.

**Proč:** Zatuhlé nativní volání .NET přerušit neumí a recyklovat sdílený kontext pod ním by byl
nativní pád, takže jediná skutečná léčba je restart procesu — a ten **přeruší běžící misi**
(Robotour i Track po restartu začínají znovu). Jízda s jednou kamerou je menší zlo; supervizor
se stejnou úvahou už dnes „vzdává" kameru, která si žádá zotavení příliš často. Navíc příčina
není dokázaná (`hw-d435-vlakno-zatuhlo-po-restartu`) a první je potřeba minidump.

**Důsledky:** Po zatuhnutí je kamera mrtvá do restartu; v záznamu i journalu je řádek
`NativeCallWatch: '… pipeline.Stop' se nevratilo…` a v `logs/hang-kamera-*.dmp` zásobníky.
Kdyby se zatuhnutí opakovalo, rozhodnutí se má přehodnotit (např. restart služby jen mimo misi).

**Odkazy:** [hardware.md](hardware.md) (sekce z 23. 9. 2026),
`Src/ARBot.HAL/Devices/Camera/NativeCallWatch.cs`, `Src/ARBot.Runtime/HangWatchdog.cs`.

### 2026-09-21 — Skoky pózy: limit kroku UVNITŘ filtru nafouknutím R, ne ořez inovace, ne σ, ne `PoseSlew`

**Co:** Korekce z koridoru dostává **rychlostní limit** (`corridorslew=` m/s, `corridorheadingslew=`
°/s, výchozí 0 = dnešní chování). Mechanismus je v EKF (`IMeasurement.MaxStep`, `Ekf.UpdateStep`):
když by krok `K·ν` podél osy měření přesáhl `L = slew × Δt`, nafoukne se `R` na
`P_h·(|ν|/L − 1)`, takže krok vyjde přesně na `L`. Politika (Δt od předchozího odeslání, ořez
0,02–1 s) je v `CorridorLocalizer`u.

**Proč tak, a ne jinak:**

- **Ne ořez inovace v korelátoru** (autorova první formulace): filtr by srazil `P` jako po plném
  měření a byl by sebejistý o poloze metry vedle; zbytek driftu by pak stahoval pomaleji, než byl
  záměr, a do záznamu by šlo měření, o kterém víme, že je nepravdivé. Nafouknutí `R` dá týž krok,
  ale konzistentní `P` a zbytek inovace zůstane „na stole".
- **Ne σ** (`corridorstd`): proměřeno 20. 9. — skoky odstraní jen za cenu, že drift zůstane
  (odchylka p90 2,4–2,6 m). Limit dovolí rychlé stažení driftu bez skoku.
- **Ne `PoseSlew` na výstupu fúze** (zamítnuto 20. 9.): dvě pózy v systému. Tady zůstává jediná.
- **Ne zahození** velkých inovací: tvrdý gate dělal výsledek horší než nekorigovat (25. 8. 2026).
- **Rychlost, ne krok na měření:** limit na měření by se škáloval s `corridorhz=`; `slew × Δt`
  je invariantní vůči kadenci. Strop Δt 1 s, protože po dlouhé mezeře by první měření smělo
  skočit libovolně; podlaha 20 ms, protože nulový limit filtr bere jako vypnutý.
- **Kurz má vlastní limit:** grid je kotvený ve světě, otočení o dθ posune obsah o `R·dθ`.
  *(Večer změřeno, že korekce kurzu z koridoru jsou max 2° a skoky z 19. 9. otočení nebyly —
  limit kurzu je pojistka na dlouhou mezeru bez koridoru, ne oprava.)*

**Důsledky:** `MeasurementDiagMsg` verze 3 (`RInflation`, `StepLimited`); `ARBot.Analyze
corridorstd --slew=` (blok 4) pro volbu hodnoty z dat. **Hodnota zvolena večer 21. 9. z Kola 3b/4:
`corridorslew=0.5`, `corridorheadingslew=3`** (v `pi-provoz.cfg`; výchozí v registru zůstává 0).
Proč 0,5 a ne 0,3 nebo 1,0: 0,5 m/s je největší hodnota, při které v obou záznamech nezbyde
kalibrovaný krok nad 0,3 m (1,0 nechá v Kole 4 23 kroků do 0,46 m), a menší hodnoty už jen
prodražují drift (p50 odchylky 0,21 → 0,37 → 0,69 m). Proč 3 °/s, když data limit kurzu
nepotřebují: po dlouhé mezeře bez koridoru naroste `P` kurzu a jedno měření s inovací 22° by
udělalo ~9° (> tolerance detektoru 5°); v replayi 3 °/s nestojí nic.
Limit se nevztahuje na `PoseJumpDetector` (jeho tolerance 0,5 m není argument: při skocích
z 19. 9. grid stejně nesmazal, viz `lok-skok-pozy-nedetekce`). *(1. 10. 2026 přeměřeno: grid
se při skocích **většinou mazal** — v Kole 3b u 14 ze 14, v Kole 4 u 8 z 10; díra pro snímky
s časem pozadu spolkla 3 mazání ze 31 a je opravená.)*
Detail: [map-correlation-localization.md](map-correlation-localization.md), „Limit kroku korekce".

### 2026-09-18 — Příčná brána koridoru (`MaxLateralDisagreementM`) zrušena bez náhrady

**Co:** Z `CorridorLocalizer`u zmizel strop na příčný nesouhlas s mapou (1,5 m) i zamítnutí
`CorridorFixReason.LateralDisagreement`. Hodnota enumu **zůstává** (`= 6`), protože
`RoadCorridorMsg.FixReason` je v `.rec` bajt a starší záznamy ji nesou. Parametr se **nezavádí**
do registru ani jako vypínatelná varianta.

**Proč:** Dotaz autora nad `20260917-160558.rec` („na kolik je ten práh?") odkryl, že brána
testovala **doslova tutéž veličinu** jako `EdgeAssociator` o pár řádků výš — `dLat =
corridor.Lateral − axis.Lateral` — jen pevným pravítkem v metrech místo χ² škálovaného kovariancí
pózy, a stála **až za ním**. Pořadí bylo „porovnej poctivě, pak zahoď podle konstanty".

Tři věci to dotvrdily:

- Nad tím záznamem zahazovala **81,8 %** cyklů, které dostaly hranu, při σ polohy z fúze
  **3,73 m** — tedy brána na **0,4 σ** vlastní nejistoty. Zamítala podle veličiny, kterou filtr
  právě nezná.
- Je to **tatáž vada**, jaká se u `MapCorrelator`u změřila 25. 8. 2026 (tvrdý `GateMode.Reject`
  dělal výsledek horší než nekorigovat vůbec): tvrdý strop na innovaci zahazuje právě ty velké
  korekce, které jsou potřeba, takže chyba pózy zůstane nad stropem **navždy** a hrana je němá.
  Velikost odchylky navíc už posuzuje `GateMode.Soft` ve fúzi — R se nafoukne, měření se
  nezahodí, póza se může po cyklech dotáhnout.
- **Neexistuje pro ni ani hodnota, která by byla jen pojistkou.** Rozsah `dLat` je omezený
  konstrukcí: `|corridor.Lateral| ≤ Width/2 + MaxOutsideCorridorM` a `|axis.Lateral| ≤
  MaxEdgeDistanceM = 8 m`, tedy ≲ 10 m. Práh „pro jistotu" na 8–10 m by byl **mrtvý kód**, práh
  níž řeže do živého. Proto zrušení, ne přenastavení.

**Alternativy, které padly:** (a) *zvednout na 5 m* — nechává špatnou otázku na místě, jen posouvá
útes, a při chybě GPS přes 5 m (autorova námitka) zahazuje dál; (b) *`corridormaxlat=` s defaultem
0 = vypnuto* pro A/B, jak to má `imuheadingstd` — zamítl autor („je to už překonané"), a proti
zvyklosti projektu to obstojí: `imuheadingstd=0` drží **měřený** bias, kdežto tady jde o odstranění
duplicitního testu, ne o nový provozní bod.

**Předpoklad, který to odemkl:** plán v [map-correlation-localization.md](map-correlation-localization.md)
žádal pořadí „azimut do **výběru** hrany → teprve pak rozvolnit bránu". Azimut tam je od
16. 9. 2026 (`EdgeAssociator`), takže podmínka byla splněna. Dřívější formulace „rozvolnit na
násobek σ pózy" se vyřídila sama: násobek σ pózy **je** ten χ².

**Důsledky:**

- Odemklo se i **učení šířky**: `widths.Add` stálo až za tou bránou, takže při póze mimo vozovku
  se estimátor nenaučil nic → `WidthNotTrusted` → hrana němá. Týž zámek, jaký se 15. 9. 2026
  odstraňoval o patro níž.
- Na póze **nezávislé** pojistky zůstávají beze změny: `MaxOutsideCorridorM`, šířkové brány, veto
  azimutu a odstup druhého kandidáta v přiřazení.
- `ARBot.Analyze corridor` tiskne „nad bývalou branou 1,5 m" jako **srovnávací** číslo a nad
  staršími záznamy hlásí, kolik cyklů brána skutečně zahodila.
- ⚠️ **Na zařízení to neběželo** a nad `20260917-160558.rec` to **přeměřené není** (autor záznam
  nemá po ruce). Ověřeno buildem a testy (1 577 / 140 / 115).

**Odkazy:** `Src/ARBot.Common/Localization/CorridorLocalizer.cs` (komentář u místa, kde brána
stála), `CorridorLocalizerConfig.cs`, `Src/ARBot.Analyze/CorridorReport.cs`,
`CorridorWidthTrustTests` / `CorridorLocalizerTests` / `CorridorDeweightTests`,
[map-correlation-localization.md](map-correlation-localization.md).

### 2026-09-17 — Registr úkolů jako jediný zdroj stavu; stránka „Čím si projekt prošel" je generovaná a má JavaScript

**Co:** Úkoly, nálezy a jejich stav se vedou v **jednom strukturovaném zdroji** `doc/ukoly.yaml`
(hierarchie Oblast → Téma → Kroky, závislosti „čeká na" jen mezi tématy). Z něj generátor
`tools/ukoly.cs` vyrábí `doc/ukoly.md` (pracovní checklist) a `web/pages/historie.html`
(veřejná stránka). Sekce „Otevřené úkoly" v doménových dokumentech **stav nevedou**, jen
odkazují na id. Stav **`v-kodu`** („hotové v kódu, na zařízení neběželo") je samostatný stav.

**Proč:** Na dotaz autora „máme někde přehledný soupis úkolů?" byla odpověď ne — úkoly ležely na
pěti místech (sekce v ~15 dokumentech, DevLog, checkboxy plánů, decisions, ⚠️ v `CLAUDE.md`)
a nikde nešlo vyčíst ani „co je dnes otevřené", ani „kdy se to našlo a kdy vyřešilo". Nejčastější
stav v projektu, *hotové v kódu ale neověřené na HW*, nebyl vidět nikde jako seznam. Zdroj píše
asistent, autor čte výstupy — proto YAML, ne Markdown (parser Markdownu s metadaty je křehký).
Výstupy se commitují (autor chce checklist vidět bez spouštění čehokoli), aktuálnost hlídá CI.

**Rekonstrukce od 23. 6. 2026** (rozhodnutí autora): z DevLogu po devíti obdobích paralelně,
sloučeno a odduplikováno; 180 témat k 17. 9. 2026. Starší verze robota do registru nepatří.

**JavaScript na webu:** web je jinak záměrně bez JS, ale autor rozhodl, že stránka se stovkou
karet bez filtru podle stavu a hledání v textu není použitelná. Skript je inline, ~25 řádků,
progresivní (bez JS zůstane celý obsah a legenda s počty).

**Důsledky:** nový nález nebo změna stavu = záznam v `ukoly.yaml` + `dotnet run tools/ukoly.cs`
(pravidlo v `CLAUDE.md`); DevLog u tématu uvádí jeho id. Menu webu je teď na 19 místech
(18 stránek + generátor). Plán a schéma: [plan-ukoly.md](plan-ukoly.md).

### 2026-09-13 — T265 se odpojí NATRVALO: dělá víc potíží než užitku

**Co:** Autor rozhodl 13. 9. 2026 večer, že se **T265 z robota odpojí natrvalo**.

**Proč:** Za jediné odpoledne se ukázalo, že je to nejporuchovější kus vizuální sestavy:

- Po prohození USB portů se dostala do stavu „připojí se, ale **nedává pózu**" (zpackaný boot),
  z něhož se nedostala ani restartem služby. Její vlastní hardware reset selhal na
  `failed to set power state`.
- **Fyzický replug ji spravil jen na ~1,5 hodiny**, pak totéž znovu.
- Recyklace sdíleného kontextu (léčba, která na D435 zabírá 8× z 8) jí **nepomáhá**, a protože
  kontext sdílejí všechny kamery, **stahovala s sebou i obě zdravé D435** — než se doplnilo
  vzdávání, bylo to 24 zotavení za hodinu, tedy robot dolů každé dvě minuty.
- Historicky k ní patří i SIGSEGV v `tm_boot` (3. 9. 2026) a skok `CLEAR_HALT` z 1 na ~72 po
  jejím přidání — byla tedy hlavním podezřelým i u výpadků D435.
  ❌ **To poslední se 14. 9. 2026 měřením VYVRÁTILO** a rozhodnutí na tom nestojí: bez T265 je
  `CLEAR_HALT` **stejný** (7,39 → 7,10–7,85 za minutu) a zamrzání streamu D435 taky
  (3,4 → 3,6–4,2 za hodinu). Důvody výš (nedává pózu, replug vydrží 1,5 h, stahuje s sebou
  zdravé D435) platí dál — odpojit ji byla správná volba, jen **výpadky D435 to nevyléčilo**.

**Co se tím ztrácí:** druhá reference úhlové rychlosti ve fúzi (napojená 6. 9. 2026). Není to
absolutní kurz — ten z ní nikdy nevznikl —, takže hlavní referencí zůstává VN100 + gyro a
`GPS/heading`. Ztráta je tedy menší, než jak dlouho se na napojení pracovalo.

**Důsledky / ✅ ověřeno 14. 9. 2026:** výpadky D435 **neklesly** — hypotéza `CLEAR_HALT`
z [hardware.md](hardware.md) padla a podezření se přesunulo na **fyzický port `2-1.3`**
(12 tvrdých záseků z 12, ať na něm visí kterákoli kamera). Kód zůstal: `T265TrackingCamera`
i její zapojení do zotavení se nemazaly, jen tam kamera není.
⚠️ **Vedlejší účinek, se kterým se nepočítalo:** runtime ji proto hledá dál ~1×/s a zapisuje
7 829 chybových řádků za 168 minut, přes sdílený zámek `RealSenseShared.Query`. Zotavení to
nespouští, ale za úklid to stojí.

**Odkazy:** [hardware.md](hardware.md), [plan-drive-hold.md](plan-drive-hold.md),
[devlog.md](devlog.md) 13. 9. 2026.


### 2026-09-12 — Mise `magcal` registr 23 před měřením VYMAŽE (a po nedokončení vrátí), neskládá

**Co:** `MagCalMission` si na začátku zapíše do registru 23 jednotkovou kompenzaci — **jen do
RAM**, bez `SaveToFlash()` — a při ukončení bez zápisu ji zase **vrátí**. Když registr 23 nejde
přečíst ani vymazat, mise **nezačne** (`MagCalPhase.NotCleared`). Alternativa „nechat registr být
a výsledek s ním **složit**" (`C_nová = C₁·C₀`, `b_nová = b₀ + C₀⁻¹·b₁`) se **zamítla**.

**Proč vůbec:** 12. 9. 2026 se změřilo, že `UncompMag` v binárním výstupu VN100 je **taky
kompenzovaný** — `MagnetometerRaw` a `Magnetometer` jsou v záznamu bit po bitu shodné
(22 445 vzorků, `max |raw − comp| = 0` G). Mise tedy sbírala **už zkompenzované** pole a její
proložení nebylo kalibrace, ale **reziduum**; zapsat ho zpátky do registru 23 by tam dosavadní
dobrou kalibraci přepsalo maticí blízkou jednotkové, tedy **smazalo**. Návrh s tím počítal jako
se záložní větví (`plan-vn100-kalibrace.md`, Task 3) pro případ, že by `UncompMag` v DLL nebyl —
je v DLL, ale nedělá to, co ICD slibuje, takže platí ta záložní větev.

**Proč mazání a ne skládání:** skládání potřebuje znát přesně konvenci registru 23 **a** rámcovou
transformaci `T` mezi fitem a registrem (fit běží až za registrem 26 a za převodem FRD→FLU).
**Ten rámec už jednou kousl** — bias v X a Y měl obrácené znaménko, takže se offset *přičítal*
(0,22 G vodorovně, víc než vodorovná složka pole). Mazání tuhle třídu chyby nemá vůbec a navíc
odpovídá tomu, jak se postupovalo ručně 10./11. 9. 2026.

**Důsledky:**

- **Jen do RAM.** Ve flash původní kalibrace zůstává, takže výpadek napájení ji sám vrátí —
  pojistka zadarmo pro případ, že mise nedoběhne. Totéž platí pro návrat.
- **Návrat při nedokončení.** Bez něj by nedokončená mise — a **přesně to se v poli 10. 9. stalo
  dvakrát** — nechala robota jezdit bez kalibrace až do restartu senzoru, tedy ve stavu, který
  6. 9. dělal chybu kurzu ±25°. Po úspěšném zápisu se nevrací nic, a to i když pak selže flash:
  zahodit novou kalibraci kvůli neúspěšnému uložení by bylo horší než ji mít jen do vypnutí.
- **Raději stát než měřit naslepo.** Nečitelný nebo nevymazatelný registr 23 misi zastaví stejně
  jako nečitelný registr 21. Pořadí v `StartMission` je proto takové, že se registr 23 řeší
  **před** zapnutím palubní HSI — po neúspěchu není co uklízet.
- **Trvalý zisk pro offline padá.** Re-fit ze záznamu (`ARBot.Analyze magcal`) je absolutní
  kalibrace **jen** u záznamu z mise `magcal`, ne z kteréhokoli běhu. Hláška v reportu, která
  tvrdila opak, je opravená.
- ⚠️ **Na senzoru to neběželo** — odsimulované přes `VirtualMagCalControl`.

**Odkazy:** `Src/ARBot.Common/Missions/MagCalMission.cs`, `MagCalPhase.cs`, `MissionSeams.cs`,
`Src/ARBot.Analyze/MagCalReport.cs`, [imu-and-frames.md](imu-and-frames.md) (sekce
„Po kalibraci (12. 9. 2026)", bod 6), [plan-vn100-kalibrace.md](plan-vn100-kalibrace.md).

### 2026-09-11 — Vzorec registru 23 je ZMĚŘENÝ i DOLOŽENÝ ICD: `C·(m − b)`, `B` se zapisuje přímo

**Co:** Konvence registru 23 se přestala brát z výkladu a **změřila se na senzoru**. VN aplikuje
`C·(m − b)`, tedy **tentýž vzorec** jako náš `MagCalResult.Apply`, a `B` se zapisuje **přímo**.
Kód se tím nezměnil — přibyly testy (`MagCalVnBiasTests`), které tu konvenci drží, a dokumentace,
která říká, čím je podložená.

✅ **Nezávisle potvrzeno z ICD** (autor, VN100 ICD v3.1.0.0 / ICD10005-R1, lokálně
v `doc/Vectornav/`): `CalibratedMag = C * (MeasuredMag − B)`, kde `C` je násobící matice 3×3
a `B` bias. **Měření a dokument se shodují** — což je ta nejlepší možná kombinace, protože každý
z nich sám se dal vyložit špatně.

**Proč se to vůbec měřilo:** při nasazování kalibrace na robota hlásil registr 27 po zápisu
`|B|` = 0,59 G místo očekávaných 0,40 G. To vypadalo na obrácené znaménko biasu.

**Jak se měřilo:** do registru 23 se posílají známé hodnoty a sleduje se posun `VNRRG,54`;
každé měření **tři opakování proložená identitou**, aby se vyrušil drift prostředí.

| zapsáno | naměřený posun | odpovídá |
|---|---|---|
| `C = I`, `b = (0,2; 0; 0)` | **+0,199 G** v X | `−R·C·b` |
| `C = I`, `b = (0; 0,2; 0)` | **−0,202 G** v Y | `−R·C·b` |
| `C[1,1] = 1,5`, `b = 0` | Y × **1,518** | `C` |
| `C[1,1] = 1,5`, `b = (0; 0,2; 0)` | **−0,304 G** v Y | `−C·b` (−0,30), ne `−b` (−0,20) |

**⚠️ Dvě pasti, obě zažité — a obojí stálo zbytečný zápis do senzoru:**
1. **Jedna osa nestačí.** Znaménko posunu se liší podle osy, protože mezi kompenzací a výstupem
   leží **reference frame rotation (registr 26)**, u nás `diag(−1, 1, −1)`. Z osy X samotné vyjde
   „VN bias přičítá", což je opak pravdy — a vede to k „opravě" správného kódu na `−C·B`.
   **Přesně to se stalo**, než přišlo měření v ose Y.
2. **Jednotková matice nerozliší `C·m − b` od `C·(m − b)`**, protože při `C = I` jsou to tytéž
   vzorce. Rozhodlo teprve měření s `C[1,1] = 1,5`.

**Další nálezy z toho měření:**
- ⚠️⚠️ **Registr 54 nedává surové pole — a je to v ROZPORU s ICD.** ICD ho uvádí jako
  *nekompenzovaná* měření (proti registru **20 — Compensated IMU**, který je kompenzovaný).
  **Na našem senzoru se ale mění podle registru 23 stejně jako registr 20** — změřeno **dvakrát
  nezávisle**, naposledy přímým srovnáním obou registrů v jednom běhu:

  | registr 23 | registr 20 (X) | registr 54 (X) |
  |---|---|---|
  | identita | 0,1735 / 0,1630 | 0,1641 / 0,1651 |
  | bias `(0,3; 0; 0)` | 0,4630 / 0,4640 | 0,4630 / 0,4630 |

  Posun je u obou **+0,30 G**, tedy oba kompenzaci aplikují. **Surové pole se ze senzoru dostane
  jedině tak, že se do registru 23 dočasně zapíše identita.** Rozpor není vysvětlený; může jít
  o firmware, nebo o to, že „uncompensated" v ICD znamená *bez tovární/teplotní* kompenzace, ne
  bez registru 23. **Do vysvětlení se drž měření.** SDK v repu si v tom mimochodem protiřečí samo:
  `Registers.hpp` pojmenovává pole `uncompMagX/Y/Z`, ale souhrn registru 54 nad nimi říká
  *„Provides the **calibrated** IMU measurements including barometric pressure"*.
- ⚠️ **Dvě čtení magnetometru se smí porovnávat jen z téhož okamžiku.** První (chybný) výklad
  vznikl porovnáním registrů 27 a 54 s odstupem minut; uvnitř budovy se pole mění o desetiny
  gaussu (`|B|` surové 0,465 → 0,587 G za pár minut na stojícím robotu).
- ⚠️ **Kalibraci nelze ověřit uvnitř budovy** — z téhož důvodu. Jediný test je kurz proti GPS
  venku po projeté smyčce.
- ⚠️ **End-to-end test v simulaci tuhle třídu vady chytit NEMŮŽE**, ačkoli se o něm psalo jako
  o „jediné kontrole, která chytí obrácenou inverzi": kontroluje `r.B` proti vloženému železu,
  tedy náš fit, ale `VirtualMagCalControl` registr 23 jen **uloží do paměti a nikdy ho neaplikuje**
  na vyráběné pole. Smyčka fit → registr → senzor → pole tam uzavřená není.

✅ **RÁMEC ZMĚŘEN A OPRAVEN (téhož dne, po dotazu „jak ověřit kalibraci").** Byla to skutečná
vada, ne teoretická: **bias se do registru zapisoval ve špatném rámci**. Registr 23 se aplikuje
**před** registrem 26, kdežto fit běží nad `MagnetometerRaw`, tedy **po** něm i po převodu FRD→FLU
v driveru. Mezi oběma rámci leží `diag(−1, −1, +1)`.

Změřeno čistým biasem `+0,25` v jednotlivých osách registru 23 (posun výstupu v registru 20, tři
opakování proložená identitou):

| bias v registru 23 | posun výstupu | křížové členy |
|---|---|---|
| X `+0,25` | X **+0,251** | < 0,002 G |
| Y `+0,25` | Y **−0,250** | < 0,002 G |
| Z `+0,25` | Z **+0,249** | < 0,002 G |

Odvození z kódu (registr 26 `diag(−1, 1, −1)` × `FrdToFlu` `diag(1, −1, −1)`) dá **tutéž**
diagonálu. `ToVnwrg23()` proto nově počítá `C_s = T·C·T` a `b_s = T·B`; ověřeno numericky, že
kompenzace v čidle pak dá **na 0,0** totéž co `Apply`.

⚠️ **Dopad byl vážný:** bez toho má bias v X a Y **obrácené znaménko**, tedy hard-iron offset se
**přičítá místo odečítání** — u této kalibrace o **0,22 G vodorovně**, víc než vodorovná složka
zemského pole (~0,20 G). Kompas by přestal reagovat na otáčení. **V tomto stavu byla kalibrace
několik hodin nasazená na robotu**, než se rámec změřil; opravená je zapsaná včetně flash.
Hlídá to `MagCalVnBiasTests`.

⚠️ **Platí to pro NÁŠ registr 26.** Jiná montáž čidla = jiná transformace.

**⚠️ Otevřené a NALÉHAVÉ — je `UncompMag` v BINÁRNÍM výstupu taky kompenzovaný?** Na tom stojí
celá offline kalibrace: `IMUState.MagnetometerRaw` se plní z `UncompMag` binárního paketu a fit
nad ním předpokládá **surová** data (jinak by to byla korekce korekce — přesně ta past, kvůli
které se surové pole do `IMUState` zavádělo). Do 11. 9. 2026 to nevadilo, protože registr 23 byl
**prázdný**; od teď v něm kalibrace je, takže **příští `mission=magcal` může běžet nad už
kompenzovanými daty**. Měří se to levně: krátký záznam a porovnání `Magnetometer` proti
`MagnetometerRaw` — liší-li se o naši kalibraci, je `UncompMag` surový a je to v pořádku; jsou-li
shodné, musí se před kalibrací registr 23 vymazat.

**Otevřené a NEZMĚŘENÉ — v jakém rámci je `B`:** registr 23 se aplikuje v rámci senzoru, tedy
**před** registrem 26, kdežto náš fit běží nad `IMUState.MagnetometerRaw`, které už prošlo
registrem 26 i převodem FRD→FLU v driveru. Kdyby `UncompMag` bylo rotované, musel by se bias
(a mimodiagonální členy `C`) do senzorového rámce převést — u našeho `diag(−1, 1, −1)` to znamená
negaci dvou os. **Pozná se to jedině měřením kurzu proti GPS venku.** Do té doby se zapisuje `B`
přímo, tedy tak, jak se to dělalo dosud.

**Odkazy:** `MagCalResult.ToVnwrg23`, `MagCalVnBiasTests`,
[plan-vn100-kalibrace.md](plan-vn100-kalibrace.md), [devlog.md](devlog.md) 11. 9. 2026.

### 2026-09-11 — Výpadky kamer: nejdřív změřit, teprve pak sahat na backend nebo verzi

**Co:** Do vyjasnění dvou měření u robota (`lsusb -t`; běh bez T265 se sledováním `CLEAR_HALT`)
se **nemění ani librealsense backend (RSUSB → kernel V4L2), ani verze SDK**. Obojí zůstává tak,
jak je: 2.53.1, RSUSB.

**Proč:** Rešerše 11. 9. 2026 našla, že oba ty zásahy mají špatný poměr cena/informace, dokud
se neví, co poruchu spouští.
- **Verze nevyřeší nic** — táž porucha se v librealsense táhne napříč 2.35–2.50 a reportér
  [#9191](https://github.com/IntelRealSense/librealsense/issues/9191) prošel 2.38.1 → 2.45.0 bez
  efektu. Nahoru navíc nelze (2.54.1 T265 vyhazuje), dolů na 2.50 by znamenalo obětovat tři roky
  oprav D435 za razítko „validováno" na EOL kameře.
- **Backend stojí kernel patching**, které je na 5.x/6.x notoricky rozbité, a na Armbianu
  s Rockchip kernelem to bude horší. Intel sice kernel driver pro multi-cam doporučuje
  ([#9157](https://github.com/IntelRealSense/librealsense/issues/9157)), ale **není to doložená
  léčba téhle poruchy** — je to obecné doporučení.
- Proti tomu stojí měření, které **už máme** a dosud se nevyužilo: `CLEAR_HALT` vyskočí
  **z 1 na ~72** po přidání T265 (1. 9. 2026, POSTUP.md), a `USBDEVFS_CLEAR_HALT` je právě dmesg
  podpis poruchy z #9191/#5412. Dva testy, které to potvrdí nebo vyvrátí, stojí jeden běh a jeden
  příkaz — a jsou o tři řády levnější než přestavba backendu.

**Důsledky:**
- U robota se tyhle dva testy dělají **jako první**, před vším ostatním.
- Padl přitom omyl, na kterém rozhodování dosud stálo: **T265 na volbě backendu nevisí** (není
  UVC zařízení, jde přes `src/tm2` nad libusb v obou backendech), takže přechod na kernel backend
  ji nebere. Kdyby se pro něj někdy rozhodlo, tohle už není překážka.
- ⚠️ Když se potvrdí, že za to může souběh s T265, posouvá se otázka jinam: co nám ta kamera dává
  (relativní yaw jako úhlovou rychlost) proti tomu, že je EOL, ve 2.53.1 nevalidovaná a je třetím
  zařízením na sběrnici. Do 6. 9. 2026 přitom nebyla vůbec napojená a nikdo to nepoznal.

**Odkazy:** [hardware.md](hardware.md#výpadky-kamer-za-provozu--rozbor-11-9-2026-neověřeno-na-hw),
[build-and-platforms.md](build-and-platforms.md), [OrangePi5Ultra/POSTUP.md](../OrangePi5Ultra/POSTUP.md),
[devlog.md](devlog.md) 11. 9. 2026.

### 2026-09-10 — Kalibrace magnetometru: rozptyl sklonu NENÍ brána, jen diagnostika

**Co:** `MagCalCollector.Usable` a verdikt už **nezahrnují** `sd(sklonu)` (práh 0,5°). Číslo se
dál počítá, nese ve `MagCalMsg` a ukazuje na stránce i v reportu, ale kalibraci neshodí. Stejné
pravidlo drží offline verdikt v `ARBot.Analyze magcal`. Konstanta `MaxSdInclinationDeg` zůstává
pro syntetické testy a jako měřítko.

**Proč:** Druhý výjezd 10. 9. 2026 (`records/test/20260910-170809.rec`) dovezl kalibraci, která
prošla **všemi** ostatními bránami — pokrytí kompletní, podmíněnost 135, `sd(|B|)` 2 mG, shoda
půlek v kurzu 0,63°, koule 2,9 mG (pole konzistentní) — a shodil ji **jen** rozptyl sklonu 2,09°.
Rozbor ukázal, že to číslo **měří akcelerometr, ne magnetometr**: sklon se sklápí surovým
zrychlením, které při otáčení robotem rukou nese dynamiku (rozptyl 1,1° u klidných vzorků,
4,2° při `|acc|` 5–10 % mimo klid), **podlaha v úplném klidu je 0,42–0,46°** (šum magnetometru
sám dává ~0,23°), a akcelerometr má **bias 0,27 m/s² v ose Z**, který při náklonu 30–40° natočí
svislici o ~1°. Práh 0,5° tedy nenechával místo ani pro náklon, ani pro pohyb — tedy pro nic
z toho, co kalibrace vyžaduje. Alternativy: (a) počítat sklon jen z klidných vzorků a zvednout
práh na ~1,5° — dál by to stálo na vadném akcelerometru; (b) nechat — plná kalibrace by na tomto
robotu neprošla nikdy. Autor zvolil vyřazení.

**Důsledky:**
- Kvalitu drží `sd(|B|)` (5 mG), koule (pole se během měření neměnilo) a v reportu shoda půlek.
  Kalibrace z 10. 9. odpoledne je podle nových pravidel **POUZITELNÁ** (report to říká; v záznamu
  zůstává historický verdikt z pole „NEPOUZITELNE").
- ⚠️ **Slabé místo, které sklon částečně hlídal, zůstává nehlídané: složka `z`.** Půlky dat se
  v kurzu shodnou, ale v `z` ne (`b_z` 0,063 vs 0,018 G, `C[2,2]` 0,979 vs 1,076). Návrh je
  přidat do verdiktu shodu půlek v `z`; zatím jen v reportu.
- ⚠️ Kalibrace **akcelerometru** (registr 25) by prahem 0,5° stejně neprošla — odstraní bias,
  ne dynamiku otáčení rukou ani podlahu 0,45°. Je to samostatný úkol, viz
  [imu-and-frames.md](imu-and-frames.md).

**Odkazy:** [plan-vn100-kalibrace.md](plan-vn100-kalibrace.md#fáze-1c--co-našel-druhý-výjezd-10-9-2026-odpoledne-20260910-170809rec),
`MagCalCollector.Usable`, `MagCalThresholds.MaxSdInclinationDeg`, test
`HlucnyAkcelerometr_NeshodiKalibraci_SklonNeniBrana`.

### 2026-09-10 — Kalibrace magnetometru: nabízí se i zápis SAMOTNÉHO tvrdého železa

**Co:** Vedle plné kalibrace umí mise `magcal` zapsat do registru 23 i výsledek proložení
**samotné koule**, tedy jen tvrdé železo (`WriteHardIronOnly`, `POST /magcal/writehardiron`).
Tlačítko se na stránce ukazuje **jen když plná kalibrace nejde**.

**Proč:** První výjezd (10. 9. 2026) skončil tak, že obsluha po dlouhém otáčení neodvezla
z pole **nic** — a stránka jí u toho radila „otáčej dál", což byla jediná věc, která pomoct
nemohla. Koule se určí z podstatně užšího pásma dat než elipsoida (při náklonu 2,9° je
podmíněnost 144 proti 1,89 × 10⁴), takže obvykle vyjde i tam, kde plná kalibrace ne.

**Důsledky:**
- ⚠️ **Je to půlka práce a musí to tak i vypadat.** Změřeno, kolik tvrdého železa se odstraní:
  100 % bez měkkého, 92 % při mírném, **80 %** při tom z referenčního exportu, ale jen **38 %**
  při patologickém (1,5/1,0/0,8) — odhad středu je sám vychýlený neopraveným měkkým železem.
  Text tlačítka i potvrzovací dialog proto říkají „chyba kurzu se zmenší, ale nezmizí".
- **Bezpečnostní brána se NEZESLABILA** — držené nouzové zastavení platí pro obě cesty a čte se
  ze společné metody, aby se nemohly rozejít. Zeslabila se jen brána na *kvalitu dat*.
- Vzniká tím druhá cesta, jak si přepsat kalibraci v senzoru včetně flash. Vědomě: alternativa
  je vracet se z pole s prázdnou.

**Odkazy:** [plan-vn100-kalibrace.md](plan-vn100-kalibrace.md#fáze-1b--co-našel-první-výjezd-10-9-2026),
`MagCalFit.TryFitSphere`, `MagCalMission.WriteHardIronOnly`.


### 2026-09-10 — Pokrytí kalibrace se klíčuje SMĚREM náklonu, ne jeho velikostí

**Co:** `MagCalCoverage` má nově pevných **5 řádků** (rovina + čtyři směry podložení). Velikost
odklonu z klíče skupiny **zmizela**; hlídá ji jen práh `MinTiltDeg` a ukazuje se zvlášť jako
`CurrentTiltDeg`.

**Proč:** Klíčování velikostí po 10° předpokládá, že obsluha náklon udrží. Nedrží — robot se
naklání **rukou**, takže 22° a 34° spadly do různých skupin, každá pokrytá z půlky, a žádná
nedosáhla poloviny azimutů. V poli se to projevilo tak, že hláška o náklonech zmizela a přesto
se nic nehnulo.

**Důsledky:**
- Brána **neslábne, naopak**: dřív daly dvě velikosti na tutéž stranu tři skupiny a `Complete`
  blokoval až `HasOppositeTilts`; dnes se na tři skupiny jednostranným nakláněním nedostane.
- Pevný počet řádků je zároveň to, co jde nakreslit — mřížka na stránce je **tatáž struktura**,
  ze které se počítá kritérium, ne druhý seznam.
- Sektory jsou posunuté o půl šířky, aby osy robota ležely v jejich středu (s hranicí na 0° by
  se podložení přesně zepředu rozpadlo mezi dva sektory).

**Odkazy:** [plan-vn100-kalibrace.md](plan-vn100-kalibrace.md#vada-2-koše-se-klíčovaly-velikostí-odklonu),
`MagCalCoverage.Radek`.


### 2026-09-10 — Mapa pokrytí je 24 × 5 poloh robota, ne Mercator koule

**Co:** V misi `magcal` se místo půdorysu kreslí mřížka: řádek = poloha robota, sloupec =
azimutový koš po 15°, barva podle počtu vzorků, modrý rámeček = kde robot právě je.

**Proč:** Původní nápad byl Mercator mapa směru pole (24 × N košů) s bodem aktuální orientace.
Neprošel fyzikou: pole má u nás sklon ~66°, takže rovinná rotace objede **jedinou rovnoběžku**
a náklon ji rozvlní o ±θ. Při náklonech do 30° je dosažitelná jen asi **pětina koule** — mapa by
byla trvale ze čtyř pětin červená a hnala obsluhu za pokrytím, které získat nejde a které
kritérium ani nechce (rovina + ±20° dá podmíněnost 434).

**Důsledky:**
- Druhá osa je **pět poloh robota**, ne dalších 24 košů. Odpovídá tomu, co obsluha fyzicky dělá.
- Půdorys a přepínač vrstev se během mise skrývají — robot stojí, takže půdorys neříká nic a na
  telefonu by mapu pokrytí odsunul pod okraj obrazovky.

**Odkazy:** [plan-vn100-kalibrace.md](plan-vn100-kalibrace.md#vada-3-obsluha-neviděla-kam-robota-natočit).



### 2026-09-08 — Vyhlazování dráhy posuzuje ČAS a ověřuje RAMPU (`smooth=`)

**Co:** `LocalPathPlanner.StringPull` přijme zkratku, jen když (a) se pod rychlostní obálku vejde
**rampa, kterou regulátor odjede** (drží strop vjezdového uzlu, dobrzdí na strop výjezdového)
a (b) to **nezhorší jízdní čas** proti jemnému dělení. Zároveň se strop uzlu mění z „minimum obálky
přes obě sousední úsečky" na „obálka **v tom uzlu**". `smooth=passable` vrátí původní pravidlo
i původní stropy (pro A/B); **únik** (`EscapingBlocked`) je na původním pravidle vždy.

**Proč:** A\* optimalizuje čas, ale vyhlazování posuzovalo zkratku jen podle tvrdého
`d ≥ SafeDist` (`SegmentPassable` → `Passable()`), tedy optimalizovalo **délku**. Zahodilo tím
odstup, který cena koupila. Změřeno: se širokou rampou šel A\* objížďkou 4,59 m místo 2,80
a **výstupem byla stejně přímka** s odstupem na mezi průjezdnosti — na geometrii výsledné dráhy
cenová funkce vůbec nepůsobila.

**Proč porovnání času (a ne „slučuj jen stejné rychlosti", jak zněl původní návrh):** nezavádí to
práh, který by se musel ladit, je to táž veličina, kterou počítá A\*, a připouští to zkratku, která
je kousek pomalejší, ale výrazně kratší — což *je* rychlejší cesta. Kritérium se ale musí testovat
**na zkratce**, ne na nahrazovaných buňkách: na objížďce mají všechny buňky plnou rychlost, takže
pravidlo „stejná rychlost" by ji sloučilo do té samé přímky kolem skvrny.

**Proč rampa, a ne konstantní rychlost přes úsek:** první verze počítala čas zkratky pesimisticky
jako `délka / min(v)` — což bylo *přesné* pro tehdejší stropy (uzel nesl minimum přes okno, takže
se úsek celý jel nejhorší rychlostí), ale znamenalo to, že se rychlost po úseku nesmí měnit vůbec.
Jízda **kolmo** k překážce (kde `VClosing` klesá s každou buňkou) pak dala **17 uzlů na 0,75 m**,
tedy návrat ke schodům z A\*. Musela se proto zavést tolerance 5 % — magická konstanta. Rampa ji
odstranila úplně: tam, kde obálka *je* brzdná křivka, vyjde rampa přesně jako jemné dělení
a slučuje se bez jakéhokoli prahu (0,75 m dá **4 uzly**).

**Cena té změny je jiný bezpečnostní argument.** Do 8. 9. platilo „každý vzorek zastropuje aspoň
jeden uzel" (konstrukcí). Nově platí „plánovač ověřil, že se rampa vejde pod obálku", což navíc
předpokládá, že plánovač brzdí konzervativněji než regulátor (`MaxDecceleration` 0,5 proti
akceleraci profilu 1,0). Obě poloviny jsou **pár** — proto `smooth=passable` a únik drží obojí
staré. Hlídá to `Vyhlazovani_PredpovezenaRampa_NikdeNeprekrociObalku`, který počítá odstup
i přibližování nezávisle z pole vzdáleností a bez té kontroly padá. **`PathResult` se přitom měnit
nemusel** — rampa vzniká z už existující mechaniky (`Speed` → `VLimit` → `Dist2Speed`).

**Brzdný zákon patří do `IMotionProfile` — přibyla metoda `Dist2MaxSpeed(dist, endSpeed)`**
(*na dotaz autora*). Vrací nejvyšší rychlost ve vzdálenosti `dist` před bodem, kde má být
`endSpeed`. Týž vzorec se do té doby opisoval na třech místech (zpětný průchod v `PathPlanner`u,
rychlostní obálka lokálního plánovače, předpověď rampy) a plánovač si kvůli tomu modeloval brzdění
sám. Profil je navíc **tatáž instance** jako v `PathPlanner`u (`ARBotRuntime` ji vyrobí jednou).
Čas rampy se integruje **přes vzorky**, ne uzavřeným vzorcem — ten by předpokládal konstantní
deceleraci, kterou `SqrtMotionProfile` nemá.

⚠️ **`Dist2Speed` na to není a je to past.** Není to průběh rychlosti po dráze, ale *jeden krok
regulátoru* (diskrétní lichoběžník, perioda 0,1 s, činitel 0,9, `startSpeed` = okamžitá rychlost
robotu), v nule vrací nulu; použitý jako `v(s)` rozpadl i volnou plochu na **41 uzlů** a
`RegulatorResult` je třída, takže alokoval na každý vzorek. Vztah obou metod je teď invariant
v `MotionProfileParityTests`: **dokud robot do místa vjíždí pod stropem, příkaz ho nepřekročí.**
Ten předpoklad není formalita — `Dist2Speed(0,05, v=0,4, v_e=0)` vrací **0,252** proti stropu 0,141,
protože z 0,4 m/s se na pěti centimetrech zastavit nedá a příkaz to nepředstírá.

✅ **`Speed2Dist` opraven na přesnou inverzi `Dist2MaxSpeed`** — *na dotaz autora* („ani jeden ze
vzorců mi nesedí", s odkazem na popis metody *„vzdálenost, na které robot zrychlí/zpomalí z v_s na
v_e při `Acceleration`"*). Počítal `(v_s − v_e)²/(2a)`, tedy dráhu rozjezdu z nuly na *rozdíl*
rychlostí; správně je `|v_s² − v_e²|/(2a)` pro lichoběžník a `|v_s² − v_e²|/a` pro
`SqrtMotionProfile` (jeho zákon `v = √(a·d)`). Stará hodnota seděla jen pro `v_e = 0`, u `Sqrt`
ani to. Metoda neměla produkční volání, pinnul ji jen charakterizační test — ten se změnil vědomě.
Přitom se opravila i **čerstvě přidaná `SqrtMotionProfile.Dist2MaxSpeed`**: `max(v_e, √(a·d))`
podráželo `v_e` jen podlahou místo posunutí křivky, správně je `√(v_e² + a·d)`. Obojí drží invariant
`Dist2MaxSpeed(Speed2Dist(v_s, v_e), v_e) == v_s`.

⚠️ **Obálka a profil mají každý svou konstantu decelerace** (`LocalPlannerConfig.MaxDeceleration`
proti `IMotionProfile.Acceleration`; dnes obě 0,50 z `Profile`, takže se nerozcházejí). Kdyby profil
brzdil pomaleji, obálka se poruší **i bez slučování** — `LocalPathPlanner` na to upozorní do `Trace`.
`VBrake`/`VClosing` zůstávají na konfiguraci, protože `LocalPlannerConfig` profil nezná.

**Past, která to málem shodila:** zbývající dráha v kontrole rampy se musí měřit **od středu
buňky**, ne ze spojitého parametru úsečky. Obálka je funkce odstupu *buňky*, rampa je spojitá;
při vzorkování po půl buňce se obě strany rozešly o 1–2 % a rovnoměrné zpomalování se nesloučilo
(14 uzlů na 0,75 m). **Nezavádět na to toleranci** — je to nekonzistence, ne šum.

**Proč bez `UnknownCostFactor` a bez otočení v referenci:** obojí je složka *plánovací* ceny
(preference), ne čas. `gScore` by referenci dalo zadarmo, ale nese je — a nafouknutá reference by
zkratky přes neznámo přijímala příliš ochotně. Cena otočení se místo toho přičítá zvlášť na obou
stranách, protože zkratka z prvního uzlu mívá jiný směr než první krok A\*.

**Proč zpětná brzdná obálka v referenci:** bez ní by reference tvrdila, že se smí jet naplno až do
buňky před skvrnou a tam skokem zpomalit — fyzikálně nemožné, takže by se zamítala i sloučení,
která nic nestojí.

**Důsledky (Release, x64):** na realistické scéně (koridor 3,8 m, osm skvrn 10×10 cm) `MinClearance`
0,403 → 0,492 m a rychlost u robota **0,050 → 0,488 m/s**, plánování 1,84 → **1,52 ms**; uzlů ale
5 → **19**. Test `Smerova_PodelOkrajeJedeRychlejiNezKolmo…` je pinnutý na `smooth=passable`, protože
zkouší model obálky, ne vyhlazování.

**⚠️ Co to neopravuje:** cena je nad `SafeDist + EdgeMarginM` = 0,55 m plochá, takže robot nepojede
středem širokého kanálu — to je jiná páka. A kolik z chování v terénu dělá vyhlazování a kolik
rozmazání gridu chybou kurzu, změřené pořád není. Na HW to neběželo.

**Odkazy:** [occupancy-and-local-planning.md](occupancy-and-local-planning.md),
[path-following.md](path-following.md), `Src/ARBot.Common/Occupancy/LocalPathPlanner.cs`,
`LocalPlannerConfig.cs`.

### 2026-09-06 — Fúze posuzuje kvalitu GPS fixu; sigma se násobí DOP
**Co:** `DefaultMeasurementMapper` propustí polohu z GPS jen přes bránu na **počet družic**
(`gpsminsat=`, výchozí 4) a **DOP** (`gpsmaxdop=`, výchozí 10), a sigmu polohy **násobí DOP**
(`gpsdopsigma=`, výchozí zapnuto). Neznámá hodnota (nula) branou **projde**.
**Proč:** do té změny brala fúze každý fix, u kterého `GPSState.IsFixed` řekl „ano", a vždy s toutéž
sigmou 1,5 m — počet družic a DOP zpráva nese, ale nikdo se na ně nedíval. Na robotu 6. 9. 2026 ujel
odhad polohy **~570 m jedním směrem** (~0,7 m/s), zatímco robot **stál**; že to netáhla predikce,
bylo poznat z nulové rychlosti ve stavu (`PredictState` posouvá polohu jen o `v·dt`). Mise Robotour
kritéria kvality dávno má (armování depa), takže fúze byla jediné místo bez nich.
**Proč zrovna takhle:** škálování sigmy je ta podstatná část — kvalita fixu je **spojitá** veličina
a DOP je přímo ten násobek, o který geometrie družic zhoršuje přesnost, takže slabý fix dostane
malou váhu sám od sebe. Brána má odstranit **nesmysl**, ne vybírat dobré fixy: zahodit GPS docela je
horší než jí dát malou váhu. Proto jsou prahy volné (4 družice = fyzikální minimum, DOP 10 = běžná
hranice „slabé/špatné"), ne přísné jako u armování mise.
**Důsledky:** verdikt počítá `PositionRejectReason` / `PositionStd` — **veřejné statické**, protože
totéž ukazuje webový náhled; dva výpočty téhož by se rozešly. Zahození jde do `Trace` (a tím do
záznamu) s limitem jedna hláška za 10 s. **Neověřeno na zařízení** — robot byl vypnutý, takže se
neví, co přijímač u těch 570 m hlásil; je možné, že fix vypadal dobře a příčina je jinde.
Odkazy: [ekf-fusion.md](ekf-fusion.md#kvalita-gps-fixu-brána-a-sigma-podle-dop-2026-09-06),
[configuration.md](configuration.md).

### 2026-09-06 — u-blox: `fixType` se převádí výslovně, ne přetypováním
**Co:** `uBloxGps.FixQualityFrom` mapuje u-bloxí `fixType` (UBX-NAV-PVT) na `GPSState.FixQuality`
tabulkou; do té doby se jen **přetypovávalo**.
**Proč:** ty dva výčty spolu nesouvisejí — `fixType` říká *způsob řešení*, `FixQuality` pochází
z NMEA GGA a říká *druh korekce*. Přetypování dopadalo přesně naopak, než mělo: **samotný mrtvý
odhad** (`fixType = 1`, bez družic) se tvářil jako platný `GpsFix` a fúze ho brala — a takové řešení
**ujíždí jedním směrem, i když robot stojí**; naopak **GNSS + mrtvý odhad** (`fixType = 4`, dobré
řešení) se mapovalo na `Rtk`, které `IsFixed` nepouští. A 2D fix se hlásil jako `DgpsFix`, co zní líp
než `GpsFix`.
**Důsledky:** 2D fix je `GpsFix`, 3D i kombinovaný s DR jsou `DgpsFix`, mrtvý odhad `Estimated`
(tedy neplatná poloha), neznámá hodnota `Invalid`. Hlídá `UBloxFixQualityTests`. Pozor: u-blox plní
`Hdop` hodnotou **PDOP** (prostorový, vždy ≥ HDOP), takže práh `gpsmaxdop=` je proti němu přísnější.
Odkazy: `Src/ARBot.HAL/Devices/GPS/uBlox/uBloxGps.cs`, [ekf-fusion.md](ekf-fusion.md).

### 2026-09-06 — Vypnutí zařízení ze stránky náhledu (`Power off`)
**Co:** `POST /poweroff` zastaví runtime a pak spustí příkaz z parametru `poweroffcmd=`
(výchozí `sudo /sbin/poweroff` na Linuxu, **prázdný na Windows**). Prázdná hodnota funkci vypíná
a tlačítko se na stránce vůbec neukáže.
**Proč (pokyn autora):** robot nemá klávesnici ani displej a vytáhnout mu napájení za běhu znamená
useknutý záznam a nedopsaný souborový systém. Pořadí je proto pevné: **nejdřív `Stop()`** (dojede
fronty, uzavře záznam, zastaví motory), teprve pak pokyn systému.
**Proč parametr, a ne konstanta:** liší se stroj od stroje (bezheslové sudo × polkit × zákaz), a jako
parametr je vidět ve výpisu účinné konfigurace. Platformní výchozí hodnota je precedens z `Profile`
(porty UART).
**Důsledky:** na rozdíl od `/stop` se odpověď posílá **až po pokusu**, aby se selhání (chybějící
sudo, zakázaný polkit) dozvěděla obsluha — robot, který na „vypnout" mlčky nic neudělá, je horší než
ten, který řekne proč. Tlačítko je fialové, ne červené: `Terminate` ukončí proces a systemd ho vrátí,
tohle vypne desku a robot sám nenaběhne. **Neověřeno na zařízení.**
Odkazy: [headless.md](headless.md#webový-náhled-webport), `SystemPower`.

### 2026-09-05 — Na zařízení běží systemd jednotka; restart je bezpečný, protože robot čeká na misi
**Co:** `ARBot.Headless` běží na Orange Pi jako služba `arbot` (`enabled`, start po bootu,
`Restart=always`, `RestartSec=5`). Jednotka, skript stínové kopie a nasazovací skript jsou v repu
(`deploy/`). **Mění to rozhodnutí ze 4. 9. 2026** („žádný systemd, žádná služba, žádný `Restart=`").
**Proč:** pokyn autora — „zapnu robota a na webu mu můžu dát příkaz, bez dalšího". Původní důvod
zákazu (robot, který se sám znovu rozjede, je horší než robot, který stojí) **nezanikl, jen ho drží
něco jiného**: bez zadané mise runtime nastartuje, rozjede senzory a **stojí**, dokud mu člověk misi
nevybere. Restartovaný proces se tedy nerozjede — a přesně proto je `Restart=always` přípustný.
Kdyby někdy přestalo platit, že se robot bez volby nerozjede, musí zmizet i ten restart.
**Důsledky:** `RestartPreventExitStatus=2 3` (vadná konfigurace ani druhá instance se restartem
nespraví) a `StartLimitBurst=5` za 5 minut, po kterých to systemd vzdá — **ověřeno v praxi**
5. 9. 2026, kdy po nativním pádu zůstala služba ve stavu `failed` místo smyčky. Milý vedlejší efekt:
`ExecStartPre` obnovuje stínovou kopii, takže **restart služby = nasazení nové verze**.
Odkazy: [headless.md](headless.md), [deploy/README.md](../deploy/README.md),
[plan-headless-provoz.md](plan-headless-provoz.md).

### 2026-09-05 — Misi lze vybrat z webu, ale jen při drženém nouzovém zastavení
**Co:** stránka náhledu nabízí výběr mise (`POST /mission`), když proces žádnou nemá. Projde jen
při **drženém nouzovém zastavení** a gate se vyhodnocuje **na serveru** (409), ne jen v prohlížeči.
Mlčící motor se počítá jako zákaz — bez čerstvé zprávy (do 3 s) se vybírat nedá. **Mění to
rozhodnutí ze 4. 9. 2026** („rozjet robota z webu nejde a nikdy nesmí jít; pak by heslo bylo nutné").
**Proč:** robot bez displeje musí umět dostat úkol od člověka, který u něj stojí. Přístup chrání
heslo k WiFi (rozhodnutí autora), a hlavně **web misi jen nastaví — nespustí**: robot se rozjede až
tím, že člověk stop uvolní. Ta asymetrie („nejhorší, co udělá cizí v síti, je že robota zastaví")
tedy zůstává, protože rozjezd pořád vyžaduje fyzický úkon u robota.
**Důsledky:** volba jde do `ParamStore` s novým původem `ParamOrigin.Runtime`, aby ji nesla účinná
konfigurace a tím i záznam (jinak by `.rec` tvrdil `mission=none`, i když se jelo). Seznam misí
bere stránka z registru, takže nevzniká druhý seznam. Bez mise se **nejezdí** — `none` není volba.
Odkazy: [headless.md](headless.md#výběr-mise-dvoufázový-běh), [configuration.md](configuration.md).

### 2026-09-05 — Bez zadané mise běží headless nadvakrát a fáze čekání se nenahrává
**Co:** bez `mission=` se volá `Start(Run)` dvakrát: nejdřív bez mise a **bez záznamu** (robot
stojí), po volbě mise znovu už s misí a se záznamem. Se zadanou `mission=` se nemění nic.
**Proč:** stav nouzového zastavení chodí jako `MotorStateBase`, tedy **zprávou ze stupně, který před
Runem neběží** — bez běžícího Runu by nebylo na čem postavit pojistku výše. Nenahrávat fázi čekání
je nutnost: záznam roste ~19 MB/s, takže deset minut čekání na úkol = ~11 GB. Vedlejší zisk je, že
jeden `.rec` odpovídá jedné misi.
**Důsledky:** `ARBotRuntime.NoRecord` (prázdný řetězec = „nenahrávej ani podle `record=`"; `null`
dál znamená „vezmi `record=`"). `Start` musel začít mise **nulovat**, jinak by po druhém startu
s jinou misí zůstala viset ta předchozí. Odkazy: [headless.md](headless.md#výběr-mise-dvoufázový-běh).

### 2026-09-05 — Robotour se rozjíždí sám
**Co:** `RobotourMission.StartMission()` volá `ARBotRuntime` hned po založení mise — pro UI,
příkazovou řádku i výběr z webu.
**Proč:** pokyn autora. Do té doby ji spouštělo **jediné místo v celém repu** — tlačítko *Start mise*
v UI panelu — takže v headless zůstala navždy v `Idle`, robot stál a úvodní řádek přitom hlásil, že
se rozjede bez dalšího pokynu. Našlo se to 5. 9. 2026 díky novému řádku „čeká se na" na stránce.
**Bezpečné je to proto, že auto-start robota nerozjede:** automat jde `Idle → ArmingAtDepot` (čeká
na kvalitní fix) → `AwaitingEStop` (čeká, až člověk stop **stiskne**). První pohyb tedy pořád
vyžaduje člověka u robota. Tlačítko v UI zůstává; mimo `Idle` nic nedělá.
Odkazy: [robotour-mission.md](robotour-mission.md), [headless.md](headless.md).

### 2026-09-05 — Verze se razítkuje jen na pokyn, `AssemblyVersion` se nemění
**Co:** `Src/Directory.Build.props` skládá verzi `1.0.<dní od 2026-01-01>.<půlsekund od půlnoci UTC>`
plus informational version s git hashem, příznakem `dirty` a časem buildu — ale **jen s
`-p:ArbotStamp=true`**; jinak je verze `0.0.0.0-dev`. `AssemblyVersion` zůstává `1.0.0.0`.
**Proč:** na zařízení nešlo poznat, která binárka běží (repo nemá tagy). Razítkovat při každém buildu
by přepisovalo generovaný `AssemblyInfo.cs`, tedy překládalo celé řešení pořád dokola a zdrželo
testovací smyčku; nasazení jde vždy přes publish, takže razítko dostane právě ono, a vývojový build
se poctivě hlásí jako `-dev`. `AssemblyVersion` je identita typů a vazeb, ne „co jsem nasadil" —
měnit ji per-build je zbytečné riziko. Příznak `dirty` je podstatný, protože se běžně nasazuje
z rozpracované kopie a číslo commitu by samo lhalo.
**Důsledky:** verze je v hlavičce crash logu, v úvodním výpisu obou aplikací, v záznamu a v hlavičce
webové stránky. Odkazy: `Src/Directory.Build.props`, `BuildInfo`, [headless.md](headless.md).

### 2026-09-05 — Data mimo binárky: `dataroot=` a stínová kopie
**Co:** nasazuje se do `~/arbot-headless`, běží se z `~/arbot-headless-run` (kopii obnovuje
`ExecStartPre` při každém startu) a **`dataroot=/home/ales/arbot`** říká, kam patří záznamy, logy
a odkud se čtou profily a mapy.
**Proč:** běžící .NET binárku nejde přepsat (assembly jsou memory-mapped → `ETXTBSY` u `scp`, nebo
si proces drží starý inode u `rsync`), takže aplikace musí běžet z kopie a nasazovat se do
adresáře, který je zapisovatelný i za běhu (návrh autora). Data ale nesmí být v kopii, která se
každým startem přepisuje.
**Důsledky:** `dataroot=` se bere **jen z příkazové řádky a dřív než `config=`** (profil se hledá
až podle něj), takže v profilu je to chyba při startu. Zámek jedné instance leží tamtéž. Pád
**před** načtením konfigurace skončí vedle aplikace — vědomý ústupek, jinak by pád při čtení
konfigurace nezanechal stopu žádnou. Odkazy: [headless.md](headless.md#datový-adresář-dataroot),
[deploy/README.md](../deploy/README.md).

### 2026-09-04 — Čas se všude měří přes `TimeBase.Now`, ne `DateTime.Now`/`UtcNow`
**Co:** razítka zpráv, měření dob, latencí a timeoutů berou čas z `TimeBase.Now` (čas startu aplikace
plus monotonní `Stopwatch`). Systémový čas zůstal jen tam, kde je potřeba kalendářní datum pro
člověka: jména souborů (`records/*.rec`, `logs/crash-*.log`), hlavička crash logu a seed generátoru.
Pravidlo je v [CLAUDE.md](../CLAUDE.md).
**Proč (pokyn autora):** aby celá aplikace měřila stejně. Razítka senzorů z `TimeBase` už tak byla
(včetně virtuálních), ale **čtyři místa je porovnávala se systémovými hodinami**, což míchá dvě
základny: `TimeBase` schválně nesleduje skoky NTP, takže se rozdíl po synchronizaci hodin skokově
rozjede, a proti `UtcNow` je navíc posunutý o offset zóny (u nás 1–2 h).
**Nalezená míchání:** latence `wait` v `CameraFrameProcessor` (`DateTime.Now − frame.TimeStamp`),
hodiny `PerfCollector`u (`PerfMsg.From/To` jde do záznamu vedle měření z `TimeBase`), výchozí hodiny
`TraceInfoBridge` (zprávy `Info` v záznamu) a start mise v `RobotourMission` (fallback `UtcNow` proti
`lastTime` z razítek, tedy i `ElapsedSec`). Všechno šlo do záznamu nebo do diagnostiky, kde se posun
o dvě hodiny neprojeví jako chyba, jen jako nesmyslné číslo — proto to nikdo nenahlásil.
**Důsledky:** interní časovače, které se porovnávaly samy se sebou (perioda virtuálních senzorů,
backoff v `Uart.ReOpen`), se sjednotily taky, i když tam vada nebyla. Odkazy: `TimeBase`,
[headless.md](headless.md).

### 2026-09-04 — Náhled headless je vlastní HTTP nad `TcpListener`, ne `HttpListener`
**Co:** webový náhled v `ARBot.Headless` stojí na `TcpListener` s vlastním GET/POST parserem
(`ARBot.Runtime/Web/HttpMini.cs`, ~130 řádků), ne na `System.Net.HttpListener` ani na Kestrelu.
**Proč:** naměřeno, že `HttpListener` na Windows **bez administrátorských práv nepřijme jiný prefix
než `localhost`** — `http://+:port/` i `http://*:port/` skončí „Přístup byl odepřen", zatímco na
Linuxu by fungovaly. Ladil by se tedy jiný stav, než jaký běží na Pi, a to je přesně ten druh
rozdílu, který se pak hledá na soutěži. `HttpListener` je navíc v .NET vedený jako nedoporučovaný
pro nový kód a na Linuxu je to stejně managed server nad socketem, takže se tou volbou nic neušetří.
Kestrel padl na YAGNI: framework reference a vlastní thread pool v procesu, který řídí robota, kvůli
pěti GET cestám.
**Důsledky:** chování je na Windows i na Pi totožné a nepotřebuje URL ACL. Parser je oddělený od
socketu, takže se testuje nad `MemoryStream` (13 testů). Zaplatilo se tím, že HTTP píšeme sami —
proto žádný keep-alive, žádný chunked a strop 8 kB na hlavičku.
Odkazy: [headless.md](headless.md), [plan-headless-web.md](plan-headless-web.md).

### 2026-09-04 — Webový náhled umí jen čtení a zastavení, bez hesla
**Co:** stránka ukazuje stav a nabízí jediný zásah — `POST /stop`, který zastaví runtime a ukončí
proces. Zadávání cíle ani start mise z webu **není**. Server poslouchá na všech rozhraních **bez
autentizace**; vypnuto je výchozí stav (`web=0`).
**Proč:** robot je na uzavřené síti a dohlíží se na něj z mobilu, kde otevírat ssh nikdo nechce.
Zastavení je **bezpečnější strana**: nejhorší, co udělá cizí v síti, je že robota zastaví. Rozjezd
by tu asymetrii obrátil, a proto na webu nebude nikdy — pak by heslo bylo nutné. `GET /stop` vrací
405 schválně, aby zastavení nevyvolal prefetch prohlížeče nebo náhled odkazu.
**Důsledky:** kdokoli v té síti může robota zastavit; je to vědomé. Náhled nesmí ohrozit řízení,
takže se **kreslí až na požadavek** a snímek kamery se bez zájmu ani nekopíruje (13,9 % → 14,3 %
CPU procesu, měřeno na Windows). Selhání bindu náhled vypne, ale běh nezastaví — stejná zásada
jako u nezaložitelného záznamu. Odkazy: [headless.md](headless.md).

### 2026-09-04 — Řídicí runtime do vlastního projektu `ARBot.Runtime`, ne do `Common` ani do UI
**Co:** `ARBotRuntime`, `ARBotHW`, `NeoPixelProcessor`, `VirtualHWOptions` a `CrashLog` se přesunuly
(`git mv`, historie zachovaná) z `Src/ARBot/Robot` do nové knihovny `ARBot.Runtime` mezi HAL
a aplikacemi; bootstrap parametrů z `Program.Main` je tam jako `RuntimeBootstrap.TryConfigure`.
Namespace `ARBot.Robot` se nemění. `ARBot` (UI) i nový `ARBot.Headless` referencují jen runtime.
**Proč:** UI bez displeje na zařízení nenastartuje, takže Run přes ssh potřeboval runtime bez
Avalonie. Do `ARBot.Common` runtime jít nemůže — závisí na `ARBot.HAL` a směr je `Common ← HAL`;
přesun by vrstvu obrátil. Zůstat v UI aplikaci nemohl — headless by musel referencovat Avalonii.
Jádro běhu (4 soubory, 2 736 řádků) přitom na UI nikde nesahalo, jediná zmínka byl komentář; šev
byl už hotový (`ARBotRuntime.Current`, `Stream.Connect`), takže UI se nemuselo měnit.
**Důsledky:** pravidlo v [architecture.md](architecture.md) „řídicí smyčka patří do aplikace"
přepsáno na `ARBot.Runtime` s testem „žádný `using Avalonia`". `CrashLog` a `ARBotRuntime.BuildCatalog`
jsou `public` (volají je z jiné assembly). Strážní test mrtvých parametrů skenuje `ARBot`,
`ARBot.Runtime` i `ARBot.Headless`. `config/` a `OSM/` do výstupu kopíruje knihovna (přenáší se).
Odkazy: [headless.md](headless.md), [plan-runtime-headless.md](plan-runtime-headless.md).

### 2026-09-04 — Headless bez systemd: uživatelský příkaz, žádný automatický restart
**Co:** `ARBot.Headless` se spouští výhradně příkazem (ssh + `dotnet ARBot.Headless.dll …`) a končí
Ctrl+C / `SIGTERM` / `SIGHUP`. Žádná systemd jednotka, žádná služba, žádný `Restart=`. Umí jen Run.
**Proč:** restart po pádu není žádoucí — robot, který se sám znovu rozjede, je horší než robot, který
stojí; po pádu má člověk nejdřív číst `logs/crash-*.log` a záznam. Prohlížení záznamů (`View`) je
práce pro Windows a `ARBot.Analyze`, na zařízení k ničemu. `autorun=` se v headless ignoruje
s hláškou: Run je jediný důvod existence procesu.
**Důsledky:** návratové kódy 0 (řádný konec signálem) / 2 (vadná konfigurace, sdílený s UI přes
`RuntimeBootstrap.ExitCodeBadConfig`) / pád. Prodleva na ustálení HW je jedna konstanta
`ARBotRuntime.HwSettleMs` pro autorun v UI i headless. Fáze 3 (webový náhled přes `HttpListener`)
se navrhne až po změření CPU headless na zařízení. Odkazy: [headless.md](headless.md).

### 2026-09-04 — Parametry se čtou typovanými odkazy z registru; `Program.GetParam*` zrušeno
**Co:** každý parametr je veřejné statické pole `ParamRegistry` typu `BoolParam` / `DoubleParam` /
`StringParam` / `PathParam` (`ParamRegistry.NoUart.Value`), jméno pole = klíč v PascalCase. Default je
jen v `ParamDef`; kde má pravdu kód (`Profile`, `FreeRunConfig`, `RobotourConfig`,
`SyntheticSceneOptions`, `MapCorrelatorConfig`), registr si ji při inicializaci přečte. Porty UART
se přesunuly z `ARBotHW.Init` do `Profile.PortAHRS`/`PortMotor`/`PortGPS`; `no_uart` řeší `SetRealHW`
podmínkou, ne nulováním portů. `DefaultFromCode`, `CheckDefault`, pomocníci `ReadDouble`/`TryReadMeters`
a výpis parametru při každém čtení jsou pryč; celá účinná konfigurace s původem se vypíše jednou po
složení `ParamStore` (`DescribeAll`).

**Proč:** autor chce mít věci dohledatelné — `Find references` místo grepu na řetězec — a default
definovaný jednou. Řetězcové čtení s fallbackem u volání znamenalo 63 míst s duplicitou defaultu
hlídanou jen běhovou kontrolou a regexovým skenem zdrojáků; překlep v klíči chytil až test, ne
překladač. „Default z kódu" se při rozboru rozpadl na tři věci, z nichž žádná nebyla dynamická:
konstanty z `Profile` (a popis „1,2 m/s" byl na OrangePI nepravdivý), kopie defaultů konfiguračních
tříd (3. 9. 2026 ručně měněno na dvou místech) a porty UART, které jsou konstanty podle platformy,
ne detekce. PascalCase místo doslovného klíče: rozhodnutí autora, konvence C# má přednost;
shodu se klíčem hlídá reflexní test. Výpis celé konfigurace místo výpisu při čtení: záznam má nést
celou konfiguraci, ne jen to, co se náhodou přečetlo.

**Důsledky:** `Program.GetParam*` nelze použít (hlídá test), nový parametr = jedno pole v registru
a čtení přes něj. Strážný test ztratil regexový sken literálů a hlídá jméno pole, mrtvé parametry
a návrat `GetParam`. Panel Konfigurace ukazuje skutečnou hodnotu defaultu pro platformu.
`ParamStore.GetBool/GetDouble/GetString/GetPath` zůstávají jako nízkoúrovňové čtení (testy), bez
kontroly shody defaultu. Konvence: parametry se čtou jen v místech skládání, doménové třídy
dostávají hodnoty přes konfigurační objekty.

**Odkazy:** `Src/ARBot.Common/Configuration/Param.cs`, `ParamRegistry.cs`, `ParamStore.DescribeAll`,
`Profile.PortAHRS…`, `ARBotHW.SetRealHW`, testy `ParamRegistryGuardTests`, `ParamHandleTests`,
[configuration.md](configuration.md#klíčové-rozhodnutí-typované-odkazy-místo-programgetparam-4-9-2026).

### 2026-09-03 — Rychlostní strop z odstupu je směrový: podél překážky úzká rampa, kolmo brzdná dráha
**Co:** `LocalPlannerConfig.Envelope = Directional` (výchozí; `envelope=radial` vrátí původní model).
Podélný strop `v_along = v_max · (d − SafeDist) / EdgeMarginM` s `EdgeMarginM = 0,15 m`; kolmý strop
`v_closing = √(2·a·(d − SafeDist)) / closing`, kde `closing = max(0, −t·∇d)` je rychlost přibližování
k nejbližší překážce na jednotku dopředné rychlosti (gradient pole odstupů centrálními diferencemi).
Obálka je minimum obou; uzel dostává minimum přes vzorky svého okna; tatáž funkce dává cenu hran A\*.

**Proč:** původní radiální rampa `SafeDist..PrefDist` (0,4–0,8 m) trestala *blízkost* okraje bez
ohledu na směr. Jakmile 3. 9. 2026 začala obálka skutečně řídit (oprava `PathResult.Control`), FreeRun
v pravé polovině 2 m cesty (0,5 m od trávy) jel trvale 0,3 m/s. Fyzikálně je riziko u okraje kolmé:
jak rychle se robot k hranici blíží. Podél okraje se nic nepřibližuje a jediné, před čím rampa chrání,
je příčná chyba sledování dráhy — proto úzké pásmo, ne 0,4 m. Autor výslovně odmítl řešit to přes
sémantiku („tráva není zeď"): podle zadání soutěže vjezd na trávu i náraz do zdi znamenají konec, obě
jsou tedy zeď; pro jiné soutěže případně konfigurace.

**Důsledky:** při 0,5 m podél okraje vyjde `0,8·v_max` místo `0,25·v_max`. Kolmý člen se uplatní
při najíždění k okraji blízko něj (např. zatáčka do pravé poloviny), jinak vládne podélná rampa.
Na hřebeni pole odstupů (střed cesty) je gradient ~0 a kolmý člen mlčí. `EdgeMarginM` je odhad
z simulace (příčná chyba p50 0,01–0,05 m, trojnásobná rezerva) — **na HW přeměřit**; příliš úzké pásmo
znamená, že tracking error srazí robota pod `SafeDist` a do úniku. `PrefDist` má význam jen v radiálním
režimu. Radiální režim zůstává pro A/B (`envelope=radial`), ne jako záloha „kdyby": obě obálky jsou
pod testy.

**Odkazy:** `Src/ARBot.Common/Occupancy/LocalPlannerConfig.cs` (`VAlong`, `VClosing`, `VEnvelope`),
`LocalPathPlanner.cs` (`Closing`, `SamplePath`, `BuildWayPoints`, `Search`), testy
`LocalPathPlannerTest.Smerova_*`, `Obalka_KonfiguraceAValidace`,
[occupancy-and-local-planning.md](occupancy-and-local-planning.md#vzdálenostní-pole-a-rychlostní-stropy).

### 2026-09-03 — Těsný start řeší únik, ne „eskapovací zóna"; cíl v nesjízdné buňce má vlastní stav
**Co:** `LocalPathPlanner` už nemá `EscapeRadius`. Pravidlo průjezdnosti je tvrdé bez výjimek
(`není BLOCKED ∧ odstup ≥ SafeDist`), a robot stojící s odstupem pod `SafeDist` se řeší **stejným
únikovým režimem** jako robot v blokované buňce (`EscapingBlocked`: Dijkstra k nejbližší buňce, odkud
jde plánovat běžně, tam zastavit). Spouštěč má **hysterezi půl buňky** (únik až pod
`SafeDist − Resolution/2`, konec na plném `SafeDist`). Cíl v `BLOCKED` buňce se hlásí jako
**`GoalBlocked`**, cíl volný ale s odstupem pod `SafeDist` jako **`GoalUnsafe`**; plán vede k nejbližší
bezpečné buňce a na konci zastaví; stav zůstává i tehdy, když robot na té buňce už stojí.

**Proč:** zóna měla pustit uvízlého robota **ven**, ale průjezdnost je symetrická, takže ho pustila
i **dovnitř** — k překážce blíž, když tam ležela nejlepší dosažitelná buňka. A protože byla vázaná na
aktuální pózu, opakovalo se to každý cyklus: s mrkví FreeRunu v trávě a `SafeDist` 0,7 m robot
dojel až k hranici trávy. Únik tu symetrii láme, protože míří k nejbližší bezpečné buňce, ne k cíli,
tedy vždy pryč od překážky; a běžné plánování do těsné buňky nevstoupí nikdy. Zvažované alternativy:
*monotónní odstup v zóně* (těsná buňka průjezdná jen při odstupu ≥ odstup startu) — bezstavové, ale
podél rovného okraje je odstup konstantní, takže robot smí jet souběžně s hranicí v těsném odstupu
libovolně daleko; *zóna ukotvená v místě uvíznutí* — zavádí do plánovače stav, přitom se plán počítá
vždy celý znovu. Hystereze proto, že bez ní robot vyjetý na buňku těsně nad `SafeDist` po šumu gridu
příště znovu „uniká" o buňku a kmitá. Stavy `GoalBlocked`/`GoalUnsafe` proto, že `Partial` je stav
pro legitimní „cíl za horizontem" a `AlreadyAtGoal` na konci maskoval mrkev v trávě jako „už jsem
tam".

**Důsledky:** robot se k okraji cesty zastaví o `SafeDist`, ne na hranici. S `SafeDist` 0,7 m je na
1,5 m široké cestě průjezdný jen prostřední řádek buněk (odstup 0,75 m) — dřív to zóna maskovala.
`GlobalNavigator.OnLocalPlan` bere nové stavy zatím jako `Partial` (plán platný, ne selhání), aby
se chování globální navigace nezměnilo potichu; **reakce producenta cíle na `GoalBlocked` je
otevřené rozhodnutí** (FreeRun: zastavit a hlásit konec koridoru? globální navigace: přehrazená
cesta?). `ARBot.Analyze localplan` tiskne podíl obou stavů; nenulový podíl dráhy pod `SafeDist`
mimo únik je od teď vada.

**Odkazy:** `Src/ARBot.Common/Occupancy/LocalPathPlanner.cs` (`Plan`, `Passable`),
`LocalPlanResult.cs`, `LocalPlannerConfig.cs`, testy `LocalPathPlannerTest`
(`CilZaOkrajemCesty_RobotSeNikdyNedopliziPodSafeDist`, `TesnyStart_UnikMaHysterezPulBunky`,
`CilTesneUPrekazky_HlasiGoalUnsafeAZastaviNaBezpecneBunce`),
[occupancy-and-local-planning.md](occupancy-and-local-planning.md).

### 2026-09-01 — Zaseknutý stream kamery se pozná podle počtu timeoutů, ne podle přítomnosti na USB
**Co:** `D435Camera.GetMeasurement` (oba HAL) počítá **po sobě jdoucí timeouty**. Po třech
(`StallTimeoutsBeforeRestart`, tj. ~3 s bez snímku při požadovaných 30/s) pipeline zbourá a
příště ji `EnsureConnected` nastartuje znovu. `DevicePresent()` vrací **`bool?`** — `true` je,
`false` není, **`null` = nepodařilo se zjistit** — a ptá se **až po překročení prahu**, ne při
každém timeoutu.

**Proč:** stream se umí zaseknout, **aniž by se kamera odpojila od USB**. Přesně to se stalo
31. 8. 2026 na OrangePi: pravá D435 přestala dodávat snímky, v `dmesg` **žádné odpojení**
(jen opakované `USBDEVFS_CLEAR_HALT`), takže `DevicePresent()` vracel true, pipeline se
nezbourala, `connected` zůstalo true a `IsError` hlásil **OK**. Kamera tedy mlčela navždy a
panel *Sensors* ji ukazoval jako zdravou.

**Proč se na USB neptáme při každém timeoutu:** `DevicePresent()` volá `ctx.QueryDevices()`
a to nad běžícími streamy **není zdarma ani neomylné** — při častém volání samo selže na
`failed to set power state` (změřeno 1. 9. 2026). Původní kód takové selhání vydával za
odpojení, takže by driver u kamery, která je na místě, hlásil „kamera odpojena" a šlo by se
hledat kabel. Odtud i to `null`: **selhání dotazu není důkaz, že kamera chybí.**

**Proč prah 3 a ne 1:** čerstvě nastartovaná pipeline dodá první snímek až za **~1–2 s**
(změřeno na zařízení). Agresivnější restart by se zacyklil a snímky by nedorazily nikdy —
ověřeno pokusem s prahem 3 timeoutů po 10 ms, kde za 45 s proběhlo 30 restartů a **nula**
snímků. Vedlejší efekt zvoleného prahu: skutečné odpojení se ohlásí až po ~3 s místo ~1 s;
to je nepodstatné, protože reconnect se pak zkouší každou sekundu.

**Ověřeno na zařízení** (1. 9. 2026): s uměle zkráceným timeoutem větev proběhne, `StallRestarts`
roste, `IsError` hlásí CHYBA a pipeline se znovu chytne; s produkčním nastavením obě kamery
40 s na 30 fps a **nula** zásekových restartů. Diagnostika: nová vlastnost
`D435Camera.StallRestarts` — rostoucí číslo znamená, že se problém opakuje a drží ho jen tahle
záchrana.

**Odkazy:** `Src/ARBot.HALArmbian/Devices/Camera/D435Camera.cs`,
`Src/ARBot.HALWindows/Devices/Camera/D435Camera.cs`, [devlog.md](devlog.md) 1. 9. 2026,
[OrangePi5Ultra/POSTUP.md](../OrangePi5Ultra/POSTUP.md) (fyzická stránka).


### 2026-08-31 — `Uart.Read(int)` čte přes vnitřní buffer (GPS ztrácela 92 % měření)
**Co:** `Uart.Read(int count)` už nesahá na port po jednotlivých bajtech — při probuzení si
vezme **všechno, co v portu je**, do vnitřního bufferu (8 kB) a další volání se obsluhují
z něj. Smyčka i `Thread.Sleep(10)` při prázdném portu zůstaly.

**Proč to byla vada:** UBX parser čte po **jednom bajtu** (`UBXMessage.Parse` volá `Read(1)`
na každý bajt hlavičky a takhle přeskakuje i všechny NMEA věty). Původní `Read(1)` sáhl na
port a když zrovna nic nebylo, spal 10 ms — takže se **za jedno probuzení zpracoval jeden
bajt**. u-blox posílá 13,1 kB/s, takže parser stíhal ~1/12 toku.

**Změřeno na zařízení 31. 8. 2026** (aplikace vypnutá, port volný):
- přijímač skutečně posílá **NAV-PVT 9,90 Hz** (rozestupy medián 100 ms, min 92, max 107)
  a k tomu **199 NMEA vět/s**, z toho ~170/s jsou GSV/GSA o viditelných družicích, které
  driver vůbec nepoužívá;
- staré čtení vytáhlo **0,88 NAV-PVT/s**, s bufferem **10,09/s** (obojí stejný benchmark);
- **skutečný driver** `uBloxGps` po opravě dodává **9,99 Hz** (před opravou to autor
  pozoroval v UI jako 0,8 Hz s občasným skokem na 3,2 Hz).

Ten občasný skok na 3,2 Hz se skokem v čísle snímku byl tentýž jev z druhé strany: parser se
občas trefil do už naplněného bufferu a dodal dvě měření těsně za sebou.

**Proč ne jiné řešení:** nabízelo se vypnout v přijímači NMEA (ušetřilo by 87 % dat) nebo
snížit jeho rychlost. Obojí je konfigurace **cizího zařízení uloženého v jeho flash** — vada
byla v našem čtení a měla by se opravit tam. Vypnutí NMEA je stále legitimní optimalizace
navíc, ne náhrada.

**Důsledky a na co si dát pozor:** co leží ve vnitřním bufferu, **už není v portu**. Ostatní
čtecí metody (`Read(byte[],off,count)`, `ReadLine()`, `ReadAll()`) proto nejdřív vybírají
tenhle buffer — jinak by `ReadLine()` přečetl řádek, kterému chybí začátek. Dnes žádný senzor
styly nemíchá (u-blox `Read(int)`, VN100 `Read(buf,off,len)`, motor `ReadLine()`), ale tiše
se to rozejít nesmí. **Unit test na to není** — `Uart` je natvrdo nad `SerialPort`; ověřeno
měřením na zařízení, včetně kontroly, že se nerozbily zbylé dvě cesty (IMU 8022 B/s
s rozestupem 0xFA po 80 B, motor 386 řádků/s včetně `DI=`).

**Odkazy:** `Uart.cs`, `UBXMessage.cs`, [devlog.md](devlog.md) 31. 8. 2026.

### 2026-08-31 — `TimeBase` musí sčítat `Stopwatch.Elapsed.Ticks`, ne `ElapsedTicks`
**Co:** `TimeBase.Now` počítalo `start + sw.ElapsedTicks`. Opraveno na
`start + sw.Elapsed.Ticks` (Src/ARBot.Common/Common/TimeBase.cs). Stejná záměna byla
i v `Performance.ToString()` (`new TimeSpan(surové_tiky)`), tam se převádí přes
`Stopwatch.Frequency`.

**Proč to byla vada:** `Stopwatch.ElapsedTicks` (bez tečky) vrací **surové tiky časovače**
v jednotkách `Stopwatch.Frequency`, kdežto `DateTime`/`TimeSpan` počítají ve 100 ns.
Na Windows je QPC frekvence shodou okolností **10 MHz = `TimeSpan.TicksPerSecond`**, takže
záměna nic nedělá a je **neviditelná**. Na Linux/ARM64 (OrangePi) je `Frequency`
**1 GHz**, tedy 100× jinak — a celý čas aplikace běžel **stonásobnou rychlostí**.

**Jak se to projevilo (a proč to trvalo najít):** příznak vypadal jako vada kamery —
overlay hlásil **0,3 Hz**, ale čísla snímků přibývala desítkami za sekundu. Obojí je
tentýž jev: perioda příjmu se počítá z razítek, takže 30 Hz (33 ms) se hlásilo jako
3,3 s = 0,3 Hz. Druhá stopa byl čas snímku **07:12** proti hodinám 22:46 — po ~5 minutách
běhu byla razítka o ~8 hodin napřed. Změřeno na zařízení: stará varianta 100,0×, nová 1,0×.

**Důsledky:** razítkuje se z `TimeBase` na 45 místech včetně všech senzorů, takže hodiny
byly aspoň **konzistentní** — ale `dt` mezi měřeními vycházelo 100× větší, což rozbíjí
predikci EKF, integraci rychlosti i regulaci, a všechno, co se poměřuje s reálným časem
(okno historie fúze 3 s = reálných 30 ms, timeouty, Hz v UI). **Záznamy pořízené na Pi
před touto opravou mají 100× roztažená razítka** a nedají se brát jako měření.

**Pojistka:** `Src/ARBot.Common.Tests/Common/TimeBaseTests.cs` — jeden test porovnává
postup `TimeBase` s nezávislým `Stopwatch`em (meze ±100 %, chyba je 100×, takže se
neschová), druhý na platformách s odlišnou frekvencí hlídá, že se obojí tiky nerovnají.
Pozor: test **nesmí** porovnávat s `DateTime.Now` — `TimeBase` záměrně nesleduje skoky
systémových hodin.

**Odkazy:** [devlog.md](devlog.md) 31. 8. 2026, `TimeBase.cs`, `Performance.cs`.

### 2026-08-29 — Robot vystavuje vlastní WiFi (AP `arbot`) a AP jede na `hostapd`
**Co:** WiFi na OrangePi je přepnutá z klienta VatNet na **vlastní AP `arbot`**
(`192.168.7.1`, WPA2, kanál 6). AP obsluhuje **`hostapd` mimo NetworkManager**
(`wlan0` je z NM vyjmuté), adresu, DHCP a NAT drží `arbot-ap-net.service`.
Ethernet dostal dvojici NM profilů **DHCP → pád na přímé spojení** (`192.168.66.1`,
robot rozdává adresy notebooku).

**Proč:** na soutěži není k dispozici žádný router, ale je potřeba se k robotu dostat
z notebooku i z mobilu — a k tomu stahovat velké objemy dat, na což je WiFi pomalá.
AP řeší přístup, kabel objem; profil `eth-direct` s `ipv4.method=shared` znamená, že
notebook dostane adresu sám a v terénu se nic nenastavuje ručně.

**Proč `hostapd`, a ne AP režim v NM:** vyzkoušeny všechny tři cesty. `iwd` AP neumí
(`net.connman.iwd.InvalidArguments` z `AccessPoint.Start()`). NM s backendem
`wpa_supplicant` AP **zdánlivě** postaví — `type AP`, SSID je vidět — ale klient
neprojde: `WLC_E_DEAUTH_IND(6) reason=17`. Sám `wpa_supplicant` k tomu v logu píše
*„nl80211 driver interface is not designed to be used with ap_scan=2"*; jeho AP režim
je náhražka a pro nl80211 je určený `hostapd`. Na `hostapd` klient projde handshake
i DHCP na první pokus. **Slepá ulička: vypnutí PMF** (`wifi-sec.pmf 1`) odstraní
z logu `wl_cfg80211_external_auth`, ale `reason=17` zůstane.

**Důsledek:** deska umí **buď** AP, **nebo** klienta. `wpa_supplicant` 2.11 neumí
klienta s ovladačem `bcmdhd` (`wl_set_multi_akm: Failed to set join_pref` →
`ASSOC-REJECT`, navenek klamavé „WRONG_KEY" — proto se kdysi přešlo na `iwd`).
**Robot se tedy na cizí WiFi nepřipojí**, dokud se ručně nepřepne zpátky (postup je
v POSTUP.md kroku 3); internet bere po kabelu.

**Pasti, které to stálo:**
- **Netplan** (systém je řízený jím, ne čistým NM) zahazoval u AP profilu
  `ipv4.method: shared` při každém zápisu. Od přechodu na `hostapd` je to mimo hru,
  u ethernetových profilů to platí dál.
- **Restart NetworkManageru nechá viset jeho `dnsmasq`**, ten drží `192.168.66.1:53`
  a `eth-direct` pak nekonečně cyklí. Léčba je zabít osiřelý proces.

**Odkazy:** [OrangePi5Ultra/POSTUP.md](../OrangePi5Ultra/POSTUP.md) kroky 3 a 4.

### 2026-08-27 — Chybový rámec driveru se odlišuje příznakem, ne nouzovým zastavením
**Co:** `IMotorState` má nově `HasMeasurement` (výchozí `true`, default interface implementation),
`MotorStateBase` je **verze 3** a oba drivery (`SDC2160`, `SDC2160Ex`) v chybové větvi vrací
`hasMeasurement: false`. `DefaultMeasurementMapper` z takového rámce **nevyrobí žádné měření**.

**Proč.** Při neparsovatelné odpovědi (nebo nedostupném portu) vracel driver
`MotorStateBase(estop: true, 0, 0, …)`. Stop je tam **správně** — je to fail-safe „nevím, co se
děje, ať robot stojí" — ale nuly v enkodérech a rychlostech **nikdo neměřil**. Fúze tedy dostala
**„stojím" právě v okamžiku, kdy o robotu nevíme nic**, a robot se přitom může pohybovat (dobrzďuje,
jede ze setrvačnosti).

**Proč to nejde poznat podle stopu** (a proč to je vlastní příznak): pod drženým nouzovým zastavením
je nulová rychlost **plnohodnotné měření** — řídicí jednotka má příkaz stát a motory jsou řízené
pozičně ve zpětné vazbě (viz rozhodnutí o odometrii pod stopem níže). Po chybě parsování je táž nula
**výmysl**. Stop ty dva stavy nerozlišuje, takže na něm to rozhodnutí nesmí viset.

**Starý záznam se čte jako `true`.** Zástupné rámce v něm jsou, ale od měřených **nejdou rozeznat**,
takže tvrdit o nich cokoli jiného by bylo vymýšlení — a opačná volba by z každého staršího záznamu
udělala samou nedůvěru.

**Ověřeno na správném místě:** test driveru krmí `SDC2160Ex` neparsovatelnou odpovědí a hlídá obojí
(rámec merenie nenese, stop platí dál); ověřeno i to, že bez opravy ten test **padá**. Projeví se to
ale jen na reálném železe — v simulaci `VirtualMotors` chybovou větev nemají.

**Odkazy:** `IMotorState.HasMeasurement`, `MotorStateBase` (FormatVersion 3),
`DefaultMeasurementMapper.FromOdometry`, testy `MotorDriverErrorFrameTests`,
`PositionInitAndMapperTests.Odometry_FrameWithoutMeasurement_IsIgnored`.

### 2026-08-27 — Mise Robotour nemusí přežít restart; fáze 6 zrušena
**Co:** Fáze 6 plánu mise (stavový soubor `logs/mission-state.json` + opt-in obnovení mise po
restartu) **se dělat nebude**. Rozhodnutí autora. Nic z ní nebylo napsané, takže v kódu po tom
nezůstává žádná stopa; zůstává jen popis původního návrhu v
[robotour-mission.md](robotour-mission.md#přežití-restartu-zrušeno), kdyby se to někdy vracelo.

**Co se tím zahazuje** (aby to bylo vidět, až na to někdo narazí): původní argument zněl, že **depo
je jediná informace, kterou nelze získat znovu** — cíle se dají znovu přečíst z QR kódu, ale depo
vzniká jednou, v `ArmingAtDepot`, z fixu na místě startu.

**Důsledek, se kterým se od teď počítá:** po pádu nebo restartu aplikace se mise spouští **od
začátku**, tlačítkem *Start mise* tam, kde robot stojí. `ArmingAtDepot` postaví depo z aktuálního
fixu, takže **depo se přepíše na současnou polohu** — kdo restartuje uprostřed trasy, dostane jiné
depo a robot se „vrátí" jinam. Léčba je provozní, ne softwarová: s robotem nejdřív zpátky do depa.

**Co to zjednodušuje:** odpadá zápis stavu při každé změně fáze (I/O v automatu, který jinak sahá
jen na zprávy), verzování toho souboru vedle už tak verzované `MissionMsg`, a celá otázka, co dělat
se souborem, který patří k jinému běhu nebo jiné mapě.

**Odkazy:** [robotour-mission.md](robotour-mission.md) — hlavička a Plán realizace, fáze 6.

### 2026-08-27 — Zkouška dosažitelnosti zkouší obě orientace hrany (byla pesimističtější než jízda)
**Co:** `GlobalNavigator.Probe` bere cost-to-goal jako **minimum přes mapmatchnutou hranu a její
reverzní** (`FindReverse`), ne jen přes tu, kterou vrátil `NearestNode`.

**Proč.** Nahlásil autor: cíl `geo:50.029,14.5204` byl zamítnut jako „nevede trasa (je mimo mapu?)",
i když podle mapy leží na cestě. Změřeno: je **49,5 m západně** a 0,9 m od osy cesty — tedy **za
robotem**, který mířil na východ (θ = −0,2°).

Řetěz příčin:
- `NearestNode` mapmatchne polohu na nejbližší **orientovanou** hranu. Na obousměrné cestě jsou oba
  směry **geometricky totožné**, takže rozhoduje tie-break „dřív přidaná hrana vyhrává" — **ne kurz
  robota**.
- Otočka na téže cestě **není v grafu přechod** (`GraphBuilder` U-turn u téhož `WayId` vynechává),
  takže z hrany mířící od cíle je cost-to-goal nekonečná.
- **Jet se tam ale dá:** `Navigator.Update` (a stejně `Router`) po mapmatchi zkoušejí **obě**
  orientace a berou levnější. Ověřeno testem — jízda na týž cíl vrátila `Driving` a mrkev správným
  směrem, zatímco zkouška hlásila „nedosažitelné".

Zkouška tedy byla **pesimističtější než jízda, kterou má předpovědět** — což je nejhorší možný směr
chyby: zamítne dobrý cíl a obsluha nemá co opravit. Vada je z 26. 8., kdy `Probe` vznikla; s dnešním
přichycováním na cestu nesouvisí (rozhodnutí níže).

**Pro reachability stačí minimum obou cost-to-goal**, ne vážené porovnání jako v `Navigator`
(`(1−t)·traversal + cost` vs. `t·traversal_rev + cost_rev`) — to řeší, **kterým** směrem jet, ne
jestli to jde.

**Odkazy:** `GlobalNavigator.Probe`, test `GlobalNavigatorTests.Probe_GoalBehindRobot_IsReachable`,
[robotour-mission.md](robotour-mission.md#přijetí-cíle-rozhoduje-jen-stroj).

### 2026-08-27 — Cíl z QR kódu se přichycuje na cestu; co je daleko od sítě, je nedosažitelné
**Co:** `GlobalNavigator.Probe` vrací kromě dosažitelnosti i **cíl přichycený na síť**
(`SnappedTarget` = kolmý průmět na nejbližší hranu) a **odstup od ní** (`OffRoadM`). Mise Robotour
jezdí na ten **průmět**, ne na souřadnici z kódu, a cíl dál než `MaxTargetOffRoadM` (default 15 m)
**zamítá** jako nedosažitelný. Pokyn autora.

**Proč přichycovat.** Souřadnice v QR kódu je místo, kde **stojí člověk s krabicí** — robot jezdí po
síti, takže tam dojet nemůže. Dosud se cíl posílal do navigace surový a `GoalField.InsertGoal` si ho
sice na hranu přichytil sám (rozřízl ji průmětem), ale `GoalField.GoalPoint` zůstával **surový** —
a právě proti němu měří `Navigator` dojezd. **Odsazení větší než `ArrivalRadiusMeters` (3 m) tedy
znamenalo, že `Arrived` nenastane nikdy:** robot dojel na cestu, zastavil se u průmětu a čekal.
A protože jízda k cíli nemá timeout (`DrivingTimeoutSec = 0`), čekal by napořád. Nebyla to teoretická
vada — QR kód na stanovišti bude od osy cesty odsazený skoro vždycky.

**Proč to nestačí a musí k tomu limit.** `RoadNetwork.NearestEdge` **žádný limit nemá**, takže
přichytit jde cokoliv: cíl uprostřed pole 300 m od silnice se k té silnici přichytí a vyjde jako
dosažitelný. Robot by odjel na cestu **úplně jinam**, než kde člověk stojí, a ohlásil dojezd — což je
horší než zaseknutí, protože to vypadá jako úspěch. Limit je to, co z přichycení dělá **kontrolu**.
Naléhavost vzrostla zrušením potvrzování obsluhou (26. 8.): strojové kontroly jsou jediná pojistka.

**Kde limit bydlí a proč tam.** Měří síť (`Probe` vrátí vzdálenost), ale **posuzuje mise**
(`RobotourConfig.MaxTargetOffRoadM`) — stejné dělení jako u parseru `geo:` a sanity checků: „co je
ještě přijatelné" je pravidlo úlohy, ne vlastnost grafu. `Probe` proto `OffRoadM` **nehodnotí**
a `Reachable` pořád znamená „vede v grafu cesta", ne „cíl leží na cestě".

**15 m je z úsudku, ne z dat** — druhá taková hodnota vedle `MaxSpreadM`, a je to přiznané. Úvaha:
hrana v OSM je *osa* cesty, takže člověk na kraji dvoumetrové pěšiny je ~1 m od osy, u vchodu do
budovy vedle cesty klidně 5–10 m, k tomu chyba souřadnice, kterou někdo do kódu vložil. Proto odstup
**jde do záznamu** (`MissionMsg.AcceptedOffRoadM`, verze 6) a vypisuje ho panel: po prvních bězích se
dá nastavit z čísel.

**Důsledky.**
- `MissionMsg` je **verze 6** a **mění význam** `AcceptedLatDeg/LonDeg`: od ní jsou přichycené, ve
  verzích 2–5 surové. Bajty jsou tytéž, pozná se to **jen podle čísla verze**. Surová souřadnice
  zůstává čitelná v `AcceptedCodeText`, takže z dvojice jde odstup zpětně ověřit.
- **Netýká se to depa** (je to zapamatovaná vlastní póza — robot tam dojel po cestě) ani cíle
  z příkazové řádky (`goal=lat,lon`). Tam `GoalPoint` zůstává surový, takže `goal=` mimo cestu má
  **pořád** starý problém s dojezdem. Vědomě neřešeno: změnit `GoalPoint` na průmět by změnilo
  význam dojezdu všem uživatelům `GoalField` naráz.

**Odkazy:** [robotour-mission.md](robotour-mission.md#přichycení-cíle-na-cestu),
`GlobalNavigator.Probe`, `RouteProbeResult`, `RobotourConfig.MaxTargetOffRoadM`,
testy `GlobalNavigatorTests.Probe_*` a `RobotourMissionTests.*Cest*`.

### 2026-08-27 — Odometrie se pod nouzovým zastavením používá normálně (výjimka zrušena)
**Co:** `DefaultMeasurementMapper.FromOdometry` už **nerozlišuje** nouzové zastavení. Do té doby pod
ním odometrii zahazovala.

**Proč byla ta výjimka špatná** (argument autora, 27. 8. 2026). Původní zdůvodnění znělo „kola stojí,
ale robot může být tlačen, a hlavně je to stav, kdy do něj člověk zasahuje" — a neobstojí:

- **Řídicí jednotka má pod stopem příkaz STÁT** a motory jsou řízené **pozičně ve zpětné vazbě**,
  takže kola nemohou vyrobit nic jiného než nulu. Stop odometrii nijak **nezhoršuje** — pokud vůbec,
  dělá „v = 0" *jistější*.
- **Tlačení robota na tom nic nemění** (upřesnění autora). Poziční smyčka drží polohu, takže se
  s tlakem **pere a dorovnává ji** — enkodéry ukážou výchylku a návrat, ne čistý posun. Odometrie
  tedy pod stopem ani netvrdí „jedu", ani neprozradí, že byl robot posunut; chová se **stejně jako
  bez stopu**. Není to argument pro ani proti — jen další doklad, že stop v tomhle nic nerozlišuje.
- **Odnesení robota** (kola se netočí, robot se hýbe) je stejně možné **bez** stisknutého stopu.
  Stopem se ty dva stavy nerozliší, takže na něm nemá smysl to rozhodnutí věšet. Je to univerzální
  limit kolové odometrie, ne vlastnost nouzového zastavení.

**Co to způsobovalo.** Pod drženým stopem neměla fúze **žádnou vazbu na rychlost** — stav má `v` i
`ω`, takže rychlost volně driftovala a polohu tahal šum GPS (σ 1,5 m, 5 Hz). Za desítky sekund
servisního okna se odhad rozešel o metry. Projevilo se to jako „robot na mapě zběsile poskakuje"
v misi Robotour, protože ta je **první věc, která stop drží dlouho**. Naměřený kontrast: jízda bez
mise (`goal=`, odometrie tekla) měla chybu pózy p50 **0,164 m** a 2 skoky ze 399 vzorků.

**Zamítnutá alternativa:** posílat pod stopem umělé „v = 0" s velkou σ (zero-velocity update). Bylo
by to zbytečné — reálná odometrie *už* nulu hlásí a má svou naměřenou σ, takže nová konstanta k ladění
by nic nepřinesla.

⚠️ **Otevřený důsledek:** chybová větev driveru
([`SDC2160Ex`](../Src/ARBot.HAL/Devices/MotorDriver/SDC2160Ex.cs)) při selhání parsování **vyrábí**
`MotorStateBase(true, 0, 0, …)` — tedy stop a nuly. Takový rámec teď fúze vezme jako „stojím", i když
se robot může pohybovat. Není to regrese (před zavedením té výjimky to platilo taky), ale je to
skutečná děra: správné rozlišení je „je to měření, nebo zástupný rámec po chybě", ne „je stisknutý
stop". Léčba chce příznak v `MotorStateBase` (a tedy verzi zprávy) — vedeno jako otevřený úkol.

**Odkazy:** [`DefaultMeasurementMapper`](../Src/ARBot.Common/Runtime/DefaultMeasurementMapper.cs),
testy `Odometry_UnderEmergencyStop_IsUsedNormally` a `..._NenulovaRychlostSePrenese`.

### 2026-08-26 — Mise Robotour běží bez operátora; potvrzování cíle zrušeno
**Co:** `RobotourMission.Confirm()` i tlačítko „Potvrdit" v panelu jsou **pryč**. Kód, který projde
strojovými kontrolami, se přijme **sám** a mise se posune. Jediné lidské vstupy jsou **QR kód** a
**stop tlačítko na robotu**. Rozhodnutí autora.

**Proč.** Úloha je **simulace autonomního delivery procesu**: robot má úkol vykonat bez zásahu
operátora. Jediní, kdo s ním interagují, jsou **odesílatel** v místě nakládky a **odběratel** v místě
vykládky — a ti u sebe nemají žádné UI, jen kód a tlačítko. Potvrzovací krok v panelu tedy modeloval
někoho, kdo v té úloze **není**.

**Důsledky, které to mělo v automatu.**
- **Uvolnění stopu se stalo plnohodnotným signálem.** U vykládky znamená „je vyloženo" (nic se
  nečte), takže se tam do stavu `Servicing` vůbec nechodí — po stisku se rovnou čeká na uvolnění.
- **Uvolnění bez přečteného kódu** znamená „člověk odešel": mise se vrátí na `AwaitingEStop` a čeká
  na další pokus. **Nikdy neodjede bez cíle** — to je jediná nová větev, kterou si změna vynutila.
- **Invariant „skenuje se výhradně pod drženým stopem" musel zesílit.** Dřív stačilo, že `Servicing`
  se opouští potvrzením; teď v něm lze stop pustit, takže se scanner vypíná na tom přechodu.
- **Váha pojistek se přesunula.** Zbyla jen strojová (formát, vzdálenost od depa, dosažitelnost),
  takže **musí být vidět, když zamítne** — jinak zamítnutý kód vypadá jako nepřečtený. To je taky
  důvod, proč `MissionMsg` nese `RejectReason`.
- `MissionMsg` je **verze 5**: totéž kolo polí dřív znamenalo „cíl nabídnutý k potvrzení", teď
  „**přijatý** cíl". Bajty jsou tytéž, takže se stará verze pozná **jen podle čísla** — viz
  [record-replay.md](record-replay.md).

**Co zůstalo operátorovi:** „Start mise" (robot se sám nerozjede — tatáž úvaha jako u obnovení po
restartu) a „Přerušit" jako **bezpečnostní** zásah, ne krok úlohy.

**Odkazy:** [`RobotourMission.AcceptTarget`](../Src/ARBot.Common/Missions/RobotourMission.cs),
[robotour-mission.md](robotour-mission.md#přijetí-cíle-rozhoduje-jen-stroj).

### 2026-08-26 — `GPSState.Latitude/Longitude` jsou v RADIÁNECH (dřív stupně)
**Co:** [`GPSState`](../Src/ARBot.Common/Devices/GPSState.cs) drží zeměpisné souřadnice v
**radiánech**, tedy v téže jednotce jako `LLA`, `GeoReference` a zbytek systému. `FormatVersion`
1 → 2, starší záznamy se při čtení převádějí. Rozhodnutí autora.

**Proč.** Do té doby byl `GPSState` **jediné místo s jinou konvencí**. A protože
`new LLA(gps.Latitude, gps.Longitude)` je ta nejpřirozenější věc, kterou člověk napíše, byla to
**tichá a fatální** past — 50 „radiánů" je platné číslo, takže se záměna nikde neohlásí a projeví se
až chováním o desítky tisíc kilometrů dál. Že to není teoretické riziko, dokazují dva zásahy:
`DefaultMeasurementMapper` na to musel mít varovný komentář („záměna znamená posun o stovky
kilometrů bez jediného hlášení"), a **mise Robotour do ní stejně spadla** — uvízla v `ArmingAtDepot`,
protože body v okně fixů byly desítky radiánů od sebe a rozptyl vyšel astronomický. Našlo se to až
spuštěním v aplikaci; **testy vadu potvrzovaly**, protože si jejich pomocník převáděl na radiány taky.

Podstata rozhodnutí tedy není „radiány jsou lepší jednotka", ale: **ať je nejpřirozenější zápis
správný.** Komentář, který varuje před pastí, je slabší nástroj než past neexistující.

**Cena.** Převod se přesunul na **okraje**: drivery (NMEA, u-blox — oba parsují stupně) převádějí
dovnitř, UI a telemetrie zpátky na stupně pro zobrazení. Dotčeno 8 souborů; `VirtualGps` se naopak
zjednodušila (dřív `Rad2Deg`, teď nic). **Archivní záznamy**: layout se nezměnil, takže se stará
verze pozná jen podle čísla verze — viz [record-replay.md](record-replay.md), sekce o změně jednotky.

**Odkazy:** [`GpsStateUnitsTests`](../Src/ARBot.Common.Tests/Devices/GpsStateUnitsTests.cs)
(mimo jiné test, že starý záznam ve stupních se převede),
[`DefaultMeasurementMapper`](../Src/ARBot.Common/Runtime/DefaultMeasurementMapper.cs),
[robotour-mission.md](robotour-mission.md).

### 2026-08-26 — Kvalita fixu v depu se měří RMS, ne maximem (a prah je 2,5 m)
**Co:** `RobotourConfig.MaxSpreadM` je **efektivní (RMS) odchylka** fixů od průměru, ne největší,
a výchozí hodnota je **2,5 m** (návrh měl 1,0 m). Tatáž veličina se pak hlásí filtru jako `std`.

**Proč — dvě samostatné vady.**

**(a) Maximum je špatná statistika.** Největší odchylka s rostoucím `n` **roste** i u dokonale
gaussovského šumu, takže by delší čekání kritérium **přitvrzovalo** — přesně naopak, než má
(`DepotFixSec` se zvýší, aby se okno zlepšilo, a ono se tím zamítne). RMS naopak konverguje k σ
senzoru, takže prah je fyzikálně čitelný údaj („šum fixu musí být pod X") nezávislý na délce okna.

**(b) Prah 1,0 m byl pod nominálním šumem, takže mise by se nezarmovala NIKDY.** Virtuální GPS má
σ = 1,5 m a spotřební přijímač ve stoje driftuje podobně, takže i normální fix by okno zamítl —
v simulaci i na zařízení. Zamítat se mají jen **abnormální** fixy (multipath skáče o desítky metrů),
ne normální šum. Našel to test, který krmí misi šumem odpovídajícím simulaci.

**Důsledek pro `std`, kterou dostane filtr:** hlásí se šum **jednoho vzorku**, ne standardní chyba
průměru (`σ/√n`). Je to vědomě konzervativní: průměrování stahuje **náhodnou** část šumu, ale ne
**bias** fixu (multipath, ionosféra), a ten je na téhle škále dominantní. Tvrdit filtru `σ/√n` by
byla tatáž nepoctivost σ, jaká se řešila u korelace s mapou — jen z druhé strany.

**Odkazy:** [`RobotourConfig`](../Src/ARBot.Common/Missions/RobotourConfig.cs),
[`RobotourMission.OnGps`](../Src/ARBot.Common/Missions/RobotourMission.cs),
[robotour-mission.md](robotour-mission.md).

### 2026-08-26 — `IPixel` má kanály `R`/`G`/`B`; barvu se nesmí čtít z `Values`
**Co:** [`IPixel`](../Src/ARBot.Common/Common/IPixel.cs) má nové (jen ke čtení) `byte R`, `G`, `B`.
`BGR`, `BGR32` a `RGB` je měly už předtím, doplnily se do `Gray`, `Gray16`, `Gray32`. Je to **jediná
slibená cesta k barvě** nezávisle na pixel typu; `Image<T>.ToGray` ji používá.

**Proč.** `ToGray` původně čtla barvu z `IPixel.Values` jako „`[0]` je R, když je délka ≥ 3".
Pro dnešní typy to **náhodou vychází** — `Values` se u všech tří barevných typů plní z pojmenovaných
vlastností, takže je vždy `[R,G,B]` bez ohledu na to, že `BGR` a `RGB` mají obrácené *rozložení
v paměti*. Ale rozhraní u `Values` **neslibuje ani délku, ani pořadí** (dokumentace říká jen „pole
int reprezentující pixel"), takže to byla nedokumentovaná domněnka. Pixel typ s jinou reprezentací
barvy — YUV nebo HSV, na které jsou v `IPixel` zakomentované `XmlInclude`, tedy někdy existovaly —
by podstrčil `[Y,U,V]`, vzorec pro jas by z toho spočítal nesmysl a **nikde by to nespadlo**.
Podnět autora.

**Proč ne `Color`:** je to `class`, takže její čtení v cyklu přes obraz alokuje na **každý pixel**
(u 640×480 tři sta tisíc na snímek). Kanály jsou `byte`, tedy zdarma.

**Důsledky.**
- `ToGray` je o větev kratší: váhy BT.601 dávají dohromady rovných 1000 a kanály šedého pixelu
  vracejí tutéž hodnotu, takže **šedý zdroj projde přesně** (`(299+587+114)·V/1000 == V`) bez
  zvláštního případu, a výsledek se vejde do bajtu bez omezování.
- **Jedna změna chování:** u `Gray16`/`Gray32` kanály vracejí **nejvyšší bajt** (hodnotu
  škálovanou), ne saturaci na 255, jak jsem to napsal poprvé. Důvod je konzistence — `Color` na
  týchž třídách tuhle konvenci **už měla**, a kdyby se kanály rozhodly jinak, tentýž pixel by hlásil
  jinou barvu přes `R` a jinou přes `Color.R`. Vedlejší přínos: u hloubkového obrazu v milimetrech
  by saturace udělala bílou placku, škálování zachová průběh.

**Odkazy:** [`Image<T>.ToGray`](../Src/ARBot.Common/Common/Image.cs),
[`PixelChannelTests`](../Src/ARBot.Common.Tests/Common/PixelChannelTests.cs) (klíčový test: `BGR`
a `RGB` mají obrácené bajty, ale kanály musí dát totéž),
[`ImageToGrayTests`](../Src/ARBot.Common.Tests/Common/ImageToGrayTests.cs).

### 2026-08-26 — QR dekodér: ZXing.Net místo ZBaru (a fáze 1 tím celá padá)
**Co:** dekodér QR kódů je **ZXing.Net** (NuGet `ZXing.Net` 0.16.11) za rozhraním
[`IQrDecoder`](../Src/ARBot.Common/Vision/Qr/IQrDecoder.cs), ne ZBar, jak počítal návrh
[robotour-mission.md](robotour-mission.md).

**Proč.** Návrh vybral ZBar podle toho, že se **osvědčil v soutěži** u předchozí generace robotu
(ARBot2) — to je dobrý důvod a nezmizel. Zmizel ale předpoklad: **ARBot2 na stroji není** (prohledán
`D:\Work` i profil), takže binding `zbar-sharp`, který se měl podle pravidla „vše v repozitáři"
zkopírovat do `Src/ThirdParty/ZBar/`, nebyl odkud vzít.

Druhá polovina důvodu je platná i s ARBot2 po ruce: ZBar za sebou táhne **nativní `libzbar` na obou
platformách** — `libzbar.dll` + `libiconv.dll` pro x64 a `DllImportResolver` pro `libzbar.so.0` na
Armbianu, protože soubor se tam jmenuje jinak. ZXing.Net je **čistě managed**, takže na ARM64 není co
řešit; ověřeno buildem `-p:Platform=OrangePI`. **Tím celá fáze 1 návrhu („ZBar do repa a na obě
platformy", včetně „ověřit na zařízení, že se knihovna nahraje") přestala existovat** — to je hlavní
důsledek, ne volba knihovny.

**Co se tím kupuje a co platí.** Kupuje se: žádná nativní závislost, žádný rezolver, jedna
`PackageReference`. Platí se tím, že **úspěšnost čtení je neznámá** — ZBar měl naměřenou soutěžní
historii, ZXing ji tady nemá. Testy dokazují jen *cestu* (`Image<BGR32>` → Y800 → dekodér, včetně
podvzorkování na polovinu), protože testovací obraz se **kóduje týmž ZXingem**; úspěšnost na
skutečném stanovišti je proto vedená jako krok „ověření na HW". Kdyby se ukázala slabá, výměna zpět
za ZBar je **lokální změna za `IQrDecoder`** — přesně proto to rozhraní v návrhu je.

**Odkazy:** [`ZXingQrDecoder`](../Src/ARBot.Common/Vision/Qr/ZXingQrDecoder.cs),
[`Image<T>.ToGray`](../Src/ARBot.Common/Common/Image.cs) (převod bez `System.Drawing` — to zůstalo
z návrhu v platnosti, `System.Drawing.Common` je jen na Windows),
[robotour-mission.md](robotour-mission.md).

### 2026-08-25 — Korekce z korelace se gatují `Soft`; tvrdý gate byl vada
**Co:** `MapCorrelatorConfig.GateMode` je nový a výchozí je **`GateMode.Soft`** (`R' = R × NIS/práh`)
místo dosavadního tvrdého `Reject`. `mapcorrgate=reject` vrátí původní chování pro A/B.

**Proč.** První měření korekcí naostro (`ARBot.Analyze corrections`) nad scénou, kde je co opravovat
— mapa vidění = mapa jízdy, skutečný drift `wheelslip=1.03,0.97 imubias=3,0.2`. Dva běhy na variantu,
příčná chyba pózy p50: **bez korekcí 0,674 / 0,675 m, s tvrdým gatem 0,847 / 0,816 m, se Soft
0,589 / 0,636 m**. Tvrdý gate tedy dělal výsledek **horší, než když se nekorigovalo vůbec**, a
zamítal 41,7 / 45,8 % korekcí (NIS p50 3,6, p90 až 124).

**Není to vada korelátoru** — ověřeno zvlášť: po odečtení vlastní chyby fúze je jeho vlastní chyba
0,02–0,06 m a `sd(z) = 0,74`. Innovace je velká proto, že **chyba pózy je velká**. Tvrdý gate ale
zamítá podle velikosti innovace, takže vyhodí **právě ty velké korekce, které jsou potřeba**, a co
projde, je vybrané podle toho, že už souhlasí — zaujatý podvzorek. Že je Soft správná odpověď, navíc
říkala dokumentace už od rozvahy o přímé korekci: nesouhlas je *přechodný*, stačí jím projít.

**Důsledky.**
- Se Soft se nezahodí **nic** (0 % zamítnutých), takže gate už nechrání proti korelaci, která se
  skutečně mýlí (špatná mapa, špatná kalibrace kamer). **Roste tím váha podmínky 3**, která je pořád
  otevřená. GPS to nezastoupí — má σ 1,5 m proti 0,088 m korelace, takže submetrový odtah v jejím
  NIS vůbec nevidí (změřeno: pózu to odtáhlo o 0,37 m a GPS NIS se nezměnilo).
- Zisk je **malý** (6–13 %) a zbytková chyba ~0,6 m, protože chyba kurzu zůstává 3,0° — přesně na
  vnuceném `imubias=3`. Kurzový bias drift znovu vyrábí rychleji, než ho příčná korekce stahuje.
  **Dokud se neopraví bezmocná korekce kurzu, je strop toho, co korelace na driftujícím robotu
  zachrání, nízký.**
- Drží to test `Vychozi_KorekceSeGatujiSoft`.

**Odkazy:** `Src/ARBot.Common/Localization/MapCorrelatorConfig.cs`, `MapCorrelator.cs`,
`Src/ARBot.Analyze/CorrectionsReport.cs` (nový),
[map-correlation-localization.md](map-correlation-localization.md).

### 2026-08-25 — Odstup korelací je dekorelační čas (3 s), ne ochrana proti hustým snapshotům
**Co:** `MapCorrelatorConfig.MinPeriod` **400 ms → 3 s**, a je to teď *definované* jako dekorelační
čas chybové posloupnosti, ne jako pojistka proti zaplavení.

**Proč.** Grid drží ~2,5 s historie, takže dva bližší cykly korelují z velké části téhož
nahromaděného oblaku — jejich chyby nejsou nezávislé, ale fúze je jako nezávislé bere a kovarianci
zužuje rychleji, než informace opravňuje. Dosud to byla *přiznaná aproximace*; teď je změřená:
autokorelace chyby dala ρ(1) = 0,44–0,66, ρ(2) už kolem nuly, činitel nadsazení `1+2Σρ` **1,88–2,44**
na třech bězích.

**Že je to fyzikální konstanta, a ne artefakt vzorkování**, ukázaly tytéž tři běhy: periody se lišily
o 42 % (1,17 / 1,56 / 1,66 s — korelátor je výpočtově vázaný), a dekorelační čas přesto vyšel týž
(2,85 / 2,93 / 3,31 s). Po zavedení odstupu je ρ(1) **záporná** (−0,23 / −0,29) a činitel nadsazení
**1,00** — každé měření je nezávislé konstrukcí, ne opravným součinitelem.

**Druhý, nezávislý důvod pro tentýž odstup.** Jeden cyklus stojí **1,31 s** (medián, oblak 45 000
buněk) — tedy celé jádro, ne „čtvrt jádra"; starší odhad 126 ms byl o řádek mimo. Při odstupu 3 s
klesne zátěž na ~40 %. A bez odstupu byla **frekvence měření dána rychlostí CPU**: na rychlejším
stroji by fúze byla *víc* přesvědčená o tomtéž. Ta 400ms hranice byla přitom v praxi **mrtvá** —
cyklus trvá 1,3 s, takže se nikdy neuplatnila.

**Zamítnuté alternativy.** (a) *Nafouknout σ o √VIF* — zachová frekvenci, ale rozvolní gating (velká
σ pustí outliery) a nechá tu závislost na rychlosti stroje. (b) *Nechat být, protože se dvě chyby
skoro vyruší* (σ konzervativní 1,35× proti nadsazení √2,1 = 1,45×) — poctivost by stála na vyrušení
dvou chyb, které se hnou každá jinak.

**Důsledky.**
- Korekce z korelace tečou **2,5× řidčeji**. U funkce, která je ve výchozím stavu vypnutá a jejíž
  σ je mírně konzervativní, je to bezpečný směr.
- Drží to test `Vychozi_OdstupKorelaciPokryvaDekorelacniCas` (dolní hranice, ne přesná hodnota).

**Odkazy:** `Src/ARBot.Common/Localization/MapCorrelatorConfig.cs`,
`Src/ARBot.Analyze/TimeCorrelationReport.cs` (nový),
[map-correlation-localization.md](map-correlation-localization.md).

### 2026-08-25 — Póza cestuje ve zprávě o korelaci; σ 1,25× konzervativní se vědomě neopravuje
**Co:** (a) `MapCorrelationMsg` **verze 5** nese `PoseX/PoseY/PoseTheta` + `HasPose` — pózu, proti
které se korelovalo; (b) naměřené `sd(z) ≈ 0,80` (σ je asi 1,25× větší, než by musela být)
se **nepřepočítává** do `Alpha`.

**Proč (a).** `Dx`/`Dy` je posun proti *té* póze („skutečná poloha = póza + d"), takže bez ní je
hlášené číslo neinterpretovatelné — nenulový posun může být stejně dobře chyba pózy, kterou korelátor
**správně našel**. Přesně na tom se týž den spletlo měřidlo (`ARBot.Analyze sigma`): dohledávalo
odhad z `RobotStateMsg` podle razítka a chybu **fúze** účtovalo **korelátoru** (vychýlení 0,191 m
proti skutečným 0,007–0,023 m). Konvence je stejná jako u `RoadCorridorMsg.PoseX` a ze stejného
důvodu — párování podle razítka nepřežije seek a `GetStateAt` vrací pózu z fixed-lag smootheru.
Změřeno, o kolik ta aproximace lhala: **p50 0,000–0,004 m, max 0,035 m**, tedy byla v pořádku;
teď je to navíc exaktní.

**Proč (b).** Zmenšit σ znamená **zvětšit autoritu** korelátoru proti GPS, a právě tu ty tři podmínky
gatují — utahovat ji těsně před „pustit naostro" je opačný směr. Navíc `|z| > 2` vyšlo u 0–8 % cyklů
(očekává se ~5 %), takže chvosty jsou v pořádku a σ není hrubě mimo; a je to jedna scéna
s `n = 12–13` na běh. **Podmínka č. 1 („honestní σ") je tím splněná** v konzervativním směru.

**Důsledky.** Poctivost σ se od teď měří `sd(z)`, ne poměrem souhrnného rozptylu k mediánu σ — σ se
cyklus od cyklu mění 3× a velké chyby padají právě na cykly s velkou σ. Zbývá ověřit `sd(z)` na
odbočce a šikmé cestě.

**Odkazy:** `Src/ARBot.Common/Logs/MapCorrelationMsg.cs`,
`Src/ARBot.Common/Localization/MapCorrelationResult.cs`, `MapCorrelator.cs`,
`Src/ARBot.Analyze/SigmaReport.cs`,
[map-correlation-localization.md](map-correlation-localization.md).

### 2026-08-25 — Honestní σ korelace je výchozí, a její reference je fyzikální veličina
**Co:** (a) referenční množství informativního důkazu se měří v **m²·log-odds**, ne v počtech
buněk (`MapCorrelatorConfig.ReferenceInformativeEvidence`, dřív `…Weight`); (b) **výchozí hodnota
je 37,5**, tedy honestní σ je zapnutá — dosud bylo `0` = vypnuto; (c) `Validate()` odmítne hodnotu
nad 1 000 m²·log-odds, aby stará hodnota `15000` z příkazové řádky spadla hlasitě.

**Proč.** Oprava z rána téhož dne (σ škálovaná vahou informativního důkazu) se nemohla stát
výchozím stavem, protože reference byla **vázaná na rozlišení gridu**: počet informativních buněk
roste jako `1/plocha buňky`, takže při 5 cm je jich čtyřikrát víc než při 10 cm, i když robot nevidí
ani o kousek víc světa — jsou to tytéž hloubkové pixely rozkrájené jemněji. Změřeno: surová váha
1 536 proti 6 144 (přesně 4×), takže σ by při jiném rozlišení vyšla **poloviční**.

Násobení plochou buňky to spraví přesně. **Krokem derivace `h` se naopak nedělí, a to schválně:**
pásmo informativních buněk má šířku `2h`, a právě tahle závislost vykrátí `σ ~ √h`, kterou má „tent"
skóre — past, kterou dokumentace kovariance dosud přiznávala („obě se ladí spolu, změna kroku
přepočítá všechny sigmy"). Změřeno: bez škálování σ 0,1342 → 0,1897 m při zdvojnásobení kroku
(přesně √2), se škálováním 0,1768 m v obou případech. Vada zmizela **mimochodem**.

Zapnutí naostro: součin `Alpha · ReferenceInformativeEvidence` nastavuje jen absolutní škálu,
přesně jako předtím `Alpha` sama — zapnutím tedy **nevzniká žádná nová vazba na scénu**, jen σ
začne vědět o množství důkazu. Nechat to za přepínačem by znamenalo, že kdo zapne `mapcorr=true`
a zapomene `mapcorrref=`, měří známo rozbitý estimátor.

**Důsledky.**
- `MapCorrelationMsg` je **verze 4**; hodnota z verze 3 (žila jediný den) se při čtení **zahodí** —
  jsou to jiné jednotky a tiše ji vydávat za m²·log-odds by znamenalo srovnávat nečíslo.
- Absolutní σ v jednotkových testech se posunuly (`CorrelationTestScenes.TestConfig` jede
  s produkčním výchozím stavem). Historická čísla v `doc/` se měřila s konstantní `Alpha`;
  reprodukují se `ReferenceInformativeEvidence = 0`.
- **Tři podmínky, než korekce pustit naostro, platí dál** — tohle je podmínka č. 1 posunutá, ne
  splněná: zbývá časová korelace mezi cykly (1,28×) a systematické vychýlení +0,10 m.
- `MinEvidenceCells` (400) a `SigmaFloorM` (0,05 m) zůstávají vázané na rozlišení gridu. Nikde nic
  neškálují, ale je to tatáž vada — jen v prahu, ne v σ.

**Odkazy:** `Src/ARBot.Common/Localization/CorrelationScorer.cs`, `EvidenceCloud.cs`,
`CorrelationCovariance.cs`, `MapCorrelatorConfig.cs`,
[map-correlation-localization.md](map-correlation-localization.md).

### 2026-08-22 — Virtuální kamera visí na ground truth (default) a simulace umí systematické chyby
**Co:** (a) `camerapose=` má **výchozí hodnotu `truth`** — virtuální kamery renderují ze
`SimulatedRobot`, ne z odhadu fúze; (b) simulace dostala **prokluz kol** (`wheelslip=`) a **bias
kurzu a gyra** (`imubias=`), obojí ve výchozím stavu vypnuté; (c) skutečná póza jde do záznamu
jako `GroundTruthMsg` na témže tiku a se stejným razítkem jako `RobotStateMsg`.

**Proč.** Autorova diagnóza: „spousta problémů plyne z mého rozhodnutí přišpendlit virtuální kameru
a GPS na EKF". Zčásti seděla — GPS na odhadu nikdy nevisela (`VirtualGps` čte ground truth od
začátku), ale kamera ano, a to strukturálně skrývá chybu odhadu. Léčba (`camerapose=truth`) už
existovala od rána téhož dne, jenže jako nevýchozí volba: výchozím režimem simulace tak byl ten,
ve kterém **lokalizaci změřit nelze**. Kamera přišroubovaná k odhadu je navíc fyzikální nesmysl.

Samotné přepnutí ale nestačilo. Model pohybu je ideální (žádný prokluz, odometrie hlásí přesné
rychlosti kol) a IMU hlásí **absolutní** kurz + bílý šum. Všechny chyby proto měly nulovou střední
hodnotu a byly ohraničené: odhad kolem pravdy jen šumí a **nikam nedriftuje**. Případ, který má
hranová lokalizace léčit — pomalu rostoucí chyba polohy a kurzu — v simulaci vůbec nevznikal, takže
se musel vnucovat ručně (`poseerror=`). To je *známá odpověď*, ne úloha. Prokluz kol a bias gyra
jsou systematické: neprůměrují se pryč a chyba roste s časem.

Bez ground truth v záznamu by se konvergence dala posoudit zase jen proti vnucené známé hodnotě —
odhad v záznamu byl, skutečnost nikde.

**Důsledky.**
- Záznamy pořízené do 22. 8. 2026 běžely na `fusion`; kdo reprodukuje starší běh, zadá
  `camerapose=fusion` explicitně. Čísla obou testů z téhož dne platí beze změny (jely
  s explicitním `truth`).
- `SimulatedRobot` nově rozlišuje **nominální** veličiny (enkodéry, rychlosti kol → odometrie)
  od **skutečných** (poloha, `Speed`, `AngularSpeed` → GPS, gyro). Bez prokluzu jsou totožné
  a rychlá větev v `Step` drží dosavadní výsledky bit po bitu.
- Nastavení žije v jedné sdílené instanci `ARBotHW.VirtualSensors` a mění se za běhu (panel
  *Tools → Virtuální senzory*, který zároveň živě měří chybu lokalizace a její RMS).
- **Ověřeno za běhu** (22. 8. 2026): A/B self-test dal chybu polohy p50 0,304 m bez korekcí vs.
  0,027 m s nimi. **Ale robot přitom stál** — self-test nemá jak zadat cíl navigace
  (`goal=lat,lon` neexistuje), takže **prokluz kol zůstává za běhu neověřený** a čísla popisují
  usazení odhadu u stojícího robota. Panel „Virtuální senzory" za běhu neotevřen.

**Odkazy:** [virtual-hw.md](virtual-hw.md#systematické-chyby-prokluz-kol-a-bias-imu-22-8-2026),
`Src/ARBot.Common/Simulation/SimulatedRobot.cs`, `Src/ARBot.Common/Logs/GroundTruthMsg.cs`,
`Src/ARBot.HAL/Devices/VirtualSensorOptions.cs`, `Src/ARBot/ViewModels/VirtualSensorsDocument.cs`.


### 2026-08-20 — Korelace: přímá korekce pózy, ne stav pro posun mapa↔GPS — NÁVRH, NEROZHODNUTO
**Co:** korelace s mapou koriguje **přímo pózu** ve fúzi (tedy tak, jak to dnes dělá), ale až po
splnění **tří podmínek** níž. Estimace posunu mapa↔GPS jako samostatného stavu EKF se **odkládá**
jako záložní varianta pro případ, že bude potřeba absolutní poloha nezávislá na mapě.

> **Revize téhož dne.** Zápis původně doporučoval opačně — stavovou variantu jako cíl a přímý zásah
> jako mezikrok. Otočila to autorova otázka „je potřeba vůbec ten posun odhadovat EKF? nestačilo by se
> vrátit k přímému zásahu? ano, bude se přetahovat GPS s kamerou, vadí to?". Vadí to méně, než jsem
> myslel, a stavová varianta stojí víc, než jsem přiznával. Původní analýza zůstává níž, protože
> většina platí dál — změnil se závěr, ne fakta.

**Proč přímý zásah stačí.** „Přetahování" GPS s kamerou není kmitání, jsou to dvě měření téže
veličiny a filtr je zváží podle σ. S naměřenými čísly (σ korelace 0,105 m, σ virtuální GPS 2,12 m)
je poměr vah `(2,12/0,105)² ≈ 400`, takže korelace přehlasuje GPS **~400:1** a póza sedne prakticky
na mapu. Nic neosciluje.

> **Oprava čísla (21. 8. 2026).** Poměr 400:1 je nadsazený asi o řád a autor to odhadl správně
> („odhad vlivu 1:400 nebude taky úplně reálný"). Tři chyby: 2,12 m je **2D radiální** σ GPS
> (= 1,5·√2), kdežto osové měření korelace je 1D (per osu je σ GPS `GpsPosStd` = 1,5 m); naměřená
> σ korelace je 0,150 m, ne 0,105; a hlavně se **nepočítala kadence** — GPS jde 5 Hz, korelace
> 1,74 Hz. Po opravě **~35:1** na těsné ose, ~18:1 na volné. I to je strop, protože sousední cykly
> korelace nejsou nezávislé. Závěr rozhodnutí („přetahování nevadí, hlídat se musí honestní σ")
> tím **nepadá** — jen je ta jednička v poměru blíž, než se psalo. Rozpad čísla a měření:
> [map-correlation-localization.md](map-correlation-localization.md#naměřeno-21-8-2026-debug-vs-release-nad-dvěma-záznamy).

A **to je pro jízdu žádoucí**: mrkev, trasa, cíle misí i výdejní místa jsou mapově relativní, takže
póza v mapovém rámci dává správnou mrkev vůči cestě. Nesouhlas s GNSS rámcem by vadil jen u něčeho,
co jde mimo mapu — a u tohoto robota nic takového není. K tomu: **absolutní přesnost je stejně
omezená chybou mapy** — kdo se lokalizuje proti mapě, nemůže být absolutně přesnější než ta mapa.
Oddělovat rámce se vyplatí jen s použitím pro absolutní polohu, které nejde přes mapu.

**Co se tím ztratí — jediná vážná věc.** Při 400:1 přestane být **GPS nezávislou kontrolou**.
Specifikace vede riziko „souběžná cesta blíž než `SearchRangeM` → přeskočení na vedlejší cestu";
kdyby se korelace zachytila na paralelní cestě dva metry vedle, se stavem by ji GPS k póze nepustila
a projevilo by se to jako nesmyslný posun, kdežto při přímém zásahu **si pózu unese a nikdo to
nezastaví**.

Jde to ale koupit zpět **mnohem levněji než celým stavem**: explicitní strop na nesouhlas s GPS —
„nepřijmi korekci, která posadí pózu dál než N·σ_GPS od GPS oblaku". Jedna podmínka
v `SendMeasurements` proti třem novým stavům, druhému rámci a povinnosti u každého čísla říkat,
ve kterém rámci je.

**Tři podmínky, bez kterých to nepustit** (všechny už jsou na seznamu otevřených úkolů):
1. **Honestní σ** — [otevřený úkol č. 1](map-correlation-localization.md). Bez toho korelace
   přehlasuje GPS 400:1 na základě jistoty, kterou si nezasloužila. **To je skutečný problém, ne to
   přetahování.**
2. **Rychlostní limit na aplikovanou korekci** — jinak je to krok a rozbije grid
   (`PoseJumpDetector`, tolerance 0,5 m), mrkev i regulátor. `MaxOffsetM` omezuje naměřený posun, ne
   aplikovaný krok.
3. **Strop na nesouhlas s GPS** — náhrada za ztracenou nezávislou kontrolu (viz výš).

**Gating:** výpočet nemožnosti v [map-correlation-localization.md](map-correlation-localization.md)
platí i tady, ale s podstatným rozdílem — u přímé korekce je nesouhlas **přechodný**, ne trvalý.
Póza se posune do mapového rámce a inovace klesne k nule; stačí projít tím přechodem, na což je
`GateMode.Soft` (`R' = R × NIS/prah`). U stavové varianty by nesouhlas dostal místo ve stavu, ale
tuhle výhodu `Soft` dorovná i bez ní.

**Co z původní analýzy platí dál:**

- **Kamera neměří polohu, měří vztah k cestě.** Podporují to naměřená čísla: příčná chyba nalezena
  s přesností jednotek **mm**, podélná na přímé cestě **vůbec**. Obě role, které autor chce, padnou
  na dvě složky s různou observovatelností:

  | složka | observovatelná | poznámka |
  |---|---|---|
  | **napříč** cestou | pořád | naměřeno na jednotky mm (vnucená chyba, 19. 8. 2026) |
  | **podél** cesty | jen na struktuře — odbočka, ohyb, změna šířky | jinak nejistota roste, na odbočce skokem klesne |

  „Odbočení zpřesní pozici" je doslova observovatelnost podélné složky. Stejný vzor jako uzavření
  smyčky v SLAMu.
- **GPS může lhát a mapa může být špatně nakreslená** ve tvaru i v pozici. To se nemění; mění se jen
  odpověď na to, kde ten nesouhlas nechat bydlet — v póze místo ve vlastním stavu.
- **Atribuce není potřeba ani možná.** Jestli je chyba v mapě nebo v GPS, dává stejný pozorovatelný
  jev a z dat se to oddělit nedá — a pro použití na tom nezáleží.

**Co jsem (asistent) přeceňoval:**
- *Paměť přes výpadky korelace.* Tvrdil jsem, že ji dá jen stav. Po dopočtu je ten argument slabý:
  po korekci je `P` utažené, jeden GPS fix má zesílení ~0,0025, takže korekce odtéká na časové škále
  **desítek sekund**. Přímý zásah paměť drží taky, jen ne navždy.
- *Výhoda „aplikovat posun na mapu, ne na robota".* Zachrání grid od zahazování, ale **mrkev se
  posune tak jako tak** — a mrkev robota řídí.
- *Prezentovatelnost.* U přímého zásahu problém vůbec nevzniká: jeden rámec, jedna mapa, jedna póza.
  Autorova námitka („bude se to blbě prezentovat") tedy nakonec argumentuje **pro** jednodušší
  variantu.

**Kdy by stavová varianta byla potřeba:** až bude použití pro absolutní polohu nezávislou na mapě
(návrat do depa podle GNSS, hlášení polohy mimo mapový rámec, fúze s jiným zdrojem mapy). Dnes to
není vidět. Rozhodující konstantou by pak byl **procesní šum na posunu** — moc velký pohltí i
skutečnou chybu lokalizace, moc malý nestíhá pootočenou mapu ani plovoucí bias GPS. A aditivní
translace pohltí *rotaci* mapy jen lokálně, takže by to nesměla být konstanta.

**Jak to ověřit: dvě mapy.** Platí bez ohledu na zvolenou variantu a `poseerror` na to nestačí —
vnucuje chybu do „kameriny představy o tom, kde je", což je fyzikálně nesmysl, a protože kamera
renderuje z odhadu, posunutí odhadu posune i obraz (naměřeno, `Dx` stálo na 0,800). Správně je
vnutit chybu do **mapy pro kameru** a nechat robota navigovat na pravé. U přímé korekce je pak
předpověď „póza zkonverguje k pravdě + vnucený posun a zůstane tam". Mechanismus a past (posun držet
pod polovinou šířky cesty) viz
[virtual-hw.md](virtual-hw.md#dvě-mapy--vnucená-chyba-do-mapy-pro-kameru).

**Co změřit před rozhodnutím:** jak velký je nesouhlas GPS↔mapa v praxi (na **reálném** záznamu — ve
virtuálním HW je „pravda" z definice GPS), jak často robot potká podélnou strukturu, a jaká σ
korelace vychází po opravě úkolu č. 1.

**Odkazy:** [map-correlation-localization.md](map-correlation-localization.md) (naměřená data,
otevřené úkoly, výpočet nemožnosti), [virtual-hw.md](virtual-hw.md),
[global-navigation-runtime.md](global-navigation-runtime.md), [ekf-fusion.md](ekf-fusion.md).

### 2026-08-19 — Kurz se v EKF INICIALIZUJE, nejen měří (revize dřívějšího rozhodnutí) — ROZHODNUTO/HOTOVO
**Co:** vznikla `AsyncFusionEngine.InitializeHeading(theta, std, t)` jako obdoba
`InitializePosition` a `ARBotRuntime.InitializeStartPose` ji volá místo dřívějšího
`HeadingMeasurement`. Sdílené jádro obou inicializací je v jednom privátním `InitializeAxesLocked`,
aby se nemohly rozejít. Kdo kurz nezná (GPS fix ho nenese), posílá ho dál jako měření — ta cesta
zůstává.

**Proč:** dřívější odůvodnění „na rozdíl od polohy je chyba kurzu omezená a filtr si ho srovná"
neobstálo ve dvou bodech. (1) Při `P0 = I` je σ kurzu **1 rad (57°)**, takže měření o 170° vedle —
a to nastane, kdykoli robot míří na západ — má NIS ~8,7 proti χ²(1; 0,95) = 3,84 a po zapnutí
gatingu by se **zahodilo**. Je to tatáž latentní past, kterou u polohy popisuje
`InitializePosition`. (2) „Filtr si ho srovná" znamená, že po nějakou dobu je kurz špatný — a
`LocalNavigator` mezitím zapisuje do **world-ukotveného** occupancy gridu buňky s tím špatným
kurzem. Grid se neresampluje, takže tam zůstanou ležet; první korelace s mapou z nich vycházela
s **opačným znaménkem** a hlásila přitom `Reason = Ok`. Argument autora: když kurz znám, není důvod
ho filtru tajit a nechat ho k němu dojít přes měření, které se tam stejně hned posílá.

**Alternativy, které se zavrhly:** (a) kumulativní rotace v `PoseJumpDetector` — léčí symptom,
grid se pořád jednou znečistí a musí se zahodit; (b) podmínit zápisy do gridu konvergencí kurzu —
zdrží naplnění gridu a přidá další prahovou konstantu.

**Důsledky:** první korelace je poprvé správná — naměřeno 4 ze 4 běhů (−0,479 až −0,487 m proti
vnuceným −0,500), určená osa −6,3 až −6,8° místo −51 až −89°. Ustálený stav nedotčen. Nezávisle na
tom `PoseJumpDetector` nově hlídá i **rotaci** (`Check(x, y, theta, v, omega, t)`, `ToleranceRad`
default 5°) — abrupt skok kurzu byl pro pojistku dřív neviditelný plošně, ne jen při startu.

**Odkazy:** [`AsyncFusionEngine.cs`](../Src/ARBot.Common/Fusion/AsyncFusionEngine.cs),
[`PoseJumpDetector.cs`](../Src/ARBot.Common/Occupancy/PoseJumpDetector.cs),
[map-correlation-localization.md](map-correlation-localization.md),
[virtual-hw.md](virtual-hw.md).

### 2026-08-19 — Kovariance korelace: σ z Hessiánu, ale s dvěma větvemi — ROZHODNUTO/HOTOVO
**Co:** `CorrelationCovariance` počítá σ ze zakřivení skóre. Když je `−H` pozitivně definitní, jde
cestou `C = α·(−H)⁻¹`; když Cholesky spadne, počítá σ **přímo ze zakřivení** a plochému směru dá
`+∞`. V obou větvích se druhá proměnná vymarginalizuje Schurovým doplňkem.

**Proč:** singulární `−H` je na přímé cestě **normální stav**, ne chyba — posun podél přímé cesty
nemění nic, co robot vidí, takže podélná druhá derivace je přesně nula. První verze na tom vracela
`NoPeak` a zahazovala **celý** výsledek včetně příčné korekce, tedy hlavního výstupu, v nejčastější
situaci. Marginalizace je tam proto, že podmíněné σ jsou systematicky **menší** než marginální
(Schurův doplněk je ⪯ `A_tt`), a příliš malá σ je nebezpečná: fúze by korelátoru věřila víc, než si
zaslouží.

**Neuzavřené:** na cestě pod úhlem k osám gridu vychází podélná σ omylem konečná (0,18 m). Příčina
je principiální — skóre není lokálně kvadratické, je to „tent" `S ≈ 1 − k·|d|`. Dvě opravy selhaly;
detail, naměřená data i kandidáti k dalšímu zkoušení jsou v
[map-correlation-localization.md](map-correlation-localization.md), Otevřené úkoly.

### 2026-08-19 — Nejednoznačnost korelace se měří podél os, ne ve 2D — ROZHODNUTO/HOTOVO
**Co:** konkurenční maximum se hledá **podél určené osy** (a podél kolmé, když se ta má posílat), ne
mezi všemi kandidáty ve 2D. Konkurent podél určené osy potlačí celý cyklus; konkurent podél volné osy
potlačí **jen tu osu**.

**Proč:** ve 2D je na přímé cestě kandidát posunutý **podél** cesty skóre přesně stejný jako maximum.
To ale není nejednoznačnost — je to tatáž odpověď posunutá ve směru, který odhad už prohlásil za
neznámý, a ta osa se do fúze beztak neposílá. Původní pravidlo proto hlásilo `Ambiguous` na **každé**
přímé cestě a potlačilo i příčnou korekci určenou na 11 cm. Kolmý směr se hlídá zvlášť proto, že bez
toho by šla do fúze podélná korekce, kterou nekontroluje nic — což je nebezpečné právě tam, kde
podélná σ vyjde omylem konečná (viz předchozí záznam). Vedlejší důsledek: pořadí rozhodovacích
pravidel se změnilo, nejednoznačnost je poslední, protože bez maxima neexistuje osa, podél které měřit.

### 2026-08-19 — Remíza ve skenu se rozhoduje ve prospěch středu okna — ROZHODNUTO/HOTOVO
**Co:** při shodném skóre bere `CorrelationScorer.Scan` kandidáta **nejblíž středu okna**, ne
prvního nalezeného. Vzdálenost se měří v krocích (bez jednotek).

**Proč:** naivní „první vyhrává" vracelo na ploché části skóre **okraj okna** — maximum se přilepilo
na `dx = −2,4 m` a korelátor pak sám sebe zamítl jako `OffsetTooLarge`. Když data nedávají důvod
jednu z remízových možností preferovat, správná odpověď je „neopravuj": priorem je současný odhad
pózy. Tatáž třída vady (remíza + „první vyhrává" = posun k okraji) se v tomhle návrhu objevila
dvakrát, podruhé u prohledávání směrů — stojí za zapamatování.

### 2026-08-17 — Graf telemetrie se kreslí vlastním controlem, ne OxyPlotem — ROZHODNUTO/HOTOVO
**Co:** `TelemetryChartControl` (vlastní `Control.Render`) místo grafové knihovny. Autor měl dobrou
zkušenost s **OxyPlotem** a explicitně ho zmínil.

**Proč:** oficiální `OxyPlot.Avalonia` je ve verzi 2.1.0 a cílí na **Avalonii 11**; projekt drží
Avalonii 12. Pro dvanáctku existuje jen neoficiální fork `Oxyplot.Avalonia12` (2.1.2) od jednoho
vydavatele se **162 staženími** — na knihovnu, kterou by měl robot vozit v produkci, je to příliš
málo ověřená a příliš snadno opuštěná závislost. Přesně ten typ problému, který už projekt řeší
u `Avalonia.Controls.DataGrid` (verze nad 12.0.0 si vynucují Avalonii ≥ 12.0.5 a build spadne na
`NU1605`). Data jsou navíc už ve sloupcových polích a projekt kreslené controly má (kompas, umělý
horizont, robot-centrický pohled), takže vlastní kreslení nebylo drahé.

**Důsledky:** funkce, které by knihovna dala zadarmo, se dopisují ručně — hotové je odečítátko
hodnot pod myší (obdoba trackeru), lupa času i hodnot, obálka min/max u hustých dat, kurzor
přehrávání a klik = skok v přehrávání. Chybí anotace, výběr obdélníkem, export obrázku a legenda
v ploše grafu. **Rozhodnutí se má přehodnotit, až OxyPlot (nebo jiná knihovna) vydá oficiální
podporu Avalonie 12** — cena přechodu je jeden control, protože `TelemetrySeries` je na kreslení
nezávislá.

**Odkazy:** [doc/telemetry-view.md](telemetry-view.md), `Src/ARBot/Views/Controls/TelemetryChartControl.cs`,
`Src/ARBot.Common/Telemetry/TelemetrySeries.cs`.

### 2026-08-16 — Vzdálenosti se počítají na WGS84, ne na kouli; `ProjectOntoSegment` zůstává výjimkou — ROZHODNUTO/HOTOVO
**Co:** `GreatCircle` bere `Ellipsoid` (výchozí `Wgs84`) a počítá geodetiku (Vincenty) místo
haversinu na pevné kouli R = 6 371 000 m. `LLA.Distance(Ellipsoid, …)` na něj deleguje, aby byl
v aplikaci jediný výpočet vzdálenosti.

**Proč:** modely se rozcházely. `GeoReference` převádí na lokální metry přes WGS84 (ECEF),
`GreatCircle` měřil na kouli — na šířce 50° vyšlo 10,000 m v ENU jako 9,969 m v grafu (−0,31 %).
Ve směru východ–západ je totiž směrodatný poloměr křivosti v prvním vertikálu N(50°) ≈ 6 390 693 m,
ne střední poloměr koule. Délky hran v grafu se tím rozcházely s metrickým světem, ve kterém robot
jede. Koule zůstává dostupná jako `Ellipsoid.Sphere` (nebo libovolný `new Ellipsoid(r, r)`) —
vzorec se pro `a == b` sám degeneruje na great-circle.

**Výjimka, která zůstala:** `LLA.ProjectOntoSegment` dál používá jedinou střední kouli. Měřítko se
při projekci na úsečku **vykrátí** (parametr `t` i poměry vzdáleností vyjdou stejné), takže přesnější
poloměry nic nezpřesní — jen posunou poslední bity vráceného bodu. A právě na nich visí degenerovaný
split cílové hrany (cíl přesně v uzlu, `t` = 0 nebo 1): pokus o „sjednocení" i tady shodil regresní
test `GoalFieldSplitTests.DeadEndGoal_RobotOnGoalSegment_FiniteCost`. **Důsledek:** až se to bude
měnit, musí to být spolu s poctivým ošetřením degenerovaného splitu, ne mimochodem.

**Nedotčeno:** stará generace kódu (`Driver/`, `Maps/Map.cs`, `Logs/Marker.cs`, `MapPoint.cs`)
používá `Ellipsoid.Sphere` jako součást vlastní konvence transformací — tam se nesahalo.

**Odkazy:** `Src/ARBot.Common/Coordinates/{GreatCircle,LLA}.cs`,
`Src/ARBot.Common.Tests/OsmNav.Tests/Geo/GreatCircleEllipsoidTests.cs`.

### 2026-08-11 — Lokální mapa patří do WORLD pohledu; rozjetá dráha se hlídá proti mapě — ROZHODNUTO/HOTOVO
Dvě korekce z revize předchozí implementace (obojí vzešlo z připomínek při review):
- **Vrstvy occupancy + plán jsou ve world pohledu, ne v robot-centrickém.** Robot-centrický pohled je
  svázaný s robotem **včetně orientace**, takže world-kotvená akumulovaná mapa by se v něm s každou
  zatáčkou otáčela — pro mapu matoucí (a rotace navíc mizí smysl toho, že je grid osově srovnaný).
  Ve world pohledu leží mapa pevně, robot se po ní pohybuje a sedí to na podklad (OSM/MBTiles).
  Robot-centrický pohled zůstává tomu, co je robot-centrické z podstaty: polárním gridům z kamer.
  Důsledek: rastr místo bitmapy s rotací (`MRaster` v obdélníku, PNG), cíl se zadává **Ctrl+klikem**
  do mapy (převod Web Mercator → lokální ENU přes stejný `GeoReference` jako ostatní lokální vrstvy).
- **Když nový plán nevznikne, kontroluje se rozjetá dráha proti AKTUÁLNÍ mapě.** Původní „plán bez
  dráhy regulátor nepřepisuje" byla díra: mapa se mezitím změnila a na trase, po které robot jede,
  už může být překážka. Watchdog nižší smyčky dobrzdí až po `PathControlTimeOut` (500 ms) a z 0,8 m/s
  je brzdná dráha dalších ~1 m — pozdě. Nově se každý cyklus ověřuje úsek, na který je robot fakticky
  zavázaný (`v²/(2a) + v·Ts + rezerva` od průmětu robotu na dráhu); při kolizi (`Blocked` nebo odstup
  pod `SafeDist`; `Unknown` kolize NENÍ) se řízení zahodí **okamžitě** (`Regulator = null`) a hlásí se
  `LocalPlanStatus.AbortedCollision`. Volná dráha se nezahazuje — dobrzdění zůstává řízené na
  watchdogu; stojící robot nouzově nezastavuje (nulová brzdná dráha).
- **Odkazy:** `Src/ARBot.Common/Occupancy/LocalNavigator.cs`,
  `Src/ARBot/ViewModels/WorldViewDocument.cs`, [occupancy-and-local-planning.md](occupancy-and-local-planning.md).

### 2026-08-11 — `GetStateAt` mimo okno historie vrací `null`; occupancy se kreslí bitmapou — ROZHODNUTO/HOTOVO
Dvě rozhodnutí z dotažení lokální navigace do runtime (detaily v
[occupancy-and-local-planning.md](occupancy-and-local-planning.md)):
- **`AsyncFusionEngine.GetStateAt(t)` vrací pro `t < tBase` `null`** místo dosavadního tichého
  fallbacku na bazový stav. Ten vracel pózu až o `HistoryWindow` (1 s) starou, aniž to volající poznal
  — při 0,8 m/s je to 80 cm. Zapsat takovou pózu do lokální mapy ji otráví mnohem hůř, než když jeden
  snímek chybí. `ControlLoop` na `null` **zastaví** (bezpečný stav), `LocalNavigator` snímek **zahodí**.
  *Hranice okna sama je uvnitř* (`t == tBase` vrací bazový stav) — jinak by první tik, jehož čas je
  shodný s časem prvního měření, zbytečně zastavil; odhalil to existující test `ControlLoopTests`.
  Případ „ještě nedošlo žádné měření" zůstal beze změny, aby se při startu emitoval `RobotStateMsg`.
- **Occupancy vrstva se kreslí jako rastr, ne po buňkách.** 65 536 buněk jako featury/kreslené obdélníky
  by UI zabilo. Grid je **osově srovnaný se světem**, takže z něj stačí udělat obrázek a položit ho do
  obdélníku — právě world-kotvení, které dělá akumulaci levnou, dělá levnou i vizualizaci.
  *(Upřesněno záznamem výše: vrstva se přesunula do world pohledu, takže rastr je `MRaster`/PNG bez
  jakékoli rotace; původní varianta s `WriteableBitmap` a afinní transformací v robot-centrickém
  pohledu odpadla i s tou rotací.)*
- **Odkazy:** `Src/ARBot.Common/Fusion/AsyncFusionEngine.cs`, `Src/ARBot.Common/Runtime/ControlLoop.cs`,
  `Src/ARBot.Common/Occupancy/LocalNavigator.cs`, `Src/ARBot/Views/Controls/RobotCentricControl.cs`.

### 2026-08-10 — Azimutové hranice gridu zamítnuty; azimut se hledá přes SLOUPEC obrazu — ROZHODNUTO/HOTOVO
**Koriguje níže uvedený návrh z téhož dne.** Návrh počítal s tím, že se do `PolarTraversabilityGrid`
přidá tabulka **azimutových hranic** (pole A+1 úhlů) a zápis do occupancy pak z bodu `(x,y)` najde
azimutovou buňku binárním hledáním v úhlu. **Při implementaci se ukázalo, že je to geometricky
neproveditelné:** u sklopené kamery **není sloupec obrazu konstantním azimutem** — azimut pozemního
bodu na jednom sloupci se mění s řádkem (u naší geometrie sklon 20°, HFOV ~77° o ~0,15 rad, tedy
skoro o celou šířku azimutové buňky). Jediná hodnota na hranici by byla systematicky špatná; odhalil
to test, který měl hranice ověřit (těžiště buňky vycházelo mimo vlastní buňku).
- **Řešení:** bod země se **promítne do obrazu** (`ICameraProjection.Transform`, rovina `z = 0`) a
  azimutová buňka se vezme z jeho **sloupce**. Tím se **přesně invertuje** mapování, které použil
  `CameraFrameProcessor.BuildGrid` (azimut = skupina `ColumnsPerCell` sloupců) — lookup sedí přesně,
  nikoli přibližně. Radiální prstenec se bere ze vzdálenosti, protože přesně tak ho počítal i `BuildGrid`.
  Stejný vzor (bod země → pixel → vzorek) už v repozitáři používá `PathEdgeFinder`.
- **Důsledky:** `AzimuthEdges` v gridu nevznikly (formát záznamu se o ně nerozšířil); místo nich jsou
  na gridu `AzimuthBinFromColumn(column, edgeColumnTrim)` a `RadialBin(range)`. `CameraFrame`
  **FormatVersion 3 → 4** kvůli `Projection` (samotné) zůstává. Renderer polárního gridu si azimutové
  hranice dál rekonstruuje z těžišť — a je teď zřejmé, že jinak to ani nejde.
- **Odkazy:** `Src/ARBot.Common/Occupancy/OccupancyIntegrator.cs`,
  `Src/ARBot.Common/Vision/PolarTraversabilityGrid.cs`,
  `Src/ARBot.Common.Tests/Vision/PolarGridLookupTest.cs`,
  [occupancy-and-local-planning.md](occupancy-and-local-planning.md).

### 2026-08-10 — Occupancy grid a lokální plánování: návrh — ROZHODNUTO/ČÁSTEČNĚ IMPLEMENTOVÁNO
Sloučení sjízdnosti z hloubky (`CameraFrame.Grid`) a z barvy (`CameraFrame.ImageProbability`) do
jednoho kartézského occupancy gridu + plánovač, který z něj vyrobí `RegulatorWayPoint[]` pro
`IPathPlanner`. Celý návrh je v [occupancy-and-local-planning.md](occupancy-and-local-planning.md);
sem jen rozhodnutí a *proč*:
- **Grid kotvený ve světě (ENU), kruhový buffer jen v posunu.** Rotace robotu se mapy nedotkne;
  alternativa „grid natočený s robotem" by vyžadovala resampling každý tik (rozmazává, dražší).
  Cenou je závislost na kvalitě lokalizace — řeší se clampem log-odds a krátkou pamětí (jednotky
  sekund), ne dokonalou lokalizací.
- **Dva rovnocenné kanály `LOcc` (geometrie) + `LRoad` (sémantika), log-odds ve `sbyte`.** Dvě různé
  modality s různou charakteristikou chyb; sloučením do jednoho čísla by zmizela informace, *který*
  z nich průjezd zakázal (ladění, diagnostika). Pro jízdu jsou ale rovnocenné — stačí, aby jeden
  nedovolil průjezd. `sbyte` (měřítko 0,1, clamp ±5) → 128 KB celkem, vejde se do L2.
- **„Nemám data o cestě" ≠ „není to cesta".** `LRoad` blokuje jen pod prahem s dostatečnou jistotou —
  jinak by robot po startu nikdy nevyjel (RGB kanál je zpočátku všude nulový). Symetrické k
  `Unknown ≠ Free` u polárního gridu.
- **Skrz `UNKNOWN` se smí plánovat, ale nesmí se do něj vjet** — a neřeší se to zvláštním pravidlem,
  nýbrž jediným invariantem rychlostní obálky: *nikdy nejeď rychleji, než z čeho zastavíš na hranici
  potvrzeně průjezdného* (`v ≤ sqrt(2·a·s_free)`). Robot k nejasnému místu dojede, senzory ho cestou
  dosvítí, a buď se otevře, nebo ho přeplánování objede, nebo robot zastaví na hranici.
- **Cena plánování = jízdní čas** (`délka / v_limit(d)`), tvrdý odstup `SafeDist` zvlášť jako
  neprůchodnost. Tím se požadavek „drž se dál, ale smíš blíž za cenu nižší rychlosti" stane jedinou
  cenovou funkcí — žádné ruční vyvažování vzdálenosti proti délce, žádný druhý režim.
  Nový `Profile.PrefDist = 0,8 m` = odkud výš už se rychlost neomezuje; mezi `SafeDist` a `PrefDist`
  **lineární** rampa (u bočního odstupu nejde o brzdnou dráhu — ta je výhradně v `v_brake`).
- **A\* na 5 cm mřížce, ne hybrid-A\*/lattice/RRT** — kinematiku a dynamiku už řeší `PathPlanner` +
  `PathResult` (geometrie rohů, brzdná obálka, feedforward); duplikovat ji v plánovači je zbytečné.
- **`MaxPositionError` waypointu = skutečná volná rezerva** (`d_min − SafeDist`). Zaoblení rohu
  obloukem, které z ε ukusuje, tak nikdy nezasáhne do bezpečnostního odstupu.
- **Žádná hystereze plánu.** Držet plán spočtený nad starší mapou = jet proti důkazům, které robot
  už má → riziko kolize. Každý cyklus plný přepočet a validace proti aktuálnímu gridu. Riziko
  oscilace (skákání mezi objetím zleva/zprava) se řeší **poctivější cenou** — započtením času
  otočení `|Δθ|/ω_max` z aktuálního kurzu — ne lepivostí v čase.
- **Póza z EKF v čase pořízení snímku, per kamera zvlášť** (`GetStateAt(frame.TimeStamp)`). Jen tak
  se snímky obou kamer zarovnají správně (100 ms = 8 cm = 1,6 buňky při 0,8 m/s). `GetStateAt` je
  zamčené, umí dotaz do minulosti a `Enqueue` řadí podle času, ne podle příchodu — stojí to na
  předpokladu, že zpracování kamery trvá výrazně déle než IMU/GPS/motorů.
- **`GetStateAt(t)` vrací `null` mimo okno historie** místo tichého fallbacku na bazový stav (ten
  vracel pózu až o vteřinu starou, aniž to volající poznal). Snímek se pak zahodí — zapsat ho se
  špatnou pózou otráví mapu hůř, než když jeden chybí. `ControlLoop` na `null` zastaví.
- **Ve View navigace neběží** (jen přehrávání zpráv) → occupancy grid a plán se **zaznamenávají**
  jako zprávy. Projekce ukládaná do `CameraFrame` je investice do budoucího `Simulate` a offline
  analýzy, ne pro View; cache se neserializují (odvozené, ~5 MB) a staví se líně per kamera.
- **Odkazy:** [occupancy-and-local-planning.md](occupancy-and-local-planning.md),
  [traversability-grid.md](traversability-grid.md), [path-following.md](path-following.md),
  [ekf-fusion.md](ekf-fusion.md).
- **Upřesnění z implementace:** (a) *azimutové hranice zamítnuty* — viz záznam výše; (b) za hranicí
  potvrzeného je strop `MinCostSpeed` (~5 cm/s), ne přesná nula, protože `PathPlanner` chápe
  `Speed == 0` jako „bez stropu" a tvrdé zastavení může zadrhnout (stání prostor nedosvítí);
  (c) konec dráhy je vždy hranicí známého, jinak by poslední uzel dostal plnou rychlost; (d) přidána
  **eskapovací zóna** `EscapeRadius` (0,5 m) — bez ní by robot zastavený blíž než `SafeDist` neměl
  průjezdnou výchozí buňku a nemohl by odjet.

### 2026-08-09 — Hranice cesty (`PathEdges`): počítá `CameraFrameProcessor`, ukládají se do `CameraFrame` — ROZHODNUTO/HOTOVO
Volání `cu.PathEdges(...)` v `D435Camera.GetMeasurement` **výsledek odjakživa zahazovalo** (i před
refaktorem vizuální cesty šel jen do lokální proměnné) a downstream konzument `PathEdgeFinder` si hrany
počítal znovu sám — navíc se v runtime vůbec nevolal. Rozhodnutí:
- **Výpočet vlastní `CameraFrameProcessor`** (odvozené entity rámce patří jemu, ne HAL kameře): dostává
  volitelný `IComputeUnit` a hrany počítá z `frame.ImageProbability` **bez fallbacku** — bez jednotky se
  hrany prostě nepočítají (`PathEdges = null`). Souřadnice hran se škálují do prostoru `ImageRGB`
  (konvence `PathEdgeFinderItem.Edges`).
- **Úložiště je `CameraFrame.PathEdges`** (`List<PathEdge>`, per snímek čerstvý seznam — sdílí se referencí
  jako `Grid`) a serializuje se s rámcem (**FormatVersion 2 → 3**, čtecí větve pro v1/v2 zachovány).
- **`PathEdgeFinder.Process` už hrany nedetekuje** — bere předem spočtené `PathEdgeFinderItem.Edges`
  (plněné z `CameraFrame.PathEdges`); parametr `NativeComputeUnit sc` odstraněn, stará detekce ponechána
  zakomentovaná do ověření (pravidlo CLAUDE.md).
- **Runtime:** `ARBotRuntime` předává procesoru per-kamera `NativeComputeUnit` s minimálními rozměry
  agregačního pole (pro `PathEdges` se používá jen bezstavový nativní `FindPathEdge`).
- **Odkazy:** `Src/ARBot.Common/Vision/CameraFrameProcessor.cs`, `Src/ARBot.Common/Devices/CameraFrame.cs`,
  `Src/ARBot.Common/Common/PathEdgeFinder.cs`, [doc/record-replay.md](record-replay.md) (verzování zpráv).

### 2026-08-04 — World pohled: mapový engine **Mapsui** (vs. vlastní tile control) — ROZHODNUTO/HOTOVO
Nový world (geo) pohled potřebuje mapu s dlaždicovým podkladem, zoom/pan a vrstvami. Zvažovány dvě cesty:
(a) **vlastní** slippy-map `Control` přes `DrawingContext` (jako `RobotCentricControl`) — bez závislostí,
plná kontrola nad offline/ARM, ale hodně kódu (dlaždicová matematika, async stahování, disková cache,
gesta); (b) knihovna **Mapsui**. Zvoleno **(b) Mapsui** — hotový pan/zoom/vrstvy, rychlé zprovoznění,
existuje dedikovaný balíček **`Mapsui.Avalonia12`** kompatibilní s Avalonia 12.0.3 (ověřeno restore+build).
- **Důsledky:** přidány NuGet závislosti `Mapsui.Avalonia12`, `Mapsui.Nts` (čáry/geometrie),
  `BruTile.MbTiles` (offline). ViewModel vlastní Mapsui `Map`; View mu ho přiřadí do `MapControl.Map`
  v code-behind (mimo design-time). Mapsui renderuje přes **SkiaSharp** → na ARM64 nutno ověřit nativní
  assety na zařízení (build neblokuje).
- **Offline/ARM:** podklad je plně vypínatelný a na ARM je výchozí `None` ⇒ na OrangePI žádné pokusy
  o internet (splněn požadavek zadání).
- **Nezvoleno teď:** vyhledávání (geocoding) a podklady Mapy.cz/Google (API klíč + ToS omezení).
- **Odkazy:** [doc/world-view.md](world-view.md), `Src/ARBot/ViewModels/WorldViewDocument.cs`, `Src/ARBot/ARBot.csproj`.

### 2026-08-04 — Názvosloví geometrie: `ProjectOnto…` (projekce) vs `Intersection` (průsečík) — ROZHODNUTO/HOTOVO
Napříč kódem se pro **projekci bodu na přímku/úsek** (pata kolmice) používalo matoucí sloveso `Intersect`
(`MapWay.Intersect`, `NavigationBase.Intersect`), zatímco `Intersection` (`Line2D`/`LineSegment2D`) znamená
**skutečný průsečík dvou přímek** — dvě různé operace se zaměnitelnými názvy. Sjednocená konvence:
- **Projekce bodu** na přímku/úsek → `ProjectOnto…`:
  - `ProjectOntoLine(...)` = na **nekonečnou** přímku, `pos` neomezené (může být mimo úsek).
  - `ProjectOntoSegment(...)` = na **úsek**, t ořezané do [0,1].
- **Průsečík** dvou přímek/úseček → podstatné jméno `Intersection(...)` (beze změny).
- **Provedeno:** `MapWay.Intersect`→`ProjectOntoLine`, `NavigationBase.Intersect`→`ProjectOntoLine`
  (+ volání v `Map.cs`), a `Line2D.Intersection(Point2D)`→`ProjectOntoLine` (byla to projekce/pata kolmice,
  ne průsečík — call-sity v `Points2Lines`, `PathEdgeFinder`, testech). Skutečné průsečíky
  `Line2D.Intersection(Line2D)`/statická a `Line2D.CircleIntersect` i `Graph.Intersect` (jiná doména) ponechány.
- **Souvislý úklid:** `ProjectOntoSegment` přesunut z krátkovlnné `GeoSegment` **do `LLA`** jako instanční
  metoda (konzistentně s `LLA.Distance`; `GeoSegment` smazán) — na přání „věci na jednom místě".
- **Neuzavřeno (možný další krok):** nested `NavigationBase.IntersectI` (drží výsledek projekce) a rodina
  `NearestPoint`/`Project`/`Closest` (Map, PathMapCorelator, MotionArc) zůstávají — širší sjednocení odloženo.
**Ověřeno x64:** celá sada 321 / 4 skip / 0 fail, appka `ARBot` build zeleno.
**Odkazy:** `Maps/MapWay.cs`, `Navigations/NavigationBase.cs`, `Maps/Map.cs`, `Coordinates/LLA.cs`.

### 2026-08-04 — Sjednocení geo: OsmNav `GeoPoint`/`GeoMath` → systémové `LLA`/`GreatCircle` — ROZHODNUTO/HOTOVO
OsmNav měl vlastní lehký geotyp `GeoPoint` (`record struct`, **stupně**) + `GeoMath` (Haversine +
projekce na úsek). Zbytek systému (GPS, `ARBotState`, mapy) používá `ARBot.Common.Coordinates.LLA`.
Sjednoceno na `LLA`, `GeoPoint`/`GeoMath` **smazány**.
- **Proč (i přes rozdíly):** není to čistý duplikát jako `Point2DF` — `LLA` je **radiány + class + altitude/
  ellipsoid**, `GeoPoint` byl **stupně + value struct**. Rozhodlo, že **lokalizace produkuje `LLA`**
  (GPS/EKF) → až se OsmNav napojí na řídicí smyčku, poloha do `Navigator.Update` přijde jako `LLA` bez
  konverzního švu. Jednotný geotyp v celém systému.
- **Náhrady:** `GeoMath.HaversineMeters` → `GreatCircle.Distance` (haversine, R=6371000 — **numericky
  identické**). `GeoMath.ProjectOntoSegment` → **double** equirectangular projekce (přesně jako původní math;
  finálně `LLA.ProjectOntoSegment`, viz záznam výše). `GeoReference` (ECEF ENU) se pro projekci nepoužil:
  jeho `ToLocal` vrací `Point2D` (**float**) → ztráta přesnosti (~2e-6 na split ceně) shodila oracle testy;
  `double` projekce je vrátila přesně. Konstrukce ze stupňů: přidán `LLA.FromDegrees`.
- **Jednotky:** OSM je ve stupních; převod deg→rad je jen na hranici (`GraphBuilder`: `LLA.FromDegrees`;
  testy taktéž). Vnitřek počítá v radiánech.
- **Dotčeno:** `Node`, `RoadNetwork`, `GoalField`, `Navigator`, `Router`, `GraphBuilder` (6 zdrojů) +
  testy (`new GeoPoint(→LLA.FromDegrees(`, geo testy přepsány na nové API). `HALArmbian`/`HALWindows`
  se `GeoPoint` netýkají. **Ověřeno x64:** OsmNav 76/76, celá sada 321 / 4 skip / 0 fail.
**Odkazy:** `Coordinates/{LLA,GreatCircle}.cs`, `Maps/OsmNav/{Graph,Routing,Navigation,Osm}/…`,
[osm-nav.md](osm-nav.md) (sekce „Geo — sdílený Coordinates stack").

### 2026-08-04 — Sjednocení `Point2DF` → `Point2D` (odstranění duplicitního float bodu) — ROZHODNUTO/HOTOVO
Navazuje na sjednocení `Point2D` (níže). `ARBot.Common` měl **dva** float bodové typy: `Point2D`
a `Point2DF` (oba `[StructLayout(Sequential)]`, 2× `float`). `Point2DF` sloužil jen jako **blittable
nosič** pro nativní interop (pole `Point2DF[]`/`Point2DF[,]`: `Depth2XYZ`, `DepthTransform*`, `Segment2`)
a pro tabulku `IDepthCameraProjection.Camera2DToCamera3D`. `Point2DF` **smazán**, vše převedeno na `Point2D`.
- **Proč bezpečné:** oba typy mají identický nativní layout (Sequential, 2× float) → **ABI beze změny**,
  nativní strana nic nepozná. `Point2DF` se nikde nepoužíval přes operátory (`+`/`−`/`/`) ani `.Distance`,
  jen konstrukce `new Point2DF(x,y)` a pole → **žádný sémantický konflikt** (na rozdíl od `Point2D`/`Vector2D`).
  Přesnost se nemění (oba float).
- **Dopad na projekty:** `ICameraProjection`/`IDepthCameraProjection` člen `Camera2DToCamera3D` je teď
  `Point2D[,]`; implementace v `CameraProjection` a fake projekce v testech upraveny. `HALWindows`
  (nativní import v `D435CameraProjection`) upraven. `HALArmbian` **dědí** z `CameraProjection` a `Point2DF`
  nikde nejmenuje → beze změny, ARM build netřeba.
- **Orphan:** `ARBot.Common.Tests1` (není v `ARBot.slnx`) přejmenován pro konzistenci, ale nebuildí se.
- **Ověřeno x64:** `ARBot.Common` + `ARBot.HALWindows` build zeleno; testy 318 / 4 skip / 0 fail. Přeskočené
  jsou `Segment_*` (pre-existing) — ta cesta přes `Point2D[,]` ověřena kompilací + ABI-identitou, ne během.
**Odkazy:** `Common/Point2D.cs` (Point2DF.cs smazán), `Algorithms/ComputeUnit/NativeComputeUnit.cs`,
`Coordinates/{ICameraProjection,CameraProjection}.cs`, `HALWindows/Devices/Camera/D435CameraProjection.cs`.

### 2026-08-04 — Sjednocení `Point2D`: OsmNav/Colider převeden na sdílený `ARBot.Common.Point2D` (float) — ROZHODNUTO/HOTOVO
Nakopírovaný modul `Maps/OsmNav` přinesl vlastní `Colider.Point2D` (`readonly record struct`, **double**),
který kolidoval jménem se stávajícím `ARBot.Common.Point2D` (**float**). Sjednoceno na jeden typ:
- **Ponechán `ARBot.Common.Point2D` (float), OsmNav-verze smazána.** `ARBot.Common.Point2D` je základní
  bodový typ celého kódu (a `[StructLayout]`); float zůstává. (Pozn.: do nativního interopu jde `Point2DF`,
  ne `Point2D` — interop tím není dotčen.)
- **Přijata algebra bod/vektor z `ARBot.Common`.** Tam `Point2D − Point2D → Vector2D` (a `Vector2D` je
  **double**, nese `Length`/`Angle`), kdežto OsmNav `Point2D` slučoval bod i vektor (měl `Length`, `Angle`,
  skalární `*`, `−`→`Point2D`). Nelze přetížit podle návratového typu → **`MotionArc` přepsán** do této algebry.
- **`MotionArc` přepsán bez alokací.** `Vector2D` je *class* (reference typ); použít ho v O(1) analytickém
  `Project` by zaneslo alokace do hot-path (proti jeho návrhu). Proto pozice = `Point2D` (float), ale posuny,
  rotace a vzdálenosti se počítají v **lokálních `double`** (helpery `Offset`/`Rotate`/`Hypot`) — přesné
  a bez heap alokací. Ostatní Colider soubory (`Obstacle`, `RobotState`, `TrajectoryPredictor`) berou
  `Point2D` jen jako pozici → beze změny.
- **Přesnost (float) — vědomý kompromis.** Geo vrstva je mimo (má vlastní `GeoPoint` double). Colider je
  lokální planární matematika; jediné citlivé místo je `Math.Abs(d − Radius)` (rozdíl velkých téměř stejných
  čísel) u téměř rovných oblouků: práh `StraightYawRate = 1e-4` dovolí poloměr až ~10 km → ulp(float) ~1 mm.
  Proti `SafetyMargin = 0.5 m` a horizontu ~2 m funkčně nevadí; kdyby vadilo, řešením je zvednout
  `StraightYawRate`. Ověřeno: OsmNav 76/76, celá sada 318 zeleno (tolerance `1e-6`/`1e-9` přežily).
**Odkazy:** `Src/ARBot.Common/Maps/OsmNav/Colider/MotionArc.cs`, `Common/{Point2D,Vector2D}.cs`,
`Src/ARBot.Common.Tests/OsmNav.Tests/Colider/Point2DTests.cs`.

### 2026-08-02 — Sjednocení regulátorů: jedno `IRegulator`, jeden bodový regulátor přes `IMotionProfile` — ROZHODNUTO/HOTOVO
Navazuje na regulátor sledování dráhy (níže). Sjednocení, aby nižší smyčka regulovala transparentně na bod
i na dráhu:
- **`IRegulator` = `IPathController`** (splynuly): `Control(IModelState) → RegulatorResult` + `IsFinished`.
  Cíl (bod / dráha) drží regulátor uvnitř; profilové metody (`Dist2Speed`, …) z rozhraní zmizely (jsou v
  `IMotionProfile`). Dvě implementace: `PointRegulator` (bod) a `PathResult` (dráha).
- **`PointRegulator` nahradil `Regulator` i `SimplRegulator`.** Jediný rozdíl mezi nimi byl `IMotionProfile`
  (lichoběžník vs. odmocnina) a koeficient `stability` — obojí je teď parametr profilu. Vznikl
  `SqrtMotionProfile` (odmocninový zákon z `SimplRegulator`, ale **konzistentně** — `SimplRegulator.Control`
  počítal rotaci buggy). Staré třídy **smazány** až po důkazu parity (`PointRegulator(Trapezoid)` bit-identický
  s `Regulator.Control` přes mřížku stavů; `SqrtMotionProfile` == odmocninový zákon `SimplRegulator`), pak
  paritní testy překlopeny na golden/closed-form.
- **`ControlLoop.Path` → `ControlLoop.Regulator`** (typ `IRegulator`). Nižší smyčka teď jede libovolný regulátor.
**Odkazy:** `Src/ARBot.Common/Regulators/{IRegulator,PointRegulator,SqrtMotionProfile}.cs`, `ControlLoop.cs`,
[path-following.md](path-following.md). **Stav:** hotové, build + 242 testů zeleno.

### 2026-08-02 — Regulátor sledování dráhy: feedforward + brzdná obálka, ne proporcionální řízení — ROZHODNUTO/HOTOVO (Fáze 1–5)
Nový obecný regulátor, který robota vede **dráhou z waypointů** tak, aby každý uzel projel v rámci
`MaxPositionError` (ε) **maximální rychlostí** (uzly bez zastavení). Klíčová rozhodnutí a *proč*:
- **Feedforward + přeplánování z pózy, ne pure-pursuit `ω=v·κ`.** Statické proporcionální řízení na
  odchylku ignoruje dynamiku (accel-limit `ω`, `Ts=100 ms`, zpoždění EKF) a v tomto setupu **kmitá**
  (ověřeno z praxe). Zásah se místo toho každý tik generuje přes accel-limitovaný profil (`IMotionProfile`),
  uzavřená smyčka jde do plánu přes dynamiku, ne přes gain. Recykluje se bodová mechanika starého regulátoru.
- **Rohy kruhovým obloukem, ne klotoidou.** Chyba oblouk-vs-klotoida je na reálných parametrech **≤ ~5 mm**
  proti ε=100 mm (< 5 %), přechodová a hluboko pod nejistotou EKF (cm). Rozhoduje malý náběhový úhel
  `ω²/(2α)≈8°`. Klotoida se nevyplatí. Kryto rezervou `PathEpsilonMargin≈1 cm`.
- **Plán počítá jen zpětnou brzdnou obálku, ne dopředný průchod.** Akceleraci řeší runtime živě —
  `startSpeed = IModelState.Velocity`. Plán drží jen `VLimit(uzel)` = strop, ze kterého jde splnit budoucnost.
- **`τ_look ≈ 3·Ts` (lookahead úměrný rychlosti).** Analýza odchylky vs. `L_d` (viz doc): drží odchylku
  1–5 % ε a stabilitu při všech rychlostech (v ostrém rohu je `v` malé → `L_d` malé; `L_d/(v·Ts)` konstantní).
- **`ControlLoop.Path` jako settable property + watchdog, bez výchozí dráhy.** Vyšší smyčka (mapa/OSM)
  atomicky přehazuje dráhu; `null` = stání (bezpečný stav); zastaralá dráha (`PathControlTimeOut`) = dobrzdění
  po poslední trase. Nahrazuje dřívější pevný waypoint + starý `Regulator` v `ControlLoop`.
- **Staré regulátory (`Regulator`, `SimplRegulator`) ponechány beze změny chování** (pravidlo „nemazat staré
  dokud nové nepotvrdí testy"); `Control` narovnán na jeden waypoint (Fáze 1). Nový kód proven 237 testy
  (parita profilu, plánovač, simulace sledování, integrace).
**Odkazy:** [path-following.md](path-following.md), `Src/ARBot.Common/Regulators/{IMotionProfile,TrapezoidMotionProfile,IPathPlanner,IRegulator,PathPlanner,PathResult}.cs`, `Src/ARBot.Common/Runtime/ControlLoop.cs`, `Src/ARBot.Common/Configuration/Profile.cs`. **Stav:** Fáze 1–5 hotové (rozhraní `IPathController` později sjednoceno do `IRegulator` — viz záznam výše), build+237 testů zeleno; **ověření na HW čeká** (dynamika motorů, τ_look sweep na record/replay + selftestu, vyšší smyčka = plánovač trasy zatím neexistuje).

### 2026-08-01 — Dominantní zdroj GC pauz byla SERIALIZACE, ne kamerové buffery — ROZHODNUTO/OPRAVENO
Po nasazení kroku 4 (pooling kamerových bufferů) **200–455 ms záseky přetrvaly** (HW: `compute_ms` max 345 ms,
~11 % snímků >100 ms; `wait_ms` malý → pull OK). Root-cause: **`MessageWriter.Write` serializoval každou zprávu
přes novou `MemoryStream` + `ms.ToArray()`** — u `CameraFrame` (~1,8 MB nekomprimované) několik **LOH** alokací
na snímek (~90 MB/s na vlákně recorderu) → periodická blokující gen2 GC, která pauzovala i vlákno kamery
uprostřed `Process` (odtud špičky v `compute_ms`). **Pooling image bufferů (krok 4) to nemohl vyřešit** —
churn byl v serializaci, ne v grabu. **Oprava:** `MessageWriter` serializuje do **jedné znovupoužité
`MemoryStream`** a zapisuje přímo z `GetBuffer()` (0 alokací/zprávu, wire formát beze změny). Doplněno
poolování transientů `BuildGrid` (`acc`/`dev`/plane-fit `List`). **Poučení:** měř, kde je churn — dominantní
zdroj (40×) byl jinde, než plán předpokládal (`Src/ARBot.Common/Communication/MessageWriter.cs`,
`Src/ARBot.Common/Vision/CameraFrameProcessor.cs`). **Stav:** opraveno, build+testy zelené; **HW re-test čeká.**

### 2026-08-01 — BackProject (probability) je vstup pro řízení robota — ROZHODNUTO
Otevřená otázka „je RGB→probability (BackProject, ~25 ms/snímek) potřeba pro **řízení**, nebo **jen pro
vizualizaci**?" (viz [plan-camera-vision-refactor.md](plan-camera-vision-refactor.md), „Rozhodnout před krokem
3/4") je rozhodnuta: **BackProject bude použit pro řízení robota.** Proto se `ImageProbability` počítá
**vždy** (když je RGB k dispozici) na vlákně kamery v `CameraFrameProcessor` — **nedělá se z něj volitelný/
on-demand výpočet** a neschovává se za flag. Důsledek pro krok 4: probability buffer je součást poolovaného
capture slotu (recykluje se jako RGB/Depth), takže „vždy počítat" nepřidává alokace v ustáleném stavu.
**Odkazy:** `Src/ARBot.Common/Vision/CameraFrameProcessor.cs` (ComputeProbability, reuse bufferu).

### 2026-08-01 — Synchronní vlákno-per-kamera pro vizuální cestu (proti GC pauzám z alokací) — HOTOVO (kroky 1–4)
Přepracovat **vizuální cestu** (kamera → vize) z dnešního async fan-outu (`SensorSource` → `RoleRouter`
→ `Stream` → N `MessageProcessor` stupňů) na **synchronní zpracování na vlákně kamery + pull**. Body:

1. **`CameraFrame` nese i odvozené** (probability, traversability grid). Grid jako **strukturovaná data**
   (`PolarCell[]` + `RadialEdge[]`), **NE `Image<PolarCell>`** (`IPixel` mismatch — buňka není pixel; a
   `RadialEdge[]` se do `Image` nevejde; reuse serializace/resize nic neušetří).
2. **`ICameraFrameProcessor`** — jedna sdílená platformně-nezávislá implementace (výpočet jede přes
   `NativeComputeUnit`), **per-kamera konfigurace** (projekce + Left/Right transform). `Process(CameraFrame)`
   se volá **synchronně v rámci kamery** a dopočte probability + grid. **Blokuje vlákno kamery** — to je
   žádoucí backpressure (kamera zpracuje, kolik stihne; ostatní snímky driver zahodí bez alokace).
3. **Kamery nejsou v pipeline přes `SensorSource`.** Běží vlastní vlákno (grab + `Process` → nejnovější
   frame v **poolovaných** bufferech). **`ControlLoop` je pulluje** (čte nejnovější grid pro řízení) a
   posílá frame na `Stream` pro záznam/UI. (Forward = jen neblokující `Post`; RT tik nezatěžovat víc.)
4. **Buffery kamery i kopie pro async odběratele (recorder, UI) jsou POOLOVANÉ s explicitním release** —
   recyklace, ne `new`. **Tvrdý požadavek** (jinak je refaktor zbytečný, viz níže).

**Proč:** Změřené GC pauzy **200–455 ms (~13 % snímků)** — periodické blokující gen2/LOH z per-snímek
alokací velkých `Image` (~1,8 MB/snímek × 30 fps ≈ 54 MB/s do LOH). Srovnání se starým **ARBot2**
(WPF/.NET 4.8) ukázalo, že tam to nevadilo **ne** frameworkem (`.NET 10` GC je lepší) ani recyklací
bufferů (starý app taky `new`oval per snímek), ale **architekturou**: pull + synchronní zpracování na
vlákně kamery + **jeden živý frame** + **málo vláken**. Nový async fan-out: 30 fps alokace, stejný frame
v mnoha (neomezených) frontách na mnoha vláknech → vysoký a dlouho žijící LOH churn + víc GC koordinace.

**Klíčový princip (jinak refaktor nemá smysl):** **GC tlak ≠ memcpy.** Zisk je v **recyklaci**, ne ve
vyhýbání se kopiím. Robot **vždy nahrává** (záznam je nutný pro zpětné prozkoumání) a odběratelé surového
framu jsou **dva** (recorder vždy, UI když otevřené) — takže „běžný stav bez kopie" ani „jeden vlastník"
neplatí. Řešení: **každý async odběratel má vlastní pool kopií** a po použití buffer **vrátí**; kamera
recykluje své buffery. Memcpy 1,5 MB ≈ 0,3 ms CPU a **nealokuje** (cíl je reused) → **~0 alokací/snímek**
v ustáleném stavu vs. dnešních ~54 MB/s. Kopie `new` každý snímek = jen posun alokace, bez zisku.
(Alternativa: refcountovaný sdílený pool bez memcpy; při málu odběratelích volíme per-konzument kopie —
jednodušší vlastnictví.)

**Důsledky / omezení:**
- Pod přetížením (recorder nestíhá disk) pool kopií vyschne → best-effort drop záznamu, nebo dočasný
  `new` (churn zpět). Ustálený stav 0.
- Mění model vizuální cesty z [record-replay.md](record-replay.md) (kroky 1–9). **Fúze** (reaktivní nad
  měřeními) a **řídicí smyčka** (periodická) zůstávají — pracují s malými zprávami.
- **`PolarTraversabilityGridMsg` zanikne** (grid je v `CameraFrame`); struktury (`PolarCell`, `RadialEdge`,
  klasifikace) i výpočet (`BuildGrid`, nativní transform, ekvivalenční test) **zůstávají**,
  `DepthTraversabilityProcessor` → `ICameraFrameProcessor`.
- `CameraFrame.ToData/FromData` + grid → **bump `FormatVersion`**.

**Sekvence (inkrementálně, ať se nerozbije naráz):**
1. `ICameraFrameProcessor` + grid v `CameraFrame`, voláno **synchronně v kameře**; zatím přes stávající Stream.
2. Konzumenti (robot-centric, overlay) na `CameraFrame.Grid`; `PolarTraversabilityGridMsg` pryč.
3. **Pull přes `ControlLoop`** + odpojit `SensorSource` pro kamery.
4. **Pooling** bufferů + per-konzument kopie s release (recorder, UI).

**Stav:** kroky 1–4 **naimplementovány** (build x64 i OrangePI + testy zelené). Kroky 1–2 ověřeny na HW
(1 kamera, `wait` avg 37→13 ms). Kroky 3–4 (pull přes `ControlLoop`, pooling + per-konzument kopie s release)
čekají na **HW ověření pod zátěží** (klíčová brána: `logs/traversability-timing-*.csv` — churn ~0, bez
periodických 200–455 ms špiček; integrita záznamu ve View bez tearingu). **Prováděcí plán (pro agenta):**
[plan-camera-vision-refactor.md](plan-camera-vision-refactor.md). **Odkazy:** [record-replay.md](record-replay.md),
`Src/ARBot.Common/Devices/{CameraFrame,CameraFramePool}.cs`, `Src/ARBot.Common/Runtime/{ControlLoop,ICameraPullSource}.cs`,
`Src/ARBot.Common/Vision/CameraFrameProcessor.cs`, `Src/ARBot/Robot/ARBotRuntime.cs` (HwCameraPullSource),
`Src/ARBot.Common/Communication/RecordingTarget.cs`, `Src/ARBot/ViewModels/ImageDocument.cs`,
analýza latence: `logs/traversability-timing.csv`, [devlog.md 2026-07-30](devlog.md).

### 2026-07-29 — Polární grid sjízdnosti z hloubkové kamery (robot-centrický, per-kamera)
Nový pipeline stupeň `DepthTraversabilityProcessor`: depth → point cloud → **polární grid** sjízdnosti
→ `PolarTraversabilityGridMsg`. Klíčová rozhodnutí návrhu:
- **Robot-centrický** (jen transformace kamery vůči tělu, ne světová póza) — detekce nezávisí na
  lokalizaci.
- **Per-kamera** grid s vlastním fitem roviny — redundance při výpadku kamery, mizí systematický
  z-offset mezi kamerami (různý pitch), v překryvu dva nezávislé hlasy pro kartézskou vrstvu.
- **Azimut = konstantní počet sloupců** (`ColumnsPerCell`, N=16 → 30 buněk), ne konstantní Δθ —
  celočíselné mapování obraz→buňka, dělitelnost šířky; reálné úhly z `Camera2DToCamera3D`.
- **Radiálně Δr = max(5 cm, pro cíl bodů)** — 5 cm blízko (návaznost na kartézský occupancy ~5 cm),
  roste s dálkou; **tvrdá podlaha 8 bodů → `Unknown`** (a `Unknown` ≠ `Free`, nezapisovat jako sjízdné).
- Buňka nese i **`Confidence`** (váha pro agregaci) a **`EdgeRange`** (sub-buňková náběžná hrana pro
  „vejde se robot" místo plného TSDF — 2D distance transform + přesná hrana).
- **Depth→cloud managed** (přes projekci), ne nativní `Segment2` (padá na x64) — plně testovatelné.
- **Proč tyto parametry:** hustota depth bodů na plochu klesá ~1/r² (konstantní úhlové vzorkování),
  polární grid s rostoucím Δr drží ~konstantní počet bodů/buňku; odvození řádek→vzdálenost viz
  [doc/traversability-grid.md](traversability-grid.md).
- **Zapojení do runtime:** v **Run** jako stupeň grafu (`ARBotRuntime.WireRun`), projekce líně z živé
  kamery + `Profile.Left/RightCameraTransform`. Ve **View** se grid **nepřepočítává, jen přehrává**
  zaznamenaný (rozhodnuto 2026-07-30) — přepočet ze záznamu odložen, protože živé intrinsics se
  nezaznamenávají (offline projekce by chtěla nominální intrinsics nebo rozšíření formátu `.rec`).
- **Vizualizace:** dokument je obecně **robot-centrický** (`RobotCentricDocument`/`RobotCentricControl`),
  grid sjízdnosti je první vrstva (časem RGB sjízdnost, okraje vozovky). Tvar robotu je ve sdílené
  `RobotGlyph` (parametr orientace + pozice) — použitelné i pro budoucí world view.
- **`RadialEdge { Range, Row }`:** radiální hrana nese metry **i řádek depth obrazu**, kde se láme →
  grid jde vykreslit přímo přes depth snímek (bez samostatného obrázku tříd, který by zbytečně nafukoval
  data). Overlay přes depth se tak počítá z `PolarTraversabilityGridMsg` (sloupce z `ColumnsPerCell`,
  řádky z `Row`).
- **Stav:** geometrie + klasifikace ověřeny syntetickým testem (kamera shora); prahy/šumový model
  se doladí na reálných datech.
- **Odkazy:** `Src/ARBot.Common/Vision/{DepthTraversabilityProcessor,PolarTraversabilityGridMsg,PolarGridConfig}.cs`,
  test `Src/ARBot.Common.Tests/Vision/DepthTraversabilityProcessorTest.cs`, registrace v `MessageCatalog.CommonDefaults`.

### 2026-07-25 — `Blob` → `ImageMsg`; obraz jako `Image`, bez `BlobType`/`Data`; komprese v serializaci
Původní `Blob` (BlobType + syrové `Data` + lazy JPEG) přejmenován na **`ImageMsg`** a přepracován:
nese přímo netypový **`Common.Image`** (pixel typ = identita, `PixelTypeName`), `Data` a `BlobType`
zrušeny. Serializaci obrazu řeší statické `ImageMsg.Write(bw, Image, Compression)` /
`ReadImage(bw)` (rekonstrukce přes `Image.Create` z uloženého názvu typu), komprese
`None/Deflate/Jpeg/Png` je per-zpráva ve vlastnosti `Comp`. Vizuální „druh" (`LayerKind`
Color/Probability/Depth) se v `MessageImageLayers` odvozuje z pixel typu (BGR32/RGB/BGR→Color,
Gray→Probability, Gray16→Depth) místo dřívějšího `BlobType`.
- **Proč:** čistší model (obraz je obraz, ne generický blob dat), self-popisný záznam a
  volitelná komprese na jednom místě; odstranění duplicitní identity (BlobType vs pixel typ).
- **Enablery:** netypový base `Common.Image` (z něj dědí `Image<T>`) + `Image.Create(name,w,h)`.
- **Rozsah:** aktivní cesta (`BackProjectProcessor`, `MessageImageLayers`, `ImageDocument`,
  katalog, recording limit `"ImageMsg"`, `ARBot.Record`) převedena; legacy `ToLogMessage`
  (LocalMap/GridNavigation…) převedeny na `Image<Gray>`; mrtvé/nekompilované ARBot2 soubory
  (Driver, MessageQueue komentář) ponechány. Testy převedeny, build 0 chyb, Common 200 / HAL 12.

### 2026-07-25 — Verzování zpráv: `Message.Verze` + větvení `FromData` podle uložené verze
Každá `Message` nese verzi formátu, ve kterém vznikla (`Message(name, verze)`). Rámec záznamu
verzi ukládá (`MessageWriter`: `MsgName:délka:Verze`) a `MessageReader` ji před `FromData` nastaví
na uloženou hodnotu. Pravidlo: `ToData` píše vždy aktuální layout; `FromData` větví podle
`this.Verze` a starší formát namigruje do aktuálního modelu; **při každé změně obsahu zprávy se
verzní konstanta zvedne** a přidá se čtecí větev pro předchozí verzi.
- **Vynuceno typem:** `SensorStateBase(int verze)` verzi **vyžaduje** (nemá bezparametrický ctor),
  takže každý senzorový stav musí předat svou konstantu (konvence `public const int FormatVersion`).
- **Proč:** dopředná kompatibilita — starý `.rec` musí jít přehrát i po změně zpráv.
- **Důsledek:** princip a I/O tok rozepsány v [record-replay.md → Verzování zpráv](record-replay.md).
  Dle tohoto principu je od 2026-07-25 hotová i serializace `CameraFrame` (`FormatVersion`,
  `FromData` větví podle `Verze`); surové framy se ale defaultně nezaznamenávají (limit 0, RGB je v
  záznamu jako JPEG `Blob`).

### 2026-07-25 — Run rozdělen na „Run without log" / „Run and log"; jméno záznamu `yyyyMMdd-HHmmss.rec`
Menu **Runtime** má dvě varianty spuštění: bez záznamu a se záznamem. „Run and log" pojmenuje
výstup automaticky `yyyyMMdd-HHmmss.rec` ve složce **`records/` v kořeni repa** (sidecar index
`.rec.idx` řeší runtime; složka se vytvoří). Kořen se hledá směrem nahoru přes marker `.git`
(`MainWindowViewModel.RepoRootOrBase`), fallback = `AppContext.BaseDirectory` (nasazení bez repa,
např. na Pi). `records/` je v `.gitignore` (velké binární logy se necommitují).
- **Proč:** dřívější „Run" volal `Start(Mode.Run)` bez cesty → runtime nenahrával. Uživatel chce
  vědomou volbu a bezklikové logování s časovým razítkem; záznamy mít na stabilním místě (ne pod
  `bin`, které se maže při Clean).
- **Důsledek:** `MainWindowViewModel.RunAndLog` + `RepoRootOrBase`, menu **Runtime → Run and log**;
  cesta se vypíše do Debug output. Přehrání přes **Runtime → View…**.

### 2026-07-25 — Paměť/poznatky výhradně v repu, žádná externí paměť
Poznatky, poznámky a rozhodnutí se ukládají jen do repa (`doc/*.md`, README, komentáře v kódu).
Externí „memory" úložiště harnessu (`~/.claude/…`) se **nepoužívá** — je mimo git a nejde sdílet
s týmem. Tento soubor vznikl jako „catch-all" na rozhodnutí, která nezapadají do konkrétního
doménového docu.
- **Proč:** potenciální spolupráce více lidí; CLAUDE.md se navíc čte na začátku každého sezení,
  takže repo je zároveň paměť napříč sezeními.
- **Důsledek:** CLAUDE.md = rozcestník „vždy v kontextu"; detaily v `doc/` (načítají se při práci
  v dané oblasti). Viz [CLAUDE.md](../CLAUDE.md).

### 2026-07-25 — Backpressure UI dokumentů: „latest-wins + Background flush" (povinný vzor)
Dokumenty přijímající data z `MeasurementArived` / `IMessageSink.Post` nesmí postovat na UI
vlákno každou zprávu — jen uloží nejnovější (starší zahodí) a koalescovaně naplánují jeden
`Flush` na `DispatcherPriority.Background`.
- **Proč:** producent (kamera ~30 Hz, IMU/motor ~100 Hz, backproject) přetékal dispatcher frontu
  → UI zamrzalo a zpracovávalo staré framy („stall → dávka stovek Hz → zpět"). `RelaySource`
  fan-out běží na vlákně producenta a nemá frontu, takže odběratel musí být neblokující.
- **Důsledek:** aplikováno v `CameraDocument`, `D435TestDocument`, `IMUDocument`, `GpsDocument`,
  `MotorControlDocument`, `ImageDocument` (dict pending per zdroj); `DebugOutputTool` obdobně.
  Vzor a šablona kódu: [Src/ARBot/Views/README.md](../Src/ARBot/Views/README.md).

### 2026-07-25 — DebugOutputTool: virtualizovaný list řádků místo jednoho `string`
Debug/Trace výstup drží `ObservableCollection<string>` zobrazenou virtualizovaným `ListBox`em
(dřív jeden velký `string` v `TextBox`).
- **Proč:** velký `TextBox` se při každé aktualizaci celý přeskládával (`BidiData` na UI vlákně)
  a s délkou logu ztrácel responzivitu.
- **Důsledek:** koalescované dávkové přidávání + ořez s hysterezí (`MaxLines`); render jen
  viditelných řádků. Soubor `Src/ARBot/ViewModels/DebugOutputTool.cs`.

### 2026-07-25 — Řídicí smyčka + UART odolné vůči nedostupným portům
Časovač `ControlLoop.Pump` má reentrancy guard (`Interlocked`), `Uart.ReOpen` je neblokující
(timestamp backoff místo `Thread.Sleep`), blokující čtení jde přerušit přes `IUart.CancelRead`
a `SensorBase.Process` má idle-backoff.
- **Proč:** při nedostupných COM portech blokoval `Drive()` ~3 s v `ReOpen` a `System.Threading.Timer`
  callbacky se překrývaly → exploze vláken (~180) a zamrznutí UI; blokující `Read` navíc věsel
  `SensorBase.Stop()` (`task.Wait()`).
- **Důsledek:** soubory `Uart.cs`, `UartSensorBase.cs`, `SensorBase.cs`, `ARBotRuntime.cs`,
  `SDC2160Ex.cs`/`SDC2160.cs`; test `ARBot.HAL.Tests/UartCancelReadTests.cs`. `Stop()` senzoru
  nejdřív nastaví `stopRequired`, pak `CancelRead()` (pořadí kvůli race).

### 2026-07-25 — Znovuotevírání dokovacích nástrojů přes sdílený `ReopenTool`
Nástroje (Sensors overview, Debug output) mají v `DockFactory` stabilní referenci a v menu
příkaz, který je znovuotevře přes společný `MainWindowViewModel.ReopenTool` (ošetřuje stavy
pinned/hidden/odpojený).
- **Proč:** `DebugOutputTool` se po zavření nedal znovu otevřít (nikde nedržená reference).
- **Důsledek:** `DockFactory.DebugOutput`, menu **Tools → Debug output**.

### 2026-07-25 — Nativní knihovna se staví CMakem a NENÍ v gitu
`NativeFuncs/bin/NativeLib.dll` (a `libNativeLib.so`) jsou build artefakty CMake, ne git.
Nesmí se mazat spolu s `bin`/`obj` — `ARBot.Common.csproj` je pro x64 kopíruje bez `Exists`
guardu, takže jinak build padá (`MSB3030`).
- **Proč:** zjištěno při čištění `bin/obj` (omylem smazána `NativeLib.dll`).
- **Důsledek:** postup rebuildu (vcvars + `cmake --preset windows-x64`) v
  [doc/build-and-platforms.md](build-and-platforms.md).

---

## Dříve učiněná rozhodnutí (kanonicky v doc/ nebo CLAUDE.md)

Rozhodnutí z dřívějška, jejichž odůvodnění je už rozepsané jinde — zde jen jako rozcestník
(přesná data viz git historie):

- **Build jen pod konkrétní platformou (x64 / OrangePI), ne AnyCPU** — kvůli nativním
  závislostem (Intel.RealSense). → [build-and-platforms.md](build-and-platforms.md), [CLAUDE.md](../CLAUDE.md)
- **Vlastní MSBuild platforma `OrangePI`** (ne `ARM64` = Windows-on-ARM, ne RID) a solution
  `.slnx` místo `.sln`. → [build-and-platforms.md](build-and-platforms.md)
- **Platformově dedikovaný HAL** (`HALWindows` 2.47 / `HALArmbian` 2.53, stejný namespace). →
  [architecture.md](architecture.md), [build-and-platforms.md](build-and-platforms.md)
- **Souřadnicové konvence:** world ENU + matematická orientace, body FLU. →
  [imu-and-frames.md](imu-and-frames.md)
- **EKF senzorická fúze** (přepis na generický `Ekf` → `EKFModel`, async replay). →
  [ekf-fusion.md](ekf-fusion.md)
- **Pipeline zpráv pro záznam/přehrávání** (`MessageSource`/`Target`, role, taps). →
  [record-replay.md](record-replay.md)
- **Při migracích nemazat starou/zakomentovanou implementaci, dokud ji nepotvrdí testy.** →
  [CLAUDE.md](../CLAUDE.md)
- **Jazyk: čeština** (komunikace, komentáře, dokumentace). → [CLAUDE.md](../CLAUDE.md)
