# Windows operator entry point. Never invoke this script through WSL interoperability.
[CmdletBinding()]
param(
    [string]$StateRoot = (Join-Path $env:LOCALAPPDATA 'OpenCodeAvalonia\DumpMcp\state'),
    [string]$Inbox = (Join-Path $env:LOCALAPPDATA 'OpenCodeAvalonia\DumpMcp\inbox'),
    [string]$ImportDump,
    [switch]$PrepareFixture,
    [switch]$TestUnicode,
    [string]$CdbPath,
    [string]$BindAddress = '127.0.0.1',
    [string]$AllowedPeer = '127.0.0.1',
    [ValidateRange(1024, 65535)][int]$Port = 47831
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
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
$configPath = Join-Path $StateRoot 'server.json'
Assert-PrivateFile $configPath
$existingConfiguration = Test-Path -LiteralPath $configPath
if ($existingConfiguration) {
    $saved = [IO.File]::ReadAllText($configPath) | ConvertFrom-Json
    if (-not $StateRoot.Equals((Assert-LocalPath $saved.stateRoot), [StringComparison]::OrdinalIgnoreCase)) { throw 'Existing configuration state root differs; not rewritten.' }
    foreach ($setting in @('Inbox', 'BindAddress', 'AllowedPeer', 'Port')) {
        if ($PSBoundParameters.ContainsKey($setting) -and [string](Get-Variable -Name $setting -ValueOnly) -ne [string]$saved.$setting) {
            throw 'An explicit endpoint/inbox option differs from existing configuration. Normal delivery preserves configuration; no rewrite performed.'
        }
    }
    $Inbox = $saved.inbox
    $BindAddress = $saved.bindAddress
    $AllowedPeer = $saved.allowedPeer
    $Port = $saved.port
}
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
# Installed toolset stays in place beside matching debugger DLLs. No SDK installer, PATH or
# registry mutation. An explicit but invalid location is not silently replaced with another one.
if ($CdbPath) { $CdbPath = Assert-LocalPath $CdbPath }
else {
    foreach ($candidate in @(
        (Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\Debuggers\x64\cdb.exe'),
        (Join-Path $env:ProgramFiles 'Windows Kits\10\Debuggers\x64\cdb.exe')
    )) {
        Assert-LocalPath $candidate | Out-Null
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { $CdbPath = $candidate; break }
    }
}
if (-not $CdbPath -or -not (Test-Path -LiteralPath $CdbPath -PathType Leaf)) {
    Write-Warning 'CDB prerequisite unavailable. Operator: install only Debugging Tools for Windows (x64), or supply -CdbPath to the installed cdb.exe. No installer was run; management/results will remain available.'
}
# Use the normal per-user SOS installation in place, matching ServerConfiguration.SosPath.
# No package pin, NuGet store inspection, payload copy or dependency installation occurs here.
$sos = Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::UserProfile)) '.dotnet\sos\sos.dll'
if (-not (Test-Path -LiteralPath $sos -PathType Leaf)) {
    Write-Warning 'SOS prerequisite unavailable at %USERPROFILE%\.dotnet\sos\sos.dll. Install x64 SOS for this Windows user. No installer was run; management/results will remain available.'
}
# Scrub hooks before even the first SDK inventory subprocess, not just analyzer startup.
foreach ($entry in @(Get-ChildItem Env: | Where-Object { $_.Name -match '^(DOTNET_|CORECLR_|COR_|COMPlus_|NUGET_|_NT_)|^INIT$' })) {
    Remove-Item -LiteralPath ('Env:' + $entry.Name)
}
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_EnableDiagnostics = '0'
$sdks = & $dotnet --list-sdks
if ($LASTEXITCODE -ne 0 -or -not ($sdks | Where-Object { $_ -match '^10\.0\.' })) { throw 'Existing .NET 10 SDK required. No machine/global tool or runtime will be installed.' }

