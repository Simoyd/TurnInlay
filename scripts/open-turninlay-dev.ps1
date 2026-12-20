param(
    [Parameter(Mandatory = $true)]
    [ValidateSet("Windows", "Wsl")]
    [string]$Target,
    [Parameter(Mandatory = $true)]
    [string]$RepoSourceRoot,
    [switch]$Cli,
    [string]$Distro,
    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$OpenCodeArgs = @()
)

$ErrorActionPreference = "Stop"

function Get-DevArtifactTargetDirectory {
    $resolver = Join-Path $PSScriptRoot "resolve-windows-dev-artifact-root.ps1"
    $artifactRoot = & $resolver -RepoSourceRoot $RepoSourceRoot -Route "run-windows" -Ensure
    return Join-Path $artifactRoot "bin/TurnInlay.ZellijSampleHost/debug"
}

function Assert-StagedLauncherHelper {
    param([string]$TargetDirectory)
    $required = @(
        "TurnInlay.SidecarLauncher.exe",
        "TurnInlay.SidecarLauncher.dll",
        "TurnInlay.SidecarLauncher.deps.json",
        "TurnInlay.SidecarLauncher.runtimeconfig.json"
    )
    $missing = @()
    foreach ($name in $required) {
        $path = Join-Path $TargetDirectory $name
        if (-not (Test-Path -Path $path -PathType Leaf)) {
            $missing += $path
            continue
        }
        $item = Get-Item -Path $path
        if ($item.Length -le 0) {
            $missing += "$path (empty)"
        }
    }
    if ($missing.Count -gt 0) {
        $detail = [string]::Join("; ", $missing)
        throw "Source-dev OpenCode launcher helper is missing or incomplete under '$TargetDirectory'. Missing required helper file(s): $detail. Run run-windows.cmd from Windows PowerShell first so the source-dev staging route publishes TurnInlay.SidecarLauncher.exe into the Windows-local artifact directory. This provider launcher does not build the helper from source at launch time."
    }
    return Join-Path $TargetDirectory "TurnInlay.SidecarLauncher.exe"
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

function Initialize-WindowsProfilePaths {
    param([string]$Label)
    $localAppData = $env:LOCALAPPDATA
    if ([string]::IsNullOrWhiteSpace($localAppData)) { throw "LOCALAPPDATA is required for the Windows source-dev OpenCode profile." }
    $root = Join-Path $localAppData "TurnInlay/$Label/sidecar-state"
    $config = Join-Path $root "config"
    $data = Join-Path $root "data"
    $cache = Join-Path $root "cache"
    $state = Join-Path $root "state"
    $locks = Join-Path $root "locks"
    New-Item -ItemType Directory -Force -Path $config, $data, $cache, $state, $locks | Out-Null
    return [pscustomobject]@{
        Root = $root
        Config = $config
        Data = $data
        Cache = $cache
        State = $state
    }
}

function Set-WindowsProfileEnvironment {
    param([object]$ProfilePaths)
    Clear-OpenCodeEnvironment
    $env:TURNINLAY_ENVIRONMENT_ROOT = $ProfilePaths.Root
    $env:OPENCODE_DISABLE_AUTOUPDATE = "1"
    return [Environment]::GetFolderPath([Environment+SpecialFolder]::UserProfile)
}

if ($OpenCodeArgs.Count -gt 0 -and -not $Cli) {
    throw "OpenCode launcher arguments are advanced CLI passthrough. Re-run with -Cli to pass arguments intentionally, or use no arguments for the provider-setup TUI."
}

Clear-OpenCodeEnvironment

$profileLabel = "source-dev"
$targetDirectory = Get-DevArtifactTargetDirectory
if (-not (Test-Path -Path $targetDirectory -PathType Container)) {
    throw "Source-dev OpenCode artifacts are missing at '$targetDirectory'. Run run-windows.cmd from Windows PowerShell first so SidecarEnsure/build stages the repo-selected custom OpenCode artifacts."
}
$launcherHelper = Assert-StagedLauncherHelper -TargetDirectory $targetDirectory

if ($Target -eq "Windows") {
    $profilePaths = Initialize-WindowsProfilePaths -Label $profileLabel
    $profileHome = Set-WindowsProfileEnvironment -ProfilePaths $profilePaths
    Push-Location $profileHome
    try {
        & $launcherHelper launch-current --root $targetDirectory -- @OpenCodeArgs
        exit $LASTEXITCODE
    }
    finally {
        Pop-Location
    }
}

$launchArgs = @("launch-managed-wsl", "--package-root", $targetDirectory, "--state-label", $profileLabel, "--target", $Target)
if (-not [string]::IsNullOrWhiteSpace($Distro)) { $launchArgs += @("--distro", $Distro) }
$launchArgs += @("--")
$launchArgs += $OpenCodeArgs
& $launcherHelper @launchArgs
exit $LASTEXITCODE
