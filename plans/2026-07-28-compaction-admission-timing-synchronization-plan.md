# Compaction Command Lifecycle Parity And Ordering Plan

> **Supersession note (2026-08-06):** This file remains historical component evidence for the compaction, Runner, typed-continuity, Permission/Question, and rejection mechanisms. Current selected-source, artifact, and validation authority moved to `plans/2026-08-06-opencode-1-18-14-update-plan.md`; the `991fec4...` identity and its artifact hashes below are not current resolver acceptance proof.

Date: 2026-07-28; updated 2026-08-06
Phase: Plan v8 strategy-generation-7 latest-freshness continuation complete; frozen integration snapshot merged upstream-first and parent-second, exact artifact and broad QA passed, final additive evidence commit identities are reported externally
Planning confidence: the frozen v1.18.13 permission/Question/operator-freshness line composed with the typed-continuity/Compact line without adding another owner, path, endpoint, timeout, retry, poller, or state machine; upstream, parent, exact-artifact, risk, all-slow, rebuild, fast, and hygiene proof passed
Next action: retain the clean worktree and local-only gitlink for separately authorized closeout; perform no push, publication, remote integration, root sync, cleanup, Windows interop, GUI, or provider launch
Parent baseline: `c18e80b6bb413d243e25c654f3646c847e16d386`
Selected upstream baseline/gitlink: `fd6c4532ff4e4400ccf4aa2f2cd9a360cc095745`
Current selected upstream commit/gitlink: local freshness merge `991fec4af71712df630d480b7d9cffa0b90fe85f` (tree `8cf99eb46f45de3b21d0decc15fb0e8032670776`) on local branch `avalonia/compaction-lifecycle-ordering`, with parents `86e3fc0b15102e91c9a9006aa0b52871311b15c1` and frozen integration source `5d723a91685af30b276268a955576a9a37f39f99`
Final upstream proof commits: `93c1dcb654134327ca198f35a1e74440d5bd69c7`, `9d6d26cc91a0921e499556d9f38f00aaf3133f23`, `8eebef0d4195fc50afe6a1a0c25f31cd226cb74f`, historical failed strategy-generation-5 repair `81e6b3591d3bb3c28c925a824d75b1e84e9cb1e9`, selected strategy-generation-6 repair `905ea97fefc62b70433a32ea0bece598acaf76a2`, integration merge `c1ca7844d0f2062c40c2c9e869a736760f1d0740`, additive projection-test repair `bb33ea685b79327f67b06acb1e9f76efc956a661`, typed-authority/proof repair `7572027020a751437d51465831ef4e06a8a37b83`, and synthetic-co-authority/type repair `86e3fc0b15102e91c9a9006aa0b52871311b15c1`
Plan v8 SHA-256 before final trust-boundary follow-up: `e67c736ef9556e7df65fc36cda2743126e750a6f8e813c29fad712f923dc53ce`
Parent prevalidation candidate: `302a57c7ad380d7a74a64fd2568cd0969979b1ed`
Validated parent product/evidence commit: `646b8d2ebcbcfd5f3011114603a27bc8bd0e6ea3` (after lifecycle/test repair `391723f797a823882216c044947db3052eb0afe5`)
Parent selected-identity validation candidate: `ed90e7c52a2d61ae4529fd3707baeb35fe19b19a`
Strategy-generation-6 parent validation candidate: `d39a532eaf9d0b26b68fefb3e8b489ada3ae6df5`
Final parent handoff before integration generation 1: the evidence-only commit containing the prior version of this record; its exact SHA and prior Plan v8 SHA-256 remain historical receipt evidence. Integration-generation-1 merge-candidate and final additive QA commit identities are recorded below or by the canonical receipt because a commit cannot embed its own final identity.
Reviewed Plan v5: SHA-256 `925cec2499c605c6ae3f53a702b4c14ad25f1df66fa517779c2ce2d9223d0ca8`
Reviewed Plan v7 semantic candidate: SHA-256 `239a7170b03f69fbcda64a74e54389505da40455d2bdd4a2fadee77a4b588294`
Plan v8 decision lock: continuity ownership is typed server-owned provenance, never caller-writable arbitrary metadata
Supersedes: Plan v3's custom admission route and hardening architecture in this file

## Decisions for Review

- **D1 — match the selected TUI/Desktop command lifecycle on the existing route:** keep completion-waiting `POST /session/{id}/summarize` unchanged for generated-SDK, ACP, and other completion-waiting callers. For Compact only, Runtime completes current preflight, constructs the owned request/deadline, validates the current session/event-write admission, and invokes the direct `HttpClient.SendAsync(..., ResponseHeadersRead, ...)` boundary. Local request start means that invocation returned a response task without a synchronous exception; it is not proof that bytes arrived or the server admitted M. Runtime immediately wraps every such task in a fully caught session-owned observer, registers it in the lifecycle drain, returns `OpenCodeRuntimeActionResult`, and releases `_sessionMutationLock`. The public/control Compact task does not await provider completion and does not claim remote admission.
- **D2 — no new API or admission contract:** delete Plan v3's `summarize_async`, exact `204`, Compact tri-state, response hint, and freshness-fence design. No current TUI/Desktop client receives a remote compaction-admission acknowledgement, and no existing alternate route supplies one. A new API is justified only by a separately promoted exact-admission requirement.
- **D3 — bounded observer, status-first classification, and event-owned truth:** retain the aggregate 30-second transport deadline globally. The observer captures the actual response status at the headers boundary before optional bounded error-body reading. Any actual non-2xx status publishes one sanitized request error only while exact ownership still matches, falling back to status-only text if the body is unavailable; a 2xx status requires no response-body parse and applies no state. No response status, timeout, response loss, stale ownership, reset, and disposal cancellation are non-authoritative observation outcomes: bounded diagnostics at most, with no command restoration, `LastError`, completion state, refresh, retry, or compaction-failure claim. Request-error publication rechecks exact session/connection/terminal ownership in the same serialization that writes `LastError` and captures its notification. Ordinary SSE/persisted facts remain the sole provider/transcript error, marker, status, summary, and catalog truth.
- **D4 — Compact-specific composer parity:** exact typed or selected-suggestion `/compact` and `/summarize` consume the command text before remote completion but preserve existing attachments because neither selected upstream client sends or discards them for compaction. A local validation/start failure restores only the unchanged command text; once Runtime returns request-started, no later observer result can repopulate it. Newer draft ownership always wins. Other prompt, command, shell, control-builtin, and runtime-action transactions remain unchanged.
- **D5 — retain current capability and external-endpoint posture:** do not remove Compact from ExternalEndpoint, add route probing, reserve unavailable aliases, or change current argument-bearing/disabled/unavailable fallback behavior as part of this timing repair. Direct and command-palette actions continue to leave the composer untouched.
- **D6 — repair the real marker-owner/order defect that parity clients do not solve:** a pending `CompactionPart` is owned by its containing `messageID` M, not the latest later user B. Compaction input is the existing model-consumption order restricted to the physical prefix before M. Loop completion requires terminal assistant ownership of the applicable latest user, so summary(M) cannot answer or swallow B. Every M-owned continuity carrier—completed summary, retained tail, automatic ordinary/synthetic replay, and automatic no-replay continuation—must also be owner-adjacent to M in subsequent model-consumption order before any later external B; otherwise correct persisted parent IDs can still feed the provider `[M, B, summary(M)]` or `[M, summary(M), B, replay(A)]`. Authoritative ownership comes only from canonical structural links and typed server-owned provenance written by internal compaction/Subtask producers; caller metadata is opaque and never authoritative. Preserve persisted physical/catalog order and repair only the model-consumption projection. Apply the same containing-message and owner-adjacent output correction to the reached `SubtaskPart` sibling, including exact task-output binding and any task-owned synthetic command continuation, without redesigning task scheduling.
- **D7 — repair the real Runner terminal-boundary handoff, not HTTP admission:** an admission that lands while an existing run is finishing must be drained by that run or one coalesced sequential successor inside the existing Runner. Idle publication and `SessionRunState` map retirement must not remove a Runner that accepted new work. Cancellation covers the active run and any pending successor. This closes stranded Compact and `prompt_async` follow-up work without a second worker, job, queue, or cancellation owner.
- **D8 — remove unrelated hardening from current scope:** do not add atomic marker-plus-part admission, a zero/one unsettled-marker protocol, duplicate-Compact suppression, durable pre-summary cancellation settlement, crash recovery, idempotency, correlation IDs, polling, retries, provisional descriptors, or another reducer/state owner. Those are not required for selected TUI/Desktop lifecycle parity or the two source-proven ordering defects.
- **D9 — lock continuity provenance as a protected persisted contract:** add one typed, discriminated, optional server-provenance field to the persisted/read representation of relevant continuity parts or outputs. Its variants identify the canonical owner M, the continuity role, and the originating source/task identity when that identity is needed to prove an exact replay or Subtask relationship. `TextPartInput`, prompt/command input, and the public part-update payload must not expose or accept this field; internal trusted session writers are the only normal producers. General `metadata` remains supported and opaque. Fork remaps every referenced message/part identity, export round-trips the field, and administrative import preserves only schema-valid and cross-reference-valid provenance while accepting legacy records where the optional field is absent. Missing provenance never falls back to caller metadata.

## Blockers

- none

## Human Decisions

- **Resolved — provenance authority:** the human selected typed server-owned provenance. The server, not users or plugins through ordinary metadata, decides and persists which compaction/Subtask owner and source a continuity artifact belongs to.
- **Open decisions:** none.

## Goal

Match selected OpenCode TUI/Desktop compaction behavior closely enough that `/compact` is consumed immediately, provider duration never blocks Stop or produces a false 30-second command failure, and existing SSE facts drive the UI, while narrowly repairing the upstream Runner and marker-owner races that can otherwise strand or swallow a follow-up.

This remains an upstream-plus-parent implementation plan. Planning changes only this designated Markdown artifact.

## Concise Implementation Summary

1. Keep the current V1 production session path and existing `POST /session/{id}/summarize`; do not migrate this repair to the parallel, incomplete v2 session architecture and do not add another endpoint.
2. For Compact only, return after direct local `HttpClient.SendAsync` start, release `_sessionMutationLock`, and let Stop post `/abort` without waiting for provider completion.
3. Observe every started summarize request in one bounded, session-owned background drain. Surface only an actual non-2xx response while ownership is current; timeout, response loss, reset, replacement, and disposal are non-authoritative and never restore `/compact` or claim provider failure.
4. Consume exact `/compact` or `/summarize` command text after local start while preserving attachments and newer draft ownership; restore unchanged text only when preflight or synchronous request start fails.
5. Repair the selected sidecar's two source-proven races: coalesce one successor Runner drain for terminal-edge work, and bind CompactionPart/SubtaskPart processing to the containing message. Use canonical structural links plus typed server-owned provenance—not arbitrary metadata or payload-equality guesses—to keep completed summary/task output and every M-owned retained/replay/continuation carrier owner-adjacent to M in model-consumption order before later B, without rewriting persisted/catalog order, so A → marker M → follow-up B summarizes only the prefix before M and later answers B.
6. Execute the whole change as one provisional source implementation pass followed by one QA closure pass. QA begins with G1 request timing/Stop/lifecycle coverage, G2 terminal Runner handoff, G3 A → M → B ordering, and G4 subtask ownership; then repairs any failure, removes superseded/dead code, completes focused and broad checks, builds the exact current-RID selected-sidecar artifact, updates docs/pins, and creates the local handoff commits.

## Baseline Acceptance

| ID | Required outcome | Authority |
| --- | --- | --- |
| A1 | Exact typed/selected `/compact` and `/summarize` command text clears after local request start and never reappears because the completion-waiting response exceeded 30 seconds; existing attachments remain. | User report; selected TUI/Desktop source; locked composer/attachment parity in `docs/reference/desktop-parity-seams.md`. |
| A2 | Compact's public/control task returns while provider completion is held, releases `_sessionMutationLock`, and lets Stop post `/abort` before provider release. | User timing requirement; selected clients; current Runtime/Cancel ownership. |
| A3 | Preflight or a synchronous direct-`SendAsync` start failure restores only unchanged command text; once direct `SendAsync` returns a response task, no HTTP/transport outcome restores it or overwrites newer draft/attachments. | Current draft-version ownership plus selected-client lifecycle parity. |
| A4 | Provider/session/transcript errors, marker, summary, status, and catalog presentation remain persisted/SSE-owned. The detached observer publishes only D3's actual non-2xx request error; it creates no local transcript, provider outcome, completion, capability, or catalog fact and performs no repair read. | Current Runtime event application and Candidate B authority. |
| A5 | For A → marker M → follow-up B, summary input ends before M, summary ownership is M, subsequent provider input orders every canonically or server-proven M-owned summary/retained/replay/continuation carrier before B while treating B as the latest external instruction, and B later receives its own response. Caller metadata cannot create that ownership. | Current persisted identities, user-locked provenance authority, and active-follow-up contract; source-proven defect. |
| A6 | An admission at the active Runner's terminal boundary cannot be stranded by final-read or idle-retirement timing; one existing or coalesced successor drain owns it. | Current Runner/SessionRunState source and supported active-follow-up/direct-action paths. |
| A7 | Existing synchronous `/summarize`, ACP, generated SDK, prompt_async, automatic compaction, unrelated runtime actions, and every controlled Compact caller retain coherent behavior except for Compact's documented request-start completion, the two shared upstream correctness repairs, and the deliberate public part-update schema narrowing that excludes server provenance. | Current callers/tests, including LiveSmoke, user-locked provenance authority, and repo-owned preview posture. |
| A8 | Compact observer timeout/response loss is outcome-unknown and non-authoritative; actual non-2xx request status and ordinary provider/session errors remain visible through their distinct existing lanes without draft replay or retry. | Selected-client parity and current event/error authority. |
| A9 | The complete local unit includes upstream source, parent gitlink, both operational source pins, every current selected-identity authority, Controls/Runtime/LiveSmoke changes, tests/docs, exact current-RID selected-sidecar proof, and local handoff commits before optional publication. | `AGENTS.md` upstream local-completion and 1:1 sidecar-lock policy. |

## Scope

### Included

- selected-source TUI `/compact` and `/summarize`, `session.compact`, command-palette/keybind/TUI-event dispatch, draft behavior, request lifetime, Stop, SSE, and follow-up behavior;
- selected-source shared app `/compact`, command dispatch, slash clearing, attachment preservation, request lifetime, Stop, SSE, and follow-up behavior;
- Desktop renderer/native-shell confirmation that Desktop mounts `@opencode-ai/app` and has no independent compaction transport;
- OpenCodeAvalonia exact typed and selected-suggestion Compact aliases, direct/public action, and command-palette action;
- existing `/summarize` request start, background observation, transport deadline classification, mutation release, cancellation, reset, session replacement, disposal, and observer drain;
- every controlled direct Compact caller, including LiveSmoke readiness/region synchronization after Compact returns request-started;
- upstream Runner terminal handoff/map retirement and compaction/subtask containing-message ownership;
- owner-adjacent model-consumption ordering for completed CompactionPart/SubtaskPart output, retained-tail continuity, automatic ordinary/synthetic replay, automatic no-replay continuation, and task-owned synthetic continuation, while preserving persisted physical/catalog order;
- typed server-owned continuity provenance in persisted/read schemas; internal compaction/Subtask producers; public prompt/create/update DTO exclusion; trusted internal update preservation; fork ID remapping; full-fidelity export; validated administrative import; and legacy-absence behavior;
- manual and automatic compaction only where they share `CompactionPart.messageID`, prefix selection, or Runner behavior;
- focused tests, current compatibility/sidecar-identity decisions and docs, exact selected artifact proof, pins/gitlink, and local handoff.
- deletion of Compact-specific superseded branches, unused helpers, stale completion-era assumptions, duplicate realization paths, and refactor debris reached by this change; preserve shared code still required by non-Compact and synchronous callers.

### Excluded

- a new compaction endpoint, exact remote admission acknowledgement, public admission result, or generated SDK addition;
- migration from the current V1 production session path to the parallel v2 session API/execution architecture;
- atomic message-plus-part persistence, unsettled-marker cardinality, duplicate request suppression, and pre-summary cancellation/error terminalization;
- process-crash orphan recovery, provider retry, response-loss reconciliation, idempotency/correlation protocol, polling, or timeout increases;
- changing whether typed Compact is available as an active-run composer follow-up; current public/direct/palette capability behavior remains the baseline;
- changing ExternalEndpoint capability discovery or unavailable/argument-bearing slash fallback;
- compaction prompt wording, model budgets, provider semantics, catalog schema, recall/body ownership, or visible compaction chrome;
- treating arbitrary `metadata` keys, generated prose, duplicate input payloads, or physical proximity as authoritative ownership/provenance;
- unrelated prompt/command/shell transaction semantics, broader task scheduling, or new Avalonia affordances;
- Windows-native execution from WSL.

## Selected TUI And Desktop Deep Dive

### TUI producer-to-consumer path

