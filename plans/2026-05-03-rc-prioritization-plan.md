# RC Prioritization Plan

Date: 2026-05-03

## Scope

Reprioritize the remaining work from after Work Units 1-5 through first RC, and separate pre-RC requirements from post-RC or advanced work.

This plan starts from the WU1-5 closure baseline where same-workspace shared sidecar leasing, manager-owned `/global/event`, coherent bootstrap facts, route-backed session lifecycle/catalog/navigation facts, no-active-session catalog invalidation, child-route fail-closed behavior, and stale imported model scrubbing are implemented and gap-checked. Cross-workspace one-process sharing is now promoted into pre-RC scope by user decision, but remains unimplemented until the isolation proof in this plan lands.

Current status note, 2026-05-03: the broad read-only research step requested by this plan is recorded in `plans/2026-05-03-rc-broad-research-synthesis-plan.md`. That synthesis raises implementation confidence and records validation matrices, but it does not implement or validate the remaining pre-RC work units.

## Review Input

| Lane | Task id | Scope | Result used |
| --- | --- | --- | --- |
| RC prioritization lane A | `session-id-1155` | Reprioritize remaining work before/after RC | Recommended WU6-WU10, sidecar startup/connection security, DebugHost smoke, WU11, and RC packaging evidence as pre-RC; split advanced work after RC. Later user correction promoted the richer Zellij-parity sample host into pre-RC scope. |
| RC blocker audit lane B | `session-id-1154` | Classify blockers versus nice-to-have/advanced work | Confirmed sidecar startup/connection security can wait until the host/debug shared path is mostly working, but must land before WU11/RC. |
| Runtime/control consolidation lane | `session-id-1153` | Challenge RC order from runtime/control/session-runner scope | Recommended parity intake first, then a runtime-owned lightweight runner seam and `OpenCodeControl` attach/detach before SampleHost proves hidden panes, off panes, fork targets, and cross-workspace behavior. |
| SampleHost consolidation lane | `session-id-1152` | Challenge RC order from SampleHost UX/workflow scope | Recommended moving cross-workspace shared-sidecar isolation before final live multi-workspace SampleHost proof; keep tabs/layout/pane/drag/recovery state sample-owned and require a normalized pane-off lifecycle seam. |
| Integrated RC consolidation lane | `session-id-1151` | Challenge RC order across plan, validation, and release-readiness scope | Recommended broad research next, merging cross-workspace isolation with WU6 safety, merging WU7/WU10 operator parity, moving sidecar security before final smoke/WU11, and treating SampleHost as a late integration proof. |

## Next Broad Research Before Implementation

The next context should run broad read-only research before final implementation plans:

- CLI/Desktop parity for pane off/close/delete/archive, cancel/abort, persisted session history, resume/catalog behavior, fork-from-selected-turn, and notification semantics.
- Cross-workspace one-process sidecar behavior for request directory/header scoping, `/global/event` directory delivery, session catalog isolation, tool/file/shell workspace scoping, and repo instruction context isolation.
- Sidecar startup/connection security for loopback-only binding, endpoint validation, fixed-port behavior, non-loopback hostname treatment, and token/header support or absence.
- SampleHost architecture for project/path name, tab/pane state, Zellij subset, lightweight runners, recovered/hidden-session UX, notification dots, eager startup, and `SampleOrchestration` avoidance.
- Provider/account/config pass-through behavior and the manual QA checkpoint needed before any real OAuth/account claim.
- Transcript layout resilience for dynamic pane resize, layout-aware bottom-follow, off-bottom anchor preservation, and `Risk=TranscriptScroll` coverage.

## Consolidated Current Priority Order

Current next-slice override, 2026-05-04: after the runtime session-runner foundation, cross-workspace/WU6 isolation, and sidecar startup/connection security landed, the user promoted two practical proof-enablers ahead of the remaining runtime parity feature work: first the layout-aware transcript bottom-follow bug fix, then an early Zellij-parity SampleHost proof slice. This early SampleHost slice is allowed specifically to make the multi-workspace/single-sidecar runtime claim visible in a real host shell before continuing WU7/WU8/WU9. It must not implement sample-only runtime workarounds, fallback sidecar pools, fake product behavior, provider/account UI, WU7 tool/action features, WU9 provider/account features, persistence/recovery, `SampleOrchestration`, or host tool mediation. If the early SampleHost proof exposes a reusable runtime/control gap, fix that gap under `src/` or fail closed and report the blocker instead of hiding it in sample glue. Provider setup may remain manually configured through the OpenCode CLI for this proof slice.

