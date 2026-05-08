# Agent Docs Optimization RC Plan

Date: 2026-05-08

## Status
- Status: RC planning baseline; implementation follow-ups recorded separately
- Implementation follow-up: `plans/2026-05-08-agent-docs-optimization-implementation-plan.md`
- Preflight workflow follow-up: `plans/2026-05-08-preflight-first-agent-workflow-doc-cleanup-plan.md`
- Owner: current coordinating agent thread
- Branch: `ai/agent-docs-optimization-rc`
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-agent-docs-optimization-rc`
- Scope type: documentation architecture and future implementation plan
- Current task deliverable: preserve the six-lane audit findings and optimization route in a durable plan

## User Request
The user asked for the six-lane agent-doc audit to be written into an agent optimization RC plan so a new agent can fold it into repo docs properly. The requested artifact should capture what the repo already has, what it lacks, what is unusual, and all suggested optimization details needed to improve `AGENTS.md` and related docs using the six core areas GitHub found in strong `agents.md` files:

- commands
- testing
- project structure
- code style
- git workflow
- boundaries

## Scope
This plan records the future implementation route. It does not itself change `AGENTS.md`, workflow policy, product boundaries, validation rules, code, tests, sidecar behavior, or public contracts.

Future implementation of this plan should be treated as docs/workflow write work. If the future edit changes semantic agent workflow, branch/worktree authority, filesystem boundaries, completion integrity, merge/cleanup procedure, subagent dispatch policy, or validation obligations, the foundational workflow policy change gate in `AGENTS.md` still applies.

## Related Existing Work
- `plans/2026-04-28-repo-wide-docs-optimization-plan.md` optimized the broad docs system and established the current docs-as-code shape.
- `plans/2026-05-01-agent-docs-optimization-plan.md` optimized agent-only routing after four earlier xhigh review lanes.
- This plan is a follow-up RC focused specifically on the six GitHub `agents.md` quality areas and on making `AGENTS.md` easier for future agents to consume without weakening this repo's strict safety model.

## Review Lane Record
All six lanes were read-only `investigate` agents requested as `gpt-5.5`/`xhigh` review lanes. They were instructed to read `AGENTS.md` first, avoid mutation, and inspect current repo docs for one owned area.

| Lane | Task ID | Area | Mutation | Key synthesis |
| --- | --- | --- | --- | --- |
| 1 | `session-id-1112` | Commands | None | Commands and scripts are strong but scattered; `AGENTS.md` needs a compact common-command section and script docs need side-effect/mode tables. |
| 2 | `session-id-1111` | Testing | None | Test discipline is strong, but normal validation wording is split between full-suite and risk-targeted guidance; quick routing, docs-only checks, test tagging, and flaky policy need tightening. |
| 3 | `session-id-1110` | Project structure | None | Structure boundaries are strong, but `AGENTS.md` mixes current status with policy; reading orders are duplicated; `repo-map.md` needs omitted top-level entries and a placement table. |
| 4 | `session-id-1109` | Code style | None | Design-level Avalonia style is strong, but mechanical C#/XAML style is mostly implicit; a root `.editorconfig` and style playbook/reference are missing. |
| 5 | `session-id-1108` | Git workflow | None | Git/worktree policy is unusually complete; the issue is discoverability and duplication across `AGENTS.md`, `codex-workflow.md`, script playbooks, and decisions. |
| 6 | `session-id-1107` | Boundaries | None | Product/filesystem/sample boundaries are excellent but repeated; `AGENTS.md` should keep compact boundary quick rules and move volatile implementation chronology behind links. |

## Top-Level Diagnosis
The repo is stronger than typical agent-doc setups in workflow, testing, and boundaries. The problem is not missing safety policy. The problem is cognitive load and drift risk.

`AGENTS.md` currently carries several jobs at once:

- immutable safety and workflow policy
- current implementation truth
- sidecar and RC status
- dated plan routing
- product philosophy and boundaries
- command and script guidance
- test and validation expectations
- subagent dispatch rules
- code style and Avalonia design guidance

That makes the file powerful but expensive to read. Because agents must read it in full before substantive work, every extra volatile paragraph increases context cost and increases the chance an agent misses the high-risk rules that matter most.

## What The Repo Already Has
| Area | Existing strengths |
| --- | --- |
| Commands | Historical script-backed workflow exists for task worktree creation, commits, upstream submodule handling, merge-to-dev, fast-path closeout, and recovery. The later preflight-first workflow narrows this: scripts are helper guardrails, not probes for expected failure. `docs/playbooks/agent-workflow-scripts.md` is detailed and useful. |
| Testing | `docs/playbooks/test-selection.md` has fast suite, slow-risk traits, timeout budgets, failed-test rerun rules, and runtime artifact proof rules. `AGENTS.md` distinguishes failed, timed out, blocked, not run, and not applicable validation. |
| Project structure | The product/sample split is clear. `docs/architecture/repo-map.md` gives path wayfinding. `docs/README.md` and `plans/README.md` route current authority away from stale historical plans. |
| Code style | Avalonia and UI design-level rules are strong: `UserControl` first, no top-level `Window` or app shell assumptions, dense transcript rules, accessibility affordances, resource/style preference, and control-first boundaries. |
| Git workflow | Worktree-first workflow is very strong: protected root, exclusive task worktree, branch from `origin/dev`, local task-branch commit as handoff, no routine task-branch push, safe merge-to-`origin/dev`, root sync limits, and cleanup rules. |
| Boundaries | Product boundary is excellent: reusable control/runtime/contracts under `src`, samples under `samples`, host-owned shell/storage/policy/auth/tools, no `SampleOrchestration`, no embedded editor/browser/file-viewer/PTY, no out-of-repo writes even with user approval. |

## What The Repo Does Not Have Yet
| Area | Missing or weak item | Why it matters |
| --- | --- | --- |
| Commands | No compact `Common Agent Commands` quick reference near the top of `AGENTS.md`. | Agents must scan many paragraphs before finding the safest command route. |
| Commands | No per-script side-effect/mode table in the script playbook. | Agents need to know which scripts are allowed in read-only mode, write mode, merge mode, and upstream mode. |
| Commands | README/debug/live run commands are not consistently flagged as side-effecting from an agent-mode perspective. | A read-only lane might accidentally run commands that build, initialize sidecars, or write artifacts. |
| Testing | No compact `Testing Quick Reference` in `AGENTS.md`. | Agents may over-run full suites or under-run risk groups. |
| Testing | Docs-only validation snippets are not centralized. | Docs edits need repeatable validation without running product tests. |
| Testing | Test trait maintenance and flaky-test policy are under-specified. | New tests can be mis-tagged, and intermittent failures can be retried or dismissed inconsistently. |
| Project structure | No compact `where should this code go?` placement table. | Agents must infer placement from product-boundary, repo-map, and current-state docs. |
| Project structure | `repo-map.md` omits some actual top-level entries. | New agents may miss `Directory.Build.props`, `.gitmodules`, `run.bat`, `debug.bat`, and ignored `artifacts/`. |
| Project structure | Reading order appears in several files with slightly different shapes. | Drift risk increases and startup routing becomes noisier. |
| Code style | No root `.editorconfig`, `.globalconfig`, analyzer/ruleset policy, or `dotnet format` stance. | Mechanical C# style remains implicit and agent-dependent. |
| Code style | No central C#/Avalonia style playbook. | Agents lack explicit rules for namespaces, records/classes, async/cancellation/disposal, exceptions, public/internal defaults, test naming, XAML resources, selectors, and automation names. |
| Code style | Comment/XML doc policy is not explicit. | Packable projects generate XML docs while CS1591 is suppressed; future agents need the current stance. |
| Git workflow | No `first 60 seconds` git workflow checklist near the top of `AGENTS.md`. | The safest path is present but buried. |
| Git workflow | Workflow is duplicated across `AGENTS.md`, `codex-workflow.md`, dispatch prompt standard, decisions, and script playbooks. | Duplication can drift and confuse agents about authority. |
| Git workflow | `agent-dispatch-prompt-standard.md` may over-imply final state-line requirements for read-only lanes. | It should align with `AGENTS.md`, where final state-line rules apply to branch/worktree/commit/push/merge/cleanup/blocked/incomplete/handoff states. |
| Boundaries | Product/sample boundaries repeat across many docs. | Repetition protects against mistakes but increases noise. |
| Boundaries | Older ADRs still contain body text about superseded sample-orchestration ideas. | Snippet-driven agents could pick up stale text despite later supersession. |
| Boundaries | `control-contract.md` is dense for quick boundary decisions. | A short boundary summary would help agents before they reach API detail. |

## Weird Or Unusual Repo Traits
These traits should generally be preserved, but they need to be visible because they differ from typical `AGENTS.md` files.

| Trait | Why it is unusual | Keep or change |
| --- | --- | --- |
| Read-only mode treats `git fetch`, build, test, restore, submodule init, sidecar setup, and worktree creation as mutations. | Many repos allow fetch/build/test in review mode. | Keep. This repo has sidecar/build-output-heavy workflows and strict read-only expectations. |
| User permission cannot override the no-out-of-repo-write boundary. | Many agents treat user approval as sufficient. | Keep. It is a durable repo safety invariant. |
| Bare `push it` means merge the committed task branch to `origin/dev`, not push the task branch. | This is the opposite of common shorthand. | Keep but make very prominent in quick rules. |
| Completed write work is committed locally without asking. | Many agents ask before committing. | Keep. The task branch is the durable handoff. |
| Merge-to-dev includes root sync review and automatic task-worktree cleanup. | Most repos stop after push. | Keep but put command detail in playbooks. |
| Manual blocker/bypass ledgers are mandatory for nontrivial write or durable handoff work. | More formal than typical repos. | Keep. It prevents false completion. |
| Foundational workflow policy edits require multiple xhigh read-only lanes. | Stronger than typical docs process. | Keep. It protects expensive workflow semantics. |
| `AGENTS.md` includes volatile current implementation truth and plan chronology. | Strong agent files usually link this out. | Change. Keep only compact current routes and move volatile detail behind links. |

## Agent-Repo Perspective
From an agent's point of view, this repo is not under-documented. It is over-governed in a productive way, but the governance surface is too wide.

The best optimization is to separate three surfaces:

| Surface | Purpose | Owner doc |
| --- | --- | --- |
| Mandatory operating contract | Small set of rules every agent must obey before acting | `AGENTS.md` |
| Procedure and command detail | Repeatable how-to instructions, commands, scripts, examples, recovery paths | `docs/playbooks/` |
| Current implementation truth and route status | What is true now, what is current, what is historical, what is next | `docs/architecture/current-state.md` and `plans/README.md` |

The future implementation should reduce duplicated body text, not remove policy. `AGENTS.md` should become faster to scan while staying truncation-safe for the rules that can damage the repo if missed.

## Target `AGENTS.md` Shape
Recommended order for a slimmer but still strict `AGENTS.md`:

| Section | Keep in `AGENTS.md` | Move or link out |
| --- | --- | --- |
| Mission | Compact mission and product boundary statement. | Long implementation status. |
| Critical Non-Negotiables | Read full file, worktree-first, no out-of-repo writes, read-only means no mutation, task branch is handoff, product boundary, completion integrity. | Detailed sidecar/version chronology. |
| First 60 Seconds | Read-only vs write decision, location check, task worktree rule, no protected-root edits, no fetch/build/test in read-only. | Script examples beyond one-line pointers. |
| Common Agent Commands | Pointers to start worktree, commit, merge, fast path, recovery, fast tests, risk tests, docs-only validation. | Full expected outputs and recovery details. |
| Git Workflow Quick Rules | Protected root, exclusive worktree, branch from `origin/dev`, local commit, no task branch push, bare `push it` semantics, merge-to-dev through scripts. | Long merge/cleanup procedure. |
| Testing Quick Reference | Read-only no tests, normal write validation, risk groups, docs-only validation, failed-test rerun, runtime sidecar proof pointer. | Full timing tables and live artifact setup. |
| Boundary Quick Reference | `src` product, `samples` illustrative, host owns shell/policy/storage/auth/tools, no editor/browser/viewer/PTY, `SampleOrchestration` rejected, no out-of-repo writes. | Repeated philosophy paragraphs. |
| Project Structure Cheat Sheet | Core path map and placement table. | Full repo map. |
| Completion Integrity | Done ledger, blocker states, validation states, manual ledger, final state line. | Long examples if playbook can own them. |
| Subagent and Policy Gates | Default model/reasoning, xhigh lanes for foundational changes, dispatch prompt pointer. | Detailed prompt templates. |
| Update Guidance | Which authority docs to update when scope changes. | Current plan chronology. |

## Proposed New Or Updated Docs
| File | Proposed change | Reason |
| --- | --- | --- |
| `AGENTS.md` | Add compact top sections: `First 60 Seconds`, `Common Agent Commands`, `Testing Quick Reference`, `Boundary Quick Reference`, `Project Structure Cheat Sheet`, and `Where Code Goes`. | Make the mandatory file easier to use. |
| `AGENTS.md` | Replace most `Current Repo Truth` chronology with a shorter dashboard that links to `docs/architecture/current-state.md` and `plans/README.md`. | Keep volatile implementation state out of the operating contract. |
| `docs/README.md` | Own the single canonical reading order and add direct rows for `docs/playbooks/agent-workflow-scripts.md`, `docs/playbooks/test-selection.md`, and the future code-style doc. | Reduce duplicated reading routes. |
| `docs/playbooks/agent-workflow-scripts.md` | Add a per-script table with script, purpose, allowed mode, required working directory, side effects, validation requirement, and when not to run. | Make command side effects obvious. |
| `docs/playbooks/test-selection.md` | Add `When Adding Or Retagging Tests`, `Docs-Only Validation`, and `Flaky Or Intermittent Failures`. | Close testing-policy gaps. |
| `docs/playbooks/docs-maintenance.md` | Add exact docs-only validation commands, including whitespace, conflict-marker, stale-wording, and link/routing checks where practical. | Give docs edits a repeatable validation route. |
| `docs/playbooks/code-style.md` or `docs/reference/csharp-avalonia-style.md` | Add C#/.NET/Avalonia style guidance. | Convert implicit conventions into agent-readable rules. |
| `.editorconfig` | Add root mechanical formatting defaults if maintainers want enforcement. | Make style tooling consistent. |
| `docs/architecture/repo-map.md` | Add omitted top-level entries and a compact placement table. Trim volatile implementation/status detail. | Keep repo map as path wayfinding. |
| `docs/architecture/product-boundary.md` | Add or improve a compact placement/ownership table if `repo-map.md` does not own it. | Help agents decide whether work belongs in `src`, `samples`, docs, or plans. |
| `docs/reference/control-contract.md` | Add a short boundary summary near the top before dense API detail. | Prevent quick boundary questions from requiring full contract parsing. |
| `docs/decisions/README.md` | Add a `Boundary Decision Route` group and classify upstream submodule publication as both process-relevant and runtime-relevant. | Improve decision discoverability. |
| `docs/playbooks/codex-workflow.md` | Decide whether to convert it to a compact derivative checklist or de-emphasize it in favor of `AGENTS.md` plus `agent-workflow-scripts.md`. | Reduce workflow duplication and drift. |
| `README.md`, debug/sample docs | Flag run/debug/live-diagnostics commands as side-effecting for agents. | Protect read-only lanes. |
| Older ADRs mentioning sample orchestration | Add stronger supersession labels near the top without rewriting history. | Avoid stale snippet hazards. |

## Detailed Work Units
| Work Unit | Goal | Files likely touched | Done when | Validation |
| --- | --- | --- | --- | --- |
| WU1: AGENTS quick-scan front matter | Add first-60-seconds, command, testing, boundary, structure, and code-placement quick references. | `AGENTS.md` | A new agent can find the safe mode, worktree, command, validation, and boundary route before the long policy body. | Docs-only checks plus policy gate evidence. |
| WU2: AGENTS slimming | Move or link volatile current implementation chronology out of `AGENTS.md` while preserving safety-critical rules. | `AGENTS.md`, `docs/architecture/current-state.md`, `plans/README.md` if needed | `AGENTS.md` remains authoritative for workflow but no longer duplicates large plan chronology. | Targeted stale-route and current-truth checks. |
| WU3: Command route consolidation | Add command/script quick tables and side-effect modes. | `docs/playbooks/agent-workflow-scripts.md`, `AGENTS.md`, maybe `README.md` | Every common script has mode, cwd, side effect, and not-to-run guidance. | Docs-only checks. |
| WU4: Testing route consolidation | Harmonize baseline validation wording and add docs-only, retagging, and flaky-test guidance. | `AGENTS.md`, `docs/playbooks/test-selection.md`, `docs/playbooks/docs-maintenance.md` | Agents can answer what to run for docs-only, normal code, runtime seam, UI risk, failed test, and flaky test cases. | Docs-only checks; no product tests unless commands/policy semantics change. |
| WU5: Project structure placement | Add placement table and update repo-map omissions. | `docs/architecture/repo-map.md`, maybe `docs/architecture/product-boundary.md`, `AGENTS.md` | Agents can place contracts, controls, runtime, samples, tests, docs, plans, scripts, and rejected paths correctly. | Docs-only checks and stale-path scan. |
| WU6: Code style authority | Add a style doc and optionally root `.editorconfig`. | New style doc, `.editorconfig` if approved, `docs/README.md`, `AGENTS.md` | Mechanical C#, XAML, comments, test naming, async/cancellation, and formatting rules are explicit. | If `.editorconfig` only documents existing style, docs checks; if it changes formatting, run appropriate build/tests or `dotnet format --verify-no-changes` only after deciding its mutation profile. |
| WU7: Boundary deduplication | Keep high-risk boundary rules compact in `AGENTS.md` and route detail to product-boundary/control-contract/seams docs. | `AGENTS.md`, `docs/architecture/product-boundary.md`, `docs/reference/control-contract.md`, `docs/reference/desktop-parity-seams.md` | Boundary rules are easier to find and less duplicated. | Docs-only checks and sample-orchestration stale scan. |
| WU8: Decision/index routing | Add boundary route and process/runtime cross-route improvements. | `docs/README.md`, `docs/decisions/README.md`, `plans/README.md` | A new agent can find workflow, testing, style, boundary, and plan authority from one reading route. | Docs-only checks. |
| WU9: Historical supersession cleanup | Add narrow supersession labels to hazardous historical ADRs/plans. | Older decision docs and possibly historical plans | Stale sample-orchestration and old workflow snippets are visibly superseded before body text. | Targeted stale-wording scan. |
| WU10: Final integration and validation | Run completion audit and commit. | All touched docs | All requested docs are updated, validation is recorded, ledger is clear or accepted, and task branch is committed. | `git diff --check`, conflict-marker scan, targeted stale-route scans, status/diff review. |

## Common Agent Commands To Surface
These are not new commands. They are the commands that should be visible from quick references.

| Situation | Command or route | Notes |
| --- | --- | --- |
| Start write work | `scripts/agent-start-task-worktree.ps1 -TaskSlug <slug>` | Run from protected root only when the thread has no task worktree. Side-effecting; forbidden in read-only lanes. |
| Verify task worktree | `git rev-parse --show-toplevel`; `git branch --show-current`; `git status --short` | Run in assigned task worktree before editing and after context loss. |
| Commit task branch | `scripts/agent-commit-task.ps1 -Message "<message>" -Paths @(...)` or `-All` | Run from task worktree after status/diff review and validation. |
| Merge to `origin/dev` | Preflight-first native closeout in the assigned task worktree; helper scripts optional only when their preconditions are true | Only after user asks to merge/push; do not push task branch or run scripts as expected-failure probes. |
| Fast-path merge closeout | `scripts/agent-merge-to-dev-fastpath.ps1 -TaskWorktree <path> -PriorValidationEvidence <evidence>` | Optional only for already-clean, already-integrated, already-validated branches. |
| Merge recovery | `scripts/agent-recover-merge-closeout.ps1 -TaskWorktree <path> -TaskBranch <branch> -ExpectedOriginDevCommit <hash>` | Only when push succeeded but closeout was interrupted. |
| Upstream submodule init | `scripts/agent-opencode-submodule.ps1 -Action Init` | Side-effecting; only in assigned task worktree for upstream work. |
| Fast tests | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` | Side-effecting; not allowed in read-only lanes. |
| Risk tests | `dotnet test OpenCodeAvalonia.sln --filter "Risk=<area>"` | Use matching risk group from `docs/playbooks/test-selection.md`. |
| Docs-only validation | `git diff --check`; conflict-marker search; targeted stale-wording scans | Exact snippets should be centralized in docs-maintenance. |

