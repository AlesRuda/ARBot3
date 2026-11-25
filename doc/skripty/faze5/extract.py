# Jednorazovy skript panelu ke specifikaci faze 5 (doc/plan-ekf-faze5-naklony.md, 25. 11. 2026).
# Prototyp, ne meridlo: krok A0-3 ho prevadi do ARBot.Analyze svislice. Cte jen zaznamy
# a vlastni .npz z extract.py; data (.npz) v repozitari nejsou.
# Vytahne ze zaznamu .rec (pres .idx) IMUState (VN100), MotorStateBase a GPSState do .npz.
# Jen cte. Format podle Src/ARBot.Common (Message.cs, IMUState.ToData, MotorStateBase.ToData,
# GPSState.ToData, MessageIndex). Pouziti: python extract.py <zaznam.rec> <vystup.npz>
import struct, sys, numpy as np

def rd7(b, o):
    r = 0; s = 0
    while True:
        c = b[o]; o += 1; r |= (c & 0x7f) << s; s += 7
        if c < 0x80: return r, o

def read_index(p):
    data = open(p, 'rb').read()
    o = 0; out = []
    n = len(data)
    while o + 36 < n:
        try:
            seq, off, ln, cap, arr = struct.unpack_from('<qqiqq', data, o); o += 36
            l, o = rd7(data, o); mn = data[o:o+l].decode('utf-8', 'replace'); o += l
            l, o = rd7(data, o); nm = data[o:o+l].decode('utf-8', 'replace'); o += l
        except Exception:
            break
        out.append((off, ln, mn, nm))
    return out

class R:
    def __init__(s, b, o=0): s.b = b; s.o = o
    def u32(s): v = struct.unpack_from('<I', s.b, s.o)[0]; s.o += 4; return v
    def i32(s): v = struct.unpack_from('<i', s.b, s.o)[0]; s.o += 4; return v
    def i64(s): v = struct.unpack_from('<q', s.b, s.o)[0]; s.o += 8; return v
    def f64(s): v = struct.unpack_from('<d', s.b, s.o)[0]; s.o += 8; return v
    def b1(s): v = s.b[s.o] != 0; s.o += 1; return v
    def str(s):
        l, s.o = rd7(s.b, s.o); v = s.b[s.o:s.o+l].decode('utf-8', 'replace'); s.o += l; return v
    def v3(s):
        if not s.b1(): return None
        v = struct.unpack_from('<fff', s.b, s.o); s.o += 12; return v
    def q4(s):
        if not s.b1(): return None
        v = struct.unpack_from('<ffff', s.b, s.o); s.o += 16; return v
    def nd(s):
        if not s.b1(): return None
        return s.f64()
    def meta(s):
        s.u32(); s.u32(); s.i64(); s.i64(); return s.i64()

NAN3 = (np.nan, np.nan, np.nan)

def main(rec, outp):
    idx = read_index(rec + '.idx')
    want = {'IMUState', 'MotorStateBase', 'GPSState'}
    imu = []; mot = []; gps = []
    f = open(rec, 'rb')
    for off, ln, mn, nm in idx:
        if mn not in want: continue
        f.seek(off); b = f.read(ln)
        r = R(b)
        hdr = r.str()
        parts = hdr.split(':'); ver = int(parts[2])
        if mn == 'IMUState':
            t = r.meta()
            name = r.str() if ver >= 2 else ''
            absh = r.b1() if ver >= 3 else True
            if not absh: continue
            r.f64()
            mag = r.v3(); acc = r.v3(); aacc = r.v3(); gyro = r.v3(); tr = r.v3(); vel = r.v3()
            rot = r.q4(); unc = r.v3()
            magraw = r.v3() if ver >= 4 else None
            gyroraw = None; temp = None
            if ver >= 5:
                gyroraw = r.v3(); temp = r.nd()
            if rot is None or acc is None or gyro is None: continue
            imu.append((t,) + tuple(acc) + tuple(gyro) + tuple(gyroraw or NAN3) + tuple(mag or NAN3)
                       + tuple(rot) + tuple(unc or NAN3) + (temp if temp is not None else np.nan,))
        elif mn == 'MotorStateBase':
            t = r.meta()
            est = r.b1(); le = r.f64(); re_ = r.f64(); volt = r.f64(); lc = r.f64(); rc = r.f64()
            if ver >= 2:
                lw = r.f64(); rw = r.f64()
            else:
                continue
            hm = r.b1() if ver >= 3 else True
            if not hm: continue
            mot.append((t, lw, rw, lc, rc))
        elif mn == 'GPSState':
            t = r.meta()
            r.i64(); lat = r.f64(); lon = r.f64()
            if ver < 2: lat = np.radians(lat); lon = np.radians(lon)
            q = r.i32(); ns = r.i32(); hdop = r.f64(); alt = r.f64()
            dyn = r.nd(); dsp = r.nd(); ori = r.nd(); sp = r.nd()
            gps.append((t, lat, lon, q, ns, hdop, np.nan if dyn is None else dyn,
                        np.nan if dsp is None else dsp, np.nan if ori is None else ori,
                        np.nan if sp is None else sp))
    f.close()
    imu = np.array(imu, dtype=np.float64); mot = np.array(mot, dtype=np.float64); gps = np.array(gps, dtype=np.float64)
    # cas na sekundy od prvniho IMU
    t0 = imu[0, 0]
    for a in (imu, mot, gps):
        if len(a): a[:, 0] = (a[:, 0] - t0) / 1e7
    np.savez(outp, imu=imu, mot=mot, gps=gps, t0=t0)
    print('imu', imu.shape, 'mot', mot.shape, 'gps', gps.shape, 'delka', imu[-1, 0])

if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
