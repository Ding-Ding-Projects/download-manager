@echo off
setlocal EnableExtensions
cd /d "%~dp0"
if /I "%SILENT%"=="1" (set "SILENT=1") else set "SILENT=0"
if /I "%RUN_AFTER_BUILD%"=="1" (set "RUN_AFTER_BUILD=1") else set "RUN_AFTER_BUILD=0"
for %%A in (%*) do (
  if /I "%%~A"=="/s" set "SILENT=1"
  if /I "%%~A"=="--silent" set "SILENT=1"
  if /I "%%~A"=="--run" set "RUN_AFTER_BUILD=1"
  if /I "%%~A"=="/run" set "RUN_AFTER_BUILD=1"
)
echo [1/3] Acquiring the pinned .NET 10 SDK when needed...
call "%~dp0download-dependencies.bat"
if errorlevel 1 exit /b 1

set "ARTIFACTS=%~dp0packaging\artifacts"
set "PUBLISH=%ARTIFACTS%\publish"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "DOTNET_NOLOGO=1"
echo [2/3] Restoring the solution and pinned Squirrel.Windows package...
dotnet restore "%~dp0DownloadManager.sln" --packages "%ARTIFACTS%\nuget-cache"
if errorlevel 1 exit /b 1
dotnet restore "%~dp0packaging\Squirrel.Tools.csproj" --packages "%ARTIFACTS%\nuget-cache"
if errorlevel 1 exit /b 1

echo [3/3] Publishing the Windows application and native messaging host...
dotnet publish "%~dp0src\DownloadManager.App\DownloadManager.App.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -o "%PUBLISH%"
if errorlevel 1 exit /b 1
dotnet publish "%~dp0src\DownloadManager.NativeHost\DownloadManager.NativeHost.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o "%PUBLISH%\native-host"
if errorlevel 1 exit /b 1
if not exist "%PUBLISH%\DownloadManager.App.exe" (
  echo [build] The WPF executable was not produced at "%PUBLISH%\DownloadManager.App.exe".
  exit /b 1
)
if /I "%RUN_AFTER_BUILD%"=="1" (
  start "Download Manager" "%PUBLISH%\DownloadManager.App.exe"
  exit /b 0
)
if /I "%SILENT%"=="1" exit /b 0
choice /M "Build succeeded. Run Download Manager now"
if errorlevel 2 exit /b 0
start "Download Manager" "%PUBLISH%\DownloadManager.App.exe"
exit /b 0
