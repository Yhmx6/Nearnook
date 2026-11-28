@echo off
setlocal
cd /d "%~dp0"
set "ps=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
set "report=%TEMP%\WhaleChat-photography-test.txt"
if /i "%~2"=="--build" (
    call Build.cmd > "%report%" 2>&1
    if errorlevel 1 goto failed
)
set "live="
if /i "%~1"=="--live" set "live=-Live"
"%ps%" -NoProfile -STA -ExecutionPolicy Bypass -File "tests\PhotoTasteCases.ps1" %live% > "%report%" 2>&1
if errorlevel 1 goto failed
"%ps%" -NoProfile -STA -ExecutionPolicy Bypass -File "tests\CharacterSmoke.ps1" >> "%report%" 2>&1
if errorlevel 1 goto failed
echo PASS: photography and character regression complete >> "%report%"
type "%report%"
exit /b 0
:failed
type "%report%"
exit /b 1
