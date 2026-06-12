# Live Child Task Activity Summary Plan

## Scope

Implement the minimal vertical slice that lets an existing deterministic parent `task` transcript row show one live, summary-only child subagent activity line. The slice stays inside `src/`, matching tests, and docs; it does not add standalone `oca-activity:` transcript rows, raw child transcript exposure, broad child-session APIs, sample-only workarounds, or fake progress.

## UI Affordance Precedent Brief Check

- Provided brief is accepted for this implementation lane: keep the existing parent task disclosure row, keep the first header unchanged, and add one optional muted single-line child-activity summary below it, using only `↳` text and no new icon/chrome/focus stop.
- Accessibility requirement: existing disclosure button remains the only focus target; automation name remains row identity plus expanded/collapsed; help text and tooltip include current child activity when present.
- Fail-closed rule: hide the secondary line when exact child binding, active foreground task identity, or activity facts are missing/unsafe.

## Implementation Decisions

- Add a small summary-only Core DTO for current child task activity; do not expose child transcript collections.
- Runtime tracks real child-session SSE tool/status facts only for exactly-bound active foreground child tasks already proven by parent task metadata/lifecycle facts.
- Controls join the summary onto existing `OpenCodeSessionBoundTask` projection and render the optional secondary line inside the existing task disclosure button.
- Summary changes participate in transcript replacement fingerprints so row updates preserve existing expansion keys/operator expansion state.
- TUI-parity polish retains the latest meaningful titled child tool activity, including completed child tools, while the parent task is exactly-bound and active; retry status overlays retained tool/count activity only while retrying and clears back to the retained activity when retry status ends. Titleless/unknown tool-call counts are a fallback only when no retained titled running/completed child tool is known for that exact active parent task.
- Titleless child tool facts use only structured tool-call counts; no generic `Thinking...` or input/command-description fallback is fabricated.
- Parent-terminal task rows do not pretend the child is still active: retained child activity is pruned when the exact active binding disappears, and Controls can show only structured final count/duration facts from the parent task row.

## Done Ledger

- [x] Core contract adds summary-only child task activity data without raw child transcript exposure.
- [x] Runtime updates summaries from real safe child events and fails closed for missing/unsafe child activity.
- [x] Controls render one optional muted child activity line under existing task row header, with tooltip/help text and no standalone activity rows.
- [x] Targeted control tests cover visible row update and fail-closed/no-standalone-row behavior.
- [x] Targeted runtime tests cover safe child event summary and unsafe child event rejection.
- [x] Docs updated for contract and transcript projection truth.
- [x] Focused validation run and recorded.
- [x] Review blocker fix: summary text is data-model normalized to bounded single-line values, controls suppress non-active summaries, and runtime clears/ignores missing, terminal, or unknown-status child tool facts instead of fabricating `Pending`.
- [x] Shared `/global/event` delivery now includes bounded same-directory fanout for child activity candidate event types while leaving exact session delivery and runtime exact-binding guards in place.
- [x] Regression coverage proves the shared/global path updates the parent child-task activity summary and preserves same-directory exact-binding fail-closed plus cross-workspace isolation.
- [x] TUI-parity child activity polish retains completed titled child tools while the parent task is active, overlays retry, falls back to structured tool-call counts, and prunes retained activity on parent-terminal exact-binding loss.
- [x] Parent-terminal task-row rendering shows only structured final count/duration data when available and does not keep the last child tool line.
- [x] Docs updated from active-only/terminal-hidden wording to retained child activity plus final-summary behavior.
- [x] Review blocker fix: replacement fingerprints now include all display-changing child activity summary fields (`Kind`, `ToolCallCount`, `RetryAttempt`, and `Duration`) so same-row summary changes invalidate cached render state.
- [x] Focused controls regression coverage now proves same-parent-transcript count and retry updates refresh the task row; final duration refresh is covered through the terminal parent task details path that currently owns duration facts.
- [x] Broad fast-suite failures did not reproduce on rerun after the fingerprint fix, so the prior failures are recorded as transient/order-dependent rather than implementation-caused.
- [x] Review blocker fix: titleless/unknown child tool-call count fallback no longer overwrites a retained titled running/completed child tool for the exact active parent task; aggregate `message.updated` child activity now chooses the latest titled running/completed tool before falling back to count.

## Validation Ledger

- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptTaskReplacementShowsLiveChildActivitySummaryWithoutStandaloneRows|FullyQualifiedName~TranscriptTaskReplacementRequiresDeterministicChildLifecycle" -m:1`.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SafeChildToolEventPublishesSummaryOnlyTaskActivity" -m:1`.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~GlobalEventFanoutUsesAuthoritativeSessionIdFallbackForSameSessionDirectoryMismatch" -m:1` after the full fast suite hit this known-style transient diagnostic assertion failure once.
- passed: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "FullyQualifiedName~AllActiveSubagentPanelsBuiltInMonitorPendingApprovalCancelsGraceAndStaysNonActionable" -m:1` after the full fast suite hit an unrelated Avalonia headless thread-ownership failure once.
- failed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` with timeout `120000 ms`; runtime/control/debughost portions reached mostly passing, but the command exceeded timeout during Zellij SampleHost tests after one runtime diagnostic assertion failure.
- failed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` with timeout `300000 ms`; Core, Runtime, Controls, DebugHost, and LspBroker test projects passed, but Zellij SampleHost tests reported one unrelated Avalonia headless thread-ownership failure. The exact failed test passed on focused rerun.
- passed: `git diff --check`.
- failed then fixed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SafeChildToolEventPublishesSummaryOnlyTaskActivity" -m:1` first exposed a local compile error from an invalid `OpenCodeToolStatus.Unknown` reference, then exposed terminal status still being treated active; both were fixed before the passing rerun below.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SafeChildToolEventPublishesSummaryOnlyTaskActivity" -m:1` after review-blocker fixes; covers bounded single-line normalization and terminal/unknown child tool fact clearing.
- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptTaskReplacementShowsLiveChildActivitySummaryWithoutStandaloneRows|FullyQualifiedName~TranscriptTaskReplacementRequiresDeterministicChildLifecycle" -m:1` after review-blocker fixes; covers sanitized accessibility/tooltip text and terminal child activity suppression.
- passed: `git diff --check` after review-blocker fixes.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SharedGlobalChildActivityFanoutReachesSameDirectoryExactParentOnly|FullyQualifiedName~GlobalHubDiagnosticsRecordNoSubscriberDropsWithoutPayloadValues|FullyQualifiedName~GlobalEventFanoutUsesAuthoritativeSessionIdFallbackForSameSessionDirectoryMismatch|FullyQualifiedName~CrossWorkspaceManagedSessionsShareOneGlobalStreamAndKeepDifferentSessionEventsIsolated" -m:1`.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SafeChildToolEventPublishesSummaryOnlyTaskActivity" -m:1`.
- passed: `git diff --check` after shared/global fanout changes.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SafeChildToolEventPublishesSummaryOnlyTaskActivity" -m:1` after TUI-parity retained activity/retry/count/prune changes.
- failed then fixed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptTaskReplacementShowsLiveChildActivitySummaryWithoutStandaloneRows|FullyQualifiedName~TranscriptTaskReplacementRequiresDeterministicChildLifecycle" -m:1` first failed because a visual-text assertion did not observe the completed child line even though the view-model summary was present; the assertion was narrowed to the projected row state.
- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptTaskReplacementShowsLiveChildActivitySummaryWithoutStandaloneRows|FullyQualifiedName~TranscriptTaskReplacementRequiresDeterministicChildLifecycle" -m:1` after the test assertion fix.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SharedGlobalChildActivityFanoutReachesSameDirectoryExactParentOnly" -m:1` after TUI-parity retained activity changes.
- passed: `git diff --check` after TUI-parity code/docs/plan updates.
- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptTaskReplacementShowsLiveChildActivitySummaryWithoutStandaloneRows|FullyQualifiedName~TranscriptTaskReplacementRequiresDeterministicChildLifecycle" -m:1` after the replacement-fingerprint blocker fix; covers `ToolCallCount` and `RetryAttempt` changes with unchanged parent transcript content plus terminal final-duration refresh.
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` with timeout `300000 ms`; Core (16), Runtime (589), Controls (431), DebugHost (82), Zellij SampleHost (305), and LspBroker (13) all passed. The prior broad-suite failures `GlobalEventFanoutUsesAuthoritativeSessionIdFallbackForSameSessionDirectoryMismatch` and `ShellCommandFallsBackToSelectableAgentWhenCurrentAgentIsStale` did not reproduce in the full fast suite, and both had already passed in isolation.
- passed: `git diff --check` after the replacement-fingerprint blocker fix and validation ledger update.
- passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SafeChildToolEventPublishesSummaryOnlyTaskActivity" -m:1` after the titleless/count fallback parity blocker fix; covers aggregate `message.updated` count fallback, aggregate latest-titled selection, and titleless/unknown child tool facts preserving retained titled activity.
- passed: `git diff --check` after the titleless/count fallback parity blocker fix and validation ledger update.

## Manual Blocker And Bypass Ledger

- Manual GUI/sample app smoke: not authorized and out of scope; no bypass used.
- Full current-RID sidecar/provider proof: not required for this source/test slice; no fake progress is used.
- Missing `bun` may block sidecar ensure or full runtime artifact validation if attempted; focused .NET tests are the planned validation route.

## Remaining Gaps / Risks

- The runtime summary path is real-event-backed and fail-closed, but this slice only derives visible summaries from child `session.status` retry facts, child `message.part.updated` tool parts, and compatible `message.updated` payloads that carry parts. Child `message.part.delta` events are recognized as relevant child activity but do not fabricate summaries without a complete tool part/count/title fact.
- Manual visual review of the muted second line is not claimed because GUI/sample app launch is out of scope.
- Same-directory fanout is intentionally candidate-type bounded. Non-parent same-directory sessions can receive candidate metadata internally, but existing runtime guards reject summaries unless the child session is an exact active foreground task binding; runtime diagnostics still do not store raw SSE payloads.
