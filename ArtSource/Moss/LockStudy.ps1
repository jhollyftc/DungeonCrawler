# From the project root after rendering LockStudy.py. No game assets are written.
param([switch]$SoundOnly)
$ErrorActionPreference = 'Stop'
$frames = 'Logs/LockStudy'
$foley = 'Assets/Resources/WorldFoley'
$mix = "$frames/Mix.wav"
# The key first meets resistance at 1.3 s. The latch catches at 2.4 s.
$audio = @'
[0:a]atrim=start=3:duration=4,asetpts=PTS-STARTPTS,aresample=48000,lowpass=f=1100,highpass=f=50,volume=0.10[hall];
[1:a]atrim=start=4:duration=4,asetpts=PTS-STARTPTS,aresample=48000,highpass=f=185,lowpass=f=3900,volume=0.045[torch];
[2:a]asetrate=41300,aresample=48000,highpass=f=86,volume=0.71,adelay=1110:all=1[key];
[3:a]asetrate=31900,aresample=48000,highpass=f=140,lowpass=f=3500,volume=0.20,adelay=1510:all=1[friction];
[4:a]asetrate=39100,aresample=48000,highpass=f=94,lowpass=f=9400,volume=0.66,adelay=2322:all=1[latch];
[5:a]asetrate=33900,aresample=48000,highpass=f=44,lowpass=f=435,volume=0.5,adelay=2294:all=1[body];
[6:a]asetrate=39800,aresample=48000,highpass=f=200,lowpass=f=4800,volume=0.095,adelay=2050:all=1[slide];
[key][friction][latch][body][slide]amix=inputs=5:normalize=0,pan=stereo|c0=0.91*c0|c1=c0,aecho=0.94:0.98:47|79|115|169|269|377:0.15|0.12|0.083|0.055|0.046|0.018[door];
[hall][torch][door]amix=inputs=3:normalize=0,volume=2.35dB,afade=t=in:d=0.19,afade=t=out:st=3.45:d=0.55,alimiter=limit=0.875:level=false:latency=1,atrim=end=4[mix]
'@
ffmpeg -hide_banner -loglevel error -y -i 'Assets/Audio/SoundFiles/ambient_beds/Dungeon_Ambient_Loop.wav' -i 'Assets/Audio/SoundFiles/proximity/Torch_Flame_Loop_02.wav' -i "$foley/Unlock1.wav" -i "$foley/DragBars2.wav" -i "$foley/IronStop1.wav" -i "$foley/OakStop1.wav" -i "$foley/GateRelease2.wav" -filter_complex $audio -map '[mix]' -ar 48000 -c:a pcm_s24le $mix
if($LASTEXITCODE -ne 0){throw 'Sound mix failed'}
if($SoundOnly){return}
if((Get-ChildItem -Path "$frames/F????.png").Count -ne 96){throw 'Expected 96 rendered frames'}
# Preserve the fine engraving and soften only the brightest highlights.
$grade = @'
[0:v]format=gbrp,split[base][light];
[light]lutrgb=r='max(0,val-152)*2':g='max(0,val-152)*2':b='max(0,val-152)*2',gblur=sigma=14[glow];
[base][glow]blend=all_mode=screen:all_opacity=0.18,vignette=angle=PI/5,scale=out_color_matrix=bt709:out_range=tv,format=yuv420p[v]
'@
ffmpeg -v error -y -framerate 24 -start_number 1 -i "$frames/F%04d.png" -i $mix -filter_complex $grade -map '[v]' -map '1:a' -c:v libx264 -crf 15 -preset slow -pix_fmt yuv420p -colorspace bt709 -color_primaries bt709 -color_trc bt709 -c:a aac -b:a 224k -movflags +faststart -metadata "title=Forgotten - The Warden's Key" 'AssetReview/Moss/LockStudy.mp4'
if($LASTEXITCODE -ne 0){throw 'Video export failed'}
