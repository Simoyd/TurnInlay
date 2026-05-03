# Desktop Parity Seams Capture Plan

Date: 2026-05-03

## Scope

Capture the seam research and user decisions from the shared-sidecar discussion so future contexts can continue without relying on transient chat memory.

This is a documentation/decision capture only. It does not implement the shared sidecar manager, `/global/event` fanout, or any PTY/terminal feature.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Capture Venn-style seam summary | Complete | `docs/reference/desktop-parity-seams.md`. |
| List desktop parity decisions | Complete | `docs/reference/desktop-parity-seams.md` and `docs/decisions/2026-05-03-desktop-parity-seam-decisions.md`. |
| Lock native IPC as not needed | Complete | Desktop parity decision records Avalonia/.NET as native layer and rejects Tauri/Electron IPC porting. |
| Lock PTY terminal outside reusable control | Complete | Desktop parity decision and product boundary classify PTY terminal UI with external editor/browser/viewer surfaces. |
| Preserve shared sidecar direction | Complete | Reference routes shared-manager event fanout to runtime and points back to the shared sidecar topology decision. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation

Docs-only validation for this work unit:

- `git diff --check`: passed with normal LF-to-CRLF working-tree warnings only.
- Edited-file conflict-marker search: passed with no matches.
- Stale-claim review: PTY/native IPC remain classified outside the reusable control, `/global/event` is a shared-manager candidate rather than implemented behavior, and shared sidecar topology remains marked as promoted but unimplemented.

Product build/test and live sidecar proof are not required for this docs capture, but they remain required for future implementation claims.
