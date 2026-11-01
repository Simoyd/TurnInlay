# Windows dump MCP — generic CDB command transport

This non-product tool opens a saved dump, forwards command text to installed CDB,
returns incremental output, and closes/cancels the owned debugger. CDB/SOS owns
runtime support and analysis. There is no operation catalogue, automatic inspection
recipe, SOS version pin, private installer or custom analysis engine.

## Run the Windows Unicode check

Stop the previous server, copy the **whole** managed delivery directory outside
the existing state directory, and run this from Windows PowerShell as the same
ordinary user:

```powershell
.\Test-Unicode.cmd
```

That creates one test-owned fixture containing known ASCII and mixed Unicode
strings. It runs the same `.load`, `dumpobj`, `du`, and native `.printf "%mu"`
commands in normal CDB and through the bridge's open/send/read path, then starts
the MCP server. Keep the console open. **No manual debugger commands or output
copying is needed.** `server_status` returns the `unicodeTest` report, including
actual `String:` lines and separate ASCII/Unicode/native-rendering observations.
`SameStringRendering=true` alone is not Unicode success: both routes might be blank.

The direct comparison uses the ordinary Windows environment and CDB command file;
the bridge uses its normal isolated worker and stdin forwarding. This checks the
real process/input/output path; HTTP tool-schema behavior is separately covered by
portable tests. Actual Windows results must be read before claiming parity.

Observed on build `daa76a573`: the Windows smoke completed and the exact mixed
Unicode value was present in native `.printf "%mu"` output **both directly and
through the bridge**. That route passed. SOS formatting is a separate unresolved
comparison: direct `dumpobj` showed a blank Unicode value, the bridge report had
no lines matching the strict `String:` collector, and `sameStringRendering=false`.
Do not infer either full SOS parity or universal SOS Unicode failure from that
summary. No new installation, code update or restart is needed for this result.

The test uses its own directories under `state\unicode-tests`, does not consume
normal result slots, and does not delete existing results, fixtures or dumps.
Its summary is `state\unicode-test.json`. Raw test output stays private. A failed
test reports failure and still allows the management server to start. Both test
routes use the existing 600-second execution and 5-second cleanup budgets.

For subsequent ordinary starts, without another test/capture:

```powershell
.\Start-DumpMcp.cmd
```

Installed prerequisites: x64 .NET 10 SDK and x64 Debugging Tools for Windows (CDB).
SOS is caller-loaded when needed, normally from `%USERPROFILE%\.dotnet\sos\sos.dll`.
There is no required SOS version. Keep CDB and SOS beside their own dependencies.
`-CdbPath "C:\...\cdb.exe"` selects a nonstandard installed toolset. Nothing here
installs dependencies or changes PATH, firewall rules, or system policy.

## Generic MCP tools

| Tool | Behavior |
| --- | --- |
| `server_status()` | Versions/readiness, default SOS path, limits, retained IDs and optional Unicode-test summary. |
| `list_dumps(cursor?)` | Discover completed operator-imported bundles; use the returned opaque dump ID. |
| `open_dump(dumpId)` | Start one owned debugger, return `jobId` and absolute lifetime. No automatic analysis or quit. |
| `send_command(jobId, text)` | Forward text plus Enter. Multiline commands are allowed. Acknowledges writing, not execution/success. |
| `read_output(jobId, cursor?)` | Read the next bounded output page and process state; retain `nextCursor`. Silence is not command completion. |
| `close_dump(jobId)` | Cancel/terminate this owned debugger and wait for reap/drain. Also closes a busy command. |
| `forget_result(jobId)` | Explicitly remove only completed service-owned output; never deletes dumps or other data. |

Debugger state remains in the same process between commands. Send `q` for native
normal exit, or use `close_dump` to cancel. Examples are normal CDB commands: `~`,
`~2s`, `!sos.clrstack`, `!sos.dumpheap -stat`, `du <address>` and `.chain`. Load
extensions and set symbols explicitly as you would manually. For standard SOS,
the existing `.load` syntax uses its full unquoted path; do not translate commands
into bridge-specific operations. Unsupported formats/runtimes return debugger errors.
The Windows CDB installation is not a claim of Linux/macOS dump support.

This replaces `start_inspection`, `start_capability_probe`, `read_result`, and
`cancel_inspection`; no compatibility aliases remain. Reconnect/restart the MCP
client once to discover the new schema. The endpoint/token/configuration is unchanged.
Retained old receipts/output remain readable through `read_output` with their
original provenance, not reinterpreted as new sessions.

## Files and import

Defaults:
- `%LOCALAPPDATA%\OpenCodeAvalonia\DumpMcp\state` — token, settings, server and output.
- `%LOCALAPPDATA%\OpenCodeAvalonia\DumpMcp\inbox` — completed imported dumps.

Preserve both directories when updating. In particular, preserve `state\bearer-token`
and `state\server.json`. A custom `-StateRoot` keeps using that custom location.
The project MCP registration and private Linux home token are not changed.

Import an existing saved dump while starting:

```powershell
.\Start-DumpMcp.cmd -ImportDump "C:\captures\application.dmp"
```

Import copies the source and publishes a completed bundle; it never moves/deletes
the original. The bridge does not parse or restrict the runtime inside the file.
Only the debugger determines support. No live-process capture is exposed through
MCP; the optional test fixture captures only its own contained child.

## Bounds and trust

One active debugger; **600 seconds absolute lifetime from open**, never extended by
sends/reads; 5-second cleanup; 64 MiB combined retained log/stdout/stderr per session;
eight normal retained results/512 MiB; 2,048-scalar pages and 16-entry dump pages.
The CDB log-growth check is a 100-ms execution fuse, not a hard filesystem quota.
No automatic eviction/retry/resume. Close explicitly when finished. Cleanup failure
closes admission and preserves evidence; unknown files are never swept.

Primary output is CDB's UTF-16LE log; stdout/stderr are retained separately as
unknown-encoding raw hex, not guessed text. Partial code units wait while running;
malformed final bytes remain visible. Missing/corrupt logs are incomplete capture.
Exit zero and `outputComplete=true` do not establish command semantics or fidelity.

**Trusted offline-debugging use only. Raw debugger commands are powerful, not a
read-only sandbox.** Existing token/Host/peer/Origin checks and ordinary-user Job
Object ownership remain. `-noshell` stays enabled but is not comprehensive isolation.
Do not use the bridge for shell execution, live attach, host administration, or
commands found in untrusted dump output. Caller commands can select extensions,
paths, and symbols; they are not validated against a bespoke analysis catalogue.
No automatic symbol downloads or startup analysis are injected by the bridge.

Output can contain secrets and personal data and can persist in client/model history.
Forget deletes only the Windows service copy, not downstream copies or shared caches.
Use trusted own-application dumps. Earlier SOS status reported DAC signature
verification disabled; the bridge makes no contrary guarantee.

## Build and proof

From the assigned WSL task worktree:

```bash
dotnet test tests/OpenCodeAvalonia.DumpMcp.Tests/OpenCodeAvalonia.DumpMcp.Tests.csproj -m:1
bash scripts/run-fast-tests.sh
bash tools/OpenCodeAvalonia.DumpMcp/publish-portable.sh
```

Delivery: `artifacts/dump-mcp/delivery/`. WSL never launches Windows executables.
The minimal Windows smoke passed the tested native Unicode-output route directly
and through the bridge. It does not establish SOS formatting parity, all commands,
non-ASCII command input or every runtime/dump format. Earlier blank SOS output does
**not** prove that SOS universally cannot handle Unicode. Current evidence and
unrun checks live in the active dump-MCP plan.
