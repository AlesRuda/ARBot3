# Jednorazovy skript panelu ke specifikaci faze 5 (doc/plan-ekf-faze5-naklony.md, 25. 11. 2026).
# Prototyp, ne meridlo: krok A0-3 ho prevadi do ARBot.Analyze svislice. Cte jen zaznamy
# a vlastni .npz z extract.py; data (.npz) v repozitari nejsou.
# Doplnkove mereni k tilt.py: (a) rameno IMU z regrese, (b) sum smeru tize z akcelerometru
# na vzorek (pro R), (c) kurz z pole v zatackach proti integralu gyra, (d) souhrn kurz - GPS.
import sys, numpy as np
sys.path.insert(0, '.')
from tilt import *

def robust_sd(x):
    x = x[np.isfinite(x)]
    return 1.4826 * np.median(np.abs(x - np.median(x)))

def run(path, kp=0.1, ki=0.002, lever=(0, 0, 0), quiet=False):
    d = np.load(path)
    imu, mot, gps = d['imu'], d['mot'], d['gps']
    t = imu[:, 0]
    acc = imu[:, 1:4]; gyro = imu[:, 4:7]; graw = imu[:, 7:10]; mag = imu[:, 10:13]
    yaw, pitch, roll = vn_pitch_roll(imu[:, 13:17]); uvpe = up_from_vn(pitch, roll)
    v = 0.5 * (mot[:, 1] + mot[:, 2]); vi = np.interp(t, mot[:, 0], v)
    vs = movavg(t, vi.reshape(-1, 1), 0.3)[:, 0]
    vdot = movavg(t, np.gradient(vs, t).reshape(-1, 1), 0.3)[:, 0]
    wz = movavg(t, gyro[:, 2:3], 0.2)[:, 0]; wdot = movavg(t, np.gradient(wz, t).reshape(-1, 1), 0.3)[:, 0]
    g = np.median(np.linalg.norm(acc, axis=1))
    rx, ry, rz = lever
    adyn = np.stack([vdot - wz * wz * rx - wdot * ry, vs * wz + wdot * rx - wz * wz * ry, np.zeros_like(t)], 1)
    accs = movavg(t, acc, 0.5); adyns = movavg(t, adyn, 0.5)
    uacc = accs - adyns
    accok = np.abs(np.linalg.norm(uacc, axis=1) / g - 1) < 0.05
    u_m, b_m = mahony(t, gyro, uacc, accok, kp, ki)
    moving = np.abs(vs) > 0.3
    print('==', path, 'delka %.0f s, jizda %.0f s' % (t[-1], moving.sum() * 0.01))

    # (a) rameno: zbytek akcelerometru po odecteni g*u_MAH a [vdot, v*w, 0] regresi na clenech ramene
    resid = acc - g * u_m - np.stack([vdot, vs * wz, np.zeros_like(t)], 1)
    rs = movavg(t, resid, 0.5)
    sel = moving | (np.abs(wz) > 0.2)
    A = np.stack([-wz[sel] ** 2, -wdot[sel]], 1); yx = rs[sel, 0]
    B = np.stack([wdot[sel], -wz[sel] ** 2], 1); yy = rs[sel, 1]
    cx = np.linalg.lstsq(np.hstack([A, np.ones((len(yx), 1))]), yx, rcond=None)[0]
    cy = np.linalg.lstsq(np.hstack([B, np.ones((len(yy), 1))]), yy, rcond=None)[0]
    print('(a) rameno z regrese: x: rx=%.3f ry=%.3f c=%.3f | y: rx=%.3f ry=%.3f c=%.3f  [m, m/s2]' % (cx[0], cx[1], cx[2], cy[0], cy[1], cy[2]))
    print('    |w| > 0,5 rad/s: %.1f %% vzorku, w^2 p99 %.2f' % (100 * np.mean(np.abs(wz) > 0.5), np.percentile(wz ** 2, 99)))

    # (b) sum smeru tize na vzorek (nevyhlazene, s kompenzaci) proti MAH, za jizdy a ve stani
    ua_raw = acc - adyn
    e_raw = ang(ua_raw, u_m) * R2D
    na = np.abs(np.linalg.norm(ua_raw, axis=1) / g - 1)
    still = (np.abs(vs) < 0.01) & (np.abs(wz) < 0.01)
    print('(b) |smer a - MAH| na vzorek 100 Hz [deg]: jizda', stats(e_raw[moving]))
    print('                                         stani', stats(e_raw[still]))
    for k in (0.02, 0.05, 0.1):
        print('    jizda, |a| v +-%2.0f %%: podil %.0f %%, ' % (k * 100, 100 * np.mean(na[moving] < k)), stats(e_raw[moving & (na < k)]))
    for w in (0.05, 0.2, 0.5):
        aw = movavg(t, ua_raw, w)
        print('    prumer %.2f s: jizda' % w, stats(ang(aw, u_m)[moving] * R2D))

    # (c) kurz z pole v zatackach: zmena za 2 s proti integralu gyra z
    variants = {'VPE': uvpe, 'ACC': accs, 'ACCD': uacc, 'MAHk': u_m}
    fh = {k: field_heading(u, mag) for k, u in variants.items()}
    ig = np.concatenate([[0], np.cumsum(0.5 * (gyro[1:, 2] + gyro[:-1, 2]) * np.diff(t))])
    i0 = np.arange(0, len(t) - 200, 50); i1 = i0 + 200
    ok = (t[i1] - t[i0] < 2.2) & moving[i0] & moving[i1]
    turn = ok & (np.abs(ig[i1] - ig[i0]) > 20 * D2R)
    strt = ok & (np.abs(ig[i1] - ig[i0]) < 3 * D2R)
    print('(c) zmena kurzu z pole za 2 s minus integral gyra [deg]   (zatacky >20 deg n=%d | rovne n=%d)' % (turn.sum(), strt.sum()))
    for k, f in fh.items():
        e = wrap((f[i1] - f[i0]) - (ig[i1] - ig[i0])) * R2D
        print('    %-5s zatacky p50 %6.2f sd(rob) %5.2f p90|e| %5.2f | rovne sd(rob) %5.2f p90|e| %5.2f' % (
            k, np.median(e[turn]) if turn.sum() else np.nan, robust_sd(e[turn]) if turn.sum() else np.nan,
            np.percentile(np.abs(e[turn]), 90) if turn.sum() else np.nan, robust_sd(e[strt]), np.percentile(np.abs(e[strt]), 90)))

    # (d) proti GPS
    gt = gps[:, 0]; course = np.where(np.isfinite(gps[:, 8]), gps[:, 8], gps[:, 6]); gsp = gps[:, 9]
    okg = np.isfinite(course) & np.isfinite(gsp) & (gsp > 0.8)
    gt = gt[okg]; course = course[okg]
    ii = np.clip(np.searchsorted(t, gt), 0, len(t) - 1)
    sel = (np.abs(wz[ii]) < 0.05) & (np.abs(t[ii] - gt) < 0.02)
    mins = (gt // 60).astype(int)
    print('(d) kurz - GPS kurz [deg]: median, rob. sd, rozpeti minutovych medianu (min..max, >=30 vz.)')
    rows = {'VNyaw': wrap(yaw[ii] - course) * R2D}
    for k in ('ACC', 'ACCD', 'MAHk'):
        rows['pole/' + k] = wrap(fh[k][ii] - course) * R2D
    for k, e in rows.items():
        mm = [np.median(e[sel & (mins == m)]) for m in np.unique(mins) if (sel & (mins == m)).sum() >= 30]
        print('    %-10s med %6.2f  rsd %5.2f  min.mediany %6.1f .. %6.1f (n min %d)' % (
            k, np.median(e[sel]), robust_sd(e[sel]), min(mm) if mm else np.nan, max(mm) if mm else np.nan, len(mm)))
    return dict(t=t, u_m=u_m, b_m=b_m, g=g)

if __name__ == '__main__':
    for p in sys.argv[1:]:
        run(p)
