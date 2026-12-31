"""Assemble the chapel mix at 48 kHz. The Reversed Rite, 24 fps, 996 frames."""
from pathlib import Path
import math, sys
import numpy as np
from scipy.io import wavfile
from scipy import signal

base=Path(__file__).resolve().parent
root=base.parents[2]
out=root/'Logs/ReversedRite'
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
bus=np.zeros((sr*83//2,2))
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

# With the edict still in frame, let the funeral return on the turn of the sentence.
narrator(.41,0,8.01,-5.55)
cue(8.12,base/'Decree.wav',-6.8,-.03,.172,lo=84,hi=15600)
cue(17.61,base/'Guard.wav',-7.9,-.15,.28,v=.969,lo=110,hi=12300)
prisoner=sample(base/'Martha.wav',1,.04,3.33,130,14900)
place(18.56,prisoner,-8.2,-.077,.19)
# The pipe repeats her actual in-breath and her answer, including the hesitation.
echo=band(prisoner[round(.96*sr):],270,4850)
pipe=echo.copy()
for delay,amount in [(.019,.56),(.037,.37),(.062,.2),(.097,.17)]:
    n=round(sr*delay)
    pipe[n:]+=amount*echo[:-n]
place(21.48,pipe,-15.35,.30,.39,deep)
place(21.76,band(pipe,195,1590),-26.7,-.42,.37)
narrator(23.41,8.34,16.07,-5.35)
# The exact whispered word the King heard in film two.
last=sample(base.parent/'Vigil/Painted/DaughterWhisper.wav',1.09,1.816,2.94,150,11700)
soft=signal.sosfilt(signal.butter(2,3600,fs=sr,output='sos'),last)
place(31.04,.71*last+.29*soft,-12.6,-.11,.2)
narrator(32.02,0,9.16,-6.48,'Return.wav')
if '--dry' in sys.argv:
    write(out/'Voices.wav',bus)
    raise SystemExit
mem=res/'Memories'
iron=res/'WorldFoley'
def bed(sound,rate,db,knots,levels,lo=43,hi=2400):
    x=sample(air/(sound+'.wav'),rate,lo=lo,hi=hi)
    n=round((knots[-1]-knots[0])*sr)
    y=np.zeros(n)
    hop=len(x)-round(sr*.94)
    for i in range(0,n,hop):
        count=min(n-i,len(x))
        y[i:i+count]+=edges(x.copy(),.94,.94)[:count]
    y*=np.interp(np.arange(n)/sr+knots[0],knots,levels)
    place(knots[0],y,db,-.06,.045)
# Maintain the same air as the Chapel. Withdraw it for each of the two answers.
bed('Throne',.83,-21.3,[0,3.8,5.4,7.8,10.,13.,15.4,18.2,19.84,21.4,22.25,24.7,28.,30.6,31.9,34.,36.8,38.,41.45],
    [0,.39,.25,.92,.47,.61,.48,.4,.07,.38,.24,.36,.47,.05,.2,.54,.17,.81,0],38,1400)
cue(0,air/'Draft1.wav',-27,-.26,.23,v=.68,lo=77,hi=2360)
cue(.01,mem/'Paper.wav',-23,.14,.10,v=.82)
cue(3.73,base.parent/'Brothers/Bell.wav',-26.4,-.14,.32,v=.76,e=6.1,hi=4500)
cue(5.36,air/'Bedrock2.wav',-21.5,.14,.25,v=.86,e=5.9,hi=530)
cue(6.51,game/'CreatureLibrary/Cloth_Rustle_1.wav',-29,-.16,.19,v=.65)
cue(6.76,air/'Irons2.wav',-24.1,.19,.29,v=.69,e=2.25,hi=7500)
# Unlock, slide the brass valve, let the stop ring briefly in the vault.
cue(9.48,iron/'Unlock1.wav',-17.2,-.2,.22,v=.83)
cue(9.69,air/'Draft2.wav',-25,.21,.29,v=1.31,e=2.58,hi=3160)
cue(10.61,iron/'IronStop1.wav',-14.8,.05,.29,v=.73,hi=9100)
cue(11.22,mem/'Paper.wav',-24,.1,.16,v=1.13)
cue(13.12,air/'Chimney.wav',-25.3,.1,.13,v=.92,e=6.3,lo=73,hi=1600)
cue(17.05,game/'CreatureLibrary/Cloth_Rustle_3.wav',-26,-.37,.21,v=.79)
# Sound travels from the prisoner into the trumpet.
cue(20.25,air/'Draft1.wav',-25.4,.26,.26,v=1.39,e=4.25,hi=4800)
cue(20.04,air/'Bedrock1.wav',-22.8,.11,.24,v=1.,e=5.2,hi=430)
cue(22.30,mem/'Paper.wav',-26.3,-.1,.08,v=.86)
pen=sample(mem/'Pen.wav',.78,.146,.957,540,14100)
sweep=np.linspace(-.44,.39,len(pen))
lay(23.116,norm(pen,-10.8)[:,None]*np.sqrt(np.stack([1-sweep,1+sweep],axis=1)))
cue(24.42,air/'Chimney.wav',-27.1,-.24,.22,v=1.09,hi=2800)
cue(26.43,air/'Bedrock2.wav',-26.8,-.04,.14,v=1.28,e=5.22,hi=820)
# Follow the draught from the trumpet on the right across the altar.
cue(31.58,air/'Undercurrent.wav',-24.4,.03,.22,v=1.08,hi=1680)
cue(31.79,air/'Draft2.wav',-26.8,-.23,.22,v=1.49,hi=3260)
cue(34.24,air/'Draft1.wav',-29.5,.23,.25,v=1.26,e=2.79,hi=2640)
for i,t in enumerate((34.85,35.26,35.65)):
    puff=edges(sample(air/'Passing.wav',1.33-i*.09,.052,.474,310,5200),.07,.186)
    place(t-.087,puff,-26.4+i,.37-.35*i,.26)
cue(35.86,air/'Bedrock2.wav',-21.8,.03,.18,v=1.09,e=6.02,hi=470)
cue(37.77,base.parent/'Brothers/Bell.wav',-18.9,-.09,.34,v=.604,e=5.83,hi=3000)
bus*=np.interp(np.arange(len(bus))/sr,[0,.18,40.68,41.47],[0,1,1,0])[:,None]
bus*=gain(.55)
print("Peak dB",20*np.log10(np.max(abs(bus))))
write(out/'ReversedRite.wav',bus)
