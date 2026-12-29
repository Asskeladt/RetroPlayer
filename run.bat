@echo off
cd /d "%~dp0"
dotnet restore
dotnet run -c Release
pause
