# SampleHost Model Defaults Follow-Up Plan

Date: 2026-05-24
Last updated: 2026-05-24 after merging `origin/dev` at `88b4ec1` and running max-confidence review.

Status: Implemented in the assigned task worktree after the explicit implementation prompt; awaiting coordinator handoff. The earlier pre-manual-validation/default shell-state persistence dependency has landed on `origin/dev`; this implementation builds on it without reimplementing that foundation.

## Scope Note

This plan now covers only `ZellijSampleHost` model/variant/agent default persistence and inheritance.

Default SampleHost shell-state persistence/recovery is already implemented separately by `origin/dev` commit `88b4ec1` and tracked by `plans/2026-05-25-zellij-samplehost-default-persistence-plan.md`. That landed work persists tabs, workspaces, panes, layout, and exact session bindings, but it does not persist workspace or pane model/default metadata and SampleHost pane startup still does not set `OpenCodeRuntimeConfiguration.PreferredModel` or `PreferredAgent`.

## Purpose

Capture the desired `ZellijSampleHost` model/default behavior without expanding the supported product boundary or making SampleHost a canonical ADE shell.

The user intent is:

- On first-ever SampleHost startup, seed SampleHost-owned workspace defaults from what OpenCode itself would choose by default if possible.
- Persist SampleHost-owned model/default state so later starts do not depend on OpenCode global recent state.
- New workspaces inherit the current workspace's default model/variant/agent because the app should always have at least one workspace.
- New panes inherit their owning workspace default.
- Reopened persisted panes/sessions keep their own model/variant/agent and must not be overwritten by workspace defaults.

## Current Facts After Latest Merge

- Default SampleHost shell-state persistence/recovery is landed and sample-local. It is exact-binding only and remains under `samples/OpenCodeAvalonia.ZellijSampleHost`.
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleShellState.cs` persists active tab/header/ordinals, tabs, panes, workspace paths, layout, and `ExistingSessionId`, but no model/variant/agent/default fields.
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleShellStateStore.cs` validates an exact schema version today; future default fields need explicit compatibility/backfill behavior so valid schema-1 state is not quarantined only because model/default fields are absent.
- SampleHost currently creates two no-state workspaces, `Workspace A` and `Workspace B`, so first-run seeding must handle both default workspaces rather than assuming a single first workspace.
- SampleHost pane runtime configuration currently sets workspace path, endpoint, exact session id when recovering, and autosave policy, but not `PreferredModel` or `PreferredAgent`.
- Last-workspace removal remains blocked in `MainWindow.cs` and should remain covered when model/default inheritance tests are added.
- `OpenCodeRuntimeConfiguration` already supports `PreferredModel` and `PreferredAgent`; these are sufficient for applying SampleHost-owned defaults to fresh panes.
- `OpenCodeAvalonia.Runtime` currently derives `Capabilities.CurrentModel` from host `PreferredModel` or provider defaults/first model and then sends an explicit prompt `model`/`variant` when submitting, so OpenCode's own default chooser usually does not run for OpenCodeAvalonia prompts.
- OpenCode's exact internal prompt target can involve explicit input model, default/selected agent model, configured model, global recent model state, and provider fallback. Current OpenCodeAvalonia provider bootstrap is only an approximation of exact OpenCode CLI behavior.

## Desired Model

Use a narrow three-layer default model:

1. **First-run app seed**
   - Used only to initialize SampleHost-owned workspace defaults when no persisted SampleHost default exists.
   - Prefer the selected sidecar's exact OpenCode default run target if a runtime/upstream seam exists.
   - If exact default is unavailable, require explicit fallback acceptance before claiming parity with OpenCode's default.
   - Do not persist null, stale, or failed bootstrap output as the durable app default.

2. **Workspace default**
   - Stored with SampleHost workspace metadata, next to workspace title/path/layout state.
   - Both built-in first-run workspaces receive the first-run app seed.
   - New workspaces copy the currently active workspace default.
   - Users can later change it through a SampleHost-owned settings/action surface only if that UI is explicitly scoped into the implementation.

3. **Pane/session current selection**
   - Stored separately when a fresh pane has a user/current selection that should survive close/reopen.
   - Fresh panes use pane selection if present, otherwise workspace default.
   - Exact persisted session binding wins over workspace and pane defaults.
   - Workspace defaults apply only to fresh/unbound pane startup, not to an already-bound session.

## Defaults And Decisions From Max-Confidence Review

