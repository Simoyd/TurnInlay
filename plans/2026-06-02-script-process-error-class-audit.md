# Script And Process Error Class Audit

Date: 2026-06-02

## Status

- Phase: two-tier investigation recorded; no source/code fix has been implemented in this artifact.
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-wsl-windows-sidecar`.
- Branch: `ai/wsl-windows-sidecar-investigation`.
- Trigger: managed WSL sidecar startup failed on Windows/Ubuntu WSL with `oca-managed-wsl-runner: 1: set: Illegal option -`.
- Immediate root-cause finding from the preceding read-only investigation: `OpenCodeManagedWslRunnerSupervisor.CreateRunnerScript()` builds a `/bin/sh -lc` payload with `StringBuilder.AppendLine(...)`; on Windows this emits CRLF, so Ubuntu `/bin/sh` receives `set -eu\r` and exits before the sidecar starts.
- Current confidence: high for the CRLF root cause and medium/high for the adjacent source-level risk classes below. Live Windows/WSL validation was not run.
- Next action: use this file as the fix backlog for a separate implementation slice. Do not treat source/fake evidence here as support-ready managed WSL proof.

## User Goal

Run a two-tier investigation:

1. First wave: identify classes of errors similar to the managed WSL runner CRLF shell failure.
2. Second wave: investigate those classes throughout our app, scripts, process docs, and investigations/plans.
3. Record the findings in a Markdown file so the next implementation pass can fix them without redoing the audit.

## Scope

In scope:

- Generated shell scripts and process-launch payloads in `src/`, `tools/`, `samples/`, `tests/`, and root launchers.
- Repo helper scripts under `scripts/` and Windows launchers (`*.cmd`, `*.bat`, `*.ps1`) as source/process surfaces.
- Existing tests that prove or fail to prove script/process behavior.
- Current docs, plans, and investigations that might overclaim source/fake/manual proof.
- Security-adjacent script/process risks: env leakage, redaction, archive extraction, temp/cache cleanup, process lifetime, and persisted debug/sample state.

Out of scope for this investigation:

- Code fixes, refactors, test additions, launcher changes, or documentation policy changes beyond recording this audit.
- Running GUI apps, Windows launchers, WSL commands, builds, restores, formatters, or tests.
- Treating upstream `upstream/opencode` scripts as parent-repo-owned process authority. They were noted only where current repo tooling consumes or copies upstream content.

## Investigation Lanes

All subagents were read-only `investigate` lanes. They were instructed not to edit files, create worktrees, fetch, restore, build, test, launch GUI/WSL processes, stage, commit, push, or clean up.

### First Wave: Error-Class Taxonomy

| Lane | Session | Lens |
| --- | --- | --- |
| 1 | `session-id-0520` | Shell-script generation, newline/encoding, dialect, quoting, path, and shell-builtin classes. |
| 2 | `session-id-0519` | Process launch, `ProcessStartInfo`, environment, working directory, readiness, timeout, and error-reporting classes. |
| 3 | `session-id-0518` | Checked-in repo scripts, docs/playbooks, plans/investigations, helper drift, and script/process policy classes. |
| 4 | `session-id-0517` | Test/validation blind spots that allowed source/Linux tests to miss a Windows-generated WSL shell failure. |
| 5 | `session-id-0516` | Security/data-safety classes around secrets, env leakage, archive/copy, process kill, temp/cache permissions, and persisted diagnostics. |

### Second Wave: Occurrence Audits

| Lane | Session | Class family |
| --- | --- | --- |
| 1 | `session-id-0515` | Generated shell newlines, checked-in script EOL/modes, and shell dialect mismatches. |
| 2 | `session-id-0514` | Shell positional arguments, `sh -lc` sentinel behavior, quoting, and interpolation. |
| 3 | `session-id-0513` | Process launch, Windows `CreateProcessW`, working directories, command-line reconstruction, and shell-open boundaries. |
| 4 | `session-id-0512` | WSL path mapping, distro identity, env inheritance/export, and `wsl.exe` resolver consistency. |
| 5 | `session-id-0511` | Process lifetime, cleanup, readiness, output drain, timeout/cancellation, and error surfacing. |
| 6 | `session-id-0510` | Archive extraction/copy, symlink traversal, temp/cache permissions, recursive delete/move, and staging. |
| 7 | `session-id-0509` | Validation tags, fake/source proof, docs/plans overclaim risk, and manual blockers. |
| 8 | `session-id-0508` | Secrets, diagnostics, redaction, persisted state, locator files, and command/output logging. |

## Error-Class Taxonomy

The first wave classified the adjacent risk space into these concrete families:

1. Generated shell payload newline/encoding failures.
2. Shell dialect mismatches (`/bin/sh` vs `/bin/bash`, `pipefail`, bash-only syntax, POSIX assumptions).
3. Shell quoting/interpolation and `sh -lc` positional-argument alignment failures.
4. Windows `CreateProcessW`/`ProcessStartInfo` command-line reconstruction and wrapper argument forwarding failures.
5. WSL path mapping, distro identity, host environment inheritance/export, and `wsl.exe` resolver drift.
6. Process lifetime, readiness parsing, output drain races, cleanup targeting, timeout/cancellation, and error-reporting fidelity.
7. Archive extraction/copy, symlink/reparse/path traversal, temp/cache permissions, and recursive delete/move hazards.
8. Validation/process blind spots where string/fake/source tests can be overread as live Windows/WSL proof.
9. Secrets, diagnostics, redaction, persisted debug/sample state, and command/output logging risks.

## Priority Findings

### P0 - Confirmed Root Cause: Windows CRLF In Managed WSL Runner Script

| Finding | Classification | Evidence | Recommended fix direction |
| --- | --- | --- | --- |
| The managed WSL runner script is generated with platform newlines and passed to Ubuntu `/bin/sh -lc`. On Windows this can produce CRLF, causing `set -eu\r` to fail with `set: Illegal option -`. | Confirmed defect/high-risk | `src/OpenCodeAvalonia.Runtime/OpenCodeManagedWslRunnerSupervisor.cs:63-69`, `127-184`; substring-only test at `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeServerProcessLaunchTests.cs:104-142`. | Generate the runner script with explicit LF, not `AppendLine`/`Environment.NewLine`; add a no-CR invariant test. |

Existing safe contrasts:

- `OpenCodeManagedWslSidecarProvisioner.CreateInstallScript(...)` and `CreatePreflightScript(...)` use explicit `"\n"` joins before `/bin/sh -lc`.
- `OpenCodeRuntimeSidecarResolver` provenance script uses explicit `"\n"` joins.
- `OpenCodeAvalonia.SidecarEnsure` WSL build/cache scripts use explicit `"\n"` joins.
- Checked-in scripts are LF-normalized by `.gitattributes`; this does not protect runtime-generated strings.

### P1 - High-Risk Adjacent Source Findings

| Area | Finding | Evidence | Recommended fix direction |
| --- | --- | --- | --- |
| Runner readiness shell pattern | The runner validates IPv6 loopback with a shell `case` pattern containing `http://[::1]:*`; in shell patterns, unescaped `[...]` is a character class, not literal brackets. This may prevent managed WSL readiness for `::1`. | `OpenCodeManagedWslRunnerSupervisor.cs:157`; tests check only string presence at `OpenCodeServerProcessLaunchTests.cs:125-127`. | Escape literal brackets or otherwise parse/compare IPv6 endpoints without shell glob ambiguity. |
| SidecarEnsure WSL git/env path | Some SidecarEnsure WSL invocations are built through the generic git/tool path and inherit the full host environment rather than the WSL allowlist. | `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs:1439-1453`, `1788-1835`; allowlisted WSL helpers are at `1730-1777`. | Route WSL-backed git/tool invocations through the same clear-env allowlist helper used by other WSL calls. |
| Public control/runtime managed WSL validation | The picker/helper rejects control characters and only supports `Ubuntu`/`Ubuntu-*`, but control/runtime seams only check nonblank authority and leading `/`. | `OpenCodeControl.AutomaticStartup.cs:69-101`; `OpenCodeRuntimeSession.cs:333-358`; strict helper in `OpenCodeManagedWslWorkspaceSupport.cs:7-40`. | Reuse the strict managed WSL input helper at public control/runtime boundaries. |
| SidecarEnsure distro predicate drift | Tool accepts any name starting with `Ubuntu` case-insensitively; picker/runtime first slice supports exact `Ubuntu` or `Ubuntu-*`. | `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs:664-667`; plan expectation in `plans/2026-06-02-managed-wsl-distro-picker-unc-browse-plan.md`. | Align predicate and tests with the supported first-slice distro policy. |
| Runtime WSL runner/provisioning CWD | Some runtime-owned `wsl.exe` process runners do not set a neutral Windows `WorkingDirectory`, unlike the managed runner supervisor and SidecarEnsure WSL helper. | `OpenCodeManagedWslSidecarProvisioner.cs:42-88`; `OpenCodeManagedWslWorkspaceSupport.cs:371-450`; neutral CWD in `OpenCodeManagedWslRunnerSupervisor.cs:39-49`. | Use a neutral Windows working directory for every runtime-owned `wsl.exe` launch. |
| Windows command-line reconstruction | Custom `CreateProcessW` launch reconstructs a command line from `FileName` + `ArgumentList`; tests do not cover edge arguments. | `OpenCodeManagedSidecarProcessLauncher.cs:542-586`. | Add focused command-line quoting tests for empty args, quotes, trailing backslashes, newline/control chars, and length limits. |
| Windows launchers | `run-windows.cmd`, `debug-windows.cmd`, and sample `.bat` launchers forward raw `%*`; `*-windows.cmd` also enables delayed expansion. | `run-windows.cmd:36-49`; `debug-windows.cmd:37-63`; `run.bat`; `debug.bat`. | Add source/manual tests for literal `%`, `!`, `&`, parentheses, quotes, and spaces; consider array-preserving PowerShell/.NET launcher for long-term robustness. |
| Sample MSBuild `Exec` | Sample host project files concatenate optional package-source arguments into an MSBuild `Exec Command`. | `samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj`; `samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj`. | Prefer a non-shell task or reject unsafe values; add coverage for spaces/literal `%`. |
| Current-RID Windows Bun workspace | SidecarEnsure deletes/recreates a predictable temp workspace under `%TEMP%/oca-b/<hash>/s` and recursively copies source. | `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs:1381-1433`, `1514-1549`. | Use random/private staging and reparse-guarded delete/copy; avoid predictable recursive deletion without proving no junction/reparse component. |
| Current-RID source copy | Recursive copy follows reparse targets and can include untracked files; WSL tar copy uses `tar --dereference`. | `Program.cs:1447`, `1514-1549`. | Prefer `git archive` or a tracked-file list; reject or bound symlink/reparse targets. |
| Autosave/session path segments | Autosave and runtime-terminal rows use raw `SessionId` as a filesystem path segment. | `OpenCodeRuntimeSession.Snapshots.cs:1495-1520`; upstream id parsing at `OpenCodeRuntimeSession.ProtocolParsing.cs:24-31`. | Hash or strictly validate session IDs before using them as path segments; keep the original id in JSON metadata. |
| Managed WSL runner raw temp logs | Runner writes raw stdout/stderr files inside WSL runtime temp, then tails and removes them on normal cleanup. | `OpenCodeManagedWslRunnerSupervisor.cs:147-176`. | Keep `umask 077`; consider per-launch private directory/FIFO or crash-residual cleanup/hardening. |
| Zellij failure details and diagnostics | Zellij SampleHost details can append raw `exception.ToString()`; redaction coverage for sensitive exception text is partial. | `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:3244-3295`, `3984`; prior error-surfacing plan records partial redaction proof. | Apply shared redaction to sample failure details or add sensitive exception fixture tests before broader details surfaces. |
| DebugHost bridge shell-open fallback | DebugHost fallback uses `UseShellExecute=true` on `request.Target` after optional suppression, but does not reapply the control default-open guard. | `samples/OpenCodeAvalonia.DebugHost/DebugHostBridge.cs:60-85`; control guard in `OpenCodeDefaultExternalOpenLauncher.cs`. | Reuse `OpenCodeDefaultExternalOpenLauncher.CanOpenByDefault(...)` or equivalent before fallback shell open. |

