@echo off
setlocal
cd /d "%~dp0"
set "report=%TEMP%\WhaleChat-Qwen-last-test.txt"
echo Running the local memory retrieval checks...
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0tests\LiveQwen.ps1" > "%report%" 2>&1
set "result=%errorlevel%"
type "%report%"
echo.
echo Report: "%report%"
if not "%result%"=="0" echo One or more checks failed.
pause
exit /b %result%
