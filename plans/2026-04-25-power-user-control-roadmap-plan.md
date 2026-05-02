# Power User Control Roadmap Plan

## Goal
Define the next implementation-ready roadmap for OpenCode power-user behavior inside the reusable Avalonia control plus a sample-host proof path, after the landed composer runtime command seam and composer UI work.

Implementation confidence is considered ready for dispatch: the remaining technical unknowns are now explicit work-package inputs with stop conditions, and the user-facing boundary decisions needed for the first pass are captured below.

## Source Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/reference/control-contract.md`
- `docs/architecture/upstream-opencode-investigation.md`
- `plans/2026-04-24-composer-runtime-command-seam-plan.md`
- `plans/2026-04-24-power-user-composer-ui-plan.md`
- `plans/2026-04-25-composer-suggestions-above-input-plan.md`
- local upstream inspection under `upstream/opencode` for keybinds, session commands, child sessions, compaction, fork/share, revert/unrevert, and summarize routes

Supersession note, 2026-05-01 Wave 3 cleanup: public `OpenCodeCommandSource.ControlBuiltin` and `OpenCodeCommandSource.Host` were removed before stable API claims. Treat older references to reserved command-source values as historical; future host command work must define a real discovery/execution contract before reintroducing any host command source.

## Current Baseline
- The control already has the normalized composer seam for primary agent selection, slash commands, structured prompt parts, file mention search, and one-shot shell commands.
- The built-in runtime maps those seams to upstream `/agent`, `/command`, `/find/file`, `/session/{id}/prompt_async`, `/session/{id}/command`, and `/session/{id}/shell`.
- The composer already renders `/`, `@`, and `!` suggestions above the draft text box inside the darker composer surface.
- The control already exposes feature toggles for agent picker, slash commands, agent mentions, file mentions, shell commands, markdown, reasoning, compaction markers, diagnostics, and message actions.
- `OpenCodeCommandSource` already reserves `ControlBuiltin` and `Host`, but there is no host command provider/executor contract yet.
- Upstream keybind docs define `ctrl+x` as leader, `ctrl+p` as command list, `tab` and `shift+tab` as agent cycle, `escape` as session interrupt, `return` as input submit, and `shift+return`/`ctrl+return`/`alt+return`/`ctrl+j` as input newline.
- Upstream keybind docs also define child-session navigation defaults such as first child, cycle child, reverse cycle child, and parent navigation.
- Upstream app/session command code includes session commands for undo, redo, compact, fork, share, unshare, model, agent, and related shell/app commands, but many are shell-level or policy-level concerns rather than reusable control behaviors.
- Upstream server routes include children, fork, share, unshare, summarize, revert, and unrevert endpoints; the current OpenCodeAvalonia runtime does not expose most of these routes yet.
- Current OpenCodeAvalonia compaction handling is marker-only and normalizes `compaction` parts without archived-range recall.
- Current runtime parsing maps upstream `subtask` parts to plain text and preserves task tool metadata only as generic tool details.
- Current sample host embeds one `OpenCodeControl`, starts the built-in black-box runtime path, logs control events, and does not yet demonstrate real child-session navigation.

## User Decisions Captured
- Roadmap scope is reusable control plus sample-host proof points, not a full release/packaging roadmap.
- Top priorities are composer hardening, host slash command design, child-session visibility/navigation, and compaction recall.
- Host-provided slash commands are design-only in the first implementation phase.
- Child sessions and subagents should surface as host navigation requests, not control-owned tabs.
- The sample host should prove real navigation rather than only logging navigation requests.
- Keyboard behavior should use upstream parity as the reference, resolved through contextual parity when upstream shortcuts conflict with normal desktop editing or host shell behavior.
- Validation bar is `dotnet build OpenCodeAvalonia.sln` and `dotnet test OpenCodeAvalonia.sln` with focused tests for changed behavior.
- If current upstream APIs are insufficient for compaction recall, the roadmap should include a generic upstream/server seam rather than staying marker-only.

