# Zellij Add Pane Auto-Start Plan

Date: 2026-05-17

## Scope

Implement the requested Zellij SampleHost fix so panes created by `+ Pane` auto-start immediately after being added, matching the current constructor-seeded pane default while staying sample-local.

User report:

- Clicking `+ Pane` creates `Pane 6` with `Not started` and `OpenCode is off`.
- The expected behavior is for button-created panes to start automatically without requiring the centered startup affordance.

## Product Boundary

- Keep the fix under `samples/OpenCodeAvalonia.ZellijSampleHost` and matching tests/docs unless a hard reusable control/runtime blocker appears.
- Use the existing `StartPaneAsync` path, pane lifecycle delegates, and owner-tab workspace resolution.
- Do not change public `OpenCodeControl` contracts.
- Do not change runtime sidecar policy, provider/account behavior, archive/reopen, retention, recovery, final Zellij parity, WU11 scope, or sidecar artifact claims.
- Do not add `samples/OpenCodeAvalonia.SampleOrchestration` or any shared sample orchestration layer.

## Diagnosis

- Current `origin/dev` includes the earlier seeded-pane auto-start implementation from `ae90439`: `_seededPanes` is captured in the constructor, `Opened` calls `StartSeededPanesAsync`, and close cancels the default startup token before shutdown.
- `AddPaneToActiveTab` creates, wires, adds, renders, and reports a manual-start status, but never calls `StartPaneAsync`.
- Current docs and tests explicitly state that later `+ Pane` additions stay manual-start.
- `StartPaneAsync` already owns reset/start/status bookkeeping, operation guards, failure state, retry fallback, and owner-tab workspace resolution through `ConfigurePaneForStart`/`FindPaneOwner`.

## Implementation Steps

1. Update `AddPaneToActiveTab` so the created pane queues immediate startup through `StartPaneAsync` after the pane is added/rendered.
2. Use the existing close-canceled startup token and `_shutdownStarted` guard so dynamic startup does not continue after sample shutdown begins.
3. Keep failure behavior fail-soft: failed dynamic startup leaves the pane visible with `StartupFailed`, clears the operation guard, and preserves the reusable control startup affordance for retry.
4. Keep owner-tab workspace behavior by relying on `StartPaneAsync` and `FindPaneOwner` instead of active-tab-only workspace assumptions.
5. Preserve seeded-pane startup and close/shutdown behavior.
6. Update stale sample/root/current-state/repo-map docs that currently say `+ Pane` stays manual-start.
7. Update Zellij SampleHost tests to prove button-created panes auto-start with test lifecycle delegates and no real sidecar.

## Validation Strategy

- Run focused Zellij SampleHost tests: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- Run fast repo validation if time permits: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- Run `git diff --check`.
- Run an anchored conflict-marker scan for edited C#/Markdown files.
- Not required: `Risk=RuntimeSidecar` slow tests, because the planned change is sample-local and does not alter runtime routes, sidecar resolution, sidecar artifacts, or public control/runtime contracts.
- Not run unless the coordinator/operator requests it: Windows visual smoke/screenshot acceptance.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create exclusive task worktree | Complete | Worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-zellij-add-pane-autostart` on branch `ai/zellij-add-pane-autostart` was created from fetched `origin/dev`. |
| Inspect current dynamic add path | Complete | `MainWindow.cs` shows `AddPaneToActiveTab` adds/renders/statuses the pane without calling `StartPaneAsync`. |
| Inspect tests/docs for stale manual-start behavior | Complete | `ZellijSampleHostTests.cs`, sample README, root README, current-state, and repo-map all describe later `+ Pane` panes as manual-start. |
| Implement dynamic `+ Pane` auto-start | Complete | `MainWindow.AddPaneToActiveTab` now queues `StartAddedPaneAsync`, which calls the existing `StartPaneAsync` path after add/render, uses `_defaultStartupCts.Token`, checks `_shutdownStarted`, preserves owner-tab workspace resolution, and keeps retry fallback after failures. |
| Update tests | Complete | `ZellijSampleHostTests` now proves button-created pane auto-start with fake lifecycle delegates, dynamic startup failure/retry fallback, queued dynamic startup cancellation on close, and add/close/add numbering with auto-started dynamic panes. |
| Update docs/status wording | Complete | Updated sample/root README, current-state, repo-map, plan index, and the earlier seeded-pane plan supersession note; `RenderActiveTab` status now says constructor-seeded and added panes start automatically. |
| Validate | Complete | Focused Zellij tests, fast non-slow solution tests, whitespace check, and conflict-marker scan passed; evidence is recorded below. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Runtime sidecar live proof | Avoid claiming real sidecar startup from fake lifecycle delegates | None for this sample-local automated proof | Automated tests intentionally avoid real sidecar startup | Use test lifecycle delegates only as test doubles; do not claim live sidecar proof | Accepted by task constraints | Closed for this scope | Report `Risk=RuntimeSidecar` as not applicable unless runtime policy changes. |
| Manual visual acceptance | Confirm screenshot-level `+ Pane` behavior in the running Windows sample | Optional coordinator/operator smoke | The agent cannot provide a user-observed screenshot acceptance in this turn | Record manual smoke as not run if unavailable | Not supplied | Not run | Coordinator can run Windows sample smoke if desired. |
| Public control API widening | Need new `OpenCodeControl` API to start dynamic panes | Human decision only if a hard blocker appears | Public API changes are out of scope | Use existing `StartPaneAsync`/control lifecycle path | No blocker found | Closed | Keep change sample-local. |

## Validation Evidence

- Passed: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`44` passed, `0` failed).
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` (`470` passed, `0` failed across Core, Runtime, Controls, DebugHost, and ZellijSampleHost test projects).
- Passed: `git diff --check` returned no whitespace errors.
- Passed: anchored conflict-marker scan over C#/Markdown files returned no matches.
- Not run: manual Windows visual smoke/screenshot acceptance.
- Not applicable: `Risk=RuntimeSidecar` slow tests, because this implementation stayed sample-local and did not change runtime routes, sidecar resolution, sidecar artifacts, or public control/runtime contracts.
