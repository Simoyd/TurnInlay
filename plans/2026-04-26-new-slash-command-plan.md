# `/new` Slash Command Plan

## Goal
Add `/new` as a built-in composer slash command for the reusable control so an operator can start a fresh control-owned OpenCode conversation without leaving the embedded surface.

## Parity Intake
- Upstream source of truth: upstream interactive clients treat new-conversation startup as runtime-ready until first submit, with session creation flowing through the server/session routes; the already-landed OpenCodeAvalonia lazy lifecycle mirrors that route-backed behavior.
- Normalized OpenCodeAvalonia contract: `/new` is a control-local lifecycle command, not an upstream `/command` template and not an `IOpenCodeRuntimeActionSession` action.
- Capability/toggle gate: show and execute `/new` only when slash commands are enabled, user input is allowed, the control owns the active black-box session, and runtime configuration is available for a restart.
- Upstream UI code not copied: do not port app/TUI session-list, tab, command-palette, or shell-routing logic into `OpenCodeAvalonia.Controls`.
- Proof tests: cover suggestion metadata, selected `/new` execution, draft/attachment cleanup after success, no runtime-command/action dispatch, disabled advanced-session behavior, and autosave-restore suppression on new conversation restart.

## Assumptions
- `/new` should start a fresh conversation for the current workspace/runtime settings rather than navigating a host-owned session list.
- The command is intentionally unavailable for preview host-provided `Session` mode because no public host session-factory or host slash-command executor exists yet.
- A new conversation must not immediately restore the latest autosave snapshot; autosave can remain enabled for subsequent recoverable boundaries after the restart.

## Non-Goals
- Add control-owned tabs, session browser UI, or host navigation doctrine.
- Add a public host command executor API.
- Change runtime-backed compact/undo/redo/fork/share/unshare semantics.
- Push the task branch or merge to `origin/dev`.

## Checklist
- [x] status: done | owner: implementation agent | file scope: docs/src/tests | deliverable: inspect current composer/lifecycle contracts | verification: current docs and code reads | blocker: none | done-when: `/new` boundary is classified as control-local lifecycle command
- [x] status: done | owner: implementation agent | file scope: `plans` | deliverable: structured implementation plan | verification: plan review | blocker: none | done-when: this file captures goal, parity intake, assumptions, non-goals, and checklist
- [x] status: done | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Core` and `src/OpenCodeAvalonia.Runtime` | deliverable: suppress-autosave-restore startup option for fresh `/new` restarts | verification: targeted runtime test passed | blocker: none | done-when: new conversation restart can keep autosave enabled without restoring old snapshots
- [x] status: done | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Controls` | deliverable: `/new` suggestion and transactional execution | verification: targeted control tests passed | blocker: none | done-when: `/new` resets/restarts only the control-owned black-box path and clears draft state after accepted success
- [x] status: done | owner: implementation agent | file scope: docs/reference and docs/architecture | deliverable: durable contract/current-state updates | verification: doc review | blocker: none | done-when: live repo truth explains `/new` command boundaries
- [x] status: done | owner: implementation agent | file scope: solution | deliverable: validation | verification: targeted tests, fast suite, build, and full solution test passed | blocker: none | done-when: implementation is validated
- [x] status: done | owner: implementation agent | file scope: git | deliverable: local task-branch commit | verification: git status/log | blocker: none | done-when: task branch contains the completed local commit

## Validation Plan
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerExecutesNewAsControlOwnedBuiltinCommand|FullyQualifiedName~ComposerFallsBackToPromptForUnknownDisabledOrHiddenSlashAndShellText|FullyQualifiedName~ComposerShowsRuntimeActionsAsBuiltinSlashCommands"` passed: `3` tests.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~StartupCanSkipLatestAutosaveRestoreWhileKeepingPersistenceEnabled|FullyQualifiedName~LatestAutosaveRestoresIntoFreshSessionFromStorageRoot"` passed: `2` tests.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: Core `9`, Runtime `58`, Controls `99`, SampleHost `7`.
- `dotnet build OpenCodeAvalonia.sln` passed with `0` warnings and `0` errors.
- `dotnet test OpenCodeAvalonia.sln` passed: Core `9`, Runtime `61`, Controls `114`, SampleHost `7`.
