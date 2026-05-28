# Runtime Persistence Boundary Investigation Plan

Date: 2026-05-28
Status: implementation committed locally at `5d73125e29fb5e7086b6275a0bfe5e4513fd1fad`; current `origin/dev` merged cleanly into task branch during steering compatibility implementation; active-run follow-up failure classification fix and follow-up idle-interruption classifier preservation blocker implemented and validated, awaiting separate handoff commit
Task branch: `ai/persistence-boundaries-plan`
Task worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-persistence-boundaries-plan`

## User Outcome

Investigate whether OpenCodeAvalonia loses too much transcript/error/tool context when an active response errors, crashes, or is terminated, and build a durable plan for improving persistence boundaries without pretending corrupted or incomplete in-flight state is authoritative.

The triggering report is that after a failed or interrupted response, the UI can show only `Response opened. No visible Content.` and/or a generic `Interrupted` / `Previous run did not finish.` row after restart/retry, while the specific error message and any completed streamed/tool context are not visibly durable.

## Scope

- Inspect current runtime message/SSE merging, terminal prompt-error/interrupted rows, snapshots/autosave, exact-session attach, and SampleHost shell-state persistence.
- Decide what should become durable at stable, semi-stable, and in-flight boundaries.
- Compare with upstream/OpenCode Desktop behavior or broader ADE practice where available.
- Produce a concise implementation plan with validation strategy and explicit proof limits.
- Keep this as planning/investigation until the user gives a separate implementation prompt. The 2026-05-28 follow-up implementation prompts opened the conservative runtime synthetic terminal-row recovery slice, minimal SampleHost/Zellij wiring needed to pass existing runtime persistence configuration into pane controls, and a review-blocker fix for latest-prompt-only interruption suppression.

## Ownership Guardrails

- OpenCodeAvalonia must not build or maintain a shadow transcript database for normal conversation transcripts, tool history, assistant output, or streamed-token history.
- Upstream/OpenCode sidecar storage remains the authoritative store for real conversation, tool, and message facts. On exact-session attach, OpenCodeAvalonia refreshes those facts from upstream before considering any local recovery rows.
- The first implementation slice is limited to OCA-owned synthetic terminal-row recovery for rows upstream cannot know about, especially prompt error and local interrupted/recovery rows.
- Broad observed streaming/tool crash journaling remains explicitly out of scope unless a later user decision promotes it after privacy, retention, provenance, and UX review.
- SampleHost/Zellij involvement is conditional and minimal: first prove whether runtime/control owns the whole fix; touch SampleHost only if needed to pass existing storage/options for pane recovery, never for pane-owned transcript persistence.

## Out Of Scope For This Investigation Pass

- No implementation beyond the explicitly opened runtime synthetic terminal-row recovery slice, minimal SampleHost/Zellij storage-options wiring lane, and the focused review-blocker fix.
- No OCA-owned persistence for normal conversation transcripts, tool history, assistant output, streamed-token history, or any shadow transcript database.
- No GUI launch/manual smoke without explicit authorization.
- No provider-account live repro or credential-dependent validation.
- No broad public API expansion unless investigation proves it is required.
- No automatic sidecar restart/reattach policy change in this plan unless explicitly promoted later.

## Current Working Diagnosis

1. Runtime-owned terminal prompt-result messages are local synthetic transcript facts, not upstream OpenCode session rows.
2. Runtime synthetic terminal-row recovery now persists OCA-owned prompt error/interrupted rows and merges exact-session, prompt-matched rows after upstream refresh.
3. Review found Zellij SampleHost exact-session recovery persisted pane/session identity but did not pass pane `StorageRoot`/enabled `PersistenceOptions`; the minimal implementation lane now wires those control properties while preserving `ExistingSessionId` and `RestoreLatestAutosaveOnStart = false`.
4. Follow-up review found restored terminal rows suppressed generic unfinished-turn classification globally; the review-blocker fix leaves classification enabled and makes terminal-turn checks prompt-aware so only a terminal row closing the latest unfinished prompt suppresses the generic interrupted row.
5. The existing stable snapshot policy intentionally captures only `Ready` and safely restorable `WaitingForApproval` boundaries. That avoids corrupt in-flight resume, but it can be too conservative for operator audit/history when already-seen text, terminal errors, or tool states were streamed and may correspond to real side effects.
6. Upstream OpenCode persists message/part rows incrementally enough to make the sidecar store the primary transcript authority after exact-session attach: user messages, tool pending/running/completed/error states, assistant errors, step starts/finishes, text/reasoning part finalization, and cleanup-interrupted tools are written through `session.updateMessage/updatePart` and stored in `message`/`part` tables. Important correction from review: upstream `updatePartDelta` is bus/sync-only in the reviewed public source, so not every token/delta is independently SQLite-durable before a later `updatePart`/cleanup. OpenCodeAvalonia should therefore trust upstream-persisted rows after refresh, but separately persist OCA-owned terminal rows and treat any broader locally observed streaming/tool facts as audit-only unless upstream confirms them.

## Evidence Collected So Far

- Runtime terminal errors/interrupted rows are appended by `ApplyRuntimeTerminalPromptFailureAsync(...)` and `TryAppendRuntimeTerminalPromptMessage(...)` as synthetic assistant `OpenCodeTextMessagePart` rows with metadata source `opencodeavalonia_runtime_prompt_error` or `opencodeavalonia_runtime_prompt_interrupted` (`OpenCodeRuntimeSession.cs:1089-1213`).
- The terminal error path captures a recoverable boundary after appending (`OpenCodeRuntimeSession.cs:1134-1139`), but autosave only writes if host-enabled persistence exists (`OpenCodeRuntimeSession.Snapshots.cs:1222-1271`).
- Snapshot construction only succeeds for `Ready` or restorable `WaitingForApproval`; running/cancelling/tool-wait exports fall back to the previous recoverable snapshot plus a notice (`OpenCodeRuntimeSession.Snapshots.cs:579-632`, `OpenCodeRuntimeSession.Snapshots.cs:744-763`).
- Normal live SSE message/part updates mutate `_liveMessages` but do not directly autosave; snapshot capture happens on selected refresh/operator/terminal boundaries (`OpenCodeRuntimeSession.cs:3188-3790`, `OpenCodeRuntimeSession.cs:5324-5348`, `OpenCodeRuntimeSession.cs:5792-5796`).
- Zellij creates runtime configs with `ExistingSessionId = pane.RestoredSessionId` and `RestoreLatestAutosaveOnStart = false` (`MainWindow.cs:1634-1647`).
- Zellij shell state exports only pane/session binding and run-target metadata, not transcript/error/tool content (`MainWindow.cs:3425-3457`).
- Zellij now saves shell state on relevant control events including prompt submitted, recorded user message, session state, approval, and `ErrorRaised`, but that only preserves shell metadata (`MainWindow.cs:3219-3257`, `MainWindow.cs:3628-3734`).
- Current docs say stable resume restores the latest stable boundary, not arbitrary in-flight continuation, and that running/cancelling/tool snapshots restore from the last recoverable boundary with a notice (`docs/reference/control-contract.md:295-308`).
- Current transcript projection docs say terminal prompt-result rows must stay visible and are internal metadata-backed rows, not a new public message-part contract (`docs/reference/transcript-projection.md:23-32`).
- Existing tests cover terminal error display/unblock and generic reattach interruption, but not persistence of OCA-owned terminal rows across restart when Zellij exact-session recovery disables runtime autosave (`OpenCodeRuntimeSessionTests.cs:2131-2216`).
- Public upstream/OpenCode source review indicates Desktop likely relies on the sidecar/server SQLite store for transcript durability and uses platform storage for UI/app state. This is a useful pattern, but it does not prove every already-rendered token survives hard crash, and it does not persist OpenCodeAvalonia-owned synthetic terminal rows.
- Follow-up review blocker: Zellij panes restored exact session ids but did not set `OpenCodeControl.StorageRoot` or enabled `OpenCodeControl.PersistenceOptions`, so the runtime-owned synthetic terminal-row recovery path could not activate in the actual pane scenario.
- Minimal SampleHost implementation lane derives a SampleHost-owned runtime storage root from the configured shell-state directory, wires it into each pane control with persistence enabled and autosave disabled, and keeps `RestoreLatestAutosaveOnStart = false` for exact-session recovery.
- Runtime implementation lane persists sanitized OCA-owned terminal prompt rows to per-session `terminal-rows.json` when host persistence is enabled, reloads them on exact-session attach, and merges only rows for existing prompts that are not already closed by upstream terminal assistant output.
- Review-blocker fix removed the global `_classifyIdleUnfinishedLatestUserTurnAsInterrupted = false` clear after any restored terminal-row merge; `ApplyStatus(...)` now re-evaluates `HasUnfinishedLatestUserTurn()` after merge, and terminal-turn checks ignore runtime terminal rows whose `prompt_message_id` does not match the latest prompt.
- Follow-up review-blocker fix makes constrained interrupted-row append attempts report a `RequiredPromptMismatch` outcome; `ApplyStatus(...)` preserves `_classifyIdleUnfinishedLatestUserTurnAsInterrupted` only for that skip so a rejected/pre-accept active-run follow-up cannot consume the exact-session idle classifier for the still-unfinished original active prompt.

## Subagent Review Lanes

Read-only `investigate` lanes will review this plan and source through distinct lenses. The task tool does not expose an explicit model/reasoning selector; each prompt carries the requested `gpt-5.5`/`xhigh` intent and hard read-only boundary.

| Lane | Task/session id | Scope | Status | Material finding |
| --- | --- | --- | --- | --- |
| Runtime persistence boundaries | `session-id-0750` | SSE/live message, terminal row, snapshot/autosave, exact attach | Complete | First slice should restore exact-session, prompt-matched OCA terminal rows only; merge before idle unfinished-turn classification; upstream rows win; defer broader in-flight audit journaling. |
| Control/transcript UX contract | `session-id-0749` | Error/interrupted/empty protocol rendering and projection/copy/accessibility | Complete | Terminal rows can reuse existing metadata-backed `PromptError`/`PromptInterrupted`; `Response opened` is lowest-priority fallback; broader audit-only rows need distinct recovered/incomplete treatment. |
| SampleHost recovery boundary | `session-id-0748` | Zellij shell state, crash windows, pane exact-session semantics | Complete | Zellij shell-state saves identity/run-target only; per-pane runtime persistence wiring is useful but insufficient without runtime exact-session local-row merge; keep latest autosave disabled. |
| Upstream/OpenCode and ADE practice | `session-id-0747` | Upstream OpenCode Desktop/source and broader robust persistence patterns | Complete | Upstream SQLite store persists durable message/part state but not every bus delta; Desktop likely follows server-store transcript authority plus UI storage for shell/preferences; adopt stable resume plus separate audit/provenance pattern. |
| Validation and implementation sequencing | `session-id-0746` | Tests, proof quality, risk groups, live/manual blockers | Complete | Smallest valuable slice is exact-session synthetic terminal-row recovery; fake-server/source tests are enough for mechanics; provider/UI crash proof remains blocked/manual. |

## Synthesized Review Findings

- No human decision blocks the conservative first implementation slice.
- The first implementation slice should **not** implement broad in-flight transcript/tool journaling or any OCA-owned shadow transcript store. It should durably retain OCA-owned synthetic terminal prompt-result rows for exact-session recovery, because that directly addresses the user-visible missing error context with lower risk.
- Exact-session attach should remain exact-session-first. Do not import a full workspace/latest autosave when `ExistingSessionId` is set. Instead, after upstream refresh from the authoritative sidecar store, merge only same-session, prompt-matched, OCA-owned synthetic terminal rows from local persistence.
- Merge/dedupe must happen before generic idle unfinished-turn classification so a restored specific error suppresses the generic `Previous run did not finish.` row for that prompt.
- Upstream refreshed terminal assistant/error/final output wins over local terminal rows. Local rows fill gaps only when the referenced prompt exists and no upstream terminal output already completes that turn.
- If a persisted terminal row references a prompt missing from the refreshed transcript, skip it or keep it outside stable transcript as audit-only; do not fabricate the prompt or attach to a different turn.
- `Response opened. No visible Content.` remains a fallback for an otherwise empty settled assistant envelope. If same-turn terminal/error/interrupted/audit evidence exists, the terminal/audit context should take precedence so the empty protocol notice does not become the only visible history.
- Any future observed in-flight audit journal needs distinct recovered/incomplete provenance and rendering. It must not use normal active `Tool`, `Working`, or assistant-text semantics because that can imply actionable/live/authoritative state.

## Candidate Persistence Boundary Model

This is the current reviewed model for discussion and future implementation.

| Boundary | Examples | Durability target | Recovery behavior |
| --- | --- | --- | --- |
| Authoritative upstream durable | Upstream `/message` rows for user, assistant, tool parts, step finish, assistant error | Upstream sidecar session store only; refresh on exact attach | Trust after route validation; do not synthesize duplicates or mirror as an OCA transcript database. |
| OCA-owned synthetic terminal-row durable | Sanitized prompt-result error rows, generic interrupted rows, recovery notices that upstream cannot know about | Persist as a narrow runtime-owned row record when host enables persistence or sample passes pane storage/options | Restore as OCA-owned terminal/protocol rows only when still consistent with the same prompt/session. |
| OCA observed in-flight audit | Text/reasoning/tool updates already delivered to UI but not yet stable upstream/route reconciliation | Explicitly out of scope for Slice 1/2; later optional append-only crash-recovery journal only after a new user decision | Display as incomplete audit/recovery context if promoted later; do not replay as model context or claim final assistant output. |
| Unsafe pending action | Pending approvals/questions/tool invocations without live route confirmation | Persist stale metadata only if needed; never enable action from disk alone | Require live revalidation for actionable UI. |
| Host shell identity | Workspace/tab/pane/session bindings and run-target metadata | Zellij shell-state autosave, already sample-local | Continue exact attach first; do not attach unrelated latest autosave by default. |

## Refined Recommendation Direction

1. Keep stable snapshots conservative for automatic resume/model context.
2. First implementation slice: persist sanitized OCA-owned synthetic terminal prompt-result rows (`error` and `interrupted`) durably enough that exact-session restart does not lose the specific error and degrade to only `Previous run did not finish.`.
3. Exact-session attach should refresh the authoritative upstream transcript first, then merge only same-session, prompt-matched OCA-owned synthetic terminal rows from local persistence when no upstream terminal output already closes that prompt.
4. Keep Zellij's `RestoreLatestAutosaveOnStart = false`. If Zellij wires per-pane runtime persistence, use it for exact-session synthetic terminal-row recovery, not workspace-wide latest-autosave import or pane-owned transcript persistence.
5. Treat completed upstream tool/message rows as authoritative after refresh. Defer locally observed tool/text audit persistence to a second decision/slice with explicit `observed/incomplete` provenance.
6. Use atomic writes, fingerprint/debounce where needed, bounded retention, and existing redaction/no-secret rules; never persist raw sidecar auth, endpoints, credentials, or unsafe diagnostic payloads.

## Proposed Implementation Slices

### Slice 1: Synthetic terminal-row recovery for exact-session attach

- Add a runtime-owned persistence record for OCA-owned synthetic terminal prompt-result rows, scoped by workspace/storage root, session id, prompt message id, terminal kind, deterministic row id, sanitized text, created time, and schema version.
- Write/update that record when `TryAppendRuntimeTerminalPromptMessage(...)` successfully appends an error or interrupted row and host-enabled persistence/storage is available.
- On `ExistingSessionId` attach, after upstream transcript refresh and before idle unfinished-turn interruption classification, load only records for the exact session id and merge rows that pass validation.
- Validation/merge rules:
  - exact session id matches;
  - referenced prompt id exists in refreshed transcript;
  - row id is not already present;
  - no upstream terminal assistant/error/final output already completes the prompt;
  - sanitized row text and metadata pass snapshot-owned safety checks;
  - corrupt/unknown schema/unsafe rows are skipped fail-closed.
- A restored specific error row suppresses generic interrupted classification for that prompt.
- Keep this internal/runtime-owned and limited to synthetic terminal rows; no public message-part/API expansion and no normal transcript/tool/assistant-output persistence by default.

### Slice 2: Conditional Zellij wiring for exact-session synthetic terminal-row recovery

- When shell-state persistence is enabled, set a SampleHost-owned `StorageRoot` and enabled autosave/persistence options on each pane control.
- Preserve existing `ExistingSessionId` and `RestoreLatestAutosaveOnStart = false` behavior.
- Keep SampleHost responsible only for storage-root policy and exact pane/session identity; runtime/control own synthetic terminal-row recovery and rendering.
- Do not add pane-owned transcript persistence to Zellij/SampleHost.

### Slice 3: Optional observed in-flight audit journal

- Explicitly out of scope for Slice 1/2. Only promote after Slice 1 proves useful and the user accepts broader privacy/retention implications.
- Persist audit-only observed text/tool/reasoning facts with provenance (`observed`, `incomplete`, `reconciled`, `stale`) and never replay them as model context or actionable tool/approval state.
- Add distinct compact recovered/incomplete rendering instead of reusing live `Working`/normal `Tool` rows.

## Human Decisions

None for Slice 1 or Slice 2 under the conservative defaults above.

Human decisions are needed only if implementation expands to default-on observed in-flight audit journaling, destructive retention cleanup, public host APIs/options, pane-owned transcript persistence, provider/account live proof claims, or automatic sidecar restart/reattach behavior.

## Steering Integration Addendum

Current `dev` added active-run prompt follow-up/steering and queued follow-up UI after this task branch was cut. A 2026-05-28 max-confidence review compared current `dev` (`81d2fc6`) against this task branch (`90a11c3`) and found the persistence boundary remains correct with one required integration fix.

### Decision

- Keep upstream/OpenCode as the authoritative store for real active-run follow-up prompts, tool calls, assistant output, and transcript facts.
- Keep queued follow-up UI, composer draft/follow-up mode, local steering state, tool-call follow-up adornments, streamed tokens, and tool history non-durable in OCA local persistence.
- Keep the runtime terminal-row store limited to OCA-owned synthetic prompt terminal rows.
- Before integrating this branch with current `dev`, change active-run follow-up POST/HTTP failure handling so a rejected or pre-accept follow-up does **not** create or persist a synthetic terminal error row against the previous active prompt.
- Only create/persist a synthetic terminal row for an active-run follow-up when that follow-up prompt is confirmed present/accepted and is the prompt being closed.

### Why

Current `dev` active-run follow-up submission creates an optimistic follow-up user message, posts `/prompt_async`, and on POST failure rolls back the optimistic message before calling command failure recovery. The existing terminal prompt failure path finds the latest remaining assistant-reply-expected user prompt. After rollback, that can be the previous active prompt rather than the rejected follow-up. If the terminal-row persistence slice is merged unchanged, this false attachment can become durable.

### Implementation Handoff For Steering Compatibility

- Merge/rebase the persistence work onto current `dev` while preserving current active-run steering code and docs; do not take the older task-branch submit/control/docs shape wholesale.
- In active-run follow-up POST failure before upstream acceptance, surface the submission error through normal error state/refresh behavior and preserve current draft semantics; do not append a terminal prompt-result row to the previous active prompt.
- If a follow-up is accepted/present and later receives prompt-scoped terminal failure evidence, use the accepted follow-up prompt id for synthetic terminal-row creation/persistence.
- Keep prompt-id-aware terminal checks from this branch, especially latest-prompt-only generic interruption suppression.
- Leave SampleHost changes limited to pane `StorageRoot`/`PersistenceOptions` wiring with `AutosaveEnabled = false` and `RestoreLatestAutosaveOnStart = false`.

### Additional Steering Acceptance Criteria

- Rejected/pre-accept active-run follow-up POST failure does not create an in-memory synthetic terminal row against the previous active prompt and writes no terminal-row file for that false prompt closure.
- Accepted active-run follow-up terminal failure, if represented locally, creates/persists a row scoped to the accepted follow-up prompt id, not the original active prompt.
- Exact-session reattach with an unfinished follow-up classifies the latest follow-up prompt, not the earlier active/tool-call prompt.
- Control projection recomputes queued adornment from restored transcript/state and clears queued styling when a terminal row closes that prompt.
- Docs state queued/follow-up UI state is recomputed and not persisted in `StorageRoot`, snapshots, terminal-row files, or SampleHost shell state.

### Additional Steering Validation

- Focused runtime test for rejected/pre-accept active-run follow-up POST failure with persistence enabled: no terminal row in memory and no terminal-row file for the prior prompt.
- Focused runtime test for accepted follow-up terminal-row persistence/restore with metadata scoped to the follow-up prompt id.
- Focused runtime exact-session reattach test for unfinished follow-up classification.
- Focused control projection test for queued follow-up followed by runtime terminal error/interrupted row.
- Preserve existing steering tests and existing terminal-row persistence tests.
- After implementation: `dotnet build OpenCodeAvalonia.sln`, focused tests, `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`, `Risk=RuntimePolling`, `Risk=TranscriptRendering`, docs checks, and `Risk=RuntimeSidecar` only if route/sidecar behavior is changed or claimed.

### Human Decisions

None for the conservative steering compatibility fix.

Human decisions are needed only to persist rejected follow-up audit rows, queued UI/state, drafts, a local follow-up queue, broad observed in-flight audit journaling, destructive retention cleanup, public API changes, provider/live proof claims, or automatic sidecar restart/reattach behavior.

## Gaps, Concerns, And Blockers

- Need exact on-disk shape and storage path naming for synthetic terminal-row records during implementation.
- Need careful merge ordering so restored terminal rows land before generic reattach interruption and before projection/capability recalculation creates visible duplicates. Current implementation does this, with focused regression coverage added for older-row versus latest-prompt classification.
- Need keep broader observed in-flight audit journaling and any OCA shadow transcript database explicitly out of the first implementation unless the user promotes a separate later design.
- Provider/live payload proof is unavailable in this pass; generic fake-server/source tests can validate mechanics but not exact provider-specific behavior.
- Manual UI crash/kill smoke is blocked unless the user explicitly authorizes the Windows/Zellij launch and scenario.

## Acceptance Criteria For Future Implementation

- A prompt-result error visible before shutdown is still visible after exact-session restart, with sanitized specific text, not only generic interruption.
- A restored exact session ending in an unfinished user prompt remains unblocked and shows appropriate terminal context.
- A persisted specific terminal error suppresses the generic `Previous run did not finish.` row for the same prompt.
- A local terminal row is ignored when upstream already supplies a terminal assistant/error/final output for the same prompt.
- Local terminal rows from another session/workspace or missing referenced prompt are ignored fail-closed.
- Completed upstream tool/message rows still restore from upstream route facts; OCA does not persist or mirror them as a shadow transcript database.
- Local audit-only rows are not part of Slice 1/2; if later promoted, they are clearly marked incomplete if upstream lacks them.
- Stable resume remains conservative and does not replay observed/incomplete audit rows as clean model context.
- Zellij pane/session identity recovery remains exact-session-first and never attaches another pane/session autosave by accident.
- Zellij/SampleHost does not gain pane-owned transcript persistence; any touch is limited to passing existing storage/options needed for runtime/control-owned synthetic terminal-row recovery.
- Persistence files use atomic writes, bounded retention, and redaction/no-secret guarantees.
- Docs/tests reflect the distinction between stable snapshots, terminal local rows, and audit-only observed in-flight rows.

## Validation Strategy For Future Implementation

- Focused runtime fake-server tests for synthetic terminal error row persistence/reload/merge after exact attach with `RestoreLatestAutosaveOnStart = false`.
- Focused runtime tests proving same-session/prompt match, cross-session ignore, upstream-terminal-output suppression, missing-prompt skip, interrupted-row dedupe, corruption/unsafe-data skip, credential-sentinel redaction, and latest-prompt-only generic interruption suppression.
- Control projection/rendering tests for restored terminal rows, duplicate suppression, `Response opened` suppression where terminal context exists, copy/accessibility behavior, and work-boundary/compaction interactions. Add audit rendering tests only if Slice 3 is promoted.
- Zellij SampleHost tests only if runtime/control cannot pass required storage/options without sample wiring; prove exact-session per-pane synthetic terminal-row recovery without enabling ambiguous latest-autosave restore or pane-owned transcript persistence, while existing exact binding recovery still passes.
- Docs-only validation for planning/docs changes: `git diff --check` and conflict-marker scan.
- Code implementation validation: focused tests first, then `dotnet build OpenCodeAvalonia.sln`, `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`, and matching slow risk groups such as `Risk=RuntimePolling`, `Risk=TranscriptRendering`, and `Risk=RuntimeSidecar` if sidecar/live behavior changes.
- Manual/operator Windows/Zellij crash smoke remains separate and not run by default.

## Manual Blocker And Bypass Ledger

| Item | Status | Needed to close | Current handling |
| --- | --- | --- | --- |
| Provider/account live repro | Not available | Real provider account/model scenario and explicit operator authorization | Use source/fake-server proof for generic plan; do not claim provider-specific payload proof. |
| Windows/Zellij manual crash smoke | Not run | Explicit authorization for GUI launch and crash/restart scenario | Record as manual validation outside this automated proof; do not claim GUI crash/restart proof. |
| Upstream submodule local source | Not initialized in task worktree | Submodule init would mutate state | Use read-only web/source references instead; do not initialize submodule for this planning pass. |
| Product scope decision | Not needed yet | Required only if broad in-flight audit journaling/default retention/public API changes are promoted | Conservative default starts with synthetic terminal-row recovery and exact-session-safe merge. |
| Upstream/OpenCode source parity | Partial/read-only | Repo-selected custom fork/source proof during implementation if making stronger current-RID sidecar claims | Public upstream source supports the pattern but is not artifact proof for provider/live behavior. |
| Steering compatibility | Implemented and validated | Separate handoff commit | Current lane merged `origin/dev` cleanly and changed active-run follow-up POST failure recovery so a pre-accept rejected follow-up cannot durably close the previous prompt; focused tests, build, fast suite, and matching risk groups passed after transient parallel file-lock/headless reruns. |
| Follow-up idle-interruption classifier preservation | Implemented and validated | Separate handoff commit by coordinator | Current lane preserved the exact-session classifier on required-prompt mismatch skips and proved a later idle refresh still classifies the original unfinished prompt after rejected follow-up POST failure. |

## Flat Done Ledger

- [x] status: done | owner: @build | scope: workflow | deliverable: read repo instructions and loaded `worktree-flow` plus planning review skill | verification: current session tool output | blocker: none
- [x] status: done | owner: @build | scope: workflow | deliverable: exclusive task worktree from `origin/dev` | verification: `git rev-parse --show-toplevel && git branch --show-current && git status --short` in `/home/operator/source/repos/worktrees/OpenCodeAvalonia-persistence-boundaries-plan` | blocker: none
- [x] status: done | owner: @build | scope: source investigation | deliverable: initial runtime/control/SampleHost persistence evidence captured | verification: evidence section references | blocker: none
- [x] status: done | owner: @build | scope: plan artifact | deliverable: initial durable investigation plan | verification: this file | blocker: none
- [x] status: done | owner: investigate lane | scope: runtime persistence boundaries | deliverable: read-only report | verification: task/session `session-id-0750` | blocker: none
- [x] status: done | owner: investigate lane | scope: control/transcript UX contract | deliverable: read-only report | verification: task/session `session-id-0749` | blocker: none
- [x] status: done | owner: investigate lane | scope: SampleHost recovery boundary | deliverable: read-only report | verification: task/session `session-id-0748` | blocker: none
- [x] status: done | owner: investigate lane | scope: upstream/OpenCode and ADE practice | deliverable: read-only report | verification: task/session `session-id-0747` | blocker: none
- [x] status: done | owner: investigate lane | scope: validation and implementation sequencing | deliverable: read-only report | verification: task/session `session-id-0746` | blocker: none
- [x] status: done | owner: @build | scope: synthesis | deliverable: refined concise plan and human-decision status | verification: updated plan sections | blocker: none
- [x] status: done | owner: @build | scope: docs validation | deliverable: docs-only checks for plan/index edits | verification: `git diff --check`, edited-plan conflict-marker scan, and targeted stale-wording scans for sample-host/sidecar/worktree terms | blocker: none
- [x] status: done | owner: @build | scope: plan artifact | deliverable: user clarification folded in: no OCA shadow transcript database; Slice 1 narrowed to synthetic terminal-row recovery; SampleHost involvement conditional/minimal | verification: updated ownership guardrails, implementation slices, acceptance criteria, and validation strategy | blocker: none
- [x] status: done | owner: @build | scope: docs validation | deliverable: docs-only checks for no-shadow-transcript guardrail update | verification: `git diff --check`, `git diff --name-only --diff-filter=U`, and targeted stale wording/conflict-marker scan | blocker: none
- [x] status: done | owner: review lane | scope: SampleHost recovery blocker | deliverable: blocker identified: Zellij pane controls lacked `StorageRoot` and enabled `PersistenceOptions`, preventing runtime synthetic terminal-row recovery in exact-session pane restore | verification: review evidence against `OpenCodeControl.StartAsync`, `ZellijSamplePane`, and `MainWindow` wiring | blocker: none
- [x] status: done | owner: @implementation lane | scope: SampleHost config wiring | deliverable: per-pane controls receive SampleHost-owned runtime storage root plus enabled persistence with autosave disabled; exact-session `RestoreLatestAutosaveOnStart = false` preserved | verification: source diff in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` and focused SampleHost test added | blocker: none
- [x] status: done | owner: @implementation lane | scope: validation | deliverable: focused SampleHost test/build validation for minimal Zellij pane persistence wiring | verification: passed `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter FullyQualifiedName~ShellStateRecoveryConfiguresPaneRuntimePersistenceWithoutLatestAutosaveRestore` | blocker: none
- [x] status: done | owner: @implementation lane | scope: runtime terminal-row persistence | deliverable: exact-session synthetic terminal prompt error/interrupted rows persist and merge after upstream refresh without broad transcript/tool journaling | verification: source diff in `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs` and `OpenCodeRuntimeSession.Snapshots.cs`; focused runtime tests added | blocker: none
- [x] status: done | owner: @implementation lane | scope: review blocker fix | deliverable: restored terminal-row merge no longer globally disables idle unfinished latest-turn classification | verification: source diff in `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`; focused regression test added for older restored terminal row plus unfinished latest prompt | blocker: none
- [x] status: done | owner: @implementation lane | scope: validation | deliverable: focused runtime validation for terminal-row recovery and review-blocker regression | verification: passed `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter FullyQualifiedName~ExactSessionRestore`; first run failed on the new regression test before prompt-aware terminal-turn classification was added | blocker: none
- [x] status: done | owner: @build | scope: handoff | deliverable: local task-branch commit for the implementation | verification: commit `5d73125e29fb5e7086b6275a0bfe5e4513fd1fad` (`Persist synthetic terminal rows`) | blocker: none
- [x] status: done | owner: investigate lane | scope: steering/runtime max-confidence review | deliverable: read-only report | verification: task/session `session-id-0733` | blocker: none
- [x] status: done | owner: investigate lane | scope: steering state-boundary/privacy review | deliverable: read-only report | verification: task/session `session-id-0732` | blocker: none
- [x] status: done | owner: investigate lane | scope: steering UI/SampleHost review | deliverable: read-only report | verification: task/session `session-id-0731` | blocker: none
- [x] status: done | owner: investigate lane | scope: steering tests/docs validation-plan review | deliverable: read-only report | verification: task/session `session-id-0730` | blocker: none
- [x] status: done | owner: @build | scope: steering synthesis | deliverable: max-confidence addendum for active-run follow-up compatibility | verification: Steering Integration Addendum in this plan | blocker: none
- [x] status: done | owner: @implementation lane | scope: steering integration | deliverable: current `origin/dev` merged into task branch without conflicts while preserving active-run steering/control/docs/test changes | verification: `git fetch origin dev && git merge --no-edit origin/dev` completed with `Merge made by the 'ort' strategy.` | blocker: none
- [x] status: done | owner: @implementation lane | scope: steering compatibility implementation | deliverable: active-run follow-up POST failure targets terminal recovery at the submitted follow-up id so pre-accept rollback cannot create/persist a terminal row against the previous prompt; accepted/present follow-up terminal failures stay prompt-id scoped | verification: source diff in `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs` and `OpenCodeRuntimeSession.Transport.cs`; focused runtime tests added | blocker: none
- [x] status: done | owner: @implementation lane | scope: control/docs compatibility | deliverable: queued follow-up adornment recompute/terminal-row close coverage and docs clarifying queued/follow-up state is not persisted | verification: source diff in `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptProjection.cs`, `docs/reference/control-contract.md`, `docs/reference/transcript-projection.md`, and `docs/architecture/current-state.md` | blocker: none
- [x] status: done | owner: @implementation lane | scope: validation | deliverable: focused runtime/control tests, solution build, fast suite, and matching risk groups | verification: passed focused runtime test filter for active-run follow-up rejection/accepted terminal/exact-session latest follow-up; passed focused control projection test; first `dotnet build OpenCodeAvalonia.sln` failed on a parallel DebugHost PDB file lock then passed with `-m:1`; first fast suite hit a parallel Zellij headless dispatcher failure then exact rerun and `dotnet test OpenCodeAvalonia.sln -m:1 --filter "Speed!=Slow"` passed; passed `Risk=RuntimePolling` and `Risk=TranscriptRendering` | blocker: none
- [x] status: done | owner: @implementation lane | scope: review blocker fix | deliverable: constrained `ApplyStatus(...)` interrupted-row mismatch no longer consumes exact-session idle-interruption classification; rejected active-run follow-up POST still creates no row/file, and later idle refresh classifies the original unfinished prompt | verification: passed focused runtime filter for rejected follow-up, accepted follow-up terminal scoping, exact-session latest follow-up classification, and older-row/latest-prompt interruption regression; passed `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`; first `Risk=RuntimePolling` run failed `ActiveRunsSettleAfterPollingTakesOver` on timeout, exact rerun passed, full `Risk=RuntimePolling` rerun passed | blocker: none
