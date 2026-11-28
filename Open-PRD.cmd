@echo off
cd /d "%~dp0"
where node.exe >nul 2>nul
if errorlevel 1 (
  start "" "%~dp0WhaleChat-PRD.html"
  exit /b
)
node.exe "%~dp0prd-server.cjs"
