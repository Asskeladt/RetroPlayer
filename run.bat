@echo off
cd /d "%~dp0"
chcp 65001 >nul
title RetroPlayer v4.0 - IBM PC MP3 Audio System
echo ==========================================
echo  IBM PC MP3 PLAYER v4.0 - BUILD ^& RUN
echo ==========================================
echo [1/2] Restoring NuGet packages...
dotnet restore
if %errorlevel% neq 0 (
    echo [ERROR] Restore failed! Make sure .NET 8 SDK is installed.
    pause
    exit /b 1
)
echo [2/2] Building and launching RetroPlayer v4.0...
dotnet run
if %errorlevel% neq 0 (
    echo [ERROR] Build or Run failed!
    pause
    exit /b 1
)
