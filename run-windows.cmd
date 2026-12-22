@echo off
rem Keep CRLF: CMD can skip CALL and GOTO labels across 512-byte boundaries with LF.
setlocal EnableExtensions DisableDelayedExpansion

set "ARTIFACT_ROOT="
for /f "usebackq delims=" %%I in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\resolve-windows-dev-artifact-root.ps1" -RepoSourceRoot "%~dp0." -Route run-windows -Ensure`) do if not defined ARTIFACT_ROOT set "ARTIFACT_ROOT=%%I"
if not defined ARTIFACT_ROOT goto :artifact_root_resolution_failed
set "DIAGNOSTIC_TIMESTAMP="
for /f %%I in ('powershell -NoProfile -Command "Get-Date -Format yyyyMMdd-HHmmss-fff"') do set "DIAGNOSTIC_TIMESTAMP=%%I"
if not defined DIAGNOSTIC_TIMESTAMP set "DIAGNOSTIC_TIMESTAMP=timestamp-unavailable-%RANDOM%-%RANDOM%-%RANDOM%-%RANDOM%"
set "LAUNCHER_DIAGNOSTIC_ROOT=%ARTIFACT_ROOT%\diagnostics\%DIAGNOSTIC_TIMESTAMP%"
set "LAUNCHER_TEXT_LOG=%LAUNCHER_DIAGNOSTIC_ROOT%\launcher.log"
set "SENSITIVE_DIAGNOSTICS="
if defined TURNINLAY_ENABLE_SENSITIVE_BUILD_DIAGNOSTICS set "SENSITIVE_DIAGNOSTICS=1"
set "MSBUILDLOGALLENVIRONMENTVARIABLES="

if exist "%LAUNCHER_DIAGNOSTIC_ROOT%" goto :launcher_directory_collision
mkdir "%LAUNCHER_DIAGNOSTIC_ROOT%" >nul 2>nul
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" goto :launcher_directory_failed
> "%LAUNCHER_TEXT_LOG%" echo run-windows launcher diagnostics started.
>> "%LAUNCHER_TEXT_LOG%" echo Diagnostics directory: %LAUNCHER_DIAGNOSTIC_ROOT%
echo Launcher diagnostics: %LAUNCHER_DIAGNOSTIC_ROOT%
echo   Launcher text log: %LAUNCHER_TEXT_LOG%

set "SIDECAR_TARGET_DIR=%ARTIFACT_ROOT%\bin\TurnInlay.ZellijSampleHost\debug"
set "ZELLIJ_EXE=%SIDECAR_TARGET_DIR%\TurnInlay.ZellijSampleHost.exe"
set "LAUNCHER_HELPER_EXE=%SIDECAR_TARGET_DIR%\TurnInlay.SidecarLauncher.exe"
rem Provider setup needs only its own target, not the other sidecar or the desktop app.
set "STAGE_WINDOWS=true"
set "STAGE_WSL=true"
if /i "%~1"=="--stage-windows" set "STAGE_WSL=false"
if /i "%~1"=="--stage-wsl" set "STAGE_WINDOWS=false"
set "DEFAULT_WORKSPACE=%USERPROFILE%"
if not defined DEFAULT_WORKSPACE if defined HOMEDRIVE if defined HOMEPATH set "DEFAULT_WORKSPACE=%HOMEDRIVE%%HOMEPATH%"
if not defined DEFAULT_WORKSPACE goto :workspace_resolution_failed

pushd "%~dp0" >nul
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" goto :repo_root_pushd_failed
set "REPO_ROOT=%CD%"
if not exist "%REPO_ROOT%\TurnInlay.sln" goto :repo_root_validation_failed

if defined SENSITIVE_DIAGNOSTICS call :enable_sensitive_diagnostics
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" goto :finish

if defined TURNINLAY_MANAGED_WSL_BUILD_DISTRO call :validate_managed_wsl_distro
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" goto :managed_wsl_distro_validation_failed

