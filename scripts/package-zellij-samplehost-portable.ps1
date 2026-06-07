param(
    [string]$RuntimeIdentifier = "win-x64",
    [string]$Configuration = "Release",
    [string]$InstallId = "main",
    [string]$Channel = "local-alpha",
    [switch]$AllowDevOverrides,
    [switch]$SkipPublish,
    [switch]$SkipSidecarEnsure
)

$ErrorActionPreference = "Stop"

if ($RuntimeIdentifier -ne "win-x64") {
    throw "This local/manual alpha portable packaging route supports only win-x64."
}

if ($InstallId -notmatch '^[A-Za-z0-9][A-Za-z0-9._-]{0,63}$') {
    throw "InstallId must match ^[A-Za-z0-9][A-Za-z0-9._-]{0,63}$"
}

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot "..")
$project = Join-Path $repoRoot "samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj"
$artifactsRoot = Join-Path $repoRoot "artifacts/portable-zellij"
$publishRoot = Join-Path $artifactsRoot "publish/$RuntimeIdentifier"
$packageRoot = Join-Path $artifactsRoot "package/$RuntimeIdentifier"
New-Item -ItemType Directory -Force -Path $artifactsRoot, $packageRoot | Out-Null
$isWindows = [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)
if (-not $isWindows -and -not $SkipSidecarEnsure) {
    throw "Sidecar staging for this PowerShell route requires a Windows host process. Rerun on Windows, or pass -SkipSidecarEnsure and treat the artifact as local/dev-sidecar-dependent."
}

$versionXml = [xml](Get-Content -Raw (Join-Path $repoRoot "Directory.Build.props"))
$appVersion = $versionXml.Project.PropertyGroup.OpenCodeAvaloniaPackageVersion | Select-Object -First 1
if ([string]::IsNullOrWhiteSpace($appVersion)) { $appVersion = "0.1.0-preview.1" }

$commit = (& git -C $repoRoot rev-parse HEAD).Trim()
$shortCommit = (& git -C $repoRoot rev-parse --short=12 HEAD).Trim()
$dirty = -not [string]::IsNullOrWhiteSpace((& git -C $repoRoot status --porcelain))
$artifactKind = if ($dirty -or $AllowDevOverrides) { "dev-snapshot" } else { "local-alpha" }
$zipName = "OpenCodeAvalonia.ZellijSampleHost-$appVersion-$RuntimeIdentifier-$artifactKind-$shortCommit.zip"
$zipPath = Join-Path $artifactsRoot $zipName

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
        "OpenCodeAvalonia.ZellijSampleHost.runtimeconfig.json"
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

