# Rich Markdown Link Ctrl-Click Fix Plan

## Status

- Phase: implementation pass complete / awaiting coordinator review
- Last updated: 2026-06-01
- Current confidence: medium-high
- Next action: coordinator review, optional manual desktop smoke, then commit/handoff if accepted.

## Goal

Make accepted inline Markdown links open on the documented modifier-click path while preserving native text selection:

- Windows/Linux: `Ctrl+click` opens the link.
- macOS: `Cmd+click` opens the link.
- Plain click/drag keeps selecting text and never opens.
- Open continues to route through `LinkOpenRequested` -> `OpenCodeControl.OnRichProseLinkOpenRequested` -> `ExternalOpenRequested` / `HostBridge`.

## Scope

- Fix modifier-click activation for inline links rendered by `SelectableRichProseText`.
- Keep native Avalonia `SelectableTextBlock` selection, top-level `Run` inlines, and owner-level link spans.
- Add regression tests that reproduce the likely real-desktop failure shape rather than only the ideal no-selection headless click path.
- Update docs/plan ledger only if implementation changes documented behavior or validation state.

## Out Of Scope

- No WebView/HTML renderer, third-party Markdown control, Avalonia Pro Markdown control, `TextBox` replacement, overlay, pointer forwarding, global selection engine, or synthetic selection range.
- No activation of raw HTML, images, Mermaid, math, unsafe links, unsupported fallback surfaces, or arbitrary external targets.
- No sample-host/runtime behavior changes unless required to preserve the existing host-routed open path.
- No agent-run manual desktop UI launch unless explicitly authorized for that exact smoke.

## Authority Inputs

