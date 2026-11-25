# Jednorazovy skript panelu ke specifikaci faze 5 (doc/plan-ekf-faze5-naklony.md, 25. 11. 2026).
# Prototyp, ne meridlo: krok A0-3 ho prevadi do ARBot.Analyze svislice. Cte jen zaznamy
# a vlastni .npz z extract.py; data (.npz) v repozitari nejsou.
# Rozdil vlastni svislice (MAHk) a svislice VPE v telesovem ramci: slozka X (~pitch) a Y (~roll),
# ve stani, za rovne jizdy podle rychlosti a pri zrychlovani/brzdeni. [deg]
import sys, numpy as np
sys.path.insert(0, '.')
from tilt import *
for p in sys.argv[1:]:
    d = np.load(p); imu, mot = d['imu'], d['mot']
    t = imu[:, 0]; acc = imu[:, 1:4]; gyro = imu[:, 4:7]
    yaw, pitch, roll = vn_pitch_roll(imu[:, 13:17]); uv = up_from_vn(pitch, roll)
    v = 0.5 * (mot[:, 1] + mot[:, 2]); vi = np.interp(t, mot[:, 0], v)
    vs = movavg(t, vi.reshape(-1, 1), 0.3)[:, 0]
    vdot = movavg(t, np.gradient(vs, t).reshape(-1, 1), 0.3)[:, 0]
    wz = movavg(t, gyro[:, 2:3], 0.2)[:, 0]
    g = np.median(np.linalg.norm(acc, axis=1))
    a0 = movavg(t, acc, 0.5)
    uacc = a0 - movavg(t, np.stack([vdot, vs * wz, 0*t], 1), 0.5)
    accok = np.abs(np.linalg.norm(uacc, axis=1) / g - 1) < 0.05
    u_m, _ = mahony(t, gyro, uacc, accok, 0.1, 0.002)
    du = (u_m - uv) * R2D
    da = (a0 / np.linalg.norm(a0, axis=1, keepdims=True) - uv) * R2D
    still = (np.abs(vs) < 0.01) & (np.abs(wz) < 0.01)
    strt = (np.abs(wz) < 0.05)
    rows = []
    for name, s in (('stani', still), ('v 0,3-0,8', strt & (vs > 0.3) & (vs < 0.8) & (np.abs(vdot) < 0.1)),
                    ('v 0,8-1,3', strt & (vs > 0.8) & (vs < 1.3) & (np.abs(vdot) < 0.1)),
                    ('v >1,3', strt & (vs > 1.3) & (np.abs(vdot) < 0.1)),
                    ('zrychl >0,2', strt & (vs > 0.3) & (vdot > 0.2)), ('brzdi <-0,2', strt & (vs > 0.3) & (vdot < -0.2))):
        if s.sum() < 100: rows.append('%s: -' % name); continue
        rows.append('%s: X %5.2f Y %5.2f (n %d)' % (name, np.median(du[s, 0]), np.median(du[s, 1]), s.sum()))
    print('%-22s own-VPE ' % p + ' | '.join(rows))
    s = strt & (vs > 0.8) & (np.abs(vdot) < 0.1)
    if s.sum() > 100:
        print('%-22s acc(bez komp)-VPE v>0,8 rovne: X %5.2f Y %5.2f;  vdot p50 %.3f' % ('', np.median(da[s, 0]), np.median(da[s, 1]), np.median(vdot[s])))
