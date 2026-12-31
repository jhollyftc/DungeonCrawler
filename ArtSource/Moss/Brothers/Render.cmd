@echo off
setlocal
pushd "%~dp0"
set "work=..\..\..\Logs\Brothers"
set "review=..\..\..\AssetReview\Moss"
if not exist "%review%" mkdir "%review%"
if not defined VIGIL_PYTHON set "VIGIL_PYTHON=python"
"%VIGIL_PYTHON%" Mix.py
if errorlevel 1 exit /b 1
call ..\Vigil\Painted\Build.cmd
if errorlevel 1 exit /b 1
..\..\..\Logs\PaintedVigil\Multiplane.exe 2880 0 947 5 --plates Rite Empty Reader Witness Thread Vigil Heard Hush ../Vigil/Painted/Candles | ffmpeg -v error -nostdin -y -f rawvideo -pix_fmt rgb24 -r 24 -s 2880x1206 -i pipe:0 -i "%work%\Brothers.wav" -i Brothers.en.srt -map 0:v -map 1:a -map 2:s -vf "scale=1920:804:flags=lanczos:out_color_matrix=bt709:out_range=tv,format=yuv420p" -c:v libx264 -preset slow -crf 14 -color_primaries bt709 -colorspace bt709 -color_trc bt709 -c:a aac -b:a 256k -c:s mov_text -metadata:s:a:0 language=eng -metadata:s:s:0 language=eng -metadata:s:s:0 "title=English SDH" -disposition:s:0 0 -metadata "title=Forgotten - Who Answers for the Dead?" -movflags +faststart -t 39.5 "%work%\Brothers.mp4"
if errorlevel 1 exit /b 1
ffprobe -v error -select_streams v:0 -show_entries stream=nb_frames -of csv=p=0 "%work%\Brothers.mp4" | findstr /x "948" >nul
if errorlevel 1 exit /b 1
copy /Y "%work%\Brothers.mp4" "%review%\Brothers.mp4"
copy /Y Brothers.en.srt "%review%\Brothers.en.srt"
popd
