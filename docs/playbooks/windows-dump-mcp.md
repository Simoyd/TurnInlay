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
| `open_dump(path, name?)` | Open an existing Windows-local file directly, without import. Return independent `sessionId` and output `jobId` promptly. Multiple sessions may open the same file; optional names are labels, not replacement keys. No automatic SOS load, analysis or quit. |
| `list_sessions(cursor?)` | Page active/cached session IDs, labels, states and current output IDs. Follow `nextCursor`; this is not a filesystem browser and does not renew idle leases. |
| `send_command(sessionId, text)` | Write text plus Enter to that active session. Multiline input is allowed. Acknowledges **writing**, not execution or success; never silently reopens a cached session. |
| `read_output(jobId, cursor?)` | Read one bounded output page and process/capture facts for that particular run. Current live-run reads renew its session's idle lease; historical reads do not. Never redirects old output to a replacement run. |
| `refresh_session(sessionId)` | Return `preserved` with the same live run, or reopen the unchanged cached file and return `reopened` with a new `jobId`. Reopened debugger state is lost; commands are never replayed. |
| `close_dump(sessionId)` | Cancel/reap only that session's analyzer and forget its cached file reference. Also closes cached sessions; retained output and the source file remain. |
| `forget_result(jobId)` | Explicitly dispose completed service-owned output/receipt only. Does not delete dumps, active jobs, shared caches or downstream copies. |

### Session lifecycle, independent of the investigation

1. Use the existing Windows dump path from the task context, for example
   `C:\captures\application.dmp`. The agent sends it to `open_dump`; the operator
   does not pass it to the server or prepare an inbox. MCP does not search the
   filesystem, start the server or capture a user process. Check status/capacity
   as needed; a stored test report is evidence, not an admission gate.
2. Keep both returned IDs: **`sessionId` controls the debugger; `jobId` selects
   that run's output**. Send/read repeatedly in that session, not a new process
   for every command. Thread selection, extensions, symbols and pseudo-registers
   persist while that analyzer survives. Other agents get independent sessions,
   including when they supply the same path or display name.
3. Start reading with no cursor, then pass each returned `nextCursor` back with
   the same `jobId`. Keep discovery and output cursors separate. While the process
   is running, an empty page can retain a cursor: read later from that cursor.
   **Silence, a delay, or a non-null cursor does not establish command completion.**
   Judge command results from the debugger output; the bridge supplies no per-command
   completion marker or semantic-success classifier. A debugger syntax/analysis
   error need not end the session; correct the command or pursue another approach.
   A transport failure after writing starts is different: the affected run is stopped
   (`input_failed`) so a later command cannot complete a partial input line. No replay
   occurs; explicit refresh reopens with lost debugger state. Cancelling a queued
   request before it writes does not end the session.
4. When finished, call `close_dump(sessionId)` to retire the session. Native `q`
   gracefully ends the analyzer but leaves a cached reference until explicit close.
   For the complete captured result, continue reading until the process is terminal
   and `nextCursor` is null. Neither close nor read forgets the result. An interrupted
   capture can remain useful evidence, but is not a completed command result.

Manage the session IDs returned for your investigation, not another agent's sessions.
When session capacity fills, close your own finished/cached sessions. When retained
output fills capacity, explicitly forget only completed
results whose disposal is authorized; do not sweep earlier evidence. Cleanup or
unclassified-retention failures require operator attention, not repeated opens.

`completed_invocation`, exit zero and `outputComplete=true` describe process/capture
facts, not successful SOS semantics or correctness of every displayed value.
Primary text is `cdb-log/utf16le-bom`. Stdout/stderr diagnostics are separately
labelled unknown-encoding raw hex, not additional decoded text. Malformed final
bytes stay visible; a missing/corrupt log is incomplete capture.

### Idle caching and refresh

There is **no fixed total session lifetime**. After 15 minutes without successful
send, refresh or current live-output reads, the server terminates/reaps the analyzer
and releases the source-file lease. It keeps the session ID and original file
reference cached in memory. List/status and old-output reads do not renew this lease;
autonomous debugger output does not keep an abandoned session alive.

Normal output reads keep long investigations alive. A command left unattended for
15 minutes can be cancelled even if CDB was still executing: `idle_expired` is client
inactivity, not a claim of command completion. To resume a cached session, explicitly
refresh it and use the returned new `jobId`. `reopened` does not restore extensions,
symbols, selected threads or pseudo-registers. Re-establish whatever the investigation
needs; no commands are replayed. Changed/missing source files fail refresh without
substitution. Cache refers to the path supplied to `open_dump`, not another target
selected later through raw debugger commands. Server restart loses session caches,
but previously retained output remains independently readable by `jobId`.

