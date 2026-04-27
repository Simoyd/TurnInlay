# Code Reduction, Deknot, And Deduplication Options Plan

Date: 2026-04-27

## Purpose
Create the current durable reduction plan after a fresh six-category audit, six focused xhigh deep dives, and a follow-up six-agent refresh after `origin/dev` landed the visible-context history path. The goal is not to polish around the edges. The goal is to remove duplicated local semantics, shrink bloated control/runtime code, and stop preserving compensating layers that only exist because runnable sidecar customization lagged behind source changes.

This plan prioritizes by expected product/codebase benefit, even when the most beneficial option is higher effort or requires upstream/runtime sidecar work first.

## Dispatch Evidence
- First broad xhigh audit identified six categories: staged-context sidecar intake, route-first upstream seam reduction, oversized control surface deknot, deterministic transcript collapse and real compaction proof, sample/release readiness, and deferred host-extensibility contracts.
- Six focused xhigh audits then deep-dived those categories from docs, plans, source, and tests in the task worktree.
- A later six-agent refresh ran after latest `origin/dev` was merged into this task branch. That refresh found the sample context-button path moved to visible conversation/history context through official packaged OpenCode `POST /session/{sessionID}/message` with `PromptInput.noReply = true`, so provider-only staged-context artifact intake is no longer a blocker for that sample/debug feature.
- `upstream/opencode` was not initialized in this audit worktree, so upstream source claims in this plan rely on checked-in docs/plans/gitlink truth and OpenCodeAvalonia source/tests unless a future work item explicitly initializes and inspects the submodule.

## Current Judgment
The largest reduction opportunity is to move duplicated runtime/client semantics into generic upstream/OpenCode sidecar seams and then delete local reconstruction logic. The biggest local-only cleanup is the control surface: `OpenCodeControl.axaml.cs`, `OpenCodeControlViewModel.cs`, and `OpenCodeControlTests.cs` have become the main knot from accumulated feature work.

Sidecar customization now appears viable enough that future reduction should stop assuming official-only routes. However, source gitlink support is still not the same as default runnable artifact support. Any reduction that depends on a new upstream route must include artifact intake, cache/provenance handling, capability gating, and live sidecar validation. Visible context is the exception that proved a better path: it now uses an official packaged route and should not be treated as blocked on fork-only `/context/history` or provider-only staged context.

## Highest-Benefit Reduction Options

### P1: Authoritative Runtime Turn, Work-Boundary, And Compaction Facts
Benefit: very high.

Why this matters:
- Current runtime/control code reconstructs prompt-to-output work spans and compaction-collapse facts from normalized message ids, `parentID`, `finish`, assistant summaries, synthetic text metadata, selected compaction metadata, and idle state.
- This is the most fragile semantic inference layer in the repo. It exists because OpenCodeAvalonia needs dense `Working` and `Compacted` projection but the runtime does not yet expose authoritative turn/collapse facts.

Evidence paths:
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`
- `docs/reference/control-contract.md`
- `plans/2026-04-26-compaction-collapse-summary-ui-plan.md`

Reduction target:
- Replace or greatly shrink local `BuildWorkBoundaries`, compaction-collapse reconstruction, parent/final-output probing, and control-side semantic consistency checks.
- Keep defensive validation and raw fallback, but stop making the Avalonia/runtime adapter infer the authoritative turn model from transcript shape.

Preferred seam:
- Add generic upstream/runtime `session.turn.started`, `session.turn.updated`, and `session.turn.completed` events plus a query route such as `GET /session/{id}/turns` or authoritative turn facts in a session snapshot.
- Facts should include stable turn id, prompt id, final output id, hidden/intermediate message ids, tool/message ranges, compaction marker id, summary id/text, continuation/replay ids, archived recall reference, completeness, and persistence identity.

Dispatch next:
- Design and implement the upstream/runtime turn-boundary route first, then delete local reconstruction behind a capability-gated fallback.

Validation:
- Fake-server runtime tests for complete, incomplete, compaction, replay, and route-missing cases.
- Control tests proving collapse only from authoritative facts.
- Live route-containing sidecar validation before claiming supported default behavior.

### P1: Session-Scoped Event Stream With Cursor Replay
Benefit: very high.

Why this matters:
- The runtime currently consumes a broad event stream, filters for the active session, applies message/part deltas, preserves longer streamed text across stale refreshes, and reconciles after reconnects.
- This is core correctness code, but much of it is compensating client logic that the sidecar could provide as a session-scoped stream with ordering and replay.

Evidence paths:
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`
- `docs/architecture/upstream-opencode-investigation.md`
- `plans/2026-04-25-cli-parity-deduplication-plan.md`

