@echo off
rem Bouwt TakenPlanner op Windows. Vereist .NET 8 SDK en NSIS (https://nsis.sourceforge.io).
setlocal
cd /d "%~dp0"
if "%VERSION%"=="" set VERSION=1.1.0
dotnet test tests\TakenPlanner.Tests -c Release || exit /b 1
dotnet publish src\TakenPlanner -c Release -o publish -p:Version=%VERSION% -p:DebugType=none || exit /b 1
if not exist dist mkdir dist
"%ProgramFiles(x86)%\NSIS\makensis.exe" -V2 -DVERSION=%VERSION% installer\TakenPlanner.nsi || exit /b 1
echo Klaar: dist\TakenPlanner-Setup-%VERSION%.exe
