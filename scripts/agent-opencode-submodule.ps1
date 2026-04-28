[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet("Init", "PrepareBranch", "PublishCurrent", "VerifyGitlink")]
    [string]$Action,

    [string]$BranchName,

    [switch]$AllowExistingRemote,

    [string]$WorktreeParent = "C:\Users\operator\source\repos\worktrees",

    [string]$ProtectedRoot = "C:\Users\operator\source\repos\OpenCodeAvalonia",

    [string]$ExpectedRemote = "https://github.com/Simoyd/opencode.git"
)

. (Join-Path $PSScriptRoot "agent-workflow-common.ps1")
trap {
    if ($_.Exception.Message -notlike "Agent workflow blocked at *") {
        Write-Host "[agent-workflow:blocked] stage: script-error"
        Write-Host "[agent-workflow:blocked] reason: $($_.Exception.Message)"
    }
    exit 1
}

function Initialize-OpenCodeSubmodule {
    param([string]$ParentRoot)

    Write-WorkflowStep "Initializing upstream/opencode at the parent-recorded gitlink."
    Invoke-WorkflowGit @("submodule", "update", "--init", "--", "upstream/opencode") $ParentRoot "submodule-init" "Unable to initialize upstream/opencode inside this task worktree." | Out-Null
    $submoduleRoot = Get-WorkflowSubmodulePath $ParentRoot
    if (-not (Test-Path -LiteralPath (Join-Path $submoduleRoot ".git"))) {
        Stop-Workflow "submodule-init" "upstream/opencode did not initialize as a Git submodule." @{
            submoduleRoot = $submoduleRoot
        }
    }

    Assert-WorkflowSubmoduleRemote $submoduleRoot $ExpectedRemote | Out-Null
    return $submoduleRoot
}

function Get-ExistingOpenCodeSubmodule {
    param([string]$ParentRoot)

    $submoduleRoot = Get-WorkflowSubmodulePath $ParentRoot
    if (-not (Test-Path -LiteralPath (Join-Path $submoduleRoot ".git"))) {
        Stop-Workflow "submodule-not-initialized" "upstream/opencode is not initialized. Run -Action Init before source work; PublishCurrent will not reset the submodule to the parent gitlink." @{
            submoduleRoot = $submoduleRoot
            next = "If you already made upstream edits elsewhere, do not run Init over them; recover that state first."
        }
    }

    Assert-WorkflowSubmoduleRemote $submoduleRoot $ExpectedRemote | Out-Null
    return $submoduleRoot
}

function Get-OpenCodeBranchForPublish {
    param([string]$SubmoduleRoot)

    if (-not [string]::IsNullOrWhiteSpace($BranchName)) {
        Assert-WorkflowBranchName $BranchName "avalonia/"
        return $BranchName
    }

    $branch = Get-WorkflowBranch $SubmoduleRoot
    Assert-WorkflowBranchName $branch "avalonia/"
    return $branch
}

$context = Assert-WorkflowTaskWorktree (Get-Location).Path $WorktreeParent $ProtectedRoot

if ($Action -eq "Init") {
    $submoduleRoot = Initialize-OpenCodeSubmodule $context.RepoRoot
    $gitlink = Invoke-WorkflowGit @("rev-parse", "HEAD:upstream/opencode") $context.RepoRoot "gitlink" "Unable to read parent gitlink."
    $head = Invoke-WorkflowGit @("rev-parse", "HEAD") $submoduleRoot "submodule-head" "Unable to read upstream/opencode HEAD."
    $status = Invoke-WorkflowGit @("status", "--short", "--untracked-files=no") $submoduleRoot "submodule-status" "Unable to inspect upstream/opencode tracked status."
    if ($gitlink -ne $head) {
        Stop-Workflow "submodule-gitlink" "Submodule HEAD does not match the parent-recorded gitlink after initialization." @{
            parentGitlink = $gitlink
            submoduleHead = $head
        }
    }
    if (-not [string]::IsNullOrWhiteSpace($status)) {
        Stop-Workflow "submodule-status" "upstream/opencode has tracked local changes before the requested upstream work." @{
            status = $status
        }
    }

    Write-WorkflowSuccess "upstream/opencode is initialized, clean, and aligned to the parent gitlink."
    Write-WorkflowSummary @{
        parentBranch = $context.Branch
        parentWorktree = $context.RepoRoot
        upstreamCommit = $head
        submoduleRoot = $submoduleRoot
        remote = $ExpectedRemote
        next = "Use PrepareBranch before committing upstream source changes."
    }
    return
}

