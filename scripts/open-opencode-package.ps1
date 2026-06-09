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

function Read-LauncherOutputMap {
    param([string[]]$Lines)
    $map = @{}
    foreach ($line in $Lines) {
        $index = $line.IndexOf('=')
        if ($index -le 0) { continue }
        $map[$line.Substring(0, $index)] = $line.Substring($index + 1)
    }
    return $map
}

function Assert-SafeInstallId {
    param([string]$Value)
    if ([string]::IsNullOrWhiteSpace($Value) -or $Value -notmatch '^[a-z0-9][a-z0-9._-]{0,63}$' -or $Value.EndsWith('.', [System.StringComparison]::Ordinal) -or [string]::Equals($Value, 'source-dev', [System.StringComparison]::Ordinal)) {
        throw "Package marker installId is required and must be a safe release ID; refusing to fall back to a source-dev profile."
    }
    $baseName = $Value.Split('.')[0]
    if (@('con','prn','aux','nul','com1','com2','com3','com4','com5','com6','com7','com8','com9','lpt1','lpt2','lpt3','lpt4','lpt5','lpt6','lpt7','lpt8','lpt9') -contains $baseName.ToLowerInvariant()) {
        throw "Package marker installId must not be a Windows reserved device name; refusing to fall back to a source-dev profile."
    }
}

function Get-PackageManifest {
    param([string]$PackageRoot)
    $path = Join-Path $PackageRoot "opencodeavalonia-package.json"
    if (-not (Test-Path -Path $path -PathType Leaf)) {
        throw "Package OpenCode launcher requires adjacent opencodeavalonia-package.json and will not fall back to source-dev."
    }
    $manifest = Get-Content -Raw $path | ConvertFrom-Json
    Assert-SafeInstallId -Value ([string]$manifest.installId)
    return $manifest
}

function Invoke-PackagedLauncherHelper {
    param([string[]]$Arguments)
    $helper = Join-Path $PSScriptRoot "OpenCodeAvalonia.OpenCodeLauncher.exe"
    if (-not (Test-Path -Path $helper -PathType Leaf)) {
        throw "Packaged OpenCode launcher helper was not found next to this script: $helper"
    }
    $output = & $helper @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "Packaged OpenCode launcher helper failed with exit code $LASTEXITCODE. Discard this package if its repo-selected sidecar assets are missing or stale."
    }
    return Read-LauncherOutputMap -Lines $output
}

