# Jednorazovy skript panelu ke specifikaci faze 5 (doc/plan-ekf-faze5-naklony.md, 25. 11. 2026).
# Prototyp, ne meridlo: krok A0-3 ho prevadi do ARBot.Analyze svislice. Cte jen zaznamy
# a vlastni .npz z extract.py; data (.npz) v repozitari nejsou.
# Oponentura faze 5 (provoz a data): rozklad "kurz z pole - VN yaw" na
#   (a) prispevek naklonu = kurz z pole se svislici z akcelerometru - kurz z pole se svislici VPE
#   (b) zaostavani VPE za vlastnim polem = kurz z pole se svislici VPE - VN yaw
# po minutach, jen jizda (|v kol| > 0,3 m/s), |a| brana 2 % kolem medianu (jako HeadingReferencesReport).
# Cil: overit, jestli hlidac postaveny jen na Delta = pole - yaw rozlisi chybu svislice VPE
# od zneplatnene kalibrace magnetometru (14. 9. 2026: zelezo kabelu ke kamerum).
# Vstup: .npz z proto/extract.py. Sloupce imu: t, acc3, gyro3, gyroraw3, mag3, rot4(x,y,z,w), unc3, temp.
import sys, numpy as np

R2D = 180.0 / np.pi

def wrap(a): return (a + np.pi) % (2 * np.pi) - np.pi

def vn_pitch_roll(q):
    x, y, z, w = q[:, 0], q[:, 1], q[:, 2], q[:, 3]
    pitch = np.arcsin(np.clip(2 * (y * z + w * x), -1, 1))
    roll = np.arctan2(-2 * (x * z - w * y), w * w - x * x - y * y + z * z)
    yaw = np.arctan2(-2 * (x * y - w * z), w * w - x * x + y * y - z * z)
    return yaw, pitch, roll

def up_from_vn(pitch, roll):
    return np.stack([np.sin(pitch), np.sin(roll) * np.cos(pitch), np.cos(roll) * np.cos(pitch)], 1)

def movavg(t, x, w):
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

def cmean(x): return np.arctan2(np.mean(np.sin(x)), np.mean(np.cos(x)))

def main(p):
    d = np.load(p)
    imu, mot = d['imu'], d['mot']
    t = imu[:, 0]; acc = imu[:, 1:4]; mag = imu[:, 10:13]; q = imu[:, 13:17]
    yaw, pitch, roll = vn_pitch_roll(q)
    u_vpe = up_from_vn(pitch, roll)
    a_s = movavg(t, acc, 1.0)
    an = np.linalg.norm(a_s, axis=1); aref = np.median(an)
    ok = (an > 0.98 * aref) & (an < 1.02 * aref) & np.all(np.isfinite(mag), 1)
    v = 0.5 * (mot[:, 1] + mot[:, 2])
    vi = np.interp(t, mot[:, 0], v)
    ok &= np.abs(vi) > 0.3
    F_acc = field_heading(a_s, mag)
    F_vpe = field_heading(u_vpe, mag)
    tilt = ang(u_vpe, a_s) * R2D
    dpsi = wrap(F_acc - F_vpe) * R2D        # prispevek naklonu
    lag = wrap(F_vpe - yaw) * R2D           # VPE proti vlastnimu poli
    delta = wrap(F_acc - yaw) * R2D          # co vidi hlidac
    B = np.linalg.norm(mag, axis=1)
    print(f'{p}: vzorku {len(t)}, jizda+brana {ok.sum()}, |B| p50 {np.median(B[ok]):.3f} G')
    print(' minuta  n      naklonVPE-acc p50  dpsi(naklon) p50  VPE-vlastni pole p50  Delta=pole-yaw p50   |B| p50')
    for k in range(int(t[-1] // 60) + 1):
        s = ok & (t >= 60 * k) & (t < 60 * (k + 1))
        if s.sum() < 200: continue
        print(f'  {k:4d} {s.sum():6d}   {np.median(tilt[s]):12.2f}   {np.median(dpsi[s]):14.2f}   '
              f'{np.median(lag[s]):18.2f}   {np.median(delta[s]):16.2f}   {np.median(B[s]):7.3f}')
    s = ok
    print(f' celkem: naklon p50 {np.median(tilt[s]):.2f}, |dpsi| p50 {np.median(np.abs(dpsi[s])):.2f}, '
          f'|VPE-vlastni| p50 {np.median(np.abs(lag[s])):.2f}, |Delta| p50 {np.median(np.abs(delta[s])):.2f}')

if __name__ == '__main__':
    for p in sys.argv[1:]: main(p)
