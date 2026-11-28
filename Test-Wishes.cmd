@echo off
setlocal
cd /d "%~dp0"
set "report=%TEMP%\WhaleChat-wishes-check.txt"
set "ps=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
if /i "%~1"=="--build" (
    call Build.cmd > "%report%" 2>&1
    if errorlevel 1 goto failed
)
"%ps%" -NoProfile -STA -ExecutionPolicy Bypass -File "tests\WishCases.ps1" > "%report%" 2>&1
if errorlevel 1 goto failed
for %%T in (CharacterSmoke PhotoTasteCases ThinkingStream ModelSmoke) do (
    "%ps%" -NoProfile -STA -ExecutionPolicy Bypass -File "tests\%%T.ps1" >> "%report%" 2>&1
    if errorlevel 1 goto failed
)
echo PASS: wishes and existing regressions complete >> "%report%"
type "%report%"
exit /b 0
:failed
type "%report%"
exit /b 1
