# Retry and failure transcript clarity

Date: 2026-10-08. Targeted revalidation updated: 2026-10-31. Status: **COMPLETE-CANDIDATE — targeted revalidation passed; primary final acceptance pending**. Explicit user authorization: “ok implement”, then “qa”, then outstanding QA and clock observation after user-reported time synchronization. The complete first-pass foundation is admitted. Section 16 records the original processor ordering test and all six named artifact cases **passed**, with no backward realtime steps observed in 23,561 samples over 120.003 monotonic seconds spanning execution. This is bounded observation, not absolute time accuracy or permanent stability proof. Directed coverage, exact current-RID, build, fast and cumulative slow checks remain current on unchanged source/tests. D6's stable-clock operating assumption remains; no inherited ordering-architecture repair or historical failure waiver. Sections 11–15 retain historical receipts/disposition; section 16 supersedes their pending targeted-reproof action.

## 1. Outcome and scope

Make provider retries visible as separate attempts, not one apparently uninterrupted thought message. Show the failure reason inline, the actual retry ordinal/budget, and an unmistakable stopped outcome after exhaustion. Reopening the conversation must retain that explanation.

Illustrative sequence, using the current producer's five-retry policy:

```text
[initial attempt's reasoning / text / tools]
Attempt failed — connection interrupted.
Retry 1 of 5 scheduled.

[separate visual message segment: Retry 1 of 5]
[new reasoning / text / tools]
...
Prompt failed — stopped after 5 retries.
Connection interrupted. No automatic retries remain.
```

The notice changes from scheduled to started only when the retry actually begins. Completed history uses past-tense facts rather than claiming an old retry is still pending. Successful retry retains prior failures and shows the normal answer. User cancellation is `Interrupted — stopped`, not exhaustion; a nonretryable failure is `Prompt failed — stopped` without invented retry counts. Wording is illustrative; those distinctions are required.

**Included:** a minimal generic sidecar persistence seam; Core/Runtime normalization; reusable Controls presentation/status; necessary controlled callers, generated schemas/SDKs, tests/docs, and exact current-RID artifact proof. An ordinary mounted Zellij pane must work without special shell badges.

**Excluded:** increasing retries, changing backoff/timeouts/reasoning settings, automatic `continue`, resuming interrupted provider computation, fixing the unidentified approximately 15-minute network cutoff, redesigning tool execution, new shell chrome/manual-retry buttons, new transcript stores/routes/replay/polling, schema migration/backfill, unrelated finish-reason cleanup, or a theme-system rewrite. A tool error alone is not a provider retry signal and must not create a fake attempt boundary.

## 2. Workspace, authority, and source evidence

- Workspace: `$HOME/source/repos/worktrees/OpenCodeAvalonia-retry-failure-ui-plan`; branch `ai/retry-failure-ui-plan`.
- Parent base: `968fadf12ee915325966e1815009ca30ae2ff39c`; upstream base: `b751f7c152e8a6cbf8fd171769ba5419d65531fb`.
- Follow `AGENTS.md`, current control/transcript references, and Candidate B's retained ordinary-message/part authority. This request deliberately changes the one-message/one-visible-group presentation rule for retrying messages; it does not change physical message ownership, compact-region counts, model history, or synchronization authority.
- The Windows v0.1 incident was matched read-only to APIError/ECONNRESET, six attempts per failed response, and mostly approximately 15-minute attempts. The newer Patch screenshot's containing assistant also failed with APIError; its two Patch entries were recorded as `Tool execution aborted`. Raw profile/session data and credentials are not copied into this plan.
- The installed package's recorded parent is `696bf3331a9ab5553e1ea9221bf5125dadbc5dd0`. Relevant parent code matches the planning base except the resolver source pin; selected upstream runtime source is unchanged between the installed selection and this base. This is source applicability evidence, not binary/runtime validation of a fix.

Paths in the table are relative to this worktree; `U/` means `upstream/opencode/packages/`.

| Mechanism | Decisive source evidence |
| --- | --- |
| Retry owner and budget | `U/opencode/src/session/retry.ts:183–205`: policy decides retry versus stop; five retries at line 31. Existing callback has ordinal/reason/next time, not budget or final disposition. |
| Attempt lifecycle | `U/opencode/src/session/processor.ts:752–881`: retry clears text/reasoning trackers and streams the original input again; halt records assistant error, cleanup records completion. |
| Reusable durable carrier | `U/schema/src/v1/session.ts:249–260`: existing `RetryPart` has owner identity, attempt, APIError, creation time, but no current producer or full lifecycle facts. |
| Ordinary persistence/transport | `U/core/src/session/projector.ts:444–480`, `U/opencode/src/session/message-v2.ts:98–122,500–510`, and `event-v2-bridge.ts:111–137`: complete ordinary parts persist and reach GET/SSE without another route/table. |
| Information loss | `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.ProtocolParsing.cs:916–1042` omits `info.error`/retry parts; `OpenCodeRuntimeSession.cs:11239–11242` explicitly treats retry parts as protocol-only. |
| Silent busy failure | `OpenCodeRuntimeSession.cs:8568–8644,9417–9439`: established-run error may set only LastError; blank-finish reasoning can be considered implicitly terminal at `14661–14679`. |
| Presentation seam | `OpenCodeControlViewModel.SemanticProjection.cs:24–104` groups Working; `OpenCodeMessageRenderState.cs:274–429` renders part order and terminal notices. |
| Existing visible error precedent | `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml:420–431`; projection regression at `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptProjection.cs:3886–3966`. |

## 3. UI Affordance Precedent Brief

**Precedent:** current compact `Prompt failed` / `Interrupted` transcript notices, not an external design-system redesign. They already provide a small heading and selectable wrapping detail. Source precedent is sufficient; external research and new icons are not applicable.

**Local shape:** reuse existing error/info brushes, 4px message trailing gap, 5px block/3px child spacing, and `4,2` detail padding from `OpenCodeControl.Resources.axaml:126–147`. A notice consists of a compact state/count heading and wrapping reason, not a large alert panel. Preserve the single transcript scroll surface and current nonvirtualizing layout; do not add header/pane slots, nested scrollers, toast-only feedback, modals, or guessed glyphs.

**Pattern:** retain each attempt's partial content, then a non-collapsible inline failure/retry boundary, then a distinct visible message/rail segment for the next attempt. Existing reasoning/tool/Working disclosures stay inside their appropriate attempt. Provider notices remain visible outside collapsed Working; in a recalled compact region they become visible when that existing region is opened. A retry is not semantic `Final` and does not authorize early Working collapse or success/unread-completion effects. A terminal failure is visibly stopped without being relabeled successful.

**Interactions and ownership:** notices are passive readable/selectable content; they do not steal composer/external focus or add decorative tab stops. Essential cause/count/outcome is not tooltip-only or color-only. Automation exposes the same meaningful text. Preserve pointer and Enter/Space access to existing disclosures, text selection, whole-message copy, context actions, and off-bottom/bottom-follow anchors. No new input gesture is required.

**Identity:** source message, part ordinals/IDs, tool call IDs, and action targets remain intact. Visual segment keys are derived from source identity plus the persisted retry boundary, never from localized text or timestamps. Whole-message copy must still cover the original complete source, not just the last slice; keep one logical message-level action owner and existing user-only Fork/Revert targets. Recalled history retains whole-message-copy-only restrictions. Presentation wrappers acquire no runtime action authority or snapshot body storage.

**Siblings:** the shared transcript path covers current rows, source-grouped selected history, Working children, and ordinary mounted Zellij controls. Title-only thoughts remain heading-only; this work must not invent readable reasoning or decrypt opaque provider metadata. Normal tool failures retain tool-owned details and do not claim whole-run failure unless authoritative run facts say so.

**Themes/proof:** current resources are dark-oriented, not established Light/HighContrast dictionaries. Reuse semantic resources and validate existing host overrides where supported; no expanded theme claim. QA checks normal and 360px narrow panes, wrapping, collapsed/expanded Working, keyboard focus/selection/copy, stopped versus scheduled/active state, and scroll stability. New notice hover/pressed/disabled/selected-button states are not applicable; existing controls' relevant states remain required. Headless/Skia rendered checks **passed** (sections 13–14); Windows/manual and optional Light/HighContrast proof **not run**.

## 4. Required mechanism and contracts

### A. Persist retry facts at the sidecar's existing retry owner

Use the existing V1 `RetryPart`, with the smallest additive fields required for producer-owned retry budget, schedule/start facts, and final retry disposition. Reuse the existing normalized error family where retryable non-API errors require it; preserve existing APIError values and update canonical schemas/generated consumers rather than casting other errors to APIError. Field/helper names remain implementation choices; the behavioral contract below is required.

