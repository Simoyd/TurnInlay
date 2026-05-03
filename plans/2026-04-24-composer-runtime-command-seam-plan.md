# Composer Runtime Command Seam Plan

## Goal
Prepare the runtime and public control contract for OpenCode expert composer parity without moving integration to the upstream TUI/app shell. The control should continue to consume the upstream server/runtime boundary through normalized .NET contracts.

## Findings
- Upstream OpenCode already exposes the needed runtime seams: `/agent`, `/command`, `/session/{id}/prompt_async`, `/session/{id}/command`, `/session/{id}/shell`, and file search/content routes.
- Build versus plan is now upstream primary-agent selection; older mode language is deprecated in favor of agents.
- `@` is an inline normal-prompt affordance for file context and subagent mentions.
- `/` is a command/template/action affordance spanning runtime commands, custom commands, MCP prompts, skills, and control-local commands.
- `!` is a user-executed one-shot shell command recorded as session tool output, not an interactive terminal and not a parent-agent message.
- Current OpenCodeAvalonia already supports provider/model/variant, attachments, tool transcript rendering, approvals/questions, markdown, reasoning, compaction markers, and diagnostics, but lacks a normalized composer-command seam.

## Assumptions
- This pass should prepare product/runtime contracts and docs; full Avalonia popovers, command palette UI, and keybinding parity are follow-up UI work.
- Runtime execution stays OpenCode-owned. This pass must not introduce host-side tool execution or shell execution policy as a product contract.
- The public additions must be additive so existing hosts and advanced sessions continue to compile and operate.

## Non-Goals
- Embed an editor, terminal, file tree, browser, or upstream app/TUI shell.
- Make the control own multi-session layout or child-session navigation doctrine.
- Configure MCP servers, skills, custom tools, provider credentials, or command files inside the control.
- Push task branches or merge to `origin/dev`.

## Checklist
- [x] status: done | owner: three research agents | file scope: upstream/runtime/docs | deliverable: source-backed findings | verification: research summaries | blocker: none | done-when: upstream routes and current contract gaps are identified
- [x] status: done | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Core` | deliverable: normalized agent/command/shell/structured prompt contracts | verification: build/tests | blocker: none | done-when: future UI can target contracts without raw upstream types
- [x] status: done | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Runtime` | deliverable: runtime endpoint mapping for agents, commands, shell, structured parts | verification: runtime tests | blocker: none | done-when: built-in runtime implements the new optional seam
- [x] status: done | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Controls` | deliverable: public structured submission passthrough | verification: control tests | blocker: none | done-when: hosts/future UI can submit normalized structured prompts
- [x] status: done | owner: implementation agent | file scope: docs/plans | deliverable: durable composer parity roadmap | verification: doc review | blocker: none | done-when: future UI plans include power-user OpenCode expectations inside product boundary
- [x] status: done | owner: implementation agent | file scope: solution | deliverable: validation and local commit | verification: `dotnet build OpenCodeAvalonia.sln`; `dotnet test OpenCodeAvalonia.sln` | blocker: none | done-when: task branch contains a local commit

## Implementation Notes
- The seam is intentionally capability-driven and optional. Advanced sessions can implement only the pieces they support.
- The built-in runtime caches discovered agents and commands in `OpenCodeSessionCapabilities`; capability-based discovery flows through `OpenCodeSessionCapabilities.AvailableAgents` and `AvailableCommands` rather than removed public list-refresh APIs.
- Slash command lists split runtime commands from future control/host built-ins; the control should not assume upstream `/command` covers every UI slash action.
- Shell command execution is a runtime request to `/session/{id}/shell` and should render as user-executed shell/tool output, not assistant prose.

## Validation
- `dotnet build OpenCodeAvalonia.sln` passed with `0` warnings and `0` errors.
- `dotnet test OpenCodeAvalonia.sln` passed: Core `5`, Runtime `37`, Controls `66`, SampleHost `5`.

## Follow-Up UI Work
- Landed in `plans/2026-04-24-power-user-composer-ui-plan.md`: composer-contained agent selector left of provider/model, focused `/` command completion/execution, `@` completion for files/folders and non-primary agents, and `!` one-shot shell mode with explicit runtime-owned shell labeling.
- Still deferred: compact, undo/redo, fork, share/unshare actions only behind runtime capabilities and host policy.
- Still deferred: expose child-session references as host navigation requests, not control-owned tabs.
