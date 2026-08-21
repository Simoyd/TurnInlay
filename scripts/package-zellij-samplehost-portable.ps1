param(
    [Parameter(Position = 0)]
    [string]$ReleaseId,
    [string]$RuntimeIdentifier = "win-x64",
    [string]$Configuration = "Release",
    [string]$Channel = "local-alpha",
    [switch]$AllowDevOverrides,
    [switch]$SkipPublish,
    [switch]$SkipSidecarEnsure
)

$ErrorActionPreference = "Stop"

function Assert-ReleaseId {
    param(
        [AllowNull()][string]$Value
    )

    $message = "Release ID is required as the first argument. Input is normalized to lowercase before validation/use; after normalization it must be 1..64 chars of lowercase ASCII letters, digits, '.', '_', or '-', start with a letter/digit, not end with '.', not be '.' or '..', not be 'source-dev', and not be a Windows reserved device name such as CON, PRN, AUX, NUL, COM1-COM9, or LPT1-LPT9 including extensions."
    if ([string]::IsNullOrEmpty($Value)) {
        throw $message
    }

    if ($Value -notmatch '^[a-z0-9][a-z0-9._-]{0,63}$' -or $Value.EndsWith('.', [System.StringComparison]::Ordinal) -or [string]::Equals($Value, 'source-dev', [System.StringComparison]::Ordinal)) {
        throw $message
    }

    $reservedDeviceNames = @('con', 'prn', 'aux', 'nul', 'com1', 'com2', 'com3', 'com4', 'com5', 'com6', 'com7', 'com8', 'com9', 'lpt1', 'lpt2', 'lpt3', 'lpt4', 'lpt5', 'lpt6', 'lpt7', 'lpt8', 'lpt9')
    $baseName = $Value.Split('.')[0]
    foreach ($reservedDeviceName in $reservedDeviceNames) {
        if ([string]::Equals($baseName, $reservedDeviceName, [System.StringComparison]::OrdinalIgnoreCase)) {
            throw $message
        }
    }

    return $Value
}

$normalizedReleaseId = if ($null -eq $ReleaseId) { $null } else { $ReleaseId.ToLowerInvariant() }
$InstallId = Assert-ReleaseId -Value $normalizedReleaseId
$RuntimeIdentifier = if ($null -eq $RuntimeIdentifier) { $null } else { $RuntimeIdentifier.ToLowerInvariant() }

if ($RuntimeIdentifier -ne "win-x64") {
    throw "This local/manual alpha portable packaging route supports only win-x64."
}
if ($SkipSidecarEnsure) {
    throw "SkipSidecarEnsure cannot produce a portable package. Use the WSL/Linux app-only inspection route when Windows sidecar staging is unavailable."
}
$isWindows = [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)
if (-not $isWindows) {
    throw "Portable sidecar staging requires a Windows host process. Use scripts/package-zellij-samplehost-portable.sh for app-only inspection output."
}

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$project = Join-Path $repoRoot "samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj"
$launcherHelperProject = Join-Path $repoRoot "tools/OpenCodeAvalonia.OpenCodeLauncher/OpenCodeAvalonia.OpenCodeLauncher.csproj"
$artifactsRoot = Join-Path $repoRoot "artifacts/portable-zellij"
$publishRoot = Join-Path $artifactsRoot "publish/$RuntimeIdentifier"
$packageRoot = Join-Path $artifactsRoot "package/$RuntimeIdentifier"
New-Item -ItemType Directory -Force -Path $artifactsRoot, $packageRoot | Out-Null

$versionXml = [xml](Get-Content -Raw (Join-Path $repoRoot "Directory.Build.props"))
$appVersion = $versionXml.Project.PropertyGroup.OpenCodeAvaloniaPackageVersion | Select-Object -First 1
if ([string]::IsNullOrWhiteSpace($appVersion)) { $appVersion = "0.1.0-preview.1" }

$commit = (& git -C $repoRoot rev-parse HEAD).Trim()
$shortCommit = (& git -C $repoRoot rev-parse --short=12 HEAD).Trim()
$dirty = -not [string]::IsNullOrWhiteSpace((& git -C $repoRoot status --porcelain))
$artifactKind = if ($dirty -or $AllowDevOverrides) { "dev-snapshot" } else { "local-alpha" }
$zipName = "opencodeavalonia-$InstallId.$RuntimeIdentifier.zip"
$zipPath = Join-Path $artifactsRoot $zipName
$zipChecksumPath = Join-Path $artifactsRoot "$zipName.sha256"

