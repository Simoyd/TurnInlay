# Target-Scoped Model Catalog And Workspace Default Plan

Date: 2026-06-04
Status: Code reviewed; hold-to-close readiness fix recorded; full SampleHost tests passed after that fix; manual Windows/WSL UI validation remains not run. This plan does not claim coordinator completion, commit, push, or handoff state.

## Problem

Zellij SampleHost currently keeps one shell-level startup model catalog, loaded from the primary workspace target. This works for same-target Windows/local workspaces, but mixed Windows and managed WSL workspaces can create fresh panes with no catalog-backed `PreferredModel`. Those panes are configuration-blocked before runtime startup with:

> Start blocked for OpenCodeAvalonia until a catalog-backed workspace default model is selected.

This is not evidence that shared sidecar leasing is broken. Runtime sidecar sharing is already target-keyed; the SampleHost catalog/default layer is too app-wide for mixed targets.

## Current Understanding

- Sidecar sharing should remain app-process shared and target-keyed.
- A model catalog is target/config/credential-sensitive, not only OpenCode-version-sensitive.
- Same packaged OpenCode version on Windows and WSL does not guarantee the same available provider/model/default catalog.
- The current SampleHost startup catalog is loaded from the primary workspace target and repaired into compatible workspaces only.
- Windows/current-RID defaults are intentionally not blindly copied into managed WSL workspaces.
- Fresh panes require a catalog-backed `PreferredModel` before startup; otherwise startup is blocked before sidecar acquisition/start.

## Target Behavior

Make SampleHost model catalog/default state target-scoped, not app-wide and not strictly workspace-path-wide.

Target compatibility key should start with:

- acquisition kind: built-in current RID or managed WSL for the current simple SampleHost route
- runtime target kind
- WSL distro/authority for managed WSL
- external endpoint identity remains out of scope for this SampleHost plan; stale external/manual WSL records should fail closed or normalize back to the supported simple route instead of replaying endpoint state
- optional later extension for host-owned config/env policy if provider config can vary within the same runtime target

For this SampleHost plan, the default key is target-only. That keeps the fix small and matches the current sidecar-sharing model, but it must not claim correctness for workspace-local OpenCode project config differences inside one target. If same-target workspaces can intentionally expose different provider/model catalogs, a later host-owned config-policy/fingerprint dimension is required before sharing defaults across them.

Expected behavior:

- Two Windows/local tabs share the Windows target catalog/default and Windows sidecar.
- Two managed WSL tabs in the same distro share the WSL target catalog/default and WSL sidecar.
- A Windows tab with a WSL pane uses or loads the WSL target catalog/default for that pane.
- Different WSL distros use separate target catalogs/defaults.
- External endpoint catalog/default expansion remains out of scope for this SampleHost plan.
- Unused target sidecars become releasable once no pane/session/catalog operation still holds a lease.

## Model Selection Policy On Target Switch

When a workspace or pane switches targets, treat the old model selection as a preference, not as authority:

1. Load or reuse the new target catalog.
2. Try to resolve the previous provider/model/variant against the new target catalog.
3. If the exact same provider/model/variant selection exists, apply that catalog-backed selection for the new target.
4. If provider/model exists but the old variant does not, do not silently strip or change the variant; use the new target catalog default.
5. If the old selection does not exist, use the new target catalog default.
6. If no default exists, use the first selectable row only if the existing SampleHost default/fallback policy allows it; otherwise require explicit user selection.

This keeps the safety invariant: every fresh pane startup uses a selection backed by the target it will actually run on.

## Implementation Shape

1. Add a small SampleHost-owned target catalog/default cache keyed by normalized catalog target.
2. Cache pure catalog/default state only: status, rows, resolved target default, error text, in-flight load/generation, and target display label. Do not retain runtime sessions, HTTP clients, sidecar leases, endpoints, credentials, or processes in the cache.
3. Use a per-target single-flight load with a generation/token. Stale completions must prove the key/generation is still current before updating defaults, status, shell state, or panes.
4. Replace single `_modelCatalog` startup assumptions with target lookup/loading for the pane/workspace being started, retargeted, or configured.
5. Keep sharing defaults between workspaces whose normalized catalog target matches.
6. Run target catalog/default resolution before every fresh startup-capable path: seeded startup, add workspace, add pane, manual start, workspace target change, and pane workspace override.
7. Update the workspace default model dialog to use the clicked workspace target catalog, not the primary workspace catalog. Show target-specific loading, failure, retry, and fallback/default status.
8. On workspace/pane retarget, re-resolve or clear workspace defaults and pane `PreferredModel` for the new effective target. Persisted and existing selections are preferences until validated against the effective target catalog.
9. Dispose/release catalog-bootstrap leases after catalog load, and rely on runtime sidecar lease ref-counting for active sessions. Cancel abandoned target loads on shutdown/removal where practical; otherwise ignore stale completions.
10. Preserve existing live-conversation safety: do not silently retarget an active conversation across Windows/WSL boundaries.
11. Persist workspace/pane defaults with enough target provenance to avoid replaying a stale Windows-backed default as WSL-backed state. Legacy unscoped model selections should be revalidated against the effective target catalog before fresh-pane startup, not quarantined solely because target provenance is absent.
12. Preserve exact restored session behavior separately: `SessionRunTarget` remains tied to compatible exact session bindings, and fresh panes continue to ignore `SessionRunTarget`.

