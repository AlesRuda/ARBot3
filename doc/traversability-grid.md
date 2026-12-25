# Polární grid sjízdnosti z hloubkové kamery

Detekce sjízdnosti/překážek z hloubkového obrazu (`CameraFrame.ImageDepth`). Hloubkový obraz se
převede na point cloud, promítne do **polárního gridu** (robot-centrického, per-kamera) a v každé
buňce se vyhodnotí, zda plocha je sjízdná. Výstup slouží jako **podklad pro aktualizaci kartézského
occupancy gridu**, na kterém běží plánování cesty.

Kód: `Src/ARBot.Common/Vision/` — [`CameraFrameProcessor`](../Src/ARBot.Common/Vision/CameraFrameProcessor.cs),
[`PolarTraversabilityGrid`](../Src/ARBot.Common/Vision/PolarTraversabilityGrid.cs),
[`PolarGridConfig`](../Src/ARBot.Common/Vision/PolarGridConfig.cs).
Test: `Src/ARBot.Common.Tests/Vision/CameraFrameProcessorTest.cs`.

> **Aktualizace 2026-08-01 (krok 1–2 dle [plan-camera-vision-refactor.md](plan-camera-vision-refactor.md)):**
> grid už **není samostatná zpráva** (`PolarTraversabilityGridMsg` zrušen). Je to
> `PolarTraversabilityGrid` **uvnitř `CameraFrame.Grid`** a počítá se **synchronně na vlákně kamery**
> přes `ICameraFrameProcessor`/`CameraFrameProcessor` (ne asynchronní `MessageProcessor` v grafu).
> Jádro výpočtu (`BuildGrid`, klasifikace, fit roviny, nativní/managed transform) je **beze změny** —
> níže popsaná geometrie a klasifikace platí dál, jen běží v `CameraFrameProcessor`.
>
> **Krok 3–4 hotové v kódu (2026-08-01, HW ověření pod zátěží čeká):** kamery **nejsou** v grafu; běží
> vlastním vláknem (grab + `Process` do **poolovaných** capture bufferů — `CaptureFramePool`) a `ControlLoop`
> je na tiku **pulluje** (`ICameraPullSource`) a **celý `CameraFrame`** (raw + grid) forwardne na `Stream`.
> Grid se **nekopíruje** (je per-snímek immutable → předává se referencí); velké image buffery si každý async
> odběratel (recorder/UI) kopíruje do vlastního poolu s release. Threading viz
> [plan-camera-vision-refactor.md](plan-camera-vision-refactor.md); geometrie/klasifikace níže platí beze změny.

## Výpočet gridu (dříve „pipeline stupeň")

`CameraFrameProcessor.Process(CameraFrame)` dopočte grid z `CameraFrame.ImageDepth` a uloží ho do
`CameraFrame.Grid` (per kamera; může být null, dokud projekce není k dispozici). Vzor výpočtu je stejný
jako u [`BackProjectProcessor`](../Src/ARBot.Common/Vision/BackProjectProcessor.cs) (probability), který
`CameraFrameProcessor` rovněž umí spočítat do `CameraFrame.ImageProbability`.

- **Robot-centrické** (rozhodnutí): používá **jen transformaci kamery vůči tělu robotu**
  (`Profile.LeftCameraTransform` / `RightCameraTransform`), **ne** světovou pózu. Detekce překážek
  tak nezávisí na kvalitě lokalizace. Projekce se předávají per kamera (klíč = `CameraFrame.Name`).

  > **Přesnost té transformace ale není jen kosmetika.** Pro detekci překážek stačí hrubá, ale grid
  > z ní jde dál do **korelace s mapou**, a tam se z chyby extrinsiky stane systematický bias, který
  > fúze **integruje** (je dokonale korelovaný napříč cykly, kdežto filtr měření bere jako nezávislá).
  > Chyba yaw 1° dá při dohledu 3–6 m příčný posun 5–10 cm, zatímco korelátor sám měří na 5 mm —
  > kalibrace je tedy pravděpodobně dominantní chybový člen. Podrobně a s čísly v
  > [map-correlation-localization.md](map-correlation-localization.md).
- **Per-kamera** (rozhodnutí): každá kamera má vlastní grid a **vlastní fit referenční roviny**.
  Důvody: (1) redundance — při výpadku jedné kamery běží druhá; (2) mizí systematický z-offset mezi
  kamerami (různý pitch −20,2° vs −18,6°); (3) v překryvu dostane kartézská vrstva dva nezávislé hlasy.
- **Depth → point cloud**: dvě cesty (přepínač `PolarGridConfig.UseNativeTransform`):
  - **managed** (fallback, čistě testovatelné) — `Vector3.Transform` per pixel přes
    `IDepthCameraProjection.Camera2DToCamera3D` + `Transformation`;
  - **nativní** (runtime default) — `NativeComputeUnit.DepthTransform2Impl` (SIMD) se **znovupoužitým**
    `Point4D[]` bufferem (žádná alokace/snímek). Pozor: převádí **mm→m interně** a zapisuje výstup v
    **opačném pořadí** (`cloud[len-1-p]` = bod pixelu `p`) — ošetřeno indexem. **Ekvivalence obou cest je
    ověřena testem.** Nepoužívá nativní `Segment2` (padá na x64).

### Zapojení do runtime ([`ARBotRuntime`](../Src/ARBot.Runtime/Robot/ARBotRuntime.cs))

- **Run:** grid počítá `CameraFrameProcessor` **synchronně na vlákně kamery** (nastaven kamerám v
  `WireRun`; už **není** samostatný stupeň grafu). Projekce se sestavuje **líně z připojené kamery**
  (`ICamera.CreateDepthProjector()` vyžaduje připojenou pipeline; kamera se připojuje líně) a nastaví
  se jí robot-centrická orientace `Profile.Left/RightCameraTransform` podle `CameraFrame.Name`
  (`BuildDepthProjectionResolver`). Dokud kamera není připojená, resolver vrací `null` a grid se
  přeskočí (frame jde dál bez gridu). Grid je součástí `CameraFrame`, který na `Stream` (a do záznamu/UI)
  **forwardne `ControlLoop`** po pullu — zaznamená se to, co řízení reálně vzorkovalo (nestíhané snímky
  kamera zahodí bez alokace, pull vrací nejnovější). Vizualizace ukazují **stáří zprávy** (Δ = teď −
  `TimeStamp`) pro diagnostiku latence.
