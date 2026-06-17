# Zellij SampleHost Prompt Draft Persistence Plan

## Status

- Phase: implemented in task branch `ai/zellij-prompt-draft-impl`
- Last updated: 2026-06-16
- Current confidence: high after five read-only max-confidence review lanes
- Next action: coordinator review/merge after task-branch handoff

## Goal

Persist unsent Zellij SampleHost prompt-editor text by default so a crash does not lose all current drafting, while avoiding disk writes on every keystroke.

The user-selected default is **default-on** under the existing SampleHost shell-state feature. Users who do not want this persistence should use the existing shell-state opt-out path rather than a new feature flag unless implementation uncovers a concrete need.

## Scope

- Sample-local Zellij SampleHost shell-state persistence only.
- Per-pane plain text draft persistence for ordinary interactive/source panes.
- Periodic save trigger based on idle time plus a maximum unsaved age.
- Restore persisted draft text into the pane's `OpenCodeControl` editor.
- Prompt submission/reset/removal paths clear stale persisted drafts without losing newer unsent text.
- Docs and tests proving the changed shell-state privacy/behavior.

## Out Of Scope

- No new reusable `src/` runtime or control persistence API unless implementation proves the existing public draft methods are insufficient.
- No prompt attachments, prompt history, caret/selection, transcript/tool/assistant output, streamed tokens, queued/follow-up UI state, runtime snapshots, terminal-row files, or `StorageRoot` draft persistence.
- No new visible UI affordance.
- No separate draft file/store unless the existing shell-state path proves unusable.

## Authority Inputs

