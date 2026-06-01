# First Release Desktop Parity Scope Plan

Date: 2026-05-03

## Scope

Lock the Desktop/CLI parity review into first-release versus advanced/deferred scope after three read-only `gpt-5.5`/`xhigh` review lanes.

This is planning and documentation only. It does not implement shared sidecar topology, `/global/event` fanout, provider/account pass-through, or any other runtime/control behavior.

## Review Lane Record

| Lane | Task id | Focus | Result used |
| --- | --- | --- | --- |
| 1 | `session-id-1161` | First-release parity scope | Recommended single-session operator parity as the honest release target and warned against Desktop shell claims. |
| 2 | `session-id-1160` | Deferred and rejected parity scope | Classified shell, terminal, editor/browser/viewer, host command/tool override, multi-RID, and formal accessibility work as rejected, host-owned, design-only, or post-RC unless promoted. |
| 3 | `session-id-1159` | Implementation sequence and validation | Recommended shared sidecar first, then global event fanout, bootstrap/capability state, safety/lifecycle seams, storage, provider pass-through, composer, and tool descriptors. |

The lanes were read-only. Two lanes reported that the new seam docs were missing because they reviewed from a checkout that did not include this task branch's newly created files. The coordinator treated that as a checkout visibility caveat, not as a product finding, and verified the files in this task worktree before applying the synthesis.

## First-Release Scope

First release should target an honest reusable OpenCode operator framework, not an Avalonia clone of OpenCode Desktop.

| Area | First-release classification | Why it belongs now |
| --- | --- | --- |
| Current-RID custom sidecar startup and provenance | Required | A release cannot honestly claim built-in OpenCode support without fail-closed custom-sidecar startup and artifact identity proof. |
| Automatic shared app/process sidecar manager | Required for a framework release that claims multi-control host readiness | Downstream ADE hosts should not build their own sidecar singleton just to place two controls in one process. |
| `/global/event` demux/fanout for the shared manager | Required if shared sidecar lands | One shared sidecar needs one manager-owned event stream with per-session isolation; controls must not parse raw desktop envelopes. |
| One-control/one-active-session lifecycle | Required | Keeps the reusable control boundary clear while allowing hosts to own tabs, panes, and navigation. |
| Session list/resume/child-session facts and navigation requests | Required parity seam | CLI-equivalent session and subagent navigation facts must be exposed through normalized contracts without turning the control into a router. |
| Approvals, questions, permissions, cancellation, and safety UI | Required | Safety-sensitive runtime semantics need to be visible and host-mediatable before release claims. |
| Tool/action visibility | Required | OpenCode owns execution, but the control must surface activity/results and fail closed for unsupported actions. |
| File search, `@` mentions, attachments, runtime `/` commands, `/new`, and one-shot `!` | Required within current supported semantics | These are the power-user composer affordances that belong inside one active session and are already route-backed or contract-backed. |
| Provider/account/config boundary audit | Required as an audit of current provider/model facts and explicitly promoted non-secret pass-through/status seams, not as settings UI | Provider behavior can be CLI parity hidden behind Desktop settings, but OpenCodeAvalonia consumes OpenCode-owned provider/model state by default and must not own credentials, account state, provider settings, or auth policy. |
| Snapshot/autosave/import/export posture under shared topology | Required | Shared sidecar work must not leak process/runtime internals into persisted snapshots or host-owned storage policy. |
| Capability/fail-closed truth | Required | Imported snapshots and stale capability rows must not advertise unsupported routes, commands, actions, or sidecar features. |
| Windows/current-RID validation for touched runtime/control seams | Required | First release is current-RID only, so local proof should be strong on that path instead of broad but unproven. |

## Locked Out Of The Reusable Product

These items are not just deferred first-release work. They are locked out of the reusable OpenCodeAvalonia product/control boundary unless a future durable decision explicitly changes that boundary.

