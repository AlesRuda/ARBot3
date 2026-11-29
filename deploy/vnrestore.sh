#!/bin/bash
# ---------------------------------------------------------------------------------
# Obnova konfigurace VN100 podle referencniho exportu + ULOZENI DO FLASH.
#
# ⚠️ TENHLE SKRIPT ZAPISUJE DO SENZORU. Diagnostika je jinde (vnprobe.sh, jen VNRRG).
# Delici cara je zamerna: konfigurace zeleza se meni vedome, ne vedlejsim ucinkem
# nejakeho mereni.
#
# NACPAK: 6. 9. 2026 se zjistilo, ze senzor ma heading mode RELATIVE misto ABSOLUTE
# (registr 35). V Relative neni yaw kurz k severu, ale k tomu, kde senzor nabehl -
# takze kurz robota byl o 59 stupnu vedle. Viz doc/imu-and-frames.md.
#
# POUZITI (sluzba musi byt zastavena, jinak port drzi ona):
#   sudo systemctl stop arbot
#   ./vnrestore.sh /dev/ttyUSB0            # heading mode -> Absolute, palubni HSI -> Off
#   ./vnrestore.sh /dev/ttyUSB0 --mag      # navic obnovi kalibraci magnetometru z exportu
#   ./vnrestore.sh /dev/ttyUSB0 --clearmag # navic VYMAZE kalibraci magnetometru (jednotkova)
#   ./vnrestore.sh /dev/ttyUSB0 --magcal 1.12,0.007,...  # navic zapise ZADANOU kalibraci
#                                          # (12 cisel za VNWRG,23, presne jak je tiskne
#                                          #  `ARBot.Analyze magcal --bref=<|B| z registru 21>`)
#   sudo systemctl start arbot
#
# --magcal je cesta, jak zapsat kalibraci SPOCITANOU ZE ZAZNAMU bez dalsiho vyjezdu:
# mise magcal ji v poli odmitla (10. 9. 2026, rozptyl sklonu - brana pozdeji zrusena),
# ale surove pole v zaznamu je, takze report da tahz 12 cisel, ktera by zapsala mise.
# ⚠️ Normuj na |B| z registru 21 SENZORU (po magmodel= je to WMM, 10. 9. 2026 = 0,4897 G),
# ne na default reportu 0,4818 - jinak VPE porovnava |B| proti jine referenci.
#
# ⚠️ --mag ZAPISUJE ROK STAROU KALIBRACI z ARBot2 (export 8. 7. 2026). Plati pro
# tehdejsi zelezo kolem senzoru; na dnesnim robotu muze byt jina. Spravne se ma
# kalibrace ZMERIT ZNOVU otacenim robotu. Proto to NENI vychozi chovani.
#
# ⚠️ A NAMERENE 6. 9. 2026: na dnesnim robotu je ta stara kalibrace HORSI NEZ ZADNA.
# Jeji tvrde zelezo (-0,274 G vodorovne 0,280 G) je VETSI nez vodorovna slozka
# zemskeho pole (~0,20 G), takze do mereni vnese body-fixed vektor silnejsi nez
# signal - kompas pak prestane reagovat na otoceni. Zmereno nad zaznamy:
#   bez kalibrace  (20260906-082403): IMU yaw - GPS kurz  sd  9,7 deg
#   s kalibraci    (20260906-153657): IMU yaw - GPS kurz  sd 118,3 deg
# Proto je tu --clearmag: vrati registr 23 na jednotkovou matici a nulovy bias.
#
# ⚠️ VNWNV uklada CELOU sadu registru, jak je prave ted v RAM - tedy i to, co do ni
# zapsal driver pri startu (ADOR=0 v reg 06 a binarni vystup 1 v reg 75). Je to
# neskodne (driver si je stejne pise pri kazdem startu), ale flash se tim v techto
# polozkach rozejde s exportem.
#
# ⚠️ Zapis do flash jde overit jen ZPETNYM CTENIM - registr se cte z RAM, ne z flash.
# Skutecny test je az VYPNUTI A ZAPNUTI robota.
#
# OD 29. 11. 2026 JSOU VE FLASH DVA NETOVARNI REGISTRY, ktere tenhle skript NEPISE, ale jeho
# VNWNV je z RAM ulozi znovu (po zapnuti je RAM = flash), takze zustanou:
#   25 kalibrace akcelerometru  1.00050,-0.00080,0.00006,-0.00080,1.00047,-0.00105,0.00006,
#                               -0.00105,1.00263,0.0559,0.0053,0.7704  (bias 79 mg v ose z)
#   40 VPE Gyro Basic Tuning    6,6,6,4,4,4,0,0,0  (VAngularWalk 6 misto tovarnich 8)
# Zapsal je tools/vnbench.cs flash na PC (doc/imu-and-frames.md, "Laborator 29. 11. 2026").
# Skript je proto i vypisuje; kdyby tu byly tovarni hodnoty (1,0,0,...  resp. 8,8,8,4,4,4,0,0,0),
# senzor je mezitim nekdo vratil (VNRFS, vymena senzoru).
# ---------------------------------------------------------------------------------
set -euo pipefail
DEV=${1:-/dev/ttyUSB0}
MAG=${2:-}
MAGCAL=${3:-}
OUT=/tmp/vnrestore.raw

