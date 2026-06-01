# RC Prioritization Plan

Date: 2026-05-03

## Scope

Reprioritize the remaining work from after Work Units 1-5 through first RC, and separate pre-RC requirements from post-RC or advanced work.

This plan starts from the WU1-5 closure baseline where same-workspace shared sidecar leasing, manager-owned `/global/event`, coherent bootstrap facts, route-backed session lifecycle/catalog/navigation facts, no-active-session catalog invalidation, child-route fail-closed behavior, and stale imported model scrubbing are implemented and gap-checked. Cross-workspace one-process sharing is now promoted into pre-RC scope by user decision, but remains unimplemented until the isolation proof in this plan lands.

Current status note, 2026-05-28: active-run follow-up steering has a local normalized control/runtime implementation by explicit user promotion and max-confidence review. It keeps ordinary submit ready-only, adds a separate prompt-only follow-up path, and has linux-x64 current-RID selected-sidecar proof through `Risk=RuntimeSidecar`; broader Windows/current-RID WU11 release evidence remains later.

Current status note, 2026-05-29: transcript text selection recovery is a visible pre-RC quality gate after user screenshots showed normal bubbles cannot select multiple visible lines and fenced code blocks cannot be pointer-selected. Route through `plans/2026-05-29-transcript-selection-recovery-plan.md`. User decision is locked: code blocks must keep syntax highlighting and must support selection; plain-text code blocks are not an acceptable fallback.

Current status note, 2026-05-31: the WSL test-client route is managed Ubuntu WSL only. The manual WSL external-server path is rejected for the RC test-client direction because it adds setup and security surface without value for the desired simple smoke path. Route implementation planning through `plans/2026-05-31-managed-ubuntu-wsl-self-provisioning-plan.md`: the packaged Windows app/runtime, not `run-windows.cmd`/`debug-windows.cmd`, should install/verify the packaged Ubuntu `linux-x64` repo-selected custom sidecar inside Ubuntu WSL and launch managed WSL without requiring an operator-started `opencode serve` or manual `OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH` setup. Wrappers may remain dev convenience only.

Current status note, 2026-05-31: after the WSL/Windows-sidecar route and transcript text-selection recovery land, the next user-accepted checkpoint is a **pre-release tech demo** before final WU11/RC validation. The tech-demo route is intentionally narrower than a release-candidate claim: the user will review sidecar security conversationally with agents, run manual DebugHost/SampleHost/demo-path testing, and decide whether any polish remains necessary. Agent-side work for that checkpoint is packaging/evidence/writing only: release build/pack, product package inspection, extracted app/demo artifact inspection, package-facing notes, and final automated evidence at the chosen package commit. The checkpoint must also satisfy the extracted-app/self-hosting isolation gate in `plans/2026-05-31-pre-release-self-hosting-isolation-plan.md`: an app artifact installed or extracted outside the source checkout, such as under Documents, can target this repo in the normal WSL workspace while keeping demo shell state/runtime storage separate from source-run/debug-run state. The required UX is direct/natural: running the packaged EXE from the release package location uses a package-owned state profile by default, while `run-windows.cmd` from PowerShell against the WSL source directory remains a separate source-checkout route. This does not promote CI automation, multi-RID sidecar distribution, release signing/checksums, provider OAuth/account UX, formal accessibility validation, or stable `1.0` API guarantees.

Earlier status note, 2026-05-03: the broad read-only research step requested by this plan is recorded in `plans/2026-05-03-rc-broad-research-synthesis-plan.md`. That synthesis raises implementation confidence and records validation matrices, but it does not implement or validate the remaining pre-RC work units.

## Review Input

| Lane | Task id | Scope | Result used |
| --- | --- | --- | --- |
| RC prioritization lane A | `session-id-1155` | Reprioritize remaining work before/after RC | Recommended WU6-WU10, sidecar startup/connection security, DebugHost smoke, WU11, and RC packaging evidence as pre-RC; split advanced work after RC. Later user correction promoted the richer Zellij-parity sample host into pre-RC scope. |
| RC blocker audit lane B | `session-id-1154` | Classify blockers versus nice-to-have/advanced work | Confirmed sidecar startup/connection security can wait until the host/debug shared path is mostly working, but must land before WU11/RC. |
| Runtime/control consolidation lane | `session-id-1153` | Challenge RC order from runtime/control/session-runner scope | Recommended parity intake first, then a runtime-owned lightweight runner seam and `OpenCodeControl` attach/detach before SampleHost proves hidden panes, off panes, fork targets, and cross-workspace behavior. |
| SampleHost consolidation lane | `session-id-1152` | Challenge RC order from SampleHost UX/workflow scope | Recommended moving cross-workspace shared-sidecar isolation before final live multi-workspace SampleHost proof; keep tabs/layout/pane/drag/recovery state sample-owned and require a normalized pane-off lifecycle seam. |
| Integrated RC consolidation lane | `session-id-1151` | Challenge RC order across plan, validation, and release-readiness scope | Recommended broad research next, merging cross-workspace isolation with WU6 safety, merging WU7/WU10 operator parity, moving sidecar security before final smoke/WU11, and treating SampleHost as a late integration proof. |
| Reordered dependency audit lane | `session-id-1134` | Deep-dive new scroll-then-SampleHost order | Recommended splitting early SampleHost from later parity reproof, keeping scroll next, and adding explicit do-not-assume notes for runner/off/recovery/provider/tool/composer claims. |
| SampleHost placement audit lane | `session-id-1133` | Verify proper `samples/` versus `src/` ownership for early SampleHost | Recommended allowing host-owned shell/layout proof under `samples/`, moving reusable lifecycle/session gaps under `src/`, and deferring WU7/WU8/WU9/WU10/WU11 claims. |
| Residual WU audit lane | `session-id-1132` | Recheck remaining parity and validation after order change | Recommended splitting SampleHost into early shell proof and later parity reproof, splitting smoke gates, and preserving explicit not-yet-proven claims. |
| Active-run CLI parity source review | `session-id-0745` | Max-confidence review of OpenCode CLI/upstream behavior | Recommended route-first active-run steering/follow-up rather than an OpenCodeAvalonia-owned local queue; upstream app defaults to `followup: "steer"`, TUI posts active prompts while interrupt remains separate, and upstream prompt tests cover active-run follow-up inclusion in later LLM input. |
| Active-run runtime feasibility review | `session-id-0744` | Max-confidence review of runtime route feasibility and current gates | Confirmed the current runtime/control gates block active-run submit; highlighted that upstream persists later user messages and may label them `QUEUED`, so implementation must widen prompt identity/order handling instead of only removing `_upstreamBusy`/`Ready` checks. |
| Active-run control UX review | `session-id-0743` | Max-confidence review of control affordance and CLI parity UX | Recommended visible `Follow up`/`Send follow-up to active run` semantics, Stop coexistence, approval/question precedence, no RC queue dock unless real queue behavior is deliberately selected, and a distinct active-follow-up path rather than widening shared ready-only rules. |
| Active-run state/isolation review | `session-id-0742` | Max-confidence review of concurrency, cancellation, and shared-sidecar isolation risks | Recommended prompt-only active-run follow-up, hard-blocking slash/shell/runtime-action branches while active unless separately designed, runtime rechecks for pending operator state, multi-id prompt tracking, and targeted order/cancel/rejection/isolation tests. |
| Active-run validation review | `session-id-0741` | Max-confidence review of proof quality and docs gates | Recommended fast tests, targeted control/runtime tests, likely `Risk=RuntimePolling` if settling changes, and required live current-RID `Risk=RuntimeSidecar` proof before documenting support. |
| Pre-release sidecar security review | `session-id-0615` | Read-only review of sidecar/host communication security and process containment for a v0 alpha tech demo | Built-in managed sidecar HTTP/SSE is acceptable for local v0 alpha only with loopback enforcement, generated Basic auth, selected current-RID custom artifact proof, and no host-provided arbitrary endpoint path in the demo. Windows containment is stronger than Linux/macOS. |
| Pre-release packaging review | `session-id-0614` | Read-only review of package/release/evidence risks for a v0 alpha tech demo | Manual/local alpha packaging is acceptable if release build/pack/package inspection and package-facing notes are recorded at the exact package commit. Root README packaging risk and sidecar artifact availability wording must be handled. |
| Pre-release runtime privacy review | `session-id-0613` | Read-only review of data/privacy/secrets/snapshots/diagnostics/provider-account risks | Before demo, manually review visible diagnostics/startup errors, snapshots/autosaves/shell state, copied diagnostics, screenshots, and provider/workspace contents for secrets or local paths; current metadata redaction and provider-boundary mitigations remain useful but not a substitute for demo-machine review. |
| Pre-release demo readiness review | `session-id-0612` | Read-only review of UX/demo validation, parity gaps, and product-scope wording | Critical tech-demo checks are Windows/current-RID launch path, sidecar provenance story, Zellij current UX smoke, transcript selection, provider setup, clean demo state, and careful wording around current-RID, Zellij-style sample, release identity, persistence, and provider support. |

