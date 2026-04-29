# Sample Host Live Diagnostics Plan

Date: 2026-04-29

## Problem

Repeated manual QA shows a live transcript/collapse failure that automated fake-server tests have not captured: tool preamble and tool rows render, the real final assistant answer streams, then a later refresh/collapse appears to replace that final answer with a duplicate tool preamble and leaves duplicate tool rows inside and outside `Working`.

The current debugging loop is guess-heavy because agents cannot inspect the running `SampleHost` state at the failure moment. The user originally proposed an in-app MCP server for live inspection, then selected `HTTP only first` as the first implementation target after the deep-dive confirmed that this assistant harness does not currently expose a direct MCP client attachment surface.

## Goal

Add a debug-only, read-only, local diagnostics surface to `samples/OpenCodeAvalonia.SampleHost` that can dump the live app/runtime/control state needed to diagnose transcript projection bugs from ordinary local HTTP or copied JSON.

The first implementation must make the failing state inspectable by this assistant without relying on MCP client availability. MCP can be layered later over the same diagnostic provider once the data contract is proven.

## Non-Goals

- Do not add mutating diagnostic operations.
- Do not submit prompts, execute shell commands, approve tools, reset sessions, restart the control, navigate sessions, open files, or mutate composer state through diagnostics.
- Do not make the debug server a stable product API or a host tool-control seam.
- Do not expose the server outside loopback.
- Do not require MCP client support for first closure.
- Do not add release-grade telemetry, remote diagnostics, CI publication, or auth beyond local development token gating in this slice.

## Deep-Dive Findings

### Runtime/Projection Bug Target

- Runtime live SSE, full `/message` refresh, and `/turns` refresh can race in ways that are hard to infer from a final screenshot.
- Existing regression tests missed at least two important live-state questions: whether stale live operational rows are preserved along with the streamed final answer, and whether `/turns` facts point at a pre-tool assistant message after a real final answer exists.
- The diagnostic surface must capture raw messages, work boundaries, projected rows, event/refresh history, and control sync history in one correlated snapshot.

### Transport

- `SampleHost` is an Avalonia `WinExe`, so stdio MCP is a poor fit for an already-running GUI app.
- A local HTTP JSON server is the most practical first transport because this assistant can consume normal HTTP/copyable JSON, while MCP client attachment is not guaranteed in the current harness.
- Future MCP should reuse the same diagnostic provider and DTOs rather than create a second diagnostic model.

### Placement

- Keep the server sample/debug owned. `SampleHost` is the proof/debug container, and this diagnostics surface exists to diagnose the sample/live control path.
- Add product-code diagnostic seams only where the sample host cannot otherwise capture needed runtime/control internals, and keep those seams internal/debug-only where possible.
- Avoid expanding the public host-facing `OpenCodeControl` contract unless a later decision promotes diagnostics beyond debug tooling.

## Architecture Decision

First target: **debug-only local HTTP JSON plus copy/export**, with MCP deferred.

Recommended shape:

- Add a non-packable helper project under `samples/OpenCodeAvalonia.SampleHost.Diagnostics` if the implementation is more than a few files.
- Reference the diagnostics helper from `samples/OpenCodeAvalonia.SampleHost` only for Debug builds or behind an explicit MSBuild/launch flag.
- Add a narrow diagnostic source adapter owned by `MainWindow` that can read sample host state and call control/runtime diagnostic snapshot seams.
- Add internal/debug-only diagnostic snapshot seams in `OpenCodeAvalonia.Controls` and `OpenCodeAvalonia.Runtime` only for state that cannot be obtained from existing public snapshot APIs.
- Use loopback HTTP only: bind to `127.0.0.1`, default to port `0`, show the selected endpoint and bearer token in the sample host debug log/status, and stop the server on host shutdown.

## Enablement UX

The server is disabled by default.

Enablement inputs:

- CLI flag: `--diagnostics-http true`
- Optional CLI flag: `--diagnostics-port <port>`, where omitted or `0` means random loopback port
- Optional CLI flag: `--diagnostics-token <token>`, where omitted means generate a random per-process token
- Optional environment override can be added only if useful for manual runs, for example `OPENCODE_AVALONIA_SAMPLE_DIAGNOSTICS_HTTP=1`

Sample host UI/logging:

- Existing host debug log records whether diagnostics are disabled, enabled, endpoint, and shutdown state.
- Add a small debug-only status line or button area only if needed for copy commands.
- Provide copyable examples for `Invoke-WebRequest` or `curl` with the bearer token.
- Add `Copy diagnostic JSON` as a fallback if local HTTP is unreachable from the agent harness.

## Endpoint Plan

All endpoints are read-only and require the per-process bearer token.

### `GET /debug/health`

Purpose: prove the listener is reachable.

