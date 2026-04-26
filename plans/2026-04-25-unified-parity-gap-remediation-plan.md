# 2026-04-25 Unified Parity Gap Remediation Plan

## Status
- Status: current gap-remediation implementation plan after the six-lane post-merge audit.
- Branch: `ai/parity-gap-audit-plan`.
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-parity-gap-audit-plan`.
- Trigger: user reported that major parts of the just-implemented plan appeared missing, specifically the requested transcript group rail/bracket replacing message bubbles.
- Audit method: six read-only xhigh lane reviews against `plans/2026-04-25-unified-power-user-parity-completion-plan.md`, source plans, current code, tests, and docs.
- Deliverable for this pass: a dependency-ordered implementation plan for verified gaps only; do not re-implement already-proven completed behavior.

## Source Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/reference/control-contract.md`
- `plans/2026-04-25-unified-power-user-parity-completion-plan.md`
- `plans/2026-04-25-transcript-message-group-layout-plan.md`
- `plans/2026-04-25-selected-power-user-follow-up-plan.md`
- `plans/2026-04-25-cli-ui-residual-parity-implementation-plan.md`
- `plans/2026-04-25-confirmed-gap-closure-plan.md`
- current code and tests under `src/`, `samples/`, and `tests/`

## Executive Finding
The unified parity implementation did land substantial behavior across runtime actions, composer dispatch, share/external-open, task progress, command palette/history/review, and transcript block projection. It did not fully implement the transcript visual rail/bracket requirement from the source transcript plan.

The most important correction is that WP12's landed work should be treated as ordered child-block projection inside the existing transcript bubble, not as completion of the requested left-rail/bracket visual redesign. The current XAML still renders a role-aligned outer message bubble/card with background, border, corner radius, and padding. The source plan explicitly required the rail to replace the big message bubble.

Runtime-backed prompt-to-output work-span collapse remains intentionally blocked because the runtime still cannot identify final-output boundaries without guessing. This remains a stop condition, not a missed implementation task, unless a deterministic runtime/upstream source is added first.

## Gap Severity

### P0: User-Visible Missing Plan Requirement
- Transcript group rail/bracket visual redesign is not implemented.
- The current implementation keeps the large outer message bubble and places child blocks inside it.
- Existing tests verify view-model child-block order, not the requested visual rail/bracket or absence of the old bubble/card treatment.

### P1: Behavior Scope Gaps Or Incorrect Semantics
- Tool-only assistant messages still use a fabricated top-level `Tool` display role, contrary to the source transcript plan's preference to keep group-level role minimal or normalized and let the tool child block carry tool identity.
- Command palette scope is narrower than WP9 if navigation, compaction recall, and clear-target copy/open rows are still considered required.
- Prompt history currently records any successful non-empty text, including runtime slash commands, even though WP10 scoped first-pass history to normal prompts and shell-mode drafts.
- Retry palette row is enabled for any active session rather than only when retry is meaningfully available.

### P2: Missing Proof Tests For Implemented Or Mostly Implemented Behavior
- Runtime redo route execution is not directly tested.
- Fresh share route execution is not directly tested.
- Runtime command `FileParts` serialization to `/session/{id}/command` is not directly tested.
- `/compact now` style argument-bearing runtime action fallback is implemented but not directly tested.
- Disabled runtime command suggestion filtering is implemented but not directly tested.
- Share cancel and share no-auto-open behavior need direct tests.
- Sample-host Back button navigation needs direct proof.
- Task progress empty state, alternate todo payload shapes, and stronger no-editing assertions need tests.
- Ctrl+P tests should prove real focused composer/non-composer routed behavior, not only direct handler invocation.
- Decision-review tests should cover always-allow, reject, and host-bridge-recorded outcomes.

### P3: Documentation And Plan Status Mismatches
- The unified plan WP2, WP3, and WP4 section headers still say `implementation-ready` while the checklist says complete.
- Older source plans retain pending checklist rows for work now implemented or superseded.
- `current-state.md` overstates WP12 by calling the landed transcript pass a group rail instead of child-block projection inside the old bubble.
- Some current-state wording still frames selected follow-up items as not yet implemented even when later bullets say they landed.
- Task progress docs use mixed `session.todo` versus `GET /session/{sessionID}/todo` wording.

