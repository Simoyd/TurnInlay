# Transcript Selection Regression Investigation

## Status

- Phase: investigation notes recorded; implementation not started in this lane.
- Date: 2026-05-31.
- Trigger: after `ed15d80`, user reports that normal text bubbles and fenced code blocks cannot be selected manually, while expanded tool-call fields can still be selected.
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-transcript-selection-regression-investigation`.
- Branch: `ai/transcript-selection-regression-investigation`.

## Goal

Explain why the pushed transcript selection recovery still fails in manual UI for normal prose/code bubbles, identify why tool-call selection still works, and define the safest next fix path.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Read repo instructions and loaded workflow | Done | `AGENTS.md`, `worktree-flow`, and Avalonia guidance reviewed before write-mode investigation. |
| Created investigation worktree | Done | Worktree/branch listed in Status, from current `origin/dev` at `ed15d80`. |
| Dispatched read-only subagents | Done | Four `investigate` lanes reviewed custom selectable controls, rendering/grouping, test validity, and Avalonia source/API semantics. |
| Incorporated user-observed tool-call behavior | Done | User screenshots show tool-call title/input/output selectable text works, while normal prose/code bubbles do not. |
| Wrote durable notes | Done | This file. |
| Investigated simplification pivot | Done | Four additional read-only `investigate` lanes reviewed native `SelectableTextBlock` simplification, rendering/data model, test strategy, and risk/ROI. Findings recorded below. |
| Verified syntax/scroll requirements for pivot | Done | Four additional read-only `investigate` lanes reviewed syntax highlighting, scroll/layout stability, test impacts, and native inline `SelectableTextBlock` feasibility. Findings recorded below. |

## Manual Blocker And Bypass Ledger

| Blocker or bypass | Status | Current handling |
| --- | --- | --- |
| Manual desktop proof | User-provided partial proof | User confirmed manual selection fails for normal prose/code bubbles and works for tool-call fields. No agent GUI launch was run. |
| Runtime fix | Not implemented here | This lane records root cause and fix direction only. A separate implementation prompt should repair source/tests/docs. |

## User Observation Update

The new user screenshots materially narrow the failure:

- Tool-call field selection works in expanded `Working` details, including title/value and JSON-like input/output blocks.
- Normal transcript text bubbles cannot be selected.
- Fenced code-block bubbles cannot be selected.

This points away from a global transcript scroll-viewer or app-wide pointer-routing failure. Tool-call fields still render as plain Avalonia `SelectableTextBlock` controls, while the failed normal prose and code paths now render through the new custom subclasses introduced by the recovery implementation.

## Investigation Lanes

| Lane | Session | Lens | Key finding |
| --- | --- | --- | --- |
| Custom selectable controls | `session-id-0611` | `TranscriptSelectableTextBlock`, `SelectableCodeBlockText`, pointer capture/focus/theme | Highest-confidence issue is the custom selectable subclasses likely not receiving the base `SelectableTextBlock` theme/selection visuals; tests prove `SelectedText`, not visible/native selection. |
| Rendering/grouping | `session-id-0610` | XAML/rendered islands, overlays, hit targets | Failure maps to the shared custom subclass path; tests pre-focus the block, masking real focus/capture routing. |
| Test validity | `session-id-0609` | Headless pointer tests and false positives | Tests mutate/assert selected state and direct `Copy()`, but do not prove real hit target, focus, keyboard copy, or visible selection highlight. |
| Avalonia source/API | `session-id-0608` | `SelectableTextBlock` internals/theme/style key | Derived controls normally style by their concrete type unless `StyleKeyOverride` opts into the base type; native `SelectableTextBlock` selection uses its own theme, hit testing, pointer capture, and copy behavior. |

## Current Rendering Evidence

- Normal safe prose is now rendered as custom `controls:TranscriptSelectableTextBlock` at `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml:328`.
- Fenced code blocks are now rendered as custom `controls:SelectableCodeBlockText` at `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml:346`.
- `SelectableCodeBlockText` now derives from `TranscriptSelectableTextBlock`, so code and normal prose share the custom selection path (`src/OpenCodeAvalonia.Controls/SelectableCodeBlockText.cs:7`).
- Expanded tool-call fields still use plain `SelectableTextBlock`, for example title/call id/status at `OpenCodeControl.axaml:433`, `:437`, `:441` and tool input/output/error at `:475`, `:484`, `:493`.
- The repo only adds `Background="Transparent"` to `:is(SelectableTextBlock).transcriptSelectableHitArea` (`OpenCodeControl.Styles.axaml:21-23`). It does not explicitly set `SelectionBrush` or `SelectionForegroundBrush` for transcript selectable controls; the only explicit selection brush in this file is for `TextBox.ocaChrome` (`OpenCodeControl.Styles.axaml:219-228`).
- Avalonia docs for `StyledElement.StyleKey` say controls are usually styled by their own type, and derived controls that should look like a base control should override `StyleKeyOverride` to use the base type.

## Root-Cause Hypotheses

1. **Highest confidence: the custom subclasses do not get the built-in `SelectableTextBlock` theme/selection visuals.**
   - This explains why tool-call fields work: they are plain `SelectableTextBlock` controls using the normal theme.
   - Normal prose/code fail: they are concrete custom subclasses likely styled as `TranscriptSelectableTextBlock`/`SelectableCodeBlockText`, not as `SelectableTextBlock`.
   - If selection state changes but `SelectionBrush` is missing, the user experiences this as unable to select because no highlight appears and native affordances may not behave like the base control.

2. **High confidence: the custom pointer path bypasses Avalonia's native `SelectableTextBlock` behavior.**
   - `TranscriptSelectableTextBlock.OnPointerPressed` handles left clicks itself, sets `SelectionStart`/`SelectionEnd`, captures the pointer, and marks the event handled without calling base (`TranscriptSelectableTextBlock.cs:15-31`).
   - Move/release are also custom and handled (`TranscriptSelectableTextBlock.cs:33-57`).
   - This replaces Avalonia's native pointer selection behavior, including its own hit testing, capture, focus, multi-click, padding, and copy semantics.

3. **Medium-high confidence: parent bubble pointer handlers create a false recovery path that tests but not manual usage can rely on.**
   - `TranscriptTextBlock` has parent-level pointer handlers at `OpenCodeControl.axaml:320`.
   - `OnTranscriptSelectableIslandPointerPressed` finds only `TranscriptSelectableTextBlock` descendants, begins selection, captures the pointer to the parent container, and marks handled (`OpenCodeControl.Transcript.cs:98-116`).
   - `BeginPointerSelection` does not call `Focus()` (`TranscriptSelectableTextBlock.cs:65-71`), so keyboard copy/focus behavior can diverge from native manual selection.

4. **Medium confidence: headless tests passed because they asserted internal state, not manual/visible selection.**
   - `DragSelectTextAsync` explicitly calls `block.Focus()` before mouse events (`OpenCodeControlTests.Shared.cs:1713-1719`), masking whether real mouse down focuses or captures the control.
   - Product tests call `codeContentOwner.Copy()` and `proseIsland.Copy()` directly (`OpenCodeControlTests.TranscriptRendering.cs:1388-1390`, `:1459-1461`), not keyboard `Ctrl+C` through the focused top-level input route.
   - Tests assert `SelectedText` contains newlines, but do not assert visible highlight, `SelectionBrush`, `InputHitTest`, focused element, pointer capture owner, or screenshot pixels.

5. **Lower-confidence but plausible: code block newline/hit-test math can be wrong, especially on Windows.**
   - `SelectableCodeBlockText.PointerSelectableText` normalizes to `\n` (`SelectableCodeBlockText.cs:27`, `:85-90`).
   - Rendered inlines use Avalonia `LineBreak`, which may flatten differently by platform.
   - `TranscriptSelectableTextBlock.GetTextPosition` manually walks `TextLayout.TextLines` and line distances instead of using Avalonia's native `TextLayout.HitTestPoint` (`TranscriptSelectableTextBlock.cs:93-117`).

## Why Tool-Call Selection Still Works

Tool-call details did not move to the new custom selectable classes. They still use plain `SelectableTextBlock` controls inside the detail bubble:

- Title/call id/status fields: `OpenCodeControl.axaml:433`, `:437`, `:441`.
- Tool input/output/error fields: `OpenCodeControl.axaml:475`, `:484`, `:493`.

Those controls use Avalonia's native selection implementation and base theme. Their success is strong evidence that the regression is localized to the new custom subclass/parent-capture path for normal prose and code blocks.

## Recommended Fix Strategy

### Preferred next implementation shape

1. **Remove or bypass custom pointer selection for normal prose and code.**
   - Let Avalonia's native `SelectableTextBlock` pointer handling own selection whenever possible.
   - Keep data/render grouping for safe prose islands, but render the island with a native `SelectableTextBlock` unless a custom subclass is absolutely necessary.

2. **Keep code syntax highlighting with the smallest custom surface.**
   - Keep a code-specific control only if needed to rebuild syntax-colored `Run`/`LineBreak` inlines.
   - Make that control behave/styled as a `SelectableTextBlock`: override `StyleKeyOverride` to `typeof(SelectableTextBlock)` or add an explicit transcript selectable control theme/style that sets the same selection visuals/affordances.
   - Do not replace selection behavior unless native selection is proven unable to work with inlines.

3. **Delete parent bubble selection capture unless a real hit-area gap remains after native controls work.**
   - Parent-level capture is brittle, focuses the wrong element, and only finds custom descendants.
   - If wider bubble hit area is still required, first try making the selectable owner itself hit-testable/padded rather than forwarding pointer gestures from the parent.

4. **If custom hit testing remains necessary, align with Avalonia internals.**
   - Use `TextLayout.HitTestPoint` semantics rather than manual `TextLines` walking.
   - Use the same text source Avalonia uses for selection (`Text` or `Inlines.Text`), not a separately normalized text string.
   - Ensure focus, pointer capture, and `SelectionBrush` are exercised in tests.

### Safety boundaries to preserve

- Keep syntax highlighting; do not fall back to plain code blocks without explicit user reversal.
- Keep code copy button as exact whole-code copy.
- Keep cross-bubble and prose-to-code selection out of scope.
- Keep tool-call selectable fields on the native working path unless the fix naturally shares a safe style.

## Test Changes Needed Before Trusting The Fix

Replace or supplement the current selection tests with tests that catch this manual regression:

1. **No-prefocus pointer drag tests.** Mouse down must establish focus/capture from the actual top-level hit target; the helper should not call `block.Focus()` first.
2. **Hit-test assertions.** Before mouse down, assert `InputHitTest(start)` resolves to the selectable owner or expected descendant.
3. **Focus/capture assertions.** After mouse down/move, assert the actual focused element and pointer capture owner where Avalonia exposes them.
4. **Keyboard copy proof.** After pointer selection, send `Ctrl+C` through the window/top-level route and assert clipboard text. Direct `block.Copy()` should be secondary only.
5. **Visible selection proof.** At minimum assert non-null/effective `SelectionBrush` for custom selectable owners. Prefer a headless screenshot or pixel-level selection-highlight proof if stable.
6. **Real user bubble fixture.** Add simple user and assistant bubble cases, including one long wrapped paragraph without explicit newlines, not only a crafted markdown paragraph/list island.
7. **Code with nested horizontal scroll.** Keep a rendered code block test with horizontal overflow, but prove real hit target/focus/copy rather than only `SelectedText` after a controlled drag.

## Immediate Fix Candidate To Spike First

Minimal likely fix to test first:

1. Remove parent `TranscriptTextBlock` pointer handlers and `_activeTranscriptSelectable*` state.
2. Change safe prose island rendering from `controls:TranscriptSelectableTextBlock` to plain `SelectableTextBlock`.
3. Change `SelectableCodeBlockText` to derive directly from `SelectableTextBlock`, remove custom pointer overrides, and opt into base selectable styling if required.
4. Add explicit style/theme proof for selection brush on both normal prose and code owners.
5. Rework tests to no-prefocus + keyboard copy + visible/effective selection style.

If native inline-rich code still cannot pointer-select after this, only then revisit a custom selection host, and keep it syntax-preserving.

## Validation Recommended For The Follow-Up Fix

- Focused no-prefocus rendered pointer tests for normal prose and code.
- Keyboard-copy selected-text tests for both normal prose and code.
- Whole-code `Copy code` exact-copy regression.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- Manual GUI smoke if explicitly delegated: drag-select normal bubble, code block, and tool-call field to prove tool-call path remains good.

## Current Recommendation

Treat the just-pushed recovery as a source-level false positive: it made selection state programmable in headless tests but likely broke native/manual selection by moving normal prose/code onto custom selectable subclasses and parent pointer capture. The next implementation should return to native `SelectableTextBlock` behavior wherever possible, preserve syntax highlighting through inlines, and prove manual-like behavior with no-prefocus hit-test/focus/keyboard-copy tests.

## Simplification Pivot Investigation

User concern: the custom selection recovery is overcomplicated. Read-only simplification lanes reviewed whether the fix can be reduced while still satisfying the original product constraints.

| Lane | Session | Lens | Key finding |
| --- | --- | --- | --- |
| Native selection simplification | `session-id-0607` | Return to native `SelectableTextBlock` selection | Use Avalonia native `SelectableTextBlock` everywhere possible. Delete `TranscriptSelectableTextBlock` and parent forwarding. Keep `SelectableCodeBlockText` only as a tiny inline syntax adapter deriving directly from `SelectableTextBlock`. |
| Rendering simplification | `session-id-0606` | Prose/code render model | Keep semantic markdown blocks; keep only render-local safe prose grouping. Render safe prose with stock `SelectableTextBlock`. Do not fully revert to fragmented paragraph/list controls if same-bubble paragraph/list selection remains required. |
| Test simplification | `session-id-0605` | Minimal reliable proof | Replace pre-focused/direct-`Copy()` tests with no-prefocus pointer drag, hit-test/focus checks, and keyboard `Ctrl+C` selected-copy proof. Avoid screenshot/pixel proof unless highlight invisibility remains the only unresolved issue. |
| Risk/ROI simplification | `session-id-0604` | Low-risk fix sequence | Stop patching custom hit-test/capture. First remove the custom layer and prove native behavior. Ask only if preserving syntax highlighting conflicts with working code selection. |

Simplified design to try first:

1. Delete `TranscriptSelectableTextBlock.cs`.
2. Remove `TranscriptTextBlock` parent pointer handlers and their backing fields/helpers from `OpenCodeControl.Transcript.cs`.
3. Render safe prose islands as plain `SelectableTextBlock`.
4. Change `SelectableCodeBlockText` to derive directly from `SelectableTextBlock`; keep only `Code`, `CodeLines`, and inline rebuilding for syntax-colored `Run`/`LineBreak` content.
5. Preserve the current code block shell, horizontal `ScrollViewer`, language label, and exact whole-code `Copy code` button.

What to keep:

- Safe prose island grouping for adjacent paragraph/list blocks without links, because a full revert to per-block markdown controls would reintroduce the known paragraph-plus-list fragmentation.
- `SelectableCodeBlockText` as a syntax adapter, not as a selection host.
- `transcriptSelectableHitArea` transparent background style, unless tests show native hit testing no longer needs it.
- Existing boundaries: no cross-bubble selection, no prose-to-code selection, no selection through buttons/toggles/links/action chrome.

What not to do next:

- Do not keep patching `GetTextPosition`, parent pointer capture, or custom selection forwarding.
- Do not add hidden overlay selection controls unless native controls are definitively exhausted and the user accepts the complexity.
- Do not drop syntax highlighting without explicit user reversal of the locked decision.

## Syntax And Scroll Requirement Verification For The Pivot

User concern: the simplified pivot must still preserve syntax highlighting and scrolling stability. Four read-only verification lanes reviewed that requirement.

| Lane | Session | Lens | Key finding |
| --- | --- | --- | --- |
| Syntax preservation | `session-id-0603` | `SelectableCodeBlockText` as direct `SelectableTextBlock` adapter | Likely preserves syntax highlighting if `RebuildInlines` remains unchanged. Syntax coloring lives in per-token `Run.Foreground`; whole-code copy uses `block.Code`, independent of the selection base class. |
| Scroll/layout preservation | `session-id-0602` | Transcript and code scroll stability | Likely preserves scroll/layout requirements if the pivot leaves the transcript `ScrollViewer`, code horizontal `ScrollViewer`, line-height styles, and single code-content owner intact. Parent pointer forwarding is selection-only plumbing, not scroll anchoring. |
| Test impact | `session-id-0601` | Existing/revised tests | Most scroll stability tests should remain relevant. Tests coupled to `TranscriptSelectableTextBlock` or custom pointer behavior need removal/rewrite. Code syntax/line metric tests should locate the content owner by behavior/classes rather than by custom pointer type. |
| Native inline feasibility | `session-id-0600` | Avalonia native inline-rich selection | Native inline-rich `SelectableTextBlock` is likely viable but still needs product/manual proof, especially inside the nested horizontal `ScrollViewer`. Direct subclasses may need `StyleKeyOverride => typeof(SelectableTextBlock)` or an explicit theme to inherit native selection visuals. |

### Syntax highlighting assessment

Verdict: **likely preserved** by the pivot.

Evidence:

- Current `SelectableCodeBlockText.RebuildInlines()` already owns syntax rendering by creating an `InlineCollection`, adding per-token `Run` objects, and setting each `Run.Foreground` from `SyntaxTokenForegroundConverter.BrushFor(...)`.
- The proposed pivot changes the selection base class, not the inline construction algorithm.
- The code block copy button path uses the view item's `Code` value, not the selectable control's selected range, so exact whole-code copy can remain unchanged.
- Existing tests already assert representative keyword/number/string token foregrounds and exact selectable text; they should be retained/retargeted after the base-class change.

Required proof after implementation:

- A rendered code-block test that asserts one content owner with inlines, representative token foregrounds, blank-line/trailing-line fidelity, and no token-per-control fragmentation.
- A whole-code `Copy code` test proving exact `Code` copy still works independently from native selected-text copy.

### Scroll and layout assessment

Verdict: **likely preserved** by the pivot if implementation is narrow.

Evidence:

- Transcript vertical scrolling is owned by `TranscriptScrollViewer` and transcript anchoring code, not by the custom prose/code selection class.
- Code horizontal scrolling is owned by the existing horizontal `ScrollViewer` around the code content. The pivot should keep that shell unchanged.
- Line-height styles apply via `:is(TextBlock).ocaChrome.codeBlockContent` and markdown text classes; those should still match direct `SelectableTextBlock` subclasses.
- Removing parent pointer forwarding should reduce gesture interference rather than increase it.

Required proof after implementation:

- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`.
- Existing/focused tests including `ControlScrollSurfacesReserveScrollbarGutters`, `CodeBlockTextUsesExplicitNonClippingLineMetrics`, `TranscriptAutoFollowsWhenTailCodeBlockExpandsAfterLayout`, `TranscriptOffBottomAppendAndTailResizePreserveOperatorAnchor`, and the huge-mixed bottom/off-bottom scroll tests.
- A rendered wide-code test proving `ScrollViewer.Extent.Width > Viewport.Width`, no wrapping, and horizontal scroll remains available.

