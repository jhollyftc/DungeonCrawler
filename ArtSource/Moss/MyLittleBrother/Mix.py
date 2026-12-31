"""Assemble the office mix at 48 kHz. My Little Brother, 24 fps. --elias selects the revised 86-second cut."""
from pathlib import Path
import math, sys
import numpy as np
from scipy.io import wavfile
from scipy import signal

base=Path(__file__).resolve().parent
root=base.parents[2]
out=root/'Logs/MyLittleBrother'
out.mkdir(parents=True,exist_ok=True)
res=root/'Assets/Resources'
air=res/'DungeonAtmosphere'
game=root/'Assets/Audio/SoundFiles'
sr=48000
rng=np.random.default_rng(5321)
def gain(db):
    return 10.**(db/20.)
def trim(path,s=0,e=None):
    hz,a=wavfile.read(path)
    y=a[round(s*hz):None if e is None else round(e*hz)]
    if a.dtype.kind=='i':
        y=y.astype(float)/2**(8*y.dtype.itemsize-1)
    if y.ndim==2:
        y=y.mean(axis=1)
    return hz,y.astype(float)
def write(path,a):
    assert np.max(np.abs(a))<.999
    wavfile.write(path,sr,np.round(a*32768.).astype('<i2'))
def edges(x,a=.01,b=.032):
    for v,d in ((x,a),(x[::-1],b)):
        n=min(len(v),round(sr*d))
        if n:v[:n]*=np.sin(np.linspace(0,np.pi/2,n))**2
    return x
def band(y,lo,hi):
    return signal.sosfilt(signal.butter(2,[lo,hi],fs=sr,btype='bandpass',output='sos'),y)
