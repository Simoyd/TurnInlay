# Windows Dump MCP — Phase 1B: Existing CDB/SOS Toolchain Trial

Date: 2026-10-31. Status: Phase 1B standard-installed-SOS correction implemented and portable validated; this version's containing Git commit records the local correction handoff. The earlier implementation/handoff at `84f4217c3` / `a5dedea64` is preserved below as history. Current code removes the private-copy/version-pin requirement and uses the normal installed SOS; 137 tool tests, canonical fast validation and the managed Release publisher passed. Authenticated Windows status works for the earlier deployment; corrected startup and CDB/SOS dump-analysis suitability still need operator restart/trial proof.

## 1. Direction And Scope

**Keep a thin C# bridge to an existing tool.** Phase 1B tests released Windows x64 **CDB plus SOS** against the current .NET dump workflow. CDB performs the analysis; our app selects a completed dump, supplies controlled commands, captures output, and returns it over the existing MCP connection.

This supersedes Plan v2 at `6a3cc1e55`: **do not implement its custom analyzer host, native SOS patches, C/C++/CMake build, ClrMD analysis replacement, custom framing protocol, new session framework or new memory-admission policy.** None of that plan was implemented. Preserve its history, not its requirements. Phase 2 is deferred until this simpler toolchain has been tried.

- Sole active plan: this file. Current worktree `$HOME/source/repos/worktrees/OpenCodeAvalonia-dump-mcp-probe`, branch `ai/dump-mcp-probe`, implementation baseline `e450a8a3df172fdc751aaec56bd2e2f4c5eee2d4`; local integration baseline `f6c1751fd923c80b292ad220686e40abcdcd8d28`. Upstream OpenCode gitlink remains unchanged at `86706faf99be0d88087172eb833a4a652208ee80`. The primary coordinated terminal sequential source/QA writers (`review-4d257a403414`, `review-6b645785e3d4`) and retains final review, acceptance and commit responsibility. No new closeout/publication authority is implied.
- Phase 1 code is `d02d8b2bc`; real Windows evidence is `ffce3e523`. Recover its detailed ledger with `git show ffce3e523:plans/2026-07-16-windows-dump-analysis-mcp-plan.md`.
- Only this plan is edited during design. Build works in the retained worktree and changes the non-product tool, matching tests and necessary docs. No product `src/`, sample shell or upstream OpenCode change is needed.
- Keep the existing `/mcp` endpoint, bearer token, tracked `opencode.json` and private home token file. **No OpenCode code/configuration, v0.1, firewall or token change.** A client reconnect/restart may be needed after restarting the Windows server, but not a new client integration.
- Inspect saved Windows x64 CoreCLR dumps only. No live user-process debugging/capture, arbitrary shell/file operations, remote-debugger listener, auto-start service or other-architecture claim. WSL never invokes Windows executables or installs Windows software; the user starts the Windows app.

## 2. Evidence And Questions The Trial Must Answer

The current bridge already proved real runtime/heap/object/GC-root/stack inspection, paging, EOF, cancellation, helper-owner loss and retention controls. The Unicode failure is inside the pinned `dotnet-dump` console converter, which discards non-ASCII text before our capture. It is not fixed by changing the pipe decoder. Some SOS formatting limits may exist independently of that converter.

CDB does not use the `dotnet-dump` REPL. Microsoft documents dump opening (`-z`), startup command batches (`-c`), shell disabling (`-noshell`), explicit initialization files (`-cf`), and Unicode debugger logging (`-logou` / `.logopen /u`). **Those are candidate mechanisms, not proof that all .NET values/errors survive.** Test the actual installed CDB/SOS pair and identify which layer loses text if a case fails.

The decision is whether stock CDB/SOS gives us a usable, faithful command-and-output route without rebuilding an analyzer. Do not expand the project to make a failed candidate appear successful.

## 3. Adopted Decisions For Review

`used` means implemented in the candidate, not Windows runtime acceptance. B8 remains the later evidence gate.

| ID | State | Decision and reason |
| --- | --- | --- |
| B1 | used | Reuse the existing plan/worktree and preserve baseline/evidence in Git. Implementation changes only this non-product tool, matching tests and necessary docs, not client configuration. |
| B2 | used | Use installed, released x64 CDB and prebuilt SOS. No C/C++ compilation, source fork, library rehosting or analysis SDK. B9 replaces the original private SOS installation/pin choice. |
| B3 | used | One fresh CDB process per inspection/fixed probe batch, ending with explicit quit. Process exit plus output drain is the invocation boundary; no prompt/marker-driven persistent protocol. |
| B4 | used | Keep the seven existing MCP tool names and request shapes for the trial. Existing operation-to-command translation is transport glue, not a new analysis implementation or permanent capability ceiling. |
| B5 | used | Evaluate CDB's engine-owned Unicode log as the primary text source; retain process diagnostics separately and prove actual encoding/completeness. This is not the previously rejected `dotnet-dump` logging wrapper. No silent ANSI fallback. |
| B6 | used | Preserve auth, immutable inbox IDs/leases, private output, single-job admission and Job Object ownership. CDB has broader powers than dotnet-dump, so only server-generated command batches are admitted in 1B. |
| B7 | used | Preserve existing P1 results and label their original backend/fidelity honestly. Keep original Windows installation/dumps/token intact; replace only the candidate's analyzer invocation route. |
| B8 | planned | Choose the final simple command bridge only from actual Windows results. No custom-native/ClrMD route is automatically revived on failure. |
| B9 | used | User-authorized correction: use `%USERPROFILE%\.dotnet\sos\sos.dll` in place, without a version pin, private payload copy/cache/stamp or automatic install. Resolve the exact path in the server before child environment isolation; preserve path/architecture and loaded-module identity checks and actual file-version reporting. Existing state/dependency files remain untouched. |

