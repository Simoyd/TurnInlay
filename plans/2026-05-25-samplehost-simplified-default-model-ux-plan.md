# SampleHost Simplified Default Model UX Plan

Date: 2026-05-25

## Status

- Phase: implementation changes drafted; final integrated validation evidence recorded; staging/commit/handoff remain coordinator-owned.
- Last updated: 2026-05-25 after final validation evidence integration and intermittent focused-test rerun note in the assigned task worktree.
- Current confidence: high for the simplified SampleHost UX direction and scoped implementation; staging, commit, push/merge, cleanup, and coordinator handoff remain out of this lane.
- Branch/worktree: `ai/simplify-model-default-plan` at `/home/operator/source/repos/worktrees/OpenCodeAvalonia-simplify-model-default-plan`.
- Next action: coordinator to review the unstaged implementation and plan-ledger changes, then decide staging/commit/handoff outside this implementation lane.

## Goal

Replace the noisy workspace-default context menu shape from the model-defaults planning branch with a simpler workspace-owned action order:

1. `Rename workspace`
2. `Change workspace path`
3. `Change default model...`

The third action should let the user change the workspace default provider/model/variant for future fresh panes without exposing status rows, set-from-current-pane plumbing, clear-default implementation details, agent defaults, or run-target internals as top-level menu items.

## Scope

- Zellij SampleHost workspace context-menu UX under `samples/OpenCodeAvalonia.ZellijSampleHost`.
- SampleHost-owned workspace default provider/model/variant state and matching tests, if this is implemented from the existing `ai/samplehost-model-defaults-plan` work.
- A small SampleHost-owned `Change default model...` dialog or equivalent picker surface, opened from the bottom context-menu item.
- Current default display inside that picker/dialog, not as disabled top-level context-menu rows.
- New fresh panes inherit the selected workspace default; existing panes and exact restored sessions are not retargeted.

## Out Of Scope

- Provider/account/settings UI, credentials, OAuth/account/config mutation, provider auth policy, account/org policy, token refresh, or provider settings ownership.
- Making `OpenCodeControl` own SampleHost workspace policy.
- Adding `samples/OpenCodeAvalonia.SampleOrchestration` or any shared sample orchestration layer.
- Exact OpenCode CLI/global-recent default parity unless separately promoted.
- Agent-run Windows/SampleHost GUI smoke; manual UI validation remains operator-owned unless explicitly authorized.
- Public product-level workspace-default APIs.
- Workspace default agent selection. Exact-session run-target metadata may keep agent separately if needed, but the user-facing workspace default model feature is provider/model/variant only.

## Authority Inputs

- User decision, 2026-05-25: top-level menu priority is rename first, path second, model third/bottom.
- `AGENTS.md`: SampleHost is a non-authoritative host-owned proof shell; keep provider/account/config ownership out of OpenCodeAvalonia; do not add sample orchestration.
- Current `dev` source: `CreateWorkspaceContextMenu` currently exposes only `Rename workspace` and `Change workspace path`.
- Existing implementation evidence branch: `ai/samplehost-model-defaults-plan` adds a noisy menu with a disabled status row, `Set workspace default from current pane`, and `Clear workspace default`; this plan supersedes that top-level UX shape.
- `docs/reference/control-contract.md`: run-target selection belongs to control/session capability surfaces, while workspace policy is host-owned.

## Current Plan

### 1. Keep the workspace menu small

Use exactly three top-level workspace menu actions in this order:

1. `Rename workspace`
2. `Change workspace path`
3. `Change default model...`

Do not show a top-level disabled `Workspace default: ...` status item. Do not show top-level `Set workspace default from current pane` or `Clear workspace default` actions.

### 2. Move model-default detail into a dialog

`Change default model...` opens a SampleHost-owned dialog/picker for the clicked workspace, including inactive workspaces, without selecting that workspace. Disable the action only for workspace-removal or equivalent workspace-in-progress blockers.

The dialog/picker:

- shows the current workspace default provider/model/variant when one exists;
- allows choosing provider, model, and variant from available runtime facts;
- includes an explicit way to use runtime startup defaults/no workspace override;
- explains that the choice affects future fresh panes only;
- does not retarget existing panes or exact restored sessions.

