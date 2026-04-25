# Power User Composer UI Plan

## Goal
Implement the UI-side OpenCode power-user composer affordances that were deferred by `plans/2026-04-24-composer-runtime-command-seam-plan.md`, using the already-landed normalized runtime/session seams rather than upstream TUI/app shell code.

## Source Plan
- `plans/2026-04-24-composer-runtime-command-seam-plan.md`

## Scope
- Add a composer-contained primary agent selector immediately before provider/model selection.
- Add focused composer completion/execution for `/` slash commands.
- Add focused composer completion/insertion for `@` mentionable agents and file/folder mentions.
- Add `!` one-shot shell command submission that calls the normalized runtime shell seam and labels it as runtime-owned shell execution, not an embedded terminal.
- Keep built-in OpenCode tool execution and command/shell execution runtime-owned.

## Non-Goals
- Do not embed a terminal, editor, browser, file tree, or upstream app/TUI shell.
- Do not add host-side tool override/control mediation.
- Do not add command-file, MCP, skill, provider-auth, or policy configuration UI.
- Do not add multi-session tabs or child-session navigation doctrine.

## Assumptions And Unknowns
- The runtime side is already implemented and exposes `IOpenCodeAgentSession`, `IOpenCodeCommandSession`, `IOpenCodeShellCommandSession`, and `IOpenCodeFileMentionSession` when supported.
- File mention insertion can preserve normalized file prompt parts from selected suggestions; arbitrary typed file paths that were not selected may still remain plain text until a richer tokenizer/history lands.
- Slash command completion should stay small and composer-local for this pass; a full global command palette can layer on the same contracts later.

## Checklist
- [x] status: done | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Controls` | deliverable: UI-facing feature toggles/view state for agent, command, mention, and shell affordances | verification: controls tests | blocker: none | done-when: power-user affordances only appear when capabilities and toggles permit them
- [x] status: done | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml*` | deliverable: primary agent picker, suggestion surface, slash/mention/shell submit handling | verification: controls tests | blocker: none | done-when: UI can select agents, insert suggestions, execute slash commands, and execute `!` shell commands through normalized sessions
- [x] status: done | owner: implementation agent | file scope: `tests/OpenCodeAvalonia.Controls.Tests` | deliverable: deterministic tests for layout, command execution, shell execution, and structured mention submission | verification: `dotnet test OpenCodeAvalonia.sln` | blocker: none | done-when: tests cover the new UI contract without live runtime credentials
- [x] status: done | owner: implementation agent | file scope: docs/plans | deliverable: durable docs updated to match live behavior | verification: doc review | blocker: none | done-when: current-state and control-contract docs stop calling these surfaces future UI work
- [x] status: done | owner: implementation agent | file scope: solution | deliverable: validation and local commit | verification: `dotnet build OpenCodeAvalonia.sln`; `dotnet test OpenCodeAvalonia.sln` | blocker: none | done-when: task branch contains a local commit

## Validation Target
```text
dotnet build OpenCodeAvalonia.sln
dotnet test OpenCodeAvalonia.sln
```

## Implementation Notes
- Added capability/toggle-gated UI surfaces for primary agent selection, slash command suggestions, `@` agent/file mentions, and `!` shell command mode.
- Slash commands and shell commands execute only through `IOpenCodeCommandSession` and `IOpenCodeShellCommandSession`; no host-side tool or shell execution seam was added.
- `@` agent mentions are submitted as `OpenCodePromptAgentMentionPart`; selected file/folder suggestions are submitted as `OpenCodePromptFilePart` with source metadata.

## Validation
- `dotnet build OpenCodeAvalonia.sln` passed with `0` warnings and `0` errors.
- `dotnet test OpenCodeAvalonia.sln` passed: Core `6`, Runtime `37`, Controls `78`, SampleHost `6`.
