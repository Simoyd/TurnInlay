# Composer History Visual-Line Navigation Plan

## Status

- Phase: implemented-uncommitted
- Last updated: 2026-06-11
- Current confidence: high after four read-only investigate/xhigh review lanes
- Next action: coordinator review/handoff; commit remains intentionally deferred by user instruction.

## Goal

Make the built-in prompt composer handle Up/Down like an editor first and history second:

- Up/Down move within the prompt editor's visual wrapped lines before prompt-history navigation.
- Up recalls prior prompts only after the editor cannot move above the top visual line.
- Down while browsing history moves toward newer entries and the live draft.
- Down on the absolute live/current draft at the bottom is blocked/no-op and never cycles to the oldest history entry.

## Scope

- `src/OpenCodeAvalonia.Controls` composer keyboard/history handling.
- Focused controls tests in `tests/OpenCodeAvalonia.Controls.Tests`.
- `docs/reference/control-contract.md` wording for visual-line-first/no-cycle history behavior.

## Out Of Scope

- Visible UI/chrome/iconography changes.
- Escape behavior changes.
- Runtime/Core/public API expansion.
- Sample-host-specific behavior.
- Persistent history or attachment replay from history.
- Running implementation or validation during this max-confidence planning pass.

## Authority Inputs

- User decisions in this thread:
  - Visual line means actual wrapped editor visual line, not raw newline line.
  - Normal editor behavior has priority, including when text is selected.
  - Down on live/current draft is blocked/no-op.
  - Suggestions retain Up/Down priority.
  - IME/preedit composition must not trigger history navigation.
  - Editing a recalled prompt creates/replaces one transient edited-recalled draft slot.
  - The transient edited slot exists only after editing recalled history, sits just above live draft, and remains transient even if its text matches existing history.
  - Only the latest edited-recalled slot is kept.
  - Submitting clears composer and only submitted text enters normal history/dedupe.
  - Do not change Escape behavior.
- Current code:
  - `OpenCodeControl.Composer.cs` intercepts history before other composer key handling in `OnComposerKeyDown`.
  - `TryNavigatePromptHistory` uses newline-only top/bottom checks.
  - `MovePromptHistory(1)` from no active history initializes index `0`, causing Down-from-live to recall oldest history.
  - Composer key handling is attached to the `TextBox` tunnel route in `OpenCodeControl.axaml.cs`.
  - The composer `TextBox` is multiline and `TextWrapping="Wrap"`.
- Current contract:
  - `docs/reference/control-contract.md` says history uses Up/Down at appropriate multiline boundaries, is session-local/non-persisted, and does not replay binary/image attachments.
- Max-confidence review lanes:
  - `session-id-0364`: Avalonia event routing and visual-line feasibility.
  - `session-id-0363`: history state machine and transient draft semantics.
  - `session-id-0362`: validation strategy and proof quality.
  - `session-id-0361`: product/UX/scope boundary.

## Current Plan

1. Preserve existing tunnel handling for composer behaviors that intentionally must win early, including suggestion Up/Down, suggestion Escape/Ctrl+G, Tab application, Ctrl+J newline insertion, and Enter submission/newline behavior.
2. Move prompt-history Up/Down recall out of the pre-`TextBox` tunnel path so Avalonia `TextBox` receives plain Up/Down first.
3. Add a post-`TextBox` fallback for plain Up/Down that considers history only when native editor movement did not handle/move the caret and all guards pass.
4. Use native `TextBox`/`TextPresenter` movement as the visual-line oracle. Do not replace the current helpers with another newline-counting implementation.
5. Guard history recall when:
   - suggestions are visible,
   - any text is selected,
   - any modifier is present,
   - IME/preedit composition is active,
   - history is empty,
   - the relevant Up/Down edge is not actually an editor visual-line boundary.
6. Replace the current cyclic `_promptHistoryIndex`/`_promptHistoryDraft` behavior with a non-cyclic navigation state model that can represent:
   - submitted history entries,
   - optional transient edited-recalled text slot,
   - preserved absolute live/current draft.
7. First Up from live draft goes directly to newest submitted history unless the transient edited slot exists; if it exists, first Up goes to that edited slot.
8. Down from the transient edited slot restores the live draft. Down from live draft no-ops/blocks.
9. Editing a recalled submitted entry creates or replaces the single transient edited slot and should allow normal composer assistance such as `/` and `@` suggestions again unless another existing guard applies.
10. Keep the transient edited slot out of normal history until successful submit. Successful submit uses existing history creation and adjacent dedupe rules.
11. Clear navigation/transient state on successful submit, reset/shutdown, and conversation reset paths that already clear prompt history.
12. Update `docs/reference/control-contract.md` to describe visual-line-first, non-cyclic history navigation and the transient edited-recalled draft slot.

## Defaults And Decisions Made

- No human decisions remain.
- Conservative default for IME/preedit: do not run composer-level history or conflicting shortcuts while composition text is active.
- Conservative default for attachments: history and transient edited slot remain text-only; attachments are not replayed from history.
- Conservative default for `/new`: keep history/session reset behavior aligned with current session-local history semantics; if implementation touches `/new`, ensure contract and tests match the actual reset behavior.
- No UI precedent brief is required because there are no visible affordance changes.

## Synthesized Review Findings

- Existing newline-only boundary helpers cannot satisfy visual wrapped-line behavior because the composer uses `TextWrapping="Wrap"`.
- Existing direct handler tests do not prove the core behavior because they bypass Avalonia `TextBox` native key handling.
- Current Down-from-live can recall oldest history because `MovePromptHistory(1)` initializes `_promptHistoryIndex` to `0`.
- Current `_promptHistoryIndex` state suppresses suggestions while browsing history; after editing a recalled prompt into a transient draft, suggestions should be allowed again if normal conditions match.
- Implementation should avoid a broad public API or architecture change; this is a control-local keyboard/history fix.