The top-level context menu remains prioritized for workspace management, not state inspection.

### 3. Preserve the right state semantics from the previous branch

If implementation continues from `ai/samplehost-model-defaults-plan`, keep the useful state semantics but change the surface and narrow the model-default meaning:

- concrete workspace default persists with shell state;
- explicit cleared state remains distinct from missing legacy metadata if default bootstrap seeding exists;
- existing panes of all lifecycle states preserve their current/default metadata before workspace default changes;
- exact restored sessions use their own restored/current run target and do not inherit workspace defaults;
- malformed optional model metadata is dropped without quarantining otherwise valid shell state.
- do not carry over workspace-default `PreferredAgent` behavior, `Set workspace default from current pane`, top-level `Clear workspace default`, or active-default inheritance for newly added workspaces unless a later user decision explicitly promotes those behaviors.

Conservative default for new workspaces: no workspace override; use runtime startup defaults until the user sets that workspace's default in the dialog.

Conservative default for missing legacy metadata: no workspace override; use runtime startup defaults. If automatic first-run bootstrap seeding is retained for a future implementation reason, explicit cleared-state persistence is mandatory and must prevent silent reseeding after the user chooses runtime defaults.

### 4. Decide the provider/model source conservatively during implementation

Preferred implementation default: load available provider/model/variant choices from existing runtime/provider capability facts, such as `OpenCodeSessionCapabilities.AvailableModels` and model variants, using a SampleHost-local runtime capability read with test hooks. Do not parse OpenCode config files directly from SampleHost.

If a narrow reusable read seam is still needed, it must expose only non-secret provider/model/variant facts or current run-target facts, not workspace policy, provider auth/config, account state, or raw provider internals.

## Defaults And Decisions Made

- The menu item label is `Change default model...` unless implementation conventions require a Unicode ellipsis; tests should accept the exact chosen label.
- The action belongs at the bottom of the workspace context menu after rename and path.
- The dialog, not the top-level menu, is the right place for status and clear/default behavior.
- The action edits the clicked workspace without selecting it, matching existing rename/path targeting behavior.
- Workspace defaults are provider/model/variant only; agent defaults are out of scope.
- Newly added workspaces do not inherit the active workspace default by default.
- Missing legacy default metadata means no workspace override/runtime startup defaults.
- Workspace default semantics are SampleHost-local. Reusable controls/runtime may expose narrowly scoped read facts only if source investigation proves the SampleHost cannot otherwise populate the picker reliably.
- Existing panes of all states, including not-yet-started, pending-start, failed, reset, and started panes, are not retargeted by changing a workspace default. Only panes created after the change inherit it.

## Synthesized Review Findings

- Four read-only review lanes agreed the simplified three-item menu is the right user-facing shape and that the noisy evidence-branch rows should not ship as top-level actions.
- The main scope risk is accidentally carrying over evidence-branch behavior that is broader than the user's request: workspace-default agent persistence, `Set workspace default from current pane`, active-default inheritance for new workspaces, and public `CurrentRunTarget`-style control seams.
- The provider/model catalog source is feasible but must be proven during implementation. The safe default is runtime/provider capability facts with SampleHost test hooks, not OpenCode config parsing or provider/account/config APIs.
- Dialog tests should be required, not optional, because existing SampleHost workspace dialogs already have test hook patterns.
- Docs updates are implementation-dependent: SampleHost README and current-state docs should change when behavior lands; `docs/reference/control-contract.md` changes only if implementation adds or changes public reusable seams.

## Max-Confidence Review Record

Review lanes: `4` read-only `investigate` lanes on 2026-05-25.

| Lane | Task/session | Scope |
| --- | --- | --- |
| UX/product boundary | `session-id-0788` | Product/user outcome, menu priority, accessibility, and SampleHost-vs-product boundary. |
| State/session semantics | `session-id-0787` | Workspace default state, pane/session semantics, persistence, exact restored sessions, legacy/cleared metadata, and failure modes. |
| Implementation seams | `session-id-0786` | Provider/model/variant catalog source, public seam risk, Avalonia dialog shape, and SampleHost/control/runtime coupling. |
| Validation/docs/workflow | `session-id-0785` | Validation strategy, docs/index routing, worktree/handoff obligations, test coverage gaps, and implementation readiness. |