## Testing Optimization Details
Future docs should harmonize validation wording this way:

| Work type | Required guidance |
| --- | --- |
| Read-only review | Do not run build, test, restore, sidecar setup, submodule init, fetch, or worktree creation. |
| Docs-only write | Run docs validation only unless commands, workflow semantics, contracts, or build/test files changed. |
| Normal code write | Run build when appropriate for code changes, run `Speed!=Slow`, rerun exact failed tests, and run matching risk groups. |
| Runtime sidecar seam | Run `Risk=RuntimeSidecar` or equivalent live proof against the supported current-RID custom sidecar path, or capability-gate/fail-closed behavior. |
| UI transcript/layout risk | Run matching transcript/rendering/control-rich slow risk group, not only `Speed!=Slow`. |
| Full suite | Use when scope spans multiple risk groups, changes shared infrastructure, or the user asks. |
| Flaky/intermittent result | Future policy should say whether to rerun once, investigate, quarantine, or report as blocked; do not silently dismiss. |

## Project Structure Placement Table To Add
Recommended placement table for `AGENTS.md`, `repo-map.md`, or `product-boundary.md`:

| If changing or adding | Put it here | Do not put it here |
| --- | --- | --- |
| Public normalized contracts and host-facing DTOs | `src/OpenCodeAvalonia.Core` | Samples or raw upstream-specific UI code |
| Avalonia reusable control UI | `src/OpenCodeAvalonia.Controls` | Sample shell projects |
| Runtime startup, sidecar, session, HTTP/SSE integration | `src/OpenCodeAvalonia.Runtime` | Sample orchestration layer |
| One-control smoke/debug host | `samples/OpenCodeAvalonia.DebugHost` | Product assemblies |
| Zellij-style host-owned layout sample | `samples/OpenCodeAvalonia.ZellijSampleHost` | `OpenCodeControl` or product contracts |
| Tests for product code | `tests/OpenCodeAvalonia.*.Tests` | Sample projects themselves unless they are sample-local helpers |
| Shared reusable integration | `src/` | `samples/OpenCodeAvalonia.SampleOrchestration` |
| Sample-only display/demo helpers | The owning sample project | Product assemblies |
| Durable policy | `docs/decisions/` | Dated plans only |
| Repeatable procedure | `docs/playbooks/` | `AGENTS.md` long examples |
| Current implementation truth | `docs/architecture/current-state.md` | `AGENTS.md` chronology |
| Historical execution record | `plans/` | Current authority docs |

