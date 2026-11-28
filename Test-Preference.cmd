@echo off
setlocal
cd /d "%~dp0"
set "ps=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
set "report=%TEMP%\WhaleChat-preference-last-test.txt"
if /i "%~2"=="--build" (
    if not exist "%~dp0build" mkdir "%~dp0build"
    set "WHALECHAT_TEST_EXE=%~dp0build\WhaleChat.exe"
    call Build.cmd "%~dp0build\WhaleChat.exe" > "%report%" 2>&1
    if errorlevel 1 goto failed
)
"%ps%" -NoProfile -STA -ExecutionPolicy Bypass -File "tests\PreferenceConversation.ps1" > "%report%" 2>&1
if errorlevel 1 goto failed
if /i "%~1"=="--live" (
    "%ps%" -NoProfile -STA -ExecutionPolicy Bypass -File "tests\PreferenceConversation.ps1" -Live >> "%report%" 2>&1
    if errorlevel 1 goto failed
)
type "%report%"
echo Report: "%report%"
exit /b 0
:failed
type "%report%"
echo Report: "%report%"
exit /b 1