Fields:

- `service`: `OpenCodeAvalonia.SampleHost.Diagnostics`
- `version`
- `startedAtUtc`
- `activeSessionId`
- `processId`
- `readOnly`: `true`

### `GET /debug/config`

Purpose: inspect diagnostics configuration without transcript content.

Fields:

- bind host and port
- token mode, without returning the token after startup unless explicitly requested by UI copy flow
- redaction defaults
- buffer sizes
- enabled endpoints

### `GET /debug/sample-host`

Purpose: dump sample host shell/debug state.

Query:

- `debugLogLimit`, default `100`, max `300`
- `includePaths`, default `false`

Fields:

- active session id
- control active session id
- workspace/storage path redacted unless requested
- autosave enabled
- host dialog routing enabled
- context byte count
- navigation back-stack count
- sample status text
- navigation status text
- debug log entries

### `GET /debug/session`

Purpose: normalized runtime/control session summary.

Fields:

- session id/title/state/status text
- capabilities summary, especially `SupportsAuthoritativeWorkBoundaries`
- message/tool/work-boundary counts
- pending approval/question ids only by default
- current model/variant/agent summary
- last error

### `GET /debug/messages`

Purpose: raw normalized `IOpenCodeSession.Messages` view.

Query:

- `includeText=false`
- `maxTextChars=240`
- `includeDiagnostics=true`
- `includeToolInputs=false`

Fields per message:

- index, id, role, created time, parent message id, finish reason, summary flag
- part list with type, text length/hash/optional preview, format, synthetic/compaction flags
- tool part details: call id, tool name, status, title, summary, output/error presence, input presence and optional preview
- diagnostics count and optional key/value diagnostics

### `GET /debug/work-boundaries`

Purpose: route-backed `/turns` fact view as consumed by OpenCodeAvalonia.

Fields:

- capability support flag
- each boundary work id/status/start/intermediate/compaction/final ids
- message presence and source indexes
- compaction-collapse facts when present
- projection eligibility/rejection reason if available

### `GET /debug/projection`

Purpose: exact control projection rows currently shown by the UI.

Fields:

- raw message id list before projection
- projected row id list after projection
- row index/id/role/synthetic kind/header state
- source message ids and hidden message ids
- block kinds and text length/hash/optional preview
- nested `Working` and `Compacted` row summaries
- projection decision records such as accepted boundary, hidden ids, skipped overlap, failed guard

### `GET /debug/events`

Purpose: event and refresh ordering.

Query:

- `since`
- `limit`, default `200`, max `1000`
- `includeRawPayload=false`
- `maxPayloadChars=1000`

Fields:

- runtime SSE history: sequence, timestamp, type, session match, action, message id, part id, queued refresh kind
- refresh history: sequence, queued kind, started/ended timestamps, status route result, message counts before/after, work-boundary counts before/after, turns route state
- control sync history: sequence, timestamp, scope, raw message count, projected row count

### `GET /debug/diagnostic-snapshot`

Purpose: one bundled bug-report payload for this exact issue.

Query:

- `includeText=false`
- `maxTextChars=240`
- `historyLimit=200`
- `includeToolInputs=false`
- `includePaths=false`

Fields:

- sample host state
- session summary
- raw messages
- work boundaries
- projection rows
- event/refresh/control histories
- redaction metadata
- capture sequence and timestamps

## Diagnostic Data Seams

### Runtime

Add bounded diagnostic history in `OpenCodeRuntimeSession`:

- SSE event history from `HandleServerSentEventAsync`
- refresh queue history from `QueueRefresh`
- refresh application history around `RefreshAllAsync`
- `/turns` route result history from `LoadAuthoritativeWorkBoundariesAsync`

Add a read-only diagnostic snapshot method or internal interface that returns copied arrays and does not call network refresh routes.

Implementation constraints:

- Do not expose raw provider credentials, HTTP headers, environment variables, or full process args.
- Do not hold runtime locks while awaiting UI dispatcher work.
- Keep buffers bounded, likely 500 runtime events and 300 refresh records.

### Control

Add control/view-model projection diagnostics:

- Store last raw message ids, projected row ids, projection decisions, and render options during `SyncMessages`.
- Export current `Messages` rows and nested disclosure summaries from the Avalonia UI thread.
- Use internal/debug-only access rather than a stable public API when feasible.

Implementation constraints:

- Read `ObservableCollection` and view-model state only on `Dispatcher.UIThread`.
- Do not change rendering semantics to support diagnostics.
- Do not rely on brittle visual-tree scraping for core facts; use visual-tree summary only as a secondary layout check if needed.

### Sample Host

Add a sample-owned diagnostic source that combines:

- `MainWindow` state and debug log
- `OpenCodeControl.ActiveSessionId`
- control diagnostic snapshot
- endpoint/server lifecycle state

