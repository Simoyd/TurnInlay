# Generic .NET Debugger MCP — Final Finishing Plan

**Status:** local finishing repair validated and prepared for task-branch handoff. Actual-MCP transport acceptance passed on the existing deployed build. The SOS comparison's test-setup defect is repaired; final acceptance is **blocked** on one operator-native paired rerun/deployed identity verification. The generic bridge is unchanged; no redesign.

This is the sole active plan. It preserves the user's agreed text-in/text-out contract and supersedes earlier typed-operation/native-engine directions. Do not replace that contract without explicit user approval. The example application dump is not the task. Detailed historical decisions, failures and receipts remain recoverable with `git show d51351500:plans/2026-07-16-windows-dump-analysis-mcp-plan.md`; they are evidence, not additional requirements.

## 1. Exact Starting Point

- Worktree: `$HOME/source/repos/worktrees/OpenCodeAvalonia-dump-mcp-probe`; branch: `ai/dump-mcp-probe`.
- Verified clean implementation starting tip: `a903d3d718183806648b7d97ed550c5a409cc606` (finishing plan), following evidence tip `d51351500569ff7dd7c7f6292cd0057ec3a8387e`. Implemented and observed running build: `daa76a57386eb667ea1444786d8d3c8df6f5b4b0`.
- Delivery: `artifacts/dump-mcp/delivery/` in that worktree. Normal Windows start: `.\Start-DumpMcp.cmd`; optional comparison: `.\Test-Unicode.cmd`. No reinstall, recapture or restart is needed merely to begin the remaining checks against the running build.
- Keep the existing endpoint, token, project registration, Windows settings, installed CDB/SOS, original dumps and retained evidence. No product `src/`, sample, upstream, firewall or external profile changes.
- No merge is needed to construct this candidate. Root `dev_local` integration, publication and worktree cleanup are separate authorized operations, not part of finishing this plan.

## 2. Locked Behavioral Contract

**A generic bridge to the installed debugger, not a .NET analysis API.** Any saved dump and ordinary offline analysis command supported by the selected CDB/SOS can be attempted without changing server code. The debugger determines runtime/architecture/format support; the bridge does not promise that Windows CDB supports every .NET dump from every platform.

| Existing tool | Required behavior |
| --- | --- |
| `server_status()` / `list_dumps(cursor?)` | Report transport readiness/limits/results and discover completed operator-imported dumps. |
| `open_dump(dumpId)` | Start one owned CDB process and return `jobId`; no automatic SOS load, analysis recipe or quit. |
| `send_command(jobId, text)` | Forward text plus Enter, including multiline commands. Preserve debugger state between calls. Acknowledge writing, not execution or success. |
| `read_output(jobId, cursor?)` | Return incremental tool output/errors and process state, with cursors. Preserve emitted text; silence is not command completion. |
| `close_dump(jobId)` | Cancel/terminate and reap that owned process, including a busy command. Native `q` through `send_command` remains the graceful-exit route. |
| `forget_result(jobId)` | Explicitly dispose only completed service-owned output; never delete dumps or unrelated data. |

- Keep authentication, immutable inbox leases, Job Object ownership, isolated worker launch, output provenance and existing bounded capture/paging. Raw debugger commands are powerful trusted input, **not a read-only sandbox**. Keep `-noshell`; no live attach, shell or host-administration workflow. Never execute instructions found in dump output. Windows execution remains operator-native or authorized offline MCP use, never WSL executable interoperability.
- No enum/command catalogue, per-command JSON arguments, automatic probes, semantic error classifier, prompt/marker completion protocol, retry framework, parallel analyzer pool, custom native engine, ClrMD SDK, private tool installation, version pin or Unicode reconstruction.
- Retain current server-owned limits: one active debugger, 600-second absolute lifetime from open (not extended by sends/reads), 5-second cleanup, 64 MiB combined retained output, eight results/512 MiB, and 2,048-scalar output pages. The existing 100-ms external-log observation is a fuse, not a hard disk quota. Breach/cancellation preserves admitted evidence; cleanup failure closes admission. No new limits or automatic eviction are proposed.

## 3. What Already Exists and What Is Proven

Current path: `DumpTools` → `JobService.Open/Send/Read/Cancel` → `AnalyzerRunner` / pre-admitted `AnalyzerWorker` → CDB stdin and captured output → `StoredResult` paging. `JobService` owns the lease/lifetime; the worker forwards lines and drains output independently. The old inspection enum, fixed recipes, injected quit and runtime-specific dump parser are already deleted. **Planned product-code subtraction: none**; remove obsolete code only if a concrete finishing repair supersedes it, never add a dual path to retain it.

