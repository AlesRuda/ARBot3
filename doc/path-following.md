# Sledování dráhy (path-following regulátor)

Obecný regulátor, který robota provede **dráhou složenou z waypointů** tak, aby každý
uzel projel v rámci předepsané tolerance (`RegulatorWayPoint.MaxPositionError`, dále `ε`)
**maximální možnou rychlostí** (uzly se neprojíždějí zastavením).

**Sjednocené rozhraní `IRegulator`** (`Control(IModelState) → RegulatorResult` + `IsFinished`): cíl
(jeden bod nebo celá dráha) drží regulátor uvnitř. Dvě implementace — **`PointRegulator`** (dojezd na
jeden bod; nahradil původní `Regulator` i `SimplRegulator`, jediný rozdíl byl `IMotionProfile`) a
**`PathResult`** (sledování dráhy). Nižší smyčka (`ControlLoop.Regulator`) je používá transparentně.

Doménová dokumentace navazuje na:
- `Src/ARBot.Common/Regulators` — `IRegulator` (`PointRegulator`, `PathResult`) + `IMotionProfile`
  (`LatencyMotionProfile` výchozí od 25. 9. 2026, `TrapezoidMotionProfile`, `SqrtMotionProfile`).
- [imu-and-frames.md](imu-and-frames.md) — souřadnice: matematická orientace (+CCW), metry.
  Dráha, geometrie i orientace robota jsou v **soustavě lokální vrstvy**, ne nutně ve world
  **ENU**: od 5. 10. 2026 je výchozí `localframe=odom` (odometrická póza `OdomPose`, korekce do ní
  neskáčou, proti světu je posunutá a pootočená o `FrameTransform`), `localframe=world` vrací
  světovou ENU pózu z fúze (0 = východ). Regulátor proto musí dostat pózu v téže soustavě jako
  dráhu — `ControlLoop` mu ji předává přes `RobotState.InFrame(Frame)`. Viz
  [occupancy-and-local-planning.md](occupancy-and-local-planning.md), „Soustava lokální vrstvy".
- [ekf-fusion.md](ekf-fusion.md) — `IModelState` (póza + rychlosti) pochází z EKF.

---

## Architektura

Dvě oddělené vrstvy — **plánování** (co nejvíc předpočítat) a **exekuce** (živě z reálné pózy):

```
IPathPlanner.Plan(RegulatorWayPoint[])  ->  IRegulator              (jednorázově pro danou dráhu)
IRegulator.Control(IModelState)         ->  RegulatorResult         (každý tik řídicí smyčky)
```

- **`Plan`** z waypointů předpočítá geometrii rohů a **brzdnou obálku** rychlosti a vrátí
  `IRegulator` (konkrétně `PathResult`).
- **`Control`** každý tik lokalizuje robota na trase a z **aktuální pózy** (`IModelState`)
  spočítá řídicí zásah.

Divergence (drift, prokluz, chyba odhadu) se řeší na dvou úrovních:
1. **EKF** produkuje `IModelState` fúzí měření (poloha, rychlosti).
2. **Nižší řídicí smyčka** (`ControlLoop`) jede aktuální `IRegulator` (`ControlLoop.Regulator`); když delší dobu
   nedostane novou dráhu (`Profile.PathControlTimeOut`), **nouzově dobrzdí po poslední známé
   trase**. Vyšší smyčka (lokální mapa + OSM) určuje kudy jet, aplikuje `Plan` a výsledek
   atomicky předá nižší smyčce. Jakmile je zastaralá dráha dobrzděná a kola stojí, smyčka ji
   **nejede** (`ControlLoop.IsDriving` = `false`, od 11. 10. 2026) — trvale: posílá (0, 0), i když se
   kola pak pohnou, dokud nepřijde nový regulátor — a lokální navigace ji přestane kontrolovat proti
   mapě, viz [occupancy-and-local-planning.md](occupancy-and-local-planning.md).

### Proč feedforward + přeplánování, ne proporcionální řízení (pure-pursuit `ω = v·κ`)
Statické proporcionální řízení na příčnou/směrovou odchylku ignoruje dynamiku (rychlostní
limit `ω`, `Ts = 100 ms`, zpoždění EKF) a v tomto setupu vede na **kmitání**. Místo toho
`Control` každý tik **přeplánuje manévr z reálné pózy** a zásah generuje přes `IMotionProfile`
(accel-limitovaná rampa, časově-optimální) — uzavřená smyčka do plánu přes dynamický profil,
nikoli přes gain. Bodová mechanika (natočení nosu + vazba dopředné rychlosti přes
`RegulationTime`) se recykluje z původního regulátoru; „zastav a otoč se" mid-path nezasáhne,
protože směrová odchylka je malá.

---

## Plánování — brzdná obálka + geometrie rohů

`Plan` počítá **jen zpětný průchod** (obálku omezení plynoucích z budoucnosti). Dopředný
(akcelerační) průchod se **nepočítá** — akceleraci řeší runtime živě, protože skutečnou
počáteční rychlost `Control` bere z `IModelState.Velocity`.

### Geometrie rohu (kruhový oblouk)
Ve vnitřním uzlu s úhlem zatáčky `θ` (změna směru mezi vstupním a výstupním úsekem) a tolerancí
`ε` se roh prokládá **kruhovým obloukem** o poloměru:

```
R = ε · cos(θ/2) / (1 − cos(θ/2))
```

- Tečná délka rohu `R·tan(θ/2)` se **oseká** tak, aby nepřesáhla ½ kratšího sousedního úseku
  (rohy se nesmí překrývat) — jinak se `R` zmenší (a v limitu vynutí zpomalení/zastavení).
