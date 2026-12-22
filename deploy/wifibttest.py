# Mereni vlivu Bluetooth na Wi-Fi AP robota (Bluetooth i Wi-Fi jsou na tomtez cipu Synaptics,
# doc/hardware.md, "Bluetooth proti Wi-Fi nahledu"). Bezi na Orange Pi:
#
#   scp deploy/wifibttest.py deploy/bmsprobe_ble.py ales@192.168.66.1:/tmp/
#   ssh ales@192.168.66.1 'python3 /tmp/wifibttest.py A5:C2:3A:5A:C0:B4'
#
# Pak mobil pripojeny na Wi-Fi "arbot" otevre http://192.168.7.1:8099/ a necha stranku otevrenou
# se zapnutou obrazovkou (~6 min). Stranka stahuje 2 MiB bloky a hlasi cas stazeni (mereno
# v prohlizeci, ne na serveru - odeslani na serveru konci uz zapisem do bufferu socketu).
# Skript mezitim strida rezimy Bluetooth:
#   off  - Bluetooth vypnuty
#   conn - spojeni s BMS, cteni 0x03 + 0x04 1x/s (bmsprobe_ble.py --loop), tedy provoz driveru
#   scan - LE sken (bluetoothctl scan le), tj. co by delal driver hledajici ztracenou BMS
# Nejdriv se zatezi (stahovani), pak bez zateze jen ping z Pi na mobil (sudo, ping jako uzivatel
# nesmi). Prvnich SKIP s kazde faze se nepocita (pripojeni BMS stoji ~2,5 s vcetne kratkeho skenu).
# Na konci se Bluetooth vypne (vychozi stav na robotu). Vysledky do stdout a /tmp/wifibttest.csv.
import http.server, os, re, statistics, subprocess, sys, threading, time
from urllib.parse import urlparse, parse_qs

MAC = sys.argv[1]
PORT = 8099
LOAD_S, PING_S, SKIP = 30, 25, 6
LOAD_PHASES = ["off", "conn", "scan", "off", "conn", "scan", "off"]
PING_PHASES = ["off", "conn", "scan", "off"]
BLOB = os.urandom(2 * 1024 * 1024)

state = {"mode": "idle", "phase": "", "client": None, "t0": 0.0}
samples = []          # (t, phase, Mbit/s)
lock = threading.Lock()

PAGE = b"""<!doctype html><html><head><meta name=viewport content="width=device-width">
<title>wifi-bt test</title></head><body style="font:20px sans-serif">
<h3>Mereni Wi-Fi / Bluetooth</h3><p>Nech otevrene, obrazovku zapnutou.</p>
<p id=s>start...</p><script>
(async()=>{let rep='';const s=document.getElementById('s');
for(;;){let m;try{m=await (await fetch('/ctl?'+rep,{cache:'no-store'})).text();}
catch(e){s.textContent='chyba spojeni';await new Promise(r=>setTimeout(r,1000));continue;}
rep='';if(m.startsWith('stop')){s.textContent='HOTOVO, stranku muzes zavrit';break;}
if(m.startsWith('run')){const t=performance.now();
const b=await (await fetch('/blob?'+Math.random(),{cache:'no-store'})).arrayBuffer();
const ms=performance.now()-t;rep='n='+b.byteLength+'&ms='+ms.toFixed(1);
s.textContent=m+': '+(b.byteLength*8/ms/1000).toFixed(1)+' Mbit/s';}
else{s.textContent=m;await new Promise(r=>setTimeout(r,300));}}})();
</script></body></html>"""


class H(http.server.BaseHTTPRequestHandler):
    def log_message(self, *a):
        pass

    def send(self, body, ctype):
        self.send_response(200)
        self.send_header("Content-Type", ctype)
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        u = urlparse(self.path)
        if u.path == "/":
            self.send(PAGE, "text/html")
        elif u.path == "/blob":
            self.send(BLOB, "application/octet-stream")
        elif u.path == "/ctl":
            q = parse_qs(u.query)
            with lock:
                state["client"] = state["client"] or self.client_address[0]
                if "n" in q and state["mode"] == "run":
                    mbit = int(q["n"][0]) * 8 / float(q["ms"][0]) / 1000
                    samples.append((time.monotonic() - state["t0"], state["phase"], mbit))
                body = f"{state['mode']} {state['phase']}".encode()
            self.send(body, "text/plain")
        else:
            self.send_error(404)


def sh(cmd):
    return subprocess.run(cmd, shell=True, capture_output=True, text=True)


