# Route-First Turn Boundary Seam Plan

Date: 2026-04-28

## Purpose
Drive the highest-impact remaining deknot slice from the implementation gap check: replace fragile local prompt/work-boundary reconstruction with an upstream-generic, route-first turn facts seam, while preserving fail-closed fallback until source reachability and current-RID custom sidecar proof exist.

This plan is the active coordinating ledger for the current task branch. It is procedural execution state, not a replacement for `AGENTS.md`, the product boundary, or the runtime artifact/submodule decisions.

## Governing Files
- `plans/2026-04-28-implementation-gap-check-plan.md`
- `plans/2026-04-27-code-reduction-deknot-options-plan.md`
- `plans/2026-04-27-locked-in-incomplete-work-plan.md`
- `docs/decisions/2026-04-28-upstream-submodule-task-branch-publication.md`
- `docs/decisions/2026-04-27-upstream-runtime-artifact-intake-gate.md`
- `docs/decisions/2026-04-27-one-step-dev-sidecar-workflow.md`
- `docs/decisions/2026-04-27-custom-sidecar-only-runtime-policy.md`
- `docs/playbooks/test-selection.md`

## Phase 1 Rebaseline
Six focused research lanes ran before implementation integration. The tool interface did not expose explicit model/reasoning selectors, so each lane was instructed to use `gpt-5.5 xhigh` where available and to perform research-only work from this task worktree.

### Chosen Seam
Add an upstream OpenCode route:

```text
GET /session/{sessionID}/turns
```

The route returns authoritative, generic session turn/work facts derived inside OpenCode from persisted `MessageV2.WithParts[]`, including stable turn id, prompt/start message id, ordered message ids, status, optional final output id, hidden/intermediate ids, and optional compaction marker/summary facts.

OpenCodeAvalonia will consume the route through `OpenCodeRuntimeSession`, map it into the existing normalized `OpenCodeTranscriptWorkBoundary` and `OpenCodeTranscriptCompactionCollapse` contracts, advertise an additive authoritative-boundary capability only after route support is proven, and keep raw transcript fallback when route support or facts are missing/inconsistent.

### Rejected Alternatives
- Session-scoped event cursor replay: later removed from OpenCodeAvalonia-owned roadmap/gap tracking; current transport recovery remains best-effort session-filtered SSE plus local filtering, refresh/reconciliation, unfiltered fallback, and polling fallback unless upstream independently ships stable replay as a new external capability.
- Compose resolver: valuable composer cleanup, but does not unlock the current work-span/compaction reconstruction knot.
- Command/action resolver: useful, but secondary to authoritative transcript facts and less directly tied to existing fragile collapse code.
- Capability/session snapshot route: medium-high startup cleanup, but less focused than turn facts.
- Tool display descriptors: safer UI cleanup, but lower impact than removing/reducing boundary reconstruction.
- Local-only control extraction/dead-code cleanup as the primary slice: useful if upstream work were blocked, but not the highest-impact gap.

## Assumptions And Unknowns
- The upstream route can be implemented additively in `upstream/opencode/packages/opencode/src/server/routes/instance/session.ts` without broad OpenCode refactoring.
- Existing upstream private compaction/turn behavior in `session/compaction.ts` is useful semantic reference, but the first route should avoid depending on unstable UI/app shell code.
- OpenAPI/SDK generation may be required if upstream route metadata changes generated artifacts; exact generated-file scope must be derived after implementation.
- The current-RID dev sidecar can be rebuilt inside this task worktree through the repo script if Bun/native tooling are available.
- Release-grade multi-RID artifacts remain out of scope for this slice unless later explicitly promoted.

