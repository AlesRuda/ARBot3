# Jednorazovy skript panelu ke specifikaci faze 5 (doc/plan-ekf-faze5-naklony.md, 25. 11. 2026).
# Prototyp, ne meridlo: krok A0-3 ho prevadi do ARBot.Analyze svislice. Cte jen zaznamy
# a vlastni .npz z extract.py; data (.npz) v repozitari nejsou.
# Kurz z pole (vlastni svislice MAHk) vyhlazeny gyrem jako by to delal EKF (komplementarne,
# tau = 30 s, odecet 1 Hz), proti VN yaw; po minutach. K tomu ukazatel mistni poruchy pole:
# |B| a sklon pole s vlastni svislici proti medianu zaznamu.
import sys, numpy as np
sys.path.insert(0, '.')
from tilt import *

def robust_sd(x):
    x = x[np.isfinite(x)]
    return 1.4826 * np.median(np.abs(x - np.median(x)))

def comp_heading(t, wz, meas_t_idx, meas, tau, gate_w=None):
    # integrace gyra + korekce odecty meas (1 Hz) se ziskem dt_meas/tau
    psi = np.zeros(len(t)); p = meas[0]; j = 0; last = t[meas_t_idx[0]]
    mi = set(meas_t_idx.tolist()); k = dict(zip(meas_t_idx.tolist(), meas.tolist()))
    for i in range(len(t)):
        if i > 0:
            dt = t[i] - t[i - 1]
            if 0 < dt < 0.5: p = p + wz[i] * dt
        if i in k and (gate_w is None or gate_w[i]):
            a = min(1.0, (t[i] - last) / tau); last = t[i]
            p = p + a * wrap(k[i] - p)
        psi[i] = wrap(p)
    return psi

def main(path, tau=30.0):
    d = np.load(path)
    imu, mot, gps = d['imu'], d['mot'], d['gps']
    t = imu[:, 0]; acc = imu[:, 1:4]; gyro = imu[:, 4:7]; mag = imu[:, 10:13]
    yaw, pitch, roll = vn_pitch_roll(imu[:, 13:17])
    v = 0.5 * (mot[:, 1] + mot[:, 2]); vi = np.interp(t, mot[:, 0], v)
    vs = movavg(t, vi.reshape(-1, 1), 0.3)[:, 0]
    vdot = movavg(t, np.gradient(vs, t).reshape(-1, 1), 0.3)[:, 0]
    wz = movavg(t, gyro[:, 2:3], 0.2)[:, 0]
    g = np.median(np.linalg.norm(acc, axis=1))
    adyn = np.stack([vdot, vs * wz, np.zeros_like(t)], 1)
    uacc = movavg(t, acc, 0.5) - movavg(t, adyn, 0.5)
    accok = np.abs(np.linalg.norm(uacc, axis=1) / g - 1) < 0.05
    u_m, b_m = mahony(t, gyro, uacc, accok, 0.1, 0.002)
    fh = field_heading(u_m, mag)
    # ukazatele poruchy pole: |B| a sklon s vlastni svislici
    mn = np.linalg.norm(mag, axis=1)
    incl = np.arcsin(np.clip(-np.sum(mag * u_m, 1) / mn, -1, 1)) * R2D
    B0 = np.median(mn); I0 = np.median(incl)
    dB = (mn / B0 - 1) * 100; dI = incl - I0
    # odecty 1 Hz
    idx = np.searchsorted(t, np.arange(t[0] + 1, t[-1], 1.0)); idx = idx[idx < len(t)]
    psi = comp_heading(t, gyro[:, 2], idx, fh[idx], tau)
    gate = (np.abs(dB) < 3) & (np.abs(dI) < 2)
    psi_g = comp_heading(t, gyro[:, 2], idx, fh[idx], tau, gate_w=gate)
    gt = gps[:, 0]; course = np.where(np.isfinite(gps[:, 8]), gps[:, 8], gps[:, 6]); gsp = gps[:, 9]
    okg = np.isfinite(course) & np.isfinite(gsp) & (gsp > 0.8)
    gt = gt[okg]; course = course[okg]
    ii = np.clip(np.searchsorted(t, gt), 0, len(t) - 1)
    sel = (np.abs(wz[ii]) < 0.05) & (np.abs(t[ii] - gt) < 0.02)
    mins = (gt // 60).astype(int)
    rows = {'VNyaw': wrap(yaw[ii] - course) * R2D, 'pole1Hz': wrap(fh[ii] - course) * R2D,
            'EKFpole': wrap(psi[ii] - course) * R2D, 'EKFpole+b': wrap(psi_g[ii] - course) * R2D}
    print('==', path, ' |B| p50 %.4f G, sklon p50 %.2f deg, brana poruchy (|dB|<3 %%, |dI|<2 deg) pusti %.0f %%' % (B0, I0, 100 * gate[idx].mean()))
    for k, e in rows.items():
        mm = [np.median(e[sel & (mins == m)]) for m in np.unique(mins) if (sel & (mins == m)).sum() >= 30]
        mm = np.array(mm)
        print('   %-10s med %6.2f rsd %5.2f | minutove mediany %6.1f .. %6.1f, sd %5.2f (n %d)' % (
            k, np.median(e[sel]), robust_sd(e[sel]), mm.min(), mm.max(), mm.std(), len(mm)))
    print('   minuta:  ' + ' '.join('%9s' % k for k in rows) + '   dB[%] dI[deg] (p50 minuty)')
    tm = (t // 60).astype(int)
    for m in np.unique(mins):
        s = sel & (mins == m)
        if s.sum() < 30: continue
        q = tm == m
        print('   %5d    ' % m + ' '.join('%9.1f' % np.median(e[s]) for e in rows.values())
              + '   %5.1f %6.1f' % (np.median(dB[q]), np.median(dI[q])))

if __name__ == '__main__':
    for p in sys.argv[1:]:
        main(p)
