# Plán: doplnění komentářů v `*.cs`

**Stav:** autor 8. 11. 2026 přijal návrhy (sekce [Rozhodnutí](#rozhodnutí)). **Fáze 0 je
hotová týž den:** pravidla jsou v `CLAUDE.md` („Komentáře v kódu“), měřidlo je
`tools/komentare.cs` a aktuální stav [komentare.md](komentare.md). **Fáze 1 je hotová
v kódu týž den:** vadných XML komentářů je 0 na x64 i na OrangePi (z 232). **Rozhodnutí 4
padlo týž den:** mrtvý kód se maže, `clipper.cs` taky. Smazaný je (32 souborů; část fáze 2).
**Fáze 2 je hotová 9. 11. 2026:** testy jsou mimo CS1591, `ParamRegistry` má `#pragma`, audit
překládá i OrangePi a CI má ratchet (job `komentare`). Zbývalo **1 301** položek CS1591: knihovny
1 005, UI 221, Analyze 75. **9. 11. 2026 jsou hotové i nálezy z fáze 1 a dávka 1 fáze 3**
(základ zpráv, senzorů a regulátorů), viz níž. Registr: `nast-komentare-kodu`.

## Proč

Doménová dokumentace je v `doc/` a je podrobná, kód ale komentovaný nerovnoměrně. Některá
jádra mají komentáře lepší než dokumentace (`ParamRegistry`, `SDC2160Ex`), jinde chybí i to,
co z kódu vyčíst nejde: jednotky, souřadnicová soustava, kdo metodu volá a z jakého vlákna, proč
je konstanta zrovna taková. Část XML komentářů navíc **lže**: popisuje parametry, které už
neexistují, nebo odkazuje na typy, které se přejmenovaly. Takový komentář je horší než žádný.

## Výchozí stav (změřeno 8. 11. 2026)

Měřeno nad `Src/`. `bin/`, `obj/` a `ThirdParty/` jsou vynechané. Počty CS1591 jsou
z buildu `dotnet build Src/ARBot.slnx -p:Platform=x64 -p:GenerateDocumentationFile=true`
(CS1591 = veřejný typ nebo člen bez XML dokumentace).

| projekt | souborů | řádků kódu | `///` na 100 ř. kódu | CS1591 |
|---|---:|---:|---:|---:|
| ARBot.Common | 291 | 34 010 | 41,7 | 1 116 |
| ARBot.HAL | 65 | 5 678 | 34,7 | 292 |
| ARBot.Runtime | 18 | 4 735 | 39,4 | 28 |
| ARBot.HALWindows | 7 | 1 018 | 32,0 | 18 |
| ARBot.HALArmbian | 7 | 1 027 | 54,5 | 3 |
| ARBot (UI) | 78 | 10 933 | 21,3 | 221 |
| ARBot.Analyze | 58 | 21 574 | 13,7 | 75 |
| ARBot.Headless, ARBot.Record | 2 | 311 | 11,6 | 0 |
| testy (Common, HAL, Runtime) | 259 | 36 162 | 13,9 | 1 612 |
| **celkem** | **785** | **115 448** | | **3 365** |

- **Vadné XML komentáře: 232** (bez `ThirdParty`):
  - CS1573: 162 × chybí `<param>`, ačkoli ostatní parametry metody ho mají;
  - CS1574: 30 × `cref` vede na neexistující cíl;
  - CS1570: 12 × nevalidní XML;
  - CS1572: 12 × `<param>` pro parametr, který metoda nemá;
  - CS1587: 11 × XML komentář na místě, kde nic nedokumentuje;
  - CS1571, CS1711 a CS1734: 5 × duplicitní nebo neexistující parametr.
- **Kde CS1591 nejvíc:**
  - `ParamRegistry.cs` (115): popis parametru je v deklaraci, XML komentář by ho jen opisoval;
  - `clipper.cs` (104): cizí knihovna, Angus Johnson, Boost License;
  - `FTDISpi.cs` (85), `Measurements.cs` (59) a `Storm32.cs` (57);
  - `NativeComputeUnit.cs` (51) a `Message.cs` (46).
- **Bez odkazu z jiného souboru** (smazáno 8. 11. 2026, viz fáze 2): 16 typů, mezi nimi `Storm32`, `ControlRegisterGPIO`,
  `VN100IMU` a `NmeaGps`. Jsou to kandidáti na mrtvý kód z ARBot2. Výčet je
  v [komentare.md](komentare.md); počítá i neaktivní větve `#if` a jména v řetězcích, ne
  zakomentovaný kód.
- **Soubor bez jediného komentáře:** jen 8 souborů nad 15 řádků kódu. Největší je
  `BackProject.cs` (556 řádků), z velké části tabulka o 4 096 bajtech bez slova o tom, co je zač.
- **Jazyk:** komentáře jsou z ~95 % česky. Anglicky jsou hlavně převzaté starší soubory:
  `RANSAC.cs`, `Image.cs`, `NmeaMessage.cs`, `Point2D.cs`, `Line2D.cs`, `Conversions.cs`.
  **Diakritiku má jen 10,3 %** komentářových řádků (měřeno `tools/komentare.cs`, včetně `///`).
  Pravidlo pro diakritiku v kódu do 8. 11. 2026 neexistovalo.

## Co je dobrý komentář v tomhle repu

Tahle pravidla jsou od 8. 11. 2026 zkrácená v `CLAUDE.md` („Komentáře v kódu“).

1. **Komentář říká, co z kódu vidět není:**
   - proč je to takhle;
   - jednotky;
   - soustava: ENU/FLU, radiány, matematická orientace;
   - časová základna (`TimeBase`);
   - kdo volá a z jakého vlákna;
   - kdo co vlastní a kdo uvolňuje;
   - invarianty;
   - verze zprávy;
   - na co se nesmí sáhnout.

   Nepřepisuje název metody do věty a nekomentuje řádek po řádku.
2. **„Proč“ jen se zdrojem.** Zdrojem je `decisions.md`, DevLog, registr úkolů, zpráva commitu
   nebo autor. Když zdroj není, komentář popíše *co* a napíše, že důvod zapsaný není. Stejně to
   dělá `hardware.md` u 260 ot/min. Vymyšlené zdůvodnění se potom čte jako fakt. Komentáře bude
   psát asistent, takže je to hlavní riziko celé akce.
3. **Naměřené číslo nese datum a odkaz,** stejně jako v `doc/`. Stav úkolu do komentáře nepatří,
   vede ho registr. Do komentáře patří jen id tématu.
4. **Odkaz místo opisu:** u netriviálního rozhodnutí stačí věta a odkaz na `doc/*.md` (sekce)
   nebo na id v registru.
5. **Zakomentovaná implementace se nemaže** (pravidlo z `CLAUDE.md`). Komentuje se nanejvýš,
   proč tam zůstává.
6. **Mění se jen komentáře.** Jakákoli změna kódu „při tom“ jde zvlášť a s testy.

## Fáze

### Fáze 0 — pravidla a měřidlo (hotovo 8. 11. 2026)

- Pravidla výš jsou v `CLAUDE.md` („Komentáře v kódu“) spolu s rozhodnutími 1–3.
- **Přepínač `-p:ArbotDocAudit=true`** v `Src/Directory.Build.props` zapne
  `GenerateDocumentationFile` jen na vyžádání, stejně jako `ArbotStamp`. Běžný build tak
  nezaplaví 3 365 varování, mezi kterými by zapadla ta skutečná.
- **`tools/komentare.cs`** (file-based app jako `ukoly.cs`):
  - Bez argumentu spustí audit build a vyrobí [komentare.md](komentare.md). Obsahuje tabulku po
    projektech, nejhorší soubory, seznam vadných XML komentářů s odkazem na řádek, dlouhé metody
    bez komentáře, typy bez odkazu a jazyk komentářů.
    - Audit build trvá ~1 min, překládá **vždy celé řešení** (`--no-incremental`, jinak by
      projekty bez změny nevypsaly varování) a jde do **vlastních složek `bin/audit`
      a `obj/audit`**. Projekty
      mají `OutputPath` v csproj natvrdo, takže audit nad běžnými výstupy by vynutil úplný
      rebuild a se spuštěnou aplikací by spadl na zamčených DLL. Ověřeno: běžná
      `ARBot.Common.dll` zůstala nedotčená.
    - S `--log <soubor>` se rozbor udělá nad hotovým logem, bez buildu.
  - **`--diff [ref]`** porovná změněné `Src/*.cs` proti `ref` (výchozí `HEAD`) po tokenech bez
    komentářů a mezer (Roslyn).
    - Do porovnání patří i direktivy (`#if`), kód v neaktivní větvi `#if` a přeskočené tokeny.
    - Změnu `#pragma warning` jen vypíše.
    - Nový, smazaný nebo nesledovaný soubor hlásí jako změnu kódu.
    - Ověřeno na dočasných úpravách: změna literálu, `#if true` → `#if false` i změna kódu
      v neaktivní větvi se chytí; komentář, mezery a `#pragma` projdou.
- **Ratchet v CI se přesouvá až za fázi 2** (rozhodnutí 5). Hlídal by, že počet CS1591
  a vadných komentářů v knihovnách proti `komentare.md` neroste. Hotový 9. 11. 2026, viz fáze 2.

### Fáze 1 — opravit vadné XML komentáře (232; hotovo v kódu 8. 11. 2026)

Komentáře, které lžou, jsou nejdražší. Mechanicky se to opravit nedá: u každého CS1572/CS1574 se
musí zjistit, jestli se parametr nebo typ přejmenoval (opravit odkaz), nebo zmizel (opravit text).
CS1573 doplní chybějící `<param>`.

**Jak to proběhlo:**
- **Workflow s osmi agenty.** Čtyři opravovali po dávkách (87 souborů, dávky se
  nepřekrývaly). Za každým šel nezávislý kontrolor, který diff ověřil proti kódu a našel
  a opravil **7 chyb**. Typicky šlo o popis převzatý z jiného přetížení, který na dané
  přetížení nesedí (`MagCalFit.TryFit`, `result`), nebo o text, který po opravě `cref` začal
  tvrdit nepravdu (smazaný `Regulator`, `Blob`, `Collider`, `MainWindowViewModel.ViewMode`).
- **Ruční vzorek 15 souborů** našel další dvě věcné chyby: `speedLimit` u `SDC2160`
  a `SDC2160Ex` se ořezává na **±** limit, ne jen vpřed. K tomu jedna nejasná formulace
  (`LineFit.Irls`, `k`).
- **Oprava odkryla 8 nových varování.** Komentář `CorrelationCovariance.FromCurvature`
  obsahoval neescapované `<=`, takže ho kompilátor nečetl. Po opravě XML začal hlásit
  chybějící `<param>`.
- **Audit běží jen pro x64,** takže vady ve větvi `#else` (OrangePi) v `NativeComputeUnit.cs`
  neviděl. Opravené jsou stejně jako větev x64 a ověřené zvláštním auditem `ARBot.Headless`
  pro OrangePi: 0 vadných komentářů.
- **`tools/komentare.cs --diff` se přitom opravil.** Parsoval bez symbolů preprocesoru, takže
  komentář pod `#if IsX64` hlásil jako změnu kódu. Teď parsuje pod víc sadami symbolů.

**Výsledek:**
- vadných XML komentářů **0** (x64 i OrangePi);
- `--diff` proti `HEAD`: změnily se jen komentáře;
- testy prošly: Common 1 956, HAL 184 (včetně testu kopie skriptu jednotky v `SDC2160Ex.cs`),
  Runtime 175.

#### Nálezy z fáze 1 mimo její rozsah (8. 11. 2026, opraveno 9. 11. 2026)

Agenti fáze 1 měli zakázáno sahat na cokoli mimo seznam varování. Co cestou viděli, je tady.
Kontroloři tvrzení ověřili proti kódu.

✅ **Opraveno 9. 11. 2026, všech 17 se potvrdilo** (workflow: zápis + nezávislá kontrola, ta
opravila 5 nepřesností; `--diff` jen komentáře). Opravou se navíc ukázalo:
- **`Transformation.Rotate(…, back)`:** popis platil obráceně. Text „Y jako x a Z jako y pro
  kreslení“ patřil k `false`, ne k `true`.
- **`BumpDepthReport`:** pevných 12 s nevzniklo z `maxAhead / 0,2`. Při 4 m by to dalo 20 s
  a důvod zapsaný není.
- **`SyntheticSceneTraversabilityTests`:** druhý summary u `EastRoad` obsahově patří k testu
  vysoké trávy, tak se přesunul tam.

- **Komentář tvrdí něco, co kód nedělá:**
  - `Image.ForEach` (obě přetížení): „konvertuje každý pixel … do nového obrázku“. Nový obrázek
    nevzniká, jen se volá `cnv(x, y, pixel)`. Navíc `<returns>` u metod, které vracejí `void`
    (`ForEach`, `Resize`).
  - `IDepthCameraProjection.GetPointCloud`: „body jsou transformovány do světových
    souřadnic“. Implementace v `CameraProjection` vrací prostor kamery, transformace je
    zakomentovaná.
  - `BumpDepthReport.Run`: komentář nad `odFrames = odS - 12.0` počítá posun z
    `maxAhead / 0,2 m/s`, kód má pevných 12 s.
  - `BumpReport`, souhrn třídy, odstavec „Co tohle měřidlo NEUMÍ“: tvrdí, že drsnost gridu
    v záznamu není. `BumpDepthReport` (blok 9, volaný z `BumpReport.Run`) říká opak.
  - `LogReport.Run`, parametr `filter`: hledá se i v `Info.Area`, ne jen v textu řádku.
  - Zastaralé zmínky o smazaném `Blob` (dnes `ImageMsg`): `ImageLayer.cs:50` a
    `BackProjectProcessor.ResultName` / `SourceName` („blobu“).
- **Dokumentace u jiného členu:**
  - `DockFactory.rootLayout` nese i summary `InitLayout`.
  - `WebPreviewServer.HandleMagCalWrite` nese i summary `HandleMission`.
  - `TelemetryChartRequest` nese i summary `TelemetryToggle` (ten je bez komentáře).
  - `SyntheticSceneTraversabilityTests.EastRoad` má dva `<summary>`.
  - V `CameraRecoverySupervisor.cs` je za třídou osamělá kopie summary pole `vzdane`.
- **Prázdné nebo nepřesné tagy:**
  - prázdné `<param>`: `Transformation` (`back`), `SpiNeoPixelDriver` (`config`);
  - věta „Severní pól má 90 stupňů“ u parametru v radiánech (`Transformation`);
  - konstruktor `CorridorLocalizer` bez `<summary>`;
  - `MotionArc`: vztažný bod `startTime`/`endTime` neurčuje.
- **Překlepy s cyrilicí:** `HeadingReferencesReport.cs` ř. 12 („referenceи“) a
  `SigmaReport.cs` ř. ~76 („Bере“).
- ~~Možná vada v kódu: `FTDISpi.GetToken` ignoroval parametr `hiSpeedClock`.~~ Odpadá:
  `FTDISpi` byl mrtvý kód a 8. 11. 2026 se smazal (fáze 2).

### Fáze 2 — vyjmout šum z měření (hotovo 9. 11. 2026)

- ✅ **Testy (1 612):** CS1591 vypnout v testovacích projektech. Test se popisuje jménem
  a hlavičkou třídy (co hlídá, odkaz na registr), ne XML u každé metody.
  - Hotovo v `Src/Directory.Build.targets`: `NoWarn` CS1591 pro projekty `*.Tests` (stejná
    konvence jako v `tools/komentare.cs`). Vadné XML komentáře se v testech hlídají dál.
  - Nejdřív to bylo v `Directory.Build.props`. Ten se ale vyhodnocuje před SDK, které výchozí
    `1701;1702` přidává jen k prázdnému `NoWarn`. Testy tak o ně přišly, a csproj s vlastním
    `<NoWarn>` by CS1591 vrátil. Ověřeno `-getProperty`: testy `1701;1702;CS1591`, knihovny
    `1701;1702`.
  - Daň: CS1591 nerozliší hlavičku třídy od metody, takže chybějící hlavičku testovací třídy
    audit nevidí. Totéž platí pro UI a Analyze, kde se CS1591 nehlídá.
- ✅ **`ParamRegistry.cs` (115):** `#pragma warning disable CS1591` s větou proč. Popis parametru
  je v deklaraci a ukazuje ho panel *Konfigurace*. Druhá kopie v XML by se rozešla.
  - Pragma obaluje jen 115 deklarací parametrů. Metody `TryGet` a `Validate` pod nimi audit
    hlídá dál. `--diff` hlásí jen změnu `#pragma`.
- ✅ **`clipper.cs` a mrtvý kód smazány 8. 11. 2026** (rozhodnutí 4). Smazalo se **32 souborů**:
  - **Common:** `clipper.cs` (ClipperLib), `PathEdge2`, `MoveScale2DTransformation`,
    `PoseMeasurement` (jen třída, zbytek `Measurements.cs` zůstává) a obě nevolaná přetížení
    `Point2D.PolyUnion` (to druhé jediné volalo Clipper).
  - **HAL z ARBot2:** `Storm32`, `SSC32ServoDriver` + `ServoBase`/`ServoDriverBase`, `SRF08`,
    `ControlRegisterGPIO`, `GPIOBus`, `ISndGenerator`. Spolu s nimi osiřelá vrstva FPGA ZBoardu:
    `RegisterFile`, `IMMR`, `IGPIO`, `IBus`, `GPIOEdge`, `ISonar` a `II2C`.
  - **Senzory:** ASCII `VN100IMU` (živý je `VN100IMUBinary`), `NmeaGps` a celá složka
    `HAL/NMEA` (živý je `uBloxGps`).
  - **Platformové HAL:** `UartNative`, `T265TrackingCameraNative`, `FTD2xxNeoPixelDriver`,
    `FTDISpiNeoPixelDriver` a s nimi `FTDISpi` + `FTDISpiToken`, reference `FTD2XX_NET` ve dvou
    csproj a binárka `FTD2XX_NET.dll` (+ `.XML`).

  **Ověření a co zůstalo:**
  - Že nic z toho nikdo nepoužívá, ověřili nezávisle čtyři agenti (reflexe, konfigurace,
    skripty, jiné platformy). Pak překlad x64 i OrangePi, testy a druhé kolo výčtu: 0 typů bez
    odkazu.
  - **Zakomentovaný kód se nemazal** (pravidlo `CLAUDE.md`), takže zůstávají odkazy na
    smazané typy: blok `/* */` s FTDI NeoPixelem a řádek `T265TrackingCameraNative`
    v `ARBotHW`, vlastnost `SndGenerator` v `ARBotHW` a celý zakomentovaný `MD23.cs`
    (používal `II2C`).
  - Člen živého rozhraní `IUart.ReadAsync` dnes nikdo nevolá (volal ho jen `SSC32ServoDriver`).
    Zůstal, protože ho implementují `Uart` a testovací náhrady.
- ✅ **Audit i pro OrangePi** (9. 11. 2026). `tools/komentare.cs` navíc přeloží
  `ARBot.Headless` pod OrangePI (do `bin/audit-orangepi`, `obj/audit-orangepi`, ~25 s).
  - Varování obou překladů sloučí a totéž místo počítá jednou.
  - Na x64 kompilátor nevidí kód pod `#if IsARM64` / `#else`, a právě ten běží na robotu.
    Přibyla 3 varování: porty UART v `Profile` pod `#if IsARM64` (`PortMotor`, `PortGPS`,
    `PortBms`). Ve větvi x64 jsou bez dokumentace stejně.
  - **Pořadí: OrangePI první, x64 poslední.** Stav restore (`obj/project.assets.json`) se do
    audit složek nepřesměruje a je společný s běžným buildem. Pod OrangePI má `ARBot.Runtime`
    jiný graf (HALArmbian místo HALWindows), takže po auditu má stav odpovídat x64.
    Přesměrovat `BaseIntermediateOutputPath` nejde: pak by se do překladu dostaly
    `obj/x64/**/*.cs` běžného buildu.
- ✅ **Ratchet v CI** (rozhodnutí 5, 9. 11. 2026): `dotnet run tools/komentare.cs --check`,
  job `komentare` v `.github/workflows/build-and-test.yml`.
  - **Laťka** je `komentare.md` z commitu `HEAD` (`git show`), ne z pracovní kopie. Ta by se
    po přegenerování porovnávala sama se sebou. V CI je to totéž.
    - Rozhoduje souhrnná tabulka po projektech. Nástroj ji čte podle nadpisu a jmen sloupců.
      Chybějící tabulka, sloupec nebo řádek knihovny je chyba, ne prázdná laťka.
    - Úplný výčet CS1591 po souborech v knihovnách (v `komentare.md` sbalený) slouží jen
      k diagnostice. Při nárůstu nástroj vypíše soubory, kde počet vzrostl, i se jmény členů
      a s anotací `::error` pro GitHub.
  - **Co se hlídá:**
    - CS1591 jen v knihovnách, a to po projektech. V UI, Analyze a testech se dokumentují jen
      hlavičky tříd (a veřejné vstupy). CS1591 je od členů nerozliší, takže počet tam nic
      neměří a hlavičky tam ratchet nehlídá (rozhodnutí 2 a 3).
    - Vadné XML komentáře ve všech projektech, protože lžou všude stejně. Plán původně říkal
      „v knihovnách“. Rozšíření nic nestojí, protože jich je všude 0.
  - **Pokles chybu nedělá.** Nástroj vyzve (v CI přes `::warning`), ať se `komentare.md`
    přegeneruje a laťka utáhne. Jinak by rezervu potichu spotřeboval pozdější nárůst.
    Vědomé zvýšení znamená přegenerovat a commitnout, změna laťky je pak vidět v diffu.
    Přísný ratchet, kdy selže i pokles, je možný, ale je to rozhodnutí autora.
  - **Porucha měření je chyba.** Neprojde, když:
    - některá knihovna klesne z nenuly na nulu, typicky kvůli vypnuté
      `GenerateDocumentationFile`, `NoWarn` nebo `.editorconfig`;
    - z některého logu nejde přečíst ani jedno varování pod `Src/`, typicky prázdný log, log
      z jiného stromu nebo jiný formát.

    Bez toho by se taková porucha tvářila jako pokles, tedy jako úspěch, a ratchet by tiše
    přestal hlídat. Našla to nezávislá kontrola, viz níž.
  - **Proč běží na Windows:** laťka vzniká na vývojovém stroji a ratchet srovnává přesná čísla.
    Na OS nezávisí ani podmínky v csproj, ani `#if`, takže Linux by měl dát totéž. Ověřený je
    ale jen Windows, čistým klonem.
    - Shoda platí pro stejný překladač. CI bere nejnovější SDK 10.0.x, laťka vznikla na
      10.0.402 a `--check` verzi vypisuje.
    - Připnout SDK (`global.json`) je rozhodnutí pro celé repo, proto zatím není.
  - **Ověření čistým klonem našlo dvě vady mimo komentáře**, obě opravené:
    - **`ARBot.Record.csproj` kopíroval `NativeLib.dll` bez `Condition="Exists(...)"`.** Ta
      knihovna v gitu není, takže celé řešení z čistého klonu nešlo postavit (MSB3030). CI to
      nevidělo, protože staví jen Common, testy a Headless. `ARBot.Common` má tutéž opravu
      od 15. 9. 2026.
    - **`.gitignore` pravidlem `[Ll]ogs/` schovával `Src/ARBot.Common.Tests/Logs/ImageMsgIoTest.cs`**
      (11 testovacích případů serializace `ImageMsg`, od 27. 7. 2026). Test tak nikdy nebyl v gitu ani v CI.
      Výjimka je jmenovitá jako u `Src/ARBot.Common/Logs/`. Obecné `!Src/*/Logs/` by na
      Windows (git tam nerozlišuje velikost písmen) odkrylo i běhové `logs/`.
  - **Ověřeno 9. 11. 2026 čistým klonem** (žádné `bin/`, `obj/` ani `NativeLib.dll`, tedy jako
    runner; v klonu commitnutá táž sada souborů jako v pracovní kopii):
    - `--check` skončil „nic nevzrostlo“ a vygenerovaný `komentare.md` je shodný s hlavním
      stromem;
    - proti staré laťce prošel s výzvou „kleslo“;
    - záměrná regrese neprošla. Šlo o dva veřejné členy bez XML v novém souboru v Common
      (vypsané i se jmény) a o `<param>` u neexistujícího parametru v testu. Neprošlo ani
      `NoWarn` CS1591 v `ARBot.HALWindows.csproj` („NA NULE“). Veřejná metoda bez XML v testu
      správně prošla.
    - Umělé logy (prázdný, z jiného stromu, jen jedna knihovna) skončí chybou.
    - Na GitHubu job poběží až po pushi.
  - **Nezávislá kontrola** (tři agenti, 9. 11. 2026) našla i prázdnou hlavičku
    `historie.html`: po `ukoly.cs` se nepustil `menu.cs`. Opravené jsou dál:
    - porucha měření jako úspěch (viz výš);
    - `NoWarn` v props (viz testy);
    - laťka z pracovní kopie;
    - chybějící výpis souborů při nárůstu;
    - neescapované anotace `::error`;
    - čtení tabulky (zarovnání `:---`, konec tabulky);
    - `bin/` a `obj/` ve varováních;
    - hlavička `--log` s jedním logem;
    - pořadí překladů kvůli restore;
    - UTF-8 výstup v CI;
    - nepřesné formulace v dokumentaci.
- **Výsledek:** CS1591 **3 025 → 1 301** (knihovny 1 005, UI 221, Analyze 75, testy 0), vadných
  XML komentářů 0. Odhad z 8. 11. 2026 byl ~1 300.

### Fáze 3 — veřejné rozhraní knihoven

Dávky po namespace. Smluvní typy jdou první, protože podle nich píše kód každý další:

1. **Rozhraní a základní typy:** `IRegulator`, `IPathPlanner`, `IMotionProfile`,
   `IMotorControl`, `IBackProject`, `IMeasurement`, `IRecoverableCamera`, `Message`.
2. **Zprávy `*Msg`:** u každého pole jednotka a soustava, u třídy co přibylo v které verzi.
   Zprávy jdou do záznamu, takže chybně pochopené pole kazí i offline rozbory.
3. **Fúze** (`Measurements.cs` a další), **konfigurace**, **occupancy a lokální plánování**,
   **globální navigace**, **mise**.
4. **HAL drivery:** protokol, jednotky na drátě, chování při výpadku a z jakého vlákna jde
   callback.
5. **Runtime** a platformové HAL.

Dávka má ~100–200 členů. Pro každou dávku platí build x64, testy a `tools/komentare.cs --diff`.
Na konci dávky se přegeneruje `komentare.md`, takže laťka ratchetu klesne a dávka se už
nedá potichu vrátit.

#### Dávka 1 — základ zpráv, senzorů a regulátorů (hotovo 9. 11. 2026)

Rozhraní z bodu 1 (`IRegulator`, `IPathPlanner`, `IMotionProfile`, `IMotorControl`,
`IBackProject`, `IMeasurement`, `IRecoverableCamera`) už dokumentaci měla celá. Dávka proto vzala
jejich nejbližší základ, **107 členů v 17 souborech**:
- **zprávy:** `Message` (46: binární layout pomocníků `Write`/`Read*`, verzování, kdo co volá),
  `INamedMessage`, `Extensions`, `Info`, `ImageMsg`;
- **senzory:** `SensorBase` (pole pro potomky: kdo píše, pod jakým zámkem, z jakého vlákna),
  `MotorStateBase`, `CameraFrame`, `GPSState`, `MissionSeams`;
- **regulátory:** `RegulatorWayPoint` (soustava lokální vrstvy, ne nutně ENU), `PathSegment`,
  profily pohybu (`<inheritdoc/>` a jen rozdíly), `PointRegulator`, `RegulatorResult`.

**Jak to proběhlo:**
- Workflow se čtyřmi zapisovateli na oddělených souborech. Za každým šel nezávislý kontrolor
  a opravil celkem **16 chyb v nových komentářích** (regulátory 4, senzory 9, zprávy 3).
  Typicky šlo o tvrzení širší než kód
  („volá ho jen Process“, testy ho volají taky), o „proč“ bez zdroje (původ čtyřky
  u `LatencyMotionProfile`) a o věcnou chybu převzatou z `CLAUDE.md`: driver převádí ze stupňů,
  ne na stupně.
- **Druhé kolo** opravilo další komentáře, které lžou:
  - `FrameReceivePeriod` je `TimeSpan`, ne „v s“;
  - `GPSState.Orientation` je `HeadVeh` z UBX-NAV-PVT, ne „dvě antény“;
  - hlavička `IRouteProbe` tvrdila potvrzování obsluhou, zrušené 26. 8.;
  - „dráha ve world ENU“ v `path-following.md` a `LocalPathPlanner` neplatí od `localframe=odom`;
  - `Dispose` kamer „počká na smyčku“, přitom čekání po 3 s vzdá;
  - cyrilice ve 13 souborech, vždy v komentáři;
  - `Message.Verze` a `record-replay.md` tvrdily „povýšení dalším zápisem“, které nenastane;
  - indexer `Image<T>` prý „alokuje nový pixel“, ve skutečnosti vrací sdílenou instanci;
  - „u Partial se nezastavuje“: poslední uzel má rychlost 0 vždy.
- **Tři vyšetřovatelé** prošli 15 podezření na vady kódu, která agenti cestou nahlásili.
  Kód se neměnil:
  - potvrzeno a zapsáno jako nová témata v registru: `nast-cteni-zaznamu-tiche-chyby`,
    `nast-prepis-nactene-zpravy-verze`, `nast-telemetrie-drop-neni-ztrata`,
    `prov-sensorbase-zivotni-cyklus`, `hw-kamera-dispose-po-timeoutu-stop`,
    `vid-gray16-values-orez`, `nast-prahy-cas-expozice-z-kotvy`. Žádná z vad se neprojevuje
    na robotu: týkají se nástrojů nebo UI, nebo jsou latentní;
  - vyvráceno: přetečení `short` u matic (jediná je 5×5), záporný `RegulationTime` a zastavení
    na průjezdní mrkvi;
  - mrtvý kód uvnitř živých typů (operátory `ECEF`, `Write(string[])`, `lastFrameNum`) je
    v registru jako krok k rozhodnutí autora. Výčet typů bez odkazu takové členy nevidí.
Odhad: 6–10 sezení.

### Fáze 4 — neveřejná logika

Tady CS1591 nic neměří. Měřidlo ve fázi 0 přidá výčet **dlouhých metod bez komentáře uvnitř**
(např. nad 40 řádků). Priorita:

1. horká cesta: takt řízení, zpracování snímku, fúze;
2. místa, kde se podle registru a DevLogu opakovaně hledalo: occupancy, lokální plánovač,
   `GlobalNavigator`, drivery kamer a VN100.

Sem patří i hlavička `BackProject.cs` (co je tabulka, jak se indexuje a odkud se vzala).

### Fáze 5 — angličtina, UI a nástroje

- Anglické komentáře přeložit v souborech, kterých se fáze 3 a 4 dotknou. Hromadně je překládat
  nemá cenu.
- **UI (`ARBot`, 221) a `ARBot.Analyze` (75):** jen hlavičky tříd a veřejné vstupy (přepínače
  reportů jsou dokumentované ve výpisu nápovědy a v `record-replay.md`).

## Rozhodnutí

Autor 8. 11. 2026 přijal návrhy 1, 2, 3 a 5 a týž den rozhodl i bod 4.

1. **Diakritika v komentářích kódu:** drží se styl souboru, nové soubory se píšou bez
   diakritiky. Dnes ji má 10 % komentářů, takže většina je bez ní. Hromadný převod jedním nebo
   druhým směrem by jen zašuměl `git blame`.
2. **Rozsah XML dokumentace:** knihovny (Common, HAL, Runtime, platformové HAL) celé, UI
   a Analyze jen hlavičky tříd a veřejné vstupy.
3. **Testy:** vyjmout z CS1591.
4. **Mrtvý kód se maže, `clipper.cs` taky** (autor 8. 11. 2026: „Clipper reálně není potřeba,
   ty nepoužité také odstraň“). Provedeno týž den, viz fáze 2.
5. **Ratchet v CI:** ano, až po fázi 2. Dřív by hlídal i šum.

## Co se nedělá

- Žádná změna chování ani přejmenování kvůli „hezčímu“ komentáři.
- Komentáře se nepíšou na 100 % pokrytí. Cílem je, aby kód nelhal a aby to, co z něj vidět
  nejde, bylo napsané u něj.
- `ThirdParty/` se nekomentuje.
