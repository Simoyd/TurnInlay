# Windows offline dump MCP — Phase 1

This is a standalone, non-product **capability probe for Windows evaluation**, not a
validated Windows release or a persistent analyzer-session service. Linux tests
cover HTTP MCP, typed commands, job ownership, raw output, import, and deterministic
child-process fixtures. Actual OpenCode MCP calls now **passed** representative
Windows runtime, heap, object, GC-root and selected-stack checks, along with the
fixed EOF/cancellation/helper-owner-loss recipe and public cancellation/retention
checks. **Unicode preservation failed:** the pinned analyzer's console converter
discards non-ASCII text. This is an analyzer fidelity limitation, not a connection
failure; do not infer that missing characters were absent from the dump. Phase 2
is not implemented or finalized; exact observations and unrun checks are in the
active plan.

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
one foreground console, checks an existing x64 .NET 10 SDK, privately prepares
`dotnet-dump` **10.0.750501** from explicit nuget.org configuration using runtime
roll-forward, then starts the server. The launcher uses process-local PowerShell
execution-policy bypass for this operator-selected script, not a machine policy
change. No GUI, service installation, global tool install or automatic upgrade is
performed. Missing SDK/package access fails startup. .NET 8 analyzer roll-forward
to the installed runtime still needs Windows proof.

Default private sibling roots are:

- `%LOCALAPPDATA%\OpenCodeAvalonia\DumpMcp\state` — server/dependencies, token,
  pairing material, results, scratch and symbol cache.
- `%LOCALAPPDATA%\OpenCodeAvalonia\DumpMcp\inbox` — completed input bundles.

Existing roots with broader ACLs are refused, not silently rewritten. Do not run
elevated. Keep the console open; Ctrl+C requests shutdown and owned-analysis
cleanup. The foreground console is required: the server selects UTF-8 console code
pages, the piped workers/analyzer retain that console association, and normal server
exit restores the prior code pages. Missing or changed console encoding fails closed
rather than silently treating ANSI analyzer bytes as UTF-8. This does **not** repair
the analyzer's upstream non-ASCII filtering before output encoding. No agent should
launch this starter through WSL interop.

To import your own existing captured dump while starting, use the **same starter**
from a Windows console (this is setup, not a debugger command or output relay):

```bat
Start-DumpMcp.cmd -ImportDump "C:\captures\own-application.dmp"
```

Optional `-StateRoot`, `-Inbox`, `-BindAddress`, `-AllowedPeer`, and `-Port` select
explicit operator-owned locations/networking. No token is passed on the command
line. Import validates a Windows x64 CoreCLR minidump, holds the source read-only,
copies it to a fresh private bundle, and writes `ready.json` last. It never moves or
deletes the original. Interrupted imports without the manifest remain invisible;
there is no automatic recursive cleanup. Reimport is explicit and makes another
copy. Import is **not an MCP tool** and cannot select a live process or capture one.
No manual manifest authoring is needed. Optional matching binaries/PDB/runtime
assets can be placed by the operator in that private bundle before analysis; no
agent-selected asset path or download URL is exposed.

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
memory export or native debugger surface is provided.

An admitted call returns a job ID promptly. Read until terminal, continuing every
`nextCursor`; reads do not extend deadlines or rerun analysis. `server_status`
recovers IDs after an HTTP disconnect. A fresh batch analyzer opens the dump for
each inspection; the fixed stdin probe is evidence gathering, not preserved
session semantics. `semanticStatus=not_assessed` always distinguishes invocation
completion from meaning: exit zero is not analysis success. Both text and structured
content carry state/cursors. The fixed probe records raw unescaped marker
observations, invalid-command recovery, thread-selection evidence, EOF,
cancellation, and helper owner loss. Marker collisions are not trustworthy RPC
framing. The user-started Windows run now proves the bounded recipe and a public
cancellation during heap analysis; it does not prove every interruption point or
collision-free persistent sessions.

Defaults are one active job/no queue; 600-second wall-clock analysis/probe budget;
5-second cleanup budget; 64 MiB **combined raw stdout/stderr bytes** per job; eight
retained slots/512 MiB raw-output budget; 2,048 Unicode scalar values per output
page and 16 dumps per discovery page. The server owns these settings, not tool
callers. No automatic eviction/retry or RAM ceiling is promised. Prefix bytes are
preserved on output breach; incomplete terminal UTF-8 is displayed with replacement
characters, while raw byte counts remain exact. Runtime output measurement is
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
more pages. Full discovery reconstruction is tested. The fixed probe includes an
invalid-command Unicode sentinel to check actual analyzer fidelity on Windows.
That check **failed**: Unicode remained intact in MCP metadata but vanished from
the raw analyzer echo/error. Tagged `CharToLineConverter` source retains only tab
and U+0020–U+007F (handling CR/LF separately). The MCP's byte capture and paging do
not restore text the analyzer already discarded. A server-owned file-log comparison
is a possible follow-up experiment, not a selected replacement or exposed tool;
it also has known REPL error/marker and native-marshalling coverage limits.

Restart never resumes an analysis. Retained `running` receipts become
`interrupted_unknown`; clean terminal receipts remain readable. Cancellation waits
for owned cleanup. Cleanup failure closes admission. `forget_result` is explicitly
destructive and only applies to completed service-owned output; it is not a
transaction. Unknown files prevent deletion. If OS deletion partly fails, the
unreadable entry is removed from inventory and admission becomes
`retention_review_required`; remaining files stay in place, restart also fails
closed, and an operator must inspect that result directory before restarting with
reconciled storage. It must not be represented as readable evidence or free
capacity. There is no automatic retry, sweep or dump deletion.

## Privacy and execution boundary

Use trusted own-application dumps/DACs only. This ordinary-user analyzer is **not a
malicious-dump sandbox**. No agent-selectable filesystem API exists, but the
trusted native analyzer can resolve dependencies from local runtime/module paths.
Fixed public Microsoft symbol lookup may disclose module/symbol identifiers; this
is offline captured-process analysis, not an air-gap guarantee. DAC signature
verification stays enabled; no arbitrary symbol endpoint or inherited diagnostic
extension/startup hook is admitted.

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

Native Linux child fixtures prove worker stdin/EOF/exit/error/drain logic, not
Windows Job Objects or analyzer correctness. Native PowerShell parsing is blocked
when `pwsh` is absent; never install it or fall back to Windows interop in WSL.
Exact run results and outstanding proof are recorded in the dated Phase 1 plan.

The resumed investigation has completed the representative runtime/heap/object/root,
paging, selected-stack, fixed lifecycle, public cancellation and retention checks
directly over MCP. The server remains ready/idle; seven results are retained, leaving
one slot. Controlled timeout/output-cap/changed-dump/server-restart checks and
non-default persistent selection have not been proven on Windows. Capture metadata
does not identify the application's exact source revision, so the observed root is
not by itself a leak diagnosis.

Next, design should use the recorded evidence to resolve Unicode capture and
command framing before finalizing Phase 2 in the same plan. No debugger-command
relay or additional user setup is needed for the working ASCII/type/address path.
Do not equate the fixed probe's zero exit with full capability acceptance, and do
not substitute Linux fixtures or a successful `help` invocation for unrun Windows
checks.
