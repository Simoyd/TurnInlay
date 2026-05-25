# Pre-Manual Validation RC Sequence Plan

Date: 2026-05-21

## Status

- Phase: WU7/WU10 and WU9 are locally committed on `ai/operator-parity-prevalidation`; WU8 persistence/snapshot/autosave/import/export/recovery implementation and final WU8/cumulative automated validation evidence are now recorded in the same stacked local worktree.
- Last refreshed: 2026-05-24 during WU8 validation-evidence correction on `/home/operator/source/repos/worktrees/OpenCodeAvalonia-operator-parity-prevalidation` after local handoff commit `9d6d30e`; later docs-only metadata commits may move the branch tip.
- Current confidence: high for product runtime/control WU8 truth after focused tests plus cumulative build/fast/risk validation; medium for SampleHost shell recovery because this slice intentionally implements exact persisted pane/session bindings only and rejects ambiguous state rather than adding route-backed orphan auto-placement.
- Next action: coordinator handoff/review before any next manual phase; stop before WU11/manual validation, RC packaging/release identity, archive/reopen, provider UI/config/credentials, final Zellij parity, and other later/original RC work.

## Goal

Complete the next three RC work units before the user's next manual validation phase:

1. WU7/WU10 operator parity bundle: tool/action visibility plus composer/fork reproof.
2. WU9 provider/account/config boundary audit.
3. WU8 snapshot, autosave, import/export, and recovery truth.

This plan gets the repo from the already-landed shared-sidecar/Zellij proof baseline to the persistence/recovery work and through that work, without claiming final WU11/manual validation or RC packaging evidence.

## Authority Inputs

- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/reference/control-contract.md`
- `docs/reference/desktop-parity-seams.md`
- `docs/reference/release-readiness.md`
- `docs/reference/compatibility-versioning.md`
- `docs/reference/accessibility-acceptance.md`
- `docs/playbooks/docs-maintenance.md`
- `docs/playbooks/test-selection.md`
- `docs/playbooks/ui-snapshot-vision.md`
- `docs/playbooks/csharp-lsp-broker.md`
- `docs/decisions/2026-04-28-manual-qa-acceptance-checkpoints.md`
- `docs/decisions/2026-05-21-no-avalonia-devtools-support.md`
- `plans/README.md`
- `plans/2026-05-03-rc-prioritization-plan.md`
- `plans/2026-05-03-first-release-parity-implementation-plan.md`
- `plans/2026-05-03-rc-broad-research-synthesis-plan.md`
- `plans/2026-05-07-provider-boundary-samplehost-evidence-plan.md`
- `plans/2026-05-24-opencode-1-15-10-update-plan.md`

## Read-Only Review Lanes

| Lane | Task id | Lens | Material result used |
| --- | --- | --- | --- |
| Operator parity review | `session-id-0857` | WU7/WU10 tool/action/composer/fork scope | Keep WU7 visibility-only and WU10 on the current C# resolver; make selected-turn fork explicit and reconcile exact runtime-action draft behavior before claiming transactional composer parity. |
| Provider boundary review | `session-id-0853` | WU9 provider/account/config scope | Keep WU9 audit/status/pass-through only unless a concrete runtime-owned gap is proven; real OAuth/account claims need manual QA acceptance and selected-sidecar proof. |
| Persistence sequencing review | `session-id-0855` | WU8 snapshot/recovery truth | WU8 must recheck stale action/catalog/capability/provider/sample facts after WU7/WU9; shared managed sessions need direct autosave/snapshot proof; SampleHost recovery must not treat autosaves as catalog truth. |
| Validation/handoff review | `session-id-0854` | Evidence, workflow, manual validation entry | Use one dated sequence plan; preserve WSL worktree/local commit workflow; docs-only validation for this plan; later implementation requires build, fast suite, matching risk groups, and strict current-RID sidecar proof for runtime claims. |

One earlier provider-boundary review lane (`session-id-0856`) returned only a request for write authorization instead of substantive review findings; it made no repo changes and is not used as evidence.

Max-confidence follow-up lanes on 2026-05-21:

| Lane | Task id | Lens | Material result used |
| --- | --- | --- | --- |
| Product/scope review | `session-id-0847` | Product outcome, RC boundary, sequencing | Keep the three-unit order; require one named cumulative validation ref before manual validation; add conditional transcript-rendering/scroll risk validation when touched. |
| Runtime seam review | `session-id-0846` | Runtime route/action/fork/shared-sidecar seams | Treat selected-turn fork as a real runtime seam gap; do not let imported snapshot runtime-action rows become executable without current route/session proof. |
| Control/operator UX review | `session-id-0845` | Control, composer, fork, tool rendering, accessibility-adjacent risk | Prefer restoring exact runtime-action drafts/attachments on failure; selected-turn fork needs normalized context or narrowed claim; make import presentation rollback explicit; add adjacent accessibility checklist. |
| Persistence/data-safety review | `session-id-0844` | Snapshot/autosave/import/export safety and destructive boundaries | Treat exports/autosaves as workspace-private; decide schema/migration when snapshot semantics change; prove same-workspace multi-session retention; validate imports before mutation. |
| Provider/security review | `session-id-0843` | Provider/account/config boundary, privacy, manual proof | Keep WU9 audit/status/pass-through only; any optional provider/account/config status seam needs privacy/snapshot classification before WU8. |
| Validation/handoff review | `session-id-0842` | Validation evidence, branch/worktree handoff, manual QA target | Implementation branches from `origin/dev` will not contain this local plan until closeout; either integrate the plan branch when requested or explicitly pass the plan artifact to implementation agents. |

Post-merge max-confidence lanes on 2026-05-24 after merging current `origin/dev`:

| Lane | Task id | Lens | Material result used |
| --- | --- | --- | --- |
| Product/scope review | `session-id-0808` | Product outcome, RC boundary, sequencing after latest merge | Keep the three-unit order; add the OpenCode `1.15.10` sidecar update as an authority input; preserve WU7 visibility-only and WU9 audit/status/pass-through scope. |
| Runtime seam review | `session-id-0807` | Runtime route/action/fork/shared-sidecar seams and `1.15.10` impact | Default runtime proof to the selected dev current-RID artifact; re-audit `1.15.10` route/payload behavior for actions, fork, commands, shell, and MessageV2 tool/patch/media parts; runtime-action live proof remains a WU7/WU10 gap. |
| Control/operator UX review | `session-id-0806` | Control UX, Avalonia constraints, accessibility, UI hardening | Add no-DevTools and accessibility acceptance inputs; keep UI snapshot evidence optional/write-mode; preserve recent Avalonia hardening constraints while making WU7 accessibility part of display work. |
| Persistence/data-safety review | `session-id-0805` | Snapshot/autosave/import/export safety and recovery | Treat imported rows as historical; call out current imported-message runtime-action targeting, control import transaction ordering, and workspace-global autosave retention as WU8 implementation gaps. |
| Provider/security review | `session-id-0804` | Provider/account/config boundary, secrets/privacy, manual proof | Keep WU9 conservative; classify existing persisted provider/model fields before WU8; narrow snapshot no-leak wording to OpenCodeAvalonia-owned metadata and keep exports workspace-private. |
| Validation/handoff review | `session-id-0803` | Validation, evidence quality, worktree handoff | Close out this plan branch before implementation by default; record `1.15.10` selected identities and blockers; tighten WU8 risk validation and branch/base evidence. |

## Scope

In scope for the three implementation units:

- Runtime/control parsing and display of OpenCode-owned tool/action activity using existing payloads and current routes.
- Runtime action fail-closed behavior and per-session isolation under the shared manager.
- Composer reproof for text, file/image attachments, `@` file/agent mentions, runtime `/` commands, private runtime-action aliases, `/new`, and one-shot `!` shell command.
- Fork/select-turn behavior using the upstream selected message boundary when supported by the selected sidecar.
- Provider/account/config audit, classification, and minimum non-secret status/pass-through only when a concrete OpenCode-runtime-owned gap is proven.
- Snapshot/autosave/import/export safety under shared topology.
- SampleHost-owned shell persistence/recovery only after product snapshot/recovery truth is proven.
- Automated validation and plan-ledger updates needed before the user's next manual validation phase.

## Out Of Scope

- Implementing this plan in this task.
- WU11 final Windows/current-RID manual validation.
- RC packaging/evidence closeout.
- Provider credential storage, provider auth policy, organization/account policy, token refresh, provider settings ownership, or OpenCodeAvalonia-owned settings UI.
- Host tool mediation, host tool override/control, or custom host tool execution policy.
- New upstream descriptor routes as an RC blocker for tool display polish.
- Rich Desktop compose semantics such as file ranges, comments, optimistic part projection, host slash command execution, command template expansion, or side-effect preview unless explicitly promoted later.
- Sample orchestration, shared sample engine, or moving host shell routing into product assemblies.
- Destructive archive/delete/kill/retention behavior before normalized runtime APIs, selected-sidecar proof, safety policy, and snapshot/recovery truth exist.
- Multi-RID sidecar support, official sidecar fallback, ambient `PATH` fallback, dynamic sidecar negotiation, CI/release claims, signing/checksum policy, or stable `1.0` API claims.

## Sequence

### 1. WU7/WU10 Operator Parity Bundle

Objective: prove the operator-facing runtime/control surface through the final shared-manager topology before provider and persistence truth build on it.

Implementation shape:

1. Re-audit current tool/action/composer/fork code and docs from the implementation task worktree before edits, using the selected OpenCode `1.15.10-avalonia.dev` current-RID artifact and `plans/2026-05-24-opencode-1-15-10-update-plan.md` as current sidecar truth. Include `1.15.10` route/payload shape for runtime actions, fork, command/shell routes, and MessageV2 tool/patch/media parts before claiming parity.
2. Tool/action visibility:
    - Derive better labels, status text, grouping, patch/apply-progress hints, external targets, and raw-detail fallback only from existing upstream payloads/routes.
    - Keep host tool mediation out of scope.
    - Keep unsupported or disabled actions fail-closed and recomputed from current session facts, not imported snapshot rows.
    - Prove tool/action activity and runtime actions remain per-session under shared sidecar/global-event fanout.
    - Treat runtime-action live selected-sidecar proof as required for WU7/WU10 action claims; fake-server tests and the sidecar version update are supplemental, not proof that runtime-action routes work.
    - Include adjacent accessibility checks for any touched affordance using `docs/reference/accessibility-acceptance.md`: useful automation names/help text, keyboard reachability, focus return, no hover-only access for required controls, and payload-derived tool names/statuses in accessible text where practical.
    - Do not add Avalonia Developer Tools, DiagnosticsSupport hooks, app-global diagnostics attachments, or DevTools-driven acceptance routes; the repo has rejected DevTools support before first release.
3. Composer reproof:
    - Reprove the current C# resolver for structured text, attachments, `@`, runtime `/`, private action aliases, `/new`, and one-shot `!` through the shared manager path.
    - Preserve draft/attachment transactional behavior for rejected operations and failures.
    - Preferred default: restore the typed draft/attachments when an exact runtime-action slash command fails. If implementation intentionally keeps the current immediate-clear behavior for exact actions, explicitly record and test it as a narrowed parity exception instead of silently treating it as full transactional parity.
4. Fork/select-turn:
    - Research current upstream/source behavior in the implementation task.
    - Prefer sending the selected/source message id to the upstream fork route and carrying matching normalized source metadata in navigation results.
    - Treat this as a runtime contract/invocation-context gap until proven: current runtime action dispatch does not carry a selected source-message boundary, so implementation may need normalized source-message context or a documented narrowed fail-closed claim.
    - Do not silently fork the wrong boundary.
    - Fork from stable state only.
    - Target an empty/off runner or require host/sample confirmation before replacing a live runner.
    - If upstream Desktop/TUI also restores a selected prompt into the fork target, either implement an appropriate normalized handoff or record a narrowed fork parity claim; do not claim full selected-turn parity while dropping that behavior silently.
5. Update durable docs only when public behavior, contract, validation, or current truth changes.

Acceptance criteria:

- Tool/action rows render useful current payload-derived display without new product dependencies on speculative descriptor routes.
- Runtime actions remain capability-gated and fail closed when unsupported, disabled, stale, or execution fails.
- Composer operations work through the final shared-manager path and preserve drafts/attachments according to documented transaction rules.
- Fork/select-turn dispatch uses the selected upstream boundary or fails closed with a named blocker.
- `1.15.10` route/payload findings for actions, fork, command/shell, and MessageV2 tool/patch/media parts are recorded in the active implementation plan before runtime parity claims.
- No host tool mediation, SampleOrchestration, dynamic sidecar negotiation, or sample-only runtime fallback is introduced.

Validation expectations:

- Focused runtime parser/action/fork tests.
- Focused control rich-surface/composer tests.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` when rich control surfaces are touched.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"` with strict current-RID artifact setup for runtime route/action/fork claims.
- `Risk=RuntimePolling` only if event/polling/active-run settling changes.
- `Risk=TranscriptRendering` or `Risk=TranscriptScroll` when tool-row rendering, transcript projection, expansion state, scroll anchoring, or import/export presentation behavior is materially touched.
- Opt-in UI snapshot vision captures from `docs/playbooks/ui-snapshot-vision.md` when visible control layout, dropdowns, flyouts, transcript density, composer chrome, or other UI-sensitive WU7/WU10 surfaces are changed. Snapshot generation/visual review supplements deterministic tests and risk groups; it is not a product API, golden baseline, CI gate, live sidecar proof, or substitute for manual Windows UI smoke when that is explicitly required.

