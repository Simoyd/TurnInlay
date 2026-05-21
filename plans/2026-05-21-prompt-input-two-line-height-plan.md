# Prompt Input Two-Line Height Plan

Date: 2026-05-21

## Status

- Phase: plan-only artifact requested by the user; implementation is intentionally not started in this task.
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-prompt-input-height-plan`
- Branch: `ai/prompt-input-height-plan`
- Current confidence: High on target seams after inspecting the current composer XAML/resources/styles/tests; medium on exact numeric constants until a headless layout measurement confirms Avalonia 12 `TextBox` line metrics on this environment.
- Next action if implementation is authorized later: adjust only the reusable control composer sizing resources/XAML and update the existing headless composer layout tests.

## User Request

Make the prompt input default to two visible lines high while keeping the same pixel-perfect vertical feel shown in the screenshot: one pixel of perceived space at the top and one pixel at the bottom. Also reduce the prompt input maximum so it starts scrolling after seven lines instead of the current taller limit. The user explicitly requested a Markdown plan and said not to implement.

## Scope

- Plan the reusable `OpenCodeControl` prompt composer input height change under `src/OpenCodeAvalonia.Controls`.
- Target the prompt editor only: `TextBox#ComposerTextBox` and its resource-backed line height, padding, top trim, minimum height, and maximum height.
- Preserve current composer actions, action-row layout, command suggestions, pending approval/question cards, attachments, runtime/session behavior, public contracts, and sample-host behavior.
- Preserve the current local composer text vertical alignment work unless measurement proves the exact constants must be adjusted together.

## Non-Goals

- No implementation in this task.
- No app/UI launch, manual smoke, screenshot capture, or Windows GUI validation from this agent lane.
- No public API, runtime/session, sidecar, provider/account, sample-host, or host-shell behavior changes.
- No broad `TextBox` restyle; all changes should remain local to `TextBox#ComposerTextBox`.
- No rewrite of `ComposerPromptLayoutPanel` unless implementation-time proof shows the panel, not the `TextBox`, is forcing the wrong measured height.

## Current Evidence

- Prompt editor location: `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`, `TextBox x:Name="ComposerTextBox"` at the composer action row.
- Current prompt cap: `ComposerTextBox MaxHeight="180"`, which is roughly nine `20px` text lines and is why scrolling starts later than the requested seven-line cap.
- Current prompt minimum: `MinHeight="{DynamicResource OpenCodeControlComposerTextBoxMinHeight}"`, with `OpenCodeControlComposerTextBoxMinHeight=0`, so the empty editor currently collapses to the one-line Avalonia template/content height.
- Current text metrics:
  - `OpenCodeControlComposerTextBoxLineHeight=20`
  - `OpenCodeControlComposerTextBoxPadding=3,0,3,2`
  - `OpenCodeControlComposerTextPresenterTopTrim=-1`
  - `TextBox#ComposerTextBox` font size `15`
- Current pixel-trim tests already assert the composer-specific line height, padding, placeholder cap, and `-1` presenter/placeholder transform in `ComposerOneLinePromptDoesNotConsumeTwoRows`.
- Current multiline expansion test `ComposerPromptDefaultsToOneLineAndExpandsInWideLayout` asserts the old one-line baseline and `MaxHeight <= 180 + 1`; this is the main test that should be updated for the new two-line/seven-line behavior.

## Planned Implementation Approach

1. Keep the existing vertical text trim as the baseline.
   - Preserve `OpenCodeControlComposerTextBoxPadding=3,0,3,2` unless headless measurement shows the requested one-pixel bottom feel requires a paired one-pixel adjustment.
   - Preserve `OpenCodeControlComposerTextPresenterTopTrim=-1` for both `TextPresenter#PART_TextPresenter` and `TextBlock#PART_Placeholder` unless measured two-line and seven-line states prove it causes clipping.
   - Do not add positive top padding to create height; that would reintroduce the top gap the recent top-trim work removed.
2. Replace the hard-coded `MaxHeight="180"` with a resource-backed seven-line cap.
   - Preferred formula for an implementation-time measured constant: `heightFor(n lines) = measuredOneLineOuterTextBoxHeight + ((n - 1) * OpenCodeControlComposerTextBoxLineHeight)`.
   - With the current expected one-line outer height near `22px` and line height `20px`, the likely two-line minimum is about `42px` and the likely seven-line cap is about `142px`.
   - Do not commit these numbers blindly; first confirm actual `Bounds.Height` in the headless composer test and keep a small tolerance for font/template metrics.
3. Make the two-line default explicit.
   - Set `OpenCodeControlComposerTextBoxMinHeight` to the measured two-line target rather than leaving it at `0`.
   - If Avalonia 12 `TextBox` exposes reliable `MinLines`/`MaxLines` properties and headless proof shows they preserve the existing pixel trim, prefer those line-count properties with resource-backed constants; otherwise use explicit resource-backed `MinHeight`/`MaxHeight` values because the current behavior is already governed by height constraints.
