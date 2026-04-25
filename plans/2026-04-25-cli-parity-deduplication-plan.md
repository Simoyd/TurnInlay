# 2026-04-25 CLI Parity Deduplication Plan

## Goal
Review OpenCodeAvalonia's current OpenCode CLI/client parity posture and define a durable plan that minimizes duplicated feature logic while preserving the control-first Avalonia product boundary.

The main answer is clear: OpenCodeAvalonia should ride on OpenCode's server, SDK-shaped route contracts, event stream, command registry, agent registry, session lifecycle, provider/model registry, permissions/questions, and tool/message parts. Upstream CLI/TUI/app code should be treated as a behavior reference only unless a small generic upstream seam can expose the behavior through the runtime layer.

## Source Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/reference/control-contract.md`
- `docs/architecture/upstream-opencode-investigation.md`
- `plans/2026-04-24-composer-runtime-command-seam-plan.md`
- `plans/2026-04-25-power-user-control-roadmap-plan.md`
- `plans/2026-04-25-slash-runtime-action-parity-plan.md`
- Lazy new-session lifecycle parity review against upstream app/TUI first-submit behavior
- Current `OpenCodeAvalonia.Core` and `OpenCodeAvalonia.Runtime` source
- Local upstream submodule at `upstream/opencode`, initialized at pinned commit `eb7555d3c62a3b3cb61fc87bc124ee7309e9aaab`
- Three read-only subagent research tracks:
  - CLI feature inventory and current repo coverage
  - upstream seam strategy and minimal upstream-change opportunities
  - product-boundary architecture review

## Current Parity Baseline
- Runtime prompt submission already uses upstream `/session/{id}/prompt_async` with structured text, file, and agent prompt parts.
- Slash commands already discover upstream `/command` entries and execute them through `/session/{id}/command`.
- One-shot `!` shell commands already execute through upstream `/session/{id}/shell`, not through a host terminal emulator.
- Agent selection and `@agent` mentions already use upstream `/agent` metadata.
- `@file` search already uses upstream `/find/file`.
- Providers and models already use upstream provider data and connected-provider filtering.
- Permissions and questions already use upstream permission/question routes plus normalized control events/UI.
- Child sessions, fork/share/unshare/revert/unrevert/summarize-style actions already have normalized runtime-action contracts over upstream route families.
- Compaction recall is intentionally capability-gated behind a generic route-shaped seam instead of faking archived ranges from visible transcript state.
- Host slash commands remain design-only; host tool override/control mediation remains deferred.
- Current built-in `StartAsync()` eagerly creates a blank upstream session for new conversations, which diverges from upstream app/TUI behavior where the UI/runtime can be ready before a session exists and first submit creates the session. This is a parity gap, not just a display issue.

## Deep-Dive Findings

### Existing Upstream Features To Reuse

| Feature area | Upstream source of truth | OpenCodeAvalonia stance |
| --- | --- | --- |
| Session lifecycle | server routes, SSE events, and upstream app/TUI first-submit behavior | consume through `OpenCodeRuntimeSession`; split runtime-ready/no-session from active-session-created for new conversations instead of cloning CLI state machines |
| Prompt submission | `/session/{id}/prompt_async` | map normalized prompt parts directly to upstream-compatible payloads |
| Slash commands | `/command` plus `/session/{id}/command` | runtime commands execute through the runtime adapter only |
| Custom/MCP/skill commands | upstream command registry | display source-qualified runtime command metadata; do not implement a separate registry |
| Agents and subagents | `/agent` and upstream agent config | select/mention agents through normalized metadata; do not hardcode policy |
| File mentions/search | `/find/file` | use only for composer mention search; no product file tree |
| Shell bang commands | `/session/{id}/shell` | one-shot runtime-owned shell execution only; no embedded terminal |
| Provider/model data | provider routes | consume upstream connected/default provider model shape; no provider-auth UI in control |
| Permissions/questions | permission/question routes and events | host-policy decisions remain host-owned; control renders/bridges pending requests |
| Tool execution/results | upstream tools and message parts | render visibility from normalized message/tool parts; no host-side tool execution clone |
| Child/fork/share/revert/summarize | upstream session routes | expose capability-gated normalized actions and host navigation requests |
| Markdown/reasoning/compaction semantics | upstream message parts | render native Avalonia surfaces from normalized parts; do not port React/Solid UI code |

