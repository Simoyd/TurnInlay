# Code Reduction, Deknot, And Deduplication Options Plan

Date: 2026-04-27

## Supersession Note
The P1 authoritative turn/work-boundary route-first slice is now landed for the current-RID dev sidecar path through `plans/2026-04-28-route-first-turn-boundary-seam-plan.md`.

Use this plan for remaining reduction priorities, especially session-scoped events, compose resolution, command/action resolution, capability snapshots, tool display descriptors, and control/API cleanup. Do not treat `/turns` as still pending.

2026-05-02 Wave 4 supersession: the historical `OpenCodeControl.axaml.cs`, `OpenCodeControlViewModel.cs`, and `OpenCodeControlTests.cs` monolith-knot wording below is no longer an active file-shape claim after commits `0c5f567faf0f95154c54f67ad364394150ea91d8`, `f8ded3abbf190d7029b87fcd10185be0fa3b6cfc`, `09e73158a88dcb4347149b778d8a33f54695aeb0`, and `2df485fe3458cf1ea8d58c18498d79f53400e0f7`; use the current repo map and the Wave 4 ledger in `plans/2026-05-01-cleanup-readiness-lockdown-plan.md` for current split-file routing.

## Purpose
Create the current durable reduction plan after a fresh six-category audit, six focused xhigh deep dives, a follow-up six-agent refresh after `origin/dev` landed the visible-context history path, and a second six-agent refresh after the custom sidecar workflow was fixed. The goal is not to polish around the edges. The goal is to remove duplicated local semantics, shrink bloated control/runtime code, and stop preserving compensating layers that only exist because runtime facts were unavailable through the supported custom sidecar path.

This plan prioritizes by expected product/codebase benefit, even when the most beneficial option is higher effort or requires upstream/runtime sidecar work first.

## Dispatch Evidence
- First broad xhigh audit identified six categories: staged-context sidecar intake, route-first upstream seam reduction, oversized control surface deknot, deterministic transcript collapse and real compaction proof, sample/release readiness, and deferred host-extensibility contracts.
- Six focused xhigh audits then deep-dived those categories from docs, plans, source, and tests in the task worktree.
- A later six-agent refresh ran after latest `origin/dev` was merged into this task branch. That refresh found the sample context-button path moved to visible conversation/history context through OpenCode `POST /session/{sessionID}/message` with `PromptInput.noReply = true`, so provider-only staged-context artifact intake is no longer a blocker for that sample/debug feature.
- A final six-agent refresh ran after the sidecar fix landed. The shared conclusion was that this plan must stop treating official packaged sidecars as the current proof path: the supported built-in runtime is now custom-sidecar-only, the sample-host Debug build creates or refreshes an app-local custom sidecar through the one-step workflow, and official `anomalyco/opencode` binaries are rejected rather than accepted as compatibility fallbacks.
- `upstream/opencode` was not initialized by the original audit worktree, so upstream source claims in this plan rely on checked-in docs/plans/gitlink truth and OpenCodeAvalonia source/tests unless a future work item explicitly initializes and inspects the submodule. Route-first implementation work must initialize and inspect the submodule in the assigned task worktree when it edits or verifies upstream seams.

## Current Judgment
The largest reduction opportunity is to move duplicated runtime/client semantics into generic upstream/OpenCode sidecar seams and then delete local reconstruction logic. At the time of this historical plan, the biggest local-only cleanup was the control surface: `OpenCodeControl.axaml.cs`, `OpenCodeControlViewModel.cs`, and `OpenCodeControlTests.cs` had become the main knot from accumulated feature work.

Sidecar customization is no longer tentative for local development: the supported built-in path is custom-sidecar-only, the sample/debug host can build or refresh the current-RID custom sidecar from the repo-recorded `upstream/opencode` gitlink, and the runtime rejects official sidecars, old official caches, and ambient `PATH` executables. Source gitlink support is still not enough for any new seam. A reduction that depends on a new upstream route or event must prove that the selected custom sidecar artifact exposes it, record capability/fail-closed behavior, and run live validation against the same custom sidecar path the product runtime launches.

Visible context is the exception only in the sense that it does not require the fork-only `/context/history` or provider-only staged-context route. It uses the normal OpenCode message route with `PromptInput.noReply = true`, but current supported proof must still go through the custom sidecar path, not official packaged sidecars.

