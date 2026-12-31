"""Wet Ink. Two reels at 48 kHz, either side of an untimed player action."""
from pathlib import Path
import math
import numpy as np
from scipy.io import wavfile
from scipy import signal

here = Path(__file__).resolve().parent
assets = here.parents[2] / "Assets"
mem = assets / 'Resources/Memories'
air = mem.parent / 'DungeonAtmosphere'
iron = mem.parent / 'WorldFoley'
sound = assets / 'Audio/SoundFiles'
cloth = sound / 'CreatureLibrary'
out = mem / 'Ink'
sr = 48000
rng = np.random.default_rng(1746)

def band(y, lo, hi):
    return signal.sosfilt(signal.butter(2, [lo, hi], fs=sr, btype='bandpass', output='sos'), y)

def room(seconds):
    t = np.arange(round(sr*seconds)) / sr
    pair = []
    for side in [-1,1]:
        ir = band(rng.normal(size=len(t)), 186, 4900)
        ir *= np.minimum(1,t/.096)*np.exp(-6.9*t/seconds)
        ir *= .81/np.linalg.norm(ir)
        for delay, weight in [(.034,.38),(.058,.27),(.098,.25),(.162,.16)]:
            ir[round(sr*(delay+.0031*side))] += weight
        pair.append(ir)
    return pair

stone = room(2.98)
office = room(1.55)
def add(t, path, db, pan=0., wet=.17, speed=1., start=0, stop=None,
        lo=79, hi=14500, space=stone, rise=.012, fall=.04):
    hz, y = wavfile.read(path)
    y = y[round(start*hz):None if stop is None else round(stop*hz)].astype(float)
    if y.ndim == 2:
        y = y.mean(axis=1)
    rate = round(hz*speed)
    div = math.gcd(sr,rate)
    y = band(signal.resample_poly(y, sr//div, rate//div),lo,hi)
    for v,d in [(y,rise),(y[::-1],fall)]:
        n = min(len(v), round(sr*d))
        v[:n] *= np.sin(np.linspace(0,np.pi/2,n))**2
    y *= 10**(db/20.) / np.max(abs(y))
    offset = round(sr*t)
    for side in range(2):
        dest = bus[offset:,side]
        n = min(len(y),len(dest))
        dest[:n] += y[:n]*math.sqrt(1+(2*side-1)*pan)
        tail = signal.fftconvolve(y,space[side])
        n = min(len(tail),len(dest))
        dest[:n] += wet*tail[:n]

def finish(name):
    bus[:2400] *= np.linspace(0,1,2400)[:,None]
    bus[-16000:] *= np.linspace(1,0,16000)[:,None]
    peak = np.max(abs(bus))
    print(name, "peak dB",20*np.log10(peak))
    assert peak < .96
    wavfile.write(out/(name+'.wav'),sr,np.round(bus*32767).astype('<i2'))

def ambience(duration):
    for i,t in enumerate(np.arange(0,duration,6.4)):
        add(t,air/'Crypt.wav',-31.5,(-1)**i*.12,.08,.86+i%3*.05,0,8,43,1600,rise=1.2,fall=2.7)
    add(0,air/'Draft1.wav',-29,.18,.12,.81,hi=2670,rise=.36,fall=1.8)

# Inquiry. The first narration and the key ring reach us from different distances.
bus = np.zeros((sr*40,2))
ambience(40)
add(.47,here/'Narrator.wav',-5.9,0,.055,space=office)
add(4.76,iron/'OakHinge1.wav',-29,.34,.24,.8,stop=2,hi=4500)
for i,t in enumerate([5.47,6.21,6.95,7.73,8.4]):
    add(t,mem/f'Boot{1+i%4}.wav',-28+i*2.25,.4-i*.069,.36,.89+i%2*.06)
for t,vol,pan in [(6.30,-28,.31),(7.79,-24,.19),(8.51,-20,.15)]:
    add(t,cloth/'Key_Pickup_1.wav',vol,pan,.31,.78,stop=.78,hi=8400)
add(8.73,mem/'RuskSeventeen.wav',-6.6,.105,.16)
add(12.64,iron/'Unlock1.wav',-18,-.32,.31,.8)
add(13.47,iron/'IronStop1.wav',-22,-.31,.28,.85,stop=1.2)
add(14.12,mem/'RuskStrike.wav',-7.85,.13,.16,.976,hi=10600)
add(16.67,cloth/'Chain_Tug_2.wav',-24,-.32,.21,.81)
# Keep the exact intake of breath for the later water-wheel recognition.
add(17.85,mem/'Matthias.wav',-8.8,-.128,.246,start=.14)
add(22.65,sound/'ambient_oneshots/water_drip_04.wav',-24.5,-.43,.31,.94)
add(23.58,cloth/'Cloth_Rustle_3.wav',-27,-.13,.12,.87)
add(24.37,here/'Clerk.wav',-8.1,-.078,.113,space=office)
add(26.94,sound/'footsteps/ShiftLeather2.wav',-26,.19,.18,.91)
add(27.98,mem/'RuskAlive.wav',-6.46,.08,.135)
add(31.25,air/'Chimney.wav',-30,.24,.1,.82,stop=6,hi=1620,rise=1,fall=1.94)
add(32.33,cloth/'Cloth_Rustle_1.wav',-26,.24,.19,.75)
add(33.48,mem/'RuskWrite.wav',-6.38,.058,.105,space=office)
add(35.79,mem/'Paper.wav',-24,-.11,.13,.79)
add(37.38,cloth/'Chain_Tug_3.wav',-30,-.26,.27,.9)
finish('Inquiry')

# After the live quill. Let the same prisoner breathe behind his own death record.
bus = np.zeros((sr*9,2))
ambience(9)
add(.39,mem/'Cough.wav',-14,-.18,.285)
add(2.56,cloth/'Cloth_Rustle_2.wav',-21,.16,.21,.78)
add(2.94,mem/'Boot2.wav',-22,.28,.34,.86)
add(3.12,cloth/'Key_Pickup_2.wav',-24,.29,.27,.79)
add(3.75,mem/'RuskChildren.wav',-6.6,.173,.23)
add(6.57,air/'Draft2.wav',-21,-.22,.16,1.27,stop=2.75,hi=4200,rise=.41,fall=1.1)
add(6.94,cloth/'Cloth_Rustle_1.wav',-23.5,-.29,.12,1.32,stop=.33,hi=6000)
finish('Summons')

# This bed begins only when control returns. The quill stops it on the first stroke.
bus = np.zeros((sr*29,2))
ambience(29)
for t,rate in [(1.3,.94),(9.05,1.03),(16.6,.97),(25.34,.92)]:
    add(t,mem/'Matthias.wav',-26,-.22,.37,rate,1.74,2.91,hi=6800,rise=.14,fall=.18)
add(4.89,sound/'footsteps/ShiftLeather1.wav',-26,.24,.16,.94)
add(5.16,cloth/'Key_Pickup_3.wav',-32,.23,.21,.81,hi=6800)
add(11.77,mem/'Cough.wav',-23,-.23,.32,1,0,.68)
add(15.86,cloth/'Chain_Tug_3.wav',-33,-.27,.24,.85)
add(21.61,mem/'Boot3.wav',-26,.19,.31,.87)
add(21.88,cloth/'Cloth_Rustle_2.wav',-28,.24,.13,.92)
finish('Wait')