## Acceptance Criteria
- Upstream source adds the smallest generic `GET /session/{sessionID}/turns` route and source tests or equivalent targeted validation.
- Upstream source change is committed in `upstream/opencode` on a task-scoped `avalonia/...` branch and pushed to `Simoyd/opencode` for gitlink fetchability.
- Parent repo records the changed submodule gitlink, runtime/client changes, tests, docs, validation notes, and plan ledger in a local task-branch commit.
- Runtime probes/uses the route without hardcoding support from source alone.
- Unsupported, absent, malformed, or inconsistent route facts fail closed to raw/fallback transcript behavior.
- Normalized public contracts remain small; any new public capability is additive and host-facing only when needed.
- Control projection hides `Working`/`Compacted` content only when authoritative route-backed facts are available and internally valid; raw transcript remains visible otherwise.
- A current-RID custom sidecar built from the exact upstream commit is live-proven to expose the route, or the seam remains capability-gated/fail-closed and the plan/final state reports incomplete artifact proof honestly.
- Local reconstruction/fallback code is removed or materially shrunk only to the extent justified by route and sidecar proof.

## Source-Vs-Artifact Matrix
| Item | Current phase state |
| --- | --- |
| Upstream base/githash before work | `5a259e60eb27d570874a9a44c06c82829b2db093` on the recorded `avalonia/staged-context-v1.14.24` lineage |
| Intended upstream branch | `avalonia/2026-04-28-turn-boundary-seam` |
| Upstream commit after implementation | `6946c54e5d8160ecc16620770cd7dfbfd57590b6` |
| Parent gitlink after implementation | interim parent commit `907008dbffd36a116ac827e655291c92736b1cca` recorded the first gitlink `b226ddcb39e163f055542ac2c4ead897158fcbf5`; parent commit `5dd9353` records final gitlink `6946c54e5d8160ecc16620770cd7dfbfd57590b6` plus review hardening; this final ledger update is the local handoff state |
| Supported artifact for this slice | current-RID `win-x64` app-local dev sidecar built/verified by `scripts/ensure-opencode-dev-sidecar.ps1` / sample-host Debug build |
| Release artifact claim | not applicable; published multi-RID release artifacts remain incomplete |
| Runtime cache/install identity | repo-local ignored `artifacts/opencode-sidecars/dev/1.14.24-avalonia.dev/<rid>` plus app-local `runtimes/<rid>/native` copy |
| Capability gate | `OpenCodeSessionCapabilities.SupportsAuthoritativeWorkBoundaries` set only after `/session/{id}/turns` parses successfully for the active runtime/session |
| Unsupported-artifact behavior | 404 route unavailable => capability false and no authoritative collapse; malformed/inconsistent route facts fail closed for that refresh, keep raw transcript visible, and can recover on a later valid response |
| Live sidecar validation command | `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT=samples/OpenCodeAvalonia.SampleHost/bin/Debug/net8.0/runtimes/win-x64/native dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --no-build --filter "FullyQualifiedName~CustomSidecarArtifactExposesAuthoritativeTurnBoundaries"` passed |

