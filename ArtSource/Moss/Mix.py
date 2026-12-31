"""Build the fifteen-second Wet Ink sound stem from project foley and the dry take."""
from pathlib import Path
import numpy as np, subprocess
from scipy.io import wavfile
from scipy.signal import butter,sosfilt
base=Path('Assets/Resources')
rate=48000
scene=np.zeros((rate*15,2))
def cue(file,time,peak,duration=15,speed=1,pan=0,hp=65,lp=9900,start=0,tail=0.1):
    buf=subprocess.check_output(['ffmpeg','-loglevel','error','-ss',str(start),'-i',str(base/(file+'.wav')),'-ac','1','-ar',str(round(rate/speed)),'-t',str(duration*speed),'-f','f32le','-'])
    x=np.frombuffer(buf,dtype=np.float32)
    n=int(time*rate);x=x[:len(scene)-n]
    x=sosfilt(butter(2,[hp,lp],btype='band',fs=rate,output='sos'),x)
    u=np.arange(len(x))/rate
    x*=np.minimum(1,u/.01)*np.minimum(1,(len(x)/rate-u)/tail)
    x=x*peak/max(.00001,np.max(abs(x)))
    scene[n:n+len(x)]+=np.stack([x*(1-pan),x*(1+pan)],axis=1)
    for secs,v in [(.049,.123),(.076,.081),(.117,.053),(.233,.026),(.315,.015)]:
        k=n+int(secs*rate)
        scene[k:k+len(x)]+=v*x[:len(scene)-k,None]
cue('../Audio/SoundFiles/ambient_beds/Dungeon_Ambient_Loop',0,.046,lp=880,start=3)
cue('../Audio/SoundFiles/proximity/Torch_Flame_Loop_02',0,.019,pan=-.34)
cue('WorldFoley/Unlock1',.92,.40,2.2,.88)
cue('WorldFoley/IronStop1',2.12,.27,1.34,.8)
cue('../Audio/SoundFiles/footsteps/ShiftLeather2',3.94,.10,1,1.1,.22)
for i,(t,d) in enumerate([(4.85,.91),(6.42,.31),(6.81,.53),(7.43,.72),(8.17,.63),(8.86,.35)]):
    cue('../Audio/SoundFiles/footsteps/ShiftLeather3',t,.12 if i else .18,d,1.31+i%3*.23,-.16+i*.102,1300,9500,0,.048)
cue('WorldFoley/LooseBolt1',9.91,.09,.5,1.04,.4)
cue('Moss/Water',9.57,.79,5,1,-.09,95,6300)
cue('../Audio/SoundFiles/ambient_oneshots/water_drip_01',14,.085,1,.95,-.38)
scene[-18000:]*=np.linspace(1,0,18000)[:,None]
wavfile.write(base/'Moss/InkSound.wav',rate,(np.clip(scene,-.97,.97)*32767).astype('int16'))