## Non-Goals
- Do not collapse work spans using transcript heuristics.
- Do not add host-owned shell commands, global command palette behavior, tabs, editor/browser/file-tree surfaces, or terminal UI.
- Do not make the sample host the product architecture authority while improving sample proof tests.
- Do not broaden public host APIs solely for tests unless a small internal/test-visible seam is clearly cleaner than reflection.
- Do not initialize or update upstream OpenCode unless a later implementation task needs direct upstream source verification.

## Work Package 1: Transcript Rail/Bracket Visual Correction
Status: implementation-ready.

Scope:
- Replace the top-level transcript item bubble/card with an actual left rail/bracket group layout.
- Keep one normalized `OpenCodeMessage` as one top-level group.
- Remove role-based full-card background, full-card border, large corner radius, and chat-bubble framing from the group root.
- Introduce a left rail/bracket element that spans the group content and visually communicates the message boundary.
- Keep compact child blocks as the primary visible bubbles/cards for text, reasoning, tool, compaction, child-session, and file parts.
- Preserve current transcript bottom-follow, off-bottom anchor behavior, render caching, and scroll stability.
- Preserve message-level diagnostics, metadata, retry/open actions at the group footer.
- Preserve block-local text/code copy actions.

Likely files:
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`
- `docs/reference/control-contract.md`
- `docs/architecture/current-state.md`

Validation:
- Visual tree test proves the old root message bubble treatment is gone from transcript groups.
- Visual tree test proves a left rail/bracket element exists for each message group.
- Existing grouped-transcript block-order tests still pass.
- Existing transcript bottom-follow, anchor, resize, markdown, tool-detail, compaction, and message-action tests still pass.

Done when:
- The visible transcript no longer looks like one big message bubble wrapping all content; the root is a rail/bracket group and child blocks carry the visible content surfaces.

## Work Package 2: Transcript Role And Block Action Cleanup
Status: implementation-ready.

Scope:
- Remove the fabricated top-level `Tool` display role for tool-only assistant messages, unless a renewed design decision explicitly keeps it.
- Keep the normalized message role subdued at the group level.
- Let tool child blocks communicate tool name, status, and details.
- Add unambiguous block-local copy affordances for tool input, output, and error where present, or explicitly defer them with docs/tests if not useful in the first correction pass.
- Remove or neutralize stale message-level copy state and handlers if the UI no longer exposes broad message copy.

Likely files:
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`

Validation:
- Tool-only assistant test expects an assistant group with a tool child block, not a top-level `Tool` role.
- Tool input/output/error copy tests prove each copy action copies only the intended field.
- Message action footer visibility does not depend on stale broad copy state.

Done when:
- Tool identity lives in tool child blocks and copy actions are scoped to unambiguous child content.

## Work Package 3: Transcript Work-Span Boundary Safety
Status: blocker-preserving test hardening.

Scope:
- Keep runtime-backed work-span collapse disabled until deterministic final-output boundaries exist.
- Add tests proving incomplete or unavailable `IOpenCodeTranscriptWorkBoundarySession` data does not collapse historical/static transcripts.
- Add tests proving active approvals/questions remain visible and actionable when transcript grouping is present.
- If an implementation path is later found, add runtime boundary production only from deterministic runtime/upstream facts, not from static assistant-message heuristics.

Likely files:
- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`
- `tests/OpenCodeAvalonia.Core.Tests/OpenCodeContractsTests.cs`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`

Validation:
- Core tests for incomplete versus complete boundary semantics remain.
- Control tests prove no `Working` collapse row appears for incomplete or absent boundaries.
- Approval/question visibility tests continue to pass with grouped transcript layout.

Done when:
- The blocked collapse state is enforced by tests, not only by absence of implementation.

## Work Package 4: Runtime And Composer Proof Gaps
Status: implementation-ready tests plus minimal fixes if tests expose defects.

