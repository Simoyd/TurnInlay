# Debug Host Rename Plan

Date: 2026-05-03

## Scope
- Rename the landed one-control debug/proof host from `OpenCodeAvalonia.SampleHost` to `OpenCodeAvalonia.DebugHost`.
- Move the sample and test project paths to `samples/OpenCodeAvalonia.DebugHost` and `tests/OpenCodeAvalonia.DebugHost.Tests`.
- Keep the richer Zellij-parity sample host as future work and do not create `SampleOrchestration`.

## Assumptions And Unknowns
- The current landed `SampleHost` is the debug/proof host named in the 2026-05-02 split decision.
- The rename should preserve the existing solution project GUIDs where practical.
- There is no concrete persisted or external consumer requirement for old project paths, namespaces, or `/debug/sample-host`, so no compatibility alias is added.
- Historical dated plans may retain old names as history; current docs and active playbooks should use DebugHost.

## Done Checklist
| Item | Status | Verification | Notes |
| --- | --- | --- | --- |
| Move sample project path and csproj name to DebugHost | Complete | Build and stale-reference search passed | Preserved one control instance and dev-sidecar target behavior |
| Move test project path and csproj name to DebugHost.Tests | Complete | Targeted test project passed | Preserved test intent while updating names |
| Update namespaces, type names, assembly friendship, diagnostics service identity, temp paths, and route names | Complete | Build, tests, stale-reference search passed | Active route is `/debug/host`; no compatibility alias added |
| Update solution names and paths | Complete | `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed | Preserved project GUIDs |
| Update current docs, README, plan index, and relevant playbook/decision wording | Complete | Stale-reference search and reviewed diff | Historical execution records intentionally retain old names |
| Commit local task branch handoff | Ready | Commit hash in final response | Do not push or merge |

## Validation
- Targeted stale-reference searches for old active names, paths, and routes.
- `git diff --check`.
- `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` when feasible with a wide timeout.
- Full Debug sidecar ensure proof is not required by this rename validation and must be reported as not run if the sidecar path is disabled.

## Validation Results
- Passed: `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- Passed: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` with 20 tests.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` with Core 15, Runtime 120, Controls 170, and DebugHost 20 tests.
- Passed with normal line-ending normalization warnings only: `git diff --check`.
- Stale-reference search found no old active `SampleHost` references in `.cs`, `.axaml`, `.csproj`, `.sln`, or `.ps1` files. Remaining `samples/OpenCodeAvalonia.SampleHost`, `tests/OpenCodeAvalonia.SampleHost.Tests`, and `/debug/sample-host` matches are historical plan evidence or explicit rejected/not-present path notes in current docs and this plan.
- Not run: full Debug build with dev-sidecar ensure enabled, because this task used `OpenCodeAvaloniaEnsureDevSidecar=false` to avoid sidecar/submodule/tool mutation during validation; no one-step sidecar proof is claimed.

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