1. `packages/opencode/src/cli/cmd/tui/routes/session/index.tsx:559-583` registers `session.compact`, slash `/compact`, alias `/summarize`, and calls `void sdk.client.session.summarize(...)`; it does not await the response.
2. `packages/opencode/src/cli/cmd/tui/keymap.tsx:253-280` maps slash selection to the same command. `component/prompt/autocomplete.tsx:673-683` removes the sole slash token before dispatch while leaving prompt parts/attachments intact.
3. `context/sdk.tsx:24-31` creates the ordinary SDK client with an app-lifetime abort signal and no compaction response deadline. Default non-throwing SDK results are ignored; exceptional rejected promises reach the process-level logging handler in `src/index.ts:40-49`.
4. Stop is independent: `component/prompt/index.tsx:375-402` posts `session.abort` from status-driven UI without waiting for summarize.
5. TUI status/messages/parts are event-owned in `context/sync.tsx:272-332`; the summarize promise does not drive compaction presentation.
6. TUI allows command dispatch while a run is active and ordinary submissions can follow before compaction completes. It receives no remote admission acknowledgement.

### Desktop/shared-app producer-to-consumer path

1. `packages/desktop/src/renderer/index.tsx:381-405` mounts shared `AppInterface`; `:245-248` supplies ordinary fetch. Desktop has no native compaction handler or IPC route.
2. `packages/app/src/pages/session/use-session-commands.tsx:329-347,403-410` registers only `/compact`; its async callback awaits `session.summarize(...)` internally.
3. `packages/app/src/context/command.tsx:352-355,407-409` invokes `onSelect` without using its returned promise, so the command lifecycle remains detached from provider completion.
4. Slash selection clears command text but preserves images at `packages/app/src/components/prompt-input.tsx:668-684`; direct palette invocation leaves the current draft untouched.
5. Shared app clients use `throwOnError: true` (`context/server-sdk.tsx:239-243,287-291`), so a detached failure may become an unhandled renderer rejection; OpenCodeAvalonia must observe its background task rather than copying that defect.
6. Stop posts `/abort` independently (`components/prompt-input/submit.ts:227-250,292-302`), while status/messages/parts converge from shared event reducers (`context/global-sync/event-reducer.ts:180-226`).
7. Active follow-ups use `/prompt_async` (`components/prompt-input/submit.ts:142-170`), but that route is prompt-only and cannot admit compaction.

### Shared server path and missing synchronization

1. `handlers/session.ts:309-323` awaits `promptSvc.summarize(...)`; `/summarize` responds only after the Runner drain completes.
2. `prompt.ts:1633-1656` persists a compaction marker through `state.submit(...)`; `Runner.startRun` forks provider work into instance scope, so request-wait cancellation does not own the run. `/abort` remains the cancellation owner.
3. No existing route substitutes for compaction admission: `/prompt_async` acknowledges prompt persistence only (`handlers/session.ts:360-413`, `prompt.ts:1486-1492`); v2 `/api/session/{id}/compact` deliberately returns `503`; TUI control routes only publish UI commands; ACP intentionally awaits synchronous summarize (`acp/service.ts:553-566`).
4. `Runner.submit` admits work against a `Running` state but attaches to the existing `done` and discards replacement `work` (`effect/runner.ts:145-173`). If admission lands after the run's final read, it can remain durable with no drain. `finishRun` also publishes idle after changing state, while `SessionRunState.onIdle` deletes the map entry (`runner.ts:75-86`; `run-state.ts:62-79`), allowing retirement to race a fresh use of the same Runner.
5. `MessageV2.latest` returns the latest user separately from bare task parts (`message-v2.ts:626-648`). `runLoop` passes `lastUser.id` into compaction and subtask work and exits on physical order alone (`prompt.ts:1258-1305`; `:300-327`).
6. If B is physically after marker M before task selection, `compaction.process` receives B, includes M/B in history, and parents the summary to B (`compaction.ts:350-420`). This is a real server correctness defect present beneath both upstream clients.
7. Current marker creation remains two ordinary writes (`compaction.ts:628-659`), and current Stop-before-summary behavior may leave a marker without a terminal summary. Those are upstream parity limitations, not prerequisites for this repair.
8. `TextPart` and `TextPartInput` currently both expose arbitrary metadata, while public `PATCH /session/{sessionID}/message/{messageID}/part/{partID}` accepts full persisted `SessionV1.Part`. The persisted/read schema therefore needs a typed server-provenance field and the public update route needs a distinct input schema that cannot author or overwrite it. Internal `Session.updatePart` remains the trusted write seam. Fork currently remaps candidate metadata keys; CLI export and ShareNext full sync serialize persisted parts; CLI import directly decodes/persists `SessionV1.Part`. All of those paths must move to explicit typed-provenance semantics.

## Parity Comparison

| Concern | TUI | Desktop/shared app | OpenCodeAvalonia current | Plan v5 |
| --- | --- | --- | --- | --- |
| Route | synchronous `/summarize` | synchronous `/summarize` | synchronous `/summarize` | unchanged |
| Command waits for provider | no | no at command framework | yes | no |
| Fixed 30-second UI failure | no | no | yes | no; background observer remains bounded |
| Slash text restoration | none | none | every action exception | pre-start only |
| Attachments on slash Compact | preserved | images preserved | consumed | preserved for Compact |
| Stop ownership | independent `/abort` | independent `/abort` | blocked by Compact mutation lease | independent after request start |
| State/completion source | SSE/persisted facts | SSE/persisted facts | SSE plus awaited action response/error | SSE/persisted facts only |
| Detached task failures | mostly ignored/logged | potentially unhandled | n/a | session-owned and fully observed |
| Remote admission acknowledgement | none | none | none | none |
| A → M → B correctness | exposed to server bug | exposed to server bug | exposed to server bug | repaired in selected sidecar |
| Terminal-edge drain | exposed to Runner race | exposed to Runner race | exposed to Runner race | repaired in existing Runner |

## Root-Mechanism Map

### M1 — Controls command text and attachment ownership

1. Keep the current draft-version owner and clear-before-remote-work behavior.
2. For exact Compact aliases only, clear command text/suggestions while retaining existing attachments; selected-suggestion and direct-submit variants use one semantic predicate.
3. If validation/start fails before Runtime returns, restore command text only when the captured version still owns the draft.
4. Runtime return means local request started, not provider completion. Later observer or SSE errors cannot enter the composer restoration path.
5. Preserve current history exclusion, focus, newer-draft precedence, `/compact now` fallback, command palette/public behavior, and every non-Compact transaction.

### M2 — Runtime request start, observer, and mutation release

1. Keep current action/model/session checks and capture the existing event-write admission under `_sessionMutationLock`.
2. For Compact only, use a narrow internal start boundary that owns the request, linked lifetime/deadline sources, terminal generation, and eventual response. It calls direct `HttpClient.SendAsync` exactly once under the current event-write permit. A synchronous throw remains pre-start; successful return of the response task is the local-start handoff.
3. Immediately attach a catch-all observer to every started task and append its settlement to one session-owned drain chain before returning. Multiple Compact starts are all observed; no dictionary, operation identity, or product state is added.
4. Return a non-completion status such as `Compaction requested.`; release the mutation lease through the current lease lifetime. The observer, not the caller, owns request/response/deadline disposal after handoff.
5. Classify from the response boundary, not only exception shape: actual non-2xx status is an explicit request error even when its body read fails; 2xx headers are observed success without body parsing; no status/timeout/loss/lifecycle cancellation is outcome-unknown and diagnostic-only.
6. Serialize any explicit request error through the existing event/state application owner. Recheck exact write admission in the same critical section that writes `LastError` and captures the notification, then deliver through the existing observer path. Do not use the current check-then-write `RecoverFromCommandFailureAsync` sequence for detached publication.
7. Do not issue a repair GET, response hint, capability toggle, local marker, catalog refresh, retry, or completion inference.

### M3 — Stop, events, reset, and disposal

1. Returning Compact disposes the mutation lease, so `CancelAsync` can acquire the same lane and post `/abort` while the summarize waiter remains active.
2. Existing event application owns busy/idle, marker, summary, provider/session error, and catalog changes. HTTP success publishes none of them; D3's actual non-2xx request error is the sole observer-owned presentation fact.
3. Existing event-write admission/session generation rejects stale observer publication after reset or replacement; the atomic request-error publication in M2 cannot check old ownership and then write into a new session.
4. Reset/disposal closes Compact-observer admission before capturing the current drain, cancels the relevant lifetime, releases `_sessionMutationLock` and every publication/drain lock, and only then awaits settlement before transport teardown. The observer never reacquires `_sessionMutationLock` or a lock held by the lifecycle drainer, so pending observation cannot deadlock reset/disposal.
5. Direct-start failure never enters the drain. Every response task that crossed the start boundary does, including immediately faulted tasks and repeated Compact requests.

### M4 — Runner terminal handoff

1. Add the deterministic terminal-boundary falsifier before changing Runner state.
2. Reuse the existing synchronized Runner to record at most one coalesced successor obligation when admitted work may outlive the active run's last read.
3. Order status publication against committed Runner ownership: Busy must publish before provider work becomes externally active; if Busy publication fails, no run starts and admitted waiters settle through the failed start. Idle may publish only after active work and any accepted successor are settled. No transition may expose running work as idle or publish a stale Idle over newly accepted work.
4. Completion-waiting callers await a drain that can include their admission; detached `prompt_async` work remains instance-scoped.
5. Idle callback/map deletion rechecks that the Runner is still idle/current. Cancellation settles active and pending successor waiters through existing cancellation ownership.
6. Add no detached job, queue service, polling loop, or second Runner.

### M5 — Marker and task owner/order

1. Use `task.messageID` for CompactionPart and SubtaskPart ownership.
2. Restrict compaction selection, previous-summary lookup, overflow replay source selection, prompt transform, and `tail_start_id` calculation to physical facts before M while preserving current filtered/model order inside that prefix.
3. Require terminal assistant ownership, not physical creation order alone, before the loop considers the latest applicable user answered.
4. Introduce one typed server-provenance source of truth for generated continuity. At minimum distinguish compaction replay, compaction continuation, and Subtask continuation/output relationships; carry owner M and the exact source message or originating `SubtaskPart.id` whenever the relationship cannot be proven from an existing canonical parent/tail link. Exact member/type names are implementation-revisable, but authority, variant meaning, and referenced identities are locked.
5. Keep general `metadata` byte-for-byte available to its existing consumers, but remove all ownership/order reads and writes of `compaction_owner_marker_id`, `compaction_replay_source_message_id`, `compaction_replay`, `compaction_continue`, and generic `source_message_id` from this mechanism. Do not infer ownership from text equality, full task-input equality, nearest physical neighbor, or synthetic flags alone.
6. Keep persisted/read and caller-write schemas distinct. Prompt/create `TextPartInput` and public part update cannot carry server provenance; public update preserves the existing stored provenance while applying only allowed caller fields. Internal session writers may create/update it. Existing persisted records without provenance decode successfully; they use only canonical structural links and are never upgraded by trusting metadata.
7. For subsequent model consumption only, project every canonically or server-proven M-owned compaction continuity carrier—completed summary(M), retained tail, automatic ordinary replay, synthetic replay fallback, and automatic no-replay continuation—next to M and before later external B. Likewise project exactly matched completed Subtask output and any typed task-owned synthetic continuation next to its containing M before B. Do not reorder persisted rows, catalog identities, or physical transcript authority.
8. Fork precomputes every copied message/part mapping needed by provenance and remaps all references without dangling cross-session identities. Export round-trips provenance. Administrative import accepts absent provenance for legacy data, but when present validates its variant, same-session owner/source/task targets, target kinds, and applicable physical direction before persistence; malformed or dangling provenance fails closed.
9. Require the next provider input to retain summary/task/replay continuity while treating B—not retained-tail A, replay(A), compaction continuation, or owner-generated synthetic input—as the latest external instruction seen by reminders, staged-context insertion, plugin transforms, assistant parent selection, and response generation. When no pending external B exists, an eligible generated continuation may become the target; it never outranks a later pending external instruction.
10. After summary(M), B remains pending and receives response(B). Preserve current automatic replay/continue behavior outside the corrected owner boundary.

### M6 — Controlled callers and selected-sidecar identity

