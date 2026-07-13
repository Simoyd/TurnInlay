# Reasoning Lines OpenCode CLI Parity Max-Confidence Plan

## Status

- Phase: corrective launcher isolation and requested muted-gray/text-line alignment polish implemented; Linux/source/headless validation passes, while Windows PowerShell/CMD behavioral proof and fresh operator GUI acceptance remain blocked/manual
- Last updated: 2026-07-12
- Current confidence: high that the current Controls projection/AXAML now provides the requested text grammar, tool-output-muted color, and shared marker/header font metrics for natural text-line alignment, and that the corrected checkout identity plus atomic stamp design removes the concrete cross-checkout contamination seam; Windows execution and live acceptance remain unclaimed
- Next action: run the new non-GUI resolver/CMD tests under Windows PowerShell 5.1, then rerun the same task-worktree Windows launch route and verify the muted-gray aligned row with no legacy `Reasoning trace` chrome
- Human decisions: retain the implemented `Thought`/`Thinking` text and timing grammar, replace the yellow reasoning default with the tool-output muted gray, and vertically align the existing `+`/`-` marker with the header text; do not change glyphs, spacing, rows, or interaction

## Goal

Bring `OpenCodeControl` reasoning rows materially in line with the repo-selected OpenCode CLI/TUI presentation while preserving Avalonia interaction, selection, copy, theming, accessibility, and transcript-scroll contracts.

The target completed-state grammar is:

```text
+ Thought: Investigating diagnostics tool conflict · 13.7s
+ Thought: Researching Avalonia diagnostics API usage · 3.1s
+ Thought: Planning targeted file inspection · 72ms
```

The target expanded grammar is:

```text
- Thought: Investigating diagnostics tool conflict · 13.7s    Copy reasoning
  <!-- -->
```

This replaces repeated generic `> Reasoning trace` labels and the duplicate boxed `Reasoning trace` heading with a title-bearing, duration-aware, compact disclosure line. It does not claim pixel-identical terminal rendering.

## Scope

### In scope

- Preserve one visible reasoning row per normalized `OpenCodeReasoningMessagePart` whose selected-upstream display-cleaned text is non-empty, in source part order before later assistant output.
- Extract the conservative leading bold reasoning summary used by the selected OpenCode TUI and present it in the row header.
- Preserve the remaining reasoning body as expanded selectable content and preserve copy of the full original reasoning text.
- Match selected-upstream display cleanup by removing the literal provider placeholder `[REDACTED]`, trimming the display text, and suppressing a display-cleaned empty part without deleting or rewriting normalized source data.
- Normalize existing upstream reasoning-part `time.start` / `time.end` facts so completed rows can show CLI-formatted duration and live rows can distinguish `Thinking` from settled `Thought`.
- Replace `v` / `>` and generic labeling with the selected CLI's ASCII `-` / `+`, `Thought`, `Thinking`, title, separator, and duration grammar.
- Use a per-control host-overridable reasoning resource whose default matches the local tool-output muted gray and dim only the expanded marker/header without making state color-only.
- Remove the expanded reasoning card's duplicate label and heavy border/background; keep a compact indented body and visible scoped copy action.
- Preserve pointer, Enter/Space, in-memory expansion/focus across streaming and time-only refreshes, bottom-follow pause, transcript order, feature-toggle, capability, and snapshot compatibility behavior.
- Add focused Core, Runtime, Controls, snapshot-tool, accessibility, and scroll/rendering proof.
- Update current transcript/control docs and UI-snapshot target documentation when implementation lands.

### Out of scope

- Changing upstream OpenCode or the selected sidecar artifact.
- Adding a new runtime route, event, capability, provider requirement, or sidecar negotiation path.
- Adding a public thinking-mode selector or changing the existing reasoning feature toggle/capability gate.
- Changing transcript work-boundary/compaction projection, tool/task/todo doodads, assistant output order, composer UI, session menu, DebugHost shell, or Zellij SampleHost shell.
- Persisting volatile reasoning expansion state; reasoning expansion remains intentionally excluded from snapshot presentation-state round trips.
- Hiding, redacting, summarizing, or rewriting reasoning beyond the selected TUI's literal `[REDACTED]` display cleanup and conservative leading-title split.
- Inventing a terminal-spinner glyph or claiming exact animated-spinner parity. The current-scope default is state text plus the normal disclosure affordance; any later spinner/icon proposal requires a refreshed precedent brief.
- Suppressing or redesigning the existing generic inline activity indicator. It remains an established separate session-phase surface and may coexist with an active reasoning row in this scoped change.
- Formal accessibility certification or unauthorized interactive desktop/UI launch.

## Authority Inputs And Evidence

### Selected OpenCode precedent

- Selected upstream commit: `45d95016ce5b96c172b43a531d32415015ba94dd`.
- `upstream/opencode/packages/opencode/src/cli/cmd/tui/routes/session/index.tsx:1583-1681`:
  - removes `[REDACTED]`, trims content, and treats per-part `time.end` as completion;
  - suppresses the row when the cleaned display content is empty;
  - defaults the minimal row collapsed;
  - extracts a title and renders the remainder as the body;
  - renders completed rows as `+ Thought: <title> · <duration>` and expanded rows with `-`;
  - renders active rows as `Thinking` / `Thinking: <title>`;
  - uses warning color, with reduced opacity while open.
- `upstream/opencode/packages/opencode/src/cli/cmd/tui/context/thinking.ts:8-17` and `upstream/opencode/packages/opencode/test/cli/tui/thinking.test.ts:4-35` define and test the conservative leading-bold-title split.
- `upstream/opencode/packages/opencode/src/util/locale.ts:39-59` defines the visible duration formatting used by the screenshots.
- `upstream/opencode/packages/opencode/src/cli/cmd/tui/context/theme/opencode.json:12-22,60-63` maps default dark warning to `#f5a742` and light warning to `#d68c27`.
- Upstream commits `03bb53c38` (`fix(tui): separate thinking header from markdown body`) and `af30b315b` (`fix(tui): restore thinking spinner`) establish that header/body separation and live-vs-settled state are deliberate current behavior.
- `upstream/opencode/packages/core/src/v1/session.ts:109-119` and generated SDK types expose required reasoning `time.start` and optional `time.end`; no upstream protocol change is needed.

### Pre-implementation OpenCodeAvalonia baseline facts

The facts below record the implementation baseline that motivated this plan. They are historical evidence, not claims about the landed work described in the Implementation Record.

- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs:825` currently normalizes only reasoning text and format, so duration and reliable live/settled presentation facts are discarded.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.ProtocolParsing.cs:856-860` parses reasoning text/format but not its nested time object.
- `src/OpenCodeAvalonia.Controls/OpenCodeMessageRenderState.cs:331-337` creates one reasoning block per part in source order; `:689-692` fingerprints text/format only, so a time-only completion update would not repaint without a fingerprint change.
- `src/OpenCodeAvalonia.Controls/OpenCodeTranscriptDetailViewItems.cs:312-360` owns the volatile reasoning disclosure state and copy target.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml:460-482` renders generic `Reasoning trace`, `v` / `>`, then a bordered card with a second `Reasoning trace` label and the raw source text.
- Existing tests protect reasoning-before-output order, collapsed default, copy/expansion infrastructure, bottom-follow pause, presentation-state exclusion, mixed transcript rendering, and dense detail geometry.
- `tools/OpenCodeAvalonia.UiSnapshots` already provides a sanitized headless/Skia control capture route and a scene preparation hook suitable for opening one reasoning disclosure without adding product seams.

## Pre-implementation Gap Summary

This table records the baseline-to-target gap before implementation. The Implementation Record and Status sections are authoritative for the current landed state.

| Concern | Current behavior | Target behavior |
| --- | --- | --- |
| Row identity | Every row says `Reasoning trace` | `Thought` plus extracted title when present |
| Completion timing | Upstream part timing is discarded | Optional normalized start/end and CLI-formatted duration |
| Disclosure glyph | `>` collapsed, `v` expanded | `+` collapsed, `-` expanded |
| Active state | Generic row regardless of per-part lifecycle | `Thinking` when start exists without end; `Thought` otherwise |
| Streaming refresh | Rebuild has no reasoning-specific in-memory state carry-forward | Timing/text refresh preserves expansion and focus by stable reasoning key |
| Expanded content | Duplicated heading inside bordered card; full raw text repeats title | Unboxed indented body with extracted title omitted; full raw copy retained |
| Color | Generic muted transcript text | Host-overridable tool-output-muted reasoning color; expanded header dimmed |
| Repaint trigger | Text/format only | Text, format, and normalized timing facts |
| Visual proof | Mixed snapshot contains a generic collapsed marker only | Dedicated sanitized collapsed/expanded reasoning-line capture at normal and narrow widths |

## UI Affordance Precedent Brief

### External precedent

- The user's supplied target is the OpenCode CLI/TUI itself, not a generic chat application.
- The repo-selected OpenCode implementation uses one compact warning-colored line per reasoning part, `+` and `-` as the disclosure markers, `Thought` for settled content, `Thinking` for active content, a conservatively extracted title, and an optional duration.
- The selected implementation removes the provider placeholder `[REDACTED]`, trims display content, and omits a row whose cleaned display content is empty before title/body projection.
- Expanded content sits below and is indented; it is not wrapped in a separate titled card.
- The selected implementation keeps the row single-line/no-wrap and lets the available terminal width constrain it.

### Design-system icon candidates

- No icon-font, SVG, Fluent icon, emoji, or new asset is selected.
- The chosen markers are the exact ASCII text markers from the target OpenCode TUI: `+` for collapsed and `-` for expanded.
- The existing Avalonia focus visual remains the keyboard-focus affordance; no terminal spinner glyph is introduced in this scope.
- Because the terminal spinner is intentionally excluded, active Avalonia rows use the same literal `+` / `-` disclosure markers as settled rows; this is an explicit local accessibility deviation from the selected TUI.

### Rejected icons, glyphs, and metaphors

- Reject the current `>` / `v`: it preserves generic local disclosure grammar but misses the explicit OpenCode target supplied by the user.
- Reject Unicode triangles, chevrons, lightbulbs, brains, sparkles, and emoji: they invent a visual language absent from the target and can vary by font/platform.
- Reject a guessed spinner-character sequence: the target's spinner implementation is terminal-specific, and a new Avalonia animation/timer is unnecessary for the completed-line outcome.
- Reject a card, callout, or extra header row: it increases density and repeats metadata that the target keeps inline.

### Local constraints

- `OpenCodeControl` owns transcript presentation for one active session; no host-shell change is needed.
- Reasoning remains behind existing capability and feature-toggle gates and remains before assistant output in source-part chronology.
- The disclosure must stay a real focusable `Button`, support pointer plus Enter/Space, expose collapsed/expanded state in automation text, and retain a non-pointer copy path.
- The existing visible `Copy reasoning` action is a current contract and remains visible while expanded even though the terminal target has no equivalent button. It must be a sibling button, never nested inside the disclosure button.
- Opening reasoning must continue to pause transcript auto-follow instead of snapping the operator away.
- Reasoning expansion remains volatile and must not be imported/exported as stable presentation state.
- Stable reasoning keys must still carry volatile expansion and focus through text/timing render replacement, including nested `Working` and compaction detail.
- Text/body selection remains a native selectable island. The row itself is action chrome, not selectable transcript content.
- Use `DynamicResource` for the new reasoning brush so hosts can override it directly in the specific `OpenCodeControl.Resources`; do not claim application/ancestor override precedence, hard-code terminal background, or replace the control's theme.
- At narrow width, keep marker, `Thought`/`Thinking`, and copy action reachable; keep one header line; trim trailing title/duration text rather than adding a second metadata row; expose the full header through tooltip and automation metadata.
- Align the expanded body beneath the first character of `Thought`/`Thinking` using the disclosure padding, fixed marker slot, and content gap rather than an unrelated transcript-lane margin.
- Preserve the current generic inline activity indicator unchanged in this scope. An active snapshot must make any coexistence with `+ Thinking` visible for review rather than silently changing established session-phase behavior.

### Recommended pattern

- Completed/collapsed: `+ Thought: <title> · <duration>`.
- Completed/expanded: a shrinking disclosure `- Thought: <title> · <duration>` plus an expanded-only sibling `Copy reasoning`, followed by an indented muted selectable body.
- Active with trustworthy `start` and no `end`: `+ Thinking` / `+ Thinking: <title>` when collapsed and `- Thinking` / `- Thinking: <title>` when expanded, with no duration; do not invent a spinner glyph.
- Missing title: preserve the selected TUI grammar (`Thought`, `Thought: <duration>`, or active `Thinking`).
- Missing/invalid timing: omit duration rather than estimating it from message/session timestamps. Equal start/end is valid `0ms`; end-before-start is invalid and omitted rather than clamped.
- Title parsing: consume only `**Title**` followed by a blank line or end-of-content; preserve ordinary leading bold prose such as `**Important:** keep this in the body.`
- Display cleanup: remove the literal selected-upstream `[REDACTED]` placeholder and trim before title parsing; omit a cleaned-empty row. Keep full original source in copy payloads for visible rows.
- Expanded body: use the remainder after title extraction; hide the body region when empty; do not show a duplicate heading/card. Keep the native selectable wrapped raw-text body as an intentional Avalonia deviation from the TUI's subtle Markdown code renderer.
- Default color: per-control-overridable reasoning brush matching the local tool-output muted gray `#9AA6B4`; use `0.70` opacity for only the open marker/header, and keep existing muted text for body/copy chrome. The selected CLI warning color remains historical precedent but is superseded by the explicit local visual decision.

### Rejected alternatives

- Keep `Reasoning trace` and only recolor it: misses the title/duration information hierarchy that motivated the request.
- Derive duration from message creation/completion timestamps: one assistant message can contain multiple reasoning parts, so message-level timing is not per-line truth.
- Put title parsing in Runtime: the split is presentation grammar, while Runtime should only normalize protocol timing.
- Replace the normalized reasoning record or make timing positional/required: breaks existing host construction and old snapshot payloads without need.
- Reuse the generic timestamp parser unchanged: reasoning schema timestamps are Unix milliseconds, while the generic helper applies seconds/milliseconds heuristics and can throw on out-of-range values.
- Persist expanded reasoning rows: conflicts with current volatile-state policy and turns a compact transcript preference into durable session state.
- Remove copy to match the CLI exactly: regresses an existing control/accessibility affordance for no business value.
- Suppress the generic inline activity indicator as part of this row-only task: changes an established phase/status contract and broadens the requested scope.

### Accessibility requirements

- The disclosure button's automation name must use the full untrimmed `Thinking` or `Thought` header plus `collapsed`/`expanded`; help text must say that Enter or Space shows/hides reasoning details. Do not include `+` / `-` in the automation name or rely on color/markers alone.
- Enter and Space must toggle the same state as pointer activation and preserve focus.
- `Copy reasoning` remains a separate tab stop/sibling button, has help text stating that it copies complete reasoning including the extracted title, does not toggle the row, and copies the complete original reasoning source.
- The expanded body remains selectable and readable by assistive technology.
- Active/settled state must be visible in text, not color or animation alone.