function Format-CommandForError {
    param(
        [Parameter(Mandatory = $true)][string]$FilePath,
        [string[]]$Arguments = @()
    )

    $displayArguments = @()
    foreach ($argument in $Arguments) {
        if ($null -eq $argument) {
            $displayArguments += "<null>"
        } elseif ($argument.IndexOfAny([char[]]@(' ', "`t")) -ge 0) {
            $displayArguments += '"' + $argument.Replace('"', '\"') + '"'
        } else {
            $displayArguments += $argument
        }
    }

    if ($displayArguments.Count -eq 0) {
        return $FilePath
    }

    return "$FilePath $($displayArguments -join ' ')"
}

function Invoke-CheckedCommand {
    param(
        [Parameter(Mandatory = $true)][string]$StepName,
        [Parameter(Mandatory = $true)][string]$FilePath,
        [string[]]$Arguments = @()
    )

    $commandDisplay = Format-CommandForError -FilePath $FilePath -Arguments $Arguments
    Write-Host "Running ${StepName}: $commandDisplay"
    & $FilePath @Arguments
    $exitCode = $LASTEXITCODE
    if ($null -eq $exitCode) {
        $exitCode = 0
    }

    if ($exitCode -ne 0) {
        throw "$StepName failed with exit code $exitCode. Command: $commandDisplay"
    }
}

function Write-DiagnosticPathStatus {
    param(
        [Parameter(Mandatory = $true)][string]$Label,
        [Parameter(Mandatory = $true)][string]$Path
    )

    $exists = Test-Path -Path $Path
    [Console]::Error.WriteLine("  ${Label}: $Path (exists: $exists)")
}

function Write-LauncherPublishFailureContext {
    $launcherProjectDirectory = Split-Path -Parent $launcherHelperProject
    [Console]::Error.WriteLine("Launcher helper publish failed; diagnostic paths:")
    Write-DiagnosticPathStatus -Label "launcher project" -Path $launcherHelperProject
    Write-DiagnosticPathStatus -Label "launcher bin RID folder" -Path (Join-Path $launcherProjectDirectory "bin/$Configuration/net10.0/$RuntimeIdentifier")
    Write-DiagnosticPathStatus -Label "launcher obj RID folder" -Path (Join-Path $launcherProjectDirectory "obj/$Configuration/net10.0/$RuntimeIdentifier")
    Write-DiagnosticPathStatus -Label "package publish root" -Path $publishRoot
}

