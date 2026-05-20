# Streaming Root-Cause Diagnostics Plan

Date: 2026-05-20

Branch: `ai/stream-root-diagnostics-plan`

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-stream-root-diagnostics-plan`

Status: parent/product diagnostics implemented in task worktree; diagnostics-only aggregate runtime/protocol/refresh/control presentation refinement is implemented and validated; live exact-loss proof remains outside this slice until the next DebugHost retained-window repro is run against a proven current-RID diagnostic sidecar.

## Goal

Add top-to-bottom metadata-only diagnostics in one later implementation phase across both OpenCodeAvalonia and the upstream/custom sidecar so the next DebugHost repro can identify exactly where live assistant streaming disappears.

The goal is not to add smoothing, typewriter presentation, or UI workaround behavior. The goal is to prove, with one live repro against the instrumented current-RID custom sidecar, whether the missing live deltas are caused by sidecar-observed provider stream absence, upstream processor/session publication, `Bus.publish`, `GlobalBus.emit`, `/event` or `/global/event` route emission, OpenCodeAvalonia route choice/demux, sidecar process/workspace topology, selected artifact drift, C# delta application, refresh overwrite, notification, or control projection.

Clarified user requirement: upstream/custom sidecar instrumentation is mandatory in the same implementation phase as OpenCodeAvalonia instrumentation. A product-side-first pass with upstream diagnostics deferred is not acceptable for this task.

## Current Evidence To Carry Forward

Latest DebugHost retained window after the streaming diagnostics push:

- `outputSource`: `refresh-backed-text-growth`.
- `deltaReceiveState`: `connected-only`.
- `limiter`: `route-response-limited`.
- Managed event route: `/global/event` via the shared sidecar global event hub.
- SSE received by useful diagnostics: `server.connected` plus heartbeats only.
- No `message.part.delta`, `message.part.updated`, or `message.updated` reached OpenCodeAvalonia session diagnostics.
- Assistant answer arrived as one refresh-backed chunk of `2687` chars after about `27.17s`.
- Refresh route timing was dominated by route response time, especially `work-boundary` around `1.35s` to `1.39s`; `session.messages` was roughly `0.33s` to `0.86s`; merge/notify/UI timing was tiny.

What this proves:

- The UI/control presentation path is not the primary bottleneck for the repro.
- OpenCodeAvalonia did not receive applied streaming deltas.
- Refresh fallback can recover final text, but it is coarse.
- The immediate unknown boundary is the sidecar event topology, not transcript rendering.

What this does not prove:

- It does not prove provider generation did not stream.
- It does not prove upstream source intentionally omits deltas from `/global/event`.
- It does not prove `/event` would fail.
- It does not prove the selected runtime artifact matches the checked upstream source.

## Source Review Synthesis

Upstream source review found that in a normal same-process sidecar:

```text
provider text delta
  -> processor text-delta
  -> Session.updatePartDelta(...)
  -> Bus.publish(message.part.delta)
  -> GlobalBus.emit(...)
  -> /global/event