### Pre-RC Must Do

1. Broad Parity And Safety Research.
   - Run the read-only research lanes above before final implementation plans. The remaining RC depends on exact OpenCode CLI/Desktop and sidecar route truth for pane off, fork/select-turn, session persistence, cross-workspace isolation, and sidecar security.

2. Runtime Session Runner Foundation.
   - Add a lightweight product/runtime runner seam under `src/` before final SampleHost proof. The runner owns session continuity, event flow, resume, hidden-running state, notifications, close/off, and fork while `OpenCodeControl` attaches/detaches as a UI surface.
   - Keep tabs, panes, layouts, drag/drop, recovered tabs, and workspace chrome out of product contracts; those stay sample-owned unless a minimal generic control-header extension is needed.

3. Cross-Workspace Shared Sidecar Isolation Plus WU6 Safety.
   - Merge cross-workspace one-process proof with WU6 safety semantics because approvals, questions, permissions, cancellation, pending-request reconciliation, `HostBridge` routing, tools/actions, catalogs, events, shell/file operations, and repo instruction context must stay scoped across both sessions and directories before one-process multi-workspace support is claimed.
   - Fail closed if the selected sidecar cannot safely isolate multiple directories in one process; do not substitute sidecar pools while claiming one-process cross-workspace support.

4. Sidecar Startup And Connection Security Audit/Hardening.
   - Harden after the final shared-topology shape is known, but before DebugHost/SampleHost smoke and WU11.
   - Minimum audit topics: loopback-only built-in binding, validation of the sidecar-reported endpoint before creating `HttpClient`, fixed-port behavior, non-loopback `Hostname` treatment, whether the selected sidecar exposes any launch token/header mechanism, and clear separation of advanced `ServerEndpoint` as host-owned trust boundary.
   - Treat `x-opencode-directory` as workspace scoping, not authentication.

5. Operator Parity Bundle: WU7 Tool/Action Visibility Plus WU10 Composer/Fork Reproof.
   - Prove OpenCode-owned tool activity, results, and runtime actions render per session and fail closed when unsupported or disabled.
   - Keep this visibility-only for the parity pass; do not add host tool override/control mediation.
   - Pull payload-derived tool display polish into RC when WU7 touches this area: better tool labels, status text, detail grouping, parsed metadata, patch/apply-progress hints, and raw-detail fallback from existing payloads.
   - Do not add a custom host tool-control seam or block RC on descriptors that require a new upstream/current-sidecar descriptor source.
   - Reprove the current C# composer resolver through the final runner/shared-manager path for text, attachments, `@`, runtime `/`, private runtime-action aliases, `/new`, and one-shot `!`.
   - Include CLI/Desktop-parity fork/select-turn behavior after research: fork only from stable state, target an off/empty pane or require confirmation before replacing a live runner, and use the upstream selected-turn/message boundary rather than silently forking the wrong point.
   - Preserve transactional draft/attachment behavior on success and failure, and keep richer Desktop compose semantics, host slash command execution, command template expansion, and side-effect preview out of RC unless explicitly promoted.

6. Snapshot, Autosave, Import, Export, And Recovery Truth.
   - Prove snapshots and autosave/import/export remain normalized session/operator state only.
   - Do not persist sidecar endpoint, PID, lease id, raw process internals, or host-owned policy.
   - Recheck stale imported safety, action, catalog, capability, runner, and SampleHost binding facts after safety/operator parity work.
   - Persist sample shell state and session ids/bindings only in the sample host; recovered orphan sessions without known tabs go to one mixed-workspace `Recovered` tab with pane-level workspace overrides.

7. WU9 Provider, Account, And Config CLI Pass-Through Audit.
   - Audit upstream CLI/runtime provider, account, and config behavior after the shared runtime foundation is stable.
   - Add only minimum pass-through/status/auth-handshake plumbing when OpenCode runtime owns the behavior.
   - Do not add OpenCodeAvalonia credential storage, auth policy, provider policy, organization policy, app settings, or provider settings ownership.
   - Real OAuth/provider/account claims require explicit manual QA acceptance; otherwise keep parser/transport proof and fail-closed or unsupported wording.

