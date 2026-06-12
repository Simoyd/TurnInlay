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

## Manual Blocker And Bypass Ledger

- Manual GUI/sample app smoke: not authorized and out of scope; no bypass used.
- Full current-RID sidecar/provider proof: not required for this source/test slice; no fake progress is used.
- Missing `bun` may block sidecar ensure or full runtime artifact validation if attempted; focused .NET tests are the planned validation route.

## Remaining Gaps / Risks

- The runtime summary path is real-event-backed and fail-closed, but this slice only derives visible summaries from child `message.part.updated` tool parts and compatible `message.updated` payloads that carry parts. Child `message.part.delta` events are recognized as relevant child activity but do not fabricate summaries without a complete tool part/title fact.
- Manual visual review of the muted second line is not claimed because GUI/sample app launch is out of scope.
- Same-directory fanout is intentionally candidate-type bounded. Non-parent same-directory sessions can receive candidate metadata internally, but existing runtime guards reject summaries unless the child session is an exact active foreground task binding; runtime diagnostics still do not store raw SSE payloads.