>> "%LAUNCHER_TEXT_LOG%" echo START stage=samplehost-build
echo Building Zellij SampleHost: Windows development sidecar=%STAGE_WINDOWS%, managed WSL package asset=%STAGE_WSL%...
call :run_samplehost_build
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" goto :samplehost_build_failed
>> "%LAUNCHER_TEXT_LOG%" echo PASSED stage=samplehost-build

>> "%LAUNCHER_TEXT_LOG%" echo START stage=launcher-publish
echo Publishing the sidecar launcher into the source-dev artifact directory...
call :run_launcher_publish
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" goto :launcher_publish_failed
>> "%LAUNCHER_TEXT_LOG%" echo PASSED stage=launcher-publish

if not exist "%ZELLIJ_EXE%" goto :samplehost_executable_validation_failed
call :require_launcher_file "TurnInlay.SidecarLauncher.exe"
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" goto :finish
call :require_launcher_file "TurnInlay.SidecarLauncher.dll"
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" goto :finish
call :require_launcher_file "TurnInlay.SidecarLauncher.deps.json"
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" goto :finish
call :require_launcher_file "TurnInlay.SidecarLauncher.runtimeconfig.json"
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" goto :finish

if "%STAGE_WINDOWS%"=="false" goto :finish
if "%STAGE_WSL%"=="false" goto :finish

>> "%LAUNCHER_TEXT_LOG%" echo START stage=samplehost-launch
if "%~1"=="" goto :launch_default_workspace
start "TurnInlay.ZellijSampleHost" /wait "%ZELLIJ_EXE%" %*
goto :capture_launch_exit

:launch_default_workspace
start "TurnInlay.ZellijSampleHost" /wait "%ZELLIJ_EXE%" --workspace "%DEFAULT_WORKSPACE%"

:capture_launch_exit
set "EXIT_CODE=%ERRORLEVEL%"
if not "%EXIT_CODE%"=="0" goto :samplehost_launch_failed
>> "%LAUNCHER_TEXT_LOG%" echo PASSED stage=samplehost-launch
goto :finish

:artifact_root_resolution_failed
echo Failed to resolve a checkout-scoped Windows artifact root. 1>&2
exit /b 1

:launcher_directory_failed
echo Failed to create launcher diagnostic directory: %LAUNCHER_DIAGNOSTIC_ROOT% 1>&2
echo Launcher diagnostics: %LAUNCHER_DIAGNOSTIC_ROOT% 1>&2
exit /b %EXIT_CODE%

:launcher_directory_collision
set "EXIT_CODE=1"
echo Refusing to reuse an existing launcher diagnostic directory: %LAUNCHER_DIAGNOSTIC_ROOT% 1>&2
echo Launcher diagnostics: %LAUNCHER_DIAGNOSTIC_ROOT% 1>&2
exit /b %EXIT_CODE%

:workspace_resolution_failed
>> "%LAUNCHER_TEXT_LOG%" echo FAILED stage=workspace-resolution exitCode=1
echo Failed to resolve the Windows user home directory for the default workspace. Pass --workspace explicitly. 1>&2
call :print_launcher_diagnostics
exit /b 1

:repo_root_pushd_failed
>> "%LAUNCHER_TEXT_LOG%" echo FAILED stage=repo-root-pushd exitCode=%EXIT_CODE%
echo Failed to map and enter repo root: %~dp0 1>&2
call :print_launcher_diagnostics
exit /b %EXIT_CODE%

:repo_root_validation_failed
set "EXIT_CODE=1"
>> "%LAUNCHER_TEXT_LOG%" echo FAILED stage=repo-root-validation exitCode=%EXIT_CODE%
echo Launcher did not enter the repository root: %REPO_ROOT% 1>&2
call :print_launcher_diagnostics
goto :finish

:managed_wsl_distro_validation_failed
>> "%LAUNCHER_TEXT_LOG%" echo FAILED stage=managed-wsl-distro-validation exitCode=%EXIT_CODE%
call :print_launcher_diagnostics
goto :finish

:samplehost_build_failed
>> "%LAUNCHER_TEXT_LOG%" echo FAILED stage=samplehost-build exitCode=%EXIT_CODE%
echo Zellij SampleHost build failed with exit code %EXIT_CODE%. 1>&2
call :print_launcher_diagnostics
if defined SENSITIVE_DIAGNOSTICS call :print_build_sensitive_diagnostics
goto :finish

