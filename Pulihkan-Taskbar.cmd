@echo off
rem Darurat: matikan Senja Shell dan kembalikan taskbar Windows seperti semula
taskkill /f /im SenjaShell.exe >nul 2>&1
taskkill /f /im explorer.exe >nul 2>&1
start explorer.exe
echo Taskbar Windows sudah dikembalikan.
timeout /t 3 >nul
