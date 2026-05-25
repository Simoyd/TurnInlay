# SampleHost Startup Model Catalog Selector Plan

Date: 2026-05-25

## Status

- Phase: final validation and post-merge review evidence recorded; durable coordinator commit remains pending.
- Last updated: 2026-05-25 after merging `origin/dev` and passing final validation.
- Current confidence: high for implemented SampleHost-local catalog/cache route; post-merge review accepted the implementation with no must-fix issues.
- Branch/worktree: `ai/startup-model-catalog-plan` at `/home/operator/source/repos/worktrees/OpenCodeAvalonia-startup-model-catalog-plan`.
- Integration point: `origin/dev` at `8df77c9` was merged into this task branch before final validation via merge commit `dac4164`.
- Next action: coordinator durable commit remains pending; retained temp stash still exists as a backup and should be dropped after that commit. Do not claim push, cleanup, or coordinator completion from this plan update alone.

## Goal

Replace the current empty single-combo workspace default model dialog with a proper SampleHost-owned provider/model/variant selector backed by a startup-loaded OpenCode model catalog.

The selector must not defer to a vague runtime/default state after the initial first-run seed. OpenCode's configured model/default may be used only on the first SampleHost start to create the first workspace's explicit model default. After that, SampleHost owns explicit workspace defaults, the first workspace cannot be deleted, and new workspaces copy their initial model default from that first workspace.

## Scope

- Zellij SampleHost startup catalog loading for provider/model/variant facts.
- Zellij SampleHost workspace model-default selector UX.
- SampleHost shell-state behavior for explicit workspace model defaults.
- Workspace lifecycle rule: the initial/primary workspace is not deletable.
- New workspace default seeding from the primary workspace's explicit model default.
- Tests and docs for the SampleHost behavior.

## Out Of Scope

- Creating hidden/ghost OpenCode chat sessions.
- Provider/account/settings UI, credentials, OAuth/account/config mutation, provider auth policy, account/org policy, token refresh, or provider settings ownership.
- Parsing OpenCode config files in SampleHost.
- Adding `samples/OpenCodeAvalonia.SampleOrchestration` or an equivalent sample orchestration layer.
- Making `OpenCodeControl` own SampleHost workspace policy.
- General provider catalog editing or arbitrary runtime-sidecar negotiation.
- Agent-run Windows/SampleHost GUI smoke; manual UI validation remains operator-owned unless explicitly authorized.

## Authority Inputs

- User decision, 2026-05-25: the dialog should be a proper three-field selector like the run-target control: provider, model, variant.
- User decision, 2026-05-25: catalog load should happen automatically on startup.
- User decision, 2026-05-25: do not keep a reusable `runtime startup defaults`/clear-default concept in the workspace-default dialog.
- User decision, 2026-05-25: OpenCode's startup default is allowed only for first start to create the first workspace's explicit default.
- User decision, 2026-05-25: the first workspace can no longer be deleted, and new workspaces copy their initial model default from it.
- `AGENTS.md`: SampleHost remains sample-owned; provider/account/config ownership stays out of OpenCodeAvalonia; do not add sample orchestration.
- Runtime evidence: `OpenCodeRuntimeSession.InitializeAsync` loads capabilities before active-session creation, and `CreateSessionOnStart` is the branch that creates a chat session.
- Current implementation evidence: `CreateWorkspaceDefaultModelDialog` uses a single combo and reads model options from `pane.Control.Session?.Capabilities`, which can be empty for built-in active sessions and no-pane workspaces.

## Current Plan

### 1. Load a shell-level model catalog on startup

Add a SampleHost-owned startup catalog loader/cache that obtains provider/model/variant facts once for the current SampleHost workspace/runtime configuration.

Use a catalog-only runtime bootstrap path, not a ghost chat session:

- create or reuse an `OpenCodeRuntimeSession`/runtime-start path only far enough to initialize sidecar/runtime provider facts;
- set `CreateSessionOnStart = false`;
- set `ExistingSessionId = null`;
- set `RestoreLatestAutosaveOnStart = false` to avoid snapshot/autosave recovery creating or attaching sessions;
- use disabled persistence for the bootstrap if the runtime path requires persistence options;
- carry no `PreferredModel` or `PreferredAgent` into the bootstrap;
- read `OpenCodeSessionCapabilities.AvailableModels`, current/default model facts, and variants;
- dispose the bootstrap session after caching catalog facts.

Implementation must include a focused route-call proof or equivalent test double assertion that the catalog bootstrap does not call `POST /session`, does not attach `GET /session/{id}`, and does not import/restore autosave state.

The loader should have observable states for the SampleHost shell/dialog:

- loading;
- loaded with one or more provider/model rows;
- loaded empty;
- failed with a short non-secret error.

### 2. Treat the catalog as shell/runtime configuration data, not pane data

Do not source default-model choices from the active pane, first pane, target workspace pane, or any random visible pane. Panes may be absent, unstarted, failed, restored, hidden, or backed by built-in active sessions that are not exposed through `OpenCodeControl.Session`.

The dialog should read the SampleHost shell catalog cache. Started panes may later refresh or confirm the cache through capability facts if an existing narrow read seam makes that cheap, but they are not the primary source.

### 3. Seed before any fresh panes start

Startup catalog loading and primary-workspace seed/repair must happen before `StartSeededPanesAsync` or any equivalent fresh unbound pane auto-start. A pane started with no `PreferredModel` would preserve the removed runtime-default behavior.

If the startup catalog is unresolved, failed, or empty, do not silently auto-start fresh panes with no preferred model. Surface a SampleHost status and keep retry available. Existing exact restored sessions may remain attachable according to existing restore rules, but fresh unbound panes should wait for a valid explicit workspace default or a deliberate implementation-recorded bypass.

### 4. Seed the first workspace explicitly on first start

On the first no-shell-state/no-recovery startup path, after catalog bootstrap succeeds, initialize the primary first workspace with an explicit `WorkspaceDefaultModel` derived from OpenCode's reported configured/default model.

Fallback ordering for the first-start seed:

1. OpenCode reported current/default model if it resolves to a catalog row.
2. Provider default from runtime bootstrap facts if exposed through existing capability data or a narrow runtime catalog API.
3. First available catalog row as a last resort, with a visible SampleHost status/warning that no OpenCode default was reported.

If the catalog fails or is empty, keep the first workspace but mark model selection as unresolved and require catalog retry/repair before fresh panes start. Do not silently present this as a valid default.

### 5. Remove the dialog-level runtime-default/clear concept

The workspace default dialog should not show `Use runtime defaults`, `Clear`, or `runtime startup defaults` copy.

The dialog should show the current explicit workspace default, or a loading/error state if the startup catalog has not produced a selectable default yet.

Candidate wording:

- Current value: `Workspace default: <Provider> / <Model> / <Variant or Default>`.
- Loading: `Loading model catalog from OpenCode...`.
- Empty: `OpenCode did not report any provider/model options for this workspace.`.
- Failure: `Could not load the model catalog. Retry after checking provider configuration.`.
- Scope help: `Applies to future fresh panes. Existing panes and exact restored sessions are not retargeted.`.

Buttons:

- `Cancel`;
- `Retry` or `Refresh catalog` when loading failed or produced no rows;
- `Apply` enabled only for a valid provider/model selection.

### 6. Build a three-field selector

Replace the single provider/model/variant combo with dependent fields:

- `Provider` dropdown: provider display name, backed by provider id.
- `Model` dropdown: models filtered by selected provider.
- `Variant` dropdown: variants filtered by provider/model.

Variant handling:

- Always show `Default` as the first variant choice for a selected model.
- `Default` maps to `OpenCodeModelSelection.Variant = null`.
- Explicit variants remain real string values.

Apply rules:

- `Apply` is disabled until provider and model form a valid catalog-backed selection.
- Applying writes an explicit `WorkspaceDefaultModel` for the target workspace.
- Existing panes of every lifecycle state are not retargeted.
- Exact restored sessions keep their restored run-target/session metadata.
- Future fresh panes use the workspace's explicit `WorkspaceDefaultModel`.

