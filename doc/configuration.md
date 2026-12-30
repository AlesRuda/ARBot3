# Konfigurace aplikace — parametry, profily, panel

> **Stav 2026-09-01:** **hotové a otestované** (`ARBot.Common/Configuration`, panel *Tools →
> Konfigurace*). Jádro má **77 testů**. Registr obsahuje **85 parametrů** (k 1. 9.; **111 k 8. 10. 2026** po `UartBms` a `batwarnsoc` — ve skutečnosti už tehdy 113, číslo zaostalo; **114 k 10. 10. 2026** po `colorshadow`; **133 k 26. 12. 2026** po `avoidside` a `avoiddist`; 115 k 11. 10. 2026 po `odoratestd`; **117 k 24. 11. 2026** po `ekfgyrobias` a `ekfstill`; **118** týž den po `ekfcompassbias`; **119** týž den po `swapproj`; **127 k 25. 11. 2026** po `ekftilt`, `imuheadingsrc`, `imufieldoffset`, `imufieldbref`, `vpewatch`, `vnvelaid`, `vnregs` a `vnout`, fáze 5; **128 k 26. 11. 2026** po `gpsposstdmoving`; **129 k 29. 11. 2026** po `ekfcompassalarmdrop`; **131 k 22. 12. 2026** po `bms` a `bmsble`, BMS přes Bluetooth; **134 k 26. 12. 2026** po `blinkers`; **135 k 30. 12. 2026** po `camerausb`)
> a strážný test hlídá, že se neroze­jde se zdrojovým kódem.
>
> **Ověřeno za běhu:** aplikace nastartuje s profilem (`config=`), bezobslužný self-test s ním
> proběhl celý; vadný profil aplikaci **zastaví před startem GUI** a vypíše **všechny** vady naráz
> i s tím, co se u každé čekalo:
> `'start=asd': cekam 'lat,lon[,kurzDeg]' ve stupnich, nebo 'gps'; 'mission=robotur': cekam jednu
> z hodnot: none | freerun | robotour; 'wheelslip=0,1': prvni cislo musi byt vetsi nez 0`.
>
> **Panel autor proklikal a potvrdil** (31. 8. 2026): tabulka, rozbalovací seznamy u výčtů,
> editace hodnot, *Načíst profil…* i *Uložit* (vzniklý profil má komentáře s popisy, nadpisy
> kategorií a jen hodnoty odlišné od výchozích), a hlášení chyb ve vstupních polích — červený
> rámeček a bublina při najetí myší i při zaostření.
>
> ***Uložit a restartovat* je funkční** (ověřil autor 1. 9. 2026) — tím je panel proklikaný celý.
>
> **Všechno výše je ověřené na Windows.** **Neověřeno:** nic z toho neběželo **na zařízení**
> (Armbian/OrangePI).
>
> ⚠️ **Oprava 15. 9. 2026:** dřív tu stálo, že „systemd jednotka aplikace neexistuje", takže
> větev „pod systemd jen skonči" nemá jak nastat. **To už neplatí od 5. 9. 2026** — jednotka
> `arbot` existuje (`deploy/arbot.service`, `Restart=always`, viz [headless.md](headless.md)
> a [deploy/README.md](../deploy/README.md)) a ta větev je tedy **živá cesta**, ne obrana do
> budoucna. Chování restartu na Pi tím pádem stojí za ověření tím spíš. *(Našel to audit;
> tvrzení tady si odporovalo i s `CLAUDE.md`, kde byla jednotka popsaná o pár řádků níž.)*
>
> Postup implementace: [plan-configuration.md](plan-configuration.md).

**Výchozí stav (do 31. 8. 2026):** aplikace se konfigurovala **výhradně z příkazové řádky** přes
`Program.GetParam*` ([Program.cs](../Src/ARBot/Program.cs)) a klíč nikde neexistoval jako věc — byl
to string literál na místě čtení (`Program.GetParamBool("mapcorr", false)`), a těch míst je ~50,
hlavně v [ARBotRuntime.cs](../Src/ARBot.Runtime/Robot/ARBotRuntime.cs),
[ARBotHW.cs](../Src/ARBot.Runtime/Robot/ARBotHW.cs) a [SelfTest.cs](../Src/ARBot/Diagnostics/SelfTest.cs).

Z toho plynuly dvě bolesti, které tenhle návrh řeší:

1. **Dlouhá příkazová řádka.** Běh se deseti přepínači se na zařízení zadává přes SSH a nikde
   nezůstane. Řešením jsou **pojmenované profily** v souboru.
2. **Neobjevitelnost.** Jaké parametry vůbec existují a co znamenají, se dá zjistit jen grepem
   ve zdrojácích. Řešením je **registr parametrů** a panel, který ho vypíše.

Obojí stojí na téže věci — na registru. Bez něj nejde ani vypsat, co lze nastavit, ani ohlásit
překlep v klíči.

## Rozsah

**Uvnitř:** parametry, které se dnes čtou z příkazové řádky přes `Program.GetParam*`.

**Mimo rozsah** (každé z toho je samostatná úloha a ani jedno neplyne ze zadání):

