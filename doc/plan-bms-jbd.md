# Plán: driver chytré BMS JBD — stav baterie do záznamu a na stránku

**Stav:** fáze 1–3 **hotové v kódu 8. 10. 2026** (ověřeno testy a headless se simulovanou BMS), **na zařízení neběželo**; kroky: [plan-bms-jbd-kroky.md](plan-bms-jbd-kroky.md). BMS **JBD-SP04S020
(60 A)** byla objednaná 8. 10. 2026, ⚠️ **v robotu je ale JBD-DP04S007, 60 A, deska verze 2.1** (autor, 10. 12. 2026; list v repu je
pro V1.5): **RS485 nemá**, připojuje se přes **UART bez galvanického oddělení** na konektoru J3
(HY2.0-4P: GND, RXD, TXD, VDD — podle listu 5 V, ⛔ naměřeno 12,7 V, 22. 12. 2026) a zem UART je B−, takže převodník USB–UART musí být
**galvanicky oddělený**, viz [hardware.md](hardware.md), „Napájení — trakční baterie". Protokol JBD je týž, takže kód se nemění; zmínky o RS485 a SP04S020
níž jsou z návrhu 8. 10. Registr: `hw-bms-jbd-driver`.

✅ **Od 22. 12. 2026 se BMS čte přes Bluetooth LE přímo z Orange Pi** (`bms=ble`, na Pi výchozí),
UART zůstává jako záloha (`bms=uart`). Převodník tím odpadá; driver i protokol jsou tytéž, jen
pod nimi místo sériového portu leží Bluetooth (sekce „Bluetooth LE" níž). Ověřeno samostatným
programem na Pi proti skutečné BMS, **ve službě `arbot` ještě neběželo**.

## Proč

Robot o baterii ví jen napětí z motorové jednotky (`MotorStateBase.Voltage`) a to je u LiFePO4
špatné měřidlo: mezi ~20 a 90 % nabití je křivka skoro plochá, takže `BatteryMonitor` varuje až
těsně před koncem. Dnešní jednoduchá BMS umí baterii odpojit, ale nic nehlásí — robot se
o vybití dozví tím, že zhasne (Robotour 19. 9. 2026, 2. kolo). Nová BMS hlásí stav nabití
z počítání náboje, proud z baterie, napětí každého článku, teplotu a důvod zásahu ochrany.
Podrobnosti o baterii a výběru BMS: [hardware.md](hardware.md), „Napájení — trakční baterie".

## Rozsah (rozhodnutí autora)

- **Jen vidět a zaznamenat.** Data jdou na stránku náhledu, do panelu *Sensors*, do `Trace`
  a do záznamu. **Nic se podle nich neřídí** — mise nezačíná ani nekončí podle stavu nabití,
  robot kvůli BMS nezastaví. Varování o slabé baterii přejde z napětí na procenta.
- **Jen čtení.** Driver posílá výhradně dotazy na čtení (0x03, 0x04), nikdy zápis. Ochrany
  a parametry BMS se nastavují aplikací v mobilu přes Bluetooth modul.
- ~~**Připojení přes RS485**~~ (převodník USB–RS485, nejlépe FTDI kvůli stabilní cestě
  v `/dev/serial/by-id/`; UART BMS měl patřit Bluetooth modulu). ⚠️ **DP04S007 v robotu RS485
  nemá** (10. 12. 2026), takže **přes UART** na J3: **galvanicky oddělený** převodník USB–UART
  (FTDI), jen GND, RXD, TXD; zem UART je B− a Pi visí na C−, pin 4 (VDD 5 V) nikam
  ([hardware.md](hardware.md)). ⛔ **Pin 4 má 12,7 V, ne 5 V z listu** — připojený na oddělenou
  stranu převodníku PL2303HXA ji 22. 12. 2026 zničil. Oddělená strana potřebuje napájení vztažené
  k B−, nejlépe z vlastního izolovaného DC-DC převodníku (hardware.md).

## Bluetooth LE (od 22. 12. 2026)

BMS má vlastní Bluetooth modul (jméno „ARBot", adresa `A5:C2:3A:5A:C0:B4`) a přes něj mluví týmž
protokolem JBD: služba `0xFF00`, dotaz se zapisuje do charakteristiky `0xFF02`, odpověď chodí
notifikacemi z `0xFF01` po 20 bajtech. Stačí tedy, aby se Bluetooth tvářil jako sériový port —
**`JbdBms` a jeho testy se nemění** a UART jde kdykoli vrátit volbou `bms=uart`.

```
BMS ~~BLE~~ BlueZ (D-Bus) ── BlueZLink : IBleLink ── BleUart : IUart ── JbdBms (beze změny)
```

| Soubor | Co |
|---|---|
| `ARBot.HAL/Devices/Ble/IBleLink.cs` | Spojení s jednou charakteristikou pro zápis a jednou pro notifikace; bez závislosti na platformě |
| `ARBot.HAL/Devices/Ble/BleUart.cs` | `IUart` nad `IBleLink`: notifikace do fronty bajtů, připojení až prvním dotazem, opakování s pauzou 5 → 60 s |
| `ARBot.HALArmbian/Devices/Ble/BlueZLink.cs` | BlueZ přes D-Bus (`Tmds.DBus.Protocol` 0.92.0, tatáž verze, kterou tahne Avalonia) |

- **Parametry:** `bms=off|uart|ble` (výchozí na Pi `ble`, jinde `uart`) a `bmsble=` adresa
  (na Pi výchozí adresa BMS v robotu). `bms=uart` bere port z `UartBms=` jako dřív. BLE nezávisí
  na `no_uart`. Na Windows se BLE neimplementuje — `bms=ble` tam jen napíše do `Trace`, že BMS
  nebude.
- **Adaptér:** Bluetooth je na Pi ve výchozím stavu vypnutý. `BlueZLink` ho zapne a při ukončení
  zase vypne, ale jen když ho zapnul sám.
- **Připojení:** BlueZ zapomene zařízení ~30 s po skenu, takže když ho nezná, `BlueZLink` krátce
  skenuje (limit 10 s, změřeně se BMS najde za 0,2–1,9 s). Od vypnutého adaptéru po první měření
  **3,7–5,1 s** (zapnutí 0,2–0,3 s, sken 0,3–0,5, connect 0,6–1,8, služby 1,6, notifikace 0,9);
  hláška o připojení nese rozpis po fázích, takže je vidět, kde se čeká.
- **Výpadek:** ztráta spojení se ohlásí do `Trace` a další dotaz se hned připojí znovu
  (obnovení 2,1–3,2 s, chybí 2–3 měření). Nepovedený pokus čeká 5 s, pak 10, 20 … až 60 s.
  Bez spojení `JbdBms` na odpověď nečeká, po třech dotazech hlásí „BMS neodpovídá".
- ⚠️ **BMS přijme jen jedno spojení** — když ji drží robot, aplikace v mobilu se nepřipojí
  (a naopak). Na nastavení ochran v mobilu je potřeba robota zastavit, nebo dát `bms=off`.
- ⚠️ **Past, která stála 5 s na každém připojení:** úklid po skenu (`StopDiscovery`) se nejdřív
  volal synchronně z pokračování async metody. To běží na vlákně, které knihovně D-Bus doručuje
  odpovědi, takže si čekání zablokovalo vlastní odpověď až do timeoutu (`dbus-monitor`: odpověď
  přišla hned, `Connect` až o 5 s později). Uvnitř async kódu se proto čeká jen přes `await`.
- **Wi-Fi:** spojení s BMS přístupový bod na témž čipu změřeně nezpomalí (−1,7 % propustnosti,
  v rozptylu), viz [hardware.md](hardware.md).

## Uspořádání

Dvě vrstvy — protokol bez portu a tenký driver nad ním. Protokol jde tak otestovat celý na
pevných bajtech, bez hardwaru; po příchodu BMS se do testů doplní skutečně zachycené rámce.
(Zamítnuto: všechno v jednom driveru jako `SDC2160Ex` — parsování by šlo testovat jen spolu
s portem; cizí knihovna — pro .NET žádná zavedená není a protokol jsou dva dotazy.)

```
BMS ──UART── USB převodník ── Uart ── JbdBms (1 Hz: 0x03 základní údaje, 0x04 napětí článků)
                                          │ BmsState
                                          ▼
                     router → stream → záznam (.rec)
                                     → BatteryMonitor → stránka náhledu, Trace
```

| Soubor | Co |
|---|---|
| `ARBot.Common/Devices/BmsState.cs` | Zpráva `BmsState : SensorStateBase`, verze 1 |
| `ARBot.Common/Devices/BmsProtection.cs` | `[Flags] enum BmsProtection` + český popis příznaků (pro stránku i `Trace`) |
| `ARBot.HAL/IBms.cs` | `IBms : ISensor` — `GetLastMeasurement()`, `MeasurementArived` (vzor `IGPS`) |
| `ARBot.HAL/Devices/Bms/JbdProtocol.cs` | Sestavení dotazů, hledání rámce, kontrolní součet, rozbor odpovědí → `JbdBasicInfo`, chyby jako kód `JbdError` (anglicky, sdílená kopie níž) |
| `ARBot.HAL/Devices/Bms/JbdBms.cs` | `JbdBms : UartSensorBase<BmsState>, IBms`; převod `JbdBasicInfo` → `BmsState` a český text chyb pro `Trace` (`PopisChyby`) |
| `ARBot.HAL/Devices/Bms/VirtualBms.cs` | Simulace: stav nabití a proud nastavitelné v panelu *Virtuální senzory* |
| `ARBot.HAL.Tests/JbdTestData.cs` | Sestavení rámce a dat 0x03 pro testy, skutečně zachycené rámce DP04S007 (sdílená kopie níž) |

**Sdílená kopie protokolu (od 27. 12. 2026).** `JbdProtocol.cs`, `JbdTestData.cs` a
`JbdProtocolTests.cs` používá beze změny i CellLedger, autorova aplikace pro správu BMS (zatím
soukromý repozitář). Kopie se od těchto souborů liší jen řádkem `namespace` (u testů i jedním
`using`). Proto jsou anglicky (výjimka z jazykového pravidla, [CLAUDE.md](../CLAUDE.md)), nemají
závislost na `ARBot.Common` a chyby vracejí jako kód, ne text: zprávu `BmsState`, příznaky
`BmsProtection` i české hlášky do `Trace` dělá až `JbdBms`. Opravy rámce, součtu a rozboru i nově
zachycené rámce se přenášejí do kopie; hlavička kopie uvádí commit ARBot3, ze kterého vznikla.

### Zpráva `BmsState`

Napětí baterie [V], proud [A] (**kladný = nabíjení**, konvence JBD), zbývající a jmenovitá
kapacita [Ah], stav nabití [%], počet cyklů, `double[]` napětí článků [V], `double[]` teploty
[°C], maska vyvažovaných článků, `BmsProtection` (příznaky ochran), stav nabíjecího a vybíjecího
spínače a `HasMeasurement` — po chybě komunikace driver vydá zprávu **bez měření**, jako
`SDC2160Ex`. Registrovat v `MessageCatalog.RecordDefaults()` (jinak spadne `RecordCatalogTests`).
Zpráva je pasivní DTO; převod z bajtů dělá `JbdProtocol`, na zprávu `JbdBms`.

### Protokol JBD (z veřejné dokumentace, 0x03/0x04/0x05 ověřené na DP04S007 22. 12. 2026)

Výrobce JBD (Jiabaida) nemá oficiální stránku s protokolem. Jeho PDF „general protocol V4" se šíří jen
jako kopie v komunitních repozitářích. Zdroje dohledané 26. 12. 2026 (vyhledávačem, dokumenty
jsme neotvírali, odkazy mohou zastarat):

- [FurTrader/Overkill-Solar-BMS-Arduino-Library](https://github.com/FurTrader/Overkill-Solar-BMS-Arduino-Library):
  knihovna napsaná podle anglického PDF protokolu JBD (PDF leží v repozitáři FurTrader/OverkillSolarBMS);
  na to PDF se komunita odkazuje nejčastěji. Overkill Solar prodává desky JBD pod svou značkou.
- [syssi/esphome-jbd-bms](https://github.com/syssi/esphome-jbd-bms): UART i BLE, odkazuje na
  `Jiabaida.communication.protocol.pdf`. Možná rozebírá i delší odpověď 0x03 novějších firmwarů
  (neověřeno). **Tam hledat význam 9 B navíc** za teplotou ([hardware.md](hardware.md)), které
  `JbdProtocol` zahazuje.
- [jblance/powermon, protocol docs](https://jblance.github.io/powermon/protocol_docs/jkv4/):
  přepis protokolu V4 s rozebraným příkladem odpovědi 0x03.
- [Hackaday, projekt 162806](https://hackaday.io/project/162806): komunitní rozbor protokolu, mj. registr
  0xAA s čítači chyb (dotaz `DD A5 AA 00 FF 56 77`).
- [Overkill Solar, Pathfinder BMS Serial API](https://overkillsolarllc.github.io/documentation/Pathfinder_BMS_Serial_API.pdf)
  (2025): oficiální dokument Overkill Solar, ale podle výsledků vyhledávání neúplný. Že je Pathfinder deska
  JBD, ověřené není.

Zdroje se liší v rozložení odpovědi 0x03 podle modelu a firmwaru. **Platí naše zachycené rámce**
(testy `SkutecnyRamec_DP04S007_*`, naměřené hodnoty v [hardware.md](hardware.md)), dokument jen
pomáhá s výkladem. Zdroje popisují i zápis (`5A`), `JbdBms` ale jen čte.

- 9600 Bd, 8N1. Dotaz `DD A5 <reg> 00 <součet 2 B> 77`, tedy `DD A5 03 00 FF FD 77`
  a `DD A5 04 00 FF FC 77`.
- Odpověď `DD <reg> <stav> <délka> <data…> <součet 2 B> 77`; stav 0x00 = v pořádku.
  Součet = `0x10000 − Σ(stav, délka, data)` (u dotazu přes `reg` a `délka`).
- **0x03 základní údaje** (big-endian): napětí ×10 mV, proud ×10 mA se znaménkem, zbývající
  a jmenovitá kapacita ×10 mAh, cykly, datum výroby, vyvažování (2 × 16 bitů), ochrany (16 bitů),
  verze SW, stav nabití [%], stav spínačů (bit 0 nabíjení, bit 1 vybíjení), počet článků, počet
  čidel a teploty ×0,1 K (°C = (v − 2731) / 10).
- **0x04 napětí článků:** 2 B na článek v mV.

### Zapojení do runtime

- Parametr **`UartBms`** (`K_HW`, výchozí `Profile.PortBms`). **Prázdný = BMS se nezakládá** —
  výchozí je prázdný na obou platformách, dokud se ve fázi 4 nezjistí cesta `by-id`; do té doby
  se zapíná v `config/pi-provoz.cfg`. Rychlost je konstanta 9600 jako u ostatních zařízení.
- `ARBotHW.SetRealHW`: blok hlídaný `!noUart && !empty` (vzor GPS/motor); `MotionSensorsStop`
  BMS i jeho `Uart` uklidí. `SetVirtualHW`: `VirtualBms`.
- `ARBotRuntime.BuildSensorSources`: `SensorMessageSource<BmsState>`.
- `WebStatus.KlicMereni`: případ `IBms → nameof(BmsState)` (stáří měření v seznamu senzorů).
- Panel *Sensors* ukáže BMS sám (je to `ISensor`).

### Varování a stránka náhledu

- `BatteryMonitor` bere vedle `MotorStateBase` i `BmsState`. **Dokud jsou data z BMS čerstvá**
  (stejné okno 5 s), varuje podle **stavu nabití**: nový parametr **`batwarnsoc=`** [%], výchozí
  **20**, s hysterezí. Když BMS chybí nebo data zestárnou, vrátí se k napětí a `batwarn=` —
  starší záznamy a jízda bez BMS fungují beze změny.
- Do `Trace` jen **přechody**: pod práh / nad práh, nastavení a zrušení příznaku ochrany,
  výpadek a obnovení komunikace s BMS.
- Stránka: v tabulce řádky napětí, **stav nabití [%]**, **proud [A]**, rozsah článků s rozdílem
  (3,28–3,31 V, Δ 30 mV), teplota a „zbývá / jmenovitě Ah, cykly" (samostatné řádky jako ostatní
  údaje stránky). V hlavičce červeně „**baterie 18 % (práh 20 %) — NABÍT**" a
  „**BMS: ochrana — <důvod>**". Bez BMS se stránka nemění.
- ⚠️ **„BMS odpojila vybíjení" se na stránce NEUKAZUJE** (upřesněno při plánu kroků 8. 10. 2026):
  když BMS rozepne vybíjecí spínač, ztratí napájení i Orange Pi, takže by ten řádek nikdy nikdo
  neviděl. Stav spínačů jde jen do záznamu; viditelné jsou ochrany na straně nabíjení (mráz,
  přehřátí, nadproud při nabíjení), kdy robot dál běží.

## Chyby a odolnost

- Napětí článků (0x04) je navíc: když jeho odpověď nejde rozebrat, zpráva vyjde se stavem nabití,
  proudem a ochranami z 0x03, jen bez článků (finální review 8. 10. 2026 — jiný firmware může
  vracet jinou délku a varování podle procent by jinak vypadlo).
- Port BMS má vypnuté hlášení timeoutu čtení (`Uart.ReportReadTimeouts = false`): „zatím nic
  nepřišlo" je u dotazování běžné a ticho hlásí driver sám.
- Špatný součet, stav ≠ 0, krátký rámec, žádná odpověď do 500 ms → zpráva bez měření a hláška
  přes `PoruchaHlasic` (klíč podle druhu poruchy). Mlčení > 5 s → `IsError` (umí `SensorBase`).
- Hledání rámce: zahodit bajty do `0xDD`, omezit délku; **vlastní dotaz vrácený jako ozvěna**
  (některé převodníky RS485) přeskočit.
- Kontrola hodnot: 1–32 článků, nejvýš 8 čidel, stav nabití 0–100 %; mimo rozsah = vadný rámec,
  ne měření.
- Odpojení převodníku: port znovu otevře `Uart.ReOpen`, driver pokračuje.
- Bluetooth: spojení obnovuje `BleUart` (sekce „Bluetooth LE"); dotaz bez spojení se nezapíše
  a `JbdBms` hned vrátí zprávu bez měření, aby kvůli BLE nečekal 500 ms na odpověď.
- Nové soubory driveru přidat do výčtu v `DiagnostikaPoruchTests` (diagnostika jen do `Trace`).

## Testy

| Oblast | Co |
|---|---|
| `JbdProtocol` | Dotazy přesně na bajt; rozbor ukázkových odpovědí (záporný proud, teploty, příznaky); chybové případy výše včetně smetí před `0xDD` a ozvěny |
| `JbdBms` | Náhradní `IUart` s frontou bajtů (vzor `ScriptedUart` v `MotorDriverErrorFrameTests`): cyklus → `BmsState`; mlčení → zpráva bez měření; `Stop()` do 3 s; **zapisuje jen 0x03 a 0x04** |
| `BmsState` | Zápis a čtení (`StateSerializationTest`), registrace v katalogu záznamu |
| `BatteryMonitor` | Přednost procent při čerstvých datech BMS, návrat k napětí, hystereze, hlášky jen při přechodu |
| `WebStatus` | JSON a řádky hlavičky s BMS i bez ní |
| `BleUart` | Náhradní `IBleLink`: skládání notifikací, připojení až zápisem, pauza a její zdvojování (vlastní hodiny), obnova po ztrátě, zrušení připojování, `Dispose`; `JbdBms` nad ním se skutečnými rámci DP04S007 po 20 B |

**Ověří až zařízení:** komunikaci přes UART (původně psáno RS485 — DP04S007 ho nemá), skutečné
rozložení bajtů u DP04S007 (firmware se liší), znaménko proudu, počet čidel, ozvěnu převodníku
a cestu `by-id`.

## Fáze

1. **Protokol a zpráva** — `JbdProtocol`, `BmsState`, `BmsProtection`, katalog; jen kód a testy.
2. **Driver a zapojení** — `JbdBms`, `IBms`, `UartBms` + `Profile.PortBms`, `ARBotHW` (real
   i virtual, úklid), zdroj zpráv, `KlicMereni`, `VirtualBms` + panel *Virtuální senzory*.
   Ověřit, jestli telemetrický pohled ukáže `BmsState` sám.
3. **Varování a stránka** — `BatteryMonitor` + `batwarnsoc=`, stránka náhledu, `Trace`;
   [configuration.md](configuration.md) (počet klíčů).
4. **Ověření na zařízení** (po příchodu BMS) — zachytit skutečné rámce a přidat je jako testovací
   data, porovnat stav nabití a proud s aplikací v mobilu, doplnit cestu `by-id`
   do `Profile.PortBms` a `config/pi-provoz.cfg`.
5. **(volitelně) `ARBot.Analyze battery`** — spotřeba ze záznamu: průměrný a špičkový proud,
   Wh/km. Číslo, které při výběru baterie chybělo.

Fáze 1–3 nepotřebují hardware a v simulaci jdou proklikat celé.
