# Prevod modelu 3D/*.3mf (export z Fusion 360) na data pro 3D prohlizec webu
# (web/assets/model/prohlizec.js). Spousti se rucne po kazdem novem exportu, z korene repozitare:
#
#   python tools/model3d.py
#
# Vystup web/assets/model/arbot-800.js: jedno volani arbotModel("<base64>"). Je to skript a ne
# binarni soubor schvalne: fetch() ze stranky otevrene z disku (file://) prohlizec zablokuje,
# <script> ne. Obsah po dekodovani: uint32 delka hlavicky, hlavicka JSON (UTF-8, doplnena
# mezerami na nasobek 4), pak data. Dil = int16 vrcholy (krok KROK mm), trojuhelniky a hrany
# (uint16, nebo uint32 u dilu s vice nez 65535 vrcholy). Normaly pocita az shader.
#
# Souradnice jsou spolecne souradnice sestavy z Fusion [mm]: Y nahoru, X do strany, -Z vpred.
# Vyjimka je SponaBaterky, ta je v souradnicich sve komponenty, proto v sestave neni.
# Dily "netistene" (kola, trubky, ostruha) model neobsahuje, jsou tu jen naznacene: osy trubek
# jsou dopocitane z patek ve viku a otvoru v budce, osa kol z otvoru pro motor, kola podle mereni
# (170 x 60 mm, stredy 380 mm od sebe), ostruha je od oka.
import base64, json, os, struct, sys, zipfile
import xml.etree.ElementTree as ET
import numpy as np

KROK = 0.02
VSTUP, VYSTUP = '3D', 'web/assets/model/arbot-800.js'
NS = '{http://schemas.microsoft.com/3dmanufacturing/core/2015/02}'

# id dilu (= jmeno souboru bez predpony): posun pri rozlozeni sestavy [mm]
DILY = {
    'HorniDilKorpusu': (0, 0, 0), 'SpodniDilKorpusu': (0, -90, 0), 'SpodniViko': (0, -150, 0),
    'HorniViko': (0, 70, 0), 'DrzakOstruhy': (0, 0, 90), 'VikoDrzakuOstruhy': (0, 60, 90),
    'SponaSloupku': (60, 90, 60), 'SpodekBudky': (0, 170, 0), 'HorejsekBudky': (0, 230, 0),
    'KrytGPS': (0, 280, 0), 'Prusvitka': (0, 280, 0), 'DrzakKamer': (0, 190, -110),
    'SponaBaterky': None,
}


def nacti(jmeno):
    """Vrati seznam teles (vrcholy, trojuhelniky) ze souboru 3MF."""
    with zipfile.ZipFile(os.path.join(VSTUP, 'ARBot3_%s.3mf' % jmeno)) as z:
        koren = ET.fromstring(z.read('3D/3dmodel.model'))
    if koren.get('unit') != 'millimeter':
        sys.exit('%s: cekam milimetry, je %s' % (jmeno, koren.get('unit')))
    for i in koren.iter(NS + 'item'):
        if i.get('transform'):
            sys.exit('%s: transformace v <build> se neumi' % jmeno)
    out = []
    for m in koren.iter(NS + 'mesh'):
        v = np.array([[float(a.get(k)) for k in 'xyz'] for a in m.iter(NS + 'vertex')])
        f = np.array([[int(a.get(k)) for k in ('v1', 'v2', 'v3')] for a in m.iter(NS + 'triangle')])
        out.append((v, f))
    return out


def spoj(telesa):
    v, f, n = [], [], 0
    for a, b in telesa:
        v.append(a); f.append(b + n); n += len(a)
    return np.vstack(v), np.vstack(f)


def hrany(v, f, uhel=30.0):
    """Hrany, na kterych se plocha lame o vic nez `uhel` stupnu (obrys pro cteni tvaru)."""
    t = v[f]
    n = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0])
    n /= np.linalg.norm(n, axis=1)[:, None] + 1e-12
    sous = {}
    for i, (a, b, c) in enumerate(f.tolist()):
        for p, q in ((a, b), (b, c), (c, a)):
            sous.setdefault((min(p, q), max(p, q)), []).append(i)
    mez = np.cos(np.radians(uhel))
    return np.array([e for e, s in sous.items() if len(s) != 2 or n[s[0]] @ n[s[1]] < mez], int).reshape(-1, 2)


