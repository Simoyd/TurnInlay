# Windows Dump MCP — Final Phase 2 Plan

Original proposal: 2026-07-16. Final planning: 2026-10-31.

Status: Plan v2 — implementation-ready after focused execution/data-boundary review and owner reconciliation. Windows native artifact/toolchain availability and G0 remain unverified execution prerequisites. This is a plan, not implementation or runtime acceptance; a later explicit **build** prompt is required.

## 1. Outcome, Scope, And Workspace

Finish the Windows-native offline managed-dump service so the agent stays in WSL, uses typed MCP tools, and independently performs deep investigation. Preserve all current inspection capabilities, fix Unicode/error capture end to end, and support multiple named retained sessions with honest idle/reopen/cancellation behavior. The user only starts/restarts the Windows delivery; no debugger-command relay or second agent environment.

- Current worktree: `$HOME/source/repos/worktrees/OpenCodeAvalonia-dump-mcp-probe`, branch `ai/dump-mcp-probe`, candidate `ffce3e52316f59761d0a6b7338f688979c5b0c10`; base local `dev_local` is `f6c1751fd923c80b292ad220686e40abcdcd8d28`. Upstream OpenCode gitlink remains `86706faf99be0d88087172eb833a4a652208ee80` and needs no changes/integration for this task.
- This is the sole active plan. Historical Phase 1 design, source/QA, deployment, secret relocation and detailed Windows evidence are retained at `ffce3e523` in this same file's Git history; use `git show ffce3e523:plans/2026-07-16-windows-dump-analysis-mcp-plan.md` when detail is needed. The concise evidence below remains current.
- Only this plan is written during design. Build stays in the retained worktree, owns tests/docs/validation and additive local commits, and does not push/integrate/clean up without new authority. Prior local closeout authority was consumed.
- Owner remains non-product tooling under `tools/OpenCodeAvalonia.DumpMcp` with matching tests. A separate worker project/source-adaptation directory under `tools/` is appropriate; exact helper/file inventories are not locked. No product `src/`, Avalonia UI, sample shell, or `upstream/opencode` change is required.
- Supported target remains Windows x64 / x64 CoreCLR dumps; the representative target is .NET 10. Preserve existing supported command behavior, not SOS console formatting byte-for-byte. No live user-process attach/capture, native debugger, arbitrary Windows execution, general file API, automatic service installation, multi-user tenancy, or hostile-dump sandbox claim.
- Keep the tracked repository MCP registration and `~/.opencode-dump-mcp/windows-dump-token` private home file. **No v0.1/profile, token, firewall, or endpoint change is needed or authorized by this plan.** Native builds and Windows verification execute only in the operator-started Windows context, never through WSL interop.

## 2. Evidence And Selected Direction

### Verified baseline

Phase 1 implementation is `d02d8b2bc`; registration/closeout is `f6c1751fd`; runtime evidence is `ffce3e523`. Portable tests passed 93/93 and the canonical fast suite passed 2,694 with eight existing skips. Actual advertised MCP calls—not just a bootstrap client—proved runtime/heap/object/root inspection, selected managed stacks, pagination, EOF, public cancellation, fixed helper-owner loss, argument rejection and retention controls.

The representative dump reports 1,828,978,576 GC allocated bytes and 1,855,643,648 GC committed bytes; these are not live-object or process-working-set measures. A limited root query found an Avalonia dispatcher/timer route to the main window, demonstrating capability, not a leak. The complete fixed probe took 10.689 seconds and observed 1,293,447,168 bytes peak working set for an individual analyzer. The target/server were .NET 10 while the analyzer ran on .NET 8; .NET-10 analyzer roll-forward was not proved. Capture source revision is unknown.

**Runtime failure:** the fixed `é漢字😀` suffix survived in MCP metadata but vanished from analyzer echo/error output. The pinned `Microsoft.Diagnostics.Repl.CharToLineConverter` retains only tab and U+0020–U+007F. An independent selected-stack request also produced an analysis error with process exit zero. Consequently neither stdout, a clean exit, nor in-band markers establish full fidelity or semantic success.

### Alternatives reconciled once