### Validation plan and status

- Automated structure, keyboard, automation, parser, duration, copy, focus retention, nested-state retention, and scroll tests: passed in focused and risk suites.
- Sanitized headless/Skia snapshots at `900x700` and `360x700`, containing expanded/collapsed completed lines, an active line, a long trimmed title, a title-free body, visible copy, and generic inline-indicator coexistence: generated and visually inspected; passed for captured headless shape.
- Default resource and direct per-control host-override proof: passed by source/headless tests; the updated tool-output-muted default and shared marker/header UI font metrics are covered.
- Focus, body alignment/selection, sibling copy geometry, inline-indicator coexistence, and narrow-width inspection: passed by headless tests and inspected snapshots. Hover/pressed visual acceptance remains covered by existing button style behavior rather than a new golden/manual claim.
- Disabled/selected states: not applicable because the reasoning disclosure has no ordinary disabled/selected product state.
- Interactive desktop/manual visual acceptance: blocked unless explicitly authorized; not run and not claimed.
- Formal accessibility validation: out of scope; not applicable to this implementation plan.

## Defaults And Decisions Made

1. Treat selected OpenCode source plus the user's screenshots as the visual/behavioral precedent; do not generalize from unrelated chat apps.
2. Add nullable `StartedAt` and `CompletedAt` init properties to the existing repo-owned preview `OpenCodeReasoningMessagePart` rather than changing its positional constructor. Existing host callers and old snapshots remain valid.
3. Parse only nested reasoning `time.start` / `time.end` as safe nonnegative Unix milliseconds. Do not reuse the current seconds/milliseconds heuristic unchanged; malformed, fractional, string, negative, or out-of-range timing stays null without dropping the reasoning part. Outer SSE event time is not part-completion time.
4. Merge reasoning text and timing independently: preserve the longest accumulated text; never erase known timing with null; allow a matching active tuple to gain completion; prefer a coherent completed tuple over missing/active timing; and never min/max conflicting tuples or synthesize a start/end pair from unrelated facts.
5. Make reasoning caught-up checks timing-aware as a partial order: refreshed text/format must cover live text/format and every timing fact known live, while a refreshed non-null completion may enrich a live null completion. Audit stale-refresh early returns so timing cannot regress after pending flags clear.
6. Include both timestamps in Controls render fingerprints so an end-time-only update changes `Thinking` to `Thought` and adds duration without another text delta. Carry volatile expansion by existing `ExpansionKey` across block replacement and verify/retain focus; do not make it snapshot-persistent.
7. Keep display cleanup and title/body projection pure and Controls-owned. Remove the selected literal `[REDACTED]` display placeholder, trim, suppress cleaned-empty display, and then match the selected TUI's tested title grammar rather than accepting arbitrary first-line bold text. Preserve normalized/full-source copy data separately.
8. Format durations deterministically with invariant output: integer milliseconds below one second, one decimal second below one minute, floor-based minute/second and hour/minute pairs, and a corrected day/hour pair at 24 hours or more rather than reproducing the selected source's apparent long-duration bug. Equal timestamps show `0ms`; end-before-start omits duration.
9. Treat `StartedAt != null && CompletedAt == null` as active. Use explicit local `+ Thinking` / `- Thinking` disclosure grammar because terminal spinner animation is out of scope. Treat missing timing as unknown/settled `Thought` with no duration so custom sessions and old snapshots do not remain visually “thinking” forever.
10. Keep the existing generic inline activity indicator unchanged even when it coexists with active reasoning. Suppression is a separate established-status behavior change, not required to improve the reasoning lines themselves.
11. Preserve existing full-source copy behavior, feature gate, source order, nested `Working`/compaction behavior, and scroll interaction. Place `Copy reasoning` as an expanded-only sibling control, never inside the disclosure button.
12. Add a dedicated sanitized `control-reasoning-lines` snapshot target rather than relying only on the crowded mixed-transcript fixture. Use the existing scene preparation hook to expand one uniquely identified line without adding a product API.
13. Add normalized timing to the existing internal redacted reasoning diagnostic projection so time parsing/settling is inspectable without exposing provider payloads.
14. No new upstream route/event/capability is required, but implementation newly consumes selected-artifact reasoning timing. Add one current-RID selected-sidecar fake-provider smoke test intended to prove final normalized start/end/duration availability without real credentials; until that exact smoke executes and passes, no artifact proof exists and source/fake-parser tests must not be relabeled as artifact proof.

## Current Plan

### Phase 1 — Normalize per-part timing without breaking existing callers

- Extend `OpenCodeReasoningMessagePart` with nullable init-only `StartedAt` and `CompletedAt`.
- Parse nested `time.start` and `time.end` with a reasoning-specific safe Unix-millisecond path; do not consume outer event emission time or let malformed/out-of-range values reject the message.
- Audit every reasoning live/refresh merge path so the longest safe text and richest valid timing converge together.
- Update caught-up/equality and stale-refresh behavior so a refreshed non-null end is richer than an in-flight null end, while known live timing cannot silently regress to missing route timing.
- Extend internal redacted diagnostics with normalized timing facts.
- Extend snapshot JSON round-trip and Runtime parser/live-update tests for complete, active, missing, negative, fractional, string, out-of-range, outer-event-time, and end-only-update cases.

### Phase 2 — Build a pure Controls-owned reasoning presentation projection

- Project selected-upstream-cleaned display text into conservative `Title`, remaining `BodyText`, lifecycle text, optional `DurationText`, and composed header/automation strings while retaining full original source for copy.
- Match selected upstream title-parser edge cases, including title-only, CRLF, indented body, ordinary bold prose, whitespace-only content, and multiple later bold blocks.
- Match selected duration thresholds with deterministic invariant tests (`0ms`, `72ms`, `999ms`, `1.0s`, `13.7s`, `1m 0s`, `1h 0m`) and use a corrected `1d 0h` long-duration fallback.
- Keep `CopyTarget.Text` equal to the original complete reasoning text, not the displayed body.
- Add timing fields to render-state fingerprints so presentation refreshes on lifecycle-only updates.
- Reconcile same-key reasoning items/blocks so operator expansion and focus survive streaming/timing replacement without entering snapshot presentation state.

### Phase 3 — Replace the generic reasoning card with the CLI-like line

- Add a narrowly named dynamic reasoning brush resource with the local tool-output muted default.
- Change the reasoning header to a one-row grid containing a shrinking disclosure button and an auto-sized expanded-only sibling copy button.
- Use text-line-aligned `+` / `-` sharing the header's UI font metrics, `Thought` / `Thinking`, semibold muted text, ellipsis/no second metadata row, and `0.70` opacity on only the open marker/header.
- Replace `ReasoningDetailBubble` with an unboxed expanded region aligned beneath `Thought`/`Thinking`. Render only non-empty `BodyText`; show no duplicate `Reasoning trace` label.
- Keep the expanded body selectable, muted, wrapped, and separate from action chrome.
- Keep existing detail-toggle handlers so pointer/keyboard behavior and bottom-follow anchoring remain on the proven path.
- Bind full dynamic automation name/help text and tooltip; preserve the separately named/tabbable copy button and ensure copy clicks do not toggle.

### Phase 4 — Prove behavior and visual shape

