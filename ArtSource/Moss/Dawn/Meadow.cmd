@echo off
setlocal
pushd "%~dp0"
set "work=..\..\..\Logs\Dawn"
set "review=..\..\..\AssetReview\Moss"
if not defined VIGIL_PYTHON set "VIGIL_PYTHON=python"
if not exist "%review%\BeyondTheGateOfDawn.mp4" call Render.cmd
if not exist "%review%\BeyondTheGateOfDawn.mp4" goto fail
"%VIGIL_PYTHON%" -B Mix.py --meadow
if errorlevel 1 goto fail
ffmpeg -v error -nostdin -y -i "%review%\BeyondTheGateOfDawn.mp4" -i "%work%\BeyondTheGateOfDawn-Meadow.wav" -i BeyondTheGateOfDawn-Meadow.en.srt -map 0:v:0 -map 1:a:0 -map 2:s:0 -c:v copy -c:a aac -b:a 256k -c:s mov_text -metadata:s:a:0 language=eng -metadata:s:s:0 language=eng -metadata:s:s:0 "title=English SDH" -disposition:s:0 0 -metadata "title=Forgotten - Beyond the Gate of Dawn (Meadow)" -movflags +faststart -t 30 "%work%\BeyondTheGateOfDawn-Meadow.mp4"
if errorlevel 1 goto fail
ffprobe -v error -select_streams v:0 -show_entries stream=nb_frames -of csv=p=0 "%work%\BeyondTheGateOfDawn-Meadow.mp4" | findstr /x "720" >nul
if errorlevel 1 goto fail
copy /Y "%work%\BeyondTheGateOfDawn-Meadow.mp4" "%review%\BeyondTheGateOfDawn-Meadow.mp4"
if errorlevel 1 goto fail
copy /Y BeyondTheGateOfDawn-Meadow.en.srt "%review%\BeyondTheGateOfDawn-Meadow.en.srt"
if errorlevel 1 goto fail
popd
exit /b 0
:fail
popd
exit /b 1