4. Keep scrolling behavior a direct consequence of the seven-line cap.
   - Confirm an eight-line prompt does not increase the `ComposerTextBox` beyond the seven-line cap within tolerance.
   - Only add or adjust a composer-local vertical scroll visibility setting if the seven-line `MaxHeight` cap alone does not produce the expected internal `TextBox` scrolling behavior.
5. Leave composer layout panel logic unchanged by default.
   - `ComposerPromptLayoutPanel` already measures the prompt with infinite height and uses the prompt `DesiredSize.Height`; the line cap should come from the prompt editor, not custom panel math.
   - Revisit the panel only if the measured `DesiredSize` ignores the intended `TextBox` cap.

## Pixel-Perfect Acceptance Criteria

- Empty prompt, placeholder prompt, and one-line typed prompt all reserve two visible text lines of input space by default.
- The perceived top and bottom insets remain matched to the current screenshot intent: no new visible top gap, no descender clipping, and the same trimmed text/placeholder vertical placement strategy as the current one-line prompt.
- Seven lines are visible without growing beyond the seven-line cap; the eighth line scrolls internally instead of expanding the composer.
- The seven-line cap is lower than the current `180px` cap and is derived from the measured two-line/line-height formula, not a loose visual guess.
- Attach, agent/run-target selectors, Stop/Send placement, compact/narrow rail behavior, suggestions, attachments, and pending interaction cards keep their existing layout behavior.
- The change stays under `src/OpenCodeAvalonia.Controls` and matching `tests/OpenCodeAvalonia.Controls.Tests` only, unless implementation evidence proves a docs update is required.

## Test Plan For Later Implementation

- Update existing headless controls tests rather than adding screenshot-only proof:
  - Rename or update `ComposerOneLinePromptDoesNotConsumeTwoRows` so it asserts two-line default height while still proving `Padding.Top=0`, `Padding.Bottom=2`, `OpenCodeControlComposerTextPresenterTopTrim=-1`, placeholder/text-presenter transform, and no clipping against the prompt bottom inset.
  - Rename or update `ComposerPromptDefaultsToOneLineAndExpandsInWideLayout` to assert the two-line baseline, multiline growth, and seven-line cap.
  - Add explicit seven/eight-line assertions: seven-line text should fit at or below the computed cap, and eight-line text should not grow meaningfully beyond that cap.
  - Keep the wide-layout action-row assertions that Stop/Send remain below the prompt in wide layout.
  - Keep or rerun compact/narrow composer tests proving primary actions remain bottom-aligned beside expanded prompt content.
- Focused validation command for the implementation slice:
  - `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerOneLinePrompt|FullyQualifiedName~ComposerPromptDefaults|FullyQualifiedName~ComposerCompactRail|FullyQualifiedName~ComposerReadySurface"`
- Risk validation when product code changes:
  - `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`
- Normal code-write validation after implementation:
  - `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false`
  - `git diff --check`
  - conflict-marker scan over edited `*.cs`, `*.axaml`, and `*.md` files.
- Manual visual validation remains optional/operator-owned unless explicitly delegated; it should compare a two-line empty prompt and a seven-line prompt at the screenshot width against the one-pixel top/bottom intent.

## Plan-Only Validation

- passed: `git diff --check`
- passed: conflict-marker scan over `plans/**/*.md` found no unresolved conflict markers.
- not applicable: product build/tests for this plan-only task because product code, tests, contracts, build files, runtime behavior, and samples are intentionally unchanged.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Read repo instructions and load worktree workflow | Complete | `AGENTS.md` instructions were available in context and `worktree-flow` was loaded before write work. |
| Create exclusive task worktree | Complete | Created `/home/operator/source/repos/worktrees/OpenCodeAvalonia-prompt-input-height-plan` on `ai/prompt-input-height-plan` from `origin/dev`. |
| Inspect current composer sizing seams | Complete | Reviewed `OpenCodeControl.axaml`, `OpenCodeControl.Styles.axaml`, `OpenCodeControl.Resources.axaml`, `ComposerPromptLayoutPanel`, and existing composer tests. |
| Add plan-only artifact | Complete | This file records requested scope, non-goals, current evidence, implementation approach, acceptance criteria, tests, validation, and blocker ledger. |
| Link plan from plan index | Complete | `plans/README.md` routes prompt input two-line default and seven-line cap work to this plan. |
| Implement prompt input height change | Not started | Explicitly forbidden by the user's plan-only request. |
| Commit plan-only handoff | Complete | Included in the local task-branch handoff commit created for this plan-only work. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Implementation authorization | Actual UI behavior change | User approval to implement after reviewing this plan | The user explicitly said “do not implement” | Stop at plan-only artifact and local commit | User requested plan only | Clear for this task; implementation blocked until later authorization | Await a separate implementation request. |
| Exact subjective screenshot match | Final pixel-feel acceptance against supplied screenshot | Optional manual/screenshot review after implementation | Headless tests prove geometry but cannot fully prove subjective pixel preference | Use resource-backed measured line heights and preserve current trim/padding; request/operator-run manual visual check if needed | Screenshot supplied as directional target | Non-blocking for plan; future implementation should record manual result if performed | During implementation, prove geometry headlessly and report manual visual validation as not run unless explicitly delegated. |