### Duplication Risks
- Rebuilding upstream command loading, custom command parsing, MCP prompt discovery, skill discovery, or agent policy in .NET.
- Porting upstream `packages/app` or TUI command-palette code into `OpenCodeAvalonia.Controls`.
- Duplicating prompt composer parsing from upstream `build-request-parts.ts` beyond the minimal temporary normalization needed to emit upstream prompt parts.
- Hardcoding tool display summaries for every upstream built-in tool and future MCP/custom tool.
- Creating a product file tree, terminal, diff viewer, editor, or browser to match upstream app/TUI surfaces.
- Implementing global upstream keybindings or leader-key behavior as control-wide shell doctrine.
- Recreating session tabs, routers, or multi-session shell behavior inside the reusable control.
- Faking compaction recall, undo/redo cursor behavior, or child-session state from incomplete transcript data.
- Treating the sample host as the place to implement reusable command, runtime, or tool policy logic.
- Papering over eager blank-session creation with custom enablement rules for `/share`, `/fork`, `/compact`, `/undo`, `/redo`, or `/unshare` instead of aligning the lifecycle with upstream's pre-session and active-session states.

## Reuse Rules
1. Start every parity slice by identifying the upstream runtime route, event, SDK type, or config loader that owns the behavior.
2. If upstream already owns the behavior, OpenCodeAvalonia should add only a normalized contract plus route/event mapping, not a new local implementation of the behavior.
3. If upstream behavior exists only in UI-coupled app/TUI code, first look for a small platform-neutral upstream seam before porting logic.
4. If no upstream seam exists and the feature is not essential for the reusable single-session control, defer it instead of cloning it.
5. Keep `OpenCodeAvalonia.Core` contracts normalized and stable, but make every runtime-backed contract map cleanly to an upstream payload or event.
6. Keep shell-wide features host-owned or sample-only; do not promote them into the reusable control to achieve superficial CLI parity.
7. Treat upstream UI code as semantic evidence and test-oracle material, not as implementation material for Avalonia.

## Parity Intake Gate
Every future CLI/TUI parity slice must answer these questions before implementation:

1. What user behavior is being matched?
2. Is the behavior runtime-owned, control-owned, host-owned, or sample-only?
3. Which upstream route, event, SDK type, config loader, or command registry is the source of truth?
4. Which normalized OpenCodeAvalonia contract carries the behavior?
5. Which capability and feature toggle gates the UI?
6. Does the behavior require an active upstream session, or should it be available in the pre-session runtime-ready state?
7. What app/TUI code must not be copied?
8. If upstream has no route-shaped seam, is a minimal generic upstream seam justified?
9. Which tests prove the implementation delegates rather than duplicates?

Implementation should stop if the answer is effectively "copy the upstream TUI/app implementation and port it."

## Minimal Upstream Seam Candidates

These are the seam candidates that could dramatically reduce duplication while staying generic and useful beyond Avalonia.

| Priority | Candidate | Why it matters | Shape |
| --- | --- | --- | --- |
| 1 | Composer draft-to-parts seam | Avoids cloning `build-request-parts.ts` file/image/context/mention semantics | `POST /compose/parts` or `POST /session/{id}/compose` returning normalized prompt parts and optional optimistic display parts |
| 2 | Command resolution preview | Avoids cloning command template, placeholder, subtask, agent/model override, and validation semantics | `POST /command/{name}/resolve` with args/session/model/agent/input parts and resolved request metadata |
| 3 | Session-scoped filtered events | Avoids per-client filtering/race handling over global `/event` streams | `/event?sessionID=...&types=...` preserving unfiltered behavior by default |
| 4 | Session control snapshot | Avoids startup/resume ordering duplication across session/messages/status/permissions/questions/capabilities | `GET /session/{id}/snapshot?messagesLimit=N` with coherent control-facing state |
| 5 | Pre-session runtime readiness | Avoids manufacturing blank sessions only to discover provider/model/agent/command/file-search readiness | runtime-scoped capability snapshot or clearly reusable initialization route that does not require a session id |
| 6 | Tool display descriptors | Avoids hardcoding friendly display text for every built-in/future tool | standard display fields on tool parts or `GET /tool/display` metadata |
| 7 | Compacted range retrieval | Avoids fake recall from visible transcript state | read-only archived range route, aligned with current route-shaped `compacted_range` contract |
| 8 | Permission/question policy declaration | Avoids cloning CLI run-mode assumptions for embedded hosts | small runtime capability/policy declaration that says the host will mediate requests |
| 9 | Model variant metadata contract | Avoids re-deriving UI-ready variant/default semantics from provider data | provider/model route fields or a dedicated neutral capability shape |

