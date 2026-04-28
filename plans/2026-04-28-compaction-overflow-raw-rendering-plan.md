# Compaction Overflow Raw Rendering Plan

Date: 2026-04-28

## Status
- Status: implemented and validated.
- Branch: `ai/compact-ui-deep-dive`.
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-compact-ui-deep-dive`.
- Deliverable: diagnose and correct the overflow compaction transcript shape that renders raw `User`/`Assistant` groups around `Compacted - context overflow` instead of the deterministic compact disclosure UI.

## User-Visible Symptom
- After a prompt, the transcript can show a raw `User` group with italic `Compacted - context overflow`, followed by an empty `Assistant` group.
- That is not the intended polished compaction UI. The intended route-backed shape is a compact expandable `Compacted - <summary preview>` row, optional compact `Working` rows, and final assistant output when deterministic facts are available.

## Investigation Findings
- The Avalonia control is failing closed by design. `ProjectMessagesForWorkBoundaries` only hides compaction implementation messages when `SupportsAuthoritativeWorkBoundaries` is true and the work boundary carries internally consistent `OpenCodeTranscriptCompactionCollapse` facts.
- Raw marker rendering comes from the normal compaction part path, not from a broken XAML compaction-summary template.
- The upstream overflow replay path writes replay user text parts with `metadata.compaction_replay: true` and `metadata.compaction_replay_source_message_id`, but does not mark those text parts as `synthetic`.
- The upstream `/session/{sessionID}/turns` route currently excludes replay prompts from user-turn boundaries and collects `replayPromptMessageIDs` only when the replay text part has both `synthetic` and `metadata.compaction_replay`.
- Because the replay prompt is not `synthetic`, the route can treat it as a new real prompt boundary and/or fail the overflow compaction object with no replay ids. The runtime then has no complete compaction-collapse facts, and the control preserves raw transcript content.

## Source Vs Artifact Matrix
- Upstream source commit/base: `22e515ae8b2b64d766ae2fd198aa0b68eb50c71b` on top of parent-recorded prior `upstream/opencode` commit `6946c54e5d8160ecc16620770cd7dfbfd57590b6`.
- Upstream publication: pushed to `Simoyd/opencode` branch `avalonia/2026-04-28-compact-overflow-replay-boundary` for gitlink fetchability.
- Parent gitlink: updated in parent task commit `e4b9956a0cfec90fa6224fbe132332c06602be0d` and will be included in the final task-branch head.
- Resolver/artifact path: Debug sample-host sidecar built by `scripts/ensure-opencode-dev-sidecar.ps1` from the parent gitlink into ignored task-worktree `artifacts/opencode-sidecars/dev/` and app-local `samples/OpenCodeAvalonia.SampleHost/bin/.../runtimes/<rid>/native`.
- Runtime cache key: dev sidecar identity hash includes the parent gitlink and upstream commit, so changing the submodule commit forces a rebuild/copy for the task worktree.
- Capability behavior: sidecars without a valid `/turns` route or consistent facts remain fail-closed and render raw transcript content.
- Live-sidecar validation result: `dotnet build OpenCodeAvalonia.sln` rebuilt and copied a current-RID `1.14.24-avalonia.dev` sidecar from the corrected gitlink, and `CustomSidecarArtifactExposesAuthoritativeTurnBoundaries` passed with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` pointed at that task-worktree artifact root.

## Validation Result
- `bun install --frozen-lockfile --ignore-scripts` passed in `upstream/opencode` to make upstream package tests runnable.
- `bun test test/server/session-messages.test.ts -t "keeps overflow replay prompts inside compaction turn facts"` passed.
- `bun test test/server/session-messages.test.ts` passed: 10 tests.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~Compaction"` passed: 3 tests.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Compaction"` passed: 6 tests.
- `dotnet build OpenCodeAvalonia.sln` first rebuilt the corrected dev sidecar but failed on a transient Microsoft Defender file lock for `OpenCodeAvalonia.SampleHost.dll`; immediate rerun passed with 0 warnings and 0 errors.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~RetryMessageClickRoutesFailuresThroughErrorRaised"` passed after the first fast-suite run hit an Avalonia dispatcher race in that exact test.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~CustomSidecarArtifactExposesAuthoritativeTurnBoundaries"` passed against the corrected current-RID dev sidecar artifact.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` rerun passed: Core 10, Runtime 84, Controls 129, SampleHost 11.

## Done Ledger
- [x] Confirm control-side raw rendering is a fail-closed consequence, not the primary visual bug.
- [x] Correct upstream `/turns` replay classification without copying upstream TUI/app shell UI.
- [x] Add focused runtime/control tests for overflow replay compaction facts and projection.
- [x] Update durable docs if current truth changes.
- [x] Validate targeted tests and sidecar artifact path where feasible.
- [x] Commit upstream submodule change, publish the task-scoped upstream branch if required for gitlink reachability, then commit the parent gitlink/docs/tests on the task branch.

## Acceptance Criteria
- Overflow replay prompts marked with `metadata.compaction_replay` are treated as compaction implementation prompts by `/turns` even if they are not synthetic provider input.
- Valid overflow compaction facts reach `OpenCodeRuntimeSession.WorkBoundaries` with non-empty `ReplayPromptMessageIds`.
- The control projects a valid overflow compaction boundary into a synthetic `oca-compacted:*` row instead of raw `Compacted - context overflow` transcript groups.
- Incomplete or unsupported facts still preserve raw transcript visibility.
