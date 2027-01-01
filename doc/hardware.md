# Hardware a připojení

> **Pozor: tyto údaje jsou specifické pro konkrétní kus robota / vývojový stroj**
> (přiřazení portů závisí na zapojení a OS). Hodnoty pro Orange Pi jsou **změřené na
> zařízení** (31. 8. 2026), windowsové COM porty jsou orientační. Zdroj pravdy je
> konfigurace a kompozice HW v `Src/ARBot/Robot/ARBotHW.cs`. Živý stav senzorů
> ukazuje panel **Sensors** v aplikaci (`ARBotHW.Current.Sensors`, vlastnost `ISensor.IsError`).

## Senzory a ovladače

| Zařízení | Rozhraní (HAL) | Windows (vývoj) | Orange Pi (změřeno 31. 8. 2026) | Ovladač |
|---|---|---|---|---|
| VN100 IMU (VectorNav) | `IIMU` | **COM5 @ 115200** | `ttyUSB0` — převodník CP2102, **skutečný UART 115200** | `VN100IMUBinary` (binární výstup) |
| Motorový driver SDC2160Ex | `IMotorControl` | UART, **COM9** | `ttyACM0` — Roboteq má vlastní USB CDC | `SDC2160Ex` |
| GPS u-blox | `IGPS` | UART, **COM8** | `ttyACM1` — vlastní USB CDC | `uBloxGps` |
| Kamera D435 (hloubka) | `ICamera` | USB (RealSense) | USB 3.0, **dva kusy** (`8086:0b07`) | `D435Camera` (platformový HAL) |
| Kamera T265 (tracking) | pose → `IMUState` | USB (RealSense) | USB 2.0, hlásí se jako Movidius VPU (`03e7:2150`) | `T265TrackingCamera` |

> ⚠️ **Od 26. 9. 2026 se T265 driver NEZAKLÁDÁ** (`ARBotHW.SetRealHW`, pokyn autora). Hon na
> odpojenou T265 ~1× za sekundu (`RealSenseShared.Query` → `QueryDevices()` přes všechny řady,
> čtení `Info` každé zařízení vytvoří a otevře) otevíral a zavíral i D435 uvolněnou po restartu
> zamrzlého streamu, takže hlídač zařízení librealsense pořád vyčítal a `pipeline.Dispose` na
> něm natrvalo zatuhl (25. 9. dvakrát, minidumpy). Vrátit jde odkomentováním, ale nejdřív omezit
> hon na produktovou řadu T200 (maska `0x10`). Registr `hw-d435-vlakno-zatuhlo-po-restartu`.

### Kamery po USB 2 kvůli GPS: `camerausb=2` (30. 12. 2026)

**USB 3 linka kamer ruší GPS, snímače kamer ne.** Změřeno na robotu (`deploy/gpsusb.sh`, 2,5 m od okna
v paneláku): stejný obraz z obou D435 přes tytéž kabely, střídavě po USB 3 a USB 2, dvakrát. Šum
u 1575 MHz po USB 3 168–169, po USB 2 144–146, s vypnutými kamerami 144 (jednotka 0,25 dB). Nové kabely
PremiumCord šum na stejném místě snížily ze 180 na 168 (autor), to nestačilo.

- **`camerausb=2` + `camerafps=15`** je od 30. 12. 2026 v `pi-provoz.cfg`; výchozí hodnota parametru je
  `3`. Jedna kamera potřebuje ~105 Mb/s (barva 640×480 + hloubka 480×270, 15 sn/s) a každá má vlastní
  řadič USB 2 (čísla sběrnic se mezi starty mění: 1 a 3, jindy 1 a 5). Na společném hubu to neplatí.
- **Jak se přepíná** (`CameraUsbSwitch`, `SysfsCameraUsbPorts`): před založením kamer se vypne port
  USB 3 pod kamerou (`/sys/bus/usb/devices/…/disable`, přes `sudo -n`) a kamera přejde na dvojče USB 2,
  ~2 s. Vypnutí drží do `camerausb=3` nebo restartu desky.
- ⚠️ **Spící kamera při tom zmizí ze sběrnice** (autosuspend po ~2 s nečinnosti): spící přešla 0 z 1,
  probuzená 2 z 2. Proto se před vypnutím probudí; zmizelou vrátí povolení portu.
- ⚠️ **Zpátky na USB 3 musí kamera dostat hardwarový reset**, a to ve zvláštním procesu: ve stejném
  další `QueryDevices` zatuhne i s celým startem.
- Ověřeno na robotu přes skutečný runtime: 3 → 2 → 3 → 2, GPS 14–15 družic po USB 2 proti 8–10 po
  USB 3. Po studeném zapnutí
  desky kamery naběhly samy. **Neověřeno:** GPS venku, jízda a dopad 15 sn/s na řízení.

### RealSense: jeden kontext, boot T265 před D435 (3. 9. 2026)

Všechny RealSense drivery v `ARBot.HALArmbian` (obě `D435Camera` i `T265TrackingCamera`) sdílí
**jeden `Context`** a všechny dotazy `QueryDevices` jdou přes `RealSenseShared.Query` pod jedním
zámkem. `T265TrackingCamera` navíc v konstruktoru **synchronně nabootuje T265** (`RealSenseShared.BootT265`,
strop 10 s) — a protože ji `ARBotHW.SetRealHW` zakládá jako první kameru, stane se to dřív, než se
rozjedou pipeline D435.

