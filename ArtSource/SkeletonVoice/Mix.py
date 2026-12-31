"""Rebuild the 24 ordinary skeleton cues from the project root.
Keep the Unity filenames stable. Calls.wav is archived dialogue, never a layer.
"""
from functools import lru_cache
from pathlib import Path

import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, iirpeak, lfilter, resample_poly, sosfilt

source = Path(__file__).parent
bank = Path('Assets/Audio/SoundFiles/CreatureLibrary')
dest = bank / 'Undead'
review = Path('Logs/SkeletonSound')
rate = 48000


def frames(t):
    return round(t * rate)


def read(path):
    sr, x = wavfile.read(path)
    if x.dtype.kind == 'i':
        x = x.astype(float) / -int(np.iinfo(x.dtype).min)
    if x.ndim > 1:
        x = x.mean(axis=1)
    return resample_poly(x, rate, sr) if sr != rate else x


def save(path, x):
    assert np.isfinite(x).all() and np.max(np.abs(x)) < 1, path
    wavfile.write(path, rate, np.rint(x * 32767).astype('<i2'))


def edge(x, attack=.004, release=.054):
    y = x.copy()
    a = min(frames(attack), len(x))
    b = min(frames(release), len(x))
    y[:a] *= np.linspace(0, 1, a)
    y[-b:] *= np.linspace(1, 0, b)
    return y