if (-not $SkipPublish) {
    if (Test-Path $publishRoot) { Remove-Item $publishRoot -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $publishRoot | Out-Null
    dotnet restore $project -r $RuntimeIdentifier -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=false
    dotnet clean $project -c $Configuration -r $RuntimeIdentifier -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=false -p:DebugType=none -p:DebugSymbols=false
    dotnet publish $project -c $Configuration -r $RuntimeIdentifier --self-contained true -p:OpenCodeAvaloniaEnsureDevSidecar=false -p:OpenCodeAvaloniaPackageManagedWslSidecar=false -p:DebugType=none -p:DebugSymbols=false -p:EmbedUntrackedSources=false -p:EnableSourceLink=false -p:PublishRepositoryUrl=false -o $publishRoot
} elseif (-not (Test-Path $publishRoot)) {
    throw "SkipPublish was requested, but publish folder does not exist: $publishRoot"
}
Assert-RequiredAppFiles

if (-not $SkipSidecarEnsure) {
    $ensureProject = Join-Path $repoRoot "tools/OpenCodeAvalonia.SidecarEnsure/OpenCodeAvalonia.SidecarEnsure.csproj"
    dotnet run --project $ensureProject -- --target-dir $publishRoot --configuration $Configuration --repo-root $repoRoot --include-managed-wsl-package
}

Get-ChildItem -Path $publishRoot -Recurse -File -Filter "*.pdb" | Remove-Item -Force

$sidecarIdentity = if ($SkipSidecarEnsure) {
    "local/dev-sidecar-dependent; sidecar ensure was skipped, so inspect app-local runtimes/$RuntimeIdentifier/native and opencode-runtime/linux-x64 before claiming sidecar availability"
} else {
    "repo-selected custom sidecar; inspect app-local runtimes/$RuntimeIdentifier/native and opencode-runtime/linux-x64 when present"
}
$sidecarReadme = if ($SkipSidecarEnsure) {
    "This package route skipped sidecar staging. Treat the artifact as local/dev-sidecar-dependent until a Windows/PowerShell-capable run stages and proves app-local Windows sidecar files under ``runtimes/$RuntimeIdentifier/native/`` and managed Ubuntu WSL assets under ``opencode-runtime/linux-x64/``."
} else {
    "The package may contain app-local Windows sidecar files under ``runtimes/$RuntimeIdentifier/native/`` and managed Ubuntu WSL assets under ``opencode-runtime/linux-x64/``. If those files are absent or unproven, treat the artifact as local/dev-sidecar-dependent and do not claim release sidecar availability."
}

$marker = [ordered]@{
    schemaVersion = 1
    installId = $InstallId
    appVersion = $appVersion
    commit = $commit
    channel = $Channel
    runtimeIdentifier = $RuntimeIdentifier
    sidecarIdentity = $sidecarIdentity
    allowDevOverrides = [bool]$AllowDevOverrides
    validationCaveats = "local/manual alpha artifact; CI not run by this script; checksums are corruption evidence, not signing or attestation"
}
$marker | ConvertTo-Json -Depth 5 | Set-Content -Encoding UTF8 (Join-Path $publishRoot "opencodeavalonia-package.json")

Copy-Item (Join-Path $repoRoot "LICENSE") (Join-Path $publishRoot "LICENSE") -Force
Copy-Item (Join-Path $repoRoot "NOTICE") (Join-Path $publishRoot "NOTICE") -Force

$readme = @"
# OpenCodeAvalonia Zellij SampleHost Portable Package

Local/manual alpha portable ZIP for direct extracted-folder review. It is not an installer, signed release, attested artifact, SBOM, or public release-candidate claim.

- App version: $appVersion
- Commit: $commit
- Dirty source at package time: $dirty
- RID: $RuntimeIdentifier
- Install id: $InstallId
- Channel: $Channel
- Mutable state root on launch: `%LOCALAPPDATA%/OpenCodeAvalonia/$InstallId/`
- Source/dev mutable state root: `%LOCALAPPDATA%/OpenCodeAvalonia/source-dev/`
- CI: not run by this script

Direct EXE launch reads `opencodeavalonia-package.json` next to the executable. Release-profile packages reject ambient development sidecar override variables unless this artifact is explicitly marked as a dev-snapshot route.

$sidecarReadme

Checksums in `SHA256SUMS.txt` help detect accidental corruption only; they are not signing, attestation, or release-grade authenticity evidence.
"@
$readme | Set-Content -Encoding UTF8 (Join-Path $publishRoot "README-PORTABLE.md")

$forbiddenComponents = [System.Collections.Generic.HashSet[string]]::new([string[]]@(".git", "obj", "artifacts", "runtime-storage", "autosaves", "snapshots"), [System.StringComparer]::OrdinalIgnoreCase)
$forbiddenFiles = [System.Collections.Generic.HashSet[string]]::new([string[]]@("shell-state.json"), [System.StringComparer]::OrdinalIgnoreCase)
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

if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
Compress-Archive -Path (Join-Path $publishRoot "*") -DestinationPath $zipPath -CompressionLevel Optimal
$zipHash = (Get-FileHash -Algorithm SHA256 $zipPath).Hash.ToLowerInvariant()
"$zipHash  $zipName" | Set-Content -Encoding ASCII (Join-Path $artifactsRoot "SHA256SUMS-$RuntimeIdentifier.txt")

Write-Host "Portable package: $zipPath"
Write-Host "Publish folder: $publishRoot"
Write-Host "Package marker: $(Join-Path $publishRoot 'opencodeavalonia-package.json')"
