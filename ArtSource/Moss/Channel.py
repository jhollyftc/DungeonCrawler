"""Rebuild the waterworks mechanisms, procession and stone reflections."""
from pathlib import Path
from math import gcd

import numpy as np
from scipy import signal
from scipy.io import wavfile

here = Path(__file__).resolve().parent
assets = here.parents[1] / "Assets"
kit = assets / "Audio/SoundFiles"
cloth = kit / "CreatureLibrary"
resources = assets / "Resources"
sr = 48000


def band(y, lo, hi):
    return signal.sosfilt(signal.butter(2, (lo, hi), fs=sr, btype="bandpass", output="sos"), y)


def room(seconds):
    # Wet Ink's stone reflections. The Chapel is a little taller and farther away.
    t = np.arange(round(sr * seconds)) / sr
    impulse = band(np.random.default_rng(1746).normal(size=len(t)), 160, 4200)
    impulse *= np.minimum(1, t/.09) * np.exp(-6.9*t/seconds)
    impulse /= np.linalg.norm(impulse)
    for delay, gain in ((.034, .38), (.058, .27), (.098, .25), (.162, .16)):
        impulse[round(sr*delay)] += gain
    return impulse


def add(when, path, db, speed=1, start=0, end=None, lo=65, hi=9000, attack=.006, release=.05):
    rate, y = wavfile.read(path)
    y = y[round(start*rate):None if end is None else round(end*rate)].astype(float)
    if y.ndim == 2:
        y = y.mean(axis=1)
    rate = round(rate*speed)
    common = gcd(sr, rate)
    y = band(signal.resample_poly(y, sr//common, rate//common), lo, hi)
    for edge, duration in ((y, attack), (y[::-1], release)):
        n = min(len(y), round(duration*sr))
        edge[:n] *= np.sin(np.linspace(0, np.pi/2, n))**2
    out = mix[round(when*sr):]
    n = min(len(y), len(out))
    out[:n] += y[:n] * (10**(db/20) / np.max(abs(y)))


def finish(name, reverb, wet, peak, tail):
    y = mix + wet*signal.fftconvolve(mix, room(reverb))[:len(mix)]
    n = round(sr*tail)
    y[-n:] *= np.cos(np.linspace(0, np.pi/2, n))**2
    y *= 10**(peak/20) / np.max(abs(y))
    directory = Path(__file__).parent / "Waterworks/Prototype" if name == "ChannelWheel" else resources / "Memories"
    wavfile.write(directory / (name + ".wav"), sr, np.rint(32767*y).astype("<i2"))


# Keep the valve stop aligned with the last few degrees of the turn in either direction.
mix = np.zeros(round(3.8*sr))
add(.00, cloth/"Chain_Tug_2.wav", -9, .77, .23, hi=6800)
add(.06, kit/"physics_loops/Grate_Strain_Loop.wav", -7, .69, 0, 1.87, hi=4200, attack=.18)
add(.52, kit/"physics_loops/Iron_Door_Opening_Loop.wav", -17, .72, .30, 1.73, hi=2200, attack=.34, release=.35)
add(1.39, cloth/"Chain_Tug_1.wav", -11, .88, .18, hi=7100)
add(2.08, resources/"FountainCurrent.wav", -18, .67, 2.1, 3.03, hi=4100, attack=.55, release=.44)
add(2.69, cloth/"Gate_Latch_2.wav", -4, .76, hi=4500)
add(2.78, cloth/"Water_Hit_1.wav", -15, .76, hi=5000)
finish("ChannelWheel", 2.2, .28, -4, .27)

# One toll of the very same funeral bell at the Brothers and Dawn playback speed.
# A pair of mourners crosses the flags, then the room clears for Eleanor's line.
mix = np.zeros(9*sr)
add(0, here/"Brothers/Bell.wav", -10, .86, lo=47, hi=3400, attack=.025)
add(2.13, cloth/"Cloth_Rustle_1.wav", -25, .73, hi=2250)
for i, (when, level) in enumerate(((2.8, -22), (3.47, -19), (4.04, -17), (4.71, -19), (5.25, -23))):
    add(when, kit/f"footsteps/Flagstone{i+1}.wav", level, .83, hi=2560)
    add(when+.17+i*.035, kit/f"footsteps/Flagstone{i+3}.wav", level-6, .89, hi=1780)
add(4.28, cloth/"Cloth_Rustle_3.wav", -25, .76, hi=2800)
finish("ChannelChapel", 3.63, .67, -7, 1.34)


def reflections(source, seconds, lead, pipe=False):
    # Keep the actor on a separate, unchanged source. Render only the reflected
    # component so the original consonants and breath remain intelligible.
    rate, dry = wavfile.read(resources / "Memories" / (source + ".wav"))
    assert rate == sr and dry.ndim == 1
    dry = band(dry.astype(float)/32768, 170, 5100)
    if pipe:
        dry[:round(.14*sr)] = 0
        # Closely spaced reflections from a short brass throat.
        for ms, gain in ((8, .34), (15, -.24), (26, .14)):
            delay = round(sr*ms/1000)
            dry[delay:] += gain*dry[:-delay]
    wet = signal.fftconvolve(dry, room(seconds))
    wet = np.pad(wet, (round(lead*sr), 0))
    wet *= .64/np.max(abs(wet))
    wavfile.write(resources/"Memories"/(source+"Room.wav"), sr, np.rint(32767*wet).astype("<i2"))


reflections("Matthias", 1.85, .012, True)
reflections("ChannelEleanor", 3.25, .046)
