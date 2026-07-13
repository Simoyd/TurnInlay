param(
    [Parameter(Mandatory = $true)]
    [string]$RepoSourceRoot,
    [Parameter(Mandatory = $true)]
    [ValidateSet("run-windows", "debug-windows")]
    [string]$Route,
    [switch]$Ensure,
    [switch]$CheckoutIdentityOnly
)

$ErrorActionPreference = "Stop"

function ConvertTo-CheckoutIdentity {
    param([string]$ResolvedRepoRoot)

    $windowsPath = $ResolvedRepoRoot.Replace('/', '\').TrimEnd('\')
    $wslMatch = [System.Text.RegularExpressions.Regex]::Match(
        $windowsPath,
        '\A\\\\(?:wsl\$|wsl\.localhost)\\(?<distro>[^\\]+)(?<path>\\.*)?\z',
        [System.Text.RegularExpressions.RegexOptions]::IgnoreCase -bor
            [System.Text.RegularExpressions.RegexOptions]::CultureInvariant)
    if ($wslMatch.Success) {
        $distro = $wslMatch.Groups['distro'].Value.Trim().ToUpperInvariant()
        $linuxPath = '/' + [string]::Join(
            '/',
            $wslMatch.Groups['path'].Value.Replace('\', '/').Split(
                '/',
                [System.StringSplitOptions]::RemoveEmptyEntries))
        return "wsl:${distro}:${linuxPath}"
    }

    $pathRoot = [System.IO.Path]::GetPathRoot($windowsPath)
    if ($pathRoot -match '\A[A-Za-z]:\\\z') {
        $drive = [System.IO.DriveInfo]::new($pathRoot)
        if ($drive.DriveType -eq [System.IO.DriveType]::Network) {
            throw "Mapped-drive checkout paths are unsupported. Invoke the launcher through the checkout's UNC path so artifact identity is stable."
        }
    }

    return "windows:" + $windowsPath.ToUpperInvariant()
}

function Assert-CheckoutIdentityStamp {
    param(
        [string]$IdentityStamp,
        [string]$CheckoutIdentity,
        [string]$ArtifactRoot
    )

    if (-not (Test-Path -LiteralPath $IdentityStamp -PathType Leaf)) {
        throw "Checkout-scoped artifact identity stamp is missing or is not a file: $IdentityStamp"
    }

    $recordedIdentity = [System.IO.File]::ReadAllText($IdentityStamp).Trim()
    if (-not [string]::Equals(
            $recordedIdentity,
            $CheckoutIdentity,
            [System.StringComparison]::Ordinal)) {
        throw "Checkout-scoped artifact identity does not match the requested repository root. Refusing to reuse '$ArtifactRoot'."
    }
}

$artifactBase = $env:TEMP
if ([string]::IsNullOrWhiteSpace($artifactBase)) { $artifactBase = $env:TMP }
if ([string]::IsNullOrWhiteSpace($artifactBase)) { $artifactBase = Join-Path $env:USERPROFILE "AppData/Local/Temp" }
if ([string]::IsNullOrWhiteSpace($artifactBase)) {
    throw "Unable to resolve a Windows temp directory for source-dev launcher artifacts."
}

$resolvedRepoRoot = [System.IO.Path]::GetFullPath($RepoSourceRoot).TrimEnd(
    [System.IO.Path]::DirectorySeparatorChar,
    [System.IO.Path]::AltDirectorySeparatorChar)
if ([string]::IsNullOrWhiteSpace($resolvedRepoRoot)) {
    throw "RepoSourceRoot must identify an OpenCodeAvalonia checkout containing OpenCodeAvalonia.sln."
}

$checkoutIdentity = ConvertTo-CheckoutIdentity $resolvedRepoRoot
if ($CheckoutIdentityOnly) {
    $checkoutIdentity
    return
}

if (
    -not (Test-Path -LiteralPath (Join-Path $resolvedRepoRoot "OpenCodeAvalonia.sln") -PathType Leaf)) {
    throw "RepoSourceRoot must identify an OpenCodeAvalonia checkout containing OpenCodeAvalonia.sln."
}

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
        Assert-CheckoutIdentityStamp $identityStamp $checkoutIdentity $artifactRoot
    }
    else {
        $temporaryStamp = "$identityStamp.$PID.$([System.Guid]::NewGuid().ToString('N')).tmp"
        try {
            [System.IO.File]::WriteAllText(
                $temporaryStamp,
                $checkoutIdentity,
                [System.Text.UTF8Encoding]::new($false))
            try {
                [System.IO.File]::Move($temporaryStamp, $identityStamp)
            }
            catch [System.IO.IOException] {
                if (-not (Test-Path -LiteralPath $identityStamp)) {
                    throw
                }
            }

            Assert-CheckoutIdentityStamp $identityStamp $checkoutIdentity $artifactRoot
        }
        finally {
            Remove-Item -LiteralPath $temporaryStamp -Force -ErrorAction SilentlyContinue
        }
    }
}

$artifactRoot
