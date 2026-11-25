# Jednorazovy skript panelu ke specifikaci faze 5 (doc/plan-ekf-faze5-naklony.md, 25. 11. 2026).
# Prototyp, ne meridlo: krok A0-3 ho prevadi do ARBot.Analyze svislice. Cte jen zaznamy
# a vlastni .npz z extract.py; data (.npz) v repozitari nejsou.
import sys, numpy as np
for p in sys.argv[1:]:
    d = np.load(p); imu = d['imu']; mot = d['mot']
    t = imu[:,0]; mag = imu[:,10:13]; temp = imu[:,20] if imu.shape[1] > 20 else np.full(len(t), np.nan)
    B = np.linalg.norm(mag, axis=1)
    v = 0.5*(mot[:,1]+mot[:,2]); vi = np.interp(t, mot[:,0], v)
    t0 = t[0]; m = ((t - t0)//60).astype(int)
    print('==', p, 'cols', imu.shape[1])
    rows = []
    for k in np.unique(m):
        q = m == k
        rows.append((k, np.median(B[q]), np.nanmedian(temp[q]) if np.isfinite(temp[q]).any() else np.nan, np.mean(np.abs(vi[q]) > 0.3)))
    Bm = np.array([r[1] for r in rows]); Tm = np.array([r[2] for r in rows])
    ok = np.isfinite(Tm)
    if ok.sum() > 3:
        c = np.polyfit(Tm[ok], Bm[ok], 1)
        r = np.corrcoef(Tm[ok], Bm[ok])[0,1]
        print('  |B| vs T: slope %.5f G/degC (%.3f %%/degC), r %.3f, T %.1f..%.1f, |B| %.4f..%.4f' % (c[0], 100*c[0]/np.median(Bm), r, np.nanmin(Tm), np.nanmax(Tm), Bm.min(), Bm.max()))
    for r in rows[::3]:
        print('   min %3d |B| %.4f T %5.1f jizda %.2f' % r)
