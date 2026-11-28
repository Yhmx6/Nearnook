@echo off
setlocal
cd /d "%~dp0"
set "report=%TEMP%\WhaleChat-thinking-check.txt"
set "ps=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
if /i "%~2"=="--build" (
    call Build.cmd > "%report%" 2>&1
    if errorlevel 1 goto failed
)
set "live="
if /i "%~1"=="--live" set "live=-Live"
"%ps%" -NoProfile -STA -ExecutionPolicy Bypass -File "tests\ThinkingStream.ps1" %live% > "%report%" 2>&1
if errorlevel 1 goto failed
"%ps%" -NoProfile -STA -ExecutionPolicy Bypass -File "tests\VisionConfig.ps1" >> "%report%" 2>&1
if errorlevel 1 goto failed
echo PASS: thinking and configuration checks complete >> "%report%"
type "%report%"
exit /b 0
:failed
type "%report%"
exit /b 1
