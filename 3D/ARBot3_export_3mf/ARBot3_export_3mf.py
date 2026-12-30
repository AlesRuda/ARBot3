import adsk.core, adsk.fusion, os, traceback

OUT = r'C:\work\projekty\ARBot3\3D'
PRE = 'ARBot3_'
ROOT = ['HorniDilKorpusu', 'HorniViko', 'SponaSloupku', 'SpodniDilKorpusu', 'SpodniViko', 'VikoDrzakuOstruhy']
IN_OCC = [('SponaBaterky', 'DrzakBaterky:1'), ('SpodekBudky', 'Budka:1'), ('Prusvitka', 'Budka:1'), ('KrytGPS', 'Budka:1')]
OCC = [('DrzakOstruhy', 'DrzakOstruhy:1'), ('DrzakKamer', 'DrzakKamer:1')]


def export_all():
    app = adsk.core.Application.get()
    design = adsk.fusion.Design.cast(app.activeProduct)
    if not design or not app.activeDocument.name.startswith('ARBot3'):
        return ['Aktivni dokument musi byt ARBot3.']
    root = design.rootComponent
    em = design.exportManager
    os.makedirs(OUT, exist_ok=True)
    saved = []
    out = []

    def occ(path):
        return [o for o in root.allOccurrences if o.fullPathName == path][0]

    def chain(path):
        return [o for o in root.allOccurrences if path == o.fullPathName or path.startswith(o.fullPathName + '+')]

    def bulb(o, v):
        saved.append((o, o.isLightBulbOn))
        o.isLightBulbOn = v

    def export(name, geo):
        p = os.path.join(OUT, PRE + name + '.3mf')
        ok = em.execute(em.createC3MFExportOptions(geo, p))
        out.append(name + (' OK' if ok and os.path.exists(p) else ' CHYBA'))

    try:
        for n in ROOT:
            b = root.bRepBodies.itemByName(n)
            bulb(b, True)
            export(n, b)
        for n, on in IN_OCC:
            b = occ(on).bRepBodies.itemByName(n)
            for o in chain(on):
                bulb(o, True)
            bulb(b, True)
            export(n, b)
        for n, on in OCC:
            for o in chain(on):
                bulb(o, True)
            export(n, occ(on))
        bud = occ('Budka:1')
        nap = occ('Budka:1+Napis:1')
        want = [bud.bRepBodies.itemByName('HorejsekBudky')] + list(nap.bRepBodies)
        paths = [w.assemblyContext.fullPathName for w in want]
        for o in root.allOccurrences:
            if o.fullPathName.startswith('Budka:1'):
                bulb(o, any(p == o.fullPathName or p.startswith(o.fullPathName + '+') for p in paths))
        for b in bud.bRepBodies:
            bulb(b, b.name == 'HorejsekBudky')
        for b in nap.bRepBodies:
            bulb(b, True)
        export('HorejsekBudky', bud)
    finally:
        for o, s in reversed(saved):
            o.isLightBulbOn = s
    return out


def run(context):
    ui = adsk.core.Application.get().userInterface
    try:
        ui.messageBox('\n'.join(export_all()), 'Export 3MF')
    except Exception:
        ui.messageBox(traceback.format_exc())
