# Prompt Input Two-Line Height Plan

Date: 2026-05-21

## Status

- Phase: implementation, review-fix, validation, and handoff-scope review are complete; ready for the local task-branch handoff commit.
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-prompt-input-height-plan`
- Branch: `ai/prompt-input-height-plan`
- Current confidence: High after implementation used Avalonia `TextBox.MinLines=2` and `TextBox.MaxLines=7`, preserved the existing line height/padding/top-trim resources, and passed focused headless composer layout proof.
- Next action: create the local task-branch handoff commit if final scope, conflict, secret, and generated-noise checks remain clean.

## User Request

Make the prompt input default to two visible lines high while keeping the same pixel-perfect vertical feel shown in the screenshot: one pixel of perceived space at the top and one pixel at the bottom. Also reduce the prompt input maximum so it starts scrolling after seven lines instead of the current taller limit. The user explicitly requested a Markdown plan and said not to implement.

Later implementation authorization on 2026-05-21 requested implementing this existing plan in the assigned worktree only, with no protected-root edits, no sample/runtime/public API changes, no app/UI launch, and no commit/push/merge/cleanup from this implementation lane.

## Scope

- Plan the reusable `OpenCodeControl` prompt composer input height change under `src/OpenCodeAvalonia.Controls`.
- Target the prompt editor only: `TextBox#ComposerTextBox` and its resource-backed line height, padding, top trim, minimum height, and maximum height.
- Preserve current composer actions, action-row layout, command suggestions, pending approval/question cards, attachments, runtime/session behavior, public contracts, and sample-host behavior.
- Preserve the current local composer text vertical alignment work unless measurement proves the exact constants must be adjusted together.

## Non-Goals

- No app/UI launch, manual smoke, screenshot capture, or Windows GUI validation from this agent lane.
- No public API, runtime/session, sidecar, provider/account, sample-host, or host-shell behavior changes.
- No broad `TextBox` restyle; all changes should remain local to `TextBox#ComposerTextBox`.
- No rewrite of `ComposerPromptLayoutPanel` unless implementation-time proof shows the panel, not the `TextBox`, is forcing the wrong measured height.
- No commit, push, merge, or cleanup from the implementation lane; a separate handoff lane owns commit closeout.

## Implementation Evidence

- Implemented the primary Avalonia line-count seam: `TextBox#ComposerTextBox` now gets resource-backed `MinLines=2` and `MaxLines=7` from `OpenCodeControlComposerTextBoxMinLines` and `OpenCodeControlComposerTextBoxMaxLines`.
- Removed the old inline `MaxHeight=180` cap from the composer prompt and kept `OpenCodeControlComposerTextBoxMinHeight=0` so line-count sizing remains the primary sizing authority.
- Preserved `OpenCodeControlComposerTextBoxLineHeight=20`, `OpenCodeControlComposerTextBoxPadding=3,0,3,2`, and `OpenCodeControlComposerTextPresenterTopTrim=-1`.
- Headless layout proof measured the empty/two-line default at `42px`, derived from two `20px` lines plus `2px` bottom padding.
- Headless layout proof verifies seven controlled short lines reach the derived seven-line cap and eight controlled short lines keep the same height while the internal `TextBox` `ScrollViewer` has extent greater than viewport.

## Pre-Implementation Evidence

- Before implementation, the prompt editor lived in `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` as `TextBox x:Name="ComposerTextBox"` at the composer action row.
- Before implementation, the prompt used `ComposerTextBox MaxHeight="180"`, which was roughly nine `20px` text lines and made scrolling start later than the requested seven-line cap.
- Before implementation, the prompt minimum used `MinHeight="{DynamicResource OpenCodeControlComposerTextBoxMinHeight}"`, with `OpenCodeControlComposerTextBoxMinHeight=0`, so the empty editor collapsed to the one-line Avalonia template/content height.
- Text metrics preserved by the implementation:
  - `OpenCodeControlComposerTextBoxLineHeight=20`
  - `OpenCodeControlComposerTextBoxPadding=3,0,3,2`
  - `OpenCodeControlComposerTextPresenterTopTrim=-1`
  - `TextBox#ComposerTextBox` font size `15`
