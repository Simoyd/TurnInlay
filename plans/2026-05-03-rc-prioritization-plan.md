# RC Prioritization Plan

Date: 2026-05-03

## Scope

Reprioritize the remaining work from after Work Units 1-5 through first RC, and separate pre-RC requirements from post-RC or advanced work.

This plan starts from the WU1-5 closure baseline where same-workspace shared sidecar leasing, manager-owned `/global/event`, coherent bootstrap facts, route-backed session lifecycle/catalog/navigation facts, no-active-session catalog invalidation, child-route fail-closed behavior, and stale imported model scrubbing are implemented and gap-checked. Cross-workspace one-process sharing is now promoted into pre-RC scope by user decision, but remains unimplemented until the isolation proof in this plan lands.

## Review Input

| Lane | Task id | Scope | Result used |
| --- | --- | --- | --- |
| RC prioritization lane A | `session-id-1155` | Reprioritize remaining work before/after RC | Recommended WU6-WU10, sidecar startup/connection security, DebugHost smoke, WU11, and RC packaging evidence as pre-RC; split advanced work after RC. Later user correction promoted the richer Zellij-parity sample host into pre-RC scope. |
| RC blocker audit lane B | `session-id-1154` | Classify blockers versus nice-to-have/advanced work | Confirmed sidecar startup/connection security can wait until the host/debug shared path is mostly working, but must land before WU11/RC. |

## Current Priority Order

### Pre-RC Must Do

1. WU6 Safety Semantics Under Shared Topology.
   - Prove approvals, questions, permissions, cancellation, pending-request reconciliation, and `HostBridge` routing stay session-scoped with same-workspace and cross-workspace sessions sharing one sidecar and one manager-owned `/global/event` stream.
   - This is the highest remaining runtime safety blocker because shared topology should not be release-claimed if operator decisions can leak across sessions.

2. WU7 Tool And Runtime Action Visibility.
   - Prove OpenCode-owned tool activity, results, and runtime actions render per session and fail closed when unsupported or disabled.
   - Keep this visibility-only for the parity pass; do not add host tool override/control mediation.
   - Pull payload-derived tool display polish into RC when WU7 touches this area: better tool labels, status text, detail grouping, parsed metadata, patch/apply-progress hints, and raw-detail fallback from existing payloads.
   - Do not add a custom host tool-control seam or block RC on descriptors that require a new upstream/current-sidecar descriptor source.

3. WU8 Snapshot, Autosave, Import, And Export Truth Under Shared Topology.
   - Prove snapshots and autosave/import/export remain normalized session/operator state only.
   - Do not persist sidecar endpoint, PID, lease id, raw process internals, or host-owned policy.
   - Recheck stale imported safety, action, catalog, and capability facts after WU6-WU7.

4. WU9 Provider, Account, And Config CLI Pass-Through Audit.
   - Audit upstream CLI/runtime provider, account, and config behavior after the shared runtime foundation is stable.
   - Add only minimum pass-through/status/auth-handshake plumbing when OpenCode runtime owns the behavior.
   - Do not add OpenCodeAvalonia credential storage, auth policy, provider policy, organization policy, app settings, or provider settings ownership.
   - Real OAuth/provider/account claims require explicit manual QA acceptance; otherwise keep parser/transport proof and fail-closed or unsupported wording.

5. WU10 Composer Affordance Reproof Under Shared Manager.
   - Reprove the current C# composer resolver through the final shared manager path for text, attachments, `@`, runtime `/`, private runtime-action aliases, `/new`, and one-shot `!`.
   - Preserve transactional draft/attachment behavior on success and failure.
   - Pull current-affordance composer polish into RC when WU10 touches this area: clearer disabled/unsupported wording, command/source badges and hints from existing `GET /command` data, runtime-action alias clarity, attachment/mention suggestion cleanup, and draft-preservation error UX.
   - Do not promote richer Desktop compose semantics, host slash command execution, command template expansion, or side-effect preview into RC scope.

6. DebugHost/Manual Host Smoke.
   - Use DebugHost as a smoke/manual validation surface after WU6-WU10 are in shape.
   - Cover one-control startup/reset/shutdown, visible context append, external open routing, optional approval/question bridge, child/fork navigation, diagnostics, same-workspace shared sidecar behavior when multiple controls are exercised, and current-RID dev-sidecar proof.
   - DebugHost remains a proof/debug host, not architecture authority and not the richer Zellij sample host.

