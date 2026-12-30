#!/bin/bash
# Rusi GPS kamera, nebo jeji USB 3 linka? Stejny obraz z obou D435 pres USB 3 a USB 2, tytez kabely.
# Zmereno 30. 12. 2026: USB 3 zvedne sum u 1575 MHz o ~24 dilku (6 dB), USB 2 o nic (hw-gps-slaba-po-prestavbe).
# Potrebuje /tmp/gpsprobe.py a /tmp/rsstream (deploy/rsstream.cpp); sluzbu zastavi a na konci vrati.
#   sudo systemd-run --unit=gpsusb --collect bash -c "bash /tmp/gpsusb.sh > /tmp/gpsusb.txt 2>&1"
# Faze v /tmp/gpsusb.txt (~2,5 min), spektrum v /tmp/gpsab-gps.txt (8. cislo = 1575-1583 MHz, 0,25 dB).
# Porty jsou podle zapojeni robotu: SuperSpeed bus 2 a 8, USB 2 bus 1 a 3 (viz lsusb -t).
# POZOR: cisla sbernic se po restartu desky meni, pred pouzitim je zkontrolovat.
set -euo pipefail
G=
p(){ echo $2 > /sys/bus/usb/devices/$1-0:1.0/usb$1-port1/disable; }
sp(){ cat /sys/bus/usb/devices/[1238]-1/speed 2>/dev/null | tr '\n' ' '; }
ss(){ p 2 0; p 8 0; for i in 1 2 3 4; do [ "$(sp)" = "5000 5000 " ] && break; timeout -k 1 8 /tmp/rsstream reset || true; sleep 4; done; }
hs(){ p 2 1; p 8 1; sleep 6; }
konec(){ set +e; trap - EXIT TERM INT; pkill -x rsstream; kill $G 2>/dev/null; ss; echo "obnoveno $(sp)"; systemctl start arbot; echo "$(date +%T) KONEC"; exit 0; }
trap konec EXIT TERM INT
systemctl stop arbot; systemctl reset-failed arbot 2>/dev/null || true
python3 -u /tmp/gpsprobe.py > /tmp/gpsab-gps.txt 2>&1 & G=$!
faze(){ n=$1; $2
 timeout -k 3 30 /tmp/rsstream 14 15 > /tmp/rs-$n.txt 2>&1 & P=$!
 sleep 6; echo "$(date +%T) START $n $(sp)"; sleep 11; echo "$(date +%T) STOP $n"; wait $P || true; }
faze usb3a ss
faze usb2a hs
faze usb3b ss
faze usb2b hs