## Broad Research Status And Remaining Research Gates

Broad read-only research requested by the original plan is complete and recorded in `plans/2026-05-03-rc-broad-research-synthesis-plan.md`. It is evidence for ordering and risk, not implementation proof.

The remaining research gates are narrower and should run only when their owning implementation unit needs exact upstream/runtime behavior. Do not delay the active-run follow-up steering slice for broad research that is unrelated to its current upstream/runtime behavior.

- Pane off/close/delete/archive, hidden-running notifications, and fork/select-turn replacement rules must be researched or explicitly blocked before later SampleHost parity reproof claims those behaviors.
- Provider/account/config pass-through behavior and the manual QA checkpoint needed before any real OAuth/account claim remain WU9 gates.
- Any new upstream route or artifact-dependent seam discovered by WU7/WU8/WU9/WU10 must follow the upstream source/artifact intake gate before product claims.
- Active-run follow-up steering is locally implemented with route-first prompt-only semantics and no control-owned queue. Linux-x64 selected-sidecar proof passed through `Risk=RuntimeSidecar`; transcript layout resilience is already preserved as implemented foundation.

### Active-Run Follow-Up Max-Confidence Synthesis

2026-05-28 max-confidence review focused on OpenCode CLI parity recommends implementing a route-first active-run follow-up/steering path, not an OpenCodeAvalonia-owned local queue, unless live selected-sidecar proof contradicts the source review. The source evidence is mixed in wording but not in product direction: upstream app settings default to `followup: "steer"` and currently coerce `queue` to `steer`; upstream TUI submits prompts while a session is active and keeps interrupt/cancel as a separate action; upstream server/runtime persists later user messages and makes the active runner consume them on a later loop; some UI rendering can label such later user messages as `QUEUED`, but that is not a durable client-side queue contract for OpenCodeAvalonia RC scope.

Default implementation handoff:

- Add a distinct normalized active-run prompt follow-up path instead of widening existing ready-only submit rules.
- Keep ordinary prompt, command, shell, runtime action, `/new`, context, and staged-context transaction rules unchanged unless that branch is explicitly designed for active-run behavior.
- Enable active-run follow-up only for prompt content/attachments, no pending approval/question, user input allowed, Stop still available, and runtime/sidecar support proven or explicitly capability-gated.
- Label the affordance as follow-up/steering to the active run; do not add a queue dock/list or use `Queue` wording unless implementation deliberately proves and selects a real queue contract.
- Preserve drafts/attachments on unsupported, pre-accept, HTTP, or sidecar rejection failures; after accepted sidecar persistence, avoid duplicate resubmission and surface later model/provider failures through normal transcript/error state.
- Treat prompt identity/order, singleton submitted-prompt tracking, unfinished-turn detection, cancellation, refresh/reconciliation, and shared-sidecar event isolation as primary implementation risks.

Human decisions: none for CLI parity. A human decision is needed only if the product intentionally wants Desktop-style configurable queue-versus-steer behavior or a client-owned queue when the selected sidecar does not natively accept active-run follow-ups; the recommended RC default is no.

## Consolidated Current Priority Order

Current next-slice override, 2026-05-28: after the local WU7/WU10 first slice, conservative WU9 provider/account/config classification, and local WU8 snapshot/recovery truth, the user explicitly promoted OpenCode-style active-run follow-up steering. The local implementation/proof slice now adds that normalized route-first prompt follow-up path and linux-x64 selected-sidecar proof; the route returns to split smoke/reproof, final validation, Windows/current-RID WU11 evidence, and RC evidence closeout.

