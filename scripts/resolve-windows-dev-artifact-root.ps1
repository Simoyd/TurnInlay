param(
    [Parameter(Mandatory = $true)]
    [string]$RepoSourceRoot,
    [Parameter(Mandatory = $true)]
    [ValidateSet("run-windows", "debug-windows")]
    [string]$Route,
    [switch]$Ensure
)

$ErrorActionPreference = "Stop"

$artifactBase = $env:TEMP
if ([string]::IsNullOrWhiteSpace($artifactBase)) { $artifactBase = $env:TMP }
if ([string]::IsNullOrWhiteSpace($artifactBase)) { $artifactBase = Join-Path $env:USERPROFILE "AppData/Local/Temp" }
if ([string]::IsNullOrWhiteSpace($artifactBase)) {
    throw "Unable to resolve a Windows temp directory for source-dev launcher artifacts."
}

$resolvedRepoRoot = [System.IO.Path]::GetFullPath($RepoSourceRoot).TrimEnd(
    [System.IO.Path]::DirectorySeparatorChar,
    [System.IO.Path]::AltDirectorySeparatorChar)
if ([string]::IsNullOrWhiteSpace($resolvedRepoRoot) -or
    -not (Test-Path -LiteralPath (Join-Path $resolvedRepoRoot "OpenCodeAvalonia.sln") -PathType Leaf)) {
    throw "RepoSourceRoot must identify an OpenCodeAvalonia checkout containing OpenCodeAvalonia.sln."
}

$checkoutIdentity = $resolvedRepoRoot.Replace('/', '\').ToUpperInvariant()
$sha256 = [System.Security.Cryptography.SHA256]::Create()
try {
    $identityBytes = [System.Text.Encoding]::UTF8.GetBytes($checkoutIdentity)
    $identityHash = $sha256.ComputeHash($identityBytes)
}
finally {
    $sha256.Dispose()
}

$checkoutKey = [System.BitConverter]::ToString($identityHash, 0, 8).Replace("-", "").ToLowerInvariant()
$artifactRoot = Join-Path $artifactBase "OpenCodeAvalonia/dotnet-artifacts/$checkoutKey/$Route"

if ($Ensure) {
    if (Test-Path -LiteralPath $artifactRoot -PathType Leaf) {
        throw "Checkout-scoped artifact root exists but is not a directory: $artifactRoot"
    }

    [void][System.IO.Directory]::CreateDirectory($artifactRoot)
    $identityStamp = Join-Path $artifactRoot ".checkout-root"

    if (Test-Path -LiteralPath $identityStamp) {
        $recordedIdentity = [System.IO.File]::ReadAllText($identityStamp).Trim()
        if (-not [string]::Equals(
                $recordedIdentity,
                $checkoutIdentity,
                [System.StringComparison]::OrdinalIgnoreCase)) {
            throw "Checkout-scoped artifact identity does not match the requested repository root. Refusing to reuse '$artifactRoot'."
        }
    }
    else {
        try {
            $stream = [System.IO.File]::Open(
                $identityStamp,
                [System.IO.FileMode]::CreateNew,
                [System.IO.FileAccess]::Write,
                [System.IO.FileShare]::Read)
            try {
                $identityBytes = [System.Text.UTF8Encoding]::new($false).GetBytes($checkoutIdentity)
                $stream.Write($identityBytes, 0, $identityBytes.Length)
            }
            finally {
                $stream.Dispose()
            }
        }
        catch [System.IO.IOException] {
            $recordedIdentity = [System.IO.File]::ReadAllText($identityStamp).Trim()
            if (-not [string]::Equals(
                    $recordedIdentity,
                    $checkoutIdentity,
                    [System.StringComparison]::OrdinalIgnoreCase)) {
                throw "Checkout-scoped artifact identity does not match the requested repository root. Refusing to reuse '$artifactRoot'."
            }
        }
    }
}

[Console]::Out.WriteLine($artifactRoot)
