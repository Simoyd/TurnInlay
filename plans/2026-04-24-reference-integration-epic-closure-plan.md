# 2026-04-24 Reference Integration Epic Closure Plan

## Status
Completed

## Why This Plan Exists
The Reference Integration Slice is already past the vague design stage. The barebones sample host exists, the reusable control is stable enough for baseline usage, automated sample-host coverage exists, and the user has already been doing manual smoke by finding and reporting real control issues.

This plan reduces the remaining epic to one bounded closure pass instead of another round of open-ended discovery.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/architecture/repo-map.md`
- `docs/reference/control-contract.md`
- `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md`
- `plans/2026-04-23-reference-integration-slice-design-plan.md`
- current `samples/OpenCodeAvalonia.SampleHost`
- current `tests/OpenCodeAvalonia.SampleHost.Tests`

## Current Reality
- `samples/OpenCodeAvalonia.SampleHost` is landed as a runnable debug container over one `OpenCodeControl`.
- The sample uses the supported black-box startup path only and does not set the preview/deferred host-provided `Session` path.
- The sample already owns workspace path input, optional storage root, autosave opt-in configuration, startup model preference, and a host debug log.
- Deterministic sample-host tests cover composition, black-box configuration mapping, default workspace/model behavior, argument parsing, and external-open delegation.
- The user has already been smoke-testing the control through the sample and feeding issues back into focused fixes.
- Interactive save/restore/autosave smoke is intentionally not a blocker for this epic; runtime-owned persistence is already covered by runtime tests, and the user expects to revisit save/restore more seriously during later layout/Zellij work.
- The concrete mismatch to close is the sample's approval/question story: current text and older plan language imply `HostBridge` handles approvals/questions by default, while the current product contract correctly makes composer-contained approvals/questions the default and `HostBridge` routing opt-in through `RoutePendingRequestsToHostBridge`.
- `samples/OpenCodeAvalonia.SampleOrchestration` is rejected by the 2026-05-02 decision; repeated product-worthy sample integration glue belongs under `src/`, while sample-shell/demo convenience stays inside sample host projects.

## Confidence Questions And Defaults
These are the questions needed to bring the epic to 100% confidence. Unless the user explicitly changes one, use the default answer here.

| Question | Default answer for closure |
| --- | --- |
| Should the sample route approvals/questions to host dialogs by default? | No. Keep composer-contained approvals/questions as the default. Add a visible sample opt-in toggle for host-bridge dialogs. |
| Should external opens keep using `HostBridge`? | Yes. External opens are the real host-owned policy seam in the sample and should stay delegated through `HostBridge.OpenExternalAsync(...)`. |
| Is interactive autosave/save/restore smoke required before this epic closes? | No. Keep autosave config mapping in the sample, rely on existing runtime persistence tests for this epic, and defer deeper save/restore UX validation to the later layout/Zellij phase. |
| Should `OpenCodeAvalonia.SampleOrchestration` be created now? | No. It is rejected by the 2026-05-02 decision. Do not create an empty, speculative, or repeated-glue helper project. |
| Should Zellij-style layout land in this epic? | No. Treat layout/Zellij as the next sample/reference evolution, not a condition for closing the current debug-container slice. |
| Should snapshot import/export buttons or a richer diagnostics side panel be added now? | No, unless the implementation pass finds a concrete smoke/debug blocker. Do not add them just because they were once listed as possible follow-ups. |
| Does the epic require more open-ended manual smoke? | No. Treat user-reported smoke issues to date as the interactive smoke input. The closure agent should run deterministic build/test validation and only ask for manual action if a new blocker appears. |
| Should any host tool override/control mediation be introduced? | No. Built-in OpenCode tool execution remains runtime-owned in v1; the sample only shows tool activity visibility. |

## Closure Scope
The implementation agent should do exactly this unless a direct blocker appears.

1. Add a sample-host approval/question routing toggle.
2. Default the toggle off so composer-contained approvals/questions remain the normal product demonstration.
3. When the toggle is on, set `OpenCodeControl.RoutePendingRequestsToHostBridge = true` before `StartAsync()`.
4. Keep `HostBridge` assigned regardless of the toggle because external opens still flow through it.
5. Update sample host copy to state the distinction clearly: external opens are delegated to `HostBridge`; approvals/questions stay in the control unless the host-dialog toggle is enabled.
6. Disable the new toggle with the rest of the startup configuration while the control is running.
7. Add focused sample-host test coverage for the default off state and the opt-in true mapping.
8. Update durable docs so the Reference Integration Slice no longer says host-bridge dialogs are the default approval/question path.
9. Run validation and commit the completed work to the task branch.

## Out Of Scope
- creating `samples/OpenCodeAvalonia.SampleOrchestration`
- Zellij layout implementation
- polished ADE shell work
- multi-session management
- embedded editor, browser, terminal, or file viewer surfaces
- host tool override/control mediation
- release packaging, CI, `dotnet pack`, sidecar integrity/signature verification, or cross-platform release matrix work
- deep autosave/save/restore UX beyond preserving the existing sample configuration mapping
- snapshot import/export UI unless a concrete new smoke blocker demands it

## Expected File Scope
- `samples/OpenCodeAvalonia.SampleHost/MainWindow.axaml`
- `samples/OpenCodeAvalonia.SampleHost/MainWindow.axaml.cs`
- `tests/OpenCodeAvalonia.SampleHost.Tests/SampleHostTests.cs`
- `README.md` if sample wording needs correction
- `docs/architecture/current-state.md`
- `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md`
- `plans/2026-04-23-reference-integration-slice-design-plan.md`
- this plan

## Acceptance Criteria
- The sample host visibly communicates that it is a debug container, not an ADE shell.
- The sample host visibly communicates that external opens go through `HostBridge`.
- The sample host visibly communicates that approvals/questions use built-in composer UI by default and host dialogs only when the sample opt-in is enabled.
- `TryConfigureControlForStart(...)` sets `RoutePendingRequestsToHostBridge` from the sample toggle before startup.
- Automated sample-host tests prove both the default composer-contained approval/question route and the opt-in host-bridge route.
- No new sample orchestration project is created.
- No Zellij/layout code is added.
- No host tool override/control seam is added.
- Docs identify this closure as the final Reference Integration Slice pass and identify layout/Zellij plus deeper save/restore UX as later work.
- `dotnet build OpenCodeAvalonia.sln` passes.
- `dotnet test OpenCodeAvalonia.sln` passes, or any validation blocker is exact and non-ambiguous.

## Validation Notes
If `dotnet test OpenCodeAvalonia.sln` is blocked by a locked sample-host build artifact, identify the locking process. Do not kill an unrelated user process without authorization. If the process is clearly an agent-owned sample-host smoke process from the current task worktree, stop it and rerun validation; otherwise report the lock as the blocker.

## Done When
- The sample host contract story matches the current product contract.
- The automated sample-host coverage proves the route mapping.
- The docs stop carrying stale language that host dialogs are the default approval/question path.
- The task branch has a local commit with the finished closure pass.
- The next active epic can honestly become layout/Zellij sample evolution or final release-readiness, depending on user priority.

## Implementation Results
- Added a visible `Host approval dialogs` startup toggle to `samples/OpenCodeAvalonia.SampleHost`; it defaults off.
- `TryConfigureControlForStart(...)` now always keeps `HostBridge` assigned for external opens and maps `OpenCodeControl.RoutePendingRequestsToHostBridge` from the toggle before `StartAsync()`.
- The startup configuration toggle is disabled with the rest of the sample configuration while the control is running.
- Sample-host copy now states that external opens are delegated through `HostBridge`, while approvals/questions stay composer-contained unless the toggle is enabled.
- Focused sample-host tests now prove both default composer-contained routing and explicit opt-in host-dialog routing without starting a live runtime.
- No `OpenCodeAvalonia.SampleOrchestration` project, Zellij/layout code, snapshot UI, release packaging, or host tool override/control seam was added.

## Validation Results
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln` passed.

