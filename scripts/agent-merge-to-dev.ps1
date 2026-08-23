# OPERATOR-OWNED REMOTE PUBLICATION ROUTE. Ordinary agents use agent-closeout-dev-local.sh and must not invoke this script.
[CmdletBinding()]
param(
    [string]$ValidationCommand,

    [string[]]$ValidationArguments = @(),

    [switch]$SkipValidation,

    [string]$PriorValidationEvidence,

    [ValidateSet("NotApplicable", "Proven", "CapabilityGated", "Blocked")]
    [string]$SidecarProofState = "NotApplicable",

    [string]$WorktreeParent = "C:\Users\operator\source\repos\worktrees",

    [string]$ProtectedRoot = "C:\Users\operator\source\repos\OpenCodeAvalonia",

    [string]$ExpectedSubmoduleRemote = "https://github.com/Simoyd/opencode.git",

    [string]$UpstreamBranch
)

. (Join-Path $PSScriptRoot "agent-workflow-common.ps1")
trap {
    if ($_.Exception.Message -notlike "Agent workflow blocked at *") {
        Write-Host "[agent-workflow:blocked] stage: script-error"
        Write-Host "[agent-workflow:blocked] reason: $($_.Exception.Message)"
    }
    exit 1
}

function Invoke-ValidationCommand {
    param(
        [string]$Command,
        [string[]]$Arguments,
        [string]$WorkingDirectory
    )

    if ([string]::IsNullOrWhiteSpace($Command)) {
        Write-WorkflowStep "Running default merge validation: dotnet build OpenCodeAvalonia.sln"
        Invoke-WorkflowNative "dotnet" @("build", "OpenCodeAvalonia.sln") $WorkingDirectory "validation" "dotnet build failed. Remote origin/dev was not updated." | Out-Null
        $measuredTestScript = Join-Path $PSScriptRoot "dotnet-test-measured.ps1"
        Write-WorkflowStep "Running default merge validation: bounded canonical fast suite"
        Invoke-WorkflowNative "pwsh" @("-NoLogo", "-NoProfile", "-File", $measuredTestScript, "OpenCodeAvalonia.sln", "--filter", "Speed!=Slow", "-m:1") $WorkingDirectory "validation" "Bounded fast dotnet test suite failed. Remote origin/dev was not updated." | Out-Null
        return "dotnet build OpenCodeAvalonia.sln; pwsh -NoLogo -NoProfile -File scripts/dotnet-test-measured.ps1 OpenCodeAvalonia.sln --filter Speed!=Slow -m:1"
    }

    Write-WorkflowStep "Running custom merge validation: $Command $($Arguments -join ' ')"
    Invoke-WorkflowNative $Command $Arguments $WorkingDirectory "validation" "Validation command failed. Remote origin/dev was not updated." | Out-Null
    return "$Command $($Arguments -join ' ')".Trim()
}

function Assert-CleanupCoordinator {
    param([string]$Root)

    if (-not (Test-Path -LiteralPath $Root -PathType Container)) {
        Stop-Workflow "cleanup-coordinator" "Protected root checkout is unavailable before push; refusing to update origin/dev because closeout cleanup would not have a safe coordinator." @{
            protectedRoot = $Root
            next = "Restore or identify the protected root checkout, then rerun merge-to-dev."
        }
    }

    $rootGit = Get-WorkflowRepoRoot $Root
    if (-not (Test-PathEqual $rootGit $Root)) {
        Stop-Workflow "cleanup-coordinator" "Protected root path is not its own Git top-level before push; refusing to update origin/dev." @{
            protectedRoot = $Root
            actualGitRoot = $rootGit
        }
    }

    return $rootGit
}

function Sync-ProtectedRootAfterPush {
    param(
        [string]$Root,
        [string]$RemoteCommit,
        [string]$ExpectedRemote
    )

    if (-not (Test-Path -LiteralPath $Root -PathType Container)) {
        Write-WorkflowStep "Protected root checkout path does not exist; skipping root sync review: $Root"
        return "skipped: protected root path missing"
    }

    Assert-CleanupCoordinator $Root | Out-Null
    return Sync-WorkflowProtectedRootToOriginDev $Root $RemoteCommit $ExpectedRemote "root-sync"
}