1. When policy accepts a retry, finalize and persist that failed attempt's accumulated text/reasoning before discarding its trackers; preserve timing and provider metadata. End time means emission ceased, not success. Append one ascending-identity retry marker after those parts and before any following attempt's content, then publish existing retry status.
2. Record the policy's actual retry ordinal and maximum. The initial attempt is not retry 1: five retries permit six processor attempts. This is the session retry budget, not a promise about every provider SDK's internal HTTP transmissions. Controls must not hard-code five.
3. Mark actual retry start when the retried operation re-enters after backoff, before its provider stream begins. Schedule/start facts retain the upstream Unix-epoch-millisecond time convention and normalize to ordinary Runtime timestamps. Do not infer start from elapsed time or the cached `providerStarted` callback. No countdown timer or polling is needed.
4. Preserve final `Assistant.error` as terminal failure authority. Explicitly persist the policy's exhaustion disposition with the retry facts; never infer exhaustion solely from `isRetryable`, idle, or a count. Do not create a sixth retry marker when the sixth total attempt fails. Nonretryable stop and cancellation remain distinguishable.
5. Cancellation covers the entire attempt-plus-backoff lifetime and records interruption before cleanup completes. A cancelled scheduled retry must not be marked started or issue another provider request. Reuse existing cancellation/cleanup ownership rather than add another state machine.

No new event type, selector, database table, request journal, source sequence, or HTTP route. Retain existing ordinary complete update/removal/GET convergence and default/sync envelope semantics. New retry fields are optional in stored old records; absence is unknown, not the current budget retroactively applied. No data rewrite or inference from old step-start parts.

**Reached semantic safeguards:** informational retry parts remain excluded from provider history. Make them transparent to the existing aborted-reasoning-only admission check (`message-v2.ts:249–254`) and last-three-tool doom-loop inspection (`processor.ts:502–516`). Do not invoke whole-processor cleanup per attempt: it also closes tools/snapshots and completes the assistant. Close only interrupted content at the boundary; retain existing tool execution/result/cleanup behavior and never imply edits were rolled back. Fork preserves marker order with normal part copying; markers are not model compaction-summary text.

### B. Normalize live and historical failures in Runtime/Core

- Add narrow normalized retry-part facts and message-level failure/outcome data to the existing contracts. Preserve source marker identity and distinguish retryability classification from active retry scheduling. Expose only the safe reason/category/code needed by UI, not raw headers, response bodies, stacks, encrypted reasoning, endpoints, or provider credentials.
- Parse `info.error` and retry parts consistently in ordinary GET, live complete updates, selected history, and exact-message reads. Remove retry from the ignored-protocol path. Extend existing comparisons/fingerprints and retirement paths so completion-only or marker-state updates refresh the same objects without duplication.
- Keep one reducer and existing lifecycle/generation fences. Live `session.error` can announce failure immediately, but persisted message/part facts own the durable explanation. Reconcile any existing synthetic prompt-error supplement when the corresponding source failure arrives so an error is not rendered twice.
- Explicit message failure must take precedence over the blank-finish/reasoning-only success inference. Once canonical cleanup/idle has settled the run, stop Thinking/Retrying and permit the next user action while retaining the failed outcome. A reusable session being `Ready` means it can accept work, not that the previous response succeeded.
- During an actual retry wait, do not hide retry status behind generic unfinished-turn Thinking; retain priority for genuine pending operator interactions. Existing host `ErrorRaised`/LastError behavior remains available but is not the only visible error path.
- Keep existing synthetic request-rejection/interruption presentation for cases with no authoritative assistant failure. Do not replace transport/startup errors or every error category with invented assistant messages.

### C. Project separate attempts in reusable Controls

Extend the existing semantic-to-view projection to segment ordered source parts at normalized retry markers. Keep the physical message and Runtime semantic body intact: these are separate **visual messages**, not additional provider conversation messages, prompts, finals, or compact-region entries. Apply segmentation before any presentation grouping that could swallow a notice; both the current and selected-history paths must use the same rule.

Retry/failure notices break adjacent text coalescing and Working grouping. Retain original source ordinals when slicing so disclosure, markdown, copy, focus, and tool keys do not renumber or collide. Subsequent deltas update only the owning attempt segment; completed earlier attempts do not visually resume. Synthetic wrappers never enter model history, persistent transcript bodies, or region message counts. Preserve existing terminal-bounded Working collapse and current summary/compaction authority.

Use the existing compact notice treatment to render scheduled/started/past retry facts and terminal error/interruption. A no-body failure still renders an explanation. Later success or manual continuation does not erase historical failures or leave old notices claiming to be active. History with a saved terminal error but no retry markers shows the known failure/stopped result without fabricating prior attempt boundaries or counts; a saved in-progress retry without authoritative terminal facts is historical incomplete/unknown, not proof of a live retry after restart.

## 5. Implementation foundation and subtraction

This is a coupled upstream + Core/Runtime + Controls change owned by one implementation writer in the assigned parent/submodule workspace.

1. **Producer foundation:** durable retry marker production, failed-content closure, actual retry-start and terminal disposition, cancellation across backoff, and provider-history/tool-inspection neutrality. Regenerate affected canonical V1/schema/client/SDK surfaces and update controlled consumers; use package-owned generators, not hand-edited generated files.
2. **Consumer foundation:** normalized retry/failure contracts and live/history mapping, state/error convergence, duplicate-supplement resolution, safe diagnostics, and required render invalidation/identity retention.
3. **Presentation foundation:** visible ordered attempt segments, notices outside Working, clear stopped outcomes, existing actions/accessibility/scroll integration, and ordinary mounted SampleHost behavior through the reusable control.
4. **Local candidate construction:** commit the clean upstream component on a short hyphenated branch, record its gitlink and aligned sidecar pins in a local parent candidate, and hand off that exact tree/history. Do not stop merely because the upstream commit is local-only. No push, protected-root integration, or cleanup is authorized.

**Terminal subtraction set:** remove `retry` from the Runtime protocol-only discard and supersede error-blind handling of explicit failed messages; replace the provider-error JSON-dump presentation with safe normalized cause extraction; remove grouping/coalescing assumptions that merge across authoritative retry markers; suppress/remove superseded synthetic terminal duplicates for source-owned failures. There is **no wholesale subsystem replacement**. Retain ordinary session status, transport/startup errors, no-message rejection/recovery supplements, normal tool errors, and unrelated transcript machinery. Delete the reached obsolete branches before installing their replacements; do not keep parallel UI-only retry inference as a fallback.

On the coordinated route, implementation provides all four substantial foundations and necessary source/API/generation checks, then hands off `READY_FOR_QA`; it does not claim runtime correctness or proactively own test/docs convergence. QA finishes tests/docs/local defects and proves the exact candidate. A genuinely absent foundation or material architectural departure discovered in QA requires the established human checkpoint, not a sample workaround.

## 6. QA proof and acceptance

**Earliest executable falsifier:** extend the existing upstream processor socket-reset case (`U/opencode/test/session/processor-effect.test.ts:842–884`): stream a short reasoning/text fragment, fail, retry once, then succeed. Assert the first fragment is durably closed before the marker, marker says retry 1 of the producer's budget, the second attempt is distinct, exactly two provider calls occurred with unchanged retry input, and GET reproduces the order. Then run that sequence through Runtime and the real control to assert two visible segments and an inline notice. Do not begin extra recovery architecture if this direct path fails.

| Acceptance | Required proof |
| --- | --- |
| Retry boundary | Midstream text/reasoning failure and failure before any content; scheduled versus actual start; counts from producer; no mixed text/markdown/Thinking across attempts. |
| Exhaustion and other stops | Six failed processor attempts, five retry markers, no seventh call, explicit failed/stopped outcome; also nonretryable failure and cancel while waiting/streaming. Cancelled pending retries never start. |
| Recovery/history | Retry followed by success; manual new turn after failure; fresh attach without seeing the live error; canonical rehydrate after reconnect; no duplicated notices or stale Thinking. Old marker-less errors show only known facts. |
| Tool/model neutrality | Ordinary tool error can continue without a provider-retry marker; pending/aborted tool results retain identity; retry markers do not alter provider input, aborted-message inclusion, doom-loop behavior, fork ordering, or model compaction input. |
| Presentation siblings | Notices visible with collapsed Working before/after, after later successful turns, and in opened selected compact history; no fabricated Final/region counts. Preserve whole-message copy, part keys, granular-action restrictions, and no-body/title-only cases. |
| Lifecycle and access | Normal/narrow 360px real-control rendering, wrapping and resources, meaningful automation labels, keyboard disclosure/copy/selection, off-bottom reading and bottom follow, detach/reattach/session retirement, ordinary mounted Zellij pane. |

