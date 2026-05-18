# Zellij Default Started Panes Plan

Date: 2026-05-17

Supersession note: The dynamic `+ Pane` manual-start assumptions in this plan were superseded later on 2026-05-17 by `plans/2026-05-17-zellij-add-pane-autostart-plan.md`. Current Zellij SampleHost behavior auto-starts constructor-seeded panes and panes added later with `+ Pane`; this file remains the historical implementation record for the seeded-pane startup slice.

## Scope

Plan and implement the requested Zellij SampleHost change so the sample's default panes are started automatically instead of opening with the `OpenCode is off` center affordance in each pane.

User request summary:

- In the Zellij SampleHost, panes shown at startup should already be online by default.
- The screenshot shows all default panes rendering the `OpenCode is off` overlay and `Not started` state; the implementation should remove that default manual-start requirement.
- This plan is the requested Markdown handoff artifact and now records the implementation pass evidence.

## Product Boundary

- Treat this as `samples/OpenCodeAvalonia.ZellijSampleHost` sample-shell lifecycle behavior unless implementation inspection finds a genuine reusable runtime/control gap.
- Do not change the reusable `OpenCodeControl` public contract just to make the sample auto-start; use the existing `StartAsync`, `ResetAsync`, `ShutdownAsync`, and `StartupRequested` paths unless a separate narrow gap is proven.
- Do not create `samples/OpenCodeAvalonia.SampleOrchestration`, matching tests, or a shared sample orchestration layer.
- Do not change archive/reopen, destructive delete/kill/retention, persistence/recovery, provider/account UI, host tool mediation, final fork/select-turn parity, or WU11 validation scope.
- Historical seeded-pane slice boundary: this pass kept dynamically added panes manual-start. Later `plans/2026-05-17-zellij-add-pane-autostart-plan.md` superseded that behavior so `+ Pane` additions now auto-start too.

## Current Code Evidence

