#!/usr/bin/env python3
"""Zkouska barev LED pasku WS2812 na Orange Pi - ma jedna LED vadnou slozku, nebo chybu v datech?

NACPAK: 29. 12. 2026 svitila 4. LED praveho predniho blinkru do cervena, ackoli vsech pet dostava
tutez oranzovou (0xFF, 0x80, 0). Skript rozsviti predni pasek postupne cistymi barvami.
Vyhodnoceni pro podezrelou LED:
  * v zelene (00FF00) nesviti nebo je slaba           -> vadna zelena slozka, LED vymenit
  * zelena v poradku, ale 008000 ne a 007F00 ano      -> ctenim se ztraci prvni bit, tedy data
  * vsechno v poradku                                 -> vada je jinde (kontakt, napajeni za jizdy)

POUZITI (sluzba musi stat, jinak do SPI pise i ona):
  sudo systemctl stop arbot
  python3 ledtest.py             # projde vsechny barvy, kazda 4 s
  python3 ledtest.py FF8000      # jedna barva, Ctrl+C = konec
  sudo systemctl start arbot
Na konci pasek zhasne. Kodovani a casovani je opsane z SpiNeoPixelDriver.PulseConfig.OrangePi.
"""
import fcntl, struct, sys, time

DEV, LED, FRONT = "/dev/spidev4.0", 36, 16
SPI_IOC_WR_MAX_SPEED_HZ = 0x40046B04

def snimek(rgb):
    out = bytearray(120)
    for i in range(LED):
        r, g, b = rgb if i < FRONT else (0, 0, 0)
        v = g << 16 | r << 8 | b
        for k in range(22, -1, -2):          # dva bity v bajtu: nula 1000, jednicka 1100
            hi, lo = v >> (k + 1) & 1, v >> k & 1
            out.append((0xC if hi else 0x8) << 4 | (0xC if lo else 0x8))
    return bytes(out + bytearray(120))

def sviti(f, hexa, doba):
    rgb = tuple(int(hexa[i:i + 2], 16) for i in (0, 2, 4))
    data, konec = snimek(rgb), time.time() + doba
    while time.time() < konec:
        f.write(data)
        time.sleep(0.05)

def main():
    barvy = sys.argv[1:] or ["FF0000", "00FF00", "0000FF", "008000", "007F00", "FF8000", "FF7F00"]
    with open(DEV, "wb", buffering=0) as f:
        fcntl.ioctl(f, SPI_IOC_WR_MAX_SPEED_HZ, struct.pack("I", 3200000))
        try:
            for b in barvy:
                print(b, flush=True)
                sviti(f, b, 1e9 if len(sys.argv) == 2 else 4)
        except KeyboardInterrupt:
            pass
        finally:
            f.write(snimek((0, 0, 0)))

main()