:launcher_publish_failed
>> "%LAUNCHER_TEXT_LOG%" echo FAILED stage=launcher-publish exitCode=%EXIT_CODE%
echo Sidecar launcher publish failed with exit code %EXIT_CODE%. 1>&2
call :print_launcher_diagnostics
if defined SENSITIVE_DIAGNOSTICS call :print_build_sensitive_diagnostics
if defined SENSITIVE_DIAGNOSTICS call :print_publish_sensitive_diagnostics
goto :finish

:samplehost_executable_validation_failed
set "EXIT_CODE=1"
>> "%LAUNCHER_TEXT_LOG%" echo FAILED stage=samplehost-executable-validation exitCode=%EXIT_CODE%
echo Zellij SampleHost executable was not found: %ZELLIJ_EXE% 1>&2
call :print_launcher_diagnostics
if defined SENSITIVE_DIAGNOSTICS call :print_build_sensitive_diagnostics
if defined SENSITIVE_DIAGNOSTICS call :print_publish_sensitive_diagnostics
goto :finish

:samplehost_launch_failed
>> "%LAUNCHER_TEXT_LOG%" echo FAILED stage=samplehost-launch exitCode=%EXIT_CODE%
echo Zellij SampleHost exited with code %EXIT_CODE%. 1>&2
call :print_launcher_diagnostics
if defined SENSITIVE_DIAGNOSTICS call :print_build_sensitive_diagnostics
if defined SENSITIVE_DIAGNOSTICS call :print_publish_sensitive_diagnostics

:finish
popd >nul
exit /b %EXIT_CODE%

:enable_sensitive_diagnostics
set "SENSITIVE_DIAGNOSTIC_ROOT=%REPO_ROOT%\artifacts\run-windows-sensitive-diagnostics\%DIAGNOSTIC_TIMESTAMP%"
set "BUILD_TEXT_LOG=%SENSITIVE_DIAGNOSTIC_ROOT%\samplehost-build.log"
set "BUILD_BIN_LOG=%SENSITIVE_DIAGNOSTIC_ROOT%\samplehost-build.binlog"
set "PUBLISH_TEXT_LOG=%SENSITIVE_DIAGNOSTIC_ROOT%\launcher-publish.log"
set "PUBLISH_BIN_LOG=%SENSITIVE_DIAGNOSTIC_ROOT%\launcher-publish.binlog"
mkdir "%SENSITIVE_DIAGNOSTIC_ROOT%" >nul 2>nul
set "SENSITIVE_DIAGNOSTIC_EXIT=%ERRORLEVEL%"
if not "%SENSITIVE_DIAGNOSTIC_EXIT%"=="0" echo Failed to create sensitive diagnostic directory under the repo's ignored artifacts directory. 1>&2
if not "%SENSITIVE_DIAGNOSTIC_EXIT%"=="0" exit /b %SENSITIVE_DIAGNOSTIC_EXIT%
echo WARNING: Sensitive MSBuild diagnostics are enabled by TURNINLAY_ENABLE_SENSITIVE_BUILD_DIAGNOSTICS. 1>&2
echo WARNING: Logs may contain secrets, credentials, environment data, paths, and project details. Retain only as needed, review for secrets before sharing, and delete securely when no longer needed. 1>&2
echo Sensitive diagnostics: %SENSITIVE_DIAGNOSTIC_ROOT% 1>&2
>> "%LAUNCHER_TEXT_LOG%" echo WARNING sensitive MSBuild diagnostics explicitly enabled under ignored repo artifacts.
exit /b 0

:validate_managed_wsl_distro
powershell -NoProfile -ExecutionPolicy Bypass -Command "$name=$env:TURNINLAY_MANAGED_WSL_BUILD_DISTRO; if ($name -ceq 'Ubuntu' -or $name -cmatch '\AUbuntu-[A-Za-z0-9._-]+\z') { exit 0 }; [Console]::Error.WriteLine('TURNINLAY_MANAGED_WSL_BUILD_DISTRO must be Ubuntu or Ubuntu-* with only ASCII letters, digits, dot, underscore, or hyphen.'); exit 1"
exit /b %ERRORLEVEL%

