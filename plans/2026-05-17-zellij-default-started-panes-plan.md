# Zellij Default Started Panes Plan

Date: 2026-05-17

## Scope

Plan the requested Zellij SampleHost change so the sample's default panes are started automatically instead of opening with the `OpenCode is off` center affordance in each pane.

User request summary:

- In the Zellij SampleHost, panes shown at startup should already be online by default.
- The screenshot shows all default panes rendering the `OpenCode is off` overlay and `Not started` state; the implementation should remove that default manual-start requirement.
- This plan is the requested Markdown handoff artifact; implementation remains a follow-up task.

## Product Boundary

- Treat this as `samples/OpenCodeAvalonia.ZellijSampleHost` sample-shell lifecycle behavior unless implementation inspection finds a genuine reusable runtime/control gap.
- Do not change the reusable `OpenCodeControl` public contract just to make the sample auto-start; use the existing `StartAsync`, `ResetAsync`, `ShutdownAsync`, and `StartupRequested` paths unless a separate narrow gap is proven.
- Do not create `samples/OpenCodeAvalonia.SampleOrchestration`, matching tests, or a shared sample orchestration layer.
- Do not change archive/reopen, destructive delete/kill/retention, persistence/recovery, provider/account UI, host tool mediation, final fork/select-turn parity, or WU11 validation scope.
- Keep dynamically added panes as explicit sample-local behavior: default seeded panes should auto-start, while newly added panes can remain manually startable unless the user later asks for every future pane to auto-start too.

## Current Code Evidence

- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` creates seeded panes in `CreateTabs`, wires each pane in the constructor, renders the active tab, and only starts panes through `StartPaneAsync` when `OpenCodeControl.StartupRequested` fires.
- `StartPaneAsync(ZellijSamplePane pane)` already owns the reset/start/status bookkeeping and sets `IsStarted`, `StartupFailed`, and operation guards.
- `ConfigurePaneForStart` and `TryApplyPaneRuntimeConfiguration` currently resolve workspace through `ActiveTab`, which is safe for visible active panes but should become owner-tab-aware before starting seeded panes in inactive tabs.
- Existing tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs` contain explicit "without starting sidecar" expectations and will need to stub pane start/shutdown delegates or be renamed/reframed for the new default.

## Proposed Implementation Shape

1. Add a one-shot window-opened startup coordinator in `MainWindow` after initial render, for example an `Opened` handler that starts default seeded panes once the controls are attached and workspace configuration is visible.
2. Start all panes that are part of the initial seeded tabs (`Workspace A` and `Workspace B`) so switching workspaces does not reveal default off panes. Leave panes created by `+ Pane` in the existing not-started/manual-start state for layout testing.
3. Refactor runtime configuration helpers to accept the owning `ZellijSampleTab` instead of relying on `ActiveTab`, then have `StartPaneAsync` use `FindPaneOwner(pane)` for owner-tab workspace resolution. This avoids accidentally starting inactive workspace panes with the active tab's workspace.
4. Keep startup sequential or otherwise bounded to avoid a burst of concurrent sidecar/session work during sample launch. If parallel startup is later desired, promote it separately with failure aggregation and cancellation semantics.
5. Preserve the existing manual center startup affordance as a retry/fallback for panes whose auto-start fails and for panes added after launch.
6. Update status text to describe default startup honestly, for example initial startup progress/failure summaries instead of "Runtime uses the built-in shared sidecar when a pane startup is requested" as the only launch-time guidance.
7. Ensure close/shutdown still covers started and pending hidden panes; existing shutdown paths already enumerate started or in-progress panes across all tabs and should be retained.
8. Update Zellij SampleHost tests:
   - Add test helper(s) that replace each seeded pane's `StartControlAsync`, `ResetControlAsync`, and `ShutdownControlAsync` delegates with no-op/counting delegates before `Show()`.
   - Prove default seeded panes auto-start on window open and end in `IsStarted == true` without invoking a real sidecar in tests.
   - Prove inactive workspace panes are started with their owning workspace path, not the active tab's path.
   - Update or replace tests whose names/assertions currently require "without starting sidecar" or `IsStarted == false` for seeded panes.
   - Keep `+ Pane` tests proving newly added panes remain not started unless the user triggers the center startup affordance.
   - Keep startup-failure tests proving failed default startup sets `StartupFailed`, clears operation guards, leaves retry affordances available, and does not block later panes from attempting startup.
9. Update sample README/current docs only if they currently describe explicit manual start as the default Zellij SampleHost launch behavior.

## Validation Plan For Implementation

- Passed/required after implementation: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1`.
- Passed/required after implementation: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` if sample/test changes affect shared test wiring or if focused tests do not cover the lifecycle risk.
- Passed/required after implementation: `git diff --check` and an anchored Markdown/code conflict-marker scan.
- Manual visual/operator smoke is useful for confirming the screenshot-level behavior, but if no operator smoke is supplied it must be reported as not run rather than implied accepted.

## Open Questions For Implementation Pass

- Confirm whether the intended auto-start scope is all seeded panes across both sample workspaces, as this plan assumes, or only the panes visible in the initial active workspace.
- Confirm whether panes created later with `+ Pane` should remain manual-start for layout testing, as this plan assumes, or should auto-start immediately after creation.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create exclusive task worktree | Complete | Worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-default-started-panes` on branch `ai/default-started-panes` was created from fetched `origin/dev`. |
| Inspect current startup path | Complete | `MainWindow.cs`, `ZellijSamplePane.cs`, and Zellij SampleHost tests were inspected for `StartPaneAsync`, seeded pane creation, startup delegates, and existing not-started expectations. |
| Capture implementation plan | Complete | This file records scope, boundary, code evidence, implementation steps, validation, and open questions. |
| Implement default started panes | Pending | Follow-up implementation task; no product/sample code changed in this planning pass. |
| Validate implementation behavior | Pending | Follow-up implementation task; current validation is docs-only for this plan artifact. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Auto-start scope | Avoid starting too many hidden sessions or leaving inactive defaults off | User confirmation if implementation should differ from all seeded panes across both sample workspaces | The request and screenshot imply default panes but do not explicitly classify inactive workspace panes | Plan assumes all seeded panes auto-start; implementation can narrow to active visible panes if user corrects scope | Not yet confirmed beyond original request | Open for implementation | Confirm only if the implementer believes hidden workspace startup cost is unacceptable; otherwise proceed with the documented assumption. |
| Dynamic pane default | Avoid surprising behavior for `+ Pane` layout testing | User confirmation if newly added panes should auto-start too | The request targets default panes, not future dynamic panes | Keep newly added panes manual-start in this plan | Not yet confirmed beyond original request | Open for implementation | Preserve manual-start for `+ Pane` unless user asks otherwise. |
| Manual visual acceptance | Confirm screenshot-level result after code changes | User/operator run or screenshot after implementation | Automated tests cannot prove subjective visual acceptance | Record manual smoke as not run if unavailable | Not supplied in this planning turn | Blocked/not run for implementation acceptance | Ask for or record manual visual evidence after implementation if final visual acceptance is required. |

## Validation Evidence For This Planning Pass

- Passed: docs-only `git diff --check` returned no whitespace errors.
- Passed: anchored conflict-marker scan for edited Markdown returned no files using the available repository grep tool. Direct `rg` validation was blocked because `rg` is not installed in this environment.
- Not applicable: product build/tests, because this planning pass changes only Markdown plan/index files and does not mutate product, sample, runtime, or test code.