### 7. Protect and use the primary workspace as the model-default source of truth for new workspaces

Track the initial/primary workspace identity as an additive optional root shell-state field, such as `primaryWorkspaceId`. Missing, invalid, or legacy values repair to `Tabs[0].Id` without quarantining otherwise valid state.

Rules:

- the primary workspace cannot be deleted, even when other workspaces exist;
- the delete/remove affordance for the primary workspace is disabled/blocked with clear status copy;
- newly added workspaces copy their initial `WorkspaceDefaultModel` from the primary workspace at creation time;
- the initial no-state seeded secondary workspace also copies the primary explicit default after first-start seeding, so no seeded fresh workspace starts with a null model default;
- later changes to the primary workspace default do not automatically retarget existing secondary workspaces unless the user opens each workspace dialog and applies a new value.

### 8. Shell-state and legacy migration

Persist explicit workspace model defaults as provider/model/variant metadata.

For existing shell-state files from the previous implementation where `WorkspaceDefaultModel` is missing or null:

- first-run/no-state path uses the startup seed described above;
- after successful catalog load, repair the primary workspace first and then copy the primary explicit default to recovered null/missing secondary workspaces;
- if catalog load fails or is empty, leave missing/null workspace defaults unresolved and block fresh unbound pane startup with visible retry/status rather than falling back to runtime defaults;
- malformed optional model metadata remains non-fatal and should not quarantine otherwise valid shell state.

Record whether migration repaired any workspace in non-secret SampleHost status or diagnostics, not by silently pretending a runtime default remains active.

## Defaults And Decisions Made

- Catalog loading happens automatically on SampleHost startup.
- The catalog is SampleHost shell-level/runtime-configuration data, not pane/workspace-pane data.
- For this slice, the catalog is loaded for the primary workspace/runtime configuration and treated as the SampleHost-wide model catalog. Do not load per-random-pane or per-visible-workspace catalogs.
- Do not create hidden OpenCode chat sessions.
- Do use a no-active-session startup catalog bootstrap if implementation proof confirms it fetches provider/model facts without `POST /session` or autosave recovery.
- The dialog has no runtime-default/clear button.
- `Default` in the variant dropdown means no explicit variant for the selected provider/model, not no workspace model override.
- The first workspace's explicit model default is the source for new workspace initial defaults.
- The first workspace is protected from deletion.
- Fresh unbound pane startup is gated on a resolved explicit workspace default; exact restored sessions keep existing restore precedence.

## Synthesized Review Findings

- Four read-only review lanes agreed the user is right to reject pane-sourced catalog data. The catalog should be shell/runtime configuration data loaded at startup, not derived from a random active/visible workspace pane.
- The no-active-session runtime bootstrap is feasible in source if `ExistingSessionId = null`, `CreateSessionOnStart = false`, `RestoreLatestAutosaveOnStart = false`, persistence is disabled, and no preferred model/agent is carried into the bootstrap. Implementation must prove no `POST /session`, no attach route, and no autosave import occurs.
- The biggest behavior risk is accidentally allowing fresh panes to start with null `PreferredModel`, which would preserve the runtime-default fallback the user explicitly rejected. Startup catalog seed/repair must happen before seeded/fresh pane auto-start, or fresh startup must be visibly blocked/retryable.
- `OpenCodeSessionCapabilities.CurrentModel` may be a resolved fallback rather than a provenance-bearing configured default. The first implementation can still use it as the best available seed, but should prefer a provider-default/catalog-result seam if implementation needs to distinguish configured default from first-row fallback.
- Empty versus failed catalog states may not be distinguishable through only `AvailableModels`. If accurate empty/failure UI is required, add a narrow runtime catalog result or SampleHost bootstrap result that carries non-secret route state/error classification.
- Persist primary workspace identity by stable id, not by title or current index. Missing legacy identity can repair to the first tab without quarantining shell state.
- Legacy null/missing workspace defaults should be repaired after successful catalog load by seeding primary first and copying primary to null/missing secondary workspaces. If catalog load fails, leave them unresolved and block fresh unbound pane startup rather than reintroducing runtime defaults.
- UX should call the protected first workspace the `Primary workspace`; disabled remove affordances/status should explain that new workspaces copy its model default.
- Persisted explicit defaults that are no longer in the current catalog should not be silently dropped. Show them as unavailable and require a valid catalog-backed replacement on edit.

