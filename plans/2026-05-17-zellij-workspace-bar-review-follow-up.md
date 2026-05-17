# Zellij Workspace Bar Review Follow-Up

Date: 2026-05-17

## Scope

Record the user disposition of the three read-only high-reasoning review lanes for the Zellij SampleHost workspace bar polish. This note is documentation only; it does not implement follow-up code or tests.

## Review Disposition

| Item | Review concern | User disposition | Current action |
| --- | --- | --- | --- |
| Browse failure handling | The workspace dialog `Browse` path should fail gracefully if the folder picker is unavailable or throws. | Accepted as a good follow-up. | Record as a future implementation candidate; do not implement in this docs-only update. |
| `WS` on inactive workspace selects that workspace before dialog cancel | Cancel leaves the clicked workspace active. | Intended for now; user will manually try it and decide if it feels wrong. | No change. |
| `WS` apply/cancel path coverage | Tests cover dialog shape but not the full button-to-modal result path. | More tests are welcome if practical; otherwise manual testing is acceptable. | Record as a test-improvement candidate; do not implement in this docs-only update. |
| Layout dropdown UI-path coverage | Tests mostly cover programmatic layout selection, not visible `ComboBox.SelectionChanged`. | More testing is good. | Record as a test-improvement candidate; do not implement in this docs-only update. |
| Parallel fast-suite validation ambiguity | Initial parallel fast-suite run failed, then exact/runtime rerun and sequential fast-suite rerun passed. | Forget/ignore this because the relevant reruns passed. | No further validation action required for this note. |
| Icon-only orientation toggle | Toggle displays `⇄`; meaning is carried by automation name. | Accepted; icon is good. | No change. |

## Open Follow-Up Candidates

- Add graceful handling around workspace folder browsing failures.
- Add headless coverage for `WS` Apply/Cancel behavior if it can be done without brittle modal plumbing.
- Add headless coverage for visible layout dropdown selection if it stays low-cost and reliable.

## Manual Testing Notes

- User plans to manually try whether per-workspace `WS` selecting the workspace before Cancel feels acceptable.
- User may manually validate final Windows visuals and decide whether the current compact chrome needs further tuning.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Record review dispositions | Complete | This note captures the user decisions for all six review concerns. |
| Preserve no-implementation boundary | Complete | No code, tests, or behavior were changed by this note. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Final tactile feel of `WS` cancel behavior | Workspace selection-before-cancel may or may not feel right in real use | User manual testing | Agent cannot judge the final interaction feel without operator use | Leave behavior as-is until user reports a problem | Accepted for now | Open, non-blocking | Wait for manual feedback. |
| Final Windows visual acceptance | Screenshot-level polish may require operator judgment | User Windows smoke/screenshot review | Agent cannot run/observe the Windows rendered UI here | Use existing automated validation from the implementation and report manual smoke separately | Not yet provided for this follow-up | Open, non-blocking | User can run `run-windows.cmd` when ready. |

## Validation

- Not applicable: docs-only note; no product code, tests, build files, runtime behavior, or sidecar expectations changed.
