@echo off
setlocal EnableExtensions EnableDelayedExpansion

set "ARTIFACT_BASE=%TEMP%"
if not defined ARTIFACT_BASE set "ARTIFACT_BASE=%TMP%"
if not defined ARTIFACT_BASE set "ARTIFACT_BASE=%USERPROFILE%\AppData\Local\Temp"
set "ARTIFACT_ROOT=%ARTIFACT_BASE%\OpenCodeAvalonia\dotnet-artifacts\debug-windows"
set "SIDECAR_TARGET_DIR=%ARTIFACT_ROOT%\bin\OpenCodeAvalonia.DebugHost\debug"

pushd "%~dp0" >nul
if errorlevel 1 (
    echo Failed to map and enter repo root: %~dp0 1>&2
    exit /b 1
)

if not exist "%ARTIFACT_ROOT%" mkdir "%ARTIFACT_ROOT%" >nul 2>nul
if errorlevel 1 (
    echo Failed to create artifact root: %ARTIFACT_ROOT% 1>&2
    popd >nul
    exit /b 1
)

set "OpenCodeAvaloniaPowerShellHost=powershell.exe"

echo Ensuring OpenCode dev sidecar...
"%OpenCodeAvaloniaPowerShellHost%" -NoProfile -ExecutionPolicy Bypass -File "%CD%\scripts\ensure-opencode-dev-sidecar.ps1" -TargetDir "%SIDECAR_TARGET_DIR%\." -Configuration "Debug"
if errorlevel 1 (
    set "EXIT_CODE=!ERRORLEVEL!"
    echo OpenCode dev sidecar setup failed with exit code !EXIT_CODE!. 1>&2
    popd >nul
    exit /b !EXIT_CODE!
)

set "OpenCodeAvaloniaEnsureDevSidecar=false"

dotnet run --project "samples\OpenCodeAvalonia.DebugHost\OpenCodeAvalonia.DebugHost.csproj" --artifacts-path "%ARTIFACT_ROOT%" -- --diagnostics-http true --diagnostics-port 51234 --diagnostics-token local-debug %*
set "EXIT_CODE=%ERRORLEVEL%"

popd >nul
exit /b %EXIT_CODE%