- Controls projection tests: one row per cleaned-nonempty part, source order, `[REDACTED]`/redacted-only behavior, title/body split, title-only empty-body suppression, no generic duplicate label, duration grammar, active-to-settled transition, missing timing fallback, and full-source copy.
- Controls headless interaction tests: collapsed default, active and settled `+` / `-`, pointer and Enter/Space toggle-once behavior, focus/automation text, sibling copy tab order/non-toggle behavior, selectable-body interaction, direct per-control resource override, and narrow-width single-line/copy bounds.
- Regression tests: reasoning still renders before assistant output; expansion/focus survives streaming and time-only completion; expansion still pauses auto-follow; the same behavior works inside expanded `Working`/compaction detail; volatile reasoning keys remain excluded from snapshot presentation-state persistence.
- Runtime tests: route and SSE part parsing preserve start/end; outer event time is ignored; delta, pending, and stale-refresh reconciliation preserve longer text plus richer completion timing.
- Core tests: additive timing JSON round trip and old timing-free JSON compatibility.
- Current-RID selected-sidecar smoke: use the existing fake OpenAI-compatible provider path to emit reasoning content and assert a final normalized reasoning part has selected-artifact timing; no external provider account is needed. After integrating root `dev`, this smoke provisioned the selected artifact and passed `1/1`.
- Snapshot tool: add a sanitized `control-reasoning-lines` fixture with expanded/collapsed completed lines, an active line, long-title trimming, a title-free body, visible copy, and no real provider/path/session data; capture `900x700` and `360x700`, verify both manifest entries/dimensions, and inspect both PNGs.

### Phase 5 — Update durable truth and validate

- Update `docs/reference/transcript-projection.md` with `Thought`/`Thinking`, title split, duration, body, copy, and volatile expansion semantics.
- Update `docs/reference/control-contract.md` and `docs/architecture/current-state.md` to replace generic dense `Reasoning trace` wording with the implemented CLI-like reasoning-line behavior.
- Update `docs/playbooks/ui-snapshot-vision.md` for the new sanitized target.
- Keep `plans/README.md` routed to this plan while it is current.
- Run exact changed tests first, then `Risk=TranscriptRendering`, `Risk=TranscriptScroll`, `Risk=ControlRichSurface`, the exact new `Risk=RuntimeSidecar` smoke through the sidecar-aware helper, and `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- Run the dedicated headless snapshot command at normal and narrow widths and inspect the PNGs. Do not launch DebugHost, Zellij SampleHost, or any GUI without exact authorization.
- Keep proof tiers distinct: parser fixtures prove normalization; the passed selected-sidecar smoke proves selected-artifact emission/intake through the local fake-provider route; headless tests prove Avalonia structure/interaction; inspected PNGs prove only captured headless visual shape; and real-provider/desktop parity remains manual and unclaimed.

## Acceptance Criteria

- Completed titled reasoning parts render `+ Thought: <title> · <duration>` when collapsed and `- Thought: <title> · <duration>` when expanded.
- Active reasoning with valid start/no end renders `+ Thinking[: <title>]` or `- Thinking[: <title>]` with no duration; a time-only completion update changes it to `Thought` and adds duration without another text delta.
- Multiple display-cleaned non-empty reasoning parts remain multiple compact rows in original message-part order; `[REDACTED]`-only/empty parts do not create blank rows, and generic repeated `Reasoning trace` labels are absent.
- The selected conservative title parser removes only the leading summary title from the displayed body; ordinary leading bold prose remains body content.
- Missing/malformed timing does not hide a non-empty row or fabricate duration; equal start/end renders `0ms`, inverted timing omits duration, and timing-free custom/session snapshot data renders settled `Thought` with no duration.
- Streaming/refresh reconciliation preserves longest text plus richest coherent timing, and a timing/text update does not collapse or defocus a same-key reasoning disclosure.
- Expanded content is aligned below `Thought`/`Thinking`, indented and unboxed, has no duplicate heading, remains selectable without toggling the row, and preserves full original copy through a visible sibling `Copy reasoning` action.
- Collapsed/expanded and active/settled state is communicated through text and automation, not color alone.
- Pointer, Enter, and Space each toggle disclosure once without losing focus or the existing transcript-detail/bottom-follow behavior; Tab reaches the sibling copy action while expanded.
- Reasoning remains before later assistant output, remains feature/capability gated, and remains volatile/non-persisted.
- The reasoning color is a dynamic direct-per-control host-overridable resource; the tool-output-muted default `#9AA6B4`, host override, shared marker/header UI font metrics, and marker/header-only `0.70` open opacity are covered without changing the whole theme.
- Existing generic inline activity-indicator behavior remains unchanged and any active-row coexistence is visible in the dedicated fixture rather than silently suppressed.
- Normal- and narrow-width sanitized headless snapshots show compact completed/active lines without a duplicate card/header, clipped copy action, or extra metadata row.
- Relevant focused, fast, `Risk=TranscriptRendering`, `Risk=TranscriptScroll`, and `Risk=ControlRichSurface` tests pass for source handoff. The exact selected-artifact reasoning smoke also passes through the sidecar-aware helper.
- Product docs describe only behavior actually implemented and validated; no pixel-perfect CLI, manual desktop, provider, or formal accessibility claim is made without corresponding evidence.

## Validation Strategy

### Focused automated proof

- Core contract serialization tests for additive timing and timing-free compatibility.
- Runtime fake-server/parser tests for strict nested Unix-millisecond parsing, outer-event-time rejection, and live/pending/stale-refresh merge convergence.
- Selected current-RID custom-sidecar smoke with a local fake provider proves selected-artifact reasoning timing intake and passed `1/1` after root integration supplied the authorized frozen-build repair and selected fork commit.
- Controls pure/view-item tests for display cleanup, title/body, duration, header strings, automation strings, diagnostics, expansion carry-forward, and full copy payload.
- Avalonia headless tests for visual-tree structure, one-line header layout, disclosure interaction, focus/keyboard, sibling copy behavior, selection, resource override, and body/card removal.
- Existing exact reasoning order and scroll-anchor tests, updated only where labels/geometry intentionally change.

### Required implementation commands

```bash
dotnet test tests/OpenCodeAvalonia.Core.Tests/OpenCodeAvalonia.Core.Tests.csproj --filter "FullyQualifiedName~ReasoningTimingRoundTripsWithoutChangingPositionalConstruction|FullyQualifiedName~TimingFreeReasoningJsonRemainsCompatible" -m:1
dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~ReasoningRouteParsingAcceptsOnlySafeNestedUnixMilliseconds|FullyQualifiedName~ReasoningSseAndStaleRefreshPreserveLongestTextAndRicherTiming|FullyQualifiedName~ReasoningPendingCompletionSurvivesCaughtUpStaleRefreshTimingConflicts|FullyQualifiedName~ReasoningTimingSurvivesSessionSnapshotExportAndImport" -m:1
dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Reasoning|FullyQualifiedName~ReasoningTraceRendersBeforeAssistantOutput|FullyQualifiedName~ReasoningTraceExpansionPausesTranscriptAutoFollow" -m:1
dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering" -m:1
dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll" -m:1
dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -m:1
bash scripts/run-slow-tests-with-sidecar.sh --filter "FullyQualifiedName~CustomSidecarArtifactNormalizesReasoningPartTimingFromFakeProvider"
dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1
dotnet run --project tools/OpenCodeAvalonia.UiSnapshots -- --out .ui-snapshots --only control-reasoning-lines --sizes 900x700,360x700
git diff --check
```

The commands above contain the exact implemented test names. Preserve the selected-artifact smoke tags `Speed=Slow` and `Risk=RuntimeSidecar`. Inspect the snapshot manifest, both successful entries/pixel dimensions, and both PNGs; generation alone is not visual acceptance.

### Manual proof

- Interactive Windows/default-theme review with a real provider reasoning trace is manual/operator-owned and requires explicit launch authorization.
- If provided later, capture an explicit acceptance checkpoint for collapsed density, expanded-body alignment, live-to-settled transition, duration, keyboard focus, and narrow pane behavior.

