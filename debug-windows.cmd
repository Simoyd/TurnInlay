@echo off
setlocal EnableExtensions

set "ARTIFACT_BASE=%TEMP%"
if not defined ARTIFACT_BASE set "ARTIFACT_BASE=%TMP%"
if not defined ARTIFACT_BASE set "ARTIFACT_BASE=%USERPROFILE%\AppData\Local\Temp"
set "ARTIFACT_ROOT=%ARTIFACT_BASE%\OpenCodeAvalonia\dotnet-artifacts\debug-windows"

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

set "OpenCodeAvaloniaEnsureDevSidecar=true"
set "OpenCodeAvaloniaPowerShellHost=powershell.exe"

dotnet run --project "samples\OpenCodeAvalonia.DebugHost\OpenCodeAvalonia.DebugHost.csproj" --artifacts-path "%ARTIFACT_ROOT%" -- --diagnostics-http true --diagnostics-port 51234 --diagnostics-token local-debug %*
set "EXIT_CODE=%ERRORLEVEL%"

popd >nul
exit /b %EXIT_CODE%