Earlier next-slice override, 2026-05-04: after the runtime session-runner foundation, cross-workspace/WU6 isolation, and sidecar startup/connection security landed, the user promoted two practical proof-enablers ahead of the remaining runtime parity feature work: first the layout-aware transcript bottom-follow bug fix/verification, then an early Zellij-parity SampleHost shell proof. This early SampleHost slice is allowed specifically to expose current multi-control and multi-workspace/single-sidecar behavior in a real host shell before continuing WU7/WU8/WU9, but it is not allowed to assume later work is complete.

The early SampleHost slice must not implement sample-only runtime workarounds, fallback sidecar pools, fake product behavior, provider/account UI, WU7 tool/action features, WU9 provider/account features, persistence/recovery, final composer/fork parity, `SampleOrchestration`, or host tool mediation. If the early SampleHost proof exposes a reusable runtime/control gap, fix that gap under `src/` or fail closed and report the blocker instead of hiding it in sample glue. Provider setup may remain manually configured through the OpenCode CLI for this proof slice.

### Pre-RC Must Do

1. Completed Foundation Baseline To Preserve.
   - Broad parity/safety research is recorded in `plans/2026-05-03-rc-broad-research-synthesis-plan.md`.
   - The runtime session-runner foundation, cross-workspace shared sidecar isolation merged with focused WU6 safety, and sidecar startup/connection security are implemented and recorded in `plans/2026-05-04-runtime-session-runner-foundation-plan.md` and related decisions/docs.
   - Future work must preserve those implemented seams rather than reopening sidecar pools, sample-only runtime managers, dynamic sidecar negotiation, or host-owned singleton endpoint plumbing.
   - Managed Ubuntu WSL is now the only desired WSL test-client path. Remove manual WSL external-server UX/docs/tests from the simple DebugHost/SampleHost route, keep managed WSL endpoint/auth/process internals runtime-owned, and make the packaged Windows runtime install/verify/launch the Ubuntu `linux-x64` custom sidecar from packaged assets before live Windows+WSL proof. Do not rely on wrapper-time provisioning for the product path.

2. Active-Run Follow-Up Steering And Queue Semantics.
   - This local implementation/proof slice is in place for linux-x64 current-RID; broader Windows/current-RID WU11 release evidence remains later.
   - User promotion decision, 2026-05-27: the OpenCode-style ability to type and submit another message while a run is active, so the message can steer or queue as a follow-up, is RC scope and should be implemented next.
   - Historical source: `plans/2026-04-25-cli-ui-parity-nuance-review-plan.md` section 10 identified active-run follow-up queue and run-state mutation gating as a parity nuance; that item is now promoted from `needs design` to current implementation scope.
   - Max-confidence decision, 2026-05-28: for CLI parity, default to a route-first active-run follow-up/steering path rather than a control-owned queue. Upstream may render later active-run user messages with queued wording, but the RC implementation should not add a local queue dock/list or configurable queue policy unless live sidecar proof and a deliberate product decision require it.
   - Replaced local behavior: OpenCodeAvalonia still lets the operator keep typing while the session is running, and ordinary `SubmitPromptAsync(...)` remains gated to `Ready`, but the active submit affordance now routes eligible prompt-only follow-up through a distinct active-run path instead of the old ready-only submit branch.
   - Desired product behavior: while an existing active session is running, using tools, or otherwise awaiting terminal output, normal prompt text entry stays available and a non-empty prompt follow-up submission is intentionally sent to the active run through the verified sidecar route, or fails closed as unsupported if the selected current sidecar cannot safely accept it. The current local implementation is capability-gated, prompt-only, and proven against the staged linux-x64 selected sidecar artifact.
   - Product design constraints: do not silently dispatch a second ordinary prompt through the old ready-only path; do not lose the operator draft; do not disable or bypass Stop; do not allow follow-up submission during pending approval/question UI; do not route slash commands, runtime actions, one-shot shell, `/new`, staged context, or visible-context append through this active-run path unless separately designed and proven; do not fake upstream behavior if the selected sidecar rejects active-run follow-ups; do not create sample-only runtime workarounds.
   - Runtime/control scope implemented locally: `IOpenCodeActiveRunPromptSession`, `OpenCodeSessionCapabilities.SupportsActiveRunPromptFollowUp`, and `OpenCodeControl.SubmitActiveRunFollowUpAsync(...)` provide a normalized prompt-only active-run follow-up path. Existing ready-state prompt transaction rules for ordinary prompt submissions are preserved, and host shell routing, client-owned queue policy, and multi-session policy stay out of the reusable control.
   - UI scope implemented locally: the active-run action routes through the stable visible `Send` affordance, with `Send follow-up to active run` retained for tooltip/automation context; no `Follow up` or `Queue` button label, queue dock/list, or configurable queue policy was added.
   - Validation gate: local focused control/runtime/core tests cover enabled active-run follow-up affordance, Stop coexistence, draft preservation on unsupported/rejection, no accidental ready-path submit, blocking slash/runtime-action/shell branches, accepted same-text follow-up payloads with distinct ids, pending operator-state rejection, and public contract/API guards. Live linux-x64 current-RID `Risk=RuntimeSidecar` proof passed against the staged selected sidecar artifact, including a fake-provider request containing the active-run follow-up. `Risk=RuntimePolling` remains required only if settling/polling behavior changes.
   - Docs to update with implementation: `docs/reference/control-contract.md`, `docs/architecture/current-state.md`, `plans/README.md`, and this RC plan must record the selected steer/queue semantics and any unsupported/fail-closed cases.

3. Layout-Aware Transcript Bottom-Follow Fix Or Proof.
   - This was the next implementation slice under the 2026-05-04 route and is now implemented; preserve its behavior while adding active-run steering.
   - Fix or directly verify the latent transcript bottom-lock issue using the layout-aware option from the 2026-05-03 scroll investigation: observe `TranscriptScrollViewer` extent/viewport/layout changes and, while transcript bottom-lock is still active, queue a follow-to-bottom correction after layout settles so normal streaming and compaction-summary streaming stay pinned when content crosses from no-scrollbar to scrollbar-visible.
   - Preserve intentional user-scroll and detail-inspection pauses; do not solve this as a compaction-only special case or only by adding fixed retry passes.
   - If this behavior is touched while adding active-run steering, rerun targeted `Risk=TranscriptScroll` coverage rather than assuming prior proof still applies.

