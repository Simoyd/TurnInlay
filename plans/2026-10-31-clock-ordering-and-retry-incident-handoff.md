# Clock ordering and retry incident — deferred investigation handoff

Date: 2026-10-31
Evidence updated: 2026-11-01
Status: **Deferred investigation record (unversioned); evidence handoff, not an implementation plan.**

## User direction and scope

Document the symptoms, established evidence, limitations, and broad repair/qualification direction so work can resume after a major update. Do not prescribe exact fixes, architecture, schema, helpers, test seams, or a phased implementation inventory. The resuming owner must inspect the updated code and select the smallest current-scope solution then.

The current task is documentation only. Clock tolerance is explicitly deferred until after the user-directed major update and a later resumption request. This record does not authorize that update, product changes, machine clock changes, publication, or reopening accepted retry-UI QA.

## At a glance: three distinct issues

| Issue | Established finding | State when this record was written |
| --- | --- | --- |
| Original Windows provider response stops | Streaming connections repeatedly failed around 15 minutes; five retries restarted generation before final failure. | Exact reset origin unresolved; not repaired by the retry-UI change. |
| Misleading transcript | Partial reasoning from multiple attempts appeared continuous, with no clear retry/exhaustion explanation; saved errors were omitted by the adapter. | Retry-transparency source and local Linux QA accepted; Windows build/deployment/manual proof not run. |
| Clock-sensitive ordering discovered during QA | Backward Linux/WSL realtime steps exposed inherited identifier/message ordering, actual retry-marker misordering, and a reachable later-prompt selection failure. | Stable-time revalidation passed after synchronization; backward-clock tolerance was not implemented and is deferred until after the major update. |

These are related investigation history, **not one proven root cause**. There is no evidence that clock movement caused the original Windows connection resets, that the model simply needed a larger token budget, or that every later QA stall had the same cause.

## Evidence anchor

- Parent source/accepted local handoff before this note: `edfc3991b82cebd4bd177381e1b1267e0a4c872c`.
- Selected sidecar source: `86706faf99be0d88087172eb833a4a652208ee80`.
- Existing execution record: [Retry and failure transcript clarity](2026-10-08-retry-failure-transcript-ui-plan.md), especially sections 13–17. Preserve it as historical evidence; this handoff does not rewrite its implementation choices as requirements for the upcoming update.
- Unknowns to retain: exact provider-reset origin, attribution of every old liveness failure, durability/order design appropriate after the update, and a safe end-to-end clock-injection test route for the updated artifact.

The original installed Windows package recorded parent `696bf3331a9ab5553e1ea9221bf5125dadbc5dd0` and selected upstream `37e427b685128cc3068282d1956699df9c0bd121`. The pre-change investigation baseline was parent `968fadf12ee915325966e1815009ca30ae2ff39c` / upstream `b751f7c152e8a6cbf8fd171769ba5419d65531fb`: the relevant parent difference was the sidecar source pin, and the upstream difference was workflow-file removal, not the traced runtime mechanism. This establishes source applicability, not independent attestation of the installed executable.

## Original symptoms and Windows incident evidence

### What the operator saw

- A Windows-hosted workspace in the packaged Zellij SampleHost's **v0.1 Windows sidecar profile** produced a long list of `Thought` rows, often roughly 30–40 seconds each with some millisecond rows.
- The activity then stopped without an obvious final answer or human-readable failed/stopped explanation. The operator entered `continue?`, then later `continue again I guess?`, to get more activity.
- The next reasoning appeared to continue the same long assistant block, concealing that the sidecar had restarted provider requests internally.
- Expanding the reasoning headings showed no additional readable explanation.
- A later screenshot contained `Patch — Error` followed by more thoughts. The matching assistant ultimately had APIError; its two patch-tool failures were stored as `Tool execution aborted`. That does not establish that the patch caused the provider reset or that prior filesystem effects were rolled back.
- The header showed approximately `595K (57%)` context usage. This looked like a potential token-budget problem, but it was not an output-budget reading.

