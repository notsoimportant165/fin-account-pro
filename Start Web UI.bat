@echo off
title FinAccount Pro India - Web UI Launcher
cd /d "%~dp0"
if exist "FinAccountPro.exe" (
    start "" "FinAccountPro.exe" --webui
) else if exist "runtime\node.exe" (
    start /b "" "runtime\node.exe" "web\server.js"
    timeout /t 2 /nobreak >nul
    start "" "http://localhost:3840"
) else (
    start /b "" node "web\server.js"
    timeout /t 2 /nobreak >nul
    start "" "http://localhost:3840"
)