## Code Style Details To Capture
A future style doc should cover at least:

| Style topic | Needed guidance |
| --- | --- |
| C# file shape | File-scoped namespaces, nullable stance, using order, one primary type per file unless local helper is justified. |
| Visibility | Prefer narrow visibility; public only for supported contracts; internal for implementation. |
| Records vs classes | Use records for immutable facts/DTOs; classes for services, mutable UI state, or behavior. |
| Async and cancellation | Pass cancellation tokens through runtime/session operations; avoid fire-and-forget unless explicitly owned and observed. |
| Disposal | Dispose streams, subscriptions, timers, and sidecar/session resources deterministically. |
| Exceptions | Fail closed for unsupported sidecar/runtime/security states; avoid leaking generated credentials. |
| Comments | Add rare explanatory comments for non-obvious logic; avoid restating assignments; define XML doc stance for public APIs while CS1591 is suppressed. |
| Tests | Name tests by behavior; use traits consistently; avoid slow traits without risk rationale. |
| XAML resources | Prefer resources/tokens for repeated colors, spacing, typography, and brushes; document hard-coded literal exceptions. |
| Avalonia selectors | Keep class/selector naming consistent with existing control styles; avoid host-template forks for routine theming. |
| Accessibility | Add automation names, keyboard reachability, visible focus, and non-hover alternatives when touching UI. |
| Formatting | Decide whether validation is `git diff --check`, `dotnet format --verify-no-changes`, or both, and document mutation implications. |

