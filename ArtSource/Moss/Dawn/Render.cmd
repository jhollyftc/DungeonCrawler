@echo off
setlocal
pushd "%~dp0"
set "work=..\..\..\Logs\Dawn"
set "review=..\..\..\AssetReview\Moss"
if not exist "%review%" mkdir "%review%"
if not defined VIGIL_PYTHON set "VIGIL_PYTHON=python"
"%VIGIL_PYTHON%" Mix.py
if errorlevel 1 exit /b 1
call ..\Vigil\Painted\Build.cmd
if errorlevel 1 exit /b 1
..\..\..\Logs\PaintedVigil\Multiplane.exe 2880 0 719 5 --plates Cup Rose ../Brothers/Empty Folio Vale Siblings Walking Door | ffmpeg -v error -nostdin -y -f rawvideo -pix_fmt rgb24 -r 24 -s 2880x1206 -i pipe:0 -i "%work%\BeyondTheGateOfDawn.wav" -i BeyondTheGateOfDawn.en.srt -map 0:v -map 1:a -map 2:s -vf "scale=1920:804:flags=lanczos:out_color_matrix=bt709:out_range=tv,format=yuv420p" -c:v libx264 -preset slow -crf 14 -color_primaries bt709 -colorspace bt709 -color_trc bt709 -c:a aac -b:a 256k -c:s mov_text -metadata:s:a:0 language=eng -metadata:s:s:0 language=eng -metadata:s:s:0 "title=English SDH" -disposition:s:0 0 -metadata "title=Forgotten - Beyond the Gate of Dawn" -movflags +faststart -t 30 "%work%\BeyondTheGateOfDawn.mp4"
if errorlevel 1 exit /b 1
ffprobe -v error -select_streams v:0 -show_entries stream=nb_frames -of csv=p=0 "%work%\BeyondTheGateOfDawn.mp4" | findstr /x "720" >nul
if errorlevel 1 exit /b 1
copy /Y "%work%\BeyondTheGateOfDawn.mp4" "%review%\BeyondTheGateOfDawn.mp4"
copy /Y BeyondTheGateOfDawn.en.srt "%review%\BeyondTheGateOfDawn.en.srt"
popd