- User decision on 2026-06-15: prompt draft persistence should be default-on.
- `AGENTS.md`: Zellij SampleHost is sample/proof path; reusable product boundary remains under `src/`.
- `plans/README.md`: dated plans for nontrivial planning, flat done ledger, and manual blocker/bypass ledger.
- Current code evidence:
  - `OpenCodeControl.GetDraftText()` / `SetDraftText()` exist at `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:1048-1056`.
  - `ZellijSampleShellPaneState` currently has no draft field at `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleShellState.cs:73-102`.
  - Zellij shell-state export is in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:8692-8743`.
  - Zellij shell-state restore is in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:8548-8649`.
  - Shell-state dirty/save loop is in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:8950-9129`.
  - Atomic temp-file write is in `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleShellStateStore.cs:93-129`.
  - `PromptSubmitted` handling is currently session-identity gated at `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:8186-8196`.
  - Composer submission preserves newer text typed while a submission is pending at `src/OpenCodeAvalonia.Controls/OpenCodeControl.Composer.cs:41-82`.
  - Startup/reset paths can clear composer text, including `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:5506-5515` and `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs:58-91`.
- Current docs that will become stale:
  - `docs/architecture/current-state.md:140`.
  - `docs/reference/control-contract.md:338`.
  - `samples/OpenCodeAvalonia.ZellijSampleHost/README.md:26-31`.

## Max-Confidence Review Lanes

- Lane count: 5 read-only `investigate` lanes.
- Lane scopes and task/session identifiers:
  - Product/user outcome, sample boundary, default-on privacy: `session-id-0355`.
  - Architecture/contracts/integration fit: `session-id-0354`.
  - Timing/lifecycle/concurrency/failure modes: `session-id-0353`.
  - Validation/tests/docs proof: `session-id-0352`.
  - Implementation sequencing/hidden coupling: `session-id-0351`.
- Synthesis: all lanes agreed on sample-local implementation, default-on under existing shell-state enablement, optional pane field, no schema bump, text-only persistence, idle plus max-age scheduling, submit-clear race protection, restore-after-reset sequencing, close-time live capture, and docs/tests updates. No lane found a human-needed decision after the user's default-on choice.

## Current Plan

1. Extend shell state with an optional per-pane draft field.
   - Add a nullable/init `PromptDraftText`-style field to `ZellijSampleShellPaneState`.
   - Do not bump `ZellijSampleShellState.CurrentSchemaVersion`; update the manual parser to treat missing, malformed, or non-string draft values as absent rather than incompatible state.
   - Preserve exact draft text, including leading/trailing whitespace and newlines. Normalize only the empty string to absent if useful.
2. Add sample-local draft tracking.
   - Track per-pane last observed draft, first unsaved change time, last change time, and last persisted/snapshotted draft value.
   - Use one UI-thread scheduler, preferably `DispatcherTimer`, over all relevant panes rather than one timer per control.
   - Poll hidden/stacked panes too; do not restrict to mounted/visible controls.
   - Exclude transient all-active subagent slots and non-interactive/monitor panes from persistence.
3. Use idle plus max-age triggering.
   - Poll cadence: approximately 1-2 seconds.
   - Idle threshold: approximately 2 seconds after the draft stops changing.
   - Max unsaved age: approximately 12 seconds from the first unsaved edit; do not reset this clock on every poll.
   - When one or more pane drafts become due, batch the update and call existing `MarkShellStateDirty("prompt draft changed", ShellStateSaveUrgency.Immediate)` once.
   - Do not call `MarkShellStateDirty` on every text change or every poll.
4. Reuse existing shell-state storage.
   - Let the current shell-state lock, dirty loop, coalescing, fingerprint check, retry behavior, close drain, and atomic temp-file save own persistence.
   - `ExportShellState()` should capture current live `GetDraftText()` values for due saves, close-time flushes, and unrelated shell-state saves. This may opportunistically include the latest draft during another legitimate shell-state write, but draft edits themselves must not drive per-keystroke writes.
   - Before close-time/final save and before any configured-state-already-saved fingerprint check, force a current draft snapshot so the last few seconds of typing are not missed on normal close.
5. Restore drafts at the correct lifecycle point.
   - Load persisted pane draft into pane-local state during `CreateTabs(...)`.
   - Apply `SetDraftText(...)` only after any `ResetAsync`/startup path that clears the composer.
   - Ensure restored drafts survive default startup, pane hydration, stacked/hidden panes, and workspace-switch paths that already capture/restore draft text.
6. Clear stale drafts safely.
   - On accepted `PromptSubmitted`, re-read `GetDraftText()` and sync the persisted draft from the current editor value.
   - If the current editor is empty, clear the persisted draft immediately even when session identity did not change.
   - If the editor is non-empty, preserve/schedule it as a newer unsent draft typed while submit/startup was pending.
   - Reset and pane/workspace removal should clear removed/stale persisted draft state.
   - Blocked/failed submit paths must not clear the previous draft before `PromptSubmitted` acceptance.
7. Update docs.
   - Change current-state/control-contract wording that says SampleHost shell state does not persist drafts.
   - Update the Zellij SampleHost README shell-state inventory to say unsent prompt text is persisted by default in cleartext local shell state.
   - Keep runtime `StorageRoot`, snapshots, terminal-row files, transcript/tool output, attachments, prompt history, caret/selection, and queued/follow-up state explicitly out of scope.

## Defaults And Decisions Made

- Default-on under existing shell-state enablement is accepted by user decision.
- Existing shell-state opt-out is sufficient; no new draft-specific flag planned.
- Keep implementation sample-local and reversible.
- Persist exact text only; no trimming except optional empty-string-to-null export.
- No shell-state schema bump.
- Idle threshold target: ~2 seconds.
- Max unsaved age target: ~12 seconds.
- Prefer UI-thread polling over a new public draft-changed event.
- Use data-preserving behavior when submit timing is ambiguous: preserve any newer live editor text.

## Synthesized Review Findings

- The main correctness risk is clearing a newer draft after a submit. Current composer semantics can preserve text typed while submit/startup is pending, so the SampleHost must recapture live editor text on `PromptSubmitted` instead of blindly clearing.
- The second major risk is restore sequencing. Setting the draft only during pane construction can be wiped by startup/reset, so implementation must apply restored text after reset/start clears.
- The third major risk is close/fingerprint sequencing. Normal close should capture live draft text even when the periodic scheduler has not fired.
- The existing shell-state save loop is the correct storage boundary; duplicating file writes would duplicate already-solved locking, atomicity, retry, and close-drain behavior.
- Default-on is acceptable only with clear docs that SampleHost shell-state files and backups may include unsent operator prompt text and are not share-safe.

## Human Decisions

None. The only material product decision, default-on vs opt-in, was answered by the user.

## Gaps, Concerns, And Blockers

- No current blocker.
- Privacy concern is accepted by default-on scope but must be documented.
- Implementation must avoid accidental per-keystroke dirty marking.
- Implementation must avoid stale draft survival after submit/reset/remove.

## Acceptance Criteria

- Draft text entered in a Zellij pane is persisted to shell state before close after the idle threshold.
- Continuous typing still persists no later than the max-age threshold plus normal shell-state save latency.
- Rapid changes coalesce; saves are not attempted per keystroke.
- Normal close captures the latest live draft even if the periodic timer has not fired.
- Recovered panes restore exact draft text, including whitespace/newlines, after startup/reset.
- Accepted prompt submission clears the persisted draft when the editor is empty.
- Newer draft text typed during a pending submit/start is preserved rather than cleared.
- Pane reset/removal removes stale persisted draft state.
- Shell-state disabled/no-recover/suppressed-lock paths do not write or overwrite drafts outside existing shell-state behavior.
- Old shell-state files without the draft field load without quarantine.
- Shell-state files persist only current prompt draft text, not attachments, prompt history, caret/selection, transcript, tool output, assistant output, runtime snapshots, terminal rows, or queued/follow-up state.

## Validation Strategy

- Add focused `OpenCodeAvalonia.ZellijSampleHost.Tests` coverage for:
  - idle draft autosave before close;
  - no save before idle when only draft text changes;
  - rapid edit coalescing to final value;
  - max-age save during continuous edits through a deterministic test seam;
  - exact whitespace/newline round-trip;
  - restored draft survives default startup/reset;
  - hidden/stacked pane draft restore/persistence;
  - accepted prompt clears persisted draft when session id does not change;
  - blocked/failed submit does not clear draft before acceptance;
  - newer text typed during pending submit is preserved;
  - pane reset/removal clears stale draft;
  - old/missing/wrong-type draft field loads without quarantine;
  - no-shell-state/no-recover/lock-held suppression behavior with draft fields;
  - immediate close after editing captures latest text.
- Run focused Zellij SampleHost tests first.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` after focused tests pass.
- Product/runtime sidecar slow-risk tests are not expected if changes stay sample-local plus docs/tests.