Reduction target:
- Shrink local event filtering, reconnect reconciliation, live part merge, stale delta preservation, and broad refresh fallback logic.

Preferred seam:
- Add `GET /session/{id}/event?cursor=...` or equivalent with ordered session-only events, stable event ids/cursors, reconnect replay, part sequence/version metadata, and an explicit state reconciliation route.

Dispatch next:
- Prototype the sidecar event route and update runtime tests before deleting fallback paths.

Validation:
- Fake-server reconnect tests with dropped connections, cursor replay, out-of-order stale snapshots, message/part delta ordering, and active-session isolation.
- Live sidecar event smoke after artifact intake.

### P1: Runtime Compose Resolver For Draft Text, Mentions, And Attachments
Benefit: high.

Why this matters:
- The control currently owns prompt-part construction for `@file`, agent mentions, attachments, file urls, MIME guesses, and draft parsing.
- These rules are upstream semantics, not Avalonia presentation semantics.

Evidence paths:
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `docs/architecture/upstream-opencode-investigation.md`
- `plans/2026-04-25-cli-parity-deduplication-plan.md`

Reduction target:
- Delete or quarantine `BuildComposerMentionParts`, token parsing, local file prompt-part construction, MIME guessing, and mention-specific prompt shaping once the runtime can resolve drafts.

Preferred seam:
- Add `POST /compose/resolve` or an SDK helper accepting draft text, attachments, caret/token context, workspace, and active-session metadata.
- Return normalized prompt parts, unresolved spans, diagnostics, display labels, and source-qualified mention metadata.

Dispatch next:
- Implement a route-backed resolver with local fallback, then migrate the composer to delegate semantic parsing while keeping UI selection local.

Validation:
- Composer tests for `@agent`, `@file`, quoted paths, folders, attachments, clipboard images, unknown mentions, disabled capabilities, and unsupported route fallback.

### P1: Runtime Command And Action Resolver
Benefit: high.

Why this matters:
- The control owns slash command filtering, aliases, runtime-action display, disabled reasons, selected-row behavior, and typed `/` dispatch distinctions.
- Some UI remains local, but command/action semantics and disabled reasons should be runtime-owned where possible.

Evidence paths:
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`
- `plans/2026-04-25-unified-power-user-parity-completion-plan.md`

Reduction target:
- Remove duplicated runtime-action alias/gating classification from the control where an equal runtime resolver exists.
- Avoid future expansion of local command grammar for upstream-owned command metadata.

Preferred seam:
- Add `GET /session/{id}/actions` and `POST /session/{id}/command/preview` or `POST /command/resolve` returning source-qualified commands/actions, aliases, disabled reasons, argument hints, capability requirements, and exact dispatch target.

Dispatch next:
- Start with runtime actions and slash command previews. Keep `/new` control-local unless a generic embedded-session lifecycle route exists.

Validation:
- Tests proving typed `/`, selected suggestion, disabled commands/actions, aliases, argument hints, and runtime-action execution delegate to resolver facts and never dispatch through the wrong route.

### P2: Coherent Startup Capability And Session Snapshot Route
Benefit: medium-high.

Why this matters:
- Startup currently coordinates provider, agent, command, optional-route support, session title, runtime flags, model defaults, and active-session state across multiple calls and local capability projections.
- Snapshot/resume is normalized locally, but runtime-state shape is still reconstructed from a set of routes/events.

Evidence paths:
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`
- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`
- `docs/reference/control-contract.md`

Reduction target:
- Shrink route choreography in startup, capability refresh, and snapshot reconstruction.

Preferred seam:
- Add `GET /instance/capabilities` and `GET /session/{id}/snapshot` returning providers/models/defaults, agents, commands, optional routes, active model/agent, title, share/revert status, todo state, pending approvals/questions, and route support flags.

Dispatch next:
- Design the snapshot/capability envelope while preserving host-owned persistence policy.

Validation:
- Startup tests for no-session runtime-ready mode, eager active session, restored session, route-missing fallback, and no ambient PATH launch.

### P2: Tool Display Descriptors
Benefit: medium-high.

Why this matters:
- The control derives display-specific information for tools, especially `apply_patch`, from raw/structured tool input.
- This is useful UI, but tool-specific parsing in Avalonia code will drift as upstream tool schemas evolve.

Evidence paths:
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`
- `docs/reference/control-contract.md`

Reduction target:
- Delete `apply_patch`-specific patch envelope parsing from the control once runtime tool parts carry safe display descriptors.

Preferred seam:
- Add tool-part `display` descriptors with title, subtitle, status label, summary, structured fields, privacy-safe copy/open targets, progress sections, patch file summaries, and stable expansion keys.

