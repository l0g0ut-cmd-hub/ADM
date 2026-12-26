# Траектория камеры: path.py сценарий.film [show] → сценарий.film.path (x y z курс наклон угол фокус на каждый кадр);
# show — ещё и таблица: скорость, повороты, расстояния до предметов
import numpy as np,sys,os
def load(p):
    K=[];C=[]
    for l in open(p,encoding='utf-8'):
        a=l.split('#')[0].split()
        if len(a)<2: continue
        if a[1]=='cam': K.append((float(a[0]),[float(x) for x in a[2:9]],float(a[9]) if len(a)>9 else 0))
        else: C.append((float(a[0]),a[1:]))
    K.sort(key=lambda k:k[0]); return K,C
def slopes(t,y):
    n=len(t);m=np.zeros(n);H=np.diff(t);D=np.diff(y)/H
    for i in range(1,n-1):
        a,b=D[i-1],D[i]
        if a*b>0: w1=2*H[i]+H[i-1];w2=H[i]+2*H[i-1];m[i]=(w1+w2)/(w1/a+w2/b)
    m[0]=D[0];m[-1]=D[-1];return m
FPS=int(os.environ.get('FPS',60))   # траектория считается под частоту съёмки
def path(K,fps=FPS,end=None,sig=0.32):
    from scipy.interpolate import CubicHermiteSpline as CH
    t=np.array([k[0] for k in K]);v=np.array([k[1] for k in K]);d=v[:,3:6]-v[:,:3]
    yaw=np.degrees(np.unwrap(np.arctan2(d[:,0],d[:,2])));pit=-np.degrees(np.arctan2(d[:,1],np.hypot(d[:,0],d[:,2])))
    foc=np.array([k[2] or np.linalg.norm(q) for k,q in zip(K,d)]);Y=np.c_[v[:,:3],yaw,pit,v[:,6],foc];end=end or t[-1];N=int(np.ceil(end*fps))+1;T=np.arange(N)/fps;q=np.clip(T,t[0],t[-1])
    R=np.stack([CH(t,Y[:,c],slopes(t,Y[:,c]))(q) for c in range(7)],1)
    r=int(np.ceil(sig*4*fps));w=np.exp(-(np.arange(-r,r+1)/fps/sig)**2/2);w/=w.sum()
    P=np.pad(R,((r,r),(0,0)),'edge');return T,np.stack([np.convolve(P[:,c],w,'valid') for c in range(7)],1)
if __name__=='__main__':
    K,C=load(sys.argv[1]);g=lambda n,d:next((float(c[1][1]) if len(c[1])>1 else c[0] for c in C if c[1][0]==n),d);T,R=path(K,end=g('end',None),sig=g('smooth',.32))
    open(sys.argv[1]+'.path','w').write('\n'.join(' '.join(f'{x:.5f}' for x in r) for r in R)+'\n')
    if len(sys.argv)<3: sys.exit()
    p=R[:,:3];a,b=np.radians(R[:,3]),np.radians(R[:,4]);d=np.c_[np.sin(a)*np.cos(b),-np.sin(b),np.cos(a)*np.cos(b)]
    v=np.linalg.norm(np.diff(p,axis=0),axis=1)*60
    w=np.degrees(np.arccos(np.clip((d[1:]*d[:-1]).sum(1),-1,1)))*60
    yaw=R[:,3];pit=R[:,4]
    def box(p,a,b): q=np.maximum(np.maximum(np.array(a)-p,0),p-np.array(b));return np.linalg.norm(q,axis=1)
    B={'adm':((-.245,0,.19),(.245,.675,.84)),'desk':((-1.69,.70,.70),(-.49,.752,1.30)),'laptop':((-1.09,.75,.82),(-.72,.98,1.17)),'chair':((-1.27,0,.18),(-.75,.96,.68)),'wall':((-9,0,1.35),(9,3,2)),'cash':((.65,0,-.35),(1.1,1.6,.15)),'part':((2.45,0,-.7),(2.55,3,1.4)),'coll':((-1.2,0,-1.0),(-.7,1.6,-.55))}
    D={k:box(p,*b) for k,b in B.items()}
    print('  t    x     y     z    yaw  pitch fov  м/с  °/с  ближайшее')
    for i in range(0,len(T)-1,30):
        n=min(D,key=lambda k:D[k][i]); s=slice(i,min(i+30,len(v)))
        print(f"{T[i]:5.1f} {p[i,0]:5.2f} {p[i,1]:5.2f} {p[i,2]:5.2f} {yaw[i]:6.0f} {pit[i]:5.0f} {R[i,5]:4.0f} {v[s].max():5.2f} {w[s].max():5.0f}  {n} {D[n][i]:.2f}")