8. Layout-Aware Transcript Bottom-Follow Fix.
   - Fix the latent transcript bottom-lock issue before final SampleHost proof using the layout-aware option from the 2026-05-03 scroll investigation: observe `TranscriptScrollViewer` extent/viewport/layout changes and, while transcript bottom-lock is still active, queue a follow-to-bottom correction after layout settles so normal streaming and compaction-summary streaming stay pinned when content crosses from no-scrollbar to scrollbar-visible.
   - Preserve intentional user-scroll and detail-inspection pauses; do not solve this as a compaction-only special case or only by adding fixed retry passes.

9. DebugHost Integrated Smoke.
   - Use DebugHost as a smoke/manual validation surface after runtime/control gates are in shape, not as architecture authority.
   - Cover one-control startup/reset/shutdown, visible context append, external open routing, optional approval/question bridge, child/fork navigation, diagnostics, same-workspace shared sidecar behavior when multiple controls are exercised, and current-RID dev-sidecar proof.

10. Zellij-Parity Public Sample Host.
   - This is now pre-RC sample/starter work, promoted by user decision after the initial RC prioritization pass.
   - Implement a separate richer sample host around the reusable control after runner/control and cross-workspace seams are stable, while preserving the landed one-control DebugHost.
   - Decide the project/path/name in the sample-host implementation plan; do not recreate the old `samples/OpenCodeAvalonia.SampleHost` path by default and do not create `SampleOrchestration`.
   - Scope first RC sample work to host-owned shell/layout composition: ordinary host-owned tabs with top/left/hidden placement, tab workspace path, selected Zellij layout, tolerant tabless `swap_tiled_layout` parsing, deterministic pane indexes, pane workspace overrides that can change only while off, layout overflow hiding rather than closing sessions, warning triangle for hidden active sessions, notification dot when a runner finishes a turn, one mixed-workspace `Recovered` tab for orphan sessions, and starter docs.
   - Use a lightweight runner per pane assignment. Visible/on panes attach an `OpenCodeControl`; hidden-by-layout and non-selected-tab panes keep runners alive without treating hidden as off. Pane off closes/kills the runner/session according to CLI/Desktop parity after research.
   - Drag/drop uses a dedicated host-provided control-header/chrome grip/context surface, not the whole control body. Dragging over a tab switches tabs; dropping into a slot swaps assignments, including cross-tab swaps.
   - Sample tabs should prove multi-control behavior across same-workspace tabs and at least one different-workspace tab after cross-workspace runtime proof lands. A runtime workspace means the normalized OpenCode working directory plus launch/provenance context used by `OpenCodeAvalonia.Runtime`, not the host tab identity.
   - Do not implement Zellij startup pane creation, Zellij app tabs, commands, CWD execution, plugin panes, embedded editors/browsers/viewers/terminals, PTY behavior, provider configuration ownership, host tool mediation, or command execution as part of the reusable product.
   - Any repeated runtime/session/control integration needed by DebugHost and the sample host should be moved to `src/`, not into a sample orchestration layer.

11. Final RC Polish Sweep.
   - Treat these as RC pull-ins when adjacent to WU6-WU10 or sample-host work, provided they do not create new product seams: payload-derived tool labels/status/detail cleanup, command badges/hints from existing `GET /command`, disabled/unsupported wording, sample-host UX/docs polish, current composer affordance cleanup for `@`, `/`, `/new`, `!`, and attachments, plus obvious accessibility names/focus fixes on touched UI.
   - These are polish only while they use current payloads, current runtime routes, current control contracts, and sample-owned shell state. If a change requires a new upstream route, public host contract, provider credential proof, host tool mediation, or broad UI architecture change, route it back to a specific pre-RC work unit or post-RC/advanced scope instead of treating it as polish.

12. WU11 Windows Current-RID Live Validation Closeout.
   - This is the final integrated evidence gate, not an implementation bucket.
   - Run build, fast tests, relevant slow risk groups, fail-closed validation for changed runtime/control seams, strict `Risk=RuntimeSidecar` with absolute `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`, `Risk=TranscriptScroll` after the layout-aware bottom-follow fix, and docs/status reconciliation after runner, cross-workspace safety, operator parity, DebugHost/sample-host work, and sidecar connection security.
   - Record unavailable provider/manual proof honestly.

