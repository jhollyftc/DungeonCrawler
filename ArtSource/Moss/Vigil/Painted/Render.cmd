@echo off
setlocal
pushd "%~dp0"
set "root=..\..\..\.."
set "review=%root%\AssetReview\Moss"
set "work=%root%\Logs\PaintedVigil"
if not exist "%review%" mkdir "%review%"
if /I not "%~1"=="whisper" if not exist "%root%\Logs\KingsGrief\Vigil.wav" (
    echo Please build the shared sound mix with Mix.py before rendering.
    exit /b 1
)
set "first=0"
set "frames=456"
set "length=19"
set "cut=Painted"
set "sound=%root%\Logs\KingsGrief\Vigil.wav"
set "subs=..\KingsGrief.en.srt"
set "variant="
if not defined VIGIL_PYTHON set "VIGIL_PYTHON=python"
if /I "%~1"=="whisper" (
    set "variant=--whisper"
    "%VIGIL_PYTHON%" ..\Mix.py --whisper
    if errorlevel 1 exit /b 1
)
if /I "%~1"=="narrated" set "cut=Narrated"
if /I "%~1"=="whisper" set "cut=Whisper"
if not "%cut%"=="Painted" (
    set "first=-168"
    set "frames=624"
    set "length=26"
    set "sound=%work%\WithNarration.wav"
    if "%cut%"=="Whisper" set "sound=%work%\Whisper.wav"
    set "subs=KingsGrief%cut%.en.srt"
    "%VIGIL_PYTHON%" Narration.py %variant%
    if errorlevel 1 exit /b 1
)
call Build.cmd
if errorlevel 1 exit /b 1
"%work%\Multiplane.exe" 2880 %first% 455 7 %variant% | ffmpeg -nostdin -v error -y -f rawvideo -pix_fmt rgb24 -s 2880x1206 -r 24 -i pipe:0 -i "%sound%" -i "%subs%" -map 0:v:0 -map 1:a:0 -map 2:s:0 -vf "scale=1920:804:flags=lanczos:out_color_matrix=bt709:out_range=tv,format=yuv420p" -c:v libx264 -preset slow -crf 14 -colorspace bt709 -color_primaries bt709 -color_trc bt709 -c:a aac -b:a 256k -c:s mov_text -metadata:s:s:0 language=eng -metadata:s:s:0 "title=English SDH" -disposition:s:0 0 -metadata "title=Forgotten - The King's Grief (%cut%)" -movflags +faststart -t %length% "%work%\%cut%.mp4"
if errorlevel 1 exit /b 1
ffprobe -v error -select_streams v:0 -show_entries stream=nb_frames -of csv=p=0 "%work%\%cut%.mp4" | findstr /x "%frames%" >nul
if errorlevel 1 exit /b 1
copy /Y "%work%\%cut%.mp4" "%review%\KingsGrief%cut%.mp4"
copy /Y "%subs%" "%review%\KingsGrief%cut%.en.srt"
popd