- User report after `bdb9db7`: selection works, but Ctrl-click links does not open.
- `src/OpenCodeAvalonia.Controls/SelectableRichProseText.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Transcript.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.SelectableTextBlockCharacterization.cs`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptRendering.cs`
- Existing rich selection plan: `plans/2026-06-01-markdown-rich-selection-completion-plan.md`
- High-reasoning read-only investigation lane `session-id-0557`.
- Corrective high-reasoning read-only investigation lane `session-id-0556` after user clarified that a no-movement Ctrl-click still fails.

## Current Evidence

### Most likely root cause

The current link hit test is too strict and may not match real desktop text hit testing even when the mouse does not move. `SelectableRichProseText` records `_pressedLink` only when `TryGetLinkAt(e.GetPosition(this))` succeeds on pointer press, then requires the same strict lookup again on release:

- `src/OpenCodeAvalonia.Controls/SelectableRichProseText.cs:59-93`
- `src/OpenCodeAvalonia.Controls/SelectableRichProseText.cs:254-279`

`TryGetLinkAt` only accepts exact `TextLayout.HitTestTextRange(...).Any(rect.Contains(point))` glyph rectangles. A stationary visible click can still fail if native selection/text hit testing maps the click to the link while the exact rectangle containment test rejects the point due to glyph bounds, underline/edge clicks, inter-character space, wrapping, DPI rounding, padding/coordinate origin differences, or text-layout geometry that is narrower than the practical clickable text shape.

### Secondary risk

Desktop modifier reporting may not match the idealized headless test path. The release gate requires `Control` on Windows/Linux or `Meta` on macOS from press or release event modifiers:

- `src/OpenCodeAvalonia.Controls/SelectableRichProseText.cs:76`
- `src/OpenCodeAvalonia.Controls/SelectableRichProseText.cs:281-285`

The existing tests force `RawInputModifiers.Control`; they do not prove that real desktop pointer events carry the expected modifier in the same way.

### Demoted risk

`SelectableRichProseText.OnPointerReleased` also opens only when `SelectedText` is empty after `base.OnPointerReleased(e)` runs:

- `src/OpenCodeAvalonia.Controls/SelectableRichProseText.cs:70-93`

That remains a real hardening target for pre-existing selection, retry, and double-click edge cases, but it is no longer treated as the main explanation for the user's clarified no-movement failure. With no movement and no pre-existing selection, native `SelectableTextBlock` should usually leave `SelectedText` empty, so an earlier activation guard is more likely failing.

### Existing tests are too idealized

Current tests prove an ideal headless route, but not the likely real-desktop shape:

- `SelectableRichProseTextCtrlClickOpensExactlyOnceAndCtrlDragDoesNotOpen` clicks without jitter and does not simulate a pre-existing or click-created selection.
- More importantly for the clarified user report, its click point is selected by `GetValidatedGlyphPoint`, which is derived from the same `TextLayout.HitTestTextRange` rectangles used by production hit testing. This validates the implementation's geometry assumption rather than a real desktop click that native selection accepts.
- `RichMarkdownLinkCtrlClickRoutesThroughExternalOpenEventAndHostBridgeExactlyOnce` proves the routing path only after the rich owner raises `LinkOpenRequested`.
- Manual desktop modifier-click proof was explicitly not run in the rich-selection completion work.

## Fix Plan

1. Replace strict rectangle-only link hit testing with text-position-based link resolution.
   - Resolve the click to the nearest/native text position using the same text-layout coordinate basis as `SelectableTextBlock` selection.
   - Confirm the resolved character offset belongs to the candidate link span before activating.
   - Keep fail-closed behavior for blank trailing/leading line space and wrong-link press/release.
   - If a geometry tolerance is used, constrain it to the link line/row and same link span so blank far-right line space still fails closed.

2. Add a narrow diagnostic guard for desktop modifier uncertainty if implementation tests still cannot reproduce the desktop failure.
   - Keep the documented platform modifier gate: `Ctrl` on Windows/Linux, `Cmd`/`Meta` on macOS.
   - If manual proof still fails after text-position hit testing, instrument or inspect which release predicate fails: pressed link, release link, modifier, initial button, selected text, or host route.

3. Replace `SelectedText` as the link-open veto.
   - Keep the same-link press/release requirement.
   - Keep the left-button requirement.
   - Keep the platform modifier requirement.
   - Keep or refine `ClickDragTolerance` as the click-vs-drag guard.
   - Do not suppress a valid modifier-click merely because native selection currently contains text.
   - Treat this as hardening and edge-case cleanup, not the primary no-movement failure fix.

4. Track click-vs-drag explicitly in `SelectableRichProseText`.
   - Record the press point and pressed link as today.
   - Treat movement beyond tolerance as drag/select and do not open.
   - Treat same-link press/release within tolerance as activation when the modifier is present, even if `SelectedText` is non-empty.
   - Preserve plain click/drag selection behavior by requiring the modifier for open.

5. Keep existing host routing unchanged.
   - `SelectableRichProseText` raises `LinkOpenRequested`.
   - `OpenCodeControl.OnRichProseLinkOpenRequested` continues to call `OpenExternalRequestAsync`.
   - `ExternalOpenRequested`, `HostBridge.OpenExternalAsync`, and `MessageInvoked("open-external")` remain the observable path.

## Test Plan

Add or update tests before/with the fix:

1. Direct rich owner: stationary modifier-click opens exactly once using a click point resolved by native text-position hit testing, not a point manufactured from the production `HitTestTextRange` rectangle API.

2. Direct rich owner: visually on-link click points near link text edges or inter-character areas open only when the resolved character offset belongs to the link span.
   - Include a negative case for blank trailing line space that must not open.

3. Direct rich owner: padded or otherwise offset `SelectableRichProseText` still opens when clicking visually on the link.

4. Direct rich owner: modifier-click opens even when `SelectedText` is already non-empty.
   - Arrange a `SelectableRichProseText` with an inline link.
   - Create/select text first or otherwise leave `SelectedText` non-empty.
   - Ctrl-click the same link within tolerance.
   - Assert exactly one `LinkOpenRequested`.

5. Direct rich owner: tiny movement within tolerance opens; movement beyond tolerance does not.
   - This covers real mouse jitter without allowing drag-open regressions, but it is not the primary user-reported failure.

6. Full `OpenCodeControl`: stationary modifier-click rich Markdown link routes through `ExternalOpenRequested`, `HostBridge.OpenExternalAsync`, and `MessageInvoked("open-external")` exactly once after the direct-owner fix.

7. Regression guard: plain click and plain drag on link text do not open.

8. Context-menu open/copy remains covered separately to prove target/routing works independent of pointer activation.

## Validation Strategy

Implementation validation should run:

- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- `git diff --check`
- changed-file conflict-marker scan

Manual/operator validation, if desired:

- In the desktop app, verify selecting link text still works.
- Verify plain click does not open.
- Verify `Ctrl+click` on Windows/Linux or `Cmd+click` on macOS opens the target once.
- Verify drag-select with modifier held does not open.

## Human Decisions

None. The safe default is to preserve native selection and existing host-routed open semantics while fixing link hit resolution and hardening release guards locally inside `SelectableRichProseText`.

## Gaps, Concerns, And Blockers

- Read-only investigation cannot conclusively separate strict link hit testing from desktop modifier reporting without a desktop event trace. The clarified no-movement report makes strict hit-test/coordinate mismatch the leading local-code candidate and demotes `SelectedText` suppression to a secondary hardening target.
- If text-position hit resolution plus release-guard hardening still does not open links in manual smoke, next diagnosis should instrument or inspect which predicate fails: pressed link, release link, modifier, initial button, selected text, or host route.
- No blocker to implementation identified.

## Acceptance Criteria

- User can select inline link text normally.
- User can modifier-click an accepted inline Markdown link and observe the existing external-open path.
- Plain click/drag does not open links.
- Modifier-drag beyond tolerance does not open links.
- Blank line space near a link does not open the nearest link.
- Tests cover stationary no-movement modifier-click, text-position-based click points, pre-existing/non-empty selection, and small pointer jitter cases.

## Lifecycle Ledger

- 2026-06-01: Created plan after user reported selection works but Ctrl-click link open does not. Read-only high-reasoning investigation identified `SelectedText` release-time veto as the most likely root cause and strict glyph hit testing as a secondary risk.
- 2026-06-01: Updated after user clarified that no-movement Ctrl-click still fails. Corrective xhigh investigation `session-id-0556` revised the likely cause: strict link hit testing / coordinate mismatch is the primary local-code candidate; desktop modifier reporting is a secondary candidate; `SelectedText` suppression remains a hardening target but is not the main no-movement explanation.
- 2026-06-01: Implemented local `SelectableRichProseText` fix: link activation now resolves pointer hits through `TextLayout.HitTestPoint` text positions with explicit text-line width/vertical guards, still requires same-link press/release plus platform modifier plus drag tolerance, and no longer uses `SelectedText` as the release-time veto. Updated direct-owner and full-control tests to use text-position click points instead of only `HitTestTextRange` glyph rectangles; added guards for pre-existing selection, within-tolerance movement, modifier-drag, plain drag, duplicate wrapped links, and blank trailing line space.
- 2026-06-01: Validation evidence from implementation pass: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=ControlRichSurface"` passed (13 tests); `dotnet build OpenCodeAvalonia.sln` passed after rerunning sequentially; `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"` passed (46 matching controls tests); `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` passed (15 matching controls tests); `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed (all fast suites); `git diff --check` passed; changed-file conflict-marker scan found no markers. An earlier parallel validation attempt produced transient file-lock errors and was superseded by the sequential pass results.

## Manual Blocker And Bypass Ledger

- Manual desktop proof: not run in this planning pass. Implementation can proceed with headless regression tests; operator desktop smoke remains optional unless explicitly requested.
- Manual desktop proof: not run in the implementation pass; no GUI/sample-host/manual UI command was launched.