1. Compact's API completion meaning changes for every concrete caller, not only Controls. Update the three LiveSmoke Compact paths to baseline current marker/region identity, call Compact, observe a new authoritative marker/compaction fact, and only then accept terminal Ready/new-region evidence. A pre-existing Ready state cannot satisfy post-Compact completion.
2. Revise current composer tests that intentionally encode full draft/attachment consumption and completion-waiting semantics; retain non-Compact expectations.
3. When upstream advances, update the parent gitlink, `OpenCodeRuntimeSidecarResolver.ExpectedForkCommit`, `OpenCodeAvalonia.SidecarEnsure.ExpectedForkSourceCommit`, `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, `docs/reference/compatibility-versioning.md`, `docs/decisions/2026-05-03-repo-sidecar-version-lock-policy.md`, and `docs/decisions/2026-07-16-exact-dev-sidecar-immutable-launch.md`.
4. Stale-pin scans distinguish current authority/operational pins from historical execution records, which retain their original evidence identities.

## Timing And Failure Matrix

| Boundary | Required behavior | Authority afterward |
| --- | --- | --- |
| Missing model/session, disabled option, caller cancellation, or direct `SendAsync` synchronous throw before start handoff | public Compact faults; unchanged command text may restore; attachments remain; no observer is registered | Controls/Runtime preflight/start boundary |
| Direct `SendAsync` returns a response task and observer registration succeeds | public Compact returns; command stays consumed; mutation lease releases | local request-start fact only |
| Provider runs longer than 30 seconds | observer expires/cancels without `LastError` or draft replay; upstream run may continue | persisted/SSE facts |
| Actual non-2xx response status while ownership is current | one atomically admitted sanitized request error surfaces; status-only text is sufficient if body is lost; no provider/state/completion claim or draft replay | request-error lane plus later events |
| No response status, timeout, response loss, reset, replacement, or disposal after start | observer settles silently or diagnostically; no `LastError`, draft replay, or stale mutation | current lifecycle owner |
| 2xx response headers | observer disposes response without reading success body or applying state | persisted/SSE facts |
| Marker/status/error/catalog SSE arrives before or after local return | apply normally through existing event owner | persisted/event fact |
| Stop before provider release | `/abort` posts without waiting for summarize response; existing upstream cancellation behavior applies | Runner and events |
| B admitted before compaction task selection | summary input excludes M/B and summary parent is M | containing-message owner |
| B admitted after the active run's published final-read boundary | exactly one coalesced successor drain processes B | existing Runner |
| Busy publication fails or an Idle publication overlaps accepted successor work | no provider run starts without successful Busy publication; failure settles the start; stale Idle cannot overwrite or retire current accepted work | existing Runner reservation and status owner |
| Summary(M), replay/continuation, or Subtask output physically follows B | persisted/catalog order remains authoritative, but model-consumption projection places only canonically or typed-server-proven M-owned continuity next to M before B; caller metadata cannot qualify a carrier; loop does not treat B as answered; response(B) follows | canonical links plus typed server provenance and owner-adjacent model order |
| Caller creates or updates a text part with provenance-like metadata or attempts to send server provenance through a public mutation DTO | metadata remains opaque and non-authoritative; public DTO does not accept the protected field; stored server provenance is preserved | public input schema and trusted internal writer boundary |
| Fork/export/import carries typed provenance | fork remaps included message/part references; export round-trips; import accepts absence but validates every present cross-reference before persistence | typed persisted schema plus full-dataset validation |
| LiveSmoke Compact returns while session is still pre-event Ready | smoke waits for a new marker/compaction identity before terminal Ready/region acceptance | persisted/event/catalog facts |
| Marker write partially fails or duplicate Compact is issued | current upstream behavior remains; no new protocol guesses or repairs | ordinary persisted facts |

## Selected Causal Signature And Reduction Check

- **Stable baseline:** exact command text should not reappear while admitted/possibly admitted compaction continues; Stop must remain callable; B must not be summarized or swallowed.
- **Plan v3 causal shape:** new async endpoint + exact acknowledgement + atomic marker protocol + tri-state Controls contract + response freshness + Runner repair + marker ownership.
- **Patch current shape:** detach the existing completion-waiting request from Compact's public/UI lifetime, observe it safely, release the existing mutation lease, and fix only the source-proven Runner/owner races.
- **Subtract optional machinery:** remove the route, generated API, atomic event batch, unsettled-marker invariant, terminal settlement protocol, tri-state result, external capability change, alias reservation, response hint/fence, duplicate suppression, and related test matrix.
- **Reimplement only the affected mechanism:** a Controls-only fire-and-forget still leaves Runtime holding Stop's lock; releasing the lock while continuing to await still restores on timeout; a marker-SSE waiter adds correlation/liveness machinery absent upstream. The selected Runtime detach is the smallest mechanism that changes both false failure and Stop blocking.
- **Owner-only counterexamples:** correcting persisted `parentID` and loop exit without correcting model-consumption order still permits `[M, B, summary(M)]`; moving summary alone still permits `[M, summary(M), B, replay(A)]`. In either case B can be semantically passed over while identity assertions appear correct.
- **Metadata-authority counterexample:** if replay/continuation ownership comes from ordinary `TextPart.metadata`, a public prompt or part update can forge `compaction_owner_marker_id`/`source_message_id` and make unrelated content look server-owned. Exact payload comparison does not fix that authority failure and also aliases identical Subtasks.
- **Smallest owner/order repair:** preserve persisted/catalog order, add a narrow typed server-provenance seam at the existing internal producers, exclude it from public mutation DTOs, and apply only the owner-adjacent model-consumption projection reached by CompactionPart/SubtaskPart and proven continuity. No durable reorder, queue, protocol, or second lifecycle owner is required.
- **Different testable prediction:** provider completion can remain held beyond the transport deadline while Compact's public task is already complete, the command remains consumed, attachments remain, and `/abort` is observed. After interleaved B, the next provider input sees owner output before B and produces response(B). No new server route is called.
- **Historical Reduction verdict through strategy generation 5:** the new endpoint was not required. Runner handoff and containing-owner/model projection remained independently source-evidenced, but two canonical trust-boundary completion claims were later disproved: `8eebef0d` retained mutable provenance by reference, and `81e6b359` tested a separate helper rather than the production prompt handoff. The newly reached compaction transform sibling made that helper strategy packet-incomplete.
- **Selected strategy generation 6 causal signature:** source-of-truth ownership and ordering stay entirely in model projection before plugin execution. One stateless internal plugin-to-model-conversion boundary clones a provenance-free graph for every production `experimental.chat.messages.transform` hook, preserves ordinary plugin content/metadata mutation, strips plugin-authored top-level Text/Tool and nested completed-tool attachment provenance after the hook, and directly hands that exact sanitized graph to `MessageV2.toModelMessagesEffect`. There is no snapshot, restoration map, identity authentication map, caller-remembered transformed array, test-only production seam, second owner, or protocol change.
- **Latest Reduction Check disposition:** `SUBTRACT`. Remove all prompt-local snapshot/restore and duplicate-identity authentication machinery rather than extending it to compaction. Strategy generation 6, logical attempt 1, within-generation counted-failure count zero remains open until exact-artifact and final parent proof close.
- **Earliest focused proof result:** prompt malicious integration passed `1/1` with `22` assertions and compaction-summary malicious integration passed `1/1` with `9` assertions. Temporarily bypassing prompt alone failed its exact test at `maliciousTransformCalls` (`1` expected, `0` received); after restoration, bypassing compaction alone failed its exact test at the same causal call count; both restored tests passed. LiveSmoke completion passed `6/6`; parent four-variant/malformed provenance parsing passed `5/5`.

## Earliest Falsifying Proof Gates

The user-locked execution shape is one implementation phase followed by one QA phase. G1–G4 remain the earliest executable falsifiers, but the source-only implementation pass produces a provisional whole-unit candidate rather than claiming test-first acceptance. QA inherits that candidate, implements/runs G1–G4 first, repairs production or test defects inside the same QA phase, and only then expands to contingent broad regression, artifact, documentation, provenance, and handoff work. No intermediate phase or partial source handoff is completion.

1. **G1 — parent start/classification/lifecycle first:** at the direct transport boundary, prove a synchronous `HttpClient.SendAsync` throw faults Compact before start and permits unchanged-text restoration. Separately gate fake `/summarize` after request entry: require Compact's public task to complete, exact route/payload to be recorded, attachments to remain, command text to stay empty, and `/abort` to arrive before release. Deterministically exercise immediate non-2xx, non-2xx with lost body, no-status loss, observer timeout, 2xx headers, reset between classification/publication, disposal while pending, and multiple started Compact requests. Require status-first error text, atomic current-owner publication, no stale write/deadlock/unobserved fault, and no timeout/loss draft restoration, `LastError`, repair request, or state/catalog claim. This gates the parent implementation shape.
2. **G2 — Runner terminal handoff:** use two deterministic boundaries. Before the active run's final read, admitted work may be consumed by that run or one coalesced successor. After a published final-read latch, admitted work cannot be credited to the current run and must execute in exactly one successor. Multiple late submissions coalesce into that successor; every completion-waiting submit awaits the successor that can include its admission; `prompt_async` remains completion-detached after persistence; cancellation settles active and pending successor callers; Busy publishes before provider work starts; Busy failure starts no work and settles admission; Idle cannot publish or retire over accepted active/successor work. Deliberately replace the existing test that asserts replacement work never runs. This gates Runner production changes; failure of the source-predicted post-read or publication-order race reopens only M4.
3. **G3 — integrated A → M → B:** hold A, start synchronous summarize, wait for persisted M, admit B, then release A. Cover manual no-tail and retained-tail compaction plus automatic overflow ordinary replay, synthetic replay fallback, automatic no-replay continuation, repeated-compaction predecessor-summary forms, legacy absence, forged metadata, public update, fork, export, and import. Require summary model input to exclude M/B, replay source selection to remain bounded before M, every generated carrier to have the correct typed server provenance, and persisted/catalog identities to retain their current physical authority. Require forged metadata to have no ordering effect and public mutations to be unable to author/overwrite provenance. Require the subsequent provider input to place every proven M-owned summary/retained/replay/continuation carrier before B while treating B as the latest external instruction. Require reminders, staged context, plugin transforms, and assistant parent selection to target B rather than retained-tail A, replay(A), or compaction continuation, followed by an independent response parent B. No sleep, duplicate marker, new endpoint, polling, or durable reorder. This gates compaction owner/order completion and selected-sidecar proof.
4. **G4 — Subtask containing-owner sibling:** place two payload-identical SubtaskParts under containing user M, admit later B before task selection, and cover ordinary and command-bearing SubtaskPart. Require each subtask assistant/tool result and synthetic continuation to bind to the exact originating `SubtaskPart.id` through canonical or typed server provenance rather than payload equality or proximity. Require containing-user model/variant and all task-owned output to remain owned/adjacent to M in model-consumption order before B, while B remains the latest external instruction and independently receives its response. Add forged-metadata and public-update negatives. This gates the reached sibling without broad task redesign.

## Implementation Plan

### Phase 1 — One complete source implementation pass

1. Implement the full parent Compact lifecycle candidate in one pass: isolate Compact from the generic completion-waiting runtime-action path; retain current preflight, V1 route/payload, connection ownership, and all non-Compact behavior; add the direct-`SendAsync` start handoff, immediately owned catch-all observer/drain, status-first current-owned non-2xx publication, mutation-lock release, Stop concurrency, and reset/replacement/disposal ordering required by M2–M3.
2. Implement both Compact composer transaction variants in the same pass: consume exact Compact text only, preserve attachments, restore unchanged text only on pre-start failure, and retain newer-draft, suggestions, history, focus, public/direct/palette, and non-Compact semantics.
3. Implement the complete selected-sidecar correction in the same pass: one coalesced successor/current-idle-safe existing Runner with Busy/Idle publication ordered against committed ownership; containing-message ownership for CompactionPart/SubtaskPart; prefix-before-M summary input; owner-aware loop completion; exact Subtask output binding; typed server-provenance production/consumption; separate public input versus persisted/read schemas; fork/export/import handling; and pure owner-adjacent model-consumption ordering for summary, retained tail, ordinary/synthetic replay, no-replay continuation, Subtask output, and task-owned continuation while preserving persisted/Candidate-B catalog order. Remove the candidate's metadata-authority and payload-equality realization rather than retaining compatibility fallback paths.
4. Update all three LiveSmoke Compact source paths so they baseline current marker/region identity before Compact and cannot accept stale pre-event Ready as post-Compact completion.
5. Perform a source-only cleanup sweep across every changed mechanism before transfer: delete superseded Compact-specific awaited-response/recovery branches, obsolete no-replacement Runner realization, unused helpers/fields/imports, duplicate order/owner paths, stale comments, temporary adapters, compatibility shims, and dead refactor code. Preserve shared completion-waiting `/summarize`, ACP/generated-SDK behavior, generic non-Compact runtime-action code, event/SSE/Candidate-B authority, and historical plan evidence.
6. Hand the complete provisional source candidate to QA in the same retained worktree with no partial-completion claim. Do not create an intermediate implementation commit; QA owns tests, executable validation, docs, final repairs, provenance updates, and the local upstream/parent handoff commits.

### Phase 2 — One complete QA, repair, cleanup, and handoff pass

1. Inspect the inherited whole-unit source candidate, then add/replace and run G1–G4 first. G1 covers direct-start, detach, Stop, classification, repeated starts, reset/replacement/disposal, and both composer paths; G2 replaces the obsolete no-replacement contract with exact pre/post-final-read successor and Busy/Idle publication semantics; G3 covers every manual/automatic replay/continuation/predecessor A → M → B form plus provenance mutation/fork/import boundaries; G4 covers exact ordinary and command-bearing Subtask ownership/order without payload-equality matching. Repair any production or test defect inside this same QA phase before proceeding.
2. Complete focused parent and upstream non-regression coverage for synchronous `/summarize`, ACP, generated SDK, `prompt_async`, command/shell/commit, automatic/repeated compaction, catalog/projection, provider errors, cancellation, different-session concurrency, unrelated runtime actions, all direct Compact callers, and all three LiveSmoke transitions.
3. Run a final cleanup and source-gap review after the focused proofs pass: require zero new warnings, no unresolved/conflict markers, no stale references to removed semantics, no unused Compact-only code, no duplicate observer/Runner/order owner, no unrequested endpoint/flag/shim, and no test weakened or deleted merely to accommodate the refactor. Retain a test only when it protects a current contract; intentionally replace tests that encode the two corrected defects or completion-era Compact behavior.
4. Update `docs/reference/control-contract.md`, `docs/reference/desktop-parity-seams.md`, `docs/reference/compatibility-versioning.md`, `docs/architecture/current-state.md`, and `plans/README.md`; update `docs/reference/transcript-projection.md` only if its locked owner/order wording needs clarification. Advance both operational source pins, the parent gitlink, `docs/decisions/2026-05-03-repo-sidecar-version-lock-policy.md`, and `docs/decisions/2026-07-16-exact-dev-sidecar-immutable-launch.md` without rewriting historical evidence or adding a generated endpoint/API.
5. Commit clean upstream work on one task-scoped `avalonia/...` branch, record its exact local gitlink in the parent candidate, build/provision the exact current-RID selected artifact, run focused/broad validation and every required slow-risk route, reconcile the flat and manual-blocker ledgers, and create the final local parent handoff commit. Publication remains a later authorized closeout, not another implementation or QA phase.

## Acceptance Criteria

1. Compact reports local start only after direct `HttpClient.SendAsync` returns a response task; a synchronous start throw faults before handoff, while a started request calls the existing `/summarize` route once and its public/control task returns before held provider completion.
2. Exact typed/selected command text stays consumed after request start; existing attachments remain; pre-start failure restores only unchanged text; newer draft state always wins.
3. A held summarize response and observer deadline do not block `/abort`, restore the command, set a false compaction failure, or trigger a repair read.
4. A 2xx response applies no local state or body parsing; marker, summary, provider/session errors, status, and catalog remain persisted/event-owned.
5. Actual non-2xx status publishes one atomically current-owned sanitized request error even if its body is unavailable; no-status loss, timeout, and lifecycle retirement are non-authoritative and set no `LastError`; no post-start result restores text or claims provider completion.
6. Every started request is caught and included in the drain. Reset/replacement cannot race an old request-error write into a new session, and disposal closes admission, releases locks, then cancels/drains observers before transport teardown without deadlock or unobserved fault.
7. A → M → B produces summary(M) from the prefix before M; persisted/catalog order remains unchanged; subsequent provider input places every canonically or typed-server-proven M-owned summary/retained/replay/continuation carrier before B, treats B as the latest external instruction and assistant parent, and later produces response(B). B is not included, rebound, semantically passed over, or swallowed across manual, automatic replay/continue, or repeated-predecessor forms.
8. Pre-final-read admissions are drained by the active Runner or one coalesced successor; every post-final-read admission is drained by exactly one successor; Busy precedes provider work, Busy failure starts no work, stale Idle cannot cover accepted work, and retirement, completion waiting, prompt_async detachment, and cancellation remain coherent.
9. SubtaskPart remains owned by its containing message when B arrives later; even payload-identical tasks bind output and synthetic continuation to the exact originating task identity through canonical or typed server provenance, remain owner-adjacent before B in model-consumption order, and leave B independently answerable.
10. Existing synchronous `/summarize`, ACP, generated SDK, `/prompt_async`, automatic compaction, and unrelated actions retain current contracts; LiveSmoke waits on new persisted/event/catalog authority instead of stale Ready.
11. Current external capability/fallback, argument-bearing aliases, public/palette composer behavior, and non-Compact draft transactions remain unchanged.
12. No `summarize_async`, Compact tri-state, atomic marker protocol, unsettled-marker state, retry, polling, response hint, provisional descriptor, second Runner/reducer, or transport-deadline increase is added.
13. Current authority docs, both operational pins, upstream commit, parent gitlink, exact selected artifact proof, validation, ledgers, and local commits agree; historical plan identities remain historical.
14. The final diff contains no superseded Compact-specific code, obsolete Runner no-replacement realization, unused refactor helper/field/import, duplicate synchronization/order owner, temporary compatibility shim, stale current documentation, or weakened regression test. Shared synchronous and non-Compact code remains only where an audited current caller requires it.
15. Persisted/read continuity provenance is typed and server-owned; general metadata is never an ownership source; prompt/create/public-update DTOs cannot write provenance; internal updates preserve it; fork remaps it; export round-trips it; import validates it; legacy absence remains decodable without metadata fallback.

## QA Source And Prevalidation Record

- G1 parent direct-start, Stop-before-release, response classification, observer drain, reset/replacement/disposal, repeated-start, and composer restoration/attachment coverage is implemented and passed the focused Runtime prevalidation selection `16/16`.
- G2 Runner terminal-boundary, coalesced-successor, Busy/Idle publication, retirement, cancellation, and completion-waiting coverage passed in the final changed upstream focused set.
- G3 compaction owner/prefix/summary/replay/continuation/current-B/provenance/fork/export/import coverage passed in the final changed upstream focused set.
- G4 ordinary, command-bearing, payload-identical, exact-Subtask-output/current-B/provenance coverage passed in the final changed upstream focused set.
- Historical strategy-generation-5 plugin authority proof covered whole-property, duplicate-identity, top-level Text/Tool, prompt/command, and nested attachment attempts. `8eebef0d` retained plugin-reachable provenance references; `81e6b359` value-snapshotted them but its test called a separate helper inside the plugin and did not causally prove the production prompt handoff. The compaction transform sibling remained entirely unprotected. These are the two counted failures and one packet-closure miss; none is relabeled as passing strategy-generation-6 evidence.
- Strategy-generation-6 upstream `905ea97fefc62b70433a32ea0bece598acaf76a2` removes the prompt snapshot/restoration map and its test-only export, narrows the plugin hook output to `MutablePart[]`, and routes prompt plus compaction through one cloned provenance-free plugin-to-conversion boundary. The malicious prompt matrix attempts all four provenance variants, in-place discriminator/owner/source/task mutation, whole-property replacement, duplicate identity, top-level Text/Tool injection, nested completed-tool attachment injection, and ordinary content/metadata mutation while preserving current-B order/assistant parent. Both integrations spy on the actual graph passed to `MessageV2.toModelMessagesEffect` with `finally` restoration.
- Final trust-boundary source proof passed exact plugin `1/1` with `12` assertions and the full prompt plus plugin-trigger suites `64` passed, `1` platform skip, `0` failed. Core, opencode, app, plugin, and SDK package typechecks passed. The canonical SDK generator passed twice with no generated delta, and Prettier passed both changed files. The earlier `323` plus `2` skips and core `4/4` changed-set proof remains historical at `8eebef0d4195fc50afe6a1a0c25f31cd226cb74f` rather than being relabeled for the new commit.
- Parent prevalidation at `302a57c7ad380d7a74a64fd2568cd0969979b1ed`, full product/artifact proof at `646b8d2ebcbcfd5f3011114603a27bc8bd0e6ea3`, and later selected-identity candidate `ed90e7c52a2d61ae4529fd3707baeb35fe19b19a` remain historical for earlier upstream identities. The aligned gitlink/pins/tests/docs parent candidate must be committed before exact-source provisioning; all exact-artifact and final parent gates remain pending for `905ea97fefc62b70433a32ea0bece598acaf76a2`.

## QA Failure And Rerun Ledger

- Inherited historical failures remain preserved as repaired evidence: Bun absent from noninteractive PATH during generator attempts before documented existing-Bun reruns passed; G2 admission and prompt interruption timeouts; two broad upstream timeouts; Runner stale Idle and `Fiber.poll`; G1 notification `0` versus `1`; composer attachment/Share harness; import-graph/nullish/reset `Error` count; formatting; later body ellipsis/credential variants; and G3/G4 fixture, type, catalog, and pathspec failures. Each was reported by the prior sequential owner as repaired with exact reruns; this QA owner does not relabel those failures as passes or erase them.
- Current QA first exact plugin proof: bare `bun` failed because the noninteractive PATH omitted the existing installation; rerun with the documented `$HOME/.bun/bin` fallback executed.
- Current QA plugin fixture corrections: four exact runs failed on hidden pre-compaction A/assistant assumptions, race-sensitive provider-input indexing, and invalid malicious Tool model conversion. These were test-harness boundary defects; the final exact test passed `1/1` with `10` assertions and no production expansion.
- Current QA opencode typecheck failed once because the deliberately forged nested File attachment field required an explicit test-only intersection; after repair, the exact plugin test and all five package typechecks passed.
- Current QA Prettier pipeline failed once because a command-local PATH assignment did not reach `xargs`; the absolute existing `bunx` rerun passed.
- Current QA final changed upstream set failed once in compaction-catalog pagination (`50` expected but nondeterministic same-millisecond ordering first reordered the page, then an exact rerun returned `47`). The reached fixture now assigns strictly increasing message timestamps; the exact rerun passed `1/1`, and the complete affected set then passed `323/323` with `2` skips.
- Current QA initially launched four parent prevalidation commands concurrently despite shared build outputs; Runtime passed with a copy retry warning, while Controls, LiveSmoke, and Runtime-test compile failed on `AVLN9999`/MSBuild file contention. Those transport-tainted results were rejected. Strictly serialized reruns passed Runtime `16/16`, Controls Composer `74/74`, LiveSmoke `30/30`, and compile `0` warnings/errors.
- The first canonical fast run failed `DisposeCancelsSessionOwnedWorkBeforeWaitingForEventApplicationBarrier` on a three-second timeout, and its exact rerun failed. Disposal waited for `_eventApplicationLock` before canceling `_disposeCts`, while session-owned work could hold that lock until cancellation. Moving the existing cancellation before lifecycle lock acquisition repaired the invariant without another owner/path/limit; exact `1/1`, affected Runtime `17/17`, canonical fast, matching slow gates, and rebuild passed.
- The first `Risk=RuntimeSidecar` run executed the new Compact/Stop/provider-gate test but timed out waiting for a completed region after the held attempt was intentionally aborted. The test now verifies that stopped marker and performs a separate unheld completed Compact, matching the locked Stop limitation. Its next exact run exposed a stale physical-marker assertion after catalog replacement; marker authority now comes from the descriptor plus summary parent link. Exact `1/1` and full `RuntimeSidecar 67/67` passed.
- The first all-slow run failed the existing task-parity artifact test while waiting for its gated fresh task to settle (`State=Running`, one tool). Exact rerun passed `1/1` in six seconds without changes; the required full all-slow rerun passed Runtime `20/20` and Controls `21/21`. The failure remains intermittent evidence; no timeout changed.
- Final hygiene then found parent Runtime/Core still reading legacy `compaction_*` ownership from ordinary metadata and not parsing upstream `serverProvenance`. The directly reached gap was repaired with explicit typed normalized provenance, strict validation of all four variants, zero legacy owner-key reads, and a forged-metadata negative. Focused `40/40`, rebuild, canonical fast, `RuntimeSidecar 67/67`, and all-slow Runtime `20/20` plus Controls `21/21` passed again.
- No current failure changed the selected causal signature or required new production machinery. Reduction Check remains not-triggered.
- Final trust-boundary follow-up failures: the first five-package typecheck sequence stopped at opencode on two test-only narrowing errors; after narrowing the restored TextPart and preventing stale global-flow inference, exact plugin and opencode typecheck passed, followed by app/plugin/SDK typechecks. The first Prettier check found the strengthened test unformatted; write plus check passed. The first generator invocation could not resolve Bun from the noninteractive shebang PATH; the documented existing-Bun PATH rerun executed the canonical generator twice with no SDK delta. No production mechanism changed in these corrections.
- A parent typed-provenance exploration used an overbroad `Compaction` name filter through the fast helper. It passed Core `1/1`, Runtime `34`, Controls `22/22`, and LiveSmoke `7/7`, but also selected the slow live-artifact Compact/Stop test without the helper-owned asset environment; that test failed its explicit `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` precondition. The exact sidecar-aware rerun passed `1/1`, the intended typed-provenance classifier passed `21/21`, and the later complete `RuntimeSidecar 67/67` passed. This was a selection/harness failure, not a product defect.
- The first final canonical fast run failed `StartupHealthServerDisposalCancelsHeldHeaderReadAndDrainsHandler` once (`Expected 0`, `Actual 1`). Its exact supervised rerun passed `1/1` in milliseconds with no source mutation, and the required complete canonical fast rerun passed all projects. The intermittent result is retained as failure/rerun evidence; no timeout, retry, fallback, or production path changed.
- Strategy-generation-6 first focused commands were launched from the upstream root and were rejected by the root test guard before discovery. Package-local reruns executed. The first prompt fixture then failed because artificial trusted Subtask variants changed target selection; the matrix was retained as plugin-authored mutation attempts without contaminating semantic ownership. The first compaction run exposed call-time Plugin service capture, repaired by passing each caller's existing service into the stateless boundary. A structurally invalid pre-marker continuation fixture and a two-conversion spy assumption then failed before the invariant; removing the invalid fixture and selecting the unique plugin-mutated conversion graph repaired only the harness. Final exact prompt/compaction tests passed.
- The explicit causal mutation checks failed as required: prompt bypass received `0` transform calls instead of `1`; after exact restoration, compaction bypass received `0` instead of `1`. Both restored exact tests passed. No temporary bypass remains.
- LiveSmoke focused proof initially passed `5/6`; the replacement subscription test published terminal Ready before its waiter sampled Running and timed out. Gating terminal publication on the sampled Running snapshot repaired the deterministic harness; rerun passed `6/6` without production expansion.
- Parent provenance proof first used a semantically incomplete isolated replay graph and correctly failed transcript classification; it also emitted test nullability warnings. The final direct production-parser reflection test avoids unrelated catalog semantics, returns normalized consumer parts, and passed all four valid plus four malformed subtask cases as `5/5` with no warnings.
- Upstream opencode typecheck first failed because deleting the old helper also removed the separate `chat.message` public-input sanitizer; the stateless strip primitive now lives in the internal boundary module and is reused by that distinct hook. One test-only ToolState narrowing was removed. Opencode and all other package typechecks then passed. Final Prettier initially reported the prompt test after a later edit; write/check passed.

## Final QA Validation Record

- The following parent/artifact results are historical at upstream `8eebef0d4195fc50afe6a1a0c25f31cd226cb74f` and are not final proof for the currently selected `81e6b3591d3bb3c28c925a824d75b1e84e9cb1e9` identity.
- Parent prevalidation candidate `302a57c7ad380d7a74a64fd2568cd0969979b1ed`: focused Runtime `16/16`, Controls Composer `74/74`, deterministic LiveSmoke `30/30`, Runtime-test compile `0` warnings/errors, and all precommit hygiene passed.
- Focused SidecarEnsure: `345` passed, `1` Windows-only skip, `0` failed.
- Forced selected-source build: passed with Bun `1.3.14`; source-workspace-cold only. Sanitized artifact path is `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode`; detached authority receipt is the sibling app-root `opencode-dev-sidecar.linux-x64.authority.json`; version `1.16.2-avalonia.dev`; source/gitlink `8eebef0d4195fc50afe6a1a0c25f31cd226cb74f`; identity hash `BBE446844EF01779D68B92C10F25952D1C71B90E0F413275617317986257EB4B`; executable SHA-256 `7EE62E3AA23434E78A7561B2DCC3EE322976F097180D491C700A90796DC17008`. The ignored executable snapshot is `150698112` bytes, mode `755`; the ignored authority snapshot is `230` bytes, mode `600`, SHA-256 `A95C92C3F5CDB3982F18DBA61342A5E590764A71C4A13FD26169153392CA7563`, and matches the DebugHost app-local receipt. These are ephemeral proof artifacts, not intended Git content. Dependency-cache-cold is not claimed.
- Final focused parent confirmation: Runtime Compact/lifecycle `17/17`, Controls Composer `74/74`, deterministic LiveSmoke `30/30`.
- Final solution `dotnet build OpenCodeAvalonia.sln -t:Rebuild -m:1`: passed with `0` warnings and `0` errors.
- Final canonical fast: Core `36/36`; Runtime `1407` passed with `8` expected platform/fixture skips; Controls `602/602`; DebugHost `89/89`; Zellij SampleHost `327/327`; LSP Broker `13/13`; deterministic LiveSmoke `30/30`; Controls Shaping `5/5`.
- Final `Risk=RuntimeSidecar`: `67/67`; required `CustomSidecarArtifactCompactionReleasesStopAndConvergesAuthoritativeHandoff` executed and passed.
- Final `Risk=RuntimeLifecycle`: `1/1`.
- Final all-slow: Runtime `20/20`; Controls `21/21`; all other projects had no matching slow tests.
- Upstream historical proof: OpenCode `323` passed, `2` skipped, `0` failed across 11 changed files; core `4/4`; core/opencode/app/plugin/SDK typechecks passed; canonical generator passed twice with no second-run delta; Prettier passed.
- Windows-native UI/managed-WSL lifecycle: `not run` from WSL. Publication/push/merge/root sync/cleanup: `not requested` and not performed.
- Final trust-boundary source proof at `81e6b3591d3bb3c28c925a824d75b1e84e9cb1e9`: exact plugin `1/1` with `12` assertions; full prompt plus plugin-trigger suites `64` passed, `1` skipped; core/opencode/app/plugin/SDK typechecks passed; Prettier passed; canonical SDK generator passed twice with no generated delta.
- Strategy-generation-6 source proof at `905ea97fefc62b70433a32ea0bece598acaf76a2`: exact prompt `1/1` with `22` assertions; exact compaction `1/1` with `9` assertions; both temporary-bypass expected failures and restored passes; full prompt plus plugin-trigger `64` passed with `1` platform skip; full compaction `54` passed with `1` skip; Runner/session/message/import-export/HTTP/share siblings `207/207`; core `4/4`; core/opencode/app/plugin/SDK typechecks passed; canonical generator passed twice with no generated delta; Prettier passed. Total affected upstream tests: `329` passed, `2` skipped, `0` failed across the final source suites.
- Historical parent selected-identity candidate `ed90e7c52a2d61ae4529fd3707baeb35fe19b19a`: focused SidecarEnsure `345` passed, `1` Windows-only skip; typed-provenance classifier `21/21` passed.
- Forced selected-source `linux-x64` build: passed with Bun `1.3.14`; source-workspace-cold only. Sanitized artifact path is `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode`; detached authority receipt is the sibling app-root `opencode-dev-sidecar.linux-x64.authority.json`; version `1.16.2-avalonia.dev`; source/gitlink `81e6b3591d3bb3c28c925a824d75b1e84e9cb1e9`; identity hash `F67E3C4DAC86ECAD838964CBF153D5A503F6CCA1F69926DAB6846B5F034DC4F7`; executable SHA-256 `06104E5EF27DEE0BBC17512C87F00F5D7CC66352988273BA33C510895C346AAD`. The ignored executable snapshot is `150714496` bytes, mode `755`; the ignored authority snapshot is `230` bytes, mode `600`, SHA-256 `14F2CCB1CD608FAA8B911ECC7467D5EAFA7B2F1D534052C90AFB7952461AE4B7`. These are ephemeral proof artifacts, not intended Git content. Dependency-cache-cold is not claimed.
- Final solution `dotnet build OpenCodeAvalonia.sln -t:Rebuild -m:1`: passed with `0` warnings and `0` errors.
- Final canonical fast after the recorded exact rerun: Core `36/36`; Runtime `1407` passed with `8` expected platform/fixture skips; Controls `602/602`; DebugHost `89/89`; Zellij SampleHost `327/327`; LSP Broker `13/13`; deterministic LiveSmoke `30/30`; Controls Shaping `5/5`.
- Final `Risk=RuntimeSidecar`: `67/67`, including `CustomSidecarArtifactCompactionReleasesStopAndConvergesAuthoritativeHandoff` Compact/Stop/provider-gate proof.
- Final `Risk=RuntimeLifecycle`: `1/1`.
- Final all-slow: Runtime `20/20`; Controls `21/21`; all other projects had no matching slow tests.
- Docs validation, stale current-pin/metadata wording scans, conflict/unresolved-index checks, generator cleanliness, exact gitlink/pin equality, secret review, and parent/upstream cleanliness passed before the evidence-only handoff commit.
- Windows-native UI/managed-WSL lifecycle: `not run` from WSL. Publication/push/merge/root sync/cleanup: `not requested` and not performed.
- Strategy-generation-6 parent candidate `d39a532eaf9d0b26b68fefb3e8b489ada3ae6df5`: Runtime Compact/lifecycle/provenance `37/37`, Controls Composer `74/74`, deterministic LiveSmoke `30/30`, focused SidecarEnsure `345` passed with `1` Windows-only skip, and Runtime-test compile passed with `0` warnings/errors.
- Forced selected-source `linux-x64` build passed with Bun `1.3.14`; source-workspace-cold only. Sanitized artifact path is `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode`; detached authority receipt is sibling app-root `opencode-dev-sidecar.linux-x64.authority.json`; version `1.16.2-avalonia.dev`; source/gitlink `905ea97fefc62b70433a32ea0bece598acaf76a2`; identity hash `91EC0BD8A8940A3077E34B15C23350E69DFA3C81969C9A4617AF2CA443619252`; executable SHA-256 `17E590A9E78209277D538A4E3A7369465637759C8612598EC2091C85FA48B671`, `150714496` bytes, mode `755`; authority SHA-256 `0303C83C6E976DB34CE243CA83926D79C461BC7E5B8B73C598963B1ACCBA5CAB`, `230` bytes, mode `600`. These ignored artifacts are proof evidence, not intended Git content. Dependency-cache-cold is not claimed.
- Final strategy-generation-6 solution rebuild passed with `0` warnings/errors. Canonical fast passed Core `36/36`, Runtime `1412` with `8` expected platform/fixture skips, Controls `602/602`, DebugHost `89/89`, Zellij SampleHost `327/327`, LSP Broker `13/13`, deterministic LiveSmoke `30/30`, and Controls Shaping `5/5`. `Risk=RuntimeSidecar` passed `67/67`; `Risk=RuntimeLifecycle` passed `1/1`; complete all-slow passed Runtime `20/20` plus Controls `21/21`, with no matching slow tests in other projects.
- Windows-native UI/managed-WSL lifecycle: `not run` from WSL. Interactive UI/provider launch: `not run`. Publication/push/merge/root sync/cleanup: `not requested` and not performed.

## Validation Strategy

All executable tests, artifact builds, documentation validation, cleanup verification, defect repair, and commits occur in Phase 2 as one QA closure pass over the complete Phase 1 source candidate. The subdivisions below are proof groups within that single QA phase, not additional implementation or QA phases.

### Upstream focused proof

- G2 pre-read/post-read/finish/idle-retirement/coalesced-successor/completion-wait/cancel tests, including deliberate replacement of the old no-replacement contract test;
- G3 HTTP/provider-latched A → M → B tests for manual no-tail/retained-tail, automatic ordinary replay, synthetic replay fallback, automatic no-replay continuation, and repeated predecessor summary, with summary/replay-source bounds, typed provenance, forged-metadata/public-update negatives, fork/export/import/legacy coverage, subsequent-provider-input ordering, reminders/staged-context/plugin/assistant-parent targeting, persisted/catalog identity, and response-parent assertions;
- G4 deterministic ordinary, command-bearing, and payload-identical SubtaskPart containing-message/later-user tests with exact task identity, typed provenance, forged-metadata negatives, synthetic-continuation ordering, provider-input, and response-parent assertions;
- existing Runner ensureRunning/submit/commit/shell/cancel suites;
- existing synchronous summarize, ACP Compact, prompt_async, active-follow-up, manual-compaction-and-Stop, automatic/overflow/replay/continue, repeated compaction, metadata/catalog, SubtaskPart, and disposal tests;
- formatting and package typecheck per upstream policy; inspect generated/API schema impact from the deliberate public part-update input narrowing and retain only required generated deltas.

### Parent focused proof

- G1 direct-start synchronous throw, exact existing route/payload, early return, lock release, Stop-before-response, repeated starts, observer deadline normalization, and zero repair reads;
- 2xx headers without body dependency; non-2xx status with available/lost body; no-status loss; reset between classification/publication; replacement; pending-observer disposal/drain; atomic/no-deadlock/no-stale publication;
- exact/alias direct submit plus Enter/Tab/click suggestion paths, preserved attachments, pre-start restoration, post-start non-restoration, newer draft, history/focus/error routing, and `/compact now` fallback;
- command-palette/public Compact composer non-mutation;
- non-Compact runtime-action response/result/restoration non-regression;
- all three LiveSmoke Compact callers synchronized on new marker/region authority before terminal Ready/region acceptance;
- existing marker/summary/failure/catalog/current-seam, repeated-region, predecessor/replay/continuation, and active-follow-up projection tests.

### Exact selected-sidecar proof

- Extend deterministic fake-provider smoke with readiness/release gates: hold provider completion, require Compact's caller to return and Stop to post before release, then inspect marker/summary/B/catalog identities without judging prose.
- Run matching `Risk=RuntimeSidecar` tests through `bash scripts/run-slow-tests-with-sidecar.sh`; run all-slow when test-selection policy requires it.
- Source/fake-transport proof is supplemental; the exact selected artifact is mandatory for route/Runner claims.

### Broad repository proof

- appropriate zero-warning solution build;
- `bash scripts/run-fast-tests.sh`;
- every matching slow-risk group and all-slow when required;
- `git diff --check`, conflict/unresolved-index scans, stale route/contract/current-authority pin scans, exact gitlink/resolver/SidecarEnsure equality, intentional historical-plan identity retention, parent/upstream cleanliness, and secret/private-data review;
- Windows `Risk=RuntimeWslLifecycle` and Windows-native visual launch: `not run` from WSL; no new visual affordance is planned.

## Assumptions And Proof Disposition

| Assumption | Planning state | Required proof |
| --- | --- | --- |
| TUI and shared app detach Compact from command completion. | proven from exact selected source | source non-regression only |
| Desktop has no separate compaction transport. | proven from exact selected source | source non-regression only |
| Existing `/summarize` starts Runner work in instance scope before provider completion. | proven from source | G1/exact sidecar |
| Cancelling the HTTP waiter does not own/cancel the Runner. | source-supported | G1 deadline plus selected-sidecar proof |
| Direct `HttpClient.SendAsync` return is the strongest available local-start boundary without a new protocol. | proven from .NET/current transport shape | G1 synchronous-throw/request-entry proof |
| Status-first response classification can retain non-2xx identity when body reading fails. | implemented and proven | G1 status/body-loss matrix passed |
| One bounded observer settlement chain can close admission and drain after locks release, before transport disposal. | implemented and proven after disposal-order repair | G1 repeated/reset/dispose/deadlock matrix passed |
| Request-error publication can recheck ownership atomically with state mutation and captured notification. | implemented and proven | G1 reset-between-classification/publication proof passed |
| Runner can express one coalesced successor without another owner. | implemented and proven | G2 and selected-artifact proof passed |
| `CompactionPart.messageID` is the canonical marker owner. | proven from schema/current projection | G3 |
| Prefix filtering can preserve existing model order while excluding M/B. | implemented and proven | G3 model-input assertion passed |
| Owner-adjacent model-consumption projection can place completed summary/task plus automatic retained/replay/continuation continuity before B using canonical links and typed server provenance, without trusting metadata, rewriting persisted/catalog order, or creating another lifecycle owner. | human decision locked, implemented, and proven | strengthened G3/G4, plugin, subsequent-provider-input, catalog, and artifact assertions passed |
| Persisted/read schemas can expose typed provenance while prompt/create/public-update inputs cannot author it and internal updates preserve it. | implemented and proven | schema, endpoint, forged-write, internal-update, and plugin tests passed |
| Fork/export/import can preserve valid provenance without dangling or cross-session identities, while legacy absence remains valid. | implemented and proven | remap, round-trip, malformed/dangling rejection, and legacy tests passed |
| Existing SSE/event reducers are sufficient completion truth. | proven from current implementation | focused/broad non-regression |
| LiveSmoke can replace immediate Ready with new marker/region authority without product polling. | proven from controlled caller/current catalog APIs | focused LiveSmoke tests plus selected artifact |

## Coverage Register

| Obligation | Evidence boundary | State |
| --- | --- | --- |
| TUI command/draft/request/Stop/events | command, keymap, autocomplete, SDK, prompt, sync | covered |
| Desktop/shared app command/draft/request/Stop/events | shared app command/context/prompt/sync plus Desktop renderer | covered |
| Alternate route/API inventory | summarize, prompt_async, v2 compact, TUI control, ACP | covered |
| Parent draft/runtime/transport/Stop/lifecycle | both composer transactions, direct start, status classification, atomic publication, mutation, deadline, reset/dispose/drain | focused, fast, exact-artifact, lifecycle, all-slow, and rebuild proof passed |
| Runner terminal handoff | Runner state, SessionRunState map/idle, active admissions | G2 source and selected-artifact proof passed |
| Marker owner/prefix/model order/A→M→B | latest, run loop, compaction, reminders, staged context, plugin transform, retained tail, ordinary/synthetic replay, no-replay continuation, repeated predecessor, SubtaskPart, persisted/catalog projection | G3/G4, malicious plugin, and selected-artifact proof passed |
| Typed provenance authority | persisted/read schema, prompt/create input, public part update, internal update, compaction/Subtask producers, projection consumers, fork, CLI export, ShareNext sync, import, legacy absence | implementation, interchange, plugin, fork/export/import, and legacy source proof passed |
| Candidate B/catalog coherence | current persisted/event projection | source, parent, exact-artifact, and broad non-regression passed |
| Controlled Compact callers | Controls, Runtime tests, three LiveSmoke paths | focused and broad final-tree proof passed |
| Selected artifact/provenance/handoff | resolver pin, SidecarEnsure pin, current docs/decisions, gitlink/workflow | exact identity `905ea97f`, parent candidate `d39a532e`, forced artifact, runtime proof, docs, and local handoff complete |

## Flat Done Ledger

- [x] Re-read current workflow, product, plan-routing, parity, compaction, and validation authority.
- [x] Re-verify the retained exclusive plan-artifact worktree and exact selected upstream baseline.
- [x] Deep-trace selected TUI compaction command, draft, request, Stop, events, and follow-ups.
- [x] Deep-trace shared app and Desktop compaction command, draft, request, Stop, events, and follow-ups.
- [x] Inventory summarize, prompt_async, v2 compact, TUI control, ACP, Runner, and marker-owner seams.
- [x] Trace the minimum safe OpenCodeAvalonia background-observer/lifecycle realization.
- [x] Compare current Plan v3 against direct parity and run the Reduction Check.
- [x] Remove custom-route, tri-state, atomic-marker, settlement, freshness, and external-capability machinery from current scope.
- [x] Retain and isolate the two source-proven Runner and marker-owner correctness repairs.
- [x] Freeze and independently review Plan v4.
- [x] Admit PV4-P1–P3: direct-start/classification/lifecycle, falsifying Runner proof, and controlled-caller/current-identity closure.
- [x] Reconcile the findings into Plan v5 without restoring removed Plan v3 machinery.
- [x] Target-verify the Plan v5 corrections.
- [x] Record final planning saturation and implementation handoff.
- [x] Run a fresh deep source-review wave across comprehensive, parent lifecycle, selected-sidecar, event-edge, and proof-quality boundaries.
- [x] Admit the source-proven owner-adjacent model-consumption omission and repair A5, D6, M5, G3, G4, implementation, acceptance, and proof coverage without adding durable state or another owner.
- [x] Target-verify the Plan v6 parent lifecycle and proof closure, and identify the remaining automatic replay/continuation owner-order omission.
- [x] Repair M-owned ordinary/synthetic replay, no-replay continuation, and repeated-predecessor G3 coverage without adding durable state or another owner.
- [x] Target-verify the Plan v7 replay/continuation correction.
- [x] Lock execution to one complete provisional source implementation phase followed by one complete QA/repair/cleanup/docs/artifact/handoff phase.
- [x] Add explicit deletion criteria for superseded Compact-specific code, obsolete Runner behavior, duplicate owners, temporary shims, stale comments/docs, and unused refactor debris while preserving audited shared callers.
- [x] Complete three source-candidate review barriers and reject arbitrary metadata plus payload-equality inference as an authoritative continuity-owner mechanism.
- [x] Obtain and lock the human decision that continuity provenance is typed and server-owned, not caller-writable metadata.
- [x] Map persisted `TextPart`, public `TextPartInput`, public full-part update, trusted internal update, fork, export, and import seams needed to implement that decision.
- [x] Complete the upstream source implementation and G2–G4/interchange/provenance/fork/export/import proof at `9d6d26cc91a0921e499556d9f38f00aaf3133f23`.
- [x] Add and pass the final malicious plugin-transform provenance proof plus deterministic catalog pagination repair in additive upstream commit `8eebef0d4195fc50afe6a1a0c25f31cd226cb74f`.
- [x] Pass the final changed upstream focused set, five affected package typechecks, canonical generator twice with clean second run, and Prettier.
- [x] Commit the parent prevalidation candidate with exact gitlink, both pins, current docs, and reconciled Plan v8.
- [x] Run focused SidecarEnsure, forced exact selected-source build, selected-artifact RuntimeSidecar/RuntimeLifecycle, rebuild, fast, and all-slow proof.
- [x] Repair and exactly/broadly reprove the disposal deadlock plus selected-artifact test contract defects.
- [x] Reconcile final evidence/current-state wording and create the clean parent handoff commit.
- [x] Admit the final in-place plugin mutation trust-boundary finding and repair it by value-snapshotting every trusted discriminated provenance variant in additive upstream commit `81e6b3591d3bb3c28c925a824d75b1e84e9cb1e9`.
- [x] Pass the strengthened exact malicious plugin proof, full prompt/plugin-trigger focused suites, five package typechecks, Prettier, and two-pass generator cleanliness for the final upstream repair.
- [x] Commit the parent gitlink/pins/current-docs candidate for `81e6b3591d3bb3c28c925a824d75b1e84e9cb1e9` before artifact provisioning; its exact SHA is recorded by the final evidence reconciliation.
- [x] Run focused SidecarEnsure, forced exact selected-source `linux-x64` build, parent typed-provenance proof, rebuild, fast, matching risk groups, all-slow, docs/hygiene, and final evidence reconciliation.
- [x] Create the final clean parent evidence commit and canonical terminal receipt; the commit/Plan identities are reported externally because they cannot self-embed.
- [x] Preserve strategy generation 5 logical attempt 2 at two counted failures and classify the unprotected compaction hook as a packet-closure miss.
- [x] Apply the investigation-barrier-1 `SUBTRACT` disposition as strategy generation 6 logical attempt 1: one shared cloned/sanitized plugin-to-model-conversion boundary and no snapshot/restoration state.
- [x] Pass both causal malicious integrations, both temporary-bypass expected failures/restored passes, full affected upstream suites, five package typechecks, two-pass generator cleanliness, and formatting at upstream `905ea97fefc62b70433a32ea0bece598acaf76a2`.
- [x] Repair and pass LiveSmoke marker/activity/region completion `6/6` and parent four-variant/malformed provenance parser `5/5`.
- [x] Commit aligned parent candidate `d39a532eaf9d0b26b68fefb3e8b489ada3ae6df5` with gitlink/pins/tests/docs for `905ea97fefc62b70433a32ea0bece598acaf76a2` before provisioning.
- [x] Run focused SidecarEnsure, forced exact selected-source `linux-x64` build, focused parent gates, rebuild, fast, matching risk groups, all-slow, final hygiene, and evidence reconciliation.
- [x] Create the final clean parent handoff commit and canonical terminal receipt for strategy generation 6; exact final identities are reported externally because they cannot self-embed.

## Manual Blocker And Bypass Ledger

| Item | Status | Bypass | Required later disposition |
| --- | --- | --- | --- |
| TUI/Desktop parity investigation | exact selected-source paths traced; no app launch; Plan v4 findings repaired, Plan v5 targeted-verified, and implementation source non-regression passed | none | complete |
| Product implementation | upstream strategy-generation-6 repair complete at `905ea97fefc62b70433a32ea0bece598acaf76a2`; parent M6/parser repair committed in candidate `d39a532eaf9d0b26b68fefb3e8b489ada3ae6df5` | none | complete |
| Upstream/parent executable proofs | all required focused, causal-bypass, affected, typecheck, generator, format, build, fast, matching-risk, exact-artifact, all-slow, docs, and hygiene proof passed | none | complete |
| Current-RID selected sidecar | forced and helper-provisioned exact `linux-x64` artifact for `905ea97fefc62b70433a32ea0bece598acaf76a2` passed provenance and runtime proof | none | complete |
| Provider/LLM judgment | not required | none | deterministic gated fake provider only; never judge prose |
| Windows UI/ManagedWsl lifecycle | operator-owned and `not run` from WSL | none | report `not run`; no visual claim |
| Upstream publication | `not requested`; final selected commit is local-only | none | finish local upstream-plus-parent unit first; publish only on authorized closeout |

## Integration Generation 1 QA Continuation

### Transfer And Identity

- Logical attempt: integration generation 1, logical attempt 1, counted failures 0. This is a continuation of selected strategy generation 6; no counter increment or strategy reset was applied.
- Parent merge base: `c18e80b6bb413d243e25c654f3646c847e16d386`; first parent before merge: `f08cc4b40e1f97f4685e64a4116bfb97f8c53b1b`; integration parent: `4451f0e54d45803886309921d1d56aa36a5add2d`.
- Upstream selected merge: `c1ca7844d0f2062c40c2c9e869a736760f1d0740`, tree `a111611ed50381477a66ffbff2164d7e633a65fa`, parents `905ea97fefc62b70433a32ea0bece598acaf76a2` and `5d9dad8d10c1fa195dcb9d60ccf179aa98a9435f`.
- Exact selected identity: `1.18.13-avalonia.dev`, `linux-x64`, parent gitlink/resolver/SidecarEnsure source `bb33ea685b79327f67b06acb1e9f76efc956a661`. Publication remains not requested and the worktree is retained.

### Conflict And Semantic Resolution Inventory

- Current-state, compatibility, control-contract, and both sidecar decisions retain the integration line's v1.18.13, selected-event, large-response, provider-catalog, private-state, atomic-tool, and slot-gated Task facts while adding Compact local-start/observer, typed provenance, owner-adjacent ordering, and the merged `c1ca7844` identity. Historical identities remain explicitly historical.
- Snapshot import and new-conversation reset retire Compact observer admission under the event-application owner, then mutate public state through the integration generation's `MutatePublicStateAsync` projection owner; lifecycle release precedes observer drain.
- Disposal cancels lifecycle work before lock waits, captures transcript drain, acquires mutation then event then state ownership, closes Compact admission, commits the integration generation's disposed/frozen observer state, releases all locks, drains Compact observers, and only then tears down subscriptions/transport. General observer completion and Compact observer retirement therefore share one terminal ordering without lock inversion.
- Selected/global connection retirement keeps the compaction branch's move of retirement admission under `_eventApplicationLock` and the integration generation's public-state projection/change-kind publication. It does not retain the superseded pre-lock retirement or old receipt mutation shape.
- The Runtime test server fixture retains both `TimeProvider? timeProvider` and `OpenCodeRuntimeAcquisitionKind acquisitionKind`; selected-response and Compact deadline tests therefore exercise one merged fixture rather than mutually exclusive signatures.
- Resolver, SidecarEnsure, docs, and gitlink are aligned to additive upstream repair `bb33ea685b79327f67b06acb1e9f76efc956a661`; SidecarEnsure retains the integration generation's authoritative `packages/opencode` workspace boundary.
- All auto-merged production/test/docs paths from both lineages are inspected as one closure set before commit. The retained integration mechanisms are selected/global event authentication and retirement, semantic observer reservations, reconnect/lifecycle, active-follow-up cohorts, complete large transcript/event parsing, provider-catalog route state, private state-root launch hardening, source-workspace normalization, atomic tool registration, slot-gated Task admission, selected-event SDK/app alignment, duplicate-render containment, and v1.18.13 artifact routes. The retained compaction mechanisms are composer neutrality/ownership, one direct-start observer lane, Stop independence, typed provenance parsing/projection, listener-first LiveSmoke completion, and no Ready-only completion path.

### Integration Failure And Rerun Record

- Initial upstream dependency install failed because noninteractive postinstall could not resolve the existing Bun executable; rerun with `$HOME/.bun/bin` on `PATH` passed. No dependency or tool was installed by this task.
- One nonserialized upstream affected run failed from shared database interference; the serialized affected rerun passed `291` with `2` skips.
- A post-generation aggregate failed because an older HTTP SDK test still sent public `part`; the controlled caller was changed to `partUpdateInput`. SDK and final 30-task monorepo typecheck then passed. The final serialized 11-file affected aggregate after that caller correction remains the first upstream continuation proof below.
- Inherited exact focused upstream proof passed `222` with `2` skips; core passed `74/74`; HTTP SDK passed `24/24`; package and final 30-task monorepo typecheck passed; canonical SDK generation was idempotent with digest `a8f31f87022df9394771d8e3fa127e57a3e0e139`; formatting and secret scan passed. These are transfer evidence for committed upstream tree `c1ca7844`, subject to the required final affected aggregate rerun.
- The post-generation residual aggregate first failed `287` passed, `2` skipped, `5` failed. One prompt exact rerun passed without mutation and remains intermittent/shared-run evidence. Four failures were stale physical-`filterCompacted` ordering assertions; deterministic monotonic fixture timestamps plus assertions against `MessageV2.modelTurn(...).messages` repaired the tests without changing persisted physical order. Corrected projection cases passed `4/4`, and the transferred canonical eleven-file aggregate passed `292` with `2` skips.
- Final additive upstream closure at `bb33ea685b79327f67b06acb1e9f76efc956a661`: the canonical SDK generator ran twice from the upstream root with no generated delta and stable second-run working diff; the OpenCode package typecheck and 30-task monorepo typecheck passed; broad affected selections passed `316` with `5` skips, `307` with `2` skips, and `298` with `2` skips while reconstructing the transferred selection, all with zero failures. The generator touched no generated file, so the transferred canonical eleven-file rerun remained current. Prettier, diff, unresolved-index, conflict-marker, and sanitized secret checks passed. One first hygiene shell invocation failed before executing because of malformed quoting; the corrected command passed and changed no file.
- Parent focused proof after realignment passed Runtime compile with zero warnings/errors, Compact `36/36`, reconnect/provenance/catalog `28/28`, reset/replacement/disposal `46/46`, Controls Composer `74/74`, and deterministic LiveSmoke `30/30`.
- The first focused SidecarEnsure run was intentionally before the aligned parent candidate existed and failed `14` identity-dependent tests because `HEAD` still recorded `c1ca7844` while source expected `bb33ea68`; `336` passed and one Windows-only test skipped. After additive aligned candidate `e57d299155f188a2e39fe66ee7ee273fbe2153eb` (tree `37bcd283f907b08f7e0eccde9b903bd294270d07`, parent `d8f210a02d16376cfda9836cc09a6ce7f651a6b7`) committed the exact gitlink and pins, SidecarEnsure passed `350` with one Windows-only skip and focused resolver/gitlink/provenance passed `3/3`.
- Forced exact selected-source provisioning passed with Bun `1.3.14`, version `1.18.13-avalonia.dev`, source/gitlink `bb33ea685b79327f67b06acb1e9f76efc956a661`, RID `linux-x64`, executable name `opencode`, identity hash `8BB81F731673020331A1842BA2091641A11C6034B889F3F463D9BEB2F2471668`, and source-workspace-cold status only. The ignored executable snapshot is `180799616` bytes, mode `755`, SHA-256 `41D0BEFCD105441F3254149F1E41DE0D386D3D788A7E2D2FDC423F2ED91FCB61`. Its detached authority is `231` bytes, mode `600`, SHA-256 `35B54B33208E4577D9B9B3C8F217815F7C407A715EA33F3DBA30F7859F7712F6`; these ignored files are proof evidence, not intended Git content. Dependency-cache-cold is not claimed.
- The first `Risk=RuntimeSidecar` run passed `70` tests and failed `CustomSidecarArtifactCompactionReleasesStopAndConvergesAuthoritativeHandoff` while its initial session observed unrelated default private-state approvals. Exact rerun reproduced the failure. The test alone among nineteen Runtime smoke starts omitted `PrivateSidecarStateRoot`, so its process used the machine-default state instead of the fixture's isolated fake-provider root. Adding the same explicit isolated root used by all eighteen siblings repaired the harness without changing production behavior, limits, retries, fallbacks, provider logic, or the selected causal signature. Exact rerun passed `1/1`; full `RuntimeSidecar` passed `71/71`.
- Final matching slow proof passed `RuntimeLifecycle 12/12` (including large-response/catalog independence), `RuntimeReconnect 1/1`, and `BuildIntegration 1/1`. Complete all-slow passed Runtime `35/35` and Controls `21/21`; other projects had no matching slow tests. Final serialized solution rebuild passed with zero warnings/errors. Canonical fast passed Core `36/36`, Runtime `1448` with `8` expected platform/fixture skips, Controls `606/606`, DebugHost `89/89`, Zellij SampleHost `329/329`, LSP Broker `13/13`, deterministic LiveSmoke `30/30`, and Controls Shaping `5/5`.
- Final exact gitlink/resolver/SidecarEnsure/docs equality, upstream cleanliness, generated-drift status, stale current-pin/version/`summarize_async`/legacy metadata-authority scans, conflict/unresolved-index checks, diff whitespace, known-secret review, artifact rehash/mode checks, and tracked status/history review passed. The first generic conflict scan matched a CommonMark Setext heading fixture, and the first generic Developer Tools scan matched the repository's prohibition-test literals; narrowed semantic scans excluded those intentional fixtures and passed. No artifact bytes changed after proof.
- Windows `RuntimeWslLifecycle`, Windows-native UI, interactive UI, real provider/LLM, publication, push, remote integration, protected-root sync, and cleanup were not run or performed, as required. No provider-quality judgment or raw sensitive evidence was used.

### Integration Generation 1 Flat Done Ledger

- [x] Re-read repository authority and the complete designated plan; verify exclusive transferred worktree, parent merge, and clean selected upstream tree.
- [x] Reconstruct both parent lineages, all 11 conflict stages, the selected causal signature, and directly reached auto-merged mechanism set.
- [x] Resolve Runtime snapshot/reset/disposal/event-retirement conflicts by semantic synthesis rather than blanket side selection.
- [x] Retain both Runtime test fixture controls and align version/source pins/docs to `1.18.13-avalonia.dev` plus `c1ca7844d0f2062c40c2c9e869a736760f1d0740`.
- [x] Pass conflict-marker, unresolved-index, focused cross-lineage Runtime/Controls/LiveSmoke/provenance/parser/catalog proof and commit parent merge candidate `d8f210a02d16376cfda9836cc09a6ce7f651a6b7`.
- [x] Repair the four stale physical-order assertions, preserve deterministic model-projection coverage, run generator/typecheck/format/affected proof, and commit clean additive upstream source `bb33ea685b79327f67b06acb1e9f76efc956a661`.
- [x] Commit parent gitlink/pins/current-docs candidate `e57d299155f188a2e39fe66ee7ee273fbe2153eb` aligned to `bb33ea685b79327f67b06acb1e9f76efc956a661` after focused mechanism proof.
- [x] Run focused SidecarEnsure/resolver/gitlink proof and force-provision the exact committed `linux-x64` selected artifact with detached authority receipt.
- [x] Repair the one non-isolated live-compaction harness, rerun its exact test, and pass `Risk=RuntimeSidecar`, `Risk=RuntimeLifecycle`, `Risk=RuntimeReconnect`, `Risk=BuildIntegration`, complete all-slow, zero-warning serialized rebuild, and canonical fast proof.
- [x] Reconcile final docs/evidence and stage the final additive parent QA handoff commit after hygiene; its exact identity is reported externally because a commit cannot embed its own SHA.

### Integration Generation 1 Manual Blocker And Bypass Ledger

| Item | Status | Bypass | Required later disposition |
| --- | --- | --- | --- |
| Parent integration merge | semantically resolved, focused-proven, and committed as `d8f210a02d16376cfda9836cc09a6ce7f651a6b7` in the exclusive assigned worktree | none | complete |
| Final upstream affected aggregate | stale physical-order assertions repaired; transferred canonical aggregate passed `292` with `2` skips; final generator produced no generated delta; additional affected selections passed with zero failures; additive commit is clean at `bb33ea685b79327f67b06acb1e9f76efc956a661` | none | complete |
| Exact current-RID sidecar | forced `linux-x64` provision from committed parent gitlink passed; executable and detached-authority digest/size/mode plus live Runtime proof are recorded above | none | complete |
| Windows UI/ManagedWsl lifecycle | operator-owned and `not run` from WSL | none | report `not run`; no Windows or visual claim |
| Provider/LLM judgment and GUI launch | not required and not run | none | deterministic fake-provider/artifact proof only; never judge prose |
| Upstream/parent publication and cleanup | not requested and prohibited for this continuation; local-only gitlink and retained worktree are intentional | none | local completion is complete; separately authorized closeout only |

## Residual Risks And Accepted Parity Limitations

- There is deliberately no remote admission acknowledgement. A transport loss after local request start cannot prove whether the server admitted M. The command remains consumed, no retry occurs, and later ordinary facts are authoritative.
- The 30-second detached observer may cancel its HTTP waiter while the instance-scoped Runner continues. This intended selected-client parity tradeoff passed exact-sidecar proof.
- Current upstream marker message and part writes remain separate. A rare partial persistence failure is not repaired by this plan.
- Current upstream permits repeated manual/automatic marker admissions and does not add a one-unsettled-marker invariant here.
- Stop or failure before a summary assistant exists can leave a physical marker without a terminal summary. Current failure-without-collapse presentation remains authoritative; durable settlement is deferred hardening.
- TUI silently ignores many summarize errors and shared app may produce an unhandled rejection. OpenCodeAvalonia improves only task observation/lifecycle hygiene; it does not add a new operation state model.
- Legacy persisted/generated continuity records without typed provenance remain decodable, but only canonical structural links may establish ownership. The implementation deliberately does not reinterpret old arbitrary metadata as trusted provenance or add a backfill migration.

## Expansion Options

- Add exact remote compaction admission with a fixed async route only if a future caller explicitly requires proof stronger than selected TUI/Desktop parity.
- Consider v2 session migration only as a separate project after native v2 Compact is available, its admission/execution/event contracts are pinned, and deterministic terminal-handoff and A → M → B proofs pass; current v2 presence or projection compatibility alone is insufficient.
- Promote atomic marker-plus-part persistence, duplicate suppression, and durable cancellation/error settlement as one separately reviewed upstream consistency project.
- Add idempotent operation identity or crash-time orphan recovery only with an explicit retry/recovery contract and accepted protocol/persistence complexity.
- Standardize external endpoint Compact capability only after a verified external route contract; do not probe dynamically.

## Review Record

- Historical Plan v3 semantic hash: `ab539ff6c3c166ef856df64b5753626c754866dbbfc73cbb429521dfc1551c93`; targeted review `session-id-0033` verified that prior architecture before the user requested a parity-first reduction.
- Comprehensive selected TUI/Desktop/server investigation: `session-id-0032`; result found no need for `summarize_async`, confirmed real A→M→B and Runner terminal-boundary defects, and classified atomic marker/settlement work as broader hardening.
- Bounded parent lifecycle investigation: `session-id-0031`; result selected existing-route detach plus bounded observer normalization, one lifecycle drain, and Compact attachment preservation.
- Frozen Plan v4 SHA-256 `87b1dcd0f735ca07143ec6073f25620236c300f97fa2260ec15e1015e51db4e1`; comprehensive review `session-id-0030` returned `verified-with-findings` and admitted PV4-P1–P3.
- Plan v5 semantic delta: direct `HttpClient.SendAsync` start handshake; status-first response classification; atomic current-owner request-error publication; no-deadlock repeated-observer drain; post-final-read exactly-one-successor proof; deterministic Subtask sibling proof; LiveSmoke completion synchronization; and complete current pin/decision/doc inventory.
- Frozen Plan v5 SHA-256 `925cec2499c605c6ae3f53a702b4c14ad25f1df66fa517779c2ce2d9223d0ca8`; targeted verification `session-id-0029` returned `targeted-verified` with no remaining findings, blockers, human decisions, expansion signals, or partial coverage.
- Administrative saturation/receipt updates after verification changed no Plan v5 semantic decision, acceptance, mechanism, proof gate, scope, or implementation sequence.
- The later concise implementation summary and explicit V1/v2 scope clarification restate the already-reviewed existing-route, no-new-API boundary and change no Plan v5 semantic decision, acceptance, mechanism, proof gate, or implementation sequence.
- Deep source-review wave: comprehensive `session-id-0028`, parent lifecycle `session-id-0024`, selected-sidecar `session-id-0027`, event edge `session-id-0026`, and proof quality `session-id-0025`. The selected-sidecar lane completed and admitted one P1: parent/exit correction alone can still feed the provider `[M, B, summary(M)]`. The other broad lanes returned useful evidence but incomplete terminal coverage, so Plan v6 requires narrower targeted closure rather than claiming renewed saturation.
- Plan v6 candidate remediation adds owner-adjacent model-consumption ordering while preserving persisted/catalog authority, strengthens G3/G4 to inspect subsequent provider input and same-mechanism Subtask forms, and adds no endpoint, polling, retry, durable reorder, queue, worker, or new state owner.
- Plan v6 targeted wave: owner/order `session-id-0023`, parent lifecycle `session-id-0019`, event/catalog `session-id-0022`, proof/provenance `session-id-0021`, and comprehensive closure `session-id-0020`. Parent lifecycle and proof/provenance targeted-verified. Owner/order and event/catalog independently admitted the same P1: summary adjacency alone leaves automatic replay/continuation physically after B and able to become the latest semantic user. The broader closure lane missed that concrete automatic form, so the narrower duplicate finding controls remediation.
- Plan v7 candidate extends the existing pure model-consumption correction to M-owned ordinary replay, synthetic replay fallback, automatic no-replay continuation, and repeated predecessor-summary forms using existing owner metadata. It preserves current persistence, Candidate B catalog identities, event authority, and no-polling behavior.
- Frozen Plan v7 semantic candidate SHA-256 `239a7170b03f69fbcda64a74e54389505da40455d2bdd4a2fadee77a4b588294`; targeted replay/continuation verification `session-id-0018` returned `targeted-verified` with no findings, blockers, decisions, or partial coverage. The verification confirmed the repaired A5/A7 mechanism cannot fail while strengthened G3 predicates pass and requires no new state, durable reorder, protocol, or lifecycle owner.
- Administrative Plan v7 saturation, receipt, and next-action updates after targeted verification change no semantic decision, acceptance, mechanism, proof gate, scope, or implementation sequence.
- Sidecar-first simplification review: broad investigation `session-id-0017` established the full producer-to-consumer comparison but ended before synthesis; fresh bounded Reduction Check `session-id-0016` returned `targeted-verified`. It confirmed the timeout/Stop symptom is a Runtime lifecycle mismatch against a valid completion-waiting external route, while Runner handoff and containing-owner/model-order defects are independent mandatory sidecar corrections. Changing `/summarize`, adding an async endpoint or mode, adding durable admission acknowledgment, or migrating to unavailable v2 Compact would move or enlarge total current-scope complexity and would delete no event/catalog/SampleHost machinery beyond Plan v7. Exact Plan v7 semantic delta: none.
- The user-locked two-phase execution consolidation replaces the prior mechanism-by-mechanism implementation phases with one source implementation pass and one QA closure pass. It preserves every reviewed acceptance, mechanism, G1–G4 predicate, exact-artifact requirement, documentation/provenance obligation, and local handoff requirement; only execution ownership/sequencing is consolidated. QA starts with G1–G4 and may repair production defects before broad expansion, so no unvalidated implementation candidate is treated as completion. Explicit cleanup acceptance now rejects dead/superseded code and compatibility debris rather than retaining parallel refactor paths.
- Three later source-candidate review barriers disproved six source-ready claims. The third barrier found no distinct safe route while arbitrary metadata remained the proposed ownership authority and identified five remaining P1 groups: Runner Busy publication ordering, current-turn/reminder targeting, provenance authority, exact Subtask-output matching, and Compact attachment preservation. The user resolved the only product-level choice by selecting typed server-owned provenance and requested that it be locked before implementation resumes.
- Plan v8 records that lock. It keeps Plan v7's observable lifecycle, V1 route, physical/catalog authority, and no-new-worker boundary, but replaces metadata-key and payload-equality ownership with canonical links plus protected typed provenance; narrows public mutation input accordingly; and adds fork/export/import/legacy proof. Exact internal type/member names remain implementation-revisable because the locked contract is ownership authority and behavior, not a particular spelling.
- Strategy history after that review: `8eebef0d` was counted failure one because it retained provenance by reference; `81e6b359` was counted failure two because its test invoked a separate helper inside the plugin rather than proving the production handoff. The unprotected compaction hook was a packet-closure miss, not a third counted failure. Investigation barrier 1 admitted a materially different route and the coordinator disposition was `SUBTRACT`.
- Open strategy generation 6 logical attempt 1, within-generation count zero: additive upstream `905ea97fefc62b70433a32ea0bece598acaf76a2` deletes snapshot/restoration and identity-map machinery, routes prompt and compaction through the same stateless cloned/sanitized boundary, and causally proves each production call site by spying on the exact conversion graph plus temporary bypass. The implementation changes no route, owner, queue, worker, timeout, retry, polling, fallback, migration, shim, or UI.

## Integration Generation 1 QA Repair — Logical Attempt 2

### Failure, Strategy, And Reduction State

- The previous integration-generation-1 owner canonically claimed the whole packet and proof inventory complete. A complete adversarial review directly disproved the typed-provenance-only invariant: `CompactionRegionProjection.protocol(...)` and GitHub Copilot continuation initiator classification still trusted legacy caller metadata while internal producers wrote typed `serverProvenance`.
- Current state is integration generation 1, logical attempt 2, counted failures 1. Strategy generation 6 remains the accepted baseline; no counter reset or independent increment was applied by this QA owner.
- Coordinator Reduction Check disposition is **SUBTRACT**. Upstream commit `7572027020a751437d51465831ef4e06a8a37b83` removes the two obsolete metadata authority reads and consumes the existing typed field. It adds no abstraction, compatibility fallback, migration, alias, state, endpoint, protocol, worker, lifecycle owner, retry, polling, timeout, or UI.
- The causal signature remains one typed provenance owner, one model-only projection, one Runner/coalesced successor, and one stateless plugin-to-model conversion boundary. Metadata remains preserved and opaque with zero compaction ownership or Copilot initiator authority.

### Mechanism Closure And Upstream Proof

- Exact production legacy-key closure found only `packages/core/src/session/compaction-region.ts` and `packages/opencode/src/plugin/github-copilot/copilot.ts`; post-repair production scans under both source trees are empty. The remaining exact keys occur only in forged-metadata negative fixtures.
- Catalog proof now covers typed replay source accounting, typed continuation exclusion, semantic count `2` from one canonical replay plus one ordinary forged-metadata row, preserved physical count `4`, and no contradictory-owner failure from forged legacy keys.
- Copilot proof covers typed automatic continuation as agent initiated, forged metadata as non-authoritative, ordinary/manual prompt behavior, manual compaction marker behavior, and subagent behavior.
- Interchange proof covers exact fork remapping of all message/part references for compaction replay, compaction continuation, Subtask output, and Subtask continuation; JSON CLI export/import preservation; legacy absence; malformed discriminator, dangling owner, concrete cross-session owner, wrong target, and invalid source direction rejection before persistence; and ShareNext propagation of all four variants.
- Runner proof covers pre-final-read and post-final-read admissions, three completion-waiting admissions sharing one coalesced successor result, idle-publication serialization, actual lifecycle-map Busy-over-Idle ownership, Busy-publication failure before provider work, active-plus-pending cancellation, and the existing HTTP `prompt_async` detached cohort path.
- Focused proof passed catalog `1/1`, Copilot `5/5`, fork/import/export `2/2`, ShareNext `1/1`, Runner `14/14`, lifecycle map `1/1`, and HTTP `prompt_async` `1/1`. The complete reached OpenCode aggregate passed `292` with `2` platform skips; relevant core projection/migration passed `27/27`.
- Five package typechecks passed. The canonical monorepo typecheck passed `30/30` tasks. The legacy SDK generator ran twice with identical whole-diff digest `d71286275d93c60641712de36c1b430de2df9da4ac2652f525e1437181b4a52d` and no generated delta. Prettier, diff whitespace, unresolved-index, production legacy-key, generated-drift, and sanitized secret checks passed.
- Aligned-parent prevalidation passed Runtime Compact/provenance/catalog/lifecycle/reconnect `34/34`, Controls Composer `74/74`, and deterministic LiveSmoke compaction `7/7` under serialized builds.
- Parent alignment candidate `2b47fe87f30e6e54e313c86152261abf4e88ec03` (tree `4d3a6c5ed465c22a19171b20da62d4354d513b33`, parent `86e8b4182a02275a9735b57a7a1ed914938c4f4c`) committed the exact gitlink, Runtime resolver pin, SidecarEnsure pin, current docs/decisions, plan, and routing before artifact provisioning. Focused SidecarEnsure passed `350` with one Windows-only skip; resolver/gitlink passed `23/23`.
- Forced exact selected-source provisioning passed with Bun `1.3.14`, version `1.18.13-avalonia.dev`, source/gitlink `7572027020a751437d51465831ef4e06a8a37b83`, RID `linux-x64`, executable name `opencode`, and identity hash `8E384FF03B70BE594CFC8F9F4CA33E7952A0C58E994CC8E9B7B3796D84D84DF9`. The ignored executable is `180811904` bytes, mode `755`, SHA-256 `7FA5B567EEE0EDC5D0B97801DA96AFFD788494CD52E5728D5B3943C514FA58A9`; detached authority is `231` bytes, mode `600`, SHA-256 `947371FBE36529AC235EBF284E43906E3BEEC4D057134D36D04A766B0445649A`; the app-local stamp is `2555` bytes, mode `600`, SHA-256 `8ABD64972B6CAAFFD7283BBB2DFC7FF6A9142F2200B29A8AEACAC51308B9B6A6`. These ignored artifacts are retained proof evidence, not Git content. The build is source-workspace-cold; dependency-cache-cold is not claimed.
- Exact-artifact `RuntimeSidecar` passed `71/71`; `RuntimeLifecycle` passed `12/12`; `RuntimeReconnect` passed `1/1`; `BuildIntegration` passed `1/1`. Complete all-slow passed Runtime `35/35` and Controls `21/21`, with no matching slow tests in other projects.
- Final serialized solution rebuild passed with `0` warnings and `0` errors. Canonical fast passed Core `36/36`, Runtime `1448` with `8` expected platform/fixture skips, Controls `606/606`, DebugHost `89/89`, Zellij SampleHost `329/329`, LSP Broker `13/13`, deterministic LiveSmoke `30/30`, and Controls Shaping `5/5`.
- Windows `RuntimeWslLifecycle`, Windows-native UI, interactive UI, real provider/LLM, publication, push, remote integration, protected-root sync, and cleanup were not run or performed, as required.

### Logical Attempt 2 Failure And Rerun Ledger

- The first Runner aggregate passed `13/14`; its Busy-failure test released the failure before the second waiter deterministically reached the active run. A test-local Deferred/yield handoff repaired only synchronization; rerun passed `14/14`.
- The first interchange selection passed fork but failed CLI import because the existing test layer did not expose `Database.Service`. Adding the existing production database node to that test layer advanced the proof.
- The next CLI import run failed because the test bypassed the CLI JSON serialization boundary and supplied domain optional wrappers directly. JSON round-trip at the real export/import handoff repaired the harness; fork/import/export and ShareNext rerun passed `3/3`.
- Core typecheck passed. The first OpenCode typecheck found one generated-client type-surface narrowing requirement in Copilot plus five test-only branded-union/expectation issues. Narrowing without fallback or protocol change repaired them; final package and monorepo typechecks passed.
- The first lifecycle-map test failed before behavior because `SessionStatus.Service` was only transitive in the session-test graph. Exposing the existing node repaired the harness; exact lifecycle proof and typecheck passed.
- No failure invalidated source ownership, lifecycle order, synchronization, or the selected strategy. The supplied SUBTRACT disposition remains satisfied; no new Reduction Check was triggered.

### Integration Generation 1 Logical Attempt 2 Flat Done Ledger

- [x] Re-read repository authority and complete designated Plan v8; verify exact clean parent/upstream identities and exclusive ownership.
- [x] Rebuild the complete producer-to-consumer inventory and prove exactly two production legacy metadata consumers.
- [x] Remove both obsolete metadata authority reads and add direct catalog/Copilot negatives and typed positives.
- [x] Add all-variant fork/export/import/ShareNext/legacy interchange proof.
- [x] Add deterministic Runner terminal-boundary/coalescing/Idle/Busy/cancellation proof and lifecycle-map coverage; reprove HTTP `prompt_async` detachment.
- [x] Pass focused, affected, core, five-package, 30-task, two-pass generator, formatting, and upstream hygiene gates.
- [x] Create clean additive upstream commit `7572027020a751437d51465831ef4e06a8a37b83` (tree `ab65ede87201de1f7b9a64725615f732b2f9f0d4`, parent `bb33ea685b79327f67b06acb1e9f76efc956a661`).
- [x] Pass aligned-parent Runtime Compact/provenance/catalog/lifecycle/reconnect, Controls Composer, and deterministic LiveSmoke prevalidation.
- [x] Commit exact parent gitlink/pins/current docs candidate `2b47fe87f30e6e54e313c86152261abf4e88ec03` before artifact provisioning.
- [x] Force-provision fresh exact `linux-x64` selected artifact and record executable/authority/stamp identity.
- [x] Pass parent focused identity/parser/catalog/Compact/lifecycle/reconnect/Controls/LiveSmoke proof.
- [x] Pass all applicable risk groups, complete all-slow, serialized zero-warning rebuild, canonical fast, and final hygiene.
- [x] Reconcile final evidence and stage the clean additive parent QA handoff commit; its final identity is reported externally because a commit cannot embed itself.

### Integration Generation 1 Logical Attempt 2 Manual Blocker And Bypass Ledger

| Item | Status | Bypass | Required later disposition |
| --- | --- | --- | --- |
| Typed-authority production repair | complete and locally committed upstream | none | complete |
| Upstream proof closure | focused/affected/typecheck/generator/format/hygiene passed | none | complete |
| Parent identity and artifact | exact aligned candidate `2b47fe87` committed before forced provisioning; focused identity, artifact, risk, all-slow, rebuild, and fast proof passed | none | complete |
| Windows UI/ManagedWsl lifecycle | operator-owned and not run from WSL | none | report `not run`; no Windows/visual claim |
| Provider/LLM judgment and GUI launch | not required and not run | none | deterministic fixtures/artifact only |
| Publication, remote integration, root sync, cleanup | prohibited/not requested; local-only gitlink is intentional | none | retain worktree; separately authorized closeout only |

## Strategy Generation 7 QA Repair — Logical Attempt 1

### Failure, Investigation Barrier, And Selected Strategy

- The integration-generation-1 logical-attempt-2 owner canonically claimed the whole packet and proof inventory complete. A subsequent complete review directly disproved the same typed-provenance-only invariant a second time: repaired catalog and Copilot consumers still required writable `synthetic`, the parent transcript classifier had the same co-authority sibling, and the legacy root SDK read type omitted the persisted provenance field.
- Integration generation 1 therefore retains two counted completion/review disproofs. Lifetime history retains strategy-generation-5's two plugin disproofs, investigation barrier 1, and investigation barrier 2. The coordinator admitted a materially different **SUBTRACT** route as strategy generation 7, logical attempt 1, within-generation counted failures 0; this QA owner applied no independent counter increment or reset.
- Selected causal signature: four-variant typed `serverProvenance` plus canonical owner/source/task/type/direction links is the sole continuity role/ownership authority. `synthetic` and metadata remain writable presentation/audience data. Public prompt/update and plugin writable surfaces cannot author provenance; trusted update preserves stored provenance. Model projection, compaction catalog, Copilot, parent parser/classifier, fork/export/import/share, and generated read clients consume the typed role. Existing malformed/dangling/cross-session/wrong-target/direction validation remains fail closed; missing provenance remains ordinary.
- The focused falsifier requires one valid typed compaction continuation with `synthetic` true, false, or absent to remain owner-adjacent in model input, excluded from semantic catalog counts, Copilot agent-initiated, and hidden as parent protocol continuity. Synthetic/metadata without provenance establishes none of those roles.
- Reduction Check: **not-triggered**. The repair deletes three qualifications/casts, aligns existing type surfaces, and adds causal proof. It introduces no endpoint, protocol, migration, compatibility reader, fallback, state machine, owner, worker, retry, polling, timeout, technical limit, or alternate path.

### Complete Authority And Sibling Closure

- Preserved producers and protected boundaries: four persisted variants; internal compaction/Subtask producers; prompt/create/update provenance exclusion; trusted update preservation; pre/post plugin stripping; model projection; fork/export/import/share; v2 read/input/update types; Runner/lifecycle; parent strict parser; and exact parent/sidecar integration.
- Repaired co-authority instances: `packages/core/src/session/compaction-region.ts`, GitHub Copilot continuation initiator classification, and `OpenCodeTranscriptSemanticClassifier`. All three now classify from typed continuation provenance regardless of `synthetic` presentation.
- Repaired generated/type sibling: legacy root SDK TextPart/ToolPart reads expose the same four-variant `ContinuityProvenance` as v2. Legacy/v2 prompt and update inputs remain provenance-free. Plugin `chat.message`, `command.execute.before`, and `experimental.chat.messages.transform` writable parts use the existing provenance-free `MutablePart` projection. Copilot reads the generated field directly without an assertion cast.
- Production legacy owner-key scans are empty in upstream Core/OpenCode and parent `src/`. Remaining legacy keys are negative fixtures only. Parent synthetic checks that remain are presentation/user-authored/visible-text filters and independently exclude typed protocol roles; they do not establish continuity ownership.
- Sibling search is complete for the investigation-provided root mechanism: TextPart and ToolPart are the complete persisted/read provenance-bearing part kinds, and no additional production synthetic-qualified continuity consumer was found.

### Upstream Implementation, Earliest Proof, And Failure/Rerun Record

- Upstream additive commit `86e3fc0b15102e91c9a9006aa0b52871311b15c1` (tree `1f6121fc402a4ecc78fbf139201945945c22322d`, parent `7572027020a751437d51465831ef4e06a8a37b83`) records nine changed source/generated/test files on local `avalonia/compaction-lifecycle-ordering`; the tree is clean and local-only.
- Earliest production-boundary proof passed: compaction catalog `1/1`; generated-v2 public update `1/1`; JSON export/import `1/1`; model/schema `5/5`; Copilot `8/8`. Parent production parser/classifier passed `24/24`.
- Public update proof persists a completed typed continuation, mutates `synthetic` to false and then omits it through the actual generated v2 endpoint, and verifies preserved stored provenance, owner-adjacent model projection, and unchanged semantic catalog exclusion after each update.
- Import proof JSON-round-trips valid false/absent continuation variants and verifies typed model adjacency. Existing all-variant fork/export/import/share, malformed discriminator, dangling/cross-session owner, wrong target, invalid direction, and legacy-absence coverage remains in the affected aggregate.
- The first import extension attempted to mutate and re-import the same persisted identity and correctly failed collision validation. Test-local delete-and-reimport cycles now exercise false and absent JSON variants without weakening collision validation; the exact test then passed.
- The first OpenCode typecheck found that the expanded endpoint test directly yielded the existing Database service without listing it in the test effect-context union. Adding that existing service node to the test context repaired only harness typing; Core/OpenCode/plugin/SDK/app package typechecks passed.
- The serialized affected upstream aggregate passed `264` with `2` platform skips and zero failures across Copilot, MessageV2, prompt/A→M→B, compaction/plugin conversion, session/fork/import, generated endpoint, ShareNext, Runner/lifecycle, and processor suites. Post-format MessageV2 plus endpoint rerun passed `65/65`. Reached Core projector/migration proof passed `25/25`.
- A deliberately broader complete Core run passed `1088` and failed two unrelated CatalogV2 availability tests with Effect interruption; exact-name rerun reproduced both. The task changed neither catalog state/finalization nor those tests, and the directly reached projector/migration set passed. This extra non-required broad result remains recorded rather than being relabeled as task proof or expanding the admitted mechanism.
- The canonical SDK generator ran twice with identical intended whole-diff digest `ed97ab70f30c213257b0fe0fb95971f8b1ace6e039f86a8eb9f80bad2a5754e9`; it did not erase the frozen legacy read alignment. Prettier initially found two test files, write/check repaired them, and final changed-file formatting passed.
- The final monorepo typecheck passed `30/30` tasks. Upstream diff whitespace, unresolved index, conflict marker, production co-authority/legacy-key, generated read/write shape, and sanitized secret checks passed before commit.
- Aligned parent prevalidation passed Runtime compaction/provenance/classifier `43/43`, Controls Composer `74/74`, deterministic LiveSmoke compaction `7/7`, and Runtime-test project compile with zero warnings/errors. The candidate records the exact gitlink, resolver/SidecarEnsure pins, classifier/test repair, current docs/decisions, plan, and routing; its commit identity is reported externally because a commit cannot embed its own SHA.
- Aligned parent candidate `5b99fe83a75f8cba6d138c750f269153a8da58f6` (tree `97e330186d6f43ac7615be19869afbbd4de08b5c`, parent `b99474148373f75bf1c72bb472daa8c11d1e4c06`) records exact gitlink/resolver/SidecarEnsure source `86e3fc0b15102e91c9a9006aa0b52871311b15c1`. Focused SidecarEnsure/resolver/gitlink proof passed `373` with one Windows-only skip.
- Forced exact selected-source provisioning passed with Bun `1.3.14`, version `1.18.13-avalonia.dev`, source/gitlink `86e3fc0b15102e91c9a9006aa0b52871311b15c1`, RID `linux-x64`, executable name `opencode`, and identity hash `B8C8459B21F696EC292011E2828ED278FC39431690A46D4E7BE3F6DFD788D6D8`. The ignored executable is `180807808` bytes, mode `755`, SHA-256 `EAF1CBC2D5905F0ECAF4CEB6CF39A6FC8A081C4D34757DE4BCEBA5A0C9CE955E`; detached authority is `231` bytes, mode `600`, SHA-256 `FC6246FC446001679F5907740907BB745F7D6F87482B2772B7CF64A4948A892B`; app-local stamp is `2555` bytes, mode `600`, SHA-256 `850FEA50499D94BBB5CB2C6FC9D7AC5C44A076CC2026061A3D04F7F57E7221DA`. These ignored artifacts are retained proof evidence, not Git content. The build is source-workspace-cold; dependency-cache-cold is not claimed.
- Exact-artifact `RuntimeSidecar` passed `71/71`; `RuntimeLifecycle` passed `12/12`; `RuntimeReconnect` passed `1/1`; `BuildIntegration` passed `1/1`. Complete all-slow passed Runtime `35/35` and Controls `21/21`, with no matching slow tests in other projects.
- Final serialized solution rebuild passed with `0` warnings and `0` errors. Canonical fast passed Core `36/36`, Runtime `1451` with `8` expected platform/fixture skips, Controls `606/606`, DebugHost `89/89`, Zellij SampleHost `329/329`, LSP Broker `13/13`, deterministic LiveSmoke `30/30`, and Controls Shaping `5/5`.
- Final exact gitlink/pin/current-doc/artifact equality, artifact rehash/size/mode, source-generation cleanliness, stale current-pin/version/legacy-key/co-authority scans, unresolved/conflict-marker checks, diff whitespace, known-secret review, and tracked parent/upstream status/history review passed before the evidence-only commit.
- Windows `RuntimeWslLifecycle`, Windows-native UI, interactive UI, real provider/LLM, publication, push, remote integration, protected-root sync, and cleanup were not run or performed, as required.

### Strategy Generation 7 Flat Done Ledger

- [x] Re-read repository/upstream authority and complete designated Plan v8; verify exact clean retained parent/upstream branches, trees, gitlink, and sole sequential ownership.
- [x] Reconfirm the complete three-instance synthetic co-authority scan plus stale legacy SDK/plugin writable type sibling before mutation.
- [x] Remove all three synthetic continuity qualifications and the Copilot assertion cast without adding another path or owner.
- [x] Align legacy Text/Tool read provenance and all plugin writable part outputs while preserving provenance-free prompt/update inputs and runtime strip defenses.
- [x] Add true/false/absent catalog, model, Copilot, import, generated-endpoint, parent parser/classifier, forged metadata/synthetic, and compile-time generated/plugin shape proof.
- [x] Regress fork/export/import/share, all four provenance variants, A→M→B, Runner/lifecycle, prompt_async, malicious prompt/compaction conversion, and affected siblings.
- [x] Pass affected package and monorepo typechecks, two-pass generator stability, formatting, reached Core tests, and upstream hygiene.
- [x] Create the clean additive upstream strategy-generation-7 commit.
- [x] Commit aligned parent classifier/tests/gitlink/pins/current docs/plan candidate before provisioning; exact identity is reported externally.
- [x] Force-provision and identity-record the exact committed `linux-x64` artifact.
- [x] Pass focused parent, SidecarEnsure/resolver/gitlink, RuntimeSidecar, RuntimeLifecycle, RuntimeReconnect, BuildIntegration, all-slow, zero-warning rebuild, canonical fast, and final hygiene proof.
- [x] Reconcile exact artifact/failure/evidence ledgers and stage the final additive parent handoff commit; exact identity is reported externally.

### Strategy Generation 7 Manual Blocker And Bypass Ledger

| Item | Status | Bypass | Required later disposition |
| --- | --- | --- | --- |
| Typed continuity authority and generated contract repair | complete and locally committed upstream | none | complete |
| Upstream proof closure | focused/affected/typecheck/generator/format/hygiene passed; unrelated extra Core failures recorded separately | none | complete |
| Parent identity and exact current-RID artifact | aligned candidate, exact forced artifact, focused/risk/all-slow/rebuild/fast proof, and final evidence reconciliation complete | none | complete |
| Windows UI/ManagedWsl lifecycle | operator-owned and not run from WSL | none | report `not run`; no Windows/visual claim |
| Provider/LLM judgment and GUI launch | prohibited/not required and not run | none | deterministic fixtures/artifact only |
| Publication, remote integration, root sync, cleanup | prohibited; local-only gitlink is intentional | none | retain worktree; separately authorized closeout only |

## Latest-Freshness QA Continuation — 2026-08-06

### Frozen Snapshot And Conflict Resolution

- One authorized `origin/dev` fetch froze parent `546f5e4aa3324c2bb5c16aa60b8b1d7cc939145a` (tree `8ba5173af6c1e2eed70a6f2350207c681b80926a`) and its exact upstream gitlink `5d723a91685af30b276268a955576a9a37f39f99`. The parent merge base is `4451f0e54d45803886309921d1d56aa36a5add2d`; the task/integration divergence at freeze was `15/22` commits. Later shared-ref movement, if any, is outside this frozen pass.
- Upstream merged first. Local merge `991fec4af71712df630d480b7d9cffa0b90fe85f` (tree `8cf99eb46f45de3b21d0decc15fb0e8032670776`) has parents `86e3fc0b15102e91c9a9006aa0b52871311b15c1` and `5d723a91685af30b276268a955576a9a37f39f99`. The auto-merge retained typed provenance/model projection/Runner/compaction ownership and added callback AbortSignal ownership, Permission/Question one-winner settlement, and blocked rejected-turn `finish:"stop"` terminalization. Blocked rejection retains precedence over pending compaction; ordinary tool failures and `continue_loop_on_deny=true` remain nonterminal.
- Parent merge conflicts covered README/current-state, both sidecar decisions, compatibility/control references, resolver, Runtime fixtures, SidecarEnsure, and the divergent gitlink. The final composition selects `991fec4a` for gitlink and both pins; retains every summarize status/body-loss/reset/replacement/disposal gate; adds permission/question reply and refresh gates; and gives `DelayedResponseGate` both `Released` and `CaptureResponseBeforeRelease`.
- Auto-merged Runtime retains one direct Compact observer/drain, mutation-lock release before provider completion, Stop independence, atomic current-owned non-2xx publication, and reset/new-conversation/replacement/disposal retirement ordering. The integration freshness work remains under the existing mutation/event/state/refresh/connection owners. Auto-merged Controls retains the single streaming coordinator and fences successor rendering on exact accepted publication completion.

### Upstream And Parent Prevalidation

- Earliest upstream Permission/Question/rejection/tool falsifiers passed `149/149`. The complete reached OpenCode mechanism set passed `395` with `2` platform skips and zero failures; reached Core provenance/projector/migration passed `27/27`.
- Core, OpenCode, app, plugin, and legacy SDK package typechecks passed. Canonical monorepo typecheck passed `30/30`. The canonical legacy SDK generator ran twice with no working-tree delta. Prettier, diff whitespace, unresolved-index, staged-scope, and sanitized secret checks passed before upstream commit.
- Parent Runtime-test compile passed with `0` warnings and `0` errors. Focused Runtime Compact/provenance/classifier/permission/Question/Stop/rejected-successor freshness passed `28/28`; full streaming coordinator passed `16/16`; non-slow Controls compaction projection/composer coverage passed `21/21`; deterministic LiveSmoke compaction synchronization passed `7/7`.
- No current continuation test failed or required a rerun before the parent candidate. No causal assumption changed and the Reduction Check remains not-triggered.

### Latest-Freshness Flat Done Ledger

- [x] Re-read repository/upstream authority and the complete designated plan; verify exact clean parent/upstream transfer identities and sole sequential ownership.
- [x] Fetch `origin/dev` exactly once and freeze exact parent/tree/gitlink identities.
- [x] Materialize and inspect the exact frozen upstream object and parent/upstream divergence.
- [x] Merge upstream first, close processor/prompt/compaction/model/Runner/permission/question/tool/Task/plugin/schema/generated siblings, and commit the clean two-parent upstream merge.
- [x] Pass upstream earliest, affected, Core, five-package, 30-task, two-pass generator, formatting, whitespace, unresolved-index, and secret gates.
- [x] Prove a clean parent merge start, merge the frozen parent snapshot, resolve every conflict semantically, and select final upstream merge `991fec4a` for gitlink and both pins.
- [x] Inspect auto-merged Runtime and Controls ownership/lifecycle composition and pass focused Runtime/Controls/LiveSmoke/compile proof.
- [x] Commit two-parent parent integration candidate `bd4523005a8c8b8976b71337fef15dcba9f8e12b` (tree `473e7906708424276f80d4809e56991f3fe60cb2`) before artifact provisioning.
- [x] Pass focused SidecarEnsure/resolver/gitlink proof and force-provision exact `linux-x64` selected source.
- [x] Pass Compact/Stop/provider, four-read Stop/advancement, rejected-turn Ready/successor artifact proof plus all required risk groups and complete all-slow.
- [x] Pass serialized zero-warning rebuild, canonical fast, final generated/pin/legacy-key/forbidden-path/secret/artifact/history hygiene, and reconcile final evidence.
- [x] Stage one additive final parent evidence commit because reconciliation changed this plan; no empty commit, push, publication, root sync, cleanup, Windows interop, GUI, or provider launch.

### Latest-Freshness Manual Blocker And Bypass Ledger

| Item | Status | Bypass | Required later disposition |
| --- | --- | --- | --- |
| Frozen integration authority | exact parent/tree/gitlink captured from one fetch and used throughout | none | complete |
| Upstream merge and proof | clean local two-parent merge `991fec4a`; focused/affected/typecheck/generator/format/hygiene passed | none | complete |
| Parent semantic merge/prevalidation | conflicts reconstructed; focused Runtime/Controls/LiveSmoke and zero-warning test compile passed; candidate `bd452300` committed before provisioning | none | complete |
| Exact current-RID sidecar and broad QA | exact forced artifact, targeted smokes, risk groups, all-slow, rebuild, fast, and hygiene passed | none | complete |
| Windows UI/ManagedWsl lifecycle | operator-owned and not run from WSL | none | report `not run`; no Windows/visual claim |
| Provider/LLM judgment and GUI launch | prohibited/not required and not run | none | deterministic fixtures/artifact only |
| Publication, remote integration, root sync, cleanup | prohibited; local-only gitlink is intentional | none | retain worktree; separately authorized closeout only |

### Latest-Freshness Exact Artifact And Final Validation Record

- Focused SidecarEnsure/resolver/identity proof passed `351` with one Windows-only skip. Forced source-workspace-cold provisioning used Bun `1.3.14`, selected source/gitlink `991fec4af71712df630d480b7d9cffa0b90fe85f`, version `1.18.13-avalonia.dev`, RID `linux-x64`, executable `opencode`, and identity hash `733E2BCCA2B49E484A8D0033EC29CEF3B615A54DCD5EFBB0AEBB9BCA969D8A72`; dependency-cache-cold is not claimed.
- Forced SidecarEnsure provenance is parent candidate `bd4523005a8c8b8976b71337fef15dcba9f8e12b` plus exact gitlink `991fec4af71712df630d480b7d9cffa0b90fe85f`. The retained ignored executable snapshot is `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode`, `180811904` bytes, mode `755`, SHA-256 `EA3D7EF16ACB5AB00769A66D89FE8F74E069F9C2B8D81FD12D74DD1A12F58C48`. Its detached authority snapshot is `artifacts/sidecar-ensure-cumulative/app/opencode-dev-sidecar.linux-x64.authority.json`, `231` bytes, mode `600`, SHA-256 `AD9E4BE2B1A5750DC823B927A41DBC6030017A41AD54B623F5C3C0C94FCADCB7`. Its stamp snapshot is `artifacts/sidecar-ensure-cumulative/app/runtimes/linux-x64/native/opencode-dev-sidecar.stamp.json`, `2555` bytes, mode `600`, SHA-256 `9A8D5FBC1C88B7132A68A4793C4DE012BAFA080C1D9859C61536C52770F79787`. All three are intended retained proof artifacts, not Git content. The later DebugHost helper copy retained the same executable and detached-authority hashes; its timestamp-bearing stamp bytes changed as expected and are not the frozen forced-target snapshot.
- Exact Compact/Stop/provider, four-read Stop/advancement, and rejected-turn Ready/same-session-successor artifact smokes passed `3/3`. `RuntimeSidecar` passed `73/73`; `RuntimeLifecycle` `12/12`; `RuntimeReconnect` `1/1`; `BuildIntegration` `1/1`; `TranscriptRendering` `126/126`.
- Complete all-slow passed Runtime `37/37` and Controls `21/21`; other projects had no matching slow tests. Serialized solution rebuild passed with `0` warnings and `0` errors.
- Canonical fast passed Core `36/36`; Runtime `1463` with `8` expected platform/fixture skips; Controls `608/608`; DebugHost `89/89`; Zellij SampleHost `329/329`; LSP Broker `13/13`; deterministic LiveSmoke `30/30`; Controls Shaping `5/5`.
- No product build or test failed in this continuation after the clean transfer. The first composite final-hygiene command stopped before artifact/hash/secret/history checks because `git check-ignore --quiet` accepts only one pathname; the corrected per-path invocation completed every check and passed without changing candidate content. This command-shape rerun was not a product repair, timeout, transport-tainted result, fallback, or widened limit. The selected causal signature remained valid and the Reduction Check stayed not-triggered.
- Windows `RuntimeWslLifecycle`, Windows-native UI, interactive UI, real provider/LLM, publication, push, remote integration, protected-root sync, and cleanup were not run or performed, as required.

## Normal Latest-Parent Docs-Only Merge — 2026-08-06

### Frozen Integration And Merge Identity

- The one authorized fetch froze `origin/dev` at `5076e72242061052704c90c77634dd4f5042fa21` (tree `0844f87b7394d8eebce16c509efcb6e081b45cbd`) with recorded upstream gitlink `5d723a91685af30b276268a955576a9a37f39f99`. It is one direct descendant of the prior frozen parent `546f5e4aa3324c2bb5c16aa60b8b1d7cc939145a`; the only commit is `docs: unblock permission worktree cleanup`.
- The exact frozen delta changes only `plans/2026-08-04-stuck-read-permission-lifecycle-repair-plan.md` by two additions and one deletion. It records the operator-authorized deletion of that task's obsolete local 1.16 upstream branch and the resulting cleanup-unblocked state. The imported status and publication-closeout history agree, and the integration gitlink is unchanged across `546f5e4a..5076e722`.
- Normal two-parent merge `a428da9df0b76c6841a4a7713a2444d14c0113ce` (tree `c4fbad3feaf0ce4fc1599092980ba7779ed87a81`) has parents `a605996ec7f29c68d6af75137e6644a4d5d898df` and frozen integration tip `5076e72242061052704c90c77634dd4f5042fa21`. Relative to first parent `a605996e`, it changes only that imported permission plan. The selected task gitlink remains `991fec4af71712df630d480b7d9cffa0b90fe85f`; no upstream merge or commit was needed.

### Proof Disposition

- Direct first-parent diff proof reaches no product, test, sample, tool, script, generated, solution, project, pin, resolver, SidecarEnsure, version, gitlink, or artifact-input file. Therefore product build, fast tests, focused product tests, risk groups, all-slow, and artifact rebuild are not applicable to this continuation; their prior results above remain historical evidence for the unchanged product/artifact tree and are not relabeled as newly run.
- Gitlink, Runtime resolver pin, and SidecarEnsure pin all remain `991fec4af71712df630d480b7d9cffa0b90fe85f`; both operational version constants remain `1.18.13-avalonia.dev`. Rehashing the retained proof artifacts reproduced executable SHA-256 `EA3D7EF16ACB5AB00769A66D89FE8F74E069F9C2B8D81FD12D74DD1A12F58C48` (`180811904`, mode `755`), detached-authority SHA-256 `AD9E4BE2B1A5750DC823B927A41DBC6030017A41AD54B623F5C3C0C94FCADCB7` (`231`, mode `600`), and stamp SHA-256 `9A8D5FBC1C88B7132A68A4793C4DE012BAFA080C1D9859C61536C52770F79787` (`2555`, mode `600`). Receipt fields still agree on version, source/gitlink, `linux-x64`, executable name/hash, and identity hash `733E2BCCA2B49E484A8D0033EC29CEF3B615A54DCD5EFBB0AEBB9BCA969D8A72`.
- Docs-only whitespace, unresolved-index, narrowed conflict-marker, consistency, known-secret/private-data, artifact identity, and parent/upstream status/history checks passed on the final additive documentation tree. The final additive evidence commit identity is reported externally because a commit cannot embed itself.

### Normal Latest-Parent Flat Done Ledger

- [x] Re-read repository authority, workflow procedure, docs-maintenance route, and the complete designated plan; verify the exact clean parent/upstream transfer and sole sequential ownership.
- [x] Fetch `origin/dev` once and freeze exact tip/tree/gitlink identities.
- [x] Prove `546f5e4a..5076e722` is one docs-only commit with unchanged integration gitlink and inspect the complete imported permission-plan delta.
- [x] Create and inspect normal two-parent merge `a428da9d`, preserving task gitlink `991fec4a` and every locked product mechanism.
- [x] Prove the first-parent merge delta reaches no product/test/build/gitlink/artifact-input surface and classify product/artifact execution as not applicable.
- [x] Rehash and identity-check the retained artifact receipts without rebuilding or changing their bytes.
- [x] Pass final docs-only/current-state hygiene, inspect exact task diff/status/history, commit this additive plan evidence, and verify clean parent/upstream state.

### Normal Latest-Parent Manual Blocker And Bypass Ledger

| Item | Status | Bypass | Required later disposition |
| --- | --- | --- | --- |
| Frozen parent integration | exact docs-only tip/tree/gitlink fetched once and merged with normal two-parent history | none | complete |
| Product/artifact execution | not applicable because direct first-parent diff reaches only the two plan files after this reconciliation; product, test, build, pin, gitlink, and artifact-input trees are unchanged | none | preserve prior proof as historical; do not relabel it |
| Windows UI/ManagedWsl lifecycle, GUI, provider/LLM | prohibited/not required and not run | none | no Windows, visual, provider, or prose-quality claim |
| Publication, push, remote integration, protected-root sync, cleanup | prohibited; local-only gitlink and retained worktree remain intentional | none | no push or cleanup; separately authorized closeout only |