### P2 - Medium/Low Follow-Up Risks And Coverage Gaps

| Area | Finding | Recommended fix direction |
| --- | --- | --- |
| Bare `sh`/`bash` paths | Some WSL sites use `sh` or `bash` rather than `/bin/sh` or `/bin/bash`; generally acceptable on Ubuntu but inconsistent. | Align only where it improves consistency and does not change behavior. |
| Runner optional `--pure` substitution | Uses command substitution to append `--pure`; currently safe because `pure` is constrained to `0|1`, but brittle. | Build arguments with an explicit branch instead of inline substitution. |
| Workspace validation shape | Path validation uses correct `$0` sentinel and `$1` path, but exact argument-shape tests are thin. | Add fake-runner tests for spaces, quotes, literal `%`, and `$0/$1` positions. |
| SidecarEnsure `wslpath` output | Tool mapping returns combined trimmed text instead of validating an absolute Linux path like runtime provisioner. | Reuse runtime-style validation semantics. |
| Launch env fingerprint | Shared-sidecar launch env fingerprint can include host `OPENCODE_*` values not exported to managed WSL launch env. | Ensure fingerprint material reflects actual launched environment to avoid lease over-fragmentation. |
| SidecarEnsure timeout/drain | Tool timeout path kills process tree and throws without a bounded wait/drain. | Add bounded wait and include captured redacted output. |
| Runtime version/provenance output | Some version/provenance failure messages include raw command output. | Use a central redactor for child command output where credentials or tokens could appear unexpectedly. |
| LSP broker tooling | Non-product broker redirects worker output and can leave child tooling state if worker exits unexpectedly. | Treat as secondary tooling; drain or remove unused redirects and consider kill-tree cleanup. |