- `θ → 0` (rovný průjezd): žádné omezení. `θ → π` (otočka): `R → 0` → zastavení a otočka.

#### Volba oblouk vs. klotoida
Robot reálně jede klotoidu (křivost náběhá, protože `ω` je accel-limitovaná), plánujeme ale
obloukem, protože je to uzavřená forma a chyba je zanedbatelná. Rozhoduje **úhel projetý během
náběhu rotace**:

```
φ_rampa = ω_max² / (2α) ≈ 0,52² / (2·0,98) ≈ 0,14 rad ≈ 8°
```

(`ω_max = π/6`, `α = a/(rozchod/2) = 0,20/0,205 ≈ 0,98 rad/s²`.)
Náběh 8° proti běžné zatáčce 30–90° je malý ⇒ oblouk je dobrá aproximace. Klotoidní posun
`Δ ≈ L_c²/(24R)`, `L_c = v·(ω_max/α)`, dává pro `ε = 0,1 m`:

> **Tabulka je spočtená pro jednu sadu parametrů, ne pro aktuální nastavení:** `v_max = 0,8 m/s`,
> `a = 0,2 m/s²`, `ω_max = π/6`, rozchod 0,41 m, `ε = 0,1 m` (hodnoty z doby návrhu, srpen 2026).
> Parametry jízdy se mění podle schopností robotu i podmínek soutěže (k 25. 9. 2026 je výchozí
> `v_max` 1,2 m/s, provozní profil `maxspeed=1.7`, `a = 0,5 m/s²`), takže se tabulka **záměrně
> nepřepisuje** na každé nastavení. Přenáší se tvar a závěr; pro jiné parametry viz vzorce pod
> tabulkou.

| θ | R [m] | v [m/s] | Δ (chyba) |
|---|---|---|---|
| 90° | 0,24 | 0,13 (ω-limit) | 0,8 mm |
| 60° | 0,65 | 0,34 | 2,1 mm |
| ~40° | 1,53 | 0,80 (v_max) | **~5,0 mm** ← nejhorší |
| 30° | 2,83 | 0,80 (v_max) | 2,7 mm |

Nejhorší ~5 mm proti `ε = 100 mm` (< 5 %), navíc přechodová a hluboko pod nejistotou EKF
(centimetry). Řešíme malou **rezervou na `ε`** (viz níže), ne přesnou klotoidou.

**Přepočet pro jiné parametry.** Nejhorší případ leží tam, kde se limit otáčení potká se stropem
rychlosti, tedy při `R* = v_max/ω_max` (úhel zatáčky z `R* = ε·cos(θ/2)/(1 − cos(θ/2))`).
Tam je

```
φ_rampa = ω_max²·(b/2) / (2a)          Δ_max = v_max·ω_max³·b² / (96·a²)       (b = rozchod)
```

Pro ilustraci (`ω_max = π/6`, `b = 0,41 m`, `a = 0,5 m/s²`, `ε = 0,1 m`): náběh 3,2°; při `v_max = 1,2 m/s`
je nejhorší úhel ~33° a `Δ_max` 1,2 mm, při 1,7 m/s ~28° a 1,7 mm. Větší zrychlení
chybu zmenšuje s druhou mocninou, vyšší strop rychlosti ji zvětšuje lineárně.

### Vrcholové stropy rychlosti a zpětný průchod
V každém uzlu strop `v_uzel = min(v_max, ω_max·R, waypoint.Speed)`. Přes celou dráhu pak
**zpětný průchod** s `MaxAcceleration` (do 6. 10. 2026 `MaxDecceleration`; běžná jízda má od té
doby jednu rampu pro rozjezd i brzdění):

```
v_vstup(úsek) = min(v_uzel, √(v_výstup² + 2·d·L))       // od konce, d = decelerace, L = délka úseku
```

Výsledkem je **brzdná obálka `v_strop(s)`** = *„nejvyšší rychlost v místě `s` na trase, ze
které ještě stihnu splnit vše budoucí (rohy, koncové zastavení)"*. Příklad nutnosti: úsek 2 m
následovaný úsekem 10 cm s koncem v 0 — do druhého úseku nelze vletět naplno, vstupní rychlost
`≤ √(2·d·0,10)`, a strop se propaguje zpět na první úsek.

**Od 8. 9. 2026 ten vzorec vlastní profil**, ne `PathPlanner`: je to
`IMotionProfile.Dist2MaxSpeed(L, v_výstup)` — *„nejvyšší rychlost ve vzdálenosti `L` před bodem, kde
mám být na `v_výstup`"*. Opsaný vzorec by se rozešel s profilem, který nebrzdí konstantní decelerací
(`SqrtMotionProfile` má zákon `√(a·d)`), a týž vzorec si vedle toho opisoval i lokální plánovač.
Vlastnosti, na které se smí spoléhat, hlídá `MotionProfileParityTests`: `Dist2MaxSpeed(0, v_e) = v_e`,
roste se vzdáleností, nepřesáhne `MaxSpeed` a je **horní mezí zásahu `Dist2Speed`** — ⚠️ ovšem jen
**dokud robot do místa vjíždí pod stropem**. Když už jede rychleji, regulátor vrací nejlepší možné
brzdění, ne nesplnitelný strop (`Dist2Speed(0,05, v=0,4, v_e=0)` = 0,252 proti stropu 0,141).
✅ **`Speed2Dist` je jeho přesná inverze** — od 8. 9. 2026. Do té doby počítal `(v_s − v_e)²/(2a)`,
tedy dráhu rozjezdu z nuly na *rozdíl* rychlostí: sedělo to jen pro `v_e = 0` (při `v_s = 0,8`,
`v_e = 0,3`, `a = 0,5` vyšlo 0,25 místo 0,55) a u `SqrtMotionProfile` ani to, protože jeho zákon
`v = √(a·d)` dává `d = |v_s² − v_e²|/a`, tedy **dvojnásobek** dráhy konstantní decelerace. Že je
správný fyzikální tvar, potvrzuje i simulace diskrétní rampy (sedí na setiny milimetru). Metoda
neměla produkční volání, pinnul ji jen charakterizační test; nově to hlídá
`Speed2Dist_JePresnouInverziDist2MaxSpeed` proti oběma profilům.
nemá produkční volání a je pinnutý charakterizačním testem, tak zůstal, jak byl.

