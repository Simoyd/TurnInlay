@echo off
setlocal EnableExtensions DisableDelayedExpansion

pushd "%~dp0" >nul
if errorlevel 1 (
    echo Failed to enter portable package directory: %~dp0 1>&2
    exit /b 1
)

set "PACKAGE_ROOT=%CD%"
if not exist "%PACKAGE_ROOT%\turninlay-package.json" (
    echo Packaged OpenCode launcher requires turninlay-package.json next to the launcher. 1>&2
    popd >nul
    exit /b 1
)

powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%PACKAGE_ROOT%\open-turninlay-package.ps1" -Target Windows %*
set "EXIT_CODE=%ERRORLEVEL%"

popd >nul
exit /b %EXIT_CODE%