## Boundary Details To Preserve
These rules should stay prominent after optimization:

- OpenCodeAvalonia is the authority for this repo; sibling repos are historical inspiration only.
- Product code belongs under `src/`; samples and starter shells belong under `samples/`.
- The supported product boundary is a control-first ADE framework foundation anchored by an embeddable Avalonia control.
- The repo does not ship a final canonical ADE shell.
- Hosts own shell layout, workflow, storage, policy, approvals policy, auth/secrets, business-specific workflow, code editors, browsers, file viewers, and other surrounding tools.
- The control owns presentation, interaction, transcript rendering, status, and operator affordances for one active session.
- Runtime owns normalized session/sidecar mechanics behind contracts.
- Do not embed editor, browser, file-viewer, PTY terminal, WebSocket terminal UI, or general console shell in the supported control boundary.
- `SampleOrchestration` is rejected; do not create `samples/OpenCodeAvalonia.SampleOrchestration`, its tests, or an equivalent sample orchestration layer.
- Duplicated sample integration code should pressure improvements into `src`, not a sample orchestration engine.
- No out-of-repo writes are allowed even with user approval.
- Upstream OpenCode edits use the assigned task worktree submodule workflow and require parent gitlink commits and sidecar proof or gating when product runtime depends on the source change.

## Git Workflow Details To Preserve
These rules should stay in `AGENTS.md` or be linked from a quick rule:

- Normal write work uses this thread's exclusive task worktree under `C:\Users\operator\source\repos\worktrees` from fetched `origin/dev`.
- Never edit the protected root checkout for normal feature/fix/docs work.
- The task branch commit is the durable handoff; do not leave completed work only in a worktree.
- Do not create a second task worktree in the same thread just because scope changes.
- Do not push task branches by default.
- A bare `push it` means run the merge-to-`origin/dev` procedure, not push the task branch.
- Merge-to-dev must be fast-forward safe, integrate latest `origin/dev`, validate or carry explicit prior-validation evidence, push `HEAD:dev`, root-sync only when safe, then clean up the completed task worktree.
- If merge integration conflicts, investigate both `origin/dev` and task branch intent with high-reasoning lanes before resolving.
- Final responses after branch/worktree/commit/push/merge/cleanup/blocked/incomplete/handoff states must end with one single-sentence state line.

## Decision Points For Future Implementation
| Decision | Options | Recommended default |
| --- | --- | --- |
| How aggressively to slim `AGENTS.md` | Minimal quick sections only; moderate reduction of current truth; broad split of volatile detail. | Moderate reduction: keep safety-critical rules, move volatile chronology behind links. |
| Is this semantic workflow policy change? | No, if only adding quick routes and reducing duplication without changing obligations; yes, if changing requirements or authority. | Classify before editing; use this six-lane record as evidence but run fresh lanes if scope grows or policy semantics change. |
| `codex-workflow.md` future | Keep as maintained quick checklist; de-emphasize; merge into script playbook. | Convert to compact derivative checklist or de-emphasize to avoid duplicate authority. |
| Code style enforcement | Add style doc only; add root `.editorconfig`; add analyzers/format verification. | Start with style doc and root `.editorconfig` only after confirming it matches current code. |
| Flaky-test policy | Retry once then investigate; quarantine rules; report blocked. | Add explicit lightweight policy before enforcing. |
| Docs-only validation command set | Minimal `git diff --check` and conflict markers; add stale-wording scans; add link checks later. | Minimal plus targeted stale-wording scans. |
| Historical ADR supersession | Add narrow supersession labels; rewrite historical bodies; leave as-is. | Add narrow labels only. |