## Findings By Class

### 1. Generated Shell Newlines And Checked-In Script EOL

| Occurrence | Classification | Notes |
| --- | --- | --- |
| `OpenCodeManagedWslRunnerSupervisor.CreateRunnerScript()` with `AppendLine` | Confirmed defect | Platform newline is executable shell input. |
| Runner script tests | Coverage gap | Assert fragments/secrets but not no-CR or shell parseability. |
| Runtime provisioner/resolver scripts | Safe contrast | Explicit LF with `string.Join("\n", ...)`. |
| SidecarEnsure WSL scripts | Safe contrast | Explicit LF. `pipefail` scripts are routed to bash. |
| Checked-in `.cmd`, `.bat`, `.ps1`, `.sh`-like files | Safe/process note | `.gitattributes` sets LF; agent lane found tracked script-like files LF and non-executable. |

### 2. Shell Dialect And Shell Pattern Semantics

| Occurrence | Classification | Notes |
| --- | --- | --- |
| `set -euo pipefail` scripts in SidecarEnsure | Safe contrast | Main WSL build/cache scripts use `/bin/bash`; tests assert `pipefail` scripts use bash. |
| Runner script under `/bin/sh` | Risk cluster | POSIX-ish, but same site has CRLF defect and possible IPv6 shell-pattern bug. |
| SidecarEnsure WSL copy script using bare `bash` | Low follow-up | Ubuntu should resolve `bash`; plan wording elsewhere says `/bin/bash`. |
| WSL picker validation using bare `sh` | Low follow-up | Single-line POSIX script; explicit `/bin/sh` would be more consistent. |