```

So `/global/event` should deliver `message.part.delta` when the prompt work and global event subscriber are attached to the same relevant sidecar event topology.

Important upstream facts to carry into implementation:

- Instance `/event` emits top-level bus payloads such as `{ type, properties }`.
- Global `/global/event` emits global envelopes such as `{ directory, project, workspace, payload }`.
- `message.part.delta` is bus-only and transient.
- `message.part.updated` and `message.updated` are sync-backed/full update events and may also appear through bus/global paths.
- Final refresh can succeed even when transient deltas are missed because final message/part state is persisted.
- Workspace/process routing can make HTTP session routes and global event observation non-trivially related; a parent global stream can heartbeat while the prompt's transient deltas happen elsewhere unless the event bridge/sync path is correct.

OpenCodeAvalonia source review found:

- Managed built-in sessions use the shared sidecar `/global/event` hub and do not start the per-session `/event` loop.
- C# already unwraps the expected global `{ payload }` envelope.
- If expected `message.part.delta` events reached the session handler, current code should record/apply or explicitly reject them.
- Current evidence points away from Avalonia rendering and away from C# delta application as the first failure point.

## Max-Confidence Review Synthesis

Review lanes used on 2026-05-20:

| Lens | Agent session |
| --- | --- |
| Sidecar event topology and route selection | `session-id-0908` |
| Runtime transport/demux/apply/control projection | `session-id-0907` |
| Diagnostic privacy, redaction, and public surface | `session-id-0906` |
| Validation and live-proof quality | `session-id-0905` |
| Implementation sequencing and maintainability | `session-id-0904` |

Synthesized defaults for implementation:

- No human decision is needed before the diagnostics/proof implementation.
- The first implementation pass remains diagnostics-only and opt-in through DebugHost/internal diagnostics, not broad normal runtime diagnostics.
- The direct event probe must not reuse the existing session `/event` handling loop because that loop mutates transcript state and queues refreshes.
- The probe must be connected, preferably through `server.connected`, before prompt POST starts; otherwise missing transient deltas must classify as `insufficient/subscription-race`, not as proof of absence.
- Treat `/event` as two possible observations:
  - filtered `/event?sessionID=<active>` for the active session;
  - unfiltered `/event` only as bounded aggregate/filter-diagnosis evidence, with no exported foreign IDs or payloads.
- If implementation omits either filtered or unfiltered instance observation, classification must preserve the missing route/filter evidence as `insufficient` rather than overclaiming.
- Use per-window opaque correlation labels and match/mismatch booleans. Do not export raw paths, file names, full route URLs, query strings, raw process internals, provider/model names, auth material, or deterministic unsalted hashes of guessable values.
- Sidecar provenance must be a safe allowlisted projection: artifact kind, version label, expected commit label, and opaque launch/process label where available. Do not export executable paths, resolver descriptions, endpoint URLs, auth tokens, or lease fingerprints.
- Keep all new retained-window arrays bounded with dropped/overflow counters, and force affected classifications to `insufficient` when overflow drops evidence required to select a leaf.
- Keep the later sidecar-bridge-repair versus internal per-session transcript-stream choice deferred until the next retained-window proof selects a leaf.

## Upstream-Plus-Product Max-Confidence Review Synthesis

Second review lanes used on 2026-05-20 after the user clarified that upstream/custom sidecar code must be instrumented in the same implementation phase:

| Lens | Agent session |
| --- | --- |
| Upstream/custom sidecar instrumentation chain | `session-id-0903` |
| Product/runtime correlation with upstream diagnostics | `session-id-0902` |
| Current-RID sidecar artifact and provenance proof | `session-id-0901` |
| Upstream-plus-product privacy and redaction | `session-id-0900` |
| End-to-end validation and proof quality | `session-id-0899` |
| One-phase sequencing, submodule workflow, and scope control | `session-id-0898` |

Synthesized defaults for the clarified scope:

- No human decision is needed before the upstream-plus-product diagnostics implementation.
- The implementation phase must include upstream/custom sidecar source changes and OpenCodeAvalonia source changes in the same task branch/worktree flow.
- Upstream diagnostics must be opt-in, metadata-only, bounded, and debug/internal only.
- Upstream diagnostics must not rely solely on the bus/global route under test. Add a private diagnostic observation surface, such as an authenticated debug-only ring-buffer snapshot or equivalent internal stream, enabled only for DebugHost/internal diagnostics and excluded from generated/public SDK/OpenAPI contracts.
- The sidecar diagnostic enablement must be part of shared sidecar lease identity, or otherwise force a fresh diagnostic-compatible sidecar process, so DebugHost cannot reuse a non-instrumented shared sidecar.
- Required upstream diagnostic checkpoints are: prompt route accepted/dispatched/returned; sidecar-observed provider stream start/chunk category; processor text/reasoning delta observation; `Session.updatePartDelta`; `Bus.publish(message.part.delta)`; `GlobalBus.emit`; `/event` filter/queue/write; `/global/event` envelope/queue/write; route faults, disconnects, and overflow.
- Required product checkpoints remain: C# route receive, transport parse, global unwrap, directory/session/message/part filtering, delta apply/reject/fault, refresh/live merge, notification, control projection, and retained-window export.
- The retained window must include an `UpstreamChain` or `SidecarStageCorrelation` section and fold that evidence into `EventLossTree` so the first missing adjacent hop can be selected.
- Sidecar provenance proof is mandatory: artifact kind, RID, version label, expected fork commit, stamp/source match booleans, executable-hash-match boolean, diagnostic schema marker, diagnostic enabled boolean, source-launch-disabled boolean, and opaque launch/process label.
- If the retained window cannot prove the running sidecar is the instrumented current-RID custom artifact, classify the result as `blocked/instrumented-artifact-not-proven` or `insufficient`, not as a streaming-loss leaf.
- Source-only proof, fake-server proof, or a local-only upstream commit is insufficient. Completion requires a runnable instrumented current-RID custom sidecar and live DebugHost retained-window proof, unless explicitly narrowed later by the user.
- Provider timing remains conservative: upstream/provider-adapter metadata can prove what the sidecar observed from the provider stream boundary; it must not claim provider service generation timing beyond that observable boundary.

## Three-Level Diagnostic Tree

The next implementation must instrument the following tree deeply enough that one repro selects a first observable loss-point leaf or marks the result as `insufficient`/`blocked` when mandatory evidence is missing.

### Level 1: Does the instrumented upstream/custom sidecar observe and publish deltas?

Question: where, inside upstream/custom sidecar code, is assistant streaming first observed or lost?

Diagnostics to add:

- An opt-in sidecar diagnostic chain independent of normal transcript state and not solely dependent on `Bus`/`GlobalBus`.
- Per-window opaque correlation label passed from OpenCodeAvalonia before prompt POST.
- Metadata-only stage markers for:
  - prompt route accepted/dispatched/returned, with status and relative timing;
  - sidecar-observed provider stream start and safe chunk categories: text delta, reasoning delta, tool/control event, final/full result, error, end;
  - processor receipt of text/reasoning delta and update outcome;
  - `Session.updatePartDelta` call and outcome;
  - `Bus.publish(message.part.delta)` attempt/result;
  - `GlobalBus.emit` attempt/result;
  - `/event` connect/filter/queue/write and disconnect/fault;
  - `/global/event` connect/envelope/queue/write and disconnect/fault;
  - overflow/dropped diagnostic marker counts.
- Safe fields only: stage, event type/action label, sequence number, relative timestamp, count, length, booleans, shape category, route mode, opaque correlation label, and match/mismatch labels.

Expected interpretations:

- Provider stream boundary has no text/reasoning deltas but final text later appears: sidecar did not observe streaming at the first provider-adapter boundary; do not claim provider service timing beyond that.
- Provider stream boundary has deltas but processor/updatePartDelta does not: upstream processor/session handling loss.
- `updatePartDelta` happens but `Bus.publish(message.part.delta)` does not: upstream session-to-bus publication loss.
- `Bus.publish` happens but `GlobalBus.emit` does not: upstream bus-to-global bridge loss.
- `GlobalBus.emit` happens but `/global/event` write does not: upstream global route emission loss.
- `/event` write happens but `/global/event` write does not: upstream global bridge/route issue or topology issue.
- Route writes happen but C# receive does not: transport/network/client receive boundary.

### Level 2: Which event route has the stream and does route/topology/provenance match?

Question: does the sidecar emit useful message events on `/global/event`, `/event`, both, or neither for the same prompt/session?

Diagnostics to add:

- A metadata-only sidecar event probe that can observe both:
  - managed `/global/event` stream;
  - direct filtered instance `/event?sessionID=<active>` for the active session and workspace/directory context;
  - direct unfiltered instance `/event` as bounded aggregate evidence when needed to distinguish route filter loss from absent publication.
- For each stream, record:
  - connect time and first event time;
  - route mode: `global`, `instance-event-filtered`, `instance-event-unfiltered`;
  - event count by safe event type/action only;
  - first `message.part.delta`, `message.part.updated`, `message.updated`, `session.status`, `session.error`, and terminal message event timing;
  - whether the stream ended, faulted, reconnected, or only heartbeated;
  - event shape category: global envelope, top-level bus payload, sync wrapper, malformed/unknown;
  - probe readiness: whether the stream reached `server.connected` before prompt POST start, and whether conclusions are downgraded to `insufficient/subscription-race`.

Expected interpretations:

- `/global/event` has deltas and C# session still does not apply them: fix OpenCodeAvalonia demux/apply diagnostics/parser.
- `/event` has deltas but `/global/event` does not: global event bridge/topology issue, or managed route choice is incompatible with the current selected sidecar topology.
- both streams have deltas: OpenCodeAvalonia live path should be repaired to consume the correct stream/shape.
- neither stream has deltas but final refresh has text: sidecar/provider/artifact publication or provider buffering issue.
- neither stream has message events and refresh has no text: prompt execution or session identity issue, not streaming presentation.

#### If `/global/event` is missing useful events, why?

Question: is global missing events because of process/workspace topology, sidecar bridge publication, stale artifact, stream subscription race, or event envelope mismatch?

Diagnostics to add:

- Sidecar process identity metadata for each route interaction:
  - opaque launch/process label / sidecar version label / provenance label where available;
  - runtime selected sidecar identity and expected fork commit;
  - whether the DebugHost runtime is using release artifact, dev artifact, or unknown artifact.
- Workspace/directory/session attribution metadata:
  - per-window opaque workspace/directory labels and match/mismatch booleans, not raw paths or deterministic unsalted hashes;
  - route-provided workspace id presence, session workspace id presence, and match/mismatch booleans;
  - active session id hashed consistently within the retained window;
  - prompt request route label and response status/duration;
  - refresh route labels and whether they target the same redacted process/workspace/session facts as event routes.
- Global bridge metadata, if available from sidecar-compatible endpoints or safe diagnostics:
  - global envelope directory/project/workspace presence and match booleans;
  - whether payload type is direct bus event, `sync`, server event, heartbeat, or unknown;
  - count of `payload.type=sync` and safe nested sync event type, without data payload.
- Subscription race metadata:
  - event subscriber connected before prompt POST start/end;
  - prompt POST started/completed before first stream event;
  - first useful event after prompt start;
  - whether the sidecar returned `204` before any event subscriber was connected.

Expected interpretations:

- Event route and prompt route show different process/workspace identities: topology/routing issue.
- Global sees `sync` wrappers but no direct deltas: add sync-wrapper understanding for full updates, but true delta still depends on bus/global delivery.
- Global only server events while instance `/event` has deltas: fix sidecar global bridge or add explicit managed per-session transcript stream.
- Global only server events and instance `/event` only server events: inspect sidecar artifact/provider publication path.
- Version/provenance mismatch: fix sidecar artifact selection/ensure/provenance before changing streaming code.

### Level 3: If events exist but OpenCodeAvalonia does not show streaming, where are they lost?

Question: do events disappear in transport parsing, global envelope demux, directory/session filtering, part/message identity matching, delta apply, notification throttle, or control projection?

Diagnostics to add:

- Transport parse counters:
  - raw SSE frame count, parsed JSON count, parse failure count;
  - safe event-shape category count;
  - event type counts after global unwrap and before session filtering.
- Global demux counters:
  - directory/project/workspace match/mismatch booleans;
  - subscriber count and target runtime/session match;
  - `sessionID` uppercase present/match, lowercase present-only, missing session id, mismatched session id;
  - `messageID`/`messageId` and `partID`/`partId` presence/match counters before apply;
  - event delivered to session handler, ignored as heartbeat, ignored unsupported, ignored malformed.
- Session handler counters:
  - received `message.part.delta`, `message.part.updated`, `message.updated` by type;
  - rejected reason if not applied: no active session, disposed/session guard, message not found, part not found, unsupported field, unsupported part kind, stale/full-update superseded, missing identity, session mismatch;
  - safe exception/fault classification by event type and phase;
  - whether rejection queued refresh.
- Live transcript state counters:
  - part existed before delta;
  - text/reasoning length before and after apply;
  - pending live SSE state size;
  - refresh/live merge state: refresh-start revision, current revision, pending live SSE counts before/after merge, and whether refresh preserved, caught up, or replaced live text;
  - notification throttle decision and next notification timing;
  - control projection state: runtime assistant text/reasoning length/hash, projected row id presence, projected row text length/hash, sync queued/flushed/applied timing, and render apply no-op versus changed.

Expected interpretations:

- Deltas parsed but directory/session filtered: fix metadata extraction/routing.
- Deltas delivered but message/part missing: implement upstream-style part-start/full-update ordering handling or active snapshot seeding.
- Deltas applied but control does not update: control projection/notification bug.
- Full updates arrive but deltas do not: sidecar/provider/global bus transient delta issue; refresh or full-update handling can improve coarse updates but not true streaming.

## Implementation Shape For The Later Pass

Do not implement during this plan-only slice. The later implementation should be bounded as diagnostics/proof first.

Required one-phase components:

1. Upstream/custom sidecar diagnostic chain.
   - Implement opt-in metadata-only diagnostics in `upstream/opencode` around provider-stream observation, processor delta handling, `Session.updatePartDelta`, `Bus.publish`, `GlobalBus.emit`, `/event`, and `/global/event`.
   - Use a private diagnostic observation surface that is not solely the event route under test, such as an authenticated debug-only ring-buffer snapshot or equivalent internal stream, disabled by default and excluded from public/generated SDK contracts.
   - Emit only bounded allowlisted metadata: stage, event type/action label, sequence, relative timestamp, count, length, readiness/race state, overflow state, route mode, shape category, and opaque correlation labels.
   - Never emit raw prompt, model output, tool input/output, request/response bodies, provider/model/account values, auth material, endpoints, query strings, raw routes, file paths, directory/project/workspace values, executable paths, process ids, command lines, environment values, or deterministic hashes of those values.

2. Sidecar diagnostic enablement and lease isolation.
   - Enable only through DebugHost/internal diagnostics.
   - Include diagnostic enablement/schema marker in the shared sidecar lease identity or otherwise force a fresh diagnostic-compatible sidecar process.
   - Keep diagnostics disabled for normal runtime operation.

3. `StreamingProtocolProbe` or similarly narrow internal runtime component.
   - Starts only when DebugHost or an explicit internal diagnostic option enables protocol probing; do not broaden normal runtime diagnostics by default.
   - Subscribes to direct filtered `/event?sessionID=<active>` and, when needed and safe, bounded aggregate unfiltered `/event` in parallel with managed `/global/event`.
   - Starts before prompt POST whenever possible and classifies late probe startup as `insufficient/subscription-race`.
   - Reads/correlates sidecar diagnostic observations without treating them as product transcript events.
   - Records metadata only.
   - Does not mutate transcript or change product behavior in the first pass.

4. Extended retained-window DTOs.
   - Add `UpstreamChain` or `SidecarStageCorrelation`, `ProtocolProbe`, `RouteCorrelation`, and `EventLossTree` sections.
   - Keep all arrays bounded with overflow counters.
   - Mark classification as `insufficient` when overflow drops required evidence.

5. Sidecar provenance correlation.
   - Record a safe allowlisted projection of selected sidecar identity, artifact kind, current RID, expected fork commit, stamp/source match booleans, executable-hash-match boolean, diagnostic schema marker, diagnostic-enabled boolean, source-launch-disabled boolean, version label, and opaque launch/process label if already available.
   - Do not expose auth tokens, raw paths, resolver descriptions, executable paths, endpoint URLs, query strings, lease fingerprints, provider/model/account values, request/response bodies, or raw payloads.

6. DebugHost retained-window export.
   - Include the new diagnostic sections in latest/list/export endpoints.
   - Add canaries for path/token/provider/model/prompt/payload/tool/process/endpoint/query redaction.

7. Upstream submodule and artifact handoff.
   - Initialize and edit `upstream/opencode` only inside the assigned parent task worktree during the later write phase.
   - Commit upstream source changes first inside the submodule on an upstream task branch and make the commit fetchable according to the repo's upstream-submodule workflow before parent integration.
   - Update the parent `upstream/opencode` gitlink and any expected-fork/provenance constants required by the selected custom sidecar resolver.
   - Build/ensure the current-RID custom sidecar from that exact upstream commit and prove DebugHost used the instrumented artifact.

## Validation Plan For Later Implementation

Mechanics tests:

- Upstream unit/typecheck coverage for sidecar diagnostic marker production, bounded retention, gating-off behavior, malformed/oversized diagnostics, overflow, and no raw payload emission.
- Parent/runtime fake-sidecar test where sidecar diagnostic stages advance through provider, processor, updatePartDelta, bus, global bus, route write, C# receive, apply, and projection: classification identifies no loss.
- Parent/runtime fake-sidecar test where each adjacent upstream hop is missing in turn: classification selects the first missing hop or `insufficient` when prerequisite evidence is absent.
- Fake-server test where `/global/event` emits deltas and `/event` emits deltas: classification identifies both and no loss.
- Fake-server test where `/global/event` only heartbeats and `/event` emits deltas: classification selects global-bridge/topology suspect.
- Fake-server test where both only heartbeat and refresh returns final text: classification selects sidecar/provider/artifact publication suspect.
- Fake-server test where global emits deltas with mismatched directory/session: classification identifies demux/filter loss.
- Fake-server test where deltas are delivered but part/message is absent: classification identifies apply loss.
- Fake-server test where deltas apply but notification is throttled: classification distinguishes apply from presentation.
- Fake-server test where the probe starts after prompt POST: classification is `insufficient/subscription-race` rather than absent-publication proof.
- Fake-server test where filtered `/event?sessionID=<active>` is empty but unfiltered `/event` sees active-session events: classification identifies instance route filtering/identity ambiguity.
- Fake-server test for global-only deltas, full-update-only events, sync-wrapper events, malformed/unknown envelopes, and probe auth/connect failure.

Safety/redaction tests:

- Upstream diagnostics gate-off test proving no diagnostic markers are emitted or retained when disabled.
- Upstream diagnostics gate-on test proving only allowlisted metadata fields are emitted.
- Runtime retained-window JSON canary for raw path, route URL, query, auth header, bearer/basic token, request/response body, raw SSE payload, prompt text, model output, provider/model/agent id, tool input, file name, process id/path/command/env values, and URI-escaped/hash-shaped variants.
- DebugHost latest/list/export canaries for the same values.
- Overflow tests proving evidence becomes `insufficient` instead of overconfident.
- Tests or source checks proving new sidecar diagnostics are not persisted through `SyncEvent`, not written to normal debug logs, and not exposed through generated/public SDK or OpenAPI contracts.

Repo validation route after implementation:

- Run upstream typecheck/tests for the touched `upstream/opencode` package area when available.
- Run the focused runtime diagnostics/probe tests.
- Run the focused DebugHost retained-window endpoint/redaction tests.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- Run matching slow `Risk=<area>` tests, expected to include `Risk=RuntimeSidecar` and any documented polling/reconnect risk group touched by the implementation.

Live proof:

- Build/ensure the current-RID custom sidecar from the instrumented upstream commit.
- Run DebugHost against the repo-selected instrumented current-RID custom sidecar, with source-launch disabled and no official/ambient sidecar route.
- Reproduce the issue once.
- Export latest retained diagnostic window.
- The window must prove artifact provenance and identify one of the three-level leaves, or explicitly mark the missing proof as `blocked`/`insufficient`.

Acceptance checklist before exact-loss wording:

- The retained window proves the running sidecar contains the upstream diagnostic schema expected by OpenCodeAvalonia.
- Artifact provenance proves current RID, expected upstream commit, source/stamp match, executable hash match, diagnostic enabled state, and source-launch disabled state.
- `/global/event`, filtered `/event?sessionID=<active>`, and any bounded unfiltered `/event` observation needed by classification were connected before prompt POST, or subscription race is explicitly classified as `insufficient`.
- Sidecar provider-stream diagnostics were enabled and no required evidence was dropped by overflow.
- Workspace/session/process opaque labels either match or intentionally select a topology mismatch leaf.

Expected final wording after live proof:

> In this retained DebugHost window, the instrumented current-RID custom sidecar was proven by `<artifact summary>`. Sidecar stages observed `<upstream chain summary>`, `/global/event` saw `<summary>`, filtered/unfiltered `/event` saw `<summary>`, OpenCodeAvalonia stages observed `<C# chain summary>`, and the first observable instrumented loss point was `<leaf>`. Provider service generation timing remains unclaimed beyond the sidecar-observed provider-stream boundary unless separate provider-owned metadata proves it.

