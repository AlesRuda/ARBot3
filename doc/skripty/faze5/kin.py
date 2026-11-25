# Jednorazovy skript panelu ke specifikaci faze 5 (doc/plan-ekf-faze5-naklony.md, 25. 11. 2026).
# Prototyp, ne meridlo: krok A0-3 ho prevadi do ARBot.Analyze svislice. Cte jen zaznamy
# a vlastni .npz z extract.py; data (.npz) v repozitari nejsou.
# Overeni kinematiky naklonu (p = pitch nos nahoru +, r = roll pravy bok dolu +, jako VN) a
# citlivosti kurzu z pole na naklon (ocekavano tan(I) pro vychodni slozku).
import numpy as np
from tilt import field_heading, wrap
def up(p, r): return np.array([np.sin(p), np.sin(r)*np.cos(p), np.cos(r)*np.cos(p)])
def rates(p, r, wx, wy, psidot):
    pd = -wy/np.cos(r) + psidot*np.cos(p)*np.tan(r)
    rd = wx - psidot*np.sin(p)
    return pd, rd
rng = np.random.default_rng(1)
err = 0
for k in range(2000):
    p, r = rng.uniform(-0.3, 0.3, 2); w = rng.uniform(-1, 1, 3)
    u = up(p, r); du = np.cross(u, w)          # du/dt = u x w
    # psidot z rovnice psidot = (sr wy + cr wz)/cp
    psidot = (np.sin(r)*w[1] + np.cos(r)*w[2])/np.cos(p)
    pd, rd = rates(p, r, w[0], w[1], psidot)
    h = 1e-6
    du_num = (up(p+pd*h, r+rd*h) - u)/h
    err = max(err, np.max(np.abs(du_num - du)))
print('max chyba kinematiky', err)
# kurz z pole: pole ve svete ENU s inklinaci I, telo natocene o psi, naklon p, r
I = np.radians(66.0)
def Rwb(psi, p, r):
    # telo FLU -> svet ENU: Rz(psi) * Ry(-p) * Rx(r)  (p nos nahoru = rotace o -p kolem Y, r = rotace o +r kolem X ... overi se up())
    cz, sz = np.cos(psi), np.sin(psi); cy, sy = np.cos(-p), np.sin(-p); cx, sx = np.cos(r), np.sin(r)
    Rz = np.array([[cz,-sz,0],[sz,cz,0],[0,0,1]]); Ry = np.array([[cy,0,sy],[0,1,0],[-sy,0,cy]]); Rx = np.array([[1,0,0],[0,cx,-sx],[0,sx,cx]])
    return Rz@Ry@Rx
# kontrola, ze up() odpovida Rwb
p, r = 0.1, -0.2
print('up z Rwb', (Rwb(0.7, p, r).T@np.array([0,0,1])).round(5), 'up()', up(p, r).round(5))
Bw = np.array([0, np.cos(I), -np.sin(I)])   # sever, dolu
for psi_deg in (90, 0, 180, 270, 45):
    psi = np.radians(psi_deg)
    m = Rwb(psi, 0, 0).T @ Bw
    d = 1e-4
    f0 = field_heading(up(0, 0)[None], m[None])[0]
    dp = (field_heading(up(d, 0)[None], m[None])[0] - field_heading(up(-d, 0)[None], m[None])[0])/(2*d)
    dr = (field_heading(up(0, d)[None], m[None])[0] - field_heading(up(0, -d)[None], m[None])[0])/(2*d)
    print('psi %3d: kurz z pole %.2f deg, d/dp %.3f, d/dr %.3f, tanI %.3f' % (psi_deg, np.degrees(f0), dp, dr, np.tan(I)))
