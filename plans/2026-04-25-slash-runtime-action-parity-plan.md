# 2026-04-25 Slash Runtime Action Parity Plan

## Goal
Bring reusable-control command UX closer to upstream OpenCode interactive clients by exposing runtime-owned session actions through slash-command composer affordances while preserving the control-first product boundary.

## Context
- Upstream TUI/app expose session actions such as compact, undo, redo, fork, share, and unshare as client-registered commands with slash aliases.
- OpenCodeAvalonia currently exposes those same actions only as runtime action buttons and keeps `/` suggestions limited to upstream `/command` entries.
- Runtime execution must remain behind normalized contracts; the control must not fork upstream TUI/app shell code or become a full command palette/shell.

## Assumptions
- Built-in action slash commands are control command affordances, not upstream `/command` runtime commands.
- Raw `/name` submit should execute a control built-in only for exact known built-in names or aliases; otherwise it remains runtime-command execution.
- Share and unshare remain policy-sensitive runtime actions and should stay capability/toggle gated.
- Fork can initially use the existing runtime action result/navigation path; richer timeline selection can be a later parity slice.

## Unknowns
- Upstream route shapes can differ between the packaged sidecar and the live research repo; changes should prefer compatibility where possible without adding broad fallback layers.
- Exact undo/redo prompt restoration parity depends on how much message/revert metadata the normalized runtime currently preserves.

## Work Items
- [x] status: completed | owner: implementation agent | file scope: plan/docs | deliverable: structured parity plan | verification: docs review | blocker: none | done-when: implementation approach is captured before edits
- [x] status: completed | owner: implementation agent | file scope: core/control | deliverable: slash suggestions include built-in runtime actions with aliases and source separation | verification: controls tests passed in full suite | blocker: none | done-when: `/compact`, `/summarize`, `/undo`, `/redo`, `/fork`, `/share`, and `/unshare` appear and execute as built-ins
- [x] status: completed | owner: implementation agent | file scope: runtime | deliverable: runtime actions use upstream-compatible payloads/routes where normalized state allows | verification: runtime tests passed in full suite | blocker: redo remains coarse-grained because normalized revert cursor metadata is not yet present | done-when: compact sends model payload, unshare uses current route, and undo route behavior is explicitly tested
- [x] status: completed | owner: implementation agent | file scope: UI | deliverable: primary composer row no longer promotes all runtime actions as large text buttons by default | verification: controls tests passed in full suite | blocker: none | done-when: runtime actions are slash-first while Stop/Send remain visible
- [x] status: completed | owner: implementation agent | file scope: docs/tests | deliverable: contract/current-state updates and focused regression tests | verification: `dotnet build` and `dotnet test` passed | blocker: none | done-when: docs align with slash-first parity behavior

## Acceptance Criteria
- Slash suggestions merge runtime `/command` entries and control built-in session actions without conflating their execution paths.
- Selecting or submitting an exact built-in slash command runs `IOpenCodeRuntimeActionSession` rather than `/session/{id}/command`.
- Unknown `/name` behavior remains runtime-owned.
- Runtime action buttons are not the primary visible UX for these actions.
- Contract docs explicitly describe built-in action slash commands and source separation.

## Validation
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`