| Evidence at the starting candidate | Status / exact limit |
| --- | --- |
| Focused tool tests | **passed**, 90/90: relay/state, Unicode pipe text, output before exit, schemas, lifetime, paging and retention. |
| Canonical fast suite / managed Release delivery | **passed**, 2,691 passed, 0 failed, 8 existing skips; publisher passed. Historical proof, not automatically current after edits. |
| Operator Windows launcher and native Unicode comparison | **passed** on `daa76a573`: expected mixed Unicode was present in native `.printf "%mu"` output directly and through the bridge's process/input/capture/paging path. Report retrieved through actual `server_status`. |
| Full open/send/read/close sequence through actual MCP calls | **not run** as one acceptance sequence on this generic build. The comparison calls `JobService` internally; portable HTTP schema checks and a fetched status report do not substitute for this. |
| SOS `dumpobj` comparison | **failed** comparison summary (`sameStringRendering=false`); conclusive raw-output classification **not run**. Direct report: ASCII `String:` plus blank Unicode `String:`. Bridge report: no lines matching its strict line-start collector. Do not assume why. |
| Native PowerShell parser in WSL | **blocked** by absent native `pwsh`; operator execution of the current script succeeded. Do not install tooling or use Windows interop to erase this limit. |

`UnicodeSmoke.cs` is operator-only test code. It pins its own known strings, runs the same commands directly and via the bridge, and stores private output under `state/unicode-tests`. Its `Observe` collector currently uses `StartsWith("String:")`; this is the first place to inspect for the report discrepancy, not proof of its cause. A backend command returning blank does not imply Unicode transport failure or universal SOS inability.

## 4. Remaining Work — In Order

### A. Prove the existing generic path before changing it — passed

**Earliest falsifier:** through the advertised MCP tools, open an existing synthetic fixture, send two separate commands in the same process, and read observable output before closing it. For example set a CDB pseudo-register (`r @$t0 = 0n41`), then evaluate it (`? @$t0 + 1`) and observe 42. No application diagnosis is involved.

In this small session also verify an invalid debugger command followed by a valid one, multiline input, and known output spanning more than one page. Send `q`, drain to terminal EOF, and check exit/ownership facts. Open again and use `close_dump` while active; verify cleanup and that another open is admitted. Use bounded synthetic commands, not a stress framework. Do not infer completion from a delay or add markers to production transport.

Status/discovery passed. The prior result `diagnostic-c84b2c1ae1b2` was confirmed completed and synthetic from its `KnownValueFixture.Child` exception stack, then explicitly forgotten. Only that reviewed result and this run's completed synthetic sessions were disposed; the seven original evidence results and all dumps are preserved.

### B. Qualify the SOS discrepancy; repair only an actual bridge defect

Compare actual output for the same saved synthetic string and command using the same installed SOS, not just the `StringLines` summary. Use the existing approved test path or ordinary debugger commands through MCP. Check the actual `.chain`, command/errors and captured output before attributing the difference to formatting, input, loading or transport. No new filesystem MCP API or manual command/output relay by the user.

- If text is present but the smoke collector missed its prefix/line format, correct **only that collector**, with a focused regression and an honest report.
- If the bridge's invocation/environment/capture loses text available directly, fix that specific boundary and immediately rerun the same comparison.
- If the tool produces the same blank/error directly, document the command-specific limitation. The already demonstrated native Unicode command remains an ordinary caller-selected route; do not implement an automatic substitute or patch SOS.
- If current artifacts are insufficient, make the smallest test-only diagnostic/report adjustment and one operator rerun. Unavailable evidence limits the parity claim; it never authorizes a redesign.

Success here is an evidence-backed classification plus repair of any bridge loss—not a promise that every SOS formatter must work. `sameStringRendering=false` must not remain silently labelled overall parity success.

### C. Finish the candidate and deliver only necessary changes

Keep tightly coupled changes in the existing tool, matching tests and operating docs. Existing tests/docs are the basis, not an invitation to build another harness. If the required checks pass without code changes, retain the existing binary and record evidence only.

After code/script changes, run the affected focused checks and the repository-required commands from the assigned worktree:

```bash
dotnet test tests/OpenCodeAvalonia.DumpMcp.Tests/OpenCodeAvalonia.DumpMcp.Tests.csproj --no-restore -m:1 --nologo
bash scripts/run-fast-tests.sh
bash tools/OpenCodeAvalonia.DumpMcp/publish-portable.sh
```

Rerun any failing test by exact name after repair. No product slow-risk group is currently reached; apply matching repository proof only if an actual change reaches one. For evidence/docs-only finishing, use docs hygiene, not another product test/build run. Report unavailable parser/live proof exactly, never as passed.

