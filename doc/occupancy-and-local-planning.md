# Occupancy grid a lokální plánování

Sloučení obou pohledů na sjízdnost z `CameraFrame` — **geometrického** (`Grid`, polární grid
z hloubky) a **sémantického** (`ImageProbability`, sjízdnost z barvy) — do jednoho
**kartézského occupancy gridu** akumulovaného v čase, a plánování průjezdné dráhy nad ním.
Výstupem je `RegulatorWayPoint[]` pro [`IPathPlanner`](path-following.md).

> **Stav (2026-08-11):** **hotové a napojené na runtime** — grid, integrátor, vzdálenostní pole,
> plánovač, `LocalNavigator` v grafu (Run), zprávy do záznamu, vrstvy v robot-centrickém pohledu
> a zadání cíle klikem. **Neověřeno na HW** (kamery nejsou namontované): vše je odsimulované nad
> syntetickou kamerou, výkon celého řetězu na OrangePI změřený není. Během implementace se ukázalo,
> že navržené „azimutové hranice" jsou geometricky neproveditelné; nahradila je projekce bodu země
> do obrazu (viz [Zápis do gridu](#zápis-do-gridu--jeden-gather-průchod)). Rozhodnutí a odůvodnění:
> [decisions.md 2026-08-10](decisions.md).

Kód: [`Src/ARBot.Common/Occupancy/`](../Src/ARBot.Common/Occupancy/) —
[`OccupancyGrid`](../Src/ARBot.Common/Occupancy/OccupancyGrid.cs),
[`OccupancyIntegrator`](../Src/ARBot.Common/Occupancy/OccupancyIntegrator.cs),
[`ClearanceField`](../Src/ARBot.Common/Occupancy/ClearanceField.cs),
[`LocalPathPlanner`](../Src/ARBot.Common/Occupancy/LocalPathPlanner.cs),
[`LocalNavigator`](../Src/ARBot.Common/Occupancy/LocalNavigator.cs) + konfigurace.
Zprávy: [`OccupancyGridMsg`](../Src/ARBot.Common/Logs/OccupancyGridMsg.cs),
[`LocalPlanMsg`](../Src/ARBot.Common/Logs/LocalPlanMsg.cs).
Testy: `Src/ARBot.Common.Tests/Occupancy/`, `Src/ARBot.Common.Tests/Vision/PolarGridLookupTest.cs`.

Navazuje na:
- [traversability-grid.md](traversability-grid.md) — polární grid sjízdnosti (vstup, `CameraFrame.Grid`).
- [path-following.md](path-following.md) — `IPathPlanner` / `PathResult` (odběratel výstupu).
- [ekf-fusion.md](ekf-fusion.md) — `AsyncFusionEngine.GetStateAt` (póza v čase snímku).
- [imu-and-frames.md](imu-and-frames.md) — world **ENU**, matematická orientace (0 = východ, +CCW).
- [osm-nav.md](osm-nav.md) — globální navigace; časem dodá cíl a bude porovnávat grid s mapou.

## Tok dat

```
CameraFrame (Grid + ImageProbability + Projection)
        │
        │  póza v case snimku: AsyncFusionEngine.GetStateAt(frame.TimeStamp)   ← per kamera zvlášť
        ▼
  OccupancyIntegrator ──▶ OccupancyGrid (LOcc + LRoad, log-odds, kruhový buffer)
                                  │
                          ClearanceField (EDT) ──▶ d[buňka] = vzdálenost k neprůjezdnému
                                  │
                          LocalPathPlanner (A*, cena = čas jízdy + otočení)
                                  │
                          RegulatorWayPoint[] ──▶ IPathPlanner.Plan ──▶ ControlLoop.Regulator
```

---

## Zapojení do runtime

`MessageProcessor` **`LocalNavigator`** („vyšší řídicí smyčka") na vlastním vlákně:
odebírá `CameraFrame` z `ControlLoop.Output` (řídicí smyčka je po pullu forwarduje), výstupem je
nastavení `ControlLoop.Regulator` (atomická výměna, volatile — už existuje) plus zprávy na `Stream`.
**Neběží na tiku `ControlLoop`** — tik má zůstat deterministický, plánovač smí občas trvat 15 ms.
⚠️ **Změřeno 13. 10. 2026** (`ARBot.Analyze perf` blok 7, 30 jízd na Pi, [perf-monitoring.md](perf-monitoring.md)):
snímky chodí po dávkách jednou za takt (obvykle levý a pravý) a celá práce nad snímkem (`ComputeMs`)
má p50 12–23 ms a p99 44–75 ms; dávka snímků jednoho taktu se do 100 ms vejde v 96,6–99,9 % případů.
Předpoklad „smí občas trvat 15 ms" tedy neplatí. První snímek po probuzení navigátoru bývá zhruba
v polovině případů ~4,5× pomalejší než navazující (`lp-vykon-retezu-na-arm`), a podle kódu stupeň nemá
vlastní vlákno — async `ConsumeLoop` pokračuje po prázdné frontě na vlákně z poolu (odvozeno,
neověřeno). **Od 13. 10. 2026** si navigace snímek při předání kopíruje do vlastního poolu (dřív četla
živý slot kamery, který kamera po pár snímcích přepsala — `lp-navigator-zivy-slot-kamery`) a do její
fronty jdou jen snímky.

Vstupní fronta je `OverflowPolicy.DropOldest` s malou kapacitou: když plánovač nestíhá, je správné
zpracovat **nejnovější** snímek a staré zahodit (stará mapa je horší než žádná).

Cyklus na jeden snímek:

1. `AsyncFusionEngine.GetStateAt(frame.TimeStamp)` — póza v čase pořízení **toho** snímku;
   `null` → snímek se **zahodí**.
2. `OccupancyIntegrator.Integrate(...)` — zápis obou kanálů (grid se přitom přecentruje na robota).
3. Bez cíle se dál nepokračuje — **mapa se ale akumuluje**, takže než přijde cíl, robot už okolí zná.
4. `ClearanceField.Build` + `LocalPathPlanner.Plan` — vždy celé znovu z aktuálního stavu gridu.
5. `IPathPlanner.Plan(waypointy)` → `ControlLoop.Regulator`.
6. **Když nový plán nevznikl**, robot jede dál po poslední předané dráze — ta se proto **každý cyklus
   ověřuje proti aktuální mapě** (viz níže).

### Když nový plán nevznikne: kontrola rozjeté dráhy

Nechat dojet poslední trasu a spolehnout se na watchdog **nestačí**: mapa se mezitím změnila a na té
trase už může být překážka. Watchdog nižší smyčky dobrzdí až po `Profile.PathControlTimeOut` (500 ms)
a z 0,8 m/s je brzdná dráha dalších ~1 m — to je pozdě.

Proto se dráha, po které robot právě jede, **každý cyklus kontroluje proti aktuálnímu poli
vzdáleností**:

- Kontroluje se **jen úsek, na který je robot fakticky zavázaný** — od jeho polohy (průmět na dráhu)
  dopředu o `v²/(2a) + v·Ts + rezerva`. Dál do budoucna nemá smysl: tam překážku vyřeší příští
  úspěšné přeplánování objezdem.
- **Kolize** = `Blocked` nebo odstup pod `LocalPlannerConfig.TightClearance` = `SafeDist − buňka/2`
  (0,375 m) — tentýž práh, pod kterým plánovač ze startu uniká (od 11. 10. 2026; dřív `SafeDist`
  a v pásmu mezi vznikala falešná nouzová zastavení, viz „Falešné NOUZOVE ZASTAVENI" níž).
  `Unknown` kolize **není** — to řeší rychlostní obálka.
- Při kolizi se `ControlLoop.Regulator` zahodí **okamžitě** (`null` = robot stojí, bezpečný stav),
  ne až watchdogem. Hlásí se stavem `LocalPlanStatus.AbortedCollision` (jde do záznamu i UI).
- Když je dráha volná, řízení se **nezahazuje** — dobrzdění zůstává na watchdogu, tedy řízené.
- **Kontroluje se jen dráha, kterou smyčka jede** (od 11. 10. 2026, oprava (d)):
  `ControlLoop.IsDriving(regulátor)` je `false`, když regulátor už není aktuální (vyměnil ho někdo
  jiný, `null` = stát), nebo je **dojetý** — zastaralý, dopředný příkaz po něm dobrzdil na nulu
  a kola stála. Dojetý regulátor je pro smyčku **trvale mrtvý** (posílá (0, 0), i když se kola pak
  pohnou), dokud nepřijde nový. Takovou dráhu `LocalNavigator` zahodí (`ExpiredPaths`, škrcená
  hláška do `Trace`), regulátor ve smyčce nechá. Dokud se po dráze dobrzďuje nebo robot ještě
  dojíždí, kontrola běží dál.
- I u stojícího robotu (`v ≈ 0`) se kontroluje rezerva jedné buňky (prvních 5 cm dráhy včetně
  buňky pod robotem): skutečná překážka pod 0,375 m nebo `Blocked` regulátor zahodí i ve stání
  (ochrana při rozjezdu), pásmo 0,375–0,4 m od 11. 10. 2026 ne. Platí to **jen pro dráhu, kterou
  smyčka jede** — tedy než ji po `PathControlTimeOut` dobrzdí a kola zastaví; točí-li zastaralý
  regulátor robotem na místě, kola nezastaví a kontrola běží dál. Dojetá dráha se nekontroluje,
  protože z ní se robot rozjet nemůže (bod výš).

Zapojení v `ARBotRuntime.WireRun`; `ARBotRuntime.Navigator` je vystavený UI kvůli
`SetGoal`. Barevná projekce se sestavuje stejným líným vzorem jako hloubková
(`BuildColorProjectionResolver`, `ICamera.CreateProjector()`).

### Póza: dotaz na EKF v čase pořízení snímku, per kamera zvlášť

`LocalNavigator` si pro **každý snímek zvlášť** vyžádá `AsyncFusionEngine.GetStateAt(frame.TimeStamp)`.
Jen tak se snímky z obou kamer (jiné časy grabu) zarovnají do gridu na správné místo — při
0,8 m/s je 100 ms rozdílu 8 cm, tedy 1,6 buňky.

Je to bezpečné a korektní:
- `GetStateAt` je pod zámkem (volání z třetího vlákna je v pořádku),
- umí **dotaz do minulosti** (najde poslední checkpoint ≤ t a dopředikuje do t; není to smoother
  — nepoužívá pozdější měření, ale je to platný filtrovaný odhad v čase t),
- `Enqueue` řadí měření **podle času, ne podle pořadí příchodu**, takže opožděné měření
  z pomalejšího senzoru se zařadí správně.

Předpoklad, na kterém to stojí: **zpracování kamery trvá výrazně déle než IMU / GPS / motorů**,
takže v okamžiku, kdy dorazí `CameraFrame`, jsou ostatní měření z jeho času už ve fúzi.

**Okno historie.** `FusionConfig.HistoryWindow = 1 s`. Když je snímek starší, `GetStateAt` vrací
`null` (viz změna níže) a snímek se **zahodí** — zapsat ho s neznámou pózou by mapu otrávilo
mnohem hůř, než když jeden snímek chybí.

> **Změna v `AsyncFusionEngine` (součást tohoto kroku):** `GetStateAt(t)` pro `t <= tBase`
> (tedy mimo okno historie) vrací **`null`** místo dosavadního tichého fallbacku na bazový stav.
> Tichý fallback vracel pózu až o vteřinu starou, aniž by to volající poznal. `ControlLoop`
> na `null` reaguje zastavením (bezpečný stav). Případ „ještě nedorazilo žádné měření"
> (`initialized == false`) zůstává beze změny, aby se při startu emitoval `RobotStateMsg`.

### Režimy Run / View / Simulate

- **Run** — `LocalNavigator` běží, póza z `AsyncFusionEngine`.
- **View** — navigace **neběží**, přehrávají se jen zaznamenané zprávy. Aby šlo zpětně vidět,
  co navigace dělala, **zaznamenává se `OccupancyGridMsg` a `LocalPlanMsg`** (viz Serializace).
- **Simulate** (odložený režim) — až vznikne, EKF se zrekonstruuje ze zaznamenaných surových
  měření a `LocalNavigator` poběží nad záznamem beze změny kódu. Proto se do `CameraFrame`
  ukládá i projekce kamery (viz níže) — dnes ji nikdo nečte, je to investice do Simulate
  a do offline analýzy.

---

## Datový model `OccupancyGrid`

### Kotvení: world ENU, kruhový buffer jen v posunu

Osy gridu jsou **pevně srovnané se světem (ENU)**, buňka se adresuje absolutním indexem
`floor(x / res)`; do bufferu se jde přes `& (N-1)`. Posun robotu → přepočet originu a
**vynulování jen nově vstoupivších pruhů** (O(šířka), ne O(N)). **Rotace robotu se mapy vůbec
nedotkne.**

*Alternativa* „grid natočený s robotem" by vyžadovala resampling každý tik — rozmazává a je dražší.
Zamítnuto.

*Cena:* mapa dědí chybu lokalizace (hlavně yaw drift EKF). Řeší se clampem log-odds a krátkou
pamětí, ne dokonalou lokalizací — na horizontu jednotek sekund je drift zanedbatelný a víc
historie stejně nepotřebujeme.

⚠️ **„Krátká paměť" platí jen pro buňky, které kamera znovu vidí** (oprava 7. 10. 2026). Časový
rozpad grid **nemá** (viz „Zapomínání" níž), takže buňky pod robotem, za ním a ve slepé zóně do
~0,3–0,5 m drží hodnotu, dokud robot stojí — a právě tam „cena" kousla: 1. 10. 2026 (Track,
`20261001-144638.rec`) posunula řada malých korekcí koridoru pózu za 5–9 s o 1,5–1,9 m proti gridu,
robot se ocitl v krajnici zapsané chvíli předtím a stál v `RobotBlocked` 132 + 42 s. Léčbou je
odometrická soustava (`localframe=odom`, níž), ne kratší paměť.

### Soustava lokální vrstvy: svět, nebo odometrie (`localframe=`, od 4. 10. 2026)

Osy gridu jsou srovnané se světem i dál — mění se, **jakou pózou** se do něj zapisuje. V původním
`localframe=world` (výchozí do 5. 10. 2026) je to globální póza z fúze, takže **každá korekce** z GPS, koridoru nebo korelace
(skokem, nebo postupně přes `corridorslew=`) posune obsah gridu proti robotu, ačkoli se robot nepohnul
(`lp-grid-posun-pomalou-korekci`: 10 m za 30 s → `EscapingBlocked`). Změřeno nad jízdami 25. a 29. 9.
(`ARBot.Analyze fusionreplay` blok 10): za 5 s **p99 1,4–2,1 m, max až 4,3 m**, pootočení p90
0,9–2,4°. S `localframe=odom` pracuje grid, plánovač i regulátor v **odometrické soustavě**
(`OdomPose`, viz [ekf-fusion.md](ekf-fusion.md)) — spojité, korekce do ní neskáčou. Cenou je drift
odometrie (2–5 % dráhy v záznamech před skriptem motorové jednotky 2.1); medián posunu výše je
právě tento drift, zisk je ve chvostech. Registr: `lp-grid-odometricka-soustava`.

- **Póza:** `LocalNavigator` i `ControlLoop` berou z `GetStateAt` celý stav a předají dál
  `RobotState.InFrame(Frame)` — u `World` tentýž objekt, u `Odom` kopii s odometrickou pózou.
  **Obě musí mít touž soustavu** (runtime je nastaví z jednoho parametru): dráha je v soustavě
  gridu, takže ji regulátor musí porovnávat s pózou v téže soustavě. `RobotStateMsg` nese dál
  globální i odometrickou pózu.
- **Cíl:** světový cíl (`SetGoal` — globální navigace, UI, `goal=`) se do lokální soustavy převádí
  **u každého snímku** transformací v jeho čase (`RobotState.ToWorldTransform`, `FrameTransform`).
  Korekce pózy se tak projeví **skokem cíle** (A\* přeplánuje), ne posunem překážek. FreeRun počítá
  mrkev vůči robotu, takže ji posílá **přímo v lokální soustavě** (`ILocalGoalSink.SetLocalGoal`,
  soustavu zjistí z `ILocalGoalSink.Frame`) pózou téhož snímku — převod světové mrkve až
  v navigátoru by bral transformaci z jiného snímku a korekce mezi nimi by mrkev posunula.
  Do `FreeRunMsg` jde mrkev dál ve světě.
- **Zprávy:** `OccupancyGridMsg` verze 2 a `LocalPlanMsg` verze 3 nesou `Frame` a transformaci
  lokální soustava → svět v čase zprávy. `InWorldFrame()` vrátí zprávu ve světě: u identity
  tentýž objekt, plán se transformuje přesně, **grid se převzorkuje** nejbližším sousedem do
  osově zarovnaného rastru (při pootočení ~1 buňka nepřesnosti, větší rozměr — obálka otočeného
  čtverce). Díky tomu zůstalo kreslení beze změny: web (při kreslení, ne při příjmu — líný render),
  World pohled a `ARBot.Analyze` (`RecordFile.LocalLayerInWorld`, výchozí true; `drive` ho vypíná
  a přehrává regulátor v soustavě plánu jako `ControlLoop`).
- **Korelace s mapou:** `EvidenceCloud.FromGrid` převádí středy buněk transformací ze zprávy, takže
  oblak je vždy ve světě a korelátor měří přímo chybu transformace odom → svět.
- **Detektor skoku pózy** běží dál nad pózou v lokální soustavě — v odometrické skoky z korekcí
  nevznikají z konstrukce, hlídá jen poruchu. Inicializace polohy v depu grid **nesmaže**
  (rozhodnutí autora 4. 10. 2026). Teleport v simulaci (`RequestPathReset`) v odometrické soustavě
  grid smaže: do odometrie se nepromítne, takže by obsah zůstal pod robotem.
- **Ověřeno:** testy (`LocalNavigatorTest`, `LocalFrameTests`) a během v simulaci (FreeRun na
  `SyntetickyRovny.osm`, 40 s v každé soustavě): v `odom` drží pravou polovinu proti pravdě stejně
  (konec běhu −0,444 m proti −0,462 m ve `world`, cíl −0,5 m), plány 100 % `Ok`, transformace se
  korekcemi mění o desítky cm a desetiny stupně a grid na webu sedí na mapu.
  ⚠️ **Na zařízení neběželo.**
- **Od 5. 10. 2026 je `odom` VÝCHOZÍ** (pokyn autora; `localframe=world` vrací původní chování).
  První jízda na zařízení tedy pojede v odometrické soustavě — v simulaci, testech i na robotu.
  Podnět: v simulaci 5. 10. (`20261005-075416.rec`, posunutá vizuální mapa, tehdy ještě `world`)
  posunulo první měření koridoru po naučení šířky úseku pózu skokem o 0,37 a 0,40 m — a s ní
  grid i plán. Výchozí hodnoty vlastností `LocalNavigator.Frame` / `ControlLoop.Frame` zůstaly
  `World` (runtime je nastavuje z parametru; testy na nich stojí).

### Rozměry

| parametr | default | pozn. |
|---|---|---|
| `Resolution` | 0,05 m | parametr |
| `N` | 256 | mocnina dvou kvůli maskování |
| pokrytí | 12,8 × 12,8 m | robot ve středu |

Dosah kamer je ~5 m dopředu; zbytek je paměť za robotem — potřebná při objíždění (překážka
opustí zorné pole) a při otáčení na místě. *(Původně tu stálo „a při couvání" — lokální vrstva ale
couvání neplánuje, robot se otáčí na místě a jede vpřed.)*

### Dva kanály, log-odds ve `sbyte`

```csharp
sbyte LOcc    // geometrie:  překážka × volno        (z CameraFrame.Grid / depth)
sbyte LRoad   // sémantika:  cesta × mimo cestu      (z CameraFrame.ImageProbability / RGB)
```

Fixed-point měřítko 0,05 (rozsah ±6,35), clamp na **±5** → `p ∈ ⟨0,007; 0,993⟩`. *(Návrh měl
0,1 / ±12,7; kód má 0,05 od prvního commitu, opraveno v textu 7. 10. 2026.)*
Dva kanály à 64 KB = **128 KB celkem** — vejde se do L2, žádná alokace za běhu.

**Proč dva a ne jeden:** „je tam překážka" a „není to cesta" jsou dvě různá pozorování z různých
senzorických modalit s různou charakteristikou chyb. Sloučit je do jednoho čísla znamená ztratit
možnost říct *který* z nich zakázal průjezd — a to je informace, kterou chceme mít při ladění
i při diagnostice. Jsou si ale **rovnocenné**: pro jízdu platí, že stačí, aby jeden z nich
průjezd nedovolil (viz stavy buňky).

**Zapomínání:** clamp ±5 dává přirozenou dobu přepsání **novým pozorováním** (z plně obsazené na
volnou ~25 pozorování při `l_free = −0,4`, tj. 2,5 s při 10 Hz; pod práh `Blocked` už ~10).
~~Volitelně pomalý decay k nule~~ — ⚠️ **časový rozpad NENÍ a nikdy nebyl implementovaný**
(byl jen v návrhu z 11. 8.; 18. 8. 2026 zamítnut, protože by nechal vyblednout i skutečné
překážky — viz „Únik z blokované buňky"). Obsah buňky mění jen čtyři věci: nové pozorování,
vypadnutí z okna 12,8 m (`MoveOrigin`), `grid.Clear()` po skoku pózy (`PoseJumpDetector`; od 9. 10. 2026 s řádkem v Trace
„LocalNavigator: skok pozy - … -> grid smazan", škrceným na jeden za 5 s pro týž druh skoku) a nová
instance navigátoru po restartu. Buňky, které kamery nevidí (pod robotem, za ním, slepá zóna do
~0,3–0,5 m), tedy **drží hodnotu libovolně dlouho, dokud robot stojí** — změřeno 1. 10. 2026:
pod stojícím robotem beze změny 134 s, i když se s ním na místě otočilo o 49°
(`ARBot.Analyze zasek`, rozbor v sekci „Uváznutí na konci Tracku 1. 10. 2026").

`MaxZ` (2,5D, převisy/podjezdy) se zatím **neukládá** — přidá se, až bude potřeba.

---

## Zápis do gridu — jeden „gather" průchod

Pro každý `CameraFrame`:

1. Póza **v čase `frame.TimeStamp`** (viz výše); `null` → snímek zahodit.
2. Určit AABB zorného pole ve světových buňkách.
3. Pro každou buňku uvnitř: střed → do robot-rel. rámce → **promítnout do hloubkového obrazu**
   (`ICameraProjection.Transform`, rovina země `z = 0`) → **azimutová buňka z jeho SLOUPCE**,
   radiální prstenec ze vzdálenosti → update **`LOcc`**.
4. Tutéž buňku promítnout **color projekcí** do `ImageProbability` → vzorek → update **`LRoad`**.

**Proč gather** (od kartézských buněk k senzoru) a ne scatter: blízko robotu je polární buňka
menší než 5 cm (víc polárních buněk na jednu kartézskou), daleko je větší (jedna polární přes
mnoho kartézských). Scatter by daleko dělal díry; gather je korektní v obou směrech a bez
aliasingu. Objem ~5 000 buněk × 2 kamery × 10 Hz → zanedbatelné.

Oba kroky jsou korektní právě proto, že jde o **buňku země** — rovinný předpoklad tam přesně platí.
Stejný vzor (bod země → pixel → vzorek) už v repozitáři používá `PathEdgeFinder`.

### Proč se azimut hledá přes sloupec obrazu, a ne přes úhel

Původní návrh počítal s tabulkou **azimutových hranic** (pole A+1 úhlů) uložených v gridu. **Je to
geometricky neproveditelné:** u sklopené kamery **není sloupec obrazu konstantním azimutem** —
azimut pozemního bodu na jednom sloupci se mění s řádkem. Pro naši geometrii (sklon 20°, HFOV ~77°)
je ta změna ~0,15 rad, tedy skoro celá šířka azimutové buňky. Jediná hodnota na hranici by tedy
byla systematicky špatná (ověřeno testem `PolarGridLookupTest.SloupecObrazuNeniKonstantniAzimut`,
který to na návrhu odhalil).

Řešení je **promítnout bod země do obrazu a vzít jeho sloupec** — tím se **přesně invertuje**
mapování, které použil `CameraFrameProcessor.BuildGrid` (azimut = skupina `ColumnsPerCell` sloupců).
Radiální prstenec se bere ze vzdálenosti, protože přesně tak ho počítal i `BuildGrid`. Zpětný
lookup tedy sedí *přesně*, nikoli přibližně (test `BodZeme_PresSloupecObrazu_NajdeSpravnouBunku`).
API na gridu: `AzimuthBinFromColumn(column, edgeColumnTrim)` a `RadialBin(range)`.

### Okluze a dosah semantického kanálu

- **Okluze — stín podle výšky** (`colorshadow=height`, výchozí od 10. 10. 2026, rozhodnutí
  autora, `vid-inshadow-zahazuje-vzorky`): `LRoad` se nevzorkuje tam, kde barevný pixel ukazuje
  překážku místo země za ní.
  - **Geometrie.** Barva buňky se bere z pixelu, kam se promítá bod `(x, y, 0)` rámce robotu.
    Ten pixel ukazuje překážku, když paprsek z kamery k bodu projde pod jejím vrcholem.
    Překážka s vrcholem `zT` v prstenci s vnější hranou `e` proto zakryje zem do `e·Cz/(Cz − zT)`.
    `Cz` je výška kamery z hloubkové projekce a obě výšky jsou **absolutně v rámci robotu**.
    Když `zT ≥ Cz`, zakrývá do nekonečna; když `zT ≤ 0`, nezakrývá nic.
  - **Vrchol překážky** je `MeanZ + √3·StdZ`. U svislé plochy s rovnoměrně rozloženými body je to
    přesně vrchol a jeden ulétlý bod ho posune jen o `(z − průměr)·√(3/n)`.
  - **Vlastní prstenec** překážky se nestíní: ten se stejně potvrdí jako překážka z hloubky. Bod
    za dosahem hloubky zakrývají všechny prstence.
  - **Výpočet.** Dotaz na buňku je jedno čtení z pole: průběžné (prefixové) maximum konce stínu
    podél azimutu. Stavba stojí ~10 µs na snímek a celé `Integrate` se změnilo v šumu měření
    (medián +0,8 % z ~3 ms na PC).
  - **Staré pravidlo** je `colorshadow=first`: od náběžné hrany první překážky v azimutu se
    nevzorkuje nic. Platí i jako záloha, když hloubková projekce nenese polohu kamery.

  ⚠️ **Změřeno nad 46 jízdami** (`ARBot.Analyze okluze`, nové pravidlo ověřené proti replice
  ve všech 62 728 snímcích):
  - Původní pravidlo zahodí **45,7 %** barevných vzorků (podle jízdy 22–97 %), nové **35,3 %**.
  - Stín vrhá hlavně nízký rozsáhlý drsný povrch (tráva: vrchol do 5 cm 73 %, kvůli drsnosti
    nebo sklonu 79 %), ne malé skvrny (do 4 buněk 2,3 %).
  - Víc ztrátu stáhnout nejde: dál v azimutu skoro vždy leží něco vysokého, a není to šum —
    robustní vrchol dává totéž co `MaxZ`.
  - **`MeanZ` je jako výška vrhače zamítnut.** Body svislé plochy jsou v jednom prstenci, průměr
    je polovina výšky a stín vyjde krátký. Zem, kterou by průměr „zachránil“ navíc, leží ze 63 %
    za překážkou vyšší než 30 cm.

  ⚠️ **Dvě chyby první verze našla kontrola 10. 10. 2026:**
  - Výšky se počítaly nad **proloženou rovinou země**, ačkoli se barva vzorkuje v `z = 0` rámce
    robotu. Konec stínu tím byl posunutý poměrem `(Cz − c)/Cz` (`c` = výška roviny pod kamerou).
    V 1,5 % snímků, kde rovina ujela mimo pásmo proložení, byl stín rozbitý úplně.
  - Vzdálenost vrhače se brala z **náběžné hrany** prstence, takže stín vycházel kratší až o šířku
    prstence.

  ⚠️ **Na zařízení neběželo.**
- **Za dosahem hloubky se `LRoad` vzorkovat SMÍ** (`RoadBeyondDepthRange`, default zapnuto) — barva
  dohlédne dál než použitelná hloubka a je to jediný zdroj informace o cestě před robotem. Důvěra
  vzorku lineárně klesá mezi `RoadFullRangeM` (3 m) a `RoadMaxRangeM` (8 m).

### Klín mezi zornými poli barvy (`wedgefill=`, 12. 9. 2026)

**Praktické pozorování z terénu** (autor): zorná pole RGB obou kamer se ve směru jízdy
nepřekrývají, takže při jízdě rovně vzniká úzký klín buněk `Unknown`, a ten sráží dopřednou
rychlost.

**Změřeno a potvrzeno** (`ARBot.Analyze wedge` nad `records/test/20260907-170728.rec`):

| údaj | hodnota | odkud |
|---|---|---|
| HFOV barvy | **55,0°** (640×480) | intrinsiky v záznamu |
| HFOV hloubky | 89,6° (480×270) | intrinsiky v záznamu |
| montážní yaw kamer | ±29,3° | `CameraFrame.Projection.Transformation` |
| pokrytí barvou | −56,9…−1,8° a +1,8…+56,8° | dopočet |
| **mezera mezi nimi** | **3,7°** = 0,19 m ve 3 m, 0,38 m v 6 m | dopočet |
| „chybí jen semantika" ve směru jízdy | **4,1 %** buněk (po stranách 1,4 %) | occupancy grid |
| totéž podle vzdálenosti | 3,5 % v 1 m → **7,3 % ve 4 m** | occupancy grid |
| příčná šířka díry, na které se zastaví paprsek vpřed | **0,10 m** (p50 i p90), ve 2,3 m | occupancy grid |

⚠️ **Katalogových 69° platí pro 16:9**; při 640×480 má barva 55°, a právě ten rozdíl mezeru dělá.
Hloubka klín pokrývá (89,6°), ale `Free` vyžaduje **oba** kanály, takže buňka zůstane `Unknown`.

**Léčba: `WedgeFiller`** — buňce v klínu dopíše semantiku **interpolovanou z nejbližších buněk
příčně vlevo a vpravo**. ⚠️ **Není to „prohlásit neznámo za sjízdné":** konstanta „sjízdné" by do
mapy zapsala cestu i tam, kde je tráva nebo díra, a ta lež by se šířila dál (grid čte i korelace
s mapou). Interpolace přes 19 cm mezeru mezi dvěma pozorováními **téhož** povrchu nové tvrzení
nevyrábí — když je vlevo i vpravo tráva, vyjde tráva.

Čtyři pojistky (každou hlídá test v `WedgeFillerTest`):

1. **Geometrie se nedoplňuje nikdy** — jen semantický kanál. Překážku vidí hloubka a ta v klínu
   funguje; vymýšlet „volno" tam, kde může být překážka, by bylo nebezpečné.
2. **Doplní se jen buňka, která je `Unknown` právě kvůli semantice** — geometrii má potvrzenou
   jako volnou a semantika je mezi prahy. Buňka, kterou barva rozhodla, se nedotkne, a vzorek se
   **přičítá** jako další důkaz, nepřepisuje.
3. **Musí být podpora z obou stran** do `WedgeFillMaxGapM` (0,6 m). Jinak je to extrapolace.
4. **Doplněním nemůže vzniknout překážka** — zápis se ořízne pod práh `BlockedThreshold`.
   Doplnění smí rychlost jen povolit, nikdy ji samo zakázat.

#### ⚠️ Kolik to stojí: záleží na záznamu, a hodně

První měření proběhlo nad `20260907-170728.rec` a vyšlo z něj, že klín je okrajový (20,0 %
zastavení, zisk +0,8 %). **Autor na to namítl, že to neodpovídá tomu, co vidí v terénu**, a ukázal
na `20260912-125851.rec` — a měl pravdu. Tentýž nástroj nad tím záznamem (1155 gridů, celý běh):

| na čem se zastaví paprsek vpřed | 7. 9. | **12. 9.** |
|---|---|---|
| **chybí SEMANTIKA** (geometrie je) ← klín | 20,0 % | **72,6 %** |
| chybí geometrie (semantika je) | 40,7 % | 18,1 % |
| překážka (geometrie + semantika) | 32,7 % | 2,9 % |
| chybí obojí | 5,3 % | 5,5 % |

Na záznamu z 12. 9. je `freeAhead` p50 jen **1,52 m** proti **4,58 m**, které by dala samotná
geometrie — semantika tedy ukrajuje **tři metry**. A převedeno na to, co je v terénu vidět:
**robot je pod 0,6 m/s ve 40,5 % vzorků, zatímco bez semantiky by to bylo 3,3 %.**

⚠️ **Poučení o měřidle:** průměr `VBrake` přes celý běh je na tuhle otázku **špatná veličina** —
většinu času je `VBrake` na stropu, takže se v něm rozdíl rozpustí (proto vycházelo „+0,8 %").
Správně se ptát „**jak často** robot leze", a měřit to na **víc záznamech**: jeden běh není
vzorek, dva běhy z téhož robota se liší čtyřnásobně.

#### Co léčba udělá (a co ne)

Nad `20260912-125851.rec`: `freeAhead` p50 **1,52 → 2,22 m**, čas pod 0,6 m/s **40,5 → 33,9 %**,
průměr `VBrake` **0,908 → 0,952 m/s**. Tedy asi **pětina ztráty**, ne celá — zbytek je řetěz
dalších děr, ne jedna. Širší klín to nespraví (12° dá 34,1 %, 20° už jen 33,3 % — nasycuje se).

⚠️ **Cesta k těm číslům byla řada oprav, každá nalezená měřením, ne úvahou** — každou hlídá test,
protože každá vypadala jako „rozumná opatrnost" a přitom léčbu vypínala:

| co bylo špatně | proč to nefungovalo | oprava |
|---|---|---|
| doplňovaly se jen buňky s `LRoad == 0` | buňky v klínu mají **slabý** vzorek z okraje zorného pole, ne žádný | doplní se každá, která je `Unknown` kvůli semantice |
| soused musel být **rozhodnutý** | rozhodnutý z obou stran je jen **17,3 %** případů, slabý aspoň jeden **78,6 %** | stačí jakýkoli vzorek |
| důvěra 0,5 | sousedé jsou sami těsně pod prahem (−0,95 / −1,10 proti −1,00), půlka na rozhodnutí nestačí (13,3 % zápisů) | výchozí **1,0** |
| doplňovalo se až od 0,5 m | **16–20 %** zastavení je blíž, a krátká vzdálenost bolí nejvíc | `MinRangeM` = **0,3 m** (navazuje na `FootprintRadiusM`) |
| klín jen úhlový | ve 0,35 m je 3,7° široké **1,8 cm**, tedy méně než buňka → neprošla žádná | minimální šířka **jedné buňky** |

⚠️ **A jedna chyba byla v měřidle, ne v léčbě:** nemodelovalo `FootprintRadiusM` (plánovač bere
buňky pod robotem jako sjízdné), takže tvrdilo, že robot leze pod 0,2 m/s ve 39,7 % času. Po
opravě je ten podíl **nulový** — robot pod 0,2 m/s nejede nikdy, protože půdorys dá vždy aspoň
0,3 m volna.

Zapíná se `wedgefill=<stupně>` (výchozí **6**, tedy naměřených 3,7° s rezervou na nepřesnost
montáže); **`wedgefill=0` vrací přesně původní chování** pro A/B. Měřidlo je
`ARBot.Analyze wedge` (`--wedgefill=`, `--wedgeconf=`, `--limit=`).

⚠️ **Na zařízení to neběželo** — ověřeno buildem, testy a měřením nad záznamem ze zařízení.

### Rozšíření `CameraFrame` (FormatVersion 3 → 4)

- **`CameraFrame.Projection`** — neutrální DTO (bez závislosti na RealSense): `Intrinsics`,
  `inverseIntrinsics`, `from`, `to`, `Transformation`. ≈ 150 B/snímek proti ~1 MB obrazů.
  Cache `toDistortCache` / `camera2DToCamera3DCache` se **neserializují** (jsou odvozené a velké —
  640×480 ≈ 5 MB) — staví se líně při načtení a drží se **per kamera**, ne per snímek.
  Získává se z `IDepthCameraProjection.Info` (default implementace vrací `null`, aby testovací
  projekce nemusely nic doplňovat).

### Update model

Inverzní senzorový model škálovaný důvěrou buňky:

```
Obstacle → L += l_occ  · Confidence        (l_occ  = +0,85)
Free     → L += l_free · Confidence        (l_free = −0,40)
Unknown  → nic                              ← Unknown ≠ Free
clamp(L, ±5)
```

Dvě kamery = dva nezávislé hlasy, log-odds je sčítá; mírná přehnaná jistota v překryvu je
ošetřená clampem.

---

## Stavy buňky

Z obou kanálů se odvozuje trojice stavů. Kanály jsou **rovnocenné** — neprůjezdnost od
kteréhokoli z nich stačí:

| stav | podmínka | plánování | jízda |
|---|---|---|---|
| `FREE` | oba kanály **jistě** průjezdné | ano | plná rychlost dle odstupu |
| `BLOCKED` | **kterýkoli** kanál jistě neprůjezdný | ne | — |
| `UNKNOWN` | jinak (včetně „o cestě nic nevím") | ano, s penalizací | **nesmí se do ní vjet** |

**Zásadní detail, symetrický k `Unknown ≠ Free`:** „nemám o cestě data" **≠** „není to cesta".
`LRoad` smí blokovat jen pod prahem *s dostatečnou jistotou* (`LRoad < −l_θ`), ne při `LRoad ≈ 0`.
Jinak by robot stál hned po startu, protože RGB kanál je zpočátku všude nulový.

---


### Únik z blokované buňky (18. 8. 2026)

Buňka je `BLOCKED`, když ji zablokuje **kterýkoli** kanál — pro plánování je to správně, oběma se
vyhýbáme. Rozdíl mezi kanály ale začne být podstatný ve chvíli, kdy robot v blokované buňce **už
stojí**: plánovač vracel `RobotBlocked`, žádnou dráhu, a robot tam zůstal stát navždy.

**Nález ze záznamu `20260818-093903.rec`:** robot dobrzdil z 1,1 m/s mimo koridor a od 09:39:19.5 do
konce záznamu (5 s, 47 plánů) hlásil `RobotBlocked`. Buňka pod ním měla `LOcc = −4,85` (**hloubka na
záporném dorazu: jistě volno**) a `LRoad = +5,00` (**barva na kladném dorazu: jistě mimo cestu**).
Nejbližší nezablokovaná buňka byla **0,05 m** daleko — jedna buňka. Nebyla to tedy fyzická překážka,
ale okraj cesty; robot uvázl 5 cm od svobody.

Relaxace gridu by nepomohla: `LRoad` sedí na clampu a robot stojí, takže žádné nové pozorování
nepřichází — a buňku pod sebou dopředu hledící kamera nikdy neuvidí. Evidence-based zapomínání
(které grid má — tedy přepis novým pozorováním; časový rozpad nemá) se tedy nemá o co opřít.

**Dělicí čára je proto kanál, ne vzdálenost:**

> Ven se smí přes buňky blokované **semantikou** (z trávy zpátky na cestu). Přes buňky blokované
> **geometrií** se nesmí nikdy — do zdi se nejede.

Chování (`LocalPathPlanner.PlanEscape`, stav `EscapingBlocked`):

- Cílem hledání **není cíl mise**, ale **nejbližší buňka průjezdná běžným pravidlem**
  (není `BLOCKED` a má odstup ≥ `SafeDist`) — odtud může pokračovat normální plánování.
- Hledá se **uniformní cenou** (Dijkstra, bez heuristiky — cíl není bod) a jen do
  `EscapeMaxLength` (default 1,5 m). Když je nejbližší legální buňka dál, vrací se `RobotBlocked`:
  bloudit metry mimo cestu je horší než stát a nechat to na vyšší vrstvě.
- **Výchozí buňka je vždy průjezdná** — robot na ní stojí, takže z ní odjet musí i tehdy, když ji
  blokuje geometrie (typicky posun mapy chybou lokalizace). Do *další* geometricky blokované buňky
  se nevjede.
- Průjezd semanticky blokovanou buňkou je dražší (`EscapeBlockedCostFactor`, default 4×), aby únik
  mimo cestu strávil co nejméně.
- **Rychlost neřeší žádný zvláštní strop.** Uvnitř skvrny není před robotem nic potvrzeně sjízdného,
  takže brzdná obálka srazí rychlost na `MinCostSpeed` sama — únik je popojetí krokem. Kdyby se to
  v praxi ukázalo jako příliš pomalé, je to na samostatný knoflík.
- Na konci úniku robot **zastaví** (`finalGoal: true`) a další cyklus už plánuje běžně.

Dvě návaznosti, bez kterých by to nefungovalo:

- **`LocalNavigator.PathCollides`** by únikovou dráhu okamžitě zahodil jako kolizi (vede přes
  `BLOCKED` a s malým odstupem). Pro únikovou dráhu se proto kolize posuzuje **jen podle geometrie**
  — tedy tímtéž pravidlem, jakým se plánovala. **Od 9. 10. 2026 včetně výjimky pro buňku pod
  robotem** (kontrola je vytažená do `PathCollision.Collides`): plánovač z ní smí odjet, i když ji
  blokuje geometrie, ale kontrola ji dřív hlásila jako kolizi v 0,00 m — falešné „NOUZOVE
  ZASTAVENI" a přerušený únik ([`lp-unik-kontrola-kolize-startu`](ukoly.md#lp-unik-kontrola-kolize-startu)).
  ⚠️ Kontrola běží **i u stojícího robotu**: k brzdné dráze se přičítá rezerva jedné buňky, takže
  se vždy prověří aspoň prvních 5 cm dráhy.
- **`GlobalNavigator.OnLocalPlan`**: `EscapingBlocked` záměrně nepadne ani do „selhání", ani do
  „platný plán". Série selhání se vynuluje (uváznutí nesmí nakonec zavřít hranu, která je
  v pořádku) a detektor záseku zůstane odzbrojený, dokud únik trvá.

**Co se nezměnilo:** pravidlo „kterýkoli kanál blokuje ⇒ `BLOCKED`" pro běžné plánování. Mění se
výhradně chování ve chvíli, kdy robot v blokované buňce už stojí (regresní test na to je).

**Odloženo:** zapisovat pod půdorysem robotu důkaz „volno" do kanálu **hloubky** (robot tam
prokazatelně stojí, a je to jediná buňka, kterou kamera nikdy neuvidí). Do semantického kanálu se
psát nesmí — jinak by se robot naučil, že cesta je všude, kam zabloudí. Pomohlo by jen na zdánlivou
překážku z hloubky pod celým půdorysem a zápis podle chybné pózy by smazal skutečnou překážku ve
slepé zóně; čeká, až se takový `RobotBlocked` objeví v záznamu (`lp-zapis-volna-pod-robotem`).

**Na robotu ověřeno 25. 9. 2026** (Track, `20260925-142428.rec`): po posunu gridu korekcí pózy
dvakrát `EscapingBlocked`, robot pokaždé za 6–10 s vyjel a pokračoval
(`lp-grid-posun-pomalou-korekci`).

### Falešné „NOUZOVE ZASTAVENI – kolize 0,00 m" u běžné dráhy (změřeno 11. 10. 2026)

`PathCollision.Collides` hlásí kolizi při odstupu pod `SafeDist` (0,4 m), kdežto plánovač uniká až
pod `SafeDist − buňka/2` (0,375 m) a buňky s odstupem mezi tím bere jako start. Když v cyklu
nevznikne nová dráha, kontrola staré dráhy pak „koliduje v 0,00 m", regulátor se zahodí a v logu je
NOUZOVE ZASTAVENI (`lp-kolize-pri-stani`). Dosud odvozené z kódu; `ARBot.Analyze kolize` to ověřilo
nad záznamy — kontrolu **zopakuje** (tentýž `PathCollision.Collides`) nad gridem ze snímku
`OccupancyGridMsg` s dráhou, kterou runtime naposledy předal (v **pořadí zpracování**, ne podle času
snímku — snímky dvou kamer chodí přeházeně), a s buňkou robotu, ze které **plánovač v témže cyklu
startoval** (zpráva `AbortedCollision` je jeho výsledek s přepsaným stavem).

V záznamech 2. 9.–1. 10. je hlášek **18, všechny „0,00 m"**: 13 u běžné dráhy (Kolo 4 9×, 18. 9. 4×)
a 5 u únikové (1. 10. 3×, 23. 9., 25. 9.).

**Běžná dráha (13) — zopakováno všech 13:**
- robot **stál nebo se plazil** (|v| ≤ 0,06 m/s, 12× pod 0,05), za jízdy ani jednou;
- trefa byla **vždy buňka s odstupem 0,381–0,391 m** (volná nebo neznámá), tedy v pásmu
  0,375–0,4 m — skutečná překážka (pod 0,375 m nebo `Blocked`) ani jednou;
- **6× buňka pod robotem** (robot stál v pásmu), **7× startovní buňka staré dráhy**: robot stál
  v buňce s odstupem 0,4–0,424 m, plánovač z ní nenašel dráhu (`GoalUnsafe` / `Partial` bez dráhy —
  robot už byl na nejbližším bezpečném místě) a kontrola trefila start dráhy, jejíž průmět je
  desetiny mm od robotu;
- navigace měla **cíl ve všech 13** (Kolo 4 `OffRoute`, 18. 9. `Driving`) — případ „stará dráha
  po `ClearGoal`" se v datech nevyskytl;
- dráha byla 8× čerstvá (≤ 0,4 s) a **5× stará 9–14 s** — tu už nižší smyčka nejela (po
  `PathControlTimeOut` 0,5 s dobrzdí a stojícímu robotu nuluje otáčení), kontrola jen vyrobila hlášku.

| navržená oprava | kolik z 13 odstraní | co ztratí |
|---|---|---|
| (a) nekontrolovat stojící robot (\|v\| < 0,05) | 12 (zůstane 1 při 0,06 m/s) | ochranu při rozjezdu ze stání |
| **(b) práh kolize = práh úniku** (`SafeDist − buňka/2`, nebo `Blocked`) | **všech 13** (protifakt v `kolize`) | za jízdy by po dráze, kterou plánovač nenahradil, nezastavila na buňce v pásmu, až na bližší; podél buňky v pásmu 0,375–0,4 m nezastaví vůbec — změřené to není, všech 18 hlášek bylo do 0,07 m/s |
| (c) mazat `activePath` s cílem | 0 | — |
| (d) zahodit dráhu, kterou nižší smyčka už nejede (starší než `PathControlTimeOut` + dobrzdění) | 5 (protifakt v `kolize`) | nic — kontrola dráhy, kterou smyčka nejede, nemá fyzický zásah |

(b) míří na příčinu (dva prahy pro totéž); plánovač by takovou dráhu sám nenaplánoval, protože
mimo start žádá aspoň `SafeDist`. (d) je hygiena navíc.

**Úniková dráha (5):** oprava z 9. 10. vyjímá buňku pod robotem. Dnešním kódem se zopakují 3 z 5:
25. 9. trefa **startovní buňky dráhy** (geometrie) — tu by odstranila i výjimka pro buňku prvního bodu
dráhy (protifakt (e)); 23. 9. trefí start dráhy, ale s výjimkou pak ještě další geometricky blokovanou
buňku ~5 cm dál; 1. 10. 15:27:51 sousední geometricky blokovanou buňku. ⚠️ Tady je rekonstrukce
nejistá — póza se v těch okamžicích posouvala korekcemi o 3–9 cm za 0,1 s — a výjimka startu by
pomohla jen v jednom ze tří. Hlášky z 18. 9. (4×), dřív vedené jako úniková dráha
(`lp-unik-kontrola-kolize-startu`), jsou podle téhož měření **běžná dráha** (`Partial`).

✅ **Oprava (b) zrealizována 11. 10. 2026** (rozhodnutí autora): práh je jedno pravidlo
`LocalPlannerConfig.TightClearance(buňka)` = `SafeDist − buňka/2`, které volá plánovač (start pod ním
→ únik) i `PathCollision.Collides` (kolize běžné dráhy pod ním nebo v `Blocked`). Přehrání nad
záznamy (`ARBot.Analyze kolize`) s novým kódem: z 13 hlášek u běžné dráhy se **nezopakuje žádná**
(se starým prahem 13). Únikové dráhy se to netýká (geometrie, beze změny). 6 nových testů
v `PathCollisionTests` (hodnota prahu, robot v pásmu, start staré dráhy v pásmu, překážka pod 0,375 m
ve stání i za jízdy, plánovač a kontrola nad touž buňkou se shodnou); návrat ke starému prahu shodí 4
z nich.
⚠️ Na zařízení neběželo.

✅ **Oprava (d) zrealizována 11. 10. 2026** (rozhodnutí autora): `LocalNavigator` kontroluje kolizi
jen u dráhy, kterou řídicí smyčka **jede** — rozhoduje `ControlLoop.IsDriving(regulátor)`. Nejede
ji, když regulátor už není aktuální (vyměnil ho někdo jiný, `null` = stát), nebo je **dojetý**:
zastaralý (`PathControlTimeOut`), dopředný příkaz po něm dobrzdil na nulu a kola stála (neznámý stav
motorů = stojí) — tentýž stav, ve kterém tik od 5. 10. 2026 nuluje rotaci
(`lp-zastaraly-regulator-toci-na-miste`). Od té chvíle je dojetý regulátor pro tik **trvale mrtvý**:
smyčka posílá (0, 0) bez ohledu na něj, i když se kola pak pohnou, dokud nepřijde nové nastavení
`Regulator` — takže jediný zásah kontroly, zahodit regulátor, by nic nezměnil. Navigátor dráhu zahodí
(počítadlo `ExpiredPaths` a škrcená hláška „rozjeta draha zahozena…" do `Trace`, aby se to dalo na
zařízení odlišit od „kontrola běžela a nic nenašla") a regulátor ve smyčce nechá. Dokud se po dráze
dobrzďuje nebo robot ještě dojíždí (kola se točí), kontrola běží dál. **Pravidlo drží smyčka, ne
navigátor:** navigátor by stáří dráhy musel měřit časem snímků (ve 20–25 % mimo pořadí) a dobu
dobrzdění odhadovat, kdežto smyčka ví, kdy dráhu přestala jet.

⚠️ **Dvě vady první verze našla nezávislá revize týž den** (obě opravené, s testy):
- **Dojetí bylo jen zapamatované, ne vynucené.** Příznak „dojetý" byl trvalý, ale nulování rotace se
  každý takt posuzovalo znovu: když se po dojetí kola pohnula (strčení, tik enkodéru, výpadkový rámec
  motorové jednotky, po kterém přijde skutečné měření), smyčka zase točila podle staré dráhy — a to
  se samo udrží, protože rotace kola roztočí — zatímco navigátor dráhu už nehlídal. Reprodukováno
  (dif 0,0615 při `IsDriving` = `false`). Proto je dojetý regulátor trvale mrtvý a smyčka ho už ani
  nevolá (jeho výjimka ani diagnostika by nepopisovaly nic, co jelo do motorů). U dojetého regulátoru
  tak pohnutí kol točení už neobnoví — ⚠️ **točení, které si zastaralý regulátor udrží sám, to ale
  neřeší:** když dopředný příkaz dobrzdí na nulu a rotace z regulátoru drží kola v pohybu, „stojí"
  nenastane, dráha se nezamkne a robot dotáčí podle staré dráhy (díra v opravě z 5. 10. 2026, nový
  nález [`lp-zastaraly-regulator-rotace-drzi-kola`](ukoly.md#lp-zastaraly-regulator-rotace-drzi-kola)).
  (d) tím bezpečnost nezhoršuje — `IsDriving` zůstává `true` a kontrola kolize běží.
- **Souběh regulátoru a jeho čerstvosti.** Setter zapisoval regulátor a příznak „čerstvý" dvěma
  zápisy; takt, který se vklínil mezi ně, posoudil nový regulátor podle stáří starého (u dojetého ho
  označil za dojetý, navigátor by zahodil dráhu, kterou smyčka vzápětí jede), nebo naopak jel na
  takt starý jako čerstvý. Dnes je to jedna volatile reference na „slot" (nové nastavení = nový slot,
  i pro tutéž instanci).

Přehrání (`ARBot.Analyze kolize`; protifakt (d) rekonstruuje pravidlo tiku **přibližně** — trvalé
zamknutí prvním taktem s nulovým dopředným příkazem a stojícími koly po zastarání, stáří ale od času
snímku a dopředný příkaz až po nouzovém zastavení, obojí se liší do jednoho taktu): samotná (d) by
odstranila **5 ze 13** hlášek u běžné dráhy, právě ty nad dráhou starou 9–14 s (smyčka ji dojela
0,5–0,6 s po předání); spolu s (b) nezbude žádná. Tři hlášky u únikové dráhy, které dnešní kód
zopakuje, (d) neřeší — dráha byla čerstvá a smyčka ji jela. ⚠️ **Rekonstrukce nesmí posuzovat rotaci
z příkazu:** binárky před 5. 10. 2026 u zastaralé dráhy točily na místě, takže první verze protifaktu
(„příkaz je (0, 0)") nezabrala ani jednou. Testy: 10 případů v `ControlLoopTests` (`IsDriving`:
čerstvý, dojetý se stavem motorů i bez něj, během dobrzdění, kola se točí, nový po dojetí starého,
tatáž instance nastavená znovu, dojetý zůstane mrtvý i po pohnutí kol, dojetý se nevolá, vyměněný
nebo `null`) a 3
v `LocalNavigatorTest` (kontrola scény: jetá dráha s překážkou pod 0,375 m nouzově zastaví; dojetá
i jinde zahozená se zahodí bez hlášky). Mutace: bez kroku (2c) spadnou 2, bez zamknutí 7, bez
netečnosti dojetého (regulátor se volá dál) 2. Vyřeší to i případ „stará dráha po `ClearGoal`" (stanoviště), který se v datech
nevyskytl. Známé meze (druhé kolo revize, neopravuje se): (1) po zaseknutí taktů (≥ `PathControlTimeOut`)
razítkuje dohánění čerstvý regulátor časem mřížky, takže se v téže dávce může jevit zastaralý — a u
stojícího robotu se zamkne jako dojetý až do dalšího předání (razítkování je staré chování, nová je jen
trvalost; další snímek s cílem předá nový plán); (2) jeden výpadkový rámec motorů (stav neznámý = stojí)
nebo přesná nula enkodéru při dojezdu dráhu zamkne a zbytek dojezdu jede bez zatáčení — dopředný příkaz
je v tu chvíli už nulový. ⚠️ Na zařízení neběželo. Výjimka startu únikové dráhy (e) zůstává k rozhodnutí.

### ⚠️ Uváznutí na konci Tracku 1. 10. 2026 — únik nestačil (rozbor 7. 10. 2026)

Dotaz autora: proč robot na konci Tracku (`records/test/20261001-144638.rec`, binárka f848fdf —
grid ještě **ve světě**, `localframe=odom` v ní nebyl) stál v blokované oblasti, nespustil se
únikový manévr ani „vrtění na místě", a jestli grid nemá zapomínat stará měření. Rozbor
`ARBot.Analyze zasek` (vznikl k tomu) a dvěma nezávislými skeptiky; registr
[`lp-uvaznuti-v-zatackach`](ukoly.md#lp-uvaznuti-v-zatackach).

**Co se stalo:** `RobotBlocked` **132,5 s** (15:25:22,6–15:27:35,0) a po 11 s jízdy znovu **42 s**
(15:27:52 do `/stop` obsluhy). Robot stál na **volném asfaltu** — kamery ukazují silnici a v pásmu
0,7–1,5 m před robotem bylo 737 ze 737 buněk `Free`.

![Půdorys gridu v rámci robotu v 15:25:34: kanály, kdy kamera buňku naposledy viděla, jak dlouho se hodnota nezměnila](media/uvaznuti-20261001-152534-grid.png)
![Snímky kamer téhož okamžiku: volný asfalt](media/uvaznuti-20261001-152534-kamery.png)

**Proč:** robot jel ~1 m od levé krajnice (tráva, obrubník, plot) a hloubka ji zapsala do gridu.
Pak přišla série měření koridoru (NIS 97 → 28) a **limit kroku** (`corridorslew=0.5`) ji rozložil na
kroky 0,12–0,24 m — **pod tolerancí `PoseJumpDetector` (0,5 m), takže se grid nesmazal** — a póza se
za 5 s posunula o **1,51 m** (podruhé za 9 s o 1,93 m) doleva. Grid ve světě zůstal na místě, takže se
robot v něm ocitl **uprostřed pásu krajnice zapsaného 1–4 s předtím**: pod půdorysem 87–102 ze ~110
buněk blokovaných **geometrií** (sémantika tam říkala „cesta" nebo nic), odstup 0,00 m. Korekce byly
nejspíš oprávněné (vracely pózu, která v zatáčce při slepém koridoru ujela) — vadný je grid, který
korekci nenásleduje (`lp-grid-posun-pomalou-korekci`, léčba `localframe=odom`).

**Odkud se nesoulad 1,5 m vzal (rozbor 1. 11. 2026):** z chyby **kurzu** vzniklé v zatáčce, ne
z podélného driftu. Měřeno `ARBot.Analyze skok --from=2200 --to=2320
--useky=2200,2240,2253.5,2257,2270.5,2306,2309.4,2314.6,2318.3`.

Posun v 15:25:19,7–23,1 udělalo **sedm korekcí koridoru** po 0,13–0,24 m, dohromady 1,26 m.
V okně 2295–2320 s je to 1,50 m kolmo na hranu a jen −0,03 m podél ní; GPS a nepřesnost
predikce dají ~0,4 m podél kurzu. Koridor tehdy poprvé po 5 s slepoty viděl **obě** hrany na úseku
za zatáčkou (azimut 82°). Čtyřikrát po sobě naměřil, že robot je o **1,6–2,0 m víc vlevo**, než ho
kladla fúze s mapou. Měření se shodují mezi sebou, nejde tedy o odlehlou hodnotu.

Koridor měl pravdu, potvrzují to dva nezávislé zdroje:
- **GPS:** GPS − póza se během 11 m jízdy ze zatáčky (15:25:11,5–19,7) posunulo o 1,4 m na západ
  a po korekcích se vrátilo na hodnotu z rovinky před zatáčkou.
- **Gyro:** mrtvý odhad s kurzem z gyra (ukotveným na rovince) se za tutéž jízdu odtrhl od pózy
  fúze o 1,3 m na západ-severozápad. Tam ji koridor pak posunul (1,5 m na západ).

Příčinou je **kurz fúze o 6–8° vpravo**, tedy ven ze zatáčky: 11 m × sin 7° ≈ 1,3 m.
- Od poslední dobré polohy na rovince (15:24:18,5) se fúze otočila o 7,8° méně než gyro.
  VN100 se s gyrem shoduje do 1,5°.
- Směr posunu GPS v 15:25:14–19 je o 4–17° (průměr 11°) vlevo od kurzu fúze.
- Koridor za zatáčkou naměřil v kurzu −8,0 / −6,6 / −5,1° a otočil fúzi o +6,3° zpět.

Kde se chyba kurzu nabrala:

| úsek | co se dělo | fúze − gyro | fúze − VN100 | mechanismus |
|---|---|---|---|---|
| 15:24:22–35,5 | slepá zatáčka za jízdy, 13 m (`AmbiguousEdge`, `NotParallel`) | −4,1° | −2,6° | Koridor, který na rovince drží kurz na azimutu hrany, nemá co měřit. Kurz převezme kompas (podlaha 5°, 1 Hz). VN100 je tu proti směru posunu GPS ~3,7° vpravo (bias), fúze proti GPS +0,2°, a fúze k němu sjela (fúze − VN100 z +3,6° na +1,0°). |
| 15:24:35,5–15:25:11 | 35 s stání v zatáčce, únik točil robotem na místě | −2,4° | −3,4° | Fúze se dostala **za** kompas, a to umí jen měření kurzu z koridoru. To měřilo jen z levé hrany a kurz kamera − mapa měl převážně kladný (průměr ~+1,5°, max +6,3°). Kladný rozdíl táhne kurz doprava. Odpovídá to vychýlení tětivou (`lok-koridor-slepy-v-zatacce`): přímka proložená zakřiveným okrajem je otočená do zatáčky, takže robot vypadá otočený ven. |
| 15:25:11–14,4 | výjezd ze zatáčky | −0,7° | −1,5° | Tři měření koridoru (+3,6 až +6,2°) táhla kurz dál doprava. |

Podélný drift pózy (`lok-fuze-poza-pred-koly`, ~1,9 % dráhy) dá na 11 m jen ~0,2 m, a to podél
kurzu. Kola tu nerozhodla: ve slepé zatáčce se otočila jako gyro (36,2 proti 37,0°) a při stání
víc než gyro, tedy na opačnou stranu. ⚠️ `localframe=odom` odstraní dopad na grid, ne chybu
kurzu: o 1,3 m by se posunula mrkev, ne robot v mapě. Chybu samotnou řeší až druhý krok
`lok-koridor-slepy-v-zatacce` (kurz z koridoru v zatáčce a ve stání neposílat) a bias kurzu
VN100 jako stav EKF.

**Proč únik nepomohl:** `PlanEscape` smí přes geometrii **jen ze startovní buňky** a všichni sousedé
byli geometricky blokovaní — únik dosáhl 1 buňky a východ neexistoval ani do 8 m, ačkoli bez zákazu
geometrie ležel **0,53–0,90 m vpředu**. Únik se přitom dvakrát spustil (`EscapingBlocked`
15:25:20–22 a 15:27:46–51), otočil robotem k východu a plížil se 0,05 m/s — ale korekce táhla pózu
opačným směrem ~0,2 m/s a prohrál. Obě „NOUZOVE ZASTAVENI – kolize 0,00 m" jsou falešné:
`PathCollides` nevyjímá startovní buňku únikové dráhy ([`lp-unik-kontrola-kolize-startu`](ukoly.md#lp-unik-kontrola-kolize-startu);
opraveno 9. 10. 2026).

**Proč se to nevyřešilo samo — a zapomínání:** grid **časový rozpad nemá** (viz „Zapomínání" výš).
Buňky pod robotem a do 0,7 m kolem něj kamera během stání ani jednou neviděla (kamery zapisují až od
~0,2–0,5 m před robotem) a jejich hodnota se **134 s nezměnila**. Otočka na místě to nespraví:
obsluha ve druhém stání otočila robotem o 49° a pod půdorysem se nezměnila **ani jedna** buňka.
Vyšší vrstvy jsou při `RobotBlocked` odzbrojené (detektor A bere jen platný plán, C od 29. 9. jen
`NoRoute`), mise Track nemá timeout a nic se nehlásí ([`nav-uvaznuti-neohlasene`](ukoly.md#nav-uvaznuti-neohlasene));
couvnutí ani otočka neexistují ([`nav-recovery-manevr`](ukoly.md#nav-recovery-manevr), odloženo). První
stání ukončilo jen **smazání gridu**: obsluha robotem rychle otočila, fúze věřila kolům víc než gyru,
kurz zaostal o 11–13° (skok 7–8,5° na snímek nad toleranci 5°) a detektor skoku grid smazal ([`lok-fuze-rucni-otoceni`](ukoly.md#lok-fuze-rucni-otoceni))
— robot do 0,3 s jel. Zapomenout tedy stačilo.

**Vzor přes celou jízdu:** 8 epizod úniku / uváznutí (445 s, 17,7 % mise) a **všech 8 ve dvou ~90°
zatáčkách** cyklostezky; 29 z 32 začátků úniku přišlo do 0,2 s po odeslaném měření koridoru. V zatáčce
koridor 7–14 s neměří ([`lok-koridor-slepy-v-zatacce`](ukoly.md#lok-koridor-slepy-v-zatacce)) a plán
vede robot 0,42–0,74 m od vnitřní hrany, kdežto práh úniku je 0,35 m — malá korekce stačí.

![Epizody stání v Tracku 1. 10. 2026: všechny ve dvou zatáčkách](media/uvaznuti-20261001-epizody-mapa.png)

**Protifakty nad snímky gridu ze záznamu** (statické, ne replay jízdy; rozhoduje autor):

| léčba | konec Tracku |
|---|---|
| `localframe=odom` (výchozí od 5. 10.) | odstraní spouštěč (korekce posune cíl, ne robota) — **hypotéza, na HW neověřeno** |
| únik smí přes geometrii v půdorysu r ≤ 0,3 / 0,4 / 0,6 m | východ do 1,5 m ve 246 / 306 / 319 z 319 snímků `RobotBlocked`; totéž musí dostat `PathCollides` |
| časový rozpad nepozorovaných buněk geometrie, poločas 10 / 30 / 60 s | běžné plánování / jen únik / nestačí; za jízdy by 10 s zasáhl ~10 % vzorků (hlavně po stání) |
| rozpad jen sémantického kanálu | nepomůže (blokovala hloubka) |
| otočka na místě | nepomůže sama (pod půdorys kamera nevidí) |

⚠️ **18. 9. 2026 to bylo jinak** (`lp-zasek-v-blokovane-mape`, vysvětleno týmž měřidlem): skutečný
slepý konec chodníku a `AlreadyAtGoal` s nedosažitelnou mrkví ([`lp-alreadyatgoal-lokalni-minimum`](ukoly.md#lp-alreadyatgoal-lokalni-minimum)).

---

## Vzdálenostní pole a rychlostní stropy

Z masky `BLOCKED` → **euklidovský distance transform** (Felzenszwalb–Huttenlocher, dva průchody,
O(N)) → pole `d[buňka]` = vzdálenost k nejbližšímu neprůjezdnému místu [m].

```
d < SafeDist                → neprůjezdné (tvrdá podmínka, nikdy se neporuší)

SMĚROVÝ model (výchozí od 3. 9. 2026, envelope=directional):
  closing      = max(0, −t · ∇d)                       // rychlost přibližování k překážce na jednotku v (0..1)
  v_along(d)   = v_max · (d − SafeDist) / EdgeMarginM   // ořezáno na ⟨0; v_max⟩ — podél překážky
  v_closing    = √(2 · a · (d − SafeDist)) / closing    // kolmo: ubrzdit před SafeDist (closing = 0 → bez omezení)
  v_env        = min(v_along, v_closing)

RADIÁLNÍ model (původní, envelope=radial, pro A/B):
  v_clear(d)   = v_max · (d − SafeDist) / (PrefDist − SafeDist)     // ořezáno na ⟨0; v_max⟩
```

`SafeDist = 0,40 m` je **tvrdý** minimální odstup. **Směrový model** rozlišuje, kam dráha míří:
`t` je směr dráhy ve vzorku, `∇d` gradient pole odstupů (centrální diference ze snímku; EDT je
1-lipschitzovský, takže `|∇d| ≤ 1`; na hřebeni pole, tedy uprostřed cesty, je ~0). Riziko u okraje je
**kolmé** — jak rychle se k němu robot blíží — a to řeší `v_closing` jako brzdnou dráhu k hranici.
Jízda **podél** okraje robota nepřibližuje, jediné, před čím tam rampa chrání, je příčná chyba
sledování dráhy; proto je `EdgeMarginM` úzké pásmo (0,15 m, v simulaci je příčná chyba sledování
p50 0,01–0,05 m). ✅ **Přeměřeno na zařízení 5. 10. 2026** (`ARBot.Analyze drive`, čtyři jízdy 18. a
29. 9.): odchylka od dráhy, kterou regulátor v taktu jel, p50 1–9 mm, **p99 2,6–9,3 cm**, nad 0,15 m
v 0,02–0,44 % taktů — pásmo stačí, s rezervou ~1,6× proti nejhorší jízdě. Plán se obnovuje každých
~0,12 s a začíná u robotu, takže odchylka roste jen se stářím plánu (FreeRun 29. 9.: p50 8 mm při
stáří do 0,15 s, 53 mm při 0,3–0,6 s). Robot byl **pod `SafeDist`** v 0,19–0,70 % taktů, ale
s odchylkou od dráhy p50 0–6 mm — tam se pod ním změnila **mapa** (nová překážka, posun gridu),
ne sledování, a to šířka pásma nevyřeší. Uzel dostává **minimum obálky přes vzorky svého okna**, ne obálku
minima odstupu — ve směrovém modelu záleží u každého vzorku i na směru.

*Proč:* radiální rampa trestala **blízkost** okraje bez ohledu na směr. FreeRun v pravé polovině
2 m cesty jede 0,5 m od trávy, tedy ve čtvrtině rampy `SafeDist..PrefDist`, a robot jel trvale
0,3 m/s (naměřeno 3. 9. 2026, jakmile obálka začala řídit). Směrově vyjde při 0,5 m podél okraje
`0,8 · v_max`. Tráva je přitom podle zadání soutěže zeď (vjezd = konec), takže se řešil model, ne
sémantika. Původní `PrefDist = 0,80 m` („bezpečně volno pro průjezd i otáčení") platí jen
v radiálním režimu. Tatáž obálka dává i **cenu hran A\*** (`VCost(d, closing)`), takže plánovač
zdražuje přibližování k překážce, ne jízdu podél ní. Rozhodnutí: [decisions.md](decisions.md), 3. 9. 2026.

Robot se modeluje **opsanou kružnicí** (pro diferenciál, který se točí na místě, je to poctivý
model). Zpřesnění na kapsli (`OsmNav.Colider.RobotFootprint`) je možné později.

**Těsný start = únik, žádná zóna (od 3. 9. 2026).** Do té doby tu byla „eskapovací zóna": v okolí
`EscapeRadius` (0,5 m) od výchozí buňky se připouštěl i menší odstup než `SafeDist`, aby robot, který
zastavil blíž u překážky, měl odkud odjet. Zóna ale byla **symetrická** (pustila robota i blíž
k překážce) a **posouvala se s robotem**, takže když ležel cíl za okrajem cesty, robot se k trávě
doplížil po buňce s libovolně velkým `SafeDist` — naměřeno s mrkví FreeRunu v trávě a `SafeDist`
0,7 m. Dnes je pravidlo průjezdnosti **tvrdé a bez výjimek** (`SafeDist` se neslevuje nikde) a robot
stojící těsně u překážky (odstup pod `SafeDist`) se řeší **stejně jako robot v blokované buňce**:
únikem (`EscapingBlocked`) k nejbližší buňce, odkud jde plánovat běžně, kde zastaví. Únik míří
k nejbližší bezpečné buňce, ne k cíli, takže vede vždy **pryč** od překážky. **Hystereze půl buňky:**
únik se spouští až pod `SafeDist − Resolution/2`, končí na plném `SafeDist`; bez ní by robot, který
vyjel na buňku těsně nad `SafeDist`, po šumu gridu příště znovu „unikal" a na hranici kmital.
Rozhodnutí: [decisions.md](decisions.md), 3. 9. 2026.

**Cíl v nesjízdné nebo těsné buňce se hlásí zvlášť (od 3. 9. 2026).** `GoalBlocked` = cílová buňka
je `BLOCKED` (tráva, překážka), `GoalUnsafe` = volná, ale s odstupem pod `SafeDist`. V obou
případech plán vede k nejbližší bezpečné buňce a **na konci zastaví** (koncová rychlost 0). Dřív to
vycházelo jako `Partial` (stav pro legitimní „cíl za horizontem") a na konci dráhy jako
`AlreadyAtGoal`, takže mrkev položená do trávy vypadala jako „už jsem v cíli". Co s tím udělat,
rozhoduje **producent cíle** (mise, globální navigace), ne plánovač — ten neví, jestli cesta končí,
nebo mrkev jen přestřelila zatáčku. `GlobalNavigator.OnLocalPlan` s nimi zatím zachází jako
s `Partial` (plán platný, ne selhání), aby se chování nezměnilo potichu; reakce je otevřená.

**Slepý konec se hlásí jako `LocalMinimum` (od 9. 10. 2026).** Když mrkev není dosažitelná a nejbližší
dosažitelná buňka je ta pod robotem (zeď nebo konec chodníku mezi robotem a mrkví), plán nemá dráhu
a robot stojí — dřív to ale vycházelo jako `AlreadyAtGoal` („jsem v cíli") bez ohledu na vzdálenost
mrkve, takže globální navigace měla detektor záseku vypnutý a 18. 9. 2026 robot stál minuty u mrkve
7 m daleko ([`lp-alreadyatgoal-lokalni-minimum`](ukoly.md#lp-alreadyatgoal-lokalni-minimum)).
`AlreadyAtGoal` teď znamená jen skutečný dojezd (robot v cílové zóně nebo plán `Ok` kratší než hrana).
`GlobalNavigator` bere `LocalMinimum` jako platný plán, takže detektor A po `NoMotionSec` hranu
penalizuje/zavře a trasa se přeplánuje. ⚠️ **Starší záznamy mají slepý konec pod `AlreadyAtGoal`.**
Na stránce náhledu ani v Trace se stav zatím neukazuje (`nav-recovery-manevr`). Na HW neběželo.

### Rychlostní obálka — jeden invariant místo zvláštních pravidel

> **Nikdy nejeď rychleji, než z čeho zastavíš na hranici potvrzeně průjezdného.**

```
v_brake(s) = sqrt(2 · a_dec · s_free)      // s_free = vzdálenost po trase k první ne-FREE buňce
v = min(v_max, v_clear(d), v_brake(s))
```

Tímhle jediným pravidlem se řeší požadavek „skrz neznámo smím plánovat, ale nesmím do něj vjet":
robot naplánuje cestu skrz `UNKNOWN`, jede k němu, a jak se blíží, kamery místo dosvítí — buď se
otevře (obálka povolí dřív, než robot vůbec stihne zpomalit), nebo se ukáže jako `BLOCKED` a
přeplánování ho objede. Žádná zvláštní logika, žádná ručně nastavená „velmi nízká rychlost".

**Půdorys robota je sjízdný (od 3. 9. 2026).** Kamery se sklonem ~20° zem těsně před robotem nevidí
(slepá zóna ~0,5 m) a `Free` vyžaduje potvrzení oběma kanály, takže buňka pod robotem je po startu
`Unknown`, `s_free` je 0 a robot leze `MinCostSpeed`, dokud zónu nepřejede — naměřeno **10 s při
0,05 m/s** na každém startu (a na 2 m dlouhé mapě navždy). Proto se vzorky dráhy blíže než
`FootprintRadiusM` (0,3 m) od robota berou při výpočtu `s_free` jako sjízdné, **pokud nejsou
`BLOCKED`**. Je to fakt, ne domněnka: robot na nich stojí. Do gridu se nic nezapisuje, průjezdnost
ani únik se nemění (robot v trávě se dál plouží). Zamítnuté alternativy: zapsat půdorys do gridu jako
`Free` + cesta (robot v trávě by si pod sebou vyrobil cestu a únik by ztratil spouštěč), presumovat
`Free` v celé slepé zóně (domněnka o prostoru bez senzoru), zvýšit podlahu (maskuje příčinu).

### ⚠️ Nález 7. 9. 2026: v terénu drží rychlost dole `VAlong`, a to hned u robota

Změřeno nad `records/test/20260907-170728.rec` (452 s FreeRunu venku, `maxspeed=1`,
`envelope=directional`, `safedist=0.4`, `backproject=hist`) nástrojem
**`ARBot.Analyze envelope`**. Rekonstrukce z gridu sedí na hlášený `MinClearanceM`
**do jedné buňky v 96,9 %**, takže čísla nejsou domněnka:

| co | kolik |
|---|---|
| **`VAlong`** (odstup od překážky) vázal | **77,2 %** plánů |
| nic (plná rychlost) | 12,7 % |
| `VBrake` (hranice potvrzeného) | 5,9 % |
| `VClosing` (přibližování) | 4,2 % |
| plán na podlaze 0,05 m/s **už v prvním uzlu** | **53,1 %** |
| z plánů na podlaze vázal `VAlong` | **99,8 %** |
| medián nejmenšího odstupu na dráze | **0,403 m** (= `SafeDist`) |
| vázající uzel od robota (p50 / p90) | **0,00 / 0,00 m** |
| medián příkazované rychlosti | **0,05 m/s** (průměr 0,24) |

Tři věci, které z toho plynou a bez rozpadu po uzlech je vidět nebylo:

1. **Není to „nevidím".** `VBrake` má p50 1,00 m/s a volno před robotem p50 1,40 m — půdorys
   robota (`FootprintRadiusM`, 3. 9.) svou práci dělá. Hypotéza „robot se plouží skrz neověřený
   prostor", kvůli které vznikl `LocalPlanReport`, na tomhle záznamu **neplatí** (0,3 % případů
   na podlaze). Hranice potvrzeného je přitom vždy `Unknown`, nikdy `Blocked` — jen leží dost daleko.
2. **Váže uzel u robota, ne konec dráhy.** Medián i p90 vzdálenosti vázajícího uzlu je 0,00 m,
   takže to robota skutečně zdržuje (kdyby vázal konec dráhy, dojede tam za půl sekundy a plán je
   jiný). Minimum přes plán by tyhle dva případy nerozlišilo.
3. **`SafeDist` je zároveň tvrdá hranice A\* i nulový bod rampy.** A\* blíž než `SafeDist` nejde,
   takže v těsném místě je **nejlepší legální dráha zároveň ta, které obálka dá nulu** — 14,1 %
   plánů má odstup *právě* 0,40 m. Plná rychlost podél překážky vyžaduje odstup ≥ 0,55 m
   (`SafeDist + EdgeMarginM`), tedy volný kanál ≥ 1,10 m na obě strany.

**Čím je ta překážka.** Buňka, která odstup dává, je v 58,9 % blokovaná geometrií (hloubka)
a ve 40,6 % semantikou (barva). Souvislá skvrna má p50 **29 buněk** a 52,1 % případů má ≥ 20 buněk
(tedy skutečná hrana), ale **41,5 % má skvrnu do 4 buněk** — izolovaný šum v mapě, který srazí
rychlost na podlahu úplně stejně jako zeď. Volný kanál napříč dráhou u robota je přitom p50
**3,80 m** a kamerový koridor p50 3,60 m (souhlasí), a užší než 1,10 m je jen v 0,8 % —
**cesta je široká, robot jen jede 0,4 m od něčeho blokovaného**.

⚠️ **Příčina, proč jede tak blízko, změřená není.** *(Stav k 7. 9. Hlavní mechanismus nalezen
8. 9. 2026 — je to vyhlazování dráhy, viz sekci níž; tenhle odstavec zůstává, protože podíl
obou příčin v tom záznamu změřený pořád není.)* Kandidáti: chyba kurzu z VN100 (v tomtéž
záznamu p50 −24° proti GPS kurzu, viz [imu-and-frames.md](imu-and-frames.md)) rotuje jak mrkev
FreeRunu, tak zápis do gridu, a při paměti gridu ~2,5 s se buňky zapsané při jiné chybě kurzu
rozmazávají; k tomu 41,5 % skvrn ≤ 4 buňky. **Nejdřív opravit kurz, pak přeměřit** — ladit obálku
nad mapou kreslenou špatným kurzem nemá smysl.

Dvě upřesnění, která vyplynula z implementace:

- **Za hranicí potvrzeného je strop `MinCostSpeed` (~5 cm/s), ne přesná nula.** Důvody jsou dva:
  (a) `PathPlanner` chápe `Speed == 0` u uzlu jako *„bez stropu"*, takže nula by strop naopak
  zrušila (nula patří jen poslednímu uzlu, kde znamená zastavení); (b) tvrdé zastavení může
  zadrhnout — stání samo prostor nedosvítí, zatímco plouživý pohyb ho vyjasní. Za 100 ms tiku je to
  5 mm. Tvrdá garance zůstává jinde: buňky `BLOCKED` na dráze nejsou a `SafeDist` se neporuší.
- **Konec dráhy je vždy hranicí známého** (horizont plánu / kraj gridu), takže brzdná obálka platí
  i tam, kde je za posledním uzlem prostě „konec plánu". Bez toho by poslední uzel dostal plnou
  rychlost a robot by do neověřeného prostoru vlétl s brzdnou dráhou ~1 m. Protože se grid každý
  tik přecentruje na robota, horizont se před robotem posouvá a v otevřeném prostoru se to nikdy
  neprojeví (z 0,8 m/s se ubrzdí na 1,07 m, horizont je 3 m dál).

Prakticky: při 10 Hz přeplánování a dohledu 5 m je hranice potvrzeného obvykle mnohem dál než
brzdná dráha (`0,8² / (2·0,3) ≈ 1,07 m`), takže robot jede naplno a invariant se neprojeví.
Zabere přesně tam, kde má — zatáčka za roh, hrana kopce, oslněná kamera.

### ✅ Příčina nalezena 8. 9. 2026: **vyhlazování zahodí odstup, který cena A\* koupila**

Otázka z nálezu výše zněla *„proč robot nejede středem široké cesty, když je cena = jízdní čas?"*.
Odpověď je v postprocessingu: **A\* skutečně naplánuje časově optimální dráhu, ale
string-pulling ji pak nahradí nejkratší legální lomenou čarou** — a legalita je jen tvrdé
`d ≥ SafeDist`, nikoli cena. `LocalPathPlanner.SegmentPassable` volá `Passable()`, tedy **totéž
pravidlo, které rozhoduje o průjezdnosti, ne `VCost()`**. Vyhlazení tak dráhu **přitiskne zpátky
na hranici tvrdého odstupu** přesně tam, kde se jí A\* vyhýbal.

**Změřeno na syntetické scéně** (rovný volný kanál 3,80 m jako v záznamu, robot v počátku, cíl
2,8 m přímo vpřed, jediná překážka **2×2 buňky** = 10×10 cm, 0,45 m stranou od spojnice;
`SafeDist` 0,40, `EdgeMarginM` 0,15, `MaxSpeed` 1,0):

| scéna | délka dráhy **A\*** | dráha po vyhlazení | `MinClearance` | `Speed` uzlu 0 |
|---|---|---|---|---|
| bez překážky | 2,80 m | přímka | 9,05 m | **1,00 m/s** |
| skvrna 0,45 m od spojnice | 2,92 m | **přímka** (2 uzly) | **0,450 m** | **0,33 m/s** |
| **táž scéna, `EdgeMarginM` = 2,0** | **4,59 m** | **táž přímka** (2 uzly) | **0,450 m** | **0,05 m/s** |
| skvrna 1,2 m od spojnice | 2,80 m | přímka | 1,200 m | 1,00 m/s |

Rozhoduje **třetí řádek**: s dvoumetrovou rampou cena A\* blízkost trestá tak, že plánovač jde
**objížďkou o 1,79 m delší** (4,59 proti 2,80 m) — a **výstup je pořád ta samá přímka
s odstupem 0,450 m**. Vyhlazení tedy celou objížďku zahodí; **na geometrii výsledné dráhy nemá
cenová funkce vliv**, rozhoduje o ní jen tvrdý odstup. To vysvětluje i to, proč je v záznamu
medián nejmenšího odstupu **0,403 m**: `√65 · 0,05 m` je **první kvantum vzdálenostního pole nad
`SafeDist`** — dráha leží přesně na mezi toho, co je ještě legální.

**Druhý násobič je okno uzlu.** Rychlost uzlu *k* je minimum obálky přes **oba** sousední úseky
a `PathResult.Control` strop uzlu vynucuje **podél celého úseku** (viz komentář 3b tamtéž). Po
vyhlazení jsou úseky dlouhé metry, takže **jeden vzorek, který se otře o skvrnu velikosti dlaně,
zastropuje několik metrů jízdy** — v tabulce výše srazila skvrna 10×10 cm celý 2,8m úsek z 1,00
na 0,33 m/s. Sedí to s tím, že v záznamu je vázající uzel v p50 i p90 **0,00 m** od robota
(uzel 0 = celý první, nejdelší vyhlazený úsek) a že **41,5 % skvrn má ≤ 4 buňky**.

**Třetí věc: rampa `VAlong` je útes, ne rampa.** Ve směrovém modelu je cena nad
`SafeDist + EdgeMarginM` = **0,55 m plochá**, takže A\* nemá důvod jít dál než 0,55 m — a pod ní
spadne z plné rychlosti na nulu na **0,15 m**. Vyhlazení dráhu zaparkuje přesně do toho pásma
0,40–0,55 m, kde 15 cm příčné chyby (nebo posun mapy o tři buňky) znamená plazení. V radiálním
modelu (`envelope=radial`) je rampa 0,40–0,80 m, ale ta byla nahrazena právě proto, že trestala
i jízdu **podél** okraje.

### ✅ Léčba (8. 9. 2026): vyhlazování posuzuje ČAS a ověřuje RAMPU (`smooth=`)

`StringPull` přijme zkratku, jen když platí **obojí** (`PathSmoothingMode.TimeAware`, výchozí;
`smooth=passable` vrátí původní pravidlo pro A/B):

1. **Předpovězená rampa se vejde pod obálku** v každém vzorku úseku. Rampou se rozumí to, co
   regulátor skutečně odjede: drží strop vjezdového uzlu (`PathResult.Control` bod 3b) a včas
   dobrzdí na strop výjezdového (`PathPlanner` → `VLimit` → `Dist2Speed`), tedy
   `v(s) = min(v_vjezd, √(v_výjezd² + 2a·(L−s)))`.
2. **Nezhorší to jízdní čas** proti jemnému dělení — tedy proti tomu, co by robot dostal, kdyby
   každá buňka byla vlastní uzel (to je dosažitelný krajní případ, ne teorie).

Rychlosti krajních uzlů se berou ze **zpětné brzdné obálky** podél buněčné dráhy, ne z holé
obálky: robot v tom místě stejně pojede jen tak rychle, jak se stihne zbrzdit na to, co je dál.
Bez toho by reference tvrdila, že se smí jet naplno až do buňky před skvrnou a tam skokem
zpomalit — fyzikálně nemožné, takže by se zamítala i sloučení, která nic nestojí.

**Brzdný zákon si drží profil: `IMotionProfile.Dist2MaxSpeed(dist, endSpeed)`** (přibylo do rozhraní
8. 9. 2026) — *„nejvyšší rychlost, kterou smím mít ve vzdálenosti `dist` před bodem, kde mám být na
`endSpeed`"*. Plánovač si ho neopisuje; volá ho na třech místech (zpětná brzdná obálka v referenci,
strop `vCruise` a předpověď `v(s)` v každém vzorku) a je to **tatáž instance profilu, kterou dostane
`PathPlanner`** (`ARBotRuntime` ji vyrobí jednou a předá do obou; jinak by se ověřovala jiná rampa,
než která se pojede). Čas se pak integruje **přes tytéž vzorky**, ne uzavřeným vzorcem — ten by
předpokládal konstantní deceleraci, kterou třeba `SqrtMotionProfile` nemá.

⚠️ **`Dist2Speed` na to NENÍ.** Není to průběh rychlosti po dráze, ale **jeden krok regulátoru** —
diskrétní lichoběžník s periodou 0,1 s, činitelem 0,9 a `startSpeed` = okamžitá rychlost robotu, ne
strop úseku. V nule vrací nulu, takže použitý jako `v(s)` rozpadne i volnou plochu (naměřeno
**41 uzlů**), a `RegulatorResult` je třída, takže by to alokovalo na každý vzorek. Vztah obou metod
hlídá `MotionProfileParityTests.Dist2MaxSpeed_JeHorniMeziPrikazuDist2Speed_KdyzSeDoMistaVjizdiPodStropem`:
**dokud robot do místa vjíždí pod stropem, příkaz ho nepřekročí.** Ten předpoklad není formalita —
když už robot jede rychleji, než obálka dovoluje, regulátor vrací nejlepší možné brzdění, ne
nesplnitelný strop (`Dist2Speed(0,05, v=0,4, v_e=0)` = **0,252** proti stropu 0,141; z 0,4 m/s se na
pěti centimetrech zastavit nedá). Že robot vjíždí pod stropem, drží zpětný průchod plus strop úseku.

⚠️ **Obálka a profil brzdí každý podle své konstanty** (`LocalPlannerConfig.MaxAcceleration` proti
`IMotionProfile.Acceleration`, obě z `Profile.MaxAcceleration`; do 6. 10. 2026 bylo pole obálky
`MaxDeceleration` z `Profile.MaxDecceleration`, zrušené — běžná jízda má jednu rampu). Kdyby profil brzdil **pomaleji**, poruší
se obálka i **bez jakéhokoli slučování** — proto na to `LocalPathPlanner` v konstruktoru upozorní
do `Trace`. Tuhle vazbu mezi dvěma konfiguracemi jinak nikdo nehlídá; `VBrake`/`VClosing` zůstávají
na `cfg.MaxAcceleration`, protože `LocalPlannerConfig` profil nezná.
do `Trace`. Tuhle vazbu mezi dvěma konfiguracemi jinak nikdo nehlídá.

**Strop uzlu se tím zároveň mění na obálku V UZLU** (dřív minimum přes obě sousední úsečky).
To je ta druhá polovina věci a bez ní by první nefungovala: kdyby uzel dál nesl minimum, sloučený
úsek by se **celý** jel rychlostí svého nejhoršího místa a rampa by se nikdy neodjela. Bezpečnostní
argument se tím vymění, ne oslabí:

| | do 8. 9. 2026 | od 8. 9. 2026 |
|---|---|---|
| strop uzlu | minimum obálky přes okno | obálka v uzlu |
| co chrání vnitřek úseku | „každý vzorek zastropuje aspoň jeden uzel" (platí konstrukcí) | „plánovač ověřil, že se rampa vejde pod obálku" (bod 1 výše) |
| předpoklad | žádný | plánovač brzdí konzervativněji než regulátor (`MaxDecceleration` 0,5 proti 1,0 v profilu) |

Obě poloviny jsou **pár**: u `smooth=passable` a u **úniku** (`EscapingBlocked`) se rampa neověřuje,
takže tam zůstává i původní minimum přes okno.

**Cena kroku v referenci** je táž funkce jako v A\* (`VCost`), ale **bez** `UnknownCostFactor`
a bez ceny otočení: obojí je složka *plánovací* ceny (preference), ne čas. `gScore` by referenci
dalo zadarmo, ale nese je — a nafouknutá reference by zkratky přes neznámo přijímala příliš
ochotně. Cena otočení se místo toho přičítá **zvlášť na obou stranách** (zkratka z prvního uzlu
mívá jiný směr než první krok A\*; kvantování do 8 směrů je až 22,5°, což při `ω = π/6` dělá
0,75 s). Do rampy samotné se otáčení neplete — to je věc geometrie rohů ve vrstvě pod tím.

⚠️ **Past, která to málem shodila: zbývající dráhu měř od STŘEDU BUŇKY, ne ze spojitého `t`.**
Obálka je funkce odstupu *buňky*, kdežto rampa je spojitá funkce dráhy; při vzorkování po půl
buňce se obě strany rozešly o **1–2 %** — a protože tam, kde obálka *je* brzdná křivka, mají
vyjít úplně stejně, stačilo to, aby se rovnoměrné zpomalování nesloučilo vůbec (14 uzlů na dráze
0,75 m). Po srovnání obou stran na tytéž diskrétní pozice vychází rampa == obálka a slučuje se
bez jakéhokoli prahu; zbyla jen numerická rezerva 1e-6. **Nezaváděj místo toho toleranci** —
jedna verze téhle změny ji měla (5 %) a byla to jen zakrytá nekonzistence.

**Naměřeno** (Release, x64), `smooth=passable` → `time`:

| scéna | uzlů | `MinClearance` | `Speed` uzlu 0 | čas plánu |
|---|---|---|---|---|
| volný kanál, jedna skvrna 2×2 buňky 0,45 m stranou | 2 → **5** | 0,450 → **0,600 m** | 0,333 → **1,000** | 0,35 → 0,21 ms |
| **grid 256, koridor 3,8 m, 8 skvrn 10×10 cm** | 5 → **19** | **0,403** → **0,492 m** | **0,050** → **0,488** | 1,84 → **1,52** ms |
| jízda **kolmo** ke zdi (0,75 m, `VClosing` klesá s každou buňkou) | 2 → **4** | — | 0,173 → **0,706** | — |

Prostřední řádek reprodukuje terén: bez léčby vyjde `MinClearance` **0,403 m** a rychlost
**0,050 m/s**, tedy **přesně mediány ze záznamu** `20260907-170728.rec` — a to jen z osmi skvrn
velikosti dlaně v jinak volném koridoru. Poslední řádek je ta rampa: robot u sebe dostane
**0,706 m/s** místo 0,173 a na strop u trávy dobrzdí, místo aby se plazil od začátku.

**Plánování se nezpomalilo, naopak** (1,84 → 1,52 ms): rampa se ověřuje na týchž vzorcích, po
kterých se stejně kontroluje průjezdnost, a z průchodu se vyskočí na první porušení.

⚠️ **Co to NEOPRAVÍ.** Cena je nad `SafeDist + EdgeMarginM` = 0,55 m **plochá**, takže ani dokonale
poctivé vyhlazování nepovede robota středem 3,8m kanálu — skončí na 0,55 m od trávy. „Jet středem"
je jiná páka (tvar obálky / `EdgeMarginM`) a míchat ji sem by znamenalo dvě rozhodnutí v jednom.
A pořadí pořád platí: **kolik z toho v terénu dělá vyhlazování a kolik rozmazání gridu chybou
kurzu, změřené není** — zisk se má měřit až nad záznamem se správným kurzem. Na HW to neběželo.

### ✅ Druhý průchod: poctivý čas rohů (`smoothcorners=`, 5. 10. 2026)

**Nález** (`lp-schody-v-uzine-regulator-brzdi`, simulace `20261005-124937.rec`, zúžení 1 m skloněné
~17° k osám gridu): graf rychlostního profilu ukazoval 0,6–0,9 m/s, robot jel **0,04–0,10 m/s**.
Graf kreslí obálku plánovače (`RegulatorWayPoint.Speed`); `PathResult` k ní přidá **strop rohu**
`ω_max·r`, kde poloměr plyne z tolerance uzlu a je oseknutý polovinou kratšího sousedního úseku.
Plán šel po **schodech 45° po jedné buňce** (5–7 cm), takže `VLimit` padal až na **0,03 m/s**.

**Proč schody zůstaly** (přehráno nad gridem ze záznamu): tvrdý odstup zkratku **nezamítal**
(průjezdná přímka 1,9 m). Zamítal ji **první průchod** ze dvou důvodů: (a) rampa smí jet jen
rychlostí vjezdového uzlu (0,72 m/s na buňkách s odstupem 0,49–0,51 m), kdežto přímka vede přes
odstup 0,461 m s obálkou 0,49 m/s; (b) čas zkratky se srovnává s jemným dělením, **jako by se
rohy jely obálkou** — schody „trvaly" 2,12 s, zkratka 2,95 s, ve skutečnosti schody 15–20 s.
⚠️ **Původní nápad „tolerance kolem bezpečných buněk" by tedy nepomohl vůbec** — tvrdý odstup
nebyl to, co zkratku drželo.

**Léčba** — druhý průchod `MergeCorners` nad výsledkem prvního (jen `smooth=time`, ne únik):
1. **Poctivý čas lomené čáry**: strop vrcholu = min(obálka buňky uzlu, roh přes
   `PathPlanner.CornerSpeed` se skutečným úhlem a délkami úseků, tolerancí jako v `BuildWayPoints`);
   zpětný brzdný průchod; **dopředné zrychlení** z rychlosti, kterou robot do vrcholu přinesl, na
   strop úseku (`PathResult` drží `WayPoints[k].Speed` podél úseku, ne strop rohu).
2. **Sloučený úsek** jede nejvyšší konstantní rychlostí, při níž se rampa (drž ji, dobrzdi na
   výjezd) vejde pod obálku — omezují jen vzorky, kde by brzdná křivka sama obálku překročila, takže
   minimum v brzdné části strop nesrazí (jinak by se vrátilo plazení od začátku, které odstranila
   změna 8. 9.). Zrychlení se do této **bezpečnostní** kontroly nepočítá, do času ano. Vjezdový uzel
   dostane ten strop do `Speed` (rozpad obálky nese nejhorší místo úseku, takže dál platí
   `Speed = max(podlaha, min(VClearance, VBrake))`); tolerance uzlu se bere z odstupu v uzlu.
3. Sloučí se, když to **nezhorší čas** na témž rozpětí; krajní uzly rozpětí vjíždějí na obou
   stranách stejně, obálkou bez rohu (jejich roh se sloučením změní), u robotu se na obou stranách
   přičte cena počátečního otočení.

⚠️ **Proč nad výsledkem prvního průchodu, ne nad buňkami A\*** — to byla první verze a test ji
chytil: A\* kreslí schody **i v širokém prostoru** (každá šikmá čára je rastr) a první průchod je
zdarma slije. Roh počítaný nad buňkami potrestal každou šikmou dráhu a vyhlazování pak přijalo
přímku kolem skvrny při 0,33 m/s (`Vyhlazovani_SkvrnaStranouOdSpojnice_NesraziRychlostUzluURobotu`).
Druhá chyba téže verze: bez dopředného zrychlení „jela" lomená čára za rohem jeho rychlostí celý
další úsek, takže prohrávala i tam, kde nemá (jízda kolmo ke zdi).

**Naměřeno:**

| | uzlů | nejnižší `VLimit` regulátoru | rychlost 1. úseku |
|---|---|---|---|
| grid ze záznamu 12:50:41.658, `smoothcorners=false` | 15 | 0,03 m/s (rohy 45–63°) | 0,23 |
| týž grid, `smoothcorners=true` | **4** | **0,38** (pak 1,20 a 0,60) | **0,38** |

Bezobslužná simulace (`ARBot.Headless`, tytéž mapy jako ve záznamu, `localframe=odom`, cíl za
zúžením, 130 s): obě varianty dojely (`Arrived`), s `true` cíl v okně **30–40 s** od startu proti
**50–60 s**, zúžením ~0,22 m/s proti 0,10–0,12 m/s; odstup na dráze nikde pod `SafeDist`
(min 0,400 / 0,403 m), ale **p50 0,427 proti 0,474 m** — přímka v úzkém pásu jede blíž okraji
(tvrdá mez se nemění, rezerva nad ní ano). Jeden běh na variantu — rozptyl mezi běhy změřený není.
⚠️ **Na HW neběželo.** `smoothcorners=false` vrací původní chování; testy
`Vyhlazovani_SikmyUzkyKoridor_*` a šikmá scéna v invariantu rampy.
---

## Plánovač cesty

**A\* na téže mřížce, 8-okolí, cena = čas jízdy.**

```
c(hrana)  = délka / v_limit(d) · (1 + w_unknown·[UNKNOWN])
c(start)  = |Δθ| / ω_max                        // čas otočení z aktuálního kurzu do prvního úseku
```

Celý požadavek *„drž se od překážek dál, ale když není místa dost, smíš blíž za cenu nižší
rychlosti — a minimální odstup se přitom nesmí porušit"* se tím převede na **jednu cenu = jízdní
čas**. Široký koridor je rychlý → levný; úzký je pomalý → drahý, ale **použitelný**, když nic
lepšího není. Tvrdý odstup je zvlášť, jako neprůchodnost — nikdy se neporuší. Žádné ruční
vyvažování „vzdálenost proti délce", žádný druhý režim.

**Proč A\* a ne hybrid-A\* / lattice / RRT:** kinematiku a dynamiku už řeší vrstva pod tím
(`PathPlanner` = geometrie rohů + brzdná obálka, `PathResult` = feedforward + lookahead).
Duplikovat ji v plánovači je zbytečné. 65 k buněk je pro A\* v C# jednotky ms.

**Cíl** přijde zvenčí (zatím kliknutím v `RobotCentricDocument`, časem z `OsmNav`) a typicky leží
mimo grid → promítne se na hranici gridu ve směru k němu. Cíl v neprůjezdném / bez cesty →
nejbližší dosažitelná buňka, respektive zastavení a hlášení; odstup se neporušuje ani nouzově.

### ✅ Cílová zóna místo bodu („poloměr mrkve", 14. 9. 2026)

**Nález.** Cílem A\* byla **jediná buňka**, takže mrkev položená do trávy nebo těsně k překážce
byla nedosažitelná **jako celek**: plán skončil na nejbližší bezpečné buňce, stav `GoalBlocked`
a `stopAtEnd` — robot tam **zastavil a čekal**, ačkoli jiná část cílové zóny dosažitelná byla.
Naměřeno `ARBot.Analyze localplan` nad `records/test/20260914-170945.rec` (jízda na Hviezdoslavově,
14 827 plánů):

| stav plánu | podíl |
|---|---|
| `Ok` | 42,9 % |
| `GoalBlocked` (mrkev v neprůjezdné buňce) | 24,2 % |
| `GoalUnsafe` (mrkev těsně u překážky) | 19,0 % |
| `Partial` | 13,9 % |

**Mrkev nedosažitelná (rozdíl > 0,30 m) v 52 % plánů**, `|požadovaný − dosažený cíl|` p50 0,366 m,
**p90 2,52 m**, max 7,74 m. Na časové ose to jde ruku v ruce s plazením: kde rozdíl skočil na
1,4–2,6 m, tam je příkazovaná rychlost 0,00–0,15 m/s a robot ujel **0,1–0,6 m za 10 s**; kde je
rozdíl 0,02 m, jede 1,0 m/s a ujede 8–9 m. K prvnímu bodu trasy tak robot jel 44 m **9,5 minuty**.

**Léčba.** Cíl je **zóna o poloměru `R`**, ne bod. Test cíle v `Search()` je
`Dist2Cells(...) ≤ R²` a A\* vrátí **první vytaženou** buňku zóny, tedy tu **nejlevnější na
dojetí podle svého vlastního kritéria (času)** — ne geometricky nejbližší. Ten rozdíl je podstatný:
geometricky nejbližší bod zóny může ležet **za** tou překážkou, kvůli které je střed nedosažitelný.
Při `R = 0` se test degeneruje přesně na původní `ci == iG && cj == jG`.

⚠️ **Past, která k tomu patří: heuristika se musí měřit k OKRAJI zóny**, tedy `max(0, d − R)`.
Kdyby se dál měřila ke *středu*, byla by `h > 0` i na cílových buňkách, pořadí vytahování z fronty
by přestalo odpovídat ceně a A\* by vracel dražší dosažitelný bod. Projevilo by se to jako *tiše
horší dráha*, ne jako chyba. Hlídá to `VraciNejlevnejsiBodZony_NeGeometrickyNejblizsi` — porovnává
cenu plánu do zóny proti nejlevnějšímu z plánů do jednotlivých bodů té zóny braných jako bod.

**Poloměr je vlastnost CÍLE, ne plánovače** (`Plan(..., goalRadiusM)`, `ILocalGoalSink.SetGoal(...)`):

- **průjezdní mrkev** — `carrotradius=` (výchozí **0 = bod**). Není to cíl, ale směr; zvětšit její
  zónu znamená pustit robota dál od trasy, což je jiná změna chování a **nemá změřenou potřebu**.
- **dojezd do cíle** — použije se **dojezdový poloměr** (`NavigatorOptions.ArrivalRadiusMeters`),
  protože dojet kamkoli do něj už znamená, že cíl byl dosažen. Platí to vždy a `carrotradius`
  to nevypíná.

⚠️ **Zóna mrkve je při dojezdu menší než zóna dojezdu, a to o dvě věci**: o `ArrivalZoneMarginM`
(výchozí 0,5 m — rezerva, aby robot nezastavoval přesně na hranici, kde o dosažení rozhoduje šum
EKF/GPS) a o **odstup mrkve od cíle** (z trojúhelníkové nerovnosti je pak každý přijatý bod zaručeně
i uvnitř zóny dojezdu). Bez toho by robot mohl zastavit uvnitř zóny mrkve, ale **vně** zóny dojezdu,
a `Arrived` by nenastalo **nikdy** — je to táž past, na kterou už narazil
[Track](track-mission.md) i [Robotour](robotour-mission.md) u nepřichycených bodů.

⚠️ **Zóna nesmí spolknout skutečnou poruchu:** když je neprůjezdná celá, zůstává `GoalBlocked`
(klasifikace se proto dělá přes **celou zónu**, ne podle středu). Jinak by mrkev ve zdi začala
vypadat jako dojezd.

⚠️ **Není to lék na špatnou mapu.** Když je mrkev nedosažitelná proto, že grid hlásí překážku, která
tam není (rozmazání chybou kurzu), zóna to **zakryje** místo opraví. V témže záznamu byl podíl
`Blocked` buněk p50 **27,7 %** (max 51,0 %) a kurz byl rozbitý, takže to není teoretická výhrada —
ukazatelem je právě to p90 = 2,52 m: kdyby šlo jen o mrkev na kraji cesty, minulo by se to
o decimetry. Stojí za to se na grid v těch okamžicích podívat (`ARBot.Analyze grid`).

⚠️ **Na HW to neběželo**; ověřeno buildem a testy (`LocalPlannerGoalZoneTests`, 10 testů,
+ 2 v `GlobalNavigatorTests`).

⚠️ Pozor, **oba dnešní běhy selhaly každý jinak**: běh z 17:06 skončil `NoRoute`, tedy globální
vrstva nenašla trasu po síti — na to zóna nesahá vůbec.

### Objíždění přednostně vpravo (`avoidside=`, `avoiddist=`, 26. 12. 2026)

Aby lidé s předstihem poznali, co robot udělá (`lp-vyhybani-citelne-pro-lidi`, rozhodnutí v
[decisions.md](decisions.md)), objíždí robot **samostatnou překážku přednostně vpravo**, včas a ve větším
odstupu. `avoidside=off` vrátí čistě nejrychlejší dráhu; bez překážky v cestě je plán v obou režimech týž.

- **Co je překážka** (`ObstacleAvoidance`): souvislá skvrna **hloubkového** kanálu do 1,5 m, která leží blíž
  než 0,55 m od přímky robot–mrkev, a to třikrát po sobě. Zeď, plot ani tráva se nepočítají. Skvrny, mezi
  kterými robot neprojede (skupina lidí do 3 m), jsou jedna překážka.
- **Kdy se zasáhne** (`LocalPathPlanner.ChooseSide`): nejdřív se najde nejrychlejší dráha jako dřív. Vede-li
  od překážky aspoň `avoiddist=` (1 m od **středu** robotu), nechá se být. Přímka k mrkvi v zatáčce často míjí
  věci, kterým se cesta vyhne sama.
- **Volba strany:** hledá se znovu s **uzavřenou levou stranou**. Projde-li se vpravo a nezdrží to o víc než 5 s,
  jede se vpravo. Jinak vlevo. Nevede-li cesta nikudy, platí původní plán, tedy zastavení. Vede-li vpravo
  i nejrychlejší dráha, strana se kvůli odstupu nikdy nemění.
- **Držení:** další plány zkouší nejdřív stranu, kterou robot jede (tolerance 10 s). Drží se jen strana, dráha se
  počítá pokaždé celá znovu, takže zavřená strana se opustí. Paměť maže skok pózy, smazání gridu a projetí.
- **Odstup a včasnost** jsou **cena**, ne zákaz: přirážka klesá od překážky k nule v `avoiddist=` a překážka se
  pro ni protáhne až o 2,5 m k robotu, takže se robot přesune stranou na začátku. V úzkém místě projede blíž,
  nejmíň na `safedist=`. Přirážku i uzavřenou stranu hlídá i vyhlazování, jinak by je zahodilo (táž past jako 8. 9.).
- **Zpráva:** `LocalPlanMsg` verze 6 nese stranu, vzdálenost a polohu překážky (podklad pro blinkry, viz níže).

**Přehrání nad Robotourem** (Kolo 2, 3a, 3b, 4; 114 překážek; stejná mapa a póza, starý a nový plán vedle sebe,
takže robot novou dráhu nejel): odstup plánu p50 0,50 → 0,71 m, boční posun 1,5 m před překážkou 0,65 → 1,20 m,
delší dráha p50 0,03 m a p90 0,54 m, žádný plán nezmizel. **Strana se změnila málo** (vpravo 67 → 69 ze 114):
kde nový plán zůstává vlevo, vpravo většinou cesta nevede; práh 2 / 5 / 10 s ji změnil jen u 3–5 překážek.

**První jízda na robotu 31. 12. 2026** (`20261231-132556.rec`, Modřany, 72 min, 7 km, jednorázový skript nad
`LocalPlanMsg`): objíždělo se v 1 451 z 82 019 plánů (1,8 %), po spojení plánů do 2 s (a bez těch kratších než 5 plánů) **40 objíždění, 24 vpravo
a 16 vlevo**. Začala p50 **3,5 m** před bližším okrajem překážky (p10 2,4, p90 4,2; na Robotouru se starým plánem
1,2 m, tam ale měřeno z uhnutí robotu, ne z plánu). U 5 ze 40 se vystřídaly obě strany; jestli šlo o změnu
u téže překážky, nebo o dvě překážky po sobě, rozlišené není. Nejmenší odstup plánu p50 0,58 m (p10 0,43).
Robot za jízdu neuvázl. ⚠️ Překážky nejsou ze záznamu určené (člověk, kolo, sloupek), skutečný odstup, ve kterém
je robot míjel, změřený není a A/B proti `avoidside=off` taky ne.

**Výpočet na Pi:** na velkých jádrech p50 **20,1 ms** při objíždění proti **12,2 ms** v sousedních plánech
(p99 67 proti 45 ms), tedy ~1,6×; přehrání na PC dalo 1,2–1,8×, protože se hledá dvakrát až třikrát. Do taktu
100 ms se vešlo vždy (max 97 ms na všech jádrech).

⚠️ Prahy jsou odhad. Virtuální kamera překážku postavit neumí, takže uzavřenou smyčku (i jdoucího člověka) kryjí jen `ObstacleAvoidanceTests`.
Pohyb překážky plánovač nezná.

### Blinkry dopředu (`blinkers=`, od 26. 12. 2026)

`TurnSignal` (`ARBot.Runtime/Robot`) rozhoduje, na kterou stranu LED pásek bliká, podle toho, co robot
**chce udělat**, ne podle právě přikázané rotace. Vstupy bere ze streamu (`RobotStateMsg`, `LocalPlanMsg`,
`GraphNavigationMsg`), takže jde přehrát nad záznamem. Pořadí důvodů:

1. **Překážka:** strana z plánu (`AvoidSide`), když dráha uhne aspoň o 0,3 m; svítí, dokud robot není vedle
   překážky. Návrat za ní se nehlásí. Když robot už míří vedle, nebliká.
2. **Odbočka na trase:** zlom ≥ 35° měřený 3 m před ním a 3 m za ním. Začne 4 s jízdy + 3 m předem (robot
   míří na mrkev, takže roh řeže), svítí, dokud se robot nesrovná do nového směru. Táhlý oblouk cesty,
   přeskok na souběžnou cestu a trasa začínající vedlejší cestou, po které robot nejede, odbočka nejsou.
3. **Směr dráhy:** lokální dráha do 2 s míří o víc než 20° stranou aspoň 0,5 s (FreeRun, oblouky).

Rozsvícení trvá aspoň 1,5 s (celý průběh animace), prohodit stranu smí až požadavek trvající 0,5 s, při
nouzovém a drženém zastavení se nebliká. `blinkers=command` vrací pravidlo z ARBot2.

**Změřeno přehráním 26. 12. 2026** (jednorázový skript; „zbytečné“ = robot se do 2 s po zhasnutí neotočil o 15°):

| | rozsvícení | zbytečných | předstih p50 |
|---|---|---|---|
| povel 0,2 rad/s (dosud), Modřany | 15 /min | 75 % | 0,5 s |
| směr dráhy, Modřany (4 jízdy, 55 min) | 1,8 /min | 30 % | 0,8 s |
| odbočka na trase, Robotour (Kolo 3b, 4) | 14 celkem | 1 ze 14 | 7,7 s / 5,7 s |
| překážka, Robotour (nový plán) | 1,7 /min | nejde určit | 2,5–4,1 s před dojetím |

- V Modřanech se z trasy nehlásí nic: 90° zatáčky jsou tam oblouky o délce ~45 m.
- Z 48 překážek dojetých do 1 m se u 27 neblikalo; většinu z nich plán začal objíždět až pod 1 m, nebo dráha
  už mířila vedle. Robot v záznamech jel podle starého plánu, takže nový může být čitelnější i horší.
- Zatáček ≥ 30° za 4 s zachytí 66 % (Modřany) a ~74 % (Robotour); ostatní jsou otáčení na místě a hledání
  cesty, kde směr nedrží déle než 0,5 s.

⚠️ 31. 12. 2026 s tím robot jel (`blinkers=ahead`, 72 min), ale co LED ukazovaly, záznam nenese: strany a předstih
na robotu ověřené nejsou. Virtuální HW LED pásek nemá, takže napojení ověřují jen testy.

### Postprocessing → `RegulatorWayPoint[]`

1. Řetěz buněk → **string-pulling**: slučuj do úsečky, dokud podél ní platí `d ≥ SafeDist`,
   **dokud se pod obálku vejde předpovězená rampa a dokud sloučení nezhorší jízdní čas**
   (od 8. 9. 2026, `smooth=`; viz [léčbu výš](#-léčba-8-9-2026-vyhlazování-posuzuje-čas-a-ověřuje-rampu-smooth)).
   Samotné `d ≥ SafeDist` optimalizuje **délku**, kdežto A\* optimalizoval **čas** — a ten rozdíl
   zahazoval objížďku, kterou cena koupila.
2. Pro každý waypoint:
   - `Speed` = obálka **v tom uzlu** (do 8. 9. 2026 minimum přes obě sousední úsečky — viz léčbu
     výš; `smooth=passable` a únik si původní minimum drží),
   - `MaxPositionError` = `clamp(d_min − SafeDist, ε_min, ε_max)` — **tolerance ε předaná
     plánovači je přesně volná rezerva**, takže zaoblení rohu obloukem (které z ε ukusuje)
     nikdy nezasáhne do bezpečnostního odstupu. `IPathPlanner` už dnes ε konzumuje; teď mu ho
     konečně někdo spočítá z reality.
3. **Poslední waypoint na horizontu ≠ zastavení.** Lokální plán má horizont ~5 m; kdyby končil
   `Speed = 0`, robot by se plazil. Koncová rychlost = `v_brake` na hranici potvrzeného.
   Skutečná nula je jen na skutečném cíli.

### Přeplánování a stabilita

**Každý cyklus plný přepočet z aktuálního gridu. Nic, co neprošlo validací proti aktuálnímu
gridu, se neodešle.** Držet plán spočtený nad starší mapou znamená jet proti důkazům, které už
robot má — to je nepřijatelné bez ohledu na to, co by to řešilo. Jediné, co smí jet „staré", je
watchdog `Profile.PathControlTimeOut` — a ten jen brzdí.

Riziko oscilace (plán skáče mezi objetím zleva a zprava, protože obě homotopické třídy mají
skoro stejnou cenu a jedna překlopená buňka posune argmin) se **neřeší lepivostí v čase**, ale
**poctivější cenou**: započtením času otočení `|Δθ|/ω_max` z aktuálního kurzu. Cesta vyžadující
otočku o 90° na místě opravdu trvá déle — to není trik, to je fyzika, kterou cena dosud
ignorovala. Strana se překlopí, jen když je druhá varianta lepší víc, než stojí to otočení.

K tomu **deterministické tie-breaking** v A\* (stejný vstup → stejný výstup) a v selftestu měřit
počet překlopení plánu. Nic dalšího se nepřidává, dokud se neprokáže, že je to potřeba.

---

## Serializace a vizualizace

- **`OccupancyGridMsg`** (~128 KB, default 2 Hz — `LocalNavigator.gridMessagePeriod`) — oba kanály
  jako `sbyte` pole + origin + rozlišení + prahy. Kanály se posílají v **lokálním** pořadí
  (`i + j*Size`), takže příjemce neřeší kruhový buffer. Proti ~1,8 GB/min obrazů zanedbatelné.
- **`LocalPlanMsg`** — cíl (požadovaný i skutečně dosažený), `RegulatorWayPoint[]`, stav plánování
  (i důvod selhání), min. odstup a doba výpočtu. **Od verze 2 (7. 9. 2026) navíc rozpad rychlostní
  obálky u každého waypointu** — `EnvClearanceM`, `EnvClosing`, `EnvFreeAheadM`, `EnvVClearance`,
  `EnvVBrake` (pět `float` na uzel, ~1,5 MB za 8 minut záznamu). Waypoint nese *výslednou* `Speed`;
  tohle je její **rozpad**, tedy proč je zrovna taková. **Po uzlech, ne jako minimum přes plán:**
  „leze už od sebe" a „za dva metry se cesta zužuje" jsou pro léčbu úplně jiné situace a jedno
  číslo je splácne — a právě tenhle rozdíl rozhodl nález z 7. 9. (níž). Minima přes mezilehlé uzly
  (`MinVClear`, `MinVBrake`, `MinFreeAheadM`, `MinWayPointSpeed`, `SpeedLimitedBy`) jsou dnes
  **dopočítané vlastnosti**, ne uložená data — jeden zdroj pravdy. Do verze 1 rozpad zůstával
  jen v `LocalPlanResult`, tedy v paměti běžící aplikace, a ze záznamu se dal pouze rekonstruovat.
- Obojí se **zaznamenává**, takže ve View jde zpětně vidět, co robot věděl a kudy chtěl jet.
  Navigace ve View **neběží** (jen se přehrává).
- Vrstvy jsou ve **[world pohledu](world-view.md)** ([`WorldViewDocument`](../Src/ARBot/ViewModels/WorldViewDocument.cs)),
  ne v robot-centrickém: occupancy grid je **world-kotvený a akumulovaný**, takže v pohledu spojeném
  s robotem (včetně orientace) by se s každou zatáčkou **otáčel**, což je pro mapu matoucí. Ve world
  pohledu leží pevně a robot se po ní pohybuje — a navíc sedí na podklad (OSM / MBTiles).
  Robot-centrický pohled zůstává tomu, co je robot-centrické z podstaty: polárním gridům z kamer.
- **Occupancy se kreslí jako rastr, ne po buňkách.** 65 536 buněk nelze dělat jako featury; grid je
  osově srovnaný s ENU, takže se zakóduje do PNG a vloží jako `MRaster` v obdélníku (Web Mercator je
  konformní, na 12,8 m je zkreslení neznatelné). Přepočítává se jen při nové zprávě.
- Přepínače vrstev **Lokální mapa** / **Lokální plán** v panelu world pohledu.
- Cíl se zadává **Ctrl + klikem** do mapy (Ctrl proto, aby se to nepletlo s pan/zoom). Převod
  Web Mercator → lokální ENU jde přes tentýž `GeoReference` jako ostatní lokální vrstvy, takže bez
  GPS fixu a pózy cíl zadat nelze.

## Testy

Vrstva je čistě algoritmická (bez HW), takže jde otestovat celá:

- syntetický polární grid → occupancy → očekávaný koridor;
- průjezd branou 0,9 m — musí projít, se sníženou rychlostí;
- brána 0,6 m — musí odmítnout, `SafeDist` neporušen;
- každý waypoint: `MaxPositionError ≤` skutečná volná rezerva;
- `UNKNOWN` před robotem → rychlost klesá k nule na hranici potvrzeného, robot do něj nevjede;
- stabilita: počet překlopení plánu na syntetické scéně se symetrickou překážkou;
- A/B nad reálným `.rec`, až bude záznam z namontovaných kamer;
- **rozpad obálky je po uzlech** a `Speed` uzlu se rovná `max(podlaha, min(VClearance, VBrake))`
  (`LocalPathPlannerTest.RozpadObalky_JePoUzlech_A_ZnaOdstupKazdehoUzlu`), a přežije záznam
  (`OccupancyMessagesTest.LocalPlanMsg_RozpadObalky_JePoUzlech_RoundTrip`).
- **vyhlazování je cenově poctivé** (8. 9. 2026): skvrna 2×2 buňky stranou od spojnice nesmí
  srazit rychlost u robota, objížďka, kterou cena A\* koupila, musí ve výsledku zůstat, pomalé
  místo na konci dráhy nesmí zdržet její začátek (`TestCase` proti `smooth=passable`), jízda kolmo
  k překážce se složí do rampy o pár uzlech, a hlavně **předpovězená rampa nikde nepřekročí
  obálku** (`Vyhlazovani_PredpovezenaRampa_NikdeNeprekrociObalku` — počítá odstup i přibližování
  nezávisle z pole vzdáleností; bez kontroly rampy v plánovači padá).

## Parametry

| parametr | hodnota | kde |
|---|---|---|
| `Resolution` | 0,05 m | `OccupancyGridConfig` |
| `N` | 256 (12,8 m) | `OccupancyGridConfig` |
| `l_occ` / `l_free` / clamp | +0,85 / −0,40 / ±5 | `OccupancyGridConfig` |
| `Scale` (krok fixed-pointu) | 0,05 | `OccupancyGridConfig` |
| prahy `BlockedThreshold` / `FreeThreshold` | +1,0 / −1,0 | `OccupancyGridConfig` |
| `RoadFullRangeM` / `RoadMaxRangeM` | 3,0 / 8,0 m | `OccupancyIntegratorConfig` |
| `WedgeFillDeg` / `wedgefill=` | 6,0° (0 = vypnuto) | `OccupancyIntegratorConfig` (klín mezi zornými poli barvy, 12. 9. 2026) |
| `WedgeFillRangeM` / `WedgeFillMaxGapM` / `WedgeFillConfidence` | 6,0 m / 0,6 m / 0,5 | `OccupancyIntegratorConfig` |
| `UnknownCostFactor` | 3,0 | `LocalPlannerConfig` |
| `Envelope` / `envelope=` | `Directional` | `LocalPlannerConfig` (model stropu z odstupu; `radial` = původní, 3. 9. 2026) |
| `EdgeMarginM` | 0,15 m | `LocalPlannerConfig` (šířka podélné rampy nad `SafeDist`, směrový model) |
| `FootprintRadiusM` | 0,3 m | `LocalPlannerConfig` (půdorys = sjízdné pro `s_free`, 3. 9. 2026) |
| hystereze úniku | půl buňky (`Resolution/2`) | `LocalPathPlanner.Plan` (odvozené, ne parametr; `EscapeRadius` zrušen 3. 9. 2026) |
| `HorizonM` | 6,0 m | `LocalPlannerConfig` |
| `GoalRadiusM` | 0 (cíl je bod) | `LocalPlannerConfig` — **výchozí** poloměr cílové zóny; per-cíl ho přebíjí `Plan(..., goalRadiusM)` (14. 9. 2026) |
| `CarrotRadiusM` / `carrotradius=` | 0 (bod) | `GlobalNavigatorConfig` — zóna **průjezdní** mrkve |
| `ArrivalZoneMarginM` | 0,5 m | `GlobalNavigatorConfig` — o kolik je zóna mrkve při dojezdu menší než zóna dojezdu |
| `MinCostSpeed` | 0,05 m/s | `LocalPlannerConfig` |
| `SafeDist` | 0,40 m | `Profile` (existuje) |
| `PrefDist` | 0,80 m | `Profile` (jen radiální režim) |
| `MaxAcceleration` (brzdná obálka; do 6. 10. 2026 `MaxDecceleration`) | 0,40 m/s² | `Profile` (existuje) |
| `MaxAllowedRotationSpeed` | π/6 rad/s | `Profile` (existuje) |
| `HistoryWindow` | 1 s | `FusionConfig` (existuje) |

## Plán realizace (fáze)

1. ✅ **`OccupancyGrid` + config** — kruhový buffer, log-odds, posun, stavy buněk; 18 testů.
2. ✅ **Rozšíření `CameraFrame`** — `Projection`, **FormatVersion 3 → 4** (čtecí větve v1–v3
   zachovány); roundtrip testy. *`AzimuthEdges` zamítnuty — viz výše.*
3. ✅ **`AsyncFusionEngine.GetStateAt` → `null` mimo okno** + `ControlLoop` na null zastaví; 5 testů.
4. ✅ **`OccupancyIntegrator`** — gather zápis obou kanálů; 15 testů nad syntetickou kamerou.
5. ✅ **`ClearanceField`** (EDT) + rychlostní stropy; 11 testů (vč. srovnání s hrubou silou).
6. ✅ **`LocalPathPlanner`** — A\*, string-pulling, waypointy; 20 testů (koridory, brány, neznámo,
   determinismus, cena otočení).
7. ✅ **`LocalNavigator`** — vlastní vlákno, napojení v `WireRun`, `ControlLoop.Regulator`, cíl z UI,
   kontrola rozjeté dráhy proti aktuální mapě; 10 testů.
8. ✅ **Zprávy + vizualizace** (`OccupancyGridMsg`, `LocalPlanMsg`, vrstvy ve world pohledu,
   Ctrl+klik = cíl) a záznam; 6 testů round-tripu.
9. ⬜ **Ověření na HW** — celý řetěz (integrace + EDT + A\*) na OrangePI. **Zatím jen odsimulované**;
   self-test potvrdil jen to, že runtime s novým uzlem čistě nastartuje a skončí (bez kamer).

## Hrboly a klopení — co o nich říkají záznamy z Robotouru (22. 9. 2026)

Měřeno `ARBot.Analyze bumps` nad `records/Robotour2026/` (Kolo3b **799 m**, Kolo4 287 m,
Kolo3-návrat 125 m, Kolo3a 103 m, Kolo2 18 m; rychlost p50 0,93 m/s). Cílem bylo **rozhodnout před
psaním kódu**, jestli platí předpoklad, na kterém stojí oba záměry — `lp-drsnost-povrchu-rychlostni-strop`
i `lp-reflex-klopeni-zadni-kolo`: že *ráz přední nápravy ohlašuje klopení, které o rozvor později
způsobí zadní pasivní kolo*.

### ⚠️ Přes CELÝ záznam dvojice špiček není — ale průměr přes 799 m je špatná otázka

Nejdřív se měřilo přes celý záznam a vyšlo to záporně (tabulka níž). Autor pak upřesnil, **kdy**
se na trati zakoplo o kořeny pod asfaltem (Kolo3b, **14:12:20–14:13:00**), a v tom okně vypadají
data jinak. Obojí platí a neodporuje si: v těch 40 s je **22 m** jízdy z 799, tedy **2,8 %** —
několik skutečných zakopnutí se v celozáznamovém průměru utopí. Proto má měřidlo `--from=`/`--to=`
a `--detail=`; **napřed se ptej tam, kde člověk něco viděl.**

### Přes celý záznam: tři nezávislé testy, všechny záporné

| test | co by ukázal rozvor | co vyšlo (Kolo3b, 677 m jízdy) |
|---|---|---|
| autokorelace energie klopení **v dráze** | vrchol na rozvoru | jednotvárný pokles 0,29 → 0,03, **žádný vrchol**; na obvodu kola (0,508 m) `r` = 0,059, stejně jako u sousedů |
| **ozvěna po silném rázu** (průměr přes 521 nejsilnějších) | hrbolek na jednom místě | hladký pokles 14,8× → ~2×, mezi 0,15 a 2 m **nic** |
| párování špiček | vrchol v histogramu odstupů | 91,3 % spárovaných, ale **náhodou by jich vyšlo 93,7 %** — tedy *pod* náhodou; histogram od nejmenšího koše jen klesá |

Kolo4 to reprodukuje (90,9 % proti náhodným 89,8 %). Přes celý záznam přijde práh překračující ráz
jednou za **0,51 m**, tedy to na téhle úrovni není řada oddělených nárazů, ale souvislá vibrace.
Že jde o skutečný terén a ne o šum senzoru, je ověřené: `|gyroY|` je v jízdě **270×** větší než ve
stání.

### ⚠️ Ozvěna na rozvoru: ANI POTVRZENÁ, ANI VYLOUČENÁ — a jeden mezizávěr byl odvolán

Autor 22. 9. 2026 doplnil geometrii, kterou záznam nenese: zadní kolo je **volně otočná ostruha**
**mezi** hnanými koly, rozvor při přímé jízdě **~0,35 m**, ale při manévrování se mění. Ostruha
tedy nejede ve stopě předních kol — **jenže většina problémových defektů je příčná nebo tak velká,
že zasáhne všechna kola**. Tím vzniká ostrá předpověď: ozvěna se má objevit **na 0,35 m**, a to jen
u **příčných** defektů (malá odezva do strany) a při **přímé** jízdě. Měřidlo tuhle podmínku umí
(`--rozvor=`, `--straight=`, dělení podle odezvy do strany).

⚠️ **Odvolání.** Mezitímco stálo, že „v úseku s kořeny druhý vrchol JE, na 0,25–0,30 m". **Neobstálo
to.** Vrchol vyšel z **jednoho** okna (14:12:20–14:13:00) na **jedné** ose dráhy; jakmile se změnilo
okno nebo osa, zmizel:

| úsek | vrchol (odometrie) | hodnota **na 0,35 m** / pozadí | totéž pro *příčný defekt + rovně* |
|---|---|---|---|
| 14:11:10–14:12:00 (n = 11) | 1,15 m | 1,60 / 1,52 | 1,18 / 1,50 |
| 14:12:20–14:13:00 (n = 17) | 0,28 m | 2,74 / 0,78 | 0,80 / 0,92 |
| 14:15:30–14:16:20 (n = 10) | 1,70 m | 2,48 / 1,80 | 0,54 / 1,72 |
| 14:11:10–14:13:00 (n = 47) | 0,60 m | 1,76 / 1,81 | 1,42 / 1,86 |

Rozhodující je **poslední sloupec**: právě tam, kde má být ozvěna nejsilnější, není v **žádném**
z úseků nad pozadím. A vrchol putuje mezi 0,28 a 1,70 m, což je chování šumu, ne geometrie.

⚠️ **Proč to data nerozhodnou — a je to vlastnost úlohy, ne nedbalost měření:**
- **Čistých událostí je málo.** Po podmínce „příčný + rovně" zbývá v jednom úseku **6–12** událostí.
- **Osa dráhy je právě v okamžiku události nespolehlivá.** Odometrie se integruje z týchž kol, která
  přes hrbol šplhají a prokluzují; náhradní osa „rychlost *před* událostí × čas" zase nepočítá se
  skutečným zpomalením. Obě dávají systematicky jinou odpověď (0,28 proti 0,23 m) a **žádná z nich
  není pravda**. Proto se tisknou obě.
- **Rozvor sám není konstanta** — ostruha se vytáčí, takže se podélný odstup mezi událostmi mění
  a případná ozvěna se rozmaže přes interval, ne do jednoho koše.
- **Ostruha je lehce zatížená** (váha je na hnaných kolech), takže její ráz může být prostě mnohem
  slabší než ráz přední nápravy.

✅ **Co by to rozhodlo:** jeden **záměrný pokus** místo dolování ze závodních dat — přejet
**jednu známou příčnou překážku** (lať, práh) několikrát rovně a při dvou zřetelně různých
rychlostech (např. 0,4 a 1,1 m/s). Události jsou pak opakované, se známou geometrií a s poměrem
rychlostí 2,75, takže se ozvěna (pevná vzdálenost) od kmitu karoserie (pevný čas) oddělí
jednoznačně — dnešní poměr 1,38 rozlišil předpovědi jen o 0,09 m. Je to práce na deset minut
u robota a nahradí libovolné množství dalšího měření nad Robotourem.

### ⚠️ Klopení ale malé NENÍ — a první verze tohohle dokumentu to tvrdila špatně

Zde stálo, že největší výchylky úhlu (18,06°, 10,72°, 9,69°) jsou artefakty, protože je gyro
nepotvrzuje (0,82°, 0,00°, 1,76°). **Bylo to obráceně: vadná byla kontrolní veličina.**
`GyroNoseDown` sčítala rychlost klopení přes celé okno, jenže zakopnutí je **kmitavé** — fáze nosem
nahoru a nosem dolů se v součtu vyrušily. Po opravě (integrál se při změně smyslu nuluje, tedy měří
největší *souvislou* rotaci dopředu) gyro tytéž události potvrzuje: **14,09°**, 2,92°, **14,35°**,
a celozáznamové maximum je **19,32°**.

Skutečné hodnoty nad Kolem 3b: klopení dopředu p50 **1,4°**, p90 3,0°, **max 18,06°**; rozkmit
vrchol-vrchol p90 5,1° a **max 19,78°**. Zakopnutí 14:12:52 je typické: robot se předními koly
vyhoupne na **+9,7°** (nos nahoru), za 0,75 s se sklopí na **−9,9°** a pak se vrátí rychlostí
−95 °/s; rychlost kol přitom kolísá 0,30–0,86 m/s, jak kolo šplhá a padá. To je **skutečné
zakopnutí, ne šum** — a odpovídá tomu, co autor na trati viděl.

Proto se klopení měří oběma cestami: VN100 sráží rychlost klopení na **0,69×** (směrnice
0,689 / 0,692 / 0,693 ve třech záznamech), tedy filtrovaný úhel krátký ráz spíš podhodnocuje.

### ✅ Co v datech JE: drsnost je vlastnost ÚSEKU, ne bodu

Nad Kolem 3b je nejhorší pětimetrové okno **2,5× drsnější než medián** a podobnost drsnosti dvou
míst klesá s jejich vzdáleností pomalu: `r` = **0,80** na 5 m, 0,65 na 10 m, 0,54 na 15 m, 0,44 na
20 m, 0,33 na 25 m, 0,19 na 30 m — dekorelační délka řádu **20 m**.

To **přeformulovává go/no-go** zapsané u `lp-drsnost-povrchu-rychlostni-strop` („korelace
drsnost → náklon jen do ~1 m znamená, že robot nestihne brzdit"). Ta otázka předpokládá, že se musí
předpovědět *tenhle* kořen z kamery na 1,5 m, kde šum hloubky (4,6 cm ve 3 m) sotva stačí. Když ale
drsnost drží přes desítky metrů, stačí poznat, že **tenhle úsek je hrbolatý**, a strop postavit
z toho, po čem robot **už projel** — z IMU, bez kamery, a problém s dosahem hloubky zmizí.

⚠️ **Než se z toho udělá kanál mapy, musí se drsnost normalizovat na jednotku dráhy.** Dnešní
měřidlo (RMS rychlosti klopení v okně) koreluje s rychlostí okna `r` = 0,134 nad Kolem 3b (kde se
jelo skoro konstantně), ale **0,822 nad Kolem 4** (kde se rychlost měnila 0,29–1,02 m/s). Bez
normalizace by mapa drsnosti byla zčásti mapou rychlosti a strop by se honil za vlastním ocasem:
zpomal → vypadá hladce → zrychli. Táž kruhovost jako u `camerapose=fusion`.

### ⚠️ Byla nerovnost vidět v hloubkové kameře? Na 1–3 m NE

Tahle otázka se v projektu dvakrát odbyla jako nezodpověditelná ze záznamu („polární grid svou
drsnost `StdZ` do záznamu neposílá, chtělo by to replay snímků"). **Byl to omyl:** grid se ukládá
**uvnitř `CameraFrame`** (`CameraFrame.Grid`, FormatVersion 2, od 1. 8. 2026) i s `StdZ`, `MeanZ`,
`MaxZ` a třídou buňky. Nemuselo se přehrávat nic, stačilo se podívat.

**Jak se to páruje.** Hrbol je v okamžiku, kdy na něj najede přední náprava, **pod počátkem
tělesového rámce**. O Δs metrů dřív tedy ležel Δs **před** robotem, takže se v gridu z dřívějšího
snímku hledá pás kolem `x = Δs`. ⚠️ Pózu to nepoužívá **schválně** — v Kole 3b skákala korekcemi
až o 4 m, kdežto ujetá dráha za pár sekund je spolehlivá. V pásu se bere **nejhorší** buňka
(|y| ≤ 0,30 m, tedy stopa kol na ±0,205 m), protože kolo najede na to nejvyšší, co mu leží v cestě,
ne na průměr; výška se měří proti **mediánu téhož prstence v témže snímku** (absolutní `MeanZ` by
měřilo hlavně sklon terénu a montáž kamery).

Nad oknem 14:12:20–14:13:00 (1 025 snímků s gridem, 17 událostí, 2 160 nahlédnutí) proti
**kontrolní skupině** obyčejných míst (5 677 nahlédnutí):

| jak daleko to ještě bylo | `StdZ` p90 hrbol / kontrola | nejvyšší bod p90 hrbol / kontrola |
|---|---|---|
| 0,5–1,0 m | 0,44 / 0,46 cm (**0,95×**) | 4,53 / 4,05 cm (1,12×) |
| 1,0–1,5 m | 0,48 / 0,49 cm (**0,98×**) | 5,68 / 4,64 cm (1,22×) |
| 1,5–2,0 m | 0,62 / 0,67 cm (**0,91×**) | 8,98 / 7,47 cm (1,20×) |
| 2,0–2,5 m | 1,36 / 0,81 cm (1,68×) | 7,95 / 8,56 cm (0,93×) |
| 2,5–3,0 m | 0,93 / 0,91 cm (**1,02×**) | 9,04 / 8,24 cm (1,10×) |

**Na vzdálenostech, kde by se dalo zpomalit, se místo hrbolu od obyčejné vozovky nepozná.** Poměry
kolísají kolem 1,0 bez trendu a ukazatele si navzájem odporují (na 2,0–2,5 m je `StdZ` 1,68×, ale
nejvyšší bod 0,93×). Totéž pro podíl buněk označených `Obstacle`: 2,6 / 2,5 / 9,0 / 8,4 / 5,2 %
proti kontrole 8,6 / 4,4 / 4,9 / 1,2 / 1,1 % — v nejbližším koši je kontrola **vyšší**.
⚠️ Koš 3,5–4,0 m (`StdZ` 10,6×, nejvyšší bod 91 cm) se **nesmí číst jako „daleko je to vidět"** —
v pásu jsou na té vzdálenosti skutečné překážky (zeleň, zeď, lidé), tedy něco úplně jiného než
kořen.

⚠️ **Je v tom ale rozpor, který tohle měření nevysvětlí.** Z náklonu plyne, že přední kola stoupla
o **~6 cm** (9,7° při rozvoru 0,35 m), a to během ~0,13 m dráhy — takový útvar by v hloubce vidět
být **měl**. Buď je prostorové párování hrubší, než se zdá (chyba dráhy, boční posun, velikost
buňky ~7 × 9 cm ve 2 m), nebo `StdZ` takový útvar nezachytí, protože leží celý uvnitř jedné buňky
a proložení roviny ho pohltí. Rozhodnout to jde **jen pokusem se známou překážkou** — tam se ví,
kde překážka je, a pairing přestane být zdrojem pochybností.

### ⚠️ Dvě vady měřidla, obě nalezené až daty (a obě by tiše lhaly)

1. **Vyrušení kmitu v kontrolní veličině** — popsáno výš; vedlo k závěru „velké náklony jsou
   artefakty", tedy k **opačnému** tvrzení, než jaké data nesou. Poučení: když se dvě měřidla téže
   věci rozejdou o řád, podezřelé je to **kontrolní**, ne měřené — zvlášť když je měřené jednodušší.
2. **Konvence určená z okna místo z celého záznamu** — na 40s okně je klidových vzorků pár set,
   osy se v bloku 1 nerozliší a výběr padne na `ypr.Roll` a gyro X místo `ypr.Pitch` a gyro Y.
   Varování se vytisklo, ale zbytek reportu už počítal ze špatné osy. Montáž senzoru se během
   jízdy nemění, takže se konvence určuje **vždy z celého záznamu** a teprve pak se ořezává okno.

### Vedlejší nález: konvence klopení jsou v pořádku, ale ověřit se musely

`YawPitchRoll(q, Euler.zxy)` ukládá do pole `Pitch` úhel **prostřední** rotace, tedy kolem osy X —
a při tělesovém rámci FLU je rotace kolem X náklon do strany. Podle algebry by tedy jména polí
neodpovídala fyzice. **Rozhodla data, ne úvaha:** proti náklonu z gravitace vychází
`ypr.Pitch` ↔ klopení dopředu `r` = **0,971** (do strany −0,434) a `ypr.Roll` ↔ náklon do strany
`r` = **0,987** (dopředu −0,476). Jména tedy sedí, klopení je `ypr.Pitch` a jeho rychlost `gyroY`
(`r` = −0,92 proti ose X 0,04). Blok 1 měřidla tenhle test dělá při každém běhu.
⚠️ **Samotné „robot stojí" na tenhle test nestačí:** v depu s robotem hýbe obsluha a akcelerometr
to vidí — bez sekundového vyhlazení vyšel náklon z gravitace `sd` 5,6° proti 1,3° z atitudy
a korelace spadla na 0,12.

## Otevřené úkoly (→ registr)

Stav a data vede [registr úkolů](ukoly.md); tady je jen seznam, co se téhle oblasti týká.

- **[Okluzní pravidlo zahazuje většinu barevných vzorků](ukoly.md#vid-inshadow-zahazuje-vzorky)** —
  není `InShadow` příliš přísné? V měření nad virtuálním HW zahodilo **~5 200 z ~12 000** kandidátů
  na barevný vzorek — tedy většinu. Důsledek: semantický kanál dostane řádově míň dat než
  geometrický (`road ≈ 3 800` vs. `occ ≈ 8 600` zápisů na snímek) a plocha mimo cestu se potvrzuje
  pomalu. Záměr pravidla je správný (za první překážkou v daném azimutu patří barva té překážce, ne
  zemi za ní), ale stíní se **celý zbytek paprsku**, včetně míst, kam kamera zjevně vidí.
  K rozmyšlení: stínit jen do určité vzdálenosti za překážkou, nebo podle její výšky, případně
  vzorek jen zeslabit (nižší confidence) místo úplného zahození. Měřicí nástroj je
  `VirtualHwOccupancyTest.Diagnostika_PricnyProfilSemantiky` (pole `ColorShadowed`
  v `OccupancyIntegrator.IntegrateStats`).
- (bez tématu v registru) **Dvě EDT místo jedné** (zvlášť překážky, zvlášť okraj cesty), kdyby bylo potřeba v nouzi
  vyjet z cesty. Zatím schválně jedna společná maska — rozdělí se, až se ukáže, že to chybí.
- (bez tématu v registru) **`MaxZ` per buňka** (2,5D) pro převisy a podjezdy.
- **[Obtížně sjízdný povrch (hrbol, prasklina) jako rychlostní strop v lokální mapě](ukoly.md#lp-drsnost-povrchu-rychlostni-strop)** —
  třetí kanál gridu s drsností (polární grid ji měří, kartézský zahazuje) a strop `VSurface` v obálce,
  **plochý** od `hrbol − brzdná dráha` po `hrbol + rozvor` (klopí zadní pasivní kolo, ne přední náprava;
  brzdění na hrbolu klopení zhoršuje); nejdřív měření ze záznamů, aby třetí strop nebrzdil všude jako
  `VAlong` 7. 9. Doplňuje ho reflex z IMU nezávislý na mapě (`lp-reflex-klopeni-zadni-kolo`).
- (bez tématu v registru) **Kapslový footprint** místo opsané kružnice, pokud bude opsaná kružnice moc konzervativní.
- **[Korelace occupancy gridu s mapou jako oprava polohy a kurzu](ukoly.md#lok-korelace-gridu-s-mapou)** —
  druhý algoritmus nad gridem, kvůli kterému je grid world-kotvený a má oddělený kanál `LRoad`:
  porovnávat okraje cesty z RGB proti šířkám cest z OSM (`OsmNav.Graph.Node.Width`) je silnější
  signál než geometrické překážky; podrobně v [map-correlation-localization.md](map-correlation-localization.md).
- **[Režim Simulate — věrný přepočet běhu nad záznamem](ukoly.md#nast-rezim-simulate)** —
  až vznikne, `LocalNavigator` poběží
  nad záznamem beze změny (proto projekce v rámci).
- **[Výkon řetězu hloubka → grid → EDT → A\* na ARM není změřený](ukoly.md#lp-vykon-retezu-na-arm)** —
  změřit celý řetěz (integrace + EDT + A\*) na OrangePI.
- **[Robot se venku plazil rychlostí 0,05 m/s — může za to vyhlazování dráhy](ukoly.md#lp-robot-se-plazi-vyhlazovani)** —
  přeměřit obálku po opravě kurzu: pustit `ARBot.Analyze envelope` na nový záznam, tentokrát už
  s rozpadem **ve zprávě** (`LocalPlanMsg` verze 2), takže se nic nerekonstruuje; otázka je, kolik
  z odstupu 0,40 m byl špatný kurz a kolik zůstane.
- **[Izolované skvrny `Blocked` do 4 buněk brzdí robota jako zeď](ukoly.md#lp-filtr-izolovanych-bunek)** —
  ve 41,5 % plánů dává odstup skvrna do 4 buněk (0,01 m²); **neopravovat naslepo** — dokud je kurz
  vedle, není jasné, jestli je to šum klasifikace, nebo rozmazání gridu chybou pózy, a morfologický
  filtr by ve druhém případě jen zamaskoval příčinu; rozhodne přeměření výš.
- (bez tématu v registru) **Má být `SafeDist` zároveň nulovým bodem rampy?** Dnes v těsném místě dostane nejlepší legální
  dráha nulový podélný strop, takže robot leze 0,05 m/s (14,1 % plánů má odstup *právě* `SafeDist`).
  Rozumné alternativy: nulový bod rampy o půl buňky pod `SafeDist`, nebo podlaha `MinCostSpeed`
  vyšší v místě, kde je odstup přesně na hranici a `closing` je nulové (jízda **podél**). Obojí ale
  slevuje z bezpečnosti, takže **až po přeměření** — může se ukázat, že po opravě kurzu robot
  u okraje vůbec nejezdí.
- **[Robot se venku plazil rychlostí 0,05 m/s — může za to vyhlazování dráhy](ukoly.md#lp-robot-se-plazi-vyhlazovani)** —
  doladit vyhlazování na datech ze zařízení: (a) **počet uzlů** — na realistické scéně 5 → 19; víc
  uzlů zdraží `PathPlanner` a nafoukne `LocalPlanMsg`, změřit na Pi; (b) předpoklad „plánovač brzdí
  konzervativněji než regulátor" (`MaxDecceleration` 0,5 proti 1,0 v profilu) — drží, ale je to
  vazba mezi dvěma konfiguracemi, která se nikde nekontroluje; (c) jestli po opravě kurzu vůbec
  zbude co léčit; (d) dvě alternativy, které se **nedělaly**, protože by se míchaly do jednoho
  rozhodnutí: dráhu po vyhlazení **odtlačit** gradientem vzdálenostního pole a rozšířit plochou
  část obálky (`EdgeMarginM`), aby A\* mělo vůbec důvod jet středem. Pořadí zůstává **nejdřív
  kurz**: zisk se má měřit nad záznamem se správným kurzem.
- **[Track 1. 10.: robot 7,4 min stál v 8 epizodách, všechny ve dvou 90° zatáčkách](ukoly.md#lp-uvaznuti-v-zatackach)** —
  korekce koridoru posunula pózu proti gridu ve světě ke krajnici; ověřit `localframe=odom` na témž
  místě a rozhodnout druhou linii (únik přes půdorys, rozpad nepozorovaných buněk, zotavení). Detail
  v sekci „Uváznutí na konci Tracku 1. 10. 2026".
- **[Zapisovat pod půdorysem robota důkaz „volno"](ukoly.md#lp-zapis-volna-pod-robotem)** — znovu
  otevřeno 7. 10. 2026, protože jeho spouštěcí podmínka (`RobotBlocked` kvůli hloubce pod půdorysem)
  nastala; varianta bez zápisu je únik přes celý půdorys.
- **[Kontrola kolize únikové dráhy nevyjímá startovní buňku](ukoly.md#lp-unik-kontrola-kolize-startu)** —
  odtud falešné „NOUZOVE ZASTAVENI – kolize 0,00 m".
- **[`AlreadyAtGoal` hlásí i nedosažitelnou mrkev](ukoly.md#lp-alreadyatgoal-lokalni-minimum)** —
  lokální minimum (18. 9.), detektor záseku se odzbrojí a robot stojí potichu. Od 9. 10. 2026
  v kódu jako stav `LocalMinimum` (výš).
- **[Smazání gridu po skoku pózy nezanechá v Trace stopu](ukoly.md#lp-mazani-gridu-bez-stopy)** — od
  9. 10. 2026 v kódu: druh, velikost, vysvětlení rychlostí, `dt` a soustava jdou do Trace.