## Explicit Non-Goals

- No smoothing, typewriter, or presentation workaround.
- No provider-generation timing claim from runtime-only evidence.
- No raw prompt/model output logging.
- No raw sidecar payload logging by default.
- No official/ambient sidecar acceptance for built-in runtime.
- No public telemetry API or host contract widening.
- No Zellij SampleHost diagnostics endpoint by default.
- No changing runtime behavior in the first diagnostic/proof pass unless explicitly promoted after proof.

## Decision Points After The Next Repro

If `/event` streams and `/global/event` does not:

- Preferred correctness path: fix selected custom sidecar global bridge/topology.
- Tactical path: add explicit internal per-session `/event` transcript stream while keeping `/global/event` for global/catalog fanout; this should be a conscious product/runtime design decision.

If neither route streams:

- Investigate selected sidecar artifact provenance and upstream/provider publication path.
- Consider OpenCode `1.15.x` repin/cherry-pick only after proving the current selected sidecar cannot be repaired cheaply.

If `/global/event` streams but C# loses events:

- Fix OpenCodeAvalonia demux/apply path.

If deltas apply but UI does not update:

- Fix notification/control projection, not sidecar.

## Diagnostics-Only Refinement Slice

This follow-up implementation slice is diagnostics-only across upstream and parent code. It adds retention-proof upstream aggregate summaries, overflow-safe aggregate timing summaries for runtime receive/apply/notify, protocol probe useful-event bursts, refresh/live-merge overlap, and control render/presentation/layout/scroll checkpoints so a later DebugHost retained window can distinguish sidecar/provider, runtime streaming, and Avalonia presentation cadence without changing streaming behavior, adding smoothing, or widening public host contracts.

