#!/usr/bin/env python3
"""Sila signalu druzic a ruseni u GPS u-blox - co prijimac rusi?

NACPAK: 29. 12. 2026 po prestavbe videla GPS venku 3-4 druzice, pred ni s TYMIZ kamerami bezne
14-16 (records/AR800). Skript se jen PTA (UBX poll), do prijimace nic nenastavuje. Kazde 2 s vypise:
  druzice celkem / pouzite, sila signalu C/N0 [dBHz] nejlepsich (venku ma byt 40-48, pod 30 je bida),
  noise (sum), agc (100 % = slaby signal na vstupu), jam (0-255, ruseni), anta (stav anteny).

POUZITI: robot venku pod volnou oblohou, sluzba musi STAT (drzi port); tim stoji i kamery.
  sudo systemctl stop arbot
  python3 gpsprobe.py            # nech bezet 2-3 minuty, Ctrl+C = konec
  sudo systemctl start arbot
S BEZICIMI kamerami (hledani mista pro antenu): misto sluzby pustit runtime bez GPS, v druhem okne
gpsprobe.py; po skonceni runtime ukoncit (Ctrl+C) a sluzbu zase spustit:
  cd ~/arbot && dotnet ~/arbot-headless-run/ARBot.Headless.dll dataroot=$HOME/arbot config=config/pi-provoz.cfg UartGPS=
Zmereno 29. 12. 2026: kamery vypnute 10-13 druzic, spektrum u 1575 MHz ~139; bezici 0 druzic, ~180.
Srovnani: kdyz tady bez kamer druzice naskoci a se spustenou sluzbou zmizi, rusi kamery/jejich
kabely. Rusivy sum je videt i uvnitr budovy: spektrum (MON-SPAN) - rozdil "spektrum" mezi obema
stavy v jednotkach 0,25 dB, sloupce jdou pres pasmo od nejnizsi frekvence. Kdyz jich je malo i tady, je to antena nebo jeji umisteni. Potom hybat antenou a kabely
a sledovat C/N0 - reaguje hned, pocet druzic az po desitkach sekund.
"""
import glob, os, struct, sys, termios, time, tty

DEV = sys.argv[1] if len(sys.argv) > 1 else (glob.glob("/dev/serial/by-id/*u-blox*") or ["/dev/ttyACM1"])[0]

def ubx(cls, mid, data=b""):
    t = struct.pack("<BBH", cls, mid, len(data)) + data
    a = b = 0
    for x in t:
        a = (a + x) & 255
        b = (b + a) & 255
    return b"\xb5\x62" + t + bytes((a, b))

def zpravy(buf):
    """Vybere z bufferu cele UBX zpravy, zbytek v nem necha."""
    while True:
        i = buf.find(b"\xb5\x62")
        if i < 0:
            del buf[:-1]
            return
        del buf[:i]
        if len(buf) < 8:
            return
        n = struct.unpack_from("<H", buf, 4)[0]
        if len(buf) < n + 8:
            if n > 4096:
                del buf[:2]
                continue
            return
        z = bytes(buf[:n + 8])
        if ubx(z[2], z[3], z[6:6 + n]) == z:
            del buf[:n + 8]
            yield z[2], z[3], z[6:6 + n]
        else:
            del buf[:2]

def main():
    fd = os.open(DEV, os.O_RDWR | os.O_NOCTTY | os.O_NONBLOCK)
    tty.setraw(fd)
    termios.tcflush(fd, termios.TCIFLUSH)
    buf, sat, hw, sp, dalsi = bytearray(), "NAV-SAT neprisla", "MON-RF neprisla", "", 0
    print("port", DEV)
    try:
        while True:
            if time.time() >= dalsi:
                if dalsi:
                    print(time.strftime("%H:%M:%S"), sat, "|", hw, sp, flush=True)
                os.write(fd, ubx(0x01, 0x35) + ubx(0x0A, 0x38) + ubx(0x0A, 0x31))
                dalsi = time.time() + 2
            try:
                buf += os.read(fd, 4096)
            except BlockingIOError:
                time.sleep(0.02)
            for c, m, d in zpravy(buf):
                if (c, m) == (0x01, 0x35) and len(d) >= 8:
                    cno, pouzite = [], 0
                    for k in range(d[5]):
                        o = 8 + 12 * k
                        cno.append(d[o + 2])
                        pouzite += struct.unpack_from("<I", d, o + 8)[0] >> 3 & 1
                    cno = sorted((x for x in cno if x), reverse=True)
                    sat = f"druzic {len(cno)} se signalem, {pouzite} pouzitych, C/N0 {cno[:10]}"
                elif (c, m) == (0x0A, 0x38) and len(d) >= 28:
                    casti = []
                    for k in range(d[1]):
                        o = 4 + 24 * k
                        noise, agc = struct.unpack_from("<HH", d, o + 12)
                        anta = {0: "init", 1: "neznamy", 2: "OK", 3: "ZKRAT", 4: "ODPOJENA"}.get(d[o + 2], d[o + 2])
                        casti.append(f"noise {noise} agc {agc * 100 // 8191} % jam {d[o + 16]} anta {anta}")
                    hw = " / ".join(casti)
                elif (c, m) == (0x0A, 0x31) and len(d) >= 276:
                    bins = d[4:260]          # prvni RF blok, 256 bodu po 0,25 dB
                    span, res, stred = struct.unpack_from("<III", d, 260)
                    prum = [sum(bins[k:k + 16]) // 16 for k in range(0, 256, 16)]
                    sp = (f"\n         spektrum {(stred - span / 2) / 1e6:.0f}-{(stred + span / 2) / 1e6:.0f} MHz"
                          f" pga {d[272]} dB {prum} max {max(bins)} na {(stred - span / 2 + bins.index(max(bins)) * res) / 1e6:.1f}")
    except KeyboardInterrupt:
        pass
    finally:
        os.close(fd)

main()
