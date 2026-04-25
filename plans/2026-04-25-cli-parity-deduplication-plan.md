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

## Deep-Dive Findings

### Existing Upstream Features To Reuse

| Feature area | Upstream source of truth | OpenCodeAvalonia stance |
| --- | --- | --- |
| Session lifecycle | server routes and SSE events | consume through `OpenCodeRuntimeSession`; do not clone CLI state machines |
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
6. What app/TUI code must not be copied?
7. If upstream has no route-shaped seam, is a minimal generic upstream seam justified?
8. Which tests prove the implementation delegates rather than duplicates?

Implementation should stop if the answer is effectively "copy the upstream TUI/app implementation and port it."

## Minimal Upstream Seam Candidates

These are the seam candidates that could dramatically reduce duplication while staying generic and useful beyond Avalonia.

| Priority | Candidate | Why it matters | Shape |
| --- | --- | --- | --- |
| 1 | Composer draft-to-parts seam | Avoids cloning `build-request-parts.ts` file/image/context/mention semantics | `POST /compose/parts` or `POST /session/{id}/compose` returning normalized prompt parts and optional optimistic display parts |
| 2 | Command resolution preview | Avoids cloning command template, placeholder, subtask, agent/model override, and validation semantics | `POST /command/{name}/resolve` with args/session/model/agent/input parts and resolved request metadata |
| 3 | Session-scoped filtered events | Avoids per-client filtering/race handling over global `/event` streams | `/event?sessionID=...&types=...` preserving unfiltered behavior by default |
| 4 | Session control snapshot | Avoids startup/resume ordering duplication across session/messages/status/permissions/questions/capabilities | `GET /session/{id}/snapshot?messagesLimit=N` with coherent control-facing state |
| 5 | Tool display descriptors | Avoids hardcoding friendly display text for every built-in/future tool | standard display fields on tool parts or `GET /tool/display` metadata |
| 6 | Compacted range retrieval | Avoids fake recall from visible transcript state | read-only archived range route, aligned with current route-shaped `compacted_range` contract |
| 7 | Permission/question policy declaration | Avoids cloning CLI run-mode assumptions for embedded hosts | small runtime capability/policy declaration that says the host will mediate requests |
| 8 | Model variant metadata contract | Avoids re-deriving UI-ready variant/default semantics from provider data | provider/model route fields or a dedicated neutral capability shape |

## Work Packages

### Work Package 1: Make Parity Intake Mandatory
Status: planning complete; next implementation should update the relevant active parity plan before code.

Scope:
- Add a short parity-intake section to every new plan that claims OpenCode CLI/TUI parity.
- Require an upstream route/event/source-of-truth reference.
- Require an explicit "not copied" note for any upstream app/TUI behavior used as reference.

Done when:
- Future parity work cannot start from a porting mindset without a visible stop condition.

### Work Package 2: Audit Existing Composer Duplication
Status: recommended next code-review/research slice.

Scope:
- Compare current .NET prompt part creation and composer parsing against upstream `build-request-parts.ts` at the pinned sidecar commit.
- Separate intentional Avalonia UI state from upstream-owned prompt semantics.
- Document any temporary duplicated semantics and the upstream compose seam that would replace them.

Done when:
- The repo knows exactly which composer semantics are duplicated locally and which are merely UI presentation.

### Work Package 3: Command Resolution Seam Proposal
Status: candidate upstream seam.

Scope:
- Inspect upstream command execution internals for template resolution, placeholder handling, subtask behavior, model/agent override behavior, and command source metadata.
- Draft a generic command-resolution endpoint or SDK helper.
- Do not implement Avalonia-specific upstream code.

Done when:
- Rich command UI can preview and validate commands without reimplementing upstream command execution semantics.

### Work Package 4: Event And Snapshot Lifecycle Reduction
Status: candidate upstream seam.

Scope:
- Evaluate current runtime startup/resume reconciliation code against upstream event and route capabilities.
- Propose filtered session events and a coherent session snapshot route if they materially reduce adapter state-machine duplication.
- Keep local fallback behavior for older sidecars minimal and capability-gated.

Done when:
- Single-session controls can initialize/reconnect with less custom ordering logic and fewer race-prone refresh paths.

### Work Package 5: Tool Display Metadata
Status: candidate after transcript MVP/stability work.

Scope:
- Inventory any current local tool-specific display formatting.
- Compare against upstream CLI/app tool summary code.
- Prefer upstream display metadata over local per-tool formatting.

Done when:
- New upstream tools can appear with reasonable display text without Avalonia updates for each tool.

### Work Package 6: Keep Sample Host Non-Authoritative
Status: ongoing governance.

Scope:
- Reject reusable runtime, command, or policy logic in `samples/`.
- Keep sample host navigation and external opens visibly host-owned and replaceable.
- Add tests that the sample delegates to control/runtime APIs rather than duplicating transcript/run-loop behavior.

Done when:
- Sample-host parity proof points remain teaching material, not hidden product architecture.

## Blockers And Stop Conditions
- Stop if a feature requires porting upstream `packages/app`, TUI, or desktop shell command code into `src/`.
- Stop if parity requires embedded terminal, file tree, editor, browser, or diff viewer surfaces in the reusable control.
- Stop if host commands become a public executor without a separate decision record and tests proving source-separated dispatch.
- Stop if host tool override/control mediation appears through sample code or slash-command work.
- Stop if compaction recall or undo/redo parity would fake runtime truth from incomplete transcript state.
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
- Control tests for capability-gated visibility, feature-toggle hiding, command collisions, selected-suggestion execution, and contextual key handling.
- Negative tests proving `!` does not create terminal UI and child/fork actions raise host navigation requests rather than switching sessions internally.
- Sample-host tests proving delegation instead of duplicated shell/runtime behavior.

## Checklist
- [x] status: completed | owner: coordinating agent | file scope: repo docs/source/upstream inspection | deliverable: create isolated task worktree and initialize upstream submodule for local inspection | verification: worktree on `ai/cli-parity-dedup-plan`; upstream submodule checked out at pinned commit | blocker: none | done-when: research is isolated from protected root checkout
- [x] status: completed | owner: subagent 1 | file scope: docs/source/upstream source | deliverable: CLI feature inventory and current coverage comparison | verification: read-only report returned | blocker: none | done-when: existing upstream features and duplication risks are enumerated
- [x] status: completed | owner: subagent 2 | file scope: upstream source | deliverable: reusable seam and minimal upstream-change strategy | verification: read-only report returned | blocker: none | done-when: seam roadmap ranks duplication-reduction opportunities
- [x] status: completed | owner: subagent 3 | file scope: docs/plans/contracts | deliverable: product-boundary parity governance review | verification: read-only report returned | blocker: none | done-when: ownership rules, validation, and red flags are captured
- [x] status: completed | owner: coordinating agent | file scope: `plans`, `docs/architecture` | deliverable: durable CLI parity deduplication plan and docs alignment | verification: docs review | blocker: none | done-when: future parity work has a structured anti-duplication gate