Paths may be ordinary or extended-DOS Windows-local file paths, including local
link/junction aliases. Sources need no private-inbox ACL, extension or size gate;
they must be readable and available for an immutable read-sharing lease. Network
shares, actual device targets and alternate streams are not supported by this
local-file route. CDB still determines dump-format/runtime support.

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
WSL Windows-executable interoperability. Starting the server,
installing tools or changing pairing/firewall/profile settings is not an implicit
side effect of an agent's analysis request. Existing scoped authorization governs
those operations; this guide does not expand it.

Output can contain secrets and personal data and can persist in client/model history.
Forget deletes only the Windows service copy, not downstream copies or shared caches.
Use trusted own-application dumps. Earlier SOS status reported DAC signature
verification disabled; the bridge makes no contrary guarantee.

Use `server_status().limits` for active values. Current defaults: **8 active/cached
session records**, **900 seconds client inactivity**, 5-second cleanup, 64 MiB combined
retained log/stdout/stderr per run, **16 retained runs/512 MiB**, 2,048-scalar output
pages and 16-entry session pages. Admission reserves each active run's full output
allowance, so eight records is not a promise of eight live runs beside old results.
Explicit operator-configured limits remain respected. The 100-ms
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
the state directory. Preserve the existing endpoint, token, settings and dumps:

- `%LOCALAPPDATA%\OpenCodeAvalonia\DumpMcp\state` — includes `bearer-token` and `server.json`.
- Previously imported inbox files, if present, are just existing dump files now;
  their paths can be opened directly. No files are moved or deleted during upgrade.

A custom `-StateRoot` keeps using that location. The tracked project configuration
no longer registers a machine-specific server. Keep pairing in private, operator-owned
configuration outside the checkout; the server and private Linux token are not
changed by this removal. Never paste tokens into chat.
Existing saved `inbox` and `limits.deadlineSeconds` fields are accepted but ignored;
the old directory need not exist. Settings are not rewritten and no manual migration
is required. A schema-changing upgrade may require reconnecting/reloading the MCP
client catalogue once, not restarting for each new dump.
The starter expects installed x64 .NET 10 SDK and x64 Debugging Tools for Windows
(CDB). SOS is caller-loaded when needed, normally at `%USERPROFILE%\.dotnet\sos\sos.dll`;
there is no required SOS version. Keep tools beside their dependencies.
`-CdbPath "C:\...\cdb.exe"` selects a nonstandard installed toolset. The starter
does not install dependencies or change machine PATH, firewall rules or system policy.

There are no `-ImportDump`/`-Inbox` startup options and no `list_dumps`/dump-ID opening
overload. Normal startup takes no dump argument. No live user-process capture is
exposed through MCP.

### Optional operator transport checks

Use `.\Test-Unicode.cmd` when deliberately checking a tool/deployment change or a
suspected output regression—not before every investigation. It captures only its
own known-string child, runs the same Unicode commands directly and via the bridge,
checks concurrent sessions/idle refresh/native ownership on that fixture, then
starts the server. Keep the console open; agents retrieve `unicodeTest` through
`server_status`, without asking the operator to paste debugger output.

The test uses separate private `state\unicode-tests` storage, does not consume
normal result slots and does not delete earlier evidence. Its report is
`state\unicode-test.json`; raw logs stay private. A reported test failure does not
prevent management-server startup. Both routes use the existing execution/cleanup
budgets. `unicodeTest.fixturePath` identifies only that test-owned dump for subsequent
actual-MCP checks. `unicodeTest.sessions` reports native session checks and their
**test-only 5-second idle lease**; it does not change the normal 900-second policy.
The checks cover same-file isolation, Unicode/space paths, local junction resolution,
write denial while leased, idle reap/reopen, blocked-input cancellation and unchanged
source bytes. A failed session check is not overall transport success even if the
Unicode comparison finished. Compare actual SOS diagnostics, literal `String:`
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
The completed record `plans/2026-10-31-dump-mcp-path-sessions-plan.md` documents
acceptance on deployed `260acef79`: actual-MCP paths/session behavior and the fresh
native operator suite passed, including Unicode filenames, aliases, source sharing,
idle reap/reopen and blocked-input cancellation. Native expiry used the disclosed
five-second test lease; deterministic tests cover the production 900-second policy.
No repeat test is required for normal use. The completed July record
holds the old single-session transport acceptance; it does not prove this changed
file/session owner. Neither is exhaustive command/runtime or non-ASCII input proof. Historical
test recipes and version observations are evidence, not an analysis checklist or
an installation pin. Use the installed debugger's capabilities for the current task.