## Boundary Guardrails
- Keep `OpenCodeControl` a single-session reusable operator surface.
- Do not turn the control into a full ADE shell, multi-session tab system, file tree, terminal, editor, browser, or viewer.
- Keep runtime commands, shell commands, compaction, fork/share/revert operations, and tool execution runtime-owned unless a later contract explicitly says otherwise.
- Keep host-owned navigation as host-owned. The control can raise a normalized navigation request, but it must not own routing doctrine.
- Keep host slash command execution out of the first implementation phase; design the seam but do not ship a public executor until a later explicit implementation pass.
- Keep sample-host real navigation demonstrative and replaceable. It can prove how a host routes around the control, but it must not become product architecture authority.
- Any upstream OpenCode source change must be generic, platform-neutral, and handled through this repo's upstream two-workspace policy.

## Non-Goals
- No embedded terminal for `!` commands.
- No embedded editor, browser, file tree, or general file viewer.
- No upstream app/TUI shell fork.
- No host-side tool override/control mediation.
- No command-file, MCP, skill, custom-tool, provider-auth, or organization-policy configuration UI.
- No full global command palette in the first implementation phase.
- No release packaging, CI, sidecar signing, `dotnet pack`, or package metadata work in this plan.
- No hardening of the advanced host-provided `Session` path beyond what is needed for normalized contracts and tests in the selected work packages.

## Work Package 1: Composer Hardening
Status: first implementation slice.

Scope:
- Add explicit selected-suggestion state instead of always applying the first suggestion.
- Implement contextual upstream-parity keyboard behavior for suggestion popovers: Up/Down or equivalent navigation while suggestions are open, Tab/Enter to apply the selected suggestion when appropriate, Escape and `ctrl+g` to close a popover before escalating to run cancellation behavior.
- Preserve current Enter-submit behavior when no suggestion selection should be applied.
- Preserve Shift+Enter and Control+Enter newline behavior, and include Alt+Enter or Ctrl+J if supported safely by Avalonia input events.
- Render command metadata in suggestions where useful: source, description, hints, agent/model override, and subtask indicator.
- Add file-mention loading, empty, stale-result, and error states without blocking the composer.
- Add automation names and focused accessibility affordances for agent picker, suggestion rows, command rows, file mention rows, shell mode row, and selected-suggestion state.
- Keep all suggestion behavior capability-gated and feature-toggle-gated.

Validation:
- Control tests for selected suggestion navigation and application.
- Control tests for contextual upstream-parity key handling.
- Control tests for slash command metadata display and exact runtime invocation payloads.
- Control tests for file mention loading/empty/error behavior using fake sessions.
- Control tests for accessibility names on major composer affordances.

Stop conditions:
- Stop and re-ask if a keybinding would require overriding normal text editing outside a relevant control context.
- Stop and split the work if command-palette scope starts pulling in host shell navigation or provider/MCP/configuration UI.

## Work Package 2: Host Slash Command Design
Status: design-only in first implementation phase.

Scope:
- Write the normalized future contract shape for host-provided command discovery and execution.
- Define source separation between runtime commands, MCP commands, skill commands, control built-ins, and host commands.
- Define collision behavior. The recommended direction is source-qualified suggestions and selected-suggestion execution, while raw `/name` submit remains runtime-only until host execution is implemented.
- Define command argument payload shape, disabled state, description, hints, keybind display, policy metadata, and failure reporting.
- Define how a future host command result would appear in the transcript or status without pretending it is a runtime-owned OpenCode command.
- Do not implement a public host command provider/executor API in this phase.

Validation:
- Docs review only for this work package in phase one.
- If a later phase implements it, add core contract tests and controls tests proving host commands do not call runtime `/session/{id}/command`.

Stop conditions:
- Stop if the design requires host-side tool override/control mediation.
- Stop if the design requires a full shell-wide command palette rather than composer-local `/` behavior.

## Work Package 3: Child-Session Navigation Requests
Status: implementation slice after composer hardening.