Tests must be deterministic application/protocol assertions, not LLM evaluations. Use scripted local provider responses with the **real repo-selected current-RID custom sidecar**, exercising processor → persisted ordinary parts → selected SSE/GET → Runtime → control. Source/fake-sidecar tests alone are insufficient. Use existing test clocks/provider retry hints where applicable; do not wait fifteen minutes or alter production retry policy for tests.

QA routes, after source construction and local gitlink alignment:

- Upstream focused processor/retry/model-message/fork/compaction tests; package-owned `bun typecheck` and required schema/client/SDK generation checks. Existing starting points: `test/session/processor-effect.test.ts`, `retry.test.ts`, `message-v2.test.ts`, and `messages-pagination.test.ts` in `packages/opencode`.
- Focused Core/Runtime/Controls/SampleHost regressions, including `AcceptedPromptSessionErrorAddsSanitizedTerminalErrorAndUnblocksSubmission`, `BusyRunTerminalErrorSettlesStagedPromptWhenIncompleteAssistantSuppressesTerminalMessage`, reasoning lifecycle, and existing terminal-error-outside-Working tests.
- `dotnet build OpenCodeAvalonia.sln -m:1` and `bash scripts/run-fast-tests.sh`.
- Early exact-artifact proof through `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`; final `bash scripts/run-slow-tests-with-sidecar.sh` covers this shared change's runtime/rendering/scroll slow-risk paths. Reprove exact failed tests after repairs.
- Headless/Skia inspection of actual rendered notices and segments through existing snapshot/test tooling; Windows visual confirmation remains a separate operator-owned check, not an automated launch from WSL.

QA updates `docs/reference/control-contract.md`, `docs/reference/transcript-projection.md`, `docs/architecture/current-state.md`, relevant known-limitations/source-artifact records, and this ledger to actual implementation/proof. No plan language may preannounce the fix as present in the user's existing Windows v0.1 package. Rebuilding/deploying a Windows artifact and confirming the original environment is an operator handoff; Linux current-RID proof does not prove Windows deployment.

## 7. Decisions for Review

| ID / state | Adopted choice and rationale | Consequence / follow-up |
| --- | --- | --- |
| D1 — used | Preserve retry strategy; improve transparency. Five remains the current producer's retry budget, not a UI constant or new limit. | Existing trigger/classifier/backoff owns behavior; exhaustion stops as before. QA must prove unchanged request counts and cancellation; no retry-policy setting added. |
| D2 — used | Separate visual attempt messages while retaining physical assistant/model-history identity. | Ephemeral Controls source/slice wrappers implement the visual split; QA must prove copy/actions/ordinals, semantic Final rules, region counts, and shared projection. |
| D3 — used | Extend and produce existing RetryPart, and normalize saved assistant error. Transient status cannot supply durable causes/budgets. | Narrow upstream public-schema change with generated/controlled consumer updates; no new event/store/migration. Existing stored missing facts remain unknown. |
| D4 — used | Reuse compact inline error/interruption treatment, outside collapsed Working, in Controls. | No shell-only solution, guessed icons, new input route, or inaccessible tooltip-only explanation; rendered/accessibility proof remains QA work. |
| D5 — used | Distinguish scheduled retry, started attempt, exhausted/nonretryable failure, cancellation, and historical unknown. | Persisted notices use factual past wording until explicit start; current status supplies activity. No inference from clocks/tool labels/step-starts, automatic recovery, or retry of application POSTs. |
| D6 — used | Do not expand this UI-transparency task into inherited identifier/message-order repair. The prior backward realtime and marker misordering required stable-clock targeted reproof, not a waiver. | After user-reported synchronization, section 16's four named targets passed with no backward steps observed during the bounded execution window; primary acceptance is pending. Stable-clock operation remains assumed. No clock workaround, new cap, broad-suite repetition, or requirement to conclusively attribute every historical failure. Backward-clock tolerance needs separate authorization. |

The primary also adopts the routine QA strict positive ordinal/coherent optional budget parsing, existing sanitized cause display, and test-only consumed-delta/status synchronization and failure diagnostics recorded in sections 13–14. These refine D1–D5 without changing retry policy. No new timeout, numeric cap, layout breakpoint, alternate transport, or automatic recovery path is adopted. Existing error sanitization/length envelopes are reused, with truncation remaining a display limitation rather than lost error classification. D1–D5 remain reversible source choices; D6 is an acceptance/scope disposition, not a new product guard or compatibility promise. No persistent data destruction is required.

## 8. Flat done ledger

- [x] Verify authority/base and allocate the task planning workspace.
- [x] Save bootstrap before broad discovery; maintain only this active plan.
- [x] Correlate the new screenshot without copying private transcript/configuration data.
- [x] Obtain proportional local UI precedent and source consultation.
- [x] Trace producer, ordinary persistence, live/history consumers, projection, protected contracts, and proof route.
- [x] Adopt minimal design, scope/subtraction, foundation/QA split, and honest old-history behavior.
- [x] Final plan-file hygiene and direct owner reconciliation.
- [x] Explicit implementation authorization and complete first-pass producer → Core/Runtime → Controls foundation.
- [x] Generate canonical client/SDK/OpenAPI surfaces and run focused compilation/type diagnostics.
- [x] Commit local upstream source candidate and align parent gitlink/resolver/SidecarEnsure source pins.
- [x] Record source-stage receipt, subtraction, generation provenance, and required QA Starting Issues.
- [x] Coordinator admits the complete foundation after coarse independent source-readiness review; no major gap found.
- [x] Add focused producer, numeric/error reduction, rendered retry/history/Markdown/scroll, mounted Zellij, and real-current-RID scripted-provider tests; update owning current docs/pins.
- [x] Finish marker-specific doom-loop/fork, selected-region convergence, disclosure keyboard/focus/selection/copy coverage and current build/fast/all-slow/RuntimeSidecar proof.
- [x] Preserve complete local source/test/docs history and current passing cumulative proof at parent `9d9a80b328675897afe388c93a262b12f9786b6d`, component `86706faf99be0d88087172eb833a4a652208ee80`.
- [x] Primary adopts D1–D6 and bounded acceptance disposition; reconcile current docs/ledgers in the additive docs checkpoint (section 15).
- [x] After user-reported time synchronization, reprove the original processor ordering case, four retry outcomes and two named sibling smoke cases; no backward realtime observed during the bounded concurrent window (section 16), not a permanent-stability guarantee.
- [ ] Primary final QA acceptance and accepted local handoff after targeted reproof; no requirement to explain every historical failure or repeat unchanged broad suites.
- [ ] Operator Windows visual/deployment confirmation, if Windows outcome is claimed.

Consultation receipts (evidence only, not independent plan review): upstream mechanism `review-ef6553f917c5`; UI precedent `review-59a661cab47c`. The primary adopted the existing-carrier, content-closure, cancellation, identity, and local-UI recommendations above; no competing child plan or review cycle was created.

## 9. Manual Blocker And Bypass Ledger

| Item | Status | Effect / owner action |
| --- | --- | --- |
| Planning blockers | none | Scope and necessary foundations are identified. |
| Implementation authorization | passed | Explicit implementation assignment received; parent and component preflight match the recorded bases. |
| Focused source diagnostics | passed | Controls/Core/Runtime and SidecarEnsure compile; upstream opencode/schema/client typechecks and owned generators pass. Exact commands and earlier repaired failures below. |
| Focused application/current-RID/visual proof | passed | QA results and limits are in section 13; source owner ran none. No paid/external provider or interactive app launch. |
| Cumulative proof | passed | Section 14: upstream 402 passed / 2 skipped; fast 2,601 passed / 8 skipped; all-slow 64 passed; RuntimeSidecar 79 passed; build/typecheck and normal/narrow rendered/mounted Zellij proof retained. No code/test changes stale that evidence. Earlier failures/timeouts remain historical; current suites are not failed or missing. |
| Current-host ordered-attempt/later-turn targeted reproof | passed | Section 16: original processor case 1/1 and artifact cases 6/6; zero backward realtime steps in 120.003 monotonic seconds / 23,561 samples spanning both routes. User-reported synchronization is distinct from this independent bounded observation. Prior 2.6–2.7-second reversals and marker order `[2,3,4,5,1]` remain historical evidence of inherited vulnerability; stable-clock operation remains assumed, and not all earlier stalls are attributed. Primary final acceptance is pending, not declared here. |
| Windows-native proof/deployment | not run | Operator-owned later; no PowerShell, Windows binaries, Windows CI, or app launch from WSL. |
| Older retry history absent from storage | accepted limitation | Show known saved failure, not invented retry count/boundaries; no backfill from logs/timestamps. |
| Exact connection-reset origin | unresolved, excluded | No claim that this UI repair fixes the provider/network duration boundary. |
| Publication/integration/cleanup | not requested | Retain this worktree; a local-only upstream commit is not a later local-phase blocker. |
| Bypasses | none | No Windows interop, fake completion, extra retries, live-profile mutations, or second transcript authority. |

