"""Lens finish and offline edit for The King's Grief. Input is the locked Blender camera.
Run without arguments to encode, or with frame numbers to review those frames.
"""
from pathlib import Path
import subprocess as sp
import sys, math, time
import numpy as np
import cv2

base=Path(__file__).resolve().parent
work=base.parents[2]/'Logs/KingsGrief'
publish=base.parents[2]/'AssetReview/Moss'
W,H=1920,804
cv2.setNumThreads(3)
rng=np.random.default_rng(2184)
fx,fy=np.meshgrid(np.arange(W//4,dtype=np.float32)*4,np.arange(H//4,dtype=np.float32)*4)
x=(fx-W/2)/(W/2)
y=(fy-H/2)/(H/2)
power=np.minimum(1,.071*y*y+.279*x*x+.114*(x*y)**2)
vignette=1-cv2.resize(power,(W,H))[:,:,None]
# Soft shafts from the chapel windows, strongest well behind the props.
field=fx+fy*.458
beam=(np.exp(-((field-858)/162)**2)+.44*np.exp(-((field-775)/37)**2)
       +.36*np.exp(-((field-1566)/160)**2)+.51*np.exp(-((field-109)/252)**2))
shaft=beam*np.maximum(0,1-fy/626)**1.4
mist=np.maximum(0,1-fy/566)**1.8
particles=rng.uniform(0,1,(470,8))
def smooth(lo,hi,x):
    v=np.clip((x-lo)/(hi-lo),0,1)
    return v*v*(3-2*v)
def grain(img,f):
    seed=np.random.default_rng(f+5087)
    a=seed.standard_normal((H,W),dtype=np.float32)
    img+=a[:,:,None]*1.12
def dust(image,time,wickx,wicky):
    # Air flows quicker when the tapers change. The dust always drifts forward in time.
    t=time+9*smooth(5.2,13.75,time)
    for px,py,z,r,phase,s,d,amp in particles:
        phase*=math.tau
        X=(px*2190+t*(5+6.3*s)+21*math.sin(phase+.66*t))%2190-135
        Y=(py*965+t*(2.55+8.8*d)+18*math.sin(phase+.42*t))%965-80
        if X<-14 or X>=W+14 or Y<-14 or Y>=H+14:continue
        glow=math.exp(-((X-wickx)**2+(Y-wicky)**2)/133000)
        moon=math.exp(-((X+.458*Y-858)/235)**2)+.55*math.exp(-((X+.458*Y-1566)/144)**2)
        flicker=(.5+.5*math.cos(phase+t*(.537+.44*amp)))**1.2
        blur=.64+1.08*r+12*z**6
        brightness=(.26+.75*amp)*(.25+.75*flicker)*(9+139*glow+83*moon)/(1+.63*blur)
        if brightness<2:continue
        radius=math.ceil(2.8*blur)
        x0,x1=max(0,int(X)-radius),min(W,int(X)+radius+1)
        y0,y1=max(0,int(Y)-radius),min(H,int(Y)+radius+1)
        if x1<=x0 or y1<=y0:continue
        u=np.arange(x0,x1,dtype=np.float32)-X
        v=np.arange(y0,y1,dtype=np.float32)-Y
        alpha=np.exp(-(u[None,:]**2+v[:,None]**2)/(blur*blur))*brightness
        image[y0:y1,x0:x1]+=alpha[:,:,None]*([.44,.77,1.] if glow>.22 else [1,.869,.733])
# Optional regional pass for the lower candle. Enable only when a complete
# set of corrected Blender crops is available. Full scene renders use the
# current wax geometry directly.
use_wax='--wax' in sys.argv
def retake(frame,f):
    if f<110 or not use_wax:return
    crop=cv2.imread(str(work/f'Wax{f:04d}.png'))
    if crop is None or crop.shape!=(346,672,3):raise ValueError(f'Missing lower candle pass {f}')
    Y,X=np.ogrid[:346,:672]
    a=(smooth(0,50,np.minimum(X,671-X))*smooth(0,46,Y)*smooth(110,121,f)).astype(np.float32)[:,:,None]
    old=frame[458:,352:1024]
    old[:]=np.rint(crop*a+old*(1-a)).astype(np.uint8)
def grade(f):
    source=work/f'F{f:04d}.png'
    if '--follow' in sys.argv:
        # Allow the encoder to catch up to a running Blender job. The PNG
        # end marker is only present once the full frame has been written.
        deadline=time.monotonic()+120
        while time.monotonic()<deadline:
            if source.exists() and source.stat().st_size>12:
                with source.open('rb') as fd:
                    fd.seek(-8,2)
                    if fd.read(4)==b'IEND':break
            time.sleep(.75)
    raw=cv2.imread(str(source))
    if raw is None or raw.shape!=(H,W,3):raise ValueError(f'Missing frame {f}')
    retake(raw,f)
    img=raw.astype(np.float32)
    t=(f-1)/24
    # The bright inner cone is a locator for local scattering. Exclude the wax and brass.
    patch=raw[40:685,579:800,:]
    core=(patch[:,:,2]>250)&(patch[:,:,0]>203)&(patch[:,:,1]>241)
    yy,xx=np.nonzero(core)
    if len(xx)<6:
        yy,xx=np.nonzero((patch[:,:,2]>245)&(patch[:,:,1]>192))
    if not len(xx):raise ValueError(f'Lost flame at {f}')
    cx=579+np.median(xx)
    cy=40+np.median(yy)-19
    flicker=.951+.045*math.cos(f*.324)+.056*math.cos(f*.547)+.019*math.sin(f*1.626)
    flash=(.55*math.exp(-((f-128)/4)**2)+.53*math.exp(-((f-415)/5)**2))
    warm=flicker*(1-flash)
    # Preserve texture on the highlights. Keep metallic shadows cool at the end.
    small=cv2.resize(img,(W//4,H//4),interpolation=cv2.INTER_AREA)
    high=np.maximum(small-153,0)
    bloom=cv2.GaussianBlur(high,(0,0),3.65)*.43+cv2.GaussianBlur(high,(0,0),15.5)*.44
    dist=((fx-cx)**2+(fy-cy)**2).astype(np.float32)
    hot=1/(1+dist/3300)
    ember=warm*(hot*74+np.exp(-dist/34000)*33+np.exp(-dist/3920)*19)
    below=np.maximum(0,fy-cy)
    ember+=np.exp(-((fx-cx)**2/6870+below**2/25700))*(fy>cy)*15*warm*(1-np.exp(-below/21))
    ember=ember.astype(np.float32)
    gobo=(10.1*mist+21.1*shaft)*(1-.49*smooth(6,15,t))
    haze=gobo[:,:,None]*np.array([1,.795,.42],np.float32)
    halo=ember[:,:,None]*np.array([.086,.44,1],np.float32)
    spill=cv2.resize(haze+halo+bloom,(W,H))
    img+=spill*(1-img/255.)
    # Gentle halation at the taper and a quiet silver toe.
    img=img*np.array([1.014,.98,.967],np.float32)+np.array([3.4,2.3,1.4],np.float32)
    dust(img,t,cx,cy)
    img*=vignette
    grain(img,f)
    img*=float(smooth(0,.71,t)*(1-smooth(17.81,18.05,t)))
    return np.clip(img,0,255).astype(np.uint8)

def encode():
    cc=base/'KingsGrief.en.srt'
    out=publish/'KingsGrief.mp4'
    temp=work/'Print.mp4'
    cmd=['ffmpeg','-nostdin','-y','-v','error','-f','rawvideo','-pix_fmt','bgr24','-s',f'{W}x{H}',
         '-r','24','-i','pipe:0','-i',str(work/'Vigil.wav'),'-i',str(cc),
         '-map','0:v:0','-map','1:a:0','-map','2:s:0','-vf','scale=out_color_matrix=bt709:out_range=tv,format=yuv420p',
         '-c:v','libx264','-preset','slow','-crf','15','-colorspace','bt709','-color_primaries','bt709',
         '-color_trc','bt709','-c:a','aac','-b:a','256k','-c:s','mov_text','-metadata:s:s:0','language=eng',
         '-metadata:s:s:0','title=English SDH','-disposition:s:0','0','-movflags','+faststart',
         '-metadata','title=Forgotten — The King’s Grief','-t','19',str(temp)]
    with sp.Popen(cmd,stdin=sp.PIPE) as ff:
        for f in range(1,457):
            data=grade(f) if f<=434 else np.zeros((H,W,3),dtype=np.uint8)
            ff.stdin.write(data.tobytes())
            if f%24==0:print(f'Printed {f} / 456',flush=True)
        ff.stdin.close()
        if ff.wait():raise RuntimeError('Check the export log.')
    temp.replace(out)
    (publish/cc.name).write_bytes(cc.read_bytes())
    print(out)
if __name__=='__main__':
    frames=[v for v in sys.argv[1:] if v not in ('--wax','--follow')]
    if not frames:encode()
    else:
        for f in map(int,frames):
            frame=grade(f)
            cv2.imwrite(str(work/f'Print{f}.png'),frame)

