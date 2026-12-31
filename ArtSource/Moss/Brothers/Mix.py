"""Assemble the chapel mix at 48 kHz. The five trimmed performances live beside this file."""
from pathlib import Path
import math, sys
import numpy as np
from scipy.io import wavfile
from scipy import signal

base=Path(__file__).resolve().parent
root=base.parents[2]
out=root/'Logs/Brothers'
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
if '--select' in sys.argv:
    # Keep the new paragraph only. Discard the syllable preceding the first 'Before'.
    for role, suffix,s,e in [('Narrator','e2b83f34ed1c',.25,22.25),
                             ('Reader','1f8ea0e11dd6',.19,3.18),
                             ('Witness','552a1ca5dda7',.37,5.9),
                             ('Below','0bdba2952e9a',3.76,4.95),
                             ('Bell','9ebca224bc28',0,11.8)]:
        hz,y=trim(next(out.glob('*'+suffix+'.wav')),s,e)
        assert hz==sr
        write(base/(role+'.wav'),edges(y))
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
bus=np.zeros((sr*79//2,2))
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

# Events are timed from the bell, across 948 frames.
# The narrator retains the close early reflections from The King's Grief.
def narrator(t,s,e,db):
    a=sample(base/'Narrator.wav',1,s,e,79,17500)
    a=norm(a,db)
    lay(t,a[:,None])
    b=band(a,240,4600)
    for d,l,r in [(.059,.043,.027),(.107,.024,.037),(.194,.014,.013),(.33,.009,.011)]:
        lay(t+d,b[:,None]*[l,r])
narrator(.93,0,7.98,-5.2)
narrator(8.90,7.98,11.75,-6.8)
narrator(26.34,12.0,22,-5.35)
cue(12.64,base/'Reader.wav',-6.3,-.082,.34,v=.951,lo=80)
cue(16.38,base/'Witness.wav',-6.1,.115,.285,v=.972,lo=88)
# A breath pulled into the floor, a very human call, then a far reflection.
below=sample(base/'Below.wav',.885,lo=153,hi=10400)
place(24.58,below,-12.8,-.18,.41,deep)
place(24.82,band(below,170,2350),-24,.34,.48,deep)
place(23.8,edges(band(below[::-1].copy(),130,1570),.57,.36),-34,.16,.31)
if '--dry' in sys.argv:
    write(out/'Dialogue.wav',bus)
    sys.exit(0)

# Original game atmosphere, footsteps and cloth. One funeral bell.
t=np.arange(len(bus))/sr
def contour(x,y):
    return np.interp(t,x,y)
room=sample(air/'Throne.wav',.82,lo=44,hi=1150)
amb=np.zeros(len(bus))
for start in [0,round(17*sr),round(34*sr)]:
    n=min(len(room),len(bus)-start)
    amb[start:start+n]+=edges(room.copy(),2,3.3)[:n]
env=contour([0,3,8,11.5,13,15.7,19,21.6,23.4,24.7,25.65,28,30.8,33.7,36,38,39.45],
            [.25,.65,.73,1,.5,.39,.44,.69,.32,.03,.18,.58,.79,.18,.04,.54,0])
place(0,amb*env,-22,-.035,0)
cue(.105,base/'Bell.wav',-14.5,.075,.19,v=.86,lo=43,hi=11000)
place(0,edges(sample(air/'Draft1.wav',.72,lo=150,hi=2500),.45,1.32),-28.5,-.28,.19)
cloth=game/'CreatureLibrary'
cue(7.8,cloth/'Cloth_Rustle_1.wav',-33,.22,.22,v=.65,lo=121,hi=2980)
for i,when in enumerate((14.98,15.54,16.02)):
    cue(when,game/('footsteps/Flagstone%d.wav'%(i+1)),-28+i*.7,-.12+.135*i,.46,v=.815)
cue(15.97,cloth/'Cloth_Rustle_2.wav',-29,.21,.15,v=.82,lo=106,hi=4300)
cue(16.12,game/'ambient_oneshots/Wood_Creaking_02.wav',-27,.18,.24,s=.75,e=1.53,lo=119,hi=3300)
cue(20.53,cloth/'Cloth_Rustle_3.wav',-35,.135,.22,v=.76,lo=180,hi=5150)
place(21.24,edges(sample(air/'Bedrock2.wav',.748,lo=38,hi=525),1.86,1.6),-19,-.16,.12)
place(22.8,edges(sample(air/'Draft2.wav',.74,0,2.65,113,2650),.94,1.37),-27,.13,.31)
cue(24.18,air/'Flare.wav',-32,.28,.2,v=.91,hi=5200)
cue(26.05,res/'Memories/Inhale.wav',-25,-.09,.23,v=.84,e=.86,lo=115,hi=6180)
cue(30.36,cloth/'Cloth_Rustle_2.wav',-33,-.18,.19,v=.69,lo=120,hi=3160)
place(27.45,edges(sample(air/'Chimney.wav',.7,e=4.32,lo=133,hi=2840),2.45,2.17),-30,.14,.24)
place(35.84,edges(sample(air/'Draft1.wav',.85,e=2.95,lo=130,hi=2600),.76,1.14),-30,-.1,.14)
cue(36.54,air/'Flare.wav',-32,.205,.29,v=.79,hi=6100)
bus*=contour([0,.1,38.1,39.48],[0,1,1,0])[:,None]
bus*=gain(.9)
print('Peak dB',20*np.log10(np.max(np.abs(bus))))
write(out/'Brothers.wav',bus)