Scope:
- Add normalized child/session reference types that can carry session id, parent session id, title, description, agent, model, source message id, source tool call id, and navigation direction.
- Add a host-facing control event for session navigation requests. The control raises this event from child-session affordances; it does not switch sessions by itself.
- Normalize upstream child-session data from `/session/{id}/children` and task tool metadata where available.
- Improve runtime parsing for upstream `subtask` parts and `task` tool metadata so child-session references are not flattened into plain text.
- Add a runtime attach/open-existing-session path, likely as an optional `OpenCodeRuntimeConfiguration` session-id field, so a host can reset the single-session control and reopen an existing child or parent session through the built-in runtime path.
- Keep navigation host-owned. The reusable control remains one active session per instance.

Sample-host proof:
- Implement real sample navigation by handling the control's session navigation event in `samples/OpenCodeAvalonia.SampleHost`.
- The sample should reset/reconfigure/restart the single embedded control against the target existing session id rather than adding product-level tabs to the control.
- The sample may show minimal host-owned navigation chrome such as parent/child/back controls if needed to make the smoke path testable.
- The sample must continue to look like a debug/reference container, not a canonical ADE shell.

Validation:
- Core tests for new navigation request/reference models.
- Runtime tests for parsing child-session references and loading children from fake upstream route payloads.
- Runtime tests for opening an existing session id without creating a new session.
- Controls tests for child-session affordance visibility and event payloads.
- Sample-host tests for real host-owned navigation behavior without live credentials.

Stop conditions:
- Stop and re-ask if real sample navigation requires control-owned tabs or app-level routing doctrine.
- Stop if the runtime cannot safely attach to an existing session id from the built-in sidecar path without broad runtime lifecycle changes.

## Work Package 4: Compaction Recall With Upstream Seam
Status: implementation slice after child-session navigation design is stable, because it may require upstream source work.

Definition:
- Compaction recall means reopening the earlier transcript turns hidden or pruned after OpenCode compacted conversation history.
- It is not the same as manually triggering compaction.
- It is read-only transcript inspection unless a later decision explicitly makes recalled content part of active model context again.

Scope:
- Preserve more upstream compaction metadata in normalized contracts, including at least marker identity and `tail_start_id` when upstream provides it.
- Add a capability such as compaction recall support only when a runtime can actually retrieve archived ranges.
- Add a normalized runtime/session method for retrieving a compacted range by marker or range reference.
- Add a control affordance such as `Show compacted range` on compaction markers only when the capability is present.
- Render recalled ranges as read-only transcript/history inspection inside the control, preserving bottom-follow and viewport anchoring rules.
- If current upstream routes cannot retrieve archived ranges, add a small generic upstream server seam rather than faking recall from current visible messages.
- Follow `docs/decisions/2026-04-24-upstream-opencode-update-workspace-policy.md` for any upstream source edit and parent repo gitlink commit.

Validation:
- Upstream tests or route-level smoke for the generic archived-range seam if upstream source changes are required.
- Runtime tests for archived-range fetch and unsupported-capability fallback.
- Core serialization tests for compaction marker/range references.
- Controls tests for recall affordance visibility, loading, success, failure, and scroll stability.
- Standard `dotnet build` and `dotnet test` for this repo.

Stop conditions:
- Stop if the only implementation path requires broad upstream rewrites or Avalonia-specific upstream logic.
- Stop if recall would imply exact restoration of active runtime context rather than read-only transcript inspection.
- Stop if the sidecar version cannot be made reachable/fetchable through the normal upstream update policy.

## Work Package 5: Runtime-Backed Control Actions
Status: later implementation slice after composer hardening and navigation are stable.

Scope:
- Consider compact, undo/redo, fork, share, and unshare only where upstream/runtime capabilities exist.
- Keep share/unshare behind runtime capability and host policy display because it can expose data externally.
- Treat fork as a runtime action that returns a session reference and then raises or feeds the same host-owned navigation path.
- Treat undo/redo as runtime-owned revert/unrevert and preserve transcript reconciliation after execution.
- Keep model and agent actions aligned with existing provider/model/agent selectors.

Validation:
- Runtime tests for summarize/revert/unrevert/fork/share/unshare route payloads before any control UI is added.
- Controls tests for capability-gated action visibility and event/error behavior.
- Sample-host tests only for behaviors chosen as demonstrative sample proof.

