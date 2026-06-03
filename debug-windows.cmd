@echo off
setlocal EnableExtensions EnableDelayedExpansion

set "ARTIFACT_BASE=%TEMP%"
if not defined ARTIFACT_BASE set "ARTIFACT_BASE=%TMP%"
if not defined ARTIFACT_BASE set "ARTIFACT_BASE=%USERPROFILE%\AppData\Local\Temp"
set "ARTIFACT_ROOT=%ARTIFACT_BASE%\OpenCodeAvalonia\dotnet-artifacts\debug-windows"
set "SIDECAR_TARGET_DIR=%ARTIFACT_ROOT%\bin\OpenCodeAvalonia.DebugHost\debug"
set "DEBUGHOST_EXE=%SIDECAR_TARGET_DIR%\OpenCodeAvalonia.DebugHost.exe"
set "DEFAULT_WORKSPACE=%USERPROFILE%"
if not defined DEFAULT_WORKSPACE if defined HOMEDRIVE if defined HOMEPATH set "DEFAULT_WORKSPACE=%HOMEDRIVE%%HOMEPATH%"
if not defined DEFAULT_WORKSPACE (
    echo Failed to resolve the Windows user home directory for the default DebugHost workspace. Pass --workspace explicitly. 1>&2
    exit /b 1
)

pushd "%~dp0" >nul
if errorlevel 1 (
    echo Failed to map and enter repo root: %~dp0 1>&2
    exit /b 1
)
set "REPO_ROOT=%CD%"
if not exist "%REPO_ROOT%\OpenCodeAvalonia.sln" (
    echo Launcher did not enter the OpenCodeAvalonia repo root: %REPO_ROOT% 1>&2
    popd >nul
    exit /b 1
)

if not exist "%ARTIFACT_ROOT%" mkdir "%ARTIFACT_ROOT%" >nul 2>nul
if errorlevel 1 (
    echo Failed to create artifact root: %ARTIFACT_ROOT% 1>&2
    popd >nul
    exit /b 1
)

if defined OPENCODE_AVALONIA_MANAGED_WSL_BUILD_DISTRO (
    powershell -NoProfile -ExecutionPolicy Bypass -Command "$name=$env:OPENCODE_AVALONIA_MANAGED_WSL_BUILD_DISTRO; if ($name -ceq 'Ubuntu' -or $name -cmatch '^Ubuntu-[A-Za-z0-9._-]+$') { exit 0 }; [Console]::Error.WriteLine('OPENCODE_AVALONIA_MANAGED_WSL_BUILD_DISTRO must be Ubuntu or Ubuntu-* with only ASCII letters, digits, dot, underscore, or hyphen.'); exit 1"
    if errorlevel 1 (
        popd >nul
        exit /b 1
    )
)

echo Ensuring OpenCode dev sidecar and managed WSL package asset...
dotnet run --project "tools\OpenCodeAvalonia.SidecarEnsure\OpenCodeAvalonia.SidecarEnsure.csproj" --artifacts-path "%ARTIFACT_ROOT%" -- --target-dir "%SIDECAR_TARGET_DIR%\." --configuration "Debug" --repo-root "%REPO_ROOT%" --include-managed-wsl-package
if errorlevel 1 (
    set "EXIT_CODE=!ERRORLEVEL!"
    echo OpenCode dev sidecar setup failed with exit code !EXIT_CODE!. 1>&2
    popd >nul
    exit /b !EXIT_CODE!
)

set "OpenCodeAvaloniaEnsureDevSidecar=false"

echo Building DebugHost...
dotnet build "samples\OpenCodeAvalonia.DebugHost\OpenCodeAvalonia.DebugHost.csproj" --artifacts-path "%ARTIFACT_ROOT%" --configuration "Debug" -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=true
if errorlevel 1 (
    set "EXIT_CODE=!ERRORLEVEL!"
    echo DebugHost build failed with exit code !EXIT_CODE!. 1>&2
    popd >nul
    exit /b !EXIT_CODE!
)

if not exist "%DEBUGHOST_EXE%" (
    echo DebugHost executable was not found: %DEBUGHOST_EXE% 1>&2
    popd >nul
    exit /b 1
)

echo Launching DebugHost with diagnostics on http://127.0.0.1:51234/debug/health
start "OpenCodeAvalonia.DebugHost" /wait "%DEBUGHOST_EXE%" --workspace "%DEFAULT_WORKSPACE%" --diagnostics-http true --diagnostics-port 51234 --diagnostics-token local-debug %*
set "EXIT_CODE=!ERRORLEVEL!"

popd >nul
exit /b !EXIT_CODE!