def bt(phase, dur):
    """Spusti rezim Bluetooth na dur sekund; vrati proces, ktery dobehne sam."""
    if phase == "off":
        sh("bluetoothctl power off")
        return None
    sh("bluetoothctl power on")
    if phase == "conn":
        return subprocess.Popen(["python3", "/tmp/bmsprobe_ble.py", MAC, "--loop", str(dur - 5)],
                                stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
    return subprocess.Popen(["bluetoothctl", "--timeout", str(dur - 1), "scan", "le"],
                            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)


def finish(p, phase):
    if p is None:
        return ""
    try:
        out, _ = p.communicate(timeout=15)
    except subprocess.TimeoutExpired:
        p.kill()
        out, _ = p.communicate()
    if phase == "conn" and out:
        m = re.search(r"== smycka: .*", out)
        return m.group(0) if m else out.strip().splitlines()[-1]
    return ""


def pct(v, q):
    v = sorted(v)
    return v[min(len(v) - 1, int(q * (len(v) - 1) + 0.5))]


srv = http.server.ThreadingHTTPServer(("0.0.0.0", PORT), H)
threading.Thread(target=srv.serve_forever, daemon=True).start()
sh("bluetoothctl power off")
print(f"== cekam na mobil: http://192.168.7.1:{PORT}/", flush=True)
t_wait = time.monotonic()
while state["client"] is None:
    if time.monotonic() - t_wait > 900:
        sys.exit("mobil se do 15 min neozval")
    time.sleep(0.5)
print(f"== mobil {state['client']}", flush=True)
sta = sh("iw dev wlan0 station dump").stdout
print("   " + " | ".join(l.strip() for l in sta.splitlines() if re.search(r"signal:|tx bitrate|rx bitrate", l)), flush=True)

state["t0"] = time.monotonic()
csv = open("/tmp/wifibttest.csv", "w")
csv.write("druh,faze_i,faze,t_s,hodnota\n")
load_res = []
for i, ph in enumerate(LOAD_PHASES):
    with lock:
        state["mode"], state["phase"] = "run", f"{i}:{ph}"
    ts = time.monotonic() - state["t0"]
    p = bt(ph, LOAD_S + 3)   # BLE jeste chvili po konci faze, at pokryje i posledni vzorky
    time.sleep(LOAD_S)
    note = finish(p, ph)
    with lock:
        v = [m for (t, f, m) in samples if f == f"{i}:{ph}" and t >= ts + SKIP]
        for (t, f, m) in samples:
            if f == f"{i}:{ph}":
                csv.write(f"zatez,{i},{ph},{t:.2f},{m:.2f}\n")
    load_res.append((ph, v))
    print(f"   zatez {i} {ph:4s}: n={len(v):3d} p50={statistics.median(v) if v else float('nan'):5.1f} "
          f"p10={pct(v, 0.1) if v else float('nan'):5.1f} Mbit/s {note}", flush=True)

with lock:
    state["mode"], state["phase"] = "idle", "ping"
sh("bluetoothctl power off")
time.sleep(2)
ping_res = []
for i, ph in enumerate(PING_PHASES):
    p = bt(ph, PING_S + 3)
    time.sleep(SKIP)
    n = int((PING_S - SKIP) / 0.05)
    out = sh(f"sudo -n ping -n -i 0.05 -W 1 -c {n} {state['client']}").stdout
    rtt = [float(x) for x in re.findall(r"time=([\d.]+)", out)]
    loss = 1 - len(rtt) / n
    note = finish(p, ph)
    for r in rtt:
        csv.write(f"ping,{i},{ph},,{r}\n")
    ping_res.append((ph, rtt, loss))
    if rtt:
        print(f"   ping {i} {ph:4s}: n={len(rtt):3d} ztrata={loss:5.1%} p50={pct(rtt, .5):6.1f} "
              f"p90={pct(rtt, .9):6.1f} p99={pct(rtt, .99):6.1f} max={max(rtt):6.1f} ms {note}", flush=True)
    else:
        print(f"   ping {i} {ph:4s}: zadna odpoved {note}", flush=True)

with lock:
    state["mode"], state["phase"] = "stop", ""
sh("bluetoothctl power off")
csv.close()
print("== souhrn zateze (vsechny faze daneho rezimu dohromady)", flush=True)
for ph in ("off", "conn", "scan"):
    v = [m for (f, vv) in load_res if f == ph for m in vv]
    if v:
        print(f"   {ph:4s}: n={len(v):3d} p50={statistics.median(v):5.1f} p10={pct(v, .1):5.1f} Mbit/s", flush=True)
time.sleep(3)
srv.shutdown()
print("== hotovo, Bluetooth vypnuty", flush=True)
