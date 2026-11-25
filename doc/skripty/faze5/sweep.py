# Jednorazovy skript panelu ke specifikaci faze 5 (doc/plan-ekf-faze5-naklony.md, 25. 11. 2026).
# Prototyp, ne meridlo: krok A0-3 ho prevadi do ARBot.Analyze svislice. Cte jen zaznamy
# a vlastni .npz z extract.py; data (.npz) v repozitari nejsou.
# Citlivost na zisk akcelerometru (tau = 1/kp) a na kompenzaci dynamiky: konzistence kurzu z pole
# v zatackach (zmena za 2 s minus integral gyra, rob. sd) a rozpeti minutovych medianu proti GPS.
import sys, numpy as np
sys.path.insert(0, '.')
from tilt import *
from tilt2 import robust_sd
def prep(p):
    d = np.load(p); imu, mot, gps = d['imu'], d['mot'], d['gps']
    t = imu[:, 0]; acc = imu[:, 1:4]; gyro = imu[:, 4:7]; mag = imu[:, 10:13]
    v = 0.5 * (mot[:, 1] + mot[:, 2]); vi = np.interp(t, mot[:, 0], v)
    vs = movavg(t, vi.reshape(-1, 1), 0.3)[:, 0]
    vdot = movavg(t, np.gradient(vs, t).reshape(-1, 1), 0.3)[:, 0]
    wz = movavg(t, gyro[:, 2:3], 0.2)[:, 0]
    g = np.median(np.linalg.norm(acc, axis=1))
    return t, acc, gyro, mag, vs, vdot, wz, g, gps
for p in sys.argv[1:]:
    t, acc, gyro, mag, vs, vdot, wz, g, gps = prep(p)
    ig = np.concatenate([[0], np.cumsum(0.5 * (gyro[1:, 2] + gyro[:-1, 2]) * np.diff(t))])
    i0 = np.arange(0, len(t) - 200, 50); i1 = i0 + 200
    mv = np.abs(vs) > 0.3
    ok = (t[i1] - t[i0] < 2.2) & mv[i0] & mv[i1]
    turn = ok & (np.abs(ig[i1] - ig[i0]) > 20 * D2R)
    gt = gps[:, 0]; course = np.where(np.isfinite(gps[:, 8]), gps[:, 8], gps[:, 6]); gsp = gps[:, 9]
    okg = np.isfinite(course) & np.isfinite(gsp) & (gsp > 0.8); gt = gt[okg]; course = course[okg]
    ii = np.clip(np.searchsorted(t, gt), 0, len(t) - 1)
    sel = (np.abs(wz[ii]) < 0.05) & (np.abs(t[ii] - gt) < 0.02); mins = (gt // 60).astype(int)
    res = []
    for comp in (0, 1):
        ad = np.stack([vdot, vs * wz, 0*t], 1) * comp
        uacc = movavg(t, acc, 0.5) - movavg(t, ad, 0.5)
        accok = np.abs(np.linalg.norm(uacc, axis=1) / g - 1) < 0.05
        for tau in (2, 10, 30):
            u, _ = mahony(t, gyro, uacc, accok, 1.0 / tau, 0.02 / tau)
            fh = field_heading(u, mag)
            e = wrap((fh[i1] - fh[i0]) - (ig[i1] - ig[i0])) * R2D
            eg = wrap(fh[ii] - course) * R2D
            mm = np.array([np.median(eg[sel & (mins == m)]) for m in np.unique(mins) if (sel & (mins == m)).sum() >= 30])
            res.append('%s t%-2d zat %4.2f rozp %4.1f' % ('K' if comp else '-', tau, robust_sd(e[turn]), mm.max() - mm.min()))
    print('%-22s ' % p + ' | '.join(res))