### 2. WU9 Provider, Account, And Config Boundary Audit

Objective: settle provider/account/config scope before snapshot/recovery persists or rejects related facts.

Implementation shape:

1. Audit upstream CLI/runtime provider, auth, account, and config behavior from source and current selected-sidecar route availability.
2. Classify each candidate behavior as exactly one of:
   - already covered by current provider/model facts and run-target selection;
   - optional non-secret status/pass-through that is OpenCode-runtime-owned and worth adding now;
   - explicitly unsupported/fail-closed for first RC;
   - upstream/source/artifact blocker;
   - manual-QA-gated real OAuth/account claim.
3. Default outcome: existing `/provider`-derived model/provider facts are sufficient unless the audit proves a concrete host-framework gap.
4. Add no credential storage, token refresh, provider policy, account/org policy, app settings, provider settings, or credential-facing UI.
5. If an optional pass-through is promoted, keep it non-secret, replaceable/host-owned at the UI boundary, and backed by current runtime facts; update docs and tests accordingly.
6. Classify current provider/model facts that are already persisted today before WU8, including provider ids/names, model ids/names, variants/context/default flags, message model metadata, and child/catalog model fields. Treat them as workspace-private snapshot metadata unless explicitly proven share-safe.
7. Classify any optional provider/account/config status seam for privacy and snapshot/autosave behavior before WU8. Do not persist account identifiers, OAuth URLs/codes, auth headers, provider config contents, tokens, org/account fields, or other credential-adjacent values unless explicitly classified safe and non-secret.
8. If a real provider/OAuth/account claim is desired, stop for the manual QA checkpoint protocol before treating it as complete evidence.

Acceptance criteria:

- Provider/account/config posture is explicitly classified and documented.
- Current provider/model facts remain recomputed from current bootstrap/route truth.
- Existing persisted provider/model/message-model metadata is privacy-classified before WU8 snapshot/autosave semantics depend on it.
- No OpenCodeAvalonia-owned credential/auth-policy/provider-policy responsibility is introduced.
- Any optional status/pass-through surface is non-secret, runtime-owned, fail-closed, and proven against the selected sidecar or explicitly disabled.
- Basic LLM responses through already-configured OpenCode provider state are not misrepresented as provider-login/account parity proof.

Validation expectations:

- Source/route audit notes in the active implementation plan.
- Focused parser/transport tests only if a non-secret provider/account/config surface is added.
- `dotnet build OpenCodeAvalonia.sln` and fast suite if code/contracts change.
- `Risk=RuntimeSidecar` for any runtime route availability claim.
- Manual QA checkpoint only for named real OAuth/account/provider behavior.
- Docs-only validation if WU9 closes as audit/docs-only with no product/code/test changes.

### 3. WU8 Snapshot, Autosave, Import, Export, And Recovery Truth

Objective: prove persistence and recovery are truthful after operator parity and provider/account classification are stable.

Implementation shape:

1. Product snapshot/autosave safety:
    - Persist normalized transcript/operator/session state only.
    - Treat exported snapshots and autosaves as workspace-private persisted artifacts, not share-safe exports, unless a later explicit scrubbed-sharing mode is implemented.
    - Assert OpenCodeAvalonia-owned serialized metadata does not contain sidecar endpoint, host, port, PID, process path, lease id/key, generated Basic auth, auth headers, sidecar process internals, raw diagnostic payloads, or credential-adjacent provider/account/config values. Do not overclaim share-safe scrubbing of user-visible transcript/tool output; exports and autosaves remain workspace-private.
    - Include JSON-level proof that `LastError`, `StatusText`, restore notices, capabilities, route-state rows, action rows, catalog/session rows, and provider/account/config status rows cannot carry sidecar/auth/process internals or executable current truth after import.
    - Include sentinel JSON proof across messages, text/reasoning/tool parts, tool input/details/summary/error, `ToolActivities`, `LastError`, `StatusText`, restore notices, capabilities, route state, child/catalog/provider rows, and presentation state.
    - If serialized snapshot semantics change, make an explicit schema/migration decision instead of silently changing persisted-data meaning.
2. Imported stale facts:
    - Treat imported provider/model/agent/command/action/todo/child-session rows, route states, and runtime-action rows as historical unless current bootstrap/routes prove them again.
    - Current docs already classify imported action rows as historical, but current implementation/tests may still allow imported snapshot messages and message ids to enable runtime-action targeting. WU8 should align that behavior to the historical-only rule or record a deliberate narrowed exception.
    - Recheck stale WU7 tool/action/fork metadata and WU9 provider/account/status facts.
    - Imported provider/model ids may remain historical transcript metadata, but they must not become executable current run-target truth without current provider bootstrap rows.
    - Imported message ids and action rows must not become runtime-action route targets unless current sidecar/session facts prove that the target exists in the live session.
3. Shared topology persistence proof:
    - Add direct proof for two managed built-in sessions sharing one sidecar and storage root without autosave overwrite, cross-session leakage, or wrong-session restore.
    - Include same-workspace multi-session autosave retention proof; workspace-global retention must not prune another active/recoverable session's latest autosave when the configured maximum is low. Default behavior should preserve at least one latest recoverable autosave per active/recoverable session before applying any additional workspace-wide retention limit.
    - Prove `ExistingSessionId` exact attach wins over latest-autosave recovery for pane/session binding recovery.
4. Control import transaction:
    - Ensure failed runtime import does not leave mutated control presentation state such as expansion/scroll overrides.
    - Validate snapshot schema/safety before creating or mutating runtime/control state, including active-session creation/ensure paths, and roll back both runtime and presentation state on rejected or failed imports.
5. SampleHost shell persistence/recovery:
    - Keep sample shell state under `samples/OpenCodeAvalonia.ZellijSampleHost`.
    - Persist only tab/workspace/layout/pane/session-id binding and sample-owned UI state, including active tab, selected layout, stacked selected pane ids, workspace header side, workspace paths, pane overrides, pane/session binding, and monotonic pane/workspace ordinals when those sample facts are needed for faithful recovery.
    - Recover exact trusted persisted pane/session bindings only; this WU8 slice does not implement route-backed orphan session discovery or auto-placement.
    - Disable latest-autosave recovery for panes without a trusted persisted session binding; do not let newest autosave file selection bind the wrong pane.
    - Reject ambiguous or orphan persisted state instead of synthesizing panes from autosaves, fake catalog rows, or insufficient route metadata; persisted panes without an exact session binding may be restored only as unbound shell panes with latest-autosave recovery disabled.
    - Default any later promoted orphan recovery design to conservative off/not-auto-started behavior unless exact attach safety is proven and documented.
    - Do not implement destructive archive/delete/kill/retention in this unit.

