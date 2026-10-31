# Windows offline dump MCP — Phase 1

This is a standalone, non-product **capability probe for Windows evaluation**, not a
validated Windows release or a persistent analyzer-session service. Linux tests
cover HTTP MCP, typed commands, job ownership, raw output, import, and deterministic
child-process fixtures. The user has started the Windows server; authenticated
bootstrap initialize/catalog/status calls from WSL **passed** and the server reports
the pinned analyzer ready. Actual OpenCode tool loading, dump analysis, symbols/DAC,
Unicode and Job Object probe evidence are still **not run**. Phase 2 is not implemented;
finalize it only after real Phase 1 evidence.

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
rather than silently treating ANSI analyzer bytes as UTF-8. No agent should launch
this starter through WSL interop.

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

## Checkout-local pairing (current user-selected scope)

The Windows starter creates a random bearer token and private `state\pairing`
directory containing `opencode-merge-fragment.json` and
`secrets\windows-dump-token`. It does **not** register the MCP in Linux. Never paste
the token or pairing bundle in chat, Git, logs, or a public upload.

The user authorized **repo-local only** setup and explicitly prohibited changing
the v0.1 profile. The retained `ai/windows-dump-mcp` task checkout now has:

- `opencode.jsonc`: Git-excluded project overlay containing only `$schema` and
  `mcp.windows_dump`, with `oauth:false` and file-based authorization.
- `.dump-mcp-local/windows-dump-token`: private Linux token copy, mode `0600`, in a
  directory with mode `0700`. This entire directory is Git-excluded.
- The original tracked `opencode.json`, including its C# LSP configuration, is
  unchanged. The overlay refers to `{file:./.dump-mcp-local/windows-dump-token}`;
  the Windows-generated merge fragment's relative path is not copied blindly.

This is **checkout-local**, not profile-wide and not automatically shared by other
worktrees. The protected root and v0.1 configuration were not modified or configured.
Open the retained task checkout as the workspace in the same Linux host, then
restart OpenCode/the host at an idle boundary if required to load its local config.
Restarting a session still attached to the protected root will not load another
checkout's file. No built-in sidecar endpoint/secrets are used to force a reload.

The private files are deliberately not committed or copied during Git integration;
retain this checkout while evaluating the MCP. Do not sweep them as generated
build output. Another checkout or any later profile-wide registration requires
its own authorized setup. No v0.1 change is needed for this local route.

Published-schema validation, preservation of the base project config, file modes,
Git exclusion, authenticated MCP initialization, seven-tool discovery, and status
matching implementation `d02d8b2bc` **passed**. Those control calls used a bounded
native Linux bootstrap client with proxy/redirect forwarding disabled; they are
not proof that this running OpenCode session has reloaded its tool catalog. No
dump-content tool was called during pairing, and no token was displayed or logged.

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
framing. Only the user-started Windows run can prove actual analyzer behavior.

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
invalid-command Unicode sentinel to check actual analyzer producer encoding on Windows;
UTF-8 fixture paging is not substituted for that proof.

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

After startup and approved pairing/reconnect, ask design to execute the Phase 1
evidence checklist directly over MCP: actual tool discovery/auth, real runtime,
heap/object/GC-root/stacks, paged output, failure/cancel/timeout behavior, fixed probe
and actual analyzer/runtime identity. No debugger-command relay is required.
Only then finalize Phase 2 in the same plan. Do not call Linux fixtures, source
inspection or a successful `help` invocation real Windows dump proof.