13. RC Packaging And Evidence Closeout.
   - Run release build/pack smoke and package inspection before any RC claim, including `dotnet pack OpenCodeAvalonia.sln -c Release` and product-only package shape verification.
   - Tie package version, repo-selected sidecar identity, current-RID-only scope, and known unsupported behavior together in release docs/notes.
   - Verify sample/debug projects remain non-packable samples and are not accidentally shipped as product packages.
   - Do not claim CI, signing, checksum, multi-RID, non-Windows, or package-managed sidecar acquisition unless a later plan explicitly implements and validates them.

### Pre-RC Should Do If Cheap

- Add direct live smoke for representative runtime actions and one-shot `!` shell where feasible.
- Add extra sample-host tabs/layout examples if they clarify host-owned shell composition without becoming architecture authority.
- Clean stale historical-plan wording when it risks reopening rejected or deferred work.

### Post-RC Or Advanced

- Multi-RID sidecar publication, package-managed sidecar acquisition, checksums/signing, release CI evidence, and non-Windows validation.
- Formal accessibility validation.
- Stable `1.0` API minimization and hardened third-party host-provided session compatibility suite.
- Host slash command provider/executor contracts.
- Host tool override/control mediation.
- Tool display descriptors that require a new upstream/current-sidecar descriptor source beyond current payload rendering; payload-derived display polish is RC scope.
- Richer Desktop compose semantics such as file ranges, comments, synthetic notes, comment mentions, and optimistic part projection, preferably through a generic upstream/runtime compose seam.
- Command template expansion, side-effect previews, and MCP/skill/custom command preview behavior beyond current `GET /command` metadata; current command badge/hint polish is RC scope.
- Future standalone or multi-version sidecar compatibility, only if explicitly promoted with a compatibility/version policy.
- Duplicate-controls-attached-to-one-upstream-session policy.
- Speech features.
- Provider-overflow live compaction proof.
- Real provider/LLM quality, latency, quota, and provider-account behavior beyond explicit manual QA claims.

### Host-Owned Or Not Product Scope

- Host app routes, tabs, panes, docking, workspace chrome, app preferences, storage policy, approval policy, and surrounding editor/browser/viewer/terminal surfaces.
- Provider/account UX and credential handling beyond optional OpenCode runtime pass-through/status surfaces.
- Command/MCP/skill/custom-tool configuration UI and organization policy.

## Locked Out Or Rejected

- `SampleOrchestration` or equivalent sample orchestration engine.
- Embedded PTY terminal, editor, browser, or file viewer inside `OpenCodeControl`.
- Arbitrary dynamic sidecar-version support or `/global/capabilities` for unknown sidecars.
- Full OpenCode Desktop shell clone.
- Tauri/Electron IPC porting.
- Official sidecar, old cache, or ambient `PATH` fallback.
- OpenCodeAvalonia-owned credential storage, auth policy, provider policy, app settings, or organization policy.
- Fake catalog/capability/product behavior from autosaves, snapshots, or test fixtures.

## Ordering Rationale

- Broad research comes first because pane off, fork/select-turn, cross-workspace isolation, and sidecar security should follow proven OpenCode CLI/Desktop/runtime behavior rather than guessed policy.
- A lightweight runtime runner must precede the live SampleHost because hidden panes, non-selected tabs, notifications, resume, off semantics, and fork targets should not be implemented as sample-only runtime management.
- Cross-workspace one-process sharing must move before final live multi-workspace SampleHost proof, and it is merged with WU6 safety because directory, session, event, approval, cancellation, tool, shell/file, and instruction-context isolation are the same release claim.
- Sidecar startup/connection security should evaluate the finalized shared-topology shape before DebugHost/SampleHost smoke and before WU11 so WU11 validates final security posture rather than discovering it.
- WU7 and WU10 are consolidated as an operator parity bundle because tool/action visibility, runtime actions, command hints, shell, fork, and composer affordances overlap at the control/operator surface.
- Snapshot/recovery truth follows the runner and safety foundation because runner bindings and sample recovery must not persist sidecar internals or fake catalog/session facts.
- DebugHost/manual smoke should confirm the product path after product gates, not define the product architecture.
- The Zellij sample host remains pre-RC because the starter story is part of RC readiness, but it is a late integration proof around stable product/runtime seams and remains sample-shell behavior rather than reusable-control shell doctrine.
- The layout-aware transcript bottom-follow fix lands before final SampleHost proof because Zellij tabs/panes create resize and scrollbar-threshold churn that should not mask streaming output.
- WU11 and RC packaging/evidence closeout happen last because they are claim/evidence gates.

