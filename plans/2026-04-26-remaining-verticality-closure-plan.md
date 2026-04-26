# Remaining Verticality Closure Plan

Date: 2026-04-26

## Status
- Status: planned, implementation not started.
- Owner: current OpenCodeAvalonia task thread.
- Branch: `ai/verticality-gap-plan`.
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-verticality-gap-plan`.
- Deliverable: close the verified remaining verticality/minimization gaps after the verticality design lock, the expanded `Working` original-detail correction, and the test-timeout update.
- Verification target for future implementation: focused controls tests for diagnostics and expanded `Working` details, `dotnet build OpenCodeAvalonia.sln`, `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`, and touched slow controls risk groups with the timeout budgets from `docs/playbooks/test-selection.md`.

## Investigation Summary
- The original verticality implementation commit is `967a398 Implement verticality design lock`.
- New work after that commit includes `5834a0e Preserve working row transcript details` and `6a16783 Document test timing timeouts`.
- `5834a0e` correctly changes expanded deterministic `Working` rows from summary-only rows to original hidden message projections, but it introduces a new nested expanded-detail template with hard-coded spacing and partial nested tool-detail parity.
- `6a16783` does not change verticality behavior, but it changes validation expectations by recording wide timeout budgets for slow and combined controls risk suites.
- The old verticality plan remains a historical implementation record, but it now overstates complete closure for diagnostics hover/focus behavior, broad spacing tokenization, and proof coverage.

## User Decisions For This Closure
- Remaining spacing/tokenization should be a broad token sweep, not only the smallest objective bug fix.
- Desktop and narrow-width visual confidence should come from automated assertions rather than committed screenshot artifacts.
- Adjacent expanded-`Working` detail parity issues should be included when they are found in the same template being touched.

## Locked Scope
- Keep one compact default presentation. Do not add density modes, `CompactMode`, compact/comfortable toggles, or breakpoint-driven behavior modes.
- Keep the footer model from the verticality lock: diagnostics on the footer-left, message actions on the footer-right, icon-only only for message-level copy and latest-user-turn retry, and footer-level `Open` text-based.
- Keep deterministic transcript collapse behavior unchanged. Do not infer hidden ranges from static transcript shape, role order, timestamps, token counts, or text matching.
- Keep expanded `Working` rows as a detail-preserving projection over already-deterministic hidden messages.
- Keep the reusable-control boundary. Do not turn the work into host shell, editor, browser, file-viewer, or host tool-mediation work.
- Preserve markdown/code line-height safety and scrollbar gutter behavior.

## Remaining Verified Gaps
- Diagnostics hover/focus reveal is not actually implemented as intended. `DiagnosticsFooterButton` declares `Button.Flyout`, while `OnDiagnosticsFlyoutOpenRequested` calls `FlyoutBase.ShowAttachedFlyout`, which opens only `FlyoutBase.AttachedFlyout`; normal button click can still open `Button.Flyout`, but hover/focus reveal is wired to the wrong flyout mechanism.
- The diagnostics test only proves that the indicator exists, old visible chip content is absent, and the flyout property is non-null. It does not prove hover opens, focus opens, click opens visible/reachable diagnostics, or that the flyout target/open state changes.
- Broad spacing tokenization is incomplete. Many touched surfaces still use literal padding, margin, spacing, min-height, and column-gap values in toolbar, transcript, diagnostics, nested `Working` detail, top-level tool detail, error card, command palette, composer cards, decision review, share cards, suggestions, and footer helper rows.
- The post-verticality expanded `Working` original-detail template introduced new literal spacing values, especially nested message margins, nested block spacing, compact block padding, nested tool row gaps, detail item margins, and external-target margins.
- Expanded `Working` nested tool details do not yet fully match the top-level tool detail surface where that parity is cheap and directly adjacent. In particular, nested tool input/output/error fields expose text but not the existing scoped copy buttons, and nested patch progress shows phase/scope without the per-file affected-file rows that top-level patch progress renders.
- Durable docs currently imply that diagnostics have immediate hover/focus/click reveal, but the implementation and tests do not prove that behavior.
- The original verticality validation record does not include durable automated desktop/narrow layout assertions for cramped or lopsided balance.

## Accepted Literal Allowlist
- Icon path data and icon geometry dimensions are not spacing-token gaps.
- Transcript rail/bracket geometry, including rail widths and bracket cap sizes, is not a spacing-token gap unless a later visual review finds imbalance.
- Semantic label columns such as tool-detail label widths and command-palette shortcut columns can stay fixed unless they create narrow-width overflow.
- Provider/model/agent picker widths and composer text box min/max heights can stay fixed as semantic layout constraints unless automated narrow-width assertions fail.
- Font sizes and markdown/code line-height values remain deliberate typography/measurement choices. Do not squeeze them for density in this closure.

## Implementation Packages

### Package 1: Diagnostics Flyout Wiring And Proof
Status: pending.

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
Status: pending.

Scope:
- Add structural resource keys for remaining touched spacing values in base control styles, toolbar/chips, transcript rows, nested `Working` details, top-level tool details, diagnostics flyout internals, error card, command palette, composer cards, attachment chips, approval/question/share cards, suggestion/hint cards, decision review, and footer helper rows.
- Prefer names that describe structure, not modes, such as `OpenCodeControlToolbarInlineGap`, `OpenCodeControlTranscriptNestedMessageMargin`, `OpenCodeControlTranscriptNestedBlockPadding`, `OpenCodeControlDetailItemMargin`, `OpenCodeControlDiagnosticsItemGap`, `OpenCodeControlComposerActionGap`, and `OpenCodeControlCommandRowPadding`.
- Replace avoidable literal `Padding`, `Margin`, `Spacing`, `ColumnSpacing`, `RowSpacing`, and `MinHeight` values in the broad touched surfaces.
- Preserve accepted literals from the allowlist.
- Keep resource values compact by default and theme-overridable.

Validation:
- Add automated assertions that key verticality resources exist and are applied to representative controls where feasible.
- Add a narrow static XAML guard only for the high-risk newly-tokenized regions if visual-tree assertions cannot catch regressions without becoming brittle.
- Run build and focused controls tests after the resource sweep.

### Package 3: Expanded Working Detail Density And Parity
Status: pending.

Scope:
- Resource and tighten the nested expanded `Working` message template introduced by `5834a0e`.
- Keep nested original-message rendering compact and visibly subordinate to the first-level `Working` bubble.
- Add scoped copy buttons for nested tool input, output, and error fields by reusing the existing `OpenCodeToolCopyTargetViewItem` and `OnCopyToolFieldClick` route.
- Add nested patch-progress file rows so expanded `Working` patch details expose the same phase, scope, affected file path, action, and addition/deletion facts as top-level patch progress.
- Preserve nested tool expansion keys based on original hidden message/tool identity.
- Preserve final prompt, `Working`, optional `Compacted`, optional `Working`, final output ordering.

Validation:
- Extend the completed-boundary test to expand a `Working` row, expand a nested tool row, and assert original call id, input, output, details, and scoped copy actions are present.
- Add a focused hidden `apply_patch` test that asserts nested patch file rows render path/action/change text inside expanded `Working` details.
- Rerun tests that cover compaction-bearing working rows and snapshot presentation-state preservation.

### Package 4: Automated Layout Assertions
Status: pending.

Scope:
- Add headless layout assertions for desktop and narrow host widths instead of storing screenshots.
- Cover footer two-zone behavior, diagnostics-left/action-right placement, narrow-width composer/toolbar wrapping without overlap, and expanded `Working` detail containment.
- Keep assertions semantic and geometry-tolerant; avoid brittle pixel-perfect tests.
- If exact visual balance cannot be encoded safely, assert bounded relationships such as no negative positions, no action cluster outside the transcript group, no diagnostic chip rows, and expected wrapping/visibility at narrow width.

Validation:
- Run the new layout tests at representative desktop and narrow dimensions.
- Include the relevant slow controls risk groups when layout or scroll behavior is materially touched.

### Package 5: Docs And Status Reconciliation
Status: pending.

Scope:
- Update `docs/reference/control-contract.md` after implementation so diagnostics reveal behavior, spacing resource posture, and expanded `Working` nested parity match actual code.
- Update `docs/architecture/current-state.md` after implementation to mark this closure complete and remove temporary gap wording.
- Update this plan with implementation results and validation commands.
- Leave `plans/2026-04-26-verticality-design-lock-plan.md` as the historical implementation record unless an explicit note is needed to point future readers to this closure.

Validation:
- Docs no longer overclaim behavior before tests prove it.
- Repo wayfinding points to this plan as the active closure authority until implementation lands.

## Test Matrix
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "TranscriptDiagnosticsUseFooterFlyoutIndicator"`.
- Focused new diagnostics hover/focus/click flyout tests by exact name.
- Focused expanded `Working` nested tool and patch-progress tests by exact name.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` with at least `600000ms` timeout.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering|Risk=TranscriptScroll|Risk=ControlRichSurface"` with at least `1800000ms` timeout if layout, transcript, or expanded detail templates change.
- Rerun every failed test by exact name after fixes.

## Done When
- Diagnostics hover, focus, and click access open the real diagnostics flyout path and are covered by automated tests.
- Closed diagnostics no longer occupy transcript rows and enabled diagnostics remain discoverable through the compact footer-left indicator.
- Remaining avoidable spacing literals across touched verticality surfaces are replaced by structural resources, excluding the accepted literal allowlist.
- Expanded `Working` details remain compact, resource-driven, and detail-preserving.
- Nested `Working` tool details include scoped copy actions and per-file patch-progress rows where the top-level tool detail surface exposes those facts.
- Desktop and narrow layout confidence is covered by automated headless assertions rather than screenshot artifacts.
- Current-state, contract, repo-map, and this plan match implemented truth.

## Confidence State
- Implementation confidence is 100 percent under the user-selected scope: broad token sweep, automated assertions, and inclusion of adjacent expanded-`Working` detail parity fixes.
- No open user questions remain before implementation.
