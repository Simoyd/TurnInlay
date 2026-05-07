# Desktop Parity Seams Capture Plan

Date: 2026-05-03

## Current Status Supersession

This remains the historical seam-capture record. Later WU1-5 work implemented same-workspace managed built-in shared sidecar leasing, manager-owned `/global/event` demux/fanout, shared bootstrap facts, and route-backed session lifecycle/catalog/navigation facts. Cross-workspace one-process sharing is now promoted to pre-RC by `plans/2026-05-03-rc-prioritization-plan.md`, but still requires directory/request/event/session isolation proof; public manager APIs, broader shared-topology safety/tool/snapshot/provider/composer claims, and release closeout remain pending unless a later plan explicitly closes them.

## Scope

Capture the seam research and user decisions from the shared-sidecar discussion so future contexts can continue without relying on transient chat memory.

This was a documentation/decision capture only at execution time. Later WU1-5 work implemented same-workspace managed built-in shared leasing and manager-owned `/global/event` fanout; PTY/terminal UI remains outside the reusable control boundary.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Capture Venn-style seam summary | Complete | `docs/reference/desktop-parity-seams.md`. |
| List desktop parity decisions | Complete | `docs/reference/desktop-parity-seams.md` and `docs/decisions/2026-05-03-desktop-parity-seam-decisions.md`. |
| Lock native IPC as not needed | Complete | Desktop parity decision records Avalonia/.NET as native layer and rejects Tauri/Electron IPC porting. |
| Lock PTY terminal outside reusable control | Complete | Desktop parity decision and product boundary classify PTY terminal UI with external editor/browser/viewer surfaces. |
| Preserve shared sidecar direction | Complete | Reference routes shared-manager event fanout to runtime and points back to the shared sidecar topology decision. |
| Track interactive user walkthrough decisions | Complete | `docs/reference/desktop-parity-seams.md` now records decisions 1-12 as locked/partially locked, including the follow-up lock for decision 6 composer command parity. |
| Run three xhigh parity scope review lanes | Complete | Recorded in `plans/2026-05-03-first-release-desktop-parity-scope-plan.md`. |
| Classify first-release, locked-out, host-owned, and deferred parity scope | Complete | `docs/reference/desktop-parity-seams.md`, `docs/decisions/2026-05-03-desktop-parity-seam-decisions.md`, and `plans/2026-05-03-first-release-desktop-parity-scope-plan.md`. |

## Interactive Decision Walkthrough Ledger

| # | Topic | State | Evidence | Next honest action |
| --- | --- | --- | --- | --- |
| 1 | Sidecar topology | Locked | User accepted one runtime-owned shared custom sidecar per app/process. | Use as target topology for future implementation plans. |
| 2 | Event stream model | Locked target, partially implemented later | User accepted `/global/event` as the shared-manager target; WU1-5 later implemented manager-owned `/global/event` demux/fanout for the same-workspace managed built-in path. | Keep cross-workspace sharing, replay, broader safety/tool/composer/release validation, and unsupported-artifact behavior as blockers until separately proven. |
| 3 | PTY/WebSocket terminal boundary | Locked | User accepted PTY/WebSocket terminal UI outside `OpenCodeControl`. | Keep `!` one-shot shell command in normalized runtime/session scope only. |
| 4 | Native IPC/Tauri/Electron bridge | Locked with parity blocker | User accepted no native IPC port as long as Avalonia has parity. | Raise missing Avalonia callback/runtime seam parity as blocker instead of porting Tauri/Electron IPC. |
| 5 | Desktop shell surfaces | Partially locked with CLI audit | User rejected listed desktop shell surfaces but called out account/provider settings as likely CLI parity. | Audit provider/account/config and other listed shell-like surfaces for hidden CLI parity before excluding. |
| 6 | Composer command parity | Locked | User accepted keeping current C# compose resolution while reviewing Desktop/app as semantic reference, treating command preview/resolution as polish rather than a parity blocker, keeping host slash commands design-only, keeping the command palette control-local, and preserving private runtime-action slash aliases. | Keep runtime-route-first composer parity; promote upstream generic compose resolution only if richer file-range/comment/context semantics become current scope. |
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

## Three-Lane Review Synthesis

The follow-up review used three read-only `gpt-5.5`/`xhigh` lanes:

