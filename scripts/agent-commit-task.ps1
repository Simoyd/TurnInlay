[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$Message,

    [string[]]$Paths = @(),

    [switch]$All,

    [switch]$IncludePreStaged,

    [string]$ValidationEvidence,

    [string]$WorktreeParent = "C:\Users\operator\source\repos\worktrees",

    [string]$ProtectedRoot = "C:\Users\operator\source\repos\OpenCodeAvalonia"
)

. (Join-Path $PSScriptRoot "agent-workflow-common.ps1")
trap {
    if ($_.Exception.Message -notlike "Agent workflow blocked at *") {
        Write-Host "[agent-workflow:blocked] stage: script-error"
        Write-Host "[agent-workflow:blocked] reason: $($_.Exception.Message)"
    }
    exit 1
}

$context = Assert-WorkflowTaskWorktree (Get-Location).Path $WorktreeParent $ProtectedRoot
Assert-WorkflowNoUnmergedPaths $context.RepoRoot

if ($All -and $Paths.Count -gt 0) {
    Stop-Workflow "argument-validation" "Use either -All or -Paths, not both."
}

$preStaged = Invoke-WorkflowGit @("diff", "--cached", "--name-status") $context.RepoRoot "pre-staged-check" "Unable to inspect pre-existing staged changes."
if ($Paths.Count -gt 0 -and -not $IncludePreStaged -and -not [string]::IsNullOrWhiteSpace($preStaged)) {
    Stop-Workflow "pre-staged-check" "The index already has staged changes before explicit -Paths staging. Refusing to mix path-selected changes with pre-staged content." @{
        branch = $context.Branch
        worktree = $context.RepoRoot
        preStaged = $preStaged
        next = "Commit or unstage the pre-existing staged changes, or rerun with -IncludePreStaged after confirming they belong in the same commit."
    }
}

if (-not [string]::IsNullOrWhiteSpace($context.Status)) {
    Write-WorkflowStep "Current working tree changes are present."
    Write-Host $context.Status
}

if ($Paths.Count -gt 0) {
    Write-WorkflowStep "Staging explicit path list."
    Invoke-WorkflowGit (@("add", "--") + $Paths) $context.RepoRoot "stage-paths" "Unable to stage one or more requested paths."
}
elseif ($All) {
    Write-WorkflowStep "Staging all changes in the task worktree."
    Invoke-WorkflowGit @("add", "-A") $context.RepoRoot "stage-all" "Unable to stage all changes."
}
else {
    Write-WorkflowStep "No staging flag was supplied; committing currently staged changes only."
}

Assert-WorkflowNoUnmergedPaths $context.RepoRoot
Assert-WorkflowNoSecretLikeStagedFiles $context.RepoRoot

$staged = Invoke-WorkflowGit @("diff", "--cached", "--name-status") $context.RepoRoot "staged-check" "Unable to inspect staged changes."
if ([string]::IsNullOrWhiteSpace($staged)) {
    Stop-Workflow "staged-check" "There are no staged changes to commit. Supply -Paths, use -All, or stage intentionally before running this script." @{
        repoRoot = $context.RepoRoot
        branch = $context.Branch
        status = Get-WorkflowStatusShort $context.RepoRoot
    }
}

Write-WorkflowStep "Staged changes that will be committed:"
Write-Host $staged

Invoke-WorkflowGit @("commit", "-m", $Message) $context.RepoRoot "commit" "git commit failed. Fix the reported issue and create a new commit; do not amend unless policy explicitly allows it."
$commit = Invoke-WorkflowGit @("rev-parse", "--short=12", "HEAD") $context.RepoRoot "commit-hash" "Unable to read the new commit hash."
$remaining = Get-WorkflowStatusShort $context.RepoRoot

Write-WorkflowSuccess "Task branch commit created."
Write-WorkflowSummary @{
    branch = $context.Branch
    commit = $commit
    worktree = $context.RepoRoot
    remainingStatus = $(if ([string]::IsNullOrWhiteSpace($remaining)) { "clean" } else { $remaining })
    validationEvidence = $(if ([string]::IsNullOrWhiteSpace($ValidationEvidence)) { "not supplied; final response must still report validation separately" } else { $ValidationEvidence })
    pushed = "no; parent task branches stay local unless merge-to-dev or explicit branch push is requested"
}
