@echo off
setlocal EnableExtensions EnableDelayedExpansion

set "ARTIFACT_BASE=%TEMP%"
if not defined ARTIFACT_BASE set "ARTIFACT_BASE=%TMP%"
if not defined ARTIFACT_BASE set "ARTIFACT_BASE=%USERPROFILE%\AppData\Local\Temp"
set "ARTIFACT_ROOT=%ARTIFACT_BASE%\OpenCodeAvalonia\dotnet-artifacts\run-windows"
set "DIAGNOSTIC_TIMESTAMP="
for /f %%I in ('powershell -NoProfile -Command "Get-Date -Format yyyyMMdd-HHmmss-fff"') do set "DIAGNOSTIC_TIMESTAMP=%%I"
if not defined DIAGNOSTIC_TIMESTAMP set "DIAGNOSTIC_TIMESTAMP=timestamp-unavailable"
set "DIAGNOSTIC_ROOT=%ARTIFACT_ROOT%\diagnostics\%DIAGNOSTIC_TIMESTAMP%"
set "LAUNCHER_TEXT_LOG=%DIAGNOSTIC_ROOT%\launcher.log"
set "BUILD_TEXT_LOG=%DIAGNOSTIC_ROOT%\samplehost-build.log"
set "BUILD_BIN_LOG=%DIAGNOSTIC_ROOT%\samplehost-build.binlog"
set "PUBLISH_TEXT_LOG=%DIAGNOSTIC_ROOT%\launcher-publish.log"
set "PUBLISH_BIN_LOG=%DIAGNOSTIC_ROOT%\launcher-publish.binlog"

mkdir "%DIAGNOSTIC_ROOT%" >nul 2>nul
set "EXIT_CODE=!ERRORLEVEL!"
if not "!EXIT_CODE!"=="0" (
    echo Failed to create launcher diagnostic directory: %DIAGNOSTIC_ROOT% 1>&2
    echo Launcher diagnostics: %DIAGNOSTIC_ROOT% 1>&2
    exit /b !EXIT_CODE!
)
> "%LAUNCHER_TEXT_LOG%" echo run-windows launcher diagnostics started.
>> "%LAUNCHER_TEXT_LOG%" echo Diagnostics directory: %DIAGNOSTIC_ROOT%
echo Launcher diagnostics: %DIAGNOSTIC_ROOT%
echo   Launcher text log: %LAUNCHER_TEXT_LOG%

set "SIDECAR_TARGET_DIR=%ARTIFACT_ROOT%\bin\OpenCodeAvalonia.ZellijSampleHost\debug"
set "ZELLIJ_EXE=%SIDECAR_TARGET_DIR%\OpenCodeAvalonia.ZellijSampleHost.exe"
set "LAUNCHER_HELPER_EXE=%SIDECAR_TARGET_DIR%\OpenCodeAvalonia.OpenCodeLauncher.exe"
set "DEFAULT_WORKSPACE=%USERPROFILE%"
if not defined DEFAULT_WORKSPACE if defined HOMEDRIVE if defined HOMEPATH set "DEFAULT_WORKSPACE=%HOMEDRIVE%%HOMEPATH%"
if not defined DEFAULT_WORKSPACE (
    >> "%LAUNCHER_TEXT_LOG%" echo FAILED stage=workspace-resolution exitCode=1
    echo Failed to resolve the Windows user home directory for the default workspace. Pass --workspace explicitly. 1>&2
    echo Launcher diagnostics: %DIAGNOSTIC_ROOT% 1>&2
    echo   Launcher text log: %LAUNCHER_TEXT_LOG% 1>&2
    exit /b 1
)

pushd "%~dp0" >nul
set "EXIT_CODE=!ERRORLEVEL!"
if not "!EXIT_CODE!"=="0" (
    >> "%LAUNCHER_TEXT_LOG%" echo FAILED stage=repo-root-pushd exitCode=!EXIT_CODE!
    echo Failed to map and enter repo root: %~dp0 1>&2
    echo Launcher diagnostics: %DIAGNOSTIC_ROOT% 1>&2
    echo   Launcher text log: %LAUNCHER_TEXT_LOG% 1>&2
    exit /b !EXIT_CODE!
)
set "REPO_ROOT=%CD%"
if not exist "%REPO_ROOT%\OpenCodeAvalonia.sln" (
    >> "%LAUNCHER_TEXT_LOG%" echo FAILED stage=repo-root-validation exitCode=1
    echo Launcher did not enter the OpenCodeAvalonia repo root: %REPO_ROOT% 1>&2
    echo Launcher diagnostics: %DIAGNOSTIC_ROOT% 1>&2
    echo   Launcher text log: %LAUNCHER_TEXT_LOG% 1>&2
    set "EXIT_CODE=1"
    popd >nul
    exit /b !EXIT_CODE!
)

