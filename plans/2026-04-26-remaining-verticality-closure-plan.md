# Remaining Verticality Closure Plan

Date: 2026-04-26

## Status
- Status: implementation complete; final validation recorded below.
- Owner: current OpenCodeAvalonia task thread.
- Branch: `ai/verticality-minimization-closure`.
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-verticality-minimization-closure`.
- Deliverable: close the verified remaining verticality/minimization gaps after the verticality design lock, expanded `Working` original-detail correction, working/compaction original-UI restoration, and test-timeout update.
- Verification: focused controls tests for diagnostics, resource, layout, and working/compaction disclosure assertions passed; full build, fast suite, and touched slow controls risk groups are recorded below.

## Investigation Summary
- The original verticality implementation commit is `967a398 Implement verticality design lock`.
- New work after that commit includes `5834a0e Preserve working row transcript details`, `6a16783 Document test timing timeouts`, and `50ec595 Restore working collapse original UI`.
- `5834a0e` changed expanded deterministic `Working` rows from summary-only rows to original hidden message projections, initially through a nested mini-template.
- `50ec595` supersedes that mini-template by rendering expanded `Working` and `Compacted - <summary preview>` contents through the normal transcript item template, preserving original rails, blocks, diagnostics, footer actions, message copy/open actions, scoped tool copy actions, and nested tool details without an overarching detail bubble.
- `6a16783` does not change verticality behavior, but it changes validation expectations by recording wide timeout budgets for slow and combined controls risk suites.
- The old verticality plan remains a historical implementation record, but it now overstates complete closure for diagnostics hover/focus behavior, broad spacing tokenization, and proof coverage.

## User Decisions For This Closure
- Remaining spacing/tokenization should be a broad token sweep, not only the smallest objective bug fix.
- Desktop and narrow-width visual confidence should come from automated assertions rather than committed screenshot artifacts.
- Adjacent expanded-`Working` detail parity issues were allowed in scope, but the newly landed original-UI restoration already closes the known nested mini-template parity gaps by deleting that alternate template.

## Locked Scope
- Keep one compact default presentation. Do not add density modes, `CompactMode`, compact/comfortable toggles, or breakpoint-driven behavior modes.
- Keep the footer model from the verticality lock: diagnostics on the footer-left, message actions on the footer-right, icon-only only for message-level copy and latest-user-turn retry, and footer-level `Open` text-based.
- Keep deterministic transcript collapse behavior unchanged. Do not infer hidden ranges from static transcript shape, role order, timestamps, token counts, or text matching.
- Keep expanded `Working` rows as a detail-preserving projection over already-deterministic hidden messages.
- Keep expanded `Working` and `Compacted - <summary preview>` rows as disclosure-only rows that reveal normal transcript message groups; do not reintroduce an overarching working/compaction detail bubble or alternate summary UI.
- Keep the reusable-control boundary. Do not turn the work into host shell, editor, browser, file-viewer, or host tool-mediation work.
- Preserve markdown/code line-height safety and scrollbar gutter behavior.

## Remaining Verified Gaps
- Diagnostics hover/focus reveal is not actually implemented as intended. `DiagnosticsFooterButton` declares `Button.Flyout`, while `OnDiagnosticsFlyoutOpenRequested` calls `FlyoutBase.ShowAttachedFlyout`, which opens only `FlyoutBase.AttachedFlyout`; normal button click can still open `Button.Flyout`, but hover/focus reveal is wired to the wrong flyout mechanism.
- The diagnostics test only proves that the indicator exists, old visible chip content is absent, and the flyout property is non-null. It does not prove hover opens, focus opens, click opens visible/reachable diagnostics, or that the flyout target/open state changes.
- Broad spacing tokenization is incomplete. Many touched surfaces still use literal padding, margin, spacing, min-height, and column-gap values in toolbar, transcript, diagnostics, top-level tool detail, error card, command palette, composer cards, decision review, share cards, suggestions, and footer helper rows.
- The previous expanded `Working` mini-template spacing/parity gap is closed by `50ec595`, but future tokenization must preserve that restoration by continuing to reuse the normal transcript item template for expanded `Working` and `Compacted` contents.
- Durable docs currently imply that diagnostics have immediate hover/focus/click reveal, but the implementation and tests do not prove that behavior.
- The original verticality validation record does not include durable automated desktop/narrow layout assertions for cramped or lopsided balance.

## Closed By Newly Landed Work
- `50ec595 Restore working collapse original UI` removes the nested bordered `Working` detail region and the custom compact mini-template introduced by the prior original-detail correction.
- Expanded `Working` rows now bind their hidden messages to `#TranscriptItems.ItemTemplate`, so revealed messages use normal transcript rails, role headers, child blocks, diagnostics, message footers, message copy/open actions, and nested tool detail surfaces.
- Expanded `Compacted - <summary preview>` rows now carry and reveal the original compaction-related messages represented by the separator while preserving recall as a separate action.
- Tests now assert expanded `Working` and `Compacted` rows do not show the old high-level detail bubble and do expose normal message rails, message-level copy, and nested tool-output copy.

