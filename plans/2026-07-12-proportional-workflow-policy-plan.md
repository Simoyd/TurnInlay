# Proportional Workflow Policy And Helper Hardening Plan

Date: 2026-07-12
Status: Integrated to `origin/dev`; authorized task-worktree cleanup completed

## Goal

Implement the user-approved repository workflow updates as one coherent candidate:

- make independent review risk-triggered rather than fixed-count;
- reserve dated plans for broad, hard-risk, multi-owner, runtime/sidecar, release/publication, or genuinely blocked/manual work;
- route write owners, `scout`, and `investigate` by purpose and reach rather than by `high`/`xhigh` wording alone;
- classify equal, already-contained, task-ahead, and divergent Git histories explicitly in merge helpers;
- validate resolved path/reparse identity after Windows normal-removal failure, then fail closed instead of issuing an agent-run raw recursive deletion;
- make the upstream OpenCode `/commit` command commit-only while preserving explicit `PublishCurrent` publication before the parent gitlink commit;
- standardize fast validation on `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` and route slow/full validation through `scripts/run-slow-tests-with-sidecar.sh`;
- reconcile current authority, decisions, playbooks, README, CI, tests, and implementation records.

## Scope Boundaries

- Preserve protected-root, explicit parent-push, no-force, secret, publication-reachability, parallel-writer, completion-integrity, manual-evidence, and current-RID sidecar provenance constraints.
- Do not modify the upstream Effect skill, package-specific upstream `AGENTS.md` files, or root LSP/broker configuration.
- Treat Windows cleanup hardening as P1 defense in depth, per the user-reviewed audit conclusion; preserve normal `git worktree remove` and fail closed instead of using raw recursive deletion.
- The upstream command edit advances the `upstream/opencode` gitlink. The exact upstream commit must be published through the standing task-scoped `avalonia/...` authorization before the parent commit, and the runtime/SidecarEnsure source pins and affected provenance statements must remain aligned.
- Parent task-branch publication or merge remains outside this task unless separately authorized.

## Foundational Workflow-Policy Review Gate

The pre-implementation gate ran three independent read-only `investigate` lanes against this worktree. The requested profile was `gpt-5.5`/`xhigh`; the available `investigate` route supplied the platform's max-reasoning read-only role.

| Lane | Scope | Task/session identifier | Result |
| --- | --- | --- | --- |
| 1 | Proportional review/planning, purpose-based routing, authority reconciliation | `session-id-0290` | Conditional go for a coherent authority-wide update; no `AGENTS.md`-only patch. |
| 2 | Cleanup path identity, ancestry truth table, submodule publication/pin coupling, helper tests | `session-id-0289` | Conditional go with narrow deletion guard, four-way ancestry behavior, upstream publication, pin alignment, and durable tests. |
| 3 | Fast/slow validation entrypoints, CI/README drift, policy agreement scans | `session-id-0288` | Conditional go after command/document reconciliation and executable validation. |

### Review Synthesis

- Accept the need for one new durable proportional-coordination decision, partial-supersession notes on conflicting older decisions, and direct updates to current derivative docs.
- Accept one initial risk-scoped review wave, direct owner remediation, targeted re-review after local fixes, and cumulative re-review only after a named material invalidation. Explicit user-requested review counts remain authoritative.
- Accept purpose-first role routing and retain model/reasoning choice as a separate concern.
- Accept proportional planning while retaining lightweight acceptance/done checks, honest blocker reporting, documentation, validation, completion audit, and local task commits for ordinary work.
- Accept the four-way ancestry classifier and fail-closed shallow/error handling. Divergence must stop for intent review rather than being auto-merged.
- Accept a shared fail-closed Windows path-identity guard. Final cumulative review identified an unavoidable path-check/use race in a later `rmdir`, so agent-run raw recursive deletion is removed rather than retaining the fallback.
- Accept the upstream command change only with the existing explicit sequence: submodule commit, task-scoped `PublishCurrent`, parent pin/gitlink alignment and validation, parent local commit. Do not change the publication helper's standing authorization.
- Accept fast-command serialization drift fixes. Define full validation as the canonical fast suite plus helper-driven slow coverage; retain the specialized Windows lifecycle exception.
- Reject lane suggestions to change excluded Effect/package/LSP surfaces. Do not rewrite historical plan bodies merely to remove historical fixed-count evidence.