if ($Action -eq "PrepareBranch") {
    if ([string]::IsNullOrWhiteSpace($BranchName)) {
        Stop-Workflow "argument-validation" "PrepareBranch requires -BranchName under avalonia/."
    }
    Assert-WorkflowBranchName $BranchName "avalonia/"
    $submoduleRoot = Initialize-OpenCodeSubmodule $context.RepoRoot
    $status = Invoke-WorkflowGit @("status", "--short", "--untracked-files=no") $submoduleRoot "submodule-status" "Unable to inspect upstream/opencode tracked status."
    if (-not [string]::IsNullOrWhiteSpace($status)) {
        Stop-Workflow "submodule-status" "upstream/opencode has tracked local changes before branch preparation." @{
            status = $status
        }
    }

    Invoke-WorkflowGit @("fetch", "origin") $submoduleRoot "submodule-fetch" "Unable to fetch upstream/opencode origin."
    $remoteBranchExists = Test-WorkflowRemoteBranchExists $submoduleRoot $BranchName
    if ($remoteBranchExists -and -not $AllowExistingRemote) {
        Stop-Workflow "remote-branch-collision" "Remote upstream task branch already exists. Re-run with -AllowExistingRemote only after verifying it is the same task lineage." @{
            remote = $ExpectedRemote
            branch = $BranchName
        }
    }

    if (Test-WorkflowGitSuccess @("show-ref", "--verify", "--quiet", "refs/heads/$BranchName") $submoduleRoot) {
        Invoke-WorkflowGit @("switch", $BranchName) $submoduleRoot "submodule-switch" "Unable to switch to the existing local upstream task branch."
        if ($remoteBranchExists -and -not (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", "origin/$BranchName", "HEAD") $submoduleRoot)) {
            Stop-Workflow "remote-branch-lineage" "Existing local upstream branch does not contain the same-named remote branch; refusing ambiguous reuse." @{
                branch = $BranchName
                remoteRef = "origin/$BranchName"
                next = "Inspect the branch lineage manually and choose a new avalonia/... branch if this is another task's work."
            }
        }
    }
    elseif ($remoteBranchExists -and $AllowExistingRemote) {
        Invoke-WorkflowGit @("switch", "-c", $BranchName, "--track", "origin/$BranchName") $submoduleRoot "submodule-switch" "Unable to create a local upstream task branch tracking the existing remote branch."
    }
    else {
        Invoke-WorkflowGit @("switch", "-c", $BranchName) $submoduleRoot "submodule-switch" "Unable to create the upstream task branch."
    }

    $head = Invoke-WorkflowGit @("rev-parse", "HEAD") $submoduleRoot "submodule-head" "Unable to read upstream/opencode HEAD."
    Write-WorkflowSuccess "upstream/opencode task branch is ready."
    Write-WorkflowSummary @{
        upstreamBranch = $BranchName
        upstreamCommit = $head
        submoduleRoot = $submoduleRoot
        remote = $ExpectedRemote
        next = "Make upstream source edits, validate, commit inside upstream/opencode, then run PublishCurrent."
    }
    return
}

if ($Action -eq "PublishCurrent") {
    $submoduleRoot = Get-ExistingOpenCodeSubmodule $context.RepoRoot
    $publishBranch = Get-OpenCodeBranchForPublish $submoduleRoot
    $currentBranch = Get-WorkflowBranch $submoduleRoot
    if ([string]::IsNullOrWhiteSpace($currentBranch) -or $currentBranch -ne $publishBranch) {
        Stop-Workflow "submodule-branch" "PublishCurrent requires upstream/opencode to be on the exact avalonia/... branch being published; detached HEAD publication is refused." @{
            currentBranch = $currentBranch
            publishBranch = $publishBranch
            submoduleRoot = $submoduleRoot
            next = "Run PrepareBranch before edits, or switch to the intended local upstream task branch after verifying lineage."
        }
    }
    $trackedStatus = Invoke-WorkflowGit @("status", "--short", "--untracked-files=no") $submoduleRoot "submodule-status" "Unable to inspect upstream/opencode tracked status."
    if (-not [string]::IsNullOrWhiteSpace($trackedStatus)) {
        Stop-Workflow "submodule-status" "upstream/opencode has uncommitted tracked changes. Commit the upstream source change before publication." @{
            status = $trackedStatus
            upstreamBranch = $publishBranch
        }
    }

    $commit = Invoke-WorkflowGit @("rev-parse", "HEAD") $submoduleRoot "submodule-head" "Unable to read upstream/opencode HEAD."
    Invoke-WorkflowGit @("fetch", "origin") $submoduleRoot "submodule-fetch" "Unable to fetch upstream/opencode origin before publication."
    if (Test-WorkflowRemoteBranchExists $submoduleRoot $publishBranch) {
        $remoteRef = "origin/$publishBranch"
        if (-not (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", $remoteRef, "HEAD") $submoduleRoot)) {
            Stop-Workflow "remote-branch-collision" "Remote upstream task branch is not an ancestor of local HEAD; refusing non-fast-forward publication." @{
                remote = $ExpectedRemote
                branch = $publishBranch
                localCommit = $commit
                remoteRef = $remoteRef
            }
        }
    }

    Write-WorkflowStep "Pushing upstream/opencode task branch for gitlink fetchability."
    Invoke-WorkflowGit @("push", "-u", "origin", "HEAD:refs/heads/$publishBranch") $submoduleRoot "submodule-push" "Unable to push the upstream task branch for gitlink fetchability."
    Invoke-WorkflowGit @("fetch", "origin", $publishBranch) $submoduleRoot "submodule-fetch-published" "Unable to fetch the published upstream task branch."
    if (-not (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", $commit, "origin/$publishBranch") $submoduleRoot)) {
        Stop-Workflow "submodule-reachability" "Published branch does not contain the exact upstream commit." @{
            branch = $publishBranch
            commit = $commit
            remote = $ExpectedRemote
        }
    }

    Write-WorkflowSuccess "upstream/opencode commit is published for parent gitlink fetchability."
    Write-WorkflowSummary @{
        upstreamBranch = $publishBranch
        upstreamCommit = $commit
        remote = $ExpectedRemote
        parentBranch = $context.Branch
        parentWorktree = $context.RepoRoot
        parentBranchPushed = "no"
        sidecarProof = "not proven by this script; run supported current-RID sidecar validation or capability-gate runtime consumers"
    }
    return
}

if ($Action -eq "VerifyGitlink") {
    $submoduleRoot = Initialize-OpenCodeSubmodule $context.RepoRoot
    $gitlink = Invoke-WorkflowGit @("rev-parse", "HEAD:upstream/opencode") $context.RepoRoot "gitlink" "Unable to read parent gitlink."
    Invoke-WorkflowGit @("fetch", "origin") $submoduleRoot "submodule-fetch" "Unable to fetch upstream/opencode origin for gitlink reachability."
    $contains = Get-WorkflowOriginRefsContainingCommit $submoduleRoot $gitlink
    if ([string]::IsNullOrWhiteSpace($contains)) {
        Stop-Workflow "gitlink-reachability" "Parent gitlink is not reachable from any fetched upstream/opencode remote branch." @{
            parentGitlink = $gitlink
            remote = $ExpectedRemote
            next = "Publish a safe avalonia/... upstream task branch or stop before merging the parent branch to origin/dev."
        }
    }

    Write-WorkflowSuccess "Parent upstream/opencode gitlink is reachable from the configured remote."
    Write-WorkflowSummary @{
        parentBranch = $context.Branch
        parentWorktree = $context.RepoRoot
        parentGitlink = $gitlink
        containingRemoteBranches = $contains
        remote = $ExpectedRemote
        sidecarProof = "not proven by this script; runtime-consuming seams still need custom sidecar proof or fail-closed capability gating"
    }
    return
}
