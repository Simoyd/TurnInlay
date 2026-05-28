# Runtime Persistence Boundary Investigation Plan

Date: 2026-05-28
Status: review synthesis and docs-only validation complete; ready for user discussion before implementation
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
- Keep this as planning/investigation only until the user gives a separate implementation prompt.

## Out Of Scope For This Investigation Pass

- No product/source implementation yet.
- No GUI launch/manual smoke without explicit authorization.
- No provider-account live repro or credential-dependent validation.
- No broad public API expansion unless investigation proves it is required.
- No automatic sidecar restart/reattach policy change in this plan unless explicitly promoted later.

## Current Working Diagnosis

1. Runtime-owned terminal prompt-result messages are local synthetic transcript facts, not upstream OpenCode session rows.
2. Zellij SampleHost exact-session recovery persists pane/session identity, but currently starts panes with `ExistingSessionId` and `RestoreLatestAutosaveOnStart = false`; it does not enable control/runtime snapshot persistence for those controls.
3. On restart, the runtime reattaches to the upstream session and refreshes upstream messages. If the specific terminal error was only an OpenCodeAvalonia synthetic row, it is lost. The reattach safety path can then classify a tail user prompt as interrupted and append generic `Previous run did not finish.`.
4. The existing stable snapshot policy intentionally captures only `Ready` and safely restorable `WaitingForApproval` boundaries. That avoids corrupt in-flight resume, but it can be too conservative for operator audit/history when already-seen text, terminal errors, or tool states were streamed and may correspond to real side effects.
5. Upstream OpenCode persists message/part rows incrementally enough to make the sidecar store the primary transcript authority after exact-session attach: user messages, tool pending/running/completed/error states, assistant errors, step starts/finishes, text/reasoning part finalization, and cleanup-interrupted tools are written through `session.updateMessage/updatePart` and stored in `message`/`part` tables. Important correction from review: upstream `updatePartDelta` is bus/sync-only in the reviewed public source, so not every token/delta is independently SQLite-durable before a later `updatePart`/cleanup. OpenCodeAvalonia should therefore trust upstream-persisted rows after refresh, but separately persist OCA-owned terminal rows and treat any broader locally observed streaming/tool facts as audit-only unless upstream confirms them.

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

## Subagent Review Lanes

Read-only `investigate` lanes will review this plan and source through distinct lenses. The task tool does not expose an explicit model/reasoning selector; each prompt carries the requested `gpt-5.5`/`xhigh` intent and hard read-only boundary.

| Lane | Task/session id | Scope | Status | Material finding |
| --- | --- | --- | --- | --- |
| Runtime persistence boundaries | `session-id-0750` | SSE/live message, terminal row, snapshot/autosave, exact attach | Complete | First slice should restore exact-session, prompt-matched OCA terminal rows only; merge before idle unfinished-turn classification; upstream rows win; defer broader in-flight audit journaling. |
| Control/transcript UX contract | `session-id-0749` | Error/interrupted/empty protocol rendering and projection/copy/accessibility | Complete | Terminal rows can reuse existing metadata-backed `PromptError`/`PromptInterrupted`; `Response opened` is lowest-priority fallback; broader audit-only rows need distinct recovered/incomplete treatment. |
| SampleHost recovery boundary | `session-id-0748` | Zellij shell state, crash windows, pane exact-session semantics | Complete | Zellij shell-state saves identity/run-target only; per-pane runtime persistence wiring is useful but insufficient without runtime exact-session local-row merge; keep latest autosave disabled. |
| Upstream/OpenCode and ADE practice | `session-id-0747` | Upstream OpenCode Desktop/source and broader robust persistence patterns | Complete | Upstream SQLite store persists durable message/part state but not every bus delta; Desktop likely follows server-store transcript authority plus UI storage for shell/preferences; adopt stable resume plus separate audit/provenance pattern. |
| Validation and implementation sequencing | `session-id-0746` | Tests, proof quality, risk groups, live/manual blockers | Complete | Smallest valuable slice is exact-session terminal-local durability; fake-server/source tests are enough for mechanics; provider/UI crash proof remains blocked/manual. |

## Synthesized Review Findings

