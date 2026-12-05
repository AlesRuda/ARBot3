# Detekce objektů (lidé, zvířata, lavičky, roboti…)

**Stav (5. 12. 2026):** jen **offline měřidlo** — `ARBot.Analyze objekty` pustí předtrénovaný
detektor nad barevnými snímky ze záznamu a řekne, co a na jakou vzdálenost dnešní kamery vidí.
Za běhu robotu nic nedetekuje. Registr: `vid-detekce-objektu`.

## Proč a odkud to vzešlo

Otázka autora: *dala by se na Orange Pi pustit neuronka, která rozpozná dopravní značky a bude
sledovat další objekty v prostoru (lidi, zvířata, roboty, lavičky, popelnice)?* Výkonově ano
(NPU RK3588 má volné třetí jádro, segmentace z obou kamer stojí ~8 % jádra na kameru, viz
[semantic-segmentation.md](semantic-segmentation.md)). Rozhodující ale je, **kam míří kamery**:
obě D435 jsou sklopené k zemi kvůli sjízdnosti (`Profile`: sklon −20,2° / −18,6°, výška 0,52 m),
takže nad horizontem je jen úzký pruh obrazu. Odhad z geometrie byl, že dopravní značku (spodní
hrana ~2 m) neuvidí vůbec a člověka blízko jen jako nohy. Tohle měřidlo to ověřuje na skutečných
snímcích — dřív, než se cokoli kupuje nebo dává na NPU.

## Model

**YOLOX-S** (Megvii, **Apache-2.0**), oficiální `yolox_s.onnx` z releasu 0.1.1rc0, COCO 80 tříd,
vstup 640×640. Stahuje se, **v gitu není** — URL a SHA-256 v [models/README.md](../models/README.md).
Proč ne YOLOv8 (AGPL-3.0 proti MIT repu) a proč mimo git: [decisions.md](decisions.md), 5. 12. 2026.

Kód je v `Src/ARBot.Common/Vision/Detection/`:

| soubor | co dělá |
|---|---|
| `YoloxDecoder.cs` | letterbox (B, G, R, 0..255 **bez normalizace**, obraz vlevo nahoře, výplň 114), rozbalení výstupu `[1, N, 85]` po krocích 8/16/32, NMS po třídách — bez ONNX Runtime, takže testovatelné bez modelu a použitelné i pro výstup z NPU |
| `YoloxOnnxDetector.cs` | sezení ONNX Runtime + buffery (CPU) |
| `CocoClasses.cs` | jména 80 tříd COCO (anglicky — jsou to identifikátory, `--tridy=person,bench`) |
| `ObjectDetection.cs` | jedna detekce (třída, skóre, obdélník v pixelech snímku) |

K tomu `ColorPixelTo3D.ColorRay` / `GroundPoint` — paprsek barevného pixelu v rámci robotu a jeho
průsečík s rovinou země (vzdálenost za dosahem hloubky). Testy: `YoloxDecoderTests`,
`ColorPixelTo3DTests`.

⚠️ **Kontrakt předzpracování je opsaný z referenční implementace YOLOX** (`demo/ONNXRuntime`),
ne odhadnutý: modely do verze 0.1.0 normalizovaly RGB mean/std a s tímhle kódem by tiše dávaly
horší detekce, ne chybu. Ověřeno okem na snímcích (notebook 0,96, batoh, kolo, lidé).

## Měřidlo `ARBot.Analyze objekty`

```bash
dotnet run --project Src/ARBot.Analyze -p:Platform=x64 -- objekty --adresar=records/Robotour2026 --krok=1 --vlakna=8 --csv=objekty.csv --png=objekty-png
```

Snímky s krokem `--krok` sekund **na kameru** (sousední snímky 30 fps by jen opakovaly totéž),
zamrzlý stream se přeskočí. Ke každé detekci:

- **vzdálenost H** z hloubky: medián vodorovné vzdálenosti bodů 7×7 ve vnitřní polovině obdélníku,
  z bodů aspoň 0,1 m nad zemí, je-li jich dost (vnitřek obdélníku člověka trefuje i zem za ním);
  dosah 0,6–8 m jako `ColorPixelTo3D`;
- **vzdálenost Z**: spodní hrana obdélníku promítnutá na rovinu země — jen když spodek není
  uříznutý. Použije se H, jinak Z;