## Validation Plan

- Unit/headless tests for two Windows/local workspaces sharing one target catalog/default.
- Tests for first WSL workspace loading its own target catalog/default when primary is Windows/local.
- Tests for second WSL workspace in same distro reusing the first WSL catalog/default.
- Tests for different WSL distro not reusing the first WSL catalog/default.
- Tests for target switch preserving the old model only when it resolves in the new target catalog.
- Tests for target switch falling back to new target default when the old model is absent.
- Tests for provider/model match with missing old variant falling back to new target default.
- Tests for add-workspace, add-pane, manual start, workspace target change, and pane workspace override all using target catalog/default resolution.
- Tests for the default-model dialog using the clicked workspace's target catalog and reporting target-specific load/failure status.
- Tests for legacy unscoped persisted defaults being revalidated or cleared without quarantining otherwise valid shell state.
- Tests for failure scoping: a WSL catalog failure must not poison Windows/local target status, and vice versa.
- Tests that stale catalog load completion does not overwrite a newer target/default.
- Tests for workspace removal/shutdown during target catalog load.
- Risk-targeted runtime/sidecar lease tests only if runtime lease behavior is changed; otherwise product runtime tests are not required for a SampleHost-only catalog cache.
- Normal implementation validation still needs the repo fast suite after code changes.
- Manual UI validation remains required for real Windows/WSL startup UX, target-specific wording, same-distro reuse, and sidecar shutdown/release observation.

## Max-Confidence Review Synthesis

Review lanes used on 2026-06-04:

- Product/user outcome and SampleHost boundary.
- Architecture/runtime integration fit.
- Concurrency, stale async results, and sidecar/catalog lifetime.
- Persistence, schema compatibility, and target metadata.
- Validation strategy and UX/status wording.

Human decisions: none. The safe default is to implement target-scoped SampleHost behavior, keep it local to the sample unless a runtime gap is proven, validate old selections against the new target catalog before reuse, and avoid claiming correctness for same-target workspace-local provider config differences.

Material findings folded into this plan:

- Target-scoped catalog/defaults must apply to every startup-capable path, not only seeded startup.
- Existing persisted model selections and pane `PreferredModel` values are not trustworthy as catalog-backed after a target change; treat them as preferences until revalidated.
- The workspace default model dialog must become target-aware; otherwise users can still be blocked on non-primary WSL targets.
- Catalog load state should be single-flight per target and pure data only, with stale completion protection.
- Catalog failures and status text should be target-scoped.
- Existing shell-state compatibility should remain non-destructive: do not quarantine valid state only because old model selections lack new target provenance.
- External endpoint UI expansion remains out of scope unless separately promoted.

## Out Of Scope For This Plan

- Provider/account/settings UI.
- Credential synchronization between Windows and WSL.
- Changing OpenCode runtime sidecar lease keys unless implementation proves a runtime gap.
- Cross-process sidecar sharing.
- Retargeting live conversations without explicit safety affordances.
- Productizing SampleHost as the canonical ADE shell.

## Flat Done Ledger

