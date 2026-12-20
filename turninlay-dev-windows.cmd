@echo off
setlocal EnableExtensions DisableDelayedExpansion

pushd "%~dp0" >nul
if errorlevel 1 (
    echo Failed to map and enter repo root: %~dp0 1>&2
    exit /b 1
)

set "REPO_ROOT=%CD%"
if not exist "%REPO_ROOT%\TurnInlay.sln" (
    echo Launcher did not enter the TurnInlay repo root: %REPO_ROOT% 1>&2
    popd >nul
    exit /b 1
)

powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%REPO_ROOT%\scripts\open-turninlay-dev.ps1" -Target Windows -RepoSourceRoot "%~dp0." %*
set "EXIT_CODE=%ERRORLEVEL%"

popd >nul
exit /b %EXIT_CODE%
