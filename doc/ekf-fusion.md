# EKF senzorická fúze

Rozšířený Kalmanův filtr pro fúzi senzorů (poloha, orientace, rychlost, úhlová rychlost).
Kód: **`ARBot.Common/Fusion/`**. Podrobný rozbor: [`doc/EKF_fuze_dokumentace.docx`](EKF_fuze_dokumentace.docx).

## Architektura

- **`Ekf`** — generická abstraktní třída (výpočet: predikce/korekce, Joseph form,
  čisté `PredictStep`/`UpdateStep` nad libovolným `(x,P)`; MathNet.Numerics).
- **`EKFModel : Ekf`** — konkrétní 2D model diferenciálního podvozku, stav
  **`[X, Y, θ, v, ω]`**, near-constant-velocity predikce, `Q(dt)` škáluje s časem.
  `v` i `ω` jsou **stavy** (fúze z více senzorů → robustnost vůči smyku).
- **Měřicí modely** (`IMeasurement`, `Measurements.cs`): poloha, orientace (wrap),
  rychlost, úhlová rychlost, poloha podél jedné osy (`AxisOffsetMeasurement`). Každé měření nese čas pořízení, `h/H/R` a residuum.
- **`AsyncFusionEngine`** — asynchronní zpracování dle času **pořízení** (capture):
  buffer uzlů `{měření, x, P}` + `dirtyFrom` (líný přepočet ocasu), out-of-sequence
  (opožděná měření z kamery) přes replay, okno historie ~1 s, `GetStateAt(t)`
  (predikce do budoucna i rekonstrukce minulosti).
- **NIS + gating** (`Gating.cs`): `NIS = dᵀS⁻¹d`; `GateMode.Reject` (zahodit) nebo
  `Soft` (nafouknout R → nikdy se nezasekne, sám se zotaví z výpadku). Bezstavové,
  skládá se s replayem. `AsyncFusionEngine.Diagnostics()` reportuje NIS per měření.
- ✅ **Brána na konečnost** (od 15. 9. 2026, nález auditu): měření s `NaN`/`±∞` v hodnotě
  nebo v `R` se do okna **vůbec nedostane** (`AsyncFusionEngine.Enqueue`, počítadlo
  `DroppedNotFinite` + rozpad po zdrojích) a krok, který nekonečno **vyrobí** (typicky
  singulární `S` při nulovém `R`), měření zamítne (`Ekf.UpdateStep`).
  ⚠️ **Gating na to nestačí a je to důvod, proč ta brána vznikla:** `nis > práh` je pro `NaN`
  **nepravdivé**, takže `NaN` projde jako platné měření — a jelikož se uzly bufferu při každém
  opožděném měření přepočítávají, zapeče se do checkpointů i do `xBase/pBase` a zpátky už cesta
  nevede. Jedno poškozené měření by tedy otrávilo filtr **natrvalo**. Zdroje jsou reálné:
  poškozený rámec z UARTu, `YprU = 0` ze senzoru, degenerovaná kovariance z korelace s mapou.
- **`SlipDetector`** — při nefyzikálním zrychlení kol nafoukne R odometrie.
- **`GeoReference`** (`ARBot.Common/Coordinates`) — počátek lokální ENU roviny
  (LLA, kde `[X,Y]=[0,0]`), převod LLA↔lokální metry přes ECEF.

## Konvence

Stav v **ENU** (X východ, Y sever), orientace **matematicky** (0 = východ, +CCW).
Zdroj R pro orientaci: `IMUState.OrientationUncertainty` z VN100 (viz
[imu-and-frames.md](imu-and-frames.md)). Detaily rámců: tamtéž.

## Jak filtr pozorovat

Co je o EKF vidět a kde:

| Co | Kde | Jak často |
|---|---|---|
| fúzovaná póza X, Y, θ, v, ω | `RobotStateMsg` → telemetrie, World pohled | každý řídicí takt |
| **nejistota σ polohy / x / y / kurzu / v / ω** | `RobotStateMsg.Covariance` → telemetrie a graf, viz [telemetry-view.md](telemetry-view.md) | každý řídicí takt |
| NIS a verdikt jednotlivého měření | `MeasurementDiagMsg` (zapíná `measdiag=`) → telemetrie | per měření |
| korekce z mapy včetně pózy, proti které se korelovalo | `MapCorrelationMsg` (verze 5) | per cyklus korelátoru |
| rozbory po jízdě | `ARBot.Analyze heading` / `sigma` / `corrections` | offline |

