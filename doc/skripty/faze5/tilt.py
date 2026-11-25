# Jednorazovy skript panelu ke specifikaci faze 5 (doc/plan-ekf-faze5-naklony.md, 25. 11. 2026).
# Prototyp, ne meridlo: krok A0-3 ho prevadi do ARBot.Analyze svislice. Cte jen zaznamy
# a vlastni .npz z extract.py; data (.npz) v repozitari nejsou.
# Prototyp vlastni svislice nezavisle na VPE (faze 5 planu, jen offline, mimo repo).
# Vstup: .npz z extract.py. Body FLU, svet ENU, matematicky kurz, radiany.
# Varianty svislice:
#   VPE  - z kvaternionu VN (pitch/roll VPE)
#   ACC  - z akcelerometru vyhlazeneho 0,5 s bez kompenzace (jako Vn100Report.FieldHeading)
#   ACCD - totez s kompenzaci dynamickeho zrychleni (v-tecka podel X, v*omega pricne)
#   MAH  - Mahonyho filtr: gyro (komp. nebo syrove) + korekce z ACCD + bias x/y (integracni clen)
# Pro kazdou: kurz z pole (tytez vzorce jako Vn100Report.FieldHeading) proti GPS kurzu za jizdy.
import sys, numpy as np

D2R = np.pi / 180.0; R2D = 180.0 / np.pi

def wrap(a): return (a + np.pi) % (2 * np.pi) - np.pi

def vn_pitch_roll(q):
    x, y, z, w = q[:, 0], q[:, 1], q[:, 2], q[:, 3]
    pitch = np.arcsin(np.clip(2 * (y * z + w * x), -1, 1))
    roll = np.arctan2(-2 * (x * z - w * y), w * w - x * x - y * y + z * z)
    yaw = np.arctan2(-2 * (x * y - w * z), w * w - x * x + y * y - z * z)
    return yaw, pitch, roll

def up_from_vn(pitch, roll):
    # VN 3-2-1 ve FRD; prevod do FLU (negace Y, Z) -> smer "nahoru" v tele
    return np.stack([np.sin(pitch), np.sin(roll) * np.cos(pitch), np.cos(roll) * np.cos(pitch)], 1)

def movavg(t, x, w):
    # klouzavy prumer pres okno w [s] (centrovany), x (n,k)
    cs = np.cumsum(np.vstack([np.zeros((1, x.shape[1])), x]), 0)
    lo = np.searchsorted(t, t - w / 2); hi = np.searchsorted(t, t + w / 2)
    n = (hi - lo).reshape(-1, 1)
    return (cs[hi] - cs[lo]) / np.maximum(n, 1)

def field_heading(u, m):
    u = u / np.linalg.norm(u, axis=1, keepdims=True)
    mu = np.sum(m * u, 1, keepdims=True)
    h = m - mu * u
    ex = np.zeros_like(u); ex[:, 0] = 1
    f = ex - u[:, :1] * u
    f = f / np.linalg.norm(f, axis=1, keepdims=True)
    l = np.cross(u, f)
    az = np.arctan2(np.sum(h * l, 1), np.sum(h * f, 1))
    return wrap(np.pi / 2 - az)

def ang(a, b):
    a = a / np.linalg.norm(a, axis=1, keepdims=True); b = b / np.linalg.norm(b, axis=1, keepdims=True)
    return np.arccos(np.clip(np.sum(a * b, 1), -1, 1))

def mahony(t, gyro, uacc, accok, kp, ki, b0=None, bmax=None):
    # u = smer nahoru v tele; du/dt = u x w  (svet stoji, telo se toci w)
    n = len(t); u = np.zeros((n, 3)); bias = np.zeros((n, 3))
    uc = uacc[0] / np.linalg.norm(uacc[0]); b = np.zeros(3) if b0 is None else b0.copy()
    for i in range(n):
        if i > 0:
            dt = t[i] - t[i - 1]
            if dt <= 0 or dt > 0.5: dt = 0.0
            w = gyro[i] - b
            if accok[i]:
                ua = uacc[i] / np.linalg.norm(uacc[i]); e = np.cross(uc, ua)   # chyba: otoc odhad k akcelerometru
                w = w - kp * e                   # znamenko: du/dt = u x w, korekce tahne u k uacc
                b = b + ki * e * dt
                b[2] = 0.0                       # osa Z: svislice ji nepozoruje
            uc = uc + np.cross(uc, w) * dt
            uc = uc / np.linalg.norm(uc)
        u[i] = uc; bias[i] = b
    return u, bias

def stats(x):
    x = x[np.isfinite(x)]
    if len(x) == 0: return 'n=0'
    p = np.percentile(x, [10, 50, 90])
    return 'n=%6d p10 %7.2f p50 %7.2f p90 %7.2f sd %6.2f' % (len(x), p[0], p[1], p[2], np.std(x))

