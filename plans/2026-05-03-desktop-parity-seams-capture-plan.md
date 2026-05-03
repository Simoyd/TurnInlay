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
| Track interactive user walkthrough decisions | Complete | `docs/reference/desktop-parity-seams.md` now records decisions 1-5 and 7-11 as locked/partially locked, decision 6 as deferred, and decision 12 as pending. |

## Interactive Decision Walkthrough Ledger

| # | Topic | State | Evidence | Next honest action |
| --- | --- | --- | --- | --- |
| 1 | Sidecar topology | Locked | User accepted one runtime-owned shared custom sidecar per app/process. | Use as target topology for future implementation plans. |
| 2 | Event stream model | Locked target | User accepted `/global/event` as future shared-manager target. | Raise event shape/order/lifecycle/session/replay/artifact gaps as blockers during implementation. |
| 3 | PTY/WebSocket terminal boundary | Locked | User accepted PTY/WebSocket terminal UI outside `OpenCodeControl`. | Keep `!` one-shot shell command in normalized runtime/session scope only. |
| 4 | Native IPC/Tauri/Electron bridge | Locked with parity blocker | User accepted no native IPC port as long as Avalonia has parity. | Raise missing Avalonia callback/runtime seam parity as blocker instead of porting Tauri/Electron IPC. |
| 5 | Desktop shell surfaces | Partially locked with CLI audit | User rejected listed desktop shell surfaces but called out account/provider settings as likely CLI parity. | Audit provider/account/config and other listed shell-like surfaces for hidden CLI parity before excluding. |
| 6 | Composer command parity | Deferred | User asked to circle back after reviewing the whole thing. | Do not change composer direction in this walkthrough until revisited. |
| 7 | Provider/account/config CLI parity | Locked pass-through only | User wants pass-through to OpenCode CLI/runtime and no OpenCodeAvalonia credential storage or security responsibility. | Treat missing pass-through support as blocker; do not add credential storage/auth policy. |
| 8 | Session lifecycle/navigation parity | Locked with CLI-gap escalation | User accepted proposed boundary and clarified subagent/CLI navigation parity must be preserved. | Keep one active session per control and route navigation through normalized contracts/host requests; raise missing CLI session list/resume/subagent parity as blockers. |
| 9 | Approval/question/permission parity | Locked | User accepted proposed boundary. | Match upstream CLI runtime semantics while preserving host-mediated policy/dialog options. |
| 10 | Tool/action visibility parity | Locked for parity pass; advanced override deferred | User accepted visibility parity in scope and host override/control as later advanced option. | Keep current pass visibility-only; require separate plan/contract promotion before host tool override/control. |
| 11 | File/mention/attachment parity | Locked | User accepted recommended boundary. | Preserve CLI-equivalent file search, `@` mentions, and prompt attachments without embedding a file browser/editor. |
| 12 | Persistence/settings/auth/storage boundary | Locked | User accepted host-owned app preferences/settings, storage location, retention policy, workspace identity, app-shell persistence, and native storage mechanisms; provider/account UI may be optional OpenCode pass-through. | Keep OpenCodeAvalonia out of credential storage/auth policy/app settings while preserving reusable mechanics and optional pass-through UI. |
| 12a | Shared coordinator defaulting | Locked | User accepted internal magic coordinator and default startup on first control. | Future implementation should avoid host boilerplate while allowing advanced settings/manual start only as conveniences. |
| 12b | No sidecar pools | Locked | User explicitly rejected separate sidecar pools without firm confirmation. | Treat pool split as out of scope and raise compatibility conflicts to the user instead. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation

Docs-only validation for this work unit:

- `git diff --check`: passed with normal LF-to-CRLF working-tree warnings only.
- Edited-file conflict-marker search: passed with no matches.
- Stale-claim review: PTY/native IPC remain classified outside the reusable control, `/global/event` is a shared-manager candidate rather than implemented behavior, and shared sidecar topology remains marked as promoted but unimplemented.
- Interactive decision ledger review: decisions 1-5 and 7-12 are marked locked/partially locked, with decision 6 deferred until explicit user acceptance.

Product build/test and live sidecar proof are not required for this docs capture, but they remain required for future implementation claims.
