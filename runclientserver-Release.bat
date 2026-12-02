@echo off
cd /d "%~dp0"

echo Building Exodus client in Release mode...
dotnet build Content.Client --configuration Release
if errorlevel 1 goto build_failed

echo Building Exodus server in Release mode...
dotnet build Content.Server --configuration Release
if errorlevel 1 goto build_failed

echo Starting Exodus client and server...
start "Exodus Client" "%~dp0runclient-Release.bat"
start "Exodus Server" "%~dp0runserver-Release.bat"
exit /b 0

:build_failed
echo.
echo Build failed. The client and server were not started.
pause
exit /b 1