- Human decisions needed for this plan update: none.
- Conservative implementation default: keep the first implementation SampleHost-local, using existing runtime `PreferredModel`/`PreferredAgent` inputs for fresh panes.
- Do not read or depend on OpenCode global `model.json` directly from SampleHost.
- If exact OpenCode default parity is required, add a narrow selected-custom-sidecar/runtime seam that returns a computed default run target; do not expose built-in endpoint/auth/process internals.
- If exact parity is not implemented, stop for explicit user acceptance before using approximate provider bootstrap defaults as the durable first-run seed.
- Treat variant and default-agent behavior explicitly: either the seam returns model, optional variant, and optional agent, or the plan/implementation records variant/agent as fallback/null rather than implying exact support.
- Do not infer or overwrite workspace defaults from arbitrary pane selections unless an explicit user action/setting defines that behavior.
- Adding model/default fields must not invalidate or quarantine otherwise valid existing shell-state files.
- Malformed or unavailable model/default metadata should be dropped/reseeded without discarding valid tabs, panes, layouts, or exact session bindings.

## OpenCode Default Acquisition Options

Preferred option when implementing exact parity:

- Add a runtime/sidecar seam that returns the selected sidecar's computed default run target, ideally covering provider id, model id, optional variant, optional agent, and a source/reason such as explicit config, recent state, agent default, or fallback.
- Use that seam only for first app/workspace seed when no SampleHost-owned default has been persisted.
- Validate any such seam with current-RID custom-sidecar proof when it changes runtime route behavior; source-only or fake-server proof is supplemental only.

Fallback options:

- Approximate from current provider bootstrap defaults. This is available today but does not exactly match OpenCode CLI behavior when config, agent defaults, or OpenCode global recent state should win.
- Omit `model` on the first prompt and let upstream choose. This can discover a model after a prompt is sent, but it does not satisfy open/close-without-prompt persistence.

Rejected option:

- Do not read or depend on OpenCode global `model.json` directly from SampleHost. It is the wrong ownership boundary for multi-workspace/multi-pane SampleHost recovery and may not be updated by OpenCodeAvalonia's prompt path.

## Implementation Shape To Reconsider Later

When promoted by a separate explicit implementation prompt:

1. Reassess this plan against then-current `origin/dev`, especially current `ZellijSampleShellState` schema and tests.
2. Add SampleHost-owned state fields for workspace default model selection, likely `OpenCodeModelSelection?`, optional variant, and optional preferred agent.
3. Add pane-level current selection fields only if pane selections need to survive close/reopen independently of exact session bindings.
4. Add schema compatibility/backfill so existing schema-1 shell state survives absent model/default fields.
5. Seed both built-in first-run workspaces from persisted SampleHost app/default seed, exact sidecar default, or explicitly accepted fallback in that order.
6. Copy active workspace defaults when adding a workspace.
7. Apply workspace/pane defaults to fresh pane startup through `OpenCodeRuntimeConfiguration.PreferredModel` and `PreferredAgent` only when there is no trusted persisted session binding/current session model.
8. Preserve exact-session model/agent on reopen; do not overwrite it with workspace defaults.
9. Treat invalid or unavailable model/default metadata as reseedable metadata, not corruption of the whole shell state.

## Expected Overlap And Sequencing

- The earlier prevalidation/default shell-state persistence blocker is resolved by `origin/dev` commit `88b4ec1`.
- Do not reimplement SampleHost shell-state persistence/recovery. Build only on the landed sample-local persistence model.
- The remaining high-risk design choice is exact OpenCode default parity versus an explicitly accepted approximate provider-bootstrap fallback.
- Best sequence: keep this plan as the handoff, then implement only after a separate prompt that chooses or accepts the default acquisition route.

## Implementation Record

- State shape stayed sample-local: `ZellijSampleModelDefaultState` is stored optionally on workspace/tab state and pane state, with provider id, model id, optional variant, and optional preferred agent.
- Existing schema-1 state without model-default fields remains schema-compatible. Shell-state load now sanitizes optional model-default metadata separately so malformed defaults are dropped without quarantining otherwise valid tabs, panes, layouts, selected stacked panes, or exact session bindings.
- First-run default acquisition uses the existing runtime capabilities bootstrap through `OpenCodeRuntime.StartSessionAsync` only for the default no-argument/manual-smoke shell-state path, only when startup is not suppressed/reset, and only when a non-null current or fallback model is available. This is an approximate provider-bootstrap fallback, not exact OpenCode CLI/global-recent default parity.
- Both built-in first-run workspaces are seeded when the bootstrap yields a default; no null or failed bootstrap result is persisted as an app default.
- New workspaces inherit the active workspace model default. Fresh panes apply pane model defaults when present, otherwise workspace defaults, via `OpenCodeRuntimeConfiguration.PreferredModel` and `PreferredAgent`.
- Exact reopened sessions keep their persisted `ExistingSessionId` precedence; `PreferredModel` and `PreferredAgent` are not passed for those exact-session starts.

## Acceptance Criteria When Implemented