## Future Implementation Manual Decision Ledger
These are not blockers for this plan file. They are likely decision rows for the future implementation task.

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `AGENTS.md` slimming scope | Avoid weakening workflow policy while reducing size | Decide whether to do moderate or broad restructuring | This changes the shape of the highest-authority agent doc | Moderate restructuring with safety rules retained | Not requested for implementation yet | Future decision | Ask or classify in active implementation plan |
| Foundational workflow policy gate | Avoid semantic policy edits without required review | Decide whether future changes are semantic or routing-only | Only maintainers/user can accept narrowed scope if broad semantics change | Treat this six-lane audit as evidence; run fresh lanes if semantics change materially | Not requested for implementation yet | Future decision | Record lane evidence and scope before editing |
| Code style enforcement | Avoid imposing formatter/analyzer churn | Decide style-doc-only vs `.editorconfig` vs analyzers | Enforcement may require repo-wide formatting and validation | Start with style doc, then add `.editorconfig` if matching current style | Not requested for implementation yet | Future decision | Inspect current code and choose minimal enforcement |
| Flaky-test policy | Avoid inventing test governance | Decide retry/quarantine/reporting standard | Current docs do not define it | Document proposed lightweight policy first | Not requested for implementation yet | Future decision | Ask if strict policy is desired |
| `codex-workflow.md` authority | Avoid duplicate workflow authority | Decide keep, de-emphasize, or merge into script playbook | Existing docs have historical/tooling context | Make it derivative and point to `AGENTS.md` plus script playbook | Not requested for implementation yet | Future decision | Classify during implementation |

