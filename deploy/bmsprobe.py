# Prohlidka BMS JBD pres UART na Orange Pi - JEN CTECI dotazy (0x03 zakladni udaje,
# 0x04 napeti clanku, 0x05 verze). Nic do BMS nezapisuje. doc/plan-bms-jbd-kroky.md, Task 9.
#
#   scp deploy/bmsprobe.py ales@192.168.66.1:/tmp/
#   ssh ales@192.168.66.1 'python3 /tmp/bmsprobe.py <port>'            # dotazy, odpovedi hexem
#   ssh ales@192.168.66.1 'python3 /tmp/bmsprobe.py <port> --loop 20'  # 0x03 kazdych 0,5 s po 20 s
#
# Smycka slouzi k proveseni prevodniku: s TX spojenym na RX (BMS odpojena) se musi kazdy
# dotaz vratit jako ozvena, a pri pohledu na kontrolky je videt, jestli TX blika.
#
# Proc Python a ne stty + xxd v shellu: port otevreny bez O_NOCTTY se v relaci bez terminalu
# (ssh bez -t) stane ridicim terminalem a cteni z procesu v jine skupine (timeout si dela
# vlastni) dostane SIGTTIN - proces stoji a cekani nikdy neskonci (zjisteno 22. 12. 2026).
# Bez CLOCAL by navic otevreni mohlo cekat na DCD, ktery prevodnik nedava.
import os, sys, termios, time, select

port = sys.argv[1]
loop = float(sys.argv[sys.argv.index("--loop") + 1]) if "--loop" in sys.argv else 0.0

fd = os.open(port, os.O_RDWR | os.O_NOCTTY | os.O_NONBLOCK)
a = termios.tcgetattr(fd)
a[0] = 0                                                     # iflag: nic neprekladat
a[1] = 0                                                     # oflag
a[2] = termios.CS8 | termios.CREAD | termios.CLOCAL          # 8N1, bez cekani na DCD
a[3] = 0                                                     # lflag: raw, bez ozveny
a[4] = a[5] = termios.B9600                                  # JBD: 9600 Bd (list DP04S007, s. 10)
a[6][termios.VMIN] = 0
a[6][termios.VTIME] = 0
termios.tcsetattr(fd, termios.TCSANOW, a)
termios.tcflush(fd, termios.TCIOFLUSH)


def frame(cmd):
    # Cteni: DD A5 cmd 00 chk_hi chk_lo 77, kontrolni soucet = 0x10000 - (cmd + delka).
    s = (0x10000 - cmd) & 0xFFFF
    return bytes([0xDD, 0xA5, cmd, 0x00, s >> 8, s & 0xFF, 0x77])


def ask(name, data, wait=1.0):
    os.write(fd, data)
    t0 = time.monotonic()
    buf = b""
    first = None
    while time.monotonic() - t0 < wait:
        r, _, _ = select.select([fd], [], [], 0.05)
        if r:
            d = os.read(fd, 512)
            if d and first is None:
                first = time.monotonic() - t0
            buf += d
    lat = f"{first * 1000:.0f} ms" if first is not None else "-"
    print(f"== {name}: {len(buf)} B, prvni bajt za {lat}", flush=True)
    if buf:
        print(buf.hex(" ").upper(), flush=True)
    return buf


if loop > 0:
    end = time.monotonic() + loop
    n = 0
    while time.monotonic() < end:
        n += 1
        ask(f"03 #{n}", frame(3), wait=0.5)
else:
    # Prvni dotaz muze BMS jen probudit (po 1 min bez proudu a komunikace spi, list s. 9).
    for name, cmd in [("03a", 3), ("03b", 3), ("04", 4), ("05", 5)]:
        ask(name, frame(cmd))
        time.sleep(0.2)
os.close(fd)