### 3. Shell Arguments, Quoting, And Interpolation

| Occurrence | Classification | Notes |
| --- | --- | --- |
| Managed WSL runner `sh -lc <script> oca-managed-wsl-runner <args...>` | Mostly safe shape | Tests assert sentinel and `$1..$6` positions. |
| Workspace validation path command | Mostly safe shape | Uses `--` sentinel and path as `$1`; exact shape tests can improve. |
| Runtime provenance script | Safe shape | Shell-quotes paths before embedding. |
| Provisioner install script | Mostly safe shape | Cache path segments are constrained; stamp here-doc deserves future delimiter/content awareness if stamp schema expands. |
| MSBuild `Exec` command strings | Material shell boundary | Optional args are string-spliced into a command. |
| `.cmd` raw `%*` forwarding | Material wrapper boundary | Fragile for metacharacters and delayed-expansion `!`. |

### 4. Process Launch And Windows Command-Line Reconstruction

| Occurrence | Classification | Notes |
| --- | --- | --- |
| `OpenCodeManagedSidecarProcessLauncher.CreateWindowsCommandLine(...)` | Material risk | Standard-looking quoting, but no edge tests for custom `CreateProcessW` path. |
| Current-RID sidecar launch | Safe contrast | `ArgumentList`, no shell, neutral CWD. |
| Managed WSL runner launch | Mostly safe shape | `ArgumentList`, full `wsl.exe`, neutral CWD, credentials not on command line. |
| Runtime WSL provisioning/workspace runners | Follow-up risk | Allowlisted env/full resolver, but inherited CWD. |
| SidecarEnsure WSL process runner | Safe contrast with gaps | Uses full `wsl.exe`, Windows tool CWD, env clearing for dedicated WSL helpers. |
| Default external open | Intended OS-shell boundary | Control route filters targets; DebugHost bridge fallback is broader. |