## Agent Handoff Prompt
Use this prompt for the implementation agent that closes the epic:

```text
Read AGENTS.md first. Then read docs/architecture/current-state.md, docs/architecture/product-boundary.md, docs/architecture/repo-map.md, docs/reference/control-contract.md, plans/2026-04-22-post-workpiece-3-rebaseline-plan.md, plans/2026-04-23-reference-integration-slice-design-plan.md, and plans/2026-04-24-reference-integration-epic-closure-plan.md.

Use this thread's exclusive task worktree, or create one under C:\Users\operator\source\repos\worktrees from fetched origin/dev if the thread has none. Do not edit the protected root checkout, another worktree, main, or dev directly.

Finish the Reference Integration Slice closure pass. The work is intentionally narrow: update the sample host so approval/question routing to HostBridge is an explicit opt-in toggle defaulting off, keep external opens delegated through HostBridge, update sample copy and tests to prove the mapping, and update durable docs/plans so the sample no longer implies host dialogs are the default approval/question path.

Do not create SampleOrchestration, do not add Zellij/layout code, do not add snapshot UI unless a concrete blocker requires it, do not add host tool override/control mediation, and do not start release packaging/CI work.

Run dotnet build OpenCodeAvalonia.sln and dotnet test OpenCodeAvalonia.sln. If validation is blocked, document the exact blocker. Commit the completed work locally to the task branch and do not push unless explicitly asked.
```