| Route | Decision and evidence |
| --- | --- |
| Keep CLI and repair decoding / console code pages | Rejected: characters were discarded before encoding; original text is unrecoverable downstream. |
| Use `logopen` as the canonical result | Rejected: wrapper logging bypasses the ASCII filter for some output, but REPL parsing errors/markers bypass the wrapper, writes can fail silently, and native formatting loss remains. No partial log/stdout fallback. |
| Use public ClrMD only | Rejected for this scope: useful structured APIs exist, but no public parity for `clrstack -a` arguments/locals, thread-nested exceptions, or all `syncblk -all` details. Removing these prototype capabilities or substituting stack roots/inner exceptions would silently narrow the promised tool. |
| Repo-owned host over the exact Diagnostics command engine, plus a pinned native text repair | **Selected.** Retains managed/native SOS analyses and caches, replaces only their hosting/output boundary, and gives the worker a real completion boundary. This is exact-version-coupled integration, not a claimed stable embedding SDK. |

The selected route is more than a managed console swap. Tagged native SOS formats wide strings through a narrow `char[8192]` buffer; `_vsnprintf_s(..., _TRUNCATE, ...)` can return -1 and omit the whole fragment. The Windows callback uses `LPStr`. Console code page, process ANSI code page and CRT locale are different controls. Do not solve this with locale guessing or an ANSI/UTF-8 fallback.

## 3. Adopted Decisions For Review

All entries are **planned**, except P1's planning allocation is **used**. These replace the earlier provisional Phase 2 choices; the primary owns this one register.

| ID | Decision, reason and follow-up |
| --- | --- |
| P1 | **used:** reuse the current worktree and one plan; preserve Phase 1 evidence in Git. No product/config edits in design. |
| P2 | **planned:** one repo-owned out-of-process analyzer worker per live session; reuse exact pinned Diagnostics/SOS engine and existing typed operations. Separate native/global analyzer state across processes and serialize within each worker. No alternate engine or CLI fallback. |
| P3 | **planned:** repair the full reached native/managed text path, including supplementary Unicode, explicit string lengths and formatting overflow; replace REPL output with a lossless console sink and framed private IPC. G0 below is the first discriminator. |
| P4 | **planned:** preserve existing operator semantics, including locals/arguments, nested exceptions and all-lock details. Change repo-owned preview MCP APIs cleanly for sessions; update callers/tests/docs without aliases or replay bridges. |
| P5 | **planned:** two live workers, eight total named sessions, one operation per session, 15-minute idle unload, explicit refresh/reopen and no implicit analysis retry. Bounds and failure behavior are in §7. |
| P6 | **planned:** retain auth, private inbox/file leases, minimal child environment, verified DAC handling, private results and Job Object ownership. No native code/DAC runs in the MCP server process. |
| P7 | **planned:** pin source/package/build provenance and preserve licenses. Native text repair requires an operator-side MSVC/CMake toolchain or its already-built exact artifact; availability is unverified and no installer is authorized from WSL. |
| P8 | **planned:** retain actual existing result data/read-forget behavior, with missing new capture provenance explicitly unknown. No receipt rewrite, silent historical-data deletion, or claim that pre-fix results acquired Unicode fidelity after upgrade. No backward compatibility for obsolete MCP request shapes is required. |
| P9 | **planned:** portable executable checks first; exact Windows G0 and final acceptance through the user-started delivery. Native proof is not replaced by managed echo, source review, a fake child, or a successful `help`. |

## 4. Engine Construction And Complete Output Repair

### 4.1 Exact dependency boundary

Use Diagnostics source **`ad724c4b85e7ae775e42f393c6e95a7557a57954`** / released `dotnet-dump` **10.0.750501** as the initial source/dependency identity, not floating `main`. The verified NuGet tool archive contains the matching DebugServices, DebugServices.Implementation, ExtensionCommands, SOS.Hosting, symbol/file-format libraries, ClrMD **4.2.747901**, System.CommandLine **2.0.0-beta5.25210.1**, and native payload layout. The exact individual hosting-package versions and ClrMD pin were not found on the checked public library feeds; **do not guess independent package replacements**.

Restore/extract the exact tool-package closure as build input, use explicit managed references in the isolated worker project, and deploy only the required dependency closure. Do not run its CLI executable, invoke its `Analyzer` class, inject private fields, rewrite IL, or enable diagnostic extensions. Keep the MCP SDK 2.3.0/server dependency graph separate from the worker's pinned command-engine graph. Target the repository's .NET 10 baseline; prove compilation and actual worker launch rather than assuming runtime compatibility from metadata.