7. Zellij-Parity Public Sample Host.
   - This is now pre-RC sample/starter work, promoted by user decision after the initial RC prioritization pass.
   - Implement a separate richer sample host around the reusable control while preserving the landed one-control DebugHost.
   - Decide the project/path/name in the sample-host implementation plan; do not recreate the old `samples/OpenCodeAvalonia.SampleHost` path by default and do not create `SampleOrchestration`.
   - Scope first RC sample work to host-owned shell/layout composition: a tolerant, tabless Zellij `swap_tiled_layout` parser, a host-owned panel model, layout cycling/selection, diagnostics for unsupported layout syntax, one or more embedded `OpenCodeControl` panels when useful, and starter docs showing how downstream hosts can compose around the control.
   - Include ordinary host-owned sample tabs for RC because downstream hosts need to see multiple operator surfaces. These are sample shell tabs, not Zellij `tab` semantics and not `OpenCodeControl`-owned routing.
   - A sample tab may contain a Zellij-arranged panel set or one focused control/panel; the tab strip, selected tab, tab lifecycle, and any cross-session navigation remain sample-host state.
   - For RC, sample tabs should prove multi-control behavior across same-workspace tabs and at least one different-workspace tab once the cross-workspace runtime proof lands. A runtime workspace means the normalized OpenCode working directory plus launch/provenance context used by `OpenCodeAvalonia.Runtime`, not the host tab identity.
   - Do not implement Zellij startup pane creation, Zellij app tabs, commands, CWD execution, plugin panes, embedded editors/browsers/viewers/terminals, PTY behavior, provider configuration ownership, host tool mediation, or command execution as part of the reusable product.
   - Any repeated runtime/session/control integration needed by DebugHost and the sample host should be moved to `src/`, not into a sample orchestration layer.

8. RC Polish Bundle.
   - Treat these as RC pull-ins when adjacent to WU6-WU10 or sample-host work, provided they do not create new product seams: payload-derived tool labels/status/detail cleanup, command badges/hints from existing `GET /command`, disabled/unsupported wording, sample-host UX/docs polish, current composer affordance cleanup for `@`, `/`, `/new`, `!`, and attachments, plus obvious accessibility names/focus fixes on touched UI.
   - These are polish only while they use current payloads, current runtime routes, current control contracts, and sample-owned shell state. If a change requires a new upstream route, public host contract, provider credential proof, host tool mediation, or broad UI architecture change, route it back to a specific pre-RC work unit or post-RC/advanced scope instead of treating it as polish.
   - Fix the latent transcript bottom-lock issue before RC using the layout-aware option from the 2026-05-03 scroll investigation: observe `TranscriptScrollViewer` extent/viewport/layout changes and, while transcript bottom-lock is still active, queue a follow-to-bottom correction after layout settles so normal streaming and compaction-summary streaming stay pinned when content crosses from no-scrollbar to scrollbar-visible. Preserve intentional user-scroll and detail-inspection pauses; do not solve this as a compaction-only special case or only by adding fixed retry passes.

9. Cross-Workspace Shared Sidecar Isolation.
   - This is now a pre-RC critical feature, promoted by user decision after the RC polish/sample-tabs pass.
   - Implement one runtime-owned app/process sidecar lease that can safely serve multiple normalized workspace directories in one host process when launch/provenance settings and selected custom sidecar identity are compatible.
   - Keep host tabs separate from runtime workspace identity: tabs are sample-shell UI; workspaces are runtime request/event directory contexts.
   - Required proof: request headers/directories are set per operation, `/global/event` directory filtering isolates events, session catalogs and child-session facts stay workspace-scoped, approvals/questions/permissions/cancellation/tool activity/runtime actions do not cross sessions or directories, shell/file/tool operations use the intended workspace, and repo-local instruction contexts such as `AGENTS.md` do not bleed across folders.
   - Do not create speculative sidecar pools as the solution. If the selected sidecar cannot safely isolate multiple directories in one process, record a blocker and fail closed rather than quietly reverting to separate processes while claiming cross-workspace support.

10. Sidecar Startup And Connection Security Audit/Hardening.
   - This is pre-RC release-readiness/security work, not provider/account auth and not advanced host functionality.
   - It can wait until DebugHost, the Zellij sample host, and the shared built-in path are mostly working, because the audit should evaluate the real startup/connection shape.
   - It must land before WU11 and before RC.
   - Minimum audit topics: loopback-only built-in binding, validation of the sidecar-reported endpoint before creating `HttpClient`, fixed-port behavior, non-loopback `Hostname` treatment, whether the selected sidecar exposes any launch token/header mechanism, and clear separation of advanced `ServerEndpoint` as host-owned trust boundary.
   - Treat `x-opencode-directory` as workspace scoping, not authentication.
   - If the selected sidecar has no auth token/header mechanism, first RC may document the security posture as repo-selected sidecar identity plus local loopback-only binding, not authenticated remote-server support.