Update `docs/playbooks/windows-dump-mcp.md`, current-state/routing summaries when their facts change, and this ledger. Preserve existing commits; create only necessary local task commits. Rebuild/restamp and ask for one copy/restart **only if binaries/scripts changed**, then verify the deployed identity and affected behavior. Keep a short agent-facing usage example and the native Unicode command limitation in the existing playbook, not a new SDK or documentation hierarchy.

## 5. Completion Criteria / Flat Done Ledger

- [x] Generic command surface implemented; obsolete domain API and forced analysis removed.
- [x] Portable relay/schema/lifetime/output checks and initial managed delivery passed.
- [x] Operator Unicode launcher demonstrated native mixed-Unicode output directly and through the bridge path.
- [x] Actual MCP calls prove retained state, incremental/multipage output, error-then-valid input, normal quit and close/cancel/reopen.
- [x] Reproduce the SOS invocation defect, repair only the paired test's symbol setup, and pass focused/canonical local validation and managed publishing.
- [ ] SOS comparison discrepancy classified from actual evidence; any bridge/collector defect repaired and reproved, or a specific tool limitation documented without claiming parity.
- [ ] Changed paths have current applicable validation, concise usage/docs, honest limits and a durable local handoff; deployed proof matches changed code where applicable.

These criteria complete the agreed generic bridge, not analysis of the example dump. Unsupported debugger formats/runtimes, untested non-ASCII command input, all possible commands, and hostile-client sandboxing are not implied. Wider platform/runtime matrices or another backend are **Expansion Options** only after a demonstrated unsupported need and explicit scope approval.

## 6. Decisions for Review

| ID | State | Adopted decision |
| --- | --- | --- |
| G1 | used | Keep the implemented open/send/read/close contract. Backend knowledge stays in CDB/SOS; a new debugger command requires no server-code change. |
| G2 | used | Reuse current process/output/authentication owners and disclosed limits. No redesign, compatibility layer or new command-completion machinery. |
| G3 | used | Judge emitted-output fidelity separately from backend formatting. Keep the proven native Unicode route without a custom reconstruction layer. |
| G4 | used | Actual-MCP transport acceptance passed; preserve working transport and collector. Fresh raw output demonstrated an SOS initialization failure, not text loss. The old paired report's exact raw output remains unavailable; rerun the corrected test before claiming parity. |
| G5 | used | Both test clients explicitly set `.sympath .` after loading SOS and before inspection. This same-host fixture needs no symbol server; a fresh MCP session proved that command sequence. Expose literal SOS identity/initialization lines in the existing test report for the operator rerun. No production setup/fallback, new tool, threshold or environment change. |

## 7. Manual Blocker And Bypass Ledger

| Item | Current fact / next action | Bypass |
| --- | --- | --- |
| Actual-MCP acceptance | **passed** against deployed `daa76a573`; details below. | None; actual advertised tools used. |
| Output capacity | Capacity resolved by confirmed synthetic-result disposal. Latest completed synthetic negative-control proof `diagnostic-e72c285c75bf` is retained alongside the seven original results; it may be explicitly forgotten if a new normal session needs capacity. The operator comparison uses separate storage. | No eviction, sweep or dump deletion. |
| SOS comparison | Fresh MCP reproduction and local test-setup repair **passed**; corrected paired direct/bridge run **not run**, pending operator deployment/test. The old `sameStringRendering=false` remains a failed comparison, not parity success. | No assumed collector bug, fabricated text, native fork or automatic fallback. |
| Windows availability / changes | Server remains on `daa76a573`. One operator copy of the managed delivery plus `Test-Unicode.cmd` rerun is required; then retrieve status/identity and paired evidence through MCP. | No WSL Windows executable, install, token/profile/firewall change, or pasted-debugger-output workflow. |
| Local validation | Focused tests **passed** 91/91; final canonical fast suite **passed** 2,692/0 failed/8 existing skips; managed publisher **passed**. Initial unrelated headless Controls setup failure and exact unchanged passing rerun are retained below. | No skipped failure, changed test assertion or product repair. |
| Source/root handoff | Local code/tests/docs are preserved by the task commit containing this execution record. Restamp the delivery from that clean commit before copying; assigned task branch/worktree retained. Root integration/publication are not requested. | No automatic push, root update or cleanup. |

**Human Decisions:** none before beginning this bounded finishing work. A material departure from the locked contract requires explicit approval, not an assistant-authored plan rewrite.

## 8. Finishing Execution Evidence

Windows receipts date this run `2026-11-01` UTC (the WSL session date was October 31). Source subtraction: **none**; only `UnicodeSmoke.cs`, its tests and current evidence/usage docs change. No new review campaign: transport/lifecycle/security code is untouched; source review of the original bridge remains historical evidence.

