# Jednorazovy skript panelu ke specifikaci faze 5 (doc/plan-ekf-faze5-naklony.md, 25. 11. 2026).
# Prototyp, ne meridlo: krok A0-3 ho prevadi do ARBot.Analyze svislice. Cte jen zaznamy
# a vlastni .npz z extract.py; data (.npz) v repozitari nejsou.
# Zavislost chyby kurzu na kurzu (1. harmonicka) pro VN yaw a kurz z pole s vlastni svislici.
import sys, numpy as np
sys.path.insert(0, '.')
from tilt import *
def fit(psi, e):
    A = np.stack([np.ones_like(psi), np.cos(psi), np.sin(psi), np.cos(2*psi), np.sin(2*psi)], 1)
    c = np.linalg.lstsq(A, e, rcond=None)[0]
    r = e - A @ c
    return c, np.std(r)
for p in sys.argv[1:]:
    d = np.load(p); imu, mot, gps = d['imu'], d['mot'], d['gps']
    t = imu[:, 0]; acc = imu[:, 1:4]; gyro = imu[:, 4:7]; mag = imu[:, 10:13]
    yaw, pitch, roll = vn_pitch_roll(imu[:, 13:17])
    v = 0.5 * (mot[:, 1] + mot[:, 2]); vi = np.interp(t, mot[:, 0], v)
    vs = movavg(t, vi.reshape(-1, 1), 0.3)[:, 0]
    vdot = movavg(t, np.gradient(vs, t).reshape(-1, 1), 0.3)[:, 0]
    wz = movavg(t, gyro[:, 2:3], 0.2)[:, 0]
    g = np.median(np.linalg.norm(acc, axis=1))
    uacc = movavg(t, acc, 0.5) - movavg(t, np.stack([vdot, vs * wz, 0*t], 1), 0.5)
    accok = np.abs(np.linalg.norm(uacc, axis=1) / g - 1) < 0.05
    u_m, _ = mahony(t, gyro, uacc, accok, 0.1, 0.002)
    fh = field_heading(u_m, mag); fv = field_heading(up_from_vn(pitch, roll), mag)
    gt = gps[:, 0]; course = np.where(np.isfinite(gps[:, 8]), gps[:, 8], gps[:, 6]); gsp = gps[:, 9]
    ok = np.isfinite(course) & np.isfinite(gsp) & (gsp > 0.8); gt = gt[ok]; course = course[ok]
    ii = np.clip(np.searchsorted(t, gt), 0, len(t) - 1)
    sel = (np.abs(wz[ii]) < 0.05) & (np.abs(t[ii] - gt) < 0.02)
    # smery: kolik vzorku v kazdem kvadrantu
    q = np.histogram(np.mod(course[sel], 2*np.pi), bins=4, range=(0, 2*np.pi))[0]
    out = []
    for name, h in (('VNyaw', yaw), ('pole/VPE', fv), ('pole/own', fh)):
        e = wrap(h[ii] - course)[sel] * R2D
        m = np.abs(e - np.median(e)) < 30
        c, s = fit(course[sel][m], e[m])
        out.append('%s c0 %5.1f H1 %4.1f H2 %4.1f rsd %4.1f' % (name, c[0], np.hypot(c[1], c[2]), np.hypot(c[3], c[4]), s))
    print('%-24s kvadranty %s | %s' % (p, q, ' | '.join(out)))