- No human decision blocks the conservative first implementation slice.
- The first implementation slice should **not** implement broad in-flight transcript/tool journaling. It should durably retain OCA-owned terminal prompt-result rows for exact-session recovery, because that directly addresses the user-visible missing error context with lower risk.
- Exact-session attach should remain exact-session-first. Do not import a full workspace/latest autosave when `ExistingSessionId` is set. Instead, after upstream refresh, merge only same-session, prompt-matched, OCA-owned terminal rows from local persistence.
- Merge/dedupe must happen before generic idle unfinished-turn classification so a restored specific error suppresses the generic `Previous run did not finish.` row for that prompt.
- Upstream refreshed terminal assistant/error/final output wins over local terminal rows. Local rows fill gaps only when the referenced prompt exists and no upstream terminal output already completes that turn.
- If a persisted terminal row references a prompt missing from the refreshed transcript, skip it or keep it outside stable transcript as audit-only; do not fabricate the prompt or attach to a different turn.
- `Response opened. No visible Content.` remains a fallback for an otherwise empty settled assistant envelope. If same-turn terminal/error/interrupted/audit evidence exists, the terminal/audit context should take precedence so the empty protocol notice does not become the only visible history.
- Any future observed in-flight audit journal needs distinct recovered/incomplete provenance and rendering. It must not use normal active `Tool`, `Working`, or assistant-text semantics because that can imply actionable/live/authoritative state.

## Candidate Persistence Boundary Model

This is the current reviewed model for discussion and future implementation.

| Boundary | Examples | Durability target | Recovery behavior |
| --- | --- | --- | --- |
| Authoritative upstream durable | Upstream `/message` rows for user, assistant, tool parts, step finish, assistant error | Prefer upstream session store; refresh on exact attach | Trust after route validation; do not synthesize duplicates. |
| OCA terminal local durable | Sanitized prompt-result error rows, generic interrupted rows, recovery notices | Persist in runtime-owned snapshot/journal when host enables persistence or sample chooses per-pane persistence | Restore as OCA-owned terminal/protocol rows only when still consistent with the same prompt/session. |
| OCA observed in-flight audit | Text/reasoning/tool updates already delivered to UI but not yet stable upstream/route reconciliation | Later optional append-only crash-recovery journal with clear `observed/incomplete` status, not part of first slice | Display as incomplete audit/recovery context; do not replay as model context or claim final assistant output. |
| Unsafe pending action | Pending approvals/questions/tool invocations without live route confirmation | Persist stale metadata only if needed; never enable action from disk alone | Require live revalidation for actionable UI. |
| Host shell identity | Workspace/tab/pane/session bindings and run-target metadata | Zellij shell-state autosave, already sample-local | Continue exact attach first; do not attach unrelated latest autosave by default. |

## Refined Recommendation Direction

1. Keep stable snapshots conservative for automatic resume/model context.
2. First implementation slice: persist sanitized OCA terminal prompt-result rows (`error` and `interrupted`) durably enough that exact-session restart does not lose the specific error and degrade to only `Previous run did not finish.`.
3. Exact-session attach should refresh upstream transcript first, then merge only same-session, prompt-matched OCA terminal rows from local persistence when no upstream terminal output already closes that prompt.
4. Keep Zellij's `RestoreLatestAutosaveOnStart = false`. If Zellij wires per-pane runtime persistence, use it for exact-session local-row recovery, not workspace-wide latest-autosave import.
5. Treat completed upstream tool/message rows as authoritative after refresh. Defer locally observed tool/text audit persistence to a second decision/slice with explicit `observed/incomplete` provenance.
6. Use atomic writes, fingerprint/debounce where needed, bounded retention, and existing redaction/no-secret rules; never persist raw sidecar auth, endpoints, credentials, or unsafe diagnostic payloads.

## Proposed Implementation Slices

### Slice 1: Exact-session terminal-local durability

- Add a runtime-owned persistence record for OCA terminal prompt-result rows, scoped by workspace/storage root, session id, prompt message id, terminal kind, deterministic row id, sanitized text, created time, and schema version.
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
- Keep this internal/runtime-owned; no public message-part/API expansion by default.

### Slice 2: Zellij wiring for exact-session local terminal persistence

- When shell-state persistence is enabled, set a SampleHost-owned `StorageRoot` and enabled autosave/persistence options on each pane control.
- Preserve existing `ExistingSessionId` and `RestoreLatestAutosaveOnStart = false` behavior.
- Keep SampleHost responsible only for storage-root policy and exact pane/session identity; runtime/control own transcript terminal-row recovery and rendering.

### Slice 3: Optional observed in-flight audit journal

- Only promote after Slice 1 proves useful and the user accepts broader privacy/retention implications.
- Persist audit-only observed text/tool/reasoning facts with provenance (`observed`, `incomplete`, `reconciled`, `stale`) and never replay them as model context or actionable tool/approval state.
- Add distinct compact recovered/incomplete rendering instead of reusing live `Working`/normal `Tool` rows.