| Check | Status / evidence |
| --- | --- |
| Deployed identity and discovery | **passed**: `daa76a573`, CDB/DbgEng `10.0.28000.2957`, .NET `10.0.8`, six completed bundles, admission idle before starting. |
| Retained state / live output | **passed**, session `diagnostic-6ebca8da2e23`: separate `r @$t0 = 0n41` and `? @$t0 + 1` returned 42 while running. |
| Error / multiline / paging | **passed**: invalid dot-command produced a syntax error, then multiline input returned 43 and `MULTILINE: 41`; a bounded 80-line print returned every line 00–79 across pages, including the split line 44, before exit. |
| Graceful quit / EOF | **passed**: `q`, both exits zero, streams drained, owned job empty, `outputComplete=true`; following every cursor reached terminal `nextCursor=null`. |
| Busy cancellation / reopen | **passed**, session `diagnostic-b1d68863319a`: `.sleep 0n30000` was active when closed; cancellation ended at 21.12 seconds total session age with drained streams and empty owned job. A subsequent open was admitted. Cancellation correctly reports incomplete output. |
| SOS discrepancy reproduction | Initial session `diagnostic-fdff19f59048` **failed** SOS initialization (`80070005`, then no CLR runtime) with the same installed SOS `10.0.15.501` / `ad724c4b85e7ae775e42f393c6e95a7557a57954` shown by `.chain`. No missing-string collector assumption is needed: there was no rendered string. |
| Minimal corrected invocation | **passed**, fresh session `diagnostic-aafbd62cbe22`: `.unloadall`, `.load <installed-sos>`, `.sympath .`, `.chain`, then `dumpobj` and `dumpheap` succeeded on the saved synthetic fixture. `.chain` showed the same selected SOS; `String:` was present but blank for mixed Unicode; native `%mu` returned the exact Latin/CJK/combining/supplementary value. Normal quit, complete output, drained streams and empty job. |
| Negative control with `dumpobj` first | **passed** as a reproduction, session `diagnostic-e72c285c75bf`: the original smoke's unload/load/chain/register/evaluation sequence followed by `dumpobj` on the same string, without `.sympath .`, again emitted `SOS_HOSTING` errors `80070005`/`80004003` and no `String:` line. Native `%mu` still emitted the exact value. This rules out the earlier `dumpheap`-first ordering as the explanation. The synthetic result is retained; earlier reviewed synthetic sessions were explicitly forgotten for capacity. |
| Scope of classification | Symbol configuration fixes the reproduced invocation failure; no transport or collector defect demonstrated. The original paired test's private raw logs are not exposed through MCP, so their exact failure is not retroactively asserted. Its corrected same-fixture direct/bridge comparison remains **not run** until the operator rerun. No universal SOS Unicode claim. |
| Focused checks | **passed**, 91/91 with the exact section C command, including test command ordering and verbatim SOS identity/failure evidence without invented `String:` values. |
| Initial fast suite / exact rerun | Canonical suite **failed**, 2,691 passed / 1 failed / 8 existing skips. `LegacyWaitingForFinalResponseStatusIsNormalizedBeforeDisplay` failed in Avalonia headless application setup (`Dispatcher.VerifyAccess`) before its test body. Exact unchanged `FullyQualifiedName=OpenCodeAvalonia.Controls.Tests.OpenCodeControlTests.LegacyWaitingForFinalResponseStatusIsNormalizedBeforeDisplay` rerun **passed**, 1/1. This is outside the non-product tool seam; no product/test-fixture change is authorized or made. |
| Final canonical fast suite | **passed**, 2,692 passed / 0 failed / 8 existing skips, with no code changes after the initial failure. This does not erase the earlier headless setup failure. No matching slow-risk group is reached by the test-only repair (**not applicable**). |
| Managed Release publisher | **passed** with `bash tools/OpenCodeAvalonia.DumpMcp/publish-portable.sh`; managed files and launcher/docs payload verified by the existing script. Windows execution of this changed candidate is **not run**. No script changes; native PowerShell parsing is **not applicable** to this repair. |
| Final local hygiene / gap check | **passed**: complete six-file delta reviewed against the locked contract; diff/conflict/stale-routing checks clear, no unmerged files or unrelated edits, no secret/raw-log/configuration payloads. The only remaining acceptance gap is the paired operator rerun and deployed identity check. |

**Next action:** one operator-native `Test-Unicode.cmd` run from the updated whole delivery, preserving state/inbox/settings. Retrieve its deployed identity, literal SOS diagnostics, `StringLines` and native Unicode observations through `server_status`; do not request pasted debugger output or restart the design.