## Flat Done Ledger
| Status | Phase | Work item | Evidence / blocker | Done when |
| --- | --- | --- | --- | --- |
| completed | 1 | Read repo authority and create exclusive task worktree | Worktree `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-route-boundary-seam-20260428` on `ai/route-boundary-seam-20260428` | Authority docs read and worktree verified |
| completed | 1 | Initialize upstream submodule in task worktree | `upstream/opencode` at `5a259e60e` with origin `https://github.com/Simoyd/opencode.git` | Submodule initialized and clean before edits |
| completed | 1 | Run six research lanes | Agent reports integrated above | Chosen seam and validation plan recorded |
| completed | 1 | Active plan and ledger | This file updated with implementation, artifact proof, validation, and final remaining handoff state | Plan updated after every phase |
| completed | 2 | Implement upstream `GET /session/{id}/turns` | Upstream route and tests committed at `b226ddcb39e163f055542ac2c4ead897158fcbf5`, then hardened final-output detection at `6946c54e5d8160ecc16620770cd7dfbfd57590b6` | Additive route, source validation, upstream commit |
| completed | 2 | Publish upstream task branch | `origin/avalonia/2026-04-28-turn-boundary-seam` contains `6946c54e5d8160ecc16620770cd7dfbfd57590b6` | `avalonia/2026-04-28-turn-boundary-seam` pushed and exact commit reachable from `Simoyd/opencode` |
| completed | 2 | Implement runtime client/capability/fail-closed support | Runtime maps route facts, permanently disables only missing route support, treats malformed/inconsistent facts as recoverable fail-closed current-refresh state, and focused fake-server runtime tests pass | Fake-server tests prove route present/missing/malformed/inconsistent/recovery behavior |
| completed | 2 | Implement core/control contract and projection gating | Added `SupportsAuthoritativeWorkBoundaries`; control ignores work-boundary facts unless the capability is true; focused transcript tests pass | Public API stays small and control fallback tests pass |
| completed | 2 | Build/prove current-RID sidecar | `dotnet build OpenCodeAvalonia.sln` verified cached and app-local `win-x64` `1.14.24-avalonia.dev` sidecar; live proof test passed against app-local artifact | Running custom sidecar exposes route through supported resolver path, or blocked/incomplete state recorded |
| completed | 3 | Evaluate secondary seams | Phase 3 review deferred compose resolver, command/action resolver, capability snapshot, and tool descriptors as separate future seams; session event cursor replay was later removed as a retained follow-on obligation | Capability/compose/command/tool descriptor follow-ons implemented only if directly enabled or explicitly deferred |
| completed | 4 | Cleanup and docs deknot | Removed dead local prompt/work-boundary reconstruction helpers and fields; updated current-state, repo-map, control-contract, upstream investigation, and this plan | Dead fallback/code deletion only with evidence; current-state/repo-map/control-contract updated |
| completed | 5 | Locked-in incomplete work closure | Relevant route-boundary gap closed for current-RID dev sidecar; release-grade multi-RID sidecar and compose/command/action/capability/tool-descriptor seams remain separately deferred; event replay is not retained as a repo-owned gap | Remaining relevant gaps closed, blocked, or explicitly deferred with evidence |
| completed | 6 | Final validation and completion integrity gate | Final validation matrix recorded below; implementation is committed locally and this ledger update is the final local handoff commit | Validation matrix recorded; safe local parent commit created or blocker reported |

## Validation Plan
- Upstream targeted source validation in `upstream/opencode`, adjusted to actual files added.
- `dotnet build OpenCodeAvalonia.sln`.
- Focused runtime fake-server tests for route present, missing, malformed/inconsistent, complete, incomplete, and compaction facts.
- Focused control tests for authoritative-fact projection and raw fallback.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` with at least `600000ms` timeout.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"` with live custom sidecar proof when claiming artifact support.
- `Risk=TranscriptRendering` and, if transcript row/scroll behavior changes materially, `Risk=TranscriptScroll`.

