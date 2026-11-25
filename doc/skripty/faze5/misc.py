# Jednorazovy skript panelu ke specifikaci faze 5 (doc/plan-ekf-faze5-naklony.md, 25. 11. 2026).
# Prototyp, ne meridlo: krok A0-3 ho prevadi do ARBot.Analyze svislice. Cte jen zaznamy
# a vlastni .npz z extract.py; data (.npz) v repozitari nejsou.
# Velikost naklonu, uhlove rychlosti x/y (vibrace), bias gyra x/y z Mahonyho filtru (komp. a syrove)
# na zacatku a konci, teplota.
import sys, numpy as np
sys.path.insert(0, '.')
from tilt import *
for p in sys.argv[1:]:
    d = np.load(p); imu, mot = d['imu'], d['mot']
    t = imu[:, 0]; acc = imu[:, 1:4]; gyro = imu[:, 4:7]; graw = imu[:, 7:10]; temp = imu[:, 20]
    v = 0.5 * (mot[:, 1] + mot[:, 2]); vi = np.interp(t, mot[:, 0], v)
    vs = movavg(t, vi.reshape(-1, 1), 0.3)[:, 0]
    vdot = movavg(t, np.gradient(vs, t).reshape(-1, 1), 0.3)[:, 0]
    wz = movavg(t, gyro[:, 2:3], 0.2)[:, 0]
    g = np.median(np.linalg.norm(acc, axis=1))
    uacc = movavg(t, acc, 0.5) - movavg(t, np.stack([vdot, vs * wz, 0*t], 1), 0.5)
    accok = np.abs(np.linalg.norm(uacc, axis=1) / g - 1) < 0.05
    u_m, b_m = mahony(t, gyro, uacc, accok, 0.1, 0.002)
    tilt = np.arccos(np.clip(u_m[:, 2], -1, 1)) * R2D
    mv = np.abs(vs) > 0.3
    pr = np.std(gyro[mv, 0]) * R2D; qr = np.std(gyro[mv, 1]) * R2D
    s = 'naklon p50 %.1f p99 %.1f max %.1f deg | sd gyra x/y za jizdy %.1f/%.1f deg/s' % (np.median(tilt), np.percentile(tilt, 99), tilt.max(), pr, qr)
    H = 3600 * R2D
    n = len(t); a = slice(int(0.1*n), int(0.12*n)); z = slice(int(0.97*n), n)
    s += ' | bias komp. x/y [deg/h] po 10 %% %.0f/%.0f, konec %.0f/%.0f' % (b_m[a, 0].mean()*H, b_m[a, 1].mean()*H, b_m[z, 0].mean()*H, b_m[z, 1].mean()*H)
    if np.all(np.isfinite(graw[:, 0])):
        still = (np.abs(vs) < 0.01) & (np.abs(wz) < 0.01)
        st0 = still & (t < t[np.argmax(mv)])
        b0 = np.median(graw[st0], 0) if st0.sum() > 100 else np.zeros(3)
        b0[2] = 0
        u_r, b_r = mahony(t, graw, uacc, accok, 0.1, 0.002, b0=b0)
        s += ' | syrove: start %.0f/%.0f, konec %.0f/%.0f; T %.1f..%.1f C' % (b0[0]*H, b0[1]*H, b_r[z, 0].mean()*H, b_r[z, 1].mean()*H, np.nanmin(temp), np.nanmax(temp))
        s += ' | |MAHs-MAHk| za jizdy p50 %.2f p90 %.2f' % (np.median(ang(u_r, u_m)[mv])*R2D, np.percentile(ang(u_r, u_m)[mv], 90)*R2D)
    print('%-22s %s' % (p, s))