- **výška horní hrany** obdélníku nad zemí v té vzdálenosti (u uříznutého objektu = kde ho okraj
  obrazu usekl);
- **uříznutí** nahoře / dole / bokem: hrana do **10 px** od okraje obrazu (YOLOX hrany regresí,
  neořezává je — člověk, ze kterého jsou vidět jen nohy, má horní hranu typicky 2–10 px pod
  okrajem);
- **epizoda** = třída, která v předchozím vybraném snímku téže kamery nebyla.

Výpis: po kamerách (počet snímků, čas inference **na tomto PC**, řádek horizontu podle montáže
ze záznamu), tabulka tříd, blok *celý vs. uříznutý nahoře* a blok *zem − hloubka* (jak věřit Z).
`--csv=` řádek na detekci, `--png=` snímky s obdélníky (první snímek prvních `--pngnatridu` epizod
každé třídy).

⚠️ **Snímky s lidmi do repa nepatří** — jsou to diváci, kolemjdoucí, děti. PNG z `--png=` nechávej
mimo git.

⚠️ Projekce je **ta ze záznamu**, tedy jak počítal runtime: levá kamera má do opravy
`vid-leva-kamera-hlavni-bod` barvu proti hloubce posunutou o 23–28 px a jízdy od 29. 9. 2026 mají
obě D435 sklopené o ~2,4° víc, než říká `Profile` (`hw-naklon-robotu-od-29-9`) — to jde do Z
i do výšky horní hrany.

## Výsledky — Robotour 2026 (19. 9. 2026, 10 jízd)

Změřeno 5. 12. 2026, `--adresar=records/Robotour2026 --krok=1` (snímek za sekundu na kameru):
levá 3 481 snímků, pravá 3 644, zamrzlých přeskočeno 16 / 7. Jízdy jsou z doby **před**
sklopením kamer (29. 9.), montáž z `Profile` tedy platí. Horizont podle montáže je v **řádku 21**
(levá) a **42** (pravá) z 480 — nad horizontem je 4 %, resp. 9 % výšky obrazu.

### Lidé: vidět jsou nohy, celý člověk až desítky metrů daleko

Člověk je na **53 %** snímků levé a **58 %** pravé kamery (park plný diváků a týmů), 5 712 / 5 519
detekcí, skóre p50 0,66 / 0,72. Detektor ho najde i z pouhých nohou. Výška horní hrany obdélníku
nad zemí podle vzdálenosti (obě kamery):

| vzdálenost | detekcí | uříznuto nahoře | z hloubky (H) | horní hrana p10 / p50 / p90 [m] |
|---|---|---|---|---|
| < 2 m | 998 | 80 % | 83 % | 0,43 / 0,56 / 0,62 |
| 2–4 m | 1 078 | 88 % | 87 % | 0,56 / 0,62 / 0,72 |
| 4–8 m | 2 764 | 83 % | 72 % | 0,50 / 0,71 / 0,93 |
| 8–15 m | 2 287 | 76 % | 12 % | 0,54 / 0,83 / 1,16 |
| 15–30 m | 1 679 | 85 % | 0 % | 0,87 / 1,08 / 1,71 |
| ≥ 30 m | 1 374 | 82 % | 0 % | 1,47 / 2,63 / 5,63 |

Do 15 m je tedy vidět člověk **nejvýš po pás** (horní hrana p90 1,16 m), do 4 m jen **po kolena**
— to je strop zorného pole, ne vlastnost člověka. Z geometrie: celý stojící dospělý (1,7 m) se do
obrazu vejde až od **~17 m** (pravá) a **~35 m** (levá). Těch 251 „celých“ lidí s horní hranou nad
1,4 m je **všech 251 z pravé kamery**, 22–170 m daleko a malých 40–60 px.

„Neuříznutý nahoře“ přitom **neznamená celý**: z 1 866 takových detekcí má 1 576 horní hranu pod
1,2 m. Na snímcích jsou to **lidé v podřepu u robotů** (start, Kolo 2), **sedící na lavičkách**
a zblízka **ruce a boty obsluhy**, které strčí do záběru z boku nebo zespodu (prsty před objektivem
detektor pozná jako člověka se skóre 0,57; hloubka je pod dosahem, takže vzdálenost 1,35 m je zem
za nimi).

