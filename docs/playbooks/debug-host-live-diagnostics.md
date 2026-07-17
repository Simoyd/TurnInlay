# Debug Host Live Diagnostics

Use this playbook to inspect the live `DebugHost` debug/proof app when transcript projection, collapse, refresh ordering, or runtime event state cannot be diagnosed from screenshots or automated fake-server tests alone. A WSL agent may use the WSL-native command below only when the user explicitly authorizes that exact app launch. The Windows launcher is an operator-owned reference for a separate Windows-native context and is never run through WSL interop.

## Scope

- This is a debug-only `DebugHost` surface, not a stable product API.
- The listener is disabled by default.
- The listener binds only to `127.0.0.1`.
- Endpoints are read-only and require a bearer token.
- Task-truth diagnostics are purpose-built, no-text, no-raw-ID exports for child task/session join failures; they do not wrap the general `DebugHostDiagnosticSnapshot` or `OpenCodeControlDiagnosticSnapshot` DTOs.
- MCP is not implemented in this slice; future MCP should wrap the same diagnostic provider and DTOs.

## Enable

```bash
dotnet run --project samples/OpenCodeAvalonia.DebugHost -- --workspace "<path-to-workspace>" --diagnostics-http true
```

From Windows PowerShell against the WSL checkout, use the repo launcher so UNC mapping and diagnostics defaults are handled consistently:

```powershell
& "\\wsl.localhost\Ubuntu-24.04\home\operator\source\repos\OpenCodeAvalonia\debug-windows.cmd" --workspace "<path-to-workspace>"
```

Launching DebugHost is side-effecting. In Debug builds it can initialize/verify `upstream/opencode`, build/cache the current-RID dev sidecar under ignored repo-local artifacts, copy app-local runtime assets, write .NET artifacts under `%TEMP%\OpenCodeAvalonia\dotnet-artifacts\<checkout-key>\debug-windows` when launched through `debug-windows.cmd`, and open a window on the operator's desktop. A WSL-native launch requires exact user authorization. The operator must run Windows launch commands from a separate Windows-native context; a WSL agent does not run, probe, wrap, or troubleshoot those commands by trial and reports the operator checkpoint as `not run` or `blocked`.

The current DebugHost launcher resolves `%TEMP%\OpenCodeAvalonia\dotnet-artifacts\<checkout-key>\debug-windows` and verifies its `.checkout-root` identity stamp before build or launch. The checkout-scoped root is required evidence that a task-worktree UI did not load protected-root or another worktree's compiled AXAML.

Optional flags:

- `--diagnostics-port <port>`: try that fixed loopback port first; if binding fails, DebugHost retries a bounded set of random free loopback ports and logs the selected fallback endpoint. Omitted or `0` chooses random loopback ports.
- `--diagnostics-token <token>`: use a known token; omitted generates a random per-process token.

When DebugHost diagnostics HTTP is enabled, DebugHost also enables the internal upstream stream-diagnostics gate for sidecar launches by setting `OPENCODE_AVALONIA_STREAM_DIAGNOSTICS=1` in the DebugHost process before the control starts. Normal runtime hosts do not set that gate by default.

The built-in sidecar lease identity includes the stream-diagnostics enabled state and schema marker so a diagnostics run cannot silently reuse a non-diagnostic sidecar process.

The DebugHost debug log prints the endpoint, token, a general diagnostics `Invoke-WebRequest` example, and a task-truth `Invoke-WebRequest` example when the listener starts. The listener is debug-only, read-only, loopback-bound, and token-gated. Exported diagnostic JSON redacts that token from copied or served debug-log entries, and known path-bearing debug-log fields are redacted from structured log metadata unless `includePaths=true` is explicitly requested.

## Discover The Active Endpoint

Discovery follows the launch context; do not cross from WSL into Windows temp storage or process state.

### Authorized WSL-Native Launch

After exact authorization for a WSL-native DebugHost launch, a WSL agent may read only the Linux locator written under `Path.GetTempPath()`, for example:

```text
/tmp/OpenCodeAvalonia/debug-host-diagnostics.json
```

The WSL-native discovery flow is:

1. Read that Linux locator if it exists.
2. Verify `processId` belongs to a native running DebugHost process when practical.
3. Call `healthUrl` with `Authorization: Bearer <token>` through an already-installed WSL-native HTTP client and require HTTP `200` before using the endpoint.
4. Use `snapshotUrl` or `diagnosticWindowsLatestUrl` from the locator instead of assuming port `51234`. Use `taskTruthLatestUrl` or `taskTruthExportUrl` for child-task join failures rather than the general snapshot URL.
5. If the locator is missing, stale, invalid, the native HTTP client is unavailable, or the health check fails, report the route as `blocked` or ask the operator for a sanitized DebugHost export. Do not install tooling or fall back to Windows.

### Windows-Native Operator Launch

For a DebugHost launched through `debug-windows.cmd`, the Windows-native operator reads the locator at:

```text
%TEMP%\OpenCodeAvalonia\debug-host-diagnostics.json
```

The operator verifies the Windows process and `healthUrl`, uses the locator URLs for capture, and supplies a sanitized export or copied JSON when agent analysis is needed. A WSL agent never maps Windows temp storage, probes the Windows process, invokes a Windows HTTP client, or treats the Windows locator as WSL-readable state.

The locator is debug-only per-user temp state. It includes `processId`, `startedAtUtc`, `endpoint`, `healthUrl`, `snapshotUrl`, `diagnosticWindowsLatestUrl`, `taskTruthLatestUrl`, `taskTruthExportUrl`, `tokenMode`, `token`, `configuredPort`, `selectedPort`, and `fallbackUsed`. The bearer token is intentionally present only in this locator for same-native-context authentication; do not paste or store the locator as normal exported diagnostics, and do not pass a Windows locator/token to a WSL agent.

DebugHost deletes the locator on clean diagnostics server stop only when the file still matches the current process and endpoint. Stale locators can remain after crashes; the actor performing discovery must treat `processId` and `/debug/health` as the freshness checks within that same native context.

## Endpoints

- `GET /debug/health`
- `GET /debug/config`
- `GET /debug/host`
- `GET /debug/session`
- `GET /debug/messages`
- `GET /debug/work-boundaries`
- `GET /debug/projection`
- `GET /debug/events`
- `GET /debug/diagnostic-snapshot`
- `GET /debug/diagnostic-windows`
- `GET /debug/diagnostic-windows/export`
- `GET /debug/diagnostic-windows/latest`
- `GET /debug/diagnostic-windows/current`
- `GET /debug/diagnostic-windows/{windowId}`
- `GET /debug/task-truth/latest`
- `GET /debug/task-truth/export`

Authorized WSL-native example, only when native `curl` is already installed:

```bash
curl --fail --header 'Authorization: Bearer <token>' 'http://127.0.0.1:<port>/debug/diagnostic-snapshot?includeText=true&includeToolInputs=false&historyLimit=300'
```

Windows-native operator example:

```powershell
Invoke-WebRequest -Headers @{Authorization='Bearer <token>'} 'http://127.0.0.1:<port>/debug/diagnostic-snapshot?includeText=true&includeToolInputs=false&historyLimit=300'
```

If WSL-native local HTTP is not reachable from the agent harness, report it as blocked or ask the operator to use DebugHost's `Copy JSON` button and provide a sanitized export. Do not cross into Windows networking or tooling to reach an operator-launched endpoint.

For child-task/session join failures, prefer the Debug Log header action `Copy Task Truth JSON` or the task-truth endpoints instead of the general `Copy JSON` button. `Copy Task Truth JSON` is enabled only when diagnostics HTTP is enabled for the DebugHost process; when diagnostics HTTP is disabled, the button stays disabled and the handler refuses capture. It is no-text by design and excludes prompts, outputs, paths, filenames, raw ids, provider/model/agent/account values, titles/display titles, summaries, diagnostics key/value text, tool inputs, raw payloads, secrets, headers, tokens, environment variables, and status/exception text. Task-truth endpoint and copy failures report generic failure text rather than serializing or logging exception messages.

## Task-Truth Child Session Runbook

Use this route when live `task Running` chips exist but the chip is not navigable or expanded task details do not show `Open child session`.