- **View:** grid se **nepřepočítává** (rozhodnutí) — jen se **přehraje zaznamenaný** grid, který je nyní
  **uvnitř `CameraFrame`** (`CameraFrame.Grid`, FormatVersion 2). Ladění algoritmu tedy vyžaduje novou
  jízdu/záznam. *(Alternativa přepočtu ze záznamu je odložena — potřebovala by intrinsics offline; viz
  Otevřené úkoly.)* Staré `.rec` (v1) grid neobsahují a přehrají se bez něj.

### Vizualizace (robot-centrický pohled)

Dokovatelný dokument [`RobotCentricDocument`](../Src/ARBot/ViewModels/RobotCentricDocument.cs) +
control [`RobotCentricControl`](../Src/ARBot/Views/Controls/RobotCentricControl.cs): ptačí pohled,
robot dole uprostřed, směr vpřed nahoru (X vpřed → nahoru, Y vlevo → vlevo). Dokument je **obecně
robot-centrický** — časem přibudou další robot-centrické vrstvy (sjízdnost z RGB, okraje vozovky…);
zatím je vrstvou polární grid sjízdnosti. Každá buňka se kreslí jako svůj **skutečný půdorys =
mezikruhová výseč** (radiální pásmo z `RadialEdges` × azimutový slot sloupce), barva dle třídy
(zelená sjízdné / červená překážka / šedá neznámé), průhlednost dle `Confidence`; dosahové kružnice po
metrech; robot je vykreslen v měřítku gridu. Výseče se díky **sdíleným hranicím dokonale skládají**
(žádný překryv ani mezery). *(Dřívější vykreslení jako čtverec u těžiště se u robota překrývalo — šířka
čtverce byla vázaná na radiální tloušťku ≥ 5 cm, což je u malých vzdáleností mnohem víc než azimutová
rozteč sousedních buněk.)* Azimutové hranice grid **neukládá** (jen `ColumnsPerCell`) — renderer je
**rekonstruuje z ložisek buněk** (průměrný směr obsazených buněk sloupce → hranice do půlky mezi
sousedy; prázdné sloupce lin. interpolací). Řešeno čistě v `RobotCentricControl` (bez změny datového
modelu / serializace; funguje i ve View/replay); při málo datech fallback na původní čtverce. Odebírá `Stream` (Run i View), backpressure „latest-wins"
([Views/README.md](../Src/ARBot/Views/README.md)). Menu **Tools → Robot-centric**, ve View automaticky
po startu. Více kamer se kreslí přes sebe.

Tvar robotu je ve sdílené [`RobotGlyph`](../Src/ARBot/Views/Controls/RobotGlyph.cs) (tělo + 4 kola,
v metrech) s parametrem orientace (robot-centric volá „vpřed = nahoru"; world view zavolá s reálnou
orientací a pozicí robotu).

**Overlay přes depth ([`ImageDocument`](../Src/ARBot/ViewModels/ImageDocument.cs)):** grid se navíc
nabízí jako vrstva `"<kamera>/Traversability"`, rasterizovaná do velikosti depth snímku (per-pixel alfa,
prázdno/`Unknown` = průhledné) a zarovnaná přes `ColumnsPerCell` × `RadialEdge.Row`. Vybere se do overlay
slotu nad `"<kamera>/Depth"` a mísí se stávajícím posuvníkem průhlednosti — bez samostatného obrázku
tříd v záznamu (kreslí se z `CameraFrame.Grid`).

## Geometrie gridu

Střed = referenční bod robotu (osa rotace × zem). Souřadnice robot-rel. ENU: **X východ, Y sever,
Z nahoru**, směr vpřed = θ 0.

### Azimut — konstantní počet sloupců

Azimutová buňka = skupina **N sloupců obrazu** (`ColumnsPerCell`, default **16 → 30 buněk** při
depth 480×270). Volba „konstantní počet sloupců" (ne konstantní Δθ) je záměr: použitelná šířka musí
být beze zbytku dělitelná N, mapování obraz→buňka je celočíselné, bez aliasingu. Úhlová šířka buňky
mírně kolísá (pinhole: konstantní *tangens* na pixel, ne úhel) — to nevadí, protože reálné úhly bereme
z tabulky paprsků.

*(Pozn.: při ořezu krajních sloupců kvůli distorzi — `EdgeColumnTrim` — musí být dělitelná ta oříznutá
šířka.)*

### Radiálně — Δr od 5 cm rostoucí

Pravidlo: **Δr = max(5 cm, tolik, aby buňka držela cílový počet bodů)**. Blízko robotu je bodů
nadbytek → drží se podlaha 5 cm (kvůli návaznosti na kartézský occupancy ~5 cm). S dálkou klesá
hustota (řádků obrazu na buňku ubývá) → Δr roste. Hrany se **počítají při initu z geometrie kamery**
(`PolarGridConfig.BuildRadialEdges`): model = průsečík paprsku s rovinou země z=0, vzorkuje se střední
azimutová buňka, hrany se kladou tak, aby prstenec spanoval ≥ 5 cm a zároveň ≥ cíl bodů
(`TargetPointsPerCell / AssumedValidFraction`).

Orientačně (výška 0,52 m, sklon ~20°, VFOV ~58°): 5 cm zóna ~0,45 → ~2,8 m, dál Δr roste ~6 → ~40 cm,
za ~5,1 m už buňka nenasbírá 8 bodů → `Unknown`. Řádek→vzdálenost a odvození parametrů je v historii
návrhu (viz `doc/decisions.md`).