- Before implementation, pixel-trim coverage lived in `ComposerOneLinePromptDoesNotConsumeTwoRows`; implementation renamed and updated it to `ComposerPromptDefaultsToTwoLinesAndPreservesTextTrim`.
- Before implementation, multiline expansion coverage lived in `ComposerPromptDefaultsToOneLineAndExpandsInWideLayout`; implementation renamed and updated it to `ComposerPromptDefaultsToTwoLinesAndCapsAtSevenLinesInWideLayout`.

## Max-Confidence Review Findings

- Review lanes used: four read-only `investigate` lanes:
  - Avalonia TextBox sizing/style feasibility: `session-id-0893`.
  - Pixel-perfect UX/proof quality: `session-id-0892`.
  - Regression and coupling scope: `session-id-0891`.
  - Validation strategy and handoff durability: `session-id-0890`.
- Human-needed decisions: none.
- True blockers: none for planning. The original plan-only implementation block was resolved by the later implementation request recorded above.
- Defaults and decisions made:
  - Prefer Avalonia's semantic `TextBox.MinLines=2` and `TextBox.MaxLines=7` as the first implementation attempt if Avalonia 12 exposes them and headless proof shows they preserve the current trim. If this path works, keep `OpenCodeControlComposerTextBoxMinHeight=0` so there is one sizing authority.
  - If line-count properties do not preserve the current pixel trim, fall back to resource-backed explicit min/max heights derived from measured one-line outer height plus `OpenCodeControlComposerTextBoxLineHeight`; do not hard-code the estimated `42px`/`142px` values without measurement.
  - Preserve `LineHeight=20`, `Padding=3,0,3,2`, and `OpenCodeControlComposerTextPresenterTopTrim=-1` by default.
  - Preserve the one-line placeholder cap by default. A two-line default editor does not require allowing the long placeholder to wrap unless implementation measurements or manual review prove that is desired.
  - Treat exact two-line default height as a wide/reference-layout requirement. Narrow compact layout may arrange the prompt taller because `ComposerPromptLayoutPanel` currently uses `max(prompt desired height, primary rail height)` when the Send/Stop rail sits beside the prompt.
- Material plan hardening from the review:
  - The seven/eight-line proof must prove internal scrolling or scroll extent/viewport behavior, not only that `Bounds.Height` stops growing.
  - Tests should use controlled short line fixtures so soft wrapping does not turn seven logical lines into more than seven visual lines.
  - Existing old one-line height/surface tests beyond the two named prompt tests must be updated, especially `ComposerReadySurfaceFitsTwoTightRows` and `ComposerDensityReducesWideFootprintAndKeepsHeaderContextVisible`.
  - Focused validation should include narrow/resize and transient-row tests that can be affected by a taller prompt baseline.

## Planned Implementation Approach

1. Keep the existing vertical text trim as the baseline.
   - Preserve `OpenCodeControlComposerTextBoxPadding=3,0,3,2` unless headless measurement shows the requested one-pixel bottom feel requires a paired one-pixel adjustment.
   - Preserve `OpenCodeControlComposerTextPresenterTopTrim=-1` for both `TextPresenter#PART_TextPresenter` and `TextBlock#PART_Placeholder` unless measured two-line and seven-line states prove it causes clipping.
   - Do not add positive top padding to create height; that would reintroduce the top gap the recent top-trim work removed.
2. Replace the hard-coded `MaxHeight="180"` with a seven-line sizing authority.
   - Preferred first attempt: use resource-backed `MinLines=2` and `MaxLines=7` on `TextBox#ComposerTextBox` if Avalonia 12 line-count sizing preserves the current trim in headless proof.
   - Explicit-height fallback formula: `heightFor(n lines) = measuredOneLineOuterTextBoxHeight + ((n - 1) * OpenCodeControlComposerTextBoxLineHeight)`.
   - With the current expected one-line outer height near `22px` and line height `20px`, the likely two-line minimum is about `42px` and the likely seven-line cap is about `142px`.
   - Do not commit these numbers blindly; first confirm actual `Bounds.Height` in the headless composer test and keep a small tolerance for font/template metrics.
3. Make the two-line default explicit with exactly one primary sizing seam.
   - If line-count properties are used, keep the old `MinHeight=0` resource unless implementation proof shows an additional minimum is required.
   - If explicit heights are used, set `OpenCodeControlComposerTextBoxMinHeight` to the measured two-line target and replace the hard-coded max with a seven-line resource.
