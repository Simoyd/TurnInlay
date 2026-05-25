# SampleHost Workspace Model Default UX Follow-Up Plan

Date: 2026-05-25

Status: Deferred follow-up plan. This is a planning artifact only; no product code is implemented by this plan.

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
   - Stores that selection as the active workspace default.
   - Persists it through SampleHost shell state.
   - Applies only to future fresh panes in that workspace.

2. **Clear workspace default**
   - Removes the workspace-specific default.
   - Future panes fall back to the app/runtime seed behavior already supported by the existing persistence plumbing.
   - Must not alter existing panes or exact restored sessions.

3. **Workspace default status**
   - Show the current workspace default in the context menu label, tooltip, status line, or another lightweight sample-local affordance.
   - The display should distinguish workspace default from the active pane's current model.

Optional follow-up, only if cheap and local:

- Add a direct "Set as workspace default" affordance near the model picker, but avoid making `OpenCodeControl` own workspace policy. The reusable control should not learn about SampleHost workspaces.

## Session And Pane Semantics

- Fresh pane startup uses pane current selection if present, otherwise workspace default.
- New panes opened after changing the workspace default inherit the new workspace default.
- Existing open panes are not automatically retargeted when the workspace default changes.
- Exact restored sessions must resume with the same provider/model/variant/agent they were using before close.
- Exact restored sessions must not receive `PreferredModel` or `PreferredAgent` from the workspace default during recovery.
- If a restored session exposes its current model after recovery, SampleHost may update pane-level current-selection metadata for future exact recovery, but must not use it to overwrite the workspace default without an explicit user action.

## Persistence Requirements

- Workspace defaults remain SampleHost-owned shell-state metadata.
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
- The workspace default can be cleared from the same or equivalent workspace-owned UI surface.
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
  - new pane inheritance after default change,
  - restart preserving workspace default,
  - exact restored session model/variant/agent preservation,
  - restored session precedence over workspace default,
  - CLI flags with model metadata present.
- Build: `dotnet build OpenCodeAvalonia.sln -m:1`.
- Fast tests: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- Manual UI validation remains operator-owned unless explicitly authorized for the exact app launch.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Exact OpenCode CLI/global-recent default parity | Out of scope | This UX plan can use existing SampleHost/runtime model metadata; exact default acquisition remains separate. |
| User-facing workspace settings surface | Required for this follow-up | The missing piece is an explicit SampleHost-owned UI/action path, likely in the workspace/tab context menu. |
| Manual UI validation | Not run | This is a plan-only change; no app launch was authorized or run. |

## Done Ledger

| Item | Evidence |
| --- | --- |
| UX gap captured | This plan records that persistence plumbing alone is not enough without an explicit workspace-default UI. |
| Restored-session model preservation captured | Acceptance criteria require existing/restored sessions to resume with their prior model/variant/agent and not be overwritten by workspace defaults. |