Synthesis:

- No human decision is required before implementation; the user already chose the top-level menu order and accepted the one-action model-default surface.
- Default the feature to provider/model/variant only. Do not include agent selection in workspace defaults.
- Default missing legacy metadata and newly added workspaces to runtime startup defaults/no workspace override.
- Keep clear/use-runtime-default inside the dialog and persist explicit cleared/no-override state if any automatic seeding path exists.
- Implement dialog coverage as focused headless tests with test hooks; do not rely only on manual UI smoke.

## Human Decisions

None. The user already chose top-level menu order and accepted the simplified one-action model-default surface.

## Gaps, Concerns, And Blockers

- Provider/model catalog source needs implementation-time proof. The safe default is to use existing runtime/provider capability facts, not SampleHost-owned config parsing.
- Manual UI validation is expected to be not run unless the operator explicitly authorizes a SampleHost launch.
- If implementation starts from `dev`, model-default persistence plumbing may need to be brought forward or reimplemented. If it starts from `ai/samplehost-model-defaults-plan`, the noisy menu shape must be removed/reworked rather than polished.
- Avoid accidental scope expansion from the evidence branch: workspace-default agent persistence, active-default inheritance for newly added workspaces, and public `CurrentRunTarget` seams are not part of the simplified default-model UX unless explicitly justified during implementation.

## Acceptance Criteria

- Workspace context menu order is exactly rename, path, then `Change default model...`.
- No disabled workspace-default status row appears in the top-level workspace context menu.
- No top-level `Set workspace default from current pane` or `Clear workspace default` menu items appear.
- `Change default model...` opens a SampleHost-owned surface for selecting the workspace default provider/model/variant.
- `Change default model...` targets the clicked workspace without selecting it, and remains available for inactive workspaces unless a workspace-operation blocker applies.
- The picker/dialog makes clear that the default applies only to future fresh panes.
- New panes opened after a workspace default change use the new default.
- Existing panes of any state are not silently retargeted when the workspace default changes.
- Exact restored sessions are not overwritten by workspace defaults.
- Newly added workspaces start with no workspace override/runtime startup defaults unless the user sets their default.
- Workspace default state persists through SampleHost shell state when shell-state persistence is enabled.
- Explicit clear/use-runtime-default behavior survives restart and does not silently reseed unless the user resets state.
- Workspace default state stores provider/model/variant only; no workspace-default agent selection is added.
- Provider/account/config credential surfaces remain out of scope.

## Validation Strategy

- Focused Zellij SampleHost tests for menu order and absence of the previous noisy top-level rows.
- Focused SampleHost tests for dialog open/apply/cancel/clear/use-runtime-default behavior with test hooks.
- Focused SampleHost tests for clicked inactive workspace targeting without selecting it.
- Focused SampleHost tests that new workspaces do not inherit the active workspace default unless a later user decision changes that behavior.
- Focused SampleHost tests that workspace defaults do not store/apply agent defaults.
- Focused SampleHost tests for new-pane inheritance, existing-pane non-retargeting, exact-session precedence, persisted default, explicit cleared/default state, and legacy state compatibility.
- `dotnet build OpenCodeAvalonia.sln -m:1` after implementation.
- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~ZellijSampleHostTests" -m:1` after implementation.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` after implementation.
- `git diff --check` and conflict-marker scan for touched files.
- Manual UI validation: not run unless explicitly authorized.

## Implementation Handoff

