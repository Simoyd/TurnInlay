param(
    [Parameter(Position = 0, ValueFromRemainingArguments = $true)]
    [string[]]$DotnetTestArgs,

    [Parameter()]
    [ValidateRange(1, 3600)]
    [int]$TimeoutSeconds = 480
)

function Test-VSTestOption {
    param(
        [string[]]$Arguments,
        [string]$Name
    )

    foreach ($argument in $Arguments) {
        if ($argument -eq "--") {
            break
        }
        if ($argument -eq $Name -or $argument.StartsWith($Name + "=", [StringComparison]::Ordinal)) {
            return $true
        }
    }

    return $false
}

function Add-VSTestOptionBeforeRunSettings {
    param(
        [string[]]$Arguments,
        [string]$Name,
        [string]$Value
    )

    $result = New-Object System.Collections.Generic.List[string]
    $inserted = $false
    foreach ($argument in $Arguments) {
        if (-not $inserted -and $argument -eq "--") {
            [void]$result.Add($Name)
            [void]$result.Add($Value)
            $inserted = $true
        }
        [void]$result.Add($argument)
    }
    if (-not $inserted) {
        [void]$result.Add($Name)
        [void]$result.Add($Value)
    }

    return $result.ToArray()
}

$DotnetTestArgs = @($DotnetTestArgs)
if ($DotnetTestArgs.Count -eq 0) {
    $DotnetTestArgs = @("OpenCodeAvalonia.sln", "--filter", "Speed!=Slow", "-m:1")
}

for ($index = 0; $index -lt $DotnetTestArgs.Count; $index++) {
    $argument = $DotnetTestArgs[$index]
    if ($argument -eq "--") {
        break
    }
    if ($argument -eq "--blame-hang-dump-type") {
        if ($index + 1 -ge $DotnetTestArgs.Count
            -or $DotnetTestArgs[$index + 1] -eq "--"
            -or $DotnetTestArgs[$index + 1] -ne "none") {
            throw "scripts/dotnet-test-measured.ps1 permits only --blame-hang-dump-type none."
        }
    }
    elseif ($argument.StartsWith("--blame-hang-dump-type=", [StringComparison]::Ordinal)
        -and $argument.Substring("--blame-hang-dump-type=".Length) -ne "none") {
        throw "scripts/dotnet-test-measured.ps1 permits only --blame-hang-dump-type=none."
    }
    elseif ($argument -eq "--blame-hang-timeout"
        -and ($index + 1 -ge $DotnetTestArgs.Count -or $DotnetTestArgs[$index + 1] -eq "--")) {
        throw "scripts/dotnet-test-measured.ps1 requires a value after --blame-hang-timeout."
    }
    elseif ($argument -eq "--blame-hang-timeout=") {
        throw "scripts/dotnet-test-measured.ps1 requires a value in --blame-hang-timeout=<value>."
    }
}

if (-not (Test-VSTestOption $DotnetTestArgs "--blame-hang-timeout")) {
    $DotnetTestArgs = Add-VSTestOptionBeforeRunSettings $DotnetTestArgs "--blame-hang-timeout" "90s"
}
if (-not (Test-VSTestOption $DotnetTestArgs "--blame-hang-dump-type")) {
    $DotnetTestArgs = Add-VSTestOptionBeforeRunSettings $DotnetTestArgs "--blame-hang-dump-type" "none"
}

$displayCommand = "dotnet test " + ($DotnetTestArgs -join " ")
Write-Host "Running: $displayCommand"
Write-Host "[test-watchdog] stage=measured-dotnet-test status=started deadline=${TimeoutSeconds}s"

$startInfo = [System.Diagnostics.ProcessStartInfo]::new()
$startInfo.FileName = "dotnet"
$startInfo.UseShellExecute = $false
foreach ($argument in @("test") + $DotnetTestArgs) {
    [void]$startInfo.ArgumentList.Add($argument)
}

$process = [System.Diagnostics.Process]::new()
$process.StartInfo = $startInfo
$stopwatch = [System.Diagnostics.Stopwatch]::StartNew()
try {
    if (-not $process.Start()) {
        throw "dotnet test did not start."
    }

    if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
        $cleanupFailure = $null
        try {
            if (-not $process.HasExited) {
                $process.Kill($true)
            }
        }
        catch {
            $cleanupFailure = "process-tree kill failed: $($_.Exception.Message)"
        }

        if (-not $process.WaitForExit(15000)) {
            $cleanupFailure = if ($cleanupFailure) {
                "$cleanupFailure; process did not exit within 15s cleanup deadline"
            }
            else {
                "process did not exit within 15s cleanup deadline"
            }
        }

        $stopwatch.Stop()
        if ($cleanupFailure) {
            Write-Error "[test-watchdog] stage=measured-dotnet-test status=cleanup-failed deadline=${TimeoutSeconds}s cleanup-deadline=15s exit=125 detail=$cleanupFailure"
            Write-Host ("dotnet test elapsed: {0:N1}s ({1:hh\:mm\:ss})" -f $stopwatch.Elapsed.TotalSeconds, $stopwatch.Elapsed)
            exit 125
        }

        Write-Error "[test-watchdog] stage=measured-dotnet-test status=timed-out deadline=${TimeoutSeconds}s exit=124 cleanup=kill-process-tree cleanup-deadline=15s"
        Write-Host ("dotnet test elapsed: {0:N1}s ({1:hh\:mm\:ss})" -f $stopwatch.Elapsed.TotalSeconds, $stopwatch.Elapsed)
        exit 124
    }

    $exitCode = $process.ExitCode
    $stopwatch.Stop()
    $status = if ($exitCode -eq 0) { "passed" } else { "failed" }
    Write-Host "[test-watchdog] stage=measured-dotnet-test status=$status deadline=${TimeoutSeconds}s exit=$exitCode"
    Write-Host ("dotnet test elapsed: {0:N1}s ({1:hh\:mm\:ss})" -f $stopwatch.Elapsed.TotalSeconds, $stopwatch.Elapsed)
    exit $exitCode
}
finally {
    $process.Dispose()
}