- `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` creates seeded panes in `CreateTabs`, wires each pane in the constructor, renders the active tab, and only starts panes through `StartPaneAsync` when `OpenCodeControl.StartupRequested` fires.
- `StartPaneAsync(ZellijSamplePane pane)` already owns the reset/start/status bookkeeping and sets `IsStarted`, `StartupFailed`, and operation guards.
- `ConfigurePaneForStart` and `TryApplyPaneRuntimeConfiguration` currently resolve workspace through `ActiveTab`, which is safe for visible active panes but should become owner-tab-aware before starting seeded panes in inactive tabs.
- Existing tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs` contained no-real-sidecar expectations; the implementation pass now stubs pane start/shutdown delegates before `Show()` and renames/reframes seeded-pane defaults.

## Max Confidence Review Synthesis

Read-only investigate/xhigh review lanes were run after the initial plan and before implementation:

- Product/scope lane: `session-id-1069`.
- Implementation feasibility lane: `session-id-1068`.
- Lifecycle/failure-mode lane: `session-id-1067`.
- Validation/test-strategy lane: `session-id-1066`.

Synthesized defaults and material findings:

- Human-needed decisions: none. Reviewers agreed the plan's open questions are safely defaultable from the request and repo context.
- Default auto-start scope: start all constructor-seeded panes in both `Workspace A` and `Workspace B`; otherwise switching to an inactive workspace can reveal default off panes.
- Default dynamic-pane behavior: keep `+ Pane` additions manual-start for layout testing unless a later user request expands scope.
- Required implementation guard: capture the seeded pane set during construction and auto-start only that captured set from a one-shot `Opened` coordinator.
- Required lifecycle guard: cancel or quiesce the default-start coordinator during window close so queued panes do not start after `ShutdownStartedPanesAsync` snapshots started/in-progress panes.
- Required start loop behavior: start active-tab seeded panes first, then inactive seeded panes, sequentially; skip panes already started or in progress; continue after per-pane failures and summarize failures without blocking later panes.
- Required owner-tab correction: make runtime configuration owner-tab-aware before inactive panes can start; current `ActiveTab`-based workspace resolution is unsafe for hidden workspace startup.
- Required test isolation: replace every seeded pane's lifecycle delegates before `Show()` in tests that do not intentionally exercise real startup. Fake start must put the control into a visibly started state or test only sample bookkeeping separately; a pure no-op can set `IsStarted` while leaving the control's off overlay visible.
- Required docs updates after implementation: at minimum update `samples/OpenCodeAvalonia.ZellijSampleHost/README.md`, root `README.md`, `docs/architecture/current-state.md`, and `docs/architecture/repo-map.md` if they still describe manual Zellij pane startup or no-startup defaults.
- No `Risk=RuntimeSidecar` slow group is required if implementation remains sample-local and uses existing runtime/control startup paths without changing runtime routes, sidecar resolution, or artifacts.

## Proposed Implementation Shape

1. Add a one-shot window-opened startup coordinator in `MainWindow` after initial render, for example an `Opened` handler that starts default seeded panes once the controls are attached and workspace configuration is visible.
2. Start all panes that are part of the initial seeded tabs (`Workspace A` and `Workspace B`) so switching workspaces does not reveal default off panes. Leave panes created by `+ Pane` in the existing not-started/manual-start state for layout testing.
3. Capture the seeded pane set during construction before any dynamic pane creation can occur; the auto-start coordinator must use that captured list rather than `ActiveTab.Panes` or a live all-panes query.
4. Refactor runtime configuration helpers to accept the owning `ZellijSampleTab` instead of relying on `ActiveTab`, then have `StartPaneAsync` use `FindPaneOwner(pane)` for owner-tab workspace resolution. This avoids accidentally starting inactive workspace panes with the active tab's workspace.
5. Start panes sequentially: active-tab seeded panes first, then inactive seeded panes. Skip panes already started or in progress, continue after individual startup failures, and produce an honest aggregate status summary.
6. Add default-start cancellation or a close/shutdown guard so a close while startup is queued/in progress stops scheduling new starts before shutdown snapshots started and pending panes.
7. Keep startup sequential or otherwise bounded to avoid a burst of concurrent sidecar/session work during sample launch. If parallel startup is later desired, promote it separately with failure aggregation and cancellation semantics.
8. Preserve the existing manual center startup affordance as a retry/fallback for panes whose auto-start fails and for panes added after launch.
9. Update status text to describe default startup honestly, for example initial startup progress/failure summaries instead of "Runtime uses the built-in shared sidecar when a pane startup is requested" as the only launch-time guidance.
10. Ensure close/shutdown still covers started and pending hidden panes; existing shutdown paths already enumerate started or in-progress panes across all tabs and should be retained.
11. Update Zellij SampleHost tests:
   - Add test helper(s) that replace each seeded pane's `StartControlAsync`, `ResetControlAsync`, and `ShutdownControlAsync` delegates before `Show()`.
   - Use a fake start that either binds a fake in-memory `IOpenCodeSession`/visible started state when asserting overlay removal, or keep pure no-op/counting delegates only for sample bookkeeping assertions.
   - Prove default seeded panes auto-start on window open and end in `IsStarted == true` without invoking a real sidecar in tests.
   - Prove inactive workspace panes are started with their owning workspace path, not the active tab's path.
   - Update or replace tests whose names/assertions require no-real-sidecar behavior or `IsStarted == false` for seeded panes.
   - Keep `+ Pane` tests proving newly added panes remain not started unless the user triggers the center startup affordance.
   - Keep startup-failure tests proving failed default startup sets `StartupFailed`, clears operation guards, leaves retry affordances available, and does not block later panes from attempting startup.
   - Add a close-during-default-startup test if the coordinator is asynchronous/fire-and-forget so queued panes cannot start after close/shutdown begins.
12. Update stale docs that describe manual startup as the Zellij default, expected no-start test behavior, or the screenshot-level startup affordance. Current review evidence points to `samples/OpenCodeAvalonia.ZellijSampleHost/README.md`, root `README.md`, `docs/architecture/current-state.md`, and `docs/architecture/repo-map.md`.

## Validation Plan For Implementation

- Passed/required after implementation: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- Passed/required after implementation: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` unless explicitly blocked, because normal code/test writes should run the fast suite under repo validation rules.
- Passed/required after implementation: `git diff --check` and an anchored Markdown/code conflict-marker scan.
- Not required by this sample-local plan: `Risk=RuntimeSidecar` slow tests, provided implementation does not change runtime routes, sidecar resolution, artifacts, or shared control/runtime contracts.
- Manual visual/operator smoke is useful for confirming the screenshot-level behavior, but if no operator smoke is supplied it must be reported as not run rather than implied accepted.

## Decisions For Implementation Pass