**Blockers:** none for the targeted revalidation handoff. **Human Decisions:** none for existing scope. Independent implementation-foundation source review and targeted revalidation: **passed**; primary final QA acceptance is pending. Section 16 satisfies section 15's bounded reproof request without claiming permanent host stability or whole-product acceptance. The candidate is intentionally local-only; publication, protected-root integration, and cleanup remain not requested.

## 10. Next owner action

Primary reviews section 16's **COMPLETE-CANDIDATE** receipt and decides final acceptance. After the user reported time synchronization, the following targeted checks **passed** with no backward realtime observed during the concurrent 120.003-second monotonic window:

1. Upstream `test/session/processor-effect.test.ts`: `session.processor effect tests reset reasoning state across retries` (the original persisted-order assertion).
2. `CustomSidecarRetryFactsSurviveLiveGetAndReattach` (all four retained outcomes, including ordered exhaustion markers and next independent prompt).
3. `CustomSidecarArtifactProvesExactTaskReceiptResumeIsolationAndPagination`.
4. `CustomSidecarArtifactStopsFourExternalReadsAndAdvancesLaterRequests`.

The three artifact targets used the canonical sidecar-aware helper with unchanged assertions, four retry outcome rows, and existing failure-only sanitized diagnostics. No further QA repetition is required by this checkpoint. Current broad suites remain applicable on unchanged code: do not repeat them merely for green or require conclusive explanation of every historical failure. Stable-clock operation remains assumed; this finite observation does not establish absolute time accuracy or permanent stability. No clock manipulation, tolerance cap, identifier workaround, speculative `Runner.onIdle` repair, architecture replacement, publication, root integration, or cleanup is authorized. Windows UI/deployment remains separately operator-owned and **not run**; the original approximately 15-minute provider reset remains unresolved and excluded.

## 11. Source-stage receipt (2026-10-08)

Historical source-stage receipt; cumulative proof is in section 14, and section 16 records current targeted revalidation with primary acceptance pending.

### Candidate and foundation

- Parent: `ai/retry-failure-ui-plan`, based on `968fadf12ee915325966e1815009ca30ae2ff39c`; the provisional parent source commit containing this receipt records the complete source foundation and exact gitlink. Final validated task commit belongs to QA.
- Component: `upstream/opencode`, branch `retry-failure-ui`, commit `115a19ea867001b2e3da7aee5c807493f8227679`, directly descended from `b751f7c152e8a6cbf8fd171769ba5419d65531fb`. Clean and locally branch-reachable; no merge, publication, root update, or cleanup performed.
- Producer: `packages/opencode/src/session/{processor,retry,message-v2}.ts` and `packages/schema/src/v1/session.ts`. Existing policy still owns five retries/backoff/classification. Ordinary RetryPart adds optional `maxRetries`, `time.scheduled`, `time.started`, and terminal `disposition`; its error uses the existing assistant error union without changing APIError. Interrupted text/reasoning closes before marker production. Actual retried operation entry records start. Last marker records exhaustion without a sixth marker. Cancellation surrounds the entire retry lifetime, including wait. Tool/snapshot cleanup remains final-only. Retry parts are transparent to aborted-reasoning admission and doom-loop inspection.
- Runtime/Core: `OpenCodeContracts.cs`, `OpenCodeRuntimeSession.ProtocolParsing.cs`, `OpenCodeRuntimeSession.ChangeProjection.cs`, `OpenCodeRuntimeSession.cs`, and `OpenCodeTranscriptSemanticClassifier.cs`. One existing parser/reducer carries source retry identities and safe assistant failure on live/GET/selected/exact paths. Complete facts participate in equality/invalidation. Explicit failure prevents implicit success and semantic Final classification; completion plus canonical idle can settle. Source failure removes same-prompt presentation supplements. Actual retry status outranks generic thinking/tools but not operator interactions.
- Controls: `OpenCodeControlViewModel.SemanticProjection.cs` segments source order using a Controls-only source/slice wrapper. Initial row retains the original id; subsequent row ids encode physical source and persisted marker identity. Physical body, source detail/action keys, reasoning/tool ordinals, semantic rows/counts, and body-free snapshots remain unchanged. Failure/retry sources bypass Working grouping. `OpenCodeMessageRenderState.cs` and existing AXAML notice blocks render selectable wrapping failure/count/outcome details and meaningful automation. One initial segment owns whole-source message copy; subsequent segments retain existing scoped-action permissions. Streaming Markdown uses visual segment slots while content actions retain physical source ids. Existing task/Todo projections unwrap slices without duplicated tool ownership. Failure does not create completion unread.
- Resolver and SidecarEnsure pins both select `115a19ea867001b2e3da7aee5c807493f8227679`. No sidecar artifact was built or accepted in this source phase.

### Actual subtraction

Removed retry from Runtime's ignored protocol-only classification; removed provider-error raw JSON fallback and body/response traversal; replaced error-blind implicit-terminal handling and finish-only cleanup acknowledgement; removed retry's lower-priority status branch; broke across-retry Working/text grouping; removed superseded same-prompt synthetic terminal supplements when source failure exists. No wholesale subsystem, tool behavior, transport, or snapshot mechanism was replaced.

### Diagnostics and operational provenance

All Bun commands below used `PATH="$HOME/.bun/bin:$PATH"` after locating the existing native installation. No tool/global dependency installation occurred.

| Command / location | Status | Evidence / limit |
| --- | --- | --- |
| `bun typecheck`, opencode package, first attempts | blocked | Bun absent from PATH, then installed Bun found but this worktree lacked `tsgo`. |
| `bun install --frozen-lockfile`, upstream root | passed | Restored locked workspace dependencies; existing postinstall `fix-node-pty` and Husky prepare ran. Lockfile unchanged. |
| `bun typecheck`, opencode package, before SDK regeneration | failed | Generated SDK RetryPart still accepted only APIError; resolved by owned generation, not hand edits. |
| `bun run generate`, client package | passed | Both generated client trees unchanged; V1 is not promoted into current protocol. |
| `bun packages/sdk/js/script/build.ts`, upstream root | passed | Canonical SDK generator and its compilation; changed V2 compatibility RetryPart types. |
| `bun script/generate.ts`, upstream root | passed | Canonical SDK/OpenAPI generation plus repository formatter. Updated `packages/sdk/openapi.json`. Formatter also reflowed four existing test files (below). |
| `bun typecheck`, opencode package after final generation | passed | No TypeScript errors. |
| `bun typecheck`, schema package | passed | No TypeScript errors. |
| `bun typecheck`, client package | passed | No TypeScript errors. |
| `dotnet build src/OpenCodeAvalonia.Controls/OpenCodeAvalonia.Controls.csproj -m:1 --nologo`, first source diagnostic | failed | New static parser called session-owned sanitizer; corrected parser ownership to instance methods. |
| Same Controls project build with `--no-restore`, final source | passed | Includes Core/Runtime and AXAML; zero warnings/errors. |
| `dotnet build tools/OpenCodeAvalonia.SidecarEnsure/OpenCodeAvalonia.SidecarEnsure.csproj -m:1 --nologo` | passed | Zero warnings/errors; this compiles the tool, does not run SidecarEnsure. |
| `git diff --check`, parent/component; source conflict-marker scan | passed | Source hygiene only. |
| Upstream/application fast/slow tests, real current-RID scripted provider, visual/accessibility proof | not run | Required QA work, not waived. |

Generator-owned test deltas are formatting-only in `packages/opencode/test/patched-dependencies.test.ts`, `test/session/compaction.test.ts`, `test/session/prompt.test.ts`, and `test/tool/task.test.ts`. Complete diffs were inspected and preserved in the upstream commit. No semantic tests were authored or run. QA owns reconciliation. No user documentation was proactively changed; section 6 identifies required QA docs updates. Component commit ran without bypass; no pre-commit body was configured beyond installed Husky dispatch.

### Required QA Starting Issues

