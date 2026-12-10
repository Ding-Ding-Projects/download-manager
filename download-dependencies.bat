@echo off
setlocal EnableExtensions
set "ROOT=%~dp0"
for /f "usebackq delims=" %%R in (`powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%ROOT%packaging\download-dependencies.ps1"`) do set "DOTNET_ROOT=%%R"
if errorlevel 1 (
  echo [dependency] .NET SDK 10.0.404 could not be acquired from Microsoft's official distribution.
  exit /b 1
)
if not defined DOTNET_ROOT (
  echo [dependency] The bootstrap did not return a .NET SDK path.
  exit /b 1
)
set "PATH=%DOTNET_ROOT%;%PATH%"
where dotnet.exe >nul 2>nul
if errorlevel 1 (
  echo [dependency] dotnet.exe is still unavailable after bootstrap at "%DOTNET_ROOT%".
  exit /b 1
)
dotnet --version
if errorlevel 1 exit /b 1
exit /b 0
