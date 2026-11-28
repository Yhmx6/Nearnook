@echo off
setlocal
cd /d "%~dp0"
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\Setup-Qwen.ps1" %*
if errorlevel 1 goto failed
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0tests\LiveQwen.ps1"
if errorlevel 1 goto failed
echo Local memory retrieval is ready.
pause
exit /b 0
:failed
echo Setup or live model check failed. See the message above.
pause
exit /b 1
