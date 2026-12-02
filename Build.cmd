@echo off
setlocal
cd /d "%~dp0"
set "WHALECHAT_DOTNET=dotnet"
if exist "%USERPROFILE%\.dotnet\dotnet.exe" (
 set "DOTNET_ROOT=%USERPROFILE%\.dotnet"
 set "WHALECHAT_DOTNET=%USERPROFILE%\.dotnet\dotnet.exe"
)
if not exist build mkdir build
if /i "%~1"=="--fixture-keys" goto fixture
"%WHALECHAT_DOTNET%" build WhaleChat.csproj -c Release --nologo
if errorlevel 1 exit /b 1
"%WHALECHAT_DOTNET%" build tools\PowerShellTests\PowerShellTests.csproj -c Release --nologo
if errorlevel 1 exit /b 1
copy /b /y "tools\PowerShellTests\bin\Release\net48\WhaleChat.PowerShell.dll" "build\WhaleChat.PowerShell.dll" >nul
if errorlevel 1 exit /b 1
set "release=bin\Release\net8.0-windows"
set "target=%~dp0WhaleChat.exe"
if not "%~1"=="" set "target=%~f1"
for %%f in ("%target%") do set "targetDir=%%~dpf"
if not exist "%targetDir%." mkdir "%targetDir%."
for %%f in (WhaleChat.dll WhaleChat.deps.json WhaleChat.runtimeconfig.json Microsoft.Web.WebView2.Core.dll Microsoft.Web.WebView2.Wpf.dll) do (
 copy /b /y "%release%\%%f" "%targetDir%%%f" >nul || exit /b 1
)
if /i not "%targetDir%"=="%~dp0" (
 rem Copy both shipped WebView frontends, including the v25 font files.
 for %%d in (design vendor tools) do (
  robocopy "%release%\%%d" "%targetDir%%%d" /e /njh /njs /ndl /nfl /np >nul
  if errorlevel 8 exit /b 1
 )
 copy /b /y "%release%\Setup-Qwen.cmd" "%targetDir%Setup-Qwen.cmd" >nul || exit /b 1
)
copy /b /y "%release%\WhaleChat.exe" "%target%" >nul || exit /b 1
if /i not "%target%"=="%targetDir%Nearnook.exe" (
 copy /b /y "%release%\WhaleChat.exe" "%targetDir%Nearnook.exe" >nul || exit /b 1
)
if /i "%targetDir%"=="%~dp0" if /i not "%target%"=="%~dp0WhaleChat.exe" (
 copy /b /y "%release%\WhaleChat.exe" "%~dp0WhaleChat.exe" >nul || exit /b 1
)
exit /b 0
:fixture
"%WHALECHAT_DOTNET%" build tools\PowerShellTests\PowerShellTests.csproj -c Release -p:FixtureKeys=true --nologo
if errorlevel 1 exit /b 1
copy /b /y "tools\PowerShellTests\bin\Release\net48\WhaleChat.Fixture.dll" "build\WhaleChat.Fixture.dll" >nul
exit /b %errorlevel%