def sample(src,v=1,s=0,e=None,lo=65,hi=14500):
    hz,y=trim(src,s,e)
    hz=round(hz*v)
    g=math.gcd(sr,hz)
    return edges(band(signal.resample_poly(y,sr//g,hz//g),lo,hi))
def norm(y,db):
    return y*(gain(db)/max(1e-8,np.max(np.abs(y))))
def space(length):
    # Stone apse, later reflections decorrelated left to right.
    t=np.arange(round(length*sr))/sr
    ir=[]
    for ch in range(2):
        a=band(rng.normal(size=len(t)),154,4930)
        a*=np.exp(-6.9*t/length)*np.clip((t-.049)/.085,0.,1.)
        a*=.81/np.linalg.norm(a)
        for d,k in [(.038,.38),(.067,.29),(.113,.21),(.172,.21),(.209,.17)]:
            a[round(sr*(d+.004*ch))]+=k
        ir.append(a)
    return ir
vault=space(3.35)
deep=space(5.3)
review='--elias' in sys.argv
# The insert on Thomas and Ada adds 36 frames before the childhood memory.
extra=1.5 if review else 0.
bus=np.zeros((round(sr*(84.5+extra)),2))
def lay(t,y):
    j=round(t*sr)
    n=min(len(y),len(bus)-j)
    if n>0:bus[j:j+n]+=y[:n]
def place(t,y,db,pan=0,wet=.2,ir=vault):
    a=norm(y,db)
    lay(t,a[:,None]*np.sqrt([1-pan,1+pan]))
    if wet:lay(t,wet*np.stack([signal.fftconvolve(a,h) for h in ir],axis=1))
def cue(t,name,db,pan=0,wet=.2,**kwargs):
    place(t,sample(name,**kwargs),db,pan,wet)

# The narrator retains the close early reflections from The King's Grief.
def narrator(t,s,e,db,clip='Narrator.wav'):
    a=sample(base/clip,1,s,e,79,17500)
    a=norm(a,db)
    lay(t,a[:,None])
    b=band(a,240,4600)
    for d,l,r in [(.059,.043,.027),(.107,.024,.037),(.194,.014,.013),(.33,.009,.011)]:
        lay(t+d,b[:,None]*[l,r])

# Hold on the signature before we see the two of them together.
narrator(.62,.22,8.67,-5.7)
narrator(9.25,8.76,10.985,-6.0)
narrator(11.82,11.01,13.77,-6.0)
narrator(14.78,13.81,15.89,-7.15)
office=space(1.71)
def actor(start,role,s,e,p,db,wet=.15,room=office):
    a=sample(base/(role+'.wav'),1,s,e,81,15800)
    place(start,a,db,p,.46*wet,room)
actor(17.72,'Eleanor',.18,4.04,-.083,-6.2)
if review:
    # Keep his breath with “Please” across the cut to the coins.
    actor(21.655,'EliasVenn/Warning2',0,None,.092,-8.94)
    actor(25.228,'EliasVenn/Defence1',0,1.776,.092,-7.45)
    actor(30.205,'EliasVenn/Defence2',1.895,4.025,.092,-7.18)
    actor(43.765+extra,'EliasVenn/Name',0,1.40,.061,-10.8,.19)
    actor(71.569+extra,'EliasVenn/Rusk',.04,1.094,-.099,-6.96,.243,vault)
    actor(75.039+extra,'EliasVenn/Rusk',1.097,3.784,-.099,-6.22,.27,vault)
else:
    actor(21.53,'Elias',.37,2.68,.092,-7.05)
    actor(25.045,'Elias',2.84,5.37,.092,-6.55)
    actor(30.09,'Elias',5.60,8.46,.092,-5.73)
    actor(43.9+extra,'Plea',9.35,10.97,.061,-10.3,.19)
    actor(71.26+extra,'Plea',11.35,13.19,-.099,-7.35,.243,vault)
    actor(75.43+extra,'Plea',13.20,16.8,-.099,-7.33,.27,vault)
actor(23.50,'Eleanor',4.13,6.02,-.083,-6.0)
actor(27.27,'Eleanor',6.29,9.51,-.083,-6.05)
if review:
    actor(32.766,'Eleanor',9.96,10.912,-.083,-8.23)
    actor(34.74,'Children',0,None,-.083,-8.21)
else:
    actor(32.36,'Eleanor',9.79,12.85,-.083,-5.45)
# Let the office fall quiet before her voice changes.
actor(38.3+extra,'Eleanor',13.18,18.97,-.07,-7.65)
actor(45.84+extra,'Eleanor',19.25,22.38,-.053,-9.1,.18)
narrator(54.61+extra,.25,8.94,-5.6,'Coda.wav')
narrator(63.44+extra,9.08,11.34,-6.03,'Coda.wav')
narrator(66.46+extra,11.51,16.35,-6.18,'Coda.wav')
if '--dry' in sys.argv:
    write(out/('Voices-Elias.wav' if review else 'Voices.wav'),bus)
    raise SystemExit
mem=res/'Memories'
iron=res/'WorldFoley'
def bed(sound,rate,db,knots,levels,lo=43,hi=2400):
    knots=[t+extra if t>=38 else t for t in knots]
    x=sample(air/(sound+'.wav'),rate,lo=lo,hi=hi)
    n=round((knots[-1]-knots[0])*sr)
    y=np.zeros(n)
    hop=len(x)-round(sr*.94)
    for i in range(0,n,hop):
        count=min(n-i,len(x))
        y[i:i+count]+=edges(x.copy(),.94,.94)[:count]
    y*=np.interp(np.arange(n)/sr+knots[0],knots,levels)
    place(knots[0],y,db,-.06,.045)

cloth=game/'CreatureLibrary'
foot=game/'footsteps'
def step(t,idx,db,pan,speed):
    cue(t,mem/('Boot%d.wav'%idx),db,pan,.36,v=speed,hi=7300)
bed('Throne',.87,-22.4,[0,1,6,10,15,19,23,30,35,36.4,38.3,44,49,51.5,53.5,58,61,63,64,66,67,71,74,78,80,84.46],
    [0,.37,.61,.3,.37,.5,.24,.41,.27,.67,.25,.19,.12,.69,.62,.66,.23,.26,.93,.37,.54,.29,.22,.26,.62,0],37,1470)
cue(.0,mem/'Paper.wav',-16,-.06,.12,v=.87)
cue(.1,air/'Draft1.wav',-27.2,.23,.19,v=.77,hi=3070)
cue(5.07,base.parent/'Brothers/Bell.wav',-29,-.32,.32,v=.81,e=7.2,hi=2800)
cue(9.08,air/'Chimney.wav',-29,-.17,.18,v=.95,e=6.,hi=2100)
cue(15.95,cloth/'Cloth_Rustle_3.wav',-27.5,-.19,.14,v=.79)
cue(16.22,mem/'Paper.wav',-24.4,-.23,.14,v=1.16)
cue(21.16,foot/'ShiftLeather2.wav',-29,.17,.12,v=.97)
cue(24.12,air/'Draft1.wav',-30.1,.28,.13,v=.92,e=6.,hi=1740)
cue(27.05,cloth/'Cloth_Rustle_1.wav',-28,-.17,.14,v=1.05)
cue(30.72,air/'Chimney.wav',-32,.19,.17,v=.84,e=6.,hi=1490)
cue(38.05 if review else 35.45,cloth/'Cloth_Rustle_3.wav',-26,-.14,.15,v=.97)
cue(38.29 if review else 35.65,mem/'Paper.wav',-16.45,-.205,.12,v=.84)
cue(36.88 if review else 35.96,air/'Bedrock2.wav',-28.,.041,.14,v=.88,e=5.,hi=570)
cue(42.9+extra,air/'Draft2.wav',-34.,.17,.1,v=.74,e=6.,hi=1400)
cue(49.59+extra,cloth/'Cloth_Rustle_1.wav',-20.2,-.29,.17,v=.77)
for i,t in enumerate([50.22,50.84,51.48,52.08,52.72,53.39]):
    step(t+extra,[2,1,3][i%3],-19.2-1.78*i,-.19-.056*i,1.075+.062*(i%2))
cue(50.98+extra,air/'Draft1.wav',-23.6,-.29,.22,v=.96,e=5.,hi=4000)
cue(53.18+extra,air/'Undercurrent.wav',-25.2,.1,.26,v=1.02,e=8.,hi=1840)
for i,t in enumerate([54.36,54.81,55.34,55.85,56.35,56.83,57.31,57.85,58.27,58.76,59.22,59.71,60.2]):
    step(t+extra,[1,3,2][i%3],-23.-1.2*(i%3),.235,1.12-.14*(i%3))
    cue(t+extra+.175,foot/('soft_footstep_cobblestone_0%d.wav'%(i%4+1)),-26.,-.245,.39,v=.87+.05*(i%2))
cue(56.64+extra,cloth/'Cloth_Rustle_3.wav',-25,.21,.22,v=.88)
cue(59.88+extra,air/'Draft2.wav',-25.45,.26,.24,v=1.36,e=5.2,hi=5100)
cue(60.2+extra,cloth/'Cloth_Rustle_1.wav',-19.9,-.311,.09,v=.68)
cue(62.98+extra,air/'Irons2.wav',-19.35,-.25,.24,v=.92,e=2.72,hi=8100)
cue(63.03+extra,foot/'Harness3.wav',-20,.27,.22,v=.78)
cue(63.09+extra,cloth/'Cloth_Rustle_3.wav',-21,.09,.22,v=.93)
cue(65.59+extra,iron/'GateDrop1.wav',-17.7,-.06,.31,v=.75,hi=6700)
cue(66.6+extra,air/'Bedrock2.wav',-24,-.16,.31,v=.95,e=6.,hi=680)
cue(70.33+extra,foot/'ShiftLeather1.wav',-26,.31,.21,v=.88)
cue(73.15+extra,air/'Chimney.wav',-29.7,.2,.11,v=.85,e=7.,hi=2100)
cue(72.78+extra,cloth/'Cloth_Rustle_1.wav',-25.3,-.37,.15,v=.84)
cue(73.08+extra,base/'Silver.wav',-10.6,.012,.25,v=.95,e=.933)
# Follow the weight of the bag with the much lighter sounds of silver.
cue(73.60+extra,cloth/'Key_Pickup_1.wav',-16.8,.065,.19,v=1.22,lo=520,hi=15200)
for t,p,g,v in [(73.739,-.059,-19.,2.08),(73.89,.041,-16.5,1.73),(74.23,.19,-18.,2.29),(74.31,.20,-24.,2.26)]:
    cue(t+extra,cloth/'Metal_Hit_3.wav',g,p,.21,v=v,lo=1270,hi=14700)
cue(80.15+extra,base.parent/'Brothers/Bell.wav',-22.2,-.17,.33,v=.59,hi=2440)
bus*=np.interp(np.arange(len(bus))/sr,[0,.1,82.1+extra,84.4+extra],[0,1,1,0])[:,None]
bus*=gain(.55)
print('Peak dB',20*np.log10(np.max(abs(bus))))
write(out/('MyLittleBrother-Elias.wav' if review else 'MyLittleBrother.wav'),bus)
