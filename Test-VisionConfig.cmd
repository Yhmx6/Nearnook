@echo off
setlocal
cd /d "%~dp0"
set "log=%TEMP%\WhaleChat-vision-config.txt"
set "ps=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
if /i "%~2"=="--build" (
    call Build.cmd > "%log%" 2>&1
    if errorlevel 1 goto failed
)
set "live="
if /i "%~1"=="--live" set "live=-Live"
"%ps%" -NoProfile -STA -ExecutionPolicy Bypass -File "tests\VisionConfig.ps1" %live% > "%log%" 2>&1
if errorlevel 1 goto failed
"%ps%" -NoProfile -STA -ExecutionPolicy Bypass -File "tests\PhotoTasteCases.ps1" >> "%log%" 2>&1
if errorlevel 1 goto failed
"%ps%" -NoProfile -STA -ExecutionPolicy Bypass -File "tests\CharacterSmoke.ps1" >> "%log%" 2>&1
if errorlevel 1 goto failed
echo PASS: vision, configuration and character regressions complete >> "%log%"
type "%log%"
exit /b 0
:failed
type "%log%"
exit /b 1