## Custom-Sidecar Refresh Corrections
- Treat `docs/decisions/2026-04-27-custom-sidecar-only-runtime-policy.md` and `docs/decisions/2026-04-27-one-step-dev-sidecar-workflow.md` as the current sidecar authority for dedupe work.
- Do not cite official packaged-sidecar validation as current product proof. Historical plans may record official behavior, but implementation acceptance now requires a custom `1.14.24-avalonia.*` sidecar or an explicit advanced external-server mode outside the built-in resolver.
- The local implementation baseline is an app-local current-RID custom sidecar produced by the sample-host Debug build or `scripts/ensure-opencode-dev-sidecar.ps1`. That is enough to start route-first implementation work when the plan says local dev proof is acceptable.
- Release-grade proof remains separate: remote custom release publication, multi-RID artifact availability, download/extraction/checksum policy, and release cache identity are still incomplete and must not be implied by local dev sidecar proof.
- For every new route-first seam, update the source-vs-artifact matrix with upstream commit/base, parent gitlink, custom sidecar path or release tag, cache/install identity, capability gate, unsupported-artifact behavior, and live validation command.
- Keep local fallback code only until the route/event is validated through the selected custom sidecar and the public compatibility decision allows deletion.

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

### P2: Custom Sidecar Artifact Readiness For Fork-Only Seams
Benefit: medium-high reduction enabler.

Why this matters:
- Visible context no longer needs fork-only `/context/history` or provider-only staged-context artifact work because the supported sample path uses OpenCode's no-reply message append route through the custom sidecar.
- Provider-only staged context, `/context/history`, compaction recall, filtered events, and future turn/event/descriptor seams still need either a proven route-containing custom artifact or fail-closed behavior.
- Many future reductions depend on treating the custom sidecar as the normal local development path while keeping release/multi-RID claims honest.