### What the persisted evidence established

The investigation matched visible reasoning headings and both short continuation prompts against the profile's ordinary messages/parts and log. Evidence locations, with personal path components omitted:

```text
%LOCALAPPDATA%\OpenCodeAvalonia\v0.1\environment-metadata.json
%LOCALAPPDATA%\OpenCodeAvalonia\v0.1\shell-state.json
%LOCALAPPDATA%\OpenCodeAvalonia\v0.1\sidecar-state\data\opencode.db
%LOCALAPPDATA%\OpenCodeAvalonia\v0.1\sidecar-state\data\log\opencode.log
```

Saved failed assistant messages had `APIError`, message `Connection reset by server`, metadata code `ECONNRESET`, and `isRetryable: true`; the log's underlying error said the socket connection was closed unexpectedly. There was no normal `finish` reason or completed `step-finish` usage record. Specifically, these were not recorded as `finish: length` / output-limit errors. The normalized phrase “by server” is OpenCode's generic mapping of the socket error, **not proof identifying the component that closed the connection**.

The following times are UTC on **2026-10-08**, starting at each long reasoning-only provider phase, not its earlier tool work:

| Run | First provider attempt | Terminal error | Attempts | Total phase duration | Final attempt duration |
| --- | --- | --- | --- | --- | --- |
| Before first manual continuation | 12:57:15 | 14:16:39 | 6 | About 79.4 minutes | 901.526 seconds |
| After `continue?` | 14:45:36 | 16:16:50 | 6 | About 91.23 minutes | 901.558 seconds |
| After `continue again I guess?` | 17:55:06 | 19:26:18 | 6 | About 91.2 minutes | 901.480 seconds |

Most attempt-start intervals matched about 15 minutes plus the existing increasing retry delay; one attempt in the first run failed much earlier. Retries were not five immediate errors at the end: they streamed more reasoning on fresh attempts. There were six step-starts per failed assistant, matching an initial request plus the existing five-retry policy.

The saved requests used OpenAI / `gpt-6-astra`, variant `max`, agent `design`; the profile's OpenAI authentication type was OAuth and logs selected the AI-SDK runtime. The source's ordinary OAuth path routes to the Codex backend. This does not independently establish every deployed transport setting or a particular gateway's timeout. The screenshot's `High` label must not replace the saved per-request `max` fact; no separate picker defect was proved here.

No hard-coded approximately 900-second cutoff was found in the traced provider/session paths, and the inspected profile configuration had no explicit provider timeout. The traced HTTP wrapper instead had five-minute header/inter-chunk inactivity defaults, an optional configured whole-request timeout, and Bun fetch `timeout: false`. Continuous reasoning near the failure makes inactivity a poor match. A fixed provider/gateway/intermediary duration boundary is a leading hypothesis; a local transport/runtime issue or other effective configuration remains possible. **Exact origin is unknown.** No raw HTTP credential-bearing capture or Windows process execution was performed.

### What was retained, and what “continue” meant

- The processor reused one assistant message while retrying. It restarted `llm.stream` with the original turn input rather than appending the failed attempt's newly accumulated reasoning to that request.
- On a later manual continuation, the inspected history-conversion path omitted these API-error assistant messages. Earlier successful conversation/tool records and already saved files remained available under normal history/compaction rules; unfinished reasoning was not a continuation checkpoint.
- This is a verified client/request behavior, not visibility into provider-internal cognition or caching. There was no evidence the attempts accumulated uninterrupted provider reasoning.
- The three failed assistants eventually contained 267 / 298 / 349 reasoning parts. Their nonempty readable texts were **260 / 292 / 343 heading-only summaries**, respectively; the remainder were empty. None had a further readable body beneath the heading. Some parts carried opaque encrypted provider metadata, not a readable hidden paragraph the UI could disclose.
- Failed messages' zero usage counters meant the normal completion/usage event was absent, not zero work, zero tokens or zero charge. The `595K` header matched the preceding successful step's 595,274 total tokens and concerned context usage, not remaining output/reasoning capacity.

