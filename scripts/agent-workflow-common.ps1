Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$script:AgentWorkflowDefaultWorktreeParent = "C:\Users\operator\source\repos\worktrees"
$script:AgentWorkflowDefaultProtectedRoot = "C:\Users\operator\source\repos\OpenCodeAvalonia"
$script:AgentWorkflowDefaultParentRemote = "https://github.com/Simoyd/OpenCodeAvalonia.git"
$script:AgentWorkflowDefaultSubmoduleRemote = "https://github.com/Simoyd/opencode.git"
$script:AgentWorkflowRemoteProofNamespace = "refs/agent-workflow/origin-heads"
$script:WorkflowGitOperationEntries = @(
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

function Write-WorkflowStep {
    param([string]$Message)
    Write-Host "[agent-workflow] $Message"
}

function Write-WorkflowSuccess {
    param([string]$Message)
    Write-Host "[agent-workflow:ok] $Message"
}

function Stop-Workflow {
    param(
        [string]$Stage,
        [string]$Message,
        [hashtable]$Details = @{}
    )

    Write-Host "[agent-workflow:blocked] stage: $Stage"
    Write-Host "[agent-workflow:blocked] reason: $Message"
    foreach ($key in ($Details.Keys | Sort-Object)) {
        $value = $Details[$key]
        if ($null -eq $value) {
            $value = "<null>"
        }
        Write-Host "[agent-workflow:blocked] ${key}: $value"
    }

    throw "Agent workflow blocked at '$Stage': $Message"
}

function ConvertTo-FullPath {
    param([string]$Path)
    return [System.IO.Path]::GetFullPath($Path.Trim().Trim('"'))
}

function Test-PathEqual {
    param(
        [string]$Left,
        [string]$Right
    )

    return [string]::Equals((ConvertTo-FullPath $Left).TrimEnd('\'), (ConvertTo-FullPath $Right).TrimEnd('\'), [System.StringComparison]::OrdinalIgnoreCase)
}

function Test-PathUnder {
    param(
        [string]$Child,
        [string]$Parent
    )

    $childPath = (ConvertTo-FullPath $Child).TrimEnd('\') + '\'
    $parentPath = (ConvertTo-FullPath $Parent).TrimEnd('\') + '\'
    return $childPath.StartsWith($parentPath, [System.StringComparison]::OrdinalIgnoreCase)
}

function Initialize-WorkflowWindowsPathIdentity {
    if (-not [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) {
        Stop-Workflow "windows-path-identity" "Resolved Windows path identity is available only on Windows."
    }

    $existingType = "OpenCodeAvalonia.Workflow.WindowsPathIdentity" -as [type]
    if ($null -ne $existingType) {
        return
    }

    $source = @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace OpenCodeAvalonia.Workflow
{
    public static class WindowsPathIdentity
    {
        private const uint ShareReadWriteDelete = 0x00000001 | 0x00000002 | 0x00000004;
        private const uint OpenExisting = 3;
        private const uint FileFlagBackupSemantics = 0x02000000;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFileW(
            string fileName,
            uint desiredAccess,
            uint shareMode,
            IntPtr securityAttributes,
            uint creationDisposition,
            uint flagsAndAttributes,
            IntPtr templateFile);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFinalPathNameByHandleW(
            SafeFileHandle file,
            StringBuilder filePath,
            uint filePathLength,
            uint flags);

        public static string GetFinalDirectoryPath(string path)
        {
            using (SafeFileHandle handle = CreateFileW(
                path,
                0,
                ShareReadWriteDelete,
                IntPtr.Zero,
                OpenExisting,
                FileFlagBackupSemantics,
                IntPtr.Zero))
            {
                if (handle.IsInvalid)
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to open directory for resolved-identity validation.");
                }

                uint capacity = 512;
                while (true)
                {
                    StringBuilder result = new StringBuilder((int)capacity);
                    uint length = GetFinalPathNameByHandleW(handle, result, capacity, 0);
                    if (length == 0)
                    {
                        throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to resolve final directory path.");
                    }

                    if (length < capacity)
                    {
                        return result.ToString();
                    }

                    capacity = length + 1;
                }
            }
        }
    }
}
'@

    Add-Type -TypeDefinition $source -Language CSharp | Out-Null
}

function ConvertFrom-WorkflowWindowsDevicePath {
    param([string]$Path)

    if ($Path.StartsWith('\\?\UNC\', [System.StringComparison]::OrdinalIgnoreCase)) {
        return '\\' + $Path.Substring(8)
    }
    if ($Path.StartsWith('\\?\', [System.StringComparison]::OrdinalIgnoreCase)) {
        return $Path.Substring(4)
    }

    return $Path
}

function Resolve-WorkflowWindowsCleanupTargetIdentity {
    param(
        [string]$TaskRoot,
        [string]$WorktreeParent,
        [string]$ProtectedRoot,
        [string]$Stage = "cleanup-path-identity"
    )

    if (-not [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) {
        Stop-Workflow $Stage "Resolved Windows cleanup-target identity is available only on Windows."
    }

    $lexicalTaskRoot = (ConvertTo-FullPath $TaskRoot).TrimEnd('\')
    $lexicalParent = (ConvertTo-FullPath $WorktreeParent).TrimEnd('\')
    if (-not (Test-Path -LiteralPath $lexicalTaskRoot)) {
        return $null
    }
    if (-not (Test-Path -LiteralPath $lexicalTaskRoot -PathType Container)) {
        Stop-Workflow $Stage "Raw cleanup target is not a directory." @{
            taskRoot = $lexicalTaskRoot
        }
    }

    $actualLexicalParent = [System.IO.Path]::GetDirectoryName($lexicalTaskRoot)
    if (-not [string]::Equals($actualLexicalParent, $lexicalParent, [System.StringComparison]::OrdinalIgnoreCase)) {
        Stop-Workflow $Stage "Raw cleanup target must be a direct child of the configured worktree parent." @{
            taskRoot = $lexicalTaskRoot
            worktreeParent = $lexicalParent
        }
    }

    $attributes = [System.IO.File]::GetAttributes($lexicalTaskRoot)
    if (($attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0) {
        Stop-Workflow $Stage "Raw cleanup target is a reparse point; refusing recursive deletion." @{
            taskRoot = $lexicalTaskRoot
            attributes = $attributes
        }
    }

    Initialize-WorkflowWindowsPathIdentity
    try {
        $resolvedTaskDevicePath = [OpenCodeAvalonia.Workflow.WindowsPathIdentity]::GetFinalDirectoryPath($lexicalTaskRoot)
        $resolvedParentDevicePath = [OpenCodeAvalonia.Workflow.WindowsPathIdentity]::GetFinalDirectoryPath($lexicalParent)
        $resolvedProtectedDevicePath = [OpenCodeAvalonia.Workflow.WindowsPathIdentity]::GetFinalDirectoryPath((ConvertTo-FullPath $ProtectedRoot))
    }
    catch {
        Stop-Workflow $Stage "Unable to prove resolved path identity before raw recursive deletion." @{
            taskRoot = $lexicalTaskRoot
            worktreeParent = $lexicalParent
            protectedRoot = $ProtectedRoot
            error = $_.Exception.Message
        }
    }

    $resolvedTask = (ConvertFrom-WorkflowWindowsDevicePath $resolvedTaskDevicePath).TrimEnd('\')
    $resolvedParent = (ConvertFrom-WorkflowWindowsDevicePath $resolvedParentDevicePath).TrimEnd('\')
    $resolvedProtected = (ConvertFrom-WorkflowWindowsDevicePath $resolvedProtectedDevicePath).TrimEnd('\')
    $actualResolvedParent = [System.IO.Path]::GetDirectoryName($resolvedTask)

    if (-not [string]::Equals($actualResolvedParent, $resolvedParent, [System.StringComparison]::OrdinalIgnoreCase)) {
        Stop-Workflow $Stage "Resolved cleanup target is not a direct child of the resolved worktree parent." @{
            taskRoot = $lexicalTaskRoot
            resolvedTaskRoot = $resolvedTask
            resolvedWorktreeParent = $resolvedParent
        }
    }

    if ((Test-PathEqual $resolvedTask $resolvedProtected) -or
        (Test-PathUnder $resolvedTask $resolvedProtected) -or
        (Test-PathUnder $resolvedProtected $resolvedTask)) {
        Stop-Workflow $Stage "Resolved cleanup target overlaps the protected root; refusing recursive deletion." @{
            resolvedTaskRoot = $resolvedTask
            resolvedProtectedRoot = $resolvedProtected
        }
    }

    return $resolvedTaskDevicePath
}

function Resolve-WorkflowGit {
    $git = Get-Command git -ErrorAction SilentlyContinue
    if ($null -eq $git -or [string]::IsNullOrWhiteSpace($git.Source)) {
        Stop-Workflow "tool-resolution" "Required tool 'git' was not found on PATH."
    }

    return $git.Source
}

function Invoke-WorkflowNative {
    param(
        [string]$FilePath,
        [string[]]$Arguments,
        [string]$WorkingDirectory,
        [string]$Stage,
        [string]$FailureMessage
    )

    $previousLocation = Get-Location
    $previousErrorActionPreference = $ErrorActionPreference
    try {
        Set-Location -LiteralPath $WorkingDirectory
        $ErrorActionPreference = "Continue"
        $output = & $FilePath @Arguments 2>&1
        $exitCode = $LASTEXITCODE
        if ($exitCode -ne 0) {
            Stop-Workflow $Stage $FailureMessage @{
                command = "$FilePath $($Arguments -join ' ')"
                workingDirectory = $WorkingDirectory
                exitCode = $exitCode
                output = ($output -join [Environment]::NewLine)
            }
        }

        return ($output -join [Environment]::NewLine).Trim()
    }
    finally {
        $ErrorActionPreference = $previousErrorActionPreference
        Set-Location $previousLocation
    }
}

function Invoke-WorkflowNativeResult {
    param(
        [string]$FilePath,
        [string[]]$Arguments,
        [string]$WorkingDirectory,
        [switch]$StayInWorkingDirectory
    )

    $previousLocation = Get-Location
    $previousErrorActionPreference = $ErrorActionPreference
    try {
        Set-Location -LiteralPath $WorkingDirectory
        $ErrorActionPreference = "Continue"
        $output = & $FilePath @Arguments 2>&1
        return [pscustomobject]@{
            ExitCode = $LASTEXITCODE
            Output = ($output -join [Environment]::NewLine).Trim()
            Command = "$FilePath $($Arguments -join ' ')"
            WorkingDirectory = $WorkingDirectory
        }
    }
    finally {
        $ErrorActionPreference = $previousErrorActionPreference
        if (-not $StayInWorkingDirectory) {
            Set-Location $previousLocation
        }
    }
}

function Invoke-WorkflowGit {
    param(
        [string[]]$Arguments,
        [string]$WorkingDirectory,
        [string]$Stage,
        [string]$FailureMessage
    )

    $git = Resolve-WorkflowGit
    return Invoke-WorkflowNative $git (@("-c", "core.safecrlf=false") + $Arguments) $WorkingDirectory $Stage $FailureMessage
}

function Test-WorkflowGitSuccess {
    param(
        [string[]]$Arguments,
        [string]$WorkingDirectory
    )

    $git = Resolve-WorkflowGit
    $previousLocation = Get-Location
    $previousErrorActionPreference = $ErrorActionPreference
    try {
        Set-Location -LiteralPath $WorkingDirectory
        $ErrorActionPreference = "Continue"
        $gitArguments = @("-c", "core.safecrlf=false") + $Arguments
        & $git @gitArguments *> $null
        return ($LASTEXITCODE -eq 0)
    }
    finally {
        $ErrorActionPreference = $previousErrorActionPreference
        Set-Location $previousLocation
    }
}

function Get-WorkflowRegisteredWorktreeState {
    param(
        [string]$CoordinatorRoot,
        [string]$TaskRoot
    )

    try {
        $git = Resolve-WorkflowGit
        $listResult = Invoke-WorkflowNativeResult $git @("-c", "core.safecrlf=false", "worktree", "list", "--porcelain") $CoordinatorRoot
    }
    catch {
        return [pscustomobject]@{
            Succeeded = $false
            Registered = $null
            Error = $_.Exception.Message
        }
    }

    if ($listResult.ExitCode -ne 0) {
        return [pscustomobject]@{
            Succeeded = $false
            Registered = $null
            Error = "Command '$($listResult.Command)' exited $($listResult.ExitCode): $($listResult.Output)"
        }
    }

    try {
        foreach ($line in ($listResult.Output -split "`r?`n")) {
            if ($line.StartsWith("worktree ", [System.StringComparison]::Ordinal)) {
                $registeredPath = $line.Substring("worktree ".Length)
                if (Test-PathEqual $registeredPath $TaskRoot) {
                    return [pscustomobject]@{
                        Succeeded = $true
                        Registered = $true
                        Error = $null
                    }
                }
            }
        }
    }
    catch {
        return [pscustomobject]@{
            Succeeded = $false
            Registered = $null
            Error = $_.Exception.Message
        }
    }

    return [pscustomobject]@{
        Succeeded = $true
        Registered = $false
        Error = $null
    }
}

function Test-WorkflowRegisteredWorktree {
    param(
        [string]$CoordinatorRoot,
        [string]$TaskRoot,
        [string]$Stage = "cleanup-worktree-registration"
    )

    $state = Get-WorkflowRegisteredWorktreeState $CoordinatorRoot $TaskRoot
    if (-not $state.Succeeded) {
        Stop-Workflow $Stage "Unable to inspect registered Git worktrees before cleanup." @{
            coordinatorRoot = $CoordinatorRoot
            taskRoot = $TaskRoot
            error = $state.Error
        }
    }

    return $state.Registered
}

function Get-WorkflowWorktreeRemovalOutcome {
    param(
        [object]$Result,
        [string]$TaskRoot,
        [string]$CoordinatorRoot,
        [bool]$UsedForce,
        [string]$PriorInspectionError = $null
    )

    $inspectionErrors = @()
    if (-not [string]::IsNullOrWhiteSpace($PriorInspectionError)) {
        $inspectionErrors += $PriorInspectionError
    }

    try {
        $pathStillExists = Test-Path -LiteralPath $TaskRoot
    }
    catch {
        $pathStillExists = $null
        $inspectionErrors += $_.Exception.Message
    }

    $registration = Get-WorkflowRegisteredWorktreeState $CoordinatorRoot $TaskRoot
    if (-not $registration.Succeeded) {
        $inspectionErrors += $registration.Error
    }
    $stillRegistered = $registration.Registered

    if ($pathStillExists -eq $false -and $registration.Succeeded -and $stillRegistered) {
        try {
            $git = Resolve-WorkflowGit
            $pruneResult = Invoke-WorkflowNativeResult $git @("-c", "core.safecrlf=false", "worktree", "prune") $CoordinatorRoot
            if ($pruneResult.ExitCode -ne 0) {
                $inspectionErrors += "Command '$($pruneResult.Command)' exited $($pruneResult.ExitCode): $($pruneResult.Output)"
            }
        }
        catch {
            $inspectionErrors += $_.Exception.Message
        }

        $registration = Get-WorkflowRegisteredWorktreeState $CoordinatorRoot $TaskRoot
        if (-not $registration.Succeeded) {
            $inspectionErrors += $registration.Error
        }
        $stillRegistered = $registration.Registered
    }

    return [pscustomobject]@{
        Removed = ($inspectionErrors.Count -eq 0 -and $pathStillExists -eq $false -and $registration.Succeeded -and $stillRegistered -eq $false)
        UsedForce = $UsedForce
        PathStillExists = $pathStillExists
        StillRegistered = $stillRegistered
        InspectionError = $(if ($inspectionErrors.Count -gt 0) { $inspectionErrors -join " | " } else { $null })
        Result = $Result
    }
}

function Remove-WorkflowTaskWorktree {
    param(
        [string]$TaskRoot,
        [string]$CoordinatorRoot,
        [bool]$HadInitializedSubmodule,
        [int]$RetryCount = 0,
        [int]$RetryDelaySeconds = 0
    )

    $lastResult = [pscustomobject]@{
        ExitCode = $null
        Output = ""
        Command = "git worktree remove $TaskRoot"
        WorkingDirectory = $CoordinatorRoot
    }
    $usedForce = $false

    try {
        Assert-WorkflowCleanupOperationState $TaskRoot "cleanup-worktree-operation-state"
        $git = Resolve-WorkflowGit
        $normalArguments = @("-c", "core.safecrlf=false", "worktree", "remove", $TaskRoot)
        for ($attempt = 0; $attempt -le $RetryCount; $attempt++) {
            $lastResult = Invoke-WorkflowNativeResult $git $normalArguments $CoordinatorRoot -StayInWorkingDirectory
            if ($lastResult.ExitCode -eq 0) {
                return Get-WorkflowWorktreeRemovalOutcome $lastResult $TaskRoot $CoordinatorRoot $false
            }

            if ($attempt -lt $RetryCount -and $RetryDelaySeconds -gt 0) {
                Start-Sleep -Seconds $RetryDelaySeconds
            }
        }

        $registration = Get-WorkflowRegisteredWorktreeState $CoordinatorRoot $TaskRoot
        if (-not $HadInitializedSubmodule -or
            -not (Test-Path -LiteralPath $TaskRoot -PathType Container) -or
            -not $registration.Succeeded -or
            $registration.Registered -ne $true) {
            $registrationError = $(if ($registration.Succeeded) { $null } else { $registration.Error })
            return Get-WorkflowWorktreeRemovalOutcome $lastResult $TaskRoot $CoordinatorRoot $false $registrationError
        }

        $forceCandidateStatus = Get-WorkflowStatusShort $TaskRoot
        if (-not [string]::IsNullOrWhiteSpace($forceCandidateStatus)) {
            return Get-WorkflowWorktreeRemovalOutcome $lastResult $TaskRoot $CoordinatorRoot $false
        }

        Write-WorkflowStep "Normal removal refused a clean registered worktree that had an initialized submodule; retrying once with Git-managed force removal."
        Assert-WorkflowCleanupOperationState $TaskRoot "cleanup-worktree-force-operation-state"
        $usedForce = $true
        $lastResult = Invoke-WorkflowNativeResult $git (@("-c", "core.safecrlf=false", "worktree", "remove", "--force", $TaskRoot)) $CoordinatorRoot -StayInWorkingDirectory
        return Get-WorkflowWorktreeRemovalOutcome $lastResult $TaskRoot $CoordinatorRoot $true
    }
    catch {
        return Get-WorkflowWorktreeRemovalOutcome $lastResult $TaskRoot $CoordinatorRoot $usedForce $_.Exception.Message
    }
}

function Confirm-WorkflowProtectedRootSubmoduleAfterCleanup {
    param(
        [string]$ProtectedRoot,
        [string]$Stage = "post-cleanup-root-submodule",
        [string]$ExpectedRemote = $script:AgentWorkflowDefaultSubmoduleRemote
    )

    Assert-WorkflowProtectedRootReadyForCleanup $ProtectedRoot $Stage | Out-Null

    Align-WorkflowProtectedRootSubmodule $ProtectedRoot $ExpectedRemote $Stage | Out-Null

    $finalRootStatus = Get-WorkflowStatusShort $ProtectedRoot
    $finalSubmoduleStatus = Invoke-WorkflowGit @("submodule", "status", "--", "upstream/opencode") $ProtectedRoot $Stage "Unable to verify protected-root upstream/opencode after cleanup repair."
    if (-not [string]::IsNullOrWhiteSpace($finalRootStatus) -or
        [string]::IsNullOrWhiteSpace($finalSubmoduleStatus) -or
        $finalSubmoduleStatus.StartsWith("-", [System.StringComparison]::Ordinal) -or
        $finalSubmoduleStatus.StartsWith("+", [System.StringComparison]::Ordinal) -or
        $finalSubmoduleStatus.StartsWith("U", [System.StringComparison]::Ordinal)) {
        Stop-Workflow $Stage "Protected-root state is not clean and aligned after task-worktree cleanup repair." @{
            protectedRoot = $ProtectedRoot
            status = $finalRootStatus
            submoduleStatus = $finalSubmoduleStatus
        }
    }

    return "clean; upstream/opencode aligned"
}

function Complete-WorkflowTaskWorktreeRemovalAttempt {
    param(
        [object]$Removal,
        [string]$TaskRoot,
        [string]$ProtectedRoot,
        [string]$WorktreeParent,
        [string]$Stage = "cleanup-worktree-remove",
        [string]$ExpectedSubmoduleRemote = $script:AgentWorkflowDefaultSubmoduleRemote
    )

    $rootVerification = $null
    $rootVerificationError = $null
    try {
        $rootVerification = Confirm-WorkflowProtectedRootSubmoduleAfterCleanup $ProtectedRoot "post-cleanup-root-submodule" $ExpectedSubmoduleRemote
    }
    catch {
        $rootVerificationError = $_.Exception.Message
    }

    if (-not $Removal.Removed) {
        $resolvedTarget = $null
        $pathIdentityError = $null
        if ($Removal.PathStillExists -eq $true -and [System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) {
            try {
                $resolvedTarget = Resolve-WorkflowWindowsCleanupTargetIdentity $TaskRoot $WorktreeParent $ProtectedRoot "$Stage-path-identity"
            }
            catch {
                $pathIdentityError = $_.Exception.Message
            }
        }

        Stop-Workflow $Stage "Completed task worktree did not satisfy removal postconditions after the normal and eligible guarded-force routes." @{
            command = $Removal.Result.Command
            exitCode = $Removal.Result.ExitCode
            output = $Removal.Result.Output
            taskRoot = $TaskRoot
            pathStillExists = $Removal.PathStillExists
            stillRegistered = $Removal.StillRegistered
            inspectionError = $Removal.InspectionError
            resolvedTarget = $resolvedTarget
            pathIdentityError = $pathIdentityError
            rootVerification = $rootVerification
            rootVerificationError = $rootVerificationError
            next = "Remove the reported blocker or residual through an explicitly reviewed operator-owned route, then rerun closeout recovery."
        }
    }

    if (-not [string]::IsNullOrWhiteSpace($rootVerificationError)) {
        throw $rootVerificationError
    }

    return $rootVerification
}

function Get-WorkflowAncestryRelationship {
    param(
        [string]$RepoRoot,
        [string]$TaskRef = "HEAD",
        [string]$IntegrationRef = "origin/dev",
        [string]$Stage = "ancestry-classification"
    )

    $taskCommit = Invoke-WorkflowGit @("rev-parse", $TaskRef) $RepoRoot $Stage "Unable to resolve task ref '$TaskRef'."
    $integrationCommit = Invoke-WorkflowGit @("rev-parse", $IntegrationRef) $RepoRoot $Stage "Unable to resolve integration ref '$IntegrationRef'."
    if ([string]::Equals($taskCommit, $integrationCommit, [System.StringComparison]::OrdinalIgnoreCase)) {
        return [pscustomobject]@{
            Relationship = "Equal"
            TaskCommit = $taskCommit
            IntegrationCommit = $integrationCommit
        }
    }

    $git = Resolve-WorkflowGit
    $taskContainedResult = Invoke-WorkflowNativeResult $git @("-c", "core.safecrlf=false", "merge-base", "--is-ancestor", $TaskRef, $IntegrationRef) $RepoRoot
    if ($taskContainedResult.ExitCode -ne 0 -and $taskContainedResult.ExitCode -ne 1) {
        Stop-Workflow $Stage "Unable to determine whether the task ref is contained by the integration ref." @{
            command = $taskContainedResult.Command
            exitCode = $taskContainedResult.ExitCode
            output = $taskContainedResult.Output
        }
    }

    $taskAheadResult = Invoke-WorkflowNativeResult $git @("-c", "core.safecrlf=false", "merge-base", "--is-ancestor", $IntegrationRef, $TaskRef) $RepoRoot
    if ($taskAheadResult.ExitCode -ne 0 -and $taskAheadResult.ExitCode -ne 1) {
        Stop-Workflow $Stage "Unable to determine whether the integration ref is contained by the task ref." @{
            command = $taskAheadResult.Command
            exitCode = $taskAheadResult.ExitCode
            output = $taskAheadResult.Output
        }
    }

    if ($taskContainedResult.ExitCode -eq 0 -and $taskAheadResult.ExitCode -eq 1) {
        $relationship = "TaskContained"
    }
    elseif ($taskContainedResult.ExitCode -eq 1 -and $taskAheadResult.ExitCode -eq 0) {
        $relationship = "TaskAhead"
    }
    elseif ($taskContainedResult.ExitCode -eq 1 -and $taskAheadResult.ExitCode -eq 1) {
        $isShallow = Invoke-WorkflowGit @("rev-parse", "--is-shallow-repository") $RepoRoot $Stage "Unable to determine whether repository history is shallow."
        if ($isShallow -eq "true") {
            Stop-Workflow $Stage "Repository history is shallow and neither ancestry direction can be proven; refusing to classify the refs as divergent." @{
                taskRef = $TaskRef
                taskCommit = $taskCommit
                integrationRef = $IntegrationRef
                integrationCommit = $integrationCommit
            }
        }
        $relationship = "Diverged"
    }
    else {
        Stop-Workflow $Stage "Ancestry checks returned an inconsistent relationship for different commits." @{
            taskRef = $TaskRef
            taskCommit = $taskCommit
            integrationRef = $IntegrationRef
            integrationCommit = $integrationCommit
        }
    }

    return [pscustomobject]@{
        Relationship = $relationship
        TaskCommit = $taskCommit
        IntegrationCommit = $integrationCommit
    }
}

function Get-WorkflowCloseoutDecision {
    param(
        [ValidateSet("Equal", "TaskContained", "TaskAhead", "Diverged")]
        [string]$Relationship
    )

    switch ($Relationship) {
        "Equal" {
            return [pscustomobject]@{
                ShouldPush = $false
                RequiresPublicationProof = $true
                RequiresValidation = $false
                StopForDivergence = $false
            }
        }
        "TaskContained" {
            return [pscustomobject]@{
                ShouldPush = $false
                RequiresPublicationProof = $true
                RequiresValidation = $false
                StopForDivergence = $false
            }
        }
        "TaskAhead" {
            return [pscustomobject]@{
                ShouldPush = $true
                RequiresPublicationProof = $true
                RequiresValidation = $true
                StopForDivergence = $false
            }
        }
        "Diverged" {
            return [pscustomobject]@{
                ShouldPush = $false
                RequiresPublicationProof = $false
                RequiresValidation = $false
                StopForDivergence = $true
            }
        }
    }
}

function Assert-WorkflowChangedGitlinkProofState {
    param(
        [bool]$WasExplicitlySupplied,
        [ValidateSet("NotApplicable", "Proven", "CapabilityGated", "Blocked")]
        [string]$ProofState,
        [string]$Gitlink,
        [string]$Stage = "sidecar-proof"
    )

    if (-not $WasExplicitlySupplied) {
        Stop-Workflow $Stage "Changed upstream/opencode gitlink requires an explicitly supplied -SidecarProofState; the default value is not evidence that applicability was assessed." @{
            gitlink = $Gitlink
            next = "Rerun with explicit Proven, CapabilityGated, NotApplicable for a verified non-runtime source change, or Blocked."
        }
    }
    if ($ProofState -eq "Blocked") {
        Stop-Workflow $Stage "Changed upstream/opencode gitlink has blocked sidecar proof; refusing merge-to-dev." @{
            gitlink = $Gitlink
            sidecarProofState = $ProofState
            next = "Provide live current-RID custom sidecar proof, mark the feature CapabilityGated, or report the runtime artifact blocker."
        }
    }

    return $ProofState
}

function Get-WorkflowRepoRoot {
    param([string]$WorkingDirectory)
    return ConvertTo-FullPath (Invoke-WorkflowGit @("rev-parse", "--show-toplevel") $WorkingDirectory "repo-root" "Unable to resolve the Git repository root.")
}

function Get-WorkflowBranch {
    param([string]$RepoRoot)
    return Invoke-WorkflowGit @("branch", "--show-current") $RepoRoot "branch" "Unable to read the current branch."
}

function Get-WorkflowStatusShort {
    param([string]$RepoRoot)
    return Invoke-WorkflowGit @("status", "--short") $RepoRoot "status" "Unable to inspect Git status."
}

function Get-WorkflowTrackedStatusShort {
    param([string]$RepoRoot)
    return Invoke-WorkflowGit @("status", "--short", "--untracked-files=no", "--ignore-submodules=untracked") $RepoRoot "tracked-status" "Unable to inspect tracked Git status."
}

function ConvertTo-WorkflowStatusRelativePath {
    param([string]$Path)

    return $Path.Replace('\', '/').TrimStart('/')
}

function Invoke-WorkflowGitStatusBytes {
    param(
        [string]$RepoRoot,
        [string]$Stage,
        [switch]$IgnoreSubmodules
    )

    $git = Resolve-WorkflowGit
    $arguments = "-c core.safecrlf=false status --porcelain=v1 -z --ignored --untracked-files=all"
    if ($IgnoreSubmodules) {
        $arguments += " --ignore-submodules=all"
    }

    $startInfo = New-Object System.Diagnostics.ProcessStartInfo
    $startInfo.FileName = $git
    $startInfo.Arguments = $arguments
    $startInfo.WorkingDirectory = $RepoRoot
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $true
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true

    $process = New-Object System.Diagnostics.Process
    $process.StartInfo = $startInfo
    $stdout = New-Object System.IO.MemoryStream
    try {
        if (-not $process.Start()) {
            Stop-Workflow $Stage "Unable to start Git cleanup artifact enumeration." @{
                workingDirectory = $RepoRoot
            }
        }
        $stdoutCopy = $process.StandardOutput.BaseStream.CopyToAsync($stdout)
        $stderrRead = $process.StandardError.ReadToEndAsync()
        $process.WaitForExit()
        $stdoutCopy.GetAwaiter().GetResult()
        $stderr = $stderrRead.GetAwaiter().GetResult()
        if ($process.ExitCode -ne 0) {
            Stop-Workflow $Stage "Unable to inspect ignored/untracked cleanup artifacts." @{
                command = "$git $arguments"
                workingDirectory = $RepoRoot
                exitCode = $process.ExitCode
                output = $stderr
            }
        }
        return ,$stdout.ToArray()
    }
    finally {
        $stdout.Dispose()
        $process.Dispose()
    }
}

function Get-WorkflowCleanupArtifacts {
    param(
        [string]$RepoRoot,
        [string]$PathPrefix = "",
        [string]$Stage = "cleanup-artifacts",
        [switch]$IgnoreSubmodules
    )

    [byte[]]$statusBytes = Invoke-WorkflowGitStatusBytes $RepoRoot $Stage -IgnoreSubmodules:$IgnoreSubmodules
    if ($statusBytes.Length -eq 0) {
        return @()
    }

    $utf8 = [System.Text.UTF8Encoding]::new($false, $true)
    try {
        $status = $utf8.GetString($statusBytes)
    }
    catch {
        Stop-Workflow $Stage "Git cleanup artifact enumeration returned non-UTF-8 path data." @{
            workingDirectory = $RepoRoot
            error = $_.Exception.Message
        }
    }

    $prefix = ConvertTo-WorkflowStatusRelativePath $PathPrefix
    if (-not [string]::IsNullOrWhiteSpace($prefix) -and -not $prefix.EndsWith('/')) {
        $prefix = "$prefix/"
    }

    $artifacts = @()
    foreach ($entry in $status.Split([char]0)) {
        if ($entry.Length -lt 4) {
            continue
        }

        $code = $entry.Substring(0, 2)
        if ($code -ne "??" -and $code -ne "!!") {
            continue
        }

        $relative = (ConvertTo-WorkflowStatusRelativePath $entry.Substring(3)).TrimEnd('/')
        if ($relative.Length -eq 0) {
            continue
        }

        $artifacts += "$prefix$relative"
    }

    return $artifacts
}

function Assert-WorkflowNoOperationInProgress {
    param(
        [string]$RepoRoot,
        [string]$Stage = "operation-state"
    )

    foreach ($entry in $script:WorkflowGitOperationEntries) {
        $operationPath = Invoke-WorkflowGit @("rev-parse", "--path-format=absolute", "--git-path", $entry) $RepoRoot $Stage "Unable to resolve Git operation state."
        if ([string]::IsNullOrWhiteSpace($operationPath) -or
            $operationPath.Contains("`n") -or
            $operationPath.Contains("`r") -or
            -not [System.IO.Path]::IsPathRooted($operationPath)) {
            Stop-Workflow $Stage "Git returned an invalid operation-state path." @{
                repoRoot = $RepoRoot
                operationEntry = $entry
            }
        }

        $operationParent = [System.IO.Path]::GetDirectoryName($operationPath)
        $operationLeaf = [System.IO.Path]::GetFileName($operationPath)
        try {
            $present = $false
            foreach ($candidate in [System.IO.Directory]::EnumerateFileSystemEntries(
                    $operationParent,
                    $operationLeaf,
                    [System.IO.SearchOption]::TopDirectoryOnly)) {
                $present = $true
                break
            }
        }
        catch {
            Stop-Workflow $Stage "Unable to inspect Git operation state without following links." @{
                repoRoot = $RepoRoot
                operationEntry = $entry
                error = $_.Exception.Message
            }
        }

        if ($present) {
            Stop-Workflow $Stage "Repository has Git operation state that must be preserved for operator resolution." @{
                repoRoot = $RepoRoot
                operationEntry = $entry
            }
        }
    }
}

function Assert-WorkflowCleanupOperationState {
    param(
        [string]$TaskRoot,
        [string]$Stage = "cleanup-operation-state"
    )

    Assert-WorkflowNoOperationInProgress $TaskRoot $Stage
    $submoduleRoot = Get-WorkflowSubmodulePath $TaskRoot
    if (Test-Path -LiteralPath (Join-Path $submoduleRoot ".git")) {
        Assert-WorkflowNoOperationInProgress $submoduleRoot "$Stage-submodule"
    }
}

function Assert-WorkflowCleanupArtifactPathSafe {
    param(
        [string]$TaskRoot,
        [string]$RelativePath,
        [string]$Stage = "cleanup-artifact-path"
    )

    $relative = (ConvertTo-WorkflowStatusRelativePath $RelativePath).TrimEnd('/')
    if ($relative.Length -eq 0 -or [System.IO.Path]::IsPathRooted($relative)) {
        Stop-Workflow $Stage "Cleanup artifact path is not a safe relative path." @{
            artifact = $RelativePath
        }
    }

    $components = $relative.Split('/')
    $current = ConvertTo-FullPath $TaskRoot
    $targetAttributes = $null
    foreach ($component in $components) {
        if ($component.Length -eq 0 -or $component -eq "." -or $component -eq "..") {
            Stop-Workflow $Stage "Cleanup artifact path contains an unsafe component." @{
                artifact = $RelativePath
            }
        }
        if ([string]::Equals($component, ".git", [System.StringComparison]::OrdinalIgnoreCase)) {
            Stop-Workflow $Stage "Nested Git repository metadata blocks cleanup." @{
                artifact = $RelativePath
            }
        }

        $current = Join-Path $current $component
        try {
            $attributes = [System.IO.File]::GetAttributes($current)
        }
        catch {
            Stop-Workflow $Stage "Unable to inspect a classified cleanup artifact path." @{
                artifact = $RelativePath
                currentPath = $current
                error = $_.Exception.Message
            }
        }
        if (($attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0) {
            Stop-Workflow $Stage "A link or reparse point blocks cleanup." @{
                artifact = $RelativePath
                reparsePath = $current
            }
        }
        $targetAttributes = $attributes
    }

    if (($targetAttributes -band [System.IO.FileAttributes]::Directory) -ne 0) {
        $pending = New-Object System.Collections.Stack
        $pending.Push($current)
        while ($pending.Count -gt 0) {
            $directoryPath = [string]$pending.Pop()
            try {
                $children = [System.IO.Directory]::GetFileSystemEntries($directoryPath)
            }
            catch {
                Stop-Workflow $Stage "Unable to inspect a classified cleanup artifact directory." @{
                    artifact = $RelativePath
                    currentPath = $directoryPath
                    error = $_.Exception.Message
                }
            }
            foreach ($childPath in $children) {
                if ([string]::Equals(
                        [System.IO.Path]::GetFileName($childPath),
                        ".git",
                        [System.StringComparison]::OrdinalIgnoreCase)) {
                    Stop-Workflow $Stage "Nested Git repository metadata blocks cleanup." @{
                        artifact = $RelativePath
                        nestedGitPath = $childPath
                    }
                }
                try {
                    $childAttributes = [System.IO.File]::GetAttributes($childPath)
                }
                catch {
                    Stop-Workflow $Stage "Unable to inspect a classified cleanup artifact entry." @{
                        artifact = $RelativePath
                        currentPath = $childPath
                        error = $_.Exception.Message
                    }
                }
                if (($childAttributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0) {
                    Stop-Workflow $Stage "A link or reparse point blocks cleanup." @{
                        artifact = $RelativePath
                        reparsePath = $childPath
                    }
                }
                if (($childAttributes -band [System.IO.FileAttributes]::Directory) -ne 0) {
                    $pending.Push($childPath)
                }
            }
        }
    }
}

function Test-WorkflowKnownDisposableArtifact {
    param([string]$RelativePath)

    $path = (ConvertTo-WorkflowStatusRelativePath $RelativePath).TrimEnd('/')
    if ([string]::IsNullOrWhiteSpace($path)) {
        return $true
    }

    $exactOrPrefix = @(
        "artifacts",
        "TestResults",
        ".vs",
        ".idea",
        "coverage",
        "upstream/opencode/node_modules",
        "upstream/opencode/.bun",
        "upstream/opencode/.turbo",
        "upstream/opencode/.cache",
        "upstream/opencode/dist"
    )

    foreach ($allowed in $exactOrPrefix) {
        if ($path -eq $allowed -or $path.StartsWith("$allowed/", [System.StringComparison]::OrdinalIgnoreCase)) {
            return $true
        }
    }

    if ($path -match '(^|/)bin(/|$)' -or $path -match '(^|/)obj(/|$)') {
        return $true
    }

    return $false
}

function Test-WorkflowAllowedArtifactAncestor {
    param([string]$RelativePath)

    $path = (ConvertTo-WorkflowStatusRelativePath $RelativePath).TrimEnd('/')
    if ([string]::IsNullOrWhiteSpace($path)) {
        return $true
    }

    $allowedPrefixes = @(
        "artifacts",
        "TestResults",
        ".vs",
        ".idea",
        "coverage",
        "upstream/opencode/node_modules",
        "upstream/opencode/.bun",
        "upstream/opencode/.turbo",
        "upstream/opencode/.cache",
        "upstream/opencode/dist"
    )

    foreach ($allowed in $allowedPrefixes) {
        if ($allowed.StartsWith("$path/", [System.StringComparison]::OrdinalIgnoreCase)) {
            return $true
        }
    }

    return $false
}

function Remove-WorkflowLiveSmokeEvidence {
    param(
        [string]$TaskRoot,
        [string]$Stage = "cleanup-live-smoke"
    )

    $repoRoot = Get-WorkflowRepoRoot $TaskRoot
    if (-not (Test-PathEqual $repoRoot $TaskRoot)) {
        Stop-Workflow $Stage "Live Smoke cleanup target is not the task worktree Git root." @{
            taskRoot = $TaskRoot
            actualGitRoot = $repoRoot
        }
    }

    Assert-WorkflowCleanupOperationState $repoRoot "$Stage-operation-state"

    $status = Get-WorkflowTrackedStatusShort $repoRoot
    if (-not [string]::IsNullOrWhiteSpace($status)) {
        Stop-Workflow $Stage "Task worktree is not clean; refusing sensitive evidence cleanup." @{
            taskRoot = $repoRoot
            status = $status
        }
    }

    if (-not (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", "HEAD", "origin/dev") $repoRoot)) {
        Stop-Workflow $Stage "Task branch tip is not reachable from origin/dev; refusing to delete Live Smoke evidence before publication is proven." @{
            taskRoot = $repoRoot
            next = "Push or verify containment in origin/dev, then rerun closeout cleanup."
        }
    }

    $relativePath = "artifacts/live-smoke"
    $artifactsPath = Join-Path $repoRoot "artifacts"
    $evidencePath = Join-Path $artifactsPath "live-smoke"
    if (-not (Test-Path -LiteralPath $evidencePath)) {
        return "none"
    }

    if (-not (Test-Path -LiteralPath $evidencePath -PathType Container)) {
        Stop-Workflow $Stage "Expected Live Smoke evidence target is not a directory." @{
            evidencePath = $evidencePath
        }
    }

    if (-not (Test-WorkflowGitSuccess @("check-ignore", "--quiet", "--", $relativePath) $repoRoot)) {
        Stop-Workflow $Stage "Live Smoke evidence target is not covered by the repository ignore policy; refusing automatic deletion." @{
            evidencePath = $evidencePath
        }
    }

    $tracked = Invoke-WorkflowGit @("ls-files", "--", $relativePath) $repoRoot $Stage "Unable to verify Live Smoke evidence is untracked."
    if (-not [string]::IsNullOrWhiteSpace($tracked)) {
        Stop-Workflow $Stage "Tracked files exist under the Live Smoke evidence target; refusing automatic deletion." @{
            evidencePath = $evidencePath
            tracked = $tracked
        }
    }

    $reparsePoint = [System.IO.FileAttributes]::ReparsePoint
    $directory = [System.IO.FileAttributes]::Directory
    try {
        $artifactsAttributes = [System.IO.File]::GetAttributes($artifactsPath)
    }
    catch {
        Stop-Workflow $Stage "Unable to inspect the artifacts parent before Live Smoke cleanup." @{
            artifactsPath = $artifactsPath
            error = $_.Exception.Message
        }
    }

    if (($artifactsAttributes -band $reparsePoint) -ne 0) {
        Stop-Workflow $Stage "Artifacts parent is a reparse point; refusing Live Smoke cleanup." @{
            artifactsPath = $artifactsPath
        }
    }

    try {
        $evidenceAttributes = [System.IO.File]::GetAttributes($evidencePath)
    }
    catch {
        Stop-Workflow $Stage "Unable to inspect the exact Live Smoke evidence target." @{
            evidencePath = $evidencePath
            error = $_.Exception.Message
        }
    }

    if (($evidenceAttributes -band $reparsePoint) -eq 0) {
        $pending = New-Object System.Collections.Stack
        $pending.Push($evidencePath)
        while ($pending.Count -gt 0) {
            $current = [string]$pending.Pop()
            try {
                $children = [System.IO.Directory]::GetFileSystemEntries($current)
            }
            catch {
                Stop-Workflow $Stage "Unable to inspect Live Smoke evidence before deletion." @{
                    evidencePath = $evidencePath
                    currentPath = $current
                    error = $_.Exception.Message
                }
            }

            foreach ($childPath in $children) {
                if ([string]::Equals(
                        [System.IO.Path]::GetFileName($childPath),
                        ".git",
                        [System.StringComparison]::OrdinalIgnoreCase)) {
                    Stop-Workflow $Stage "Nested Git repository metadata blocks Live Smoke cleanup." @{
                        nestedGitPath = $childPath
                    }
                }

                try {
                    $childAttributes = [System.IO.File]::GetAttributes($childPath)
                }
                catch {
                    Stop-Workflow $Stage "Unable to inspect a Live Smoke evidence entry before deletion." @{
                        evidencePath = $evidencePath
                        childPath = $childPath
                        error = $_.Exception.Message
                    }
                }

                if (($childAttributes -band $reparsePoint) -ne 0) {
                    Stop-Workflow $Stage "A link or reparse point below Live Smoke evidence blocks cleanup." @{
                        evidencePath = $evidencePath
                        reparsePath = $childPath
                    }
                }

                if (($childAttributes -band $directory) -ne 0) {
                    $pending.Push($childPath)
                }
            }
        }
    }
    else {
        Stop-Workflow $Stage "Live Smoke evidence target is a link or reparse point; refusing cleanup." @{
            evidencePath = $evidencePath
        }
    }

    try {
        [System.IO.Directory]::Delete($evidencePath, $true)
    }
    catch {
        Stop-Workflow $Stage "Unable to remove the exact Live Smoke evidence tree." @{
            evidencePath = $evidencePath
            error = $_.Exception.Message
        }
    }

    if (Test-Path -LiteralPath $evidencePath) {
        Stop-Workflow $Stage "Live Smoke evidence remains after guarded exact-path cleanup; refusing to continue worktree deletion." @{
            evidencePath = $evidencePath
        }
    }

    return "deleted ignored repo-owned sensitive evidence: $relativePath"
}

function Assert-WorkflowCleanupArtifactsSafe {
    param(
        [string]$TaskRoot,
        [string]$Stage = "cleanup-artifacts"
    )

    $artifacts = @(Get-WorkflowCleanupArtifacts $TaskRoot "" $Stage -IgnoreSubmodules)
    $submoduleRoot = Get-WorkflowSubmodulePath $TaskRoot
    if (Test-Path -LiteralPath (Join-Path $submoduleRoot ".git")) {
        $artifacts += @(Get-WorkflowCleanupArtifacts $submoduleRoot "upstream/opencode" $Stage)
    }

    $unknown = @()
    $known = @()
    foreach ($artifact in $artifacts) {
        if (Test-WorkflowKnownDisposableArtifact $artifact) {
            Assert-WorkflowCleanupArtifactPathSafe $TaskRoot $artifact "$Stage-path"
            $known += $artifact
        }
        else {
            $unknown += $artifact
        }
    }

    if ($unknown.Count -gt 0) {
        Stop-Workflow $Stage "Unknown untracked or ignored artifacts are present; refusing task-worktree deletion until they are reviewed." @{
            taskRoot = $TaskRoot
            unknownArtifacts = ($unknown -join ", ")
            knownDisposableArtifacts = if ($known.Count -gt 0) { ($known -join ", ") } else { "<none>" }
            next = "Review the artifacts inside the assigned task worktree, commit/remove intentional files, or update cleanup policy before retrying closeout/recovery."
        }
    }

    if ($known.Count -gt 0) {
        return "known disposable artifacts: $($known -join ', ')"
    }

    return "none"
}

function Assert-WorkflowResidualDirectoryArtifactsSafe {
    param(
        [string]$TaskRoot,
        [string]$Stage = "cleanup-residual-artifacts"
    )

    $root = ConvertTo-FullPath $TaskRoot
    if (-not (Test-Path -LiteralPath $root -PathType Container)) {
        return "absent"
    }

    $unknown = @()
    $known = @()
    $queue = New-Object System.Collections.Queue
    $queue.Enqueue($root)

    while ($queue.Count -gt 0 -and $unknown.Count -lt 50) {
        $current = [string]$queue.Dequeue()
        foreach ($child in Get-ChildItem -LiteralPath $current -Force) {
            $childPath = ConvertTo-FullPath $child.FullName
            $relative = $childPath.Substring($root.TrimEnd('\').Length).TrimStart('\').Replace('\', '/')
            if (Test-WorkflowKnownDisposableArtifact $relative) {
                $known += $relative
                continue
            }

            if ($child.PSIsContainer -and (Test-WorkflowAllowedArtifactAncestor $relative)) {
                $queue.Enqueue($childPath)
                continue
            }

            $unknown += $relative
        }
    }

    if ($unknown.Count -gt 0) {
        Stop-Workflow $Stage "Residual non-Git task directory contains unknown artifacts; refusing long-path deletion until they are reviewed." @{
            taskRoot = $TaskRoot
            unknownArtifacts = ($unknown -join ", ")
            knownDisposableArtifacts = if ($known.Count -gt 0) { ($known -join ", ") } else { "<none>" }
            next = "Review the residual directory manually, preserve/remove intentional files, or update cleanup policy before retrying recovery."
        }
    }

    if ($known.Count -gt 0) {
        return "known disposable residual artifacts: $($known -join ', ')"
    }

    return "none"
}

function Assert-WorkflowTaskWorktree {
    param(
        [string]$WorkingDirectory,
        [string]$WorktreeParent = $script:AgentWorkflowDefaultWorktreeParent,
        [string]$ProtectedRoot = $script:AgentWorkflowDefaultProtectedRoot
    )

    $repoRoot = Get-WorkflowRepoRoot $WorkingDirectory
    $branch = Get-WorkflowBranch $repoRoot

    if (Test-PathEqual $repoRoot $ProtectedRoot) {
        Stop-Workflow "worktree-guard" "This operation must not run from the protected root checkout." @{
            repoRoot = $repoRoot
            protectedRoot = $ProtectedRoot
            branch = $branch
        }
    }

    if (-not (Test-PathUnder $repoRoot $WorktreeParent)) {
        Stop-Workflow "worktree-guard" "Task worktrees for this repo must live under the exact configured worktree parent." @{
            repoRoot = $repoRoot
            requiredParent = $WorktreeParent
            branch = $branch
        }
    }

    if ([string]::IsNullOrWhiteSpace($branch) -or $branch -eq "dev" -or $branch -eq "main" -or $branch -eq "master") {
        Stop-Workflow "branch-guard" "Current branch is not an allowed task branch." @{
            repoRoot = $repoRoot
            branch = $branch
        }
    }

    return [pscustomobject]@{
        RepoRoot = $repoRoot
        Branch = $branch
        Status = Get-WorkflowStatusShort $repoRoot
    }
}

function Assert-WorkflowSlug {
    param(
        [string]$Slug,
        [string]$Stage = "argument-validation"
    )

    if ([string]::IsNullOrWhiteSpace($Slug) -or $Slug -notmatch '^[A-Za-z0-9][A-Za-z0-9._-]*$') {
        Stop-Workflow $Stage "Slug must start with an alphanumeric character and contain only letters, numbers, dot, underscore, or dash." @{
            slug = $Slug
        }
    }
}

function Assert-WorkflowBranchName {
    param(
        [string]$BranchName,
        [string]$RequiredPrefix,
        [string]$Stage = "branch-name-validation"
    )

    if ([string]::IsNullOrWhiteSpace($BranchName) -or -not $BranchName.StartsWith($RequiredPrefix, [System.StringComparison]::Ordinal)) {
        Stop-Workflow $Stage "Branch name must start with '$RequiredPrefix'." @{
            branch = $BranchName
            requiredPrefix = $RequiredPrefix
        }
    }

    $invalid = $BranchName.Contains("..") -or $BranchName.Contains("\") -or $BranchName.Contains("@{") -or $BranchName.EndsWith("/") -or $BranchName.EndsWith(".lock") -or $BranchName.StartsWith("/")
    if ($invalid -or $BranchName -notmatch '^[A-Za-z0-9][A-Za-z0-9._/-]*$') {
        Stop-Workflow $Stage "Branch name contains characters or shapes that are unsafe for this workflow." @{
            branch = $BranchName
        }
    }
}

function Assert-WorkflowNoUnmergedPaths {
    param([string]$RepoRoot)

    $unmerged = Invoke-WorkflowGit @("diff", "--name-only", "--diff-filter=U") $RepoRoot "conflict-check" "Unable to inspect unresolved merge paths."
    if (-not [string]::IsNullOrWhiteSpace($unmerged)) {
        Stop-Workflow "conflict-check" "Unresolved merge conflicts are present." @{
            repoRoot = $RepoRoot
            unmergedPaths = $unmerged
        }
    }
}

function Assert-WorkflowNoSecretLikeStagedFiles {
    param([string]$RepoRoot)

    $staged = Invoke-WorkflowGit @("diff", "--cached", "--name-only") $RepoRoot "staged-secret-check" "Unable to inspect staged files."
    if ([string]::IsNullOrWhiteSpace($staged)) {
        return
    }

    $patterns = @(
        '(^|/|\\)\.env($|\.)',
        '(^|/|\\)\.env\.',
        '(^|/|\\)credentials(\.|/|\\|$)',
        '(^|/|\\)secrets?(\.|/|\\|$)',
        '\.(pem|pfx|p12|key)$',
        '(^|/|\\)id_rsa($|\.)',
        '(^|/|\\)id_ed25519($|\.)'
    )

    $matches = @()
    foreach ($path in ($staged -split "`r?`n")) {
        foreach ($pattern in $patterns) {
            if ($path -match $pattern) {
                $matches += $path
                break
            }
        }
    }

    if ($matches.Count -gt 0) {
        Stop-Workflow "staged-secret-check" "Staged file names look like they may contain secrets. Review manually before committing." @{
            files = ($matches -join ", ")
        }
    }
}

function Get-WorkflowSubmodulePath {
    param([string]$RepoRoot)
    return Join-Path $RepoRoot "upstream\opencode"
}

function ConvertFrom-WorkflowOutputLines {
    param([string]$Output)

    if ([string]::IsNullOrWhiteSpace($Output)) {
        return @()
    }

    return @($Output -split "`r?`n" | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
}

function Get-WorkflowOptionalBooleanConfigValues {
    param(
        [string]$RepoRoot,
        [string]$Key,
        [string]$Stage
    )

    $git = Resolve-WorkflowGit
    $result = Invoke-WorkflowNativeResult $git @("-c", "core.safecrlf=false", "config", "--bool", "--get-all", $Key) $RepoRoot
    if ($result.ExitCode -eq 1) {
        return @()
    }
    if ($result.ExitCode -ne 0) {
        Stop-Workflow $Stage "Unable to inspect Git push-safety configuration." @{
            key = $Key
            command = $result.Command
            exitCode = $result.ExitCode
            output = $result.Output
        }
    }

    return @(ConvertFrom-WorkflowOutputLines $result.Output)
}

function Assert-WorkflowRemoteFetchAuthority {
    param(
        [string]$RepoRoot,
        [string]$ExpectedRemote,
        [string]$Stage = "remote-fetch-authority"
    )

    $fetchUrls = @(ConvertFrom-WorkflowOutputLines (Invoke-WorkflowGit @("remote", "get-url", "--all", "origin") $RepoRoot $Stage "Unable to resolve the effective origin fetch URL."))
    if ($fetchUrls.Count -ne 1 -or -not [string]::Equals($fetchUrls[0], $ExpectedRemote, [System.StringComparison]::Ordinal)) {
        Stop-Workflow $Stage "The effective origin fetch destination is not the one pinned for this workflow." @{
            expectedRemote = $ExpectedRemote
            effectiveFetchUrls = $(if ($fetchUrls.Count -eq 0) { "<none>" } else { $fetchUrls -join ", " })
            repoRoot = $RepoRoot
        }
    }

    return $fetchUrls[0]
}

function Assert-WorkflowRemotePushAuthority {
    param(
        [string]$RepoRoot,
        [string]$ExpectedRemote,
        [string]$Stage = "remote-push-authority"
    )

    Assert-WorkflowRemoteFetchAuthority $RepoRoot $ExpectedRemote $Stage | Out-Null
    $pushUrls = @(ConvertFrom-WorkflowOutputLines (Invoke-WorkflowGit @("remote", "get-url", "--push", "--all", "origin") $RepoRoot $Stage "Unable to resolve the effective origin push URL."))
    if ($pushUrls.Count -ne 1 -or -not [string]::Equals($pushUrls[0], $ExpectedRemote, [System.StringComparison]::Ordinal)) {
        Stop-Workflow $Stage "The effective origin push destination is not the one pinned for this workflow." @{
            expectedRemote = $ExpectedRemote
            effectivePushUrls = $(if ($pushUrls.Count -eq 0) { "<none>" } else { $pushUrls -join ", " })
            repoRoot = $RepoRoot
        }
    }

    $mirrorValues = @(Get-WorkflowOptionalBooleanConfigValues $RepoRoot "remote.origin.mirror" $Stage)
    $followTagValues = @(Get-WorkflowOptionalBooleanConfigValues $RepoRoot "push.followTags" $Stage)
    if ($mirrorValues -contains "true" -or $followTagValues -contains "true") {
        Stop-Workflow $Stage "Git push configuration could widen an exact workflow refspec." @{
            remoteOriginMirror = $(if ($mirrorValues.Count -eq 0) { "<unset>" } else { $mirrorValues -join ", " })
            pushFollowTags = $(if ($followTagValues.Count -eq 0) { "<unset>" } else { $followTagValues -join ", " })
            repoRoot = $RepoRoot
        }
    }

    return $pushUrls[0]
}

function Assert-WorkflowSubmoduleRemote {
    param(
        [string]$SubmoduleRoot,
        [string]$ExpectedRemote = $script:AgentWorkflowDefaultSubmoduleRemote
    )

    return Assert-WorkflowRemoteFetchAuthority $SubmoduleRoot $ExpectedRemote "submodule-remote"
}

function Test-WorkflowRemoteBranchExists {
    param(
        [string]$RepoRoot,
        [string]$RemoteBranch
    )

    return Test-WorkflowGitSuccess @("ls-remote", "--exit-code", "--heads", "origin", $RemoteBranch) $RepoRoot
}

function Assert-WorkflowExpectedSubmoduleRemote {
    param(
        [string]$ExpectedRemote,
        [string]$Stage = "submodule-remote-authority"
    )

    if (-not [string]::Equals($ExpectedRemote, $script:AgentWorkflowDefaultSubmoduleRemote, [System.StringComparison]::Ordinal)) {
        Stop-Workflow $Stage "The automatic upstream publication route is pinned to the configured Simoyd/opencode fork." @{
            configuredRemote = $script:AgentWorkflowDefaultSubmoduleRemote
            requestedRemote = $ExpectedRemote
        }
    }

    return $ExpectedRemote
}

function Get-WorkflowSubmoduleGitlink {
    param(
        [string]$RepoRoot,
        [string]$Ref = "HEAD",
        [string]$Stage = "gitlink"
    )

    $object = "${Ref}:upstream/opencode"
    if (-not (Test-WorkflowGitSuccess @("cat-file", "-e", $object) $RepoRoot)) {
        return $null
    }

    return Invoke-WorkflowGit @("rev-parse", $object) $RepoRoot $Stage "Unable to read upstream/opencode gitlink from '$Ref'."
}

function Get-WorkflowOutgoingSubmoduleGitlinks {
    param(
        [string]$RepoRoot,
        [string]$BaseRef = "origin/dev",
        [string]$HeadRef = "HEAD",
        [string]$Stage = "outgoing-gitlinks"
    )

    $commitsText = Invoke-WorkflowGit @("rev-list", "--reverse", "${BaseRef}..${HeadRef}") $RepoRoot $Stage "Unable to enumerate outgoing parent commits for submodule publication review."
    $links = New-Object System.Collections.Generic.List[string]
    $seen = @{}
    if ([string]::IsNullOrWhiteSpace($commitsText)) {
        return $links.ToArray()
    }

    foreach ($commit in ($commitsText -split "`r?`n")) {
        if ([string]::IsNullOrWhiteSpace($commit)) {
            continue
        }

        $entry = Invoke-WorkflowGit @("ls-tree", $commit, "--", "upstream/opencode") $RepoRoot $Stage "Unable to inspect an outgoing parent commit's upstream/opencode gitlink."
        if ([string]::IsNullOrWhiteSpace($entry)) {
            continue
        }

        $match = [System.Text.RegularExpressions.Regex]::Match($entry, '^160000\s+commit\s+([0-9a-fA-F]{40,64})\s+upstream/opencode$')
        if (-not $match.Success) {
            Stop-Workflow $Stage "Outgoing upstream/opencode tree entry has an unexpected shape." @{
                parentCommit = $commit
                treeEntry = $entry
            }
        }

        $gitlink = $match.Groups[1].Value.ToLowerInvariant()
        if (-not $seen.ContainsKey($gitlink)) {
            $seen[$gitlink] = $true
            $links.Add($gitlink)
        }
    }

    return $links.ToArray()
}

function Get-WorkflowCloseoutGitlinkState {
    param(
        [string]$RepoRoot,
        [string]$BaseRef = "origin/dev",
        [string]$HeadRef = "HEAD",
        [string]$Stage = "gitlink-state"
    )

    $baseGitlink = Get-WorkflowSubmoduleGitlink $RepoRoot $BaseRef $Stage
    $headGitlink = Get-WorkflowSubmoduleGitlink $RepoRoot $HeadRef $Stage
    $required = New-Object System.Collections.Generic.List[string]
    $seen = @{}
    foreach ($gitlink in @(Get-WorkflowOutgoingSubmoduleGitlinks $RepoRoot $BaseRef $HeadRef $Stage)) {
        if (-not $seen.ContainsKey($gitlink)) {
            $seen[$gitlink] = $true
            $required.Add($gitlink)
        }
    }
    if (-not [string]::IsNullOrWhiteSpace($headGitlink) -and -not $seen.ContainsKey($headGitlink)) {
        $seen[$headGitlink] = $true
        $required.Add($headGitlink)
    }

    $changed = $false
    foreach ($gitlink in $required) {
        if ([string]::IsNullOrWhiteSpace($baseGitlink) -or -not [string]::Equals($gitlink, $baseGitlink, [System.StringComparison]::OrdinalIgnoreCase)) {
            $changed = $true
            break
        }
    }

    return [pscustomobject]@{
        BaseGitlink = $baseGitlink
        HeadGitlink = $headGitlink
        RequiredGitlinks = $required.ToArray()
        ChangedFromBase = $changed
    }
}

function Get-WorkflowApprovedOriginRefsContainingCommit {
    param(
        [string]$SubmoduleRoot,
        [string]$Commit,
        [string]$Stage = "approved-origin-reachability"
    )

    return Invoke-WorkflowGit @("for-each-ref", "refs/remotes/origin/avalonia", "--contains", $Commit, "--format=%(refname:short)") $SubmoduleRoot $Stage "Unable to inspect approved upstream task branches containing the requested commit."
}

function Assert-WorkflowSubmoduleBranchesRecoverable {
    param(
        [string]$SubmoduleRoot,
        [string]$ExpectedRemote = $script:AgentWorkflowDefaultSubmoduleRemote,
        [string]$Stage = "cleanup-submodule-branches"
    )

    Assert-WorkflowSubmoduleRemote $SubmoduleRoot $ExpectedRemote | Out-Null
    $proofNamespace = $script:AgentWorkflowRemoteProofNamespace
    $oldProofRefs = Invoke-WorkflowGit @("for-each-ref", $proofNamespace, "--format=%(refname)") $SubmoduleRoot $Stage "Unable to inspect the workflow-owned remote-proof namespace before cleanup review."
    foreach ($ref in @(ConvertFrom-WorkflowOutputLines $oldProofRefs)) {
        Invoke-WorkflowGit @("update-ref", "-d", $ref) $SubmoduleRoot $Stage "Unable to clear a stale workflow-owned remote-proof ref before cleanup review." | Out-Null
    }
    Invoke-WorkflowGit @("fetch", "--quiet", "--no-tags", "origin", "+refs/heads/*:${proofNamespace}/*") $SubmoduleRoot "$Stage-fetch" "Unable to fetch authoritative upstream/opencode remote heads before cleanup recoverability review." | Out-Null

    $branchText = Invoke-WorkflowGit @("for-each-ref", "refs/heads", "--format=%(refname:short)%09%(objectname)") $SubmoduleRoot $Stage "Unable to enumerate local upstream/opencode branches before cleanup."
    if ([string]::IsNullOrWhiteSpace($branchText)) {
        return "no local upstream branches"
    }

    $unrecoverable = @()
    foreach ($line in ($branchText -split "`r?`n")) {
        if ([string]::IsNullOrWhiteSpace($line)) {
            continue
        }

        $parts = $line -split "`t", 2
        if ($parts.Count -ne 2 -or [string]::IsNullOrWhiteSpace($parts[0]) -or [string]::IsNullOrWhiteSpace($parts[1])) {
            Stop-Workflow $Stage "A local upstream/opencode branch entry had an unexpected shape." @{
                branchEntry = $line
            }
        }

        $containingRefs = Invoke-WorkflowGit @("for-each-ref", $proofNamespace, "--contains", $parts[1], "--format=%(refname)") $SubmoduleRoot $Stage "Unable to prove local upstream/opencode branch recoverability before cleanup."
        if ([string]::IsNullOrWhiteSpace($containingRefs)) {
            $unrecoverable += "$($parts[0])@$($parts[1])"
        }
    }

    if ($unrecoverable.Count -gt 0) {
        Stop-Workflow $Stage "Local upstream/opencode branch tips are not reachable from the configured remote; refusing task-worktree cleanup." @{
            submoduleRoot = $SubmoduleRoot
            remote = $ExpectedRemote
            unrecoverableBranches = ($unrecoverable -join ", ")
            next = "Publish or otherwise preserve the reported task-scoped source through an explicitly authorized route, then rerun closeout recovery."
        }
    }

    return "all local upstream branch tips reachable from origin"
}

function Resolve-WorkflowUpstreamPublicationBranch {
    param(
        [string]$SubmoduleRoot,
        [string]$Commit,
        [string]$PreferredBranch,
        [string]$Stage = "submodule-publication-branch"
    )

    if (-not [string]::IsNullOrWhiteSpace($PreferredBranch)) {
        Assert-WorkflowBranchName $PreferredBranch "avalonia/" $Stage
        $preferredRef = "refs/heads/$PreferredBranch"
        if (-not (Test-WorkflowGitSuccess @("show-ref", "--verify", "--quiet", $preferredRef) $SubmoduleRoot)) {
            Stop-Workflow $Stage "The requested upstream publication branch does not exist locally." @{
                branch = $PreferredBranch
                commit = $Commit
            }
        }
        $preferredTip = Invoke-WorkflowGit @("rev-parse", $preferredRef) $SubmoduleRoot $Stage "Unable to read the requested upstream publication branch."
        if (-not [string]::Equals($preferredTip, $Commit, [System.StringComparison]::OrdinalIgnoreCase)) {
            Stop-Workflow $Stage "The requested upstream publication branch tip does not equal the parent-recorded gitlink." @{
                branch = $PreferredBranch
                branchTip = $preferredTip
                parentGitlink = $Commit
            }
        }
        return $PreferredBranch
    }

    $candidateText = Invoke-WorkflowGit @("for-each-ref", "refs/heads/avalonia", "--points-at", $Commit, "--format=%(refname:short)") $SubmoduleRoot $Stage "Unable to resolve a local upstream task branch for the parent-recorded gitlink."
    $candidates = @()
    if (-not [string]::IsNullOrWhiteSpace($candidateText)) {
        $candidates = @($candidateText -split "`r?`n" | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
    }
    if ($candidates.Count -ne 1) {
        Stop-Workflow $Stage "Automatic publication requires exactly one local avalonia/... branch whose tip equals the parent-recorded gitlink." @{
            parentGitlink = $Commit
            candidateBranches = $(if ($candidates.Count -eq 0) { "<none>" } else { $candidates -join ", " })
            next = "Create/retain one exact task-scoped avalonia/... branch or rerun closeout with the explicit upstream branch after verifying lineage."
        }
    }

    Assert-WorkflowBranchName $candidates[0] "avalonia/" $Stage
    return $candidates[0]
}

function Publish-WorkflowUpstreamCommit {
    param(
        [string]$SubmoduleRoot,
        [string]$Commit,
        [string]$BranchName,
        [string]$ExpectedRemote = $script:AgentWorkflowDefaultSubmoduleRemote,
        [string]$Stage = "submodule-publication"
    )

    Assert-WorkflowSubmoduleRemote $SubmoduleRoot $ExpectedRemote | Out-Null
    Assert-WorkflowBranchName $BranchName "avalonia/" $Stage
    if (-not (Test-WorkflowGitSuccess @("cat-file", "-e", "${Commit}^{commit}") $SubmoduleRoot)) {
        Stop-Workflow $Stage "The exact upstream commit is unavailable in the assigned submodule checkout." @{
            commit = $Commit
            branch = $BranchName
        }
    }

    $localRef = "refs/heads/$BranchName"
    if (-not (Test-WorkflowGitSuccess @("show-ref", "--verify", "--quiet", $localRef) $SubmoduleRoot)) {
        Stop-Workflow $Stage "The exact upstream task branch is unavailable locally." @{
            commit = $Commit
            branch = $BranchName
        }
    }
    $localTip = Invoke-WorkflowGit @("rev-parse", $localRef) $SubmoduleRoot $Stage "Unable to read the local upstream task branch tip."
    if (-not [string]::Equals($localTip, $Commit, [System.StringComparison]::OrdinalIgnoreCase)) {
        Stop-Workflow $Stage "The local upstream task branch tip does not equal the commit selected for publication." @{
            commit = $Commit
            branch = $BranchName
            branchTip = $localTip
        }
    }

    Invoke-WorkflowGit @("fetch", "origin") $SubmoduleRoot "$Stage-fetch" "Unable to fetch the configured upstream fork before publication." | Out-Null
    $remoteRef = "refs/remotes/origin/$BranchName"
    $shouldPush = $false
    $state = "already reachable"
    if (-not (Test-WorkflowRemoteBranchExists $SubmoduleRoot $BranchName)) {
        $shouldPush = $true
        $state = "created remote branch"
    }
    else {
        Invoke-WorkflowGit @("fetch", "origin", "refs/heads/${BranchName}:refs/remotes/origin/${BranchName}") $SubmoduleRoot "$Stage-fetch-branch" "Unable to fetch the existing upstream task branch before ancestry classification." | Out-Null
        $remoteTip = Invoke-WorkflowGit @("rev-parse", $remoteRef) $SubmoduleRoot $Stage "Unable to read the fetched upstream task branch tip."
        if ([string]::Equals($remoteTip, $Commit, [System.StringComparison]::OrdinalIgnoreCase)) {
            $state = "remote branch already equals commit"
        }
        elseif (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", $remoteRef, $Commit) $SubmoduleRoot) {
            $shouldPush = $true
            $state = "fast-forwarded remote branch"
        }
        elseif (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", $Commit, $remoteRef) $SubmoduleRoot) {
            $state = "remote branch already contains commit"
        }
        else {
            Stop-Workflow $Stage "The upstream task branch has diverged; refusing non-fast-forward publication." @{
                branch = $BranchName
                localCommit = $Commit
                remoteCommit = $remoteTip
                remote = $ExpectedRemote
            }
        }
    }

    if ($shouldPush) {
        Assert-WorkflowRemotePushAuthority $SubmoduleRoot $ExpectedRemote "$Stage-push-authority" | Out-Null
        Write-WorkflowStep "Publishing exact upstream/opencode commit to task branch $BranchName."
        Invoke-WorkflowGit @("-c", "push.followTags=false", "-c", "remote.origin.mirror=false", "push", "origin", "${Commit}:refs/heads/$BranchName") $SubmoduleRoot "$Stage-push" "Unable to publish the exact upstream task commit for gitlink fetchability." | Out-Null
        Invoke-WorkflowGit @("fetch", "origin", "refs/heads/${BranchName}:refs/remotes/origin/${BranchName}") $SubmoduleRoot "$Stage-fetch-published" "Unable to fetch the published upstream task branch." | Out-Null
    }

    if (-not (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", $Commit, $remoteRef) $SubmoduleRoot)) {
        Stop-Workflow $Stage "The approved upstream task branch does not contain the exact commit after publication." @{
            branch = $BranchName
            commit = $Commit
            remote = $ExpectedRemote
        }
    }

    return [pscustomobject]@{
        Branch = $BranchName
        Commit = $Commit
        State = $state
        Pushed = $shouldPush
    }
}

function Ensure-WorkflowOutgoingSubmoduleGitlinksPublished {
    param(
        [string]$RepoRoot,
        [string]$ExpectedRemote = $script:AgentWorkflowDefaultSubmoduleRemote,
        [string]$PreferredBranch,
        [string]$BaseRef = "origin/dev",
        [string]$HeadRef = "HEAD",
        [string]$Stage = "gitlink-publication"
    )

    $state = Get-WorkflowCloseoutGitlinkState $RepoRoot $BaseRef $HeadRef $Stage
    if ([string]::IsNullOrWhiteSpace($state.HeadGitlink)) {
        if (-not [string]::IsNullOrWhiteSpace($state.BaseGitlink) -or $state.RequiredGitlinks.Count -gt 0) {
            Stop-Workflow $Stage "The final parent commit removes upstream/opencode after the reviewed history selected a gitlink; refusing automatic publication/closeout." @{
                baseGitlink = $state.BaseGitlink
                outgoingGitlinks = $(if ($state.RequiredGitlinks.Count -eq 0) { "<none>" } else { $state.RequiredGitlinks -join ", " })
                next = "Treat submodule removal as an explicit separately reviewed workflow change rather than this publication route."
            }
        }
        return [pscustomobject]@{
            ChangedFromBase = $false
            HeadGitlink = $null
            RequiredGitlinks = @()
            Branch = $null
            State = "not applicable; upstream/opencode gitlink absent"
            Pushed = $false
        }
    }

    Invoke-WorkflowGit @("submodule", "update", "--init", "--", "upstream/opencode") $RepoRoot "$Stage-init" "Unable to initialize upstream/opencode at the parent-recorded gitlink before publication review." | Out-Null
    $submoduleRoot = Get-WorkflowSubmodulePath $RepoRoot
    Assert-WorkflowSubmoduleRemote $submoduleRoot $ExpectedRemote | Out-Null
    $trackedStatus = Invoke-WorkflowGit @("status", "--short", "--untracked-files=no") $submoduleRoot "$Stage-status" "Unable to inspect upstream/opencode tracked status before publication."
    if (-not [string]::IsNullOrWhiteSpace($trackedStatus)) {
        Stop-Workflow $Stage "upstream/opencode has uncommitted tracked changes; refusing publication." @{
            submoduleRoot = $submoduleRoot
            status = $trackedStatus
        }
    }
    $submoduleHead = Invoke-WorkflowGit @("rev-parse", "HEAD") $submoduleRoot "$Stage-head" "Unable to read upstream/opencode HEAD before publication."
    if (-not [string]::Equals($submoduleHead, $state.HeadGitlink, [System.StringComparison]::OrdinalIgnoreCase)) {
        Stop-Workflow $Stage "The assigned submodule checkout does not match the parent-recorded gitlink." @{
            parentGitlink = $state.HeadGitlink
            submoduleHead = $submoduleHead
        }
    }

    Invoke-WorkflowGit @("fetch", "origin") $submoduleRoot "$Stage-fetch" "Unable to fetch the configured upstream fork before gitlink reachability review." | Out-Null
    Invoke-WorkflowGit @("fetch", "--prune", "origin", "+refs/heads/avalonia/*:refs/remotes/origin/avalonia/*") $submoduleRoot "$Stage-fetch-approved" "Unable to fetch approved upstream task branches before gitlink reachability review." | Out-Null
    foreach ($gitlink in $state.RequiredGitlinks) {
        if (-not (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", $gitlink, $state.HeadGitlink) $submoduleRoot)) {
            Stop-Workflow $Stage "An outgoing gitlink is not an ancestor of the final parent-recorded upstream commit." @{
                outgoingGitlink = $gitlink
                finalGitlink = $state.HeadGitlink
                next = "Publish the separate safe lineage explicitly or replace the parent history through a repository-authorized clean route before closeout."
            }
        }
    }

    $unpublished = @()
    foreach ($gitlink in $state.RequiredGitlinks) {
        $refs = Get-WorkflowApprovedOriginRefsContainingCommit $submoduleRoot $gitlink $Stage
        if ([string]::IsNullOrWhiteSpace($refs)) {
            $unpublished += $gitlink
        }
    }

    if ($unpublished.Count -eq 0) {
        return [pscustomobject]@{
            ChangedFromBase = $state.ChangedFromBase
            HeadGitlink = $state.HeadGitlink
            RequiredGitlinks = $state.RequiredGitlinks
            Branch = $null
            State = "all required gitlinks already reachable from approved upstream task branches"
            Pushed = $false
        }
    }

    $branch = Resolve-WorkflowUpstreamPublicationBranch $submoduleRoot $state.HeadGitlink $PreferredBranch "$Stage-branch"
    $publication = Publish-WorkflowUpstreamCommit $submoduleRoot $state.HeadGitlink $branch $ExpectedRemote $Stage

    foreach ($gitlink in $state.RequiredGitlinks) {
        $refs = Get-WorkflowApprovedOriginRefsContainingCommit $submoduleRoot $gitlink $Stage
        if ([string]::IsNullOrWhiteSpace($refs)) {
            Stop-Workflow $Stage "An outgoing parent gitlink remains unreachable after upstream publication." @{
                gitlink = $gitlink
                publishedBranch = $branch
                remote = $ExpectedRemote
            }
        }
    }

    return [pscustomobject]@{
        ChangedFromBase = $state.ChangedFromBase
        HeadGitlink = $state.HeadGitlink
        RequiredGitlinks = $state.RequiredGitlinks
        Branch = $publication.Branch
        State = $publication.State
        Pushed = $publication.Pushed
    }
}

function Prepare-WorkflowProtectedRootSubmoduleForTarget {
    param(
        [string]$ProtectedRoot,
        [string]$TargetRef = "origin/dev",
        [string]$ExpectedRemote = $script:AgentWorkflowDefaultSubmoduleRemote,
        [string]$Stage = "root-submodule-prefetch"
    )

    $targetGitlink = Get-WorkflowSubmoduleGitlink $ProtectedRoot $TargetRef $Stage
    if ([string]::IsNullOrWhiteSpace($targetGitlink)) {
        return "not applicable; target has no upstream/opencode gitlink"
    }

    $submoduleStatus = Invoke-WorkflowGit @("submodule", "status", "--", "upstream/opencode") $ProtectedRoot $Stage "Unable to inspect protected-root upstream/opencode before fast-forward."
    if ([string]::IsNullOrWhiteSpace($submoduleStatus) -or $submoduleStatus.StartsWith("U", [System.StringComparison]::Ordinal)) {
        Stop-Workflow $Stage "Protected-root upstream/opencode state is unavailable or conflicted before fast-forward." @{
            protectedRoot = $ProtectedRoot
            submoduleStatus = $submoduleStatus
        }
    }
    if ($submoduleStatus.StartsWith("-", [System.StringComparison]::Ordinal)) {
        Invoke-WorkflowGit @("submodule", "update", "--init", "--", "upstream/opencode") $ProtectedRoot $Stage "Unable to initialize protected-root upstream/opencode before changed-gitlink prefetch." | Out-Null
        $submoduleStatus = Invoke-WorkflowGit @("submodule", "status", "--", "upstream/opencode") $ProtectedRoot $Stage "Unable to verify protected-root upstream/opencode after initialization."
        if ([string]::IsNullOrWhiteSpace($submoduleStatus) -or
            $submoduleStatus.StartsWith("-", [System.StringComparison]::Ordinal) -or
            $submoduleStatus.StartsWith("U", [System.StringComparison]::Ordinal)) {
            Stop-Workflow $Stage "Protected-root upstream/opencode did not initialize cleanly before changed-gitlink prefetch." @{
                protectedRoot = $ProtectedRoot
                submoduleStatus = $submoduleStatus
            }
        }
    }

    $submoduleRoot = Get-WorkflowSubmodulePath $ProtectedRoot
    $trackedStatus = Invoke-WorkflowGit @("status", "--short", "--untracked-files=no") $submoduleRoot $Stage "Unable to inspect protected-root upstream/opencode before prefetch."
    if (-not [string]::IsNullOrWhiteSpace($trackedStatus)) {
        Stop-Workflow $Stage "Protected-root upstream/opencode has tracked changes; refusing prefetch/alignment." @{
            submoduleRoot = $submoduleRoot
            status = $trackedStatus
        }
    }
    Assert-WorkflowSubmoduleRemote $submoduleRoot $ExpectedRemote | Out-Null
    Invoke-WorkflowGit @("fetch", "--prune", "origin", "+refs/heads/avalonia/*:refs/remotes/origin/avalonia/*") $submoduleRoot $Stage "Unable to fetch approved upstream task branches before parent fast-forward." | Out-Null
    if (-not (Test-WorkflowGitSuccess @("cat-file", "-e", "${targetGitlink}^{commit}") $submoduleRoot)) {
        Stop-Workflow $Stage "The target parent gitlink is unavailable after fetching the configured upstream fork." @{
            targetGitlink = $targetGitlink
            remote = $ExpectedRemote
            protectedRoot = $ProtectedRoot
        }
    }
    $containingRefs = Get-WorkflowApprovedOriginRefsContainingCommit $submoduleRoot $targetGitlink $Stage
    if ([string]::IsNullOrWhiteSpace($containingRefs)) {
        Stop-Workflow $Stage "The target parent gitlink is not reachable from an approved upstream task branch after prefetch." @{
            targetGitlink = $targetGitlink
            remote = $ExpectedRemote
            protectedRoot = $ProtectedRoot
        }
    }

    return "prefetched and verified target gitlink $targetGitlink"
}

function Align-WorkflowProtectedRootSubmodule {
    param(
        [string]$ProtectedRoot,
        [string]$ExpectedRemote = $script:AgentWorkflowDefaultSubmoduleRemote,
        [string]$Stage = "root-submodule-align"
    )

    $targetGitlink = Get-WorkflowSubmoduleGitlink $ProtectedRoot "HEAD" $Stage
    if ([string]::IsNullOrWhiteSpace($targetGitlink)) {
        return "not applicable; root has no upstream/opencode gitlink"
    }
    $submoduleStatus = Invoke-WorkflowGit @("submodule", "status", "--", "upstream/opencode") $ProtectedRoot $Stage "Unable to inspect protected-root upstream/opencode alignment."
    if ([string]::IsNullOrWhiteSpace($submoduleStatus) -or $submoduleStatus.StartsWith("U", [System.StringComparison]::Ordinal)) {
        Stop-Workflow $Stage "Protected-root upstream/opencode state is unavailable or conflicted." @{
            protectedRoot = $ProtectedRoot
            submoduleStatus = $submoduleStatus
        }
    }

    if ($submoduleStatus.StartsWith("-", [System.StringComparison]::Ordinal)) {
        Invoke-WorkflowGit @("submodule", "update", "--init", "--", "upstream/opencode") $ProtectedRoot $Stage "Unable to initialize protected-root upstream/opencode at the recorded gitlink." | Out-Null
    }
    elseif ($submoduleStatus.StartsWith("+", [System.StringComparison]::Ordinal)) {
        $submoduleRoot = Get-WorkflowSubmodulePath $ProtectedRoot
        $trackedStatus = Invoke-WorkflowGit @("status", "--short", "--untracked-files=no") $submoduleRoot $Stage "Unable to inspect protected-root upstream/opencode before alignment."
        if (-not [string]::IsNullOrWhiteSpace($trackedStatus)) {
            Stop-Workflow $Stage "Protected-root upstream/opencode has tracked changes; refusing alignment." @{
                submoduleRoot = $submoduleRoot
                status = $trackedStatus
            }
        }
        Assert-WorkflowSubmoduleRemote $submoduleRoot $ExpectedRemote | Out-Null
        Invoke-WorkflowGit @("fetch", "--prune", "origin", "+refs/heads/avalonia/*:refs/remotes/origin/avalonia/*") $submoduleRoot $Stage "Unable to fetch approved upstream task branches before protected-root alignment." | Out-Null
        if (-not (Test-WorkflowGitSuccess @("cat-file", "-e", "${targetGitlink}^{commit}") $submoduleRoot)) {
            Stop-Workflow $Stage "The protected-root recorded gitlink is unavailable after fetching the configured upstream fork." @{
                targetGitlink = $targetGitlink
                remote = $ExpectedRemote
            }
        }
        $containingRefs = Get-WorkflowApprovedOriginRefsContainingCommit $submoduleRoot $targetGitlink $Stage
        if ([string]::IsNullOrWhiteSpace($containingRefs)) {
            Stop-Workflow $Stage "The protected-root recorded gitlink is not reachable from an approved upstream task branch." @{
                targetGitlink = $targetGitlink
                remote = $ExpectedRemote
            }
        }
        Invoke-WorkflowGit @("submodule", "update", "--init", "--no-fetch", "--", "upstream/opencode") $ProtectedRoot $Stage "Unable to align protected-root upstream/opencode to the prefetched gitlink." | Out-Null
    }

    $finalStatus = Invoke-WorkflowGit @("submodule", "status", "--", "upstream/opencode") $ProtectedRoot $Stage "Unable to verify protected-root upstream/opencode after alignment."
    $submoduleRoot = Get-WorkflowSubmodulePath $ProtectedRoot
    $actualHead = Invoke-WorkflowGit @("rev-parse", "HEAD") $submoduleRoot $Stage "Unable to read protected-root upstream/opencode HEAD after alignment."
    if (-not $finalStatus.StartsWith(" ", [System.StringComparison]::Ordinal) -or
        -not [string]::Equals($actualHead, $targetGitlink, [System.StringComparison]::OrdinalIgnoreCase)) {
        Stop-Workflow $Stage "Protected-root upstream/opencode is not aligned to the recorded gitlink." @{
            targetGitlink = $targetGitlink
            submoduleHead = $actualHead
            submoduleStatus = $finalStatus
        }
    }

    return "aligned to $targetGitlink"
}

function Sync-WorkflowProtectedRootToOriginDev {
    param(
        [string]$ProtectedRoot,
        [string]$RemoteCommit,
        [string]$ExpectedRemote = $script:AgentWorkflowDefaultSubmoduleRemote,
        [string]$Stage = "root-sync"
    )

    $rootBranch = Get-WorkflowBranch $ProtectedRoot
    $rootStatus = Get-WorkflowStatusShort $ProtectedRoot
    Invoke-WorkflowGit @("fetch", "origin") $ProtectedRoot "$Stage-fetch" "Unable to fetch origin in protected root during post-push review." | Out-Null
    if ($rootBranch -ne "dev" -or -not [string]::IsNullOrWhiteSpace($rootStatus)) {
        return "skipped: branch=$rootBranch status=$rootStatus"
    }
    if (-not (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", "dev", "origin/dev") $ProtectedRoot)) {
        return "skipped: local dev not ancestor of origin/dev"
    }

    $currentGitlink = Get-WorkflowSubmoduleGitlink $ProtectedRoot "dev" $Stage
    $targetGitlink = Get-WorkflowSubmoduleGitlink $ProtectedRoot "origin/dev" $Stage
    $prefetch = "not needed; gitlink unchanged"
    if (-not [string]::Equals($currentGitlink, $targetGitlink, [System.StringComparison]::OrdinalIgnoreCase)) {
        $prefetch = Prepare-WorkflowProtectedRootSubmoduleForTarget $ProtectedRoot "origin/dev" $ExpectedRemote "$Stage-submodule-prefetch"
    }

    Invoke-WorkflowGit @("merge", "--ff-only", "origin/dev") $ProtectedRoot "$Stage-ff" "Unable to fast-forward protected root local dev to origin/dev." | Out-Null
    $alignment = Align-WorkflowProtectedRootSubmodule $ProtectedRoot $ExpectedRemote "$Stage-submodule-align"
    return "fast-forwarded to $RemoteCommit; $prefetch; $alignment"
}

function Assert-WorkflowProtectedRootReadyForCleanup {
    param(
        [string]$ProtectedRoot,
        [string]$Stage = "cleanup-protected-root"
    )

    $rootBranch = Get-WorkflowBranch $ProtectedRoot
    $rootStatus = Get-WorkflowStatusShort $ProtectedRoot
    if ($rootBranch -ne "dev" -or -not [string]::IsNullOrWhiteSpace($rootStatus)) {
        Stop-Workflow $Stage "Protected root must be clean on local dev before task-worktree removal." @{
            protectedRoot = $ProtectedRoot
            branch = $rootBranch
            status = $rootStatus
        }
    }
    if (-not (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", "dev", "origin/dev") $ProtectedRoot)) {
        Stop-Workflow $Stage "Protected root local dev is not an ancestor of origin/dev; refusing task-worktree removal." @{
            protectedRoot = $ProtectedRoot
        }
    }

    return "clean local dev; ancestor of origin/dev"
}

function Assert-WorkflowRecoveryPublicationReady {
    param(
        [string]$TaskRoot,
        [string]$ExpectedBranch,
        [string]$CoordinatorRoot,
        [string]$ExpectedOriginDevCommit,
        [string]$Stage = "recovery-publication-preflight"
    )

    $actualRoot = Get-WorkflowRepoRoot $TaskRoot
    if (-not (Test-PathEqual $actualRoot $TaskRoot)) {
        Stop-Workflow $Stage "Recovery task path is not its own Git top-level before publication review." @{
            taskWorktree = $TaskRoot
            actualGitRoot = $actualRoot
        }
    }
    if (-not (Test-WorkflowRegisteredWorktree $CoordinatorRoot $TaskRoot $Stage)) {
        Stop-Workflow $Stage "Recovery task path is not a registered worktree of the protected-root coordinator." @{
            taskWorktree = $TaskRoot
            coordinatorRoot = $CoordinatorRoot
        }
    }
    $actualBranch = Get-WorkflowBranch $TaskRoot
    if ($actualBranch -ne $ExpectedBranch) {
        Stop-Workflow $Stage "Recovery task branch does not match the requested branch before publication review." @{
            taskWorktree = $TaskRoot
            expectedBranch = $ExpectedBranch
            actualBranch = $actualBranch
        }
    }
    $trackedStatus = Get-WorkflowTrackedStatusShort $TaskRoot
    if (-not [string]::IsNullOrWhiteSpace($trackedStatus)) {
        Stop-Workflow $Stage "Recovery task worktree has tracked changes before publication review." @{
            taskWorktree = $TaskRoot
            status = $trackedStatus
        }
    }
    Assert-WorkflowNoUnmergedPaths $TaskRoot
    $taskOriginDev = Invoke-WorkflowGit @("rev-parse", "origin/dev") $TaskRoot $Stage "Unable to read task-worktree origin/dev before recovery publication."
    if (-not [string]::Equals($taskOriginDev, $ExpectedOriginDevCommit, [System.StringComparison]::OrdinalIgnoreCase)) {
        Stop-Workflow $Stage "Task-worktree origin/dev does not equal the freshly fetched coordinator commit." @{
            taskWorktree = $TaskRoot
            taskOriginDev = $taskOriginDev
            coordinatorOriginDev = $ExpectedOriginDevCommit
        }
    }
    if (-not (Test-WorkflowGitSuccess @("merge-base", "--is-ancestor", "HEAD", "origin/dev") $TaskRoot)) {
        Stop-Workflow $Stage "Recovery task HEAD is not contained by origin/dev; refusing upstream publication." @{
            taskWorktree = $TaskRoot
            branch = $ExpectedBranch
        }
    }

    return "exact branch clean and contained by origin/dev"
}

function Write-WorkflowSummary {
    param([hashtable]$Values)

    Write-Host "[agent-workflow:summary] begin"
    foreach ($key in ($Values.Keys | Sort-Object)) {
        $value = $Values[$key]
        if ($null -eq $value) {
            $value = "<null>"
        }
        Write-Host "[agent-workflow:summary] ${key}: $value"
    }
    Write-Host "[agent-workflow:summary] end"
}