# Refuse replacement of an active server's private application files.
$lockPath = Join-Path $StateRoot 'server.lock'
Assert-LocalPath $lockPath | Out-Null
$ownership = [IO.File]::Open($lockPath, 'OpenOrCreate', 'ReadWrite', 'None')
try {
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
    if (-not $existingConfiguration) {
        $configuration = @{ bindAddress = $bind.ToString(); port = $Port; allowedPeer = $peer.ToString(); inbox = $Inbox; stateRoot = $StateRoot }
        [IO.File]::WriteAllText($configPath, ($configuration | ConvertTo-Json))
    }

    if (-not $existingConfiguration) {
        $pairing = Ensure-PrivateDirectory (Join-Path $StateRoot 'pairing')
        $secrets = Ensure-PrivateDirectory (Join-Path $pairing 'secrets')
        $pairedToken = Join-Path $secrets 'windows-dump-token'
        Assert-PrivateFile $pairedToken
        if (-not (Test-Path -LiteralPath $pairedToken)) { [IO.File]::WriteAllText($pairedToken, $token) }
        $uriAddress = if ($bind.AddressFamily -eq [Net.Sockets.AddressFamily]::InterNetworkV6) { '[' + $bind.ToString() + ']' } else { $bind.ToString() }
        $fragment = @{ mcp = @{ windows_dump = @{ type = 'remote'; url = "http://${uriAddress}:$Port/mcp"; enabled = $true; oauth = $false; headers = @{ Authorization = 'Bearer {file:./secrets/windows-dump-token}' } } } }
        $fragmentPath = Join-Path $pairing 'opencode-merge-fragment.json'
        Assert-LocalPath $fragmentPath | Out-Null
        if (-not (Test-Path -LiteralPath $fragmentPath)) { [IO.File]::WriteAllText($fragmentPath, ($fragment | ConvertTo-Json -Depth 6)) }
    }
    $token = $null
    Write-Host 'Existing endpoint/configuration/token/pairing are preserved. Initial pairing material stays private under state-root/pairing; no automatic Linux registration. Never paste tokens into chat.'
    Write-Host 'No firewall rule was changed. Non-loopback WSL access may require an operator-approved interface/peer-scoped rule.'
    Write-Host 'Starting generic CDB command bridge. Commands are forwarded as text; this is not a read-only sandbox.'
} finally {
    $ownership.Dispose()
}
if ($ImportDump) {
    $ImportDump = Assert-LocalPath $ImportDump
    & $dotnet (Join-Path $server 'OpenCodeAvalonia.DumpMcp.dll') --config $configPath --import-dump $ImportDump
    if ($LASTEXITCODE -ne 0) { throw 'Dump import failed; source was not moved or deleted. No analyzer was started.' }
}
if ($PrepareFixture) {
    & $dotnet (Join-Path $server 'OpenCodeAvalonia.DumpMcp.dll') --config $configPath --prepare-fixture
    if ($LASTEXITCODE -ne 0) { throw 'Owned fixture preparation failed; incomplete private bundle retained. No user process was captured.' }
}
if ($TestUnicode) {
    Write-Host 'Running the same known Unicode fixture commands directly in CDB and through the bridge. Results will appear in server_status.'
    if ($CdbPath) { & $dotnet (Join-Path $server 'OpenCodeAvalonia.DumpMcp.dll') --config $configPath --cdb $CdbPath --unicode-test }
    else { & $dotnet (Join-Path $server 'OpenCodeAvalonia.DumpMcp.dll') --config $configPath --unicode-test }
    if ($LASTEXITCODE -ne 0) { throw 'Unicode test startup failed; existing state was preserved.' }
}
if ($CdbPath) { & $dotnet (Join-Path $server 'OpenCodeAvalonia.DumpMcp.dll') --config $configPath --cdb $CdbPath }
else { & $dotnet (Join-Path $server 'OpenCodeAvalonia.DumpMcp.dll') --config $configPath }
exit $LASTEXITCODE