def rotacni(a, b, profil, seg=48):
    """Rotacni teleso kolem osy a->b; profil = [(podil delky, polomer)], konce se zavrou."""
    a, b = np.array(a, float), np.array(b, float)
    o = (b - a) / np.linalg.norm(b - a)
    u = np.cross(o, [0, 0, 1.0] if abs(o[2]) < .9 else [1.0, 0, 0]); u /= np.linalg.norm(u)
    w = np.cross(o, u)
    fi = np.arange(seg) * 2 * np.pi / seg
    kruh = np.cos(fi)[:, None] * u + np.sin(fi)[:, None] * w
    v = np.vstack([a + (b - a) * s + kruh * r for s, r in profil] + [a + (b - a) * profil[0][0], a + (b - a) * profil[-1][0]])
    f, m = [], len(profil)
    for k in range(m - 1):
        for i in range(seg):
            j = (i + 1) % seg
            f += [[k * seg + i, k * seg + j, (k + 1) * seg + j], [k * seg + i, (k + 1) * seg + j, (k + 1) * seg + i]]
    for i in range(seg):
        j = (i + 1) % seg
        f += [[m * seg, j, i], [m * seg + 1, (m - 1) * seg + i, (m - 1) * seg + j]]
    return v, np.array(f)


def main():
    casti = []

    def pridej(id_, v, f, posun, druh):
        casti.append((id_, v, f, posun, druh))

    for jm, posun in DILY.items():
        tel = nacti(jm)
        if jm == 'HorejsekBudky':       # napis je z osmi samostatnych teles
            tel.sort(key=lambda t: len(t[0]))
            pridej(jm, *spoj(tel[:-1]), posun, 'napis')
            pridej(jm, *tel[-1], posun, 'dil')
            continue
        v, f = spoj(tel)
        if jm == 'SponaSloupku':        # tyz dil 4x, zrcadlove podle stredu budky (x = 0, z = 0,8)
            # Predloha je v rohu -X +Z. Pri rozlozeni jde kazda spona sikmo ven od sve trubky;
            # posun jen nahoru (stejny jako HorniViko) by ji nechal sedet na patce.
            for sx in (1, -1):
                for sz in (1, -1):
                    pridej(jm, v * [sx, 1, sz] + [0, 0, 0.8 * (1 - sz)], f,
                           (-sx * posun[0], posun[1], sz * posun[2]), 'dil')
            continue
        pridej(jm, v, f, posun or (0, 0, 0), 'dil' if posun else 'mimo')

    OSA_Y, OSA_Z = -26.0, -83.5         # stred otvoru pro motor v boku spodniho dilu korpusu
    trubky = [rotacni((sx * 125.1, 71, 0.8 + sz * 131.7), (sx * 34.8, 360, 0.8 + sz * 36.8), [(0, 11), (1, 11)], 32)
              for sx in (1, -1) for sz in (1, -1)]
    pridej('trubky', *spoj(trubky), (0, 110, 0), 'kov')
    for s in (1, -1):
        p = lambda x: (s * x, OSA_Y, OSA_Z)
        pridej('kola', *rotacni(p(160), p(220), [(0, 60), (0, 78), (.12, 85), (.88, 85), (1, 78), (1, 60)]), (s * 90, -90, 0), 'guma')
        pridej('kola', *rotacni(p(145), p(221), [(0, 14), (.2, 14), (.2, 60), (1, 60)]), (s * 90, -90, 0), 'kov')
    zem = OSA_Y - 85
    pridej('ostruha', *spoj([rotacni((0, 0, 235), (0, zem + 72, 235), [(0, 7), (1, 7)], 24),
                             rotacni((0, zem + 72, 235), (0, zem + 40, 258), [(0, 16), (1, 13)], 24)]), (0, -70, 90), 'kov')
    pridej('ostruha', *rotacni((-12, zem + 40, 258), (12, zem + 40, 258), [(0, 36), (.2, 40), (.8, 40), (1, 36)]), (0, -70, 90), 'kolecko')

    data, hlav = b'', []
    for id_, v, f, posun, druh in casti:
        e = hrany(v, f)
        q = np.round(v / KROK)
        if abs(q).max() > 32767:
            sys.exit(id_ + ': souradnice se nevejdou do int16')
        typ = '<u4' if len(v) > 65535 else '<u2'
        h = {'id': id_, 'druh': druh, 'posun': list(posun), 'nv': len(v), 'nt': int(f.size), 'nh': int(e.size), 'b': 4 if typ == '<u4' else 2,
             'min': v.min(0).round(1).tolist(), 'max': v.max(0).round(1).tolist()}
        for klic, blok in (('ov', q.astype('<i2').tobytes()), ('ot', f.astype(typ).tobytes()), ('oh', e.astype(typ).tobytes())):
            data += b'\0' * (-len(data) % 4)
            h[klic] = len(data)
            data += blok
        hlav.append(h)
    j = json.dumps({'krok': KROK, 'dily': hlav}, separators=(',', ':')).encode()
    j += b' ' * (-len(j) % 4)
    with open(VYSTUP, 'w', encoding='ascii', newline='\n') as o:
        o.write('arbotModel("%s");\n' % base64.b64encode(struct.pack('<I', len(j)) + j + data).decode())
    print('OK: %d casti, %d trojuhelniku -> %s (%d kB)' % (len(casti), sum(h['nt'] for h in hlav) // 3, VYSTUP, os.path.getsize(VYSTUP) // 1024))


if __name__ == '__main__':
    main()
