# 2026-06-09 Pane Rename Menu

## Scope

Add a sample-host pane rename action to the existing pane overflow/session menu. A nonblank rename pins the pane header title through the existing `OpenCodeControl.HeaderTitle` host seam. A blank rename clears the manual override and restores the sample's default title resolution.

## UI Affordance Precedent Brief

- External precedent: Zellij exposes pane renaming as a pane-local action; IDEs commonly place rename commands in pane/tab overflow or context menus rather than permanent header chrome.
- Local constraints: the pane header already has a vertical-ellipsis session menu and the control exposes host-owned `ToolbarDetailContent`; header density is tight and should not gain another button or row.
- Recommendation: add a text action, `Rename pane...`, in the existing menu detail content and open a dialog for text entry. Reuse the current ellipsis icon; add no new glyph/chrome.
- Accessibility: the action and dialog editor need pane-specific automation names; dialog help text must explain that blank clears the custom title and returns to automatic/default naming.
- Validation plan: focused sample-host tests for menu surface, flyout dismissal/dialog path, title pin/clear behavior, persistence, then fast non-slow solution tests if time allows. Manual visual review remains operator-owned.

## Done Ledger

- [x] Add sample-local pane title override state.
- [x] Add existing-menu rename action and dialog.
- [x] Persist and restore the override.
- [x] Add/adjust tests.
- [x] Run validation.
- [x] Commit task branch.

## Manual Blocker And Bypass Ledger

- Manual visual review is not agent-run by default; report as not run unless explicitly authorized.
