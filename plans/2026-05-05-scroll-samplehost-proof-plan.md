# Scroll And SampleHost Proof Plan

Date: 2026-05-05

## Scope

Implement the next two promoted RC proof-enabler slices:

- layout-aware transcript bottom-follow fix/proof
- early no-workaround Zellij-parity SampleHost shell proof

This plan follows the optimized order in `plans/2026-05-03-rc-prioritization-plan.md`: scroll first, then SampleHost. The SampleHost slice is intentionally an early host-owned shell/layout proof and must not claim later WU7/WU8/WU9/WU10/WU11 behaviors.

## Guardrails

- Work happens only in task worktree `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-scroll-samplehost` on branch `ai/scroll-samplehost`.
- Preserve the one-control `samples/OpenCodeAvalonia.DebugHost`.
- Do not create `samples/OpenCodeAvalonia.SampleOrchestration` or an equivalent sample orchestration layer.
- SampleHost shell/layout/tabs/panes belong under `samples/`; reusable runtime/control gaps belong under `src/` or must fail closed.
- Do not add sample-only sidecar pools, fake provider/account rows, fake catalog/session rows, provider/account UI, runtime recovery claims, pane off kill/archive semantics, host tool mediation, or final live-validation claims.
- Provider setup may remain manual/CLI-owned for the early SampleHost proof.

## Dispatch Ledger

| Lane | Task id | Type | Scope | Status | Result used |
| --- | --- | --- | --- | --- | --- |
| Scroll xhigh plan | `session-id-1131` | Read-only investigate | Diagnose/plan layout-aware bottom-follow fix and tests | Complete | Recommended event-driven extent/viewport/layout tracking and targeted `Risk=TranscriptScroll` tests. |
| Scroll general implementation | `session-id-1130` | General write | Implement scroll geometry tracking and targeted tests | Complete | Added geometry tracking and two threshold tests; exact tests and `Risk=TranscriptScroll` reported passing. |
| SampleHost xhigh plan | `session-id-1129` | Read-only investigate | Plan early no-workaround Zellij sample host proof | Complete | Recommended `samples/OpenCodeAvalonia.ZellijSampleHost` and `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` with host-owned layout/parser/engine scope. |
| SampleHost xhigh hardening review | `session-id-1127` | Read-only review | Identify focused SampleHost hardening gaps after initial implementation | Complete | Routed async handler guarding, workspace config lifecycle honesty, overflow layout selection, and focused tests. |
| SampleHost general implementation | `session-id-1128` | General write | Implement first-pass Zellij sample host app/tests | Complete | Added non-packable sample app, parser/engine, shell composition, tests, and solution entries. |
| SampleHost general hardening | `session-id-1126` | General write | Harden Start/Reset, workspace lifecycle, overflow layout selection, and tests | Complete | Added guarded operations, pending workspace behavior, improved layout selection, and focused tests. |
| Final gap review | `session-id-1125` | Read-only review | Final completion-gap review | No result | Tool returned an empty result; coordinator completed direct review instead. |
| Scroll proof correction | `session-id-1124` | General write follow-up | Correct compaction threshold scroll proof so live summary tail growth is exercised | Complete | Committed in prior task-branch commit `0f0d6bfa1f9c61653d4ba2b9ed3dfe87bd0fa3a9`: updated the targeted fixture to use an incomplete running compaction with `msg-summary` as the tail and validated exact plus `Risk=TranscriptScroll` tests. |
| SampleHost/script xhigh plan | `session-id-1123` | Read-only investigate | Plan remaining SampleHost and run-script fixes | Complete | Routed the top-level `run.bat`/`debug.bat` split, SampleHost dev-sidecar build target, test opt-out, close-time pane shutdown, pending-operation button re-render fix, focused tests, and docs updates without promoting later parity claims. |
| SampleHost/script implementation follow-up | `session-id-1122` | General write follow-up | Implement remaining SampleHost/run-script fixes | Complete | Committed in prior task-branch commit `0f0d6bfa1f9c61653d4ba2b9ed3dfe87bd0fa3a9`: added scripts, SampleHost MSBuild sidecar target, test opt-out, window-close shutdown seam, button-state fix, focused tests, docs/plan updates, and validation. |
| SampleHost focused xhigh plan | `session-id-1121` | Read-only investigate | Plan current-scope SampleHost async button and shutdown aggregation fixes | Complete | Routed removal of clicked-button async references, shutdown failure aggregation, real-click button tests, and close/shutdown aggregation proof without promoting future-only items. |

## Scroll Implementation Plan

- Track transcript scroll geometry (`Extent.Height`, `Viewport.Height`, and bottom offset) when layout or scroll state changes.
- While `_transcriptBottomLocked` is true and operator scroll/detail interaction is not active, queue a bottom-follow correction after layout settles when geometry changes or content crosses from no-scrollbar to scrollable.
- Preserve off-bottom anchor restore and detail-inspection pause behavior.
- Prefer event-driven correction over more fixed retry passes or compaction-specific special cases.
- Add targeted slow `Risk=TranscriptScroll` coverage for tail growth across the scrollbar threshold and live compaction-summary tail growth across the same threshold.

