@echo off
setlocal EnableExtensions
cd /d "%~dp0"
if /I "%SILENT%"=="1" (set "SILENT=1") else set "SILENT=0"
set "NO_PUBLISH=0"
for /f "delims=" %%T in ('powershell.exe -NoProfile -Command "(Get-Date).ToUniversalTime().ToString('o')"') do set "BUILD_STARTED_UTC=%%T"
for /f "tokens=1-3 delims=." %%A in ('powershell.exe -NoProfile -File "%~dp0packaging\get-version.ps1"') do (
  set "UTC_DATE=%%A"
  set "UTC_MILLISECONDS=%%B"
  set "PACKAGE_BUILD=%%C"
)
for %%A in (%*) do (
  if /I "%%~A"=="/s" set "SILENT=1"
  if /I "%%~A"=="--silent" set "SILENT=1"
  if /I "%%~A"=="/no-publish" set "NO_PUBLISH=1"
  if /I "%%~A"=="--no-publish" set "NO_PUBLISH=1"
)
call "%~dp0build.bat" /s
if errorlevel 1 exit /b 1
call "%~dp0download-dependencies.bat"
if errorlevel 1 exit /b 1

set "ARTIFACTS=%~dp0packaging\artifacts"
set "PUBLISH=%ARTIFACTS%\publish"
set "RELEASES=%ARTIFACTS%\squirrel"
set "VERSION=%DOWNLOAD_MANAGER_VERSION%"
if not defined VERSION set "VERSION=1.0.%UTC_DATE%.%UTC_MILLISECONDS%"
set "PACKAGE_VERSION=%DOWNLOAD_MANAGER_PACKAGE_VERSION%"
if not defined PACKAGE_VERSION set "PACKAGE_VERSION=1.0.%PACKAGE_BUILD%"
echo [1/4] Preparing Squirrel.Windows package %PACKAGE_VERSION% for release %VERSION%...
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0packaging\validate-package-version.ps1" -Version "%PACKAGE_VERSION%"
if errorlevel 1 exit /b 1
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0packaging\stage-installer.ps1" -Root "%~dp0." -Artifacts "%ARTIFACTS%"
if errorlevel 1 exit /b 1

dotnet restore "%~dp0packaging\DownloadManager.Package.csproj" --packages "%ARTIFACTS%\nuget-cache"
if errorlevel 1 exit /b 1
dotnet pack "%~dp0packaging\DownloadManager.Package.csproj" -c Release --no-restore -p:PackageVersion=%PACKAGE_VERSION% -p:PackagePayload="%ARTIFACTS%\installer-stage" -p:PackageOutputPath="%ARTIFACTS%\nuget"
if errorlevel 1 exit /b 1
if not exist "%ARTIFACTS%\nuget-cache\squirrel.windows\2.0.1\tools\Squirrel.exe" (
  echo [installer] Squirrel.Windows 2.0.1 was not restored to the project-local NuGet package cache.
  exit /b 1
)
set "SQUIRREL=%ARTIFACTS%\nuget-cache\squirrel.windows\2.0.1\tools\Squirrel.exe"
echo [2/4] Creating Setup.exe, RELEASES, and complete NuGet packages with Squirrel.Windows...
set "SQUIRREL_LOG=%ARTIFACTS%\releasify.log"
"%SQUIRREL%" --releasify="%ARTIFACTS%\nuget\DownloadManager.%PACKAGE_VERSION%.nupkg" --releaseDir="%RELEASES%" --no-msi > "%SQUIRREL_LOG%" 2>&1
set "SQUIRREL_EXIT=%ERRORLEVEL%"
if exist "%SQUIRREL_LOG%" type "%SQUIRREL_LOG%"
if not "%SQUIRREL_EXIT%"=="0" (
  echo [installer] Squirrel.Windows exited with code %SQUIRREL_EXIT%. See "%SQUIRREL_LOG%" for captured output.
  exit /b %SQUIRREL_EXIT%
)
if not exist "%RELEASES%\Setup.exe" exit /b 1
if not exist "%RELEASES%\RELEASES" exit /b 1
for %%F in ("%RELEASES%\*.nupkg") do if not exist "%%~fF" exit /b 1

if /I "%NO_PUBLISH%"=="1" (
  echo [installer] Local Squirrel.Windows package is ready. Publication was explicitly skipped by --no-publish.
  exit /b 0
)
echo [3/4] Requiring a clean, already-published source revision before release...
set "DOWNLOAD_MANAGER_VERSION=%VERSION%"
set "RELEASE_ASSET_DIR=%RELEASES%"
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0packaging\publish-local-release.ps1"
if errorlevel 1 exit /b 1
echo [4/4] Local normal release readback completed.
exit /b 0
