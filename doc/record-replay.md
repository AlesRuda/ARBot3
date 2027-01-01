# Record / Replay pipeline, runtime a vize

Zaznamenání běhu robota (senzorická měření, řídicí požadavky, mezivýsledky), jeho pozdější
přehrání a (výhledově) přepočet pro porovnání. Aplikace `ARBot` běží v jednom z režimů:
**Run** (reálné řízení + záznam), **View** (zobrazení záznamu), a **Simulate** (přepočet nad
záznamem) — **Simulate je zatím odložen** (viz §„Odložený Simulate").

> Dokument je návrhová reference pro implementaci. Konceptuální model je v §„Model za běhu";
> konkrétní API, rozhodnutí a pořadí kroků v §„Implementační kontrakt"; co existuje vs. co vznikne
> v §„Stav implementace".

## Rozsah teď: Run + View

| | Kořenový zdroj | Zpracování | Motory | Záznam | Nástroje |
|---|---|---|---|---|---|
| **Run** | reálné senzory (`ARBotHW`) | vize + fúze + řízení | reálné `Drive` | best-effort (per-typ drop) | volitelně |
| **View** | soubor | ne (jen přehrání/seek) | ne | ne | ano (prohlížení + navigace) |

Životní cyklus: `Start(Mode)` / `Stop()`, bez živého přepínání (stop → start jiného/stejného).

## Model za běhu

### Jeden `Stream` (singleton, fan-out bez fronty)

`ARBotRuntime.Current.Stream` (`MessageSource`) je jediný veřejný proud. Sám **nemá frontu** —
rozbočovač: při každé zprávě zavolá `Post` na každého odběratele. Teče na něj **sjednocení
surových ∪ odvozených** zpráv.

- **Odběratel** = `IMessageSink` (typicky `MessageTarget` s **vlastní frontou + vláknem**),
  připojený `Stream.Connect(...)`: `RecordingTarget`, UI dokumenty, síťová telemetrie.
- Fronta je v každém odběrateli → pomalý odběratel nebrzdí ostatní ani producenta.
- **Pravidlo:** `Stream.Emit` běží na vlákně producenta → odběratelé musí být **neblokující**
  (drop). Bezztrátový (blokující) odběr jen offline.

### Před `Stream`em: zdroj → router → zpracování

- **Role zprávy:** *primární* = senzorová měření (potomci `SensorStateBase`) + externí příkazy;
  nesou marker **`IPrimaryMessage`**. *Odvozené* = vše ostatní (`RobotStateMsg`, `Blob`,
  `DriveCommandMsg`, diagnostika).
- **Router:** primární zprávu pošle **do zpracování i na `Stream`** (surový passthrough, aby ho
  záznam/UI viděly); odvozenou zprávu **ze souboru** pošle jen na `Stream` (míjí zpracování).
  V Run senzory produkují jen primární.

### Zpracování = paralelní stupně, dva druhy uzlů

Stupně běží nezávisle a **paralelně** (každý vlastní fronta+vlákno), propojené explicitně.

- **Reaktivní** (řízené příchozí zprávou; `MessageProcessor.Consume` + type-switch):
  - **Vize** (`CameraFrame` → `Blob` sjízdnosti; výhledově i pose měření do fúze).
  - **Fúze** (`IMeasurement` → `AsyncFusionEngine.Enqueue`). Jen **agreguje a udržuje
    dotazovatelný odhad** (`GetStateAt(t)` predikuje dopředu). **Netikuje, neemituje, nevydává řízení.**
    Vstup dnes ze `SensorStateBase` přes mapper; výhledově i **lokalizace srovnáním obrazu s mapou**.
- **Periodické** (řízené schedulerem nad `IClock`, ne zprávou):
  - **Řídicí smyčka** (perioda `Profile.Ts`): bere **nejaktuálnější informace** — `engine.GetStateAt(t_k)`
    (predikce k času tiku; funguje i při výpadku měření → dead-reckoning / bezpečné zastavení).
    Spočítá `RegulatorResult`, zavolá `motor.Drive(...)`, emituje `RobotStateMsg` (vzorek v `t_k`)
    a `DriveCommandMsg`.

**Paralelismus fúze × řízení je bezpečný**, protože `AsyncFusionEngine` bude **thread-safe**
(interní zámek). Fúze (`Enqueue`, reaktivní vlákno) i řízení (`GetStateAt`, vlákno scheduleru)
sdílejí engine bez datového závodu. Žádná umělá serializace není potřeba.

### Scheduler nad `IClock`

Periodické uzly pohání scheduler vázaný na `IClock`. **V Run:** `SystemClock` + reálný časovač
→ `scheduler.PumpDue(clock.Now)`. Mřížka `Ts = Profile.Ts`, kotvená k času `Start` (`t0`), ticky
`t0 + k·Ts`. (Pumpování virtuálním časem z `FileMessageSource` je věc odloženého Simulate.)

### Motory

Řídicí smyčka je nezávislá na režimu — vždy volá `motor.Drive(...)`. Injektuje se jiná
`IMotorControl`: **Run** = reálný driver (`SDC2160Ex`), (**Simulate** = `DummyMotors`), **View**
= smyčka neběží. Mapování `forvard = RegulatorResult.Speed`, `dif = RegulatorResult.RotationSpeed
* Profile.Rozchod` (`dif>0` = vpravo).

### Záznam = best-effort (řídicí smyčka má přednost)

V Run je priorita řídicí smyčka; záznam ji nesmí zdržet a je postradatelný. `RecordingTarget`
zahazuje při nestíhání podle **per-typ retence** (sémantika `MessageQueue`): typ bez konfigurace /
limit 0 → hned zahozen; větší limit → přežije déle. **Drop se děje v `Post`** (na vlákně producenta),
ne v `Consume` — jinak by fronta blokovala `Stream.Emit`. **Bloby dostanou nízký limit → zahazují se
první.** Per-typ limity plní runtime (config). Bezztrátový (`Block`) jen offline.

### Je vidět, jestli a kam se nahrává; záznam přežije výpadek napájení (od 6. 10. 2026)

Po jízdě 17. 9. 2026 se nenašel žádný `.rec` a v terénu nebylo poznat, jestli se běh nahrává
(`prov-zaznam-nevidet-ze-nebezi`). Hláška „beh se zaznamenava do …" se tiskla **před** drátováním
runtime, tedy jen do journalu a jako **záměr** — 17. 9. v journalu byla, soubor nikdy nevznikl.
Od 6. 10. 2026:
- **Výsledek, ne záměr:** `WireRun` hlásí do Trace až po založení souboru „ZAZNAM: beh se nahrava
  do …", jinak „ZAZNAM: BEZ ZAZNAMU - důvod" (`record=false`, `record=` nenastavené, čeká se na
  volbu mise) nebo „ZAZNAM: SELHAL - …". Most do záznamu už v tu chvíli stojí, takže hláška je
  **i v samotném `.rec`**. Soubor, který nejde založit, robota nezastaví (dřív by výjimka shodila
  `Start`) — chybějící záznam je horší diagnostika, nespuštěný robot horší výsledek.
- **`ARBotRuntime.RecordPath`** se plní i v Run (dřív jen ve View), vedle něj `NoRecordReason`,
  `RecordFailed` a `RecordBytes`.
- **Stránka náhledu** má v hlavičce „záznam: cesta (N MB)" — **rostoucí** velikost je důkaz, že
  zápis běží — nebo oranžově „BEZ ZÁZNAMU — důvod", při poruše červeně „ZÁZNAM SELHAL".
- **`fsync`:** hned po založení souboru (data i index) a pak nejvýš jednou za
  `RecordSyncInterval` (5 s) a při zastavení. `RecordingTarget` předtím dělal jen spravovaný
  `Flush()` do stránkové cache a kořen na zařízení má `commit=120`, takže výpadek napájení mohl
  spolknout až 2 minuty. Častěji ne: `OnFlush` se volá po každé dávce a záznam teče až ~19 MB/s.
- **Průběžný `fsync` běží od 1. 1. 2027 mimo vlákno zápisu.** V jízdě 31. 12. 2026 (109 GB) trval od
  ~28 GB až 2,9 s a na vlákně zápisu tím každých 5 s zastavil záznam: pool osmi kopií snímků došel
  a 26–28 % snímků chybí (`prov-zaznam-vynechava-snimky`; ostatní zprávy čekají ve frontě a nechybí).
  Pool má teď 64 kopií (~100 MB) a zahozený snímek se hlásí do `Trace` („zapis nestiha“). ⚠️ Na
  zařízení neběželo. Seká-li se ve videu obraz a mapa jede dál, hledej mezery kamer v indexu.

### Dva časy: `T_in` (pořízení) a `T_out` (příchod)

Kvůli budoucí věrné reprodukci (a protože latence zpracování ovlivňuje, co řídicí smyčka „viděla":
měření pořízené v `T_in` se na stavu projeví až v `T_out`, kdy doběhne zpracování — u řetězce
vize → lokální mapa → řízení je latence proměnná), **každá zaznamenaná zpráva nese oba časy:**

- **`T_in`** = `Message`/`SensorStateBase.TimeStamp` (pořízení; už existuje).
- **`T_out`** = čas příchodu na `Stream` (stampuje `RecordingTarget`); ukládá se do indexu jako
  **`ArrivalTicks`**.

Teď se `T_out` jen **zaznamenává** (levné). Věrný, `T_out`-řízený replay a fúze aplikující po `T_in`
(out-of-sequence) je součást odloženého Simulate.

## View — navigace v záznamu (index-aware seek)

Jedna globální timeline; nástroj ukazuje seznam/pozici z indexu. Dokumenty o indexu nic neví, jen
sledují `Stream`. Index (`MessageIndex`, sidecar `*.idx`) nese `Seq`, `CaptureTicks` (`T_in`),
**`ArrivalTicks` (`T_out`)**, `MsgName`, **`Name`** (z `INamedMessage`), `Offset`, `Length`.

`FileMessageSource` (stavový automat: **Playing** / **Paused**):
- **Play:** kurzor jde sekvenčně, emituje zprávu za zprávou (časovaně / co nejrychleji).
- **SeekTo(pozice)** (jen v Paused): rekonstrukce stavu — **zpětný průchod indexem od kurzoru**,
  sbírá první výskyt (= poslední ≤ pozice) pro každou dosud neviděnou `(MsgName, Name)`; končí,
  když má všechny klíče (množina je z indexu známá), nebo dojde na začátek. Nalezené `(Offset,
  Length)` přečte **náhodně** (samostatný čtenář rámce z `Offset`, ne bufferovaný sekvenční reader)
  a emituje na `Stream`. Klíč začínající až za kurzorem se nenajde (správně).

Příklad: `Blob X`@80,100; `IMU`@81,85,91,95,101; seek na 90 → `Blob X`@80 + `IMU`@85.

**Umístění panelu v UI:** `ReplayNavTool` se dokuje do **téhož doku jako Debug output** (spodní panel),
ne mezi dokumenty — je to nástroj, který má být vidět *současně* s obrazovými dokumenty, ne místo nich
(jako záložka mezi dokumenty by je při seeku zakrýval). Když Debug output v hlavním okně není (zavřený,
připnutý do auto-hide proužku, vytažený do plovoucího okna), panel se nadokuje dolů samostatně —
stejnou cestou jako `ReopenTool(..., Alignment.Bottom)`. Panel drží `MainWindowViewModel._replayNav`;
při otevření dalšího záznamu se starý (navázaný na už zavřený `FileMessageSource`) zahodí a vytvoří nový.

## Poškozený záznam: index se opraví ze samotných dat (3. 9. 2026)

**Nález:** robotu došla baterie uprostřed záznamu (2. 9. 2026, `20260902-225830` a `20260902-230138`).
Data (`.rec`) přežila celá až na **useknutý poslední snímek**, ale sidecar `.idx` ne: u jednoho
končil uprostřed položky, u druhého obsahoval **položky ukazující za konec dat** (zápis přes page
cache při výpadku napájení — index se na disk dostal dál než data). `MessageIndex.Read` na tom
padal `EndOfStreamException` a **View záznam vůbec neotevřel**, přitom bylo použitelných 99 % dat.

**Princip:** index je jen odvozenina dat. Každý rámec začíná hlavičkou `"Jméno:délka:verze"`
(`MessageWriter`), takže ho jde ze skenu dat postavit znovu. `MessageIndex.Load`:

1. přečte sidecar **tolerantně** (nekompletní poslední položka se zahodí, ne výjimka),
2. **ověří ho proti datům** — položky musí navazovat od nuly a ležet v souboru; od první
   nesouhlasící se zbytek zahodí,
3. co chybí (ocas indexu, nebo celý index, když sidecar není), **doplní skenem rámců** —
   deserializuje zprávu kvůli `T_in` a jménu; neznámý typ dostane čas 0, položka se ale založí,
4. useknutý rámec na konci ohlásí jako ztracené bajty.

Jediné, co sken nezná, je `T_out` (`ArrivalTicks`) — u doplněných položek se nahradí `T_in`
(resp. posledním známým `T_in` u zpráv bez času pořízení), takže telemetrie ukáže u těch řádků
nulové zpoždění v pipeline. `IndexLoadReport` říká, co se stalo (`Damaged`, počty, `ToString()`).

**Kde se to používá:** `ARBotRuntime.WireView` (View otevře i poškozený záznam a hlásí to do
`Trace`; `ARBotRuntime.IndexReport`), `ARBot.Analyze` (`RecordFile`, vypíše `!! POSKOZENY ZAZNAM…`
na stderr). Obojí přes `MessageIndex.LoadFile`, který **opravený sidecar zapíše na disk** a
původní přejmenuje na `.idx.bad`, takže se skenuje jen jednou.

Výsledek na těch dvou záznamech: `225830` — 4 816 zpráv zachráněno, 4 517 položek indexu bez dat
zahozeno (data se na disk už nedostala), 167 kB useknutého snímku; `230138` — 6 987 zpráv, z toho
1 409 doplněno skenem (index zaostal za daty), 2 kB useknutého snímku. Testy:
`MessageIndexRepairTests` (useknutý index, index za koncem dat + nuly, bez sidecaru, smetí místo
hlavičky, oprava na disku).

## Export do GPX (od 24. 9. 2026)

**File → Export GPX** (aktivní jen ve View) uloží otevřený záznam do GPX 1.1. Podnabídka volí,
**jak oddělit GPS a fúzi** (od 24. 9. 2026 — řada prohlížečů GPX ukáže jen první stopu souboru,
nebo obě slije do jedné čáry):

| položka | výsledek |
|---|---|
| GPS i fúze v jednom souboru… | jeden soubor, dvě `<trk>` (dosavadní chování) |
| GPS a fúze do dvou souborů… | ze zvoleného názvu `X.gpx` vzniknou `X-gps.gpx` a `X-fuze.gpx` |
| Jen GPS… | jen stopa GPS |
| Jen fúze (EKF)… | jen stopa fúze |

Volbu nese `GpxExportOptions.Tracks`. Pro dva soubory se záznam čte **jednou**
(`GpxExport.ReadMessages`) a `Build` se zavolá pro každou stopu, takže oba soubory mají tentýž
posun UTC. Dialog nabídne `<záznam>.gpx` (u jedné stopy `-gps` / `-fuze`) vedle záznamu. Čte se **celý záznam** vlastním read-only streamem jako sken
telemetrie, takže se to přehrávání nedotkne a na pozici přehrávání nezáleží. Co se uložilo, jde do
`Trace` a panel *Debug output* se otevře. Jádro je `ARBot.Common/Export/GpxExport.cs`, testy
`GpxExportTest`.

- **Stopa „GPS“** jsou surové `GPSState`, jen platné fixy (`IsFixed`), s `<ele>`, `<sat>` a `<hdop>`.
  Radiány se převádějí na stupně až tady na okraji.
- **Stopa „Fúze“** je `RobotStateMsg` z lokálního ENU převedená přes **počátek mapy ze záznamu**
  (`MapMsg.BuildOrigin()`). Je to tatáž definice jako `ARBotRuntime.BuildOriginFromMap` a sdílí ji
  i World pohled. Ve View runtime mapu nenačítá, takže `MapMsg` je jediný zdroj počátku. **Bez
  mapy v záznamu se stopa vynechá** a hlášení řekne proč. Počátek dopočítaný z GPS (nouzová
  varianta World pohledu) by stopu rozskákal o šum fixu. Póza je proředěná na 10 Hz.
- **Mezera nad 2 s** (výpadek fixu, pauza) začne nový `<trkseg>`.
- **Čas je UTC odvozený z GPS.** Razítka záznamu jsou místní čas stroje, který nahrával
  (`TimeBase`), bez zóny, a Pi může běžet v jiné zóně než PC s exportem. `FixTime` je UTC čas
  dne. Posun je rozdíl zaokrouhlený na 15 min, na kterém se shodne většina fixů. ⚠️ **Do
  `GPSState` verze 2 (záznamy do 27. 9. 2026) dával u-blox do `FixTime` ITOW složený špatně**
  (i „9 dní"), takže posun vycházel −07:45 místo +02:00 a vyexportované stopy měly čas o hodiny
  vedle (`Kolo3b.gpx` 21:40Z u odpoledního kola). Čte se proto přes `GPSState.UtcTimeOfDay()`,
  která starší záznamy přepočte (`hw-gps-fixtime-rozbity`). Bez GPS času (virtuální GPS) se
  použije zóna tohoto PC a hlášení to řekne.
- **Ověřeno:** fúzní stopa přes počátek mapy sedí na polohu, kterou za běhu spočítal runtime
  (`GlobalNavMsg.LatDeg/LonDeg`), na **0,000 m** v 5 záznamech. ⚠️ Všechny byly ze simulace,
  takže odvození UTC z GPS času kryjí jen unit testy.

## Determinismus

„Teď" jde z `IClock`. V Run porovnání neprobíhá → stačí tolerance / best-effort. `AsyncFusionEngine`
umí out-of-sequence po `T_in`. Přesná reprodukce (Simulate) je odložena — bude vyžadovat `T_out`-řízený
replay a smíří se s reziduální nejistotou (plánování vláken, FP; porovnání s tolerancí ~1e-6 stejný stroj).

---

## Implementační kontrakt

Skeleton API (orientační C#, názvy dodržet) a rozhodnutí.

```csharp
// ARBot.Common.Logs
public interface IPrimaryMessage { }               // marker surového vstupu; nese SensorStateBase
public class DriveCommandMsg : Message, IHasCaptureTime {   // odvozená, jen debug
    public double Speed, RotationSpeed, Forvard, Dif; public DateTime TimeStamp;
}

// ARBot.Common.Devices  (IMotorControl SEM přesunout z ARBot.HAL)
public interface IMotorControl : ISensor {
    void Drive(double forvard, double dif); void SetAcceleration(double a);
    IMotorState GetLastMeasurement(); event EventHandler<IMotorState> MeasurementArived;
}
public sealed class DummyMotors : IMotorControl {
    // Drive/SetAcceleration = no-op; Name="Dummy"; IsError=false;
    // GetLastMeasurement() vrací dummy IMotorState (nuly); MeasurementArived se nevyvolává.
}

// ARBot.Common.Runtime
public interface IScheduler {
    IDisposable Register(TimeSpan interval, Action<DateTime> onTick);   // mřížka t0 + k·interval
    void PumpDue(DateTime now);
}

// ARBot.Robot (app) — obdoba ARBotHW.Current
public sealed class ARBotRuntime {
    public static ARBotRuntime Current { get; }
    public MessageSource Stream { get; }
    public Mode Mode { get; }
    public void Start(Mode mode, string file = null);   // file pro View
    public void Stop();
}
public enum Mode { Run, View /*, Simulate (odloženo) */ }
```

### Klíčová rozhodnutí

- **`AsyncFusionEngine` thread-safe:** interní zámek kolem `Enqueue`, `GetStateAt`, `Diagnostics`
  (a vnitřních `EnsureValid`/`Prune`). Umožní fúzi a řízení jako **paralelní** stupně bez race.
- **Fúze netikuje:** z `FusionProcessor` odstranit `PumpTicks`/`RunControlStep`; `Consume` jen
  `engine.Enqueue`. Emisi `RobotStateMsg` převezme řídicí smyčka. (Golden-replay test upravit.)
- **Řídicí smyčka = periodický uzel** (`Profile.Ts`): drží referenci na `AsyncFusionEngine`,
  na tiku `t_k` dotaz `GetStateAt(t_k)`, `IRegulator.Control(...)`, `motor.Drive(...)`, emit
  `RobotStateMsg` + `DriveCommandMsg`. **MVP: dojet na zadané (x,y)** přes `IRegulator` (pevný
  waypoint); kamera/mapa/plán zatím vůbec (žádná plán-zpráva ani plánovač).
- **`RobotState : IModelState`.** `IModelState` je oříznut (odstraněny `IHistoryItem`, `Clone`,
  `Interpolate`). `RobotState` doplnit/namapovat: `Orientation`←`Theta`, `Velocity`←`V`,
  `OrientationVelocity`←`Omega`, `X`/`Y` (get/set), **`Roll`/`Pitch`** (z posledního IMU, ne z EKF);
  `Rotation` = `Matrix4x4` z (`Orientation`,`Pitch`,`Roll`); `Transformation` = `Rotation` + posun
  (`X`,`Y`). Konvence úhlů/os dle [imu-and-frames.md](imu-and-frames.md) (world ENU, 0=východ, +CCW).
- **Router:** `if (msg is IPrimaryMessage) → zpracování i Stream; else (odvozené ze souboru) → jen Stream`.
- **Záznam Run:** `RecordingTarget` s per-typ retencí (`MessageQueue` sémantika), drop v `Post`,
  bloby nízký limit; stampuje `T_out` (`ArrivalTicks`).
- **`SeekTo`:** stavový automat Play/Paused; náhodné čtení rámce z `Offset` samostatným čtenářem
  (bufferovaný sekvenční `MessageReader` nelze jen přeseekovat).
- **Start/Stop pořadí:** cíle (odběratelé) startovat **před** zdroji; při Stop opačně (drain).
  `ARBotRuntime` počká na dokončení async initu `ARBotHW` (dnes `Task.Run`), než začne drátovat Run.

### Upřesnění k implementaci (gotchas ověřené proti kódu)

- **`MessageTarget.Post` není `virtual`** — pro drop v `Post` ho udělat `virtual` (nebo přidat
  pre-filter hook), aby ho `RecordingTarget` mohl přepsat.
- **`T_out` se zachytí v `Post`** (vlákno producenta), ale zapisuje se v `Consume` (jiné vlákno,
  později) → přenést čas frontou (obálka `{ Message, ArrivalTicks }`), nespoléhat na čas v `Consume`.
- **`MessageQueue` „limit 0 → zahodit" NEPLATÍ** dle kódu: `Enqueue` počítá `cnt = CountLimit - Count`,
  při limitu 0 je `cnt = 0 ≥ 0` → zprávu **přijme**. Zahazuje jen typ **bez `cfg` záznamu**. Runtime
  proto musí `cfg` naplnit per-typ (bloby nízký limit); případně upravit sémantiku v `MessageQueue`,
  ať „0 = zahodit" skutečně platí.
- **`ARBotHW.Current`** dnes spouští `Init` přes `Task.Run` **bez uložení Tasku** → nelze awaitnout;
  zpřístupnit init Task (nebo `IsReady`) pro `ARBotRuntime` před drátováním Run.
- **Řídicí smyčka emituje na `Stream`** → `Stream.Emit` je `protected`, takže smyčka musí být
  `MessageProcessor` (má `Output`/`EmitDerived`) nebo držet relay-source; ne prostý objekt.
- **`FileMessageSource` pro View:** rozšířit ctor o **index**; stav **Play/Paused**; kurzor = `Seq`;
  `SeekTo(Seq)`; **oddělený čtenář rámce** (bufferovaný sekvenční `MessageReader` nelze přeseekovat
  sdílením `stream.Position`). Po `SeekTo` Play pokračuje z uložené `Seq`, ne ze `stream.Position`.
- **Router je v Run+View fakticky passthrough** — větev „odvozené ze souboru → jen `Stream`" se
  uplatní až v Simulate.
- **Golden-replay test:** po přesunu emise `RobotStateMsg` z `FusionProcessor` do řídicí smyčky musí
  referenci v testu emitovat řídicí smyčka (test upravit, aby čekal na její ticky).

### Výchozí volby pro zbylé drobnosti (neblokující, lze změnit)

- **Roll/Pitch do `RobotState`:** řídicí smyčka drží poslední `IMUState` (odebírá ho) a při
  vzorkování `GetStateAt(t_k)` doplní `Roll`/`Pitch` z něj do vráceného `RobotState`. (EKF je nedrží.)
- **Per-typ retence v `RecordingTarget`:** vlastní per-typ počítadla přímo v (nyní `virtual`) `Post`
  (ne samostatná třída `MessageQueue`); dekrement v `Consume`. Default limity konfigurovatelné v
  runtime: bloby nízké (např. 2), ostatní vysoké (např. 100), typ bez limitu = neomezený.
- **`DriveCommandMsg`:** `ToData/FromData/Build` dle vzoru `RobotStateMsg` + registrace v
  `MessageCatalog.CommonDefaults()`.
- **`IRegulator`:** pro MVP použít `Regulator` s parametry z `Profile` (`MaxAllowedSpeed`,
  `MaxAllowedRotationSpeed`, `MaxAcceleration`, `Rozchod`).
- **Časovač scheduleru v Run:** `System.Threading.Timer` (nebo dedikované vlákno) volající
  `PumpDue(clock.Now)` s jemným tikem (≈ `Profile.Ts`).
- **Čekatelný init `ARBotHW`:** zpřístupnit init `Task` (nebo `IsReady`), aby `ARBotRuntime.Start(Run)`
  počkal před drátováním grafu.

### Pořadí kroků (po každém build `-p:Platform=x64` + zelené testy)

1. **`IMotorControl` → `ARBot.Common.Devices`** (+ `DummyMotors`); drivery v HAL přepnout na Common rozhraní.
2. **`IPrimaryMessage`** marker na `SensorStateBase` (+ příkazové typy).
3. **`AsyncFusionEngine` thread-safe** (zámek).
4. **`RobotState` += Roll/Pitch → `IModelState`**.
5. **Záznam:** `RecordingTarget` best-effort (per-typ retence, drop v `Post`) + **`T_out`/`ArrivalTicks`**
   a **`Name`** do `MessageIndex`.
6. **`IScheduler`** + **řídicí smyčka** jako periodický uzel (`Profile.Ts`); **odstranit
   `FusionProcessor.PumpTicks`**; `RegulatorResult → Drive`; `DriveCommandMsg`; MVP „dojet na (x,y)".
7. **Router** (`IPrimaryMessage`): primární → zpracování i `Stream`.
8. **`ARBotRuntime`** (`Mode {Run,View}`, `Start/Stop`, `Stream`, drátování grafu per režim);
   **migrace dokumentů na odběr `Stream`u** (`ImageDocument`, `CameraDocument`…) místo vlastního feedu;
   `OpenImages` = `Stream.Connect(doc)`; vize byla tehdy stupněm grafu (`BackProjectProcessor`) — dnes ji
   počítá `CameraFrameProcessor` synchronně v kameře a kamery se pullují `ControlLoop`em (viz Otevřené úkoly).
9. **View navigace:** `FileMessageSource` Play/Paused + `SeekTo` (náhodné čtení) + navigační tool.

## Verzování zpráv (serializace) — POVINNÝ princip

Každá `Message` nese číslo verze **formátu, ve kterém vznikla** (`Message(string name, int verze)`
→ vlastnost `Verze`). Slouží k **dopředné kompatibilitě záznamů**: starý `.rec` musí jít přehrát
i po změně obsahu zprávy.

**Jak verze prochází I/O** (ověřeno proti kódu):
- **Zápis** — `MessageWriter.Write` zapíše do hlavičky rámce řetězec `"{MsgName}:{délka}:{Verze}"`
  a za něj `data` (z `ToData`). Verze je tedy uložená v každém rámci.
- **Čtení** — `MessageReader.Read` z hlavičky vyparsuje jméno/délku/verzi, přes katalog udělá
  `Build()` (čerstvý prototyp), **nastaví `msg.Verze` na ULOŽENOU verzi z rámce** (chybí-li, `1`)
  a teprve pak volá `FromData(...)`. Uvnitř `FromData` je tedy `this.Verze` = verze dat na disku.

**Pravidla pro každý potomek `Message`:**
1. Konstruktorem předej **aktuální** verzi formátu: `base("Xxx", verze: N)`. `N` je konstanta u dané
   třídy. Potomci `SensorStateBase` to mají **vynucené** — `SensorStateBase(int verze)` verzi
   vyžaduje (nemá bezparametrický ctor), takže každý senzorový stav musí předat svou konstantu
   (konvence: `public const int FormatVersion = N;` → `base(FormatVersion)`).
2. `ToData` zapisuje **vždy aktuální** (nejnovější) layout. ⚠️ **Šest tříd to porušuje**
   (`DriveCommandMsg`, `FreeRunMsg`, `GraphNavigationMsg`, `LocalPlanMsg`, `OccupancyGridMsg`,
   `RobotStateMsg`, ověřeno 9. 11. 2026): jejich `ToData` větví podle `Verze`, takže zpráva
   načtená ze starého záznamu by se zapsala ve starém layoutu. Viz poznámka o povýšení níž.
3. `FromData` **větví podle `this.Verze`**: pro starší verze načte starý layout a namapuje ho do
   aktuálního objektového modelu (nová pole doplní rozumným defaultem, přejmenovaná/změněná pole
   dopočítá). Pro aktuální verzi čte přímo.
4. **Při jakékoli změně obsahu zprávy zvýš verzní konstantu o 1** a v `FromData` přidej větev pro
   předchozí verzi. Bez toho se starší záznamy rozbijí (posun v binárním streamu).

**Příklad (4. 9. 2026):** `IMUState` dostal `Name` (jméno zdroje měření) a tím **verzi 2**. Proč:
IMU může být v robotovi víc (VN100 i T265 jsou `IIMU`) a ze zprávy nebylo poznat, ze kterého je,
takže diagnostika „který senzor mlčí" mluvila jen o „IMUState" bez původce. `FromData` čte jméno
jen při `Verze >= 2`, u starších záznamů zůstane prázdné. Jméno plní **driver** (`state.Name = Name;`),
stejně jako to dělá `CameraFrame`, a `Clone()` ho přenáší. Hlídá `IMUStateNameTests`.

**Příklad „pole na prvek" (7. 9. 2026):** `LocalPlanMsg` verze 2 přidala rozpad rychlostní obálky
**u každého waypointu** (pět `float`). Zajímavý je tam *kde* se to zapisuje: ne jako pět polí za
sebou, ale **uvnitř smyčky přes waypointy**, hned za daným uzlem. Tím se délka polí nemůže rozejít
s počtem uzlů — nejde zapsat plán se čtyřmi uzly a třemi odstupy. `FromData` alokuje pole na `n`
a čte hodnoty v téže smyčce, jen pod `if (Verze >= 2)`; u verze 1 zůstanou pole `null`, tedy
„nevím" (ne nula — nula by tvrdila, že strop byl nulový). Souhrny přes plán (`MinVClear`, …) jsou
proto **dopočítané vlastnosti**, ne uložená data: dvě čísla o téže věci v jednom rámci by se mohla
rozejít.

Pozn.: `Build()` vytvoří instanci s *aktuální* verzí z konstruktoru, ale `MessageReader` ji před
`FromData` přepíše uloženou verzí — po deserializaci proto objekt nese verzi, ze které byl načten.
Pro čtení to stačí. ⚠️ **K „povýšení“ na aktuální verzi dalším zápisem ale NEDOJDE** (ověřeno
čtením kódu 9. 11. 2026; do té doby tu stálo opak). `MessageWriter` dává do hlavičky rámce
`msg.Verze`, tedy starou verzi:
- třída s `ToData` v aktuálním layoutu by zapsala hlavičku nesedící na data (`IMUState` v1 by se
  příště četl posunutě, `GPSState` v1 by se podruhé „převedl ze stupňů“);
- šest tříd z pravidla 2 by zapsalo starý layout, tedy konzistentně, ale bez povýšení.

Dnes načtené zprávy nic znovu nezapisuje: `RecordingTarget` vzniká jen v Run a v `ARBot.Record`
nad živými senzory. První nástroj na ořez, kopii nebo sloučení záznamů to ale musí vyřešit
(registr: `nast-prepis-nactene-zpravy-verze`).

### Změna JEDNOTKY je zvlášť zrádná — `GPSState` verze 2 (26. 8. 2026)

Většina verzí přidává pole, takže starý záznam se pozná i tím, že mu bajty „chybí". **Změna
jednotky bajty nemění** — `GPSState.Latitude/Longitude` přešly ze **stupňů** na **radiány** a
binární layout zůstal totožný. Starý záznam se proto pozná **jen podle verze**, a bez převodu
v `FromData` by se z archivu staly *tiché* nesmysly: `50` „radiánů" je platné číslo, takže by se to
neprojevilo výjimkou, ale chováním fúze o desítky tisíc kilometrů dál.

Pravidlo, které z toho plyne: **při změně jednotky nebo významu pole verzi zvyš stejně jako při
přidání pole** — a v `FromData` starou hodnotu **převeď**, ne přečti a zahoď. (Zahodit ji je správně
jen tehdy, když se stará hodnota převést *nedá* — tak to má `MapCorrelationMsg` verze 3, jejíž
`InformativeEvidence` byla v jiných, na rozlišení gridu závislých jednotkách.)

### Zprávy s víc producenty — `GraphNavigationMsg`

Většina zpráv má jednoho producenta, takže význam polí je jednoznačný.
[`GraphNavigationMsg`](../Src/ARBot.Common/Logs/GraphNavigationMsg.cs) je výjimka a stojí za
zvláštní zmínku: je to **obecný kontejner „graf navigace"** (vrcholy + hrany + značky
start/cíl/výsledek), který plnili **čtyři různí producenti** a **každý jinak**. Od 25. 9. 2026
zbyl jen `GlobalNavigator`; ostatní tři (`Maps.Map`, Voronoi, grid) se smazali jako mrtvý kód
z ARBot2, jejich konvence ale platí pro případné starší záznamy. Úplná tabulka je
v XML komentáři třídy; sem patří jen to, co z toho plyne pro čtení záznamů:

- **Souřadnice nejsou univerzální.** `GlobalNavigator` (dnešní runtime, OsmNav) posílá lokální
  **ENU metry**; starší cesta přes `Maps.Map` posílá **složky ECEF** (X = `Position.Y`,
  Y = `Position.Z`). Kdo zprávu kreslí, musí vědět, odkud je — world pohled ji vykresluje přes
  `GeoReference` platný pro ENU.
- **`Edge.Length` je jednou metr, jindy váha.** OsmNav = metrická délka hrany, `Maps.Map` =
  `WeigthDistance`.
- **`Vertex.Distance` platí jen při `DistanceCalculated`.** `GlobalNavigator` ho nepočítá vůbec,
  `GridNavigationBase` do něj dává vzdálenost **od začátku** (ale příznak nechá `false`, takže se
  nikde neinterpretuje). Vzdálenost k cíli tedy znamená jen tam, kde příznak je.
- **Příznaky hrany nejsou výlučné**: trasa = `HightLight` + `Path`, uzavřená/penalizovaná hrana =
  `Collision` + `Graph`.
- **Verze 1 vs 2:** jediný rozdíl je `Edge.HightLight` (v1 ho nemá). Starší záznam se přehraje,
  jen v něm není zvýrazněná cesta. Bezparametrový konstruktor (prototyp pro katalog) hlásí verzi 1,
  ne aktuální 2 — při čtení to nevadí (verzi přepíše `MessageReader` podle rámce), ale ručně
  složená zpráva z tohoto konstruktoru by se zapsala ve starém formátu.

Zobrazení: vrstva „Trasa+graf" ve [world pohledu](world-view.md) (včetně tooltipu na hranu);
runtime a smysl trasy popisuje [global-navigation-runtime.md](global-navigation-runtime.md).

## Debugovací výstup v záznamu (Trace → `Info`)

**Textový log aplikace je součástí nahrávky.** [`TraceInfoBridge`](../Src/ARBot.Common/Logs/TraceInfoBridge.cs)
visí na `Trace.Listeners`, každý řádek zabalí do zprávy [`Info`](../Src/ARBot.Common/Logs/Info.cs)
a pošle na `Stream` — odtud jde do záznamu jako každá jiná zpráva. Díky tomu jde zpětně přečíst, co
program hlásil, i u běhu, kde nikdo neseděl u okna Debug output (typicky běh na zařízení).

Zapojuje ho `ARBotRuntime` při Startu a odpojuje hned na začátku `Stop()` (zbytek vypínání sám loguje
a nemá smysl to cpát do pipeline, která se právě rozebírá).

### Verze binárky a konfigurace v záznamu (od 5. 9. 2026)

Hned po `traceBridge.Attach()` runtime vypíše **verzi běžící binárky** (`BuildInfo`) a **celou
účinnou konfiguraci** (`ParamStore.Current.DescribeAll()`, dnes ~110 řádků). Bez toho nešlo u nahrávky ze
zařízení zjistit, jaká binárka a jaké parametry ji pořizovaly — a na zařízení se nasazuje často
a z rozpracované kopie, takže samotný hash commitu by lhal.

**Do 5. 9. 2026 v záznamu konfigurace nebyla vůbec**, přestože to tvrdila
[CLAUDE.md](../CLAUDE.md) i komentáře u výpisu: `RuntimeBootstrap.TryConfigure` ji vypisuje **před**
startem runtime, kdy most ještě nestojí a nikdo ji nesbírá — a `TraceInfoBridge` **nic nebufferuje**.
Proto se ten výpis po připojení mostu **zopakuje**. Řádky se vejdou pod strop
`TraceInfoBridge.MaxPerSecond` (200).

Praktický důsledek: v `.rec` se dá najít řádek `ARBot verze: 1.0.247.19186 (2316de12-dirty, build
2026-09-05 10:39 UTC)` a pod ním `mission=freerun  (zvoleno za behu)` — tedy i to, že misi vybral
člověk ze stránky, ne profil.

✅ **Od 30. 9. 2026 jsou v záznamu i hlášky z drátování runtime** (načtená mapa, počáteční póza,
virtuální HW, proč se stupeň nezaložil, brány koridoru, `mission=…: … nastartovana`). Do té doby se
most do `Trace` zapojoval až **po** založení všech stupňů, takže tyhle řádky šly jen na konzoli
a do journalu. Teď se `TraceInfoBridge` založí a zapojí **na začátku `WireRun`** (hned za
`WaitReady`, aby frontu nevytlačily chybové hlášky kamer z čekání na HW), verze a konfigurace
se vypíšou jako první a řádky čekají ve frontě mostu (512, drop nejstarších), dokud se se stupni
nespustí — to už je jeho výstup připojený na Stream a stojí záznam. Ověřeno v headless simulaci;
hlídá to test `RadkyPredStartem_OdejdouPoStartu`. Mimo záznam zůstávají jen řádky z doby **před**
`Start` (výpis `RuntimeBootstrap`, hlavička headless, čekání na HW).

### `Trace.WriteLine` vs. `Debug.WriteLine` — na tom záleží

| kdy | čím | proč |
|---|---|---|
| hláška, kterou chci **přečíst ze záznamu** (rozhodnutí při startu, zahození měření, degradace) | **`Trace.WriteLine`** | `TRACE` je definované v Debug **i Release** (v Release ho doplňuje SDK), takže hláška přežije |
| vývojářský šum při ladění na stole | `Debug.WriteLine` | `[Conditional("DEBUG")]` — v Release ho překladač **vypustí beze stopy** |

Není to teoretický rozdíl. Zahazování měření starších než okno historie ve `AsyncFusionEngine`
hlásil `Debug.WriteLine`, takže **v Release po něm nezůstala žádná stopa** — a právě v Release se
měří na zařízení. U korekce z korelace s mapou (stará o celou dobu výpočtu, viz
[map-correlation-localization.md](map-correlation-localization.md)) je to rozdíl mezi „funkce jede"
a „funkce nedělá nic", přičemž telemetrie by v obou případech hlásila totéž. Opraveno 20. 8. 2026:
ta hláška jde přes `Trace.WriteLine` a k tomu má `AsyncFusionEngine.DroppedTooOld` /
`DroppedTooOldBySource()` jako strojově čitelné počítadlo.

> **Obalovací metoda na to nevznikla, a je to tak správně.** Zvažovalo se `ARBotRuntime.Log(...)`,
> ale nepřidalo by mechanismus, jen jméno — a `ARBot.Common` na aplikační vrstvu sahat nesmí
> (`Common ← HAL ← app`), takže právě tam, kde to bylo potřeba, by se použít nedalo. Skončily by dvě
> cesty k témuž podle vrstvy. Platí jedno pravidlo pro obě: `Trace.WriteLine`.

> **⚠️ Hlášky ze startu do záznamu nedorazí.** Most se připojuje (`traceBridge.Attach()`) až na konci
> `WireRun`, kdy už stojí záznam a dokumenty — ale načtení mapy, `poseerror=` a vložení počáteční
> pózy proběhnou o ~170 řádků wiringu dřív. Jdou tedy jen do debug outputu. Kdo je bude chtít
> v záznamu ze zařízení, musí buď přesunout zapojení záznamu a mostu na začátek `WireRun`, nebo
> nechat most pufrovat řádky před připojením. **Neopraveno.**

**Co se sbírá:** všechno, co projde `Trace`/`Debug` — včetně hlášek Avalonie a Mapsui. Nefiltruje se
na vstupu záměrně: co je šum se pozná až při čtení. Aby to šlo rozlišit, nese `Info` i **oblast**
a **úroveň**; `FilteredTraceLogSink` je kolem svého zápisu nastaví přes
[`TraceLogContext`](../Src/ARBot.Common/Logs/TraceLogContext.cs) (thread-static obálka), takže
Avalonia hlášky mají `Area = "Avalonia:<oblast>"`, kdežto vlastní `Debug.WriteLine` dostane `"App"`.
Alternativa — vlepit úroveň do textu a parsovat ji zpět — by byla křehká.

**Dvě pojistky, bez kterých to nefunguje:**

- **Neblokuje producenta.** Logovat může řídicí smyčka i vlákno kamery a ty se nesmí zdržet, takže
  zápis jen padne do fronty (`DropOldest`) a odesílá se z vlastního vlákna.
- **Smyčka log → `Info` → odběratel → log.** Odběratelé proudu (záznam, UI) sami logují. Thread-static
  potlačení pokryje jen odběratele běžící synchronně; ten s vlastní frontou loguje z **jiného vlákna**,
  kam nedosáhne. Proto je tvrdý **strop `MaxPerSecond`** (default 200) — co je nad, se zahodí a nahradí
  souhrnným řádkem. Bez něj vyrobil test `Odberatel_KteryLoguje_SeUtneNaStropu` přes 24 000 zpráv
  za 200 ms.

**Čtení záznamu bez GUI:** `[Explicit]` nástroj
[`RecordingDumpTest`](../Src/ARBot.Common.Tests/Diagnostics/RecordingDumpTest.cs) —
cesta v `ARBOT_RECORD`, volitelné filtry `ARBOT_RECORD_AREA` / `ARBOT_RECORD_GREP`, výstup do konzole
testu a do `<záznam>.log.txt`:

```bash
ARBOT_RECORD=logs/beh.rec dotnet test Src/ARBot.Common.Tests -p:Platform=x64 --filter "FullyQualifiedName~RecordingDumpTest"
```

> ⚠️ **`.gitignore` obsahuje `[Ll]ogs/`**, takže nová zdrojová složka pojmenovaná `Logs` je tiše
> ignorovaná (existující `Src/ARBot.Common/Logs/` přežívá jen proto, že už má sledované soubory).
> Testy k tomuhle tématu proto leží v `Src/ARBot.Common.Tests/Diagnostics/`, ne v `.../Logs/`.

## Kde to je (namespaces)

- **Pipeline** — `Src/ARBot.Common/Communication/`: `MessageSource`, `MessageTarget`, `MessageProcessor`,
  `IMessageSink`, `OverflowPolicy`, `SensorMessageSource`, `RecordingTarget`, `MessageQueue`,
  `MessageIndex`, `FileMessageSource`, `MessageCatalog`, `MessageReader`/`MessageWriter`.
- **Zprávy** — `Src/ARBot.Common/Logs/`: `Message`, `RobotStateMsg`, `MeasurementDiagMsg`,
  `DriveCommandMsg`(nový), `ImageMsg` (obrazová zpráva, dříve `Blob`), `IHasCaptureTime`, `IPrimaryMessage`(nový).
- **Měření / zařízení** — `Src/ARBot.Common/Devices/`: `SensorStateBase`(+`IMUState`, `GPSState`,
  `MotorStateBase`, `CameraFrame`), `IMotorControl`(přesun sem), `DummyMotors`(nový).
- **Runtime** — `Src/ARBot.Common/Runtime/`: `IClock`/`SystemClock`/`VirtualClock`, `IScheduler`(nový),
  `IMeasurementMapper`/`DefaultMeasurementMapper`, `FusionProcessor`, řídicí smyčka(nová), `ComparisonTarget`(pro Simulate).
- **Vize** — `Src/ARBot.Common/Vision/`: `ImageLayer`, `MessageImageLayers`, `BackProjectProcessor`.
- **Runtime bez UI** — `Src/ARBot.Runtime` (namespace `ARBot.Robot`): `ARBotRuntime`, `ARBotHW`,
  `CrashLog`, `RuntimeBootstrap`. Do 4. 9. 2026 leželo v `Src/ARBot/Robot`; přesun kvůli
  konzolovému `ARBot.Headless`, viz [headless.md](headless.md) a [architecture.md](architecture.md).
- **App (UI)** — `Src/ARBot`: `ImageDocument` a ostatní odběratele `ARBotRuntime.Current.Stream`.
- **Nástroj** — `Src/ARBot.Record` (konzole, v `ARBot.slnx` od 25. 9. 2026, staví se jen pod x64).
- **Offline analýza záznamu** — `Src/ARBot.Analyze` (konzole, v `ARBot.slnx` jen pro `x64`);
  viz [Offline analýza záznamu](#offline-analýza-záznamu-arbotanalyze) níže.

## Offline analýza záznamu (`ARBot.Analyze`)

Konzolový nástroj pro měření nad hotovým záznamem — `corridor` (hranová lokalizace), `dump`
(CSV řádek za cyklus), `types` (co záznam obsahuje):

```bash
dotnet run --project Src/ARBot.Analyze -p:Platform=x64 -- corridor Records/20260823-182213.rec
```

**Proč je v repozitáři** a ne jako jednorázový skript vedle: měřicí čísla se v tomto projektu
opakovaně stavěla ad hoc a další sezení je nemělo čím zopakovat (viz [devlog](devlog.md),
23. 8. 2026). U `RANSAC`u, který je nedeterministický, je opakovatelnost měření podmínka, ne
komfort — rozptyl mezi běhy téže konfigurace byl větší než rozdíl, který se zkoumal.

**Od 7. 10. 2026** (rozbor jízd 1. 10., registr `nast-analyze-zasek-perf`):
**`zasek`** — PROČ robot stojí v blokované oblasti: buňka pod robotem (kanál, log-odds, odstup),
hledání úniku pravidly `PlanEscape` **bez horizontu** (jak daleko je východ a jestli ho zatarasila
geometrie, plus protifakt bez zákazu geometrie), replay plánovače nad týmž gridem (sedí na záznam
376/376 stavů), stáří hodnot buněk ze snapshotů, skoky pózy a korekce nevysvětlené rychlostí,
globální navigace; `--frames` přehraje snímky kódem robota (kdy kamera buňku naposledy
**viděla**), `--png=` nakreslí půdorys a snímky kamer v časech `--at=`, `--detail=t1,t2` řádkový
výpis pózy, IMU, příkazů, motorů a měření koridoru. Od 1. 11. 2026 `--traj=<s>` přikreslí do
půdorysu trajektorii za posledních `s` sekund **podle EKF** (bílá, póza, kterou se zapisoval grid)
a **podle odometrie** (azurová; `OdomX` ze záznamu, u záznamů před 4. 10. 2026 integrál fúzovaných
`v`, `ω` týmž `OdomPose.Integrate` jako ve fúzi), obě zarovnané na začátku okna, a vypíše, o kolik
se jejich konce rozešly — tedy o kolik korekce posunuly robota proti gridu, který mezitím zapsal;
`--vzad=<m>` prodlouží výřez za robotem (výchozí 3 m). Časy jsou v sekundách od prvního
`LocalPlanMsg` jako u `localplan`. **`skok`** (od 1. 11. 2026) — ČÍM byl posun pózy způsoben,
nad oknem `--from=` / `--to=` (tytéž sekundy jako `zasek`):
- **blok 1:** korekce krok po kroku, tedy změna pózy mezi `RobotStateMsg` minus predikce
  `OdomPose.Integrate` z průměru fúzovaných `v`, `ω`. Rozkládá se do rámce robotu a do rámce
  hrany koridoru (podél / kolmo) a přiřazuje měřením, která v kroku přišla;
- **blok 2:** odeslaná měření koridoru (strana, hrana a její azimut, kamera − mapa příčně
  i v kurzu, χ²) a souhrn důvodů, proč se neměřilo;
- **blok 3:** GPS proti póze;
- **blok 4:** σ pózy z kovariance;
- **blok 5:** kurz a mrtvý odhad z gyra, z kol a z VN100;
- **blok 6:** směr posunu pózy a GPS proti kurzu fúze;
- **blok 7:** `--useky=t1,t2,…` rozpočet kurzu po úsecích (fúze − gyro, fúze − VN100).

Fúze je fixed-lag smoother, takže korekce se měří na výstupu, jak ji viděl grid, a přiřazuje se
podle pořadí v indexu. Podíl `∫ω` a „korekce" v bloku 7 není čistý, protože měření kurzu mění
přes kovarianci i `ω`; rozhoduje sloupec „fúze − gyro". **`perf`** — `PerfMsg` (fáze 4 [perf-monitoring.md](perf-monitoring.md)):
rozložení, po minutách, nejhorší intervaly, stupně, mezery v proudech `T_in`/`T_out` z indexu
a souběžné výpadky kamer (rozliší „stál proces" od „jen kamery"); od 13. 10. 2026 i **blok 7 —
lokální navigace po plánech** z `LocalPlanMsg` (chvost `ComputeMs`, po probuzení / navazující,
po kamerách, cena dávky za takt, fronta, zpoždění plánu za zpracovaným snímkem, přepsané časy
pořízení; [perf-monitoring.md](perf-monitoring.md), „Lokální navigace na Pi"). **`battery`** a **`odometer`**
přehrají `BatteryMonitor` a `Odometer` z dnešního kódu nad libovolným záznamem. **`uvazl`**
(od 8. 10. 2026) totéž s hlídačem uváznutí `StuckMonitor`: epizody stání při jízdě, převažující
příčiny, řádky do Trace a srovnání se `StuckMsg`, má-li je záznam
([global-navigation-runtime.md](global-navigation-runtime.md), „Hlídač uváznutí"). **`okluze`**
(od 9. 10. 2026) přehraje snímky a změří okluzní pravidlo barvy v integrátoru: kolik barevných
vzorků zahodí stín, co ho vrhá (výška nad rovinou země, velikost skvrny, důvod klasifikace)
a protifakty (stín podle výšky, práh výšky, ignorovat skvrny); replika smyčky se v každém snímku
ověřuje proti `LastStats` integrátoru (`--framestep=5`, `--limit=`). Od 10. 10. 2026 tiskne
i výpočetní náročnost: čas `Integrate` a stavby stínu jednotlivých pravidel za snímek, s O(1)
dotazem ověřeným proti hrubé síle (časy měř v Release), a stín podle výšky s výškou vrhače
`MaxZ` / `MeanZ` / `MeanZ + √3·StdZ` včetně toho, za jakým vrhačem leží vzorky, které by průměr
zachránil navíc. Replika měří proti **původnímu** pravidlu (`colorshadow=first`). Druhý
integrátor s výchozí konfigurací (`colorshadow=height`) se v každém snímku porovnává s předpovědí
repliky. **`zasek`** od 10. 10. 2026 přehrává pravidlem ze záznamu: chybí-li tam `colorshadow`,
použije původní, s nímž jely všechny starší záznamy. **`prahy`** (od 10. 10. 2026,
`vid-grid-prahy-realna-data`) měří prahy klasifikace a šum polárního gridu. Pravdou o sjízdnosti jsou buňky,
přes které robot vzápětí projel. Budoucí dráha se integruje z fúzovaných `v` a `ω` v tělesovém rámci snímku,
takže do ní neskáčou korekce pózy. Klasifikace se přepočítá a ověří proti třídě v záznamu. Do histogramů podle
vzdálenosti jdou odchylka, `StdZ`, stoupání a jejich poměry k prahům, podíl platných pixelů a druh překážky
(nepřejetelná / vlastní odchylka / stoupání k vysokému sousedovi / stoupání v šumu). Histogramy jdou do CSV
(`--csv=`), aby se daly sečíst přes záznamy. Volby: `--framestep=5 --lateral=0.2 --horizon=5.5`, výpis příkladů
`--priklady=`, pokus s jiným dosahem proložení roviny `--planefit=` (replika pak se záznamem
záměrně nesedí). **`projekce`** (10. 10. 2026) vypíše popis projekce kamer ze snímků: intrinsika
hloubky a barvy, extrinsiky barva→hloubka, orientaci kamery v rámci robotu a úhel, o který by
nepřevrácený hlavní bod pootočil paprsky (`vid-leva-kamera-hlavni-bod`). **`gpskurz`** spočítá
zprávy GPS s kurzem vozidla (u-blox `headVeh`) a **`motory`** věcně nesmyslné rámce motorové
jednotky (rychlost, napětí, proud, výstřelek enkodéru; `prov-audit-druha-davka`).
**`gyrokola`** (10. 10. 2026) přehraje fúzi (bez koridoru) a změří váhu kol a gyra v úhlovém kanálu:
podíl kol na ∫ω ze zjednodušeného filtru i z protifaktu (kolům/gyru se podstrčí `--delta`),
epizody otáčení s `λ = (∫fúze − ∫gyro)/(∫kola − ∫gyro)` a poměrem ∫kola/∫gyro, rozptyl kola −
gyro a přírůstky gyra (podklad pro `OdoRateStd` a `SigmaAngAccel`) a varianty `--sigmy=`,
`--odostd=`; `--okna=HH:mm:ss.f-HH:mm:ss.f` vypíše i zadaná okna (`lok-fuze-rucni-otoceni`,
[ekf-fusion.md](ekf-fusion.md)). Trvá jednotky minut (18 přehrání paralelně). **`prokluz`**
(11. 10. 2026) přehraje hlídač prokluzu kol (`WheelSlipDetector`, tentýž kód jako runtime) nad
`IMUState` a `MotorStateBase`: epizody (začátek, délka, druh, rychlost, ∫kola, ∫gyro, rozdíl),
souhrn po druzích, řádky do Trace po škrcení a s `--sweep` varianty prahů (`--abs=`, `--rel=`,
`--minon=`, `--okno=`, `--minuhel=`); poslední řádek `SOUHRN;…` je pro souhrn přes víc záznamů.
Hlídač od téhož dne posílá do záznamu **`WheelSlipMsg`** (verze 1). **`svislice`** (25. 11. 2026,
fáze 5, [plan-ekf-faze5-naklony.md](plan-ekf-faze5-naklony.md)) spočítá z `IMUState`, kol a GPS kurz
z magnetometru s vlastní svislicí (kauzální komplementární filtr gyro + akcelerometr s odečtenou
dynamikou z kol) a porovná ho s VN yaw proti Doppler kurzu GPS: brány pole, konvence svislice VPE,
chyba po minutách a v koších dynamiky, harmonické, autokorelace, hlídač δψ / Δ, bias gyra, dynamické
klopení a s `--vnes=acc:3:x|y` vnesení náklonu se známou odpovědí; řádky `N1|…`, `N8|…`, `N9|…` jsou
pro souhrn přes víc záznamů. **`ekfbench`** (týž den, záznam nepotřebuje) změří poměr ceny kroku EKF
podle rozměru stavu. **`naklonab`** (týž den) přehraje fúzi ve variantách fáze 5 (V0, + bias
kompasu, náklon ve stavu, kurz z pole s filtrem a s náklonem ve stavu, citlivost, bez GPS kurzu, bez
koridoru) a měří kurz proti Doppler kurzu GPS; řádky `NA|…`. ⚠️ **Od 25. 11. 2026 `RobotStateMsg`
verze 4** (náklon, σ, `TiltSource`; starší verze se čtou s `TiltSource.None`) a **`IMUState` verze 6**
(`AccelerationRaw`, `VpeStatus`; plní je jen `vnout=v6`). **`kurzmedian`** (týž den) přehraje
kurz jako medián přes zdroje (způsob ARBot2: VN yaw, GPS kurz, koridor) proti EKF (V0, V1 s biasem
kompasu, V0 k10, i bez GPS kurzu) a měří přesnost (blok 1 proti směru posunu GPS polohy, resp.
Doppleru; blok 3 proti posunu opravenému o kývání těla; blok 4 proti kurzu z koridoru s odhady bez
koridoru; blok 5 přes celou jízdu proti referenci přemostěné gyrem, po kategoriích podle toho, zda
medián má GPS kurz), plynulost (|Δkurz − ∫gyro| za 0,1 s) a kvalitu jízdy (M10); řádky `MED|`,
`MEDW|`, `MEDK|`, `MEDKREF|`, `MEDB|`, `MEDJ|`, `MEDQ|`. Souhrn přes jízdy
`doc/skripty/kurzmedian/souhrn.py`, výsledek v [ekf-fusion.md](ekf-fusion.md). ⚠️ Blok 1 sám
zvýhodňuje medián (reference ze stejného GPS jako jeho vstup). **`gpsduvera`** (týž den) přehraje fúzi
s větší důvěrou v GPS polohu (`gpsposstd` 30 / 10 / 3, šum kol, bias kompasu, „fs“ = GPS ve stání
nebrat; s koridorem i bez) nad odometrií s emulovanou opravou razítek a měří kamera − mapa příčně,
odstup od osy sítě, opakovaný průchod, stání a kurz proti koridoru; řádky `GD|…`, souhrn
`doc/skripty/gpsduvera/souhrn.py`, výsledek v [plan-ekf-faze3-gps.md](plan-ekf-faze3-gps.md). Od 26. 11.
umí i přesnou podobu σ za jízdy (`G10m`, `G5m` = `gpsposstdmoving` 10 / 5, `+bc`, `+di` = inicializace
× DOP; výběr `--var=dnes,G10m,…`) a měří i skok po rozjezdu (proti odometrické póze), kamera − mapa
s filtrem kurzu a zvlášť jednu hranu, podíl nad 2 m od osy a epizody hlídače rozchodu. **`gpsrozchod`** (25. 11. 2026)
přehraje hlídač rozchodu GPS s pózou (`GpsDivergenceDetector`, tentýž kód jako runtime) nad
`GPSState` a `RobotStateMsg`: rozdělení mediánu rozdílu fix − póza za jízdy a ve stání, po
minutách (podélně, příčně, DOP), epizody alarmu, s `--sweep=` varianty prahu a s `--vnes=<m>
--vnesod=<s> --vnesaz=<°>` stálý posun fixů (zkouška souběžné ulice). GPS jde do ENU přes počátek
z `MapMsg`, brána fixu je ze záznamu; poslední řádek `SOUHRN;…` je pro souhrn přes víc záznamů
([ekf-fusion.md](ekf-fusion.md)). **`predstih`** (11. 10. 2026)
napodobí nad záznamem bez času motorové jednotky opravu razítek odometrie (perioda jednotky z časů
příchodu, zdržené vs. ztracené vzorky, ztracené periody rozdělené podle enkodéru, `DeviceClock`,
rychlost z enkodérů přes interval jednotky)
a přehraje fúzi s koridorem i bez, s původní i opravenou odometrií: podélná chyba proti GPS se
znaménkem (celkem, po minutách a sklon po úsecích se stálým směrem), podélná odchylka v sekundách
jízdy (latence GPS), nejlepší časový posun GPS, tětiva pózy / kola a blok 9 nad
opravenou odometrií (`lok-koridor-hranova-lokalizace`, [map-correlation-localization.md](map-correlation-localization.md)).
**`kolize`** (11. 10. 2026) projde zprávy `AbortedCollision` (NOUZOVE ZASTAVENI) a u každé vypíše
rychlost, povel, poslední předanou dráhu (v **pořadí zpracování** — snímky dvou kamer chodí
přeházeně) a její stáří, stav cíle (navigace, FreeRun), odstup buňky robotu (ze startu plánovače
téhož cyklu) a kontrolu kolize **zopakovanou** nad gridem ze snímku `OccupancyGridMsg` ve vlastní
soustavě gridu, včetně toho, jakou buňku trefila, a protifakty „postaru" (práh kolize `SafeDist`,
platný do 11. 10. 2026), (d) smyčka dráhu už nejela (přibližná rekonstrukce pravidla
`ControlLoop.IsDriving` z `DriveCommandMsg` a `MotorStateBase`, do jednoho taktu; od 11. 10. 2026
se taková dráha nekontroluje) a (e) výjimka
startu únikové dráhy (`lp-kolize-pri-stani`, [occupancy-and-local-planning.md](occupancy-and-local-planning.md)).
**`montaz`** (13. 10. 2026) změří výšku, sklon a náklon obou D435 vůči zemi z hloubky (rovina země
proložená v rámci kamery, `GroundPlaneMount`) a porovná je s montáží z `Profile`, u levé kamery i s otočeným
hlavním bodem; jeden záznam, nebo `--adresar` přes všechny jízdy se souhrnem, tabulkou jízd podle času,
náklony z VN100 a CSV ([traversability-grid.md](traversability-grid.md), `vid-kalibrace-kamer-bias`).
**`zotaveni`** (12. 10. 2026) sestaví kolem každého drženého zastavení (`DriveCommandMsg.Held`) časovou
osu od uvolnění: snímky po kamerách **z indexu** (jméno, čas pořízení a příchodu — bez čtení obrazu),
zpracování a zahození v `LocalNavigator` z `PerfMsg`, grid, **všechny** `LocalPlanMsg` i bez dráhy se
stavem, cíl navigace, misi, příkaz smyčky ve slepé době (rotace na místě, nouzové zastavení) a hlášky;
`--kontext` čte jen hlášky a pro každou recyklaci
kontextu RealSense vypíše, za kolik sekund se která kamera připojila (CSV `ZOTAVENI;…`) — rychlé přes
všechny záznamy ([plan-drive-hold.md](plan-drive-hold.md), `prov-zotaveni-kamer-slepy-po-uvolneni`).
Konfiguraci
ze záznamu čte sdílený `LogConfig`; `wedge` a `corridor` ji od té doby berou ze záznamu (dřív
výchozí hodnoty — `wedge` počítal s 1,2 místo 1,7 m/s a četl všechny snímky).

Příkazy: `corridor` (hranová lokalizace), `corridorfit` (A/B měření estimátoru proložení, viz níž),
`edgebias` (odchylky hranových bodů od **známého** okraje vozovky — podle hranice, kamery
a vzdálenosti; tímhle se našlo, že nejmenší kvadráty sledují průměr zešikmeného rozdělení),
`grid` (polární grid **serializovaný ve snímcích**, tedy co skutečně vyrobila běžící aplikace — ne
znovu-výpočet; tímhle se našla mrtvá `VirtualHWOptions.Scene`), `sigma` (je σ korelace s mapou
poctivá? viz níž), `corrections` (co korekce **skutečně dělají**, když se pustí naostro — viz níž),
`dump` (CSV řádek za cyklus), `occupancy` (čím je která buňka lokální mapy
blokovaná — geometrie vs. semantika, včetně simulace „hloubka hlásí ideální rovinu"), `localplan`
(lokální plánovač v čase: stavy plánu, **byla mrkev dosažitelná** — `|požadovaný − dosažený cíl|`,
délka plánu proti vzdálenosti mrkve, dosah potvrzeně sjízdného po dráze, rychlost 1. uzlu proti
příkazované, podíl nouzového zastavení, minimální odstup proti `SafeDist`, resety gridu a skoky pózy;
`--from/--to` vypíše detail okna. Vznikl nad prvním záznamem FreeRun ze železa, viz
[devlog 2. 9. 2026](devlog.md)), `poses` (póza
pořízení ve snímcích a o kolik se hranice kreslila vedle), `cameras` (chodí z kamer **opravdu nové
snímky**? viz níž), `backproject` (vyplatí se neuronová síť místo histogramu? čas obou převodů
barva → pravděpodobnost nad snímky ze záznamu a jak moc se liší jejich verdikt; `--truth=` měří
obě metody **proti ručně označené pravdě**, `--compare=<modely>` místo měření udělá **srovnávací
obrázek** (řádek = snímek, sloupce = vstup, histogram a každý model) — viz
[semantic-segmentation.md](semantic-segmentation.md)),
**`envelope`** (od 7. 9. 2026) — **proč plán předepsal zrovna takovou rychlost**: rozpad rychlostní
obálky na členy (odstup od překážky / přibližování k ní / hranice potvrzeně sjízdného), **uzel po
uzlu**, včetně vzdálenosti vázajícího uzlu od robota. `localplan` ukáže, *že* se robot plazí;
`envelope` ukáže *čím*. Od `LocalPlanMsg` verze 2 čte rozpad **ze zprávy** (tedy co spočítal běžící
plánovač), u starších záznamů ho **rekonstruuje** z `OccupancyGridMsg` a waypointů — grid se ze
zprávy postaví zpátky, přepočítá se pole odstupů a dráha navzorkuje stejně jako v
`LocalPathPlanner.BuildWayPoints`. Rekonstrukce se **kontroluje proti `MinClearanceM`**, které
zpráva nese od verze 1; když ta kontrola nesedí, výpis to napíše a zbytek čísel nemá smysl číst
(na `20260907-170728.rec` sedí do jedné buňky v 96,9 %). Obálka se počítá s **konfigurací ze
záznamu** (`safedist=`, `maxspeed=`, `envelope=` z výpisu `Info`), aby rozpad neodpovídal jinému
robotu; `--safedist=`/`--maxspeed=` to přepíšou pro A/B „co by bylo, kdyby". Nález, kvůli kterému
vznikl: [occupancy-and-local-planning.md](occupancy-and-local-planning.md).

**`drive`** (od 25. 9. 2026) — **co z plánu udělal regulátor a proč robot cuká**. `envelope` končí
u stropu, který dal plánovač; mezivýsledky regulátoru (`PathResult.Control`: strop z obálky dráhy,
vazba na dobu rotace, úhel na cílový uzel) jdou jen do `Debug`, takže v záznamu z robotu nejsou.
Report je **přehraje**: zprávy bere v pořadí zápisu, každý `LocalPlanMsg` postaví regulátor týmž
`PathPlanner`em a profilem jako `ARBotRuntime` (`maxspeed=` ze záznamu, `--maxspeed=` přepíše)
a každý takt (`RobotStateMsg` + `DriveCommandMsg` se stejným razítkem) na něm zavolá `Control`.
**První řádek je shoda se zaznamenaným příkazem** (na `20260925-144658.rec` 99,9 % taktů do
0,02 m/s) — bez ní by rozpad popisoval jiný regulátor. Dál: rozpad rychlosti, protifaktický příkaz
„bez brzdění na konci plánu" (stropy uzlů jen z odstupu), skoky příkazu mezi takty a kdo je udělal
(obálka / vazba na rotaci), změny znaménka rotace, nejčastější hodnoty příkazu (kvantování
diskrétního profilu), skok úhlu na cílový uzel mezi takty (s novým / se starým plánem — buzení
přeplánováním), časová osa a **dynamika rotace**: proložení modelu „mrtvá doba + 1. řád + zesílení"
mezi příkazem ω a gyrem i rotací z kol (grid search, na 300 s úseku ~15 s); `--from=`/`--to=` [s]
zúží úsek. Nálezy:
[ukoly.md](ukoly.md) `mise-freerun-pomala-mrkev-blizko`, `lp-regulator-kmitani-rotace`.
**Od 5. 10. 2026** bere profil z konfigurace v záznamu (`motionprofile=`, `motionlatency=`; záznam bez
klíče = `trapezoid`) — do té doby byl napevno lichoběžníkový, takže u jízd od 25. 9. (výchozí
`latency`) shoda vycházela jen p50 0,09–0,12 m/s mimo a celý rozpad popisoval jiný regulátor (teď
99,7–99,9 % do 0,02 m/s). Regulátor se přehrává **v soustavě plánu** (`localframe=`, odometrická póza
z `RobotStateMsg` verze 2). Poslední blok **PŘÍČNÁ CHYBA SLEDOVÁNÍ A ODSTUP ROBOTU** měří, o kolik
robot uhne z dráhy, kterou v taktu jel (rovně / v zatáčce / podle stáří plánu), a skutečný odstup
robotu od nejbližší neprůjezdné buňky posledního gridu proti `SafeDist` a `SafeDist + EdgeMarginM`,
včetně odchylky v taktech pod `SafeDist` (malá = změnila se mapa, ne sledování). Nález:
`lp-rychlostni-obalka-neridila`.

**`hold`** (od 5. 10. 2026) — **držené zastavení (`StopHold`) ze záznamu**: epizody z přechodů
`DriveCommandMsg.Held` (verze 3), pro každou rychlost před holdem, krok příkazu za takt proti rampě
`MaxAcceleration·Ts`, čas a dráha do zastavení kol, první plán po uvolnění, rozjezd (krok příkazu,
kdy se kola rozjela a dosáhla 90 % původní rychlosti) a časová osa takt po taktu (příkaz, rotace,
fúze, kola, gyro, stáří posledního plánu); `--before=` / `--after=` [s] okno osy. ⚠️ Konstanty
rampy jsou z dnešního kódu — binárky do 27. 9. 2026 měly 0,50 m/s², tedy 0,05 m/s za takt.
**`--estop`** udělá totéž pro epizody **nouzového** zastavení (`DriveCommandMsg.EmergencyStop`), tedy
rozjezd po uvolnění stopu na stanovišti. Nálezy:
`lp-drzene-zastaveni-stophold`, `lp-zastaraly-regulator-toci-na-miste`, `lp-prikaz-rychlosti-bez-rampy`,
`hw-motor-rampa-jednotky`.

**`posegps`** (od 26. 9. 2026) — **kde je póza proti GPS a proti mapě a kdo ji opravoval**.
Časová osa po oknech (`--bin=` [s], výchozí 10): odchylka pózy od GPS rozložená **podélně**
a **příčně** vůči směru jízdy, dráha z kol proti GPS, odstup pózy i GPS od mapové sítě, koridor
(oboustranný / z jedné hrany / poslaný do fúze, důvody `NoEdge` / `AmbiguousEdge`) a stavy
lokálního plánu. GPS se převádí do **runtimové** ENU přes počátek z `MapMsg`, takže odchylka je
absolutní, ne až na posun. Blok **PŘÍMÉ ÚSEKY** měří měřítko odometrie jako dráhu z kol proti
**tětivě** GPS (okno 30 s, změna směru < 3°): dráha z poloh po 0,1 s je šumem nafouknutá a ve
stání roste bez pohybu, takže by měřítko zkreslila. Nález, kvůli kterému vznikl:
[ukoly.md](ukoly.md) `lok-odometrie-obvod-kola`.

**`fusionreplay`, bloky 5 a 6 a `--set=`** (od 29. 9. 2026). `--set=klíč=hodnota;…` přepíše
hodnotu z logu (přehrát jízdu s opravou, se kterou robot nejel). Blok 5 počítá skoky pózy
(posun minus `|v|·dt` nad 0,5 m) ve variantě s koridorem a bez něj — skok, který je i bez koridoru,
koridor nezpůsobil. Blok 6 měří u každého odeslání koridoru posun **aktuální** pózy (před / po
vložení) kolmo k hraně, podél ní a v kurzu a porovná ho s limitem. Nález: `lok-koridor-skoky-pozy`.
**Blok 7** (od 1. 10. 2026) — **smaže `LocalNavigator` při skoku pózy grid?** U každého snímku
kamery (čas pořízení z indexu, snímek se nečte) se v místě snímku ve streamu zeptá fúze varianty S
na `GetStateAt(čas snímku)` jako `LocalNavigator` a pustí to `PoseJumpDetector`em postaru i ponovu
(`CheckBackwardTime`): podíl snímků s časem pozadu, mazání gridu, a kolik skoků z bloku 5 grid
smazalo. Nález: `lok-skok-pozy-nedetekce`.
**Blok 2 u přijatých cyklů** (od 1. 10. 2026) tiskne i χ² vítězné hrany, odstup pózy od její
osy, σ polohy z fúze a **|GPS − osa vítěze| příčně** — ten rozliší ulici, po které robot jel, od
souběžné (`lok-assoc-velka-sigma-soubezna-ulice`). **`--dumpassoc=auto|HH:mm:ss`** vypíše první
přijatý cyklus (od zadaného času), jehož vítěz je ≥ 10 m od pózy, se **16 nejbližšími hranami**:
odstup, rozdíl směru, veto, χ² po složkách (příčně + kurz + podélný přesah), zda se vešla mezi
`assock` kandidátů a vzdálenost GPS od přímky / úsečky hrany. **`--svg=soubor.svg`** k tomu nakreslí
okolí (síť, kandidáti barevně, póza s 1σ a směrem, dráha z přehrání i ze záznamu, GPS);
`--svghalf=` polovina výřezu [m], `--svgtrack=` délka drah ± s. Rozklad kopíruje
`EdgeAssociator.Associate` — po jeho změně ho je třeba srovnat.
**Bloky 8 a 9** (od 1. 10. 2026) — **ujede póza víc než kola, a proč?** Blok 8 přehraje fúzi ještě
třikrát (bez GPS polohy, jen kola + IMU, jen `Odo/speed`) a na přímých úsecích (okno 30 s, přímost
z GPS) tiskne párový poměr tětiva pózy / dráha z kol a integrál `V` ze stavu pro každou variantu;
dráha z kol je ověřená proti kumulativním enkodérům. Blok 9 rozebere razítka odometrie: intervaly,
rychlost po krátkém a dlouhém intervalu, integrál rychlostí „zpětně" a „dopředu" proti enkodérům
a EKF krmený jen rychlostí — z pole zprávy i z enkodérů přes okno N vzorků; u záznamu
s časem jednotky (`MotorStateBase` verze 4, `DeviceTimeMs`) navíc interval podle jednotky a jeho
rozdíl od intervalu razítek. Nález: `lok-fuze-poza-pred-koly`, viz [ekf-fusion.md](ekf-fusion.md).
**Blok 10** (od 4. 10. 2026) — **odometrická póza** (`lp-grid-odometricka-soustava`, fáze 1).
(a) Kolik korekcí se dnes promítá do gridu: za okno W = 5 / 10 s posun obsahu gridu proti robotu
**bez pohybu**, tedy `|g(t) − T(t−W)·o(t)|` (kde je robot podle fúze teď proti tomu, kde by byl,
kdyby se od `t−W` nic neopravilo), pootočení a poměr k ujeté dráze — S koridorem i BEZ něj.
(b) Únik korekcí přes rychlosti: posun odometrické pózy plné fúze proti variantě krmené jen
`Odo/*`, `IMU/gyro` a `VIO/yawrate` za totéž okno, v rámci pózy na jeho začátku — horní mez,
obsahuje i GPS rychlost. Odometrickou pózu bere z přehrané fúze, takže jde pustit i na záznamy
s `RobotStateMsg` verze 1.

**`compassab`** (od 1. 10. 2026) — **A/B podlahy a škrcení kurzu z kompasu** nad jednou jízdou.
Přehraje fúzi (táž příprava jako `fusionreplay`) ve variantách `imuheadingstd` 5 / 0 ×
`imuheadinghz` 1 / 0, s korekcemi z koridoru (jak jelo) i bez nich, a kurz každé varianty porovná
se **směrem posunu GPS polohy** (tětiva ±1 s, přímočaře, nad `--minspeed=` 0,8 m/s; nezávislá
reference), s GPS kurzem a s IMU yaw, zvlášť po směrech posunu (V/S/Z/J). Řádek „IMU yaw" je
kompas sám. Ověřuje se proti `RobotStateMsg` varianta, se kterou se jelo. Nález:
`lok-kompas-sigma-podlaha`, viz [ekf-fusion.md](ekf-fusion.md).

**`chybyab`** (od 24. 11. 2026) — **A/B biasu gyra a detekce klidu** (`ekfgyrobias=`, `ekfstill=`;
fáze 1 [plan-ekf-chyby-senzoru.md](plan-ekf-chyby-senzoru.md)). Přehraje fúzi ve variantách jak
jelo / + klid / + bias gyra / obojí / syrové gyro. Tiskne:
1. kurz proti směru posunu GPS polohy;
2. **kurz bez absolutních referencí** od `--dr=` (výchozí polovina jízdy), tedy bez kompasu,
   celého GPS, koridoru, `Odo/rate` a VIO. Sklon chyby v °/min × 60 je chyba biasu gyra, se
   kterou fúze integrovala;
3. bias gyra po minutách proti mediánu kompenzovaného gyra v oknech klidu.

**`kompasab`** (od 24. 11. 2026) — **A/B biasu kompasu jako stavu EKF** (`ekfcompassbias=`; fáze 2
téhož plánu). Varianty:
- V0 jak jelo a V1 bias 4°/600 s (od 29. 11. 2026 vždy bez pojistky);
- V1p = V1 + pojistka `ekfcompassalarmdrop` (od 29. 11. 2026, rozdíly proti V1);
- V0n a V2 bez koridoru;
- V3 bez zmrazení ve stání;
- V4 τ 300/1800 s a σ 2,5/6°;
- V5 Soft brána na kompasu;
- V6 σ GPS kurzu ×2,5;
- V8 + bias gyra a klid.

Měřítka:
- **M1** kurz proti směru posunu GPS (rozdíl |p50| a p90 proti základu);
- **M2** po směrech jízdy (konstanta a půlrozdíl protilehlých směrů);
- **M3 hold-out**: bloky `--holdout=` 60 s bez GPS a bez koridoru, kompas zůstává; měří
  predikci, ne fit;
- **M6** kurz v oknech klidu ≥ 60 s;
- **M10** shoda V0 se záznamem;
- **M11** alarmy `CompassBiasAlarm`;
- bias po minutách proti empirii `IMU yaw − směr posunu` ve stejných bodech, se `sd(z)`.

Co neměří (reference z koridoru, chyba po obrátce), vypíše na konci.

**`kompasab --jenm8`** (od 24. 11. 2026) — **M8: kolik chyby reference z koridoru skončí v biasu
kompasu** (otázka O4 téhož plánu). Přehraje fúzi bez biasu (V0) a s ním (V1), obě i s vnesenou
chybou (`--delta=` 2°), a V2 bez koridoru. Vnesená chyba je dvojí: typ mapa = úsek pootočený
kolem svého středu (mění se kurz i příčné měření), typ kamera = jen kurz. Tiskne:
1. **přenos** vnesené chyby do kurzu a do biasu po kategoriích: s koridorem, v mezerách 10–60 s
   a nad 60 s, stání do 30 s a déle. Kategorii určují obě varianty. Vzory: všude +δ, všude +5°,
   ±δ podle úseku (s odezvou podle doby od změny znaménka) a +δ jen do kurzu;
2. **chybu azimutu mezi úseky bez GPS**: skok `kurz koridoru − ∫gyro` na přechodu mezi úseky
   proti témuž skoku uvnitř úseku se stejnou stavbou oken (15 s, 7 s od kraje úseku). Bias gyra
   za jízdy bere z GPS, ne z mapy, a tiskne i měřítko gyra proti GPS. Skok roste s úhlem lomu
   mapy, takže je to horní mez chyby mapy;
3. **skok biasu** na přechodu ve V1 a ve V2;
4. **společný posun** kurzu koridoru proti směru posunu GPS po druzích koridoru.

`--set=` přehraje jízdu s jiným nastavením (jako `fusionreplay`), třeba se současným profilem
koridoru. Strojové řádky `M8A|` … `M8G|` sbírá **`m8souhrn <adresář>`** (jeden `.txt` na jízdu):
souhrn přes jízdy, interval spolehlivosti z bootstrapu přes jízdy a permutační test.
⚠️ Vážený medián přes jízdy padá často na jedinou jízdu, proto souhrn tiskne i tabulku po jízdách.
Výsledky: [plan-ekf-chyby-senzoru.md](plan-ekf-chyby-senzoru.md), fáze 2, O4.

**`rozkladkoridoru`** (od 24. 11. 2026) — **rozklad posunu kurzu koridoru na chybu směru hran
a chybu azimutu mapy** (`vid-kalibrace-kamer-bias`). Tiskne tři bloky:
1. **chybu směru hrany bez GPS a bez mapy.** Z `dd/ds = sin φ` v oknech `--okno=` 8 m se počítá jen
   z přímky kamery, která zprávu spustila (index záznamu). Před výpočtem se data robustně čistí a běh
   se dělí na skoku odstupu. Dráha a kurz jsou z odometrické pózy přehrané fúze. `--yawtest=1`
   pootočí přímky levé kamery o 1° kolem kamery (test se známou odpovědí);
2. **chybu azimutu mapy** po průjezdech úseků: azimut − (GPS tětiva + `asin(Δd/Δs)`), u toho
   i varianta s Dopplerem;
3. **posun proti GPS**, který slouží jako srovnání s M8.

**`rozkladsouhrn <adresář>`** sbírá výstupy (jeden `.txt` na jízdu) a počítá tři věci:
- model s pevnými efekty jízdy nad surovým odhadem: konstantní člen jízdy, závislost na vzdálenosti
  hrany, účinná páka zakřivení a otáčení;
- závislost na vzdálenosti mezi jízdami;
- chybu mapy po úsecích přes jízdy (před a po 29. 9.) a rozklad posunu po jízdách.

**`rozkladkoridoru --snimky`** body hran přepočítá ze snimků přes `ColorPixelTo3D`. Pracuje
s uloženými pixely hran, hloubkovým obrazem a popisem projekce. Vlastní hranu každé kamery pak
proloží znovu přes `CorridorFinder` a výsledek vypíše po variantách projekce levé kamery:
- `S0` jak jelo; musí zopakovat body robota, kontrola se tiskne;
- `S1` hlavní bod barvy;
- `S2` navíc extrinsiky;
- `S3` celá oprava `vid-leva-kamera-hlavni-bod`;
- `R3` tatáž změna vnesená do pravé kamery (kontrola citlivosti).

Řádky `KRW|` nesou jízdu jako `jízda@varianta`. Před `rozkladsouhrn` je potřeba je rozdělit do
adresářů po variantách. Volba `--krok=` čte každý n-tý snímek (snímek má ~1,5 MB).

Záznam se `swapproj=fixed` (od 24. 11. 2026) už nese opravenou projekci levé kamery. `S0` je pak
oprava a `S1`–`S3` by ji otočily podruhé, proto se počítá jen `S0` a `R3`. Stejně to poznají `montaz`
(jen varianta A) a `projekce` (vypíše, se kterou projekcí se jelo).

⚠️ Konstantní člen není absolutní natočení kamery, obsahuje i posuny segmentace. Výsledky:
[map-correlation-localization.md](map-correlation-localization.md), „Rozklad posunu kurzu koridoru“.

**`assocwhy`** (od 29. 9. 2026) — **s čím vítězná hrana při přiřazení soutěží?** Přepočítá
`EdgeAssociator` nad zaznamenanými cykly koridoru (oboustranný **i jedna hrana**, na rozdíl od
`assocreplay`), rozloží ho na jednotlivé hypotézy a u nejednoznačných tiskne, kdo je druhý: jiná
cesta, nebo sousední / vzdálenější úsek **téže** cesty, jeho vzdálenost od pózy a **podélný
přesah** (o kolik póza leží za koncem jeho úsečky). Přidá protifakt s přesahem v χ² a shodu
vybrané cesty s GPS. Měřidlo se nejdřív ověřuje proti verdiktům v záznamu. Parametry mají
odpovídat jízdě: `--map=` (povinné), `--floorhdg=` (5), `--margin=` (4), `--roadwidth=` (3),
`--singlestd=` (1), `--maxedge=` (∞; do 26. 9. 2026 jel robot s 8) a `--jelfloorlong=` (0; od
29. 9. hodnota `assocfloorlong=` z logu). `--floorlong=` (3) je podlaha protifaktu. Blok
KONTROLA IMPLEMENTACE pouští skutečný `EdgeAssociator` a musí dát tentýž verdikt jako protifakt.
Od 4. 10. 2026 `--k=` (kandidátů v protifaktu, 0 = všechny hrany, výchozí) a `--jelk=` (s čím se
jelo, výchozí 4); při `--k≠4` přibude blok **ZMĚNY PROTI 4 NEJBLIŽŠÍM ÚSEKŮM** s přechody verdiktů
a příklady cyklů (vítěz, odstup, χ², zda u GPS, druhý kandidát). Nález, kvůli kterému vznikl: [ukoly.md](ukoly.md) `lok-assoc-sousedni-usek`.

**`wedge`** (od 12. 9. 2026) — **je před robotem klín, ve kterém chybí semantika?** Zorná pole
barvy se ve směru jízdy nemusí překrývat, takže přímo před robotem zůstane pruh, kam barva nikdy
nedosáhne; buňka je pak `Unknown`, ačkoli hloubka o ní ví. Tiskne tři věci: **zorná pole
z intrinsik v záznamu** (tedy z toho, co kamera opravdu hlásila — takhle se našlo, že barva má při
640×480 jen **55°**, ne katalogových 69, a že mezi kamerami zbývá **3,7°**), **rozpad buněk podle
příčiny a podle azimutu** v tělesovém rámci (klín se pozná tím, že „chybí jen semantika" má
maximum u nuly a **roste se vzdáleností**) a **dopad na rychlost** — na čem se paprsek vpřed
skutečně zastaví a co by udělala léčba (`WedgeFiller` se pustí nad týmž gridem, takže se neměří
replika, ale ten kód, který poběží na robotu). Tímhle se ukázalo, že mechanismus sedí, ale zisk je
**+0,8 %** a hlavní brzdou je **chybějící geometrie (40,7 % zastavení)**, ne semantika
(20,0 %). `--wedgefill=<stupně>` a `--wedgeconf=` pro A/B, `--limit=<n>` kolik gridů vzorkovat.

**`bumps`** (od 22. 9. 2026) — **hrboly pod robotem**: najíždí na tutéž nerovnost zadní pasivní
kolo o *rozvor* později než přední náprava, a klopí se robot víc, když zrovna brzdí? Měřidlo
k záměrům `lp-drsnost-povrchu-rychlostni-strop` a `lp-reflex-klopeni-zadni-kolo` — obojí stojí na
předpokladu, že **první ráz ohlašuje druhý**, a ten se měl změřit dřív, než se sáhne na mapu nebo
na řídicí smyčku (poučení z `VAlong`, 7. 9. 2026). Bloky: **znaménka** (rozhodčím je gravitace, ne
úvaha — viz níž), **rozvor autokorelací energie klopení v dráze** (bez prahů), **ozvěna po silném
rázu** (spike-triggered average — citlivější, protože průměruje jen přes skutečné rázy),
**párování špiček** s poissonovskou nulovou hypotézou, **klopení podle toho, co smyčka právě
dělala** (přirozený experiment pro `k`), **závislost na rychlosti** a **držení drsnosti přes delší
úsek**. `--ds=` krok mřížky v dráze, `--hp=` šířka horní propusti (0 = kontrolní běh bez ní),
`--madk=` práh špičky, `--pairlo=`/`--pairhi=` okno párování.
**`--from=` / `--to=`** (`HH:MM:SS` podle hodin v záznamu, nebo sekundy) omezí měření na jeden
úsek a **`--detail=<n>`** k němu vypíše **syrový průběh** n nejsilnějších událostí — rychlost
klopení proti *ujeté dráze*, takže se odstup dvou rázů čte přímo v metrech.
⚠️ **Tohle není kosmetika, ale často jediný způsob, jak odpověď vůbec dostat:** pár skutečných
zakopnutí se v průměru přes stovky metrů běžné jízdy utopí (v Kole 3b je úsek s kořeny 2,8 %
dráhy a celozáznamový průměr v něm nenajde nic, co v něm samotném vidí obě metody). Když člověk
ví, *kdy* se něco stalo, má se měřidlo ptát tam. Konvence (blok 1) se přitom počítají **vždy
z celého záznamu** — na krátkém okně je klidových vzorků málo, osy se nerozliší a výběr by padl
na jinou osu než nad celým záznamem, jen s varováním.
⚠️ **Dvě pasti, na které měřidlo samo upozorňuje:** obvod kola je **0,508 m**, tedy týž řád jako
rozvor, takže periodický jev od kola vypadá jako ozvěna hrbolu (rozliší je harmonické — tiskne se
celá křivka, ne jen vrchol); a **procento spárovaných špiček nic neznamená**, když je špička každých
0,5 m a okno je 1 m široké — proto se vedle něj tiskne, kolik by jich vyšlo **náhodně**.
**`--depth=<n>`** odpovídá na otázku **„byla nerovnost vidět v hloubkové kameře dřív, než na ni
robot najel?"** — přečte snímky a podívá se, co polární grid hlásil o *místě, kde robot později
zakopl*, dokud bylo ještě před ním, proti kontrolní skupině obyčejných míst. ⚠️ Dlouho se to vedlo
jako nezodpověditelné („grid svou drsnost do záznamu neposílá"); **grid je ale v záznamu uvnitř
`CameraFrame`** (`CameraFrame.Grid`, FormatVersion 2) i se `StdZ`, `MeanZ`, `MaxZ` a třídou buňky. Výsledky: [occupancy-and-local-planning.md](occupancy-and-local-planning.md),
sekce „Hrboly a klopení".

`types`.

### `log`: co aplikace při běhu hlásila

Vypíše zprávy `Info` ze záznamu, tedy textový log, který tam posílá `TraceInfoBridge`. Že je
debugovací výstup součástí nahrávky, tenhle dokument tvrdí od začátku — ale **nebylo ho čím
přečíst**; kdo chtěl vědět, co aplikace na zařízení hlásila, musel do journalu, který po reinstalaci
nebo přetečení nemusí existovat, zatímco `.rec` leží na disku.

```bash
dotnet run --project Src/ARBot.Analyze -p:Platform=x64 -- log records/<zaznam>.rec --filter=T265
```

⚠️ **Log v záznamu začíná až Runem** — most se připojuje v `ARBotRuntime.Start`, takže všechno, co
hardware hlásí při startu (připojování kamer, hledání portů), do `.rec` nedojde. Právě to je přitom
zajímavé, když senzor chybí. Konfigurace a verze se proto po připojení mostu **zopakují** (5. 9.
2026); u hardwaru to zatím vyřešené není.

### `cameras`: chodí z kamer opravdu nové snímky?

Pro každou kameru: kolik snímků, jak rychle za sebou, **kolik z nich je různých obrazů** (otisk
pixelů zvlášť pro barvu, hloubku a „cestu z RGB"), nejdelší série totožných — a **kolik různých
razítek** jednotlivé streamy nesou.

**Nač to je:** kamera, která hlásí `OK` a přitom posílá pořád tentýž obraz, je ta nejhorší porucha —
zvenčí je všechno v pořádku (snímky chodí, stáří nízké, panel zelený), ale robot se řídí podle
nehybné fotky. Ani počet snímků, ani jejich stáří to neodhalí; musí se porovnat **obsah**.

```bash
dotnet run --project Src/ARBot.Analyze -p:Platform=x64 -- cameras records/<zaznam>.rec --limit=60
dotnet run --project Src/ARBot.Analyze -p:Platform=x64 -- cameras records/<zaznam>.rec --skip=6300 --limit=60 --png=/tmp/konec
```

`--skip` pustí rozbor na **konec** dlouhého záznamu („zamrzlo to hned, nebo až za půl hodiny?"),
`--png=<prefix>` uloží první snímek každé kamery — zamrzlý obraz je potřeba **vidět**, jinak nejde
rozlišit „stream se nikdy nerozjel" (černo, šum) od „jeden skutečný snímek a pak už nic".

`--vypadky` (od 26. 9. 2026) místo souhrnu vypíše **časovou osu výpadků přes celý záznam**: pro každou
kameru epizody bez snímku delší než `--gap=` (výchozí 1 s) a epizody, kdy stála barva / hloubka /
razítko barvy z driveru / cesta z RGB déle než `--freeze=` (výchozí 1 s), s časem od prvního snímku
(pro dohledání ve videu) a souhrnem. Čte všechny snímky, nad Kolem 3b (44 GB) to trvá minuty.

```bash
dotnet run --project Src/ARBot.Analyze -p:Platform=x64 -- cameras records/<zaznam>.rec --vypadky --gap=0.5 --freeze=0.5
```

**Razítka streamů rozhodují, KDE je vada.** Když stojí razítko barvy, nedodává snímky librealsense
(nebo senzor) a naše kopie je v pořádku; kdyby se razítko hýbalo a pixely ne, byla by chyba
v kopírování v driveru. Přesně takhle se 6. 9. 2026 diagnostikovala **zamrzlá barva pravé D435**
(viz [hardware.md](hardware.md)).

⚠️ **Od 15. 9. 2026 jsou ta razítka v základně `TimeBase`, ne v hodinách kamery.** Do té doby se
počítala jako `epocha 1970 + offset časové zóny + ms z kamery`, tedy **druhá časová základna**
v záznamu — a navíc závislá na časové zóně stroje, který záznam pořídil. Pravidlo projektu zní
*všechen čas vychází z `TimeBase`* (CLAUDE.md); nález auditu.

**Rozbor se tím nemění a nesmí měnit:** `DeviceClockAnchor` ukotví jen **počátek** (první snímek
dostane `TimeBase.Now`) a přírůstky zůstávají z kamery, takže **zamrzlé razítko zůstane zamrzlé** —
což je jediná vlastnost, na které ta diagnostika stojí. Nově jsou ale razítka streamů porovnatelná
se zbytkem záznamu. ⚠️ Po restartu pipeline se kotví znovu (hodiny kamery začínají odjinud),
takže **absolutní hodnota napříč reconnectem nic neříká** — čte se rozdíl, ne číslo.

### `sigma`: je σ korelace s mapou poctivá?

Porovná **hlášenou** nejistotu se **skutečným rozptylem** chyby proti známé odpovědi — test č. 1
z fáze 4 a jádro otevřeného úkolu „honestní σ".

```bash
dotnet run --project Src/ARBot.Analyze -p:Platform=x64 -- sigma Records/<zaznam>.rec --truedx=-0.60 --truedy=0.40
```

Známou odpověď dodá **tuze posunutá** mapa: robot jede podle `map=OSM/SyntetickyRovny.osm`, kamery
renderují z `visionmap=OSM/SyntetickyRovnyPosunuty.osm` (posun +0,60 E / −0,40 N), takže korelátor
**musí** ohlásit `(−0,60, +0,40)`. Záznam se vyrobí takhle:

```bash
ARBot.exe selftest=true st_seconds=45 st_record=true no_uart=true virtualhw=true mapcorr=true mapcorrsend=false map=OSM/SyntetickyRovny.osm visionmap=OSM/SyntetickyRovnyPosunuty.osm goal=50.028999979,14.522232996
```

Od 25. 8. 2026 večer je **honestní σ výchozí stav**, takže tenhle běh měří opravený estimátor; pro
A/B proti původnímu chování s konstantní `α` se přidá `mapcorrref=0`. Report tiskne informativní
důkaz v **m²·log-odds** a podíl informativních buněk dopočítá z rozlišení gridu, které si vezme
z prvního `OccupancyGridMsg` v témže záznamu.

Report dává **čtyři bloky** a je důležité je nesplést:

1. **Poctivost σ surově** — hlášená σ proti rozptylu chyby proti *posunu mapy*. Historická metrika;
   obsahuje i vlastní chybu fúze, takže vypadá o dost hůř, než jak si korelátor stojí.
2. **Poctivost σ po odečtení vlastní chyby fúze** — to je JEHO chyba. Korelátor hlásí posun proti
   **odhadu** pózy, takže správná odpověď je `(−posun mapy) + (pravda − odhad)`; druhý člen se bere
   z `GroundTruthMsg` a `RobotStateMsg` interpolovaných v čase cyklu. Bez tohohle bloku se chyba
   fúze účtuje korelátoru (naměřeno 25. 8. 2026: vychýlení 0,191 → 0,018 m).
3. **Normovaná chyba `z = chyba / σ TOHO cyklu`** — nejpřísnější test. σ se cyklus od cyklu mění 3×
   a velké chyby padají právě na cykly s velkou σ, takže poměr souhrnného rozptylu k *mediánu* σ
   je zavádějící. Poctivá σ dá `sd(z) = 1` a `|z| > 2` u ~5 % cyklů.
4. **Časová korelace mezi cykly** — slotovaná autokorelace chyby a z ní činitel nadsazení informace
   `1+2Σρ` a dekorelační čas. Hlásí i to, jestli se korelace v měřeném okně **vůbec rozpadla** —
   když ne, je to dolní hranice a je potřeba delší úsek.

`--skip=<s>` zahodí prvních `<s>` sekund. Rozjezd je jinak vidět jako transient (chyba odeznívající
z 0,50 na 0,05 m), ale pozor — **většina toho transientu je usazující se fúze**, ne korelátor, takže
po odečtení podle bodu 2 tam žádný transient není a `--skip` obvykle netřeba.

⚠️ **Tři kontroly, které report tiskne a bez kterých čísla nic neznamenají** — všechny tři už jednou
zachránily od špatného závěru:

- **Kde robot skutečně jel** (ground truth). Robot jede podle toho, co *vidí*, takže se může
  vycentrovat na vizuálně vnímanou cestu a fyzicky ujet — pak posun mezi gridem a mapou roste a není
  to chyba korelátoru. V měřených bězích ujel příčně 0,027 m, tedy zanedbatelně.
- **Úhel těsné osy.** Na cestě vedoucí na východ musí být 90°. Je známá vada, že bývá vychýlená.
- **`Dx`** musí být 0,000 — podélná složka je na rovné cestě nepozorovatelná.

Výsledky a rozbor: [map-correlation-localization.md](map-correlation-localization.md#honestní-σ-první-měření-a-oprava-25-8-2026).

### `corrections`: co korekce skutečně dělají, když se pustí naostro

Podmínky 2 a 3 (rychlostní limit na aplikovanou korekci, strop na nesouhlas s GPS) jsou poslední dvě
věci, které gatují pustit korekce naostro — a obě byly jen návrh. Tenhle report má dát číslo, ze
kterého se dá vyjít; volit velikost limitu odhadem je tady už osvědčená cesta do zdi.

```bash
dotnet run --project Src/ARBot.Analyze -p:Platform=x64 -- corrections Records/<zaznam>.rec
```

Tři bloky:

- **Aplikovaný krok pózy** — o kolik póza přetekla to, co vysvětlí rychlost. Měří se **provozní
  logikou** (`PoseJumpDetector`), takže číslo odpovídá tomu, kdy se opravdu zahodí grid. `MaxOffsetM`
  omezuje *naměřený* posun, ne aplikovaný krok.
- **Gating a NIS podle zdroje** — počty přijato / zamítnuto / pozdě, rozdělení NIS a **σ z `DiagR`**.
  Ta σ je tam podstatná: bez ní nejde říct, *proč* je NIS nízké — jestli je měření přesné, nebo jen
  přiznává velkou nejistotu. Právě tím se ukázalo, že GPS (σ 1,5 m) nemůže sloužit jako nezávislá
  kontrola proti korelaci (σ 0,088 m).
- **Chyba pózy proti ground truth** — jediný ukazatel, který říká, jestli to pomohlo.

Potřebuje `measdiag=true` (jinak nejsou `MeasurementDiagMsg`) a pro poslední blok simulaci
(`GroundTruthMsg`). A/B se dělá přepínačem `mapcorrsend=` / `corridorsend=`.

> ⚠️ **„Pomohly korekce?" nelze měřit nad posunutou mapou.** Se `visionmap=…Posunuty.osm` je správné
> chování korelátoru *odejít od pravdy* o velikost posunu, takže chyba pózy vzroste — a není to vada.
> K téhle otázce musí být `visionmap` = `map` a skutečný drift (`wheelslip=`, `imubias=`). Posunutá
> mapa je naopak to správné prostředí pro `sigma`, kde jde o známou odpověď.

### `freerun`: jela mise v pravé polovině koridoru?

```bash
dotnet run --project Src/ARBot.Analyze -p:Platform=x64 -- freerun Records/<zaznam>.rec --axisy=0 --truewidth=2.0
```

Tři bloky, a je podstatné je nesplést:

1. **Měla mise co sledovat** — podíl cyklů, kde mrkev vznikla z koridoru, a rozpad důvodů. Bez toho
   nic dalšího neváží: mise se může „držet vpravo" perfektně na dvou procentech cyklů.
2. **Drží mise svůj vlastní cíl** — `Lateral` proti požadovanému `−Width/4`. Pozor, měří se **tím
   samým koridorem**, který mrkev pokládal, takže je to trochu kruhové.
3. **Proti pravdě** — `--axisy` a `--truewidth` zadají skutečnou osu a šířku, takže se příčná poloha
   porovná s ground truth. Nekruhové, ale jen v simulaci. Pro `OSM/SyntetickyRovny.osm`:
   `--axisy=0 --truewidth=2.0`.

⚠️ **Rozjezd je v průměru zahrnutý a kazí ho** — robot startuje na ose, takže první sekundy se teprve
srovnává. Report proto tiskne i **poslední čtvrtinu běhu** zvlášť; zajímá p50 a konec, ne průměr.

### `heading`: nesedí absolutní reference kurzu?

Dá tři absolutní kurzy vedle sebe proti **pravdě**: `IMU yaw`, `GPS kurz` (course over ground)
a odhad fúze. Odpovídá na otázku, jestli je bias kompasu observabilní **bez mapy**.

```bash
dotnet run --project ARBot.Analyze -p:Platform=x64 -- heading Records/<zaznam>.rec
```

Tiskne i to, **koho odhad následuje** (`odhad sedí na IMU na N %`) — blízko 100 % znamená, že
kompas kurz *definuje*, ne že ho jen váží. A dopočítá, kolik vzorků je potřeba na rozlišení biasu
od šumu GPS kurzu na 3σ.

⚠️ **Vzorky pod prahem rychlosti se zahazují** — kurz nad zemí je `atan2` z vektoru rychlosti, takže
při stání je to rovnoměrně rozdělený úhel. Report proto tiskne i **skutečnou rychlost robota**: bez
toho by „GPS kurz n=0" šlo splést za vadu senzoru, i když robot jen stál.

> **Past, která stála hodinu:** `GPSState` nebyl v katalogu zpráv analyzátoru, i když `IMUState`
> tam je. Index GPS ukazoval (`types` hlásilo 225 zpráv), ale `Read` vracel `null` — takže se to
> tvářilo jako chybějící senzor v simulaci. Opraveno v `ARBot.Analyze/RecordFile.cs`; tentýž seznam
> má aplikace v `ARBotRuntime.BuildCatalog`.

#### Nad záznamem ze zařízení (bez ground truth) — čtyři další bloky (6. 9. 2026)

Když záznam pravdu nenese, není to důvod tisknout jen „rozpor dvou referencí je *X* stupňů“.
Střední rozpor totiž říká jen **že** něco nesedí — ne **co** a **kde**. Přibylo proto:

1. **Závislost rozporu na kurzu.** Tabulka po oktantech kurzu a tři modely vedle sebe:
   `yaw = +kurz + a` (konstantní posun — deklinace, rámce, montáž), `yaw = -kurz + a` (**otočené
   znaménko** — záměna azimut × matematická orientace) a `yaw = konst` (zamrzlý kompas). Vyhrává
   ten s menším zbytkovým rozptylem.
   ⚠️ **Harmonický rozklad (tvrdé/měkké železo) se počítá až při 5 z 8 obsazených oktantech** — na
   dvou shlucích kurzu by pětiparametrický proklad vydal číslo, které není měřením. **Rozlišit
   železo jde jen na projeté smyčce.** Pozor i na to, že při dvou směrech jízdy o 180° je
   **měkké železo od konstantního posunu nerozlišitelné** (2 periody na otáčku → v obou směrech
   stejná hodnota); tvrdé železo se naopak pozná — v protisměru má opačné znaménko.
2. **Koho odhad fúze následuje** — `odhad - IMU yaw` a `odhad - GPS kurz`. Bez pravdy to jde právě
   proto, že se reference rozcházejí: odhad může sedět jen na jedné. To je kurz, který je vidět
   v mapovém pohledu a podle kterého se řežou mrkve.
3. **Kontrola GPS kurzu třetí cestou** — směrem, kterým se posunula **poloha**. Poloha a rychlost
   jsou v přijímači jiná větev řešení, takže když Dopplerův kurz sedí na směr posunu, je GPS jako
   reference potvrzená a zbývá IMU. Okno se skládá na **vzdálenost** (1,5 m), ne na čas — při stání
   je směr posunu šum.
4. **Syrové magnetické pole** — `|B|`, **sklon (inklinace)** a kurz přepočtený z pole znovu, mimo
   atitudový filtr VN. Velikost i sklon jsou v daném místě **konstanty** (v ČR ~0,49 G a ~66° dolů),
   které se s otočením robotu nemění — když kolísají, je porušené **pole** a yaw nemá z čeho vyjít
   správně; když jsou v pořádku a přesto nesedí kurz, je vada až **za** magnetometrem.
   **Svislice se bere z akcelerometru**, ne z atitudy senzoru — jinak by se do „nezávislého“
   přepočtu vrátil právě ten yaw, který se má ověřit. Zrychlení se klouzavě průměruje přes ±0,5 s
   (gravitace je jeho nízkofrekvenční část; jednotlivý vzorek je na trávě nepoužitelný) a práh se
   bere kolem **mediánu** `|a|`, ne kolem tabulkového *g* — jinak by chyba měřítka akcelerometru
   utnula celý záznam a report by mlčel místo toho, aby to řekl.
   Pozn.: v binárním výstupu VN je to pole `Mag`, tedy hodnota **po** palubní kompenzaci HSI —
   vada palubní kalibrace se v těch číslech projeví.

`--csv=<cesta>` vysype párované vzorky (čas, IMU yaw, GPS kurz, rychlost, rozpor), aby šlo číslo
ověřit i mimo nástroj.

Report **čte jen zprávy, které potřebuje** (`IMUState`, `GPSState`, `RobotStateMsg`,
`GroundTruthMsg`) — snímky kamer tvoří 99,9 % objemu záznamu, takže bez toho trval jeden průchod
12GB záznamu **minuty místo 1,3 s**.

### `gps`: proč se stojícímu robotu hýbe poloha

```bash
dotnet run --project Src/ARBot.Analyze -p:Platform=x64 -- gps records/<zaznam>.rec
```

Měření, které má **rozhodnout mezi několika léčbami**, ne je ilustrovat — ke každému kandidátovi
vydá číslo a k němu prahovou hodnotu.

**Klíčový trik: stojící robot dává pravdu zadarmo.** Skutečná poloha je po dobu stání
**konstanta** (neznámá, ale konstantní), takže odchylka fixu od průměru segmentu je čistá chyba
GPS — bez jakékoli ground truth. Totéž platí pro odhad fúze: cokoli, co se v něm za tu dobu
pohne, je chyba.

⚠️ **Stání se poznává z ENKODÉRŮ** (`MotorStateBase` nese kumulativní ujetou dráhu kol v metrech),
ne z `V` ve stavu fúze — to je odhad, tedy právě ta veličina, která se měří. Jinak by bylo celé
měření kruhové.

Čtyři bloky:

- **A1 — táhne GPS stojícího robota?** Ujetá dráha odhadu, hlášená σ z `Covariance`, a hlavně
  **efektivní Kalmanovo zesílení** z regrese kroku odhadu na innovaci (`ΔX = K·(fix − X) + K·c`;
  úsek pohltí neznámý posun mezi naší a runtimovou ENU, takže se nemusí znát `GeoReference`).
  ⚠️ **Prahovat se nesmí na syrovém `K`** — je to zesílení na **jednu opravu**, takže jeho význam
  závisí na kadenci. Rozhoduje `τ = 1/(K·f)` proti době stání.
- **A2 — je chyba GPS časově korelovaná?** Autokorelace odchylky od průměru segmentu
  (dekorelační čas) a **průměrovací křivka**: sd průměru z N po sobě jdoucích fixů proti
  `sd/√N`. Činitel nadsazení nad 1 znamená, že filtr považuje za nezávislá měření, která
  nezávislá nejsou — táž past jako `MinPeriod` u `MapCorrelator`.
- **A2b — platí ten dekorační čas i za jízdy?** Referenční dráha, tuhé zarovnání na dráhu
  z GPS (2D Procrustes: posun, rotace a měřítko) a autokorelace zbytku. **Od 13. 10. 2026**
  (vady nalezené 7. 10., výsledky [ekf-fusion.md](ekf-fusion.md#za-jízdy-přeměřeno-opraveným-měřidlem-13-10-2026)):
  - **pět referenčních drah vedle sebe** — dráha z kol a kurz z gyra VN100 (`gyro`), ze syrového
    gyra minus bias z oken klidu (`gyroraw`, záznamy od 24. 9.; medián každého okna, mezi okny
    lineárně, bez vzorků, kde kompenzované gyro hlásí otáčení proti mediánu svého okna — 29. 9. se
    v „klidu" z enkodérů otáčelo rukou), z integrálu `ω` fúze (`fuze`), z rozdílu kol (`kola`,
    do 13. 10. jediná) a **dráha z rychlosti GPS** (`doppler`: `Speed` a kurz pohybu, bez kol a gyra).
    Hlavní vybírá `--kurz=auto` (výchozí): odometrická s nejmenším zbytkem **mezi drahami
    se srovnatelným pokrytím** (≥ 95 % doby nejdelší a stejný počet úseků — RMS nad kratšími úseky je
    menší už tím, že se líp zarovnají). Kurz fúze se
    nepoužívá — nese GPS kurz, koridor i kompas. ⚠️ Doppler **není čistá reference ani dolní mez**:
    má vlastní chybu (šum rychlosti, kurz při malé rychlosti), a chybu společnou s polohou neuvidí;
  - úsek se **dělí na přerušení dat** (mezera / nemožný skok enkodérů, mezera gyra a GPS, vždy
    + 1 s ochrany) a ořízne se na pokrytí zdroje kurzu; tabulka přerušení je ve výpisu;
  - jen fixy, které **pustila brána fúze** (`--brana=0` = všechny platné), počet vyřazených se tiskne;
  - lokální ENU na **elipsoidu WGS84** (dřív koule — anizotropie 0,28 %, zarovnání ji nepohltí);
  - `T_d` jemně (interpolace přechodu 1/e, dřív řídká řada lagů) a **kalibrace měřidla**: Monte
    Carlo AR(1) na téže geometrii pro `T_d` 10 s … 1 000 s a náhodnou procházku, 96 pokusů na řádek;
    výsledek je **pásmo** p10–p90 z kvantilů **monotonizovaných** přes `T_d` s hranami
    **interpolovanými** mezi řádky; pásmo od prvního řádku je „zdola neomezeno" (pod 10 s se
    netestuje), horní hrana se nehlásí v **plató** (medián od náhodné procházky k nerozeznání),
    bod jen kde medián prokazatelně roste, a „nad p90 všech řádků" je jednostranný test na ~10 %.
    ⚠️ Dvě dřívější verze z 13. 10. (tabulka do 300 s a „strop" jako nejvyšší medián; pásmo jako
    množina řádků) dávaly šum — jejich čísla neplatí. Táž kalibrace (s odečtem průměru) je i u
    **stání** v A2, které teď bere tytéž fixy (s branou) a dělí segment na mezerách GPS nad 1 s;
  - horní mez **rychlé složky** (`T_d` ≤ 5 / 10 s) jako podíl rozptylu i jako RMS a **přírůstky
    zbytku za τ** — mez RMS z přírůstku za 10 s (`/ 1,12`) na pomalém driftu reference nezávisí
    (drift ji jen uvolní), pokud je chyba reference na GPS nezávislá;
  - rozbor zvlášť proti hlavní dráze a proti Doppleru, souhrn a srovnávací tabulka všech drah;
    nezávislých vzorků je `doba / 2·T_d` (integrál autokorelace AR(1) přes obě strany).
    ⚠️ **`T_d` zbytku není `T_d` chyby GPS** — chyba reference ho posouvá oběma směry (pomalý drift
    prodlužuje, rychlá chyba zkracuje; 14. 9. tytéž fixy 12,5 s proti Doppleru a 51,3 s proti gyru).
    Na referenci nezávislá je jen mez z přírůstků; oddělit chybu GPS by šlo „three-cornered hat"
    nad dvěma nezávislými drahami (zatím není).

  ⚠️ Součástí je **kontrola délkou okna**: totéž měřidlo se pustí na data ze stání nakrájená na
  stejně dlouhá okna a porovná se s výsledkem z celých segmentů. Když okno zkrátí zdánlivý `T_d`,
  je číslo z A2b artefakt a report to řekne. Do 13. 10. 2026 tiskla „okno neomezuje" i tehdy, když
  bylo stání kratší než okno jízdy (porovnávala data sama se sebou); teď řekne, že to nejde,
  a otázku délky okna řeší kalibrace.
- **A5 — skáče póza, nebo se plíží?** Sweep prahu `PoseJumpDetector` (0,05–1,0 m).
- **A4 — přirozené A/B**: úseky stání, kde brána fix pustila, proti těm, kde ho odmítla.
  Stejné místo, stejné kamery. Report **řekne, když A/B nevzniklo** (jedna třída prázdná) — to
  je důvod pro cílený záznam, ne vada nástroje.

Přepínače: `--minstand=<s>` (výchozí 20), `--standtol=<m>` (výchozí 0,005),
`--minjizda=<s>` / `--mindraha=<m>` (výchozí 60 s / 20 m, pro A2b), `--kurz=auto|gyro|gyroraw|fuze|kola|doppler`,
`--meritko=0` (zarovnání bez měřítka jako do 13. 10.), `--brana=0` (A2b ze všech platných fixů).
Brána a σ GPS (`gpsposstd`, `gpsdopsigma`, `gpsmaxdop`, `gpsminsat`) se **čtou ze záznamu**
(od 13. 10. 2026; dřív default z kódu, tedy 1,5 m, ačkoli robot jel s 30 m) a `--posstd=` /
`--maxdop=` / `--minsat=` je přebijí. Když žádný segment stání nevznikne, report
vypíše **rozdělení posunu kol** — pár milimetrů znamená šum enkodérů, metry znamenají, že robot
opravdu jel.

Výsledky prvního měření: [ekf-fusion.md](ekf-fusion.md#gps-tahne-stojiciho-robota).

### `probres`: dopad rozlišení pravděpodobnostního obrazu (od 29. 9. 2026)

```bash
ARBot.Analyze probres records/test/<zaznam>.rec [--size=128] [--mininliers=20] [--limit=] [--skip=]
```

Tentýž histogram barev na plném snímku a na snímku zmenšeném nejbližším sousedem na `size×size`
(jako vstup sítě) a síť ze záznamu (uložený `ImageProbability`); všechny tři projdou `FindPathEdge`
(NativeLib, jen x64) → `ColorPixelTo3D` → párováním kamer jako `CorridorLocalizer` →
`CorridorFinder`. Bloky: 0 kontrola měřidla (hrany ze sítě proti zapsaným, má být 0), 1 hraniční
body na snímek, 2 koridor (Ok, jedna hrana, důvody, inliery) včetně brány přepočtené na počet řádků,
3 přesnost plný vs. zmenšený, 4 stopa jednoho řádku po zemi (grid). Výsledky:
[semantic-segmentation.md](semantic-segmentation.md#-síť-mění-rozlišení-pravděpodobnostního-obrazu).

### `objekty`: co a na jakou vzdálenost kamery vidí (od 5. 12. 2026)

```bash
ARBot.Analyze objekty --adresar=records/Robotour2026 [--krok=0.5] [--tridy=person,bench] [--prah=0.3] [--model=models/yolox/yolox_s.onnx] [--vlakna=4] [--csv=] [--png=] [--pngnatridu=3]
```

Předtrénovaný detektor YOLOX-S (COCO, 80 tříd; model se **stahuje**, v gitu není — viz
[models/README.md](../models/README.md)) nad barevnými snímky ze záznamu, s krokem `--krok`
sekund na kameru. Ke každé detekci vzdálenost z hloubky (H), jinak průmětem spodní hrany na zem
(Z), výška horní hrany nad zemí a uříznutí okrajem obrazu. Výpis po kamerách a po třídách, blok
*celý vs. uříznutý nahoře* a *zem − hloubka* (jak věřit Z). Výsledky a čtení výpisu:
[object-detection.md](object-detection.md). ⚠️ `--png=` ukládá snímky s lidmi — do repa nepatří.

### `vn100`: prověření samotného senzoru ze záznamu

```bash
dotnet run --project Src/ARBot.Analyze -p:Platform=x64 -- vn100 records/test/<zaznam>.rec
```

`heading` řekne, **že** je kurz vedle. `vn100` zužuje **proč** — a pořád jen ze záznamu, protože
ten nese všechno, co senzor poslal: yaw, jeho vlastní odhad nejistoty (`YprU`), gyroskop i pole.

1. **Co senzor tvrdí o sobě** — `YprU`, tedy jeho 1σ pro yaw/pitch/roll. Není to jen údaj
   o senzoru: `DefaultMeasurementMapper` si ho bere **jako σ měření `IMU/heading`**, takže říká,
   jak moc mu fúze věří.
2. **Reaguje yaw na rozpor s vlastním magnetometrem?** Kdyby VN kurz z pole používal, byl by ve
   výstupu vidět **zpětnovazební člen**: přírůstek yaw by byl o kousek jiný, než říká gyroskop,
   a ten rozdíl by mířil k poli. Měří se regresí `(Δyaw/Δt − ω_z)` na `(kurz z pole − yaw)`
   na oknech po 1 s; směrnice **K** je zesílení [1/s] a `1/K` časová konstanta.
3. **Drift yaw proti poli a klidový bias gyra.**

Další bloky: 4 rušení od motorů, 5 pole vázané na kamery, 6 bias gyra z filtru VN
(`Gyro − UncompGyro`) a teplota, **7 velikost pole `|B|` proti teplotě senzoru** (od 29. 9. 2026).
Blok 7 vypisuje po minutách teplotu, `|B|` a kurz a v koších kurzu po 30° regresi `|B|` na
teplotě; koše jsou tam proto, že zbytkové železo dělá z `|B|` funkci kurzu. Uvnitř jedné jízdy
obvykle nerozhodne (teplota se mění o jednotky °C, `|B|` kolísá jinými vlivy o ±10 mG), slouží
hlavně k porovnání `|B|` p50 proti průměrné teplotě **mezi záznamy** — 29. 9. 2026 to přes šest
záznamů dalo ~−1,8 mG/°C (`hw-vn100-zmena-po-27-9` v [ukoly.yaml](ukoly.yaml)). Bloky 6 a 7
potřebují `IMUState` verze 5 (teplota).

⚠️ **Dvě pasti, do kterých ten report při psaní spadl** — obě mají společnou příčinu, že **kurz
přepočtený z pole je sám vadný a zašuměný**:

- **Drift se nesmí prokládat přes celou dobu.** První verze vydala **812 °/h**, ačkoli rozpor
  proti GPS zůstal celých 5 minut na −59°. Kurz z pole má vlastní chybu **závislou na kurzu**
  (zbytkové železo), takže po otáčce o 180° skočí — a proklad časem to přečte jako drift.
  Dnes se prokládá jen po **úsecích s téměř konstantním kurzem** (±15°, min. 10 s).
- **Zesílení K je jen horní odhad.** Šum ve *vysvětlující* proměnné tlačí směrnici
  **systematicky k nule** (regresní útlum), takže malé K neznamená jistotu, že zpětná vazba
  neexistuje. Model-free kontrola: kdyby filtr pole používal, musel by rozpor proti **GPS kurzu**
  v čase **klesat** — a to ukáže `heading` po minutách.

**Co to nedokáže:** přečíst konfigurační registry (35 VPE heading mode, 44 HSI mode, 23, 26).
Ty v záznamu nejsou a je na ně potřeba **připojený senzor** a read-only `VNRRG`.

### `corridorfit`: A/B měření estimátoru proložení

Zatímco `corridor` **čte hotové `RoadCorridorMsg` ze záznamu** (tedy měří to, co běželo tehdy),
`corridorfit` koridor **počítá znovu** — proto se s ním dá měřit dopad změny v `CorridorFinder`
bez spouštění aplikace:

```bash
dotnet run --project Src/ARBot.Analyze -p:Platform=x64 -- corridorfit Records/20260822-104759.rec --limit=0 --rep=6
```

```bash
dotnet run --project Src/ARBot.Analyze -p:Platform=x64 -- corridorfit --synth --gross=0.15
```

Tři věci, které o něm platí a nejsou zřejmé:

- **Body se nepočítají znovu z hloubky.** Berou se metrické body, které v záznamu už jsou
  (`CameraFrame.PathEdges`, formát ≥ 5), takže se měří přesně ten stupeň, který se mění, a nic před
  ním. **Starší záznamy je nenesou** — pak vyjdou nuly a nástroj to řekne (`bodu na dvojici: 0`),
  což je jinak k nerozeznání od regrese. Např. `20260821-095328` je takový.
- **Referencí přesnosti je šířka proti mapě** (`RoadCorridorMsg.MapWidth` spárovaná časem), ne
  rezidua ani nerovnoběžnost — ty měří jen self-konzistenci a jde je „zlepšit" tím, že se přijmou
  jen snadné snímky. Bez mapové reference se dá měřit výtěžek, ale ne přesnost.
- **Každá varianta se měří `--rep` krát** a tiskne se rozpětí. RANSAC je nedeterministický;
  překrývající se rozpětí znamená žádný průkazný rozdíl. Výsledky měření estimátoru:
  [map-correlation-localization.md](map-correlation-localization.md).

**Dvě věci na čtení záznamu, které nejsou zřejmé** (obojí je důvod, proč `RecordFile` existuje):

- **Sekvenční čtení nefunguje.** `MessageReader.Read()` vrátí `null` u zprávy, kterou katalog
  nezná, ale posun ve streamu už proběhl podle délky v hlavičce — v praxi čtení skončí na prvním
  `CameraFrame`. Číst se musí **přes index** (`*.rec.idx` nese offset i délku každého rámce).
- **Katalog musí `CameraFrame` doregistrovat.** `MessageCatalog.CommonDefaults()` ho neobsahuje —
  registruje ho až HAL/aplikace.

Bonus, který index dává zdarma: `IndexEntry` nese `MsgName`, `Name` (jméno kamery) i `CaptureTicks`,
takže se dá **rekonstruovat párování snímků** bez čtení gigabajtů obrazových dat. Jediný příkaz,
který se tomu vyhnout nemůže, je `poses` — ten čte celé snímky (proto `--limit`).

## Seek určuje, kde smí póza být (23. 8. 2026)

Netriviální důsledek `SeekTo`, který stojí za zapamatování, protože vylučuje dvě jinak rozumné
možnosti.

Rekonstrukce stavu sbírá **poslední zprávu ≤ pozice pro každý klíč `(MsgName, Name)`**. Po seeku
tedy přijde `CameraFrame`/`Left` a `CameraFrame`/`Right` — **s různými časy snímku**, protože
kamery nejsou svázané — ale jen **jedna** `RoadCorridorMsg` (ta `Name` nemá). A jeden `RobotStateMsg`.

Z toho plyne:

- **Párovat pózu ke snímku podle razítka nejde.** Jedna zpráva se trefí nejvýš s jedním ze dvou
  snímků; ten druhý by pózu neměl. Není to křehké, je to strukturálně nemožné.
- **Historie póz ve view taky ne.** Seek dodá jeden `RobotStateMsg`, takže není z čeho
  interpolovat — skončilo by se u jedné pózy pro všechno, tedy tam, kde se začínalo.
- **Runtime pole nestačí.** Nalezené rámce se čtou **náhodně z offsetu a emitují přímo na
  `Stream`**, takže neprojdou zpracováním; co by stampoval pipeline stupeň, by po seeku chybělo.

Proto póza **cestuje ve zprávě a je serializovaná**: `CameraFrame` verze 6
(`PoseAtCaptureX/Y/Theta`, `HasPose`) pro hraniční body a `RoadCorridorMsg` verze 5
(`PoseX/Y/Theta`, `HasPose`) pro proložené úsečky. Cena: na replayi s **jinak naladěnou fúzí** se
`RobotStateMsg` přegeneruje, ale stampovaná póza ne — značka robota se pohne a body zůstanou. To je
vědomá cena za to, že to přežije seek.

## Stav implementace

**Hotovo (kroky 1–9):** pipeline primitiva, `SensorMessageSource`, `RecordingTarget` (best-effort
per-typ retence, drop v `Post`, `T_out`/`ArrivalTicks` + `Name` v `MessageIndex`), `FusionProcessor`
(bez `PumpTicks`), `IScheduler`+`Scheduler`+periodická `ControlLoop`, `DummyMotors`, `IMotorControl`
v `ARBot.Common.Devices`, thread-safe `AsyncFusionEngine`, `RobotState` Roll/Pitch → `IModelState`,
`DriveCommandMsg`, `IPrimaryMessage`, `BackProjectProcessor`, hodiny, mapper, `Blob` JPEG (SkiaSharp),
`ComparisonTarget`;
**krok 7** `RelaySource` (pruchozi fan-out) + `RoleRouter` (primární → zpracování i `Stream`, odvozené
jen `Stream`);
**krok 8** `ARBotRuntime` (`Mode {Run,View}`, `Start/Stop`, veřejný `Stream`, drátování grafu per
režim; čeká na init `ARBotHW`), migrace `ImageDocument` na `Stream.Connect(doc)` (vize je v Run součástí
grafu runtime), UI menu **Runtime → Run / View… / Stop**;
**krok 9** `FileMessageSource` Play/Paused + `SeekTo` (index-aware, náhodné čtení rámce z `Offset`) +
navigační nástroj `ReplayNavTool`.

**Zatím není (mimo rozsah kroků 7–9):** migrace ostatních senzorových dokumentů (`CameraDocument`,
`IMUDocument`, …) na `Stream` (fungují dál přes přímý odběr senzoru); Simulate (viz níže).

## Odložený Simulate

Věrná reprodukce běhu (přepočet ze záznamu + porovnání) je odložena, protože je rozsáhlá: vyžaduje
**`T_out`-řízený replay** (měření se do fúze zařadí po `T_in`, ale „zviditelní" se v `T_out`),
reprodukci **lokální mapy a vize** (řetězec vize → mapa → řízení), a i tak zůstane **reziduální
nejistota**. Enabling hook zavádíme hned: **záznam nese `T_in` i `T_out`** (viz výše), takže se pak
Simulate postaví bez přepisu formátu. Součástí bude `DummyMotors`, `ComparisonTarget`, scheduler
pumpovaný `VirtualClock`em z `FileMessageSource`, a rozhodnutí, zda vize při přepočtu bere surový
`CameraFrame` (nutná serializace) nebo zaznamenaný RGB `Blob`.

## Otevřené úkoly (→ registr)

Stav a data vede [registr úkolů](ukoly.md); tady je jen seznam, co se téhle oblasti týká.

- **[Vizuální cesta se každých ~5 s zasekla na 200–450 ms kvůli GC](ukoly.md#vid-gc-spicky-latence)** —
  revize vizuální cesty na synchronní vlákno-per-kamera (proti GC pauzám z per-snímek alokací
  velkých `Image`): kamera → vize synchronně na vlákně kamery, grid v `CameraFrame`, kamery pullované
  `ControlLoop`em místo `SensorSource`, poolované buffery + kopie s release pro záznam/UI; fúze a
  řídicí smyčka (malé zprávy) zůstávají. Návrh + odůvodnění: [decisions.md](decisions.md), plán
  [plan-camera-vision-refactor.md](plan-camera-vision-refactor.md).
  - Krok 1–2: `ICameraFrameProcessor`/`CameraFrameProcessor` počítá probability + grid synchronně
    v kameře, grid je v `CameraFrame.Grid` (FormatVersion 2), konzumenti čtou `frame.Grid`, staré
    async stupně vyřazeny z grafu, `PolarTraversabilityGridMsg` zrušen (na HW s jednou kamerou
    `wait` avg 37 → 13 ms).
  - Krok 3–4: kamery **nejsou** v grafu přes `SensorMessageSource`; `ControlLoop` je na tiku
    **pulluje** (`ICameraPullSource` naplněný `ARBotRuntime.HwCameraPullSource` z `ARBotHW.Current`)
    a **celý `CameraFrame`** (raw + grid) forwardne na `Stream` pro záznam/UI — bezztrátově vzhledem
    k datům, která řízení reálně vzorkovalo. Buffery kamery jsou **poolované** (`CaptureFramePool`,
    triple-buffer) a každý async odběratel (`RecordingTarget`, `ImageDocument`) si drží **vlastní pool
    kopií** (`CameraFramePool`) s Acquire/Release (best-effort drop při vyschnutí). Cíl: churn ~0
    v ustáleném stavu (na HW přes `logs/traversability-timing-*.csv`). `BackProject` (probability)
    je vstup **pro řízení** → počítá se vždy (viz [decisions.md](decisions.md)).
- **[Systém zpráv, řídicí smyčka a záznam / přehrávání běhu (Run / View)](ukoly.md#nast-system-zprav-record-replay)** —
  runtime + režimy + scheduler + periodická řídicí smyčka (viz Implementační kontrakt).
- **[Odometrie do fúze byla dvakrát vedle — i na skutečném robotu](ukoly.md#lok-odometrie-do-fuze-vady)** —
  revize `FusionConfig` (duplicitní rozchod): `FusionConfig.WheelBase` se bere z `Profile.Rozchod`
  (0,41), takže je jeden zdroj pravdy; natvrdo zapsaných 0,5 znamenalo trvalou systematickou chybu
  úhlové rychlosti −18 %, odůvodnění je v komentáři u toho pole.
- **[Systém zpráv, řídicí smyčka a záznam / přehrávání běhu (Run / View)](ukoly.md#nast-system-zprav-record-replay)** —
  serializace `CameraFrame`: versioned `ToData`/`FromData`/`Build` (`FormatVersion`, `FromData` větví
  podle `Verze`, větve `case 1`–`case 6`), v replay katalogu (`ARBotRuntime.BuildCatalog`),
  round-trip test v `ARBot.Common.Tests/Devices/CameraFrameSerializationTest.cs`. Historie formátu:
  **2** — uvnitř rámce se serializuje i `Grid`; **3** — hranice cesty `PathEdges`; **4** — popis
  projekce; **5** — metrické body hranic; **6** — odhad pózy v okamžiku pořízení
  (`PoseAtCaptureX/Y/Theta` + `HasPose`), **jen pro vizualizaci**, viz §„Seek určuje, kde smí póza
  být". Vrstvy se ukládají přes `ImageMsg.Write` **bez komprese (`None`)** — šetří CPU (žádné
  Jpeg/Png/Deflate kódování). `CameraFrame` je **měření (primární) → zaznamenává se VŽDY**
  (v `RecordingTarget` bez limitu). Objem ~1,8 GB/min (2 kamery @10 Hz, RGB BGR32 640×480 + Depth
  Z16 480×270) — na NVMe pár hodin, dost pro testy i soutěžní jízdu. Komprese je připravená
  (`ImageMsg.Compression` Jpeg/Png/Deflate) a lze ji u vrstev zapnout, když bude potřeba šetřit místo.
- (bez tématu v registru) **Akcelerace barevných převodů přes `NativeComputeUnit`.** `MessageImageLayers` dělá RGB/BGR → BGR32
  **dočasně** managed přes `Image<T>.ConvertTo`. `NativeComputeUnit` je od SIMD/HW akcelerace — má
  `CopyRGB24ToBGR32` / `CopyBGR24ToBGR32`, ale zatím jen nad typovými poli a `IntPtr`, ne nad managed
  `byte[]→byte[]`. Doplnit `byte[]→byte[]` varianty a nasměrovat tam převody (zvážit `NativeLib` závislost).
- **[Globální navigace po síti cest v runtime](ukoly.md#nav-globalni-navigace-runtime)** —
  high-level plánovač cesty na mapě.
- **[Korelace occupancy gridu s mapou jako oprava polohy a kurzu](ukoly.md#lok-korelace-gridu-s-mapou)** —
  lokalizace srovnáním obrazu s mapou jako vstup do fúze.
- (bez tématu v registru) **Síťová telemetrie** přes `ARBotTCP*` (best-effort `MessageSource`/`Target`).
