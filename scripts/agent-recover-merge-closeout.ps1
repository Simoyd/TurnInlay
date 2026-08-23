# OPERATOR-OWNED REMOTE RECOVERY ROUTE. This script is never implicit ordinary-agent authority.
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$TaskWorktree,

    [Parameter(Mandatory = $true)]
    [string]$TaskBranch,

    [string]$ExpectedOriginDevCommit,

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

function Assert-RecoveryCoordinator {
    param([string]$Root)

    if (-not (Test-Path -LiteralPath $Root -PathType Container)) {
        Stop-Workflow "recovery-coordinator" "Protected root checkout is unavailable; cannot coordinate idempotent closeout recovery." @{
            protectedRoot = $Root
        }
    }

    $rootGit = Get-WorkflowRepoRoot $Root
    if (-not (Test-PathEqual $rootGit $Root)) {
        Stop-Workflow "recovery-coordinator" "Protected root path is not its own Git top-level." @{
            protectedRoot = $Root
            actualGitRoot = $rootGit
        }
    }
}

function Sync-RecoveryRoot {
    param([string]$Root)

    $remoteCommit = Invoke-WorkflowGit @("rev-parse", "--short=12", "origin/dev") $Root "recovery-root-commit" "Unable to read origin/dev before protected-root recovery sync."
    return Sync-WorkflowProtectedRootToOriginDev $Root $remoteCommit $ExpectedSubmoduleRemote "recovery-root-sync"
}