## Human Decisions

None for Slice 1 or Slice 2 under the conservative defaults above.

Human decisions are needed only if implementation expands to default-on observed in-flight audit journaling, destructive retention cleanup, public host APIs/options, provider/account live proof claims, or automatic sidecar restart/reattach behavior.

## Gaps, Concerns, And Blockers

- Need exact on-disk shape and storage path naming for terminal-local records during implementation.
- Need careful merge ordering so restored terminal rows land before generic reattach interruption and before projection/capability recalculation creates visible duplicates.
- Need keep broader observed in-flight audit journaling explicitly out of the first implementation unless the user promotes it.
- Provider/live payload proof is unavailable in this pass; generic fake-server/source tests can validate mechanics but not exact provider-specific behavior.
- Manual UI crash/kill smoke is blocked unless the user explicitly authorizes the Windows/Zellij launch and scenario.

## Acceptance Criteria For Future Implementation

- A prompt-result error visible before shutdown is still visible after exact-session restart, with sanitized specific text, not only generic interruption.
- A restored exact session ending in an unfinished user prompt remains unblocked and shows appropriate terminal context.
- A persisted specific terminal error suppresses the generic `Previous run did not finish.` row for the same prompt.
- A local terminal row is ignored when upstream already supplies a terminal assistant/error/final output for the same prompt.
- Local terminal rows from another session/workspace or missing referenced prompt are ignored fail-closed.
- Completed upstream tool/message rows still restore from upstream route facts; local audit-only rows are clearly marked incomplete if upstream lacks them.
- Stable resume remains conservative and does not replay observed/incomplete audit rows as clean model context.
- Zellij pane/session identity recovery remains exact-session-first and never attaches another pane/session autosave by accident.
- Persistence files use atomic writes, bounded retention, and redaction/no-secret guarantees.
- Docs/tests reflect the distinction between stable snapshots, terminal local rows, and audit-only observed in-flight rows.

## Validation Strategy For Future Implementation

- Focused runtime fake-server tests for terminal error row persistence/reload/merge after exact attach with `RestoreLatestAutosaveOnStart = false`.
- Focused runtime tests proving same-session/prompt match, cross-session ignore, upstream-terminal-output suppression, missing-prompt skip, interrupted-row dedupe, corruption/unsafe-data skip, and credential-sentinel redaction.
- Control projection/rendering tests for restored terminal rows, duplicate suppression, `Response opened` suppression where terminal context exists, copy/accessibility behavior, and work-boundary/compaction interactions. Add audit rendering tests only if Slice 3 is promoted.
- Zellij SampleHost tests for exact-session per-pane persistence wiring without enabling ambiguous latest-autosave restore, while existing exact binding recovery still passes.
- Docs-only validation for planning/docs changes: `git diff --check` and conflict-marker scan.
- Code implementation validation: focused tests first, then `dotnet build OpenCodeAvalonia.sln`, `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`, and matching slow risk groups such as `Risk=RuntimePolling`, `Risk=TranscriptRendering`, and `Risk=RuntimeSidecar` if sidecar/live behavior changes.
- Manual/operator Windows/Zellij crash smoke remains separate and not run by default.

## Manual Blocker And Bypass Ledger

| Item | Status | Needed to close | Current handling |
| --- | --- | --- | --- |
| Provider/account live repro | Not available | Real provider account/model scenario and explicit operator authorization | Use source/fake-server proof for generic plan; do not claim provider-specific payload proof. |
| Windows/Zellij manual crash smoke | Not run | Explicit authorization for GUI launch and crash/restart scenario | Record as manual validation for future implementation, not this investigation proof. |
| Upstream submodule local source | Not initialized in task worktree | Submodule init would mutate state | Use read-only web/source references instead; do not initialize submodule for this planning pass. |
| Product scope decision | Not needed yet | Required only if broad in-flight audit journaling/default retention/public API changes are promoted | Conservative default starts with terminal local row durability and exact-session-safe merge. |
| Upstream/OpenCode source parity | Partial/read-only | Repo-selected custom fork/source proof during implementation if making stronger current-RID sidecar claims | Public upstream source supports the pattern but is not artifact proof for provider/live behavior. |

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
- [ ] status: pending | owner: @build | scope: handoff | deliverable: local task-branch commit for the plan | verification: final response commit hash after commit | blocker: pending final diff review
