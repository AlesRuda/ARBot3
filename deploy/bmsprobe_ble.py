# Prohlidka BMS JBD pres Bluetooth LE na Orange Pi - JEN CTECI dotazy (0x03 zakladni udaje,
# 0x04 napeti clanku, 0x05 verze). Nic do BMS nezapisuje. Sourozenec deploy/bmsprobe.py (UART).
#
#   scp deploy/bmsprobe_ble.py ales@192.168.66.1:/tmp/
#   ssh ales@192.168.66.1 'bluetoothctl power on; python3 /tmp/bmsprobe_ble.py A5:C2:3A:5A:C0:B4'
#
# BMS v robotu se hlasi jmenem "ARBot", adresa A5:C2:3A:5A:C0:B4 (22. 12. 2026).
#
# Protokol je tyz jako po UART (DD A5 cmd 00 chk 77); JBD ho po BLE vede pres sluzbu 0xFF00:
# dotaz se zapisuje do charakteristiky 0xFF02, odpoved chodi notifikacemi z 0xFF01 po kusech
# (MTU), takze se sklada az do koncoveho 0x77. BMS pres BLE prijme jen jedno spojeni - kdyz je
# pripojena aplikace v mobilu, Connect selze.
#
# Bez cizich knihoven: python3-dbus a gi (GLib) jsou v Armbianu, bleak neni (22. 12. 2026).
import sys, time
import dbus
import dbus.mainloop.glib
from gi.repository import GLib

BLUEZ = "org.bluez"
DEV = "org.bluez.Device1"
CHR = "org.bluez.GattCharacteristic1"
PROPS = "org.freedesktop.DBus.Properties"
UUID_RX = "0000ff01-0000-1000-8000-00805f9b34fb"   # notifikace s odpovedi
UUID_TX = "0000ff02-0000-1000-8000-00805f9b34fb"   # zapis dotazu

mac = sys.argv[1].upper()
dbus.mainloop.glib.DBusGMainLoop(set_as_default=True)
bus = dbus.SystemBus()
om = dbus.Interface(bus.get_object(BLUEZ, "/"), "org.freedesktop.DBus.ObjectManager")
ctx = GLib.MainContext.default()


def pump(sec):
    end = time.monotonic() + sec
    while time.monotonic() < end:
        while ctx.iteration(False):
            pass
        time.sleep(0.01)


def objects():
    return om.GetManagedObjects()


def frame(cmd):
    s = (0x10000 - cmd) & 0xFFFF
    return bytes([0xDD, 0xA5, cmd, 0x00, s >> 8, s & 0xFF, 0x77])


def find_dev():
    return next((p for p, i in objects().items()
                 if DEV in i and str(i[DEV]["Address"]).upper() == mac), None)


# BlueZ docasne nalezena zarizeni po konci skenu do ~30 s zapomene, takze sken patri sem,
# tesne pred Connect (samostatny 'bluetoothctl scan le' predem nestaci - 22. 12. 2026).
dev_path = find_dev()
if dev_path is None:
    ad_path = next(p for p, i in objects().items() if "org.bluez.Adapter1" in i)
    ad = dbus.Interface(bus.get_object(BLUEZ, ad_path), "org.bluez.Adapter1")
    ad.SetDiscoveryFilter(dbus.Dictionary({"Transport": "le"}, signature="sv"))
    ad.StartDiscovery()
    t0 = time.monotonic()
    while dev_path is None and time.monotonic() - t0 < 20:
        pump(0.2)
        dev_path = find_dev()
    ad.StopDiscovery()
    if dev_path is None:
        sys.exit(f"{mac} se za 20 s skenu neozvalo (je zapnuty Bluetooth? neni pripojeny mobil?)")
dev_obj = bus.get_object(BLUEZ, dev_path)
dev = dbus.Interface(dev_obj, DEV)
dprops = dbus.Interface(dev_obj, PROPS)

t0 = time.monotonic()
dev.Connect(timeout=30)
while not bool(dprops.Get(DEV, "ServicesResolved")) and time.monotonic() - t0 < 20:
    pump(0.1)
print(f"== pripojeno za {time.monotonic() - t0:.1f} s, sluzby: {bool(dprops.Get(DEV, 'ServicesResolved'))}", flush=True)

chars = {}
for p, i in objects().items():
    if CHR in i and p.startswith(dev_path + "/"):
        u = str(i[CHR]["UUID"]).lower()
        chars[u] = p
        print(f"   {u}  {','.join(str(f) for f in i[CHR]['Flags'])}", flush=True)

try:
    rx_path, tx_path = chars[UUID_RX], chars[UUID_TX]
    rx = dbus.Interface(bus.get_object(BLUEZ, rx_path), CHR)
    tx = dbus.Interface(bus.get_object(BLUEZ, tx_path), CHR)
    buf = bytearray()
    chunks = []

    def on_changed(iface, changed, invalidated):
        if "Value" in changed:
            b = bytes(changed["Value"])
            chunks.append(len(b))
            buf.extend(b)

    bus.add_signal_receiver(on_changed, dbus_interface=PROPS, signal_name="PropertiesChanged", path=rx_path)
    rx.StartNotify()
    pump(0.3)

    def query(cmd):
        buf.clear()
        chunks.clear()
        tx.WriteValue(dbus.Array(frame(cmd), signature="y"), dbus.Dictionary({}, signature="sv"))
        end = time.monotonic() + 2.0
        while time.monotonic() < end and not (len(buf) >= 7 and buf[-1] == 0x77 and len(buf) >= buf[3] + 7):
            pump(0.05)
        return bytes(buf)

    for name, cmd in [("03a", 3), ("03b", 3), ("04", 4), ("05", 5)]:
        b = query(cmd)
        print(f"== {name}: {len(b)} B v {len(chunks)} notifikacich {chunks}", flush=True)
        if b:
            print(b.hex(" ").upper(), flush=True)
        pump(0.2)

    # --loop N: drzet spojeni N s a cist 0x03 + 0x04 jednou za sekundu (jako driver);
    # pouziva to deploy/wifibttest.py pro mereni vlivu na Wi-Fi.
    if "--loop" in sys.argv:
        konec = time.monotonic() + float(sys.argv[sys.argv.index("--loop") + 1])
        ok = celkem = 0
        while time.monotonic() < konec:
            t = time.monotonic()
            for cmd in (3, 4):
                celkem += 1
                ok += len(query(cmd)) >= 7
            pump(max(0.0, 1.0 - (time.monotonic() - t)))
        print(f"== smycka: {ok}/{celkem} odpovedi", flush=True)
    rx.StopNotify()
finally:
    dev.Disconnect()
    print("== odpojeno", flush=True)