Maintain a narrow tracked source patch/provenance record for the reached native text implementation and managed hosting changes. Materialize the exact upstream source in an ignored build area, apply only that reviewed patch, and build the Windows native payload in the Windows operator context. No new OpenCode submodule, upstream publication, full command-algorithm rewrite, or runtime download of a floating patched binary. Produce **one identified worker bundle** covering source/patch/package identity, architecture and exact digests of the worker, adapted managed hosting/callback assembly and native payload together. Verify the actual pair selected for loading before target/command admission; a correct native DLL beside a released/stale managed host must fail readiness. Receipts identify the exact pair actually loaded, not just a source version or native digest. Deliberate managed/native mismatch rejection is required proof.

The adapted SOS/native and managed callback pair is **private to this worker**; it is not a drop-in replacement for WinDbg or other external hosts. Build it from source in its own output bundle; never patch the released package cache or an existing installed analyzer in place. Keep external public command meanings and Microsoft DAC verification intact while changing only the private text/hosting boundary. Preserve the existing deployed payload until the operator deliberately replaces it; saved evidence must not imply the replacement was already run.

Preserve Diagnostics MIT notices and all dependency licenses. In particular, the included native DiaSymReader has Microsoft .NET Library redistribution terms; do not relabel the whole closure as MIT or discard notices.

### 4.2 Worker composition and invocation

Compose the pinned `Host(HostType.DotnetDump)`, command registration, `ServiceManager`/container, `DumpTargetFactory`, `SymbolService`, `ContextService` and `SOSHost` as demonstrated by the tagged Analyzer, but supply a repo-owned `IConsoleService` before target/service construction. Omit REPL, command history, file-logging wrapper, extension scanning and automatic arbitrary symbol configuration. Upstream's own reflection-based service registration may remain; no runtime mutation of private Analyzer internals is permitted.

The worker accepts typed validated operations/context only. The server and worker use the same operation contract; no arbitrary command, command suffix, executable, file, symbol URL or environment override crosses MCP. Internal rendering to a pinned command invocation remains bounded and audited. Preserve the current eighteen operation families:

| Families | Required behavior retained |
| --- | --- |
| Runtime/version/modules/threads/help | Native process-module inventory as well as managed runtime facts; actual debugger-index/OS-thread mapping; approved typed help only. |
| Managed stacks | Explicit thread selection and all-thread inspection; arguments/locals when requested, not a substitution with stack roots. |
| GC heap/statistics/type/MT enumeration/root | Existing filtering, counts/bytes, root limits and stack-root exclusion; no assertion that allocation equals liveness. |
| Object/array | No-fields/details/range behavior; faithful names, characters and strings under the explicit output budget. |
| Async/finalizers/handles/monitors/exceptions | Current option meanings, including tasks/completed/fields/statistics, registered-versus-ready finalization, handle kinds, all-lock details and thread-nested exceptions. Do not reinterpret `nested` as only `InnerException`. |

Add a typed context-selection operation for runtime/thread defaults; returned context identifies the selection actually used. Existing per-operation thread selection, where retained, is an explicit state change and must be reflected in the returned context, never silently reset or confused with a managed-thread array index. Validate the complete request before changing context. Support Unicode letters/marks in safe type-filter data rather than retaining the ASCII-only substring restriction; this does not authorize raw expressions or extra flags.

### 4.3 Lossless text contract

Trace the entire path: **captured target data → managed/native command formatter → explicit text encoding/callback → worker output record → server capture → paged MCP text**. Repair siblings reached by that path, not just the probe echo or `dumpobj`'s first string line.

- Bypass `Repl.CharToLineConverter` entirely. The repo console sink captures normal, warning, error and dispatch-exception output, preserving the text and channel. It must not swallow I/O failure.
- At the native producer, convert complete UTF-16 strings with explicit lengths to a declared UTF-8 representation **before** lossy narrow `%S`/ACP formatting. Repair reached wide-string/name/path/exception/local-value producers. Do not rely on changing console CP, process ACP, CRT locale, or only replacing the managed `LPStr` attribute.
- Replace fixed 8,192-byte output formatting with correctly sized/chunked output. Encoding, allocation, read and formatting failures must become explicit diagnostics/incomplete capture, not an omitted fragment followed by successful completion. Preserve native output severity/mask instead of ignoring it in `SOSHost`.
- The native/managed callback has one explicit UTF-8 agreement. Correct surrogate pairs, CJK, accents and combining sequences survive without normalization. Embedded NUL/control characters and invalid UTF-16 units must have an unambiguous escaped representation and original length, not disappear or silently become replacement characters.
- Audit reached upstream display/read limits. A requested value/range either completes or reports explicit truncation/unreadable/unsupported data; no hidden 4,096-character/8-KiB/64-frame limit may masquerade as the complete requested result. Missing dump pages, optimized-away locals and unavailable runtime metadata remain honest analysis limitations, not fabricated values.
- Full-fidelity capture means no silent loss introduced by this pipeline for supported returned data; it is not a promise that a dump contains all process state or that SOS diagnoses every corrupt-DAC condition. Normal command return remains `semanticStatus=not_assessed` unless an actual structured failure is known.