**Proč:** v RSUSB backendu librealsense 2.53 spouští *každý* `query_devices` i `tm_boot`, který
nenabootovanou T265 (Movidius `03e7:2150`) otevře a nahraje firmware. Tři kontexty polling po
1 s = tři konkurenční bootery. Důsledky změřené 3. 9. 2026: SIGSEGV v `tm_boot`
(`tm2/tm-boot.h:25`, `dev->open(0)` na zařízení, které se právě přehlašovalo na `8087:0b37`;
minidump + gdb) a T265 bez pózy (v záznamech jen 100 Hz `IMUState` z VN100, T265 by přidala 200 Hz;
smyčka „pipeline pripojena → kamera odpojena (timeout)", protože selhání dotazu se bralo za odpojení).
Rozbor: [devlog.md](devlog.md), 3. 9. 2026.

**Co je jinak v chování:** selhání `QueryDevices` (`null`) už není odpojení ani u T265; pipeline se
bourá až po `StallTimeoutsBeforeRestart` (5) timeoutech po sobě, stejně jako u D435 (tam 3).
`StallRestarts` roste s každým restartem. **Hardware reset** (`RealSenseShared.HardwareResetT265`,
`HardwareResets`): pošle se, když `pipeline.Start` selže na „T265 is running" / „Device is busy"
(kameru opustil klient bez `Stop`, typicky po pádu procesu) nebo po 3 restartech pipeline po sobě bez
jediné pózy; nejvýš jednou za 60 s, protože při příčině, kterou reset nespraví (tma → `SLAM_ERROR
Vision`), by se kamera jinak resetovala dokola a každý reset je ~5 s výpadku i pro gyro/accel.

**Sdílený kontext a boot ověřeny na zařízení 3. 9. 2026 večer** (T265 po replugu nabootovala,
pipeline se připojila, žádný pád); **hardware reset jen buildem**. Póza ten večer nepřišla z jiného
důvodu: firmware hlásil `SLAM_ERROR Vision` — **v místnosti byla tma** a VIO bez obrazu nenastartuje
(gyro 200 Hz a accel 62 Hz přitom chodily). Ověřit za světla. Kontrola: v Info zprávách záznamu
`T265 nabootovala za …` / `pipeline pripojena` bez `restart pipeline`, `IMUState` ~300 Hz.
Přes USB 2 librealsense odmítá streamovat fisheye („use USB 3 or only stream poses"), takže obraz
z rybích ok jde zkontrolovat jen na USB 3.

### T265 nebyla napojená do pipeline (6. 9. 2026)

Při rozboru záznamu `20260906-082403.rec` se ukázalo, že o T265 v něm **není ani zmínka** — žádná
zpráva, žádný řádek logu. Příčina není v kameře: `ARBotHW` ji zakládá bezpodmínečně, ale
`ARBotRuntime.BuildSensorSources` drátoval do pipeline jen `hw.IMU`, `hw.GPS` a `hw.Motor` —
**`hw.TrackingCamera` nikde**. Kamera tedy běžela, otáčela pipeline, soupeřila na USB s oběma D435
a její `MeasurementArived` **nikdo neodebíral**.

Na stránce se přitom ukazovala jako senzor se stářím „—", což vypadalo jako porucha kamery. Tím
padá i domněnka z [devlogu](devlog.md) 3. 9. („T265 by přidala 200 Hz") — nepřidala by nic ani při
plné funkčnosti.

**Napojeno 6. 9. 2026** na pokyn autora („měla by se používat, pokud naběhne"). Protože T265 nemá
magnetometr, její yaw je relativní a **jako kurz se poslat nesmí** — používá se jeho změna. Návrh
a důvody: [ekf-fusion.md](ekf-fusion.md#t265-vio-relativní-yaw-se-používá-jako-úhlová-rychlost-2026-09-06).

### ⚠️ Pravá D435: zamrzlý barevný stream (6. 9. 2026, neuzavřeno)

**Pozorování autora:** „z pravé kamery chodí pořád stejný snímek". Ověřeno nad záznamem
`20260906-082403.rec` (11 minut, `ARBot.Analyze cameras`):

| kamera | barva | hloubka | razítko barvy |
|---|---|---|---|
| `Left 740112071040` | 100 různých ze 100 | 100 různých | 100 různých |
| `Right 740112071021` | **1 různý ze 100** | 100 různých | **1 různé** |

Platí to **od začátku do konce záznamu** a je to **týž obraz** (otisk `9843eac7a2c6d82f` na začátku
i na konci). Zamrzlý snímek je přitom **skutečná, dobře exponovaná fotka** ulice, ne černo ani šum —
stream tedy nejmíň jeden platný snímek dodal a pak se zastavil.

**Kde vada je:** razítko barevného snímku (`CameraFrame.RGBTimeStamp`, z `colorFrame.Timestamp`)
**stojí**, zatímco hloubkové běží. Driver přitom kopíruje obojí při každém grabu ze
`frames.ColorFrame` / `frames.DepthFrame` — takže librealsense vrací v každém framesetu **tentýž
barevný snímek** a naše kopírování je v pořádku. Vada je v librealsense, na USB, nebo v senzoru.

**Není to trvalá vlastnost té kamery:** táž jednotka (sériové číslo `740112071021`) 2. 9. 2026
v záznamu `20260902-225743.rec` dodávala 60 různých barevných snímků ze 60.

⚠️ **Aplikace to do 6. 9. 2026 nepoznala.** Snímky chodily 10 Hz, `ISensor.IsError` hlásil OK, na
stránce náhledu svítila kamera zeleně se stářím 12 ms — a přitom „cesta z RGB" (a tím occupancy grid
a celá mise FreeRun) běžela nad nehybnou fotkou.

**Léčba (6. 9. 2026):** `StreamFreezeWatch` v `ARBot.HAL` sleduje razítka jednotlivých streamů
a když některé stojí **přes 5 s**, driver **zboří pipeline** a příště ji nastartuje znovu — stejnou
cestou jako u zaseknutého streamu bez snímků. Během té doby kamera poctivě **hlásí chybu**
(`connected = false` → `IsError`), takže je porucha konečně vidět na stránce i v panelu místo
klamného OK. Počítadlo `FrozenStreamRestarts` se vede zvlášť od `StallRestarts`: „snímky nechodí"
a „snímky chodí, ale jsou pořád stejné" jsou jiné poruchy.

Práh 5 s je volný schválně — pomalá barva je legitimní (automatická expozice v šeru srazí snímkovou
frekvenci pod periodu čtení, takže se opakované snímky běžně objevují), ale **razítko se při tom
pořád hýbe**. Pět sekund je ~50 čtení; to už žádná expozice nevysvětlí. Tatáž konstanta jako
u T265 („5 s bez pózy → restart pipeline").

**Neověřeno na zařízení** — jestli se pravá D435 restartem pipeline probere, ukáže až běh na robotu;
je možné, že se zasekne znovu a bude to vidět jako rostoucí `FrozenStreamRestarts`. Viz
[devlog.md](devlog.md), 6. 9. 2026.

### Výpadky kamer za provozu — rozbor (11. 9. 2026, NEOVĚŘENO NA HW)

Rešerše k opakovaným výpadkům D435 za provozu („kamera se odmlčí a bez zásahu se neprobere").
**Nic z toho není změřené na robotu** — je to rozbor existujících měření, zdrojáků librealsense
a cizích hlášení. Plán testu je na konci sekce; **při nejbližší práci u robota se dělá jako první.**

**Je to cizí, dobře zdokumentovaný problém, ne vada našeho kódu.** Táž porucha se táhne
librealsense napříč verzemi 2.35–2.50 ([#9191](https://github.com/IntelRealSense/librealsense/issues/9191),
[#5412](https://github.com/IntelRealSense/librealsense/issues/5412)) a Intel ji **nemá vyřešenou** —
#9191 je otevřená, bez root cause, s jediným doporučením „restart aplikace". Naše léčba
(detekce + zbourání pipeline + reconnect) je přesně to, k čemu ve vláknech všichni dojdou.

#### ❌ Hypotéza `CLEAR_HALT` 1 → ~72 je VYVRÁCENÁ měřením (14. 9. 2026)

**Odpojení T265 na `CLEAR_HALT` nesáhlo.** Přímé srovnání na zařízení, týž runtime, tytéž dvě
D435, normalizované na dobu běhu služby:

| boot | T265 | běh služby | `CLEAR_HALT` | **za minutu** |
|---|---|---|---|---|
| 13. 9. 15:56–21:32 | **ano** | 335,4 min | 2477 | **7,39** |
| 14. 9. 16:42–17:25 | ne | 42,4 min | 333 | **7,85** |
| 14. 9. 19:20–22:14 | ne | 168,2 min | 1195 | **7,10** |

Čekalo se 72× dolů; naměřeno **7,4 → 7,1**, tedy nic. Přepočteno na referenční okno 375 s vychází
bez T265 **~44 událostí**, kdežto referenční hodnota je **1**. Ta sedmdesátka nebyla způsobená
T265 — obě čísla (1 i 72) pocházejí z jiné zátěže než z našeho runtime, takže se s ním
neporovnávají.

⚠️ **A hlavně: `CLEAR_HALT` u nás NENÍ podpis poruchy, je to šum.** Teče **plynule 3–15 za minutu
v každé minutě** (obě kamery, endpointy 0x82 i 0x84), zatímco zamrznutí streamu přijde jednou za
~17 minut. Událost, která nastane ~120× častěji než porucha, o poruše nic neříká — jako měřidlo
je tedy `CLEAR_HALT` **mrtvý** a nemá smysl podle něj nic dalšího rozhodovat. Sedí k tomu i to, že
**chybí celá zbylá trojice z #9191** (`EP not empty`, `refuse reset`, `Can't enqueue URB`):
za 2,9 hodiny běhu **nula výskytů**.

<details>
<summary>Původní znění hypotézy (ponecháno kvůli dohledatelnosti)</summary>


V [POSTUP.md](../OrangePi5Ultra/POSTUP.md) je z 1. 9. 2026 změřeno, že dvě D435 na jednom hubu
jedou **375 s na 30/30 fps bez timeoutu**, ale po přidání T265 vyskočí `CLEAR_HALT` **z 1 na ~72**
a prvních ~100 s kolísá snímková frekvence na 20–30 fps.

**To číslo tehdy nikdo nespojil s ničím dalším — a přitom `USBDEVFS_CLEAR_HALT for active endpoint`
je přesně dmesg podpis poruchy z #9191/#5412** (chodí ve trojici s `EP not empty, refuse reset`
a `Can't enqueue URB while manually clearing toggle`; u nás v dmesg 31. 8. 2026 u zaseknuté pravé
D435). Souběh s T265 tedy **stejnou třídu chyby zmnožuje 72×**. Je to zatím nejsilnější vodítko
k [zamrzlému barevnému streamu](#-pravá-d435-zamrzlý-barevný-stream-6-9-2026-neuzavřeno) výš.

</details>

#### Propustnost to není — spočítáno

Jedeme RGB 640×480 a hloubku 480×270, obojí 30 fps (`D435Camera.Init`):

| | na kameru | dvě kamery |
|---|---|---|
| RGB 640×480@30 | ~147–221 Mbps (dle formátu) | |
| hloubka 480×270@30 | ~62 Mbps | |
| **celkem** | **~210–283 Mbps** | **~420–570 Mbps** |

Proti USB3 (5 Gbps hrubě, reálně ~3,2) je to **13–18 %**. Intelí pravidlo „nepoužívej jeden USB3
řadič pro víc RealSense zařízení" míří na sestavy 1280×720+ a na naše rozlišení nedosáhne;
souhlasí s tím i to naměřené 375 s bez timeoutu. **Hub a sdílená linka jsou tedy z podezřelých
venku** — zbývá souběh s T265 a hostitelský řadič.

⚠️ **Obrácená strana té tabulky: na USB 2.0 se dvě kamery NEVEJDOU** (480 Mbps hrubě, reálně
~280–320 proti potřebným 420–570). Přesně proto 2. 9. 2026 „nejely vůbec", když po bootu naskočily
jako `speed=480` — viz POSTUP.md, kde je i léčba (fyzický replug).

#### RSUSB vs. kernel backend — a proč na té volbě T265 nevisí

Na Pi jedeme **RSUSB backend** (volba při bring-upu, důvod v devlogu zapsaný není). Intel ho pro
produkci nedoporučuje a explicitně u něj uvádí **limitaci pro multi-cam**
([#9157](https://github.com/IntelRealSense/librealsense/issues/9157)); my na něm máme tři zařízení.

**Dosud se mělo za to, že RSUSB opustit nelze kvůli T265. To je omyl.** T265 **není UVC zařízení**
(hlásí se jako Movidius `03e7:2150` → `8087:0b37`), takže ji V4L2 obsloužit ani nemůže — jde přes
`src/tm2` nad libusb, a to **v obou backendech stejně**. `FORCE_RSUSB_BACKEND` řídí jen UVC/HID
cestu, tedy D435. Přechod na kernel backend by tedy T265 **nevzal**.
⚠️ Ověřeno jen ze struktury zdrojáků `v2.53.1` (`rsusb-backend` a `linux` jsou UVC backendy, `tm2`
stojí vedle nich), **ne buildem**. Nepřímo to podporuje i to, že cizí hlášení „s RSUSB T265 nejede"
u nás neplatí — univerzální pravidlo tam žádné není.

Cena přechodu je **kernel patching**, které je na 5.x/6.x notoricky rozbité (řada otevřených issues:
„Exec format error", selhání na 5.15) a na Armbianu s Rockchip kernelem to bude horší než na Ubuntu.

#### Co od změny verze čekat: nic

**Žádné hlášení neukazuje, že by ten výpadek vyřešila jakákoli verze.** Reportér #9191 prošel
2.38.1 → 2.45.0 bez efektu. Zkusit jinou verzi je levné, ale očekávaný přínos je blízký nule —
a nahoru stejně nelze, viz [build-and-platforms.md](build-and-platforms.md).

#### Podezřelý, který zbyl: hostitelský řadič (RK3588 / DWC3)

Na RK3588 je zdokumentované, že USB3 UVC kamera streamuje **10–276 s a pak umře**
([rockchip-linux/kernel#349](https://github.com/rockchip-linux/kernel/issues/349),
[Arducam forum](https://forum.arducam.com/t/b0495-usb3-2-3mp-ar0234-complete-stream-failure-on-orange-pi-5-max-rk3588-xhci-extensive-testing-fx3-firmware-fix-request/9185));
jediné, co tam zabralo, byl vynucený pád na USB 2.0. ⚠️ Je to **jiná kamera** (Arducam AR0234), tedy
důkaz o řadiči, ne o RealSense. Pro nás je podstatné, že jeden z našich USB3-A portů je **OTG řadič
`fc000000` přepnutý overlayem `dwc3-host`** (viz POSTUP.md krok 1) — a ten nález míří přesně na DWC3.

#### ✅ Test u robota PROVEDEN (14. 9. 2026) — T265 výpadky D435 nezpůsobovala

Kroky 1 a 2 plánu jsou odbyté. `lsusb -t`: obě D435 visí na hubu `2-1` pod jedním řadičem
(`xhci-hcd.7.auto`, tedy OTG `fc000000` přepnutý na host), VN100 a GPS jdou po **jiné sběrnici**
(`bus 001`, USB2 root hub) — sdílenou linku s kamerami tedy nemají.

Změřeno přes hranici odpojení T265 (13. 9. večer), vše na stojícím robotu bez mise,
normalizované na dobu běhu služby:

| | s T265 (13. 9.) | bez T265 (14. 9.) |
|---|---|---|
| běh služby | 335,4 min | 210,6 min (dva boty) |
| `CLEAR_HALT` / min | 7,39 | 7,10–7,85 |
| **zamrznutí streamu / hod** | **3,4** (19×) | **3,6–4,2** (13×) |
| tvrdé záseky / hod | 2,3 (13×: Left 8, Right 5) | 1,4 (4×: **jen Right**) |

- **Zamrzání streamu se nezměnilo vůbec** (3,4 → 3,6–4,2 za hodinu). To je ta porucha, kvůli které
  se T265 podezřívala, a ta odpojením nezmizela.
- **Tvrdé záseky** (`failed to set power state` → recyklace kontextu) klesly z 2,3 na 1,4 za hodinu.
  ⚠️ **Není to důkaz o USB:** 13. 9. si o zotavení říkala **sama T265** 35×, a protože kontext
  sdílejí všechny kamery, každé takové zotavení strhlo obě D435 dolů — teardown navíc je právě to,
  z čeho zásek vzniká. Ubylo tedy nejspíš **vynucených teardownů**, ne rušení na sběrnici.
  Navíc se ten den několikrát měnil kód zotavení, takže se čísla srovnávají jen orientačně.
- ✅ **Podezření na PORT se naopak potvrdilo.** Všechny 4 dnešní záseky jsou na `Right`, a ta sedí
  na portu **`2-1.3`** — tedy na tom, na kterém bylo 13. 9. po prohození kamer 8 záseků z 8.
  Bilance je teď **12 z 12 na `2-1.3`**, ať na něm visí kterákoli kamera. Přiřazení portu ke kameře
  je změřené, ne odvozené: během 3,5minutového výpadku `Left` chodil `CLEAR_HALT` **jen z `2-1.3`**
  (kontrolní okno se streamem obou kamer má 15 : 15).
- **Další krok:** už ne T265 ani backend/verze SDK, ale **fyzická větev `2-1.3`** — vyměnit kabel,
  přesadit kameru na port mimo hub, případně jinou větev hubu.
  ▶️ **Uděláno 14. 9. 2026 večer:** autor robota vypnul a kameru z `2-1.3` přepnul na **volný port
  téhož hubu**. Vyhodnotit 15. 9.

#### Párování kamera ↔ USB sériové číslo (kvůli přesazování na jiné porty)

Čísla portů se přepnutím kabelu mění, takže bilance záseků „na portu X" se po každém přesazení
musí navázat znovu. Kamera se pozná z `/sys/bus/usb/devices/<port>/serial` — ⚠️ **jenže tam je
JINÉ číslo, než jakým se kamera hlásí v logu** (USB deskriptor proti sériovému číslu z
librealsense). Dvojice jsou změřené 14. 9. 2026:

| v logu (librealsense) | `/sys/…/serial` (USB) | port 14. 9. |
|---|---|---|
| `Left 740112071040` | `828313020627` | `2-1.2` |
| `Right 740112071021` | `828313020236` | `2-1.3` ← přesazena |

Sloupec s portem platí jen k tomu datu; první dva jsou trvalé. Zjištění portu pak je:

```bash
for d in /sys/bus/usb/devices/2-1.*; do echo -n "$d: "; cat $d/serial 2>/dev/null; done
```

*(Přiřazení se poprvé muselo dobývat oklikou — během výpadku jedné pipeline chodil `CLEAR_HALT`
jen z jednoho portu. Díky téhle tabulce už to podruhé potřeba není.)*

#### Kolik běhu je potřeba, aby „zlepšilo se to" něco znamenalo

Výchozí míry bez T265 (14. 9.): **tvrdý zásek 1,4/hod**, **zamrznutí streamu 3,6–4,2/hod**.
Z toho plyne, co je a co není důkaz — při 1,4/hod:

| čistý běh | čekaný počet záseků | „nula" znamená |
|---|---|---|
| 1 h | 1,4 | **nic** (i beze změny vyjde nula ve čtvrtině případů) |
| 3 h | 4,2 | slušný signál (p ≈ 1,5 %) |
| 5 h | 7 | přesvědčivé (p ≈ 0,1 %) |

⚠️ **Měř čistý běh služby, ne hodiny na hodinách** — restarty a reprodukční testy dobu běhu
krátí a bez normalizace vyjde zlepšení tam, kde jen kratší dobu běželo.

✅ **Driver od 11. 9. 2026 hlásí typ USB linky** (`UsbLinkCheck` v `ARBot.HAL`, obě platformy,
14 testů). Do té doby se z `Device.Info` četlo jen `SerialNumber` a `Name`, takže kamera naběhlá na
480 Mbps vypadala jako porucha streamu, ne jako špatná linka — a přesně to 2. 9. 2026 stálo hodinu
hledání zvenčí. Nově je za hláškou „pipeline pripojena" i `USB 3.2`, a při USB 2.0 **varování
i s léčbou** (fyzický replug), protože hloubka a barva se tam pro dvě kamery nevejdou — viz výpočet
výš. **Neznámá hodnota není poplach** (librealsense ten údaj u některých zařízení nehlásí), stejná
konvence jako u brány kvality GPS. Čtení je v `try`, takže diagnostika nemůže shodit připojení —
precedens z 6. 9. 2026, kdy hlídka zamrzlého streamu shodila každý grab. ✅ **Na HW ověřeno
11. 10. 2026** — levá D435 přímo v desce na špatném kabelu: „USB 2.1 - POZOR, kamera nenabehla na
SuperSpeed" (viz „Dvě D435 přímo v desce" níž).

**Co je naopak z podezřelých venku:** **VN100 a GPS na témž hubu.** Na USB3 hubu jdou USB2 zařízení
přes transaction translator, tedy po fyzicky oddělených vodičích než SuperSpeed lanes — o šířku
pásma kamerám nekonkurují. A objemem to není nic: VN100 ~9 kB/s, GPS míň.

### ✅ Proč se kamera po restartu pipeline někdy už nevzpamatuje: **zasekne se NÁŠ PROCES** (12. 9. 2026, ZMĚŘENO NA HW)

Záznam `records/test/20260912-125851.rec` (mise Track) + `dmesg` a `journalctl` z Orange Pi. Poprvé
je celý řetěz změřený, ne odvozený — a **zaseknutou kameru se podařilo zastihnout živou**.

**Co se stalo (časy z Pi):**

| čas | co |
|---|---|
| 13:03:34 | `USBDEVFS_CLEAR_HALT` na endpointu **0x82 = hloubka** kamery `2-1.3` (Left) |
| 13:03:36 | hlídka: `Left: HLOUBKA zamrzla (5,0 s stejné razítko, barva 0,0 s) -> restart pipeline` |
| 13:03:39 | **jádro: `uvcvideo 2-1.3:1.1 … Found UVC 1.50 device`** — kernelový ovladač si kameru vzal zpátky |
| 13:03:36–13:09:19 | `QueryDevices selhalo: failed to set power state`, **300 pokusů / 343 s**, do restartu služby |
| 13:09:32 | restart služby → obě kamery se vyčetly a jedou |

**Zařízení bylo celou dobu zdravé.** V `dmesg` není o `2-1.3` mezi 13:03:39 a 13:09:32 **ani řádka** —
žádné odpojení, žádný reset portu, žádná chyba. Druhá D435 (`2-1.2`) i T265 jely bez přerušení
(změřeno z indexu záznamu: Right 9,4 Hz před i po, T265 199,7 Hz před i po). **Vada je tedy v našem
procesu, ne v kameře ani na sběrnici.**

#### Zaseknutá kamera se podařilo zastihnout živou a **vyzkoušet léčbu** — dvě hypotézy padly

Táž porucha nastala znovu (13:37, jiný běh), takže šlo experimentovat na zaseknuté kameře, zatímco
služba běžela. První pohled sváděl na `uvcvideo`:

```
2-1.3:1.0 … 1.4  driver=uvcvideo     <- zaseknutá Left
2-1.2:1.0 … 1.4  driver=usbfs        <- fungující Right (drží ji librealsense)
```

Po zbourání pipeline libusb pustí rozhraní a jádro na ně znovu naváže `uvcvideo` (vzniknou
i `/dev/video*` uzly, časem přesně v okamžiku zbourání). Vypadalo to tedy, že RSUSB backend nemůže
rozhraní zabrat zpět. **Měření to ale vyvrátilo — obě přímé léčby selhaly:**

| co se zkusilo | výsledek |
|---|---|
| **reset USB portu** (`ioctl USBDEVFS_RESET`, jako `ales` bez rootu — udev dává uzlům `crw-rw-rw-`) | zařízení se v `dmesg` znovu vyčetlo, `QueryDevices` **selhává dál** |
| **odpojit `uvcvideo`** ze všech pěti rozhraní (`/sys/bus/usb/drivers/uvcvideo/unbind`) | žádné rozhraní nemá ovladač, `QueryDevices` **selhává dál** |
| **zabrat rozhraní JINÝM procesem** (`USBDEVFS_CLAIMINTERFACE` z pythonu) | **všech pět rozhraní zabráno bez problému** |

**Zařízení je tedy zcela volné a zdravé — zaseknutý je náš proces.** `uvcvideo` je následek
(uvolněná rozhraní jádro prostě zase obsadí), ne příčina. Poisonovaná je vnitřní stav
librealsense/libusb v tom **jednom** procesu, a **nic na úrovni OS to nespraví** — proto pomůže
jedině restart služby. `lsof` k tomu ukazuje, že proces má na uzlu zaseknuté kamery pořád jeden
otevřený deskriptor.

⚠️ **Co se NEZKOUŠELO a proč:** `rs-enumerate-devices` (je na Pi v `/usr/local/bin`) by dal přímý
důkaz na úrovni librealsense, ale **druhý kontext v jiném procesu je přesně to, co 3. 9. 2026
vyrobilo SIGSEGV v `tm_boot`** — nad běžící službou se to dělat nemá. Až s zastavenou službou.

A protože `D435Camera.EnsureConnected` se bez `DevicePresent() == true` o `pipeline.Start` ani
nepokusí, je to **slepá ulička až do konce běhu**.

**Jak často to je** (z journalu, všechny běhy): **82 zamrznutí streamu** (57 barva, 25 hloubka) —
naprostá většina se **sama zotaví za 2–13 s**. Slepá ulička je vzácnější, ale drahá:

| kdy | kamera | trvání | konec |
|---|---|---|---|
| 11. 9. 22:06 | T265 | **1845 s** (1601 pokusů) | sama |
| 12. 9. 13:03 | Left | 343 s (300 pokusů) | restart služby |
| 12. 9. 13:13 | Left | 8 s | sama |
| 12. 9. 13:37 | Left | 89 s+ | (zastiženo živé) |

**Dopad na řízení:** robot jel dál po jedné kameře — `LocalPlanMsg` spadlo z **17,7 na 9,4 Hz**
(plánuje se na snímek), mise doběhla. Není to tedy fatální porucha, ale polovina zorného pole.

⚠️ **Hlídka zahodila i funkční barvu.** Zamrzla hloubka, barva chodila — a `Teardown` bourá pipeline
celou. Při `backproject=npu` je přitom barva to, z čeho se počítá pravděpodobnost cesty.

#### ✅ Léčba nalezena, naimplementována a ZMĚŘENA NA SKUTEČNÉ PORUŠE (13. 9. 2026)

**Recyklace sdíleného `Context`u zaseknutou kameru probere.** Dělá to
`CameraRecoverySupervisor` (viz [plan-drive-hold.md](plan-drive-hold.md)) — po 15 selhaných
dotazech vezme `StopHold`, počká, až robot skutečně stojí, vymění kontext a pustí — od 12. 10. 2026
až po prvním snímku kterékoli kamery, nejdéle 30 s (kamery se po recyklaci připojují 8–16 s,
[plan-drive-hold.md](plan-drive-hold.md)).

**Změřeno na spontánní poruše** (13. 9. 2026, 16:49:55–16:50:24, robot stál bez mise):

| čas | co |
|---|---|
| 16:49:55 | `Left: BARVA zamrzla (5,0 s stejné razítko)` → teardown |
| 16:49:57–16:50:13 | `QueryDevices selhalo: failed to set power state` **15×** — týž zásek jako dřív |
| 16:50:14 | supervizor vzal hold, potvrzeno stání |
| 16:50:14–16 | obě D435 uvolnily handle **na svém vlákně** |
| 16:50:16 | kontext vyměněn, hold uvolněn (držel 2 s) |
| 16:50:24 | **obě kamery připojené zpátky** |

**Od zamrznutí do obou kamer zpátky 29 s** proti 343 s a 22 minutám v předchozích epizodách,
kde to skončilo až restartem služby. Druhá, zdravá kamera projde recyklací s sebou (kontext je
sdílený) a vrátí se také.

**Druhá epizoda týž den potvrdila první** (17:05:07 zamrzla barva → 17:05:25 supervizor →
17:05:35 obě kamery zpátky, **28 s** proti 29 s u první). Doba je daná hlavně prahem detekce:
~18 s čekání na 15 selhaných dotazů, pak ~10 s na výměnu kontextu a připojení. Kdyby bylo potřeba
rychleji, škrtá se na `QueryFailuresBeforeRecovery` — ten práh ale chrání před ojedinělým
selháním dotazu nad běžícími streamy (vidáno 1. 9. 2026).

#### ⚠️ Statistika sezení: léčba funguje, ale LEVÁ kamera je něčím jiná

Sezení 13. 9. 2026, 16:17–17:52 (95 min), robot **stál bez mise**:

| kamera | zamrznutí streamu | z toho se sama zotavila | z toho skončila zaseknutím |
|---|---|---|---|
| **Left** | 5 | **0** | **5** — všechna vyléčil supervizor |
| **Right** | 4 | **4** (za 2–4 s) | 0 |

**Zotavení vyšlo 5× z 5**, pokaždé za 28–29 s. Ale ten rozpad podle kamer je nápadný a na vzorku
devíti už není náhoda k odmávnutí (Fisherův test p ≈ 0,008): **levá kamera se po zamrznutí zasekne
pokaždé, pravá nikdy**. To ukazuje na něco fyzického — port, kabel, větev hubu — ne na obecnou
vlastnost driveru. **Další diagnostický krok je prohodit kamery mezi porty**: jestli se zaseknutí
přestěhuje s portem, je to železo; jestli s kamerou, je to ta kamera.

⚠️ **A hlavně: supervizor je obvaz, ne léčba příčiny.** Levá kamera v 17:05:35 naběhla po zotavení
a **za 13 s zamrzla znovu** (17:05:48) → další zaseknutí → další zotavení v 17:06:27. Za jízdy
by to znamenalo, že robot každých pár minut na ~28 s zastaví. Pořád je to nesrovnatelně lepší než
mrtvá kamera do konce běhu, ale **není to vyřešené**.

⚠️ Podíl zaseknutí je tu **5 z 9**, tedy mnohem víc než dřívější odhad 4 % (3 z 82 přes celý
journal) — ten starší je nejspíš vedle, epizody se v něm hledaly zpětně a část mohla skončit
restartem služby, aniž se to poznalo.

⚠️ **Mechanismus to pořád nevysvětluje, jen léčí.**
Co bylo vyzkoušené a **nefunguje** (nezkoušej znovu): ~~reset USB portu~~ a ~~odpojení
`uvcvideo`~~ — obojí změřeno 12. 9. 2026, viz tabulka výš.

#### Prohození kamer mezi porty (13. 9. 2026 večer) — předběžně to vypadá na PORT

> ⚠️ **13. 10. 2026: nejspíš to port NENÍ, ale POŘADÍ VÝČTU** — viz „Tvrdé záseky po kamerách ze
> záznamů" níž. Port `2-1.3` byl ve výčtu později než `2-1.2`; to samo stačí na tutéž tabulku.

Autor prohodil kamery mezi USB porty (ověřeno na sériových číslech: `2-1.2` a `2-1.3` si je
vyměnily). Předtím se zasekávala vždy **Left** (SN 740112071040), 5× z 5; pravá nikdy.

**Tvrdý zásek (podoba A) zůstal na portu `2-1.3`, ne u kamery.** Sedm epizod dohromady:

| kdy | port `2-1.3` | port `2-1.2` |
|---|---|---|
| před prohozením | **Left**: 5 zamrznutí → **5× tvrdý zásek** | **Right**: 4 zamrznutí → 4× samo za 2–4 s |
| po prohození | **Right**: **3× tvrdý zásek** (18:42, 19:10, 19:49) | **Left**: 1× podoba B (18:56) |

Zásek podoby A tedy **osmkrát z osmi padl na port `2-1.3`**, ať na něm visela kterákoli
kamera. Podezřelý je tedy **port / kabel / větev hubu**, ne kamerová jednotka.

⚠️ **Co to NEDOKAZUJE:** pět epizod před prohozením se měřilo v době, kdy se detekovala jen
podoba A — podoba B (kamera se ztratí z výčtu, v logu nic) mohla u pravé kamery projít bez
povšimnutí, takže poměr 5:0 může být nadsazený. Po opravě detekce už jsou obě podoby vidět
a další data budou srovnatelná.

Rozhodovací pravidlo pro ně platí dál: **zásek na „Right" = port/kabel, zásek na „Left" = ta
kamera.** (Jména driveru se váží na sériové číslo, takže se prohozením nezměnila.)

#### Tvrdé záseky po kamerách ze záznamů (13. 10. 2026) — nejspíš POŘADÍ VÝČTU, ne port

Bod 9 průzkumu (`hw-vetev-usb-2-1-3`): `ARBot.Analyze cameras --vypadky` a `log` nad 46 záznamy
2. 9.–1. 10. (5,1 h jízd; port záznam nenese, bere se z časové osy zapojení — ta je odvozená
z devlogu a tohoto souboru, pravá od 14. 9. odvozeně na `2-1.4` podle kernel logu z 25. 9.).

| Období (zapojení) | h | Tvrdý zásek A levá / pravá | Zamrznutí ≥ 5 s levá / pravá |
|---|---|---|---|
| 6.–12. 9. (levá `2-1.3`, pravá `2-1.2`) | 0,80 | 2 / 0 | 2 / 3 |
| 13. 9. před prohozením (journal, stání) | 1,58 | 5 / 0 | 5 / 4 |
| 13.–14. 9. pravá na `2-1.3` (journal, stání) | ≥ 3,5 | 0 (+1 podoba B) / 7 | — |
| **16. 9.–1. 10. pravá přesazená (`2-1.4`?)** | **3,90** | **0 / 4** | **8 / 7** |

- **Po přesazení zásek na `2-1.3` nezůstal** — 4 ze 4 má pravá (16. 9. 16:50, 18. 9. 15:47,
  23. 9. 14:38, 29. 9. 15:18), 1,03/h (95% CI 0,28–2,63) jako na `2-1.3` 14. 9. (1,14/h). A kamera
  sama to není: do 13. 9. ho na `2-1.3` měla levá.
- **Spouštěč je u obou stejný** (zamrznutí ≥ 5 s 8 / 7, ~1s zamrznutí barvy 318 / 294); liší se jen,
  jestli restart pipeline skončí zásekem.
- **Vysvětlení, které sedí na všechno: pořadí výčtu.** `RealSenseShared.Query` prochází zařízení
  popořadě, u každého čte sériové číslo a **první výjimka shodí celý dotaz**. Čtení streamující D435
  hází „failed to set power state" — v záznamech 14.–25. 9. to dokazuje hledání *odpojené* T265
  (~1×/s „QueryDevices selhalo", na sběrnici přitom jen dvě streamující D435). Kamera, která
  restartuje a ve výčtu je **za** streamující kamerou, se tedy nenajde, dokud supervizor nezbourá
  všechny pipeline. Do 13. 9. byla „za" levá (`2-1.3` > `2-1.2`), potom pravá (`2-1.3`, `2-1.4`).
  Časování to potvrzuje: pravá dostala zásek **ve 4 ze 4** restartů, kdy levá streamovala, a sama se
  vrátila **ve 2 ze 2**, kdy levá restartovala současně (19. 9. 10:21, 25. 9. 14:43); zásek levé
  12. 9. 13:13 skončil 2 s po zbourání pravé. Vysvětluje to i to, proč léčí jen recyklace kontextu,
  která shodí **všechny** pipeline.
- ⚠️ **Odvozené, ne změřené:** že výčet jde podle čísla portu. **Nevyloučené:** kabel, který 13. 9.
  zůstal v `2-1.3` (prohodily se kabely, na kterém konci, zapsané není), a vadné porty 3 a 4 hubu
  (`2-1.4` hlásil 1. 9. chybu −71). Statistická síla je malá (n = 4–6), journal z Pi v repu není.
- **Jak to rozhodnout:** (a) do Trace při výjimce v `Query` zapsat, na kolikátém a na kterém zařízení
  padla; (b) bez kódu pravou kameru na port s **nižším** číslem než levá — při pořadí výčtu přejde
  zásek na levou; (c) `Query`, které výjimku jednoho zařízení přeskočí — předpověď: zásek A zmizí.
- ✅ **Autor 13. 10. 2026 rozhodl pro (c) i (a) — v kódu, na zařízení neběželo.** `RealSenseShared.Query`
  prochází zařízení přes `VycetZarizeni` (`ARBot.HAL`, testy): chyba jednoho zařízení se zapíše
  a hledá se dál; `null` jen když hledané nenašlo a něco hodilo. Trace: při selhání „`<kamera>:
  QueryDevices selhalo: <zpráva> [zarizeni k/n (krok): …; hledane mezi ostatnimi neni]`", a když se
  hledané našlo ZA zařízením s chybou (do 13. 10. tvrdý zásek), škrceně „`<kamera>: QueryDevices:
  zarizeni k/n (cteni udaju): failed to set power state - preskoceno, hledane nalezeno jako zarizeni
  m/n`". Kroky: `vycteni seznamu zarizeni`, `vytvoreni zarizeni`, `cteni udaju`. Po první jízdě
  s novou binárkou se tak ukáže, jestli hypotéza sedí (hlášky „preskoceno" a 0 záseků A), nebo ne.
- Společný spouštěč obou kamer (souběžná zamrznutí ≥ 5 s 19. a 25. 9.; 1. 10. navíc šest souběžných
  mezer 1–3,4 s) míří na hub, řadič, napájení nebo sdílený kontext; 11. 10. přímo v desce na USB-C
  zdroji k Pi (mimo měnič) nebylo za 3,1 h žádné zamrznutí a 22. 11. s měničem D42V110F5 za 3 h taky ne — to ale
  testuje jen spouštěč, ne zásek.

#### ⚠️ Zásek má DVĚ podoby a ta druhá se dlouho schovávala

Po prohození portů se ukázalo, že tentýž zásek umí vypadat dvojím způsobem:

| podoba | co dělá dotaz na sběrnici | jak se pozná |
|---|---|---|
| **A** | hodí `failed to set power state` | v logu každou vteřinu `QueryDevices selhalo` |
| **B** | **projde a kameru nenajde** | v logu **nic** — driver mlčky zkouší dál |

Obojí má tutéž příčinu: po teardownu si zařízení vezme zpátky `uvcvideo` a librealsense se
k němu už nedostane (ověřeno `readlink` na `/sys/bus/usb/devices/2-1.*/…:1.0/driver`).

⚠️ **Podoba B nespouštěla zotavení vůbec**, protože `RecoveryNeeded` počítalo jen *selhané* dotazy.
Kamera tak zůstala mrtvá a **v logu po ní nebyla ani stopa** — z venku se to pozná jen podle
rostoucího stáří senzoru na stránce. Opraveno 13. 9. 2026: počítá se **každý neúspěšný pokus
o připojení**. Skutečně odpojený kabel od toho odliší příznak `everConnected` (kamera, která nikdy
nenaběhla, zotavení nespouští — jinak by u chybějícího kabelu bral lék dolů i zdravé kamery).

#### ⚠️ T265 se při tom rozbila jinak — a tuhle poruchu recyklace kontextu NEVYLÉČÍ

Po prohození začala T265 dělat něco jiného než D435: **připojí se, ale nedává pózu**
(`5 s bez pozy` → restart pipeline → dokola), její vlastní hardware reset selže na
`failed to set power state` a **nepomůže ani restart služby**. To je dokumentovaný stav po
zpackaném bootu (viz sekce o `tm_boot` výš) — chce to **fyzicky odpojit a zapojit kameru**,
softwarem se to spravit nedá. ✅ **Potvrzeno týž den:** po replugu (19:04) je T265 hned zdravá —
hlásí se jako `8087:0b37`, stáří zpráv 0,01 s a hlídka `5 s bez pozy` mlčí.

⚠️ **A z toho vzešla regrese, kterou bylo nutné hned opravit.** T265 byla do zotavení zapojena
týž den (implementuje `IRecoverableCamera`, takže se před výměnou kontextu uvolní — to je správně
a funguje). Jenže protože její poruchu recyklace **nelecí**, hlásila si o zotavení pořád dokola
a supervizor kvůli ní **bral každých 60 s dolů i obě zdravé D435** a pokaždé zastavil robota.
Léčba: **odstup se po neúspěšném zotavení zdvojnásobuje** (60 s → 2 → 4 … nejvýš 15 min) a do logu
jde hláška, která rovnou říká, co s tím (fyzický replug). Ověřeno na robotu. ⚠️ **Tahle podoba v kódu nezůstala:** týž den ji nahradilo třetí kritérium — vzdání po třech zotaveních za 15 min (`MaxZotaveniVOkne`), protože si zdvojnásobený odstup sám natahoval nad práh; odstup je stálých 60 s (`MinOdstup`, od 12. 10. 2026 měřený od konce zotavení).

**Poučení, které platí obecně:** lék, který oslepí všechny kamery naraz, se **nesmí opakovat
donekonečna**. Šedesátisekundový odstup, se kterým to bylo napsané, na to nestačil — u poruchy,
kterou lék neřeší, byl pořád horší než porucha sama.

### ⚠️ Levá D435 po restartu pipeline ZTICHLA úplně — jiná třída záseku (23. 9. 2026)

`records/test/20260923-143515.rec` (mise Track, Modřany). Průběh podle `ARBot.Analyze log`:

| čas | co |
|---|---|
| 14:38:44 | pravá D435: barva zamrzla → restart pipeline → 15× `QueryDevices selhalo: failed to set power state` |
| 14:39:02–04 | supervizor: `StopHold`, recyklace kontextu, **obě kamery zpět** (14:39:16/17) |
| 14:40:53 | **levá** D435: barva zamrzla → „restart pipeline (celkem 1x)" |
| 14:40:53–14:45:58 | o levé kameře **ani řádka**, snímky z ní žádné (poslední po 338 s), pravá jede do konce |

Na rozdíl od záseků 12.–18. 9. tu **vlákno kamery nehlásí nic**: ne neúspěšné dotazy (ty by po
15 pokusech spustily supervizor, od posledního zotavení uběhlo 109 s, tedy nad limitem 60 s),
ne připojení, ne chybu. Vlákno tedy **zatuhlo v nativním volání** RealSense (`pipeline.Stop`,
`Dispose`, `QueryDevices` nebo `Start`) — které to bylo, se ze záznamu zjistit nedá. T265 přitom
logovala dál ~45×/min, sdílený zámek dotazů tedy volný byl.

**Podezřelé místo v kódu:** hlídka zamrzlého streamu volala `Teardown()` **uvnitř
`using (frames)`**, tedy zastavovala pipeline, zatímco vlákno drželo její neuvolněný frameset.
Všechny ostatní cesty (timeout, výjimka) bourají až po uvolnění. Stejná cesta 13. 9. doběhla, takže
to deterministické není — **je to podezření, ne dokázaná příčina.** Od 24. 9. 2026 se bourá až po
uvolnění framesetu a nativní volání hlídá `NativeCallWatch` (limit `hangwatch=`, 20 s): při
zatuhnutí zapíše do `Trace`, **ve kterém volání** vlákno visí, a runtime pořídí minidump
(`logs/hang-kamera-*.dmp`). Neléčí to: zatuhlé nativní volání nejde přerušit a recyklovat kontext
pod ním by byl nativní pád; kamera zůstane mrtvá do restartu procesu. **Autor 24. 9. rozhodl, že
se to tak má nechat** — restart služby by přerušil misi, robot jede dál s jednou kamerou (viz
[decisions.md](decisions.md), 24. 9. 2026). Registr:
`hw-d435-vlakno-zatuhlo-po-restartu`. ⚠️ **Na zařízení neběželo.**

### ⚠️ Dvě D435 přímo v desce: s měničem D24V90F5 se deska při rozjezdu streamu RESETOVALA (11. 10. 2026), s D42V110F5 drží 3 h ve stání (22. 11. 2026)

Mělo jít o přeměření výpadků kamer **bez hubu** (společný hub a řadič obou kamer jsou podezřelí
ze souběžných výpadků z 1. 10., `hw-d435-vypadky-za-provozu`). Změřit se to nedalo: s oběma
kamerami přímo v USB3 portech desky (levá `fc000000`, pravá `fc400000`) se deska **tvrdě
resetuje ve chvíli, kdy se rozjedou pipeline obou kamer** — journal z každého takového bootu končí
kolem 8. s (zbytek se nestihl zapsat), pstore je prázdný, tedy výpadek napájení, ne pád jádra.

Desku napájel z 12 V měnič **Pololu D24V90F5** (5 V, 9 A), od 22. 11. 2026 **D42V110F5**
(5 V, 11 A); parametry obou v [Napájení elektroniky — měnič 5 V](#napájení-elektroniky--měnič-5-v).
„Jiný“ zdroj večer 11. 10. byl **originální USB-C napájecí zdroj k Orange Pi**, tedy 5 V rovnou
do desky **mimo měnič** (autor 27. 11. 2026). Kam byl připojený „externí“ zdroj bez proudového
omezení, výslovně zapsané není; zápis z 11. 10. ho bere jako náhradu baterie, tedy nejspíš na
vstupu měniče.

| zapojení (vše přímo v desce) | výsledek |
|---|---|
| obě, baterie (levá na USB 2) | 13 bootů za 9 min, pád **do 0,1 s** po „pipeline pripojena" obou kamer |
| obě, externí zdroj (levá na USB 2) | pád ~13 s po připojení pipeline |
| obě, externí zdroj, **obě USB 3.2** | pád do 0,1 s, deska pak 6 min mimo síť |
| jen pravá | drží |
| jen levá | drží |
| obě, originální USB-C zdroj k Pi, mimo měnič (11. 10. večer) | drží, 3,1 h |
| obě, **měnič D42V110F5 místo D24V90F5** (22. 11.) | drží, 3 h |

- **Baterie to není** (externí zdroj bez proudového omezení, pád trvá) a není to ani jedna
  kamera nebo port — vadí až **současný rozjezd dvou kamer** napájených z desky. Na napájeném hubu
  tytéž kamery jezdily týdny.
- **Ustálený úbytek je malý** (11. 10., multimetr, měnič D24V90F5): 5 V na liště desky 4,90 V bez
  kamery, 4,85 V s jednou streamující. Deska byla napájená **měničem Pololu D24V90F5 (5 V, 9 A)
  z 12 V** (výstup nejde zvednout), kapacita tedy stačí. ⚠️ To byla úvaha z jmenovitých 9 A:
  odběr se dvěma kamerami změřený není a podle grafu výrobce dá D24V90F5 při 12 V bez chladiče
  trvale ~8 A (upřesněno 27. 11. 2026). S D42V110F5 dává měnič **4,98 V** (autor, 27. 11. 2026;
  místo a odběr při měření neuvedené). Zbývá
  **krátký propad při skoku odběru** (rozjezd streamů a laserových projektorů), který multimetr
  nezachytí. Podporuje to i to, že zapojení jedné kamery za běhu jednou shodilo zařízení na dvou
  jiných řadičích (USB 2 hub s motorovou jednotkou a pravou kameru), data nesdílí nic, jen 5 V.
  ⚠️ Osciloskopem propad chycený **není**.
- ✅ **Večer téhož dne na JINÉM zdroji obě kamery přímo v desce drží** (3,1 h bez restartu
  desky). Byl to **originální USB-C zdroj k Orange Pi, mimo měnič** (autor 27. 11. 2026) —
  příčinou resetů je tedy napájecí cesta, ne kamery ani deska, a ukazuje to na **měnič
  D24V90F5**. ⚠️ Stálo tu „napájecí cesta **před měničem**“
  (doplněno 12. 10., `5a3a706`, opraveno 27. 11. 2026) — USB-C zdroj měnič obchází, takže běh
  ukazuje spíš opačně. Potvrdil to běh 22. 11.: ze 4 článků
  LiFePO4 jako při resetech, jen s novým měničem, deska drží (níž). **Podle autora D24V90F5
  vadný nebyl, jen jeho vlastnosti neodpovídaly požadavkům** (27. 11. 2026); které, neuvedl. Do výměny se v úvahu bral **kondenzátor u vstupu desky**
  (1 000–2 200 µF low-ESR) nebo napájení kamer mimo desku (USB 3 injektor); dnes jsou to zálohy,
  kdyby D42V110F5 za jízdy nestačil. Softwarová varianta (rozjíždět kamery postupně) by nepokryla
  restart pipeline za provozu.
- ✅ **A měření bez hubu tím proběhlo:** stojící robot, 3,1 h, **0 zamrznutí streamu, 0 restartů
  pipeline, 0 tvrdých záseků** (na hubu 28. 9. 4,1 zamrznutí/h). ⚠️ Současně se ale změnil i zdroj
  (a chyběla motorová jednotka), takže hub od napájení odliší až kontrolní běh na témž napájení
  s kamerami na hubu (dnes tedy s deskou na měniči D42V110F5). SoC bez větráku ustálený na
  63–65 °C (škrcení od 75 °C).
- ✅ **22. 11. 2026 s vyměněným měničem 5 V v robotu** (autor: Pololu D42V110F5 místo D24V90F5,
  vyměněný asi půl hodiny před během, model zapsaný 27. 11.; do té doby tu stálo „vyměněný zdroj“) deska s oběma kamerami přímo
  nabootovala bez resetu a stojící robot jel **3 h (14:18–17:18): 0 zamrznutí, 0 restartů
  pipeline, 0 `QueryDevices selhalo`, 0 `NativeCallWatch`**, služba bez restartu, obě kamery
  celou dobu na 5 Gb/s. Tentokrát ze 4 článků LiFePO4 (autor), s motorovou jednotkou a s větrákem
  (SoC 33–38 °C, NVMe do 43 °C); ⚠️ VN100 ani GPS připojené nebyly. Bez hubu je to dohromady **6,1 h bez jediné
  události** — na hubu by se za tu dobu čekalo ~25 zamrznutí a 4,9–8,5 tvrdých záseků (P(0)
  0,02–0,7 %). Hub od napájení to pořád neodliší: oba běhy jely na jiném napájení než ty na hubu
  (ty nejspíš na D24V90F5; kdy byl do robotu osazený, zapsané není), 11. 10. večer na USB-C
  zdroji mimo měnič, 22. 11. na D42V110F5 — souhrn 6,1 h tedy sčítá dva různé stavy napájení. Za jízdy
  to ověřené není; krátké souběžné výpadky obou kamer journal nevidí. **Podle autora D24V90F5
  vadný nebyl, jen jeho vlastnosti neodpovídaly požadavkům** (27. 11.); které, neuvedl —
  katalogové rozdíly jsou v [Napájení elektroniky — měnič 5 V](#napájení-elektroniky--měnič-5-v), ale odezvu na skok zátěže neuvádí ani
  jeden z nich. **Kamery jsou od výměny v robotu přímo v desce** (autor 27. 11.), hub v cestě není.
- **Levá kamera chce dobrý kabel.** Přímo v desce naskočila **jen na USB 2** se třemi kabely
  (včetně kabelu pravé kamery, se kterým pravá jede na 5 Gb/s), na obou portech i po otočení
  USB-C — a s kabelem, který vedl do hubu, hned na SuperSpeed. Její SuperSpeed linka je tedy na
  hraně a kabel od hubu má zůstat u ní. Jádro u ní SuperSpeed vůbec nezkouší (`new high-speed`
  hned), na USB 2 nehlásí sériové číslo (`SerialNumber=0`).
  ✅ Vedlejší výsledek: **`UsbLinkCheck` poprvé zabral na zařízení** — „USB 2.1 - POZOR, kamera
  nenabehla na SuperSpeed".
- ⚠️ **Když jedna kamera chybí, driver ji ~1×/s hledá** (`QueryDevices selhalo: failed to set
  power state`) a sahá přitom na streamující kameru — týž mechanismus jako hon na T265
  (`hw-d435-vlakno-zatuhlo-po-restartu`). Výpadky se proto nemají měřit s jednou kamerou odpojenou.

Registr: `hw-d435-primo-do-desky-reset`.

### Sériové porty na Orange Pi

Na Pi **nejede žádný onboard UART** — všechny tři sériové periferie visí na USB.
Jediný živý `/dev/ttyS*` je `ttyS7` a drží si ho bluetooth (`brcm_patchram_plus`);
`/dev/ttyS0`, které bylo do 31. 8. 2026 v kódu jako odhad, **vůbec neexistuje**.

V `ARBotHW.Init` jsou proto zapsaná jména z `/dev/serial/by-id`, ne `ttyUSB0`/`ttyACM0`:

```
UartAHRS=/dev/serial/by-id/usb-Silicon_Labs_CP2102_USB_to_UART_Bridge_Controller_0001-if00-port0
UartMotor=/dev/serial/by-id/usb-Roboteq_Motor_Controller_SDC2XXX-if00
UartGPS=/dev/serial/by-id/usb-u-blox_AG_-_www.u-blox.com_u-blox_GNSS_receiver-if00
```

**Proč `by-id` a ne `ttyACM0`:** čísla uzlů se přidělují podle pořadí enumerace USB,
takže prohození GPS a motoru po restartu nebo po přepojení kabelu je reálné — a bylo by
**tiché**, protože oba jsou `ttyACM*` a oba se otevřou. Jméno v `by-id` plyne z USB
deskriptoru. (Zbývající past: převodník CP2102 má sériové číslo `0001`, takže druhý
CP2102 v systému by na jméno kolidoval. Dnes je tam jediný.)

**Rychlost má význam jen u IMU.** Motor i GPS jdou přes USB CDC-ACM, kde je nastavená
rychlost bezvýznamná — data tečou stejně na 9600 i na 921600 (proměřeno). `Uart` jim ji
sice nastavuje (115200, resp. 921600), ale nic to nedělá. Skutečný UART je jen za CP2102
k VN100 a tam na 115200 opravdu záleží.

**Motor po startu mlčí, dokud mu něco nepošleš.** Roboteq nezačne posílat telemetrii
(`DI= / C= / V= / A=`), dokud nepřijme první bajt — pasivní posluch tam vidí 0 B na všech
rychlostech. Není to závada. Reálný driver to nepozná, protože `SDC2160Ex` hned
v konstruktoru posílá `^ECHOF 1`. Odpověď na `?FID`: `Roboteq v1.7 SDC2XXX 10/13/2016`.

**Od 1. 10. 2026 skript posílá i čas jednotky** — řádek `T=<ms>` **před** `DI=` (čítač modulo
10⁹). Data přes USB CDC chodí v dávkách, takže čas příchodu má jitter (12 / 12 / 9 ms při vzorkování
po 11 ms) a rychlost kol z něj nadsazovala dráhu ve fúzi o ~1,9 % (`lok-fuze-poza-pred-koly`).
Skript je **`Src/RoboRun/RizeniDiffPodvozku.mbs` (verze 2.1, vypisuje ji po startu)** — to je
primární zdroj, komentář v `SDC2160Ex.cs` je jen kopie. **Do jednotky se nahrává ručně**
(Roborun+ / MicroBasic) a jde to i pod starou binárku (řádek `T=` přeskočí). Že jednotka čas posílá, je vidět v záznamu
(`MotorStateBase.DeviceTimeMs ≥ 0`, `fusionreplay` blok 9).

**Od 5. 10. 2026 je skript ve verzi 2.2 — rampy zvlášť** (rozhodnutí autora, `hw-motor-rampa-jednotky`):
`VAR 1/2` **běžná jízda** (jedna rampa pro rozjezd i brzdění) a **`VAR 9` brzdění pod nouzovým
zastavením (`DI3`) a watchdogem** — brzdí se, když velikost rychlosti klesá (u jízdy vzad roste
hodnota). Samostatné běžné brzdění (`VAR 8`) se 6. 10. 2026 zrušilo (autor): s různou rampou pro
rozjezd a brzdění by změna rychlosti nebyla symetrická. Jednotky
všech ramp: **tisíciny plného rozsahu rychlosti za sekundu** (`MotorAcceleration.ToScriptUnits`,
plný rozsah = `Profile.MaxTheoreticalSpeed` 2,21 m/s, do 1. 1. 2027 2,16); do 5. 10. sel do skriptu převod pro nativní
`!AC` a rampa byla 2,6× strmější, než říkal `Profile`. Hodnoty z hostitele: `MotorRamps.FromProfile()`
= `MaxAcceleration` 0,40 / **`EmergencyDeceleration` 1,0 m/s²** (to, s čím
robot fakticky brzdil celé září). **Nula v proměnné rampu nezmrazí**: skript dosadí výchozí hodnoty
(`defAcc` 185 = 0,40 m/s², `defEmDec` 463 = 1,0 m/s²), takže i po restartu jednotky, než host rampy
pošle, brzdí pod stopem nouzovou rampou. Skript každý cyklus posílá řádek **`ED=`** (účinné nouzové
zpomalení) před `T=`; driver ho čte a jednou za běh ohlásí do `Trace` — s hodnotou, nebo že
**v jednotce je starší skript** (pak nouzové zastavení brzdí běžnou rampou, po opravě převodu
0,40 m/s²: z 1,7 m/s ~3,6 m). Starý driver řádek `ED=` přeskočí jako `T=`.
✅ **Skript 2.2 je v jednotce od 11. 10. 2026** (nahrál autor; binárka 1.0.283.26181 hlásí „skript
jednotky brzdi pri nouzovem zastaveni 1.00 m/s² (463 jednotek, shodne s nastavenim)“).
✅ **Nouzové zastavení ověřeno za jízdy 31. 12. 2026:** brzdí 1,03 m/s², z 1,7 m/s na 1,37 m
(`20261231-132556.rec`). Watchdog zvlášť ověřený není.
⚠️ **Tlačítko nouzového zastavení je výkonové** (autor 1. 1. 2027): malým signálovým proudem vstupu `DI3` se
kontakty neočistí, zoxidují a občas vypadnou. Robot pak za jízdy sám přibrzdí nebo zastaví (bezpečná strana,
vstup je aktivní v nule). Pomáhá prohnat kontaktem ~5 A, oxid se vypálí a nějaký čas je klid; vodič
předtím odpojit od `DI3`. Viz `hw-nouzove-zastaveni-preskakuje`.
Kopii u driveru hlídá test `KopieSkriptuUDriveru_ShodnaSMbs`. ⚠️ Hláška „starý skript“ do
11. 10. přišla i tehdy, když jednotka **chyběla** (počítaly se i neúspěšné rámce, po ~50 s) —
opraveno, starší binárky ji při odpojené jednotce vypisují falešně.

**Nahrát skript jde i bez přepojování kabelu z Pi** (zjištěno 23. 12. 2026, nevyzkoušeno): Roborun+
posílá skript obyčejnou sériovou linkou (`%SLD 321654987` v jeho `Controller.dll`) a jeho překladač
umí skript uložit jako Intel HEX (*Export HEX*). Týž postup používá otevřený ROS driver Clearpath
(`roboteq_driver`, `Controller::downloadScript`): zastavit skript, `%SLD 321654987`, čekat na
`HLD`, pak řádky hexu po jednom a na každý odpověď `+`. **Nejjednodušší cesta: Roborun+ se umí
připojit přes TCP** (*COM Port* → `TCP`, zadá se IP a port; autor 23. 12. 2026), takže stačí port
jednotky na Pi vystavit do sítě (`socat` na Pi je, firewall vypnutý):

```
sudo systemctl stop arbot      # sluzba drzi port vyhradne
socat TCP-LISTEN:4001,reuseaddr FILE:/dev/serial/by-id/usb-Roboteq_Motor_Controller_SDC2XXX-if00,raw,echo=0
# Roborun+: COM Port = TCP, IP 192.168.66.1, port 4001 -> Scripting -> nahrat skript
# pred odpojenim: Script -> Run/Restart; po odpojeni socat skonci sam
sudo systemctl start arbot     # v journalu hlaska ED= se shodnou rampou
```

✅ **Připojení ověřeno 23. 12. 2026** (`socat -v` zapisoval provoz): Roborun+ v režimu TCP posílá
holý proud bajtů jako po sériové lince, přečetl typ (`TRN=SDC2XXX:SDC2160`), firmware
(`Roboteq v1.7 SDC2XXX 10/13/2016`) i celou konfiguraci (jen čtecí `~`, žádné `^`). Samotné
nahrání skriptu tudy zatím neproběhlo. Co Roborun+ jednotce posílá sám, a na co dát pozor:
- při připojení `!EX` (nouzové zastavení řadiče) a po přečtení konfigurace `!MG` (uvolnění);
- po přechodu na záložku *Run* přišlo `!r 0` a **skript stál** (z logu nejde rozlišit, jestli to
  poslal Roborun+ sám, nebo tlačítko *Pause*). **Před odpojením skript spustit** (*Script* → *Run*
  nebo *Restart*, `!r 2`): služba `arbot` skript nespouští, takže by jednotka mlčela až do vypnutí;
- záložka *Run* posílá příkazy motorům (`!M …`), kola se točí, pokud není stisknuté nouzové
  zastavení (při zkoušce se enkodéry pohnuly z `0:4` na `5767:2989`).

Po odpojení Roborun+ `socat` skončí sám, pak `sudo systemctl start arbot` a v journalu hláška
`ED=` se shodnou rampou (23. 12. 2026 prošlo, všech pět senzorů OK). Záložní cesty, kdyby TCP
nestačilo: nahrávač přímo z Pi (hex vyexportovaný v Roborun+) nebo USB/IP.

Porty **znovu najde skript [`OrangePi5Ultra/find-serial-ports.sh`](../OrangePi5Ultra/find-serial-ports.sh)**
(pasivně, bez zápisu do portů): inventura `by-id` / `lsusb` / živých `ttyS*`, pak posluch
a rozpoznání podle toho, co která periferie vysílá, a nakonec výpis hotových `Uart*=`
parametrů.

⚠️ **Po odpojení a novém přihlášení USB se port sám znovu neotevře** (23. 12. 2026): na Linuxu
zůstane `SerialPort.IsOpen` po odpojení `true` a `Uart` port po chybě nezavírá, takže služba čte
ze smazaného uzlu (`/proc/<pid>/fd` → `/dev/ttyUSB0 (deleted)`), dokud se nerestartuje. Senzor
pak na stránce mlčí a odpojená motorová jednotka se dokonce hlásí OK (fail-rámce). **Při hledání
poruchy USB proto po každém přepojení restartuj službu**, jinak se zdravé zařízení tváří jako
mrtvé. Registr `prov-uart-mrtvy-port-po-usb`, `prov-motor-odpojeny-hlasi-ok`, průběh dne
`hw-usb-rozpad-23-12`. Zapojení po úpravě kabeláže téhož dne: obě D435 přímo v USB 3 (bus 2 a 8),
VN100 (CP2102) a GPS na rozbočovači Super Top `14cd:8601` (bus 4, porty 1 a 3), motorová jednotka
přímo v desce (bus 7). Rozbočovač Genesys `05e3:0608`, na kterém jednotka do té doby visela, hlásil
na portu 2 „disabled by hub (EMI?)“; prověřený není, proto ho nepoužívat. Od té doby se rozpad neopakoval
(jízda 31. 12. 2026, 73 min bez výpadku VN100, GPS i motorové jednotky), možná šlo o špatně zasunutý kabel.

Poznámky:
- Přiřazení COM portů na Windows bylo odečteno za běhu (VN100 na COM5 potvrzeno; motor na
  COM9 byl v jedné relaci hlášen jako chyba „port nenalezen" — tj. buď jiný port, nebo odpojeno).
- VN100 má konfiguraci (reference frame rotation, binární výstup) uloženou ve flash —
  detaily a montáž viz [imu-and-frames.md](imu-and-frames.md).
- **Identita VN100:** model **VN-100S-BB**, firmware **3.0.0.0**, HW revize **7**, sériové číslo
  **100016133**. Zdroj je hlavička exportu `vn100-2026-7-8-nastavei z arbot2.sencfg` (kořen repa,
  8. 7. 2026); že je to **týž kus, který je dnes v robotu**, potvrdil autor 25. 9. 2026.
  `deploy/vnprobe.sh` čte z identifikačních registrů jen registr 1 (model); FW je v registru 4,
  HW revize ve 2 a sériové číslo ve 3.
  **Aktuální FW od VectorNavu je v3.1.0.0 (březen 2023)** (autor, 25. 9. 2026), náš kus je tedy
  o verzi pozadu. Co 3.1 opravuje, zjištěné není. Jako příčina driftu kurzu z 23. 9. je FW
  hypotéza, ne nález (týž FW při dobrých jízdách 12. a 18. 9.) — viz registr
  `lok-freerun-kurz-staci-na-zapad`.
- Výběr platformového HAL (D435/T265 wrapper) viz [build-and-platforms.md](build-and-platforms.md).

## Verze 800 — přestavba v prosinci 2026

Označení, důvody a výčet zadal autor 30. 12. 2026; veřejný popis s fotkami je na webu
([web/pages/stavba-800.html](../web/pages/stavba-800.html)).

- **Proč:** při říjnové jízdě praskla přepážka držící ostruhu, díly z PLA se zkroutily v horkém autě
  (podle záznamů mezi 27. a 29. 9., viz níž) a stará baterie byla nafouklá.
- **Zůstalo:** Orange Pi 5 Ultra, 2× D435, VN100, GPS, SDC2160, příruby motorů, motory, hnaná kola,
  ostruha, LED pásky.
- **Nové:** korpus a budka z PETG, vzpěry z hliníkové trubky Ø 22 mm, články EVE C40, BMS
  JBD-DP04S007, větráky. Rozměry: **šířka 440 mm i s koly** (změřeno), délka 415 mm (kola 15 mm před tělem),
  výška 515 mm; hmotnost **8 kg**, uvézt by měl 5l soudek piva (neověřeno).
- **Uspořádání:** vpředu Orange Pi a pod ním motorová komora se zásuvkou Ethernetu, vzadu články po dvou,
  mezi nimi SDC2160 a nad ní BMS, za nimi držák ostruhy s nouzovým zastavením. VN100 je v budce,
  anténa GPS v jejím víku.
- **Rozchod 0,38 m** (středy kol, změřil autor 30. 12. 2026), dřív 0,41 (`hw-rozchod-verze-800`).
- **Větráky:** 2× SUNON MF40201V3-1000U-A99 (40 × 40 × 20 mm, 12 V), pod robotem, foukají dovnitř. Vzduch jde
  motorovou komorou k Orange Pi, tam se dělí: kolem článků, BMS a SDC2160 ven, a trubkami do budky a ven.
- **Vzpěry:** trubka 22/19 mm, vedou jimi USB kabely do budky.
- **GPS:** deska [ELT0137](https://gnss.store/products/elt0137) (NEO-M9N, vícepásmová anténa, USB; nese
  i magnetometr LIS3MDL, který se nepoužívá).
- **Hnaná kola:** pneumatiky HPI Dirt Buster Rib, směs M, 170 × 60 mm (#4831, předek HPI Baja 5B), disky
  HPI Super Star 120 × 60 mm (#3221), potvrdil autor.
- **Průsvitka** ve víku budky: okénko na LED diody GPS (napájení a fix).
- **Spoje:** horní a spodní díl korpusu 8× M3, držák ostruhy k hornímu dílu 4× M6.
- **Tisk:** matně černý PETG, 6 vrstev ve stěně, výplň 25 % gyroid; 2,4 kg, horní díl korpusu 22 h, celkem přes 50 h.
  Tiskl kamarád autora na Bambu Lab se dvěma tryskami (podle popisu nejspíš H2D).
- **Modely** jsou v [3D/](../3D/) (3MF z Fusion 360, společné souřadnice sestavy; chyby ze stavby opravené).
  Po novém exportu spustit `python tools/model3d.py`, jinak 3D model na webu zůstane starý.

## Mechanika — díly tištěné z PLA (do verze 800)

- ⚠️ **Díly z PLA nesnesou horké auto** (autor, 13. 10. 2026): robot stál v horkém dni v autě
  a díly z PLA se zdeformovaly; podle záznamů to bylo mezi 27. 9. večer a 29. 9. odpoledne 2026
  (28. 9. záznam nemá). Tehdy si toho nikdo nevšiml (29. 9. autor uváděl „na robotu se nic
  neměnilo“) a robot tak jezdil — našlo se to až o dva
  týdny později z dat: `ARBot.Analyze montaz` ukázal, že
  se **obě D435 sklopily o ~2,4°** (nos dolů) proti všem jízdám do 27. 9. (`hw-naklon-robotu-od-29-9`,
  [traversability-grid.md](traversability-grid.md), sekce „Montáž kamer z roviny země"). VN100 měl
  29. 9. 47–54 °C proti 28–36 °C v jízdách 25. a 27. 9. (starší záznamy teplotu nenesou). Runtime přitom dál počítal se starou montaží
  z `Profile`, takže **jízdy 29. 9. a 1. 10. jely s geometrií kamer, kterou neznal**.
- PLA měkne už kolem **55–60 °C** (teplota skelného přechodu, orientační údaj výrobců) a tolik
  interiér auta na slunci snadno přesáhne. Díly se předělají (materiál rozhodne autor).
- **Po každém podezření na mechanickou změnu** (horko, náraz, přestavba) pustit nad první jízdou
  `ARBot.Analyze montaz --od=<datum>` — skok v tabulce jízd podle času je vidět hned a stojí to
  minuty, kdežto neznámá montáž tiše kazí grid. Při sklopení se nejvíc pokazí **sémantika** (barva se
  do gridu promítá přes rovinu země, ve 3 m o ~0,3–0,5 m vedle) a **absolutní výšky** (stín barvy
  podle výšky); hloubková geometrie a hrany koridoru se skoro nepohnou (spočteno,
  [traversability-grid.md](traversability-grid.md)).

## Pohon — motory a kola

**Strany pohonu od přestavby 25. 12. 2026:** kanál 1 motorové jednotky = **levé** kolo (vpřed záporně),
kanál 2 = **pravé** (vpřed kladně); do té doby to bylo naopak. Počítá s tím `SDC2160Ex` (kladné `VAR 3`
= vpřed) a hlídají to testy v `MotorDriverErrorFrameTests`. Motor a jeho enkodér se musí přehazovat vždy
spolu a po přehození stran zpět by robot jel obráceně (registr `hw-pohon-obraceny-smer`). Nouzové
zastavení motory neodpojí, jednotka dál drží polohu; výkon vypne až `!EX` (zpět `!MG`).

- **Motory: MY36GP-555, 12 V, 296 ot/min** (autor, 9. 10. 2026) — planetová převodovka Ø 36 mm
  s motorem řady 555; 296 ot/min je katalogová hodnota **naprázdno na výstupu převodovky** při 12 V.
  Řídí je Roboteq SDC2160 (`SDC2160Ex`, skript `Src/RoboRun/RizeniDiffPodvozku.mbs`).
- **Parametry v kódu** (`Profile.cs`, větev „rychlý motor"): převod **27 : 1**, otáčky naprázdno
  **260 ot/min** na výstupu, enkodér **16 × 4 = 64 pulzů na otáčku MOTORU** (driver ho násobí
  převodem → 1 728 pulzů na otáčku kola), poloměr kola 0,0859 m × 0,946 (stlačení pneumatiky,
  změřeno 31. 12. 2026 na verzi 800 s novými plášti; PI měla 0,923, staré pláště byly nejspíš měkčí, `hw-prumer-kola-verze-800`), rozchod 0,38 m (verze 800; PI měla 0,41, `hw-rozchod-verze-800`), strop rychlosti `maxspeed=` 1,2 m/s.
- ⚠️ **260 v kódu ≠ 296 v katalogu — a neměnit podle katalogu.** Z `MotorMaxRPS` vzniká
  `MaxTheoreticalSpeed` (2,21 m/s) a to je **plný rozsah** příkazů pro motorovou jednotku: driver
  posílá rychlost jako tisíciny `MaxTheoreticalSpeed` a z ní počítá i jednotky ramp
  (`MotorAcceleration.ToScriptUnits`). Hodnota tedy musí sedět na **maximální otáčky nastavené
  v Robotequ** (MXRPM v uzavřené smyčce rychlosti), ne na štítek motoru — jinak se rozjede škála
  rychlosti i ramp. Proč je tam 260 (měření pod zátěží, nebo nastavení jednotky), zapsané není;
  ověřit čtením konfigurace jednotky (Roborun+). Převod 27 : 1 odpovídá katalogovým 296 ot/min
  zhruba (555 má naprázdno ~8 000 ot/min, 8 000 / 27 ≈ 296); případná odchylka skutečného převodu
  se v odometrii schová do změřeného poloměru kola.
- Vypnutá větev `#else` v `Profile.cs` (6 400 ot/min, 50,9 : 1, enkodér 12) je **jiný, starší
  motor**, ne alternativa k dnešnímu.

## Napájení — trakční baterie

- **Baterie je 4S LiFePO4 ze čtyř nových válcových článků EVE C40 (40135) 3,2 V / 20 Ah, Grade A**
  (autor, 26. 12. 2026; osazené **zároveň s BMS DP04S007**, tedy nejpozději 10. 12. 2026, kdy je
  BMS v robotu zapsaná; přesné datum zapsané není), tedy **12,8 V / 20 Ah / 256 Wh** (64 Wh na
  článek). Je to 4S1P: BMS hlásí čtyři články a víc válců Ø 40 se do prostoru 92 × 65 × 285 mm
  nevejde. **Nabíječka je pro LiFePO4** (autor, 6. 10. 2026). Robot má jednu baterii, výměna
  v terénu se dělat nebude (autor).
  - Článek podle prodejců (NKON, Mivvy Energy, Evlithium):
    Ø 40 × 135 mm, ~360–375 g, 2,5–3,65 V, standardní proud 10 A, **trvale 60 A (3C)**, u části
    prodejců 50 A. Varování „10 A trvale“ u válcových 20Ah níž se týká CBAK, ne EVE C40.
    Specifikace EVE **RD-C40-S01-LF** verze A, 3/2022 ([kopie u prodejce](https://www.rcscomponents.kiev.ua/datasheets/RD-C40-S01-LF.pdf),
    čteno 1. 1. 2027; do repa nepatří, je označená jako důvěrná): konec nabíjení 3,65 V, konec vybíjení 2,5 V (v mrazu,
    T ≤ 0 °C, 2,0 V), nabíjení při **0–55 °C** a doporučeně do 20 A, pod 15 °C pomaleji (0–5 °C 0,25C, tedy 5 A, nad 80–90 %
    nabití ještě méně), vybíjení při −20 až 60 °C, trvale 60 A (kap. 2.1, 4.3.1, 4.3.2).
  - ✅ **BMS má nastavenou jmenovitou kapacitu 20 Ah** (v záznamu z 31. 12. 2026; 22. 12. měla omylem 60 Ah).
    Stav nabití sedí na odebraný náboj: za 73 min jízdy −13 % a 2,65 Ah (`hw-bms-kapacita`).
    Po resetu nebo výměně BMS hodnotu zkontrolovat, jinak varování podle procent nepřijde včas.
  - **Nastavení BMS** přečtené 1. 1. 2027 před změnou (21:48) a po ní (22:17; mění autor v aplikaci). Čteno přes BLE
    z vývojového PC, jen čtecí rámce; slouží i jako záloha.
    Čtou se dotazem `DD A5 FA 03 <začátek 2 B> <počet> …`, index 0 = registr 0x10 z
    [mapy bms-tools](https://gitlab.com/bms-tools/bms-tools/-/blob/master/JBD_REGISTER_MAP.md); přímé čtení registrů
    0x10–0x3F tahle verze bez továrního režimu odmítne (`81`). Dotaz `FA` ani jeho číslování mapa nepopisuje,
    platnost plyne z toho, že hodnoty dávají smysl (20 Ah, datum 2026-09-22, 4 články).

    | parametr | původně | od 1. 1. 2027 | poznámka |
    |---|---|---|---|
    | kapacita / kapacita cyklu | 20 / 15 Ah | beze změny | cyklus by měl být taky 20 Ah |
    | napětí článku 100 % / 0 % | 3,55 / 2,80 V | beze změny | |
    | přepětí článku (uvolnění) | 3,75 (3,60) V | **3,65 (3,50) V** | EVE: nabíjet do 3,65 V |
    | podpětí článku (uvolnění) | 2,30 (2,40) V | **2,50 (2,60) V** | EVE: doporučeně 2,5 V, v mrazu 2,0 V |
    | přepětí a podpětí baterie (uvolnění) | 15,0 (14,4) / 9,2 (9,6) V | beze změny | měnit netřeba: meze článků (4 × 3,65 = 14,6 a 4 × 2,5 = 10,0 V) zasáhnou dřív |
    | nadproud nabíjení / vybíjení | 70 / 70 A | **20 / 60 A** | EVE: nabíjet nejvýš 20 A, vybíjet 60 A trvale |
    | nabíjení: teplota max (uvolnění) | 65 (55) °C | **55 (45) °C** | EVE: do 55 °C |
    | nabíjení: teplota min (uvolnění) | −10 (−5) °C | **0 (5) °C** | EVE: od 0 °C |
    | vybíjení: teplota max (uvolnění) | 75 (65) °C | **60 (50) °C** | EVE: do 60 °C; BMS pak vypne celý robot, dokud baterie nevychladne na 50 °C |
    | vybíjení: teplota min (uvolnění) | −20 (−10) °C | beze změny | EVE: od −20 °C |
    | vyvažování, okno 15 mV, i bez nabíjení | od 3,30 V | **od 3,40 V** | 3,30 V je v ploché části křivky, kde rozdíl napětí o nabití skoro nic neříká; od ~3,4 V podle zkušeností uživatelů ([fórum Victron](https://community.victronenergy.com/t/jkbms-settings/29357)), výrobce to neuvádí |
    | čidla / články | 1 / 4 | beze změny | |

    Uvolnění 5 °C znamená, že když BMS nabíjení v mrazu zakáže, povolí ho až od 5 °C.

    Zkrat, druhý stupeň nadproudu a zpoždění (od indexu 0x28) mají u téhle verze jiné kódování než v mapě,
    nevykládat (spolu se změnou se posunuly i indexy 0x73, 0x74 a 0x76–0x78, význam neznámý). Při obou čteních 13,17 V,
    články ~3,294 V, 21,5 °C, proud 0 a žádná ochrana aktivní.

    ⚠️ **Stav nabití přitom skočil ze 49 na 41 %** (9,74 → 8,20 Ah za 29 min při proudu 0 a stejném napětí), takže ho BMS
    po změně napěťových mezí nejspíš znovu odhadla z napětí (po pozdější změně teplot už neskočil): její tabulka má 40 % na 3,291 V a 60 % na 3,322 V. V ploché
    části křivky to na procenta přesné není. **Stavu nabití věřit až po plném nabití**, které ho srovná na 100 %.
- **Do výměny to byly čtyři články WINA LiFePO4 Power 3,2 V / 15 Ah v hliníkovém pouzdře**
  (12,8 V / 15 Ah, ~190 Wh; autor, 6. 10. 2026), ~10 let staré a nafouklé. Do té doby to v repu
  nestálo nikde; jediná stopa byla poznámka u `batwarn=`.
  - Článek WINA podle prodejce: **22 × 90 × 120 mm, 447 g**, 3C trvale (45 A), špička 5C (75 A),
    2,5–3,65 V, ~2 000 cyklů. Prodává GWL / EV-Power (Praha), 10/2026 ~1 000 Kč za článek.
    Čtyři články = ~1,8 kg, což sedí s udávanými ~2 kg celé baterie.
  - **Prostor na baterii je 92 × 65 × 285 mm vnitřního volného místa (1,7 l)** (autor,
    6. 10. 2026; předtím omylem 85 × 65 × 135 a 85 × 65 × 285). Články WINA v něm leží **2 × 2**:
    strana 90 mm podél 92, dva vedle sebe (44 mm) podél 65, dva za sebou (240 mm) podél 285.
    **Víc než čtyři se jich nevejde** (tři vedle sebe 66 mm, tři za sebou 360 mm) a větší WINA
    36 Ah (185 × 135 × 25 mm) se nevejde vůbec.
- **Náhrada (6. 10. 2026): čtyři nové články téhož typu.** Vejdou se tam, kde jsou dnešní,
  a proudově vyhoví (3C = 45 A proti 2 × 20 A z SDC2160). Alternativy v prostoru 92 × 65 × 285:
  - **válcové 20Ah (CBAK 40130FS / 40135FS, Ø 40 × 130–135 mm), 4S1P** — dva vedle sebe podél
    92 mm, dva za sebou podél 285 mm; **20 Ah** (+33 %) ve čtyřech článcích. ⚠️ Prodejce uvádí
    jen **10 A trvale** na článek, tedy na celou baterii — pro motory (2 × 20 A) nejspíš málo;
    dokud není změřený proud z baterie, nedoporučeno.
  - **válcové 15Ah (32140/33140, Ø 32–33,6 × 140 mm), 4S1P** — 15 Ah jako dnes, ~1,2 kg místo ~1,8 kg.
  - **26650, 4S6P (24 článků)** — čtyři za sebou podél 285 mm (~262 mm), průřez 3 × 2
    (79,5 × 53 mm); **~20 Ah** s články 3,4 Ah, ~24 Ah se 4Ah, ~2,1 kg. Větší kapacita
    s dostatečným proudem, ale zakázkový balík (mnoho svarů).
  - prizmatické 20 Ah (27 × 70 × 145 mm) se nevejdou: dva za sebou mají 290 mm.
  Nové články před
  sestavením **vyrovnat nahoře** (každý na 3,65 V, nebo paralelně), jinak balík drží nejslabší
  článek.
- **Požadavky na BMS:** ≥ 30 A trvale, ≥ 60 A krátkodobě — když BMS při rozjezdu odpojí, padne
  i Orange Pi a záznam se usekne. Ochranu proti nabíjení pod 0 °C
  navrhl asistent, **autor ji za podstatnou nepovažuje** (8. 10. 2026) — není to požadavek.
- ⚠️ **Napětí z Roboteqa je na LiFePO4 podezřele nízké a příčina není známá.** Čte se napětí
  baterie (`GetValue(_V, 2)` ve skriptu, ne vnitřní napětí `_V, 1`). Hlášené hodnoty: Robotour
  19. 9. 12,5 V „po nabití", 12,1 V dopoledne, medián 2. kola 10,6 V, konec 10,0 V; 1. 9. 12,3–12,6 V,
  2. 9. 11,7–12,3 V. **Nad 12,6 V se v dokumentovaných záznamech neobjevilo nic**, kdežto 4S
  LiFePO4 má v klidu mezi ~20 a 90 % nabití 13,0–13,3 V a 12,5 V (3,12 V/článek) znamená ~10 %.
  Úbytek zátěží to není (elektronika ~1,6 A, jízda 5–10 A dají na odporu balíku desetiny voltu).
  Tři vysvětlení: (a) **odchylka měření / úbytek na vedení** k jednotce (pak je `batwarn=` 11,6 V
  „v údajích jednotky" správně), (b) **baterie nebyla nabitá** (krátké dobíjení na soutěži dá jen
  povrchové napětí), (c) **slabý nebo nevyrovnaný článek** — třeba 3 × 3,33 V + 2,5 V = 12,5 V.
  Rozhodne **multimetr: napětí balíku na svorkách proti stránce náhledu a napětí každého článku
  zvlášť** (v klidu mají být do ±0,03 V od sebe). Konec 2. kola Robotouru (10,6 V medián, tedy
  2,65 V/článek za jízdy) je při údaji bez odchylky úplně vybitá baterie.
  **Změřeno 7. 10. 2026 (autor): 3,29 V na článek**, balík ~13,16 V — články jsou vyrovnané
  a zdravé, (c) tedy odpadá. Zbývá porovnat napětí na svorkách s údajem na stránce náhledu
  ve stejnou chvíli: rozdíl ~0,7–0,8 V znamená (a).
- **V robotu je chytrá BMS JBD-DP04S007, varianta 60 A, verze desky 2.1** (autor, 10. 12. 2026),
  **ne objednaná SP04S020**. Katalogový list je v repu od 8. 11. 2026, ale **pro verzi V1.5**
  ([BMS/JBD-DP04S007_V1.5-LiFePO4-Specification_Sheet.pdf](BMS/JBD-DP04S007_V1.5-LiFePO4-Specification_Sheet.pdf),
  3D model `3D/BMS-JBD-DP04S007.step`) — co z něj platí pro 2.1, je potřeba ověřit na kusu (potisk
  u konektorů). Až do 10. 12. nikde nestálo, že je v robotu právě tahle deska; plány i registr
  dál psaly SP04S020 a připojení přes RS485. Podle listu (strana v závorce):
  - 3–4S LiFePO4, varianty 60 / 80 / 100 / 150 A trvale (s. 3, 4, 6). **Pro 60 A:** nadproud
    nabíjení i 1. stupeň vybíjení 70 ± 5 A po 7–13 s, 2. stupeň vybíjení 220 ± 50 A po 100–500 ms,
    zkrat 750 ± 150 A; obnova po 32 s (s. 5, 6, 8). Požadavek výš (≥ 30 A trvale, ≥ 60 A
    krátkodobě) splňuje.
  - Článek: přepětí 3,75 V (uvolnění 3,60 V), podpětí 2,20 V (uvolnění 2,60 V), zpoždění 1–3 s
    (s. 5).
  - **160 × 105 × 17 mm** (s. 4) — do prostoru baterie (92 mm) se nevejde, stejně jako SP04S020.
  - Pasivní vyvažování, odběr ≤ 10 mA; po 1 min ± 30 s bez proudu, komunikace a ochrany usne
    (≤ 800 µA), probudí ji komunikace, spínač nebo proud (s. 3, 4, 9).
  - **Komunikace: UART BEZ galvanického oddělení a Bluetooth standardně; RS485, izolovaný UART,
    CAN ani RS232 NE** (s. 3). 9600 Bd, 8N1 (s. 10). Protokol list nepopisuje.
  - **Výkonová část má zvlášť B− (minus článků) a C− (minus zátěže a nabíječky)** (s. 13) — spíná
    se v záporné větvi, Orange Pi i motory tedy visí na **C−**.
  - **Konektory (s. 13), všechny HY2.0 s aretací:**

    | Konektor | Funkce | Piny |
    |---|---|---|
    | J1, HY2.0-5P | měření článků | 1 BC0 (minus 1. článku), 2–5 BC1–BC4 (plus 1.–4. článku) |
    | J2, HY2.0-2P | čidlo NTC (10k/3950, s. 11) | 1, 2 čidlo |
    | **J3, HY2.0-4P** | **UART / Bluetooth** | **1 GND, 2 RXD, 3 TXD, 4 VDD** — list: 5 V, ⛔ **naměřeno 12,7 V** (22. 12. 2026, viz níž) |
    | J4, HY2.0-2P | spínač (rezerva) | 1 K+, 2 K− |

    HY2.0 je konektor s roztečí 2,0 mm (obecná znalost, ne z listu; rozměrově blízký JST PH 2.0,
    verze s aretací se s PH úplně nekryje). Kabel shánět jako „HY2.0 4P s aretací" a rozteč na
    kusu přeměřit. Číslování pinů list u J2 kreslí zprava doleva (pohled zepředu), takže pin 1 na
    J3 určit měřením, ne podle obrázku.
  - ⚠️ **Zem UART je B− a port je neizolovaný; podle výrobce „nepodporuje komunikaci
    s nabíječkou ani zátěží"** (s. 14; poznámka píše „J4-UART", ale v tabulce je UART na J3 —
    nesoulad v listu).

  **Důsledky pro připojení k Orange Pi:**
  - **Přes UART, ne přes RS485.** Rešerše níž (konektor RS485, kabel „RS485-USB", „UART nechat
    Bluetooth modulu") je pro SP04S020 a pro tuhle desku neplatí — **kromě „pin VCC je plus
    baterie", to platí i tady** (naměřeno 22. 12. 2026, viz níž; 10. 12. se to vyhodnotilo
    opačně podle listu). Driver
    `JbdBms` se nemění: protokol JBD (0x03, 0x04, 9600 Bd) je u desek JBD týž a na RS485 v kódu nic
    nezávisí; ověří se ve fázi 4 (`hw-bms-jbd-driver`).
  - **Převodník USB–UART musí být galvanicky oddělený.** Orange Pi je zátěž na C−, zem UART je B−;
    obyčejný převodník by je spojil a při zásahu ochrany (rozepnutý MOSFET mezi B− a C−) by proud
    hledal cestu zemí převodníku a USB — přesně to, co výrobce u zátěže nepodporuje. Ideálně
    s čipem FTDI (stabilní cesta v `/dev/serial/by-id/`).
  - **Oddělený převodník, který je k dispozici, má čip Prolific PL2303HXA** (autor, 22. 12. 2026;
    USB `067B:2303`, revize 0300), ne FTDI. ⚠️ **Na Windows ho dnešní ovladač nepustí:** Prolific
    3.9.6.0 z Windows Update ho ve Správci zařízení ukáže jako „PL2303HXA PHASED OUT SINCE 2012.
    PLEASE CONTACT YOUR SUPPLIER." a port **nedostane číslo COM**. Prolific HXA (a jeho klony)
    od Windows 8 nepodporuje a Microsoft Update Catalog nemá žádný ovladač, který by ho bral
    (nejstarší „Prolific USB-to-Serial Comm Port" je tam z června 2015; prohledáno 22. 12. 2026).
    Šel by jen ovladač 3.3.2.102 z roku 2008, oficiálně ke stažení není. **Linux takové omezení
    nemá:** na Orange Pi ho 22. 12. 2026 modul jádra `pl2303` vzal bez potíží („pl2303 converter
    now attached to ttyUSB0") a cesta je
    `/dev/serial/by-id/usb-Prolific_Technology_Inc._USB-Serial_Controller-if00-port0`. HXA nemá
    sériové číslo, takže je cesta bez něj; jiný Prolific v robotu není, kolize tedy nehrozí.
    ⚠️ Čísla `ttyUSB*` se s ním dělí s CP2102 od VN100 (22. 12. byl BMS převodník `ttyUSB0`,
    protože VN100 zapojená nebyla), proto i tady jen `by-id`. Dotazy posílá
    [deploy/bmsprobe.py](../deploy/bmsprobe.py) (jen čtení). **První pokus 22. 12. 2026: na 0x03,
    0x04 ani 0x05 nepřišel jediný bajt** — oddělená strana tohohle převodníku potřebuje vlastní
    napájení (autor) a pin 4 tehdy zapojený nebyl.
  - ⛔ **Pin 4 (VDD) na J3 NENÍ 5 V, jak píše list, ale 12,7 V** (autor, 22. 12. 2026, deska 2.1)
    — zhruba napětí baterie (4 články LiFePO4), takže se mění se stavem nabití; jestli je to přímo
    B+, se proti napětí článků neověřovalo. **Oddělenou stranu převodníku to při připojení na pin 4
    spolehlivě zničilo.** USB strana přežila: PL2303 na Pi dál enumeruje a `dmesg` nehlásí
    odpojení ani přetížení (22. 12. 2026). Jestli přepětí nepoškodilo vstup RXD v BMS, ověřené
    není — zkontrolovat aplikací v mobilu a při příštím pokusu o komunikaci. Rešerše ze 7. 10.
    („pin VCC na konektoru UART je plus baterie (~13 V)", níž) měla pravdu, list V1.5 ne.
    **Poučení: napětí pinu změřit dřív, než se na něj cokoli připojí, i když ho list uvádí** —
    rada zapojit pin 4 na napájení oddělené strany (22. 12.) vycházela z hodnoty v listu.
  - Zapojení na J3: **1 GND → GND oddělené strany převodníku, 3 TXD → RX převodníku, 2 RXD → TX
    převodníku, 4 VDD nikam.** Oddělená strana potřebuje napájení vztažené k B−. **Lepší je
    převodník s vlastním izolovaným zdrojem** (izolovaný DC-DC napájí oddělenou stranu z USB):
    nic z baterie, když robot stojí vypnutý, a žádná závislost na pinu 4. Kandidáti (rešerše
    22. 12. 2026, z údajů výrobců, nic z toho v ruce): **Waveshare „USB TO RS232/485/422/TTL"
    s FT232RNL** (izolace napájení i signálu, TTL 3,3/5 V přepínačem, oddělená strana bez
    vnějšího napájení; FTDI má sériové číslo, takže jednoznačnou cestu v `by-id`) — pozor na
    záměnu s neizolovaným „USB TO TTL (C)" a s variantou s CH343G. Alternativa: **Olimex USB-ISO**
    (izolátor USB, 1000 V, oddělených 5 V do ~350 mA) a za ním libovolný převodník FTDI s úrovní
    podle TXD. Bez izolovaného zdroje zbývá
    stabilizátor z pinu 4 se vstupem dimenzovaným s rezervou nad nabíjecí napětí (14,6 V); tam
    zůstává nevyjasněné, jestli pin 4 drží napětí i ve spánku BMS (jinak ji dotaz přes oddělení
    neprobudí, probudí ji až proud), a odběr jde z baterie i ve stání. Napájení z Pi nejde,
    zrušilo by oddělení. Úroveň linky list neuvádí a po pinu 4 se mu věřit nedá: **klidové napětí
    TXD (pin 3) proti pinu 1 změřit předem** a oddělenou stranu napájet stejným napětím (3,3
    nebo 5 V), jinak pošle do RXD BMS vyšší úroveň, než snese.
  - **Bluetooth a Pi zároveň:** J3 je popsaný „UART\Blue-tooth", takže pokud se Bluetooth modul
    zapojuje do J3, aplikace v mobilu a Pi najednou nepůjdou. V seznamu součástek je ale Telink
    TLSR8250 (s. 11), což je čip pro Bluetooth LE — Bluetooth tedy může být přímo na desce.
    Vyzkoušet: připojí se aplikace, když v J3 nic není?
  - ✅ **BMS odpovídá přes Bluetooth LE přímo z Orange Pi** (22. 12. 2026,
    [deploy/bmsprobe_ble.py](../deploy/bmsprobe_ble.py), jen čtecí dotazy). Pi 5 Ultra má vestavěný
    Bluetooth (BlueZ 5.85, ve výchozím stavu vypnutý: `bluetoothctl power on`). BMS se hlásí jménem
    **„ARBot"**, adresa `A5:C2:3A:5A:C0:B4`, služba `0xFF00`: dotaz se zapisuje do `0xFF02`
    (write-without-response), odpověď chodí notifikacemi z `0xFF01` po 20 B a skládá se do `0x77`.
    Rámce jsou **tytéž jako po UART** a náš `JbdProtocol` je bere beze změny (testy
    `RealFrame_DP04S007_*`, do 27. 12. 2026 `SkutecnyRamec_DP04S007_*`). Spojení trvá ~2,5 s; BMS přijme jen jedno, takže s připojeným
    mobilem nepůjde. Naměřeno: 0x05 vrací **„DP04S007L4S60A"**; 0x03 13,08 V, **−0,47 A** při
    běžícím Pi bez nabíjení (vybíjení je tedy záporné, kladné u nabíječky ověřit), 23,07 / 60,00 Ah
    (60 Ah byla tehdy špatně nastavená hodnota, od 31. 12. 2026 je v záznamu 20 Ah: `hw-bms-kapacita`),
    **38 %**, 0 cyklů, oba spínače sepnuté, 1 čidlo 23,8 °C, verze SW 0x35, datum výroby
    2026-09-22; články 3,270 / 3,270 / 3,269 / 3,269 V. ⚠️ Data 0x03 mají 34 B, tedy **9 B navíc**
    za teplotou (`00 00 00 17 70 09 03 01 DD`; podle vzoru novějších firmwarů JBD nejspíš vlhkost,
    alarm, plná a zbývající kapacita a ještě jedna hodnota, `0x01DD` / `0x01DC` se mezi dotazy
    mění) — význam ověřený není, parser je ignoruje. Bluetooth je zjevně na desce (TLSR8250), J3
    k němu potřeba není. Jestli přežil UART BMS, to BLE neříká.
  - ✅ **Bluetooth Wi-Fi náhled měřitelně nezhorší** (22. 12. 2026, mobil na AP,
    [deploy/wifibttest.py](../deploy/wifibttest.py)). Wi-Fi robota je AP „arbot" na **kanálu 6
    (2,4 GHz, 20 MHz)** a Bluetooth je **na témž čipu** (Synaptics, SDIO `06cb:aabf`, Bluetooth jako
    SDIO funkce 3 / `btsdio`): jedno rádio a jedna anténa, o čas se dělí firmware čipu (coexistence).
    Spojení s BMS (`btmon`): interval **48,75 ms**, latence 0, supervision timeout 420 ms, 1M PHY,
    pakety 27 B, BMS si jiné parametry nevyžádala — výpočtem ~0,6 % času rádia (prázdná událost
    ~0,31 ms). Měření střídalo režimy *vypnuto / spojení s BMS a čtení 0x03 + 0x04 1×/s / LE sken*
    po 30 s (A-B-C třikrát), mobil stahoval z Pi 2 MiB bloky, pak bez zátěže ping z Pi 20×/s:

    | režim | stahování p50 (Mbit/s) | p10 | ping p50 / p90 / p99 / max (ms) | ztráta |
    |---|---|---|---|---|
    | vypnuto | 69,8 (fáze 68,3–71,7) | 53,8 | 3,0 / 4,7 / 7,0–15,9 / 26 | 0 % |
    | spojení s BMS | 68,6 (68,5–68,6) | 55,5 | 3,0 / 5,3 / 15,9 / 31 | 0 % |
    | LE sken | 69,7 (69,5–69,9) | 61,3 | 3,1 / 5,0 / 22,0 / 55 | 0 % |

    Spojení ubere 1,2 Mbit/s (−1,7 %), tedy méně, než se liší dvě fáze s vypnutým BT mezi sebou
    (3,4 Mbit/s); medián odezvy beze změny. ❌ **Odhad „sken zabere celé rádio a Wi-Fi ztratí velkou
    část času" (týž den, z okna = interval) měření VYVRÁTILO** — propustnost při skenu je stejná,
    jen chvost odezvy je delší (p99 22 ms, max 55 ms); firmware zjevně dává Wi-Fi přednost. Opačným
    směrem taky nic: pod plnou zátěží Wi-Fi odpověděla BMS na **102 ze 102** dotazů (46 ze 46 bez
    zátěže), spojení nespadlo. Platí pro jeden mobil kousek od robotu a domácí rušení; v davu na
    soutěži (mnoho telefonů na 2,4 GHz) neměřeno. Driveru přes BLE i tak sluší připojovat se ke
    známé adrese a po ztrátě spojení skenovat s pauzou, ale kvůli Wi-Fi to nutné není.
- **Původní BMS byla jednoduchá** (autor, 7. 10. 2026; typ nezapsaný, vyměněná za DP04S007):
  vyvažovala, chránila články a uměla baterii odpojit, ale nic nehlásila — o odpojení se robot
  dozvěděl až tím, že zhasl.
- **Chytrá BMS s UART** (zvažováno 7. 10. 2026) místo dnešní: vedle ochran dává **stav nabití** (počítání
  náboje), **proud z baterie** (celková spotřeba včetně elektroniky — dnes neznámá), napětí
  jednotlivých článků, teplotu a důvod odpojení. K Orange Pi přes USB–UART převodník jako VN100.
  Kandidáti s veřejně popsaným protokolem: **JBD** (Jiabaida, UART + Bluetooth), **Daly** smart
  (UART/RS485/Bluetooth), **JK** (aktivní vyvažování, RS485/Bluetooth). Pozor, zda má BMS
  **dva porty** — často sdílí jeden mezi Bluetooth a UART, pak nejde mít zároveň aplikaci v mobilu
  a připojení k Pi. Místo: v prostoru zbývá u článků 2 × 2 kapsa ~92 × 65 × 45 mm na konci.
  ⚠️ **V robotu je nakonec DP04S007 (výš); zbytek odstavce o SP04S020 a RS485 je rešerše ze
  7.–9. 10. 2026, která pro ni neplatí.**
  **Doporučený typ (7. 10. 2026): JBD-SP04S020, varianta 60 A — objednána 8. 10. 2026** (driver hotový v kódu 8. 10. 2026, `UartBms=` + `batwarnsoc=`, na zařízení neběžel: [plan-bms-jbd.md](plan-bms-jbd.md)) — LiFePO4 4S, **UART a RS485
  zároveň** (jeden port pro Orange Pi, druhý pro Bluetooth modul, ten se kupuje zvlášť),
  vypnutí nabíjení při nízké teplotě, vyvažování 50–60 mA; ~1 000 Kč (Gobel Power, 10/2026).
  **Připojení k Pi přes RS485** (převodník USB–RS485), UART nechat Bluetooth modulu: napěťová
  úroveň UART u JBD není jednoznačně doložená (komunita i manuály uvádějí většinou 5 V TTL,
  jinde 3,3 V) a ⚠️ **pin VCC na konektoru UART je plus baterie (~13 V)** (✅ platí i pro
  DP04S007 2.1, ačkoli její list píše 5 V: naměřeno 12,7 V a zničilo to převodník, 22. 12. 2026) — nic na něj
  nepřipojovat, jinak hrozí zničení převodníku i Pi. Diferenciální RS485 úroveň neřeší a v robotu
  s motory je odolnější. Kdyby se přece šlo přes UART: změřit klidovou úroveň linky TX na
  konkrétním kuse a vzít převodník s přepínačem 3,3/5 V, zapojit jen TX, RX, GND.
  **Konektor RS485 na SP04S020** (rešerše 9. 10. 2026, neověřeno na kusu): oficiální pinout jsem
  nenašel; komunita hlásí piny **A/H a B/L** a podle jednoho hlášení jsou v konektoru osazené
  **jen tyto dva** (GND na konektoru není jisté). Protokol na RS485 je **týž proprietární jako na
  UART** (ne Modbus) — sedí s tím, jak je udělaný driver. Nejjistější cesta k propojení je
  **kabel „RS485-USB" od prodejce** (Gobel Power ho nabízí k desce, ~190 Kč), který má odpovídající
  konektor; jinak schéma zapojení k desce z webu JBD a před připojením měřit multimetrem.
  Orange Pi RS485 nativně nemá (na liště jsou jen UART 3,3 V) → **převodník USB–RS485**,
  nejlépe s čipem **FTDI** (unikátní sériové číslo, takže stabilní cesta v `/dev/serial/by-id/`
  jako u ostatních UART zařízení; CH340 číslo nemá). V systému je to obyčejný sériový port,
  směr přenosu řídí převodník sám.
  ⚠️ **Deska 60A varianty má 138 × 102 × 10 mm a do prostoru baterie se nevejde** (102 mm proti
  92 mm), takže se montuje vedle a do baterie vedou balanční a výkonové vodiče. Uvnitř by se vešla
  JBD-SP04S010 (123 × 63 × 12 mm, do 21mm mezery vedle článků podél 285 mm), ale její proud se
  nepodařilo ověřit — kupovat jen při ≥ 40 A trvale.
  **Nastavení BMS (rešerše 8. 10. 2026, ověřit na kusu):** jmenovitá kapacita (u JBD „design /
  nominal capacity" a „cycle capacity") se zadává **aplikací v mobilu** přes Bluetooth modul (JBD /
  Xiaoxiang), driver robota je jen čte — na stránce náhledu je řádek „kapacita zbývá / jmenovitě Ah",
  takže je hned vidět, jestli v BMS nezůstala tovární hodnota. Stav nabití počítá BMS z prošlého
  náboje a **na 100 % se srovná při nabití na plné napětí** — po výměně článků a po nastavení
  kapacity proto jednou plně nabít. Pod ~0,7 A prý proud neměří přesně (robot v klidu bere ~1,6 A).
  ⚠️ **Teplotní čidla (NTC) zapojit:** rozpojené čidlo BMS čte jako **nejnižší** teplotu, takže
  zasáhne ochrana „mráz" a nejspíš **zakáže nabíjení, případně i vybíjení** (robot by nejel);
  zkratované jako nejvyšší. Nepoužité čidlo jde v aplikaci vypnout, ale je hlášeno, že pak některé
  kusy nepouštějí vybíjení — vyzkoušet. Čidla jsou tedy potřeba hlavně proto, aby BMS nezablokovala
  baterii (ochrana proti nabíjení pod 0 °C sama požadavkem není). Software robota počet čidel bere z BMS (0 = řádek
  teploty na stránce chybí, „mráz při nabíjení" se ukáže jako ochrana v hlavičce).
  **Levnější alternativa:** dnešní BMS ponechat a do záporného vodiče přidat **bočník
  s převodníkem INA226 / INA228** na I2C Orange Pi — proud i napětí přesně, ale stav nabití
  počítá náš software (integrál proudu, reset při plném nabití) a napětí článků nevidí.
- **Články jsou po ~10 letech na výměnu** (autor, 7. 10. 2026): znatelný pokles kapacity a jsou
  **značně nafouklé**. Vyrovnané napětí v klidu (3,29 V/článek) o kapacitě nic neříká.
- ⚠️ **Napětí je u LiFePO4 špatné měřidlo stavu nabití:** mezi ~20 a 90 % je křivka skoro plochá
  (13,0–13,3 V v klidu), takže `BatteryMonitor` varuje až těsně před koncem. Spolehlivý údaj
  (stav nabití, proud) by dala BMS s rozhraním (Bluetooth/UART).
- **Spotřeba změřená z BMS**: FreeRun venku 29. 12. 2026 při 0,8 m/s, `20261229-153028.rec`,
  241 m: z baterie celkem p50 **1,8 A** (p90 2,0, max 2,7 A, ~24 W), ve stání 0,71 A (~9 W), pohon tedy
  **~1,1 A (~14 W)**. Z 20 Ah to vychází ~11 h jízdy (dřívější odhad 50–80 W a 2,5–4 h neplatil).
  ⚠️ BMS se čte jednou za sekundu a hodnota se za rozjezdem opožďuje o několik sekund, špičky tedy
  nevidí; motorová jednotka má krátce až 10 A (součet proudů motorů). Klidových 0,71 A stálo 5 min
  beze změny, malé proudy proto ber orientačně. Kopec a tráva změřené nejsou.
- **Na Robotouru 19. 9. 2026** (starý robot, stará baterie, bez BMS) braly motory za jízdy v průměru
  **2,0–2,5 A** (součet proudů motorů; průměrná rychlost jízd 0,7–0,9 m/s) proti 1,14 A 29. 12.; celé 3. kolo (25 min, 803 m) průměr 1,93 A,
  sekundové průměry až 8,9 A (otáčení na místě). Přepočteno na baterii ~3 A celkem, tedy ~6 h jízdy
  ze 17 Ah a ~1,2 Ah na kolo. ⚠️ Přepočet je odhad z poměru baterie : motory z jediné jízdy (0,94).
- ⚠️ **Nabíjecí konektor DC 5,5/2,5 mm se hřeje** (autor, 23. 12. 2026): při nabíjení přes něj
  teče přes 5 A. Běžné souosé konektory jsou na 5 A a mají přechodový odpor v desítkách mΩ,
  takže teplo roste s kvadrátem proudu. Náhrady s proudem z **katalogového listu výrobce**
  (rešerše 23. a 25. 12. 2026, nic z toho zatím nevyzkoušené):

  | Konektor | Proud z listu | Přechodový odpor | Cyklů spojení | Poznámka |
  |---|---|---|---|---|
  | **Anderson Powerpole PP15/45** (pouzdro 1327 červené + 1327G6 černé, kontakty stříbřené 1332 pro 20–16 AWG, nebo 1331 pro 16–12 AWG; obojí jde pájet) | kontakt „15A“ / „30A“ / „45A“ podle velikosti, UL 1977 do 55 A (1 pól, 10 AWG), 600 V | 0,875 mΩ (15A kontakt, 16 AWG), 0,600 mΩ (30A, 12 AWG) | **10 000** stříbřené, 1 500 cínované | bezpohlavní; pouzdro je **jednopólové**, dvoupól vznikne zasunutím dvou pouzder do rybiny (pojistný kolík 110G16) nebo jako továrně svařený pár ASMPP30-1X2-RK; na panel viz pod tabulkou; připojovat bez zátěže, UL „hot plug“ jen 5 A |
  | Amass XT60E1-M (panelový, šrouby) + XT60 zásuvka na kabel | 20 A (UL 1977, 16 AWG), krátkodobě 40 A, 500 V DC | 0,60 mΩ | **jen 100** | podle listu nespojovat pod proudem; na každodenní nabíjení málo cyklů |
  | GlobTek JACK-L-PANEL-8A(R), 5,5 × 2,5 mm do panelu | 8 A, 50 V DC | až 30 mΩ | 10 000 | jediná varianta, kde zůstane dnešní zástrčka nabíječky; zástrčka sama ale hodnocená není a odpor je až 50× vyšší |
  | **Weipu SP17, varianta 2B** (2 kontakty Ø 2 mm): do panelu SP1712/S2B (zdířky, matice zezadu, výřez Ø 17 se zploštěním 15,6 mm, panel do 3 mm), na kabel SP1710/P2B (kolíky) | 15 A, 500 V AC | 2,5 mΩ | 500 | dvoupólový sám od sebe, se závitovou převlečnou maticí, IP68, kontakty pozlacená mosaz, vodič do 2 mm² (14 AWG), kabel Ø 6–10 mm |
  | **Neutrik XLR**: do panelu NC3FD-L-1 (zdířky, D-pouzdro, výřez 24 mm), na kabel NC3MXX (kolíky) | 16 A, pod 50 V | do 5 mΩ panelová, do 3 mΩ kabelová | přes 1 000 | rychlé zacvaknutí se západkou, kovové pouzdro, IP40 (bez krytky do venku nevhodné), stříbřené kontakty, vodič do 2,5 mm²; XLR se běžně používá jako nabíjecí konektor elektrokol |
  | **KLS W21, 2 póly** (NingBo KLS, mechanicky řada Weipu SP21): do panelu L-KLS15-W21A2-02 (zdířky, výřez Ø 21 se zploštěním 20,2 mm, panel do 3 mm), na kabel L-KLS15-W21A1-02 (kolíky, kabel Ø 7–12 mm) | 30 A, 500 V AC | 1 mΩ | 500 | kontakty Ø 2,8 mm, pozlacená mosaz, vodič do 4,17 mm² (11 AWG), šroubení, IP68; větší než SP17 |

  **Powerpole do panelu** (týž katalogový list, řada *Powerpole Pak*): na robotu zaklapávací
  zásuvka **1470G1** (2–4 póly, výřez 31,75 × 25,4 mm) s pojistným kolíkem 110G9, na kabel
  nabíječky kryt **1460G1** (se západkou) nebo 1461G1 (bez ní) a příchytka kabelu 115G1 (s kolíky).
  Do krytů se zasunou běžná pouzdra 1327/1327G6 s kontakty. Jednodušší, méně úhledné cesty:
  křidélka 1399G9 na pouzdro (šroub skrz křidélko do panelu) nebo příchytka 1462G1, která ale
  podle listu chce čtvercový blok pouzder.

  Vyřazené: **Neutrik speakON NL2MPXX** má sice 24 A, do 2 mΩ a přes 5 000 spojení, ale výrobce
  v katalogovém listu výslovně uvádí, že se nesmí použít jako napájecí konektor. **TE Deutsch DT**
  (DT04-2P-L012 do panelu): katalogový list panelové řady proud neuvádí, 13 A pro kontakty
  velikosti 16 je jen od prodejců, počet spojení nedohledán.

  Na robotu mají být **zdířky** (baterie je pod napětím pořád, odkryté kolíky by šly zkratovat),
  na kabelu nabíječky kolíky. Weipu i XLR mají klíčování, takže polaritu nejde otočit — proti
  Powerpole výhoda. Ztráta na jednom kontaktu při 6 A: Powerpole ~0,03 W, Weipu SP17 ~0,09 W,
  XLR do 0,18 W, GlobTek do 1,1 W (`I²·R` s odporem z listu).

  **Kde koupit** (25. 12. 2026): Weipu SP17 2B v Praze ve skladu nikdo nemá; má ho jen TME
  (zásilkou, kabelová SP1710/P2B-9N skladem, panelová SP1712/S2B-9C ne; v TME jsou 2B jen
  ve variantě „-9“ se šroubovými svorkami). **KLS W21** prodává GM Electronic (kódy 899-741
  panelová a 899-701 kabelová) s osobním odběrem na prodejně Praha Karlín, Křižíkova 147/77.

  Doporučení: **Weipu SP17 2B**, pokud má být nabíjecí zásuvka venku vystavená počasí
  (IP68, šroubení, 15 A, 2,5 mΩ, ale jen 500 spojení), jinak **Neutrik XLR** (rychlejší
  zapojení, 1 000 spojení, Neutrik jako výrobce). **Powerpole se stříbřenými kontakty** má
  nejmenší odpor a 10 000 spojení, ale do panelu potřebuje sadu dílů a polaritu nehlídá:
  obě strany se musí sestavit stejně (červená = +, stejné pořadí barev). U všech variant se
  na nabíječce zástrčka odstřihne a osadí protikusem. Zdroje: Anderson Power, list „Powerpole &
  Power Pak 15/45“ (DS-PP1545); Amass, specifikace XT60E1-M; GlobTek, výkres JACK-L-PANEL-8A(R)
  Rev A1; Weipu, katalog řady SP (str. P05-01, P05-06, P05-07); Neutrik, listy NC3FD-L-1,
  NC3MXX a NL2MPXX (stažené 25. 12. 2026); KLS, výkres KLS15-W21A2-XX (z GME). Registr `hw-nabijeci-konektor`.

## Napájení elektroniky — měnič 5 V

- **Desku Orange Pi napájí z 12 V step-down měnič Pololu D42V110F5 (5 V, 11 A,
  [pololu.com #5671](https://www.pololu.com/product/5671)), od 22. 11. 2026** — autor ho vyměnil asi
  půl hodiny před během 14:18–17:18, ve kterém se deska se dvěma D435 přímo v desce neresetovala
  (viz „Dvě D435 přímo v desce“ výš). Před ním to byl **Pololu D24V90F5 (5 V, 9 A,
  [#2866](https://www.pololu.com/product/2866))**. Model zapsal autor 27. 11. 2026; do té doby
  v repu stálo jen „měnič 9 A z 12 V“ a „vyměněný zdroj“. Kamery jsou od výměny v robotu přímo
  v desce a měnič dává 4,98 V (autor 27. 11.; místo a odběr při měření neuvedené).
- **Resety dělal D24V90F5 — podle autora ne jako vadný kus, ale proto, že jeho vlastnosti
  neodpovídaly požadavkům** (27. 11. 2026). Sedí s tím měření: z baterie přes D24V90F5 deska
  s oběma kamerami padala, na originálním USB-C zdroji k Pi, který měnič obchází, držela (11. 10.)
  a ze 4 článků LiFePO4 s D42V110F5 taky (22. 11.). **Která vlastnost to byla, zapsané není** —
  rozdíly v tabulce jsou kandidáti, ne příčina.
- Parametry z webu výrobce (produktové stránky, specifikace a grafy, čteno 27. 11. 2026 a ověřeno
  druhým nezávislým čtením). Hodnoty z grafů jsou odečtené z obrázku. Trvalý proud (±0,2 A) platí
  **bez chladiče a bez proudění vzduchu** (u D42V110F5 výslovně při pokojové teplotě, u D24V90F5
  teplota uvedená není), tedy ne v krabici robotu:

| | D24V90F5 (do 22. 11.) | D42V110F5 (od 22. 11.) |
|---|---|---|
| výstup | pevných 5 V ±4 %, jde jen snížit (rezistor FB–VOUT) | pevných 5 V ±3 % |
| vstup | 5–38 V | 5–60 V |
| trvalý proud při 12 V / 14,6 V (graf) | ~8,0 / ~7,6 A; 9 A z názvu bez chladiče nedá při žádném napětí | ~15,5 / ~15 A; 11 A z názvu platí při 42 V |
| úbytek (dropout) | ~0,5 V naprázdno, ~1,0 V při 5 A, ~1,4 V při 9 A | ~0,03 V při 1 A, ~0,15 V při 6 A, ~0,29 V při 10 A |
| spínání | ~470 kHz (při malé zátěži klesá; počet fází výrobce neuvádí) | dvě fáze, ~800 kHz při velké zátěži (bez sekundární fáze ~400 kHz), ve výchozím PFM při malé klesá |
| účinnost při 12 V (graf) | ~93 % při 3–6 A, ~91 % při 9 A | ~94 % při 2–8 A, ~93 % při 12 A |
| ochrany | přepólování, nadproud a zkrat, tepelné vypnutí (~160 °C), soft start, podpětí (vypne pod 4,2 V) | přepólování, nadproud (proud „plynule omezí“, ale podle výrobce ne pro všechny kombinace napětí a zátěže; kde hrozí zátěž nad křivkou z grafu, radí zvážit pojistku nebo jistič), tepelné vypnutí, soft start |
| power good (PG) | log. 0 pod 90 % výstupu | log. 0 o víc než 8 % pod nebo 10 % nad, i během soft startu |
| rozměry, hmotnost | 40,6 × 20,3 × 7,6 mm, 4,8 g | 31,8 × 43,2 × 9 mm, 15 g |

- **Odezvu na skok zátěže ani výstupní kapacitu neuvádí ani jeden** — a právě krátký propad při
  skoku odběru (rozjezd dvou kamer) byl 11. 10. podezřelý mechanismus. Hodnotu proudového limitu
  ani jeho režim (hiccup / foldback) neuvádí ani jeden.
- Pololu vede D24V90F5 mezi staršími nebo hůř dostupnými výrobky, rodinu D42V110Fx mezi novějšími
  a doporučenými (kategorie step-down regulátorů, 27. 11. 2026) — pro náhradní kus tedy D42V110F5.
- **Zapsané není:** kam měnič do desky vstupuje (USB-C, nebo 5V piny), co dalšího visí na 5 V
  (USB hub, větrák, LED pásek), jestli je u vstupu desky kondenzátor (11. 10. navržený) a za jakého
  odběru se měřilo 4,98 V (s D24V90F5 na liště 4,90 V bez kamery, 4,85 V s jednou). Registr:
  `hw-d435-primo-do-desky-reset`.
