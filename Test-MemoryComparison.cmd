@echo off
setlocal
cd /d "%~dp0"
if not exist build mkdir build
call Build.cmd "build\WhaleChat.MemoryCheck.exe"
if errorlevel 1 goto build_failed
echo Build complete. Starting memory comparison...
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0tests\MemoryComparison.ps1" -AssemblyPath "%~dp0build\WhaleChat.MemoryCheck.exe"
if errorlevel 1 goto benchmark_failed
echo Starting independent memory cases...
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0tests\MemoryComparison.ps1" -AssemblyPath "%~dp0build\WhaleChat.MemoryCheck.exe" -Holdout
if errorlevel 1 goto benchmark_failed
echo Comparing replies from the isolated desktop session...
powershell.exe -NoProfile -STA -ExecutionPolicy RemoteSigned -File "%~dp0tests\DesktopMemoryTurns.ps1" -AssemblyPath "%~dp0build\WhaleChat.MemoryCheck.exe"
if errorlevel 1 goto benchmark_failed
pause
exit /b 0
:build_failed
echo Test executable build failed.
pause
exit /b 1
:benchmark_failed
echo Build succeeded. The memory comparison did not finish. See the PowerShell error above.
pause
exit /b 1
