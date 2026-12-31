# Run from the Unity project root after the Blender render and Mix.py.
$ErrorActionPreference = 'Stop'
if ((Get-ChildItem Logs/Ink/Ink*.jpg).Count -ne 360) {throw "Incomplete"}
New-Item -Force -ItemType Directory Assets/StreamingAssets,AssetReview/Moss | Out-Null
ffmpeg -y -loglevel error -framerate 24 -start_number 1 -i 'Logs/Ink/Ink%04d.jpg' -frames:v 360 -vf 'scale=1360:766:flags=lanczos,setsar=1,eq=brightness=-0.025:saturation=0.92,vignette=PI/5,fade=t=in:d=0.5,fade=t=out:st=14.25:d=0.75,format=yuv420p' -c:v libx264 -profile:v baseline -preset fast -crf 16 -movflags +faststart -an Assets/StreamingAssets/WetInk.mp4
if ($LASTEXITCODE) { throw "Cannot encode" }
ffmpeg -y -loglevel error -i Assets/StreamingAssets/WetInk.mp4 -i Assets/Resources/Moss/InkSound.wav -c:v copy -c:a aac -b:a 224k -movflags +faststart AssetReview/Moss/WetInk.mp4
if ($LASTEXITCODE) { throw "Cannot mux review film" }
ffprobe -v error -show_entries stream=duration,codec_name,nb_frames -of compact AssetReview/Moss/WetInk.mp4