Direct SQLite/WAL access from Linux initially failed with an I/O error. The investigation used a read-only checkpointed main-database view and log corroboration; it did not claim an atomic live WAL snapshot. Later reads observed more completed evidence. No full transcript, private database, credential, encrypted blob or account record is embedded in this handoff.

## What the retry-transparency work changed — historical context

Before the change, Runtime's `ParseMessageInfo` ignored saved `info.error`, and retry parts were treated as protocol-only. A busy-run `session.error` could set `LastError` without a transcript notice. Idle did not simply erase the error; the ordinary mounted Zellij pane did not reliably expose it. Reasoning `Thought` only denoted part timing, not successful completion.

The accepted local candidate now persists retry boundaries through the existing ordinary part mechanism, normalizes saved errors, separates visible attempts, and renders retry and failed/stopped/interrupted notices. It distinguishes tool errors from provider failures and preserves history reopening. It did **not** increase retry counts, resume interrupted computation, change provider timeout policy, fix the network cutoff, or repair backward-clock ordering.

The original retry UI plan is the exact execution record for that completed unit. Its internal choices are **not prescribed architecture for the upcoming major update**. The current source names below are wayfinding aids only.

## Clock problem discovered during Linux/WSL QA

### Actual observations

- Tests occasionally produced reversed reasoning order (`two`, `one` instead of `one`, `two`). An actual selected-sidecar exhaustion check later observed retry markers **`[2,3,4,5,1]` instead of `[1,2,3,4,5]`**.
- Some tests admitted a later prompt but did not observe the expected next assistant/provider request. Runtime displayed Running / Starting response despite a prior completed or aborted response. A separate Task parent/child test stalled during completion of its first chain; it was not necessarily the same later-prompt failure.
- Native observations measured backward realtime steps of roughly **2.6–2.7 seconds**, recurring around **32 seconds** apart. One initial 15-second observation recorded a 2643.115479ms reversal; subsequent observations recorded additional reversals. Test-duration output even became negative on one Bun invocation.
- Read-only probes of the actual identifier generator emitted a lexically lower next ID across a real clock reversal. A model-turn fixture using actual timestamps sampled across another reversal selected no target for a later-admitted user. These establish a reachable mechanism; they do not canonically attribute every earlier smoke failure.
- Several exact reruns and then the cumulative suites passed. Those passes did not erase the actual ordering failure or prove tolerance while the host was still jumping.

Relevant test names at this snapshot:

- `session.processor effect tests reset reasoning state across retries` in upstream `test/session/processor-effect.test.ts`.
- `CustomSidecarRetryFactsSurviveLiveGetAndReattach`: all four success/exhausted/interrupted/stopped cases, including fresh attach and the next independent prompt.
- `CustomSidecarArtifactStopsFourExternalReadsAndAdvancesLaterRequests`.
- `CustomSidecarArtifactProvesExactTaskReceiptResumeIsolationAndPagination`: the earlier failure followed release of child follow-up, before the second parent prompt.

These are evidence entry points, not a mandatory future file/test inventory. Existing diagnostics deliberately retain only canonical identities/relationships/order/status and classified provider counts, not private bodies or credentials. A `204` prompt response confirms admission, not provider execution; `Starting response` is a Runtime presentation state, not proof that the sidecar is busy. Provider counts in those fixtures include title generation, so a total of two is not necessarily two main turns.

### Source mechanism at the recorded pre-update snapshot