## Open Decisions And Manual Proof

- Decide during sidecar connection security whether non-loopback built-in `Hostname` is rejected for first RC or allowed only as explicitly advanced/unsupported. Recommendation: keep built-in path loopback-only for RC.
- Provider/account/OAuth claims need explicit manual QA acceptance with covered and uncovered scope.
- If WU7, WU9, or WU10 require new upstream routes, follow the upstream source/artifact intake gate and prove the repo-selected runnable sidecar before product claims.
- Duplicate attach policy remains unresolved and should not be advertised as supported before a future decision.
- Actual RC publication needs package version, release-note wording, and any publishing credentials if release publication is requested.
- Broad research must resolve exact CLI/Desktop parity for pane off/close/delete/archive and fork/select-turn before the runner/off/fork implementation plan claims behavior.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Dispatch xhigh prioritization lanes | Complete | `session-id-1155` and `session-id-1154`. |
| Split pre-RC and post-RC work | Complete | Priority sections above. |
| Exclude confirmed not-doing work | Complete | Locked-out/rejected section. |
| Route sidecar startup/connection security | Complete | Consolidated Pre-RC Must Do item 4; after shared-topology shape is known, before final DebugHost/SampleHost smoke and WU11/RC. |
| Promote Zellij sample host to pre-RC | Complete | User correction after initial RC plan; Pre-RC Must Do item 7 records scope and exclusions. |
| Promote RC polish bundle and sample tabs | Complete | User correction after deferred-item review; Pre-RC Must Do items 7-8 record sample tabs, layout parsing, and polish limits. |
| Promote cross-workspace shared sidecar to pre-RC | Complete | User correction after workspace discussion; consolidated Pre-RC Must Do item 3 records isolation requirements and fail-closed blocker behavior. |
| Promote layout-aware transcript bottom-follow fix to pre-RC | Complete | User correction after scroll investigation; Pre-RC Must Do item 8 records the extent/viewport/layout-aware option and rejects compaction-only or fixed-pass-only handling. |
| Consolidate RC sequence after three xhigh review lanes | Complete | User requested durable lock after `session-id-1153`, `session-id-1152`, and `session-id-1151`; this plan now routes broad research first, runner foundation before SampleHost, cross-workspace safety before live multi-workspace proof, and final SampleHost as late integration proof. |
| Update plan routing/current docs | Complete | Updated `plans/README.md`, `docs/architecture/current-state.md`, `docs/architecture/product-boundary.md`, sample/Zellij decisions, Desktop parity routing docs, and `AGENTS.md`. |
| Validate docs-only plan changes | Complete | Validation section records whitespace, conflict-marker, stale-wording, and diff review evidence. |
| Commit task-branch handoff | Complete | Previous RC prioritization work was pushed to `origin/dev` at `a136b9e`; this follow-up plan update is committed on its task branch after validation. |
| Record 2026-05-04 next-slice override | Complete | User promoted layout-aware transcript bottom-follow and an early no-workaround Zellij-parity SampleHost proof slice before WU7/WU8/WU9 so multi-workspace/single-sidecar behavior can be observed in a real host shell. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None for planning | None | None | None | None | Not needed | Clear | Continue |

## Validation

Docs-only validation required for this planning work:

- `git diff --check`: passed with normal LF-to-CRLF working-tree warnings only.
- Markdown conflict-marker search: passed with no matches.
- Stale/rejected-scope wording search for current Zellij, sample-tab, workspace, cross-workspace, and RC-polish routing: passed for current docs; remaining matches are explicit pre-RC-pending/proof-required wording.
- Reviewed diff/stat: complete for docs-only routing changes after the RC cross-workspace promotion update.
- 2026-05-03 scroll-follow RC plan update: `git diff --check` passed with normal LF-to-CRLF warning only; edited-file conflict-marker search passed with no matches.
- 2026-05-03 consolidated RC sequence lock: `git diff --check` passed with normal LF-to-CRLF warnings only; docs conflict-marker search passed; stale old-order wording search passed after updating historical item-number references.
- 2026-05-04 next-slice override docs update: `git diff --check` passed with normal LF-to-CRLF warnings only; scoped diff review covered `AGENTS.md`, `docs/architecture/current-state.md`, `plans/README.md`, and this plan.

Product build/test/live sidecar proof is not required for this plan-only change.
