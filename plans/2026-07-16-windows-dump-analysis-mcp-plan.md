# Windows Dump Analysis MCP — Two-Phase Plan

Original proposal: 2026-07-16. Resumed: 2026-10-31.

Status: Plan v1 — Phase 1 implementation-ready following the repository-required security/execution-boundary review and owner reconciliation; Phase 2 is evidence-gated. No implementation or Windows proof is claimed.

## Outcome And Authority

Give this WSL-hosted agent direct, iterative access to managed state in existing Windows `.dmp` files through a Windows-native MCP server. The user starts the Windows program; the agent stays in WSL and performs the investigation. No debugger-command relay, second Windows agent, or manual transcript copying.

The user's explicit sequence is **design now → build Phase 1 → user starts Windows server → design performs real MCP investigation and finalizes Phase 2 → build Phase 2**. Phase 1 is a deliberately useful capability probe, not the complete persistent-session service. Phase 2 is planned below but is not authorized for implementation by the Phase 1 handoff.

Scope: offline managed .NET dump inspection. `dotnet-dump` is the internal analyzer, not a live-debugging interface. Exclude live attach/capture, breakpoints/stepping, WinDbg/CDB, native/Skia/GPU diagnosis, arbitrary Windows commands, remote administration, UI, auto-start service installation, multi-user hosting, and hostile-dump sandbox certification. “Offline” means a captured process, **not an air-gapped machine**; fixed public Microsoft symbol downloads are permitted in the proposed setup.

Current authority remains `AGENTS.md`, `worktree-flow`, and the user's request. This plan does not grant WSL-to-Windows executable interoperability, external profile writes, installation, publication, or cleanup. The future bounded MCP calls are the requested new route; build must document that narrow route without weakening the existing Windows execution boundary.

## Workspace And Ownership

- Sole active plan: this file; it replaces the deferred text in place at the user's request. No competing plan or historical-plan rewrite.
- Task worktree: `$HOME/source/repos/worktrees/OpenCodeAvalonia-windows-dump-mcp`.
- Branch: `ai/windows-dump-mcp`; base: `babdb47143acd52212bb36ce986b06fa90db525f`; initialized, unchanged upstream gitlink: `86706faf99be0d88087172eb833a4a652208ee80`.
- Planning writes only this Markdown file. Repository-required local plan handoff commit follows final review/hygiene; no integration, push, or cleanup.
- Implementation stays in this retained worktree. Suggested non-product owner: `tools/OpenCodeAvalonia.DumpMcp`, matching tests under `tests/`, operational guide under `docs/playbooks/`. No Avalonia dependency, product `src/` change, sample orchestration, or upstream edit is needed.
- Terminal subtraction: **none** for Phase 1; there is no existing implementation to preserve. Phase 2 removes the Phase-1-only probe surface after its evidence is retained; no compatibility promise or dual backend is implied.

## Evidence And Design Consequences

| Evidence | Consequence |
| --- | --- |
| Official diagnostics release `10.0.750501`, source `ad724c4b85e7ae775e42f393c6e95a7557a57954`, targets .NET 8; single-file distribution is framework-dependent. | Pin this analyzer initially. A self-contained server would not supply its child runtime. Initial supported target is Windows x64 / x64 CoreCLR dump; other architectures are explicit unsupported results, not silent fallbacks. |
| `Analyzer.Analyze` executes repeated `-c` commands then `exit`; normal process exit is a reliable invocation boundary, not command semantic success. | Phase 1 uses one requested inspection per child invocation plus server-owned setup/context and `exit`. Return whole-invocation output, not invented per-command attribution. |
| Redirected stdin has `<END_COMMAND_OUTPUT>` / `<END_COMMAND_ERROR>` markers in `ConsoleService`; these are test-runner framing, fixed and unescaped. | Phase 1 includes a fixed persistent-hosting probe. Phase 2 must not infer a stable RPC or safe output delimiting merely from a happy-path marker. |
| Some commands print errors and return normally; other errors throw. | Separate transport/process completion, output completeness, and semantic interpretation. Do not classify success with a catalogue of SOS English error phrases. |
| Startup loads `DOTNET_DIAGNOSTIC_EXTENSIONS` and adjacent `extensions/*.dll`, enables symbol lookup, and can enable logging via environment. | Server owns analyzer path, working directory, minimal environment, extensions absence, symbol setup and output destinations. An allowlist of command names alone is insufficient. |
| Current OpenCode source supports remote Streamable HTTP, static headers, `oauth:false`, cancellation, and text/structured results. Actual call deadlines differ from some schema descriptions. | Use supported MCP, not a second REST API. Long analysis owns a server-side job/deadline; do not depend on an assumed client call timeout. |
| This app selects `<environment-root>/config`, with project overrides, rather than always `~/.config/opencode`. External edits are not proven hot-reloaded; no host MCP-admin API was found. | Register once in the actual profile-global config. Plan one controlled OpenCode/host restart, not environment switching. Never recover private built-in sidecar endpoint/auth to force a reload. |
| WSL mirrored mode supports Windows `127.0.0.1`; NAT usually needs the host gateway address. | Verify native Linux networking at setup; do not assume loopback, change WSL mode, or bind all Windows interfaces. |
| MCP C# SDK `2.3.0` provides ASP.NET Core Streamable HTTP and explicit stateless mode; current OpenCode uses the initialize handshake. | Pin SDK `2.3.0`, use its protocol handling, and prove compatibility with this actual client. Do not add legacy SSE or a custom protocol. |