if defined OPENCODE_AVALONIA_MANAGED_WSL_BUILD_DISTRO (
    powershell -NoProfile -ExecutionPolicy Bypass -Command "$name=$env:OPENCODE_AVALONIA_MANAGED_WSL_BUILD_DISTRO; if ($name -ceq 'Ubuntu' -or $name -cmatch '^Ubuntu-[A-Za-z0-9._-]+$') { exit 0 }; [Console]::Error.WriteLine('OPENCODE_AVALONIA_MANAGED_WSL_BUILD_DISTRO must be Ubuntu or Ubuntu-* with only ASCII letters, digits, dot, underscore, or hyphen.'); exit 1"
    set "EXIT_CODE=!ERRORLEVEL!"
    if not "!EXIT_CODE!"=="0" (
        >> "%LAUNCHER_TEXT_LOG%" echo FAILED stage=managed-wsl-distro-validation exitCode=!EXIT_CODE!
        echo Launcher diagnostics: %DIAGNOSTIC_ROOT% 1>&2
        echo   Launcher text log: %LAUNCHER_TEXT_LOG% 1>&2
        popd >nul
        exit /b !EXIT_CODE!
    )
)

>> "%LAUNCHER_TEXT_LOG%" echo START stage=samplehost-build
echo Building Zellij SampleHost with OpenCode dev sidecar and managed WSL package asset...
dotnet build "samples\OpenCodeAvalonia.ZellijSampleHost\OpenCodeAvalonia.ZellijSampleHost.csproj" --artifacts-path "%ARTIFACT_ROOT%" --configuration "Debug" -p:OpenCodeAvaloniaEnsureDevSidecar=true -p:OpenCodeAvaloniaPackageManagedWslSidecar=true --tl:off "-flp:LogFile=%BUILD_TEXT_LOG%;Verbosity=detailed" "-bl:%BUILD_BIN_LOG%"
set "EXIT_CODE=!ERRORLEVEL!"
if not "!EXIT_CODE!"=="0" (
    >> "%LAUNCHER_TEXT_LOG%" echo FAILED stage=samplehost-build exitCode=!EXIT_CODE!
    echo Zellij SampleHost build failed with exit code !EXIT_CODE!. 1>&2
    echo Launcher diagnostics: %DIAGNOSTIC_ROOT% 1>&2
    echo   Launcher text log: %LAUNCHER_TEXT_LOG% 1>&2
    echo   Build text log: %BUILD_TEXT_LOG% 1>&2
    echo   Build binary log: %BUILD_BIN_LOG% 1>&2
    popd >nul
    exit /b !EXIT_CODE!
)
>> "%LAUNCHER_TEXT_LOG%" echo PASSED stage=samplehost-build

>> "%LAUNCHER_TEXT_LOG%" echo START stage=launcher-publish
echo Publishing OpenCode launcher helper into source-dev artifact directory...
dotnet publish "tools\OpenCodeAvalonia.OpenCodeLauncher\OpenCodeAvalonia.OpenCodeLauncher.csproj" --artifacts-path "%ARTIFACT_ROOT%" --configuration "Debug" -r win-x64 --self-contained false -p:DebugType=none -p:DebugSymbols=false -p:EmbedUntrackedSources=false -p:EnableSourceLink=false -p:PublishRepositoryUrl=false -o "%SIDECAR_TARGET_DIR%" --tl:off "-flp:LogFile=%PUBLISH_TEXT_LOG%;Verbosity=detailed" "-bl:%PUBLISH_BIN_LOG%"
set "EXIT_CODE=!ERRORLEVEL!"
if not "!EXIT_CODE!"=="0" (
    >> "%LAUNCHER_TEXT_LOG%" echo FAILED stage=launcher-publish exitCode=!EXIT_CODE!
    echo OpenCode launcher helper publish failed with exit code !EXIT_CODE!. 1>&2
    echo Launcher diagnostics: %DIAGNOSTIC_ROOT% 1>&2
    echo   Launcher text log: %LAUNCHER_TEXT_LOG% 1>&2
    echo   Build text log: %BUILD_TEXT_LOG% 1>&2
    echo   Build binary log: %BUILD_BIN_LOG% 1>&2
    echo   Publish text log: %PUBLISH_TEXT_LOG% 1>&2
    echo   Publish binary log: %PUBLISH_BIN_LOG% 1>&2
    popd >nul
    exit /b !EXIT_CODE!
)
>> "%LAUNCHER_TEXT_LOG%" echo PASSED stage=launcher-publish

