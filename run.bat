@echo off
cd /d "%~dp0"
chcp 65001 >nul
title RetroPlayer v2.0 Final - Build & Run
echo ==========================================
echo   IBM PC MP3 PLAYER v2.0 - FINAL BUILD
echo ==========================================
echo [1/2] Restoring packages...
dotnet restore
if %errorlevel% neq 0 (
    echo [ERROR] Restore failed!
    pause
    exit /b 1
)
echo [2/2] Building and starting RetroPlayer...
dotnet run
if %errorlevel% neq 0 (
    echo [ERROR] Build or Run failed!
    pause
    exit /b 1
)