## Max-Confidence Review Record

Review lanes: `4` read-only `investigate` lanes on 2026-05-25.

| Lane | Task/session | Scope |
| --- | --- | --- |
| Runtime bootstrap/session safety | `session-id-0772` | No-active-session bootstrap feasibility, ghost-session avoidance, route/default provenance, and product seam risk. |
| UX/product behavior | `session-id-0771` | Selector mental model, no-runtime-default copy, loading/error states, accessibility, and primary-workspace UX. |
| Shell-state/workspace semantics | `session-id-0770` | Primary workspace identity, deletion guard, migration, new workspace copy semantics, and exact-session precedence. |
| Implementation/validation/docs | `session-id-0769` | Sequencing, repo/product boundary, docs/test strategy, and plan handoff quality. |

Synthesis:

- No further human decision is required before implementation.
- Default implementation route is SampleHost-local catalog service/cache first, with a narrow runtime catalog/result seam only if needed for safe non-secret default/failure provenance.
- Default catalog scope is primary-workspace/runtime configuration for this SampleHost slice.
- Default legacy repair is copy-primary after successful catalog load; unresolved catalog blocks fresh unbound pane startup instead of falling back to runtime defaults.

## Human Decisions

None. The user has decided automatic startup catalog load, no dialog runtime-default fallback, primary-workspace deletion protection, and new-workspace copy-from-primary behavior. Review-lane ambiguities were defaulted conservatively in this plan.

## Gaps, Concerns, And Blockers

- No-active-session runtime bootstrap proof is now covered by the focused runtime test recorded in the Done Ledger; coordinator still needs the durable task commit.
- Current public capabilities may not distinguish OpenCode configured default from runtime first-row fallback, or empty catalog from failed catalog. Prefer SampleHost-local service first, but add a narrow runtime catalog/result seam if implementation needs non-secret provenance/error state for honest UI.
- Catalog scope is intentionally primary-workspace/runtime configuration for this slice; if future OpenCode provider facts prove meaningfully per-workspace-path, that should be a separate promoted behavior change.
- Provider credentials/configuration may still be missing or invalid; startup catalog failures must be visible and retryable, not papered over with fake model options.
- Manual UI validation remains not run unless explicitly authorized.

## Acceptance Criteria

- On startup, SampleHost attempts to load a provider/model/variant catalog automatically without creating a hidden OpenCode chat session.
- Startup catalog load and default seed/repair happen before fresh unbound pane auto-start; unresolved catalog/default state blocks fresh pane startup with visible retry/status.
- The default-model dialog uses the startup-loaded shell catalog, not pane/session scanning.
- The dialog uses three dependent selectors: Provider, Model, Variant.
- The dialog contains no `Use runtime defaults`, `Clear`, or `runtime startup defaults` text.
- Variant `Default` maps to `OpenCodeModelSelection.Variant = null` for the selected model.
- `Apply` is enabled only for a valid catalog-backed provider/model selection.
- First no-state startup seeds the primary workspace with an explicit model default derived from OpenCode's configured/default model where available.
- The primary workspace cannot be deleted.
- Primary workspace identity is persisted by stable id and legacy missing/invalid identity repairs to the first tab without state quarantine.
- New workspaces copy their initial model default from the primary workspace.
- The initial no-state seeded secondary workspace also receives a copied explicit model default after the primary seed.
- Applying a workspace default affects only future fresh panes for that workspace.
- Existing panes and exact restored sessions are not retargeted.
- Catalog load failure/empty states are visible and retryable without fake model options.
- Persisted explicit defaults that no longer resolve against the loaded catalog are shown as unavailable and require a valid replacement before applying a change.
- Shell-state persistence/recovery preserves explicit workspace model defaults and tolerates malformed optional metadata without quarantining otherwise valid state.