4. Early Zellij-Parity SampleHost Shell Proof.
   - This was the next slice after the scroll fix/proof and is now implemented as the early Zellij SampleHost proof; preserve its no-workaround boundary while adding active-run steering.
   - Implement or plan a separate richer sample host around the reusable control while preserving the landed one-control DebugHost.
   - Decide the project/path/name in the sample-host implementation plan; do not recreate rejected `SampleOrchestration`, do not make DebugHost the richer shell, and do not let sample-only types leak into product assemblies.
   - Allowed under `samples/`: host-owned tabs, tab placement, tab workspace path, pane assignment state, selected Zellij `swap_tiled_layout` subset parsing, deterministic pane indexes, sample-owned dynamic pane add/close for layout testing, overflow hiding, pane header/chrome grip UX, visible/on-pane `OpenCodeControl` startup, same-workspace multi-control composition, different-workspace shell modeling, and starter docs/tests.
   - Required under `src/` instead of `samples/`: any reusable runner/lifecycle/session/catalog/control attachment seam needed by both DebugHost and SampleHost, hidden-running notification behavior meant as a product capability, runtime workspace isolation fixes, approval/question/cancellation fixes, and any reusable control chrome hook not already covered by existing host extension points.
   - Explicitly deferred from this early proof: pane archive/reopen, destructive archive-retention cleanup, runtime delete/kill semantics, recovered/orphan runtime-session truth, final fork/select-turn policy, WU7 tool/action parity polish, WU9 provider/account UI or claims, WU8 snapshot/recovery truth, final WU10 composer/fork reproof, host tool mediation, and final WU11 live validation.
   - The early proof may expose multi-workspace/single-sidecar behavior, but it must label any unproven runtime/control gap honestly. It may not hide a failed reusable seam behind sample fallback sidecar pools or fake catalog/provider/session rows.

5. Post-SampleHost Operator Parity Bundle: WU7 Tool/Action Visibility Plus WU10 Composer/Fork Reproof.
   - Prove OpenCode-owned tool activity, results, and runtime actions render per session and fail closed when unsupported or disabled.
   - Keep this visibility-only for the parity pass; do not add host tool override/control mediation.
   - Pull payload-derived tool display polish into RC when WU7 touches this area: better tool labels, status text, detail grouping, parsed metadata, patch/apply-progress hints, and raw-detail fallback from existing payloads.
   - Do not add a custom host tool-control seam or block RC on descriptors that require a new upstream/current-sidecar descriptor source.
   - Reprove the current C# composer resolver through the final runner/shared-manager path for text, attachments, `@`, runtime `/`, private runtime-action aliases, `/new`, and one-shot `!`.
   - Include CLI/Desktop-parity fork/select-turn behavior after research: fork only from stable state, target an off/empty pane or require confirmation before replacing a live runner, and use the upstream selected-turn/message boundary rather than silently forking the wrong point.
   - Preserve transactional draft/attachment behavior on success and failure, and keep richer Desktop compose semantics, host slash command execution, command template expansion, and side-effect preview out of RC unless explicitly promoted.
   - Do not treat the early SampleHost shell proof as evidence for this bundle; reprove these affordances after the sample/runner topology they depend on is stable.

6. WU9 Provider, Account, And Config Boundary Audit.
    - Audit upstream CLI/runtime provider, account, and config behavior after the shared runtime foundation is stable.
   - Treat credential handling as OpenCode/provider-owned by default. Current OpenCodeAvalonia capability is provider/model status and run-target selection from OpenCode-owned runtime facts; if those facts are enough for the host framework, no provider-auth UI or API is required.
   - Add only minimum non-secret status/pass-through/auth-handshake plumbing when a concrete CLI/runtime parity gap is proven and OpenCode runtime owns the behavior.
   - Do not add OpenCodeAvalonia credential storage, auth policy, provider policy, organization policy, account/org policy, token refresh, app settings, or provider settings ownership.
   - Real OAuth/provider/account claims require explicit manual QA acceptance for the named provider/auth flow; otherwise keep parser/transport proof and fail-closed or unsupported wording.
   - Keep provider setup for the early SampleHost proof manual/CLI-owned unless this WU explicitly promotes a pass-through UI.

7. WU8 Snapshot, Autosave, Import, Export, And Recovery Truth.
   - Prove snapshots and autosave/import/export remain normalized session/operator state only.
   - Do not persist sidecar endpoint, PID, lease id, raw process internals, or host-owned policy.
   - Recheck stale imported safety, action, catalog, capability, provider/account, runner, and SampleHost binding facts after safety/operator parity and provider/account boundary audit work.
   - Persist sample shell state and session ids/bindings only in the sample host; recovered orphan sessions without known tabs go to one mixed-workspace `Recovered` tab with pane-level workspace overrides after this WU proves the owning snapshot/recovery truth.
   - Do not treat early SampleHost layout persistence as proof of runtime-session recovery or orphan-session behavior.

8. Early DebugHost Baseline Smoke.
   - Use DebugHost as a smoke/manual validation surface after runtime/control gates are in shape, not as architecture authority.
   - Cover one-control startup/reset/shutdown, visible context append, external open routing, optional approval/question bridge, child/fork navigation, diagnostics, and current-RID dev-sidecar startup after the scroll and early SampleHost slices expose any immediate reusable-control regressions.
   - This is not final WU11 evidence and does not replace later post-parity smoke.