if [ "$MAG" = "--magcal" ]; then
    # 12 cisel oddelenych carkou, desetinna TECKA (VN cte jen tu). Kontrola tvaru, ne hodnot:
    # o smyslu cisel rozhodl report (verdikt POUZITELNE), ne tenhle skript.
    if ! [[ "$MAGCAL" =~ ^-?[0-9]+(\.[0-9]+)?(,-?[0-9]+(\.[0-9]+)?){11}$ ]]; then
        echo "--magcal chce 12 cisel oddelenych carkou (desetinna tecka), dostal: '$MAGCAL'"
        exit 3
    fi
fi

if [ ! -e "$DEV" ]; then echo "NENI $DEV"; exit 1; fi
if fuser "$DEV" >/dev/null 2>&1; then
    echo "POZOR: port drzi jiny proces (zastav sluzbu: sudo systemctl stop arbot):"
    fuser -v "$DEV"
    exit 2
fi

stty -F "$DEV" 115200 raw -echo -echoe -echok -crtscts min 1 time 0

: > "$OUT"
timeout 25 cat "$DEV" > "$OUT" &
CATPID=$!
sleep 0.5

cks() { local s="$1" c=0 i n; for ((i=0;i<${#s};i++)); do printf -v n '%d' "'${s:$i:1}"; c=$(( c ^ n )); done; printf '%02X' "$c"; }
send() { local body="$1"; printf '$%s*%s\r\n' "$body" "$(cks "$body")" > "$DEV"; sleep "${2:-0.4}"; }

echo "=== PRED zapisem ==="
send "VNRRG,35"; send "VNRRG,23"; send "VNRRG,44"; send "VNRRG,08"; send "VNRRG,25"; send "VNRRG,40"
sleep 0.3
grep -ao "\$VN[A-Z]\{3\},\(35\|23\|44\|08\|25\|40\)[^*]*\*[0-9A-Fa-f]\{2\}" "$OUT" | sort -u || echo "  (zadna ASCII odpoved - senzor mlci nebo je v binarnim rezimu)"

MARK=$(stat -c %s "$OUT")

# --- POTVRZENI -------------------------------------------------------------------
# ⚠️ Zmena konfigurace senzoru a hlavne ZAPIS DO FLASH je nevratny zasah do zeleza.
# Do 15. 9. 2026 se delal bez ptani, takze staciloe spustit skript a bylo hotovo -
# a protoze chybelo i `set -e`, po selhani dreivejsiho prikazu se do flash ulozil
# POLOVICATY stav. U senzoru, jehoz spatna konfigurace uz stala nekolik vyjezdu
# (doc/imu-and-frames.md), je to nejdrazsi mozna ticha chyba.
#
# Skriptovane pouziti: VNRESTORE_ASSUME_YES=1 ./vnrestore.sh ...
echo
echo "=== CO SE ZAPISE ==="
echo "  port:        $DEV"
echo "  registr 35:  1,0,1,1  (heading mode ABSOLUTE)"
echo "  registr 44:  0,1,5    (palubni HSI VYPNUTA, jako v exportu)"
case "$MAG" in
    --mag)      echo "  registr 23:  kalibrace magnetometru z exportu ARBot2 (rok stara!)" ;;
    --clearmag) echo "  registr 23:  VYMAZANI kalibrace (jednotkova matice, nulovy bias)" ;;
    --magcal)   echo "  registr 23:  $MAGCAL" ;;
    "")         echo "  registr 23:  beze zmeny" ;;
    *)          echo "NEZNAMY prepinac '$MAG' (cekam --mag / --clearmag / --magcal)"; exit 3 ;;