## Validation Strategy

- Focused SampleHost tests for startup catalog loader success, empty, and failure states using test hooks/fakes rather than live provider credentials.
- Focused runtime/SampleHost tests proving no chat session is created by the catalog bootstrap path, using runtime test doubles or route-call assertions for no `POST /session`, no attach route, and no autosave import/restore.
- Focused startup sequencing tests proving seeded/fresh unbound panes are not started with null `PreferredModel` when catalog/default seed is unresolved.
- Focused dialog tests for provider/model/variant dropdown dependency, `Default` variant mapping to null, disabled Apply before valid selection, and no runtime-default/clear text.
- Focused shell-state tests for first-run primary workspace explicit seed, protected primary workspace deletion, new workspace copy-from-primary, persistence/recovery, and malformed optional model metadata tolerance.
- Focused shell-state tests for additive `primaryWorkspaceId` persistence, legacy missing/invalid primary id repair, and null/missing workspace default repair from primary after successful catalog load.
- Focused pane lifecycle tests proving existing panes and exact restored sessions are not retargeted, while future fresh panes receive the explicit workspace default.
- `dotnet build OpenCodeAvalonia.sln -m:1` after implementation.
- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~ZellijSampleHostTests" -m:1` after implementation.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` after implementation.
- Risk-targeted slow tests only if implementation touches runtime sidecar/session startup semantics beyond a narrow read/catalog API; otherwise not applicable if changes stay SampleHost-local plus tests/docs.
- If implementation adds or changes `src` runtime catalog APIs, add focused `OpenCodeAvalonia.Runtime.Tests` coverage for the new seam.
- `git diff --check` and changed-file conflict-marker scan.
- Manual UI validation: not run unless explicitly authorized.

## Implementation Handoff

- Implementation, post-merge review acceptance, and final validation evidence are recorded in this task worktree; coordinator durable commit remains pending.
- Use the existing task worktree/branch for implementation only if this planning task is not already closed/cleaned; otherwise create a new implementation task worktree from current `origin/dev`.
- Prefer a narrow SampleHost shell-level service/cache for catalog state, using product runtime startup APIs rather than raw sidecar or config access.
- Promote a reusable runtime catalog/result API only if implementation investigation shows the SampleHost-local bootstrap cannot honestly expose non-secret default/failure provenance through existing capability facts.
- Ensure catalog seed/repair completes before `StartSeededPanesAsync` or any fresh unbound pane auto-start path.
- Do not add provider/account UI, config parsing, fake catalog options, hidden chat sessions, or sample orchestration.
- Update `samples/OpenCodeAvalonia.ZellijSampleHost/README.md` and `docs/architecture/current-state.md` when behavior lands.
- Update `docs/reference/control-contract.md` only if a public reusable control/runtime seam changes.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Manual UI validation | Not run | Agent must not launch SampleHost UI unless explicitly authorized for that exact launch; user explicitly kept app/UI/manual smoke out of scope for implementation. |
| Provider credentials/settings | Out of scope | Catalog load may fail if OpenCode/provider configuration is unavailable; implementation must show failure/retry rather than owning credentials. |
| Startup catalog live provider proof | Not required for planning | Implementation can use tests/fakes for automation; live provider/manual proof is separate unless user authorizes it. |
| Ghost chat session | Rejected | Plan uses no-active-session catalog bootstrap only; no hidden upstream chat session should be created. |
| Manual legacy-state migration choice | Resolved by default | After successful catalog load, null/missing legacy workspace defaults repair from the primary workspace; if catalog load fails, fresh unbound pane startup is blocked/retryable instead of using runtime defaults. |
| Retained temp stash | Pending cleanup after commit | A retained temporary stash still exists as a backup after post-merge review/validation and should be dropped only after the durable coordinator commit. |

## Done Ledger

