@echo off
rem Keep CRLF: CMD can skip CALL and GOTO labels across 512-byte boundaries with LF.
setlocal EnableExtensions DisableDelayedExpansion

set "ARTIFACT_ROOT="
for /f "usebackq delims=" %%I in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\resolve-windows-dev-artifact-root.ps1" -RepoSourceRoot "%~dp0." -Route debug-windows -Ensure`) do if not defined ARTIFACT_ROOT set "ARTIFACT_ROOT=%%I"
if not defined ARTIFACT_ROOT goto :artifact_root_resolution_failed
set "SIDECAR_TARGET_DIR=%ARTIFACT_ROOT%\bin\TurnInlay.DebugHost\debug"
set "DEBUGHOST_EXE=%SIDECAR_TARGET_DIR%\TurnInlay.DebugHost.exe"
set "DEFAULT_WORKSPACE=%USERPROFILE%"
if not defined DEFAULT_WORKSPACE if defined HOMEDRIVE if defined HOMEPATH set "DEFAULT_WORKSPACE=%HOMEDRIVE%%HOMEPATH%"
if not defined DEFAULT_WORKSPACE goto :workspace_resolution_failed

pushd "%~dp0" >nul
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" goto :repo_root_pushd_failed
set "REPO_ROOT=%CD%"
if not exist "%REPO_ROOT%\TurnInlay.sln" goto :repo_root_validation_failed

if exist "%ARTIFACT_ROOT%\" goto :artifact_root_ready
if exist "%ARTIFACT_ROOT%" goto :artifact_root_not_directory
mkdir "%ARTIFACT_ROOT%" >nul 2>nul
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" goto :artifact_root_creation_failed
if not exist "%ARTIFACT_ROOT%\" goto :artifact_root_creation_validation_failed

:artifact_root_ready

if defined TURNINLAY_MANAGED_WSL_BUILD_DISTRO call :validate_managed_wsl_distro
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" goto :finish

echo Preparing the development sidecar and managed WSL package asset...
dotnet run --project "tools\TurnInlay.SidecarEnsure\TurnInlay.SidecarEnsure.csproj" --artifacts-path "%ARTIFACT_ROOT%" -- --target-dir "%SIDECAR_TARGET_DIR%\." --configuration "Debug" --repo-root "%REPO_ROOT%" --include-managed-wsl-package
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" goto :sidecar_setup_failed

set "TurnInlayEnsureDevSidecar=false"

echo Building DebugHost...
dotnet build "samples\TurnInlay.DebugHost\TurnInlay.DebugHost.csproj" --artifacts-path "%ARTIFACT_ROOT%" --configuration "Debug" -p:TurnInlayEnsureDevSidecar=false -p:TurnInlayPackageManagedWslSidecar=true
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" goto :debughost_build_failed

if not exist "%DEBUGHOST_EXE%" goto :debughost_executable_validation_failed

echo Launching DebugHost with diagnostics on http://127.0.0.1:51234/debug/health
start "TurnInlay.DebugHost" /wait "%DEBUGHOST_EXE%" --workspace "%DEFAULT_WORKSPACE%" --diagnostics-http true --diagnostics-port 51234 --diagnostics-token local-debug %*
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" goto :debughost_launch_failed
goto :finish

:artifact_root_resolution_failed
echo Failed to resolve a checkout-scoped Windows artifact root. 1>&2
exit /b 1

:workspace_resolution_failed
echo Failed to resolve the Windows user home directory for the default DebugHost workspace. Pass --workspace explicitly. 1>&2
exit /b 1

:repo_root_pushd_failed
echo Failed to map and enter repo root: %~dp0 1>&2
exit /b %EXIT_CODE%

:repo_root_validation_failed
set "EXIT_CODE=1"
echo Launcher did not enter the repository root: %REPO_ROOT% 1>&2
goto :finish

:artifact_root_creation_failed
echo Failed to create artifact root: %ARTIFACT_ROOT% 1>&2
goto :finish

:artifact_root_not_directory
set "EXIT_CODE=1"
echo Artifact root exists but is not a directory: %ARTIFACT_ROOT% 1>&2
goto :finish

:artifact_root_creation_validation_failed
set "EXIT_CODE=1"
echo Artifact root creation did not produce a directory: %ARTIFACT_ROOT% 1>&2
goto :finish

:sidecar_setup_failed
echo Development sidecar setup failed with exit code %EXIT_CODE%. 1>&2
goto :finish

:debughost_build_failed
echo DebugHost build failed with exit code %EXIT_CODE%. 1>&2
goto :finish

:debughost_executable_validation_failed
set "EXIT_CODE=1"
echo DebugHost executable was not found: %DEBUGHOST_EXE% 1>&2
goto :finish

:debughost_launch_failed
echo DebugHost exited with code %EXIT_CODE%. 1>&2

:finish
popd >nul
exit /b %EXIT_CODE%

:validate_managed_wsl_distro
powershell -NoProfile -ExecutionPolicy Bypass -Command "$name=$env:TURNINLAY_MANAGED_WSL_BUILD_DISTRO; if ($name -ceq 'Ubuntu' -or $name -cmatch '\AUbuntu-[A-Za-z0-9._-]+\z') { exit 0 }; [Console]::Error.WriteLine('TURNINLAY_MANAGED_WSL_BUILD_DISTRO must be Ubuntu or Ubuntu-* with only ASCII letters, digits, dot, underscore, or hyphen.'); exit 1"
exit /b %ERRORLEVEL%
