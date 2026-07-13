[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$TaskWorktree,

    [Parameter(Mandatory = $true)]
    [string]$TaskBranch,

    [string]$ExpectedOriginDevCommit,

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

    $rootBranch = Get-WorkflowBranch $Root
    $rootStatus = Get-WorkflowStatusShort $Root
    Invoke-WorkflowGit @("fetch", "origin") $Root "recovery-root-fetch" "Unable to fetch origin in protected root." | Out-Null
    if ($rootBranch -ne "dev" -or -not [string]::IsNullOrWhiteSpace($rootStatus)) {
        return "skipped: branch=$rootBranch status=$rootStatus"
    }

    if (-not (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", "dev", "origin/dev") $Root)) {
        return "skipped: local dev not ancestor of origin/dev"
    }

    Invoke-WorkflowGit @("merge", "--ff-only", "origin/dev") $Root "recovery-root-ff" "Unable to fast-forward protected root local dev." | Out-Null
    $submoduleStatus = Invoke-WorkflowGit @("submodule", "status", "--", "upstream/opencode") $Root "recovery-root-submodule-status" "Unable to inspect protected root submodule status."
    if ($submoduleStatus.StartsWith("+") -or $submoduleStatus.StartsWith("-")) {
        Invoke-WorkflowGit @("submodule", "update", "--init", "--", "upstream/opencode") $Root "recovery-root-submodule-update" "Unable to align protected root upstream/opencode." | Out-Null
    }

    return "fast-forwarded"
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
    Invoke-WorkflowGit @("worktree", "prune") $CoordinatorRoot "recovery-prune" "Unable to prune worktree metadata." | Out-Null
    return [pscustomobject]@{
        Cleanup = "residual task directory already absent; pruned metadata"
        RootVerification = Confirm-WorkflowProtectedRootSubmoduleAfterCleanup $ProtectedRoot
    }
}

function Remove-RecoveryWorktree {
    param(
        [string]$Root,
        [string]$Branch,
        [string]$CoordinatorRoot,
        [string]$WorktreeParent,
        [string]$ProtectedRoot
    )

    if (-not (Test-Path -LiteralPath $Root -PathType Container)) {
        Write-WorkflowStep "Task worktree path is already absent; pruning metadata only."
        Invoke-WorkflowGit @("worktree", "prune") $CoordinatorRoot "recovery-prune" "Unable to prune worktree metadata." | Out-Null
        return [pscustomobject]@{
            Cleanup = "already absent; pruned metadata"
            RootVerification = Confirm-WorkflowProtectedRootSubmoduleAfterCleanup $ProtectedRoot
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

    $status = Get-WorkflowStatusShort $Root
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

        Invoke-WorkflowGit @("-C", $Root, "submodule", "deinit", "-f", "--", "upstream/opencode") $CoordinatorRoot "recovery-submodule-deinit" "Unable to deinitialize upstream/opencode in the task worktree." | Out-Null
    }

    $removal = Remove-WorkflowTaskWorktree $Root $CoordinatorRoot $hadInitializedSubmodule
    $rootCleanupVerification = Confirm-WorkflowProtectedRootAfterRemovalAttempt $ProtectedRoot $removal
    if (-not $removal.Removed) {
        if ([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) {
            $resolvedCleanupTarget = Resolve-WorkflowWindowsCleanupTargetIdentity $Root $WorktreeParent $ProtectedRoot "recovery-path-identity"
            if ($null -ne $resolvedCleanupTarget) {
                Stop-Workflow "recovery-raw-delete-disabled" "Normal worktree removal failed and agent-run raw recursive deletion is disabled because the later path-based operation cannot be bound to the same validated filesystem object." @{
                    taskWorktree = $Root
                    resolvedTarget = $resolvedCleanupTarget
                    next = "Remove the file/process blocker and rerun normal cleanup, or use an explicitly reviewed operator-owned cleanup route."
                }
            }
        }
        else {
            Stop-Workflow "recovery-worktree-remove" "Git could not remove the completed task worktree through the normal or eligible guarded-force route." @{
                command = $removal.Result.Command
                output = $removal.Result.Output
            }
        }
    }

    Invoke-WorkflowGit @("worktree", "prune") $CoordinatorRoot "recovery-prune" "Unable to prune worktree metadata." | Out-Null
    return [pscustomobject]@{
        Cleanup = $(if ($removal.UsedForce) { "removed with guarded Git force; pruned metadata" } else { "removed normally; pruned metadata" })
        RootVerification = $rootCleanupVerification
    }
}

Assert-WorkflowBranchName $TaskBranch "ai/"
$taskRoot = ConvertTo-FullPath $TaskWorktree
Assert-RecoveryTaskPathShape $taskRoot $TaskBranch $WorktreeParent $ProtectedRoot

Assert-RecoveryCoordinator $ProtectedRoot
Invoke-WorkflowGit @("fetch", "origin") $ProtectedRoot "recovery-fetch" "Unable to fetch origin before closeout recovery." | Out-Null
$originDev = Invoke-WorkflowGit @("rev-parse", "origin/dev") $ProtectedRoot "recovery-origin-dev" "Unable to read origin/dev."
if (-not [string]::IsNullOrWhiteSpace($ExpectedOriginDevCommit) -and -not $originDev.StartsWith($ExpectedOriginDevCommit, [System.StringComparison]::OrdinalIgnoreCase)) {
    Stop-Workflow "recovery-origin-dev" "origin/dev does not match the expected commit for this recovery." @{
        expected = $ExpectedOriginDevCommit
        actual = $originDev
    }
}

$rootSync = Sync-RecoveryRoot $ProtectedRoot
$cleanupResult = Remove-RecoveryWorktree $taskRoot $TaskBranch $ProtectedRoot $WorktreeParent $ProtectedRoot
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
    cleanup = $cleanup
}