### 4.4 Separate data and completion

Use one private worker IPC channel that ordinary analyzer text cannot write to directly; length-prefixed UTF-8 records carry operation ID, monotonically ordered output sequence, channel, payload and completion/failure. A private pipe with user-scoped access or parent-owned inherited handles is sufficient; no TCP listener, public RPC, generic remote execution or transport plugin is needed. Keep raw stdout/stderr separate as worker diagnostics; unexpected output/protocol corruption cannot be mistaken for result frames.

Completion is emitted only after synchronous command dispatch returns/throws and all earlier output is flushed/accounted for. A single output owner orders records and latches capture/IPC failures, including failures inside native callbacks where exceptions may be swallowed by upstream code. The parent never accepts a complete receipt without the matching terminal record and full sequence. Marker-looking strings are ordinary payload, not parser controls. A missing/oversized/malformed/out-of-order frame fails that operation, terminates the affected worker and marks output incomplete; no resynchronization guesses or automatic replay.

Preserve the distinct outcomes: accepted/running, completed invocation, dispatch failure, engine/process failure, cancelled, timed out, output-limited, resource-limited, capture failure and cleanup failure. An error diagnostic may accompany a normally returned command; preserve it without claiming semantic success. Captured text is unredacted sensitive data, not instructions.

## 5. Named Session And Job Behavior

Keep stateless MCP transport; analysis sessions belong to the server, not MCP connection IDs. One worker owns one immutable dump target, runtime/context and engine caches. Calls are serialized on its analysis thread because native SOS has global/single-threaded state. Different sessions use different processes, even for the same dump.

| Tool/behavior | Final contract |
| --- | --- |
| `open_dump(name,dump_id)` | Reserve a unique bounded display name, allocate an opaque session ID and an asynchronous opening job. A duplicate name is an error, not replacement of someone else's active worker. Return admission promptly; opening success appears in the job's terminal result. |
| `start_inspection(session_id,operation,arguments)` | One typed operation per job; reject a busy/cached/closed session explicitly. No queue, command-text input or implicit reopening. Preserve actual context and output attribution. This cleanly replaces the old dump-ID-per-call request shape. |
| `refresh_session(session_id)` | Live usable worker: `preserved` and renew idle activity. Cached worker: admit an opening job and initially report `reopening`; only its terminal result may say `reopened`, explicitly losing prior selections/caches. No pretend preservation or hidden replay. |
| `list_sessions()` / `server_status()` | Bounded session name/ID/dump reference, ready/opening/running/cached/closing/failure state, current context, idle time, engine identity and effective budgets. Never echo tokens, raw environment or private absolute paths. |
| `close_session(session_id)` | Stop new admission, cancel/reap any operation/worker, release target/lease, then forget only that session. Existing result artifacts remain until explicit forgetting. Never report closed while cleanup is unresolved. No `close_all_sessions` in the ordinary tool surface. |
| `read_result`, `cancel_inspection`, `forget_result`, `list_dumps` | Retain their bounded semantics. HTTP disconnect does not cancel or replay admitted work. Cancellation targets only the named job/session worker; other sessions remain intact. Forget removes completed service-owned output only, never dumps/caches/home secrets. |

Opening acquires/rechecks the existing dump/manifest identity and holds the lease while live. Initial opening failure releases the failed session/name but retains the job result. After an established session loses its worker through cancel/timeout/output/resource/fatal failure, retain only its last successfully opened immutable dump reference as `cached`, with cause and lost-state reporting; a later explicit refresh may reopen it. Recheck identity after idle unload; changed/deleted dumps fail, not retarget silently.

After **15 minutes without active operation or successful refresh**, terminate/unload an idle worker and retain its name/reference. An in-flight operation is never idle; result-page reads do not prolong a session. Session identity/context is not persisted across server restart. Never infer restored sessions from retained result files. Preserve current interrupted-result reporting and fail-closed partial-forget handling.

## 6. Ownership, Safety, And Result Retention