Acceptance criteria:

- Snapshot/import/export/autosave behavior remains normalized and does not leak sidecar/process/auth internals.
- Snapshot/export/autosave artifacts are documented and treated as workspace-private unless a separate scrubbed-sharing design is promoted.
- Imported stale facts cannot promote current capabilities, executable models, actions, commands, catalog rows, provider/account status, or route states.
- Imported runtime-action rows and message ids cannot become executable route targets without current sidecar/session proof.
- Multiple managed sessions sharing one sidecar and storage root persist independently.
- Same-workspace multi-session autosave retention does not delete another session's only current recovery point under low retention settings.
- Failed or rejected imports do not create/replace a live runtime session and do not leave changed expansion, scroll, or presentation state behind.
- SampleHost persistence/recovery is sample-owned and does not become product shell doctrine or sample orchestration.
- WU8 SampleHost recovery is exact persisted state only, conservative/off by default for anything ambiguous, and explicitly excludes route-backed orphan recovery plus destructive archive/delete semantics.

Validation expectations:

- Focused runtime snapshot/autosave/import/export tests.
- Focused shared-manager persistence tests.
- Focused control import transaction tests.
- Focused Zellij SampleHost shell-state/recovery tests when sample persistence is added.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- `Risk=RuntimeSidecar` when recovery/session/catalog claims depend on selected sidecar routes.
- `Risk=RuntimePolling` if active-run settling, event/fallback, or autosave-after-refresh behavior changes.
- `Risk=ControlRichSurface` if control presentation import/export behavior changes materially.
- `Risk=TranscriptRendering` and/or `Risk=TranscriptScroll` when import/export/recovery touches transcript projection, expansion state, scroll anchoring, presentation rollback, or visible recovery presentation.

## Entry Criteria For Next Manual Validation Phase

Before asking the user to manually validate again, the implementation owner should have all of the following recorded in the active plans/final handoffs:

- WU7/WU10, WU9, and WU8 implementation work committed locally on task branches and, if the user requests closeout, integrated through the repo workflow.
- One exact cumulative validation target is named before manual validation: preferably the integrated `origin/dev` tip after closeout, or an explicitly accepted cumulative branch/worktree/commit if the user chooses to validate before integration.
- Current docs reconciled with the actual implemented behavior and exclusions.
- Manual blocker/bypass ledgers clear, or explicitly naming provider/manual/artifact blockers.
- Runtime route/action/fork/session/catalog claims are proven against the selected current-RID custom sidecar artifact, currently the stamped `1.15.10-avalonia.dev` local artifact for implementation proof.
- `dotnet build OpenCodeAvalonia.sln` passed after the final integrated code point.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed after the final integrated code point.
- Exact failing tests rerun and recorded if any validation failed during implementation.
- Matching risk groups run and recorded, including `Risk=RuntimeSidecar` for runtime route/event/artifact claims, `Risk=ControlRichSurface` for rich control/operator surfaces, and `Risk=TranscriptRendering`/`Risk=TranscriptScroll` when transcript projection, expansion, scroll anchoring, presentation rollback, import/export, or visible recovery presentation is touched.
- UI snapshot vision generation and visual review recorded for UI-sensitive control/sample visual changes when it materially reduces source-only styling risk; if not run, record `not run` with the reason.
- A manual validation checklist prepared for the user's phase, with covered and uncovered scope. GUI/app launches remain manual/operator-owned unless explicitly authorized for the exact launch.

## Defaults And Decisions Made

- The three-unit order is fixed for this pre-manual-validation push: WU7/WU10, then WU9, then WU8.
- Latest merged implementation sidecar truth is OpenCode `1.15.10-avalonia.dev`; use the selected current-RID dev artifact for these implementation work units. Release identity/provenance evidence for `1.15.10-avalonia.20260524.1` is deferred to RC packaging/release-readiness work and must not drive extra implementation abstraction.
- WU7 stays visibility/runtime-owned and does not add host tool mediation.
- WU10 keeps the current C# composer resolver unless a future explicit promotion changes composer semantics.
- WU9 closed conservatively as audit/classification plus one focused parser/snapshot test; optional provider/account/config status pass-through was not promoted, and provider credentials stay OpenCode/provider/host-owned.
- WU8 uses route-backed runtime truth and normalized snapshots, not autosave-derived fake catalog/session facts.
- WU8 should preserve at least one latest recoverable autosave per active/recoverable session before applying any additional workspace-wide retention limit.
- WU8 snapshot/export no-leak claims apply to OpenCodeAvalonia-owned metadata and diagnostics, not a share-safe scrub of user-visible transcript/tool output; snapshots/autosaves remain workspace-private unless a later scrubbed-sharing mode is promoted.
- Imported runtime-action rows are historical, and imported message ids must not become executable action targets without current sidecar/session proof; current implementation/tests may still need alignment on imported message targeting.
- Exact runtime-action slash failure should restore draft/attachment state by default; keeping immediate-clear behavior is allowed only as an explicit tested parity limitation.
- Selected-turn fork is implemented for current live source-message boundaries in the WU7/WU10 branch: the built-in runtime posts a fork `messageID` and fails closed for unknown, imported, or reverted source ids. Selected-sidecar live proof is still required before claiming artifact parity.
- Provider/account/config status was not added in WU9; if a later plan promotes it, it must be classified before WU8 or later persistence behavior relies on it.
- Existing provider/model/message-model metadata that is already serialized is classified as workspace-private snapshot/autosave metadata before WU8 relies on snapshot/autosave semantics.
- Manual validation needs one named cumulative ref/commit, not a set of unrelated local task branches.
- SampleHost persistence/recovery is illustrative sample shell behavior, not product shell doctrine.
- Destructive archive/delete/kill/retention remains deferred.
- Early SampleHost manual screenshots and current Zellij polish do not count as evidence for these three units.
- The latest merged `origin/dev` adds `tools/OpenCodeAvalonia.UiSnapshots` plus `docs/playbooks/ui-snapshot-vision.md`; use it as optional write-mode visual evidence for UI-sensitive implementation slices, not as a new completion requirement for non-visual runtime/provider/persistence work.
- The latest merged model-selector style parity slice narrows selector chrome styling risk, but it is not WU7/WU10 operator-parity implementation evidence for tool/action visibility, runtime actions, fork/select-turn behavior, or composer transactional reproof.
- The latest merged Avalonia hardening and no-DevTools decision are guardrails for implementation: preserve control-scoped compiled bindings, `ocaChrome` style isolation, current direct-property rationale, resource hygiene, and do not add Avalonia DevTools support as a validation/debug shortcut.