## Human Decisions

None.

## Gaps, Concerns, And Blockers

- No true blockers.
- Main implementation risk: proving correct Avalonia routed-event ordering and visual-line edge behavior without reimplementing layout incorrectly.
- Main validation risk: relying only on direct private-handler tests would leave the actual editor-first behavior unproven.

## Acceptance Criteria

- Plain Up inside a multiline or soft-wrapped composer first moves the caret within the editor and does not recall history.
- Plain Up recalls newest history only when the editor cannot move above the top visual line and selection is collapsed.
- Plain Down inside editor content first moves the caret within the editor and does not navigate history.
- Plain Down while browsing recalled history moves toward newer history, then optional edited slot, then live draft.
- Plain Down on absolute live draft at the bottom is a no-op/block and never recalls oldest history.
- Text selection suppresses history recall; normal editor selection/caret behavior wins first.
- Shift/Ctrl/Alt modified Up/Down never navigate prompt history.
- Suggestions visible: Up/Down navigate suggestions exactly as before.
- IME/preedit active: history navigation and conflicting composer-level shortcuts do not fire.
- Editing a recalled prompt creates/replaces one transient edited slot; exact text matches still remain transient until submit.
- Transient edited slot is reachable one Up above live draft and one Down below newest submitted history.
- Successful submit clears composer/navigation state and adds only the submitted text through normal history rules.
- Binary/image attachments are not replayed from history.
- Escape behavior is unchanged.

## Validation Strategy

- Add focused headless routed-key tests with an actual `Window`, focused composer, and layout settled. Use routed/key input or an equivalent path that allows Avalonia `TextBox` handling to run; direct non-public handler invocation alone is insufficient for editor-first proof.
- Include tests that force a narrow composer width and inspect/derive visual-line positions from rendered layout/TextPresenter facts where practical instead of hard-coded newline-only positions.
- Keep existing direct handler/state tests where useful for pure history-state transitions, but do not rely on them as the main proof.
- Run exact affected controls tests first after implementation.
- Then run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- Product/runtime/sidecar slow-risk validation is not applicable unless implementation unexpectedly touches runtime/core/session mechanics.

## Implementation Handoff

- Start implementation in a normal write task worktree from `origin/dev`; do not edit the protected root.
- Begin by separating pre-TextBox composer shortcuts from post-TextBox prompt-history fallback.
- Prefer narrow private/internal state in `OpenCodeControl.Composer.cs`; do not add public APIs.
- Consider a small internal enum/record-like private state for history navigation to avoid overloading nullable `_promptHistoryIndex` for submitted history vs transient edited slot vs live draft.
- Update `docs/reference/control-contract.md` only after code behavior is implemented.
- Preserve current product boundary and attachment-history contract.

## Lifecycle Ledger

- 2026-06-11: User clarified visual-line-first Up/Down behavior, selection-first editor behavior, non-cyclic Down-from-live behavior, suggestions priority, IME suppression, and transient edited-recalled draft semantics.
- 2026-06-11: Four read-only investigate/xhigh review lanes completed; no human decisions or blockers remain.
- 2026-06-11: Plan artifact created and marked ready for separate implementation.
- 2026-06-11: Implemented control-local routed Up/Down fallback: tunnel handling preserves suggestions/Escape/Tab/Ctrl+J/Enter priority, bubble handling lets `TextBox` visual-line movement run first, and prompt history runs only when native movement leaves text/caret/selection unchanged.
- 2026-06-11: Replaced cyclic nullable history index/draft navigation with live/submitted/edited-recalled private state, including no-op Down on live and one transient edited-recalled slot above live.
- 2026-06-11: Added routed headless controls tests for visual wrapped-line editor-first movement, no-cycle Down-from-live, transient edited-recalled slot semantics, selection/modifier/preedit suppression, and updated existing history tests to use routed key input where history navigation is under test.
- 2026-06-11: Added explicit routed headless proof for plain Down inside soft-wrapped live composer text: a no-newline draft is forced to wrap by layout, then Down must move the native `TextBox` caret before any prompt-history recall can occur.
- 2026-06-11: Updated `docs/reference/control-contract.md` with visual-line-first, non-cyclic, transient edited-recalled, IME/selection/modifier, and attachment-history contract wording.
- 2026-06-11: Focused composer validation passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerHistory|FullyQualifiedName~FirstAutomaticComposerRuntime" -m:1` passed 8/8.
- 2026-06-11: Full fast-suite validation sequence recorded honestly: first `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` failed due to `OpenCodeAvalonia.ZellijSampleHost.Tests.ZellijSampleHostTests.StackedSubTabSelectionMountsOnlySelectedPaneAndPersistsAcrossRerender` throwing a cross-thread `InvalidOperationException`; exact rerun with `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~StackedSubTabSelectionMountsOnlySelectedPaneAndPersistsAcrossRerender" -m:1` passed 1/1; `git diff --check` passed; changed-file conflict-marker scan passed; final `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` rerun passed across all fast projects: Core 16, Runtime 574, Controls 368, DebugHost 82, ZellijSampleHost 298, LspBroker 13.

## Manual Blocker And Bypass Ledger

- No manual blockers.
- No bypasses accepted.
- Manual UI validation was not run and is not claimed; it is not required for this keyboard behavior unless implementation changes visible affordances, which is out of scope.
- No commit/push/merge/cleanup performed in this lane per user instruction; handoff remains uncommitted in the assigned task worktree.
