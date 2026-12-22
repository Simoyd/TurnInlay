[CmdletBinding(PositionalBinding = $false)]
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

function Get-MissingDevArtifact {
    param([string]$TargetDirectory, [string]$Target)
    $required = @(
        "TurnInlay.SidecarLauncher.exe",
        "TurnInlay.SidecarLauncher.dll",
        "TurnInlay.SidecarLauncher.deps.json",
        "TurnInlay.SidecarLauncher.runtimeconfig.json",
        "TurnInlay.Runtime.dll",
        "TurnInlay.Core.dll"
    )
    if ($Target -eq "Windows") {
        $required += @(
            "runtimes/win-x64/native/opencode.exe",
            "runtimes/win-x64/native/turninlay-dev-sidecar.stamp.json",
            "turninlay-dev-sidecar.win-x64.authority.json"
        )
    }
    else {
        $required += @(
            "runtimes/linux-x64/native/opencode-linux-x64-baseline.tar.gz",
            "runtimes/linux-x64/native/turninlay-wsl-sidecar.manifest.json",
            "turninlay-dev-sidecar.linux-x64.authority.json"
        )
    }

    foreach ($name in $required) {
        $path = Join-Path $TargetDirectory $name
        if (-not (Test-Path -LiteralPath $path -PathType Leaf) -or (Get-Item -LiteralPath $path).Length -eq 0) {
            return $name
        }
    }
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
    if ([string]::IsNullOrWhiteSpace($localAppData)) { throw "LOCALAPPDATA is required for the Windows source-dev profile." }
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

if ($PSBoundParameters.ContainsKey("Distro") -and ($Target -ne "Wsl" -or [string]::IsNullOrWhiteSpace($Distro))) {
    throw "-Distro requires a nonblank name and a WSL launcher."
}
if ($OpenCodeArgs.Count -gt 0 -and -not $Cli) {
    throw "Use -Cli to pass arguments to the sidecar, or omit all arguments to open provider setup."
}

Clear-OpenCodeEnvironment

$resolver = Join-Path $PSScriptRoot "resolve-windows-dev-artifact-root.ps1"
$artifactRoot = & $resolver -RepoSourceRoot $RepoSourceRoot -Route "run-windows" -Ensure
$targetDirectory = Join-Path $artifactRoot "bin/TurnInlay.ZellijSampleHost/debug"

# Presence only decides whether to stage. The helper still verifies the selected sidecar before launch.
$missing = Get-MissingDevArtifact $targetDirectory $Target
if ($missing) {
    [Console]::Error.WriteLine("Missing or empty $missing. Staging the development sidecar for $Target...")
    # Use the original checkout path, not pushd's temporary drive. Keep build output off CLI stdout.
    & (Join-Path $RepoSourceRoot "run-windows.cmd") "--stage-$Target" | ForEach-Object { [Console]::Error.WriteLine($_) }
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    $missing = Get-MissingDevArtifact $targetDirectory $Target
    if ($missing) {
        throw "Source-dev staging finished but '$missing' is still missing or empty under '$targetDirectory'."
    }
}

$launcherHelper = Join-Path $targetDirectory "TurnInlay.SidecarLauncher.exe"
$profileLabel = "source-dev"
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
if ($PSBoundParameters.ContainsKey("Distro")) { $launchArgs += @("--distro", $Distro) }
$launchArgs += @("--")
$launchArgs += $OpenCodeArgs
& $launcherHelper @launchArgs
exit $LASTEXITCODE