:run_samplehost_build
if defined SENSITIVE_DIAGNOSTICS goto :run_samplehost_build_sensitive
dotnet build "samples\TurnInlay.ZellijSampleHost\TurnInlay.ZellijSampleHost.csproj" --artifacts-path "%ARTIFACT_ROOT%" --configuration "Debug" -p:TurnInlayEnsureDevSidecar=%STAGE_WINDOWS% -p:TurnInlayPackageManagedWslSidecar=%STAGE_WSL% --tl:off
exit /b %ERRORLEVEL%

:run_samplehost_build_sensitive
dotnet build "samples\TurnInlay.ZellijSampleHost\TurnInlay.ZellijSampleHost.csproj" --artifacts-path "%ARTIFACT_ROOT%" --configuration "Debug" -p:TurnInlayEnsureDevSidecar=%STAGE_WINDOWS% -p:TurnInlayPackageManagedWslSidecar=%STAGE_WSL% --tl:off "-flp:LogFile=%BUILD_TEXT_LOG%;Verbosity=detailed" "-bl:LogFile=%BUILD_BIN_LOG%;ProjectImports=None"
exit /b %ERRORLEVEL%

:run_launcher_publish
if defined SENSITIVE_DIAGNOSTICS goto :run_launcher_publish_sensitive
dotnet publish "tools\TurnInlay.SidecarLauncher\TurnInlay.SidecarLauncher.csproj" --artifacts-path "%ARTIFACT_ROOT%" --configuration "Debug" -r win-x64 --self-contained false -p:DebugType=none -p:DebugSymbols=false -p:EmbedUntrackedSources=false -p:EnableSourceLink=false -p:PublishRepositoryUrl=false -o "%SIDECAR_TARGET_DIR%" --tl:off
exit /b %ERRORLEVEL%

:run_launcher_publish_sensitive
dotnet publish "tools\TurnInlay.SidecarLauncher\TurnInlay.SidecarLauncher.csproj" --artifacts-path "%ARTIFACT_ROOT%" --configuration "Debug" -r win-x64 --self-contained false -p:DebugType=none -p:DebugSymbols=false -p:EmbedUntrackedSources=false -p:EnableSourceLink=false -p:PublishRepositoryUrl=false -o "%SIDECAR_TARGET_DIR%" --tl:off "-flp:LogFile=%PUBLISH_TEXT_LOG%;Verbosity=detailed" "-bl:LogFile=%PUBLISH_BIN_LOG%;ProjectImports=None"
exit /b %ERRORLEVEL%

:require_launcher_file
if exist "%SIDECAR_TARGET_DIR%\%~1" exit /b 0
>> "%LAUNCHER_TEXT_LOG%" echo FAILED stage=launcher-helper-validation exitCode=1
echo Sidecar launcher publish did not stage required file: %SIDECAR_TARGET_DIR%\%~1 1>&2
call :print_launcher_diagnostics
if defined SENSITIVE_DIAGNOSTICS call :print_build_sensitive_diagnostics
if defined SENSITIVE_DIAGNOSTICS call :print_publish_sensitive_diagnostics
exit /b 1

:print_launcher_diagnostics
echo Launcher diagnostics: %LAUNCHER_DIAGNOSTIC_ROOT% 1>&2
echo   Launcher text log: %LAUNCHER_TEXT_LOG% 1>&2
exit /b 0

:print_build_sensitive_diagnostics
echo   Sensitive build text log: %BUILD_TEXT_LOG% 1>&2
echo   Sensitive build binary log: %BUILD_BIN_LOG% 1>&2
exit /b 0

:print_publish_sensitive_diagnostics
echo   Sensitive publish text log: %PUBLISH_TEXT_LOG% 1>&2
echo   Sensitive publish binary log: %PUBLISH_BIN_LOG% 1>&2
exit /b 0