esac
echo "  pak VNWNV = ULOZENI DO FLASH (nevratne, prezije vypnuti)"
echo

if [ "${VNRESTORE_ASSUME_YES:-}" = "1" ]; then
    echo "VNRESTORE_ASSUME_YES=1 - zapisuji bez ptani."
elif [ ! -t 0 ]; then
    # Neinteraktivni beh se NEPOTVRZUJE automaticky: u zapisu do flash je bezpecnejsi
    # odmitnout nez hadat, ze to tak clovek chtel.
    echo "Neinteraktivni beh - zapis do flash se nepotvrdil."
    echo "Kdyz to tak opravdu chces: VNRESTORE_ASSUME_YES=1 $0 $*"
    exit 4
else
    printf 'Zapsat tohle do senzoru a ulozit do FLASH? Napis ANO: '
    read -r ODPOVED
    if [ "$ODPOVED" != "ANO" ]; then
        echo "Zruseno - do senzoru se nezapsalo nic."
        exit 4
    fi
fi

# --- ZAPIS -----------------------------------------------------------------------
# Reg 35 VPE Basic Control: Enable=1, HeadingMode=0 (Absolute), FilteringMode=1, TuningMode=1.
send "VNWRG,35,1,0,1,1"

# Reg 44 Magnetometer Calibration Control: HSIMode=0 (Off), HSIOutput=1 (NoOnboard), rate 5 -
# stav z exportu. Pridano 25. 9. 2026: mise magcal do te doby ukladala do flash (VNWNV)
# DRIV, nez HSI vypnula, takze senzor od kalibrace 17. 9. startoval s bezici palubni HSI
# ($VNRRG,44,1,1,5). TN002 kap. 5.2 to vede mezi pricinami ujizdejiciho kurzu.
send "VNWRG,44,0,1,5"

if [ "$MAG" = "--mag" ]; then
    # Reg 23 Magnetometer Compensation z exportu vn100-2026-7-8-nastavei z arbot2.sencfg:
    #   C = [(1.222; 0.005; 0.01)(0.002; 1.175; -0.012)(-0.004; -0.017; 1.081)]
    #   B = (-0.274; -0.058; 0.076)
    send "VNWRG,23,1.222,0.005,0.01,0.002,1.175,-0.012,-0.004,-0.017,1.081,-0.274,-0.058,0.076"
elif [ "$MAG" = "--clearmag" ]; then
    # Zadna kompenzace: jednotkova matice, nulovy bias. Tovarni stav - a podle mereni
    # z 6. 9. 2026 na tomhle robotu lepsi nez stara kalibrace z ARBot2 (viz hlavicka).
    send "VNWRG,23,1,0,0,0,1,0,0,0,1,0,0,0"
elif [ "$MAG" = "--magcal" ]; then
    # Kalibrace spocitana ze zaznamu (ARBot.Analyze magcal), stejny tvar jako pise mise:
    # radky C, pak bias; VN aplikuje C*(m - b). Viz doc/plan-vn100-kalibrace.md.
    send "VNWRG,23,$MAGCAL"
fi

# Ulozeni do flash. Trva ~1 s a senzor pritom neodpovida.
send "VNWNV" 3.0

echo "=== PO zapisu (zpetne cteni) ==="
send "VNRRG,35"; send "VNRRG,23"; send "VNRRG,44"; send "VNRRG,08"; send "VNRRG,27"
send "VNRRG,25"; send "VNRRG,40"
sleep 0.5

kill $CATPID 2>/dev/null || true
wait $CATPID 2>/dev/null || true

tail -c +"$MARK" "$OUT" | grep -ao "\$VN[A-Z]\{3\}[^*]*\*[0-9A-Fa-f]\{2\}" | sort -u || echo "  (zadna ASCII odpoved po zapisu)"
echo
echo "Heading mode ma byt 35,1,0,1,1 a HSI 44,0,1,5; 25 a 40 beze zmeny (od 29. 11. 2026 netovarni,"
echo "viz hlavicka). Skutecny test trvalosti je az vypnuti a zapnuti robota."
