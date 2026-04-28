[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$TaskSlug,

    [string]$BranchName,

    [string]$WorktreeName,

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

Assert-WorkflowSlug $TaskSlug
if ([string]::IsNullOrWhiteSpace($BranchName)) {
    $BranchName = "ai/$TaskSlug"
}
if ([string]::IsNullOrWhiteSpace($WorktreeName)) {
    $WorktreeName = "OpenCodeAvalonia-$TaskSlug"
}

Assert-WorkflowBranchName $BranchName "ai/"
Assert-WorkflowSlug $WorktreeName "worktree-name-validation"

$repoRoot = ConvertTo-FullPath (Join-Path $PSScriptRoot "..")
$actualRepoRoot = Get-WorkflowRepoRoot $repoRoot
if (-not (Test-PathEqual $repoRoot $actualRepoRoot)) {
    Stop-Workflow "repo-root" "Script root does not match the Git repository root." @{
        scriptRoot = $repoRoot
        gitRoot = $actualRepoRoot
    }
}

if (-not (Test-PathEqual $repoRoot $ProtectedRoot)) {
    Stop-Workflow "bootstrap-root" "Task-worktree creation must be launched from the protected root checkout's script copy, not from an existing task worktree." @{
        scriptRepoRoot = $repoRoot
        protectedRoot = $ProtectedRoot
        next = "Use the existing assigned task worktree for this thread, or start a new user context before creating another task worktree."
    }
}

if (-not (Test-Path -LiteralPath $WorktreeParent -PathType Container)) {
    Stop-Workflow "worktree-parent" "The exact task-worktree parent does not exist." @{
        requiredParent = $WorktreeParent
    }
}

$worktreePath = ConvertTo-FullPath (Join-Path $WorktreeParent $WorktreeName)
if (-not (Test-PathUnder $worktreePath $WorktreeParent)) {
    Stop-Workflow "worktree-path" "Resolved worktree path is not under the configured task-worktree parent." @{
        worktreePath = $worktreePath
        worktreeParent = $WorktreeParent
    }
}

if (Test-Path -LiteralPath $worktreePath) {
    Stop-Workflow "worktree-path" "Target worktree path already exists. Reuse only if it is this thread's assigned worktree; otherwise choose a new slug." @{
        worktreePath = $worktreePath
    }
}

if (Test-WorkflowGitSuccess @("show-ref", "--verify", "--quiet", "refs/heads/$BranchName") $repoRoot) {
    Stop-Workflow "branch-exists" "Local branch already exists. Reuse only if it is this thread's assigned task branch; otherwise choose a new slug." @{
        branch = $BranchName
    }
}

if (Test-WorkflowRemoteBranchExists $repoRoot $BranchName) {
    Stop-Workflow "remote-branch-exists" "A same-named remote task branch already exists, but normal task branches stay local and are not reused from the server." @{
        branch = $BranchName
        remote = "origin"
        next = "Choose a different task slug or inspect the remote branch manually before proceeding."
    }
}

Write-WorkflowStep "Fetching origin before creating task worktree."
Invoke-WorkflowGit @("fetch", "origin") $repoRoot "fetch-origin" "Unable to fetch origin."
Invoke-WorkflowGit @("rev-parse", "--verify", "origin/dev") $repoRoot "origin-dev" "Remote origin/dev is unavailable after fetch."

Write-WorkflowStep "Creating task worktree '$worktreePath' on branch '$BranchName' from origin/dev."
Invoke-WorkflowGit @("worktree", "add", "-b", $BranchName, $worktreePath, "origin/dev") $repoRoot "worktree-add" "Unable to create the task worktree."

$createdRoot = Get-WorkflowRepoRoot $worktreePath
$createdBranch = Get-WorkflowBranch $createdRoot
$createdStatus = Get-WorkflowStatusShort $createdRoot

if (-not (Test-PathEqual $createdRoot $worktreePath) -or $createdBranch -ne $BranchName -or -not [string]::IsNullOrWhiteSpace($createdStatus)) {
    Stop-Workflow "worktree-verify" "Created worktree did not end in the expected clean task-branch state." @{
        expectedPath = $worktreePath
        actualRoot = $createdRoot
        expectedBranch = $BranchName
        actualBranch = $createdBranch
        status = $createdStatus
    }
}

Write-WorkflowSuccess "Task worktree is ready."
Write-WorkflowSummary @{
    branch = $BranchName
    worktree = $worktreePath
    base = "origin/dev"
    status = "clean"
    next = "Run reads, edits, tests, and commits from this worktree only."
}
