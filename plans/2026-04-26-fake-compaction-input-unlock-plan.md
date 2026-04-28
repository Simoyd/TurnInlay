# Fake Compaction Input Unlock Plan

Date: 2026-04-26

## Supersession Note
This is a historical sample fixture record. The current sample/debug context path must not use fake compaction fixtures, fake provider continuation, or fabricated compaction facts. Runtime-backed work-span and compaction collapse now depend on authoritative custom-sidecar `/turns` facts or fail closed to raw transcript visibility. See `docs/reference/control-contract.md` and `plans/2026-04-28-route-first-turn-boundary-seam-plan.md`.

## Status
- Status: implemented locally on `ai/fake-compaction-input`.
- Owner: current OpenCodeAvalonia task thread.
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-fake-compaction-input`.
- Deliverable: keep the sample-host fake compaction fixture useful after loading by preserving composer input and accepting local no-provider follow-up prompts.

## User Issue
- Loading fake compaction made the transcript show the fixture, but the composer became unusable because the sample host set `OpenCodeControl.AllowUserInput` to `false` and the fixture reported itself as read-only.
- Expected behavior is that the operator can type after loading the fake compaction fixture, while the fixture still avoids sending fake context or follow-up prompts to OpenCode or a provider.

## Implementation Result
- `SampleCompactionDebugSession` now implements `IOpenCodePromptSubmissionSession` and accepts follow-up prompt submissions locally.
- Follow-up prompts append a user message plus a deterministic sample assistant acknowledgement, preserve the fake `tokens.total` diagnostics, and keep the session `Ready`.
- The sample host now loads the fake compaction fixture with `AllowUserInput = true` and updates visible/debug copy to clarify that follow-up prompts are local fixture prompts, not provider calls.
- `docs/architecture/current-state.md` now records that the fake fixture is local-interactive rather than read-only.

## Validation Target
- `dotnet test tests/OpenCodeAvalonia.SampleHost.Tests/OpenCodeAvalonia.SampleHost.Tests.csproj --filter "SampleHostLoadsFakeCompactionFixtureWithoutRuntimeStartup"`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`

## Validation Result
- `dotnet test tests/OpenCodeAvalonia.SampleHost.Tests/OpenCodeAvalonia.SampleHost.Tests.csproj --filter "SampleHostLoadsFakeCompactionFixtureWithoutRuntimeStartup"` passed.
- `dotnet build OpenCodeAvalonia.sln` passed.
- First `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` attempt passed for Core, Controls, and SampleHost projects, but one unrelated runtime autosave test timed out during the combined run.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "LatestAutosaveRestoresIntoFreshSessionFromStorageRoot"` passed on exact rerun.
- A second `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` run passed cleanly.
- During merge-to-`origin/dev` closeout, latest `origin/dev` merged cleanly into `ai/fake-compaction-input` at `76f0a5e` with no conflicts.
- Post-merge `dotnet test tests/OpenCodeAvalonia.SampleHost.Tests/OpenCodeAvalonia.SampleHost.Tests.csproj --filter "SampleHostLoadsFakeCompactionFixtureWithoutRuntimeStartup"` passed.
- Post-merge `dotnet build OpenCodeAvalonia.sln` passed.
- First post-merge `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` attempt hit a timing-sensitive runtime streaming test failure; the exact failed test passed on rerun, and a final fast-suite rerun passed cleanly.

## Non-Goals
- Do not make the fake fixture send prompts to OpenCode or a provider.
- Do not turn the sample host into an authoritative ADE shell or runtime transcript injection path.
- Do not change reusable-control submission rules; this is a sample fixture behavior fix.