### Native selection feasibility caveat

Native inline `SelectableTextBlock` selection is likely, not proven enough for final manual confidence.

- Repo characterization already proves programmatic selection over `SelectableTextBlock` inlines with `Run`/`LineBreak`.
- Manual behavior still must be proven without pre-focusing and without direct `block.Copy()`.
- If a direct subclass is retained for code inlines, apply base selectable styling (`StyleKeyOverride` or explicit theme/style) so selection visuals/context menu behavior match native `SelectableTextBlock`.

### Test rewrite checklist for the pivot

Keep or retarget:

- `FencedCodeBlockRendersOneSelectableOwnerWithInlineSyntaxAndExactSelectableText` as the main syntax/exact-text test, but remove dependence on the custom pointer class.
- `FencedCodeBlockCopyCopiesOnlyCodeContent` for whole-code copy.
- `CodeBlockTextUsesExplicitNonClippingLineMetrics` for line metrics.
- `ControlScrollSurfacesReserveScrollbarGutters` for code horizontal scroll/gutters.
- Existing `Risk=TranscriptScroll` anchoring/bottom-follow tests.

Revise/remove:

- Remove `StandaloneTranscriptSelectableTextBlockSupportsPointerSelectionAcrossInlineLines` with `TranscriptSelectableTextBlock`.
- Revise pointer selection tests so they do not call `block.Focus()` before drag and do not use direct `block.Copy()` as the primary proof.
- Retarget tests away from type checks for `TranscriptSelectableTextBlock`.

Add minimal proof:

- No-prefocus rendered pointer drag for prose island and code block.
- Hit-test/focus proof for the drag start.
- Keyboard `Ctrl+C` selected-copy proof through the window/top-level route.
- Manual smoke, if delegated: normal bubble selection, code block selection, tool-call field selection, copy button, vertical transcript scroll, horizontal code scroll.

## Current Simplified Recommendation

The pivot is expected to preserve syntax highlighting and scroll stability if it is kept narrow: delete custom selection mechanics, return normal prose to native `SelectableTextBlock`, keep code as a syntax-inline adapter over native `SelectableTextBlock`, and leave scroll/layout shells unchanged. The main remaining uncertainty is not syntax or scroll; it is whether native inline-rich code selection inside the horizontal `ScrollViewer` behaves correctly on the desktop. That must be proven with no-prefocus/manual-like tests and, ideally, a manual UI smoke.