## Done Ledger

- [x] Captured current retained-window evidence and source-review conclusions in this plan.
- [x] Defined a three-level diagnostic tree for the next implementation pass.
- [x] Kept this slice plan-only; no product/source implementation changes.
- [x] Run docs-only validation.
- [x] Commit local task-branch handoff.
- [x] Ran max-confidence review with five read-only investigate lanes.
- [x] Updated the plan with synthesized review refinements and no product/source changes.
- [x] Commit max-confidence refinement handoff.
- [x] Ran upstream-plus-product max-confidence review with six read-only investigate lanes after clarified user requirement.
- [x] Updated the plan so one implementation phase requires both upstream/custom sidecar diagnostics and OpenCodeAvalonia diagnostics.
- [x] Commit upstream-plus-product plan refinement handoff.
- [x] Consumed upstream diagnostics commit `9dfa2e27235b110a84411d627b1fe6b5b4e396e6` in the parent worktree gitlink state.
- [x] Initially updated `OpenCodeRuntimeSidecarResolver.ExpectedForkCommit` to `9dfa2e27235b110a84411d627b1fe6b5b4e396e6` before the must-fix follow-up upstream commit.
- [x] Added DebugHost/internal-only stream diagnostics enablement via `OPENCODE_AVALONIA_STREAM_DIAGNOSTICS=1` and included diagnostic enablement/schema in shared sidecar lease identity.
- [x] Added opaque prompt/window correlation through `x-opencode-avalonia-stream-diagnostic` before prompt POST.
- [x] Added retained-window sidecar provenance, upstream chain snapshot, protocol probe, route correlation, and event-loss-tree sections with bounded arrays and insufficient classifications for dropped required evidence.
- [x] Added independent protocol probes for managed `/global/event`, filtered `/event?sessionID=<active>`, and unfiltered `/event` without reusing the mutating transcript event loop.
- [x] Updated DebugHost retained-window sanitization/list/latest/export DTOs for the new diagnostic sections.
- [x] Added focused runtime and DebugHost tests for correlation/provenance/redaction/endpoint behavior.
- [x] Updated diagnostics/current-state docs for stream-diagnostics enablement and retained-window fields.
- [x] Fixed must-fix diagnostics review findings: retained windows now own correlation/probe snapshots, upstream diagnostics are captured again after terminal refresh summary, `EventLossTree` uses adjacent-hop analysis over useful transcript events only, raw payload export is hard-disabled, stable text hashes are disabled, and DebugHost/upstream sanitizers are strict allowlists.
- [x] Updated and pushed upstream diagnostics branch from `9dfa2e27235b110a84411d627b1fe6b5b4e396e6` to `222ff86a1a8ce2a96e2412eba5380f47d60bc6bc` for queue/write-time `/event` correlation and fail-closed upstream label sanitization.
- [x] Fixed correctness re-review findings by adding payload-derived correlation to upstream `bus.publish`, `bus.global`, `global.bus`, and route-global write markers; tightened parent `EventLossTree` hop predicates to require useful/successful delta evidence; and updated the parent resolver/gitlink worktree state to upstream `8f6264705dc45a5a5449cd9b3ad99c2e2151b99c`.
- [x] Diagnosed the Windows PowerShell/UNC `debug-windows.cmd` failure as Windows Git over a `pushd`-mapped WSL checkout reporting false tracked changes while authoritative WSL Git reports parent and `upstream/opencode` clean at `8f6264705dc45a5a5449cd9b3ad99c2e2151b99c`.
- [x] Updated `OpenCodeAvalonia.SidecarEnsure` so WSL UNC or mapped WSL repo roots run repo/submodule Git checks through `wsl.exe --distribution <distro> --cd <linux-path> --exec git`, preserving the tracked-change rejection against authoritative WSL Git instead of bypassing it.
- [x] Updated Windows-local Bun workspace preparation for WSL checkouts to copy `upstream/opencode` through WSL tar with symlink dereferencing, avoiding WSL UNC reparse-point copy failures while preserving the existing Windows-local build workspace behavior for Bun.
- [x] Updated current-state/workflow docs for the WSL UNC sidecar ensure route.
- [x] Added diagnostics-only aggregate runtime/protocol/refresh-control presentation instrumentation without changing streaming behavior or public host contracts.
- [x] Updated DebugHost live diagnostics playbook for aggregate runtime summaries and control presentation/scroll checkpoints.
- [x] Fixed latest diagnostics-review gaps by adding upstream retention-proof stage summaries, parent aggregate upstream-chain/event-loss consumption, aggregate SSE receive summaries/classification, and control render-apply/fingerprint/tail-bounds diagnostics.
- [x] Updated and pushed upstream diagnostics branch from `8f6264705dc45a5a5449cd9b3ad99c2e2151b99c` to `6f849bc2a8a73fd4f00cdce1e7427fe26aa996df`.
- [x] Updated parent resolver expected commit and gitlink worktree state to upstream `6f849bc2a8a73fd4f00cdce1e7427fe26aa996df`.

