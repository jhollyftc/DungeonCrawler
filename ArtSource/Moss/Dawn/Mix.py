"""Beyond the Gate of Dawn. Stereo effects, 48 kHz, 720 frames at 24 fps."""
from pathlib import Path
from math import gcd
import sys
import numpy as np
from scipy import signal
from scipy.io import wavfile

base=Path(__file__).resolve().parent
root=base.parents[2]
out=root/'Logs/Dawn'
out.mkdir(parents=True,exist_ok=True)
air=root/'Assets/Resources/DungeonAtmosphere'
cloth=root/'Assets/Audio/SoundFiles/CreatureLibrary'
meadow='--meadow' in sys.argv
sr=48000
bus=np.zeros((sr*30,2))
def band(x,lo,hi):
    filt=signal.butter(2,[lo,hi],fs=sr,btype='bandpass',output='sos')
    return signal.sosfilt(filt,x,axis=0)

def clip(path,start=0,stop=None,speed=1,lo=60,hi=15600):
    hz,a=wavfile.read(path)
    a=a[round(start*hz):None if stop is None else round(stop*hz)].astype(float)
    if a.ndim==1:a=np.column_stack([a,a])
    hz=round(hz*speed)
    k=gcd(sr,hz)
    return band(signal.resample_poly(a,sr//k,hz//k,axis=0),lo,hi)

def add(a,t,level,pan=0,rise=.03,fall=.2,envelope=None):
    i=round(t*sr)
    b=a[:len(bus)-i].copy()
    n=len(b)
    b*=10**(level/20)/np.max(abs(b))
    b*=np.sqrt([1.-pan,1.+pan])
    if envelope:
        u,v=zip(*envelope)
        b*=np.interp(t+np.arange(n)/sr,u,v)[:,None]
    for x,d in [(b,rise),(b[::-1],fall)]:
        m=min(round(sr*d),n)
        if m:x[:m]*=np.sin(np.linspace(0,np.pi/2,m))[:,None]**2
    bus[i:i+n]+=b

# The tube is empty. Only the long room tone and a brief breath of air.
add(clip(air/'Throne.wav',1,10,.93,44,1650),0,-17.5,.02,.58,3.6,
    [(0,.73),(2.38,.88),(3.62,.41),(5,.17),(9,0)])
add(clip(air/'Chimney.wav',.21,4.65,.84,114,3900),.42,-22.8,.34,1.11,2.24)
add(clip(air/'Crypt.wav',0,13,.81,52,3400),1.68,-22.4,-.08,2.3,5.,
    [(1.68,.4),(4.2,.65),(7.4,.94),(9.4,.85),(13,.24),(17,0)])
# Ring the same bell heard at the funeral, now up in the open belfry.
bell=clip(base.parent/'Brothers/Bell.wav',0,None,.86,47,8300)
add(bell,4.417,-11.68,-.12,.052,1.6)
for d,g,pan in [(.126,-21,.34),(.283,-24,-.4),(.439,-28,.2)]:
    add(band(bell,104,3100),4.417+d,g,pan,.125,1.88)
add(clip(air/'Draft1.wav',.3,6.5,1.05,87,3300),6.79,-31.5,-.24,1.64,1.88)
# Begin the valley well before cutting away from the register. Keep the score silent.
outside=base/'Daybreak.wav'
# One distinct call at the cut. Leave the King's repetitions behind.
add(clip(outside,0,6.85,.969,97,13500),11.20,-17.1,.086,.93,1.4)
add(clip(outside,3.78,7.12,.89,474,8200)[:,::-1],16.11,-22.2,-.32,.91,1.24)
add(clip(outside,9.46,11.99,.919,175,14800),18.86,-20.7,-.09,.78,.98)
add(clip(outside,2.54,6.86,1.19,142,5550)[:,::-1],21.05,-25.3,.28,1.21,1.07)
add(clip(outside,4.37,7.1,.766,78,15600),23.54,-22.9,-.27,.8,.76)
add(clip(outside,10.53,12,.734,215,8700)[:,::-1],26.64,-23.5,-.25,.66,1.13)
# Long intervals of open air around the closer details.
for j,(at,rate) in enumerate([(9.53,.9),(12.81,.86),(15.81,.966),(18.99,.88),(21.99,.897),(24.82,.808)]):
    a=clip(outside,1.13,6.62,rate,113,823)
    a=band(a,81,601)
    add(a,at,-28.2,-.14 if j%2==0 else .14,2.26,2.29)
if meadow:
    from Meadow import reunion
    reunion(base,sr,bus,add,clip,band)
else:
    # Light cloth and paired receding footfalls, already beyond the masonry.
    for j,(t,level,pan) in enumerate([(11.47,-45.,-.24),(13.21,-37.2,.34),(15.08,-34.,.24),(16.5,-36.,-.27),(18.82,-42.,.14),(23.88,-39.,-.21)]):
        a=clip(cloth/('Cloth_Rustle_%d.wav'%(1+j%3)),0,.89,.71+.026*j,430,4300)
        add(a,t,level,pan,.17,.41)
    def steps(at,times,marks,speed,pan):
        for j,(d,m) in enumerate(zip(times,marks)):
            a=clip(base/'SoftSteps.wav',m-.042,m+.3,speed,146,3350)
            add(a,at+d,-23.9-1.29*j,pan,.014,.118)
    steps(15.43,[0,.56,1.1,1.66,2.18,2.68,3.19,3.66],[2.79,4.52,3.93,5.1,6.24,6.86,5.68,8.66],.95,-.28)
    steps(15.68,[0,.52,1.02,1.51,2.08,2.55,3.04,3.61],[6.86,7.51,8.08,8.66,9.26,9.9,10.48,11.08],1.14,.32)
# From outside, a little of the building's resonance reaches us once more.
add(clip(air/'Exit.wav',1.16,9.,1.17,97,1350),22.64,-32.5,.02,1.01,2.16)
bus*=np.interp(np.arange(len(bus))/sr,[0,28.94,29.65,30.],[1.,1.,.38,0.])[:,None]
bus*=10**(5.75/20)
peak=np.max(np.abs(bus))
print('Peak',20*np.log10(peak))
assert peak<.985
stem='BeyondTheGateOfDawn-Meadow' if meadow else 'BeyondTheGateOfDawn'
wavfile.write(out/(stem+'.wav'),sr,np.round(bus*32767).astype('<i2'))
