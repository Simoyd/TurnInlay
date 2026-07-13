[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
. (Join-Path $repoRoot "scripts/agent-workflow-common.ps1")

function Assert-Equal {
    param(
        [object]$Expected,
        [object]$Actual,
        [string]$Message
    )

    if ($Expected -ne $Actual) {
        throw "$Message Expected '$Expected', actual '$Actual'."
    }
}

function Assert-True {
    param(
        [bool]$Condition,
        [string]$Message
    )

    if (-not $Condition) {
        throw $Message
    }
}

function Assert-Throws {
    param(
        [scriptblock]$Action,
        [string]$Message
    )

    try {
        & $Action
    }
    catch {
        return
    }

    throw $Message
}

function Invoke-TestGit {
    param(
        [string]$WorkingDirectory,
        [string[]]$Arguments
    )

    $output = & git -C $WorkingDirectory @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "git $($Arguments -join ' ') failed in '$WorkingDirectory': $($output -join [Environment]::NewLine)"
    }

    return ($output -join [Environment]::NewLine).Trim()
}

function New-TestCommit {
    param(
        [string]$Repository,
        [string]$Name,
        [string]$Content
    )

    [System.IO.File]::WriteAllText((Join-Path $Repository $Name), $Content)
    Invoke-TestGit $Repository @("add", "--", $Name) | Out-Null
    Invoke-TestGit $Repository @("commit", "--quiet", "-m", $Content) | Out-Null
    return Invoke-TestGit $Repository @("rev-parse", "HEAD")
}

$testRoot = Join-Path $repoRoot ("artifacts/workflow-script-tests-" + [Guid]::NewGuid().ToString("N"))
$junctions = New-Object System.Collections.Generic.List[string]

try {
    New-Item -ItemType Directory -Path $testRoot -Force | Out-Null

    $ancestryRepo = Join-Path $testRoot "ancestry"
    New-Item -ItemType Directory -Path $ancestryRepo | Out-Null
    & git init --quiet --initial-branch=task $ancestryRepo
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to initialize ancestry test repository."
    }
    Invoke-TestGit $ancestryRepo @("config", "user.name", "Workflow Script Tests") | Out-Null
    Invoke-TestGit $ancestryRepo @("config", "user.email", "workflow-tests@example.invalid") | Out-Null

    $base = New-TestCommit $ancestryRepo "state.txt" "base"
    Invoke-TestGit $ancestryRepo @("update-ref", "refs/remotes/origin/dev", $base) | Out-Null
    $relationship = Get-WorkflowAncestryRelationship $ancestryRepo
    Assert-Equal "Equal" $relationship.Relationship "Equal tips were misclassified."

    $taskAhead = New-TestCommit $ancestryRepo "state.txt" "task-ahead"
    $relationship = Get-WorkflowAncestryRelationship $ancestryRepo
    Assert-Equal "TaskAhead" $relationship.Relationship "Task-ahead history was misclassified."

    $remoteAhead = New-TestCommit $ancestryRepo "state.txt" "remote-ahead"
    Invoke-TestGit $ancestryRepo @("update-ref", "refs/remotes/origin/dev", $remoteAhead) | Out-Null
    Invoke-TestGit $ancestryRepo @("reset", "--hard", $taskAhead) | Out-Null
    $relationship = Get-WorkflowAncestryRelationship $ancestryRepo
    Assert-Equal "TaskContained" $relationship.Relationship "Already-contained task history was misclassified."

    New-TestCommit $ancestryRepo "task.txt" "task-diverged" | Out-Null
    $relationship = Get-WorkflowAncestryRelationship $ancestryRepo
    Assert-Equal "Diverged" $relationship.Relationship "Divergent history was misclassified."

    Assert-Throws {
        Get-WorkflowAncestryRelationship $ancestryRepo "missing-task-ref" "origin/dev" | Out-Null
    } "Missing refs must fail closed."

    $repoDrive = if ([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) {
        New-Object System.IO.DriveInfo([System.IO.Path]::GetPathRoot($repoRoot))
    }
    else {
        $null
    }
    $canRunNtfsPathTests = $null -ne $repoDrive -and $repoDrive.DriveType -eq [System.IO.DriveType]::Fixed
    if ($canRunNtfsPathTests) {
        $worktreeParent = Join-Path $testRoot "worktrees"
        $protectedRoot = Join-Path $testRoot "protected"
        New-Item -ItemType Directory -Path $worktreeParent, $protectedRoot | Out-Null

        $ordinary = Join-Path $worktreeParent "ordinary"
        New-Item -ItemType Directory -Path $ordinary | Out-Null
        $resolvedOrdinary = Get-WorkflowWindowsRawDeletionTarget $ordinary $worktreeParent $protectedRoot
        Assert-True ($resolvedOrdinary.StartsWith('\\?\')) "Ordinary Windows cleanup target did not return a resolved device path."

        $missing = Join-Path $worktreeParent "missing"
        Assert-Equal $null (Get-WorkflowWindowsRawDeletionTarget $missing $worktreeParent $protectedRoot) "Missing cleanup target should be an explicit no-op."

        $nested = Join-Path $ordinary "nested"
        New-Item -ItemType Directory -Path $nested | Out-Null
        Assert-Throws {
            Get-WorkflowWindowsRawDeletionTarget $nested $worktreeParent $protectedRoot | Out-Null
        } "Nested cleanup target must fail the direct-child guard."

        $longLeaf = "long-" + ("x" * 180)
        $longTarget = Join-Path $worktreeParent $longLeaf
        New-Item -ItemType Directory -Path $longTarget | Out-Null
        $resolvedLongTarget = Get-WorkflowWindowsRawDeletionTarget $longTarget $worktreeParent $protectedRoot
        Assert-True ($resolvedLongTarget.StartsWith('\\?\')) "Long cleanup target did not resolve safely."

        $junctionTarget = Join-Path $testRoot "junction-target"
        $junction = Join-Path $worktreeParent "junction"
        New-Item -ItemType Directory -Path $junctionTarget | Out-Null
        & cmd /c mklink /J $junction $junctionTarget | Out-Null
        if ($LASTEXITCODE -ne 0) {
            throw "Unable to create target-junction test fixture."
        }
        $junctions.Add($junction)
        Assert-Throws {
            Get-WorkflowWindowsRawDeletionTarget $junction $worktreeParent $protectedRoot | Out-Null
        } "Reparse-point cleanup target must fail closed."

        $aliasedParent = Join-Path $testRoot "aliased-parent"
        & cmd /c mklink /J $aliasedParent $protectedRoot | Out-Null
        if ($LASTEXITCODE -ne 0) {
            throw "Unable to create parent-junction test fixture."
        }
        $junctions.Add($aliasedParent)
        $protectedChild = Join-Path $protectedRoot "protected-child"
        New-Item -ItemType Directory -Path $protectedChild | Out-Null
        Assert-Throws {
            Get-WorkflowWindowsRawDeletionTarget (Join-Path $aliasedParent "protected-child") $aliasedParent $protectedRoot | Out-Null
        } "Parent alias into the protected root must fail closed."
    }
    elseif ([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) {
        Write-Host "Skipping NTFS path-identity tests because the checkout is accessed through a UNC path."
    }

    Write-Host "Workflow script tests passed."
}
finally {
    if ([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) {
        foreach ($junction in $junctions) {
            if (Test-Path -LiteralPath $junction) {
                & cmd /c rmdir $junction | Out-Null
            }
        }
    }

    if (Test-Path -LiteralPath $testRoot) {
        Remove-Item -LiteralPath $testRoot -Recurse -Force
    }
}