def level(x):
    # Active RMS rather than whole-file gain. Don't amplify tails on short snaps.
    bins = (x[:len(x)//960*960].reshape(-1, 960)**2).mean(axis=1)
    return np.sqrt(bins[bins >= bins.max() * .01].mean())


def layer(*events):
    out = np.zeros(max(frames(t)+len(x) for t, x, gain in events))
    for t, x, gain in events:
        i = frames(t)
        out[i:i+len(x)] += x * (gain / level(x))
    return out


def band(x, low, high):
    return sosfilt(butter(2, [low, high], fs=rate, btype='bandpass', output='sos'), x)


def cavity(x, size):
    # Closely spaced reflections colour the throat. The dungeon adds the room.
    y = x.copy()
    for delay, gain in ((.0033, -.27), (.0078, .23), (.0115, .16), (.021, -.09)):
        n = frames(delay * size)
        y[n:] += x[:-n] * gain
    for freq, gain in ((445, .56), (1280, .34)):
        y += gain * lfilter(*iirpeak(freq/size, 3.8, fs=rate), x)
    return y


rasps = read(source/'Rasps.wav')
efforts = read(source/'Efforts.wav')


def breath(start, end, speed=100, take=rasps):
    x = resample_poly(take[frames(start):frames(end)], 100, speed)
    return edge(band(x, 305, 9250), .022, .097)


def rasp(start, end, speed=100, take=rasps):
    x = resample_poly(take[frames(start):frames(end)], 100, speed)
    x = edge(band(x, 103, 5400), .012, .082)
    return edge(cavity(x, 100/speed))


@lru_cache(None)
def foley(file):
    return read(bank/(file+'.wav'))


def bones(file, speed=100, start=0, end=None):
    x = foley(file)[frames(start):frames(end) if end else None]
    return edge(resample_poly(x, 100, speed), .001, .038)


def jaw(i, speed=100):
    return bones('OssuaryJaw'+str(i), speed)


def click(i, speed=100):
    return bones('OssuaryJaw'+str(i), speed, 0, (.134, .204, .135)[i-1])


def chatter(speed):
    # The lower jaw catches on the first close. Three lighter tooth contacts
    # accelerate and the loose joint gives one last, lower tick as it settles.
    return layer((0, click(2, speed), 1),
                 (13/speed, bones('OssuaryJaw1', speed+7, .020, .116), .63),
                 (20/speed, bones('Bone_Hit_3', speed-6, 0, .114), .46),
                 (26/speed, bones('OssuaryJaw3', speed+16, .047, .134), .40),
                 (41/speed, bones('OssuaryJaw1', speed-9, .259, .361), .31))


# The rhythm lives in the teeth. Separate them from the moving air by hand
# so a jaw can catch, chatter, then hang open during a dying exhalation.
idle = [
    layer((0, click(1, 85), .31), (.052, breath(4.08, 6.31, 91), 1),
          (.21, rasp(.18, 1.49, 86), .37), (1.19, chatter(104), .36)),
    layer((0, breath(2.13, 3.55, 82, efforts), .91), (.33, rasp(23.73, 24.49, 77), .43),
          (.84, jaw(2, 93), .45)),
    layer((0, jaw(3, 78), .40), (.064, rasp(.13, 2.59, 112), .82),
          (.12, breath(.165, 1.34, 75, efforts), .89), (1.53, click(2, 81), .30)),
]
alert = [
    layer((0, jaw(2, 118), .48), (.025, bones('OssuaryRise1', 107), .29),
          (.013, rasp(7.41, 9.28, 106), .81), (.17, breath(11.28, 13.25, 116), .78),
          (.96, chatter(110), .35)),
    layer((0, click(3), .42), (.01, breath(.16, 1.29, 87, efforts), .66),
          (.12, rasp(4.18, 5.08, 83, efforts), .80), (.48, chatter(77), .55),
          (.72, breath(11.42, 12.91, 129), .51)),
    layer((0, bones('OssuaryRise3', 118), .43), (.08, rasp(21.71, 22.46, 89), .88),
          (.17, breath(4.12, 6, 111), .68), (.64, jaw(3, 89), .57)),
]
taunt = [
    layer((0, rasp(.13, 2.42, 89), .66), (.028, jaw(3, 112), .42),
          (.49, breath(11.31, 13.94, 111), .96), (1.58, chatter(76), .46)),
    layer((0, breath(2.12, 3.48, 115, efforts), .66), (.23, jaw(1, 95), .40),
          (.43, rasp(7.40, 9.76, 92), .88), (1.76, jaw(2, 109), .33)),
    layer((0, chatter(87), .45), (.03, rasp(18.54, 19.54, 87), .62),
          (.14, breath(4.09, 6.21, 86), .96), (1.51, click(1, 95), .24)),
]
attack = [
    layer((0, bones('OssuaryDraw1'), .32), (0, click(2, 111), .59),
          (.012, rasp(15.48, 16.26, 108), 1), (.023, breath(14.18, 14.77, 91, efforts), .61),
          (.33, jaw(3, 124), .37)),
    layer((0, chatter(123), .68), (.005, rasp(18.43, 19.40, 119), .88),
          (.017, breath(10.22, 10.98, 90, efforts), .72), (.17, bones('OssuaryDraw2', 123), .25)),
    layer((0, bones('OssuaryDraw3', 105), .42), (.015, rasp(8.2, 9.14, 92, efforts), .81),
          (0, jaw(3, 98), .58), (.04, breath(.2, 1.28, 131, efforts), .7)),
    layer((0, jaw(2, 139), .63), (.002, rasp(12.18, 13.12, 107, efforts), .88),
          (.005, breath(4.22, 5.42, 146), .65), (.23, bones('OssuaryDraw4', 133), .24)),
]
hurt = []
for i, (grunt, air, speed) in enumerate([
    (rasp(23.74, 24.47, 103), breath(14.17, 14.69, 116, efforts), 135),
    (rasp(21.77, 22.48, 127), breath(16.17, 16.94, 105, efforts), 116),
    (rasp(18.27, 19.02, 101, efforts), breath(.26, 1.12, 119, efforts), 122),
    (rasp(15.63, 16.17, 95), breath(14.17, 14.77, 82, efforts), 134),
    (rasp(23.74, 24.42, 86), breath(16.17, 16.94, 88, efforts), 112),
]):
    hurt.append(layer((0, bones('Skeleton_Hurt_'+str(i+1)), .72), (.018, grunt, .73),
                      (.035, air, .76), (.092, jaw(1+i%3, speed), .49)))

stagger = [
    layer((0, bones('Skeleton_Break_1'), .64), (.057, rasp(6.21, 7.21, 89, efforts), .86),
          (.064, breath(4.16, 5.63, 117), .64), (.33, jaw(3), .43)),
    layer((0, bones('Skeleton_Break_2'), .66), (0, jaw(2, 124), .48),
          (.026, rasp(21.68, 22.49, 83), .85), (.25, breath(2.18, 3.46, 116, efforts), .62)),
    layer((0, bones('Skeleton_Break_3'), .62), (.042, rasp(7.67, 8.82, 104), .78),
          (.026, breath(16.18, 16.92, 80, efforts), .69), (.42, jaw(1, 122), .52)),
]
death = [
    layer((0, jaw(3, 94), .39), (.032, bones('OssuaryCollapse1'), .85),
          (0, rasp(25.49, 28.55, 116), .79), (.19, breath(20.16, 21.74, 98, efforts), .55)),
    layer((0, jaw(1, 83), .43), (.041, bones('OssuaryCollapse2'), .91),
          (.012, rasp(18.23, 19.17, 73, efforts), .71), (.07, breath(11.34, 13.84, 110), .77)),
    layer((0, chatter(100), .48), (.037, bones('OssuaryCollapse3'), .92),
          (.02, rasp(7.92, 9.25, 89), .65), (.052, breath(20.18, 21.75, 81, efforts), .81)),
]

dest.mkdir(exist_ok=True)
review.mkdir(exist_ok=True, parents=True)
reel = []
for name, variants, db in [
    ('Idle', idle, -23.6), ('Alert', alert, -19.8), ('Taunt', taunt, -21),
    ('Attack', attack, -18.8), ('Hurt', hurt, -21), ('Stagger', stagger, -20),
    ('Death', death, -19.4),
]:
    for i, x in enumerate(variants, 1):
        x = .86*np.tanh(x * (10**(db/20)/level(x)) / .86)
        end = np.flatnonzero(np.abs(x) > .00065)[-1] + frames(.09)
        x = edge(x[:end], .001, .045)
        save(dest/f'{name}{i}.wav', x)
        reel.extend((x, np.zeros(frames(.23))))
save(review/'Mixed.wav', np.concatenate(reel))
