param(
    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$DotnetTestArgs
)

if ($DotnetTestArgs.Count -eq 0) {
    $DotnetTestArgs = @("OpenCodeAvalonia.sln")
}

$displayCommand = "dotnet test " + ($DotnetTestArgs -join " ")
Write-Host "Running: $displayCommand"

$stopwatch = [System.Diagnostics.Stopwatch]::StartNew()
& dotnet test @DotnetTestArgs
$exitCode = $LASTEXITCODE
$stopwatch.Stop()

Write-Host ("dotnet test elapsed: {0:N1}s ({1:hh\:mm\:ss})" -f $stopwatch.Elapsed.TotalSeconds, $stopwatch.Elapsed)
exit $exitCode