Retain existing authentication on every request, exact Host/peer checks, Origin rejection, no proxy-peer trust, private Windows inbox/results, completed-bundle IDs, reparse/traversal/device/ADS rejection, read-sharing leases and Windows x64/CoreCLR checks. Trust remains one ordinary user and their own dumps/DACs, not a hostile-dump sandbox or security isolation among that user's agents.

Bind the waiting worker to its kill-on-close Job Object **before** sending target/operation admission. Child job handles are not inherited. Main-server exit, pipe loss and worker faults cannot leave analyzers running. Cancellation/timeout/resource/output failures kill the affected worker if cooperative completion is unavailable; reap/drain before releasing its slot. A cleanup failure closes further analyzer admission and leaves status/results readable; do not sweep unrelated PIDs or silently retry.

Keep a minimal child environment, no provider/MCP credentials or diagnostic extensions, fixed public Microsoft symbol source/private cache, DAC signature verification and exact managed/native bundle identity. Do not load native engine/DAC code into the HTTP server. Native build/dependency preparation is operator-local startup work, never an MCP tool accepting commands or source URLs.

Reuse the current private result/receipt owner where possible, rather than replacing it with a scheduler/database. Preserve the seven actual Phase 1 results and their read/forget access; missing new engine/fidelity attribution is explicitly `unknown/pre-fix`, never upgraded to validated Unicode. No receipt rewrite or broad deletion is required. This is protection of concrete retained evidence, not a general old-client compatibility promise. New receipts identify session, operation/context, source/patch/native build identity, capture completeness, observed working set and committed-memory measure separately. These are process metrics, not target live memory.

MCP pages must keep status/cursors in client-visible text as well as structured content. Bound the entire serialized text envelope, not only raw character count; sequence/paging must reconstruct the complete captured text, including across split multibyte characters. Never silently omit error output to fit a page. Returned pages still enter plugins/history/spill files/model providers; forgetting the Windows copy does not remove those copies.

## 7. Deliberate Operational Defaults

These are server/operator-owned defaults, not compatibility or dump-size guarantees. MCP callers cannot raise them. New/changed values require reason and affected proof in the execution ledger; an observed limit failure is not permission to widen-and-retry automatically.

| Control | Final initial value / ownership | Trigger, visible behavior, rationale and proof |
| --- | --- | --- |
| Live workers | **2**, global server admission | Minimum useful independent-session concurrency; further open/reopen returns capacity/busy, never evicts another live session. Test two real sessions, third rejection and release. |
| Total named sessions | **8**, including live/opening/cached/closing | Bounds cached-reference lifetime; explicit close frees names. No automatic reference eviction. Test count and duplicate-name races. |
| Session display name | **1–64 Unicode scalars**, no control characters | Reject invalid/overlong input rather than truncate/normalize; compare names ordinally and never use them as filesystem paths. Keeps the eight-session inventory within its metadata envelope. Test Unicode boundary and duplicate names. |
| Per-session work | **1 admitted operation**, no queue | Concurrent request returns busy; separate sessions can progress. Test actual overlap, not a second call arriving after completion. |
| Idle unload | **900 seconds**, monotonic clock | Unload only idle worker; refresh/operation completion renews; result reads do not. Test accelerated deterministic clock and actual worker release/reopen. |
| Operation/open deadline | **600 seconds**, wall-clock including target/DAC work | Terminate affected worker, retain incomplete prefix, `timed_out`; no implicit reopen/retry. Existing duration preserved. |
| Cleanup deadline | **5 seconds** after termination | Drain/reap owned tree; failure closes analyzer admission. Existing value retained and must be re-proved for persistent workers. |
| Private committed-memory ceiling | **2 GiB per worker Job Object**, at most two live jobs | OS-backed committed/private allocation ceiling, **not** a working-set/mapped-file/whole-machine RAM ceiling or automatic termination guarantee. The observed ~1.3-GB working set motivates concurrency caution but does not prove commit fits. Measure both in G0. Worker/server latch positive allocation-failure or delivered job-limit evidence, then terminate the affected worker as `resource_limited`. A fatal exit without such evidence is `engine_failure`, not guessed OOM. A denial handled internally without observable evidence may return normally: keep `semanticStatus=not_assessed`, report the enforced ceiling, and do not claim either detected breach or failure-free analysis. Explicit operator configuration changes need recorded proof. |
| Output/results | Existing **64 MiB combined capture per job**, **8 results / 512 MiB**, server owned | At output breach terminate affected worker, retain prefix and explicit incompleteness. Refuse admission when retention is full until explicit forget; never evict evidence. Include every output channel in the bound. |
| MCP pages | At most **2,048 scalars**, **16 discovery entries**, and **32 KiB serialized text envelope** | Retain tested character/count ceilings; explicit byte envelope leaves room below the current client's 50-KiB default. Reduce a page and return cursor, never drop content. Test worst-case escaping plus full receipt metadata; changed profile limits remain observable, not modified. |
| IPC record | **64 KiB encoded record**, fixed protocol owner | Large text is chunked before framing; reject oversized length before allocation and terminate the affected worker. A frame limit is not a truncation limit. Test exact edge, malformed lengths and split Unicode. |