## Work Packages

### Work Package 1: Make Parity Intake Mandatory
Status: completed in the implementation pass.

Scope:
- Add a short parity-intake section to every new plan that claims OpenCode CLI/TUI parity.
- Require an upstream route/event/source-of-truth reference.
- Require an explicit "not copied" note for any upstream app/TUI behavior used as reference.

Done when:
- Future parity work cannot start from a porting mindset without a visible stop condition.

### Work Package 2: Audit Existing Composer Duplication
Status: completed in the implementation pass.

Scope:
- Compare current .NET prompt part creation and composer parsing against upstream `build-request-parts.ts` at the pinned sidecar commit.
- Separate intentional Avalonia UI state from upstream-owned prompt semantics.
- Document any temporary duplicated semantics and the upstream compose seam that would replace them.

Done when:
- The repo knows exactly which composer semantics are duplicated locally and which are merely UI presentation.

### Work Package 3: Command Resolution Seam Proposal
Status: completed as a generic seam proposal; no upstream source edit was required.

Scope:
- Inspect upstream command execution internals for template resolution, placeholder handling, subtask behavior, model/agent override behavior, and command source metadata.
- Draft a generic command-resolution endpoint or SDK helper.
- Do not implement Avalonia-specific upstream code.

Done when:
- Rich command UI can preview and validate commands without reimplementing upstream command execution semantics.

### Work Package 4: Lazy New-Session Lifecycle Parity
Status: completed in the implementation pass.

Scope:
- Split built-in startup for new conversations into runtime/control initialization and active upstream session creation.
- Preserve eager binding for `ExistingSessionId` attach/resume and any future explicit host request for eager session creation.
- Keep `ActiveSessionId` null for a new conversation until first prompt, one-shot shell command, or runtime slash command that creates or requires a session has created the upstream session.
- On first submit, create the upstream session through the runtime adapter and immediately dispatch the prompt, command, or shell request through the existing upstream route-backed path.
- Hide or disable session-only control built-ins such as `/share`, `/unshare`, `/compact`, `/undo`, `/redo`, and `/fork` while no active session exists; add message-count gates where upstream behavior requires prior user messages.
- Update sample host wording so `Start` means runtime/control initialization, not blank session creation.
- Keep pre-session capabilities limited to runtime-scope data such as providers, models, agents, command metadata, and file search; do not invent fake session state.

Done when:
- New-session startup can reach a runtime-ready/no-session state, first submit lazily creates and binds the upstream session, attach/resume remains eager, and session-only actions cannot appear merely because the control was initialized.

### Work Package 5: Event And Snapshot Lifecycle Reduction
Status: completed as an evaluation/proposal; local route/event fallback remains until upstream exposes a generic seam.

Scope:
- Evaluate current runtime startup/resume reconciliation code against upstream event and route capabilities.
- Propose filtered session events and a coherent session snapshot route if they materially reduce adapter state-machine duplication.
- Keep local fallback behavior for older sidecars minimal and capability-gated.

Done when:
- Single-session controls can initialize/reconnect with less custom ordering logic and fewer race-prone refresh paths.

### Work Package 6: Tool Display Metadata
Status: completed as an inventory/proposal; generic upstream display descriptors remain a future seam candidate.

Scope:
- Inventory any current local tool-specific display formatting.
- Compare against upstream CLI/app tool summary code.
- Prefer upstream display metadata over local per-tool formatting.

Done when:
- New upstream tools can appear with reasonable display text without Avalonia updates for each tool.

### Work Package 7: Keep Sample Host Non-Authoritative
Status: completed for this pass and remains ongoing governance.

Scope:
- Reject reusable runtime, command, or policy logic in `samples/`.
- Keep sample host navigation and external opens visibly host-owned and replaceable.
- Add tests that the sample delegates to control/runtime APIs rather than duplicating transcript/run-loop behavior.

Done when:
- Sample-host parity proof points remain teaching material, not hidden product architecture.

## Implementation Closure Notes

