@echo off
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File tools\Preview-CompanionProfile.ps1 %*
exit /b %errorlevel%
