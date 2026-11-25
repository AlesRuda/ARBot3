# Jednorazovy skript panelu ke specifikaci faze 5 (doc/plan-ekf-faze5-naklony.md, 25. 11. 2026).
# Prototyp, ne meridlo: krok A0-3 ho prevadi do ARBot.Analyze svislice. Cte jen zaznamy
# a vlastni .npz z extract.py; data (.npz) v repozitari nejsou.
# Spocte po minutach odhad chyby "kurzu z pole" proti GPS kurzu z vystupu `ARBot.Analyze heading --nogt`:
#   e_VN(min) = (IMU yaw - GPS kurz)(min)                    [N, ze zaznamu]
#   e_F(min)  = e_VN(min) + (kurz z pole - yaw)(min) - D     [S, D = deklinace, kterou pouziva VN (registr 21)]
# Pozor: oba sloupce jsou kruhove prumery nad RUZNYMI mnozinami vzorku (kurz z pole jen vzorky v brane |a|,
# yaw - GPS jen nad 0,3 m/s), takze e_F je aproximace, ne mereni. Minuty s n < 200 GPS vzorku se vynechavaji.
import re, sys, statistics as st

D = 3.42  # deklinace VN modelu (registr 21, 12. 9. 2026)

def parse(path):
    txt = open(path, encoding='utf-8', errors='replace').read()
    vn = {}
    m = re.search(r'VYVOJ ROZPORU V CASE.*?\n(.*?)Klesajici', txt, re.S)
    if m:
        for line in m.group(1).splitlines():
            g = re.match(r'\s*(\d+)-\s*(\d+)\s+(\d+)\s+(-?[\d.]+)\s+\+-\s+([\d.]+)', line)
            if g:
                t0, n, mean = int(g.group(1)), int(g.group(3)), float(g.group(4))
                if n >= 200:
                    vn[t0] = mean
    fy = {}
    m = re.search(r"vyvoj rozdilu 'kurz z pole - yaw' po minutach:\n(.*?)(\n\n|\nSMER|\Z)", txt, re.S)
    if m:
        for line in m.group(1).splitlines():
            g = re.match(r'\s*(\d+)-\s*(\d+) s\s+n=\s*(\d+)\s+(-?[\d.]+) deg', line)
            if g and int(g.group(3)) >= 1000:
                fy[int(g.group(1))] = float(g.group(4))
    return vn, fy

def p(v, q):
    v = sorted(v)
    if not v: return float('nan')
    k = (len(v) - 1) * q
    lo = int(k); hi = min(lo + 1, len(v) - 1)
    return v[lo] + (v[hi] - v[lo]) * (k - lo)

print("%-18s %4s | %7s %7s %7s | %7s %7s %7s | %6s" % ("jizda", "min", "VN p50", "|VN|p50", "|VN|p90", "F p50", "|F|p50", "|F|p90", "dFY"))
for path in sys.argv[1:]:
    vn, fy = parse(path)
    keys = sorted(set(vn) & set(fy))
    if not keys:
        print(path, "bez dat"); continue
    evn = [vn[k] for k in keys]
    ef = [vn[k] + fy[k] - D for k in keys]
    dfy = [fy[k] - D for k in keys]
    name = re.search(r'heading-(.*)\.txt', path).group(1)
    print("%-18s %4d | %7.2f %7.2f %7.2f | %7.2f %7.2f %7.2f | %6.2f" % (
        name, len(keys), st.median(evn), st.median([abs(x) for x in evn]), p([abs(x) for x in evn], 0.9),
        st.median(ef), st.median([abs(x) for x in ef]), p([abs(x) for x in ef], 0.9),
        p([abs(x) for x in dfy], 0.9)))
