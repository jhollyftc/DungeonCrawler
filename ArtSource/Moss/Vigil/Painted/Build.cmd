@echo off
setlocal
pushd "%~dp0..\..\..\.."
if not exist Logs\PaintedVigil mkdir Logs\PaintedVigil
if not defined VCToolsInstallDir call "%ProgramFiles%\Microsoft Visual Studio\2022\Community\Common7\Tools\VsDevCmd.bat" -arch=x64 -host_arch=x64 -no_logo
if errorlevel 1 exit /b 1
cl /nologo /O2 /EHsc /std:c++17 /Fo:Logs\PaintedVigil\Multiplane.obj /Fe:Logs\PaintedVigil\Multiplane.exe ArtSource\Moss\Vigil\Painted\Multiplane.cpp
set status=%errorlevel%
popd
exit /b %status%