Implementation constraints:

- Existing debug log remains bounded.
- Diagnostics server lifecycle stops during host close.
- Diagnostics enablement must not change startup/session behavior.

## Redaction Policy

Defaults:

- `includeText=false`
- `includeToolInputs=false`
- `includePaths=false`
- no raw SSE payloads by default

When text is excluded, include:

- character count
- stable short hash prefix
- optional part type and format

When text is included:

- truncate to `maxTextChars`
- include truncation metadata

Never include:

- provider credentials
- environment variables
- HTTP authorization headers
- global config contents
- arbitrary file contents beyond already-visible transcript text
- write/mutation action endpoints

## Implementation Work Plan

| Step | Owner | File scope | Deliverable | Verification | Blocker | Done when | Manual decision/resource need | Bypass/fallback | User confirmation state |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | Coordinator | `plans/`, docs | Land this structured plan | Plan commit | None | Plan committed locally | First target selection | `HTTP only first` selected | Accepted |
| 2 | Implementation agent | `samples/OpenCodeAvalonia.SampleHost` | Parse diagnostics flags and show disabled/enabled state | SampleHost settings tests passed | None | Disabled by default, opt-in works | None | None | Not needed |
| 3 | Implementation agent | `src/OpenCodeAvalonia.Runtime` | Add bounded read-only runtime event/refresh diagnostic history | Runtime targeted diagnostics test passed | None | Histories capture SSE, refresh, and turns facts without network calls from snapshot export | None | None | Not needed |
| 4 | Implementation agent | `src/OpenCodeAvalonia.Controls` | Add internal/debug-only projection snapshot seam | Control targeted projection test passed | None | Snapshot shows raw/projected/nested row facts | None | None | Not needed |
| 5 | Implementation agent | `samples/OpenCodeAvalonia.SampleHost` | Add loopback HTTP server with token auth and read-only endpoints | Endpoint/auth tests passed | None | Endpoints return bounded redacted DTOs | None | Copy JSON fallback if HTTP blocked | Not needed |
| 6 | Implementation agent | `samples/OpenCodeAvalonia.SampleHost` | Add copy diagnostic JSON fallback UX | Build and sample diagnostics tests passed | None | User can hand one JSON blob to agent if HTTP is unreachable | None | Required fallback implemented | Not needed |
| 7 | Implementation agent | `docs/architecture/current-state.md`, `docs/architecture/repo-map.md`, `docs/reference/control-contract.md`, `docs/playbooks/sample-host-live-diagnostics.md` | Document debug-only diagnostics and non-product boundary | Docs updated; solution build passed | None | Docs say sample-only, read-only, disabled by default | None | None | Not needed |
| 8 | Implementation agent | tests | Full validation | Targeted tests, solution build, and fast suite passed | None for implementation slice | Automated validation passes | Manual live HTTP call for real failing turn is next-use scope | Copy/export fallback | Not required for implementation completion |

## Implementation Record

Status: implemented on local task branch.

Implemented files:

- `samples/OpenCodeAvalonia.SampleHost/SampleHostSettings.cs`: parses `--diagnostics-http`, `--diagnostics-port`, and `--diagnostics-token`; diagnostics remain disabled by default.
- `samples/OpenCodeAvalonia.SampleHost/SampleHostDiagnostics.cs`: sample-owned `HttpListener` loopback server with bearer-token auth, GET-only/read-only routing, redacted snapshot DTOs, random-port default, and endpoint routing.
- `samples/OpenCodeAvalonia.SampleHost/MainWindow.axaml` and `.cs`: starts/stops diagnostics when opted in, logs endpoint/token/example, captures sample-host state, and adds `Copy diagnostic JSON` fallback.
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeDiagnostics.cs` and `OpenCodeRuntimeSession.cs`: bounded internal event/refresh/turns history and a non-refreshing diagnostic export method.
- `src/OpenCodeAvalonia.Controls/OpenCodeControlDiagnostics.cs`, `OpenCodeControl.Diagnostics.cs`, and `OpenCodeControlViewModel.cs`: friend-only/internal diagnostic snapshot over session summary, raw normalized messages, work boundaries, projection rows, projection decisions, nested row summaries, and runtime history.
- `docs/playbooks/sample-host-live-diagnostics.md`: operator usage and redaction guidance.

Transport closure:

- First slice is HTTP/copy JSON only.
- MCP remains future adapter work over the same diagnostic provider/DTO shape.

Security and boundary closure:

- Server binds to `127.0.0.1` only.
- Server requires a bearer token for every endpoint, including `/debug/health`.
- Server rejects non-GET methods with `405`.
- Server does not expose mutating operations.
- Snapshot defaults redact transcript text, tool inputs, paths, and raw SSE payloads.
- Exported diagnostic JSON redacts the bearer token from sample-host debug-log entries.
- The control/runtime seams are internal/friend-only and documented as debug/proof aids, not stable host-facing APIs.

## Validation Plan

Automated validation after implementation:

- Passed: `dotnet test "tests/OpenCodeAvalonia.SampleHost.Tests/OpenCodeAvalonia.SampleHost.Tests.csproj" --filter "FullyQualifiedName~Diagnostics"`
- Passed: `dotnet test "tests/OpenCodeAvalonia.SampleHost.Tests/OpenCodeAvalonia.SampleHost.Tests.csproj" --filter "FullyQualifiedName~DiagnosticsLogExportRedactsBearerToken"`
- Passed: `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~DiagnosticsCaptureSseRefreshAndTurnsHistoryWithoutRawPayloadByDefault"`
- Passed: `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~TranscriptCollapsesCompletedRuntimeWorkBoundaryToWorkingRow"`
- Passed: `dotnet build "OpenCodeAvalonia.sln"`
- Passed: `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow"`