Job memory limits deny allocations rather than automatically killing a worker; ordinary completion-port notifications are not a universal delivery guarantee. Keep allocation enforcement, observed failure, capture completeness and semantic assessment separate. The worker owns latching surfaced managed/native formatter allocation failures; the server owns latching delivered job-limit signals and terminating the affected worker. Test both a caught/reported allocation denial and an internally handled/no-notification case, as well as a fatal failure, without pretending an unobserved event caused a session transition.

Do not add a target dump-size ceiling, automatic memory polling/recovery loop, global machine reservation service or auto-start service. If the representative workload needs a different memory setting, collect committed-memory evidence and change the explicit configured budget—not an invisible fallback. No arbitrary whole-machine OOM protection claim.

## 8. Implementation Order And Earliest Falsifier

### G0 — establish the chosen mechanism before session expansion

1. Restore the pinned closure, construct the minimal repo-owned host/sink and native text patch, compile/type-check references, and run the earliest available portable tests of the real shared conversion/sink/IPC code. A managed echo alone is not the native gate. Do not add fallback/log scraping or keep expanding lifecycle machinery when this core path fails.
2. The first operator-started Windows candidate must run the **same production native formatter/callback and managed command path** with accented Latin, CJK, combining characters, supplementary characters, embedded NUL/control data, literal old markers and text exceeding 8,192 formatted bytes. Test native object/exception/name output, not just command echo. Compare exact expected characters/escaped code units and lengths.
3. Use a non-sensitive .NET 10 fixture dump with known rooted values, arrays, async chain, locals and nested exceptions, plus the existing representative dump. A test-only Windows harness may create the fixture from **its own launched/contained fixture child only**, under explicit operator verification startup; it accepts no external PID/process/path and exposes no MCP capture/attach tool. Keep fixture dump/results private and out of Git. This is deterministic test-data preparation, not a product live-debugger feature.
4. Exercise a dispatch error, a normally returned analysis error, an invalid address, non-default thread selection, and a subsequent valid command in the same worker. Prove all output/error records precede genuine completion and marker-looking data cannot terminate the operation. Inject capture failure and formatting overflow; neither may result in complete success.

**G0 is not run today.** Its complete Windows proof is required before accepting the engine and declaring Phase 2 finished. Run available representative checks early; Windows-only proof remains an explicit gate, not an excuse for new compensating architecture. If Windows execution is not yet available, source construction may continue only with the unproved claim clearly recorded; no clean acceptance. If the selected mechanism itself fails G0, stop the affected path and return the cause/smallest coherent repair for design rather than inventing another backend.

### Terminal subtraction and first-pass foundation

No candidate merge is currently required: code baseline is already integrated, and the current branch adds evidence only. Before replacing the mechanism, remove the complete task-scoped obsolete CLI/process-per-inspection path, REPL marker parser, fixed Phase 1 capability-probe implementation/tool, console-code-page workaround, and private CLI installation/executable-version probe. Remove their superseded test assumptions and docs; preserve actual dumps, token, caches, saved results, baseline Git history and the proven auth/inbox/result/Job Object mechanisms. Do not retain CLI/logging fallback or alias the old dump-ID request shape.

Then implement the complete source foundation: isolated lossless host/native patch and packaging; framed worker invocation/error/capture owner; named session/context/open-refresh-close behavior; concurrency/idle/resource enforcement; job/result/paging integration; operator startup and verification receipts. Exact files/classes can change with simpler evidence-backed implementation. This plan is for direct **build**, which owns end-to-end code/tests/docs/proof, not a source-only implementation handoff.

## 9. Windows Delivery And Acceptance