Source references: [dotnet-dump usage](https://learn.microsoft.com/en-us/dotnet/core/diagnostics/dotnet-dump), [diagnostics release](https://github.com/dotnet/diagnostics/releases/tag/v10.0.750501), release source `src/Tools/dotnet-dump/Analyzer.cs`, `src/Microsoft.Diagnostics.Repl/ConsoleService.cs`, `src/Microsoft.Diagnostics.ExtensionCommands/Host/{RuntimesCommand,SetSymbolServerCommand}.cs`, and `src/Microsoft.Diagnostics.DebugServices.Implementation/{ServiceManager,Runtime,SymbolService}.cs`; [SDK release](https://github.com/modelcontextprotocol/csharp-sdk/releases/tag/v2.3.0), [SDK HTTP transport](https://csharp.sdk.modelcontextprotocol.io/v2/concepts/transports/transports.html), [MCP transport security](https://modelcontextprotocol.io/specification/2025-11-25/basic/transports), [WSL networking](https://learn.microsoft.com/en-us/windows/wsl/networking), [tool runtime roll-forward](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-tool-install), and [OpenCode schema](https://opencode.ai/config.json).

Local client anchors: `upstream/opencode/packages/core/src/environment.ts:66–88`, `global.ts:11–24`, `v1/config/mcp.ts:44–59`; `packages/opencode/src/config/config.ts:272–274,412–443,656–679`, `config/variable.ts:33–85`, `mcp/index.ts:237–338,439–467,624–681`, `mcp/catalog.ts:38–80`, and `session/tools.ts:402–495`. Host anchors: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:466–498`, `OpenCodeSidecarConnectionSecurity.cs:57–120`, `OpenCodeServerProcess.cs:614–624`. Source is evidence, not running-profile proof.

## Adopted Decisions For Review

All entries are **planned**, except D1's planning-only allocation which is **used**. The primary owns this list; consultation suggestions are not separate adopted decisions.

| ID | Decision, rationale, and follow-up |
| --- | --- |
| D1 | **used:** keep one plan in the exclusive worktree; no product/config mutation during design. Preserve this worktree for build and locally commit the final plan per repository handoff policy. |
| D2 | **planned:** standalone .NET 10 ASP.NET Core MCP tooling, SDK 2.3.0, `/mcp`, stateless transport. Named analysis state is application-owned and independent of MCP connection IDs. No product or custom REST dependency. |
| D3 | **planned:** Phase 1 batch subprocess plus a fixed stdin probe. This provides useful analysis before committing to uncertain persistent framing. Phase 2's reuse mechanism is an evidence gate, not a speculative embedded SOS framework. |
| D4 | **planned:** typed inspection operations, never arbitrary command strings, paths, URLs, executable names or shell fragments. Keep the boundary enforceable while providing object/root/stack exploration. |
| D5 | **planned:** trusted single-user local-machine service, private inputs/results, authenticated exact endpoint, no browser access or general Windows execution. This is not an OS sandbox against malicious dumps/native DACs or a hostile same-user process. |
| D6 | **planned:** fixed public Microsoft symbol lookup plus private cache, verified target DAC/signature behavior retained. This avoids making the user fetch standard runtime assets manually. Downloads expose symbol/module lookup identifiers, not an intentional dump upload; no air-gap guarantee. No user-supplied symbol URL or interactive credentials. |
| D7 | **planned:** one active Phase 1 analysis job, explicit busy/cancel/status/paged-result semantics, no queue or automatic analysis retry. Long heap/root queries justify a small in-process job owner rather than long MCP calls; no durable scheduler/database. Bind child lifetime to the server from Phase 1, including owner loss; do not defer orphan prevention to Phase 2. Limits below are provisional probe budgets, not dump-size or product contracts. |
| D8 | **planned:** portable managed build output in WSL; Windows-owned launcher performs Windows dependency preparation/startup. Require existing .NET 10 SDK for initial developer-tool startup; privately install the pinned analyzer with documented runtime roll-forward, then prove it. No global tool/runtime installation or WSL Windows execution. |
| D9 | **planned:** profile-global registration with secret-file interpolation, minimal permissions, and one restart at a safe boundary. Actual external profile/token writes require explicit scoped setup authority at build time; never request the user paste credentials or edit config manually as the normal route. |
| D10 | **planned:** retain the earlier multiple named session / 15-minute idle caching intent for Phase 2, but finalize its mechanism and numeric resource budgets after Phase 1 evidence. Preserve vs reopened must be truthful. No automatic fallback can conceal an unproven persistent-session mechanism. |

## Phase 1 — Build-Ready Capability Server

### P1.1 Delivery, Startup, And Pairing

Build one console-hosted server (no GUI/Windows service) and deterministic tests. Build can produce portable managed `net10.0` output using `UseAppHost=false`, with a Windows operator launcher and sanitized configuration template. Do not cross-run Windows binaries or use a Windows-RID packaging route from WSL. Generated archives, pairing material and diagnostics remain outside tracked content.

The Windows launcher, **run by the user**, uses a trusted Windows-local working/state directory, checks x64 and the existing .NET 10 SDK, prepares the server, privately installs `dotnet-dump` **10.0.750501** using `--tool-path` and `--allow-roll-forward`, and launches the server. Reuse only a matching private tool install; no ambient `dotnet-dump`, global install, floating version, automatic upgrade, machine PATH change, or silent prerequisite installation. Use an explicit NuGet source configuration. Record actual analyzer/host runtime versions in authenticated status. Missing SDK/package retrieval is a precise startup prerequisite failure, not an instruction to relay debugger commands. .NET-8-tool-on-.NET-10 compatibility is a first Windows proof item, not assumed validated.

Prepare paired local configuration without exposing secrets in chat/logs/Git: one random bearer secret, private Windows copy, and a private Linux profile-owned copy (not a reference into a disposable task worktree). The future build/setup action needs narrow explicit authorization to write that Linux profile entry/secret; Windows provisioning is performed only by the operator-started launcher. Use protected local transfer of the prepared pairing bundle, no public upload or shared secret in arguments. If delivery/setup cannot be completed without an additional user action, report that exact prerequisite rather than claiming startup alone was sufficient.

At setup, inspect **only WSL-native networking** to choose one configured endpoint. Loopback is preferred when reachable. NAT requires the exact Windows WSL-facing address and allowed Linux peer; no `0.0.0.0`, port forwarding, LAN tunnel, automatic network-mode change, or silent fallback. Windows startup checks the selected address locally. A required scoped firewall allowance is an explicit operator consent/setup boundary, not permission to disable the firewall. Endpoint/auth data must be paired before restarting OpenCode; do not make the user copy analyzer output.

Register `windows_dump` in the selected profile's existing `opencode.json`/`opencode.jsonc`, preserving unrelated settings. Supplied session guidance suggests `~/.local/state/opencodeavalonia/v0.1/sidecar-state/config/`, but build must establish the actual owner/filename without dumping config values. The current flat remote shape is supported by both the inspected source and published schema:

```jsonc
{
  "mcp": {
    "windows_dump": {
      "type": "remote",
      "url": "http://<approved-local-endpoint>/mcp",
      "enabled": true,
      "oauth": false,
      "headers": { "Authorization": "Bearer {file:./secrets/windows-dump-token}" }
    }
  }
}
```

This is a merge fragment, not a replacement config or a runnable literal URL. Preserve `$schema`, validate the selected schema/source shape and permissions, apply only after scoped approval, and restart the host/OpenCode at an idle boundary. A restart stays in the same Linux environment. If the server is started after client initialization, do not promise auto-reconnect; use a supported reconnect action if available or the same controlled restart.

### P1.2 Boundary And Input Ownership

- Authenticate **every** MCP request before exposing capabilities or dump metadata. Validate exact Host and peer; reject any browser Origin (no browser client is supported), no CORS, and no proxy-forwarded peer trust. Bind only the configured local-machine interface. Bearer HTTP is confined to the trusted same-machine link; Internet/LAN confidentiality or hostile local administrators are not claimed.
- Use one operator-configured private Windows inbox of completed dump bundles and a separate service-owned result/cache root. The MCP accepts opaque dump/result IDs, never caller-selected filesystem paths. A bundle contains the `.dmp`, optional matching binaries/PDB/runtime assets, and non-secret capture metadata (source revision, capture context, architecture/runtime if known). Discovery returns minimal labels/metadata, not private absolute paths or file contents.
- Reject traversal, rooted paths, device/UNC paths, alternate data streams and reparse aliases at the input boundary. Recheck selected file identity and hold a read-sharing handle denying modification/deletion during analysis; no hostile concurrent same-user filesystem replacement guarantee. Changed/deleted/unreadable/in-progress dumps return explicit failure. No dump deletion, arbitrary upload/download, arbitrary file-read, or raw memory-export tool.
- Windows native libraries can resolve dependencies from local runtime/module paths. “No arbitrary filesystem access” means **no agent-selectable filesystem API**, not an OS-enforced claim that the trusted analyzer reads only the inbox. Server runs as the ordinary user, not elevated; trusted own-application dumps/DACs only.
- Start the exact pinned analyzer directly with `ProcessStartInfo.ArgumentList`, without shell parsing. Give it an explicit minimal environment, private working/temp/cache locations, no diagnostic extensions, no `DOTNET_STARTUP_HOOKS`/profiler or diagnostic logging injection, and no inherited provider/MCP credentials. Verify no unapproved adjacent extensions; retain DAC signature verification. Standard Microsoft symbol downloads are server-controlled; do not expose symbol/path configuration as tools.
- All logs are metadata-only by default. The **full server-side capture** is sensitive and stored privately on Windows. Returned pages enter the existing OpenCode plugin, session-history, Linux spill-file and selected model/provider path; they are not confined to Windows or transient context. `forget_result` removes only the server-owned copy, not those downstream copies. Minimize object/string queries, never reproduce credentials in plans or reports, and treat dump text as data rather than instructions. Full raw output is not guaranteed automatically redacted; no new redaction or client-retention subsystem is included.

### P1.3 Small Tool Surface And Analysis Path

Names below communicate the contract; implementation may choose clearer local names while preserving behavior. No compatibility aliases are required.

| Tool | Required behavior |
| --- | --- |
| `server_status()` | Sanitized server/build/analyzer/runtime identity, backend readiness/failure category, supported target/operations, limits, active job/result inventory. No process/environment dumps or secret/config echo. |
| `list_dumps(cursor?)` | Bounded discovery of completed admissible bundles with opaque IDs and minimal capture metadata; expose next cursor rather than silently omit entries. |
| `start_inspection(dump_id, operation, arguments)` | Validate a discriminated typed operation, admit only if idle/capacity exists, return a job/result ID promptly, execute exactly one inspection plus server-owned setup/context/exit. No arbitrary SOS text, extra flags or shell. |
| `start_capability_probe(dump_id)` | Admit a server-defined probe recipe only; collect batch/redirected-stdin behavior, command framing, state retention, semantic-failure examples and shutdown evidence. No custom recipe or command string. |
| `read_result(job_id, cursor?)` | Return current status, termination/exit facts, completeness, elapsed time, observed analyzer peak-memory metric with its definition, bounded raw-output page and next cursor. Ordinary reads do not rerun or extend analysis deadlines. |
| `cancel_inspection(job_id)` | Terminate only this service's owned analyzer; report cancellation only after reap/drain. A failed cleanup leaves admission closed and reports that condition. |
| `forget_result(job_id)` | Delete only that completed service-owned output/result, never a dump or active job; unknown or active IDs fail. No broad cleanup primitive. |

Initial typed operations cover: runtime/version/module/thread listing; managed stacks (optional validated numeric thread selection); `eeheap -gc`; heap statistics; type- or method-table-filtered object listing; object/array inspection; `gcroot`; async state-machine inspection; finalizer queue; GC handles; monitor locks; exception inspection; approved-command help. Render addresses as validated hexadecimal integers and options from explicit enums/booleans. Type filters are data with verified analyzer quoting, not unparsed command suffixes. Build must inspect and test each admitted grammar against the pinned command definition. Do not admit `collect`, `ps`, generic `sos`, arbitrary `help` targets, extension loading, logging/file-export commands, arbitrary `setsymbolserver`/`setclrpath`, or `runtimes` signature-disabling flags.

Follow the whole producer/consumer chain: MCP request → auth/typed validation → immutable dump lookup → single-job admission → pinned child and controlled symbols → bounded stdout/stderr capture → process exit/reap → explicit result state and pages → agent's next object/root query. No source-only placeholder or disconnected success path satisfies Phase 1.

Result states distinguish running, completed invocation, failed process/start, timed out, cancelled, output-limited and cleanup-failed. Also return `semanticStatus=not_assessed` unless a specific trustworthy structured result exists. Exit zero is not a passed analysis. Keep stdout/stderr provenance and fixed setup/inspection recipe identity; do not claim to attribute an aggregate `-c` transcript to individual commands. Include status/cursors in concise text as well as structured output so the current client cannot hide them; validate effective client limits, not only default byte limits. An HTTP disconnect does not rerun or cancel an admitted job; the agent can retrieve it from status. Server restart loses in-memory jobs; retained files are never represented as running/resumed analysis.

Phase 1 owns shutdown and orphan prevention: stop admission on shutdown, terminate/reap owned analysis, and bind analyzer lifetime to the server even if the owner exits unexpectedly. Use an appropriate Windows containment mechanism (for example, kill-on-close Job Object ownership established before analysis runs); do not rely on parent-process exit or stdin EOF to kill a busy analyzer. Never sweep unrelated PIDs after restart. Restart inventories only service-owned retained results, marked interrupted/unknown where no terminal receipt exists; it never resumes an analysis automatically.

### P1.4 Fixed Capability Probe And Earliest Falsifier

The probe is a finite operation using the same child ownership, output and deadline machinery, not a general debugger endpoint. Include:

1. Actual installed analyzer version and launch; open a representative dump and identify runtime, managed threads/stacks and heap statistics. Missing heap/DAC is a limitation, not a pass inferred from `help`.
2. Redirected-stdin startup marker; successful safe commands; a fixed deliberately invalid command; subsequent valid-command recovery; numeric thread selection and retained selection; known error-printed-with-normal-completion behavior where applicable; EOF/exit behavior.
3. Record raw boundaries and marker collisions/ambiguities. Do not treat a marker match as a trustworthy per-command semantic result. Supplement with a deterministic collision fixture in tests; never manufacture real-dump proof.
4. A fixed termination probe can stop its own analyzer after reaching a known readiness barrier, proving cancellation/reap without sleep-based guessing. Include owner-loss containment proof through the same delivered program/MCP route (a fixed private helper owning a real analyzer can exit while the outer probe observes termination). Do not crash the service and require the user to restart it, expose PID/arbitrary-executable controls, or rely on sleep-based guesses. Test timeout and oversized output deterministically in WSL; confirm the actual Windows child-containment behavior after startup.

**Earliest decisive check:** from the actual WSL OpenCode session, discover the authenticated server, inspect a real Windows dump's runtime/heap, retrieve an object and GC-root chain, and page the resulting output. Run this before expanding session recovery, caching, or embedded-host architecture. A Linux fake process or C# test client proves only its own path, not this one.

### P1.5 Deliberate Probe Budgets

These are server-owned configurable operational defaults, **not compatibility contracts or performance claims**. Agent tools cannot raise them. Status exposes effective values. Build records any changed value with reason; Phase 2 revises them from measurements. Tests use deterministic short budgets without weakening production behavior.

| Control | Initial value and trigger | Visible boundary/breach, reason, and proof |
| --- | --- | --- |
| Active analysis | 1 child/probe job, no queue | Concurrent start returns `busy`; read/cancel remain available. Smallest useful capability probe, not claimed multi-agent session support. Prove concurrent admission/cancel behavior. |
| Invocation/probe deadline | 600 seconds wall-clock, includes opening and symbol retrieval | Kill owned child at deadline; preserve partial output, report `timed out`. Allows a representative large-heap query without trusting MCP timeout/progress. Not a guarantee every dump fits. No automatic rerun or widening after failure. |
| Cleanup deadline | 5 seconds after termination request | Wait for process tree exit and both streams; on failure report `cleanup-failed` and keep admission closed. Prove actual Windows containment; closing stdin is not cancellation. |
| Captured output | 64 MiB combined stdout/stderr per job | Stream to private storage, not an unbounded in-memory string. At breach terminate, preserve prefix and mark incomplete/output-limited; narrower query remains available. Prove exact boundary and multibyte output. |
| Result retention | 8 completed results, at most 512 MiB raw output | Refuse new admission until explicit `forget_result`; never silently evict evidence or dumps. These slots support iterative object/root queries and bounded disk use. No TTL or broad recursive startup cleanup. |
| Tool output page | 4,096 Unicode scalar values plus bounded metadata | Return continuation cursor; JSON escaping still must fit host limits. No line-count assumption. Verify full round-trip reconstruction, Unicode and host truncation. |
| Discovery page | 32 entries | Return cursor; this is display pagination, not a cap on admissible dumps. |

No arbitrary dump-size or analyzer-memory cap is adopted before measurement; single admission plus deadline/output ownership bounds service activity but **does not promise protection from exhausting Windows RAM** on an oversized trusted dump. Measure peak memory during Phase 1 and decide the appropriate Phase 2 admission/resource policy from that evidence.

### P1.6 Build Validation And Handoff

The next primary is **build**, end-to-end, not a split implementation/QA handoff. Build owns implementation, tests, docs, and local commit. Required foundation: real MCP adapter, safe dump lookup, typed analyzer execution, complete result/cancel path, actual fixed probe, and operator-startable delivery. Stubs/registrations alone are not a phase deliverable.

Run the earliest portable executable falsifier first: MCP initialize/tools/list/call using the SDK over an actual local HTTP endpoint with a deterministic owned child fixture. Validate unauthorized access/Host/Origin/peer rejection, command grammar, path rejection, job lifetime, exit-vs-semantic status, cancellation, pipe draining, page completeness and output limits. Do not call an LLM to judge any test or maintain prompt scorecards. Inspect operator scripts directly and parse/test them with already-installed native tooling where possible; no Windows interop or tool installation.

Add the matching tooling tests to `OpenCodeAvalonia.sln`; run focused tests then `bash scripts/run-fast-tests.sh`, exact failed-test reruns after fixes, and `git diff --check`/conflict scans. No existing slow risk group is reached by a standalone tool unless implementation changes its protected mechanism; reassess if scope grows. No custom sidecar or UI proof is needed for this standalone server. Windows-only startup/analyzer/probe tests remain **not run** until the user starts the server and the next phase checkpoint occurs; do not disguise them as Linux passes.

Build updates the operational guide, repo-map/plans routing/current-state only for truthful new tooling status, and the narrow agent workflow statement permitting the user-requested authenticated dump-only MCP while preserving all other Windows restrictions. Risk-boundary policy edits require the recorded review and targeted agreement check. Local task commit includes implementation, tests/docs and this ledger; never include private dumps, symbols, output or pairing material. No push/closeout/cleanup.

The Phase 1 handoff must include the exact local commit, delivery location, one Windows starter, any genuine SDK/firewall/profile-approval prerequisite, expected endpoint/tool names, what was actually tested, and the next prompt: **start the server, reconnect/restart this Linux host if required, then ask design to perform the Phase 1 evidence checklist**. Call it a Phase 1 probe ready for Windows evaluation, not completed Windows dump tooling.

## Design Checkpoint After User Startup

The design agent remains non-implementing: call the authorized dump MCP, inspect its evidence and relevant source, and update **this same plan only**. Reading dumps may create analyzer caches and private results; it must not mutate the captured application or product source. No direct Windows process launch. If the running Phase 1 server is defective, report the specific repair to build rather than implementing it during design or asking the user to issue debugger commands.

Record concise sanitized evidence for: actual profile tool discovery/auth; target architecture/runtime and asset retrieval; heap/object/root/stacks; absent/wrong/changed dump; Unicode/paged output completeness; invalid-operation rejection; process/cancellation/timeout behavior; startup/dependency identity; redirected-stdin framing and semantic-error limitations; large-query timing/peak memory; reconnect and result availability. Exact dump identity belongs in private evidence, not unnecessary private paths/content in Git. Only claim categories actually exercised.

Then adopt/reject the Phase 2 mechanism once. If persistent command framing cannot be made trustworthy within the reviewed boundary, do not add prompt-phrase catalogues, retries, hidden replays, or embedded-host internals by default. Present the smallest choice: maintain explicitly stateless batch analysis with named dump references, or separately approve an evidenced programmatic-host change. That is a later human decision only if actual proof makes it necessary.

## Phase 2 — Planned Foundation, Final Contract Pending Evidence

### P2.1 Retained Sessions

Intended capability remains multiple named independent analysis sessions, including two opening the same immutable dump independently. One analyzer per active session, serialization within a session, and explicit resource admission across sessions. Use the proven mechanism from Phase 1; MCP connections/restarts must not silently substitute for analysis-session identity.

Desired tools: `open_dump(session_id,dump_id)`, typed `run_inspections(session_id,operations)`, `refresh_session`, `list_sessions`, `close_session`. Retain inventory, status, paging and operation cancellation. Keep `close_all_sessions` only as an explicitly permission-gated operator action if still needed; it must not let an ordinary agent destroy another agent's work accidentally. Single-user concurrent agents are trusted but independently named, not separate security tenants. Duplicate session ownership must be explicit rather than silently replacing an active session.

At **15 minutes idle**, unload the analyzer while retaining the immutable dump reference; no in-flight inspection is idle. Successful execution/refresh resets activity; reads of historical output do not. `refresh_session` returns `preserved` only if the original live analyzer/state survived, otherwise `reopened` with lost selections/caches explicitly reported. Reject changed/missing dumps. `close_session` terminates/reaps then forgets only that session. State is not persisted across server restart; no session replay/history reconstruction. Final active/cached counts and memory budgets depend on measured Phase 1 resource use.

### P2.2 Finish The Proven Investigation Path

Finish the command grammar needed by observed investigations, structured metadata where genuinely available, trustworthy per-operation boundaries, and complete paged results. Retain raw evidence separately from interpretation. Default-thread/runtime state changes must be explicit in requests/results; never represent a reopened analyzer as preserving them. Keep nonsemantic engine failures separate from normal completion. No generic commands, native-debugger extension, live processes or new public product APIs.

Extend the proven Phase 1 shutdown/cancel/failure/Windows containment ownership to multiple and idle sessions; finish archive hygiene limited to service-owned outputs and validated secure startup/global registration documentation. Preserve operator-started foreground operation; background auto-start and installer/service management remain optional expansion, not missing scope. Ensure absent server/config has a clear unavailable result without polling it as a repair or secretly starting Windows processes.

### P2.3 Final Acceptance

Reprove the actual Windows-to-WSL MCP path against the exact Phase 2 build and representative private dump. Show iterative heap/object/GC-root investigation, two independent named sessions (including the same dump), serialization and cancellation, explicit preserved/reopened idle behavior, changed-dump rejection, bounded output/admission, semantic-status honesty, and shutdown/close without orphan analyzers. Apply focused deterministic tests, canonical fast suite, applicable Windows MCP proof, docs and local commit. Source-only, fake-child or successful `help` proof cannot replace this.

Before the second build prompt, revise this plan with the observed evidence, finalized session mechanism/budgets, precise scope subtraction, required tests and any genuine blockers. Phase 2 is not build-ready today; **its remaining uncertainty is exactly why Phase 1 exists**.

## Review, Validation, And Continuity

Focused read-only consultations completed:
- Analyzer hosting/source: `review-178a8996ddf3`; batch completion, stdin markers, runtime distribution, command/extension/symbol hazards.
- Current client/config route: `review-6f1144ee4a09`; profile-global selection, schema/permissions, timeout/output path, restart and authority boundaries.

Required review completed: `review-f76a7d4d0e41`, one independent security/execution-boundary lane covering endpoint/authentication, Windows process/filesystem authority, external profile setup, and truthful two-phase acceptance. The reviewer found the central Phase 1 path present and identified two necessary corrections: owner-loss containment belonged in Phase 1, and output disclosure needed the actual OpenCode persistence/provider path. Both are adopted and repaired above. The primary also made peak-memory measurement available through results and required visible text status/cursors. No new product capability or authority expansion was introduced; targeted owner reconciliation is sufficient, with no new general review wave. This is repository-triggered narrow review, not max-confidence. No separate product/UI review is warranted.

Validation now: source/document investigation **passed**; artifact hygiene **passed** (`git diff --check`, complete plan/delta review, conflict-marker and targeted stale-status scans, scope/status/history/hooks preflight); independent risk review **passed** with the two findings reconciled in the plan (source-only, not runtime proof); implementation/build/tests **not applicable** to this plan-only turn; Windows runtime/MCP/private-dump proof **not run**. Some optional documentation/source URLs returned HTTP 404; usable authoritative references were found, and no accepted claim depends on a missing page. No private configuration, dump, credentials or Windows install state was inspected.

## Flat Done Ledger

- [x] Re-read designated proposal and current authority; allocate/verify exclusive worktree and save bootstrap before broad discovery.
- [x] Trace analyzer and current client/config mechanisms; adopt the two-phase scope and proof boundary.
- [x] Specify complete Phase 1 foundation, safety, delivery, tests and local handoff; outline Phase 2 and evidence gates.
- [x] Complete required boundary review and reconcile its findings in the sole plan.
- [x] Validate final artifact hygiene and local handoff preflight.
- [ ] Build and locally validate/commit Phase 1 in a later build turn.
- [ ] User starts Windows server; design performs actual MCP/private-dump capability investigation.
- [ ] Finalize Phase 2 from evidence and obtain the second explicit build prompt.
- [ ] Build/validate/document/locally commit Phase 2.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk / status | Authority or resource needed | Next action / accepted bypass |
| --- | --- | --- | --- |
| Windows execution | Actual analyzer/transport proof **not run**; intentional phase boundary, not a Phase 1 planning blocker. | User starts the delivered Windows program, as explicitly agreed. | Design investigates through MCP after startup. No interop or command relay bypass. |
| Runtime/tool/network setup | Windows x64/.NET 10 SDK, package and public-symbol reachability not verified. | Existing Windows SDK; operator-started private preparation; actual network path/firewall consent if needed. | Phase 1 startup reports exact prerequisites; first proof checks analyzer roll-forward and transport. No automatic machine install or open-interface fallback. |
| Profile registration/pairing | External writes **not authorized in this plan-only turn**; current host hot-reload unavailable. | Narrow approval for the selected Linux profile config/secret and protected pairing delivery; one controlled host restart. | Build prepares/applies only the approved minimal registration. No raw config/secret sharing or private built-in endpoint access. |
| Representative dump | Availability/contents **not inspected**. | Existing private completed dump with sufficient managed memory; optional matching build/runtime assets. | Discover in private inbox; fixed Microsoft symbol retrieval handles standard assets; missing private assets or missing heap is a named evidence limitation. |
| Persistent analyzer framing | Not established; Phase 2 mechanism intentionally open. | Phase 1 stdin/real-dump/failure evidence. | Finalize in design after proof; no hidden stateless fallback represented as preserved state. |
| Local plan handoff | Required review and artifact hygiene/preflight **passed**. | Repository-required plan-only local commit. | The containing Git commit/final response identify the durable handoff; no integration/publication or implementation is implied. |

No bypass is accepted. No additional product choice is required from the user now; setup authorization is obtained at the actual external-write boundary, and a changed Phase 2 mechanism requires a decision only if evidence makes it necessary.

## Next Owner Action

Next primary: **build Phase 1 only** in this retained worktree after the user's explicit implementation prompt. Use the containing plan-only Git commit and final response as handoff identity rather than a self-referential hash in this file. Stop after Phase 1's honest local handoff so the user can start Windows; do not implement Phase 2 or claim Windows success before the planned design checkpoint. Any external profile/secret write still needs the narrow setup authorization described above.