Evidence paths:
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSmokeTests.cs`
- `plans/2026-04-27-context-byte-injection-real-implementation-plan.md`
- `docs/decisions/2026-04-27-upstream-runtime-artifact-intake-gate.md`

Reduction target:
- Reduce repeated docs/test caveats around local override proof once a route-containing artifact is available through the supported custom sidecar path being claimed.
- Convert provider-only staged-context proof from override/dev-only to normal custom-sidecar proof only if that advanced seam is deliberately promoted beyond optional/fork-artifact support.
- Keep release readiness separate from local dev proof: app-local current-RID custom sidecar validation can unblock implementation slices, but published multi-RID releases and checksum/download policy are required before downstream release claims.

Required first:
- The current custom-only resolver identity and app-local provenance barriers must stay intact: custom version prefix, parent gitlink, upstream commit, RID, and hash checks where stamps are present.
- A new seam must update the dev sidecar identity/stamp inputs and prove the running custom artifact contains the route/event before local inference code is deleted.
- Published release adoption still requires explicit release repository/tag, asset reachability, extraction/cache identity, checksum or integrity stance, and cross-RID validation expectations.

Dispatch next:
- Decide per seam whether local dev app-local proof is sufficient for implementation, whether override-only support is acceptable, or whether release publication must happen in the same work item.
- If defaulting a custom release for downstream consumers, implement published artifact intake and cache/provenance changes before claiming release support.

Validation:
- App-local custom sidecar route smoke without `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` when the sample/dev path is the claim.
- Override custom sidecar proof only when override support is the claim.
- Unsupported artifact fail-closed tests, including official-sidecar rejection.
- Cross-RID asset reachability and checksum/cache validation before release claims; at least current-RID live proof before local inference deletion.

### P2: Control Surface Move-Only Deknot
Benefit: high maintainability, medium direct deletion.

Why this matters:
- At the time of this historical plan, the control source was the largest local knot. Feature work had accumulated lifecycle, session binding, scroll anchoring, composer grammar, command palette, transcript projection, generated-context disclosure, markdown, syntax highlighting, copy/open actions, diagnostics, converters, and tests into a few very large files.
- 2026-05-02 supersession: Wave 4 split the largest Controls test, projection, code-behind, render/cache, and view-item/helper files without behavior changes. Treat this paragraph as historical motivation for the completed move-only cleanup, not as current routing for the old monolithic file knot before Wave 5.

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
- Superseded 2026-05-01: public `OpenCodeCommandSource.Host` was removed during Wave 1 cleanup; future host command work must reintroduce any host source only with a real discovery/execution contract.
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

## Implementation-Ready Sequencing After Custom Sidecar Fix
1. Authoritative turn/work-boundary/compaction facts remain the highest-benefit reduction slice. The custom sidecar fix means this can be implemented as a real route-first upstream/runtime seam instead of staying blocked on official-sidecar availability.
2. Session-scoped events with cursor replay are next highest, but they should follow or be staged behind simpler turn facts because event ordering/replay is a larger correctness surface.
3. Capability/session snapshot routes are the best startup simplification slice once turn/event facts are underway.
4. Command/action resolver and compose resolver are valuable composer cleanup slices, but the control must keep local UX policy: draft state, caret, selection, history, `/new`, `Ctrl+P`, retry/cancel/focus, share confirmation, and transaction timing.
5. Tool display descriptors are a lower-risk UI parsing reduction. They should reduce Avalonia tool-schema parsing without creating host tool execution or mediation.
6. If upstream route work is deliberately paused, run the local control dead-code and move-only extraction pass first, but treat it as maintainability work rather than the maximum code-reduction path.

## Validation Matrix For Dedupe Implementation
| Slice | Required validation |
| --- | --- |
| Sidecar/provenance foundation | `dotnet build OpenCodeAvalonia.sln`; `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`; `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"` with the playbook timeout; app-local custom proof without `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` when claiming sample/dev default; override proof only when override support is the claim; official-sidecar rejection and no-custom-artifact fail-closed tests. |
| Authoritative turn/work-boundary/compaction facts | Fake-server route-present complete/incomplete/compaction/replay tests; route-missing and inconsistent-fact raw fallback tests; control tests proving `Working` and `Compacted` rows only hide content from authoritative facts; snapshot export/import proof for collapse facts; live current-RID custom sidecar proof before deleting local reconstruction. |
| Session-scoped event cursor/replay | Fake-server disconnect, cursor replay, stale snapshot, out-of-order delta, duplicate event, and other-session isolation tests; `Risk=RuntimePolling`; live custom sidecar event smoke after artifact intake; fallback broad event/polling behavior retained until cursor replay is proven. |
| Compose resolver | Runtime resolver contract tests; control tests for `@agent`, `@file`, quoted paths, folders, attachments, disabled capability, route missing, unresolved spans, and prompt fallback; no live-sidecar success claim unless the custom artifact exposes the resolver route. |
| Command/action resolver | Runtime tests for aliases, disabled reasons, argument hints, capability requirements, and exact dispatch target; control tests for typed `/`, selected suggestion, disabled command/action, draft preservation, and wrong-route prevention. |
| Capability/session snapshot route | Startup tests for no-session ready mode, eager active session, restored session, route-missing fallback, app-local custom sidecar, override custom sidecar, and no ambient `PATH`; snapshot tests across capabilities, actions, compaction facts, approvals/questions, and unsupported schema. |
| Tool display descriptors | Runtime descriptor parsing and raw fallback tests; control tests for descriptor-backed patch rendering, safe copy/open targets, generic tool fallback, and `Risk=TranscriptRendering` when projection changes. |
| Control move-only cleanup | Focused exact control tests for the moved subsystem; relevant slow risk group when transcript projection, scroll, or rich surfaces move; serial final validation to avoid known MSBuild/test file-lock races. |

## Implementation Decisions After User Follow-Up
- Artifact proof bar: treat artifact proof as mandatory for every runtime-seam claim. Source-only, fake-server-only, or docs-only proof cannot justify deleting local fallback/reconstruction or advertising support. Local/dev slices require live proof through the app-local current-RID custom sidecar produced by the one-step workflow. Downstream/release claims require published multi-RID custom artifacts, cache/install identity, integrity stance, and cross-RID validation. Escalate to the user only when a work item wants release publication in the same slice.
- Turn seam split: implement authoritative turn/work-boundary facts first through a query/snapshot route such as `GET /session/{id}/turns`, optionally with simple `session.turn.started`, `session.turn.updated`, and `session.turn.completed` events. Defer full session-scoped cursor replay to the next P1 seam because it is broader reconnect/order correctness work.
- Staged context posture: keep `StageContextAsync` and `IOpenCodeStagedContextSession` for now, but demote them hard as advanced custom-artifact/provider-only seams. They must stay out of the primary sample path and primary embedding narrative, remain capability-gated/fail-closed, and never justify visible-context, sample-host, or compaction completion claims.
- Host command placeholder posture: superseded 2026-05-01 by Wave 1 cleanup removing public `OpenCodeCommandSource.Host`. Reintroduce it only with a real host command discovery/execution contract covering collision rules, disabled reasons, result routing, and transcript/status behavior. Escalate only if known external consumers require restoring a public host source.
- Compaction proof posture: split proof levels. Non-compaction `Working` collapse can reduce reconstruction after authoritative turn facts are live-proven through the current-RID custom sidecar. Compaction collapse needs snapshot export/import and negative deterministic tests first. Automatic overflow/replay compaction requires live provider-backed custom sidecar proof before deleting compaction-specific reconstruction or claiming automatic context-pressure compaction works.

