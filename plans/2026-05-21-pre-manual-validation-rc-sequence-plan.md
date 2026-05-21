# Pre-Manual Validation RC Sequence Plan

Date: 2026-05-21

## Status

- Phase: ready-for-implementation planning only.
- Current confidence: high for sequence and boundaries after read-only review lanes.
- Next action: start implementation with WU7/WU10 operator parity in a separate write task; do not implement from this plan-writing task.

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
- `docs/playbooks/test-selection.md`
- `docs/decisions/2026-04-28-manual-qa-acceptance-checkpoints.md`
- `plans/README.md`
- `plans/2026-05-03-rc-prioritization-plan.md`
- `plans/2026-05-03-first-release-parity-implementation-plan.md`
- `plans/2026-05-03-rc-broad-research-synthesis-plan.md`
- `plans/2026-05-07-provider-boundary-samplehost-evidence-plan.md`

## Read-Only Review Lanes

| Lane | Task id | Lens | Material result used |
| --- | --- | --- | --- |
| Operator parity review | `session-id-0857` | WU7/WU10 tool/action/composer/fork scope | Keep WU7 visibility-only and WU10 on the current C# resolver; make selected-turn fork explicit and reconcile exact runtime-action draft behavior before claiming transactional composer parity. |
| Provider boundary review | `session-id-0853` | WU9 provider/account/config scope | Keep WU9 audit/status/pass-through only unless a concrete runtime-owned gap is proven; real OAuth/account claims need manual QA acceptance and selected-sidecar proof. |
| Persistence sequencing review | `session-id-0855` | WU8 snapshot/recovery truth | WU8 must recheck stale action/catalog/capability/provider/sample facts after WU7/WU9; shared managed sessions need direct autosave/snapshot proof; SampleHost recovery must not treat autosaves as catalog truth. |
| Validation/handoff review | `session-id-0854` | Evidence, workflow, manual validation entry | Use one dated sequence plan; preserve WSL worktree/local commit workflow; docs-only validation for this plan; later implementation requires build, fast suite, matching risk groups, and strict current-RID sidecar proof for runtime claims. |

One earlier provider-boundary review lane (`session-id-0856`) returned only a request for write authorization instead of substantive review findings; it made no repo changes and is not used as evidence.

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

1. Re-audit current tool/action/composer/fork code and docs from the implementation task worktree before edits.
2. Tool/action visibility:
   - Derive better labels, status text, grouping, patch/apply-progress hints, external targets, and raw-detail fallback only from existing upstream payloads/routes.
   - Keep host tool mediation out of scope.
   - Keep unsupported or disabled actions fail-closed and recomputed from current session facts, not imported snapshot rows.
   - Prove tool/action activity and runtime actions remain per-session under shared sidecar/global-event fanout.
3. Composer reproof:
   - Reprove the current C# resolver for structured text, attachments, `@`, runtime `/`, private action aliases, `/new`, and one-shot `!` through the shared manager path.
   - Preserve draft/attachment transactional behavior for rejected operations and failures.
   - Reconcile the exact-runtime-action slash ambiguity before claiming parity: either restore the typed draft/attachments on exact action failure or explicitly record and test the current immediate-clear exception as a narrowed behavior.
4. Fork/select-turn:
   - Research current upstream/source behavior in the implementation task.
   - Prefer sending the selected/source message id to the upstream fork route and carrying matching normalized source metadata in navigation results.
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
- No host tool mediation, SampleOrchestration, dynamic sidecar negotiation, or sample-only runtime fallback is introduced.

Validation expectations:

- Focused runtime parser/action/fork tests.
- Focused control rich-surface/composer tests.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` when rich control surfaces are touched.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"` with strict current-RID artifact setup for runtime route/action/fork claims.
- `Risk=RuntimePolling` only if event/polling/active-run settling changes.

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
6. If a real provider/OAuth/account claim is desired, stop for the manual QA checkpoint protocol before treating it as complete evidence.

Acceptance criteria:

- Provider/account/config posture is explicitly classified and documented.
- Current provider/model facts remain recomputed from current bootstrap/route truth.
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
   - Assert serialized snapshots/autosaves do not contain sidecar endpoint, host, port, PID, process path, lease id/key, generated Basic auth, auth headers, sidecar process internals, or raw diagnostic payloads.
2. Imported stale facts:
   - Treat imported provider/model/agent/command/action/todo/child-session rows, route states, and runtime-action rows as historical unless current bootstrap/routes prove them again.
   - Recheck stale WU7 tool/action/fork metadata and WU9 provider/account/status facts.
   - Imported provider/model ids may remain historical transcript metadata, but they must not become executable current run-target truth without current provider bootstrap rows.
3. Shared topology persistence proof:
   - Add direct proof for two managed built-in sessions sharing one sidecar and storage root without autosave overwrite, cross-session leakage, or wrong-session restore.
   - Prove `ExistingSessionId` exact attach wins over latest-autosave recovery for pane/session binding recovery.
4. Control import transaction:
   - Ensure failed runtime import does not leave mutated control presentation state such as expansion/scroll overrides.
5. SampleHost shell persistence/recovery:
   - Keep sample shell state under `samples/OpenCodeAvalonia.ZellijSampleHost`.
   - Persist only tab/workspace/layout/pane/session-id binding and sample-owned UI state.
   - Use route-backed catalog/session facts for recovered orphan sessions, not autosave files.
   - Place recovered orphan sessions in one mixed-workspace `Recovered` tab only when route-backed metadata is sufficient; ambiguous no-directory catalog rows must not auto-place panes.
   - Default recovered orphan panes to conservative off/not-auto-started behavior unless exact attach safety is proven and documented.
   - Do not implement destructive archive/delete/kill/retention in this unit.

Acceptance criteria:

- Snapshot/import/export/autosave behavior remains normalized and does not leak sidecar/process/auth internals.
- Imported stale facts cannot promote current capabilities, executable models, actions, commands, catalog rows, provider/account status, or route states.
- Multiple managed sessions sharing one sidecar and storage root persist independently.
- SampleHost persistence/recovery is sample-owned and does not become product shell doctrine or sample orchestration.
- Recovered/orphan behavior is route-backed, conservative, and explicitly excludes destructive archive/delete semantics.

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

## Entry Criteria For Next Manual Validation Phase

Before asking the user to manually validate again, the implementation owner should have all of the following recorded in the active plans/final handoffs:

- WU7/WU10, WU9, and WU8 implementation work committed locally on task branches and, if the user requests closeout, integrated through the repo workflow.
- Current docs reconciled with the actual implemented behavior and exclusions.
- Manual blocker/bypass ledgers clear, or explicitly naming provider/manual/artifact blockers.
- `dotnet build OpenCodeAvalonia.sln` passed after the final integrated code point.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed after the final integrated code point.
- Exact failing tests rerun and recorded if any validation failed during implementation.
- Matching risk groups run and recorded, including `Risk=RuntimeSidecar` for runtime route/event/artifact claims and `Risk=ControlRichSurface` for rich control/operator surfaces.
- A manual validation checklist prepared for the user's phase, with covered and uncovered scope. GUI/app launches remain manual/operator-owned unless explicitly authorized for the exact launch.

## Defaults And Decisions Made

- The three-unit order is fixed for this pre-manual-validation push: WU7/WU10, then WU9, then WU8.
- WU7 stays visibility/runtime-owned and does not add host tool mediation.
- WU10 keeps the current C# composer resolver unless a future explicit promotion changes composer semantics.
- WU9 defaults to audit/status/pass-through only; provider credentials stay OpenCode/provider/host-owned.
- WU8 uses route-backed runtime truth and normalized snapshots, not autosave-derived fake catalog/session facts.
- SampleHost persistence/recovery is illustrative sample shell behavior, not product shell doctrine.
- Destructive archive/delete/kill/retention remains deferred.
- Early SampleHost manual screenshots and current Zellij polish do not count as evidence for these three units.

