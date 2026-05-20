# Streaming Root-Cause Diagnostics Plan

Date: 2026-05-20

Branch: `ai/stream-root-diagnostics-plan`

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-stream-root-diagnostics-plan`

Status: max-confidence reviewed; ready for a separate implementation prompt.

## Goal

Add top-to-bottom metadata-only diagnostics in a later implementation pass so the next DebugHost repro can identify exactly where live assistant streaming disappears.

The goal is not to add smoothing, typewriter presentation, or UI workaround behavior. The goal is to prove, with one live repro, whether the missing live deltas are caused by OpenCodeAvalonia route choice/demux, sidecar process/workspace topology, sidecar event publication/bridge behavior, selected artifact drift, or provider/upstream buffering.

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

## Three-Level Diagnostic Tree

The next implementation should instrument the following tree deeply enough that one repro selects a leaf or marks a leaf as unknowable without upstream/provider instrumentation.

### Level 1: Which event route has the stream?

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

### Level 2: If `/global/event` is missing useful events, why?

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

Recommended product-side components:

1. `StreamingProtocolProbe` or similarly narrow internal runtime component.
   - Starts only when DebugHost or an explicit internal diagnostic option enables protocol probing; do not broaden normal runtime diagnostics by default.
   - Subscribes to direct filtered `/event?sessionID=<active>` and, when needed and safe, bounded aggregate unfiltered `/event` in parallel with managed `/global/event`.
   - Starts before prompt POST whenever possible and classifies late probe startup as `insufficient/subscription-race`.
   - Records metadata only.
   - Does not mutate transcript or change product behavior in the first pass.

2. Extended retained-window DTOs.
   - Add `ProtocolProbe` / `RouteCorrelation` / `EventLossTree` sections.
   - Keep all arrays bounded with overflow counters.
   - Mark classification as `insufficient` when overflow drops required evidence.

3. Sidecar provenance correlation.
   - Record a safe allowlisted projection of selected sidecar identity, artifact kind, expected fork commit, version label, and opaque launch/process label if already available.
   - Do not expose auth tokens, raw paths, resolver descriptions, executable paths, endpoint URLs, query strings, lease fingerprints, provider/model/account values, request/response bodies, or raw payloads.

4. DebugHost retained-window export.
   - Include the new diagnostic sections in latest/list/export endpoints.
   - Add canaries for path/token/provider/model/prompt/payload redaction.

5. Optional upstream/source diagnostics only if required by proof.
   - If product-side proof shows sidecar global bridge failure, the next separate task may add upstream/custom sidecar diagnostics or tests around `Bus.publish -> GlobalBus -> /global/event`.

## Validation Plan For Later Implementation

Mechanics tests:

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

- Runtime retained-window JSON canary for raw path, route URL, query, auth header, bearer/basic token, request/response body, raw SSE payload, prompt text, model output, provider/model/agent id, tool input, file name, and URI-escaped/hash-shaped variants.
- DebugHost latest/list/export canaries for the same values.
- Overflow tests proving evidence becomes `insufficient` instead of overconfident.

Repo validation route after implementation:

- Run the focused runtime diagnostics/probe tests.
- Run the focused DebugHost retained-window endpoint/redaction tests.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- Run matching slow `Risk=<area>` tests when the touched runtime/sidecar path maps to a documented risk group.

Live proof:

- Run DebugHost against the repo-selected current-RID custom sidecar.
- Reproduce the issue once.
- Export latest retained diagnostic window.
- The window must identify one of the three-level leaves or explicitly mark the missing proof.

Expected final wording after live proof:

> In this retained DebugHost window, `/global/event` saw `<summary>`, `/event` saw `<summary>`, the prompt/refresh/event routes matched `<process/workspace/session facts>`, and the first loss point was `<leaf>`. This identifies the OpenCodeAvalonia/sidecar boundary for the next fix; provider-generation timing remains unclaimed unless sidecar/provider metadata proves it.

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

## Done Ledger

- [x] Captured current retained-window evidence and source-review conclusions in this plan.
- [x] Defined a three-level diagnostic tree for the next implementation pass.
- [x] Kept this slice plan-only; no product/source implementation changes.
- [x] Run docs-only validation.
- [x] Commit local task-branch handoff.
- [x] Ran max-confidence review with five read-only investigate lanes.
- [x] Updated the plan with synthesized review refinements and no product/source changes.
- [x] Commit max-confidence refinement handoff.

## Validation Ledger

- passed: `git diff --check`.
- passed: conflict-marker scan via repository grep tool for `^(<<<<<<<|=======|>>>>>>>)` in Markdown files found no matches.
- passed: post-review `git diff --check`.
- passed: post-review conflict-marker scan via repository grep tool for `^(<<<<<<<|=======|>>>>>>>)` in Markdown files found no matches.
- not applicable: product build/tests for this plan-only slice.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it in this slice | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Live sidecar proof | Identifying the exact first loss point | User/operator reruns DebugHost after diagnostics implementation | This slice is plan-only and no implementation/experiment is allowed | Plan adds diagnostics so next repro selects a leaf | User requested plan before compact | Deferred | Implement diagnostics in a later task, then rerun DebugHost |
| Upstream vs product fix choice | Deciding whether to repair sidecar global bridge or add per-session transcript stream | Evidence from `/global/event` versus `/event` comparison | Current evidence lacks direct `/event` comparison | Use three-level diagnostic tree | Not decided | Open | Decide after next retained-window proof |
| Sidecar artifact provenance | Proving running artifact matches checked source | Current-RID sidecar provenance/artifact metadata | Plan-only slice cannot run sidecar/build/proof | Add provenance correlation diagnostics | Not decided | Open | Capture provenance in next repro |
| Provider-generation timing | Separating provider buffering from sidecar event publication | Sidecar/provider timing metadata | Runtime-only evidence cannot prove provider generation timing | Avoid provider claims unless later metadata exists | Not requested | Deferred | Keep provider timing out of final claims unless instrumented |