## Final Cumulative Review

Read-only comprehensive review task `session-id-0285` inspected committed candidate `4bdba278fb216ca310abbf6946a5e02fe633ed2b` and returned four P1 findings, all accepted:

1. remove agent-run raw recursive deletion because final-path validation could not bind a later `rmdir` to the same filesystem object;
2. require `-SidecarProofState` to be explicitly supplied whenever a changed gitlink is published, while retaining explicit `NotApplicable` for verified non-runtime source changes;
3. expand the harness with a pure closeout decision, explicit changed-gitlink posture cases, and real shallow-history fail-closed coverage, and run it under both PowerShell 7 and Windows PowerShell 5.1 in manual CI;
4. reconcile the README fast-suite sentence, CI release-readiness description, and plan commit ledger.

Targeted re-review in the same task/session inspected repair commit `ab8409ab82729b700736c3e8299522b3fd2a5810`: WF-P1-01 through WF-P1-03 were resolved in source, README/release wording was resolved, and the only remaining WF-P1-04 work was this plan-ledger reconciliation. No other P0/P1 defect was found. Fixed-drive Windows harness execution remains the already-recorded proof blocker, not a source defect.

## Flat Done Ledger

| Item | Status | Evidence / next action |
| --- | --- | --- |
| Create exclusive task worktree from fetched `origin/dev` | Done | `/home/operator/source/repos/worktrees/workflow-policy-streamline`, branch `ai/workflow-policy-streamline`, baseline `49e12ee4d9136419b5532e91a7bce4bae7c44109`. |
| Complete foundational review lanes | Done | Three lane identifiers and synthesis recorded above. |
| Record active plan and blocker ledger | Done | This plan. |
| Add proportional workflow coordination decision and supersede conflicting policy | Done | New accepted decision plus current authority, supersession notes, indexes, and derivative playbooks updated. |
| Implement four-way ancestry handling | Done | Shared classifier drives full/fast helper equal, contained, ahead, and divergence behavior; PowerShell test harness added. |
| Harden Windows cleanup fallback | Done | Shared handle-resolved identity/reparse/protected-root guard now diagnoses all four former raw-delete paths, which fail closed without invoking recursive deletion; Windows runtime proof remains in the blocker ledger. |
| Standardize validation routes | Done | README, CI, merge helper, AGENTS/current-state, test-selection, release, and script docs reconciled. |
| Make upstream `/commit` commit-only | Done | Upstream commit `41d309a55549038fe99669670735ffda34584d79` published for fetchability on `Simoyd/opencode` branch `avalonia/workflow-policy-streamline`; generic command now stops after the local commit. |
| Align parent gitlink and selected-source pins | Done | Candidate commit `7148253` records gitlink and both pins at published `41d309a55549038fe99669670735ffda34584d79`. |
| Run static/parser/agreement validation | Done | PowerShell parser passed 5 files; Windows PowerShell 5.1 pure closeout/explicit-proof-state checks passed; YAML parsed with PyYAML; diff/conflict/stale/agreement scans passed; `actionlint` unavailable and reported blocked. |
| Run focused helper tests | Blocked | Harness covers closeout decisions, explicit changed-gitlink proof posture, four ancestry states, shallow fail-closed behavior, and Windows path identity; local execution is blocked because WSL has no `pwsh` and Windows PowerShell cannot run fixed-drive/NTFS cases from this checkout. CI now runs it under PowerShell 7 and Windows PowerShell 5.1 on `windows-latest`. |
| Run required product validation | Done | SidecarEnsure 323 passed/1 Windows skip; forced exact-source build passed after adding existing `$HOME/.bun/bin` to `PATH`; first fast run had one unrelated dispatcher ownership failure, exact rerun passed, final fast passed 1,986/1 skip; helper-driven `Risk=RuntimeSidecar` passed 52/52. |
| Review final tree, outgoing upstream state, and task diff | Done | Final review found exclusions untouched, no unresolved conflicts or unrelated tracked noise, exact gitlink/pin equality, and upstream SHA reachable from `origin/avalonia/workflow-policy-streamline`. |
| Commit parent task branch | Done | Implementation, review repairs, accepted-proof note, and closeout receipt are committed on the local task branch; exact integration state is recorded below. |

