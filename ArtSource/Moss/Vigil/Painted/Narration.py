"""Mix a separate narrated version. The original version is left intact."""
from pathlib import Path
import sys
import numpy as np
from scipy import signal
from scipy.io import wavfile

here=Path(__file__).resolve().parent
recast='--recast' in sys.argv
whisper='--whisper' in sys.argv
root=here.parents[3]
out=root/'Logs/PaintedVigil'
out.mkdir(parents=True,exist_ok=True)
rate=48000
def read(path):
    r,pcm=wavfile.read(path)
    return signal.resample_poly(pcm/32768.,rate,r,axis=0)
def db(value):
    return 10.**(value/20.)

# Give the painted chapel seven seconds before the original sound cue.
mix=np.zeros((rate*26,2))
clock=np.arange(len(mix))/rate
bed=read(root/'Assets/Resources/DungeonAtmosphere/Throne.wav')[:8*rate]
bed=signal.sosfilt(signal.butter(2,[45,1320],fs=rate,btype='bandpass',output='sos'),bed,axis=0)
rise=np.interp(clock[:len(bed)],[0,.87,5.,6.92,7.60,8.],[0,1,.82,.87,0,0])
mix[:len(bed)]+=bed*rise[:,None]
# Only lower the wind under the narrator. The daughter's calls are mixed upstream.
source='VigilWhisper.wav' if whisper else 'VigilRecast.wav' if recast else 'Vigil.wav'
vigil=read(root/'Logs/KingsGrief'/source)
dip=np.interp(clock[7*rate:],[7.,13.85,14.54,17.44,18.35,26.],[0,0,-4.8,-4.8,0,0])
mix[rate*7:]+=vigil*db(dip[:,None])
def speak(name,start,gain):
    voice=read(here/name)
    voice=signal.sosfilt(signal.butter(2,80,fs=rate,btype='highpass',output='sos'),voice)*db(gain)
    first=round(start*rate)
    mix[first:first+len(voice)]+=voice[:,None]
    # The narrator is close and central. The daughter belongs to the pipe.
    reflection=signal.sosfilt(signal.butter(2,[240,4600],fs=rate,btype='bandpass',output='sos'),voice)
    for delay,left,right in [(.059,.043,.027),(.107,.024,.037),(.194,.014,.013),(.33,.009,.011)]:
        idx=first+round(rate*delay)
        mix[idx:idx+len(voice)]+=reflection[:,None]*[left,right]
speak('ChapelVoice.wav',.72,14.65)
speak('AnswerVoice.wav',14.03,15.1)
assert np.abs(mix).max()<.94
name='Whisper.wav' if whisper else 'Recast.wav' if recast else 'WithNarration.wav'
wavfile.write(out/name,rate,np.round(mix*32768.).astype('<i2'))
