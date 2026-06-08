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

function Get-DevArtifactTargetDirectory {
    $artifactBase = $env:TEMP
    if ([string]::IsNullOrWhiteSpace($artifactBase)) { $artifactBase = $env:TMP }
    if ([string]::IsNullOrWhiteSpace($artifactBase)) { $artifactBase = Join-Path $env:USERPROFILE "AppData/Local/Temp" }
    if ([string]::IsNullOrWhiteSpace($artifactBase)) { throw "Unable to resolve a Windows temp directory for source-dev launcher artifacts." }
    return Join-Path $artifactBase "OpenCodeAvalonia/dotnet-artifacts/run-windows/bin/OpenCodeAvalonia.ZellijSampleHost/debug"
}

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

function Invoke-LauncherHelper {
    param([string[]]$Arguments)
    $repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
    $helperProject = Join-Path $repoRoot "tools/OpenCodeAvalonia.OpenCodeLauncher/OpenCodeAvalonia.OpenCodeLauncher.csproj"
    $output = & dotnet run --project $helperProject -- @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "OpenCode launcher helper failed with exit code $LASTEXITCODE. Run run-windows.cmd first if source-dev sidecar artifacts are missing or stale."
    }
    return Read-LauncherOutputMap -Lines $output
}

function Clear-OpenCodeEnvironment {
    $names = @(Get-ChildItem Env: | Where-Object { $_.Name.StartsWith("OPENCODE_", [System.StringComparison]::OrdinalIgnoreCase) } | ForEach-Object { $_.Name })
    foreach ($name in $names) {
        Remove-Item -Path "Env:$name" -ErrorAction SilentlyContinue
    }
}