function Assert-RecoveryTaskPathShape {
    param(
        [string]$Root,
        [string]$Branch,
        [string]$Parent,
        [string]$ProtectedRoot
    )

    if (Test-PathEqual $Root $ProtectedRoot) {
        Stop-Workflow "recovery-path" "Task worktree path resolves to the protected root checkout; refusing cleanup." @{
            taskWorktree = $Root
            protectedRoot = $ProtectedRoot
        }
    }

    if (-not (Test-PathUnder $Root $Parent)) {
        Stop-Workflow "recovery-path" "Task worktree path is not under the configured worktree parent." @{
            taskWorktree = $Root
            worktreeParent = $Parent
        }
    }

    $normalizedRoot = (ConvertTo-FullPath $Root).TrimEnd('\')
    $normalizedParent = (ConvertTo-FullPath $Parent).TrimEnd('\')
    $actualParent = [System.IO.Path]::GetDirectoryName($normalizedRoot)
    if (-not [string]::Equals($actualParent, $normalizedParent, [System.StringComparison]::OrdinalIgnoreCase)) {
        Stop-Workflow "recovery-path" "Task worktree path must be a direct child of the configured worktree parent for residual cleanup." @{
            taskWorktree = $Root
            worktreeParent = $Parent
        }
    }

    $slug = $Branch.Substring("ai/".Length)
    if ($slug -notmatch '^[A-Za-z0-9][A-Za-z0-9._-]*$') {
        Stop-Workflow "recovery-path" "Residual cleanup supports only simple ai/<slug> task branches." @{
            branch = $Branch
        }
    }

    $expectedLeaf = "OpenCodeAvalonia-$slug"
    $actualLeaf = [System.IO.Path]::GetFileName($normalizedRoot)
    if (-not [string]::Equals($actualLeaf, $expectedLeaf, [System.StringComparison]::OrdinalIgnoreCase)) {
        Stop-Workflow "recovery-path" "Residual cleanup path does not match the task branch slug." @{
            expectedLeaf = $expectedLeaf
            actualLeaf = $actualLeaf
            branch = $Branch
        }
    }
}

function Remove-RecoveryResidualDirectory {
    param(
        [string]$Root,
        [string]$Branch,
        [string]$CoordinatorRoot,
        [string]$WorktreeParent,
        [string]$ProtectedRoot
    )

    if (-not (Test-WorkflowGitSuccess @("show-ref", "--verify", "--quiet", "refs/heads/$Branch") $CoordinatorRoot)) {
        Stop-Workflow "recovery-residual-branch" "Residual task directory is not a Git repo, and the local task branch is unavailable for reachability proof." @{
            taskWorktree = $Root
            branch = $Branch
        }
    }

    if (-not (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", $Branch, "origin/dev") $CoordinatorRoot)) {
        Stop-Workflow "recovery-residual-reachability" "Residual task directory is not a Git repo, and the task branch is not reachable from origin/dev." @{
            taskWorktree = $Root
            branch = $Branch
        }
    }

    if (-not [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) {
        Stop-Workflow "recovery-residual-remove" "Residual non-Git task directory cleanup is currently implemented only for Windows long-path-safe removal." @{
            taskWorktree = $Root
            branch = $Branch
        }
    }

    $artifactSummary = Assert-WorkflowResidualDirectoryArtifactsSafe $Root "recovery-residual-artifacts"
    Write-WorkflowStep "Residual cleanup artifact classification: $artifactSummary"

    $resolvedCleanupTarget = Resolve-WorkflowWindowsCleanupTargetIdentity $Root $WorktreeParent $ProtectedRoot "recovery-residual-path-identity"
    if ($null -ne $resolvedCleanupTarget) {
        Stop-Workflow "recovery-raw-delete-disabled" "Residual task directory passed path checks, but agent-run raw recursive deletion is disabled because the later path-based operation cannot be bound to the same validated filesystem object." @{
            taskWorktree = $Root
            resolvedTarget = $resolvedCleanupTarget
            next = "Use an explicitly reviewed operator-owned cleanup route, then rerun recovery to prune metadata and delete the contained branch."
        }
    }
    $absentResult = [pscustomobject]@{
        ExitCode = 0
        Output = "residual task directory already absent"
        Command = "inspect prior Git-managed removal postconditions"
        WorkingDirectory = $CoordinatorRoot
    }
    $absence = Get-WorkflowWorktreeRemovalOutcome $absentResult $Root $CoordinatorRoot $false
    $rootVerification = Complete-WorkflowTaskWorktreeRemovalAttempt $absence $Root $ProtectedRoot $WorktreeParent "recovery-residual-postcondition"
    return [pscustomobject]@{
        Cleanup = "residual task directory already absent after prior guarded removal"
        RootVerification = $rootVerification
    }
}

function Remove-RecoveryWorktree {
    param(
        [string]$Root,
        [string]$Branch,
        [string]$CoordinatorRoot,
        [string]$WorktreeParent,
        [string]$ProtectedRoot,
        [string]$ExpectedSubmoduleRemote
    )

    if (-not (Test-Path -LiteralPath $Root -PathType Container)) {
        Write-WorkflowStep "Task worktree path is already absent; verifying prior Git-managed removal postconditions without pruning."
        $absentResult = [pscustomobject]@{
            ExitCode = 0
            Output = "task worktree path already absent"
            Command = "inspect prior Git-managed removal postconditions"
            WorkingDirectory = $CoordinatorRoot
        }
        $absence = Get-WorkflowWorktreeRemovalOutcome $absentResult $Root $CoordinatorRoot $false
        $rootVerification = Complete-WorkflowTaskWorktreeRemovalAttempt $absence $Root $ProtectedRoot $WorktreeParent "recovery-absent-postcondition"
        return [pscustomobject]@{
            Cleanup = "already absent after prior guarded removal"
            RootVerification = $rootVerification
        }
    }

    Assert-RecoveryTaskPathShape $Root $Branch $WorktreeParent $ProtectedRoot
    if (-not (Test-WorkflowGitSuccess @("rev-parse", "--show-toplevel") $Root)) {
        Write-WorkflowStep "Task worktree path exists but is no longer a Git repo; treating it as residual completed-task cleanup."
        return Remove-RecoveryResidualDirectory $Root $Branch $CoordinatorRoot $WorktreeParent $ProtectedRoot
    }

    $taskGitRoot = Get-WorkflowRepoRoot $Root
    if (-not (Test-PathEqual $taskGitRoot $Root)) {
        Stop-Workflow "recovery-task-root" "Task worktree path is not its own Git top-level; refusing cleanup." @{
            taskWorktree = $Root
            actualGitRoot = $taskGitRoot
        }
    }

    $taskBranch = Get-WorkflowBranch $Root
    if ($taskBranch -ne $Branch) {
        Stop-Workflow "recovery-task-branch" "Task worktree branch does not match the branch requested for recovery." @{
            expectedBranch = $Branch
            actualBranch = $taskBranch
            taskWorktree = $Root
        }
    }

    $status = Get-WorkflowTrackedStatusShort $Root
    if (-not [string]::IsNullOrWhiteSpace($status)) {
        Stop-Workflow "recovery-task-status" "Task worktree is not clean; refusing closeout recovery cleanup." @{
            taskWorktree = $Root
            status = $status
        }
    }

    if (-not (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", "HEAD", "origin/dev") $Root)) {
        Stop-Workflow "recovery-reachability" "Task worktree HEAD is not reachable from origin/dev; refusing cleanup." @{
            taskWorktree = $Root
            branch = $Branch
        }
    }

    Assert-WorkflowCleanupOperationState $Root "recovery-operation-state"

    $rootCleanupReadiness = Assert-WorkflowProtectedRootReadyForCleanup $ProtectedRoot "recovery-protected-root"
    Write-WorkflowStep "Recovery protected-root cleanup readiness: $rootCleanupReadiness"

    $liveSmokeCleanup = Remove-WorkflowLiveSmokeEvidence $Root "recovery-live-smoke"
    Write-WorkflowStep "Recovery Live Smoke evidence cleanup: $liveSmokeCleanup"

    $artifactSummary = Assert-WorkflowCleanupArtifactsSafe $Root "recovery-artifacts"
    Write-WorkflowStep "Recovery cleanup artifact classification: $artifactSummary"

    $submoduleRoot = Get-WorkflowSubmodulePath $Root
    $hadInitializedSubmodule = Test-Path -LiteralPath (Join-Path $submoduleRoot ".git")
    if ($hadInitializedSubmodule) {
        $submoduleTracked = Invoke-WorkflowGit @("status", "--short", "--untracked-files=no") $submoduleRoot "recovery-submodule-status" "Unable to inspect upstream/opencode tracked status before cleanup."
        if (-not [string]::IsNullOrWhiteSpace($submoduleTracked)) {
            Stop-Workflow "recovery-submodule-status" "upstream/opencode has tracked source changes; refusing cleanup." @{
                submoduleRoot = $submoduleRoot
                status = $submoduleTracked
            }
        }


        $branchRecovery = Assert-WorkflowSubmoduleBranchesRecoverable $submoduleRoot $ExpectedSubmoduleRemote "recovery-submodule-branches"
        Write-WorkflowStep "Recovery submodule branch recoverability: $branchRecovery"

        Invoke-WorkflowGit @("-C", $Root, "submodule", "deinit", "-f", "--", "upstream/opencode") $CoordinatorRoot "recovery-submodule-deinit" "Unable to deinitialize upstream/opencode in the task worktree." | Out-Null
    }

    $removal = Remove-WorkflowTaskWorktree $Root $CoordinatorRoot $hadInitializedSubmodule
    $rootCleanupVerification = Complete-WorkflowTaskWorktreeRemovalAttempt $removal $Root $ProtectedRoot $WorktreeParent "recovery-worktree-remove" $ExpectedSubmoduleRemote

    Invoke-WorkflowGit @("worktree", "prune") $CoordinatorRoot "recovery-prune" "Unable to prune worktree metadata." | Out-Null
    return [pscustomobject]@{
        Cleanup = $(if ($removal.UsedForce) { "removed with guarded Git force; pruned metadata" } else { "removed normally; pruned metadata" })
        RootVerification = $rootCleanupVerification
    }
}

Assert-WorkflowBranchName $TaskBranch "ai/"
Assert-WorkflowExpectedSubmoduleRemote $ExpectedSubmoduleRemote | Out-Null
$taskRoot = ConvertTo-FullPath $TaskWorktree
Assert-RecoveryTaskPathShape $taskRoot $TaskBranch $WorktreeParent $ProtectedRoot

Assert-RecoveryCoordinator $ProtectedRoot
Assert-WorkflowRemoteFetchAuthority $ProtectedRoot $script:AgentWorkflowDefaultParentRemote "recovery-parent-remote-authority" | Out-Null
Invoke-WorkflowGit @("fetch", "origin") $ProtectedRoot "recovery-fetch" "Unable to fetch origin before closeout recovery." | Out-Null
$originDev = Invoke-WorkflowGit @("rev-parse", "origin/dev") $ProtectedRoot "recovery-origin-dev" "Unable to read origin/dev."
if (-not [string]::IsNullOrWhiteSpace($ExpectedOriginDevCommit) -and -not $originDev.StartsWith($ExpectedOriginDevCommit, [System.StringComparison]::OrdinalIgnoreCase)) {
    Stop-Workflow "recovery-origin-dev" "origin/dev does not match the expected commit for this recovery." @{
        expected = $ExpectedOriginDevCommit
        actual = $originDev
    }
}

$upstreamPublication = "not available; task worktree is absent or no longer a Git repository"
if ((Test-Path -LiteralPath $taskRoot -PathType Container) -and (Test-WorkflowGitSuccess @("rev-parse", "--show-toplevel") $taskRoot)) {
    Assert-WorkflowRecoveryPublicationReady $taskRoot $TaskBranch $ProtectedRoot $originDev "recovery-publication-preflight" | Out-Null
    $publication = Ensure-WorkflowOutgoingSubmoduleGitlinksPublished $taskRoot $ExpectedSubmoduleRemote $UpstreamBranch "origin/dev" "HEAD" "recovery-gitlink-publication"
    $upstreamPublication = $publication.State
}

$rootSync = Sync-RecoveryRoot $ProtectedRoot
$cleanupResult = Remove-RecoveryWorktree $taskRoot $TaskBranch $ProtectedRoot $WorktreeParent $ProtectedRoot $ExpectedSubmoduleRemote
$cleanup = $cleanupResult.Cleanup
$rootCleanupVerification = $cleanupResult.RootVerification
if (Test-WorkflowGitSuccess @("show-ref", "--verify", "--quiet", "refs/heads/$TaskBranch") $ProtectedRoot) {
    if (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", $TaskBranch, "origin/dev") $ProtectedRoot) {
        Invoke-WorkflowGit @("branch", "-d", $TaskBranch) $ProtectedRoot "recovery-branch-delete" "Unable to delete local task branch after recovery cleanup." | Out-Null
    }
}

Write-WorkflowSuccess "Merge closeout recovery finished."
Write-WorkflowSummary @{
    originDevCommit = $originDev.Substring(0, 12)
    taskBranch = $TaskBranch
    taskWorktree = $taskRoot
    rootSync = $rootSync
    rootCleanupVerification = $rootCleanupVerification
    upstreamPublication = $upstreamPublication
    cleanup = $cleanup
}
