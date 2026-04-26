# Test Timeout And Timing Plan

Date: 2026-04-26

## Status
- Status: implemented locally on `ai/working-block-original-detail`.
- Owner: current OpenCodeAvalonia task thread.
- Branch: `ai/working-block-original-detail`.
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-working-block-original-detail`.
- Deliverable: durable guidance and a lightweight measured-test wrapper so agents leave enough timeout headroom for slow tests without letting genuinely stuck runs spin forever.
- Validation target: measured test commands, docs review, and a smoke run of the measured-test wrapper.

## Problem Statement
- The repo has a good slow-test selection policy, but it did not specify tool timeout budgets.
- The assistant previously ran a relevant combined slow control-risk filter with a `240s` tool timeout, and the command was cut off before it could finish.
- Cutting off a command near its likely completion point is not useful validation; it wastes the elapsed time and leaves an ambiguous result.
- Agents need current timing information and a simple rule for setting timeout headroom.

## Current Timing Measurements
Measured on 2026-04-26 in this task worktree with a `3600s` tool timeout so timing, not timeout, determined completion.

| Command | Measured wall-clock |
| --- | ---: |
| `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` | `71.8s` |
| `dotnet test OpenCodeAvalonia.sln --filter "Speed=Slow"` | `283.4s` |
| `dotnet test OpenCodeAvalonia.sln` | `322.6s` |
| `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` | `263.9s` |
| `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"` | `37.6s` |
| `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` | `14.9s` |
| `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"` | `30.8s` |
| `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling"` | `19.6s` |
| `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering|Risk=TranscriptScroll|Risk=ControlRichSurface"` | `297.9s` |

## Decisions
- Tool timeouts are execution guardrails, not validation budgets. Set them comfortably above expected runtime.
- For any intentionally slow risk group, slow-suite run, or full-suite run, use at least `1800s` (`30m`) unless there is a strong reason to use less.
- For broad or uncertain test commands, use `3600s` (`1h`) rather than guessing low.
- A timeout should signal likely hang or severe regression, not merely a command running slightly longer than expected.
- Prefer measured commands that print elapsed wall-clock time. Timing output lets agents update this playbook when command classes materially change.
- Do not update durable timing docs for every minor run. Update them when a normal local run differs by roughly `25%` or more, when a timeout was too narrow, when test traits change, or after intentional test-performance work.

## Implementation Result
- Added `scripts/dotnet-test-measured.ps1`, a minimal pass-through wrapper for `dotnet test` that prints elapsed wall-clock time and preserves the test process exit code.
- Updated `docs/playbooks/test-selection.md` with the 2026-04-26 timing snapshot, timeout-budget rules, measured-wrapper usage, and guidance for when timing docs should be updated.
- Updated repo wayfinding in `AGENTS.md`, `docs/architecture/current-state.md`, and `docs/architecture/repo-map.md`.

## Validation Result
- Measured timing commands all completed successfully with a `3600s` tool timeout: fast suite, slow suite, full suite, each current risk group, and the combined controls transcript/rich-surface risk filter.
- `powershell -ExecutionPolicy Bypass -File scripts\dotnet-test-measured.ps1 tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptCollapsesCompletedRuntimeWorkBoundaryToWorkingRow"` passed and printed elapsed time.

## Implementation Plan

### Work Package 1: Lightweight Timing Wrapper
Status: implemented.

Scope:
- Add a small PowerShell wrapper under `scripts/` that runs `dotnet test` with pass-through arguments.
- Always print elapsed wall-clock time and preserve the `dotnet test` exit code.
- Keep timeout selection outside the script because tool timeout is caller-owned in this environment.

Validation:
- Run the wrapper against an exact focused test and confirm it reports elapsed time and preserves success.

### Work Package 2: Playbook Update
Status: implemented.

Scope:
- Update `docs/playbooks/test-selection.md` with the current timing snapshot, timeout-budget guidance, and measured wrapper usage.
- Clarify that the default tool timeout is too low for many slow commands and that agents should not cut off tests near expected duration.
- Clarify when to update timing information without making every test run a docs edit.

Validation:
- Docs review confirms future agents can pick reasonable timeouts without reading historical plans.

### Work Package 3: Repo Wayfinding
Status: implemented.

Scope:
- Update `docs/architecture/current-state.md`, `docs/architecture/repo-map.md`, and `AGENTS.md` so the test timing guidance is discoverable.

Validation:
- Docs references point to the playbook as the operating authority.

## Non-Goals
- Do not rewrite the test suite or change slow-test traits in this slice.
- Do not add CI infrastructure or a persistent timing database.
- Do not require every ordinary focused test run to edit markdown.
- Do not hide slow-test failures behind retries or looser assertions.
