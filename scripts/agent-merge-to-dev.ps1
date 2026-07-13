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

    [string]$ExpectedSubmoduleRemote = "https://github.com/Simoyd/opencode.git"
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
        Write-WorkflowStep "Running default merge validation: dotnet test OpenCodeAvalonia.sln --filter Speed!=Slow -m:1"
        Invoke-WorkflowNative "dotnet" @("test", "OpenCodeAvalonia.sln", "--filter", "Speed!=Slow", "-m:1") $WorkingDirectory "validation" "Fast dotnet test suite failed. Remote origin/dev was not updated." | Out-Null
        return "dotnet build OpenCodeAvalonia.sln; dotnet test OpenCodeAvalonia.sln --filter Speed!=Slow -m:1"
    }

    Write-WorkflowStep "Running custom merge validation: $Command $($Arguments -join ' ')"
    Invoke-WorkflowNative $Command $Arguments $WorkingDirectory "validation" "Validation command failed. Remote origin/dev was not updated." | Out-Null
    return "$Command $($Arguments -join ' ')".Trim()
}

function Test-GitlinkChangedFromOriginDev {
    param([string]$RepoRoot)

    if (-not (Test-WorkflowGitSuccess @("cat-file", "-e", "HEAD:upstream/opencode") $RepoRoot)) {
        return $false
    }
    if (-not (Test-WorkflowGitSuccess @("cat-file", "-e", "origin/dev:upstream/opencode") $RepoRoot)) {
        return $true
    }

    $headGitlink = Invoke-WorkflowGit @("rev-parse", "HEAD:upstream/opencode") $RepoRoot "gitlink" "Unable to read HEAD upstream/opencode gitlink."
    $originGitlink = Invoke-WorkflowGit @("rev-parse", "origin/dev:upstream/opencode") $RepoRoot "origin-gitlink" "Unable to read origin/dev upstream/opencode gitlink."
    return ($headGitlink -ne $originGitlink)
}

function Assert-GitlinkReachable {
    param(
        [string]$RepoRoot,
        [string]$ExpectedRemote
    )

    if (-not (Test-GitlinkChangedFromOriginDev $RepoRoot)) {
        return "unchanged"
    }

    Write-WorkflowStep "Changed upstream/opencode gitlink detected; verifying remote reachability before origin/dev update."
    Invoke-WorkflowGit @("submodule", "update", "--init", "--", "upstream/opencode") $RepoRoot "submodule-init" "Unable to initialize upstream/opencode for gitlink reachability verification." | Out-Null
    $submoduleRoot = Get-WorkflowSubmodulePath $RepoRoot
    Assert-WorkflowSubmoduleRemote $submoduleRoot $ExpectedRemote | Out-Null
    $gitlink = Invoke-WorkflowGit @("rev-parse", "HEAD:upstream/opencode") $RepoRoot "gitlink" "Unable to read changed upstream/opencode gitlink."
    Invoke-WorkflowGit @("fetch", "origin") $submoduleRoot "submodule-fetch" "Unable to fetch upstream/opencode origin for gitlink reachability." | Out-Null
    $contains = Get-WorkflowOriginRefsContainingCommit $submoduleRoot $gitlink
    if ([string]::IsNullOrWhiteSpace($contains)) {
        Stop-Workflow "gitlink-reachability" "Changed upstream/opencode gitlink is not reachable from the configured submodule remote; refusing to publish an unfetchable parent commit to origin/dev." @{
            parentGitlink = $gitlink
            remote = $ExpectedRemote
            next = "Run scripts/agent-opencode-submodule.ps1 -Action PublishCurrent from the task worktree, or report the publication blocker."
        }
    }

    return $gitlink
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
        [string]$RemoteCommit
    )

    if (-not (Test-Path -LiteralPath $Root -PathType Container)) {
        Write-WorkflowStep "Protected root checkout path does not exist; skipping root sync review: $Root"
        return "skipped: protected root path missing"
    }

    $rootGit = Assert-CleanupCoordinator $Root

    $rootBranch = Get-WorkflowBranch $Root
    $rootStatus = Get-WorkflowStatusShort $Root
    Invoke-WorkflowGit @("fetch", "origin") $Root "root-fetch" "Unable to fetch origin in protected root during post-push review." | Out-Null

    if ($rootBranch -ne "dev" -or -not [string]::IsNullOrWhiteSpace($rootStatus)) {
        Write-WorkflowStep "Protected root was not fast-forwarded because it is not clean on local dev."
        return "skipped: branch=$rootBranch status=$rootStatus"
    }

    if (-not (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", "dev", "origin/dev") $Root)) {
        Write-WorkflowStep "Protected root local dev is not an ancestor of origin/dev; skipping fast-forward."
        return "skipped: local dev not ancestor of origin/dev"
    }

    Invoke-WorkflowGit @("merge", "--ff-only", "origin/dev") $Root "root-ff" "Unable to fast-forward protected root local dev to origin/dev." | Out-Null
    $submoduleStatus = Invoke-WorkflowGit @("submodule", "status", "--", "upstream/opencode") $Root "root-submodule-status" "Unable to inspect protected root submodule status."
    if ($submoduleStatus.StartsWith("+") -or $submoduleStatus.StartsWith("-")) {
        Invoke-WorkflowGit @("submodule", "update", "--init", "--", "upstream/opencode") $Root "root-submodule-update" "Unable to align protected root upstream/opencode to the recorded gitlink." | Out-Null
    }

    return "fast-forwarded to $RemoteCommit"
}

