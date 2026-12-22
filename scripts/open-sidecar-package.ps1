[CmdletBinding(PositionalBinding = $false)]
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet("Windows", "Wsl")]
    [string]$Target,
    [switch]$Cli,
    [string]$Distro,
    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$OpenCodeArgs = @()
)

$ErrorActionPreference = "Stop"

function Assert-SafeInstallId {
    param([string]$Value)
    if ([string]::IsNullOrWhiteSpace($Value) -or $Value -cnotmatch '^[a-z0-9][a-z0-9._-]{0,63}\z' -or $Value.EndsWith('.', [System.StringComparison]::Ordinal) -or [string]::Equals($Value, 'source-dev', [System.StringComparison]::Ordinal)) {
        throw "Package marker installId is required and must be a safe release ID; refusing to fall back to a source-dev profile."
    }
    $baseName = $Value.Split('.')[0]
    if (@('con','prn','aux','nul','com1','com2','com3','com4','com5','com6','com7','com8','com9','lpt1','lpt2','lpt3','lpt4','lpt5','lpt6','lpt7','lpt8','lpt9') -contains $baseName.ToLowerInvariant()) {
        throw "Package marker installId must not be a Windows reserved device name; refusing to fall back to a source-dev profile."
    }
}

function Get-PackageManifest {
    param([string]$PackageRoot)
    $path = Join-Path $PackageRoot "turninlay-package.json"
    if (-not (Test-Path -Path $path -PathType Leaf)) {
        throw "The sidecar launcher requires adjacent turninlay-package.json and will not fall back to source-dev."
    }
    $manifest = Get-Content -Raw $path | ConvertFrom-Json
    if ($manifest.installId -isnot [string]) { throw "Package marker installId must be a string." }
    Assert-SafeInstallId -Value $manifest.installId
    return $manifest
}

function Get-PackagedLauncherHelper {
    $helper = Join-Path $PSScriptRoot "TurnInlay.SidecarLauncher.exe"
    if (-not (Test-Path -Path $helper -PathType Leaf)) {
        throw "The packaged sidecar launcher was not found next to this script: $helper"
    }
    return $helper
}

function Clear-OpenCodeEnvironment {
    $unsupportedNames = @(
        "OPENCODE_AUTO_SHARE",
        "OPENCODE_CLIENT",
        "OPENCODE_AUTH_CONTENT",
        "TURNINLAY_BUN_PATH",
        "TURNINLAY_DISABLE_WORKSPACE_ROUTING",
        "TURNINLAY_ENABLE_DEV_SOURCE_LAUNCH",
        "TURNINLAY_ENVIRONMENT_ROOT",
        "TURNINLAY_MANAGED_WSL_ENVIRONMENT_ROOT",
        "TURNINLAY_MANAGED_WSL_PARENT_GRACE_MS",
        "TURNINLAY_MANAGED_WSL_STATE_ENVIRONMENT_LABEL",
        "TURNINLAY_MANAGED_WSL_STATE_ENVIRONMENT_ROOT_HASH",
        "TURNINLAY_MANAGED_WSL_STATE_LAYOUT_VERSION",
        "TURNINLAY_RUNTIME_ASSET_ROOT",
        "TURNINLAY_UPSTREAM_ROOT",
        "TURNINLAY_WSL_LINUX_SIDECAR_PATH",
        "TURNINLAY_WSL_PACKAGE_ASSET_ROOT",
        "OPENCODE_CONFIG",
        "OPENCODE_CONFIG_CONTENT",
        "OPENCODE_CLI_CONFIG_CONTENT",
        "OPENCODE_FLAGS",
        "OPENCODE_CONFIG_DIR",
        "OPENCODE_DB",
        "OPENCODE_DISABLE_CHANNEL_DB",
        "OPENCODE_EXPERIMENTAL",
        "OPENCODE_PERMISSION",
        "OPENCODE_PLUGIN_META_FILE",
        "OPENCODE_PURE",
        "OPENCODE_PASSWORD",
        "OPENCODE_SERVER_PASSWORD",
        "OPENCODE_SERVER_USERNAME",
        "OPENCODE_TUI_CONFIG",
        "OPENCODE_WORKSPACE_ID"
    )
    $names = @(Get-ChildItem Env: | Where-Object { $unsupportedNames -contains $_.Name -or $_.Name.StartsWith("OPENCODE_EXPERIMENTAL_", [System.StringComparison]::Ordinal) } | ForEach-Object { $_.Name })
    foreach ($name in $names) {
        Remove-Item -Path "Env:$name" -ErrorAction SilentlyContinue
    }
}

function Set-WindowsProfileEnvironment {
    param([string]$Label)
    Clear-OpenCodeEnvironment
    $localAppData = $env:LOCALAPPDATA
    if ([string]::IsNullOrWhiteSpace($localAppData)) { throw "LOCALAPPDATA is required for the packaged Windows profile." }
    $root = Join-Path $localAppData "TurnInlay/$Label/sidecar-state"
    $config = Join-Path $root "config"
    $data = Join-Path $root "data"
    $cache = Join-Path $root "cache"
    $state = Join-Path $root "state"
    $locks = Join-Path $root "locks"
    New-Item -ItemType Directory -Force -Path $config, $data, $cache, $state, $locks | Out-Null
    $env:TURNINLAY_ENVIRONMENT_ROOT = $root
    $env:OPENCODE_DISABLE_AUTOUPDATE = "1"
    return [Environment]::GetFolderPath([Environment+SpecialFolder]::UserProfile)
}

if ($PSBoundParameters.ContainsKey("Distro") -and ($Target -ne "Wsl" -or [string]::IsNullOrWhiteSpace($Distro))) {
    throw "-Distro requires a nonblank name and a WSL launcher."
}
if ($OpenCodeArgs.Count -gt 0 -and -not $Cli) {
    throw "Use -Cli to pass arguments to the sidecar, or omit all arguments to open provider setup."
}

Clear-OpenCodeEnvironment

$packageRoot = $PSScriptRoot
$manifest = Get-PackageManifest -PackageRoot $packageRoot
$profileLabel = [string]$manifest.installId
$launcherHelper = Get-PackagedLauncherHelper

if ($Target -eq "Windows") {
    $profileHome = Set-WindowsProfileEnvironment -Label $profileLabel
    Push-Location $profileHome
    try {
        & $launcherHelper launch-current --root $packageRoot -- @OpenCodeArgs
        exit $LASTEXITCODE
    }
    finally {
        Pop-Location
    }
}

$managedArgs = @("launch-managed-wsl", "--package-root", $packageRoot, "--state-label", $profileLabel, "--target", $Target)
if ($PSBoundParameters.ContainsKey("Distro")) { $managedArgs += @("--distro", $Distro) }
$managedArgs += @("--")
$managedArgs += $OpenCodeArgs
& $launcherHelper @managedArgs
exit $LASTEXITCODE