- Keep one operator-started foreground program and the existing endpoint/token/registration. Do not install or run Windows tools from WSL, invoke Windows CI, alter firewall/profile settings, or install machine prerequisites silently.
- **New prerequisite:** building the native patch needs a suitable Windows MSVC/CMake toolchain in addition to the existing .NET 10 SDK, unless an exact previously built/pinned native artifact is already available. Check this first in the operator-owned preparation path. Availability is unknown; missing tooling is a named build/artifact blocker, not a reason to ship the unpatched DLL. Preserve pinned sources/patches and all license notices in delivery.
- The Windows startup/verification action prepares the private exact payload, reports its source/patch/native identity, and makes preparation failures available as bounded private setup-result diagnostics through management/status tools when the managed server can start. No manual compiler/debugger transcript relay is the normal route; setup/build execution is not remotely callable as a general MCP operation. Missing .NET needed to start the managed service remains an operator prerequisite.
- User involvement remains starting/restarting the Windows candidate; native prerequisite installation, if missing, needs explicit operator approval outside the repo task. Do not promise a single restart if G0 requires a repair iteration. This remains the final implementation phase, not a new broadly scoped phase.
- Update current-state, operational guide, repo-map/solution/test routing and this ledger to the actual result. Keep the plan's proposed features separate from live implementation truth. Never publish tokens, dumps, native private results or machine-specific logs.

### Required proof matrix

| Area | Acceptance |
| --- | --- |
| Fidelity/completion | G0 passes through actual Windows MCP with exact native/managed Unicode, long output, error/partial output, no marker collisions or silent overflow. Test every retained operation/option family, including locals/nested/all-lock meaning. |
| Sessions/context | Two independent targets, including the same dump; real per-session serialization/concurrent progress; non-default thread/runtime selection preserved within one session and isolated from another. |
| Lifecycle | Deterministic idle clock plus Windows unload; preserved versus reopened truthful; close/cancel/timeout/observed resource failure/output breach release only owned processes; handled allocation denial is classified truthfully even without a notification; owner loss and shutdown leave no workers; cleanup failure remains fail-closed. |
| Data/storage | Changed/missing dump rejection after unload; read leases while live; result sequence and Unicode pagination; exact byte/count ceilings; full/partial/restarted receipts; existing P1 evidence stays readable/forgettable and labelled unverified/pre-fix; partial forget remains explicit. |
| Safety/deployment | Auth/Host/peer/Origin and path/extension/argument rejection; minimal environment, signature checking, exact managed/native bundle identity and stale/mismatched pair rejection, no arbitrary operations; actual operator startup and setup-failure visibility. |
| Repository | Focused managed/shared-native tests first, exact failed-test reruns, `bash scripts/run-fast-tests.sh`, appropriate Windows-native verification, license/source provenance, `git diff --check`, current docs and local commit. No LLM-based tests or subjective Markdown scorecards. |

Keep Windows-only checks `not run`/`blocked` until exercised. Source review, a passing portable suite, captured bytes or a zero exit never substitutes for them. No unrelated slow risk group is automatically required; run reached groups if implementation expands into their protected paths. The .NET/Windows toolchain gap blocks that proof/artifact, not unrelated planning or portable construction.

## 10. Evidence Sources, Review, And Ledgers

Technical consultations (read-only, not plan adoption): `review-a9d783576c3e` mapped public ClrMD coverage and exact package availability; `review-d68c537e3f0c` traced hosting/native text and packaging. The primary selected preservation of current capability over public-ClrMD-only narrowing. No private dumps or credentials were supplied to those consultations.

