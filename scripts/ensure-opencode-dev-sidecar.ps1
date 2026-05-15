[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$TargetDir,

    [string]$Configuration = "Debug",

    [switch]$Force
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Write-Step {
    param([string]$Message)
    Write-Host "[OpenCode dev sidecar] $Message"
}

function Fail {
    param([string]$Message)
    throw "[OpenCode dev sidecar] $Message"
}

function Resolve-CommandPath {
    param([string]$Name)

    $command = Get-Command $Name -ErrorAction SilentlyContinue
    if ($null -eq $command -or [string]::IsNullOrWhiteSpace($command.Source)) {
        Fail "Required tool '$Name' was not found. Install it or set PATH so the DebugHost can build the repo-recorded OpenCode dev sidecar."
    }

    return $command.Source
}

function Get-GitFailureHint {
    param(
        [string]$Output,
        [string]$WorkingDirectory
    )

    if ($Output -notmatch "detected dubious ownership") {
        return ""
    }

    $suggestedPath = [regex]::Match($Output, "safe\.directory ['\`"](?<path>[^'\`"]+)['\`"]")
    $safePath = if ($suggestedPath.Success) {
        $suggestedPath.Groups["path"].Value
    }
    else {
        [System.IO.Path]::GetFullPath($WorkingDirectory).Replace("\", "/")
    }

    return "`nGit rejected this WSL checkout as dubious ownership from the current host. If you trust this checkout, run:`n  git config --global --add safe.directory `"$safePath`""
}

function Fail-ToolText {
    param(
        [string]$FailureMessage,
        [string]$FilePath,
        [string[]]$Arguments,
        [string]$WorkingDirectory,
        [object[]]$Output
    )

    $text = ($Output -join [Environment]::NewLine)
    $hint = if ([System.IO.Path]::GetFileNameWithoutExtension($FilePath) -eq "git") {
        Get-GitFailureHint $text $WorkingDirectory
    }
    else {
        ""
    }

    Fail "$FailureMessage Exit code: $LASTEXITCODE. Command: $FilePath $($Arguments -join ' '). Output: $text$hint"
}

function ConvertTo-ComparablePath {
    param([string]$Path)

    $fullPath = [System.IO.Path]::GetFullPath($Path)
    $root = [System.IO.Path]::GetPathRoot($fullPath)
    if ($root -match "^[A-Za-z]:\\") {
        $driveName = $root.Substring(0, 1)
        $drive = Get-PSDrive -Name $driveName -PSProvider FileSystem -ErrorAction SilentlyContinue
        if ($null -ne $drive -and -not [string]::IsNullOrWhiteSpace($drive.DisplayRoot)) {
            $fullPath = Join-Path $drive.DisplayRoot $fullPath.Substring($root.Length)
        }
    }

    return $fullPath.Replace("\", "/").TrimEnd("/").ToLowerInvariant()
}

function Copy-DirectoryContents {
    param(
        [string]$SourceRoot,
        [string]$DestinationRoot,
        [string[]]$ExcludedNames
    )

    foreach ($item in Get-ChildItem -LiteralPath $SourceRoot -Force) {
        if ($ExcludedNames -contains $item.Name) {
            continue
        }

        $destination = Join-Path $DestinationRoot $item.Name
        if ($item.PSIsContainer) {
            New-Item -ItemType Directory -Force -Path $destination | Out-Null
            Copy-DirectoryContents $item.FullName $destination $ExcludedNames
            continue
        }

        Copy-Item -LiteralPath $item.FullName -Destination $destination -Force
    }
}

function Copy-UpstreamForWindowsBunBuild {
    param(
        [string]$SourceRoot,
        [string]$IdentityHash
    )

    if (-not [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) {
        return $SourceRoot
    }

    $tempRoot = $env:TEMP
    if ([string]::IsNullOrWhiteSpace($tempRoot)) {
        $tempRoot = $env:TMP
    }

    if ([string]::IsNullOrWhiteSpace($tempRoot)) {
        $tempRoot = Join-Path $env:USERPROFILE "AppData/Local/Temp"
    }

    $shortHash = $IdentityHash.Substring(0, [Math]::Min(16, $IdentityHash.Length))
    $buildRoot = Join-Path (Join-Path (Join-Path $tempRoot "oca-b") $shortHash) "s"
    Write-Step "Copying upstream/opencode to Windows-local Bun build workspace: $buildRoot"

    if (Test-Path -LiteralPath $buildRoot) {
        Remove-Item -LiteralPath $buildRoot -Recurse -Force
    }

    New-Item -ItemType Directory -Force -Path $buildRoot | Out-Null

    Copy-DirectoryContents $SourceRoot $buildRoot @(".git", "node_modules", "dist", ".turbo", ".sst", ".artifacts")

    return $buildRoot
}

function Invoke-Tool {
    param(
        [string]$FilePath,
        [string[]]$Arguments,
        [string]$WorkingDirectory,
        [hashtable]$Environment = @{},
        [string]$FailureMessage = "Command failed."
    )

    $previousLocation = Get-Location
    $previousValues = @{}
    try {
        Set-Location $WorkingDirectory
        foreach ($key in $Environment.Keys) {
            $previousValues[$key] = [Environment]::GetEnvironmentVariable($key, "Process")
            [Environment]::SetEnvironmentVariable($key, [string]$Environment[$key], "Process")
        }

        & $FilePath @Arguments
        if ($LASTEXITCODE -ne 0) {
            Fail "$FailureMessage Exit code: $LASTEXITCODE. Command: $FilePath $($Arguments -join ' ')"
        }
    }
    finally {
        foreach ($key in $Environment.Keys) {
            [Environment]::SetEnvironmentVariable($key, $previousValues[$key], "Process")
        }

        Set-Location $previousLocation
    }
}

function Invoke-ToolText {
    param(
        [string]$FilePath,
        [string[]]$Arguments,
        [string]$WorkingDirectory,
        [string]$FailureMessage = "Command failed."
    )

    $previousLocation = Get-Location
    try {
        Set-Location $WorkingDirectory
        $output = & $FilePath @Arguments 2>&1
        if ($LASTEXITCODE -ne 0) {
            Fail-ToolText -FailureMessage $FailureMessage -FilePath $FilePath -Arguments $Arguments -WorkingDirectory $WorkingDirectory -Output $output
        }

        return ($output -join [Environment]::NewLine).Trim()
    }
    finally {
        Set-Location $previousLocation
    }
}

function Get-FileSha256 {
    param([string]$Path)

    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        Fail "Expected file does not exist: '$Path'."
    }

    return (Get-FileHash -Algorithm SHA256 -LiteralPath $Path).Hash.ToUpperInvariant()
}

function Get-StringSha256 {
    param([string]$Text)

    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $bytes = [System.Text.Encoding]::UTF8.GetBytes($Text)
        $hash = $sha.ComputeHash($bytes)
        return ([BitConverter]::ToString($hash)).Replace("-", "").ToUpperInvariant()
    }
    finally {
        $sha.Dispose()
    }
}

function Get-CurrentRid {
    $os = if ([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) {
        "win"
    }
    elseif ([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Linux)) {
        "linux"
    }
    elseif ([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::OSX)) {
        "osx"
    }
    else {
        $null
    }

    $arch = switch ([System.Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture.ToString()) {
        "X64" { "x64" }
        "Arm64" { "arm64" }
        default { $null }
    }

    if ($null -eq $os -or $null -eq $arch) {
        Fail "The current platform '$([System.Runtime.InteropServices.RuntimeInformation]::RuntimeIdentifier)' does not have known dev sidecar metadata."
    }

    return "$os-$arch"
}

function Get-SidecarLayout {
    param([string]$Rid)

    switch ($Rid) {
        "win-x64" { return @{ DistName = "opencode-windows-x64-baseline"; ExecutableName = "opencode.exe" } }
        "win-arm64" { return @{ DistName = "opencode-windows-arm64"; ExecutableName = "opencode.exe" } }
        "linux-x64" { return @{ DistName = "opencode-linux-x64-baseline"; ExecutableName = "opencode" } }
        "linux-arm64" { return @{ DistName = "opencode-linux-arm64"; ExecutableName = "opencode" } }
        "osx-x64" { return @{ DistName = "opencode-darwin-x64-baseline"; ExecutableName = "opencode" } }
        "osx-arm64" { return @{ DistName = "opencode-darwin-arm64"; ExecutableName = "opencode" } }
        default { Fail "Unsupported dev sidecar RID '$Rid'." }
    }
}

function ConvertTo-CanonicalJson {
    param([object]$Value)
    return ($Value | ConvertTo-Json -Depth 12 -Compress)
}

function Test-StampCurrent {
    param(
        [string]$StampPath,
        [string]$ExecutablePath,
        [string]$IdentityHash
    )

    if (-not (Test-Path -LiteralPath $StampPath -PathType Leaf) -or -not (Test-Path -LiteralPath $ExecutablePath -PathType Leaf)) {
        return $false
    }

    try {
        $stamp = Get-Content -LiteralPath $StampPath -Raw | ConvertFrom-Json
        if ($stamp.identityHash -ne $IdentityHash) {
            return $false
        }

        $currentHash = Get-FileSha256 $ExecutablePath
        return $stamp.cache.executableSha256 -eq $currentHash
    }
    catch {
        return $false
    }
}

function Copy-SidecarToAppLocal {
    param(
        [string]$CacheExecutable,
        [string]$AppLocalExecutable,
        [object]$Stamp
    )

    $copyRequired = $true
    if (Test-Path -LiteralPath $AppLocalExecutable -PathType Leaf) {
        $copyRequired = (Get-FileSha256 $CacheExecutable) -ne (Get-FileSha256 $AppLocalExecutable)
    }

    $appLocalDirectory = Split-Path -Parent $AppLocalExecutable
    New-Item -ItemType Directory -Force -Path $appLocalDirectory | Out-Null
    if ($copyRequired) {
        Copy-Item -LiteralPath $CacheExecutable -Destination $AppLocalExecutable -Force
        Write-Step "Refreshed app-local sidecar: $AppLocalExecutable"
    }
    else {
        Write-Step "App-local sidecar is current: $AppLocalExecutable"
    }

    Ensure-ExecutablePermission $AppLocalExecutable

    $appStamp = [ordered]@{
        schemaVersion = $Stamp.schemaVersion
        copiedAtUtc = [DateTimeOffset]::UtcNow.ToString("O")
        identityHash = $Stamp.identityHash
        identity = $Stamp.identity
        cache = $Stamp.cache
        appLocal = [ordered]@{
            executablePath = $AppLocalExecutable
            executableSha256 = Get-FileSha256 $AppLocalExecutable
        }
    }
    ConvertTo-CanonicalJson $appStamp | Set-Content -LiteralPath (Join-Path $appLocalDirectory "opencode-dev-sidecar.stamp.json") -Encoding UTF8
}

function Ensure-ExecutablePermission {
    param([string]$Path)

    if ([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) {
        return
    }

    $chmod = Get-Command "chmod" -ErrorAction SilentlyContinue
    if ($null -eq $chmod -or [string]::IsNullOrWhiteSpace($chmod.Source)) {
        Fail "Required tool 'chmod' was not found. It is needed to mark the dev sidecar executable on this platform."
    }

    Invoke-Tool $chmod.Source @("+x", $Path) $repoRoot @{} "Unable to mark the dev sidecar executable."
}

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$normalizedTargetDir = $TargetDir.Trim().Trim('"')
$targetDirectory = [System.IO.Path]::GetFullPath($normalizedTargetDir)
$gitPath = Resolve-CommandPath "git"

$actualRepoRoot = Invoke-ToolText $gitPath @("rev-parse", "--show-toplevel") $repoRoot "Unable to verify the OpenCodeAvalonia repository root."
if ((ConvertTo-ComparablePath $actualRepoRoot) -ne (ConvertTo-ComparablePath $repoRoot)) {
    Fail "Script resolved repo root '$repoRoot', but git reported '$actualRepoRoot'."
}

$upstreamRoot = Join-Path $repoRoot "upstream/opencode"
Write-Step "Ensuring upstream/opencode submodule is initialized at the parent-recorded gitlink."
Invoke-Tool $gitPath @("submodule", "update", "--init", "--", "upstream/opencode") $repoRoot @{} "Unable to initialize or update upstream/opencode."

if (-not (Test-Path -LiteralPath (Join-Path $upstreamRoot "package.json") -PathType Leaf) -or -not (Test-Path -LiteralPath (Join-Path $upstreamRoot "bun.lock") -PathType Leaf)) {
    Fail "The upstream/opencode checkout is missing package.json or bun.lock after submodule initialization."
}

$trackedChanges = Invoke-ToolText $gitPath @("status", "--porcelain", "--untracked-files=no") $upstreamRoot "Unable to inspect upstream/opencode status."
if (-not [string]::IsNullOrWhiteSpace($trackedChanges)) {
    Fail "upstream/opencode has tracked local changes. Commit/revert them or use the explicit dev-source launch path before building a repo-recorded dev sidecar."
}

$parentGitlink = Invoke-ToolText $gitPath @("rev-parse", "HEAD:upstream/opencode") $repoRoot "Unable to read the parent-recorded upstream/opencode gitlink."
$upstreamCommit = Invoke-ToolText $gitPath @("rev-parse", "HEAD") $upstreamRoot "Unable to read upstream/opencode HEAD."
if ($parentGitlink -ne $upstreamCommit) {
    Fail "upstream/opencode HEAD '$upstreamCommit' does not match parent gitlink '$parentGitlink'. Run git submodule update --init upstream/opencode."
}

$rid = Get-CurrentRid
$layout = Get-SidecarLayout $rid
$devVersion = $env:OPENCODE_AVALONIA_DEV_SIDECAR_VERSION
if ([string]::IsNullOrWhiteSpace($devVersion)) {
    $devVersion = "1.14.24-avalonia.dev"
}

$packageJsonPath = Join-Path $upstreamRoot "packages/opencode/package.json"
$packageJson = Get-Content -LiteralPath $packageJsonPath -Raw | ConvertFrom-Json
$upstreamPackageVersion = [string]$packageJson.version
$installCommand = "bun install --frozen-lockfile --ignore-scripts"
$buildCommand = "OPENCODE_VERSION=$devVersion bun run build --single --baseline --skip-install"
$scriptPath = $PSCommandPath
$buildScriptPath = Join-Path $upstreamRoot "packages/opencode/script/build.ts"

$identity = [ordered]@{
    schemaVersion = 1
    devVersion = $devVersion
    runtimeIdentifier = $rid
    configuration = $Configuration
    parentGitlink = $parentGitlink
    upstreamCommit = $upstreamCommit
    upstreamPackageVersion = $upstreamPackageVersion
    distName = $layout.DistName
    executableName = $layout.ExecutableName
    installCommand = $installCommand
    buildCommand = $buildCommand
    inputs = [ordered]@{
        rootPackageJsonSha256 = Get-FileSha256 (Join-Path $upstreamRoot "package.json")
        opencodePackageJsonSha256 = Get-FileSha256 $packageJsonPath
        bunLockSha256 = Get-FileSha256 (Join-Path $upstreamRoot "bun.lock")
        upstreamBuildScriptSha256 = Get-FileSha256 $buildScriptPath
        ensureScriptSha256 = Get-FileSha256 $scriptPath
    }
}
$identityJson = ConvertTo-CanonicalJson $identity
$identityHash = Get-StringSha256 $identityJson

$cacheRoot = Join-Path (Join-Path (Join-Path $repoRoot "artifacts/opencode-sidecars/dev") $devVersion) $rid
$cacheNativeDirectory = Join-Path (Join-Path (Join-Path $cacheRoot "runtimes") $rid) "native"
$cacheExecutable = Join-Path $cacheNativeDirectory $layout.ExecutableName
$stampPath = Join-Path $cacheRoot "opencode-dev-sidecar.stamp.json"
$appLocalExecutable = Join-Path (Join-Path (Join-Path $targetDirectory "runtimes") $rid) (Join-Path "native" $layout.ExecutableName)

if (-not $Force -and (Test-StampCurrent $stampPath $cacheExecutable $identityHash)) {
    $stamp = Get-Content -LiteralPath $stampPath -Raw | ConvertFrom-Json
    Write-Step "Cached sidecar is current for $rid at $cacheExecutable"
    Copy-SidecarToAppLocal $cacheExecutable $appLocalExecutable $stamp
    return
}

$bunBuildRoot = Copy-UpstreamForWindowsBunBuild $upstreamRoot $identityHash
$bunPackageRoot = Join-Path $bunBuildRoot "packages/opencode"
$bunPath = Resolve-CommandPath "bun"
$bunVersion = Invoke-ToolText $bunPath @("--version") $repoRoot "Unable to run bun --version."
Write-Step "Building dev sidecar for $rid from upstream commit $upstreamCommit with Bun $bunVersion."

Invoke-Tool $bunPath @("install", "--frozen-lockfile", "--ignore-scripts") $bunBuildRoot @{} "Bun dependency install failed."
Invoke-Tool $bunPath @("run", "build", "--single", "--baseline", "--skip-install") $bunPackageRoot @{ OPENCODE_VERSION = $devVersion } "OpenCode sidecar build failed."

$builtExecutable = Join-Path (Join-Path (Join-Path $bunPackageRoot "dist") $layout.DistName) (Join-Path "bin" $layout.ExecutableName)
if (-not (Test-Path -LiteralPath $builtExecutable -PathType Leaf)) {
    Fail "The OpenCode build completed but did not produce the exact expected current-RID custom sidecar executable '$builtExecutable'. Official or wrong-RID sidecars are not accepted as fallbacks."
}

$builtVersion = Invoke-ToolText $builtExecutable @("--version") $repoRoot "Unable to run the built custom sidecar for version validation."
if ($builtVersion -ne $devVersion) {
    Fail "The built sidecar reported version '$builtVersion', but the custom sidecar workflow requires '$devVersion'."
}

New-Item -ItemType Directory -Force -Path $cacheNativeDirectory | Out-Null
Copy-Item -LiteralPath $builtExecutable -Destination $cacheExecutable -Force
Ensure-ExecutablePermission $cacheExecutable
$cacheHash = Get-FileSha256 $cacheExecutable
$stamp = [ordered]@{
    schemaVersion = 1
    generatedAtUtc = [DateTimeOffset]::UtcNow.ToString("O")
    identityHash = $identityHash
    identity = $identity
    tools = [ordered]@{
        gitPath = $gitPath
        bunPath = $bunPath
        bunVersion = $bunVersion
    }
    cache = [ordered]@{
        root = $cacheRoot
        executablePath = $cacheExecutable
        executableSha256 = $cacheHash
        version = $builtVersion
    }
}

New-Item -ItemType Directory -Force -Path $cacheRoot | Out-Null
ConvertTo-CanonicalJson $stamp | Set-Content -LiteralPath $stampPath -Encoding UTF8
Write-Step "Wrote dev sidecar stamp: $stampPath"
Copy-SidecarToAppLocal $cacheExecutable $appLocalExecutable $stamp