## Validation Log
- `bun install --frozen-lockfile --ignore-scripts` in `upstream/opencode`: completed with Windows `ENAMETOOLONG` symlink errors for two `@babel/helper-create-class-features-plugin` dependency links, but installed enough dependencies for targeted upstream validation.
- `bun test test/server/session-messages.test.ts --timeout 30000` from `upstream/opencode/packages/opencode`: passed, 8 tests.
- `bun run --cwd packages/opencode typecheck` from `upstream/opencode`: passed after fixing two TypeScript nullability errors.
- `dotnet build OpenCodeAvalonia.sln /p:OpenCodeAvaloniaEnsureDevSidecar=false`: passed with 0 warnings and 0 errors.
- `dotnet test tests\OpenCodeAvalonia.Core.Tests\OpenCodeAvalonia.Core.Tests.csproj --no-build`: passed, 10 tests.
- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --no-build --filter "FullyQualifiedName~OpenCodeRuntimeSessionTests"`: passed, 78 tests after rerunning two initially failing tests by exact name after the route-fixture fix.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --no-build --filter "FullyQualifiedName~Transcript"`: passed, 34 tests.
- `dotnet build OpenCodeAvalonia.sln`: blocked before the parent gitlink commit because the sample-host Debug sidecar hook correctly rejects a dirty upstream submodule; this was expected until the parent commit recorded a clean upstream gitlink.
- Interim parent commit `907008dbffd36a116ac827e655291c92736b1cca` recorded the new submodule gitlink so the sidecar ensure hook could validate the parent-recorded upstream commit.
- `dotnet build OpenCodeAvalonia.sln`: first post-cleanup run failed because the new smoke test referenced `WorkBoundaries` through base `IOpenCodeSession`; fixed by casting to `IOpenCodeTranscriptWorkBoundarySession`.
- `dotnet build OpenCodeAvalonia.sln`: passed with 0 warnings and 0 errors; sidecar hook reported cached and app-local `win-x64` `1.14.24-avalonia.dev` sidecars current at `samples/OpenCodeAvalonia.SampleHost\bin\Debug\net8.0\runtimes\win-x64\native\opencode.exe`.
- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --no-build --filter "FullyQualifiedName~CustomSidecarArtifactExposesAuthoritativeTurnBoundaries"` with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` pointing at the app-local `win-x64` native directory: passed, 1 test.
- `dotnet test tests\OpenCodeAvalonia.Core.Tests\OpenCodeAvalonia.Core.Tests.csproj --no-build`: passed, 10 tests.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --no-build --filter "FullyQualifiedName~Transcript"`: passed, 34 tests.
- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --no-build --filter "FullyQualifiedName~OpenCodeRuntimeSessionTests"`: initially failed two route-boundary tests after local fallback removal; root cause was transient invalid `/turns` reads permanently disabling the route. Runtime now treats invalid route facts as recoverable fail-closed state, and the rerun passed, 79 tests.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed with Core 10, Runtime 79, Controls 128, and SampleHost 11 tests.
- Final review found additional blockers: tool-call assistant messages could be treated as final upstream turn output, `/turns` string-array fields accepted malformed entries, invalid JSON could fault refresh instead of fail closed, unrelated user messages could be hidden if listed as intermediate ids, and imported snapshots lost authoritative-boundary capability. These are fixed in the current diff and require rerun validation before final commit.
- `bun test test/server/session-messages.test.ts --timeout 30000` from `upstream/opencode/packages/opencode` after final-output hardening: passed, 9 tests.
- `bun run --cwd packages/opencode typecheck` from `upstream/opencode` after final-output hardening: passed.
- Parent commit `5dd9353` recorded final upstream gitlink `6946c54e5d8160ecc16620770cd7dfbfd57590b6`, resolver expected fork commit updates, runtime hardening, control gating, tests, docs, and plan updates.
- `dotnet build OpenCodeAvalonia.sln /p:OpenCodeAvaloniaEnsureDevSidecar=false` after final hardening: passed with 0 warnings and 0 errors.
- `dotnet build OpenCodeAvalonia.sln` after final hardening and parent gitlink commit: passed with 0 warnings and 0 errors; sidecar hook reported cached and app-local `win-x64` `1.14.24-avalonia.dev` sidecars current for the parent-recorded upstream gitlink.
- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --no-build --filter "FullyQualifiedName~OpenCodeRuntimeSessionTests"` after final hardening: passed, 83 tests.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --no-build --filter "FullyQualifiedName~Transcript"` after final hardening: passed, 34 tests.
- `dotnet test OpenCodeAvalonia.sln --no-build --filter "Speed!=Slow"` after final hardening: passed with Core 10, Runtime 83, Controls 128, and SampleHost 11 tests.
- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --no-build --filter "FullyQualifiedName~CustomSidecarArtifactExposesAuthoritativeTurnBoundaries"` with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` pointing at the app-local `win-x64` native directory after final hardening: passed, 1 test.

## Completion Integrity Rule
Do not report this work complete unless implementation, docs, validation, upstream branch publication, sidecar proof or honest fail-closed state, and local parent task-branch commit evidence are all present. If sidecar proof, upstream publication, validation, docs, or safe commit is missing, report `Incomplete` or `Blocked` with the exact remaining work.
