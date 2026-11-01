# Windows offline dump MCP — Phase 1B stock CDB/SOS trial

This standalone, non-product tool is a **trial candidate**, not a validated Windows
release or persistent analyzer service. It is a thin C# bridge to installed x64 CDB
and the standard per-user SOS installation. No custom native build, ClrMD analysis SDK, library rehost,
interactive prompt protocol or fallback analyzer exists. The seven MCP request
shapes and existing connection remain unchanged.

**Windows Phase 1B verdict: partial; Unicode fidelity failed.** Deployed build
`03fa62373` now loads the intended per-user SOS, hosts it successfully, finds the
synthetic fixture and exits both analyzer/helper cleanly. However, a known nonempty
Unicode string renders with a blank `String:` value in both the CDB Unicode log and
raw stdout; its exception renders a blank `Message:` too. The text is missing before
our byte paging, not recoverable by changing the page decoder. A native SOS
wide-to-narrow formatting failure is a source-supported hypothesis, not a proven
precise cause. The bridge is not accepted for faithful Unicode inspection.

The current evidence update changes no code and needs no new copy, restart, install,
or fixture capture. Further route selection needs direction under the active plan's
partial/fail gate; no native fork, SDK rewrite or silent output fallback is authorized.
Historical Phase 1 dotnet-dump inspection,
cancellation and retention proof remains in Git at `ffce3e523`; its non-ASCII
console loss remains a **failed** fidelity result, not repaired evidence. Existing
P1 result files retain their original producer/decoder. Plan v3 and current local
QA evidence live in [the active plan](../../plans/2026-07-16-windows-dump-analysis-mcp-plan.md).

## Delivery and the one Windows starter

From the authorized WSL task worktree, build the managed directory:

```bash
bash tools/OpenCodeAvalonia.DumpMcp/publish-portable.sh
```

The output is `artifacts/dump-mcp/delivery/`. Copy the **whole directory**, including
DLL dependencies, dependency/runtime JSON, scripts and this README, to a trusted
Windows-local directory outside the service state tree. It is framework-dependent
`net10.0`, `UseAppHost=false`: no Windows RID build, self-contained runtime, public
upload, or WSL execution of Windows programs is involved.

