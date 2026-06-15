# Streaming Markdown Single-Flight Renderer Plan

Date: 2026-06-15

## Scope

Implement the agreed Controls-layer performance fix for live streaming Markdown: one background Markdown parse per message/render key at a time, coalescing newer streaming text while a parse is running, applying completed intermediate renders on the UI thread when they advance the visible bubble, and keeping completed/non-streaming messages synchronously deterministic.

Out of scope: transcript UX redesign, host-facing API churn unless required, runtime sidecar protocol changes, sample orchestration, GUI app launches, push/merge closeout.

## Done Ledger

- [x] Read `AGENTS.md`, `plans/README.md`, and `docs/playbooks/test-selection.md`; loaded `worktree-flow` and Avalonia threading guidance.
- [x] Created exclusive WSL task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-streaming-md-singleflight` on branch `ai/streaming-md-singleflight` from fetched `origin/dev`.
- [x] Inspect current Controls Markdown render seam and transcript projection/update path.
- [x] Add internal single-flight/coalescing background Markdown renderer for streaming message text.
- [x] Keep Avalonia-bound object creation/mutation, collections, and property notifications on the UI thread.
- [x] Preserve deterministic synchronous rendering for completed/non-streaming messages.
- [x] Add/update focused tests for single-flight, coalescing/stale handling, and visible intermediate advancement where feasible.
- [x] Run targeted and repo-required validation; record exact results.
- [x] Review diff/status and commit because the repo workflow requires local task-branch commit as durable handoff.
- [x] Address commit `5992449` review findings: queued follow-up assistant eligibility, latest-pending continuation, streaming/non-streaming render cache separation, Clear same-key stale discard, and bounded coordinator slot trimming.
- [x] Address Windows `run-windows.cmd` managed WSL sidecar build failure caused by transient GitHub package fetch errors during the WSL Bun build by adding bounded retry coverage in SidecarEnsure.

## Manual Blocker And Bypass Ledger

- Manual UI validation: not authorized for this implementation lane; no GUI app launches will be run. Automated controls tests are the planned proof.
- Runtime sidecar/provider credentials: not required; scope is Controls Markdown rendering only.
- Public API decision: no planned host-facing public API changes.
- Manual Windows GUI launch: operator ran `run-windows.cmd` and hit a build-time GitHub 504 before app launch; agent will validate the SidecarEnsure build retry path without launching the GUI.

## Validation Plan

- Focused Controls Markdown/transcript tests covering the new scheduler/coordinator.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~<focused tests>" -m:1` during iteration.
- Final normal-work validation: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` plus matching `Risk=TranscriptRendering` slow group or exact at-risk tests as required by `docs/playbooks/test-selection.md`.

## Validation Results

- passed — `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~OpenCodeStreamingMarkdownRenderCoordinatorTests" -m:1` (3 passed).
- passed — `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering" -m:1` (85 matching Controls tests passed; other projects reported no matching tests).
- passed — `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` (all fast tests passed: Core 16, Runtime 590, Controls 434, DebugHost 82, ZellijSampleHost 305, LspBroker 13).
- passed — `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~OpenCodeStreamingMarkdownRenderCoordinatorTests|FullyQualifiedName~ResolveStreamingMarkdownMessageIdKeepsUnfinishedAssistantBehindQueuedUserAndSupplementRows" -m:1` (7 passed; focused review-fix coverage).
- passed — `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering" -m:1` (89 matching Controls tests passed; other projects reported no matching tests).
- failed, then exact rerun passed — first `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` after review fixes had one Runtime timeout in `OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.SubmittedPromptProvisionalAliasClearsWhenStartingNewConversation`; exact rerun `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.SubmittedPromptProvisionalAliasClearsWhenStartingNewConversation" -m:1` passed (1 passed).
- passed — rerun `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` (Core 16, Runtime 590, Controls 438, DebugHost 82, ZellijSampleHost 305, LspBroker 13).
- passed — `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~ManagedWslPackageOnlyRetriesTransientGithubBuildFailure|FullyQualifiedName~ManagedWslPackageOnlyFailsAfterTransientGithubBuildRetryBudget" -m:1` (2 passed; focused transient GitHub retry coverage).
- passed — `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsureManagedWslPackageTests" -m:1` (49 passed; managed WSL sidecar packaging coverage).
- failed/timed out, then exact rerun passed — first `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` after the SidecarEnsure retry fix failed one Runtime test (`OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionSharedSidecarTests.GlobalEventFanoutUsesAuthoritativeSessionIdFallbackForSameSessionDirectoryMismatch`) and then the shell command timed out while continuing later projects; exact rerun of the failed test passed (1 passed).
- passed — rerun `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` with extended timeout (Core 16, Runtime 592, Controls 439, DebugHost 82, ZellijSampleHost 305, LspBroker 13).