## 4. Tool Installation And Identity

**CDB:** use the Microsoft Windows SDK installer with **only “Debugging Tools for Windows”** selected. No Visual Studio IDE, C++ compiler or CMake is required. Installation is a one-time operator action if absent; the Windows starter detects an explicit or standard installed x64 CDB location and reports a precise missing prerequisite. It does not silently run an installer or change PATH, registry or firewall settings. Do not copy `cdb.exe` alone away from its matching debugger DLLs.

**SOS:** use the standard per-user installation at `%USERPROFILE%\.dotnet\sos\sos.dll`, with its dependencies left beside it. The user explicitly approved this change and removal of the pin after their system agent installed standard SOS and reported successful CDB loading/`!sos.help`. Neither CDB nor SOS has a required exact version. The launcher does not install, copy, upgrade, alter permissions or clean up tools. Old private payload/cache directories are ignored and retained; they are not an alternate runtime route. No target compatibility is inferred from package or file metadata.

Load that standard `sos.dll` explicitly inside the controlled CDB setup, then record actual CDB/DbgEng/SOS/runtime versions and loaded-extension identity (`.chain`/appropriate version commands). Do not silently accept an automatically selected gallery/ambient SOS copy. The installed tools are operator-owned executables, not sensitive service-result files, so the obsolete recursive private-payload ACL requirement is removed; local-path/reparse and x64 image checks remain. If loading or .NET target support fails, report it as trial evidence; do not rebuild SOS.

Keep management/status/results available when CDB/SOS prerequisites fail, so the agent can inspect bounded diagnostics without asking the user to relay debugger output. The user's normal actions are installing the prebuilt debugging component if needed and starting the updated Windows delivery.

## 5. Thin Invocation And Output Path

Required chain: **existing MCP request → existing validation/inbox lease → small CDB command translation → owned one-shot process → raw captures → existing paged result API**.

### Invocation

- Start the selected executable directly with `ProcessStartInfo.ArgumentList`, never a shell. Retain the waiting-helper/Job Object admission seam so no CDB process can escape owner-loss cleanup.
- The server owns `-z <leased dump>`, the exact symbol/cache/extension settings, `-noshell`, `-nosqm`, `-sins`, an explicit server-owned initialization file, the fixed command batch and final `q`. Do not use live-target, debugger-server/client, postmortem-registration or process-launch switches.
- Supply an explicit controlled `-cf` file (empty if setup is in `-c`) and an empty/private working directory: otherwise CDB can execute a local `ntsd.ini`. Scrub ambient debugger/symbol/extension paths, `INIT`/`tools.ini` configuration and unrelated credentials. Verify the selected extension rather than trusting ambient search order.
- `-noshell` is defense in depth, **not** a complete sandbox. `.secure` is kernel-mode only and must not be claimed as protection for these user-mode dumps. Do not admit `.create`, `.attach`, remote connections, arbitrary `.load`, scripts, aliases, writes/exports, or agent-supplied CDB expressions/command suffixes. Only reviewed server templates and typed data reach the command language.
- Retain the current operation set as simple translations where the selected SOS supports their actual meaning. Core examples include version/threads, `!eeheap -gc`, `!dumpheap`, `!dumpobj`, `!gcroot`, `!clrstack` and exception inspection. Verify exact qualified syntax/flags against the selected SOS help; debugger thread selection uses CDB context commands, not a guessed managed-thread array index. A missing/different operation is an explicit capability finding, not silently mapped to something else or reimplemented in C#.

### Capture

- Use a fresh, server-owned `-logou` file from process startup, plus separately captured stdout/stderr diagnostics. CDB's Unicode log copies debugger command-window events/commands; this is a different producer from dotnet-dump's incomplete file wrapper. **Prove** its actual byte encoding/BOM, error coverage, flush behavior and Unicode handling before treating it as authoritative.
- Retain raw bytes and source provenance. Decode the Unicode log explicitly (expected Windows Unicode/UTF-16, verified by the trial), then page text without losing split characters. Do not label arbitrary stdout as UTF-8 or quietly substitute it when the log is missing/corrupt. Such a case is incomplete/failed capture, with diagnostic bytes retained.
- Keep `read_result`'s existing request shape and client-visible status/cursor text. A small known log source/encoding addition to the result owner is sufficient; no generic codec/plugin framework or new transport protocol. Existing P1 results must remain readable/forgettable with their original provenance, not be reinterpreted as CDB logs.
- Process exit, redirected-stream drain and log finalization determine invocation completion. A zero exit is **not** analysis success. Preserve errors for inspection and keep `semanticStatus=not_assessed`; do not build an English error-phrase catalogue. Printed markers are data, never completion signals.
- Preserve current 600-second execution and 5-second cleanup limits, one active job/no queue, eight results/512-MiB retention, 2,048-scalar result pages and 16-entry discovery pages. Keep the 64-MiB per-job retained-output ceiling across all captured sources, not just stdout. Observe tool-log growth while running and terminate on breach; external file writes can overshoot between observations, so do not claim a hard filesystem quota. Retain only the admitted prefix and mark output-limited/incomplete. Test that behavior without adding a general monitoring/recovery system.
- Preserve metadata-only ordinary logs, private file ACLs, path/reparse rejection, unknown-file retention and partial-forget failure behavior. Update the exact known result-file set for the CDB log; never broaden cleanup to arbitrary files. Returned text remains sensitive and may persist in OpenCode/provider storage.

