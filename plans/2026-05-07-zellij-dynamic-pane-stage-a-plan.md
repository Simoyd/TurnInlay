# Zellij Dynamic Pane Stage A Plan

## Scope
- Implement the short-term Zellij SampleHost layout-testing slice: add panes to the active sample workspace and close visible panes from pane chrome.
- Keep the implementation sample-host only, in-memory, and non-destructive.
- Add a hold-to-close `X` affordance with progress feedback so pane removal is deliberate.
- Record the longer-term archive/retention direction as staged future work without implementing archive, delete, retention cleanup, runtime kill, pane-off persistence, or recovery semantics in this slice.

## Non-Goals
- No draggable splitters or persisted split sizes.
- No runtime session archive/delete APIs.
- No force-kill, archive, retention deletion, recovered/orphan session truth, provider/account UI, host tool mediation, or product `OpenCodeControl` contract changes.
- No hidden-overflow pane close UI in this first pass.

## Stage A Semantics
- `+ Pane` appends a new not-started `ZellijSamplePane` to `ActiveTab.Panes`, re-renders the existing layout engine, and does not start a sidecar/session.
- Closing a not-started visible pane removes only the sample shell pane.
- Closing a started idle pane first calls the existing graceful `ShutdownControlAsync` delegate and removes the pane only after shutdown succeeds.
- Closing is blocked while `IsOperationInProgress` is true.
- Failure during graceful shutdown keeps the pane and reports the failure.
- Status text must avoid archive/delete wording except to clarify that no archive/delete was performed.

## Future Direction To Lock
- Stage B: host/sample-owned archive metadata and reopen UX after sample shell state requirements are explicit; no runtime deletion.
- Stage C: real runtime archive/delete/retention only after normalized runtime APIs, catalog archived-state fields, sidecar proof, safety policy, and snapshot/recovery truth are implemented.
- Future retention default: automatic destructive deletion disabled unless explicitly enabled; if enabled, keep at least the most recent `100` archived root sessions or all archived root sessions from the last `30 days`, whichever keeps more, and delete only archived inactive candidates outside both rules.

## Multi-Agent Checklist
| Item | Status | Owner | File scope | Deliverable | Verification | Blocker | Done-when | Manual decision/resource need | Bypass/fallback used or proposed | User confirmation state |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Final technical plan | Complete | xhigh investigate lane `session-id-1115` | SampleHost code/tests/docs | Stage A implementation plan plus future archive/retention routing | Read-only report | None | Plan captured here | None | Not needed |
| Stage A implementation | Complete | general implementation lane | `samples/OpenCodeAvalonia.ZellijSampleHost`, SampleHost tests | Add pane button, hold-to-close button, safe close methods, tests | Focused and project validation passed on 2026-05-07 | None | Dynamic panes work without runtime archive/delete | None | Not needed |
| Future archive/retention docs locking | Complete | coordinator after docs-lane correction | `plans/`, `docs/`, sample/root README as needed | Record Stage B/C direction without current destructive claims | Diff review and documentation grep | None | Current routing captures future direction and Stage A truth | None | Not needed |
| Coordinator validation and commit | Complete | coordinator | Full task branch | Reviewed diff, validation, local task-branch commit | Validation commands below passed | None | Commit exists on `ai/zellij-dynamic-pane-stage-a` | None | Not needed |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None for Stage A | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan
- `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~AddPane|FullyQualifiedName~Close" -p:OpenCodeAvaloniaEnsureDevSidecar=false`
- `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false`
- `dotnet build "samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false`
- `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false`
- `git diff --check`

## Validation Evidence
- 2026-05-07 Stage A implementation lane: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~AddPane|FullyQualifiedName~Close" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed: 7 passed, 0 failed, 0 skipped.
- 2026-05-07 Stage A implementation lane: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed: 25 passed, 0 failed, 0 skipped.
- 2026-05-07 Stage A implementation lane: `git diff --check` passed with Git line-ending normalization warnings only and no whitespace errors.
- Docs lane overreached into out-of-scope provider-boundary wording and was reverted by coordinator commit `e5d73cd`; latest `origin/dev` was then integrated before applying the narrower scoped docs update.
- Coordinator fixed the hold affordance from a horizontal fill strip to a circular progress ring around the `X`, matching the requested UX more closely.
- Coordinator rerun passed after the circular-ring fix: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~AddPane|FullyQualifiedName~Close" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`7` passed).
- Coordinator rerun passed: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`25` passed).
- Coordinator rerun passed: `dotnet build "samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`0` warnings, `0` errors).
- Coordinator rerun passed: `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`0` warnings, `0` errors).
- Coordinator rerun passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`446` passed).
- Pre-push xhigh review lanes `session-id-1114` and `session-id-1113` found no merge-closeout blockers; coordinator fixed the non-blocking hold-ring reset issue noted by the task-branch diff lane before push.
