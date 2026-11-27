# -*- coding: utf-8 -*-
# Souhrn `ARBot.Analyze kurzmedian` pres vic jizd (doc/ekf-fusion.md, "Median kurzu ze zdroju proti EKF",
# 25. 11. 2026). Cte strojove radky MED|, MEDW|, MEDK|, MEDKREF|, MEDB|, MEDJ| a MEDQ| z vystupu
# jednotlivych jizd a pro dvojice odhadu spocte po jizdach: pocet vyher a remiz (|rozdil p90| < 0,1 deg),
# median parovych rozdilu s bootstrap 95% intervalem, exaktni znamenkovy test a exaktni Wilcoxonuv test
# (dvoustranny, remizy vynechane, shody poradi prumerem).
#
# Jizdy se tridi podle kvality (radek MEDQ): SLABA = M10 |V0 - zaznam| p90 > 0,1 deg (prehrani neni jizda)
# nebo mene nez 300 referencnich bodu; VYRAZENA = 20260917-160558 (kompas nefunkcni, prehrany koridor se
# lisi od jizdy; overeni 25. 11. 2026). Skupina "spatny kompas" = jen VN yaw proti Doppleru p90 > 8 deg.
#
# Pouziti:  python doc/skripty/kurzmedian/souhrn.py <adresar s vystupy *.txt> [--bez-slabych]
# Jen standardni knihovna (Python 3.6). Rozdil = A - B, zaporny = A lepsi.
import glob, io, os, random, sys, math
from itertools import combinations

VYRAZENE = {'20260917-160558'}

def nacti(adr):
    d = {'MED': {}, 'MEDW': {}, 'MEDK': {}, 'MEDKREF': {}, 'MEDB': {}, 'MEDJ': {}, 'MEDQ': {}}
    for f in sorted(glob.glob(os.path.join(adr, '*.txt'))):
        for l in io.open(f, encoding='utf-8', errors='replace'):
            p = l.strip().split('|')
            if p[0] not in d or len(p) < 3:
                continue
            if p[0] == 'MED':        # jizda|odhad|reference|n|p50|sd|p90|dostupnost
                d['MED'][(p[1], p[2])] = dict(n=int(p[4]), p50=float(p[5]), sd=float(p[6]), p90=float(p[7]))
            elif p[0] in ('MEDW', 'MEDK'):   # jizda|odhad|n|p50|sd|p90
                d[p[0]][(p[1], p[2])] = dict(n=int(p[3]), p50=float(p[4]), sd=float(p[5]), p90=float(p[6]))
            elif p[0] == 'MEDKREF':  # jizda|n|p50|sd
                d['MEDKREF'][p[1]] = dict(n=int(p[2]), p50=float(p[3]), sd=float(p[4]))
            elif p[0] == 'MEDB':     # jizda|kategorie|odhad|n|p50|sd|p90
                d['MEDB'][(p[1], p[2], p[3])] = dict(n=int(p[4]), p50=float(p[5]), sd=float(p[6]), p90=float(p[7]))
            elif p[0] == 'MEDJ':     # jizda|odhad|n|p90|p99|skoku_min
                d['MEDJ'][(p[1], p[2])] = dict(n=int(p[3]), p90=float(p[4]), p99=float(p[5]), skoky=float(p[6]))
            elif p[0] == 'MEDQ':     # jizda|m10p90|n|minut
                d['MEDQ'][p[1]] = dict(m10=float(p[2]), n=int(p[3]), minut=int(p[4]))
    return d