## Accepted Literal Allowlist
- Icon path data and icon geometry dimensions are not spacing-token gaps.
- Transcript rail/bracket geometry, including rail widths and bracket cap sizes, is not a spacing-token gap unless a later visual review finds imbalance.
- Semantic label columns such as tool-detail label widths and command-palette shortcut columns can stay fixed unless they create narrow-width overflow.
- Provider/model/agent picker widths and composer text box min/max heights can stay fixed as semantic layout constraints unless automated narrow-width assertions fail.
- Font sizes and markdown/code line-height values remain deliberate typography/measurement choices. Do not squeeze them for density in this closure.

## Implementation Packages

### Package 1: Diagnostics Flyout Wiring And Proof
Status: complete.

Result:
- `DiagnosticsFooterButton` now uses `FlyoutBase.AttachedFlyout`, and the shared hover/focus/click handler opens that attached flyout path so pointer, keyboard, and touch access all target the same diagnostics disclosure.
- Tests assert the flyout opens from hover/focus handler paths and from click, that `IsOpen` is true, that `Target` is the diagnostics button, and that bound diagnostic item content is available without restoring transcript chip rows.

Scope:
- Fix `OnDiagnosticsFlyoutOpenRequested` so hover, focus, and click open the actual `Button.Flyout` for `DiagnosticsFooterButton`, or move the XAML to a real `FlyoutBase.AttachedFlyout` if that is cleaner.
- Avoid double-open or toggle regressions on normal button click.
- Keep diagnostics secondary/debug information and keep the closed transcript free of diagnostic chip rows.
- Keep accessible name, tooltip, compact `Debug <count>` label, and footer-left placement.

Validation:
- Add or strengthen a test that opens diagnostics through the code path used by hover/focus and asserts `Flyout.IsOpen` and `Target` or equivalent reachable state.
- Add or strengthen a test that click access still works for keyboard/touch path.
- Assert diagnostic detail content is reachable after opening if the headless flyout visual tree exposes popup content reliably; otherwise assert the flyout target/open state and bound diagnostic item count.
- Keep the toggle-disabled test for diagnostics and message actions.

### Package 2: Broad Spacing Resource Sweep
Status: complete.

Result:
- Remaining avoidable spacing literals across touched toolbar, transcript, diagnostics, detail, error, command palette, composer, approval/question/share, decision review, suggestion, attachment, and footer helper surfaces were promoted to structural `OpenCodeControl...` resources.
- The remaining literal spacing/size values are limited to the accepted allowlist: transcript rail/bracket geometry, zero spacing, and semantic composer text-box height constraints.
- Tests assert representative resource values exist and are applied to key surfaces.

Scope:
- Add structural resource keys for remaining touched spacing values in base control styles, toolbar/chips, transcript rows, top-level tool details, diagnostics flyout internals, error card, command palette, composer cards, attachment chips, approval/question/share cards, suggestion/hint cards, decision review, and footer helper rows.
- Prefer names that describe structure, not modes, such as `OpenCodeControlToolbarInlineGap`, `OpenCodeControlDetailItemMargin`, `OpenCodeControlDiagnosticsItemGap`, `OpenCodeControlComposerActionGap`, and `OpenCodeControlCommandRowPadding`.
- Replace avoidable literal `Padding`, `Margin`, `Spacing`, `ColumnSpacing`, `RowSpacing`, and `MinHeight` values in the broad touched surfaces.
- Preserve accepted literals from the allowlist.
- Keep resource values compact by default and theme-overridable.

Validation:
- Add automated assertions that key verticality resources exist and are applied to representative controls where feasible.
- Add a narrow static XAML guard only for the high-risk newly-tokenized regions if visual-tree assertions cannot catch regressions without becoming brittle.
- Run build and focused controls tests after the resource sweep.

### Package 3: Working And Compaction Disclosure Regression Guardrails
Status: complete.

Result:
- Expanded `Working` and `Compacted - <summary preview>` rows continue to bind original hidden messages through `#TranscriptItems.ItemTemplate`; no high-level bordered detail bubble, mini-template, or summary-only expansion UI was reintroduced.
- Existing regression tests were preserved and strengthened with narrow-width normal-message containment assertions for expanded disclosure content.

Scope:
- Preserve the `50ec595` restoration while doing spacing work: expanded `Working` and `Compacted` rows must keep using the normal transcript item template.
- Do not add a new nested mini-template, detail bubble, summary-only rows, or alternate tool-detail surface for expanded high-level collapse contents.
- Keep scoped copy buttons, external-open actions, diagnostics, footers, nested tool toggles, and patch-progress rows flowing from the normal transcript template.
- Preserve nested tool expansion keys based on original hidden message/tool identity.
- Preserve final prompt, `Working`, optional `Compacted`, optional `Working`, final output ordering.

