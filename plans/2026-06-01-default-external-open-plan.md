# 2026-06-01 Default External Open Plan

## Scope

Implement control-owned default OS opening for accepted external targets when no `HostBridge` or `ExternalOpenRequested` event subscriber is wired. Preserve existing safe-link filtering and host override behavior.

## Done Ledger

- [x] Inspect current external-open control path, event args, contracts, and tests.
- [x] Remove the unnecessary `Handled` event-args API and use subscriber presence as host ownership.
- [x] Add an internal, testable default OS-open path for accepted requests without broad host abstractions.
- [x] Add a final default-opener safety guard for known accepted control surfaces plus exact `http`/`https`, `file`, Windows drive, and non-absolute relative/path-like targets only.
- [x] Prove default OS open, host bridge no-double-open, event-subscriber suppression, and unsafe-scheme rejection with focused tests.
- [x] Update public contract and current-state docs.
- [x] Run required validation and record exact results.
- [x] Fix post-review stale transcript projection wording so accepted external targets are host-observable/host-overridable and default to OS opening only when no `HostBridge` or `ExternalOpenRequested` subscriber is wired.

## Validation Ledger

- failed: first `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ExternalOpen|FullyQualifiedName~MarkdownMessageActionsRaiseExternalOpenRequests|FullyQualifiedName~FileAndToolExternalOpenRequestsCarrySourceContext"` compile attempt hit `CS0136` local `uri` name collision in the new default-open guard; fixed by renaming scoped URI locals.
- passed: final rerun `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ExternalOpen|FullyQualifiedName~MarkdownMessageActionsRaiseExternalOpenRequests|FullyQualifiedName~FileAndToolExternalOpenRequestsCarrySourceContext"` passed 23 tests.
- failed: first `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` run passed all non-Runtime projects but failed unrelated Runtime test `OpenCodeRuntimeSessionTests.ShareAndUnshareSessionInfoRefreshRecomputesRuntimeActionOptions` with `Assert.Equal() Failure Expected: 1 Actual: 2`.
- passed: exact rerun `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.ShareAndUnshareSessionInfoRefreshRecomputesRuntimeActionOptions"` passed 1 test.
- failed: later `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` run after guard tightening passed all non-SampleHost projects but failed unrelated headless SampleHost test `ZellijSampleHostTests.PaneStartAndResetHandlersSurfaceFailuresAndClearOperationGuard` with `InvalidOperationException: The calling thread cannot access this object because a different thread owns it`.
- passed: exact rerun `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.ZellijSampleHost.Tests.ZellijSampleHostTests.PaneStartAndResetHandlersSurfaceFailuresAndClearOperationGuard"` passed 1 test.
- passed: final rerun `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed fast suite projects: Core 16, LspBroker 13, Controls 312, ZellijSampleHost 164, Runtime 399, DebugHost 25.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` passed 13 matching Controls tests; other projects reported no matching tests.
- passed: `git diff --check` produced no output.
- passed: `git grep -n -E "^(<<<<<<<|=======$|>>>>>>>)" -- "*.cs" "*.md" "*.axaml" "*.csproj" "*.sln"` produced no output.
- passed: post-review docs-only `git diff --check` produced no output.
- passed: post-review docs-only `rg "^(<<<<<<<|=======|>>>>>>>)" "AGENTS.md" "README.md" "docs" "plans" "samples" -g "*.md"` produced no output.
- passed: post-review targeted stale-wording scan `rg "remain host-routed|host-routed" "docs/reference/transcript-projection.md" "docs/reference/control-contract.md"` produced no output.

## Manual Blocker And Bypass Ledger

- None. GUI/manual sample-host launch is out of scope and was not agent-run for this task.