Dispatch next:
- Implement for `apply_patch` first because it has the clearest current duplicated parser.

Validation:
- Tests for descriptor-backed patch rendering, safe fallback without descriptors, copy/open target preservation, and generic tool field rendering.

### P2: First-Class Route-Containing Sidecar Artifact Intake For Fork-Only Seams
Benefit: medium-high reduction enabler.

Why this matters:
- Visible context no longer needs fork-only artifact intake because the supported sample path uses official packaged OpenCode's no-reply message append route.
- Provider-only staged context, `/context/history`, compaction recall, filtered events, and future turn/event/descriptor seams still need either a proven route-containing artifact or fail-closed behavior.
- Many future reductions depend on accepting that custom sidecar artifacts are a normal supported path, not a one-off override proof.

Evidence paths:
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSmokeTests.cs`
- `plans/2026-04-27-context-byte-injection-real-implementation-plan.md`
- `docs/decisions/2026-04-27-upstream-runtime-artifact-intake-gate.md`

Reduction target:
- Reduce repeated docs/test caveats around local override proof once a route-containing artifact is a fetchable/default supported artifact for the specific fork-only seam being claimed.
- Convert provider-only staged-context proof from override-only to default resolver proof only if that advanced seam is deliberately promoted beyond optional/fork-artifact support.

Required first:
- Resolver artifact identity must include repository/tag/artifact identity and cache key, not only release version/RID, before a forked artifact can safely replace or coexist with an official asset.
- Sidecar checksum/provenance stance must be explicit.

Dispatch next:
- Decide per seam between a published fork release, app-local packaged artifact, or continued override-only support. If defaulting a custom artifact, implement resolver cache/provenance changes first.

Validation:
- Default packaged sidecar route smoke without `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`.
- Unsupported artifact fail-closed tests.
- Cross-RID asset reachability and at least Windows x64 live provider-once proof.

### P2: Control Surface Move-Only Deknot
Benefit: high maintainability, medium direct deletion.

Why this matters:
- The control source is now the largest local knot. Feature work accumulated lifecycle, session binding, scroll anchoring, composer grammar, command palette, transcript projection, generated-context disclosure, markdown, syntax highlighting, copy/open actions, diagnostics, converters, and tests into a few very large files.

Evidence paths:
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`

Reduction target:
- Extract internal subsystems without public API churn.
- Avoid creating broad new abstractions. Prefer move-only internal classes/files that isolate already-existing responsibilities.

Priority order:
- Delete unused converters and dead handlers first.
- Replace `TranscriptBlockKindVisibilityConverter` with direct boolean bindings using existing view-item properties.
- Keep `OnCopyTextBlockClick`; latest generated-context copy UI uses it.
- Move markdown renderer and syntax highlighter out of the view model.
- Move or isolate generated-context disclosure and patch/tool display shaping only after preserving honest transcript semantics.
- Consolidate copy/clipboard handler boilerplate.
- Extract composer subsystem after route-resolver direction is decided.
- Extract transcript scroll coordinator last because it is high benefit but high risk.

Validation:
- Focused control transcript/rendering tests for each pass.
- `Risk=TranscriptRendering`, `Risk=TranscriptScroll`, and `Risk=ControlRichSurface` slow groups when scroll/projection code moves.

### P3: Sample Host Reduction And Public Starter Simplification
Benefit: medium.

Why this matters:
- `samples/OpenCodeAvalonia.SampleHost/MainWindow.axaml.cs` is doing more than a barebones debug container needs: startup/restart/reset, navigation stack, hidden context helper, shutdown, path normalization, config validation, debug logging, and event routing.
- This risks making the sample host look like the architecture authority.

Evidence paths:
- `samples/OpenCodeAvalonia.SampleHost/MainWindow.axaml`
- `samples/OpenCodeAvalonia.SampleHost/MainWindow.axaml.cs`
- `samples/OpenCodeAvalonia.SampleHost/SampleHostBridge.cs`
- `tests/OpenCodeAvalonia.SampleHost.Tests`
- `docs/architecture/product-boundary.md`

Reduction target:
- Remove duplicate `FormatExternalOpenContext` logic.
- Rename any remaining internal staged-context sample identifiers to visible-context terminology so future agents do not revive provider-only staging for the sample button.
- Keep the visible-context payload controls as debug chrome unless public starter docs intentionally promote them.
- Consider separating optional host-dialog approval/question demo code from the first public starter path.
- Keep child-session navigation only if it remains the chosen sample proof; otherwise demote to tests/docs.

Validation:
- Sample host tests, especially staging, unsupported-runtime messaging, external-open, navigation, startup config, and shutdown.

### P3: Public API Surface Trimming Before Host Interface Stage
Benefit: medium, high boundary value.

