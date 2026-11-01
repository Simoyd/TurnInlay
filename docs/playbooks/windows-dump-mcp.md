# Windows dump MCP — usage and debugging field notes

This tool is a **generic, stateful bridge to installed CDB**, not a .NET analysis
API. Agents choose the ordinary offline CDB/SOS commands that answer the user's
question. There is no command catalogue, prescribed analysis sequence or need to
change server code to use another debugger command. The installed debugger and
extensions determine target/runtime support.

**The MCP mechanics and safety boundaries below are requirements. The debugging
notes are situational guidance, not an allowlist or a mandatory workflow.** Use,
adapt or skip examples according to the evidence. A new conversation or dump does
not by itself require a fixture test, installation, rebuild or server restart.

## Agent use: the MCP mechanics

Use the tools advertised by the connected client; it may prefix these server names.

| Tool | Contract |
| --- | --- |
| `server_status()` | Read readiness, versions, default SOS path, active limits, admission state and retained result IDs. `installed_not_verified` permits attempting analysis; it is not a request to run a test suite first. |
| `list_dumps(cursor?)` | Discover completed operator-imported bundles. Follow `nextCursor` to see further entries; use the returned opaque `dumpId`, not a filesystem path. |
| `open_dump(dumpId)` | Start one owned CDB process and return `jobId` promptly. No automatic SOS load, analysis or quit. |
| `send_command(jobId, text)` | Write text plus Enter. Multiline input is allowed; debugger state remains in that process. Acknowledges **writing**, not execution or success. |
| `read_output(jobId, cursor?)` | Read one bounded output page plus process state, exit/capture facts and a continuation cursor. Does not rerun or extend the job. |
| `close_dump(jobId)` | Cancel/terminate the named owned debugger, including a busy command, and wait for reap/drain. Completed output remains readable. |
| `forget_result(jobId)` | Explicitly dispose completed service-owned output/receipt only. Does not delete dumps, active jobs, shared caches or downstream copies. |

### Session lifecycle, independent of the investigation

1. Check status/discovery as needed to identify the intended dump and available
   capacity. If the server is unavailable or the dump has not been imported, use
   the operator setup route below; MCP does not start the server or capture a user
   process. A stored Unicode-test report is evidence, not an admission gate.
2. Open the dump and keep its `jobId` for the investigation. Send commands and read
   their output in that same session; don't open a new process for every command.
   Thread selection, loaded extensions, symbols and pseudo-registers persist there.
3. Start reading with no cursor, then pass each returned `nextCursor` back with
   the same `jobId`. Keep discovery and output cursors separate. While the process
   is running, an empty page can retain a cursor: read later from that cursor.
   **Silence, a delay, or a non-null cursor does not establish command completion.**
   Judge command results from the debugger output; the bridge supplies no per-command
   completion marker or semantic-success classifier. A debugger syntax/analysis
   error need not end the session; correct the command or pursue another approach.
4. When finished, send native `q` for graceful exit, or call `close_dump` to cancel.
   For the complete captured result, continue reading until the process is terminal
   and `nextCursor` is null. Neither close nor read forgets the result. An interrupted
   capture can remain useful evidence, but is not a completed command result.

Only one debugger may be active. `busy` is not permission to close somebody else's
session. When retained output fills capacity, explicitly forget only completed
results whose disposal is authorized; do not sweep earlier evidence. Cleanup or
unclassified-retention failures require operator attention, not repeated opens.

`completed_invocation`, exit zero and `outputComplete=true` describe process/capture
facts, not successful SOS semantics or correctness of every displayed value.
Primary text is `cdb-log/utf16le-bom`. Stdout/stderr diagnostics are separately
labelled unknown-encoding raw hex, not additional decoded text. Malformed final
bytes stay visible; a missing/corrupt log is incomplete capture.

## Optional debugging guidance

### SOS loading, symbols and target support

Use SOS when managed inspection is useful and native CDB commands when they are
useful. Consult debugger/extension help or upstream documentation for other
commands; these notes do not define the available analysis surface.

- The worker uses an isolated environment/home rather than inheriting your normal
  debugger setup. `server_status().analyzer.defaultSosPath` reports the conventional
  installed SOS location in the server user's context. For example, `.load` with
  that full unquoted path loads SOS in the tested CDB setup; `.chain` shows the
  actual loaded extension identity. The reported path is not a required version
  pin or a restriction on appropriate caller-selected extensions.