- Implement in a separate explicit implementation task; this max-confidence plan stops before code changes.
- Start from the assigned implementation task worktree/branch, not the protected root.
- If reusing changes from `ai/samplehost-model-defaults-plan`, preserve useful persistence/session semantics but replace the top-level context-menu UX with the simplified three-item order and remove/narrow agent-default, set-from-current-pane, top-level clear, and new-workspace-inherits-active-default behavior.
- Update `samples/OpenCodeAvalonia.ZellijSampleHost/README.md`, `docs/architecture/current-state.md`, and `docs/reference/control-contract.md` only if the implementation changes live product/sample truth or public control contract seams.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Manual UI validation | Not run | Agent must not launch SampleHost UI unless explicitly authorized for that exact launch. |
| Provider/account credentials/settings | Out of scope | Provider credentials, OAuth/account/config mutation, and provider settings remain OpenCode/provider/host-owned. |
| Provider/model catalog source | Resolved in implementation | Dialog options are built from existing `IOpenCodeSession.Capabilities` model facts (`AvailableModels`, current model, and available variants); SampleHost does not parse OpenCode config files or add reusable public seams. |
| Upstream `origin/dev` integration | Completed before edits | `origin/dev` was merged into `ai/simplify-model-default-plan` with a clean merge commit before feature edits because the branch was 1 ahead/1 behind. |
| Final integrated validation evidence | Recorded | `git diff --check` passed; changed `*.cs`/`*.md` conflict-marker scan passed; focused SampleHost class test initially failed once with an Avalonia Headless dispatcher/setup ownership error, then the exact failed test and full focused class rerun passed; fast suite passed; slow Risk groups were not applicable; staging/commit/push/merge/cleanup remain out of this lane. |
| Interactive app/UI launch | Not run | Unauthorized/operator-owned; no SampleHost or Windows UI launch was performed. |

## Done Ledger

| Item | Evidence |
| --- | --- |
| User menu priority recorded | Goal and Current Plan record rename first, path second, model-default change third/bottom. |
| Noisy prior menu shape classified | Authority Inputs and Acceptance Criteria reject top-level status/set/clear rows. |
| Initial plan artifact created | `plans/2026-05-25-samplehost-simplified-default-model-ux-plan.md` in `ai/simplify-model-default-plan`. |
| Max-confidence review completed | Four read-only investigate lanes reviewed UX, state/session semantics, implementation seams, and validation/docs/workflow; task/session IDs and synthesis are recorded above. |
| Parent synthesis applied | This plan now records the conservative defaults: provider/model/variant only, clicked-workspace targeting, no active-default inheritance for new workspaces, runtime capability catalog source, and required dialog tests. |
| Pre-implementation integration completed | Clean merge of `origin/dev` into `ai/simplify-model-default-plan` before implementation edits. |
| Workspace context menu implemented | `CreateWorkspaceContextMenu` now orders `Rename workspace`, `Change workspace path`, and `Change default model...`; tests reject top-level status/set/clear rows. |
| Default model dialog implemented | SampleHost-owned dialog shows current default, provider/model/variant choices from session capabilities, clear/use-runtime-default, and future-fresh-pane scope text. |
| Scoped state semantics implemented | Workspace defaults and per-pane preferred models are provider/model/variant only; new panes inherit the current workspace default, existing panes keep their prior pane metadata, exact restored sessions do not receive `PreferredModel`, and new workspaces start with no override. |
| Persistence/tolerance implemented | Shell state persists workspace/pane model metadata and drops malformed optional model metadata without quarantining otherwise valid shell state. |
| Focused SampleHost proof rerun passed after intermittent setup failure | Initial `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~ZellijSampleHostTests" -m:1` failed once: Failed 1, Passed 85, Total 86; `LayoutSelectorSelectionChangesActiveLayoutWithoutRealSidecar` failed with Avalonia Headless dispatcher/setup ownership error at `ZellijSampleHostTests.cs:line 1535`. Exact failed-test rerun passed: Passed 1, Failed 0. Full focused class rerun passed: Passed 86, Failed 0. |
| Review-blocking no-variant restore fix drafted | `TryReadModelSelection` now normalizes missing, JSON-null, and whitespace optional model variants to `null`; focused no-variant restore/preselection and adjacent malformed-optional persistence tests passed. |
| Durable docs updated | `samples/OpenCodeAvalonia.ZellijSampleHost/README.md` and `docs/architecture/current-state.md` describe the landed sample-local default-model behavior; no public control-contract doc change was needed because no reusable public seam was added. |
| Final docs/check validation recorded | `git diff --check` passed. Conflict-marker scan over changed `*.cs`/`*.md` passed. `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed with 741 passed, 0 failed across reported projects. Slow Risk groups were not applicable because documented groups are TranscriptScroll, TranscriptRendering, RuntimeSidecar, RuntimePolling, and ControlRichSurface, while this change is SampleHost model-default UI/state/docs/tests. |