### 5. WSL Path, Distro, Env, And Resolver Consistency

| Occurrence | Classification | Notes |
| --- | --- | --- |
| `OpenCodeManagedWslWorkspaceSupport` helper | Safe/covered | Strict distro/path/control-char/UNC handling; picker uses it. |
| Control/runtime managed WSL seams | Confirmed risk | Weaker checks than helper. |
| Runtime managed WSL sidecar launch env | Safe/covered | Clears inherited env and exports generated credentials/diagnostic flag via `WSLENV`. |
| Picker WSL runner env | Safe/covered | Uses host env allowlist; regression covers `WSLENV`, custom credentials, `NPM_TOKEN`. |
| SidecarEnsure dedicated WSL helpers | Mostly safe | Clear env with an allowlist. |
| SidecarEnsure WSL git/direct calls | Confirmed risk | Generic paths can inherit full host env. |
| WSL executable resolvers | Drift risk | Runtime resolver, picker private resolver, and tool resolver should stay semantically aligned. |

### 6. Process Lifetime, Readiness, Timeout, And Error Output

| Occurrence | Classification | Notes |
| --- | --- | --- |
| Windows job-contained launcher | Safe source shape | Suspended create, job assignment, kill-on-close; live proof remains separate. |
| Managed WSL runner cleanup | Mostly safe source shape | `setsid`, verified process group, targeted TERM/KILL; live WSL cleanup not proven. |
| Runtime readiness drain | Follow-up risk | Early-exit formatter waits only 250ms for stdout/stderr drain tasks. |
| Provisioner/version timeout handling | Follow-up risk | Linked timeout/caller cancellation can blur root cause. |
| Workspace command runner | Safe contrast | Distinguishes timeout from caller cancellation and kills/waits. |
| SampleHost details surfaces | Follow-up risk | Some paths include raw exception text; broader error-surfacing work already records partial proof. |

### 7. Archive, Symlink, Temp, Cache, And Delete/Move

| Occurrence | Classification | Notes |
| --- | --- | --- |
| Managed WSL runtime package validator | Safe/covered | Rejects traversal, absolute paths, unexpected entries, unsupported types, count/size issues. |
| Managed WSL install script | Mostly safe | Symlink-prefix checks before cache/stage operations; tests assert guard order. |
| SidecarEnsure managed WSL auto-build archive | Mostly safe with gap | `git archive` is strong, but WSL extraction lacks the same pre-extraction tar-entry validation. |
| Windows Bun workspace temp root | Material risk | Predictable temp root + recursive delete/copy without reparse guard. |
| Windows recursive source copy | Material risk | Follows reparse targets and copies all filesystem entries except exclusions. |
| WSL tar copy | Material risk | `tar --dereference` can copy symlink target contents outside source. |
| Runtime autosave/session paths | Material risk | Raw `SessionId` as path segment. |

