# 2026-04-26 CLI New Slash Parity Plan

## Status
- Status: implementation plan for replacing the current `/new` restart path with upstream-parity session lifecycle delegation.
- Branch: `ai/slash-new-cli-parity`.
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-slash-new-cli-parity`.
- Deliverable: `/new` should no longer restart the OpenCode sidecar/control-owned runtime session object; it should clear the active conversation in-process and rely on the existing lazy session-create path for the next prompt, runtime slash command, or shell command.

## Problem
The landed `/new` implementation made the command available, but it implemented a heavier Avalonia-specific reset/restart flow. That path disposes the current control-owned runtime session, starts a new runtime session object, suppresses autosave restore for that one start, and then returns to lazy runtime-ready state.

That is not how upstream OpenCode behaves. Upstream already has `/new`, and the parity target is faster in-process navigation to a no-active-session state, not a full OpenCode runtime restart.

## Upstream Parity Intake

| Requirement | Answer |
| --- | --- |
| User behavior being matched | OpenCode CLI/TUI `/new` / `session.new` creates a fresh conversation boundary without restarting the OpenCode process. |
| Upstream source of truth | `upstream/opencode/packages/opencode/src/cli/cmd/tui/app.tsx:421-435` registers slash `new`/alias `clear` and handles it with `route.navigate({ type: "home" })` plus `dialog.clear()`. `upstream/opencode/packages/opencode/src/cli/cmd/tui/context/route.tsx:5-42` shows this is in-process route state. `upstream/opencode/packages/opencode/src/cli/cmd/tui/component/prompt/index.tsx:681-697` creates a session lazily when submitting from a no-session prompt. `upstream/opencode/packages/opencode/src/server/routes/instance/session.ts:202-226` exposes the normal `session.create` route, and `upstream/opencode/packages/opencode/src/session/session.ts:408-435` publishes `session.created`. |
| Normalized OpenCodeAvalonia contract | Add a small optional conversation lifecycle interface to Core. The built-in runtime implements it by clearing session-scoped state while preserving the initialized runtime/server. The control `/new` built-in delegates to that interface instead of calling `ResetAsync()`/`StartAsync()`. |
| Capability and feature-toggle gate | Keep `/new` behind `ShowSlashCommands`, `AllowUserInput`, no pending interaction, control-owned active session, ready/faulted state, and the lifecycle interface. Do not dispatch `/new` through `IOpenCodeCommandSession` or `IOpenCodeRuntimeActionSession`. |
| App/TUI code that must not be copied | Do not port TUI route, dialog, command-palette, prompt editor, or shell UI code. Use it as semantic evidence only. |
| Delegation proof tests | Control tests must prove `/new` calls the lifecycle seam without invoking runtime commands/actions or starting a second runtime session. Runtime tests must prove the built-in runtime clears active session state without another `POST /session`, then lazily creates a new session on the next submit through the existing route-backed path. |

## Current Behavior Findings
- Current control implementation routes `/new` through `StartNewConversationAsync` in `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`.
- That method snapshots config/draft/attachments, calls `ResetAsync()`, swaps in a restart config with `ExistingSessionId = null` and `RestoreLatestAutosaveOnStart = false`, then calls `StartAsync()` again.
- Existing control tests assert two built-in session starts and disposal of the first session, which encodes the slow behavior rather than upstream parity.
- The runtime already supports the desired lazy post-new behavior: `EnsureActiveSessionAsync()` creates a session on first prompt, runtime command, or shell command through `POST /session`, then dispatches through existing prompt/command/shell routes.

## Implementation Plan
- Add `IOpenCodeConversationLifecycleSession` with `StartNewConversationAsync(...)` to `OpenCodeAvalonia.Core`.
- Implement it in `OpenCodeRuntimeSession` by clearing active session id, title, transcript, tool activity, pending interactions, task progress, share/revert state, work boundaries, recoverable snapshot state, retry/busy state, and session-scoped capabilities while preserving provider/model/agent/command runtime-scope capabilities and the running sidecar/server connection.
- Make refresh/poll reconciliation tolerate the runtime-ready/no-active-session state so stale queued refreshes from the previous session do not fault the runtime after `/new`.
- Change `OpenCodeControl` `/new` execution to call the lifecycle seam instead of reset/restart.
- Update tests that currently prove restart behavior so they prove no second built-in runtime start, no command/action dispatch, no first-session disposal, cleared active session id, cleared transcript, and lazy runtime readiness.
- Add runtime tests for in-process new-session clearing plus next-submit lazy creation.
- Update current-state and control-contract docs to say `/new` now mirrors upstream `session.new` by clearing the active conversation in-process and using lazy session creation, not restarting the runtime.

## Non-Goals
- No upstream source edits.
- No Avalonia port of upstream TUI/app route or dialog code.
- No host slash-command executor API.
- No control-owned multi-session navigation or tab shell.
- No deletion/mutation of the previous upstream session.
- No autosave restore after `/new`; the runtime stays initialized and simply has no active session until the next submit.

## Validation
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "ComposerExecutesNewAsControlOwnedBuiltinCommand"`
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "NewConversation"`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- `dotnet build OpenCodeAvalonia.sln`