## 6. Trial Surface And Required Experiments

Reuse `server_status`, `list_dumps`, `start_inspection`, `start_capability_probe`, `read_result`, `cancel_inspection`, and `forget_result`. No new OpenCode API package or registration is needed. Update descriptions/status metadata to identify CDB and distinguish “installed/invocable” from “verified .NET analysis”; do not infer successful SOS loading from exit zero.

`start_capability_probe(dump_id)` runs a **fixed CDB-specific recipe**, not arbitrary commands. It captures tool/extension identity, target/runtime facts, representative managed inspections, controlled invalid-command/error output and normal exit. The agent follows object/root addresses using the existing inspection tool; the server does not implement those analyses.

For meaningful Unicode proof, deliver a small **C# test fixture** holding known accented Latin, CJK, combining marks, supplementary characters, long strings (>8,192 formatted bytes), marker-looking text and an exception message. An explicit operator-started verification action may create a dump of only its own contained fixture child, using existing .NET diagnostic facilities. No caller-supplied PID, live user-process capture, native compilation or MCP capture tool. Put the completed fixture/expected values in private test-owned bundles, separate from the user's original dump. One updated starter/verification action prepares this; no manual debugger commands or hand-written manifest.

| Check | Required observation |
| --- | --- |
| First executable falsifier | On Windows, open the known-value .NET fixture with stock CDB/SOS, retrieve a Unicode string and exception, and return complete text through the MCP log/page path. If text is missing, identify whether it was lost by the command, CDB logging, decoding or paging. Do this before expanding the wrapper. |
| Tool versus capture | Compare CDB's own raw Unicode log with MCP output; distinguish faithful relay from an underlying SOS command's rendering limit. A standard existing CDB inspection command may supply a demonstrated complete route, but it must be tested/disclosed—not hidden by a custom analysis fallback. |
| Representative real dump | Repeat runtime, heap statistics/layout, object lookup, GC-root chain and a managed stack on the existing imported dump; do not turn this trial into a leak diagnosis. |
| Command coverage | Report existing operation/option mappings as verified, unsupported/different, or not run. Do not claim full coverage from `help`, or implement missing algorithms merely to preserve the prototype enum. |
| Errors/long output | Invalid command/address and a subsequent valid command; Unicode exception text; output past ordinary line/buffer boundaries; verify omissions/truncation and errors are visible. Printed marker text must not end capture. |
| Lifetime/safety | Public cancellation while active, deadline, owner loss, normal exit, unavailable tools, wrong extension identity and blocked injection forms. Check no owned CDB remains; no actual shell/live attach is needed to test rejection. |
| Results | Unicode/BOM/surrogate boundaries, full multi-page reconstruction, output/retention limits, preserved old results, explicit forget of own completed results only. |

The wrapper's obligation is faithful, bounded delivery of the existing tool's output—not repair of every analysis algorithm inside it. Promotion nevertheless requires a **demonstrated end-to-end route for the needed .NET Unicode inspection**. Merely writing an ANSI-corrupted value into a Unicode file does not pass. Differences in debugger formatting are not automatically data loss; report concrete character/value/length evidence and command-specific limitations.

## 7. Build Order And Subtraction

1. Reuse the retained worktree and baseline. No candidate merge is currently needed; no upstream OpenCode or product changes.
2. Before replacing the runtime path, remove the candidate's dotnet-dump analysis invocation, REPL-marker conversation/probe and analyzer-specific console-code-page workaround. Keep proven auth, import/inbox leases, Job Object helper, job/cancel/result/paging owners and saved data. Preserve the old deployed Windows payload until the operator replaces it. Plan v2 has no implemented code to delete.
3. Add the small CDB invocation/capture/command-translation path and fixed probe. The candidate has **one active analyzer route: CDB**. Do not retain a runtime backend selector, automatic dotnet-dump fallback, patched SOS or ClrMD engine.
4. Run the earliest portable executable checks of actual argument construction, process ownership, log decoding/paging and unchanged MCP shapes using deterministic owned fixtures. Add focused source/HTTP tests for dangerous command construction and ambient initialization suppression; no LLM evaluations.
5. Produce portable managed delivery and updated Windows starter using the existing .NET SDK route. CDB/SOS are prebuilt prerequisites; no Windows-RID native build from WSL. Report tool/setup failures clearly through status/results where the managed server can start.
6. Run focused tests and `bash scripts/run-fast-tests.sh`; directly review/parse scripts with available native tooling, never install missing tools or use Windows interop. Matching slow groups apply only if their actual protected mechanisms change. Update operational/current-state/routing docs and this ledger to honest trial readiness; create a local handoff commit.
7. User starts the Windows candidate. The agent runs the trial over the same MCP connection and records results. This is Phase 1B evidence, **not** automatic final-phase acceptance. No code, token/profile/firewall changes or CDB installation occur during this planning turn.

