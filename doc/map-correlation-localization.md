# Korelace occupancy gridu s mapou — odhad polohy

Robot ví, jak vypadá vozovka **kolem sebe** (occupancy grid, kanál `LRoad` ze semantiky RGB),
a zároveň ví, jak vypadá vozovka **podle mapy** (OSM síť, `RoadScene.IsRoad`). Když se ty dva obrazy
posunou proti sobě, ten posun **je** chyba lokalizace. Tenhle dokument popisuje, jak ji naměřit
a poslat do fúze.

Motivace: GPS na ±2 m je pro globální navigaci na hraně použitelnosti. Špatná lokalizace ⇒ špatná
„mrkev" z [globální navigace](global-navigation-runtime.md) ⇒ robot míří mimo cestu, i když lokální
plánovač pracuje správně. Korelace s mapou je na tuhle vadu nejsilnější léčba, protože mapu bereme
jako pravdu a chyba je celá v póze.

> ⏸ **Odloženo (29. 9. 2026, autor).** Korelace occupancy gridu s mapou (`MapCorrelator`) je
> odložená celá, včetně všech jejích otevřených témat v [registru](ukoly.md). Důvodem zastavení
> bylo, že **cykly korelace nejsou nezávislé**, protože sousední cykly korelují z téhož
> nahromaděného oblaku bodů (viz sekce „Časová korelace mezi cykly" níže). Ve výchozím stavu
> se nepočítá (`mapcorr=false`); lokalizaci
> podle cesty dnes dělá **hranová lokalizace z koridoru** (`corridor=`), popsaná v témže
> dokumentu níže. Kód, testy a nástroje korelace zůstávají.

## Stav (2026-08-19)

Vznikl 19. 8. 2026 z otevřených úkolů v [occupancy-and-local-planning.md](occupancy-and-local-planning.md)
a [global-navigation-runtime.md](global-navigation-runtime.md). **Fáze 1–3 hotové** (jádro, měření
ve fúzi, zpráva + telemetrie, napojení na runtime) — implementováno a ověřeno buildem a celou
testovací sadou (`dotnet test -p:Platform=x64`). **Fáze 4–5 nejsou** (ladění nad záznamy, měření
na OrangePI) — viz [Fáze](#fáze) níže.

| Část | Stav |
|---|---|
| Jádro `ARBot.Common/Localization` (korelátor, konfigurace, výsledek) | **hotovo** — jednotkové testy |
| `AxisOffsetMeasurement` ve fúzi | **hotovo** — jednotkové testy |
| `MapCorrelationMsg` + telemetrie | **hotovo a ověřeno za běhu** — zpráva má testy; pád na `: byte` výčtu (viz níž) je opravený a ověřený nad reálným záznamem: všech 64 sloupců × 4 457 řádků (168 419 neprázdných buněk) se naformátovalo **bez jediné výjimky**, `korel duvod` vrací `Ok` |
| Napojení na `ARBotRuntime` | **hotovo, ověřeno během nad virtuálním HW** — korelátor běží v pipeline (vlastní vlákno nad snapshotem occupancy gridu) a produkuje výsledky (69 cyklů za 40 s); **na reálném HW se nespouštěl** |

**Od 20. 8. 2026 se korelace ve výchozím stavu VŮBEC NEPOČÍTÁ** — parametr příkazové řádky
`mapcorr` má default `false` a korelátor se v `ARBotRuntime.WireRun` ani nezaloží. Důvod: nic
neřídí (korekce jsou neúčinné, viz níž) a návrh je pod revizí, takže by jen spaloval ~126 ms na
cyklus, tedy čtvrt jádra na x64 a víc na ARM. Zapnout: **`mapcorr=true`**.

Kód **default nemění** — `false` zůstává. Zapnuto je to jen ve **spouštěcích profilech virtuálního
HW** ([launchSettings.json](../Src/ARBot/Properties/launchSettings.json), od 21. 8. 2026), protože
tam se korelátor právě testuje. Reálný HW i běh bez profilu tím nedotčen.

**Tři různé přepínače, nepleteme si je:**

| přepínač | co dělá | výchozí |
|---|---|---|
| `mapcorr=` (příkazová řádka) | zakládá se stupeň korelace **vůbec**? | **`false`** |
| `mapcorrsend=` (příkazová řádka) | posílají se měření **do fúze**? (= `SendCorrections`) | `true` |
| `mapcorrgate=` (příkazová řádka) | gating korekcí: `soft` / `reject` (= `GateMode`); tvrdý gate dělal výsledek **horší než nekorigovat** | **`soft`** |
| `mapcorrref=` (příkazová řádka) | reference **honestní σ** [m²·log-odds] (= `ReferenceInformativeEvidence`); `0` vrátí původní chování s konstantní `Alpha` (A/B) | **`37,5`** = zapnuto |
| `measdiag=` (příkazová řádka) | publikují se **verdikty jednotlivých měření** (`MeasurementDiagMsg`)? | vypnuto |
| `corridor=` (příkazová řádka) | zakládá se **hranová** lokalizace (`CorridorLocalizer`)? | **`false`** |
| `corridorsend=` (příkazová řádka) | posílá hranová lokalizace měření do fúze? | `true` |

`mapcorrsend=` je od 21. 8. 2026 a existuje pro jediné čisté měření skutečné autority korelace:
**A/B se stejnou zátěží** (výpočet běží v obou bězích, jen jeden neposílá). `measdiag=` bere
`true`/`*` = všechna měření, nebo seznam podřetězců zdroje oddělený čárkou — typicky
`measdiag=MapCorr`. Naplocho by to zaplavilo stream, měření chodí stovky za sekundu.

`SendCorrections` se dříve jmenovalo `Enabled` a byla to past: test je **až za celým výpočtem**
([MapCorrelator.cs](../Src/ARBot.Common/Localization/MapCorrelator.cs)), takže `false` neuspořilo nic
— sken, rastr, důkazní seznam i kovariance se spočítaly vždycky. Přejmenováno 20. 8. 2026. Při
`mapcorr=false` je `SendCorrections` bezpředmětné.

Korekce samotné jsou zapnuté (`SendCorrections = true`) a okno historie EKF je prodloužené na **3 s**
(`FusionConfig.HistoryWindow`) — fáze 1–3 běžely s posíláním vypnutým, 20. 8. je autor zapnul.

> **Otevřené vady tím nezmizely** — jen se rozhodlo ladit je za provozu místo nad záznamy. Pořád
> platí: σ je slepá k množství důkazu (viz [Otevřené úkoly](#otevřené-úkoly)), `TightAxisAngle` je
> vychýlená ~6,3° a **chybí tvrdý limit korekce za cyklus**. Ten poslední je při zapnutých
> korekcích nejakutnější: `MaxOffsetM` omezuje naměřený posun, ne aplikovaný krok, takže při malé σ
> proti velkému `P` může filtr aplikovat skoro dva metry v jednom updatu.

> **Prodloužení okna samo latenci neřeší.** Zahození se hlásí jako „opozdeno o N ms za nejnovejsim,
> okno je W ms" — když je N pořád nad W i po zvětšení okna, je problém v latenci, ne ve okně. Viz
> [Latence korekce proti oknu historie EKF](#latence-korekce-proti-oknu-historie-ekf); v Debug buildu
> je latence 1,4–1,8 s a s prodlouženým oknem roste přepočítávaný ocas, takže se to může i zhoršit.

### Co virtuální HW o funkčnosti korekcí ukázat NEMŮŽE

Naměřeno 20. 8. 2026 nad `20260820-122026.rec` (`SyntetickyKoridor.osm`, chyba pózy nastavená
z UI virtuální kamery, robot jede, korekce zapnuté):

| | |
|---|---|
| korelací, které poslaly korekci | **67 ze 67** (všechny tři složky) |
| z toho stav zareagoval ≥ 30 % tvrzeného posunu | **3** |
| součet tvrzených posunů / skutečných do 250 ms | 10,41 m / 1,83 m (17,6 %, většina z toho je jízda) |
| systematický posun stavu proti GPS | **0,141 m** při standardní chybě průměru **0,152 m** |

**První korekce se aplikovala** — stav uskočil v jednom 100 ms tiku přesně o tvrzených 0,800 m
(zesílení ≈ 1, protože `P` bylo po startu ještě volné). **Od druhé nula:** jemná stopa v 10 Hz
nemá v okamžiku korekce žádnou nespojitost.

**Filtr přitom zůstal na pravdě** (0,141 m proti šumu 0,152 m), takže se *nezamkl* mimo ni. Jede
prostě na GPS a korelaci ignoruje.

> **Ten experiment nemůže vyjít, a je to vlastnost zadání, ne vada.** Vnucená chyba je **fiktivní**:
> virtuální GPS měří simulovaného robota, tedy pravdu, a tu chybu popírá. Správně fungující filtr
> proto *má* dát přednost GPS. Ta jedna korekce, která prošla, odtlačila odhad 0,8 m **od** pravdy
> a GPS ho musela vytáhnout zpátky. Navíc se hlášený posun nemůže vynulovat ani principiálně:
> kamera renderuje z odhadu, takže posunutí odhadu posune i obraz — proto `Dx` stojí na 0,800.
>
> Chceš-li ověřit, že korekce **pracují**, musí být korelace jediná absolutní reference: **zhoršit
> nebo vypnout GPS** (což je i skutečný účel funkce — je na „špatná lokalizace ⇒ špatná mrkev"),
> nebo vnutit tutéž chybu i GPS, nebo měřit nad reálným záznamem se skutečnou chybou lokalizace.

#### Tři různé experimenty, tři různá místa vnucení chyby

Z toho výše plyne, že to nebyl jeden test, ale **tři** — a `poseerror` umí jen první:

| co se ověřuje | kam vnutit chybu | co má vyjít | stav |
|---|---|---|---|
| korelátor **najde** příčnou odchylku (znaménko, velikost) | póza kamery — `poseerror=` | `D` = vnucená chyba | **hotovo**, naměřeno na jednotky mm |
| korelace **opraví špatnou lokalizaci** | **GPS** (bias, šum) | póza se vrátí k pravdě | chybí |
| posun `d` **identifikuje posunutou mapu** | **mapa pro kameru** (dvě mapy, `visionmap=`) | `d` → posun mapy, póza zůstane na GPS | **sestava hotová** (21. 8. 2026), měření chybí |

**Vnucená chyba pózy je fyzikálně nesmysl** — „kamerina představa o tom, kde je" v realitě
neexistuje. Proto z ní vyšel ten kruh: posunutí odhadu posune i obraz. Naproti tomu **posunutá mapa
je reálný jev** (mis-georeferencovaná OSM), takže vnucení chyby tam měří skutečnou hypotézu.

**Klíčový rozdíl u dvou map:** hlášený posun zůstane konstantní — ale z *poctivého* důvodu, protože
posunutou mapu **nelze spravit posunutím robota**. Z toho posunu se tím stane **pravda pro `d`**
a jde ověřit falsifikovatelná předpověď: `d` má zkonvergovat k vnucenému posunu, zatímco póza má
zůstat na GPS. Sestava s `poseerror` to dát nemohla — tam se konstantní posun tvářil jako chyba
lokalizace, kterou má filtr opravit, a on ji „opravoval" do prázdna.

Mechanismus a past viz [virtual-hw.md](virtual-hw.md#dvě-mapy--vnucená-chyba-do-mapy-pro-kameru).

**Sestava pro třetí experiment je od 21. 8. 2026 k dispozici** — parametr `visionmap=<cesta.osm>`
řekne virtuálním kamerám, aby renderovaly z jiné mapy než z té navigační (`map=`). Vnucená chyba je
tak **v datech**, ne v parametru: [`OSM/SyntetickyKoridorPosunuty.osm`](../OSM/SyntetickyKoridorPosunuty.osm)
je kopie `SyntetickyKoridor.osm` s každým uzlem posunutým náhodně do 1 m a tabulkou posunů v hlavičce,
takže se dá z výsledku odečíst. Ve World pohledu je rozestup obou map vidět jako vrstva „Mapa (vize)".

```bash
ARBot.exe virtualhw=true mapcorr=true map=OSM/SyntetickyKoridor.osm visionmap=OSM/SyntetickyKoridorPosunuty.osm
```

> **Pozor u tohoto experimentu:** posun uzlů je **náhodný per uzel**, ne tuhá translace celé mapy.
> `MapCorrelator` hledá jedno 3-DOF `(dx, dy, φ)` na celý grid, takže při náhodných posunech nemá
> ke konvergenci jednu správnou odpověď — dostane vážený kompromis podle toho, které úseky má právě
> v gridu. Pro *tuhý* posun (kde se dá předpověď `d` → vnucený posun ověřit přímo) je potřeba mapa
> posunutá **jako celek**; posunuté uzly zkoušejí spíš robustnost proti deformaci mapy.

**Proč od druhé korekce nic:** **gating**. Korelátor hlásí σ ≈ 0,10 m; první korekce prošla, protože
`P` bylo velké, ale **tím ho sama stáhla** na ~σ². Od té chvíle je `S = P + R ≈ 2σ²` a tvrzený posun
0,28 m dá NIS ≈ 3,5–3,6 proti prahu χ²(1; 0,95) = 3,84. Je to strukturální past: **sebejistý
korelátor tvrdící velkou chybu si ji sám zamkne.** Čím větší chybu najde, tím spolehlivěji ji gate
zamítne.

#### Při `GateMode.Reject` se velký posun absorbovat NEDÁ — výpočet

Namítalo se (správně), že stav filtrovaný EKF nemusí skákat: začne na nule a poroste postupně, jak
se odchylka měří. Postupnost ale není vlastnost toho, že je to „v EKF" — je to vlastnost `P` na
startu, a ta dvě podmínky si **protiřečí**. Pro skutečný posun 0,8 m a σ korelace 0,105 m
(`R ≈ 0,011`):

| požadavek | podmínka | vyjde |
|---|---|---|
| neuskočit nad toleranci `PoseJumpDetector` 0,5 m | `K = P/(P+R) < 0,625` | **σ < 0,135 m** |
| projít gatingem (`NIS < 3,84`) | `S = P + R > 0,167` | **σ > 0,395 m** |

**Žádná hodnota nesplní obojí.** Posun 0,8 m se buď zamítne, nebo uskočí — postupně nikdy. To
vysvětluje naměřené „67 poslaných korekcí, stav zareagoval 3×" lépe než hypotéza o zamčení `P`:
není to nastavení, je to struktura.

> **Kandidát na řešení už v kódu je: `GateMode.Soft`** (`R' = R × NIS/prah`) — odlehlé měření se jen
> málo zváží, **nikdy nevypne**, a komentář u něj přímo říká „filtr se z dlouheho vypadku vzdy
> vzpamatuje". To je doslova ta postupná absorpce. Korelační měření jsou dnes na `Reject` (výchozí
> u `AxisOffsetMeasurement` i `HeadingMeasurement`).
>
> **Není to zdarma:** `Reject` byl vědomá volba a je v seznamu bezpečnostních pojistek („jeden
> výstřel robota neposune"). `Soft` pustí i špatné korelace, jen potlačené. Je to výměna rizik.

> **⚠️ Potvrdit to ze záznamu nelze** — chybí NIS a příznak přijetí. `MeasurementDiagMsg` přitom nese
> přesně `Source`, `Z`, `DiagR`, `Nis`, `Accepted`, ale **nikdo ji nepublikuje**: je to mrtvý DTO
> (`Diagnostics()` to drží jen v paměti). Dokud se nezapojí, zůstane „přijato vs. zamítnuto"
> u korekcí věcí odhadu. **Neopraveno.**

**Co je odsimulované / nutné ověřit na zařízení:**
- Napojení do `ARBotRuntime.WireRun` je **ověřené během nad virtuálním HW** (19. 8. 2026,
  `virtualhw=true map=OSM/HajeRovne.osm`, 40 s): korelátor se založil, běžel a poslal 69
  `MapCorrelationMsg`, všechny s `Reason = Ok`. **Na reálném HW se pořád nespouštěl.**
- **`Dx = Dy = 0` na správné póze nic nedokazuje** — pozor na to, snadno se to přečte jako důkaz.
  Ve virtuálním HW renderuje kamera z `engine.GetStateAt(t)` a occupancy grid se ukotvuje **touž**
  pózou, takže obsah gridu s mapou souhlasí vždycky. Nula je tedy **strukturální** a vyšla by
  i rozbitému korelátoru; ověřuje jen to, že sken najde vrchol uprostřed okna. Skutečný důkaz
  znamének a velikosti dá teprve **vnucená chyba pózy** (níž).
- **Pozor na cirkularitu simulace:** `korel skore` vychází ≈ 0,996, jenže virtuální kamera
  renderuje scénu **z téže OSM mapy**, proti které se koreluje (viz [virtual-hw.md](virtual-hw.md)).
  Vysoké skóre tedy potvrzuje geometrii a znaménka, **ne** kvalitu semantiky `LRoad` v reálu.
- **Bez cíle robot stojí.** *(Vyřešeno 22. 8. 2026 parametrem `goal=lat,lon`.)* Cíl šel zadat jen
  Ctrl+klikem ve world view, takže bezobslužný běh proměřil jen statickou scénu. Pro fázi 4 (σ proti
  realizovanému rozptylu, rozdělení NIS, duty cycle `korel os+` na zakřivených cestách) je pohyb
  nutný — teď už jde zadat z příkazové řádky.
- Telemetrické sloupce (`korel …`) autor **zkusil zobrazit 19. 8. 2026 a narazil na výjimku**:
  `MapCorrelationReason` je `: byte` (aby se do zprávy vešel na jeden bajt), ale sdílený helper
  `Enum<T,TEnum>` v `TelemetryColumns` předával `Enum.IsDefined` vždy `int`, což vyžaduje shodu
  s **podkladovým** typem výčtu → `ArgumentException`. Všechny starší výčtové sloupce
  (`GlobalNavStatus`, `LocalPlanStatus`, `GPSState.FixQuality`) mají standardní `int` podklad, takže
  ta past ležela v kódu nepovšimnutá a **žádná ze čtrnácti review ji nenašla** — odhalilo ji teprve
  spuštění. Opraveno přesunem převodu do `ARBot.Common/Telemetry/EnumPresentation.cs`, kde je
  pokrytý testy (`byte` i `int` výčet, neznámá hodnota, hodnota mimo podkladový typ). **Doplněno
  19. 8. 2026:** formátovací cesta je nově ověřená i nad reálnými daty — průchod skutečného registru
  `TelemetryColumns.All` přes celý záznam (64 sloupců × 4 457 řádků) proběhl bez výjimky. Ruční
  proklikání UI (řazení, filtr řádků, tooltipy) tím nahrazené **není**.
- Doba výpočtu jednoho cyklu korelace (`korel vypocet [ms]`) **změřena** na x64 — 126,5 ms průměr
  v Release, 696 ms v Debugu (tabulka „Naměřená doba cyklu" v sekci
  [Předpoklady a rizika](#předpoklady-a-rizika)). Na OrangePI měřená není. Reálný dopad korekce na
  jízdu měřený není; to je náplň fáze 4 a 5.

## Co to řeší a co ne

**Řeší:** systematickou chybu polohy a kurzu vůči mapě, dokud je robot na cestě, která v mapě je.

**Neřeší** (a nemá):
- Lokalizaci bez mapy (SLAM). Mapa je vstup, ne výstup.
- Situaci mimo mapovanou cestu. Tam korelátor **mlčí** (viz [Chování při nejistotě](#chování-při-nejistotě)).
- Chybu v mapě samotné. Když je OSM úsek posunutý nebo chybí, korelátor to pozná jen jako nízkou
  kvalitu shody — neumí rozhodnout, kdo z těch dvou se mýlí.
- Podélnou polohu na dlouhé přímé cestě bez odbočky. Tam je nepodmíněná a odhad to musí **přiznat**,
  ne si vymyslet (viz [Kovariance](#6-kovariance-z-hessiánu)).

## Klíčová rozhodnutí

Tři rozhodnutí, ze kterých vyplývá zbytek návrhu. Podrobněji v [decisions.md](decisions.md).

**Mapová pravda je celá síť, ne vybraná trasa.** Korelovat proti trase z `GlobalNavigator.Route` by
byla potvrzovací zaujatost: kdyby robot reálně odbočil jinam, korelace by ho k původní trase
přilepila — tedy přesně naopak, než k čemu má sloužit. Korelátor **trasu vůbec nevidí** a
`GlobalNavigator` na něm nezávisí ani obráceně.

**3-DOF `(dx, dy, φ)` ve světových osách, s anizotropní kovariancí.** Původní úvaha byla omezit se na
příčný posun a kurz vůči ose cesty, protože podélná složka je na přímé cestě degenerovaná. To ale
zahazuje informaci: **odbočky a křižovatky jsou v semantice vidět** a podélnou symetrii lámou.
Správná odpověď tedy není podélnou složku vynechat, ale odhadnout ji a nechat kovarianci říct, jak
moc jí věřit. Vedlejší přínos: bez rámu cesty nepotřebuje korelátor žádnou referenční osu, takže
z návrhu vypadl celý pojem „rám cesty" a s ním i závislost na vybrané hraně.

**Do fúze jdou dvě skalární osová měření, ne `PositionMeasurement`.** `PositionMeasurement`
má `R` jen diagonální (v osách světa), takže anizotropní kovarianci otočenou do
rámce cesty tam nedostaneš. Skalární měření podél vlastních os korelační plochy to řeší exaktně a
bez maticové `R`.

## Na čem to stojí (co už v repozitáři je)

| Co | Kde | K čemu |
|---|---|---|
| `OccupancyGrid`, kanál `LRoad` | [Occupancy/OccupancyGrid.cs](../Src/ARBot.Common/Occupancy/OccupancyGrid.cs) | robotí strana korelace; world-kotvený (ENU), takže se nemusí nic rotovat |
| `OccupancyGridMsg` (snapshot 500 ms) | `ARBot.Common/Logs` | vstup korelátoru; **je nahrávaný**, tedy ladění nad záznamy zdarma |
| `RoadScene.IsRoad(x, y)` | [Maps/OsmNav/Graph/RoadScene.cs](../Src/ARBot.Common/Maps/OsmNav/Graph/RoadScene.cs) | mapová strana: sjednocení kapslí kolem hran s interpolovanou šířkou, uniformní mřížka + CSR index |
| `RoadNetwork`, `Node.Width` | `Maps/OsmNav/Graph` | zdroj geometrie a šířek pro `RoadScene` |
| `AsyncFusionEngine.Enqueue` / `GetStateAt` / `Diagnostics` | [Fusion/AsyncFusionEngine.cs](../Src/ARBot.Common/Fusion/AsyncFusionEngine.cs) | šev do EKF, časově zarovnaná póza, NIS diagnostika |
| `HeadingMeasurement`, gating (`GateMode.Reject`) | [Fusion/Measurements.cs](../Src/ARBot.Common/Fusion/Measurements.cs), `Fusion/Gating.cs` | kurzová korekce a obrana proti výstřelům |
| `MessageProcessor` (`DropOldest`) | `ARBot.Common` | vlastní vlákno a fronta korelátoru |
| Graf řad v čase | [telemetry-view.md](telemetry-view.md) | `d`, `φ`, `S`, σ v čase bez nové práce v UI |

### Ze staré generace robotu

V repozitáři byly dvě předchozí implementace téhož nápadu (smazané 25. 9. 2026, jsou v historii gitu). Nová je nepoužívá, ale tvarovaly ji:

- `Navigations/MapCorelator.cs` — FFT fázová korelace
  rastr↔rastr s gaussovským okénkem, **jen translace**, a kovariance počítaná z korelační plochy.
  Ten poslední nápad nová verze přebírá; FFT ne, protože chceme i rotaci a hledáme v malém okně
  (přímé skenování je tam levnější a lépe se ladí).
- `Navigations/PathMapCorelator.cs` — point-to-line ICP
  (Kabsch) okrajů vozovky proti hranám mapy. Umí i rotaci, ale potřebuje extrahovat okrajové body
  a asociace a má lokální minima. Nová verze skóruje **shodu ploch**, což je z hustého gridu
  přirozenější a nepotřebuje asociace.

**Pozn. k pojmenování:** stará generace píše `Corelator` (překlep), nová je `Correlator`. Ať se to
nepletlo, staré soubory se nepřejmenovávají ani nemažou (pravidlo CLAUDE.md).

## Architektura

`MapCorrelator` je **vlastní `MessageProcessor`, který odebírá `OccupancyGridMsg`** — ne kód uvnitř
`LocalNavigator`.

```
CameraFrame ─► LocalNavigator ─► OccupancyGridMsg ─► MapCorrelator ─► AxisOffsetMeasurement ×2
                  (grid)          (snapshot 500 ms)      │            HeadingMeasurement
                                                         │                    │
                                                         ▼                    ▼
                                                  MapCorrelationMsg    AsyncFusionEngine
                                                  (telemetrie, UI)
```

Proč zvenčí, přes snapshot:

- **Nekrade čas plánovači.** Tik `LocalNavigator` smí trvat 15 ms; korelace by se do něj nevešla.
- **Žádné zamykání gridu**, žádné sdílené vlákno. Snapshot je už v lokálním pořadí, takže korelátor
  neřeší kruhový buffer.
- **Zpráva je nahrávaná** ⇒ korelátor jde ladit a měřit nad záznamy reálných jízd bez opakovaného
  běhu vize. Pro kalibraci `α`, prahů a σ je to rozhodující.
- 1–2 Hz je pro korekci lokalizace dost; snapshot se emituje každých 500 ms.

Zpoždění snapshotu nevadí: měření je timestampované a fúze má historii (`GetStateAt`,
`historyWindow`) — musí být delší než perioda snapshotu.

Nová složka `ARBot.Common/Localization/`:

| Typ | Odpovědnost |
|---|---|
| `MapCorrelator : MessageProcessor` | cyklus: póza → rastr → důkazy → skenování → měření + zpráva |
| `MapCorrelatorConfig`, `ScanLevel` | prahy, rozsahy, úrovně skenování, kalibrační konstanty (`Validate()`) |
| `RoadRaster` | rastr `IsRoad` zarovnaný s gridem (bitové pole + převod souřadnic) |
| `EvidenceCloud` | důkazní buňky `(x, y, w)` vytažené z kanálu `LRoad` |
| `CorrelationScorer`, `ScanResult` | skóre jednoho kandidáta a hrubě-jemný sken |
| `CorrelationCovariance` | σ ze zakřivení skóre; dvě větve podle definitnosti `−H` |
| `MapCorrelationResult`, `MapCorrelationReason` | `(dx, dy, φ)`, `S`, σ, pravidla poslat/mlčet, `ToLogMessage()` |

Mimo `Localization` vznikne ještě `Occupancy/PoseJumpDetector` (pojistka popsaná v
[Zpětná vazba na grid](#zpětná-vazba-na-grid)) a `Fusion/AxisOffsetMeasurement`.

Směr závislostí: `Localization` → `Occupancy` (jen `OccupancyGridMsg`), `Maps/OsmNav`, `Fusion`.
Doménově na `Localization` nezávisí nikdo; jedinou výjimkou je registr telemetrických sloupců
(`Src/ARBot/Telemetry/TelemetryColumns.cs`), který si z něj bere výčet `MapCorrelationReason`, aby
uměl vypsat jméno hodnoty — stejně jako to dělá u `GlobalNavStatus`.

### `RoadScene` a jeho místo

`RoadScene` vzniklo pro virtuální kameru a leží v `Vision/Synthetic`. Teď má druhého, nezávislého
konzumenta a „lokalizace závisí na `Vision.Synthetic`" je špatná zpráva o architektuře. Součástí
práce je proto **přesun** do `Maps/OsmNav/Graph/` (mechanická změna namespace; `RoadSceneTests` už
existují a přesun potvrdí). Nic dalšího se na něm nemění.

## Algoritmus

Značení: póza z fúze je `p̂ = (x̂, ŷ)`, `θ̂`. Kandidátní transformace `(dx, dy, φ)` otočí celý oblak
důkazů **kolem robota** a posune ho:

```
q' = R(φ)·(q − p̂) + p̂ + (dx, dy)
```

Výklad nalezeného maxima: skutečná poloha je `p̂ + (dx*, dy*)`, skutečný kurz `θ̂ + φ*`.

### 1. Póza

`engine.GetStateAt(msg.TimeStamp)`. Když vrátí `null` (snapshot starší než okno historie), snímek se
**zahodí** — korelovat proti špatné póze je horší než nekorelovat. Toto je jediný prior: hledá se
lokálně v okně kolem `p̂`.

### 2. Rastr mapy

`IsRoad` se jednou za cyklus vyhodnotí do bitového pole zarovnaného s gridem a rozšířeného o
`MapRasterMarginM` na každou stranu — ale ten je jen **dolní hranicí**. Skutečná marže se dopočítá
z geometrie gridu, protože kandidát cloud nejen posouvá, ale i **otáčí** kolem robotu, a kovariance
navíc sonduje o `HessianStepM` dál za maximem:

```
marže ≥ SearchRangeM + HessianStepM + polodiagonála · sin(polovina okna kurzu)
```

Rotační člen se dřív neuvažoval a chyběl (zjištěno finální review 2026-08-19): při 8° a polodiagonále
gridu ~9,05 m se rohová buňka posune o ~1,26 m, což s 2,4 m posunu dá 3,66 m proti tehdejší marži
3,0 m. Důkazy mimo rastr se zahazují z čitatele **i** jmenovatele, a u extrémních kandidátů jsou to
převážně buňky **nesouhlasné** — jejich zahození proto skóre takových kandidátů **nadhodnocuje**, tedy
chyba v nesprávném směru. Testovací konfigurace tomu unikala o pár centimetrů, proto to žádný test
nechytil.

Pro produkční grid (256 buněk po 5 cm, ±8°) vyjde marže 3,96 m, tedy rastr 416 × 416 ≈ 173 k dotazů.
Pak je každý dotaz kandidáta index do pole, ne prostorový dotaz.

**Pozor — ten vzorec je hranice pro úroveň 0, ne skutečně nejhorší případ** (zjištěno při re-review).
Úrovně se re-centrují na maximum té předchozí, takže maximální výchylka kandidáta je **součet**
polovin oken (2,4 + 0,4 + 0,1 = 2,9 m) a maximální |φ| je 8 + 2 + 0,5 = 10,5°, plus 2° sondy
Hessiánu. Skutečná potřeba je pro produkční grid asi **5,06 m** proti použitým 4,0 m. Původní
zkreslení je tím výrazně zmenšené, ne odstraněné — a je to vedeno
v [Otevřených úkolech](#otevřené-úkoly), ne opraveno na poslední chvíli.

Rastr **není** volitelná optimalizace: s 2D translací a rotací je kandidátů řádově stovky a bez
rastru by to bylo milióny prostorových dotazů na cyklus.

Bod `q'` obecně nepadne do středu buňky; bere se nejbližší (při 5 cm je to pod rozlišením gridu).

### 3. Důkazní seznam

Průchod gridem, buňky s `|LRoad| ≥ EvidenceThreshold` se uloží jako `(x, y, w)`, kde `w = LRoad`:
**kladné = „mimo cestu", záporné = „cesta"** (konvence gridu: log-odds neprůjezdnosti). Kanál `Occ`
se **neúčastní** — jsou v něm věci, které v mapě nejsou (parkující auta, chodci, stromy), a ty by
odhad systematicky tlačily stranou.

Typicky jednotky tisíc buněk místo 65 536, takže cena skenování klesne o řád.

### 4. Skenování `(dx, dy, φ)`

Hrubě → jemně, na hrubé úrovni s podvzorkovanými důkazy:

| úroveň | krok posunu | krok kurzu | okno posunu | okno kurzu | důkazy | kandidátů |
|---|---|---|---|---|---|---|
| 0 | 0,4 m | 4° | ±2,5 m | ±8° | každý 4. | ~845 |
| 1 | 0,1 m | 1° | ±0,4 m | ±2° | všechny | ~405 |
| 2 | 0,05 m | 0,5° | ±0,1 m | ±0,5° | všechny | ~75 |

Každá úroveň hledá v okně kolem maxima z předchozí. Okno úrovně 0 je ±2,5 m schválně **menší než
typický rozestup souběžných cest** — je to první obrana proti přeskočení na vedlejší cestu.

**Remíza se rozhoduje ve prospěch STŘEDU okna** (doplněno 2026-08-19 po integračním testu). Na ploché
části skóre je remíza běžná — posun **podél** přímé cesty nezmění nic, co robot vidí, takže desítky
kandidátů mají skóre přesně stejné. Naivní „první vyhrává" pak vrátilo **okraj okna**: maximum se
přilepilo na `dx = −2,4 m` a korelátor sám sebe zamítl jako `OffsetTooLarge`. Správné pravidlo je
vzít kandidáta **nejblíž středu okna** (vzdálenost se měří v *krocích*, tedy bez jednotek, aby se
posun a kurz daly porovnat): když data nedávají důvod jednu z remízových možností preferovat, správná
odpověď je „neopravuj" — priorem je současný odhad pózy. Protože každá úroveň se re-centruje na
vítěze předchozí, preference se přenáší tranzitivně k nulové korekci.

**Konkurent se vzorkuje jemným krokem, ale hrubým stride.** Krok se bere z **nejjemnější** úrovně:
konkurent je úzký vrchol široký asi jako cesta, takže hrubý krok ho umí přeskočit (naměřeno: při
kroku 0,4 m se vzorkovalo 1,0 / 1,4 / 1,8 m a rival na přesně 2,0 m se skóre 0,958 se minul, takže
se použilo 0,625). Stride ale **zůstává z nejhrubší** úrovně — musí odpovídat podvzorkování
skóre v maximu, proti kterému se konkurent porovnává, jinak jsou to nesouměřitelná čísla. **Referenční
hodnotou je `CoarseStrideScoreAtPeak`** — skóre s hrubým stride vyhodnocené v JEMNÉM maximu, ne
`CoarsePeakScore` (maximum na hrubé mřížce). Ta se kvantizací o 0,4 m měří v jiném bodě, takže práh
vycházel systematicky mírnější: naměřeno 0,8583 místo zamýšlených 0,9000. Opraveno po finální review.

### 5. Skóre

```
mᵢ = −1  když rastr říká „cesta",  +1  jinak
S(dx, dy, φ) = Σ wᵢ·mᵢ / Σ|wᵢ|            ∈ ⟨−1, 1⟩
```

Maximalizuje se `S`. Normalizace dělá skóre **porovnatelné mezi cykly**, takže `S` slouží zároveň
jako **metrika kvality** — druhá se nevymýšlí. `S = 1` je dokonalá shoda, `S ≈ 0` „grid a mapa
o sobě nic neříkají", `S < 0` „shoda naopak" (typicky robot mimo mapovanou cestu).

### 6. Kovariance z Hessiánu

Okolo nalezeného maxima se nafituje 3D paraboloid a

```
C = −α · H⁻¹        H = Hessián S v maximu (3×3)
```

`α` je kalibrační konstanta (`S` není log-věrohodnost, takže zakřivení má správný *tvar*, ale ne
absolutní škálu) — ladí se nad záznamy. Z `C`:

- **Translační blok 2×2 → vlastní rozklad** → dvě ortogonální osy `û₁, û₂` a jejich σ. Na přímé
  cestě vyjde jedna σ malá (napříč) a druhá obrovská (podél) **samo**; u odbočky se sevřou obě.
  Nic se nedetekuje ani nepřepíná — anizotropie je naměřená, ne dekretovaná.
- **Marginální σ pro `φ`** z odpovídajícího prvku `C`, takže vazba `φ` ↔ translace je zohledněná.

**Singulární `H` je na přímé cestě NORMÁLNÍ STAV, ne chyba** (zjištěno 2026-08-19 při implementaci).
Posun podél přímé cesty nemění nic, co robot vidí, takže podélná druhá derivace vyjde **přesně
nula** — `−H` je pak jen semidefinitní a nedá se invertovat. To nesmí zahodit celý výsledek: příčná
složka je určená dál a je to hlavní výstup celé funkce. Proto se počítá dvěma cestami:

| Cholesky `−H` | Postup |
|---|---|
| **projde** | `C = α·(−H)⁻¹`, vlastní rozklad translačního bloku `C` |
| **spadne** | vlastní rozklad translačního bloku `−H` **přímo**, `σ = √(α/λ)`; plochý směr → `+∞` |

**σ jsou MARGINÁLNÍ v obou cestách.** Naivní varianta brala σ přímo z bloků `−H`, tedy **podmíněné**
σ. Protože Schurův doplněk je `⪯ A_tt`, jsou podmíněné σ systematicky **menší** než marginální —
a příliš malá σ je nebezpečná: fúze by korelátoru věřila víc, než si zaslouží. Navíc by σ při
přepnutí větve skočila. Řeší se Schurovým doplňkem v obou směrech (u kurzu s **pseudo**inverzí, aby
se plochý směr vynechal místo dělení nulou).

Prahy „plocho" jsou dva, **každý ve svých jednotkách** — `α / SigmaCeilingM²` pro translaci
[skóre/m²] a `α / SigmaCeilingHeadingRad²` pro kurz [skóre/rad²]. Míchat je nelze: při výchozích
hodnotách se liší 3283×.

Na σ platí dolní hranice (`SigmaFloor*`). Nekonečná σ je **legitimní hodnota**, ne chyba: zahodí ji
strop `SigmaCeilingM` a `MapCorrelationMsg` ji přenese i do záznamu.

**σ závisí i na kroku derivace, ne jen na `α`.** Skóre je „tent" (viz [otevřený úkol](#otevřené-úkoly)),
takže zakřivení je `≈ 1/h` a `σ ≈ √h`. Absolutní škála je dána dvojicí (`α`, `HessianStepM`) a ladí
se **spolu**; změna kroku přepočítá všechny σ. Relativní anizotropie na kroku nezávisí.

`NoPeak` je vyhrazený pro **skutečnou** degeneraci translačního bloku: žádné zakřivení v žádném
směru, nebo zakřivení obrácené na špatnou stranu (sedlo, minimum). Plochý směr sám `NoPeak` nedává.
Špatné zakřivení kurzu zahodí jen korekci kurzu, ne celý výsledek.

### 7. Přijetí, nebo mlčení

Cyklus **neposílá nic**, když (v tomto pořadí — pořadí je součást kontraktu a je testované):

| # | podmínka | proč |
|---|---|---|
| 1 | důkazů méně než `MinEvidenceCells` | příliš málo dat |
| 2 | `S < MinScore` | robot pravděpodobně není na mapované cestě |
| 3 | `‖(dx*, dy*)‖ > MaxOffsetM` | tolik se póza mýlit nemá; hlásí se ztráta lokalizace, ale **neskáče se** |
| 4 | žádné použitelné maximum | plocha, sedlo, šum |
| 5 | konkurent **podél určené osy** výš než `CoarseStrideScoreAtPeak − AmbiguityMargin` | nejednoznačné (souběžná cesta) |

Pořadí odděluje „nemám data" od „mám data a nesouhlasí". Nejednoznačnost je **poslední schválně**:
konkurent se měří podél určené osy, a ta bez maxima neexistuje.

**Konkurent se měří PODÉL URČENÉ OSY, ne ve 2D** (opraveno 2026-08-19, našel integrační test).
Na přímé cestě je kandidát posunutý **podél** cesty skóre přesně stejný jako maximum — posun podél
přímé cesty nemění nic, co robot vidí. To ale **není nejednoznačnost**: je to tatáž odpověď posunutá
ve směru, který odhad už prohlásil za neznámý (nekonečná σ volné osy), a ta osa se do fúze beztak
neposílá. Původní 2D měření proto vyrábělo falešnou nejednoznačnost na **každé** přímé cestě
a potlačovalo i dobře určenou příčnou korekci — tedy hlavní výstup celé funkce, v její nejčastější
situaci. Konkurent posunutý podél **určené** osy je naopak nejednoznačnost skutečná: právě tak se
projeví souběžná cesta.


**Zbytková mezera, kterou tohle neřeší.** Hlídají se dva směry — určená osa a osa na ni kolmá.
Konkurent, který neleží ani v jednom (například jinak orientovaná cesta dosažitelná jen se
současnou změnou kurzu), zkontrolovaný **není**. Zbytek je ohraničený rozsahem hledání ±2,5 m,
takže nejde o tichou díru přes celou mapu, ale úplná odpověď to není — a před zapnutím korekcí
na robotu (fáze 3) by se to mělo aspoň proměřit nad záznamy.

Osa, jejíž σ přeroste `SigmaCeilingM`, se **vynechá samostatně** — typicky podélná na přímé cestě.
Stejně tak `φ`, když σ přeroste svůj strop. Cyklus tedy běžně pošle jen příčnou osu, a u odbočky
obě plus kurz.

Důvod mlčení jde do zprávy jako výčtový `Reason`, aby bylo v telemetrii vidět **proč** se
nekorigovalo. Které osy se poslaly, nesou tři samostatné příznaky — viz [Zpráva](#zpráva).

## Napojení na fúzi

Nové skalární měření v `Fusion/Measurements.cs`:

```
AxisOffsetMeasurement(û, value, σ, t, source)
    h(x) = û · p          H = [ûx, ûy, 0, 0, 0]          R = [σ²]
```

Korelátor pošle **dvě** — po vlastních osách translační kovariance, každou se svou σ. Je to exaktně
totéž jako otočená diagonální `R`, ale bez maticové `R` (kterou EKF dnes neumí) a bez „obrovské
sigmy" jako triku: podélná σ je velká **naměřeně**. Kurz jde přes existující `HeadingMeasurement`
(`θ̂ + φ*`), reziduum už umí zabalit do ±π.

`Source` = `"MapCorr"`, ať jsou v `Diagnostics()` a v telemetrii korekce rozpoznatelné.

### Tvrdý gate byl vada: zahazoval právě to, co je potřeba (25. 8. 2026)

Nejdůležitější nález z prvního měření korekcí naostro. Scéna: **mapa vidění = mapa jízdy** (žádná lež
v mapě) a **skutečný drift** (`wheelslip=1.03,0.97 imubias=3,0.2`), tedy je co opravovat. Dva běhy
na variantu, příčná chyba pózy proti ground truth:

| varianta | p50 | p90 |
|---|---|---|
| korekce vypnuté | 0,674 / 0,675 m | 1,179 / 1,180 m |
| **tvrdý gate (`Reject`)** | **0,847 / 0,816 m** | 1,663 / 1,630 m |
| **soft gate** | **0,589 / 0,636 m** | 1,366 / 1,443 m |

**Tvrdý gate dělal výsledek horší, než když se nekorigovalo vůbec.** Zamítal **41,7 / 45,8 %** korekcí
(NIS p50 3,6, p90 až 124, max 200).

**Proč to škodí, a proč to není vada korelátoru.** Ověřeno zvlášť: korelátor tu chybu pózy hlásí
**správně** — po odečtení vlastní chyby fúze je jeho vlastní chyba 0,02–0,06 m a `sd(z) = 0,74`, tedy
σ je poctivá. Innovace je velká proto, že **chyba pózy je velká**, ne proto, že by se korelátor mýlil.
Tvrdý gate ale zahazuje podle velikosti innovace, takže vyhodí **právě ty velké korekce, které jsou
potřeba**, a co projde, je vybrané podle toho, že už souhlasí. Výsledkem je zaujatý podvzorek — horší
než nekorigovat.

`GateMode.Soft` (`R' = R × NIS/práh`) odlehlé měření jen málo zváží, nikdy nevypne. To je přesně to,
co [Napojení na fúzi](#napojení-na-fúzi) navrhovalo už u rozvahy o přímé korekci: nesouhlas je
**přechodný**, takže stačí jím projít. **Od 25. 8. 2026 je to výchozí stav**; `mapcorrgate=reject`
vrátí tvrdý gate pro A/B.

> ⚠️ **Cena, kterou je vidět hned:** se Soft se nezahodí **nic** (0 % zamítnutých), takže gate už
> nechrání proti korelaci, která se skutečně mýlí — proti špatné mapě nebo špatné kalibraci kamer.
> Tím roste váha **podmínky 3** (strop na nesouhlas s GPS), a ta je pořád otevřená. GPS to
> nezastoupí, viz [měření níž](#změřeno-gps-jako-nezávislá-kontrola-nefunguje-25-8-2026).

**Zisk je ale malý** (6–13 % proti nekorigování) a zbytková chyba pořád ~0,6 m. Chyba kurzu zůstala
**3,0°** ve všech variantách, tedy přesně na vnuceném `imubias=3` — korekce kurzu je bezmocná (známá
vada) a ten kurzový bias drift **znovu vyrábí** rychleji, než ho příčná korekce stahuje. Dokud se
neopraví kurz, je strop toho, co může korelace na driftujícím robotu zachránit, nízký.

### Autorita korelátoru

- `GateMode.Soft` + `GateThreshold` — viz [měření výš](#tvrdý-gate-byl-vada-zahazoval-právě-to-co-je-potřeba-25-8-2026);
  tvrdý `Reject` dělal výsledek horší než nekorigovat.
- σ nastavená tak, aby oprava tekla **postupně** (jednotky cm za cyklus), ne skokem.
- Tvrdý strop `MaxOffsetM`: nad ním se nekoriguje vůbec. Skákat o metry je horší než přiznat, že
  nevíš.
- Dva přepínače: `mapcorr=` (počítat vůbec, default `false`) a `SendCorrections` (posílat do fúze).

### Přiznaná aproximace

Měření `z = û·(p̂ + d)` je spočtené **z** `p̂`, tedy z filtrovaného stavu — formálně jde o relativní
měření podané jako absolutní a filtr ho bere jako nezávislé. Inovace tím nezkreslená není:
`û·(p̂ + d) − û·p̂ = û·d`, tedy `p̂` se vykrátí a inovace je přesně naměřený posun. Nepřesné je
**účtování kovariance** — filtr bude o něco sebejistější, než mu patří. Standardní kompromis
u scan-matchingu proti známé mapě; obranou jsou dolní hranice σ a pomalá korekce, ne exaktní
korelační účetnictví.


### Časová korelace mezi cykly (druhá přiznaná aproximace)

Grid drží ~2,5 s historie, korelátor jede na 2 Hz. Po korekci tedy **asi pět cyklů za sebou** čte
grid, v němž jsou pořád buňky zapsané ještě *neopravenou* pózou. Každý z těch cyklů znovu naměří
odeznívající zbytek chyby, kterou už jednou opravil, a pošle ho do fúze **jako nezávislé měření**.

Dva důsledky: mírný překmit (geometrická řada, konverguje — nejde o divergenci) a kovariance, která
se zužuje **rychleji, než informace opravňuje**. Filtr si tedy věří o něco víc, než by měl, a to nad
rámec aproximace popsané výše. Zjištěno finální review 2026-08-19.

#### Změřeno a vyřešeno odstupem (25. 8. 2026)

Přístroj: autokorelace chybové posloupnosti v `ARBot.Analyze sigma`
([TimeCorrelationReport](../Src/ARBot.Analyze/TimeCorrelationReport.cs)). Měří se **slotovaně** podle
skutečného časového odstupu — přijaté cykly nejsou vzorkované rovnoměrně, takže naivní „posun
o index" by míchal lag 1,2 s s lagem 3 s.

| | běh 1 | běh 2 | běh 3 |
|---|---|---|---|
| perioda cyklu | 1,17 s | 1,56 s | 1,66 s |
| ρ(1) | 0,664 | 0,441 | 0,501 |
| ρ(2) | 0,058 | −0,137 | −0,329 |
| činitel nadsazení `1+2Σρ` | 2,44 | 1,88 | 2,00 |
| **dekorelační čas** | **2,85 s** | **2,93 s** | **3,31 s** |

**Že je to fyzikální konstanta, a ne artefakt vzorkování**, ukázaly tytéž tři běhy: periody se lišily
o 42 % (korelátor je výpočtově vázaný, takže perioda závisí na rychlosti stroje), a dekorelační čas
přesto vyšel týž. Sedí na paměť gridu ~2,5 s — tedy přesně ten mechanismus, který sekce výše
předpovídala.

**Léčba: `MinPeriod` 400 ms → 3 s** (rozhodnutí 25. 8. 2026, viz [decisions.md](decisions.md)).
Každé měření je pak nezávislé **konstrukcí**, ne opravným součinitelem. Ověřeno dvěma běhy:

| | před | po |
|---|---|---|
| perioda | 1,17–1,66 s | 3,39 s |
| ρ(1) | **+0,44 až +0,66** | **−0,23 / −0,29** |
| činitel nadsazení | 1,88–2,44 | **1,00 / 1,00** |
| cyklů za 45 s | 28–34 | 12–13 |

> **Druhý, nezávislý důvod pro tentýž odstup.** Jeden cyklus stojí **1,31 s** (medián, oblak 45 000
> buněk) — tedy **celé jádro**, ne „čtvrt jádra", jak se do té doby věřilo (starší odhad 126 ms je
> o řádek mimo). Při odstupu 3 s klesne zátěž na ~40 %. A hlavně: bez tohoto odstupu byla **frekvence
> měření dána rychlostí CPU**, takže na rychlejším stroji by fúze byla *víc* přesvědčená o tomtéž.
> Ta 400ms hranice byla přitom v praxi **mrtvá** — cyklus trvá 1,3 s, takže se nikdy neuplatnila.

#### Past v samotném měřidle: chyba fúze účtovaná korelátoru

Při tomhle měření se našla **vada přístroje, která posunula všechna dosavadní čísla poctivosti σ.**
Korelátor hlásí posun proti **odhadu** pózy („skutečná poloha = odhad + `d`"), takže správná odpověď
proti tuze posunuté mapě **není** konstantní posun mapy, ale

```
d_očekávané = (−posun mapy) + (pravda − odhad)
```

Druhý člen v měřidle chyběl, takže **vlastní chyba fúze se účtovala korelátoru**. A není malá:
podél těsné osy p50 **0,105 m**, max 0,61 m (běh s `mapcorrsend=false`, tedy nekorigovaná fúze).
Po jejím odečtení, tři běhy:

| | surově | po odečtení chyby fúze |
|---|---|---|
| systematický posun | 0,1912 / 0,1917 / 0,1911 m | **0,018 / 0,025 / 0,024 m** |
| poměr skutečný/hlášený | 1,43× / 1,41× / 1,39× | 1,03× / 1,10× / 1,17× |

Ta reprodukovatelnost na čtyři desetinná místa (0,1911–0,1917) je sama vodítkem: je to **systematický
jev pipeline, ne šum korelátoru**. Dvě dosud vedené vady tím **padají**:

- **„σ je 1,28–1,43× optimistická"** — z toho zbylo po odečtení chyby fúze ~1,03–1,17×, a přísnější
  test níž říká, že je σ naopak mírně **konzervativní**.
- **„systematické vychýlení +0,10 m"** (otevřený úkol č. 3) — bylo to vychýlení **fúze**, které
  korelátor hlásil **správně**. Zbytek je 0,012–0,025 m, tedy pod krokem nejjemnější úrovně
  skenování (0,05 m).

> **Přísnější metrika: normovaná chyba `z = chyba / σ TOHO cyklu`.** Porovnávat souhrnný rozptyl
> s *mediánem* σ míchá hrušky s jabky — σ se cyklus od cyklu mění (0,095 až 0,296 m) a velké chyby
> padají právě na cykly s velkou σ. U poctivé σ má `z` rozptyl 1. Naměřeno **sd(z) = 0,78–0,87**
> po zavedení odstupu 3 s (před ním 0,73–0,75, což bylo navíc korelací sražené dolů). Tedy σ je
> asi o **15 % větší, než by musela být** — konzervativní směr.

#### Póza cestuje ve zprávě (verze 5) — a stará aproximace lhala o milimetry

Dohledávat odhad pózy podle razítka byla ta past. Léčba je stejná jako u
[RoadCorridorMsg](../Src/ARBot.Common/Logs/RoadCorridorMsg.cs): **póza, proti které se korelovalo,
cestuje ve zprávě** (`MapCorrelationMsg.PoseX/PoseY/PoseTheta` + `HasPose`, verze 5). Bez ní je
`Dx`/`Dy` neinterpretovatelné — je to posun proti *té* póze, takže nenulová hodnota může být stejně
dobře chyba pózy, kterou korelátor **správně našel**.

Kolik ta dřívější aproximace stála, jde teď změřit přímo (report tiskne rozdíl): **p50 0,000–0,004 m,
max 0,035 m**. Byla tedy v pořádku — závěry výše platí beze změny. Tři běhy s exaktní pózou:

| | běh A | běh B | běh C |
|---|---|---|---|
| systematický posun po odečtení | 0,0070 m | 0,0227 m | 0,0067 m |
| poměr skutečný/hlášený | 1,04× | 1,26× | 1,16× |
| **sd(z)** | **0,70** | **0,86** | **0,81** |
| činitel nadsazení informace | 1,00 | 1,00 | 1,00 |

#### σ je asi 1,25× konzervativní — vědomě neopraveno

Přes pět běhů s odstupem 3 s vychází **sd(z) = 0,70–0,87, průměr ~0,80**, tedy σ je asi **1,25×
větší, než by musela být**. Formálně by se to spravilo vynásobením `Alpha` hodnotou 0,80² ≈ 0,64.
**Neděláme to**, a to ze tří důvodů:

- Zmenšit σ znamená **zvětšit autoritu** korelátoru proti GPS — a přesně tu autoritu ty tři podmínky
  gatují. Utahovat ji těsně před „pustit naostro" je opačný směr, než jakým se sem šlo.
- `|z| > 2` vyšlo u 0–8 % cyklů, tedy kolem očekávaných 5 %. **Chvosty jsou v pořádku**, i když je
  jádro rozdělení užší — σ tedy není hrubě mimo, jen mírně velkorysá.
- Je to změřené na **jedné scéně** (syntetická rovná, bez stínů a kaluží) a `n = 12–13` na běh, tedy
  sd(z) má vzorkovací chybu ~9 % i po sloučení běhů.

**Podmínka č. 1 („honestní σ") je tím splněná** — v konzervativním směru a se správně účtovaným
slučováním. Co dál gatuje pustit korekce naostro, jsou podmínky 2 a 3 (rychlostní limit, strop na
nesouhlas s GPS).

### Chybná kalibrace kamer: bias, který systém integruje

**Nejhorší případ té časové korelace** (zjištěno 20. 8. 2026 při rozvaze nad dnešním měřením).
Chyba extrinsiky kamer (`Profile.Left/RightCameraTransform`) posune celý bodový oblak, tedy i grid,
proti skutečnosti. Korelátor to naměří jako chybu pózy — a protože ta chyba **není odeznívající, ale
dokonale korelovaná napříč všemi cykly**, zatímco filtr měření bere jako nezávislá, efektivní σ klesá
jako `σ/√N` a bias **vyhraje vahou počtu**. Výsledek není šum kolem pravdy, ale **posunutá póza
držená s falešnou jistotou**.

Kamery jsou v montáži 0,52 m nad zemí, yaw ±29°, pitch ~−20°. Dopad chyby 1° na **vodorovnou** polohu:

| chyba montáže | dopad |
|---|---|
| **yaw 1°** | bod ve vzdálenosti *L* se posune příčně o *L·ε* → při dohledu 3–6 m **5–10 cm** |
| **translace** (poloha kamery na robotu) | **1:1**, přímý konstantní bias |
| **pitch / roll 1°** | jen ~`h·δ` = **9 mm** — hloubka se *měří*, takže rotací skutečných 3D bodů se vodorovná složka posune málo |

Pitch a roll jsou tedy pro *polohu* méně kritické, než by se čekalo. Mění ale **klasifikaci**
(vzdálená zem se zdánlivě zvedne nebo klesne), takže posouvají zdánlivé okraje cesty — to se
kvantifikuje horší a tady kvantifikované není.

> **Rozhodující srovnání:** příčnou chybu korelátor nachází s přesností **5 mm** (naměřeno vnucenou
> chybou 19. 8. 2026). Yaw kalibrovaný na 1° zavádí **5–10 cm**, tedy **o řádek víc než vlastní šum
> korelátoru**. Ta pětimilimetrová přesnost je proto bezcenná, pokud extrinsika není dobrá na
> **desetiny stupně**. Kalibrace není nice-to-have, je to předpoklad s odvozeným požadavkem — a je to
> pravděpodobně **dominantní chybový člen celé úlohy**, ne šum korelace.

**Padá to do téhož koše** jako posunutá mapa a bias GPS: tři různí přispěvatelé, jeden pozorovatelný
jev, z jednoho měření neoddělitelní. Potvrzuje to zásadu „neatribuovat, ohraničit" — **strop na
nesouhlas s GPS** (podmínka 3 v [Otevřených úkolech](#otevřené-úkoly)) chytá i tohle, takže dělá
dvojí službu.

> **Rozlišovací znak, který jde změřit hned:** bias z montáže je vázaný na **tělo** robota, takže se
> s kurzem **otáčí**; posun mapy je vázaný na **svět**, takže se neotáčí. Stačí robota otočit nebo ho
> nechat projet smyčku a sledovat hlášený nesouhlas ve světových souřadnicích — rotuje-li s kurzem, je
> to kalibrace; stojí-li, je to mapa. Nepotřebuje to nic nového.

Je to nejsilnější jednotlivý argument pro to, aby se teď při zapnutých korekcích prioritně měřilo
rozdělení NIS pro `Source = "MapCorr"` — u konzistentního filtru s gatingem na 95 %
χ²(1) má být zamítnutých kolem 5 %; výrazně víc znamená příliš malou σ.

#### Změřeno: GPS jako nezávislá kontrola NEFUNGUJE (25. 8. 2026)

Tohle už není rozvaha, je to změřené. Běh proti **tuze posunuté** mapě (o 0,40 m na severu) se
zapnutými korekcemi — korelátor tedy dostal mapu, která lže, a udělal to, co má: **srovnal pózu
s tím, co vidí**. Dva běhy na variantu:

| | korekce vypnuté | korekce zapnuté |
|---|---|---|
| příčná chyba pózy p50 | 0,098 / 0,098 m | **0,364 / 0,370 m** |
| GPS/position NIS p50 | 1,46 | 1,36 |
| GPS/position zamítnuto | 0 z 210 | 0 z 210 |

Póza se odtáhla **o velikost lži v mapě** (0,37 ≈ 0,40 m) — a **GPS si toho vůbec nevšimla**: její
NIS se nezměnilo (p50 1,46 → 1,36, oboje přesně na mediánu χ²(2) = 1,386, tedy dokonale
konzistentní) a nezamítla ani jedno měření.

**Proč být nemohla:** naměřené σ z `DiagR` je **GPS 1,500 m proti MapCorr 0,088 m**. To je 17× v σ,
tedy **290× ve váze**, a hlavně: systematický odtah 0,37 m je **čtyřikrát menší než šum GPS**. Nemá
tedy jak se v NIS projevit. „Nezávislá kontrola" je slepá právě na té škále, na které korelace
pracuje.

> To je **měřený důkaz nutnosti podmínky 3** (strop na nesouhlas s GPS). Nestačí se opřít o gating:
> ten porovnává nesouhlas s **vlastní** σ měření, a GPS má σ tak velkou, že projde cokoli
> submetrového. Strop musí být na **kumulovaném** nesouhlasu, ne na jednotlivém měření.

**Pozor na výklad:** ten trojnásobek příčné chyby **není vada korelátoru**. V téhle scéně je mapa
vidění schválně posunutá, takže „srovnat pózu s mapou" *znamená* odejít od pravdy. Právě to je ale
ta pointa: **špatná mapa, špatná kalibrace kamer a špatná póza jsou z jednoho měření
nerozlišitelné** — a korelace vyhraje vahou počtu. Otázku „pomohly korekce?" proto nelze měřit nad
posunutou mapou; k tomu je potřeba `visionmap` = `map` a skutečný drift (`wheelslip=`, `imubias=`).

#### Rozklad posunu kurzu koridoru na kameru a mapu (24. 11. 2026)

M8 (fáze 2 [plan-ekf-chyby-senzoru.md](plan-ekf-chyby-senzoru.md), O4) našlo, že kurz koridoru má
proti směru posunu GPS polohy společný posun −0,6 až +3,3° na jízdu. Rozklad ho dělí na chybu
směru hran a chybu azimutu mapy, každou z jiné informace (`ARBot.Analyze rozkladkoridoru`, souhrn
`rozkladsouhrn`; 12 jízd 18. 9.–1. 10., současný profil koridoru). Návrh prošel kritikou a závěry
oponenturou proti surovým výstupům; níže jsou formulace, které oponentura připustila.

**Metoda:**
- *Chyba směru hrany, bez GPS a bez mapy.* Každá hrana nese směr φ a odstup d od robotu podél své
  levé normály. Při jízdě platí `dd/ds = sin φ` pro skutečný směr. Natočení kamery přímku otočí
  kolem kamery (1,6 cm před a 10 cm vedle počátku), takže d se změní o milimetry, kdežto φ o celou
  chybu. V oknech 8 m jízdy se porovná `∫ sin φ ds` s naměřenou změnou d:
  - bere se jen přímka kamery, která zprávu spustila (jméno snímku v indexu záznamu);
  - φ i d se čistí klouzavým mediánem, běh se dělí na skoku d (přechod na jiný rys);
  - dráha a kurz jsou z odometrické pózy přehrané fúze.
- *Zakřivení cesty* se tváří jako chyba kamery, protože proložená přímka je tečna ~3 m před robotem.
  Účinnou páku proto souhrn odhaduje z dat: 3,0 m vlevo, 2,7 m vpravo. Střed úsečky (~4,5 m) by ji
  přecenil a přebytek by se tvářil jako závislost na otáčení. Okna s otáčením nad 1 °/s se vyřazují.
- *Chyba azimutu mapy bez směru z kamery:* azimut úseku − (směr GPS tětivy průjezdu +
  `asin(Δd/Δs)` z odstupu hran). Kontrolou reference je táž věc s Dopplerem.
- Kontroly „chyba mapy z levé = z pravé hrany“ a „oboustranný = průměr stran“ jsou algebraické
  identity (φ se vykrátí), nic neověřují.
- Test se známou odpovědí (`--yawtest=1`, přímky levé kamery pootočené o 1° kolem kamery) posune
  odhad o 0,91–1,04° na 11 jízdách. Ověřuje ale jen aritmetiku oken, ne segmentaci ani proložení.

**Výsledky:**
- **Levá hrana má chybu směru závislou na vzdálenosti:** −1,2 °/m (90% CI −1,8 až −0,3; bootstrap
  přes jízdy).
  - Z velké části stojí na jedné jízdě se dvěma úseky (25. 9. `144658`, bez ní −0,5 °/m); pokles je
    ale vidět na 4 jízdách na 3 mapách, takže je nejspíš skutečný.
  - Natočení kamery to být nemůže, to na vzdálenosti nezávisí.
  - ❌ **Vada projekce levé kamery to není** (přehrání s opravenou projekcí 24. 11. 2026,
    `rozkladkoridoru --snimky`, viz [traversability-grid.md](traversability-grid.md)). Oprava je
    ověřená a závislost prohloubí (−1,33 → −1,78 °/m, bez jízdy 25. 9. `144658` −1,22 → −1,85), protože
    sama vada přidává kladnou. Zbývající kandidáti:
    - chyba hloubky levé D435 rostoucí s dosahem (posun disparity);
    - vlastní kalibrace levé jednotky;
    - segmentace nebo proložení na vzdálené hraně (robot drží vpravo, takže levá hrana je ta
      vzdálená: mediány jízd 0,6–2,7 m vlevo proti 0,8–1,7 m vpravo);
    - rozdíl scény za hranami.
  - Konstantní část levé po opravě závisí na referenční vzdálenosti (při 1,0 m −0,24°, tedy jako
    pravá −0,20°; při 1,5 m −1,1°), takže ji jako natočení kamery číst nejde.
  - U pravé hrany je závislost neurčená (+0,24 °/m, CI −0,4 až +1,0).
- **Konstantní část chyby směru** (při 1,5 m, bez zakřivení) obsahuje natočení kamery i konstantní
  posuny segmentace a projekce, takže čitelná je jen její **změna**:
  - před 29. 9. symetrická složka p50 −0,1° (jízdy −0,5 až +0,1);
  - od 29. 9. je při stejné vzdálenosti pravá hrana o 0,3–0,7° a levá o 1–2° níž. Data jsou ze tří
    jízd ze dvou dní, všechny v Modřanech, informativní jsou dvě.
  - Změna geometrie kamer je pravděpodobná (software ani trasa ji nevysvětlí). Jedno tuhé pootočení
    to ale není, protože posuny vlevo a vpravo se liší. Zdokumentovaná deformace držáků
    (`hw-naklon-robotu-od-29-9`) je sklopení, které přímky z hloubky neotáčí. Příčina otevřená.
- **Chyba azimutu mapy** (27 průjezdů s dobrou GPS referencí, 23 z nich na cestě v Modřanech):
  p50 −0,1°, robustní sd 0,5°. Na cestě v Modřanech je tedy v mezích ~0,5° nulová. Mezi jízdami
  před a po 29. 9. se opakuje na 5 ze 6 úseků do 0,5°. Rozlišení omezuje GPS (krátké tětivy 1–2°),
  chyba vázaná na ulici se tím vyloučit nedá. Ostatní cesty mají 1–3 průjezdy, nerozhodnuto.
- **Posun po jízdách:**
  - 1. 10. (+1,8°) je chyba směru hran, ne mapa (mapa +0,3°, s Dopplerem 0,0°). Jak se dělí mezi
    změnu montáže a vzdálenou levou hranu, nerozhodnuto;
  - Kolo4 (+3°) nejsou kamery; zbytek se mezi GPS referenci (Doppler − posun −1,7°) a mapu
    rozdělit nedá;
  - 25. 9. odpoledne je posun v mezích přesnosti.

**Co by otevřené body rozhodlo:**
- test se známou odpovědí na úrovni bodů (pootočit body `PathEdges` jedné kamery a proložit znovu);
- simulace s vneseným natočením virtuální kamery na mapě se zatáčkami;
- jízda podél jedné rovné hrany v několika odstupech oběma směry;
- přehrání s opraveným hlavním bodem levé kamery;
- přeměření po výměně držáků;
- nezávislý azimut dlouhých úseků (ortofoto ČÚZK).

### „Jednotky cm za cyklus" je naděje, ne vynucený invariant

Výše uvedené „σ nastavená tak, aby oprava tekla postupně" popisuje **záměr**, ne mechanismus.
`MaxOffsetM` omezuje **naměřený** posun, ne **aplikovaný** krok: při malé σ proti velkému `P` může
filtr aplikovat téměř celé dva metry v jednom updatu. Tvrdý limit na velikost korekce za cyklus
v návrhu **není** — viz [Otevřené úkoly](#otevřené-úkoly).

#### Změřeno: v běžném provozu žádné skoky nejsou (25. 8. 2026)

Přístroj `ARBot.Analyze corrections`. Měří **provozní logikou** (`PoseJumpDetector`), takže číslo
odpovídá tomu, kdy se opravdu zahodí grid. A/B, dva běhy na variantu, `MinPeriod = 3 s`:

| přetok pózy nad to, co vysvětlí rychlost | korekce vypnuté | korekce zapnuté |
|---|---|---|
| p50 | 0,000 m | 0,000 m |
| p90 | 0,016 m | 0,016 m |
| max | 0,780 m | 0,780 m |
| skoků podle `PoseJumpDetector` | 2 z 449 | 2 z 449 |

**Korekce nepřidávají nic.** Ten maximální přetok 0,780 m i oba „skoky" jsou v obou variantách
totožné, tedy to nejsou korekce — je to **usazování po startu** (`InitializePosition` nastavuje jen
X/Y, kurz jde od nuly). Podmínka 2 tedy **v tomto scénáři nemá naměřenou naléhavost**.

> ⚠️ **Co ten scénář ale netestuje:** velké `P`. GPS tady tepe každých ~200 ms se σ 1,5 m, takže
> kovariance nikdy nenaroste. Případ, kterého se návrh bál — malá σ korelace proti *velkému* `P`
> po dlouhém výpadku GPS — se v tomhle běhu vůbec nevyskytne. Podmínka 2 zůstává rozumnou
> pojistkou, jen **není podložená měřením**, dokud se neproměří běh bez GPS.

### Cirkularita: proč to není argument v kruhu

`LRoad` se zapisuje pózou platnou pro **ten** snímek ([LocalNavigator](../Src/ARBot.Common/Occupancy/LocalNavigator.cs)
si ji bere přes `GetStateAt` zvlášť pro každý snímek). Konstantní chyba pózy tedy posune **všechny**
důkazy stejně a korelace ji poctivě najde. Chyba, která se během akumulačního okna *mění*, důkazy
rozmaže — a to se projeví poklesem `S`, tedy tou samou metrikou kvality, která už v návrhu je.

## Zpětná vazba na grid

Korekce jde přes EKF, takže obsah gridu zapsaný starou pózou je vůči nové póze posunutý.

**Neresampluje se nic.** Grid má clamp ±5 a krátkou paměť (~2,5 s při 10 Hz) — to je právě ta
zabudovaná obrana proti nepřesné lokalizaci. Při korekcích v jednotkách cm za cyklus se to samo
vypere; resampling by naopak rozmazával.

⚠️ **Vypere se to jen v zorném poli kamer** (oprava 7. 10. 2026). „Krátká paměť" je přepis novým
pozorováním, časový rozpad grid nemá — buňky pod robotem, za ním a ve slepé zóně drží hodnotu, dokud
robot stojí. A řada malých korekcí pod tolerancí detektoru skoku (limit kroku `corridorslew=` je
tam drží záměrně) se sečte: 1. 10. 2026 (Track, `20261001-144638.rec`) posunulo 5–7 měření
koridoru pózu za 5–9 s o 1,5–1,9 m proti gridu ve světě a robot zůstal stát v krajnici zapsané
chvíli předtím (`RobotBlocked` 132 + 42 s). Léčba je lokální vrstva v odometrické soustavě
(`localframe=odom`, [occupancy-and-local-planning.md](occupancy-and-local-planning.md)).

Pojistka proti **skoku** patří do `LocalNavigator`, ne do korelátoru: ten už si pro každý snímek
bere `GetStateAt`, takže může porovnat pózu s předchozí a **když skočí víc, než vysvětlí rychlost,
zahodit grid** (`Clear()`). Lokální pravidlo bez nového drátu — a chrání nejen před korelátorem,
ale i před znovuzachycením GPS, které umí skočit o metry.

**Hlídá se posun i rotace** (rotace doplněna 19. 8. 2026 —
`Check(x, y, theta, v, omega, t)` proti `ToleranceM` a `ToleranceRad`, default 5°).

> **Opraveno tvrzení.** Do 19. 8. 2026 tu stálo, že „korekce kurzu grid nijak nepoškodí: je
> world-kotvený, jeho obsah se nerotuje". První část je pravda, závěr z ní ale neplatí — a právě
> z toho vada vznikla. Že se obsah **nerotuje**, je zdroj problému, ne jeho vyloučení: buňky
> zapsané starým kurzem zůstanou ležet tam, kde jsou, takže vůči zápisům s novým kurzem jsou
> posunuté o `R · dTheta`. Při dohledu ~6 m stačí 5°, aby ten posun překročil translační toleranci.
> Rotace tedy grid poškodí **víc** než posun stejné velikosti, ne méně.

## Chování při nejistotě

Když robot podle mapy není na žádné cestě (tráva, průjezd mezi budovami, úsek chybějící v OSM),
korelátor **mlčí** — `S` spadne pod `MinScore` a neposílá se nic. Žádná zvláštní detekce; použije se
ta samá metrika kvality.

Cena tohoto rozhodnutí: dlouhý úsek bez korekce se pozná jen z telemetrie, robot sám o tom stavu
nijak neuvažuje. Eskalace do stavu globální navigace („lokalizace nepodložená mapou") je vědomě
odložená — viz [Otevřené úkoly](#otevřené-úkoly).

## Konfigurace

`MapCorrelatorConfig` (výchozí hodnoty jsou **odhad k naladění nad záznamy**, ne měřená pravda):

| Parametr | Default | Význam |
|---|---|---|
| `SendCorrections` | `true` | posílat měření do fúze; **výpočet tím nevypneš** — na to je `mapcorr=false`. Z příkazové řádky `mapcorrsend=` |
| `EvidenceThreshold` | 0,4 | absolutní hodnota `LRoad`, od které buňka vstupuje do korelace |
| `MinScore` | 0,25 | pod tím korelátor mlčí |
| `AmbiguityMargin` | 0,10 | o kolik musí být maximum lepší než konkurent |
| `AmbiguitySeparationM` | 1,0 | od jaké vzdálenosti od maxima se konkurent hledá (začátek sweepu podél osy) |
| `MinEvidenceCells` | 400 | méně důkazů = nekoreluje se |
| `Alpha` | 0,05 | škála σ ze zakřivení (viz níž) |
| `HessianStepM` | 0,20 | krok numerické druhé derivace pro posun — **spolu s `α` určuje absolutní škálu σ** |
| `HessianStepHeadingRad` | 2° | totéž pro kurz |
| `SigmaFloorM` | 0,05 | dolní hranice σ posunu (rozlišení gridu) |
| `SigmaFloorHeadingRad` | 0,5° | dolní hranice σ kurzu |
| `SigmaCeilingM` | 5,0 | nad tím se osa nepošle |
| `SigmaCeilingHeadingRad` | 5,0° | nad tím se kurz nepošle |
| `MaxOffsetM` | 2,0 | nad tím se nekoriguje a hlásí se ztráta lokalizace |
| `MapRasterMarginM` | 4,0 | rozšíření rastru za hranu gridu (dolní hranice; skutečná marže se dopočítá z geometrie — viz níž) |
| `MeasurementSource` | `"MapCorr"` | jméno zdroje v `Diagnostics()` a v telemetrii |
| `MinPeriod` | 400 ms | ochrana proti zahlcení, kdyby snapshoty chodily hustěji |
| `Levels` | 3 úrovně | rozsahy a kroky skenování; `SearchRangeM` je z nich **derivovaná** (`Levels[0].HalfRangeM`), ne samostatný parametr |

**K `Alpha`:** výchozí 0,05 je zvolená tak, aby zakřivení `∂²S/∂d² = −1 m⁻²` dalo σ ≈ 0,22 m — tedy
u mělkého maxima nedůvěřivá korekce v řádu decimetrů. Není to odvozená hodnota (`S` není
log-věrohodnost), je to **startovní bod pro fázi 4**; ladí se porovnáním rozptylu `Dx`/`Dy`
v telemetrii proti σ, kterou korelátor hlásí.

## Zpráva

`MapCorrelationMsg` (vyrábí `MapCorrelationResult.ToLogMessage()` — konvence CLAUDE.md, doména si
vyrábí svou zprávu):

`TimeStamp` (čas snapshotu) · `Dx`, `Dy`, `Phi` · `Score`, `SecondBestScore` · `SigmaTight`,
`SigmaLoose`, `TightAxisAngle`, `SigmaPhi` · `EvidenceCells`, `Candidates` · `Emitted`,
`EmitTightAxis`, `EmitLooseAxis`, `EmitHeading`, `Reason` · `ProcessingMs` · `DroppedByFusion`
(verze 2). Konkurent se nese dvakrát: `SecondBestScore` podél určené osy a `SecondBestScoreLoose`
podél volné. `DroppedByFusion` je **zpětná vazba z fúze**, ne výsledek korelace — doplňuje ji
korelátor po odeslání (viz [Přístroje](#přístroje-verdikt-měření-a-zpětná-vazba-o-zahození)).

**Per-osové příznaky nesou vlastní informaci, nestačí souhrnné `Emitted`** (doplněno 2026-08-19 po
review). Normální stav na přímé cestě je „poslala se příčná korekce, podélná se vynechala kvůli
stropu σ" — a to je při `Reason = Ok` a `Emitted = true` k nerozeznání od „poslalo se všechno",
pokud se každá osa nehlásí zvlášť. Přesně tohle je otázka, kterou se telemetrie ptá při ladění
stropů nejčastěji.

V [telemetrickém pohledu](telemetry-view.md) to znamená sloupce a řady bez nové práce v UI: `Dx`,
`Dy`, `Phi`, `Score`, σ, `Reason`, trojice příznaků, oba konkurenty a `TightAxisAngle` v čase,
srovnané s pózou a stavem globální
navigace. Sloupec `korel os+` (podélná osa) by měl na přímé cestě být **vypnutý**; když svítí
trvale, něco předstírá podélnou jistotu.

## Předpoklady a rizika

**Podélná lokalizace stojí na tom, že se odbočka v `LRoad` vůbec objeví.** Otevřený úkol
z [occupancy-and-local-planning.md](occupancy-and-local-planning.md) — *„není okluzní pravidlo
`InShadow` příliš přísné?"*, které v měření zahodilo ~5 200 z ~12 000 barevných vzorků — tím
přestává být kosmetika a stává se **přímým limitem téhle funkce**. Příčná korekce na něm závisí
mnohem méně (na okraje cesty vedle robota kamera vidí), podélná hodně.

Další:

| Riziko | Dopad | Co s ním |
|---|---|---|
| Šířky cest v OSM jsou často odhad | příčný odhad vychýlený o polovinu chyby šířky | chyba je symetrická, takže osu cesty to neposune; hlídat v telemetrii |
| Souběžná cesta blíž než `SearchRangeM` | přeskočení na vedlejší cestu | omezené okno + `AmbiguityMargin` + gating; ve výsledku detekovatelné jako skok |
| Výkon na ARM (OrangePI) | korelace nestíhá 2 Hz | `DropOldest` frontou to degraduje bezpečně; pyramida rastru je nevyužitá páka — **viz naměřené hodnoty níž** |
| `α` naladěné na jednom prostředí | přecenění nebo nedocenění korekce jinde | σ hranice a `GateMode.Reject` drží dopad omezený |
| Mapa posunutá vůči GNSS rámci | systematická „korekce" všude stejná | korelátor to nepozná; vyloučit porovnáním záznamu s ortofotem |
| **Chybná kalibrace kamer (extrinsika)** | systematický bias, který **systém integruje** — viz níž | strop na nesouhlas s GPS; rozlišit od posunu mapy otočením robota |

### Naměřená doba cyklu (2026-08-19, x64, virtuální HW, ~22 000 důkazních buněk, 1 325 kandidátů)

| Build | `korel vypocet` průměr | max | zpracováno snapshotů |
|---|---|---|---|
| **Release** | **126,5 ms** | 169,9 ms | 69 ze 70 |
| Debug | 696,3 ms | 828,7 ms | 55 ze 70 (21 % zahozeno) |

Dvě věci z toho plynou. Za prvé **měřit se smí jen Release** — Debug je 5,5× pomalejší a sám o sobě
přeteče periodu snapshotu (500 ms), takže `DropOldest` začne zahazovat. Za druhé komentář u fronty
v `ARBotRuntime` odhaduje „na ARM 100–200 ms": jenže 126 ms je hodnota **z desktopového x64**, ne
z OrangePI. Odhad v komentáři je proto nejspíš optimistický o celý řád velikosti stroje — změřit
na zařízení (fáze 5) dřív, než se korekce zapnou. Náklad roste lineárně s `korel bunek`
(1 932 buněk → 72 ms, 22 000 → 696 ms v Debugu), takže pyramida rastru i `Stride` jsou reálné páky.

### Latence korekce proti oknu historie EKF

> **Čísla v této podsekci jsou z 19. 8. 2026, kdy bylo okno historie 1 s.** Od 20. 8. 2026 je
> `FusionConfig.HistoryWindow` **3 s**, takže absolutní rezervy níž už neplatí — mechanismus
> a poměr Debug/Release ano. Nová měření jsou v [Naměřeno 21. 8. 2026](#naměřeno-21-8-2026-debug-vs-release-nad-dvěma-záznamy).

Korekce se stempluje **časem snapshotu gridu** (`r.TimeStamp`), ne časem zařazení — fúze pracuje
podle času pořízení, takže je to správně. Znamená to ale, že do EKF dorazí stará o celou dobu cesty,
a `FusionConfig.HistoryWindow` byl tehdy **1 s**. `Prune()` posouvá `tBase` na „nejnovější měření − okno";
IMU jede ~75 Hz, takže nejnovější měření je prakticky *teď* a uzávěrka je skutečně 1 s od snapshotu.

Naměřeno z indexu záznamu (`ArrivalTicks − CaptureTicks`):

| build | `MapCorrelationMsg` p50 / p95 / max | nad 1 s | využití fronty |
|---|---|---|---|
| **Debug** | **1 427** / 1 714 / 1 807 ms | **51 z 55** | 696/500 = **1,39** |
| **Release** | 194 / 252 / 294 ms | 0 z 69 | 126/500 = 0,25 |

Rozpad v Release (p50 → max): snapshot gridu na `Stream` 88 → 177 ms, plus čekání ve frontě
a výpočet 122 → 195 ms, celkem 194 → 294 ms. Rezerva k oknu tedy ~3,4×.

> **⚠️ Zahození je dnes NEVIDITELNÉ.** `AsyncFusionEngine.Enqueue` starší měření zahodí
> (`if (m.TimeStamp <= tBase)`) a jen zaloguje `Debug.WriteLine` — což je `[Conditional("DEBUG")]`,
> takže v **Release neprojde nikam** a žádné počítadlo neexistuje. Telemetrie přitom dál hlásí
> `Reason = Ok` a `korel os-` svítí, takže by to vypadalo, že funkce jede, i kdyby fúze zahazovala
> všechno. Před měřením na OrangePI je potřeba to zviditelnit, jinak měření nic nerozliší.

**Proč je rozdíl Debug/Release tak velký** (změřeno izolovaně, tentýž snapshot, shodné skóre):
samotné `CorrelationScorer.Scan` trvá 523–583 ms v Debugu proti 118–131 ms v Release, tedy **4,3×**.
Je to vlastnost tvaru téhle práce, ne obecný poměr: horká smyčka `Score` udělá ~10–12 milionů
iterací za cyklus a v každé sáhne třikrát do pole přes property (`cloud.X/Y/W`) a zavolá
`raster.TryIsRoad`. V Release se to všechno **inlinuje**, lokály zůstanou v registrech a část
kontrol rozsahu zmizí; v Debugu (`DebuggableAttribute(DisableOptimizations)`) je z každého přístupu
skutečné volání a lokály se odkládají na zásobník, aby je debugger uměl zobrazit. Kód, který čas
tráví v několika velkých voláních (I/O, dekomprese obrazu), by se takhle nelišil.

**Latence se ale zhorší víc než výpočet** (7,4× proti 5,5×) — a tohle je ta důležitá část:
v Debugu cyklus (696 ms) **přeteče periodu snapshotu** (500 ms), takže využití je 1,39, fronta se
zasytí a každý snapshot čeká na předchozí. Naměřený rozdíl to potvrzuje: 228 (latence gridu)
+ 696 (výpočet) = 924 ms, skutečnost 1 427 ms — chybějících ~500 ms je právě jedna perioda čekání.

> **Návrhový důsledek pro OrangePI:** cíl **není** „cyklus pod 1 s". Jakmile se cyklus přiblíží
> **periodě snapshotu (500 ms)**, přiskočí k latenci celá perioda čekání a okno 1 s se prolomí
> **skokem, ne postupně**. Bezpečný cíl je proto cyklus **pohodlně pod 500 ms**. Poměr 4,3× mezi
> Debugem a Release na ARM extrapolovat nelze — to je jiná osa (slabší jádra, menší cache).

### Naměřeno 21. 8. 2026 (Debug vs Release) nad dvěma záznamy

Podnět: autor pořídil záznam `records/20260821-085733.rec` s tím, že *„korelace se dle mého názoru
zahazuje kvůli velké latenci, odhad vlivu 1:400 nebude taky úplně reálný a korelace chodí velmi
řídce oproti GPS."* Změřeno nad indexem záznamu (`ArrivalTicks − CaptureTicks`) a dekódovanými
`MapCorrelationMsg` + `Info`; kontrolní běh v Release je `records/20260821-090853.rec`
(30 s, self-test, `virtualhw` + `visionmap`, tedy dvě mapy).

| | **Debug** (`…085733`, 28,5 s) | **Release** (`…090853`, 30,0 s) |
|---|---|---|
| cyklů korelace | 27 (**1,03 Hz**) | 53 (**1,74 Hz** = každý snapshot) |
| doba cyklu (`korel vypocet`) | 180 → **1 805 ms** (roste) | 62 → **104 ms** (plateau) |
| cena na důkazní buňku | **~36 µs** | **~5,3 µs** |
| důkazních buněk | 3 133 → **48 800** | 3 133 → **17 400** |
| latence korekce (p50 / max) | **1 756 / 3 320 ms** | **179 / 314 ms** |
| poslaných měření | 72 | 158 |
| **zahozeno fúzí jako starší okna** | **12 (17 %)** | **0** |

**Zahazování potvrzeno — ale je to Debug.** Ve sporném záznamu fúze zahodila 12 měření
z 5 posledních 6 cyklů, opoždění 3 031–3 225 ms proti oknu 3 000 ms (hlášky `[Fusion] zahozeno
mereni starsi nez okno historie` jsou v záznamu jako `Info`). Že jde o Debug build, se z toho
záznamu pozná: nese hlášku `Run + zaznam do:`, která jde z `Debug.WriteLine`, tedy
`[Conditional("DEBUG")]`. Skórovací smyčka je v Debugu ~6,8× dražší na buňku (36 vs 5,3 µs),
takže v Release stejná zátěž (48 800 buněk) vyjde na ~260 ms a do okna se vejde s velkou rezervou.
Platí tedy varování z předchozí podsekce: **měřit jen Release**.

**Co ale zůstává i v Release:** cena roste lineárně s počtem důkazních buněk a ten roste s ujetou
dráhou (grid je world-kotvený kruhový buffer, LRoad se z buňky bez opačného důkazu neztrácí).
17 400 buněk × 0,1 m = **174 m² důkazu** proti ~18 m², které kamera vidí *teď* — devět desetin
důkazu je historie zapsaná staršími pózami. Na ARM (~5–10× slabší jádro) je 17 000 buněk už
~0,5–1 s, tedy přesně v pásmu, kde podle předchozí podsekce latence přeskočí o celou periodu
snapshotu. **Strop na počet důkazních buněk (`Stride`, nebo okno kolem robotu) je tedy potřeba
bez ohledu na build.**

**Řídkost proti GPS — potvrzeno, číslo:** GPS jde **5,00 Hz**, korelace **1,74 Hz** v Release
(1,03 Hz v Debugu). Poměr měření na sekundu je tedy ~1 : 2,9 (Debug 1 : 4,9).

**Odhad „400:1" je nadsazený asi o řád.** Rozpad rozdílu proti
[decisions.md](decisions.md) (`(2,12/0,105)² ≈ 408`):

| krok | činitel | poměr |
|---|---|---|
| původní odhad | | **408 : 1** |
| σ GPS je **per osu 1,5 m**, ne 2,12 m (to je 2D radiální = 1,5·√2), zatímco osové měření korelace je 1D | ÷2 | 204 : 1 |
| σ korelace naměřená v tomto běhu je **0,150 m** (medián `sTight`), ne 0,105 | ×(0,105/0,150)² | 100 : 1 |
| **kadence**: 1,74 Hz proti 5,00 Hz | ×0,348 | **35 : 1** |
| volná osa (`sLoose` ≈ 0,21 m) místo těsné | | **~18 : 1** |
| Debug (5 z posledních 6 cyklů zahozeno) | | **0** v posledních 11 s |

A i těch 35:1 je **strop, ne skutečnost**: cykly nejsou nezávislé (viz
[Časová korelace mezi cykly](#časová-korelace-mezi-cykly-druhá-přiznaná-aproximace)) — sousední
cyklus koreluje z **téhož** nahromaděného oblaku, takže 53 měření za 30 s nenese 53 nezávislých
informací, ale fúze je tak bere. To je věcně [otevřený úkol č. 1 (honestní σ)](#otevřené-úkoly)
z druhé strany: chyba není jen v hodnotě σ, ale i v počtu měření, kterými se σ dělí.

**Pozorování, které stojí za vysvětlení:** v Release běhu bylo 158 měření přijato (0 zahozeno,
všech 53 cyklů `Ok`), a přesto **hlášený posun neklesá** — `dx` drží 0,35–0,50 m a `φ` 1,0–2,5°
po celých 30 s bez klesajícího trendu. Kandidáti na vysvětlení: (a) měření je z devíti desetin
historie, takže korekce pózy se do dalšího cyklu propíše jen málo — smyčka má velmi dlouhý chvost;
(b) gating měření zahazuje (NIS nad prahem); (c) GPS to táhne zpět (při 35:1 by ale musela být
skutečná chyba mapy ~7 m, což je vylučuje). **Rozhodnout mezi (a) a (b) z dnešního záznamu nelze**
— viz chybějící přístroje.

**Chybějící přístroje** — ~~bez nich se to dál ladit nedá~~ **doplněno 21. 8. 2026**, viz
[Přístroje](#přístroje-verdikt-měření-a-zpětná-vazba-o-zahození) a A/B měření níž:
- ~~`MeasurementDiagMsg` nikdo nepublikuje~~ → publikuje `FusionProcessor` za parametrem `measdiag=`,
  a nese navíc **verdikt** (`Accepted` / `GatedOut` / `TooOld`), protože samo „nepřijato" nerozliší
  „přišlo pozdě" od „zamítl gating".
- ~~`DroppedTooOld` nejde do telemetrie~~ → `MapCorrelationMsg.DroppedByFusion` (kumulativně, vždy,
  bez parametru) + sloupec „korel zahozeno fuzi" v telemetrickém pohledu.
- ~~`SendCorrections` nemá parametr~~ → `mapcorrsend=`.

### Přístroje: verdikt měření a zpětná vazba o zahození

**`MeasurementDiagMsg` (verze 2, publikuje se za `measdiag=`).** U každého měření, které projde
fúzí: zdroj, `z`, diagonála `R`, NIS a **verdikt**:

| verdikt | co znamená | co s tím |
|---|---|---|
| `Accepted` | měření se aplikovalo | — |
| `GatedOut` | přišlo včas, ale NIS přerostl práh gatingu | σ je moc optimistická, nebo model nesedí |
| `TooOld` | přišlo starší než okno historie, do filtru vůbec nevstoupilo | zkrátit výpočet, ne ladit σ |

Zdroj měření nese `INamedMessage.Name`, takže se řádky v indexu záznamu i v telemetrii rozliší
podle zdroje (jako „Left"/„Right" u kamer).

> **Verdikt chodí opožděně o okno historie** (3 s). Do té chvíle není konečný: kdykoli dorazí
> starší měření (out-of-sequence), NIS i přijetí se přepočítají. Hlásí se proto až ve chvíli, kdy
> uzel z okna **vypadává** — `TooOld` je jediná výjimka, ta je konečná hned (měření do bufferu
> nevstoupí). Důsledek: poslední okno běhu se v záznamu neobjeví.

**`MapCorrelationMsg.DroppedByFusion`** (verze 2) je kumulativní počet korekcí z korelace, které
fúze zahodila jako starší než okno. Je **vždy**, bez parametru — právě proto, že past byla
„`Reason = Ok` svítí, a do fúze nedojde nic".

> **Prahové překvapení k `TooOld`.** Měření se zahodí při `m.TimeStamp <= tBase`, a `tBase` je čas
> **posledního uzlu, který z okna vypadl** — ne „nejnovější mínus okno". Když měření dorazí hodně
> pozdě, ale `tBase` je ještě daleko vzadu (buffer se nestihl posunout), měření se **vloží
> a hned zapeče do báze** — tedy se použije, jen se z něj nestane trvalý uzel. Práh je proto
> volnější, než se z okna zdá; při hustém provozu (IMU 100 Hz) `tBase` dohání a rozdíl je malý.
> *(Napsáno až po tom, co na to spadl test — původní odhad prahu byl přísnější než skutečnost.)*

### A/B: skutečná autorita korekcí (21. 8. 2026, Release, dvě mapy)

Dva běhy 30 s, **stejná zátěž** (korelace počítá v obou), jediný rozdíl je `mapcorrsend=`:

| | A (`mapcorrsend=true`) | B (`mapcorrsend=false`) |
|---|---|---|
| korekcí do fúze (`MeasurementDiagMsg`) | 146 | 0 |
| z toho **`Accepted`** | **126 (86 %)** | — |
| z toho `GatedOut` | 20 (14 %), NIS max 11,3 | — |
| z toho `TooOld` | **0** | — |
| `DroppedByFusion` na konci | 0 | 0 |
| hlášené \|dx\| (0–10 / 10–20 / 20–30 s) | 0,411 → 0,383 → **0,376** | 0,414 → 0,400 → **0,400** |
| póza proti druhému běhu (t = 30 s) | — | **1,90 m** rozdíl |

**Co z toho plyne:**

1. **Gating není ta zácpa.** 86 % korekcí se aplikuje, `TooOld` je v Release nula. Hypotéza (b)
   z rozboru výš tedy padá.
2. **Korekce autoritu mají.** Trajektorie se mezi A a B rozejde o **1,6–1,9 m**, což je řádově
   víc než vnucený rozdíl map (~0,4 m) — póza se hýbe a robot podle ní jede jinudy. *(Pozor na
   interpretaci: robot jede autonomně, takže se malý posun pózy zesílí jinou volbou trasy. Číslo
   dokládá „korekce mají vliv", ne „vliv je takhle velký".)*
3. **A přesto hlášený posun neklesá** — za 30 s a 126 přijatých korekcí z 0,411 na 0,376 m, tedy
   **8 %**, kdežto bez korekcí drží 0,40 m. Zbývá tedy hypotéza (a): důkazní oblak je z devíti
   desetin **historie** zapsaná staršími pózami, takže korekce se do dalšího cyklu propíše jen
   málo a smyčka má velmi dlouhý chvost. Potvrdit se to dá zkrácením paměti důkazů (okno kolem
   robotu) — to je zároveň lék na rostoucí cenu cyklu, viz výš.
4. **14 % zamítnutých gatingem s NIS až 11,3** je nezávislý doklad, že σ korelace je moc
   optimistická — [otevřený úkol č. 1 (honestní σ)](#otevřené-úkoly) potřetí, tentokrát přímo
   z čísla NIS.

### Vnucená chyba pózy — měření se známou odpovědí

Aby šlo ověřit, že korelátor chybu **najde** (a ne jen že si ji nevymýšlí), umí virtuální HW
renderovat z pózy posunuté proti té, kterou je ukotvený grid: `poseerror=vpřed,vlevo[,stupně]`
na příkazové řádce, nebo za běhu nástroj nad virtuální kamerou. Obsah gridu se tím proti mapě
posune o známou hodnotu a korelátor **musí ohlásit právě ji**. Mechanismus a rámec:
[virtual-hw.md](virtual-hw.md#umělá-chyba-pózy-poseerror).

**Naměřeno 19. 8. 2026** (Release, `OSM/HajeRovne.osm`, robot stojí, ustálený stav od 6. cyklu).
Příčná složka se rozkládá podle **kurzu robotu**, ne podle `TightAxisAngle` — viz varování níž.

| vnuceno | příčně naměřeno / očekáváno | `Phi` naměř. / oček. | závěr |
|---|---|---|---|
| 0,5 m **vlevo** | 0,5050 / 0,5000 m (+5,0 mm) | — | ✔ najde |
| 0,5 m **vpravo** | −0,4972 / −0,5000 m (+2,8 mm) | — | ✔ znaménko symetrické |
| 0,5 m **vpřed** | 0,0000 / 0,0000 m | — | ✔ podélnou nehlásí ani nevymýšlí |
| **3° kurz** | 0,0034 / 0,0000 m | 3,00° / 3,00° | ✔ kurz přesně |

Tím je poprvé doložené, že příčný odhad i odhad kurzu mají **správné znaménko i velikost**
(chyba jednotky milimetrů). Podélný směr zůstává na přímé cestě neurčitelný — to je vlastnost
úlohy, ne vada.

> **⚠️ `TightAxisAngle` je vychýlená o −6,3°** proti skutečné kolmici na cestu (naměřeno shodně ve
> všech čtyřech bězích: −6,17 až −6,48°). Kdo podle ní rozkládá hlášený posun na složky, dostane
> u velké podélné nejednoznačnosti nesmysl: při `D = (−1,650; −0,800)` vyjde příčná složka 0,695 m
> místo skutečných 0,505 m, tedy **o 40 % víc**. Podélná neurčitost totiž posadí vrchol klidně
> 1,7 m podél cesty a těch 6,3° z toho do příčné složky prosákne. Je to další projev téhož
> rozbitého fitu Hessiánu jako u [otevřeného úkolu č. 1](#otevřené-úkoly).

## Testování

Jádro se testuje **bez HW a bez vize**: ruční `RoadNetwork` (přímá cesta, ohyb, T-křižovatka) →
`RoadScene`, grid naplněný programově ze **známé** pózy posunuté o zadané `(dx, dy, φ)`, a korelátor
to musí najít v toleranci.

Testy, které hlídají přímo tvrzení návrhu:

| Test | Co drží |
|---|---|
| návrat známého posunu a kurzu (přímá, ohyb, křižovatka) | základní správnost |
| **anizotropie**: přímá cesta ⇒ `σ_podél ≫ σ_napříč`; T-křižovatka v záběru ⇒ obě σ malé | jádro celého slibu |
| dvě souběžné cesty ⇒ nic se nepošle | `AmbiguityMargin` |
| pod robotem není cesta ⇒ `S < MinScore` ⇒ nic se nepošle | mlčení mimo mapu |
| `GetStateAt` vrací `null` ⇒ snímek zahozen | žádná korelace proti špatné póze |
| nad `SigmaCeiling` ⇒ osa vynechána | autorita (dolní hranice `SigmaFloor` **testem procvičená není** — naměřené hodnoty leží nad ní) |
| `AxisOffsetMeasurement`: `H`, `h(x)`, reziduum | šev do EKF |
| skok pózy ⇒ detektor ho pozná | pojistka zpětné vazby, **posun i rotace** (že na to `LocalNavigator` reaguje `Clear()`, **testem ověřené není** — detektor se testuje izolovaně) |
| rotace nevysvětlená `omega` ⇒ skok | regrese na první chybnou korelaci; k tomu že běžné zatáčení, šum kurzu (~0,7°/100 ms) ani přechod přes ±180° skok nehlásí |

Nad virtuálním HW: `VirtualHwOccupancyTest` už existuje — injektovat známou chybu pózy a ověřit, že
ji korelátor srazí. Nad záznamy reálných jízd: `MapCorrelationMsg` v telemetrii a graf `d`, `φ`, `S`,
σ v čase.

Build i testy vždy `-p:Platform=x64`; měření na cílovém HW pod `OrangePI`.

## Fáze

| # | Co | Řídí? |
|---|---|---|
| 1 | přesun `RoadScene`, jádro `Localization`, syntetické testy | ne |
| 2 | `MapCorrelationMsg`, telemetrie, běh nad záznamy | ne |
| 3 | `AxisOffsetMeasurement` + napojení na fúzi za přepínačem (default vypnuto) | ano |
| 4 | ladění `α`, prahů a σ nad záznamy a virtuálním HW | ano |
| 5 | měření na OrangePI, ověření na HW | ano |

Implementační kroky: [plan-map-correlation.md](plan-map-correlation.md).

## Směr „z hran" místo „z plochy" — spike 21. 8. 2026

Podnět autora: plošná korelace platí za informaci, kterou vnitřek cesty nenese; stačí v obraze
detekovat **hranici** cesty a porovnat ji s mapou. Spolehlivá varianta ze starého robotu (autor):
RANSAC proloží hraniční body přímkou vlevo a vpravo, v místě robotu se spočítá kolmice na cestu,
průsečíky s oběma hranicemi dají **šířku cesty, příčnou polohu robotu a odchylku osy**.
(`PathMapCorelator` se na starém robotu **odladit nepodařilo** — ten směr se neopakuje.)

### Co pro to v repozitáři už je

| kus | stav |
|---|---|
| `NativeComputeUnit.PathEdges` | **běží každý snímek**, jde do `CameraFrame` v3 → je to v záznamech; dnes to nikdo nekonzumuje |
| `PathEdgeFinder` (smazaný 25. 9. 2026, v historii gitu) | RANSAC vlevo/vpravo, kontrola paralelnosti, výběr páru podle očekávaného směru, `LeftDistance`/`RightDistance`/`AngleDiff` — přesně ta spolehlivá varianta, nenapojené |
| `PathEdgeMsg` v4 | zpráva ta čísla uměla zaznamenat (smazaná 25. 9. 2026) |
| `RoadScene` | úsečky **s pološířkou** → mapová hranice je analytická, `RoadRaster` netřeba |

### Naměřeno nad `records/20260821-095328.rec` (562 snímků, virtuální HW, dvě mapy)

Materiál je celý: **všech 562 rámců** má `PathEdges`, hloubku, probability i popis projekce.

| údaj | hodnota |
|---|---|
| snímků s koridorem po gatech | **277 z 559** (50 %) |
| **příčná poloha** | p50 1,00 m, **sd 0,03 m**, p5–p95 = 0,95–1,05 |
| **směr cesty** | p50 0,90°, **sd 0,77°** |
| šířka | p50 3,21 m, sd 0,45 m |
| paralelnost hranic | p50 1,26° |
| rezidua bodů od přímky | **p50 0,04 m** |

Pro srovnání: plošná korelace hlásí σ 0,150 m příčně a σφ 1,85–4,34°, a to **odvozené ze zakřivení
skóre**, ne z opakovatelnosti. Tady je 3 cm a 0,77° **naměřená rozptylem** přes 277 snímků.

Gaty, které to čistí, jsou ty z návrhu: **minimální počet inlierů** (25) zahodil 282 snímků,
paralelnost < 10° nezahodila nic. Bez gatu na inliery se do statistiky mísí přímky proložené
3–6 body, které vyjdou kolmo na cestu (šířka až 10 m, směr −88°).

### Tři překážky, které spike odkryl

1. **Rovinná projekce nestačí.** Základní `CameraProjection.TransformBack(points, depth)` hloubku
   **ignoruje** a promítá paprsek na rovinu země: body těsně pod horizontem vyjdou na stovky metrů
   (naměřeno max 444–803 m) a 60 % bodů padne „nad horizont". S hloubkou jsou rezidua 4 cm.
2. **Na ARM ta funkce neexistuje.** `D435CameraProjection.TransformBack` (Armbian) vyhazuje
   `NotSupportedException` — *„ColorPixel23D neni na ARM implementovana v libNativeLib.so"*. Na
   Windows je to nativní `ColorPixel23D`, u virtuální kamery se použije rovinný základ. **Hranová
   cesta tedy potřebuje managed přepočet hloubky** (ingredience jsou: `Camera2DToCamera3D`,
   hloubka v mm × 0,001, montážní `Transformation`) — ve spiku odzkoušeno, ~40 řádků.
3. **Každá kamera vidí jen jednu stranu cesty** (levá 379 vs 16 bodů, pravá 165 vs 5 — jsou
   namířené do stran). Koridor se **musí** skládat z obou kamer, párovaných časem (< 60 ms).
   Vedlejší nález: v záznamu je jen **hloubková** projekce, ale `PathEdges` jsou v souřadnicích RGB
   → pro offline přepočet chybí barevná projekce (u virtuální kamery se dá dopočítat, u reálné ne).

### Krok 2: znaménková geometrie + porovnání s mapou

Podezření z kroku 1 (`dL ≈ 0,12 m`) bylo skutečně chyba znaménka. Se znaménkovou geometrií
(směr koridoru `u`, levá normála `n`, offsety obou přímek podél `n`) čísla sednou — a sednou
**absolutně**, ne jen opakovatelně. Tentýž záznam, 275 snímků po gatech:

| veličina | pozorováno | mapa (ground truth) |
|---|---|---|
| **šířka koridoru** | p50 **2,01 m**, sd 0,06 | 2,00 m (tag `width` v obou mapách) |

| rezidua pozorování − mapa | příčně [m] | směr [°] | šířka [m] |
|---|---|---|---|
| proti **vizní** mapě (kamery renderují z ní) | p50 **−0,01**, sd **0,03** | p50 −0,59, sd 0,71 | p50 0,01, sd 0,06 |
| proti **navigační** mapě (to má korelace měřit) | p50 **+0,51**, sd **0,03** | p50 +0,98, sd 0,71 | p50 0,01, sd 0,06 |

**Čtení:** proti mapě, ze které se obraz renderuje, se pozorování shoduje na **1 cm příčně
a 0,6°** — tím je ověřený celý řetězec (`PathEdges` → hloubková projekce → RANSAC → znaménkový
koridor → dotaz do mapy). A vnucený rozdíl obou map to najde jako **0,51 m ± 0,03 m**. Pro
srovnání: plošná korelace na tomtéž záznamu hlásila `dx` 0,35–0,50 m se σ 0,150 m — **stejná
veličina, pětkrát horší rozptyl a 8× nižší kadence**.

> **Pozor na výklad rigu.** Vnucená chyba je rozdíl **map**, ne chyba pózy: kamery renderují
> z vizní mapy z *pravé* pózy. Že rezidua proti vizní mapě vyšla nulová, tedy znamená, že fúze
> v tom běhu pózu držela správně. Těch 0,51 m je poctivě naměřený nesouhlas mapy s viděným
> světem — test měří, že se ta veličina **najde**, ne že je žádoucí podle ní pózu opravit.

**Cena** (x64, Release, per snímek): projekce hraničních bodů **0,02 ms** (p95 0,07),
dvě RANSAC prokládání **0,06 ms** (p95 0,09). Tedy **~0,1 ms na snímek** proti 62–104 ms
u plošného skenu — a bez rostoucí paměti, protože se nic neakumuluje.

### Krok 3: kód v repozitáři (21. 8. 2026)

Tři nové kusy v `ARBot.Common`; napojení na mapu a měření do fúze je **další krok**.

**[`ColorPixelTo3D`](../Src/ARBot.Common/Vision/ColorPixelTo3D.cs)** — managed náhrada
nativního `ColorPixel23D`, které **v `NativeLib` dnes vůbec není** (takže
`D435CameraProjection.TransformBack(points, depth)` je mrtvá cesta na *všech* platformách, na ARM
navíc vyhazuje `NotSupportedException`). Postup je shodný s originálem: barevný pixel → hloubkový
(hledání podél epipolary mezi `depth_min` a `depth_max`), z tabulky směrů paprsek, bod
`(ray.x·d, ray.y·d, d)`, nakonec montážní transformace. **Extrinsiky color↔depth jsou vstup**, ne
mlčky vynechaná věc: při identitě (virtuální kamera, zarovnané streamy) hledání degeneruje na
přepočet intrinsik a je exaktní. Zkreslení objektivu se na barevné straně zanedbává.

> **Kde se extrinsiky ztrácely.** Kamera je zná (`new D435CameraProjection(i1, ii, colorIntrin,
> depthIntrin, color2Depth, depth2Color)`), ale neměly kudy vylézt: na Windows zůstaly
> v **privátních polích** jako argumenty nativního `ColorPixel23D`, na **ARM je konstruktor
> zahazoval úplně** (prázdné tělo), a oba předávaly bázi `Matrix4x4.Identity`, takže i serializovaný
> popis projekce tvrdil „žádná transformace color↔depth". Od 21. 8. 2026 je
> `CameraProjectionInfo.ColorIntrinsics` + `ColorToDepth`/`DepthToColor`
> (`CameraProjection.SetColorAlignment`) plní Windows i ARM D435 (konverze `Extrinsic2Transform`
> už v repu byla) a virtuální kamera identitou. Jde to i do záznamu, takže offline přepočet
> nepotřebuje živou kameru. **Na reálném HW pořád neověřeno** — jen zkompilováno pro `OrangePI`.

#### `D435CameraProjection` zrušena (obě varianty)

Obě podtřídy neobsahovaly **nic než** konstruktor a jeden `override TransformBack(points, depth)`:
na Windows volal nativní `ColorPixel23D` (v `NativeLib` **není** → `EntryPointNotFound`), na ARM
rovnou vyhazoval `NotSupportedException`. Nefunkční tedy byly obě. Jediný volající toho přetížení
je `PathEdgeFinder.TransformEdges`, který v pipeline nikdo nekonstruuje.

Místo smazání s tichým propadem na bázi (ta hloubku **ignorovala** a promítala na rovinu země —
u horizontu stovky metrů) se **opravila báze**: `CameraProjection.TransformBack(points, depth)`
hloubku používá, protože ji báze umí — má tabulku směrů i montážní transformaci, a od téhož dne
i barevnou intrinsiku s extrinsikami. Přepočet pixel → metry drží
[`ColorPixelTo3D`](../Src/ARBot.Common/Vision/ColorPixelTo3D.cs) (má testy), báze si ho
jen cachuje. Když barevná intrinsika není známá, bere se intrinsika té projekce — tedy předpoklad,
že body pocházejí z téhož streamu.

Vedlejší efekt: `PathEdgeFinder` tím **přestal být závislý na nativní knihovně**. Neoživujeme ho
(nahrazuje ho `CorridorFinder`), ale už není mrtvý kvůli chybějícímu `ColorPixel23D`.

**`PathEdge.LeftPoint` / `RightPoint`** — hranice cesty nesou i **metrický bod v rámci robotu**,
dopočítaný na vlákně kamery (`CameraFrameProcessor`, ~0,02 ms/snímek). Konzument tak nepotřebuje
projekce vůbec a v záznamu jsou metry. `CameraFrame` má proto **layout v5**; starší záznamy se
čtou dál a body v nich zůstanou neplatné.

> **Rámec je ROBOT, ne ENU.** Vlákno kamery pózu nezná a znát nemá — tím zůstává pozorování
> nezávislé na odhadu pózy, což je právě to, co z něj dělá poctivé měření (plošná korelace naopak
> koreluje grid ukotvený tím odhadem). Převod do ENU patří až tam, kde se porovnává s mapou.
>
> Barevná intrinsika musí přijít z **barevné** projekce — dopočítat ji z hloubkové nejde, streamy
> mají jiné FOV (u D435 69,4° vs 87°). Proto má procesor nový volitelný `colorProjectionResolver`
> a `ICameraProjection` dostalo `Info` (výchozí `null`, stejný vzor jako u hloubkové).

**[`CorridorFinder`](../Src/ARBot.Common/Localization/CorridorFinder.cs) → `RoadCorridor`** —
bezstavový estimátor: dvě RANSAC přímky, kolmice v místě robotu, znaménková geometrie. Vrací
šířku, příčnou polohu (+ = vlevo od osy), směr, σ, inliery, rezidua a `Reason`. Párování kamer
i mapa patří do volajícího stupně, aby to šlo testovat bez HW (12 testů nad syntetickým koridorem).

Dvě věci, které při psaní vyplavaly z testů:

1. **Po RANSACu je potřeba proložit přes inliery.** RANSAC hledá *konsenzus* — vrátí model
   z minimálního vzorku (3 body), který má nejvíc inlierů; proložení nalezené konsenzuální sady je
   práce volajícího, ne úkol RANSACu. Bez něj nese přímka šum těch tří bodů (nad syntetickým šumem
   5 cm to dělalo 5 cm chybu příčné polohy) a rezidua by se měřila proti špatné přímce. Nad
   záznamem se doplněním nejmenších čtverců zlepšila i skutečná čísla: šířka sd **0,023 m**
   (dřív 0,06) a směr sd **0,31°** (dřív 0,71°).
2. **σ se zásadně nedělí √n.** Sousední hraniční body pocházejí ze sousedních řádků téhož obrazu
   a chybu detekce si **sdílejí** (stín nebo tráva přerůstající asfalt posunou celou hranici, ne
   jeden bod), takže dělením √n by z 200 bodů vyšla milimetrová jistota — přesně ta vada, kterou
   má tenhle estimátor na plošné korelaci nahradit. σ je tedy `max(podlaha, rezidua)`, kde podlaha
   3 cm je **naměřená opakovatelnost**, tedy systematika, kterou rezidua nevidí.

**Ověřeno:** `CorridorFinder` z repozitáře nad `records/20260821-095328.rec` dává 277 koridorů
z 560 (283× `TooFewInliers`), šířka p50 1,986 m (sd 0,023), směr sd 0,31°, σ příčně 0,030 m,
cena **0,072 ms** na snímek. Sada `ARBot.Common.Tests` 709 prošlo / 0 selhalo.

### Krok 4: napojení na mapu a měření do fúze (21. 8. 2026)

Zbývající tři kusy v `ARBot.Common/Localization` a napojení do runtime:

| kus | co dělá |
|---|---|
[`RoadAxis`](../Src/ARBot.Common/Localization/RoadAxis.cs) | mapová protistrana: pro pózu najde nejbližší hranu a vrátí znaménkový odstup od osy, sklon vůči kurzu, šířku a normálu |
[`RoadWidthFilter`](../Src/ARBot.Common/Localization/RoadWidthFilter.cs) | odhad skutečné šířky **per hrana** (klíč OSM way), exponenciální průměr |
[`CorridorLocalizer`](../Src/ARBot.Common/Localization/CorridorLocalizer.cs) | stupeň pipeline: páruje kamery, spočítá koridor, srovná s mapou, pošle měření a emituje `RoadCorridorMsg` |

**Měření do fúze jsou dvě skalární**, přesně jak to popisuje sekce o autoritě korelátoru:

- **příčné** podél **normály mapové osy** — `n · p_true = n · A + e`, kde `e` je měřená příčná
  poloha z kamer a `A` bod na ose. Osa měření je *přesně známá z mapy*, ne odhadovaná ze zakřivení
  skóre; σ je z reziduí proložení.
- **kurz** — `θ_true = θ_edge − d`, kde `d` je směr cesty v rámci robotu.
- **podélná složka se neposílá vůbec**, takže nejsou potřeba stropy σ ani test nejednoznačnosti
  podél osy.

> **Orientace hrany se srovnává s kurzem robotu.** Hrany sítě jsou orientované (obousměrná cesta
> jsou dvě hrany), takže bez toho by se levá a pravá strana občas prohodily a znaménko příčné
> korekce by přeskakovalo. `RoadAxis` proto směr hrany převrací tak, aby měl s kurzem robotu
> kladný skalární součin. Je na to test (`JizdaProtiSmeruHrany_neprohodiStrany`).

**Gaty a zpětná vazba na šířku**

| gate | proč |
|---|---|
| ~~`MaxLateralDisagreementM` (1,5 m)~~ | ⚠️ **zrušeno 18. 9. 2026 bez náhrady** — testovalo tutéž veličinu jako `EdgeAssociator` (`dLat`), jen pevným pravítkem místo χ² proti kovarianci pózy, a stálo až **za** ním; velikost odchylky posuzuje přiřazení a `GateMode.Soft` ve fúzi |
| `MaxWidthDisagreementM` (1,5 m) | velký rozdíl šířky = proložila se jiná dvojice hranic, ne ta cesta |
| ~~`MaxEdgeDistanceM` (8 m)~~ | ⚠️ **vypnuto 26. 9. 2026** (∞, pokyn autora): po zatáčce byla póza 11–12 m vedle cesty (obvod kola) a koridor 80 s hlásil jen `NoEdge` — slepý právě při největší chybě. Hranu vybírá χ² přiřazení; ⚠️ s podlahou `assocfloorlat=3` ale 12 m dá χ² ≈ 16 > 9,21, takže velkou chybu to samo neopraví (`EdgeMismatch`). ⚠️ **A byla to regrese:** 8 m zároveň drželo mimo kandidáty vzdálené úseky téže cesty, bez něj dělaly nejednoznačnost (29. 9. 2026, léčí `assocfloorlong=`, viz „Podélný přesah“) |
| `WidthUpdateMaxDisagreementM` (0,3 m) | šířka se učí **jen** z cyklů, kde póza sedí — jinak by se do ní zapsala chyba pózy a ta by se pak sama utvrzovala |

**Přepínače** (stejný vzor jako u plošné korelace): `corridor=true` zakládá stupeň (default
**false**), `corridorsend=` rozhoduje o posílání měření do fúze (default `true`) — tedy A/B se
stejnou zátěží.

**Ověřeno nad `records/20260821-095328.rec`** (celý řetěz z repozitáře, póza ze záznamu vložená do
fúze, `corridorsend=false` aby se neměnilo, co měříme):

| | hodnota |
|---|---|
| snímků / z toho měření | 562 / **286** (274× `NoPair`, 2× `NoCorridor`) |
| **rozdíl příčně** (kamera − mapa) | p50 **0,541 m**, sd 0,067 |
| rozdíl směru | p50 0,84°, sd 0,30 |
| rozdíl šířky | p50 −0,028 m, sd 0,022 |

Tedy: vnucený rozdíl obou map se najde jako **0,54 m** (spike offline dával 0,51 m), šířka sedí na
**3 cm** a kadence je ~9 měření/s proti 5 Hz GPS. `NoPair` je polovina snímků — kamery jdou každá
~13,9 Hz nezávisle, takže část snímků nemá partnera v okně 60 ms.

**Co je vidět v telemetrii:** `RoadCorridorMsg` dává **16 sloupců** — měřená šířka, příčná poloha
a směr se σ a inliery, mapová protistrana (`kor pricne mapa`, `kor sirka mapa`), **rozdíly**
(`kor rozdil pricne/smer/sirka` — to je vlastní chyba lokalizace), příznaky `kor pricna` / `kor kurz`
(poslalo se) a dva důvody (`kor duvod` = proč koridor, `kor fix` = proč měření). Zpráva se emituje
**i když měření nevzniklo** — důvod je její hlavní obsah.

> **`kor zahozeno fuzi`** je tam ze stejného důvodu jako u plošné korelace: `kor pricna` říká
> „poslali jsme", ne „došlo to". Počítadlo se plní u **každého** cyklu (i neúspěšného), aby číslo
> nechybělo právě v okamžicích, kdy je nejzajímavější.
>
> Samotné verdikty jednotlivých měření (NIS, `Accepted` / `GatedOut` / `TooOld`) jsou za parametrem
> **`measdiag=Corridor`** — zdroj měření se jmenuje `Corridor`.

### Za běhu (22. 8. 2026): dvě vady a jedna vlastnost rigu

Self-test 20 s, `corridor=true`, dvě mapy. Do záznamu jde **318 `RoadCorridorMsg`** a s
`measdiag=Corridor` i verdikty měření, takže se dá číst, co se dělo.

**Vada 1: gating zahazoval 77 % korekcí.** S `GateMode.Reject` prošlo jen 65 z 280 měření
(NIS p50 10, max 196) a hlášený nesouhlas s mapou v průběhu běhu **neklesal vůbec**. Není to vada
gatingu: měření tvrdí „jsem si jistý na 3 cm" a přitom nesouhlasí o 55 cm, což z pohledu filtru
odlehlá hodnota **je** — jenže právě ten nesouhlas má měření opravit. Řešení už předepisovalo
rozhodnutí z 20. 8. 2026: `GateMode.Soft` (`R' = R · NIS/práh`) místo zahození nafoukne R, takže
se korekce uplatní. Po přepnutí: **268 z 268 přijato**.

**Vada 2: chyběl gate „jsem vůbec uvnitř koridoru".** Stupeň hlásil platné měření i při příčné
poloze **2,1 m od osy koridoru širokého 2 m** — tedy metr mimo cestu, což s tvrzením „jsem na této
cestě" nejde dohromady. Doplněn `MaxOutsideCorridorM` (0,5 m nad pološířku) →
`CorridorFixReason.OutsideCorridor`.

**A/B, které to vysvětlilo** (`corridorsend=` při stejné zátěži):

| | příčná poloha z kamer (po třetinách) | mimo koridor | rozdíl s mapou |
|---|---|---|---|
| `corridorsend=false` | 0,44 → 0,84 → **0,87 m** | 0× | stabilní 0,557 m |
| `corridorsend=true` | 1,12 → 1,30 → **1,44 m** (bez gatu až 2,11) | **137×** | stabilní ~0,53 m |

Robot se od osy vzdaluje i **bez** korekcí (to dělá lokální plánovač v tomhle syntetickém
koridoru), ale s korekcemi je ten posun **dvojnásobný** a vytlačí ho z cesty.

> **Není to chyba znaménka, je to vlastnost rigu dvou map.** Kamery renderují z posunuté mapy,
> takže korekce posadí pózu na **vizní** mapu — a plánovač pak podle špatné pózy jede vedle
> skutečné (navigační) cesty, přesně o ten rozdíl map. Rozdíl proto zůstává konstantní (~0,55 m):
> je to rozdíl **map**, který žádná korekce neodstraní.
>
> **Důsledek pro testování:** ani dvě mapy, ani `poseerror=` nemohou ověřit, že korekce
> **konvergují** — oba rigy vkládají chybu do *pozorování*, ne do pózy. Na konvergenci je potřeba
> vnutit chybu **počáteční póze** (jedna mapa + posunutý `start=`) a měřit, jak rychle ji koridor
> smaže. To je další krok a **zatím se neudělal**.

#### Nastane totéž na reálné trase?

Ano — ale jen v jednom ze dvou případů, a je potřeba je rozlišit.

| případ | co koridor naměří | co udělá korekce |
|---|---|---|
| **chyba pózy** (drift odometrie, GPS multipath, bias kurzu) | rozdíl **je** chyba pózy | odstraní ji, **konverguje** — tohle je případ, pro který estimátor je |
| **chyba mapy** (OSM osa vedle o metry, `width` odhad) | rozdíl **není** chyba pózy | posadí pózu do **mapového rámce**; mrkev pak míří vedle skutečné cesty |

Naměřené chování v rigu dvou map je věrný model **druhého** případu — a ten je na reálném OSM
normální stav, ne výjimka.

**Estimátor ty dva případy rozlišit nemůže.** Koridor měří „póza vůči skutečné cestě", mapa dodá
„cesta vůči mapovému rámci"; jejich rozdíl je *chyba pózy + chyba mapy* a jedno pozorování to
neoddělí. Není to vada implementace, je to vlastnost úlohy.

Oddělit to umí jen něco **nezávislého na mapě**, tedy GPS: trvalý nesouhlas = chyba mapy,
přechodný = drift pózy. Tím přestává být [třetí podmínka z decisions.md](decisions.md) („strop na
nesouhlas s GPS") volitelná — bez ní se chyba mapy tiše převede na posun pózy.

> **Bezpečnostní důsledek.** Pózu v mapovém rámci *lze* unést (mrkev, trasa i cíle misí jsou mapově
> relativní — viz decisions.md), a konstantní posun rámce lokálnímu plánování nevadí: grid i póza
> jsou posunuté stejně, takže relativní geometrie překážek zůstává správná. Otázka je, jestli
> **globální mrkev nepřebije lokální vrstvu** — změřeno níž, viz `camerapose=truth`.

### `camerapose=` a dva testy, které díky němu jdou (22. 8. 2026)

Virtuální kamera renderovala **z odhadu fúze** (`PoseAt = engine.GetStateAt`). To je důvod, proč
chyba odhadu byla pro kameru neviditelná (posun odhadu posune i obraz — viz
[Co virtuální HW ukázat NEMŮŽE](#co-virtuální-hw-o-funkčnosti-korekcí-ukázat-nemůže)) a proč se
chyba musela vnucovat do pozorování. Reálná kamera je ale přišroubovaná k **robotu**, ne k odhadu.
Nový parametr `camerapose=fusion|truth` umí renderovat z **ground truth** (`SimulatedRobot`) —
a tím se obojí stane měřitelné.

> **Default se změnil na `truth`** (22. 8. 2026, tentýž den odpoledne). Původně zůstal `fusion`,
> aby se nezměnil význam dřívějších experimentů — jenže tím byl výchozím režimem simulace ten,
> ve kterém lokalizaci změřit nelze. Běhy popsané níž jely s explicitním `camerapose=truth`,
> takže jejich čísla platí beze změny; starší dvoumapové běhy jely na `fusion`.

**Test 1 — konverguje korekce na chybu pózy?** Jedna mapa, `camerapose=truth`, A/B `corridorsend=`.
Chybu vyrobí sám šum GPS a drift, protože kamera už na odhadu nezávisí.

| | chyba pózy (rozdíl kamera − mapa) po třetinách | p50 | sd |
|---|---|---|---|
| `corridorsend=false` | 0,008 → −0,331 → −0,314 m | −0,303 | 0,208 |
| `corridorsend=true` | 0,000 → 0,001 → 0,001 m | **0,001** | **0,007** |

**Ano.** Bez korekcí odhad ujede o 0,3 m; s korekcemi drží koridor pózu na cestě s rozptylem
**7 mm**. Robot přitom fyzicky jede středem koridoru (0,002 m).

**Test 2 — udrží lokální vrstva robota na cestě, když je špatná mapa?** Dvě mapy (= chyba mapy),
`camerapose=truth`, takže měřená příčná poloha je **fyzická** poloha robotu na cestě, kterou vidí.

| | fyzická poloha v koridoru | rozdíl s mapou |
|---|---|---|
| `corridorsend=false` | 0,562 → 0,561 → 0,559 m | 0,56 → 0,24 (odhad ujíždí) |
| `corridorsend=true` | 0,560 → 0,561 → **0,561 m** | **−0,001 m** |

**Ano, udrží.** Robot jede 0,56 m mimo osu (globální mrkev sleduje osu špatné mapy), ale to je
uvnitř dvoumetrového koridoru — a korekce na tom nezmění nic (0,560 vs 0,561 m). `OutsideCorridor`
nepadl ani jednou. Korekce naopak srovnají odhad se světem, který kamery vidí (rozdíl −0,001 m).

> **Oprava dřívějšího čtení.** V dvoumapových bězích s `camerapose=fusion` vypadalo, že korekce
> robota vytlačují z cesty (příčná poloha rostla na 2,1 m v koridoru širokém 2 m). To ale **nebyla
> fyzická poloha** — kamera byla ukotvená k odhadu, takže to číslo měřilo posun *pohledu*, ne
> robotu. S fyzikálně správným rigem robot na cestě zůstává.
>
> **Mez, kterou to neověřuje:** posun mimo osu je velký jako chyba mapy. Tady 0,56 m proti
> pološířce 1 m projde; při chybě OSM v řádu metrů by mrkev robota z cesty vyvést mohla a lokální
> vrstva by se musela postavit proti ní. **Nezměřeno.**

### Šířkový nesouhlas byl zaostávání filtru, ne regrese (23. 8. 2026)

Předchozí sezení zapsalo jako otevřenou vadu, že `|šířkový nesouhlas|` p50 vyskočil z **0,046 m
na 0,230 m** po rozšíření párovacího okna, a označilo to za regresi po vlastní změně. **Není to
regrese ani vada** — je to vlastnost filtru šířky a záměna dvou různých čísel.

**Co se skutečně měří.** `WidthDisagreement` = měřená šířka minus `MapWidth`, a `MapWidth` je
hodnota **filtru** ([`RoadWidthFilter`](../Src/ARBot.Common/Localization/RoadWidthFilter.cs)),
ne mapy — mapová hodnota se tam dostane jedině u *prvního* přijatého měření na hraně. Pole se
přitom v `RoadCorridorMsg` jmenovalo „kamera minus mapa"; to je opravené.

**Proti mapě kamera souhlasí na centimetry.** První přijatý cyklus na každé cestě (jediný, kde
`MapWidth` je opravdu mapa):

| cesta | mapa | kamera | rozdíl |
|---|---|---|---|
| way 105 (2 m) | 2,000 | 1,971 | −0,029 |
| way 103 (1 m) | 1,000 | 0,993 | −0,007 |
| way 104 (3 m) | 1,482 | 1,489 | **+0,008** |

**Odkud těch 0,23 m je.** Celý nesouhlas je z jedné cesty — `way 104`. Rozpad přijatých měření
po hranách (záznam `20260823-182213.rec`, 178 měření):

| cesta | n | kamera p50 | „mapa" p50 | \|šířka\| p50 | \|příčně\| p50 |
|---|---|---|---|---|---|
| 104 | 90 | 2,269 | 2,009 | **0,266** | 0,004 |
| 103 | 46 | 0,863 | 0,884 | 0,043 | 0,011 |
| 105 | 42 | 1,934 | 1,947 | 0,030 | 0,020 |

Na way 104 se koridor **skutečně rozšiřuje**: měřená šířka roste monotónně 1,489 → 3,049 m.
Není to chyba — šířka uzlu je v [`GraphBuilder`](../Src/ARBot.Common/Maps/OsmNav/Osm/GraphBuilder.cs)
**maximum** ze šířek cest, které jím vedou, takže uzel 6 (styk `way 103` široké 1 m a `way 104`
široké 3 m) dostane 3 m a úzká cesta se u křižovatky rozevírá. `RoadScene` (render) i `RoadAxis`
(mapová strana) tu šířku interpolují mezi uzly **stejně**, proto souhlasí.

Zaostává **filtr**. Exponenciální průměr má na rampě ustálený odstup `Δ/α` (stupeň čte
`Estimate()` před `Update()`, viz test `NaRozsirujiciSeCeste_filtrTrvaleZaostava`). Zde
Δ ≈ 0,0175 m/cyklus a α = 0,05, tedy **0,35 m** — a poslední naměřený odstup na way 104 byl
0,347 m.

**Proč to číslo mezi běhy skočilo.** Změnil se jen **podíl** cyklů uvnitř toho rozevření:
33 z 159 (21 %) v běhu `20260823-171038` proti 90 z 178 (51 %) v `20260823-182213`. Na way 104
byl nesouhlas v obou bězích velký (0,480 a 0,266 m) — jen ho v prvním běhu medián většinového
vzorku přebil. Rozšíření párovacího okna s tím nemá nic společného; **oba běhy měly okno 400 ms
i kompenzaci pohybu**, lišily se rychlostí kamer (6,8 vs 10 Hz).

**Slepé uličky, které to vypadalo, že jsou vysvětlení** (obojí vyvráceno, ať se nezkouší znovu):

- *„Je to cena širšího okna."* Trend jde naopak: `|šířka|` p50 podle párovacího rozestupu byla
  0,213 (0–20 ms) / 0,278 (20–60) / 0,254 (60–120) / 0,062 (120–200) / 0,014 (200–300) —
  **velký rozestup je lepší**. Zlom je navíc ostrý u 120 ms, což je podpis zavádějící proměnné,
  ne plynulé ceny. Tou proměnnou je čas v běhu: fáze kamer se přes běh posouvá, takže pásma
  rozestupu jsou ve skutečnosti pásma místa na trase, a rozevření u way 104 padne do jednoho z nich.
- *„Je to chyba kompenzace pohybu (`Reproject`)."* Kdyby byla, chyba by s rozestupem rostla —
  roste opačně. Navíc pásmo 0–20 ms se nekompenzuje vůbec (`NoCompensationSkewMs`) a je stejně
  špatné jako kompenzovaná pásma.

**Co z toho plyne pro měření vůbec.** Osm běhů téže konfigurace z téhož dopoledne dalo
`|šířka|` p50 v rozsahu **0,028–0,259 m** a nerovnoběžnost p50 2,4–7,7°. Jedno číslo z jednoho
běhu tady nerozhoduje o ničem — a to je přesně důvod, proč jsou analyzátory teď
[v repozitáři](../Src/ARBot.Analyze) (`ARBot.Analyze corridor <záznam>`) a ne jednorázově vedle.

**Otevřené, ale menší, než to vypadalo:** nesouhlas šířky slouží *jen jako gate*
(`MaxWidthDisagreementM = 1,5`), do fúze nejde — takže 0,35 m zaostání filtru neubližuje
lokalizaci (chyba polohy p50 zůstala 0,027 m), jen ukrajuje z rozpočtu gate. Kdyby se filtr měl
umět svézt s měnící se šířkou, patří na to buď větší α, nebo zaostání ve gate kompenzovat; **to
je ale rozhodnutí, ne oprava**, a dokud je `corridor=false`, nikoho to netlačí.

### Póza ve zprávě, aby se hranice daly nakreslit správně (23. 8. 2026)

`RoadCorridorMsg` verze 5 nese **pózu, se kterou se měřilo** (`PoseX/Y/Theta` + `HasPose`), a `CorridorFix`
ji plní **na všech cestách včetně zamítnutých** — právě u zamítnutého cyklu je nejzajímavější vidět,
kudy proložení vedlo.

Vedlejší úklid v `CorridorLocalizer.Process`: póza se teď vyzvedne **jednou na začátku** a používá ji
kompenzace pohybu, mapová polovina i zpráva. Dřív se `GetStateAt` volalo **dvakrát s týmž argumentem**
a na cestě `NoPair` vůbec — takže zpráva pózu neměla, i když ji potřebovala k nakreslení bodů.

**Póza je z definice před korekcí**, kterou ten cyklus vyrobil: měření se do fúze vkládá s časem
snímku, takže po jeho zapracování se póza v témže čase změní (`AsyncFusionEngine` je fixed-lag
smoother — `EnsureValid` přepočítá uzly od nejstaršího zašpiněného). Pro otázku „souhlasila hranice
s mapou?" je to tak správně: ukazuje, co se v tu chvíli vědělo.

Proč to nejde párovat podle razítka a proč nestačí historie ve view — viz
[record-replay.md](record-replay.md#seek-určuje-kde-smí-póza-být-23-8-2026).

### Co zůstává neověřené

Kvalita hranice na **reálných** datech — záznam je z virtuálních kamer, takže žádné stíny, kaluže
ani listí. Dál chování **na křižovatce**, kde koridor zaniká (gate ho zahodí, ale právě tam je
podélná složka observabilní), a **jednostranná viditelnost** (v tomto záznamu byly obě hranice
vidět z dvojice kamer po celou dobu).

### Honestní σ: první měření a oprava (25. 8. 2026)

Otevřený úkol č. 1 se dosud nikdy **nezměřil** — věděli jsme, *že* je σ nepoctivá, ne *o kolik*.

**Přístroj:** `ARBot.Analyze sigma`. Kamery renderují z **tuze posunuté** mapy
(`visionmap=OSM/SyntetickyRovnyPosunuty.osm` proti `map=OSM/SyntetickyRovny.osm`), takže korelátor
má **známou odpověď** a jde spočítat skutečný rozptyl jeho chyby. Zadává se `--truedx/--truedy`.

Kontroly, bez kterých by čísla nic neznamenala: robot za běh **nikam neujel** (příčně 0,027 m), takže
vnucený posun byl stálý; těsná osa vyšla přesně **90°** (sever), tedy tam, kam na cestě vedoucí na
východ patří; a `Dx` je vždy **0,000** — podélná složka je správně hlášená jako nepozorovatelná.

#### Naměřeno

| | před | po opravě |
|---|---|---|
| přijatých cyklů | 36 | 31 |
| nejmenší oblak mezi přijatými | 3 724 buněk | 16 367 buněk |
| σ u **slabého** důkazu | **0,0838 m** (nejmenší ze všech!) | **0,1954 m** (největší) |
| σ u silného důkazu | 0,1058 m | 0,1036 m |
| **skutečný rozptyl / hlášená σ** | **1,43×** | **1,28×** |

**Inverze je pryč.** Před opravou hlásil nejmenší oblak (2 000–5 000 buněk) σ **0,0838 m** — tedy
největší jistotu ze všech — zatímco jeho skutečná chyba byla 0,225 m proti 0,100 m u velkého oblaku.
Byl si nejjistější tam, kde se nejvíc mýlil. Po opravě jsou tyhle oblaky buď zahozené stropem σ, nebo
hlásí σ **dvojnásobnou** proti silnému důkazu.

#### Jak

Skóre je **normovaný podíl** souhlasících buněk (`S = Σ wᵢ·sgnᵢ / Σ|wᵢ|`), takže o velikosti vzorku
za sebou neví nic — a σ odvozená z jeho zakřivení × **konstantní** `α` to neví taky. Oprava zavádí
**váhu informativního důkazu**: buněk, které při posunu o krok derivace **změní verdikt**. Buňky
daleko od okraje souhlasí u každého kandidáta (trávník na trávníku sedí, ať posuneš kam chceš), takže
nic neurčují a jen ředí procento — a právě jich malý oblak nemá.

```
alphaEff = Alpha · (ReferenceInformativeEvidence / E_inf)    σ ~ 1/√E_inf
```

To je přesně to, jak se chová směrodatná odchylka podílu. Naměřeno, že informativních buněk je jen
**33 %** a kolísá **374 až 17 436** (47×!) — tedy přesně ta veličina, ke které byla σ slepá.

> **Není to další ruční práh** (čehož se [Testování](#testování) bojí právem). Je to
> **přeparametrizování té, která tam už byla**: `α` bylo implicitně považováno za nezávislé na
> množství důkazu, což je u podílu chyba. Součin `α · w_ref` je jedna konstanta, stejně jako bylo
> `α` — jen teď má správné jednotky. Počet magických čísel se nezvýšil.

Směr fixuje test `HonestniSigma_ReferenceSkalujeSigmuOdmocninou` (dvojnásobná reference → √2× větší
σ, přesně).

#### Co to NEŘEŠÍ

Zbylých **1,28×** je jiná vada: cykly **nejsou nezávislé** (sousední koreluje z téhož nahromaděného
oblaku — viz [Časová korelace mezi cykly](#časová-korelace-mezi-cykly-druhá-přiznaná-aproximace)),
takže chyba není jen v hodnotě σ, ale i v počtu měření, kterými se dělí. Tuhle část oprava nepokrývá.

Odhalilo se navíc **systematické vychýlení +0,10 m** (medián hlášeného posunu 0,50 m proti pravdě
0,40 m). To je přesnost, ne nejistota — samostatná vada, dosud nezkoumaná.

> ⚠️ **Obojí se týž den večer ukázalo jinak, než tento odstavec říká.** To „zbylé" optimističnosti
> ani to vychýlení nebyly vady korelátoru: měřidlo mu účtovalo **vlastní chybu fúze**. Časová
> korelace je skutečná, ale krátká (dekorelační čas ~3 s) a je vyřešená odstupem `MinPeriod`.
> Odstavec zůstává jako záznam toho, co se tehdy vědělo — čísla a rozbor jsou
> v [Past v samotném měřidle](#past-v-samotném-měřidle-chyba-fúze-účtovaná-korelátoru).

#### Reference jako fyzikální veličina — a výchozí stav (25. 8. 2026 večer)

První podoba opravy se **nemohla stát výchozím stavem**, protože reference byla v **počtech buněk**,
a ten počet je vázaný na rozlišení gridu. Naměřeno na téže scéně (přímá cesta, výřez 9,6 m, jen
jinak hustá mříž):

| | 10 cm | 5 cm | podíl |
|---|---|---|---|
| surová váha informativních buněk | 1 536 | 6 144 | **4,000** |
| informativní důkaz [m²·log-odds] | 15,36 | 15,36 | **1,000** |
| σ těsné osy | 0,1768 m | 0,1768 m | **1,000** |

Buněk je čtyřikrát víc, i když robot nevidí ani o kousek víc světa — jsou to **tytéž hloubkové
pixely rozkrájené jemněji**. Reference naměřená při 5 cm by tedy při 10 cm znamenala čtyřnásobné
množství informace a σ by vyšla poloviční. Léčba je násobení **plochou buňky**: informativní důkaz
se měří v **m²·log-odds** (`CorrelationScorer.InformativeEvidence`, dřív `InformativeWeight`).
Přepočet staré hodnoty: `počet × plocha buňky`, tedy `15000 × 0,0025` = **37,5**.

> **Krokem derivace `h` se schválně NEDĚLÍ**, i když pásmo informativních buněk má šířku `2h`.
> Právě tahle závislost totiž vykrátí `σ ~ √h`, kterou má „tent" skóre (zakřivení ~ `1/h`) — past,
> kterou [Testování](#testování) i dokumentace `CorrelationCovariance` dosud přiznávaly slovy
> „obě se ladí **spolu** a změna kroku přepočítá všechny sigmy". **Naměřeno:** bez škálování
> σ 0,1342 → 0,1897 m při kroku 0,30 → 0,60 m, tedy přesně √2; se škálováním **0,1768 m v obou
> případech**, přičemž důkaz vyšel 11,52 → 23,04 m²·log-odds (přesně 2×). Vada zmizela mimochodem.

Obojí drží testy `HonestniSigma_ReferenceNezavisiNaRozliseniGridu` a `…NaKrokuDerivace`; stará
hodnota `15000` na příkazové řádce skončí výjimkou z `Validate()`, ne tichým nesmyslem.

**Stav: ZAPNUTO ve výchozím stavu** (`ReferenceInformativeEvidence = 37,5`, rozhodnutí 25. 8. 2026 —
viz [decisions.md](decisions.md)). Součin `Alpha · ReferenceInformativeEvidence` nastavuje jen
absolutní škálu, přesně jako předtím `Alpha` sama, takže zapnutím nevzniká žádná nová vazba na
scénu — jen σ začne vědět o množství důkazu. Původní chování s konstantní `Alpha` se vrátí
`mapcorrref=0` (A/B). **Pozor:** to je *podmínka č. 1 posunutá, ne splněná* — korekce naostro dál
gatuje zbytek (viz [decisions.md](decisions.md)).

Co zůstává vázané na rozlišení gridu: `MinEvidenceCells` (400 buněk) a `SigmaFloorM` (0,05 m).
Nic neškálují, takže σ nelžou — ale je to tatáž vada, jen v prahu.

## Otevřené úkoly (→ registr)

Stav a data vede [registr úkolů](ukoly.md); tady je jen seznam, co se téhle oblasti týká. U delších
bodů zůstává pod odrážkou původní rozbor (čísla a postup platí dál) a analytické podsekce níž
(estimátor proložení, testovací mapa, `NoPair`, proložené přímky) patří k týmž tématům.

- **[Šířkový nesouhlas vyskočil na 0,23 m — měřil se proti filtru, ne proti mapě](ukoly.md#lok-sirkovy-nesouhlas-proti-filtru)** —
  po zavedení okna 400 ms + kompenzace pohybu vyskočil `|šířkový nesouhlas|` přijatých koridorů
  z **0,046 m na 0,230 m**, zatímco ostatní ukazatele se zlepšily (příčný nesouhlas 0,007 m,
  chyba polohy p50 0,036 m, `NoPair` 20 → 1); regrese to nebyla — ani cena okna, ani chyba
  v kompenzaci — šířkový nesouhlas se měří proti **filtru šířky**, ne proti mapě, a to, co vyskočilo,
  je jeho zaostávání na rozšiřující se cestě. Rozbor:
  [Šířkový nesouhlas byl zaostávání filtru](#šířkový-nesouhlas-byl-zaostávání-filtru-ne-regrese-23-8-2026).

- **[Koridor za jízdy propadal v 92 % cyklů](ukoly.md#lok-koridor-za-jizdy-propada)** — „za jízdy
  koridor skoro nic nepošle, hranice se sbíhají"; vada v kódu žádná nebyla, obě složky mají příčinu
  mimo detektor: `NoPair` spravilo párování kamer, a „nerovnoběžnost ~11°" byla **nálevka v testovací
  mapě** (rozšíření 1 → 3 m na 10 m dává přesně 11,42°). Nad mapou s konstantní šířkou je to
  **100 % `Ok` po prvních 60 s** a nerovnoběžnost p50 **0,086°**. Rozbor je níže v témž bodě.

  > ⚠️ **Tenhle bod už dvakrát někoho spletl:** hlavička říkala „neopraveno", ale rozbor pod ní
  > stejný nález rušil. Když je pod bodem rozbor, platí rozbor, ne nadpis — a stav teď vede jen
  > registr. Totéž se stalo u „regrese šířkového nesouhlasu".

  Původní měření a rozbor (ponecháno, protože čísla i postup platí): za 40 s jízdy dalo měření jen
  **35 ze 411** cyklů (8 %). Za tím číslem se skrývají **tři různé věci** a žádná z nich nakonec
  není vada detektoru:

  | důvod | podíl | co to je |
  |---|---|---|
  | `NoPair` | ~60 % | druhá kamera nemá snímek v okně 60 ms (`MaxCameraSkewMs`) |
  | `NotParallel` ~68° | 99 cyklů | robot **stojí v cíli na konci cesty** — legitimní, cesta tam končí |
  | `NotParallel` ~11° | 36 cyklů | **vada** — za plné rychlosti, těsně nad prahem 10° |

  **`NoPair` je zdaleka největší ztráta** a není specifická pro jízdu — stejný podíl má i stojící
  robot. Koridor potřebuje dvojici snímků, protože každá kamera vidí jen jednu stranu; víc než
  polovina snímků partnera v okně 60 ms nenajde.

  **Konec cesty** (robot zaparkovaný v cíli, 18 z 40 s běhu) dává hranice symetricky **rozbíhavé**
  (levá −29°, pravá +27°) a málo inlierů (43/42). Zamítnutí je správně — koridor tam není. Do
  statistiky „za jízdy" to ale nepatří, protože robot nejede.

  **Skutečná vada** je v úseku 12–20 s, kdy robot jede 1,2 m/s po rovné cestě: nerovnoběžnost sedí
  ustáleně na **10,8–11,4°**, tedy **těsně nad prahem**, a koridor se vypne úplně (v okně 12–18 s
  ani jedno přijaté měření). Geometrie je symetrické **sbíhání**: levá +5,1°, pravá −6,2°, zatímco
  mapa hlásí cestu rovně vpřed (0,0°). Inlierů je přitom **víc** než u přijatých cyklů (231/226
  proti 167/126).

  **Původní hypotéza (systematická chyba zpětné projekce rostoucí s dosahem) je VYVRÁCENÁ.**
  Ověřil ji test `BoundaryStraightnessTests`: dokonale rovná hranice na rovné zemi, promítnutá
  skutečnou montáží kamer a zpětně přepočtená přes `ColorPixelTo3D`, zůstane rovná — směr do 1°,
  body do 5 cm od přímky, a `CorridorFinder` z toho udělá koridor s nerovnoběžností pod 2°
  a šířkou 2,00 m. Směr navíc nezávisí na dosahu (blízká část 1–2,5 m vs. celá 1–6 m se liší
  o méně než 1°). **Geometrie od pixelu k metrickému bodu tedy neohýbá nic.**

  **Kde selhání skutečně je — podle polohy na trase** (X kladné = východ, křižovatka u X ≈ +1,5 m,
  slepý konec u X ≈ −11,5 m):

  | úsek | dvojic | přijato | nerovnoběžnost p50 |
  |---|---|---|---|
  | X 0..+2 m (u křižovatky) | 39 | **36** | 86° (zbytek) |
  | X −2..−8 m (**rovný otevřený úsek**) | 29 | **0** | **11,3°** |
  | X −12..−10 m (slepý konec) | 29 | 3 | 55° |

  Není to tedy křižovatkou — u ní to naopak funguje. Selhává to **na rovném otevřeném úseku**,
  a to stoprocentně.

  **Nebyla to vada, byla to nálevka v testovací mapě.** Ten „rovný otevřený
  úsek" rovný není. Počátek lokální ENU roviny je střed obálky uzlů, tedy `mapX = −11,5 m`, takže
  `appX = mapX + 11,5`. Úsek `appX −2..−8 m` odpovídá `mapX −13,5..−19,5 m` — a to leží **celé
  uvnitř úseku D** (`mapX −13..−23`), což je nálevka rozšiřující se z 1 m na 3 m na délce 10 m.
  Ta dává hranicím vůči sobě `2·atan(1/10)` = **11,42°**, zatímco naměřeno bylo **11,3°**. Sedí to
  na 1 %, a vysvětluje to i „symetrii" (±5,1° / ∓6,2° kolem osy) i to, proč tam bylo **víc** inlierů
  než u přijatých cyklů — proložení bylo v pořádku, jen geometrie nebyla rovnoběžná.

  Potvrzeno i z druhé strany: nad `OSM/SyntetickyRovny.osm` (skutečně konstantní šířka) dá stejné
  měření **100 % `Ok` po prvních 60 s** a nerovnoběžnost p50 **0,086°**. Rozbor gate a nálevky:
  [Gate rovnoběžnosti je v pořádku](#gate-rovnoběžnosti-je-v-pořádku-násypka-v-testovací-mapě-není-realistická-24-8-2026).

  **Co ukazují syrová data.** Zaznamenané hraniční body (`PathEdge.LeftPoint/RightPoint`
  v `CameraFrame`) **neleží na přímce**: největší odchylka od proložené přímky má medián 0,45 m
  u stojícího robota a **1,28 m** za jízdy (odlehlé až 5 m). Po pásmech vzdálenosti se hranice
  vějířovitě rozbíhá — na rovném úseku je pravá hranice v pásmu 5–6 m na Y = −4,0 m, ačkoli cesta
  je 2 m široká. Vzdálená část hranice je prostě špatně. Chyba dosahu by bod posunula *podél*
  paprsku (poměr Y/X by zůstal), tady se mění směr — takže jde o **špatný sloupec z detektoru
  hran**, ne o špatnou hloubku.

  **Změřeno proti mapě: není to ohyb, je to ROSTOUCÍ ROZPTYL.** Každý detekovaný hraniční bod
  se promítl **skutečnou pózou** (`GroundTruthMsg`, tedy bez chyby lokalizace) do světa a porovnal
  s okrajem vozovky podle mapy. 12 631 bodů z rovného úseku:

  | vzdálenost | n | medián | p10 | p90 | dál než 5 cm |
  |---|---|---|---|---|---|
  | 0–1 m | 5890 | +0,01 m | −0,04 | +0,08 | 20 % |
  | 2–3 m | 1246 | +0,03 m | −0,19 | +0,24 | 65 % |
  | 5–6 m | 530 | +0,01 m | −0,26 | +0,31 | 77 % |
  | 9–10 m | 30 | −0,07 m | −0,63 | +0,40 | 83 % |

  (kladné = bod leží ven z cesty, záporné = dovnitř)

  **Medián sedí na okraji vozovky v každé vzdálenosti** — systematický posun tam není žádný.
  Roste jen **rozptyl**: z ±5 cm na metru na −0,6/+0,4 m na deseti metrech. Hranice tedy není
  ohnutá, je čím dál rozmazanější.

  Tím padá i „symetrické sbíhání" jako geometrický jev — to, co se měřilo v `DirectionLeftRad`
  /`DirectionRightRad`, je **volba RANSACu** mezi rozptýlenými vzdálenými body, ne skutečný ohyb.

  **Proč to shodí koridor.** RANSAC má jeden práh inlierů (`InlierThresholdM = 0,10 m`) pro celou
  hranici. Do 1 m je uvnitř prahu skoro všechno, nad 3 m je mimo něj většina bodů. Když se do
  proložení dostane hodně vzdálených bodů, RANSAC se může chytit náhodného zarovnání dvou z nich —
  a výsledný směr je pak libovolný. Odtud „delší hranice = víc zamítnutí" i to, že směr vychází
  ustáleně 11°, ale bez fyzikálního významu.

  **Náprava (částečná; registr: [práh inlieru úměrný vzdálenosti](ukoly.md#lok-koridor-prah-inlieru-podle-vzdalenosti)):** práh inlieru v RANSACu je nově **úměrný vzdálenosti bodu**
  — `InlierThresholdM + InlierThresholdPerMeter · r`, výchozí `0,10 m + 0,15 m/m`. Rozhoduje se tím
  na správném místě (ve vyhodnocení inlierů), ne ořezáním vstupu. Implementováno jako přetížení
  `RANSAC.LinearRegresion` s `Func<Point2D, double>` místo konstanty; nula = původní chování.
  Za běhu jde zkoušet parametrem `corridortol=konstanta,přírůstek`.

  > **⚠️ RANSAC je nedeterministický.** `RANSAC<T>.Compute` používá **neseedovaný `new Random()`**,
  > takže tentýž vstup dá pokaždé jiný výsledek. Nad týmiž 421 dvojicemi kolísá počet přijatých
  > koridorů o ±8. **Jedno měření na variantu proto nic neznamená** — a než jsem to zjistil, stihl
  > jsem z jednotlivých běhů vyvodit dva závěry, které neplatily. Všechna čísla níž jsou průměr
  > z 12 opakování. Vedlejší důsledek: **replay hranové lokalizace není reprodukovatelný**, což jde
  > proti zbytku projektu (`DeterministicNoise`, `ComparisonTarget`) — registr:
  > [RANSAC je nedeterministický](ukoly.md#lok-ransac-nedeterministicky).
  >
  > ✅ **Od 30. 9. 2026 je RANSAC seedovaný** (`RANSAC<T>.Seed`, výchozí `RANSAC.DefaultSeed`,
  > v koridoru `CorridorConfig.RansacSeed`; `null` = staré chování): generátor se zakládá s pevným
  > semínkem při **každém** výpočtu, takže tentýž vstup dá tentýž koridor nezávisle na tom, co se
  > počítalo předtím, a replay je reprodukovatelný (dva běhy `corridorfit` nad `20260918-154028.rec`
  > se liší jen časem na dvojici). `corridorfit --rep=` dál opakuje, ale **pokaždé s jiným
  > semínkem** (1. opakování = to, co počítá runtime), takže rozpětí zůstává mírou citlivosti na
  > losování — jen je teď reprodukovatelné. Hlídají to testy `TentyzVstup_DaTentyzKoridor`
  > a `RuznaSeminka_DajiRuznyVysledek_TakzeSeminkoNecoResi`. Starší čísla v tomto dokumentu jsou
  > z doby před seedováním.

  Sweep nad **týmiž daty** (421 dvojic, záznam `20260823-084807`, 12 opakování na variantu):

  | přírůstek [m/m] | Ok (rozpětí) | NotParallel (rozpětí) |
  |---|---|---|
  | 0 (původní) | 158,9 (156–162) | 244,8 (242–249) |
  | 0,05 | 166,4 (162–171) | 236,7 (233–243) |
  | 0,10 | 169,2 (167–173) | 234,6 (232–237) |
  | **0,15** | **175,8 (171–180)** | **230,9 (227–235)** |
  | 0,20 | 169,7 (165–174) | 242,2 (237–246) |
  | 0,30 | 155,2 (151–158) | 259,2 (256–264) |

  Přínos **+11 % přijatých, −6 % `NotParallel`**; rozpětí se s původním stavem nepřekrývají, takže
  to není šum. Nad 0,20 se to prudce láme — práh už je tak volný, že projde i nesmysl.

  **Dvě hypotézy, které padly** (obě měřeny týmž způsobem):

  - **Vážené proložení konsenzuální sady 1/σ²** — Ok 163,4 (160–168), `NotParallel` 241,2, tedy
    v překryvu s původním stavem; v kombinaci se škálovaným prahem dokonce **horší** než práh sám.
    Sweep síly vážení (poměr vah 1 m : 8 m od 11:1 do 54:1) nepomohl v žádném nastavení.
    **Proč:** vzdálené body jsou sice nejistější, ale jsou to zároveň jediné, co určuje **směr**
    přímky. Jejich potlačením se zkrátí efektivní základna a směr zašumí víc, než kolik se získá.
    Implementace vrácena; vzorce jsou tytéž jako `Line2D.LinearRegesion`, jen s vahami místo počtu.
  - **Velikost vzorku pro hypotézu** (`ModelSamplePoints`, do 23. 8. 2026 natvrdo 3) — vzorek 2 až 50
    nezmění nic (20 bodů: Ok 162,2, `NotParallel` 245,2, tedy plný překryv s původním stavem).
    **Proč:** výsledná přímka se prokládá **přes celou konsenzuální sadu**, takže šum vzorku se do
    ní vůbec nepromítne — vzorek jen rozhoduje, která sada vyhraje, a bez hrubých outlierů najde
    skoro každý podobnou. Parametr v konfiguraci zůstal (bylo to magické číslo) a hlídá to test.

  Zvednout práh `MaxParallelErrorRad` je naopak zametení pod koberec: chyba by se promítla do
  měřené šířky a osy.

### Estimátor proložení: ze tří kandidátů obstál jeden (24. 8. 2026)

Podnět z jiné session: *RANSAC by měl méně vážit vzdálené a odlehlé body*. Vážení podle
vzdálenosti bylo ale změřeno už 23. 8. a propadlo (viz výše). Zbývalo tedy prověřit tři jiné
hypotézy — všechny v `CorridorFinder.Fit`, tedy v **proložení konsenzuální sady**, ne v RANSACu:

| hypotéza | výsledek |
|---|---|
| **Přehradlování** sady po proložení (LO-RANSAC) | **potvrzeno, zapnuto** (`RegatePasses = 2`) |
| **Ortogonální regrese** (TLS) místo osové | zamítnuto — bez přínosu |
| **Huberova váha na reziduu** (ne na dálce) | zamítnuto — nad 1,0 principiálně no-op |

**Přístroj: `ARBot.Analyze corridorfit`** (`--synth` proti známé pravdě, nad záznamem proti
skutečným bodům). Nad záznamem se **nepočítají body znovu z hloubky** — berou se metrické body,
které v záznamu už jsou (`CameraFrame.PathEdges`, formát ≥ 5), takže se měří přesně ten stupeň,
který se mění.

**Referencí přesnosti je šířka proti mapě** (`RoadCorridorMsg.MapWidth`), ne rezidua. Rezidua měří
jen self-konzistenci a jde je „zlepšit“ tím, že se přijmou jen snadné snímky — což se při ladění
skutečně stalo (viz Huber níž).

#### Přehradlování: −8 až −15 % v chvostu chyby šířky

Konsenzuální sada vzniká proti hypotéze ze tří bodů, tedy proti přímce, která nese jejich šum.
Po proložení je přímka lepší, ale sada se s ní už nepřehradluje — body, které hrubá hypotéza
minula, zůstanou venku. Dvě další iterace `přelož → přehradluj` je přiberou.

| záznam | \|šířka−mapa\| p90 | p50 | přijatých |
|---|---|---|---|
| `20260822-104759` | 0,0526 → **0,0446** (−15 %) | 0,0377 → 0,0368 | 472 → 472 |
| `20260822-104827` | 0,0453 → **0,0400** (−12 %) | 0,0321 → 0,0315 | 410 → 410 |
| `20260822-105031` | 0,0192 → **0,0175** (−9 %) | 0,0076 → 0,0072 | 476 → 476 |
| `20260822-105003` | 0,0181 → **0,0166** (−8 %) | 0,0077 → 0,0070 | 475 → 475 |

Čtyři záznamy ze čtyř, 6 opakování na variantu. **Bez selekčního efektu** — počet přijatých cyklů
je u všech variant totožný, takže se neporovnávají jiné snímky. Zlepšuje se hlavně **chvost**, tedy
snímky, kde proložení sedělo špatně; medián se hýbe málo. Cena 0,072 → 0,087 ms na dvojici.

**Rezidua se přitom mírně zhorší** (0,0713 → 0,0720 m), a přesnost proti mapě se zlepší. Je to
učebnicová ukázka, že rezidua nejsou přesnost: přímka proložená přes víc bodů jimi prochází o chlup
dál, ale odpovídá realitě lépe. Kdyby se optimalizovalo na rezidua, tahle změna by se zamítla.

> **⚠️ Otevřená výhrada.** Nad `20260822-100403` (jediný záznam, kde koridor skutečně propadá —
> 112 z 258 `Ok`, 87 `NotParallel`) přehradlování **zhoršilo nerovnoběžnost** 3,45° → 4,7° při
> stejném počtu přijatých. Ten záznam ale **nemá mapovou referenci** (`RoadCorridorMsg` v něm
> není), takže nejde rozhodnout, jestli je to ztráta přesnosti, nebo jen jiná self-konzistence.
> **Otevřený úkol:** změřit přehradlování na záznamu, který je zároveň těžký **a** má mapu (nebo
> ground truth). Do té doby je `RegatePasses = 2` podložené jen na lehkých úsecích.

#### Ortogonální regrese: vada je skutečná, ale numericky bezvýznamná

`Line2D.LinearRegesion` minimalizuje rezidua **podél jedné osy** (podle `|dx| > |dy|` vybere x nebo
y), zatímco hradlování inlierů i výsledná sigma se měří **kolmou** vzdáleností. Estimátor tedy
neminimalizoval to, co se vyhodnocuje, a ta osová větev je navíc **nespojitá** — u přímky blízko
±45° se přepíná mezi dvěma různými proloženími.

Obojí platí, a **nezáleží na tom**:

- Chyba šířky proti mapě je s TLS **o chlup horší** ve třech ze čtyř záznamů (0,0080 vs 0,0076;
  0,0078 vs 0,0077; 0,0325 vs 0,0321 m).
- Na sweepu 35–55° se nejhorší chyba směru liší **0,021° vs 0,018°** (test
  `PriUhluKolem45_jeOrtogonalniStabilnejsiNezOsova`).

**Proč:** při základně řádu metrů a šumu řádu centimetrů dají oba estimátory skoro tutéž přímku,
takže se přepíná mezi dvěma **téměř totožnými** proloženími. Atenuační vychýlení osové regrese je
ze stejného důvodu pod 2 %. Přepínač (`CorridorConfig.FitMode`) v kódu zůstal, aby to nikdo nemusel
měřit znovu od nuly; výchozí stav je osový.

#### Huberova váha: nad 1,0 je to no-op, a i pod ní jen výměna výtěžku

Huber na **reziduu** je jiná věc než vážení podle **dálky**: potlačí bod, který *nesouhlasí*, ne bod,
který je *daleko* — vzdálený bod na přímce si plnou váhu podrží, takže se základna nezkrátí. Rezidua
se přitom normalizují **vlastní tolerancí bodu** (týž rostoucí prah, jakým se hradlují inliery).

Jenže právě z toho plyne, že to **nemůže zabrat**: hradlování pouští do sady jen body s reziduem pod
**1,0** násobku tolerance, takže při `k = 1,5` mají uvnitř sady všechny body váhu přesně 1. Měření to
potvrdilo — výsledek k nerozeznání od neváženého, jen 1,4× dražší. Aby váha zabrala, musí být `k`
pod 1,0, a to už není robustní odhad, ale potlačování legitimního šumu.

A i pak to není přínos. `k = 0,4` + přehradlování dalo nad `20260822-100403` nerovnoběžnost **1,75°
místo 3,39°** — ale **za cenu 90 přijatých cyklů místo 112**. To je výměna výtěžku za
self-konzistenci, ne důkaz přesnosti: na záznamech s mapovou referencí Huber přesnost nezlepšil
vůbec. Zůstává vypnutý, cena je 0,10–0,19 ms na dvojici proti 0,072 ms.

#### Co z toho platí obecněji

- **Rezidua nejsou přesnost.** Změna, která zlepší přesnost proti mapě, může rezidua zhoršit — a
  naopak. Ladit na rezidua znamená ladit na self-konzistenci.
- **Méně přijatých při lepší geometrii není zlepšení**, dokud se neukáže na nezávislé referenci.
  Přísnější filtr vybere snadné snímky a všechna self-konzistenční čísla se zlepší „samy“.
- **Rozpětí mezi opakováními je povinné.** Poolované percentily přes všechna opakování původně
  ukazovaly u přehradlování „−12 % chyby směru“ na syntetice; po rozpadu na opakování se rozpětí
  překryla a zbylo nic. RANSAC je nedeterministický, jedno číslo na variantu lže.
- **Syntetika s laskavým prahem nediskriminuje.** Práh 3σ pustí prakticky vše, takže přehradlování
  nemá co přibrat a všechny varianty vyjdou stejně (300/300 `Ok`). Rozdíly se objevily až nad
  záznamem, kde je rozložení bodů skutečné.

### Nová testovací mapa: 60 s bez jediného zamítnutého cyklu (24. 8. 2026)

Krok „delší rovná testovací mapa" odložený od 23. 8. **Hotovo:**
[`OSM/SyntetickyRovny.osm`](../OSM/SyntetickyRovny.osm) — jeden rovný úsek **160 m, konstantní
šířka 2,0 m**, žádná křižovatka, žádný slepý konec, žádná změna šířky.

Naměřeno nad 70s bezobslužným během (záznam `20260824-113019`, `corridor=true`, jinak výchozí):

| údaj | nová rovná mapa | stará `SyntetickyKoridor.osm` |
|---|---|---|
| přijatých koridorů | **921 z 962 (95,7 %)** | 178 za 40 s |
| **0–60 s** | **100 % Ok (822 cyklů)** | — |
| chyba šířky proti mapě | p50 **0,002** / p90 0,007 m | p50 0,009 / p90 0,031 m |
| příčný nesouhlas | p50 **0,001** / p90 0,003 m | p50 0,305 m |
| nerovnoběžnost hranic | p50 **0,086°** | p50 1,0–2,4° |
| rezidua proložení | p50 0,027 m | p50 0,027 m |
| inliery (L / R) | ~267 / ~270 | ~198 / ~156 |

Podstatné není jen „5× víc měření", ale že **prvních 60 s neprojde ani jeden zamítnutý cyklus** —
statistika tedy není vybíraná a nemusí se dělit po úsecích. Nerovnoběžnost 0,086° zároveň potvrzuje,
co bylo dřív jen odvozené: na konstantně široké cestě je nerovnoběžnost **čistý signál kvality
proložení**, a práh 10° je proti němu volná pojistka o dva řády.

Záznam nese `GroundTruthMsg`, takže je vidět i skutečná chyba lokalizace: poloha p50 0,074 m, kurz
p50 0,119°. Zajímavý detail — příčný nesouhlas koridoru je 1 mm, ale chyba polohy 74 mm. Ta chyba je
tedy skoro celá **podélná** (drift odometrie ve směru jízdy), a na tu je koridor na rovné cestě
strukturálně slepý: rovná cesta vypadá stejně o metr dál i o metr blíž.

**Netriviální věc, kterou to odhalilo:** robot startuje ve **středu obálky uzlů** — počátek lokální
ENU roviny zakládá `ARBotRuntime.BuildOriginFromMap` jako střed bounding boxu sítě. Z mapy dlouhé
*L* je proto ve směru jízdy k dispozici jen *L/2*. První verze mapy byla 80 m a robot vždy dojel
přesně na 40 m a otočil se — vypadalo to jako vada navigace, ale byl to korektní příjezd do cíle.
Pravidlo pro další testovací mapy: na *N* sekund čisté jízdy při rychlosti *v* je potřeba cesta
dlouhá `2·(N·v + 10 m)`; těch 10 m je dohled kamery za konec.

K mapě patří dvojnice [`SyntetickyRovnyPosunuty.osm`](../OSM/SyntetickyRovnyPosunuty.osm) pro
`visionmap=` — **tuhá** translace +0,60 / −0,40 m, tedy poprvé falsifikovatelná předpověď pro
`MapCorrelator` (musí najít `(dx, dy) = (−0,60, +0,40) m, φ = 0`). Podrobně
[virtual-hw.md](virtual-hw.md#dvě-posunuté-dvojnice-a-k-čemu-je-která).

Obě mapy hlídá test `SyntetickeMapyTests` (7 testů) — geometrie, konstantní šířka **i mezi uzly**
(přes `RoadScene.IsRoad`, tak jak ji vidí kamera), žádná křižovatka, a u dvojnice že je posun
u všech uzlů tentýž vektor. Mapa je měřicí přístroj; obě ty vlastnosti se u staré mapy nedodržely
a stálo to práci.

#### Přeměření estimátorů nad novou mapou: rozdíl je NULOVÝ

Nová mapa navíc umožnila zpřesnit samotnou referenci. Dosud se přesnost šířky měřila proti
`RoadCorridorMsg.MapWidth` — a to **není šířka z mapy**, ale výstup `RoadWidthFilter.Estimate`,
tedy filtr, který se z měření **učí**. Měřit přesnost proti něčemu, co měření samo ovlivňuje, je
mírně kruhové. Nad rovnou mapou to potřeba není: šířka je známá (přesně 2,000 m) a osa je přesně
`y = 0` v lokálním ENU, takže `corridorfit --truewidth=2.0 --axisy=0` porovnává **proti pravdě**
(příčnou polohu a kurz proti `GroundTruthMsg`; kamery renderují z ground truth, takže chyba proti
pravdě je chyba *měření*, ne chyba lokalizace).

Výsledek nad `20260824-113019` (961 dvojic, 12 opakování na variantu):

| varianta | Ok | \|šířka−pravda\| p50 / p90 | \|příčně−pravda\| p50 / p90 | \|kurz−pravda\| p50 | ms |
|---|---|---|---|---|---|
| výchozí (osová, bez přehradl.) | 921 | 0,0176 / 0,0238 | 0,0030 / 0,0055 | 0,079° | 0,091 |
| osová + přehradl. 2× | 921 | 0,0176 / 0,0238 | 0,0030 / 0,0055 | 0,079° | 0,081 |
| ortogonální | 921 | 0,0176 / 0,0238 | 0,0030 / 0,0055 | 0,079° | 0,090 |
| ortogonální + přehradl. 2× | 921 | 0,0176 / 0,0238 | 0,0030 / 0,0055 | 0,079° | 0,086 |
| Huber k=1,5 (± přehradl.) | 921 | 0,0176 / 0,0238 | 0,0030 / 0,0055 | 0,079° | 0,230 |

**Všech šest variant je bit za bit stejných.** Není to vada nástroje — s `--huberk=0.25` se čísla
pohnou (Ok 922, šířka 0,0172). Mechanismus je jednoduchý a je vidět v tabulce výš: **inlierů je 270
při 265–270 bodech**, tedy inliery jsou *všechny* body. Konsenzuální krok je pak no-op a každá
varianta se redukuje na „prolož přímku všemi body". Ze stejného důvodu **zmizel i nedeterminismus
RANSACu** (`Ok` 921–921 přes 12 opakování) — disciplína „měř každou variantu 12×" je potřeba jen na
těžkých datech.

> **⚠️ `RegatePasses` je no-op a vrátilo se na 0.** Jeho jediné příznivé měření (−8 až −15 %
> v chvostu, čtyři záznamy z 22. 8.) bylo proti **filtru šířky**, tedy proti té mírně kruhové
> referenci. Proti pravdě je efekt přesně nulový — a to i nad **hlučnými** daty
> (`grassrough=0.12`, rezidua 0,0853 m), tedy přesně tam, kde mělo smysl ho mít: LS vychýlení
> 0,0544 vs 0,0544, L1 0,0010 vs 0,0010, Tukey 0,0016 vs 0,0016.
>
> **A je jasné, proč zabrat nemůže:** práh inlieru je `0,10 + 0,15·r`, tedy na 5 m 0,85 m —
> **10× volnější než typická rezidua** (0,085 m), na 8 m dokonce 15×. Hradlování nemá co vyloučit,
> konsenzuální sada je vždy skoro všechny body (266 z ~270) a druhý průchod prokládá tytéž body
> znovu. Zabralo by to jen při **hrubých outlierech** nebo po utažení prahu. Přepínač v kódu
> zůstává, výchozí hodnota je 0.

**Nový nález: šířka má systematickou odchylku +18 mm.** Měřená šířka je p50 2,018 m proti skutečným
2,000 m, tedy `|šířka − pravda|` p50 **0,0176 m**. Proti filtru přitom vycházelo 0,002 m — filtr tu
odchylku **schoval devítinásobně**, protože se ji naučil. Je to přesně ta kruhovost výše, teď
vyčíslená. Příčná poloha a kurz jsou naopak v pořádku: **3,0 mm** (p90 5,5 mm) a **0,079°**.

#### Odkud je těch +18 mm: nejmenší kvadráty sledují průměr, medián sedí správně

Nalezeno hned poté (`ARBot.Analyze edgebias`). Rovná mapa má hranice přesně na `y = ±1,0 m`, takže
každý hranový bod jde přes ground truth pózu převést do ENU a odchylku od okraje přečíst přímo
(256 302 bodů; pózu **musí** dodat `GroundTruthMsg`, ne `PoseAtCapture` — to je odhad fúze).

| kamera / hranice | n | medián | **průměr** | p90 |
|---|---|---|---|---|
| Left / levá (použitá) | 124 073 | −0,0018 | **+0,0024** | +0,0333 |
| Right / pravá (použitá) | 127 225 | +0,0009 | **+0,0109** | +0,0562 |

(kladné = bod leží *ven* z cesty)

**Surové body chybu nemají** — součet mediánů je −0,9 mm, tedy implikovaná šířka 1,999 m. Ale
rozdělení je **zešikmené**: p10 je −0,011 a p90 +0,046, tedy dlouhý chvost *ven* z cesty. Součet
**průměrů** je proto **+13,3 mm** — a metoda nejmenších kvadrátů sleduje průměr, ne medián. Zbytek
k naměřeným +18 mm dodá hradlování, které ustřihne vnitřní chvost a průměr posune ještě dál ven.

To zároveň vysvětluje, proč se to dřív nenašlo: měřilo se mediánem (*„medián sedí na okraji vozovky
v každé vzdálenosti"*, 23. 8.) — a to platí. Proložení ale medián nepoužívá.

**Ověřeno opravou.** Robustní proložení má odchylku srazit, a srazí:

| varianta | \|šířka−pravda\| p50 / p90 | \|kurz−pravda\| | nerovnob. | Ok | rezidua | ms |
|---|---|---|---|---|---|---|
| výchozí (osová LS) | 0,0176 / 0,0238 | 0,079° | 0,082° | 921 | 0,0271 | 0,087 |
| **Huber s MAD, k=1,5** | **0,0061 / 0,0098** | **0,072°** | **0,078°** | **925** | 0,0280 | 0,302 |

Chyba šířky **−65 % v mediánu a −59 % v p90**, a přijatých cyklů je o 4 víc (tedy žádný selekční
efekt). Replikuje se i nad starou mapou, kde je referencí filtr: `20260822-104759` 0,0369 → **0,0231**
a nerovnoběžnost 2,40° → **1,07°**; `20260822-105031` 0,0072 → **0,0046**. Tři záznamy ze dvou map.

**Proč původní Huber nezabral** (moje chyba v návrhu z rána): normalizoval rezidua **tolerancí**
inlieru, a ta je záměrně velmi volná — na 5 m je `0,10 + 0,15·5 = 0,85 m`. Centimetrová rezidua
v jejích jednotkách vyjdou ~0,05, tedy hluboko pod jakýmkoli rozumným `k`, a váha **nikdy nezabere**.
Odtud nový přepínač `CorridorConfig.HuberUsesTolerance` (`false` = měřítko z MAD reziduí).
Mechanismus fixuje test `ZesikmenySum_vychyliNejmensiKvadraty_aleNeHuberSMAD` — na čistém příkladu
LS 11,6 mm, Huber s tolerancí 11,6 mm, Huber s MAD 0,7 mm.

> **A ještě jednou totéž poučení:** rezidua se přitom **zhoršila** (0,0271 → 0,0280) a přesnost
> se ztrojnásobila. Kdo ladí na rezidua, tuhle opravu zamítne.

#### Ještě lépe: proložení, které cílí medián (L1)

Huberova váha je v chvostu **omezená, ale nenulová** (`k·s/|r|`), takže jednostranný chvost pořád
tahá konstantní silou — proto u ní zbylo 6 mm místo nuly. Estimátory, které medián skutečně cílí,
to dorazí. Nad `20260824-113019` (961 dvojic, proti pravdě):

| varianta | \|šířka−pravda\| p50 | **vychýlení** | **rozptyl** | \|příčně\| p50 | \|kurz\| | nerovnob. | Ok | ms |
|---|---|---|---|---|---|---|---|---|
| výchozí (osová LS) | 0,0176 | **+0,0176** | 0,0111 | 0,0030 | 0,079° | 0,082° | 921 | 0,14 |
| Huber s MAD | 0,0061 | +0,0061 | 0,0067 | 0,0030 | 0,072° | 0,078° | 925 | 0,42 |
| **L1 (medián)** | **0,0014** | **+0,0014** | **0,0029** | **0,0008** | **0,069°** | **0,064°** | **926** | 0,66 |
| Tukey (utne chvost) | 0,0011 | +0,0009 | 0,0056 | 0,0011 | 0,071° | 0,113° | 926 | 1,12 |

**L1 je jasně nejlepší volba.** Vychýlení šířky **−92 %** (17,6 → 1,4 mm) a — což je proti učebnicové
intuici — **rozptyl klesl taky** (0,0111 → 0,0029). Není to tedy výměna vychýlení za rozptyl:
u zešikmeného, těžkochvostého šumu je L1 lepší v obojím. Zlepší se i všechno ostatní: příčná poloha
3,0 → **0,8 mm**, kurz 0,079 → 0,069°, nerovnoběžnost 0,082 → 0,064°, a přijatých cyklů je o 5 víc.

**Ten zbytek 1,4 mm je předpovězený.** Mediány odchylek hranových bodů jsou −1,8 mm (levá) a
+0,9 mm (pravá), součet −0,9 mm — takže dokonalé mediánové proložení má skončit ~0,9 mm od pravdy.
L1 dává 1,4 mm. Mechanismus je tím uzavřený kvantitativně, ne jen kvalitativně.

**Tukey (redescendující) není lepší**, i když má vychýlení o chlup nižší (0,9 mm): utne chvost úplně,
takže proložení stojí na méně bodech a je **nestabilnější** — rozptyl 0,0056 proti 0,0029 a
nerovnoběžnost 0,113° proti 0,064°. Pro tenhle šum je Huberův kompromis příliš mírný a Tukey příliš
tvrdý; L1 je mezi nimi správně.

Mechanismus fixuje test `L1_cili_median_ne_prumer` — na sadě, kde je průměr odchylek 14 mm a medián
0, dá LS 15,5 mm a L1 **0,0 mm**.

> **Nad starými záznamy vypadá L1 „horší"** (`104759` −0,0296 proti −0,0369 u LS, `105031` −0,0160
> proti +0,0039) — ale tam je referencí **filtr šířky**, který se to +18 mm vychýlení naučil. Opravený
> estimátor se s ním proto musí rozejít právě o tolik, a to je přesně, co se stalo: L1 sráží šířku
> o ~16–20 mm na obou. Není to protidůkaz, je to ta kruhovost ještě jednou. Rozptyl je i tam u L1
> nejmenší z celé sady (0,0092 a 0,0095 proti 0,0179 a 0,0250 u LS).

**Stav: naměřeno, ale nezapnuto** — `FitMode` zůstává `LeastSquares`. Cena je 0,14 → 0,66 ms na
dvojici (4,7×, absolutně ~0,5 % jádra při 7 Hz), takže o cenu nejde; jde o to, že je to změna
aktivního estimátoru podložená jedním simulátorem — skutečná hranice trávy se může chovat jinak.

**Otevřené:** aby šlo estimátory rozlišit i nad čistou geometrií, je potřeba záznam s **hlučnějším
proložením**.

> **⚠️ Oprava dřívějšího závěru (24. 8. 2026 odpoledne).** Původně tu stálo, že simulační parametry
> na to nestačí, protože běh s `grassrough=0.12 depthnoise=0.012` dal rezidua 0,0273 m proti 0,0271 —
> a byl k tomu i výklad o šumu hloubky podél zorného paprsku. **Obojí bylo špatně.** Ty parametry se
> tehdy **vůbec neuplatnily** (`VirtualHWOptions.Scene`, viz [virtual-hw.md](virtual-hw.md)).
> Po opravě přeměřeno — viz níž.

#### Vliv šumu scény: drsnost trávy je ta příčina +18 mm (24. 8. 2026)

Sweep nad `OSM/SyntetickyRovny.osm`, 30s běhy, proti **pravdě** (`--truewidth=2.0 --axisy=0`),
tráva v rovině (`grassheight=0`). Sloupec „vychýlení" je znaménkový medián `šířka − 2,000 m`:

| `depthnoise` | `grassrough` | rezidua p50 | **LS vychýlení** | **L1 vychýlení** | LS příčně | L1 příčně | LS nerovnob. | L1 nerovnob. |
|---|---|---|---|---|---|---|---|---|
| 0 | 0 | 0,0093 | **−0,0017** | −0,0005 | 0,0007 | 0,0005 | 0,071° | 0,067° |
| 0,003 | 0,03 *(výchozí)* | 0,0269 | **+0,0170** | +0,0012 | 0,0028 | 0,0004 | 0,074° | 0,062° |
| 0,02 | 0,03 | 0,0296 | +0,0166 | +0,0098 | 0,0028 | 0,0021 | 0,093° | 0,113° |
| 0,003 | 0,12 | 0,0856 | **+0,0542** | **+0,0009** | 0,0090 | 0,0005 | 0,427° | 0,068° |
| 0,02 | 0,12 | 0,0866 | +0,0549 | +0,0143 | 0,0084 | 0,0020 | 0,425° | 0,149° |

**Čtyři věci, a všechny jsou nové:**

1. **Šum scény rezidua řídí** — 0,0093 → 0,0269 → 0,0856 m. Dřívější tvrzení „šum na rezidua nemá
   vliv" bylo jen ta mrtvá konfigurace.
2. **Drsnost trávy je dominantní, šum hloubky téměř nic.** Zvýšení `depthnoise` ze 0,003 na 0,02
   (6,7×) změní rezidua z 0,0269 na 0,0296; zvýšení `grassrough` ze 0,03 na 0,12 (4×) je vyhodí na
   0,0856. Přesnostní podlaha koridoru je tedy daná **tvarem okraje trávy**, ne hloubkovým senzorem.
3. **Ta systematická odchylka šířky je způsobená drsností a škáluje s ní:** −1,7 mm bez šumu,
   **+17,0 mm** při výchozí 0,03 a **+54,2 mm** při 0,12. Šum hloubky na ni nemá vliv (+17,0 vs
   +16,6). Tím se uzavírá kauzální řetěz z dopoledne: **drsná tráva → zešikmené rozdělení odchylek
   hranových bodů → nejmenší kvadráty sledují průměr → šířka vyjde větší.** Bez šumu je vychýlení
   −1,7 mm, tedy v geometrii samotné žádné není.
4. **L1 to sráží na každé úrovni šumu, a tím víc, čím je horší:** +54,2 → **+0,9 mm** (60×), a
   nerovnoběžnost 0,427° → 0,068°. Jediné, co L1 neopraví, je **šum hloubky** — ten je symetrický
   per pixel, takže to není zešikmení, které by šlo zrušit; při `depthnoise=0.02` vychýlení L1
   stoupne na +9,8 až +14,3 mm.

> **Důsledek pro čísla výš v tomto dokumentu:** ono „+18 mm systematické vychýlení šířky" je
> **velikost artefaktu simulace** při výchozí drsnosti 0,03 m, ne předpověď pro skutečný HW. Na
> reálné trávě bude drsnost jiná a s ní i to vychýlení. Co se přenáší, je **mechanismus** (LS sleduje
> průměr zešikmeného rozdělení) a **léčba** (`FitMode = OrthogonalL1`) — a ta je teď podložená
> mnohem silněji: rozdíl mezi 54 mm a 1 mm při realistické drsnosti.

### Gate rovnoběžnosti je v pořádku; násypka v testovací mapě není realistická (24. 8. 2026)

Výhrada autora: *řeší se, zda jsou levá a pravá přímka paralelní — ale k čemu? V syntetickém
koridoru se jedna část cesty rozšiřuje, nezahazuje algoritmus měření právě na ní?* Zahazuje. Ale
druhá autorova výhrada rozhodla celou věc: **reálné cesty jsou typicky konstantní šířky**, takže
násypka je vlastnost testovací mapy, ne případ, na který se má algoritmus ladit.

**Zapsáno hlavně proto, aby se to nezkoumalo znovu** — a aby bylo vidět, že `NotParallel` nad
záznamem `20260822-100403` má syntetický původ.

#### Gate reálným gradientům šířky vyhoví s rezervou

Rozšíření o `Δw` na 10 m dá rozbíhání hranic `2·atan(Δw/2 / 10)`:

| rozšíření na 10 m | hranice vůči sobě | práh 10° |
|---|---|---|
| 0,25 m | 1,43° | projde |
| 0,50 m | 2,86° | projde |
| 1,00 m | 5,72° | projde |
| **2,00 m** | **11,42°** | **zamítne** |

Zamítne to až gradient 2 m na 10 m — a to je přesně úsek **D** (way 104) v
`OSM/SyntetickyKoridor.osm` (šířka 1 m → 3 m na 10 m). Reálná parková cesta se takhle nerozšiřuje;
gradienty, které se v praxi vyskytnou, projdou s několikanásobnou rezervou. **Gate zůstává na 10°
a je to správně** — na cestě konstantní šířky je nerovnoběžnost čistý signál kvality proložení,
takže tam gate dělá právě to, co má.

Pro srovnání, kolik nerovnoběžnosti dávají *konstantní* úseky: `20260822-105031` p50 **1,0°**,
`20260822-104759` p50 **2,4°**. Práh 10° je tedy 4–10× nad tím, co čistá data produkují — je to
volná pojistka, ne svazující omezení.

#### Důsledek: `20260822-100403` není dobrý benchmark

Nad tím záznamem padne `NotParallel` u 87 z 258 cyklů a vypadá to jako „těžká scéna". Měření
(`ARBot.Analyze corridorfit`, gate vypnutý, ať je vidět celá populace) ukazuje, že to tak není:

| pásmo nerovnoběžnosti | n | rezidua p50 | šířka p50 | inliery p50 |
|---|---|---|---|---|
| projde gatem (< 10°) | 115 | 0,0778 | 2,011 | 188 |
| **10–14°** (= násypka) | **51** | **0,0376** | 1,197 | **266** |
| 14–20° | 10 | 0,0944 | 0,783 | 250 |
| nad 20° | 19 | 0,1157 | 1,486 | 118 |

Pásmo 10–14° sedí přesně na předpovězených 11,42° a má rezidua **méně než poloviční** proti přijaté
populaci — nejsou to špatná proložení, je to násypka. Nad 20° je to naopak (nejhorší rezidua,
nejméně inlierů): křižovatka nebo dvě různé cesty v záběru, tam gate pracuje správně.

**Z toho plyne, co s tím záznamem:** 20 % jeho cyklů je nemeasurovatelných z důvodu, který v realitě
nenastane, takže **statistiky nad ním jsou vychýlené** a nemá se používat jako „těžký" referenční
záznam. Otevřená výhrada u [`RegatePasses`](#estimátor-proložení-ze-tří-kandidátů-obstál-jeden)
(zhoršení nerovnoběžnosti 3,45° → 4,7° právě nad tímto záznamem) tím taky ztrácí váhu: na násypce
není nerovnoběžnost metrikou kvality. Správný další krok zůstává ten z 23. 8. — **delší rovná
testovací mapa**.

#### Co se nemá dělat

Gatovat rovnoběžnost proti `RoadAxisMatch.HeadingRelRad` (tedy proti mapovému kurzu) je **kruhové**:
gate dnes běží v `CorridorFinder`, který mapu nezná, a kurz je právě to, co má koridor opravovat —
odmítalo by se měření přesně tehdy, když je lokalizace špatná. Tuhle past si projekt jednou vybral
u `MapCorrelator`: *„korekce kurzu je ve fúzi bezmocná — soft gating ji u velkých chyb udusí."*
Uvolňovat gate ani zavádět mapový gradient šířky nemá smysl, dokud se neukáže reálná cesta, které
gate vadí.

### `NoPair`: kamery nejsou svázané, párování se dívalo jen dozadu (23. 8. 2026)

Největší ztrátou koridoru byl `NoPair` (~56 % cyklů). Autor to zkusil léčit oknem 500 ms a shrnul
to trefně: *„v cca 50 % případů nepřijdou snímky do 60 ms, to je nepoužitelný"*. Měření ale ukázalo,
že příčina je jinde, než se zdálo:

| co | hodnota |
|---|---|
| rozestup vlastních snímků kamery | p50 **147 ms** (≈ 6,8 Hz, ne 30 Hz) |
| rozestup k **nejbližšímu** snímku druhé kamery | p50 21 ms, p90 70 ms, **max 136 ms** |
| kolik dvojic je do 60 ms | **86 %** |

Takže snímky *jsou* blízko sebe — problém byl, že `TryPair` se dívá **jen dozadu**
(`lastByCamera` drží poslední už přijatý snímek). Rozhoduje proto rozestup k **předchozímu**
snímku druhé kamery, který je při periodě 147 ms a náhodné fázi rovnoměrně 0–147 ms → do 60 ms
padne jen ~40 %. Odtud těch 56 % `NoPair`.

**Širší okno samo o sobě je ale past.** Body druhé kamery jsou v rámci robotu z *jejího* času;
při 1,2 m/s a 400 ms je to 0,48 m posunu. Skládat je s aktuálními bez přepočtu znamená vyrobit si
nerovnoběžnost z ničeho — přesně tu veličinu, kterou zkoumáme.

**Řešení: kompenzace pohybu.** `CorridorLocalizer.Reproject` převede body druhé kamery z rámce
robotu v jejím čase do rámce v čase aktuálního snímku podle **rozdílu** obou póz z fúze. Vstupuje
jen relativní pohyb za desetiny sekundy (prakticky odometrie), ne absolutní poloha — měření tedy
zůstává nezávislé na chybě lokalizace, což je právě to, co z něj dělá poctivý vstup do fúze.

Na téže 40s trase:

| okno | kompenzace | `NoPair` | `Ok` | `NotParallel` | přijato z cyklů |
|---|---|---|---|---|---|
| 60 ms | ne | 260 | 76 | 110 | 16 % |
| 200 ms | ano | 75 | 106 | 116 | 34 % |
| **400 ms** | **ano** | **20** | **159** | **81** | **55 %** |

Nejen že měření **ztrojnásobil**, ale i `NotParallel` **kleslo** (110 → 81) — dvojice jsou po
přepočtu konzistentnější. Kvalita přijatých je přitom lepší: šířka 1,98 m proti mapovým 1,98
a příčný nesouhlas 0,010 m.

> **Vedlejší nález, neřešeno:** kamery dodávají jen **6,8 Hz**, ačkoli `VirtualCameraOptions`
> říká 30 Hz. Kdyby jely na plný takt, byl by rozestup ≤ 17 ms a párování by nebyl problém vůbec.
> Stojí za prozkoumání, kde se ten čas ztrácí (render scény je per pixel).

### Jak ty proložené přímky vypadají (23. 8. 2026)

Statistika říkala, že přímky nejsou rovnoběžné, ale ne **jak** vypadají. `RoadCorridorMsg` proto od
verze 4 nese obě proložení jako **úsečky v rámci robotu** (`LeftFrom/LeftTo`, `RightFrom/RightTo`,
koncové body dané rozsahem inlierů) — a plní je **i u zamítnutých cyklů**, protože právě ty je
potřeba pochopit. Ve World pohledu je kreslí vrstva „Hranice cesty" (přijatý cyklus plnou tlustou
čarou, zamítnutý tenčí a průhlednější).

![Proložené přímky ve World pohledu](media/road-edges-fitlines-20260823.png)

> **Pozor:** body z kamer se kreslí vždy, ale **přímky jen s `corridor=true`** — bez něj se stupeň
> hranové lokalizace vůbec nezakládá. Stav hlásí rámeček vpravo dole
> (`prolozeni: ano / ceka se / NENI (corridor=false)`).

Přijaté cykly vypadají přesně jak mají — obě přímky běží rovně vpřed ve vzdálenosti ±1 m od osy:

```
L (0.4, 1.0) -> (4.8, 1.1)    P (0.2, -1.0) -> (7.9, -1.2)    nerovnoběžnost 2.5°
```

Zamítnuté jsou naopak **na sebe skoro kolmé**:

```
L (1.7,  3.3) -> (9.0,  0.3)  P (0.8, -0.1) -> (2.1,  2.2)    nerovnoběžnost 83.5°
L (2.9,  2.8) -> (9.4,  0.3)  P (0.8, -0.0) -> (2.0,  2.2)    nerovnoběžnost 82.7°
```

Ta „pravá" hranice běží od osy doleva (Y z −0,1 na +2,2) — je to **příčná hrana křižovatky**, ne
okraj koridoru. A „levá" míří šikmo od 3,3 m vlevo zpátky k ose, tedy protější strana rozšíření.

**A tady je pointa: většina zbývajících `NotParallel` je geometricky správně.** Rozpad podle polohy
na trase (křižovatka u X ≈ +1,5 m, slepý konec u X ≈ −11,5 m):

| úsek | Ok | NotParallel | nerovnoběžnost |
|---|---|---|---|
| X 0..+4 m (**křižovatka**) | 24 | 29 | 37–47° |
| X −4..−8 m | 9 | 8 | ~10° |
| X −8..−10 m (**rovný úsek**) | 10 | **0** | — |
| X −12..−10 m (**slepý konec**) | 0 | 49 | 71° |

78 ze 110 zamítnutí padne na křižovatku a na konec cesty, kde koridor **prostě neexistuje** —
zamítnutí je tam správná odpověď, ne vada. Na rovném úseku (X −8..−10) je nově **0 zamítnutí**;
v běhu z 22. 8. tam bylo 100 %. Zbývá pásmo X −4..−8 s ~10°, což je jediné místo, kde ještě může
být co zlepšovat.

**Přeformulování problému:** není to „koridor za jízdy nefunguje", ale „**testovací trasa je z ~40 %
křižovatka a slepý konec**". Na měření kvality lokalizace je potřeba delší rovný úsek, nebo
statistiku počítat jen tam, kde koridor podle mapy vůbec existovat může.

  **Co to vysvětlit nemůže:** párovací okno 60 ms. Posun robota vpřed směr přímky nemění vůbec
  a otočení mezi snímky je ~1,4 °/s × 0,06 s ≈ 0,1°.

  **Vizuální kontrola** je od 22. 8. 2026 v UI: overlay `"<kamera>/Hranice"` v pohledu Obrázky
  a vrstva „Hranice cesty" ve World pohledu (promítnutá ground truth pózou). Viz
  [Src/ARBot/Views/README.md](../Src/ARBot/Views/README.md).

  **Diagnostika k tomu** (doplněno týž den): `RoadCorridorMsg` verze 2 nese `ParallelErrorRad`
  a verze 3 i `DirectionLeftRad`/`DirectionRightRad` — bez nich se ze záznamu nedalo zjistit ani
  jak moc, ani která strana. V telemetrii sloupce `kor nerovnobeznost`, `kor hranice L`,
  `kor hranice P`.


- **[Korekci kurzu z koridoru přehlasuje kompas ~200:1](ukoly.md#lok-kurz-koridor-prehlasovan-kompasem)** —
  a soft gating to zhoršuje. `CorridorLocalizer` kurz posílá (`SendHeading = true`, σ podlaha 0,5°) a měří ho
  správně: při vnuceném biasu kompasu 5° hlásí nesouhlas 4,8°. Fúze se přesto nehne — chyba kurzu
  zůstane **4,96°**, tedy korekce odstraní ~1 %.

  Dvě příčiny, obě ověřené číselně (detail a tabulky:
  [virtual-hw.md → Kurz](virtual-hw.md#kurz-proč-ho-koridor-neopraví-22-8-2026)):

  1. **IMU kurz je nesrovnatelně silnější.** `VirtualImu` hlásí absolutní kurz při 100 Hz se
     σ = 1° → informace 100 deg⁻²s⁻¹ proti nominálním 12 u koridoru (3 Hz, σ 0,5°). Bez vnucené
     chyby proto vychází chyba kurzu 0,12° = 1°/√100 a **není co opravovat**.
  2. **`GateMode.Soft` korekci u velkých chyb udusí.** Nafoukne `R` o `w = NIS / práh`; tady
     NIS = (4,8/0,5)² ≈ 92 a práh χ²(1; 0,95) = 3,84, takže σ koridoru vyroste z 0,5° na **2,45°**
     a informace spadne na 0,5. Predikce zbytkové chyby 5° × 100/100,5 = 4,97°, naměřeno 4,96°.
     **Čím větší skutečná chyba, tím slabší korekce** — přesný opak toho, co je potřeba. Týká se to
     i příčné složky, tam to jen není vidět, protože polohu nikdo jiný tak tvrdě nedrží.

  Že je samotná cesta v pořádku, ukazuje běh s oslabeným kompasem (`imunoise=10,0.5`): tentýž bias
  5° klesne z 4,76° na **0,58°** a dál klesá. Problém je **relativní váha**, ne výpočet.

  **Co s tím.** Buď dát kompasu σ, které je poctivé vůči jeho *biasu* (ne jen krátkodobému šumu —
  VN100 má magnetometrický bias korelovaný v čase, ne bílý šum), nebo přidat **bias kurzu do stavu
  EKF** a nechat ho estimovat. Do té doby je korekce kurzu z koridoru dekorace — s podlahou σ kompasu
  a jeho škrcením na 1 Hz už to neplatí (viz níž „Oprava staršího tvrzení: korekce kurzu už bezmocná
  není"). Souvisí s podmínkou „honestní σ" z [decisions.md](decisions.md).


- **[Sigma korelace je slepá k množství důkazu](ukoly.md#lok-korelace-sigma-nepoctiva)** — falešná podélná jistota na cestě pod úhlem k osám gridu.
  Na šikmé **přímé** cestě vychází `SigmaLoose` konečná — 0,1848 m — přesto že přímá cesta žádnou
  podélnou informaci nenese. Je to „jistěji" než skutečná T-křižovatka (0,2943 m) a hluboko pod
  stropem `SigmaCeilingM`. Reálné cesty nejsou zarovnané s osami gridu, takže to postihuje skoro
  každou jízdu.

  **Ale: v praxi to už z velké části hlídá kontrola konkurenta na volné ose** (zjištěno finální
  review 2026-08-19). Na šikmé přímé cestě je konkurent posunutý **podél** cesty skóre remízový, a
  protože se volná osa hlídá zvlášť (viz [Přijetí, nebo mlčení](#7-přijetí-nebo-mlčení)), podélná
  korekce se **nepošle** — mitigace tu vadu mimoděk neutralizuje. Je to ale **hlídač, ne důkaz**:
  na zakřivené cestě nebo u odbočky mimo mřížku může remíza konkurenta zmizet, zatímco σ zůstane
  chybně malá, a pak se korekce pošle. Před zapnutím korekcí (fáze 3) je to proto pořád **nejzávažnější
  bod celé funkce** — jen ne tak akutní, jak tvrdila původní verze tohoto odstavce.
  Sledovat se to dá sloupcem `korel os+`: na přímé cestě má být zhasnutý, a `korel konk+` řekne,
  jestli ho zhasl strop σ, nebo právě ten hlídač.

  Naměřená data (aby je nikdo nemusel zjišťovat znovu):

  | Měření | Hodnota |
  |---|---|
  | skóre **podél** šikmé cesty, sweep ±1,0 m | rozsah **přesně 0** (plocho) |
  | skóre **napříč** šikmé cesty, tentýž sweep | rozsah 0,410 |
  | `SigmaLoose` při `HessianStepM` = 0,2 / 0,4 / 0,8 / 1,6 m | 0,1848 / 0,2613 / 0,3695 / 0,5222 |
  | surové druhé diference (šikmá cesta) | `sxx = syy = −2,9297`, `sxy = +1,4648`, `sxp = syp = 0` |

  **Potvrzeno za běhu aplikace** (2026-08-19, virtuální HW nad `OSM/HajeRovne.osm`, robot stojí,
  40 s, Release i Debug shodně). Vada není omezená na výrazně šikmé cesty: určená osa vyšla
  `93,6°`, tedy cesta leží jen **~3,6° mimo osu gridu** — a `SigmaLoose` přesto vyšla **konečná ve
  všech 69 cyklech** (≈ 0,32 m), ani jednou `+∞`. Předpoklad „na přímé cestě `korel sig+` bývá
  `+∞`" tedy v praxi neplatí skoro nikdy; stačí několik stupňů natočení.

  **Hlídač konkurenta drží — kromě malého důkazního oblaku.** Podélná korekce se nepustila v 68
  z 69 cyklů (`korel os+` zhasnutý), přesně jak popisuje mitigace. Pustila se tam, kde je oblak
  malý. Je to **třetí naměřená stopa téže vady**, ne samostatný problém — proto je popsaná tady
  a ne jako vlastní úkol. Podrobně [Proč malý oblak obelže hlídač](#proč-malý-oblak-obelže-hlídač) níž.

  **Příčina prvního cyklu dohledána — není to řídký důkaz, je to znečištěný grid** (registr: [První korelace byla chybná, protože se kurz neinicializoval](ukoly.md#lok-kurz-inicializace-ekf)).
  „Málo buněk" byla jen souběžná okolnost. Skutečný řetěz:

  1. `AsyncFusionEngine.InitializePosition` inicializovala **jen X a Y** — `Theta` ne. Kurz proto
     startoval na 0 a ke skutečné hodnotě došel až přes `HeadingMeasurement`; na `HajeRovne.osm`
     je to swing ~170°. *(Od 19. 8. 2026 už ne — viz `InitializeHeading` níž.)*
  2. `LocalNavigator` mezitím normálně fúzuje snímky do **world-ukotveného** gridu pózou v čase
     snímku. Se kurzem u nuly se obsah ukládá skoro obráceně.
  3. Pojistka na tohle existovala, ale byla **o jeden argument krátká**: `PoseJumpDetector.Check`
     dostával jen polohu a `v`. Rotace o 170° u stojícího robotu dá `moved ≈ 0`, takže skok
     nehlásila a grid se nezahodil.

  Měřená stopa v prvním snapshotu: důkaz leží **0,75–5 m za** robotem (od druhého snapshotu
  0,24–6,45 m **před** ním), a to jako zorný kužel s vrcholem u robota mířící dozadu — u robota
  úzký, s odstupem širší, tedy zápis proběhl s kurzem blízko 0°. Třída „cesta" přitom zabírá
  **5,00 m** napříč, zatímco od druhého snapshotu přesně **3,00 m** (= `roadwidth` mapy) —
  na tři metry široké cestě je 5 m důkazu geometricky nemožné, pokud jsou buňky umístěné
  konzistentně.

  Důsledek pro korelaci: `TightAxisAngle` vyjde v prvním cyklu o **−51° až −89°** mimo kolmici na
  cestu (v ustáleném stavu −6,3°), takže „lépe určená osa" míří prakticky **podél** cesty — do
  směru, který nese nejmíň informace.

  | vnuceno | 1. cyklus: příčně naměř. / oček. | odchylka osy | `korel os+` |
  |---|---|---|---|
  | 0,5 m vlevo | **−0,484** / +0,500 | −88,9° | svítí |
  | 0,5 m vpravo | **+0,394** / −0,500 | −51,4° | svítí |
  | 0,5 m vpřed | +0,095 / 0,000 | −77,1° | svítí |

  U obou příčných posunů má hlášená složka **opačné znaménko** než pravda a velikost skoro
  správnou — tedy přesně ten tvar chyby, který by fúzi odtlačil o ~1 m **špatným směrem**. Od
  druhého cyklu je všechno v pořádku.

  **Léčba** dvěma zásahy — druhý je ten podstatný:

  1. **`PoseJumpDetector` hlídá i rotaci** (viz [Zpětná vazba na grid](#zpětná-vazba-na-grid)).
     Zabírá demonstrovatelně — grid se zahodí a objeví se cyklus s `Reason = TooFewEvidence`, který
     neodešle nic. Samo o sobě to ale symptom **nesundalo**: pořád 2 ze 4 běhů chybné, protože
     detektor je *per-krok* — první volání zakládá referenci a skok hlásit nemůže, a plynulá
     konvergence kurzu se pod toleranci 5° za krok schová. Zásah zůstává správný a užitečný
     nezávisle: **abrupt** skok kurzu (korekce kurzu z korelace, znovuzachycení GPS) byl pro
     pojistku dřív neviditelný plošně, ne jen při startu.
  2. **Kurz se inicializuje** — `AsyncFusionEngine.InitializeHeading(theta, std, t)`, volaná
     z `ARBotRuntime.InitializeStartPose` místo dřívějšího `HeadingMeasurement`. Tím transient
     kurzu vůbec nevznikne, takže grid není co znečistit.

  **Naměřeno po opravě:** vnucená chyba −0,5 m napříč, čtyři běhy — první cyklus **−0,487 / −0,481 /
  −0,487 / −0,479 m** proti očekávaným −0,500 (chyba 1,3–2,1 cm), určená osa −6,3 až −6,8° (tedy
  správně, jako v ustáleném stavu), `korel os+` zhasnutý. Před opravou byl první cyklus chybný ve
  3 ze 3 běhů a hlásil opačné znaménko. Ustálený stav se nezměnil (0,5048 proti 0,5000 m).

  **Co z toho zbývá:** po zahození gridu se objeví cyklus s ~2 000 buňkami, kde `korel os+` svítí,
  i když hodnota `Dx/Dy` je správná. Není to regrese — a **není to samostatná vada**: je to táž
  slepota σ k množství důkazu, viz [Proč malý oblak obelže hlídač](#proč-malý-oblak-obelže-hlídač).

  **Příčina:** skóre **není lokálně kvadratické**. Pro cestu konstantní šířky je to „tent"
  `S ≈ 1 − k·|d|`, protože podíl nesouhlasných buněk roste s příčnou odchylkou **lineárně**. Druhá
  derivace tentu je nula všude a delta ve vrcholu, takže konečná diference vrátí `−2k/h` — odtud
  zakřivení `∝ 1/h` a `σ ∝ √h`, což je přesně to `√2` na každé zdvojnásobení kroku v tabulce výše.
  Kvadratická forma tent nepopíše: pro cestu pod 45° vyjde podélné vlastní číslo 2,07 místo nuly.
  Naměřený `sxy` je přesně **polovina** hodnoty, kterou by musel mít, aby podélný směr vyšel plochý.

  **Dvě opravy, které NEFUNGOVALY** (ať se nezkoušejí znovu):
  1. *Měřit σ směrově* místo fitu Hessiánu — 12 směrů po 15°, určená osa = směr s max informací,
     volná osa kolmá. Selhalo: `Info(θ)` je kvůli kvantizaci rastru schodovitá se širokými
     plošinami remíz (na přímé cestě je 60°–120° shodných), takže `argmax` bere první prvek plošiny
     a kolmý směr padne mimo skutečnou plochou osu. Zhoršilo to i dosud správnou přímou cestu.
  2. *Tie-break na střed plošiny* — přímou cestu opravil (90°, `SigmaLoose = ∞`), šikmou ne:
     kvantizace tam vyrábí **prohlubeň přesně na skutečné ose** (135° má 2,93 proti 4,39 u sousedů),
     takže se plošina rozpadne na dva oddělené běhy délky 2 a střed se netrefí.

  #### Proč malý oblak obelže hlídač

  Naměřeno 20. 8. 2026 nad `20260820-071801.rec` (po opravě inicializace kurzu). `#` = „tady je
  cesta", `.` = „tady cesta není", `R` = robot, vpravo = vpřed, znak = 0,5 m:

  ```
  snapshot 2 — 2 214 buněk            snapshot 7 — 18 465 buněk
                                        5,5 |                    ..
                                        4,0 |                  .......
                                        2,5 |               ............
    1,5 |                      ...       1,5 |             ..............
    0,5 |                 ........       0,5 |            ###############
    0,0 |              R #########       0,0 |            ##R############
   -0,5 |                ##.######      -0,5 |            ###############
                                        -1,5 |             #############
                                        -2,0 |              ............
                                        -4,0 |                ........
  ```

  | snapshot | buněk | podél | **napříč** | skóre při posunu 2,5 m | marže volné osy | `korel sig+` | `korel os+` |
  |---|---|---|---|---|---|---|---|
  | 2 | 2 214 | 4,41 m | **2,20 m** | 0,58 | 0,187 | **0,1412** | **svítí** |
  | 1 | 5 047 | 4,59 m | 4,68 m | 0,80 | 0,072 | 0,2309 | zhasnutý |
  | 7 | 18 465 | 7,06 m | 10,84 m | 0,82 | 0,054 | 0,2737 | zhasnutý |

  **Není to o řídkosti ani o podílu buněk mimo cestu.** Hustota je ve všech případech shodná
  (~230 buněk/m², tedy ~57 % zaplnění) a podíl buněk „mimo cestu" taky (59–65 %). Rozhoduje
  **prostorový rozsah** — a hlavně rozsah **napříč**: 2,20 m je *méně než šířka cesty* (3 m).

  Mechanismus: u velkého oblaku leží většina buněk **daleko od okraje cesty**. Ty souhlasí u
  **každého** kandidáta — trávník na trávníku sedí, ať posuneš kamkoli — takže nic neurčují a jen
  **ředí procento**. Posun o metr s procentem hne málo, konkurent zůstane blízko vrcholu a hlídač
  správně zhasne. Malý oblak žádnou takovou nudnou buňku nemá; každá jeho buňka je u okraje, tedy
  informativní, takže posun o metr hne procentem hodně → konkurent se odliší → hlídač propustí.
  Procento se ale nezhoršilo proto, že by malý oblak věděl víc, ale proto, že **nemá co ředit**.

  > **Jádro je jedno a společné s celým úkolem č. 1.** Je to jako s anketou: tři dotázaní se stoprocentní
  > shodou vypadají lépe než tři tisíce s 94 %, ale věřit se dá druhému číslu. Skóre je
  > **normalizované**, takže o množství důkazu za sebou neví nic — a σ z jeho zakřivení (× konstantní
  > `α`) to nemůže vědět taky. Proto vyjde pro malý oblak σ **menší** (0,1412 proti 0,23–0,29 m):
  > větší jistota tam, kde je podkladu nejmíň. Není to druhá vada, je to táž vada z druhé strany.

  **Léčba — viz [Honestní σ: první měření a oprava](#honestní-σ-první-měření-a-oprava-25-8-2026).**
  Přesně jak předvídáno: malý oblak dostane velkou σ a strop ho zahodí sám.

  **Rozhodnuto neopravovat zvlášť:** až se σ naučí počítat, kolik informativního
  důkazu za ní stojí, tenhle případ zmizí sám — malý oblak dostane velkou σ, strop σ podélnou osu
  potlačí a hlídač marže nebude potřeba. Opravovat to teď zvlášť by znamenalo přidat další ruční
  práh, což je přesně to, co [Testování](#testování) zakazuje.

  Naléhavost byla nízká, dokud byly korekce vypnuté; **od 20. 8. 2026 už vypnuté nejsou**, takže
  tenhle cyklus teď do fúze skutečně pošle podélnou korekci s příliš malou σ. Po opravě kurzu
  nastane případ **jednou za pět běhů
  na jediný cyklus** (po zahození gridu) a hodnota, kterou v něm korelátor poslal, byla shodná
  s ustáleným stavem. *Ale:* ve virtuálním HW je hodnota přišpendlená tím, že kamera renderuje
  z téže mapy, takže to není důkaz správnosti — jen absence protidůkazu.

  **Co bylo vyzkoušeno a nefunguje:** přeformulovat hlídač **poměrově** (marže volné osy proti marži
  určené osy, měřené na tomtéž oblaku, takže ředění se vykrátí). Nepomůže: poměr vyjde 0,27 pro
  snapshot 2 proti 0,10–0,13 u ostatních, takže rozumný práh snapshot 2 pustí taky.

  **Nejlevnější pojistka, kdyby byla potřeba dřív** než oprava σ: nevěřit žádné ose, dokud důkaz
  nepokryje aspoň **místní šířku cesty** napříč. Hranice není laděná konstanta — bere se z mapy.
  Snapshot 2 (2,20 m proti 3 m) by neprošel, snapshoty 1 a 7 ano. Nekryje ale případ „dost široký,
  ale krátký oblak".

  **Kam se dívat dál.** Obě selhání ukazují na to, že jemným krokem (0,2 m = 4 buňky rastru) se
  směr měřit nedá. Kandidáti k prozkoušení: výrazně větší krok (1–2 m, tedy 20–40 buněk — pro tent
  je to bez ztráty, protože je lineární), bilineární čtení rastru místo nejbližšího souseda, nebo
  fit modelu `a(θ) = A·|sin(θ − θ₀)|` přes všech 12 směrů, který dá přímo směr cesty a je k
  plošinám i prohlubním robustní. Kvalifikovaný test už existuje —
  `SikmaCesta_PricnaSlozkaJeUrcena` stačí doplnit tvrzením o `SigmaLoose`.

  #### Korelace přes FFT — proč to není odpověď na rychlost, ale možná na tenhle úkol

  Otázka „nebylo by lepší použít FFT?" se bude vracet, tak sem patří obojí — proč ne a proč možná ano
  (rozvaha 20. 8. 2026; **čísla dole jsou odhady, ne měření**, na rozdíl od těch 126 ms).

  **Jako zrychlení téhož to nejspíš prohraje.** FFT spočítá korelaci pro *všechny* posuny, ať je
  chceš nebo ne — a dnešní sken je postavený přesně na tom, že je nechce: hierarchicky (1 325
  kandidátů proti 512² = 262 144 posunům), řídce (`Stride = 4` na nejhrubší úrovni, ~5 150 buněk
  z 20 600) a v malém okně (±2,5 m = ±50 buněk). Naměřeno ~14,2 M vyhodnocení buňky za cyklus,
  126 ms, tedy ~9 ns na jedno. K tomu:

  - **Rotace zůstane vnější smyčkou** — FFT umí translaci, ne rotaci. Mapová strana se transformuje
    jednou za cyklus, ale důkazní oblak se musí pro každé φ pootočit, rozsypat do 512² pole
    a transformovat znovu.
  - **Normalizace potřebuje druhou korelaci.** Pravidlo „buňka mimo rastr se přeskočí *včetně
    jmenovatele*" (viz [Skóre](#5-skóre)) se jako obyčejná korelace vyjádřit nedá — jmenovatel pro
    každý posun musí vzniknout korelací s maskou.
  - Kvůli cyklické konvoluci je potřeba **nulový padding** (rastr ~456² → 512²).

  Odhad: ~10 úhlů × 4 transformace 512² ≈ jednotky set ms s nativní FFT, se managed MathNet spíš
  sekundy. Proti 126 ms je to horší.

  **Kde by to ale vyhrálo výrazně: dát celou PLOCHU skóre** místo tří sond Hessiánu. Přímo je to
  nedostupné — plná plocha jednoho úhlu je 101×101 posunů × 20 600 buněk ≈ 210 M vyhodnocení, tedy
  odhadem ~1,9 s. FFT ji dá čtyřmi transformacemi, což je řádový rozdíl. A míří to na **tři největší
  otevřené vady naráz**:

  - **`TightAxisAngle` vychýlená o −6,3°** vzniká fitem kvadratické formy na „tent" ze tří sond;
    z plné plochy se směr hřebene **změří**.
  - **Hlídač nejednoznačnosti** je dnes heuristika („vzdálený konkurent + absolutní marže"); z plné
    plochy jde detekovat vícemodálnost pořádně.
  - A ten **jmenovatel pro každý posun**, který FFT přístup musí spočítat kvůli normalizaci, **je
    efektivní množství důkazu** — přesně ta veličina, ke které je σ dnes slepá
    (viz [Proč malý oblak obelže hlídač](#proč-malý-oblak-obelže-hlídač)).

  > **Nepřeprodávat:** FFT dá lepší **měření** plochy, ne lepší **model**. Že skóre není věrohodnost
  > a normalizace zahazuje počet buněk, je vada modelu, ne vzorkování. FFT jen dá do ruky správná
  > čísla, řešení úkolu č. 1 to samo není.

  **Cena:** `MathNet.Numerics` (už referencovaná, 5.0.0) má FFT managed a na tohle bude
  pravděpodobně moc pomalá → nativní knihovna, tedy **nová externí závislost i pro ARM64**, což
  v tomhle projektu není zdarma (viz [build-and-platforms.md](build-and-platforms.md)).

  **Fourier-Mellin na rotaci** (návrh autora, tentýž den). Platí, že FMT rotaci **odděluje**: log-polární
  přemapování magnitudového spektra udělá z rotace posun v úhlové souřadnici, takže ji fázová korelace
  najde jedním výstřelem. Cena odhadem ~7–8 transformací plus dvě log-polární interpolace proti
  ~40 (10 úhlů × 4), tedy asi **5× k dobru** — námitku „rotace zůstane vnější smyčkou" to opravdu boří.
  Pro **tento** problém tomu ale stojí v cestě čtyři věci:

  1. **Částečné překrytí.** FMT předpokládá dva obrazy s převážně stejným obsahem. Tady je důkazní
     oblak vějíř ~7 × 11 m jen před robotem, rastr 456² buněk (22,8 m napříč) s cestami jako tenkými
     pásy. Spektra budou dominovaná **nosiči** — tvarem vějíře proti hranici rastru — ne strukturou
     cesty. To je známý režim selhání FMT; chce to okenkování a horní propust a i tak je křehké.
  2. **Rotace a translace jsou tu skutečně provázané** — nejzávažnější bod. Malá rotace kolem
     vzdáleného bodu vypadá jako příčný posun. Ta vazba je vlastnost úlohy, ne artefakt, a stávající
     návrh ji záměrně marginalizuje (`TranslationAbsorbs`, odečet `mxx -= axp²/app`). Nezávislý odhad
     rotace by tu informaci zahodil.
  3. **Odhad by běžel na jiném kritériu.** Magnitudové spektrum zahazuje fázi (u rotačního kroku
     záměrně), takže rotace se najde maximalizací *něčeho jiného* než skóre, kterým se hledá
     translace. Pravidlo „přeskočit buňku mimo rastr včetně jmenovatele" ani normalizaci se v domény
     |F| vyjádřit nedají. Druhé nekonzistentní kritérium je v kódu, kde semantika remíz a
     nejednoznačnosti už nadělala potíže, riziko.
  4. **Úhlové rozlišení je na hraně.** Nejjemnější úroveň má krok 0,5° a `SigmaPhi` vychází ~1,6°;
     FMT se u dobře překrývajících obrazů dostane typicky na 0,5–1°, při částečném překrytí horší.
     Chtělo by to dojemnit, čímž se malá rotační smyčka vrací.

  **Kde FMT naopak sedí dobře: jako hrubý inicializátor pro široký záběr.** Dnešní záchytný rozsah je
  ±2,5 m a ±8° (`SearchRangeM`, `Levels[0]`) — když je lokalizace mimo víc, hierarchický sken tam
  **principiálně nedosáhne** a korelátor mlčí. FMT je právě na tohle dobrá: jeden výstřel, široký
  rozsah, nízká přesnost; hrubé `(dx, dy, φ)` by pak stávající sken dojemnil. Rozšířilo by to oblast
  přitažlivosti řádově a je to zároveň chybějící kus otevřeného úkolu „eskalace stavu *lokalizace
  nepodložená mapou*" — po delším výpadku GNSS nebo po přenesení robota je to ta schopnost, která tu
  není.

  **Kdy do toho jít:** ne dřív, než padne rozhodnutí o přestavbě (viz [decisions.md](decisions.md)).
  Když vyhraje varianta „příčný offset jen do lokální navigace", hledání se scvrkne skoro na
  **jednorozměrné** a FFT je zbytečná. Když vyhraje stavová varianta a bude potřeba honestní
  anizotropní kovariance, je FFT jako cesta k plné ploše nejspíš správná odpověď — a ten argument
  je silnější než rychlost.

  **Související mezera v pokrytí:** větev marginalizace vazby kurz↔translace (`TranslationAbsorbs`
  a odečet `mxx -= axp²/app`) není **žádným** testem procvičená. Šikmá cesta k tomu byla přidána
  právě proto, ale robot v ní stojí na její vlastní ose symetrie, takže `sxp = syp = 0` i tam.
  Scéna, která vazbu skutečně vyrobí, musí porušit soumístnost robotu se symetrií cesty — např.
  robot mimo osu blízko konce cesty, nebo cesta s měnící se šířkou.

- **[Headless testy UI v Avalonii — ověřeno spikem, nezavedeno](ukoly.md#nast-avalonia-headless-testy)** — UI vrstva nemá testovací projekt (zjištěno skutečnou výjimkou za běhu).
  `Src/ARBot` (`TelemetryColumns`, `TelemetryChartControl`, view modely) není pokrytý žádným testem —
  na `ARBot.csproj` neukazuje ani jeden testovací projekt. Právě tam se schovala vada, kterou
  nenašla ani jedna ze čtrnácti review: sdílený helper předával `Enum.IsDefined` vždy `int`, což
  u `byte` výčtu padá. Opravou se převod přesunul do `ARBot.Common/Telemetry/EnumPresentation.cs`,
  ale je to obchvat, ne řešení — logika v `Src/ARBot` zůstává netestovatelná. Zvážit testovací
  projekt nad `ARBot`, nebo přesouvat formátovací logiku do `Common` systematicky (precedens:
  `AnglePresentation`, `EnumPresentation`).

- (bez tématu v registru) **Marže rastru pokrývá jen úroveň 0** (zjištěno při re-review 2026-08-19, **neopraveno**).
  `RequiredRasterMarginM` sčítá `SearchRangeM + HessianStepM + rotační člen`, ale úrovně se
  re-centrují, takže skutečná výchylka je součet polovin oken (2,9 m) a |φ| až 10,5° + 2° sondy.
  Potřeba je ~5,06 m proti použitým 4,0 m. Dopad: u nejextrémnějších kandidátů se pořád zahazují
  převážně nesouhlasné buňky, tedy jejich skóre je nadhodnocené. Oprava je triviální (sečíst úrovně),
  jen ji nechci dělat bez testu, který by ten rozdíl chytil.

- **[Tři podmínky, než korekce z mapy pustit naostro](ukoly.md#lok-korelace-tri-podminky-naostro)** — tvrdý limit korekce za cyklus (podmínka 2, doplněno finální review).
  `MaxOffsetM` omezuje naměřený posun, ne aplikovaný krok — při malé σ proti velkému `P` může filtr
  aplikovat téměř celé dva metry v jednom updatu. Slib „jednotky cm za cyklus" je dnes jen naděje
  o tom, jak vyjde `α`. Před zapnutím korekcí přidat limiter nezávislý na σ i na Kalmanově zesílení.

- **[Simulace konečně umí změřit lokalizaci a nechat odhad driftovat](ukoly.md#nast-simulace-meri-lokalizaci)** —
  bezobslužný běh neuměl zadat cíl, doplněno jako `goal=lat,lon`. Cíl šel zadat jen Ctrl+klikem ve world view (`WorldViewDocument.GoalRequested`),
  takže bezobslužné běhy (`selftest=true`, `telemetryshot=true`) vždy proměřily jen **stojící
  robot**. Že to tak opravdu je, se ukázalo až 22. 8. při rozboru kurzu: všechny tehdejší A/B běhy
  měly ujetou dráhu **0,00 m**, takže z nich šlo o chování za jízdy usuzovat jen omylem. Parametr
  jde stejnou cestou jako klik (`GlobalNavigator.SetGoal(LLA)`); bez mapy padne přímo lokálnímu
  plánovači. Fáze 4 tím přestává být blokovaná.

- **[Tři podmínky, než korekce z mapy pustit naostro](ukoly.md#lok-korelace-tri-podminky-naostro)** — co proměřit nad záznamy před zapnutím (fáze 4), v tomto pořadí:
  1. **σ proti realizované chybě** — reportovanou `korel sig-` proti skutečnému rozptylu `korel dx`/
     `korel dy` na známě dobrém úseku. Menší reportovaná σ než rozptyl = `α` je malé a filtr bude
     přesvědčenější, než smí.
  2. **Rozdělení NIS pro `Source = "MapCorr"`** z `AsyncFusionEngine.Diagnostics()`. U konzistentního
     filtru s gatingem na 95 % χ²(1) má být zamítnutých ~5 %; výrazně víc = σ moc malá, skoro nic =
     σ moc velká a korekce jsou neúčinné.
  3. **Kolik času svítí `korel os+`** na reálných šikmých cestách, se sloupcem `korel konk+` pro
     odlišení, jestli osu zhasl strop σ, nebo hlídač konkurenta. Když svítí, „falešná podélná jistota"
     protéká přes hlídač a zapínat se nesmí bez ohledu na body 1 a 2.

- **[Tři podmínky, než korekce z mapy pustit naostro](ukoly.md#lok-korelace-tri-podminky-naostro)** — návrh
  k rozhodnutí, viz [decisions.md](decisions.md). Rozvaha začala u toho, že kamera neměří polohu, ale **vztah k cestě**
  (GPS může lhát, mapa může být špatně nakreslená ve tvaru i v pozici), a mířila na nový stav filtru
  pro posun mapa↔GPS. **Závěr se ale otočil:** přímá korekce pózy stačí, protože mapový rámec *je*
  provozní rámec — mrkev, trasa i cíle misí jsou mapově relativní, a absolutní přesnost je stejně
  omezená chybou mapy. Stavová varianta se odkládá jako záloha.

  Přímý zásah ale **nepustit, dokud nebude splněné tohle** (všechno tři jsou body odsud):
  1. **Honestní σ** (úkol o slepotě σ k množství důkazu výš). Bez toho korelace přehlasuje GPS
     **~400:1** — poměr vah `(σ_GPS/σ_korel)² = (2,12/0,105)²` z naměřených hodnot — na základě
     jistoty, kterou si nezasloužila. To je skutečný problém, ne „přetahování" s GPS.
  2. **Rychlostní limit na aplikovanou korekci.** `MaxOffsetM` omezuje **naměřený** posun, ne
     aplikovaný krok, takže korekce mezi 0,5 a 2,0 m je současně „povolená" i „ničící grid"
     (`PoseJumpDetector`, tolerance 0,5 m). Bez limitu trhne gridem, mrkví i regulátorem.
  3. **Strop na nesouhlas s GPS.** Při 400:1 přestává být GPS nezávislou kontrolou — kdyby se
     korelace zachytila na souběžné cestě dva metry vedle (vedeno jako riziko výš), unese si pózu
     a nikdo to nezastaví. Jedna podmínka v `SendMeasurements` je levnější náhrada než celý stav.

  K tomu **`GateMode.Soft`** místo `Reject` — u přímé korekce je nesouhlas **přechodný** (póza se
  posune do mapového rámce a inovace klesne k nule), stačí projít tím přechodem.

  **Než jsou ty tři podmínky splněné, nemá smysl dolaďovat současné chování korekcí** — ladil by se
  mechanismus, který stojí na σ, jež si svou jistotu nezasloužila.

- **[Eskalace stavu „lokalizace nepodložená mapou" a znovunalezení po ztrátě](ukoly.md#lok-korelace-eskalace-bez-shody)** —
  dnes korelátor jen mlčí a stav si nikdo nečte; chybí i schopnost se znovu najít (záchytný rozsah
  je jen ±2,5 m a ±8°, po delším výpadku GNSS nebo po přenesení robota sken principiálně nedosáhne),
  kandidát na hrubý inicializátor je Fourier-Mellin (viz „Korelace přes FFT" v úkolu č. 1); až bude
  jasné, jak dlouhé úseky bez shody vznikají, může `GlobalNavigator` ubrat nebo přestat věřit mrkvi.
- (bez tématu v registru) **Pyramida rastru mapy** — hrubá úroveň skenování by mohla dotazovat rastr s krokem 20 cm.
  Nevyužitá páka pro výkon na ARM; přidat, až měření řekne, že je potřeba.
- (bez tématu v registru) **Kanál `Occ` jako druhá evidence** — pomohl by u zdí a plotů, kde barva selhává, ale nese věci,
  které v mapě nejsou. Až bude příčný odhad z `LRoad` naladěný a bude s čím porovnávat.

---

## Šířka cesty: odhad s verdiktem kvality, a odemčený rozjezd (15. 9. 2026)

### Nález: brána se ptala dřív, než se bylo z čeho učit

`CorridorLocalizer` porovnával měřenou šířku s `widths.Estimate(wayId, axis.WidthM)` **a teprve
potom** volal `widths.Update(...)`. Při prvním kontaktu s hranou ale `Estimate` vrací zálohu, tedy
**mapovou** šířku — a ta je u cest bez tagu `width` jen default `roadwidth=` (3 m). Na cestě širší
než `3 ± MaxWidthDisagreementM` (tj. mimo 1,5–4,5 m) se proto první měření **nepřijalo nikdy**,
filtr se nezaložil a hrana zůstala **němá navždy**.

Není to hypotéza o okrajovém případu: `OSM/Hviezdoslavova.osm` nemá **ani jeden** tag `width`
(412 way, `highway` = residential / tertiary / footway / service / path), takže celá síť má 3 m.
Na chodníku by koridor fungoval, na vozovce by nezměřil nic — a v `ARBot.Analyze corridor` by to
vypadalo jako `WidthDisagreement`, tedy jako porucha detektoru, ne jako zámek v pořadí bran.

### Dvě věci, které se tím opravily v úvaze, ne jen v kódu

**1. Šířka na póze nezávisí.** `CorridorFinder` ji počítá jako `Width = cL − cR`, tedy rozdíl
offsetů dvou proložených přímek **v rámci robotu** ([CorridorFinder.cs:114](../Src/ARBot.Common/Localization/CorridorFinder.cs:114)).
Dosavadní zdůvodnění u `WidthUpdateMaxDisagreementM` („jinak by se do šířky zapisovala chyba pózy
a ta by se sama utvrzovala") je proto **nepřesné** — chyba pózy se do měřené šířky dostat nemůže.
Co velký příčný nesouhlas skutečně signalizuje, je **špatné proložení** (chytly se jiné dvě
hranice) nebo **špatné přiřazení** k hraně.

**2. Kvalitu měř shodou měření mezi sebou, ne shodou s mapou.** Špatná proložení se navzájem
**rozcházejí**, správná si sednou. Rozptyl měření je tedy přímé měřidlo kvality odhadu — a
nepotřebuje žádnou vnější referenci, ani mapu, ani pózu.

> ⚠️ Podmiňovat učení šířky shodou s pózou na 0,3 m by navíc vyrobilo **týž zámek**, který se
> odstraňoval: při chybě pózy 0,6 m by se odhad nezaložil nikdy. `WidthUpdateMaxDisagreementM`
> se proto **nepoužívá**; učí se ze všeho, co prošlo **přiřazením k hraně**, což je věcně otázka
> „jsem vůbec na téhle cestě?".
>
> ⚠️ Do 18. 9. 2026 tu stálo „učí se pod `MaxLateralDisagreementM`". Ta brána byla ale **týž zámek
> o patro výš**: při póze 2,5–4,5 m mimo vozovku (`20260917-160558.rec`) se estimátor nenaučil
> nic → `WidthNotTrusted` → hrana němá. Zrušena, viz níž.

### `RoadWidthEstimator`

Nahrazuje `RoadWidthFilter` v cestě `CorridorLocalizer`u (**starý filtr i jeho testy zůstávají**,
dokud se nová cesta neprověří na datech ze zařízení — pravidlo CLAUDE.md o migracích).

| | `RoadWidthFilter` (starý) | `RoadWidthEstimator` (nový) |
|---|---|---|
| poloha | exponenciální průměr, **zakládá první měření** | **medián** z okna |
| robustnost | jedno špatné proložení je **lepkavé navždy** | odlehlá hodnota s mediánem nehne, staré vypadne z okna |
| verdikt | žádný — vrací číslo vždy | `TryGetWidth` řekne **„nevím"**, dokud není kvalita |
| vstup | jen cykly, kde póza sedí do 0,3 m | **každé** měření, které prošlo přiřazením k hraně |

Kvalita je dobrá, když je v okně aspoň `MinSamples` měření **a** jejich rozptyl (**MAD**, ne σ) je
pod `MaxDispersionM`.

**Okno, ne celá historie — schválně.** Cesta se může skutečně rozšiřovat (nálevka; drží to
`RoadWidthFilterTests.NaRozsirujiciSeCeste_filtrTrvaleZaostava`). Přes celou historii by na takové
cestě rozptyl rostl a kvalita by nebyla dobrá **nikdy**; v okně je i rozšiřující se cesta lokálně
konzistentní.

| Parametr | Default | Význam |
|---|---|---|
| `WindowSize` | 20 | kolik posledních měření na hranu (~2 s při 10 Hz) |
| `MinSamples` | 10 | pod tím je rozptyl sám příliš nejistý na to, aby rozhodoval |
| `MaxDispersionM` | 0,10 m | strop na MAD; z reziduí proložení 0,03–0,09 m (šířka je rozdíl dvou hranic, tedy ~√2×) přepočtených na MAD ≈ 0,674 σ |

⚠️ **Všechny tři jsou odhadnuté, ne změřené.** Nastavit se mají z dat — estimátor je **čistá
funkce posloupnosti `Width`** z `RoadCorridorMsg`, a ta je v záznamu **i u cyklů, které neprošly
branami**. Prahy tedy jdou proladit **offline nad jedním výjezdem**, stejně jako se z dat nastavil
`MinPeriod` u korelace, `imuheadinghz` u kompasu i `corridortol`.

### Nové pořadí bran

1. hrana nalezena, není moc daleko
2. ~~**příčný nesouhlas** (`MaxLateralDisagreementM`)~~ — ⚠️ **zrušeno 18. 9. 2026**; na otázku
   „jsem na téhle cestě?" odpovídá `EdgeAssociator` (azimut + χ²), ne pevné pravítko v metrech
3. **estimátor dostane měření** (bez jakékoli šířkové podmínky)
4. `TryGetWidth`: kvalita **není** → `WidthNotTrusted`, **neposílá se nic**
5. kvalita **je** → šířková brána proti **odhadu** (ne proti mapě) → `WidthDisagreement`, nebo `Ok`

**Proč se během rozjezdu neposílá.** Bez důvěryhodné šířky nechytí „proložila se jiná dvojice
hranic" **nic**. Je to per hrana a vyřeší se to za jednotky sekund. `CorridorFixReason` má na to
hodnotu `WidthNotTrusted` — jinak by mlčení v `ARBot.Analyze corridor` vypadalo jako ztracené cykly.
*(Přidání hodnoty do enumu verzi zprávy nemění; starší záznamy ji neobsahují.)*

## Odtlumení koridoru: `corridorstd` / `corridorheadingstd` / `corridorhz` (15. 9. 2026)

Táž léčba a týž důvod jako `gpsposstd` u GPS a `imuheadingstd` + `imuheadinghz` u kompasu: filtr
bere měření za **nezávislá**, jenže koridor měří snímek co snímek **týž fyzický okraj cesty** (týž
stín, týž obrubník, tatáž tráva), takže jeho chyba je časově korelovaná a sto odečtů nese informaci
mnohem menšího počtu.

| Parametr | Default | Význam |
|---|---|---|
| `corridorstd=` | **0** | přirážka k σ příčné polohy [m], skládá se **kvadraticky** s tou z proložení |
| `corridorheadingstd=` | **0** | totéž pro σ kurzu [**stupně**] |
| `corridorhz=` | **0** | nejvyšší kadence měření **do fúze** [Hz]; 0 = neomezeno |

**Výchozí 0 = dnešní chování, a to schválně.** U `imuheadingstd` je default 5°, protože ten bias
byl **změřený**; dekorelační čas koridoru změřený **není**, takže nenulový default by byl odhad
vydávaný za znalost.

Tři věci, které nejsou samozřejmé:

- **Škrtí se jen posílání, ne výpočet** — na rozdíl od `MapCorrelatorConfig.MinPeriod`, který škrtí
  celý cyklus, protože stojí celé jádro. Koridor stojí zlomek milisekundy a `RoadCorridorMsg` je to
  cenné: chodí dál v plné kadenci, takže `ARBot.Analyze corridor` ani A/B přes `corridorsend=` nic
  neztratí — a hlavně jdou prahy proladit offline ze záznamu.
- **Kvótu spotřebuje jen úspěšné odeslání.** Kdyby ji sebral i cyklus shozený na jiné bráně, koridor
  by mlčel tím víc, čím hůř mu to jde. Zahozená se počítají do `ThrottledSends`.
- **Ve zprávě zůstává σ z proložení**, nafouknutá jde jen do fúze. `RoadCorridorMsg` je měřidlo
  estimátoru; kdyby v ní byla nafouknutá hodnota, `corridor` report by přestal měřit estimátor
  a začal měřit konfiguraci. Účinná konfigurace je v záznamu od 5. 9. 2026, takže odeslaná σ je
  dopočitatelná. ⚠️ Cena: ze záznamu není *přímo* vidět, co filtr dostal.

### ⚠️ Oprava staršího tvrzení: korekce kurzu už bezmocná NENÍ

Výše (a v `CLAUDE.md`) stálo *„korekce kurzu je ve fúzi bezmocná — IMU kompas ji přehlasuje
~200:1"*. Změřeno **22. 8. 2026**, tedy **před** `imuheadingstd=5` a `imuheadinghz=1` z 12. 9. 2026.
Poměr informace (`f/σ²`) se tím překlopil:

| | σ kurzu | kadence | informace |
|---|---|---|---|
| kompas **do 12. 9.** | 0,15° (`YprU`) | 100 Hz | 1,5 × 10⁷ |
| kompas **dnes** | 5° (podlaha) | 1 Hz | **131** |
| koridor | 0,5–1,3° | ~10 Hz | 19 000 – 131 000 |

Tedy z **kompas 220 : 1 nad koridorem** na **koridor ~150 až 1000 : 1 nad kompasem** — změna
o pět řádů. (Těch 220 : 1 reprodukuje dokumentovaných „~200:1", takže metoda sedí.)

⚠️ **Je to výpočet z dokumentovaných σ a kadencí, ne měření.** A má to dvě tváře: koridor je jediná
reference kurzu **bez magnetického biasu** (přebil by zbylý konstantní −3,6 / −3,1° po kalibraci),
ale zároveň tím **kurz zamyká na azimut OSM hrany** — chyba, se kterou je cesta v mapě nakreslená,
jde přímo do kurzu robotu. Proto `corridorheadingstd=`.

### Provozní profil: zatím jen měření

`config/pi-provoz.cfg` má od 15. 9. 2026 `corridor=true`, `corridorsend=false`,
`measdiag=Corridor` — plná zátěž, plná diagnostika do záznamu, **nulový vliv na řízení**. Důvod:
v tomhle profilu je GPS záměrně oslabená (`gpsposstd=30`, tedy 400× méně informace), takže by
příčná autorita koridoru byla řádu **10⁵–10⁶ : 1**. Odtlumovací parametry jsou v profilu
**zakomentované** — nastaví se z prvního záznamu, ne odhadem.

**Ověřeno** buildem a testy pod `x64` (1499 / 105 / 125). ⚠️ **Na zařízení neběželo nic.**

### ✅ Naučená šířka dál do mapy (15. 9. 2026)

Do 15. 9. 2026 viděly naučenou šířku **jen vlastní brány koridoru**. Od té doby ji dostanou
i **korelace** (`RoadScene`) a **kreslení** (`MapMsg` → World pohled, webový půdorys), zapíná
`roadwidthmap=` (**výchozí `false`**). Návrh a rozhodnutí:
**[plan-naucena-sirka-do-mapy.md](plan-naucena-sirka-do-mapy.md)**, kroky
[plan-naucena-sirka-do-mapy-kroky.md](plan-naucena-sirka-do-mapy-kroky.md).

Jak: `RoadWidthOverrides` je **neměnný překryv `nodeId → šířka`**, který konzumenti dostanou jako
volitelný parametr — **graf sítě se nemění vůbec** (`Node.Width` je `get`-only a síť drží i
`GlobalNavigator`, `RoadAxis`, `TrackMission`; výměna sítě za běhu by byla záměna identity toho,
podle čeho robot jede). `RoadWidthMapUpdater` je stupeň, jehož **tikem** je `RoadCorridorMsg` ze
streamu a **daty** přímo `RoadWidthEstimator` — zpráva nese naměřenou šířku, ne verdikt kvality
per hrana. Přestaví, jen když se důvěryhodná šířka liší o víc než `RebuildThresholdM` (0,25 m)
**a** uplynul `MinRebuildPeriodSec` (10 s); `MapCorrelator.Scene` se **atomicky zamění** (scéna je
neměnná) a `Process` si ji bere **jednou na začátku cyklu**.

⚠️ **Scéna virtuální kamery překryv nedostane** — staví se zvlášť v `ARBotHW` a nikdo jí ho
nepředá. Kdyby ho dostala, simulace by renderovala cestu podle odhadu a koridor by měřil **sám
sebe** (táž past jako `camerapose=fusion`). Hlídá to `RoadWidthVirtualCameraIsolationTests`.

⚠️ **Šířku nese UZEL, ne cesta** (rozhodnutí autora), takže převod používá **totéž pravidlo
maxima jako `GraphBuilder`** — a tam, kde se chodník dotýká vozovky, podědí chodník její šířku.
Je to **známá mez**, ne vada; léčbou by byla šířka per hrana (a s ní `MapMsg` verze 2).

⚠️ **Perzistence je vědomě mimo:** naučená šířka **nepřežije restart**. Kdyby přežívala, přežil by
i špatný odhad — a už by ho nikdo nepřepsal měřením, protože šířková brána ho brání.

**Ověřeno** buildem, testy pod `x64` a simulací (`roadwidthmap=true` nad `OSM/SyntetickyRovny.osm`:
mapa přestavěna jednou, 9 uzlů; bez parametru beze změny). ⚠️ **Na zařízení neběželo nic**
a prahy 0,25 m / 10 s jsou **odhad** — jdou doladit offline, protože celý mechanismus je čistá
funkce posloupnosti `Width` z `RoadCorridorMsg`.


## První měřicí záznam koridoru ze zařízení (16. 9. 2026)

`records/test/20260916-164926.rec` — Orange Pi, `config/pi-provoz.cfg`, `mission=track`
(zvoleno za běhu), 505 s jízdy, 8 089 `RoadCorridorMsg`. **První záznam, ve kterém hranová
lokalizace na zařízení vůbec běžela** (dosud „na HW neběželo nic").

### Korekce se do fúze nedostaly — a je to záměr profilu, ne porucha

Účinná konfigurace v záznamu: `corridor=true (profil)`, **`corridorsend=false (profil)`**,
`corridorstd/headingstd/hz = 0 (default)`, `measdiag=Corridor (profil)`. `CorridorLocalizer`
posílá měření až za testem `if (config.SendCorrections) Send(fix)`, takže do EKF **neodešlo nic**:

| | |
|---|---|
| cyklů s `FixReason = Ok` | **424** (5,2 %) |
| z toho odeslaná příčná korekce | **0** |
| z toho odeslaná korekce kurzu | **0** |
| `MeasurementDiagMsg` v záznamu | **0** (přitom `measdiag=Corridor` byl zapnutý) |

⚠️ **`FixReason = Ok` neznamená „došlo to do fúze"** — znamená jen „prošlo branami koridoru".
Přesně na tuhle záměnu už jednou dolehla plošná korelace. `RoadCorridorMsg` nese od verze 4
`EmittedLateral` / `EmittedHeading` / `DroppedByFusion`, ale **report je netiskl**; od 16. 9. 2026
má `ARBot.Analyze corridor` blok *„Doslo to do fuze?"*, který ty tři hodnoty ukáže a při nule
odeslaných to označí. Bez něj se ta otázka zodpovídala oklikou přes výpis konfigurace.

### Proč je `Ok` jen 5,2 % — trychtýř

Plochý výčet `FixReason` na tu otázku neodpoví: brány jsou **v řadě za sebou** a každá vidí jen to,
co jí pustila předchozí. Od 16. 9. 2026 to `ARBot.Analyze corridor` tiskne jako trychtýř:

| brána | přežilo | z celku | z předchozí |
|---|---|---|---|
| snímků do stupně | 8 089 | 100 % | 100 % |
| + napárovaná druhá kamera | 7 849 | 97,0 % | 97,0 % |
| + **koridor se proložil** | 2 313 | 28,6 % | **29,5 %** |
| + mapa má po ruce hranu | 2 256 | 27,9 % | 97,5 % |
| + **příčná brána** (1,5 m) | 538 | 6,7 % | **23,8 %** |
| = `Ok` (šířkové brány) | 424 | 5,2 % | 78,8 % |

Ztráty jsou tedy **dvě, obě velké a na sobě nezávislé**: koridor se neproloží ze **70 %** snímků
(`TooFewInliers` 3 383, `NotParallel` 1 214, `OneSideOnly` 885) a z těch, co projdou, **76 %**
neprojde příčnou bránou. Šířkové brány naopak skoro nic neberou (78,8 % projde).

### ⚠️ Příčný nesouhlas je 3,2 m, ne 1,2 m — statistika nad přijatými je uťatá

Nad **přijatými** měřeními vychází příčný nesouhlas `|p50|` 0,536 m, p90 1,198 m. **To se nesmí
číst jako chyba polohy** — je to uťaté právě tou bránou, kterou to popisuje
(tehdejší `MaxLateralDisagreementM = 1,5 m`; **zrušena 18. 9. 2026**), takže p90 nemůže vyjít
větší než strop, ať je póza jakkoli špatná. Selekční efekt, ne měření. Nad **všemi** 2 256 cykly,
které na bránu došly:

| | |
|---|---|
| příčný nesouhlas `abs p50` | **3,165 m** |
| `abs p90` | **6,632 m** (max 8,344 m) |
| nad bránou 1,5 m | 1 718 = **76,2 %** |
| odstup pózy od nejbližší hrany, p50 | **2,8–3,6 m** |

Na cestě široké 3,2 m to znamená, že póza byla většinu jízdy **mimo mapovanou vozovku**.
Znaménko se přitom nedrží (`p50` +0,45 m proti `abs p50` 3,17 m), takže **to není konstantní posun
mapy** — póza bloudí.

### Polovina cyklů se páruje na PŘÍČNOU ulici

Rozpad podle nesouhlasu kurzu (od 16. 9. 2026 v reportu) říká, o co jde:

| \|nesouhlas kurzu\| | n | příčně p50 | abs příčně p50 | odstup od hrany p50 |
|---|---|---|---|---|
| 0–10° | 606 | −1,064 m | 3,258 m | 2,770 m |
| 10–30° | 535 | +3,423 m | 4,181 m | 3,555 m |
| 30–60° | 1 | | 3,564 m | 4,143 m |
| **60–180°** | **1 114 (49,4 %)** | +0,703 m | 2,882 m | 3,328 m |

⚠️ **U poloviny cyklů je mapová hrana na to, co vidí kamera, prakticky kolmá.** To není šum
koridoru — `RoadAxis.Match` bere `RoadNetwork.NearestEdge`, tedy **nejbližší hranu podle
vzdálenosti**, a kurz do výběru **nevstupuje vůbec**. Když je póza 3 m vedle a poblíž je křižovatka,
vyhraje příčná ulice; ta má v téhle mapě navíc **tutéž šířku 3 m** (žádný tag `width`), takže
neselže ani šířková brána. Léčba je zjevná (do výběru hrany přidat shodu azimutu), ale **napřed
se musí spravit kurz** — jinak se bude zamítat podle reference, která je sama o 15–20° vedle.

⚠️ I v „čisté" skupině (`|Δkurz| < 10°`) je ale příčný nesouhlas `abs p50` **3,26 m**, takže špatné
párování hran **není jediná příčina** — póza je skutečně několik metrů vedle.

### ✅ Koridor jako reference kurzu: na hlavní cestě **+0,4° ± 2,3°**

Měření kurzu, které koridor posílá do fúze, je `θ = (PoseTheta + MapHeadingRelRad) − DirectionRad`,
tedy **absolutní azimut mapové hrany minus to, o kolik se cesta v rámci robotu jeví stočená**.
První sčítanec na póze nezávisí, takže je to **nezávislá reference kurzu — jediná bez magnetického
biasu**. Proti kurzu nad zemí z GPS (416 cyklů `Ok` spárovaných do 150 ms, rychlost ≥ 0,3 m/s):

| way | n | medián | robustní sd | \|Δ\|>20° | σ proložení |
|---|---|---|---|---|---|
| **230064222** | **227** | **+0,42°** | **2,30°** | **0,0 %** | 0,50° |
| 437915602 | 108 | −98,78° | 14,43° | 39,8 % | 0,58° |
| 437915603 | 62 | +83,08° | 2,47° | 21,0 % | 0,56° |
| 437915591 | 11 | +95,45° | 1,64° | 0,0 % | 1,01° |
| 437915597 | 8 | +78,58° | 0,73° | 37,5 % | 0,50° |

Na hlavní cestě (55 % vzorků) souhlasí koridor s GPS na **+0,42° s robustní sd 2,30°**. Ostatní
cesty mají medián u **±90°** — to je tatáž vada špatně spárované hrany, ne chyba koridoru; proto se
tiskne medián a robustní sd (1,4826·MAD) vedle průměru a sd, jinak by průměr tu příměs rozmazal
přes celou cestu a vypadalo by to, že koridor kurz neměří.

**Pro srovnání na týchž vzorcích:** `odhad fúze − GPS kurz` = **−7,46°** (p50). Koridor je tedy
proti GPS **o řád blíž než současný odhad**, který kurz přebírá z kompasu.

⚠️ **σ z proložení je 0,50°, ale naměřený rozptyl je 2,30°** (sdružená robustní sd přes cesty
7,62°, a to je ještě horní mez, protože nese i šum kurzu z GPS) — proložení je tedy zhruba
**5× až 15× optimističtější**, než jaká je jeho chyba. Táž past jako u `YprU` kompasu. Je to
**první číslo, ze kterého jde střízlivě nastavit `corridorheadingstd=`** — ale jen na téhle jedné
cestě a při rozbitém kurzu, takže se to má přeměřit po opravě magnetometru.

### Kurz je pořád rozbitý — železo od kabelů z 14. 9. přetrvává

`ARBot.Analyze heading` nad týmž záznamem (`IMU yaw − GPS kurz` p50 **−18,0°**, střed −15,7°,
sd 10,8°; harmonické **13,6 / 19,0°**), a chybuje **IMU**: třetí nezávislá cesta
`Doppler − směr posunu polohy` = **−0,42° ± 5,49°**. Fúze kurz **přebírá**
(`odhad − IMU yaw` 4,15° ± 4,17°), takže to jde do mapy i do mrkve.

Surové pole to potvrzuje: `|B|` p50 **0,640 G** proti referenčním 0,4897 (14. 9. bylo 0,614 G),
rozpětí přes záznam **0,157 G**, sklon **54–88°** místo konstantních ~66°. Kalibrace z 11. 9.
tedy **pořád neúčinkuje** — viz [imu-and-frames.md](imu-and-frames.md), nález o kabelech ke
kamerám. **Dokud se to nespraví, nemá smysl ladit prahy koridoru** ani pouštět `corridorsend=true`:
příčná korekce by se počítala proti pozici, jejíž kurz je o 15–20° vedle.

### Póza byla mimo vozovku už od prvního cyklu

Robot startoval u **3. bodu** `OSM/Hviezdoslavova.track` (do sítě přichycen o 0,4 m, trasa k bodu 1
měřila 50 m), tedy fyzicky **na cestě**. Odstup **pózy** od nejbližší mapové hrany v čase:

| čas [s] | n | odstup p50 | odstup p90 |
|---|---|---|---|
| 0–70 | 47 | **4,08 m** | 4,74 m |
| 70–140 | 65 | 3,67 m | 4,32 m |
| 140–210 | 614 | 1,95 m | 3,33 m |
| 210–280 | 544 | 3,55 m | 7,15 m |
| 280–350 | 471 | 3,05 m | 5,94 m |
| 350–420 | 370 | **5,13 m** | **7,17 m** |
| 420–490 | 145 | 2,76 m | 3,94 m |

Pološířka cesty je ~1,6 m, takže póza byla **celou jízdu mimo vozovku** — a to **hned od prvního
cyklu**, ne že by tam ujela. Fúze si přitom sama hlásí σ polohy **3,73 m**. Brána na 1,5 m je tedy
nastavená na **0,4 σ** vlastní nejistoty: zamítá podle veličiny, kterou právě nezná.

⚠️ `MaxEdgeDistanceM = 8,0 m` je při p90 7,17 m **taky na hraně** — kdyby se příčná brána
povolovala, tahle se stane další tichou stropní bránou. *(Stalo se 25. 9. 2026 v Modřanech —
od 26. 9. je vypnutá, viz tabulka bran výš.)*

### Příčná brána dělá dvě práce najednou

> ✅ **Vyřešeno 18. 9. 2026: brána zrušena bez náhrady.** Rozbor níž platí beze změny — je to
> zdůvodnění té změny. Práci 1 dělá od 16. 9. 2026 `EdgeAssociator` (azimut + χ²), práci 2
> `GateMode.Soft` ve fúzi. Rozhodl to autor: *„je to už překonané"*. Viz
> [decisions.md](decisions.md).

**Přeměřeno 1. 10. 2026** (`lok-koridor-pricna-brana`) nad `records/test/20260917-160558.rec`
(Hviezdoslavova, poslední jízda s bránou). Záznam: 198 cyklů s hranou, brána zahodila **162
(81,8 %)**, prošlo 16. Přehrání `fusionreplay` (přiřazení a měření se počítají znovu proti
přehrávané póze, uzavřená smyčka):

| konfigurace přehrání | Ok | do fúze | χ² vítěze p50 / p90 | \|GPS − osa vítěze\| p50 | σ polohy p50 | od osy sítě p50 / p90 |
|---|---|---|---|---|---|---|
| záznam (s bránou) | 16 | 32 | — | — | — | 3,21 / 7,16 m |
| ze 17. 9. bez brány (odstup ≤ 8 m, bez limitu kroku) | 73 | 146 | 0,91 / 6,61 | 2,88 m | 0,21 m | 4,60 / 11,65 m |
| dnešní (∞, limit kroku, 2 Hz, σ koridoru) | 129 | 38 | 4,50 / 6,65 | **24,47 m** | **7,51 m** | 3,68 / 8,07 m |
| dnešní, ale odstup ≤ 8 m | 26 | 12 | 4,08 / 7,50 | **0,17 m** | 2,32 m | 3,77 / 7,99 m |
| bez koridoru | — | — | — | — | — | 4,05 / 8,40 m |

- **Bez brány s tehdejší konfigurací** přešlo do Ok 53 ze 162 cyklů, které brána zahodila
  (83 skončilo `NoEdge`, 26 `WidthNotTrusted`). V minutě 2 to pomohlo (0,68 m od osy sítě proti
  2,02 m), ale bez limitu kroku přišel skok 3,65 m (16:08:18) a v minutě 4 skončila póza 11 m od
  sítě (s bránou 2,4 m). To je cena zrušení, kterou od 21. 9. platí limit kroku.
- **S dnešními pojistkami** skoky od koridoru nejsou (0 proti 3), ale na téhle jízdě koridor
  téměř nepomáhá: póza je od varianty bez koridoru p50 1,1 m. A objevilo se něco nového:
  **přiřazení bere souběžnou ulici.** Bez měření z jedné hrany (binárka ze 17. 9. je
  nevyráběla, přehrání je neumí dopočítat) naroste nejistota polohy na ~7,5 m a χ² s ní pustí
  hranu 14 m od pózy — od GPS je přitom 24,5 m, kdežto GPS sedí na síti (p50 2,6 m). S limitem
  odstupu 8 m vede přiřazení na ulici pod GPS (0,17 m). Vede to `lok-assoc-velka-sigma-soubezna-ulice`.
  **Konkrétní případ** (`fusionreplay --dumpassoc=auto --svg=…`, cyklus 16:07:11.7):

  ![Detail 100 × 100 m](media/assoc-prirazeni-20260917-160711-detail.png)

  Póza je podle mapy uprostřed bloku. Tři nejbližší hrany (krátké spojky napříč, 5,6–14,6 m) vyřadilo
  **veto azimutu**, protože kompas byl v té jízdě o ~61° vedle (17. 9. před novou kalibrací)
  a směr koridoru ve světě tím vyšel špatně. Čtvrtou nejbližší hranou byla jižní ulice a vyhrála
  jako jediný kandidát. Severní ulice (χ² 7,55 proti 5,55, tedy rozdíl pod odstupem 4) by cyklus
  shodila na **nejednoznačný**, jenže byla pátá a `assock=4` počítá segmenty. GPS se celou jízdu
  drží u severní ulice ([trasa](media/assoc-prirazeni-20260917-160711-trasa.png)).

### Kandidáti: všechny hrany místo 4 nejbližších úseků (4. 10. 2026)

Od 4. 10. 2026 bere `EdgeAssociator` do χ² **všechny** průjezdné hrany (`assock=0`, výchozí;
`RoadNetwork.EdgesWithin`, O(n log n)). Do té doby se posuzovaly 4 nejbližší **úseky** (hrana = úsek
mezi dvěma sousedními uzly OSM cesty, řazené podle vzdálenosti pózy k úsečce), takže v husté síti
mohly místa zabrat krátké spojky vyřazené vetem a soupeř, kvůli kterému má vyjít „nejednoznačné",
se do výběru nevešel. Slučování na hypotézy zůstává: sousední úsek téže rovné cesty má jen malý
podélný přesah (0,4 m za uzlem dá přirážku 0,02 proti odstupu 4), takže by soutěžil sám se sebou.

Přepočet nad 23 jízdami (`ARBot.Analyze assocwhy --k=0` proti `--k=4`, tytéž zaznamenané pózy,
dnešní podlahy; „správně" = vítězná cesta do 2 m od GPS). Skutečný `EdgeAssociator` s `assock=0`
dává ve všech jízdách tentýž verdikt jako kopie v měřidle (100 %):

| jízda | 4 úseky: správně / špatně | všechny hrany: správně / špatně | rozdíl |
|---|---|---|---|
| 17. 9. Hviezdoslavova `160558` | 69 / 89 | 69 / 12 | špatně −77 |
| 18. 9. Hviezdoslavova `155329` | 3 013 / 126 | 3 015 / 122 | +2 / −4 |
| 27. 9. Hviezdoslavova `172546` | 1 466 / 421 | 1 427 / 364 | −39 / −57 |
| 27. 9. Hviezdoslavova `173033` | 1 641 / 211 | 1 640 / 184 | −1 / −27 |
| 25. 9. Modřany `142428` | 9 933 / 0 | 9 908 / 0 | −25 / 0 |
| 25. 9. Modřany `144658` | 18 295 / 129 | 18 253 / 110 | −42 / −19 |
| 29. 9. Modřany `150844` | 4 049 / 4 | 4 002 / 4 | −47 / 0 |
| 29. 9. Modřany `151634` | 2 207 / 126 | 2 207 / 159 | 0 / **+33** |
| 23. 9. Modřany `143515` | 3 / 0 | 3 / 6 | 0 / **+6** |
| ostatní (12 jízd, vč. Robotouru) | | | do ±2 |
| **celkem 23 jízd** | **59 230 / 1 208** | **59 078 / 1 063** | **−152 / −145** |

Co se mění, ukazují konkrétní cykly (blok *ZMĚNY PROTI 4 NEJBLIŽŠÍM ÚSEKŮM*):

- **17. 9.:** 77× Ok → nejednoznačné, všechna byla na jižní ulici daleko od GPS; soupeřem je teď
  severní ulice (χ² 5,8–8,9 proti 3,7–6,7).
- **27. 9.:** 97× Ok → nejednoznačné na **správné** ulici (1–2 m, χ² ~0,01): je to hned po startu,
  kdy má póza nejistotu desítek metrů, a ulice 34 m daleko dostane χ² 1,4–3,2. Z pohledu χ² je to
  poctivé — póza opravdu neví.
- **29. 9. (+33) a 23. 9. (+6) — nový projev:** nejbližší cesty (1,5–3,8 m, u GPS) vypadnou na χ²
  25–75 (rozdíl směru těsně pod vetem 45°), a vzdálenější cesta (7 m), která se do 4 nejbližších
  úseků nevešla, projde těsně pod prahem (6,4–9,2) a vyhraje sama. Limit 4 tu dřív fungoval jako
  skrytý strop vzdálenosti. Kořen je týž jako 17. 9.: směr, podle kterého se cesty třídí, je vedle.

- V Modřanech (25. a 29. 9., čtyři jízdy) dává dnešní konfigurace s odstupem ∞ i 8 m **totéž**:
  GPS od osy vítěze p50 0,8–1,4 m, σ polohy 0,2–0,9 m — koridor z jedné hrany měří pořád a souběžná
  ulice tam není. Na tamních jízdách přehrání s dnešní konfigurací drží pózu p50 0,07–0,89 m od
  osy sítě (jízda 0,05–5,6 m).

`MaxLateralDisagreementM` rozhoduje zároveň o dvou různých otázkách:

1. **„Jsem vůbec na téhle cestě?"** — přiřazení k hraně (data association).
2. **„Není to odlehlá hodnota?"** — gating měření.

Práci 2 už řeší `GateMode.Soft` ve fúzi, a řeší ji dobře (rozhodnuto 22. 8. 2026 z měření: s
`Reject` se zahodilo 77 % korekcí, protože velký nesouhlas **je** z pohledu filtru odlehlá hodnota
— jenže právě ten má měření opravit). ⚠️ **Tvrdá brána na 1,5 m ale stojí PŘED ní**, takže měkký
gating se k těm měřením vůbec nedostane. Dvě rozhodnutí o téže věci si odporují.

Práce 1 se **příčnou vzdáleností dělat nemá** — to je právě ta veličina, kterou neznáme; je to
kruhem. Na přiřazení je potřeba údaj **nezávislý na poloze**, a jeden takový je po ruce:
`HeadingDisagreementRad` (= směr koridoru v rámci robotu proti azimutu hrany) závisí na **kurzu**,
ne na poloze. Dnes do výběru hrany nevstupuje vůbec.

### Co by pustila jiná brána (z 2 256 cyklů s hranou)

| okno azimutu | příčná 1,5 m | 3 m | 5 m | 8 m | bez brány |
|---|---|---|---|---|---|
| bez okna (**dnes**) | **538 (23,8 %)** | 1 076 (47,7 %) | 1 714 (76,0 %) | 2 196 (97,3 %) | 2 256 (100 %) |
| ±30° | 241 (10,7 %) | 465 (20,6 %) | **782 (34,7 %)** | **1 082 (48,0 %)** | 1 141 (50,6 %) |
| ±15° | 207 (9,2 %) | 361 (16,0 %) | 656 (29,1 %) | 878 (38,9 %) | 937 (41,5 %) |

Čtou se z toho tři věci:

- **Rozšířit samotnou příčnou bránu je nebezpečné.** Na 5 m projde 76 % cyklů, ale skoro polovina
  z nich je napárovaná na **příčnou ulici** — dnes je zahazuje právě ta úzká brána, tedy *omylem*,
  jako vedlejší účinek. Bez náhrady by se ta ochrana ztratila.
- **Okno azimutu je ten správný filtr.** Samo o sobě sráží množinu na 50,6 % a **95 % toho, co
  pustí, je stejně pod 8 m** — po jeho zavedení už příčná brána skoro neváže a může být volná.
- **Kombinace dá víc dat než dnešek, ne míň:** ±30° + 8 m je **1 082 proti dnešním 538**, tedy
  **2×** — a jsou to měření, u kterých máme důvod věřit, že jsou ze správné cesty.

⚠️ Okno ±15° je dnes příliš těsné, protože kurz má sám bias 15–20°. Po opravě magnetometru se
rozdělení posune a ±15° bude nejspíš správně — tabulka se má **přeměřit**, ne přepočítat.

⚠️ Pořádná léčba není filtr, ale **výběr**: `RoadAxis.Match` bere z `NearestEdge` **jedinou**
kandidátní hranu, takže azimut umí špatné přiřazení jen *zamítnout*, ne *opravit*. S *k* nejbližšími
hranami a výběrem podle vzdálenosti **i** azimutu by se ta správná hrana našla i tehdy, když není
nejbližší — a výtěžnost by přesáhla oněch 50,6 %.

### Jak složit odchylku vzdálenosti a odchylku směru do jednoho čísla

Lineární kombinace `a·|Δd| + b·|Δφ|` má dva volné parametry, které nejde z ničeho odvodit — metry
a stupně se sčítat nedají. **Řešení je nedělit váhami, ale sigmami:** obě veličiny mají svou
nejistotu, takže se každá vydělí tou svou a sčítá se až **bezrozměrně**. Vznikne Mahalanobisova
vzdálenost, tedy χ² se **dvěma stupni volnosti**:

```
χ² = Δd² / (σ²_póza,příčně + σ²_koridor,příčně)  +  Δφ² / (σ²_póza,kurz + σ²_koridor,kurz)
```

Váhy tím **zmizí** — nenastavují se, **měří se**. Navíc má výsledek známé rozdělení, takže práh
není odhad: **5,99 (95 %)**, **9,21 (99 %)**. Je to standardní *nearest-neighbour data association*
z trackingu, ne vynález pro tenhle projekt.

**Všechny čtyři σ jsou po ruce:** `RobotState.Covariance` cestuje s pózou i do záznamu
(`RobotStateMsg`), příčný směr je normála hrany, takže `σ²_póza,příčně = nᵀ P_xy n`
a `σ²_póza,kurz = P[ITh,ITh]`; koridor hlásí `SigmaLateral` a `SigmaDirectionRad`.
`RoadNetwork.NearestEdge` je prostý průchod přes všechny hrany, takže *k* nejbližších kandidátů
nestojí nic navíc.

### ⚠️ Naměřeno: s hlášenými σ by to zamítlo všechno

`ARBot.Analyze corridor` to od 16. 9. 2026 tiskne (blok *PODKLAD PRO PRIRAZENI K HRANE*), nad
2 256 cykly s hranou:

| | p50 | p90 | max |
|---|---|---|---|
| σ pózy příčně | 1,407 m | 1,868 m | 9,06 m |
| σ koridoru příčně | 0,073 m | 0,131 m | 0,307 m |
| σ pózy kurz | **1,096°** | 1,199° | 1,532° |
| σ koridoru kurz | 0,656° | 1,172° | 4,111° |
| **χ² příčně** (hlášené σ) | **4,24** | 26,1 | 42,8 |
| **χ² kurz** (hlášené σ) | **220,7** | 5 074 | 6 348 |
| χ² kurz (podlaha 10°) | **4,10** | 82,8 | 122,6 |

Čte se z toho to podstatné: **σ pózy je optimistická a Mahalanobis ji zdědí.** Filtr hlásí σ kurzu
**1,1°**, zatímco skutečná chyba kurzu je 15–20° — χ² kurzu proto vyjde **220** i tam, kde je hrana
správná, a test by zamítl úplně všechno. Táž past jako `YprU` u kompasu, `gpsposstd` u GPS a
`Reject` u gatingu korekcí; v tomhle projektu už počtvrté.

**Léčba je stejná jako u kompasu: podlaha na σ, ne jiná formule.**

```
σ²_assoc,příčně = max(nᵀ P_xy n, podlaha_d²) + σ²_koridor,příčně
σ²_assoc,kurz   = max(P[ITh,ITh], podlaha_φ²) + σ²_koridor,kurz
```

S podlahou kurzu **10°** spadne χ² kurzu z 220 na **4,10** (p50) a rozdělení se rozestoupí:
správná přiřazení kolem prahu, příčné ulice v chvostu (p90 82,8). Podlaha příčně má být ~**3 m**
(naměřený odstup pózy od vozovky), jinak zbude χ² příčně p50 4,24 — taky zbytečně přísné.

⚠️ Obě podlahy jsou **konfigurace, ne konstanty v kódu**: po opravě magnetometru se podlaha kurzu
sníží na ~3° a test se sám zostří. Dokud robot není k dispozici, platí 10°.

### ⚠️ Přímka nemá orientaci — a v `Send()` je to živá vada (9,4 % cyklů)

Kamera vidí cestu, ale **ne kterým směrem po ní jedeme**: směr `x` a `x + 180°` jsou totéž.
Rozhodnout to umí jen **kurz robotu**.

Na **mapové** straně už to `RoadAxis.Match` dělá správně — vektor hrany se překlopí tak, aby měl
s kurzem kladný skalární součin, takže `HeadingRelRad` je konstrukcí v (−90°, 90°) a je
**zorientovaný**. Na **kamerové** straně ale `RoadCorridor.DirectionRad` složený na ±90° je,
zorientovaný není (kamera to neumí) — a `CorridorLocalizer.Send()` ty dvě veličiny odečte
**bez složení a bez rozhodnutí o smyslu**:

```csharp
double edgeDir = fix.PoseTheta + a.HeadingRelRad;
engine.Enqueue(new HeadingMeasurement(edgeDir - c.DirectionRad, ...));
```

Když je cesta zhruba kolmá na kurz, vyjde jedno číslo u +89° a druhé u −89° a do fúze jde kurz
otočený až o 180°. **Naměřeno nad `20260916-164926.rec`: u 40 ze 424 přijatých cyklů (9,4 %)**
by výsledek padl na opačnou stranu přímky. `HeadingMeasurement.Residual` sice normalizuje na ±180°,
takže to numericky nevybuchne — jenže s `GateMode.Soft` se takové měření **nezahodí, jen odtlumí**,
a do kurzu se pustí. Dnes to nic nedělá jen proto, že `corridorsend=false`.

**Správně:** složit *nesouhlas* na ±90° a **teprve pak** z něj udělat směr, s odkazem na kurz:

```csharp
double d   = Wrap180(a.HeadingRelRad - c.DirectionRad);   // rozdíl dvou PŘÍMEK, (−90°, 90°]
double th  = Orient(fix.PoseTheta + d, fix.PoseTheta);    // dvojici d / d+180° rozhodne kurz
```

`HeadingDisagreementRad` se má ukládat **už složený** — dnes se ukládá surový a jako diagnostika
tedy může hlásit 178° tam, kde je nesouhlas 2°.

⚠️ **Cena té léčby, se kterou se musí počítat:** jakmile se smysl cesty rozhoduje podle kurzu,
**koridor už nikdy nemůže říct „jsi otočený o 180°"** — potvrdil by jakýkoli kurz, i obrácený.
Malé chyby opravuje, na převrácení je **strukturálně slepý**. Jediná reference, která 180° chytí,
je **kurz nad zemí z GPS** (Doppler je skutečný směr, ne přímka), takže na převrácení má hlídat on.

✅ **Práh té orientace (90°) leží přesně tam, kde je rozhodnutí nejednoznačné** — u cesty kolmé na
kurz. Veto na azimut ±45° (níž) ale takový cyklus zamítne dřív, než se orientace vůbec rozhoduje,
takže se ty dvě pojistky doplňují: rozhodnutí o smyslu se pak nikdy nedělá blízko své vlastní
nespojitosti.

ℹ️ **Na rozbor přiřazení to vliv nemělo** (ověřeno): po složení na ±90° vyšla pásma nesouhlasu
kurzu **beze změny** (606 / 535 / 1 / 1114), takže oněch 49 % „příčných ulic" jsou skutečně příčné
ulice, ne artefakt přetečení. Na srovnání s GPS vliv mělo: sdružená robustní sd **7,62 → 4,28°**
(proložení je tedy ~9× optimističtější, ne 15×); hlavní cesta zůstala na +0,42° / 2,30°.

### Dvě pojistky, které k tomu patří

1. **Tvrdé veto na azimut** (~±45°) *před* χ². Součet totiž dovolí, aby výborná příčná shoda
   vykompenzovala špatný úhel — jenže kolmá ulice není „trochu mimo", je **kategoricky jiná cesta**.
   S podlahou 10° sice 90° dá χ² ≈ 81 a součet to neutáhne, ale veto je levné a nezávislé na tom,
   jak kdo nastaví podlahu.
2. **Odstup od druhého kandidáta.** Když dvě hrany vyjdou podobně, přiřazení je **nejednoznačné**
   a správná odpověď je **neposlat nic**, ne vybrat tu o chlup lepší. Prakticky: nejlepší musí
   druhého porazit o pevný rozdíl χ² (např. 4, tedy poměr věrohodností ~7:1), jinak
   `CorridorFixReason.AmbiguousEdge`. Tohle je přímo ta situace „nemohl si být jistý, jestli jsem
   na správné cestě" — a robot ji má umět **přiznat**, ne uhodnout.

⚠️ **Šířka jako třetí člen se nabízí, ale v téhle mapě nerozliší nic** — `Hviezdoslavova.osm` nemá
ani jeden tag `width`, takže všechny cesty mají default 3 m. Do skóre patří (je na póze nezávislá,
σ z `RoadWidthEstimator`u), ale přínos bude nulový, dokud nebude buď naučená šířka, nebo mapa
s tagy. Přispívat má **jen u hran s důvěryhodným odhadem**, jinak nulou.

## ✅ Přiřazení k hraně přes χ² — hotovo (16. 9. 2026)

Implementováno; **magnetometr se nečekal**, protože podlaha σ kurzu tu vadu pojme (viz níž).

### Co vzniklo

| část | kde |
|---|---|
| *k* nejbližších hran | `RoadNetwork.NearestEdges(p, k, maxDistanceM)` |
| vztah pózy ke **konkrétní** hraně | `RoadAxis.Relate(...)` — `Match` zůstal beze změny |
| skóre a výběr | `ARBot.Common/Localization/EdgeAssociator.cs` |
| nastavení a meze | `EdgeAssociationConfig` (+ `Validate()`) |
| parametry | `assoc` / `assock` / `assocveto` / `assocfloorlat` / `assocfloorlong` (od 29. 9. 2026) / `assocfloorhdg` / `assocchi2` / `assocmargin` |
| nové důvody | `CorridorFixReason.EdgeMismatch` (10), `AmbiguousEdge` (11) |
| skóre do záznamu | `RoadCorridorMsg` **verze 6**: `AssocChi2`, `AssocChi2Second`, `AssocCandidates` |

`assoc=false` vrací přesné chování do 16. 9. 2026 (nejbližší hrana) pro A/B.

### Tři pasti, které se našly až při psaní

⚠️ **1. Obousměrná cesta je v síti dvě hrany se shodnou geometrií.** Kdyby šly do kandidátů obě,
byl by druhý kandidát týž kus asfaltu a **každé** přiřazení by vyšlo jako nejednoznačné.
`NearestEdges` je proto slučuje přes neorientovaný klíč `(uzel, uzel, way)`.

⚠️ **2. OSM cesta je rozdělená na segmenty mezi lomovými body — a to je horší.** Sousední
kolineární segment je samostatná hrana s **větší vzdáleností** (projekce se ořízne na konec úsečky),
ale `RoadAxis.Relate` počítá příčnou polohu i sklon z **přímky**, na které segment leží — u
kolineárního souseda tedy vyjde **přesně totéž** a χ² jsou shodné. Test nejednoznačnosti by zamítl
**každou rovnou cestu**. Proto se sbírají **hypotézy, ne hrany**: kandidáti se stejnou osou
(do `SameHypothesisLateralM` 0,5 m a 5°) spolu nesoutěží. Kritériem je záměrně **výsledek**, ne
`WayId` — táž ulice může pokračovat pod jiným id a jedna cesta se může zalomit.

⚠️ **3. Práh orientace i veto řeší tutéž nespojitost, ale jen jedno z nich je záměr.** Rozhodnutí
„kterým směrem cesta vede" má skok u 90°; veto ±45° takový cyklus zamítne dřív. Regresní test na
převrácení proto musí přiřazení **vypnout** (`assoc=false`) — jinak by testoval součin obou pojistek
a neřekl by nic o `Send()` samotném.

### Ověřeno

- **1 584 / 140 / 115 testů** pod `x64` (22 nových: `EdgeAssociatorTests`,
  `CorridorHeadingOrientationTests`, `RoadCorridorMsgAssocTests`).
- **Regresní test na převrácení kurzu prokazatelně chytá vadu**: po dočasném vrácení staré formule
  spadne (odhad se překlopí z −89° na +87,8°), po obnovení projde.
- **Běh v simulaci** (`ARBot.Headless`, `virtualhw=true`, `SyntetickyRovny.osm`, 71 s,
  `corridor=true corridorsend=true`): zpráva verze 6, **845 z 855 cyklů `Ok` (98,8 %)**, korekce
  se skutečně posílají (845 příčných + 845 kurzu), **žádný `AmbiguousEdge`** — past se segmenty je
  ošetřená i v provozu, ne jen v jednotkovém testu. Parametry dorazily do účinné konfigurace.
- Starší záznamy (verze 5) se čtou dál; `ARBot.Analyze corridor` u nich vypíše původní trychtýř
  a blok skóre vynechá.

⚠️ **Na zařízení neběželo nic** a **nad `20260916-164926.rec` to přeměřené není** — `ARBot.Analyze`
záznam nepřehrává přes lokalizátor, takže odhad „±30° + 8 m dá 1 082 místo 538" zůstává **odhadem
z rozdělení**, ne výsledkem nové cesty kódu. Ověří to až nový záznam.

⚠️ **Prahy jsou odhad, ne měření** — kromě `assocfloorhdg=10`, které vychází ze změřené chyby kurzu
15–20°. `assocmargin=4` a `assocveto=45` jdou proladit offline ze `AssocChi2` / `AssocChi2Second`
v záznamu; přesně proto tam jsou.

### Robotour 19. 9. 2026: přepočet přiřazení s jinou podlahou kurzu (27. 9. 2026)

Kolo 3b a Kolo 4 byly první jízdy přiřazení přes skutečné křižovatky. Kolem 37 % proložených
oboustranných koridorů v nich skončilo jako `AmbiguousEdge`, tedy druhý kandidát byl méně než
`assocmargin=4` za vítězem. Přitom kurzová složka χ² měla p50 jen ~0,02, takže podlaha 10° je po
opravě magnetometru zbytečně volná a kurz skoro nerozlišuje.

**Měřidlo:** `ARBot.Analyze assocreplay <rec> --map=OSM/Robotour2026-ver1.osm` znovu pustí
`EdgeAssociator` nad zaznamenanými cykly. Vstupy jsou stejné jako za jízdy (koridor a póza ze
`RoadCorridorMsg`, kovariance z nejbližšího `RobotStateMsg`, síť z téže mapy po `mapprune`,
`MaxEdgeDistanceM = 8` z doby Robotouru), mění se jen podlaha a odstup. Opakovat jízdu by A/B nebylo:
jiné světlo, jiná póza, jiný provoz.

- **Ověřeno proti známé odpovědi:** s parametry z jízdy přepočet vrátí **shodný verdikt u 8 238 z
  8 238** (Kolo 3b) a **3 258 z 3 258** (Kolo 4) cyklů. Skóre se od záznamu liší o 0,000.
- **Nezávislá kontrola správné cesty:** vybraná cesta musí být od GPS fixu nejvýš o 2 m dál než
  cesta k němu nejbližší. Reference (cykly přijaté už za jízdy) splňuje 99,8 % / 99,4 %. Shoda
  podle samotného id cesty by byla past: u křižovatky, kde nejednoznačnost vzniká, je „nejbližší
  cesta“ podle GPS náhoda mezi sousedními úseky (vycházelo 72–89 % i pro zjevně správný výběr).

Tabulka při `assocmargin=4`. Sloupec *nově* = cykly, které za jízdy přijaté nebyly a teď jsou.
Sloupec *jiný vítěz* = podlaha převrátila pořadí kandidátů a vybrala jinou osu, než byl nejlepší
kandidát za jízdy.

| `assocfloorhdg` | Kolo 3b: Ok | nově | jiný vítěz | nově u GPS | Kolo 4: Ok | nově | jiný vítěz | nově u GPS |
|---|---|---|---|---|---|---|---|---|
| **10° (jízda)** | 5 079 (61,7 %) | — | — | — | 2 047 (62,8 %) | — | — | — |
| 7° | 5 138 | 61 | 0 | 100 % | 2 162 | 117 | 0 | 100 % |
| **5°** | **5 596 (+10 %)** | 538 | **5** | 100 % | **2 223 (+9 %)** | 187 | **0** | 100 % |
| 3° | 6 524 (+28 %) | 1 497 | **68** | 100 % | 2 535 (+24 %) | 527 | 0 | 100 % |

- **Na 5° je zisk čistý:** přibude ~10 % přijatých cyklů, pořadí se převrátí jen v 5 z 8 238
  cyklů a všechny nově přijaté jsou u GPS.
- **Změněný vítěz je změna K LEPŠÍMU** (blok *ZMENENY VITEZ*: medián vzdálenosti GPS fixů
  v okně ±5 s od osy staré a nové hrany, rozhoduje rozdíl nad 1 m, sousední cykly sloučené do
  epizod). Ve **všech** případech (5° i 3°, margin 4 i 2, obě kola) je to **tatáž OSM cesta**,
  jen jiný úsek: zakřivená cesta 33898716 v Kole 3b, 14:22–14:24. Stará volba brala sousední
  segment za ohybem, který míří 18–25° mimo kurz; nová bere segment se směrem 2–8°, tedy ten,
  na kterém robot je. Verdikt GPS: na 5° **2 lepší, 0 horších, 3 nerozhodnuté**, na 3° **28 : 0 : 40**
  (6 epizod), na 5°/margin 2 **15 : 0 : 13**. Nerozhodnuté jsou ty, kde se osy obou segmentů
  v okolí robota liší o méně než 1 m.
- ⚠️ **Poloha sama u křižovatky nestačí** (upozornil autor): příčná ulice prochází místem, kde
  robot je, takže vzdálenost GPS od přímky ji neodliší. Druhá nezávislá kontrola je proto
  **směr**: úhel mezi osou vybrané hrany a **kurzem z GPS** (Doppler, jen při jízdě nad 0,5 m/s),
  jako přímky 0–90°.
  - Reference (přijaté za jízdy): p50 **3,1° / 4,9°**, p90 9,9° / 11,4°, nad 30° 0,2 % / 0,0 %.
  - **Nově přijaté** na 5°: p50 5,6° / 4,0°, p90 14,3° / 17,4°, **nad 30° 0,0 %**; na 3° nad 30°
    0,2 % / 0,0 %. Na **příčnou ulici tedy nové přijetí nepárovalo nic**.
  - **Změněný vítěz podle směru:** 5° **2 : 0**, 3° **64 : 0** (1 nerozhodnutý, 3 ve stání),
    5°/margin 2 25 : 0. Jediný „horší“ je na 3°/margin 2 (1 cyklus). Stará osa míří 13–21°
    mimo kurz z GPS, nová 2–10°.
  - **Proč je to vždy tatáž cesta:** příčná ulice (~90°) je za vetem `assocveto=45` a do
    soutěže vůbec nevstupuje. Nejednoznačnost proto vzniká mezi **segmenty téže zakřivené cesty**
    a u **rozvětvení pod ostrým úhlem**, ne u pravoúhlé křižovatky. Kde přesně zbylých ~2 600
    nejednoznačných leží (u uzlu se třemi a více hranami, nebo v ohybu), změřené není.
- **Na 3° přibude ještě víc** (+28 % / +24 %) a obava, že podlaha začne rozhodovat místo dat, se
  **nepotvrdila**: nižší podlaha tu jen víc váží souhlas směru koridoru se segmentem. ⚠️ Všechny
  změny jsou ale z **jediného místa** a dvou minut jízdy, takže to je dobrý signál, ne důkaz.
  Hlášená σ kurzu za jízdy je 2–4° (18. 9.), takže 3° je pod ní.
- **Nově přijaté cykly v Kole 3b mají příčný nesouhlas p90 ~6 m** (v Kole 4 jen 0,4–0,8 m).
  Protože jsou všechny u GPS, je to **skutečná chyba pózy** (v Kole 3b ujelo až 20–28 m, viz
  „Jak velké `corridorstd=`“), tedy přesně ty korekce, které byly potřeba. Neprošly kvůli tomu,
  že u křižovatky nešel rozlišit druhý kandidát.
- **Odstup `assocmargin=2`** je druhá páka se stejným směrem: na 10° přidá jen 126 / 123 cyklů,
  na 5° 1 149 / 415, ale s 28 převrácenými vítězi v Kole 3b. Nerozhoduje se tu o ní.
- `EdgeMismatch` („nic nesedí“) mírně roste (Kolo 3b 6 → 31 na 5°): užší podlaha vyřadí kandidáta,
  jehož směr se od koridoru liší o víc než ~5 σ. Ve sloupci Ok je to už započtené.

✅ **Autor týž den rozhodl: výchozí `assocfloorhdg=5`** (`EdgeAssociationConfig`, registr parametru
čte default odtud). Cena je zapsaná v testu `BezPODLAHYsigmyKurzu_bySpravnaHranaNEPROSLA`: při chybě
kurzu 16° (stav 16. 9.) podlaha 5° zamítne i správnou hranu. Měřidlo `assocreplay` má parametry
z jízdy zadané **výslovně** (10°), ne z defaultu, jinak by se po změně tiše ověřovalo proti něčemu
jinému, než s čím se jelo. ⚠️ **Na zařízení neběželo.**

⚠️ **Omezení:** jde o přepočet **prvního řádu**. Víc přijatých měření by fúzi vedlo jinudy a další
pózy by byly jiné. Šířkové brány za přiřazením se nepřehrávají, takže do fúze by šlo méně cyklů
než v sloupci Ok. Kontrola proti GPS s tolerancí 2 m nerozliší dva kandidáty, kteří jsou od GPS
oba do 2 m a u křižovatky ani příčnou ulici. Proto se čte hlavně kontrola **směrem** (kurz z GPS).

## Podélný přesah za konec úsečky — `assocfloorlong=` (29. 9. 2026)

**Nález.** Jízdy 29. 9. 2026 v Modřanech (`20260929-150844.rec` Track, `-151634.rec` FreeRun):
`AmbiguousEdge` v **51 % a 33 %** cyklů, do fúze za celou Track jízdu skoro nic a póza ujela
příčně o 10 a 16 m. Měřidlo `ARBot.Analyze assocwhy` rozloží přiřazení na hypotézy: druhým
kandidátem byl v **99 %** nejednoznačných cyklů **jiný úsek téže cyklostezky**, p50 46–51 m od
pózy. `RoadAxis.Relate` počítá příčnou polohu z **přímky** úseku, takže úsek zalomený o 1–2° má
ve vzdálenosti 50 m osu o metr vedle — víc než `SameHypothesisLateralM` (0,5 m), a při podlaze
příčné σ 3 m je rozdíl χ² ~0,1 proti požadovanému odstupu 4. `NearestEdges` přitom řadí kandidáty
podle vzdálenosti k **úsečce**, ale skóre ji nepoužívalo vůbec.

**Byla to regrese z 26. 9.** Do té doby držel vzdálené úseky mimo kandidáty strop
`MaxEdgeDistanceM` = 8 m; s ním sedí přepočet na starší záznamy 99,6–99,9 %, bez něj 41–73 %.
Nejednoznačnost sousedních úseků v **zatáčkách** ale existovala i s 8 m (Robotour, ~37 %
proložených koridorů — tentýž mechanismus, jen s větším zlomem, který 27. 9. částečně léčilo
snížení `assocfloorhdg` na 5°).

**Léčba.** Kandidát, za jehož koncem úsečky póza leží o `d` metrů, dostane k χ² přirážku
`(d / σ_podél)²`, kde `σ_podél = max(kovariance pózy podél hrany, assocfloorlong)`, výchozí
**3 m** (skládá se přes maximum jako příčná podlaha; filtr je sebejistější, než odpovídá
skutečnosti, takže prakticky rozhoduje podlaha). Úsek, vedle kterého robot stojí, přirážku
nedostane, takže **skutečná** nejednoznačnost souběžných cest zůstává. Přirážka je 1 při přesahu
3 m, 4 (= odstup) při 6 m, 9 (≈ strop) při 9 m a 278 při 50 m. Přesah nese `RoadAxisMatch.OverhangM`.
`MaxEdgeDistanceM` zůstává ∞ (rozhodnutí autora). ⚠️ **`assocfloorlong=0` znamená „přesah se
nepočítá“** (chování do 29. 9. pro A/B), ne „bez podlahy“ jako u `assocfloorlat`.

**Přepočet nad záznamy** (`assocwhy`, parametry z jízdy, `--maxedge=∞`; skutečný `EdgeAssociator`
dává tentýž verdikt jako měřidlo ve 100 % z 39 871 cyklů):

| záznam | Ok dnes | Ok s přesahem | nově u GPS (2 m) | změněná cesta u dnes Ok | ztraceno |
|---|---|---|---|---|---|
| 29. 9. Track (Modřany) | 137 | 4 053 | 100 % | 0 | 19 |
| 29. 9. FreeRun (Modřany) | 306 | 2 333 | 99,6 % | 0 | 37 |
| 25. 9. Track (Modřany) | 1 881 | 9 519 | 100 % | 0 | 52 |
| Robotour Kolo 3b | 1 187 | 5 872 | 99,9 % | 0 | 4 |
| Robotour Kolo 4 | 1 165 | 2 871 | 100 % | 0 | 0 |
| 18. 9. Track (Hviezdoslavova) | 3 126 | 3 158 | 100 % | 0 | 0 |
| 27. 9. Track (Hviezdoslavova) | 2 101 | 2 098 | — | **9** | 3 |
| 27. 9. FreeRun (Hviezdoslavova) | 1 924 | 1 920 | — | 0 | 4 |

S limitem 8 m (jak jely záznamy do 26. 9.) přidá přesah v Kole 3b +780 a v Kole 4 +817 cyklů.
⚠️ Těch 9 změněných cest z 27. 9. GPS nerozhodne — ležela tehdy p50 4,7 m od cesty.
⚠️ **Cena:** když póza podélně ujede o víc než ~6 m **za zatáčku**, dostane přirážku i úsek, u
kterého robot skutečně je; v zatáčce ale zároveň rozhoduje kurz. ⚠️ Přepočet prvního řádu (víc
přijatých měření by vedlo fúzi jinudy), šířkové brány za přiřazením se nepřehrávají.
⚠️ **Na zařízení neběželo.**

## Práh inlierů `MinInliers` — změřeno ze záznamů (17. 9. 2026)

`MinInliers` (dnes 25) je **největší ztrátová brána proložení koridoru** — nad
`20260917-160558.rec` zahodila 3 987 z 6 173 cyklů. Práh vznikl na starším záznamu odjinud
a jeho zdůvodnění je konkrétní: bez něj se do statistiky míchaly přímky proložené 3–6 body,
které vyjdou **kolmo na cestu** (šířka až 10 m, směr −88°), a šířka měla sd 3,3 m místo 0,45 m.

Změřit to jde **bez nového výjezdu**, protože `RoadCorridorMsg` nese inliery i **úsečky obou
hranic** i u cyklů, které brána zamítla (`CorridorFinder` je ukládá záměrně dřív, než zamítá).
Dělá to blok *PRAH INLIERU* v `ARBot.Analyze corridor`.

| práh | `20260917-160558` koridorů / mimo 1–8 m | `20260916-164926` koridorů / mimo 1–8 m |
|---|---|---|
| 10 | 2948 / 3,6 % | 3739 / 3,3 % |
| 15 | 2513 / 2,0 % | 3399 / 2,6 % |
| **20** | 1181 / 0,9 % | 2986 / **1,7 %** |
| **25 (dnes)** | 635 / 0,0 % | 2354 / **2,0 %** |
| 30 | 268 / 0,0 % | 1321 / 2,6 % |

⚠️ **Podstatný je pravý sloupec, ne přírůstek koridorů.** Při dnešním prahu 25 už je nesmyslná
šířka 2,0 %, kdežto při prahu 20 jen 1,7 % — tedy **méně**. Ta závislost je **nemonotónní**,
což znamená, že **práh tu vadu neřídí**: případy s kolmou přímkou nejsou soustředěné v cyklech
s málo inliery. Nula na záznamu ze 17. 9. je vlastnost toho záznamu, ne prahu.

Druhý signál týmž směrem: cykly, které by nižší práh pustil navíc, procházejí testem
**rovnoběžnosti častěji** než ty dnes přijaté (65 % proti 47 % nad 17. 9.) — přesný opak toho,
co by „málo inlierů = šum" předpovídalo. Rozdělení šířky se přes všechny prahy prakticky nemění
(p50 3,00–3,16 m).

⚠️ **Neplyne z toho, že by se tím něco spravilo.** Měří se jen stupeň *proložení*; jestli by ty
koridory navíc prošly přiřazením hrany a příčnou bránou, se z těchto záznamů říct nedá — 17. 9.
byl rozbitý kurz a póza 2,5–4,5 m mimo mapovanou vozovku, takže se stejně ztrácelo všechno až
dál. A „šířka v 1–8 m" je slabé měřítko: přímka proložená na špatnou hranu (obrubník místo trávy)
dá věrohodnou šířku taky.

⚠️ **Past v samotném měřidle, na kterou se přišlo až kontrolou proti známé odpovědi.** Offset
hranice se musí měřit v **patě kolmice z počátku** (`CorridorFinder.Offset` →
`ProjectOntoLine`), ne v libovolném bodě úsečky: normála koridoru je průměr obou hranic, takže
každá z nich s ní svírá až polovinu nerovnoběžnosti a `n · p` se podél přímky **mění**. Při 10°
a několikametrové úsečce to dělá decimetry — první verze bloku měřila z konce úsečky a kontrola
ji vrátila (šířka p50 0,05 m, max 0,39 m vedle). Proto blok **nejdřív dopočítá geometrii
i pro cykly, kde koridor vznikl, a porovná ji s uloženou hodnotou**; teprve když to sedí na
nulu, tiskne zbytek.

Od 17. 9. 2026 je práh parametr **`corridormininliers=`** (výchozí 25, tedy beze změny chování;
validátor 3–500). Výchozí hodnota se záměrně nemění, dokud A/B neproběhne na robotu. Stav vede
`lok-koridor-prah-inlieru-prisny` v [registru](ukoly.md).

✅ **Od 30. 9. 2026 je brána v PROCENTECH ŘÁDKŮ pravděpodobnostního obrazu** (rozhodnutí autora):
`corridorinliers=` pro oboustranný koridor a nově `corridorsingleinliers=` pro jednu hranu,
výchozí obojí **10 %** (síť 128 řádků → 13 bodů, plný snímek 480 → 48), účinně nejméně 3 body;
`corridormininliers=` zanikl. Důvod: hranice dávají jednu dvojici hran na řádek, takže pevný počet
bodů byl vázaný na rozlišení — síť 128×128 jich dá ~4× méně než histogram a pevných 20 zabilo
oboustranný koridor v Modřanech 29. 9. skoro celý ([semantic-segmentation.md](semantic-segmentation.md#-síť-mění-rozlišení-pravděpodobnostního-obrazu),
`ARBot.Analyze probres`). `CorridorSource` bere výšku obrazu ze snímku (`ImageProbability.Height`);
bez ní (testy, offline reporty) platí absolutní `MinInliers` / `SingleEdgeMinInliers` = 25.
`0` v parametru = absolutních 25 bodů. Simulace (histogram 480 řádků, brána 48) netrpí: FreeRun
75 s 96,5 % Ok proti 95,5 % s absolutní branou. ⚠️ Na zařízení neběželo.

### Otevřený úkol (→ registr): další krok

Stav a data vede [registr úkolů](ukoly.md); tady je jen seznam, co se téhle oblasti týká.

- **[Kalibrace magnetometru přestala účinkovat — přibylo železo od kabelů ke kamerám](ukoly.md#hw-zelezo-od-kabelu-kamer)** —
  kabely do definitivní polohy → minutový záznam s jednou otočkou na místě (rozpětí `|B|`)
  → `mission=magcal` s náklony na obě strany.
- **[Polovina cyklů koridoru se párovala na příčnou ulici](ukoly.md#lok-prirazeni-hrany-chi2)** —
  do výběru mapové hrany přibyl azimut (viz výš); ✅ `assocfloorhdg` **snížena na 5°** (27. 9. 2026,
  z přepočtu nad Robotourem; 3° je pod chybou kurzu za jízdy).
- **[Koridor v měřicím režimu — odtlumení a první měřicí jízda](ukoly.md#lok-koridor-merici-rezim)** —
  ✅ příčná brána **zrušena 18. 9. 2026** (obě podmínky splněny: azimut je ve výběru hrany od
  16. 9., velikost hlídá `GateMode.Soft`) — dřívější plán „rozvolnit `MaxLateralDisagreementM`
  na násobek σ pózy" se tím vyřídil sám: násobek σ pózy **je** χ² v `EdgeAssociator`u, takže druhá
  kopie téhož testu nebyla k ničemu. Pak přeměřit koridor a z posloupnosti `Width`/σ nastavit
  `corridorstd=` / `corridorheadingstd=` / `corridorhz=` — dekorelační čas chyby koridoru **pořád
  změřený není**, a měřicí záznam ho dát nemůže (kurz je vada, ne šum); první střízlivé číslo pro
  `corridorheadingstd=` je z tabulky výš **~2,3°** proti hlášeným 0,5°.

## První jízda s korekcemi z koridoru NAOSTRO (18. 9. 2026)

`records/test/20260918-154028.rec` (750 s, 13 415 `RoadCorridorMsg`) a `20260918-155329.rec`
(555 s, 10 341; **záznam je uťatý** — index bez konce, 229 B posledního rámce ztraceno, tedy
proces skončil bez uzavření souboru). Orange Pi, `config/pi-provoz.cfg`, `mission=track`
po `OSM/Hviezdoslavova.track`, kompas po kalibraci z 12. 9. Účinná konfigurace:
`corridor=true`, **`corridorsend=true (profil)`** — autor ho zapnul 17. 9. (commit `a44b4f4`),
takže tohle je **první záznam, ve kterém korekce z koridoru řídily pózu** (`poslana pricna
korekce 2 821 z 2 821 Ok`, resp. 2 889 z 2 889; fúzí nezahozeno nic). Autor to popsal jako
„robot se pěkně snapoval na koridor"; tady je, co o tom říkají data. Měřidla: `ARBot.Analyze
corridor` / `corridorfit` / `cameras` / `heading` / `corrections` / `localplan`.

### Kolik toho koridor dává — a proč jen za jízdy

| | 15:40 (`154028`) | 15:53 (`155329`) |
|---|---|---|
| cyklů celkem | 13 415 | 10 341 |
| `Ok` (došlo do fúze) | 2 821 (21,0 %) | 2 889 (27,9 %) |
| cyklů **za jízdy** (v > 0,3 m/s) | 5 067 | 5 458 |
| z nich `Ok` | **53,7 %** | **51,6 %** |
| `NotParallel` | 17,2 % | 14,5 % |
| `TooFewInliers` | 13,8 % | 18,2 % |
| `OneSideOnly` | 9,2 % | 10,6 % |
| `WidthNotTrusted` | 5,4 % | 4,4 % |
| cyklů **ve stání** (v ≤ 0,05 m/s) | 6 584 | 3 244 |
| z nich `Ok` | 0,6 % | 0,6 % |

Celkových 21–28 % tedy **není číslo o koridoru, ale o tom, kolik robot stál**: v prvním
záznamu stojí od ~320 s do konce (7 minut, viz níž), ve druhém prvních 130 s po volbě mise.
Ve stání koridor vzniknout nemá (robot kouká do trávy nebo do překážky, `OneSideOnly` 39 %,
`NotParallel` s rozevřením 65–72°). **Za jízdy dá koridor měření v každém druhém cyklu**, tedy
~9–10 měření za sekundu při ~19 cyklech/s — proti 5,2 % z měřicí jízdy 16. 9. (kde ale ztráty
seděly až za proložením: póza mimo vozovku a příčná brána).

### Kvalita přijatých měření

| veličina | `154028` | `155329` |
|---|---|---|
| šířka měřená p50 | 3,196 m | 3,204 m |
| šířka z filtru p50 | 3,216 m | 3,217 m |
| rezidua (L+R)/2 p50 / p90 | 0,072 / 0,123 m | 0,075 / 0,116 m |
| inliery L / R p50 | 45 / 41 | 40 / 44 |
| délka úsečky L / R p50 | 7,04 / 6,89 m | 6,97 / 6,98 m |
| podélný překryv úseček p50 | 6,61 m | 6,61 m |
| nerovnoběžnost p50 / p90 | 2,8° / 6,8° | 2,9° / 7,1° |
| σ příčně p50 | 0,072 m | 0,075 m |

Proložení stojí na ~40–45 bodech na stranu s rezidui 7 cm a **dosahuje ~7 m před robota**
(úsečky obou stran se překrývají na 6,6 m). Rozestup snímků dvojice nemá na nic vliv (pásma
0–20 až 200–300 ms dávají tytéž mediány) — kompenzace pohybu z 23. 8. funguje i na železe.

⚠️ **Příčný nesouhlas (p50 0,06 m, p90 0,19 m) se tentokrát nesmí číst jako přesnost.** Korekce
běžely naostro, takže póza je koridorem tažená a nesouhlas měří **konzistenci koridoru se sebou
samým**, ne s pravdou. Totéž platí pro šířku proti *filtru*. Ground truth v záznamu není; jediná
**nezávislá** reference je GPS, a ta má dekorelační čas desítky sekund (13. 10. 2026: za jízdy se za 10 s
mění nejvýš o ~0,3–0,8 m RMS, `T_d` celé chyby za jízdy neurčený) a zbytek proti odometrii p50 1,2–1,5 m
(`ARBot.Analyze gps`, blok A2b), tedy o řád hrubší než to, co se má měřit. Zda korekce pózu
**opravily nebo odtáhly**, se z těchhle dvou záznamů říct nedá.

### Přiřazení k hraně (`EdgeAssociator`) na zařízení poprvé — a nemělo co rozhodovat

`chi2 viteze` p50 0,004, p90 0,04–0,06; **nejednoznačných 3 z 3 147** a 8 z 3 197, bez sedící
hrany 0 a 22; druhý kandidát vůbec existoval jen ve 3 a 11 cyklech. Prakticky celá jízda vede
po jediné OSM cestě (`230064222`), takže χ² a veto byly správně, ale **test to nebyl** — křižovatky
tahle trať nemá. Cyklů s `|nesouhlas kurzu|` 10–30° je 11 a 43 (proti 1 114 z 2 256 16. 9.), ale
z jiného důvodu: kurz je po kalibraci kompasu v pořádku (viz níž), ne proto, že by přiřazení něco
zachránilo.

### ✅ Koridor jako reference kurzu — a fúze už kompas neopisuje

| | `154028` | `155329` |
|---|---|---|
| koridor − GPS kurz p50 / robustní sd | −0,95° / 2,64° | +0,25° / 2,39° |
| IMU yaw − GPS kurz p50 / sd | −2,54° / 3,93° | −1,60° / 4,64° |
| odhad fúze − IMU yaw | **0,39° ± 1,88°** | **−0,16° ± 4,05°** |
| odhad fúze − GPS kurz | −0,90° p50 | +0,10° p50 |
| σ proložení p50 | 0,60° | 0,61° → **4× optimistická** |

Do 12. 9. bylo `odhad − IMU yaw` = −0,01° ± 0,06° — fúze kurz z kompasu **přebírala**. Teď se
od něj odchyluje o stupně a **jde blíž ke GPS kurzu než kompas sám** (v jízdních minutách
prvního záznamu: IMU − GPS −2,7 / −4,7 / −3,2°, odhad − GPS −1,1 / −1,8 / −1,0°). To je první
změření **korekce kurzu z koridoru na zařízení** (`lok-kurz-koridor-prehlasovan-kompasem`,
dosud jen výpočet): koridor kurz reálně táhne. ⚠️ Zbytkový rozpor kompasu −1,6 až −2,5° proti
GPS je stejný, jaký zbyl 12. 9. po kalibraci (−3,7°) — konstanta, ne železo, a tahle jízda ji
neurčí. Kadence do fúze: **`corridorhz=0`, tedy ~10 měření/s** při dekorelačním čase, který
pořád změřený není; `corridorheadingstd=0`, ačkoli první číslo (~2,3–2,6° proti hlášeným 0,6°)
tu je potřetí. Gating (`corrections`): NIS p50 0,54 / 0,49, **0 % zamítnutých** — pro
konzistentní filtr se čeká ~5 %, tedy σ je spíš velká; skoky pózy nad 0,5 m jen 6 z 7 498 a
5 z 5 644.

### Co D435 vidí u hrany: každá kamera JEN svou stranu (`corridorfit`, nový blok)

`OneSideOnly` v reportu `corridor` říká jen, že jedna hrana zůstala bez bodů — ne která. Nový
blok *HRANICNI BODY PO KAMERE* v `corridorfit` to rozkládá po kameře a po minutách:

| kamera | snímků | bez levé hrany | bez pravé hrany | bodů L / R p50 |
|---|---|---|---|---|
| Left (`154028`) | 6 810 | 8,7 % | 46,8 % | 43 / 2 |
| Right (`154028`) | 6 606 | 63,9 % | 39,7 % | 0 / 17 |
| Left (`155329`) | 5 179 | 16,5 % | 54,4 % | 33 / 0 |
| Right (`155329`) | 5 162 | 60,6 % | 23,0 % | 0 / 31 |

Levá kamera dodává **levou** hranu, pravá **pravou**, druhou stranu jen sporadicky — což při
±29,3° natočení a 55° barevném zorném poli sedí (přímo před robotem je klín, viz
`lp-klin-mezi-zornymi-poli`). V jízdních minutách chybí vlastní hrana levé kameře v **1–6 %**
snímků a pravé v **1–15 %**; `OneSideOnly` za jízdy (9–11 %) je sjednocení obou. Tam, kde robot
stál nebo se otáčel, chybí i 90–100 % (minuty 10–12 prvního záznamu: pravá kamera bez jediného
bodu = kouká do překážky). **Koridor tedy stojí na tom, že OBĚ kamery vidí svou hranu** — výpadek
jedné D435 ho vypne celý, ne zpola.

### `NotParallel` za jízdy: rozevření ~20°, obě strany stejně, brána dělá svou práci

Z 874 / 790 zamítnutí za jízdy je `|dirL − dirR|` p50 **19,6° / 21,5°**, p90 51°; levá strana
je od osy dál ve 389 z 874, pravá ve 485 — tedy **žádná kamera to nevyrábí přednostně**.
Anatomie s vypnutým gatem (`corridorfit`): zahozená populace má rezidua **0,096–0,114 m proti
0,074–0,076 m** u přijaté a šířku p50 **1,8–2,3 m** (nad 20°: 1,7 m) při stejném počtu inlierů
(44–48). Rezidua horší a šířka nesmyslná ⇒ jsou to **proložení na jinou hranu** (sjezd, roh,
vnitřní okraj trávníku), ne rozšiřující se cesta — brána zahazuje, co má. Pásmo 10–14° (174 / 126
snímků) je hraniční: rezidua 0,077–0,112 m, šířka 2,7 m.

### ✅ Estimátor proložení na reálných datech: VŠECHNY varianty stejné (`lok-sirka-koridoru-plus-18-mm`)

`corridorfit --limit=0 --rep=3` nad `155329` (10 340 dvojic): `Ok` 3 209–3 232 pro *všechny*
varianty (LS 3 219, L1 3 227, Huber 3 212, Tukey 3 176), rezidua 0,076–0,079 m, vychýlení šířky
proti filtru −0,006 až −0,010 m u všech, rozpětí opakování se překrývají. Argument pro L1 ze
simulace (zešikmení od drsnosti trávy, +18 mm) **se na skutečné kameře neprojevil** — nikoli
proto, že by pravda byla známá (není), ale protože varianty **nedají rozdílný výsledek**, který
by šlo obhajovat. `LeastSquares` zůstává; otázka se zavírá, dokud nebude záznam s pravdou.

### Stání, které koridor vypnulo, není koridorová vada (→ `lp-zasek-v-blokovane-mape`)

`154028`: dvě celá kola Tracku (6 míst za 5 min, 15:40:40–15:45:42), pak na cestě k bodu 1/3
třetího kola robot od ~320 s zpomaluje na 0,05–0,12 m/s a od 380 s **stojí do konce záznamu**
(7 min): plán 5 cm, potvrzeně volno 0,00 m, `Blocked` ~50 % buněk, `AlreadyAtGoal` /
`EscapingBlocked`, 4× „NOUZOVE ZASTAVENI - kolize 0,00 m", hraniční body 1,7–2,8 m před robotem.
V 15:47:17 (t ≈ 409 s, robot už stál) zamrzla barva pravé D435 → supervizor zotavení, obě
pipeline zpět za 32 s — **druhé ověření zotavení kamer na skutečné poruše**, ale se stáním to
nesouvisí (přišlo o minutu později). `155329`: po volbě mise 50–120 s `EscapingBlocked` s nouzovým
zastavením v 59–85 % taktů, pak se rozjel a objel 5 míst. Co bylo před robotem, ze záznamu bez
snímků na obrazovce nevím — popsané, ne vysvětlené.

### Co z toho plyne

- Koridor **na zařízení funguje**: za jízdy měření v ~52 % cyklů, rezidua 7 cm, dosah 7 m, a
  fúze se podle něj **skutečně řídí** (kurz i příčně).
- **Přesnost pózy ověřená není** a s korekcemi naostro ani být nemůže ze self-konzistence.
  Potřeba je buď jízda s `corridorsend=false` po téže trati (A/B: kam se póza rozejde s GPS),
  nebo nezávislá pravda.
- Otevřené: `corridorhz`/`corridorheadingstd` z naměřeného (σ kurzu 4× optimistická, kadence
  10/s bez dekorelačního času), a **jak rychle póza po výpadku koridoru** (stání, jedna kamera)
  spadne zpět na GPS s `gpsposstd=30` — v těchhle záznamech není úsek, kde by to šlo změřit.

### Odtlumení pro soutěž 19. 9. — A/B v simulaci (18. 9. 2026 večer)

Autor po přečtení výše: *„zítra je soutěž, přijde mi vhodné trošku nafouknout σ koridoru, takhle
je asi moc silný."* V profilu na to čekaly tři zakomentované klíče; hodnoty se nevzaly z komentáře,
ale z měření výš (`corridorheadingstd=2.5` = robustní sd koridor − GPS kurz), a `corridorhz=2` je
kompromis mezi „nic" a 1 Hz z komentáře. Než to šlo do profilu, projelo se **pět běhů po 60 s
v simulaci** (`ARBot.Headless`, `SyntetickyRovny.osm`, `goal=`, prokluz pravého kola 2 %, bias
kurzu 3°, `gpsposstd=30` jako v profilu; měřeno `ARBot.Analyze corrections` proti `GroundTruthMsg`):

| varianta | do fúze | příčná chyba p50 | chyba kurzu p50 | celková chyba p50 |
|---|---|---|---|---|
| A dnes (0 / 0 / 0) | 860 z 860 | **0,003 m** | 0,13° | 0,22 m |
| B jen σ (0,1 m / 2,5°) | 1 051 z 1 051 | 0,006 m | 0,18° | 0,31 m |
| **C σ + 2 Hz** (do profilu) | 144 z 742 | **0,018 m** | **0,41°** | 0,27 m |
| D σ + 1 Hz | 71 z 690 | 0,030 m | 0,55° | 0,26 m |
| E bez korekcí | 0 z 678 | 0,843 m | 2,40° | 0,88 m |

Čtení: **celková** chyba je ve všech variantách podélná (prokluz, který koridor opravit nemůže a
GPS s `gpsposstd=30` taky ne) a mezi běhy kolísá; koridorová je ta **příčná** a kurz. Varianta C
nechá koridoru ~15× méně příčné informace a ~90× méně o kurzu než dnes, a pořád drží pózu na
2 cm / 0,4°. ⚠️ **Simulace má bílý šum**, takže říká jen, že mechanismus (kvadratické skládání σ,
škrcení posílání) funguje a kolik autority zbývá — **neříká, jak se to chová na korelované chybě
hrany**, což je přesně důvod, proč se odtlumuje. NIS v simulaci ~0 (σ je proti bílému šumu
simulace obrovská) — na reálném záznamu bylo s dnešní σ NIS p50 0,54, s nafouknutou bude ~0,2,
tedy konzervativní. **Na zařízení s těmito hodnotami nejelo** (`CorridorDeweightTests` 7/7).

## Přesnost pózy s korekcemi z koridoru — A/B v simulaci a nad skutečnými jízdami (27. 9. 2026)

Otázka: **je póza s korekcemi z koridoru přesnější než bez nich?** Dvě jízdy po téže trati
(`corridorsend=true` / `false`) A/B nedají, protože světlo, póza a provoz se liší víc než
měřený rozdíl (autor). Proto dvě náhrady, každá odpovídá na jinou půlku otázky.

### 1. Simulace proti pravdě (`ARBot.Analyze truth`)

`ARBot.Headless` s virtuálním HW a provozním profilem (`config=config/pi-provoz.cfg`, přebité jen
`virtualhw=true no_uart=true backproject=hist`), Track na `OSM/Hviezdoslavova.osm`, jedno kolo
(~285 m), **prokluz kol 1,8 %** (`wheelslip=0.982,0.982`, velikost nálezu obvodu kola) a **bias
kompasu 3°** (`imubias=3,0`). Obě varianty dvakrát. Chyba je pravda − odhad, rozložená podle
skutečného směru jízdy, bez prvních 20 s. Níž jsou hodnoty **za jízdy**.

| varianta | příčná p50 / p90 / max [m] | podélná p50 / p90 [m] | kurz p50 / p90 [°] | příčná > 1 m |
|---|---|---|---|---|
| `corridorsend=true` (2 běhy) | **0,025–0,033** / 0,31–0,33 / 0,58–0,96 | 1,15–1,23 / 1,90–2,00 | **0,19–0,26** / 0,94–0,97 | **0 %** |
| `corridorsend=false` (2 běhy) | 2,07 / 2,68–2,81 / 3,56–3,71 | 2,26–2,27 / 3,18–3,21 | 1,38–1,40 / 2,10–2,16 | 87 % |

- **Příčnou polohu a kurz koridor drží na centimetry a desetiny stupně.** Bez něj póza při
  `gpsposstd=30` ujede příčně na 2–4 m, protože GPS ji skoro netáhne.
- **Podélná chyba zůstává 1–2 m i s korekcemi.** Koridor podélně neměří. Podélnou chybu stáhne
  jen nepřímo, v zatáčce, kde se promění v příčnou.
- Ve variantě `false` nešlo do fúze nic (0 odeslaných měření, 0 `MeasurementDiagMsg`).
- ⚠️ **Co simulace idealizuje:** mapa je přesně svět (chyba geometrie OSM jde 1:1 do pózy
  a tady je nulová); okraj je čistý přechod asfalt/tráva; šum je bílý (NIS p50 0,01, σ je proti
  němu velmi konzervativní); úspěšnost koridoru ~80 % proti ~52 % na D435 18. 9.; prokluz a bias
  jsou konstantní. Dokazuje to **mechanismus s provozními hodnotami**, ne velikost chyby na
  skutečném okraji a skutečné mapě.
- Vedlejší: v jednom běhu robot stál 128 s v `EscapingBlocked`. Příčina se nezkoumala.

### 2. Přehrání fúze nad skutečnými jízdami (`ARBot.Analyze fusionreplay`)

Fúze se znovu přehraje nad zaznamenanými senzory (IMU, GPS, motory) s konfigurací z logu
záznamu, jednou s korekcemi a jednou bez nich. Měření koridoru se **přepočítává proti
přehrávané póze v čase snímku**: přiřazení k hraně, šířkové brány, škrcení, limit kroku
a `Send`. Proložení hran se bere ze `RoadCorridorMsg`. Logika je kopie `CorridorLocalizer`
v Analyze, produkční kód se neměnil.

**Měřidlo sedí:** varianta s korekcemi reprodukuje zaznamenaný `RobotStateMsg` s odchylkou polohy
p50 0,000 m (max 0,02–0,27 m) a do fúze jde stejný počet měření se stejnými hodnotami
(2 518 / 1 404 / 5 642).

Pravda k jízdě není, takže se měří nezávislými náhražkami. Tabulka uvádí medián / p90 v metrech.

| jízda | varianta | od osy sítě | nad ½ šířky | příčně od GPS | podélně od GPS | opakovaný průjezd |
|---|---|---|---|---|---|---|
| 25. 9. Modřany (Track) | s | 0,05 / 11,4 | 20 % | **1,00** / 12,2 | 6,8 / 12,1 | — |
| | bez | 2,68 / 10,1 | 68 % | 1,50 / 10,7 | **6,2** / 11,8 | — |
| Kolo 3b (Robotour) | s | 0,43 / 4,6 | 23 % | **1,73** / 5,6 | **3,6** / 8,0 | 2,67 / 7,9 |
| | bez | 3,34 / 6,1 | 74 % | 3,12 / 6,6 | 4,5 / 9,4 | **0,91** / 7,6 |
| 18. 9. Hviezdoslavova (Track, 2 kola) | s | 0,16 / 0,5 | 3 % | **0,46** / 1,3 | 1,71 / 3,3 | **0,11** / 0,9 |
| | bez | 0,92 / 2,3 | 26 % | 0,83 / 2,0 | **1,00** / 1,9 | 0,51 / 1,9 |

- **Příčně od GPS jsou korekce lepší ve všech třech jízdách.** Rozdíl je ale řádu chyby GPS
  (~1 m), takže je to souhlasná tendence, ne důkaz.
- ⚠️ **Podélně od GPS jsou korekce ve dvou jízdách ze tří mírně horší** (Modřany 6,8 proti 6,2 m,
  Hviezdoslavova 1,7 proti 1,0 m). Koridor podélně neměří, takže ji nemá čím opravit. Proč ji
  zhoršuje, **dohledané není** (kandidáti: korekce kurzu, přitahování k ose v zatáčce).
- **„Od osy sítě“ je pro variantu s korekcemi z části kruhové:** koridor pózu k ose přímo táhne.
  Je to nutná podmínka, ne důkaz.
- **Opakovaný průjezd nerozhoduje:** na Hviezdoslavově vychází lépe varianta s korekcemi, v Kole 3b
  varianta bez nich. Póza posunutá v obou průjezdech stejně vyjde konzistentní i jako špatná.
- V Modřanech všechno přebíjí chyba obvodu kola (podélně až 12 m, opraveno 26. 9.).
- Vedlejší nález: nad Modřany s dnešním kódem (bez limitu `MaxEdgeDistanceM` 8 m) skončí
  6 468 dřív přijatých cyklů jako `AmbiguousEdge` (Ok 65 → 19 %). Chce to `assocreplay` nad tou
  jízdou, i s dnešním `assocfloorhdg=5`.

### Přehrání jízd 29. 9. 2026 (Modřany, obvod kola opraven)

`20260929-150844.rec` (Track) a `-151634.rec` (FreeRun). Obvod kola sedí (kola / tětiva GPS 0,999)
a GPS byla dobrá (14 družic, HDOP 1,8, od osy sítě p50 1,4 / 1,0 m). Robot ale jel ještě
s nejednoznačností přiřazení (`lok-assoc-sousedni-usek`) a koridor skoro nic neposlal, proto se
přehrává s `--set=assocfloorlong=3` (opraveno týž den). S konfigurací z jízdy měřidlo sedí na
záznam p50 0,000 m a posílá táž měření (78 / 148). Medián / p90 v metrech, za jízdy:

| jízda | varianta | od osy sítě | příčně od GPS | \|podélně od GPS\| | σ podél z P |
|---|---|---|---|---|---|
| Track | jak jel robot | 3,14 / 8,24 | 4,76 / 9,44 | 1,38 / 1,84 | 0,97 |
| | s korekcemi (`assocfloorlong=3`) | **0,25 / 0,74** | **1,49 / 1,97** | 0,89 / 4,16 | 0,91 |
| | bez korekcí | 1,75 / 5,49 | 2,73 / 6,68 | 1,11 / 2,07 | 1,12 |
| FreeRun | jak jel robot | 5,62 / 9,54 | 6,28 / 11,70 | 1,71 / 5,29 | 1,07 |
| | s korekcemi (`assocfloorlong=3`) | **0,59 / 2,37** | **0,62 / 2,07** | 2,27 / 4,23 | 1,05 |
| | bez korekcí | 4,85 / 8,66 | 5,08 / 10,39 | 1,64 / 4,70 | 1,22 |

- **Příčně korekce jasně pomáhají**, hlavně v chvostu (p90 příčně od GPS 2,0 proti 6,7 a 10,4 m).
  „Od osy sítě“ je pro variantu s korekcemi z části kruhové, „příčně od GPS“ ne.
- **Podélná chyba je po opravě obvodu kola 1–2 m** (25. 9. 6–7 m) a rozdíl s / bez je řádu chyby GPS
  bez systematického směru (Track medián lepší, p90 horší; FreeRun obráceně). Na rovné cyklostezce
  koridor podélnou σ skoro nesrazí (0,91–1,05 proti 1,12–1,22 m), mechanismus ze Hviezdoslavovy se
  tu neprojeví. Rozhodnutí o `gpsposstd` / `corridorstd` to nevynucuje.
- **Výpadek koridoru změřený na skutečné jízdě:** Track poslal korekce jen v první minutě a |póza −
  GPS| pak rostl 1,8 → 9,7 m za 6 minut (varianta úplně bez koridoru 1,1 → 6,9 m). S `gpsposstd=30`
  **póza na GPS nespadne** — ujíždí příčně ~0,06 m/s (kurz ~2° vedle) a GPS ji nevrátí.
- ⚠️ Přehrání prvního řádu: na zařízení s `assocfloorlong=3` neběželo.

### Proč korekce nad skutečnými jízdami zhoršují podélnou chybu (28. 9. 2026)

Rozbor je v `fusionreplay`, blok 4. Podélná odchylka se počítá **se znaménkem ve směru kurzu
z GPS**, ne v kurzu pózy té které varianty (tabulka A/B výš rozkládá podle kurzu pózy, který se
mezi variantami liší). K tomu podélná σ z kovariance filtru a dvě mezivarianty: *jen příčné
korekce* a *jen korekce kurzu*.

| jízda | varianta | podélně se znam. p50 [m] | \|podélně\| p50 / p90 [m] | σ podél z P p50 [m] |
|---|---|---|---|---|
| 18. 9. Hviezdoslavova | s korekcemi | +0,68 | 1,78 / 3,27 | **0,39** |
| | jen příčné | +9,46 | 9,75 / 11,13 | 0,49 |
| | jen kurz | +0,80 | 1,03 / 1,92 | 2,23 |
| | bez | +0,81 | 0,99 / 1,92 | **2,23** |
| Kolo 3b | s korekcemi | **+3,59** | 3,59 / 7,96 | 0,32 |
| | bez | +4,36 | 4,55 / 9,43 | 0,59 |
| 25. 9. Modřany | s korekcemi | +6,81 | 6,81 / 12,06 | 0,99 |
| | bez | +5,94 | 5,94 / 11,70 | 1,11 |

**Mechanismus:**
1. **Zdrojem podélné chyby je obvod kola** (+1,8 %, opraveno 26. 9.). Póza je ve všech jízdách
   i variantách **před** GPS a jediné, co ji podélně vrací, je GPS.
2. **Koridor podélně neměří, ale v zatáčkách dá filtru podélnou JISTOTU.** Příčná měření ve
   směrech různých normál se na zakřivené trati skládají i do podélné osy. Na Hviezdoslavově
   srazí σ podél **z 2,23 na 0,39 m**.
3. **S `gpsposstd=30` pak GPS podélně skoro netáhne.** Zisk na fix je úměrný σ²_podél / σ²_GPS:
   0,39² proti 2,23² znamená ~30× slabší tah. Chyba z obvodu kola zůstane stát a proti GPS vyjde
   hůř (1,78 proti 0,99 m). Bez koridoru ji GPS s časovou konstantou desítek sekund stahuje.
4. **Kde má i varianta bez koridoru malou σ, obrací se to:** Kolo 3b (inicializace v depu se
   σ 0,3 m, σ podél 0,59 m) — GPS netáhne ani jednu, a podélná informace ze zatáček koridor
   **zlepší** (+3,6 proti +4,4 m). V simulaci, kde je mapa přesně svět, je ta informace správná,
   a podélně korekce pomáhají (1,2 proti 2,3 m proti pravdě).
5. **Rovná cyklostezka (Modřany)** σ podél nemění (0,99 proti 1,11 m) a rozdíl 0,9 m na 6 m chyby
   z obvodu kola mechanismus nemá.

⚠️ **Podélná jistota z koridoru je optimistická:** předpokládá **přesnou geometrii OSM** a
**nezávislá měření** (2 Hz, dekorelační čas koridoru změřený není). Chyba mapy podél cesty tak
jde do pózy s jistotou, kterou jí GPS nevyvrátí.

Varianta **jen příčné** na Hviezdoslavově uletí podélně o +9,5 m: příčné korekce bez korekce
kurzu v zatáčkách podélnou chybu přímo pumpují. Provozní profil posílá obě, takže je to jen
poučení, proč musí jít spolu.

Časový posun τ (hledání latence GPS) je ve všech jízdách na mezi rozsahu 2 s, takže o latenci
nic neříká. Přebíjí ho chyba obvodu kola.

**Co s tím (neděláno):**
- Po opravě obvodu kola (26. 9.) přeměřit. Zmizí-li zdroj podélné chyby, mechanismus zůstane,
  ale nebude co držet.
- `gpsposstd=30` dělá GPS podélně skoro bezmocnou vždy, když má filtr malou σ. Poctivější
  σ GPS by jí vrátila podélnou autoritu.
- Zahrnout nejistotu geometrie mapy do σ příčného měření z koridoru (`corridorstd=`), aby
  podélná jistota ze zatáček nebyla přehnaná.

✅ **Přeměřeno 29. 9. a 1. 10. a vysvětleno 11. 10. 2026** — viz další sekce: po opravě obvodu kola
zbyl předstih z razítek odometrie a s jejich opravou mizí.

### Předstih pózy před GPS: způsobila ho razítka odometrie (protifakt 11. 10. 2026)

S korekcemi z koridoru byla póza soustavně **před** GPS: 1. 10. ve FreeRunu p50 +6,2 m a rostla
~1 m/min, v Tracku na jižní větvi do +10,9 m a po obrátce −9,5 m (posun podél cesty mění znaménko se
směrem jízdy). Otázka z `lok-koridor-hranova-lokalizace` byla, jestli rozhodnout o poctivější σ GPS
(`gpsposstd`) nebo o nejistotě mapy v `corridorstd`. Podezřelá byla razítka odometrie
(`lok-fuze-poza-pred-koly`, dráha z kol nadsazená o ~1,2–1,7 %), opravená v kódu 1. 10. (čas
z motorové jednotky), ale bez jízdy. `ARBot.Analyze predstih` opravu **napodobí** nad starým
záznamem (postup v [ekf-fusion.md](ekf-fusion.md), „Rychlost z kol nadsazuje dráhu") a přehraje fúzi
s koridorem i bez, s původní i opravenou odometrií. Měřidlo sedí na záznam (p50 0,000 m).

Podélná chyba proti GPS se znaménkem ve směru kurzu z GPS (+ = póza před GPS), za jízdy, p50
(|podélně| p90):

| jízda | s koridorem (jak jel) | s koridorem, odometrie opravená | bez koridoru | bez, opravená | tětiva pózy / kola |
|---|---|---|---|---|---|
| 1. 10. FreeRun | **+6,22** (10,10) | **+0,11** (1,01) | +2,61 (4,81) | −0,55 (1,24) | 1,017 → 1,000 |
| 1. 10. Track | +1,83 (9,04) | −0,72 (2,12) | +1,84 (7,51) | −0,36 (4,90) | 1,017 → 1,000 |
| 29. 9. FreeRun | +1,55 (5,29) | +0,05 (3,47) | +1,43 (4,70) | +0,07 (2,49) | 1,012 → 1,002 |
| 29. 9. Track | +0,18 (1,84) | **−2,61** (4,36) | +0,80 (2,07) | −0,92 (2,00) | 1,014 → 1,007 |

- **Po opravě obvodu kola (26. 9.) předstih s opravenou odometrií mizí.** 1. 10. Track po minutách
  místo +10,9 / −9,5 m do ±2,7 m, většinou ±1 m; FreeRun přestal růst.
- **Starší jízdy předstih jen zmenší** (25. 9. +10,2 → +5,0 a +6,8 → +3,7 m, Kolo 3b +3,6 → +2,7 m,
  Kolo 4 +1,1 → +0,3 m): kola tam hlásí o **1,8–3,7 % víc** než tětiva GPS (neopravený obvod kola),
  po opravě 0,997–0,999.
- **Track 29. 9. je výjimka jiného druhu:** s opravou je póza **2,6 m za** GPS (s dnešním nastavením
  koridoru — `assocfloorlong=3`, `corridorposlimit`, `corridorseekback=1` — 2,9 m). Nevzniká nadsazenou
  dráhou, ale **počátečním posunem v první minutě** (s koridorem −5 až −6 m proti −1,8 m bez něj),
  který pak GPS se σ 30 m stahuje jen ~0,5–1 m/min. Nadsazená dráha z kol ho v původní jízdě
  náhodou kompenzovala.
- **Zpoždění GPS** (dřív odhadované na 2–3 m předstihu) se **nepotvrdilo**. Razítko fixu je čas
  příjmu, takže u přesné pózy by podélná odchylka v sekundách jízdy (`podélně / v`) byla právě
  latence GPS: s opravenou odometrií vychází +0,08 / −0,44 / +0,03 s (1. 10. FreeRun, Track, 29. 9.
  FreeRun), bez koridoru −0,42 / −0,22 / +0,05 s — latence je nejvýš desetiny sekundy a od zbytkových
  chyb se oddělit nedá. (Sloupec „nejlepší posun τ" k tomu sloužit nemůže: minimalizuje celkovou
  odchylku včetně příčné a do 11. 10. byl useknutý na 2 s.)

**Závěr (opraven po nezávislé kontrole 11. 10. 2026):** velký předstih (+6 až +11 m) způsobovala
razítka odometrie (před 26. 9. i obvod kola) a s jejich opravou mizí. **Mechanismus ale trvá:** koridor
srazí podélnou σ na 0,2–0,3 m a GPS se σ 30 m pak pózu podélně skoro netáhne, takže se dál hromadí, co
zbude — zbytkové měřítko kol (kola / tětiva GPS 0,997, tedy drift **−0,2 až −0,3 m/min**, na 830m
rovince ~2–2,5 m **za** GPS), prokluz a počáteční posun (Track 29. 9.). Rozhodnutí o `gpsposstd` /
`corridorstd` tedy **nezmizelo, jen se zmenšilo**. Podklad k němu — protifakt s opravenou odometrií
a s koridorem (podélně se znaménkem p50 / |podélně| p90 [m], sklon po úsecích se stálým směrem
[m/min], σ podél z P p50 [m]):

| jízda | `gpsposstd=30` (dnes) | `gpsposstd=10` | `gpsposstd=3` |
|---|---|---|---|
| 1. 10. FreeRun | +0,11 / 1,01, −0,18, σ 0,22 | +0,03 / 0,99, −0,18, σ 0,20 | −0,19 / 0,76, −0,10, σ 0,14 |
| 1. 10. Track | −0,72 / 2,12, −0,33, σ 0,28 | −0,47 / 1,87, −0,31, σ 0,24 | −0,38 / 1,29, −0,21, σ 0,14 |
| 29. 9. FreeRun | +0,05 / 3,47, —, σ 1,07 | +0,08 / 1,21, —, σ 0,40 | +0,02 / 1,06, —, σ 0,15 |
| 29. 9. Track¹ | −2,87 / 5,02, +0,15, σ 0,94 | −1,13 / 2,39, −0,01, σ 0,37 | −0,61 / 1,84, −0,01, σ 0,15 |

¹ s dnešním nastavením koridoru (`assocfloorlong=3`, `corridorposlimit`, `corridorseekback=1`).

Silnější GPS zmenší hlavně **počáteční posun** (Track 29. 9. −2,9 → −1,1 → −0,6 m) a p90; drift
z měřítka kol (−0,2 až −0,3 m/min) stáhne až `gpsposstd=3` zhruba na polovinu. ⚠️ **Cenu silnější GPS
tohle neměří** — přehrávají se jen úseky jízdy. `gpsposstd=30` vzniklo kvůli časově korelované chybě
GPS (dekorelační čas desítky sekund — při stání 2. 9. po kalibraci ≥ ~30–46 s —, stojícímu robotu
ujížděla poloha 5,5 m/min, [ekf-fusion.md](ekf-fusion.md)),
a ta by se se silnější GPS vrátila do stání i do příčné polohy. Rozhodne autor. ⚠️ **Celé je to
protifakt, ne jízda** — potvrdit na první jízdě s binárkou ≥ 9afb50c (skript 2.1 je v jednotce od 6. 10.).

### Co z toho plyne

Obě měření říkají totéž, každé jinou silou. **Koridor opravuje příčnou polohu a kurz.** V simulaci
je to změřené proti pravdě (2 m → 3 cm), nad skutečnými jízdami je to souhlasná tendence proti
GPS. **Podélnou polohu neopravuje** a nad skutečnými jízdami ji ve dvou ze tří mírně zhoršuje.
Přesnost pózy na reálném okraji a reálné mapě v centimetrech **změřit nejde**, dokud k jízdě
nebude pravda (např. RTK).

## Jak velké `corridorstd=` — proměřeno nad Robotourem (20. 9. 2026)

Autor po soutěži: skoky pózy se měly krotit přes `corridorstd=`, ale 0,1 m je málo, „viděl bych to
kolem 5". Místo hádání to měří `ARBot.Analyze corridorstd` nad `records/Robotour2026/Kolo3b.rec`
(702 měření koridoru do fúze) a `Kolo4.rec` (283). Záznam nese u každého měření inovaci
(`RoadCorridorMsg.LateralDisagreement`, kamera − mapa příčně), σ proložení, id hrany a pózu,
v `RobotStateMsg` kovarianci — z toho jde udělat **jednorozměrný protifaktický replay** příčné osy
pro kandidáty σ (model v hlavičce `CorridorStdReport.cs`; GPS se zanedbává, protože při
`gpsposstd=30` má σ 49–52 m).

**Co se změřilo o inovacích:** p50 jen **0,06 m** (kamera a mapa souhlasí na centimetry), p90
0,65 m, ale **36 inovací nad 2 m, max 6,1 m** (Kolo3b); přicházejí v **sériích na téže hraně**
(14:31:22–14:31:52 way 50914020: −6,0 → −4,1 m, každé měření o kus menší, jak filtr pózu stahuje),
při **změně hrany jen 6 ze 78** velkých inovací — většina tedy není přepnutí přiřazení, ale
**nahromaděný drift pózy**, který koridor stahuje po dávkách. Součet |kroků| koridoru za záznam
je **28 m** (Kolo3b) a **20 m** (Kolo4): s GPS odtlumenou na 30×HDOP je koridor **jediná**
absolutní příčná reference a dělá reálnou práci.

**Fúze dělá kroky menší než skalární vzorec `K = P/(P+R)`:** skutečný krok / (K·inovace) =
**0,19** (Kolo3b) a **0,46** (Kolo4) — fixed-lag smoother a další měření v okně krok tlumí; replay
je tím faktorem kalibrovaný.

**Protifaktický replay (kalibrovaný), Kolo3b:**

| `corridorstd` | kroků > 0,3 m | > 0,5 m | krok max | σ pózy p50 | odchylka od zaznamené trajektorie p50 / p90 / max | info koridor : GPS |
|---|---|---|---|---|---|---|
| 0,1 (v záznamu) | 21 | 8 | 0,97 m | 0,05 m | 0,07 / 1,2 / 4,5 m | 9 300 : 1 |
| 0,3 | 6 | 1 | 0,68 m | 0,08 m | 0,46 / 2,0 / 8,0 m | 1 470 : 1 |
| **0,5** | **1** | **0** | **0,44 m** | 0,10 m | 0,76 / 2,4 / 9,9 m | 550 : 1 |
| **1,0** | **0** | **0** | **0,18 m** | 0,17 m | 1,3 / 2,6 / 12,3 m | 140 : 1 |
| 2,0 | 0 | 0 | 0,07 m | 0,25 m | 1,7 / 2,5 / 14,1 m | 35 : 1 |
| 5,0 | 0 | 0 | 0,02 m | 0,41 m | 1,5 / 3,5 / 14,8 m | 6 : 1 |

Kolo4 totéž: 0,5 → 12 / 5 kroků, 1,0 → 3 / 2, 2,0 → 0 / 0; odchylka p50 0,3 / 0,9 / 1,5 m.

**Závěr:** skoky nad 0,3 m (práh, při kterém `PoseJumpDetector` maže grid) zmizí už při
**0,5–1,0 m**; **5 m nepřidá nic** (max krok 0,02 proti 0,07 m u 2,0), jen srazí informaci koridoru
na 6× GPS a σ pózy na 0,4 m. ⚠️ **Cena každé větší σ je drift:** velká inovace se pak nestahuje ve
třech krocích, ale v desítkách, takže póza sedí p50 0,8–1,3 m a p90 2,4–2,6 m jinde než dnes,
a v epizodách s inovací 5–6 m až 10–12 m — a **jestli byly ty epizody pravdivé (póza opravdu vedle)
nebo falešné (proložení / hrana), 1-D model neřekne**. Robot s pózou 5 m vedle dostane mrkev mimo
cestu, což je totéž `GoalBlocked`, jen bez skoku. **Správná léčba skoků není σ, ale rychlostní
limit aplikované korekce** (podmínka 2 z [decisions.md](decisions.md): rozložit velkou inovaci na
víc taktů) — pak jde mít rychlé stažení driftu bez mazání gridu. Do té doby je z dat obhajitelné
`corridorstd=0,5` až `1,0`; **hodnota se v profilu nezměnila**, rozhodnutí je autorovo.

## Limit kroku korekce z koridoru (`corridorslew=`, 21. 9. 2026)

**Odkud:** rozbor 20. 9. skončil závěrem „správná léčba skoků není σ, ale rychlostní limit
aplikované korekce", a návrh `PoseSlew` na výstupu fúze autor týž den zamítl (dvě pózy
v systému). Autor 21. 9.: *„jednoduché řešení by mohlo být omezit generovaný zásah koridorového
korelátoru — korekce posílaná do EKF nemůže být větší než nějaký limit"*. To je princip, který se
tu implementuje, se dvěma úpravami proti doslovnému znění:

1. **Omezuje se krok filtru, ne inovace.** Kdyby korelátor poslal oříznutou inovaci se stejnou σ,
   filtr by srazil `P` jako po plně přijatém měření, byl by přesvědčený o poloze, která je pořád
   metry vedle, a zbytek driftu by stahoval pomaleji, než bylo záměrem (malé `K`, Soft brána navrch).
   Do záznamu by navíc šlo měření, o kterém víme, že je nepravdivé. Místo toho se `R` nafoukne
   **právě tak, aby krok vyšel na limit**:

   ```
   krok podél osy měření  s = P_h/(P_h + R) · ν,   P_h = H·P·Hᵀ
   chci |s| ≤ L           →  R' = max(R, P_h · (|ν|/L − 1))
   ```

   Filtr zůstane konzistentní (`P` se zmenší jen úměrně tomu, co skutečně přijal), nespotřebovaná
   část inovace „čeká" na další měření a je to deterministická funkce `(x, P, m)`, tedy bezpečné
   pro replay. Měření se **nezahazuje** — tvrdý gate dělal výsledek horší než nekorigovat
   (25. 8. 2026), a tohle je přesně opak: velká korekce se uplatní celá, jen po dávkách.

2. **Mechanismus je v EKF, politika v koridoru.** `IMeasurement.MaxStep` (jednotky měření: m,
   rad) a pár řádků v `Ekf.UpdateStep` hned za Soft gatem — oba nafukují `R`, skládají se
   **maximem**, takže platí přísnější. Jen pro **skalární** měření (koridor posílá dvě: příčnou
   polohu a kurz); u vektorového (GPS 2-D) se limit ignoruje. Koridor ho nastaví
   z `corridorslew=` [m/s] a `corridorheadingslew=` [°/s] jako `slew × Δt`, kde Δt je odstup od
   předchozího odeslání, **ořezaný na 0,02–1 s** (`SlewDtFloorSec` / `SlewDtCapSec`):
   - **strop 1 s**: bez něj by po dlouhé mezeře (stání, výpadek kamery) první měření smělo skočit
     libovolně, což je přesně skok, který se krotí; první odeslání a skok času vzad (seek) berou
     strop;
   - **podlaha 20 ms**: dvě měření v témž okamžiku (obě kamery) by dala limit 0, a nulový limit
     filtr bere jako **vypnutý** — podlaha z něj udělá malý, ne žádný.

   Je to tedy **rychlostní limit** v pravém slova smyslu: `corridorslew=0,3` znamená, že koridor
   smí pózu příčně posouvat nejvýš 0,3 m/s bez ohledu na `corridorhz=`. Drift 6 m z Kola 3b by
   tak zmizel za ~20 s místo tří skoků.

**Kurz má vlastní limit.** Grid je kotvený ve světě, takže otočení pózy o dθ posune jeho obsah
o `R·dθ`. ⚠️ ~~Čtyři skoky −59° o 5,8 m z Kola 3b (14:25:05–07) byly právě tohle.~~ **Ne, nebyly**
(opraveno týž den večer): „−59°" ve výpisu `ARBot.Analyze nav` je **směr posunu** (azimut ENU
vektoru skoku), ne změna kurzu. Inovace kurzu z koridoru byla v tu chvíli −6,2° a krok kurzu
−2,7°; posun 5,8 m byl **příčný**, tedy práce limitu polohy, ne kurzu (blok 4b níž).

**Limit je horní mez, ne cíl.** Smoother dnes dělá kroky 0,19–0,46× toho, co říká skalární vzorec
(kalibrace v `corridorstd`), takže skutečný posun pózy bude pod limitem.

**Co se nemění:** σ (`corridorstd`), kadence (`corridorhz`) ani Soft gate. Přiřazení hrany
(`assoc*`) dál rozhoduje, *ke které* hraně se táhne; limit rozhoduje jen *jak rychle*. Vedlejší
zisk: falešná inovace (špatná hrana) táhne pomalu a přiřazení má čas hranu přehodnotit.

**Do záznamu** jde od téhož dne `MeasurementDiagMsg` **verze 3**: `RInflation` (kolikrát fúze
nafoukla `R` proti tomu, co měření hlásilo; 1 = beze změny) a `StepLimited` (krok narazil na
limit). Bez nich se ze záznamu nepozná, jak často limit zasáhl — `DiagR` je jen to, co měření
přineslo. V telemetrii sloupce „mereni nafouknuti R" a „mereni limit kroku"; `ARBot.Analyze
corrections` má nový blok „LIMIT KROKU A NAFOUKNUTI R" (kolik měření limit omezil, nafouknutí
p50/p90/max podle zdroje).

**Ověřeno simulací** (45 s FreeRun na `SyntetickyRovny.osm`, `corridorslew=0,3
corridorheadingslew=3 measdiag=Corridor`, prokluz 2 %): 1 310 měření koridoru v záznamu s verzí 3,
limit zasáhl 2× (0,2 %; v simulaci je drift malý, inovace p50 pod 1 cm), blok 4 nad tím záznamem
stropuje krok přesně na limit (`slew=0,1` → krok max 0,10 m, 156 omezených). Řetěz parametr →
koridor → EKF → záznam → měřidlo tedy drží; **co udělá s driftem 4–6 m, řekne až Kolo 3b**.

**Volba hodnoty je z dat, ne z úvahy:** `ARBot.Analyze corridorstd <rec> --slew=0,0.1,0.2,0.3,0.5,1`
(blok 4, `--std=` přebije σ ze záznamu) dělá týž kalibrovaný 1-D replay jako pro σ, jen s limitem
kroku: tiskne, kolik měření limit omezil, kroky p50/p90/max, počty nad 0,3 a 0,5 m, odchylku
protifaktické trajektorie od zaznamenané a **kolik sekund by póza byla dál než 1 m** od dnešní
(cena za pomalejší stažení driftu). **Blok 4b** (`--hslew=0,1,2,3,5,10,20` [°/s]) dělá totéž pro
kurz: inovace `−HeadingDisagreementRad`, `P = Covariance[ITh, ITh]`, R = σ směru² +
`corridorheadingstd`², práh 5° (`PoseJumpDetector.ToleranceRad`). Testy: `StepLimitTests`
(9: krok = limit, konzistence `P`, dotažení po dávkách, složení se Soft gatem, kurz, 2-D ignoruje,
0 = vypnuto), `CorridorDeweightTests` (5: Δt strop/podlaha, skok času vzad, kurz, 0 = staré chování),
`MeasurementDiagTests` (v3 obousměrně, v2 se čte).

### Změřeno nad Kolem 3b a 4 a hodnota zvolena (21. 9. 2026 večer)

`ARBot.Analyze corridorstd records/Robotour2026/Kolo3b.rec --slew=0,0.05,0.1,0.2,0.3,0.5,1,2
--hslew=0,0.5,1,2,3,5,10,20` a totéž pro `Kolo4.rec` (σ ze záznamu: `corridorstd=0,1`,
`corridorheadingstd=2,5`, `corridorhz=2`; 702 resp. 283 měření příčně i v kurzu).

**Příčná poloha (blok 4)** — kroky kalibrované `K_eff` (0,19 v Kole 3b, 0,46 v Kole 4), odchylka
`|δ|` protifaktické trajektorie od zaznamenané:

| `corridorslew` [m/s] | omezeno měření (3b / 4) | krok max [m] (3b / 4) | kroků > 0,3 m (3b / 4) | `\|δ\|` p50 / p90 / max [m], Kolo 3b | totéž, Kolo 4 | nad 1 m [s] (3b / 4) |
|---|---|---|---|---|---|---|
| 0 (Robotour) | 0 / 0 | 0,97 / 2,87 | **21 / 16** | 0,07 / 1,20 / 4,5 | 0,04 / 0,14 / 1,8 | 78 / 5 |
| 0,1 | 619 / 266 | 0,02 / 0,05 | 0 / 0 | 1,49 / 2,61 / 15,0 | 1,62 / 3,64 / 4,3 | 769 / 385 |
| 0,2 | 479 / 226 | 0,04 / 0,09 | 0 / 0 | 0,69 / 2,65 / 13,8 | 1,28 / 3,61 / 4,4 | 568 / 305 |
| 0,3 | 386 / 183 | 0,06 / 0,14 | 0 / 0 | 0,37 / 2,73 / 13,2 | 0,77 / 3,52 / 4,7 | 369 / 284 |
| **0,5** | 283 / 147 | 0,09 / 0,23 | **0 / 0** | **0,21** / 2,76 / 12,4 | **0,19** / 3,56 / 5,8 | 306 / 322 |
| 1,0 | 163 / 70 | 0,19 / **0,46** | 0 / **23** | 0,14 / 2,17 / 10,8 | 0,07 / 1,53 / 5,1 | 250 / 250 |
| 2,0 | 106 / 29 | 0,37 / 0,92 | 16 / 22 | 0,10 / 1,64 / 8,3 | 0,05 / 0,40 / 3,6 | 238 / 208 |

Čtení: každý limit do 1,0 m/s odstraní **všechny** kroky nad 0,3 m v Kole 3b, ale v Kole 4
(`K_eff` 0,46) nechá 1,0 m/s 23 kroků do 0,46 m — **0,5 m/s je největší hodnota, která projde
v obou**. Menší hodnoty už nic nepřidají (kroků nad 0,3 m je nula od 0,5 dolů) a **stojí drift**:
p50 odchylky roste 0,21 → 0,37 → 0,69 → 1,49 m (Kolo 3b) resp. 0,19 → 0,77 → 1,28 → 1,62 m
(Kolo 4). Sloupec „nad 1 m" je pro rozhodnutí slabý — má podlahu z nesouladu modelu (78 s
i bez limitu) a mezi 0,3 a 0,5 se hýbe oběma směry (369 → 306, 284 → 322 s).

**Kurz (blok 4b)** — inovace kurzu z koridoru p50 1,2 / 1,5°, p90 4,0 / 4,5°, max 10,4 / 22,0°;
`K_rec` p50 **0,07 / 0,08** (σ kurzu pózy 0,7° proti R z 0,5° + 2,5°), takže **bez limitu je krok
kurzu max 2,0 / 0,6°** — nikdy nad tolerancí detektoru 5°. Kalibrace modelu **nesedí**
(skutečný krok / `K·ν` = −0,02 v Kole 3b, 0,24 v Kole 4): kurz pózy 50 ms po měření hýbe něco
jiného (kompas 1 Hz, gyro, křížová kovariance z příčné korekce), ne koridor. S `3 °/s`: omezeno
104 / 48 měření (skoro vše jsou druhá měření z páru kamer s Δt na podlaze 0,02 s → L 0,06°),
krok max 2,03 / 0,58°, odchylka kurzu p50 / p90 / max **0,09 / 0,68 / 2,0°** proti 0,07 / 0,64 /
2,0° bez limitu, čas nad 5° **0 s** ve všech variantách. ⚠️ Model kurzu nemá kompas ani gyro,
takže `δ` je horní odhad — a i ten je nula.

**Zvoleno (v `config/pi-provoz.cfg`): `corridorslew=0.5`, `corridorheadingslew=3`.**
- 0,5 m/s: viz tabulka; surový krok filtru je nejvýš 0,5 m na měření (strop Δt 1 s), tedy na
  toleranci `PoseJumpDetector` (0,5 m, ostré `>`), a skutečný posun pózy pod ní.
- 3 °/s je **pojistka, ne oprava** — data limit kurzu nepotřebují (krok max 2°), ale po dlouhé
  mezeře bez koridoru `P` kurzu naroste (q p50 0,07–0,08 °²/s → za 60 s σ 2,2°, K 0,4) a jedno
  měření s inovací 22° by udělalo 9°; 3 °/s ho drží pod 5° a v replayi nestojí nic.

⚠️ **Dvě věci, které replay neumí, a proto se musí ověřit na zařízení**
(`lok-koridor-skoky-pozy`, krok „ověřit na zařízení"):
1. **`K_eff` je z okna 50 ms a podceňuje krok.** Skok 14:25:05 z Kola 3b má inovaci 6,13 m,
   `K·ν` = 5,83 m, a `nav` blok 1 ukazuje **čtyři** skoky 2,47 + 1,64 + 1,06 + 0,64 = **5,81 m
   během 1,6 s** — fúze tedy krok neztlumila na 0,19×, ale **rozložila** ho (fixed-lag okno)
   a měřidlo vidí jen jeho první část. Sloupce „krok" v tabulce jsou tím podhodnocené a sloupce
   ceny (`|δ|`, „nad 1 m") nadhodnocené; **pořadí variant to nemění** (limit stropuje surový krok,
   který se rozkládá stejně). Přeměřit `K_eff` přes delší okno je otevřený krok měřidla.
2. **Kolik z driftu bylo pravdivého**, 1-D model neřekne (6 z 78 velkých inovací při změně
   hrany) — s limitem falešná hrana táhne pomalu, což je zisk, ale pravdivý drift 6 m se stahuje
   ~12–20 s místo tří skoků, a po tu dobu je mrkev vedle.

**Poznámka k `PoseJumpDetector`:** autor 21. 9. z náhledu webu a z měření ví, že při těch
skocích **grid nesmazal** (robot se skokem ocitl mimo sjízdnou oblast, stará mapa zůstala).
V kódu je díra, která to vysvětluje: `Check` při `dt ≤ 0` (snímky dvou kamer s přehozenými
razítky) pózu **jen zapamatuje a skok nekontroluje**, takže skok, který přijde na takový snímek,
se spolkne a další snímek už se porovnává s pózou po skoku. Vedeno jako `lok-skok-pozy-nedetekce`;
**neopravuje se tu** — s limitem kroku detektor chránit nemusí (pomalu dotahovaná póza se z gridu
vypere sama, jako dnes centimetrové korekce), a oprava by musela nejdřív změřit, kolik snímků
chodí s `dt ≤ 0`, aby nevyrobila bezdůvodná mazání.

✅ **Změřeno a opraveno 1. 10. 2026** (`ARBot.Analyze fusionreplay`, blok 7: póza
`GetStateAt(čas snímku)` v místě snímku ve streamu, obě verze detektoru vedle sebe):

| | Kolo 3b | Kolo 4 |
|---|---|---|
| snímků / s časem pozadu | 27 778 / **22,4 %** | 19 018 / **23,0 %** |
| \|dt\| těch pozadu p50 / p90 | 14,8 / 26,0 ms | 11,9 / 28,0 ms |
| mazání gridu postaru / ponovu | 19 / 21 | 9 / 10 |
| skoků pózy (blok 5) se smazaným gridem do 0,5 s, postaru / ponovu | 14 / 14 ze 14 | 8 / 9 z 10 |

Snímky s časem pozadu jsou prakticky jen z **pravé** kamery (6 220 z 6 222), tedy pravá chodí
do streamu soustavně o kus za levou. Všechna mazání navíc jsou na **skutečných** skocích
(0,55–0,98 m), zbytečné žádné. **Grid se tedy při skocích většinou mazal** — a sedí to
i nezávisle: propady počtu známých buněk ve snapshotech `OccupancyGridMsg` ze skutečné jízdy
(`localplan`, Kolo 3b 9 propadů) leží časově na mazáních, která replay připisuje **starému**
detektoru. Díra pozorování z 19. 9. vysvětluje jen zčásti. Oprava: při `dt ≤ 0` se kontroluje
stejně jako dopředu, jen s `|dt|` (`PoseJumpDetector.CheckBackwardTime`, výchozí true).
Aproximace měřidla: runtime se ptá až po frontě stupně, tedy o kus později. ⚠️ Na zařízení
neběželo.


### Limit na zařízení a dva úniky (29. 9. 2026)

Všech 12 jízd od 23. 9. jelo s `corridorslew=0.5` a limit zasahoval (`StepLimited` 0,5–18 %
měření koridoru). Skoků pózy ubylo (0–11 na jízdu, většinou 0,6–1 m; Kolo 3b bez limitu 14 až
2,5 m), ale nezmizely. `ARBot.Analyze fusionreplay` blok 5 (skoky ve variantě s koridorem a bez něj)
ukázal, že **všechny** zbylé udělal koridor, a blok 6 (posun aktuální pózy jedním odesláním,
rozložený kolmo a podél hrany) našel dva úniky:

1. **Kolmé skoky ~0,7 m — dvě odeslání v jednom 100ms intervalu pózy.** Čas fixu koridoru jde ve
   22–26 % zpráv o 10–20 ms zpět (max 0,17 s), protože se párují snímky dvou kamer.
   `VydatMerenie` (škrcení `corridorhz`) i `LimitDt` braly **každý** skok zpět jako seek: škrcení se
   vynulovalo a Δt dostal strop 1 s (limit 0,5 m místo 0,25 m). Týkalo se to ~čtvrtiny odeslání
   (25. 9.: 927 z 2 924).
2. **Podélné skoky 1–4 m — vazba v kovarianci.** Limit hlídal krok jen podél osy měření. Stav se
   ale mění o `K·ν` ve všech složkách, takže příčné měření posune polohu i podél cesty a měření
   kurzu polohu vůbec. Track 27. 9. 17:26:01 (po inicializaci z GPS na 4 družicích): jedno měření
   posunulo pózu o **3,98 m podél hrany** a o 0,18 m kolmo.

**Léčba (autor, 29. 9. 2026):**

- **Seek je jen velký skok zpět** (`corridorseekback=`, výchozí 1 s; `SeekBackSec`). Menší skok
  je Δt ≈ 0: škrcení ho nepustí a limit dostane podlahu. Paměť posledního času drží **nejnovější**
  čas, aby ji fix o pár ms pozadu nevrátil. `0` = každý skok zpět je seek (chování do 29. 9.).
- **Limit posunu polohy** (`IMeasurement.MaxPositionStep`, `corridorposlimit=`, výchozí true):
  `Ekf.UpdateStep` omezí i normu posunu `(x, y)` — posun je `|g|·|ν|/(P_h + R)`, `g` jsou řádky
  polohy z `P·Hᵀ`, a nad limitem se R nafoukne na `|g|·|ν|/L − P_h`. Tatáž cesta jako `MaxStep`
  (P zůstane konzistentní), skládá se maximem. Koridor ho posílá u **příčného i kurzového**
  měření s hodnotou `corridorslew × Δt`. Indexy polohy dává `Ekf.PositionIndices` (`EKFModel`:
  `IX`, `IY`).

**Přehrání se zapnutou léčbou** (`fusionreplay --set=corridorseekback=1;corridorposlimit=true`,
7 jízd 25.–29. 9.): skoků způsobených koridorem **0** ve všech (dřív 2–11 na jízdu), jediný zbylý
je inicializace z GPS 27. 9. (157 m, i bez koridoru). Přesnost pózy stejná nebo lepší (27. 9.
Track: od osy p90 1,04 → 0,78 m, podélně od GPS p50 7,26 → 2,12 m; ostatní v šumu). Odeslaných
měření je o 25–35 % méně — přesně ta, která dřív obcházela škrcení. Přehrání s konfigurací z logu
zůstává věrné záznamu: klíče v logu starších jízd nejsou a přehrání je bere jako `0` / `false`.
Spolu s `assocfloorlong=3` nad jízdami 29. 9.: skoků 0, Track od osy 0,26 / 0,71 m, příčně od GPS
1,47 / 1,95 m, podélně 0,68 / 2,92 m (jen s `assocfloorlong` 0,89 / 4,16 m); FreeRun beze změny
v šumu. ⚠️ **Na zařízení neběželo.**

## Měření z JEDNÉ hrany (`corridorsingle=`, 24. 9. 2026)

**Proč.** Na široké cyklostezce v Modřanech (`records/test/20260923-*.rec`, `OSM/modrany2.osm`)
nedal oboustranný koridor ze čtyř záznamů **ani jedno** přijaté měření: proložil se v 0,1–0,2 %
cyklů, protože vzdálenější hranici kamera vidí řídce (21–25 inlierů proti prahu 25, v Tracku
vpravo 10). Track se tak neměl podle čeho korigovat a FreeRun jel po ujíždějícím kurzu VN100
(`lok-freerun-kurz-staci-na-zapad`). Registr: `lok-koridor-siroka-cyklostezka`.

**Co jedna hrana nese.** Přímku v rámci robotu: směr `d` a znaménkový odstup `c` podél její levé
normály (`RoadCorridor.SingleSide`, `EdgeOffset`, `EdgeSigma`).
- **Kurz** se počítá stejně jako z oboustranného koridoru (`θ = θ_hrany_mapy − d`, smysl podle
  kurzu robotu) a **na šířce nezávisí** — předpoklad je jen, že hrana je rovnoběžná s osou cesty.
- **Příčná poloha** šířku potřebuje: levá `lateral = W/2 − c`, pravá `lateral = −c − W/2`. Chyba
  šířky jde do polohy **polovinou**. Šířka je **naučená** z oboustranných měření
  (`RoadWidthEstimator.TryGetWidth`, nejistota = MAD s podlahou 0,1 m), jinak **mapová**
  s nejistotou `corridorsinglewidthstd=` (výchozí 1 m), takže σ příčné polohy je aspoň 0,5 m
  (rozhodnutí autora 24. 9. 2026). ⚠️ Chyba mapové šířky je **bias, ne šum** — σ mu jen ubere
  autoritu, poloha se ustálí posunutá o polovinu chyby šířky (v Modřanech mapa 3 m bez tagu).
- **Šířka z jedné hrany nevzniká** a odhad šířky se z ní **neučí**; šířková brána neplatí.

**Kdy vznikne** (`CorridorFinder.TrySingleEdge`): jen když spolehlivě (`SingleEdgeMinInliers`,
25) projde **právě jedna** strana a druhá chybí nebo je pod `MinInliers`. Dvě silné strany, které
na sebe nesedí (`NotParallel`, `WidthOutOfRange`), nedají nic — jedna z nich je špatně a nevíme
která. `RoadCorridor.Reason` zůstává důvod oboustranného selhání, takže **FreeRun**
(`CorridorSource.Result.Ok`) jednu hranu nevidí vůbec. Jedna hrana vzniká i z **osamoceného
snímku** (druhá kamera mimo párovací okno — zamrznutí barvy), kde dřív byl jen `NoPair`.

**Pojistky:** hrana musí ležet na své straně robotu (tolerance `MaxOutsideCorridorM`), přiřazení
k hraně sítě (`EdgeAssociator`) počítá příčnou polohu **pro každého kandidáta s jeho šířkou**
a σ zahrnuje nejistotu šířky, a robot musí ležet na cestě
(`|lateral| ≤ W/2 + MaxOutsideCorridorM + σ_W`, jinak `OutsideCorridor`).

ARBot2 (`PathEdgeFinder` + `State.cs`) jednu hranu používal taky: příčnou polohu ale posílal
**jen s naučenou šířkou** (≥ 3 vzorky, rozptyl < 0,1) a se slabším ziskem (0,04 proti 0,1)
a korekci kurzu z hran měl vypnutou (`angleDiff = 0 * angleDiff`).

**Změřeno nad záznamy z 23. 9.** (`ARBot.Analyze singleedge --map=OSM/modrany2.osm`, přehrání
snímků dnešním `CorridorFinder`em bez kompenzace pohybu, kurz z hrany proti GPS kurzu):

| záznam | oboustranný | jedna hrana (L / P) | hrana − GPS kurz p50 | robustní sd | odhad fúze − GPS p50 |
|---|---|---|---|---|---|
| Track 143515 | 0,1 % | 29,8 / 18,9 % | −1,3° | 3,3° | −2,1° |
| Track 144635 | 0,2 % | 34,8 / 44,9 % | +0,1° | 2,4° | −0,9° |
| FreeRun 144934 | 0,2 % | 54,6 / 24,5 % | +0,2° | 3,3° | **+13,2°** (až 31° a dál) |
| FreeRun 145648 | 0,2 % | 50,5 / 22,0 % | +1,2° | 4,9° | **+28,9°** |

Ve FreeRun drží kurz z hrany po koších 0–5° od GPS kurzu, zatímco odhad fúze ujíždí na 31°
(144934, 240 s) — jedna hrana by drift chytila. Robustní sd zahrnuje i šum GPS kurzu (1–3°).
⚠️ Chyba azimutu OSM hrany jde do kurzu 1:1. ⚠️ **Na zařízení neběželo**; příčná poloha z mapové
šířky ověřená není (pravda o šířce cyklostezky chybí). `RoadCorridorMsg` je **verze 7**
(`SingleSide`, `EdgeOffset`, `EdgeSigma`, `SingleLateral`, `SingleSigmaLateral`, `SingleWidthStd`);
`ARBot.Analyze corridor` počítá jednu hranu zvlášť, aby statistikám šířky nevnutila nuly.

### Nižší práh inlierů pro OBOUSTRANNÝ koridor — změřeno (24. 9. 2026)

`ARBot.Analyze singleedge --sweep=25,20,15,12,10,8,6` přehraje tytéž dvojice snímků s různým
`MinInliers` (jedna hrana vypnutá) a u přijatých koridorů měří **kvalitu**: šířku (na téže cestě
má být stejná, robustní sd = měřítko nesmyslu), nerovnoběžnost a kurz koridoru proti GPS kurzu.
Jeden běh na práh (RANSAC je nedeterministický), bez kompenzace pohybu.

| záznam | Ok při 25 | 15 | 12 | 10 | šířka p50 (≤ 15) | rsd šířky | kurz − GPS rsd |
|---|---|---|---|---|---|---|---|
| Track 143515 | 0,2 % | 1,6 % | 2,1 % | 3,1 % | 5,0–5,1 m | 1,0–1,4 m | 2,4–3,3° |
| Track 144635 | 0,2 % | 10,7 % | 19,4 % | 30,0 % | 5,04–5,09 m | 0,22–0,29 m | 1,4–3,0° |
| FreeRun 144934 | 0,2 % | 9,4 % | 17,0 % | 19,6 % | 4,85–4,87 m | 0,17–0,21 m | 2,1–2,6° |
| FreeRun 145648 | 0,3 % | 6,4 % | 11,3 % | 15,2 % | 5,21–5,29 m | 0,35–0,38 m | (odhad ujel, málo párů) |
| Hviezdoslavova 18. 9. | 24,3 % | 28,6 % | 29,9 % | 30,8 % | 3,24–3,25 m | 0,27 m | 2,7° |

- **Při prahu 25 a 20 je v Modřanech to málo, co projde, NESMYSL**: šířka p50 1,2–1,9 m (proti
  ~5 m). Snížením prahu se nesmysl nerozmnoží, ale **rozředí** — od 15 dolů je šířka soustředěná
  kolem 4,9–5,3 m.
- **Cyklostezka je široká ~5 m** (4,85–5,3 m), mapa `modrany2.osm` bez tagu `width` tedy
  počítá o 2 m méně. S nižším prahem by se šířka naučila a jedna hrana by pak brala tu naučenou.
- **Na Hviezdoslavově nižší práh nic nezhorší** (šířka i kurz beze změny, Ok +5,6 p. b. při 12).
- Pod 10 roste `NotParallel` (tu práci převezme brána nerovnoběžnosti) a u 144635 začne růst
  i rozptyl šířky a kurzu (8: 0,37 m / 3,2°).
- Track 143515 má i při nízkém prahu ~10 % úzkých „koridorů" (p10 0,6–1,1 m) — neobjasněno;
  šířkový odhad (medián + MAD) a šířková brána by je měly odfiltrovat.

Závěr: **práh 12–15 je bezpečný** a v Modřanech dá 6–19 % oboustranných koridorů místo 0,2 %.
Zatím nezměněno (`corridormininliers=`, výchozí 25) — čeká na rozhodnutí autora. *(Od 30. 9. 2026
brána v % řádků, `corridorinliers=10`, tedy 13 bodů na síti — viz výš u parametru.)*