Validation nuance:

- An initial parallel targeted-test attempt hit .NET build-output file locks between simultaneous test processes. The same targeted tests were then rerun sequentially and passed, so the lock is recorded as a test-runner concurrency nuance rather than a product failure.
- A post-hardening fast-suite run hit an `Avalonia.Headless` dispose `NullReferenceException` in `HostOwnedNavigationUsesExistingSessionResetRestartAndSingleControl`; the exact failed test then passed, and a subsequent full `Speed!=Slow` suite also passed.

Manual validation after implementation:

- Run `dotnet run --project samples/OpenCodeAvalonia.SampleHost -- --diagnostics-http true`.
- Confirm the debug log prints the endpoint and token.
- Call `/debug/health`, `/debug/session`, `/debug/messages`, `/debug/work-boundaries`, `/debug/projection`, `/debug/events`, and `/debug/diagnostic-snapshot` with the token.
- Reproduce the duplicate-output issue and capture `/debug/diagnostic-snapshot?includeText=true&includeToolInputs=false&historyLimit=300`.
- If local HTTP is not reachable by the agent harness, use `Copy diagnostic JSON` and paste the resulting JSON.

## Future MCP Layer

After HTTP/copy diagnostics prove the DTOs and capture the failing live state, add MCP only as an adapter over the same diagnostic provider.

Future MCP mapping:

- Tool `oca.diagnostics.snapshot` maps to `/debug/diagnostic-snapshot`.
- Tool `oca.diagnostics.raw_session_messages` maps to `/debug/messages`.
- Tool `oca.diagnostics.work_boundaries` maps to `/debug/work-boundaries`.
- Tool `oca.diagnostics.projection_rows` maps to `/debug/projection`.
- Tool `oca.diagnostics.event_refresh_history` maps to `/debug/events`.
- Resource `opencodeavalonia://session/current` maps to `/debug/session`.

Future MCP transport decision:

- Prefer loopback HTTP-compatible MCP transport for an already-running GUI app.
- Avoid stdio unless building a separate companion console process.
- Revisit only after confirming which MCP client/harness will attach.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| First transport target | Avoid implementing an MCP-only path that this assistant cannot consume | User choice between HTTP+MCP, MCP-only, or HTTP-only first | Current assistant harness does not expose an MCP client attachment tool | Implement HTTP-only first, keep MCP as future adapter | Accepted: user selected `HTTP only first` | Resolved | HTTP-only diagnostics implemented |
| Live failing-turn capture | Prove the diagnostics surface captures the user's exact duplicate/collapse failure | User must run SampleHost, reproduce the live issue, and capture `/debug/diagnostic-snapshot?includeText=true&includeToolInputs=false&historyLimit=300` or use copy fallback | Agent cannot reproduce the provider/manual live failure without the user's running provider-side scenario | Automated fake-server and endpoint tests prove shape/security/redaction; copy/export fallback is available | Not required for this implementation slice | Explicitly out of scope for implementation completion; next diagnostic-use step | After merge/run, capture the live diagnostic snapshot for root-cause analysis |

## Confidence Gate

Implementation confidence for the **HTTP-only first diagnostic plan** is 100% after the user-selected transport target because:

- The data needed to debug the live failure is known: raw messages, work boundaries, projection rows, and event/refresh/control histories.
- Current code has clear seams for runtime state, control projection state, and sample host state.
- The first transport is reachable by ordinary local HTTP/copy workflows rather than depending on unavailable MCP client tooling.
- The plan keeps diagnostics sample/debug-owned and read-only, preserving the product boundary.
- Remaining uncertainty is live bug content, not diagnostic architecture; the diagnostic surface exists to capture that content.