On **Windows only**, double-click **`Start-DumpMcp.cmd`** as an ordinary user. It opens
one foreground console, checks an existing x64 .NET 10 SDK and installed CDB/SOS,
then starts the server. It neither installs dependencies nor pins their versions.
From PowerShell use `.\Start-DumpMcp.cmd` (the `.\` prefix selects the current directory).
The launcher uses process-local PowerShell
execution-policy bypass for this operator-selected script, not a machine policy
change. No GUI, service installation, global tool install or automatic upgrade is
performed. Missing .NET 10 SDK fails startup. Missing CDB or SOS does **not** disable
managed status/results: backend readiness reports the prerequisite failure and
analysis admission is refused. No guessed or ambient analyzer is used.

Install **only Debugging Tools for Windows (x64)** from the Microsoft Windows SDK
installer if CDB is absent. This is an operator action, never automatic; no Visual
Studio IDE, compiler or CMake is needed. The starter detects the standard Windows
Kits x64 location or accepts `-CdbPath "C:\...\cdb.exe"`. Keep CDB beside its matching
debugger DLLs. The latest released x64 tools may be used; actual compatibility with
the target still requires the trial, not a version-number assertion.

Install SOS normally for the same Windows user (the official `dotnet-sos` installer),
keeping its full dependency directory at `%USERPROFILE%\.dotnet\sos`. DumpMcp explicitly
loads that directory's `sos.dll` in place, records the installed file version, and
retains CDB's actual `.chain` output for selected-extension review. It never copies, updates, or changes the
permissions of this installation. There is no private NuGet cache/layout/stamp
requirement, automatic install, alternate SOS search, or MCP-selectable extension
path. Missing CDB, DbgEng, or SOS is reported separately by `server_status`.

The generated CDB `.load` command uses the validated full path **without quotes**,
matching Microsoft's SOS/CDB usage. `.load` treats quoted backslashes differently;
`.extpath` and `.sympath` keep their own existing quoting. This does not alter
`ProcessStartInfo.ArgumentList` process-argument quoting or permit caller-supplied
commands. Paths still reject command separators, expansion, quotes and control text.

Existing `state\sos`, `state\sos-package` and old dependency-cache files are left
untouched, but are no longer used. They are not a fallback or a reason to reinstall
SOS. After updating installed tools, restart DumpMcp to refresh status versions.

Default private sibling roots are:

- `%LOCALAPPDATA%\OpenCodeAvalonia\DumpMcp\state` — server, token,
  pairing material, results, scratch and symbol cache.
- `%LOCALAPPDATA%\OpenCodeAvalonia\DumpMcp\inbox` — completed input bundles.

Existing roots with broader ACLs are refused, not silently rewritten. Do not run
elevated. Keep the console open; Ctrl+C requests shutdown and owned-analysis
cleanup. CDB's `-logou` file, not the console code page, is the candidate Unicode
producer. Stdout/stderr are retained separately as bytes and paged as hex with
unknown-encoding provenance. No agent should launch this starter through WSL interop.

To import your own existing captured dump while starting, use the **same starter**
from a Windows console (this is setup, not a debugger command or output relay):

```powershell
.\Start-DumpMcp.cmd -ImportDump "C:\captures\own-application.dmp"
```

Optional `-StateRoot`, `-Inbox`, `-BindAddress`, `-AllowedPeer`, and `-Port` select
initial operator-owned locations/networking. On update, saved endpoint/inbox/token
settings are reused; conflicting explicit options are rejected, not rewritten.
No token is passed on the command
line. Import validates a Windows x64 CoreCLR minidump, holds the source read-only,
copies it to a fresh private bundle, and writes `ready.json` last. It never moves or
deletes the original. Interrupted imports without the manifest remain invisible;
there is no automatic recursive cleanup. Reimport is explicit and makes another
copy. Import is **not an MCP tool** and cannot select a live process or capture one.
No manual manifest authoring is needed. Optional matching binaries/PDB/runtime
assets can be placed by the operator in that private bundle before analysis; no
agent-selected asset path or download URL is exposed.

### Prepare the known-value fixture

From the same Windows-native console, start the updated delivery with:

```powershell
.\Start-DumpMcp.cmd -PrepareFixture
```

This explicit operator-only action prepares one private synthetic C# fixture dump
before starting MCP, each time it is requested. If it already printed
`known_value_fixture_completed`, use `.\Start-DumpMcp.cmd` for subsequent starts;
existing bundles are preserved. It creates only its own waiting capture helper and fixture
child, assigns Job Object ownership before admission, and uses Windows
`MiniDumpWriteDump` on that child handle. There is no external PID parameter, MCP
capture tool, native compilation or user-process capture. The outer owner enforces
the existing 600-second deadline and 5-second reap/drain cleanup budget, including
a blocked synchronous capture call. Only after helper/child cleanup and minidump
validation does it publish `ready.json`. Incomplete bundles remain private and
undiscoverable, with no automatic deletion/retry.

`expected-values.json` accompanies the bundle: accented Latin, CJK, combining
marks, supplementary characters, marker-looking text, an exception and a long
string exceeding 8,192 UTF-8 bytes, including expected scalar/code-unit/byte counts.
The fixed MCP probe finds `OpenCodeAvalonia.DumpMcp.KnownValues`; follow its field
addresses through existing typed inspections. No manual debugger commands or
hand-written manifests are needed. Actual capture and Unicode comparison remain
Windows operator checkpoints, not consequences of a passing Linux test.

## Repository configuration and private home-directory token

The Windows starter creates a random bearer token and private `state\pairing`
directory containing `opencode-merge-fragment.json` and
`secrets\windows-dump-token`. It does **not** register the MCP in Linux. Never paste
the token or pairing bundle in chat, Git, logs, or a public upload.

The user's updated setup keeps **MCP registration in the repository**, while the
secret lives outside every checkout:

- Tracked `opencode.json` contains `mcp.windows_dump`, with `oauth:false`, the local
  endpoint, and `Authorization: Bearer {file:~/.opencode-dump-mcp/windows-dump-token}`.
  The existing C# LSP configuration is preserved.
- `~/.opencode-dump-mcp/windows-dump-token` is the private Linux copy, mode `0600`,
  inside a `0700` home directory. The user explicitly authorized this external
  location; it is not the v0.1 profile and contains no global MCP registration.
- The former untracked `opencode.jsonc` overlay and `.dump-mcp-local` token directory
  are removed after verified relocation. Their task-specific ignore rules are also
  removed; there is no second configuration path or secret left for worktree cleanup.

The committed project entry reaches the protected root through normal guarded
local `dev_local` integration. Once integrated, keep the Windows server running
and quit/restart OpenCode/the host with the **root repo workspace** selected. There
is no need to select the old task checkout. No v0.1 configuration, existing tool
permissions, Windows firewall rule or Windows token is changed. No private
built-in sidecar endpoint/secrets are used to force a reload.

The home token survives worktree cleanup and is never committed. A missing token
is a configuration prerequisite failure, not an automatic global-profile fallback.
Another user/machine needs its own authorized pairing file or an explicit project
configuration adjustment. The committed endpoint describes the current local NAT
route; if WSL addresses change, the project URL and Windows bind/peer settings must
be reconciled explicitly, not guessed or widened.

Published-schema validation, private file modes, verified copy-before-removal,
preservation of unrelated project settings, and authenticated status matching
implementation `d02d8b2bc` **passed**. Earlier initialize/seven-tool discovery also
passed. These native Linux bootstrap calls use no proxy/redirect forwarding and
were not themselves proof of OpenCode catalog reload. Subsequent actual advertised
MCP tools now work from the root-repo session, without another pairing change.
No token was displayed, logged or staged.

The default endpoint is `http://127.0.0.1:47831/mcp`, with exact loopback Host/peer.
Mirrored WSL networking may reach it. NAT may need an explicit Windows WSL-facing
bind address, exact Linux peer, and operator-approved interface/peer-scoped firewall
rule. Setup uses only WSL-native networking on the Linux side. No wildcard bind,
proxy-forwarded peer trust, tunnel, automatic network mode change, firewall disable,
or silent endpoint fallback exists. Bearer HTTP is for a trusted same-machine
link, not LAN/Internet confidentiality. Every MCP request requires the token,
exact Host and socket peer, and absence of any Origin header; browsers/CORS are
unsupported.

## Tool use and evidence

The seven tools are `server_status`, `list_dumps`, `start_inspection`,
`start_capability_probe`, `read_result`, `cancel_inspection`, and `forget_result`.
Use discovery's opaque dump IDs, never Windows paths. Inspect tool schemas for
typed operation arguments; `{}` is required for operations without arguments.
Unexpected argument fields fail rather than being ignored. Addresses are nonzero
hex integers; type substrings use a restricted single token (ASCII letters/digits
and CLR name punctuation, maximum 256 characters); use a method-table address for
other type names. No arbitrary command, extension, path, URL, live attach, capture,
memory export or arbitrary native debugger command surface is provided.

An admitted call returns a job ID promptly. Read until terminal, continuing every
`nextCursor`; reads do not extend deadlines or rerun analysis. `server_status`
recovers IDs after an HTTP disconnect. A fresh batch analyzer opens the dump for
each inspection; there is no stdin conversation. The fixed probe records tool,
extension and target facts, representative inspections, invalid command/address
output followed by a valid command, and fixture lookup, then quits. Cancellation
and owner-loss proof are separate Windows checks. `semanticStatus=not_assessed`
always distinguishes invocation completion from meaning: exit zero is not analysis
success. Both text and structured content carry state/cursors. Marker-looking text
is data and cannot end a batch.

The batch uses CDB's `.catch` error control with final `.chain`, `version`, and `q`
outside the primary block. The identity commands have their own error blocks, so
even a failure there does not prevent quit. Ordinary
context selection and its dependent inspection stay together: a failed thread
selection must not produce a stack for a different thread. Independent fixed-probe
observations have separate inner blocks, so an unsupported command or deliberate
error does not suppress the following valid observation. Errors remain in the log;
this is not semantic-success detection. Actual CDB execution remains a trial check.

The worker observes owner EOF separately from normal CDB exit. `Console.In`'s
synchronized `ReadLineAsync` can block synchronously; that single wait runs on a
background task in the one-shot helper, ending on EOF or helper exit. A live owner
does not have to close stdin for a completed analyzer to finish. Cancellation still
uses the existing Job Object and reap/drain path, not a retry or longer deadline.

### Current translations — partial Windows coverage

On B11, the synthetic `ObjectsByType` lookup and `Object` field-reference display
passed. `Object` string-value fidelity and `Exception` message fidelity failed;
exception type and a fixture stack frame were visible. Setup's runtime-version and
SOS-status output was also observed. Other operations/options and the remaining
long-output, original-dump and interruption matrix are **not run** on this build
after the decisive fidelity failure. The mappings below are not a full-coverage claim.

| Operation | Stock command |
| --- | --- |
| Runtimes / RuntimeVersion | `!sos.runtimes` / `!sos.eeversion` |
| Modules | CDB `lm` — native process module inventory, matching prior dotnet-dump `modules`/`lm`, **not** managed assemblies |
| Threads / ManagedStacks | `!sos.clrthreads` / `!sos.clrstack` with typed `-all` / `-a` flags |
| GcHeap / HeapStatistics | `!sos.eeheap -gc` / `!sos.dumpheap -stat` |
| ObjectsByType / ObjectsByMethodTable | `!sos.dumpheap -type` / `-mt` with validated values |
| Object / Array | `!sos.dumpobj` / `!sos.dumparray` with typed address/options |
| GcRoot / AsyncStateMachines | `!sos.gcroot` / `!sos.dumpasync` with typed filters/options |
| FinalizerQueue / GcHandles / MonitorLocks | `!sos.finalizequeue` / `!sos.gchandles` / `!sos.syncblk` |
| Exception | `!sos.printexception`, optionally address/nested/context |
| Help | `!sos.help <fixed SOS name>`; `Help(Modules)` returns an explicit unavailable-help error, never a nonexistent SOS modules command or GUI help launcher |

`threadIndex` is the CDB debugger thread ID reported with `~`/`clrthreads`, not a
managed ID or array position. Selection uses `~Ns`. Operations with no arguments
require `{}`; command availability/help is not runtime or full option proof.

Defaults are one active job/no queue; 600-second wall-clock analysis/probe budget;
5-second cleanup budget; 64 MiB **combined CDB log/stdout/stderr bytes** per job; eight
retained slots/512 MiB raw-output budget; 2,048 Unicode scalar values per output
page and 16 dumps per discovery page. The server owns these settings, not tool
callers. No automatic eviction/retry or RAM ceiling is promised. Prefix bytes are
preserved on output breach. The server observes CDB log growth every **100 ms** and
cancels on breach; this is a best-effort execution fuse, **not a hard disk quota**.
The engine may temporarily overshoot between observations. Only after all writers
are reaped are retained log bytes trimmed to the remaining combined budget.
Cleanup failure retains evidence and closes admission rather than trimming a live
writer's file. Runtime output measurement is
observed analyzer peak working set, not a whole-tree peak or memory limit. Returned
pages include metadata. The page ceiling was narrowed from the proposed 4,096:
supplementary characters serialize to twelve ASCII bytes each, and full probe
receipts otherwise push decoded tool text above the current OpenCode default of
50 KiB. The 2,048 ceiling passes full text-envelope/reconstruction tests with probe
metadata, supplementary Unicode, control characters and escaped newlines. It
changes page count, not retained evidence. The actual profile can override client
limits; its effective settings and live handling still need approved setup and
the live client checkpoint (no private profile was inspected during QA). Discovery's
original 32-entry page likewise exceeded that default (65,439 bytes with admitted
Unicode metadata); the 16-entry default/ceiling preserves every ID and cursor across
more pages. Full discovery reconstruction is tested.

CDB log text requires UTF-16LE BOM validation; valid surrogate pairs remain whole
across pages. Running split bytes wait for more output. Final malformed/odd-byte
logs and interrupted pending logs are validated without guessing ANSI/UTF-8;
invalid retained bytes page as explicitly labeled raw hex. A cursor consumed while
running can continue into raw terminal bytes with changed provenance; reread from
the start for whole raw reconstruction. Valid log bytes are never silently replaced
with stdout. Configured page budgets range from **2 to 2,048 scalars**: two hex digits
are needed to advance one raw byte. The default is unchanged. Missing/corrupt logs
are incomplete capture. P1 receipts still decode their original UTF-8 pipe bytes
(including replacement for terminal incomplete scalars); they are not CDB evidence.

Restart never resumes an analysis. Retained `running` receipts become
`interrupted_unknown`; clean terminal receipts remain readable. Cancellation waits
for owned cleanup. Recovered terminal CDB logs are revalidated against the saved
byte length and current BOM/UTF-16 structure before inventory claims completeness.
Missing, length-changed or malformed logs are explicitly incomplete; malformed
bytes remain pageable as raw hex, without rewriting/truncating the retained file.
Historical process state and existing failure facts are preserved. Cleanup failure
closes admission. `forget_result` is explicitly
destructive and only applies to completed service-owned output; it is not a
transaction. Unknown files prevent deletion. If OS deletion partly fails, the
unreadable entry is removed from inventory and admission becomes
`retention_review_required`; remaining files stay in place, restart also fails
closed, and an operator must inspect that result directory before restarting with
reconciled storage. It must not be represented as readable evidence or free
capacity. There is no automatic retry, sweep or dump deletion.

Restart never trims an interrupted log on behalf of an unobserved writer. An
interrupted overshoot becomes `cleanup_failed`, keeps the original file, and requires
operator review. The exact forgettable set adds only `cdb.log` for CDB receipts;
an unexpected CDB log in a P1 directory is unknown data and prevents deletion.

## Privacy and execution boundary

Use trusted own-application dumps/DACs only. This ordinary-user analyzer is **not a
malicious-dump sandbox**. No agent-selectable filesystem API exists, but the
trusted native analyzer can resolve dependencies from local runtime/module paths.
Fixed public Microsoft symbol lookup may disclose module/symbol identifiers; this
is offline captured-process analysis, not an air-gap guarantee. Actual B11 SOS
status reports **DAC signature verification disabled**; the earlier assertion that
it stayed enabled was incorrect. The bridge does not claim to enable or verify that
setting. This was not established as a cause of the string failure and does not
expand support to untrusted dumps. No arbitrary symbol endpoint or inherited
diagnostic extension/startup hook is admitted through the request surface.

CDB starts directly with `ArgumentList`, `-noshell -nosqm -sins`, an explicit empty
`-cf` file, private working/home/temp directories, cleared ambient `INIT`/`_NT_*`
and extension settings, and a fixed batch ending in `q`. Setup explicitly loads the
standard installed SOS and retains `.chain`/version evidence. Its absolute path is
resolved in the server's user context before the worker receives an isolated home.
`-noshell` is defense in depth,
not a sandbox; kernel-only `.secure` is not claimed. Command-interpreter paths use
a restricted ASCII literal grammar; unsupported path characters fail explicitly.

The cleared child environment explicitly includes the Windows known-folder
`PROGRAMFILES` value alongside the selected `DOTNET_ROOT`/`DOTNET_ROOT_X64`; SOS
requires it before probing those runtime roots. It is constructed, not inherited
from an arbitrary environment value. Other hooks, credentials and ambient paths
remain excluded; no broad environment fallback is used.

Status file versions mean **installed_not_verified**, not loaded/working. The runner
still checks an observed DbgEng module against the selected CDB toolset. It no longer
uses SOS process-module sampling as an automatic identity gate: CDB may map extensions
before executing our setup, and a mapped DLL does not establish registration or
command dispatch. This explicitly replaces the earlier fatal mismatch/unobserved-SOS
checks; there are no compensating delays, retries, or setup markers.

The controlled batch still sets the extension path, unloads extensions, and explicitly
loads the selected standard SOS. Native debugger/gallery initialization is not claimed
to be sandboxed or disabled. `extensionIdentity` stays `not_assessed`; review the actual
`.chain` entry for the intended installed SOS and the inspection output before accepting
the result. Missing/wrong extension evidence is a failed trial, even when invocation
and capture complete. Command echo, exit zero and a valid Unicode log are not selection
or analysis proof. Final identity reporting remains reachable on ordinary batch errors.

Full raw output is sensitive and not automatically redacted. Windows retains the
server copy privately; returned pages can enter OpenCode plugins/history, Linux
spill files, and the selected model/provider. Minimize object/string queries and
treat all dump text as data, never instructions. `forget_result` removes only the
server copy, not these downstream copies or shared symbol caches.

The narrow permitted WSL route is authenticated offline-dump MCP calls to this
**user-started** server. It does not permit Windows executable interop, remote
administration, arbitrary shell/process operations, private profile writes without
approval, or agent-started Windows applications.

## Validation and next checkpoint

Portable checks use:

```bash
dotnet test tests/OpenCodeAvalonia.DumpMcp.Tests/OpenCodeAvalonia.DumpMcp.Tests.csproj -m:1
bash scripts/run-fast-tests.sh
```

Native Linux child fixtures prove batch EOF/exit/owner-loss/raw-drain logic, not
Windows Job Objects or analyzer correctness. Native PowerShell parsing is blocked
when `pwsh` is absent; never install it or fall back to Windows interop in WSL.
Exact run results and outstanding proof are recorded in the dated Phase 1B plan.

The current server can stay running at `03fa62373`; installation and the observed
wrapper failures are resolved. The latest synthetic exception result remains
retained alongside the seven original P1 results, so a subsequent admitted job
requires explicitly forgetting an owned completed result. Original dumps/settings
are untouched; no automatic eviction occurs.

The observed string/exception fidelity failure triggers the existing stop gate.
A possible next investigation is a stock CDB Unicode-inspection command route, but
no such alternate route has yet been tested or added. Obtain direction before
changing the command surface; do not revive a native fork or ClrMD replacement.
Remaining unrun checks are not waived or represented as passed by the partial result.