- 2026-06-04: Investigated the reported WSL second-tab block as a read-only source review with three subagent lanes; concluded the immediate issue is SampleHost app-wide catalog/default state, not broken sidecar sharing.
- 2026-06-04: User accepted the direction to attempt old model reuse only after validating it against the new target catalog, otherwise fall back to the new target catalog default.
- 2026-06-04: Recorded this target-scoped catalog/default implementation plan; no implementation started.
- 2026-06-04: Ran five max-confidence read-only review lanes and folded the synthesis into this plan; no implementation started.
- 2026-06-04: Implemented SampleHost-local target-scoped model catalog/default cache for the current simple route, keyed by acquisition kind, target kind, and managed WSL authority; fresh startup, add-workspace, add-pane, manual start, workspace target change, pane workspace override, and default-model dialog paths now resolve against the effective target catalog. External endpoint catalog/default expansion remains out of scope; stale external/manual WSL records are legacy-safe and do not replay endpoint state through this route.
- 2026-06-04: Added/updated Zellij SampleHost tests for mixed Windows/local plus managed WSL default loading, same-distro WSL catalog sharing, different-distro catalog separation, exact selection reuse, and missing-variant fallback to the new target default.
- 2026-06-04: Ran `NUGET_PACKAGES=/home/operator/source/repos/worktrees/OpenCodeAvalonia-target-scoped-catalog-plan/artifacts/nuget DOTNET_CLI_HOME=/home/operator/source/repos/worktrees/OpenCodeAvalonia-target-scoped-catalog-plan/artifacts/dotnet-home dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --no-restore`; passed with 189/189 tests.
- 2026-06-04: Fixed review-found gaps so fresh panes with restored non-null `PreferredModel` values wait for target-catalog validation before startup/configuration, and workspace target changes load/reuse the new target catalog before resolving workspace/pane defaults.
- 2026-06-04: Ran focused review-fix tests for stale fresh-pane preferred-model validation, workspace target catalog loading, seeded fresh-pane catalog waiting, pane override fallback, and adjacent workspace-change flows; passed with 7/7 tests.
- 2026-06-04: Ran `NUGET_PACKAGES=/home/operator/source/repos/worktrees/OpenCodeAvalonia-target-scoped-catalog-plan/artifacts/nuget DOTNET_CLI_HOME=/home/operator/source/repos/worktrees/OpenCodeAvalonia-target-scoped-catalog-plan/artifacts/dotnet-home dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --no-restore`; passed with 191/191 tests after the review fixes.
- 2026-06-04: Fixed the review-found started-pane workspace switch stale-generation race by guarding target catalog completion before unresolved-model checks, runtime configuration apply, or restart.
- 2026-06-04: Added a regression test proving a stale started-pane switch catalog completion cannot apply/start the old target after a newer inactive retarget supersedes it.
- 2026-06-04: Ran focused stale-retarget tests and full `NUGET_PACKAGES=/home/operator/source/repos/worktrees/OpenCodeAvalonia-target-scoped-catalog-plan/artifacts/nuget DOTNET_CLI_HOME=/home/operator/source/repos/worktrees/OpenCodeAvalonia-target-scoped-catalog-plan/artifacts/dotnet-home dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --no-restore`; passed with 193/193 tests.
- 2026-06-04: Fixed the remaining workspace target-change repair stale-completion path by adding tab workspace-change generation/currentness checks and passing pane-effective-workspace guards into fresh-pane model repair.
- 2026-06-04: Added a regression test proving a stale workspace-change pane override catalog completion cannot overwrite a newer pane retarget's target, preferred model, runtime configuration, status, or dirty/save-observable state.
- 2026-06-04: Ran focused `WorkspaceTargetChangeIgnoresStalePaneOverrideCatalogCompletionAfterPaneRetarget`; passed 1/1.
- 2026-06-04: Ran full `NUGET_PACKAGES=/home/operator/source/repos/worktrees/OpenCodeAvalonia-target-scoped-catalog-plan/artifacts/nuget DOTNET_CLI_HOME=/home/operator/source/repos/worktrees/OpenCodeAvalonia-target-scoped-catalog-plan/artifacts/dotnet-home dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --no-restore`; passed with 194/194 tests.
- 2026-06-04: Strengthened the stale fresh-pane resolution guard to require the pane still be owned by the tab before applying a catalog completion.
- 2026-06-04: Reran focused `WorkspaceTargetChangeIgnoresStalePaneOverrideCatalogCompletionAfterPaneRetarget`; passed 1/1.
- 2026-06-04: Final read-only code review found no material code correctness issue; it identified stale docs/plan wording that still described the pre-fix full-suite failure and overclaimed external endpoint catalog/default separation.
- 2026-06-04: Fixed the hold-to-close readiness issue after the stale 193/194 failure evidence; reran full `NUGET_PACKAGES=/home/operator/source/repos/worktrees/OpenCodeAvalonia-target-scoped-catalog-plan/artifacts/nuget DOTNET_CLI_HOME=/home/operator/source/repos/worktrees/OpenCodeAvalonia-target-scoped-catalog-plan/artifacts/dotnet-home dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --no-restore`; passed with 194/194 tests.
- 2026-06-04: Manual Windows/WSL UI validation remains not run, and this plan cleanup does not claim coordinator completion, commit, push, or handoff state.

## Manual Blocker And Bypass Ledger

- No current blocker for source implementation or focused automated SampleHost tests.
- Human decisions: none before implementation under the target-scoped SampleHost default.
- Manual Windows/WSL UI validation will be required after implementation because agents should not launch the interactive SampleHost without explicit authorization for that exact launch.
- If the product later chooses a single host-owned provider/model configuration shared across Windows and WSL, this plan should be narrowed so target catalogs validate availability but do not own independent user-facing defaults.
- If the product later requires correctness for workspace-local OpenCode config differences inside the same normalized target, add a host-owned config-policy/fingerprint dimension to the catalog key before sharing defaults across those workspaces.
