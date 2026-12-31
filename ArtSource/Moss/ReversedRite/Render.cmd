@echo off
setlocal
pushd "%~dp0"
set "work=..\..\..\Logs\ReversedRite"
set "review=..\..\..\AssetReview\Moss"
if not exist "%review%" mkdir "%review%"
if not defined VIGIL_PYTHON set "VIGIL_PYTHON=python"
"%VIGIL_PYTHON%" Mix.py
if errorlevel 1 exit /b 1
call ..\Vigil\Painted\Build.cmd
if errorlevel 1 exit /b 1
..\..\..\Logs\PaintedVigil\Multiplane.exe 2880 0 995 5 --plates Edict ../Brothers/Rite Living Sluice Roll Call Bell Eaves Conduit Tapers Vacant Remains ../Vigil/Painted/Candles | ffmpeg -v error -nostdin -y -f rawvideo -pix_fmt rgb24 -r 24 -s 2880x1206 -i pipe:0 -i "%work%\ReversedRite.wav" -i ReversedRite.en.srt -map 0:v -map 1:a -map 2:s -vf "scale=1920:804:flags=lanczos:out_color_matrix=bt709:out_range=tv,format=yuv420p" -c:v libx264 -preset slow -crf 14 -color_primaries bt709 -colorspace bt709 -color_trc bt709 -c:a aac -b:a 256k -c:s mov_text -metadata:s:a:0 language=eng -metadata:s:s:0 language=eng -metadata:s:s:0 "title=English SDH" -disposition:s:0 0 -metadata "title=Forgotten - The Reversed Rite" -movflags +faststart -t 41.5 "%work%\ReversedRite.mp4"
if errorlevel 1 exit /b 1
ffprobe -v error -select_streams v:0 -show_entries stream=nb_frames -of csv=p=0 "%work%\ReversedRite.mp4" | findstr /x "996" >nul
if errorlevel 1 exit /b 1
copy /Y "%work%\ReversedRite.mp4" "%review%\ReversedRite.mp4"
copy /Y ReversedRite.en.srt "%review%\ReversedRite.en.srt"
popd