4. Keep scrolling behavior a direct consequence of the seven-line cap.
   - Confirm an eight-line prompt does not increase the `ComposerTextBox` beyond the seven-line cap within tolerance.
   - Also inspect the internal `TextBox` scroll evidence where feasible, such as template `ScrollViewer` extent greater than viewport, so the test proves scrolling rather than silent clipping.
   - Only add or adjust a composer-local vertical scroll visibility setting if the seven-line `MaxHeight` cap alone does not produce the expected internal `TextBox` scrolling behavior.
5. Leave composer layout panel logic unchanged by default.
   - `ComposerPromptLayoutPanel` already measures the prompt with infinite height and uses the prompt `DesiredSize.Height`; the line cap should come from the prompt editor, not custom panel math.
   - Revisit the panel only if the measured `DesiredSize` ignores the intended `TextBox` cap or compact arrange inflation makes the prompt violate the accepted narrow-layout behavior.

## Pixel-Perfect Acceptance Criteria

- Empty prompt, placeholder prompt, and one-line typed prompt all reserve two visible text lines of input space by default.
- The perceived top and bottom insets remain matched to the current screenshot intent: no new visible top gap, no descender clipping, and the same trimmed text/placeholder vertical placement strategy as the current one-line prompt.
- Seven lines are visible without growing beyond the seven-line cap; the eighth line scrolls internally instead of expanding the composer.
- The seven/eight-line proof uses short controlled lines so wrapping does not obscure the intended line-count behavior.
- The seven-line cap is lower than the current `180px` cap and is derived from the measured two-line/line-height formula, not a loose visual guess.
- Attach, agent/run-target selectors, Stop/Send placement, compact/narrow rail behavior, suggestions, attachments, and pending interaction cards keep their existing layout behavior.
- The change stays under `src/OpenCodeAvalonia.Controls` and matching `tests/OpenCodeAvalonia.Controls.Tests` only, unless implementation evidence proves a docs update is required.

## Test Plan For Later Implementation

- Update existing headless controls tests rather than adding screenshot-only proof:
  - Rename or update `ComposerOneLinePromptDoesNotConsumeTwoRows` so it asserts two-line default height while still proving `Padding.Top=0`, `Padding.Bottom=2`, `OpenCodeControlComposerTextPresenterTopTrim=-1`, placeholder/text-presenter transform, and no clipping against the prompt bottom inset.
  - Rename or update `ComposerPromptDefaultsToOneLineAndExpandsInWideLayout` to assert the two-line baseline, multiline growth, and seven-line cap.
  - Add explicit seven/eight-line assertions: seven-line text should fit at or below the computed cap, and eight-line text should not grow meaningfully beyond that cap.
  - Assert internal scrollability for eight-line content where feasible by checking the `TextBox` template `ScrollViewer` extent/viewport or an equivalent scroll state.
  - Add a two-line typed prompt geometry check so descenders/bottom inset are exercised in the new default-height state, not only with a one-line typed prompt.
  - Update old prompt-surface density tests that encode one-line height bands, including `ComposerReadySurfaceFitsTwoTightRows` and `ComposerDensityReducesWideFootprintAndKeepsHeaderContextVisible`.
  - Keep the wide-layout action-row assertions that Stop/Send remain below the prompt in wide layout.
  - Keep or rerun compact/narrow composer tests proving primary actions remain bottom-aligned beside expanded prompt content, including empty two-line baseline behavior at narrow widths.
  - Include transient composer rows/cards in the focused pass so suggestions, attachments, approval/question cards, and command hints are not regressed by the taller prompt baseline.
