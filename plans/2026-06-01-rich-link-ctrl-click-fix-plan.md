# Rich Markdown Link Ctrl-Click Fix Plan

## Status

- Phase: planning / investigation complete
- Last updated: 2026-06-01
- Current confidence: medium-high
- Next action: implement a focused `SelectableRichProseText` link-activation fix, then validate with targeted headless tests plus normal transcript risk tests.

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

## Current Evidence

### Most likely root cause

`SelectableRichProseText.OnPointerReleased` opens only when `SelectedText` is empty after `base.OnPointerReleased(e)` runs:

- `src/OpenCodeAvalonia.Controls/SelectableRichProseText.cs:70-93`

That is fragile on real desktop input. Avalonia native selection can leave a non-empty `SelectedText` after a modifier click because of tiny pointer movement, existing selection state, double-click behavior, or platform-specific selection processing. In that case selection still works, but link opening is silently suppressed.

### Secondary risk

`TryGetLinkAt` currently requires the click point to fall inside strict glyph rectangles returned by `TextLayout.HitTestTextRange`:

- `src/OpenCodeAvalonia.Controls/SelectableRichProseText.cs:254-279`

Native text selection may accept nearby positions that this strict rectangle test rejects, especially on underline edges, inter-character gaps, high DPI rounding, or padding-adjacent points. This can produce the same user-visible symptom: selectable link text that will not open on modifier-click.

### Existing tests are too idealized

Current tests prove an ideal headless route, but not the likely real-desktop shape:

- `SelectableRichProseTextCtrlClickOpensExactlyOnceAndCtrlDragDoesNotOpen` clicks without jitter and does not simulate a pre-existing or click-created selection.
- `RichMarkdownLinkCtrlClickRoutesThroughExternalOpenEventAndHostBridgeExactlyOnce` proves the routing path only after the rich owner raises `LinkOpenRequested`.
- Manual desktop modifier-click proof was explicitly not run in the rich-selection completion work.

## Fix Plan

1. Replace `SelectedText` as the link-open veto.
   - Keep the same-link press/release requirement.
   - Keep the left-button requirement.
   - Keep the platform modifier requirement.
   - Keep or refine `ClickDragTolerance` as the click-vs-drag guard.
   - Do not suppress a valid modifier-click merely because native selection currently contains text.

2. Track click-vs-drag explicitly in `SelectableRichProseText`.
   - Record the press point and pressed link as today.
   - Treat movement beyond tolerance as drag/select and do not open.
   - Treat same-link press/release within tolerance as activation when the modifier is present, even if `SelectedText` is non-empty.
   - Preserve plain click/drag selection behavior by requiring the modifier for open.

3. Harden link hit testing without reintroducing wrong-target opens.
   - Keep fail-closed behavior for blank trailing/leading line space.
   - Prefer a text-layout hit position/range check that tolerates normal text-click variance but confirms the resolved character offset belongs to the same link span.
   - If a small geometry tolerance is used, constrain it to the link line/row and same link span so blank far-right line space still fails closed.

4. Keep existing host routing unchanged.
   - `SelectableRichProseText` raises `LinkOpenRequested`.
   - `OpenCodeControl.OnRichProseLinkOpenRequested` continues to call `OpenExternalRequestAsync`.
   - `ExternalOpenRequested`, `HostBridge.OpenExternalAsync`, and `MessageInvoked("open-external")` remain the observable path.

## Test Plan

Add or update tests before/with the fix:

1. Direct rich owner: modifier-click opens even when `SelectedText` is already non-empty.
   - Arrange a `SelectableRichProseText` with an inline link.
   - Create/select text first or otherwise leave `SelectedText` non-empty.
   - Ctrl-click the same link within tolerance.
   - Assert exactly one `LinkOpenRequested`.

2. Direct rich owner: tiny movement within tolerance opens; movement beyond tolerance does not.
   - This covers real mouse jitter without allowing drag-open regressions.

3. Direct rich owner: click near the link text edge opens only when resolved to the link span.
   - Include a negative case for blank trailing line space that must not open.

4. Full `OpenCodeControl`: modifier-click rich Markdown link routes through `ExternalOpenRequested`, `HostBridge.OpenExternalAsync`, and `MessageInvoked("open-external")` exactly once after the direct-owner fix.

5. Regression guard: plain click and plain drag on link text do not open.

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

None. The safe default is to preserve native selection and existing host-routed open semantics while replacing the fragile `SelectedText` veto with explicit movement/same-link activation guards.

## Gaps, Concerns, And Blockers

- Read-only investigation cannot prove whether the live failure is primarily `SelectedText` suppression, strict hit testing, or modifier reporting without a desktop event trace. The plan fixes the first two likely local causes and preserves the existing modifier gate.
- If the fix still does not open links in manual smoke, next diagnosis should instrument or inspect whether desktop `PointerReleasedEventArgs.KeyModifiers` reports `Control`/`Meta` as expected.
- No blocker to implementation identified.

## Acceptance Criteria

- User can select inline link text normally.
- User can modifier-click an accepted inline Markdown link and observe the existing external-open path.
- Plain click/drag does not open links.
- Modifier-drag beyond tolerance does not open links.
- Blank line space near a link does not open the nearest link.
- Tests cover pre-existing/non-empty selection and small pointer jitter cases.

## Lifecycle Ledger

- 2026-06-01: Created plan after user reported selection works but Ctrl-click link open does not. Read-only high-reasoning investigation identified `SelectedText` release-time veto as the most likely root cause and strict glyph hit testing as a secondary risk.

## Manual Blocker And Bypass Ledger

- Manual desktop proof: not run in this planning pass. Implementation can proceed with headless regression tests; operator desktop smoke remains optional unless explicitly requested.
