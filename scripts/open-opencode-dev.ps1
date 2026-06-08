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

function Assert-StagedLauncherHelper {
    param([string]$TargetDirectory)
    $required = @(
        "OpenCodeAvalonia.OpenCodeLauncher.exe",
        "OpenCodeAvalonia.OpenCodeLauncher.dll",
        "OpenCodeAvalonia.OpenCodeLauncher.deps.json",
        "OpenCodeAvalonia.OpenCodeLauncher.runtimeconfig.json"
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
        throw "Source-dev OpenCode launcher helper is missing or incomplete under '$TargetDirectory'. Missing required helper file(s): $detail. Run run-windows.cmd from Windows PowerShell first so the source-dev staging route publishes OpenCodeAvalonia.OpenCodeLauncher.exe into the Windows-local artifact directory. This provider launcher does not build the helper from source at launch time."
    }
    return Join-Path $TargetDirectory "OpenCodeAvalonia.OpenCodeLauncher.exe"
}

function Invoke-LauncherHelper {
    param(
        [string]$HelperPath,
        [string[]]$Arguments,
        [hashtable]$Environment = @{}
    )
    $previousErrorActionPreference = $ErrorActionPreference
    try {
        $ErrorActionPreference = "Continue"
        $output = Invoke-WithLauncherEnvironment -Environment $Environment -ScriptBlock {
            & $HelperPath @Arguments 2>&1
        }
        $exitCode = $LASTEXITCODE
    }
    finally {
        $ErrorActionPreference = $previousErrorActionPreference
    }
    if ($exitCode -ne 0) {
        $context = Format-LauncherFailureOutput -Output $output
        throw "Staged OpenCode launcher helper failed with exit code $exitCode. Run run-windows.cmd first if source-dev helper or sidecar artifacts are missing, stale, or incompletely staged. helper=$HelperPath Captured helper output: $context"
    }
    return Read-LauncherOutputMap -Lines @($output | ForEach-Object { $_.ToString() })
}

function Invoke-WithLauncherEnvironment {
    param(
        [hashtable]$Environment,
        [scriptblock]$ScriptBlock
    )
    $saved = @{}
    foreach ($name in $Environment.Keys) {
        $key = [string]$name
        $item = Get-Item -Path "Env:$key" -ErrorAction SilentlyContinue
        if ($null -eq $item) {
            $saved[$key] = $null
        }
        else {
            $saved[$key] = $item.Value
        }
        if ($null -eq $Environment[$name]) {
            Remove-Item -Path "Env:$key" -ErrorAction SilentlyContinue
        }
        else {
            Set-Item -Path "Env:$key" -Value ([string]$Environment[$name])
        }
    }
    try {
        & $ScriptBlock
    }
    finally {
        foreach ($name in $saved.Keys) {
            if ($null -eq $saved[$name]) {
                Remove-Item -Path "Env:$name" -ErrorAction SilentlyContinue
            }
            else {
                Set-Item -Path "Env:$name" -Value $saved[$name]
            }
        }
    }
}

function Format-LauncherFailureOutput {
    param([object[]]$Output)
    $text = [string]::Join("`n", @($Output | ForEach-Object { $_.ToString() }))
    $text = $text -replace '(?i)(OPENCODE_(AUTH_CONTENT|SERVER_USERNAME|SERVER_PASSWORD)\s*=\s*)\S+', '$1<redacted>'
    $text = $text.Trim()
    if ([string]::IsNullOrWhiteSpace($text)) { return "<none>" }
    if ($text.Length -gt 4096) { return $text.Substring(0, 4096) + "...<truncated>" }
    return $text
}

function Clear-OpenCodeEnvironment {
    $names = @(Get-ChildItem Env: | Where-Object { $_.Name.StartsWith("OPENCODE_", [System.StringComparison]::OrdinalIgnoreCase) } | ForEach-Object { $_.Name })
    foreach ($name in $names) {
        Remove-Item -Path "Env:$name" -ErrorAction SilentlyContinue
    }
}

