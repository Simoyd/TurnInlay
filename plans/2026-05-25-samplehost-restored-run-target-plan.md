# SampleHost Restored Run Target Persistence Plan

## Status

- Phase: implemented in the assigned worktree; awaiting coordinator review/validation/handoff.
- Last updated: 2026-05-25 after implementation.
- Current confidence: high for the implemented root-cause fix after focused runtime and SampleHost tests passed locally.
- Branch/worktree: `ai/samplehost-model-defaults-plan` at `/home/operator/source/repos/worktrees/OpenCodeAvalonia-samplehost-model-defaults-plan`.
- Trigger: user manual smoke after `fbb4091` showed a restored transcript footer for `build - openai - gpt-5.5 - low`, while the restarted picker/footer current target showed `OpenAI · GPT-5.5 Pro` with no variant.
- Next action: coordinator review plus broader validation/handoff.

## Goal

Restored exact SampleHost panes should display and continue with their prior committed run target, including model variant, without requiring the user to set a workspace default.

Expected user outcome: run a pane/session with `openai/gpt-5.5` variant `low`, close SampleHost cleanly, restart it, and see the restored pane picker/run-target summary reflect `GPT-5.5 low` when that target remains available.

## Human Decisions

None for the default fix.

Optional future decision only: whether selecting a model/variant without ever running a turn should also persist as pane-local draft state. This plan does not promote that behavior.

## Root Cause

This is not primarily a `run-windows.cmd` or wrong shell-state path issue. A no-argument Windows run captures the caller current directory, launches SampleHost with `--workspace <caller-cwd>`, and still uses the default app-data shell-state path at `%LOCALAPPDATA%/OpenCodeAvalonia/ZellijSampleHost/shell-state.json`.

The observed split comes from two separate state paths:

1. The transcript footer is historical message metadata.
   - `OpenCodeMessageRenderState.CreateTurnFooterText` formats `message.Metadata.Agent` and `message.Metadata.Model`.
   - The screenshot footer can truthfully show `build - openai - gpt-5.5 - low` from restored message metadata.
2. The picker/run-target summary is current session capabilities.
   - `OpenCodeControlViewModel.SyncCapabilities` selects provider, model, and variant from `session.Capabilities.CurrentModel` and `CurrentVariant`.
   - `OpenCodeControl.CurrentRunTarget` is a read-only projection of those same capabilities.
3. Runtime exact-session startup loads provider capabilities before attaching/restoring the existing session transcript.
   - `OpenCodeRuntimeSession` loads capabilities before `AttachSessionAsync` and `RefreshAllAsync` for `ExistingSessionId`.
   - `LoadCapabilitiesAsync` resolves the provider default and stores it in `_preferredModel`.
4. Later transcript refresh can parse the restored message model/variant, but `UpdateCapabilitiesFromMessages` prefers `_preferredModel` before latest message metadata.
   - The automatic provider fallback therefore masks restored message metadata and the picker remains on the provider default, such as `GPT-5.5 Pro` with no variant.
5. SampleHost separately persists exact session id, workspace defaults, and pane defaults, but does not persist a pane/session current run target.
   - `ExportShellState` saves `pane.Control.ActiveSessionId ?? pane.RestoredSessionId`, then `pane.ModelDefault` and `modelDefaultCleared`.
   - It does not save `pane.Control.CurrentRunTarget` as session state.
   - `CreateRuntimeConfiguration` deliberately suppresses pane/workspace default `PreferredModel` and `PreferredAgent` when `RestoredSessionId` exists, which is correct for workspace-default precedence but leaves exact-session run-target restoration dependent on runtime hydration.

## Current Evidence References

- `run-windows.cmd`: no-arg launches pass `--workspace "%CALLER_CWD%"` and do not override shell-state path.
- `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleHostSettings.cs`: default shell state resolves under local app data at `OpenCodeAvalonia/ZellijSampleHost/shell-state.json`.
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`: exact restored sessions pass `ExistingSessionId` and null workspace/pane default preferences.
- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`: shell export saves exact session id plus model-default fields, not a separate current run target.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`: `CurrentRunTarget` is derived from active session capabilities.
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`: picker and run-target summary are synchronized from capabilities.
- `src/OpenCodeAvalonia.Controls/OpenCodeMessageRenderState.cs`: completed-turn footer is rendered from per-message metadata.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`: capabilities load precedes exact-session attach/refresh, provider default is stored in `_preferredModel`, and message metadata loses to `_preferredModel`.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.ProtocolParsing.cs`: message parsing preserves model provider, model id, and variant metadata.

