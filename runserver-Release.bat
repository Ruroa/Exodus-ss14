@echo off
cd /d "%~dp0"
dotnet run --project Content.Server --configuration Release
pause
