# SampleHost Workspace Model Default UX Follow-Up Plan

Date: 2026-05-25

## Status

- Phase: reviewed planning; no product code is implemented by this plan.
- Last updated: 2026-05-25 after max-confidence review.
- Current confidence: high for the sample-local workspace context-menu UX shape; medium for reading the active pane's exact current run target because the current public control surface does not expose it.
- Branch/worktree: `ai/samplehost-model-defaults-plan` at `/home/operator/source/repos/worktrees/OpenCodeAvalonia-samplehost-model-defaults-plan`.
- Next action: decide the current-run-target source, then implement in a separate prompt.

## Human Decisions

1. **Current run-target source for "Set workspace default from current pane".**
   - If the intended UX must read the actual model/variant/agent currently selected inside `OpenCodeControl`, implementation likely needs a narrow policy-neutral reusable read seam under `src/` plus `docs/reference/control-contract.md` updates. The seam must expose current run-target state only; workspace policy stays in SampleHost.
   - If a public seam is not acceptable for this follow-up, narrow the action to "Set workspace default from SampleHost-known pane default/startup selection" and do not claim it reads the current control picker/session state.
   - Recommended default if the original wording matters: allow the narrow reusable read seam when implementation proves the sample cannot reliably observe current picker state otherwise.

## Purpose

Capture the missing user-facing path for workspace model defaults in `ZellijSampleHost`.

The current implementation added SampleHost-local model/default persistence plumbing, but the user cannot clearly set or inspect a workspace default from the UI. That makes the feature confusing: the pane model dropdown changes the active pane/session, but it is not an obvious workspace-default editor.

## User Outcome

- A user can set the active workspace's default model/variant/agent from the UI.
- New panes in that workspace use the workspace default.
- Restart preserves the workspace default.
- Existing/restored sessions resume with the same model/variant/agent they were using, not the current workspace default.
- The UI makes it clear whether the user is changing the current pane/session model or the workspace default for future panes.

## Proposed UX Shape

Use the workspace/tab right-click context menu as the primary action surface.

Required actions:

1. **Set workspace default from current pane**
   - Reads the active pane/session's current provider/model/variant and preferred agent when available.
   - Enable only when the clicked workspace is the active workspace and the source pane is unambiguous.
   - Recommended source-pane rule: use a tracked focused/last-interacted visible pane if implementation can prove it; otherwise disable the action rather than guessing.
   - Stores that selection as the active workspace default.
   - Persists it through SampleHost shell state.
   - Applies only to future fresh panes in that workspace.

2. **Clear workspace default**
   - Removes the workspace-specific default.
   - Persist the clear as an explicit cleared state/sentinel, not just `ModelDefault = null`, so default startup seeding does not silently recreate the cleared default on the next launch.
   - Future panes fall back to the app/runtime seed behavior already supported by the existing persistence plumbing.
   - Must not alter existing panes or exact restored sessions.

3. **Workspace default status**
   - Show the current workspace default in the context menu label, tooltip, status line, or another lightweight sample-local affordance.
   - The display should distinguish workspace default from the active pane's current model.
   - Include accessible menu labels/help text so keyboard/context-menu users can tell whether the action is enabled and what default is currently configured.

Optional follow-up, only if cheap and local:

- Add a direct "Set as workspace default" affordance near the model picker, but avoid making `OpenCodeControl` own workspace policy. The reusable control should not learn about SampleHost workspaces.

## Session And Pane Semantics

- Fresh pane startup uses pane current selection if present, otherwise workspace default.
- If a pane inherits a workspace default when created/configured, freeze that pane's current/default metadata as needed so later workspace-default changes do not retarget already-open panes.
- New panes opened after changing the workspace default inherit the new workspace default.
- Existing open panes are not automatically retargeted when the workspace default changes.
- Exact restored sessions must resume with the same provider/model/variant/agent they were using before close.
- Exact restored sessions must not receive `PreferredModel` or `PreferredAgent` from the workspace default during recovery.
- If a restored session exposes its current model after recovery, SampleHost may update pane-level current-selection metadata for future exact recovery, but must not use it to overwrite the workspace default without an explicit user action.

## Persistence Requirements

- Workspace defaults remain SampleHost-owned shell-state metadata.
- Workspace default state must distinguish absent legacy metadata, explicit user-cleared metadata, and a concrete provider/model/variant/agent selection.
- Pane/session current selection metadata must be persisted when needed to ensure restored sessions resume with the same model/variant/agent.
- Existing shell-state files without model/default fields must keep loading.
- Invalid model/default metadata should be dropped or reseeded without discarding valid tabs, panes, layouts, or exact session bindings.
- `--no-shell-state`, `--no-recover-shell-state`, and `--reset-shell-state` behavior must remain correct with workspace and pane model metadata present.

## Product Boundary