---

## Exekuce — `Control(IModelState)` každý tik

Zásah = dvě nezávisle počítaná čísla: **dopredná rychlost** a **rotační rychlost `ω`**.

1. **Lokalizace** na trase: arc-length `s` lokálním hledáním kolem posledního `s`
   (`PathResult` drží malý mutable stav progresu). Nová dráha ⇒ globální re-lokalizace.
2. **Dopredná rychlost** — jeden dotaz na profil, míří na **nejbližší uzel před robotem**:
   ```
   startSpeed = IModelState.Velocity          // skutečná rychlost z EKF (živá akcelerace i brzdění)
   endSpeed   = VLimit[další uzel]             // strop z brzdné obálky v tom uzlu
   dist       = vzdálenost robota k dalšímu uzlu
   v_zásah    = Dist2Speed(dist, startSpeed, endSpeed)
   ```
   `Dist2Speed` sám zrychluje (je-li místo) i brzdí (blíží-li se pomalejší uzel). Stačí **jen
   nejbližší uzel**, protože `VLimit[další]` už přes zpětný průchod folduje veškerou budoucnost
   (z něj se dá ubrzdit na `VLimit[další+1]` atd.) — indukcí je to bezpečné.

   **Plus strop uzlu, ze kterého se právě odjíždí (od 3. 9. 2026):** `v_zásah ≤ WayPoints[seg].Speed`,
   je-li zadán (`Speed > 0`). Indukce výše totiž pokrývá jen podmínky *při průjezdu* uzly před robotem;
   strop **podél úseku** (boční odstup od překážek, který `LocalPathPlanner` ukládá do uzlu, z něhož
   úsek vychází) se z ní nedostane. Projevilo se to naplno u dvoubodové dráhy robot → mrkev, kde má
   poslední uzel `Speed = 0` (zastavení): odstupový strop prvního úseku žil jen v uzlu 0, ten smyčka
   nikdy nečetla, a robot jel **0,86 m/s při stropu 0,30** (záznam `20260903-132131`). Bere se
   **vlastní strop waypointu, ne `VLimit[seg]`** — `VLimit` nese i strop z geometrie rohu (u otočky
   nula), a ten je podmínka při průjezdu uzlem, ne podél úseku za ním; jinak by robot po otočce už
   nevyjel. `Speed = 0` zůstává „bez stropu", takže producenti drah bez stropu nic nepoznají.
   Testy: `PathControllerTests.StropStartovnihoUzlu_*`, `StropUzluPlatiPodelCelehoUseku_*`,
   `BezStropuNaStartu_*`. Viz [devlog.md](devlog.md), 3. 9. 2026.
   **Od 8. 9. 2026 to nese ještě jednu roli.** `LocalPathPlanner` dává uzlu strop z obálky **v tom
   uzlu** (dřív minimum přes obě sousední úsečky), takže mezi dvěma uzly vzniká právě **rampa**:
   strop vjezdového uzlu drží bod 3b, dobrzdění na strop výjezdového obstará `Dist2Speed` z bodu 3.
   Vnitřek úseku už tedy nehlídá žádný uzel — místo toho **plánovač při vyhlazování ověřil**, že se
   ta rampa vejde pod rychlostní obálku v každém bodě úseku — a počítá ji **z tohoto profilu**
   (`ARBotRuntime` předá tutéž instanci do `PathPlanner`u i do `LocalNavigator`u). Průběh `v(s)`
   (`ARBotRuntime` předá tutéž instanci do `PathPlanner`u i do `LocalNavigator`u). Průběh `v(s)`
   ale **nevzniká voláním `Dist2Speed`** — na to je od 8. 9. 2026 v rozhraní
   **`Dist2MaxSpeed(dist, endSpeed)`** (viz níž).
   Viz [occupancy-and-local-planning.md](occupancy-and-local-planning.md), léčba 8. 9. 2026.
3. **Rotační rychlost** — z **lookahead bodu** ve vzdálenosti `L_d = τ_look·v` na trase: úhel
   k němu = směrová odchylka → `Rot2RotSpeed` → `ω`. Lookahead slouží **jen k řízení směru**.
4. **Vazba** — `SpeedLimit` srazí dopřednou rychlost, je-li směrová odchylka velká (robot se
   nejdřív natočí); při odchylce > π/2 dopredná = 0 (otočka na místě).

---

## Profil se zpožděním smyčky (`LatencyMotionProfile`, od 25. 9. 2026)

`motionprofile=latency` (výchozí), `motionlatency=` (výchozí **0,4 s**); `motionprofile=trapezoid`
vrací původní `TrapezoidMotionProfile`. **`PathResult` ani plánovač se nemění** — rozhoduje jen,
kterou implementaci `IMotionProfile` postaví `ARBotRuntime`.