if not exist "%ZELLIJ_EXE%" (
    >> "%LAUNCHER_TEXT_LOG%" echo FAILED stage=samplehost-executable-validation exitCode=1
    echo Zellij SampleHost executable was not found: %ZELLIJ_EXE% 1>&2
    echo Launcher diagnostics: %DIAGNOSTIC_ROOT% 1>&2
    echo   Launcher text log: %LAUNCHER_TEXT_LOG% 1>&2
    echo   Build text log: %BUILD_TEXT_LOG% 1>&2
    echo   Build binary log: %BUILD_BIN_LOG% 1>&2
    echo   Publish text log: %PUBLISH_TEXT_LOG% 1>&2
    echo   Publish binary log: %PUBLISH_BIN_LOG% 1>&2
    set "EXIT_CODE=1"
    popd >nul
    exit /b !EXIT_CODE!
)

for %%F in ("OpenCodeAvalonia.OpenCodeLauncher.exe" "OpenCodeAvalonia.OpenCodeLauncher.dll" "OpenCodeAvalonia.OpenCodeLauncher.deps.json" "OpenCodeAvalonia.OpenCodeLauncher.runtimeconfig.json") do (
    if not exist "%SIDECAR_TARGET_DIR%\%%~F" (
        >> "%LAUNCHER_TEXT_LOG%" echo FAILED stage=launcher-helper-validation exitCode=1
        echo OpenCode launcher helper publish did not stage required file: %SIDECAR_TARGET_DIR%\%%~F 1>&2
        echo Launcher diagnostics: %DIAGNOSTIC_ROOT% 1>&2
        echo   Launcher text log: %LAUNCHER_TEXT_LOG% 1>&2
        echo   Build text log: %BUILD_TEXT_LOG% 1>&2
        echo   Build binary log: %BUILD_BIN_LOG% 1>&2
        echo   Publish text log: %PUBLISH_TEXT_LOG% 1>&2
        echo   Publish binary log: %PUBLISH_BIN_LOG% 1>&2
        set "EXIT_CODE=1"
        popd >nul
        exit /b !EXIT_CODE!
    )
)

>> "%LAUNCHER_TEXT_LOG%" echo START stage=samplehost-launch
if "%~1"=="" (
    start "OpenCodeAvalonia.ZellijSampleHost" /wait "%ZELLIJ_EXE%" --workspace "%DEFAULT_WORKSPACE%"
) else (
    start "OpenCodeAvalonia.ZellijSampleHost" /wait "%ZELLIJ_EXE%" %*
)
set "EXIT_CODE=!ERRORLEVEL!"
if not "!EXIT_CODE!"=="0" (
    >> "%LAUNCHER_TEXT_LOG%" echo FAILED stage=samplehost-launch exitCode=!EXIT_CODE!
    echo Zellij SampleHost exited with code !EXIT_CODE!. 1>&2
    echo Launcher diagnostics: %DIAGNOSTIC_ROOT% 1>&2
    echo   Launcher text log: %LAUNCHER_TEXT_LOG% 1>&2
    echo   Build text log: %BUILD_TEXT_LOG% 1>&2
    echo   Build binary log: %BUILD_BIN_LOG% 1>&2
    echo   Publish text log: %PUBLISH_TEXT_LOG% 1>&2
    echo   Publish binary log: %PUBLISH_BIN_LOG% 1>&2
) else (
    >> "%LAUNCHER_TEXT_LOG%" echo PASSED stage=samplehost-launch
)

popd >nul
exit /b !EXIT_CODE!