### 8. Validation And Process Documentation

| Occurrence | Classification | Notes |
| --- | --- | --- |
| `Risk=RuntimeSidecar` tests | Classification gap | Some managed WSL package/process-shape tests are tagged as runtime-sidecar risk without live artifact/start proof. |
| Managed WSL source/fake tests | Useful but not live proof | Fake runners/text inspection can miss Windows/WSL shell behavior, as the CRLF bug showed. |
| Current docs/plans | Mostly safe | Current-state and active plans generally record live Windows/GUI/WSL proof as manual/not run. |
| Launcher coverage | Gap | `.cmd` checks are text-level; no authorized live launcher proof in this audit. |
| Manual blockers | Still open | Native picker, live managed WSL runtime startup, GUI smoke, and cleanup proof remain manual/operator-owned. |

### 9. Secrets, Diagnostics, And Persisted State

| Occurrence | Classification | Notes |
| --- | --- | --- |
| Built-in sidecar credentials | Safe/covered | Env/`WSLENV`, not command line; startup output redaction tests exist. |
| Managed WSL runner temp stdout/stderr | Medium risk | Private `umask 077`, but crash residual raw logs can remain. |
| Runtime command/provenance output | Medium hardening gap | Some raw command output can enter exceptions. |
| DebugHost diagnostics locator/token | Accepted debug-local state | Bearer-protected loopback and default redaction; locator file is not share-safe. |
| Zellij shell state | Accepted sample-local private state | Persists workspace paths, session IDs, provider/model IDs and target state. |
| Zellij failure details | Medium hardening gap | Raw exception text can reach UI/details; add redaction fixture coverage before broadening. |
| SidecarEnsure command/output logging | Low/medium dev-tool risk | Full command/output diagnostics are useful but not a robust secret scrub boundary. |

## Recommended Fix Sequence

### Slice 1: Immediate Managed WSL Startup Bug

1. Generate `OpenCodeManagedWslRunnerSupervisor.CreateRunnerScript()` with explicit LF.
2. Add a no-CR unit test for the runner script payload.
3. Add or update a test covering the exact `set -eu\n` start and the `sh -lc` argument sentinel positions.
4. Re-run focused runtime launch tests and fast suite.
5. If authorized, manually re-run the Windows/Ubuntu managed WSL startup that originally failed.

### Slice 2: Same-Class Shell/Launch Hardening

1. Fix the runner IPv6 `case` pattern or avoid shell glob matching for endpoint validation.
2. Add `CreateWindowsCommandLine` edge tests.
3. Add exact argument-shape tests for WSL workspace validation/provisioning paths.
4. Set neutral CWD for all runtime-owned `wsl.exe` process runners.
5. Align bare `sh`/`bash` and `/bin/sh`/`/bin/bash` only where low-risk and covered.

### Slice 3: WSL Env/Policy Consistency

1. Route SidecarEnsure WSL-backed git/direct WSL calls through allowlisted clear-env helpers.
2. Align SidecarEnsure distro-name selection with `Ubuntu` / `Ubuntu-*` policy.
3. Reuse strict managed WSL input helper at public control/runtime boundaries.
4. Align or test all `wsl.exe` resolver implementations.

### Slice 4: Tooling Copy/Archive/Temp Safety

1. Replace current-RID Windows Bun workspace copy with tracked-source-only export or validated file list.
2. Harden temp workspace creation/deletion against reparse/junction/symlink attacks.
3. Avoid or bound `tar --dereference` with symlink target checks.
4. Add tar-entry prevalidation for WSL source extraction if the source route remains.
5. Hash or validate session IDs before using them as filesystem path segments.