function Remove-CompletedTaskWorktree {
    param(
        [string]$TaskRoot,
        [string]$TaskBranch,
        [string]$CoordinatorRoot,
        [string]$WorktreeParent,
        [string]$ProtectedRoot,
        [string]$ExpectedSubmoduleRemote
    )

    $status = Get-WorkflowTrackedStatusShort $TaskRoot
    if (-not [string]::IsNullOrWhiteSpace($status)) {
        Stop-Workflow "cleanup-status" "Task worktree is not clean after push; leaving it in place." @{
            taskRoot = $TaskRoot
            status = $status
        }
    }

    if (-not (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", "HEAD", "origin/dev") $TaskRoot)) {
        Stop-Workflow "cleanup-reachability" "Task branch tip is not reachable from origin/dev; leaving worktree in place." @{
            taskRoot = $TaskRoot
            branch = $TaskBranch
        }
    }

    Assert-WorkflowCleanupOperationState $TaskRoot "cleanup-operation-state"

    $rootCleanupReadiness = Assert-WorkflowProtectedRootReadyForCleanup $ProtectedRoot "cleanup-protected-root"
    Write-WorkflowStep "Protected-root cleanup readiness: $rootCleanupReadiness"

    $liveSmokeCleanup = Remove-WorkflowLiveSmokeEvidence $TaskRoot "cleanup-live-smoke"
    Write-WorkflowStep "Live Smoke evidence cleanup: $liveSmokeCleanup"

    $artifactSummary = Assert-WorkflowCleanupArtifactsSafe $TaskRoot "cleanup-artifacts"
    Write-WorkflowStep "Cleanup artifact classification: $artifactSummary"

    $submoduleRoot = Get-WorkflowSubmodulePath $TaskRoot
    $hadInitializedSubmodule = Test-Path -LiteralPath (Join-Path $submoduleRoot ".git")
    if ($hadInitializedSubmodule) {
        $submoduleTracked = Invoke-WorkflowGit @("status", "--short", "--untracked-files=no") $submoduleRoot "cleanup-submodule-status" "Unable to inspect upstream/opencode tracked source status before cleanup."
        if (-not [string]::IsNullOrWhiteSpace($submoduleTracked)) {
            Stop-Workflow "cleanup-submodule-status" "upstream/opencode has tracked source changes; refusing task-worktree cleanup." @{
                submoduleRoot = $submoduleRoot
                status = $submoduleTracked
            }
        }

        $branchRecovery = Assert-WorkflowSubmoduleBranchesRecoverable $submoduleRoot $ExpectedSubmoduleRemote "cleanup-submodule-branches"
        Write-WorkflowStep "Submodule branch recoverability: $branchRecovery"

        Invoke-WorkflowGit @("-C", $TaskRoot, "submodule", "deinit", "-f", "--", "upstream/opencode") $CoordinatorRoot "cleanup-submodule-deinit" "Unable to deinitialize upstream/opencode in the completed task worktree."
    }

    $removal = Remove-WorkflowTaskWorktree $TaskRoot $CoordinatorRoot $hadInitializedSubmodule
    $rootCleanupVerification = Complete-WorkflowTaskWorktreeRemovalAttempt $removal $TaskRoot $ProtectedRoot $WorktreeParent "cleanup-worktree-remove" $ExpectedSubmoduleRemote

    Invoke-WorkflowGit @("worktree", "prune") $CoordinatorRoot "cleanup-prune" "Unable to prune stale worktree metadata."
    return [pscustomobject]@{
        Cleanup = $(if ($removal.UsedForce) { "task worktree removed with guarded Git force; metadata pruned" } else { "task worktree removed normally; metadata pruned" })
        RootVerification = $rootCleanupVerification
    }
}

$context = Assert-WorkflowTaskWorktree (Get-Location).Path $WorktreeParent $ProtectedRoot
Assert-WorkflowRemoteFetchAuthority $context.RepoRoot $script:AgentWorkflowDefaultParentRemote "parent-remote-authority" | Out-Null
Assert-WorkflowExpectedSubmoduleRemote $ExpectedSubmoduleRemote | Out-Null
if (-not [string]::IsNullOrWhiteSpace($context.Status)) {
    Stop-Workflow "preflight-status" "Task worktree must be clean before merge-to-dev closeout. Commit or remove changes first." @{
        branch = $context.Branch
        worktree = $context.RepoRoot
        status = $context.Status
    }
}

Assert-CleanupCoordinator $ProtectedRoot | Out-Null

Write-WorkflowStep "Fetching latest origin/dev."
Invoke-WorkflowGit @("fetch", "origin") $context.RepoRoot "fetch-origin" "Unable to fetch origin."
Invoke-WorkflowGit @("rev-parse", "--verify", "origin/dev") $context.RepoRoot "origin-dev" "Remote origin/dev is unavailable."

$ancestry = Get-WorkflowAncestryRelationship $context.RepoRoot "HEAD" "origin/dev" "ancestry-classification"
$closeoutDecision = Get-WorkflowCloseoutDecision $ancestry.Relationship
if ($closeoutDecision.StopForDivergence) {
    Stop-Workflow "ancestry-diverged" "Task branch and origin/dev have diverged; inspect both sides' intent and integrate only inside the task worktree before rerunning closeout." @{
        branch = $context.Branch
        taskCommit = $ancestry.TaskCommit
        originDevCommit = $ancestry.IntegrationCommit
        next = "Review the divergent commits, merge origin/dev in the task worktree if appropriate, resolve and validate there, commit the result, then rerun closeout."
    }
}

$gitlinkAssessment = Get-WorkflowCloseoutGitlinkState $context.RepoRoot "origin/dev" "HEAD" "gitlink-state"

if (-not $closeoutDecision.ShouldPush) {
    $validationEvidence = "not run: task tip is already contained by origin/dev"
    $pushState = "not needed: $($ancestry.Relationship)"
}
else {
    if ($gitlinkAssessment.ChangedFromBase) {
        Assert-WorkflowChangedGitlinkProofState ($PSBoundParameters.ContainsKey("SidecarProofState")) $SidecarProofState $gitlinkAssessment.HeadGitlink | Out-Null
    }

    if ($SkipValidation) {
        if ([string]::IsNullOrWhiteSpace($PriorValidationEvidence)) {
            Stop-Workflow "validation-evidence" "-SkipValidation requires -PriorValidationEvidence so the merge output carries durable validation context."
        }
        $validationEvidence = $PriorValidationEvidence
        Write-WorkflowStep "Validation skipped with supplied prior evidence: $PriorValidationEvidence"
    }
    else {
        Write-WorkflowStep "Running merge-to-dev validation command."
        $validationEvidence = Invoke-ValidationCommand $ValidationCommand $ValidationArguments $context.RepoRoot
    }

}

if ($closeoutDecision.ShouldPush) {
    Assert-WorkflowRemotePushAuthority $context.RepoRoot $script:AgentWorkflowDefaultParentRemote "parent-push-authority" | Out-Null
}

Write-WorkflowStep "Ensuring every outgoing upstream/opencode gitlink is reachable from an approved task branch."
$gitlinkPublication = Ensure-WorkflowOutgoingSubmoduleGitlinksPublished $context.RepoRoot $ExpectedSubmoduleRemote $UpstreamBranch "origin/dev" "HEAD" "gitlink-publication"

if ($closeoutDecision.ShouldPush) {
    Assert-WorkflowRemotePushAuthority $context.RepoRoot $script:AgentWorkflowDefaultParentRemote "parent-push-authority-final" | Out-Null
    Write-WorkflowStep "Fast-forward pushing finalized task branch to origin/dev."
    Invoke-WorkflowGit @("-c", "push.followTags=false", "-c", "remote.origin.mirror=false", "push", "origin", "HEAD:refs/heads/dev") $context.RepoRoot "push-origin-dev" "Unable to fast-forward push the finalized task branch to origin/dev."
    Invoke-WorkflowGit @("fetch", "origin") $context.RepoRoot "fetch-after-push" "Unable to fetch origin after push."
    $pushState = "pushed task-ahead tip to origin/dev"
}

$remoteCommit = Invoke-WorkflowGit @("rev-parse", "--short=12", "origin/dev") $context.RepoRoot "remote-commit" "Unable to read origin/dev after push."

$rootSyncState = Sync-ProtectedRootAfterPush $ProtectedRoot $remoteCommit $ExpectedSubmoduleRemote
$cleanupResult = Remove-CompletedTaskWorktree $context.RepoRoot $context.Branch $ProtectedRoot $WorktreeParent $ProtectedRoot $ExpectedSubmoduleRemote
$cleanupState = $cleanupResult.Cleanup
$rootCleanupVerification = $cleanupResult.RootVerification
if (Test-WorkflowGitSuccess @("show-ref", "--verify", "--quiet", "refs/heads/$($context.Branch)") $ProtectedRoot) {
    if (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", $context.Branch, "origin/dev") $ProtectedRoot) {
        Invoke-WorkflowGit @("branch", "-d", $context.Branch) $ProtectedRoot "cleanup-branch-delete" "Unable to delete the local task branch after successful origin/dev update." | Out-Null
    }
    else {
        $cleanupState = "$cleanupState; local task branch retained because reachability could not be proven from protected root"
    }
}

Write-WorkflowSuccess "Task branch closeout against origin/dev finished and cleanup ran."
Write-WorkflowSummary @{
    originDevCommit = $remoteCommit
    taskBranch = $context.Branch
    taskWorktree = $context.RepoRoot
    rootSync = $rootSyncState
    rootCleanupVerification = $rootCleanupVerification
    cleanup = $cleanupState
    integration = $pushState
    validation = $validationEvidence
    upstreamPublication = $gitlinkPublication.State
    sidecarProofState = $(if ($gitlinkAssessment.ChangedFromBase) { $SidecarProofState } else { "NotApplicable; upstream/opencode gitlink unchanged" })
}