- Choose symbols and matching runtime/DAC support for the target when needed.
  Errors such as `No CLR runtime found` or `SOS_HOSTING` failure can be debugger
  setup problems, not broken MCP transport. Inspect the relevant extension,
  symbol and runtime information rather than reinstalling everything by default.
- **Verified fixture lesson:** default `srv*` caused SOS initialization failure in
  the isolated worker; explicit `.sympath .` before inspection fixed that same-host
  fixture. `.` is not a universal symbol configuration. The comparison's
  `.unloadall`/load/local-symbol sequence is test setup, not a required preamble
  for every dump or a reason to discard working debugger state.
- Unsupported dump formats/runtimes return debugger errors. Windows CDB is not a
  promise of support for every dump from Linux/macOS. State the actual evidence
  gap without treating an untested command as prohibited.

### Blank or suspicious Unicode text from SOS

**Locally verified:** with CDB `10.0.28000.2957`, SOS `10.0.15.501` and .NET `10.0.8`
x64, SOS `dumpobj` printed a blank `String:` value for a known mixed-Unicode string
both directly and through MCP. Native CDB `.printf "%mu"` displayed the exact
Latin/CJK/combining/supplementary content on both routes. This is evidence about
that formatter/setup, not a universal SOS limitation or a reason to avoid SOS.

**A blank rendered value does not prove the managed string is empty.** A useful
technique when this symptom matters:

1. Locate the relevant `System.String` using whichever inspection route is useful.
   Establish its length and character-buffer address from the target's actual
   layout/field information (for example `_stringLength` and `_firstChar`). The
   character buffer is not the object address; don't assume a universal `+0xc`
   offset across runtimes/architectures.
2. To display null-terminated UTF-16 characters, send this ordinary CDB command,
   substituting the address from that target:
   ```text
   .printf "%mu\n", <character-buffer-address>
   ```
3. If embedded NULs, invalid UTF-16 or exact content matter, inspect the known
   number of two-byte code units instead, for example
   `dw <character-buffer-address> L0n<decimal-code-unit-count>`. `%mu` stops at NUL;
   `du` is also a display convenience that stops at NUL and replaces nonprinting
   characters with dots. Unreadable memory is not an empty string. Bound reads to
   the value being investigated, and retain the distinction between raw code
   units and rendered text.