### Parity intake governance
- `AGENTS.md` now makes the parity-intake gate mandatory for any future OpenCode CLI/TUI parity plan before implementation.
- The gate points future work back to this plan's route-first questions instead of letting a dispatch prompt or ad hoc checklist become a second source of truth.

### Composer duplication audit
- Current `.NET` prompt-part creation is limited to serializing normalized `OpenCodePromptTextPart`, `OpenCodePromptFilePart`, and `OpenCodePromptAgentMentionPart` into upstream-compatible `text`, `file`, and `agent` prompt parts.
- Intentional Avalonia-owned UI state includes draft text, chip presentation, selected suggestion state, paste/picker/drag attachment capture, and non-blocking file-search suggestion state.
- Temporary duplicated upstream-owned semantics are file mention token splitting, basic file URL construction, attachment/file source metadata shaping, and agent mention source ranges. The richer upstream `build-request-parts.ts` behavior for context/comment notes, file selections, optimistic parts, and exact encoding remains a candidate for a future generic compose seam such as `POST /compose/parts` or a server/SDK helper.
- No upstream app/TUI/Solid/React prompt-input code was ported into product code.

### Command resolution proposal
- The current implementation intentionally does not duplicate upstream command template expansion, placeholder binding, MCP prompt rendering, skill loading, subtask execution, or model/agent override resolution.
- A future generic endpoint or SDK helper should accept command identity, raw arguments, session/workspace context, selected model/agent/variant, and current prompt/file parts, then return resolved request metadata, disabled/validation state, and preview text without executing.
- Until that seam exists, rich command preview should remain limited to upstream `/command` metadata and selected command execution through `/session/{id}/command`.

### Lazy lifecycle implementation
- New built-in conversations now initialize to runtime-ready/no-session by default; `OpenCodeRuntimeConfiguration.CreateSessionOnStart` is the explicit eager-session opt-in.
- First prompt submission, runtime slash command execution, or one-shot shell command execution creates the upstream session on demand, then dispatches through the existing upstream route-backed path.
- `ExistingSessionId`, autosave restore, and explicit eager startup remain active-session paths.
- Session-only built-ins are scoped to active sessions, and compact/undo/fork plus redo/unshare carry disabled reasons when upstream message/revert/share prerequisites are missing.

### Event and snapshot seam evaluation
- Current runtime startup/reconnect still uses global `/event` plus client-side `sessionID` filtering and `RefreshAllAsync` reconciliation over session info, messages, status, permissions, and questions.
- A future upstream `GET /session/{id}/snapshot?messagesLimit=N` would reduce client-side route ordering, refresh races, autosave/import setup, and reconnect duplication, but was not required for the lazy lifecycle slice.
- A future filtered event route such as `/event?sessionID=...&types=...` would reduce duplicate per-client filtering while preserving the existing global event stream as fallback.

### Tool display metadata inventory
- Current runtime parsing primarily consumes upstream tool part fields: `state.title`, `state.output`, `state.error`, metadata/time/details, and input/argument shapes.
- The main local tool-specific display logic is the derived `apply_patch` progress summary in the control. It remains visibility-only and should be replaced by generic upstream tool display descriptors if upstream exposes them.
- No host tool override/control mediation or sample-owned tool policy was added.

### Sample-host boundary check
- The sample host still delegates runtime/session behavior to the control/runtime APIs and owns only debug-container wiring, external-open delegation, opt-in pending-request host dialogs, and host-owned existing-session navigation.
- Sample Start wording now says runtime/control initialization rather than blank session creation, preserving the sample as teaching glue instead of reusable lifecycle authority.

## Blockers And Stop Conditions
- Stop if a feature requires porting upstream `packages/app`, TUI, or desktop shell command code into `src/`.
- Stop if parity requires embedded terminal, file tree, editor, browser, or diff viewer surfaces in the reusable control.
- Stop if host commands become a public executor without a separate decision record and tests proving source-separated dispatch.
- Stop if host tool override/control mediation appears through sample code or slash-command work.
- Stop if compaction recall or undo/redo parity would fake runtime truth from incomplete transcript state.
- Stop if lazy new-session parity is implemented by creating hidden blank sessions at startup and only suppressing UI, because that preserves the lifecycle mismatch and keeps `/share`-style corner cases alive.
- Stop if an upstream change would be Avalonia-specific or require broad upstream refactors instead of a small generic route/SDK seam.