9. Post-Parity SampleHost Reproof And Hardening.
   - Current routing note, 2026-05-17: user Windows smoke of both launchers looked good-ish and exposed that the early Zellij shell still needs major visual polish plus minor sample-local layout corrections. Bounded sample-only visual/layout polish may proceed in parallel before WU7/WU10, provided agents do not claim final Zellij parity, do not add sample-only runtime fallbacks, and keep archive/reopen, recovery, provider/account, final composer/fork/tool parity, runtime delete/kill, host tool mediation, and WU11 evidence with their owning later units.
   - Return to the richer sample host after WU7/WU10, WU9, and WU8 to add only the behaviors whose owning product/runtime seams are now proven.
   - Reprove multi-control behavior across same-workspace tabs and at least one different-workspace tab after the relevant runtime, tool/action, composer/fork, provider-boundary, and snapshot/recovery gates land. A runtime workspace means the normalized OpenCode working directory plus launch/provenance context used by `OpenCodeAvalonia.Runtime`, not the host tab identity. The 2026-05-07 user-accepted screenshots already validate scoped SampleHost tab-level workspace selection and distinct live-pane smoke for `chat`/`chat2`; this later reproof is for broader post-parity behavior, not because that narrow UI behavior remains unknown.
   - Add hidden/off notifications, pane archive/reopen behavior, runtime delete/kill behavior, recovered/orphan tab behavior, and final fork/select-turn handling only when the owning runtime/control behavior is implemented and validated.
   - Future pane archive/retention direction is staged: Stage B may add host/sample-owned archived pane or session metadata and reopen UX without runtime deletion; Stage C may add real runtime archive/delete/retention only after normalized runtime APIs, catalog archived-state fields, selected-sidecar proof, safety policy, and snapshot/recovery truth exist. Automatic destructive deletion should remain disabled unless explicitly enabled; if later enabled, keep the most recent `100` archived root sessions or all archived root sessions from the last `30 days`, whichever keeps more, and delete only archived inactive candidates outside both rules.
   - Drag/drop uses a dedicated host-provided control-header/chrome grip/context surface, not the whole control body. Dragging over a tab switches tabs; dropping into a slot swaps assignments, including cross-tab swaps.
   - Do not implement Zellij startup pane creation, Zellij app tabs, commands, CWD execution, plugin panes, embedded editors/browsers/viewers/terminals, PTY behavior, provider configuration ownership, host tool mediation, or command execution as part of the reusable product or bundled sample hosts.
   - Any repeated runtime/session/control integration needed by DebugHost and the sample host should be moved to `src/`, not into a sample orchestration layer.

10. Post-Parity DebugHost And SampleHost Regression Smoke.
   - Run after the operator parity, provider/account, snapshot/recovery, and SampleHost reproof slices.
   - Cover DebugHost one-control smoke plus SampleHost shell proof with the final product/runtime seams, including no sample-only fallback claims.

11. Pre-Release Tech-Demo Checkpoint.
    - Run after the current WSL/Windows-sidecar route and transcript selection recovery land, and before final WU11/RC claims.
    - Purpose: produce a v0 alpha/pre-release tech-demo artifact and evidence target for user review, not a stable RC claim.
    - Agent-side required work: release build/pack smoke, product-only package inspection, extracted app/demo artifact creation or inspection, package-facing README/release-note wording, exact commit/package identity, current-RID sidecar provenance for the demo path, isolated demo shell-state/runtime-storage launch notes, and final automated evidence that is safe to run from the assigned task worktree.
    - Extracted self-hosting requirement: follow `plans/2026-05-31-pre-release-self-hosting-isolation-plan.md` so a copy installed/extracted outside the repo, for example under Documents, can be launched by running the packaged EXE directly, can target the WSL repo workspace path without source-checkout build/provisioning, and does not share default source-run SampleHost state. The source checkout's `run-windows.cmd` PowerShell route must remain separately usable.
    - User/operator-owned work: conversational sidecar-security review, extracted-folder-to-WSL-repo manual smoke, DebugHost/SampleHost manual smoke, provider/demo-account safety review, screenshots/logs/diagnostics/snapshot/shell-state secret review, and any final subjective polish decision.
    - Acceptable alpha caveats when explicit: manual-only build/CI, current-RID sidecar only, local/dev artifact use when release assets are unpublished, no package-managed sidecar acquisition, no multi-RID support, no signing/checksum policy, no production/stable API promise, no provider OAuth/account/settings ownership, and no formal accessibility validation.
    - Do not claim RC/WU11 completion from this checkpoint. Final WU11 Windows/current-RID validation and RC evidence remain separate gates if stronger release-candidate wording is wanted later.

12. Final RC Polish Sweep.
   - Treat these as RC pull-ins when adjacent to WU6-WU10 or sample-host work, provided they do not create new product seams: payload-derived tool labels/status/detail cleanup, command badges/hints from existing `GET /command`, disabled/unsupported wording, sample-host UX/docs polish, current composer affordance cleanup for `@`, `/`, `/new`, `!`, and attachments, plus obvious accessibility names/focus fixes on touched UI.
   - These are polish only while they use current payloads, current runtime routes, current control contracts, and sample-owned shell state. If a change requires a new upstream route, public host contract, provider credential proof, host tool mediation, or broad UI architecture change, route it back to a specific pre-RC work unit or post-RC/advanced scope instead of treating it as polish.

13. WU11 Windows Current-RID Live Validation Closeout.
   - This is the final integrated evidence gate, not an implementation bucket.
   - Run build, fast tests, relevant slow risk groups, fail-closed validation for changed runtime/control seams, strict `Risk=RuntimeSidecar` with absolute `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`, `Risk=TranscriptScroll` after the layout-aware bottom-follow fix/proof, and docs/status reconciliation after runner, cross-workspace safety, sidecar security, early SampleHost, operator parity, provider/account, snapshot/recovery, DebugHost, and final SampleHost work.
   - Record unavailable provider/manual proof honestly.

14. RC Packaging And Evidence Closeout.
   - Run release build/pack smoke and package inspection before any RC claim, including `dotnet pack OpenCodeAvalonia.sln -c Release` and product-only package shape verification.
   - Tie package version, repo-selected sidecar identity, current-RID-only scope, and known unsupported behavior together in release docs/notes.
   - Verify sample/debug projects remain non-packable samples and are not accidentally shipped as product packages.
   - Do not claim CI, signing, checksum, multi-RID, non-Windows, or package-managed sidecar acquisition unless a later plan explicitly implements and validates them.

### Pre-RC Should Do If Cheap

- Add direct live smoke for representative runtime actions and one-shot `!` shell where feasible.
- Add extra sample-host tabs/layout examples if they clarify host-owned shell composition without becoming architecture authority.
- Add small advanced sample/playbook notes only when they teach a downstream host-owned extension pattern without creating new product support claims or a shared sample orchestration layer.
- Clean stale historical-plan wording when it risks reopening rejected or deferred work.

### Post-RC Or Advanced