## Active Manual Blocker And Bypass Ledger
This ledger applies to the current task of creating this plan file.

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Done Ledger For This Plan Task
| Item | Status | Evidence |
| --- | --- | --- |
| Read current agent workflow authority | Complete | `AGENTS.md` read from the protected root before write work; task worktree used for edits. |
| Create assigned task worktree | Complete | `ai/agent-docs-optimization-rc` at `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-agent-docs-optimization-rc`. |
| Preserve six-lane audit task IDs and findings | Complete | Review Lane Record and detailed area sections in this plan. |
| Record what exists, what is missing, and what is unusual | Complete | `What The Repo Already Has`, `What The Repo Does Not Have Yet`, and `Weird Or Unusual Repo Traits`. |
| Record proposed doc architecture and implementation sequence | Complete | Target `AGENTS.md` shape, proposed docs, work units, and decision points. |
| Record manual decision rows for future implementation | Complete | Future Implementation Manual Decision Ledger. |
| Update plan index if this becomes current routing | Complete | `plans/README.md` routes to this plan. |
| Validate docs-only change | Complete | `git diff --check` passed with line-ending normalization warnings only; conflict-marker search found no matches. |
| Commit local task branch | Complete | RC planning artifact was committed before this implementation follow-up; active implementation status now lives in `plans/2026-05-08-agent-docs-optimization-implementation-plan.md`. |