function Clear-OpenCodeEnvironment {
    $unsupportedNames = @(
        "OPENCODE_AUTO_SHARE",
        "OPENCODE_CLIENT",
        "OPENCODE_AUTH_CONTENT",
        "OPENCODE_AVALONIA_BUN_PATH",
        "OPENCODE_AVALONIA_DISABLE_WORKSPACE_ROUTING",
        "OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH",
        "OPENCODE_AVALONIA_ENVIRONMENT_ROOT",
        "OPENCODE_AVALONIA_MANAGED_WSL_ENVIRONMENT_ROOT",
        "OPENCODE_AVALONIA_MANAGED_WSL_PARENT_GRACE_MS",
        "OPENCODE_AVALONIA_MANAGED_WSL_STATE_ENVIRONMENT_LABEL",
        "OPENCODE_AVALONIA_MANAGED_WSL_STATE_ENVIRONMENT_ROOT_HASH",
        "OPENCODE_AVALONIA_MANAGED_WSL_STATE_LAYOUT_VERSION",
        "OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT",
        "OPENCODE_AVALONIA_STREAM_DIAGNOSTICS",
        "OPENCODE_AVALONIA_UPSTREAM_ROOT",
        "OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH",
        "OPENCODE_AVALONIA_WSL_PACKAGE_ASSET_ROOT",
        "OPENCODE_CONFIG",
        "OPENCODE_CONFIG_CONTENT",
        "OPENCODE_CONFIG_DIR",
        "OPENCODE_DB",
        "OPENCODE_DISABLE_CHANNEL_DB",
        "OPENCODE_EXPERIMENTAL",
        "OPENCODE_PERMISSION",
        "OPENCODE_PLUGIN_META_FILE",
        "OPENCODE_PURE",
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
    if ([string]::IsNullOrWhiteSpace($localAppData)) { throw "LOCALAPPDATA is required for the packaged Windows OpenCode profile." }
    $root = Join-Path $localAppData "OpenCodeAvalonia/$Label/sidecar-state"
    $config = Join-Path $root "config"
    $data = Join-Path $root "data"
    $cache = Join-Path $root "cache"
    $state = Join-Path $root "state"
    $locks = Join-Path $root "locks"
    New-Item -ItemType Directory -Force -Path $config, $data, $cache, $state, $locks | Out-Null
    $env:OPENCODE_AVALONIA_ENVIRONMENT_ROOT = $root
    $env:OPENCODE_DISABLE_AUTOUPDATE = "1"
    return [Environment]::GetFolderPath([Environment+SpecialFolder]::UserProfile)
}

if ($OpenCodeArgs.Count -gt 0 -and -not $Cli) {
    throw "OpenCode package launcher arguments are advanced CLI passthrough. Re-run with -Cli to pass arguments intentionally, or use no arguments for the provider-setup TUI."
}

Clear-OpenCodeEnvironment

$packageRoot = $PSScriptRoot
$manifest = Get-PackageManifest -PackageRoot $packageRoot
$profileLabel = [string]$manifest.installId

if ($Target -eq "Windows") {
    $profileHome = Set-WindowsProfileEnvironment -Label $profileLabel
    $resolved = Invoke-PackagedLauncherHelper -Arguments @("resolve-current", "--root", $packageRoot)
    $opencode = $resolved["executablePath"]
    if ([string]::IsNullOrWhiteSpace($opencode)) {
        $keys = [string]::Join(",", @($resolved.Keys | Sort-Object))
        throw "Packaged launcher helper did not return a Windows OpenCode executable path. target=$Target profileLabel=$profileLabel packageRoot=$packageRoot helperKeys=$keys executablePathKeyPresent=$($resolved.ContainsKey('executablePath'))."
    }
    Push-Location $profileHome
    try {
        & $opencode @OpenCodeArgs
        exit $LASTEXITCODE
    }
    finally {
        Pop-Location
    }
}

$managedArgs = @("resolve-managed-wsl", "--package-root", $packageRoot, "--state-label", $profileLabel)
if (-not [string]::IsNullOrWhiteSpace($Distro)) { $managedArgs += @("--distro", $Distro) }
$managed = Invoke-PackagedLauncherHelper -Arguments $managedArgs
$resolvedDistro = $managed["distro"]
$linuxOpencode = $managed["linuxExecutablePath"]
if ([string]::IsNullOrWhiteSpace($resolvedDistro) -or [string]::IsNullOrWhiteSpace($linuxOpencode) -or -not $linuxOpencode.StartsWith('/')) {
    $keys = [string]::Join(",", @($managed.Keys | Sort-Object))
    throw "Packaged launcher helper did not return a managed WSL distro and Linux OpenCode executable path. target=$Target profileLabel=$profileLabel packageRoot=$packageRoot helperKeys=$keys distroKeyPresent=$($managed.ContainsKey('distro')) linuxExecutablePathKeyPresent=$($managed.ContainsKey('linuxExecutablePath')) linuxExecutablePathEmpty=$([string]::IsNullOrWhiteSpace($linuxOpencode)) linuxExecutablePathRelative=$(-not [string]::IsNullOrWhiteSpace($linuxOpencode) -and -not $linuxOpencode.StartsWith('/'))."
}

& (Join-Path $PSScriptRoot "OpenCodeAvalonia.OpenCodeLauncher.exe") launch-managed-wsl --package-root $packageRoot --state-label $profileLabel --target $Target --resolved-distro $resolvedDistro --linux-executable-path $linuxOpencode -- @OpenCodeArgs
exit $LASTEXITCODE