function Get-PortableRelativePath {
    param(
        [Parameter(Mandatory = $true)][string]$BasePath,
        [Parameter(Mandatory = $true)][string]$TargetPath
    )

    $baseFull = [System.IO.Path]::GetFullPath($BasePath)
    $targetFull = [System.IO.Path]::GetFullPath($TargetPath)
    $baseRoot = [System.IO.Path]::GetPathRoot($baseFull)
    $targetRoot = [System.IO.Path]::GetPathRoot($targetFull)
    if (-not [string]::Equals($baseRoot, $targetRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
        return $targetFull
    }

    if (-not ($baseFull.EndsWith([System.IO.Path]::DirectorySeparatorChar.ToString(), [System.StringComparison]::Ordinal) -or
        $baseFull.EndsWith([System.IO.Path]::AltDirectorySeparatorChar.ToString(), [System.StringComparison]::Ordinal))) {
        $baseFull = $baseFull + [System.IO.Path]::DirectorySeparatorChar
    }

    $baseUri = New-Object System.Uri -ArgumentList $baseFull
    $targetUri = New-Object System.Uri -ArgumentList $targetFull
    $relativeUri = $baseUri.MakeRelativeUri($targetUri)
    $relative = [System.Uri]::UnescapeDataString($relativeUri.ToString())
    return $relative.Replace('/', [System.IO.Path]::DirectorySeparatorChar)
}

function Assert-RequiredAppFiles {
    $required = @(
        "OpenCodeAvalonia.ZellijSampleHost.exe",
        "OpenCodeAvalonia.ZellijSampleHost.dll",
        "OpenCodeAvalonia.ZellijSampleHost.deps.json",
        "OpenCodeAvalonia.ZellijSampleHost.runtimeconfig.json",
        "OpenCodeAvalonia.OpenCodeLauncher.exe",
        "OpenCodeAvalonia.OpenCodeLauncher.dll",
        "OpenCodeAvalonia.OpenCodeLauncher.deps.json",
        "OpenCodeAvalonia.OpenCodeLauncher.runtimeconfig.json",
        "opencode-package-windows.cmd",
        "opencode-package-wsl.cmd",
        "open-opencode-package.ps1"
    )
    $missing = [System.Collections.Generic.List[string]]::new()
    foreach ($name in $required) {
        $path = Join-Path $publishRoot $name
        if (-not (Test-Path -Path $path -PathType Leaf)) {
            $missing.Add($path)
        }
    }
    if ($missing.Count -gt 0) {
        $missing | ForEach-Object { [Console]::Error.WriteLine("Publish folder is missing required app file: $_") }
        throw "Publish folder is incomplete. Re-run without -SkipPublish to create a fresh app publish output."
    }
}

function Assert-FrameworkDependentPackage {
    $runtimePackPattern = 'runtimepack\.Microsoft\.(?:NETCore|WindowsDesktop)\.App\.Runtime\.'
    $runtimeSentinelNames = [System.Collections.Generic.HashSet[string]]::new(
        [string[]]@('coreclr.dll', 'clrjit.dll', 'hostfxr.dll', 'hostpolicy.dll', 'System.Private.CoreLib.dll', 'createdump.exe'),
        [System.StringComparer]::OrdinalIgnoreCase)
    $apps = @('OpenCodeAvalonia.ZellijSampleHost', 'OpenCodeAvalonia.OpenCodeLauncher')
    $violations = [System.Collections.Generic.List[string]]::new()

    foreach ($app in $apps) {
        $depsPath = Join-Path $publishRoot "$app.deps.json"
        $runtimeConfigPath = Join-Path $publishRoot "$app.runtimeconfig.json"
        try {
            $depsText = Get-Content -Raw $depsPath
            if ([System.Text.RegularExpressions.Regex]::IsMatch($depsText, $runtimePackPattern, [System.Text.RegularExpressions.RegexOptions]::IgnoreCase)) {
                $violations.Add("$(Split-Path -Leaf $depsPath) references a bundled .NET runtime pack; publish must be framework-dependent")
            }
        } catch {
            $violations.Add("could not read $(Get-PortableRelativePath $publishRoot $depsPath): $($_.Exception.Message)")
        }

        try {
            $runtimeConfig = Get-Content -Raw $runtimeConfigPath | ConvertFrom-Json
        } catch {
            $violations.Add("could not parse $(Get-PortableRelativePath $publishRoot $runtimeConfigPath): $($_.Exception.Message)")
            continue
        }

        $runtimeOptionsProperty = $runtimeConfig.PSObject.Properties['runtimeOptions']
        if ($null -eq $runtimeOptionsProperty -or $null -eq $runtimeOptionsProperty.Value) {
            $violations.Add("$(Split-Path -Leaf $runtimeConfigPath) is missing runtimeOptions")
            continue
        }

        $runtimeOptions = $runtimeOptionsProperty.Value
        if ($null -ne $runtimeOptions.PSObject.Properties['includedFrameworks']) {
            $violations.Add("$(Split-Path -Leaf $runtimeConfigPath) contains includedFrameworks self-contained metadata")
        }

        $frameworkProperty = $runtimeOptions.PSObject.Properties['framework']
        $frameworksProperty = $runtimeOptions.PSObject.Properties['frameworks']
        $hasFramework = $false
        if ($null -ne $frameworkProperty -and $null -ne $frameworkProperty.Value) {
            $hasFramework = $true
        }

        $hasFrameworks = $false
        if ($null -ne $frameworksProperty -and $null -ne $frameworksProperty.Value) {
            $frameworks = @($frameworksProperty.Value)
            $hasFrameworks = $frameworks.Count -gt 0
        }

        if (-not $hasFramework -and -not $hasFrameworks) {
            $violations.Add("$(Split-Path -Leaf $runtimeConfigPath) does not declare runtimeOptions.framework or runtimeOptions.frameworks for installed .NET")
        }
    }

    Get-ChildItem -Path $publishRoot -Recurse -File | ForEach-Object {
        if ($runtimeSentinelNames.Contains($_.Name)) {
            $relative = (Get-PortableRelativePath $publishRoot $_.FullName).Replace('\', '/')
            $violations.Add("packaged .NET runtime sentinel file is not allowed in a framework-dependent package: $relative")
        }
    }

    if ($violations.Count -gt 0) {
        $violations | ForEach-Object { [Console]::Error.WriteLine($_) }
        throw "Framework-dependent package validation failed."
    }
}

function Add-MissingRequiredFile {
    param(
        [System.Collections.Generic.List[string]]$Missing,
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][string]$Description
    )

    # Windows PowerShell 5.1 rejects an empty collection bound to a mandatory
    # parameter, which is the success-path state for this accumulator.
    if ($null -eq $Missing) {
        throw "Internal packaging assertion error: missing sidecar asset accumulator was not provided."
    }

    if (-not (Test-Path -Path $Path -PathType Leaf)) {
        $Missing.Add("${Description}: $Path")
        return
    }

    $item = Get-Item -Path $Path
    if ($item.Length -le 0) {
        $Missing.Add("${Description} is empty: $Path")
    }
}

function Get-RequiredJsonPropertyValue {
    param(
        [Parameter(Mandatory = $true)]$InputObject,
        [Parameter(Mandatory = $true)][string]$PropertyName,
        [Parameter(Mandatory = $true)][string]$SourcePath
    )

    $property = $InputObject.PSObject.Properties[$PropertyName]
    if ($null -eq $property -or $null -eq $property.Value) {
        throw "Sidecar stamp '$SourcePath' is missing required property '$PropertyName'."
    }

    return $property.Value
}

function Sanitize-AppLocalSidecarStamp {
    param(
        [Parameter(Mandatory = $true)][string]$Path
    )

    if (-not (Test-Path -Path $Path -PathType Leaf)) {
        throw "SidecarEnsure did not write the expected app-local sidecar stamp: $Path"
    }

    $stamp = Get-Content -Raw $Path | ConvertFrom-Json
    $cache = Get-RequiredJsonPropertyValue -InputObject $stamp -PropertyName "cache" -SourcePath $Path
    $appLocal = Get-RequiredJsonPropertyValue -InputObject $stamp -PropertyName "appLocal" -SourcePath $Path
    $sanitized = [ordered]@{
        schemaVersion = Get-RequiredJsonPropertyValue -InputObject $stamp -PropertyName "schemaVersion" -SourcePath $Path
        copiedAtUtc = Get-RequiredJsonPropertyValue -InputObject $stamp -PropertyName "copiedAtUtc" -SourcePath $Path
        identityHash = Get-RequiredJsonPropertyValue -InputObject $stamp -PropertyName "identityHash" -SourcePath $Path
        identity = Get-RequiredJsonPropertyValue -InputObject $stamp -PropertyName "identity" -SourcePath $Path
        cache = [ordered]@{
            version = Get-RequiredJsonPropertyValue -InputObject $cache -PropertyName "version" -SourcePath $Path
        }
        appLocal = [ordered]@{
            executableSha256 = Get-RequiredJsonPropertyValue -InputObject $appLocal -PropertyName "executableSha256" -SourcePath $Path
        }
    }

    $json = $sanitized | ConvertTo-Json -Depth 20 -Compress
    [System.IO.File]::WriteAllText($Path, $json, [System.Text.UTF8Encoding]::new($false))
}

function Assert-DetachedAuthority {
    param(
        [Parameter(Mandatory = $true)][string]$AuthorityPath,
        [Parameter(Mandatory = $true)][string]$RuntimeIdentifierValue,
        [Parameter(Mandatory = $true)][string]$ExpectedVersion,
        [Parameter(Mandatory = $true)][string]$ExpectedSourceCommit,
        [Parameter(Mandatory = $true)][string]$ExpectedExecutableSha256
    )

    $authority = Get-Content -Raw $AuthorityPath | ConvertFrom-Json
    if ($authority.schemaVersion -ne 1 -or
        -not [string]::Equals([string]$authority.devVersion, $ExpectedVersion, [System.StringComparison]::Ordinal) -or
        -not [string]::Equals([string]$authority.runtimeIdentifier, $RuntimeIdentifierValue, [System.StringComparison]::Ordinal) -or
        -not [string]::Equals([string]$authority.sourceCommit, $ExpectedSourceCommit, [System.StringComparison]::Ordinal) -or
        -not [string]::Equals([string]$authority.executableSha256, $ExpectedExecutableSha256, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Detached sidecar authority '$AuthorityPath' does not match the staged exact sidecar bytes and identity."
    }
}

function Assert-StagedSidecarAssets {
    param(
        [Parameter(Mandatory = $true)][bool]$RequireManagedWslPackage
    )

    $missing = [System.Collections.Generic.List[string]]::new()

    if ($RuntimeIdentifier -eq "win-x64") {
        $windowsSidecarDirectory = Join-Path $publishRoot "runtimes/$RuntimeIdentifier/native"
        Add-MissingRequiredFile -Missing $missing -Path (Join-Path $windowsSidecarDirectory "opencode.exe") -Description "Windows current-RID app-local sidecar executable"
        Add-MissingRequiredFile -Missing $missing -Path (Join-Path $windowsSidecarDirectory "opencode-dev-sidecar.stamp.json") -Description "Windows current-RID app-local sidecar stamp"
        Add-MissingRequiredFile -Missing $missing -Path (Join-Path $publishRoot "opencode-dev-sidecar.$RuntimeIdentifier.authority.json") -Description "Windows current-RID detached sidecar authority"
    } else {
        $windowsSidecarDirectory = Join-Path $publishRoot "runtimes/$RuntimeIdentifier/native"
        $windowsSidecars = @()
        if (Test-Path -Path $windowsSidecarDirectory -PathType Container) {
            $windowsSidecars = @(Get-ChildItem -Path $windowsSidecarDirectory -File -Filter "opencode*")
        }
        if ($windowsSidecars.Count -eq 0) {
            $missing.Add("Current-RID app-local sidecar under ${windowsSidecarDirectory}: expected opencode* file")
        }
    }

    if ($RequireManagedWslPackage) {
        $managedWslPackageDirectory = Join-Path $publishRoot "runtimes/linux-x64/native"
        Add-MissingRequiredFile -Missing $missing -Path (Join-Path $managedWslPackageDirectory "opencode-linux-x64-baseline.tar.gz") -Description "Managed Ubuntu WSL linux-x64 sidecar package archive"
        Add-MissingRequiredFile -Missing $missing -Path (Join-Path $managedWslPackageDirectory "opencode-wsl-sidecar.manifest.json") -Description "Managed Ubuntu WSL linux-x64 sidecar package manifest"
        Add-MissingRequiredFile -Missing $missing -Path (Join-Path $publishRoot "opencode-dev-sidecar.linux-x64.authority.json") -Description "Managed Ubuntu WSL linux-x64 detached sidecar authority"
    }

    if ($missing.Count -gt 0) {
        $missing | ForEach-Object { [Console]::Error.WriteLine("Missing required sidecar asset: $_") }
        throw "Sidecar staging is incomplete. Refusing to write package marker or ZIP; rerun without -SkipSidecarEnsure on Windows and resolve the SidecarEnsure failure above."
    }

    $windowsExecutablePath = Join-Path $publishRoot "runtimes/$RuntimeIdentifier/native/opencode.exe"
    $windowsStampPath = Join-Path $publishRoot "runtimes/$RuntimeIdentifier/native/opencode-dev-sidecar.stamp.json"
    $windowsStamp = Get-Content -Raw $windowsStampPath | ConvertFrom-Json
    $windowsIdentity = Get-RequiredJsonPropertyValue -InputObject $windowsStamp -PropertyName "identity" -SourcePath $windowsStampPath
    $windowsAppLocal = Get-RequiredJsonPropertyValue -InputObject $windowsStamp -PropertyName "appLocal" -SourcePath $windowsStampPath
    $windowsHash = (Get-FileHash -Algorithm SHA256 -Path $windowsExecutablePath).Hash
    if (-not [string]::Equals([string]$windowsAppLocal.executableSha256, $windowsHash, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Windows app-local sidecar stamp does not match the staged executable bytes."
    }
    Assert-DetachedAuthority `
        -AuthorityPath (Join-Path $publishRoot "opencode-dev-sidecar.$RuntimeIdentifier.authority.json") `
        -RuntimeIdentifierValue $RuntimeIdentifier `
        -ExpectedVersion ([string]$windowsIdentity.devVersion) `
        -ExpectedSourceCommit ([string]$windowsIdentity.parentGitlink) `
        -ExpectedExecutableSha256 $windowsHash

    if ($RequireManagedWslPackage) {
        $managedManifestPath = Join-Path $publishRoot "runtimes/linux-x64/native/opencode-wsl-sidecar.manifest.json"
        $managedArchivePath = Join-Path $publishRoot "runtimes/linux-x64/native/opencode-linux-x64-baseline.tar.gz"
        $managedManifest = Get-Content -Raw $managedManifestPath | ConvertFrom-Json
        $managedArchiveHash = (Get-FileHash -Algorithm SHA256 -Path $managedArchivePath).Hash
        if (-not [string]::Equals([string]$managedManifest.archive.sha256, $managedArchiveHash, [System.StringComparison]::OrdinalIgnoreCase)) {
            throw "Managed WSL package manifest does not match the staged archive bytes."
        }
        Assert-DetachedAuthority `
            -AuthorityPath (Join-Path $publishRoot "opencode-dev-sidecar.linux-x64.authority.json") `
            -RuntimeIdentifierValue "linux-x64" `
            -ExpectedVersion ([string]$managedManifest.identity.version) `
            -ExpectedSourceCommit ([string]$managedManifest.identity.expectedForkSourceCommit) `
            -ExpectedExecutableSha256 ([string]$managedManifest.executable.sha256)
    }
}

if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
if (Test-Path $zipChecksumPath) { Remove-Item $zipChecksumPath -Force }

if (-not $SkipPublish) {
    if (Test-Path $publishRoot) { Remove-Item $publishRoot -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $publishRoot | Out-Null
    Invoke-CheckedCommand -StepName "dotnet restore Zellij SampleHost publish graph" -FilePath "dotnet" -Arguments @("restore", $project, "-r", $RuntimeIdentifier, "-p:OpenCodeAvaloniaEnsureDevSidecar=false", "-p:OpenCodeAvaloniaPackageManagedWslSidecar=false")
    Invoke-CheckedCommand -StepName "dotnet clean Zellij SampleHost publish graph" -FilePath "dotnet" -Arguments @("clean", $project, "-c", $Configuration, "-r", $RuntimeIdentifier, "-p:OpenCodeAvaloniaEnsureDevSidecar=false", "-p:OpenCodeAvaloniaPackageManagedWslSidecar=false", "-p:DebugType=none", "-p:DebugSymbols=false")
    Invoke-CheckedCommand -StepName "dotnet publish Zellij SampleHost portable app" -FilePath "dotnet" -Arguments @("publish", $project, "-c", $Configuration, "-r", $RuntimeIdentifier, "--self-contained", "false", "-p:OpenCodeAvaloniaEnsureDevSidecar=false", "-p:OpenCodeAvaloniaPackageManagedWslSidecar=false", "-p:DebugType=none", "-p:DebugSymbols=false", "-p:EmbedUntrackedSources=false", "-p:EnableSourceLink=false", "-p:PublishRepositoryUrl=false", "-o", $publishRoot)
    Invoke-CheckedCommand -StepName "dotnet restore OpenCode launcher helper" -FilePath "dotnet" -Arguments @("restore", $launcherHelperProject, "-r", $RuntimeIdentifier)
    Invoke-CheckedCommand -StepName "dotnet clean OpenCode launcher helper" -FilePath "dotnet" -Arguments @("clean", $launcherHelperProject, "-c", $Configuration, "-r", $RuntimeIdentifier, "-p:DebugType=none", "-p:DebugSymbols=false")
    try {
        Invoke-CheckedCommand -StepName "dotnet publish OpenCode launcher helper" -FilePath "dotnet" -Arguments @("publish", $launcherHelperProject, "-c", $Configuration, "-r", $RuntimeIdentifier, "--self-contained", "false", "-p:DebugType=none", "-p:DebugSymbols=false", "-p:EmbedUntrackedSources=false", "-p:EnableSourceLink=false", "-p:PublishRepositoryUrl=false", "-o", $publishRoot)
    } catch {
        Write-LauncherPublishFailureContext
        throw
    }
} elseif (-not (Test-Path $publishRoot)) {
    throw "SkipPublish was requested, but publish folder does not exist: $publishRoot"
}
foreach ($generatedPackageFile in @("opencodeavalonia-package.json", "README-PORTABLE.md", "SHA256SUMS.txt")) {
    $generatedPackagePath = Join-Path $publishRoot $generatedPackageFile
    if (Test-Path $generatedPackagePath) { Remove-Item $generatedPackagePath -Force }
}
Copy-Item (Join-Path $repoRoot "scripts/package-launchers/opencode-package-windows.cmd") (Join-Path $publishRoot "opencode-package-windows.cmd") -Force
Copy-Item (Join-Path $repoRoot "scripts/package-launchers/opencode-package-wsl.cmd") (Join-Path $publishRoot "opencode-package-wsl.cmd") -Force
Copy-Item (Join-Path $repoRoot "scripts/open-opencode-package.ps1") (Join-Path $publishRoot "open-opencode-package.ps1") -Force
Assert-RequiredAppFiles

$ensureProject = Join-Path $repoRoot "tools/OpenCodeAvalonia.SidecarEnsure/OpenCodeAvalonia.SidecarEnsure.csproj"
Invoke-CheckedCommand -StepName "dotnet run SidecarEnsure for portable package" -FilePath "dotnet" -Arguments @("run", "--project", $ensureProject, "-c", $Configuration, "--", "--target-dir", $publishRoot, "--configuration", $Configuration, "--repo-root", $repoRoot, "--include-managed-wsl-package")
Sanitize-AppLocalSidecarStamp -Path (Join-Path (Join-Path $publishRoot "runtimes/$RuntimeIdentifier/native") "opencode-dev-sidecar.stamp.json")
Assert-StagedSidecarAssets -RequireManagedWslPackage $true
Assert-FrameworkDependentPackage

Get-ChildItem -Path $publishRoot -Recurse -File -Filter "*.pdb" | Remove-Item -Force

$sidecarIdentity = "repo-selected custom sidecar staged by SidecarEnsure; required app-local runtimes/$RuntimeIdentifier/native and managed WSL runtimes/linux-x64/native assets plus detached authorities were present before ZIP creation"
$sidecarReadme = "SidecarEnsure staged the repo-selected custom app-local Windows sidecar under ``runtimes/$RuntimeIdentifier/native/`` and managed Ubuntu WSL assets under ``runtimes/linux-x64/native/`` before ZIP creation. Detached authorities and staged hashes were rechecked immediately before package finalization. If a later inspection finds those files absent, discard the artifact instead of claiming release sidecar availability."

$marker = [ordered]@{
    schemaVersion = 1
    installId = $InstallId
    appVersion = $appVersion
    commit = $commit
    channel = $Channel
    runtimeIdentifier = $RuntimeIdentifier
    sidecarIdentity = $sidecarIdentity
    allowDevOverrides = [bool]$AllowDevOverrides
    validationCaveats = "buggy security-unaudited local/manual alpha artifact for education/evaluation only; CI not run by this script; checksums are corruption evidence, not signing or attestation"
}
$marker | ConvertTo-Json -Depth 5 | Set-Content -Encoding UTF8 (Join-Path $publishRoot "opencodeavalonia-package.json")

Copy-Item (Join-Path $repoRoot "LICENSE") (Join-Path $publishRoot "LICENSE") -Force
Copy-Item (Join-Path $repoRoot "NOTICE") (Join-Path $publishRoot "NOTICE") -Force

$readme = @"
# OpenCodeAvalonia Zellij SampleHost Portable Package

Local/manual alpha framework-dependent portable ZIP for direct extracted-folder review. It is not an installer, signed release, attested artifact, SBOM, or public release-candidate claim.

**Warning:** This is a buggy, incomplete, security-unaudited alpha for education and evaluation only. Substantial portions were AI-assisted and have not received comprehensive human review or end-to-end validation. Some major features are known broken or unusable; many secondary features are unavailable or unclassified. Do not use it with sensitive data, in production, or for critical workflows. No support or response-time commitment is provided. Use at your own risk under the included MIT License.

Source presence, checksums, and packaging success do not prove feature usability, provider quality, platform support, or security. Review the repository's `docs/reference/alpha-status-and-known-limitations.md` and `SECURITY.md` before evaluation.

- App version: $appVersion
- Commit: $commit
- Dirty source at package time: $dirty
- RID: $RuntimeIdentifier
- Release ID / install id: $InstallId
- Channel: $Channel
- Mutable state root on launch: `%LOCALAPPDATA%/OpenCodeAvalonia/$InstallId/`
- Source/dev mutable state root: `%LOCALAPPDATA%/OpenCodeAvalonia/source-dev/`
- CI: not run by this script

Prerequisite: install the .NET 10 x64 Runtime or SDK on the Windows machine before launching the packaged EXEs. This ZIP is portable in the extracted-folder/installer-free sense; it does not bundle the .NET runtime.

Direct EXE launch reads `opencodeavalonia-package.json` next to the executable. Release-profile packages reject ambient development sidecar override variables unless this artifact is explicitly marked as a dev-snapshot route.

Manual provider setup launchers are included next to the executable:

- `opencode-package-windows.cmd` runs the packaged repo-selected Windows OpenCode executable directly with inherited console IO and normal user/tool environment, setting only `OPENCODE_AVALONIA_ENVIRONMENT_ROOT` to `%LOCALAPPDATA%/OpenCodeAvalonia/$InstallId/sidecar-state/` plus `OPENCODE_DISABLE_AUTOUPDATE=1` for OpenCode-owned state isolation.
- `opencode-package-wsl.cmd` provisions/resolves the packaged `runtimes/linux-x64/native` asset through `OpenCodeAvalonia.OpenCodeLauncher.exe`, then runs the repo-selected Linux OpenCode executable directly in WSL with normal WSL user/tool environment and isolated native `$HOME/.local/state/opencodeavalonia/$InstallId/sidecar-state/` OpenCode state. Windows and WSL provider credentials/config are separate physical stores that share only the install label.

Use these launchers manually for OpenCode's own provider setup flow and close the SampleHost before configuring the same profile. They do not launch through `serve`, do not use ambient `opencode` from `PATH`, and accept raw OpenCode CLI arguments only when invoked with the explicit `-Cli` switch; no-argument launch opens the OpenCode TUI.

$sidecarReadme

Checksums in `SHA256SUMS.txt` help detect accidental corruption only; they are not signing, attestation, or release-grade authenticity evidence.
"@
$readme | Set-Content -Encoding UTF8 (Join-Path $publishRoot "README-PORTABLE.md")

$forbiddenComponents = [System.Collections.Generic.HashSet[string]]::new([string[]]@(".git", "obj", "artifacts", "runtime-storage", "autosaves", "snapshots", "sidecar-state", ".opencode"), [System.StringComparer]::OrdinalIgnoreCase)
$forbiddenFiles = [System.Collections.Generic.HashSet[string]]::new([string[]]@("shell-state.json", "opencode.db", "plugin-meta.json", "auth.json", "config.json", "opencode.json"), [System.StringComparer]::OrdinalIgnoreCase)
$repoRootText = $repoRoot.ToString()
$repoRootSlash = $repoRootText.Replace('\', '/')
$contentNeedles = @(
    $repoRootText,
    $repoRootSlash,
    '/home/operator/source/repos'
)
$ownedDebugNeedles = @(
    '/obj/Release/',
    '\obj\Release\',
    '.pdb'
)
$leakViolations = [System.Collections.Generic.List[string]]::new()
Get-ChildItem -Path $publishRoot -Recurse -File | ForEach-Object {
    $relative = (Get-PortableRelativePath $publishRoot $_.FullName).Replace('\', '/')
    $parts = $relative.Split('/')
    if ($parts.Length -gt 1) {
        foreach ($part in $parts[0..($parts.Length - 2)]) {
            if ($forbiddenComponents.Contains($part)) {
                $leakViolations.Add("forbidden file location: $relative")
                break
            }
        }
    }
    if ($forbiddenFiles.Contains($_.Name) -or $_.Name.EndsWith('.pdb', [System.StringComparison]::OrdinalIgnoreCase)) {
        $leakViolations.Add("forbidden file: $relative")
    }
    if ($_.Length -le 100000000) {
        try {
            $rawContent = [System.IO.File]::ReadAllBytes($_.FullName)
            $asciiContent = [System.Text.Encoding]::ASCII.GetString($rawContent)
            $hasNeedle = $false
            foreach ($needle in $contentNeedles) {
                if ($needle.Length -gt 0 -and $asciiContent.IndexOf($needle, [System.StringComparison]::Ordinal) -ge 0) {
                    $hasNeedle = $true
                    break
                }
            }
            if ($hasNeedle) {
                $leakViolations.Add("source checkout path leakage in $relative")
            }
            $isOwnedBinary = $relative.StartsWith('OpenCodeAvalonia.', [System.StringComparison]::Ordinal) -and $relative.EndsWith('.dll', [System.StringComparison]::OrdinalIgnoreCase)
            $hasOwnedDebugNeedle = $false
            foreach ($needle in $ownedDebugNeedles) {
                if ($asciiContent.IndexOf($needle, [System.StringComparison]::OrdinalIgnoreCase) -ge 0) {
                    $hasOwnedDebugNeedle = $true
                    break
                }
            }
            if ($isOwnedBinary -and ($asciiContent.IndexOf('RSDS', [System.StringComparison]::Ordinal) -ge 0 -or $hasOwnedDebugNeedle)) {
                $leakViolations.Add("embedded PDB debug path in $relative")
            }
        } catch {
            $leakViolations.Add("could not scan package file ${relative}: $($_.Exception.Message)")
        }
    }
}
if ($leakViolations.Count -gt 0) {
    $leakViolations | ForEach-Object { [Console]::Error.WriteLine($_) }
    throw "Package leak scan failed."
}

Get-ChildItem -Path $publishRoot -Recurse -File |
    Where-Object { $_.FullName -notmatch '\\SHA256SUMS\.txt$' } |
    ForEach-Object {
        $relative = (Get-PortableRelativePath $publishRoot $_.FullName).Replace('\', '/')
        $hash = (Get-FileHash -Algorithm SHA256 $_.FullName).Hash.ToLowerInvariant()
        "$hash  $relative"
    } | Set-Content -Encoding ASCII (Join-Path $publishRoot "SHA256SUMS.txt")

Compress-Archive -Path (Join-Path $publishRoot "*") -DestinationPath $zipPath -CompressionLevel Optimal
$zipHash = (Get-FileHash -Algorithm SHA256 $zipPath).Hash.ToLowerInvariant()
"$zipHash  $zipName" | Set-Content -Encoding ASCII $zipChecksumPath

Write-Host "Portable package: $zipPath"
Write-Host "Publish folder: $publishRoot"
Write-Host "Package marker: $(Join-Path $publishRoot 'opencodeavalonia-package.json')"