Stop conditions:
- Stop if an action is policy-sensitive and no host policy hook or clear runtime capability exists.
- Stop if an action belongs to a shell-level file tree, terminal panel, command manager, or multi-tab router.

## Docs And Contract Updates Required During Implementation
- Update `docs/architecture/current-state.md` whenever a work package lands.
- Update `docs/reference/control-contract.md` for any public method, event, capability, model, lifecycle, or snapshot change.
- Update `docs/architecture/product-boundary.md` if a sample-host navigation behavior could be mistaken for product shell authority.
- Update `docs/architecture/upstream-opencode-investigation.md` if upstream seam research changes the known route or UI findings.
- Add a decision note under `docs/decisions/` before making host commands public or before adding a new upstream compaction recall seam.

## Checklist
- [x] status: completed | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Controls`, `tests/OpenCodeAvalonia.Controls.Tests` | deliverable: composer hardening with contextual upstream-parity keys, selected suggestions, metadata display, file-search states, and accessibility hooks | verification: controls tests plus `dotnet build OpenCodeAvalonia.sln` and `dotnet test OpenCodeAvalonia.sln` | blocker: none | done-when: existing `/`, `@`, and `!` behavior is harder to misfire and fully covered by focused tests
- [x] status: completed | owner: implementation agent | file scope: docs/reference/plans | deliverable: host slash command provider/executor design only | verification: docs review | blocker: implementation intentionally deferred | done-when: future host command work has a source-separated contract and collision policy without shipping execution APIs
- [x] status: completed | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Runtime`, `src/OpenCodeAvalonia.Controls`, `samples/OpenCodeAvalonia.SampleHost`, tests | deliverable: normalized child-session navigation requests and sample-host real navigation around one embedded control | verification: core/runtime/control/sample-host tests plus full build/test | blocker: none | done-when: host-owned sample navigation works without adding control-owned tabs
- [x] status: completed | owner: upstream/runtime implementation agent | file scope: `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Runtime`, `src/OpenCodeAvalonia.Controls`, tests, docs | deliverable: generic compaction recall seam plus normalized read-only recall UI | verification: runtime/control/core tests plus full repo build/test | blocker: no upstream source edit was required in this pass; the route-shaped seam remains capability-gated until a sidecar exposes archived ranges | done-when: compaction markers can recall archived transcript ranges when capability is present
- [x] status: completed | owner: implementation agent | file scope: runtime/control/sample/docs | deliverable: optional runtime-backed actions for compact, undo/redo, fork, share, and unshare after policy/capability gates are proven | verification: targeted route/control/sample tests plus full build/test | blocker: share/unshare remain host-policy-sensitive display concerns | done-when: selected actions are capability-gated, host-policy-aware, and do not become shell doctrine

## Validation Target
```text
dotnet build OpenCodeAvalonia.sln
dotnet test OpenCodeAvalonia.sln
```

## Planning-Pass Validation
- `dotnet test OpenCodeAvalonia.sln` passed: Core `6`, Runtime `37`, Controls `78`, SampleHost `6`.
- `dotnet build OpenCodeAvalonia.sln` initially collided with the concurrent test run on generated `obj` output, then passed on a standalone rerun with `0` warnings and `0` errors.

## Implementation Validation
- `dotnet build OpenCodeAvalonia.sln` passed with `0` warnings and `0` errors after implementation.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj` passed: Controls `83`.
- Full `dotnet test OpenCodeAvalonia.sln` initially found one composer shell-submit regression after selected-suggestion handling; the shell-mode informational suggestion was then excluded from keyboard application so Enter submits `!` commands again.
- Final `dotnet test OpenCodeAvalonia.sln` passed: Core `7`, Runtime `40`, Controls `83`, SampleHost `6`.

## Implementation Dispatch Notes
- Start with Work Package 1 unless the user explicitly reprioritizes.
- Keep host command work design-only during the first phase.
- Implement child navigation as host-owned requests plus sample-host routing, not as control-owned tabs.
- Treat compaction recall as requiring an upstream seam if existing server routes cannot retrieve archived transcript ranges.
- Commit each implementation slice to its own task branch/worktree under the current worktree-first policy.