## Implementation Handoff

- Work in a normal task worktree branched from `origin/dev`.
- Start in `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleShellState.cs`, `ZellijSampleShellStateStore.cs`, `MainWindow.cs`, and `ZellijSamplePane.cs` if pane-local restored/persisted draft state is needed.
- Keep helper state narrow and sample-local; do not introduce a shared sample orchestration layer.
- Consider a small internal sample-local helper/record for per-pane draft tracking if it keeps `MainWindow` readable, but avoid generic utility abstractions.
- Update docs in the same implementation turn: `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, and `samples/OpenCodeAvalonia.ZellijSampleHost/README.md`.
- Stop before any visible UI work; no UI precedent brief is needed for the current non-visible persistence plan.

## Lifecycle Ledger

- [done] User requested advice-only investigation of periodic prompt editor persistence.
- [done] Initial read-only investigation identified existing draft methods, shell-state path, and periodic persistence options.
- [done] User chose default-on behavior and requested a max-confidence plan.
- [done] Created write-capable task worktree for this plan artifact: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-zellij-prompt-draft-plan` on `ai/zellij-prompt-draft-plan`.
- [done] Ran five read-only max-confidence review lanes.
- [done] Synthesized findings into this plan.
- [done] Separate implementation prompt/workflow created `/home/operator/source/repos/worktrees/OpenCodeAvalonia-zellij-prompt-draft-impl` on `ai/zellij-prompt-draft-impl`.
- [done] Implemented default-on sample-local prompt draft persistence, docs, and tests.
- [done] Focused Zellij SampleHost prompt draft tests passed.
- [done] Full Zellij SampleHost test project passed.
- [done] Fast suite command passed on rerun after earlier transient exact-test reruns passed.
- [done] Follow-up review fix: force-snapshot requests made while a shell-state save is already running now schedule another save-loop iteration, with regression coverage for close typed-after-capture draft persistence.

## Manual Blocker And Bypass Ledger

- Manual blockers: none.
- Bypasses accepted/proposed: none.
- Human decisions pending: none.
- Manual validation required for this planning-only artifact: not applicable.
- Runtime/provider/account/sidecar credentials required: not applicable.