## WU7/WU10 Implementation Notes

- Branch `ai/operator-parity-prevalidation` implements the first WU7/WU10 slice only. It adds normalized runtime-action invocation context with optional `SourceMessageId`, uses it for fork `messageID` payloads, and fails closed for unknown/imported/reverted source ids before posting.
- Current live action visibility now uses `_liveMessages` as executable evidence. Imported snapshot messages remain rendered historical transcript content, but imported message ids no longer enable compact/undo/fork targets.
- Composer runtime-action slash submissions now share the prompt/command/shell transaction rule: draft text, attachments, and suggestions clear after successful acceptance and remain intact on runtime-action failure.
- `1.15.10-avalonia.dev` route proof for this slice is the `Risk=RuntimeSidecar` run against the app-local linux-x64 DebugHost native sidecar directory. The live smoke posts a fork with an explicit source id after a fake-provider prompt and asserts the returned child session reference preserves parent and selected source-message metadata; fake-server runtime-action tests cover the JSON `messageID` payload-body shape.
- Existing command and shell payload behavior was not expanded in this slice; focused control tests reprove command attachments and shell attachment isolation through existing paths, and no provider/account/config or persistence/recovery behavior was promoted.

## WU9 Implementation Notes

- Branch/worktree: WU9 is implemented on the existing stacked local worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-operator-parity-prevalidation` and branch `ai/operator-parity-prevalidation`; no new worktree, push, merge, cleanup, rebase, reset, amend, or GUI/sample-host launch was performed.
- Scope outcome: WU9 stayed conservative and did not change product runtime/core code. The only code-adjacent change is a focused runtime test proving raw auth/config-adjacent fields in the `/provider` payload are ignored by normalized provider/model capability parsing and do not serialize into an exported runtime snapshot.
- Source/route audit classification: existing OpenCode-owned `GET /provider` provider/model facts remain the first-RC provider surface. Upstream `/provider/auth`, OAuth authorize/callback behavior, `/config`, `PATCH /config`, and `/config/providers` exist but are credential/config-mutation adjacent and remain out of OpenCodeAvalonia first-RC product support.
- Current-truth classification: executable provider/model facts are recomputed from current bootstrap/route truth. Imported provider/model/message-model rows remain historical snapshot metadata and cannot become current executable run-target truth without current provider bootstrap rows.
- Privacy classification before WU8: provider/model/message-model metadata may persist provider ids/names, model ids/names/display names, variants, context-window, reasoning/current/preferred facts, route states, status/error/restore notices, transcript/tool content, and snapshot presentation state as workspace-private metadata. Snapshots and autosaves are not share-safe exports.
- Exclusions: do not persist or expose OpenCodeAvalonia-owned provider API keys, auth headers, OAuth URLs/codes, access/refresh tokens, `auth.json`, raw provider config/options/headers/base URLs, account/org identifiers, token-refresh state, sidecar endpoint/auth/process internals, or raw diagnostic payloads.
- Manual proof classification: basic LLM responses through already-configured OpenCode provider state are not provider-login/account parity proof. Real OAuth/account/provider behavior remains manual-QA-gated and out of scope until explicitly promoted.
- WU8 dependency outcome: the JSON-level snapshot safety proof now covers OpenCodeAvalonia-owned `LastError`, `StatusText`, title, preferred model/variant/agent, message metadata, restore notices, and route/capability/catalog/provider rows before stronger persistence claims. Arbitrary user-visible transcript/tool output remains workspace-private and not share-safe.

## WU8 Implementation Notes

- Branch/worktree: WU8 is implemented on the existing stacked local worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-operator-parity-prevalidation` and branch `ai/operator-parity-prevalidation`; no new worktree, push, merge, cleanup, rebase, reset, amend, or GUI/sample-host launch was performed.
- Runtime import now prevalidates schema, required structure, and OpenCodeAvalonia-owned metadata safety before ensuring/creating an active upstream session. Unsupported schema, malformed current-schema snapshots, and unsafe sidecar/auth/process/provider-adjacent metadata fail before upstream session creation or restored-state mutation.
- Review fix: latest-autosave recovery now skips malformed or safety-rejected current-schema autosaves and falls back to an older valid autosave; autosave writes publish through same-directory flushed temp files plus atomic move, and temp files are ignored by recovery/retention.
- Runtime import remains historical for stale provider/model/agent/command/action/todo/child/session/route facts. Existing WU7 live-message targeting hardening is preserved; imported runtime-action rows and imported message ids do not become executable action targets without current live session proof.
- Autosave retention now preserves the latest recoverable autosave in every session directory before applying any additional workspace-wide retention limit, so low `MaxAutosaveSnapshots` values no longer delete another active/recoverable session's only latest recovery point.
- Snapshot export/import safety sanitizes or rejects OpenCodeAvalonia-owned status/title/error/restore/preferred/model/agent/message-metadata/capability/todo/child-reference metadata for sidecar endpoint, generated auth/header, process path/PID, and credential-adjacent patterns while continuing to serialize user-visible transcript/tool content as workspace-private data. WU8 does not create a share-safe/scrubbed export mode.
- Control import now applies transcript presentation state only after the runtime import succeeds, so rejected runtime imports preserve prior tool/detail expansion state and other control presentation state.
- Shared managed sessions now have focused proof that two compatible built-in sessions sharing one lease and storage root autosave independently without cross-session JSON leakage, and that exact `ExistingSessionId` attach wins over latest-autosave recovery.
- Zellij SampleHost adds sample-owned shell-state save/recover support behind explicit `--shell-state` plus `--recover-shell-state`. It persists active tab, workspace header placement, workspace/tab/layout/pane data, selected stacked pane ids, monotonic ordinals, pane workspace overrides, and pane/session bindings when present. Recovered bound panes use exact `ExistingSessionId`; recovered unbound panes stay unbound with latest-autosave recovery disabled so they cannot attach the newest unrelated autosave.
- SampleHost recovery is conservative: ambiguous persisted state is rejected and falls back to the constructor defaults; no route-backed orphan catalog discovery, mixed-workspace `Recovered` tab, archive/reopen, delete/kill, retention, provider/account UI, or sample orchestration layer was added.

## Human-Needed Decisions

None for starting the implementation sequence under the conservative defaults above, provided the implementation owner receives this plan artifact or the plan branch is first integrated through the normal repo workflow.

Before the next manual validation phase, name the exact cumulative ref/commit to validate. Use the integrated `origin/dev` tip by default after closeout; ask the user only if validation is expected against another cumulative branch/worktree.