| Item | Evidence |
| --- | --- |
| User decisions recorded | Goal, Authority Inputs, Defaults, and Acceptance Criteria record startup catalog load, no runtime-default dialog fallback, primary workspace protection, and new-workspace copy-from-primary. |
| Initial plan artifact created | `plans/2026-05-25-samplehost-startup-model-catalog-selector-plan.md` in `ai/startup-model-catalog-plan`. |
| Max-confidence review completed | Four read-only investigate lanes reviewed runtime bootstrap safety, UX/product behavior, shell-state/workspace semantics, and implementation/validation/docs. |
| Parent synthesis applied | Plan now requires no-session route-call proof, startup seed before fresh pane auto-start, explicit primary workspace id, copy-primary legacy repair after successful catalog load, and no runtime-default dialog fallback. |
| SampleHost startup catalog loader/cache implemented | `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleModelCatalog.cs` and `MainWindow.cs` load a shell-level catalog with `ExistingSessionId = null`, `CreateSessionOnStart = false`, `RestoreLatestAutosaveOnStart = false`, disabled persistence, and no preferred model/agent. |
| Startup default seed/repair implemented | `MainWindow.cs` loads catalog before `StartSeededPanesAsync`, seeds primary explicit default, copies primary default to null/missing workspaces, assigns fresh unbound pane defaults, and blocks unresolved fresh startup. |
| Dialog selector implemented | `MainWindow.cs` replaces the single combo and runtime-default/clear action with Provider, Model, and Variant selectors; `Default` maps to `Variant = null`; apply requires a valid catalog-backed provider/model. |
| Primary workspace policy implemented | `ZellijSampleShellState.cs`, `ZellijSampleShellStateStore.cs`, and `MainWindow.cs` persist optional `primaryWorkspaceId`, repair missing/invalid values to the first tab, block primary deletion, and copy primary defaults to new workspaces. |
| Ghost-session route proof added | `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs` proves no-active-session catalog bootstrap loads capabilities without `POST /session`, attach `GET /session/{id}`, event/session routes, or autosave restore/import activity. |
| Focused SampleHost proof updated | `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs` covers startup catalog dialog behavior, null variant default mapping, primary deletion protection, and new-workspace copy semantics. |
| Review-blocking startup catalog fanout fix applied | Initial post-implementation review found startup catalog failed/empty states could cause per-pane automatic force-refresh fanout during seeded startup. `MainWindow.cs` now blocks unresolved fresh seeded panes before `Task.WhenAll`, automatic seeded/added starts pass `allowCatalogRefresh: false`, direct Start/retry remains the explicit refresh path, and `StartupCatalogFailureBlocksFreshPaneStartupWithoutGhostDefaults` asserts startup catalog loader attempts remain exactly `1`. |
| Origin/dev merged before final validation | `origin/dev` was at `8df77c9` (`fix: fail closed for restored turns route errors`) and was merged into `ai/startup-model-catalog-plan` via merge commit `dac4164` before final validation. |
| Post-merge review accepted | Post-merge review accepted the implementation with no must-fix issues. Retained temp stash remains only as backup and should be dropped after the durable commit. |
| Final validation passed | `git diff --check` passed. Conflict-marker scan over changed `*.cs` and `*.md` passed. `dotnet build OpenCodeAvalonia.sln -m:1` passed with Build succeeded, 0 warnings, 0 errors. `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~ZellijSampleHostTests" -m:1` passed with 95 passed, 0 failed. `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~NoActiveSessionCatalogBootstrapLoadsCapabilitiesWithoutSessionCreateAttachOrAutosaveRestore" -m:1` passed with 1 passed, 0 failed. `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed with observed total 769 passed, 0 failed across Core 15, Runtime 360, Controls 239, DebugHost 22, ZellijSampleHost 120, and LspBroker 13. Slow `Risk=<area>` groups were not applicable because changed scope is SampleHost startup catalog/selector/state behavior plus tests/docs, with no runtime product route/event/sidecar seam changes. UI/app launch was not run and was unauthorized. |