- Focused validation command for the implementation slice:
  - `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerOneLinePrompt|FullyQualifiedName~ComposerPromptDefaults|FullyQualifiedName~ComposerCompactRail|FullyQualifiedName~ComposerReadySurface|FullyQualifiedName~ComposerDensityReducesWideFootprint|FullyQualifiedName~ComposerMovesPrimaryActions|FullyQualifiedName~ComposerPrimaryActionsReturn|FullyQualifiedName~ComposerTransientRows|FullyQualifiedName~ComposerVisibleSuggestions"`
  - If tests are renamed during implementation, update the filter before running it so the changed tests are still selected.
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
| Run max-confidence review lanes | Complete | Four read-only investigate lanes reviewed Avalonia sizing, pixel-proof quality, regression scope, and validation/handoff. |
| Synthesize max-confidence findings | Complete | Plan now records no human-needed decisions, no true blockers, semantic line-count default, explicit-height fallback, scroll-proof requirements, compact-layout caveat, and expanded focused validation. |
| Implement prompt input height change | Complete | `OpenCodeControl.Resources.axaml`, `OpenCodeControl.Styles.axaml`, and `OpenCodeControl.axaml` now use resource-backed `MinLines=2`/`MaxLines=7` and remove the old `MaxHeight=180` prompt cap. |
| Update composer layout tests | Complete | `OpenCodeControlTests.Composer.cs` now proves two-line default height/trim, one-line and two-line typed text trim, seven-line fit, eight-line internal scroll extent, adjusted ready-surface density bounds, and existing compact/wide action placement. |
| Run focused implementation validation | Complete | passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerPromptDefaultsToTwoLinesAndPreservesTextTrim|FullyQualifiedName~ComposerPromptDefaultsToTwoLinesAndCapsAtSevenLinesInWideLayout|FullyQualifiedName~ComposerReadySurface|FullyQualifiedName~ComposerDensityReducesWideFootprint|FullyQualifiedName~ComposerMovesPrimaryActions|FullyQualifiedName~ComposerCompactRail|FullyQualifiedName~ComposerPrimaryActionsReturn|FullyQualifiedName~ComposerTransientRows|FullyQualifiedName~ComposerVisibleSuggestions" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`9` passed). |
| Run build validation | Complete | passed: `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`. |
| Run risk validation | Complete | passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`7` matching controls tests passed; other test assemblies reported no matching tests). |
| Run non-slow validation | Complete | passed on rerun: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`631` passed total). First run had one `DebugHost.Tests` headless dispose `NullReferenceException`; exact failed test rerun passed before the full rerun also passed. |
| Run hygiene validation | Complete | passed: `git diff --check`; passed: conflict-marker scan over edited `*.axaml`, `*.cs`, and plan `*.md` files. |
| Fix stale active-plan wording | Complete | Relabeled old `MaxHeight=180` and old test-name facts as pre-implementation evidence, recorded the renamed tests, and passed docs-only stale-current-wording checks. |
| Dedicated validation lane | Complete | passed: focused composer tests (`9` passed), `Risk=ControlRichSurface` (`7` matching controls tests passed), `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`, `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`631` passed), `git diff --check`, and conflict-marker scan over edited `*.cs`, `*.axaml`, and `*.md`; not run: manual GUI/app validation by constraint. |
| Handoff scope review | Complete | Assigned worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-prompt-input-height-plan` is on branch `ai/prompt-input-height-plan`; changed files are limited to this plan, three reusable control XAML files, and composer control tests; unresolved-conflict path list is empty; no unrelated files, secrets, generated noise, or build artifacts were identified in the final diff review. |
| Commit plan-only handoff | Complete | Included in the first local task-branch handoff commit for this plan-only work. |
| Commit max-confidence handoff | Complete | Included in the local task-branch handoff commit created for this max-confidence synthesis update. |
| Commit implementation handoff | Pending | Handoff lane is responsible for staging only current-task files and creating the local task-branch handoff commit after this final scope review. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Implementation authorization | Actual UI behavior change | User approval to implement after reviewing this plan | The user explicitly said “do not implement” in the original plan-only task | Implement only after a separate request | User later requested implementation in the assigned worktree | Resolved | Implementation lane applied the scoped reusable-control/test change. |
| Exact subjective screenshot match | Final pixel-feel acceptance against supplied screenshot | Optional manual/screenshot review after implementation | Headless tests prove geometry but cannot fully prove subjective pixel preference | Use resource-backed measured line heights and preserve current trim/padding; request/operator-run manual visual check if needed | Screenshot supplied as directional target | Non-blocking for plan; future implementation should record manual result if performed | During implementation, prove geometry headlessly and report manual visual validation as not run unless explicitly delegated. |
| Implementation handoff commit | Durable task-branch handoff | Separate coordinator/handoff lane commit | User explicitly forbade the implementation lane from committing | Handoff lane performs final scope review and commits only current-task files | User requested separate handoff lane | Resolved for handoff; commit pending in this lane | Create the local task-branch handoff commit if final checks remain clean. |
