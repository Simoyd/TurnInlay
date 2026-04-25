# Header Title Sync Plan

Date: 2026-04-24

## Goal
Make the built-in `OpenCodeControl` toolbar title follow the upstream OpenCode session title that the runtime generates or updates, while preserving a host-supplied title override so layout-owned naming is not replaced by the title agent.

## Current Findings
- The reusable control currently hardcodes the toolbar title as `OpenCode` beside the session status chip.
- Upstream OpenCode creates sessions with default titles shaped like `New session - <timestamp>` or `Child session - <timestamp>`.
- Upstream later generates a concise title through `SessionPrompt.ensureTitle` only while the session title is still the default shape.
- Upstream publishes title changes through `session.updated` with `properties.info.title`; the existing runtime already receives that SSE event type but treats it as transcript-only.
- The current normalized `IOpenCodeSession` contract has `StatusText` but no session title.

## Assumptions
- A host-provided title should win over upstream-generated title display for the control instance.
- When a fixed host title is provided for the built-in runtime path, passing it as the session creation title is the cleanest way to prevent upstream's title agent from replacing it.
- Default upstream titles should be presented like upstream app behavior rather than exposing timestamps in the toolbar.

## Work Items

| Status | Owner | File scope | Deliverable | Verification | Blocker | Done when |
| --- | --- | --- | --- | --- | --- | --- |
| completed | OpenCode | `plans/` | Structured plan | Plan committed with work | none | Plan captures findings, assumptions, scope, and validation |
| completed | OpenCode | `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Runtime` | Normalized session title and runtime updates from create/get/SSE | Runtime tests passed | none | `IOpenCodeSession.Title` changes when OpenCode changes the session title |
| completed | OpenCode | `src/OpenCodeAvalonia.Controls` | Toolbar title binding plus fixed `HeaderTitle` override | Control tests passed | none | Dynamic title updates display only when `HeaderTitle` is unset |
| completed | OpenCode | `docs/reference/control-contract.md`, `docs/architecture/current-state.md` | Durable docs for title contract | Diff reviewed | none | Docs state the new title behavior and override semantics |
| completed | OpenCode | `tests/` | Coverage for runtime title propagation and control override | `dotnet test OpenCodeAvalonia.sln` passed | none | Tests prove generated titles update and host title remains pinned |

## Validation Plan
- `dotnet build OpenCodeAvalonia.sln` passed on 2026-04-24.
- `dotnet test OpenCodeAvalonia.sln` passed on 2026-04-24.

## Out Of Scope
- Recreating upstream session rename UI in the Avalonia control.
- Host-side multi-session title management.
- A host tool override/control seam.