- Multi-RID sidecar publication, package-managed sidecar acquisition, checksums/signing, release CI evidence, and non-Windows validation.
- Formal accessibility validation.
- Stable `1.0` API minimization and hardened third-party host-provided session compatibility suite.
- Host slash command provider/executor contracts.
- Host tool override/control mediation.
- Advanced typed pass-through clients or implementer playbooks for niche OpenCode route families, only after a concrete host-framework need is promoted and without exposing the managed built-in sidecar endpoint/auth/process internals.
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
- Provider/account UX and credential handling; optional OpenCode-owned non-secret status/pass-through surfaces require explicit promotion and must not make OpenCodeAvalonia a credential/auth-policy owner.
- Command/MCP/skill/custom-tool configuration UI and organization policy.
- Obscure OpenCode features that are not needed for the reusable single-session operator foundation; these should be taught through advanced samples/playbooks or downstream forks rather than becoming permanent OpenCodeAvalonia wrappers by default.

## Locked Out Or Rejected

- `SampleOrchestration` or equivalent sample orchestration engine.
- A maintained one-to-one wrapper surface for every upstream OpenCode API or feature.
- Raw public access to the managed built-in sidecar endpoint, generated auth, PID, lease identity, process path, cache path, or manager-owned event hub.
- Embedded PTY terminal, editor, browser, or file viewer inside `OpenCodeControl` or bundled sample hosts.
- Arbitrary dynamic sidecar-version support or `/global/capabilities` for unknown sidecars.
- Full OpenCode Desktop shell clone.
- Tauri/Electron IPC porting.
- Official sidecar, old cache, or ambient `PATH` fallback.
- OpenCodeAvalonia-owned credential storage, auth policy, provider policy, app settings, or organization policy.
- Fake catalog/capability/product behavior from autosaves, snapshots, or test fixtures.

## Ordering Rationale

- Broad research, runner foundation, cross-workspace/WU6 isolation, and sidecar startup/security are now completed foundation slices for this RC branch; later work preserves them rather than assuming new sidecar or orchestration layers.
- Active-run follow-up steering was promoted because it is visible CLI/Desktop parity in the primary operator loop: the control already allowed typing while running but intentionally blocked submit, so this RC slice turns that draft-only behavior into an explicit, capability-gated active-run follow-up/steering contract instead of leaving the operator stuck with Stop-or-wait semantics.
- Steering/queue behavior must be implemented before final smoke/reproof because it can affect prompt identity, unfinished-turn detection, cancellation, transcript projection, active status, draft transactions, and shared-sidecar isolation.
- The layout-aware transcript bottom-follow fix/proof was next under the 2026-05-04 order because Zellij tabs/panes create resize and scrollbar-threshold churn that should not mask streaming output; it is now preserved as implemented foundation for later work.
- The early SampleHost shell proof followed scroll because the user wanted current multi-control/multi-workspace behavior observed in a real host shell before more parity features were added; it is now preserved as implemented sample proof, not final parity evidence.
- Splitting SampleHost keeps the early slice useful without pretending later runtime parity is done: host-owned shell/layout proof belongs under `samples/`, while reusable runner/lifecycle/session/control gaps belong under `src/` and unproven parity claims stay with their owning WUs.
- Advanced samples and playbooks are the selected sustainability model for niche ADE-builder extension patterns: core operator/runtime seams get supported wrappers under `src`, host-shell examples stay illustrative and non-packable, and obscure OpenCode-specific features are downstream-owned unless explicitly promoted into the reusable foundation.
- WU7 and WU10 remain consolidated as an operator parity bundle because tool/action visibility, runtime actions, command hints, shell, fork, and composer affordances overlap at the control/operator surface; they now run after the early SampleHost proof so they can reprove the actual shell/runtime topology.
- WU9 now precedes WU8 so provider/model status truth and any explicitly promoted non-secret provider/account pass-through or unsupported states are known before snapshot/recovery truth rechecks stale provider/account facts.
- Snapshot/recovery truth remains later because runner bindings, sample recovery, imported provider/action/catalog rows, and recovered/orphan tabs must not persist sidecar internals or fake catalog/session facts.
- DebugHost smoke is split: an early baseline can catch one-control regressions after scroll/SampleHost work, while post-parity smoke confirms the final product path after WU7/WU9/WU8 and SampleHost reproof.
- The pre-release tech-demo checkpoint intentionally sits before final WU11/RC claims so the user can review sidecar security, manual UX, and parity conversationally against a concrete alpha artifact without overstating release-candidate readiness.
- WU11 and RC packaging/evidence closeout happen last because they are stronger claim/evidence gates.

## Open Decisions And Manual Proof