## Integration Closeout

- The user explicitly authorized integration with the two fixed-drive Windows proof gaps accepted as follow-up work.
- Parent task commit `eb1c01568f1fa0726ce7a1c2bd67f736d70cf9c4` fast-forward-pushed to `origin/dev`; the protected root fast-forwarded to the same commit and aligned `upstream/opencode` to published commit `41d309a55549038fe99669670735ffda34584d79`.
- The task submodule was clean, published, and deinitialized before cleanup. Normal `git worktree remove /home/operator/source/repos/worktrees/workflow-policy-streamline` then failed with `fatal: working trees containing submodules cannot be moved or removed` and cleanup stopped fail-closed.
- The user subsequently explicitly authorized Git's supported destructive route. `git worktree remove --force`, `git worktree prune`, and contained-branch deletion completed successfully; no raw recursive deletion was used.
- Task worktree `/home/operator/source/repos/worktrees/workflow-policy-streamline` and local branch `ai/workflow-policy-streamline` are removed.
- Task-worktree submodule deinitialization temporarily removed shared root registration; the protected root immediately restored recorded-gitlink alignment with `git submodule update --init upstream/opencode` and returned clean.

## Validation Plan

- `git diff --check` and conflict-marker/stale-wording scans across current authority.
- Parse every edited PowerShell file without executing destructive helpers.
- `bash -n scripts/run-slow-tests-with-sidecar.sh` if the helper changes; parse `.github/workflows/ci.yml` with `actionlint` when available.
- Add and run dependency-free workflow-helper tests covering equal, task-contained, task-ahead, divergent, Git-error/shallow, ordinary/absent/reparse-path, and fail-closed cases that are executable on the current platform.
- Verify exact equality among the parent gitlink, `OpenCodeRuntimeSidecarResolver` pin, and SidecarEnsure pin.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- Run matching `Risk=RuntimeSidecar`/source-lock validation through `bash scripts/run-slow-tests-with-sidecar.sh --filter ...` when the selected-source pin changes.
- Do not launch GUI applications. Windows NTFS reparse behavior requires separate non-UI Windows proof and must be reported honestly if unavailable.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Windows reparse-path proof | Real NTFS proof that cleanup-target diagnosis rejects junction/symlink/alias targets, accepts ordinary/long paths, and never performs raw recursive deletion | A sanctioned Windows NTFS checkout with Windows PowerShell 5.1/PowerShell 7 | Current agent workspace is WSL/Linux and repository policy does not authorize use of the obsolete Windows checkout | Implement fail-closed identity checks and disable agent-run raw recursive deletion; parser/source tests only do not prove NTFS behavior | User explicitly accepted integration with this proof outstanding on 2026-07-12 | Accepted follow-up | Run the committed harness on a supported fixed-drive Windows checkout or through manual CI; iterate in the retained user context if it finds a defect. |
| Workflow helper integration test execution | Execute the committed PowerShell ancestry/path harness against the final scripts | A fixed-drive Windows checkout with Git on `PATH`, or a future manual CI run | WSL has no `pwsh`; Windows PowerShell parser is available but the WSL checkout is not a fixed NTFS drive and Windows Git cannot execute the harness through the current UNC route | Parser validation plus source review; CI now runs `tests/WorkflowScripts.Tests.ps1` on `windows-latest`; do not claim the harness passed locally | User explicitly accepted integration with this proof outstanding on 2026-07-12 | Accepted follow-up | Run the manual CI workflow or the harness from a supported fixed-drive Windows checkout; iterate in the retained user context if it finds a defect. |
| Dynamic task-worktree cleanup | Remove the integrated task worktree and contained local branch after root sync | Explicit operator authorization for Git's supported force-removal route | Normal `git worktree remove` refused the registered worktree even after clean submodule deinitialization | Stopped fail-closed, obtained authorization, then used `git worktree remove --force`; no raw recursive deletion | User explicitly authorized force cleanup on 2026-07-12 | Done | None. Worktree metadata was pruned, contained local branch deleted, and protected-root/submodule state reverified clean. |

Manual blocker/bypass ledger: clear for closeout; 2 explicitly accepted follow-up proof gaps remain.