- Existing shell-state files without model/default fields continue to load; no schema-1 state is quarantined solely because new fields are absent.
- Malformed model/default metadata is dropped or reseeded without losing valid tab/pane/session state.
- Both first-run default workspaces receive the initial SampleHost-owned default.
- Persisted SampleHost defaults win over later OpenCode/global default changes.
- New workspaces inherit the active workspace default.
- New fresh panes inherit their workspace default.
- Pane-level current selection persists only if explicitly supported and does not silently change workspace defaults.
- Exact reopened sessions retain their persisted/current run target and are not overwritten by workspace defaults.
- Existing `--no-shell-state`, `--no-recover-shell-state`, and `--reset-shell-state` behavior remains correct with model/default metadata present.
- Last-workspace removal remains blocked.

## Validation Expectations When Implemented

- Focused runtime tests for any new computed-default route/seam.
- Focused `OpenCodeAvalonia.ZellijSampleHost.Tests` for schema compatibility, first-run two-workspace seeding, persisted default reuse, new workspace inheritance, new pane inheritance, invalid default metadata handling, exact session reopen precedence, and state CLI flags.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- Matching slow risk group if the implementation changes selected-sidecar runtime route behavior or recovery/session binding behavior.
- Manual UI validation remains operator-owned unless explicitly authorized for the exact app launch.

## Max-Confidence Review Record

Review lanes: `4` read-only `investigate` lanes after merging latest `origin/dev`.

| Lane | Task/session | Scope |
| --- | --- | --- |
| Product/scope | `session-id-0800` | Product outcome and scope boundary after landed SampleHost default persistence. |
| Runtime/defaults | `session-id-0799` | Runtime contracts and exact OpenCode default acquisition fit. |
| State/tests | `session-id-0798` | Persistence state model, edge cases, failure modes, and focused tests. |
| Docs/workflow | `session-id-0797` | Plan artifact quality, validation strategy, and handoff durability. |

Synthesis:

- The plan remains useful, but only as a model/variant/agent defaults follow-up.
- No human decision is required to keep the plan current.
- Future implementation needs a human decision only if exact OpenCode default parity is rejected or too costly and an approximate provider-bootstrap fallback is proposed instead.
- The most important added implementation guardrails are schema compatibility, two first-run workspaces, exact session precedence, and not treating model/default metadata as whole-state corruption.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Prevalidation/default shell-state persistence work | Resolved for planning | Landed on `origin/dev` at `88b4ec1`; this plan now builds on that foundation. |
| Exact OpenCode default route/seam | Future design item | Required only if exact OpenCode default parity is in scope; otherwise user must explicitly accept approximate provider-bootstrap fallback. |
| Fallback acceptance | Future human decision if needed | No decision needed for this plan update; implementation should stop before claiming exact behavior from an approximate fallback. |
| Workspace-default settings UI | Deferred unless explicitly scoped | Persistence/inheritance can be implemented without adding a new user-facing settings surface. |
| Exact OpenCode default parity | Not implemented by design | Implementation uses the accepted conservative runtime/provider capability bootstrap fallback and records that it is approximate; no SampleHost `model.json` read and no new runtime sidecar seam were added. |
| Manual UI validation | Not run | No SampleHost GUI launch was authorized or run; validation is automated/headless only in this implementation turn. |
| Slow tests | Not run | No slow test or `Risk=...` group was run in this implementation turn. |

## Done Ledger

| Item | Evidence |
| --- | --- |
| Initial read-only investigation completed | Current SampleHost state, OpenCode default behavior, runtime preferred-model behavior, and active RC overlap were inspected before writing the original plan. |
| Deferred plan recorded | This file captured the desired behavior, sequencing, and implementation boundaries without changing product code. |
| Latest `origin/dev` merged into plan branch | Branch `ai/samplehost-model-defaults-plan` contains merge commit `f89e0f3` with `origin/dev` at `88b4ec1`. |
| Max-confidence review completed | Four read-only `investigate` lanes reviewed product scope, runtime/defaults, state/tests, and docs/workflow. |
| Plan updated after review | This file now reflects landed shell-state persistence, narrowed scope, defaults/decisions, acceptance criteria, validation expectations, and blockers. |
| SampleHost model-default persistence implemented | `samples/OpenCodeAvalonia.ZellijSampleHost` now persists/sanitizes workspace and pane model-default metadata, seeds default workspaces from conservative runtime bootstrap when available, applies defaults only to fresh panes, and preserves exact-session precedence. |
| Focused SampleHost validation run | `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~ZellijSampleHostTests" -m:1` passed with 85 passed, 0 failed. |
| Solution build validation run | `dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 warnings and 0 errors. |
| Fast-suite validation run | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 15, Runtime 347, Controls 233, DebugHost 22, ZellijSampleHost 109, LspBroker 13. |
| Diff whitespace validation run | `git diff --check` passed. |
| Conflict-marker scan | Edited `*.cs` and `*.md` files were scanned for conflict markers and passed. |