function Set-ProcessHomeEnvironment {
    param([string]$ProcessHomePath)
    $homeRoot = [System.IO.Path]::GetPathRoot($ProcessHomePath)
    if ([string]::IsNullOrWhiteSpace($homeRoot)) { throw "Unable to split isolated Windows OpenCode HOME into HOMEDRIVE/HOMEPATH." }
    if ($homeRoot.Length -ge 2 -and $homeRoot[1] -eq ':') {
        $homeDrive = $homeRoot.Substring(0, 2)
    }
    else {
        $homeDrive = $homeRoot.TrimEnd([char[]]@('\', '/'))
    }
    if ([string]::IsNullOrWhiteSpace($homeDrive)) { $homeDrive = $homeRoot }
    $homePath = $ProcessHomePath.Substring([Math]::Min($homeDrive.Length, $ProcessHomePath.Length))
    if ([string]::IsNullOrEmpty($homePath)) { $homePath = "\" }
    if ($homePath[0] -ne '\' -and $homePath[0] -ne '/') { $homePath = "\$homePath" }
    $env:HOME = $ProcessHomePath
    $env:USERPROFILE = $ProcessHomePath
    $env:HOMEDRIVE = $homeDrive
    $env:HOMEPATH = $homePath
}

function Initialize-WindowsProfilePaths {
    param([string]$Label)
    $localAppData = $env:LOCALAPPDATA
    if ([string]::IsNullOrWhiteSpace($localAppData)) { throw "LOCALAPPDATA is required for the Windows source-dev OpenCode profile." }
    $root = Join-Path $localAppData "OpenCodeAvalonia/$Label/sidecar-state"
    $config = Join-Path $root "config"
    $data = Join-Path $root "data"
    $cache = Join-Path $root "cache"
    $state = Join-Path $root "state"
    $profileHome = Join-Path $root "home"
    New-Item -ItemType Directory -Force -Path $config, $data, $cache, $state, $profileHome | Out-Null
    return [pscustomobject]@{
        Root = $root
        Config = $config
        Data = $data
        Cache = $cache
        State = $state
        ProfileHome = $profileHome
    }
}

function Set-WindowsProfileEnvironment {
    param([object]$ProfilePaths)
    Clear-OpenCodeEnvironment
    Set-ProcessHomeEnvironment -ProcessHomePath $ProfilePaths.ProfileHome
    $env:XDG_CONFIG_HOME = $ProfilePaths.Config
    $env:XDG_DATA_HOME = $ProfilePaths.Data
    $env:XDG_CACHE_HOME = $ProfilePaths.Cache
    $env:XDG_STATE_HOME = $ProfilePaths.State
    $env:OPENCODE_CONFIG_DIR = $ProfilePaths.Config
    $env:OPENCODE_DB = Join-Path $ProfilePaths.Data "opencode.db"
    $env:OPENCODE_PLUGIN_META_FILE = Join-Path $ProfilePaths.State "plugin-meta.json"
    $env:OPENCODE_AVALONIA_ENVIRONMENT_ROOT = $ProfilePaths.Root
    $env:OPENCODE_DISABLE_AUTOUPDATE = "1"
    return $ProfilePaths.ProfileHome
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
    $resolved = Invoke-LauncherHelper -HelperPath $launcherHelper -Arguments @("resolve-current", "--root", $targetDirectory) -Environment @{ OPENCODE_AVALONIA_ENVIRONMENT_ROOT = $profilePaths.Root }
    $opencode = $resolved["executablePath"]
    if ([string]::IsNullOrWhiteSpace($opencode)) {
        $keys = [string]::Join(",", @($resolved.Keys | Sort-Object))
        throw "Launcher helper did not return a Windows OpenCode executable path. target=$Target profileLabel=$profileLabel root=$targetDirectory helperKeys=$keys executablePathKeyPresent=$($resolved.ContainsKey('executablePath'))."
    }
    $profileHome = Set-WindowsProfileEnvironment -ProfilePaths $profilePaths
    Push-Location $profileHome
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
$managed = Invoke-LauncherHelper -HelperPath $launcherHelper -Arguments $managedArgs
$resolvedDistro = $managed["distro"]
$linuxOpencode = $managed["linuxExecutablePath"]
if ([string]::IsNullOrWhiteSpace($resolvedDistro) -or [string]::IsNullOrWhiteSpace($linuxOpencode) -or -not $linuxOpencode.StartsWith('/')) {
    $keys = [string]::Join(",", @($managed.Keys | Sort-Object))
    throw "Launcher helper did not return a managed WSL distro and Linux OpenCode executable path. target=$Target profileLabel=$profileLabel root=$targetDirectory helperKeys=$keys distroKeyPresent=$($managed.ContainsKey('distro')) linuxExecutablePathKeyPresent=$($managed.ContainsKey('linuxExecutablePath')) linuxExecutablePathEmpty=$([string]::IsNullOrWhiteSpace($linuxOpencode)) linuxExecutablePathRelative=$(-not [string]::IsNullOrWhiteSpace($linuxOpencode) -and -not $linuxOpencode.StartsWith('/'))."
}

$launchArgs = @("launch-managed-wsl", "--package-root", $targetDirectory, "--state-label", $profileLabel, "--target", $Target, "--resolved-distro", $resolvedDistro, "--linux-executable-path", $linuxOpencode)
$launchArgs += @("--")
$launchArgs += $OpenCodeArgs
& $launcherHelper @launchArgs
exit $LASTEXITCODE
