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
        Write-WorkflowStep "Running default merge validation: dotnet test OpenCodeAvalonia.sln --filter Speed!=Slow"
        Invoke-WorkflowNative "dotnet" @("test", "OpenCodeAvalonia.sln", "--filter", "Speed!=Slow") $WorkingDirectory "validation" "Fast dotnet test suite failed. Remote origin/dev was not updated." | Out-Null
        return "dotnet build OpenCodeAvalonia.sln; dotnet test OpenCodeAvalonia.sln --filter Speed!=Slow"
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
        [string]$TaskBranch,
        [string]$CoordinatorRoot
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
    if (Test-Path -LiteralPath (Join-Path $submoduleRoot ".git")) {
        $submoduleTracked = Invoke-WorkflowGit @("status", "--short", "--untracked-files=no") $submoduleRoot "cleanup-submodule-status" "Unable to inspect upstream/opencode tracked source status before cleanup."
        if (-not [string]::IsNullOrWhiteSpace($submoduleTracked)) {
            Stop-Workflow "cleanup-submodule-status" "upstream/opencode has tracked source changes; refusing task-worktree cleanup." @{
                submoduleRoot = $submoduleRoot
                status = $submoduleTracked
            }
        }

        Invoke-WorkflowGit @("-C", $TaskRoot, "submodule", "deinit", "-f", "--", "upstream/opencode") $CoordinatorRoot "cleanup-submodule-deinit" "Unable to deinitialize upstream/opencode in the completed task worktree."
    }

    $git = Resolve-WorkflowGit
    $removeResult = Invoke-WorkflowNativeResult $git (@("-c", "core.safecrlf=false", "worktree", "remove", $TaskRoot)) $CoordinatorRoot -StayInWorkingDirectory
    $removedNormally = ($removeResult.ExitCode -eq 0)

    if (-not $removedNormally -and [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) {
        Write-WorkflowStep "Normal worktree removal failed; attempting Windows long-path-safe removal for the completed task worktree only."
        $normalizedTaskRoot = (ConvertTo-FullPath $TaskRoot).Replace('/', '\')
        $longPath = "\\?\$normalizedTaskRoot"
        Invoke-WorkflowNative "cmd" @("/c", "rmdir", "/s", "/q", $longPath) $CoordinatorRoot "cleanup-longpath-remove" "Unable to remove completed task worktree with Windows long-path-safe fallback."
    }
    elseif (-not $removedNormally) {
        Stop-Workflow "cleanup-worktree-remove" "Normal worktree removal failed and no platform fallback is available." @{
            command = $removeResult.Command
            output = $removeResult.Output
            taskRoot = $TaskRoot
        }
    }

    Invoke-WorkflowGit @("worktree", "prune") $CoordinatorRoot "cleanup-prune" "Unable to prune stale worktree metadata."
    if (Test-WorkflowGitSuccess @("show-ref", "--verify", "--quiet", "refs/heads/$TaskBranch") $CoordinatorRoot) {
        if (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", $TaskBranch, "origin/dev") $CoordinatorRoot) {
            Invoke-WorkflowGit @("branch", "-d", $TaskBranch) $CoordinatorRoot "cleanup-branch-delete" "Unable to delete the local task branch after successful origin/dev update."
        }
        else {
            Write-WorkflowStep "Local task branch was not deleted because reachability could not be proven from coordinator root."
        }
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

if (-not (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", "origin/dev", "HEAD") $context.RepoRoot)) {
    Write-WorkflowStep "origin/dev is not an ancestor of the task branch; attempting a normal non-interactive merge."
    try {
        Invoke-WorkflowGit @("merge", "--no-edit", "origin/dev") $context.RepoRoot "integrate-origin-dev" "Unable to merge origin/dev into the task branch. Resolve conflicts in this task worktree, validate, commit, and rerun."
    }
    catch {
        $postMergeStatus = Get-WorkflowStatusShort $context.RepoRoot
        Stop-Workflow "integrate-origin-dev" "Automatic origin/dev integration did not complete cleanly. Resolve inside the task worktree; do not push." @{
            branch = $context.Branch
            worktree = $context.RepoRoot
            status = $postMergeStatus
        }
    }

    Assert-WorkflowNoUnmergedPaths $context.RepoRoot
    $postMergeStatus = Get-WorkflowStatusShort $context.RepoRoot
    if (-not [string]::IsNullOrWhiteSpace($postMergeStatus)) {
        Stop-Workflow "post-integration-status" "origin/dev integration left working tree changes; commit or resolve them before validation and push." @{
            branch = $context.Branch
            worktree = $context.RepoRoot
            status = $postMergeStatus
        }
    }
}

$gitlinkState = Assert-GitlinkReachable $context.RepoRoot $ExpectedSubmoduleRemote
if ($gitlinkState -ne "unchanged" -and $SidecarProofState -eq "Blocked") {
    Stop-Workflow "sidecar-proof" "Changed upstream/opencode gitlink has blocked sidecar proof; refusing merge-to-dev." @{
        gitlink = $gitlinkState
        sidecarProofState = $SidecarProofState
        next = "Provide live current-RID custom sidecar proof, mark the feature CapabilityGated, or report the runtime artifact blocker."
    }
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

if (-not (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", "origin/dev", "HEAD") $context.RepoRoot)) {
    Stop-Workflow "ancestor-gate" "origin/dev is still not an ancestor of the finalized task branch; refusing to update remote dev."
}

Write-WorkflowStep "Fast-forward pushing finalized task branch to origin/dev."
Invoke-WorkflowGit @("push", "origin", "HEAD:dev") $context.RepoRoot "push-origin-dev" "Unable to fast-forward push the finalized task branch to origin/dev."
Invoke-WorkflowGit @("fetch", "origin") $context.RepoRoot "fetch-after-push" "Unable to fetch origin after push."
$remoteCommit = Invoke-WorkflowGit @("rev-parse", "--short=12", "origin/dev") $context.RepoRoot "remote-commit" "Unable to read origin/dev after push."

$rootSyncState = Sync-ProtectedRootAfterPush $ProtectedRoot $remoteCommit
Remove-CompletedTaskWorktree $context.RepoRoot $context.Branch $ProtectedRoot

Write-WorkflowSuccess "Task branch was merged to origin/dev and closeout cleanup ran."
Write-WorkflowSummary @{
    originDevCommit = $remoteCommit
    taskBranch = $context.Branch
    taskWorktree = $context.RepoRoot
    rootSync = $rootSyncState
    cleanup = "task worktree removed; local task branch deleted when reachable"
    validation = $validationEvidence
    sidecarProofState = $(if ($gitlinkState -eq "unchanged") { "NotApplicable; upstream/opencode gitlink unchanged" } else { $SidecarProofState })
}