## Default Fix Plan

### 1. Runtime capabilities hydration

Separate explicit preferences from automatic provider fallback.

Recommended default shape:

- Treat configuration `PreferredModel`, `SetModelAsync`, `SetVariantAsync`, and equivalent explicit host/user selection paths as explicit preferences.
- Let `LoadCapabilitiesAsync` project provider defaults into `Capabilities.CurrentModel` for initial display/fallback, but do not mark that automatic fallback as an explicit `_preferredModel`.
- Reconcile restored/live message metadata with this precedence:
  1. explicit preferred model/variant;
  2. latest valid restored/live message model metadata;
  3. current capabilities model;
  4. provider default fallback.
- If restored message metadata no longer maps to an available provider/model/variant, fall back without exposing stale executable IDs.
- Preserve existing fail-closed/default behavior for execution.

Agent handling should follow the same principle where supported: explicit preferred/current agent wins; restored message agent can hydrate display/current target only when it maps to current capabilities.

### 2. SampleHost pane/session run-target state

Persist pane/session current run target separately from workspace defaults.

Recommended default shape:

- Add optional pane-level state such as `CurrentRunTarget` or `SessionRunTarget`, distinct from `ModelDefault` and `ModelDefaultCleared`.
- Persist it from `pane.Control.CurrentRunTarget` when exporting a pane with an exact session id.
- Preserve a previously restored pane/session run target on quick close if the exact session binding is still the exported binding and no new active control target is available yet.
- On exact-session restore, use this pane/session run-target only for that restored exact session. Do not treat it as a workspace default.
- Fresh panes continue to use pane/workspace defaults only.
- Do not backfill session run target from `ModelDefault`; that would re-conflate current-session state with future-pane defaults.
- Drop malformed optional run-target metadata without quarantining otherwise valid shell state.
- Existing shell state without the new optional field must continue to load.

### 3. UX semantics

- Treat the screenshot behavior as a bug.
- Restored bound panes should show/continue the prior run target when it is still available.
- Workspace defaults remain future-fresh-pane policy only.
- Workspace defaults must not override exact restored sessions or relabel historical transcript metadata.
- Per-pane unsent picker changes that never produced a turn remain out of scope unless explicitly promoted.

## Out Of Scope

- Exact OpenCode CLI/global-recent default parity.
- Provider/account/settings UI, credentials, OAuth/account/config mutation, token refresh, account/org policy.
- Product-level workspace-default APIs or making SampleHost a canonical ADE shell.
- Route-backed orphan recovery, archive/reopen, delete/kill/retention lifecycle semantics.
- Manual Windows UI smoke as an agent-run command unless explicitly authorized for that exact launch.
- Persisting draft model picker changes before a session/run target is committed by a turn.

## Acceptance Criteria

- Exact restored session with latest valid restored message metadata `openai/gpt-5.5/low` hydrates capabilities/current target to `gpt-5.5` variant `low` when the provider/model/variant is still available.
- Explicit host/user preferred model still wins over restored message metadata.
- Restored stale/unavailable message metadata falls back safely and is not used as an executable current target.
- SampleHost shell state persists pane/session current run target separately from workspace defaults.
- Quick close after exact restore preserves exact session id and pane/session run target.
- Fresh panes continue to inherit pane/workspace defaults and ignore pane/session run-target state.
- Workspace-default changes do not overwrite an existing exact-session pane run target.
- Existing schema-1 state without the new optional pane/session run-target field loads without quarantine.
- Malformed optional run-target metadata is dropped without discarding valid tabs, panes, layouts, or exact session bindings.

## Validation Strategy

Focused tests:

- Runtime exact-session restore: provider default differs from latest restored message metadata; assert `Capabilities.CurrentModel`, `CurrentVariant`, and next prompt target use restored valid metadata when no explicit preferred model exists.
- Runtime explicit preference precedence: explicit `PreferredModel`/user selection wins over restored message metadata.
- Runtime stale metadata fallback: unavailable provider/model/variant does not become executable current target.
- SampleHost export/import: pane/session current run target is persisted independently from `ModelDefault`.
- SampleHost exact restore: exact recovered pane uses pane/session run target while ignoring workspace defaults.
- SampleHost legacy compatibility: state without the optional run-target field loads.
- SampleHost quick close: restored exact binding and run target survive before a new `ActiveSessionId` appears.
- SampleHost workspace-default mutation: existing exact-session pane target is not overwritten.

Broader validation:

- `dotnet build OpenCodeAvalonia.sln -m:1`.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter <focused-tests> -m:1`.
- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~ZellijSampleHostTests" -m:1`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- `Risk=ControlRichSurface` only if control selector/rendering/binding behavior changes.
- `Risk=RuntimeSidecar` only if implementation adds/changes sidecar route/event/artifact behavior or claims live current-RID route proof.
- `git diff --check` and conflict-marker scan over changed source/docs/test files.

Manual GUI validation remains not run unless explicitly authorized.

## Implementation Record

- Runtime model/agent source tracking now distinguishes explicit host/user preference from automatic startup fallback. `OpenCodeRuntimeConfiguration.PreferredModel`/`PreferredAgent`, `SetModelAsync`, `SetVariantAsync`, and `SetAgentAsync` are explicit when available. Automatic provider/agent fallback populates capabilities but does not mask later valid restored/live message metadata.
- Built-in runtime current-target precedence is explicit preferred model/variant and agent, then latest valid restored/live message metadata, then existing current capabilities, then provider/agent default fallback. Stale unavailable message metadata and stale explicit selections are dropped before executable prompt/command/shell payloads are built.
- Prompt, command, and shell execution now resolve the current executable agent from explicit preference or hydrated current capabilities, matching the `CurrentRunTarget` projection instead of using automatic default state as a hidden preference.
- SampleHost shell state adds optional pane-level `sessionRunTarget` with `{ providerId, modelId, variant?, agent? }`, distinct from workspace/pane `modelDefault` and `modelDefaultCleared`.
- SampleHost exports `sessionRunTarget` from `pane.Control.CurrentRunTarget` when a pane exports an exact session id. If an exact restored pane is quick-closed before the control exposes a new target, export preserves the previously restored `sessionRunTarget` for the same exact binding.
- Exact-session restore applies `sessionRunTarget` only to panes with a restored `ExistingSessionId`; fresh panes ignore it and continue to use pane/workspace defaults. Reset and pane workspace switching clear restored session/run-target state.
- Existing schema-1 state without `sessionRunTarget` remains valid. Malformed optional `sessionRunTarget` metadata is dropped without quarantining otherwise valid shell state.

## Docs To Update When Implemented

- `docs/architecture/current-state.md`: exact restored sessions hydrate observable run target from current route facts and valid restored message/session metadata; SampleHost persists pane/session run-target metadata sample-locally.
- `docs/reference/control-contract.md`: clarify `CurrentRunTarget` semantics if runtime hydration behavior changes the contract surface.
- `samples/OpenCodeAvalonia.ZellijSampleHost/README.md`: describe restored-session run-target persistence separately from workspace defaults.
- `plans/2026-05-25-samplehost-workspace-model-default-ux-plan.md`: cross-reference this follow-up if the implementation changes the already-landed UX plan truth.
- `plans/README.md`: keep this plan discoverable while it is current routing.

## Max-Confidence Review Record

Review lanes: `4` read-only `investigate` lanes on 2026-05-25.

| Lane | Task/session | Scope |
| --- | --- | --- |
| Runtime hydration | `session-id-0792` | Capabilities/current model hydration for exact existing-session restore. |
| SampleHost state | `session-id-0791` | Pane/session current run-target persistence versus workspace defaults. |
| UX/product boundary | `session-id-0790` | User expectation, bug classification, scope, and product/sample boundary. |
| Validation/docs | `session-id-0789` | Focused tests, risk groups, docs, and proof quality. |

