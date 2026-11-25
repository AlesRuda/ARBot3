# Jednorazovy 1-D model jedne osy ze specifikace faze 3 (doc/plan-ekf-faze3-gps.md, 25. 11. 2026).
# Stav [p, eps], GPS = p + g*eps + w, Gauss-Markov 1. radu, limit kroku jako Ekf.MaxPositionStep.
# Pocita putovani odhadu ve stani a skok po rozjezdu s vynechanim GPS polohy v klidu a bez nej.
# Cisla plati jen pomerove mezi variantami (60 behu Monte Carlo, idealizovana odometrie).
# Spusteni: python doc/skripty/faze3_stani_1d.py
import numpy as np
# 1-D osa, stav [p, eps]; jizda 600 s (q_p jizda), stani T s (q_p 1e-4), pak jizda 30 s.
# Pravda chyby GPS: GM-1 nebo GM-2 (hladsi), sigma 0,6*g / 1,39 (=k*g), tau 60.
rng=np.random.default_rng(1)
f=10.0; dt=1/f
def truth(n,sig,T,kind):
    e=np.zeros(n); x=np.zeros(2)
    a=np.exp(-dt/T)
    if kind=='gm1':
        q=sig**2*(1-a*a)
        for i in range(1,n): e[i]=a*e[i-1]+rng.normal(0,np.sqrt(q))
        e[0]=rng.normal(0,sig)
        # re-run with proper init
        e2=np.zeros(n); e2[0]=rng.normal(0,sig)
        for i in range(1,n): e2[i]=a*e2[i-1]+rng.normal(0,np.sqrt(q))
        return e2
    else: # GM2 kriticky tlumeny: filtr dvakrat
        u=np.zeros(n); y=np.zeros(n)
        q=1.0
        for i in range(1,n):
            u[i]=a*u[i-1]+rng.normal(0,1); y[i]=a*y[i-1]+(1-a)*u[i]
        y=y[3000:] if n>3000 else y
        y=np.concatenate([np.zeros(n-len(y)),y]) if len(y)<n else y
        return y/np.std(y[n//2:])*sig
def run(Tr,skip,g=1.6,k=0.866,tau=60,sw=0.05,qdrive=0.004,qrest=1e-4,kind='gm1',sig_true=None,M=60,slew=0.5):
    nd=int(600*f); nr=int(Tr*f); na=int(30*f); n=nd+nr+na+4000
    sig=sig_true if sig_true else k*g
    steps=[];put=[]
    for m in range(M):
        e=truth(n,sig,tau if kind=='gm1' else 11.5,kind)[4000-0:][:nd+nr+na] if False else truth(n,sig,tau if kind=='gm1' else 11.5,kind)[4000:]
        # pravda p: jizda = nahodna prochazka q_true = qdrive*0.5 (DR chyba), stani = konst
        x=np.array([0.0,0.0]); P=np.diag([ (k*g)**2+(sw*g)**2,k*k]); P[0,1]=P[1,0]=-g*k*k
        z0=e[0]; x[0]=z0  # joint init, p_true=0
        ptrue=0.0; a=np.exp(-dt/tau); Qe=k*k*(1-a*a)
        R=(sw*g)**2; H=np.array([1.0,g])
        phat=[]
        for i in range(nd+nr+na):
            rest = nd<=i<nd+nr
            qp = qrest if rest else qdrive
            if not rest: ptrue+=rng.normal(0,np.sqrt(qdrive*dt*0.5))
            # predict
            x=np.array([x[0],a*x[1]]); F=np.diag([1,a]); P=F@P@F.T+np.diag([qp*dt,Qe])
            z=ptrue+g*e[i]+rng.normal(0,0.03)
            if not (rest and skip):
                S=H@P@H+R; K=P@H/S; nu=z-H@x
                dp=K[0]*nu
                L=slew*dt
                if slew>0 and abs(dp)>L:
                    Reff=abs(K[0]*S)*abs(nu)/L - (H@P@H)
                    S=H@P@H+max(Reff,R); K=P@H/S
                x=x+K*nu; P=(np.eye(2)-np.outer(K,H))@P
            phat.append(x[0]-ptrue)
        phat=np.array(phat)
        # putovani ve stani: posun za 60 s (RMS) uvnitr stani po 60 s od zacatku
        if nr>=1200:
            s=phat[nd+600:nd+nr]; put.append((s[-1]-s[0])/ (len(s)/f/60))
        # skok po rozjezdu: |phat(konec stani+5 s) - phat(konec stani)|
        steps.append(abs(phat[nd+nr+int(5*f)]-phat[nd+nr-1]))
    steps=np.array(steps)
    return np.sqrt(np.mean(np.array(put)**2)) if put else float('nan'), np.percentile(steps,50), np.percentile(steps,90)
for kind in ('gm1','gm2'):
  for Tr in (60,300):
    for skip in (False,True):
        r=run(Tr,skip,kind=kind)
        print(kind,'stani %3d s'%Tr,'skip' if skip else 'bez ', 'putovani RMS %.3f m/min  skok po rozjezdu p50 %.2f p90 %.2f m'%r)