**Nejistota je pozorovatelná od 2. 9. 2026.** Kovariance ve `RobotStateMsg` tekla na Stream i do
záznamu už dávno, ale **nikdo ji nezobrazoval**, takže o vývoji filtru nebylo vidět nic. Převod na
σ dělá [`Fusion/StateSigma.cs`](../Src/ARBot.Common/Fusion/StateSigma.cs) (odmocniny diagonály `P`
podle rozvržení `EKFModel`: `IX=0, IY=1, ITh=2, IV=3, IW=4`); vrací `double?` a při chybějící nebo
rozpadlé kovarianci `null`, protože nula by lhala („filtr si je jistý"). Protože se nic neposílá
navíc, **σ jde pustit i na starší záznamy**.

`RobotStateMsg` je **vzorek koncového stavu** na řídicím taktu, ne krok filtru. To je dané tím, že
engine je **asynchronní s okny historie a zpětnými opravami** — „jeden krok" v něm nemá odpovídající
věc, a měření chodí různě rychle (IMU ~100 Hz).

> **Zpráva `EKFStepMsg` byla 25. 9. 2026 smazána.** Nesla celý krok klasického EKF
> (`P` před/po, `K`, `M`, `C`, `Q`, `R`, innovace) a sestavoval ji jen legacy `EKFModel3`
> z ARBot2. V ARBot3 ji nikdo neposílal. Na dnešní asynchronní engine její tvar **nesedí**: popisovala jeden
> synchronní krok. Kdyby se vnitřek filtru měl zveřejňovat (zisk `K` odpovídá na „komu filtr
> věřil"), je to úkol na **nový tvar zprávy**, ne na oživení téhle.

## Stav / poznámky

- Testy: `ARBot.Common.Tests/Fusion` (predikce, jakobián, Q, konvergence, fúze v/ω,
  smyk, wrap, OOSM replay, prune, NIS/gating).
- **Adaptivní odhad R/Q z reziduí je vědomě odložen** — je stavový a konfliktní
  s bezstavovým replayem; zatím per-měření R z kvality senzoru + fyzikální Q + NIS gating.
- **Legacy EKF z ARBot2** (`Common/EKF.cs`, `EKFStep.cs`, `Models/EKFModel2/3*`, spolu se starým
  modelovým rámcem `IModel`/`SimpleModel`/`ModelState(History)` a osiřelým `ARBot.Common.Tests1`)
  byl **25. 9. 2026 smazán** — do té doby jen vyřazený z kompilace. Nahradila ho fúze v `Fusion/`
  (testy + provoz na robotu). Kdyby byla potřeba referenční matematika, je v historii gitu.
  Týž den šly pryč i `EKFStepMsg` + `IEKFStepInfo`: v ARBot3 je nikdo nevyráběl a v žádném
  záznamu nejsou. Zůstal `IModelState`, protože ho používá nová fúze i regulátory.
- **Zbývá** (příště, v projektu `ARBot`): `SensorAdapters` napojující reálné senzory na
  engine + řídicí smyčka; ladění σ a prahů gatingu na reálných datech.

### Odometrická póza vedle globální (od 4. 10. 2026)

Fúze nese vedle stavu `[X, Y, θ, v, ω]` i **odometrickou pózu** `(OdomX, OdomY, OdomTheta)`
([`Fusion/OdomPose.cs`](../Src/ARBot.Common/Fusion/OdomPose.cs)) — soustava `odom` z ROS REP-105:
spojitá, korekce GPS / koridoru / korelace do ní neskáčou, za to driftuje. Je to fáze 1 tématu
`lp-grid-odometricka-soustava` (registr [ukoly.yaml](ukoly.yaml)): occupancy grid se ve výchozím
stavu kreslí globální pózou, takže každá korekce posune jeho obsah proti robotu, ačkoli se robot
nepohnul. Počítá se a nahrává vždy (rozhodnutí autora); lokální vrstva ji použije s
`localframe=odom` (fáze 2, viz [occupancy-and-local-planning.md](occupancy-and-local-planning.md)).

- **Není to stav EKF.** Deterministický integrátor mimo `P` a mimo update — jako stav s kovariancí
  by sdílel `v` a `θ` s `X/Y` a každý update GPS by ho přes zisk posunul skokem. Je součástí každého
  checkpointu `AsyncFusionEngine` (`Node.O`, báze `oBase`): v `EnsureValid` se mezi uzly integruje
  z `v`, `ω` **předchozího posteriorního** stavu týmž vzorcem jako `EKFModel.PredictState`, `Prune`
  ji zapeče do báze, přehrání zpožděného měření ji přepočítá spolu se vším (jedna časová osa).
- **Inicializace ji nepřeruší** (`InitializePosition` / `-Heading` přepíšou jen globální pózu);
  počátek `(0, 0, 0)` je tam, kde fúze dostala první měření.
- **Ven jde** v `RobotState` (`OdomX/OdomY/OdomTheta`, `OdomToWorld()` = transformace odom → svět)
  a v **`RobotStateMsg` verze 2** (`HasOdom`; verze 1 má nuly, ne odometrii; verze 3 z 24. 11. 2026
  přidala odhady chybových stavů senzorů, viz [plan-ekf-chyby-senzoru.md](plan-ekf-chyby-senzoru.md)). Telemetrie má sloupce
  `odom X/Y/theta` a `korekce posun/kurz` (velikost transformace = součet korekcí od startu).
- Testy `OdomPoseTests`: skok GPS ani kurzu ji nepohne, bez korekcí stojí transformace,
  out-of-sequence a `Prune` (oba případy) dají totéž do 1e-9, inicializace ji nepřeruší.
- ⚠️ **Prokluz kol do ní proteče celý** (fúze ho nepozná, viz níž) a v záznamech před skriptem
  motorové jednotky 2.1 nese i bias rychlosti z kol +1,9 %.
- Měřidlo: `ARBot.Analyze fusionreplay`, blok 10 (výsledky v registru u tématu).

### T265 (VIO): relativní yaw se používá jako ÚHLOVÁ RYCHLOST (2026-09-06)

**Dva nálezy naráz.** Za prvé: `hw.TrackingCamera` **nebyla vůbec napojená do pipeline** —
`BuildSensorSources` drátoval jen `hw.IMU`, `hw.GPS` a `hw.Motor`. T265 se přitom v `ARBotHW`
bezpodmínečně zakládala, běžela, otáčela librealsense pipeline a **její `MeasurementArived` nikdo
neodebíral**, takže její data neměla kam téct: ani do fúze, ani do streamu, ani do záznamu. Na
stránce se ukazovala jako senzor se stářím „—", což vypadalo jako porucha kamery. (Tím padá i
domněnka z DevLogu 3. 9. „T265 by přidala 200 Hz" — nepřidala by nic ani při plné funkčnosti.)

Za druhé, a proto to není jednořádková oprava: **T265 nemá magnetometr.** Její yaw je gravitačně
zarovnaný, ale otočený o **neznámou konstantu** proti severu (počátek = orientace při startu
pipeline). Naivní napojení by ho poslalo do fúze jako `HeadingMeasurement` a **vnutilo filtru
libovolně otočený svět** — tichá, těžko dohledatelná chyba.

**Jak se to řeší.** Zpráva teď nese `IMUState.HasAbsoluteHeading` (verze formátu **3**; starší
záznamy ho nemají a čtou se jako `true`, protože přesně tak se ta data tehdy chovala). VN100 ho má
`true`, T265 `false`. Pro relativní zdroj mapper:

- **neposílá kurz vůbec** (hlídá test),
- posílá **úhlovou rychlost z rozdílu yaw**: `(yaw₂ − yaw₁)/Δt`, protože v rozdílu se ta neznámá
  konstanta **odečte**. Je to rychlost z VIO, tedy dorovnaná obrazem, ne surový integrující gyroskop.
- **neposílá vlastní surový gyroskop** — byl by to týž fyzikální pohyb podruhé a filtr by si tu
  informaci započítal dvakrát.

**Okno místo derivace vzorek po vzorku.** T265 dává pózu 200 Hz; dělit šum yaw časem 5 ms znamená
zesílit ho dvěstěkrát. Na okně `RelYawWindowSec` (0,5 s) je z téhož šumu σ `√2·RelYawStd/okno`,
tedy o dva řády menší číslo. **Okna se nepřekrývají** (kotva se po každém měření posune na současný
vzorek) — překrývající se okna dávají korelovaná měření a filtr by si nadsadil informaci; tatáž past
a tatáž léčba jako u `MapCorrelator.MinPeriod`, viz
[map-correlation-localization.md](map-correlation-localization.md).

Při `Confidence = 0` (VIO ztraceno) se okno **zahodí a ukotví znovu** — po znovunalezení může yaw
skočit, takže rozdíl přes tu dobu je nesmysl.

⚠️ **Absolutní kurz z T265 takhle nevznikne, a to je záměr.** Její skutečná přednost je **nízký
drift** na minutách, a využít ji znamená přidat do stavu EKF **offset yaw** (`T265_yaw + offset =
ENU_yaw`) — což je přesně otevřený úkol „chyby senzorů jako stavy EKF" níž a je gatovaný měřením na
železe. Do té doby se do záznamu ukládají celá `IMUState` z T265, aby se ten offset dal změřit
offline.

⚠️ **`RelYawStd = 0,002 rad` je odhad, ne měření** — T265 hlásí kvalitu sledování, ne σ yaw.
Nastavit se to musí z dat ze zařízení. **Rychlost z T265 (`Velocity`) se zatím nepoužívá**: byl by
to slibný druhý zdroj dopředné rychlosti (lepší než odometrie na kluzku), ale bez měření proti
pravdě by to bylo ladění naslepo.

**Neověřeno na zařízení** — v simulaci T265 není, takže celá tahle cesta zatím běžela jen v testech.

### Kvalita GPS fixu: brána a sigma podle DOP (2026-09-06)

Do 6. 9. 2026 brala fúze **každý** fix, u kterého `GPSState.IsFixed` řekl „ano", a dala mu **vždy
tutéž** σ (`GpsPosStd`, 1,5 m). Počet družic a DOP přitom `GPSState` nese — jen se na ně nikdo
nedíval. Mise Robotour kritéria kvality má (`MinSatellites`, `MaxHdop` při armování depa), takže
fúze byla jediné místo, kde se fix bral bez otázek.

**Jak se to projevilo:** na robotu ujel odhad polohy **~570 m jedním směrem** rychlostí ~0,7 m/s,
zatímco robot **stál**. Že to netáhla predikce, bylo poznat z toho, že rychlost ve stavu byla nula —
`PredictState` posouvá polohu jen o `v·dt`, takže při `v = 0` ji hýbat nemůže. Zbývalo jediné:
poloha se táhla za měřeními, tedy za GPS.

**Léčba, dvě části:**

1. **σ se násobí DOP** (`sigma = GpsPosStd · max(1, DOP)`, parametr `gpsdopsigma=`). Tohle je ta
   podstatná: kvalita fixu je **spojitá** veličina a DOP je přesně ten násobek, o který geometrie
   družic zhoršuje přesnost — slabý fix tedy dostane malou váhu sám od sebe, místo aby se o něm
   rozhodovalo prahem ano/ne. `max(1, …)` proto, že DOP pod 1 by σ zmenšoval pod deklarovanou
   přesnost přijímače.
2. **Brána** na počet družic (`gpsminsat=`, výchozí 4) a DOP (`gpsmaxdop=`, výchozí 10). Má
   odstranit **nesmysl**, ne vybírat dobré fixy — zahodit GPS úplně je horší než jí dát malou váhu.

⚠️ **Neznámá hodnota není špatná hodnota:** přijímač, který počet družic nebo DOP nehlásí (nula),
branou **projde**. Jinak by stačil jeden nemluvný driver a robot by přišel o GPS docela.

Rozhodnutí dělá `DefaultMeasurementMapper.PositionRejectReason` / `PositionStd` — **veřejné
statické**, protože totéž potřebuje webový náhled, aby obsluha u robota viděla, že se GPS nebere
a proč. Dva kusy kódu, které si na tuhle otázku odpovídají samy, se dřív nebo později rozejdou.
Zahození se hlásí do `Trace` (tedy i do záznamu) s omezením na jednu hlášku za 10 s a hned při
změně důvodu — GPS chodí 5× za sekundu a zahozené fixy chodí v sériích.

⚠️ **Zároveň se opravilo mapování u-bloxu**, které tu bránu obcházelo úplně: `uBloxGps` jen
**přetypovával** `fixType` (UBX-NAV-PVT) na `FixQuality` (z NMEA GGA), ačkoli ty dva výčty spolu
nesouvisejí. Důsledek: **samotný mrtvý odhad** (`fixType = 1`, bez družic) se tvářil jako platný
`GpsFix` a fúze ho brala — a přesně takové řešení **ujíždí jedním směrem, i když robot stojí**.
Naopak **GNSS + mrtvý odhad** (`fixType = 4`, dobré řešení) se mapovalo na `Rtk`, které `IsFixed`
nepouští. Převod je teď výslovný, hlídá ho `UBloxFixQualityTests`. Pozor i na to, že u-blox plní
`Hdop` hodnotou **PDOP** (prostorový, vždy ≥ HDOP), takže proti němu je práh přísnější.

**Neověřeno na zařízení:** robot byl v době opravy vypnutý, takže se **neví, co ten přijímač
u těch 570 m vlastně hlásil**. Právě proto přibyla kvalita GPS do náhledu — příště to bude vidět
na stránce místo čtení kódu. Je možné, že fix hlásil dobré hodnoty a příčina je jinde.

### ⚠️ Rychlost z kol nadsazuje dráhu o ~1,9 % — razítka odometrie (změřeno 2026-10-01)

Fúze krmená **jen** rychlostí z kol ujede o **1,85–1,92 %** víc, než kola skutečně ujela (enkodéry),
ve všech čtyřech měřených jízdách (25. 9. a 29. 9. 2026). V provozu ji GPS poloha stahuje zpět, takže
póza je o 0–1,4 % před koly podle toho, jak silně GPS v dané jízdě táhne (`lok-fuze-poza-pred-koly`).

**Mechanismus.** `SDC2160Ex.GetMeasurement` bere razítko na **začátku** čtení, ještě před čekáním
na řádek `DI=`, a rychlost kola počítá jako `Δenkodér / Δrazítko`. Kontrolér přitom posílá
v pravidelné periodě — enkodér přibude v každém vzorku o stejných ~13,8 mm —, jenže řádky chodí po
sériové lince v dávkách a razítka mají vzor **12 / 12 / 9 ms**. Vzorek po krátkém intervalu tak hlásí
rychlost 1,334× průměru sousedů, po dlouhém 0,857×. Dokud se rychlost integruje tak, jak vznikla
(„hodnota platí zpětně za svůj interval"), chyba se vyruší přesně: integrál rychlostí = enkodéry na
1,000, a proto sedí i měření obvodu kola. **EKF ale měření drží dopředu** — vysoká rychlost po 9ms
intervalu platí i přes následujících 12 ms. Na periodě 12/12/9 to dělá +2,8 % (integrál dopředu
naměřen 1,032–1,034), filtr to vyhladí na +1,9 %.

| zdroj rychlosti pro EKF (jen `Odo/speed`) | 29. 9. Track | 29. 9. FreeRun | 25. 9. Track | 25. 9. FreeRun |
|---|---|---|---|---|
| pole rychlosti ze zprávy (dnes) | 1,0186 | 1,0192 | 1,0185 | 1,0186 |
| z enkodérů přes 2 vzorky | 1,0062 | 1,0063 | 1,0060 | 1,0061 |
| z enkodérů přes 3 vzorky (~33 ms) | **1,0008** | **1,0005** | **1,0004** | **1,0022** |

(dráha z EKF / dráha z enkodérů; poslední jízda má mezery až 1,6 s)

Rozklad podle zdrojů (`fusionreplay` blok 8, tětiva pózy / kola na přímých úsecích) potvrzuje, že
přebytek nevzniká v GPS ani v koridoru: bez GPS polohy, bez koridoru i jen z kol a IMU vychází
1,016–1,019, s GPS 1,00–1,01. Odometrická `ω` má tutéž vadu, ale gyro ji ~~přehlasuje ~30 : 1~~
přehlasovalo jen ~3 : 1 (kola nesla 24 % ∫ω při `OdoRateStd` 0,10, změřeno 10. 10.; od 11. 10.
`odoratestd=0.3` → 5,9 %, viz „Kola nesou ~24 %" níž).
Měří to `ARBot.Analyze fusionreplay`, bloky 8 a 9.

✅ **Léčba v kódu (1. 10. 2026, rozhodnutí autora): čas z motorové jednotky.** Skript v Roboteq
posílá před každým blokem telemetrie svůj čítač v ms (`T=`, modulo 10⁹ ≈ 11,6 dne) a `SDC2160Ex`
z něj bere interval pro rychlost kol i razítko vzorku. Převod na `TimeBase` dělá `DeviceClock`:
posun hodin = **minimum** z `příchod − čas jednotky` (latence linky je vždy ≥ 0), stoupat smí jen
rychlostí driftu krystalu (`MaxDriftPpm` 500), restart jednotky pozná podle skoku dopředu nebo
trvale vysoké latence (> 1 s déle než 2 s; dohánění dávky po zahlcení resync nespustí). Interval
razítek je pak interval jednotky a absolutní čas nese jen minimální latenci linky. Bez řádku `T=`
driver jede po staru. `MotorStateBase` verze 4 nese surový čas jednotky (`DeviceTimeMs`). Okno
rychlosti ve fúzi se nedělá. ⚠️ **Skript se musí nahrát do jednotky a vyjet** — blok 9 pak má
ukázat „pole rychlosti ze zprávy" ~1,000. Viz [decisions.md](decisions.md), 1. 10. 2026.

✅ **Protifakt nad záznamy (11. 10. 2026, `ARBot.Analyze predstih`):** jízda s opravou zatím není,
proto se oprava **napodobí**: z časů příchodu se odhadne perioda jednotky (ve všech devíti jízdách
**10,975–10,989 ms** — jednotka vzorkuje pravidelně), z ní čas jednotky, ten projde `DeviceClock`
jako v driveru a rychlost kol se spočte z enkodérů přes interval jednotky. Zdržené vzorky (dávka po
zahlcení linky) se od ztracených rozliší podle toho, jestli posun proti času příchodu po mezeře
**trvale** vzroste (minimum přes 5 s dopředu); ztracené byly jen ve dvou jízdách (29 a 33 period).
Kde v dávce chybí, z časů příchodu poznat nejde, proto se ztracené periody v okolí události rozdělí
vzorkům, které podle enkodéru nesou víc pohybu než jednu periodu (1. 10. by jinak zásek procesu
v 15:15:42 dal výstřelek 27 m/s, nález kontroly; po opravě je největší rychlost kola 1,99 m/s).
Fúze krmená jen `Odo/speed` pak ujede **1,0001–1,0004** dráhy z enkodérů (bez opravy 1,0185) a
tětiva pózy / kola je v jízdách po opravě obvodu kola **1,000–1,002** (Track 29. 9. 1,007; bez opravy 1,012–1,017).
Dopad na podélnou chybu proti GPS: [map-correlation-localization.md](map-correlation-localization.md),
„Předstih pózy před GPS".

### Prokluz kol fúze nepozná (2026-10-04)

Měřená kola jsou zároveň **hnaná** a motory jsou ve **zpětné vazbě** (viz níž, „Odometrie teče
i pod nouzovým zastavením"): kolo sleduje příkaz z rampy ve skriptu motorové jednotky, ať má
trakci, nebo ne. Při prokluzu na trávě nebo písku se točí stejně, jen robot ujede méně — **z kol
samotných se prokluz poznat nedá.** Proto se ani nepoužívá `SlipDetector` (hlásí prokluz podle
zrychlení kola nad mez; zrychlení kola je u nás vždy zrychlení rampy, takže by nevystřelil).
Postřeh autora 4. 10. 2026; že se `SlipDetector` nikde nevolá, ověřeno v kódu.

Prokluz jde poznat jen proti **nezávislé** referenci:

- **otáčení** — gyro proti `Odo/rate`; to fúze dělá, ale gyro kola ~~přehlasuje **~30 : 1**
  (`GyroRateStd` 0,02 při 100 Hz proti `OdoRateStd` 0,10 při ~91 Hz), takže smyk v zatáčce do
  kurzu neproteče~~. ⚠️ **Neplatí** (10. 10. 2026): to je informační podíl při `Q = 0`; s dnešním
  `Q` kola nesly **24 %** integrálu `ω` a smyk do kurzu protékal, viz další sekce. Od 11. 10. 2026
  nesou 5,9 % (`odoratestd=0.3`) a rozdíl gyro / kola se **hlásí jako prokluz** (`WheelSlipMonitor`);
- **dopředná rychlost** — Doppler z GPS (10 Hz, rozlišení zhruba procenta), akcelerometr (šumí
  a má změřenou chybu měřítka +6,9 %), kamera.

⚠️ **Dopřednou rychlost ale ve fúzi určují kola, ~300 : 1 nad rychlostí z GPS** (`OdoSpeedStd`
0,05 při ~91 Hz proti `GpsSpeedStd` 0,3 při 10 Hz). Ustálený prokluz tedy proteče do pózy celý
a stáhne ho jen GPS poloha se σ 30 m, tedy pomalu — další zdroj podélné chyby vedle obvodu kola
a razítek odometrie. Pro odometrickou pózu lokální vrstvy (`lp-grid-odometricka-soustava`) to
nevadí: za pár sekund paměti gridu je prokluz zanedbatelný.

### ⚠️ Kola nesou ~24 % úhlové rychlosti, ne ~3 % (změřeno 2026-10-10)

Tvrzení „gyro přehlasuje `Odo/rate` ~30 : 1" (výše i v tabulce „Co se škrtí a co ne") je
**informační podíl**. Platil by, kdyby `ω` byla konstanta (`Q = 0`). Filtr ale `ω` modeluje jako
náhodnou procházku se `SigmaAngAccel` = 2 rad/s². Gyro (100 Hz) a kola (91 Hz) se střídají po
~5 ms a za tu dobu naroste nejistota `ω` o `4·0,005 = 0,02 (rad/s)²`, tedy víc než `R` kol (0,01)
i gyra (0,0004). Rozhoduje proto **poslední měření**: po měření kol mají kola v posteriorní `ω`
váhu **0,67**, po gyru gyro 0,986, a kola jsou posledním měřením **45 % času**. `OdomPose`
i predikce `θ` integrují posteriorní `ω` drženou do dalšího uzlu, takže kola nesou **24 %**
integrálu.

Změřeno třemi nezávislými cestami (`ARBot.Analyze gyrokola`, pět záznamů 12. 9.–1. 10. včetně
Kola 3b a 4):

| cesta | podíl kol na ∫ω |
|---|---|
| filtr (θ, ω) jen s měřeními rychlosti a s časy ze záznamu | 23,9–24,0 % |
| celý engine, kolům podstrčeno +0,02 rad/s | 23,7–24,0 % |
| z událostí: `λ = (∫fúze − ∫gyro) / (∫kola − ∫gyro)` při otáčení rukou s koly stojícími (64 epizod, 12. 9.) | 0,230–0,239 (p10–p90) |
| totéž při smyku nebo kolech proti tělu (6 epizod, 1. 10. a Kolo 3b) | 0,24 |

Dopad:

- **Otočení rukou** 1. 10. v 15:27:34 (`lok-fuze-rucni-otoceni`): ∫ω zaostane za gyrem o **19°**.
  12. 9. (64 otočení rukou při kalibraci kompasu) až o **52°**. V `localframe=odom` je o tolik
  pootočený grid.
- **Zatáčky:** kola hlásí o **3–7 % víc** otočení než tělo (∫kola/∫gyro p50 1,033 / 1,054 /
  1,072 / 1,043; v Kole 3b p90 1,94, tedy kořeny a štěrk). Čtvrtina toho jde do kurzu: součet
  |∫fúze − ∫gyro| přes 74 zatáček Kola 3b je **120°**, tedy 1,6° na zatáčku.
  ⚠️ **Těch 3–7 % není smyk podvozku** (rozbor fáze 4, 25. 11. 2026,
  [plan-ekf-chyby-senzoru.md](plan-ekf-chyby-senzoru.md)): `gyrokola` integruje kola držením
  dopředu, což v záznamech bez času jednotky přidá vadu razítek ~+3,2 %, a do 26. 9. k tomu starý
  obvod kola +1,84 %. Po odečtení je ∫kola/∫gyro 0,995 a 1,001 (29. 9. a 1. 10.); fúze sama vidí
  z razítek ~+1,9 % (odhad podle `Odo/speed`). Chvost na Robotouru (p90 1,94) je hrabání kol.
- **Trvalý posun kol** o 1,15 °/s posune kurz fúze, který drží kompas, o 1,9–3,4° (p50).

**Chyba je v `OdoRateStd`, ne v `SigmaAngAccel`.** Přírůstky gyra za jízdy (sd 7,6–16,7 °/s za
10 ms proti 0,3–0,7 °/s ve stání) dávají ekvivalent `√q` **0,75–2,2 rad/s²** (τ 10–100 ms). Při
τ 0,5 s je to jen 0,3–0,7, takže `ω` je spíš zákmit než náhodná procházka. 2 rad/s² je tedy na
horní hraně, ne nesmysl. Jestli je ta rychlá složka pohyb těla (patří do `Q`), nebo šum gyra za
jízdy (patří do `R` gyra), z těchto dat rozlišit nejde; obě čtení ale berou váhu kolům, ne gyru.
Snížit `SigmaAngAccel` na 0,25 zhorší sledování gyra (zpoždění). Rozdíl kola −
gyro má přitom sd **0,10–0,19 rad/s v jízdě rovně a 0,17–0,29 v zatáčkách**. K tomu je systematický
zdánlivý „smyk“ 3–7 % (ve skutečnosti razítka a starý obvod, viz výš) a prokluz, takže
deklarovaných 0,10 rad/s jako bílý šum je málo.

| `SigmaAngAccel` | `OdoRateStd` | podíl kol | ∫ω − ∫gyro, otočení 1. 10. | Σ\|∫ω − ∫gyro\| zatáčky Kola 3b | RMS(ω − gyro) |
|---|---|---|---|---|---|
| 2 | **0,10 (do 11. 10.)** | 24 % | −19,0° | 120° | 1,5–3,6 °/s |
| 1 | 0,10 | 12,9 % | −10,2° | 65° | 0,8–2,0 °/s |
| 0,5 | 0,10 | 6,6 % | −5,2° | 33° | 0,9–1,2 °/s |
| 0,25 | 0,10 | 4,3 % | −3,4° | 22° | 1,7–2,7 °/s |
| 2 | **0,30 (od 11. 10.)** | 5,9 % | −4,7° | 31° | 0,4–1,1 °/s |
| 2 | 1,00 | 0,6 % | −0,5° | 3° | 0,08–0,14 °/s |

(RMS v čase `RobotStateMsg` přes čtyři jízdy; říká, kolik je ve fúzní `ω` něčeho jiného než gyra,
a u `SigmaAngAccel` 0,25 roste zpožděním.) Výpadek gyra je vzácný: nejdelší mezera 1,19 s
(zásek procesu 1. 10., `prov-zasek-procesu-1s`), jinak ≤ 0,09 s. I s `OdoRateStd` 1 by kola
`ω` za výpadku nesla, s časovou konstantou ~50 ms.

✅ **Od 11. 10. 2026 je `OdoRateStd` parametr `odoratestd=` s výchozí hodnotou 0,3** (rozhodnutí
autora, `lok-fuze-rucni-otoceni`); `0.1` vrací staré chování. `SigmaAngAccel` zůstává 2. Přehrávání
záznamu bez klíče `odoratestd` (`ARBot.Analyze fusionreplay`, `gyrokola`) použije 0,10, se kterou
robot jel (`FusionConfig.OdoRateStdLegacy`). Test `OdoRateStdTests` drží mechanismus: s 0,3 nesou kola
4–8 % integrálu `ω`, s 0,10 20–28 %. ⚠️ Na zařízení neběželo.

### ✅ Prokluz kol se hlásí (`WheelSlipMonitor`, od 2026-10-11)

Rozhodnutí autora 11. 10. 2026: rozdíl gyro / kola **hlásit jako prokluz**, fúzi neměnit (váhu
kol stáhl `odoratestd=0.3`). Hlídač `WheelSlipDetector` / `WheelSlipMonitor`
(`ARBot.Common/Diagnostics`, vzor hlídače uváznutí) porovnává úhlovou rychlost z kol (tentýž
vzorec, rozchod a znaménko jako `Odo/rate`) s gyrem (`IMU/gyro`, jen IMU s absolutním kurzem):

- **Průměr přes okno 0,5 s**, ne vzorek — rozdíl vzorek po vzorku má i bez prokluzu sd
  0,10–0,29 rad/s (vibrace těla, které kola nevidí).
- **Práh** `0,15 rad/s + 0,25·max(|ω̄kola|, |ω̄gyro|)`: poměrná část odfiltruje systematický rozdíl
  v zatáčkách (kola hlásí o 3–7 % víc otočení než tělo; ⚠️ podle rozboru fáze 4 je to hlavně vada
  razítek a starý obvod kola, ne smyk).
- **Epizoda začne**, když je rozdíl nad prahem aspoň 0,3 s **a** otočení podle kol a podle gyra se
  rozešlo aspoň o **10°**; **skončí** po 0,5 s pod polovinou prahu. Délka a začátek epizody jsou
  z **kumulativního rozdílu se znaménkem** (čas 10 % a 90 % celku, délka = rozdíl / 0,8): vibrace
  gyra se v něm vyruší, kdežto součet |rozdílu| z 0,15s prokluzu udělal 1,5 s.
- **Mezera v datech** nad 0,1 s (zásek procesu 1. 10. 2026, `prov-zasek-procesu-1s`) se
  nevyhodnocuje — držená poslední hodnota by jinak vypadala jako prokluz. Úhly epizody se počítají
  dál hned po mezeře (ztratí se jen mezera sama), epizoda skončí až po 1 s bez dat, i když jeden
  zdroj přestane chodit úplně, a při zastavení runtime se probíhající prokluz ohlásí do Trace.
- **Druh:** kola stojí a robot se otáčí (rukou, tlačení), kola hrabou (víc než robot), kola proti
  robotu, smyk (robot víc než kola). Kdo „stojí", se rozhoduje i poměrem (pod pětinou druhé strany):
  1. 10. se při uváznutí kola otočila o −49° a tělo o +6° — to je hrabání, ne „proti".

**Kam se hlásí:** do Trace jeden řádek za skončenou epizodu (nejvýš jednou za 5 s, další se
ohlásí souhrnem), do záznamu `WheelSlipMsg` (začátek, 1 Hz, konec s délkou a integrály), do
hlavičky stránky náhledu (probíhající oranžově, skončená ještě 30 s) a do telemetrie (sloupce
„prokluz…").

**Přehrání nad 50 záznamy 2. 9.–1. 10. 2026** (`ARBot.Analyze prokluz`, tentýž kód; 3,4 h jízdy):
**74 epizod**, z toho 63 ve stání (otáčení rukou při kalibraci kompasu, uváznutí, kdy kola hrabou
na místě) a 11 za jízdy (kola hrabou 14. 9. o 237° proti tělu −12°, smyk v Kole 3b, otočení
1. 10. v 15:27:35). Prahy jsou stabilní: varianty (abs 0,1–0,3, rel 0,15–0,4, okno 0,3–1 s,
minimum 0,1–1 s, minimální rozdíl 0–20°) dávají 50–82 epizod. Podmínka 10° vyřadila osm
nejasných epizod 5–10° (např. rozdíl, který se vyrušil). Nezávislá kontrola (workflow, čtyři
pohledy s ověřením) našla v první verzi vady v délce epizody, v úhlech po mezeře v datech
a v konci epizody při výpadku senzoru a testy, které procházely ze špatného důvodu; opraveno,
31 testů hlídače a každé jeho pravidlo hlídá aspoň jeden test (ověřeno mutacemi). ⚠️ **Na zařízení
neběželo** — ověřeno testy a přehráním záznamů; při `mission=magcal` hlásí otáčení rukou podle
očekávání.

### Odometrie teče i pod nouzovým zastavením (2026-08-27)

Do 27. 8. 2026 `DefaultMeasurementMapper` pod nouzovým zastavením odometrii **zahazoval**. Zrušeno
(argument autora): řídicí jednotka má pod stopem příkaz **stát** a motory jsou řízené pozičně ve
zpětné vazbě, takže kola nemohou hlásit nic než nulu — stop odometrii nezhoršuje. Odnesení robota je
navíc stejně možné bez stopu, takže se tím ty dva stavy nerozliší.

**Proč to bylo drahé:** pod drženým stopem neměl filtr **žádnou vazbu na rychlost** (stav má `v` i
`ω`), takže rychlost driftovala a polohu tahal šum GPS. Za desítky sekund stání se odhad rozešel
o metry — v misi Robotour, která stop drží celé servisní okno, to bylo vidět jako poskakující robot
na mapě. Pro srovnání: jízda s tekoucí odometrií má chybu pózy p50 0,164 m.

⚠️ **Zbývající děra:** chybová větev driveru vyrábí `MotorStateBase(true, 0, 0, …)`, takže po selhání
parsování dostane filtr „stojím", i když se robot může pohybovat. Rozlišovat se má „měření vs. zástupný
rámec po chybě", ne stop — viz [decisions.md](decisions.md), 27. 8. 2026.

### GPS kurz je druhá absolutní reference — a sám nestačí (2026-08-25)

**Co se přidalo:** `DefaultMeasurementMapper` dělá z GPS kurzu měření `GPS/heading`. Dva zdroje,
které nejsou totéž:

- `GPSState.Orientation` = skutečný **kurz vozidla** (dvouantenový přijímač, `uBlox HeadVeh`).
  Platí i při stání, σ konstantní (`GpsHeadingStd`). Má přednost.
- `GPSState.DynamicOrientation` = **kurz nad zemí** (course over ground) z vektoru rychlosti
  (`uBloxGps` jako `atan2`). Jen nad `GpsMinSpeed`.

**σ se počítá, nezadává:** `σ = max(GpsHeadingStd, atan2(GpsCrossTrackStd, v))`. Kurz nad zemí není
měřená veličina, je to `atan2` z vektoru rychlosti, takže jeho nejistota **závisí na rychlosti** —
při 0,5 m/s je to 31°, při 3 m/s 5,7°. Konstantní σ by tu závislost zahodila a při pomalé jízdě by
filtr věřil něčemu skoro náhodnému. `GpsHeadingStd` je **podlaha** (fyzický strop přijímače).

**Jízda vzad je vyloučený stav:** kurz nad zemí je při ní o 180° jinde a rychlost nad zemí je bez
znaménka, takže to z fixu nejde poznat. Vyžaduje se kladná rychlost nad prahem — lepší žádné měření
než měření 180° vedle.

#### Proč to samo nestačí (naměřeno)

Motivace byla, že fúze měla **jedinou** absolutní referenci kurzu, takže bias kompasu neměla proti
čemu změřit: při `imubias=3` zůstala chyba kurzu na 3,0° a odhad seděl na IMU na **100 %** — kompas
kurz **definuje**, ne váží. GPS kurz je přitom nevychýlený (**+0,20°** proti pravdě při šumu 5,02°)
a rozpor `IMU − GPS` je vidět jako **+2,9°**, tedy na 3σ stačí ~30 vzorků = **6 s jízdy**.

Po zapojení ale **`GPS/heading` teče a nic nezmění** — 204 měření za běh, všechna přijatá, chyba
kurzu 2,98°, odhad na IMU pořád 100 %. Důvod je v poměru vah:

| | σ | kadence |
|---|---|---|
| `IMU/heading` | **0,017 rad** (1,0°) | 100 Hz |
| `GPS/heading` | 0,245 rad (14,0° při 1,2 m/s) | 5 Hz |

To je **208× na vzorek** × **20× v kadenci** ≈ **4 000:1**. A i při σ srovnané s naměřeným šumem
(5,0°, tedy `atan(0,1/1,2)`) zbývá **~520:1**.

> **Jádro je v tom, co σ kompasu popisuje.** 0,017 rad je jeho **krátkodobý šum**, ne jeho **bias**.
> Filtr proto věří kompasu na 1°, i když se ten kompas mýlí o 3° **trvale** — a žádné množství
> nevychýlené, ale hlučnější reference to nepřeváží. Sčítat víc absolutních referencí problém
> neřeší; musí se změnit, **co ta σ znamená**.

Souvislost s korelací mapy (tamtéž „korekce kurzu je ve fúzi bezmocná"):
[map-correlation-localization.md](map-correlation-localization.md). Měří to
`ARBot.Analyze heading`.

### Otevřený úkol (→ registr): chyby senzorů jako stavy EKF

Stav a data vede [registr úkolů](ukoly.md); tady je jen seznam, co se téhle oblasti týká.

✅ **Od 24. 11. 2026 je plán po fázích v [plan-ekf-chyby-senzoru.md](plan-ekf-chyby-senzoru.md)**
(gyro, kompas, GPS, odometrie, náklony; rozhodnutí autora: každý stav za parametrem a vypnutý do
A/B). **Hotová je infrastruktura a fáze 1, bias gyra s detekcí klidu** (`ekfgyrobias=`,
`ekfstill=`, `RobotStateMsg` verze 3, `ARBot.Analyze chybyab`). Zůstává vypnutá:
- bias kompenzovaného gyra se nechová jako pomalá náhodná procházka, v klidu po startu je jiný než
  za jízdy;
- A/B nad pěti jízdami: s klidem kurz bez referencí dvakrát zlepšil, jednou zhoršil (29. 9.)
  a dvakrát nechal beze změny;
- na běžném kurzu s kompasem je rozdíl ≤ 0,5°.

✅ **Týž den i fáze 2, bias kompasu** (`ekfcompassbias=`, Gauss–Markov 4° / 600 s, ve stání bez
predikce, alarm nad 15° do `Trace`; `ARBot.Analyze kompasab`). A/B nad 12 jízdami je podmíněně
přijatelné:
- kde je kompas vedle, stáhne |p50| o 1,2–2,8° (29. 9. 4,21 → 1,38°), v extrému 23. 9. p90
  39 → 14°;
- zdravé jízdy mění o ±0,3°;
- bez koridoru je jedna regrese (27. 9. +1,4°).

Vypnuté, zapnutí rozhodne autor.

Text níž je historie úkolu.

- **[Chyby senzorů (bias kompasu a gyra) jako stavy EKF](ukoly.md#lok-bias-senzoru-jako-stav-ekf)** —
  místo aby se kompas a ostatní absolutní reference přehlasovaly, odhadovat chybu jednotlivých
  senzorů jako stav `x = [X, Y, θ, v, ω, b_kompas, b_gyro, …]`: kompas pak měří `θ + b_c`, gyro
  `ω + b_g`, oba biasy jako náhodná procházka s malým `Q`, a absolutní kurz pinuje `GPS/heading`.

  **Proč to není jen ladění σ.** Zvýšit `CompassHeadingStd` na řádově stupně je jednořádkové, ale je to
  fudge: filtr pak kompasu nevěří ani krátkodobě, kde je dobrý. Bias jako stav odděluje „krátkodobý
  šum" od „trvalé odchylky", což jsou dvě různé věci, které dnes popisuje jedno číslo.

  **Observabilita je změřená:** `b_gyro` je observabilní z jakékoli absolutní reference kurzu (stačí
  kompas), `b_kompas` z `GPS/heading` — v simulaci na 3σ za 6 s jízdy. Námitka, že by bias musela
  pinovat korelace s mapou (která má vlastní vadu, takže by stav pojedl chybu korelátoru), padla:
  GPS kurz je nezávislý na magnetometru i na mapě.

  **Gate: nejdřív potvrdit na reálném HW, jestli je to vůbec potřeba.** Všechno výše je změřené
  v simulaci, kde ten 3° bias kompasu vnutil člověk parametrem `imubias=3`. Jestli má skutečný VN100
  v téhle montáži bias, je empirická otázka o tom železe — a když ne, je to zbytečná složitost ve
  stavovém vektoru, na kterém visí všechno ostatní. Změřit to jde jízdou bez čehokoli nového:
  `dotnet run --project Src/ARBot.Analyze -p:Platform=x64 -- heading Records/<zaznam>.rec` — report
  umí běh bez ground truth a tiskne `IMU yaw − GPS kurz` (střední hodnotu, šum a kolik vzorků je
  potřeba na 3σ); stačí, že jsou to dvě nezávislé absolutní reference. Přístroj je ověřený proti
  známé odpovědi (`--nogt` nad simulačním záznamem, kde pravda existuje, ale zahodí se): ohlásil
  střední rozpor 2,78° proti vnucenému biasu 2,99°, tedy shoda do 0,2°, a odhadl potřebu 29 vzorků
  = 5,8 s jízdy.

  **Podmínky pořízení:** jízda nad prahem rychlosti (kurz nad zemí při stání neexistuje) a nejlépe
  smyčka nebo aspoň dva různé kurzy. Bias magnetometru je vázaný na tělo robota, takže se s kurzem
  otáčí; deklinace nebo chyba v převodu rámců je vázaná na svět, takže nerotuje — bez otočení se to
  nerozliší (tentýž rozlišovací znak používá [map-correlation-localization.md](map-correlation-localization.md)
  na „bias z montáže kamer vs. posun mapy"). Rozpor řádu stupňů, který rotuje s kurzem ⇒ bias
  kompasu je skutečný a úkol má smysl; rozpor pod ~0,5° ⇒ zavřít jako nepotřebné a `GPS/heading`
  nechat jen jako druhou referenci pro případ výpadku magnetometru.

  **První měření na zařízení gate nezavřelo:** nad `records/test/20260906-082403.rec` vyšlo
  `IMU yaw − GPS kurz` = −59,2° a `odhad − IMU yaw` = −0,01° ± 0,21° — na skutečném železe platí
  totéž co v simulaci, kompas kurz definuje, a poměr 4 000:1 je tím potvrzený na HW. Těch 59° ale
  není bias, který má pojmout stav, je to porucha: týž senzor měl o čtyři dny dřív rozpor
  −0,25° ± 4,3° a magnetické pole se mezitím nezměnilo (rozbor v [imu-and-frames.md](imu-and-frames.md)).
  Stav v EKF by takovou chybu schoval, ne opravil, a `GPS/heading` s σ 14° ji stejně nepřetáhne.
  Rozhodnout to může jen záznam se smyčkou a se zdravým kompasem; teprve na něm se ukáže, jestli má
  VN100 bias řádu stupňů, kvůli kterému by se stav vyplácel.

## Medián kurzu ze zdrojů (způsob ARBot2) proti EKF (změřeno 2026-11-25)

Před EKF určoval robot kurz **mediánem přes zdroje** (VN100, GPS, koridor, T265). `ARBot.Analyze
kurzmedian` to přehraje nad záznamem: v každém okamžiku poslední platná hodnota každého zdroje
(yaw VN100 do 0,1 s, kurz GPS nad zemí do 0,3 s při ≥ 0,8 m/s, kurz z koridoru do 1 s,
rekonstruovaný ze záznamu jako `PoseTheta − HeadingDisagreementRad`) a kruhový medián (ze dvou
hodnot kruhový průměr). Proti tomu EKF jak jela (V0), s biasem kompasu jako stavem (V1,
`ekfcompassbias`, fáze 2), s podlahou σ kompasu 10° (V0 k10) a každá i bez GPS kurzu (-h).
Souhrn přes jízdy: `python doc/skripty/kurzmedian/souhrn.py <adresář výstupů>` (exaktní znaménkový
a Wilcoxonův test po jízdách, bootstrap mediánu rozdílů). 20 jízd 12. 9. – 1. 10. 2026 a Robotour;
**`20260917-160558` je vyřazená** (kompas nefunkční, VN − GPS ±150°, přehraný koridor se liší od
jízdy), **slabé** jsou jízdy s M10 nad 0,1° (12. 9. obě, přehrání je 0,7–3° od jízdy) nebo pod 300
referenčními body (23. 9. `144934`, `145648`, 27. 9., Kolo3a). Čísla níž jsou z 19 jízd, závěry
drží i bez slabých.

⚠️ **První verze rozboru (týž den) tvrdila, že medián je s GPS přesnější než EKF (16 z 20 jízd) —
to byl artefakt reference**, našla to adversariální kontrola. Reference byl směr posunu GPS polohy
(Disp) na přímých úsecích: medián bere GPS kurz z **téhož fixu**, kolem kterého se počítá tětiva
reference, a Disp ani Doppler nevidí kývání těla v okně ±1 s (EKF a VN ho z gyra sledují, proti
Disp se jim to počítá jako chyba); a přímé úseky nad 0,8 m/s jsou právě tam, kde medián GPS kurz má.
Proto `kurzmedian` měří i proti třem férovějším referencím (bloky 3–5):

| srovnání, p90 \|e\| (A − B, záporné = A lepší) | zdravé jízdy (10) | špatný kompas (9) |
|---|---|---|
| blok 1, Disp na přímých úsecích: medián − V0 | −0,50° (8 : 1) | −2,39° (7 : 2) |
| blok 1: medián − V1 | −0,31° (6 : 3), p 0,38 | +4,79° (2 : 7), p 0,07 |
| blok 3, Disp + kývání těla: medián − V0 / − V1 | −0,05° / −0,04°, remíza | −2,36° / +5,40° |
| blok 4, kurz z koridoru (6 + 1 jízda): medián − V0nk / − V1nk | +0,29° / +0,22° | 1. 10.: +3,0° / +5,9° |
| blok 5, celá jízda (gyrem přemostěná reference): medián − V0 / − V1 | −0,11° / +0,05° | −0,77° / **+6,49°** (1 : 8), p 0,027 |
| blok 5, jen kde medián GPS kurz nemá: medián − V1 | +2,02° | **+16,8°** (0 : 8) |
| \|p50\| (bias): medián − V1 | +0,36° (1 : 9), p 0,014 | +3,23° (1 : 6) |
| plynulost, p99 skoku za 0,1 s: medián − V1 | +2,4° (0 : 10) | +5,3° (0 : 9) |

(medián rozdílů po jízdách, v závorce počet výher A : B; p = exaktní Wilcoxon)

- **Na zdravých jízdách je to remíza** — náskok mediánu proti Disp (0,3–0,5°) zmizí po opravě
  o kývání těla, proti kurzu z koridoru (nezávislý na GPS i VN) je medián o ~0,3° horší a přes
  celou jízdu vyrovnaný. **Bias (|p50|) má V1 menší** na 9 z 10 jízd.
- **Kde je kompas vedle, V1 vyhrává zřetelně**, hlavně mimo přímé úseky: přes celou jízdu p90
  o 6,5° (medián rozdílů), tam, kde medián nemá GPS kurz (pomalu, zatáčky), o 17° — medián tam
  spadne na samotnou VN100. Na přímých úsecích (blok 1) je výhra V1 nejistá (p 0,07), protože tam
  medián VN chybu GPS kurzem napůl stáhne.
- **V1 je proti V0 lepší** (12 : 2, p 0,009; na špatném kompasu 8 : 1, na zdravých neutrální),
  V0 k10 pomáhá jen na špatném kompasu (9 : 0) a na zdravých nic nemění — vysvětlení „medián vyhrává
  tím, že dává GPS kurzu půl hlasu“ tedy platí jen pro špatný kompas.
- **Plynulost: medián prohrává na všech 19 jízdách** (p99 skoku za 0,1 s o 2–5° horší, 1–56 skoků
  nad 3° za minutu proti ~0 u EKF). Výjimka: medián bez GPS a bez koridoru je samotný yaw VN100,
  a ten je plynulý (metrika ho navíc zvýhodňuje, porovnává se s gyrem téhož senzoru).
- **Odpověď na otázku „dorovná EKF s biasem kompasu přesnost mediánu?“: ano** — na zdravých
  jízdách je vyrovnaný s menším biasem, na špatném kompasu lepší, a plynulost EKF si nechá.
- ⚠️ **Kde V1 selže:** jen při nefunkčním kompasu — 17. 9. ujede `b_c` na −147° se σ ~1° (hlásí to
  `CompassBiasAlarm`; nepoužitelná je tam i V0). Na 23. 9. `144934` / `145648` je V1 od V0 dál než 15°
  po 44 % / 67 % jízdy, ale **to je chyba V0**: V1 je tam blíž GPS kurzu ve 1 201 z 1 201 a 968 z 976
  vzorků a jen zaostává za rychlým ujížděním VPE (opraveno 25. 11. 2026 večer; vyhodnocení pro provoz
  v [plan-ekf-chyby-senzoru.md](plan-ekf-chyby-senzoru.md)).
- ⚠️ **Poučení pro měřidla:** reference z GPS na přímých úsecích (`HeadingPoints`, Disp i Doppler)
  zvýhodňuje odhady, které GPS kurz berou, a trestá okamžitý kurz těla. Totéž se týž den ukázalo
  u kurzu z pole ([plan-ekf-faze5-naklony.md](plan-ekf-faze5-naklony.md) § 2.8: s posunem reference
  až o 0,6 s se zlepšuje i VN yaw). Rozdíly pod ~1° proti takové referenci nerozhodují.
- T265 v porovnání není (od 13. 9. odpojená); kurz z koridoru je ze záznamu, tedy s přiřazením hrany
  od fúze, která tehdy jela; přesná pravidla mediánu v ARBot2 (stáří, prahy) v repu nejsou.
  Reference přemostěná gyrem má chybu přemostění p90 2,7–8° (27. 9. 21°), stejnou pro všechny
  odhady.

## Hlídač rozchodu GPS s pózou (od 2026-11-25)

S `gpsposstd=30` GPS pózu skoro netáhne: podélnou polohu nese mrtvý odhad, příčnou koridor. Póza
se tak může od GPS odnést o desítky metrů a do 25. 11. 2026 to nic nehlásilo. Hlídač
`GpsDivergenceMonitor` (`ARBot.Common/Diagnostics`, téma `lok-gps-rozchod-s-pozou`) to hlásí
a fúzi nemění. Vznikl místo fáze 3 plánu chyb senzorů, kterou autor 25. 11. odložil
([plan-ekf-faze3-gps.md](plan-ekf-faze3-gps.md)), a stav EKF nepotřebuje.

- Bere jen fixy, které by vzala fúze (`PositionRejectReason`), a páruje je s pózou v čase fixu
  (interpolace mezi dvěma `RobotStateMsg`). Do okna 30 s jde rozdíl `fix − póza`.
- Rozhoduje **medián** složek, ne průměr. Brána fixu hlídá jen druh fixu, počet družic a DOP,
  takže jednotlivý úlet polohy s dobrým DOP projde; medián je odolný až do poloviny okna.
- Alarm: medián nad **10 m** aspoň **30 s**, konec pod 6 m aspoň 30 s. Mezera mezi spárovanými
  fixy delší než 5 s (brána fixy odmítá, výpadek GPS) držení přeruší, takže „drží 30 s“ znamená
  30 s pozorování. Skok pózy nad 5 m + 3 m/s · Δt (inicializace polohy) okno zahodí a alarm ukončí.
  Korekce z koridoru skokem nejsou (provozní profil je omezuje na 0,5 m/s, a i bez limitu byly
  na Robotouru kroky 0,6–4 m).
- Hlásí do Trace (začátek a konec, rozklad podél a napříč kurzu pózy: „GPS je 16,1 m před a 23,9 m
  vpravo“) a na stránku náhledu: oranžový řádek v hlavičce a v tabulce „GPS proti póze“ i bez alarmu.
  Při výpadku GPS běžící alarm ze stránky nezmizí, ukáže se s posledním číslem a „bez čerstvých fixů“.

**Prahy z přehrání** (`ARBot.Analyze gpsrozchod --sweep=`, 33 záznamů s mapou 12. 9.–1. 10. 2026,
bez `20260918-155329` a Kola 2). ⚠️ Přehrání bere **zaznamenané** pózy, fúze se znovu nepouští:
prahy jsou tedy změřené proti pózám tehdejších binárek a většina epizod plyne z vad, které jsou
mezitím opravené. Kolik falešných alarmů dá dnešní binárka, změřené není.

| práh [m] | 4 | 6 | 8 | **10** | 12 | 15 | 20 | 30 |
|---|---|---|---|---|---|---|---|---|
| epizod | 32 | 24 | 18 | **14** | 8 | 6 | 4 | 2 |
| s alarmu | 8 235 | 5 325 | 3 342 | **2 019** | 1 282 | 718 | 319 | 136 |

- **Záznamy bez epizody při 10 m** (19 z 33) mají medián nejvýš 0,8–10,1 m. Rezerva je malá:
  Kolo 3b má maximum 10,1 m, jen ne 30 s v kuse. Mezi nimi je `20260917-161234` bez jediného
  vyhodnoceného okna a pět záznamů jen se stáním. A jsou mezi nimi i jízdy s rozbitým kompasem
  (14. a 16. 9., železo kabelů ke kamerám): rozchod se na nich nenasčítal nad 5,5 resp. 7,0 m,
  takže hlídač porušený kurz nehlásí, dokud se neprojeví v poloze.
- **Epizody při 10 m** (14 záznamů) a jejich příčiny, kde jsou v repu doložené:
  - porucha kurzu 23. 9. (73 m a 45 m); `CompassBiasAlarm` se v A/B nad 12 jízdami spustil jen
    na `20260923-144934` a `20260929-151634`;
  - rozbitý kompas 17. 9. odpoledne před novou kalibrací (`160558`: 44–59 m; kompas +61°,
    `lok-assoc-velka-sigma-soubezna-ulice`) a mise `magcal` téhož dne (`161759`: 11,5 m ve stání
    při otáčení rukou, bránou prošlo 645 z 1 618 fixů);
  - obvod kola a razítka odometrie 25. 9. (`142428` 13 m, `144658` až 22 m, póza před GPS,
    roste ~1 m/min; `lok-odometrie-obvod-kola`, `lok-fuze-poza-pred-koly`);
  - nejednoznačné přiřazení k sousednímu úseku 29. 9. (póza ujela od GPS příčně až o 10 m v Tracku
    a 16 m ve FreeRunu, `lok-assoc-sousedni-usek`; přehrání 10,5 a 17,0 m, na `151634` navíc VPE);
  - drift z razítek odometrie 1. 10. (11 m, `lok-fuze-poza-pred-koly`);
  - GPS: depo mezi domy 19. 9. (Kolo 1b a 1c, 13 a 17 m ve stání, DOP z přehrání 1,8–2,4) a 27. 9.
    (`172546`: GPS celou jízdu ~4,7 m od osy cesty, póza na cestě drží koridor; alarm v +195 s při
    DOP 2,2);
  - neověřeno: Kolo 3a (17 m).
- **Souběžná ulice:** posun fixů o 24 m vnesený do tří jízd bez epizody (dva směry) hlásí alarm
  ve všech šesti zkouškách **45 s** po vnesení: medián se překlopí v půlce okna, pak 30 s drží.
  Při 1,5 m/s je to ~70 m jízdy. ⚠️ Je to **skok**, který zaznamenaná póza nesleduje. Skutečná
  souběžná ulice vzniká postupně (koridor táhne pózu nejvýš 0,5 m/s), takže alarm přijde později,
  odhadem ~65 s; bez koridoru zase GPS pózu pomalu stahuje a rozchod se může zmenšit dřív, než
  uplyne 30 s. Ani jedno se přehráním fúze neměřilo.
- **Práh podle DOP** (`OnPerDopM`) je v kódu, ale vypnutý: hlásit se má i špatná GPS, ne jen
  špatná póza. Hlídač to nerozliší, rozklad podél a napříč a DOP v hlášce napoví.

⚠️ Na zařízení neběželo; ověřeno testy (`GpsDivergenceMonitorTests`, 17), přehráním záznamů
a adversariální revizí (12 potvrzených nálezů, opravené: přerušení držení mezerou, alarm při
výpadku GPS na stránce, skok pózy po mezeře ve stavech, nepřesnosti v příčinách epizod).

## GPS táhne stojícího robota (změřeno 2026-09-06)

Z pozorování autora: robot **stojí**, klesne DOP, začne se aktualizovat poloha — a protože je
occupancy grid kotvený ve světě, posouvá se pod robotem lokální mapa a vznikají v ní artefakty.
Měří to `ARBot.Analyze gps` (viz
[record-replay.md](record-replay.md#gps-proč-se-stojícímu-robotu-hýbe-poloha)).

**Data:** `records/20260902-222601.rec` — **390 s stání** (240 s + 150 s), rozpoznaného
z enkodérů.

> **Tři vady v samotném měřidle, které se našly až při čtení výstupu** (na dotaz autora „jak jsi
> spočítal sd na jednom vzorku?"): řádek `N = 1` v průměrovací křivce **není měření**, ale
> normalizační bod (blok o jednom vzorku je ten vzorek sám, takže činitel 1,00 vyjde z definice) —
> teď je tak i popsaný. Bloky a lagy se počítaly přes **slitý** seznam obou segmentů, takže
> překračovaly 32s mezeru mezi nimi; po opravě na počítání uvnitř segmentů se čísla pohnula
> málo (ρ@10 s 0,78 → 0,77, činitel 9,92 → 9,96×), ale správně to nebylo. A **sweep lagů končil
> na 25 s**, kde je ρ = 0,38 — těsně nad 1/e, takže report hlásil „dekorelační čas je delší než
> měřené okno" a odpověď ležela hned za koncem tabulky; po prodloužení na 80 s vyšlo `T_d ≈ 40 s`. *(Oba záznamy z 6. 9. mají stání nula — robot celou dobu jel; report to řekne sám
rozdělením posunu kol, nejtišší okno 0,65 m za 20 s.)*

### Co se potvrdilo

| | naměřeno |
|---|---|
| pohyb odhadu při **nehybných kolech** | **5,5 m/min** |
| hlášená σ polohy z fúze (`√P_xx`) | **0,074 m** |
| σ GPS, se kterou fúze počítala | 5,6 m |
| efektivní Kalmanovo zesílení `K` (regrese) | 0,0023 / 0,0013 (R² 0,81 / 0,75) |
| kadence oprav | **10 Hz** |
| **časová konstanta následování GPS `τ`** | **57 s** |

`τ = 57 s` je hluboko pod dobou stání (240 s), takže se odhad na bloudící fix **stihne
dotáhnout** — GPS má nad stojícím robotem autoritu. A `P` je přitom **nepoctivá o řády**: filtr
hlásí, že zná polohu na 7 cm, zatímco se odhad hýbe o 5,5 m za minutu.

⚠️ **Opravené kritérium.** Původně jsem si předregistroval práh „K ≥ 0,05". To bylo **špatně
škálované**: `K` je zesílení na **jednu opravu**, takže jeho význam závisí na kadenci. Naměřené
`K ≈ 0,002` by podle něj znamenalo „GPS netáhne", ačkoli odhad ujede metry. Rozhoduje `τ`, ne `K`.

### Proč: 10 Hz měření, z nichž je nezávislé zhruba jedno za 25 s

> ⚠️ **13. 10. 2026:** pro exponenciální autokorelaci připadá jeden nezávislý vzorek na `2·T_d`
> a `T_d` tohohle stání je po kalibraci ≥ ~30–46 s, tedy jeden za ~60–90 s a víc. Viz
> [níže](#za-jízdy-přeměřeno-opraveným-měřidlem-13-10-2026).

Nejsilnější nález je v časové korelaci. Odchylka fixu od průměru segmentu (tedy čistá chyba,
protože robot stál) má **p50 4,4 m** a max 10,2 m, a je **silně korelovaná v čase**:

| τ | 1 s | 5 s | 10 s | 15 s | 25 s | 40 s | 60 s |
|---|---|---|---|---|---|---|---|
| ρ | 0,99 | 0,91 | 0,77 | 0,63 | 0,38 | **0,12** | −0,12 |

**Dekorelační čas `T_d` ≈ 40 s.** *(⚠️ 13. 10. 2026: to je první lag řídké řady pod 1/e — jemně
vychází 25,3 s a po kalibraci na geometrii téhož stání `T_d` ≥ ~30–46 s podle tvaru autokorelace,
shora neomezeno; viz
[níže](#za-jízdy-přeměřeno-opraveným-měřidlem-13-10-2026).)* Průměrovací křivka to říká ještě
názorněji — **průměrování nepomáhá vůbec**:

| N (doba) | sd průměru | kdyby byly nezávislé | činitel nadsazení |
|---|---|---|---|
| 1 (0,1 s) | 3,461 m | 3,461 m | 1,00× *(normalizace, ne měření)* |
| 10 (1 s) | 3,463 m | 1,095 m | 3,2× |
| 100 (10 s) | **3,448 m** | 0,346 m | **10,0×** |

Průměr ze sta fixů je stejně přesný jako jeden. Filtr přitom bere každý z nich jako nezávislé
měření se σ 5,6 m — tedy si za jeden dekorelační čas „nasčítá" informaci ze **~400 vzorků**,
které nesou informaci jednoho. Odtud ta σ 7 cm.

⚠️ **Dvě meze přesnosti, které to číslo nesmí přežít bez uvedení.** Odchylky se berou od
**průměru segmentu**, čímž se odečte stejnosměrná složka — autokorelace na dlouhých lagách se tím
uměle srazí, takže `T_d ≈ 40 s` je **spodní odhad** (a záporná ρ na 60–80 s je právě stopa po tom
odečtení, ne fyzika). A stojí to jen na **~10 nezávislých vzorcích** (390 s / 40 s; ⚠️ správně
`doba / 2·T_d`, tedy ~4–8). Pro závěr
„průměrování nepomáhá" to hraje ve prospěch opatrnosti, takže ho to nezeslabuje — ale přesnou
hodnotu `T_d` je potřeba potvrdit na delším záznamu ze stání.

**Je to táž past, jakou má projekt už jednou zaplacenou u `MapCorrelator`** (dekorelační čas
~3 s → `MinPeriod` 400 ms → 3 s, aby bylo každé měření nezávislé konstrukcí), jen s desetkrát
delší konstantou. Viz [map-correlation-localization.md](map-correlation-localization.md).

### Platí ten dekorelační čas i za jízdy? Z těchto dat se to změřit NEDÁ

> ⚠️ **Překonáno 13. 10. 2026** — změřeno opraveným měřidlem nad všemi záznamy, viz
> [níže](#za-jízdy-přeměřeno-opraveným-měřidlem-13-10-2026). Tahle sekce zůstává jako historie
> (proč na to tehdy data nebyla a proč kontrola oknem).

Otázka autora: decimace na 40 s dává smysl při stání, ale co za jízdy? Multipath závisí na tom,
co je kolem antény, takže při pohybu se chyba nejspíš dekoreluje **rychleji** — a decimovat pak
na periodu naměřenou při stání by zahazovalo skutečnou informaci.

Měří to blok **A2b**: z enkodérů se sestaví mrtvý odhad (kurz z **rozdílu kol**, ne z fúze — ta
obsahuje kompas i GPS, tedy právě to, co se měří), **tuze se zarovná na dráhu z GPS** (2D
Procrustes) a autokorelace zbytku dá dekorelační čas.

**Výsledek: na tohle v záznamech nejsou data.** Nejdelší souvislý úsek jízdy napříč všemi
záznamy je **45 s / 17,5 m**; ostatní 34 s / 2,8 m a 32 s / 3,1 m. Robot jezdí stylem
popojeď‑stůj (FreeRun manévruje), takže se souvislé úseky rozpadají.

A hlavně — **kontrola ukázala, že by to číslo stejně nic neznamenalo.** Táž data ze stání,
prohnaná týmž měřidlem:

| stání, celé segmenty (240 s) | stání, nakrájené na 34s okna |
|---|---|
| `T_d ≈ 40 s` | **`T_d ≈ 10 s`** |

Krátké okno tedy zkrátí zdánlivý dekorelační čas **4×**, protože odečtení střední hodnoty
(u A2b navíc celkového natočení) smaže všechno pomalejší než okno samo. Jízda vydala 10 s
(45s okna) resp. 5 s (34s okno) — tedy **k nerozeznání od artefaktu**.

> **Poučení pro nástroj:** první verze verdiktu z toho vyvodila „zkrácené stání drží déle než
> jízda ⇒ rozdíl je skutečný", protože porovnávala 10 s proti 5 s. To bylo špatně — správně se
> musí porovnávat **zkrácené stání proti CELÝM segmentům téhož stání**, což teprve ukáže, jestli
> okno vůbec dovolí něco vidět. Opraveno.

**Co by bylo potřeba:** souvislá jízda **výrazně delší než očekávaný `T_d`**, tedy řádově
**5–10 minut bez zastavení**. Do té doby je perioda decimace za jízdy neznámá a nastavovat ji
podle hodnoty ze stání je střelba naslepo.

### Za jízdy přeměřeno opraveným měřidlem (13. 10. 2026)

Nad jízdami 17. 9. a 1. 10. dal blok A2b „`T_d` za jízdy ~40 s" (17. 9., 215 s / 96 m, měřeno 17. 9.)
a „~60 s" (FreeRun 1. 10., 583 s / 774 m, měřeno 7. 10.). Audit 7. 10. našel v měřidle tři vady;
13. 10. jsou opravené a tři kola adversariálního ověření (9 nezávislých ověřovatelů) našla v opravě
i v závěrech další vady — opravené jsou taky a závěry níže jsou ty, které obstály. Přeměřeno nad
všemi záznamy **ze zařízení** (`records/test`, `records/Robotour2026`; z kořenového `records/` jen
stání 2. 9., zbytek jsou simulace nebo záznamy bez GPS) kromě dvou, které se otevírat nesmí.

**Co se v měřidle změnilo** (podrobně [record-replay.md](record-replay.md#gps-proč-se-stojícímu-robotu-hýbe-poloha)):

- brána a σ GPS **ze záznamu** (`LogConfig`) — dřív 1,5 m z kódu, ačkoli robot jel s `gpsposstd=30`;
- úsek se **dělí na přerušení dat** — mezera nebo nemožný skok enkodérů, mezera gyra a GPS, vždy
  s 1 s ochrany (dávka rámců z bufferu nese razítka příchodu). Track 1. 10. se tak dělí v 15:15:41,
  kde po záseku procesu enkodéry skočily o **2 286 m**; úsek se ořízne na pokrytí zdroje kurzu;
- **pět referenčních drah**: kola + kurz z gyra VN100 (kompenzovaného; syrového minus bias z oken
  klidu), kola + integrál `ω` z fúze, kola + rozdíl kol, a **dráha z rychlosti GPS** (Doppler,
  `Speed` a kurz pohybu; bez kol a gyra). Hlavní vybírá `auto` = odometrická s nejmenším zbytkem
  mezi drahami se **srovnatelným pokrytím** (≥ 95 % doby a stejný počet úseků);
- bias syrového gyra: **medián každého okna klidu, mezi okny lineárně**, bez vzorků, kde kompenzované
  gyro hlásí otáčení proti mediánu okna (29. 9. 15:16 se v „klidu" z enkodérů otáčelo rukou
  a syrové gyro tím „selhalo" se zbytkem 26,6 m — byl to artefakt měřidla, po opravě 0,75 m);
- lokální ENU na **elipsoidu WGS84** (dřív koule: anizotropie 0,28 % = ±0,3–0,7 m na stovkách metrů);
  zarovnání i s **měřítkem** (`--meritko=0` bez něj);
- `T_d` se odečítá **jemně** (interpolace přechodu 1/e) — dřív první lag z řídké řady, takže
  „~40 s" a „~60 s" znamenaly „mezi 25 a 40" a „mezi 40 a 60 s";
- **kalibrace měřidla** (i pro stání): do týchž úseků se místo GPS vloží mrtvý odhad + AR(1) chyba
  se **známým** `T_d` (10 s … 1 000 s a náhodná procházka, 96 pokusů na řádek), projde týmž
  zarovnáním a odečtem; výsledek je **pásmo** p10–p90 s hranami interpolovanými mezi řádky (dolní
  z obálky p90 zdola, horní z obálky p10 shora, tedy konečná jen když jsou zamítnuté i všechny delší
  řádky), cenzurované zdola („pod 10 s se netestuje") i shora; dolní hrana uvnitř **plató** (medián
  od náhodné procházky k nerozeznání) se hlásí jako začátek plató. ⚠️ Tři dřívější verze téhož dne
  braly „strop" jako konec tabulky, pásmo jako množinu řádků a hrany přes plató — šum je trhal;
  jejich čísla **neplatí**;
- **horní mez rychlé složky** z přírůstků za 10 s (viz bod 3) a tabulka **přírůstků zbytku za τ**;
- měří se jen z fixů, které **pustila brána fúze** (`--brana=0` = všechny): 27. 9. 17:25 brána
  odmítla 22 fixů se skokem ~214 m a se všemi měl zbytek RMS 20–22 m místo 1,5 m (Doppler) / 3,0 m
  (hlavní dráha).

**1. FreeRun 1. 10.: „~60 s" měřilo drift mrtvého odhadu, ne GPS.** Tytéž fixy, pět drah:

| referenční dráha | zbytek RMS | `T_d` naměřený | po kalibraci |
|---|---|---|---|
| kola (do 13. 10. jediná) | 19,7 m | 58,6 s | — |
| kola + ω fúze | 18,5 m | 68,4 s | — |
| kola + gyro (kompenzované) | 10,6 m | 57,7 s | — |
| kola + syrové gyro − bias z oken klidu | 2,4 m | 63,1 s | nad p90 všech řádků |
| **rychlost GPS (Doppler)** | **0,86 m** | **17,3 s** | ~16–42 s (medián ~25) |

Chyba GPS je ve všech řádcích tatáž, takže rozdíl je drift reference (proti kolům je to ≥ 98 %
rozptylu zbytku). Kompenzované gyro je zlé proto, že odhad biasu z VPE sice sleduje změnu skutečného
biasu (2 547 → 2 060 °/h proti syrovému −2 425 … −1 951 °/h z oken klidu), ale je **o ~100–180 °/h
vedle** (na obou koncích jízdy, ze dvou oken klidu; kompenzované gyro v klidu 176 °/h) — za 583 s to
dá 20–30° kurzu
(`lok-freerun-kurz-staci-na-zapad`). **17. 9. je jiný případ:** „~40 s" byl hrubý odečet ~26 s
(ρ(25 s) = 0,38 proti kolům, 0,40 proti Doppleru) a obě dráhy dávají tutéž křivku — drift to
doložený není; po kalibraci `T_d` zbytku ≥ ~69 s, shora neurčeno.

**2. `T_d` ZBYTKU za jízdy — a proč to není `T_d` GPS.** Jízdy s aspoň 300 s použitelné jízdy
(kalibrované pásmo p10–p90, v závorce bod mediánu, kde ho jde určit):

| jízda | úseky / doba / dráha | hlavní dráha (RMS) | Doppler RMS | proti hlavní dráze | proti Doppleru | Doppler bez měřítka |
|---|---|---|---|---|---|---|
| 12. 9. 12:47 | 3 / 501 s / 300 m | gyro 0,86 m | 1,12 m | ≥ ~41 s | ≥ ~71 s | ≥ ~36 s |
| 12. 9. 12:58 | 1 / 616 s / 383 m | gyro 0,76 m | 1,36 m | ~31–150 s (~55) | ≥ ~60 s | ≥ ~56 s |
| 14. 9. 17:09 | 2 / 569 s / 255 m | gyro 0,82 m | 0,84 m | ≥ ~167 s | ~14–32 s (~21) | ~14–32 s (~20) |
| 16. 9. 16:49 | 1 / 331 s / 246 m | gyro 1,37 m | 1,17 m | ≥ ~59 s | ≥ ~27 s | ≥ ~28 s |
| 18. 9. 15:40 | 1 / 388 s / 272 m | gyro 1,13 m | 1,44 m | ≥ ~25 s | ~19–132 s (~35) | ~19–82 s (~32) |
| 23. 9. 14:35 | 3 / 561 s / 459 m | gyro 0,86 m | 1,33 m | nad p90 všech řádků | ≥ ~24 s | ~21–419 s (~37) |
| 23. 9. 14:49 | 1 / 317 s / 232 m | kola 0,70 m | 0,54 m | ≥ ~180 s (u plató) | ~11–42 s (~19) | ~12–47 s (~20) |
| 25. 9. 14:24 | 2 / 573 s / 902 m | gyro 1,80 m | 0,71 m | ≥ ~40 s | ~18–46 s (~26) | ≥ ~72 s |
| 25. 9. 14:46 | 4 / 1 364 s / 1 012 m | gyro 0,66 m | 0,57 m | ≥ ~54 s | ~44–283 s (~65) | ≥ ~152 s |
| 29. 9. 15:08 | 2 / 350 s / 348 m | syrové gyro 0,60 m | 0,88 m | ≥ ~45 s | ≥ ~31 s | ≥ ~26 s |
| 1. 10. Track | 6 / 2 050 s / 3 103 m | syrové gyro 13,0 m (žádná zdravá) | 1,11 m | nad p90 všech řádků | ≥ ~113 s | ≥ ~83 s |
| 1. 10. FreeRun | 1 / 583 s / 774 m | syrové gyro 2,39 m | 0,86 m | nad p90 všech řádků | ~16–42 s (~25) | ~20–66 s (~35) |
| Kolo 3b | 6 / 842 s / 601 m | gyro 0,96 m | 0,73 m | ≥ ~36 s | ~15–38 s (~22) | nad p90 všech řádků |
| Kolo 4 | 3 / 421 s / 256 m | gyro 1,31 m | 1,87 m | nad p90 všech řádků | ≥ ~180 s (u plató) | ≥ ~71 s |

Žádné pásmo tu nesahá pod ~11 s a většina je shora otevřená. **Pro chybu GPS to ale není ani dolní,
ani horní mez:** zbytek míchá chybu GPS s chybou reference a ta posouvá `T_d` **oběma směry** —
pomalý drift (gyro, kola) ho prodlužuje, rychlá chyba (prokluz, šum Dopplera) zkracuje. Tytéž fixy
14. 9. dávají naměřených 12,5 s (Doppler) až 51,3 s (gyro); 29. 9. 15:16 Doppler „pod 10 s", kola
≥ ~60 s. Dráha z Doppleru má **vlastní rychlou chybu**: za 1 s má větší přírůstek než nejlepší
odometrie ve všech 13 jízdách se zdravou odometrií (0,11–0,26 proti 0,06–0,13 m) a celkový zbytek
větší v 7 ze 14 jízd. Výsledek proti Doppleru závisí i na zarovnání: bez měřítka jde pásmo nahoru ve
čtyřech jízdách (25. 9. obě, FreeRun, Kolo 3b, kde vyjde nad p90), dolů ve třech (12. 9. 12:47,
Track, Kolo 4), jinde jen v šumu a 23. 9. 14:35 bez měřítka dostane horní hranu; 25. 9. 14:24
a Kolo 3b se pásma nepřekrývají (buď AR(1) nesedí, nebo má dráha
z Doppleru chybu měřítka — 1,045 v Kole 3b). **`T_d` celé chyby GPS za jízdy z těchto dat neplyne.**

**3. Co na referenci nezávisí: za 10 s se chyba GPS změní málo.** Pro složku s `T_d` ≤ 10 s platí
`E|Δr(10 s)|² ≥ 2·σ²·(1 − 1/e)`, takže její RMS je nejvýš přírůstek zbytku za 10 s / 1,12 — a pomalý
drift reference mez jen uvolní, pokud je chyba reference na GPS nezávislá (to platí pro odometrii;
v Tracku 1. 10., kde zdravá odometrie není, je minimum z Doppleru a mez je podmíněná). Na 14 jízdách
≥ 300 s je **RMS změny zbytku za 10 s 0,31–0,79 m** (minimum přes odometrické dráhy; Track 0,69 m
z Doppleru), takže **rychlá složka chyby GPS má RMS nejvýš ~0,3–0,7 m**; při slabé GPS na kratších
jízdách víc (17. 9. 1,31 m, Kolo 3a 1,56 m, 27. 9. 17:25 1,45 m → mez ~1,2–1,4 m). Za 60 s je změna
0,75–1,7 m (Kolo 4 2,6 m; minimum v šesti jízdách z Doppleru). **Horní mez** podílu rychlé složky
na rozptylu zbytku je proti hlavní dráze pod polovinou v 10 ze 13 jízd mimo Track (11–42 %); ve
třech (12. 9. 12:47, 29. 9. 15:08, Kolo 3b) je mez 55–70 %, takže podíl tam určit nejde; proti
Doppleru je mez pod polovinou jen ve čtyřech (12. 9. 12:58, 25. 9. 14:46, Track, Kolo 4). Deset
fixů za sekundu tedy nese nezávislou informaci jen o téhle části chyby.

**4. Stání stejnou metodou.** Dlouhé stání **2. 9.** (`records/20260902-222601.rec`, 240 + 150 s;
to je to „~40 s z 6. 9.", kdy se jen analyzovalo): jemně 25,3 s, po kalibraci AR(1) **`T_d` ≥ ~46 s**,
shora neomezeno (hrana mezi 45 a 60 s je v šumu kalibrace). **AR(1) ale stání opakovaně zamítají:**
11 z 28 stání je nad p90 všech řádků včetně náhodné procházky (všechna tři z Kola 1 na Robotouru,
14. 9. 17:06, 25. 9. 14:24 a další krátká) — chyba v klidu je **hladší**, než AR(1) připouští
(vyhlazuje ji filtr přijímače). S hladším modelem 2. řádu (Gauss–Markov se stejným časem přechodu
1/e) vychází dolní hrana pro 2. 9. **~31 s** (simulace ověřovatele, táž geometrie), tedy **`T_d` ≥ ~30–46 s
podle tvaru autokorelace**. Další dlouhá stání: PreKolo 19. 9. (244 s) ≥ ~59 s, 12. 9. 13:10 (224 s)
~15–420 s, 10. 9. 17:08 (193 s) ≥ ~32 s, Kolo 4 (276 s ve dvou kusech) ≥ ~24 s, Kolo 3b ≥ ~28 s;
čtyři krátká stání měřidlo nerozliší. Stání přímo měří chybu GPS (pravda je konstanta), takže tohle
**je** vlastnost GPS — u stojícího robotu je `T_d` desítky sekund, jedna hodnota z dat neplyne.
Jestli je za jízdy kratší, **data nerozhodnou** (bod 2).

**Co z toho plyne:**

- **Nafukovat σ ani decimovat podle sekundového `T_d` se nesmí** — za 10 s se chyba GPS mění nejvýš
  o desítky centimetrů RMS (při slabé GPS ~1 m), takže 10 fixů za sekundu není 10 nezávislých
  měření. `T_d` celé chyby za jízdy změřit nešlo; při stání jsou to desítky sekund (2. 9. ≥ ~30–46 s
  podle tvaru autokorelace).
- **Ekvivalentní σ je `σ_fix·√(2·f·T_d)`** pro exponenciální autokorelaci (jeden nezávislý vzorek na
  `2·T_d`; obecně `√(f·∫ρ dτ)`), ne `√(f·T_d)`, jak se počítalo 6. 9. **Jestli `gpsposstd=30` GPS
  přeceňuje, nebo podceňuje, nerozhodnuto:** záleží na σ jednoho fixu za jízdy a tu zarovnání schová.
  Při stání 2. 9. byla σ, kterou fúze použila (1,5 m × DOP), p50 5,6 m proti naměřené sd fixu 3,5 m
  na osu; 30 m × DOP (~112 m) by tam při mediánu DOP odpovídalo `T_d` ~50 s (při DOP 2–4,5 ~16–77 s),
  tedy zhruba naměřenému (≥ ~30–46 s).
- **Další krok k `T_d` za jízdy je oddělit chybu reference:** se dvěma na sobě nezávislými drahami
  (zdravá odometrie a Doppler) dá „three-cornered hat" `C_GPS(τ) = (C_r1 + C_r2 − C_{r1−r2})/2`
  autokovarianci samotné chyby GPS — za předpokladu, že chyba Dopplera nekoreluje s chybou polohy.

⚠️ **Meze:** (a) kalibrace předpokládá **AR(1)**; „nad p90 všech řádků" je jednostranný test na
hladině ~10 % — jedna jízda nad hranou důkaz není, opakovaně a výrazně ano (FreeRun proti
syrovému gyru 63,1 proti 59,3 s); (b) **jedna jízda nese jen jednotky až desítky nezávislých
vzorků** (`doba / 2·T_d`), proto jsou pásma široká; (c) Doppler je z téhož přijímače — chybu,
kterou přijímač vnese do polohy i rychlosti zároveň, neuvidí.

### Vedlejší, ale použitelný výsledek: GPS zná POSUN mnohem líp než POLOHU

Po tuhém zarovnání mrtvého odhadu na dráhu z GPS zbyde na 25 m jízdy odchylka **p50 0,52 m**
(max 2,4 m) — zatímco absolutní chyba polohy je p50 **4,4 m**. Rozdíl je právě ta společná
(pomalu bloudící) složka, kterou zarovnání pohltilo.

Prakticky: **na desítkách sekund zná GPS tvar trajektorie na půl metru, i když je o metry vedle.**
To je přesně ta informace, kterou **decimace zahazuje** a kterou by uměl využít **offset GPS jako
stav EKF** (Gauss–Markov s konstantou ~`T_d`): filtr by pak mohl brát všech 10 Hz, protože by
věděl, že se chyby opakují, a rozdíly by mu nesly pohyb. Je to táž třída úlohy jako otevřený
úkol „chyby senzorů jako stavy EKF" — jen místo biasu kompasu jde o offset polohy.

⚠️ Ten zbytek ale **míchá chybu GPS s driftem odometrie**, takže 0,52 m je horní mez obojího,
ne měření jednoho z nich. Oddělit je by chtěl delší úsek a nezávislou referenci.

### Co z toho plyne pro léčbu

1. **Decimace GPS polohy na dekorelační čas je nejsilnější páka** — ⚠️ *(13. 10. 2026: faktor
   je `2·f·T_d`, ne `f·T_d`, a σ se nafukuje o `√(2·T_d·f)`)* — je to faktor ~400
   v předpokládané informaci (10 Hz proti jednomu nezávislému vzorku za 40 s). Nebo ekvivalentně
   nafouknout σ o `√(T_d·f)`. ~~⚠️ **Perioda je ale změřená jen pro STÁNÍ**; za jízdy ji zatím
   nikdo nezná (viz výše), takže při jízdě může decimace zahazovat užitečnou informaci.~~
   ✅ **Za jízdy změřeno 13. 10. 2026:** za 10 s se chyba mění nejvýš o desítky centimetrů RMS, takže
   decimace „na sekundy" by byla špatně; `T_d` celé chyby za jízdy změřit nešlo (zbytek míchá chybu
   reference), při stání jsou to desítky sekund (2. 9. ≥ ~30–46 s). Viz [výše](#za-jízdy-přeměřeno-opraveným-měřidlem-13-10-2026).
2. **`Q` úměrné rychlosti** (dnes je `ProcessNoise` na `v` nezávislé, viz `EKFModel`) je
   opodstatněné, ale samo o sobě to nestačí: i s malým `P` by 10 Hz korelovaných měření odhad
   přetáhlo.
3. **Utažení brány je nejhrubší nástroj** — v tomhle záznamu byl DOP 3–9, tedy pořád pod prahem,
   a přesto chyba p50 4,4 m. Brána tenhle případ nechytí.

### Prozatímní řešení: nafouknutá `gpsposstd` (2026-09-06)

Na návrh autora („není to ideální, ale rychlé"). Sigma polohy z GPS **je teď parametr**
`gpsposstd=` — do té doby to bylo natvrdo pole ve `FusionConfig`, ačkoli na ten klíč odkazoval
popis `gpsdopsigma`.

**Kolik nafouknout, není odhad.** Pro polohu s procesním šumem `Q` a měřením s rozptylem
`R = σ²` je ustálené Kalmanovo zesílení `K ≈ √(Q/R) ∝ 1/σ`, takže časová konstanta
`τ = 1/(K·f) ∝ σ`. Nafouknutí σ o `m` tedy **prodlouží `τ` m-krát** a stejným dílem zmenší drift.
A aby `N` korelovaných vzorků neslo informaci jednoho, má být `σ_eff = σ·√N`:

| | |
|---|---|
| korelovaných vzorků `N = f·T_d` | 10 Hz × 40 s = **400** ⚠️ správně `2·f·T_d` = 800 (opraveno 13. 10. 2026, viz výhrada 1) |
| násobek `√N` | **20×** ⚠️ správně ~28× |
| `gpsposstd` 1,5 m → | **30 m** (dál se násobí DOP) |
| předpokládané `τ` 57 s → | **~19 min** |
| předpokládaný drift 5,5 m/min → | **~0,28 m/min** |

Nastaveno **jen v `config/pi-provoz.cfg`**, ne jako výchozí hodnota: virtuální GPS v simulaci má
šum bílý, takže tam by nafouknutí sigmy odhad jen zhoršilo.

**Vedlejší efekt, který je vlastně žádoucí:** ustálená `P` vzroste z 0,074 m na řádově metr, tedy
k hlášené nejistotě, která odpovídá skutečnosti.

⚠️ **Čtyři výhrady, se kterými se to musí brát:**

1. **Ten násobek je změřený jen pro STÁNÍ.** Za jízdy se `T_d` změřit nepodařilo, takže za jízdy
   může být 20× moc a GPS zbytečně slabá. Příznak, podle kterého to poznáš: globální navigace se
   začne citelně opožďovat za skutečnou polohou. ✅ **13. 10. 2026 přeměřeno:** `T_d` celé chyby
   za jízdy z dat neplyne (za 10 s se mění nejvýš o desítky centimetrů RMS), při stání desítky sekund
   (2. 9. ≥ ~30–46 s).
   ⚠️ A **násobek byl odvozen o √2 nízko**: jeden nezávislý vzorek AR(1) připadá na `2·T_d`, takže
   správně `√(2·f·T_d)` — 20× odpovídá `T_d` 20 s, 40 s by chtělo 28×, 60 s 35×. Jestli je 30 m
   moc, nebo málo, **nerozhodnuto** — záleží na σ jednoho fixu za jízdy, kterou zarovnání schová (při
   stání 2. 9. by to při mediánu DOP odpovídalo `T_d` ~50 s). Viz [výše](#za-jízdy-přeměřeno-opraveným-měřidlem-13-10-2026).
2. **Neřeší to příčinu**, jen sílu následku. Správně je buď decimovat fixy na `T_d`, nebo dát
   offset GPS do stavu EKF — teprve to umí využít, že GPS zná **posun** mnohem líp než polohu.
3. **`GpsPosStd` slouží dvěma věcem**: je to σ měření *a zároveň* počáteční nejistota polohy
   v `InitializePosition`. Nafouknutí zvětší i tu — což je ale spíš dobře (na startu robot
   opravdu neví, kde je) a velké `P` znamená velké zesílení, takže se první fixy prosadí rychle.
4. **Ověřit měřením, ne pocitem:** `ARBot.Analyze gps` nad novým záznamem ze stání. Drift a `τ`
   se mají posunout **právě o ten násobek**. Když ne, model neplatí a příčina je jinde.

> **Pro tenhle konkrétní problém je nafouknutí σ možná lepší než decimace.** Drží korekce
> **plynulé a drobné**, kdežto decimace by je aplikovala v periodických větších krocích — a
> world-kotvený occupancy grid snáší plíživý posun líp než skoky.

### Co se změřit nepodařilo a proč

**A/B „fix přijat vs. odmítnut" nevzniklo** — v tomhle záznamu prošla brána v každém okně stání
(DOP nikdy nepřelezl 10). Tím pádem **není potvrzené, že za artefakty v gridu může opravdu GPS**;
je potvrzené jen to, že GPS hýbe pózou. Na uzavření řetězu je potřeba **cílený záznam ze stání
v místě, kde DOP kolísá kolem prahu** (u budovy) — přesně to, co autor pozoroval 6. 9.

**Rychlost driftu je ale zdola omezená i bez toho:** póza se plíží, ne skáče — `PoseJumpDetector`
nehlásí **ani jeden** skok při žádném prahu až po 0,05 m, protože při 10 Hz je krok jen ~8 mm.
Grid se tedy **nikdy nezahazuje, jen rozmazává**, a nápad „posouvat origin místo `Clear()`" na
tenhle problém nemá vliv.

### Otevřený úkol (→ registr): Pitch/Roll patří do stavu EKF

Stav a data vede [registr úkolů](ukoly.md); tady je jen seznam, co se téhle oblasti týká.

- **[Náklon robota jde mimo fúzi (řídicí smyčka bere poslední došlé IMU)](ukoly.md#lok-ekf-pitch-roll-stav)** —
  `RobotState.Roll`/`Pitch` nejsou součástí stavu filtru, doplňuje je
  [`ControlLoop`](../Src/ARBot.Common/Runtime/ControlLoop.cs) z posledního IMU, které proteklo jeho
  `Consume` (`lastImu`).

  Dva problémy s tím:

  1. **Smyčka nerozlišuje, které IMU vzorek poslalo.** ~~`IMUState` nenese identitu zdroje~~ —
     **nese od 4. 9. 2026** ([`IMUState.Name`](../Src/ARBot.Common/Models/IMUState.cs), `INamedMessage`,
     formát verze 2; opraveno v textu 30. 9.). `ControlLoop` ji ale nepoužívá: při více IMU vyhrává
     to, které dorazilo naposled, a Roll/Pitch mohou mezi tiky přeskakovat mezi čidly s jinou montáží
     i kvalitou. Dnes nehrozí — od 26. 9. 2026 se zakládá jen VN100 (T265 ne). (Fúzní strana
     měření značkuje `Source` — `"IMU/heading"`, `"IMU/gyro"` — konstantami, takže ani tam se dvě
     IMU nerozliší.)
  2. **Obchází to fúzi.** Roll/Pitch jdou mimo EKF: bez gatingu (divoký vzorek se nezahodí), bez
     kovariance, bez korektního vzorkování v čase `t` (`GetStateAt` je nedopředikuje, jen se přilepí
     poslední hodnota). Zbytek `RobotState` je přitom fúzovaný a časově konzistentní — je to nekonzistence
     v jednom objektu.

  **Návrh:** přidat pitch/roll **do stavového vektoru EKF** (měření z IMU akcelerometru/YPR jako
  regulérní `IMeasurement` s vlastním σ a gatingem) a `RobotState.Roll`/`Pitch` plnit z filtru jako
  ostatní složky. Pak zmizí i `ControlLoop.lastImu` a smyčka nebude muset odebírat `IMUState`.

  **Kdo to používá** (kontrola dopadu): `RobotState.ToWorldTransform()` /
  `ToWorldTransformWithPosition()` (`Conversions.WorldToWorldTransform(Orientation, Pitch, Roll, …)`).
  Jako mezikrok (kdyby se stav EKF rozšiřovat nechtěl) by stačilo v `ControlLoop` vybírat
  **konkrétní** IMU podle `IMUState.Name` (identitu už zpráva nese) — ale nekonzistenci s fúzí to
  neřeší. **Autor 30. 9. 2026 mezikrok zamítl:** náklony půjdou do stavu EKF spolu s odhadem
  chyb senzorů (bias kompasu a gyra, `lok-bias-senzoru-jako-stav-ekf`).

### Otevřený úkol (→ registr): diagnostika EKF do streamu a záznamu

Stav a data vede [registr úkolů](ukoly.md); tady je jen seznam, co se téhle oblasti týká.

- **[Fúze zahazovala opožděné korekce a nebylo to vidět](ukoly.md#lok-korekce-zahozene-neviditelne)** —
  chování filtru nešlo zpětně prohlédnout ze záznamu: `AsyncFusionEngine.Diagnostics()` vracelo
  per-měření `Source / Time / Nis / Accepted`, ale nikam se to neemitovalo, takže když robot
  v simulaci „poskakoval", nedalo se odlišit, jestli je to šum GPS, nebo gating zahazující měření;
  zprávu [`MeasurementDiagMsg`](../Src/ARBot.Common/Logs/MeasurementDiagMsg.cs) (v katalogu
  `MessageCatalog`, takže se serializuje i přehraje ve View) dnes plní `FusionProcessor`
  za parametrem `measdiag=`.

  Detail, který určil, kde se emituje: NIS při `Enqueue` **ještě neexistuje** — měření se jen
  zařadí a buffer se označí za špinavý; `Nis`/`Accepted` plní až `EnsureValid()` a při doražení
  opožděného měření se uzly přepočítají, takže se NIS může zpětně změnit. Emitovat při vložení by
  zapisovalo hodnotu, která ještě není spočtená; proto se odebírají až usazené hodnoty, periodicky
  a bezpečně pod oknem historie. Objem ~155 měření/s ≈ 12 kB/s je proti obrazům z kamer
  (~1,8 GB/min) zanedbatelný; periodický souhrn po zdrojích by naopak neumožnil dohledat konkrétní
  zahozené měření. (`EKFStepMsg`, smazaná 25. 9. 2026, byla něco jiného — dump celých matic
  z předchozí generace, na průběžný záznam příliš těžký.)

### Zahození „příliš starého" měření: okno historie ≠ základ filtru

`AsyncFusionEngine.Enqueue` zahodí měření podle podmínky **`m.TimeStamp <= tBase`** — tedy podle
**základu filtru**, ne podle okna historie. Jsou to dvě různé věci a pletou se snadno:

- **Okno historie** (`FusionConfig.HistoryWindow`, 3 s) říká, jak hluboko do minulosti se filtr
  umí přepočítat. Na jeho konci `Prune` nejstarší uzel zapeče do základu.
- **`tBase`** je čas toho základu. Před něj se dostat nejde, protože tam žádný stav není —
  a to **bez ohledu na velikost okna**.

Hned po startu a po `InitializePosition` / `InitializeHeading` (které základ přerovnají na zadaný
čas a buffer vyprázdní) je historie krátká, takže i měření o pár milisekund starší propadne.
**Je to správné chování**, ne vada. Typicky se to stane hned po inicializaci u odometrie:
`SDC2160Ex` bere razítko na začátku čtení a pak čte čtyři řádky, takže jeho měření je o ~7–9 ms
starší než okamžik zařazení — proto hlášky chodí v párech `Odo/speed` + `Odo/rate`.

⚠️ **Hláška to do 1. 9. 2026 hlásila zavádějícím způsobem, a to hned dvakrát:**

1. Vinila **okno** („okno je 3000 ms"), přestože o zahození rozhoduje `tBase`. Nově obě situace
   rozlišuje: `starsi nez okno historie … okno je plne, takze merenie doslo POZDE` proti
   `starsi nez zaklad filtru … OKNO ZA TO NEMUZE`, a uvádí, jak daleko historie zatím sahá.
2. Říkala **„opozdeno o 7 ms"**, což tvrdí, že měření došlo pozdě. To platí jen v prvním případě.
   Ve druhém měření opožděné být vůbec nemuselo — **je jen starší než základ, protože základ byl
   postaven až za ním**. Svalovat to na doručení měření posílá hledat chybu na úplně špatné místo.
   Nově se píše „je o N ms starsi nez tBase … Merenie NEMUSELO byt opozdene".

Hlídá to `DroppedTooOldReasonTests`, včetně důkazu, že při okně 3 s i 60 s vyjde zahození stejně,
a včetně kontroly, že se v druhém případě slovo „opozdeno" **nepoužije**.

**Kdy je to naopak signál problému:** když hlášky chodí i po prvních sekundách běhu a hlásí
krátkou historii, něco filtr opakovaně reinicializuje. Pozor při čtení logu: `AsyncFusionEngine`
se zakládá **při každém Start**, takže panel *Debug output* může držet hlášky z víc běhů s různým
`tBase` — samo o sobě to reinicializace není.

## ✅ Podlaha σ kurzu z kompasu (`imuheadingstd=`, od 12. 9. 2026)

`DefaultMeasurementMapper` bral jako σ měření `IMU/heading` **přímo** `YprU` ze senzoru. To je
číslo, o které si senzor řekl sám — a je řádově vedle:

| | hodnota | zdroj |
|---|---|---|
| co senzor hlásí (`YprU`, p50) | **0,057–0,061°** | `ARBot.Analyze vn100`, tři záznamy 12. 9. 2026 |
| jaká je skutečná chyba (`IMU yaw − GPS kurz`) | **−4,90° / −2,79°** | `ARBot.Analyze heading`, dva jízdní záznamy |
| poměr | **~60–90× přesvědčenější, než jaký je** | |

**Proč to `YprU` nemůže vědět:** popisuje **krátkodobý šum** atitudového řešení, ne jeho **bias
vůči severu**. Ten je v **tělesovém rámci** (pootočení senzoru proti podvozku, zbytek magnetické
kalibrace, šikmé jetí robotu) a ani otáčením, ani časem nezmizí — změřeno, že půlrozdíl mezi dvěma
opačnými směry jízdy je jen ±1°, takže to není tvrdé železo. Viz [imu-and-frames.md](imu-and-frames.md).

**Řešení:** `FusionConfig.CompassHeadingStdFloor` (výchozí **5°**, kanonická hodnota je konstanta
`CompassHeadingStdFloorDeg`) se sklada s `YprU` **kvadraticky**:

```
σ = √(YprU² + podlaha²)
```

**Kvadraticky, ne maximem** — když `YprU` vyskočí (magnetická porucha, rozjetá VPE), σ má růst
dál; podlaha má tu informaci **doplnit, ne přebit**.

**Odkud 5°:** RMS změřeného biasu ze dvou běhů je **3,99°**, mezi běhy kolísá o ~2° a místní
porucha pole přidává jednotky stupňů (η² = 0,17–0,19 rozptylu vysvětlí **místo**). Zaokrouhleno
nahoru. Strážný test hlídá, aby default nikdo nesrazil **pod** změřený bias.

**Co to změní:**

| | před | po |
|---|---|---|
| σ měření `IMU/heading` | 0,059° | **5,0°** |
| informace kompas : GPS kurz | ~3,2 × 10⁶ : 1 | **~440 : 1** |

⚠️ **Kompas pořád vyhrává** — není to „skončilo přebírání", jen už ostatní reference něco váží.

⚠⚠ **A počtivý filtr z toho NEBUDE, jen méně nepočtivý.** Chyba kompasu je **časově korelovaná**
(je to bias), ale filtr ji bere jako **bílý šum**, takže si ji ze 100 vzorků za sekundu
„vyprůměruje". Ustálená σ kurzu ve filtru proto vyroste jen z ~0,06° na **~0,58°**, zatímco
skutečná chyba je 3–5° — tedy pořád **~8× přehnaně sebejistý**. Je to **táž past jako
u `gpsposstd`** (časově korelovaná chyba brana jako nezávislá) a jediná skutečná léčba je
**bias kompasu jako stav EKF** — otevřený úkol, pro který je tohle mezikrok, ne náhrada.

⚠️ **Parametr je ve STUPNÍCH** (`imuheadingstd=5`), převod na radiány je na okraji
(`ARBotRuntime.ApplyImuHeadingParams`). **0 = vypnuto**, tedy přesně staré chování pro A/B nad
záznamy. Parser **odmítá hodnoty v intervalu (0; 0,1)**: `imuheadingstd=0.087` (myšleno radiány)
by tiše nastavilo 0,087 **stupně**, což je méně než samo `YprU` — podlaha by se fakticky vypla
a nikdo by si toho nevšiml.

Kryje to 16 testů v `KompasSigmaTests`.

### ✅ A/B na datech ze zařízení (1. 10. 2026)

Robot s 5° / 1 Hz jezdí od 18. 9. (výchozí hodnoty registru, profil je nenastavuje). A/B se dělal
**offline** (rozhodnutí autora 29. 9.): `ARBot.Analyze compassab` přehraje fúzi ze zaznamenaných
senzorů ve čtyřech variantách kompasu (podlaha 5° / 0 × škrcení 1 Hz / neomezeno), s korekcemi
z koridoru i bez nich, takže všechny varianty vidí tatáž data. Měřidlo sedí: varianta, se kterou
se jelo, dává proti `RobotStateMsg` kurz p50 0,000° ve všech jízdách. Referencí je **směr posunu
GPS polohy** (tětiva ±1 s, přímočaře, nad 0,8 m/s) — poloha jde do fúze se σ 30 m, takže kurz
neovlivní; GPS kurz (course over ground) sám do fúze vstupuje, proto není nezávislý.

Chyba kurzu proti směru posunu GPS polohy, p50 / robustní sd [°] (jízdy s alespoň 280 body):

| jízda | kompas sám | 5° + 1 Hz (dnes) | 0° + 1 Hz | 5° + neomez. | 5° + 1 Hz bez koridoru |
|---|---|---|---|---|---|
| 18. 9. `154028` | −2,08 / 3,34 | **−0,63** / 3,87 | −1,87 / 3,31 | −1,26 / 3,24 | −1,28 / 3,12 |
| 18. 9. `155329` | −2,05 / 2,84 | **−0,54** / 3,44 | −1,93 / 2,82 | −1,10 / 3,29 | −1,47 / 2,71 |
| 19. 9. Kolo 3b | −0,03 / 3,43 | −0,20 / 3,59 | −0,01 / 3,49 | −0,02 / 3,49 | +0,07 / 3,28 |
| 19. 9. Kolo 4 | −0,90 / 5,54 | −1,45 / **4,63** | −0,78 / 5,47 | −0,84 / 5,43 | −1,29 / 4,57 |
| 23. 9. `143515` | −6,58 / 4,39 | **−1,84 / 2,70** | −6,59 / 4,36 | −6,44 / 4,26 | −1,84 / 2,70 |
| 23. 9. `144635` | −5,29 / 9,25 | **−0,62 / 3,72** | −5,23 / 9,34 | −4,98 / 9,16 | −0,62 / 3,72 |
| 25. 9. `142428` | −1,62 / 2,49 | **−0,14 / 1,38** | −1,60 / 2,44 | −1,41 / 2,24 | −0,75 / 1,36 |
| 25. 9. `143643` | −1,75 / 3,80 | **−0,49 / 2,22** | −1,72 / 3,78 | −1,56 / 3,61 | −0,14 / 2,33 |
| 25. 9. `144200` | +0,58 / 4,01 | +1,21 / 3,23 | +0,57 / 3,97 | +0,73 / 3,91 | +0,62 / 3,68 |
| 25. 9. `144658` | +0,72 / 2,29 | +0,40 / 2,14 | +0,79 / 2,30 | +0,73 / 2,26 | +0,63 / 2,17 |
| 27. 9. `172546` | −0,65 / 5,21 | +0,76 / 5,23 | −0,67 / 5,07 | −0,61 / 5,09 | +0,73 / 5,18 |
| 27. 9. `173033` | −1,36 / 4,13 | −0,30 / 4,28 | −1,34 / 4,04 | −1,21 / 4,09 | +0,04 / 3,90 |
| 29. 9. `150844` | −4,87 / 4,05 | **−1,67 / 2,82** | −4,89 / 4,01 | −4,87 / 4,01 | −1,77 / 2,49 |
| 29. 9. `151634` | +9,26 / 5,34 | **+4,21 / 2,17** | +9,23 / 5,32 | +9,04 / 5,14 | +4,26 / 2,07 |

(Dvě krátké jízdy z 23. 9. s 25 a 78 body jsou vynechané; směr je stejný.)

1. **Zabírá jen kombinace podlahy a škrcení.** Samotné škrcení (jedno měření za sekundu se
   σ 0,06° kurz přepíše) dá totéž co kompas sám (≤ 0,2°), samotná podlaha (5° při 100 Hz je pořád
   ~100× víc informace) skoro totéž (≤ 0,3°, jen v obou jízdách 18. 9. 0,8–1,0°).
2. **Kde je kompas vedle, stáhne to chybu na 25–45 % jeho biasu** a rozptyl většinou klesne
   (4,39 → 2,70°, 5,34 → 2,17°, 9,25 → 3,72°, 2,49 → 1,38°). V obou jízdách 18. 9. rozptyl
   naopak o ~0,6° vzrostl. **Kde je kompas v pořádku** (Kolo 3b, 25. 9. odpoledne, 27. 9.), je
   to skoro neutrální: střed se posune do ±0,6° (Kolo 4 −0,90 → −1,45° při rozptylu 5,54 → 4,63°),
   jen v krátké jízdě 27. 9. `172546` (286 bodů) o 1,4° (−0,65 → +0,76°).
3. **Táhne GPS kurz, ne koridor.** Varianta bez korekcí z koridoru dává skoro totéž (rozdíl
   nejvýš ~0,7°; v obou jízdách 18. 9. je s koridorem o 0,6–0,9° blíž). Že je koridor pro kurz
   „150–1000× silnější než kompas", platí jen pro okamžiky, kdy měří — v těchto jízdách to na
   kurzu skoro vidět není.
4. **Zbytek biasu zůstává** (29. 9. FreeRun +4,2°): filtr pořád bere bias kompasu jako bílý šum.
   Podlaha a škrcení jsou zmírnění, ne léčba — tou je bias kurzu jako stav EKF.

Vedlejší: v jízdách 29. 9. se chyba kompasu liší podle směru (na sever −5,0°, na jih +9,1°,
i uvnitř Track jízdy +4,6° na 84 bodech k jihu), 19. 9. Kolo 4 sever +3,9° / jih −3,7°. To vede
téma `hw-vn100-zmena-po-27-9`; 23. 9. (konstantní −7°) `lok-freerun-kurz-staci-na-zapad`.
V Kole 4 se navíc GPS kurz liší od směru posunu polohy o ~2,7°, jinde do ~0,5°.

## ⚠️ Odkud se bere σ kurzu z GPS — a proč je správná ze špatného důvodu (12. 9. 2026)

Otazka autora: *„Proč je poměr kompas : GPS 440 : 1, kde se bere taková nejistota u kurzu GPS?"*

**Rozklad toho poměru.** Informace skalárního měření za sekundu je `f / σ²`:

| | σ | frekvence | informace/s |
|---|---|---|---|
| kompas (po podlaze 5°) | 0,0873 rad | 100 Hz | 13 123 |
| GPS kurz při 0,7 m/s | 0,410 rad (23,5°) | **9,9 Hz** | 58,9 |

Poměr **223 : 1** je tedy součin **22× z σ²** a **10× z frekvence**.

⚠️ **Frekvence fixu se MĚŘÍ, nepředpokládá.** Původně tu stalo 5 Hz — přijímač na robotu jede **9,9 Hz** (změřeno ze záznamů na pokyn autora), takže všechny přepočty byly **dvakrát vedle** a vypadaly přitom rozumně. `ARBot.Analyze heading` si ji teď počítá z mediánu rozestupů mezi fixy (`FixRateHz`) na všech třech místech, kde dřív byla natéčno.

**Odkud 23,5°.** `DefaultMeasurementMapper.FromGpsHeading` počítá
`σ = max(GpsHeadingStd, atan2(GpsCrossTrackStd, v))`, tedy při 0,7 m/s `atan2(0,3; 0,7)`.
To `0,3 m/s` je **předpoklad** — dokumentace u něj říká „stejné jako `GpsSpeedStd`, u přijímače
řešícího rychlost z Dopplera není důvod čekat, že příčná složka je jinak přesná" — a ověřený byl
jen **v simulaci**.

**Změřeno na skutečném přijímači** (`ARBot.Analyze heading`, blok *SUM KURZU Z GPS A JEHO
KORELACE*, oba jízdní záznamy 12. 9. 2026). Měří se změna kurzu z GPS proti změně kurzu
z **gyra** — nezávislého zdroje — za okno délky `lag`:

| lag [s] | σ FreeRun [°] | σ Track [°] |
|---|---|---|
| 0,2 | 1,09 | 0,86 |
| 1,0 | 3,46 | 2,05 |
| 2,0 | 5,29 | 3,02 |
| 5,0 | 7,73 | **4,11** |
| 10,0 | **8,32** | 3,87 |
| 20,0 | 7,72 | 4,09 |
| 40,0 | 9,07 | 4,25 |

⚠️ **Chyba NENI bílý šum** — kdyby byla, σ by na lagu nezávisela. Místo toho **roste a usadí
se** na `σ = 8,4° / 4,1°` při dekoračním čase **10 s / 5 s**.

**Proč nestačí měřit sample-to-sample:** rozdíl dvou sousedních fixů odečtením vyruší všechno,
co se mění pomalu — tedy právě tu korelovanou část. Krátkodobý šum vyšel **0,86–1,09°**, z čehož
by `GpsCrossTrackStd` vyšlo **0,007 m/s**, tedy **45× méně** než předpokládaných 0,3. Vzít tohle
číslo by znamenalo σ dramaticky **podstřelit**.

**Počtivá σ pro filtr**, který bere 5 Hz fixy jako nezávislé, je `σ_celková · √(τ·f)` — týž vzorec,
jímž se odvodilo [`gpsposstd`](configuration.md). ⚠️ *13. 10. 2026: pro exponenciální autokorelaci
s časem přechodu 1/e `τ` připadá jeden nezávislý vzorek na `2·τ`, takže správně `σ·√(2·τ·f)` —
čísla níž jsou tedy o √2 nízko (~118° / ~40°), je-li `τ` takhle definované:*

| | σ celková | τ | počtivá σ | model `atan2(0,3; v)` |
|---|---|---|---|---|
| FreeRun | 8,37° | 10 s | **83,1°** | 23,8° |
| Track | 4,08° | 5 s | **28,6°** | 22,9° |

✅ **Takže to číslo je ve správném pásmu (při 10 Hz je 1,3–3,5× optimistické) — ale ze špatného důvodu.** Není to příčný šum rychlosti
(ten je o řád menší); je to náhodou hodnota blízká informačně uškrcené σ. ⚠️ **A je to křehké:**
`atan2(0,3; v)` škáluje s rychlostí, což platí pro bílou složku, ale korelovaná část tu závislost
mít nemusí — při vyšší rychlosti by model σ srazil, aniž by k tomu byl důvod.

### ⚠️ Důsledek pro podlahu σ kompasu: 5° je pořád řádově málo

Táž úprava aplikovaná na kompas dopadá mnohem hůř:

- Chyba kompasu je **bias, který je přes celý běh prakticky konstantní** — `kurz z pole − yaw`
  drží po minutách 3,2–4,8° a půlrozdíl mezi dvěma opačnými směry jízdy je jen ∓1°. Tedy
  `τ ≳ délka záznamu` (600 s), zatímco vzorky chodí **100 Hz** — tedy **desetkrát častěji než GPS a s dekoračním časem o dva řády delším**.
- Počtivá σ by tedy byla `5° · √(600·100)` ≈ **1 200°** — což je jen jiný způsob, jak říct, že
  **konstantní bias nenese žádnou opakovatelnou absolutní informaci**.

⚠️ **Poměr 223 : 1 ve prospěch kompasu je proto artefakt** toho, že se kompasu časová korelace
ignoruje **mnohem víc** než GPS. Kdyby se uškrtily obě počtivě, **GPS kurz by kompas přebil**.

Tři cesty (na rozhodnutí autora, **žádná zatím neprovedena**):

1. **Zvednout podlahu na desítky stupňů** — hrubé, ale hned to obrátí pořadí a je to konzistentní
   s tím, co se udělalo u `gpsposstd` (30 m místo 1,5).
2. **Snížit frekvenci měření** `IMU/heading` (např. 1 Hz místo 100 Hz) — přesnější vyjádření téhož,
   a je to táž léčba jako `MinPeriod` u korelace s mapou.
3. **Bias kompasu jako stav EKF** — jediné správné řešení; kompas pak nese vynikající
   *relativní* informaci (změnu kurzu) a jeho absolutní část si filtr odhadne sám.

✅ **Autor rozhodl 12. 9. 2026: (3) je cíl, teď se dělá (2); hotovo** — `imuheadinghz=`,
výchozí **1 Hz** (`CompassHeadingMinPeriodSec = 1,0`), **0 = neomezeno** (staré chování pro A/B).

### Co se škrtí a co ne — mezi odečty kompasu nese kurz GYRO, ne odometrie

⚠️ `IMU/heading` a `IMU/gyro` jsou **dvě samostatná měření** ze též větve mapperu. Škrtí se
**jen to první**; úhlová rychlost jde dál v plné kadenci:

| zdroj úhlové rychlosti | σ | frekvence | informace/s | podíl |
|---|---|---|---|---|
| VN100 gyro | 0,02 rad/s | 100 Hz | 250 000 | **78 %** |
| T265 (rozdíl yaw na okně 0,5 s) | 0,0057 rad/s | 2 Hz | 62 500 | 19 % |
| odometrie | 0,10 rad/s | 91 Hz | 9 100 | **2,8 %** |

⚠️ U T265 ber ten podíl s rezervou — `RelYawStd = 0,002` je v konfiguraci výslovně označené jako
*„odhad, ne měření"*. Bez ní je to gyro 96,5 % / odometrie 3,5 %.

⚠️ **Tabulka je informační podíl, ne skutečná váha** (10. 10. 2026). Platila by při konstantní `ω`.
S `Q` filtru (`SigmaAngAccel` 2) rozhoduje poslední měření: při `OdoRateStd` 0,10 nesla odometrie
**24 %** integrálu `ω`, od 11. 10. 2026 (`odoratestd=0.3`) **5,9 %**, viz „Kola nesou ~24 % úhlové
rychlosti" výš. Závěr této sekce (kurz mezi odečty kompasu nese gyro) platí, jen ne v poměru
78 : 2,8.

**Ta asymetrie je fyzikálně obhajitelná, ne libovolná:** chyba gyra je převážně **bílá** (angular
random walk), takže u něj je předpoklad nezávislosti zhruba počtivý — na rozdíl od kompasu, jehož
chyba je bias. **Drift mezi odečty je zanedbatelný:** naměřený klidový bias gyra 0,1–62,6 °/h dělá
za sekundu nanejvýš **0,017°** a za 10 s **0,17°**. Za 600 s už ale **10,4°** — a to je důvod, proč
kompas **nejde zahodit úplne**: bez absolutní kotvy kurz ujede.

**Bere se poslední vzorek, ne průměr intervalu.** Průměrování by srazilo bílý šum (0,059°), ale
bias ne — a ten je o dva řády větší.

**Kolik to udělá:**

| kadence | informace kompasu/s | kompas : GPS kurz |
|---|---|---|
| 100 Hz (dnes) | 13 123 | 223 : 1 |
| **1 Hz (nový default)** | 131 | **2,2 : 1** |
| 0,1 Hz | 13 | 0,22 : 1 (GPS vyhrává) |

Data argumentují spíš pro tu nižší — místně závislá část chyby kompasu se při 0,7 m/s obmění
za ~7 s — ale 1 Hz je konzervativní začátek, kde kompas zůstává kotvou. ⚠️ **Na HW to neběželo.**

⚠️ **Škrcení udělalo z mapperu STAVOVÝ objekt** (pamatuje si razítko posledního vydaného kurzu),
a to je přesně ta vlastnost, která umí rozbít přehrávání záznamu. Záruka, na které record/replay
stojí, je užší než dřív: stav je **čistou funkcí posloupnosti razítek**, takže dvě **čerstvé**
instance nad toutéž posloupností vydají totéž — sdílet **jednu** instanci mezi dvěma běhy už záruka
není. Produkce to nedělá (mapper vzniká jednou na `ARBotRuntime`, přehrávání zakládá nový), ale
`GoldenReplay_ReproducesControlLoopOutput` to dělal — a **spadl**, což bylo správně. Test má teď
mapper na každý průchod zvlášť a záruku hlídá `DvaMapperyNadToutezPosloupnosti_DajiTOTEZ`.

⚠️ **Škrcení se RESETUJE při skoku času vzad** (seek při přehrávání) — bez toho by se po skoku
dozadu přestal kurz vydávat, dokud by se čas nedotáhl zpátky, a to může být celá minuta ticha.
