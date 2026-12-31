"""From the project root run with the directory of Ada's original MP3s.
Requires NumPy, SciPy and FFmpeg with librubberband. Always start from the MP3s.
"""
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile
import shutil
import subprocess
import sys
import numpy as np
from scipy.ndimage import uniform_filter1d
from scipy.signal import butter, sosfiltfilt

source = Path(sys.argv[1])
takes = Path("ArtSource/Moss/Ada")
early = Path("Assets/Resources/Moss/AdaVoice")
review = Path("AssetReview/Moss")
for folder in (takes, early, review):
    folder.mkdir(parents=True, exist_ok=True)

# Keep the late memories out of the current campaign's player data.
first = dict(Search=1, Game=1, Count=2, Ten=0, Again=2, Listen=2)
later = dict(PromiseTom=2, Where=1, Warning=1, Yes=1, Now=2, Dawn=1)
lift = dict(Search=10, Game=6, Count=6, Ten=10, Again=6, Listen=10,
            PromiseTom=7, Where=6, Warning=10, Yes=10, Now=10, Dawn=6)
rate = 48000
ess_band = butter(3, (6000, 9000), btype="bandpass", fs=rate, output="sos")
ff = ["ffmpeg", "-nostdin", "-hide_banner", "-loglevel", "error"]
pcm = ["-ar", str(rate), "-ac", "1", "-f", "f32le"]

def save(path, data):
    subprocess.run(ff + pcm + ["-i", "-", "-c:a", "pcm_s24le", "-y", str(path)],
                   input=data.astype("<f4").tobytes(), check=True)

def active_level(y):
    frames = y[:len(y)//960*960].reshape(-1,960)
    energy = np.mean(frames**2, axis=1)
    return np.sqrt(energy[energy > energy.max()*.002].mean())

def smooth_voice(y):
    # Attenuate only the sibilant band on individual consonants. Use the
    # relative energy and an absolute floor to avoid chasing quiet breaths.
    band = sosfiltfilt(ess_band, y)
    power = uniform_filter1d(y*y, rate//100)
    hiss = uniform_filter1d(band*band, rate//100)
    strength = np.clip((hiss/(power+1e-8)-.12)/.40, 0, 1)
    strength *= np.clip((hiss-3e-5)/.0003, 0, 1)
    cut = 3.2 * uniform_filter1d(strength, rate//125)
    y = y - band*(1 - 10**(-cut/20))

    # Smooth 1.5:1 compression above -22 dBFS with a 6 dB soft knee.
    # Follow the level in millisecond steps and ease out between syllables.
    level = 10*np.log10(np.maximum(1e-12, uniform_filter1d(y*y, rate//50)[::48]))
    over = level + 22
    target = np.where(over>=3, over, np.maximum(0,over+3)**2/12) / 3
    reduction = np.zeros_like(target)
    for i in range(1,len(target)):
        delta = target[i] - reduction[i-1]
        reduction[i] = reduction[i-1] + delta*(.095 if delta>0 else .011)
    gain = np.interp(np.arange(len(y)), np.arange(len(target))*48, reduction)
    return y*10**(-gain/20)

def prepare(file, cue):
    raw = subprocess.check_output(ff + ["-i", str(file)] + pcm + ["-"])
    audio = np.frombuffer(raw, "<f4")
    # Give the pitch shifter silence to fill and drain its window on short
    # breaths. Return exactly the decoded duration, including initial pauses.
    pad = rate // 3
    effect = f"rubberband=pitch={1+lift[cue]/100:.2f}:tempo=1:pitchq=quality:transients=mixed"
    shifted = subprocess.check_output(ff + pcm + ["-i", "-", "-af", effect] + pcm + ["-"],
                                      input=np.pad(audio, pad).tobytes())
    y = np.frombuffer(shifted, "<f4")[pad:pad+len(audio)]
    assert len(y) == len(audio) and np.isfinite(y).all() and np.max(abs(y)) > .001
    y = smooth_voice(y.astype(np.float64)*(.095/active_level(y)))
    gain = min(.82/np.max(abs(y)), .095/active_level(y))
    print(file.stem, f"+{lift[cue]}%", len(y), "samples", round(float(np.max(abs(y))*gain),3), "peak")
    return y*gain

reel = []
rendered = []
for cue, choice in (first | later).items():
    for index in ((1,2) if choice else (0,)):
        stem = "Ada_" + cue + (f"_{index:02d}" if index else "")
        data = prepare(source/(stem+".mp3"),cue)
        path = takes/(stem+".wav")
        save(path,data)
        rendered.append(path)
        if index == choice:
            reel += [data,np.zeros(int(rate*(1.35 if cue=="Count" else .65)))]
            if cue in first:
                shutil.copyfile(path,early/(cue+".wav"))
save(review/"AdaVoice.wav", np.concatenate(reel))
with ZipFile(review/"Ada_Moss_Voice_Mix.zip", "w", ZIP_DEFLATED) as archive:
    for path in rendered + [takes/"Takes.md"]:
        archive.write(path, path.name)