- Auto-start all seeded panes across both sample workspaces.
- Keep panes created later with `+ Pane` manual-start for layout testing.
- Do not ask the user for those defaults unless implementation reveals a materially new cost or constraint not visible during planning.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create exclusive task worktree | Complete | Worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-default-started-panes` on branch `ai/default-started-panes` was created from fetched `origin/dev`. |
| Inspect current startup path | Complete | `MainWindow.cs`, `ZellijSamplePane.cs`, and Zellij SampleHost tests were inspected for `StartPaneAsync`, seeded pane creation, startup delegates, and existing not-started expectations. |
| Capture implementation plan | Complete | This file records scope, boundary, code evidence, implementation steps, validation, and open questions. |
| Run max-confidence review | Complete | Four read-only investigate/xhigh lanes reviewed product scope, implementation feasibility, lifecycle/failure modes, and validation strategy; session IDs are recorded in `Max Confidence Review Synthesis`. |
| Incorporate max-confidence findings | Complete | This update records defaulted decisions, seeded-pane capture, close/start cancellation, owner-tab correction, visible-start test isolation, docs updates, and validation expectations. |
| Implement default started panes | Complete | `MainWindow` captures constructor-seeded panes, starts them from a one-shot `Opened` coordinator, starts the active tab before inactive tabs, uses owner-tab workspace resolution, skips already running/pending panes, aggregates failures, and cancels queued starts on close. |
| Update sample tests | Complete | `ZellijSampleHostTests` stubs seeded pane lifecycle delegates before `Show()`, proves visible fake startup removes overlays, proves inactive workspace panes use their owning workspace, proves failures do not block later panes, proves close cancels queued default starts, and keeps later `+ Pane` panes manual-start. |
| Update stale docs | Complete | Updated `samples/OpenCodeAvalonia.ZellijSampleHost/README.md`, root `README.md`, `docs/architecture/current-state.md`, and `docs/architecture/repo-map.md` for seeded auto-start and fake-delegate test behavior. |
| Validate implementation behavior | Complete | Focused Zellij tests, fast non-slow solution tests, whitespace check, conflict-marker scan, and stale-default-start wording scan were run; evidence is recorded below. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Auto-start scope | Avoid starting too many hidden sessions or leaving inactive defaults off | User confirmation only if implementation finds a materially new cost or constraint | The request and max-confidence review provide a safe default | Start all seeded panes across both sample workspaces | Defaulted by max-confidence review | Closed for planning | Implement all-seeded startup unless new implementation evidence changes risk. |
| Dynamic pane default | Avoid surprising behavior for `+ Pane` layout testing | User confirmation only if implementation finds a materially new usability constraint | The request targets default panes, not future dynamic panes | Keep newly added panes manual-start in this plan | Defaulted by max-confidence review | Closed for planning | Preserve manual-start for `+ Pane` unless user asks otherwise. |
| Manual visual acceptance | Confirm screenshot-level result after code changes | User/operator run or screenshot after implementation | Automated tests cannot prove subjective visual acceptance | Record manual smoke as not run if unavailable | Not supplied in this implementation turn | Not run; not used as automated validation proof | Coordinator/operator can run Windows visual smoke if screenshot-level acceptance is required. |

## Validation Evidence For This Planning Pass

- Passed: docs-only `git diff --check` returned no whitespace errors.
- Passed: anchored conflict-marker scan for edited Markdown returned no files using the available repository grep tool. Direct `rg` validation was blocked because `rg` is not installed in this environment.
- Passed: max-confidence review completed four read-only investigate/xhigh lanes; no subagent reported user-needed decisions or true blockers.
- Not applicable: product build/tests, because this planning pass changes only Markdown plan/index files and does not mutate product, sample, runtime, or test code.

## Validation Evidence For Implementation Pass

- Passed: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`42` passed, `0` failed).
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` (`468` passed, `0` failed across Core, Runtime, Controls, DebugHost, and ZellijSampleHost test projects).
- Passed: `git diff --check` returned no whitespace errors.
- Passed: anchored conflict-marker scan using the repository grep tool returned no matches for edited C#/Markdown/project files.
- Passed with non-stale findings: stale default-start wording scan found only historical plan records or unrelated visible-context wording outside current Zellij SampleHost docs/code.
- Not run: manual Windows visual smoke/screenshot acceptance.
- Not applicable: `Risk=RuntimeSidecar` slow tests, because this implementation stayed sample-local and did not change runtime routes, sidecar resolution, artifacts, or public control/runtime contracts.