- Active-run follow-up steering is promoted to current RC scope by explicit user decision on 2026-05-27. The 2026-05-28 max-confidence CLI-parity review recommends route-first active-run follow-up/steering as the default and rejects a control-owned queue for RC unless explicitly promoted; the local implementation documents those selected semantics and has linux-x64 current-RID selected-sidecar proof through `Risk=RuntimeSidecar`.
- Provider/account/OAuth claims need explicit manual QA acceptance with covered and uncovered scope only if OpenCodeAvalonia claims an auth/account pass-through feature. Basic LLM responses through already-configured OpenCode sidecar state do not by themselves require OpenCodeAvalonia-owned provider auth work.
- If WU7, WU9, or WU10 require new upstream routes, follow the upstream source/artifact intake gate and prove the repo-selected runnable sidecar before product claims.
- Duplicate attach policy remains unresolved and should not be advertised as supported before a future decision.
- Actual RC publication needs package version, release-note wording, and any publishing credentials if release publication is requested.
- Early SampleHost project/path/name should be decided in its implementation plan; recommended direction is a separate non-packable Zellij sample host path, not the rejected `SampleOrchestration` path and not the one-control DebugHost.
- Exact CLI/Desktop parity for pane off/close/delete/archive, hidden-running notification claims, and fork/select-turn replacement behavior must be resolved before post-parity SampleHost reproof claims those behaviors.
- Early SampleHost may show different-workspace shell state and current runtime behavior, but any failed cross-workspace reusable-runtime claim must block or be fixed under `src/`; do not add fallback sidecar pools while claiming one-process sharing.
- Pre-release tech demo scope is accepted as a v0 alpha/manual-review checkpoint only. It does not replace WU11, release-candidate packaging evidence, sidecar release publication/provenance, or any manual QA checkpoint needed for stronger provider/account/security/accessibility claims.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Dispatch xhigh prioritization lanes | Complete | `session-id-1155` and `session-id-1154`. |
| Split pre-RC and post-RC work | Complete | Priority sections above. |
| Exclude confirmed not-doing work | Complete | Locked-out/rejected section. |
| Route sidecar startup/connection security | Complete | Historical ordering item; security is now implemented and preserved as part of the completed foundation baseline. |
| Promote Zellij sample host to pre-RC | Complete | User correction after initial RC plan; current order splits early SampleHost shell proof from later post-parity SampleHost reproof. |
| Promote RC polish bundle and sample tabs | Complete | User correction after deferred-item review; current order keeps polish bounded and keeps sample tabs/layout under sample-owned shell scope. |
| Promote cross-workspace shared sidecar to pre-RC | Complete | User correction after workspace discussion; cross-workspace/WU6 isolation is now implemented and preserved as completed foundation. |
| Promote layout-aware transcript bottom-follow fix to pre-RC | Complete | User correction after scroll investigation; historical order made scroll fix/proof the next implementation slice and rejected compaction-only or fixed-pass-only handling. |
| Promote active-run follow-up steering to next RC slice | Complete | User explicit promotion on 2026-05-27; local implementation records route-first prompt-only steering semantics before split smoke/reproof, final validation, and RC evidence closeout. |
| Run max-confidence review for active-run CLI parity | Complete | Read-only investigate lanes `session-id-0745`, `session-id-0744`, `session-id-0743`, `session-id-0742`, and `session-id-0741`; synthesis recorded above. |
| Record pre-release tech-demo risk review | Complete | Read-only investigate lanes `session-id-0615`, `session-id-0614`, `session-id-0613`, and `session-id-0612` plus user decision recorded a v0 alpha/manual-review checkpoint before final WU11/RC claims. |
| Implement active-run prompt follow-up path | Complete | Added `SupportsActiveRunPromptFollowUp`, `IOpenCodeActiveRunPromptSession`, `OpenCodeControl.SubmitActiveRunFollowUpAsync(...)`, active composer `Send` routing, runtime active-state gates, prompt-only blocking for slash/runtime-action/shell branches, draft preservation on rejection, and focused control/runtime/core tests. |
| Close active-run follow-up residual review test gaps | Complete | Added focused controls regressions for active `/new` slash blocking, active staged/visible-context state rejection without follow-up routing, and active draft plus attachment preservation on sidecar rejection and unsupported active state. |
| Consolidate RC sequence after three xhigh review lanes | Complete | User requested durable lock after `session-id-1153`, `session-id-1152`, and `session-id-1151`; this remains historical evidence superseded by the 2026-05-04 reordered proof-slice split. |
| Update plan routing/current docs | Complete | Updated `plans/README.md`, `docs/architecture/current-state.md`, `docs/architecture/product-boundary.md`, sample/Zellij decisions, Desktop parity routing docs, and `AGENTS.md`. |
| Validate docs-only plan changes | Complete | Validation section records whitespace, conflict-marker, stale-wording, and diff review evidence. |
| Commit task-branch handoff | Complete | Previous RC prioritization work was pushed to `origin/dev` at `a136b9e`; this follow-up plan update is committed on its task branch after validation. |
| Record 2026-05-04 next-slice override | Complete | User promoted layout-aware transcript bottom-follow and an early no-workaround Zellij-parity SampleHost proof slice before WU7/WU8/WU9 so multi-workspace/single-sidecar behavior can be observed in a real host shell. |
| Deep-dive reordered plan with xhigh lanes | Complete | Read-only lanes `session-id-1134`, `session-id-1133`, and `session-id-1132` audited order, ownership placement, and residual WU claims. |
| Record optimized scroll-then-SampleHost flow | Complete | This plan now makes scroll fix/proof next, early SampleHost shell proof next, WU7/WU10 after SampleHost, WU9 before WU8, and final SampleHost/smoke/validation gates later. |

## Future Manual Proof Gates

These are not blockers for this docs-only replan, but they are required before the owning implementation unit can claim the associated behavior.

| Item | Requirement at risk | Needed proof or decision | Owning future unit | Bypass/fallback allowed before proof |
| --- | --- | --- | --- | --- |
| Active-run follow-up steering sidecar support | Avoid claiming active-run follow-up parity from UI-only or fake-server proof | Linux-x64 current-RID `Risk=RuntimeSidecar` proof passed against the staged selected sidecar artifact, including active-run follow-up in a fake-provider request | Active-run follow-up steering slice | No bypass needed for local linux-x64 proof; broader Windows/current-RID WU11 release evidence remains later. |
| SampleHost project/path name | Avoid making the old sample path or DebugHost the richer shell authority | Pick a separate non-packable Zellij sample host path/name in the SampleHost implementation plan | Early SampleHost shell proof | None needed for this replan; do not create `SampleOrchestration`. |
| Pane off/close/archive semantics | Avoid destructive or fake session lifecycle behavior | CLI/Desktop parity research or explicit blocked behavior before claiming off/close/archive | Post-parity SampleHost reproof and WU10/fork work | Early SampleHost may model layout visibility only and must not kill/archive live sessions as a claimed parity feature. |
| Provider/account/OAuth claims | Avoid implying credential/auth ownership | Explicit manual QA acceptance with covered/uncovered scope before real provider/account claims | WU9 | Early SampleHost uses CLI/manual provider setup and makes no provider/account UI claim. |
| Runtime recovery/orphan sessions | Avoid fake catalog/session recovery | WU8 snapshot/recovery validation after provider/action/catalog state is known | WU8 and post-parity SampleHost reproof | Early SampleHost may persist shell layout only, not recovered runtime sessions. |
| Final live RC evidence | Avoid treating early smoke as release proof | WU11 current-RID live validation and RC packaging evidence | WU11 and packaging closeout | Earlier fake/headless/sample smoke is supplemental only. |
| Pre-release tech-demo artifact | Avoid treating a v0 alpha/manual-review artifact as final RC evidence | Package-facing notes, package inspection, current-RID sidecar provenance, and user manual review for the chosen demo path | Pre-release tech-demo checkpoint | Allowed as alpha/manual-review checkpoint only; must not claim stable API, package-managed sidecar, multi-RID, CI-backed release quality, provider OAuth/account support, or WU11 completion. |
| Extracted self-hosting isolation | Avoid a demo that only works from the source checkout or shares source-run host state | App/demo artifact inspection, isolated shell-state/runtime-storage launch route, explicit WSL workspace target, and manual extracted-folder smoke | Pre-release tech-demo checkpoint; detailed plan in `plans/2026-05-31-pre-release-self-hosting-isolation-plan.md` | Not optional for the first pre-release tech demo; if manual UI proof is unavailable, report the tech demo as blocked or alpha artifact-only rather than claiming the self-hosting scenario. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Active-run follow-up steering selected-sidecar proof | RC steering support | Live current-RID `Risk=RuntimeSidecar` proof against the repo-selected sidecar artifact | Agent supplied linux-x64 proof through the staged DebugHost app-local sidecar artifact; Windows/manual WU11 evidence is a later gate, not part of this slice | No bypass needed for local linux-x64 proof | User promoted item to current RC scope on 2026-05-27; no human decision remains for CLI parity | Clear for this slice | Continue to later split smoke/reproof, Windows/current-RID WU11 evidence, and RC closeout |
| Pre-release sidecar-security conversation and manual demo review | V0 alpha confidence and public-demo safety | User-led conversation with agents, DebugHost/SampleHost manual smoke, provider/workspace/demo-data safety review, and screenshot/log/diagnostic/snapshot/shell-state review | Agents can inspect code/docs and run safe automated validation, but cannot observe the user's Windows desktop, provider account, real workspace contents, or subjective polish acceptance without delegated manual evidence | Package/demo can proceed as alpha only after caveats are explicit; no RC/WU11/security-certification claim | User requested this checkpoint on 2026-05-31 | Pending user review | After WSL/text selection land, prepare package/evidence target and checklist, then record accepted/uncovered manual scope honestly |
| Extracted Documents-to-WSL self-hosting proof | First pre-release must be runnable from outside the source checkout while working on this WSL repo without app-state interference | Operator-run extracted artifact from an out-of-repo folder, explicit WSL workspace path, and state-location verification | Agents must not launch GUI/app commands by default and cannot inspect the operator's Documents/manual desktop state without exact delegation | Implement artifact/launcher/docs and record automated inspection first; manual UI proof remains required for the scenario claim | User explicitly promoted this to first pre-release scope on 2026-05-31 | Pending implementation/proof | Use `plans/2026-05-31-pre-release-self-hosting-isolation-plan.md` as the owning gate before claiming the tech demo works for self-hosting |

