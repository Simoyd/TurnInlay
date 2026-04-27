# Seam Deduplication Cleanup Plan

Date: 2026-04-27

## Purpose
Investigate prior OpenCode seam deduplication work and remove redundant compensating layers created around sidecar customization removal without deleting normalized contracts that lack an equal upstream/runtime seam.

## Investigation Dispatch
- Six read-only xhigh investigations covered upstream/fork seams, .NET runtime seams, core contracts, control UI seams, samples/tests, and prior plans/history.
- `upstream/opencode` was not initialized in this worktree, so upstream source comparison relied on parent repo docs, gitlink history, and checked-in OpenCodeAvalonia code.

## Findings
- Staged context is the only concrete fork-only upstream seam identified. No equal native packaged-sidecar seam was proven, so the contract must remain optional and fail closed unless the active artifact supports `/session/{sessionID}/context/stage`.
- Compaction recall has no equal visible transcript marker seam. The optional contract should remain, but direct route calls must fail closed if `/session/{sessionID}/compacted_range` is unavailable.
- Runtime actions, transcript work boundaries, diagnostics, approvals/questions, host bridge, and control presentation layers are not redundant because no equal control-facing seam exists.
- The global `opencode` PATH fallback is redundant ambient runtime variability now that supported packaged sidecars and explicit dev-source fallback are the documented runtime paths.
- Fake-server tests should keep proving client contract routing, but broad catch-all route handlers hide accidental product-route drift.

## Planned Changes
- Remove the global PATH `opencode` fallback from `OpenCodeServerProcess`; retain only supported packaged sidecar launch and explicit repo-local Bun source launch under `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH`.
- Change staged-context capability from hardcoded true to active-runtime proof: successful route use marks the session capability supported, a missing route marks it unsupported, and unsupported calls throw `NotSupportedException` without fabricating fallback behavior.
- Change compaction recall to fail closed on missing route and mark capability supported only after successful recall.
- Tighten fake runtime-action routing so only known runtime action routes are accepted.
- Update docs to reflect artifact-proven optional route seams rather than source-gitlink claims.

## Non-Goals
- Do not remove staged-context, compaction recall, transcript work-boundary, runtime-action, approval/question, diagnostics, host bridge, sample host, or control presentation contracts.
- Do not replace hidden context staging with composer draft text.
- Do not reintroduce fake compaction or fabricated transcript facts.
- Do not initialize or edit `upstream/opencode` in this cleanup.

## Validation
- Targeted runtime tests for staged context, compaction recall, lifecycle capability gating, and runtime action routing.
- Fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- Build: `dotnet build OpenCodeAvalonia.sln`.

## Validation Results
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeRuntimeSessionTests"` passed.
- `dotnet build OpenCodeAvalonia.sln` passed.
- First parallel build/fast-test attempt hit an MSBuild file-lock on `OpenCodeAvalonia.Controls.dll` because build and test were running concurrently from the same worktree; the build passed and runtime/core tests passed before the lock.
- Serial rerun of `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed.