- `session-id-1161`: first-release scope review.
- `session-id-1160`: deferred/rejected scope review.
- `session-id-1159`: implementation sequence and validation review.

The synthesis is now locked in `plans/2026-05-03-first-release-desktop-parity-scope-plan.md` and narrowed by `plans/2026-05-07-provider-boundary-samplehost-evidence-plan.md`. First-release parity is limited to the reusable operator control/runtime foundation: custom current-RID sidecar truth, shared sidecar readiness when multi-control support is claimed, manager-owned event fanout, one-active-session lifecycle, session/subagent navigation facts, approvals/questions/permissions, tool/action visibility, current composer affordances, provider/account boundary audit, snapshot truth, and fail-closed validation.

The non-first-release scope is split into three buckets. Locked-out product/control features include full OpenCode Desktop shell parity as a product target, Tauri/Electron IPC as a mechanism, embedded PTY/editor/browser/viewer surfaces inside `OpenCodeControl`, OpenCodeAvalonia-owned credential/auth/provider policy, `SampleOrchestration`, speculative sidecar pools, and porting Desktop TypeScript/Solid composer internals. Host-owned scope includes routes/tabs/panes/workspace chrome, app preferences, storage policy, surrounding editor/browser/viewer/terminal surfaces, approval policy, provider/account UX/credentials, and command/MCP/skill/custom-tool configuration policy. Deferred OpenCodeAvalonia work includes host command and host tool-control contracts, richer compose semantics via future seams, command preview polish, Zellij sample-host work, multi-RID release readiness, formal accessibility validation, and broader stable API minimization unless a later user decision explicitly promotes one item.

## Validation

Docs-only validation for this work unit:

- `git diff --check`: passed with normal LF-to-CRLF working-tree warnings only.
- Edited-file conflict-marker search: passed with no matches.
- Stale-claim review: PTY/native IPC remain classified outside the reusable control; later WU1-5 work implemented same-workspace shared leasing and manager-owned `/global/event` fanout for the managed built-in path while cross-workspace isolation and broader safety/tool/composer/release work remain pending. Cross-workspace is now pre-RC pending, not post-RC.
- Interactive decision ledger review: decisions 1-12 are marked locked/partially locked; decision 6 is now locked after follow-up review.
- Follow-up decision-6 lock validation: `git diff --check` passed with normal LF-to-CRLF warnings only, anchored edited-file conflict-marker search passed with no matches, and stale-deferred search found no remaining `Composer command parity` deferred claim in current docs.
- First-release/deferred scope validation: three xhigh review lanes completed, `git diff --check` passed with normal LF-to-CRLF warnings only, Markdown conflict-marker search passed with no matches, and stale contradiction search found no Desktop shell/native IPC/PTY/host-tool/multi-RID/formal-accessibility promotion to first-release requirements.
- Non-first-release bucket split validation: `git diff --check` passed with normal LF-to-CRLF warnings only, Markdown conflict-marker search passed with no matches, stale combined-bucket wording search passed with no matches, and stale contradiction search found no Desktop shell/native IPC/PTY/host-tool/multi-RID/formal-accessibility promotion to first-release requirements.

## Composer Decision Notes

Decision 6 follow-up clarified that OpenCodeAvalonia is not trying to reuse Desktop's TypeScript/Solid composer code directly. The accepted posture is to keep a C# composer resolver because the host/control language and UI stack are different, while reviewing Desktop/app behavior as the semantic reference for equivalent runtime prompt parts.

The currently duplicated compose behavior is narrow draft-to-prompt-part construction. It is acceptable for the present scope because OpenCodeAvalonia already preserves the important runtime-backed composer parity: text prompt parts, file/image attachments, `@` file and agent mentions, runtime slash command discovery/execution, private control-local runtime-action aliases, `/new`, and one-shot `!` shell execution.

Desktop's richer compose features are not current reusable-control requirements: selected file ranges, file comments, synthetic comment notes, comment metadata, mentions inside comments, and optimistic message-part projection. If those become current scope, the next honest action is to prefer a generic upstream/runtime compose-resolution seam instead of porting Desktop internals into Avalonia.

Command preview/resolution was reviewed as non-blocking polish. Runtime discovery and execution already provide the parity path; deeper previews of expanded command templates, MCP/skill rendering, subtask behavior, or side effects are future polish unless separately promoted.

Product build/test and live sidecar proof are not required for this docs capture, but they remain required for future implementation claims.
