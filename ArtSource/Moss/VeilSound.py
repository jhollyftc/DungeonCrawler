"""Master Tom's apparition from the 12-second breath and 13-second glass WAVs.
Run from project root with Python, NumPy and SciPy. Pass both WAVs in that order.
"""
import sys
from pathlib import Path
import numpy as np
from scipy import signal as sig
from scipy.io import wavfile

out=Path("Assets/Resources/Moss")
review=Path("AssetReview/Moss")
rate=48000
def read(path,seconds):
    hz,raw=wavfile.read(path)
    assert hz==rate and raw.shape==(seconds*rate,2) and raw.dtype==np.int16
    return raw.astype('float64')/32768
breath=read(sys.argv[1],12)
glass=read(sys.argv[2],13)
def filt(y,lo,hi):
    return sig.sosfilt(sig.butter(3,[lo,hi],btype='band',fs=rate,output='sos'),y)
def rms(y): return np.sqrt(np.mean(y*y))
def db(d): return 10**(d/20)
def gain(a,d): return a*(db(d)/max(1e-9,rms(a)))
def time(seconds): return np.arange(round(rate*seconds))/rate
def ease(t,a,b):
    p=np.clip((t-a)/(b-a),0,1)
    return p*p*(3-2*p)
def wav(path,x):
    print(path.stem,len(x)/rate,'peak / RMS dB',np.round(20*np.log10([abs(x).max(),rms(x)]),1))
    assert np.max(np.abs(x))<.985
    wavfile.write(path,rate,np.round(x*32767).astype('<i2'))

def layer(t,source,start,speed,ch=0,lo=145,hi=5200):
    pos=(start+speed*t)*rate
    return gain(filt(np.interp(pos,np.arange(len(source)),source[:,ch],left=0,right=0),lo,hi),0)

def diffuse(x,seconds,wet,wrap=False):
    # A dark, dense tail softens the stops between breaths. Wrap the tail of
    # the waiting sound into its start so the room does not reset at the seam.
    t=time(seconds)
    ir=filt(np.random.default_rng(17).normal(size=len(t)),125,2300)
    ir*=ease(t,0,.045)*np.exp(-5*t/seconds)*ease(t,seconds,.85*seconds)
    tail=sig.fftconvolve(x,ir)
    if wrap:
        tail[:len(ir)-1]+=tail[len(x):]
    tail=tail[:len(x)]
    return x*(1-wet)+tail*(wet*rms(x)/rms(tail))

# Pull a breath in as he gathers. The upper shimmer crests once, then recedes
# in time for the knocks. Keep the little chirps after the breath out of it.
t=time(2.24)
draw=layer(t,breath,1.17,-.91)*ease(t,1.27,.96)
lift=layer(t,breath,8.01,-.56,1,105,2400)*ease(t,1.52,1.02)
tail=layer(t,breath,.042,.72,1)*ease(t,1.99,1.41)
glint=layer(t,glass,5.15,.77,0,480,6800)*ease(t,.31,.85)
arrive=(.77*draw+.44*lift+.51*tail+.19*glint)*ease(t,0,.55)*ease(t,2.2,1.04)
arrive=gain(diffuse(arrive,.94,.46)*ease(t,2.24,1.78),-28)

# Cross overlapping swells of the soft middle air with the unpitched tail
# of the older recording. Vary the gaps, register and direction. The last
# two swells continue through the seam at consecutive sample positions.
loop=np.zeros_like(time(18))
for offset,duration,source,start,speed,level,ch in [
    (0,6.8,breath,4.18,.43,.73,0),
    (2.1,8.4,glass,10.8,-.46,.40,0),
    (6.8,4.7,breath,7.17,-.62,.92,1),
    (9.4,6.2,glass,6.94,.65,.38,1),
    (11.6,8.8,breath,4.15,.34,.65,1),
    (15.3,6.3,glass,10.37,-.51,.44,0)]:
    t=time(duration)
    x=layer(t,source,start,speed,ch,160,3100)*level*np.sin(np.pi*t/duration)**2
    idx=(np.arange(len(x))+round(offset*rate))%len(loop)
    loop[idx]+=x
loop=gain(diffuse(loop,2.42,.8,wrap=True),-39)
# Start the first playback at a quiet crossing within the first 20 ms.
cost=abs(loop[:960])+abs(np.roll(loop,1)[:960])
loop=np.roll(loop,-np.argmin(cost))
assert abs(loop[0]-loop[-1])<.0005

# The release moves outwards. Keep the body of the sigh in the first second
# while the silhouette is visible and leave just air after it vanishes.
t=time(2.35)
sigh=layer(t,breath,7.25,.94,1,140,4200)
haze=layer(t,breath,7.36,.63,0,110,2800)
air=layer(t,glass,7.1,1.06,1,650,7600)
release=diffuse((.84*sigh+.39*haze+.18*air)*ease(t,0,.32),1.41,.43)
release=gain(release*ease(t,2.32,.81),-31)
for name,clip in [('Gather',arrive),('Drift',loop),('Depart',release)]:
    wav(out/('Veil'+name+'.wav'),clip)

# A short isolated listening copy. The review film records the actual game.
t=time(11)
preview=loop[:len(t)]*ease(t,0,1.1)*ease(t,9.45,8.5)
preview[:len(arrive)]+=.87*arrive
i=round(8.5*rate)
preview[i:i+len(release)]+=.83*release
wav(review/'TomSpirit.wav',gain(preview,-25))
