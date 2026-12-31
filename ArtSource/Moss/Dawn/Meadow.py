"""The reunion, alternate mix: long grass, close chuckles and the valley's return."""
import numpy as np
from scipy import signal

def reunion(base,sr,bus,add,clip,band):
    # The last consonant of the children's exchange belongs to the playable gate.
    # Everything here is trimmed before the words in the original voice takes.
    t=np.arange(len(bus))/sr
    bus*=np.interp(t,[12.12,13.26,15.2,17.05,19.81,21.69,22.93],
                   [1,.54,.68,.53,.27,.55,1])[:,None]

    # Let the stems brush past in overlapping arcs, then fall behind. No stone contacts.
    grass=[(.17,1.43),(2.39,3.37),(4.23,5.48),(7.03,8.24)]
    def sweep(at,take,rate,db,pan):
        a,b=grass[take]
        x=clip(base/'Grass.wav',a,b,rate,265,10800)
        if pan<0:x=x[:,::-1]
        add(x,at,db,pan,.155,.30)
    for cue in [
        (12.87,0,.84,-33,.29),(14.64,1,.78,-27.5,-.34),
        (15.14,2,.92,-24.9,.41),(15.67,0,1.07,-25.5,-.42),
        (16.03,3,.89,-26,.26),(16.58,1,1.1,-27,-.19),
        (16.94,2,.88,-28.1,.29),(17.52,0,.98,-30.1,-.22),
        (18.01,3,1.05,-32.7,.1),(18.47,1,.96,-37,-.12),
        (19.03,2,.87,-39,.16)]:
        sweep(*cue)

    # Two perspectives: a narrow valley reflection and a much longer diffuse return.
    # Irregular arrival times keep any one laugh from sounding like a word repeated.
    rng=np.random.default_rng(9521)
    def space(duration,delay,brightness):
        n=round(duration*sr)
        time=np.arange(n)/sr
        spread=band(rng.normal(size=(n,2)),240,brightness)
        spread*=(np.exp(-5.15*time/duration)*np.minimum(1,time/.096))[:,None]
        spread/=np.linalg.norm(spread,axis=0)
        return np.pad(spread,((round(sr*delay),0),(0,0)))
    near=space(1.32,.057,6400)
    far=space(4.9,.241,4420)
    def laugh(name,inpoint,outpoint,at,db,pan,rate,distance):
        x=clip(base.parent/(name+'.wav'),inpoint,outpoint,rate,154,13300-8700*distance)
        x=x.mean(axis=1)
        x=np.tanh(x*(1.46/np.max(abs(x))))
        x*=np.interp(np.arange(len(x))/sr,[0,.021,len(x)/sr-.047,len(x)/sr],[0,1,1,0])
        add(np.column_stack([x,x]),at,db,pan,.012,.046)
        for ir,g,p in [(near,-13.+7.*distance,pan*.33),(far,-21.5+21.5*distance,-pan*.26)]:
            reflected=signal.fftconvolve(x[:,None],ir,axes=0)
            add(reflected,at,db+g,p,.065,.19)
    # Ada comes into view on the right. Tom answers as he takes her hand.
    laugh('Ada/Ada_Dawn_02',.016,.497,13.62,-18.3,.325,1.,.09)
    laugh('Tom/Ending',0,.598,15.54,-18.,-.314,1.,.21)
    # Their giggles overlap across frame 418. The last exhale decays into the empty hill.
    laugh('Ada/Ada_Dawn_01',.18,.811,16.94,-18.3,.254,1.,.47)
    laugh('Tom/EndingLaugh',0,.732,17.405,-20.3,-.209,1.015,.57)
    laugh('Tom/EndingLaugh_Alt',.02,.464,17.906,-23.6,-.174,.974,.69)
    laugh('Ada/Ada_Dawn_02',.025,.443,18.92,-23.4,.16,.934,.78)
    laugh('Ada/Ada_Dawn_01',.287,.724,19.24,-24.2,.132,1.049,.87)
    laugh('Tom/Ending',.058,.556,19.66,-25.15,-.114,.974,.95)