## User-Resolved Implementation Scope
- First slice scope: do both tracks. Start the high-impact route-first authoritative turn/work-boundary custom sidecar seam, and include safe local cleanup/API minimization that does not distract from or block the runtime seam.
- Artifact proof scope: current-RID app-local dev proof is the required bar for the first implementation slice. Use the one-step custom sidecar workflow and live validation against the sidecar path the sample/debug host launches. Published multi-RID release artifacts, release cache/download behavior, and checksum policy remain out of scope unless a later release task explicitly promotes them.
- API trimming scope: public `OpenCodeCommandSource.Host` removal is now closed by Wave 1 cleanup; keep future API trimming focused on still-current placeholders or advanced seams. Keep `StageContextAsync` public but clearly advanced/custom-artifact-gated unless the implementation finds a concrete safe compatibility reason to demote it further in the same pass.
- Escalation rule: do not ask the user route names, schema field names, fallback mechanics, test selection, or file extraction boundaries. Ask only if implementation discovers a true product/release choice, a compatibility break with known external consumers, required provider spend/credentials, or a need to publish remote artifacts.

## Work Ledger
| Status | Work item | Benefit | Risk | Done when |
| --- | --- | --- | --- | --- |
| selected | Design authoritative turn/work-boundary/compaction runtime seam | very high | high | route schema, current-RID custom sidecar artifact proof plan, fallback rules, and tests are ready for implementation |
| selected | Implement sidecar route and delete local boundary reconstruction behind capability gate | very high | high | local reconstruction is reduced, raw fallback remains where still needed, current-RID app-local custom sidecar proof passes |
| pending | Design session-scoped event cursor/replay seam | very high | high | route/event ordering semantics and reconnect tests are specified |
| pending | Implement event seam and simplify runtime merge/reconnect logic | very high | high | broad global event filtering and fragile merge logic are reduced with tests |
| pending | Design compose resolver route | high | medium | draft/attachment/mention semantics are runtime-owned and fallback behavior is documented |
| pending | Migrate composer semantic parsing to resolver | high | medium | local prompt-part parser shrinks and composer tests pass |
| pending | Design command/action resolver route | high | medium | runtime action/command disabled reasons and aliases are source-qualified by runtime |
| pending | Migrate control command semantics to resolver | high | medium | local alias/gating duplication shrinks and command dispatch tests pass |
| pending | Add coherent capability/snapshot routes | medium-high | medium | startup route choreography and snapshot reconstruction shrink |
| pending | Add tool display descriptors | medium-high | medium | control-specific patch parser can be removed or reduced |
| pending | Prove custom sidecar artifact readiness per fork-only seam | medium-high enabler | high | app-local/override/release artifact proof and provenance match the exact support claim for each claimed fork-only seam |
| selected | Run local control dead-code deletion pass | medium | low | unused converters/handlers are removed and focused controls tests pass without delaying the route-first seam |
| pending | Run control move-only extraction passes | medium-high | medium-high | giant files are split without public API changes or behavior drift |
| pending | Reduce sample host debug-container bloat | medium | medium | sample remains a small starter/debug host and tests still pass |
| selected | Reassess public API placeholders before host interface stage | medium | medium | unsupported placeholder API is removed/internalized when compatibility allows, or explicitly documented as advanced/preview when retained |

## Non-Goals
- Do not delete fail-closed behavior for unsupported sidecars.
- Do not replace hidden staged context with draft injection, fake compaction, fake diagnostics, or no-reply prompt tricks.
- Do not copy upstream app/TUI shell code into the Avalonia control.
- Do not turn the sample host into the architecture authority while reducing code.
- Do not collapse host-owned policy/tool mediation into the v1 control unless a separate decision makes that product scope real.

## Dispatch Guidance
The next implementation dispatch should do both selected tracks without turning them into competing goals: lead with the route-first upstream/runtime seam slice for authoritative turn/work-boundary facts, and take safe local cleanup/API-minimization wins when they are evidence-backed and do not delay the seam. The proof target for this first implementation is current-RID app-local custom sidecar validation through the one-step workflow, not published multi-RID release artifacts. Do not dispatch visible-context work as a fork-only `/context/history` or staged-context artifact problem; the sample path uses the normal no-reply message append route through the custom sidecar path.