## Validation

Docs-only validation required for this planning work:

- `git diff --check`: passed with normal LF-to-CRLF working-tree warnings only.
- Markdown conflict-marker search: passed with no matches.
- Stale/rejected-scope wording search for current Zellij, sample-tab, workspace, cross-workspace, and RC-polish routing: passed for current docs; remaining matches are explicit pre-RC-pending/proof-required wording.
- Reviewed diff/stat: complete for docs-only routing changes after the RC cross-workspace promotion update.
- 2026-05-03 scroll-follow RC plan update: `git diff --check` passed with normal LF-to-CRLF warning only; edited-file conflict-marker search passed with no matches.
- 2026-05-03 consolidated RC sequence lock: `git diff --check` passed with normal LF-to-CRLF warnings only; docs conflict-marker search passed; stale old-order wording search passed after updating historical item-number references.
- 2026-05-04 next-slice override docs update: `git diff --check` passed with normal LF-to-CRLF warnings only; scoped diff review covered `AGENTS.md`, `docs/architecture/current-state.md`, `plans/README.md`, and this plan.
- 2026-05-04 optimized reorder deep-dive update: `git diff --check` passed with normal LF-to-CRLF warnings only; Markdown conflict-marker search passed; stale old-order wording search passed for the updated routing phrases; scoped diff/stat review covered `AGENTS.md`, `docs/README.md`, `docs/architecture/current-state.md`, `docs/architecture/product-boundary.md`, `docs/reference/desktop-parity-seams.md`, `plans/README.md`, this plan, and `plans/2026-05-03-rc-broad-research-synthesis-plan.md`.
- 2026-05-27 active-run follow-up steering promotion update: `git diff --check` passed; Markdown conflict-marker search passed; stale old-order wording search found only the intentional current route that returns to split smoke/reproof after steering plus historical bottom-follow ledger wording; scoped diff/stat review covered `docs/architecture/current-state.md`, `plans/README.md`, `plans/2026-04-25-cli-ui-parity-nuance-review-plan.md`, and this plan.
- 2026-05-28 active-run max-confidence CLI-parity synthesis: `git diff --check` passed; Markdown conflict-marker search passed; targeted active-run queue/steer stale-wording scan found only the updated max-confidence route and the historical nuance-review source; scoped diff/stat review covered `docs/architecture/current-state.md`, `plans/README.md`, and this plan.
- 2026-05-28 active-run implementation validation: first `dotnet build OpenCodeAvalonia.sln` failed on an Avalonia generated PDB file-lock race for `OpenCodeAvalonia.Controls.pdb`; immediate rerun passed. Focused active-run control tests passed 3/3, focused runtime tests passed 2/2, focused core contract tests passed 2/2, and `ControlMainlineApiRemainsEditorBrowsableByDefault` passed 1/1.
- 2026-05-28 fast validation: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed with Core 15/15, Runtime 369/369, Controls 242/242, DebugHost 25/25, ZellijSampleHost 132/132, and LspBroker 13/13.
- 2026-05-28 live current-RID sidecar validation: exact active-run follow-up proof first failed because `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` was not set for that test process; rerun with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT=/home/operator/source/repos/worktrees/OpenCodeAvalonia-active-run-steering-max-confidence/samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native`, `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=0`, and `OpenCodeAvaloniaEnsureDevSidecar=false` passed 1/1. Full `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"` with the same artifact settings passed Runtime 18/18.
- 2026-05-28 diff hygiene: `git diff --check` passed; anchored conflict-marker scan `^(<<<<<<<|=======|>>>>>>>)` over C#/AXAML/Markdown returned no files; active-run stale next/draft-only wording scan returned no current-route matches.
- 2026-05-28 active-run residual test-gap closure: focused `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerPreservesActiveRunFollowUpDraftOnRejectionOrUnsupportedState|FullyQualifiedName~ActiveRunFollowUpDoesNotRouteStagedOrVisibleContext|FullyQualifiedName~ComposerBlocksSlashRuntimeActionAndShellBranchesDuringActiveRunFollowUp"` passed 3/3; broader active-run controls filter `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ActiveRun|FullyQualifiedName~FollowUp"` passed 4/4.

Product build/test/live sidecar proof is required for this implementation slice and is recorded above.