## 8. Gate To The Final Phase

**Pass:** stock CDB/SOS loads the target, exposes the required investigation commands, has a demonstrated Unicode/error/long-output route, and our bounded process/capture/lifetime path works. Then design the smallest final thin command bridge from that evidence. The prototype enum is not a mandate to write an SDK: a later vetted command-batch surface can extend coverage by permitting existing commands, not by reimplementing analyses. Changing that future tool schema is not part of this unchanged-interface trial.

**Fail or partial:** preserve the evidence and name the failed command/layer. Do not automatically revive native patches, CMake, a ClrMD rewrite, custom framed hosting or a log/stdout guessing fallback. Report the limitation and obtain the next direction before expanding. Availability of a command does not imply every possible dump can satisfy it.

Named persistent sessions, idle caching, multiple simultaneous analyzers, arbitrary command input, broad future command catalogues and new final-phase resource policy remain **deferred**, not Phase 1B obligations. There is no promise that this trial already fixes Unicode; that is what it tests.

## 9. Review, Validation, And Ledgers

Authoritative references checked: [CDB options](https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/cdb-command-line-options), [Unicode logging](https://learn.microsoft.com/en-us/windows-hardware/drivers/debuggercmds/-logopen--open-log-file-), [Debugging Tools installation](https://learn.microsoft.com/en-us/windows-hardware/drivers/debugger/debugger-download-tools), [.NET debugger extensions](https://learn.microsoft.com/en-us/dotnet/core/diagnostics/dotnet-debugger-extensions), [`.secure` limitations](https://learn.microsoft.com/en-us/windows-hardware/drivers/debuggercmds/-secure--activate-secure-mode-), [SOS package identity](https://api.nuget.org/v3-flatcontainer/dotnet-sos/10.0.750501/dotnet-sos.nuspec), and tagged Diagnostics `src/Tools/dotnet-sos/Program.cs` / `src/SOS/SOS.InstallHelper/InstallHelper.cs` for private payload layout. The default SOS installer overwrites the shared user installation; Phase 1B deliberately does not invoke that default.

Required focused independent design review **passed**: `review-0a08651b72ab` examined the planned CDB execution/extension/command/file-capture boundary, prebuilt loading route, unchanged client shape, retained evidence and truthful trial gate; no material findings. The primary reconciled it without widening scope and made `INIT`/`tools.ini` suppression explicit. This is design evidence, not executable source acceptance. The subsequent explicit QA assignment authorizes ledger/docs reconciliation; no nested delegation or new review campaign was run.

### Original Private-SOS Candidate: Sequential QA Evidence And Starting-Issue Disposition

- Preflight matched the assigned path/branch/HEAD and exactly 11 inherited modified tool files plus untracked `KnownValueFixture.cs`. No candidate merge/submodule operation was required. The remaining obsolete-test subtraction removed `WorkerControl`, marker conversation, console-code-page and old active-backend assumptions, not compatibility shims. Saved P1 files/receipt decoding remain intentionally supported evidence, not an alternate analyzer route.
- **Paging/caps:** finalized and interrupted pending logs validate the bounded UTF-16LE/BOM prefix before terminal decoding. Malformed/odd tails page as labeled raw bytes across odd cursors without hanging or guessing ANSI. Tests cover running BOM/surrogate splits, terminal continuation, all three-source combined caps, observed overshoot with no running truncation, final retained prefix, interrupted overshoot admission closure, missing log, partial forget/restart, and original P1 provenance/known-file deletion boundaries.
- **Commands:** Microsoft dotnet-dump documentation explicitly defines `modules`/`lm` as native process modules; CDB `lm` is the direct translation, not a replacement algorithm. `Help(Modules)` fails explicitly because this SOS help surface has no matching native command topic; no GUI help or invented SOS export is launched. Other reviewed SOS exports/options remain trial mappings, not runtime proof. HTTP tests assert all seven names/property sets; type/address/path injection is rejected.
- **Fixture lifecycle:** synchronous `MiniDumpWriteDump` moved behind a waiting, pre-admitted owned managed capture helper. The outer owner can terminate its entire Job Object on the existing deadline or owner loss, including a blocked native call and the helper's own fixture child. Ready publication stays in the outer owner after reap/drain and target validation. No public PID/capture API, analysis library, native build or general process-routing framework was added. Linux proves admission-EOF and batch ownership seams; Windows capture/Job Object proof is not run.
- **Identity/startup:** retained conservative loaded-module observation. Fast CDB exit can miss observation and fail with `private_sos_load_not_observed_review_chain`; this is an honest trial limitation, not a reason to sleep/retry or claim a loaded extension from a command echo. Raw `.chain` remains available. Checked CDB documented `-cf`/`-c`/`-logou`/`-noshell`/`-sins` semantics and the tagged `SOS.InstallHelper` native-plus-lib copy algorithm and `sos.def` exports. Private working/home/temp paths and cleared `INIT`/`_NT_*` environment suppress ambient initialization; actual toolset/gallery/loading behavior still needs Windows proof.
- **Starter/delivery:** existing endpoint/token/inbox preserved, missing analyzer prerequisites leave managed status/result service available, and one `-PrepareFixture` starter action creates the private ready bundle. Source review is not PowerShell parsing or Windows execution. No actual Windows MCP call was used as evidence for the undeployed candidate.

### Finishing Decision Evidence

The primary adopts these bounded finishing choices as refinements of B3–B7 after source inspection and an independent rerun of the 119-test tool suite. They are not new analysis engines or Windows runtime acceptance. The table records rationale/control/proof rather than a second authority register.

| State | Adopted refinement and rationale / control / visible behavior / proof |
| --- | --- |
| used | Inherited **100 ms** log-growth observation is a server-owned implementation fuse under the existing 64-MiB combined retained-output contract. External CDB writes can overshoot temporarily; breach cancels and only reaped writers permit prefix trimming. Reversible internal cadence, no client knob or hard quota claim. Prefix/cap/interrupted-overshoot tests passed; real Windows growth/termination timing is not run. |
| used | Minimum configured page size is **2 scalars**, default/max unchanged at 2,048: one raw byte requires two hex digits, so a one-scalar budget cannot advance a byte cursor. `Limits.Validate` rejects smaller configuration; the result reader rejects smaller internal CDB pages rather than looping. This is a small deliberate configuration narrowing, not an MCP request change; one-byte-per-page malformed-tail tests passed. Reverting requires a different cursor/raw representation, not silent scalar-budget overrun. |
| used | Use a private pre-admitted capture helper to bound synchronous own-child capture with the existing **600 s / 5 s** operation/cleanup budgets. A managed timeout around `MiniDumpWriteDump` alone cannot stop the native writer. Outer Job Object ownership closes that local lifecycle gap and withholds ready publication on failure. No new public request or target selection; actual Windows timeout/owner-loss proof remains not run. |
| used | Native `lm` for Modules; explicit unsupported native help response for `Help(Modules)`. Official command semantics plus deterministic rendering/rejection tests support the translation; actual Windows invocation remains not run. No algorithm or general command surface added. |
| used | Keep fail-closed unobserved private SOS identity, restricted ASCII command-interpreter paths, and unknown-encoding diagnostic hex. This avoids claiming unobserved extension identity or guessing text encodings. These inherited boundaries are documented, source/portable tested where applicable, and must be evaluated by the operator trial rather than hidden by fallback behavior. |

### Validation Log

- Parent's earliest focused run: **failed** compilation on removed worker/control signatures. QA removed obsolete tests and ran the actual project promptly: **failed**, 66 passed / 26 failed / 0 skipped (old active-backend expectations plus the Modules defect).
- Exact failed-name reruns after repair: **passed**, 36 cases across `Every_admitted_operation_has_fixed_rendering`, `Invalid_cursors_are_explicit_errors`, `Terminal_state_retains_evidence_and_cleanup_failure_closes_admission`, `Partial_running_scalar_waits_for_remaining_bytes_and_terminal_incomplete_scalar_is_visible`, `Tool_text_preserves_cursor_below_current_client_default_byte_and_line_limits`, and `Large_unicode_output_round_trips_by_scalar_with_stream_provenance`.
- Expanded suite initially **failed**, 118 passed / 1 failed: the argument-construction test selected `/bin/bash`, whose `/bin` ancestor is a symlink and was correctly rejected. Replaced only the unexecuted fixture executable path with the real managed assembly path. Exact `Cdb_batch_arguments_are_separate_and_initialization_and_extension_paths_are_controlled` rerun **passed**, 1/1.
- `dotnet test tests/OpenCodeAvalonia.DumpMcp.Tests/OpenCodeAvalonia.DumpMcp.Tests.csproj -m:1 --nologo`: **passed**, 119/119, zero skipped.
- First `bash scripts/run-fast-tests.sh` (tool timeout 600000 ms): **failed**, 2,719 passed / 1 failed / 8 skipped. Unchanged Controls test `OpenCodeAvalonia.Controls.Tests.OpenCodeControlTests.ComposerUsesSingleInputSurfaceWithoutVisibleHelperText` failed inside headless application initialization with cross-thread dispatcher access, before its test delegate ran. Source inspection found no DumpMcp connection; no product/test-infrastructure edit was authorized or made. Exact canonical `--filter FullyQualifiedName=...ComposerUsesSingleInputSurfaceWithoutVisibleHelperText` rerun **passed**, 1/1. Subsequent full canonical run **passed**, 2,720 passed / 0 failed / 8 skipped. The original intermittent failure is retained here, not represented as repaired or erased.
- `bash -n tools/OpenCodeAvalonia.DumpMcp/publish-portable.sh`: **passed**. `bash tools/OpenCodeAvalonia.DumpMcp/publish-portable.sh`: **passed**, final post-repair Release managed delivery at `$HOME/source/repos/worktrees/OpenCodeAvalonia-dump-mcp-probe/artifacts/dump-mcp/delivery/`, including updated scripts and operator README. The earlier `artifacts/dump-mcp/source-delivery/` is not the final handoff. No Windows-RID build, installation or execution occurred.
- `git diff --check`, conflict-marker/stale-active-backend scans, exact path/branch/HEAD/status and no-staged-change checks: **passed**. Task delta is 21 modified tracked files plus new `tools/OpenCodeAvalonia.DumpMcp/KnownValueFixture.cs`; no `src/`, upstream gitlink/source or `opencode.json` change. HEAD remains `e450a8a3df172fdc751aaec56bd2e2f4c5eee2d4`; no commit/staging/publication/cleanup was performed.
- Native PowerShell parsing: **blocked**, native `pwsh` absent; no install or Windows fallback attempted. Source review only.
- Matching slow risk groups: **not applicable**; this standalone non-product tool does not change product runtime/control/sidecar/shared infrastructure. Actual Windows startup/CDB/SOS/native capture/Unicode/lifetime/package deployment: **not run**.

Pre-resumption checkpoint: sequential source and QA writers were terminal. Parent reran `dotnet test tests/OpenCodeAvalonia.DumpMcp.Tests/OpenCodeAvalonia.DumpMcp.Tests.csproj --no-restore -m:1 --nologo`: **passed**, 119/119. One focused final source review remained outstanding for the changed command/extension and external-log execution/data boundary. The resumed recheck below completes that review and its repairs.

### Resumed Whole-Candidate Recheck (2026-10-31)

The user explicitly requested completion and a fresh check of all Phase 1B implementation, not reliance on earlier completion claims. The primary re-established the same workspace/branch/base, read this complete plan and the actual changed implementation/tests/docs, and reran the focused suite: **passed**, 119/119. No candidate integration or upstream edit was needed. The previous source and QA receipts were evidence to verify, not whole-unit acceptance.

The final focused read-only source review (`review-122fe4c786db`) covered debugger commands/extension loading/initialization, external-log capture and retained data, Job Object ownership, own-child capture and reached auth/inbox/MCP contracts. It found two finishing defects, not a missing foundation:

1. **Debugger error control:** an unguarded CDB command error could end the batch before later probe observations and final `q`. The primary adopted `.catch` around the batch with `q` outside; each independent probe observation has its own inner block. Ordinary context selection and dependent inspection stay in one block so failed selection cannot silently inspect the wrong thread. This uses documented stock [CDB error control](https://learn.microsoft.com/en-us/windows-hardware/drivers/debuggercmds/-catch), not a fallback, semantic parser or session protocol.
2. **Recovered terminal capture:** saved encoding/completeness could survive a missing, length-changed or malformed log. Recovery now rechecks current BOM/UTF-16 structure and actual versus recorded byte length before inventory/read claims completeness. Invalid bytes use the existing raw-hex paging route, original process/failure facts are preserved, and recovery never truncates evidence. No checksum/durability framework or alternate decoder was added.

Both are adopted refinements of B3/B5/B7. Regression tests first **failed**, 9 failed / 1 passed, reproducing both gaps. After the direct repairs, the exact affected-name selection plus probe rendering **passed**, 11/11; the full tool suite **passed**, 129/129, zero skipped. Targeted source re-review (`review-9c100fc37f26`) **passed** with no remaining findings in either repaired mechanism. It checked documented `.catch` behavior, dependent context selection, raw-byte reconstruction, historical facts and resource disposal; it is not Windows execution proof.

The primary also removed the obsolete `ready` admission spelling retained only by a test double: the sole production/test admission state is now `installed_not_verified`, never verified analysis. After this final subtraction, the focused suite again **passed**, 129/129, and `bash scripts/run-fast-tests.sh` again **passed**, 2,730 passed / 0 failed / 8 existing skips. No product/shared-infrastructure changes or matching slow-risk coverage were introduced. `bash -n tools/OpenCodeAvalonia.DumpMcp/publish-portable.sh` and the refreshed managed Release publisher **passed**. Native `pwsh` is still absent, so PowerShell parsing remains **blocked**, not represented as passed by source review.

| Plan obligation | Rechecked implementation/evidence | Remaining proof |
| --- | --- | --- |
| Thin existing-tool route and subtraction | One CDB route; old dotnet-dump invocation, REPL/control framing and console-code-page workaround removed; no Plan v2/native/ClrMD/session machinery | Stock Windows execution |
| Installation and identity | Explicit installed x64 CDB, private pinned native-plus-lib SOS, selected-module observation and honest installed/not-verified status; no client/settings change | PowerShell parsing/startup; actual loaded extension/target support |
| Command translation/probe | All 18 existing enum operations accounted for; native `lm`, explicit unsupported native help, typed validation, new error boundaries; deterministic rendering/rejection tests | Per-command Windows success/unsupported findings, actual error-followed-by-valid-output |
| Ownership and failure lifecycle | Waiting-helper admission, one active job, cancel/deadline/shutdown/owner loss, reap/drain and admission closure traced and portable tested | Windows Job Object and CDB timing/cleanup |
| Capture/paging/limits | Unicode log plus separate raw pipes, combined cap, finalization, scalar/raw cursor tests, repaired terminal recovery | Real CDB Unicode/error/long-output production, sharing/flush and overshoot behavior |
| Existing evidence and deletion | P1 receipt provenance/decoder retained; exact known-file forget and partial-failure closure covered | Original deployed evidence remains untouched |
| Known-value fixture | Owned C# child, native API capture helper under outer ownership, expected values/counts, ready publication after cleanup and target validation | Actual Windows dump and object/exception retrieval |
| MCP/client surface | Real HTTP tests preserve all seven names/request shapes and auth; status/result access survives unavailable analyzer | Actual client reconnect to the new delivery |
| Delivery/docs/local handoff | Updated operational/current-state/map/routing docs; committed source, refreshed portable Release delivery and source-reviewed Windows starter | Operator startup |
| Final phase gate | B8 remains evidence-dependent; no automatic architecture expansion | Windows trial and later direction |

Authenticated `server_status` was attempted once during this recheck: **timed out** (`MCP -32001`). No current deployment identity was obtained, no dump/output was inspected, and no server/settings/token/firewall mutation occurred. This neither proves the old nor new Windows server is running; actual candidate trial remains **not run**.

### Original Local Handoff (Before B9)

- Implementation/source/tests/operational docs committed normally as `84f4217c3d5324d21b74d10ebf22dc7b71ba1fa0`, tree `856eba649e8d8cc3a2a79f1a9c3fd58156db7b40`. Task workspace was clean after that commit; this follow-up changes only the plan and routing ledger.
- Full reviewed delta, staged equivalence, `git diff --check`, conflict and obsolete-active-backend checks **passed**. No secrets, runtime output, generated artifacts, product `src/`, upstream source/gitlink or `opencode.json` were staged. Protected root remained clean on `dev_local` at `f6c1751fd923c80b292ad220686e40abcdcd8d28`; initialized upstream remained clean at the unchanged gitlink.
- Post-commit `bash tools/OpenCodeAvalonia.DumpMcp/publish-portable.sh` **passed** from clean `84f4217c3`. The final local delivery is `artifacts/dump-mcp/delivery/`, with Release build identity `1.0.0+84f4217c3d5324d21b74d10ebf22dc7b71ba1fa0` verified in the generated assembly metadata. The following ledger-only commit does not change its source or copied operator README. Earlier delivery directories are not the handoff.
- Local implementation scope is finished; remaining checkboxes below are the actual Windows experiment and its later final-phase decision. No push, protected-root integration, worktree cleanup, Windows deployment or actual analyzer inspection was performed.

### Standard Installed SOS Correction — Current Execution Ledger

- Authority: the user rejected unnecessary pinning, supplied their system agent's standard SOS installation/CDB `!sos.help` report, and explicitly requested this fix. This promotes the standard installed path to current scope and supersedes the private package/layout/stamp requirement, not the analysis/safety contracts.
- Evidence: actual authenticated MCP status **passed** against deployed `84f4217c3` on .NET 10.0.8, reporting `cdb_or_private_sos_missing`, idle admission and retained old results. The operator screenshot reports `known_value_fixture_completed`. The CDB/SOS help check is operator-reported, not agent-observed dump-analysis proof. No tokens, config contents or dump output were read for this repair.
- Subtraction: removed private `dotnet-sos` retrieval/inventory, helper-layout discovery, recursive payload copying, version marker and NuGet-cache configuration, pin constant/claims and private-payload ACL/cache checks before replacing selection. No existing on-disk packages, state, token, result or dump was deleted.
- Implemented: the server resolves its own user's standard SOS path, passes it explicitly to CDB before child home isolation, validates x64 CDB/DbgEng/SOS files, and reports distinct missing prerequisites and installed/observed versions without a fabricated package pin. Same seven MCP request shapes, CDB command templates and exact loaded-module path checks remain. There is no new override, fallback, installer or protocol.
- Portable proof: the new standard-path regression first **failed**, 1/1, reproducing selection of the old service-state location. A test-edit ordering mistake then **failed** compilation (`CS1529`); correcting the misplaced `using` lines restored compilation. Exact affected installation tests **passed**, 8/8, and the complete tool suite **passed**, 137/137. Nonexecuted PE fixtures cover unpinned file admission without a package cache/stamp, read-only dependency validation, all three missing prerequisites, and all three wrong-architecture cases. HTTP checks retain seven schemas and remove the inaccurate `sosPackage` claim.
- Final `bash scripts/run-fast-tests.sh`: **passed**, 2,738 passed / 0 failed / 8 existing skips. `bash -n tools/OpenCodeAvalonia.DumpMcp/publish-portable.sh` and `bash tools/OpenCodeAvalonia.DumpMcp/publish-portable.sh`: **passed**; refreshed delivery is `artifacts/dump-mcp/delivery/`, not the earlier source-delivery directory. Diff/conflict/scope and obsolete-active-installer scans **passed**; source, tests, script and documentation deltas were reviewed together. No product/shared infrastructure or upstream change means matching slow risk groups are **not applicable**. Native PowerShell parsing remains **blocked** (native `pwsh` absent); corrected Windows startup/loading/dump analysis is **not run** until the operator copies/restarts the new delivery.
- Handoff: the task-scoped commit containing this correction is the source identity; the publisher is rerun after committing so delivered `serverVersion` identifies that commit rather than the earlier build. No independent review wave is needed for this bounded selection/subtraction: exact selected-module/command/input boundaries remain unchanged, with focused executable proof of the reached file checks. No Windows state, token, installed tool, original dump, result, protected root or upstream source was modified by this repair.

### Flat Done Ledger

- [x] Preserve Phase 1 code, real runtime evidence and superseded Plan v2 in Git.
- [x] Save the unversioned Phase 1B bootstrap before focused discovery.
- [x] Verify documented prebuilt tool installation, CDB batch/logging controls and key safety differences.
- [x] Define the thin unchanged-interface trial, subtraction, proof and final-phase gate.
- [x] Reconcile the focused independent review with no new scope or mechanism required.
- [x] Validate plan-only hygiene; the containing Git commit/final response identify the local plan handoff.
- [x] Receive explicit `implement1b` authorization and sequential sole-writer QA handoff.
- [x] Implement the thin CDB foundation, finish ordinary QA starting issues, and pass the focused portable suite and canonical fast rerun.
- [x] Preserve historical P1 evidence, seven MCP request shapes and existing client configuration; reconcile operator/current-state/routing docs.
- [x] Publish final post-repair portable delivery and finish hygiene checks.
- [x] Recheck the whole implementation against every plan obligation; repair both final review findings and pass targeted re-review plus current 129-test and canonical fast proof.
- [x] Create the authorized local implementation/handoff commit and reconcile its identity in this ledger.
- [x] Apply user-approved B9: remove private installation/pin machinery, use standard installed SOS, and pass the focused regression suite.
- [x] Finish B9 canonical validation and docs/delivery; the containing task-scoped Git commit supplies the local correction handoff.
- [ ] Operator installs missing prebuilt tools/starts candidate; agent runs actual Windows trial.
- [ ] Reconcile trial evidence and choose the final simple bridge plan; no automatic implementation expansion.

### Manual Blocker And Bypass Ledger

| Item | Current fact/effect | Next action / owner | Bypass |
| --- | --- | --- | --- |
| CDB/SOS installation | Operator reports standard CDB/SOS installation and successful `!sos.help`; original app ignores that SOS and fails private preparation. | B9 uses standard installed SOS directly; operator restarts corrected delivery, then agent checks actual identity/loading. | No private-copy, pin, arbitrary extension search or native rebuild. |
| Unicode/error/output | CDB/SOS has not been tested here; some SOS limitations may remain. | Run the fixed known-value and real-dump trial through actual MCP. | No presumed success from Unicode-file encoding or exit zero. |
| Known-value fixture | Operator screenshot reports `known_value_fixture_completed`; actual CDB object/string retrieval **not run**. | Restart without `-PrepareFixture` to preserve/reuse the existing fixture, then evaluate through MCP. | No repeated capture needed, general live capture or debugger relay. |
| Native PowerShell parser | **blocked**: native `pwsh` absent in WSL. Source reviewed; Windows starter not executed. | Operator/parent validates parsing and startup in the appropriate context. | No machine install or Windows interop. |
| Local handoff | B9 focused/canonical validation and Release delivery **passed**; local correction is recorded by the containing task-branch commit. | Copy the refreshed delivery outside Windows state and restart as the same ordinary user. | No push, protected-root integration or cleanup requested. |
| Windows MCP connection | **passed**: deployed `84f4217c3` identity observed; backend unavailable. This supersedes the earlier timeout, not analysis proof. | Operator starts corrected delivery; agent checks new identity before trial inspection. | No polling/retry loop, settings rewrite or server launch from WSL. |
| Existing data/settings | P1 results/dumps, repo registration and private home token exist. | Preserve; reconnect/restart client if needed after Windows server replacement. | No v0.1/token/firewall changes or silent result deletion. |
| Final phase | Superseded custom-native plan is not active; final direction depends on 1B. | Design reconciles concrete trial results before a later build prompt. | No SDK/native-fork expansion to hide a failure. |

Human Decisions: none for implementation or architecture. All adopted bounded implementation choices are reconciled above. A one-time prebuilt Windows tool installation may need operator action if absent. Portable proof does not satisfy actual Windows trial acceptance; the earlier dotnet-dump Unicode failure remains **failed**, not fixed evidence.

## Next Primary Action

Operator replaces the delivery files outside the state directory and runs `.\Start-DumpMcp.cmd` without another `-PrepareFixture`; the agent verifies the corrected build and installed SOS version, then runs the known-value falsifier and remaining trial matrix. Actual trial evidence informs final-phase design. No OpenCode-side rewrite, C/C++ compilation, custom analyzer SDK, persistent session framework, or final-phase implementation is part of this handoff.