Ask the user only if implementation wants to preserve unsafe/ambiguous current behavior such as imported snapshot message ids enabling runtime actions, workspace-global autosave trimming deleting another session's only recovery point, credential-facing provider UI/config mutation, or share-safe snapshot exports. Do not ask about release identity during these implementation units; defer that to RC packaging/release-readiness work.

Future decisions become necessary only if implementation tries to claim or add:

- real provider/OAuth/account behavior;
- credential-facing UI or provider/account/config mutation;
- host tool mediation or host tool execution policy;
- destructive archive/delete/kill/retention behavior;
- replacing a live runner without explicit host/sample confirmation;
- richer Desktop compose semantics beyond current RC scope.

## Gaps, Concerns, And Blockers

- Any new upstream runtime route required by WU7, WU9, or WU10 is blocked until upstream/source/artifact intake and selected-sidecar proof are complete.
- Missing current-RID custom sidecar artifact blocks runtime support claims; fake-server/source tests are supplemental only. For current implementation, the default proof target is the local stamped `1.15.10-avalonia.dev` artifact.
- Release identity/provenance for `1.15.10-avalonia.20260524.1` is explicitly deferred to RC packaging/release-readiness work. It is not a blocker, gap, or design input for WU7/WU10, WU9, or WU8 implementation, and it must not cause compatibility layers, dynamic sidecar negotiation, or other code knots.
- The validated first-slice sidecar proof covers the selected-fork route/source-id boundary described above; remaining WU7/WU10 gaps are broader operator/tool/display/manual/UI coverage and any runtime-action behaviors outside that selected-fork source-id path, not a lack of proof for the selected-sidecar fork route itself.
- Real provider/OAuth/account claims are blocked until the user explicitly accepts a manual QA checkpoint for the named provider/auth scenario.
- Mixed-workspace recovery must not trust ambiguous catalog rows without explicit workspace metadata.
- This plan/routing branch is local until merged/pushed; implementation branches created from `origin/dev` will not contain this plan unless it is integrated after user authorization or explicitly supplied as context.
- Exact runtime-action slash draft behavior is resolved in the WU7/WU10 branch by preserving draft/attachments until runtime action acceptance and preserving them on failure.
- Imported snapshot message ids no longer enable current compact/undo/fork runtime-action targets; WU8 additionally prevalidates snapshot schema/structure/safety before runtime import can create upstream sessions or mutate restored state.
- Same-workspace autosave retention now preserves each active/recoverable session directory's latest snapshot before applying additional workspace retention.
- Route-backed SampleHost orphan auto-placement remains unimplemented in this WU8 slice; exact persisted pane/session bindings are recovered conservatively, unbound persisted panes restore only as unbound shell panes with latest-autosave recovery disabled, and ambiguous/orphan state is rejected instead of synthesized from autosaves or fake catalog rows.

## Implementation Handoff

Recommended implementation work units:

1. `ai/operator-parity-prevalidation` for the WU7/WU10 first slice and conservative WU9 classification, stacked locally as requested.
2. Continue with WU8 snapshot/recovery truth on the current accepted implementation route unless the coordinator chooses a separate task branch.

Each unit should use its own active dated plan or addendum if the scope is too large for one branch. Keep this sequence plan as the coordination record and update `plans/README.md` if later plans supersede it.

Because this plan was created on local branch `ai/prevalidation-rc-plan`, future implementation agents starting from fetched `origin/dev` will not see the artifact until the branch is closed out into the integration ref. Default handoff is to close out this plan branch into `origin/dev` before WU implementation. If closeout is not requested first, include this file path or its committed content explicitly in the implementation prompt.

