@echo off
setlocal
pushd "%~dp0"
set "work=..\..\..\Logs\InkFilm\Capture"
set "review=..\..\..\AssetReview\Moss"
if not exist "%review%" mkdir "%review%"
ffmpeg -nostdin -v error -y -framerate 30 -start_number 0 -i "%work%\Ink%%04d.jpg" -f f32le -ar 48000 -ac 2 -i "%work%\Mix-48000-2.f32" -map 0:v:0 -map 1:a:0 -shortest -vf "scale=in_range=full:out_range=tv:in_color_matrix=bt601:out_color_matrix=bt709,format=yuv420p" -c:v libx264 -crf 15 -preset fast -color_primaries bt709 -colorspace bt709 -color_trc bt709 -af "volume=4dB" -c:a aac -b:a 256k -movflags +faststart -metadata "title=Forgotten - Wet Ink (Interactive memory)" "%review%\WetInkOfficeReview.mp4"
if errorlevel 1 exit /b 1
popd