## Planning Validation Record

- `git diff --check`: passed for the plan/index changes.
- Conflict-marker and stale pending-review wording scans: passed.
- Plan structure review: passed for explicit human-decision status, five lane identifiers/scopes, source-backed UI Affordance Precedent Brief, flat done ledger, required eight-column Manual Blocker And Bypass Ledger, acceptance criteria, proof tiers, and separate implementation boundary.
- Historical planning-lane product build/tests/snapshots: not applicable and not run in that read-only planning lane. The later implementation evidence is recorded separately below and supersedes this as current validation status.
- Interactive desktop/provider/manual proof: not run and explicitly unclaimed.

## Implementation Record

### Post-live regression investigation and corrective scope

- Operator live evidence on 2026-07-12 failed the intended visual acceptance: the actual conversation showed the new `+`/`-` marker combined with the legacy hard-coded `Reasoning trace` header, bordered duplicate body heading, and old copy layout. This is not an accepted CLI-like reasoning row.
- Deep read-only root-cause lane `session-id-0292` traced the complete Runtime-to-Control path and found no alternate reasoning item/template route in the current candidate. Current `OpenCodeControl.axaml` contains one `HeaderText`-bound disclosure with an unboxed `BodyText`; the legacy hard-coded labels/card no longer exist in candidate source. The hybrid screenshot therefore proves that the live process loaded compiled UI from a different or mixed source state.
- The concrete contamination seam is the Windows launchers' global `%TEMP%\OpenCodeAvalonia\dotnet-artifacts\run-windows` and `debug-windows` roots. Every protected-root/task-worktree build uses identical project names and pivots, so `--artifacts-path` shares both generated `obj`/compiled AXAML and final `bin` output across checkouts. `scripts/open-opencode-dev.ps1` also consumes the same global run-windows output.
- Updated UI-precedent lane `session-id-0291` confirms that `+`/`-` remains the selected settled-row OpenCode CLI precedent only as part of the complete single-row `Thought`/`Thinking`, title/duration, unboxed-body structure. Merely replacing legacy chevrons is explicitly rejected.
- Corrective scope is launcher/build provenance, not another Controls template: derive a stable Windows-local artifact root from canonical checkout identity, use it consistently in `run-windows.cmd`, `debug-windows.cmd`, and the source-dev launcher consumer, and fail closed if an artifact-root identity stamp disagrees. Do not add another reasoning wrapper, fallback `Reasoning trace` label, duplicate template, or host/sample override.
- Required corrective proof: static launcher tests must show distinct roots for distinct checkout identities and one shared resolver across launch/consumer routes; existing real-Control headless reasoning tests and snapshots must remain green; the selected-artifact reasoning timing smoke and fast suite must remain green. Actual Windows GUI acceptance remains operator-owned and must be rerun from the task worktree-scoped output before live acceptance is claimed.
- Corrective implementation: `scripts/resolve-windows-dev-artifact-root.ps1` derives a 16-hex checkout key from a canonical identity that unifies WSL UNC server aliases and distro case while preserving case-sensitive Linux path segments; local Windows identities remain case-insensitive and mapped-drive aliases fail closed in favor of stable UNC input. Each route lives under `%TEMP%\OpenCodeAvalonia\dotnet-artifacts\<checkout-key>\<route>`, with a fail-closed atomically published `.checkout-root` stamp. Both Windows GUI launchers and both source-dev provider wrappers use that resolver; no Controls UI source was layered or reverted.
- Pre-review corrective validation passed: focused launcher/provenance tests `4/4`; focused production-Control reasoning/template tests `4/4`; combined `Risk=TranscriptRendering|Risk=TranscriptScroll|Risk=ControlRichSurface` union `138/138`; selected current-RID artifact reasoning smoke `1/1`; and `Speed!=Slow` solution run Core `18/18`, Runtime `1092` passed plus one Windows-only skip, Controls `490/490`, DebugHost `84/84`, Zellij SampleHost `318/318`, and LSP broker `13/13`. Headless reasoning snapshots captured and were inspected at exact `900x700` and `360x700`; both show the intended single `Thought`/`Thinking` rows, title/duration, sibling copy, and unboxed body with no visible `Reasoning trace` legacy chrome. Windows PowerShell/CMD resolver execution was not run because the agent environment is Linux and has no PowerShell executable; GUI launch was separately not run because it is operator-owned and was not authorized.
- Cumulative review `session-id-0287` found no Controls/UI defect but rejected provisional commit `d7b01ff` for three launcher mechanisms: `[Console]::Out` did not feed an in-process PowerShell caller, uppercasing the whole WSL path conflated case-distinct Linux worktrees, and direct final-stamp creation could expose an empty/partial stamp. The correction now emits on the success pipeline, canonicalizes `\\wsl$`/`\\wsl.localhost` aliases while preserving Linux path case, rejects mapped-drive aliases in favor of stable UNC identity, compares canonical stamps ordinally, and publishes a fully written temporary stamp through non-overwriting same-directory `File.Move`.
- Three Windows-only behavioral tests now cover direct/pipeline/CMD capture, checkout separation, WSL alias equivalence plus Linux case distinction, concurrent first publication, orphan temporary files, corrupt stamps, stamp-as-directory, and artifact-root-as-file. Their source compiles and the Linux run reports the intended `3` Windows skips; they remain blocked/not run behaviorally until a Windows PowerShell 5.1 validator executes them.
- Post-review final Linux validation passed `Speed!=Slow`: Core `18/18`, Runtime `1092` passed with the three new Windows resolver tests plus one pre-existing Windows junction test skipped, Controls `490/490`, DebugHost `84/84`, Zellij SampleHost `318/318`, and LSP broker `13/13`. This source/build proof does not relabel the skipped Windows tests or operator GUI route as passed.
- Targeted remediation review `session-id-0287` found IR-01 through IR-04 resolved in source with no new high/medium mechanism. Its only remaining finding was stale plan handoff wording; this final docs follow-up records correction commit `55d1542` and retains Windows CLI/GUI proof as blocked rather than pending source work.
- Follow-up UI Affordance Precedent Brief `session-id-0286` retained the established one-row `+`/`-` disclosure and direct host override, selected the tool-header muted `#9AA6B4` local precedent over the earlier CLI warning color, and selected centered marker/header alignment over baseline nudges or font/spacing changes.
- Follow-up visual implementation changes only the default `OpenCodeControlReasoningBrush` and the two existing header TextBlocks. Focused layout/resource proof passed `1/1`, all reasoning tests passed `25/25`, matching `Risk=TranscriptRendering|Risk=ControlRichSurface` tests passed `120/120`, and the full `Speed!=Slow` solution run passed Core `18/18`, Runtime `1092` passed with four Windows-only skips, Controls `490/490`, DebugHost `84/84`, Zellij SampleHost `318/318`, and LSP broker `13/13`. Updated `900x700` and `360x700` snapshots captured at exact dimensions and were inspected: both show muted-gray rows, centered disclosure markers, preserved narrow trimming/copy layout, and no new chrome. Interactive desktop validation was not run because it remains operator-owned and was not authorized.
- Operator follow-up screenshot evidence rejected box-centering as sufficient: the marker remained optically high relative to lowercase header text. Refreshed UI Affordance Precedent Brief `session-id-0284` identified the real metric split—the marker forced `Cascadia Mono` while the header inherited the UI font—and selected one shared font family/size over a DPI-sensitive margin/transform nudge or a broader single-TextBlock rewrite.
- The correction removes only the marker's local monospace font so marker and header inherit the same UI font metrics while retaining the fixed marker slot, gap, color, opacity, trimming, and interaction. Focused alignment proof passed `1/1`, all reasoning tests passed `25/25`, matching `Risk=TranscriptRendering|Risk=ControlRichSurface` tests passed `120/120`, and the full `Speed!=Slow` solution run passed Core `18/18`, Runtime `1092` passed with four Windows-only skips, Controls `490/490`, DebugHost `84/84`, Zellij SampleHost `318/318`, and LSP broker `13/13`. Updated exact-size `900x700` and `360x700` headless snapshots were inspected and show the marker using the same natural text line as the header; Windows desktop acceptance remains operator-owned and unclaimed.
- Authorized closeout fetched `origin/dev` at `4e8656e`, detected divergence, and merged it as `297920c`. The only content conflict was `docs/playbooks/test-selection.md`; resolution preserves incoming sidecar-aware risk-test policy and this task's checkout-keyed Windows artifact path. Incoming selected upstream commit `41d309a55549038fe99669670735ffda34584d79` is published on `origin/avalonia/workflow-policy-streamline` and the task submodule is clean/aligned.
- The first pre-commit integrated fast run failed `12` Runtime provenance/package tests because those tests intentionally inspect `HEAD:upstream/opencode` while the merge gitlink was not yet committed; this was a Git-state proof failure, not accepted product behavior. After freezing merge commit `297920c`, the exact affected group passed `143/143`, the full fast suite passed Core `18/18`, Runtime `1092` passed with four Windows-only skips, Controls `490/490`, DebugHost `84/84`, Zellij SampleHost `318/318`, and LSP broker `13/13`, and the sidecar-aware combined risk run passed RuntimeSidecar `53/53` plus Controls TranscriptRendering/ControlRichSurface `120/120` against the newly provisioned selected artifact with zero build warnings/errors.