Scope:
- Add runtime test for `OpenCodeRuntimeActionKind.Redo` sending `POST /session/{id}/unrevert`.
- Add runtime test for fresh `OpenCodeRuntimeActionKind.Share` sending `POST /session/{id}/share` and returning/parsing `ShareUri`.
- Add runtime snapshot/import test proving restored visible user messages participate in runtime-action gating and undo target selection before `_revertMessageId`.
- Add runtime test proving `OpenCodeCommandInvocation.FileParts` serialize to `/session/{id}/command` `parts` payload.
- Add control test for argument-bearing runtime-action slash text, such as `/compact now`, falling back to normal prompt.
- Add control test for disabled runtime command rows being filtered out of slash suggestions.
- Add pending-question transition test where suggestions and attachment chips are visible before a question arrives, then normal composer input/suggestions/attach/send become unavailable.

Likely files:
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`
- product files only if tests reveal incorrect behavior

Validation:
- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj`
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj`

Done when:
- The already-implemented runtime/composer parity semantics are backed by direct regression tests.

## Work Package 5: Share, External-Open, Sample Navigation, And Task Progress Proof Gaps
Status: implementation-ready tests plus small docs/logging fixes.

Scope:
- Add share cancel test proving cancel does not execute the runtime action and shows the cancellation notice.
- Add share no-auto-open tests for first-share and existing-share flows by observing `ExternalOpenRequested` and/or `HostBridge` counts.
- Decide and document `MessagePartId` behavior: populate it where stable normalized part ids exist, or test/document that it remains null until a broader part-id contract is added.
- Include `MessagePartId` in sample-host external-open context logging when present.
- Add sample-host Back button navigation test proving reset/restart against the parent session id.
- Replace private-event reflection in sample-host navigation tests with a small internal/test-visible seam if the seam is simpler and does not expand product API.
- Add task-progress tests for empty todo route response, alternate `todo`/`items` payloads, ignoring other-session `todo.updated`, failed/cancelled display values, and stronger no-editing controls in `TaskProgressPanel`.
- Normalize docs to say `GET /session/{sessionID}/todo` plus `todo.updated`.

Likely files:
- `samples/OpenCodeAvalonia.SampleHost/MainWindow.axaml.cs`
- `samples/OpenCodeAvalonia.SampleHost/SampleHostBridge.cs`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`
- `tests/OpenCodeAvalonia.SampleHost.Tests/SampleHostTests.cs`
- `docs/architecture/current-state.md`
- `docs/reference/control-contract.md`

Validation:
- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj`
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj`
- `dotnet test tests\OpenCodeAvalonia.SampleHost.Tests\OpenCodeAvalonia.SampleHost.Tests.csproj`

Done when:
- Share/external-open/sample/task-progress behaviors have direct tests for the edge cases identified by the audit.

## Work Package 6: Command Palette, History, Decision Review, And Docs Alignment
Status: decision-needed for palette scope, then implementation-ready.

Scope:
- Decide whether WP9 still requires command-palette rows for child-session navigation, compaction recall, and clear-target copy/open actions.
- If yes, implement only capability-backed current-control rows; do not add global host command management.
- If no, narrow the plan/docs explicitly so the current limited palette scope is intentional.
- Gate retry row by real retry availability or expose a disabled reason when no retryable turn exists.
- Limit prompt history recording to normal prompts and `!` shell drafts, or document a deliberate combined-history decision.
- Tighten multiline history boundary behavior so normal editing is not hijacked away from true start/end boundaries.
- Add real routed `Ctrl+P` tests from focused composer and non-composer controls.
- Add decision-review tests for always-allow, reject, and host-bridge-recorded outcomes.
- Update stale plan statuses and docs after implementation.

Likely files:
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`
- `docs/architecture/current-state.md`
- `docs/reference/control-contract.md`
- `plans/2026-04-25-unified-power-user-parity-completion-plan.md` only if explicitly reconciling old checklist status language

Validation:
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj`

Done when:
- Power-surface scope matches the intended product boundary and tests cover the previously unproven behavior.