1. Upstream generated sortable IDs from wall-clock milliseconds plus a counter; moving backward reset the counter and could produce a lower next ID. Both legacy and schema implementations had this behavior.
2. User/assistant creation times were also taken from wall time. Message hydration/model history sorted by **creation time first, ID second**. Increasing IDs alone therefore could not rescue a later message with an earlier creation timestamp.
3. Pending external prompts were selected after the most recent terminal response in that reconstructed order. A later-admitted user could sort before that boundary and disappear from the selected next work. This is work selection, not merely a visual sort problem.
4. Ordinary parts were hydrated in part-ID order. A backward-generated retry part could appear after subsequent parts. Runtime and Controls consumed that canonical order, potentially missegmenting attempts and using the wrong last marker for exhaustion wording.
5. The .NET adapter already clamped its own process-local generated message timestamps against backward movement, but upstream message times/part IDs and separate process lifetimes remained independent. The observed failure is not solved by pointing to that one guard.

Source/history inspection found the ID generators, prompt creation times, timestamp-first message comparator, part ordering, model-turn selection and Runtime ordering predated the retry-UI task. The new informational markers made this existing dependency visible in the requested retry presentation. No independently demonstrated task-caused scheduler defect was identified. A possible Runner idle-publication failure had been considered during investigation, but its trigger was **not observed**; it is not an adopted cause or repair direction.

### Why synchronization helped without repairing the application

After the user synchronized time, a single bounded revalidation on **2026-10-31** sampled Linux realtime against monotonic time for **120.003090736 seconds**, collecting **23,561 samples** across both test routes. It observed **zero backward realtime steps**; maximum sample gap was about 10.57ms. The original processor ordering case **passed** once and all six named sidecar cases **passed** once, with original assertions and no retry-to-green or code changes.

The retry-UI unit was then accepted locally under stable-time operation. Earlier broader proof remained applicable on unchanged source: upstream 402 passed / 2 existing skips, fast 2,601 passed / 8 existing skips, all-slow 64 passed, exact-sidecar group 79 passed, and normal/narrow rendered plus mounted-host checks. Full commands, artifact hashes, failures and qualification are in sections 13–17 of the existing record.

The 120-second observation proves **no backward jumps observed in that window**, not permanent clock stability, exact UTC accuracy, tolerance of future jumps, or causation of every earlier stall. The new user concern is specifically to make correctness survive minor clock discrepancies; synchronization is not an application-level remedy for that concern.

## 2026-11-01 addendum — recurrence during memory-repair validation

The user requested that the later memory-repair experience be added here for the deferred clock work. This is additional incident evidence, not a resumption of clock implementation or a revision of the earlier retry-UI acceptance.

### Candidate and measurement