This runbook is operator-owned end to end when DebugHost was launched from Windows. The WSL agent may analyze supplied sanitized captures but does not perform Windows locator, process, health, or endpoint steps.

1. Operator manually launches DebugHost from the assigned task worktree under diagnosis, not protected-root `dev`, using a separate Windows-native context. A WSL agent never runs the GUI launch command through interop.
2. Operator enables diagnostics HTTP and verifies freshness with the Windows locator file plus `GET /debug/health` before capture. Confirm the locator `endpoint` belongs to the running DebugHost process and that `taskTruthLatestUrl`/`taskTruthExportUrl` are present.
3. Capture T0 baseline with `GET /debug/task-truth/latest` or `Copy Task Truth JSON` before submitting the task trigger.
4. T1: operator submits one short non-secret foreground-task trigger. Do not store or paste the prompt text.
5. T2: capture when the first visible `task` chip or task detail appears.
6. T3: capture when child-session evidence appears, or after about 10 seconds if it does not.
7. T4: expand the task detail and capture the bug moment: chip visible but not navigable and/or `Open child session` absent.
8. T5: capture terminal task status/output state without copying output text.
9. T6: capture final settle using `GET /debug/task-truth/export` or `Copy Task Truth JSON`.
10. Stop after one primary prompt plus at most one explicit retry. If DebugHost cannot produce foreground `task` behavior, record that blocker and plan an attach-existing-session or host-neutral structural export; do not promote Zellij SampleHost diagnostics by default.

Task-truth captures use one DebugHost process-scoped token map so repeated captures in the same operator pass can compare opaque session/message/tool/child tokens. The token map is memory-only and is not serialized. Current task-truth capture is passive/current-state only: it does not refresh `/children`, does not force runtime repair, and does not change product navigation behavior. It records current-state candidates, accepted/drop reasons, active chip origin (`transcript-tool` versus `tool-activities-fallback`), task detail action state, join rows, watermarks, explicit limitations, and a bounded redacted `transitionLog` for OCA task metadata timing. `transitionLog` rows record source (`sse.message.part.updated`, `route.session.messages`, or `refresh.merge`), action, status, opaque message/part/tool/child/session tokens, metadata-presence booleans, whether an authoritative child session id was present, and a terminal reason. It does not include prompts, paths, raw payloads, raw identifiers, provider/model/account values, titles, metadata values, or tool input/output text. `historyLimit` bounds the source, lifecycle, control projection, view projection, join, and transition collections while prioritizing terminal/drop and metadata-missing rows during truncation; watermarks still report full current-state counts.

## Post-Hoc Windows

Runtime trace windows are captured automatically around prompt submit, sidecar/client event receipt, streaming delta application, transcript notifications, refreshes, and settle/completion. Fetch `/debug/diagnostic-windows/latest` after a short response completes when a live snapshot could not be captured during the stream.

Each retained window includes compact metadata-only summaries for refresh attempts, answer-text growth, applied streaming-delta cadence/timing, refresh/live-merge interference, SSE/global-hub receive state, and three independent classifications: output source, delta receive state, and limiter. SSE/global-hub receive summaries and delta receive classifications are built from aggregate counters captured before raw trace retention drops. These labels prefer `unknown` or `insufficient` when required aggregate evidence is dropped, bounded, or ambiguous; they are local runtime diagnostics and do not claim provider generation timing.

When stream diagnostics are enabled, retained windows also include:

- `sidecarProvenance`: safe artifact kind, current RID, expected fork commit, stamp/source and executable-hash match booleans, diagnostic schema marker, diagnostic-enabled state, version label, and an opaque launch label. It does not expose launch-ticket descriptors, pinned paths, endpoints, or authentication.
- `upstreamChain`: a bounded metadata-only snapshot from the sidecar private `/debug/stream-diagnostics` route, correlated through the opaque prompt/window label sent as `x-opencode-avalonia-stream-diagnostic`. It includes retention-proof aggregate stage summaries by stage/action/event type/shape/route/correlation with first/last/min/max relative timing and count/length ranges, plus bounded raw events for detail when retained. This remains a generic stream diagnostic route; Task Truth no longer consumes a task-specific upstream trace section.
- `protocolProbe`: independent bounded probes for managed `/global/event`, filtered `/event?sessionID=<active>`, and unfiltered `/event`; these probes include useful-event cadence, burst, gap, and delta-length counters and do not feed transcript state.
- `routeCorrelation` and `eventLossTree`: safe booleans/classifications that use upstream aggregate summaries for provider/chunk, bus/global, and route-write evidence when raw upstream events overflow. Raw-event overflow is reported as a detail limitation; aggregate-summary overflow, subscription races, missing correlation, or unproven instrumented artifacts still downgrade to `insufficient`.

Retained window endpoints return already stored sanitized windows; they do not capture a fresh live diagnostic snapshot on read. Retention is memory-only and bounded to the current window plus the last completed windows, with drop counters in the response.

Retained windows intentionally omit raw prompt/model text, tool inputs, paths/file names, raw payloads, run target/provider/model/agent identifiers, stable text hashes, auth/header/request bodies, and sidecar internals. Prompt diagnostics record request shape only, such as part/attachment counts, presence-only model/variant/agent flags, status, and duration.

SSE/global-hub diagnostics use safe labels and aggregate counters only: route mode, connection/first-event state, directory header presence/match booleans, session-id field labels, bounded event type/action summaries, raw/parsed/delivered/drop counters, reconnect/fail-closed counters, and delta rejection/apply metadata. Global-hub rows are filtered or marked as hub/session/directory mismatch before they are attributed to a runtime window, so a retained window should not treat another session's delivery as its own. They do not include raw routes, headers, bodies, tokens, payloads, provider/model/agent values, or filesystem paths.

Stream-diagnostics additions are metadata-only. They must not include raw prompts, model output, request/response bodies, raw SSE payloads, endpoints, query strings, executable paths, process ids, command lines, environment values, provider/model/account values, tool inputs/outputs, workspace paths, file paths, or deterministic hashes of those values.

DebugHost retained-window JSON hashes local runtime/session/message/part identifiers before serving `/debug/diagnostic-windows/latest`, `/current`, `/{windowId}`, or `/export`. The hashes are local diagnostic correlation labels only and are not stable product identifiers or host contracts.

Live diagnostic snapshots include bounded control-level `presentationEvents` and `transcriptScrollEvents` in addition to `syncEvents`. These capture metadata-only checkpoints such as `sync-applied`, `render-priority`, `layout-updated`, `follow-pass`, and `scroll-to-bottom`; `presentationEvents` also include render apply counters, row changed/no-op counts, tail row role/kind/text length, render fingerprint/cache-hit metadata, apply duration, and tail realized bounds when Avalonia has materialized the tail visual. `render-priority` proves only that Avalonia render-priority work ran, not that the operating-system compositor painted a frame.

## Redaction

Defaults:

- `includeText=false`
- `includeToolInputs=false`
- `includePaths=false`
- `includeRawPayload=false`

Useful query options:

- `includeText=true`
- `maxTextChars=240`
- `includeToolInputs=false`
- `includePaths=false`
- `includeRawPayload=false`
- `historyLimit=300`
- `debugLogLimit=300`

When text is excluded, diagnostics include length and no stable content hash. File targets, workspace paths, storage roots, and known path-bearing debug-log fields are controlled by `includePaths`, not by `includeText`.

Debug-log redaction for known DebugHost path-bearing fields is metadata-backed: workspace start/restart paths, control external-open file targets, bridge external-open file targets, and external-open display context fields carry internal redaction markers when the visible log line is created. The exported diagnostics mapper uses those markers for `includePaths=false`; `includePaths=true` is the explicit opt-in that leaves those values visible. Known workspace/storage path replacement remains as a defensive fallback for legacy/simple free-form entries and exception text, but external-open redaction does not depend on prefix/suffix parsing of raw strings.

The copy button intentionally includes bounded message text previews (`includeText=true`, `maxTextChars=240`) while excluding paths, tool inputs, and raw payloads. Use query parameters explicitly if a live HTTP diagnostic needs a different redaction shape.
