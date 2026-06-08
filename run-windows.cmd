@echo off
setlocal EnableExtensions EnableDelayedExpansion

set "ARTIFACT_BASE=%TEMP%"
if not defined ARTIFACT_BASE set "ARTIFACT_BASE=%TMP%"
if not defined ARTIFACT_BASE set "ARTIFACT_BASE=%USERPROFILE%\AppData\Local\Temp"
set "ARTIFACT_ROOT=%ARTIFACT_BASE%\OpenCodeAvalonia\dotnet-artifacts\run-windows"
set "SIDECAR_TARGET_DIR=%ARTIFACT_ROOT%\bin\OpenCodeAvalonia.ZellijSampleHost\debug"
set "ZELLIJ_EXE=%SIDECAR_TARGET_DIR%\OpenCodeAvalonia.ZellijSampleHost.exe"
set "LAUNCHER_HELPER_EXE=%SIDECAR_TARGET_DIR%\OpenCodeAvalonia.OpenCodeLauncher.exe"
set "DEFAULT_WORKSPACE=%USERPROFILE%"
if not defined DEFAULT_WORKSPACE if defined HOMEDRIVE if defined HOMEPATH set "DEFAULT_WORKSPACE=%HOMEDRIVE%%HOMEPATH%"
if not defined DEFAULT_WORKSPACE (
    echo Failed to resolve the Windows user home directory for the default workspace. Pass --workspace explicitly. 1>&2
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

echo Building Zellij SampleHost with OpenCode dev sidecar and managed WSL package asset...
dotnet build "samples\OpenCodeAvalonia.ZellijSampleHost\OpenCodeAvalonia.ZellijSampleHost.csproj" --artifacts-path "%ARTIFACT_ROOT%" --configuration "Debug" -p:OpenCodeAvaloniaEnsureDevSidecar=true -p:OpenCodeAvaloniaPackageManagedWslSidecar=true
if errorlevel 1 (
    set "EXIT_CODE=!ERRORLEVEL!"
    echo Zellij SampleHost build failed with exit code !EXIT_CODE!. 1>&2
    popd >nul
    exit /b !EXIT_CODE!
)

echo Publishing OpenCode launcher helper into source-dev artifact directory...
dotnet publish "tools\OpenCodeAvalonia.OpenCodeLauncher\OpenCodeAvalonia.OpenCodeLauncher.csproj" --artifacts-path "%ARTIFACT_ROOT%" --configuration "Debug" -r win-x64 --self-contained false -p:DebugType=none -p:DebugSymbols=false -p:EmbedUntrackedSources=false -p:EnableSourceLink=false -p:PublishRepositoryUrl=false -o "%SIDECAR_TARGET_DIR%"
if errorlevel 1 (
    set "EXIT_CODE=!ERRORLEVEL!"
    echo OpenCode launcher helper publish failed with exit code !EXIT_CODE!. 1>&2
    popd >nul
    exit /b !EXIT_CODE!
)

if not exist "%ZELLIJ_EXE%" (
    echo Zellij SampleHost executable was not found: %ZELLIJ_EXE% 1>&2
    popd >nul
    exit /b 1
)

for %%F in ("OpenCodeAvalonia.OpenCodeLauncher.exe" "OpenCodeAvalonia.OpenCodeLauncher.dll" "OpenCodeAvalonia.OpenCodeLauncher.deps.json" "OpenCodeAvalonia.OpenCodeLauncher.runtimeconfig.json") do (
    if not exist "%SIDECAR_TARGET_DIR%\%%~F" (
        echo OpenCode launcher helper publish did not stage required file: %SIDECAR_TARGET_DIR%\%%~F 1>&2
        popd >nul
        exit /b 1
    )
)

if "%~1"=="" (
    start "OpenCodeAvalonia.ZellijSampleHost" /wait "%ZELLIJ_EXE%" --workspace "%DEFAULT_WORKSPACE%"
) else (
    start "OpenCodeAvalonia.ZellijSampleHost" /wait "%ZELLIJ_EXE%" %*
)
set "EXIT_CODE=!ERRORLEVEL!"

popd >nul
exit /b !EXIT_CODE!