1. Start with the section 6 processor two-attempt socket-reset case, then exhaustion (six requests/five markers), retryable non-API error, and cancellation during backoff/stream. Prove finalization-before-marker ordering, unchanged request contents/tool identities, model-history neutrality, and terminal marker plus Assistant.error persistence. Compilation is not Effect scheduling/cancellation proof.
2. Exercise real GET/live/reattach/exact/selected-history convergence: failure without body or finish, nested `error.data.message`, canonical idle/submission readiness, source-over-supplement deduplication, no stale Thinking, and safe redaction. Include existing error tests named in section 6. Review malformed retry numeric types within existing strict protocol validation; focused source parsing is not malformed-input proof.
3. Render retry followed by success and exhaustion before/after a later Final and within recalled history. Confirm separate rails, notices outside Working, no invented semantic Final/count, full-source copy on one owner, scoped actions with original source ids, title-only reasoning, completion-only marker updates, and stopped/cancelled distinctions. Reconcile old test assertions that expected retry parts to be discarded or failures to be implicit success.
4. Prove streaming Markdown acceptance/retirement for visual attempt slots, focus/disclosure keys, off-bottom anchors and bottom follow, narrow 360px wrapping, automation, and ordinary mounted Zellij. Review exact source-ordinal/text-coalescing expectations and nested disclosure preservation under live replacements. No manual/UI result is claimed.
5. Build and validate the exact selected current-RID sidecar through the prescribed QA helper; update source-pin fixtures and docs to the local candidate. Generator formatting is not regression coverage. Windows deployment/visual confirmation remains operator-owned.

### Decision candidates and remaining scope

- **used:** D1–D5 source mechanisms as described above; primary retains adoption/acceptance ownership.
- **used:** persisted notices use factual past wording (`was scheduled; start not recorded` until explicit `started`) rather than inferring active retry from session busy, elapsed time, or an old marker. Existing live retry status supplies current activity. This avoids resurrecting incomplete old attempts on a new turn.
- **used:** source/slice wrappers are ephemeral Controls presentation only; no second store/API/service/transport or new timeout/limit.
- **Blockers:** none for source readiness. **Human Decisions:** none. **Outstanding substantial source scope:** none. Tests/docs/artifact/manual proof remain required QA work, not accepted defects or optional expansion.

## 12. Coordinator source admission

Historical source admission; its unrun QA items are superseded by sections 14–16, not current missing proof.

- Authoritative source candidate: parent `455c8d4e6745c7f284d89395b94f40a4215e37c4` on `ai/retry-failure-ui-plan`, selecting component `115a19ea867001b2e3da7aee5c807493f8227679` on `retry-failure-ui`. Both source trees were clean at the admission preflight; this coordinator update changes only the plan and is left for QA's additive finishing commit.
- `IMPLEMENTATION-REVIEW` receipt `review-5235fd86d4e0` traced the complete producer/persistence/GET-event/Runtime/control/mounted-host foundation and returned **FOUNDATION PRESENT**, with no major omission or prerequisite. This was a read-only source review, not an executable QA pass.
- Primary adopts D1–D5 as used, including the source/slice presentation wrapper and honest historical scheduling wording. No new scope, limit, alternate path, or human decision is added.
- Required QA Starting Issues are section 11's five groups: producer scheduling/cancellation and request neutrality; live/history/error/state convergence; rendered segmentation/identity; Markdown/focus/scroll/narrow/accessibility behavior; exact selected-sidecar proof, fixtures, generated formatting reconciliation, and current docs. Review adds no major repair pass.
- Source readiness: **READY_FOR_QA**. Unmet source prerequisites: none. Tests, sidecar artifact execution, and rendered/Windows proof: **not run**. Preserve both provisional source commits; no automatic QA, publication, root integration, or cleanup follows this handoff.

Expansion options, not current obligations: investigate/fix the network cutoff if request-level evidence becomes available; add user-configurable retry policy only if explicitly requested; add broader theme support only under a separate current UI requirement.

## 13. Sequential QA receipt (partial; 2026-10-08 assignment, execution crossed UTC midnight)

Historical partial receipt retained unchanged below. Section 14 supersedes its cumulative/coverage gaps; sections 10 and 15 supersede its next actions and blocker disposition without erasing failures.

- Ownership preflight matched parent `455c8d4e6745c7f284d89395b94f40a4215e37c4` and clean component `115a19ea867001b2e3da7aee5c807493f8227679`; preserved the coordinator's plan-only update. No delegation or unrelated-root integration.
- Earliest existing processor suite: **passed**, 33 tests. Strengthened socket-reset test initially **failed** because the HTTP fixture destroyed the socket before the consumer necessarily received content. The fixture now honors a test-only consumed-delta gate before reset. Exact rerun: **passed**. A subsequent full processor run **failed** once on persisted reasoning order (`two`, `one`); exact rerun and later 5-file and 8-file suites **passed**. Added full scripted-part assertion diagnostics; intermittent ordering remains to investigate rather than silently waive.
- New producer assertions cover closed partial reasoning/text before marker, distinct resumed parts, unchanged HTTP request, GET order, six attempts/five markers, exhaustion versus nonretryable stop after the same count, backoff cancellation without start/request, non-API retry identity, and provider-message transparency for aborted reasoning-only content.
- Final focused upstream command: `bun test test/session/processor-effect.test.ts test/session/retry.test.ts test/session/message-v2.test.ts test/session/messages-pagination.test.ts test/session/compaction.test.ts test/patched-dependencies.test.ts test/session/prompt.test.ts test/tool/task.test.ts`: **passed**, 385 passed / 2 skipped / 0 failed (96.13s). Package `bun typecheck`: **passed**. These are source tests, not artifact proof.
- Inspected and retained the inherited generator formatting in all four named tests; no semantic regression coverage claimed from formatting. New component additive test commit: `e57332abfda981d5ff561ae988e66d15c7d2e421`. No production/schema changes in this correction; inherited generated surfaces remain unchanged.
- Named Runtime error regressions: **passed**, 2 tests, via canonical fast helper with focused filter and sidecar build disabled (focused in-process proof only).
- Early RuntimeSidecar route: **blocked** at provisioning because the component test edits were still dirty. No sidecar test executed and no bypass used. Component is now committed; parent candidate aligns gitlink and both pins before rerunning the exact helper.
- The processor order observation did not reproduce in a diagnostic ten-iteration exact run (**passed**, 10/10 with full scripted part facts included on assertion failure). Separate `bun test test/session/session.test.ts`: **passed**, 15/15 including existing fork checks. No identifier/clock workaround was added; original observation remains recorded, not attributed to an unproven cause.

### Repairs and current evidence

