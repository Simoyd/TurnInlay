# Context Header Refresh Correctness Plan

## Status

- Phase: validation passed; handoff pending
- Last updated: 2026-05-20
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-context-header-refresh-correctness`
- Branch: `ai/context-header-refresh-correctness`
- Next action: commit task-branch handoff.

## Goal

Make the header context readout update the same way the old bottom readout did: keep the visual in the header, but preserve the existing `ContextSizeText` data path and ensure live sessions receive the normalized token diagnostics that drive it.

## Scope

- Compare old bottom context readout behavior to the current header path.
- Keep `ContextSizeTextBlock` in the header and bound to `OpenCodeControlViewModel.ContextSizeText`.
- Fix the source/update path that leaves the header stuck at `--` after real sidecar message updates.
- Add regression tests for the failing live runtime path and keep the existing control regression.

## Out Of Scope

- Restoring bottom composer help text or a bottom context row.
- Inventing a new public context-usage API.
- Parsing raw diagnostics/debug snapshots in the control.
- Summing output/completion tokens into context usage.
- Manual Windows visual smoke unless requested separately.

## Xhigh Review Lanes

- Lane 1 `session-id-0937`: old bottom path/history comparison.
- Lane 2 `session-id-0936`: header binding/view-model notification audit.
- Lane 3 `session-id-0935`: runtime/session data source and live refresh merge audit.

## Synthesized Findings

- The old bottom readout and new header readout both bind to `OpenCodeControlViewModel.ContextSizeText`; the move changed location/prefix, not the VM property.
- The current header layout/DataContext path is not the primary suspect because tests update the header when `Messages` contains token diagnostics.
- Live `message.updated` can apply an `info`-only message into `_liveMessages`, mark it pending, and notify the transcript before a full refresh.
- Full refresh parses `/session/{id}/message` `step-finish.tokens` into normalized `OpenCodeMessage.Diagnostics`, but the live/refreshed merge can preserve the diagnostics-empty live message over the refreshed diagnostics while pending live state remains.
- Fix should preserve refreshed diagnostics/metadata when they carry more complete normalized facts, while still preserving live streaming text/parts where required.

## Implementation Plan

1. Add a runtime regression test that reproduces a live `message.updated` followed by refreshed full message data with `step-finish.tokens`, and asserts the session message keeps the token diagnostics.
2. Update `OpenCodeRuntimeSession` live/refreshed merge so refreshed diagnostics are not lost to diagnostics-empty pending live message state.
3. If needed, add/adjust a control-level test that proves the header updates through a runtime-backed session path rather than only direct fake-session assignment.
4. Update reference docs only if the host-facing contract wording changes; no public contract change is expected.
5. Validate with focused runtime/control tests, build, risk-targeted control tests, and fast suite as time/tooling permits.

## Acceptance Criteria

- Header `ContextSizeTextBlock` remains in the header and bound to `ContextSizeText`.
- A live runtime exchange whose full message has `step-finish.tokens` updates normalized message diagnostics instead of leaving diagnostics empty.
- The control header displays the same unprefixed text format as before, such as `49K (12%)`, when normalized token diagnostics are present.
- Existing streaming-text preservation behavior remains intact.

## Validation Strategy

- `dotnet build OpenCodeAvalonia.sln -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false`
- Focused runtime regression test by fully-qualified name.
- Focused control `ContextHeader` tests.
- `dotnet test OpenCodeAvalonia.sln --no-build --filter "Risk=ControlRichSurface" -m:1 -- RunConfiguration.MaxCpuCount=1`
- `dotnet test OpenCodeAvalonia.sln --no-build --filter "Speed!=Slow" -m:1 -- RunConfiguration.MaxCpuCount=1`
- `git diff --check` and conflict-marker/stale-wording scans.

## Validation Results

- failed then fixed: initial focused runtime regression timed out before refreshed diagnostics were merged into pending live message state.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~FullRefreshPreservesTokenDiagnosticsAfterLiveMessageUpdate" -m:1 -- RunConfiguration.MaxCpuCount=1`
- passed: `dotnet build OpenCodeAvalonia.sln -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false`
- passed: focused runtime merge/streaming preservation tests (`FullRefreshPreservesTokenDiagnosticsAfterLiveMessageUpdate`, `FullRefreshDoesNotReplaceAccumulatedStreamingTextWithStaleSnapshot`, `MessagePartUpdatesDoNotReplaceAccumulatedStreamingTextWithFragments`).
- passed: focused control header tests (`FullyQualifiedName~ContextHeader`).
- passed: `dotnet test OpenCodeAvalonia.sln --no-build --filter "Risk=ControlRichSurface" -m:1 -- RunConfiguration.MaxCpuCount=1`
- passed: `dotnet test OpenCodeAvalonia.sln --no-build --filter "Speed!=Slow" -m:1 -- RunConfiguration.MaxCpuCount=1`
- passed: `git diff --check`.
- passed: conflict-marker scan for Markdown/C# files.

## Done Ledger

- [x] Created WSL task worktree from fetched `origin/dev`.
- [x] Ran 3 requested read-only xhigh investigate lanes.
- [x] Synthesized old-vs-new context update path findings.
- [x] Wrote this plan.
- [x] Implemented runtime diagnostics preservation fix.
- [x] Added regression tests.
- [x] Ran validation.
- [ ] Commit task branch handoff.

## Manual Blocker And Bypass Ledger

- No manual blocker currently.
- Sidecar-inclusive/live Windows visual proof is not required for this source-level runtime/control regression unless later requested; planned validation uses fake-server/runtime tests plus control headless tests.