function Set-ProcessHomeEnvironment {
    param([string]$Home)
    $homeRoot = [System.IO.Path]::GetPathRoot($Home)
    if ([string]::IsNullOrWhiteSpace($homeRoot)) { throw "Unable to split isolated Windows OpenCode HOME into HOMEDRIVE/HOMEPATH." }
    if ($homeRoot.Length -ge 2 -and $homeRoot[1] -eq ':') {
        $homeDrive = $homeRoot.Substring(0, 2)
    }
    else {
        $homeDrive = $homeRoot.TrimEnd([char[]]@('\', '/'))
    }
    if ([string]::IsNullOrWhiteSpace($homeDrive)) { $homeDrive = $homeRoot }
    $homePath = $Home.Substring([Math]::Min($homeDrive.Length, $Home.Length))
    if ([string]::IsNullOrEmpty($homePath)) { $homePath = "\" }
    if ($homePath[0] -ne '\' -and $homePath[0] -ne '/') { $homePath = "\$homePath" }
    $env:HOME = $Home
    $env:USERPROFILE = $Home
    $env:HOMEDRIVE = $homeDrive
    $env:HOMEPATH = $homePath
}

function Set-WindowsProfileEnvironment {
    param([string]$Label)
    Clear-OpenCodeEnvironment
    $localAppData = $env:LOCALAPPDATA
    if ([string]::IsNullOrWhiteSpace($localAppData)) { throw "LOCALAPPDATA is required for the Windows source-dev OpenCode profile." }
    $root = Join-Path $localAppData "OpenCodeAvalonia/$Label/sidecar-state"
    $config = Join-Path $root "config"
    $data = Join-Path $root "data"
    $cache = Join-Path $root "cache"
    $state = Join-Path $root "state"
    $home = Join-Path $root "home"
    New-Item -ItemType Directory -Force -Path $config, $data, $cache, $state, $home | Out-Null
    Set-ProcessHomeEnvironment -Home $home
    $env:XDG_CONFIG_HOME = $config
    $env:XDG_DATA_HOME = $data
    $env:XDG_CACHE_HOME = $cache
    $env:XDG_STATE_HOME = $state
    $env:OPENCODE_CONFIG_DIR = $config
    $env:OPENCODE_DB = Join-Path $data "opencode.db"
    $env:OPENCODE_PLUGIN_META_FILE = Join-Path $state "plugin-meta.json"
    $env:OPENCODE_AVALONIA_ENVIRONMENT_ROOT = $root
    $env:OPENCODE_DISABLE_AUTOUPDATE = "1"
    return $home
}

function Resolve-WslExe {
    $windowsRoot = $env:SystemRoot
    if ([string]::IsNullOrWhiteSpace($windowsRoot)) { $windowsRoot = $env:WINDIR }
    if ([string]::IsNullOrWhiteSpace($windowsRoot)) { throw "SystemRoot/WINDIR is required to resolve wsl.exe; ambient PATH lookup is not used." }
    $candidates = @(
        (Join-Path $windowsRoot "System32/wsl.exe"),
        (Join-Path $windowsRoot "Sysnative/wsl.exe")
    )
    foreach ($candidate in $candidates) {
        if (Test-Path -Path $candidate -PathType Leaf) { return $candidate }
    }
    throw "Could not resolve wsl.exe from System32 or Sysnative under '$windowsRoot'; ambient PATH lookup is not used."
}

function Get-WslInteractiveScript {
    return @'
set -eu
sidecar=$1
state_label=$2
shift 2
fail() { printf '%s\n' "$1" >&2; exit 1; }
case "$sidecar" in /*) ;; *) fail 'OpenCodeAvalonia WSL launcher requires an absolute Linux OpenCode path.' ;; esac
case "$state_label" in ''|.|..|*[!A-Za-z0-9._-]*) fail 'OpenCodeAvalonia WSL launcher state label is invalid.' ;; esac
command -v realpath >/dev/null 2>&1 || fail 'OpenCodeAvalonia WSL launcher requires realpath.'
command -v stat >/dev/null 2>&1 || fail 'OpenCodeAvalonia WSL launcher requires stat.'
command -v sed >/dev/null 2>&1 || fail 'OpenCodeAvalonia WSL launcher requires sed to scrub inherited OpenCode environment.'
clear_opencode_environment() { opencode_env_names=$(env | sed -n 's/^\(OPENCODE_[A-Za-z0-9_]*\)=.*/\1/p'); for opencode_env_name in $opencode_env_names; do unset "$opencode_env_name"; done; }
verify_native_state_path() { state_path=$1; state_description=$2; [ -d "$state_path" ] || fail "OpenCodeAvalonia WSL launcher requires $state_description to name an existing native Linux directory."; resolved_state_path=$(realpath "$state_path" 2>/dev/null) || fail "OpenCodeAvalonia WSL launcher could not resolve $state_description."; [ -n "$resolved_state_path" ] || fail "OpenCodeAvalonia WSL launcher could not resolve $state_description."; case "$resolved_state_path" in /mnt|/mnt/*) fail "OpenCodeAvalonia WSL launcher refuses mutable state under /mnt or DrvFs. Path: $state_description." ;; esac; state_path_fs=$(stat -f -c %T "$resolved_state_path" 2>/dev/null) || fail "OpenCodeAvalonia WSL launcher could not inspect $state_description filesystem."; [ -n "$state_path_fs" ] || fail "OpenCodeAvalonia WSL launcher could not inspect $state_description filesystem."; case "$state_path_fs" in drvfs|9p) fail "OpenCodeAvalonia WSL launcher refuses mutable state on DrvFs/9p filesystems. Path: $state_description." ;; esac; }
verify_existing_state_ancestors() { target_path=$1; current_path=$target_path; while [ ! -e "$current_path" ]; do parent_path=${current_path%/*}; [ -n "$parent_path" ] && [ "$parent_path" != "$current_path" ] || fail 'OpenCodeAvalonia WSL launcher could not find an existing native state root ancestor.'; current_path=$parent_path; done; verify_native_state_path "$current_path" 'native state root ancestor'; }
clear_opencode_environment
native_home=${HOME:-}
[ -n "$native_home" ] || fail 'OpenCodeAvalonia WSL launcher requires HOME to resolve native Linux state storage.'
case "$native_home" in /*) ;; *) fail 'OpenCodeAvalonia WSL launcher requires HOME to be an absolute native Linux path.' ;; esac
verify_native_state_path "$native_home" 'HOME'
sidecar_environment_root=$native_home/.local/state/opencodeavalonia/$state_label/sidecar-state
sidecar_config_root=$sidecar_environment_root/config
sidecar_data_root=$sidecar_environment_root/data
sidecar_cache_root=$sidecar_environment_root/cache
sidecar_state_root=$sidecar_environment_root/state
sidecar_home=$sidecar_environment_root/home
verify_existing_state_ancestors "$sidecar_environment_root"
mkdir -p "$sidecar_config_root" "$sidecar_data_root" "$sidecar_cache_root" "$sidecar_state_root" "$sidecar_home"
verify_native_state_path "$sidecar_environment_root" 'OpenCodeAvalonia WSL sidecar state root'
verify_native_state_path "$sidecar_home" 'OpenCodeAvalonia WSL sidecar HOME root'
verify_native_state_path "$sidecar_config_root" 'OpenCodeAvalonia WSL sidecar config root'
verify_native_state_path "$sidecar_data_root" 'OpenCodeAvalonia WSL sidecar data root'
verify_native_state_path "$sidecar_cache_root" 'OpenCodeAvalonia WSL sidecar cache root'
verify_native_state_path "$sidecar_state_root" 'OpenCodeAvalonia WSL sidecar state child root'
chmod 700 "$sidecar_environment_root" "$sidecar_config_root" "$sidecar_data_root" "$sidecar_cache_root" "$sidecar_state_root" "$sidecar_home" 2>/dev/null || true
export HOME="$sidecar_home"
cd "$sidecar_home" || fail 'OpenCodeAvalonia WSL launcher could not enter isolated HOME.'
export XDG_CONFIG_HOME="$sidecar_config_root"
export XDG_DATA_HOME="$sidecar_data_root"
export XDG_CACHE_HOME="$sidecar_cache_root"
export XDG_STATE_HOME="$sidecar_state_root"
export OPENCODE_CONFIG_DIR="$sidecar_config_root"
export OPENCODE_DB="$sidecar_data_root/opencode.db"
export OPENCODE_PLUGIN_META_FILE="$sidecar_state_root/plugin-meta.json"
export OPENCODE_AVALONIA_ENVIRONMENT_ROOT="$sidecar_environment_root"
export OPENCODE_DISABLE_AUTOUPDATE=1
exec "$sidecar" "$@"
'@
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

if ($Target -eq "Windows") {
    $home = Set-WindowsProfileEnvironment -Label $profileLabel
    $resolved = Invoke-LauncherHelper -Arguments @("resolve-current", "--root", $targetDirectory)
    $opencode = $resolved["executablePath"]
    if ([string]::IsNullOrWhiteSpace($opencode)) { throw "Launcher helper did not return a Windows OpenCode executable path." }
    Push-Location $home
    try {
        & $opencode @OpenCodeArgs
        exit $LASTEXITCODE
    }
    finally {
        Pop-Location
    }
}

$managedArgs = @("resolve-managed-wsl", "--package-root", $targetDirectory, "--state-label", $profileLabel)
if (-not [string]::IsNullOrWhiteSpace($Distro)) { $managedArgs += @("--distro", $Distro) }
$managed = Invoke-LauncherHelper -Arguments $managedArgs
$resolvedDistro = $managed["distro"]
$linuxOpencode = $managed["linuxExecutablePath"]
if ([string]::IsNullOrWhiteSpace($resolvedDistro) -or [string]::IsNullOrWhiteSpace($linuxOpencode)) {
    throw "Launcher helper did not return a managed WSL distro and Linux OpenCode executable path."
}

$wsl = Resolve-WslExe
& $wsl --distribution $resolvedDistro --exec /bin/sh -lc (Get-WslInteractiveScript) oca-opencode-launcher $linuxOpencode $profileLabel @OpenCodeArgs
exit $LASTEXITCODE
