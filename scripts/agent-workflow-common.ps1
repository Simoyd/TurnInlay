Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$script:AgentWorkflowDefaultWorktreeParent = "C:\Users\operator\source\repos\worktrees"
$script:AgentWorkflowDefaultProtectedRoot = "C:\Users\operator\source\repos\OpenCodeAvalonia"
$script:AgentWorkflowDefaultSubmoduleRemote = "https://github.com/Simoyd/opencode.git"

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

function Assert-WorkflowSubmoduleRemote {
    param(
        [string]$SubmoduleRoot,
        [string]$ExpectedRemote = $script:AgentWorkflowDefaultSubmoduleRemote
    )

    $remote = Invoke-WorkflowGit @("remote", "get-url", "origin") $SubmoduleRoot "submodule-remote" "Unable to read upstream/opencode origin remote."
    if ($remote -ne $ExpectedRemote) {
        Stop-Workflow "submodule-remote" "upstream/opencode origin remote is not the configured fork remote." @{
            expectedRemote = $ExpectedRemote
            actualRemote = $remote
            submoduleRoot = $SubmoduleRoot
        }
    }

    return $remote
}

function Test-WorkflowRemoteBranchExists {
    param(
        [string]$RepoRoot,
        [string]$RemoteBranch
    )

    return Test-WorkflowGitSuccess @("ls-remote", "--exit-code", "--heads", "origin", $RemoteBranch) $RepoRoot
}

function Get-WorkflowOriginRefsContainingCommit {
    param(
        [string]$RepoRoot,
        [string]$Commit
    )

    return Invoke-WorkflowGit @("for-each-ref", "refs/remotes/origin", "--contains", $Commit, "--format=%(refname:short)") $RepoRoot "origin-ref-contains" "Unable to inspect origin refs containing the requested commit."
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