Why this matters:
- Some public contract elements are placeholders or preview paths that may invite unsupported host assumptions during the host interface stage.

Evidence paths:
- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `docs/reference/control-contract.md`

Reduction target:
- Decide whether `OpenCodeCommandSource.Host` should remain public before a host command executor exists.
- Decide whether `IOpenCodeStagedContextSession.ClearStagedContextAsync` should remain session-only or gain a matching small control method.
- Decide whether public `StageContextAsync` should stay in the primary control method list or be marked more strongly as an advanced/override-only provider-context seam now that visible context is the normal sample path.
- Add or reconcile `ActiveSessionId` in the public contract inventory because it is public and used by sample navigation/status.
- Reassess whether public optional interfaces such as command/agent list methods are host-facing contract or internal adapter detail once capabilities already carry available options.

Validation:
- Build/API compatibility review and focused control command/staged-context tests.

## Minimal Safe Deletions Already Identified
- Delete unused bubble-era converters if a fresh grep confirms no references: `MessageActionAlignmentConverter`, `MessageMaxWidthConverter`, `MessageBubbleBackgroundConverter`, and `MessageBubbleBorderBrushConverter`.
- Delete apparently unused `OnRuntimeActionClick` after a fresh grep and compile-backed pass.
- Do not delete `OnCopyTextBlockClick`; latest generated-context disclosure uses it.
- Investigate before deleting `SetClipboardTextSetterForTesting` because external reflection/test expectations are possible.
- Simplify `ResolveDisplayRole` if it remains a pass-through.
- Replace stringly typed transcript block visibility converter usage with direct boolean properties already exposed by `OpenCodeTranscriptBlockViewItem`.

## Work Ledger
| Status | Work item | Benefit | Risk | Done when |
| --- | --- | --- | --- | --- |
| pending | Design authoritative turn/work-boundary/compaction runtime seam | very high | high | route schema, artifact plan, fallback rules, and tests are ready for implementation |
| pending | Implement sidecar route and delete local boundary reconstruction behind capability gate | very high | high | local reconstruction is reduced, raw fallback remains, live sidecar proof passes |
| pending | Design session-scoped event cursor/replay seam | very high | high | route/event ordering semantics and reconnect tests are specified |
| pending | Implement event seam and simplify runtime merge/reconnect logic | very high | high | broad global event filtering and fragile merge logic are reduced with tests |
| pending | Design compose resolver route | high | medium | draft/attachment/mention semantics are runtime-owned and fallback behavior is documented |
| pending | Migrate composer semantic parsing to resolver | high | medium | local prompt-part parser shrinks and composer tests pass |
| pending | Design command/action resolver route | high | medium | runtime action/command disabled reasons and aliases are source-qualified by runtime |
| pending | Migrate control command semantics to resolver | high | medium | local alias/gating duplication shrinks and command dispatch tests pass |
| pending | Add coherent capability/snapshot routes | medium-high | medium | startup route choreography and snapshot reconstruction shrink |
| pending | Add tool display descriptors | medium-high | medium | control-specific patch parser can be removed or reduced |
| pending | Promote route-containing sidecar to first-class artifact path for fork-only seams | medium-high enabler | high | default/fetchable artifact proof exists with provenance/cache handling for each claimed fork-only seam |
| pending | Run local control dead-code deletion pass | medium | low | unused converters/handlers are removed and focused controls tests pass |
| pending | Run control move-only extraction passes | medium-high | medium-high | giant files are split without public API changes or behavior drift |
| pending | Reduce sample host debug-container bloat | medium | medium | sample remains a small starter/debug host and tests still pass |
| pending | Reassess public API placeholders before host interface stage | medium | medium | placeholder API is removed, internalized, or explicitly documented as preview |

## Non-Goals
- Do not delete fail-closed behavior for unsupported sidecars.
- Do not replace hidden staged context with draft injection, fake compaction, fake diagnostics, or no-reply prompt tricks.
- Do not copy upstream app/TUI shell code into the Avalonia control.
- Do not turn the sample host into the architecture authority while reducing code.
- Do not collapse host-owned policy/tool mediation into the v1 control unless a separate decision makes that product scope real.

## Dispatch Guidance
The next implementation dispatch should not start with small converter cleanup if the goal is maximum reduction. The highest-impact dispatch is a route-first upstream/runtime seam slice for authoritative turn/work-boundary facts, because it unlocks deletion of the most fragile local transcript reconstruction. If the next dispatch must avoid upstream sidecar work, choose the local control dead-code and move-only extraction pass as a low-risk cleanup track. Do not dispatch visible-context work as a fork-only `/context/history` or staged-context artifact problem; the sample path now uses official no-reply history append.