- Core timing contract: `OpenCodeReasoningMessagePart` retains its positional constructor and adds nullable init-only `StartedAt`/`CompletedAt`; focused round-trip and timing-free compatibility tests passed.
- Runtime: nested strict Unix-millisecond parsing, fail-soft malformed handling, timing-aware caught-up checks, independent longest-text/richest-timing merge, pending/stale preservation, missing-part stale preservation, and normalized redacted diagnostic timing are implemented. Focused route/SSE/pending/stale tests passed.
- Controls: display cleanup/title/body/duration projection, timing fingerprints, volatile same-key expansion retention including nested `Working`/compaction detail, focus restoration, CLI-like sibling-action AXAML, accessibility metadata, dynamic reasoning resource, and scoped full-source copy are implemented. Focused Controls reasoning tests passed `23/23`.
- Snapshot tooling: `control-reasoning-lines` is implemented without a product API. The `900x700` and `360x700` entries captured at exact dimensions and both PNGs were inspected; completed/active rows, title trimming, title-free expanded body, visible sibling copy, and generic inline activity coexistence were visible without clipping or a duplicate reasoning card/header.
- Selected-artifact proof source: `CustomSidecarArtifactNormalizesReasoningPartTimingFromFakeProvider` is added with `Speed=Slow` and `Risk=RuntimeSidecar`; it uses the existing selected-artifact/local fake OpenAI-compatible provider path and needs no credentials or fake product route/capability.
- Durable docs: transcript projection, control contract, current state, and UI snapshot vision docs now describe the implemented behavior and bounded proof tiers.
- DevTools lane: both sample hosts reference `AvaloniaUI.DiagnosticsSupport 2.2.3` and use exactly one DEBUG-only `.WithDeveloperTools()` builder attachment route. The initial mandatory migration checklist asked for both `.WithDeveloperTools()` and `AttachDeveloperTools()`, but DiagnosticsSupport 2.2.3 runtime inspection/review found that dual attachment throws and current official documentation presents those APIs as alternatives. The unsafe second attachment was intentionally not retained because it would break Debug startup. Release startup does not attach diagnostics, and `docs/decisions/2026-07-10-avalonia-devtools-debug-support.md` records the safety exception and supersedes the historical blanket rejection; the plan does not claim every original checklist wiring item was simultaneously satisfied.
- Earlier implementation validation passed focused Core `2/2`, focused Runtime `2/2`, focused Controls `23/23`, `Risk=TranscriptRendering` `102/102`, `Risk=TranscriptScroll` `18/18`, `Risk=ControlRichSurface` `38/38`, and an earlier fast solution run of Core `18/18`, Runtime `615/615`, Controls `488/488`, DebugHost `84/84`, Zellij SampleHost `318/318`, and LSP broker `13/13`; targeted Runtime-tests and snapshot-tool builds, `git diff --check`, and headless snapshot generation/inspection also passed. These counts are historical pre-follow-up evidence, not the final validation state.
- Earlier DevTools-lane evidence retained for chronology: one still-earlier full fast run had a transient Controls diagnostic timing failure, its exact rerun passed, and the then-current Controls fast project passed `468/468`. A later pre-follow-up Controls fast project passed `488/488`; neither is labeled as the final current-state run.
- Historical pre-follow-up fast-suite detail: Core `18/18`, Runtime `615/615`, Controls `488/488`, DebugHost `84/84`, and LSP broker `13/13` passed; Zellij SampleHost had one unrelated Avalonia Headless dispatcher-ownership failure in `AllActiveSubagentPanelsSwitchToFixedRecentRestartsRetainedInFlightStaleCloseSlot`, whose exact rerun passed `1/1`, followed by a complete Zellij fast-project pass `318/318`.
- Final follow-up validation passed after stale-refresh, source-ordinal, role-aware focus, presentation-state, real pointer/Tab/clipboard/coordinate, snapshot-preparation, and DevTools single-route corrections: focused Core `2/2`; focused Runtime `4/4`; focused Controls reasoning `25/25`; `Risk=TranscriptRendering` `102/102`; `Risk=ControlRichSurface` `38/38`; `Risk=TranscriptScroll` `18/18`; Runtime/Controls/UI-snapshot focused builds; and Debug/Release builds of both sample hosts with sidecar provisioning explicitly disabled. The final fast solution run passed Core `18/18`, Runtime `617/617`, Controls `490/490`, DebugHost `84/84`, and LSP broker `13/13`; Zellij had one transient Avalonia Headless dispatcher-ownership failure in `WindowCloseCancelsQueuedAddPaneStartupBeforeStart`, whose exact rerun passed `1/1`, followed by a complete Zellij fast-project pass `318/318`. The first ordinary DebugHost build attempt was blocked by the known missing/provenance-invalid sidecar provisioning path before the source-only build was rerun with `OpenCodeAvaloniaEnsureDevSidecar=false`; it is not artifact proof.
- Historical pre-merge blocker: the exact sidecar-aware reasoning smoke initially reached Bun `1.3.14` and selected upstream commit `45d95016ce5b96c172b43a531d32415015ba94dd`, then provisioning failed at `bun install --frozen-lockfile --ignore-scripts` because mutable `github:anomalyco/ghostty-web#main` resolution had moved. No bypass was used. Root `dev` later supplied the separately authorized frozen-build repair and selected fork commit `737a16a012f4c08a5234e00b2d77ac1fd883fccf`; after merging root `dev` as `20280ab`, the selected artifact built successfully and the exact smoke passed `1/1`.
- Validation not run/out of scope: interactive DebugHost/Zellij/Windows GUI, real external-provider session, desktop visual acceptance, and formal accessibility validation. No interactive application was launched.
- Completion-review docs follow-up: active-plan baseline labels, proof-tier wording, validation chronology, DevTools checklist exception, control resource contract, status, done ledger, and blocker ledger were reconciled. Docs-focused `git diff --check`, edited-Markdown conflict-marker scans, and targeted stale-wording scans passed; product builds/tests were not run for this wording-only follow-up and are not applicable to these documentation edits.
- Independent final review passed with no high/medium findings: Runtime `session-id-0309`, Avalonia/UI `session-id-0308`, and completion/docs/handoff `session-id-0307`. At review time they retained selected-artifact proof as the sole blocker. Blocker triage `session-id-0306` confirmed mutable `ghostty-web#main` resolution drift that this task did not cause; the later authorized root work repaired it.
- Independent final validation `session-id-0305` passed focused Core `2/2`, focused Runtime `4/4`, Controls reasoning/order/scroll `25/25`, `Risk=TranscriptRendering` `102/102`, `Risk=TranscriptScroll` `18/18`, `Risk=ControlRichSurface` `38/38`, and the final `Speed!=Slow` solution run `1540/1540` (Core `18`, Runtime `617`, Controls `490`, DebugHost `84`, Zellij SampleHost `318`, LSP broker `13`). Debug and Release builds of both sample hosts with sidecar staging disabled passed with zero warnings/errors. Dedicated `900x700` and `360x700` snapshots were generated at exact dimensions and independently accepted for the captured headless scope. Global `avdt`/package/API/DEBUG-only DevTools checks, diff/check, conflict/TODO/placeholder/unmerged scans, and upstream cleanliness/gitlink alignment at `45d95016ce5b96c172b43a531d32415015ba94dd` passed.
- The same independent validation historically attempted the exact selected-artifact smoke and was blocked before test execution; no bypass was used. Post-merge validation on `20280ab` passed the full `Speed!=Slow` solution run with Core `18/18`, Runtime `1091` passed plus one Windows-only skip, Controls `490/490`, DebugHost `84/84`, Zellij SampleHost `318/318`, and LSP broker `13/13`. The sidecar-aware helper then built the selected current-RID artifact from fork commit `737a16a012f4c08a5234e00b2d77ac1fd883fccf` and the exact `CustomSidecarArtifactNormalizesReasoningPartTimingFromFakeProvider` smoke passed `1/1`. GUI/manual desktop, real external-provider, and formal-accessibility proof remain unclaimed and out of scope.