| Co | Proč ne |
|---|---|
| `Profile` a kalibrace robota | Jiná třída nastavení (mění se zřídka, patří k železu). Navíc má **odvozená statická pole** (`WheelPerimeter` z `WheelRadius`, `LeftCameraTransform` z `CameraYaw`) — načtení hodnot po statické inicializaci by je nechalo staré. Past, kterou tenhle návrh nemusí otevírat. **Dvě výjimky:** `maxspeed=` (1. 9. 2026) nastavuje `Profile.MaxAllowedSpeed` a `safedist=` (3. 9. 2026) `Profile.SafeDist` — jde to bezpečně, protože z těch polí **nic nederivuje** (viz [Strop rychlosti](#strop-rychlosti-maxspeed) a [Bezpečný odstup](#bezpečný-odstup-safedist)). Zbytek `Profile` mimo registr zůstává. |
| Živé přepínání za běhu | Vyloučené zadáním. Editor ukládá hodnoty **pro příští start**. |
| Skládání profilů (`include=`) | YAGNI — přepis z příkazové řádky zatím stačí. |
| Strukturovaný snímek konfigurace do záznamu | `GetParam` už dnes dělá `Debug.WriteLine("klíč=hodnota")`, což jde do záznamu jako [`Info`](../Src/ARBot.Common/Logs/Info.cs). Je to jen text a jen pro klíče, které se skutečně přečetly, ale stopa tam je — zisk ze strukturované zprávy je proto menší, než se na první pohled zdá. |
| Per-komponentní configy (`FusionConfig`, `MapCorrelatorConfig`, `CorridorConfig`, `VirtualHWOptions`) | Zůstávají, jak jsou. Runtime je plní z parametrů; ten kód se nemění. |

## Klíčové rozhodnutí: typované odkazy místo `Program.GetParam*` (4. 9. 2026)

Parametry se čtou **typovanými odkazy z registru**: každý parametr je veřejné statické pole
`ParamRegistry` (`ParamRegistry.NoUart.Value`, `ParamRegistry.RoadWidth.Value`,
`ParamRegistry.Mission.Is("freerun")`, `ParamRegistry.Map.Value` → cesta proti kořeni repa). Třídy
odkazů jsou v [`Param.cs`](../Src/ARBot.Common/Configuration/Param.cs): `BoolParam`, `DoubleParam`,
`StringParam` (i výčty a složené hodnoty), `PathParam`; každý má `Def`, `Raw`, `Origin` a `IsSet`.

Co to dává proti řetězcovému `Program.GetParam("no_uart", false)`, které do 4. 9. 2026 existovalo:

- **Špatný klíč neprojde překladačem.** Strážný test, který regexem skenoval literály ve zdrojácích
  a porovnával je s registrem, přestal být potřeba.
- **Dohledatelnost.** Kde se parametr čte, řekne *Find references*, ne grep na řetězec.
- **Default je definovaný přesně jednou**, v `ParamDef`. Žádný fallback u volání, žádný dvojí zápis
  ani běhová kontrola jeho shody (`CheckDefault`), která ho hlídala.

**Jméno pole = klíč v PascalCase** (`no_uart` → `NoUart`, `st_images_active` → `StImagesActive`);
shodu hlídá reflexní test. Rozhodnutí autora: konvence C# má přednost před doslovným klíčem.

**Konvence:** parametry se čtou jen v místech skládání (`Program`, `ARBotRuntime`, `ARBotHW`,
view modely). Doménové třídy dál dostávají hodnoty přes konfigurační objekty — odkazy jsou v `Common`,
aby je viděl registr a testy, ne aby si je doména četla sama.

*Historie:* první krok (31. 8. 2026) signaturu `GetParam*` schválně zachoval, aby se ~50 míst čtení
neměnilo a migrace na registr byla levná. Druhý krok ta místa přepsal (63 volání v 8 souborech,
mechanicky), takže dnes už `Program.GetParam*` neexistuje a hlídá to test.

## Rozvržení souborů

| Soubor | Odpovědnost |
|---|---|
| `ARBot.Common/Configuration/ParamDef.cs` | popis jednoho parametru: jméno, typ, default, popis, kategorie, výčet, rozbor |
| `ARBot.Common/Configuration/ParamParsers.cs` | rozbor složených hodnot — **týž kód používá registr i runtime** |
| `ARBot.Common/Configuration/ParamRegistry.cs` | statický seznam **všech** parametrů — jediné místo, kde parametr vzniká |
| `ARBot.Common/Configuration/ParamStore.cs` | účinné hodnoty **a jejich původ**; sestaví se jednou při startu |
| `ARBot.Common/Configuration/ParamFile.cs` | čtení a zápis souboru `klíč=hodnota` |
| `ARBot.Common/Configuration/RepoPaths.cs` | hledání kořene repa (přesun z `Program`, viz níž) |
| `ARBot/ViewModels/ConfigurationDocument.cs` | ViewModel panelu (+ `ParamRow` a jeho dva typy — viz níž) |
| `ARBot/Views/ConfigurationDocumentView.axaml` (+ `.cs`) | View panelu |
| `ARBot.Common.Tests/Configuration/*` | testy parseru, precedence, registru |

Registr žije v `ARBot.Common`, ne v `ARBot` — směr závislostí (`Common ← HAL ← app`) to dovoluje
a testovací projekt `ARBot.Common.Tests` na `ARBot` referenci **nemá**, takže jinak by registr
nešlo testovat.

### Přesun hledání kořene repa do `Common`

`Program.RepoRootOrBase()` (hledá složku s `.git` směrem nahoru od build outputu, fallback na
`AppContext.BaseDirectory`) se přesune do `ARBot.Common/Configuration/RepoPaths.cs` a `Program` na
něj bude delegovat. Není to kosmetika — potřebují ho dvě nové věci v `Common`:

- `ParamStore` musí umět rozřešit `config=` a všechny parametry typu *cesta* (dnes to dělá
  `GetParamPath` v `Program`);
- strážný test skenuje zdrojáky pod `Src/ARBot`, takže musí najít kořen repa, a na `Program` nevidí.

## Model parametru

```csharp
public sealed class ParamDef
{
    public string Name;            // "mapcorr" - porovnává se case-insensitive, jako dnes
    public ParamType Type;         // Bool | Double | String | Path
    public string Default;         // v textové podobě, jak by stálo v souboru
    // (DefaultFromCode zrušeno 4. 9. 2026 - default z kódu se do Default ČTE, viz níž)
    public string Description;     // věta pro panel i pro komentář v souboru
    public string Category;        // "Fúze", "Mise", "Virtuální HW", "Self-test", ...
    public string[] AllowedValues; // úplný výčet (mission: none|freerun|robotour) — viz níž
    public Func<string, ParamParseResult> Parse;   // rozbor složené hodnoty i s důvodem odmítnutí
}
```

Default je v registru uložený **textově** — je to táž hodnota, jaká by stála v souboru, takže
zápis profilu i výpis v panelu používají jednu cestu a nemůžou se rozejít o formátování čísla.

### Default je vždy v registru — i ten „z kódu"

Default se zapisuje **jen v `ParamDef`**. Kde má pravdu kód, registr si ji při statické inicializaci
**přečte**, ne opíše (`ParamRegistry.Fmt`): `maxspeed` a `safedist` z `Profile`, porty UART
z `Profile.PortAHRS`/`PortMotor`/`PortGPS` (konstanty podle platformy `#if IsX64`/`IsARM64`, do 4. 9.
2026 schované v `ARBotHW.Init`), `freerunlook` z `FreeRunConfig`, `depotfix` a `depothdop` z `RobotourConfig`,
`depthnoise`/`grassrough`/`grassheight` ze `SyntheticSceneOptions`, `mapcorrref` z `MapCorrelatorConfig`.
Panel tak ukazuje skutečnou hodnotu pro danou platformu (na OrangePI `maxspeed` 0,8, ne 1,2 z popisu),
profil ji zapíše jen při změně, a změna v kódu se do registru dostane sama — přesně to, co se 3. 9. 2026
u `freerunlook` dělalo ručně na dvou místech.

*Historie:* do 4. 9. 2026 byl default na dvou místech (registr + fallback u `GetParam`) s běhovou
kontrolou shody, a pět parametrů mělo `DefaultFromCode` s textovým popisem místo hodnoty. Popis
„Profile.MaxAllowedSpeed (1,2 m/s)" byl na OrangePI nepravdivý. Obojí je pryč.

## Precedence

```
default z registru  →  soubor (config=…)  →  příkazová řádka  →  zvoleno za běhu
```

Příkazová řádka přebíjí soubor **záměrně**: jinak by přestalo platit existující skriptované A/B
měření a vzniklá past („proč mi `mapcorr=true` nic nedělá") by byla tichá.

`ParamStore` si u každého klíče pamatuje **původ** (default / soubor / příkazová řádka / zvoleno za
běhu). Panel ho zobrazí — „proč to má tuhle hodnotu" je stejně častá otázka jako „co to vůbec je".

### `ParamOrigin.Runtime` — hodnota zvolená za běhu (5. 9. 2026)

`ParamStore.SetRuntimeOverride(klíč, hodnota)` přepíše parametr **za běhu** a označí ho původem
`Runtime`. Dnes to má jediného uživatele: **výběr mise z webového náhledu** headless aplikace
([headless.md](headless.md#výběr-mise-dvoufázový-běh)) — robot bez displeje musí umět dostat úkol
od člověka, který u něj stojí.

**Bílá listina klíčů je záměrná** (dnes jen `mission`): konfigurace se skládá jednou při startu
a mutovatelné globální nastavení je přesně to, čemu se registr vyhýbá. Hodnota se před zápisem
ověřuje registrem a kanonizuje, takže neplatná mise skončí chybou, ne tichým přepisem.

**Proč vůbec přes store, a ne parametrem do `ARBotRuntime.Start`:** misi čte `Start` z registru
a účinná konfigurace teče do záznamu. Kdyby se hodnota předala bokem, `.rec` by tvrdil
`mission=none`, i když se jelo. ⚠️ Přesně tahle past sklapla při první zkoušce: `DescribeAll` měla
ve `switch`i `_ => "default"`, takže nový původ propadl a výpis hlásil `mission=freerun  (default)`.
Opraveno i v panelu *Konfigurace*.

## Chování při chybě

Tohle je změna proti dnešku a je vědomá: konfigurace bude **upovídanější**.

| Situace | Dnes | Nově |
|---|---|---|
| Neznámý klíč v **souboru** | — | **Chyba při startu**, hláška a konec |
| Neznámý klíč na **příkazové řádce** | tiše ignorován | **Podobá-li se známému** (`cfg=`): chyba při startu s návrhem. Jinak hlasité varování, běh pokračuje |
| Neplatná hodnota (`mapcorr=ano`) | tiše default | **Chyba při startu** |
| Chybějící soubor z `config=` | — | **Chyba při startu** |

⚠️ **Podobný klíč na příkazové řádce je od 12. 9. 2026 chyba, ne varování.** Cizí argumenty
(cesta k exe, přepínače Avalonie) se ignorovat musí, ale `cfg=track_hv.cfg` místo `config=` není
cizí argument — je to překlep, a tiše ignorovaný překlep znamená, že aplikace běží s něčím jiným,
než člověk napsal. V tom konkrétním případě se nenačetl profil → nebyla `map=` → nezaložil se
virtuální HW → stránka náhledu hlásila, že **motory nemají nouzové zastavení**; příčina pět kroků
daleko a jediná stopa byl **jeden řádek varování** uprostřed výpisu celé konfigurace.

Podobnost měří `ParamStore.NejblizsiKlic` dvěma způsoby: **překlep** (Levenshtein ≤ 2, tedy
`mapcor` → `mapcorr`) a **zkratka** (klíč je podposloupností známého jména, tedy `cfg` → `config`).
Samotná vzdálenost nestačí — `cfg` je od `config` vzdálené **tři** úpravy. `config` je v seznamu
kandidátů zvlášť: v registru není (řeší ho `ParamStore.Build` dřív než cokoliv jiného), ale je to
nejčastější klíč vůbec.

Vady profilu se hlásí **všechny naráz**, ne první nalezená — jinak by se profil opravoval po jedné
a mezi každou opravou startovalo. Pravidla platnosti drží `ParamRegistry.Validate()` jako **jediné
místo**: používá je start i načtení profilu v panelu, takže panel nemůže načíst profil, který by
aplikace při startu odmítla.

### Výčty a složené hodnoty

Typ (`Bool`/`Double`) odchytí jen část chyb — `start=asd` je pro `String` naprosto platná hodnota,
kterou runtime teprve zahodí. `ParamDef` proto umí dvě další věci:

- **`AllowedValues`** — úplný výčet (`mission`: none | freerun | robotour, `mapcorrgate`,
  `camerapose`). Vedle validace nese **informaci pro UI**: panel z něj dělá **rozbalovací seznam**
  místo textového pole. ⚠️ Výčet musí odpovídat tomu, co kód skutečně zná (u `mission` je to
  `switch` v `ARBotRuntime`) — automaticky to nikdo nehlídá.
- **`Parse`** — lambda pro složené hodnoty, která vrací i **důvod** odmítnutí, takže hláška řekne,
  co se čekalo, ne jen že je hodnota špatně.

**Ta lambda musí volat týž kód, jaký použije runtime při skutečném čtení** — jinak by jen přesunula
dvojí definici formátu jinam a panel by přijímal hodnoty, které runtime zahodí. Proto vzniklo
[`ParamParsers`](../Src/ARBot.Common/Configuration/ParamParsers.cs) v `Common` a
`ARBotRuntime.TryParsePair` i rozbor `start=` na něj **delegují**.

Ukázka toho, co to chytí (všechno naráz, jednou hláškou):

```
'start=asd': cekam 'lat,lon[,kurzDeg]' ve stupnich, nebo 'gps';
'mission=robotur': cekam jednu z hodnot: none | freerun | robotour;
'wheelslip=0,1': prvni cislo musi byt vetsi nez 0 (vlevo,vpravo).
```

> **Změna chování, se kterou se počítá:** hodnotu, kterou runtime dosud jen zahodil s hláškou
> (`wheelslip=0,1`), teď **zastaví start**. Je to záměr — tiše ignorovaná hodnota je tatáž past
> jako překlep v klíči. Runtime si své kontroly ponechal jako druhou obranu; po validaci ve
> `ParamStore` už selhat nemůžou.
>
> **Prázdná hodnota výčet ani rozbor nespouští** — `qrcamera=` znamená „všechny kamery" a je
> legitimní.

> ⚠️ **V buňce sloupce *Hodnota* musí být právě JEDEN prvek**, vybraný podle typu řádku
> (`ChoiceParamRow` → `ComboBox`, `TextParamRow` → `TextBox`, přes `UserControl.DataTemplates`).
> **Nevracet zpět na jednu šablonu se dvěma prvky přepínanými `IsVisible`** — přesně tak to bylo
> napsané poprvé a byla to vada, která **ztrácela data**: když `DataGrid` při virtualizaci
> recykloval kontejner z řádku *s* výčtem na řádek *bez* něj, dostal skrytý `ComboBox` prázdný
> `ItemsSource`, svou hodnotu v něm nenašel, nastavil `SelectedItem = null` — a obousměrný binding
> to zapsal **zpátky do `Value`**. Uložený profil pak tu hodnotu už neobsahoval.
>
> **Reprodukce:** *nemaximalizované* okno + scroll na dotčený řádek. V maximalizovaném okně se
> recyklace nekoná a vada se neprojeví — to bylo i vodítko, které ji odhalilo. Nalezeno
> 31. 8. 2026.
>
> Sloupec má `CellTemplate` i `CellEditingTemplate` (obě `ContentControl`): prvek uvnitř je sám
> interaktivní, takže editační režim `DataGrid`u nemá co přidat, ale když do něj přepne, musí mít
> co vykreslit.

**Kanonizace (`ParamDef.Canonical`) je podmínkou toho seznamu.** Validace výčtu je
case-insensitive, takže `mission=NONE` z profilu projde — ale rozbalovací seznam porovnává hodnoty
**přesně**, takže by nevybral žádnou, ukázal prázdno a při uložení by se hodnota **ztratila**.
Panel proto hodnotu při plnění tabulky převede na tvar zapsaný ve výčtu. Ověřeno i za běhu:
profil s `mission=FREERUN` a `camerapose=TRUTH` projde celým self-testem.

**Směr, který tím vznikl — a 4. 9. 2026 se dokončil:** `Program.GetParam*` bylo opuštěno úplně,
čte se typovanými odkazy `ParamRegistry.X.Value` (viz „Klíčové rozhodnutí" výš); parsování, validace
i prezentace jsou na jednom místě pro celou aplikaci.

Rozdíl mezi souborem a příkazovou řádkou u neznámého klíče není nedůslednost: mezi `args` jsou
i cizí argumenty (cesta k exe, argumenty Avalonie), takže tvrdá chyba by aplikaci znemožnila
spustit. V souboru žádné cizí klíče být nemají.

To, že `GetParamBool` dnes při neparsovatelné hodnotě tiše vrátí default, je stejná past jako
překlep v klíči — obojí registr odstraňuje.

## Formát souboru

Řádek na klíč, `klíč=hodnota`, `#` uvozuje komentář, prázdné řádky se ignorují. Tedy **přesně to,
co by se jinak napsalo na příkazovou řádku**, jen po řádcích. Jedna sémantika, žádné mapování,
edituje se v `nano` přes SSH a diff v gitu je čitelný.

**Kategorie musí být v `All` souvislá** — nadpis se píše pokaždé, když se při průchodu registrem
kategorie změní, takže rozdělený blok se v profilu objeví jako **dva stejné nadpisy** a v panelu
jako dvě skupiny téhož jména. Hlídá to `ParamRegistryTests.KazdaKategorieJeSouvisla` (nalezeno
12. 9. 2026: `magmodel` měl kategorii *Hardware*, ale deklaraci uprostřed bloku *Fúze*).

Kategorie *Řízení a plánování* (`K_RIZENI`) vznikla **12. 9. 2026** pro `envelope`, `smooth`
a `safedist` (25. 9. 2026 přibyly `motionprofile` a `motionlatency`, 4. 10. 2026 `localframe`, 5. 10. 2026 `smoothcorners`, 10. 10. 2026 `colorshadow`, 26. 12. 2026 `avoidside` a `avoiddist`). Do té doby byly pod *Hardware*, kam nepatří: neříkají, **čím je robot osazený**, ale
**jak se rozhoduje, kudy a jak rychle jet**. `maxspeed` zůstal v *Hardware* — je to mez stroje,
která jde i do driveru motorů, ne volba plánovače.

Zápis z panelu bere pořadí a kategorie z registru a **ke každému klíči píše popis jako komentář**.
Profil je tím sám o sobě dokumentací parametrů — půlka objevitelnosti funguje i bez panelu:

```
# --- Fúze ---
# Zapina korelaci occupancy gridu s mapou (doc/map-correlation-localization.md).
mapcorr=true
# Posilat korekce do fuze, nebo jen merit.
mapcorrsend=true

# --- Mise ---
# Vyber mise: none | freerun | robotour.
mission=robotour
```

## Umístění profilů

Profily jsou v `config/` v kořeni repa a volají se `config=config/robotour.cfg`. Cesta se rozřeší
stejným pravidlem, jaké dnes používá `GetParamPath`: relativně proti kořeni repa, s fallbackem na
`AppContext.BaseDirectory` pro nasazení bez repa. Profily jdou do gitu, což sedí na pravidlo
„vše v repozitáři" z [CLAUDE.md](../CLAUDE.md).

⚠️ **Ten fallback sám ale nestačil a do 1. 9. 2026 profily na zařízení nefungovaly.** Na Pi se
nasazuje **jen build output**, kde není `.git` ani `config/` ani `OSM/` — `RootOrBase()` tedy
spadne na adresář aplikace a `config=config/pi-freerun.cfg` tam ukazuje na neexistující soubor,
což je **chyba při startu**. Ověřeno na zařízení: `~/arbot` žádné `config/` nemělo.

Léčba: `ARBot.csproj` kopíruje **`config/*.cfg` i `OSM/*.osm` do build outputu**
(`CopyToOutputDirectory="PreserveNewest"`, `LinkBase`), takže obojí cestuje s aplikací a totéž
zadání funguje na vývojovém stroji i na zařízení. OSM je ~30 MB v 17 souborech — kdyby to
u nasazení vadilo, zúžit výčet na mapy, na které se profily opravdu odkazují.

**Profily v repu hlídá test** (`ProfilyVRepuTests`): každý `config/*.cfg` musí projít registrem
(žádný neznámý klíč, žádná neplatná hodnota) a každá hodnota typu `Path` musí ukazovat na
existující soubor — registr kontroluje jen **tvar** cesty, takže `map=OSM/PreklepVeJmenu.osm`
by jinak prošlo a spadlo až na zařízení.

## Záznam běhu z profilu (`record=`)

`record=true` založí při startu režimu **Run** záznam `records/yyyyMMdd-HHmmss.rec` — tamtéž a pod
týmž jménem jako tlačítko *Run + záznam* v UI. Místo `true` jde zadat cestu k `.rec` souboru;
prázdná hodnota nebo `false` znamená bez záznamu.

**Nač to je:** na zařízení se aplikace pouští přes SSH profilem a k rozboru běhu
(`ARBot.Analyze`) je záznam potřeba — do té doby se dal zapnout jen ručně z UI.

**Pořadí:** cesta předaná volajícím (tlačítko *Run + záznam*) profil **přebíjí** — výslovná volba
člověka nad nastavením, stejně jako příkazová řádka nad profilem. Řeší to jedno místo
(`ARBotRuntime.Start`), takže na tom nezáleží, odkud se Run spustil.

## Sémantická segmentace (`backproject=`, `nnmodel=`, `nnchannels=`)

Převod barva → pravděpodobnost sjízdnosti má dvě implementace a vybírá se **selektorem**, ne
booleovským přepínačem (stejně jako `mission=`):

| parametr | výchozí | co dělá |
|---|---|---|
| `backproject=` | `hist` | `hist` = zpětná projekce z histogramu barev, `nn` = neuronová síť (ONNX Runtime) |
| `nnmodel=` | `models/Model61.1_int8_deq_opt.onnx` | model pro `backproject=nn` — od 9. 9. 2026 **optimalizovaný graf** (viz níž) |
| `nnchannels=` | `rgb` | pořadí kanálů na vstupu sítě (`rgb` je pořadí z ARBot2); je tu na A/B |
| `npumodel=` | `models/Model61.1.rknn` | model pro `backproject=npu` (vlastní parametr, aby nešel `.onnx` podstrčit do NPU a naopak) |
| `camerafps=` | 30 | snímková frekvence kamer D435 [sn/s] — **jen 6, 15, 30, 60** |
| `camerausb=` | 3 | linka kamer D435: `3` = USB 3, `2` = USB 2 (USB 3 ruší GPS, viz [hardware.md](hardware.md)); jen Orange Pi |
| `swapproj=` | `legacy` | projekce levé D435 s otočeným obrazem: `legacy` = původní (převrácení hlavního bodu se zruší, barva a hloubka nesedí o 23–28 px), `fixed` = oprava (`W−1−PP`, extrinsiky `S·M·S`); zapínat s přeměřením montáže, viz [traversability-grid.md](traversability-grid.md) |

`camerafps=` se hodí, když segmentace nestíhá: dražší model (Model96.2 na NPU ~44 ms/snímek)
sráží skutečnou frekvenci na ~16 sn/s a zbytek snímků se zahodí. Snížením se kamera rovnou ptá
na tolik, kolik se stihne. ⚠️ **Propustnost to nezvýší** (naopak, o ~2 sn/s nižší) — ušetří jen
USB, dekódování a zápis práce, která by se stejně zahodila. Povolené hodnoty hlídá registr při
startu, protože na jinou frekvenci RealSense pipeline **nenastartuje** a vypadalo by to jako
porucha kamery.

**Chybějící nebo vadný model shodí start**, nevrátí se tiše k histogramu — stejný důvod jako
u neznámého klíče v profilu: tichý fallback by znamenal, že měření sítě by nepozorovaně měřilo
histogram. ⚠️ Síť počítá ve **128×128**, kdežto histogram v plném rozlišení snímku, takže
přepnutí mění i hustotu dat pro occupancy grid a hranice cesty.

**Výchozí `nnmodel=` je od 9. 9. 2026 optimalizovaný graf** (`models/onnxopt.py`): tentýž model
s odstraněným výpočtem, který na výsledku nic nemění — **112,5 → 57,2 MMAC**, na Windows
**3,81 → 1,74 ms**, přesnost 88,22 % proti 88,23 %, tedy v šumu. Že se **rozhodnutí nemění**,
hlídá test `OptimalizovanyModelRozhodujeStejneJakoZdrojovy`; že výchozí soubor vůbec **existuje**
(zapomenutý v repu nebo v nasazení by se jinak poznal teprve na robotu, a vypadal by jako porucha
kamery), hlídá `VychoziModelZRegistruExistujeAJdeNacist`.
⚠️ **Na ARM to přeměřené není a tam bylo pořadí variant obrácené** — před optimalizací int8
10,2 ms proti 16,1 u floatu, kdežto na x86 int8 prohrával. Staré chování vrátí
`nnmodel=models/Model61.1_int8.onnx`. ⚠️ **`npumodel=` optimalizovaný není** — `.rknn` se musí
převést znovu a to chce rknn-toolkit2 na Linuxu.

Podrobnosti, naměřená čísla a otevřené otázky: [semantic-segmentation.md](semantic-segmentation.md).

## Kvalita GPS fixu (`gpsminsat=`, `gpsmaxdop=`, `gpsdopsigma=`)

Fúze posuzuje, **jak dobrý fix dostala**, místo aby brala každý stejně:

| parametr | výchozí | co dělá |
|---|---|---|
| `gpsminsat=` | 4 | nejmenší počet družic; 0 = nekontrolovat |
| `gpsmaxdop=` | 10 | nejvyšší přípustný DOP; 0 = nekontrolovat |
| `gpsposstd=` | 1,5 | σ polohy z GPS na **jeden fix** [m]; dál se násobí DOP |
| `gpsposstdmoving=` | 0 | σ polohy z GPS **za jízdy** [m] (kola se točí nebo GPS rychlost ≥ 0,3 m/s); ve stání a bez údaje o kolech platí `gpsposstd=`; 0 = vypnuto (od 26. 11. 2026, [plan-ekf-faze3-gps.md](plan-ekf-faze3-gps.md)) |
| `gpsdopsigma=` | true | násobit sigmu polohy hodnotou DOP (`sigma = gpsposstd · max(1, DOP)`) |
| `imuheadingstd=` | 5 | **podlaha σ kurzu z kompasu ve STUPNÍCH**; 0 = vypnuto |
| `imuheadinghz=` | 1 | **kadence absolutního kurzu z kompasu** [Hz]; 0 = neomezeno |
| `odoratestd=` | 0,3 | **σ úhlové rychlosti z kol** (`Odo/rate`) [rad/s]; 0,1 = chování do 11. 10. 2026 |
| `ekfgyrobias=` | false | **bias gyra jako stav EKF** (gyro měří ω + bias); vypnuto do A/B, viz [plan-ekf-chyby-senzoru.md](plan-ekf-chyby-senzoru.md) |
| `ekfstill=` | false | **detekce klidu**: kola stojí a gyro se neotáčí ⇒ do fúze ω = 0 (`Odo/still`) místo `Odo/rate` |
| `ekfcompassbias=` | false | **bias kompasu jako stav EKF** (kompas měří kurz + bias, Gauss–Markov 4°/600 s, ve stání bez predikce); bias nad 15° déle než 10 s hlásí `Trace`; kurz ze `start=` pak do EKF nejde, převezme ho kompas; vypnuto do A/B |
| `ekfcompassalarmdrop=` | true | **pojistka biasu kompasu** (jen s `ekfcompassbias=true`): když bias kompasu drží nad 15° déle než 10 s (alarm), kurz z kompasu do fúze nejde a vrátí se až koncem alarmu (pod 10° po 30 s); kurz mezitím drží gyro, GPS kurz a koridor; bias, jeho σ a alarm ukazuje stránka náhledu; `false` = alarm jen hlásí; přehrání záznamu bez klíče ji bere jako vypnutou |
| `ekftilt=` | false | **náklon (pitch, roll) jako stav EKF**, nezávislý na svislici VPE: predikce gyrem x/y, korekce směrem tíže z akcelerometru s odečtenou dynamikou z kol (`IMU/tilt` 10 Hz); `ControlLoop` pak náklon nepřepisuje posledním IMU; vypnuto do A/B, viz [plan-ekf-faze5-naklony.md](plan-ekf-faze5-naklony.md) |
| `imuheadingsrc=` | `vn` | **zdroj absolutního kurzu z IMU**: `vn` = yaw VN100, `field` = kurz z magnetometru s vlastní svislicí (s `ekftilt=true` ze stavu, bez něj z komplementárního filtru); sdílí `imuheadingstd`, `imuheadinghz` a `ekfcompassbias` |
| `imufieldoffset=` | 3,42 | konstanta D kurzu z pole ve stupních (deklinace + montáž; 3,42 = deklinace, kterou aplikuje VN) |
| `imufieldbref=` | 0,4896 | pevná reference \|B\| kalibrace [G]; pole mimo ±10 % = zneplatněná kalibrace, kurz z pole se nevydá; 0 = brána vypnuta |
| `vpewatch=` | false | **hlídač svislice VPE** (třídy OK / VPE / POLE / BRÁNA do Trace a na stránku náhledu); fúzi nemění |

⚠️ **`odoratestd=` (od 11. 10. 2026):** s 0,1 nesla kola **24 %** integrálu úhlové rychlosti fúze,
ne ~3 % — mezi měřeními (~5 ms) naroste nejistota `ω` víc, než je `R` kol, takže rozhoduje poslední
měření. Otočení robotem rukou nebo prokluz tak šel do kurzu (1. 10. −19°). S 0,3 nesou kola 5,9 %.
Záznamy bez tohoto klíče se přehrávají s 0,1. Detail: [ekf-fusion.md](ekf-fusion.md).

⚠️ **`imuheadingstd=` je týž druh vady na druhém senzoru.** VN100 hlásí `YprU` (yaw 1σ)
**0,059°**, ale jeho změřená chyba proti GPS je **3–5°** — do 12. 9. 2026 si to fúze brala jako
σ měření přímo, takže kurz z kompasu **nevážila, přebírala**. Podlaha se sklada s `YprU`
**kvadraticky** (ne maximem — když `YprU` vyskočí, σ má růst dál). Parser **odmítne hodnotu
v intervalu (0; 0,1)**, protože `imuheadingstd=0.087` myšlené v radiánech by tiše nastavilo
0,087 **stupně** a podlahu tím fakticky vyplo. `imuheadinghz=` je druhá polovina téhož: podlaha řeší, jak moc se věří **jednomu** vzorku, kadence to, že jich filtr bere **100 za sekundu jako nezávislé** — jenže sto odečtů téže konstanty nese informaci jednoho. ⚠️ **Škrtí se jen absolutní kurz, ne gyro:** `IMU/gyro` jde dál v plné kadenci a mezi odečty kompasu nese kurz právě ono (78 % informace o úhlové rychlosti; odometrie jen 2,8 %; ⚠️ to je informační podíl — při `OdoRateStd` 0,1 nesla odometrie **24 %** integrálu `ω` (změřeno 10. 10. 2026), od 11. 10. s `odoratestd=0.3` **5,9 %**, viz [ekf-fusion.md](ekf-fusion.md) a `lok-fuze-rucni-otoceni`). Detaily a naměřená čísla:
[ekf-fusion.md](ekf-fusion.md).

Podstatné je **škálování sigmy** — kvalita fixu je spojitá veličina, takže slabý fix dostane malou
váhu sám od sebe. Brána má odstranit nesmysl, ne vybírat dobré fixy; **zahodit GPS docela je horší
než jí dát malou váhu**, proto jsou prahy volné. ⚠️ **Neznámá hodnota není špatná hodnota:**
přijímač, který počet družic nebo DOP nehlásí (nula), branou projde.

Pozor na to, co v „DOP" je: u-blox (`uBloxGps`) plní do `Hdop` **PDOP** (prostorový, vždy ≥
HDOP), takže práh je přísnější, než by byl proti HDOP. Proč to vzniklo a co to řeší:
[ekf-fusion.md](ekf-fusion.md#kvalita-gps-fixu-brána-a-sigma-podle-dop-2026-09-06).

### Ladění VPE ve VN100 (`vnvelaid=`, `vnregs=`, `vnout=`, od 25. 11. 2026)

Příprava pokusů z tématu `hw-vn100-vpe-ladeni` (fáze 5, [plan-ekf-faze5-naklony.md](plan-ekf-faze5-naklony.md)),
vše výchozí vypnuto a **na senzoru neověřené**:

| klíč | výchozí | význam |
|---|---|---|
| `vnvelaid=` | false | rychlost z kol do registru 50 (velocity aiding, 5 Hz, jen RAM); při tichu kol 1 s a při zastavení 0. Driver registr nuluje při **každém** `Configure()` (registr v RAM přežije pád procesu, senzor zůstává pod napětím) a **vždy** před `VNWNV` (od revize 25. 11. 2026; dřív jen v procesu, který sám zapisoval) |
| `vnregs=` | false | po startu přečíst registry VN (21, 23, 25, 26, 35–40, 44, 50, 51, 75, 83–85; jen `VNRRG`) do Trace, tedy do záznamu; registr 75 se čte a vypisuje hexadecimálně (tak ho VN posílá). Čtení registrů je v driveru serializované (zámek přes celou transakci) a `Stop()` snímek zruší |
| `vnout=` | `v5` | binární výstup VN: `v6` = místo `UncompMag` (je shodné s `Mag`) `UncompAccel` a `VpeStatus` (98 B, 85 % linky; `IMUState` verze 6) |

## Vypnutí zařízení ze stránky (`poweroffcmd=`)

Příkaz, kterým webový náhled **vypne celé zařízení** (ne jen aplikaci). Výchozí je
`sudo /sbin/poweroff` na Linuxu a **prázdný na Windows** — platformní výchozí hodnota jako u portů
UART v `Profile`. Prázdná hodnota funkci vypíná a tlačítko se na stránce vůbec neukáže.

Robot nemá klávesnici ani displej a vytažení napájení za běhu znamená useknutý záznam; aplikace
proto nejdřív zastaví runtime a teprve pak dá systému pokyn. Že je to parametr, a ne konstanta v kódu,
má důvod: liší se stroj od stroje (bezheslové sudo × polkit × zákaz) a takhle je vidět ve výpisu
účinné konfigurace. Viz [headless.md](headless.md#webový-náhled-webport).

## Datový adresář (`dataroot=`)

`dataroot=<cesta>` určuje, **proti čemu se řeší relativní cesty** — záznamy, `logs/`, profily,
mapy — místo kořene repa (resp. adresáře aplikace při nasazení). Prázdná hodnota = dosavadní
chování, takže na Windows se nemění nic.

**Nač to je:** na zařízení se nasazuje **stínovou kopií** — binárky běží z kopie bokem, protože
běžící .NET binárku nejde přepsat — a data musí zůstat v původním adresáři, jinak by se s každou
novou kopií ztrácela. Viz [headless.md](headless.md#datový-adresář-dataroot) a
[deploy/README.md](../deploy/README.md).

⚠️ **Čte se jen z příkazové řádky a dřív než `config=`.** Proti datovému adresáři se hledá i profil,
takže v profilu by hodnota přišla pozdě — `dataroot` v profilu je proto **chyba při startu**
s vysvětlením, ne tiché ignorování. Je to stejný druh výjimky jako `config=`, jen na rozdíl od něj
je `dataroot` v registru (aby se objevil ve výpisu konfigurace a v panelu).

## Strop rychlosti (`maxspeed=`)

`maxspeed=` [m/s] se při startu přenese do `Profile.MaxAllowedSpeed`, takže platí pro **celé
řízení naráz**: driver motoru (`SDC2160Ex`), rychlostní profil řídicí smyčky
(`TrapezoidMotionProfile`) i rychlostní obálku lokálního plánovače (`LocalPlannerConfig.MaxSpeed`).
Bez zadání platí hodnota z kódu (dnes 1,2 m/s).

**Proč se to děje už při startu (`RuntimeBootstrap.TryConfigure` v `ARBot.Runtime`, do 4. 9. 2026
`Program.Main`), ne až u čtenáře:** všechna tři místa hodnotu čtou při
**vzniku objektu** — dvě v konstruktoru, `LocalPlannerConfig.MaxSpeed` inicializátorem pole. Kdo by
vznikl dřív, než se hodnota nastaví, držel by starou a strop by platil jen zčásti; u bezpečnostního
omezení je to nejhorší možný výsledek.

**Past s odvozenými statickými poli** — kvůli které `Profile` v registru [záměrně není](#rozsah) —
se tady **neotevírá**: z `MaxAllowedSpeed` nic nederivuje (`MaxTheoreticalSpeed` se počítá z obvodu
kola a otáček motoru, ne z něj). Proto jde zpřístupnit tenhle jeden údaj, aniž by se otvíral celý
`Profile`.

Nekladnou hodnotu odmítne **registr** už při načtení profilu (`cekam cislo vetsi nez 0`). Hodnota
nad `Profile.MaxTheoreticalSpeed` se **ořízne s hláškou** — záměr „jeď naplno" je jednoznačný
a odmítnout kvůli tomu start robota v terénu by bylo horší než ho zpomalit.

## Bezpečný odstup (`safedist=`)

`safedist=` [m] se při startu přenese do `Profile.SafeDist`, odkud si ho při vzniku bere
`LocalPlannerConfig.SafeDist` — **tvrdý** minimální odstup od překážek lokálního plánovače (blíže je
neprůjezdno) a zároveň dolní mez rychlostní obálky `v_clear`. Bez zadání platí hodnota z kódu
(dnes 0,7 m). Přidáno 3. 9. 2026, když se odstup ladil při rozboru mrkve v nesjízdné oblasti a měnil
se přepisováním kódu.

Mechanismus je **stejný jako u `maxspeed=`** a platí i tytéž důvody: hodnota se čte při vzniku
objektu, proto se nastavuje v `RuntimeBootstrap.TryConfigure` (společný bootstrap UI i headless)
před složením runtime; z `SafeDist` nic staticky
nederivuje, takže se past s odvozenými poli neotvírá.

**Vazba na `PrefDist`.** `LocalPlannerConfig.Validate()` vyžaduje `PrefDist > SafeDist` (mezi nimi se
lineárně snižuje rychlost). Kdyby `safedist=` skončil na `PrefDist` (0,8 m) nebo nad ním, plánovač by
při vzniku vyhodil výjimku a runtime by se nesložil. Proto `Program` v takovém případě **posune
`PrefDist` nad nový odstup se zachovaným rozestupem** (dnes 0,1 m) a zaloguje to do `Trace`. Je to
druhé pole `Profile`, kterého se parametr dotkne, a děje se to jen v tomto případě.

Nekladnou hodnotu odmítne **registr** už při načtení profilu (`cekam cislo vetsi nez 0`).

> ⚠️ Odstup nezaručí, že robot k překážce nedojede: úniková zóna kolem aktuální buňky
> (`EscapeRadius`) odstup slevuje a posouvá se s robotem, takže k okraji cesty se dá „doplížit"
> po buňce s libovolně velkým `safedist` — viz [devlog.md](devlog.md), 3. 9. 2026.

## Bezobslužný start (`autorun=`)

`autorun=true` spustí režim **Run** sám po startu aplikace — po připravení HW (`WaitReady`)
a krátkém ustálení, stejným postupem jako self-test. Doplňuje `mission=` a `record=`: profil tak
popíše celý běh od startu po záznam a v UI se nemusí nic klikat, což je na zařízení pouštěném
přes SSH podstatné.

> ⚠️ **Se zapnutou misí se robot rozjede sám**, bez dalšího pokynu; zastaví ho jen nouzové
> zastavení nebo *Stop* v UI. Prodleva před startem (~3 s) je na **ustálení**, ne bezpečnostní —
> skutečná pojistka je fyzické nouzové zastavení. Výchozí hodnota je `false`.
>
> ⚠️ **A v uloženém profilu to být nesmí** (od 15. 9. 2026): spojení `autorun=true`
> s jedoucí misí (`freerun`, `robotour`, `track`) obchází pravidlo „robot, který se sám rozjede,
> je horší než robot, který stojí" (CLAUDE.md), které headless runtime jinak drží dvoufázovým
> během — bez výběru mise stojí, a i pak se rozjede až po uvolnění **drženého** nouzového
> zastavení. `config/pi-freerun.cfg` tu bránu obcházel, protože vznikl dřív než ona; hlídá to
> test `ProfilyBezpecnostTests`. **Na jeden běh** jde autostart pořád zapnout z příkazové řádky
> (`autorun=true`), kde je to vědomé rozhodnutí člověka u robota, ne vlastnost uloženého souboru.

Při `selftest=true` se `autorun` **ignoruje** (a zapíše se proč): self-test si Run spouští sám
a druhý start by první zastavil.

Kód: [`MainWindowViewModel.AutoRun.cs`](../Src/ARBot/ViewModels/MainWindowViewModel.AutoRun.cs).

## Otevření pohledů po startu (`open=`)

`open=world,telemetry` otevře vyjmenované pohledy hned po startu aplikace, v uvedeném pořadí;
**poslední je aktivní záložka**. Známá jména (tatáž jako menu *Tools*): `sensors`, `images`, `robot`,
`world`, `telemetry`, `debug`, `virtual`, `robotour`, `config`, `perf`. Mezery a velikost písmen se
ignorují, duplicity se sloučí. **Neznámé jméno je chyba při startu** (registr, parser
`ParamParsers.Views`), ne tiché „nic se neotevřelo".

**Nač to je:** na zařízení se aplikace pouští přes SSH profilem a dohlíží se na ni přes vzdálenou
plochu z mobilu, kde je menu prakticky neovladatelné. Self-test umí okna otevřít (`st_world`,
`st_robot`, `st_images`), ale jen jako součást měření, které aplikaci po čase ukončí. `open=` je totéž
pro běžný běh a pro všechny pohledy; doplňuje `autorun=` — profil tak popíše i to, co má obsluha vidět:

```
./ARBot config=config/pi-freerun.cfg open=world,telemetry
```

Otevírá se přes tytéž metody jako menu, takže platí jejich deduplikace (už otevřený pohled se jen
aktivuje) a napojení na runtime; se self-testem se to skládá. Seznam jmen bydlí v `Common`
(`ParamParsers.ViewNames`), mapování na dokumenty v aplikaci
([`MainWindowViewModel.OpenViews.cs`](../Src/ARBot/ViewModels/MainWindowViewModel.OpenViews.cs)) —
přidání pohledu = jméno tam a větev v `OpenView`.

## Webový náhled headless (`web=`)

`web=8080` zapne v `ARBot.Headless` webový náhled na daném portu; **0 (výchozí) znamená vypnuto**.
V UI aplikaci se parametr ignoruje. Co stránka ukazuje a proč nekrade výkon řízení, je
v [headless.md](headless.md#webový-náhled-webport).

Hodnotu ověřuje `ParamParsers.WebPort`: projde jen **0 nebo celé číslo 1024–65535**. Privilegované
porty pod 1024 se odmítají **při startu**, ne až při bindu — proces běží jako běžný uživatel, takže
`web=80` by selhalo za běhu, a to je přesně ten druh chyby, který se pak hledá na soutěži. Naopak
**obsazený port běh nezastaví**: náhled se vypne s hláškou do `Trace` a robot jede dál, stejně jako
u nezaložitelného záznamu.

⚠️ Náhled poslouchá na **všech rozhraních bez hesla** a jeho `POST /stop` robota zastaví. Zapínat
tam, kde je síť uzavřená; rozjet robota z webu nejde.

**`webopen=true`** k tomu po nastartování serveru otevře stránku ve výchozím prohlížeči — pro vývoj
na Windows, kde to launch profilu ušetří kopírování adresy. Výchozí je vypnuto, protože na zařízení
bez displeje nemá prohlížeč kde vyskočit; bez `web=` se parametr ignoruje. Proč to nejde nechat na
`launchBrowser` v `launchSettings.json`, je v [headless.md](headless.md#launch-profily-visual-studio-dotnet-run).

## Panel *Tools → Konfigurace*

`ToolBase` + `ViewType` podle konvence v [Views/README.md](../Src/ARBot/Views/README.md), tlačítka
přes třídy `btn` ze `Styles/Buttons.axaml`, konstruktor musí být bezpečný v design-time režimu
(`Design.IsDesignMode` — panel v návrháři nesmí číst soubory).

Obsah:

- **Tabulka** kategorie / klíč / popis / hodnota / **původ**.
- **Bublina nad celým řádkem** s popisem, **typem** a výchozí hodnotou. Sloupec s popisem je úzký
  a dlouhý popis se do něj nevejde; navíc ho člověk potřebuje vidět zrovna ve chvíli, kdy najede
  na sloupec *Hodnota*, ne na *Popis*. Typ se v tabulce vlastní sloupec nedostal — ubral by místo
  hodnotě — takže bublina je jediné místo, kde je vidět.
- **Fulltextový filtr** přes jméno i popis.
- **Editace hodnoty** s validací podle typu z registru (chyba se ukáže hned, ne až při startu).
- **Načíst profil…** — dialogem vybraný `.cfg` naplní tabulku. **Nic nespustí**: hodnoty začnou
  platit až po restartu. Co v profilu **není**, se vrátí na výchozí, aby tabulka ukazovala přesně
  to, jak by aplikace s tím profilem startovala — přimíchání k současnému stavu by dalo výsledek,
  který neodpovídá žádné skutečné konfiguraci. Vadný profil se **nenačte vůbec** (tabulka nezůstane
  napůl přepsaná) a stav vypíše všechny vady naráz. Po načtení se v *Původu* píše
  **„profil (načteno)"**, ne „profil" — běžící aplikace jede pořád se starou konfigurací a sloupec
  by jinak tiše lhal.
- **Uložit** — zapíše do souboru uvedeného v cestě, bez ptaní. Když žádný není (aplikace neběží
  s `config=` a nic se nenačetlo), zeptá se — tedy chová se jako *Uložit jako*, stejně jako každý
  editor.
- **Uložit jako…** — vždy se zeptá dialogem.
- **Uložit a restartovat.**

Pole s cestou je hlavně **informace, kam půjde *Uložit*** — bez ní by tlačítko zapisovalo neznámo
kam. Zůstává editovatelné záměrně: v prostředí bez správce souborů je to jediná cesta, jak profil
určit bez dialogu. Zavření dialogu ukládání **zruší**, nespadne na náhradní cestu — jinak by
„Zrušit" tiše někam zapsalo.

Do profilu se zapisují **hodnoty odlišné od defaultu a k tomu klíče, které už v konfiguraci
výslovně byly** (z profilu nebo z příkazové řádky) — s popisem v komentáři. Soubor tím zůstane
krátký a je z něj vidět, co se na tomhle běhu vlastně mění; úplný výčet je úlohou panelu, ne
profilu. Ukládají se přitom **účinné** hodnoty, tedy včetně těch, které přišly z příkazové
řádky — jinak by se právě to, kvůli čemu se profil zakládá, do souboru nedostalo.

⚠️ **Ta druhá polovina pravidla je oprava vady z 12. 9. 2026.** Do té doby se psaly *jen* hodnoty
odlišné od defaultu, takže načtení `config/pi-provoz.cfg` do panelu a uložení ze souboru **tiše
vyhodilo** `npumodel=models/Model61.1_opt.rknn` — hodnota byla shodou okolností táž jako default
v registru. Připnutí hodnoty je ale **vědomý čin**: provozní profil říká „tenhle model", ne „co je
zrovna výchozí", takže po příští změně defaultu by robot na Pi tiše počítal jiným modelem.
Rozlišuje to `ParamRow.Explicitni` (původ ≠ `Default`, resp. klíč byl v načteném profilu).
**Klíč z profilu se odstraní vymazáním hodnoty** v tabulce (prázdná se nezapisuje); u parametrů
s výčtem to rozbalovací seznam neumí, tam zbývá editor.

⚠️ **Cesty v profilech piš pro Linux: lomítko dopředu a velikost písmen jako na disku.** Profily
z `config/` se nasazují na Orange Pi (`deploy/nasad.ps1`), ale píšou se na Windows — a tam projde
i `map=osm\haje.osm`. Na Linuxu je zpětné lomítko **obyčejný znak ve jménu souboru**, takže se
hledá soubor „osm\haje.osm" v kořeni a nenajde; totéž udělá malé `osm` proti adresáři `OSM`.
Hlídá to `ProfilyVRepuTests.RelativniCestyVProfilechJsouPsaneProLinux` — starší test na existenci
souboru to na Windows chytit nemohl, tam obojí existuje.

⚠️ **Uložení z panelu přepíše soubor celý, tedy i ručně psané komentáře.** Komentáře se skládají
znovu z popisů v registru (`ParamFile.Format`), takže z `pi-provoz.cfg` zmizelo i to, *proč* je
`gpsposstd=30` a co je připravené na řádcích za `#`. Kdo profil komentuje ručně, musí ho editovat
ručně — nebo si po uložení z panelu komentáře vrátit z gitu.

Panel zobrazuje **celý registr**, ne jen klíče, které se v tomhle běhu přečetly — proto je registr
centrální deklarace, ne samoregistrace při čtení. Při `mission=robotour` musí být vidět i parametry
FreeRunu.

## Restart z panelu

`Process.Start(Environment.ProcessPath, args)` s `config=<uložený profil>`, pak `Shutdown()`.

**Předá se jen `config=`, původní argumenty se zahodí.** Kdyby se přenesly, přebily by podle
precedence právě uloženou hodnotu a tlačítko by nedělalo, co slibuje. Je to bezpečné právě proto,
že se do profilu ukládají účinné hodnoty (viz výš) — nic se ztratit nemůže.

⚠️ **Past se `systemd`:** pod službou s `Restart=always` by spuštění vlastní kopie vyrobilo **dvě
instance**. Detekce přes proměnnou prostředí `INVOCATION_ID`, kterou `systemd` službě nastavuje:
je-li přítomná, aplikace se jen ukončí a restart nechá na `systemd`; jinak nastartuje sama sebe.
> **Zjištěno při implementaci (1. 9. 2026): žádná systemd jednotka aplikace tehdy neexistovala.**
> `OrangePi5Ultra/setup-orangepi.sh` řešil jen síť (hostapd, AP, dnsmasq) a aplikace se na Pi
> spouštěla ručně, takže ta větev nikdy nenastala a byla to obrana do budoucna.
>
> ✅ **Od 5. 9. 2026 jednotka existuje** (`deploy/arbot.service`) a **má `Restart=always`**, jak
> si tenhle odstavec vymínil — větev s `INVOCATION_ID` je tedy živá. ⚠️ Zbývá ji **projít na
> zařízení**: že se aplikace pod službou opravdu jen ukončí a nastartuje ji systemd, ověřeno
> nebylo.

Potvrzovací dialog při běžícím Run nebo misi **zatím není** — tlačítko restartuje rovnou. Je to
vědomý dluh: dialog by chtěl vlastní okno a restart je akce, kterou člověk dělá záměrně.

## Strážný test

Od typovaných odkazů hlídá překladač to hlavní (neexistující klíč se nepřeloží). Test
`ParamRegistryGuardTests` v `ARBot.Common.Tests` hlídá zbytek, co překladač neumí:

- **jméno pole odpovídá klíči** (PascalCase bez podtržítek, reflexí) a každý popis v `All` má své pole
  a naopak;
- **každý parametr se v aplikaci někde čte** — sken `Src/ARBot/**/*.cs` na `ParamRegistry.<Jméno>`
  (mrtvá deklarace);
- **`Program.GetParam*` se nevrátilo** (sken zdrojáků).

Zdrojáky čte jako soubory, takže nepotřebuje referenci na projekt `ARBot`; kořen repa hledá přes
`RepoPaths`, bez repa (na zařízení) se sken přeskočí. Typované čtení samotné testuje
`ParamHandleTests` (defaulty odvozené z kódu, zadání přebíjí default, výpis konfigurace).

*Historie:* do 4. 9. 2026 test skenoval šest vzorů volání s literálem (`GetParam(`, `GetParamBool(`,
`GetParamDouble(`, `GetParamPath(`, `ReadDouble(`, `TryReadMeters(`) a hlídal, že mimo dva pomocníky
v `ARBotRuntime` nikdo nevolá `GetParam` s proměnnou. Oba pomocníci i vzory zmizely s literály.

## Testy

| Co | Kde |
|---|---|
| parser souboru: komentáře, mezery kolem `=`, prázdné řádky, duplicitní klíč, hodnota s `=` uvnitř | `ParamFileTests` |
| precedence default → soubor → příkazová řádka | `ParamStoreTests` |
| chybové stavy: neznámý klíč, neplatná hodnota, chybějící soubor | `ParamStoreTests` |
| round-trip: zapsat profil → přečíst → stejné hodnoty | `ParamFileTests` |
| shoda registru se zdrojovým kódem | `ParamRegistryGuardTests` |
| profily v repu: platné klíče a hodnoty, cesty existují, **cesty psané pro Linux** | `ProfilyVRepuTests` |
| každá kategorie je v `All` souvislá (jinak dvojí nadpis v profilu) | `ParamRegistryTests` |
| cizí argument jen varuje, **podobný klíč** (`cfg=`, `mapcor=`) je chyba s návrhem | `ParamStoreTests` |
| kontrola shody defaultu v registru a ve volání | `ParamStoreTests` |

Build i testy vždy pod konkrétní platformou (`-p:Platform=x64`), nikdy `AnyCPU`.

## Co se rozhodne až podle zkušenosti

- ~~Zda defaulty z volání `GetParam*` nakonec odstranit~~ — **hotovo 4. 9. 2026**: defaulty jsou jen
  v registru, volání s literálem neexistují (typované odkazy).
- **Zda přidat skládání profilů** (`include=`). Až se ukáže, že se profily opisují.
- **Zda posílat strukturovaný snímek konfigurace do záznamu.** Až se ukáže, že textové `Info`
  hlášky na dohledání „s čím to běželo" nestačí.
