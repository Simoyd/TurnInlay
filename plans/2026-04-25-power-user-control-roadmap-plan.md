# Power User Control Roadmap Plan

## Goal
Lock the next control-level power-user work as the active planning target after the completed composer affordance pass. The target user is a daily advanced operator who helps other people through complex work and needs fast control-level navigation, recovery, and session-management affordances without turning the reusable control into a full ADE shell.

## Source Context
- `plans/2026-04-24-composer-runtime-command-seam-plan.md`
- `plans/2026-04-24-power-user-composer-ui-plan.md`
- `docs/architecture/product-boundary.md`
- `docs/reference/control-contract.md`

## Current Locked Scope
- Add a keyboard-first control command palette for single-session control actions and runtime-capability-backed actions.
- Add prompt history with OpenCode CLI-equivalent behavior expectations before implementation, including corner cases around multiline drafts, busy sessions, edits, cleared drafts, and persisted versus session-local history.
- Add capability-gated compact, undo/redo, and fork actions through normalized runtime/session contracts rather than control-local file or session mutation.
- Add subagent/child-session navigation surfaces as host navigation requests; the control may show references and request navigation, but it must not own multi-session tabs or app-level routing doctrine.
- Add a decision/approval editor button immediately to the right of `Attach` in the composer action row, opening a compact control-owned surface for pending and recent approvals/questions when normalized data exists.
- Add a read-only todo/task dock for runtime-provided task progress; the control displays current task state but does not become a task manager.
- Add richer external-open context so file/URL open requests carry source and correlation metadata before host handling.

## Boundary Rules
- Do not embed an editor, browser, file tree, full terminal, or upstream app/TUI shell.
- Do not add host-side tool override/control mediation in this roadmap.
- Do not make command palette actions global shell navigation; keep them scoped to one control instance unless a host explicitly injects host-owned actions later.
- Do not make the control own session tabs, child-session layout, share policy, approval policy, auth, provider credentials, MCP configuration, or workspace persistence policy.
- Keep new APIs capability-driven and optional so host-provided sessions can implement only the pieces they support.
- Prefer normalized contracts in `OpenCodeAvalonia.Core` and runtime-owned execution in `OpenCodeAvalonia.Runtime`; `OpenCodeAvalonia.Controls` owns presentation and operator interaction.

## Assumptions And Unknowns
- Command palette can start with built-in control actions plus already-discovered runtime slash commands, then add host extension points only after the local command model is stable.
- Prompt history should be researched against upstream OpenCode CLI/TUI behavior before coding because history edge cases are easy to make subtly wrong.
- Compact, undo/redo, fork, subagent navigation, todos, and richer external-open metadata likely require new normalized contracts or capability flags.
- The decision/approval editor can start as a compact control surface over pending requests and recent normalized interaction records; durable audit semantics need a separate decision if they become a supported compliance surface.
- Todo/task display depends on whether upstream exposes stable session todo metadata through the server routes or event stream in the pinned runtime version.

## Work Breakdown
- [ ] status: pending | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Controls`, tests | deliverable: command palette model, UI, keyboard entry point, disabled-state handling, and runtime slash-command bridging | verification: control tests | blocker: none | done-when: common control actions can be invoked keyboard-first without conflicting with composer `/` commands
- [ ] status: pending | owner: implementation agent | file scope: upstream research, `src/OpenCodeAvalonia.Controls`, tests | deliverable: OpenCode CLI-aligned prompt history behavior and tests for corner cases | verification: control tests plus documented behavior notes | blocker: upstream behavior must be inspected first | done-when: prompt history handles multiline drafts, edits, empty drafts, busy state, and reset behavior predictably
- [ ] status: pending | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Runtime`, `src/OpenCodeAvalonia.Controls`, tests | deliverable: compact plus undo/redo/fork contracts and capability-gated control actions | verification: core/runtime/control tests | blocker: runtime route support must be confirmed | done-when: supported actions flow through runtime-owned seams and unavailable actions stay hidden/disabled
- [ ] status: pending | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Runtime`, `src/OpenCodeAvalonia.Controls`, sample host/tests | deliverable: subagent/child-session references and host navigation request events | verification: core/control/sample-host tests | blocker: route/event shape must be confirmed | done-when: the control can request host navigation without owning tabs or layout
- [ ] status: pending | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Controls`, tests | deliverable: decision/approval editor button beside `Attach` and compact pending/recent interaction surface | verification: control tests | blocker: recent decision history shape may need contract work | done-when: operators can inspect or act on approvals/questions from the composer row without modal shell UI
- [ ] status: pending | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Runtime`, `src/OpenCodeAvalonia.Controls`, tests | deliverable: read-only todo/task dock from normalized runtime task metadata | verification: runtime/control tests | blocker: upstream todo metadata availability must be confirmed | done-when: current task progress is visible without creating a task-management product surface
- [ ] status: pending | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Controls`, sample host/tests | deliverable: richer external-open request metadata and host-facing correlation context | verification: core/control/sample-host tests | blocker: none | done-when: host open requests include enough source context for policy/logging without embedding viewers

## Deferred Feature Ideas
Future-looking ideas that are not part of this active roadmap are recorded in `docs/architecture/power-user-control-feature-ideas.md`.

## Validation Target
```text
dotnet build OpenCodeAvalonia.sln
dotnet test OpenCodeAvalonia.sln
```

Docs-only updates for this planning lock may validate with repository status and markdown review when no product code changes are made.