## Human-Needed Decisions

None for starting the implementation sequence under the defaults above.

Future decisions become necessary only if implementation tries to claim or add:

- real provider/OAuth/account behavior;
- credential-facing UI or provider/account/config mutation;
- host tool mediation or host tool execution policy;
- destructive archive/delete/kill/retention behavior;
- replacing a live runner without explicit host/sample confirmation;
- richer Desktop compose semantics beyond current RC scope.

## Gaps, Concerns, And Blockers

- Any new upstream runtime route required by WU7, WU9, or WU10 is blocked until upstream/source/artifact intake and selected-sidecar proof are complete.
- Missing current-RID custom sidecar artifact blocks runtime support claims; fake-server/source tests are supplemental only.
- Real provider/OAuth/account claims are blocked until the user explicitly accepts a manual QA checkpoint for the named provider/auth scenario.
- Mixed-workspace recovery must not trust ambiguous catalog rows without explicit workspace metadata.
- Exact runtime-action slash draft behavior is a known WU10 ambiguity that must be resolved or documented during implementation.

## Implementation Handoff

Recommended implementation work units:

1. `ai/operator-parity-prevalidation` for WU7/WU10.
2. `ai/provider-boundary-prevalidation` for WU9, or a docs-only branch if the audit closes with no code changes.
3. `ai/persistence-truth-prevalidation` for WU8.

Each unit should use its own active dated plan or addendum if the scope is too large for one branch. Keep this sequence plan as the coordination record and update `plans/README.md` if later plans supersede it.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create planning worktree | Complete | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-prevalidation-rc-plan` on branch `ai/prevalidation-rc-plan` from fetched `origin/dev`. |
| Load workflow/planning skills | Complete | Loaded `worktree-flow` and `max-confidence`; this task remains plan/docs-only. |
| Dispatch read-only review lanes | Complete | Four substantive investigate lanes are recorded above; one provider lane returned no useful findings and is excluded from evidence. |
| Synthesize plan | Complete | This artifact captures the three-unit sequence, defaults, blockers, validation, and manual-validation entry criteria. |
| Update routing docs | Complete | `plans/README.md` and `docs/architecture/current-state.md` route to this plan. |
| Validate docs-only changes | Complete | `git diff --check` passed; Markdown conflict-marker scan returned no matches; targeted completion-claim wording review was run and the one false-positive route sentence was narrowed. |
| Commit task-branch handoff | Complete | Local task-branch commit captures this plan/routing update; final response records the exact tip hash. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None for plan creation | None | None | None | None | Not needed | Clear | Proceed to separate implementation task when requested. |
| Future provider/account manual QA | Real OAuth/account/provider claim, if promoted | Explicit scoped manual QA checkpoint for named provider/auth flow | Agents cannot supply provider credentials or human OAuth/account acceptance | Keep WU9 audit/status/pass-through only unless promoted; do not claim real OAuth/account behavior | Not requested for this plan | Deferred | Ask checkpoint only if implementation promotes a real provider/account claim. |
| Future GUI/manual validation | User's next manual validation phase | Operator-run DebugHost/SampleHost/manual scenarios | Agents must not launch GUI/app commands without exact authorization and cannot observe user's Windows desktop state by default | Prepare checklist after WU7/WU9/WU8 automated proof; report GUI validation as manual | User requested work before next manual phase | Deferred | Do not claim WU11/manual validation until accepted evidence is recorded. |

## Validation

Docs-only validation for this planning task:

- Passed: `git diff --check`.
- Passed: Markdown conflict-marker scan returned no matches.
- Reviewed: targeted stale/claim wording review for accidental WU7/WU8/WU9/WU10/WU11/provider/persistence completion claims found one false-positive route sentence in `docs/architecture/current-state.md`; that sentence now says the route "runs through" the three units rather than implying completion.
- Product build/tests: not applicable because this task writes only planning/routing docs and does not change product code, contracts, build/test files, runtime behavior, sidecar expectations, or validation guidance.
