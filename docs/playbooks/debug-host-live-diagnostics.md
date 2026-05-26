# Debug Host Live Diagnostics

Use this playbook to inspect the live `DebugHost` debug/proof app when transcript projection, collapse, refresh ordering, or runtime event state cannot be diagnosed from screenshots or automated fake-server tests alone.

## Scope

- This is a debug-only `DebugHost` surface, not a stable product API.
- The listener is disabled by default.
- The listener binds only to `127.0.0.1`.
- Endpoints are read-only and require a bearer token.
- MCP is not implemented in this slice; future MCP should wrap the same diagnostic provider and DTOs.

## Enable

```powershell
dotnet run --project samples/OpenCodeAvalonia.DebugHost -- --workspace "<path-to-workspace>" --diagnostics-http true
```

From Windows PowerShell against the WSL checkout, use the repo launcher so UNC mapping and diagnostics defaults are handled consistently:

```powershell
& "\\wsl.localhost\Ubuntu-24.04\home\operator\source\repos\OpenCodeAvalonia\debug-windows.cmd" --workspace "<path-to-workspace>"
```

Agent mode note: launching DebugHost is side-effecting. In Debug builds it can initialize/verify `upstream/opencode`, build/cache the current-RID dev sidecar under ignored repo-local artifacts, copy app-local runtime assets, write .NET artifacts under `%TEMP%\OpenCodeAvalonia\dotnet-artifacts\debug-windows` when launched through `debug-windows.cmd`, and open a window on the operator's desktop. Do not run these commands in read-only investigation mode. Do not run DebugHost, `debug-windows.cmd`, `run-windows.cmd`, or equivalent app/UI launch commands as routine agent validation unless the user explicitly authorizes that exact launch for the current task; UI validation is manual/operator-owned unless explicitly delegated.

Optional flags:

- `--diagnostics-port <port>`: try that fixed loopback port first; if binding fails, DebugHost retries a bounded set of random free loopback ports and logs the selected fallback endpoint. Omitted or `0` chooses random loopback ports.
- `--diagnostics-token <token>`: use a known token; omitted generates a random per-process token.

When DebugHost diagnostics HTTP is enabled, DebugHost also enables the internal upstream stream-diagnostics gate for sidecar launches by setting `OPENCODE_AVALONIA_STREAM_DIAGNOSTICS=1` in the DebugHost process before the control starts. Normal runtime hosts do not set that gate by default.

The built-in sidecar lease identity includes the stream-diagnostics enabled state and schema marker so a diagnostics run cannot silently reuse a non-diagnostic sidecar process.

The DebugHost debug log prints the endpoint, token, and an `Invoke-WebRequest` example when the listener starts. The listener is debug-only, read-only, loopback-bound, and token-gated. Exported diagnostic JSON redacts that token from copied or served debug-log entries, and known path-bearing debug-log fields are redacted from structured log metadata unless `includePaths=true` is explicitly requested.

## Discover The Active Endpoint

Before asking the user for the port or for `Copy JSON`, agents should read the locator file written by the running DebugHost diagnostics server:

```text
%TEMP%\OpenCodeAvalonia\debug-host-diagnostics.json
```

On non-Windows hosts this is the same relative path under `Path.GetTempPath()`, for example `/tmp/OpenCodeAvalonia/debug-host-diagnostics.json`.

The locator is debug-only per-user temp state. It includes `processId`, `startedAtUtc`, `endpoint`, `healthUrl`, `snapshotUrl`, `diagnosticWindowsLatestUrl`, `tokenMode`, `token`, `configuredPort`, `selectedPort`, and `fallbackUsed`. The bearer token is intentionally present only in this locator so local agents can authenticate without asking the user; do not paste or store the locator as normal exported diagnostics.

Discovery flow:

1. Read the locator file if it exists.
2. Verify `processId` still belongs to a running DebugHost process when the platform makes that practical.
3. Call `healthUrl` with `Authorization: Bearer <token>` and require HTTP `200` before using the endpoint.
4. Use `snapshotUrl` or `diagnosticWindowsLatestUrl` from the locator instead of assuming port `51234`.
5. If the locator is missing, stale, invalid, or the health check fails, then ask the user for DebugHost `Copy JSON` output or the live diagnostics log line.

DebugHost deletes the locator on clean diagnostics server stop only when the file still matches the current process and endpoint. Stale locators can remain after crashes; agents must treat `processId` and `/debug/health` as the freshness checks.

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

Example:

```powershell
Invoke-WebRequest -Headers @{Authorization='Bearer <token>'} 'http://127.0.0.1:<port>/debug/diagnostic-snapshot?includeText=true&includeToolInputs=false&historyLimit=300'
```

If local HTTP is not reachable from the agent harness, use DebugHost's `Copy JSON` button and paste the resulting JSON.

## Post-Hoc Windows

Runtime trace windows are captured automatically around prompt submit, sidecar/client event receipt, streaming delta application, transcript notifications, refreshes, and settle/completion. Fetch `/debug/diagnostic-windows/latest` after a short response completes when a live snapshot could not be captured during the stream.

Each retained window includes compact metadata-only summaries for refresh attempts, answer-text growth, applied streaming-delta cadence/timing, refresh/live-merge interference, SSE/global-hub receive state, and three independent classifications: output source, delta receive state, and limiter. SSE/global-hub receive summaries and delta receive classifications are built from aggregate counters captured before raw trace retention drops. These labels prefer `unknown` or `insufficient` when required aggregate evidence is dropped, bounded, or ambiguous; they are local runtime diagnostics and do not claim provider generation timing.

When stream diagnostics are enabled, retained windows also include:

- `sidecarProvenance`: safe artifact kind, current RID, expected fork commit, stamp/source and executable-hash match booleans, diagnostic schema marker, diagnostic-enabled state, source-launch-disabled state, version label, and an opaque launch label.
- `upstreamChain`: a bounded metadata-only snapshot from the sidecar private `/debug/stream-diagnostics` route, correlated through the opaque prompt/window label sent as `x-opencode-avalonia-stream-diagnostic`. It includes retention-proof aggregate stage summaries by stage/action/event type/shape/route/correlation with first/last/min/max relative timing and count/length ranges, plus bounded raw events for detail when retained.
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