| Area | Lockout rule | Why |
| --- | --- | --- |
| Full OpenCode Desktop shell parity as a product target | Do not build an Avalonia clone of OpenCode Desktop or one canonical ADE shell. | This repo ships an embeddable framework/control, not a final shell. |
| Tauri/Electron native IPC bridge as a mechanism | Do not port the native IPC mechanism. | Avalonia/.NET is already native; missing callbacks/routes are blockers to raise, not reasons to recreate web-renderer IPC. |
| PTY terminal/WebSocket terminal UI inside `OpenCodeControl` | Do not embed an interactive terminal/console in the reusable control. | `!` remains one-shot runtime shell execution rendered as session/tool output. |
| Embedded editor, browser, or general file-viewer panes inside `OpenCodeControl` | Do not embed these surfaces in the reusable control. | The control raises external-open/navigation requests; surrounding surfaces belong outside the control. |
| OpenCodeAvalonia-owned credential storage, auth policy, provider policy, account/org policy, token refresh, or provider settings ownership | Do not make OpenCodeAvalonia the credential store or auth/policy authority. | Provider/account behavior is OpenCode/provider-owned by default; optional pass-through/status seams require explicit promotion and must stay non-secret unless OpenCode runtime owns the full auth flow. |
| `SampleOrchestration` or an equivalent sample orchestration engine | Do not create it. | Duplicated integration code belongs under `src/`, not a sample architecture layer. |
| Speculative separate sidecar pools | Do not use pools as an implementation escape hatch without firm user confirmation. | The locked target is one compatible app/process sidecar; compatibility gaps are blockers to resolve or raise. |
| Porting Desktop TypeScript/Solid composer internals into product code | Do not copy app UI internals into Avalonia product code. | Desktop/app code is a semantic reference; reusable semantics should live in normalized contracts or generic upstream/runtime seams. |

## Host-Owned Scope

These are valid concerns for downstream hosts or sample shells, but they are not OpenCodeAvalonia reusable product obligations.

| Area | Owner | OpenCodeAvalonia posture |
| --- | --- | --- |
| App routes, tabs, panes, docking, navigation stack, workspace chrome, and window layout | Host app | Expose normalized session/navigation requests; do not own the shell. |
| Updater UI, window controls, app preferences, native settings, and workspace identity | Host app | Provide runtime/control mechanics only where reusable; do not own app policy. |
| Storage location, retention policy, autosave enablement policy, and app-shell persistence | Host app | Provide snapshot/import/export/autosave mechanics inside host-approved storage roots. |
| Surrounding editor, browser, file viewer, and terminal surfaces | Downstream host app outside this repo | Raise external-open requests or one-shot runtime shell output; do not embed the surfaces in product code or bundled sample hosts. |
| Approval policy and optional approval/question dialogs | Host app | Surface pending decisions and route to `HostBridge` only when enabled. |
| Provider/account UX and credential handling | Host app and OpenCode runtime | OpenCodeAvalonia may provide optional replaceable non-secret pass-through/status UI only after explicit promotion. |
| Command/MCP/skill/custom-tool configuration UI and organization policy | Host app and OpenCode runtime | Runtime command discovery/execution stays pass-through; OpenCodeAvalonia does not own config policy. |

## Advanced Or Deferred OpenCodeAvalonia Work

These may become OpenCodeAvalonia work later, but they are not first-release parity blockers and require explicit promotion before implementation.

| Area | Deferred classification | Rule |
| --- | --- | --- |
| Host slash command provider/executor contract | Design-only | Add only after a separate host command contract is promoted. |
| Host tool override/control mediation | Advanced/deferred | Current parity pass is visibility-only; OpenCode keeps built-in tool execution. |
| Advanced OpenCode route clients/playbooks | Advanced/deferred | Do not wrap every OpenCode route by default; add typed host-builder clients only for promoted route families and otherwise teach downstream fork/extension patterns. |
| Rich Desktop compose semantics such as file ranges, comments, synthetic notes, comment metadata, comment mentions, optimistic part projection | Deferred until explicitly promoted | If promoted, prefer a generic upstream/runtime compose-resolution seam. |
| Deeper command preview/template expansion/side-effect preview | Polish/deferred | Runtime command discovery/execution is the parity path for first release. |
| Zellij-parity public sample host | Superseded by RC prioritization as pre-RC sample/starter work | Useful starter material, but still not reusable-control product scope. |
| Multi-RID sidecar distribution, package acquisition, signing/checksum policy, CI/release evidence | Future release-readiness work | First RC remains current-RID only. |
| Formal accessibility validation | Post-RC | Obvious accessibility fixes remain expected when UI is touched. |
| Stable API minimization beyond already-landed cleanup | Future readiness | Do not block this parity pass unless a touched API would create a false first-release promise. |

## Recommended Next Parity Plan

The detailed implementation route now lives in `plans/2026-05-03-first-release-parity-implementation-plan.md`. It is dependency-ordered and validation-heavy:

