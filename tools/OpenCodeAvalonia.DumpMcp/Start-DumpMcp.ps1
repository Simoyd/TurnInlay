# Windows operator entry point. Never invoke this script through WSL interoperability.
[CmdletBinding()]
param(
    [string]$StateRoot = (Join-Path $env:LOCALAPPDATA 'OpenCodeAvalonia\DumpMcp\state'),
    [string]$Inbox = (Join-Path $env:LOCALAPPDATA 'OpenCodeAvalonia\DumpMcp\inbox'),
    [string]$ImportDump,
    [string]$BindAddress = '127.0.0.1',
    [string]$AllowedPeer = '127.0.0.1',
    [ValidateRange(1024, 65535)][int]$Port = 47831
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$pin = '10.0.750501'
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
if ($principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Run as an ordinary user, not elevated.' }
if ($env:PROCESSOR_ARCHITECTURE -ne 'AMD64' -or -not [Environment]::Is64BitProcess) { throw 'Windows x64 PowerShell and x64 .NET 10 SDK are required.' }

function Assert-LocalPath([string]$Path) {
    if ($Path -notmatch '^[A-Za-z]:\\' -or $Path.Substring(2).Contains(':') -or $Path -match '["\r\n]' -or $Path -match '(^|[\\/])\.\.?([\\/]|$)') { throw 'Use an absolute Windows-local path without aliases or traversal.' }
    $full = [IO.Path]::GetFullPath($Path)
    $current = $full
    while ($current) {
        if (Test-Path -LiteralPath $current) {
            if (((Get-Item -LiteralPath $current -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw 'Reparse paths are prohibited.' }
        }
        $current = [IO.Path]::GetDirectoryName($current)
    }
    return $full.TrimEnd('\')
}
function Ensure-PrivateDirectory([string]$Path) {
    $Path = Assert-LocalPath $Path
    if (-not (Test-Path -LiteralPath $Path)) {
        [IO.Directory]::CreateDirectory($Path) | Out-Null
        $acl = New-Object Security.AccessControl.DirectorySecurity
        $acl.SetOwner($identity.User)
        $acl.SetAccessRuleProtection($true, $false)
        foreach ($sid in @($identity.User.Value, 'S-1-5-18', 'S-1-5-32-544')) {
            $rule = New-Object Security.AccessControl.FileSystemAccessRule(
                (New-Object Security.Principal.SecurityIdentifier($sid)), 'FullControl', 'ContainerInherit,ObjectInherit', 'None', 'Allow')
            $acl.AddAccessRule($rule)
        }
        Set-Acl -LiteralPath $Path -AclObject $acl
    }
    $existing = Get-Acl -LiteralPath $Path
    foreach ($rule in $existing.GetAccessRules($true, $true, [Security.Principal.SecurityIdentifier])) {
        if ($rule.AccessControlType -eq 'Allow' -and $rule.IdentityReference.Value -notin @($identity.User.Value, 'S-1-5-18', 'S-1-5-32-544')) {
            throw 'An existing directory is not private. Operator must choose/provision a private directory; permissions were not broadened or silently rewritten.'
        }
    }
    return $Path
}
function Assert-PrivateFile([string]$Path) {
    Assert-LocalPath $Path | Out-Null
    if (Test-Path -LiteralPath $Path) {
        foreach ($rule in (Get-Acl -LiteralPath $Path).GetAccessRules($true, $true, [Security.Principal.SecurityIdentifier])) {
            if ($rule.AccessControlType -eq 'Allow' -and $rule.IdentityReference.Value -notin @($identity.User.Value, 'S-1-5-18', 'S-1-5-32-544')) { throw 'Existing state file is not private; operator review required.' }
        }
    }
}
function Copy-ServerDirectory([string]$Source, [string]$Destination) {
    Assert-LocalPath $Source | Out-Null
    $Destination = Ensure-PrivateDirectory $Destination
    foreach ($item in Get-ChildItem -LiteralPath $Source -Force) {
        Assert-LocalPath $item.FullName | Out-Null
        $target = Join-Path $Destination $item.Name
        if ($item.PSIsContainer) { Copy-ServerDirectory $item.FullName $target }
        elseif ($item.Extension -in @('.dll', '.json', '.pdb')) {
            Assert-PrivateFile $target
            [IO.File]::Copy($item.FullName, $target, $true)
        }
    }
}

$StateRoot = Ensure-PrivateDirectory $StateRoot
$Inbox = Ensure-PrivateDirectory $Inbox
if ($StateRoot.Equals($Inbox, [StringComparison]::OrdinalIgnoreCase) -or
    $StateRoot.StartsWith($Inbox + '\', [StringComparison]::OrdinalIgnoreCase) -or
    $Inbox.StartsWith($StateRoot + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Inbox and service state must be separate roots.' }
$bind = [Net.IPAddress]::Parse($BindAddress)
$peer = [Net.IPAddress]::Parse($AllowedPeer)
if ($bind.Equals([Net.IPAddress]::Any) -or $bind.Equals([Net.IPAddress]::IPv6Any) -or
    $peer.Equals([Net.IPAddress]::Any) -or $peer.Equals([Net.IPAddress]::IPv6Any)) { throw 'Wildcard addresses are prohibited.' }
$localAddresses = @([Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces() | ForEach-Object { $_.GetIPProperties().UnicastAddresses } | ForEach-Object { $_.Address.ToString() })
if (-not [Net.IPAddress]::IsLoopback($bind) -and $bind.ToString() -notin $localAddresses) { throw 'The selected bind address is not local. No fallback bind or firewall change was made.' }
$dotnet = (Get-Command dotnet.exe -CommandType Application -ErrorAction Stop).Source
Assert-LocalPath $dotnet | Out-Null
# Scrub hooks before even the first SDK inventory subprocess, not just analyzer startup.
foreach ($entry in @(Get-ChildItem Env: | Where-Object { $_.Name -match '^(DOTNET_|CORECLR_|COR_|COMPlus_|NUGET_|_NT_)' })) {
    Remove-Item -LiteralPath ('Env:' + $entry.Name)
}
$sdks = & $dotnet --list-sdks
if ($LASTEXITCODE -ne 0 -or -not ($sdks | Where-Object { $_ -match '^10\.0\.' })) { throw 'Existing .NET 10 SDK required. No machine/global tool or runtime will be installed.' }

# Prevent concurrent provisioning and refuse replacement of an active server's private install.
$lockPath = Join-Path $StateRoot 'server.lock'
Assert-LocalPath $lockPath | Out-Null
$ownership = [IO.File]::Open($lockPath, 'OpenOrCreate', 'ReadWrite', 'None')
try {
    # Dependency preparation also stays private and uses only the explicit public NuGet source.
    foreach ($entry in @(Get-ChildItem Env: | Where-Object { $_.Name -match '^(DOTNET_|CORECLR_|COR_|COMPlus_|NUGET_|_NT_)' })) {
        Remove-Item -LiteralPath ('Env:' + $entry.Name)
    }
    $env:DOTNET_CLI_HOME = Ensure-PrivateDirectory (Join-Path $StateRoot 'sdk-home')
    $env:NUGET_PACKAGES = Ensure-PrivateDirectory (Join-Path $StateRoot 'nuget-packages')
    $env:NUGET_HTTP_CACHE_PATH = Ensure-PrivateDirectory (Join-Path $StateRoot 'nuget-http')
    $env:NUGET_PLUGINS_CACHE_PATH = Ensure-PrivateDirectory (Join-Path $StateRoot 'nuget-plugins')
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
    $env:DOTNET_EnableDiagnostics = '0'
    $nuget = Join-Path $StateRoot 'NuGet.Config'
    Assert-LocalPath $nuget | Out-Null
    [IO.File]::WriteAllText($nuget, '<?xml version="1.0" encoding="utf-8"?><configuration><packageSources><clear/><add key="nuget.org" value="https://api.nuget.org/v3/index.json"/></packageSources><disabledPackageSources><clear/></disabledPackageSources></configuration>')
    $analyzer = Ensure-PrivateDirectory (Join-Path $StateRoot 'analyzer')
    $listing = & $dotnet tool list --tool-path $analyzer
    if ($LASTEXITCODE -ne 0) { throw 'Private analyzer inventory failed.' }
    $installed = @($listing | Where-Object { $_ -match '^dotnet-dump\s+' })
    if ($installed.Count -eq 0) {
        if (@(Get-ChildItem -LiteralPath $analyzer -Force).Count -ne 0) { throw 'Nonempty unclassified analyzer directory; operator review required.' }
        & $dotnet tool install dotnet-dump --version $pin --tool-path $analyzer --allow-roll-forward --arch x64 --configfile $nuget
        if ($LASTEXITCODE -ne 0) { throw 'Pinned private analyzer retrieval failed. Check existing SDK/public NuGet access; no global fallback is used.' }
        $listing = & $dotnet tool list --tool-path $analyzer
        if ($LASTEXITCODE -ne 0) { throw 'Private analyzer inventory failed after install.' }
        $installed = @($listing | Where-Object { $_ -match '^dotnet-dump\s+' })
    }
    if ($installed.Count -ne 1 -or $installed[0] -notmatch ('^dotnet-dump\s+' + [Regex]::Escape($pin) + '\s+')) { throw 'Private analyzer does not match the exact pin. No automatic upgrade/replacement is allowed.' }

    $server = Ensure-PrivateDirectory (Join-Path $StateRoot 'server')
    Assert-LocalPath $PSScriptRoot | Out-Null
    if (-not (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'OpenCodeAvalonia.DumpMcp.dll'))) { throw 'Use the published portable delivery directory, not the source directory.' }
    if (-not $server.Equals($PSScriptRoot.TrimEnd('\'), [StringComparison]::OrdinalIgnoreCase)) {
        if ($server.StartsWith($PSScriptRoot.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Extract delivery outside the service state tree; recursive self-copy is prohibited.' }
        Copy-ServerDirectory $PSScriptRoot $server
    }
    $tokenFile = Join-Path $StateRoot 'bearer-token'
    Assert-PrivateFile $tokenFile
    if (-not (Test-Path -LiteralPath $tokenFile)) {
        $bytes = New-Object byte[] 32
        $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
        try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
        [IO.File]::WriteAllText($tokenFile, ([BitConverter]::ToString($bytes).Replace('-', '').ToLowerInvariant()))
        [Array]::Clear($bytes, 0, $bytes.Length)
    }
    $token = [IO.File]::ReadAllText($tokenFile).Trim()
    if ($token -notmatch '^[a-f0-9]{64}$') { throw 'Invalid private pairing token; refusing silent replacement.' }
    $configuration = @{ bindAddress = $bind.ToString(); port = $Port; allowedPeer = $peer.ToString(); inbox = $Inbox; stateRoot = $StateRoot }
    $configPath = Join-Path $StateRoot 'server.json'
    Assert-PrivateFile $configPath
    [IO.File]::WriteAllText($configPath, ($configuration | ConvertTo-Json))

    $pairing = Ensure-PrivateDirectory (Join-Path $StateRoot 'pairing')
    $secrets = Ensure-PrivateDirectory (Join-Path $pairing 'secrets')
    $pairedToken = Join-Path $secrets 'windows-dump-token'
    Assert-PrivateFile $pairedToken
    [IO.File]::WriteAllText($pairedToken, $token)
    $token = $null
    $uriAddress = if ($bind.AddressFamily -eq [Net.Sockets.AddressFamily]::InterNetworkV6) { '[' + $bind.ToString() + ']' } else { $bind.ToString() }
    $fragment = @{ mcp = @{ windows_dump = @{ type = 'remote'; url = "http://${uriAddress}:$Port/mcp"; enabled = $true; oauth = $false; headers = @{ Authorization = 'Bearer {file:./secrets/windows-dump-token}' } } } }
    $fragmentPath = Join-Path $pairing 'opencode-merge-fragment.json'
    Assert-LocalPath $fragmentPath | Out-Null
    [IO.File]::WriteAllText($fragmentPath, ($fragment | ConvertTo-Json -Depth 6))
    Write-Host 'Private pairing material is under state-root/pairing. It is NOT registered in Linux. Protected transfer, scoped profile merge and a controlled client restart remain required; do not paste the token into chat.'
    Write-Host 'No firewall rule was changed. Non-loopback WSL access may require an operator-approved interface/peer-scoped rule.'
    Write-Host 'Starting Phase 1 probe. Real analyzer/runtime/containment proof remains pending until authenticated MCP evaluation.'
} finally {
    $ownership.Dispose()
}
if ($ImportDump) {
    $ImportDump = Assert-LocalPath $ImportDump
    & $dotnet (Join-Path $server 'OpenCodeAvalonia.DumpMcp.dll') --config $configPath --import-dump $ImportDump
    if ($LASTEXITCODE -ne 0) { throw 'Dump import failed; source was not moved or deleted. No analyzer was started.' }
}
& $dotnet (Join-Path $server 'OpenCodeAvalonia.DumpMcp.dll') --config $configPath
exit $LASTEXITCODE