- Parent memory/lifecycle repair: `71200a936fdf323b88939401c2cdf447bf8723d6`, based on `22b5f1b6f57a8416a96a2ef5e40b11c35776c128`. The runs exercised that repair's product source before its local commit; subsequent changes were evidence/docs and test-oracle formatting, not product behavior.
- Selected upstream remained **`86706faf99be0d88087172eb833a4a652208ee80`**, the same source as the earlier clock investigation. The Debug `linux-x64` artifact was `1.18.31-avalonia.dev`, built with Bun 1.3.14; executable SHA-256: `3eb812f8a4e9656db5be3ce3157a8050a56b1f5aeb96e343470261aa6ebc7284`.
- Full repair evidence and failure history are in [SampleHost memory, lifecycle, and redundant-work repair](2026-11-01-samplehost-memory-lifecycle-repair-plan.md#execution-record-2026-11-01). That task changed parent lifecycle/event/projection ownership, not upstream clock/ID behavior or the host clock.
- A one-shot native Python probe sampled `time.time_ns()` against `time.monotonic_ns()`, sleeping approximately 10ms between samples, concurrently with the third full slow run. It ran for **360.008556171 monotonic seconds**, collected **34,050 samples**, and observed **11 backward realtime steps**. The largest was **1,746,184,987 ns (about 1.746 seconds)**; the maximum sampling gap was about **12.301ms**.

Only **Linux/WSL realtime** was sampled. Windows-host time, host/guest offset, synchronization service behavior, and the source of the corrections were not measured. The retained observation is aggregate output, not a per-jump trace aligned to individual test events. Thus the run establishes recurrence and co-occurrence with stalls, **not that host synchronization caused the steps or that any particular step caused a particular stall**. Neither the measured magnitude nor the sample cadence defines a supported clock-tolerance threshold.

### What failed, and what subsequently passed

The normal solution build **passed** with zero warnings/errors; the canonical fast suite **passed twice**, each with **2,773 passes and eight existing skips**. Full slow runs used `bash scripts/run-slow-tests-with-sidecar.sh`, which provisioned/verified the exact app-local artifact. No official/ambient/source-launch fallback was used.

| Full slow attempt | Runtime result | Remaining route / qualification |
| --- | --- | --- |
| First | **failed**: 42 passed, one failed — approved-read wait in `CustomSidecarArtifactRejectsFourExternalReadsAndAdmitsSameSessionSuccessor`. | Controls **passed** 21/21; full command returned failure. Exact failing case then **passed** unchanged in isolation. |
| Second | **failed**: 41 passed, two failed — `CustomSidecarArtifactCompactionReleasesStopAndConvergesAuthoritativeHandoff` and `SupportedSidecarArtifactInjectsStagedContextIntoNextProviderRequestOnly`. | Controls started; the unchanged 360-second whole slow-phase watchdog **timed out**. Both exact cases then **passed** unchanged together. |
| Third, concurrent clock probe | **failed**: 40 passed, three failed — all three names above. | Controls started; the 360-second phase **timed out** again. This was the run with the eleven observed backsteps. Further unchanged full-suite retries stopped. |

The failures reached different boundaries:

- **Approval/read:** after approving one of four pending external reads, the wait required both three remaining authoritative requests and the approved file's output. The reported state was `WaitingForApproval`, with two messages and four tools. That state is not itself a failure while other requests remain; the saved failure summary does not distinguish which conjunct was missing.
- **Compaction:** the second full run admitted the later prompt but did not observe an assistant owned by it; Runtime showed `Running / Starting response`. The third failed earlier, waiting for the held compaction request to reach the local provider. These must not automatically be classified as the same selection failure.
- **Staged context:** the second full run did not observe a matching second main-turn provider request; two total requests were captured, which can include title generation. The third failed waiting for the first turn to become Ready. The narrower first/second-turn distinction must survive later diagnosis.

One independent test-oracle issue was corrected: concurrent read approvals need not follow the provider's file-array order. The reject and stop/advance tests now correlate expected output with the **actually approved tool-call ID**, retaining assertions that unapproved files did not execute. Their exact pair **passed** after correction. The reject case nevertheless failed again in the third full run, so this correction is **not** an explanation for all observed stalls. Product permission behavior was not altered to make the tests pass.

Targeted independent source verification of the memory repair found no material issue in its changed observer ordering, delta coalescing, duplicate-idle handling, or replacement-only projection assumptions. That is bounded source evidence, not proof that those changes cannot contribute to a runtime failure. Isolated passes, a clean review, and fast-suite success do not supersede the failed cumulative route.

### Lessons to carry into the later clock work

- The earlier successful synchronization window was not permanent stability: backward movement recurred during a later task on the same selected upstream source. Keep synchronization as an operational mitigation, not the application's clock-tolerance fix.
- Use these approval, compaction and staged-context cases as additional reproduction leads. Establish the exact failed boundary—admission, work selection, provider entry, tool completion, event reduction, or presentation—rather than inferring execution from `204`, Ready, `Starting response`, or a total provider-request count.
- Observe wall time and monotonic elapsed time across the actual test/work interval. A short preflight with no observed jump cannot certify the rest of a long run. If per-stall attribution is required, capture bounded, sanitized event-relative timing; the aggregate probe above is insufficient for it. This does not select a monitoring service or new diagnostic protocol.
- Keep independent monotonic test/watchdog supervision when qualifying backward, forward, and repeated corrections. Do not repair an ordering/selection defect by increasing retry counts or timeouts, dropping assertions/events, or repeatedly running until green. No watchdog or product limit was changed during this task.
- Reassess the updated producer and downstream consumers after the separately authorized major update. The earlier proven timestamp/ID mechanism remains a lead; this addendum contains no new ID-order reproduction or end-to-end causal demonstration for the 2026-11-01 stalls, and selects no clock service, schema, migration, or ordering algorithm.

**Current consequence:** memory-repair implementation is locally committed, but full slow/current-RID acceptance remains **blocked** pending a stable-host rerun and resolution of any persisting stalls. Windows remeasurement is **not run**. No additional clock experiment, clock-setting change, product repair, deployment or provider run was performed for this documentation update.

## Pre-update source landmarks — evidence, not a change list

Paths below are relative to the repository at the anchored commits. Re-discover ownership after the major update; line numbers, package boundaries and APIs may no longer apply.

| Concern | Landmarks and what they showed |
| --- | --- |
| ID allocation | `upstream/opencode/packages/opencode/src/id/id.ts` and `upstream/opencode/packages/schema/src/identifier.ts`; wall-time-dependent counter/prefix behavior. Supplied IDs and separate allocators mean process-local generation is not universal order authority. |
| Prompt creation and selection | `upstream/opencode/packages/opencode/src/session/prompt.ts`; `message-v2.ts` functions `compareHydratedMessagePhysicalOrder` / `modelTurn`. Timestamp-first sorting and selection after a final boundary explain the reached omitted-target condition. |
| Persistence and history | `upstream/opencode/packages/core/src/session/{sql,projector}.ts`, ordinary page/exact readers, and compaction/fork/import consumers. Storage, returned JSON and event facts must agree on whatever chronology the updated system uses. |
| Existing ordering information | The recorded core event path already assigned a durable aggregate sequence, while V1 imports could directly insert rows. This is an inspection lead only: no decision to reuse/expose that sequence, migrate to V2, add fields, or derive all history from earliest available events has been made. |
| Runtime ordering | `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.Windowing.cs` (`ComparePhysicalPosition`) and `OpenCodeRuntimeSession.cs` (`GetPartInsertIndex`, `CreateUpstreamMessageId`). Timestamp/ID order is reconstructed downstream, so a producer-only fix would need end-to-end qualification. |
| Retry lifecycle | Upstream `session/{retry,processor}.ts`, V1 retry/error schemas, Runtime parsing and existing transcript projection. Preserve the distinction among a retry waiting, actually starting, stopping, and a tool reporting an error. |
| Elapsed-time/UI paths | Runtime transport/child-task deadlines and performance measurements already use relative timers or monotonic timestamps in many places. Streaming-delta notification code still had UTC subtraction; its separate delayed flush also matters. Do not assume a UTC occurrence is necessarily an indefinite stall or replace display timestamps indiscriminately. |
| Duration display | `src/OpenCodeAvalonia.Controls/OpenCodeReasoningPresentation.cs`; display durations use start/end timestamps and omit invalid negative durations. Display accuracy and execution ordering are separate concerns. |
| Existing proof | Upstream processor/retry/model-history tests; parent Runtime smoke and retry rendering tests; ignored `artifacts/clock-revalidation-2026-10-31.{py,log}` and `.ui-snapshots/` if retained. Git-tracked receipts remain usable if ignored artifacts are later removed. |

## Broad direction for later qualification and repair

**Desired outcome, not a locked implementation:** a small clock correction must not cause lost/duplicated work, incorrect execution order, broken retry counts, hidden final failure, or a stranded next prompt. Live and reopened history should agree about what actually happened.

- Distinguish **wall-clock labels**, **elapsed time/deadlines**, and **application chronology**. A clock that is constantly a few seconds inaccurate is different from one that steps backward; forward steps and later corrections can expose different problems.
- Establish which current component owns durable chronology after the update, and make downstream consumers agree with it. Investigate existing supported mechanisms before adding ordering machinery. This handoff selects **no** ID algorithm, timestamp normalization policy, sequence column, migration, new API, or clock service.
- A local ID clamp or UI sort by retry number is not demonstrated sufficient: timestamps also affect model selection, parts include intervening reasoning/tools, and process restart resets memory. Do not adopt either shortcut solely from this record.
- Qualify the chosen approach across real process restart and retained history, not just control reattachment to a still-running leased sidecar. Current fork/import/paging/revert/compaction behavior and accepted caller identities may constrain a future change; inspect those actually present after the update.
- Use monotonic elapsed-time facilities where timing controls execution. Preserve legitimate calendar/expiry semantics where wall time is required. Do not promise that external provider authentication or certificate validation can ignore arbitrarily inaccurate clocks.
- Preserve successful user/tool work and error identity. Forward robustness does not automatically repair already misordered history, reconstruct missing reasoning, or justify rewriting old IDs/timestamps; any historical recovery needs separate evidence and user scope.

### Qualification scenarios to carry forward, not a frozen test plan

The minimal explanatory scenario is: complete a turn, move **only test wall time** backward a few seconds, admit another prompt, and establish that the new prompt actually reaches the provider and appears in the same intended position after reload. The companion scenario crosses the same correction between partial reasoning, retry marker and subsequent content.

When later authorized, qualify representative backward/forward/equal-time/repeated corrections during submission, streaming, retry waiting/start, tool completion and cancellation. Include a real sidecar restart with a retained database and earlier wall time, plus reached history operations. Exact magnitudes, fixtures, seams and coverage selection belong to the updated implementation and evidence, not this document. No permanent tolerance threshold is selected.

Do not change the real machine clock as a routine test technique. Keep the test's own watchdogs on an independent monotonic basis, so clock injection cannot make the test itself lie or hang. At the recorded snapshot, Effect's test clock did not intercept direct `Date.now()` calls, and some test helper waits themselves used wall time; a future fixture must prove it reaches the intended producer rather than merely adjusting a separate mock clock. No particular plugin, global monkeypatch, environment switch or production injection endpoint is approved here.

Final qualification should exercise the then-selected real custom sidecar with a deterministic local provider through persistence, HTTP/events, Runtime and the real control, not only a comparator/unit test. Compare live and reopened order, exact request counts and terminal states; an idle/Ready label alone is insufficient. A current fake-sidecar test cannot prove the deployed artifact contains the fix. Windows UI/deployment remains a separate Windows-native operator check; WSL-only passing tests are not Windows execution proof.

## What to check manually before integrating/deploying the retry UI work

Use a build with its matching selected sidecar; the already installed v0.1 package does not gain source changes automatically. This is a behavior checklist, not authorization to push, deploy, alter clocks or interrupt a real session.

1. If a provider attempt fails, verify a readable inline cause and retry count appear **where the interruption happened**. The next attempt should have a separate visible segment, not look like more thoughts appended to one unbroken response. Ordinary tool errors must remain distinguishable.
2. If retries are exhausted or a nonretryable error stops generation, verify an unmistakable failed/stopped result, no perpetual Thinking/Retrying, and the ability to send another prompt. Cancellation should say interrupted/stopped, not exhausted.
3. If a retry succeeds, verify the answer appears normally while earlier failed attempts remain understandable. Reopen the session and compare history; older records without saved retry boundaries may show a known terminal error but cannot honestly invent retry counts.
4. Check narrow panes, collapsed Working sections, copy/selection and scroll position. The failure must not be hidden inside a collapsed thought or tool detail.
5. Empty expansion of a heading-only thought is not itself the failure to reproduce: those records had no additional readable body. Do not expect full provider reasoning to appear after this UI change.

A normal successful prompt cannot prove retry/exhaustion behavior. If no natural failure occurs, the retained scripted-provider checks are the reproducible route; do not force another 90-minute run or randomly disconnect a real tool session merely to produce an error. The original cutoff itself may still occur even with correct new presentation.

## Resumption after the major update

Start from the updated source, selected artifact, current product boundaries and user request. Use this record to locate/reproduce the failure class, not as a queue of edits. Determine which dependencies still exist and whether the upgrade already corrected any of them before choosing repairs.

The resuming owner should be able to answer: is the current problem provider transport, order/work selection, elapsed-time scheduling, or presentation; what evidence proves that classification; and does the proposed repair hold through persistence/restart and the actual control? Unexplained historical stalls are leads, not proof demanding a speculative scheduler repair. If behavior has changed, record the new evidence rather than forcing the old diagnosis onto the new architecture.

No new implementation plan, exact design, source sequence, counter scheme, compatibility bridge, migration, timeout increase, automatic continuation, recurring monitoring, or broad audit is authorized by this handoff. The major update has not been specified here and must not be guessed.

## Decisions for Review

- H1 — used: preserve findings and broad direction only; all exact remedies remain unselected.
- H2 — used: keep Windows provider failure, UI transparency, and Linux clock-ordering evidence distinct.
- H3 — used: future clock repair resumes from post-update source/contracts, not this note's old file layout or candidate ideas.

## Flat done ledger

- [x] Verify clean retained task workspace and source identities.
- [x] Save this provisional artifact before further documentation synthesis.
- [x] Capture incident chronology, observed symptoms, evidence routes, and qualification limits.
- [x] Record broad follow-up guidance and original-symptom manual checks without selecting fixes.
- [x] Validate the document's facts, boundaries, whitespace, conflict absence and task scope; prepare the one-file local handoff.
- [x] Review and validate the 2026-11-01 recurrence addendum for local handoff, retaining attribution limits and deferred repair scope.

## Manual Blocker And Bypass Ledger

| Item | Status / disposition | Effect |
| --- | --- | --- |
| Documentation blockers | none | Existing evidence is available. |
| Major update and exact clock repair | deferred by user | No implementation planning or product mutation in this task. |
| Windows execution/deployment | not run | Remains Windows-native operator work; no interop from WSL. |
| Product build/tests for this document | not applicable | No product/test/build/pin behavior changes; inherited results remain evidence for their exact candidates only. |
| Clock observations | prior evidence only for this documentation update | Includes the 2026-10-31 stable window and the 2026-11-01 backstep probe during memory validation; no new probe was run to edit this record. Neither establishes permanent stability. |
| Provider reset origin and complete historical stall attribution | unresolved | Kept as evidence gaps, not documentation blockers or a single-cause claim. |
| Memory-repair cumulative validation | blocked | Eleven backward realtime steps co-occurred with recurring selected-sidecar stalls; stabilize the host and rerun, then investigate any persisting failures. Exact causal attribution remains open. |
| Bypasses | none | No altered clock, new retries, inferred success, or overwritten historical evidence. |

## Documentation validation and next owner action

Full document readback, evidence/scope/privacy review, new-file whitespace check and targeted conflict/bootstrap-placeholder scan: **passed**. Product tests: **not applicable** to this documentation-only change. Review: **not run - ordinary documentation mode**; the preceding source consultation was investigation evidence, not approval of a future design. Human Decisions: **none** needed for documentation. Terminal subtraction: **none**. Local retention uses the repository-required task-branch commit containing this record; no product or historical-plan edits are part of that handoff.

2026-11-01 addendum: reconciliation against the memory-repair receipt, full added-text review, `git diff --check`, targeted conflict/privacy scans, and one-file scope check **passed**. Product tests are **not applicable** to this addendum; no clock probe was rerun. The repair task's failed/blocked proof is preserved, not upgraded by this documentation validation.

No immediate product action follows. After the separately authorized major update and an explicit resumption request, **design** should reassess the changed mechanisms and prepare the then-appropriate plan for **implementation** or **build**; exact repair/QA work is deliberately not planned here. Preserve the previously completed retry-UI record unchanged.
