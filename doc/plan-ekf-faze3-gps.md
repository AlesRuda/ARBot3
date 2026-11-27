# Fáze 3: korelovaná chyba GPS polohy `ε = (ε_x, ε_y)` jako stav EKF — specifikace

Fáze 3 plánu [plan-ekf-chyby-senzoru.md](plan-ekf-chyby-senzoru.md), téma registru
[`lok-bias-senzoru-jako-stav-ekf`](ukoly.md#lok-bias-senzoru-jako-stav-ekf), souvisí
`lok-gps-casova-korelace` a `lok-korelace-posun-jako-stav-ekf`.

**⚠️ Odloženo (autor 25. 11. 2026)** po kroku A0: zisk je malý, práce hodně a na robotu se nic
neověří. Specifikace zůstává, jde kdykoli vzít zpět. Ze specifikace se bere jen hlídač rozchodu
GPS s pózou (§ 7, fáze 3b), a to **bez nového stavu**: místo `ε̂` měří vyhlazený rozdíl fixu
a pózy (`lok-gps-rozchod-s-pozou`). Dál se jde na fázi 4.

**Stav 25. 11. 2026:** specifikace, v kódu z ní nic není. Krok A0 je změřený (níže), ostatní
kroky (A) čekají na rozhodnutí autora po A0. Vznikla panelem: čtyři nezávislé návrhy (minimální,
teoretický, provozní, validační), dvě oponentury (odhad, provoz) a syntéza. Návrhy a oponentury
v repozitáři nejsou, jejich závěry jsou zapracované tady; odkazy „návrh 1–4“ a „oponent“ níže
říkají jen, odkud myšlenka pochází.

## A0 — tahá dnes GPS stojícího robota? (změřeno 25. 11. 2026)

`ARBot.Analyze gps <záznam>`, nový blok **A1c** (stání rozdělené na skocích pózy nad 0,5 m,
5 s za každým vyřazeno, kusy ≥ 30 s). Původní A1 sčítá dráhu přes celý segment stání, takže do ní
spadla i inicializace prvním fixem: Kolo 4 vyšlo 65 m/min jen kvůli skoku 175 m ve 4,8 s.
Všechny čtyři záznamy jely s `gpsposstd=30` (ze záznamu).

| záznam | kus stání [s] | dráha [m/min] | max výchylka [m] | putování RMS za 60 s [m] |
|---|---|---|---|---|
| Robotour2026/PreKolo | 0–244 | 0,074 | 0,131 | 0,049 |
| Robotour2026/Kolo4 | **10–164 (hned po inicializaci)** | **1,136** | **1,888** | **0,595** |
| Robotour2026/Kolo4 | 746–862 | 0,030 | 0,039 | 0,019 |
| Robotour2026/Kolo3b | 327–396 | 0,411 | 0,162 | 0,087 |
| Robotour2026/Kolo3b | 1037–1142 | 0,034 | 0,045 | 0,031 |
| test/20260918-154028 | 4 kusy 402–750 | 0,044–0,077 | 0,043–0,062 | 0,036 / 0,053 (dva kusy ≥ 60 s) |

- **Vada 1 (5,5 m/min při σ 1,5 m, 2. 9.) s `gpsposstd=30` v ustáleném stání netrvá:** putování
  0,02–0,09 m za minutu, výchylka do 0,16 m. Skutečnost je lepší než předpověď specifikace
  (dráha 0,28, putování 0,13 m/min).
- **Dráha 0,41 m/min v Kole 3b je chvění, ne posun:** výchylka 0,16 m, putování 0,09 m. Dráha
  sčítá i šum, proto se vedle ní měří putování.
- **Výjimka je usazování po inicializaci:** v Kole 4 se póza stojícího robotu za 2,5 min po prvním
  fixu (a po inicializaci depa v ~18 s) odnesla o 1,9 m. Inicializace dává σ polohy 30 m, odhad
  pak sleduje průměr fixů a ten se s korelovanou chybou GPS stěhuje. Fáze 3 se sdruženou
  inicializací (§ 4) startuje s podobnou nejistotou a stejnou dlouhodobou autoritou, takže to
  podle konstrukce nezmění [O]; vynechání GPS polohy v klidu (V0fs) by pózu zmrazilo na prvním fixu.
- **Rozhodovací bod (i)** z § 10 tím pro ustálené stání padá: samostatná oprava V0fs kvůli vadě 1
  potřeba není. Usazování po startu je jiná otázka (kam se robot na startu „posadí“), ne vada 1.

## Protifakt: co dá větší důvěra v GPS polohu (`gpsduvera`, změřeno 25. 11. 2026)

Na dotaz autora („bias polohy GPS by umožnil zvednout důvěru v GPS a jemněji měřit polohu při jízdě“)
se před stavem `ε` změřilo, co dá samotné zvýšení důvěry. `ARBot.Analyze gpsduvera` přehraje fúzi
nad 20 jízdami (17. 9. vyřazená) s emulovanou opravou razítek odometrie ve variantách: dnes
(`gpsposstd` 30), G10 (10), G3 (3), G3o (3 + šum kol 0,25 m/s), s biasem kompasu (+bc) a „fs“ (ve stání
podle kol se GPS poloha nebere), každá s koridorem (S) i bez něj (BEZ). Měří proti referencím
nezávislým na GPS: příčná poloha z kamer proti poloze pózy vůči ose hrany mapy (kamera − mapa),
odstup od osy sítě, opakovaný průchod a stání; souhrn `doc/skripty/gpsduvera/souhrn.py`. Výsledky
prověřila adversariální kontrola (čtyři nezávislí agenti: statistika, platnost referencí, vedlejší
škody, srovnání s touto specifikací); jejich nástroje leží mimo repozitář, čísla jsou tady.

**Zisk — jen tam, kde chybí koridor, a až po ~2 minutách jízdy:**
- BEZ koridoru odstup od osy sítě: G10 p50 −0,29 m, p90 −0,90 m (16 : 3, Wilcoxon p 0,001), G3
  −0,63 / −0,74 m; drží i na zdravém kompasu (G10 −0,31 m, 9 : 1) a bez čtyř rozbitých jízd
  (G10 −0,09 / −0,20 m, 12 : 3). Kamera − mapa BEZ na jízdách se zdravým kompasem a koridorem v datech
  (8): G10 −0,76 / −0,94 m, G3 −1,15 / −1,96 m (8 : 0, p 0,008); na špatném kompasu (4) nic.
- Celý zisk vzniká **po 120 s jízdy** (v prvních 0–120 s jsou G10 i G3 jako dnes): je to stahování
  driftu mrtvého odhadu, ne jemnější měření na krátké škále. Opakovaný průchod a kurz proti koridoru se
  nemění (±0,03 m, ±0,03°).
- S koridorem G10 nic nemění (kamera − mapa ±0,001 m).
- Bias kompasu samotný dá BEZ koridoru od osy −0,39 m p50 — podobně jako G10. Část zisku větší
  důvěry v GPS tedy jen kompenzuje příliš sebevědomý mrtvý odhad.

**Cena a škody:**
- **G3 je moc:** v Kole 4 leží GPS 7 m od cesty a přetáhne pózu i proti přijímanému koridoru (kamera −
  mapa p50 0,07 → 2,87 m, p90 0,37 → 5,11 m); G10 drží (0,07 / 0,48 m). Bez koridoru při slabé GPS
  (Kolo3a) odnese G3 pózu z cesty (od osy p90 7,2 → 10,8 m).
- **Podélně koridor nechrání:** z vneseného posunu GPS 10 m podél cesty převezme póza za 120 s dnes
  0,2 m, G10 0,9 m, G3 4,2 m (dojezd do zóny, místo odbočení).
- **Hlídač rozchodu GPS s pózou oslepne:** s G3 0 alarmů v 8 jízdách (dnes 6 epizod), vnesený příčný
  posun 10 m neohlásí; G10 si část alarmů nechá. Hlídač by musel srovnávat GPS s koridorem nebo
  s odometrií, ne s fúzovanou pózou.
- **Stání:** póza se za GPS stahuje (S: G10 výchylka +0,12 m, G3 +0,67 m). Měřítko ale měří stažení ke
  GPS, ne jen chybu — skutečná cena je doložená po studeném startu (Kolo3a) a v Kole 3b, na 1. 10. šlo
  o opravu ujeté pózy.
- **„fs“ (GPS ve stání vůbec nebrat)** cenu stání odstraní, ale přesune ji do skoku po rozjezdu (G10fs
  +0,06 m p50, Kolo4 G3fs 1,95 m, slabý studený start 17. 9. 6,5 m). Lepší je **„r“ — ve stání vrátit
  dnešní σ 30** (emulováno decimací fixů): zisk stejný (od osy −0,34 / −0,97 m), stání jako dnes, skoky
  menší (Kolo4 0,20 m, 17. 9. 4,2 m).
- **Inicializace na slabém prvním fixu:** první fix měl DOP až 9,5 (16. 9.), σ inicializace je dnes bez
  DOP. **DOP jako pojistka nefunguje** (chyba GPS na něm na našich datech nezávisí; Kolo4 7 m při PDOP 1,7).
- Skoky pózy, mazání gridu, únik do odometrické pózy ani přiřazení hrany se nezhorší (podlaha 3 m
  v `EdgeAssociator`).

**Co to znamená pro tuto fázi:** měřený zisk je zisk z **vyšší dlouhodobé autority GPS** (S0 ×9 u G10).
Stav `ε` v kotvě S0 = dnešek ho z definice nedá; aby ho dal, musel by mít τ ≈ 6 s (rozpor s naměřeným
T_d ≥ 30–46 s) nebo nepoctivé k ≈ 0,29 m/DOP — byl by to G10 se stavem navíc. Strukturní přínosy fáze 3
jsou v datech malé (kurz ≤ 0,03°, koridor +0,001 m, skok po rozjezdu +0,05 m). **Fáze 3 zůstává
odložená**; vracet se k ní má smysl až po zpoctivění mrtvého odhadu (bias kompasu, šum a měřítko kol),
protože jinak přírůstky GPS skončí v `ε` místo v póze (§ 6).

**Levný krok bez nového stavu** (návrh z 25. 11.; σ podle jízdy je od 26. 11. v kódu, viz níž): za jízdy `gpsposstd` 10, ve stání dnešních 30
(klid podle § 5: kola, gyro a GPS rychlost, ne jen kola), inicializace polohy se σ × DOP nebo z okna
kvality, hlídač rozchodu s referencí z koridoru nebo z odometrie a případně pojistka „GPS daleko od sítě“
(medián GPS od osy za 10 s nad 5 m → zpět σ 30). Před změnou profilu přehrát přesně tuto variantu
(přepnutí σ, ne emulaci decimací) nad dev i test sadou a doměřit: skoky po rozjezdu, kamera − mapa
s filtrem |HeadingDisagreement| < 20° a zvlášť jedna hrana, podíl nad 2 m od osy (polovina šířky je
všude 1,5 m, mapy nemají šířky) a úseky stání až po inicializaci z depa. ⚠️ Vše jsou přehrání starých
záznamů (před přestavbou dílů z PLA); „dnes“ s opravenou odometrií je protifakt vzdálený od skutečné
jízdy 0,1–6 m. Na zařízení nic z toho neběželo.

### Přesná podoba v kódu: `gpsposstdmoving=` (26. 11. 2026)

**Co je v kódu:** `FusionConfig.GpsPosStdMoving`, parametr `gpsposstdmoving=` [m], výchozí 0 = vypnuto
(proud měření je bitově týž jako dřív, hlídá to `GpsPosStdMovingTests`). Kladná hodnota platí pro fix,
u kterého robot **jede**: GPS hlásí rychlost aspoň `GpsMinSpeed` (0,3 m/s), nebo je poslední vzorek kol
čerstvý (do 0,5 s) a kola nestojí aspoň `StillMinDurationSec` (0,5 s). Ve stání a bez údaje o kolech
zůstává `gpsposstd`, DOP se násobí v obou případech. Stránka náhledu ukáže i σ za jízdy.
- **Odchylka od § 5:** gyro se nepta. Otáčení na místě polohu nemění, takže pro σ polohy je klid
  „neposouvá se“. Rychlost z GPS klid ruší kvůli dávkám nulových rychlostí kol za jízdy
  (`hw-motor-davka-po-zaseku`) a přenášenému robotu.
- **Inicializace se σ × DOP** (`GpsInitStdByDop`, jen pole bez parametru) **nemá žádný účinek**:
  G10m+di proti G10m je na všech měřítkách do 0,01 m. Parametr proto nevznikl.
- **Pojistka „GPS daleko od sítě“ v kódu není:** při 10 m ji data nepotřebují (Kolo 4 drží, viz níž).
  Hlídač rozchodu s nezávislou referencí taky ne.

**Přehrání** (`gpsduvera --var=dnes,G10,G10m,G5m,G10m+bc,G10m+di`, tytéž jízdy jako výše, 17. 9.
vyřazená; G10m = `gpsposstdmoving=10` a `gpsposstd` 30 ze záznamu). Rozhoduje mapper, ne emulace.
Nová měřítka:
- skok po rozjezdu = korekce pózy proti odometrické póze za 10 s po stání ≥ 10 s;
- kamera − mapa jen při |HeadingDisagreement| < 20° a zvlášť jedna hrana;
- podíl nad 2 m od osy;
- stání až 5 s po inicializaci;
- epizody hlídače rozchodu nad pózou varianty (`GpsDivergenceDetector`).

| měřítko (rozdíl proti dnešku, záporný = lepší) | G10 | **G10m** | G5m | G10m + bias kompasu |
|---|---|---|---|---|
| BEZ koridoru: od osy p50 / p90 [m] | −0,29 / −0,90 | **−0,35 / −0,97** (16–17 : 3) | −0,67 / −1,14 | −0,38 / −1,18 |
| BEZ: podíl nad 2 m od osy [p. b.] | −2,5 | **−3,3** (17 : 2) | −6,3 | −7,3 |
| BEZ: kamera − mapa p90 [m] | −0,15 | **−0,43** (9 : 3) | −0,50 | −0,62 |
| S koridorem: od osy p90 [m] | −0,13 | **−0,21** (14 : 5) | −0,29 | −0,25 |
| S: kamera − mapa p50 [m] | +0,001 | **+0,001** | +0,001 | +0,001 |
| S: výchylka ve stání p50 [m] | +0,12 (6 : 1 horší) | **+0,005** | +0,01 | +0,003 |
| skok po rozjezdu p50 [m] (10 jízd, BEZ; S obdobně) | +0,001 | **+0,03** | +0,06 | +0,14 |
| Kolo 4 (GPS 7 m od cesty) S: kamera − mapa p90 [m] | 0,20 → 0,41 | **0,20 → 0,24** | 0,20 → 0,92 | 0,20 → 0,55 |
| Kolo 4: skok po rozjezdu [m] | 0,05 → 0,07 | **0,05 → 0,39** | 0,05 → 1,11 | 0,05 → 0,41 |
| epizody hlídače rozchodu (S, součet 20 jízd) | −4 z 9 | **−4 z 9** | −6 | −6 |

- **G10m dá zisk G10 bez jeho ceny ve stání.** Proti G10 je ve stání lepší na všech 7 jízdách se stáním
  (výchylka S −0,18 m, BEZ −0,51 m). Jinak se od G10 liší jen skokem po rozjezdu (+0,03 m); od osy
  a kamera − mapa do ±0,02 m.
- **Cena je malá a soustředí se v Kole 4:** skok po rozjezdu je tam 0,39 m, kamera − mapa s koridorem
  p90 0,24 m. S koridorem se kamera − mapa jinak nemění (+0,001 m, 4 jízdy o chlup horší).
- **G5m je moc:** v Kole 4 přetáhne pózu proti koridoru (p90 0,92 m) a skočí 1,1 m. G10m je hranice,
  kterou data snesou.
- **S biasem kompasu se zisky sčítají** (bez koridoru od osy proti G10m dál −0,09 m, 15 : 4). Platí
  za to kurzem proti koridoru p90 +0,07° (horší na 10 jízdách z 13) a skokem po rozjezdu +0,07–0,12 m.
- **Hlídač rozchodu hlásí méně** (S 5 epizod místo 9). Z dat se nedá rozlišit, kolik z toho je
  oslepnutí a kolik jen menší skutečná chyba pózy. Krok „hlídač s nezávislou referencí“ proto zůstává
  otevřený (`lok-gps-vyssi-duvera-za-jizdy`).
- **Robustnost:** bez `20261001-144638` (§ 9.6 ji vede jako „mimo“ kvůli skoku enkodérů, v `gpsduvera` je)
  drží bez koridoru od osy p50 −0,22 m, p90 −0,86 m (15–16 : 3) a stání G10m proti G10 6 : 0.
- ⚠️ **Hold-out tu není.** Varianta vznikla nad týmiž 20 jízdami, nad kterými se teď měřila; dělení
  dev / test z § 9.6 se nepoužilo. Skoků po rozjezdu je jen 12 na 10 jízdách. Platí výhrady výš:
  přehrání starých záznamů a protifakt s opravenou odometrií. **Na zařízení neběželo.** Zapnout
  v profilu (`gpsposstdmoving=10` v `config/pi-provoz.cfg`) je rozhodnutí autora.

## Z čeho specifikace vychází

**Skladba:**
- **Model:** návrh 2 (teorie). Oponent „odhad“ ho dal na 1. místo, oponent „provoz“ na 2. místo, v průměru je tedy nejlepší.
- **Validační rámec:** návrh 4.
- **Implementační kostra:** návrh 1 (jeden klíč, sdružené API inicializace, dvě osová měření, varianta V0fs).
- **Z návrhu 3:** katalog poruch, alarm, test slabého startu a hybridní DOP jako varianta.
- **Opraveny všechny fatální vady**, které oponenti našli (§ 0).

**Značky:**
- **[N]** naměřeno, s datem a zdrojem;
- **[O]** odvozeno výpočtem;
- **[O-1D]** lineární 1-D model jedné osy (60 běhů Monte Carlo, skript [`doc/skripty/faze3_stani_1d.py`](skripty/faze3_stani_1d.py)); platí jen poměrově mezi variantami;
- **[E]** odhad.

**Ověřeno čtením kódu (25. 11. 2026):**
- `Ekf.UpdateStep` ř. 110–198 (Soft brána ř. 125–135, `MaxStep` ř. 150, `MaxPositionStep` ř. 167–188);
- `AsyncFusionEngine.InitializePosition` / `InitializeAxesLocked` ř. 238–330 a `MeasurementInfo` ř. 45–85;
- `DefaultMeasurementMapper` ř. 270–600 (`PositionStd`, `FromGps`, `AktualizujKola`, `JeKlid`);
- `EKFModel` ř. 40–215, `StateLayout`, `FusionConfig` (GPS a chybové stavy);
- `RobotourMission` ř. 395–450, `MissionSeams`;
- `FusionReplayReport.BuildFusionConfig` a `RunVariant`;
- `GpsReport` A1 ř. 225–260;
- `GPSState` (`FixTime`, `UtcTimeOfDay`), `uBloxGps` ř. 50–85.

Při návrhu se nad záznamy nic nespouštělo (A0 výše je až po něm). Na HW nic nepoběží, robot je nefunkční.

## 0. Opravy proti plánu, průzkumu a návrhům

1. **DOP se nesmí započítat dvakrát.** Plán ř. 365 píše „σ ze stání ~3–4 m, násobená DOP“. sd 3,46 m na osu (stání 2. 9.) je ale naměřená už při PDOP ~3,7 [N, ekf-fusion.md]. Na jednotku DOP z toho vychází spodní mez k ≈ 0,94 m [O].
2. **„w ≤ 0,3–0,7 m“ není bílý šum.** Je to 2D horní mez změny za 10 s u složky s `T_d` ≤ 10 s. Bílá složka na jeden fix je nejvýš ~0,03–0,065 m na osu [O, ze sekundových přírůstků 0,06–0,13 m 2D].
3. **GM 3,5 m / 40 s z plánu nesedí na jízdu.** Předpovídá změnu chyby 2,33 m za 10 s na osu, naměřeno je ≤ 0,22–0,56 m [N 13. 10.]. Navíc nese 8–14× méně dlouhodobé absolutní informace než dnešní `gpsposstd=30` [O].
4. **`MaxPositionStep` i Soft brána tlumí celou korekci, ne jen polohu.** Obojí nafukuje `Reff` celého měření (Ekf.cs ř. 125–135 a 167–188), takže škáluje zisk K ve všech složkách včetně ε. Návrhy 1–3 tvrdí, že „limit hlídá jen p, ε smí skočit“, a to neplatí.
   - Poměr K_ε/K_p se limitem nemění.
   - V ustálené jízdě je K_ε ≫ K_p, takže limit skoro nezabírá a ε skok pohltí rychle.
   - Po výpadku (velké P_pp) zpomalí limit obojí.
   - Testy proto měří i Δê(t).
5. **Měřidlo A1 počítá DRÁHU odhadu**, tedy součet |Δp| mezi `RobotStateMsg` (GpsReport.cs ř. 242–245). Hodnota 5,5 m/min [N, 6. 9. nad 2. 9.] je dráha. „m/min“ z 1-D modelů jsou RMS posunu, takže se s ní srovnávat nedají. Metrika stání proto měří obojí (G1).
6. **Argumenty pro limit kroku stojí na událostech, které nenastaly tak, jak se popisují.**
   - Skok 214 m / 22 fixů (27. 9.) zahodila brána kvality [N].
   - 157 m tentýž den byla inicializace samotná, ne oprava [N, log + nav 25. 11., oponent provoz].

   Limit se tedy zdůvodňuje **konstrukcí**: reprojekce `CorridorSource` a uzavřená smyčka (mrkev, detektor B) se nepřehrávají. Data na něj nejsou.
7. **Ve stání není odezva stejná jako dnes ani při stejném S0** (oprava návrhu 2, § 6). Putování p̂ roste s τ (koncová váha filtrovaného odhadu ~1/(2 + T/τ)): 0,17 / 0,22 / 0,36 m/min (RMS posunu za 60 s) pro τ 40 / 60 / 120 s proti 0,13 u V0 [O, oponent „odhad“, 1-D]. Je to ale řádově dnešek, ne 5,5 m/min.
8. **Vynechání GPS polohy v klidu (návrh 1) putování odstraní, ale vyrobí skok po rozjezdu** [O-1D], tedy |p̂(konec stání + 5 s) − p̂(konec stání)|:

   | stání | s vynecháním p50 / p90 | bez vynechání p50 / p90 | putování bez vynechání |
   |---|---|---|---|
   | 60 s | 0,39 / 0,97 m | 0,10 / 0,22 m | — |
   | 300 s | 0,55 / 1,51 m | 0,14 / 0,26 m | 0,185 m/min |
   | hladší pravda GM-2 | 0,42–0,49 / 1,09–1,26 m | 0,09–0,14 / 0,28–0,42 m | — |

   Ve V1 proto vynechání není, zůstává jako varianta (§ 5).
9. **Inicializace depa s P_pε = 0 (návrh 2) není konzervativní.** Rozdíl filtr − pravda má determinant −g²k⁴ < 0, takže není PSD [O, oponent]. Je potřeba sdružený blok (§ 4).
10. **„Three-cornered hat“ s Dopplerem dává G − c** (poloha a rychlost jdou z jednoho navigačního filtru přijímače), tedy dolní odhad přírůstků chyby. O parametrech rozhoduje horní mez: zbytek proti nezávislé, opravené odometrii.
11. **Kritéria zisku vztažená ke GPS se splní konstrukcí.**
    - Predikce fixu po hold-outu, |p − GPS| a podélná chyba proti GPS slouží jen ke kalibraci.
    - Vnesená chyba měřítka (G7) měří při stejném S0 jen S0, ne strukturu: ustálené zpoždění sledování rampy je pro bílý i GM model stejné [O, oponent]. Je to tedy test úniku, ne zisku.
12. **Záznamy nesou UTC čas fixu** (`GPSState.FixTime`, `UtcTimeOfDay()` i pro verze 1–2, GPSState.cs ř. 80–130). Latenci přenosu proto jde změřit a razítko z epochy v přehrání emulovat. Návrhy to pokládaly za nedostupné.
13. **Komentář „5× za sekundu“ v mapperu (ř. 337) je zastaralý**, správně 10 Hz.

## 1. Cíl a očekávaný zisk

**Cíl:** oddělit krátkodobý šum fixu `w` (bílý, centimetry) od pomalé chyby `γ·ε` (stav, metry). Dnešní `gpsposstd=30 × max(1, PDOP)` popisuje obojí jedním číslem: absolutní hladinu dává zhruba správně, přírůstkům fixů nevěří vůbec. Bílý model s σ 48 m (PDOP 1,6) tvrdí, že změna chyby za libovolné Δ má RMS 68 m na osu, naměřeno je ≤ 0,2–0,6 m za 10 s.

**Klíčový strukturní fakt [O]:** parametry se kotví tak, aby fáze 3 měla stejnou spektrální hladinu na nulové frekvenci jako dnešek (`S0 = 2k²γ²τ = (30γ)²/10`). Z toho plyne:
- **Na minutové škále se konstrukcí nic nemění**: dotah ke GPS v mezerách koridoru, drift podélně z měřítka kol, chování ve stání.
- **Zisk vzniká jen v pásmu ~10–100 s**: kurz, příčná poloha v mezerách koridoru, tvar dráhy. K tomu poctivá kovariance a ê jako měřitelná veličina nesouhlasu GPS a pózy.

| veličina | dnes (V0) | čekání V1 | typ | měřidlo |
|---|---|---|---|---|
| střední NIS `GPS/position` na fix (χ²(2), ideál 2) | ~0,002 | 0,6–3 | [O] | G5 |
| sd(z) predikce fixu po 30–60 s hold-outu | ≪ 1 | 0,7–1,4 | [O/E] | G2 |
| σ směru posunu z GPS polohy (1,5 m/s, PDOP 1,6), okno 10 s / 60 s | nepoužitelné / 4,3° | 3,1° / 1,25° | [O, návrh 2] | — |
| informace o kurzu celkem | kompas 131 + Doppler 118–257 rad⁻²/s | +13–19 % | [O, návrh 1] | — |
| kurz na jízdách s vychýleným kompasem | — | o 0,2–0,8° lepší, na zdravých ~0 | [E] | G4 (R_K, R_D) |
| ‖kamera − mapa‖ příčně, varianty bez koridoru, p90 | změří krok A | lepší o ≥ max(0,2 m; 15 %) = kritérium zisku | [E] | G10 |
| stání: dráha odhadu (definice A1) | nezměřeno, předpověď 0,28 m/min | ≤ V0f + 0,1 m/min | [E] | G1 |
| stání: putování (RMS posunu za 60 s) | 0,13 m/min | ≤ ~0,22 m/min | [O-1D] | G1 |

**Zisk se čeká malý.** Výsledek „neutrální“ znamená nezapínat; je to předem zapsané rozhodovací pravidlo.

Vada 1 (5,5 m/min) vznikla při σ 1,5 m. Jestli trvá i s 30 m, rozhodne krok A0. Pokud trvá, je nejmenší opravou varianta V0fs bez fáze 3.

## 2. Model

### 2.1 Stav a dynamika

- **Nové složky:** `ε_x`, `ε_y` (ENU, osy X/Y fúze) v jednotce **[m na jednotku DOP]**. Fyzikální chyba fixu je `e = γ·ε`, γ viz § 3.2.
- **Pořadí ve stavu:** za bias kompasu, `StateLayout.From`: `if (cfg.GpsErrorState) { ex = n++; ey = n++; }`. Indexy vychází 5–6 (jen ε), 6–7 (s jedním biasem) a 7–8 (s oběma). Jádro 0–4 ani indexy fází 1–2 se neposouvají.
- **Gauss–Markov 1. řádu, na každou osu nezávisle a izotropně:**
  - `a = exp(−dt/τ)`, `ε' = a·ε`, `F_εε = a`, `Q_εε = k²(1 − a²)`;
  - P0 = k² na diagonále, vazby 0.
- **Co se nedělá a proč:**
  - **Nezmrazuje se ve stání** (opak `CompassBiasDecay`): `T_d` je naměřený právě ve stání a zmrazení by bloudění fixu poslalo do p.
  - Nenormalizuje se (není to úhel).
  - Žádný ořez |ε|, protože by poruchu jen schoval.
- **Determinismus:** `ProcessNoise` závisí jen na dt a konfiguraci, takže přepočet ocasu okna zůstává deterministický.
- **Implementace:** jediná pomocná metoda `GpsErrorDecay(dt)` pro predikci, F i Q (vzor `CompassBiasDecay`, ale bez zmrazení).

### 2.2 Kotva a parametry

Filtr z modelu chyby využívá dvě čísla:
- `q = 2k²γ²/τ`: informace z přírůstků na škálách 1–60 s;
- `S0 = 2k²γ²τ`: dlouhodobá absolutní informace.

Bílý model se σ při f = 10 Hz má `S0 = σ²/f`. Ekvivalence s dneškem `2k²γ²τ = (30γ)²/10` dává **`k = 30/√(20τ)`**.

| τ [s] | k [m/DOP] | RMS přírůstku 2D při PDOP 1,6 za 1 / 10 / 60 s | totéž při PDOP 2,3 za 10 s |
|---|---|---|---|
| 40 | 1,06 | 0,53 / 1,60 / 2,99 | 2,30 |
| **60** | **0,866** | **0,36 / 1,09 / 2,20** | **1,56** |
| 90 | 0,707 | 0,24 / 0,73 / 1,58 | 1,05 |
| 120 | 0,612 | 0,18 / 0,55 / 1,23 | 0,79 |

**Naměřené horní meze přírůstků za jízdy** (2D, zbytek proti nejlepší odometrii, 14 jízd ≥ 300 s, 13. 10.) [N]:
- 1 s: 0,06–0,13 m;
- 10 s: 0,31–0,79 m;
- 60 s: 0,75–1,7 m;
- slabá GPS, 10 s: 17. 9. 1,31 m, Kolo 3a 1,56 m, 27. 9. 1,45 m.

**Proč V1 τ = 60 s:** je to největší τ, při kterém model v bodě ekvivalence pokryje shora (majorizuje) všechny publikované horní meze, včetně Kola 3a při PDOP ~2,3 [O, návrh 2]. Kratší τ je konzervativnější vůči přírůstkům, ale zvyšuje dráhu ve stání. Delší τ dává víc informace, ale zvyšuje putování. Výhrady:
- (i) Mez pro Kolo 3a stojí na jeho PDOP. Při 1,8 by vyšlo τ ≤ 46 s. Proto krok A3 páruje PDOP po jízdách.
- (ii) Majorizace ve dvou zpožděních k důkazu konzervativnosti nestačí. Krok A3 ověří **dominanci PSD** modelu nad horní obálkou PSD z dat v pásmu 1/300–1/2 Hz.
- (iii) **Známé porušení:** stání 2. 9. (PDOP 3,7, noc a stísněné podmínky). Tam leží PSD modelu pod pravdou na periodách pod ~5 min [O, oponent: při ω 0,05 rad/s model 124 proti pravdě 311 m²s]. Hlídají to kritéria NIS po koších PDOP.
- (iv) Kompromis proti putování ve stání (§ 5).

| parametr | V1 | sweep (jen dev) | původ |
|---|---|---|---|
| τ | 60 s | 40, 90, 120 (vždy s k = 30/√(20τ)) | majorizace (§ 2.2); stání `T_d` ≥ ~30–46 s [N] |
| k (σ_e / DOP) | 0,866 m | S0 ×{0,5; 2} při nejlepším τ, **s bílou kontrolou** (§ 9.3) | kotva S0 = dnešek; data: stání 2. 9. ≥ 0,94, 1. 10. ≥ 0,1–0,25 (spodní meze) |
| σ_w (bílá) | 0,05 m × γ | 0,02; 0,15; 0,3 × γ | horní mez 0,03–0,065 m [O]; rezerva na latenci a rameno antény je v Q (GM-1 nadsazuje D(1 s) 0,25 m na osu proti ≤ 0,04–0,09 m), ne v σ_w |

### 2.3 Proč GM-1, a ne GM-2 nebo dvě složky

- **GM-2 sedí na data líp:** na autokorelaci stání 2. 9. dává kriticky tlumený GM-2 (T 11,5 s) SSE 0,0013, nejlepší GM-1 (τ 27,5 s) 0,028 [O, ověřeno oběma oponenty].
- **Do filtru ale GM-2 nepatří.** Tvrdil by, že sousední fixy jsou přesné na centimetr (`D(0,1 s)` ~ 0,01 m), a do filtru by tak vpustil latenci razítka, rameno antény i dvojí započtení s Dopplerem.
- **GM-1 je na krátkých škálách vůči hladší pravdě konzervativní** (spektrum 1/f² proti 1/f⁴).
- **Kdy GM-2 přijde na řadu:** jen jako fit v měřidle, do filtru až tehdy, když GM-1 neprojde bělostí inovací na 10–30 s (kritérium c).
- **Dvě složky** jen tehdy, když strukturní funkce ve stání (krok A2) ukáže koleno.

## 3. Měření `GPS/position`

### 3.1 Tvar

Se zapnutým stavem posílá mapper místo 2D `PositionMeasurement` **dvě skalární měření** nové třídy `GpsAxisMeasurement : IMeasurement` (Measurements.cs):
- `h = x[axisIdx] + γ·x[errIdx]`, `H[axisIdx] = 1`, `H[errIdx] = γ`, `R = (σ_w·g)²`;
- osa X s `ε_x`, osa Y s `ε_y`;
- index mimo stav vyhodí výjimku (jako `ScalarStateMeasurement.BiasIndex`);
- `Source = "GPS/position"` u obou, aby filtry `keep` a hold-outy podle prefixu `GPS/` fungovaly beze změny. Nové jméno by je tiše minulo.

**Bez stavu zůstává 2D `PositionMeasurement` bit po bitu jako dnes.** `AxisOffsetMeasurement` (koridor) se nemění.

**Proč dvě skalární, a ne 2D s vektorovým limitem:**
- Pro diagonální R a lineární H je sekvenční update **exaktně** roven 2D (hlídá test).
- `MaxPositionStep` dnes platí jen pro skalár (Ekf.cs ř. 172), takže jádro `Ekf` se nemusí měnit.
- Součet NIS obou sekvenčních kroků je přesně χ²(2) společného měření, takže analyzátory dostanou invariantní NIS sečtením dvou záznamů.
- Cena: v `MeasurementInfo` a v `MeasurementDiagMsg` jsou dva záznamy na fix. Počty fixů se dělí dvěma, a to se zapíše do hlavičky `gpsab`.

### 3.2 DOP

DOP do Q dát nejde (`ProcessNoise` vidí jen stav a konfiguraci, ocas okna se přepočítává), proto vstupuje přes H a R:
- `g = max(1, PDOP)`, když `gpsdopsigma=true` a PDOP > 0, jinak `g = 1` (neznámá hodnota není špatná, stejně jako dnes). Pole `Hdop` u u-bloxu nese PDOP (uBloxGps.cs ř. 73–76).
- **V1, `GpsErrorDopMode.Gain`:** `γ = g`. Ekvivalence s dneškem drží při každém konstantním DOP, takže slabá GPS (17. 9.) dostane σ_e 6–10 m, což sedí na p50 9,7 m [N]. Tím je splněna podmínka oponenta „provoz“ A(PDOP) ≥ 90·PDOP².
- **Varianta V1r, `Noise`:** `γ = GpsErrorRefDop = 2,0` je konstanta, DOP škáluje jen σ_w. Ukazuje, jak přehnaně sebejistý je model s konstantní σ_e při špatném DOP (návrhy 1 a 4).
- **Varianta V1hyb (návrh 3), jen na přání autora:** σ_e konstantní do DOP_ref 3, nad ním bílá nadstavba `gpsposstd²·(PDOP² − 9)` v R.
- **Známý artefakt V1:** při změně PDOP se predikce fixu posune o `(g⁺ − g⁻)·ε̂`, typicky 0,15–0,3 m [E]. Skutečná změna chyby je ale nezávislý přírůstek ~`k·√(g⁺² − g⁻²)`, tedy ~0,9 m na osu při 1,6 → 1,9 [O]. Četnost změn konstelace změří krok A4. Je-li častá, přibude ve fázi 3b přechod (`r = min/max(g)`, `Var = k²(1 − r²)`), který potřebuje háček `PreTransition` v `Ekf.UpdateStep`.

### 3.3 Kadence, brána, limit

- **Kadence:** všech 10 Hz, bez decimace. Korelaci nese stav.
- **Brána:**
  - Ve V1 žádná (`GateThreshold = null`); brána kvality `gpsminsat` / `gpsmaxdop` zůstává.
  - **Nikde Reject.** Tvrdá brána na měření s chybovým stavem by zahodila právě ta rezidua, která má stav pojmout.
  - Soft χ²(1) 10,83 na osu jen jako varianta V1g. Rozhodne inventura skoků, které projdou branou kvality (A4), a vnesení G3. Pozor: Soft při malém S z trvalého velkého rozporu udělá měření se σ ≈ |ν|/3,3 a pohlcení do ε zpomalí (test G3).
- **Limit posunu pózy (ve V1):**
  - `MaxPositionStep = GpsPositionSlew · clamp(Δt; 0,02; 0,2 s) / √2` na každé osové měření. Součet dvou kroků je tak ≤ slew·Δt.
  - `GpsPositionSlew` = 0,5 m/s (stejně jako `corridorslew`).
  - Δt je doba od posledního vydaného fixu v mapperu. Nuluje se při skoku času vzad (seek) a při inicializaci.
  - Strop Δt 0,2 s (ne 1 s jako u koridoru) drží jeden fix po výpadku na ≤ 0,1 m, tedy pod tolerancí `PoseJumpDetector` 0,5 m na snímek.
  - `MaxStep` se nenastavuje.
  - **Chování:** limit tlumí celou korekci (§ 0, bod 4). V ustálené jízdě je K_p na fix ~3–6 % [E: Q_p ≈ 4·10⁻⁴ m² proti γ²Q_ε ≈ 6,5·10⁻³ m² za 0,1 s], takže limit nezabírá. Po výpadku nebo při velkém P_pp korekci rozloží (5 m za ~10 s). Spolu s `corridorslew` může vzniknout sesuv až ~1 m/s, a ten měří G11.
- **`GPS/speed` a `GPS/heading` se nemění.** Doppler je z téhož přijímače, takže hrozí dvojí započtení, odhadem +6–56 % informace o v [O, návrh 2] (riziko R6).

### 3.4 Latence a rameno antény (nemodelované)

- **Razítko** je čas přijetí, efektivní posun fixu −0,44 až +0,08 s [N 11. 10., blok 4]. Při ustálené jízdě ho ε pojme jako podélný ofset. V zatáčce se tento vektor otočí: až ~1 m za ~5 s při 1,7 m/s [O], tedy ~1,3σ přírůstku. Krok A5 změří latenci přenosu z `FixTime`. Vyjde-li posun soustavně |τ| > 0,3 s nebo jitter p95 − p5 > 0,1 s, přidá se v přehrání emulace `--gpsepoch` a samostatné téma „razítko z epochy v HAL“. Do ε to nepatří.
- **Rameno antény:** změří ho krok A6 regresí fixů při otáčení na místě, autor ho změří metrem. Vyjde-li ≥ 0,1 m, doplní se do h deterministický člen R(θ)·ℓ jako známá geometrie (fáze 3b), ne jako stav.

## 4. Inicializace

- **Nové API** `AsyncFusionEngine.InitializePositionFromGps(double x, double y, double fixStd, double pdop, DateTime t)`:
  - **bez stavu ε** je totožné s `InitializePosition(x, y, fixStd, t)`;
  - **se stavem** po osách: p = z, ε = 0, `P_pp = k²γ² + fixStd²`, `P_pε = −γk²`, `P_εε = k²`, ostatní korelace p a ε jsou nulové, θ atd. se nemění. Platí `Var(p + γε) = fixStd²`, takže první fix se nezapeče do p ani se nezapočte dvakrát.
  - **Implementace:** přetížení `InitializeAxesLocked(t, indices, values, Matrix<double> block)`. Stávající volání předají diagonálu, takže jsou bitově stejná.
  - γ počítá engine z vlastní konfigurace: `FusionConfig.GpsErrorGain(pdop)`, jedno místo pro mapper i engine.
- **`InitializePosition`** (`start=`, teleport) se zapnutým stavem navíc resetuje ε na (0, k²) a vynuluje vazby. Jinak by další fix měl inovaci −γê. Poloha ze `start=` je známá vůči mapě, takže P_pε = 0 je tu správně.
- **Mapper, první použitelný fix:** se stavem `InitializePositionFromGps(x, y, σ_w·g, PDOP, t)`, bez stavu jako dnes (`cfg.GpsPosStd`). Pak `yield break` jako dnes.
- **Robotour, depo** (RobotourMission ř. 439–440): `fusion.InitializePositionFromGps(local.X, local.Y, max(rozptyl, 0,3 m), pdopPrumer, t)`.
  - Mise si v okně 5 s povede průměr PDOP.
  - `IPositionInitializer` (MissionSeams.cs) dostane výchozí metodu rozhraní, která volá `InitializePosition`, takže testovací fake se nemění.
  - Pětisekundový průměr korelovanou chybu nevidí (`T_d` ≫ 5 s). Sdružený blok to započte poctivě.
  - LLA depa zůstává průměrem GPS (rozhodnutí autora). Rozdíl ~k·g ≈ 1,4 m proti dojezdovému poloměru 3 m.
- **Repliky:** `FusionReplayReport.RunVariant` (větev `MissionMsg`) a `GyroKolaReport` ř. 187 přejdou na nové API s posledním PDOP před `MissionMsg`.
- **Slabý první fix:** 27. 9. proběhla inicializace na fixu se 4 družicemi a PDOP 4,0, ten ležel 4,3–4,7 m od osy proti 0,4 m 18. 9. na témže místě [N].
  - S γ = 4 je σ_p ~3,5 m, tedy poctivá. Pozdější opravu řídí S0, stejně jako dnes.
  - Usazování (návrh 3) ve V1 není. Jeho zdůvodnění bylo mylné a sdružená inicializace drží poctivou nejistotu.
  - Ověří to vnesení „slabý start“ a skutečný záznam 172546 (kritérium d6). Varianta V1us přibude, jen když kritérium neprojde.
- **Seek a nový engine** začnou z apriorního stavu (0, k²). Perzistence žádná.

## 5. Stání

- **ε se predikuje dál** (doznívá, P_εε → k²), p drží odometrie a `PositionNoiseFloor` 1e-4 m²/s (beze změny).
- **Putování při stejném S0 roste s τ:** τ 60 → ~0,19–0,22 m/min RMS posunu proti 0,13 u V0 [O-1D a oponent]. Je to cena za zisk z přírůstků. Kritérium (b) ho omezí.
- **Varianta vynechání v klidu:** pole `GpsPositionRestSkip` (FusionConfig, bez klíče, nezávislé na stavu).
  - Ve V1 je vypnuté (§ 0, bod 8). Varianty: V1s = V1 + vynechání a **V0fs = V0f + vynechání bez fáze 3** (nejmenší možná oprava vady 1).
  - **Klid** = kola stojí ≥ `StillMinDurationSec` 0,5 s, průměr gyra za 0,5 s < 0,5 °/s, **a k tomu GPS rychlost < `GpsMinSpeed`, nebo chybí**. Poslední podmínka je kvůli dávkám nulových rychlostí kol za jízdy (`hw-motor-davka-po-zaseku`) a kvůli přenášení robotu.
  - Inicializace prvním fixem proběhne i v klidu. `GPS/speed` a `GPS/heading` se vydávají jako dnes.
  - **Implementace:** sledování kol a gyra (`AktualizujKola`, `PridejGyro`) běží, když `StillRateStd > 0 || GpsPositionRestSkip`. Vydání `Odo/still` zůstává podmíněné jen `StillRateStd > 0`, takže odometrie se nemění bit po bitu. Detekce se rozdělí na `JeKlid(t)` (čistá detekce) a `JeKlidProGps(t, gps)`.

## 6. Koridor a posun mapa–GPS

- **Koridor měří `n·p` vůči mapě** (`AxisOffsetMeasurement`), k ε se dostane jen přes P_pε. Co pak ε nese:
  - **příčně při aktivním koridoru:** `γε̂` = chyba GPS + posun mapa–GPS (GPS od osy sítě p50 1,0–1,4 m 29. 9. a 2,6 m 17. 9. [N]) + případná chyba přiřazení hrany + příčná chyba mrtvého odhadu;
  - **podélně:** chyba GPS + latence·v + rameno antény + podélná chyba mrtvého odhadu.
- **Rámec p zůstává mapový** (rozhodnutí 20. 8. 2026). Téma `lok-korelace-posun-jako-stav-ekf` zůstává odložené a v registru se jen propojí odkazem („souvisí“, ne `ceka_na`).
- **Mezera koridoru:**
  - kratší než τ: ê drží posun a p zůstává v rámci mapy;
  - delší než τ: ê dozní a GPS stáhne p rychlostí 1/S0, tedy jako dnes. Po návratu koridoru drží kroky `corridorslew` 0,5 m/s.
- **Chybné přiřazení** (souběžná ulice 24,5 m [N]): koridor drží p a ε̂ pojme ~24 m/γ. GPS ho nevetuje (dnes taky ne), hlásí ho alarm (fáze 3b).
- **Kalibrace postavené na dnešní P je nutné přeměřit:**
  - `EdgeAssociator` čte marginální P[X,Y]. Podlahy 3 m většinou dominují, ověří se přes `assocreplay`.
  - `corridorslew` a `corridorstd` vznikly 1-D modelem s P_lat (`CorridorStdReport`), takže se přepočítají s V1 (G16).
  - Únik do `OdomPose` (blok 10).
- **ê je zároveň odkladiště nemodelovaných chyb mrtvého odhadu:**
  - `Odo/speed` (σ 0,05 m/s, bílá, 91 Hz) říká filtru, že dráhu zná na ~4 cm/min [O]. Skutečné měřítko je po opravě razítek 1,000–1,002 (0–0,18 m/min při 1,5 m/s), v záznamech 1,9 % (~1,7 m/min).
  - Kompas (5° při 1 Hz) dává σ_θ ~0,6° proti biasu 2–4° [N].
  - Přírůstky GPS proto skončí převážně v ê (podélně skoro celé, příčně ~85 % [O, oponent]).
  - **Odtud plyne:** A/B nad emulovanou opravou razítek (§ 9.6), test úniku G7, varianta V1+bc a práh alarmu z dat.

## 7. Výstupy

- **`SensorErrors`:** `gps_err_x`, `gps_err_y` (`StateLayout.GpsErrorXName/YName`), hodnota ε [m/DOP] a σ.
  - `RobotStateMsg` zůstává ve verzi 3 a formát se nemění, P_pε je v `Covariance`.
  - Záznam naroste o ~2 kB/s [O, návrh 1].
  - Fyzikální chyba je γ·ε. γ si analyzátor bere z proudu `GPSState`.
- **Telemetrie** (`TelemetryColumns.cs` ř. 97–114): sloupce „chyba GPS x [m/DOP]“, „chyba GPS y [m/DOP]“ a „σ chyby GPS [m/DOP]“. Přibude pomocná funkce v metrech, dnešní ř. 541–561 umí jen rad a rad/s. `StateSigma` se nemění.
- **Trace při startu** (`ApplyErrorStateParams`): „Fuze: chyba GPS polohy jako stav ANO (Gauss–Markov 0,87 m/DOP, τ 60 s, bila 0,05 m/DOP, limit 0,5 m/s); gpsposstd se nepouziva.“ Nový soubor bez diakritiky.
- **`MeasurementInfo`** dostane `Innovation` (double[]) a `InnovationVar` (diagonála S), jen v paměti. `MeasurementDiagMsg` se nemění. Je to potřeba pro bělost (G5) a sd(z) (G2).
- **Fáze 3b (až po přijetí, před první jízdou):**
  - **`GpsErrorAlarm`** (`ARBot.Common/Diagnostics`, sourozenec `CompassBiasAlarm`):
    - volá se v `ControlLoop` hned za `compassBiasAlarm.Check(rs)` (ř. 384);
    - začátek |ε̂|/k > 3 aspoň 30 s, konec < 2 po 30 s [E; pod modelem je P(|ε|/k > 3) ≈ 1,1 %];
    - text: „GPS nesouhlasí s pózou o X m (σ Y) už Z s: špatně přiřazená cesta, posun mapy, porucha GPS, nebo chyba odometrie či kompasu“;
    - jen Trace přes `PoruchaHlasic`, chování fúze nemění;
    - prahy se doladí z dat (G13), výčet v `DiagnostikaPoruchTests` se rozšíří.
  - **Web** (`WebStatus` ř. 1193–1208 a 1469): „σ fixu σ_w·g“, „korelovaná σ k·g (τ)“, „‖γε̂‖ ± σ“, oranžový řádek při alarmu a případně „GPS poloha v klidu nepoužita“.
  - Opravit zastaralé texty u `depothdop` (pi-provoz.cfg ř. 30, ParamRegistry.cs ř. 589).

## 8. Parametry a profil

| pole `FusionConfig` (sekce chybových stavů) | výchozí | klíč | původ |
|---|---|---|---|
| `GpsErrorState` | false | **`ekfgpserr`** (Bool, vzor `ekfcompassbias`) | pravidlo autora 24. 11. |
| `GpsErrorTauSec` | 60 | — | § 2.2 |
| `GpsErrorStdPerDop` (k, zároveň P0) | 0,866 | — | kotva k = 30/√(20τ) |
| `GpsErrorWhiteStdPerDop` (σ_w) | 0,05 | — | horní mez bílé složky |
| `GpsErrorDopMode` | `Gain` (enum Gain/Noise) | — | § 3.2 |
| `GpsErrorRefDop` | 2,0 (jen Noise) | — | typický PDOP sady 1,4–2,3 |
| `GpsPositionSlew` [m/s] | 0,5 (0 = bez limitu) | — | jako `corridorslew` |
| `GpsPositionSlewDtMax` [s] | 0,2 | — | § 3.3 |
| `GpsPositionGate` (Soft χ²(1) na osu) | 0 = žádná | — | varianta V1g 10,83 |
| `GpsPositionRestSkip` | false (i se stavem) | — | § 5 |

- **Pomocné metody** `FusionConfig.GpsErrorGain(double pdop)` a `GpsWhiteStd(double pdop)` jsou jediné místo pro mapper, engine i web. `Validate`: τ > 0 a konečné, k > 0, σ_w > 0. Konstruktor `EKFModel` ověřuje τ.
- **Klíč:** jen jeden nový, `ekfgpserr` (ParamRegistry, sekce fúze, s XML dokumentací; `doc/configuration.md`). Ostatní hodnoty jsou pole pro A/B jako ve fázi 2 a ladí se volbami `gpsab`.
- **Význam `gpsposstd`:** se `ekfgpserr=true` se pro měření ani inicializaci nepoužije, Trace to řekne. Bez stavu má dnešní význam. Kombinaci s 30 m proto není nutné zakazovat.
- **Přenos:** `ARBotRuntime.ApplyErrorStateParams` (ř. 2161) přenese klíč. `FusionReplayReport.BuildFusionConfig` čte `f.GpsErrorState = GetB(c, "ekfgpserr", false)`, záznam bez klíče jel bez stavu. Tím `--set=ekfgpserr=true` poběží ve všech reportech.
- **Profily se do A/B nemění.** Při zapnutí v jednom kroku:
  - `ekfgpserr=true` v `pi-provoz.cfg` a `track_hv.cfg`;
  - **`pi-freerun.cfg`** `gpsposstd` nemá, takže dnes platí 1,5 m, tedy konfigurace, která 2. 9. ujížděla. FreeRun záznamy 25. 9. a 1. 10. přitom jely s 30 m z jiného profilu [N 25. 11.]. Je potřeba ho sladit;
  - `simulace-freerun.cfg` nechat vypnutý, protože virtuální GPS má bílý šum;
  - přepsat komentáře u `gpsposstd` (pi-provoz ř. 112–139), „MĚŘICÍ REŽIM / 10⁵–10⁶“ (ř. 142–150) a `depothdop` (ř. 30);
  - `ProfilyVRepuTests` ohlídá, že provozní profily mají `ekfgpserr` shodně.

## 9. Validace (jen přehráním záznamů)

### 9.1 Zásady

1. **Vynechání zdroje:** veličina, která slouží jako reference, nesmí vstoupit do žádné z porovnávaných variant.
2. **Párové rozdíly V1 − V0f nad týmiž daty.** Konstantní bias reference se tím odečte.
3. **Známá odpověď:** vnesení do zaznamenaných fixů a do odometrie (vzor `headingOffset` z M8).
4. **Stání = pravda zadarmo:** poloha je konstanta. Stání se pozná z kol, gyra a GPS rychlosti (`RestWindows`), ne z odhadu.
5. **Pre-registrace:** parametry a prahy se zmrazí na dev sadě a zapíšou do plánu § 3. Test sada se spustí jednou.
6. **Nejdřív měřidlo:** M10, determinismus a kalibrace stání (A11) ještě bez kódu fáze 3.
7. **Povinná bílá kontrola se stejným S0:** zisk se připíše struktuře, jen když varianta GM porazí i bílý model se stejnou dlouhodobou autoritou (`gpsposstd_eq = k·√(20τ)`, v kotvě = 30, při S0 × c je to 30·√c). Vyšší S0 je dosažitelné i bez fáze 3 (`gpsposstd=3` drift půlil [N 11. 10.]), a to je přesně směr vady 1.

### 9.2 Reference a jejich nezávislost

| ref. | měří | nezávislá ve variantách | slabina |
|---|---|---|---|
| R_S stání (kola + gyro + GPS rychlost) | poloha = konstanta | všech | málo oken ≥ 60 s (2–4 jízdy) |
| R_C ‖kamera − mapa‖ příčně (blok 2) | příčná poloha vůči mapě | bez koridoru (-nc) | nese chybu mapy a kamer; v párovém rozdílu se odečte |
| R_M odstup od osy sítě (blok 3) | příčná poloha | -nc | posun mapa–GPS 1,0–2,6 m a jízda v pravé polovině, takže se neodečte lineárně |
| R_K kurz koridoru ze zaznamenaných `RoadCorridorMsg` | kurz | -nc | chyba azimutu mapy a yaw kamer, −0,6 až +3,3° na jízdu [N 24. 11.] |
| R_D Doppler kurz (≥ 0,8 m/s, přímočaře) | kurz | bez `GPS/heading` i `GPS/speed` (-h) | tentýž přijímač: shoda s R_K je nutná, ne postačující; Kolo4 −2,06 ± 12,04° [N] |
| M6 klid, M3 hold-out kurzu | kurz | všech | málo oken |
| R_F vynechaný fix | p + γε | hold-out bloky | jen kalibrace, ne zisk |
| R_O tvar proti V-DR v rámci robotu | tvar za 10 a 30 s | všech | V-DR má vlastní chybu; jen informativně |
| R1 směr posunu GPS | kurz | žádná | kontaminovaná už dnes (sonda 27. 9.: 0,76 → 0,18° při `gpsposstd` 1,5 [N 25. 11.]); jen návaznost |

### 9.3 Varianty

- **Základ:**
  - V0 jak jelo (M10);
  - **V0f** = V0 + `FixOdometryTiming`, základ všech kritérií;
  - V0fs = V0f + vynechání v klidu;
  - V0w = `gpsposstd=1.5` (závorka silné bílé GPS);
  - V0eq(c) = `gpsposstd=30·√c` (bílá kontrola);
  - V-DR bez `GPS/*` a bez koridoru.
- **Fáze 3:**
  - **V1** = τ 60, k 0,866, σ_w 0,05, Gain, sdružená inicializace, limit 0,5 m/s, bez brány, bez vynechání;
  - V1s = + vynechání v klidu;
  - V1g = + Soft 10,83;
  - V1L = bez limitu;
  - V1r = DOP jen v R;
  - V1hyb = hybrid z návrhu 3, volitelně;
  - V1us = usazování, jen při selhání d6.
- **Sweep jen na dev:** V2τ (τ 40 / 90 / 120 v kotvě), V3S (S0 ×{0,5; 2} při nejlepším τ, vždy s V0eq(c)), V5w (σ_w 0,02 / 0,15 / 0,3).
- **Dvojice s vynecháním zdroje:** -nc (V0f, V0eq, V1), -h (V0f, V1).
- **Informativní:** V1+bc (`ekfcompassbias`), pak zopakovat `kompasab` fáze 2 se zapnutou fází 3 a s R_D a R_K místo R1.
- **Data:** primárně s `FixOdometryTiming` (všechny záznamy jsou před `9afb50c`, dráha z kol nadsazená ~1,9 %). Syrová data jen pro M10 a kritérium (l).

### 9.4 Vnesení se známou odpovědí

Háček `gpsTransform: Func<GPSState, GPSState>` v `RunVariant`, ve větvi `SensorStateBase` před mapperem. Vytvoří kopii fixu s posunutou lat/lon přes `GeoReference.ToLocal/ToLLA`, případně se změněným `Hdop`; `null` znamená fix zahodit. Druhý háček `measTransform` pro odometrii a kompas.

| vzor | tvar | správná odpověď |
|---|---|---|
| skok⊥ / skok∥ | schod 3 m v polovině jízdy; zvlášť ve stání ≥ 60 s | p se skoro nehne, γê skok pohltí |
| pulz | 15 m na 2 s za jízdy | p ≤ 0,3 m, návrat |
| výpadek | fixy zahozené 120 s a 300 s | krok p na fix ≤ limit, konvergence |
| konst 5 m | posun od startu, včetně inicializace (posun mapa–GPS) | s koridorem p⊥ drží, γê⊥ → 5 m; bez koridoru jako V0f |
| konst 24 m kolmo | souběžná ulice | koridor drží p, alarm (3b) |
| slabý start | prvních 120 s posun 8 m·e^(−t/60 s) a PDOP kopie ×2,5 | p dokonverguje nejhůř jako V0f |
| GM δ | 1 m / 60 s izotropně, 3 seedy | únik do p `L_p` a vazba na kurz c [°/m] |
| sinus | 3 m, periody 60 / 150 / 600 s | přenosová funkce, informativně |
| měřítko | `Odo/speed` × 1,02 od 120 s | kolik jde do ê a kolik do p (test úniku, ne zisku) |
| kompas | `IMU/heading` + 3° ve variantách -h | informativně |

### 9.5 Metriky (nový report `ARBot.Analyze gpsab`, strojové řádky `G1|…`)

- **G1 stání** (okna ≥ 30 a ≥ 60 s, otáčení vyřazené gyrem):
  - (a) dráha p̂ [m/min] v definici A1;
  - (b) putování = RMS posunu p̂ za 60 s;
  - (c) max |p̂(t) − p̂(začátek)|;
  - (d) podíl bloudění fixu pohlceného γê;
  - (e) skok po rozjezdu |Δp̂(0–5 s) − Δodo|.
- **G2 kalibrace predikce fixu:** bloky 60 s s `GPS/position` a 60 s bez ní, dvě fáze; koše 0–1 / 1–5 / 5–10 / 10–30 / 30–60 s. Pro V1 `z = (fix − p̂ − γê)/√(H P Hᵀ + R)`, pro V0 dvě normalizace. Log score slouží jen k výběru τ mezi kalibrovanými variantami.
- **G3 vnesení:** Δp̂ a Δ(γê) v 0,1 / 1 / 10 / 60 / 300 s, rozložené podél a napříč hrany; doba pohlcení do ê; Δθ; `NewJump`.
- **G4 kurz:** R_K (-nc), R_D (-h), M6, M3; R1 jen informativně.
- **G5 konzistence:** NIS χ²(2) na fix (součet dvou os) po koších PDOP (≤ 1,5 / 1,5–2,5 / 2,5–4 / > 4) a zvlášť stání proti jízdě, |ω| > 0,3 rad/s (rameno), |a| > 0,3 m/s² (latence) a okolí změny PDOP > 0,2; ACF normovaných inovací na 1 / 10 / 30 s; podíl `StepLimited`.
- **G6 úniky:** `OdomPose` (blok 10); `b_c` ve V1+bc.
- **G7** úniky z vnesení měřítka.
- **G8** R_M.
- **G9** R_O.
- **G10** R_C, hlavní metrika zisku.
- **G11 skoky a sesuvy:** `NewJump`, mazání gridu, sesuvy = |Δp̂ − Δodo| za 5 a 10 s nad 1 a 2 m.
- **G12 měřidlo:** M10; bitová shoda `ekfgpserr=false`; dva totožné běhy.
- **G13** alarm, offline počet epizod nad zdravými jízdami a nad vnesením 24 m.
- **G14** doba přehrání a alokace.
- **G15 dominance PSD:** model proti horní obálce z kroku A3.
- **G16 koridor a přiřazení:** přijato, `StepLimited`, `AmbiguousEdge`, `EdgeTooFar`, `assocreplay`.
- **G17 slabá GPS, „neuškodit“ polohově:** R_M, skoky, konvergence.

### 9.6 Sady záznamů

- **dev** (sweep): `records/test/20260918-154028`, `-20260925-142428`, `-20260927-172546` (první ~3 min na 4–5 družicích při PDOP 3,9–4,0, slouží i pro G17), `-20260929-150844`, `records/Robotour2026/Kolo3b`.
- **test** (jednou, po zmrazení): `20260923-143515` (bez koridoru), `20260925-144658`, `Kolo4`, `20260929-151634`, `20261001-152906`.
- **rozšířený test, jen polohové metriky:** `20260912-124738` a `20260916-164926`. Kompas tam byl 14.–17. 9. zasažený kabely, takže bez G4.
- **stání:** PreKolo 19. 9. (244 s), Kolo4 (276 s), Kolo3b, okna z `154028`. `records/20260902-222601` (390 s, PDOP 3–9) jen přes `--konfig=vychozi` (A11).
- **slabá GPS:** `20260917-160558`, `-161234` (ne `161759`, to je magcal); `20260927-172546` (prvních 180 s); Kolo3a.
- **extrém VPE:** `20260923-144934`, jen „neuškodit“ v kurzu.
- **otáčení (rameno antény):** `20260910-170809`, `20260912-131024`, `20260929-151634` (otáčení v klidu v 15:16).
- **mimo:** `20260918-155329` a `Kolo2` (registr je vede jako zakázané, `.idx.bad`); `20261001-144638` (skok enkodérů v 15:15:41).

### 9.7 Statistika a rozpočet

- **Jednotka vzorku je jízda.** Jedna jízda nese jen `doba/(2·T_d)` nezávislých vzorků [N 13. 10.].
- **Intervaly:** blokový bootstrap s bloky 120 s (≥ 2τ), 1 000 opakování, 90% CI. Přesahuje-li CI práh na obě strany, výsledek je „nerozlišeno“.
- **Rozpočet:**
  - dev ~30 přehrání na jízdu, test ~25;
  - rozměr stavu 7 proti 5 znamená ~2× alokací a ~2,7× práce na maticové součiny [O];
  - pro srovnání: `kompasab` trvá 48 s na 20 přehrání nejkratší jízdy v Debug [N 25. 11.];
  - celkem 2–4 h v Debug [E]. Pouštět z Release x64, dva procesy souběžně.

### 9.8 Kritéria přijetí

Platí na test sadě, párově proti V0f, a schválí je autor **před** spuštěním testu.

- **(a) Měřidlo:**
  - M10 V0 proti záznamu p90 kurz ≤ 0,014° a poloha ≤ 0,01 m;
  - `ekfgpserr=false` bitově shodné s dneškem (test);
  - dva běhy bitově shodné;
  - A11: V0w nad stáním 2. 9. dá dráhu 5,5 ± 1 m/min.
- **(b) Stání (G1)**, každé okno ≥ 60 s:
  - putování ≤ max(0,3 m/min; 2× V0f);
  - dráha ≤ V0f + 0,1 m/min;
  - max výchylka ≤ max(0,5 m; V0f + 0,2 m);
  - skok po rozjezdu p90 ≤ max(0,5 m; V0f + 0,2 m).
- **(c) Kalibrace (G2, G5):**
  - pooled sd(z) po 30 a 60 s v 0,7–1,4 (n ≥ 50 na horizont) a ≤ 1,6 na každé test jízdě;
  - střední NIS χ²(2) v 0,6–3,0 na ≥ 4 z 5 jízd a ≤ 4 v každém koši PDOP s ≥ 500 fixy;
  - NIS > 13,82 u ≤ 2 % fixů mimo 10 s po inicializaci nebo výpadku;
  - |ρ| normovaných inovací ≤ 0,3 na 10 s i 30 s, jinak GM-2 nebo větší σ_w;
  - G15 bez porušení na jízdách. Porušení ve stání 2. 9. se jen hlásí.
- **(d) Vnesení (G3):**
  1. skok 3 m za jízdy: |Δp̂| za 1 s ≤ 0,2 m, za 10 s ≤ V0f + 0,1 m, γê pohltí ≥ 70 % do 10 s;
  2. pulz: max |Δp̂| ≤ 0,3 m a ≤ V0f + 0,1 m, |Δθ| ≤ 0,3°;
  3. výpadek: krok p na fix ≤ limit + 0,01 m, do 30 s po návratu ≤ 0,5 m od V0f;
  4. konst 5 m s koridorem: p⊥ ≤ 0,5 m, dokud koridor měří, γê⊥ = 5 ± 1 m do 120 s; bez koridoru odezva p do 20 % V0f (kontrola kotvy S0);
  5. GM δ: `L_p` ≤ V0f + 0,1, c ≤ 1 °/m;
  6. slabý start: |p̂ − p̂ bez vnesení| po 300 s ≤ max(1 m; V0f + 0,3 m).
- **(e) Skoky (G11):**
  - `NewJump` a mazání gridu ≤ V0f na každé test jízdě;
  - sesuvy > 1 m za 5 s ≤ V0f + 10 %;
  - `StepLimited` u GPS ≤ 1 % fixů na zdravých jízdách bez vnesení.
- **(f) Kurz (G4):**
  - R_K (-nc) i R_D (-h): |p50| ne horší o > 0,3°, p90 o > 0,5° na žádné jízdě;
  - M6 ≤ +0,3°; M3 ≤ 1,1× V0f;
  - extrém a slabá GPS ≤ +1°.
- **(g) Koridor (G16):**
  - přijato ≥ 95 % V0f;
  - `AmbiguousEdge`, `EdgeTooFar` a `StepLimited` ≤ +10 %;
  - žádné nové přiřazení na jinou cestu.
- **(h) Úniky:**
  - `OdomPose` ≤ 2 % p90 a ≤ 2× V0f;
  - s V1+bc platí kritéria fáze 2 (a)–(e) (informativně, rozhodne autor).
- **(i) Slabá GPS (G17):** R_M p90 ≤ V0f + 0,3 m; skoky ≤ V0f.
- **(j) Zisk** (aspoň jedno, jinak **nezapínat**):
  - G10 p90 lepší o ≥ max(0,2 m; 15 %) na ≥ 3 z 5 jízd a nikde horší o > 0,2 m;
  - **nebo** R_K i R_D shodně lepší |p50| / robustní sd o ≥ 0,3° (medián přes test), nikde horší o > 0,3°.

  Musí platit i proti V0eq(c) téže S0. Predikce fixu ani |p − GPS| za zisk neplatí.
- **(k) Citlivost:** (b)–(g) drží pro τ ×{0,67; 1,5} a σ_w ×{0,4; 3} kolem vybraného bodu (na dev).
- **(l) Syrová data:** (a), (d) a (e) platí i bez `FixOdometryTiming`.
- **(m) Výkon:** přehrání v Release x64 ≤ 1,6× V0f. `perf` na Pi až před první jízdou, před zapnutím v profilu.

**Výsledek:** bez (j) „neutrální“ (nezapínat), bez (d) nebo (k) jen „podmíněně“. Poté rozhoduje autor.

## 10. Kroky

### (A) Měřit před implementací (stávající kód, případně malý kód jen v `ARBot.Analyze`)

- **A0 go/no-go:** `ARBot.Analyze gps <záznam>` (blok A1) nad PreKolo, Kolo4, Kolo3b a `20260918-154028`, které jely s 30 m. Dá dráhu ve stání, K a τ. Otevřený krok registru `lok-gps-casova-korelace` „ověřit násobek“.
- **A1** inventura přehratelných záznamů: doba, sekundy nad 0,8 m/s, okna stání ≥ 30 a ≥ 60 s bez otáčení, PDOP p50/p90/p99, družice p50/min, zda šel koridor do fúze, třída kompasu z fáze 2.
- **A2** strukturní funkce ve stání **bez odečtu průměru** `D_s(Δ) = E|fix(t+Δ) − fix(t)|²` pro Δ 0,1–120 s, po oknech s mediánem PDOP. Výstup: sklon log D (1 = GM-1, 2 = hladký), koleno, stálost D/PDOP². Nový blok v `GpsReport`.
- **A3** za jízdy párová strukturní funkce zbytku proti **opravené** odometrii (`FixOdometryTiming`, kola + gyro) po jízdách a koších PDOP, Δ 1–120 s. Je to horní mez D(Δ) a horní obálka PSD. Výstup: tabulka majorizace (τ, k) v kotvě a kontrola dominance PSD (G15). TCH s Dopplerem jen jako dolní mez. **Je-li přípustný interval τ prázdný, mění se tvar modelu (dvě složky), ne čísla.**
- **A4** inventura skoků fixu, které projdou branou kvality: počet, velikost proti odometrii (> 1 / > 5 / > 50 m), trvání, souvislost se změnou počtu družic nebo PDOP. K tomu četnost změn PDOP > 0,2 za minutu. Rozhodne o V1g a o fázi 3b.
- **A5** latence: `TimeStamp − (UtcTimeOfDay + offset)`, kde offset = minimum rozdílu v okně. Rozdělení, jitter, drift; spolu s blokem 4 (`predstih --fixodo`).
- **A6** rameno antény: proložit fixy detrendované polynomem modelem R(ψ)·ℓ při otáčení na místě.
- **A7** příčný posun mapa–GPS po hranách ze zaznamenaných `RoadCorridorMsg` proti GPS: rozdělení, maximum, skok na přechodu hran. Kalibruje očekávané |γê| s koridorem a práh alarmu.
- **A8** sonda kontaminace R1 (`kompasab --set=gpsposstd=5`, resp. `1.5` nad celou sadou) a shoda R_D s R_K po jízdách. Určí, kde je kritérium (f) rozhodnutelné.
- **A9** `fusionreplay --set=gpsposstd=1.5` (bloky 2, 3, 4, 8, 10) nad dev jako závorka: které metriky na sílu GPS vůbec reagují.
- **A10** doba přehrání a determinismus (Release x64, Kolo3b a `20260925-144658`, dva totožné běhy).
- **A11** po úpravě `Prepare` (`--konfig=vychozi`) přehrát 2. 9. s V0w. Má vyjít dráha ~5,5 m/min (kalibrace měřidla stání).

**Rozhodovací bod po A** (autor):
- (i) A0 dá dráhu > 0,3 m/min nebo putování > 0,2 m/min → nejdřív V0fs jako samostatná oprava vady 1;
- (ii) A3 dá neprázdný interval τ → pokračovat s GM-1;
- (iii) autor potvrdí pokračování s vědomím, že zisk bude nejspíš malý.

### (B) Implementace s testy

Pořadí: B0 → B5, ověřit `dotnet build` / `dotnet test -p:Platform=x64` i build `-p:Platform=OrangePI`, ratchet `dotnet run tools/komentare.cs --check`.

- **B0 `ARBot.Analyze`, infrastruktura bez modelu:**
  - `Sample` dostane `Ex, Ey, ExStd, EyStd, Pxx, Pxy, Pyy, PpeX, PpeY` (přes `TryGetSensorError` a `Covariance`);
  - háčky `gpsTransform`, `measTransform` a `onGpsFix(gps, engine)` v `RunVariant`;
  - `--fixodo` (`FixOdometryTiming`), `--konfig=vychozi` v `Prepare`, předvolby `keep` pro -h, -nc, V-DR a hold-out;
  - kostra `gpsab` s G1, G11 a G12 nad V0, V0f, V0fs, V0w, V0n a V-DR.
- **B1 `ARBot.Common/Fusion`:**
  - `StateLayout`: konstanty jmen, `GpsErrorX/Y` (−1), `From`, `ErrorStates()`;
  - `FusionConfig`: pole z § 8, `GpsErrorGain`, `GpsWhiteStd`, `Validate`;
  - `EKFModel`: kontrola τ v konstruktoru, `InitialCovariance`, `PredictState`, `JacobianF` a `ProcessNoise` přes `GpsErrorDecay(dt)`, bez normalizace;
  - `GpsAxisMeasurement` v `Measurements.cs`;
  - `AsyncFusionEngine`: blokové `InitializeAxesLocked`, `InitializePositionFromGps`, reset ε v `InitializePosition`, `MeasurementInfo.Innovation` a `InnovationVar`.
  - Bez stavu se nesmí změnit ani bit.
- **B2 `DefaultMeasurementMapper`:**
  - `FromGps`: sdružená inicializace, dvě osová měření, γ a σ_w, `MaxPositionStep` z Δt, nulování Δt, volitelná Soft brána, volitelné vynechání v klidu;
  - rozdělení detekce klidu (§ 5);
  - komentář 5 Hz opravit na 10 Hz.
- **B3 mise:** `IPositionInitializer.InitializePositionFromGps` jako výchozí metoda rozhraní; `RobotourMission` (průměr PDOP v okně, volání nového API); repliky v `RunVariant` a `GyroKolaReport`.
- **B4 runtime a UI:** `ParamRegistry.EkfGpsErr` (`ekfgpserr`) s XML dokumentací, `ApplyErrorStateParams` a Trace, `doc/configuration.md`, sloupce v `TelemetryColumns`, `BuildFusionConfig`.
- **B5 `gpsab`** (partial `FusionReplayReport.Gps.cs`, `Program.cs`):
  - volby: `gpsab <záznam> [--set=k=v] [--fixodo] [--varianty=…] [--tau=] [--k=] [--s0=] [--white=] [--dop=gain|noise] [--slew=] [--gate=] [--restskip=0|1] [--holdout=60] [--vnes=skok,pulz,vypadek,konst,ulice,slabystart,gm,sinus,meritko,kompas] [--seed=] [--csv=]`;
  - souhrn `gpssouhrn <adresář>` (vzor `m8souhrn`): kritéria (a)–(m), u každého projde / neprojde / nerozlišeno, s bootstrap CI;
  - bloky A2, A3, A4, A5 a A6 v `GpsReport`.
- **Testy** (nový `GpsErrorStateTests` s hlavičkou třídy, která odkáže na id v registru; rozšířit `SensorErrorStateTests` a `PositionInitAndMapperTests`; bez XML u metod):
  1. Výchozí konfigurace má 5 složek, golden replay sedí na 0,000° a mapper vydá jedno 2D měření se σ 30 × DOP.
  2. Pořadí indexů a jmen: jen ε (5, 6), všechny tři fáze (5, 6, 7, 8).
  3. GM: bez měření konverguje P_εε k k², a = exp(−dt/τ), při v = 0 se nezmrazuje.
  4. `GpsAxisMeasurement` (Predict, Jacobian s γ): index mimo stav vyhodí výjimku.
  5. Dvě osová měření jsou rovna jednomu 2D (s ε i bez, tolerance 1e-12). Součet NIS = χ²(2) společného.
  6. Mapper:
     - se stavem vydá 2× `GPS/position` se správnými indexy, σ = σ_w·g a `MaxPositionStep = slew·clamp(Δt)/√2`;
     - Δt se nuluje při skoku času vzad a při inicializaci;
     - PDOP 0 dá g = 1.
  7. Vynechání v klidu:
     - kola stojí, gyro klidné a GPS rychlost < 0,3 → bez polohy;
     - nulová kola, ale GPS rychlost ≥ 0,3 → poloha jde;
     - inicializace proběhne i v klidu;
     - s `StillRateStd = 0` se nevydá `Odo/still`.
  8. `InitializePositionFromGps` nastaví přesný blok a `Var(p + γε) = fixStd²`, bez stavu je bitově shodná s `InitializePosition`. `InitializePosition` se stavem resetuje ε.
  9. Syntetická jízda s pravdou GM-1 (σ 0,6·g, τ 60 s) a přesnou odometrií 600 s: corr(γê, e) ≥ 0,9, střední NIS 2 ± 30 %, bílý model se stejným S0 je na RMS(p − pravda) horší nebo stejný.
  10. Ustálená jízda + skok 5 m: krok p na fix ≤ limit + 1e-6, γê pohltí ≥ 70 % do 10 s.
  11. Výpadek 120 s s driftem mrtvého odhadu 5 m: krok na fix ≤ limit, do 30 s ≤ 0,5 m.
  12. Konstantní posun GPS proti `AxisOffsetMeasurement` (koridor): ê se příčně naučí posun, p drží osu.
  13. `RobotourMission` volá nové API s PDOP (fake).
  14. Registr: `ekfgpserr` je ve výchozím stavu false a má popis.
- **B6 dokumentace:**
  - plán § 3 přepsat (opravy z § 0, model, kritéria);
  - `ekf-fusion.md`, `configuration.md`;
  - `decisions.md`: význam ε, `gpsposstd` se stavem ignorovaný, proč ve V1 není vynechání v klidu;
  - registr `ukoly.yaml`: krok v `lok-bias-senzoru-jako-stav-ekf`, odkazy na `lok-gps-casova-korelace` a `lok-korelace-posun-jako-stav-ekf`; pak `dotnet run tools/ukoly.cs` a hned `dotnet run tools/menu.cs` a dořešit VAROVÁNÍ;
  - DevLog, `komentare.md`.
  - Commit jen na pokyn autora.

### (C) A/B nad záznamy

1. **Na dev:** V0 / V0f / V0eq / V-DR a jejich -nc a -h dvojice, potom sweep V2τ, V3S (s V0eq(c)), V5w, V1r, V1s, V1g, V1L a vnesení. Kalibrace měřidla (a) proběhne dřív.
2. **Výběr bodu:** jen mezi variantami, které splní (c) a G15, a jen pokud splní (b), (d) a (e). Mezi nimi rozhodne nejvyšší log score predikce fixu po 30 s hold-outu (nesmí být nejhorší na 10 a 60 s). Při shodě v šumu vyhrává kratší τ. Změna S0 proti kotvě jen tehdy, když se na ≥ 2/3 dev jízd zlepší **zároveň** kalibrace i G10 a porazí V0eq(c); je to samostatné rozhodnutí autora.
3. **Pre-registrace:** parametry a prahy zapsat do plánu § 3.
4. Test sada jednou, potom slabá GPS, extrém a syrová data (l).
5. `kompasab` fáze 2 znovu se zapnutou fází 3 a s R_D a R_K.
6. Tabulka do plánu § 3 a verdikt (přijato / podmíněně / neutrální = nezapínat).

### (D) Fáze 3b (jen po přijetí)

- alarm, web a profily (§ 7, § 8);
- `perf` na Pi a mikrobenchmark Predict + Update pro n = 5 / 7 / 9;
- podle A4 přechod DOP v `Ekf`;
- podle A6 člen ramene antény;
- podle A5 razítko z epochy.

## 11. Katalog poruch (kontrolní seznam testů)

| porucha (doklad) | pojistka ve V1 | ověření |
|---|---|---|
| slabý první fix: 4 družice, PDOP 4, 4,3–4,7 m od osy (27. 9.) | sdružená inicializace, poctivá σ přes γ | d6, G17 nad `172546` |
| skok nebo pulz fixu za jízdy | limit 0,5 m/s, brána kvality (Soft jen ve V1g) | d1, d2, A4 |
| výpadek a znovuzískání fixu | limit, strop Δt 0,2 s | d3 |
| slabá GPS: 4–6 družic, DOP 7–12 (17. 9.) | γ = PDOP drží S0 jako dnes | i, G5 po koších |
| změna konstelace / skok PDOP | žádná (artefakt 0,15–0,3 m [E]) | G5 okolí změn, A4 → 3b |
| posun mapa–GPS 1–2,6 m s koridorem | správné chování (ε ho pojme) | d4, A7 |
| chybné přiřazení hrany (24,5 m) | alarm (3b) | G13, vnesení „ulice“ |
| mezera koridoru > τ | `corridorslew` po návratu | G10, G16 |
| latence −0,44 až +0,08 s | Q GM-1 (0,25 m za 1 s na osu) | G5 podle |a|, A5 |
| rameno antény při otáčení | ε pojme | G5 podle |ω|, A6 |
| nadsazené měřítko kol 1,9 % | `FixOdometryTiming` | G7, (l) |
| únik do kurzu a `b_c` | — | d5 (c), V1+bc |
| volající zapomene na ε | `InitializePosition` resetuje ε | test 8 |
| `gpsposstd=30` spolu se stavem | se stavem se ignoruje | Trace, test |
| výkon na Pi | měřit před zapnutím | (m), 3b |
| přenesený robot | GPS rychlost ruší klid (jen u V1s), alarm | — |

## 12. Rizika

- **R1 Tvar a parametry stojí na horních mezích.**
  - `T_d` za jízdy změřit nejde. Mez pro τ stojí na PDOP Kola 3a.
  - Ve špatném prostředí (2. 9.) je PSD modelu pod pravdou. Na multipath bude model přehnaně sebejistý a korelovanou chybu přenese do θ a p. Hlídají to G5 po koších PDOP, G15 a případně V1g.
- **R2 DOP vysvětlí jen část rozdílů.** PDOP se mezi body mění ~8×, σ ~30× [E]. Regrese chyby proti DOP v repozitáři není. Léčbou je `hAcc` v nových záznamech.
- **R3 ê je odkladiště chyb mrtvého odhadu** (§ 6). Alarm proto může hlásit bias kompasu nebo měřítko kol. Fáze 3 a 4 na sobě závisí.
- **R4 Kontaminace referencí.** R1 je vyřazená. R_D sdílí přijímač, R_K mapu a kamery, rozhoduje jen jejich shoda. Fáze 3 mění, z čeho se `b_c` učí, takže A/B fáze 2 se musí zopakovat.
- **R5 Málo dat.** 5 test jízd, okna stání ≥ 60 s jen na 2–4 jízdách, nejlepší stání (2. 9.) jen s vnější konfigurací. Robot se po opravě změní (PLA, sklopené kamery, kabely, razítka). Bez (j) se nezapíná.
- **R6 Dvojí započtení s Dopplerem** (+6–56 % informace o v [O]).
- **R7 Vynechání v klidu** (jen varianta) vyrábí skok po rozjezdu [O-1D]. Bez něj je putování ~1,5–1,7× V0.
- **R8 Meze přehrání.** Reprojekce `CorridorSource`, uzavřená smyčka navigace, mrkev a detektor B se nepřehrávají. Limit kroku a strop Δt jsou proto pojistky konstrukcí.
- **R9 Sesuvy** až ~1 m/s (GPS a koridor dohromady). Souvisí s `lp-grid-posun-pomalou-korekci` a `lp-uvaznuti-v-zatackach` (1. 10.: 1,5–2,2 m za 5–10 s [N]). Měří G11.
- **R10 Simulace nic neověří.** `VirtualGps` má bílý šum, 5 Hz a konstantní HDOP. GM kanál by ověřil jen cestu runtime (web, alarm), ne parametry.
- **R11 Výkon:** stav o 7–9 složkách a ~317 měření/s na zařízení [O] není na Pi změřený.
- **R12 Nic z toho neběželo na robotu.** Ověřuje se jen buildem, testy a přehráním.
