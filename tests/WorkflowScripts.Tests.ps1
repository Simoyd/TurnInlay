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
        [string[]]$ExpectedFragments,
        [string[]]$ForbiddenFragments = @(),
        [string]$Message
    )

    $captured = @()
    try {
        & $Action *>&1 | ForEach-Object { $captured += $_.ToString() }
    }
    catch {
        $captured += $_.Exception.Message
        $text = $captured -join [Environment]::NewLine
        foreach ($fragment in $ExpectedFragments) {
            if (-not $text.Contains($fragment)) {
                throw "$Message Expected diagnostic fragment '$fragment' was absent. Captured: $text"
            }
        }
        foreach ($fragment in $ForbiddenFragments) {
            if ($text.Contains($fragment)) {
                throw "$Message Competing diagnostic fragment '$fragment' was present. Captured: $text"
            }
        }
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

$mergeScriptText = Get-Content -LiteralPath (Join-Path $repoRoot "scripts/agent-merge-to-dev.ps1") -Raw
Assert-True ($mergeScriptText.Contains('Invoke-WorkflowNative "pwsh" @("-NoLogo", "-NoProfile", "-File", $measuredTestScript')) "Default merge validation must route the fast suite through the bounded measured PowerShell wrapper."
Assert-True (-not $mergeScriptText.Contains('Invoke-WorkflowNative "dotnet" @("test", "OpenCodeAvalonia.sln", "--filter", "Speed!=Slow", "-m:1")')) "Default merge validation must not retain the raw unbounded full fast-suite invocation."
$workflowCommonText = Get-Content -LiteralPath (Join-Path $repoRoot "scripts/agent-workflow-common.ps1") -Raw
Assert-True ($workflowCommonText.Contains('status --porcelain=v1 -z --ignored --untracked-files=all')) "PowerShell cleanup discovery must use complete NUL-delimited porcelain enumeration."
Assert-True (-not $workflowCommonText.Contains('"--untracked-files=normal"')) "PowerShell cleanup discovery must not retain parent-collapsing normal untracked enumeration."
$expectedOperationEntries = @(
    "MERGE_HEAD",
    "MERGE_AUTOSTASH",
    "rebase-merge",
    "rebase-apply",
    "CHERRY_PICK_HEAD",
    "sequencer",
    "REVERT_HEAD",
    "BISECT_LOG",
    "BISECT_START",
    "NOTES_MERGE_PARTIAL",
    "NOTES_MERGE_REF",
    "NOTES_MERGE_WORKTREE"
)
Assert-Equal ($expectedOperationEntries -join "|") ($script:WorkflowGitOperationEntries -join "|") "PowerShell operation-entry matrix differs from the reviewed Git 2.43/core inventory."
Assert-True ($workflowCommonText.Contains('rev-parse", "--path-format=absolute", "--git-path", $entry')) "PowerShell operation inspection must resolve every entry through the repository's actual Git path."
Assert-True (-not $workflowCommonText.Contains('rev-parse", "--verify", "--quiet", "MERGE_HEAD"')) "PowerShell cleanup must not retain a localized MERGE_HEAD-only predicate."
Assert-True ($workflowCommonText.Contains('Assert-WorkflowCleanupOperationState $repoRoot "$Stage-operation-state"')) "Direct Live Smoke cleanup must consume the aggregate operation predicate before deletion."
Assert-True ($workflowCommonText.Contains('Assert-WorkflowCleanupOperationState $TaskRoot "cleanup-worktree-operation-state"')) "Direct worktree removal must consume the aggregate operation predicate before normal removal."
Assert-True ($workflowCommonText.Contains('Assert-WorkflowCleanupOperationState $TaskRoot "cleanup-worktree-force-operation-state"')) "Guarded force removal must reconsume the aggregate operation predicate."
$outcomeStart = $workflowCommonText.IndexOf("function Get-WorkflowWorktreeRemovalOutcome", [System.StringComparison]::Ordinal)
$outcomeEnd = $workflowCommonText.IndexOf("function Remove-WorkflowTaskWorktree", $outcomeStart, [System.StringComparison]::Ordinal)
Assert-True ($outcomeStart -ge 0 -and $outcomeEnd -gt $outcomeStart) "PowerShell removal-outcome source boundary was not found."
$outcomeText = $workflowCommonText.Substring($outcomeStart, $outcomeEnd - $outcomeStart)
Assert-True (-not $outcomeText.Contains('"worktree", "prune"')) "Removal-outcome inspection must not prune absent registered worktree metadata."

$mergeCloseoutText = Get-Content -LiteralPath (Join-Path $repoRoot "scripts/agent-merge-to-dev.ps1") -Raw
$fastPathText = Get-Content -LiteralPath (Join-Path $repoRoot "scripts/agent-merge-to-dev-fastpath.ps1") -Raw
$recoveryText = Get-Content -LiteralPath (Join-Path $repoRoot "scripts/agent-recover-merge-closeout.ps1") -Raw
Assert-True ($mergeCloseoutText.Contains('Assert-WorkflowCleanupOperationState $TaskRoot "cleanup-operation-state"')) "Normal operator closeout must consume aggregate parent/submodule operation state before cleanup."
Assert-True ($fastPathText.Contains('Assert-WorkflowCleanupOperationState $TaskRoot "cleanup-operation-state"')) "Fast-path operator closeout must consume aggregate parent/submodule operation state before cleanup."
Assert-True ($recoveryText.Contains('Assert-WorkflowCleanupOperationState $Root "recovery-operation-state"')) "Recovery closeout must consume aggregate parent/submodule operation state before cleanup."
$recoveryRemovalIndex = $recoveryText.IndexOf('$removal = Remove-WorkflowTaskWorktree $Root $CoordinatorRoot $hadInitializedSubmodule', [System.StringComparison]::Ordinal)
$recoveryPruneIndex = $recoveryText.IndexOf('Invoke-WorkflowGit @("worktree", "prune")', [System.StringComparison]::Ordinal)
Assert-True ($recoveryRemovalIndex -ge 0 -and $recoveryPruneIndex -gt $recoveryRemovalIndex) "Recovery may prune only after the guarded worktree-removal route."
Assert-True ($recoveryText.Contains("verifying prior Git-managed removal postconditions without pruning")) "Absent-path recovery must report non-pruning postcondition inspection."

$ciWorkflowText = Get-Content -LiteralPath (Join-Path $repoRoot ".github/workflows/ci.yml") -Raw
Assert-True ($ciWorkflowText.Contains("./scripts/dotnet-test-measured.ps1 OpenCodeAvalonia.sln")) "Windows manual CI must route the fast suite through the bounded measured PowerShell wrapper."

$measuredTestScriptPath = Join-Path $repoRoot "scripts/dotnet-test-measured.ps1"
$measuredTestScriptText = Get-Content -LiteralPath $measuredTestScriptPath -Raw
$measuredTokens = $null
$measuredParseErrors = $null
[System.Management.Automation.Language.Parser]::ParseFile($measuredTestScriptPath, [ref]$measuredTokens, [ref]$measuredParseErrors) | Out-Null
Assert-Equal 0 $measuredParseErrors.Count "Measured test wrapper must parse on the current PowerShell engine."
Assert-True ($measuredTestScriptText.Contains('[Parameter(Position = 0, ValueFromRemainingArguments = $true)]')) "Measured wrapper positional/remaining arguments must bind to DotnetTestArgs."
Assert-True ($measuredTestScriptText.Contains('[Parameter()]') -and $measuredTestScriptText.Contains('[int]$TimeoutSeconds = 480')) "Measured wrapper TimeoutSeconds must remain named-only with the reviewed default."
Assert-True ($measuredTestScriptText.Contains('if ($argument -eq "--")')) "Measured test option discovery must stop at the RunSettings boundary."
Assert-True ($measuredTestScriptText.Contains('Add-VSTestOptionBeforeRunSettings')) "Measured test owned options must be inserted before the RunSettings boundary."
Assert-True ($measuredTestScriptText.Contains('"--blame-hang-dump-type" "none"')) "Measured tests must default to no hang dumps."
Assert-True ($measuredTestScriptText.Contains('$process.WaitForExit(15000)')) "Measured test timeout cleanup must have a finite 15-second reap deadline."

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
    } @("ancestry-classification", "Unable to resolve task ref 'missing-task-ref'") @() "Missing refs must fail closed."

    $decisionCases = @(
        @{ Relationship = "Equal"; ShouldPush = $false; RequiresPublicationProof = $true; RequiresValidation = $false; StopForDivergence = $false },
        @{ Relationship = "TaskContained"; ShouldPush = $false; RequiresPublicationProof = $true; RequiresValidation = $false; StopForDivergence = $false },
        @{ Relationship = "TaskAhead"; ShouldPush = $true; RequiresPublicationProof = $true; RequiresValidation = $true; StopForDivergence = $false },
        @{ Relationship = "Diverged"; ShouldPush = $false; RequiresPublicationProof = $false; RequiresValidation = $false; StopForDivergence = $true }
    )
    foreach ($case in $decisionCases) {
        $decision = Get-WorkflowCloseoutDecision $case.Relationship
        Assert-Equal $case.ShouldPush $decision.ShouldPush "$($case.Relationship) push decision was incorrect."
        Assert-Equal $case.RequiresPublicationProof $decision.RequiresPublicationProof "$($case.Relationship) publication decision was incorrect."
        Assert-Equal $case.RequiresValidation $decision.RequiresValidation "$($case.Relationship) validation decision was incorrect."
        Assert-Equal $case.StopForDivergence $decision.StopForDivergence "$($case.Relationship) divergence decision was incorrect."
    }

    Assert-Throws {
        Assert-WorkflowChangedGitlinkProofState $false "NotApplicable" "0123456789012345678901234567890123456789" | Out-Null
    } @("sidecar-proof", "requires an explicitly supplied -SidecarProofState") @() "Changed gitlink with omitted proof posture must fail closed."
    Assert-Equal "NotApplicable" (Assert-WorkflowChangedGitlinkProofState $true "NotApplicable" "0123456789012345678901234567890123456789") "Explicit non-runtime posture should be accepted."
    Assert-Equal "Proven" (Assert-WorkflowChangedGitlinkProofState $true "Proven" "0123456789012345678901234567890123456789") "Explicit proven posture should be accepted."
    Assert-Equal "CapabilityGated" (Assert-WorkflowChangedGitlinkProofState $true "CapabilityGated" "0123456789012345678901234567890123456789") "Explicit capability-gated posture should be accepted."
    Assert-Throws {
        Assert-WorkflowChangedGitlinkProofState $true "Blocked" "0123456789012345678901234567890123456789" | Out-Null
    } @("sidecar-proof", "has blocked sidecar proof") @() "Blocked sidecar posture must fail closed."
    Assert-Throws {
        Assert-WorkflowExpectedSubmoduleRemote "https://example.invalid/not-approved.git" | Out-Null
    } @("submodule-remote-authority", "pinned to the configured Simoyd/opencode fork") @() "Automatic publication must not accept an arbitrary caller-selected upstream remote."

    $cleanupEnumerationRepo = Join-Path $testRoot "cleanup-enumeration"
    New-Item -ItemType Directory -Path $cleanupEnumerationRepo | Out-Null
    & git init --quiet --initial-branch=task $cleanupEnumerationRepo
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to initialize cleanup enumeration test repository."
    }
    Invoke-TestGit $cleanupEnumerationRepo @("config", "user.name", "Workflow Script Tests") | Out-Null
    Invoke-TestGit $cleanupEnumerationRepo @("config", "user.email", "workflow-tests@example.invalid") | Out-Null
    [System.IO.File]::WriteAllText(
        (Join-Path $cleanupEnumerationRepo ".gitignore"),
        "artifacts/`ncoverage/`n**/bin/`n**/obj/`n")
    Invoke-TestGit $cleanupEnumerationRepo @("add", "--", ".gitignore") | Out-Null
    Invoke-TestGit $cleanupEnumerationRepo @("commit", "--quiet", "-m", "base") | Out-Null
    $nestedBin = Join-Path $cleanupEnumerationRepo "src/Generated/bin/deep/cache.bin"
    $nestedObj = Join-Path $cleanupEnumerationRepo "tests/Generated/obj/deep/cache.obj"
    $knownArtifact = Join-Path $cleanupEnumerationRepo "artifacts/cache/deep/item.bin"
    $unknownArtifact = Join-Path $cleanupEnumerationRepo "unknown/deep/keep.txt"
    New-Item -ItemType Directory -Path (Split-Path -Parent $nestedBin), (Split-Path -Parent $nestedObj), (Split-Path -Parent $knownArtifact), (Split-Path -Parent $unknownArtifact) -Force | Out-Null
    [System.IO.File]::WriteAllText($nestedBin, "bin")
    [System.IO.File]::WriteAllText($nestedObj, "obj")
    [System.IO.File]::WriteAllText($knownArtifact, "artifact")
    [System.IO.File]::WriteAllText($unknownArtifact, "unknown")
    $enumeratedArtifacts = @(Get-WorkflowCleanupArtifacts $cleanupEnumerationRepo)
    Assert-True ($enumeratedArtifacts -contains "src/Generated/bin/deep/cache.bin") "Cleanup discovery collapsed or omitted a nested bin path."
    Assert-True ($enumeratedArtifacts -contains "tests/Generated/obj/deep/cache.obj") "Cleanup discovery collapsed or omitted a nested obj path."
    Assert-True ($enumeratedArtifacts -contains "artifacts/cache/deep/item.bin") "Cleanup discovery collapsed or omitted a nested artifacts path."
    Assert-True ($enumeratedArtifacts -contains "unknown/deep/keep.txt") "Cleanup discovery collapsed or omitted a nested unknown path."
    Assert-Throws {
        Assert-WorkflowCleanupArtifactsSafe $cleanupEnumerationRepo | Out-Null
    } @("cleanup-artifacts", "Unknown untracked or ignored artifacts are present") @("Nested Git repository metadata", "link or reparse point") "Mixed known and unknown nested cleanup paths must retain the unknown blocker."
    Remove-Item -LiteralPath (Join-Path $cleanupEnumerationRepo "unknown") -Recurse -Force
    $knownSummary = Assert-WorkflowCleanupArtifactsSafe $cleanupEnumerationRepo
    Assert-True ($knownSummary.Contains("src/Generated/bin/deep/cache.bin")) "Known nested bin classification lost its exact path."
    Assert-True ($knownSummary.Contains("tests/Generated/obj/deep/cache.obj")) "Known nested obj classification lost its exact path."

    $nestedCleanupGit = Join-Path $cleanupEnumerationRepo "coverage/nested"
    New-Item -ItemType Directory -Path $nestedCleanupGit -Force | Out-Null
    & git init --quiet --initial-branch=main $nestedCleanupGit
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to initialize nested cleanup Git fixture."
    }
    Assert-Throws {
        Assert-WorkflowCleanupArtifactsSafe $cleanupEnumerationRepo | Out-Null
    } @("cleanup-artifacts-path", "Nested Git repository metadata blocks cleanup") @("Unknown untracked or ignored artifacts") "Nested Git metadata below a known cleanup category must fail closed."
    Remove-Item -LiteralPath $nestedCleanupGit -Recurse -Force

    $cleanupLinkTarget = Join-Path $testRoot "cleanup-enumeration-external"
    New-Item -ItemType Directory -Path $cleanupLinkTarget | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $cleanupLinkTarget "keep.txt"), "keep")
    $cleanupLink = Join-Path $cleanupEnumerationRepo "coverage/external-link"
    $cleanupLinkCreated = $false
    try {
        [System.IO.Directory]::CreateSymbolicLink($cleanupLink, $cleanupLinkTarget) | Out-Null
        $cleanupLinkCreated = $true
    }
    catch {
        Write-Host "[workflow-tests:skip] General cleanup link proof unavailable: $($_.Exception.Message)"
    }
    if ($cleanupLinkCreated) {
        Assert-Throws {
            Assert-WorkflowCleanupArtifactsSafe $cleanupEnumerationRepo | Out-Null
        } @("cleanup-artifacts-path", "A link or reparse point blocks cleanup") @("Unknown untracked or ignored artifacts") "A link below a known cleanup category must fail closed."
        Assert-True (Test-Path -LiteralPath (Join-Path $cleanupLinkTarget "keep.txt")) "General cleanup link inspection touched its external target."
        Remove-Item -LiteralPath $cleanupLink
    }

    $publicationFixture = Join-Path $testRoot "upstream-publication"
    $upstreamRemote = Join-Path $publicationFixture "upstream-remote.git"
    $unauthorizedRemote = Join-Path $publicationFixture "unauthorized-remote.git"
    $upstreamSeed = Join-Path $publicationFixture "upstream-seed"
    $parentRemote = Join-Path $publicationFixture "parent-remote.git"
    $parentTask = Join-Path $publicationFixture "parent-task"
    $protectedRoot = Join-Path $publicationFixture "protected-root"
    $protectedRootUninitialized = Join-Path $publicationFixture "protected-root-uninitialized"
    New-Item -ItemType Directory -Path $publicationFixture, $upstreamSeed, $parentTask -Force | Out-Null
    $upstreamRemoteUri = "file:///" + $upstreamRemote.Replace('\', '/').TrimStart('/')
    $unauthorizedRemoteUri = "file:///" + $unauthorizedRemote.Replace('\', '/').TrimStart('/')
    $parentRemoteUri = "file:///" + $parentRemote.Replace('\', '/').TrimStart('/')

    & git init --quiet --bare --initial-branch=dev $upstreamRemote
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to initialize upstream publication bare remote."
    }
    & git init --quiet --bare --initial-branch=dev $unauthorizedRemote
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to initialize unauthorized publication bare remote."
    }
    & git init --quiet --initial-branch=dev $upstreamSeed
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to initialize upstream publication seed repository."
    }
    Invoke-TestGit $upstreamSeed @("config", "user.name", "Workflow Script Tests") | Out-Null
    Invoke-TestGit $upstreamSeed @("config", "user.email", "workflow-tests@example.invalid") | Out-Null
    $upstreamBase = New-TestCommit $upstreamSeed "source.txt" "upstream-base"
    Invoke-TestGit $upstreamSeed @("remote", "add", "origin", $upstreamRemoteUri) | Out-Null
    Invoke-TestGit $upstreamSeed @("push", "--quiet", "origin", "HEAD:refs/heads/dev", "HEAD:refs/heads/avalonia/base") | Out-Null
    Invoke-TestGit $upstreamSeed @("branch", "avalonia/authority-fixture", $upstreamBase) | Out-Null
    Assert-Equal $upstreamRemoteUri (Assert-WorkflowRemotePushAuthority $upstreamSeed $upstreamRemoteUri "fixture-push-authority") "Pinned upstream push authority rejected the intended remote."

    Invoke-TestGit $upstreamSeed @("config", "--add", "remote.origin.pushurl", $unauthorizedRemoteUri) | Out-Null
    Assert-Throws {
        Publish-WorkflowUpstreamCommit $upstreamSeed $upstreamBase "avalonia/authority-fixture" $upstreamRemoteUri "fixture-alternate-pushurl" | Out-Null
    } @("fixture-alternate-pushurl-push-authority", "effective origin push destination is not the one pinned") @() "An alternate effective push URL must block before upstream publication."
    Assert-True (-not (Test-WorkflowGitSuccess @("show-ref", "--verify", "--quiet", "refs/heads/avalonia/authority-fixture") $unauthorizedRemote)) "Alternate push URL received an unauthorized upstream branch."
    Invoke-TestGit $upstreamSeed @("config", "--unset-all", "remote.origin.pushurl") | Out-Null

    Invoke-TestGit $upstreamSeed @("config", "--add", "remote.origin.pushurl", $upstreamRemoteUri) | Out-Null
    Invoke-TestGit $upstreamSeed @("config", "--add", "remote.origin.pushurl", $unauthorizedRemoteUri) | Out-Null
    Assert-Throws {
        Assert-WorkflowRemotePushAuthority $upstreamSeed $upstreamRemoteUri "fixture-multiple-pushurls" | Out-Null
    } @("fixture-multiple-pushurls", "effective origin push destination is not the one pinned") @() "Multiple effective push URLs must block publication."
    Invoke-TestGit $upstreamSeed @("config", "--unset-all", "remote.origin.pushurl") | Out-Null

    $pushInsteadOfKey = "url.$unauthorizedRemoteUri.pushInsteadOf"
    Invoke-TestGit $upstreamSeed @("config", $pushInsteadOfKey, $upstreamRemoteUri) | Out-Null
    Assert-Throws {
        Assert-WorkflowRemotePushAuthority $upstreamSeed $upstreamRemoteUri "fixture-push-instead-of" | Out-Null
    } @("fixture-push-instead-of", "effective origin push destination is not the one pinned") @() "pushInsteadOf rewriting must block publication to a different effective destination."
    Invoke-TestGit $upstreamSeed @("config", "--unset-all", $pushInsteadOfKey) | Out-Null

    Invoke-TestGit $upstreamSeed @("config", "remote.origin.mirror", "true") | Out-Null
    Assert-Throws {
        Assert-WorkflowRemotePushAuthority $upstreamSeed $upstreamRemoteUri "fixture-mirror-push" | Out-Null
    } @("fixture-mirror-push", "Git push configuration could widen an exact workflow refspec") @("effective origin push destination is not the one pinned") "Mirror push configuration must block exact-ref publication."
    Invoke-TestGit $upstreamSeed @("config", "--unset-all", "remote.origin.mirror") | Out-Null

    Invoke-TestGit $upstreamSeed @("tag", "-a", "authority-leak", "-m", "must not publish") | Out-Null
    Invoke-TestGit $upstreamSeed @("config", "push.followTags", "true") | Out-Null
    Assert-Throws {
        Publish-WorkflowUpstreamCommit $upstreamSeed $upstreamBase "avalonia/authority-fixture" $upstreamRemoteUri "fixture-follow-tags" | Out-Null
    } @("fixture-follow-tags-push-authority", "Git push configuration could widen an exact workflow refspec") @("effective origin push destination is not the one pinned") "Follow-tags configuration must block before exact upstream publication."
    Assert-True (-not (Test-WorkflowGitSuccess @("show-ref", "--verify", "--quiet", "refs/tags/authority-leak") $upstreamRemote)) "Follow-tags configuration leaked an annotated tag to the approved remote."
    Invoke-TestGit $upstreamSeed @("config", "--unset-all", "push.followTags") | Out-Null
    Invoke-TestGit $upstreamSeed @("tag", "-d", "authority-leak") | Out-Null
    Invoke-TestGit $upstreamSeed @("branch", "-D", "avalonia/authority-fixture") | Out-Null

    & git init --quiet --initial-branch=dev $parentTask
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to initialize upstream publication parent repository."
    }
    Invoke-TestGit $parentTask @("config", "user.name", "Workflow Script Tests") | Out-Null
    Invoke-TestGit $parentTask @("config", "user.email", "workflow-tests@example.invalid") | Out-Null
    Invoke-TestGit $parentTask @("-c", "protocol.file.allow=always", "submodule", "add", "--quiet", $upstreamRemoteUri, "upstream/opencode") | Out-Null
    Invoke-TestGit $parentTask @("commit", "--quiet", "-m", "parent-base") | Out-Null
    $parentBase = Invoke-TestGit $parentTask @("rev-parse", "HEAD")

    & git init --quiet --bare --initial-branch=dev $parentRemote
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to initialize parent publication bare remote."
    }
    Invoke-TestGit $parentTask @("remote", "add", "origin", $parentRemoteUri) | Out-Null
    Assert-Equal $parentRemoteUri (Assert-WorkflowRemotePushAuthority $parentTask $parentRemoteUri "fixture-parent-push-authority") "Pinned parent push authority rejected the intended remote."
    Invoke-TestGit $parentTask @("push", "--quiet", "origin", "HEAD:refs/heads/dev") | Out-Null
    Invoke-TestGit $parentTask @("update-ref", "refs/remotes/origin/dev", $parentBase) | Out-Null

    Invoke-TestGit $publicationFixture @("-c", "protocol.file.allow=always", "clone", "--quiet", $parentRemoteUri, $protectedRoot) | Out-Null
    Invoke-TestGit $protectedRoot @("config", "fetch.recurseSubmodules", "false") | Out-Null
    Invoke-TestGit $protectedRoot @("-c", "protocol.file.allow=always", "submodule", "update", "--init", "--", "upstream/opencode") | Out-Null
    $protectedSubmodule = Join-Path $protectedRoot "upstream/opencode"
    Assert-Equal $upstreamBase (Invoke-TestGit $protectedSubmodule @("rev-parse", "HEAD")) "Protected-root fixture did not start at the base upstream gitlink."

    Invoke-TestGit $publicationFixture @("-c", "protocol.file.allow=always", "clone", "--quiet", $parentRemoteUri, $protectedRootUninitialized) | Out-Null
    Invoke-TestGit $protectedRootUninitialized @("config", "fetch.recurseSubmodules", "false") | Out-Null
    Invoke-TestGit $protectedRootUninitialized @("config", "protocol.file.allow", "always") | Out-Null
    Assert-True (-not (Test-Path -LiteralPath (Join-Path (Join-Path $protectedRootUninitialized "upstream/opencode") ".git"))) "Uninitialized protected-root fixture unexpectedly initialized its submodule."

    $taskSubmodule = Join-Path $parentTask "upstream/opencode"
    Invoke-TestGit $taskSubmodule @("config", "user.name", "Workflow Script Tests") | Out-Null
    Invoke-TestGit $taskSubmodule @("config", "user.email", "workflow-tests@example.invalid") | Out-Null
    Invoke-TestGit $taskSubmodule @("switch", "--quiet", "-c", "avalonia/publication-fixture") | Out-Null
    $upstreamCandidateOne = New-TestCommit $taskSubmodule "candidate-one.txt" "candidate-one"
    Invoke-TestGit $parentTask @("add", "--", "upstream/opencode") | Out-Null
    Invoke-TestGit $parentTask @("commit", "--quiet", "-m", "select candidate one") | Out-Null
    $upstreamCandidateTwo = New-TestCommit $taskSubmodule "candidate-two.txt" "candidate-two"
    Invoke-TestGit $parentTask @("add", "--", "upstream/opencode") | Out-Null
    Invoke-TestGit $parentTask @("commit", "--quiet", "-m", "select candidate two") | Out-Null
    $parentCandidate = Invoke-TestGit $parentTask @("rev-parse", "HEAD")

    $gitlinkState = Get-WorkflowCloseoutGitlinkState $parentTask "origin/dev" "HEAD" "fixture-gitlink-state"
    Assert-True $gitlinkState.ChangedFromBase "Changed local upstream gitlinks were not detected."
    Assert-Equal 2 $gitlinkState.RequiredGitlinks.Count "Outgoing parent history did not retain both distinct upstream gitlinks."
    Assert-True (-not (Test-WorkflowGitSuccess @("cat-file", "-e", "${upstreamCandidateTwo}^{commit}") $protectedSubmodule)) "Protected-root fixture unexpectedly had the unpublished target commit before prefetch."

    $publication = Ensure-WorkflowOutgoingSubmoduleGitlinksPublished $parentTask $upstreamRemoteUri $null "origin/dev" "HEAD" "fixture-publication"
    Assert-True $publication.Pushed "Local-only upstream commit was not published during authorized closeout preparation."
    Assert-Equal "avalonia/publication-fixture" $publication.Branch "Automatic closeout did not resolve the unique exact local upstream task branch."
    Assert-Equal $upstreamCandidateTwo (Invoke-TestGit $upstreamRemote @("rev-parse", "refs/heads/avalonia/publication-fixture")) "Published upstream task branch did not select the final gitlink."
    Assert-True (-not [string]::IsNullOrWhiteSpace((Get-WorkflowApprovedOriginRefsContainingCommit $taskSubmodule $upstreamCandidateOne))) "Intermediate outgoing gitlink was not reachable after final upstream publication."
    Assert-True (-not [string]::IsNullOrWhiteSpace((Get-WorkflowApprovedOriginRefsContainingCommit $taskSubmodule $upstreamCandidateTwo))) "Final outgoing gitlink was not reachable after publication."

    $equalPublication = Publish-WorkflowUpstreamCommit $taskSubmodule $upstreamCandidateTwo "avalonia/publication-fixture" $upstreamRemoteUri "fixture-remote-equal"
    Assert-True (-not $equalPublication.Pushed) "Equal upstream task branch should be a publication no-op."
    Assert-Equal "remote branch already equals commit" $equalPublication.State "Equal upstream publication state was misclassified."

    Invoke-TestGit $taskSubmodule @("branch", "avalonia/behind", $upstreamCandidateTwo) | Out-Null
    Invoke-TestGit $taskSubmodule @("push", "--quiet", "origin", "${upstreamCandidateOne}:refs/heads/avalonia/behind") | Out-Null
    $behindPublication = Publish-WorkflowUpstreamCommit $taskSubmodule $upstreamCandidateTwo "avalonia/behind" $upstreamRemoteUri "fixture-remote-behind"
    Assert-True $behindPublication.Pushed "Remote-behind upstream task branch was not fast-forwarded."
    Assert-Equal "fast-forwarded remote branch" $behindPublication.State "Remote-behind publication state was misclassified."
    Assert-Equal $upstreamCandidateTwo (Invoke-TestGit $upstreamRemote @("rev-parse", "refs/heads/avalonia/behind")) "Remote-behind publication did not select the exact final gitlink."

    Invoke-TestGit $parentTask @("push", "--quiet", "origin", "HEAD:refs/heads/dev") | Out-Null
    $rootSync = Sync-WorkflowProtectedRootToOriginDev $protectedRoot $parentCandidate $upstreamRemoteUri "fixture-root-sync"
    Assert-True $rootSync.Contains("prefetched and verified target gitlink") "Protected-root sync did not report explicit changed-gitlink prefetch."
    Assert-Equal $parentCandidate (Invoke-TestGit $protectedRoot @("rev-parse", "HEAD")) "Protected root did not fast-forward to the parent candidate."
    Assert-Equal $upstreamCandidateTwo (Invoke-TestGit $protectedSubmodule @("rev-parse", "HEAD")) "Protected-root submodule did not align to the newly fetched gitlink."
    Assert-True ((Invoke-TestGit $protectedRoot @("submodule", "status", "--", "upstream/opencode")).StartsWith(" ")) "Protected-root submodule was not cleanly aligned after sync."

    $uninitializedRootSync = Sync-WorkflowProtectedRootToOriginDev $protectedRootUninitialized $parentCandidate $upstreamRemoteUri "fixture-uninitialized-root-sync"
    $protectedUninitializedSubmodule = Join-Path $protectedRootUninitialized "upstream/opencode"
    Assert-True $uninitializedRootSync.Contains("prefetched and verified target gitlink") "Initially uninitialized protected-root sync did not prefetch and verify the changed gitlink before fast-forward."
    Assert-Equal $parentCandidate (Invoke-TestGit $protectedRootUninitialized @("rev-parse", "HEAD")) "Initially uninitialized protected root did not fast-forward to the parent candidate."
    Assert-Equal $upstreamCandidateTwo (Invoke-TestGit $protectedUninitializedSubmodule @("rev-parse", "HEAD")) "Initially uninitialized protected-root submodule did not align to the prefetched gitlink."

    Invoke-TestGit $parentTask @("fetch", "origin") | Out-Null
    $recoveryTask = Join-Path $publicationFixture "registered-recovery-task"
    Invoke-TestGit $parentTask @("worktree", "add", "--quiet", "-b", "ai/recovery-fixture", $recoveryTask, $parentCandidate) | Out-Null
    Assert-Equal "exact branch clean and contained by origin/dev" (Assert-WorkflowRecoveryPublicationReady $recoveryTask "ai/recovery-fixture" $parentTask $parentCandidate "fixture-recovery-ready") "Registered contained clean recovery task was not accepted."
    Assert-Throws {
        Assert-WorkflowRecoveryPublicationReady $recoveryTask "ai/wrong-branch" $parentTask $parentCandidate "fixture-recovery-wrong-branch" | Out-Null
    } @("fixture-recovery-wrong-branch", "Recovery task branch does not match the requested branch") @("not a registered worktree", "tracked changes") "Recovery publication must reject a task worktree on the wrong branch."
    [System.IO.File]::WriteAllText((Join-Path $recoveryTask "recovery-dirty.txt"), "dirty")
    Invoke-TestGit $recoveryTask @("add", "--", "recovery-dirty.txt") | Out-Null
    Assert-Throws {
        Assert-WorkflowRecoveryPublicationReady $recoveryTask "ai/recovery-fixture" $parentTask $parentCandidate "fixture-recovery-dirty" | Out-Null
    } @("fixture-recovery-dirty", "Recovery task worktree has tracked changes") @("not a registered worktree", "does not match the requested branch") "Recovery publication must reject tracked task-worktree changes."
    Invoke-TestGit $recoveryTask @("reset", "--hard", $parentCandidate) | Out-Null
    New-TestCommit $recoveryTask "recovery-uncontained.txt" "recovery-uncontained" | Out-Null
    $upstreamRefsBeforeRejectedRecovery = Invoke-TestGit $upstreamRemote @("show-ref")
    Assert-Throws {
        Assert-WorkflowRecoveryPublicationReady $recoveryTask "ai/recovery-fixture" $parentTask $parentCandidate "fixture-recovery-uncontained" | Out-Null
    } @("fixture-recovery-uncontained", "Recovery task HEAD is not contained by origin/dev") @("tracked changes", "does not match the requested branch") "Recovery publication must reject a task HEAD not contained by origin/dev."
    Assert-Equal $upstreamRefsBeforeRejectedRecovery (Invoke-TestGit $upstreamRemote @("show-ref")) "Rejected recovery preflight changed upstream remote refs."
    Invoke-TestGit $recoveryTask @("reset", "--hard", $parentCandidate) | Out-Null

    $standaloneRecoveryTask = Join-Path $publicationFixture "standalone-recovery-task"
    Invoke-TestGit $publicationFixture @("-c", "protocol.file.allow=always", "clone", "--quiet", $parentRemoteUri, $standaloneRecoveryTask) | Out-Null
    Invoke-TestGit $standaloneRecoveryTask @("switch", "--quiet", "-c", "ai/recovery-standalone") | Out-Null
    $upstreamRefsBeforeStandaloneRecovery = Invoke-TestGit $upstreamRemote @("show-ref")
    Assert-Throws {
        Assert-WorkflowRecoveryPublicationReady $standaloneRecoveryTask "ai/recovery-standalone" $parentTask $parentCandidate "fixture-recovery-standalone" | Out-Null
    } @("fixture-recovery-standalone", "not a registered worktree of the protected-root coordinator") @("tracked changes", "not contained by origin/dev") "A same-shaped standalone repository must not receive recovery publication authority."
    Assert-Equal $upstreamRefsBeforeStandaloneRecovery (Invoke-TestGit $upstreamRemote @("show-ref")) "Rejected standalone recovery preflight changed upstream remote refs."

    Invoke-TestGit $parentTask @("rm", "--cached", "-f", "--", "upstream/opencode") | Out-Null
    Invoke-TestGit $parentTask @("commit", "--quiet", "-m", "remove final gitlink fixture") | Out-Null
    Assert-Throws {
        Ensure-WorkflowOutgoingSubmoduleGitlinksPublished $parentTask $upstreamRemoteUri $null $parentCandidate "HEAD" "fixture-final-gitlink-removal" | Out-Null
    } @("fixture-final-gitlink-removal", "final parent commit removes upstream/opencode") @("uncommitted tracked changes", "assigned submodule checkout does not match") "Final removal must not discard gitlinks selected by outgoing parent history."
    Invoke-TestGit $parentTask @("reset", "--hard", $parentCandidate) | Out-Null

    Invoke-TestGit $upstreamSeed @("switch", "--quiet", "-C", "avalonia/unrelated", $upstreamBase) | Out-Null
    $publishedUnrelated = New-TestCommit $upstreamSeed "published-unrelated.txt" "published-unrelated"
    Invoke-TestGit $upstreamSeed @("push", "--quiet", "origin", "HEAD:refs/heads/avalonia/unrelated") | Out-Null
    Invoke-TestGit $parentTask @("update-index", "--add", "--cacheinfo", "160000,$publishedUnrelated,upstream/opencode") | Out-Null
    Invoke-TestGit $parentTask @("commit", "--quiet", "-m", "select published unrelated gitlink") | Out-Null
    Invoke-TestGit $parentTask @("update-index", "--add", "--cacheinfo", "160000,$upstreamCandidateTwo,upstream/opencode") | Out-Null
    Invoke-TestGit $parentTask @("commit", "--quiet", "-m", "restore final related gitlink") | Out-Null
    Assert-Throws {
        Ensure-WorkflowOutgoingSubmoduleGitlinksPublished $parentTask $upstreamRemoteUri $null $parentCandidate "HEAD" "fixture-published-unrelated-lineage" | Out-Null
    } @("fixture-published-unrelated-lineage", "outgoing gitlink is not an ancestor of the final parent-recorded upstream commit") @("uncommitted tracked changes", "final parent commit removes") "An already-published unrelated intermediate gitlink must still fail lineage review."
    Invoke-TestGit $parentTask @("reset", "--hard", $parentCandidate) | Out-Null

    $wrongBranchRoot = Join-Path $publicationFixture "protected-root-wrong-branch"
    Invoke-TestGit $publicationFixture @("-c", "protocol.file.allow=always", "clone", "--quiet", $parentRemoteUri, $wrongBranchRoot) | Out-Null
    Invoke-TestGit $wrongBranchRoot @("config", "protocol.file.allow", "always") | Out-Null
    Invoke-TestGit $wrongBranchRoot @("submodule", "update", "--init", "--", "upstream/opencode") | Out-Null
    Invoke-TestGit $wrongBranchRoot @("switch", "--quiet", "-c", "other") | Out-Null
    $wrongBranchSubmodule = Join-Path $wrongBranchRoot "upstream/opencode"
    Invoke-TestGit $wrongBranchSubmodule @("checkout", "--quiet", $upstreamBase) | Out-Null
    $wrongBranchSubmoduleHead = Invoke-TestGit $wrongBranchSubmodule @("rev-parse", "HEAD")
    Assert-Throws {
        Assert-WorkflowProtectedRootReadyForCleanup $wrongBranchRoot "fixture-wrong-branch-cleanup-readiness" | Out-Null
    } @("fixture-wrong-branch-cleanup-readiness", "Protected root must be clean on local dev") @("not an ancestor of origin/dev") "A non-dev protected root must block task-worktree cleanup."
    Assert-Throws {
        Confirm-WorkflowProtectedRootSubmoduleAfterCleanup $wrongBranchRoot "fixture-wrong-branch-post-cleanup" $upstreamRemoteUri | Out-Null
    } @("fixture-wrong-branch-post-cleanup", "Protected root must be clean on local dev") @("not an ancestor of origin/dev") "Post-cleanup verification must not repair a non-dev protected root."
    Assert-Equal $wrongBranchSubmoduleHead (Invoke-TestGit $wrongBranchSubmodule @("rev-parse", "HEAD")) "Wrong-branch post-cleanup verification mutated the protected-root submodule."

    $wrongBranchUninitializedRoot = Join-Path $publicationFixture "protected-root-wrong-branch-uninitialized"
    Invoke-TestGit $publicationFixture @("-c", "protocol.file.allow=always", "clone", "--quiet", $parentRemoteUri, $wrongBranchUninitializedRoot) | Out-Null
    Invoke-TestGit $wrongBranchUninitializedRoot @("switch", "--quiet", "-c", "other") | Out-Null
    Assert-Throws {
        Confirm-WorkflowProtectedRootSubmoduleAfterCleanup $wrongBranchUninitializedRoot "fixture-wrong-branch-uninitialized-post-cleanup" $upstreamRemoteUri | Out-Null
    } @("fixture-wrong-branch-uninitialized-post-cleanup", "Protected root must be clean on local dev") @("not an ancestor of origin/dev") "Post-cleanup verification must not initialize a non-dev protected-root submodule."
    Assert-True (-not (Test-Path -LiteralPath (Join-Path (Join-Path $wrongBranchUninitializedRoot "upstream/opencode") ".git"))) "Wrong-branch post-cleanup verification initialized the protected-root submodule."

    $divergentDevRoot = Join-Path $publicationFixture "protected-root-divergent-dev"
    Invoke-TestGit $publicationFixture @("-c", "protocol.file.allow=always", "clone", "--quiet", $parentRemoteUri, $divergentDevRoot) | Out-Null
    Invoke-TestGit $divergentDevRoot @("config", "user.name", "Workflow Script Tests") | Out-Null
    Invoke-TestGit $divergentDevRoot @("config", "user.email", "workflow-tests@example.invalid") | Out-Null
    Invoke-TestGit $divergentDevRoot @("config", "protocol.file.allow", "always") | Out-Null
    Invoke-TestGit $divergentDevRoot @("submodule", "update", "--init", "--", "upstream/opencode") | Out-Null
    Invoke-TestGit $divergentDevRoot @("reset", "--hard", $parentBase) | Out-Null
    Invoke-TestGit $divergentDevRoot @("submodule", "update", "--init", "--", "upstream/opencode") | Out-Null
    New-TestCommit $divergentDevRoot "local-divergence.txt" "local-divergence" | Out-Null
    $divergentDevSubmodule = Join-Path $divergentDevRoot "upstream/opencode"
    $divergentDevSubmoduleHead = Invoke-TestGit $divergentDevSubmodule @("rev-parse", "HEAD")
    Assert-Throws {
        Confirm-WorkflowProtectedRootSubmoduleAfterCleanup $divergentDevRoot "fixture-divergent-dev-post-cleanup" $upstreamRemoteUri | Out-Null
    } @("fixture-divergent-dev-post-cleanup", "Protected root local dev is not an ancestor of origin/dev") @("must be clean on local dev") "Post-cleanup verification must not align a clean non-ancestor local dev root."
    Assert-Equal $divergentDevSubmoduleHead (Invoke-TestGit $divergentDevSubmodule @("rev-parse", "HEAD")) "Non-ancestor post-cleanup verification mutated an initialized protected-root submodule."

    $divergentDevUninitializedRoot = Join-Path $publicationFixture "protected-root-divergent-dev-uninitialized"
    Invoke-TestGit $publicationFixture @("-c", "protocol.file.allow=always", "clone", "--quiet", $parentRemoteUri, $divergentDevUninitializedRoot) | Out-Null
    Invoke-TestGit $divergentDevUninitializedRoot @("config", "user.name", "Workflow Script Tests") | Out-Null
    Invoke-TestGit $divergentDevUninitializedRoot @("config", "user.email", "workflow-tests@example.invalid") | Out-Null
    Invoke-TestGit $divergentDevUninitializedRoot @("reset", "--hard", $parentBase) | Out-Null
    New-TestCommit $divergentDevUninitializedRoot "local-divergence.txt" "local-divergence" | Out-Null
    Assert-Throws {
        Confirm-WorkflowProtectedRootSubmoduleAfterCleanup $divergentDevUninitializedRoot "fixture-divergent-dev-uninitialized-post-cleanup" $upstreamRemoteUri | Out-Null
    } @("fixture-divergent-dev-uninitialized-post-cleanup", "Protected root local dev is not an ancestor of origin/dev") @("must be clean on local dev") "Post-cleanup verification must not initialize a clean non-ancestor local dev root."
    Assert-True (-not (Test-Path -LiteralPath (Join-Path (Join-Path $divergentDevUninitializedRoot "upstream/opencode") ".git"))) "Non-ancestor post-cleanup verification initialized the protected-root submodule."

    $remoteAheadCommit = New-TestCommit $taskSubmodule "remote-ahead.txt" "remote-ahead"
    Invoke-TestGit $taskSubmodule @("push", "--quiet", "origin", "HEAD:refs/heads/avalonia/publication-fixture") | Out-Null
    Invoke-TestGit $taskSubmodule @("reset", "--hard", $upstreamCandidateTwo) | Out-Null
    $remoteAheadPublication = Publish-WorkflowUpstreamCommit $taskSubmodule $upstreamCandidateTwo "avalonia/publication-fixture" $upstreamRemoteUri "fixture-remote-ahead"
    Assert-True (-not $remoteAheadPublication.Pushed) "Remote-ahead branch containing the exact gitlink should be a publication no-op."
    Assert-Equal "remote branch already contains commit" $remoteAheadPublication.State "Remote-ahead publication state was misclassified."
    Assert-Equal $remoteAheadCommit (Invoke-TestGit $upstreamRemote @("rev-parse", "refs/heads/avalonia/publication-fixture")) "Remote-ahead publication rewound the upstream task branch."

    Invoke-TestGit $upstreamSeed @("switch", "--quiet", "-C", "avalonia/diverged", $upstreamBase) | Out-Null
    New-TestCommit $upstreamSeed "remote-diverged.txt" "remote-diverged" | Out-Null
    Invoke-TestGit $upstreamSeed @("push", "--quiet", "origin", "HEAD:refs/heads/avalonia/diverged") | Out-Null
    Invoke-TestGit $taskSubmodule @("switch", "--quiet", "-C", "avalonia/diverged", $upstreamBase) | Out-Null
    $localDiverged = New-TestCommit $taskSubmodule "local-diverged.txt" "local-diverged"
    Assert-Throws {
        Publish-WorkflowUpstreamCommit $taskSubmodule $localDiverged "avalonia/diverged" $upstreamRemoteUri "fixture-diverged" | Out-Null
    } @("fixture-diverged", "upstream task branch has diverged") @("effective origin push destination", "Git push configuration could widen") "Diverged upstream task branch must block instead of force-publishing."
    Invoke-TestGit $taskSubmodule @("update-ref", "refs/remotes/origin/stale-local-proof", $localDiverged) | Out-Null
    Invoke-TestGit $taskSubmodule @("config", "--unset-all", "remote.origin.fetch") | Out-Null
    Invoke-TestGit $taskSubmodule @("config", "--add", "remote.origin.fetch", "+refs/heads/dev:refs/remotes/origin/dev") | Out-Null
    Assert-Throws {
        Assert-WorkflowSubmoduleBranchesRecoverable $taskSubmodule $upstreamRemoteUri "fixture-unpublished-cleanup-guard" | Out-Null
    } @("fixture-unpublished-cleanup-guard", "Local upstream/opencode branch tips are not reachable from the configured remote") @("Unable to fetch authoritative", "unexpected shape") "Cleanup must ignore stale configured remote-tracking refs and preserve a local upstream branch whose tip is not remotely recoverable."
    Assert-True (Test-WorkflowGitSuccess @("show-ref", "--verify", "--quiet", "refs/heads/avalonia/diverged") $taskSubmodule) "Cleanup recoverability review removed the unpublished local upstream branch."
    Invoke-TestGit $taskSubmodule @("config", "--unset-all", "remote.origin.fetch") | Out-Null
    Invoke-TestGit $taskSubmodule @("config", "--add", "remote.origin.fetch", "+refs/heads/*:refs/remotes/origin/*") | Out-Null
    Invoke-TestGit $taskSubmodule @("switch", "--quiet", "avalonia/publication-fixture") | Out-Null
    Invoke-TestGit $taskSubmodule @("reset", "--hard", $upstreamCandidateTwo) | Out-Null
    Invoke-TestGit $taskSubmodule @("branch", "-D", "avalonia/diverged") | Out-Null
    Assert-Equal "all local upstream branch tips reachable from origin" (Assert-WorkflowSubmoduleBranchesRecoverable $taskSubmodule $upstreamRemoteUri "fixture-published-cleanup-guard") "Cleanup recoverability review did not accept remotely contained local branches."

    $evidenceCleanupRepo = Join-Path $testRoot "live-smoke-cleanup"
    New-Item -ItemType Directory -Path $evidenceCleanupRepo | Out-Null
    & git init --quiet --initial-branch=task $evidenceCleanupRepo
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to initialize Live Smoke cleanup test repository."
    }
    Invoke-TestGit $evidenceCleanupRepo @("config", "user.name", "Workflow Script Tests") | Out-Null
    Invoke-TestGit $evidenceCleanupRepo @("config", "user.email", "workflow-tests@example.invalid") | Out-Null
    New-TestCommit $evidenceCleanupRepo ".gitignore" "artifacts/" | Out-Null
    $publishedEvidenceBase = New-TestCommit $evidenceCleanupRepo "state.txt" "published"
    Invoke-TestGit $evidenceCleanupRepo @("update-ref", "refs/remotes/origin/dev", $publishedEvidenceBase) | Out-Null

    $liveSmokeRoot = Join-Path $evidenceCleanupRepo "artifacts/live-smoke"
    $liveSmokeRun = Join-Path $liveSmokeRoot "run/environment"
    $otherArtifact = Join-Path $evidenceCleanupRepo "artifacts/opencode-sidecars/cache.bin"
    $otherLspArtifact = Join-Path $evidenceCleanupRepo "artifacts/oca-lsp/keep.txt"
    $liveSmokeSiblingArtifact = Join-Path $evidenceCleanupRepo "artifacts/live-smoke-sibling/keep.txt"
    New-Item -ItemType Directory -Path $liveSmokeRun, (Split-Path -Parent $otherArtifact), (Split-Path -Parent $otherLspArtifact), (Split-Path -Parent $liveSmokeSiblingArtifact) -Force | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $liveSmokeRun "auth.json"), "sensitive")
    [System.IO.File]::WriteAllText($otherArtifact, "keep")
    [System.IO.File]::WriteAllText($otherLspArtifact, "keep-lsp")
    [System.IO.File]::WriteAllText($liveSmokeSiblingArtifact, "keep-sibling")

    $externalEvidenceTarget = Join-Path $testRoot "live-smoke-external-target"
    New-Item -ItemType Directory -Path $externalEvidenceTarget | Out-Null
    $externalMarker = Join-Path $externalEvidenceTarget "keep.txt"
    [System.IO.File]::WriteAllText($externalMarker, "keep")
    $evidenceSymlinkCreated = $false
    try {
        [System.IO.Directory]::CreateSymbolicLink((Join-Path $liveSmokeRoot "external-link"), $externalEvidenceTarget) | Out-Null
        $evidenceSymlinkCreated = $true
    }
    catch {
        Write-Host "[workflow-tests:skip] Live Smoke external-link proof unavailable: $($_.Exception.Message)"
    }

    New-TestCommit $evidenceCleanupRepo "state.txt" "not-yet-published" | Out-Null
    Assert-Throws {
        Remove-WorkflowLiveSmokeEvidence $evidenceCleanupRepo | Out-Null
    } @("cleanup-live-smoke", "Task branch tip is not reachable from origin/dev") @("Task worktree is not clean", "link or reparse point") "Live Smoke evidence cleanup must not run before origin/dev contains the task tip."
    Assert-True (Test-Path -LiteralPath $liveSmokeRoot) "Pre-publication cleanup removed Live Smoke evidence."
    if ($evidenceSymlinkCreated) {
        Assert-True (Test-Path -LiteralPath $externalMarker) "Pre-publication cleanup touched external evidence content."
    }

    Invoke-TestGit $evidenceCleanupRepo @("update-ref", "refs/remotes/origin/dev", "HEAD") | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $evidenceCleanupRepo "tracked-dirty.txt"), "tracked")
    Invoke-TestGit $evidenceCleanupRepo @("add", "--", "tracked-dirty.txt") | Out-Null
    Assert-Throws {
        Remove-WorkflowLiveSmokeEvidence $evidenceCleanupRepo | Out-Null
    } @("cleanup-live-smoke", "Task worktree is not clean; refusing sensitive evidence cleanup") @("not reachable from origin/dev", "link or reparse point") "Tracked task-worktree changes must preserve Live Smoke evidence."
    Assert-True (Test-Path -LiteralPath $liveSmokeRoot) "Tracked-dirty cleanup removed Live Smoke evidence."
    Invoke-TestGit $evidenceCleanupRepo @("reset", "--quiet", "HEAD", "--", "tracked-dirty.txt") | Out-Null
    Remove-Item -LiteralPath (Join-Path $evidenceCleanupRepo "tracked-dirty.txt")

    if ($evidenceSymlinkCreated) {
        Assert-Throws {
            Remove-WorkflowLiveSmokeEvidence $evidenceCleanupRepo | Out-Null
        } @("cleanup-live-smoke", "link or reparse point below Live Smoke evidence blocks cleanup") @("not reachable from origin/dev", "Task worktree is not clean") "A Live Smoke descendant symbolic link must preserve the complete evidence tree."
        Assert-True (Test-Path -LiteralPath $liveSmokeRoot) "Descendant-link rejection removed the Live Smoke evidence root."
        Assert-True (Test-Path -LiteralPath $externalMarker) "Descendant-link rejection touched external evidence content."
        Remove-Item -LiteralPath (Join-Path $liveSmokeRoot "external-link")
    }

    $unknownArtifact = Join-Path $evidenceCleanupRepo "unknown.txt"
    [System.IO.File]::WriteAllText($unknownArtifact, "block later cleanup")
    $evidenceCleanupResult = Remove-WorkflowLiveSmokeEvidence $evidenceCleanupRepo
    Assert-Equal "deleted ignored repo-owned sensitive evidence: artifacts/live-smoke" $evidenceCleanupResult "Published Live Smoke cleanup reported the wrong result."
    Assert-True (-not (Test-Path -LiteralPath $liveSmokeRoot)) "Published Live Smoke evidence was not removed."
    Assert-True (Test-Path -LiteralPath (Join-Path $evidenceCleanupRepo "artifacts")) "Live Smoke cleanup removed the ignored artifacts parent."
    Assert-True (Test-Path -LiteralPath $otherArtifact) "Live Smoke cleanup removed an unrelated ignored artifact."
    Assert-Equal "keep" ([System.IO.File]::ReadAllText($otherArtifact)) "Live Smoke cleanup changed an unrelated sidecar artifact."
    Assert-Equal "keep-lsp" ([System.IO.File]::ReadAllText($otherLspArtifact)) "Live Smoke cleanup changed an unrelated LSP artifact."
    Assert-Equal "keep-sibling" ([System.IO.File]::ReadAllText($liveSmokeSiblingArtifact)) "Live Smoke cleanup changed a similarly named sibling artifact."
    Assert-True (Test-Path -LiteralPath $unknownArtifact) "Live Smoke cleanup removed an unrelated untracked artifact."
    if ($evidenceSymlinkCreated) {
        Assert-True (Test-Path -LiteralPath $externalMarker) "Live Smoke cleanup followed a symbolic link outside the task worktree."
    }
    Assert-Throws {
        Assert-WorkflowCleanupArtifactsSafe $evidenceCleanupRepo | Out-Null
    } @("cleanup-artifacts", "Unknown untracked or ignored artifacts are present") @("Nested Git repository metadata", "link or reparse point") "Unknown artifacts must still block worktree removal after sensitive evidence cleanup."
    Assert-Equal "none" (Remove-WorkflowLiveSmokeEvidence $evidenceCleanupRepo) "Absent Live Smoke evidence should be a cleanup no-op."

    $rootEvidenceSymlinkCreated = $false
    try {
        [System.IO.Directory]::CreateSymbolicLink($liveSmokeRoot, $externalEvidenceTarget) | Out-Null
        $rootEvidenceSymlinkCreated = $true
    }
    catch {
        Write-Host "[workflow-tests:skip] Live Smoke root-link proof unavailable: $($_.Exception.Message)"
    }
    if ($rootEvidenceSymlinkCreated) {
        Assert-Throws {
            Remove-WorkflowLiveSmokeEvidence $evidenceCleanupRepo | Out-Null
        } @("cleanup-live-smoke", "Live Smoke evidence target is a link or reparse point") @("not reachable from origin/dev", "Task worktree is not clean") "A Live Smoke root symbolic link must fail closed."
        Assert-True (Test-Path -LiteralPath $liveSmokeRoot) "Root-link rejection removed the Live Smoke link."
        Assert-True (Test-Path -LiteralPath $externalMarker) "Root-link rejection touched external evidence content."
        Assert-True (Test-Path -LiteralPath $otherArtifact) "Root-link rejection removed an artifact sibling."
        Remove-Item -LiteralPath $liveSmokeRoot
    }

    Remove-Item -LiteralPath $unknownArtifact
    $nestedEvidenceRepo = Join-Path $liveSmokeRoot "nested-repository"
    New-Item -ItemType Directory -Path $nestedEvidenceRepo -Force | Out-Null
    & git init --quiet --initial-branch=main $nestedEvidenceRepo
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to initialize nested Live Smoke repository fixture."
    }
    [System.IO.File]::WriteAllText((Join-Path $nestedEvidenceRepo "keep.txt"), "keep")
    Assert-Throws {
        Remove-WorkflowLiveSmokeEvidence $evidenceCleanupRepo | Out-Null
    } @("cleanup-live-smoke", "Nested Git repository metadata blocks Live Smoke cleanup") @("not reachable from origin/dev", "Task worktree is not clean") "Nested Git repositories must block complete Live Smoke evidence deletion."
    Assert-True (Test-Path -LiteralPath (Join-Path $nestedEvidenceRepo ".git")) "Nested Git repository protection was bypassed."

    Remove-Item -LiteralPath $nestedEvidenceRepo -Recurse -Force
    $nestedGitFile = Join-Path $liveSmokeRoot "nested-git-file/.git"
    New-Item -ItemType Directory -Path (Split-Path -Parent $nestedGitFile) -Force | Out-Null
    [System.IO.File]::WriteAllText($nestedGitFile, "gitdir: elsewhere")
    Assert-Throws {
        Remove-WorkflowLiveSmokeEvidence $evidenceCleanupRepo | Out-Null
    } @("cleanup-live-smoke", "Nested Git repository metadata blocks Live Smoke cleanup") @("not reachable from origin/dev", "Task worktree is not clean") "Nested Git metadata files must block complete Live Smoke evidence deletion."
    Assert-True (Test-Path -LiteralPath $nestedGitFile) "Nested Git metadata file protection was bypassed."

    $submoduleSource = Join-Path $testRoot "evidence-submodule-source"
    New-Item -ItemType Directory -Path $submoduleSource | Out-Null
    & git init --quiet --initial-branch=main $submoduleSource
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to initialize Live Smoke submodule source fixture."
    }
    Invoke-TestGit $submoduleSource @("config", "user.name", "Workflow Script Tests") | Out-Null
    Invoke-TestGit $submoduleSource @("config", "user.email", "workflow-tests@example.invalid") | Out-Null
    New-TestCommit $submoduleSource "tracked.txt" "tracked" | Out-Null

    $submoduleEvidenceRepo = Join-Path $testRoot "submodule-evidence"
    New-Item -ItemType Directory -Path $submoduleEvidenceRepo | Out-Null
    & git init --quiet --initial-branch=main $submoduleEvidenceRepo
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to initialize Live Smoke submodule superproject fixture."
    }
    Invoke-TestGit $submoduleEvidenceRepo @("config", "user.name", "Workflow Script Tests") | Out-Null
    Invoke-TestGit $submoduleEvidenceRepo @("config", "user.email", "workflow-tests@example.invalid") | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $submoduleEvidenceRepo ".gitignore"), "artifacts/`n")
    Invoke-TestGit $submoduleEvidenceRepo @("-c", "protocol.file.allow=always", "submodule", "add", "--quiet", $submoduleSource, "upstream/opencode") | Out-Null
    Invoke-TestGit $submoduleEvidenceRepo @("add", "--", ".gitignore", ".gitmodules", "upstream/opencode") | Out-Null
    Invoke-TestGit $submoduleEvidenceRepo @("commit", "--quiet", "-m", "base") | Out-Null
    Invoke-TestGit $submoduleEvidenceRepo @("update-ref", "refs/remotes/origin/dev", "HEAD") | Out-Null

    $submoduleLiveSmoke = Join-Path (Join-Path $submoduleEvidenceRepo "artifacts") "live-smoke"
    New-Item -ItemType Directory -Path $submoduleLiveSmoke -Force | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $submoduleLiveSmoke "evidence.txt"), "sensitive")
    $submoduleRoot = Join-Path $submoduleEvidenceRepo "upstream/opencode"
    $submoduleUnknown = Join-Path $submoduleRoot "unknown.txt"
    [System.IO.File]::WriteAllText($submoduleUnknown, "unknown")

    Assert-Equal "deleted ignored repo-owned sensitive evidence: artifacts/live-smoke" (Remove-WorkflowLiveSmokeEvidence $submoduleEvidenceRepo) "Untracked-only submodule content blocked Live Smoke deletion."
    Assert-True (-not (Test-Path -LiteralPath $submoduleLiveSmoke)) "Untracked-only submodule fixture retained Live Smoke evidence."
    Assert-True (Test-Path -LiteralPath $submoduleUnknown) "Live Smoke cleanup removed unknown submodule content."
    Assert-Throws {
        Assert-WorkflowCleanupArtifactsSafe $submoduleEvidenceRepo | Out-Null
    } @("cleanup-artifacts", "Unknown untracked or ignored artifacts are present") @("Nested Git repository metadata", "link or reparse point") "Unknown submodule artifacts must block final worktree removal."

    Remove-Item -LiteralPath $submoduleUnknown
    [System.IO.File]::WriteAllText((Join-Path $submoduleRoot "tracked.txt"), "modified")
    New-Item -ItemType Directory -Path $submoduleLiveSmoke -Force | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $submoduleLiveSmoke "evidence.txt"), "sensitive")
    Assert-Throws {
        Remove-WorkflowLiveSmokeEvidence $submoduleEvidenceRepo | Out-Null
    } @("cleanup-live-smoke", "Task worktree is not clean; refusing sensitive evidence cleanup") @("not reachable from origin/dev", "link or reparse point") "Tracked submodule changes must preserve Live Smoke evidence."
    Assert-True (Test-Path -LiteralPath $submoduleLiveSmoke) "Tracked submodule changes did not preserve Live Smoke evidence."

    $shallowSource = Join-Path $testRoot "shallow-source"
    New-Item -ItemType Directory -Path $shallowSource | Out-Null
    & git init --quiet --initial-branch=main $shallowSource
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to initialize shallow-source test repository."
    }
    Invoke-TestGit $shallowSource @("config", "user.name", "Workflow Script Tests") | Out-Null
    Invoke-TestGit $shallowSource @("config", "user.email", "workflow-tests@example.invalid") | Out-Null
    $shallowBase = New-TestCommit $shallowSource "base.txt" "shallow-base"
    Invoke-TestGit $shallowSource @("switch", "--quiet", "-c", "dev") | Out-Null
    New-TestCommit $shallowSource "dev.txt" "shallow-dev" | Out-Null
    Invoke-TestGit $shallowSource @("switch", "--quiet", "-c", "task", $shallowBase) | Out-Null
    New-TestCommit $shallowSource "task.txt" "shallow-task" | Out-Null

    $shallowRepo = Join-Path $testRoot "shallow"
    $sourceUri = "file:///" + $shallowSource.Replace('\', '/').TrimStart('/')
    Invoke-TestGit $testRoot @("clone", "--quiet", "--depth", "1", "--branch", "task", $sourceUri, $shallowRepo) | Out-Null
    Invoke-TestGit $shallowRepo @("fetch", "--quiet", "--depth", "1", "origin", "dev:refs/remotes/origin/dev") | Out-Null
    Assert-Throws {
        Get-WorkflowAncestryRelationship $shallowRepo | Out-Null
    } @("ancestry-classification", "Repository history is shallow and neither ancestry direction can be proven") @("Unable to resolve task ref", "Unable to resolve integration ref") "Shallow history with neither ancestry direction proven must fail closed."

    $cleanupFixture = Join-Path $testRoot "submodule-cleanup"
    $cleanupSubmoduleSource = Join-Path $cleanupFixture "submodule-source"
    $cleanupSuperproject = Join-Path $cleanupFixture "superproject"
    $cleanupWorktreeParent = Join-Path $cleanupFixture "worktrees"
    New-Item -ItemType Directory -Path $cleanupSubmoduleSource, $cleanupSuperproject, $cleanupWorktreeParent -Force | Out-Null

    & git init --quiet --initial-branch=main $cleanupSubmoduleSource
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to initialize cleanup submodule source fixture."
    }
    Invoke-TestGit $cleanupSubmoduleSource @("config", "user.name", "Workflow Script Tests") | Out-Null
    Invoke-TestGit $cleanupSubmoduleSource @("config", "user.email", "workflow-tests@example.invalid") | Out-Null
    New-TestCommit $cleanupSubmoduleSource "source.txt" "submodule-source" | Out-Null

    & git init --quiet --initial-branch=dev $cleanupSuperproject
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to initialize cleanup superproject fixture."
    }
    Invoke-TestGit $cleanupSuperproject @("config", "user.name", "Workflow Script Tests") | Out-Null
    Invoke-TestGit $cleanupSuperproject @("config", "user.email", "workflow-tests@example.invalid") | Out-Null
    New-TestCommit $cleanupSuperproject "state.txt" "superproject-base" | Out-Null
    Invoke-TestGit $cleanupSuperproject @("-c", "protocol.file.allow=always", "submodule", "add", "--", $cleanupSubmoduleSource, "upstream/opencode") | Out-Null
    Invoke-TestGit $cleanupSuperproject @("commit", "--quiet", "-m", "add cleanup submodule") | Out-Null
    Invoke-TestGit $cleanupSuperproject @("update-ref", "refs/remotes/origin/dev", "HEAD") | Out-Null

    $cleanupTaskRoot = Join-Path $cleanupWorktreeParent "cleanup-task"
    Invoke-TestGit $cleanupSuperproject @("worktree", "add", "--quiet", "-b", "ai/cleanup-fixture", $cleanupTaskRoot) | Out-Null
    Invoke-TestGit $cleanupTaskRoot @("-c", "protocol.file.allow=always", "submodule", "update", "--init", "--", "upstream/opencode") | Out-Null
    $cleanupTaskSubmodule = Join-Path $cleanupTaskRoot "upstream/opencode"
    Assert-True (Test-Path -LiteralPath (Join-Path $cleanupTaskSubmodule ".git")) "Cleanup fixture submodule was not initialized."
    $cleanupGitlinkBeforeOperations = Invoke-TestGit $cleanupTaskRoot @("rev-parse", "HEAD:upstream/opencode")
    $operationSentinelRoot = Join-Path $cleanupTaskRoot "artifacts/live-smoke"
    $knownArtifactSentinelRoot = Join-Path $cleanupTaskRoot "coverage/known"
    New-Item -ItemType Directory -Path $operationSentinelRoot, $knownArtifactSentinelRoot -Force | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $operationSentinelRoot "evidence.txt"), "private")
    [System.IO.File]::WriteAllText((Join-Path $knownArtifactSentinelRoot "sentinel.txt"), "known")

    foreach ($operationEntry in $expectedOperationEntries) {
        foreach ($operationRole in @("parent", "submodule")) {
            $operationRepo = if ($operationRole -eq "parent") { $cleanupTaskRoot } else { $cleanupTaskSubmodule }
            $operationPath = Invoke-TestGit $operationRepo @("rev-parse", "--path-format=absolute", "--git-path", $operationEntry)
            if ($operationEntry -in @("rebase-merge", "rebase-apply", "sequencer", "NOTES_MERGE_WORKTREE")) {
                New-Item -ItemType Directory -Path $operationPath -Force | Out-Null
            }
            else {
                New-Item -ItemType Directory -Path ([System.IO.Path]::GetDirectoryName($operationPath)) -Force | Out-Null
                [System.IO.File]::WriteAllText($operationPath, "fixture")
            }

            Assert-Throws {
                Assert-WorkflowCleanupOperationState $cleanupTaskRoot "fixture-$operationRole-$operationEntry" | Out-Null
            } @("fixture-$operationRole-$operationEntry", "Repository has Git operation state", "operationEntry: $operationEntry") @("Unknown untracked or ignored artifacts", "Tracked files exist") "Operation entry '$operationEntry' in $operationRole repository did not block aggregate cleanup."
            Assert-True (Test-Path -LiteralPath $operationPath) "Operation rejection removed '$operationEntry' from the $operationRole repository."
            Assert-True (Test-Path -LiteralPath (Join-Path $operationSentinelRoot "evidence.txt")) "Operation rejection removed the Live Smoke sentinel."
            Assert-True (Test-Path -LiteralPath (Join-Path $knownArtifactSentinelRoot "sentinel.txt")) "Operation rejection removed the known-artifact sentinel."
            Assert-True (Test-WorkflowRegisteredWorktree $cleanupSuperproject $cleanupTaskRoot) "Operation rejection removed worktree registration."
            Assert-True (Test-WorkflowGitSuccess @("show-ref", "--verify", "--quiet", "refs/heads/ai/cleanup-fixture") $cleanupSuperproject) "Operation rejection removed the task branch."
            Assert-Equal $cleanupGitlinkBeforeOperations (Invoke-TestGit $cleanupTaskRoot @("rev-parse", "HEAD:upstream/opencode")) "Operation rejection changed the parent gitlink."
            Assert-Equal "" (Invoke-TestGit $cleanupTaskRoot @("status", "--short", "--untracked-files=no", "--ignore-submodules=untracked")) "Operation marker changed parent tracked status."
            Assert-Equal "" (Invoke-TestGit $cleanupTaskSubmodule @("status", "--short", "--untracked-files=no")) "Operation marker changed submodule tracked status."
            Remove-Item -LiteralPath $operationPath -Recurse -Force
        }
    }

    foreach ($negativeEntry in @("ORIG_HEAD", "FETCH_HEAD")) {
        $negativePath = Invoke-TestGit $cleanupTaskRoot @("rev-parse", "--path-format=absolute", "--git-path", $negativeEntry)
        [System.IO.File]::WriteAllText($negativePath, (Invoke-TestGit $cleanupTaskRoot @("rev-parse", "HEAD")) + [Environment]::NewLine)
    }
    $negativeMessagePath = Invoke-TestGit $cleanupTaskRoot @("rev-parse", "--path-format=absolute", "--git-path", "COMMIT_EDITMSG")
    [System.IO.File]::WriteAllText($negativeMessagePath, "negative control")
    Add-Content -LiteralPath (Join-Path $cleanupTaskRoot "state.txt") -Value "stash control"
    Invoke-TestGit $cleanupTaskRoot @("stash", "push", "--quiet", "-m", "operation-negative-control") | Out-Null
    Assert-True (Test-WorkflowGitSuccess @("show-ref", "--verify", "--quiet", "refs/stash") $cleanupTaskRoot) "Negative-control fixture did not create an ordinary stash ref."
    Assert-WorkflowCleanupOperationState $cleanupTaskRoot "fixture-negative-operation-controls"
    Assert-True (Test-Path -LiteralPath (Join-Path $operationSentinelRoot "evidence.txt")) "Negative controls removed the Live Smoke sentinel."
    Assert-True (Test-Path -LiteralPath (Join-Path $knownArtifactSentinelRoot "sentinel.txt")) "Negative controls removed the known-artifact sentinel."

    Remove-Item -LiteralPath (Join-Path $cleanupTaskRoot "artifacts") -Recurse -Force
    Remove-Item -LiteralPath (Join-Path $cleanupTaskRoot "coverage") -Recurse -Force
    $cleanupSubmoduleTree = Invoke-TestGit $cleanupTaskSubmodule @("rev-parse", "HEAD^{tree}")
    $cleanupSubmoduleHead = Invoke-TestGit $cleanupTaskSubmodule @("rev-parse", "HEAD")
    $cleanupSubmoduleOther = "same-tree merge fixture" | & git -C $cleanupTaskSubmodule -c user.name="Workflow Script Tests" -c user.email="workflow-tests@example.invalid" commit-tree $cleanupSubmoduleTree -p $cleanupSubmoduleHead
    if ($LASTEXITCODE -ne 0) {
        throw "Unable to create clean-index active-merge submodule fixture."
    }
    Invoke-TestGit $cleanupTaskSubmodule @("merge", "--quiet", "--no-ff", "--no-commit", $cleanupSubmoduleOther.Trim()) | Out-Null
    Assert-Equal "" (Invoke-TestGit $cleanupTaskSubmodule @("status", "--short")) "Active-merge submodule fixture must have a clean index."
    Assert-Throws {
        Assert-WorkflowCleanupOperationState $cleanupTaskRoot "fixture-cleanup-operation-state" | Out-Null
    } @("fixture-cleanup-operation-state-submodule", "Repository has Git operation state", "operationEntry: MERGE_HEAD") @("tracked changes", "Unknown untracked or ignored artifacts") "Clean-index initialized-submodule active merge must block cleanup."
    Assert-True (Test-WorkflowGitSuccess @("rev-parse", "--verify", "--quiet", "MERGE_HEAD") $cleanupTaskSubmodule) "Operation-state rejection removed active submodule merge provenance."
    Invoke-TestGit $cleanupTaskSubmodule @("merge", "--abort") | Out-Null
    Invoke-TestGit $cleanupTaskRoot @("submodule", "deinit", "-f", "--", "upstream/opencode") | Out-Null

    $cleanupResult = Remove-WorkflowTaskWorktree $cleanupTaskRoot $cleanupSuperproject $true
    Assert-True $cleanupResult.Removed "Guarded cleanup did not remove the initialized-submodule worktree."
    Assert-True $cleanupResult.UsedForce "Initialized-submodule cleanup did not exercise the guarded Git force fallback."
    Assert-True (-not (Test-Path -LiteralPath $cleanupTaskRoot)) "Guarded cleanup left the task worktree directory behind."
    Assert-True (-not (Test-WorkflowRegisteredWorktree $cleanupSuperproject $cleanupTaskRoot)) "Guarded cleanup left task worktree metadata registered."

    $rootVerification = Confirm-WorkflowProtectedRootSubmoduleAfterCleanup $cleanupSuperproject "post-cleanup-root-submodule" $cleanupSubmoduleSource
    Assert-Equal "clean; upstream/opencode aligned" $rootVerification "Protected-root submodule verification did not succeed after cleanup."
    $rootSubmoduleStatus = Invoke-TestGit $cleanupSuperproject @("submodule", "status", "--", "upstream/opencode")
    Assert-True ($rootSubmoduleStatus.StartsWith(" ")) "Protected-root submodule was not initialized and aligned after cleanup verification."

    $residualRoot = Join-Path $cleanupWorktreeParent "physical-residual"
    New-Item -ItemType Directory -Path $residualRoot | Out-Null
    $successfulGitResult = [pscustomobject]@{
        ExitCode = 0
        Output = ""
        Command = "git worktree remove --force physical-residual"
        WorkingDirectory = $cleanupSuperproject
    }
    $residualOutcome = Get-WorkflowWorktreeRemovalOutcome $successfulGitResult $residualRoot $cleanupSuperproject $true
    Assert-True (-not $residualOutcome.Removed) "A physical residual was incorrectly classified as a removed worktree."
    Assert-True $residualOutcome.PathStillExists "Physical residual outcome did not report the remaining directory."
    Assert-True (-not $residualOutcome.StillRegistered) "Unregistered physical residual was incorrectly reported as registered."
    Remove-Item -LiteralPath $residualRoot

    $alreadyAbsentRoot = Join-Path $cleanupWorktreeParent "already-absent"
    $alreadyAbsentOutcome = Get-WorkflowWorktreeRemovalOutcome $successfulGitResult $alreadyAbsentRoot $cleanupSuperproject $false
    Assert-True $alreadyAbsentOutcome.Removed "An absent path with no retained registration was not classified as a completed prior guarded removal."
    Assert-True ($alreadyAbsentOutcome.PathStillExists -eq $false) "Absent unregistered outcome incorrectly reported a physical path."
    Assert-True ($alreadyAbsentOutcome.StillRegistered -eq $false) "Absent unregistered outcome incorrectly reported retained registration."

    $initializedLockedRoot = Join-Path $cleanupWorktreeParent "initialized-locked"
    Invoke-TestGit $cleanupSuperproject @("worktree", "add", "--quiet", "-b", "ai/initialized-locked", $initializedLockedRoot) | Out-Null
    Invoke-TestGit $initializedLockedRoot @("-c", "protocol.file.allow=always", "submodule", "update", "--init", "--", "upstream/opencode") | Out-Null
    Invoke-TestGit $cleanupSuperproject @("worktree", "lock", "--reason", "workflow-test", $initializedLockedRoot) | Out-Null
    Invoke-TestGit $initializedLockedRoot @("submodule", "deinit", "-f", "--", "upstream/opencode") | Out-Null
    $initializedLockedResult = Remove-WorkflowTaskWorktree $initializedLockedRoot $cleanupSuperproject $true
    Assert-True (-not $initializedLockedResult.Removed) "A locked initialized-submodule worktree was unexpectedly removed."
    Assert-True $initializedLockedResult.UsedForce "Locked initialized-submodule cleanup did not make its single eligible force attempt."
    Assert-True $initializedLockedResult.PathStillExists "Locked initialized-submodule cleanup removed the physical path."
    Assert-True $initializedLockedResult.StillRegistered "Locked initialized-submodule cleanup removed worktree registration."
    $removalBlockerOutput = @()
    $removalBlockerThrown = $false
    try {
        & {
            Complete-WorkflowTaskWorktreeRemovalAttempt $initializedLockedResult $initializedLockedRoot $cleanupSuperproject $cleanupWorktreeParent "cleanup-worktree-remove" $cleanupSubmoduleSource
        } *>&1 | ForEach-Object { $removalBlockerOutput += $_.ToString() }
    }
    catch {
        $removalBlockerThrown = $true
        $removalBlockerOutput += $_.Exception.Message
    }
    Assert-True $removalBlockerThrown "Failed initialized-submodule removal did not emit a final blocker after root verification."
    $removalBlockerText = $removalBlockerOutput -join [Environment]::NewLine
    Assert-True $removalBlockerText.Contains("command:") "Final removal blocker omitted the Git command evidence."
    Assert-True $removalBlockerText.Contains("exitCode:") "Final removal blocker omitted the Git exit-code evidence."
    Assert-True $removalBlockerText.Contains("pathStillExists: True") "Final removal blocker omitted physical-path evidence."
    Assert-True $removalBlockerText.Contains("stillRegistered: True") "Final removal blocker omitted registration evidence."
    Assert-True $removalBlockerText.Contains("rootVerification: clean; upstream/opencode aligned") "Final removal blocker omitted successful protected-root verification evidence."
    $failedRemovalRootStatus = Invoke-TestGit $cleanupSuperproject @("submodule", "status", "--", "upstream/opencode")
    Assert-True ($failedRemovalRootStatus.StartsWith(" ")) "Protected-root verification did not restore alignment before the removal blocker."
    Invoke-TestGit $cleanupSuperproject @("worktree", "unlock", $initializedLockedRoot) | Out-Null
    Invoke-TestGit $cleanupSuperproject @("worktree", "remove", "--force", $initializedLockedRoot) | Out-Null

    $staleRegistrationRoot = Join-Path $cleanupWorktreeParent "stale-registration"
    Invoke-TestGit $cleanupSuperproject @("worktree", "add", "--quiet", "-b", "ai/stale-registration", $staleRegistrationRoot) | Out-Null
    $staleRegistrationTip = Invoke-TestGit $staleRegistrationRoot @("rev-parse", "HEAD")
    $staleRegistrationAdmin = Invoke-TestGit $staleRegistrationRoot @("rev-parse", "--path-format=absolute", "--git-dir")
    $staleOperationPath = Invoke-TestGit $staleRegistrationRoot @("rev-parse", "--path-format=absolute", "--git-path", "rebase-merge")
    New-Item -ItemType Directory -Path $staleOperationPath -Force | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $staleOperationPath "head-name"), "refs/heads/ai/stale-registration")
    Get-ChildItem -LiteralPath $staleRegistrationAdmin -Force -Recurse | ForEach-Object { $_.LastWriteTimeUtc = [DateTime]::UtcNow.AddDays(-120) }
    (Get-Item -LiteralPath $staleRegistrationAdmin).LastWriteTimeUtc = [DateTime]::UtcNow.AddDays(-120)
    Invoke-TestGit $cleanupSuperproject @("config", "gc.worktreePruneExpire", "now") | Out-Null
    Remove-Item -LiteralPath $staleRegistrationRoot -Recurse -Force
    $staleRegistrationResult = Get-WorkflowWorktreeRemovalOutcome $successfulGitResult $staleRegistrationRoot $cleanupSuperproject $false
    Assert-True (-not $staleRegistrationResult.Removed) "An absent path with retained worktree registration was incorrectly classified as removed."
    Assert-True ($staleRegistrationResult.PathStillExists -eq $false) "Stale-registration fixture unexpectedly retained its physical path."
    Assert-True $staleRegistrationResult.StillRegistered "Aged operation-bearing worktree registration was unexpectedly pruned."
    Assert-True (Test-Path -LiteralPath $staleOperationPath) "Absent-path outcome inspection removed recognized operation provenance."
    Assert-True (Test-WorkflowRegisteredWorktree $cleanupSuperproject $staleRegistrationRoot) "Absent-path outcome inspection removed worktree registration."
    Assert-True (Test-WorkflowGitSuccess @("show-ref", "--verify", "--quiet", "refs/heads/ai/stale-registration") $cleanupSuperproject) "Absent-path outcome inspection removed the task branch."
    Assert-Equal $staleRegistrationTip (Invoke-TestGit $cleanupSuperproject @("rev-parse", "refs/heads/ai/stale-registration")) "Absent-path outcome inspection changed task-branch provenance."
    Assert-Throws {
        Complete-WorkflowTaskWorktreeRemovalAttempt $staleRegistrationResult $staleRegistrationRoot $cleanupSuperproject $cleanupWorktreeParent "cleanup-worktree-remove" $cleanupSubmoduleSource | Out-Null
    } @("cleanup-worktree-remove", "did not satisfy removal postconditions", "stillRegistered: True") @("Protected-root state is not clean", "path identity") "Stale worktree registration must block cleanup completion and branch deletion."
    Invoke-TestGit $cleanupSuperproject @("worktree", "prune", "--expire", "now") | Out-Null
    Invoke-TestGit $cleanupSuperproject @("config", "--unset-all", "gc.worktreePruneExpire") | Out-Null

    $forceIneligibleRoot = Join-Path $cleanupWorktreeParent "force-ineligible"
    Invoke-TestGit $cleanupSuperproject @("worktree", "add", "--quiet", "-b", "ai/force-ineligible", $forceIneligibleRoot) | Out-Null
    Invoke-TestGit $cleanupSuperproject @("worktree", "lock", "--reason", "workflow-test", $forceIneligibleRoot) | Out-Null
    $forceIneligibleResult = Remove-WorkflowTaskWorktree $forceIneligibleRoot $cleanupSuperproject $false
    Assert-True (-not $forceIneligibleResult.Removed) "Force-ineligible cleanup unexpectedly removed a locked worktree."
    Assert-True (-not $forceIneligibleResult.UsedForce) "Force-ineligible cleanup attempted Git force removal."
    Assert-True (Test-Path -LiteralPath $forceIneligibleRoot) "Force-ineligible cleanup removed the worktree directory."
    Assert-True (Test-WorkflowRegisteredWorktree $cleanupSuperproject $forceIneligibleRoot) "Force-ineligible cleanup removed worktree registration."
    Invoke-TestGit $cleanupSuperproject @("worktree", "unlock", $forceIneligibleRoot) | Out-Null
    Invoke-TestGit $cleanupSuperproject @("worktree", "remove", "--force", $forceIneligibleRoot) | Out-Null

    $repoDrive = $null
    if ([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) {
        $repoPathRoot = [System.IO.Path]::GetPathRoot($repoRoot)
        if ($repoPathRoot -match '^[A-Za-z]:\\$') {
            try {
                $repoDrive = New-Object -TypeName System.IO.DriveInfo -ArgumentList $repoPathRoot
            }
            catch {
                Write-Host "[workflow-tests:skip] Fixed-drive inspection unavailable: $($_.Exception.Message)"
            }
        }
    }
    $canRunNtfsPathTests = $null -ne $repoDrive -and $repoDrive.DriveType -eq [System.IO.DriveType]::Fixed
    if ($canRunNtfsPathTests) {
        $junctionEvidenceRepo = Join-Path $testRoot "junction-evidence"
        New-Item -ItemType Directory -Path $junctionEvidenceRepo | Out-Null
        & git init --quiet --initial-branch=main $junctionEvidenceRepo
        if ($LASTEXITCODE -ne 0) {
            throw "Unable to initialize junction Live Smoke repository fixture."
        }
        Invoke-TestGit $junctionEvidenceRepo @("config", "user.name", "Workflow Script Tests") | Out-Null
        Invoke-TestGit $junctionEvidenceRepo @("config", "user.email", "workflow-tests@example.invalid") | Out-Null
        [System.IO.File]::WriteAllText((Join-Path $junctionEvidenceRepo ".gitignore"), "artifacts/`n")
        Invoke-TestGit $junctionEvidenceRepo @("add", "--", ".gitignore") | Out-Null
        Invoke-TestGit $junctionEvidenceRepo @("commit", "--quiet", "-m", "base") | Out-Null
        Invoke-TestGit $junctionEvidenceRepo @("update-ref", "refs/remotes/origin/dev", "HEAD") | Out-Null

        $junctionExternalTarget = Join-Path $testRoot "junction-evidence-external"
        $junctionExternalMarker = Join-Path $junctionExternalTarget "keep.txt"
        $junctionSiblingArtifact = Join-Path $junctionEvidenceRepo "artifacts/opencode-sidecars/keep.txt"
        New-Item -ItemType Directory -Path $junctionExternalTarget | Out-Null
        New-Item -ItemType Directory -Path (Split-Path -Parent $junctionSiblingArtifact) -Force | Out-Null
        [System.IO.File]::WriteAllText($junctionExternalMarker, "keep")
        [System.IO.File]::WriteAllText($junctionSiblingArtifact, "keep-sibling")
        $junctionEvidencePath = Join-Path (Join-Path $junctionEvidenceRepo "artifacts") "live-smoke"
        New-Item -ItemType Directory -Path $junctionEvidencePath -Force | Out-Null
        $junctionEvidenceLink = Join-Path $junctionEvidencePath "external-junction"
        & cmd /c mklink /J $junctionEvidenceLink $junctionExternalTarget | Out-Null
        if ($LASTEXITCODE -ne 0) {
            throw "Unable to create Live Smoke junction test fixture."
        }
        $junctions.Add($junctionEvidenceLink)

        Assert-Throws {
            Remove-WorkflowLiveSmokeEvidence $junctionEvidenceRepo | Out-Null
        } @("cleanup-live-smoke", "link or reparse point below Live Smoke evidence blocks cleanup") @("not reachable from origin/dev", "Task worktree is not clean") "A Live Smoke descendant junction must fail closed."
        Assert-True (Test-Path -LiteralPath $junctionEvidencePath) "Descendant-junction rejection removed the Live Smoke evidence root."
        Assert-True (Test-Path -LiteralPath $junctionExternalMarker) "Descendant-junction rejection touched the external target."
        Assert-True (Test-Path -LiteralPath $junctionSiblingArtifact) "Descendant-junction rejection removed an artifact sibling."
        & cmd /c rmdir $junctionEvidenceLink | Out-Null
        if ($LASTEXITCODE -ne 0) {
            throw "Unable to remove the descendant junction fixture after rejection proof."
        }
        Remove-Item -LiteralPath $junctionEvidencePath -Recurse -Force

        & cmd /c mklink /J $junctionEvidencePath $junctionExternalTarget | Out-Null
        if ($LASTEXITCODE -ne 0) {
            throw "Unable to create Live Smoke root-junction test fixture."
        }
        $junctions.Add($junctionEvidencePath)
        Assert-Throws {
            Remove-WorkflowLiveSmokeEvidence $junctionEvidenceRepo | Out-Null
        } @("cleanup-live-smoke", "Live Smoke evidence target is a link or reparse point") @("not reachable from origin/dev", "Task worktree is not clean") "A Live Smoke root junction must fail closed."
        Assert-True (Test-Path -LiteralPath $junctionEvidencePath) "Root-junction rejection removed the junction."
        Assert-True (Test-Path -LiteralPath $junctionExternalMarker) "Root-junction rejection touched the external target."
        Assert-True (Test-Path -LiteralPath $junctionSiblingArtifact) "Root-junction rejection removed an artifact sibling."

        $worktreeParent = Join-Path $testRoot "worktrees"
        $protectedRoot = Join-Path $testRoot "protected"
        New-Item -ItemType Directory -Path $worktreeParent, $protectedRoot | Out-Null

        $ordinary = Join-Path $worktreeParent "ordinary"
        New-Item -ItemType Directory -Path $ordinary | Out-Null
        $resolvedOrdinary = Resolve-WorkflowWindowsCleanupTargetIdentity $ordinary $worktreeParent $protectedRoot
        Assert-True ($resolvedOrdinary.StartsWith('\\?\')) "Ordinary Windows cleanup target did not return a resolved device path."

        $missing = Join-Path $worktreeParent "missing"
        Assert-Equal $null (Resolve-WorkflowWindowsCleanupTargetIdentity $missing $worktreeParent $protectedRoot) "Missing cleanup target should be an explicit no-op."

        $nested = Join-Path $ordinary "nested"
        New-Item -ItemType Directory -Path $nested | Out-Null
        Assert-Throws {
            Resolve-WorkflowWindowsCleanupTargetIdentity $nested $worktreeParent $protectedRoot | Out-Null
        } @("cleanup-path-identity", "Raw cleanup target must be a direct child") @("reparse point", "overlaps the protected root") "Nested cleanup target must fail the direct-child guard."

        $longLeaf = "long-" + ("x" * 180)
        $longTarget = Join-Path $worktreeParent $longLeaf
        New-Item -ItemType Directory -Path $longTarget | Out-Null
        $resolvedLongTarget = Resolve-WorkflowWindowsCleanupTargetIdentity $longTarget $worktreeParent $protectedRoot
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
            Resolve-WorkflowWindowsCleanupTargetIdentity $junction $worktreeParent $protectedRoot | Out-Null
        } @("cleanup-path-identity", "Raw cleanup target is a reparse point") @("direct child", "overlaps the protected root") "Reparse-point cleanup target must fail closed."

        $symbolicLink = Join-Path $worktreeParent "symbolic-link"
        $symbolicLinkCreated = $false
        try {
            New-Item -ItemType SymbolicLink -Path $symbolicLink -Target $junctionTarget -ErrorAction Stop | Out-Null
            $symbolicLinkCreated = $true
        }
        catch {
            Write-Host "Skipping symbolic-link path-identity test because this Windows runner cannot create symbolic links."
        }
        if ($symbolicLinkCreated) {
            $junctions.Add($symbolicLink)
            Assert-Throws {
                Resolve-WorkflowWindowsCleanupTargetIdentity $symbolicLink $worktreeParent $protectedRoot | Out-Null
            } @("cleanup-path-identity", "Raw cleanup target is a reparse point") @("direct child", "overlaps the protected root") "Symbolic-link cleanup target must fail closed."
        }

        $aliasedParent = Join-Path $testRoot "aliased-parent"
        & cmd /c mklink /J $aliasedParent $protectedRoot | Out-Null
        if ($LASTEXITCODE -ne 0) {
            throw "Unable to create parent-junction test fixture."
        }
        $junctions.Add($aliasedParent)
        $protectedChild = Join-Path $protectedRoot "protected-child"
        New-Item -ItemType Directory -Path $protectedChild | Out-Null
        Assert-Throws {
            Resolve-WorkflowWindowsCleanupTargetIdentity (Join-Path $aliasedParent "protected-child") $aliasedParent $protectedRoot | Out-Null
        } @("cleanup-path-identity", "Resolved cleanup target overlaps the protected root") @("Raw cleanup target is a reparse point", "Raw cleanup target must be a direct child") "Parent alias into the protected root must fail closed."
    }
    elseif ([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) {
        Write-Host "Skipping NTFS path-identity tests because the checkout is not on an authorized fixed Windows drive."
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