- Runtime numeric parsing now checks JSON Number before `TryGetInt32`, requires positive retry ordinals, and omits an invalid/less-than-ordinal optional budget rather than inventing one. Malformed optional status code stays absent. This fixes six failing numeric cases without dropping persisted failure. Eight strict-numeric cases plus persisted source-over-supplement/reattach and complete-only marker start/disposition tests pass. The live-message test first omitted canonical outer session ownership; corrected its fixture instead of adding a product fallback. Initial new raw-string compile errors were fixed.
- Restored the existing retry status cause text through the existing Runtime sanitizer while keeping retry priority above generic Thinking. Reconciled both reflection-based parser test adapters with the implementation's instance parser; removed only the superseded `retry` protocol-no-op theory case and replaced it with live retry update coverage. The 11 failures in the first full fast run were accounted for by these current-contract changes. Exact affected selection: **passed**, 24 tests.
- An unrelated-looking but reached diagnostics test raced against any message event and sometimes asserted an absent part id. It now waits for its actual `message.part.delta`/part-id observation. Exact failing test: **passed**. No product diagnostic behavior was changed.
- Controls adds singular `1 retry` wording. New `OpenCodeControlTests.Retry.cs` covers real 360/900-DIP layout and selectable/automation text, source ordinals after suppressed reasoning, separate attempts after a later Final, one whole-source copy owner, restricted history actions, opened compact history without extra physical counts, composer focus through marker-only replacement, visual Markdown slot acceptance/retirement, and off-bottom versus bottom-follow boundary insertion. Mounted Zellij test uses the ordinary pane/control path, not sample runtime code. Focused Controls/Zellij selection: **passed** (4+1 before the two later scroll cases; scroll cases **passed**, 2/2).
- Snapshot command: `dotnet run --project tools/OpenCodeAvalonia.UiSnapshots -- --out .ui-snapshots --only control-retry-failure,control-retry-success --sizes 900x700,360x700`: generation **passed**; gallery and all four PNGs visually inspected, **passed** for distinct rails, preserved closed thoughts, visible inline cause/count/stopped text, successful retry retaining historical failure, and narrow wrapping. Ignored evidence is under `.ui-snapshots/run-local/control-retry-{failure,success}/`. This is synthetic rendered Skia proof, not Windows deployment or full accessibility certification.
- Real artifact theory `CustomSidecarRetryFactsSurviveLiveGetAndReattach` exercises success, six-attempt/five-marker exhaustion, cancellation during backoff, and marker-less nonretryable stop through local scripted provider → selected processor → durable parts → managed selected event/Runtime → exact GET → fresh attach → mounted 360-DIP control → next prompt. Initial three failures were a test HTTP writer resetting requested 400/503 to 200; fixed writer status ownership. A later interruption assertion raced marker-before-status ordering; it now waits for both independent facts before cancelling. Latest two four-case focused runs: **passed** (19s and 18s).
- Earlier early `Risk=RuntimeSidecar` after candidate construction: **passed**, 75/75. Exact source is clean component `e57332abfda981d5ff561ae988e66d15c7d2e421`; parent candidate `40702d197` records it and both pins. Artifact: `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode`, stamped `1.18.31-avalonia.dev`, upstream package `1.18.31`, Bun `1.3.14`, `bun install --frozen-lockfile --ignore-scripts`, `OPENCODE_VERSION=1.18.31-avalonia.dev bun run build --single --baseline --skip-install`. Executable SHA-256 `e7aaeb2d7003ba0b09939b4f7c8f0f090646c47e23b03712ec47a20b820c2ba2`; stamp identity `110AC4FB1E7388572132F094970B3CD138E0E2649AA7BFF3CE14489D57B9F50C`. Native exact-selected source build/provenance passed; no Windows or dependency-cache-cold claim.
- `dotnet build OpenCodeAvalonia.sln -m:1`: **passed**, zero warnings/errors. Full `bash scripts/run-fast-tests.sh`: **passed**, 2,597 passed / 8 existing skips / 0 failed before the two final scroll cases; a final refresh is recorded below. Skips are inherited, not introduced. No source-pin literal fixture matched the superseded commit in `tests/`; operational pins and all current owning docs were reconciled.
- Current control/transcript contract, current-state, compatibility/release/known-limit records, current source-selection decision references, upstream investigation, and snapshot playbook are updated. Schema/public generated inputs did not change in QA, so the inherited opencode/schema/client typechecks and canonical generation remain applicable to the unchanged production surfaces; QA reran package opencode typecheck. Four inherited generator-formatted tests remain in history and were executed in the eight-file source suite.

### Unresolved cumulative proof / next investigation

1. The first all-slow run failed `CustomSidecarArtifactProvesExactTaskReceiptResumeIsolationAndPagination` waiting for Ready after releasing child follow-up (50s; Runtime showed Running/Starting response with three messages/one tool). Runtime 42 passed/1 failed, Controls 21 passed; the whole route then **timed out** at 360s. Exact failed test rerun **passed**, 7s.
2. The next all-slow run completed **failed** only on the retry theory's marker-before-status fixture race (repaired above); Runtime 42 passed/1 failed, Controls 21 passed.
3. The latest all-slow run failed `CustomSidecarArtifactStopsFourExternalReadsAndAdvancesLaterRequests` waiting for the later provider request after cancellation (65s, two provider requests observed). Runtime 42 passed/1 failed; route **timed out** at 360s during Controls. Exact failed test rerun **passed**, 4s.
4. The new retry theory also intermittently reached Ready/reattach, then failed its *next independent prompt* Ready wait for stopped and interrupted outcomes. The interrupted diagnostic showed Running, two provider requests, a user / completed aborted assistant / new user, and no new assistant. Exact stopped and later full four-case reruns pass. Added a bounded, sanitized canonical GET shape diagnostic on this assertion's failure to distinguish producer non-execution from Runtime event loss; that enriched failure has not reproduced yet. Do not remove next-prompt assertions, add sleeps/retries/polling to product, raise caps, or claim a later pass fixes the observation.

**Next falsifier:** isolate this next-turn-liveness mechanism using the existing scripted-provider theory and the two named sibling smoke cases. Capture canonical ordinary GET/status and admitted-input/runner ownership on a failure without logging prompt bodies/auth/config. If upstream repair is necessary, commit the component and realign parent candidate/pins before rebuilding SidecarEnsure. Do not keep rerunning unchanged full suites merely to obtain green; cumulative all-slow remains unmet until causally justified proof is current.

**Remaining directed acceptance work:** close any residual proof gaps for retry-marker transparency in doom-loop inspection and fork ordering (existing general tests passed but no new marker-specific test for those two paths), Runtime selected-region persisted retry/error convergence, and disclosure keyboard/focus preservation across retry replacements. Existing shared-path tests and source review are supplemental, not an assertion that these specific combinations were executed. After repairs/coverage, rerun exact failures, affected groups, build/fast/all-slow and reconcile the final ledger/commit. No substantial missing subsystem or necessary architectural departure has been found; this is unfinished ordinary QA, not a human architecture checkpoint.

**Decision candidates (not primary adoption):** **used** — test-only retry hints and consumed-delta/status readiness synchronization; **used** — Runtime-only strict positive ordinal/optional coherent budget parsing (counts, not a new retry cap), with invalid optional facts omitted and existing strict live-event handling retained; **used** — existing sanitized retry cause display. All are reversible source/test repairs; no producer budget, timer, transport, store, or recovery path changed. **Blockers:** unmet cumulative proof and unresolved intermittent liveness evidence. **Human Decisions:** none. Publication/integration/cleanup not requested; Windows proof not run.

### Partial checkpoint validation and ownership transfer

- Final full fast refresh: **passed**, 2,599 passed / 8 existing skips / 0 failed (Core 36, Runtime 1,472, Controls 617, DebugHost 89, Zellij 337, LSP 13, LiveSmoke 30, shaping 5). Subsequent assertion-only tightening requires exact reasoning keys, non-null focused composer, and effective rather than local visibility in artifact rendering. Focused helper run after those changes: **passed**, Runtime artifact 4 / Controls 6 / mounted Zellij 1. No production change followed the full fast pass.
- Parent/component `git diff --check`: **passed**; inspected task deltas and current pins; no unresolved Git conflicts. Conflict-marker search found only the existing Markdown setext-heading fixture. No credentials/private data or generated binaries/images are staged. The component remains clean at `e57332abfda981d5ff561ae988e66d15c7d2e421`; the parent additive checkpoint retains `40702d197` and `455c8d4e6` provenance and does not claim full QA completion.
- This invocation ends **INCOMPLETE**, with safe repairs/tests/docs committed for the next sequential QA owner. Cumulative all-slow, causal liveness resolution, and the named residual directed proofs remain required. No major-gap/human-architecture checkpoint is asserted. Ignored native artifact, test output, and four inspected snapshots remain in the assigned worktree; no processes were intentionally left running, no cleanup/publication/root update was performed.

## 14. Sequential continuation evidence

Historical continuation receipt and current cumulative results retained below. Section 15 supersedes its proposed routing with the primary's adopted bounded disposition; complete causal attribution is not an added acceptance requirement.