## Max-Confidence Review Record

Five read-only `investigate`/xhigh review lanes completed on 2026-07-10. No lane edited files or ran builds/tests/formatters.

| Lane | Task/session | Owned lens | Material contribution |
| --- | --- | --- | --- |
| Selected CLI precedent | `session-id-0318` | Exact user outcome and selected OpenCode TUI grammar/history | Clarified `[REDACTED]` cleanup/empty suppression, active spinner deviation, `0.60` upstream opacity, active-indicator coexistence, and the upstream long-duration defect |
| Core/Runtime timing | `session-id-0317` | Contract shape, strict parsing, streaming/stale-refresh convergence, snapshots, artifact proof | Required strict Unix-millisecond parsing, monotonic text/timing merge, timing-aware caught-up checks, diagnostic facts, and selected-artifact smoke |
| Controls/Avalonia architecture | `session-id-0316` | View-item/block lifecycle, AXAML, resources, bindings, handlers, focus, nested projection, snapshots | Found timing-repaint expansion/focus loss risk, sibling-copy requirement, reflection-binding convention, direct per-control resource override scope, and nested/detail proof needs |
| UX/accessibility/precedent | `session-id-0315` | Affordance brief, density, contrast, focus, automation, selection, narrow width | Set explicit active `+`/`-`, body/copy alignment, exact automation behavior, `0.70` local contrast default, and richer normal/narrow snapshot contents |
| Validation/docs/handoff | `session-id-0314` | Proof tiers, risk suites, docs, ledgers, durable handoff | Added `Risk=ControlRichSurface`, expansion/copy/selection/narrow regressions, exact plan docs, required ledger shape, and index/commit closeout checks |

Parent synthesis:

- All lanes agreed that the title-bearing compact `Thought` direction is source-backed and that no human product decision is needed.
- The plan now treats reasoning-part timing as strict Unix milliseconds and requires independent longest-text/richest-timing reconciliation; this resolves the largest hidden Runtime correctness risk.
- The plan now explicitly preserves volatile expansion and focus through timing-triggered render replacement, including nested detail, without changing snapshot persistence.
- The plan now uses sibling disclosure/copy buttons, full accessibility metadata, body alignment derived from the marker slot, and direct per-control resource override proof.
- Reviewers disagreed on redacted-only visibility. The parent chose the exact selected-upstream default: clean the literal placeholder and suppress display-cleaned empty rows rather than preserve meaningless placeholder-only chrome.
- Reviewers disagreed on suppressing the generic inline `Thinking` card. The parent chose the smaller current-scope default: leave the established session-phase indicator unchanged and expose coexistence in the active snapshot fixture.
- Reviewers disagreed on exact upstream `0.60` versus accessible local open opacity. The parent chose `0.70` for normal-text contrast while retaining the same warning-color/dim-open intent.
- Reviewers disagreed on live sidecar necessity. The planning synthesis selected one narrow selected-current-RID fake-provider smoke in addition to parser/source proof; no real credentials are required. Its post-merge execution passed `1/1` against the selected built artifact.
- Negative/inverted duration is omitted rather than fabricated as `0ms`; equal timestamps remain valid `0ms`. The selected source's apparent 24-hour formatter defect is not copied.

## Human Decisions

The user explicitly retained the implemented `Thought`/`Thinking` text and timing grammar, replaced the yellow default with the same muted gray used by tool-output headers, and requested vertical alignment of the existing `+`/`-` marker without changing glyphs, rows, spacing, or interaction.

## Gaps, Concerns, And Blockers

- No implementation-blocking product or architecture decision remains.
- Interactive manual UI validation is unavailable without explicit authorization and must not be implied by headless tests, the selected-sidecar smoke, or snapshots.
- A real external-provider reasoning trace is not required for current scope. Selected-artifact fake-provider timing intake is proven, while final real-provider/desktop visual parity remains unclaimed.
- No artifact blocker remains. Retain fail-soft no-duration behavior; do not infer duration or broaden sidecar negotiation.
- No credentials, provider account, or external production change is required for the completed current scope.

## Implementation Handoff

- Source implementation has run in the assigned exclusive worktree using this plan's frozen defaults; do not reopen or broaden the completed product choices during independent review.
- Root `dev` was merged into the task branch as `20280ab`; the authorized frozen-build repair and selected fork gitlink resolved the historical selected-artifact blocker.
- Do not add iconography, spinner animation, extra rows/cards, a public thinking-mode toggle, persisted reasoning expansion, sample-shell behavior, or a sample orchestration layer while addressing validation findings.
- Interactive GUI, real-provider, and formal-accessibility proof remain manual/out of scope unless separately authorized.
- Durable handoff now includes implementation commit `976bba6`, root-integration commit `20280ab`, initial checkout-isolation commit `d7b01ff`, and reviewed identity/pipeline/atomic-publication correction commit `55d1542`.

## Done Ledger