def wilcoxon(x):
    x = [v for v in x if v != 0]
    n = len(x)
    if n == 0:
        return float('nan')
    a = sorted(range(n), key=lambda i: abs(x[i]))
    r = [0.0] * n
    i = 0
    while i < n:
        j = i
        while j + 1 < n and abs(x[a[j + 1]]) == abs(x[a[i]]):
            j += 1
        for k in range(i, j + 1):
            r[a[k]] = (i + j) / 2.0 + 1
        i = j + 1
    w = sum(r[i] for i in range(n) if x[i] > 0)
    # exaktni rozdeleni souctu poradi (poradi zdvojena, aby byla cela)
    r2 = [int(round(2 * v)) for v in r]
    dist = {0: 1}
    for v in r2:
        nd = dict(dist)
        for s, c in dist.items():
            nd[s + v] = nd.get(s + v, 0) + c
        dist = nd
    tot = 2 ** n
    w2 = int(round(2 * w)); stred = sum(r2) / 2.0
    dev = abs(w2 - stred)
    p = sum(c for s, c in dist.items() if abs(s - stred) >= dev - 1e-9) / tot
    return min(1.0, p)

def znamenko(k, n):
    if n == 0:
        return float('nan')
    m = min(k, n - k)
    p = sum(math.comb(n, i) for i in range(0, m + 1)) / 2 ** n if hasattr(math, 'comb') else \
        sum(math.factorial(n) // (math.factorial(i) * math.factorial(n - i)) for i in range(0, m + 1)) / 2 ** n
    return min(1.0, 2 * p)

def median(v):
    s = sorted(v); n = len(s)
    return float('nan') if n == 0 else (s[n // 2] if n % 2 else 0.5 * (s[n // 2 - 1] + s[n // 2]))

def bootstrap(v, it=4000):
    if len(v) < 2:
        return (float('nan'), float('nan'))
    rnd = random.Random(1)
    m = sorted(median([rnd.choice(v) for _ in v]) for _ in range(it))
    return (m[int(0.025 * it)], m[int(0.975 * it)])

def porovnej(nazev, tab, a, b, jizdy, klic='p90', kat=None):
    rozd = []
    va = vb = rem = 0
    for j in jizdy:
        ka = (j, kat, a) if kat else (j, a)
        kb = (j, kat, b) if kat else (j, b)
        if ka not in tab or kb not in tab:
            continue
        x, y = tab[ka][klic], tab[kb][klic]
        if klic == 'p50':
            x, y = abs(x), abs(y)
        if not (math.isfinite(x) and math.isfinite(y)):
            continue
        dlt = x - y
        rozd.append(dlt)
        if abs(dlt) < 0.1:
            rem += 1
        elif dlt < 0:
            va += 1
        else:
            vb += 1
    if not rozd:
        return
    lo, hi = bootstrap(rozd)
    print('  %-58s jizd %2d: A %2d / B %2d / rem %2d | median %+6.2f [%+6.2f; %+6.2f] | znam. p %.3f | Wilcoxon p %.3f'
          % (nazev, len(rozd), va, vb, rem, median(rozd), lo, hi, znamenko(va, va + vb), wilcoxon(rozd)))

def main():
    adr = sys.argv[1]
    bez_slabych = '--bez-slabych' in sys.argv
    d = nacti(adr)
    q = d['MEDQ']
    jizdy = sorted(set(k[0] for k in d['MED']) - VYRAZENE)
    slabe = sorted(j for j in jizdy if j in q and (q[j]['m10'] > 0.1 or q[j]['n'] < 300))
    if bez_slabych:
        jizdy = [j for j in jizdy if j not in slabe]
    vn = {j: d['MED'].get((j, 'jen VN yaw'), {}).get('p90', float('nan')) for j in jizdy}
    zdrave = [j for j in jizdy if vn[j] <= 8]
    spatne = [j for j in jizdy if vn[j] > 8]
    print('jizd %d (vyrazeno %s); slabe (M10 > 0,1 deg nebo n < 300): %s%s' % (
        len(jizdy), ', '.join(sorted(VYRAZENE)), ', '.join(slabe) or '-', ' -> VYNECHANE' if bez_slabych else ''))
    print('zdrave (VN p90 <= 8 deg): %d, spatny kompas: %d' % (len(zdrave), len(spatne)))
    MA, V0, V1, K10 = 'MEDIAN VN+GPS+koridor', 'EKF jak jela (V0)', 'EKF + bias kompasu (V1)', 'EKF kompas 10 deg (V0 k10)'
    MN, V0H, V1H = 'MEDIAN VN+koridor', 'EKF bez GPS kurzu (V0-h)', 'EKF + bias bez GPS kurzu (V1-h)'
    V2, V3, V3H = 'EKF + bias gyra a klid (V2)', 'EKF + oba biasy (V3)', 'EKF + oba biasy bez GPS kurzu (V3-h)'
    for skup, js in (('VSE', jizdy), ('ZDRAVE', zdrave), ('SPATNY KOMPAS', spatne)):
        print()
        print('== %s (A - B; zaporny = A lepsi)' % skup)
        print(' blok 1 (Disp / Doppler, jen primocare useky):')
        for nz, a, b in (('p90 MEDIAN - V0', MA, V0), ('p90 MEDIAN - V1', MA, V1), ('p90 V1 - V0', V1, V0),
                         ('p90 MEDIAN - V0 k10', MA, K10), ('p90 V0 k10 - V0', K10, V0),
                         ('p90 MEDIAN bez GPS - V0-h', MN, V0H), ('p90 MEDIAN bez GPS - V1-h', MN, V1H),
                         ('p90 V2 - V0 (bias gyra)', V2, V0), ('p90 V3 - V1 (bias gyra k biasu kompasu)', V3, V1),
                         ('p90 V3-h - V1-h', V3H, V1H)):
            porovnej(nz, d['MED'], a, b, js)
        for nz, a, b in (('|p50| MEDIAN - V0', MA, V0), ('|p50| MEDIAN - V1', MA, V1), ('|p50| V1 - V0', V1, V0),
                         ('|p50| V2 - V0', V2, V0), ('|p50| V3 - V1', V3, V1)):
            porovnej(nz, d['MED'], a, b, js, klic='p50')
        print(' blok 3 (Disp opravena o kyvani tela):')
        for nz, a, b in (('p90 MEDIAN - V0', MA, V0), ('p90 MEDIAN - V1', MA, V1), ('p90 V1 - V0', V1, V0),
                         ('p90 V2 - V0', V2, V0), ('p90 V3 - V1', V3, V1)):
            porovnej(nz, d['MEDW'], a, b, js)
        print(' blok 4 (kurz z koridoru; odhady bez koridoru; jen jizdy s rozumnou referenci):')
        kref = d['MEDKREF']
        jk = [j for j in js if j in kref and kref[j]['n'] >= 30 and abs(kref[j]['p50']) <= 3 and kref[j]['sd'] <= 5]
        M2, V0N, V1N = 'MEDIAN VN+GPS (bez koridoru)', 'EKF bez koridoru (V0nk)', 'EKF + bias bez koridoru (V1nk)'
        V3N = 'EKF + oba biasy bez koridoru (V3nk)'
        for nz, a, b in (('p90 MEDIAN - V0nk', M2, V0N), ('p90 MEDIAN - V1nk', M2, V1N), ('p90 V1nk - V0nk', V1N, V0N),
                         ('p90 V3nk - V1nk', V3N, V1N)):
            porovnej(nz, d['MEDK'], a, b, jk)
        print(' blok 5 (cela jizda, reference premostena gyrem):')
        for kat in ('REF', 'COG', 'BEZ', 'VSE'):
            for nz, a, b in (('p90 MEDIAN - V0', MA, V0), ('p90 MEDIAN - V1', MA, V1), ('p90 V1 - V0', V1, V0),
                             ('p90 V2 - V0', V2, V0), ('p90 V3 - V1', V3, V1)):
                porovnej('%s %s' % (kat, nz), d['MEDB'], a, b, js, kat=kat)
        print(' plynulost (p99 skoku za 0,1 s):')
        for nz, a, b in (('p99 MEDIAN - V0', MA, V0), ('p99 MEDIAN - V1', MA, V1), ('p99 V1 - V0', V1, V0),
                         ('p99 V3 - V1', V3, V1)):
            porovnej(nz, d['MEDJ'], a, b, js, klic='p99')

if __name__ == '__main__':
    main()