### Ostatní třídy

| třída | detekcí L / P | vzdálenost p50 L / P [m] | poznámka |
|---|---|---|---|
| bench | 328 / 187 | 5,2 / 6,7 | lavičky v parku; zblízka uříznuté opěradlo (levá 39 %) |
| bicycle | 65 / 147 | 6,5 / 2,4 | kola zaparkovaná u trati i projíždějící |
| motorcycle | 73 / 102 | 6,7 / 5,6 | na prohlédnutých snímcích kolo u okraje záběru a zblízka kabelový buben |
| car | 67 / 95 | 10,1 / 8,9 | auta u parku; roboty mezi nimi neověřené |
| truck | 40 / 37 | 2,3 / 3,6 | ověřeno okem: dvakrát **robot jiného týmu** (0,70 na 1,3 m, 0,38 na 1,6 m), jindy skutečná dodávka u trati (2,7 m) |
| dog | 45 / 16 | 4,4 / 12,9 | psi diváků; 20 + 11 epizod |
| chair | 341 / 21 | 7,4 / 6,3 | levá: stojany na kola u budovy (7,4 m po celou dobu stání) |

Třída „robot“ v COCO není — jiný robot se občas ozve jako `truck`, ale tatáž třída padne i na
skutečnou dodávku, a **malé roboty u země nenajde vůbec** (na startu Kola 2 stojí dva v záběru bez
detekce).

**Falešné detekce** jsou hlavně zblízka (~1 m) a nízko: `bird` / `kite` / `airplane` (listí na
dlažbě), `bear` (**stín člověka s robotem** na zemi, skóre 0,71), `cow` / `horse` / `elephant`
(vzdálené tmavé skvrny v trávě). Zblízka při obsluze: QR kód na papíře jako `laptop`, tablet
v držáku jako `traffic light`, telefon jako `remote` / `cell phone`. **Dopravní značka ani
`stop sign` nepadla ani jednou.**

### Jak věřit vzdálenosti

Kde je obojí (0,6–8 m), je **Z − H** v mediánu −0,05 / −0,02 m (−3,5 % / −0,7 %), takže průmět na
zem není vychýlený — ale p10 / p90 je −1,8 / +2,3 m a **p90 relativní chyby 62 / 84 %**. Za 8 m už
hloubka nic nedá (lidé 8–15 m jen 12 % z H, dál 0 %) a zbývá Z s citlivostí `dd/dθ = d²/h`: 1° chyby
sklonu dá **3,4 m** na 10 m a **13,5 m** na 20 m. Vzdálenosti nad ~15 m v tabulkách jsou proto řád,
ne číslo (horní hrana „5,6 m“ u lidí ≥ 30 m je chyba Z). ⚠️ **Z navíc předpokládá rovnou zem**: louka
v parku stoupá, takže skvrna v trávě, která je desítky metrů daleko, vyšla Z na **4,5 m**.

Inference YOLOX-S 640×640 na vývojovém PC (CPU, 8 vláken) **~270 ms** na snímek (při souběžném
zatížení 315 ms) — údaj jen o tomhle měřidle, na NPU Orange Pi neměřeno.

### Závěr

- **Dopravní značky dnešní kamery nevidí** a neuvidí — nad horizontem jsou 4–9 % obrazu, spodní
  hrana značky (~2 m) se do záběru dostane až v desítkách metrů. Na značky by byla potřeba **další
  kamera mířící vodorovně** (nebo výš); tohle měřidlo by na ní šlo pustit beze změny.
- **Lidi, psy, lavičky a kola detektor najde spolehlivě, i když z nich vidí jen spodek** — jako
  „pozor, je tu někdo“ do ~8 m (kde je i hloubka) by to fungovalo hned. Tvar celého člověka
  (směr pohybu, gesto) z těchto kamer nebude.
- **Roboty a popelnice COCO nezná** — tam by byl nutný vlastní trénink (třídy *robot*, *popelnice*,
  *kužel*…) na snímcích z našich kamer; anotace by šla předvyplnit modelem s otevřeným slovníkem
  (YOLO-World a spol.) a jen opravit.
- Na robotu by inference šla na **třetí, volné jádro NPU** (jádra 0 a 1 drží segmentace kamer),
  ⚠️ cena za snímek a převod YOLOX do RKNN nejsou změřené.