## Validation Ledger

- passed: `git diff --check`.
- passed: conflict-marker scan via repository grep tool for `^(<<<<<<<|=======|>>>>>>>)` in Markdown files found no matches.
- passed: post-review `git diff --check`.
- passed: post-review conflict-marker scan via repository grep tool for `^(<<<<<<<|=======|>>>>>>>)` in Markdown files found no matches.
- passed: upstream-plus-product post-review `git diff --check`.
- passed: upstream-plus-product post-review conflict-marker scan via repository grep tool for `^(<<<<<<<|=======|>>>>>>>)` in Markdown files found no matches.
- not applicable: product build/tests for this plan-only slice.
- failed: `dotnet build OpenCodeAvalonia.sln`; C# projects compiled, then DebugHost/Zellij sample sidecar ensure invoked the upstream sidecar build and failed because local Node is `18.19.1` while Vite requires `20.19+` or `22.12+`; the build target also reset `upstream/opencode` to the parent `HEAD` gitlink during ensure, and the submodule was restored afterward to `9dfa2e27235b110a84411d627b1fe6b5b4e396e6`.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --no-restore --filter "FullyQualifiedName~StreamDiagnosticsSendsPromptCorrelationAndRetainsUpstreamSnapshotWithoutRawPrompt|FullyQualifiedName~StreamDiagnosticsLeaseUsesSeparateProcessAndProvenance|FullyQualifiedName~DiagnosticTraceWindowsRetainCompletedSubmitStreamAndRefreshWithoutRawText"`.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --no-restore --filter "FullyQualifiedName!~OpenCodeRuntimeSmokeTests"`.
- passed: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --no-restore -p:OpenCodeAvaloniaEnsureDevSidecar=false --filter "FullyQualifiedName~DiagnosticWindowEndpointsReturnRetainedWindowsWithoutLiveSnapshotCapture"`.
- passed: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --no-restore -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- failed: `dotnet test OpenCodeAvalonia.sln --no-restore -p:OpenCodeAvaloniaEnsureDevSidecar=false --filter "Speed!=Slow"`; Core, Controls, DebugHost, and Zellij SampleHost fast tests passed, Runtime fast tests had one failure in `OpenCodeRuntimeSmokeTests.SidecarGitlinkMatchesResolverExpectedCommit` because the test reads the committed parent `HEAD:upstream/opencode` gitlink, which remains `22e515ae8b2b64d766ae2fd198aa0b68eb50c71b` until this uncommitted parent gitlink change is committed.
- failed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --no-restore`; 280 passed and 11 `OpenCodeRuntimeSmokeTests` failed because `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` was missing and `SidecarGitlinkMatchesResolverExpectedCommit` reads the committed parent `HEAD:upstream/opencode` gitlink, which remains `22e515ae8b2b64d766ae2fd198aa0b68eb50c71b` until this uncommitted gitlink change is committed.
- passed: final `git diff --check`.
- passed: final conflict-marker scan for `^(<<<<<<<|=======|>>>>>>>)` in C#/Markdown/XML/project files found no matches.
- failed: first focused runtime/debug-host diagnostics test attempt run in parallel hit shared build output file locks, so it was rerun sequentially.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~Diagnostics|FullyQualifiedName~Diagnostic|FullyQualifiedName~StreamDiagnostics"`.
- passed: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "FullyQualifiedName~Diagnostics|FullyQualifiedName~Diagnostic"`.
- passed: `bun test test/diagnostic/stream.test.ts` in `upstream/opencode/packages/opencode`.
- passed: upstream commit hook `bun turbo typecheck` during upstream commit `222ff86a1a8ce2a96e2412eba5380f47d60bc6bc`.
- passed: rerun `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~Diagnostics|FullyQualifiedName~Diagnostic|FullyQualifiedName~StreamDiagnostics"` after updating resolver expected fork commit to `222ff86a1a8ce2a96e2412eba5380f47d60bc6bc`.
- passed: must-fix follow-up `git diff --check`.
- passed: must-fix follow-up conflict-marker scan for `^(<<<<<<<|=======|>>>>>>>)` in C#/Markdown/TypeScript files found no matches.
- passed: correctness follow-up `bun test test/diagnostic/stream.test.ts --timeout 30000` in `upstream/opencode/packages/opencode`.
- passed: correctness follow-up `bun run typecheck` in `upstream/opencode/packages/opencode`.
- passed: upstream pre-push hook `bun turbo typecheck` when pushing `origin/avalonia/stream-root-diagnostics` to `8f6264705dc45a5a5449cd9b3ad99c2e2151b99c`.
- passed: correctness follow-up `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~DiagnosticEventLossTree"`.
- passed: correctness follow-up parent `git diff --check`.
- passed: correctness follow-up upstream `git diff --check`.
- failed: correctness follow-up `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~DiagnosticEventLossTree|FullyQualifiedName~SidecarGitlinkMatchesResolverExpectedCommit"`; the eight `DiagnosticEventLossTree` tests passed, but `SidecarGitlinkMatchesResolverExpectedCommit` failed because it reads committed parent `HEAD:upstream/opencode`, which remains `22e515ae8b2b64d766ae2fd198aa0b68eb50c71b` until the out-of-scope parent handoff commit records the updated gitlink.
- passed: WSL preflight before the Windows UNC fix showed the parent worktree and `upstream/opencode` submodule clean, with submodule `HEAD` at `8f6264705dc45a5a5449cd9b3ad99c2e2151b99c`.
- failed as reproduced: `powershell.exe -NoProfile -Command "Set-Location -LiteralPath '//wsl.localhost/Ubuntu-24.04/home/operator/source/repos/worktrees/OpenCodeAvalonia-stream-root-diagnostics-plan'; .\debug-windows.cmd"` reported the UNC/CMD warning, then `[OpenCode dev sidecar] upstream/opencode has tracked local changes...`.
- passed: `dotnet build tools/OpenCodeAvalonia.SidecarEnsure/OpenCodeAvalonia.SidecarEnsure.csproj` after the WSL Git routing change.
- partial/progress: first Windows UNC rerun after WSL Git routing passed the false dirtiness check and reached Windows-local Bun workspace copy, then failed on WSL symlink/reparse-point copy for `sdks/vscode/images/button-light.svg`.
- passed: `dotnet build tools/OpenCodeAvalonia.SidecarEnsure/OpenCodeAvalonia.SidecarEnsure.csproj` after the WSL tar workspace copy change.
- timed out after success point: rerun of `powershell.exe -NoProfile -Command "Set-Location -LiteralPath '//wsl.localhost/Ubuntu-24.04/home/operator/source/repos/worktrees/OpenCodeAvalonia-stream-root-diagnostics-plan'; .\debug-windows.cmd"` used WSL Git, built and smoke-tested `opencode-windows-x64` and `opencode-windows-x64-baseline` as `1.14.24-avalonia.dev`, wrote the dev sidecar stamp, refreshed the app-local `opencode.exe`, built DebugHost with `0` warnings/errors, and reached `Launching DebugHost with diagnostics on http://127.0.0.1:51234/debug/health`; the command then exceeded the 300s harness timeout because the launcher waits for the GUI process.
- passed: stopped the validation-launched `OpenCodeAvalonia.DebugHost` process after the successful launch point.
- passed: WSL post-validation parent/submodule status check showed only the intended parent code/docs/plan edits and a clean `upstream/opencode` at `8f6264705dc45a5a5449cd9b3ad99c2e2151b99c`.
- passed: final `dotnet build tools/OpenCodeAvalonia.SidecarEnsure/OpenCodeAvalonia.SidecarEnsure.csproj`.
- passed: final `git diff --check`.
- passed: final conflict-marker scan `git grep -n -E '^(<<<<<<<|=======|>>>>>>>)' -- '*.cs' '*.md' '*.cmd' '*.csproj'`.
- failed then fixed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --no-restore --filter "FullyQualifiedName~DiagnosticsRecordAppliedStreamingDeltaCadenceWithoutRawText|FullyQualifiedName~DiagnosticTraceDeltaReceiveStateUsesAggregatesWhenRawEventsDrop|FullyQualifiedName~DiagnosticEventLossTreeAcceptsUsefulRouteProbeEvidence"` initially failed because the reflected test helper used the pre-refinement `RecordDiagnosticTraceEvent` parameter count.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --no-restore --filter "FullyQualifiedName~DiagnosticsRecordAppliedStreamingDeltaCadenceWithoutRawText|FullyQualifiedName~DiagnosticTraceDeltaReceiveStateUsesAggregatesWhenRawEventsDrop|FullyQualifiedName~DiagnosticEventLossTreeAcceptsUsefulRouteProbeEvidence"`.
- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --no-restore --filter "FullyQualifiedName~DiagnosticsCapturePresentationAndTranscriptScrollCheckpoints"`.
- failed then fixed: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --no-restore --filter "FullyQualifiedName~DiagnosticWindowEndpointsReturnRetainedWindowsWithoutLiveSnapshotCapture"` initially failed to compile because the DebugHost test fixture used the pre-refinement `OpenCodeControlDiagnosticSnapshot` constructor.
- passed: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --no-restore --filter "FullyQualifiedName~DiagnosticWindowEndpointsReturnRetainedWindowsWithoutLiveSnapshotCapture"`.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`.
- passed: aggregate-refinement final `git diff --check`.
- passed: aggregate-refinement conflict-marker scan via repository grep tool for `^(<<<<<<<|=======|>>>>>>>)` in C#/Markdown/XAML/project/JSON files found no matches.
- blocked: initial upstream focused test from submodule root via `bun test packages/opencode/test/diagnostic/stream.test.ts` refused to run from the repository root because upstream config points root test scans at `do-not-run-tests-from-root`; reran from `packages/opencode`.
- passed: latest upstream aggregate tests via `bun test test/diagnostic/stream.test.ts` from `upstream/opencode/packages/opencode`; 8/8 passed.
- passed: upstream pre-push hook `bun turbo typecheck` during `git push origin avalonia/stream-root-diagnostics`; 13/13 typecheck tasks succeeded. Warning only: Bun `1.3.14` differs from expected `1.3.13`.
- passed: focused runtime aggregate diagnostics via `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~DiagnosticTraceDeltaReceiveStateUsesAggregatesWhenRawEventsDrop|FullyQualifiedName~DiagnosticEventLossTreeUsesUpstreamAggregateSummariesWhenRawEventsOverflow"`; 2/2 passed.
- passed: focused control render diagnostics via `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~DiagnosticsCapturePresentationAndTranscriptScrollCheckpoints"`; 1/1 passed.
- passed: focused runtime diagnostics via `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~Diagnostics"`; 11/11 passed.
- passed: focused DebugHost diagnostics via `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "FullyQualifiedName~DiagnosticWindowEndpointsReturnRetainedWindowsWithoutLiveSnapshotCapture|FullyQualifiedName~DiagnosticsSnapshotRedactsTextPathsAndToolInputsByDefault|FullyQualifiedName~DiagnosticsLogExportRedactsBearerToken|FullyQualifiedName~DiagnosticsLogExportRedactsStructuredPathFieldsWhenPathInclusionIsDisabled|FullyQualifiedName~DiagnosticsLogExportPreservesStructuredPathFieldsWhenPathInclusionIsEnabledButRedactsToken"`; 5/5 passed.
- failed then passed: parallel focused Controls run hit an Avalonia/MSBuild PDB file lock while other test projects built the same Controls assembly; isolated rerun via `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptScroll|Risk=TranscriptRendering"` passed 24/24.
- failed before parent commit: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` had one `SidecarGitlinkMatchesResolverExpectedCommit` failure because the test reads committed `HEAD:upstream/opencode`, which remained `8f6264705dc45a5a5449cd9b3ad99c2e2151b99c` until the parent handoff commit records the new gitlink; all other matching projects/tests in that run passed.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`; 15/15 matching Controls tests passed, other projects had no matching tests.
- passed after parent commit `440fc4b`: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`; Core 15/15, Runtime 289/289, Controls 213/213, DebugHost 22/22, ZellijSampleHost 60/60 passed.
- passed: latest `git diff --check`.
- passed: latest conflict-marker scan via `git grep --untracked -n -E '^(<<<<<<<|=======|>>>>>>>)' -- . ':!upstream/opencode'` found no matches.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it in this slice | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Live sidecar proof | Identifying the exact first loss point | User/operator reruns DebugHost after diagnostics implementation | Current task explicitly excludes live sidecar artifact proof unless a compatible route exists without broad environment mutation | Focused fake-server/runtime, DebugHost, and upstream unit/typecheck validation ran; live proof remains blocked | User scoped out live proof | Blocked | Run DebugHost after the selected current-RID diagnostic sidecar is rebuilt from `6f849bc2a8a73fd4f00cdce1e7427fe26aa996df`, send a streaming prompt, and export `/debug/diagnostic-windows/latest` |
| Upstream vs product fix choice | Deciding whether to repair sidecar global bridge or add per-session transcript stream | Evidence from `/global/event` versus `/event` comparison | Current evidence lacks direct `/event` comparison | Use three-level diagnostic tree | Not decided | Open | Decide after next retained-window proof |
| Upstream submodule initialization and fetchability | Same-phase upstream/custom sidecar instrumentation | Upstream branch/commit and fetchability proof | Earlier read-only planning could not initialize/edit/push upstream | Upstream workflow ran in the assigned parent worktree | Required by clarified scope | Cleared | Upstream branch/submodule are at pushed and fetchable commit `6f849bc2a8a73fd4f00cdce1e7427fe26aa996df`; no further action for this ledger item |
| Sidecar artifact provenance | Proving running artifact matches checked source | Current-RID instrumented sidecar provenance/artifact metadata | Plan-only slice cannot run sidecar/build/proof | Add mandatory provenance and artifact gate | Required by clarified scope | Open | Build/ensure and prove instrumented current-RID artifact in implementation phase |
| Provider-generation timing | Separating provider service buffering from sidecar-observed provider stream | Provider-owned generation timing metadata | Even sidecar instrumentation can only prove what the sidecar observes at the provider-stream boundary | Avoid provider service timing claims unless later provider-owned metadata exists | Not requested | Deferred | Claim only sidecar-observed provider stream boundary unless provider-owned proof exists |
| Live repro/export | Proving first observable loss point for the real scenario | User/operator reruns DebugHost and exports latest retained window | Plan-only slice cannot run the later instrumented app/provide live credentials | Plan requires retained-window proof and classifies missing proof as blocked/insufficient | Required by clarified scope | Deferred | Run DebugHost after implementation and export latest window |
| Local sidecar build toolchain | Building/proving current-RID instrumented custom sidecar | Node `20.19+` or `22.12+` for the Vite sidecar Web UI build | Current environment reports Node `18.19.1`; Vite build fails with `crypto.hash is not a function` | Focused fake-server/runtime, DebugHost endpoint, upstream unit, and upstream typecheck validation ran; live artifact proof remains blocked | User explicitly scoped live proof out unless compatible route exists without broad environment mutation | Blocked for live artifact proof only | Provide a compatible Node runtime, rebuild/ensure sidecar from `6f849bc2a8a73fd4f00cdce1e7427fe26aa996df`, set `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`, and rerun `Risk=RuntimeSidecar`/live DebugHost proof |
| Windows UNC sidecar ensure | Running `debug-windows.cmd` from Windows PowerShell at the WSL UNC task worktree | Authoritative clean-check and Windows-local sidecar build path | Windows Git over the mapped WSL checkout reports false tracked changes and cannot reliably handle WSL symlink/reparse-point assets | Route Git checks and upstream copy through WSL while preserving the clean-check | Required by this follow-up | Cleared | The exact Windows UNC launcher command now builds/smoke-tests the dev sidecar, builds DebugHost, and reaches the GUI launch wait point |