## Early SampleHost Plan Seed

- Implement the early sample under `samples/OpenCodeAvalonia.ZellijSampleHost` with tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`.
- Keep the app non-packable and separate from `samples/OpenCodeAvalonia.DebugHost`.
- Add sample-local layout model/parser/engine for the accepted `swap_tiled_layout` subset: `layout`, `swap_tiled_layout name`, constrained inner `tab`, nested `pane`, `split_direction`, percent `size`, `children`, and tolerant unsupported diagnostics.
- Add a host-owned shell with ordinary sample tabs, per-tab workspace path, pane-level workspace override display/configuration, deterministic pane assignment, layout cycling, overflow-hidden pane list, and real `OpenCodeControl` instances in pane slots.
- Start/reset controls through explicit pane actions, using `OpenCodeRuntimeConfiguration.WorkspacePath` and `ServerEndpoint == null`; rely on the reusable runtime shared sidecar path rather than a sample-owned sidecar manager.
- Label deferred behavior in the UI/docs: no pane off kill/archive, no provider/account UI, no persistence/recovery proof, no host tool mediation, no embedded editor/browser/viewer/terminal, and no final WU11 live-validation claim.
- If implementation exposes a reusable runtime/control gap, fix it under `src/` or fail closed and report the blocker instead of adding sample-only runtime workarounds.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create task worktree | Complete | Script created `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-scroll-samplehost` on `ai/scroll-samplehost` from `origin/dev`. |
| Xhigh scroll plan | Complete | Read-only lane `session-id-1131`. |
| Active plan and blocker ledger | Complete | This plan records scope, dispatch, clear ledger, and validation evidence. |
| Implement scroll fix/proof | Complete | Geometry tracking implemented in `OpenCodeControl` and targeted threshold tests added under `Risk=TranscriptScroll`. |
| Correct live compaction summary scroll proof | Complete | Prior task-branch commit `0f0d6bfa1f9c61653d4ba2b9ed3dfe87bd0fa3a9` captured `TranscriptAutoFollowsCompactionSummaryTailGrowthFromNoScrollbarToScrollable` asserting the projected compaction row and `msg-summary` summary tail before growing that tail with `FakeSession.UpdateTailText`. |
| Plan and implement early SampleHost proof | Complete | `samples/OpenCodeAvalonia.ZellijSampleHost` and `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` implement the early host-owned shell proof. |
| Update current docs/routing | Complete | Updated `AGENTS.md`, `README.md`, docs index, current-state, product-boundary note, repo map, debug/sample split decision, and plan index. |
| Validate | Complete | Final coordinator validation passed for `Risk=TranscriptScroll`, `Speed!=Slow`, and full solution build. |
| Initial commit handoff | Complete | Local task branch commit `ff791a2078a0ea01c99a2850d508e4f958c9452c` captured the initial scroll and SampleHost proof before this follow-up correction pass. |
| Implement SampleHost/run-script follow-up | Complete | Prior task-branch commit `0f0d6bfa1f9c61653d4ba2b9ed3dfe87bd0fa3a9` captured `run.bat` opening ZellijSampleHost, `debug.bat` preserving the DebugHost diagnostics command, SampleHost Debug sidecar copy, test opt-out, close shutdown, and initial operation-button re-render proof. |
| Validate SampleHost/run-script follow-up | Complete | Focused SampleHost tests/build passed with sidecar opt-out; target-enabled SampleHost Debug build passed and refreshed the app-local dev sidecar. |
| Follow-up commit handoff | Complete | Prior task-branch commit `0f0d6bfa1f9c61653d4ba2b9ed3dfe87bd0fa3a9` captured the follow-up task state before the focused SampleHost async-button/shutdown aggregation lane. |
| Implement focused SampleHost async-button and shutdown aggregation fixes | Complete | This lane updated `MainWindow.cs`, `ZellijSampleHostTests.cs`, and this plan; coordinator final validation passed and the follow-up task-branch commit captures this state. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan

- Target exact new/changed scroll tests first.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` with a slow-test timeout per `docs/playbooks/test-selection.md`.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` after fixes.
- Run `dotnet build OpenCodeAvalonia.sln` after SampleHost project changes.
- Add or run focused SampleHost tests/build checks based on the actual project shape.
- For SampleHost/run-script follow-up, run the focused SampleHost test project and SampleHost build with `-p:OpenCodeAvaloniaEnsureDevSidecar=false`, then run a target-enabled Debug build if the local custom sidecar toolchain/artifact is available.

## Validation Evidence

- User-accepted manual SampleHost screenshot smoke on 2026-05-07: `Workspace A` used `C:\Users\operator\source\repos\chat` and `Workspace B` used `C:\Users\operator\source\repos\chat2`; each visible pane displayed the matching effective workspace path, started through the real built-in `ServerEndpoint == null` path, produced assistant responses, and showed distinct observed conversation state (`bob` vs `ted`). This validates scoped tab-level workspace selection/effective-path/live-pane smoke only; it does not validate provider/account parity, broad runtime isolation internals, WU11, release packaging, CI, or multi-RID claims. Detailed acceptance and exclusions are recorded in `plans/2026-05-07-provider-boundary-samplehost-evidence-plan.md`.
- `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj"` passed: 9 passed, 0 failed, 0 skipped.
- `dotnet build "samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj"` passed: 0 warnings, 0 errors.
- `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~TranscriptAutoFollowsTailGrowthFromNoScrollbarToScrollable|FullyQualifiedName~TranscriptAutoFollowsCompactionSummaryTailGrowthFromNoScrollbarToScrollable"` passed in the scroll implementation lane: 2 passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` passed in the scroll implementation lane: 15 passed.
- Final coordinator `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` passed: 15 passed, 0 failed.
- Final coordinator `dotnet build OpenCodeAvalonia.sln` passed: 0 warnings, 0 errors.
- Final coordinator `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: 431 passed, 0 failed, 0 skipped.
- Scroll proof correction lane `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptAutoFollowsCompactionSummaryTailGrowthFromNoScrollbarToScrollable"` passed: 1 passed, 0 failed, 0 skipped.
- Scroll proof correction lane `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` passed: 15 passed, 0 failed, 0 skipped.
- SampleHost/run-script follow-up first parallel `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false` attempt failed with `CS2012` because the simultaneous SampleHost build held `OpenCodeAvalonia.ZellijSampleHost.dll`; this was a validation-command scheduling issue, not a code failure.
- SampleHost/run-script follow-up `dotnet build "samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed: 0 warnings, 0 errors.
- SampleHost/run-script follow-up rerun `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed: 12 passed, 0 failed, 0 skipped.
- SampleHost/run-script follow-up target-enabled `dotnet build "samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj"` passed: 0 warnings, 0 errors; the ensure target reported the cached `win-x64` dev sidecar current and refreshed `samples/OpenCodeAvalonia.ZellijSampleHost/bin/Debug/net8.0/runtimes/win-x64/native/opencode.exe`.
- SampleHost/run-script follow-up `git diff --check` passed with normal LF-to-CRLF warnings only, including the pre-existing unstaged scroll-test file.
- SampleHost/run-script follow-up anchored conflict-marker check over edited SampleHost/script/docs/plan files returned no matches.
- Coordinator exact corrected compaction scroll rerun `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~TranscriptAutoFollowsCompactionSummaryTailGrowthFromNoScrollbarToScrollable"` passed: 1 passed, 0 failed, 0 skipped.
- Coordinator `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` passed: 15 passed, 0 failed, 0 skipped.
- Coordinator `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed: 12 passed, 0 failed, 0 skipped.
- Coordinator `dotnet build "samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed: 0 warnings, 0 errors.
- Coordinator target-enabled `dotnet build "samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj"` passed: 0 warnings, 0 errors; the ensure target reported the cached `win-x64` dev sidecar current and the app-local Zellij sidecar current.
- Coordinator `dotnet build OpenCodeAvalonia.sln` passed: 0 warnings, 0 errors; DebugHost and ZellijSampleHost both reported app-local current-RID dev sidecars current.
- Coordinator first `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` attempt failed in aggregate on `OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.ImportedSnapshotMessagesParticipateInRuntimeActionVisibilityAndUndoTargeting`; exact rerun passed and the runtime investigation lane found no safe code patch.
- Coordinator final `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` rerun passed: 433 passed, 0 failed, 0 skipped.
- Focused SampleHost async-button/shutdown aggregation lane `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~ClickedStartAndResetUpdateCurrentlyRenderedButtonsAfterMidOperationRender|FullyQualifiedName~ShutdownStartedPanesAggregatesFailuresAndContinuesToLaterPendingHiddenPanes" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed: 2 passed, 0 failed, 0 skipped.
- Focused SampleHost async-button/shutdown aggregation lane `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed: 13 passed, 0 failed, 0 skipped.
- Focused SampleHost async-button/shutdown aggregation lane `dotnet build "samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed: 0 warnings, 0 errors.
- Coordinator focused SampleHost async-button/shutdown aggregation rerun `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~ClickedStartAndResetUpdateCurrentlyRenderedButtonsAfterMidOperationRender|FullyQualifiedName~ShutdownStartedPanesAggregatesFailuresAndContinuesToLaterPendingHiddenPanes" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed: 2 passed, 0 failed, 0 skipped.
- Coordinator `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed: 13 passed, 0 failed, 0 skipped.
- Coordinator `dotnet build "samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed: 0 warnings, 0 errors.
- Coordinator `dotnet build OpenCodeAvalonia.sln` passed: 0 warnings, 0 errors; DebugHost and ZellijSampleHost both reported app-local current-RID dev sidecars current.
- Coordinator `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: 434 passed, 0 failed, 0 skipped.