- Custody verified at clean parent `5c0a4fb08daa8b6d7dfd833ef8aeca048fe54138` and clean component `e57332abfda981d5ff561ae988e66d15c7d2e421`; prior owners terminal per assignment. No delegation, allocation, integration, or publication.
- Enriched the retry smoke's failure-only diagnostic with canonical IDs/parents/times/completion/error category, upstream status, Runtime order, and classified title/initial/next provider counts. Diagnostic failure preserves the original assertion; no bodies/auth/config are emitted. Exact four-case artifact falsifier **passed** (4/4, 21s), then the targeted retry plus two sibling liveness scenarios **passed** (6/6, 30s). Neither passing rerun establishes a liveness fix.
- Marker-specific doom-loop and fork-order/remapped-owner tests added: exact tests **passed** (2/2), then both source files **passed** (54/54), opencode `bun typecheck` **passed**. Initial doom-loop fixture omitted the Permission service from exposed layer outputs; fixed the fixture and immediately reproved. No producer changes.
- Added selected-region retry/error persisted→live→reload convergence and real 360-DIP disclosure Enter/Space, focus retention, selection and scoped copy proof. Initial C# raw-string/import compilation defects corrected. Selected-region reload initially failed because the fake cursor page retained its original snapshot; updated that fixture's persisted page, not Runtime. Exact selected-region test **passed**; real keyboard/focus/copy test **passed**.
- New host evidence: Bun reported a negative total duration on one exact test invocation. A read-only 15-second native Python observation comparing consecutive realtime samples under a monotonic deadline recorded **one backward wall-clock step of 2643.115479ms** (12,785 samples). This establishes actual host clock instability, not yet attribution of any smoke failure. Production identifiers and message physical order use wall time; no clock/ID workaround, machine setting, sleep, retry, or policy change has been made. Capture canonical ordering on a failing artifact run before concluding causation.
- Component additive commit `86706faf99be0d88087172eb833a4a652208ee80` contains only the two new upstream tests/layer exposure; clean on `retry-failure-ui`. Parent candidate `9eb8895a7084de62f94e6194c27bc0d27c04ce0a` records that gitlink and both operational pins before provisioning. All earlier source/test/provisional commits retained. Generated APIs and producer/runtime/control behavior are unchanged in this continuation; terminal subtraction **none**.
- Exact linux-x64 artifact rebuilt by the canonical helper: **passed**. Current DebugHost app-local executable SHA-256 `9daa7d02a16eb33a68d8e6a02bdc7e8f794fe52f8d125e757d8bd0a0a9d4c000`; stamp identity `D92A309D24813DC63AC13EBD7117EB040D4C5B6EB2E65CE8BA635D3D58F1EDB4`, source/gitlink `86706faf99be0d88087172eb833a4a652208ee80`, version `1.18.31-avalonia.dev`, Bun `1.3.14`, same frozen-install/baseline build commands as section 13. No dependency-cache-cold, Windows, publication or deployment claim.
- Bounded diagnostic repetitions: three four-case exact runs **passed**, 12/12. Concurrent native observation recorded four backward realtime steps, about 2602–2646ms and about 32 seconds apart. A temporary 11-case targeted expansion then **failed**, 10 passed / 1 failed: exhaustion expected retry order `[1,2,3,4,5]`, observed `[2,3,4,5,1]`. Expanded failure diagnostics to cover initial assertions and canonical retry IDs/times, not just the next prompt. Exact expanded rerun **passed**, 11/11. Removed the temporary repetition rows; retained the original four outcome cases and every original assertion. No failure waived by that removal or rerun.
- Direct bounded read-only source probes (no fake clock or persistence): the actual schema `ascending()` emitted a lower next ID when real wall time stepped backward 2689ms; `MessageV2.modelTurn` over a failed-turn/later-user fixture using two actual timestamps sampled across another 2706ms reversal produced no target and zero pending external users. This proves the conditional clock/order failure mechanism is reachable in this host. It is **not** a captured canonical failing smoke tuple and does not attribute all three liveness scenarios; no generic Runner idle/finalizer fix or identifier workaround is justified by this evidence.

### Current cumulative proof and residual

