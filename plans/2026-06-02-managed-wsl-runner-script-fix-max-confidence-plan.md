# Managed WSL Runner Script Fix Max-Confidence Plan

Date: 2026-06-02

## Status

- Phase: implementation-lane source/test fix applied; final automated validation lane passed; local handoff commit is the next action.
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-wsl-windows-sidecar`.
- Branch: `ai/wsl-windows-sidecar-investigation`.
- Current confidence: high for the source/test implementation shape; live Windows/Ubuntu WSL proof remains unrun and must not be implied.
- Next action: create the local task-branch handoff commit from the intended source, test, and plan changes only.

## Goal

Fix the managed WSL runner startup failure class that produced `oca-managed-wsl-runner: 1: set: Illegal option -` by making the generated `/bin/sh -lc` payload LF-only and strengthening focused regression tests. In the same narrow touchpoint, fix the adjacent bracketed IPv6 shell-pattern bug in the runner readiness validator.

## Scope

In scope:

- `src/OpenCodeAvalonia.Runtime/OpenCodeManagedWslRunnerSupervisor.cs` generated runner script only.
- Focused runtime launch/script tests in `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeServerProcessLaunchTests.cs`.
- Optional docs/plan status updates required by implementation evidence.

Out of scope:

- SidecarEnsure WSL env/copy/temp hardening.
- Public control/runtime managed WSL input tightening.
- Runtime WSL provisioning/workspace CWD hardening outside the runner supervisor.
- Windows `CreateProcessW` command-line edge-test expansion.
- DebugHost/Zellij redaction, persistence, or shell-open hardening.
- Manual Windows GUI, picker, or live WSL launch proof unless explicitly authorized.

## Authority Inputs

- `AGENTS.md` repo workflow and validation rules.
- `worktree-flow` skill for task-worktree and handoff rules.
- `max-confidence` skill for pre-implementation review rules.
- `plans/2026-06-02-script-process-error-class-audit.md` root-cause/audit backlog.
- Source target: `src/OpenCodeAvalonia.Runtime/OpenCodeManagedWslRunnerSupervisor.cs`.
- Test target: `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeServerProcessLaunchTests.cs`.

## Review Lanes

All lanes were read-only `investigate`/xhigh review lanes. They were instructed not to edit files, create worktrees, fetch, restore, build, test, launch GUI/WSL processes, stage, commit, push, or clean up.

| Lane | Session | Lens | Material result |
| --- | --- | --- | --- |
| 1 | `session-id-0507` | Generated shell semantics, LF/encoding, POSIX `/bin/sh`, readiness patterns | Keep Slice 1 narrow; generate explicit LF; include same-function IPv6 readiness-pattern fix; source tests are not live proof. |
| 2 | `session-id-0506` | Automated tests, acceptance criteria, proof quality | Assert no CR, exact `set -eu\n`, full `$1..$6` argument mapping including `launch_id`; do not tag source-shape tests as live `Risk=RuntimeSidecar` proof. |
| 3 | `session-id-0505` | Runtime/process safety, env/secrets, CWD, lifetime cleanup | Preserve current env, neutral CWD, credentials, graceful timeout, job/process-group cleanup boundaries; defer broader process hardening. |
| 4 | `session-id-0504` | Product boundary, docs truth, manual blockers, handoff integrity | No stronger support claim without manual/live proof; this lane inspected the protected root where the active task files were absent, so parent synthesis used the assigned task worktree evidence. |
| 5 | `session-id-0503` | Sequencing, smallest coherent slice, hidden coupling | Smallest coherent implementation is `CreateRunnerScript()` plus focused tests; include local IPv6 fix; defer all other audit backlog. |

## Current Plan

1. Change `OpenCodeManagedWslRunnerSupervisor.CreateRunnerScript()` so generated script lines are joined with explicit `\n`, not platform `AppendLine`/`Environment.NewLine`.
2. Preserve existing effective script shape, including the trailing newline, unless implementation finds a direct reason not to.
3. Fix the runner `validate_endpoint()` pattern so bracketed IPv6 loopback `http://[::1]:...` is matched literally or otherwise validated without shell glob bracket ambiguity.
4. Update focused launch/script tests to assert:
   - the `-lc` script contains no `\r`;
   - the script starts exactly with `set -eu\n`;
   - the script argument is immediately after `-lc`;
   - `$0` sentinel is `oca-managed-wsl-runner`;
   - `$1..$6` map to sidecar path, hostname, port, pure flag, diagnostics flag, and launch id;
   - the IPv6 readiness assertion no longer preserves the broken raw `http://[::1]:*` shell-glob pattern and instead proves the corrected literal-bracket behavior or parser shape.
5. Do not change broader WSL process runners, SidecarEnsure, sample hosts, public API validation, or diagnostic redaction in this slice.

## Defaults And Decisions Made

- Include the IPv6 readiness-pattern fix now because it is the same generated shell payload and same weak test surface.
- Treat source/unit tests as source regression proof only; do not claim support-ready managed WSL startup without manual/live proof.
- Keep the runner under `/bin/sh`; do not introduce bash-only features such as `pipefail`.
- Keep credentials in environment/`WSLENV`; do not move secrets onto command-line arguments.
- Keep existing runner process-group cleanup behavior and no broad WSL cleanup commands.
- Defer all non-runner audit backlog to later slices.

## Synthesized Review Findings