Implementation owners should start each unit by reading this plan plus the latest `plans/2026-05-24-opencode-1-15-10-update-plan.md`, `docs/reference/accessibility-acceptance.md`, `docs/decisions/2026-05-21-no-avalonia-devtools-support.md`, `docs/reference/compatibility-versioning.md`, and current `docs/playbooks/test-selection.md`. Use the C# LSP broker only in write-mode task worktrees when useful; it is not a read-only review tool and does not replace source reads or tests.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create planning worktree | Complete | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-prevalidation-rc-plan` on branch `ai/prevalidation-rc-plan` from fetched `origin/dev`. |
| Load workflow/planning skills | Complete | Loaded `worktree-flow` and `max-confidence`; this task remains plan/docs-only. |
| Dispatch read-only review lanes | Complete | Four substantive investigate lanes are recorded above; one provider lane returned no useful findings and is excluded from evidence. |
| Dispatch max-confidence follow-up lanes | Complete | Six additional read-only investigate lanes are recorded above for product scope, runtime seams, control UX, persistence safety, provider boundary, and validation/handoff. |
| Synthesize plan | Complete | This artifact captures the three-unit sequence, defaults, blockers, validation, and manual-validation entry criteria. |
| Synthesize max-confidence refinements | Complete | Follow-up material findings were folded into WU7/WU10, WU9, WU8, validation-entry, human-decision, gap, and handoff sections without changing implementation scope. |
| Merge latest `origin/dev` | Complete | Task branch merged current `origin/dev`, including UI snapshot vision tooling/playbook and model selector style parity, with no sequence/order change. |
| Refresh plan after latest merge | Complete | Added UI snapshot vision as optional WU7/WU10 visual-validation evidence and clarified that landed selector styling does not satisfy the remaining operator-parity units. |
| Merge latest `origin/dev` after `1.15.10` sidecar and Avalonia hardening work | Complete | Task branch merged `origin/dev` through `642c674`; merge commit `33b9b04` left the worktree clean and branch diff against `origin/dev` remained this plan plus routing docs only. |
| Dispatch post-merge max-confidence review lanes | Complete | Six read-only investigate lanes are recorded above for product scope, runtime seams, control UX/Avalonia, persistence safety, provider/security, and validation/handoff after the latest merge. |
| Synthesize post-merge max-confidence refinements | Complete | Folded `1.15.10` dev-artifact proof posture, no-DevTools/Avalonia guardrails, accessibility acceptance, WU8 imported-message/action targeting, autosave retention, import transaction ordering, and provider/model privacy classification into this plan; release identity/provenance was demoted to deferred RC packaging/readiness scope. |
| Validate post-merge plan refresh | Complete | `git diff --check` passed; Markdown conflict-marker scan returned no matches; targeted stale completion-claim scan matches were reviewed as guarded/future-scope wording, blocker wording, or done-ledger wording for plan work only. |
| Update routing docs | Complete | `plans/README.md` and `docs/architecture/current-state.md` route to this plan. |
| Validate docs-only changes | Complete | `git diff --check` passed after the max-confidence refinements and after the latest-merge refresh; Markdown conflict-marker scans returned no matches; targeted stale completion-claim wording matches were reviewed as proof/condition wording or explicit non-completion caveats, not completion claims. |
| Commit task-branch handoff | Complete | Local task-branch commit captures this plan/routing update; final response records the exact tip hash. |
| Start WU7/WU10 implementation worktree | Complete | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-operator-parity-prevalidation` on branch `ai/operator-parity-prevalidation` from fetched `origin/dev` at `15bac25`. |
| Implement WU7/WU10 first slice | Complete | Product changes add normalized runtime-action invocation source context, post fork `messageID` from current live source facts, stop imported-only messages from enabling action targets, and make exact runtime-action slash submissions preserve draft/attachments until acceptance. |
| Validate WU7/WU10 first slice | Complete | Focused runtime/control tests, full build rerun, fast suite, `Risk=ControlRichSurface`, and `Risk=RuntimeSidecar` passed as recorded in this task handoff; initial build and initial fast suite failures were rerun after transient lock/test expectation fixes. |
| Implement WU9 conservative provider/account/config classification | Complete | Updated this plan, `docs/architecture/current-state.md`, `docs/architecture/product-boundary.md`, and `docs/reference/control-contract.md` with workspace-private provider/model metadata classification and no-provider-auth/config boundary. Added `ProviderBootstrapIgnoresRawAuthAndConfigAdjacentFields` in `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`. |
| Validate WU9 focused test and docs | Complete | Focused runtime test passed; `git diff --check` passed; Markdown conflict-marker scans over edited docs/plans returned no matches; targeted provider/account/config/OAuth/credential stale-overclaim scans were reviewed as expected boundary/exclusion wording, WU8 dependency wording, or historical-plan/future-scope references. |
| Implement WU8 runtime/control persistence truth | Complete | Runtime snapshot import prevalidates before session creation/mutation, autosave retention preserves latest per session directory, snapshot owned-metadata safety is tested/sanitized, control presentation import is transactional, and shared-manager persistence tests cover independent autosaves plus `ExistingSessionId` precedence. |
| Implement WU8 conservative SampleHost shell recovery | Complete with narrowed scope | SampleHost persists and recovers explicit shell/tab/layout/pane/session-binding state with exact `ExistingSessionId` and latest-autosave recovery disabled for panes; ambiguous persisted state is rejected. Route-backed orphan auto-placement is not implemented in this slice. |
| Validate WU8 focused tests | Complete | Focused runtime, shared runtime, control, and Zellij SampleHost tests passed as recorded below; `git diff --check` passed and conflict-marker scan found no matches. Later final WU8/cumulative validation also passed build, fast suite, and matching risk groups as recorded below. |
| Apply WU8 review fixes | Complete for re-review scope | Added atomic autosave publication, temp-file exclusion, malformed/safety-rejected autosave fallback, broader owned-metadata safety validation/tests, imported child-session historical-only behavior, and stale docs/plan wording reconciliation. |
| Validate WU8 review fixes | Complete for focused scope | `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~AutosaveEnabledWritesAtRecoverableBoundariesOnly|FullyQualifiedName~CorruptedLatestAutosaveFallsBackToOlderValidSnapshot|FullyQualifiedName~LatestAutosaveSkipsMalformedAndUnsafeCurrentSchemaSnapshots|FullyQualifiedName~SnapshotImportRejectsUnsafeOwnedMetadataBeforeMutatingRuntimeState|FullyQualifiedName~SnapshotImportRejectsUnsafeSerializedOwnedMetadataFields|FullyQualifiedName~ImportedSnapshotChildSessionPartsRemainHistoricalOnly|FullyQualifiedName~RuntimeDiscoversChildSessionsFromSubtaskParts|FullyQualifiedName~RuntimeMergesRouteChildrenWithTranscriptChildReferences|FullyQualifiedName~AutosaveRetentionPreservesLatestSnapshotPerSessionDirectoryWhenLimitIsLow"` passed 19 tests; `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SharedManagedSessionsAutosaveIndependentlyUnderOneStorageRoot|FullyQualifiedName~SharedManagedExistingSessionIdWinsOverLatestAutosaveRecovery"` passed 2 tests; `git diff --check` passed; anchored conflict-marker scans over edited WU8 docs/plan files found no matches. |
| Apply second WU8 review fixes | Implemented for local re-review scope | Export/autosave now sanitizes owned title/preferred/model/message-metadata/capability fields and covers bracketed/bare IPv6 loopback endpoints; SampleHost close saves configured shell state only on the first cancellable close before pane shutdown so the shutdown re-close cannot overwrite exact session bindings; docs/plan now distinguish unbound shell-pane restore from ambiguous/orphan rejection and keep snapshots/autosaves workspace-private rather than share-safe. |
| Validate second WU8 review fixes | Complete for focused scope | `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SnapshotExportAndAutosaveRedactOwnedMetadataButKeepsTranscriptToolContentWorkspacePrivate|FullyQualifiedName~SnapshotImportRejectsUnsafeSerializedOwnedMetadataFields"` passed 14 tests; initial parallel SampleHost run failed with a transient runtime PDB write lock, then `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~ClosePathSavesShellStateBeforeShutdownWithoutOverwritingExactSessionBindings|FullyQualifiedName~ShellStatePersistenceRecoversExactPaneSessionBindingsConservatively|FullyQualifiedName~AmbiguousShellStateIsRejectedWithoutRecoveringOrphanPanes"` passed 3 tests; `git diff --check` passed. |
| Record final WU8/cumulative validation evidence | Complete | Final WU8/cumulative evidence now records the focused WU8 runtime/control/SampleHost passes, build rerun success, fast suite, matching risk groups, docs validation, and GUI/manual validation as not run/not authorized/out of scope before WU11. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None for plan creation | None | None | None | None | Not needed | Clear | Proceed to separate implementation task when requested. |
| Deferred `1.15.10` release identity | Later RC packaging/release-readiness claims | Published/fetchable upstream gitlink and release asset/provenance evidence | Current implementation units only need local dev-artifact proof | Use stamped current-RID `1.15.10-avalonia.dev` local artifact for implementation proof; do not introduce release-identity abstraction or compatibility code | Not requested for this plan | Deferred; not an implementation blocker | Revisit only during RC packaging/release-readiness work. |
| Future provider/account manual QA | Real OAuth/account/provider claim, if promoted | Explicit scoped manual QA checkpoint for named provider/auth flow | Agents cannot supply provider credentials or human OAuth/account acceptance | WU9 keeps real OAuth/account/provider behavior out of scope and does not add provider settings UI, auth/config routes, token refresh, or config mutation | Not requested for WU9 | Deferred; WU9 clear | Ask checkpoint only if a later implementation promotes a real provider/account claim. |
| Future GUI/manual validation | User's next manual validation phase | Operator-run DebugHost/SampleHost/manual scenarios | Agents must not launch GUI/app commands without exact authorization and cannot observe user's Windows desktop state by default | Prepare checklist after WU7/WU9/WU8 automated proof; report GUI validation as manual | User requested work before next manual phase | Deferred | Do not claim WU11/manual validation until accepted evidence is recorded. |
| WU7/WU10 current-RID sidecar proof | Runtime route/action/fork claims | Repo-selected `1.15.10-avalonia.dev` current-RID sidecar artifact and runnable `Risk=RuntimeSidecar` setup | Agent can only use existing local artifacts and must not fabricate sidecar proof from fake-server tests | Used app-local DebugHost linux-x64 native sidecar produced by build; no fake-server proof substitution for the live fork smoke | Not needed | Clear for this slice | Preserve exact validation command/result in handoff; broader WU8/WU9/WU11 proof remains separate. |
| WU8 SampleHost orphan auto-placement | Route-backed orphan recovery beyond exact persisted pane/session bindings | Product/sample decision and route-backed catalog integration for orphan placement policy | Adding catalog-driven orphan discovery would broaden the sample shell beyond the requested conservative WU8 slice and risks creating sample orchestration doctrine | Do not synthesize orphan panes from autosaves or ambiguous catalog rows; recover exact trusted bindings only and reject ambiguous state | Not requested beyond WU8 conservative recovery | Deferred/narrowed | Revisit only if a later SampleHost recovery/parity unit explicitly promotes route-backed orphan placement. |

## Validation

Docs-only validation for this planning task:

- Passed: `git diff --check`.
- Passed: Markdown conflict-marker scan returned no matches.
- Reviewed: targeted stale/claim wording review for accidental WU7/WU8/WU9/WU10/WU11/provider/persistence completion claims found one false-positive route sentence in `docs/architecture/current-state.md`; that sentence now says the route "runs through" the three units rather than implying completion.
- Reviewed after max-confidence refinements: targeted stale completion-claim scan in this plan returned only proof/condition wording such as "gap is proven," "after product snapshot/recovery truth is proven," and "proof are complete"; no WU7/WU8/WU9/WU10/WU11/provider/persistence implementation-complete claim was introduced.
- Reviewed after latest-merge refresh: targeted stale completion-claim scan matched provider-proof guard wording, upstream-proof blocker wording, and the new explicit note that landed selector styling does not satisfy remaining operator-parity units; no WU7/WU8/WU9/WU10/WU11/provider/persistence implementation-complete claim was introduced.
- Passed after post-merge max-confidence refresh: `git diff --check`.
- Passed after post-merge max-confidence refresh: Markdown conflict-marker scan returned no matches.
- Reviewed after post-merge max-confidence refresh: targeted stale completion-claim scan matched future scrubbed-sharing wording, upstream proof-complete blocker wording, done-ledger wording for plan-only work, and prior validation-review wording; no WU7/WU8/WU9/WU10/WU11/provider/persistence implementation-complete claim was introduced.
- Product build/tests: not applicable because this task writes only planning/routing docs and does not change product code, contracts, build/test files, runtime behavior, or sidecar expectations.

WU9 implementation validation on 2026-05-24:

- Passed: `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter ProviderBootstrapIgnoresRawAuthAndConfigAdjacentFields`.
- Passed: `git diff --check`.
- Passed: Markdown conflict-marker scans over `docs/architecture`, `docs/reference`, and `plans` returned no matches.
- Reviewed: targeted provider/account/config/OAuth/credential stale-overclaim scans over `docs` and `plans` matched expected boundary/exclusion wording, WU8 dependency wording, historical investigation/plan routing, and future-scope references. No provider auth/config support, share-safe export, credential ownership, OAuth/account parity, or WU9-still-needed claim was introduced in current authority docs.
- Product build/fast suite: not run because WU9 changed docs plus one focused runtime test only and did not change product runtime/core code, contracts, build files, sidecar expectations, or GUI/sample behavior.

WU8 implementation validation on 2026-05-24:

- Failed then rerun route: initial parallel focused `dotnet test` attempts hit PDB file locks from concurrent builds in the same worktree; tests were rerun sequentially.
- Failed then fixed: a rerun of the shared persistence focused test exposed a test wait race where the assertion could read the initial empty autosave before the message autosave landed; the test now waits for the latest autosave JSON to contain the expected transcript text before asserting retained file contents.
- Passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~InvalidSnapshotSchemaFailsBeforeCreatingUpstreamSession|FullyQualifiedName~MalformedCurrentSchemaSnapshotFailsAtomicallyWithoutClearingRuntimeState|FullyQualifiedName~SnapshotImportRejectsUnsafeOwnedMetadataBeforeMutatingRuntimeState|FullyQualifiedName~SnapshotExportRedactsOwnedStatusAndErrorMetadataButKeepsTranscriptToolContentWorkspacePrivate|FullyQualifiedName~AutosaveRetentionKeepsLatestRecoverableSnapshotAcrossSessionDirectories|FullyQualifiedName~AutosaveRetentionPreservesLatestSnapshotPerSessionDirectoryWhenLimitIsLow"`.
- Passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SharedManagedSessionsAutosaveIndependentlyUnderOneStorageRoot|FullyQualifiedName~SharedManagedExistingSessionIdWinsOverLatestAutosaveRecovery"`.
- Passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~FailedSnapshotImportPreservesExistingPresentationExpansionState"`.
- Passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~ShellStatePersistenceRecoversExactPaneSessionBindingsConservatively|FullyQualifiedName~AmbiguousShellStateIsRejectedWithoutRecoveringOrphanPanes|FullyQualifiedName~SettingsAcceptWorkspaceFlagAndFirstPositionalWorkspace"`.
- Passed: `git diff --check`.
- Passed: conflict-marker scan over edited code/docs/test file types returned no matches.

Final WU8/cumulative validation on 2026-05-24:

- Passed: focused WU8 runtime tests, 26 passed.
- Passed: focused control import rollback, 1 passed.
- Passed: focused Zellij shell recovery, 4 passed.
- Passed on rerun: `dotnet build OpenCodeAvalonia.sln`, 0 warnings and 0 errors; the first run hit a transient PDB lock.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`, 721 passed and 0 failed.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling"`, 2 passed.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`, 7 passed.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`, 9 passed.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`, 15 passed.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"`, 17 passed using the current-RID artifact root with dev-source launch disabled.
- Passed: `git diff --check`.
- Passed: conflict-marker scan returned no matches.
- Reviewed: stale-overclaim scans matched expected boundary wording only.
- Not run/not authorized/out of scope before WU11: GUI/manual validation.