function Remove-CompletedTaskWorktree {
    param(
        [string]$TaskRoot,
        [string]$CoordinatorRoot,
        [string]$WorktreeParent,
        [string]$ProtectedRoot
    )

    $status = Get-WorkflowStatusShort $TaskRoot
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

        Invoke-WorkflowGit @("-C", $TaskRoot, "submodule", "deinit", "-f", "--", "upstream/opencode") $CoordinatorRoot "cleanup-submodule-deinit" "Unable to deinitialize upstream/opencode in the completed task worktree."
    }

    $removal = Remove-WorkflowTaskWorktree $TaskRoot $CoordinatorRoot $hadInitializedSubmodule
    $rootCleanupVerification = Confirm-WorkflowProtectedRootAfterRemovalAttempt $ProtectedRoot $removal

    if (-not $removal.Removed -and [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) {
        Write-WorkflowStep "Normal worktree removal failed; validating the Windows cleanup target before failing closed."
        $resolvedCleanupTarget = Resolve-WorkflowWindowsCleanupTargetIdentity $TaskRoot $WorktreeParent $ProtectedRoot "cleanup-path-identity"
        if ($null -eq $resolvedCleanupTarget) {
            Write-WorkflowStep "Task worktree path disappeared after normal removal failed; continuing with metadata pruning."
        }
        else {
            Stop-Workflow "cleanup-raw-delete-disabled" "Normal worktree removal failed and agent-run raw recursive deletion is disabled because path validation cannot bind a later path-based deletion to the same filesystem object." @{
                taskRoot = $TaskRoot
                resolvedTarget = $resolvedCleanupTarget
                next = "Remove the file/process blocker and rerun normal cleanup, or use an explicitly reviewed operator-owned cleanup route."
            }
        }
    }
    elseif (-not $removal.Removed) {
        Stop-Workflow "cleanup-worktree-remove" "Git could not remove the completed task worktree through the normal or eligible guarded-force route." @{
            command = $removal.Result.Command
            output = $removal.Result.Output
            taskRoot = $TaskRoot
        }
    }

    Invoke-WorkflowGit @("worktree", "prune") $CoordinatorRoot "cleanup-prune" "Unable to prune stale worktree metadata."
    return [pscustomobject]@{
        Cleanup = $(if ($removal.UsedForce) { "task worktree removed with guarded Git force; metadata pruned" } else { "task worktree removed normally; metadata pruned" })
        RootVerification = $rootCleanupVerification
    }
}

$context = Assert-WorkflowTaskWorktree (Get-Location).Path $WorktreeParent $ProtectedRoot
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

if (-not $closeoutDecision.ShouldPush) {
    $gitlinkState = "unchanged or already published; publication gate not applicable"
    $validationEvidence = "not run: task tip is already contained by origin/dev"
    $pushState = "not needed: $($ancestry.Relationship)"
}
else {
    $gitlinkState = Assert-GitlinkReachable $context.RepoRoot $ExpectedSubmoduleRemote
    if ($gitlinkState -ne "unchanged") {
        Assert-WorkflowChangedGitlinkProofState ($PSBoundParameters.ContainsKey("SidecarProofState")) $SidecarProofState $gitlinkState | Out-Null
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

    Write-WorkflowStep "Fast-forward pushing finalized task branch to origin/dev."
    Invoke-WorkflowGit @("push", "origin", "HEAD:dev") $context.RepoRoot "push-origin-dev" "Unable to fast-forward push the finalized task branch to origin/dev."
    Invoke-WorkflowGit @("fetch", "origin") $context.RepoRoot "fetch-after-push" "Unable to fetch origin after push."
    $pushState = "pushed task-ahead tip to origin/dev"
}

$remoteCommit = Invoke-WorkflowGit @("rev-parse", "--short=12", "origin/dev") $context.RepoRoot "remote-commit" "Unable to read origin/dev after push."

$rootSyncState = Sync-ProtectedRootAfterPush $ProtectedRoot $remoteCommit
$cleanupResult = Remove-CompletedTaskWorktree $context.RepoRoot $ProtectedRoot $WorktreeParent $ProtectedRoot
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
    sidecarProofState = $(if ($gitlinkState -eq "unchanged") { "NotApplicable; upstream/opencode gitlink unchanged" } else { $SidecarProofState })
}