Validation:
- Keep or strengthen tests that expand `Working` and `Compacted` rows and assert no high-level detail bubble is visible.
- Keep or strengthen tests that assert revealed hidden messages use normal message-group rails and message-level actions.
- Keep or strengthen tests that assert nested tool details expose scoped copy actions through the normal tool detail template.
- Rerun tests that cover compaction-bearing working rows and snapshot presentation-state preservation.

### Package 4: Automated Layout Assertions
Status: complete.

Result:
- Added semantic headless desktop and narrow assertions for footer two-zone layout, diagnostics-left/action-right placement, command/composer containment, and absence of diagnostic chip rows in the closed transcript.
- Expanded working/compaction normal-message projections are also covered at narrow width without adding screenshot artifacts or product responsive modes.

Scope:
- Add headless layout assertions for desktop and narrow host widths instead of storing screenshots.
- Cover footer two-zone behavior, diagnostics-left/action-right placement, narrow-width composer/toolbar wrapping without overlap, and expanded `Working`/`Compacted` normal-message containment.
- Keep assertions semantic and geometry-tolerant; avoid brittle pixel-perfect tests.
- If exact visual balance cannot be encoded safely, assert bounded relationships such as no negative positions, no action cluster outside the transcript group, no diagnostic chip rows, and expected wrapping/visibility at narrow width.

Validation:
- Run the new layout tests at representative desktop and narrow dimensions.
- Include the relevant slow controls risk groups when layout or scroll behavior is materially touched.

### Package 5: Docs And Status Reconciliation
Status: complete.

Result:
- Updated `AGENTS.md`, `docs/reference/control-contract.md`, and `docs/architecture/current-state.md` to reflect implemented diagnostics flyout behavior, broad structural spacing-resource truth, preserved working/compaction disclosure UI, and automated layout assertions.
- `docs/architecture/repo-map.md` did not need an update because no project or path layout changed.

Scope:
- Update `docs/reference/control-contract.md` after implementation so diagnostics reveal behavior, spacing resource posture, and working/compaction disclosure guardrails match actual code.
- Update `docs/architecture/current-state.md` after implementation to mark this closure complete and remove temporary gap wording.
- Update this plan with implementation results and validation commands.
- Leave `plans/2026-04-26-verticality-design-lock-plan.md` as the historical implementation record unless an explicit note is needed to point future readers to this closure.

Validation:
- Docs no longer overclaim behavior before tests prove it.
- Repo wayfinding points to this plan as the completed closure record.

## Test Matrix
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "TranscriptDiagnosticsUseFooterFlyoutIndicator"`.
- Focused new diagnostics hover/focus/click flyout tests by exact name.
- Focused expanded `Working` and `Compacted` original-message UI regression tests by exact name.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` with at least `600000ms` timeout.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering|Risk=TranscriptScroll|Risk=ControlRichSurface"` with at least `1800000ms` timeout if layout, transcript, or expanded detail templates change.
- Rerun every failed test by exact name after fixes.

## Validation Results
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "TranscriptDiagnosticsUseFooterFlyoutIndicator|TranscriptDiagnosticsFlyoutOpensFromHoverFocusAndClickPaths|VerticalitySpacingResourcesAreAppliedToRepresentativeSurfaces|ControlLayoutKeepsFooterAndComposerContainedAtDesktopAndNarrowWidths|TranscriptCollapsesCompletedRuntimeWorkBoundaryToWorkingRow|TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows"`: passed.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~VerticalitySpacingResourcesAreAppliedToRepresentativeSurfaces"`: passed after the only focused failure, which found the diagnostics indicator padding was still overridden by the generic ghost-button style before the dedicated `diagnosticsIndicator` style was added.
- `dotnet build OpenCodeAvalonia.sln`: passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering|Risk=TranscriptScroll|Risk=ControlRichSurface"`: passed with `1800000ms` timeout budget.

## Done When
- Diagnostics hover, focus, and click access open the real diagnostics flyout path and are covered by automated tests.
- Closed diagnostics no longer occupy transcript rows and enabled diagnostics remain discoverable through the compact footer-left indicator.
- Remaining avoidable spacing literals across touched verticality surfaces are replaced by structural resources, excluding the accepted literal allowlist.
- Expanded `Working` and `Compacted` disclosures remain compact, detail-preserving, and bound to the normal transcript message-group UI.
- Revealed hidden tool details continue to include scoped copy actions and per-file patch-progress rows through the normal top-level tool detail template.
- Desktop and narrow layout confidence is covered by automated headless assertions rather than screenshot artifacts.
- Current-state, contract, repo-map, and this plan match implemented truth.

## Confidence State
- Implementation confidence is 100 percent for the completed scope: broad token sweep, automated assertions, diagnostics flyout behavior/proof, and preservation of the newly landed working/compaction original-message UI restoration.
- No open user questions or known blockers remain.