| Check | Status | Exact result / limit |
| --- | --- | --- |
| Nine upstream files (section 13's eight plus `session.test.ts`) | passed | 402 passed / 2 existing skips / 0 failed, 94.55s; includes preserved generator-formatted tests. |
| Opencode `bun typecheck` | passed | New upstream tests included; no API/schema/generator change. |
| `dotnet build OpenCodeAvalonia.sln -m:1` | passed | Zero warnings/errors. |
| `bash scripts/run-fast-tests.sh` | passed | 2,601 passed / 8 existing skips / 0 failed: Core 36, Runtime 1,473, Controls 618, DebugHost 89, Zellij 337, LSP 13, LiveSmoke 30, shaping 5. |
| `bash scripts/run-slow-tests-with-sidecar.sh` | passed | Runtime 43 + Controls 21 = 64 passed / 0 skipped / 0 failed; phases 3m6s and 1m30s within unchanged route watchdog. |
| `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` | passed | 79 passed / 0 skipped / 0 failed against the new exact artifact. Includes named prior failures. |
| Inherited four inspected Skia images | passed | Rendering production source unchanged; synthetic normal/narrow proof remains applicable, not Windows. |
| Windows/optional-theme/manual provider proof | not run | Excluded/operator-owned limits unchanged. No external LLM calls or interactive app launch. |

No production/test changes followed those final cumulative runs. Current owning source-pin docs are aligned. No substantial missing system or material architectural departure found. No new test skip, timeout/backoff/effort change, product retry/polling, clock manipulation, machine installation, Developer Tools, publication, root integration or cleanup.

Local handoff is the additive parent commit containing this section, descended from `9eb8895a7`, on `ai/retry-failure-ui-plan` in the same retained worktree. Parent/component diff hygiene **passed**, no unresolved conflicts, current-doc stale-pin/conflict scans clear, and the changed tests/docs contain no credentials/private transcript data or generated artifacts. Component stays clean at `86706faf99be0d88087172eb833a4a652208ee80`. This is an **INCOMPLETE** QA handoff, not `COMPLETE-CANDIDATE`; all completed task-owned edits are included, ignored artifacts remain local, and no worker is intentionally left running.

**Decision candidates:** **used** — failure-only sanitized canonical/provider classification diagnostics and directed tests through existing seams; **proposed** — operator-owned host clock stabilization before further causal attribution. **Remaining blocker:** liveness/order investigation is unresolved despite passing current suites; clock instability demonstrably violates the ordering assumption and must not be papered over. **Major-gap Human Decisions:** none. **Publication:** not requested, not a local-phase blocker. **Next action:** primary reviews this incomplete but durably checkpointed result and routes the host prerequisite; then targeted QA captures canonical ordering/admission/Runner state if failures persist under stable realtime. Do not declare complete acceptance from the green cumulative runs alone.

## 15. Primary acceptance disposition and docs checkpoint

Historical pre-synchronization disposition. Section 16 supplies the requested targeted reproof; primary final acceptance remains pending.

- **Authority and custody:** primary `@qa` adopted the disposition in the bounded final docs/ledger assignment. Previous writers and investigator are terminal. Docs-only ownership preflight found clean parent `9d9a80b328675897afe388c93a262b12f9786b6d` on `ai/retry-failure-ui-plan` and clean component `86706faf99be0d88087172eb833a4a652208ee80` on `retry-failure-ui` in section 2's retained worktree. This additive parent docs commit preserves all source/test history, gitlink/pins and ignored proof artifacts; no component mutation or cleanup.
- **Adopted decisions:** D1–D5 and routine numeric/safe-cause/test synchronization refinements stand; D6 selects operator host-clock stabilization then targeted reproof. No new workflow policy, product mechanism, threshold, bypass or broad source-foundation blocker. Final product QA acceptance is **blocked** only for current-host ordered-attempt/later-turn reliability, not for missing cumulative commands or unpublished local commits.
- **Independent source/history consultation:** `review-92fa7c1c8179`, read-only and terminal, compared parent base `968fadf12ee915325966e1815009ca30ae2ff39c` / component base `b751f7c152e8a6cbf8fd171769ba5419d65531fb` with this candidate. Both identifier generators, prompt `Date.now` creation, timestamp-first message comparator, part-ID order, `modelTurn` selection, Runner/lifecycle/session/status and Runtime Windowing ordering were byte-identical/unchanged. The task adds informational markers consumed in that existing canonical order and the required presentation. No new independent ordering defect was found in this narrow scope; this is not global absence proof or new executable validation.
- **Evidence and limit:** section 14's actual captured-time probes establish reachable inherited ID/model-turn vulnerability: after a backward step, a later user can sort before the previous final and lose the model-turn target. The actual artifact marker sequence `[2,3,4,5,1]` is a failed feature assertion, not merely a hypothetical environment concern. Runtime/Controls retain canonical part order, so misordering can scramble attempt segments and choose the wrong last-marker exhaustion wording. Baseline provenance supports separate follow-up scope but does not waive current-host failure. Earlier later-turn/Task failures are not all canonically attributed; neither all-stall causation nor a single-cause fix is claimed.
- **Proof freshness:** section 14's upstream 402 passed / 2 skipped, fast 2,601 passed / 8 skipped, all-slow 64 passed, RuntimeSidecar 79 passed, build/typecheck, and retained normal/narrow snapshots and mounted Zellij checks remain **passed** on unchanged source/tests. No product test, runtime repetition, clock probe/manipulation or app launch is part of this docs checkpoint. Product build/tests for this docs-only delta: **not applicable**. Windows UI/deployment: **not run**, separately operator-owned; Linux clock evidence does not explain the original Windows provider-reset duration.
- **Remaining action:** section 10's stable-host targeted reproof, then primary acceptance. No human decision is required for existing scope. Backward-clock tolerance is an optional separately authorized expansion, not unfinished implementation here. No unchanged broad-suite rerun or exhaustive historical attribution is required.
- **Docs checkpoint scope:** only this plan, `docs/architecture/current-state.md` and `docs/reference/alpha-status-and-known-limitations.md`; terminal subtraction **none**. Direct reconciliation, diff hygiene/conflict/stale-acceptance scans and local commit complete the docs checkpoint, not product QA acceptance. Publication/protected-root integration/cleanup remain **not requested**.
- **Docs validation:** direct review against the primary assignment, complete docs-delta/scope/sensitive-content review, `git diff --check`, unresolved-conflict checks and targeted stale-acceptance scans **passed**. Historical unmet-proof and investigation wording in sections 11–14 is deliberately retained with explicit supersession pointers; it is not a current blocker inventory. No product/test/configuration or gitlink/pin change; no Markdown-only tests. The local handoff is the additive three-document commit containing this receipt, descended from `9d9a80b328675897afe388c93a262b12f9786b6d`.

## 16. Post-synchronization targeted revalidation (2026-10-31)

### Custody, scope and identity

- **Assignment:** sole sequential QA owner for the outstanding targeted checks and durable receipt, not a new whole-product QA wave. Prior owners terminal per assignment. Direct parent/component preflight matched clean parent `b99d63989f7032efd52ab98dee06e8c7be3b4543` on `ai/retry-failure-ui-plan` and clean component `86706faf99be0d88087172eb833a4a652208ee80` on `retry-failure-ui`, in section 2's retained worktree. No delegation, allocation, baseline integration or component edits.
- **Changed prerequisite:** user reports synchronizing time; the Windows screenshot indicates accuracy at one instant only. Independent evidence below measures Linux realtime relative to Linux monotonic time, without Windows access, Internet time queries or clock changes. It does not identify the synchronization source or diagnose the original provider reset.
- **Source/artifact unchanged:** parent gitlink, Runtime resolver pin, SidecarEnsure pin and component HEAD all remain `86706faf99be0d88087172eb833a4a652208ee80`. The canonical helper reported the app-local `linux-x64` sidecar current and reused it (no Bun sidecar rebuild). Executable `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode` still has SHA-256 `9daa7d02a16eb33a68d8e6a02bdc7e8f794fe52f8d125e757d8bd0a0a9d4c000`; stamp identity remains `D92A309D24813DC63AC13EBD7117EB040D4C5B6EB2E65CE8BA635D3D58F1EDB4`, version `1.18.31-avalonia.dev`, package `1.18.31`, with the retained frozen-install/baseline-build provenance. Native Bun used `1.3.14`; the helper used native .NET SDK `10.0.113`. No dependency-cache-cold, release or Windows claim.

### Exact checks and clock observation

One ignored one-shot Python diagnostic sampled `time.time_ns()` / `time.monotonic_ns()` about every 5ms while sequentially running these unchanged checks, continuing to at least 120 monotonic seconds. Its observer was joined, both child exits were collected, and the invocation returned exit 0; a subsequent exact-command process check found no diagnostic/test-command processes remaining. No recurring job/service was created. Diagnostic-only outer monotonic process waits were 60s for Bun (outside its unchanged 30s test bound) and 800s for the helper (outside its unchanged phase watchdogs), both below the 900s tool bound; expiry/interruption kills and reaps the owned process group and fails the invocation, never retries or accepts partial proof. Neither outer bound fired; these disposable diagnostic limits do not change product/test contracts. Command and diagnostic output are retained at `artifacts/clock-revalidation-2026-10-31.{py,log}`. Diagnostic SHA-256: `e0a6f9ed91de51bf4a962ac1c847994e0e413fe278e1f9549d2c9a959cb5c560`; output SHA-256: `983ea5dfa06c1846c326a2a1cfb289764bdb88919525275202881e6380c19eb4`. These ignored artifacts are not staged.

Both commands ran with `$HOME/.bun/bin` prepended to PATH. From `upstream/opencode/packages/opencode`, retaining `bunfig.toml` package preloads and the existing 30,000ms package test bound:

```bash
bun test --timeout 30000 test/session/processor-effect.test.ts --test-name-pattern '^session.processor effect tests reset reasoning state across retries$'
```

From the assigned parent worktree, with tool timeout `900000ms` and unchanged helper phase/per-test watchdogs:

```bash
bash scripts/run-slow-tests-with-sidecar.sh --filter "FullyQualifiedName~CustomSidecarRetryFactsSurviveLiveGetAndReattach|FullyQualifiedName~CustomSidecarArtifactProvesExactTaskReceiptResumeIsolationAndPagination|FullyQualifiedName~CustomSidecarArtifactStopsFourExternalReadsAndAdvancesLaterRequests"
```

| Check | Status | Result |
| --- | --- | --- |
| Original processor ordering case, run once | passed | 1 passed / 0 failed, 37 filtered out, 16 assertions; Bun 6.34s, outer monotonic 6.377s; exit 0. |
| Sidecar-aware preflight/provision | passed | Exact app-local sidecar current/reused; DebugHost build 0 warnings/errors, 10.98s; no GUI launch. |
| Named artifact selection, run once | passed | 6 passed / 0 failed / 0 skipped: retry outcomes `success`, `exhausted`, `interrupted`, `stopped`, plus both named sibling tests. Test phase reports 26s; complete helper 65.620 monotonic seconds; exit 0. Other solution projects had no matching tests, not additional passes. |
| Bounded native clock observation | passed | 120.003090736 monotonic seconds, 23,561 samples, **0 backward realtime steps**, largest observed backward magnitude **0ms**. Both commands completed inside this observation. |

Observed realtime labels: `2026-10-31T12:45:08.954426Z` through `2026-10-31T12:47:08.957516Z` (host labels, not independently verified UTC accuracy). At approximately 30/60/90/120 monotonic seconds, realtime-minus-monotonic offset changes from the initial pair were respectively `-0.000438`, `-0.000547`, `-0.000518`, `-0.000458ms`. Consecutive offset-change extrema were `-0.284722` / `+0.284722ms`; maximum sample gap was `10.570175ms`. The clocks are read sequentially, so offset jitter also includes sampling/scheduling skew. The observation spans several former approximately 32-second reversal cycles; it establishes **no backward jumps observed during this window**, not permanent stability, exact absolute time accuracy, or absence of sub-sample events.

### Disposition and durable handoff

- **Before versus after:** prior native observations recorded 2.6–2.7-second backwards steps, actual identifier reversal and an artifact order failure `[2,3,4,5,1]`. Those failures remain in sections 13–15. After user-reported synchronization, this single bounded observation had no backward steps and all named original assertions passed. No test failure, repair, retry-to-green or assertion relaxation occurred in this invocation. No claim attributes every earlier stall to the clock.
- **Proof freshness:** section 14's upstream 402 passed / 2 skipped, fast 2,601 passed / 8 skipped, all-slow 64 passed, RuntimeSidecar 79 passed, build/typecheck, four normal/narrow Skia inspections and mounted Zellij proof remain current on unchanged source/tests. Broad suites were **not run** again, as adopted in D6/section 10; this checkpoint supplies only the missing targeted reproof. Product reruns for the subsequent docs-only delta are **not applicable**.
- **Changes/removals:** only this plan and minimal current-state/known-limitations prose change; terminal subtraction **none**. No product, test, schema, pin, gitlink, timeout, retry policy, monitor or ordering architecture change. Normal helper restore/build/test outputs were refreshed; .NET emitted first-use setup output including a development HTTPS certificate installation, not an agent-requested trust/time configuration change. No machine tooling installation or intentional host-setting change.
- **Decision candidates:** **used** — retain D6's stable-clock operating assumption and unchanged broad proof; **proposed** — primary admits this targeted revalidation as satisfying the remaining checkpoint. These are not new adopted decisions or self-acceptance. **Blockers:** none for this assignment. **Human Decisions:** none for existing scope; primary retains acceptance ownership. Optional backward-clock tolerance would require separate scope authorization.
- **Limits:** Windows UI/deployment and optional-theme/manual provider proof **not run**; original approximately 15-minute reset unresolved/out of scope. No external LLM calls, Windows interop, app GUI launch, clock changes, protected-root update, publication or cleanup. Local-only component reachability is not a local completion blocker.
- **Docs validation:** direct review against this bounded assignment, complete changed-doc scope/sensitive-content review, parent/component `git diff --check`, unresolved-conflict checks, and targeted conflict/stale-acceptance scans **passed**. Remaining blocked/incomplete language is explicitly historical; current header, ledger, next action and owning docs consistently retain primary acceptance as pending. No subjective Markdown tests or new policy review gate.
- **Receipt:** **COMPLETE-CANDIDATE**, primary final acceptance pending. The durable local handoff is the additive three-document commit containing this section, descended from `b99d63989f7032efd52ab98dee06e8c7be3b4543`; all inherited history and ignored proof artifacts remain in the retained task worktree. Next action belongs to primary acceptance, not further unchanged QA repetition.
