# Fáze 5: náklony — kurz z pole s vlastní svislicí (5a) a náklony ve stavu EKF jen podmíněně (5b) — specifikace

Fáze 5 plánu [plan-ekf-chyby-senzoru.md](plan-ekf-chyby-senzoru.md), témata registru
[`lok-ekf-pitch-roll-stav`](ukoly.md#lok-ekf-pitch-roll-stav) a
[`lok-bias-senzoru-jako-stav-ekf`](ukoly.md#lok-bias-senzoru-jako-stav-ekf); souvisí
`hw-vn100-vpe-ladeni`. Vzniklo 25. 11. 2026 na pokyn autora („pojďme na 5“).

Prototypové skripty panelu (Python, čtou záznamy přes vlastní `extract.py`) jsou
v [`doc/skripty/faze5/`](skripty/faze5/); data `.npz` ani výstupy v repozitáři nejsou. Čísla
z nich jsou předběžná, dokud je krok A0-3 nepřevede do `ARBot.Analyze svislice`.

## 0. Stav, původ a verdikt předem

Fáze 5 plánu [plan-ekf-chyby-senzoru.md](plan-ekf-chyby-senzoru.md), téma registru
[`lok-ekf-pitch-roll-stav`](ukoly.md#lok-ekf-pitch-roll-stav). Souvisí `hw-vn100-vpe-ladeni`,
`lok-freerun-kurz-staci-na-zapad`, `hw-vn100-akcelerometr-7pct` a fáze 2 (`ekfcompassbias`).

**Stav 25. 11. 2026:** specifikace, 5a i 5b v kódu (výchozí vypnuto), test sada vyhodnocená (§ 12.9). Kroky A0-1 a A0-2 změřil panel,
**A0-3 až A0-6, A0-8 až A0-10 jsou změřené** příkazy `ARBot.Analyze svislice` a `ekfbench` (§ 2.6);
A0-7 (gyro z v těžkých epizodách) zbývá. **Autor 25. 11. 2026 zvolil 5b** (náklony do EKF z vlastního
gyra a akcelerometru, z nich kurz z magnetometru) a přípravu ladění VPE; **5b je v kódu, vypnuté,
a A/B nad dev sadou je v § 2.7.** Revize a přeměření dev sady § 2.8. **Test sada puštěna 25. 11. 2026
(§ 12.9): kritérium (b) nesplněno → podle předregistrace „neutrální“, nezapínat.**

**Jak vznikla:** panelem. Čtyři návrhy (doslovný, vlastní svislice v EKF, kurz z pole bez stavu, validační), dvě oponentury (teorie, provoz) a syntéza. Návrhy ani oponentury v repozitáři nejsou. Odkazy „návrh D/S/F/V“ a „oponent T/P“ níže jen říkají, odkud myšlenka pochází.

**Původ čísel:** pochází z jednorázových skriptů panelu v `doc/skripty/faze5/` (prototyp v Pythonu, přepočty po minutách; výstupy v repozitáři nejsou). Krok A0-3 je převede do `ARBot.Analyze svislice`. Do té doby jsou všechna čísla z prototypu předběžná.

**Značky:** **[N]** naměřeno (se zdrojem), **[S]** spočteno, **[O]** odhad nebo úvaha.

**Verdikt předem:**

1. **Doslovná fáze 5 nemá spotřebitele.** Pitch a roll by šly do stavu a `ControlLoop` by je bral z `RobotState`. Jenže náklon z `RobotState` dnes nikdo nečte [N, grep 25. 11.]. Kdyby se měřil z VPE, převzal by i její chybu svislice 6–48° (epizody 23. 9., 29. 9. a 1. 10.) [N, [imu-and-frames.md](imu-and-frames.md), „Rozbor 14. 10. 2026“]. Měřitelný přínos je 0.
2. **Náklon dnes škodí přes kurz.** VN yaw ujíždí, protože VPE otáčí pole do vodorovné roviny špatnou svislicí. Do kurzu se přenese východní složka chyby × tan I ≈ 2,24. Léčba je **kurz z magnetometru s vlastní svislicí**. Potvrdily to dvě nezávislé cesty, prototyp a `heading` (§ 2).
3. **Doporučení: fázi 5 rozdělit.**
   - **5a (doporučeno):** kurz z pole s vlastní svislicí v mapperu, přepínač `imuheadingsrc=vn|field` (výchozí `vn`), vždy spolu s `b_c`. K tomu hlídač svislice VPE. Stav EKF se nemění.
   - **5b (podmíněně):** náklony a bias gyra x/y ve stavu, kurz z pole jako implicitní měření s vazbou náklon–kurz v kovarianci. To je doslovně autorovo přání „náklony v EKF spolu s chybami senzoru“. Pustí se, jen když 5a ukáže zbytek, který vysvětlí právě tahle vazba, nebo když vznikne spotřebitel náklonu (§ 7).
   - **Měření náklonu z VPE do stavu** (doslovná varianta D) se nedělá ani jako mezikrok.
4. **`lok-ekf-pitch-roll-stav` se v 5a neuzavře.** Je to odchylka od znění fáze 5 a musí ji odsouhlasit autor (§ 14).

**Ověřeno čtením kódu (25. 11. 2026):**
- `ControlLoop.cs` ř. 203–221 (`Consume`, `lastImu`) a 268–275 (doplnění `rs.Pitch/Roll`);
- `DefaultMeasurementMapper.cs` ř. 79–200 (`IMU/heading`, `VydatKurz`, `HeadingStd`, `IMU/gyro`, `GyroUseRaw`) a ř. 491–553 (`AktualizujKola`, `PridejGyro` a `JeKlid` vrací hned, když `StillRateStd` není kladné);
- grep `\.(Pitch|Roll)\b` přes `Src` mimo Analyze;
- `VirtualImu.cs` ř. 69–117;
- `VN100IMUBinary.cs` ř. 402–415 (`ToQuaternion(zxy)`, `FrdToFlu` pro gyro, zrychlení a pole);
- `FusionReplayReport.BuildFusionConfig` ř. 176–197;
- `FusionReplayReport.Chyby.cs` ř. 66–84 (varianta `SYROVE+b+k`) a 143 (hold-out podle `"IMU/heading"`);
- `ParamRegistry` (`imuheadingstd`, `imuheadinghz`, `ekfgyrobias`, `ekfstill`, `ekfcompassbias`);
- `ARBot.Analyze/Program.cs` (příkazy a volby);
- `ekf-fusion.md` ř. 931–963;
- `imu-and-frames.md` ř. 1084–1192.

**Převzato z oponentur, znovu neověřeno:** `YawPitchRoll.cs` ř. 235–240, `AsyncFusionEngine` (uzel na každé měření), `RobotStateMsg` ř. 96–151, `ARBotRuntime` ř. 1607–1613 a 2176, `MagCalSamples.cs` ř. 45/58.

## 1. Opravy proti plánu, návrhům a průzkumu

1. **„VPE tlumí rychlé klopení na 0,663, predikce z gyra přinese informaci nad ~1 Hz“ (návrh D) doložené není.**
   - Regrese v `BumpReport` běží přes celý záznam: 60 211 vzorků, z toho 95,5 % v jízdě. Číslo 1 977 patří jen ke gravitační části bloku.
   - Směrnice OLS se šumem v regresoru (vibrace gyra ~8 °/s) je stažená k nule. Při r 0,855 leží skutečná směrnice mezi 0,663 a 0,907 [S, oponent T].
   - Kritérium „směrnice stavu proti gyru 0,9–1,1“ je kruhové: rychlostní stavy táhne gyro, takže ~1 vyjde z konstrukce.
2. **Pro A/B dnešního náklonu není potřeba `RobotStateMsg` v4.** `IMUState` se nahrává celé (~100 Hz), takže náklon „posledního IMU v čase taktu“ jde offline zrekonstruovat. Verze 4 má smysl až s náklonem z fúze (5b).
3. **`IMUState.Rotation` není rotace tělo FLU → ENU.** Vzniká jako `YawPitchRoll(...).ToQuaternion(zxy)` z čísel VN a je to jen obal tří čísel. Jako rotace by prohodil roll s pitch (oponent T, potvrzuje i `BumpReport` ř. 311–316).
   - Svislice VPE se staví z čísel `YPR()`: `u_VPE = [sin p, sin r·cos p, cos r·cos p]` ve FLU. V prototypu se ve stání shoduje s akcelerometrem na 0,17° [N].
   - Návrh F (`TiltHeadingError(Quaternion …)`) se tím opravuje.
4. **Brány pole vůči klouzavému mediánu 60 s pustí zneplatněnou kalibraci.**
   - 14. 9. `170945` (železo kabelů ke kamerám): kurz z pole − GPS je +8,66 ± 34,89°, VN − GPS −15,88° (sd 13,02°). |B| p50 0,645 G (0,547–0,724), sklon pole p50 65,2°, tedy normální [N, oponent P].
   - Kurz z pole je tam **2,7× rozptýlenější než VN yaw** a klouzavý medián se k trvale změněnému poli přizpůsobí.
   - Léčba: **pevná reference |B| z kalibrace** (§ 5.4).
5. **Hlídač podle Δ = kurz z pole − VN yaw hlásí falešnou poruchu VPE, když je vadná kalibrace pole.**
   - 14. 9.: svislice VPE v pořádku (VPE − akcelerometr p50 1,29°, příspěvek náklonu |δψ| p50 2,0°), Δ přesto 15–67° v 7 z 12 minut [N, oponent P].
   - Klasifikovat se proto musí podle **δψ** (§ 6). Režim `auto` (návrh F) by na 14. 9. přepnul na horší zdroj, a proto ve specifikaci není.
6. **Výkon:**
   - Obsazenost periody p50 3,5 % (p99 13,2 %, max 17 %) [N `perf` 1. 10. `152906`] **fúzi neměří**. `EnsureValid` počítá ten, kdo přijde k zámku první, většinou vlákna kamer (30 sn/s × 2) [N kód, oponent P]. Horní mez „~28 ms na takt“ (návrh D) z toho odvodit nejde.
   - Plán (§ Výkon) píše „~150 měření/s“, ve skutečnosti jich je **~315 za sekundu** [S z N `types` 27. 9.: IMU 100, kola 91 Hz × 2 měření, GPS 10 Hz × ≤ 3, koridor].
   - Razítko ve středu okna (návrh S) by přidalo ~270 přepočtů uzlů za sekundu (+50 %) [S]. Razítkovat se proto musí **časem existujícího vzorku IMU** (§ 5.3).
7. **Mapper kola nesleduje, dokud je `ekfstill=false`.** `AktualizujKola` a `PridejGyro` hned vrací, když `StillRateStd` není kladné [N kód ř. 493, 517]. Kompenzace dynamiky si proto musí vést **vlastní** buffer kol.
8. **`VirtualImu` neodpovídá driveru:**
   - tíže jde dolů `(0, 0, −9,81)`, kdežto driver dává měrnou sílu +g nahoru;
   - pole ve světě leží podél **+X** (východ ENU), ne +Y;
   - `Rotation` má pitch = roll = 0 i při `TiltRad`;
   - `OrientationUncertainty = (šum, 0, 0)`;
   - gyro má jen osu z a chybí kinematické zrychlení [N kód ř. 69–117].

   Kurz z pole by v simulaci vyšel zrcadlově a otočený (oponent P). Simulace proto 5a neověří. Oprava je samostatné téma registru (§ 13, krok B6). Testy se staví podle konvence driveru.
9. **„Data podporují deklinaci 3,42°“ (návrhy F, V):**
   - Kurz proti GPS identifikuje jen součet deklinace, montážního yaw VN vůči podvozku a středního příspěvku železa přes zastoupené směry. Sd mezi jízdami je ~2,2°, SE průměru ~0,6° [S, oponent T].
   - D je tedy **empirická konstanta „deklinace + montáž“**, ne změřená deklinace, a zapíná se jen spolu s `b_c`.
10. **„Jádro bit po bitu shodné s dneškem“ (návrh S, T1) platí jen tehdy, když nové měření dostane razítko existujícího vzorku IMU.**
    - Měření s časem ve středu okna rozdělí interval predikce jádra. `PredictState` integruje středovou orientací a `ProcessNoise` bere θ na začátku intervalu, takže dva kroky ≠ jeden.
    - Se shodným razítkem vrací `PredictStep` při dt ≤ 0 klon a shoda je přesná (oponent T).
11. **Okno akcelerometru bez gyra (návrhy F, V) je v zatáčkách asi 3× horší než svislice podpořená gyrem.**
    - Změna kurzu z pole za 2 s − ∫gyro, robustní sd v zatáčkách: okno s kompenzací 2,3–5,6°, vlastní filtr s gyrem 0,4–1,7°, VPE 0,8–2,1° [N prototyp, 11 záznamů].
    - 5a proto počítá svislici **komplementárním filtrem v mapperu** (§ 5.2), ne samotným oknem.
12. **Samotná výměna zdroje kurzu v těžkých epizodách nestačí.**
    - Kompenzované gyro z bylo 23. 9. vedle o 0,19 °/s (`144934`) a o ~1 °/s (`145648`) [N, imu-and-frames.md].
    - Smyčka kurzu s měřením 1 Hz a σ 5° má časovou konstantu τ ≈ 44 s (s odometrií až ~75 s), ustálená chyba b·τ tedy vychází 8–14°, resp. 44–75° [S, oponent T].
    - Bias gyra z fáze 1 (RW 2·10⁻⁵ rad/s/√s) takový skok nedohoní. Proto vznikají varianty v § 5.6.
13. **Konstanta kurzu z pole skáče mezi jízdami téhož dne o 7–9°, když jízdy vedou opačným směrem.**
    - 23. 9.: `143515` −0,49° proti `144934` +6,27°. 29. 9.: `150844` −1,27° proti `151634` +7,71° [N prototyp].
    - Vysvětlit to umí zbytkové vodorovné železo 11–18 mG (CLAUDE.md, 18. 9.): 1. harmonická atan(b/B_h) = 3,2–5,1°, takže opačný směr dá rozdíl 6–10° [S, oponent T]. Tím by se vysvětlila i 1. harmonická 2,3–2,8° z prototypu.
    - `b_c` jako Gauss–Markov 4°/600 s ji po otočce minuty nedohání.
    - VN yaw nese totéž železo, jen ho VPE v častých zatáčkách průměruje s τ 28–53 s.
14. **Měřítko náklonu akcelerometru a VPE se neshoduje ani u malých náklonů.** Směrnice náklonu z gravitace proti VPE pitch je ve stání 0,819 (r 0,949) [N `bumps` 1. 10.]. Kdo má pravdu, z dat neplyne (A0-3).
15. **`ekf-fusion.md` ř. 958–959 je zastaralý:** jako spotřebitele uvádí `RobotState.ToWorldTransform()` / `ToWorldTransformWithPosition()`. Takové metody nejsou a dnešní `ToWorldTransform(LocalFrame)` náklon nepoužívá. Opravit v B5.

## 2. Co už je změřeno

### 2.1 A0-1: spotřebitel náklonu (hotovo [N], grep 25. 11.)

| místo | co dělá s náklonem |
|---|---|
| `ControlLoop.Rizeni` ř. 268–275 | zapisuje `rs.Pitch/Roll = lastImu.YPR()`, poslední došlé IMU, bez dopredikování |
| regulátory (`PathResult`, `PointRegulator`) | čtou jen `X, Y, Orientation, Velocity, OrientationVelocity` |
| `RobotState.InFrame`, `VirtualPoseError.Apply` ř. 120–121 | jen kopírují |
| `RobotState.Rotation/Transformation` | jen `RobotStateModelStateTests` |
| `RobotStateMsg` v3 | náklon nenese |
| `TelemetryColumns` ř. 460–462, `IMUDocument` ř. 169–170, `BumpReport`, `MontazReport` | `IMUState.YPR()` přímo |
| grid, projekce kamer | montáž z `Profile` |
| `WebStatus` | nic |

Hodnota zanikne v taktu, ve kterém vznikla.

### 2.2 A0-2: kurz z pole proti VN yaw po minutách (hotovo [S], 11 jízd)

**Postup:** `ARBot.Analyze heading <záznam> --nogt --bin=60`, bloky „VÝVOJ ROZPORU“ a „SYROVÉ POLE“, a přepočet po minutách:
- `e_VN = VN yaw − GPS kurz` [N];
- `e_F = e_VN + (kurz z pole − yaw) − D_s`, D_s = 3,42° [S].

**Svislice:** klouzavý průměr akcelerometru ±0,5 s, brána |a| ±2 % kolem mediánu, **bez kompenzace dynamiky**.

⚠️ Jsou to kruhové průměry nad různými množinami vzorků, tedy aproximace. Poctivé měření je A0-3.

| jízda | třída | minut | VN \|e\| p50 | VN \|e\| p90 | F \|e\| p50 | F \|e\| p90 |
|---|---|---|---|---|---|---|
| 18. 9. `154028` | zdravá | 6 | 3,32 | 3,93 | 3,45 | 3,55 |
| 25. 9. `142428` | zdravá | 10 | 1,50 | 3,76 | 1,29 | 2,53 |
| Kolo3b | zdravá | 18 | 1,49 | 3,91 | 1,37 | 3,63 |
| 27. 9. `172546` | ohřev (náklon VPE 3–9°, yaw seděl) | 4 | 2,27 | 5,31 | 1,43 | 3,77 |
| 29. 9. `150844` | vadné pole (\|B\| 0,461 G) | 7 | 6,83 | 8,31 | 5,18 | 6,62 |
| 1. 10. `152906` | FreeRun | 10 | 4,08 | 5,23 | 2,29 | 4,79 |
| 23. 9. `143515` | slabá epizoda | 9 | 6,54 | 8,17 | 3,16 | 5,33 |
| 23. 9. `144934` | extrém | 6 | 30,19 | 142,74 | 1,75 | 8,34 |
| 23. 9. `145648` | extrém | 3 | 87,47 | 147,09 | 1,49 | 11,19 |
| 29. 9. `151634` | epizoda | 7 | 8,82 | 19,30 | 4,31 | 6,85 |
| 1. 10. `144638` | epizoda (Track) | 37 | 4,83 | 21,31 | 2,67 | 5,22 |

**Co z tabulky plyne:**
- **Epizody:** minutový p90 klesne z 19–147° na 5–11° [S].
- **Zdravé jízdy** se nezhorší o víc než 0,13°.
- **Chybu pole F neodstraní:** 29. 9. `150844` zůstane −5,2°, tu má nést `b_c`.
- **Průměry přes 13 jízd** (návrh F): pole − 3,42° − GPS na epizodách −2,0 až +2,6° proti VN −5,8 až +72°. Na sedmi zdravých jízdách se pole od VN liší o −0,9 až +1,3° [N/S].

### 2.3 Prototyp s vlastní svislicí (předběžně [N], 11 záznamů, Python v `doc/skripty/faze5/`)

**Postup:**
- Mahonyho filtr s kompenzovaným gyrem, Kp 0,1 1/s (τ 10 s), Ki 0,002 1/s²;
- korekce z akcelerometru průměrovaného 0,5 s, od kterého se odečte `[v̇, v·ω_z, 0]` (v̇ z kol, vyhlazení 0,3 s);
- průměry jsou **centrované**, runtime musí být kauzální (A0-3);
- kurz z pole stejnými vzorci jako `Vn100Report.FieldHeading`, 1 Hz, bez fúze.

**Rozpětí minutových mediánů kurzu proti GPS kurzu:**

| záznam | VN yaw | pole, vlastní svislice |
|---|---|---|
| 29. 9. `151634` (epizoda) | 21,9° | 2,4° |
| 23. 9. `144934` (extrém) | 19,9° | 1,7° |
| 1. 10. `144638` (Track, epizoda) | 51,4° | 13,0° |
| 1. 10. `152906` (FreeRun) | 10,4° | 2,8° |
| 18. 9. `154028` (zdravá) | 3,6° | **4,8°** |
| 25. 9. `142428` / `144658` (zdravé) | 8,5 / 8,3° | 3,3 / 5,4° |
| Kolo3b (město) | 7,1° | **16,1°** (s vyhlazením gyrem τ 30 s 6,9°) |

**Další výsledky:**
- **Svislice:** vlastní − VPE na zdravých jízdách 0,1–0,4°. Syrové a kompenzované gyro dávají skoro totéž (p50 0,11–0,34°).
- **1. harmonická** závislá na kurzu: 2,8° (1. 10. Track) a 2,3° (Kolo3b), u VN yaw v Kolo3b 0,2°. Příčina není známá (bod 13 v § 1, krok A0-6).
- **Místní poruchy pole** jdou do kurzu z pole přímo, kdežto VPE je tlumí. Příklad: Kolo3b v minutě 0 dal kurz z pole 16,1°, VN 3,8°.
- **Brána |a| ±2–10 %** propustí 8–47 % vzorků a šum skoro nesníží. Na vodorovné zrychlení je slepá: 0,4 m/s² změní |a| o 0,08 %, nakloní svislici o 2,33° a kurz až o 5,2° [S].

### 2.4 Rozklad Δ na příspěvek náklonu a negativní kontrola (oponent P [N])

**1. 10. Track, minuty 21–25:**
- δψ = ψ_pole(svislice akcelerometru) − ψ_pole(svislice VPE) je −14,8 až −24,7°;
- Δ = pole − yaw je −10,2 až −30,2°;
- **v minutách 29–30** je δψ +20,6 / +17,0°, Δ −18,9 / −3,1° a VPE − vlastní pole −39,7 / −20,3°. V epizodě se tedy sčítá chyba svislice a zaostávání VPE za vlastním polem.

**14. 9. `170945`:** viz § 1 bod 5.

**12. 9. `125851`** (kalibrace z 11. 9.): pole − 3,42° − GPS −2,53° proti VN −2,79°, tedy neutrální.

### 2.5 Kontaminace sad

Na úrovni agregátů už panel otevřel:
- **A0-2 a návrh F:** 13 jízd 18. 9.–1. 10. včetně Kolo3b a Kolo4;
- **prototyp:** 11 záznamů;
- **oponent P:** 14. 9. `170945` a `170611` a 12. 9. `125851`.

**Nic se na nich neladilo**, ale epizody jsou všechny viděné, takže kritérium (b) v § 12.8 je **potvrzovací, ne předpovědní**.

Úplně nedotčené zůstaly jen **PreKolo, Kolo3a, Kolo3-navrat** (zdravé, Robotour 19. 9., `IMUState` v4) a **`20260912-124738`**.

### 2.6 A0-3 až A0-10 změřeno 25. 11. 2026 (`ARBot.Analyze svislice`, `ekfbench`)

Kauzální filtr podle § 5.2 (Mahony, kompenzované gyro, okno akcelerometru 0,5 s s odečtenou
dynamikou `(v̇, v·ω_z, 0)` z vlastního bufferu kol), kurz z pole podle § 5.3 (D 3,42°), brány § 5.4.
Reference = Doppler kurz GPS na přímých úsecích (`FusionReplayReport.HeadingPoints`, ≥ 0,8 m/s).
Spouštělo se **jen nad dev sadou, negativní kontrolou, přenosem kalibrace a záznamem pro znaménka**;
test sada se neotevřela. Výjimky: `20260929-151634` (test, epizoda) jednou jako zkouška běhu
s výchozími parametry, bez ladění; `20260912-124738` (čistý hold-out) podle A0-5, takže **čistým
hold-outem už není** (spec si tu odporovala).

**Vada ve specifikaci, nalezená A0-3:** brána korekce porovnávala průměr za okno s mediánem okamžitých
|f| (opraveno v § 5.2). S ní platila korekce za jízdy na 18. 9. v 11 % oken, po opravě v 75 % (bez
odečtu dynamiky 80 %). Na celé dev sadě platí korekce za jízdy ve **42–77 % oken** (27. 9. 42,2 %,
25. 9. 52,5 %, Kolo3b 54,1 %, 29. 9. 55,5 %, 18. 9. 75,4 %, 23. 9. 77,0 %; na Kp nezávisí), bez odečtu
dynamiky 58–96 %, ve stání 87–98 % (opraveno po revizi 25. 11. 2026, dřív tu stálo obecně „75–80 %“).

**A0-3, sweep Kp × Ki nad dev sadou** (N1 senzor, chyba proti Doppleru [°]: p50 / robustní sd / p90 |e|):

| jízda | VN yaw | F Kp 0,1 Ki 0,002 (spec) | **F Kp 1,0 Ki 0,01** | F Kp 0,3 Ki 0,01 | Fw (jen okno) |
|---|---|---|---|---|---|
| 18. 9. `154028` (zdravá) | −2,49 / 2,34 / 6,26 | −1,53 / 3,07 / 6,53 | −2,46 / 2,94 / 6,88 | −2,29 / 2,93 / 6,84 | −2,58 / 3,28 / 7,16 |
| 25. 9. `142428` (zdravá) | −1,50 / 2,05 / 4,55 | −1,66 / 1,44 / 3,77 | −1,27 / 1,14 / 3,55 | −1,32 / 1,28 / 3,58 | −1,09 / 2,57 / 6,08 |
| Kolo3b (město) | −0,50 / 2,48 / 4,84 | −0,26 / 3,43 / 6,38 | −0,69 / 2,78 / 5,37 | −0,74 / 3,12 / 6,46 | −0,61 / 3,65 / 7,18 |
| 27. 9. `172546` (ohřev) | −3,09 / 6,55 / 15,62 | −4,22 / 6,55 / 15,07 | −2,07 / 6,52 / 13,69 | −2,25 / 6,39 / 14,04 | −1,57 / 7,52 / 14,92 |
| 29. 9. `150844` (vadné pole) | −5,10 / 3,12 / 7,79 | −4,94 / 1,95 / 6,77 | −4,84 / 1,75 / 6,50 | −4,83 / 1,81 / 6,53 | −4,33 / 2,72 / 7,56 |
| 23. 9. `145648` (extrém) | 23,44 / 7,51 / **107,71** | 9,46 / 2,00 / 12,01 | 2,43 / 1,70 / **5,07** | 2,95 / 1,97 / 5,64 | 1,79 / 2,05 / 5,38 |

- **Epizoda:** extrém 23. 9. p90 108° → 5°. S Kp 0,05 a Ki 0,01 až 1,9°, ale Kolo3b pak 8,3° (proto ne).
- **Zdravé jízdy:** F je proti VN mírně horší ve dvou ze tří: 18. 9. sd +0,6°, p90 +0,6°; Kolo3b sd
  +0,3°, p90 +0,5°; 25. 9. lepší. Odečtení dynamiky (F proti F0) přidá 0–0,6° v p90.
- **Koše dynamiky** (p90 |e| při |v·ω| > 0,3 m/s²): 18. 9. F 6,98 proti VN 6,09, Kolo3b 6,10 proti 5,21.
- **Autokorelace** chyby F: T_d ≤ 2–5 s (VN 2–30 s), kadence 1 Hz tedy bere skoro nezávislá měření.
- **Přenos kalibrace** 12. 9. (Kp 1,0): `125851` F −2,32 / 3,55 / 6,88 proti VN −1,57 / 3,59 / 7,12
  (|p50| +0,75°), `124738` F −2,34 / 3,00 / 6,33 proti VN −2,88 / 3,00 / 6,81.
- **Dostupnost:** F vydá 87–100 % bodů VN; 25. 9. jen 87,3 % (krátká brána 10,6 %), přitom F s branami
  je tam přesnější než bez nich (p90 3,55 proti 5,03).

**A0-4, konvence a znaménka:**
- Na `20260910-170809` (otáčení s náklony ±30°) svislice z akcelerometru v klidu sedí na
  `u_VPE = [sin p, sin r·cos p, cos r·cos p]`: p50 0,02°, při |roll| ≥ 10° 3,0°, při |pitch| ≥ 10° 2,2°.
  Otočené znaménko pitch dává 11–36°, roll 65°. **Znaménko roll je tím poprvé ověřené z dat.**
  Směrnice náklon z akcelerometru ~ VPE 0,93 / 0,91 (r 0,996) při ručním náklonu, 0,995 / 0,997 na 18. 9.
- Vnesení: zrychlení otočené o 3° kolem osy těla posune kurz z pole s fází podle osy (x ~ sin yaw,
  y ~ cos yaw) ve všech případech. Amplituda proti tan I · δ (jednoparametrový fit): **0,94–1,00, kde je
  geometrie podmíněná** (osa x na Modřanech 0,99–1,00, osa y na 18. 9. 0,98); osa y na Modřanech (cesta
  ~sever–jih, cos yaw ≈ 0) 0,71–0,89, a stejně i u čistého okna bez filtru, takže to není filtr.

**A0-5, brány pole:**
- Negativní kontrola 14. 9. (`170945`, `170611`, železo kabelů): |B| p1 0,561 a 0,590 G, pevná brána
  ±10 % kolem 0,4896 G zavřená **100 % času**, kurz z pole se nevydal; hlídač jen BRÁNA, žádné VPE.
- Platné kalibrace: |B| p99 12. 9. 0,496 / 0,499 G, dev 0,501–0,521 G (18. 9., 23. 9., 27. 9., 29. 9.
  `150844`, Kolo3b), ale **25. 9. `142428` 0,601 G** (nad horní mezí 0,539; místní rušení, § 5.4);
  pevná brána zavřená 0,0–2,5 % na dev sadě, 4,8 % na `151634` (test, zkušební běh).
- Spodní okraj: p1 0,433 G (12. 9. `125851`), 0,443 G (29. 9. `150844`, p50 0,461), 0,434 G (29. 9.
  `151634`, p50 0,467) proti mezi 0,441.
- Krátká brána (3 % proti mediánu 60 s) zavírá na dev sadě 0,0–10,6 % vzorků (nejvíc 25. 9.), na 12. 9.
  5,9 / 15,1 %, na `151634` 12,0 %; sklon (5°) 0–4,4 %.
- ⚠️ Rozsahy v těchto třech odrážkách byly do revize 25. 11. 2026 složené z jiných záznamů, než
  uváděly (hlavně z 12. 9. a z test záznamu `151634`); opraveno podle výstupů `svislice/a0`.

**A0-6, harmonické:** smysl má jen jízda s plným pokrytím kurzů (Kolo3b, 8/8 sektorů): 1. harmonická
F **1,68°** proti VN 0,60°, 2. harmonická 0,31° proti 0,24°. Zbytkové železo se tedy v kurzu z pole
projeví víc než ve VN (VPE ho tlumí). Při neúplném pokrytí proložení selže (konstanta a harmonické
desítky stupňů), proto se tam neuvádí.

**A0-8, hlídač** (Kp 1,0, prahy § 6): na pěti dev jízdách bez epizody (včetně ohřevu 27. 9. a vadného
pole 29. 9.) **0 poplachů**, extrém 23. 9. poplach VPE za 30–49 s od první minuty epizody. Regrese
Δ ~ δψ za jízdy: epizoda 23. 9. `145648` směrnice 0,84, r 0,89 (při všech Kp); `151634` (Kp 0,1) 0,92,
r 0,83; jinde r −0,27 až 0,65 (27. 9. −0,17, 14. 9. `170945` −0,27; malé hodnoty). Dřívější „0,84–1,07,
r 0,89–0,95“ nebylo doložené uloženým výstupem (revize 25. 11. 2026).

**A0-9, spotřebitel náklonu pro 5b:** dynamické klopení za jízdy (|pitch − medián 2s koše|) p99
2,1–3,1° (18. 9., Kolo3b), 0,8–1,0° (25. 9.); ve 3 m **0,11–0,16 m** proti prahu 0,1 m (25. 9. 0,05 m).
Vlastní svislice a VPE se tu neliší (rozdíl ≤ 0,2°). Práh je tedy překročený na dvou ze tří jízd,
spotřebitel (kompenzace náklonu v projekci barvy do gridu) ale v kódu není a jeho přínos změřený není.

**A0-10, výkon pro 5b** (`ekfbench`, PC, Release, predikce + 1 skalární měření): n 5 44,7 µs/krok,
n 7 1,36×, n 9 2,30×, n 11 2,69×, n 13 **3,14×**; alokace 11 → 34 kB/krok (MathNet). Horní mez
specifikace ×6–11 je tedy přehnaná; na Pi to nic absolutního neříká.

**Co z A0 plyne pro rozhodnutí:**
- **5a funguje na úrovni senzoru tam, kde má:** epizody VPE se srazí na jednotky stupňů, negativní
  kontrola i hlídač drží. **Na zdravých jízdách je kurz z pole o kousek horší než VN** (sd +0,3–0,6°,
  1. harmonická +1,1°, dostupnost 87 % na 25. 9.). Kritéria (c), (g) a 1. harmonická v (c) by v dnešní
  podobě těsně neprošla; ve fúzi to může pohltit podlaha 5° a `b_c`, rozhodne až A/B (C).
- **Hybrid jako varianta pro A/B:** VN yaw normálně a kurz z pole jen při třídě VPE hlídače (podle δψ).
  Zdravé jízdy by zůstaly na kvalitě VN a epizody by se léčily. Specifikace to zamítla kvůli skokům
  a 14. 9.; podle A0 ale hlídač podle δψ na 14. 9. nehlásí VPE a s D 3,42° se F od VN v konzistentním
  stavu liší o −0,9 až +1,3° (§ 2.2), takže skok je malý. Rozhodne autor.
- **5b** má podle A0-9 a A0-10 slabší protiargumenty, než spec čekala (výkon ×3, klopení nad prahem),
  ale spotřebitel náklonu v kódu není. Spouštěč § 7 se tím nesplnil.

### 2.7 5b v kódu a A/B nad dev sadou (25. 11. 2026)

**V kódu** (vše za parametry, výchozí vypnuto; `ARBot.Common/Fusion`):
- `StateLayout`: blok `[p, r, ω_x, ω_y, b_x, b_y]` za chybovými stavy (`ekftilt=`); predikce Eulerovou
  kinematikou z § 7, rychlosti CWNA 5 rad/s²·√s, náhodná procházka náklonu 0,005 rad/√s, bias gyra
  x/y 1·10⁻⁴ rad/s/√s. ⚠️ ~~časová konstanta ~1 s jako Kp 1~~ — **neplatí** (revize 25. 11. 2026):
  rychlost sledování akcelerometru určuje hlavně CWNA (`TiltAngAccelStd`), protože i při gyru 100 Hz
  zbude na úhlu `σ²·dt²/12` ≈ 2,1·10⁻⁴ rad²/s, ~8× víc než náhodná procházka. Ustálený Kalman
  s výchozími hodnotami dává **τ ≈ 0,36 s**, tedy ~3× rychleji než Kp 1; τ ~1 s by dalo
  `TiltAngAccelStd` 0,5–1.
- Měření: `GyroRateMeasurement` (gyro x/y/z jedním uzlem; v klidu z samostatně s branou klidu
  a x/y vedle), `TiltMeasurement` (`IMU/tilt`, směr tíže z `AccelTiltWindow`, podlaha 1°, 10 Hz,
  měkká brána χ²(2)), `FieldHeadingMeasurement` (`IMU/fieldheading`, implicitní, bez náklonu ve stavu
  s komplementárním filtrem Kp 1 / Ki 0,01).
- Brány pole podle § 5.4 (`FieldWindow`), brána akcelerometru s **opravenou referencí** (medián
  průměrů za okno, § 5.2).
- `RobotStateMsg` **verze 4** (náklon, jeho σ a `TiltSource`), `ControlLoop` s `ekftilt=true` náklon
  nepřepisuje posledním IMU (stará cesta zůstává pro výchozí běh).
- Hlídač svislice VPE (`VpeTiltMonitor`, `vpewatch=`) podle § 6, řádek na stránce náhledu.
- Příprava ladění VPE: `vnvelaid=` (rychlost z kol do registru 50), `vnregs=` (snímek registrů do
  záznamu), `vnout=v6` (`VpeStatus` a `UncompAccel`, `IMUState` verze 6).
- Jedno mapování klíčů pro runtime i přehrávání (`TiltParams`).

**A/B nad dev sadou** (`ARBot.Analyze naklonab`, kurz fúze proti Doppler kurzu GPS na přímých úsecích,
p50 / robustní sd / p90 |e| [°]; M10 V0 proti záznamu p90 ≤ 0,014°):

| jízda | V0 jak jelo | V1 + bias kompasu | F+bc (5a) | **S+bc (5b)** | V1-h | **S+bc-h** |
|---|---|---|---|---|---|---|
| 18. 9. `154028` | −1,08 / 2,85 / 5,26 | −1,06 / 2,86 / 5,26 | −1,05 / 2,84 / 5,27 | −1,05 / 2,85 / 5,27 | −1,08 / 2,93 / 5,33 | −1,08 / 2,92 / 5,33 |
| 25. 9. `142428` | −0,11 / 1,27 / 2,57 | −0,01 / 1,27 / 2,58 | −0,04 / 1,26 / 2,46 | −0,04 / 1,26 / 2,48 | −0,05 / 1,38 / 3,01 | −0,12 / 1,39 / 2,83 |
| 27. 9. `172546` (ohřev) | −2,14 / 6,74 / 15,54 | −1,31 / 6,67 / 15,05 | −1,42 / 6,47 / 14,89 | −1,48 / 6,53 / 14,94 | −1,94 / 6,96 / 15,45 | −2,08 / 6,77 / 15,46 |
| 29. 9. `150844` (vadné pole) | −2,04 / 2,44 / 4,82 | 0,01 / 2,46 / 4,16 | 0,02 / 2,32 / 4,07 | 0,04 / 2,32 / 4,05 | −1,46 / 2,99 / 5,77 | −1,12 / 2,90 / 5,48 |
| Kolo3b | −0,69 / 2,50 / 4,55 | −0,80 / 2,49 / 4,51 | −0,81 / 2,49 / 4,51 | −0,79 / 2,45 / 4,47 | −0,88 / 3,14 / 5,51 | −0,72 / 2,89 / 5,09 |
| 23. 9. `145648` (extrém, n = 25) | 16,10 / 5,92 / **74,13** | 8,88 / 3,37 / 31,19 | 6,85 / 1,90 / 12,89 | 6,74 / 1,93 / **12,84** | 19,64 / 7,39 / 75,50 | 13,20 / 2,94 / **22,31** |

- **Samotný náklon ve stavu (T, kurz dál z VN yaw) kurz nemění** (rozdíl proti V0 0,00° na všech jízdách).
- **Extrém 23. 9.:** p90 74° → 12,8°; bez GPS kurzu ve fúzi 75,5° → 22,3°. ⚠️ Jen 25 bodů reference
  (krátká jízda s GPS) a epizoda byla při návrhu vidět (§ 2.5), takže je to potvrzení, ne předpověď.
- **Zdravé jízdy** se mění o ±0,2° (p90), varianty -h (bez GPS kurzu, nezávislá reference) Kolo3b
  5,51 → 5,09°, 25. 9. 3,01 → 2,83°.
- **5b proti 5a ve fúzi** skoro totéž (rozdíly ≤ 0,9°, 5b o kousek lepší v -h variantách).
- **Citlivost 5b** (náhodná procházka 0,002 / 0,02, podlaha akcelerometru 0,5° / 3°) mění p90 nejvýš o 0,3°.
  ⚠️ Náhodná procházka mění τ jen na 0,375 / 0,225 s, takže tenhle řádek pomalejší sledování
  nevyzkoušel (revize 25. 11. 2026); na to je varianta `sa` v § 2.8.
- ⚠️ Doppler kurz je ze stejného přijímače jako `GPS/heading` ve fúzi; nezávislé jsou jen varianty -h.
- ⚠️ Nic z toho neběželo na robotu; test sada (§ 12.3) se neotevřela.

### 2.8 Revize 5b a přeměření dev sady (25. 11. 2026, před test sadou)

Adversariální revize (tři čočky: matematika, zapojení, data; 21 nálezů, 19 potvrzených) před test
sadou. **Opraveno v kódu** (výchozí běh se nemění, kromě nuly do registru 50 při startu driveru):
- **Zpoždění kurzu z pole v zatáčce:** průměr pole za 0,5 s dává kurz ve středu okna, razítko je
  konec okna → při ω zaostával o ω·W/2 (0,3 rad/s → 4,3°). Ke kurzu z pole se přičítá natočení z gyra
  (`FieldWindow.PhaseLag`), v 5a, v implicitním měření 5b, v Δ hlídače i v `ARBot.Analyze svislice`.
- **Kinematika náklonu** v tělesovém tvaru `p' = −ω_y cos r + ω_z sin r`, `r' = ω_x − (ω_y sin r +
  ω_z cos r) tan p`: dřívější tvar se světovým ψ̇ a dosazeným `x[IW]` měl falešnou singularitu
  v r = ±90° (r 85° dalo p' −2,3 místo −0,017 rad/s); tan p omezený na ±80°.
- **NaN** v akcelerometru, gyru z nebo poli se do oken nezařadí (součty by zůstaly NaN natrvalo).
- **Směr tíže:** okno se svislicí nad 60° od osy z je neplatné (konvence `VirtualImu` f = (0, 0, −g)
  dávala roll 180° a zrcadlový kurz z pole); kurz z pole se nad 60° nevydá.
- **Proč se kurz z pole nevydal, jde do Trace** (svislice nenaběhla — s důvodem z brány akcelerometru,
  bez magnetometru, náklon nad 60°, blokace); 5a ho nevydá, když je svislice déle než 30 s bez korekce
  (`FieldTiltMaxAgeSec`, odhad).
- **Mise `magcal`:** kurz z pole se po dobu mise výslovně nevydává (runtime; v přehrání podle
  `MagCalMsg`). Pevná brána to nezaručovala — na `20260910-170809` propouštěla ~55 % vzorků.
- **Gyro:** 3-D `IMU/gyro` má `Value[0]` = ω_z, samotné osy x, y jsou `IMU/gyroxy` (`gyrokola` by
  jinak četl ω_x a s `--delta` spadl).
- **Hold-out** `chybyab` přes společný predikát `MeasurementSources.IsAbsoluteImuHeading`.
- **VN100:** registr 50 na nulu při každém `Configure()` a vždy před `VNWNV` (registr v RAM přežije
  pád procesu), kontrola i zápis pod zámkem; čtení registru pod zámkem přes celou transakci, `Stop()`
  zruší snímek `vnregs=`; registr 75 se čte hexadecimálně a hláška o nečitelné hodnotě jde jednou za
  pokus. `IMUState.Clone()` přenáší pole verze 6.
- **Dokumentace:** τ 5b (§ 2.7), zdůvodnění Kp (§ 5.2), čísla v § 2.6, stará Kp/Ki v § 5 a tabulce.

**Fúze nad dev sadou po opravách** (`naklonab`, p90 |e| proti Doppleru [°], v závorce před opravami):

| jízda | V0 | V1 | F+bc | S+bc | V1-h | S+bc-h |
|---|---|---|---|---|---|---|
| 18. 9. `154028` | 5,26 | 5,26 | 5,26 (5,27) | 5,26 (5,27) | 5,33 | 5,33 (5,33) |
| 25. 9. `142428` | 2,57 | 2,58 | 2,48 (2,46) | 2,49 (2,48) | 3,01 | 2,91 (2,83) |
| 27. 9. `172546` | 15,54 | 15,05 | 14,96 (14,89) | 15,01 (14,94) | 15,45 | 15,49 (15,46) |
| 29. 9. `150844` | 4,82 | 4,16 | 4,06 (4,07) | 4,09 (4,05) | 5,77 | 5,34 (5,48) |
| Kolo3b | 4,55 | 4,51 | 4,46 (4,51) | 4,43 (4,47) | 5,51 | 5,11 (5,09) |
| 23. 9. `145648` | 74,13 | 31,19 | 13,07 (12,89) | 13,02 (12,84) | 75,50 | 22,97 (22,31) |

- Opravy posunuly fúzi nejvýš o 0,7° (extrém -h), jinak o ±0,2°; závěry § 2.7 platí.
- **Rychlost sledování akcelerometru v 5b** (`TiltAngAccelStd` 1 a 0,5, tedy τ ~0,9 a ~1 s místo
  0,36 s): p90 kurzu proti výchozí hodnotě nejvýš o 0,05°. Na kurz to vliv nemá, zmrazená hodnota 5
  zůstává (rychlost sledování rozhodne až spotřebitel náklonu).

**Senzor (`svislice`, F s Kp 1 / Ki 0,01; p50 / sd / p90, v závorce před opravou):** 18. 9.
−2,41 / 3,11 / 6,90 (−2,46 / 2,94 / 6,88), 25. 9. −1,26 / 1,35 / 3,81 (−1,27 / 1,14 / 3,55), Kolo3b
−0,65 / 2,95 / 5,82 (−0,69 / 2,78 / 5,37), 27. 9. −2,26 / 6,94 / 14,91 (−2,07 / 6,52 / 13,69), 29. 9.
−4,92 / 1,98 / 6,83 (−4,84 / 1,75 / 6,50), 23. 9. 3,24 / 1,89 / 5,35 (2,43 / 1,70 / 5,07). **Korekce
zpoždění kurz z pole proti referenci ZHORŠILA** — a je to vlastnost reference, ne vada korekce:
- násobek korekce (`--lagk`) −2…2 je proti referenci nejlepší v 0 a horší symetricky na obě strany;
- s posunem reference (`--refshift`, kurz v čase t − d proti Doppleru v t) se zlepšuje **i VN yaw**,
  monotónně až do 0,6 s (18. 9. p90 6,26 → 5,92°, Kolo3b 4,84 → 4,33°, 25. 9. 4,55 → 4,38°), a kurz
  z pole s korekcí zůstává horší než bez ní i při d = 0,6 s;
- Doppler kurz na přímých úsecích je tedy vyhlazený a zpožděný kurz nad zemí. Kurz z pole bez korekce
  byl průměr za 0,5 s, takže se mu podobal víc; s korekcí je to okamžitý kurz těla jako VN yaw
  (srovnání F proti VN je tím spravedlivější). Pro fúzi je správná hodnota v čase razítka (θ jde
  z gyra 100 Hz).
- ⚠️ N1 na test sadě je proto proti F mírně přísnější než na dev sadě před opravou.

## 3. Cíl, co se nemění, očekávaný zisk

**Cíl 5a:**
- absolutní kurz z IMU, který nezdědí chybu svislice VPE;
- diagnostika, která pozná, že VN yaw je vedle, a řekne proč (svislice / pole a kalibrace / brána).

**Co se nemění (výchozí běh):**
- `imuheadingsrc=vn`, `vpewatch=false`;
- mapper vydá **bitově tentýž** proud měření;
- stav 5+N složek, `StateLayout`, `RobotStateMsg` v3, `ControlLoop` (`lastImu` zůstává);
- podlaha `imuheadingstd`, kadence `imuheadinghz`, Gauss–Markov `b_c`, `CompassBiasAlarm` i rozhodnutí O3.

**Očekávaný zisk:**

| veličina | dnes | čekání 5a | typ | měřidlo |
|---|---|---|---|---|
| senzor, epizody: minutový p90 \|kurz − GPS kurz\| | 19–147° | 5–11° | [S, A0-2] | N1 |
| senzor, zdravé jízdy: p50 | — | −0,9 až +0,13° proti VN | [S, A0-2] | N1 |
| fúze `-h`, epizody: \|p50\| | V1 (fáze 2): 29. 9. 1,38°, 23. 9. `144934` 3,61° [N, `kompasab`] | F+bc o 0,5–2° lepší, p90 −30 až −60 % | [O] | N2 |
| fúze, zdravé jízdy | — | ±0,3° | [O] | N2, N3 |
| hold-out M3 bez GPS a koridoru | — | největší zisk (kurz drží jen kompas) | [O] | N5 |
| těžké epizody (gyro z vedle 0,19–1 °/s) | — | strop 8–75° bez variant § 5.6 | [S] | N2 po variantách |
| hlídač: odliší zdravé jízdy od epizod | — | minutové \|Δ\| zdravých ≤ 5,3° proti ≥ 25° v epizodách; s δψ i při vadné kalibraci | [S, A0-2; N, 14. 9.] | N8 |
| výkon | — | beze změny, O(1) na vzorek, stejný počet měření | [S] | N11 |

Zisk ve fúzi bude menší než na senzoru:
- **V Tracku** epizodu už dnes stahuje koridor. 1. 10. `144638`: VN − GPS v minutách 1 260–1 560 s +14,6 až +36,2°, odhad − GPS jen +1,5 až +5,1° [N, `heading`].
- **Důkaz zisku stojí hlavně na FreeRun bez koridoru:** 23. 9. ×2 (`IMUState` v4), 29. 9. `151634`, 1. 10. `152906`. Na čtyřech jízdách se obecný závěr stavět nemá.

## 4. Varianty a doporučení

| | D doslovná | **F = 5a (doporučeno)** | S = 5b |
|---|---|---|---|
| stav | +φ, θ, φ̇, θ̇ | beze změny | +p, r, ω_x, ω_y, b_x, b_y; rozměr až 13 |
| měření | pitch/roll z VPE (σ YprU ⊕ podlaha), gyro x/y | kurz z pole s vlastní svislicí místo VN yaw | gyro x/y, směr tíže z akcelerometru, kurz z pole implicitně s Jakobiánem přes tan I |
| léčí epizody VPE | **ne, zdědí je** | ano | ano |
| poctivá σ kurzu z nejistoty náklonu | ne | volitelně (Fσ) | ano, z kovariance |
| `ControlLoop` bez `lastImu` | ano | ne | ano |
| uzavře `lok-ekf-pitch-roll-stav` | ano (formálně) | ne | ano |
| výpočet | Dim 9 (11 s biasy), horní mez ×4–6 [S] | O(1) na vzorek | (11/5)³ ≈ 10,6, (13/7)³ ≈ 6,4 na uzel, +~200 měření/s; horní mez [S] |
| hlavní riziko | nulový přínos, falešný dojem nezávislé svislice | magnetické poruchy bez adaptivního filtru VPE | znovu postavená VPE se stejnými pastmi; výkon na Pi neměřitelný |
| práce | 1,5–2,5 dne [O] | 4–6 dní + 1–2 dny hlídač a web [O] | 1–2 týdny [O] |

**Proč F a ne rovnou S:** S stojí na tomtéž (svislice z akcelerometru a gyra, kurz z pole). Navíc přidává jen vazbu nejistoty náklonu do nejistoty kurzu. Při kurzu 1 Hz s podlahou 5° je ta vazba malá [O]. F ji změří levně: pokud F + varianta Fσ splní kritéria, S nic nepřidá.

**Proč ne D:** gyro x/y je kompenzované odhadem biasu VPE. Ten za teplotou zaostává o 200–450 °/h, tedy 3,3–7,5 °/min [N/S, imu-and-frames.md]. Měření z VPE i z gyra proto nesou tutéž chybu VPE a nezávislá svislice v nich není.

**Mimo fázi 5:** ladění VPE (registry 35, 38, 50/51) a `UncompAccel`/`AhrsStatus` patří do `hw-vn100-vpe-ladeni`. Mohou příčinu odstranit přímo v senzoru a F pak zůstane jen pojistkou. Ověřit to jde jen na HW.

## 5. Model 5a

### 5.1 Vstupy a konvence

- **f = `IMUState.Acceleration`:** tělo FLU, měrná síla, v klidu **+g nahoru** (driver `FrdToFlu`, ř. 407). Potvrzují to data: sklon pole z `up = f/|f|` vychází +65,6° [N, `heading` 29. 9.]. ⚠️ `VirtualImu` posílá opak (§ 1 bod 8).
- **ω = `AngularVelocity`** (kompenzované VN). Varianta `AngularVelocityRaw` je jen v záznamech v5 od 24. 9.
- **m = `Magnetometer`** (kompenzované registrem 23; `MagnetometerRaw` je bitově shodné).
- **Svislice VPE z čísel `YPR()`:** `u_VPE = [sin p, sin r·cos p, cos r·cos p]`.
  - p je kladné, když nos jde nahoru; ověřeno: `θ̇_VPE ≈ −0,663·gyroY` [N `bumps`].
  - r je kladné, když pravý bok jde dolů (VN 3-2-1). **Z dat ověřené není** (sd roll ve stání 0,34°, korelace 0,651 [N `bumps`]), proto A0-4.
- **Kola:** `v = (vL + vR)/2` z `MotorStateBase` (91 Hz), ve **vlastním** bufferu nezávislém na `ekfstill`.
- **Zdroj:** jen větev `IMUState` s `HasAbsoluteHeading` (T265 se od 26. 9. nezakládá).

### 5.2 Svislice: komplementární filtr (`TiltObserver`)

- **Stav filtru** (mimo EKF, v mapperu):
  - jednotkový vektor `û` (svislice nahoru v těle, FLU);
  - odhad biasu gyra `b̂` (x, y).
- **Propagace:** svět pevný vektor v rotujícím těle, `u̇ = u × (ω − b̂)`.
- **Korekce (Mahony):**
  - chyba `e = ũ_acc × û`;
  - korigovaná rychlost `ω_c = ω − b̂ + Kp·e`;
  - integrátor `b̂ ← b̂ − Ki·e·dt`.
  - Znaménka zamkne test (statický náklon 5° zkonverguje, bias se naučí).
- **Měřená svislice:** `ũ_acc = norm(mean_W(f − a_dyn))`, **kauzálně** přes [t − W, t].
  - W = 0,5 s;
  - `a_dyn = (v̇, v·ω_z, 0)`, kde v̇ je lineární fit rychlosti kol za 0,3 s a ω_z kompenzované gyro z. V levé zatáčce (ω > 0, jízda vpřed) vychází `+Y`.
- **Korekce se provádí jen tehdy**, když:
  - | |mean f_c| − med₆₀(|mean f|) | ≤ 2 %. Reference je klouzavý medián, ne g, protože |a| je trvale o 7 % výš (`hw-vn100-akcelerometr-7pct`).
    ⚠️ **Opraveno po A0-3:** původně tu stálo med₆₀(|f|), tedy medián **okamžitých** hodnot. Vibrace za
    jízdy je nafouknou o ~σ²/(2g), asi o 2 %, takže brána pustila za jízdy jen 11 % oken a filtr ujel na
    gyru o 5–7° i na zdravé jízdě 18. 9. Reference musí být medián téže veličiny, tedy průměrů za okno;
  - |a_dyn| ≤ 1,0 m/s²;
  - pokrytí okna ≥ 80 %.

  Jinak běží jen gyro.
- **Konstanty:** ~~Kp 0,1 1/s a Ki 0,002 1/s² [O, převzato z prototypu]~~ → **návrh po A0-3: Kp 1,0 1/s,
  Ki 0,01 1/s²** [N, sweep nad dev sadou, § 2.6]. S původním Ki 0,002 bias gyra nedohoní a extrém 23. 9.
  `145648` nechá p90 12° (Kp 0,1) až 15,6° (Kp 0,05). **S Ki 0,01 je extrém lepší při NIŽŠÍM Kp**
  (Kp 0,1 3,7°, Kp 0,05 1,9° proti 5,1° při Kp 1), ale zdravé jízdy horší (Kolo3b Kp 0,1 7,9°, Kp 0,05
  8,3° proti 5,4°; těsněji i 25. 9., 27. 9., 29. 9.). **Kp 1 tedy vybraly zdravé jízdy, ne extrém**;
  chybu gyra tu rozhoduje Ki, ne Kp (do revize 25. 11. 2026 stálo „s Kp 0,1 filtr zdědí chybu gyra“,
  což platilo jen pro dvojici Kp 0,1 / Ki 0,002).
  - Sweep z prototypu [N]: při τ 2 s s kompenzací 0,8–1,7°; při τ 10–30 s kompenzace na zatáčky skoro nepůsobí; τ 30 s zvětší rozpětí minutových mediánů o 1–3°.
  - Bez integrátoru by bias 200–1 000 °/h dal ustálenou chybu náklonu b/Kp ≈ 0,55–2,8°, tedy ×2,25 v kurzu [S].
- **Inicializace** z prvního platného okna akcelerometru, b̂ = 0.
- **Reset** při skoku času vzad a při mezeře nad 0,5 s. Vzorek NaN se zahodí (táž past jako `PridejGyro`).
- **Deterministický** a bez zámku, protože ho používá jediné konzumní vlákno. Při přehrání musí být mapper **čerstvý** (lekce z golden replay testu).

### 5.3 Kurz z pole (`FieldHeading`, `FieldHeadingSource`)

Výpočet ze svislice `û` z filtru a pole `m̄` (kauzální průměr 0,5 s):

```
h   = m̄ − (m̄·û)·û                       vodorovná složka pole v těle
e_f = norm(x̂ − (x̂·û)·û),  e_l = û × e_f   vodorovné „vpřed“ a „vlevo“
α   = atan2(h·e_l, h·e_f)
θ_F = wrap(π/2 − α − D)                   matematická orientace ENU, pravý = magnetický − D
```

Je to tentýž vzorec jako `Vn100Report.FieldHeading` a `HeadingReferencesReport.Magnetometer`. Staré kopie v Analyze zůstávají (pravidlo „nemazat“), shodu hlídá test.

- **D (`imufieldoffset=`, výchozí 3,42°):** tolik dnes aplikuje VN (D_s z registru 21). S touto hodnotou je F totožné s VN, kdykoli je VPE konzistentní: pole − yaw vychází +3,49° (18. 9.) a +3,64° (25. 9.) [N]. Je to empirická konstanta „deklinace + montáž“ (§ 1 bod 9). WMM 5,3° je jen varianta. Zbytek nese `b_c`.
- **Razítko** = čas **aktuálního** vzorku IMU. Je kauzální a leží na existujícím uzlu `IMU/gyro`, takže nevznikají nové přepočty ocasu okna (§ 1 bod 6 a 10).
  ⚠️ **Hodnota se ale musí posunout na razítko** (revize 25. 11. 2026): průměr pole za okno dává kurz ve
  **středu** okna, takže při otáčení ω zaostává o ω·W/2 (0,3 rad/s → 4,3°, 0,5 rad/s → 7,2°). V kódu
  se ke kurzu z pole přičítá natočení těla od středního času vzorků do razítka z integrálu gyra z
  (`FieldWindow.PhaseLag`), tedy i v implicitním měření 5b a v Δ hlídače (δψ se tím nemění). Měřidla
  N1/N2 to nevidí: reference `HeadingPoints` bere jen přímé úseky (ω ≲ 0,09 rad/s, zbytek pod 1,2°).
  Totéž zpoždění má náklon z akcelerometru (`IMU/tilt`) při klopení; to se vědomě nekoriguje.
- **Kadence:** `VydatKurz` (`imuheadinghz`, výchozí 1 Hz) zůstává, varianta F2 se zvolí po autokorelaci z A0-3. ⚠️ Komentář u `VydatKurz` („bere se poslední vzorek, bias ≫ bílý šum“) na kurz z pole platit nemusí: šum jednoho vzorku je 7,6–11° [N, `heading`, bez kompenzace].
- **σ:** `√(σ_vlastní² + podlaha²)`, podlaha je `imuheadingstd` (5°) a σ_vlastní = 0,3° [O, šum magnetometru]. Ve V1 má tedy kurz z pole **stejnou váhu jako dnešní VN yaw**, A/B tak měří jen zdroj. Varianta Fσ: `σ_vlastní² = (tan I·σ_u,E)² + 0,3²`, kde σ_u,E je rozptyl východní složky svislice za posledních 5 s.
- **Brána** jako dnes (`CompassHeadingGate`, výchozí žádná).
- **Měření:** `HeadingMeasurement(θ_F, σ, t, "IMU/fieldheading", layout.CompassBias)`.
- **Zdroj se pojmenuje nově**, aby se dal rozlišit v `MeasurementDiagMsg` a v telemetrii. Hold-outy v Analyze přejdou na jediný predikát `MeasurementSources.IsAbsoluteImuHeading(source)` v Common (od revize 25. 11. 2026 v kódu; GPS kurz a koridor si rozbory vyřazují zvlášť) (`Chyby.cs` ř. 143, filtr mrtvého odhadu ve `FusionReplayReport.cs` ~ř. 1224). Test hlídá, že hold-out vyřadí všechny absolutní zdroje kurzu. ⚠️ Filtr `measdiag=` je podřetězcový, takže „heading“ chytí `IMU/heading`, `GPS/heading` i `IMU/fieldheading`.

### 5.4 Brány pole (jinak se kurz z pole nevydá a důvod jde do `Trace` přes `PoruchaHlasic`)

1. **Pevná reference:** | |m̄| − B_ref | ≤ 10 %.
   - `B_ref` = `imufieldbref=` [G], výchozí 0,4896 G (registr 21, `vnprobe` 12. 9.).
   - Podklad: s platnou kalibrací |B| p50 0,461–0,506 G (12. 9., 18. 9.–Kolo4), 14. 9. minimum 0,547 G (+11,7 %) [N].
   - Okraj nahoře je jen ~1,7 %, proto A0-5 měří rozdělení po vzorcích, ne jen p50.
   - Po nové kalibraci (díly z PLA) se `B_ref` přepíše.
2. **Krátká porucha:** | |m̄| − med₆₀(|m|) | ≤ 3 % (lokální rušení, |B| až 0,94–0,98 G 25. 9. a 1. 10. [N]).
3. **Sklon pole** proti mediánu za 60 s se svislicí z filtru, ±5°. Sklon je vázaný na místo (Hviezdoslavova −3°), proto pevná reference ne.
4. **`mission=magcal`:** registr 23 je vymazaný do RAM, takže pole je nezkompenzované a kurz z pole se nevydává. Měření by měnilo `b_c` i ve stání, protože zmrazená je jen predikce (`CompassBiasDecay`). Mechanismus rozhodne implementace (mapper reaguje na fázi sběru z `MagCalMsg`), test je povinný.

Během brány drží kurz gyro. **Na VN yaw se nepřepíná:** má jinou konstantu a vznikly by skoky.

### 5.5 Výlučnost zdrojů a `b_c`

- **Zdroj je vždy jen jeden** (VN yaw, nebo pole). Oba stojí na témž magnetometru, takže by filtr informaci započítal dvakrát.
- **`b_c` se váže na aktivní zdroj** (tentýž `layout.CompassBias`).
- **`imuheadingsrc=field` se zapíná jen spolu s `ekfcompassbias=true`.** Jiná kombinace se nezakazuje, jen ji `Trace` při startu ohlásí. Kombinace bez `b_c` je platná varianta A/B.
- **S polem se mění význam `b_c`:** nese chybu pole a montáže, ne chybu VPE. Musí se přeměřit:
  - `kompasab` V1 proti F+bc;
  - M8 (`--jenm8`);
  - práh `CompassBiasAlarm` (15°);
  - podlaha a kadence (fáze 2b);
  - `assocreplay` s podlahou kurzu `assocfloorhdg` (5°).

### 5.6 Gyro z v těžkých epizodách (jen varianty A/B, ve V1 nic)

- **G-σ (`VpeGyroStd`, pole `FusionConfig`):** když vlastní detektor mapperu (§ 6) hlásí poruchu VPE, dostane `IMU/gyro` σ = 0,2 rad/s. Časová konstanta smyčky kurzu tím klesne zhruba na 4–5 s, takže zbytek při 0,19 °/s je ~0,8° [S]. Cena: v poruše drží kurz kompas, tedy včetně šumu kurzu z pole.
- **G-raw:** `GyroUseRaw` + `ekfgyrobias`. Existuje jako `SYROVE+b+k` v `chybyab`, sweep RW biasu {2·10⁻⁵; 1·10⁻⁴; 3·10⁻⁴}. Syrové gyro z má offset −3 457 °/h při 51 °C a ~−115 °/h/°C [N], takže RW 2·10⁻⁵ (~78 °/h za 6 min [S]) teplotu nedohoní. Teplotní člen je až samostatný krok.
- **G-hz:** v poruše VPE vyšší kadence kurzu z pole (5 Hz). τ smyčky ~20 s, zbytek ~3,8° při 0,19 °/s [S]. Platí jen tehdy, když A0-3 ukáže krátkou autokorelaci.

### 5.7 Co 5a nedělá a proč

- **Bias akcelerometru x/y** se od náklonu montáže oddělit nedá. Z proložení koule je ≤ 0,015 m/s², tedy ≤ 0,2° v kurzu [N/S].
- **Bias z** (+0,264 m/s²) dává ≤ 0,22° při p99 náklonu 8,3° [S].
- **Izotropní měřítko** (+7 %) na směr nepůsobí. ⚠️ Měřítko po osách nebo nesouosost triád ale působí (§ 1 bod 14).
- **Rameno IMU** z dat identifikované není (rx −0,26 až +0,23 m, nekonzistentní znaménka [N prototyp]). Při 0,2 m a 0,5 rad/s dává ~0,65° kurzu [S]. Změřit metrem při přestavbě dílů z PLA a zapsat do `Profile`.
- **1. harmonická železa** se jako stav neodhaduje. Pokud A0-6 potvrdí, že rozhoduje, je to samostatné rozšíření `b_c` (cos/sin kurzu) nebo nová kalibrace po přestavbě.

## 6. Hlídač svislice VPE (`VpeTiltDetector`, `VpeTiltMonitor`)

**Veličiny jednou za sekundu** (vlastní instance `TiltObserver` nad týmž proudem IMU a kol):
- chyba svislice VPE proti filtru: celková, východní a severní složka [°];
- `δψ = wrap(ψ_pole(m̄, û_filtr) − ψ_pole(m̄, u_VPE))`: příspěvek chyby svislice do kurzu (≈ východní složka × tan I);
- `Δ = wrap(θ_F − VN yaw)`: rozpor kurzu z pole a VN;
- |B|, sklon pole a stav bran z § 5.4.

**Třídy:**

| třída | podmínka (výchozí prahy [O], zmrazí se na dev v A0-8) |
|---|---|
| OK | jinak |
| **VPE** | medián \|δψ\| za 60 s > 6° po dobu 30 s; konec < 3° po 60 s |
| **POLE** (kalibrace, železo, VPE zaostává za vlastním polem) | medián \|Δ\| za 60 s > 8° po dobu 60 s a třída VPE neplatí |
| **BRÁNA** | pevná brána \|B\| zavřená > 10 s |

**Podklad prahů:**
- 1. 10. Track, zdravá část: minutové |δψ| 0,4–2,7°, v epizodě 5–25° [N, rozklad];
- 14. 9.: |δψ| p50 2,0°, max minuty 2,3° [N];
- A0-2: zdravé minutové |Δ| ≤ 5,3°, slabá epizoda 7,6° [S].

Slabou epizodu práh 8° na Δ nezachytí. Proto je primární δψ.

⚠️ **Celkový náklon hlídačem není:** 27. 9. byly minutové mediány náklonu 3–9° a yaw přitom seděl na pole (imu-and-frames.md, 14. 10.).

**Implementace:**
- samostatný `MessageProcessor` podle vzoru `WheelSlipMonitor` (`Process`, `Read(now)`, fronta `DropOldest 1024`), ne `ControlLoop.Consume` (jiné vlákno, sdílený stav);
- filtruje `HasAbsoluteHeading` a `Name`;
- funguje i při `imuheadingsrc=vn`, tedy plní i „živý ukazatel“, který `hw-vn100-vpe-ladeni` požaduje pro pokusy ve VPE;
- výstupy:
  - hlášky do `Trace` přes `PoruchaHlasic`;
  - `VpeTiltMsg` v1 jednou za sekundu, do streamu i do záznamu;
  - řádek na stránce náhledu: „VPE: svislice vedle o N° → VN kurz až o M°“ / „VN kurz ≠ pole o M° (pole nebo kalibrace)“ / „kurz z pole vypnut: |B| X G mimo kalibraci“;
- zapne ho `vpewatch=`, výchozí false až do zmrazení prahů v C. Je to jen diagnostika, fúzi nemění, takže zapnutí rozhodne autor.

## 7. Model 5b (jen podmíněně)

**Spouštěč (aspoň jeden):**
- (i) 5a projde (a)–(c) z § 12.8, ale v dynamických koších zůstane p90 kurzu z pole > VN + 1°, nebo N7 ukáže σ kurzu z pole přehnaně sebejistou při velké nejistotě svislice. Obojí vysvětlí jen vazba náklon–kurz v kovarianci;
- (ii) vznikne spotřebitel náklonu: A0-9 dá výškovou chybu z dynamického klopení ve 3 m p99 > 0,1 m;
- (iii) autor výslovně chce formálně uzavřít `lok-ekf-pitch-roll-stav`.

**Stav:** za chybovými stavy `[p, r, ω_x, ω_y, b_x, b_y]`, konvence VN (§ 5.1). `StateLayout` dostane `TiltPitch`, `TiltRoll`, `TiltRateX`, `TiltRateY`, `GyroBiasX`, `GyroBiasY` (−1 = není) a `HasTilt`. `ErrorStates()` vrací jen biasy x/y. Zapíná ho `ekftilt=` (výchozí false).

**Predikce** (ověřena dvěma nezávislými odvozeními, návrh S a oponent T):

```
ṗ = −ω_y / cos r + ψ̇ · cos p · tan r
ṙ =  ω_x − ψ̇ · sin p                 ψ̇ ≈ x[IW] (rychlost osy z těla; rozdíl cos p·cos r < 2,1 % při p99 8,3°)
ω_x, ω_y: CWNA, TiltAngAccelStd 5 rad/s²·√s [O]     b_x, b_y: RW 1·10⁻⁴ rad/s/√s [O], sweep ×{0,3; 3}
```

- V jakobiánu F je `∂(p, r)/∂ω` = 0. Je to vědomé přiblížení (vazba ~ sin p ≈ 0,03). Varianta s `ekfheadingsrc=vn` má díky tomu jádro bitově shodné s dneškem.
- U p mimo ±60° se měření přeskočí.
- Vazba přes ψ̇ je nutná: při 1 rad/s a náklonu 4° dělá 4 °/s [S].

**Měření:**
- **Gyro x/y** v uzlu `IMU/gyro` jako **jedno 3-D měření**, ne +200 uzlů za sekundu. σ 0,02 rad/s, index biasu x/y.
- **Směr tíže** `IMU/tilt` (2-D, p a r z f_c):
  - 10 Hz, razítko existujícího vzorku IMU;
  - σ = rozptyl v okně ⊕ podlaha 0,5°;
  - Soft χ²(2);
  - ⚠️ nezávislost oken ověří autokorelace proti nezávislé referenci (A0-3). Už při 0,05 s je průměr horší než bílý šum (7,5° proti 6,7° [N/S]).
- **`IMU/fieldheading` implicitně:**
  - `h(x) = θ + D + b_c + [ψ_pole(m, p₀, r₀) − ψ_pole(m, x_p, x_r)]`;
  - ∂h/∂(p, r) z centrální diference **zabalené** do ±π (bez zabalení vyjde u kurzu 180° hodnota 31 414 místo 0 [S]);
  - velikost tan I ≈ 2,246 pro východní složku, 0 pro severní [S].

**Výstupy:**
- `RobotState.Pitch/Roll/PitchStd/RollStd` z `x`;
- `RobotStateMsg` **v4**: `TiltSource` (None / LastImu / Fusion), Roll, Pitch a jejich σ; v1–v3 se čtou jako None;
- telemetrie „náklon z EKF“, „σ náklonu“ a „bias gyra x/y [°/h]“.

**Výkon (podmínka zapnutí):**
- **PerfMsg:** nejdřív do něj přidat čítač uzlů spočtených v `EnsureValid` včetně přepočtů, čas `EnsureValid` a čekání na zámek (§ 1 bod 6).
- **Mikrobenchmark** `Ekf.PredictStep + UpdateStep` pro n = 5/7/9/11/13 v Release x64 a později na Pi.
- **Alokace MathNet** na uzel vzrostou z ~1,6 kB (n = 5) na ~11 kB (n = 13) [S].
- **Horní mez:** při max. obsazenosti 17 % [N] a ×10–18 [S] by perioda přetekla, kdyby celý takt byla fúze. Podíl fúze na taktu změřený není.

**Doslovná varianta D** (měření pitch/roll z VPE) se ani tady nepoužije.

## 8. `ControlLoop` a `lastImu`

- **5a:** beze změny. `lok-ekf-pitch-roll-stav` zůstává otevřené a v registru přibude „spotřebitel neexistuje (grep 25. 11. 2026)“ s odkazem na nové téma.
- **Rozhodnutí autora** (§ 14, R2):
  - (a) nechat, jak je, a navázat na 5b;
  - (b) doplnění náklonu v `Rizeni` zrušit (spotřebitel není) a téma uzavřít jako „vyřešeno odstraněním“;
  - (c) 5b.
- **5b:**
  - `if (engine.Model.Layout.HasTilt)` náklon zůstane z fúze, jinak se použije stará cesta přes `lastImu` beze změny;
  - `TiltSource` ve zprávě odliší obě cesty v A/B;
  - `Consume(IMUState)` a `lastImu` zůstanou, dokud A/B a testy novou cestu nepotvrdí. Odstranění je samostatný krok na pokyn autora (pravidlo „nemazat starou implementaci“).

## 9. Výstupy (5a)

**`VpeTiltMsg` v1**, 1 Hz, s nahráváním, zapsaná v `MessageCatalog`. Nese:
- `T`;
- `TiltErrDeg`, `EastErrDeg`, `NorthErrDeg`, `DpsiDeg`;
- `FieldHeadingDeg` a `DeltaDeg` (θ_F − VN yaw);
- `BNormG`, `DipDeg`;
- `Gate` (důvod), `State` (OK / VPE / POLE / BRÁNA);
- `DynAccX`, `DynAccY`;
- `FilterBiasX`, `FilterBiasY` [°/h].

**Telemetrie** (`TelemetryColumns`): kurz z pole [°], pole − VN yaw [°], δψ [°], svislice VPE − filtr [°], stav hlídače.

**Web:** jen řádek hlídače (§ 6). Náklon sám na stránku nepatří, nemá tam spotřebitele.

**Trace při startu:** jeden řádek, například „Fuze: kurz z pole se svislici z akcelerometru ANO (offset 3,42 deg, brana |B| 0,4896 G ±10 %, Kp 1, Ki 0,01)“, nebo „NE (VN yaw)“.

**Beze změny:** `MeasurementDiagMsg` (nové jméno zdroje je v něm vidět) a `RobotStateMsg` v3.

## 10. Parametry a profil

| pole `FusionConfig` | výchozí | klíč | původ |
|---|---|---|---|
| `CompassHeadingSource` {Vn, Field} | Vn | **`imuheadingsrc=`** (`vn`\|`field`) | § 5.3 |
| `FieldHeadingOffsetRad` | 3,42° | **`imufieldoffset=`** [°] | D_s z registru 21 (§ 5.3) |
| `FieldBRefG` | 0,4896 | **`imufieldbref=`** [G] | registr 21; po nové kalibraci přepsat |
| `FieldBRefTol` | 0,10 | — | § 5.4 |
| `FieldBShortTol` | 0,03 | — | § 5.4 |
| `FieldDipTolRad` | 5° | — | § 5.4 |
| `FieldAccGate` | 0,02 | — | § 5.2 |
| `FieldDynAccMax` [m/s²] | 1,0 | — | § 5.2 |
| `FieldTiltKp` [1/s] | 1,0 | — | sweep A0-3 (§ 2.6) |
| `FieldTiltKi` [1/s²] | 0,01 | — | sweep A0-3 (§ 2.6) |
| `FieldTiltMaxAgeSec` [s] | 30 | — | revize 5b (odhad) |
| `FieldAccWindowSec` | 0,5 | — | prototyp |
| `FieldWheelWindowSec` | 0,3 | — | prototyp |
| `FieldDynComp` | true | — | jen A/B (F0) |
| `FieldTiltUseRawGyro` | false | — | jen A/B |
| `FieldHeadingTiltStd` | false | — | jen A/B (Fσ) |
| `VpeGyroStd` [rad/s] | 0 (beze změny) | — | jen A/B (G-σ) |
| hlídač (prahy z § 6) | vypnuto | **`vpewatch=`** | § 6 |

**Validace a závislosti:**
- `Validate`: tolerance > 0, Kp > 0, Ki ≥ 0, B_ref > 0.
- **Podlaha a kadence** se sdílí s `imuheadingstd` a `imuheadinghz`.
- **Klíče:** čtyři nové s XML dokumentací v `ParamRegistry` (sekce fúze), `doc/configuration.md` (počet klíčů +4). Ostatní pole se ladí volbami `naklonab`, stejně jako ve fázi 2.

**Jedno mapování konfigurace:**
- Do Common přibude funkce, která z mapy klíčů složí `FusionConfig`. Volá ji `ARBotRuntime.ApplyErrorStateParams` i `FusionReplayReport.BuildFusionConfig`.
- Test ověří, že stejná mapa klíčů dá v obou stejnou konfiguraci.
- Dnes jsou to dvě ručně kopírované funkce. Klíč zapomenutý v jedné z nich by v A/B přes `--set=` tiše nic neudělal (oponent P).
- **Chybějící klíč = staré chování** (záznam bez klíče jel s VN yaw).

**Profily:**
- Do zapnutí výchozí hodnoty se **nové klíče nezapisují do `pi-provoz.cfg`**. Neznámý klíč při startu znamená návratový kód 2. Po návratu ke starší binárce (stínová kopie) by služba po pěti startech skončila v `start-limit-hit` (CLAUDE.md).
- Zkušební jízda půjde přes příkazovou řádku. Nasazuje se nejdřív binárka, potom profil.

## 11. Implementace a testy (5a)

**Nové soubory** (komentáře bez diakritiky, XML na celé veřejné rozhraní kvůli ratchetu CS1591):

| soubor | obsah |
|---|---|
| `ARBot.Common/Fusion/TiltObserver.cs` | komplementární filtr § 5.2 |
| `ARBot.Common/Fusion/FieldHeading.cs` | statické `UpFromYpr(p, r)`, `MagneticOrientation(m, up)`, `Dip(m, up)`, `TiltHeadingError(m, upA, upB)` |
| `ARBot.Common/Fusion/FieldHeadingSource.cs` | okna, buffer kol, brány, výstup odečtu s důvodem |
| `ARBot.Common/Fusion/MeasurementSources.cs` | predikáty třídy zdroje (absolutní kurz, rychlost otáčení, GPS…) |
| `ARBot.Common/Diagnostics/VpeTiltDetector.cs` | čistá logika tříd a hystereze |
| `ARBot.Common/Diagnostics/VpeTiltMonitor.cs` | `MessageProcessor` |
| `ARBot.Common/Logs/VpeTiltMsg.cs` | zpráva v1 |
| `ARBot.Analyze/SvisliceReport.cs` | příkaz `svislice` (A0-3 až A0-8) |
| `ARBot.Analyze/FusionReplayReport.Naklon.cs` | příkazy `naklonab` a `naklonsouhrn` |

**Úpravy:**
- `DefaultMeasurementMapper` (větev `IMUState` s absolutním kurzem a větev odometrie do bufferu kol);
- `FusionConfig`, `ParamRegistry`, `ARBotRuntime` (parametry, Trace, zapojení monitoru vedle `WheelSlipMonitor`);
- `TelemetryColumns`, `WebStatus`, `MessageCatalog`;
- `FusionReplayReport.BuildFusionConfig`: přechod na sdílené mapování;
- hold-out filtry v Analyze: přechod na predikát;
- `Program.cs`: nápověda;
- `DiagnostikaPoruchTests`: rozšířit výčet o nové soubory.

**Testy** (`ARBot.Common.Tests`, bez XML u metod, hlavička třídy s id tématu):
1. `MeasurementMapperTests`:
   - výchozí `vn` vydá na zaznamenaném úryvku **tentýž** proud měření (počet, hodnota, σ, čas, `BiasIndex`, `Source`);
   - `field` vydá `IMU/fieldheading` s indexem `b_c` a škrcením 1 Hz;
   - bez `Magnetometer` nebo `Acceleration` se nevydá nic a jde to do Trace;
   - dvě čerstvé instance dají shodný výstup.
2. `TiltObserverTests`:
   - statický náklon 5° a 10° v osmi směrech zkonverguje pod 0,05°;
   - bias gyra x/y 1 000 °/h se naučí;
   - zatáčka (1,5 m/s, 0,3 rad/s): s kompenzací < 0,1°, bez ní 2,6° ± 0,1;
   - rozjezd 0,4 m/s²: s kompenzací < 0,05°, bez ní 2,33°;
   - skok času vzad, mezera, NaN;
   - vstup se staví **podle driveru** (FRD → FLU, f.Z = +g).
3. `FieldHeadingTests`:
   - pole se sklonem 66° pro kurzy 0–330° a náklony ±20°: chyba < 0,05°;
   - svislice vychýlená o δ na východ posune kurz o tan I·δ ± 2 %, na sever o < 0,1·tan I·δ;
   - vektor tíže dolů (konvence `VirtualImu`) se odmítne s důvodem, nezrcadlí se;
   - shoda s `Vn100Report.FieldHeading`;
   - `UpFromYpr` se pro čísla VN ve stání shoduje s akcelerometrem (fixtura ze záznamu).
4. `FieldHeadingSourceTests`:
   - pevná brána |B| ±10 % (14. 9. jako fixtura), krátká brána, sklon;
   - fáze `magcal` měření nevydá.
5. `VpeTiltDetectorTests`:
   - hystereze a třídy VPE, POLE a BRÁNA;
   - severní chyba 9° bez poplachu VPE;
   - Δ 30° při δψ 1° dá třídu POLE, ne VPE;
   - reset po skoku času, škrcení hlášek.
6. Konfigurace:
   - sdílené mapování dá v runtime i v Analyze tutéž `FusionConfig`;
   - klíče mají ve výchozím stavu staré chování a popis;
   - neplatná hodnota je chyba při startu.
7. Predikát: hold-out vyřadí `IMU/heading` i `IMU/fieldheading`.
8. Engine: s vnucenou poruchou VPE (svislice 15°, akcelerometr vodorovně) sleduje θ kurz z pole, kdežto V0 ujede.
9. **Golden replay** zůstává beze změny (výchozí konfigurace).

## 12. Validace (jen přehráním záznamů)

### 12.1 Zásady

1. **Vynechání zdroje:** reference nevstupuje do porovnávaných variant. `-h` znamená bez `GPS/heading` a `GPS/speed`, `-nc` bez koridoru.
2. **Dvě úrovně:**
   - senzor: θ_F a VN yaw proti referencím, bez fúze, nezávislost je daná konstrukcí;
   - fúze.
3. **Párové rozdíly nad týmiž daty:** F proti V0 a **F+bc proti V1**. `b_c` už epizody tlumí, takže F musí přidat i nad ním.
4. **Vnesení se známou odpovědí** (§ 12.5).
5. **Třídy jízd zmrazené předem** podle kritéria nezávislého na GPS: minutový medián |svislice VPE − filtr| > 5° = epizoda.
6. **Předregistrace:** autor zmrazí parametry (Kp, Ki, W, brány, D, prahy hlídače) po dev sadě, test sada se pustí jednou. Kvůli § 2.5 je test epizod potvrzovací.
7. **Stratifikace podle stavu kalibrace:**
   - 12. 9. (kalibrace z 11. 9.);
   - 18.–27. 9. (|B| 0,484–0,506);
   - 29. 9.–1. 10. (po horkém autě, |B| 0,461–0,469, montáž se pohnula);
   - 14. 9. (železo kabelů).

   Epizody 29. 9. a 1. 10. se kryjí se změnou pole.

### 12.2 Reference

| ref. | měří | nezávislá | slabina |
|---|---|---|---|
| R_D Doppler (≥ 0,8 m/s, přímočaře, `HeadingPoints`) | kurz | senzor vždy, fúze jen `-h` | korelovaný šum σ 2,2°, τ ~10 s (1. 10. [N]) |
| R_K kurz koridoru (`RoadCorridorMsg`) | kurz vůči mapě | `-nc` | posun −0,6 až +3,3° na jízdu [N 24. 11.]; v párovém rozdílu se odečte |
| R_ω Δθ − ∫gyro za 2, 10 a 30 s | krátkodobý šum zdroje, konzistence v zatáčkách | vždy | bias gyra ≤ 0,5° za 30 s [S] |
| M6 klid ≥ 60 s | kurz se nemění | vždy | málo oken |
| M3 hold-out 60 s bez GPS a koridoru | samotný zdroj kurzu | vždy | — |
| R1 směr posunu GPS polohy | kurz | slabě | kontaminovaná; jen pro návaznost na fázi 2 |

### 12.3 Sady

| sada | záznamy |
|---|---|
| **dev** | `20260918-154028`, `20260925-142428`, `20260927-172546` (ohřev), `20260929-150844` (vadné pole), Kolo3b, `20260923-145648` (extrém) |
| **test**, epizody | `20260923-143515`, `20260923-144934`, `20260929-151634`, `20261001-144638` (fúzní metriky bez ±60 s kolem skoku enkodérů v 15:15:41) |
| **test**, zdravé | `20261001-152906`, `20260925-144658`, Kolo4 |
| **test**, čistý hold-out | PreKolo, Kolo3a, Kolo3-navrat, `20260912-124738` (jiná kalibrace) |
| **negativní kontrola** | `20260914-170945`, `20260914-170611` |
| **přenos kalibrace** | `20260912-124738`, `20260912-125851` |
| **znaménka a rámec** | `20260910-170809` (magcal, náklony rukou ±30°; jen náklon, kurz z pole tam neplatí, protože registr 23 je vymazaný) |
| **nepoužívat** | `20260918-155329`, `Robotour2026/Kolo2` |

### 12.4 Varianty (`naklonab`)

- **Základ:** V0 (jak jelo, kontrola M10), V0-h, V0-nc; V1 = V0 + `ekfcompassbias`.
- **5a:** F, F-h, F-nc; **F+bc**, F+bc-h, F+bc-nc.
- **Citlivost (jen dev):**
  - Fw: okno akcelerometru bez gyra, varianta návrhů F a V;
  - F0: bez kompenzace dynamiky, negativní kontrola;
  - FD5: D = 5,3°;
  - FKp: Kp {0,05; 0,3};
  - Fklz: jen klouzavá brána;
  - Fσ;
  - F2: vyšší kadence po A0-3;
  - Fraw: syrové gyro x/y.
- **Gyro z:** F+bc+G-σ, F+bc+G-raw, F+bc+G-hz (§ 5.6).
- **Informativně:** `vncorr` = VN yaw + δψ (bez stavu, jen mapper). Tlumené dotahování VPE k vlastnímu poli (τ ~43 s) ho v přechodech kazí, příklad 29. 9. min 6: VN 28,2° proti pole/VPE 15,4° [N prototyp].
- **5b** (jen po spouštěči): S, S+bc, obě s `-h` a `-nc`.

### 12.5 Vnesení se známou odpovědí

Háček `measTransform` / `imuTransform` v `RunVariant`, ve větvi `IMUState` před mapperem.

| vzor | tvar | správná odpověď |
|---|---|---|
| V-a rámec | `Acceleration` otočit o 3° kolem osy X, resp. Y těla | θ_F se posune o tan I·δ_E ± 10 % (podle kurzu), jinak stop |
| V-b epizoda | do pitch z YPR rampa 0 → 15° za 120 s, do VN yaw odpovídající tan I·δ_E | V0 ujede, F ne, hlídač VPE do 60 s |
| V-c nemodelované zrychlení | `Acceleration.Y` + 0,3 m/s² na 30 s za přímé jízdy | přenos do kurzu ≤ tan I·atan(0,3/9,81) = 3,9° [S], utlumený podle Kp; měří odolnost proti prokluzu a rameni |
| V-d místní porucha | \|m\| × 1,3 na 60 s | krátká brána, nic nevydáno, Trace |
| V-e zneplatněná kalibrace | \|m\| × 1,3 od startu | pevná brána, hlídač BRÁNA, kurz drží gyro |

### 12.6 Metriky (strojové řádky `N1|…`)

- **N1 senzor** (e = θ_zdroj − R_D):
  - minutové mediány (minuta s ≥ 30 s jízdy), |p50|, robustní sd = (p84 − p16)/2, p90 |e|;
  - koše |v·ω| < 0,1 / 0,1–0,3 / > 0,3 m/s², zvlášť |v̇| > 0,2 m/s²;
  - 1. a 2. harmonická podle kurzu;
  - podíl vydaných odečtů a délky mezer.
- **N2:** fúze `-h` proti R_D.
- **N3:** fúze `-nc` proti R_K.
- **N4:** R1, informativně.
- **N5:** M6 a M3.
- **N6:** R_ω a bias filtru proti oknům klidu.
- **N7:** NIS `IMU/fieldheading`, sd(z) a `b_c` jako ve fázi 2.
- **N8:** hlídač po minutách (třída, zpoždění od začátku epizody podle § 12.1 bod 5) a `CompassBiasAlarm`.
- **N9:** koridor (přijato, `AmbiguousEdge`, přiřazení).
- **N10:** M10 a bitová shoda.
- **N11:** doba přehrání.

### 12.7 Statistika

- Jednotkou je jízda.
- Blokový bootstrap s bloky 120 s, 1 000 opakování, 90% CI párového rozdílu.
- Bias kompasu má τ ~600 s, proto se hlásí i n_eff.
- Když CI přesahuje práh, výsledek je „nerozlišeno“.

### 12.8 Kritéria přijetí — SCHVÁLENA autorem 25. 11. 2026 před spuštěním test sady

**Zmrazené parametry** (schváleno autorem 25. 11. 2026 spolu s kritérii; dál se pro test sadu nemění):
- kurz z pole: D = 3,42° (`imufieldoffset`), pevná brána |B| 0,4896 G ±10 % (`imufieldbref`), krátká
  brána 3 % proti mediánu 60 s, sklon pole ±5°, okno akcelerometru i magnetometru 0,5 s, brána
  akcelerometru 2 % proti mediánu **průměrů** za okno, |a_dyn| ≤ 1 m/s², σ kurzu z pole 0,3° ⊕ podlaha
  `imuheadingstd` 5°, kadence `imuheadinghz` 1 Hz;
- 5a (bez náklonu ve stavu): komplementární filtr Kp 1,0 1/s, Ki 0,01 1/s²;
- 5b (`ekftilt=true`): náhodná procházka náklonu 0,005 rad/√s, CWNA rychlostí 5 rad/s²·√s, bias gyra
  x/y 1·10⁻⁴ rad/s/√s, σ gyra x/y 0,02 rad/s, podlaha `IMU/tilt` 1°, 10 Hz, měkká brána χ²(2) 13,82;
- hlídač: VPE nad 6° (median |δψ| 60 s) 30 s, konec pod 3° 60 s; POLE nad 8° 60 s; BRÁNA 10 s;
- bias kompasu jako ve fázi 2 (4° / 600 s, ve stání zmrazený).

**Co z kritérií měřidla umí** (zbytek se dopočte nad týmiž během později, parametry se nemění):
N1 senzor a dostupnost (`svislice`), N2 fúze proti Doppleru i ve variantách -h (`naklonab`), N8 hlídač
(`svislice`), M10 (`naklonab`), negativní kontrola a citlivost. **Zatím neměří:** N3 (reference
z koridoru R_K), M6 a M3 (klid a hold-out), (j) statistika koridoru, (l) doba přehrání a blokový
bootstrap CI.

**Původní znění návrhu (beze změny):**

- **(a) Měřidlo:**
  - M10 V0 proti `RobotStateMsg` p90 ≤ 0,014° kurzu a ≤ 0,01 m polohy;
  - `imuheadingsrc=vn` je bitově shodné (test);
  - dva běhy dají shodný výsledek.
- **(b) Epizody** (4 test jízdy):
  - N1: F |p50| ≤ max(1,5°; 0,5·VN) a p90 ≤ 0,5·VN na každé jízdě;
  - N2: F+bc proti V1 p90 lepší o ≥ 20 % na ≥ 3 ze 4 jízd a |p50| nikde horší o > 0,3°.
- **(c) Zdravé jízdy** (test zdravé + čistý hold-out):
  - N1: |p50| ≤ VN + 0,5°, robustní sd ≤ VN + 0,5°, 1. harmonická ≤ VN + 1°;
  - N2 i N3: |p50| ≤ +0,3° a p90 ≤ +0,5° na každé jízdě, F proti V0 i F+bc proti V1.
- **(d) Ohřev `172546` a vadné pole `150844`** (dev): zhoršení ≤ 0,5°.
- **(e) Dynamika** (N1, zdravé jízdy, koš > 0,3 m/s² nebo |v̇| > 0,2 m/s²): p90 F ≤ p90 VN + 1°. Zvlášť intervaly `WheelSlipMsg`, jen se hlásí.
- **(f) Klid a hold-out:** M6 ≤ +0,3°, M3 na zdravých ≤ 1,1× V0; na epizodách jen informativně.
- **(g) Dostupnost** (mimo negativní kontrolu): F vydá ≥ 90 % odečtů V0 a nemá mezeru > 10 s tam, kde je V0 mělo. 1. 10. `144638` dnes brána |a| zahodí 31,8 % vzorků [N].
- **(h) Negativní kontrola 14. 9.:**
  - pevná brána zavřená ≥ 90 % času jízdy, nebo M1 F nejvýš o 1° horší než VN;
  - hlídač 0 poplachů třídy VPE.
- **(i) Hlídač:**
  - na zdravých jízdách 0 poplachů VPE, včetně `172546` a `150844`;
  - na každé epizodě ≥ 1 poplach VPE se zpožděním ≤ 60 s.
- **(j) Koridor:** přijato ≥ 95 % V0, `AmbiguousEdge` ≤ +10 %, žádné nové přiřazení na jinou cestu.
- **(k) Citlivost** (dev): (b) a (c) drží pro Kp {0,05; 0,1; 0,3}, D {3,42; 5,3}° a pevnou bránu {±7; ±10; ±15 %}.
- **(l) Výkon:** přehrání ≤ 1,1× V0.

**Výsledek:**
- (a)–(c), (g) a (h) splněno → doporučit zkušební jízdu s `imuheadingsrc=field` přes příkazovou řádku (rozhodne autor);
- bez (b) → „neutrální“, nezapínat;
- bez (e) nebo (k) → „podmíněně“.

### 12.9 Výsledek test sady (25. 11. 2026, jednou, zmrazené parametry § 12.8)

Puštěno jednou po revizi a opravách (§ 2.8), binárka `ARBot.Analyze` z pracovního stromu nad
`077df77`, `naklonab` a `svislice` nad 13 záznamy § 12.3. PreKolo, Kolo3-návrat a `170611` nemají
referenční body (0 / 3 / 0), Kolo3a jen 82. Čísla: p50 / robustní sd / p90 |e| [°].

**N1 senzor (`svislice`), VN yaw → F:**

| jízda | VN | F | dostupnost F |
|---|---|---|---|
| `143515` (epizoda) | −7,40 / 4,24 / 11,21 | −3,73 / 3,27 / 9,62 | 78,2 % (pevná brána 8,5 %, nejdelší zavření 36 s) |
| `144934` (epizoda, n 78) | 15,46 / 21,13 / 77,56 | 2,98 / 2,88 / 6,72 | 100 % |
| `151634` (epizoda) | 9,48 / 5,02 / 19,57 | 3,86 / 2,07 / 7,48 | 94,8 % (zavření až 16 s) |
| `144638` (epizoda) | −2,87 / 12,19 / 20,61 | −2,52 / 3,48 / 6,12 | 91,7 % |
| `152906` (zdravá) | 3,14 / 2,37 / 7,93 | 1,03 / 1,91 / 4,05 | 93,6 % |
| `144658` (zdravá) | 0,60 / 1,66 / 3,45 | 0,40 / 1,63 / 2,87 | 93,9 % (zavření až 17 s) |
| Kolo4 (zdravá) | 1,83 / 4,73 / 7,28 | 0,37 / 3,87 / 6,67 | 97,8 % |
| Kolo3a (hold-out, n 82) | 2,18 / 6,85 / 13,17 | 6,36 / 4,92 / 10,94 | 95,1 % |
| `124738` (hold-out) | −2,88 / 3,00 / 6,81 | −2,37 / 3,07 / 6,53 | 94,8 % |

**Fúze (`naklonab`, proti Doppleru), p90:**

| jízda | V0 | V1 | F+bc | S+bc | V1-h | F+bc-h | S+bc-h |
|---|---|---|---|---|---|---|---|
| `143515` | 7,73 | 5,51 | 5,11 | 5,09 | 7,45 | 7,53 | 7,48 |
| `144934` | 43,28 | 17,02 | 6,94 | 6,93 | 36,24 | 10,14 | 10,17 |
| `151634` | 9,30 | 5,93 | 5,64 | 5,64 | 12,70 | 11,70 | 11,30 |
| `144638` | 3,28 | 2,89 | 2,84 | 2,84 | 3,58 | 3,51 | 3,55 |
| `152906` | 3,23 | 3,26 | 3,22 | 3,24 | 3,77 | 3,77 | 3,79 |
| `144658` | 3,24 | 3,36 | 3,34 | 3,31 | 3,52 | 3,56 | 3,53 |
| Kolo4 | 5,75 | 5,86 | 5,29 | 5,18 | 8,75 | 6,85 | 6,94 |
| Kolo3a | 12,33 | 14,89 | 12,00 | 12,14 | 12,70 | 12,09 | 12,08 |
| `124738` | 6,73 | 6,59 | 6,67 | 6,62 | 9,04 | 9,30 | 9,33 |
| `170945` (neg. kontrola) | 22,36 | 11,47 | 10,73 | 10,73 | 26,33 | **178,69** | **178,69** |

**Kritéria:**
- **(a) splněno, s výhradou:** M10 p90 0,000–0,014° na všech jízdách kromě `124738` (3,07°, starší
  binárka, přehrání ji nereprodukuje — u té jízdy platí jen srovnání variant mezi sebou); dva běhy
  `152906` dávají shodné řádky; `imuheadingsrc=vn` beze změny hlídá test. Poloha M10 neměřená.
- **(b) NESPLNĚNO.** N1: na `143515` p90 9,62 proti požadovaným 5,61 a |p50| 3,73 proti 3,70, na
  `144638` |p50| 2,52 proti 1,5; na `144934` a `151634` splněno. N2 (F+bc-h proti V1-h): o ≥ 20 %
  lepší jen na 1 ze 4 (`144934` −72 %; `151634` −8 %, `144638` −2 %, `143515` +1 %); |p50| nikde horší
  o víc než 0,3°.
- **(c) splněno kromě Kolo3a** (82 bodů): N1 |p50| 6,36 proti 2,18 u VN, ve fúzi |p50| +2,5–2,6°.
  Ostatní zdravé a hold-out jízdy splňují N1 i N2 (fúze proti V0 i V1, s GPS kurzem i bez). N3
  neměřené; 1. harmonická neměřitelná (pokrytí kurzů 5/8 a méně, proložení dává desítky stupňů).
- **(d) splněno** (dev, § 2.8): 27. 9. a 29. 9. F+bc proti V1 lepší.
- **(e) splněno kromě Kolo3a** (koš > 0,3 m/s² F 10,78 proti VN 9,66, tedy +1,1°).
- **(f), (j), (k), (l) neměřené** (M6/M3, koridor, citlivost nad test sadou se nedělá, výkon).
- **(g) NESPLNĚNO:** `143515` dostupnost 78 %, mezery (zavření pevné brány) až 36 s; `144658` a `151634`
  mezery 16–17 s.
- **(h) splněno:** pevná brána zavřená 100 % na obou jízdách 14. 9., hlídač jen BRÁNA.
- **(i) z části:** na zdravých jízdách 0 poplachů VPE; na epizodách poplach za 38–47 s (`143515`,
  `144934`, `151634`), ale na `144638` až za 129 s.

**Verdikt podle předregistrovaného pravidla: bez (b) → „neutrální“, nezapínat.** Výchozí stav
(`imuheadingsrc=vn`, `ekftilt=false`) zůstává.

**Co z toho plyne (rozbor, ne kritérium):**
- Na senzoru kurz z pole hrubé chyby VN odstraní (p90 77,6 → 6,7°, 20,6 → 6,1°, 19,6 → 7,5°), ale
  kritérium (b) žádá víc: polovinu VN p90 a malé |p50| na **každé** epizodě. `143515` má epizodu
  i v kurzu z pole (bias −3,7°, zavírání pevné brány).
- **Ve fúzi většinu zisku přinese už bias kompasu jako stav (V1)**; kurz z pole k němu přidá málo,
  výrazně jen na `144934` (17,0 → 6,9°). Bez GPS kurzu je zisk malý všude kromě `144934`.
- **5b (S+bc) je od 5a (F+bc) k nerozeznání** (≤ 0,4°); náklon ve stavu kurz nemění (varianta T = V0).
- ⚠️ **Negativní kontrola bez GPS kurzu ukázala riziko:** s `imuheadingsrc=field` a zavřenou pevnou
  branou (zneplatněná kalibrace) nedává IMU **žádný** absolutní kurz (VN yaw se jako záloha
  nepoužije) a bez GPS kurzu fúze kurz ztratí úplně (p90 179° proti 26° u V1-h). S GPS kurzem je to
  10,7° proti 11,5°. Kdyby se kurz z pole někdy zapínal, potřebuje zálohu (VN yaw při zavřené
  pevné bráně, nebo aspoň poplach), jinak je robot po přeložení kabelů bez kurzu.
- Zdravá jízda `152906` je zajímavá i bez kritérií: VN tam p90 7,93°, kurz z pole 4,05°, a ve fúzi
  rozdíl skoro zmizí (3,23 / 3,22) — fúze s GPS kurzem a koridorem VN chybu sama stáhne.

## 13. Kroky

### (A) Měřit před implementací (jen `ARBot.Analyze`, `ARBot.Common` se nemění)

- **A0-1 hotovo:** spotřebitel náklonu neexistuje (§ 2.1). Doslovná D samostatně: no-go.
- **A0-2 hotovo [S]:** kurz z pole proti VN po minutách (§ 2.2). Výsledek: go pro A0-3.
- **A0-3 `svislice`:** poctivé A0-2. Kauzální `TiltObserver` (zatím jako kód v Analyze), kompenzace z kol, metriky N1 a N6, autokorelace rezidua akcelerometru proti VPE na zdravých jízdách, regrese Δ na δψ, měřítko náklonu akcelerometru proti VPE.
- **A0-4 konvence:** `bumps` blok 1 a `svislice --vnes=acc:3:x|y` nad magcal záznamem a jednou zdravou jízdou.
- **A0-5 brány a stav kalibrace:** |B| po vzorcích proti B_ref nad všemi sadami, negativní kontrola a přenos kalibrace.
- **A0-6 železo:** harmonický rozklad θ_F − R_D podle kurzu a konstanta mezi jízdami téhož dne.
- **A0-7 gyro z:** `vn100` blok 6 a `chybyab --dr=` nad těžkými epizodami. Rozhodne o variantách § 5.6.
- **A0-8 hlídač offline:** třídy δψ / Δ nad dev a negativní kontrolou, zmrazení prahů.
- **A0-9 spotřebitel pro 5b:** dynamické klopení v čase snímku (`bumps`) a výšková chyba ve 3 m.
- **A0-10 výkon pro 5b:** mikrobenchmark `Ekf` a počet uzlů za sekundu.

**Rozhodovací bod po A** (autor):
- (i) A0-3 na dev senzorově splní (b), (c) a (e) a A0-4 sedí → B;
- (ii) A0-5 bránou odliší 14. 9. → pevná brána ve V1, jinak se brána přepracuje;
- (iii) A0-7 rozhodne, které varianty gyra z se pustí;
- (iv) A0-9 a A0-10 rozhodnou, jestli 5b vůbec plánovat.

### (B) Implementace s testy

Ověřit `dotnet build` / `dotnet test -p:Platform=x64`, build `-p:Platform=OrangePI` a `dotnet run tools/komentare.cs --check`.

- **B0 infrastruktura:**
  - sdílené mapování konfigurace (test shody);
  - `MeasurementSources` a přechod filtrů v Analyze;
  - kostra `naklonab` (V0, V0-h, V0-nc, V1, M10).
- **B1 `ARBot.Common/Fusion`:** `TiltObserver`, `FieldHeading`, `FieldHeadingSource` + testy 2–4. Výchozí běh se nesmí změnit ani o bit.
- **B2 mapper a parametry:** `DefaultMeasurementMapper`, `FusionConfig`, čtyři klíče, `ApplyErrorStateParams`, Trace + testy 1, 6–8.
- **B3 hlídač:** `VpeTiltDetector`, `VpeTiltMonitor`, `VpeTiltMsg`, zapojení, web, telemetrie + test 5, rozšíření `DiagnostikaPoruchTests`.
- **B4 `naklonab` celý:** varianty § 12.4, vnesení § 12.5, `naklonsouhrn <adresář>` s kritérii (a)–(l) a bootstrap CI.
- **B5 dokumentace a registr:**
  - § 5 v `plan-ekf-chyby-senzoru.md`: odkaz sem a oprava „~150“ na „~315 měření/s“;
  - `ekf-fusion.md`: ř. 958–959 a výčet spotřebitelů;
  - `imu-and-frames.md`: odkaz z rozboru 14. 10.;
  - `configuration.md`;
  - `decisions.md`: proč 5a místo doslovné fáze 5, pevná brána, δψ;
  - registr: nová témata `lok-kurz-z-pole-vlastni-svislice` (záměr) a `diag-vpe-naklon-hlidac`, poznámka a odkaz v `lok-ekf-pitch-roll-stav`, sloučení kroku „`ARBot.Analyze vpe`“ v `hw-vn100-vpe-ladeni` se `svislice`;
  - pak `dotnet run tools/ukoly.cs` a hned `dotnet run tools/menu.cs`, dořešit VAROVÁNÍ;
  - DevLog, `komentare.md`.
  - Commit jen na pokyn autora.
- **B6 samostatné téma `VirtualImu`:**
  - znaménko tíže, sever = +Y, náklon v `Rotation`, kinematické zrychlení `[v̇, v·ω, 0]`, gyro x/y;
  - kontrola `VirtualMagCalEndToEndTest` a `MagCalCoverage.RowOf` (sektory náklonu zrcadlené);
  - až pak simulační test kurzu z pole.

### (C) A/B nad záznamy

1. Dev: V0, V1, F, F+bc a dvojice `-h` a `-nc`, citlivost, vnesení. Nejdřív kalibrace měřidla (a).
2. Zmrazení parametrů a prahů, zápis do tohoto dokumentu (předregistrace), schválení autorem.
3. Test sada jednou, potom negativní kontrola, přenos kalibrace a stratifikace.
4. Zopakovat fázi 2 s kurzem z pole: `kompasab` V1 proti F+bc, `--jenm8`, alarm `b_c`, `assocreplay`.
5. Tabulka sem a do plánu § 5 a verdikt: přijato / podmíněně / neutrální = nezapínat. Spouštěč 5b vyhodnotit.

### (D) Až pojede robot

- **Binární výstup VN:** `UncompAccel` a `AhrsStatus` (`IMUState` v6, v rámci `hw-vn100-vpe-ladeni`). Až tím se ověří, že `Acceleration` (nese dynamickou kompenzaci biasu VN) nedělá svislici sebereferenční.
- **Po přestavbě dílů z PLA a nové kalibraci** přeměřit D, B_ref a rameno IMU (metrem) a zopakovat A/B (C) nad prvními jízdami. Výchozí hodnoty se do té doby nemění.
- **`perf` na Pi** s hlídačem a s `imuheadingsrc=field`. Pro 5b nejdřív čítače fúze v `PerfMsg`.
- **Zkušební jízda** s `imuheadingsrc=field` jen přes příkazovou řádku, s koridorem nebo v Tracku, se zapnutým hlídačem jako živým ukazatelem.
- **Pokusy ve VPE** (TuningMode Static, registr 38, `51` Disable) jedou s hlídačem. Odstraní-li příčinu, F zůstává pojistkou.

## 14. Rozhodnutí autora

- **R1 rozdělení fáze 5:**
  - (a) doslovně D;
  - (b) 5a, pak 5b podmíněně;
  - (c) rovnou S (5b).

  Doporučeno (b).
- **R2 `ControlLoop.lastImu` v 5a:** (a) nechat a navázat na 5b; (b) doplnění zrušit a téma uzavřít; (c) D jako mezikrok. Doporučeno (a).
- **R3** pustit A0-3 až A0-10 jen v `ARBot.Analyze` dřív, než se sáhne na `ARBot.Common`. Doporučeno ano.
- **R4 konstanta D:** 3,42° (sever VN), 5,3° (WMM), nebo empirická z dev. Doporučeno 3,42° jako výchozí a vždy s `b_c`.
- **R5 hlídač:** výchozí vypnutý do zmrazení prahů v C, pak rozhodnutí o zapnutí nezávisle na zdroji kurzu.
- **R6 gyro z v těžkých epizodách:** varianty § 5.6 jen v A/B; nic z nich do V1 výchozího.
- **R7 jméno zdroje:** nové `IMU/fieldheading` + predikát (doporučeno), nebo ponechat `IMU/heading`.
- **R8** oprava `VirtualImu` jako samostatné téma před simulačními testy. Doporučeno ano.
- **R9** schválit kritéria § 12.8 před spuštěním testu.
- **R10** `RobotStateMsg` v4 až v 5b, ne v 5a.

## 15. Katalog poruch (kontrolní seznam testů)

| porucha (doklad) | pojistka v 5a | ověření |
|---|---|---|
| chyba svislice VPE 6–48° (23. 9., 29. 9., 1. 10.) | vlastní svislice | (b), V-b |
| zneplatněná kalibrace, železo kabelů (14. 9.) | pevná brána \|B\| | (h), V-e |
| místní magnetická porucha (\|B\| až 0,94–0,98 G) | krátká brána, Trace | V-d |
| zatáčka a rozjezd (0,45 m/s² → svislice 2,6°, kurz až 5,9° [S]) | kompenzace a_dyn, gyro ve filtru | (e), test 2 |
| prokluz kol (74 epizod nad 50 záznamy, 11 za jízdy) | \|a_dyn\| ≤ 1 m/s², Kp | V-c, (e) v intervalech `WheelSlipMsg` |
| posun razítek kol (`lok-fuze-poza-pred-koly`) | — | A0-3: křížová korelace f_x s v̇ |
| bias kompenzovaného gyra x/y 200–1 000 °/h | integrátor Ki | A0-3, N6 |
| bias gyra z v epizodách 0,19–1 °/s | jen varianty § 5.6 | A0-7, (b) |
| zbytkové železo: 1. harmonická 3–5°, konstanta mezi jízdami 7–9° | `b_c` (částečně) | A0-6, (c) |
| `mission=magcal` (registr 23 vymazaný v RAM) | nevydat | test 4 |
| `Acceleration` nese kompenzaci biasu VN | — | D (`UncompAccel`) |
| simulace se zrcadlí (`VirtualImu`) | testy podle driveru | B6 |
| návrat ke starší binárce s novým klíčem v profilu | klíče jen z příkazové řádky | provoz |
| hold-out mine nový zdroj | predikát | test 7 |
| klíč zapomenutý v přehrání | sdílené mapování | test 6 |

## 16. Rizika

- **R1 Nezávislost svislice na VPE je jen pravděpodobná.** `Acceleration` nese dynamickou kompenzaci biasu VN. Data tomu sice odporují (v epizodách se akcelerometr od VPE rozešel o 15–48° [N]), ale na 1. 10. Track v minutách 21–25 má kurz z pole strukturu (+4,1 až +9,2° proti −2,5 až +1,3° v minutách 1–9) a |B| se za jízdu změnilo o 6,8 % bez konzistentního teplotního součinitele [N, oponent T]. Ze záznamů to vyloučit nejde (D).
- **R2 Kurz z pole nemá adaptivní potlačení rušení jako VPE.** Brány jsou odhad a na dlouhých rovných úsecích se železo neprůměruje (§ 1 bod 13).
- **R3 Konstanty stojí na jedné kalibraci a dvou místech.** Po přestavbě dílů z PLA se změní D, B_ref i výskyt epizod. Výsledky A/B se na přestavěný robot přenést nemusí.
- **R4 Těžké epizody omezuje gyro z** (§ 5.6). Bez variant zůstane zbytek 8–75° [S].
- **R5 Kontaminace sad** (§ 2.5). Test epizod je potvrzovací.
- **R6 Měřítko náklonu akcelerometr proti VPE 0,82–0,91** [N/S] a 1. harmonická 2,3–2,8° s neznámou příčinou mohou zhoršit zdravé jízdy. Hlídá je (c).
- **R7 Kompenzace stojí na kolech:** prokluz, razítka, neznámé rameno.
- **R8 Mění se význam `b_c`.** Závěry fáze 2 se na kurz z pole nepřenášejí a musí se přeměřit (§ 5.5).
- **R9 Málo FreeRun jízd bez koridoru** (4). Zisk ve fúzi stojí hlavně na nich.
- **R10 5b:** znovu postavená VPE, výkon na Pi neměřitelný, konvence znamének (past zxy). Proto jen podmíněně.
- **R11 Simulace 5a neověří** (`VirtualImu`, § 1 bod 8).
- **R12 Nic z toho neběželo na robotu.** Ověřuje se jen buildem, testy a přehráním záznamů.