- Keep this sample-local under `samples/OpenCodeAvalonia.ZellijSampleHost` and matching tests unless a real reusable runtime/control gap is found.
- Do not add `SampleOrchestration` or any shared sample orchestration layer.
- Do not make `OpenCodeControl` responsible for workspace-default policy.
- Do not read OpenCode global `model.json` from SampleHost.
- Exact OpenCode CLI/global-recent default parity remains separate from this UX follow-up unless explicitly promoted.

## Acceptance Criteria

- Right-clicking the workspace/tab exposes a way to set the workspace default from the active pane's current model/variant/agent.
- That set action is disabled or clearly unavailable when the clicked workspace is not active, no source pane is known, or the source pane has no observable current run target.
- The workspace default can be cleared from the same or equivalent workspace-owned UI surface.
- A cleared workspace default stays cleared across restart unless the user sets a new default or resets state.
- The UI shows enough current-default status that a user can tell what default future panes will use.
- New panes opened after setting a workspace default use that default.
- Restart preserves the workspace default.
- Existing/restored sessions resume with the same model/variant/agent they were using before close.
- Existing/restored sessions are not overwritten by later workspace-default changes.
- Existing open panes are not silently retargeted when workspace default changes.
- State CLI flags continue to behave correctly with model metadata present.
- The feature remains sample-local and does not widen reusable control/runtime contracts unless a real gap is proven.

## Validation Expectations When Implemented

- Focused `OpenCodeAvalonia.ZellijSampleHost.Tests` for:
   - context-menu/set-default action from active pane selection,
   - clear-default action,
   - explicit cleared-default persistence across restart,
   - inactive workspace menu disabled/targeting behavior,
   - no-active-pane/no-current-model disabled behavior,
   - new pane inheritance after default change,
   - existing open pane non-retargeting after default change,
   - restart preserving workspace default,
   - exact restored session model/variant/agent preservation,
   - restored session precedence over workspace default,
   - CLI flags with model metadata present.
- Build: `dotnet build OpenCodeAvalonia.sln -m:1`.
- Fast tests: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- Docs validation: update/check `samples/OpenCodeAvalonia.ZellijSampleHost/README.md`, `docs/architecture/current-state.md`, `docs/reference/control-contract.md` if a reusable read seam is added, and `plans/README.md` if this plan remains current routing; run docs-maintenance checks for touched docs.
- Manual UI validation remains operator-owned unless explicitly authorized for the exact app launch.

## Max-Confidence Review Record

Review lanes: `4` read-only `investigate` lanes on 2026-05-25.

| Lane | Task/session | Scope |
| --- | --- | --- |
| UX/product boundary | `session-id-0796` | Product outcome, UX clarity, accessibility, and SampleHost boundary. |
| Code seams | `session-id-0795` | Implementation feasibility, Avalonia/sample UI integration, public control/runtime seams. |
| State/session semantics | `session-id-0794` | Persistence, cleared/default states, exact-session and picker-state fidelity. |
| Validation/docs/workflow | `session-id-0793` | Test strategy, docs updates, plan readiness, and handoff. |

Synthesis:

- The plan correctly keeps workspace-default policy sample-local and avoids making `OpenCodeControl` own SampleHost workspace semantics.
- The main unresolved decision is the source of the active pane's current run target. Current evidence says SampleHost can set preferred model/agent but cannot reliably read the built-in control picker's current model/variant/agent through the existing public contract.
- Clear-default semantics need an explicit persisted cleared state; nullable `ModelDefault` currently also means legacy/missing metadata and may be reseeded on default startup.
- Workspace context menus target the clicked workspace without selecting it, so set-from-current-pane should not silently copy from the active workspace into an inactive clicked workspace.
- The plan needs tests for disabled/ambiguous action states, explicit cleared-default restart behavior, existing-open-pane non-retargeting, and docs/control-contract updates if any reusable read seam is introduced.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Exact OpenCode CLI/global-recent default parity | Out of scope | This UX plan can use existing SampleHost/runtime model metadata; exact default acquisition remains separate. |
| User-facing workspace settings surface | Required for this follow-up | The missing piece is an explicit SampleHost-owned UI/action path, likely in the workspace/tab context menu. |
| Current run-target read seam | Human decision needed before implementation if exact current picker/session state is required | Current public control outputs do not expose model/variant/agent; choose a narrow reusable read seam or narrow the UX claim to SampleHost-known pane metadata. |
| Manual UI validation | Not run | This is a plan-only change; no app launch was authorized or run. |

## Done Ledger

| Item | Evidence |
| --- | --- |
| UX gap captured | This plan records that persistence plumbing alone is not enough without an explicit workspace-default UI. |
| Restored-session model preservation captured | Acceptance criteria require existing/restored sessions to resume with their prior model/variant/agent and not be overwritten by workspace defaults. |
| Max-confidence review completed | Four read-only investigate lanes reviewed UX/product boundary, code seams, state/session semantics, and validation/docs/workflow; synthesis and the current-run-target decision are recorded above. |
