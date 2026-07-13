[CmdletBinding()]
param(
    [string]$PriorValidationEvidence,

    [string]$TaskWorktree,

    [string]$ExpectedTaskCommit,

    [string]$ExpectedOriginDevCommit,

    [ValidateSet("NotApplicable", "Proven", "CapabilityGated", "Blocked")]
    [string]$SidecarProofState = "NotApplicable",

    [int]$CleanupRetryCount = 2,

    [int]$CleanupRetryDelaySeconds = 1,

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

$script:FastPathState = [ordered]@{
    pushAttempted = "no"
    pushSucceeded = "no"
    rootSyncAttempted = "no"
    cleanupAttempted = "no"
    taskBranch = "<unknown>"
    taskWorktree = "<unknown>"
    head = "<unknown>"
    originDev = "<unknown>"
}

function Stop-FastPath {
    param(
        [string]$Stage,
        [string]$Message,
        [hashtable]$Details = @{}
    )

    $merged = @{}
    foreach ($key in $script:FastPathState.Keys) {
        $merged[$key] = $script:FastPathState[$key]
    }
    foreach ($key in $Details.Keys) {
        $merged[$key] = $Details[$key]
    }

    Stop-Workflow $Stage $Message $merged
}

function Get-ShortWorkflowCommit {
    param(
        [string]$RepoRoot,
        [string]$Ref,
        [string]$Stage
    )

    return Invoke-WorkflowGit @("rev-parse", "--short=12", $Ref) $RepoRoot $Stage "Unable to read commit '$Ref'."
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

function Assert-FastPathGitlinkState {
    param(
        [string]$RepoRoot,
        [string]$ExpectedRemote,
        [string]$ProofState
    )

    if (-not (Test-GitlinkChangedFromOriginDev $RepoRoot)) {
        return "NotApplicable; upstream/opencode gitlink unchanged"
    }

    if ($ProofState -ne "Proven" -and $ProofState -ne "CapabilityGated") {
        Stop-FastPath "sidecar-proof" "Changed upstream/opencode gitlink requires explicit Proven or CapabilityGated sidecar posture for fast-path closeout." @{
            sidecarProofState = $ProofState
            resume = "Use scripts/agent-merge-to-dev.ps1 with the correct -SidecarProofState after recording proof, or rerun fastpath with -SidecarProofState Proven|CapabilityGated."
        }
    }

    Write-WorkflowStep "Changed upstream/opencode gitlink detected; verifying remote reachability."
    Invoke-WorkflowGit @("submodule", "update", "--init", "--", "upstream/opencode") $RepoRoot "submodule-init" "Unable to initialize upstream/opencode for gitlink reachability verification." | Out-Null
    $submoduleRoot = Get-WorkflowSubmodulePath $RepoRoot
    Assert-WorkflowSubmoduleRemote $submoduleRoot $ExpectedRemote | Out-Null
    $gitlink = Invoke-WorkflowGit @("rev-parse", "HEAD:upstream/opencode") $RepoRoot "gitlink" "Unable to read changed upstream/opencode gitlink."
    Invoke-WorkflowGit @("fetch", "origin") $submoduleRoot "submodule-fetch" "Unable to fetch upstream/opencode origin for gitlink reachability." | Out-Null
    $contains = Get-WorkflowOriginRefsContainingCommit $submoduleRoot $gitlink
    if ([string]::IsNullOrWhiteSpace($contains)) {
        Stop-FastPath "gitlink-reachability" "Changed upstream/opencode gitlink is not reachable from the configured submodule remote." @{
            parentGitlink = $gitlink
            remote = $ExpectedRemote
            resume = "Publish or fetchably expose the submodule commit, verify reachability, then rerun fastpath."
        }
    }

    return "$ProofState; upstream/opencode gitlink $gitlink reachable"
}

function Assert-CleanupCoordinator {
    param([string]$Root)

    if (-not (Test-Path -LiteralPath $Root -PathType Container)) {
        Stop-FastPath "cleanup-coordinator" "Protected root checkout is unavailable before push; refusing to update origin/dev because closeout cleanup would not have a safe coordinator." @{
            protectedRoot = $Root
            resume = "Restore or identify the protected root checkout, then rerun fastpath or the full merge script."
        }
    }

    $rootGit = Get-WorkflowRepoRoot $Root
    if (-not (Test-PathEqual $rootGit $Root)) {
        Stop-FastPath "cleanup-coordinator" "Protected root path is not its own Git top-level before push; refusing to update origin/dev." @{
            protectedRoot = $Root
            actualGitRoot = $rootGit
        }
    }
}

function Assert-ScriptIsNotInsideTaskWorktree {
    param(
        [string]$TaskRoot,
        [string]$RootScript
    )

    if ([string]::IsNullOrWhiteSpace($PSCommandPath)) {
        return
    }

    if (Test-PathUnder $PSCommandPath $TaskRoot) {
        Stop-FastPath "script-location" "Fast-path closeout must not execute the script copy inside the task worktree it will remove." @{
            scriptPath = $PSCommandPath
            resume = "Run from the protected root with & `"$RootScript`" -TaskWorktree `"$TaskRoot`" plus the same fastpath arguments so neither the executing script nor process current directory is inside the completed worktree."
        }
    }
}

function Sync-FastPathProtectedRoot {
    param(
        [string]$Root,
        [string]$RemoteCommit
    )

    $script:FastPathState.rootSyncAttempted = "yes"
    $rootBranch = Get-WorkflowBranch $Root
    $rootStatus = Get-WorkflowStatusShort $Root
    Invoke-WorkflowGit @("fetch", "origin") $Root "root-fetch" "Unable to fetch origin in protected root during post-push review." | Out-Null

    if ($rootBranch -ne "dev" -or -not [string]::IsNullOrWhiteSpace($rootStatus)) {
        return "skipped: branch=$rootBranch status=$rootStatus"
    }

    if (-not (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", "dev", "origin/dev") $Root)) {
        return "skipped: local dev not ancestor of origin/dev"
    }

    Invoke-WorkflowGit @("merge", "--ff-only", "origin/dev") $Root "root-ff" "Unable to fast-forward protected root local dev to origin/dev." | Out-Null
    $submoduleStatus = Invoke-WorkflowGit @("submodule", "status", "--", "upstream/opencode") $Root "root-submodule-status" "Unable to inspect protected root submodule status."
    if ($submoduleStatus.StartsWith("+") -or $submoduleStatus.StartsWith("-")) {
        Invoke-WorkflowGit @("submodule", "update", "--init", "--", "upstream/opencode") $Root "root-submodule-update" "Unable to align protected root upstream/opencode to the recorded gitlink." | Out-Null
    }

    return "fast-forwarded to $RemoteCommit"
}

function Remove-FastPathWorktree {
    param(
        [string]$TaskRoot,
        [string]$TaskBranch,
        [string]$CoordinatorRoot,
        [int]$RetryCount,
        [int]$RetryDelaySeconds,
        [string]$ExpectedOriginDev,
        [string]$WorktreeParent,
        [string]$ProtectedRoot
    )

    $script:FastPathState.cleanupAttempted = "yes"
    $status = Get-WorkflowStatusShort $TaskRoot
    if (-not [string]::IsNullOrWhiteSpace($status)) {
        Stop-FastPath "cleanup-status" "Task worktree is not clean after push; leaving it in place." @{
            status = $status
            resume = "Inspect and resolve the task worktree status, then run scripts/agent-recover-merge-closeout.ps1 -TaskWorktree `"$TaskRoot`" -TaskBranch $TaskBranch -ExpectedOriginDevCommit $ExpectedOriginDev"
        }
    }

    if (-not (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", "HEAD", "origin/dev") $TaskRoot)) {
        Stop-FastPath "cleanup-reachability" "Task branch tip is not reachable from origin/dev; leaving worktree in place." @{
            resume = "Fetch origin and verify the push result before cleanup; if origin/dev is correct, run scripts/agent-recover-merge-closeout.ps1 -TaskWorktree `"$TaskRoot`" -TaskBranch $TaskBranch -ExpectedOriginDevCommit $ExpectedOriginDev"
        }
    }

    $artifactSummary = Assert-WorkflowCleanupArtifactsSafe $TaskRoot "cleanup-artifacts"
    Write-WorkflowStep "Cleanup artifact classification: $artifactSummary"

    $submoduleRoot = Get-WorkflowSubmodulePath $TaskRoot
    $hadInitializedSubmodule = Test-Path -LiteralPath (Join-Path $submoduleRoot ".git")
    if ($hadInitializedSubmodule) {
        $submoduleTracked = Invoke-WorkflowGit @("status", "--short", "--untracked-files=no") $submoduleRoot "cleanup-submodule-status" "Unable to inspect upstream/opencode tracked source status before cleanup."
        if (-not [string]::IsNullOrWhiteSpace($submoduleTracked)) {
            Stop-FastPath "cleanup-submodule-status" "upstream/opencode has tracked source changes; refusing task-worktree cleanup." @{
                submoduleRoot = $submoduleRoot
                status = $submoduleTracked
                resume = "Resolve or commit the submodule source state, then rerun closeout recovery."
            }
        }

        Invoke-WorkflowGit @("-C", $TaskRoot, "submodule", "deinit", "-f", "--", "upstream/opencode") $CoordinatorRoot "cleanup-submodule-deinit" "Unable to deinitialize upstream/opencode in the completed task worktree." | Out-Null
    }

    $removal = Remove-WorkflowTaskWorktree $TaskRoot $CoordinatorRoot $hadInitializedSubmodule $RetryCount $RetryDelaySeconds
    $rootCleanupVerification = Confirm-WorkflowProtectedRootAfterRemovalAttempt $ProtectedRoot $removal

    if (-not $removal.Removed -and [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) {
        $resolvedCleanupTarget = Resolve-WorkflowWindowsCleanupTargetIdentity $TaskRoot $WorktreeParent $ProtectedRoot "cleanup-path-identity"
        if ($null -eq $resolvedCleanupTarget) {
            Write-WorkflowStep "Task worktree path disappeared after normal removal failed; continuing with metadata pruning."
        }
        else {
            Stop-FastPath "cleanup-raw-delete-disabled" "Normal worktree removal failed and agent-run raw recursive deletion is disabled because path validation cannot bind a later path-based deletion to the same filesystem object." @{
                resolvedTarget = $resolvedCleanupTarget
                resume = "Close processes holding files under $TaskRoot, then run scripts/agent-recover-merge-closeout.ps1 -TaskWorktree `"$TaskRoot`" -TaskBranch $TaskBranch -ExpectedOriginDevCommit $ExpectedOriginDev"
            }
        }
    }
    elseif (-not $removal.Removed) {
        Stop-FastPath "cleanup-worktree-remove" "Git could not remove the completed task worktree through the normal or eligible guarded-force route." @{
            command = $removal.Result.Command
            output = $removal.Result.Output
            resume = "Remove the blocker, then run scripts/agent-recover-merge-closeout.ps1 -TaskWorktree `"$TaskRoot`" -TaskBranch $TaskBranch -ExpectedOriginDevCommit $ExpectedOriginDev"
        }
    }

    Invoke-WorkflowGit @("worktree", "prune") $CoordinatorRoot "cleanup-prune" "Unable to prune stale worktree metadata." | Out-Null
    return [pscustomobject]@{
        Cleanup = $(if ($removal.UsedForce) { "task worktree removed with guarded Git force; metadata pruned" } else { "task worktree removed normally; metadata pruned" })
        RootVerification = $rootCleanupVerification
    }
}

$taskWorktreeLocation = $TaskWorktree
if ([string]::IsNullOrWhiteSpace($taskWorktreeLocation)) {
    Stop-FastPath "argument-validation" "Fast-path closeout requires -TaskWorktree; it must not infer the task worktree from the current directory." @{
        resume = "Run from the protected root script copy and pass -TaskWorktree with the completed task worktree path."
    }
}
$context = Assert-WorkflowTaskWorktree $taskWorktreeLocation $WorktreeParent $ProtectedRoot
$script:FastPathState.taskBranch = $context.Branch
$script:FastPathState.taskWorktree = $context.RepoRoot
$protectedRootScript = Join-Path $ProtectedRoot "scripts\agent-merge-to-dev-fastpath.ps1"
Assert-ScriptIsNotInsideTaskWorktree $context.RepoRoot $protectedRootScript
if (-not [string]::IsNullOrWhiteSpace($context.Status)) {
    Stop-FastPath "preflight-status" "Task worktree must be clean before fast-path closeout." @{
        status = $context.Status
        resume = "Commit or remove changes in the task worktree, then rerun fastpath."
    }
}
if ([string]::IsNullOrWhiteSpace($PriorValidationEvidence)) {
    Stop-FastPath "validation-evidence" "Fast-path closeout requires explicit prior validation evidence and never runs default validation." @{
        resume = "Pass -PriorValidationEvidence with exact prior validation, or use scripts/agent-merge-to-dev.ps1 for default build/fast validation."
    }
}
Assert-WorkflowNoUnmergedPaths $context.RepoRoot
Assert-CleanupCoordinator $ProtectedRoot

Write-WorkflowStep "Fast-path closeout preflight: fetch origin and verify prepared branch."
Invoke-WorkflowGit @("fetch", "origin") $context.RepoRoot "fetch-origin" "Unable to fetch origin." | Out-Null
Invoke-WorkflowGit @("rev-parse", "--verify", "origin/dev") $context.RepoRoot "origin-dev" "Remote origin/dev is unavailable." | Out-Null
$head = Invoke-WorkflowGit @("rev-parse", "HEAD") $context.RepoRoot "head" "Unable to read task branch HEAD."
$originDev = Invoke-WorkflowGit @("rev-parse", "origin/dev") $context.RepoRoot "origin-dev" "Unable to read origin/dev."
$script:FastPathState.head = $head.Substring(0, 12)
$script:FastPathState.originDev = $originDev.Substring(0, 12)

if (-not [string]::IsNullOrWhiteSpace($ExpectedTaskCommit) -and -not $head.StartsWith($ExpectedTaskCommit, [System.StringComparison]::OrdinalIgnoreCase)) {
    Stop-FastPath "expected-task-commit" "Task branch HEAD does not match the expected task commit." @{
        expected = $ExpectedTaskCommit
        actual = $head
        resume = "Inspect the branch tip, then rerun with the correct -ExpectedTaskCommit or use the full merge script."
    }
}

if (-not [string]::IsNullOrWhiteSpace($ExpectedOriginDevCommit) -and -not $originDev.StartsWith($ExpectedOriginDevCommit, [System.StringComparison]::OrdinalIgnoreCase)) {
    Stop-FastPath "expected-origin-dev" "origin/dev moved since the validation evidence was recorded." @{
        expected = $ExpectedOriginDevCommit
        actual = $originDev
        resume = "Integrate the new origin/dev in the task worktree, rerun validation, commit if needed, then rerun fastpath."
    }
}

$ancestry = Get-WorkflowAncestryRelationship $context.RepoRoot "HEAD" "origin/dev" "ancestry-classification"
$closeoutDecision = Get-WorkflowCloseoutDecision $ancestry.Relationship
if ($closeoutDecision.StopForDivergence) {
    Stop-FastPath "ancestry-diverged" "Task branch and origin/dev have diverged; fastpath will not integrate or push." @{
        taskCommit = $ancestry.TaskCommit
        originDevCommit = $ancestry.IntegrationCommit
        resume = "Review both sides' intent, integrate origin/dev inside the task worktree if appropriate, validate, commit, then rerun closeout."
    }
}

if ($closeoutDecision.ShouldPush) {
    $sidecarProofSummary = Assert-FastPathGitlinkState $context.RepoRoot $ExpectedSubmoduleRemote $SidecarProofState
    Write-WorkflowStep "Fast-forward pushing prepared task branch to origin/dev."
    $script:FastPathState.pushAttempted = "yes"
    Invoke-WorkflowGit @("push", "origin", "HEAD:dev") $context.RepoRoot "push-origin-dev" "Unable to fast-forward push the finalized task branch to origin/dev."
    $script:FastPathState.pushSucceeded = "yes"
    Invoke-WorkflowGit @("fetch", "origin") $context.RepoRoot "fetch-after-push" "Unable to fetch origin after push." | Out-Null
    $integrationState = "pushed task-ahead tip to origin/dev"
}
else {
    $sidecarProofSummary = "NotApplicable; task tip already contained by origin/dev"
    $integrationState = "no push needed: $($ancestry.Relationship)"
}
$remoteCommit = Get-ShortWorkflowCommit $context.RepoRoot "origin/dev" "remote-commit"
$script:FastPathState.originDev = $remoteCommit

$rootSyncState = Sync-FastPathProtectedRoot $ProtectedRoot $remoteCommit
$cleanupResult = Remove-FastPathWorktree $context.RepoRoot $context.Branch $ProtectedRoot $CleanupRetryCount $CleanupRetryDelaySeconds $remoteCommit $WorktreeParent $ProtectedRoot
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

Write-WorkflowSuccess "Fast-path task branch closeout finished."
Write-WorkflowSummary @{
    originDevCommit = $remoteCommit
    taskBranch = $context.Branch
    taskWorktree = $context.RepoRoot
    validation = "caller-supplied: $PriorValidationEvidence"
    sidecarProofState = $sidecarProofSummary
    rootSync = $rootSyncState
    rootCleanupVerification = $rootCleanupVerification
    cleanup = $cleanupState
    integration = $integrationState
}
