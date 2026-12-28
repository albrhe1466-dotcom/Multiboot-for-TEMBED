@echo off
chcp 65001 >nul
title Zhilly Agent v1.1.6
set "SCRIPT_DIR=%~dp0"
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -WindowStyle Hidden -File "%SCRIPT_DIR%ZhillyAgent.ps1"
if %ERRORLEVEL% NEQ 0 (
    echo [ERROR] Zhilly Agent exited with code %ERRORLEVEL%.
    powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File "%SCRIPT_DIR%ZhillyAgent.ps1"
    pause
)
