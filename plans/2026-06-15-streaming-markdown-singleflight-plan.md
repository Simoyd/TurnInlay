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

## Manual Blocker And Bypass Ledger

- Manual UI validation: not authorized for this implementation lane; no GUI app launches will be run. Automated controls tests are the planned proof.
- Runtime sidecar/provider credentials: not required; scope is Controls Markdown rendering only.
- Public API decision: no planned host-facing public API changes.

## Validation Plan

- Focused Controls Markdown/transcript tests covering the new scheduler/coordinator.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~<focused tests>" -m:1` during iteration.
- Final normal-work validation: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` plus matching `Risk=TranscriptRendering` slow group or exact at-risk tests as required by `docs/playbooks/test-selection.md`.

## Validation Results

- passed — `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~OpenCodeStreamingMarkdownRenderCoordinatorTests" -m:1` (3 passed).
- passed — `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering" -m:1` (85 matching Controls tests passed; other projects reported no matching tests).
- passed — `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` (all fast tests passed: Core 16, Runtime 590, Controls 434, DebugHost 82, ZellijSampleHost 305, LspBroker 13).
