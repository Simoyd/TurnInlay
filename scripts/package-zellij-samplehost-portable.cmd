@echo off
setlocal EnableExtensions DisableDelayedExpansion

pushd "%~dp0" >nul
if errorlevel 1 (
    echo Failed to map and enter packaging script directory: %~dp0 1>&2
    exit /b 1
)

set "SCRIPT_DIR=%CD%"
set "REPO_ROOT=%SCRIPT_DIR%\.."
set "PACKAGING_SCRIPT=%SCRIPT_DIR%\package-zellij-samplehost-portable.ps1"

if not exist "%REPO_ROOT%\OpenCodeAvalonia.sln" (
    echo Packaging wrapper did not resolve the OpenCodeAvalonia repo root: %REPO_ROOT% 1>&2
    popd >nul
    exit /b 1
)

if not exist "%PACKAGING_SCRIPT%" (
    echo Packaging PowerShell script was not found: %PACKAGING_SCRIPT% 1>&2
    popd >nul
    exit /b 1
)

if "%~1"=="" (
    echo Missing required first argument: ^<release-id^>. 1>&2
    echo Usage: %~nx0 ^<release-id^> [PowerShell packaging options] 1>&2
    popd >nul
    exit /b 2
)

powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%PACKAGING_SCRIPT%" %*
set "EXIT_CODE=%ERRORLEVEL%"

popd >nul
exit /b %EXIT_CODE%