- [x] Re-read repo authority after resume and establish the protected-root/task-worktree mode.
- [x] Create exclusive task worktree `reasoning-cli-parity-plan` on `ai/reasoning-cli-parity-plan` from fetched `origin/dev`.
- [x] Audit current Core, Runtime, Controls, tests, docs, and UI snapshot tooling.
- [x] Audit the repo-selected OpenCode reasoning header, summary parser, timing schema, duration formatter, theme, tests, and relevant history.
- [x] Record the source-backed UI Affordance Precedent Brief.
- [x] Draft the initial current-scope implementation and validation plan.
- [x] Complete five read-only max-confidence review lanes.
- [x] Synthesize material findings and resolve defaultable disagreements.
- [x] Record explicit human-decision status and remaining blockers.
- [x] Freeze the plan as ready for a separate implementation prompt.
- [x] Validate plan/index Markdown and prepare the durable task-branch commit handoff.
- [x] Reconcile the conflicting DevTools checklist through the documented safety exception: one DEBUG-only `.WithDeveloperTools()` route per sample, no unsafe second attachment, and a superseding durable decision.
- [x] Implement Core reasoning timing contracts and compatibility tests.
- [x] Implement Runtime strict parsing, diagnostics, timing-aware reconciliation, pending/stale preservation, and focused tests.
- [x] Implement Controls display projection, duration grammar, cleanup, fingerprints, volatile/nested state retention, and focus restoration.
- [x] Implement the sibling-action CLI-like reasoning AXAML/resource/accessibility surface without spinner/card/sample-shell changes.
- [x] Add focused Controls structure/interaction/resource/narrow/copy/selection/order/state tests and update affected density/order assertions.
- [x] Add the selected-artifact fake-provider reasoning timing smoke source with required tags and no credentials/product shim.
- [x] Add and inspect the dedicated normal/narrow `control-reasoning-lines` snapshot target.
- [x] Update the four required current docs and this implementation record.
- [x] Run focused, risk, fast, snapshot, and diff-check validation and record exact results.
- [x] Record the selected-artifact provisioning blocker without bypassing frozen-lockfile or upstream scope.
- [x] Reconcile completion-review documentation, validation chronology, DevTools checklist safety exception, and current handoff/blocker wording.
- [x] Complete independent final Runtime, Avalonia/UI, completion/docs, and blocker-triage review lanes; record their session IDs and no-high/medium-finding verdicts.
- [x] Complete independent source/headless validation and record exact focused, risk, fast-suite, sample-build, snapshot, DevTools, Git, and upstream-alignment evidence.
- [x] Classify the exact selected-artifact smoke as blocked before execution with no bypass or artifact-proof claim.
- [x] Finalize the intended staged file set for the repo-required local task-branch handoff commit; report the resulting commit hash externally without push or merge.
- [x] Merge protected-root `dev` into the task branch, preserve the reasoning and DevTools truths in the sole documentation conflict, and align the submodule to published fork commit `737a16a012f4c08a5234e00b2d77ac1fd883fccf`.
- [x] Validate merge commit `20280ab` with the full fast suite and the exact selected-artifact reasoning timing smoke; the historical artifact blocker is resolved without bypass.
- [x] Record the failed operator live UI evidence and complete deep Runtime-to-AXAML root-cause plus refreshed UI-precedent lanes.
- [x] Isolate Windows launcher and source-dev consumer artifacts by checkout identity, add fail-closed provenance, and add regression tests.
- [x] Rerun focused launcher/Controls tests, risk suites, reasoning snapshots, selected-artifact smoke, and the full fast suite on the corrective candidate.
- [x] Complete cumulative cross-platform launcher review and fix every accepted P1 source/design/test/docs finding.
- [x] Commit the reviewed corrective candidate at `55d1542`; request Windows non-GUI plus fresh operator GUI validation from the task-worktree-scoped output.
- [x] Apply the explicit muted-gray reasoning-header decision, center the existing disclosure marker/header, update focused proof/docs, and inspect normal/narrow headless snapshots.
- [x] Correct the insufficient box-centering attempt by sharing marker/header UI font metrics, refresh precedent and focused proof, and re-inspect normal/narrow headless snapshots.
- [x] Integrate current `origin/dev`, resolve the sole docs conflict without losing checkout-keyed artifact guidance, align the published selected upstream gitlink, and validate the final integrated commit with exact-failure, fast, and sidecar-aware matching-risk suites.

## Manual Blocker And Bypass Ledger

Manual blocker/bypass ledger: operator live UI acceptance failed because the Windows launch route could reuse cross-checkout compiled artifacts; corrective source implementation and Linux/source proof are complete with no bypass. Windows PowerShell/CMD behavioral tests and fresh desktop acceptance are blocked pending operator/Windows execution; real-provider and formal-accessibility evidence remain out of scope and unclaimed.

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Interactive desktop visual acceptance | Correct live muted-gray `Thought`/`Thinking` row, text-line-aligned marker, artifact identity, density, and focus in the real Windows host | Operator rerun of the same task-worktree Windows launch route after checkout-scoped artifact isolation lands | Repo policy forbids agent-run GUI launch without exact authorization; the supplied screenshots prove the prior live route and first box-centering attempt failed | Deterministic headless tests plus inspected sanitized PNGs remain supplemental and cannot replace launch-artifact proof | User supplied failed live evidence, retained the muted text, and clarified Notepad-style lowercase text-line alignment | Shared-font correction and automated validation passed; fresh Windows GUI acceptance blocked pending operator rerun | Run the same Windows route from this task worktree and verify muted-gray text-line-aligned rows with no visible `Reasoning trace` legacy chrome |
| Windows resolver/CMD behavior | Direct, pipeline, and `for /f` output capture; WSL alias/case identity; atomic stamp races and corruption handling | Windows PowerShell 5.1 and `cmd.exe` execution of `WindowsDevArtifactResolverTests` | The agent environment is Linux and has no PowerShell executable; GUI launch authorization does not supply a Windows CLI executor | Static source assertions and Linux compilation are supplemental only; the three Windows tests skip rather than fake execution | No bypass accepted | Blocked/not run on Windows; source compiles and Linux reports three expected skips | Run the Runtime test project on Windows with `FullyQualifiedName~WindowsDevArtifactResolverTests` before claiming Windows launcher proof |
| Real external-provider reasoning trace | Real-provider visual parity claim | Provider/account plus operator-run reasoning session | Current scope does not require a provider session and agents must not read/use credentials | Selected fake-provider artifact proof exists, but no fallback is accepted as real-provider proof | Not requested in the current implementation/handoff scope | Out of scope; unclaimed | Keep handoff wording bounded; record real-provider evidence only through a later explicit checkpoint |
| Formal accessibility validation | Formal accessibility/conformance claim | Post-RC specialist/manual assistive-technology validation | Current repo posture defers formal validation | Automated keyboard, automation metadata, focus, selection, and contrast checks only | Not needed for current scope | Out of scope; unclaimed | Preserve the post-RC formal-validation route |
| Selected current-RID sidecar artifact | Artifact-backed reasoning timing intake | Repo-selected artifact provisioned by the implementation validation helper | Historical mutable dependency drift blocked the first attempt; authorized root work later supplied canonical frozen-build normalization and fork commit `737a16a012f4c08a5234e00b2d77ac1fd883fccf` | No bypass used; the normal sidecar-aware helper built and verified the selected artifact | Resolved through the user-requested root merge | Passed; exact planned smoke ran `1/1` | Preserve the selected gitlink/provenance and normal frozen-build route |
| DevTools migration checklist conflict | Debug sample startup safety and migration-policy integrity | Durable safety exception from the initial checklist requirement to retain both `.WithDeveloperTools()` and `AttachDeveloperTools()` | DiagnosticsSupport 2.2.3 runtime inspection/review found dual attachment throws; current official docs present the APIs as alternatives | Keep one DEBUG-only `.WithDeveloperTools()` route and intentionally omit the unsafe second attachment; do not claim simultaneous checklist wiring | Resolved by `docs/decisions/2026-07-10-avalonia-devtools-debug-support.md` | Resolved for current scope; Debug/Release source builds passed with provisioning disabled | Preserve the single-route decision unless a later package/API change supplies contrary validated evidence |
| Credentials/secrets or upstream mutation | None | None | No credentials required; the upstream change arrived through the authorized root merge | None | Not needed | Clear | Continue without credentials or new upstream changes |
