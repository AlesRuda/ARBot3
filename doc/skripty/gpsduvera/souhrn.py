# -*- coding: utf-8 -*-
# Souhrn `ARBot.Analyze gpsduvera` pres vic jizd (strop prinosu vetsi duvery v GPS polohu, 25. 11. 2026;
# doc/plan-ekf-faze3-gps.md). Cte radky GD|jizda|varianta|meritko|n|p50|p90|navic a kazdou variantu
# porovna s "dnes" v temze rezimu koridoru (S / BEZ): po jizdach rozdil p50 a p90 (zaporny = varianta
# lepsi), pocet vyher, median rozdilu s bootstrapem a exaktni znamenkovy a Wilcoxonuv test (funkce
# z doc/skripty/kurzmedian/souhrn.py). Vsechna meritka jsou "mensi = lepsi" krome |poza-GPS|, ktere
# neni nezavisle (GPS je vstup) a tiskne se jen pro orientaci.
#
# Vyrazena: 20260917-160558 (kompas nefunkcni, prehrani neodpovida jizde).
# Pouziti:  python doc/skripty/gpsduvera/souhrn.py <adresar s vystupy *.txt>
import glob, io, os, sys, importlib.util

_p = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'kurzmedian', 'souhrn.py')
_spec = importlib.util.spec_from_file_location('kurzmedian_souhrn', _p)
km = importlib.util.module_from_spec(_spec); _spec.loader.exec_module(km)

VYRAZENE = {'20260917-160558'}
METRIKY = ['kamera-mapa pricne', 'kamera-mapa hd20', 'kamera-mapa obe hd20', 'kamera-mapa jedna hd20',
           'od osy site', 'od osy nad 2 m %', 'opakovany pruchod', 'stani drift m/min', 'stani vychylka m',
           'skok po rozjezdu m', 'rozchod epizod', 'rozchod alarm s',
           'kurz-koridor deg', 'poza-GPS pricne', 'poza-GPS podelne']
VARIANTY = ['G10', 'G3', 'G3o', 'dnes+bc', 'G3o+bc', 'G10fs', 'G3fs', 'G3fs+bc', 'G10m', 'G5m', 'G10m+bc', 'G10m+di']
# Dvojice (varianta, zaklad) navic k porovnani s "dnes" (presna podoba levneho kroku, 26. 11. 2026).
DVOJICE = [('G10m', 'G10'), ('G10m+bc', 'G10m'), ('G10m+di', 'G10m'), ('G5m', 'G10m')]

def nmin(met):
    # u stani a skoku je n pocet useku, u hlidace pocet epizod (smi byt 0)
    if met.startswith('rozchod'):
        return 0
    return 1 if met.startswith('stani') or met.startswith('skok') else 20

def nacti(adr):
    d = {}
    for f in sorted(glob.glob(os.path.join(adr, '*.txt'))):
        for l in io.open(f, encoding='utf-8', errors='replace'):
            p = l.strip().split('|')
            if p[0] != 'GD' or len(p) < 7:
                continue
            d[(p[1], p[2], p[3])] = dict(n=int(p[4]), p50=float(p[5]), p90=float(p[6]), navic=p[7] if len(p) > 7 else '')
    return d

# Meritka s jednim cislem na jizdu (p50 = p90)
JEDNO = {'od osy nad 2 m %', 'rozchod epizod', 'rozchod alarm s'}

def main():
    d = nacti(sys.argv[1])
    jizdy = sorted(set(k[0] for k in d) - VYRAZENE)
    print('jizd %d (vyrazeno %s)' % (len(jizdy), ', '.join(sorted(VYRAZENE))))
    dvojice = [(v, 'dnes') for v in VARIANTY] + DVOJICE
    for rezim in ('BEZ', 'S'):
        print()
        print('==== %s koridoru (varianta - zaklad %s; zaporny = varianta lepsi) ====' % ('BEZ' if rezim == 'BEZ' else 'S', rezim))
        for met in METRIKY:
            print(' -- %s%s' % (met, '  (NENI nezavisle)' if met.startswith('poza-GPS') else ''))
            for v, z in dvojice:
                for klic in (('p50',) if met in JEDNO else ('p50', 'p90')):
                    rozd = []; a = b = rem = 0
                    for j in jizdy:
                        x = d.get((j, '%s %s' % (v, rezim), met)); y = d.get((j, '%s %s' % (z, rezim), met))
                        if not x or not y or x['n'] < nmin(met) or y['n'] < nmin(met):
                            continue
                        dl = x[klic] - y[klic]
                        if dl != dl:
                            continue
                        rozd.append(dl)
                        if abs(dl) < 0.02: rem += 1
                        elif dl < 0: a += 1
                        else: b += 1
                    if not rozd:
                        continue
                    lo, hi = km.bootstrap(rozd)
                    print('    %-16s %s  jizd %2d: lepsi %2d / horsi %2d / rem %2d | median %+7.3f [%+7.3f; %+7.3f] | znam. p %.3f | Wilcoxon p %.3f | soucet %+8.2f'
                          % ('%s-%s' % (v, z), klic, len(rozd), a, b, rem, km.median(rozd), lo, hi, km.znamenko(a, a + b), km.wilcoxon(rozd), sum(rozd)))
    # Absolutni hodnoty po jizdach pro hlavni meritka (BEZ koridoru)
    print()
    print('==== po jizdach, BEZ koridoru: kamera-mapa p50 / od osy p50 / stani vychylka p90 ====')
    pritomne = [v for v in ['dnes'] + VARIANTY if any(k[1] == '%s BEZ' % v for k in d)]
    print('%-16s' % 'jizda' + ''.join('%20s' % v for v in pritomne))
    for j in jizdy:
        radek = []
        for v in pritomne:
            def g(m, k):
                x = d.get((j, '%s BEZ' % v, m))
                return x[k] if x and x['n'] >= nmin(m) else float('nan')
            radek.append('%5.2f/%5.2f/%6.2f' % (g('kamera-mapa pricne', 'p50'), g('od osy site', 'p50'), g('stani vychylka m', 'p90')))
        print('%-16s' % j + ''.join('%20s' % r for r in radek))

if __name__ == '__main__':
    main()