## Validation Plan For This Plan Task
- Review `git diff --stat` and `git diff --name-only` to confirm docs-only changes.
- Run `git diff --check`.
- Search edited docs for conflict markers.
- Product build/tests are not required because this task creates a docs-only plan and plan-index route; it does not change code, commands, contracts, runtime behavior, validation policy semantics, or sidecar behavior.

## Validation Results For This Plan Task
- `git diff --check`: passed; Git reported line-ending normalization warnings only.
- Conflict-marker search for edited Markdown: no matches.
- `git diff --stat` and `git status --short`: reviewed; changes are docs-only, limited to this plan and `plans/README.md`.
- Product build/tests: not run; not applicable for this docs-only plan/index change.

## Future Acceptance Criteria
If a later agent implements this plan, the implementation should be accepted only when:

- `AGENTS.md` remains the operational authority but is easier to scan.
- The safety-critical invariants are still present in `AGENTS.md`: read full file, worktree-first, no protected-root edits, no out-of-repo writes, read-only no mutation, local task-branch commit handoff, completion integrity, manual ledger, final state line, and `push it` semantics.
- Common commands and validation routes are findable within the first part of `AGENTS.md`.
- Detailed command examples and recovery procedures live in playbooks, not duplicated long-form in `AGENTS.md`.
- `docs/README.md` owns one canonical reading route.
- `repo-map.md` remains path wayfinding and includes the important top-level entries.
- Testing docs clearly distinguish read-only, docs-only, normal code, risk-targeted, runtime-sidecar, full-suite, failed-test, and flaky-test situations.
- Code style expectations are explicit enough that a new agent does not infer style solely from code snippets.
- Historical sample-orchestration and old workflow snippets have visible supersession labels where hazardous.
- The active implementation plan records validation, blockers, and policy-gate evidence before final reporting.
