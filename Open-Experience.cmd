@echo off
setlocal
cd /d "%~dp0"
powershell.exe -NoProfile -Command "Write-Host 'Human rating is deferred at the project owner request. No service was started.'"
exit /b %errorlevel%
