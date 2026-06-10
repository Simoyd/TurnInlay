# Zellij SampleHost Pane Title Precedence Plan

## Scope

Implement sample-local pane title precedence for `samples/OpenCodeAvalonia.ZellijSampleHost`:

- explicit parsed Zellij layout pane names pin `OpenCodeControl.HeaderTitle` to the exact trimmed layout name;
- panes without an explicit parsed layout name leave `HeaderTitle` unset so OpenCode session titles drive the control header;
- fallback/internal pane labels remain available for identity, status, and placeholders without producing duplicate titles such as `Pane 5 - Pane 5`;
- explicitness is carried from parsed layout node name metadata, not inferred from title string equality.

Out of scope: broad UI redesign, new chrome/icons/rows, product contract changes, upstream/opencode changes, push/merge/cleanup.

## UI Affordance Precedent Brief

User-provided brief accepted for this implementation lane:

- External precedent supports explicit host-set titles overriding dynamic session/process titles; otherwise dynamic session title wins.
- Local contract: `HeaderTitle` is fixed toolbar override and is passed to built-in session creation, so it should only be set for intentional layout names.
- Recommended behavior: explicit layout name => exact trimmed layout name in `HeaderTitle`; no explicit layout name => `HeaderTitle = null`; fallback labels are internal/status/placeholder only; do not infer explicitness by string equality; no new chrome/row/icon.

## Implementation Notes

- Preserve `ZellijPaneAssignment.DisplayTitle` for internal/placeholder identity text.
- Add a separate explicit-title field to `ZellijPaneAssignment` so header override logic can distinguish parsed layout names from fallback pane labels.
- Route all `OpenCodeControl.HeaderTitle` assignments in the sample through explicit-title-or-null helpers; placeholder text can continue to use fallback display labels.

## Flat Done Ledger

- [x] Read `AGENTS.md`, `plans/README.md`, and `docs/playbooks/test-selection.md`.
- [x] Loaded `worktree-flow`, `ui-precedent`, and `avalonia` skills and Avalonia expert rules.
- [x] Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-pane-title-precedence` on branch `ai/pane-title-precedence` from fetched `origin/dev`.
- [x] Preserve explicit layout pane-name metadata through arrangement.
- [x] Change Zellij SampleHost `HeaderTitle` assignment paths to explicit-title-or-null.
- [x] Add/update targeted tests for explicit layout names, no-explicit dynamic-title fallback, and duplicate fallback prevention.
- [x] Run focused validation and fast-suite validation as appropriate.
- [x] Review diff/status before local task-branch commit.

## Manual Blocker And Bypass Ledger

- Manual UI validation: not authorized for this task; no app/UI launch will be run. Automated tests will cover title precedence. Bypass: none claimed.
- Runtime/provider credentials: not needed; this is sample-local title routing with fake/stubbed sample-host tests.
- Product contract changes: none planned.
- Upstream/opencode changes: out of scope.

## Validation Plan

- Run focused Zellij SampleHost tests affected by layout/header behavior.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` before local task-branch commit unless blocked.

## Validation Evidence

- passed: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~ZellijLayoutEngineTests|FullyQualifiedName~PaneHeaderTitleUsesOnlyExplicitLayoutPaneNames|FullyQualifiedName~DefaultSeededStartupUsesConfiguredLayoutAndNoHostChrome|FullyQualifiedName~ConfigurePaneForStartRequiresExistingWorkspaceAndKeepsEndpointNull" -m:1`.
- passed: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~PaneHeaderTitleUsesOnlyExplicitLayoutPaneNames|FullyQualifiedName~SubagentSlotMetadataUpdatesWhenKnownChildSessionReferenceChanges" -m:1`.
- failed then passed on exact rerun: first `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` failed in unrelated runtime test `OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionSharedSidecarTests.SharedManagedSessionsAutosaveIndependentlyUnderOneStorageRoot`; exact rerun passed.
- passed: final `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