**Zákon.** Příkaz je nejvyšší rychlost, ze které se robot stihne zpomalit na `v_e`, když se brzdit
začne až za zpoždění smyčky `L` (takt + mrtvá doba + náběh motorů):

```
v·L + (v² − v_e²)/(2a) ≤ x   ⇒   v = max(v_e, −a·L + √((a·L)² + 2a·x + v_e²)),  ≤ MaxSpeed
```

Daleko od cíle je to časově optimální `√(2a·x)`, u cíle `v ≈ x/L`, tedy **konečné zesílení `1/L`**.
Časově optimální zákon bez zpoždění má u nuly zesílení nekonečné a se skutečným zpožděním akčního
členu kmitá. `max(v_e, …)`: robot jedoucí nejvýš `v_e` brzdit nemusí, člen `v·L` se ho netýká; obě
větve se potkají v `x = v_e·L`. Rotace je týž zákon s úhlovým zrychlením `a/(rozchod/2)`.
Aktuální rychlost (`startSpeed`) zákon nepotřebuje — příkaz je strop a rampu k němu (i plné
brzdění) dělá motorová jednotka (MicroBasic skript v `SDC2160Ex`). **Doba dorovnání rotace**
`T_rot` pro vazbu `SpeedLimit` je doba časově optimálního natočení o `β` **z klidu**: u nuly jde
k nule a nezávisí na měřené ω.

**Proč ne původní diskrétní profil** (`TrapezoidMotionProfile.Compute`, z ARBot2). Vzorec plánuje
trojúhelník „zrychli z aktuální rychlosti, pak zabrzdi" a vrací jeho vrchol zmenšený o 0,9
a zaokrouhlený na celý počet taktů. Rozbor 25. 9. 2026 (FreeRun `20260925-144658.rec`,
`ARBot.Analyze drive`, rekonstrukce regulátoru sedí na 99,9 % taktů):

- **pevný bod** při stálé vzdálenosti mrkve hluboko pod bezpečnou rychlostí — 1,4 m → **0,855 m/s**
  (přesně naměřený medián příkazu), 3 m → 1,305 m/s, proti `√(2ax)` 1,18 / 1,73;
- **kvantování** po `0,9·a·tSam` = 0,045 m/s, u rotace 0,22 rad/s (ta hodnota byla ve 25 % taktů);
- **žádné plné brzdění, když už robot zastavit nestihne** — vrací ~0,6–0,9 aktuální rychlosti
  (rotace 1° při 0,5 rad/s k cíli → 0,204 rad/s), přestřelení je tím dané;
- `T_rot` z měřené ω: každý zákmit rotace trhl dopřednou rychlostí (84 % skoků > 0,1 m/s).

Fyzikálně oprávněná část diskrétnosti je jen **držení příkazu po takt**; to je v `L`.