- The CRLF failure is source-local: the generated script is passed as the `/bin/sh -lc` payload and currently uses `StringBuilder.AppendLine`, which is platform-newline-sensitive.
- A Linux/WSL no-CR test may already pass before the fix, because `AppendLine` emits LF on Linux. The test is still valuable as a Windows regression guard, but proof also depends on source review and, later, manual Windows/WSL launch validation.
- Existing tests assert partial argument positions but stop before the launch id. The implementation test should cover the full generated argument contract.
- The current IPv6 shell pattern `http://[::1]:*` uses shell bracket syntax accidentally. Parent-side readiness parsing may still recover from raw sidecar output, but the runner's machine-readable ready marker should be fixed rather than left as the next same-function failure.
- One review lane read the protected root and did not see this task branch's files. Parent synthesis resolved this by using the assigned task worktree, which contains the active branch and committed audit artifact.

## Human Decisions

None.

Manual Windows/Ubuntu WSL proof remains a future authorization decision after implementation. Default for the implementation pass is to report it as `not run` or `blocked` unless explicitly authorized.

## Gaps, Concerns, And Blockers

| Item | Status | Handling |
| --- | --- | --- |
| Live Windows/Ubuntu managed WSL startup proof | Not authorized/not run | Do not claim stable managed WSL support from source tests. |
| Native Windows picker/UNC Browse proof | Not authorized/not run | Out of scope for this source fix. |
| Broader audit backlog | Deferred | Use `plans/2026-06-02-script-process-error-class-audit.md` for later slices. |
| Linux-only automated no-CR red/green signal | Limited | Treat as invariant/regression guard; source diff proves explicit LF generation. |

## Acceptance Criteria

- Runner script generation no longer depends on platform newlines.
- Generated script has no carriage returns and starts with `set -eu\n`.
- `/bin/sh -lc` argument layout is covered through `$0` and `$1..$6`.
- Runner readiness endpoint validation no longer uses the broken unescaped bracketed IPv6 shell glob.
- No credentials are added to command-line/script payloads.
- No broad WSL cleanup command is introduced.
- No out-of-scope audit backlog item is accidentally implemented.

## Validation Strategy

Minimum automated validation for the implementation pass:

1. Focused runtime launch tests, preferably exact or class-filtered around `OpenCodeServerProcessLaunchTests`.
2. `dotnet build OpenCodeAvalonia.sln -m:1` for source changes.
3. `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` for normal code-change coverage.
4. `git diff --check` and conflict-marker scan before commit.

Manual/operator validation remains separate and only after explicit authorization:

- Windows DebugHost/Zellij launch is not agent-run by default.
- Native picker over `\\wsl.localhost\<UbuntuDistro>\...` is not covered here.
- Live managed WSL sidecar startup/stream/cancel/cleanup proof is not covered by this source slice unless explicitly authorized.

## Implementation Handoff

Implement the narrow source/test change in this same task worktree/branch. Prefer the smallest local edit:

- Replace platform-newline script building with explicit LF joining in `CreateRunnerScript()`.
- Correct the local IPv6 readiness validation shape without rewriting the runner supervisor.
- Strengthen existing tests in `OpenCodeServerProcessLaunchTests.cs` rather than adding broad fixtures.
- Preserve existing public contracts and runtime boundaries.
- Commit the implementation locally after validation.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Live Windows/Ubuntu WSL proof | Claim that managed WSL startup works end-to-end after the fix | Explicit operator authorization for Windows GUI/launcher plus Ubuntu WSL2 environment | Agents must not launch GUI/Windows/WSL runtime by default | Automated source/unit proof only | Not authorized for this planning turn | Not run | Ask only if/when live proof is requested. |
| Native WSL UNC picker proof | Claim stable native Browse WSL support | Manual picker browse over `\\wsl.localhost\...` | Requires desktop interaction | Source/parser tests only | Not authorized for this planning turn | Not run | Keep support wording blocked until operator proof. |
| Broader audit backlog scope | Whether to fix SidecarEnsure/env/copy/public validation/redaction now | Product/tooling prioritization | Those items exceed the immediate runner failure | Defer to audit slices 2-5 | Defaulted by max-confidence review | Deferred | Implement only runner LF + IPv6 readiness in this slice. |
| Local implementation commit | Durable task-branch handoff | Handoff lane authorization after final validation | This lane must avoid push/merge/cleanup and stage only intended files | Create one local task-branch commit | Authorized by handoff prompt | Pending | Commit after scope, diff, whitespace, conflict-marker, staged-diff, and secret/noise checks pass. |

## Lifecycle Ledger

- [x] Loaded `worktree-flow` and `max-confidence` skills.
- [x] Verified assigned task worktree, branch, and clean status before planning.
- [x] Read the committed script/process audit artifact and key runner/test files.
- [x] Ran five read-only investigate/xhigh review lanes.
- [x] Synthesized review findings into this implementation handoff plan.
- [x] Implementation pass started under separate prompt.
- [x] Source/test fix implemented in `OpenCodeManagedWslRunnerSupervisor.cs` and `OpenCodeServerProcessLaunchTests.cs`.
- [x] Focused automated validation run: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter FullyQualifiedName~OpenCodeServerProcessLaunchTests` passed with 19 passed, 0 failed, 0 skipped.
- [x] Final validation lane run: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter FullyQualifiedName~OpenCodeServerProcessLaunchTests -m:1` passed with 19 passed; `dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 warnings/errors; `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed with 1069 tests; `git diff --check` passed; changed source/Markdown conflict-marker scan passed.
- [x] `Risk=RuntimeSidecar` recorded as not applicable for this narrow source-shape runner-script slice; live WSL proof was not authorized and `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` was unset.
- [x] Live Windows/Ubuntu WSL proof recorded as not run/not authorized.
- [ ] Local implementation commit created; authorized as the current handoff action after final commit-safety checks.