Každá radiální hrana je `RadialEdge { Range, Row }` — vzdálenost v metrech **a řádek depth obrazu**, kde
se hranice láme (referenční střední sloupec, model rovné země). Řádek umožňuje vykreslit grid **přímo
přes depth snímek** (azimut = skupina sloupců `ColumnsPerCell`, radiálně = pásmo řádků `[Row(r+1)…Row(r)]`)
bez samostatného obrázku tříd. To je využito v overlayi přes depth v `ImageDocument` (viz Vizualizace).

## Model buňky (`PolarCell`)

`Count`, `MeanX/MeanY` (těžiště [m]), `MeanZ` (výška), `StdZ` (drsnost), `MaxZ` (nejvyšší bod —
relevantní pro kolizi/průjezd), `EdgeRange` (sub-buňková vzdálenost nejbližšího bodu = náběžná hrana),
`Confidence` (0..1) a `Class`.

### Klasifikace (`TraversabilityClass`)

- `Unknown` — `Count` pod tvrdou podlahou `MinPointsPerCell` (8). **`Unknown` ≠ `Free`** — do
  kartézského occupancy se **nesmí** zapsat jako sjízdné (jinak si robot „prosvítí" díru za dohledem).
- `Obstacle` — příliš daleko od referenční roviny **nebo** drsné (`StdZ`) **nebo** strmé vůči sousedům.
  Prahy se škálují vzdáleností (šum depth roste s r).
- `Free` — jinak.

Referenční plocha: robustní **fit jedné roviny** z blízkých nízkých buněk (`PlaneParams`, managed).
Odchylka buňky = `centroid · plane.v` (viz `PlaneParams`). *Budoucí zlepšení:* per-azimut radiální
profil pro zvlněný terén.

### Důvěra (`Confidence`)

Váha pro agregaci do kartézského occupancy. `confidence = f_count · f_range · f_rough`:
- **f_count** — od podlahy (malé kladné) k cíli (1). `confidence == 0` ⇔ `Unknown`.
- **f_range** — klesá s r² (šum senzoru).
- **f_rough** — klesá s `StdZ` vůči očekávanému šumu `RoughRef(r)`.

Důvěra = důvěra ve **vykázanou hodnotu** (`MeanZ`), oddělená od `Class` (vysoká `StdZ` je pro *Obstacle*
naopak pozitivní signál).

## Vztah k TSDF / „vejde se robot"

Uvažovaná 2D (ptačí perspektiva) verze TSDF = **kartézský occupancy + distance transform** (inflace
o poloměr robotu) pro „vejde se robot", plus **per-azimut přesná náběžná hrana** (`EdgeRange`) pro jemnou
vzdálenost k překážce. Plný 3D TSDF je pro čistě přízemní sjízdnost overkill (a drahý na ARM); pro
převisy/podjezdy stačí 2,5D (`MaxZ` per buňka).

## Ladění: profil scény (od 24. 9. 2026)

**Tools → Profil scény** (`open=profile`) ukazuje graf výšky podle vodorovné vzdálenosti v jednom
azimutu gridu. Vidět jsou **surové body hloubky**, ze kterých buňky vznikly, a přes ně buňky:
třída, rovina ± tolerance, `MeanZ`/`StdZ`/`MaxZ`. Pod myší nástroj ukáže, **které kritérium
klasifikace** buňka překročila. Vysvětlení počítá tentýž kód jako `CameraFrameProcessor`, takže
nemůže lhát, a nesoulad s gridem hlásí. Běží v Run i ve View. Body se ve View přepočítávají
z hloubky a z popisu projekce, který je v záznamu od CameraFrame v4. Poznámka níž o tom, že se
intrinsiky nezaznamenávají, je tím zastaralá. Detail: [plan-profil-sceny.md](plan-profil-sceny.md).

## Prahy a šum změřené nad jízdami (10. 10. 2026)

`ARBot.Analyze prahy` (`vid-grid-prahy-realna-data`) běžel nad 46 záznamy, z toho 33 s jízdou;
každý 5. snímek dává 50 410 snímků jedné kamery s budoucí dráhou. Replika klasifikace sedí na
třídu v záznamu ve všech buňkách.

**Pravdou je projetá dráha.** Buňka je projetá, když její těžiště leží do 0,2 m od dráhy, kterou
robot vzápětí ujel. Dráha se integruje z fúzovaných `v`, `ω` od `CameraFrame.DepthTimeStamp`,
které mělo být časem expozice hloubky. ⚠️ **U záznamů od 15. 9. 2026 to čas expozice není**
(rozbor kódu 9. 11. 2026). Ovladač D435 vede razítka přes `DeviceClockAnchor` zakotvenou na prvním
snímku, takže dráha začíná prakticky v čase vyzvednutí. Odhad je 4–8 cm boční chyby ve 4 m při
otáčení proti prahu 0,2 m. Změřené to není a závěry níž to podle odhadu řádově nemění
(`nast-prahy-cas-expozice-z-kotvy`).
Z projetých se vyřazují buňky, v jejichž okolí 3×3 je něco nepřejetelného (vrchol nad 0,25 m):
to jsou lidé jdoucí před robotem. Měří se jen **falešné překážky** — přehlédnutou překážku tahle
pravda neodhalí. Plánovač se navíc soustavným falešným překážkám vyhýbá, takže ty jsou
podhodnocené.

- **Falešné překážky na projeté zemi: 0,28 %** klasifikovaných buněk.
  - Podle vzdálenosti: 0,17 % (0,5–1 m), 0,15 % (1–2 m), 0,46 % (2–3,5 m), 1,21 % (3,5–5,5 m).
  - Medián po jízdách: 0,13 / 0,26 / 0,66 % (do 2 / 2–4 / nad 4 m).
  - Mezi jízdami je velký rozptyl: ve 2–4 m od 0,03 do 4,9 %. Nejhorší jsou parky a Robotour;
    část z toho jsou skutečné nerovnosti.
  - Na jeden snímek kamery vychází ~0,6 falešné buňky na projeté dráze.
- **Stoupání** dělá 0,15 % z 0,28 %, a to vždy k *nízkému* sousedovi (výškový rozdíl jednotek cm).
  - U robotu jsou sousedé 4–6 cm od sebe (prstenec 5 cm), takže práh 0,35 spustí už **schod
    1,5–2 cm**. Ten je pod prahem odchylky 4–5 cm a ~100× nad chybou průměru buňky; je to tedy
    skutečný mikroreliéf nebo strukturovaná chyba hloubky, ne náhodný šum.
  - Spodní mez vzdálenosti sousedů 0,1 m by do 1 m odstranila 70 % falešných překážek
    (0,17 → 0,05 %). Ve všech buňkách by tam ubrala 4,9 → 2,9 % překážek a nevíme, kolik z nich
    jsou skutečné obrubníky. Do 1 m jsou všichni sousedé blíž než 0,1 m, takže je to tam totéž
    co `MaxSlope` ×2. Malá vzdálenost sama vysvětlí jen asi čtvrtinu tamních selhání, zbytek
    by selhal i v obvyklé vzdálenosti.
  - Za 2 m mají buňky, které stoupáním padnou, sousedy blíž než ostatní buňky (medián 0,66–0,80×).
    Tam spodní mez působí opravdu jako mez, ne jako vyšší práh.
- **Drsnost (`StdZ`) skoro nerozhoduje.**
  - Na projeté zemi je p99 2,5 mm + 0,9 mm·r², práh `2,5 × RoughRef` = 25 mm + 10 mm·r², tedy
    8–12× výš.
  - Samotná drsnost shodí 0,00 % projetých a nejvýš 0,02 % všech buněk. I práh ×0,2 přidá na
    projeté zemi jen +0,05 p. b.
  - `StdZ` je rozptyl uvnitř buňky (včetně sklonu × délky buňky), ne šum jednoho bodu. Korelovaný
    šum hloubky se projeví v průměru buňky, tedy v odchylce.
  - `RoughRef` určuje i váhu důvěry `fRough`, takže jeho změna mění i váhy v occupancy gridu.
- **Odchylka od roviny.**
  - p99 je do 1,6 m plochá (~2,5 cm) a od 2 m roste až na 12,8 cm v 5,4 m. Práh 3 cm + 2 cm/m je
    do 3 m 1,5–2,5× nad p99, ve 4–5,4 m už jen ~1,1–1,2×.
  - Zlom ve 2 m je mez proložení roviny (`PlaneFitMaxRangeM`). **Rovina proložená do 3,5 m** sníží
    p99 ve 3–5 m o 20–30 % (4,9 m: 11,8 → 8,8 cm), falešné překážky tam o 20–30 % a překážky ve
    všech buňkách o ~3 p. b. U robotu ale p99 stoupne 2,4 → 3,0 cm.
  - Zbytek roste zhruba lineárně, což odpovídá šumu hloubky: `σ_Z ∝ Z²` se u země pozorované pod
    nízkým úhlem promítne do výšky ∝ r. Velká část růstu za 2 m je ale tvar terénu, který jedna
    rovina neopíše.
- **Podíl platných pixelů** na projeté zemi je p50 ≈ 1,0 proti `AssumedValidFraction` 0,6.
  - Zúžit prstence ale není zadarmo. Do ~2,3 m rozhoduje podlaha 5 cm a nic se nezmění.
  - Dál mají prstence 2 řádky obrazu a šly by na 1 (o 50 % užší). p10 počtu bodů ve 4,4–4,9 m
    (16) by pak spadl na ~8 = `MinPointsPerCell` a přibylo by `Unknown`.
- **`Unknown` u robotu.** V 0,5–0,75 m je 29 % projetých buněk `Unknown`:
  - ~22 p. b. je geometrie: okraj zorného pole, buňka s méně než 8 pixely.
  - ~8 % jsou buňky s dost pixely bez platné hloubky. Soustředí se 0,1–0,2 m bokem od dráhy
    a jsou skoro stejné ve všech jízdách. Je to **přirozený artefakt stereo hloubky** (autor).
    Okraj obrazu jedné infra kamery druhá nevidí, a čím blíž je povrch, tím větší je disparita
    a tím širší je pruh bez dat. V hloubce obou D435 je vidět jako svislý černý klín.

**Rozhodnutí autora 10. 10. 2026: prahy zůstávají, jak jsou** (viz [decisions.md](decisions.md)).
Kořeny ani hrubý štěrk z Kola 3b úpravou prahů řešit nejde, rozbor je v registru
(`vid-grid-prahy-realna-data`).

## Montáž kamer po přestavbě (25. 12. 2026)

Stojící robot na parketách, 30 hloubkových snímků na kameru, pásmo 0,5–2,5 m, `GroundPlaneMount`
s prahem 2 cm (inlierů 99 %, zbytek 3 mm, rozptyl mezi snímky ±0,05°). Yaw a posun X/Y se z roviny
určit nedají. Druhé měření má **ostruhu vzadu**, jako při jízdě vpřed, a to je v `Profile`:

| kamera | první měření | ostruha vzadu | `Profile` nově | `Profile` dřív |
|---|---|---|---|---|
| levá, `swapproj=legacy` | −23,75° / −0,60° / 0,492 m | −23,68° / −0,67° / 0,491 m | −23,7° / −0,7° / 0,491 m | −20,2° / +0,9° / 0,522 m |
| levá, `swapproj=fixed` | −23,45° / −0,61° / 0,493 m | −23,38° / −0,68° / 0,492 m | | |
| pravá | −22,04° / +0,12° / 0,493 m | −21,92° / +0,15° / 0,493 m | −21,9° / +0,15° / 0,493 m | −18,6° / −1,1° / 0,525 m |

- Proti dřívějšímu `Profile` je to sklopení **nosem dolů o 2,0° (levá, `fixed`) a 2,3° (pravá)**. Zbytek
  je u každé kamery opačný (kolem podélné osy −2,9° / +2,7°), tedy vlastní natočení kamer nebo držáku.
- **Sklon se mění s ostruhou** (autor): pasivní zadní kolo podle natočení mění předklon robotu v rozmezí
  ~1,8–2,5°, pro jízdu vpřed odhaduje spíš 1,8°. Mezi oběma měřeními se kamery pohnuly jen o ~0,1°.
  Montáž v `Profile` je jedna, takže do ±0,4° se od skutečnosti lišit může; za jízdy ověřit
  `ARBot.Analyze montaz`.
- Citlivost: v pásmu 1,5–2,5 m vychází pravá −22,21° / +0,31°.
- `swapproj=fixed` chce u levé kamery sklon −23,4°.

### Yaw kamer proti stěně (25. 12. 2026)

Robot stál koly u dvířek skříně, odcouval 55 cm (enkodéry) a obě kamery sejmuly dvířka i podlahu (20 snímků,
~0,62 m od kamer). Yaw = směr normály dvířek (výška 14–62 cm, bez soklíku) promítnuté do roviny podlahy
vůči ose kamery.

| | levá `legacy` | levá `fixed` | pravá | úhel mezi kamerami |
|---|---|---|---|---|
| proti normále dvířek | +29,4° | +29,1° | −26,6° | **56,0° / 55,8°** |
| po odečtení natočení robotu 1,26° doleva (gyro) | **+28,1°** | +27,9° | **−27,9°** | |
| po odečtení natočení 0,28° doleva (kola) | +29,1° | +28,8° | −26,9° | |
| `Profile` do 25. 12. 2026 | +29,0° | | −29,0° | 58° |

- **Úhel mezi kamerami na natočení robotu nezávisí a je o 2° menší, než říká `Profile`.** Soklík (jiná plocha)
  dal 55,95°.
- Rozdělení na kamery závisí na natočení při couvání. Gyro ho vidí hlavně jako trhnutí v první 0,3 s
  rozjezdu, které kola nezapočítala; po jeho odečtení vychází obě kamery **symetricky ±28°**. Gyro má
  přednost, je to ale úsudek podpořený symetrií, ne nezávislé ověření.
- **Nejistota ~0,5–1° na kameru:** po částech dvířek se směr liší o ±1° (zkreslení hloubky zblízka, dvě
  křídla dvířek). Kontrola: hrany cesty z první jízdy.
- **`Profile.CameraYaw` je od 25. 12. 2026 28°** (dřív 29°), nasazeno ve verzi 1.0.358.26006.
- S ostruhou vpředu: levá −23,8° / +0,2° / 0,492 m, pravá −22,2° / 0,0° / 0,494 m, tedy sklon jen
  o 0,1–0,3° větší než s ostruhou vzadu.

## Montáž kamer z roviny země (13. 10. 2026)

`ARBot.Analyze montaz` měří **výšku, sklon a náklon obou D435 vůči zemi** z hloubky, kterou nese každý
snímek od 2. 9. 2026 (`ImageDepth` + `Projection`), a porovná je s montáží, se kterou runtime v jízdě
počítal (`Projection.Transformation` = `Profile`). Jádro je `ARBot.Common/Vision/GroundPlaneMount.cs`
(7 testů nad syntetickou zemí se známou montáží). Bod 7 průzkumu, `vid-kalibrace-kamer-bias`.

**Jak to měří.** Pixely 0,5–2,5 m před robotem, které podle zadané montáže leží do 0,15 m od země
(jen předvýběr), se spočtou v rámci kamery a proloží rovinou (RANSAC s pevným semenem, pak totální
nejmenší čtverce). Z normály roviny jde přímo `pitch = atan2(n_z, −n_y)`, `roll = −asin(n_x)` a výška
= vzdálenost středu kamery od roviny, tedy přesná inverze `Conversions.CameraToWorldTransform`.
Výsledek **nezávisí na montáži použité k předvýběru** (test). **Yaw ani posun X/Y z roviny země
určit nejde.** Bere se nejvýš 150 snímků na kameru a jízdu, jen **za jízdy rovně** (`|v| ≥ 0,2 m/s`,
`|ω| ≤ 0,3 rad/s` — vyřadí ruční náklápění při kalibraci magnetometru i stání v depu); zamrzlý
stream se přeskočí. Měří se tedy montáž **vůči zemi před robotem**, ne vůči gravitaci — přesně to,
co předpokládá grid (země z = 0 v těle). Kontrola: záznam z virtuálního HW (`records/20260823-182213.rec`)
vrátí montáž z `Profile` na 0,01° a 1 mm.

**Varianty hlavního bodu** (jen skutečná levá D435, `vid-leva-kamera-hlavni-bod`): **A** = PP ze
záznamu (jak počítal runtime), **B** = `(W−1−PPx, H−1−PPy)` — **jediný správný** PP obrazu otočeného
o 180° (RealSense i `CameraProjection` mají střed pixelu na celém čísle), **C** = `(W−PPx, H−PPy)`, tedy
vzorec, který je dnes v driveru — **o 1 px vedle** (~0,21° ve sklonu). Všechny tři počítají z týchž
pixelů. Záznamy do opravy převrácení: A = dnešní stav, B = po opravě. Záznamy po opravě nesou už
otočený PP — pak `--pp-opraveno` a platí jen A.

**Přeměřit:**

```
ARBot.Analyze montaz --adresar="records/test;records/Robotour2026" --vynechat=20260918-155329,Kolo2 --csv=montaz.csv
ARBot.Analyze montaz --adresar=... --od=2026-09-29          # jen jízdy od data (--do = před datem)
ARBot.Analyze montaz zaznam.rec                             # jedna jízda
```

Záznamy se stejnou velikostí souboru se zpracují jen jednou — Kolo 1 je v `records/test` jako
`20260919-*` i v `records/Robotour2026` jako `Kolo1a–d` a vezme se první v pořadí (`test/`); vynechá se
i **kopie** záznamu z `--vynechat` pod jiným jménem. `--vynechat` bere jméno s příponou i bez, relativní
i absolutní cestu; `--csv` soubor přepíše. Souhrn tiskne tabulku jízd podle času (skok v montáži je
vidět hned), mediány mediánů jízd, varianty pro `Profile.cs`, společnou složku obou kamer (příčný sklon
cest) a klopení/náklon z VN100 (`YPR().Pitch` **+ = nos nahoru**).

**Výsledek** (46 záznamů 2. 9.–1. 10., z toho 29 jízd s ≥ 20 platnými snímky na kameru; ve zbylých 17
robot nejel rovně aspoň 0,2 m/s, nebo chyběla kamera — testy 2. 9., 6. 9. odpoledne (jen pravá kamera),
kalibrace magnetometru 10. 9., 12. 9. 13:10, dvě jízdy 17. 9. odpoledne, PreKolo a Kolo 1a–d; tabulka je
bez krátké noční zkoušky 2. 9.):

| | levá sklon / náklon / výška | levá B (po opravě PP) | pravá sklon / náklon / výška | VN100 klopení (+ = nos nahoru) |
|---|---|---|---|---|
| `Profile` (runtime) | −20,2° / +0,9° / 0,522 m | | −18,6° / −1,1° / 0,525 m | |
| **6.–27. 9. + Robotour** (24 jízd) | **−19,46°** (−20,03…−19,16) / +0,76° / 0,527 m | −19,06° | **−18,53°** (−19,58…−18,15) / −1,25° / 0,529 m | −1,26° (bez tří nesmyslných jízd 23. 9.) |
| **29. 9.–1. 10.** (4 jízdy) | **−21,73°** / +1,66° / 0,523 m | −21,36° | **−20,63°** / −2,37° / 0,525 m | +0,89° |

- **Do 27. 9. byla levá kamera skloněná o ~0,7° méně, než říká `Profile`** (s opravou PP o ~1,1°),
  pravá seděla na 0,1°. Rozdíl sklonů obou kamer v `Profile` (1,6°) tedy změřený není: je 0,9° (A), resp. 0,5° (B).
  Náklony sedí na 0,15°, výšky jsou do 27. 9. o 4–6 mm větší (země = vrchol trávy, ne půda), od 29. 9.
  o 0–2 mm.
- **Sklon blízko (0,5–1,5 m) a daleko (1,5–2,5 m) je shodný do 0,1°** — hloubka D435 se v pásmu
  nekřiví se vzdáleností.
- **Příčný sklon cest je zanedbatelný**: společná složka náklonu obou kamer −0,14°, tedy ~0,16° sklonu.
- **Oprava hlavního bodu posune sklon levé kamery o +0,40°** (B − A), náklon ne a výšku o ~1 mm — přesně
  podle odvozeného `tan p_rt = tan p + δy + δx·tan r / cos p`.
- ⚠️ **Mezi 27. a 29. 9. 2026 se obě D435 společně sklopily vůči zemi asi o 2,4°** (otočení kolem
  příčné osy robotu, nos dolů; `hw-naklon-robotu-od-29-9`). **Příčina (autor 13. 10. 2026): robot stál
  v horkém dni v autě a díly z PLA se zdeformovaly** — předělají se. Den sedí na teplotu VN100:
  poslední jízda se starou montáží (27. 9. 17:30) nejvýš 30,8 °C, první s novou (29. 9. 15:08) začíná
  na **54,5 °C** a už jen chladne — senzor nejspíš vyjel přímo z horka (odvozeno); 1. 10. se montáž proti 29. 9. už
  nezměnila, deformace je trvalá. Rozbor, který k tomu vedl: sklony −2,27 / −2,10° a náklony +0,90 / −1,12°
  odpovídají `−δ·cos 29°` a `±δ·sin 29°` při δ = 2,4° (ze sklonů 2,5°, z náklonů 2,1°), příčná
  (společná) složka změny náklonu jen −0,11°. **Není to místem**: 23. a 25. 9. jely tutéž mapu a seznam míst (`modrany2.osm` / `.track`) jako
  29. 9. a 1. 10. a vycházejí jako všechny jízdy do 27. 9. **Není to měřítkem hloubky** (to mění jen výšku)
  ani shodnou vadou obou D435 (levá je otočená o 180°, posun sklonu by měla opačný). Kamery nerozliší,
  jestli se naklonilo tělo, nebo společný držák kamer. **VN100 to nerozhodne:** sklopení těla by jeho
  klopení posunulo o −2,4°, medián přes jízdy se ale posunul o +2,2° (nos nahoru, tedy opačně), a mezi
  dvěma jízdami 29. 9. se liší o 2,9° při kamerách shodných do 0,4° — medián za jízdu závisí na trase,
  sklonu terénu (vliv teploty senzoru z dat oddělit nejde); ve stejném okně se navíc změnil stav VN100 (`hw-vn100-zmena-po-27-9`).
  Je-li z PLA i uchycení VN100, mohla jeho klopení posunout i deformace držáku. **Výška kamer klesla jen o 3–4 mm**; pokles hnané
  nápravy (kamery jsou skoro nad ní, ostruha ~0,35 m za ní) by je pro 2,4° snížil o ~16 mm. Měřítko kol
  proti GPS (`odometer`) se mezi 25. a 29. 9. změnilo jen softwarem (`WheelRadius` činitel 0,94 → 0,923,
  26. 9.) a po přepočtu je stejné do ~1 % (jízdy 27. 9. mají špatné GPS), kdežto pokles nápravy o ~16 mm
  by valivý poloměr změnil o ~17 %. Podhuštěná hnaná kola to tedy nejsou; sedí spíš zvednutá ostruha
  nebo sklopený držák kamer — obojí s deformací dílů z PLA souhlasí.
- ⚠️ **Co neznámá montáž dělá s gridem** (jízdy 29. 9. a 1. 10. a každá jízda do opravy dílů; runtime
  promítá obě kamery se starou montáží z `Profile`; **spočteno** modelem a čtením kódu 13. 10. 2026,
  na jízdě nezměřeno). Sklopení se jednotlivým cestám projeví velmi různě:
  - **Hloubková geometrie skoro beze změny.** Zem se v runtime zvedá o `a·sin δ` (+42 / +126 / +210 mm
    v 1 / 3 / 5 m při 2,4°, tj. u pravé kamery; levá je proti `Profile` sklopená efektivně jen o 1,7°,
    protože do 27. 9. byla o 0,7° méně skloněná, u ní ~+30 / +90 / +150 mm), jenže referenční rovina
    (`FitReferencePlane`) to na rovném terénu odstraní beze zbytku a klasifikace výšky a stoupání je
    relativní k ní (drsnost `StdZ` je surová, sklopení ji zvětší jen o ~1 cm na metr šířky prstence).
    Body se posunou o ~2 cm vpřed, napříč vůbec ne; jen azimut buňky hledaný přes rovinu `z = 0` vyjde
    u 5–7 % vzorků země o sousední. Rezerva fitu
    roviny na stoupání terénu (|MeanZ| ≤ 0,15 m do 2 m) ale klesla z ~4,3° na ~1,9°.
  - **Hrany koridoru** jdou přes hloubku (`ColorPixelTo3D` → hloubkový paprsek → montáž), takže čisté
    sklopení jim nemění směr, šířku ani příčnou polohu (0,000°, 0 mm). Kdyby deformace změnila i **yaw**
    kamer, který rovina země neurčí, šel by do směru hran a kurzu z koridoru 1:1.
  - **Sémantika (`LRoad`) je roztažená** — tahle cesta je na sklon citlivá. Barva se do buňky bere
    z průsečíku pixelu s rovinou `z = 0` (`OccupancyIntegrator.cs:258`), takže barva zapsaná ve
    vzdálenosti r pochází z bližšího bodu ~k·r: pravá kamera k = 0,87 / 0,83 / 0,75 ve 2 / 3 / 5 m,
    okraj cesty je ve 3 m posunutý ven o 0,32–0,54 m (cesta 3–5 m). Cesta tedy dopředu vypadá širší
    a pás trávy za okrajem se může jevit jako sjízdný. Čísla levé kamery jsou nejistá kvůli
    nepřevrácenému hlavnímu bodu a extrinsikám (`vid-leva-kamera-hlavni-bod`).
  - **Stín barvy podle výšky** (`colorshadow=height`, výchozí od 10. 10. 2026) bere absolutní výšky
    v rámci robotu, takže se sklopenými kamerami vychází delší (u pravé kamery překážka 0,15 m ve 4 m:
    konec stínu 5,6 → 10,2 m) a zahodí víc barvy — i 35,3 % zahozených nad 46 jízdami je proto na
    jízdách 29. 9. a 1. 10. nadhodnocené (`vid-inshadow-zahazuje-vzorky`). Jízdy 29. 9. a 1. 10. ho ještě neměly; týká se jízd do opravy
    a přehrávání těch záznamů dnešní binárkou.

  **Jízdy 29. 9. a 1. 10. jely se zdeformovanými díly** — závěry z nich, které stojí na sémantice
  v gridu nebo na absolutních výškách, jsou v registru označené (13. 10. 2026).
- ⚠️ **Nejistota:** absolutní sklon a náklon levé kamery závisí na prahu inlierů a začátku pásma řádově
  o 0,2° (revize 13. 10. 2026; rozdíl A/B ne). Klopení a náklon z VN100 jsou absolutně nespolehlivé
  (akcelerometr +6,9 %), 23. 9. ve třech jízdách dokonce nesmyslné (7–28°), a ani jejich změna mezi
  jízdami není montáž kamer — medián za jízdu závisí na trase a sklonu terénu, možná i na teplotě,
  a mohla ho posunout i deformace držáku VN100, je-li z PLA (viz výš).
  ⚠️ `ARBot.Analyze projekce` tiskne „náklon" jako `asin(M13)`, tedy s **opačným znaménkem** než
  `Profile`, `montaz` a `GroundPlaneMount.Decompose` (pro `Profile` vypíše −0,90 / +1,10) — při
  porovnávání výpisů pozor.

**Do `Profile.cs`** se změřené hodnoty nezapsaly — **rozhodnutí autora 13. 10. 2026: až po opravě
dílů z PLA** a novém přeměření (`montaz --od=<den opravy>`, `vid-kalibrace-kamer-bias`). Tabulka výš je
tedy podklad, ne hodnota k zápisu. U levé kamery rozhodne i oprava převrácení PP (pak platí varianta B
a v driveru vzorec `W−1−PP`, ne dnešní `W−PP`).

**Oprava projekce levé kamery ověřená přehráním (24. 11. 2026, `ARBot.Analyze rozkladkoridoru
--snimky`).** Body hran levé kamery se přepočítaly z uložených snímků (pixely hran, hloubkový obraz,
popis projekce). Varianta „jak jelo“ zopakovala body robota přesně, bez jediné neshody na 12 jízdách.

Správná oprava (S3) má tři části:
- hlavní bod barvy `(W−1−PPx, H−1−PPy)`;
- tentýž převrat u hloubkové intrinsiky i u její inverze, ze které vzniká tabulka paprsků;
- extrinsiky barva–hloubka `S·M·S` se `S = diag(−1, −1, 1)`.

Je to totéž jako vrátit pixel do surového obrazu, projít původní řetěz a výsledek vynásobit `S`.
Ověřeno třikrát nezávisle:
- *Syntetický snímek s rovnou zemí* přes skutečný `ColorPixelTo3D`: S3 vrátí přímku do 0,14° a 9 mm.
  Dnešní projekce je o +1,1 až +5,6° vedle (~+1,3 °/m) a vzorec `W−PP` o 0,06–0,94°.
- *Registrace barvy a hloubky na skutečných snímcích:* levá kamera dnes nesedí o 23–28 px
  vodorovně, s opravou o 3–6 px. Pravá kamera, která je správně, dává 0–4 px.
- Rezidua registrace s opravou na hloubce nezávisí, bez ní ano. To potvrzuje převrácení extrinsik
  (posun barvy 15 mm má dnes opačné znaménko).

Na hranách cesty oprava posune přímky jen o 4–6 cm. Směr ale mění: vada přidává závislost na
vzdálenosti **kladnou** (+0,4 až +1,0 °/m). Naměřenou zápornou závislost levé hrany tedy nezpůsobuje
a oprava ji naopak prohloubí z −1,33 na −1,78 °/m (párově −0,55 °/m, 90% CI −1,23 až −0,13; viz
[map-correlation-localization.md](map-correlation-localization.md), „Rozklad posunu kurzu koridoru“).

Oprava je tedy správná a potřebná kvůli registraci barvy s hloubkou (sémantika v gridu, body hran),
ne kvůli směru hran. Montáž v `Profile` je naladěná proti dnešní projekci (varianta B +0,40° sklonu),
takže se oprava musí spojit s přeměřením.

**V driveru je od 24. 11. 2026 za parametrem `swapproj=`** (rozhodnutí autora; výchozí `legacy` =
původní projekce, `fixed` = oprava):
- Výpočet je v `ARBot.Common/Coordinates/SwapProjection.cs`. Oba drivery D435 (`HALArmbian`,
  `HALWindows`) ho jen volají, když má kamera `Swap` a `SwapFix`. Původní větev zůstala beze změny.
- `SwapFix` nastavuje `ARBotHW` jen u levé kamery; pravá a virtuální kamery se nemění. Se `fixed` jde
  do `Trace` řádek o opravené projekci.
- Opravené hodnoty jdou i do popisu projekce, tedy do záznamu, takže přehrání ze záznamu počítá
  totéž co robot.
- Nástroje `montaz`, `projekce` a `rozkladkoridoru --snimky` poznají záznam se `swapproj=fixed`
  z výpisu konfigurace. U levé kamery pak nepřevracejí hlavní bod podruhé a `montaz` počítá jen
  variantu A.
- Kryje to `SwapProjectionTests` (6 testů). Na umělém snímku rovné země s kalibrací levé D435 vrátí
  opravená projekce body hloubky přesně (pod 1 mm) a hranu cesty do 0,3° a 2 cm. Původní projekce je
  vedle o 2 cm a víc, resp. o víc než 1°. Test padne, když se vynechají extrinsiky, použije se vzorec
  `W−PP` nebo se neotočí znaménka tangenciálního zkreslení.
- ⚠️ Na zařízení neběželo. Zapnout patří spolu s přeměřením montáže (`montaz` nad jízdou se
  `swapproj=fixed`).

## Otevřené úkoly (→ registr)

Stav a data vede [registr úkolů](ukoly.md); tady je jen seznam, co se téhle oblasti týká.

- **[Montáž kamer v `Profile` neodpovídá změřené](ukoly.md#vid-kalibrace-kamer-bias)** a **[obě kamery se mezi 27.
  a 29. 9. sklopily o ~2,4°](ukoly.md#hw-naklon-robotu-od-29-9)** (díly z PLA zdeformované horkem, předělají se) — viz
  „Montáž kamer z roviny země" výš.
- ~~Prahy klasifikace a šumový model gridu nejsou laděné na reálných datech~~ — změřeno 10. 10. 2026
  a uzavřeno, prahy zůstávají (viz sekce výš a [registr](ukoly.md#vid-grid-prahy-realna-data)).
- (bez tématu v registru) **Referenční plocha** — per-azimut profil místo jedné roviny, pokud zvlněný terén nestačí.
- **[Obtížně sjízdný povrch (hrbol, prasklina) jako rychlostní strop v lokální mapě](ukoly.md#lp-drsnost-povrchu-rychlostni-strop)** —
  `StdZ` a odchylka od roviny pod prahem `MaxHeightDev` dnes zůstávají v polární buňce a dál nejdou;
  záměr je přenést je jako spojitou drsnost do kartézského gridu a odvodit z ní rychlostní strop.
- **[Polární grid sjízdnosti z hloubkové kamery s robot-centrickým pohledem](ukoly.md#vid-polarni-grid-sjizdnosti)** —
  přepočet ve View ze záznamu je odložený: vyžadoval by projekci offline (živé intrinsics se
  nezaznamenávají) — buď nominální intrinsics D435 480×270 v `Profile`, nebo zaznamenat
  intrinsics/tabulku paprsků do `.rec`; View jen přehrává grid zaznamenaný v Run.
- **[Occupancy grid a lokální plánování nad ním](ukoly.md#lp-occupancy-grid-lokalni-planovani)** —
  agregace do kartézského occupancy + distance transform pro plánovač, viz
  [occupancy-and-local-planning.md](occupancy-and-local-planning.md). Pozn.: zápis do occupancy hledá
  azimutovou buňku **projekcí bodu země do obrazu** (sloupec), protože u sklopené kamery není sloupec
  konstantním azimutem — proto se azimutové hranice do gridu neukládají a renderer si je dál
  rekonstruuje z těžišť (a jinak to ani nejde).
- **[Polární grid sjízdnosti z hloubkové kamery s robot-centrickým pohledem](ukoly.md#vid-polarni-grid-sjizdnosti)** —
  výkon na ARM: managed per-pixel `Transform` se přesměroval na `NativeComputeUnit`
  (`DepthTransform2Impl` funguje na x64/ARM).