def main(path, lever=(0.0, 0.0, 0.0), kp=0.1, ki=0.002):
    d = np.load(path)
    imu, mot, gps = d['imu'], d['mot'], d['gps']
    t = imu[:, 0]
    acc = imu[:, 1:4]; gyro = imu[:, 4:7]; graw = imu[:, 7:10]; mag = imu[:, 10:13]
    q = imu[:, 13:17]; temp = imu[:, 20]
    yaw, pitch, roll = vn_pitch_roll(q)
    uvpe = up_from_vn(pitch, roll)

    # odometrie -> v, vdot na casech IMU
    v = 0.5 * (mot[:, 1] + mot[:, 2])
    vi = np.interp(t, mot[:, 0], v)
    vs = movavg(t, vi.reshape(-1, 1), 0.3)[:, 0]
    vdot = np.gradient(vs, t)
    vdot = movavg(t, vdot.reshape(-1, 1), 0.3)[:, 0]
    wz = movavg(t, gyro[:, 2:3], 0.2)[:, 0]
    wdot = np.gradient(wz, t)
    rx, ry, rz = lever
    adyn = np.stack([vdot - wz * wz * rx - wdot * ry, vs * wz + wdot * rx - wz * wz * ry, np.zeros_like(t)], 1)

    accs = movavg(t, acc, 0.5)
    adyns = movavg(t, adyn, 0.5)
    g = np.median(np.linalg.norm(acc, axis=1))
    print('soubor', path, ' delka %.0f s, |a| p50 %.3f m/s2 (%.1f %% proti 9,807)' % (t[-1], g, (g / 9.80665 - 1) * 100))

    moving = np.abs(vs) > 0.3
    still = (np.abs(vs) < 0.01) & (np.abs(wz) < 0.01)
    # 1) svislice VPE proti akcelerometru
    e_vpe_acc = ang(uvpe, accs) * R2D
    e_vpe_accd = ang(uvpe, accs - adyns) * R2D
    print('1) |svislice VPE - akcelerometr| [deg]  (vyhlazeno 0,5 s)')
    print('   stani            ', stats(e_vpe_acc[still]))
    print('   jizda bez komp.  ', stats(e_vpe_acc[moving]))
    print('   jizda s komp.    ', stats(e_vpe_accd[moving]))

    # 2) prototyp vlastni svislice
    uacc = accs - adyns
    na = np.linalg.norm(uacc, axis=1)
    accok = np.abs(na / g - 1) < 0.05
    gyc = gyro.copy()
    res = {}
    res['VPE'] = uvpe
    res['ACC'] = accs
    res['ACCD'] = uacc
    u_m, b_m = mahony(t, gyc, uacc, accok, kp, ki)
    res['MAHk'] = u_m
    if np.all(np.isfinite(graw[:, 0])):
        st0 = still & (t < t[np.argmax(moving)])
        b0 = np.median(graw[st0], 0) if st0.sum() > 100 else None
        if b0 is not None: b0[2] = 0
        u_r, b_r = mahony(t, graw, uacc, accok, kp, ki, b0=b0)
        res['MAHs'] = u_r
    else:
        b_r = None
    print('2) |vlastni svislice - VPE| za jizdy [deg]')
    for k in ('ACC', 'ACCD', 'MAHk', 'MAHs'):
        if k in res: print('   %-5s' % k, stats(ang(res[k], uvpe)[moving] * R2D))
    print('   |MAHk - ACCD| za jizdy', stats(ang(u_m, uacc)[moving] * R2D))
    if b_r is not None:
        print('   MAHs - MAHk za jizdy', stats(ang(u_r, u_m)[moving] * R2D))
        print('   bias syroveho gyra x/y z MAHs na konci [deg/h]: %.0f %.0f' % tuple(b_r[-1, :2] * R2D * 3600))
    print('   bias komp. gyra x/y z MAHk na konci [deg/h]: %.0f %.0f' % tuple(b_m[-1, :2] * R2D * 3600))

    # 3) kurz z pole proti GPS kurzu
    gt = gps[:, 0]; gcourse = gps[:, 6]; gori = gps[:, 8]; gsp = gps[:, 9]
    course = np.where(np.isfinite(gori), gori, gcourse)
    ok = np.isfinite(course) & np.isfinite(gsp) & (gsp > 0.8)
    gt = gt[ok]; course = course[ok]; gsp = gsp[ok]
    ii = np.clip(np.searchsorted(t, gt), 0, len(t) - 1)
    straight = np.abs(wz[ii]) < 0.05
    sel = straight & (np.abs(t[ii] - gt) < 0.02)
    print('3) kurz proti GPS kurzu (GPS > 0,8 m/s, |w| < 0,05 rad/s), [deg]: vzorku %d' % sel.sum())
    out = {}
    out['VNyaw'] = wrap(yaw[ii] - course) * R2D
    for k in ('VPE', 'ACC', 'ACCD', 'MAHk', 'MAHs'):
        if k in res:
            fh = field_heading(res[k][ii], mag[ii])
            out['pole/' + k] = wrap(fh - course) * R2D
    for k, e in out.items():
        print('   %-10s' % k, stats(e[sel]))
    # po minutach mediany
    print('   po minutach (median [deg]):  min  ' + '  '.join('%9s' % k for k in out))
    mins = (gt // 60).astype(int)
    for mm in np.unique(mins):
        s = sel & (mins == mm)
        if s.sum() < 30: continue
        print('   %26d  ' % mm + '  '.join('%9.1f' % np.median(e[s]) for e in out.values()) + '   n=%d' % s.sum())
    return res, out

if __name__ == '__main__':
    lev = (0, 0, 0)
    if len(sys.argv) > 2: lev = tuple(float(x) for x in sys.argv[2].split(','))
    main(sys.argv[1], lev)
