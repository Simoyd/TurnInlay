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
    $profileHome = Join-Path $root "home"
    New-Item -ItemType Directory -Force -Path $config, $data, $cache, $state, $profileHome | Out-Null
    Set-ProcessHomeEnvironment -ProcessHomePath $profileHome
    $env:XDG_CONFIG_HOME = $config
    $env:XDG_DATA_HOME = $data
    $env:XDG_CACHE_HOME = $cache
    $env:XDG_STATE_HOME = $state
    $env:OPENCODE_CONFIG_DIR = $config
    $env:OPENCODE_DB = Join-Path $data "opencode.db"
    $env:OPENCODE_PLUGIN_META_FILE = Join-Path $state "plugin-meta.json"
    $env:OPENCODE_AVALONIA_ENVIRONMENT_ROOT = $root
    $env:OPENCODE_DISABLE_AUTOUPDATE = "1"
    return $profileHome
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
    $profileHome = Set-WindowsProfileEnvironment -Label $profileLabel
    $resolved = Invoke-LauncherHelper -Arguments @("resolve-current", "--root", $targetDirectory)
    $opencode = $resolved["executablePath"]
    if ([string]::IsNullOrWhiteSpace($opencode)) {
        $keys = [string]::Join(",", @($resolved.Keys | Sort-Object))
        throw "Launcher helper did not return a Windows OpenCode executable path. target=$Target profileLabel=$profileLabel root=$targetDirectory helperKeys=$keys executablePathKeyPresent=$($resolved.ContainsKey('executablePath'))."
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

$managedArgs = @("resolve-managed-wsl", "--package-root", $targetDirectory, "--state-label", $profileLabel)
if (-not [string]::IsNullOrWhiteSpace($Distro)) { $managedArgs += @("--distro", $Distro) }
$managed = Invoke-LauncherHelper -Arguments $managedArgs
$resolvedDistro = $managed["distro"]
$linuxOpencode = $managed["linuxExecutablePath"]
if ([string]::IsNullOrWhiteSpace($resolvedDistro) -or [string]::IsNullOrWhiteSpace($linuxOpencode) -or -not $linuxOpencode.StartsWith('/')) {
    $keys = [string]::Join(",", @($managed.Keys | Sort-Object))
    throw "Launcher helper did not return a managed WSL distro and Linux OpenCode executable path. target=$Target profileLabel=$profileLabel root=$targetDirectory helperKeys=$keys distroKeyPresent=$($managed.ContainsKey('distro')) linuxExecutablePathKeyPresent=$($managed.ContainsKey('linuxExecutablePath')) linuxExecutablePathEmpty=$([string]::IsNullOrWhiteSpace($linuxOpencode)) linuxExecutablePathRelative=$(-not [string]::IsNullOrWhiteSpace($linuxOpencode) -and -not $linuxOpencode.StartsWith('/'))."
}

$launchArgs = @("launch-managed-wsl", "--package-root", $targetDirectory, "--state-label", $profileLabel, "--target", $Target, "--resolved-distro", $resolvedDistro, "--linux-executable-path", $linuxOpencode)
$launchArgs += @("--")
$launchArgs += $OpenCodeArgs
& dotnet run --project (Join-Path (Resolve-Path (Join-Path $PSScriptRoot "..")) "tools/OpenCodeAvalonia.OpenCodeLauncher/OpenCodeAvalonia.OpenCodeLauncher.csproj") -- @launchArgs
exit $LASTEXITCODE