11. WU11 Windows Current-RID Live Validation Closeout.
   - This is the final integrated evidence gate, not an implementation bucket.
   - Run build, fast tests, relevant slow risk groups, fail-closed validation for changed runtime/control seams, strict `Risk=RuntimeSidecar` with absolute `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`, `Risk=TranscriptScroll` after the layout-aware bottom-follow fix, and docs/status reconciliation after WU6-WU10, DebugHost/sample-host work, and sidecar connection security.
   - Record unavailable provider/manual proof honestly.

12. RC Packaging And Evidence Closeout.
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

- WU6 must precede broader shared-topology claims because it proves safety isolation for decisions and cancellation.
- WU7 and WU8 should follow WU6 because tool/action visibility and persisted state depend on correct session scoping.
- WU9 should wait until the shared runtime foundation is stable because provider/account/config audit can otherwise be confused with startup/security or shell policy.
- WU10 should reproof composer behavior after runtime safety, action, snapshot, and provider/classification work has settled.
- DebugHost/manual smoke should confirm the product path after the product gates, not define the product architecture.
- The Zellij sample host is now pre-RC because the starter story is part of the RC readiness target; it remains sample-shell behavior and must not pull shell doctrine into the reusable control.
- Host sample tabs are pre-RC sample-shell behavior because they demonstrate multiple operator surfaces; they do not redefine runtime workspace.
- Cross-workspace one-process sharing is pre-RC because the richer host sample should model Desktop-like app-wide sidecar use across tabs/workspaces, but it must land as runtime isolation proof rather than sample-only orchestration.
- Sidecar startup/connection security should evaluate the mostly-working built-in/shared/sample path, including same-workspace and cross-workspace sample tabs, but it must land before WU11 because WU11 should validate final security posture rather than discover it.
- WU11 and RC packaging/evidence closeout happen last because they are claim/evidence gates.

## Open Decisions And Manual Proof

- Decide during sidecar connection security whether non-loopback built-in `Hostname` is rejected for first RC or allowed only as explicitly advanced/unsupported. Recommendation: keep built-in path loopback-only for RC.
- Provider/account/OAuth claims need explicit manual QA acceptance with covered and uncovered scope.
- If WU7, WU9, or WU10 require new upstream routes, follow the upstream source/artifact intake gate and prove the repo-selected runnable sidecar before product claims.
- Duplicate attach policy remains unresolved and should not be advertised as supported before a future decision.
- Actual RC publication needs package version, release-note wording, and any publishing credentials if release publication is requested.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Dispatch xhigh prioritization lanes | Complete | `session-id-1155` and `session-id-1154`. |
| Split pre-RC and post-RC work | Complete | Priority sections above. |
| Exclude confirmed not-doing work | Complete | Locked-out/rejected section. |
| Route sidecar startup/connection security | Complete | Pre-RC Must Do item 10; after functional shared/sample path, before WU11/RC. |
| Promote Zellij sample host to pre-RC | Complete | User correction after initial RC plan; Pre-RC Must Do item 7 records scope and exclusions. |
| Promote RC polish bundle and sample tabs | Complete | User correction after deferred-item review; Pre-RC Must Do items 7-8 record sample tabs, layout parsing, and polish limits. |
| Promote cross-workspace shared sidecar to pre-RC | Complete | User correction after workspace discussion; Pre-RC Must Do item 9 records isolation requirements and fail-closed blocker behavior. |
| Promote layout-aware transcript bottom-follow fix to pre-RC | Complete | User correction after scroll investigation; Pre-RC Must Do item 8 records the extent/viewport/layout-aware option and rejects compaction-only or fixed-pass-only handling. |
| Update plan routing/current docs | Complete | Updated `plans/README.md`, `docs/architecture/current-state.md`, `docs/architecture/product-boundary.md`, sample/Zellij decisions, Desktop parity routing docs, and `AGENTS.md`. |
| Validate docs-only plan changes | Complete | Validation section records whitespace, conflict-marker, stale-wording, and diff review evidence. |
| Commit task-branch handoff | Complete | Previous RC prioritization work was pushed to `origin/dev` at `a136b9e`; this follow-up plan update is committed on its task branch after validation. |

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

Product build/test/live sidecar proof is not required for this plan-only change.