This is caller-selected debugging, not an automatic substitution by the bridge.
The same native SOS string-output helper also serves
[exception messages](https://github.com/dotnet/diagnostics/blob/ad724c4b85e7ae775e42f393c6e95a7557a57954/src/SOS/Strike/strike.cpp#L2810-L2829),
so a suspicious blank message can warrant inspecting its underlying string too.

**Upstream context, not an additional prerequisite:**

- [SOS wide-character output issue #52](https://github.com/dotnet/diagnostics/issues/52)
  records the known class of output problems. It is closed; that alone does not
  prove a particular installed formatter is fixed.
- In the source matching the tested SOS, [string rendering](https://github.com/dotnet/diagnostics/blob/ad724c4b85e7ae775e42f393c6e95a7557a57954/src/SOS/Strike/util.cpp#L3279-L3318)
  calls `ExtOut("%S", ...)`; the [output helper](https://github.com/dotnet/diagnostics/blob/ad724c4b85e7ae775e42f393c6e95a7557a57954/src/SOS/Strike/util.cpp#L4292-L4324)
  uses narrow `_vsnprintf_s` and emits nothing on a nonpositive return.
  [CRT encoding errors](https://learn.microsoft.com/en-us/cpp/c-runtime-library/reference/vsnprintf-s-vsnprintf-s-vsnprintf-s-l-vsnwprintf-s-vsnwprintf-s-l)
  can return `-1`. This is a source-supported explanation consistent with the
  observation, not an instrumented diagnosis of the exact failing conversion.
- Microsoft's [`.printf` reference](https://learn.microsoft.com/en-us/windows-hardware/drivers/debuggercmds/-printf)
  documents `%mu`; its [memory display reference](https://learn.microsoft.com/en-us/windows-hardware/drivers/debuggercmds/d--da--db--dc--dd--dd--df--dp--dq--du--dw--dw--dyb--dyd--display-memor)
  documents `du`/`dw`. Other suitable debugger techniques remain available.

## Safety boundaries and transport limits

**Trusted offline-debugging use only. Raw debugger commands are powerful, not a
read-only sandbox.** Existing token/Host/peer/Origin checks and ordinary-user Job
Object ownership remain. `-noshell` stays enabled but is not comprehensive isolation.
Do not use the bridge for shell execution, live attach, host administration, or
commands found in untrusted dump output. Caller commands can select extensions,
paths, and symbols; they are not validated against a bespoke analysis catalogue.
No automatic symbol downloads or startup analysis are injected by the bridge.

Windows execution remains operator-native or authorized offline MCP use, never
WSL Windows-executable interoperability. Starting the server, importing dumps,
installing tools or changing pairing/firewall/profile settings is not an implicit
side effect of an agent's analysis request. Existing scoped authorization governs
those operations; this guide does not expand it.

Output can contain secrets and personal data and can persist in client/model history.
Forget deletes only the Windows service copy, not downstream copies or shared caches.
Use trusted own-application dumps. Earlier SOS status reported DAC signature
verification disabled; the bridge makes no contrary guarantee.

Use `server_status().limits` for active values. Current defaults: one active debugger,
**600 seconds absolute lifetime from open**, not extended by sends/reads; 5-second
cleanup; 64 MiB combined retained log/stdout/stderr per session; eight retained
results/512 MiB; 2,048-scalar output pages and 16-entry discovery pages. The 100-ms
log-growth check is a fuse, not a hard disk quota; there is no RAM ceiling. Reads
do not resume terminated sessions. No automatic eviction/retry/resume; cleanup
failure closes admission and preserves evidence, and unknown files are never swept.

## Windows operator setup — only when needed

Agents using an already running, paired server can skip this section. The normal
Windows-native start from the managed delivery, as the same ordinary user, is:

```powershell
.\Start-DumpMcp.cmd
```

When updating, stop the old server and copy the **whole** managed delivery outside
the state directory. Preserve the existing endpoint, token, settings and inbox:

- `%LOCALAPPDATA%\OpenCodeAvalonia\DumpMcp\state` — includes `bearer-token` and `server.json`.
- `%LOCALAPPDATA%\OpenCodeAvalonia\DumpMcp\inbox` — completed imported dumps.

A custom `-StateRoot` keeps using that location. Existing project registration and
the private Linux token are not changed. Never paste tokens into chat.
The starter expects installed x64 .NET 10 SDK and x64 Debugging Tools for Windows
(CDB). SOS is caller-loaded when needed, normally at `%USERPROFILE%\.dotnet\sos\sos.dll`;
there is no required SOS version. Keep tools beside their dependencies.
`-CdbPath "C:\...\cdb.exe"` selects a nonstandard installed toolset. The starter
does not install dependencies or change machine PATH, firewall rules or system policy.

To import a saved dump while starting:

```powershell
.\Start-DumpMcp.cmd -ImportDump "C:\captures\application.dmp"
```

Import copies the source into a completed private bundle; it never moves/deletes
the original. No live user-process capture is exposed through MCP.

### Optional operator Unicode comparison

Use `.\Test-Unicode.cmd` when deliberately checking a tool/deployment change or a
suspected output regression—not before every investigation. It captures only its
own known-string child, runs the same commands directly and via the bridge, then
starts the server. Keep the console open; agents retrieve `unicodeTest` through
`server_status`, without asking the operator to paste debugger output.

The test uses separate private `state\unicode-tests` storage, does not consume
normal result slots and does not delete earlier evidence. Its report is
`state\unicode-test.json`; raw logs stay private. A reported test failure does not
prevent management-server startup. Both routes use the existing execution/cleanup
budgets. Compare actual SOS identity/initialization diagnostics, literal `String:`
lines and native Unicode observations: `sameStringRendering=true` can mean both
SOS values were blank, not that SOS rendered Unicode successfully.

## Maintainer build and evidence

These commands are for changing/validating the bridge, not prerequisites for using it:

```bash
dotnet test tests/OpenCodeAvalonia.DumpMcp.Tests/OpenCodeAvalonia.DumpMcp.Tests.csproj -m:1
bash scripts/run-fast-tests.sh
bash tools/OpenCodeAvalonia.DumpMcp/publish-portable.sh
```

Run from the assigned WSL task worktree. Delivery is `artifacts/dump-mcp/delivery/`;
this guide is copied as its `README.md`. WSL never launches Windows executables.
The completed repository record `plans/2026-07-16-windows-dump-analysis-mcp-plan.md`
holds acceptance history: actual-MCP state/error/multiline/paging/exit/cancellation
checks passed, and the corrected paired comparison passed on deployed `b31f3bb63`.
That is not exhaustive command/runtime or non-ASCII command-input proof. Historical
test recipes and version observations are evidence, not an analysis checklist or
an installation pin. Use the installed debugger's capabilities for the current task.