## Validation Expectations
Planning-only validation:
- Source/docs inspection
- Three subagent research lanes
- `dotnet test OpenCodeAvalonia.sln` passed: Core `7`, Runtime `40`, Controls `84`, SampleHost `6`.
- `dotnet build OpenCodeAvalonia.sln` initially failed while running concurrently with tests because generated `obj/bin` files were locked by a .NET test host; standalone rerun passed with `0` warnings and `0` errors.

Future implementation validation:
- Core contract tests for new normalized models, command-source metadata, capability flags, disabled/policy metadata, and serialization.
- Runtime tests proving exact route/payload mapping and unsupported-capability fallback.
- Runtime tests proving command, shell, and control built-in dispatch paths stay separate.
- Runtime/control tests proving new-session startup has no active session id, first submit creates and binds a session, attach/resume remains eager, and session-only actions are unavailable before session creation.
- Control tests for capability-gated visibility, feature-toggle hiding, command collisions, selected-suggestion execution, and contextual key handling.
- Negative tests proving `!` does not create terminal UI and child/fork actions raise host navigation requests rather than switching sessions internally.
- Sample-host tests proving delegation instead of duplicated shell/runtime behavior.

Implementation validation completed in this pass:
- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj` passed: Runtime `44`.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj` passed: Controls `85`.
- `dotnet test tests\OpenCodeAvalonia.SampleHost.Tests\OpenCodeAvalonia.SampleHost.Tests.csproj` initially collided with the parallel controls test build on generated `obj` output, then passed standalone: SampleHost `6`.
- `dotnet test tests\OpenCodeAvalonia.Core.Tests\OpenCodeAvalonia.Core.Tests.csproj` passed: Core `7`.
- `dotnet build OpenCodeAvalonia.sln` passed with `0` warnings and `0` errors.
- `dotnet test OpenCodeAvalonia.sln` passed: Core `7`, Runtime `44`, Controls `85`, SampleHost `6`.

## Checklist
- [x] status: completed | owner: coordinating agent | file scope: repo docs/source/upstream inspection | deliverable: create isolated task worktree and initialize upstream submodule for local inspection | verification: worktree on `ai/cli-parity-dedup-plan`; upstream submodule checked out at pinned commit | blocker: none | done-when: research is isolated from protected root checkout
- [x] status: completed | owner: subagent 1 | file scope: docs/source/upstream source | deliverable: CLI feature inventory and current coverage comparison | verification: read-only report returned | blocker: none | done-when: existing upstream features and duplication risks are enumerated
- [x] status: completed | owner: subagent 2 | file scope: upstream source | deliverable: reusable seam and minimal upstream-change strategy | verification: read-only report returned | blocker: none | done-when: seam roadmap ranks duplication-reduction opportunities
- [x] status: completed | owner: subagent 3 | file scope: docs/plans/contracts | deliverable: product-boundary parity governance review | verification: read-only report returned | blocker: none | done-when: ownership rules, validation, and red flags are captured
- [x] status: completed | owner: coordinating agent | file scope: `plans`, `docs/architecture` | deliverable: durable CLI parity deduplication plan and docs alignment | verification: docs review | blocker: none | done-when: future parity work has a structured anti-duplication gate
- [x] status: completed | owner: coordinating agent | file scope: `plans` | deliverable: add explicit lazy new-session lifecycle parity work package | verification: plan review | blocker: none | done-when: future lifecycle parity work targets the upstream pre-session/first-submit model instead of blank-session UI suppression
- [x] status: completed | owner: implementation agent | file scope: `AGENTS.md`, `plans`, `docs/architecture`, `docs/reference` | deliverable: execute parity-intake governance, composer duplication audit, command-resolution proposal, event/snapshot proposal, tool display inventory, and sample-boundary closure | verification: source/upstream inspection plus docs review | blocker: no upstream source edit required | done-when: all non-code work packages have durable closure notes rather than chat-only findings
- [x] status: completed | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Runtime`, `src/OpenCodeAvalonia.Controls`, `samples/OpenCodeAvalonia.SampleHost`, tests | deliverable: lazy new-session lifecycle parity with explicit eager-session opt-in and active-session-gated runtime actions | verification: focused runtime/control/sample tests | blocker: none | done-when: new conversation startup has no active session id, first prompt/command/shell lazily creates one, and sample wording matches runtime/control initialization
