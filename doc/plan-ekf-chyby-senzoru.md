# Chyby senzorů jako stavy EKF — plán

Téma registru [`lok-bias-senzoru-jako-stav-ekf`](ukoly.md#lok-bias-senzoru-jako-stav-ekf),
souvisí `lok-ekf-pitch-roll-stav`. Kód: `ARBot.Common/Fusion` (`StateLayout`, `EKFModel`,
`FusionConfig`), `ARBot.Common/Runtime/DefaultMeasurementMapper.cs`; měřidlo
`ARBot.Analyze chybyab` a `kompasab`, alarm `ARBot.Common/Diagnostics/CompassBiasAlarm.cs`.

## Proč

Filtr bere každé měření jako nezávislé s bílým šumem. Naměřené chyby senzorů ale bílé nejsou: jsou
to posuny, které se mění pomalu nebo vůbec. Filtr je proto buď přehnaně sebejistý, nebo se jim brání
hrubými zásahy. Dnes jsou to tři:

- podlaha σ kompasu 5° (`imuheadingstd=`),
- škrcení kompasu na 1 Hz (`imuheadinghz=`),
- nafouknutá σ GPS polohy (`gpsposstd=30`).

Chyba jako stav filtru odděluje dvě věci, které dnes popisuje jedno číslo: krátkodobý šum (σ měření)
a pomalou odchylku (stav s vlastním procesním šumem).

## Co je naměřené

| senzor | chyba | velikost | časová škála | dnešní obcházka | zdroj |
|---|---|---|---|---|---|
| gyro VN100 (kompenzované) | bias | v klidu 0,1–62,6 °/h (12. 9.), 1. 10. ~176 °/h | minuty, viz fáze 1 | žádná, kurz drží kompas | [ekf-fusion.md](ekf-fusion.md), „Za jízdy přeměřeno“ |
| kompas (yaw VN100) | bias | −1,6 až −6,6°, mezi jízdami jiný; epizody náklonu VPE desítky ° | minuty, místní složka ~7 s | podlaha 5°, 1 Hz | [ekf-fusion.md](ekf-fusion.md), A/B 1. 10.; [imu-and-frames.md](imu-and-frames.md), 14. 10. |
| GPS poloha | korelovaná chyba | stání p50 4,4 m, rychlá složka za jízdy ≤ 0,3–0,7 m RMS | `T_d` ≥ ~30–46 s (stání) | `gpsposstd=30` | [ekf-fusion.md](ekf-fusion.md), 13. 10. |
| GPS kurz nad zemí | korelovaná chyba | σ 4,1–8,4° | τ 5–10 s | σ z modelu `atan2` | [ekf-fusion.md](ekf-fusion.md), 12. 9. |
| odometrie, rychlost | měřítko, prokluz | po opravě razítek 1,000–1,002 | — | — | [ekf-fusion.md](ekf-fusion.md), 1. a 11. 10. |
| odometrie, otáčení | ~~měřítko (smyk)~~ | ~~kola o 3–7 % víc otočení než tělo~~ kinematicky ~1,00; 3–7 % jsou razítka (~+3 % v integrálu drženém dopředu) a do 26. 9. obvod kola, viz fáze 4 | zatáčky | `odoratestd=0.3` | [ekf-fusion.md](ekf-fusion.md), 10. 10.; fáze 4 25. 11. |

## Rozhodnutí autora (24. 11. 2026)

1. **Po fázích.** Každá fáze se změří zvlášť, aby bylo vidět, co pomohlo a co uškodilo.
2. **Každý stav za vlastním parametrem, výchozí vypnuto.** Zapnout až po offline A/B nad záznamy
   z robotu (`ARBot.Analyze chybyab`, obdoba `compassab`).
3. **Náklony (pitch/roll) jako poslední fáze** tohoto plánu.

## Vyhodnocení pro provoz: má smysl to zapnout na robotu? (25. 11. 2026)

Na dotaz autora. Podklady: `kurzmedian` nad 19 jízdami proti čtyřem referencím (V2 = bias gyra
a klid, V3 = oba biasy, souhrn `doc/skripty/kurzmedian/souhrn.py`, [ekf-fusion.md](ekf-fusion.md))
a čtyři nezávislé rozbory (důkazy z dokumentace, selhání biasu kompasu, dopad na polohu a koridor
přes `fusionreplay --set=`, bias gyra z oken a teploty). Pomocné nástroje rozborů (emulace pojistek,
okna gyra) leží mimo repozitář; čísla níž jsou výsledky. Pojistka je v kódu od 29. 11. 2026
(`ekfcompassalarmdrop=`, viz níž).

| fáze | doporučení | proč |
|---|---|---|
| 1 bias gyra (`ekfgyrobias`) | **nezapínat** | neutrální (19 jízd: V2 − V0 p90 medián 0,00°, V3 − V1 +0,01°); model je pro kompenzované gyro chybný |
| 1 klid (`ekfstill`) samotný | lze, ale není proč | za jízdy ±0,01°, ve stání podle modelu ubere desetiny stupně |
| 2 bias kompasu (`ekfcompassbias`) | **ano, zkušební jízdou a s pojistkou** | pomáhá všude, kde je kompas vedle, na zdravých jízdách neutrální |
| 3 chyba GPS | není co zapnout | odloženo; běží hlídač rozchodu GPS s pózou |
| 4 měřítko kol | není co zapnout | stav nezavádět; po přestavbě dílů z PLA zkalibrovat poloměr kola |
| 5 náklony, kurz z pole | nezapínat | test sada „neutrální“ (plan-ekf-faze5-naklony.md § 12.9) |

**Bias gyra.** Kompenzované gyro VN100 nemá pomalý bias, který by sledovala náhodná procházka:
bias dělá VPE, která nestíhá teplotní drift syrového gyra, takže koreluje se **změnou** teploty
(r(b, dT/dt) −0,60 přes 45 oken; r(b, T) +0,04), za jízdy |b| p50 ~83, p90 ~366, max 545 °/h,
při chladnutí 1. 10. `144638` během minut +545 → −477 °/h. Náhodná procházka 2·10⁻⁵ pokryje asi
pětinu toho, EKF je pak o 5–7σ vedle; učení z klidu na startu škodí (25. 9. `142428`: naučí
−409 °/h, za jízdy ~0). A hlavně by to ani nepomohlo: kompas po 1 Hz drží kurz s časovou konstantou
~8–14 s, takže bias gyra přidá ke kurzu typicky ~0,2°, nejvýš ~1,3°, kdežto kompas se plete o 3–5°.
Syrové gyro z leží v klidu na přímce −2307 − 90,4·(T − 40) °/h (zbytek 69 °/h, 5 jízd 25. 9. –
1. 10.); fáze 1b (syrové gyro + teplotní model) by dávala smysl jen tam, kde chybí absolutní kurz.

**Bias kompasu.**
- V1 − V0 p90 kurzu: 12 : 2 proti posunu GPS (p 0,009), 11 : 3 po opravě o kývání těla (p 0,007),
  13 : 2 tam, kde medián nemá GPS kurz (p 0,004); proti referenci nezávislé na fúzi (bez GPS kurzu
  proti Doppleru) na špatném kompasu 7 : 1, medián −2,87° (p 0,020). Zdravé jízdy −0,01 až −0,16°
  podle reference, plynulost beze změny.
- **Řízení:** s `localframe=odom` se grid, plánovač ani regulátor biasu kompasu nedotknou (únik do
  odometrie ≤ 0,014° za 10 s v obou variantách). Mění se světová póza (mrkev, globální navigace)
  a přiřazení hrany koridoru: bez koridoru je chyba pózy proti GPS na špatném kompasu 2–8× menší
  (14. 9. p90 5,1 → 2,1 m, 1. 10. 32,8 → 6,7 m, 23. 9. `144934` 56,8 → 7,3 m), na zdravých stejná;
  s dnešní konfigurací koridoru se počet přijatých měření mění o −1,8 až +1,9 %, χ² vítězné hrany
  klesá; boční posun mrkve v 8 m na špatném kompasu 2,4–5,1 → 1,1–1,9 m, na zdravých ±0,05 m.
- **Selhání:** jen 17. 9. `160558` (kompas nefunkční, železo kabelů): `b_c` objede 270° se σ ~1°,
  koridor umlkne a mrkev se točí rychleji — ale nepoužitelná je tam i V0 a `CompassBiasAlarm` to
  ohlásí. ⚠️ **23. 9. `144934` a `145648` selhání V1 NENÍ** (opravuje to dřívější zápis): kde se V1
  od V0 liší o víc než 15°, je V1 blíž GPS kurzu ve 1 201 z 1 201 a 968 z 976 vzorků, proti kurzu
  z pole p90 30,7 / 41,7° u V1 proti 87,2 / 113,5° u V0; V1 jen zaostává za rychlým ujížděním VPE
  (~1 °/s) o 17–33°.
- **Alarm** (`|b_c|` > 15° po 10 s) se spustil na 7 z 20 jízd, vždy při skutečné poruše kompasu,
  na žádné zdravé (max `|b_c|` na zdravých 3,9–12,3°, rezerva ~5°); na 23. 9. přijde 8–100 s předtím,
  než V1 ujede o 15°. σ `b_c` selhání neukáže (filtr je přesvědčený i tam, kde je vedle).
- **Pojistka, kterou doporučují rozbory:** když je `CompassBiasAlarm` aktivní, `IMU/heading` do
  fúze nejde (obnova až koncem alarmu). V emulaci nad záznamy: 23. 9. p90 30,7 → 8,6° a 41,7 → 20,7°,
  16. 9. 10,1 → 8,4°, jinde změna ≤ 0,12°. Strop `|b_c|` škodí (23. 9. 77 / 67° proti 31°), izolace
  podle inovace vyřadí dobrý kompas při ručním otočení. Levnější alternativa bez stavu, podlaha σ
  kompasu 10° (V0 k10), dá na špatném kompasu ~60 % zisku V1 a na zdravých nic nemění.
  **V kódu od 29. 11. 2026:** `CompassBiasGuard` (`ARBot.Common/Diagnostics`) v mapperu před každým
  kurzem z kompasu (VN yaw i kurz z pole) zkontroluje alarm nad stavem fúze v čase měření (nejvýš
  1× za sekundu) a při alarmu kurz nevydá. Parametr `ekfcompassalarmdrop=`, **výchozí true** (bez
  `ekfcompassbias=true` nedělá nic); `false` = alarm jen hlásí. Hlídač se tím přestěhoval z
  `ControlLoop` do mapperu, takže pojistku zopakuje i přehrání záznamu (záznam bez klíče ji bere
  jako vypnutou). Přehrání `kompasab`, varianta V1p = V1 + pojistka, kurz proti směru posunu GPS
  polohy, p90 |e| [°] (jiná reference než emulace, ta měřila proti kurzu z pole):

  | jízda | V0 | V1 | **V1p** | alarmy V1 / V1p |
  |---|---|---|---|---|
  | 23. 9. `144934` | 39,36 | 13,83 | **5,27** | 1 / 1 |
  | 23. 9. `145648` | 72,91 | 29,79 | **16,85** | 1 / 1 |
  | 16. 9. `164926` | 17,42 | 8,08 | **5,85** | 2 / 1 |
  | 29. 9. `151634` | 7,67 | 4,22 | 4,16 | 1 / 1 |
  | 1. 10. `144638` | 3,13 | 2,53 | 2,44 | 3 / 2 |
  | 17. 9. `160558` (kompas nefunkční) | 169,6 | 169,0 | 149,5 | 1 / 1 |
  | zdravé: 18. 9. `154028`, 23. 9. `143515`, 25. 9. `144658`, 1. 10. `152906`, Kolo 4 | | | totožné s V1 | 0 / 0 |

  - Kde alarm nepřijde, je V1p s V1 **totožná** (rozdíl 0,00°): pojistka bez alarmu nic nedělá.
  - |p50| se nezhorší nikde o víc než 0,07° (16. 9. 0,26 → 0,33°), na 23. 9. `144934` 3,61 → 3,22°.
  - 17. 9. pojistka nezachrání: kompas je nefunkční od začátku a nepoužitelná je i V0 (přehrání
    tam ani nesedí na záznam, M10 p90 25,6°).
  - ⚠️ Na zařízení neběželo; data ze září a 1. 10. (před přestavbou dílů z PLA).
- **Stránka náhledu (od 29. 11. 2026):** bias kompasu a jeho σ v tabulce i bez alarmu, při alarmu
  řádek „BIAS KOMPASU … — kompas vyřazen z fúze“ v hlavičce (oranžově, bez pojistky červeně);
  čte se z téhož `CompassBiasGuard`, který ve fúzi rozhoduje (doc/headless.md).
- **Zbývá před zapnutím:** jízda vzad (`lok-gps-kurz-jizda-vzad`:
  GPS kurz otočený o 180° by šel do `b_c` na τ 600 s); výkon na Pi (rozměr 6); chyba koridoru do
  `b_c` (O4/M8: bez GPS kurzu zhoršil Robotour o 0,6–1,9°); dlouhé stání (≥ 60 s jen 4 okna);
  restart (`b_c` od nuly, znovu naučený za 10–20 s jízdy, alarm 12–14 s po restartu). Všechna data
  jsou ze září a 1. 10., tedy před přestavbou dílů z PLA a novou kalibrací: nejdřív jízda s V0
  a nahráváním, nad ní offline `kurzmedian` / `kompasab` / `fusionreplay --set=ekfcompassbias=true`,
  teprve pak V1 naostro přes příkazovou řádku s předem daným kritériem vypnutí (alarm na zdravé
  jízdě, pokles přijatých měření koridoru o víc než ~5 % proti přehrání V0, rotace svět − odom
  p90 nad ~5° za 10 s).

## Fáze

### 0. Infrastruktura — ✅ hotovo 24. 11. 2026

- **`StateLayout`.** Jádro `[X, Y, θ, v, ω]` zůstává na indexech 0–4, chybové stavy jdou za něj
  podle `FusionConfig`. Bez chybových stavů má stav 5 složek a filtr počítá přesně jako dřív.
  Přehrání jízdy se záznamem sedí na kurzu do 0,000° (p90), maximálně 0,17°.
- **Měření posunuté o chybový stav.** `ScalarStateMeasurement` má `biasIndex`: gyro měří `ω + b_g`.
- **Do záznamu.** `RobotState.SensorErrors` a **`RobotStateMsg` verze 3** (jméno, hodnota, σ;
  verze 2 se čte dál).
- **Telemetrie.** Sloupce `bias gyra [°/h]` a `σ bias gyra [°/h]`.
- **Měřidlo.** `ARBot.Analyze chybyab <záznam> [--dr=<s>] [--minspeed=0.8]` přehraje fúzi
  ve variantách nad týmiž daty. Měří:
  1. kurz proti směru posunu GPS polohy, jako `compassab`;
  2. **kurz bez absolutních referencí**: od `t0` (výchozí je polovina jízdy) vyřadí `IMU/heading`,
     celé GPS, koridor a `Odo/rate`. Sklon chyby v °/min × 60 je chyba biasu, se kterou fúze
     integrovala gyro;
  3. odhad biasu v čase proti gyru v oknech klidu.

### 1. Bias gyra a detekce klidu — v kódu, vypnuto, A/B nepřesvědčilo

**Model.** `IMU/gyro` měří `ω + b_g`, `b_g` je náhodná procházka (počáteční σ 0,001 rad/s =
206 °/h, procházka 2·10⁻⁵ rad/s/√s). Parametr je `ekfgyrobias=`.

**Klid** (`ekfstill=`). Když obě kola stojí aspoň 0,5 s a průměr kompenzovaného gyra za 0,5 s je pod
0,5 °/s, jde do fúze místo `Odo/rate` měření `Odo/still`: ω = 0 se σ 0,002 rad/s, tvrdá brána χ² 10,83.
Gyro má v klidu σ 0,008 rad/s místo jízdních 0,02 a stejnou tvrdou bránu.

Podmínka na gyro a brána brání tomu, aby se otáčení robotem rukou přes stojící kola
(`mission=magcal`) naučilo jako bias. Průměr gyra přepne až po pár vzorcích a brána mezitím zahodí
odlehlá čtení. Skok biasu na začátku otáčení tím klesne z 2,4·10⁻³ na 0,35·10⁻³ rad/s (test,
začátek klidu, 20 °/s).

⚠️ **Dvě meze, které zůstávají:**
- **Otáčení pomalejší než 0,5 °/s** se jako bias naučí. Mez je proto desetinásobek největšího
  naměřeného biasu, ne víc.
- **Během otáčení rukou bias táhnou kola.** `Odo/rate` hlásí ω = 0 a přes korelaci ω s biasem to
  za 5 s při 20 °/s dělá +0,65·10⁻³ rad/s; s vypnutými koly nic. Je to vada
  `lok-fuze-rucni-otoceni` (kola o otáčení rukou neví), ne klidu. V klidu se bias pak doučí zpět.

⚠️ **Past, kterou našly testy.** `Odo/still` jen v časech kol bias nenaučí. `ω` je náhodná
procházka se `SigmaAngAccel` 2 rad/s², takže za 5 ms mezi koly a gyrem naroste její nejistota na
~0,14 rad/s. Čtení gyra pak skončí v `ω`, ne v biasu (zisk biasu ~5·10⁻⁵ na vzorek). Proto jde
v klidu `Odo/still` i **v čase každého vzorku gyra, před ním**.

**A/B 24. 11. 2026** (`chybyab`, pět jízd 18. 9.–1. 10. 2026, finální kód). Kurz bez absolutních
referencí od poloviny jízdy, sklon chyby [°/min]; 1 °/min = 60 °/h chyby biasu:

| jízda | jak jelo | + bias gyra | bias + klid | syrové gyro + bias + klid | gyro v oknech klidu [°/h] |
|---|---|---|---|---|---|
| 1. 10. FreeRun `152906` | +1,59 | **−0,09** | −0,70 | +4,75 | 193 (start), 89–96 (konec) |
| 29. 9. `150844` | −0,24 | +1,64 | +2,14 | −0,91 | −260 (start) |
| 25. 9. `144658` | +0,65 | **−0,16** | −0,65 | +0,70 | 158 (start) |
| 23. 9. `143515` | +2,32 | +1,86 | +1,86 | — (záznam syrové gyro nenese) | 430 (konec) |
| 18. 9. `154028` | +0,75 | +1,27 | +0,76 | — | −35 … +45 (16 oken) |

Samotný bias gyra zlepšil drift třikrát a dvakrát ho zhoršil. S klidem se zlepšil dvakrát, jednou
zhoršil (29. 9.: 0,24 → 2,14 °/min) a dvakrát zůstal stejný. Při běžném přehrání (s kompasem
a koridorem) se kurz proti směru posunu GPS posune nejvýš o 0,45°:
- p50 1. 10. 0,80 → 0,65°,
- 29. 9. −1,67 → −1,23°,
- 23. 9. −1,84 → −1,94°,
- jinde do 0,07°.

Kurz drží kompas, gyro bias se tu skoro neprojeví.

Co z toho plyne:

1. **Infrastruktura funguje a výchozí chování se nemění.** Klid mechanicky funguje: 2 700–56 500
   měření `Odo/still` na jízdu a ani jedno nezahodila brána.
2. **Bias kompenzovaného gyra není pomalá náhodná procházka.** V klidu po startu je jiný než za
   jízdy o pár minut později: 29. 9. −260 °/h v klidu a ~−14 °/h za jízdy, 25. 9. 158 proti ~39 °/h.
   Nejspíš si ho VPE za jízdy sama přepočítává (rozdíl kompenzované − syrové je právě její odhad).
   Učení z klidu na startu proto 29. 9. uškodilo a filtr si byl jistý (odhad −225 ± 61 °/h proti
   ~−14, tedy 3,5 σ). Náhodná procházka 2·10⁻⁵ rad/s/√s takovou změnu nepokryje.
3. **Za jízdy je informace o biasu slabá.** Z kompasu a GPS kurzu se bias naučí s σ 70–110 °/h.
   Odchylka odhadu od skutečného driftu je 6–111 °/h, v průměru ~0,8 σ, takže nejistota je
   poctivá. Pomůže jen tam, kde je bias velký proti své σ (1. 10.: 1,59 → −0,09 °/min).
4. **Syrové gyro s náhodnou procházkou je horší** (1. 10. +4,68 °/min). Jeho offset je
   −1 600 až −3 800 °/h a s teplotou se mění o stovky °/h na °C (rozbor 14. 10.: −185 / +162 / −115 °/h/°C po osách), takže bez teplotního
   modelu nejde.

**Nezapínat.** Možné pokračování (rozhodne autor):

- **1b — teplotní model syrového gyra:** bias = `a + k·(T − T₀)`, `a` i `k` jako stavy, teplota
  z `IMUState.Temperature`. Referenční dráha „kola + syrové gyro − bias z oken klidu“ vyšla
  13. 10. ze všech nejlépe. Souvisí s laděním VPE a teplotní kompenzací přes registr 84
  (`hw-vn100-vpe-ladeni`).
- **Rovnou fáze 2.** Chyba kurzu je dnes převážně chyba kompasu (2–9°), gyro k ní přidává jen
  bez kompasu.

### 2. Bias kompasu `b_c` — v kódu, vypnuto, A/B podmíněně přijatelné (24. 11. 2026)

**Jak návrh vznikl.** Panel čtyř nezávislých návrhů (minimální, teorie odhadu, poruchové režimy,
validace) prošel dvěma oponenturami: odhad (Kalmanův filtr) a provoz robotu. Obě vybraly
minimální návrh a z ostatních se převzal validační rámec, katalog poruch a teorie podlahy.
Hotový kód pak prošel adversariální revizí ve čtyřech oblastech a 16 potvrzených vad je opravených.

**Model.** `IMU/heading` měří `θ + b_c`. Ostatní měření kurzu (GPS kurz, koridor, korelace
s mapou) bias nenesou a jsou jediné, z čeho se `b_c` od θ oddělí.

`b_c` je Gauss–Markov 1. řádu: `b' = a·b`, `a = e^(−dt/τ)`, `Q = σ²(1 − a²)`. Parametry:
- **σ 4°:** RMS mediánů „kompas sám“ přes 14 jízd je 3,77°, změřený bias 3,99°;
- **τ 600 s:** data rozhodují jen mezi 300 a 600 s;
- **počáteční σ** je také 4°.

Gauss–Markov, ne náhodná procházka: bez informace se nejistota zastaví na σ² a odhad doznívá
k nule, tedy k dnešnímu chování. Parametr je `ekfcompassbias=`, výchozí `false`.

**Ve stání se nepredikuje** (`|v̂| < GpsMinSpeed`: `a = 1`, `Q = 0`). Ve stání je `b_c`
nepozorovatelný: GPS kurz pod 0,3 m/s nevzniká a kompas měří jen součet θ + b_c. Bez zmrazení
by `b_c` pohltil drift gyra. ⚠️ Zmrazená je jen **predikce**; měření kompasu bias ve stání
posunout mohou (viz O3).

**Co se nemění:** podlaha 5° a škrcení kompasu 1 Hz (sweep až ve fázi 2b), brány (nikde Reject;
tvrdá brána na měření s biasem by zahodila právě ta rezidua, která má stav pojmout) a žádný
ořez |b_c|. V extrému 23. 9. by ořez na 10° zhoršil p90 ze 44 na 144°.

**Pojistka:** `CompassBiasAlarm` (|b̂| > 15° po 10 s → `Trace`, konec pod 10° po 30 s). Do 29. 11.
2026 jen diagnostická a volaná v `ControlLoop` u `RobotStateMsg`; od 29. 11. ji volá
`CompassBiasGuard` v mapperu a s `ekfcompassalarmdrop=true` (výchozí) při alarmu kompas do fúze
nepouští (sekce „Vyhodnocení pro provoz“). Do telemetrie jdou sloupce „bias kompasu [°]“ a
„σ bias kompasu [°]“.

**A/B** (`ARBot.Analyze kompasab`, 12 jízd 18. 9.–1. 10. 2026, finální kód). Kurz proti směru
posunu GPS polohy, |p50| a p90 |e| [°]:

| jízda | sada | V0 |p50| | V1 |p50| | V0 p90 | V1 p90 | bez koridoru: V0n → V2 |p50| | hold-out 30–60 s V0 → V1 |
|---|---|---|---|---|---|---|---|
| 18. 9. `154028` | dev | 0,63 | 0,59 | 7,05 | 7,05 | 1,28 → 0,39 | 2,27 → 2,53 |
| 25. 9. `142428` | dev | 0,14 | 0,01 | 2,70 | 2,62 | 0,75 → 0,31 | 2,24 → 1,60 |
| 27. 9. `172546` | dev | 0,76 | 1,04 | 15,73 | 15,10 | 0,73 → **2,17** | 2,80 → 2,48 |
| 29. 9. `150844` | dev | 1,67 | **0,46** | 4,94 | 3,89 | 1,77 → 0,21 | 5,45 → 2,04 |
| Kolo3b | dev | 0,20 | 0,31 | 6,28 | 6,23 | 0,07 → 0,18 | 2,09 → 2,47 |
| 18. 9. `155329` | test | 0,54 | 0,52 | 6,07 | 6,30 | 1,47 → 0,92 | 2,34 → 2,90 |
| 23. 9. `143515` | test | 1,84 | **0,01** | 6,95 | 5,07 | (jelo bez koridoru) | 6,00 → 4,21 |
| 25. 9. `144658` | test | 0,40 | 0,32 | 4,55 | 4,59 | 0,63 → 0,38 | 1,67 → 1,55 |
| Kolo4 | test | 1,45 | 1,42 | 7,82 | 7,45 | 1,29 → 1,32 | 3,49 → 4,70 |
| 29. 9. `151634` | test | 4,21 | **1,38** | 7,67 | 4,22 | 4,26 → 1,33 | 10,60 → 7,14 |
| 1. 10. `152906` | test | 0,80 | 0,67 | 2,61 | 2,46 | 1,46 → 0,21 | 3,46 → 1,54 |
| 23. 9. `144934` | extrém | 10,38 | **3,61** | 39,36 | **13,83** | (jelo bez koridoru) | 11,97 → 6,74 |

Další výsledky:
- **Ověření měřidla:** V0 se záznamem p90 ≤ 0,014°.
- **Alarm** se spustil jen na dvou poruchových jízdách (29. 9. `151634` s epizodou VPE a 23. 9.
  `144934`), na zdravých ani jednou.
- **Poctivost σ biasu:** `sd(z)` 0,64–1,60 na 7 jízdách; 18. 9. 0,19, tedy filtr je pesimistický.
  Čtyři jízdy nemají dost minut s ≥ 20 s jízdy. ⚠️ První verze měřidla dávala až 3,1, protože
  párovala odhad s empirií z jiných okamžiků minuty a brala vždy 3 nezávislé vzorky za minutu
  (vada nalezená revizí).
- **Klid ≥ 60 s** (jen dvě jízdy): 18. 9. 2,08 → 1,36°, Kolo4 1,39 → 1,78°.
- **Citlivost:** τ 300/1800 s a σ 2,5/6° závěr nemění.
- **Soft brána** (V5) je totožná s V1.
- **σ GPS kurzu ×2,5** (V6) je horší: 29. 9. `151634` 1,38 → 2,81°.
- **+ bias gyra a klid** (V8) přidá nejvýš 0,5°.

**Proti kritériím přijetí návrhu:**
- **Splněno:**
  - (a) jízdy s biasem 29. 9. `150844`, 23. 9. `143515` a 29. 9. `151634` stáhne pod
    max(1°, 50 %) a nikde nejsou horší;
  - (b) zdravé jízdy se zhorší nejvýš o 0,28° v |p50| a o 0,20° v sd;
  - (c) p90 se nikde nezhorší o víc než 0,23°;
  - (d) hold-out na jízdách s biasem 0,30–0,70× V0;
  - (e) klid se zhorší nejvýš o 0,39°;
  - (g), (h), (i).
- ⚠️ **Nesplněno (f):** bez koridoru se krátká jízda 27. 9. `172546` zhorší o 1,44° (0,73 → 2,17°).
  Nejspíš proto, že `b̂` honí korelovanou chybu GPS kurzu, jehož σ je v modelu optimistická
  (návrh, bod 5); s koridorem je to +0,28°.
- ⚠️ **Hold-out na zdravých jízdách** je o 0,2–1,2° horší (Kolo3b, 18. 9. `155329`, Kolo4
  30–60 s). ⚠️ Opraveno 25. 11. 2026 (přepočet nad `kompasab`): je to **4 : 4**, tady byla jen horší
  polovina — lepší jsou 25. 9. `142428` 2,24 → 1,60°, 27. 9. 2,80 → 2,48°, 25. 9. `144658`
  1,67 → 1,55° a 1. 10. `152906` 3,46 → 1,54°.
- **Neměřeno:**
  - reference z koridoru (M4);
  - chyba po obrátce (M7);
  - křížová ověření X1/X2;
  - výkon na Pi.

**Závěr: podmíněně přijatelné.** Kde je kompas vedle, bias kompasu výrazně pomáhá. Na zdravých
jízdách je neutrální. Bez koridoru je ale jedna regrese a hold-out zdravých jízd je 4 : 4.
**Zapnutí rozhodne autor**; navrhuji nejdřív zkušební jízdu s `ekfcompassbias=true` a sledovat
sloupec „bias kompasu“ a hlášky alarmu.

**Otevřené otázky (data je nerozhodla):**
- **O1** τ 300 nebo 600 s. A/B je k tomu necitlivé, zůstává 600 s.
- **O2** Poctivá σ GPS kurzu jako samostatný krok? V6 (×2,5) vyšla hůř, výchozí σ se nemění.
- **O3 — rozhodnuto 24. 11. 2026 (autor): kurz nechat na kompasu.** Se zapnutým `b_c` runtime
  ze `start=` vloží do EKF jen polohu, kurz (z hrany i zadaný) ne. Důvod:
  - se σ 0,1 rad z `InitializeHeading` pošle první odečet kompasu do biasu 22 % rozporu a další
    odečty ve stání to dotáhnou k ~33 % (P_bb / (P_θθ + P_bb));
  - kurz z hrany nesouvisí s tím, kam robot míří. Z obou směrů obousměrné cesty vyhraje
    `NearestEdge` ten, jehož počáteční uzel leží severněji (`ProjectOntoSegment` bere měřítko
    délky z kosinu jeho šířky, takže přesná shoda vzdáleností skoro nenastane), tedy prakticky
    směr od severu k jihu. Robot otočený na sever ho má o ~180° vedle, což dá ~59° falešného
    biasu. Bez `b_c` to nevadí, kompas kurz za pár sekund přetáhne.

  Bez inicializace má kurz σ z `P0` (1 rad) a do biasu jde ~0,5 % rozporu, tedy při 170° pod
  1,5° (test `BezInicializaceKurzu_…`). Brána na `IMU/heading` ve výchozím stavu není, takže kompas
  kurz převezme prvním odečtem. Cena: když kompas nepřijde vůbec (porucha VN100), zahodí se
  i ručně zadaný kurz. Kurz pak zůstane neznámý do prvního GPS kurzu (nad 0,3 m/s) a koridor
  mezitím rozhoduje smysl cesty podle špatného kurzu. Provozní profil `start=` nemá, týká se to
  ručního spuštění a simulace. Ověřeno testy, během v simulaci (Trace „do EKF jen poloha, kurz
  nechám na kompasu“) a nezávislou kontrolou čísel; test kryje engine, větev v runtime jen běh
  v simulaci. Zamítnuté možnosti: (a) nechat, (c) první rozpor > 30° brát jako reinicializaci θ.
- **O4 — rozbor 24. 11. 2026: Schmidt jen na koridoru svůj účel nesplní.** Rozhodne autor.
  - **Obava:** koridor neměří kurz, ale kurz vůči azimutu OSM hrany. Když je cesta v mapě
    nakreslená šikmo, filtr si rozdíl „kompas − koridor“ vyloží jako bias kompasu. Chyba mapy pak
    v `b_c` vydrží τ (ve stání se nemění vůbec) i po odbočení na jinou cestu. Schmidt by koridoru
    zakázal měnit `b_c` přímo.
  - **Proč to nestačí:** koridor posune θ̂ a další odečet kompasu má inovaci `kompas − θ̂ − b̂`,
    kterou filtr zčásti pošle do `b_c`. Informace koridoru se tak do biasu dostane přes kompas.
    Výpočet na statickém modelu [θ, b] bez šumu, 120 s:
    - vstupy: koridor σ 2,5° při 2 Hz s chybou mapy 2°, kompas σ 5° při 1 Hz s biasem 3°,
      GPS kurz σ 15° při 10 Hz;
    - dnes vyjde `b̂` 1,23° (o 1,77° vedle), se Schmidtem 1,42° (o 1,58° vedle), bez koridoru
      2,93°.

    Schmidt tedy ubere ~10 % a stojí zásah do `Ekf`. Nezávislá kontrola (informační tvar
    a vlastní implementace filtru) čísla potvrdila: Schmidt ubere ~11 % úniku při jakémkoli
    horizontu 10–3 600 s (ustáleně 88 % → 78 % chyby mapy v `b_c`), s Gauss–Markovem a šumem θ
    7–11 %.
  - **Co by chybu mapy z `b_c` opravdu udrželo venku:** odhad biasu jen z rozdílu „kompas − GPS
    kurz“ mimo hlavní filtr. Hlavní filtr by ho pak musel brát jako pevnou korekci, kterou žádné
    měření (ani kompas) nemění, jinak se únik vrátí stejnou cestou. Co do biasu je mu nejblíž V2
    (bez koridoru), a právě tam vyšla jediná regrese (27. 9. +1,44°): GPS kurz má korelovanou
    chybu a `b_c` ji honí. Každý zdroj, ze kterého se bias učí, do něj přinese svou chybu: koridor
    chybu mapy, GPS kurz korelovaný šum.
  - **Silnější páka než Schmidt:** chyba azimutu mapy jako vlastní stav (konstanta nebo
    Gauss–Markov na hranu, nulovaný při změně hrany), podobně jako posun mapa–GPS
    (`lok-korelace-posun-jako-stav-ekf`). Při σ 2° klesne únik za 120 s z ~85 % na ~6 %. Větší σ
    kurzu koridoru pomáhá jen slabě (10° → únik ~31 %, 25° → ~7 %). Obojí bere koridoru autoritu
    nad kurzem.
  - **Kdy chyba mapy v `b_c` škodí:** jen tam, kde neměří koridor ani GPS kurz, a nejvýš o chybu
    azimutu mapy. U vychýleného kompasu je kurz i tak blíž pravdě než bez `b_c` (v modelu 1,77°
    proti 3°). U zdravého kompasu ji `b_c` přidá (v modelu 1,73° proti 0°). To odpovídá horšímu
    hold-outu zdravých jízd (0,2–1,2°), ale nedokazuje to: stejnou stopu by nechal korelovaný GPS
    kurz.
  - **Návrh:** Schmidt nedělat. Kolik chyby reference v `b_c` skutečně je, změřilo M8 (níže).
  - **M8 změřeno 24. 11. 2026** (`kompasab --jenm8`, souhrn `m8souhrn`). 10 jízd 18. 9.–1. 10.
    přehraných se současným profilem koridoru (`corridorheadingstd=2.5`, 2 Hz, limity kroku),
    kontrolně i „jak jelo“. Obě jízdy z 23. 9. koridor nemají, takže M8 nepokrývá právě ty,
    kde `b_c` v A/B pomohl nejvíc.

    Návrh měřidla prošel kritikou (přenos se měří se známou odpovědí místo rozdílu V1 − V2 a
    velikost chyby bez GPS) a kód revizí (dvě podstatné vady opravené před měřením). Závěry
    prošly oponenturou proti surovým výstupům; čísla seděla, šest ze sedmi tvrzení se zúžilo
    a jedno bylo špatně.
    - **Postup:**
      - *přenos se známou odpovědí:* do přehrání se vnese chyba 2°. Typ mapa = úsek pootočený
        kolem svého středu, mění se kurz i příčné měření. Typ kamera = jen kurz. Vzory: všude
        stejně, podle úseku ±2°, všude 5°;
      - *velikost chyby mezi úseky:* skok `kurz koridoru − ∫gyro` na přechodu mezi úseky proti
        témuž skoku uvnitř úseku. Bias gyra za jízdy je z GPS;
      - *skok biasu na přechodu* ve V1 a ve V2 (bez koridoru, negativní kontrola);
      - *společný posun* kurzu koridoru proti směru posunu GPS.
    - **Přenos, dokud koridor měří:** kurz nese ~0,8 chyby typu mapa (0,4–0,9 po jízdách) už bez
      `b_c`; `b_c` přidá málo, ale na všech 10 jízdách (p50 +0,07). Chybu typu kamera stahuje
      příčné měření, kurz jí nese ~0,4. `b_c` pojme ~0,4 chyby typu mapa (0,28–0,73 po jízdách)
      a ~0,2 typu kamera.

      Víc pojme při větší chybě (5°: ~0,5) a při silnějším koridoru („jak jelo“ bez škrcení
      0,55–0,93). Po změně úseku drží `b_c` ještě ~10 s část chyby předchozího úseku. Odezva podle
      doby od změny ale není monotónní, protože v každém koši jsou jiné jízdy.
    - **Kde to škodí, tedy co `b_c` přidá do kurzu proti V0** (všude +2°, rozdíl V1 − V0 po
      jízdách):
      - mezera 10–60 s bez koridoru (GPS kurz zůstává): 0,02–0,64, p50 ~0,27 u typu mapa
        a ~0,15 u typu kamera. ⚠️ 83 % vzorků je z Kola 3b a 4, které nemají data jedné hrany,
        takže mezer v nich je víc, než by dal dnešní detektor;
      - mezera nad 60 s: ~0,1, ale data jsou prakticky z jedné jízdy (Kolo3b);
      - stání nad 30 s po jízdě s koridorem (3 jízdy): 0,11–0,86 u typu mapa a 0,18–0,76 u typu
        kamera. V0 je tu ~0, protože kompas kurz srovná. S `b_c` kompas dál převádí kurz vnucený
        koridorem do biasu, takže na Kolo4 přenos během stání roste. Není to lineární: při 5° je
        to 0,33–1,18;
      - krátké stání (do 30 s) je hlavně zbytek chyby, který mají obě varianty, ne vliv `b_c`.
      - Bez GPS kurzu (hold-out) dozní pomaleji, jen s τ 600 s.
    - **Chyba azimutu mezi úseky** (27 přechodů bez otočky na 8 jízdách, všechny uvnitř jedné
      cesty, 20 z nich na téže cestě v Modřanech):
      - ~0,3° na úsek na hlavní cestě v Modřanech;
      - dohromady 0,6–0,8° (90% CI 0–2,0°) s těžkým chvostem: 4 skoky z 27 mají 3,8–8,7°, a to na
        lomech mapy 5–12° (veřejné OSM cesty v mapě Robotouru);
      - skok roste s úhlem lomu (sklon ~0,5), takže se nedá oddělit chyba mapy od toho, že kamera
        vidí ~7 m dopředu přes lom. Je to proto horní mez, ne měření chyby mapy;
      - přechody mezi různými cestami a odbočení na křižovatce změřené nejsou.
    - **Skok biasu na přechodu** se od změny uvnitř úseku odlišit nedá (|Δb| p90 1,64 / 1,61°).
      Test na to ale nemá sílu: změnu biasu způsobenou mapou čekáme p90 ~0,5–0,6°, pod šumem
      1,6°. Párový sklon V1 − V2 vyšel −0,10 (90% CI −0,54 až −0,03, permutační p 0,22).
      Negativní kontrola („jak jelo“, V2) neprošla. Na největším přechodu Kola 3b se `b_c` změnil
      o 0,9° (V1 − V2 0,7°).
    - **Společný posun** kurzu koridoru proti GPS je −0,6 až +3,3° na jízdu (oboustranný koridor;
      u jízd s ≥ 200 vzorky −0,6 až +0,1, jen 1. 10. +2,1°). Příčina neznámá:
      - s deformací držáků kamer nesouvisí; největší je 19. 9. (Kolo4), tedy před ní;
      - mezi dvěma jízdami po téže cestě 22 minut po sobě se pohne o ~1°;
      - na 27. 9. a Kolo4 je o 1,7–2,6° vedle i samotná reference (Doppler − posun).

      Kandidáti: neměřený yaw kamer (`vid-kalibrace-kamer-bias`), geometrie hran, chyba reference.
      ✅ **Rozloženo týž den** (`rozkladkoridoru`, [map-correlation-localization.md](map-correlation-localization.md),
      „Rozklad posunu kurzu koridoru“):
      - na 1. 10. je posun chyba směru hran z kamer, ne mapa (mapa +0,3°);
      - mapa v Modřanech je v mezích ~0,5° nulová;
      - levá hrana má chybu závislou na vzdálenosti (−1,2 °/m);
      - od 29. 9. se směr hran posunul (vpravo o 0,3–0,7°, vlevo o 1–2°);
      - Kolo4 nejsou kamery, ale GPS reference nebo mapa.
    - **Závěr pro O4:**
      - Schmidt se nevyplatí. M8 navíc přímo ukazuje cestu přes kompas: ve stání `b_c` dál roste
        ke kurzu vnucenému koridorem a to Schmidt zastavit nemůže.
      - Stav pro chybu azimutu mapy chyba mezi úseky nepodporuje: do kurzu v mezerách přes `b_c`
        přidá ~0,1–0,3°.
      - Větší možná škoda je společný posun, pokud je skutečnou chybou koridoru: přes `b_c`
        ~0,2–0,8° v mezerách a až ~0,9 × posun po delším stání (Kolo4 ~3°). Než se kvůli tomu
        sáhne na filtr, je potřeba zjistit jeho příčinu, nejdřív yaw kamer.
      - Velikostí odpovídá horšímu hold-outu zdravých jízd a Kolo4 zhruba vysvětlí, 18. 9.
        `155329` ne. Mapa je tedy jedna z příčin, ne celé vysvětlení.
      - Rozhodne autor.
- **O5** Zmrazovat podle v̂, nebo podle chybějícího měření θ? GPS kurz vozidla (headVeh, platí
  i ve stání) dnes spí.
- **O6** Pojistka jízdy vzad u `GPS/heading` (rychlost z u-bloxu je bez znaménka) je samostatné
  téma v registru, nezávislé na `b_c`.
- **O7** Q úměrné otočení podle gyra: v extrému pomáhá, ve zdravé jízdě zhoršuje. Až ve fázi 2b,
  nebo vůbec.
- **O8** Zmrazení proti doznívání během výpadku GPS: z dat nerozhodnuto.

**Fáze 2b** (až po zapnutí 2a): podlaha a škrcení kompasu mají s `b_c` ve stavu jiný význam,
popisují korelované reziduum, ne bias. Teorie dává 5–10° při 1 Hz. Sweep podlahy {2, 3, 5, 8}°
× kadence {1; 0,2; 0,1} Hz.

Volitelně později chyba náklonu VPE × tan I (rozbor 14. 10.) jako model chyby kompasu. To ale
potřebuje náklony ve stavu (fáze 5).

### 3. Chyba GPS polohy `e_x, e_y` — specifikace hotová, ODLOŽENO (autor 25. 11. 2026)

**Rozhodnutí autora 25. 11. 2026: fáze 3 se odkládá** (zisk malý, práce hodně, na robotu se nic
neověří) a pokračuje se fází 4. Ze specifikace se bere jen samostatný hlídač rozchodu GPS
s pózou, bez nového stavu (`lok-gps-rozchod-s-pozou`).

**Specifikace: [plan-ekf-faze3-gps.md](plan-ekf-faze3-gps.md)** (model, měření, inicializace,
validace, kritéria přijetí, kroky A–D). Opravuje původní zadání:

- ~~Gauss–Markov 1. řádu: τ ~40 s, σ ze stání ~3–4 m, násobená DOP; `w` ≤ 0,3–0,7 m.~~ Tahle čísla
  nesedí: σ 3–4 m je naměřená už při PDOP ~3,7, takže „× DOP“ by DOP započetlo dvakrát. Model
  s 3,5 m a 40 s předpovídá změnu chyby 2,3 m za 10 s, naměřeno je ≤ 0,2–0,6 m. A 0,3–0,7 m
  není bílý šum, je to horní mez změny za 10 s; bílá složka je ~0,03–0,07 m.
- Výchozí návrh: ε v metrech na jednotku DOP, `GPS/position` měří `p + PDOP·ε + w`. τ 60 s,
  k 0,87 m a σ_w 0,05 m na jednotku DOP. Dlouhodobá autorita GPS je kotvená na dnešní
  `gpsposstd=30`, takže na minutové škále se konstrukcí nic nemění a zisk je jen v pásmu 10–100 s.
  Odhad: +13–19 % informace o kurzu, 0,2–0,8° na jízdách s vychýleným kompasem. Bez prokázaného
  zisku se nezapíná.
- **A0 změřeno 25. 11.:** s `gpsposstd=30` GPS stojícího robota netahá (putování 0,02–0,09 m za
  minutu). Výjimka je usazování po inicializaci (Kolo 4: 1,9 m za 2,5 min).
- **Protifakt větší důvěry v GPS polohu (`gpsduvera`, 25. 11., na dotaz autora):** `gpsposstd` 10 zlepší
  polohu tam, kde chybí koridor (od osy sítě p50 −0,29 m, p90 −0,90 m, 16 : 3), a to až po ~2 minutách
  jízdy; s koridorem nic nemění. 3 je moc (v Kole 4 přetáhne pózu proti koridoru o 3–5 m), hlídač
  rozchodu GPS s pózou s ním oslepne a podélně koridor nechrání. Zisk je z vyšší dlouhodobé autority
  GPS, kterou stav `ε` v kotvě specifikace z definice nedá — fáze 3 zůstává odložená a místo ní je návrh
  levného kroku (10 za jízdy, 30 ve stání). Detail [plan-ekf-faze3-gps.md](plan-ekf-faze3-gps.md).
- **Levný krok v kódu (26. 11.):** `gpsposstdmoving=` (výchozí 0 = vypnuto). Přehrání přesné podoby
  (G10m) dá zisk G10 bez jeho ceny ve stání; 5 je moc (Kolo 4). Zapnutí rozhodne autor.

Původní zadání: `GPS/position` měří `p + e + w`. Nahradí `gpsposstd=30`: GPS pak nese posun
z rozdílů fixů a absolutní polohu jen slabě.

- ⚠️ Potká se s koridorem: posun mapa–GPS, `lok-korelace-posun-jako-stav-ekf`.
- ⚠️ Měřidlo kurzu „směr posunu GPS polohy“ přestane být nezávislé, protože GPS poloha začne kurz
  ovlivňovat. Validace pak vynecháním zdroje: zdroj, který jde do reference, nejde do fúze.

### 4. Měřítko odometrie `k_v`, `k_ω` — rozbor 25. 11. 2026: stav teď nezavádět, stačí kalibrace

`Odo/speed` měří `v·(1 + k_v)`, `Odo/rate` měří `ω·(1 + k_ω)`. Původní zadání: `k_ω` je
pozorovatelné z gyra hned, `k_v` z posunu GPS (až po fázi 3); může se ukázat, že to nestojí za to.

**Rozbor nad záznamy 10. 9.–1. 10. 2026** (robot nejezdí, takže přehrání a výpočet; tři měření,
syntéza a dvě oponentury, které verdikt nezměnily, ale opravily část zdůvodnění). Měřítko, které by
stav pojal, je dnes buď známá konstanta s opravou u zdroje, nebo leží pod rozlišením GPS.

**`k_v` je na Modřanech konstanta** (`posegps --bin=60`, blok PŘÍMÉ ÚSEKY, 8 jízd 23. 9.–1. 10.,
asfalt, bez nákladu; jízdy do 25. 9. přepočtené činitelem 0,923/0,94):
- kola / tětiva GPS p50 **0,999** (0,997–1,001, sd mezi jízdami 0,16 %), z Doppleru 0,9995. Činitel
  0,923 je ale odvozený z `20260925-142428`, takže jeho 1,000 nic neověřuje. Čtyři nezávislé jízdy
  po opravě (29. 9. a 1. 10.) dávají 0,997–0,999, tedy **zbytek ~−0,2 %** a kandidáta na úpravu
  `WheelRadius` o +0,2 %, až po přestavbě dílů z PLA a přeměření;
- během jízdy se nehne: 1. 10. dva průchody rovinkou na sever 29 min od sebe dávají tytéž minutové
  mediány Doppler/kola (0,9810 a 0,9810; ⚠️ absolutně zatížené razítky, okna přímých úseků téže
  jízdy dávají 1,003). Závislost na rychlosti (0,8 proti 1,7 m/s) je vyloučená jen nad 0,6–1,2 % (2σ);
- ⚠️ **neznámé:** zatížení (činitel je podle `Profile` „zmáčknutí pneumatiky vahou robotu“ a na
  Robotouru robot veze náklad, jízda s ním v datech není), povrch a jiná místa. Hviezdoslavova
  vychází +0,3 až +1,3 %, úsek za zatáčkami 1. 10. +1,3 až +2,4 % (měřidlo zatížené zatáčkami),
  na Robotouru se metody z GPS rozcházejí až o 4 %.

**Měřítko, které dnes vidí fúze, jsou razítka, ne kola** (`lok-fuze-poza-pred-koly`): EKF z
`Odo/speed` / enkodéry 1,0185–1,0192, tětiva pózy / kola 1,015–1,019. U `ω` analogicky ~+1,9 %
(neměřeno; „+3,15 %“ je integrál držený dopředu z `gyrokola`), s podílem kol 5,9 % je to na fúzní
`ω` ~0,1 %. Léčba je v driveru (čas z jednotky, skript 2.1, na robotu nejel). Protifakt `predstih`:
V / kola 1,0007–1,0010, ⚠️ ale podélná chyba se nezlepší všude (`20260929-150844` p50 0,18 →
−2,61 m, protože se odhalí počáteční posun).

**Stav `k_v` z `GPS/speed`** (spočteno 1-D modelem `[x, v, k]` a z dat):
- nominálně σ_k = 0,3/(v·√(10·T)), při 1,5 m/s 0,37 % za 5 min a 0,26 % za 10 min; empiricky Doppler
  na dobré GPS určí měřítko ~3× rychleji (25. 9.: SE 0,09 % za ~5–6 min přímé jízdy). Zbytek
  0,1–0,3 % tedy rozliší až za desítky minut, ale **hrubou chybu 1,8–3,7 % by pojal za minuty**,
  a ta se v historii stala dvakrát (obvod do 26. 9., razítka) a 25. 9. dala 12–22 m;
- ⚠️ cena: `GPS/speed` se bere až od 0,3 m/s, takže pomalá jízda ho zkreslí nahoru (+2,7 % při
  0,4 m/s a σ 0,07), v zástavbě vícecestné šíření (Kolo 3b) a hrabání kol. Stav by tam pojal chybu GPS;
- ⚠️ **A/B nad dnešními záznamy by ovládla vada razítek**: ukázalo by „pomáhá“ ze špatného důvodu
  a o chování po opravě by neřeklo nic. Rozhodnout až po první jízdě s časem jednotky;
- cesta přes posun GPS polohy potřebuje fázi 3 (odložená) a je svázaná s biasem kompasu: stav by
  pojal −(1 − cos b), při 3–6,6° −0,14 až −0,66 %, tedy řád zbytku. `GPS/speed` je na kurz necitlivá.

**`k_ω` kinematicky není:** ∫kola/∫gyro z enkodérů 1,006 přes 493 zatáček (vlastní parser), nezávisle
z `gyrokola` děleného činitelem razítek z `fusionreplay` bloku 9 **0,995 a 1,001** (29. 9. a 1. 10.);
ostré zatáčky 0,997–1,000, otáčení na místě 1,000 (n 61). Na Robotouru otáčení na místě 1,318 (n 11):
hrabání kol nebo povrch, neprokázáno. Dokonalá kompenzace by kurz při `odoratestd=0.3` posunula
o RMS p50 0,18°. Stav ze vzorků `Odo/rate` by do sebe vzal kolébání těla, které vidí jen gyro
(8–15 °/s nad ~3 Hz): mini-filtr se usadí na −7 až −46 % (model, ne engine). Vliv kol na `ω` řídí
`odoratestd` (`lok-fuze-rucni-otoceni`).

**Autor 25. 11. 2026 pokračuje fází 5:** stav měřítka se teď nezavádí a hlídač měřítka kol se
nedělá; znovu se posoudí po první jízdě s časem jednotky.

**Doporučení rozboru:** stav teď nezavádět. Nejdřív první jízda s časem jednotky
(`fusionreplay` blok 9 ~1,000, blok 8 tětiva pózy / kola ~1,00, `gyrokola` blok 4 ~1,00), po přestavbě
dílů z PLA přeměřit obvod (`posegps`, `gps` A2b, ~40 min přímých úseků) a projet tutéž rovinku
s nákladem a bez. Levná pojistka proti hrubé chybě kalibrace místo stavu: **hlídač měřítka kol**
(Doppler / kola na přímém ustáleném úseku s dobrou GPS, hláška nad ~1 %). Fúzi nemění a na rozdíl
od stavu neschová, jestli oprava razítek zabrala. Stav jen pomalý (τ ≥ 10–30 min), z `GPS/speed`
s branou na kvalitu GPS a rychlost, a jen když se proměnnost měřítka prokáže.

### 5. Náklony (roll/pitch) jako stavy — 5b v kódu, vypnuto, A/B nad dev sadou (25. 11. 2026)

**Specifikace: [plan-ekf-faze5-naklony.md](plan-ekf-faze5-naklony.md).** Náklon dnes nikdo nečte,
takže doslovné zadání by nic nezměnilo; skutečná škoda náklonu je v kurzu VN yaw (chyba svislice
VPE × tan I). Doporučení: **5a** kurz z magnetometru s vlastní svislicí místo VN yaw (za parametrem,
s `b_c`) a hlídač svislice VPE, **5b** náklony ve stavu jen podmíněně. A0: extrém 23. 9. p90
108° → 5°, zdravé jízdy o 0,3–0,6° horší než VN.

**Autor 25. 11. 2026: varianta 5b** (náklony do EKF z vlastního gyra a akcelerometru, z nich kurz
z magnetometru) **a k tomu příprava ladění VPE.** V kódu za `ekftilt=` a `imuheadingsrc=field`,
výchozí vypnuto. A/B nad dev sadou (`ARBot.Analyze naklonab`, šest jízd): extrém 23. 9. kurz fúze
p90 74° → 12,8° (bez GPS kurzu 75,5° → 22,3°), zdravé jízdy ±0,2°, samotný náklon ve stavu kurz
nemění. Test sada (25. 11., po revizi § 2.8): „neutrální“, nezapínat — kritérium (b) nesplněno, ve fúzi
většinu zisku na epizodách dá už bias kompasu (fáze 2). Detail: specifikace § 2.7 a § 12.9.

Původní zadání: `ControlLoop` přestane brát náklony z posledního IMU (`lok-ekf-pitch-roll-stav`).

GPS kurz nad zemí jako stav zatím ne: τ 5–10 s, stačí σ.

## Výkon

Rozměr stavu poroste z 5 až na ~13. Engine přepočítává při každém opožděném měření uzly okna
(3 s, ~150 měření/s; ⚠️ podle fáze 5 je jich ~315 za sekundu), takže se musí změřit na Pi (`perf`) a pohlídat alokace v MathNet. Fáze 1
přidává jednu složku.

## Co se nemění

- Výchozí běh je stejný: 5 složek, bez `Odo/still`, gyro bez biasu.
- Starší záznamy se čtou dál (`RobotStateMsg` verze 1 a 2).
- `StateSigma` a telemetrie počítají s indexy jádra 0–4.

⚠️ **Nic z toho neběželo na robotu.** Ověřeno testy (`SensorErrorStateTests`) a přehráním záznamů.
