# Transcript Selection Regression Investigation

## Status

- Phase: simplified native-selection pivot implemented in this worktree; independent review/validation passed and local task-branch handoff is current scope.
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
| Ran max-confidence review on simplified pivot | Done | Five read-only `investigate` lanes reviewed product scope, architecture/surface area, syntax/scroll preservation, validation strategy, and UX/input risk. Synthesis recorded below. |
| Implemented simplified native-selection pivot | Done | Deleted `TranscriptSelectableTextBlock`, removed parent bubble pointer forwarding, rendered safe prose with native `SelectableTextBlock`, and kept `SelectableCodeBlockText` as a direct native `SelectableTextBlock` syntax-inline adapter. |
| Updated selection regression tests | Done | Prose/code pointer-selection tests no longer pre-focus or use direct `Copy()` as proof; they assert hit target, native focus, selected text, and keyboard `Ctrl+C` clipboard copy. |
| Updated current docs and plan routing | Done | `docs/architecture/current-state.md`, `docs/reference/transcript-projection.md`, and `plans/README.md` now describe the native-selection pivot and manual validation caveat. |
| Ran implementation self-check validation | Done | `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering"`, `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`, and `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed. |

## Manual Blocker And Bypass Ledger

| Blocker or bypass | Status | Current handling |
| --- | --- | --- |
| Manual desktop proof | Not run after fix | User previously confirmed manual selection failed for normal prose/code bubbles and worked for tool-call fields. The implementation lane did not launch GUI/manual smoke; manual desktop drag-selection, visible highlight, and `Ctrl+C` remain operator validation caveats. |
| Runtime fix | Implemented locally, handoff commit authorized | Source/tests/docs changed in the assigned worktree only. Current scope authorizes the required local task-branch commit and still excludes push/merge/cleanup. |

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

## Pre-Fix Rendering Evidence

- Before the native-selection pivot, normal safe prose rendered as custom `controls:TranscriptSelectableTextBlock` at `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml:328`.
- Before the native-selection pivot, fenced code blocks rendered as custom `controls:SelectableCodeBlockText` at `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml:346`.
- Before the native-selection pivot, `SelectableCodeBlockText` derived from `TranscriptSelectableTextBlock`, so code and normal prose shared the custom selection path (`src/OpenCodeAvalonia.Controls/SelectableCodeBlockText.cs:7`).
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

## Max-Confidence Review Of Simplified Pivot

User request: run max confidence before implementing the simplified pivot. This review remains pre-implementation; no product code was changed in this lane.

| Lane | Session | Lens | Key finding |
| --- | --- | --- | --- |
| Product/scope | `session-id-0599` | User-visible behavior and boundaries | Proceed with the simplified pivot. It removes the custom path affecting the failing prose/code surfaces while keeping the native `SelectableTextBlock` path that user evidence shows works for tool-call fields. No human decision is needed before implementation. |
| Architecture/surface area | `session-id-0598` | Minimal coherent implementation shape | Delete the custom selection host and parent forwarding. Keep `SelectableCodeBlockText` only as an inline syntax adapter. Consider simplifying `SelectableProseIsland` away as a separate enum by representing coalesced safe prose as a normal paragraph render item. |
| Syntax and scroll | `session-id-0597` | Syntax highlighting and scroll stability | No true blocker found. Syntax is preserved if inline rebuilding remains unchanged. Scroll stability is preserved if the transcript `ScrollViewer`, code horizontal `ScrollViewer`, no-wrap code content, line-height resources, and single code owner stay intact. |
| Validation | `session-id-0596` | Tests that avoid previous false positives | Delete the custom-control test, remove pre-focus from pointer helpers, prove no-prefocus hit target/focus, use keyboard `Ctrl+C`, and keep syntax/copy/line-metric/scroll tests. Manual desktop proof remains the strongest final evidence. |
| UX/input risk | `session-id-0595` | Hit targets, keyboard copy, selection visuals, touch/scroll | Native defaults are sufficient for drag starting on selectable controls. Removing parent forwarding narrows selection start from whole bubble to selectable bounds; keep transparent hit areas and prove selection brush/focus. Context menu and touch gestures are not guaranteed unless explicitly scoped. |

### Human Decisions

None before implementation.

Contingent decisions only if implementation proof fails:

- If native inline-rich code selection inside the horizontal `ScrollViewer` cannot be made to work while preserving syntax highlighting, stop and ask before accepting a more complex custom selection host or dropping syntax highlighting.
- If the user expects drag selection to start from empty bubble padding/chrome rather than from selectable text/control bounds, confirm that as a UX requirement before reintroducing any parent forwarding or larger hit-area mechanism.
- If right-click context-menu copy or touch/mobile selection gestures are required, confirm scope separately; the simplified plan targets mouse drag plus keyboard copy.

### Max-Confidence Defaults Locked For Implementation

- Proceed with the simplified pivot as the first fix attempt.
- Use native `SelectableTextBlock` as the selection engine for normal prose and code wherever possible.
- Delete `TranscriptSelectableTextBlock`, its custom hit testing, and parent bubble pointer forwarding.
- Keep safe prose coalescing, but do not keep a custom prose selection control.
- Prefer simplifying the render model by representing coalesced safe prose as a normal paragraph render item if that does not obscure diagnostics/tests; keep a separate internal marker only if it materially improves clarity.
- Keep `SelectableCodeBlockText` as a direct `SelectableTextBlock` subclass that owns only `Code`, `CodeLines`, and syntax-colored `Inlines`.
- Add `StyleKeyOverride => typeof(SelectableTextBlock)` or an equivalent explicit theme/style for the code subclass unless implementation proof shows native selection visuals are already inherited correctly. This is a styling safeguard, not custom selection behavior.
- Preserve `Copy code` as exact whole-code copy from `OpenCodeTextBlockViewItem.Code`; selected-text copy remains native selectable-owner behavior.
- Preserve existing selection boundaries: no cross-bubble selection, no prose-to-code selection, no selection through links/buttons/toggles/action chrome.

### Required Validation Shape

Automated proof after implementation should include:

1. Source invariant checks in tests or review: no `TranscriptSelectableTextBlock`, no parent selection forwarding handlers on `TranscriptTextBlock`, no `_activeTranscriptSelectable*` state, prose uses native `SelectableTextBlock`, code derives directly from native `SelectableTextBlock`.
2. Rendered prose no-prefocus pointer drag: start via top-level mouse input, prove `InputHitTest` reaches the selectable owner or expected child, prove focus/keyboard route, prove non-empty multi-line selected text, and prove `Ctrl+C` copies the selected subset.
3. Rendered code no-prefocus pointer drag inside the real fenced-code horizontal `ScrollViewer`, with the same hit/focus/keyboard-copy proof and selected text spanning at least two code lines.
4. Syntax tests: one code content owner, inline `Run`/`LineBreak` content, representative keyword/number/string foregrounds, blank/trailing-line fidelity, no token-per-control fragmentation.
5. Copy tests: `Copy code` button still copies exact whole code and is independent of selected-range copy.
6. Scroll/layout tests: `Risk=TranscriptScroll`, `ControlScrollSurfacesReserveScrollbarGutters`, code line metrics, wide-code `Extent.Width > Viewport.Width`, transcript anchoring/bottom-follow tests, and `Speed!=Slow`.
7. Manual smoke if delegated/provided: normal bubble drag selection, fenced code drag selection, expanded tool-call field selection remains working, visible highlight, `Ctrl+C`, `Copy code`, transcript vertical scroll, code horizontal scroll.

### Remaining Risks

- Native inline-rich `SelectableTextBlock` selection inside the nested horizontal code `ScrollViewer` remains the only material technical unknown.
- Desktop/manual feel remains unproven until manual smoke or equivalent UI proof, because this exact issue escaped headless tests once already.
- If implementation removes parent forwarding, selection may no longer start from empty bubble padding; that is acceptable under current scope, but should not be hidden if users expect whole-bubble hit targets.
- Native `SelectableTextBlock` context-menu behavior is not guaranteed by this plan. Keyboard `Ctrl+C` is the required selected-copy path unless context-menu copy is explicitly promoted.

### Max-Confidence Verdict

The simplified pivot is the highest-confidence next move. It is smaller, more reversible, closer to Avalonia-native behavior, and directly explains the observed split between working tool-call selection and broken normal/code bubble selection. Syntax highlighting and scroll stability should be preserved by keeping inline rendering and scroll shells unchanged; the follow-up implementation must prove native manual-like selection with no-prefocus hit/focus/keyboard-copy tests and should not claim final desktop confidence without manual UI proof or an explicit manual-proof caveat.
