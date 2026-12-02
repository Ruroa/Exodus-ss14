@echo off
cd /d "%~dp0"
dotnet run --project Content.Client --configuration Release
pause