1. Implement runtime-owned shared custom sidecar leasing in `OpenCodeAvalonia.Runtime` with startup coalescing, reference counting, per-control session isolation, and no normal host endpoint boilerplate.
2. Implement manager-owned `/global/event` evaluation and demux/fanout, or stop with a blocker if the selected current-RID custom sidecar lacks the required event shape, ordering, lifecycle, or session-correlation support.
3. Harden bootstrap/capability state so provider/model/agent/command/action/session facts are loaded through one coherent runtime snapshot and stale imported capabilities cannot advertise unsupported behavior.
4. Close safety and lifecycle parity: approvals/questions/permissions, cancellation, session list/resume, new conversation, and child/subagent navigation requests.
5. Prove snapshot/autosave/import/export behavior under shared-sidecar topology without persisting raw sidecar/process internals or host-owned policy.
6. Audit provider/account/config CLI parity and add only explicitly promoted non-secret pass-through/status/auth-handshake plumbing that avoids credential storage and auth policy ownership.
7. Recheck file mention, attachment, runtime command, runtime action, `/new`, and `!` composer paths under the shared manager; keep the C# resolver unless richer file-range/comment/context semantics are explicitly promoted.
8. Add upstream/current-sidecar tool display descriptors only as visibility metadata; preserve local parser fallbacks and avoid host tool mediation.

Advanced samples/playbooks are the sustainability escape hatch for obscure OpenCode features that are not part of the reusable operator foundation. They may show how an ADE implementer classifies a feature, forks or extends `src`, validates a selected sidecar artifact, or uses host-owned external `ServerEndpoint` mode, but they must stay non-authoritative and must not create `SampleOrchestration` or imply a standing obligation to wrap every upstream API.

## Validation Expectations For Future Implementation

| Work unit | Minimum evidence before claiming support |
| --- | --- |
| Shared sidecar manager | Unit/fake lifecycle tests, two controls/two sessions sharing one endpoint, reference-counted disposal proof, and live current-RID custom-sidecar proof. |
| `/global/event` fanout | Fake SSE envelope tests for `{ directory, payload }`, session isolation tests, reconnect/error tests, and live current-RID sidecar proof or fail-closed gating. |
| Bootstrap/capability truth | Route tests for providers, agents, commands, actions, session lists, permissions/questions, and snapshot import downgrade tests. |
| Approvals/questions/session lifecycle | Runtime fake-server tests plus control UI tests for pending request display, host bridge routing, reply/reject/cancel, and navigation event emission. |
| Provider/account boundary audit | Source/route audit and fake route parsing tests first for explicitly promoted status/pass-through seams; real provider/OAuth behavior requires an explicit manual QA acceptance checkpoint only if claimed. |
| Composer/tool visibility follow-up | Tests proving runtime delegation, fail-closed unsupported behavior, draft preservation on failures, descriptor precedence, and no host tool-control implication. |

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Dispatch three xhigh review lanes | Complete | Task ids recorded above. |
| Classify first-release parity scope | Complete | First-release scope table in this plan and `docs/reference/desktop-parity-seams.md`. |
| Split locked-out, host-owned, and deferred scope | Complete | Separate sections in this plan and `docs/reference/desktop-parity-seams.md`. |
| Lock next implementation sequence | Complete | Recommended next parity plan in this plan. |
| Update durable routing docs | Complete | `plans/README.md`, `docs/architecture/current-state.md`, `docs/README.md`, `docs/decisions/2026-05-03-desktop-parity-seam-decisions.md`, and `docs/reference/desktop-parity-seams.md`. |
| Validate docs-only changes | Complete | Validation section records whitespace, conflict-marker, stale-wording, and diff review evidence. |
| Record task-branch handoff requirement | Complete | Local commit is required by workflow; final response records the actual commit hash. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation

Docs-only validation for this work unit:

- `git diff --check`: passed with normal LF-to-CRLF working-tree warnings only.
- Conflict-marker search over Markdown docs/plans: passed with no matches.
- Stale contradiction search for Desktop shell/native IPC/PTY/host-tool/multi-RID/formal-accessibility items promoted as first-release requirements: passed with no matches after the locked-out/host-owned/deferred split.
- Old combined-bucket wording search: passed with no matches for stale `advanced/deferred/rejected/host-owned` bucket labels in current parity docs.
- Tracked diff review: completed after the split.

Product build/test and live sidecar proof are not required because this work only changes documentation and planning scope. They are required for future implementation claims.