## Implementation Order
1. WP1 transcript rail/bracket visual correction.
2. WP2 transcript role and block action cleanup.
3. WP3 work-span boundary safety tests.
4. WP4 runtime and composer proof gaps.
5. WP5 share/external-open/sample/task-progress proof gaps.
6. WP6 command palette, history, decision review, and docs alignment.
7. Full docs reconciliation.
8. Full validation.

This order fixes the user-visible missed requirement first, then hardens the blocked collapse contract, then closes proof gaps in lower-risk lanes.

## Validation Target
Focused validation by work package:
- Transcript/control changes: `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj`
- Runtime/core changes: `dotnet test tests\OpenCodeAvalonia.Core.Tests\OpenCodeAvalonia.Core.Tests.csproj` and `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj`
- Sample-host changes: `dotnet test tests\OpenCodeAvalonia.SampleHost.Tests\OpenCodeAvalonia.SampleHost.Tests.csproj`

Full validation before completion:

```text
dotnet build OpenCodeAvalonia.sln
dotnet test OpenCodeAvalonia.sln
```

## Checklist

| status | owner | file scope | deliverable | verification | blocker | done-when |
| --- | --- | --- | --- | --- | --- | --- |
| pending | transcript implementation agent | controls XAML/viewmodel/tests/docs | replace outer transcript bubble with actual rail/bracket group layout | controls transcript visual-tree and behavior tests | none | root group is a rail/bracket and child blocks carry visible surfaces |
| pending | transcript implementation agent | controls viewmodel/XAML/tests | remove fabricated tool group role and add scoped tool copy actions | controls tests | design decision if keeping `Tool` display role | tool identity/copy actions live at child-block level |
| pending | transcript implementation agent | core/controls tests | enforce no heuristic work-span collapse | core/control tests | deterministic final-output boundary still unavailable | incomplete/absent boundaries never collapse static transcript history |
| pending | runtime/composer implementation agent | runtime/control tests | add direct proof tests for redo, fresh share, command file parts, slash action args, disabled suggestions, pending-question transition | runtime/control focused tests | none | existing semantics are covered by direct regression tests |
| pending | share/sample/task implementation agent | sample/control/runtime tests/docs | add share cancel/no-auto-open, sample back nav, task progress payload/no-editing tests, MessagePartId/logging decision | focused runtime/control/sample tests | MessagePartId support depends on stable part ids | edge behavior is proven and docs match actual support |
| pending | power-surface implementation agent | controls/tests/docs | resolve palette scope, retry gating, history scope/boundaries, decision-review proof gaps | controls focused tests | palette navigation/recall/copy/open scope decision | command palette/history/review behavior matches documented scope |
| pending | coordinator | docs/plans | reconcile stale current-state/control-contract/plan status language | docs review plus full validation | none | docs distinguish implemented projection from missing visual rail and blocked collapse |

## Audit Notes By Lane

### Runtime Foundations
- Implementation is mostly complete.
- Add missing proof for redo route, fresh share route, and restored snapshot messages in visible-message gating.

### Composer Correctness
- Implementation is mostly complete.
- Add missing proof for runtime command `FileParts` serialization, argument-bearing runtime-action slash fallback, disabled command suggestion filtering, and question-arrival transition state.

### Share, External Context, Sample Proof
- Implementation is mostly complete.
- Add missing proof for share cancel, no auto-open, sample Back navigation, and `MessagePartId` behavior/logging.

### Read-Only Task Progress
- Implementation is mostly complete and appears route/event-backed and read-only.
- Add missing proof for empty state, alternate payload shapes, other-session event ignore, failed/cancelled display, and stronger no-editing UI assertions.

### Control Power Surfaces
- Implementation is partial if the full WP9 palette scope remains required.
- Decide palette scope, fix retry/history semantics, and add missing tests.

### Transcript And Work Spans
- Ordered child-block projection landed.
- Visual rail/bracket replacement did not land.
- Tool role/copy behavior diverges from source plan.
- Work-span collapse remains blocked by deterministic-boundary absence and should stay blocked until a real source exists.