Synthesis:

- All lanes agree this is a real bug for exact restored sessions, not simply user misuse of workspace defaults.
- Runtime should stop treating automatic provider fallback as an explicit preference that masks restored message metadata.
- SampleHost should persist pane/session current run-target metadata separately from workspace defaults.
- No human decision is needed for the default fix.
- Manual UI proof is optional/operator-owned unless explicitly authorized.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Live user app-data state inspection | Not run | Avoided reading private app-data/transcript state; source analysis was sufficient to identify root cause. |
| Manual Windows UI smoke | Not run | User provided screenshots; agents are not authorized to launch GUI/app commands for validation. |
| Exact upstream current-session model route | Not needed for this scope | Implementation uses explicit preference, valid restored/live message metadata, current capabilities, and provider defaults; no new upstream route or sidecar artifact claim was added. |

## Done Ledger

| Item | Evidence |
| --- | --- |
| User-reported regression captured | Plan records screenshot behavior: transcript footer shows `gpt-5.5 low`, picker shows provider default after restart. |
| Root-cause lanes completed | Four read-only investigate lanes reviewed runtime hydration, SampleHost state, UX boundary, and validation/docs. |
| Coordinator source cross-check completed | Key code paths in `MainWindow`, `OpenCodeRuntimeSession`, `OpenCodeControl`, settings, and shell-state store were read directly. |
| Plan recorded | This file captures root cause, default fix shape, acceptance criteria, validation strategy, and manual blockers. |
| Runtime hydration implemented | `OpenCodeRuntimeSession` separates explicit preferences from automatic fallback and hydrates current model/agent from valid restored/live message metadata when no explicit preference exists. |
| SampleHost `sessionRunTarget` implemented | `ZellijSampleShellPaneState`, state-store parsing, pane bookkeeping, restore configuration, and export now keep exact-session run target separate from workspace defaults. |
| Docs updated | `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, `samples/OpenCodeAvalonia.ZellijSampleHost/README.md`, this plan, and workspace-default UX plan were updated for the implemented semantics. |
| Focused runtime validation passed | `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~ExactSessionRestoreHydratesCurrentModelFromLatestValidMessageMetadata|FullyQualifiedName~ExplicitPreferredModelWinsOverExactSessionMessageMetadata|FullyQualifiedName~StaleExactSessionMessageMetadataFallsBackToAvailableDefaultTarget|FullyQualifiedName~PreferredLowVariantSurvivesModelReapplicationAndPromptSubmission|FullyQualifiedName~SetVariantAlignsCurrentModelAndPromptSubmission|FullyQualifiedName~UnavailablePreferredModelFallsBackBeforePromptSubmission" -m:1` passed: 6/6. |
| Focused SampleHost validation passed | `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~ShellStatePersistsSessionRunTargetSeparatelyFromWorkspaceDefaults|FullyQualifiedName~ExactSessionRestoreUsesSessionRunTargetAndFreshPanesIgnoreIt|FullyQualifiedName~QuickCloseAfterExactRestorePreservesSessionRunTargetBeforeControlTargetIsAvailable|FullyQualifiedName~MalformedModelDefaultMetadataIsDroppedWithoutQuarantiningValidShellState|FullyQualifiedName~ShellStateWithoutModelDefaultsLoadsWithoutQuarantine|FullyQualifiedName~WorkspaceDefaultMutationDoesNotOverwriteExactSessionRunTarget|FullyQualifiedName~PaneModelDefaultOverridesWorkspaceDefaultForFreshPaneButNotExactSessionRecovery" -m:1` passed: 7/7. |
| Solution build passed | `dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 warnings and 0 errors. |
| Fast suite passed | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 15/15, Runtime 350/350, Controls 233/233, DebugHost 22/22, ZellijSampleHost 119/119, LspBroker 13/13. |
| Diff hygiene passed | `git diff --check` passed with no output; changed-file conflict-marker scan `git diff --name-only | xargs -r rg -n '^(<<<<<<<|>>>>>>>|=======$)'` passed with no output. |