**Proč kmitá rotace** (a proč rozhodnutí z 2. 8. „časově optimální profil místo proporcionálního
řízení" nestačilo). Akční člen je rychlý — model ze záznamu: mrtvá doba ~0,05 s, 1. řád ~0,08 s,
zesílení ~1,1 (gyro i kola shodně). Jeden příkaz na 1° otočí robota o 0,67°, ale do dalšího taktu
se z toho projeví jen ~13 %, takže regulátor přidá další zásah a přestřelí (odezva na skok 27–31 %).
Smyčka je stabilní, ale špatně tlumená; trvalé kmitání budí **přeplánování** — s novým plánem
skočí úhel na cílový uzel mezi takty o p50 1,1°, p90 4,5° (uzly ve středech 5cm buněk, plán 16×/s).
Lineární zóna u nuly (zesílení `1/L`) je tedy **omezené zesílení jen u malých úhlů**, ne návrat
k proporcionálnímu řízení: daleko od cíle zůstává časově optimální křivka.

**Volba `L = 0,4 s`** (autor, ze simulace; testy `LatencyMotionProfileTests` ji drží). Simulace nad
skutečnými `PathPlanner`/`PathResult` s naměřeným akčním členem, poruchou terénu, šumem kurzu
a rozptylem mrkve 5 cm reprodukuje naměřené kmitání původního profilu. Výsledky:

| | původní | L = 0,2 | L = 0,3 | **L = 0,4** | L = 0,5 |
|---|---|---|---|---|---|
| FreeRun mrkev 3 m: v p50 [m/s] | 1,305 | 1,64 | 1,59 | **1,54** | 1,50 |
| změny znaménka ω [1/s] | 1,83 | 0,91 | 0,44 | **0,20** | 0,08 |
| příčná odchylka rms [cm] | 2,5 | 2,5 | 3,4 | **4,2** | 5,1 |
| mrkev 1,4 m: v p50 / změny ω | 0,855 / 2,59 | 1,07 / 1,95 | 1,03 / 1,40 | **0,99 / 1,05** | 0,96 / 0,70 |
| zatáčka 90°: odchylka [m] / změny ω | 0,51 / 1 | 0,58 / 1 | 0,57 / 0 | **0,42–0,47 / 0** | 0,36 / 0 |

Dojezd na cíl 5 m je bez přejetí od `L = 0,2`; `L = 0,1` přejede o 8 cm a `L ≤ 0,15` kmitá
v zatáčce víc než původní profil. Naměřené zpoždění je ~0,2–0,25 s; rezerva do 0,4 s je na
zpoždění fúze, které simulace nemodeluje (regulátor v ní vidí přesný stav).

⚠️ **Na zařízení neběželo.** Ověřit A/B jízdou (`motionprofile=trapezoid` proti výchozímu) nad
`ARBot.Analyze drive`: změny znaménka ω, skoky `|dv|`, rychlost a příčná odchylka. Rampu motorové
jednotky 0,5 m/s² simulace převzala z konfigurace, neměřila ji.

---

## Držené zastavení (`StopHold`, od 13. 9. 2026)

Smyčka má kromě regulátoru druhý, **nezávislý** vstup: *smí se vůbec jet?* Získá se
`controlLoop.StopRequest("důvod")`, drží se, dokud se token neuvolní (`Dispose`), a **robot stojí,
dokud drží kdokoli** — držitelů může být víc a každý mluví jen za sebe.

```csharp
using (var hold = controlLoop.StopRequest("restart kamer"))
{
    while (!hold.IsStopped) { /* čekat, s VLASTNÍM timeoutem */ }
    // ... riskantní operace ...
}   // robot se rozjede, až pustí všichni
```

**Proč to není `Regulator = null`:** ta vlastnost nese „kam jet" i „smím jet" najednou, takže
kdokoli další, kdo chce robota dočasně podržet, se o ni pere s vyšší smyčkou. Hold to rozděluje —
vyšší smyčky nastavují regulátor dál a o holdu nevědí.

Chování ve smyčce: dopředná rychlost jde **rampou** `−MaxAcceleration·dt` (tedy stejně jako
u zastaralé dráhy — brzdit v zatáčce po poslední trase je lepší než pustit řízení), rotace se
nuluje teprve, až robot **skutečně stojí**. Nouzové zastavení zůstává vedle a je tvrdé.

⚠️ **`IsStopped` je měřené stání, a neznámý stav motorů je `false`, ne `true`.** Kdo čeká, aby směl
udělat něco riskantního, nesmí dostat „stojí" od senzoru, který mlčí — proto si volající **musí
nést vlastní timeout** (bez připojených motorů by čekal navždy).

⚠️ **Do „neznámo" patří i fail-rámec driveru, a do 15. 9. 2026 nepatřil** (nález auditu).
`SDC2160Ex` po chybě portu vyrábí každých 500 ms náhradní rámec se samými nulami a
`IsEmergencyStop = true`; ty nuly ale **nikdo neměřil** — je to fail-safe pro řídicí smyčku, ne
měření. `StopHold.NoteMotorState` je bral jako měřené stání, takže odpojený motorový UART hlásil
„robot stojí" právě ve chvíli, kdy o robotu nevíme nic — a `CameraRecoverySupervisor` na tom čeká,
než sáhne na kamery. Rozlišuje to `IMotorState.HasMeasurement`. Je to zrádnější případ než mlčení:
rámec **dorazí**, takže vypadá jako měření.

⚠️ **Zastavení smyčky teď taky posílá motorům nulu** (`ControlLoop.Stop()`, od 15. 9. 2026).
Do té doby `Drive(0,0)` nebyl **nikde** kromě konstruktoru driveru, takže po SIGTERM, `/stop`,
`/poweroff` i po přestavbě runtime při volbě mise zůstala poslední rychlost v motorové jednotce
a robota srazil až její vlastní 500ms watchdog — rampou, ne tvrdou nulou. Dokumentace přitom
tvrdila opak (`headless.md`, `CrashLog`).

Do záznamu jde příznak `DriveCommandMsg.Held` (**verze 3**), důvody do `Trace` při prvním držení
a posledním uvolnění — bez obojího by v záznamu byly nuly bez vysvětlení. Rozhodnutí a další kroky:
[plan-drive-hold.md](plan-drive-hold.md).

## Analýza odchylky od trasy vs. vzdálenost cílového bodu `L_d`

`L_d` (vzdálenost cílového bodu = „lookahead") je jediný ladicí parametr sledování. Táhnou ho
dva protichůdné efekty:

**Efekt A — seříznutí zatáčky (ustálený, geometrický).** Aim-ahead trajektorie je rovnější než
oblouk trasy `R`; odchylka ≈ sagitta tětivy délky `L_d`:

```
e_A ≈ L_d² / (8R)
```

Roste s `L_d²`, horší v ostrých rozích. **Směr: robot se od waypointu vzdaluje** (zatáčí dřív,
projede rovněji) ⇒ ukusuje z tolerance — proto rezerva na `ε`.

**Efekt B — stabilita (přechodový, dynamický).** Malé `L_d` = vysoký efektivní gain ⇒ při
`Ts = 100 ms`, rychlostním limitu `ω` a zpoždění EKF hrozí kmitání. Spodní mez
`L_d ≳ (2–3)·v·Ts`.

### Řešení: `L_d` úměrné rychlosti
`v` klesá právě tam, kde je `R` malé (ostré rohy jedeme pomalu), takže **`L_d = τ_look·v`**
srovná obě meze naráz:
- Stabilita: `L_d/(v·Ts) = τ_look/Ts` — nezávislé na rychlosti. Pro `τ_look = 3·Ts = 0,3 s`
  je lookahead vždy 3 řídicí kroky.
- Seříznutí: v ostrém rohu je `v` (a tím `L_d`) malé ⇒ `e_A` malé.

Pro `τ_look = 0,3 s`, `ε = 0,1 m` a **tutéž sadu parametrů jako tabulka oblouk vs. klotoida**
(`v_max = 0,8 m/s`, `ω_max = π/6`; zrychlení do `e_A` nevstupuje). Tabulka se na aktuální
nastavení záměrně nepřepisuje, vzorec pro nejhorší případ je pod ní:

| θ | R [m] | v [m/s] | L_d [m] | e_A |
|---|---|---|---|---|
| 90° | 0,24 | 0,13 (ω-limit) | 0,038 | 0,8 mm |
| 60° | 0,65 | 0,34 | 0,102 | 2,0 mm |
| ~40° | 1,53 | 0,80 (v_max) | 0,240 | **4,7 mm** ← nejhorší |
| 30° | 2,83 | 0,80 (v_max) | 0,240 | 2,5 mm |
| rovinka | ∞ | 0,80 | 0,240 | 0 |

**Odchylka ≈ 1–5 mm (1–5 % z `ε`) v celém rozsahu rychlostí.** Nejhůř kolem θ≈40°, kde `v`
dosedne na `v_max` — stejný režim jako nejhorší případ oblouk-vs-klotoida (oba efekty míří
stejným směrem, robot dál od waypointu, a sčítají se).

**Přepočet pro jiné parametry:** v nejhorším případě (`R* = v_max/ω_max`, `L_d = τ_look·v_max`)

```
e_A,max = τ_look² · v_max · ω_max / 8
```

tedy roste **lineárně se stropem rychlosti**: 4,7 mm při 0,8 m/s, 7,1 mm při 1,2 m/s a 10,0 mm
při 1,7 m/s. ⚠️ Při `maxspeed=1.7` (provozní profil k 25. 9. 2026) dává součet s obloukem
(1,7 mm) ~11,7 mm, tedy **o málo víc než rezerva `PathEpsilonMargin` = 10 mm** níže. Proti
`ε = 100 mm` je to pořád zanedbatelné, ale rezerva „~1 cm" tím přestává být konzervativní.

**Přechod (návrat na trasu):** po vychýlení `e₀` návrat přes ~`2–3·L_d`; pro `τ_look ≥ 0,3 s`
přetlumeno (bez překmitu). Při `v_max`: `L_d = 0,24 m` → návrat ~0,5–0,7 m.

### Důsledky pro implementaci
- **Rezerva na `ε`:** `oblouk (~5 mm) + seříznutí e_A (~1–5 mm)` ⇒ rezervovat **~1 cm** z `ε`,
  tj. plánovat fillety na `δ = ε − ~10 mm` (konzervativně).
- **Zákon lookahead:** `L_d = τ_look·v`, `τ_look ≈ 3·Ts`, se spodním floorem (~`2·v·Ts`, aby
  v klidu `L_d` nespadlo na 0). `τ_look` v `Profile`.
- **Validace** (record/replay + selftest): měřit max příčnou odchylku (pod tabulku), vzdálenost
  průjezdu waypointem (≤ `ε`), počet změn znaménka `ω` (detektor kmitání). Sweep
  `τ_look ∈ {0,2; 0,3; 0,5 s}`.

---

## Plán realizace (fáze)

1. **Narovnání `Control` na jeden waypoint** + XML dokumentace dnešního chování; zrušit
   `MaxWayPoints`/pole. Obě staré implementace zůstávají, testy zelené.
2. **`IMotionProfile`** — vytáhnout kinematiku (`Speed2Dist`, `Dist2Speed`, `Rot2RotSpeed`,
   `SpeedLimit`); `TrapezoidMotionProfile` s paritou vůči `Regulator`.
3. **`IPathPlanner.Plan` + `PathResult`** — geometrie rohů + zpětná brzdná obálka; unit testy
   vč. příkladu 2 m + 10 cm.
4. **`PathResult.Control`** — lokalizace + lookahead + zásah; simulační testy (v `ε`, konec ~0,
   nekmitání).
5. **Integrace** `ControlLoop` (volatile `IRegulator` v `ControlLoop.Regulator`, atomická výměna, watchdog
   `PathControlTimeOut`) + `Profile`; record/replay + selftest.
6. **Dokumentace + DevLog** (tento dokument, `decisions.md`, odkaz z `CLAUDE.md`).

## Převod ω → `dif` a znaménko rotace (prokázáno jízdou 21. 9. 2026)

[`ControlLoop.OnTick`](../Src/ARBot.Common/Runtime/ControlLoop.cs) předává výstup regulátoru motorům
jako `motor.Drive(forvard, dif)`, kde

```
dif = rotationSpeed * Rozchod / 2        // rotationSpeed [rad/s], matematicky (+CCW)
```

**Půlka tam patří**, protože `dif` je **offset na kolo**, ne rozdíl rychlostí kol: driver ho k jednomu
kolu přičte a od druhého odečte, takže `vR − vL = ω·Rozchod = 2·dif`. Shodují se na tom tři nezávislé
zdroje — předchozí generace robotu (`Drive(ReqSpeed, ReqRotationSpeed * Rozchod / 2)`),
[`TrapezoidMotionProfile`](../Src/ARBot.Common/Regulators/TrapezoidMotionProfile.cs) (používá
`rozchod2 = rozchod/2` jako rameno pro převod ω ↔ rychlost kola) a MicroBasic skript v
[`SDC2160Ex`](../Src/ARBot.HAL/Devices/MotorDriver/SDC2160Ex.cs)
(`motor1 = −(curSpeed+curRotSpeed)`, `motor2 = curSpeed−curRotSpeed`). Bez půlky robot zatáčel
**dvakrát rychleji, než regulátor chtěl** — opraveno 2026-08-12, hlídá test
`RotationSpeed_ToDif_IsHalfWheelBase`. `ControlLoop` je jediné místo v repu, kde se ω na `dif` převádí.

### ✅ Vyřešeno 2026-08-14: rychlost uzamčená vazbou na dobu rotace

**Robot jel ~0,1 m/s, i když plán i `PathPlanner` povolovaly 1,2 m/s.** Změřeno v běžící aplikaci
(diagnostika `LocalNavigator` → Debug output); occupancy grid i obě plánovací vrstvy jsou přitom
v pořádku a nic nesrážejí:

```
plan:      v=1,20 m/s  VClear=1,20 VBrake=1,20 freeAhead=5,3 m
draha:     vLimit[0]=1,20 m/s  delka=6,0 m  nejostrejsiRoh=0°
regulator: vCmd=0,95 -> v=0,05 m/s  beta=-11,9° Trot=0,786 s lookahead=0,15 m
```

Rychlost sráží [`TrapezoidMotionProfile.SpeedLimit`](../Src/ARBot.Common/Regulators/TrapezoidMotionProfile.cs):

```
v ≤ d / (stability · T_rot)          stability = 4
d = max(LookaheadMin, LookaheadTime · v) = max(0,15; 0,3·v)
```

Dosazeno: `0,15 / (4 · 0,786) = 0,048 m/s` — sedí na setinu.

**Proč je to západka:** `d` se počítá z **aktuální** rychlosti, takže omezovač závisí na vlastním
výstupu. Dokud je robot pomalý, `d` leží na podlaze `LookaheadMin` = 0,15 m a strop zůstává nízký —
soustava se z toho stavu sama nedostane. Aby při `T_rot = 0,786 s` vyšlo 1,2 m/s, musel by být
lookahead **3,8 m**.

Druhý faktor: `MaxAllowedRotationSpeed = π/6`, tedy jen **30°/s** — proto trvá dorovnání pouhých
12° celých 0,79 s.

Odhad dopadu jednotlivých zásahů (samostatně, při `T_rot` = 0,79 s):

| změna | výsledný strop |
|---|---|
| `stability` 4 → 1 | 0,19 m/s |
| lookahead z **řízené** rychlosti místo měřené (rozbije západku) | 0,09 m/s |
| obojí | 0,36 m/s |
| + `MaxAllowedRotationSpeed` π/6 → π/2 (`T_rot` klesne ~3×) | ~1,1 m/s |

#### Oprava: cíl řízení je UZEL DRÁHY, ne virtuální bod

Robot se natáčí na **nejbližší uzel dráhy před sebou** a do **téže** vzdálenosti se váže dopředná
rychlost. Směr i vzdálenost tedy pocházejí z jednoho bodu — jsou to dvě strany téhož: *mířím tam
a tam se musím stihnout natočit*.

Dřív se mířilo na **virtuální bod na ideální trase** ve vzdálenosti `L_d = max(LookaheadMin,
LookaheadTime·v)`. Ten sice drží menší boční odchylku, ale:

- `L_d` se počítá z **aktuální** rychlosti → omezovač závisel na vlastním výstupu → **západka**
  (nízká rychlost → `L_d` na podlaze 0,15 m → nízký strop → nízká rychlost);
- a hlavně: zkrácením dohledu se uměle blokuje rychlost, i když geometrie dráhy nic takového nežádá.

**Přesnost průjezdu se tedy řídí hustotou waypointů** (a jejich `MaxPositionError`), ne umělým
zkrácením dohledu. Kde je potřeba projet přesně, nasází lokální plánovač uzly blízko sebe — a protože
se dráha přeplánovává každý snímek z *aktuální* pózy robota, boční odchylka se průběžně vynuluje sama.

**Uzel blíž než `L_d` se přeskakuje.** Bez toho by to nefungovalo ze dvou důvodů: směr k bodu, na
kterém robot prakticky stojí, je špatně podmíněný (azimut poskakuje o desítky stupňů), a vzdálenost
k němu jde k nule → `SpeedLimit` by robota zastavil na **každém** uzlu. `L_d` tady tedy neurčuje cíl,
jen práh „tenhle uzel už mám za sebou".

**Proč ne zbývající délka celé dráhy:** na dojezd už je brzdná obálka o krok dřív (`vCmd` = minimum
přes uzly z `Dist2Speed`) — byla by to duplicita. `SpeedLimit` neřeší dojezd, ale geometrii řízení.

*(Zajímavost: `distToNext` se v `Control` počítalo už předtím a nikde se nepoužívalo — původní návrh
nejspíš mířil sem a napojení na virtuální bod byla odbočka.)*

Hlídají dva testy (`PathControllerTests`), oba ověřené tak, že bez opravy padají:

| test | bez opravy |
|---|---|
| `Straight_ReachesFullSpeed` (rovinka 20 m, s odchylkou kurzu i bez ní) | rozjel se jen na **0,19 z 0,80 m/s** |
| `ManyCollinearWaypoints_DoesNotStallAtEach` (uzel po 1 m) | bez přeskakování **0,62 z 0,80 m/s** + padají i rohové testy |

Původní varianta je ponechaná zakomentovaná do ověření na HW (viz CLAUDE.md). ✅ **Ověřeno na
zařízení 18. 9. 2026** (`records/test/20260918-155329.rec`, jízda s opraveným kurzem): příkazovaná
rychlost p50 **1,0 m/s** při stropu `maxspeed=1` v provozním profilu, tedy robot jede na povoleném
stropu a západka se nevrací (`ARBot.Analyze localplan`, `envelope`). Venku 7. 9. to potvrdit nešlo,
protože robota brzdil jiný omezovač (odstup od překážky, viz
[occupancy-and-local-planning.md](occupancy-and-local-planning.md)). Registr:
[Robot jel 0,1 m/s, i když bylo povoleno 1,2 m/s](ukoly.md#lp-regulator-zapadka-lookahead), uzavřeno
21. 9. 2026; zakomentovanou původní variantu je tím možné odstranit.

#### Otevřené úkoly (→ registr)

Stav a data vede [registr úkolů](ukoly.md); tady je jen seznam, co se téhle oblasti týká.

- **[Reflex proti překlopení při najetí zadního kola na hrbol](ukoly.md#lp-reflex-klopeni-zadni-kolo)** —
  ráz přední nápravy ve VN100 ohlašuje o `rozvor / v` později klopení od zadního pasivního kola;
  smyčka si naplánuje okno (2–3 takty, jede na 100 ms) a v něm drží dolní mez příkazu (`k = 0`
  nebrzdit, `k = 1` přidat). Protějšek `StopHold`, vedle regulátoru; nouzové a držené zastavení
  vyhrávají vždy. Zatím úvaha, rozhodne měření ze záznamů Robotouru.
- **[Regulátor sledování dráhy z waypointů](ukoly.md#lp-regulator-sledovani-drahy)** —
  `MaxAllowedRotationSpeed = π/6` (30°/s) je nízké: po opravě už rychlost nezamyká, ale zůstává
  mezí toho, jak rychle se robot srovná na cílový uzel, a jestli robot mechanicky unese víc, se musí
  potvrdit na zařízení — „maximální **dovolená**" není technická mez. Souvisí s tím i `LookaheadMin`
  (0,15 m), který teď funguje jako práh přeskoku uzlu: příliš malý = míří se na uzly těsně před
  robotem (neklidný azimut), příliš velký = přeskakují se i rohy, které se měly projet.
- **[Pohled v aplikaci s rozborem limitů jízdy pro aktuální nastavení](ukoly.md#nast-limity-jizdy-view)** —
  tabulky oblouk vs. klotoida a lookahead výše jsou pro pevnou sadu parametrů; aktuální limity
  (nejhorší úhel, chyba proti rezervě `PathEpsilonMargin`) má spočítat pohled z účinné konfigurace.
- (bez tématu v registru) **`beta = −11,9°` na rovné 6m dráze** je samo o sobě dost. Může jít o důsledek plazení (robot se
  nestihl srovnat) — po rozjezdu bude vidět, jestli odchylka zmizí, nebo je to samostatná chyba
  ve sledování dráhy.

### Znaménko rotace: prokázáno jízdou (uzavřeno 21. 9. 2026)

Stav a data vede [registr úkolů](ukoly.md); tady je jen rozbor, proč se to dalo uzavřít bez
samostatného měření.

- **[Robot by zatáčel dvakrát rychleji, než regulátor chce](ukoly.md#lp-omega-dif-faktor-a-znamenko)** —
  znaménko je jiná otázka než faktor a z kódu se rozhodnout nedá. **Uzavřeno rozhodnutím autora
  21. 9. 2026 bez zkoušky `+ω` ve stoje:** robot od 7. 9. 2026 opakovaně jezdí venku po dráze
  (FreeRun 7. a 12. 9., Track 12. a 14. 9., Robotour 19. 9.) a sleduje ji — s otočeným znaménkem by
  podle rozboru níže zatáčel od dráhy místo k ní a regulátor by divergoval, což se neděje. Jízda je
  tedy silnější důkaz než plánovaná zkouška. Text níže zůstává jako záznam, proč se ta otázka vůbec
  kladla.

  Papírová nesrovnalost:

  - `rotationSpeed` je matematické, **+CCW = vlevo**;
  - `IMotorControl.Drive` dokumentuje `difSpeed > 0` jako **pravé** otáčení;
  - `SDC2160Ex.Drive` navíc posílá `!VAR 4 −CalcSpeed(difSpeed)`, tedy do řadiče jde `−dif`, přičemž
    `VAR 4` je ve skriptu dokumentovaná jako „+ = matematický smysl";
  - skript pak počítá `motor1 = −(curSpeed+curRotSpeed)`, `motor2 = curSpeed−curRotSpeed`, takže výsledek
    závisí i na tom, **které kolo je motor 1** a jak jsou motory namontované (proto ta asymetrická
    negace).

  Složením těch čtyř míst může znaménko vyjít správně i obráceně; předchozí generace jela s
  `+ω·Rozchod/2` **bez explicitního přehození** a fungovala, což mluví pro to, že to celé vychází.
  **Autorův odhad: komentář `dif>0 = vpravo` je správný a nesrovnalost je jen zdánlivá.**

  **Původně plánovaná zkouška na robotu** (jedna, rozhodne obojí; první bod nahradila jízda,
  druhý zůstává užitečný jako kontrola fúze, kdyby se někdy měnil driver motorů nebo montáž):

  1. Zadat malé konstantní `+ω` (např. 0,3 rad/s) při nulové dopředné rychlosti a sledovat, **kam se
     robot otočí**. Vlevo (CCW) = řetěz je konzistentní, nechat být. Vpravo = někde v kompozici je
     přehození; opravit **na jednom místě** a zdůvodnit v [decisions.md](decisions.md).
  2. Týmž pokusem porovnat **odometrické ω** (`Odo/rate` = `(vR − vL)/rozchod`, viz
     [ekf-fusion.md](ekf-fusion.md)) proti gyroskopu (`IMUState.AngularVelocity.Z`). Musí mít **stejné
     znaménko** — jinak je fúze proti sobě váží a kurz se rozjede; pojistka je
     `FusionConfig.OdoOmegaSign`.

  *Proč to nespravovat „naslepo": je to příkazová cesta. Otočené znaménko rotace znamená, že robot
  zatáčí od dráhy místo k ní — regulátor pak divergovaně kmitá a při nešťastné konstelaci ujede z cesty.
  Hádat tady je dražší než změřit.*
