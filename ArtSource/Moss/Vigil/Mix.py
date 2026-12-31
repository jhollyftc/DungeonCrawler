"""Rebuild the 19-second offline stereo mix using the project's recordings."""
import math
import sys
from pathlib import Path
import numpy as np
from scipy import signal
from scipy.io import wavfile

base=Path(__file__).resolve().parent
whisper='--whisper' in sys.argv
recast=whisper or '--recast' in sys.argv
root=base.parents[2]
res=root/'Assets/Resources'
air=res/'DungeonAtmosphere'
src=root/'Assets/Audio/SoundFiles'
work=root/'Logs/KingsGrief'
work.mkdir(exist_ok=True,parents=True)
r=48000
rng=np.random.default_rng(711)
def db(n):return 10**(n/20)
def band(y,low,high):
    sos=signal.butter(2,[low,high],fs=r,btype='bandpass',output='sos')
    return signal.sosfilt(sos,y,axis=0)
def fade(y,attack=.009,release=.026):
    for data,time in [(y,attack),(y[::-1],release)]:
        n=min(len(data),round(time*r))
        shape=(-1,)+(1,)*(y.ndim-1)
        if n:data[:n]*=np.sin(np.linspace(0,np.pi/2,n)).reshape(shape)**2
    return y
def sample(name,speed=1,start=0,end=None,lo=65,hi=13500):
    sr,a=wavfile.read(name)
    a=a.astype(float)
    if a.ndim==2:a=a.mean(axis=1)
    a=a[round(sr*start):round(sr*end) if end else None]
    m=round(sr*speed)
    g=math.gcd(r,m)
    return fade(band(signal.resample_poly(a,r//g,m//g),lo,hi))
def level(y,d):
    return y*(db(d)/max(np.max(np.abs(y)),1e-8))
def stereo(y,pan=0):
    return y[:,None]*np.sqrt([1-pan,1+pan])[None,:]
def space(y,secs=2.92):
    # Shared stone vault, decorrelated late decay. A 40ms gap keeps consonants clear.
    t=np.arange(round(r*secs))/r
    wet=[]
    for ch in [0,1]:
        ir=band(rng.normal(size=len(t)),160,5270)
        ir*=np.exp(-t*6.9/secs)*np.clip((t-.047)/.08,0,1)
        ir*=.72/np.linalg.norm(ir)
        for delay,strength in [(.039,.34),(.074,.27),(.113,.23),(.155,.19),(.182,.22)]:
            ir[round((delay+.003*ch)*r)]+=strength
        wet.append(signal.fftconvolve(y,ir))
    return np.stack(wet,axis=1)
def lay(bus,t,y):
    i=round(r*t)
    size=min(len(bus)-i,len(y))
    if size>0:bus[i:i+size]+=y[:size]
def place(bus,t,y,d,pan=0,room=.23):
    v=level(y,d)
    lay(bus,t,stereo(v,pan))
    if room:lay(bus,t,space(v)*room)

mix=np.zeros((19*r,2))
# The chapel film can use a subjective second call. The cup always repeats exactly.
echo=np.zeros((6*r,2))
if recast:
    daughter=sample(base/'Painted/DaughterVoice.wav',speed=1.12,lo=108,hi=11900)
else:
    daughter=sample(base/'Daughter.wav',lo=112,hi=10200)
# Keep the new performance close. Put the brass mostly in the reflections.
bore=band(daughter,470,3000)
voice=daughter+(.11 if recast else .39)*bore
for delay,gain in [(.0065,.124),(.014,.093),(.027,.086)]:
    off=round(r*delay)
    voice[off:]+=gain*(.51 if recast else 1.)*bore[:-off]
if recast:
    # The shorter line starts later so "Father?" falls on the same cut.
    place(echo,.39,voice,-6.6,.14,.165)
else:
    voice=.74*np.tanh(1.47*level(voice,-2))
    place(echo,0,voice,-7.1,.14,.29)
if whisper:
    first_voice=echo.copy()
cup=sample(res/'WorldFoley/Cup1.wav',.87,lo=127,hi=7740)
place(echo,3.63,cup,-12.9,-.34,.39)
place(echo,3.674,sample(air/'Roll.wav',.58,lo=60,hi=1200),-19.8,-.27,.33)
lay(mix,2.02,echo)
lay(mix,14.16,echo-first_voice if whisper else echo)
# The king is alive. He stirs in his seat and draws breath only the first time.
cloak=sample(src/'CreatureLibrary/Cloth_Rustle_2.wav',.68,lo=138,hi=2900)
place(mix,4.61,cloak,-31,-.19,.12)
inhale=sample(res/'Memories/Inhale.wav',.76,0,.857,98,6450)
place(mix,4.706,inhale,-18.9,-.16,.12)
# Low room tone swells when the years begin to pass, then draws away.
t=np.arange(len(mix))/r
room=sample(air/'Throne.wav',.87,lo=42,hi=730)
env=np.interp(t,[0,.6,1.78,2.3,4.45,5.86,7.45,10.84,12.8,13.45,14.2,16.7,17.68,18.05,19],
              [0,.71,.58,.22,.15,.49,.69,1,.91,.48,.1,.045,.01,0,0])
if whisper:
    env*=np.interp(t,[14.25,15.85,17.12],[1,.52,0])
mix+=stereo(level(room[:len(t)],-16.3)*env,-.04)
place(mix,0,fade(sample(air/'Draft1.wav',.77,0,2.4,185,3350),.62,1.36),-28,.23,.33)
place(mix,.69,fade(sample(air/'Flare.wav',.889,lo=190,hi=5400),.021,.47),-29,-.26,.16)
place(mix,1.23,fade(sample(res/'WorldFoley/Chalice1.wav',.49,.06,.9,530,3100)[::-1],.72,.18),-34,.26,.54)
gust=sample(air/'Chimney.wav',.78,lo=170,hi=4810)
place(mix,5.98,fade(gust,.78,1.72),-25.7,.26,.33)
place(mix,6.18,fade(sample(air/'Bedrock2.wav',.802,lo=31,hi=440),.78,.94),-17.8,-.09,.15)
# Acceleration is marked by the wick and the draft each time the taper is changed.
for i,f in enumerate([183,227,258,281,297,308,317]):
    when=(f-1)/24
    fresh=sample(air/'Flare.wav',.73+.079*i,0,.74,123,6250)
    place(mix,when-.017,fade(fresh,.008,.31),-26.1+i*.54,-.235,.22)
    swell=sample(air/'Draft2.wav',.645+.051*i,1.13,2.65,102,1730)
    place(mix,when-.79,fade(swell,.72,.9),-34.4+i*.81,.38*(-1)**i,.2)
place(mix,12.8,fade(sample(air/'Draft2.wav',.92,0,2.43,106,3280),.14,1.49),-32.5,-.14,.23)
if whisper:
    # Keep this after the shared effects to preserve their seeded room reflections.
    # The last word is close and unvoiced, with just a little air left in the chapel.
    speed=1.09
    last=sample(base/'Painted/DaughterWhisper.wav',speed=speed,lo=150,hi=11700)
    u=np.arange(len(last))*speed/r
    last*=np.interp(u,[0,.06,.38,1.46,1.55,1.82,1.9,2.46,2.80,2.91],
                      [0,.82,1,1,0,0,.98,.94,.54,0])
    soft=signal.sosfilt(signal.butter(2,3600,fs=r,output='sos'),last)
    place(mix,14.62,.71*last+.29*soft,-13.1,.03,.12)
mix=fade(band(mix,28,17100),.37,.57)
mix=.94*np.tanh(mix/.94)
mix=level(mix,-2.35)
name='VigilWhisper.wav' if whisper else 'VigilRecast.wav' if recast else 'Vigil.wav'
wavfile.write(work/name,r,(mix*32767).round().astype('<i2'))

