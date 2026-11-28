@echo off
setlocal
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File tools\Preview-Migration.ps1 %*
exit /b %errorlevel%