### Slice 5: Diagnostics, Redaction, And Proof Classification

1. Add a shared process-output redactor for command output and exception details where generated credentials are known or token-like text may appear.
2. Add sensitive-fixture tests for Zellij failure details before broadening details surfaces.
3. Reclassify fake/package/process-shape tests that currently look like live `Risk=RuntimeSidecar` proof.
4. Add a manual Windows+Ubuntu proof checklist for cold/warm launcher, managed WSL startup, streaming/cancel, and cleanup of owned WSL process groups.

## Validation Strategy For Future Fixes

Minimum automated validation for source fixes:

- Focused tests for the touched class family.
- `dotnet build OpenCodeAvalonia.sln -m:1` when source changes are made.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` for normal code changes.
- Matching `Risk=<area>` slow groups when runtime sidecar/artifact behavior changes.

Manual/operator validation that remains required before support claims:

- Windows `run-windows.cmd` / `debug-windows.cmd` cold and warm managed WSL package paths.
- Native picker over `\\wsl.localhost\<UbuntuDistro>\...`.
- Managed WSL startup in Ubuntu WSL2 for an existing non-root default user.
- A live OpenCode request/stream/cancel in the managed WSL workspace.
- Process cleanup proof showing only owned WSL sidecar process groups are stopped and unrelated WSL processes survive.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Live Windows/Ubuntu WSL proof | Claim that managed WSL startup works after fixing CRLF | Operator-authorized Windows GUI/launcher + Ubuntu WSL2 environment | Agents must not launch GUI/Windows/WSL runtime by default | Source/fake/string audit only | Not authorized in this task | Not run | Run only after explicit authorization and source fix. |
| Native WSL UNC picker proof | Claim stable native Browse WSL support | Manual picker browse over `\\wsl.localhost\...` | Requires desktop interaction | Source/parser tests only | Not authorized in this task | Not run | Keep support wording blocked until operator proof. |
| SidecarEnsure env/copy hardening scope | Whether to fix toolchain env/copy risks now or defer | Product/tooling prioritization | Some findings are dev-tool hardening, not immediate user symptom | Recorded as later slices | Not decided | Open | Choose next implementation slice. |
| Public control/runtime managed WSL validation | Whether to harden public seams immediately | Product/API/runtime behavior decision if tests expose compatibility impact | Tightening accepted inputs can change host behavior | Recommend strict helper reuse | Not decided | Open | Decide during Slice 3 planning. |
| Secrets/persisted state threat model | Whether sample/debug private state needs stronger hardening | Product/security threat-model decision | Some state is accepted same-user debug/sample data | Record as private/not share-safe until hardened | Not decided | Open | Classify before changing persistence/export behavior. |

## Done Ledger

- [x] Loaded repo workflow guidance and used the existing WSL task worktree/branch.
- [x] Verified the task worktree and branch before investigation.
- [x] Ran first-wave read-only investigation lanes to classify adjacent script/process error classes.
- [x] Synthesized first-wave taxonomy into concrete class families.
- [x] Ran second-wave read-only investigation lanes for each class family.
- [x] Spot-checked high-priority second-wave claims against source before writing this artifact.
- [x] Recorded occurrence tables, priority findings, recommended fix sequence, validation strategy, and manual blockers.

## Human Decisions

None needed to record this investigation.

Decisions needed before implementation depend on the chosen slice:

- Whether to fix only the P0 runner CRLF bug first or include same-class shell/launch hardening in the same patch.
- Whether SidecarEnsure env/copy hardening should be part of the current managed WSL branch or deferred as tooling hardening.
- Whether to tighten public control/runtime managed WSL validation immediately.
- Whether to broaden sample/debug redaction and persistence hardening beyond known managed WSL startup surfaces.

## Validation Status For This Artifact

- Product build/tests: not applicable for this docs-only investigation artifact.
- Live Windows/WSL validation: not run.
- Docs validation: `git diff --check` passed; conflict-marker scan of the changed Markdown files passed.