Key sources: Diagnostics commit above, `src/Tools/dotnet-dump/Analyzer.cs`, `DebugServices.Implementation/{Host,CommandService,FileLoggingConsoleService}.cs`, `Microsoft.Diagnostics.Repl/{ConsoleService,CharToLineConverter}.cs`, `SOS/SOS.Hosting/{SOSHost,SOSLibrary,DbgEng/DebugControl}.cs`, `SOS/Strike/{util,strike}.cpp` (`StringObjectContent`, `OutputVaList`, locals and nested exceptions), `eng/Build-Native.cmd`, and release NuGet payload. [Diagnostics source](https://github.com/dotnet/diagnostics/tree/ad724c4b85e7ae775e42f393c6e95a7557a57954), [released package](https://api.nuget.org/v3-flatcontainer/dotnet-dump/10.0.750501/dotnet-dump.10.0.750501.nupkg), [CLR marshalling](https://learn.microsoft.com/en-us/dotnet/standard/native-interop/charset), [native formatting contract](https://learn.microsoft.com/en-us/cpp/c-runtime-library/reference/vsnprintf-s-vsnprintf-s-vsnprintf-s-l-vsnwprintf-s-vsnwprintf-s-l?view=msvc-170). Alternative ClrMD 4.2.751201 source is `2e7e5d74cddb2be0ac523aedead10b90a95e71c3`; it is not selected. Exact original 4.2.747901 was available in the tool closure, not the checked standalone feeds.

Required review **passed with two bounded findings reconciled by the primary**: `review-cece3e3b3fa2` found the complete foundation present and requested (1) readiness/provenance for the actual managed/native ABI pair, not the native DLL alone, and (2) honest separation of Job allocation enforcement from breach detection/termination. Both are incorporated above with specific proof. No new architecture or functional-scope decision was needed, so no further general review wave is warranted. This is repository-triggered focused review, not max-confidence. The design agent alone writes this plan; no product/tests/operational-docs/config edits occur in this turn.

### Flat Done Ledger

- [x] Preserve Phase 1 implementation, portable proof and actual Windows evidence at the recorded Git identities.
- [x] Save unversioned final-planning bootstrap before technical discovery.
- [x] Trace native/managed fidelity and public-API parity; choose one complete mechanism, not a file-log half measure.
- [x] Specify capabilities, sessions, ownership, limits, subtraction, delivery and earliest/final proof.
- [x] Complete required focused review and owner reconciliation.
- [x] Validate plan-only hygiene; the containing Git commit/final response identify the repository-required local planning handoff.
- [ ] Receive explicit build prompt; construct the complete Phase 2 source/delivery and run available early falsifiers.
- [ ] Operator starts Windows candidate; G0 and final MCP acceptance pass, with any genuine prerequisite resolved.
- [ ] Finish docs/ledger and local implementation handoff; publication/closeout remain separately authorized.

### Manual Blocker And Bypass Ledger

| Item | Current fact / effect | Required next action / owner | Bypass |
| --- | --- | --- | --- |
| Unicode/framing | Current CLI output is demonstrably lossy; replacement engine is not built/proven. | Build selected full output/IPC path; G0 rejects partial repairs before acceptance. | None. |
| Windows native artifact | MSVC/CMake availability and patched Windows artifact are **not verified**; a real prerequisite of preserving all current SOS capabilities. | Operator-started preparation checks; report missing toolchain and obtain explicit installation approval if needed. WSL may not install/run Windows tools. | No unpatched binary or guessed package fallback. |
| G0 fixture/proof | Known-value native/managed Unicode/errors and real retained-worker tests are **not run**. | Provide contained test-only fixture preparation/verification through the operator Windows route; agent reads bounded results. | No private user-process capture or fake-only acceptance. |
| Existing evidence | Seven Phase 1 results were retained; raw output may contain secrets and has pre-fix fidelity. | Preserve read/forget path with explicit unknown/pre-fix provenance; do not silently migrate/delete. | None. |
| Token/registration | Existing repo entry/home secret/authentication work; v0.1 remains unchanged. | Reuse; an operator restart may be needed after tool-shape changes. | No global-profile change or private endpoint reload. |
| Phase 2 acceptance | Native/runtime claims remain **not run**; early portable tests cannot finish them. | Build reports exact proof statuses; user starts the delivery, agent performs actual MCP checks. | No completion-by-source-review. |

Human decisions now: **none about functional scope**. The native-toolchain prerequisite may require an operator installation decision when checked; do not conceal it as already satisfied. Optional live debugging, general capture, auto-start service management, arbitrary commands, native-memory diagnosis and other architectures remain excluded unless separately requested.

Validation of this planning turn: source/package mechanism investigation **passed**; focused independent review and primary finding reconciliation **passed** (source/plan only); final plan hygiene **passed** (complete plan/changed-scope review, `git diff --check`, conflict/stale-draft scans, status/history/conflict preflight). Product builds/tests are **not applicable** to the plan-only diff; native compilation and G0 are **not run**. The known Phase 1 Unicode test remains **failed**, not retroactively repaired by this plan.

## Next Primary Action

Next primary: **build**, after the user's explicit implementation prompt, using this Plan v2 in the retained worktree. Begin with the native/managed fidelity and framed-completion mechanism, not session-manager expansion around unproved output. Preserve current capabilities and safety; no half-fidelity fallback or unrequested public Windows power. The normal finish is a locally committed, tested delivery plus actual operator-started Windows MCP acceptance—not merely a plan, stub, portable build or zero-exit analyzer.
