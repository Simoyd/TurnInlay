# Test Suite Speed, Bounded Completion, And Reliability Plan

Date: 2026-07-24

Status: **complete — admitted repair inventory, WSL-authorized proof, docs, hygiene, and local task handoff closed**

Plan identity: **QA Plan v1 (coordinator-synthesized in memory, 2026-07-24)**. This dated ledger routes and records the user-authorized QA completion unit; it does not enlarge the user request.

Authority and operating boundary: the canonical selection contract remains `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`; the supervised WSL/Linux route is `bash scripts/run-fast-tests.sh`; slow selection remains reachable through `scripts/run-slow-tests-with-sidecar.sh`. WSL-native proof is agent-owned, while `Risk=RuntimeWslLifecycle` and Windows launch/UI execution remain operator-owned and are never attempted through Windows interoperability. Avalonia Developer Tools remain prohibited.

## Acceptance And Mechanism Boundary

- Keep only genuinely fast, deterministic tests in the canonical fast selection; move measured intrinsic outliers to `Speed=Slow` with the narrowest meaningful current risk.
- Give canonical fast and slow routes finite repository-owned host/phase watchdogs with stage identity, no retained hang dumps, and nonzero failure.
- Bound reached fixture acquisition and child-process exit/stream cleanup, repair observable synchronization, and retain deterministic cleanup without retries or recovery state machines.
- Measure restore/build/test-host/project/test time separately enough to distinguish reclassification from repair; retain raw TRX/timing output only as ignored local evidence.
- Preserve current-RID custom-sidecar and product/runtime contracts. No retry layer, custom runner, benchmark database, broad parallelism redesign, LLM-judged workflow test, or subjective Markdown test is authorized.

## Mechanism Closure Inventory

| Edge / reached sibling set | Current disposition |
| --- | --- |
| Solution/project selection and traits | complete: exact inner `Speed!=Slow`/`-m:1` preserved; three measured intrinsic tests reclassified below; final `Speed=Slow` listing exposed 19 Runtime and 21 Controls cases including all three |
| Canonical fast supervision | complete: 480s whole-route process-group supervisor, stage-qualified failure, 90s renewed per-xUnit-test VSTest deadline, dump type `none`; final warm passes 183.33s/186.70s passed with 1.84% variance |
| Slow helper phases | complete: external RID/Bun discovery is inside a named 30s preflight watchdog, followed by independent 300s provision and 360s test phases, same supervisor, renewed per-test 90s/no-dump policy; post-boundary RunSettings tokens are forwarded after `--`; affected risk union and all-slow passed |
| Measured PowerShell wrapper | implemented: positional/remaining arguments bind to `DotnetTestArgs`, `TimeoutSeconds` is named-only with 480s default, separate/equal option forms are recognized only before `--`, options are inserted before `--`, pre-boundary non-`none` dumps are rejected, argument boundaries/child status are preserved, and tree kill has finite 15s reap; source/parser/workflow checks are present, native execution remains blocked because WSL-native `pwsh` is absent |
| Current full-suite consumers | implemented: README fast commands, `agent-merge-to-dev.ps1` default validation, and Windows manual CI use supervised routes; historical plans/focused project commands intentionally unchanged |
| Global test-host lock | implemented: monotonic 120s acquisition with diagnostic timeout; unchanged process-exit release ownership |
| Shared Avalonia headless lifecycle | implemented: one collection fixture/session owner per Controls/Runtime/DebugHost/Zellij consumer set with PerTest application isolation; 30s lease acquisition; request-time cancellation only; accepted async dispatch explicitly awaits delegate plus drain; disposal precedes lease release; non-cooperative work relies on host termination instead of false cancellation/recovery |
| Process exit/stream/cleanup | implemented: one deadline covers parent exit and redirected EOF; Linux process-group ownership survives direct-parent exit; Windows finite test commands reuse runtime Job Object containment and retain the job after parent exit; timeout/cancellation kill, finite 5s reap/drain, preserve exception identity, and report cleanup failure |
| Process siblings | implemented: four generated-runner failures, WSL setup command, RuntimeSmoke Git helper, Windows junction helper, managed-WSL install helpers, nested MSBuild, Windows artifact helper; the forty nested-MSBuild calls now compose under a 45s aggregate; remaining live runner/process-handle waits are finite lifecycle routes with their own group/handle disposal and are not finite-command EOF siblings |
| Listener/client waits | implemented: redirect listener accept/read/write/client request share a 5s cancellation boundary and owned disposals; OpenAI capture and startup-health servers track accepted contexts/clients and handler tasks, cancel/close held reads/responses, and drain handlers under the same 5s cleanup class before disposal returns |
| Runtime synchronization repairs | implemented: fixed sleeps replaced by observed fault/notification/disposal transitions with 2–5s assertion bounds; approval and question siblings both covered |
| Render publication | implemented: one shared `RunJobs → ForceRenderTimerTick → RunJobs` helper immediately before shared selectable hit resolution; direct glyph/visual-gap/native-position and TranscriptScroll scans publish before `InputHitTest`; no unrelated render tick added |
| VSTest failure path | passed: installed SDK identifies per-test renewed semantics; explicit 3s probe named the test, exited 1 in 5s within 30s outer bound, left TRX/sequence only and no dump |
| Shell watchdog failure path | passed: resistant parent/child returned 137 after 1s + 15s grace; stage named and both processes gone |
| Aggregate test deadlines | implemented: every multi-stage RuntimeSmoke instance owns a 75s aggregate and caps its local waits by remaining time; ordinary provider/readiness classes retain 60s while only the measured ~33s task-parity path uses 45s; nested MSBuild owns a measured 45s aggregate over 5s calls. Deterministic `RunStageAsync` overrun proof covers the wrapper-generated stage timeout and child cleanup; production RuntimeSmoke and nested-MSBuild callers instead use `Remaining(...)` plus the aggregate token directly, so aggregate-token expiry can surface as stage-qualified cancellation rather than the exact wrapper-generated aggregate timeout message. |
| Existing slow/risk reachability | complete for WSL-authorized scope: final affected union passed Runtime 69 + Controls 143 in 213.69s and final all-slow passed 40/40 in 200.48s; RuntimeWslLifecycle remains operator-owned/not run |
| Current docs and plan | complete: final timings, limits, validation attempts, handoffs, and ledgers agree; targeted final diff/commit review is closed, and Windows-native checkpoints remain explicitly operator-owned/not run |
| Final proof and local commit | complete: accepted WSL proof remains current; this docs-only plan-agreement repair is validated and committed as the durable successor handoff, with its exact identity recorded in Git history and the QA receipt rather than self-referential plan content |

Sibling search status: complete for the admitted process, headless, route-consumer, and hit-test mechanisms. Directly reached controlled instances are listed above; no ownership expansion is outstanding.

## Baseline And Post-Change Timing Summary

Raw timing/TRX artifacts are generated beneath ignored `artifacts/test-timing/`; only sanitized aggregate durations are recorded here. “Cold” below means task-worktree output cold or forced disposable selected-source workspace as stated; shared package/dependency caches were not deleted, so dependency-cache-cold is not claimed.

| Route/stage | Baseline / pre-final | Final warm pass 1 | Final warm pass 2 | Disposition |
| --- | ---: | ---: | ---: | --- |
| Restore only, task-worktree outputs cold | 2.52s | n/a | n/a | measured baseline |
| Initial solution build including current-RID sidecar source build | 78.22s | 6.93s warm final build; 11.00s exact post-hygiene build | n/a | passed, 0 warnings/errors |
| Canonical fast route | 254.18s pass; 217.45s later reliability failure | 183.33s | 186.70s | both passed on one implementation tree; absolute variance 3.37s / 1.84% of pass 1 |
| Baseline per-project fast test phases | Core 0.16s; Runtime 71–72s; Controls 66–68s; DebugHost 6–7s; Zellij 60–62s; LSP 0.09s; LiveSmoke 1s | Core 0.17s; Runtime 45s; Controls 58s; DebugHost 5s; Zellij 60s; LSP 0.10s; LiveSmoke 1s | Core 0.16s; Runtime 45s; Controls 57s; DebugHost 6s; Zellij 62s; LSP 0.10s; LiveSmoke 1s | TRX test-duration sums: pass 1 0.262/46.728/60.331/7.350/62.921/0.079/1.284s; pass 2 0.244/46.849/60.601/8.034/65.149/0.079/1.231s |
| Forced exact-selected source-workspace-cold provision; shared dependency cache retained | n/a | 44.48s pass | n/a | proves below-limit source workspace path, not dependency-cache-cold |
| Warm slow provision | ~2.2s | 2.44s in final all-slow | n/a | passed after 30s preflight |
| Helper-driven all-slow test phase | 205.23s helper total, 40/40 pass on the pre-current-repair tree | 200.48s helper wall, 40/40 pass | n/a | final tree passed: Runtime 19 in 79s; Controls 21 in 105s |

## Test Reclassification Table

| Test | Baseline evidence | Prior selection | Final selection/risk | Rationale |
| --- | --- | --- | --- | --- |
| `SampleHostBuildAndPublishDistroValidationTargetsUseActualMsBuildEvaluation` | 17.5–18.7s; four real nested MSBuild evaluations | fast | `Speed=Slow`, `Risk=BuildIntegration` | intrinsically executes external build graph; remains reachable through slow helper |
| `ReplayStableOwnerAloneSurvivesLiveReconciliationAndPresentationSnapshotRoundTrip` | ~5.0s headless replay/presentation round trip | fast | `Speed=Slow`, `Risk=TranscriptRendering` | intrinsic multi-stage rendered snapshot/reconciliation proof |
| `ExpandedCompactionRegionInsertAndRemovePreserveDisclosureViewportAnchor` | ~2.9s expanded/collapsed viewport proof | fast | `Speed=Slow`, existing `Risk=TranscriptScroll` | intrinsic multi-layout viewport stabilization proof |

## Adopted Technical Limits

Every value is a human-reviewable operational decision. “At” means the timer becomes eligible to fire; scheduling granularity may make observation slightly later.

| ID | Boundary / owner | Value | Basis and headroom | Below / at / above behavior | Cleanup / proof |
| --- | --- | ---: | --- | --- | --- |
| L1 | fast whole route / `run-fast-tests.sh` and measured PS wrapper | 480s | observed 217–254s; ~89% over slowest pass | below: pass through output/exit; at: TERM (shell) or tree kill (PS); above: nonzero | shell escalates after L5; PS finite reap; two final warm runs passed at 183.33s/186.70s |
| L2 | slow provision phase / slow helper | 300s | source-workspace-cold 44.48s with shared dependency cache; external cache/network/build path makes this an operational cap, not p95 | below: verify artifact and continue; at/above: named provision timeout, no test phase | TERM then L5/KILL; below-limit proof passed; above-limit primitive proved |
| L3 | slow test phase / slow helper | 360s | prior all-slow test phase ~179.6s; ~100% headroom | below: pass through; at/above: named test-phase timeout | TERM then L5/KILL; final all-slow passed 40/40 in 200.48s |
| L4 | VSTest xUnit test / VSTest | 90s per test | observed individual outliers under 19s after reclassification; >4.7x headroom | below: test proceeds; at: testhost terminated; next test never begins in poisoned host; renewed for each case | dump type `none`; 3s deterministic probe exited 1 in 5s, named test, no dump |
| L5 | shell TERM→KILL and PS reap grace / route supervisor | 15s | allows ordinary testhost/MSBuild shutdown; fixed liveness bound | pre-15s: graceful exit accepted; at: KILL/cleanup failure decision; post: no wait | resistant group proof returned 137 after ~16s with parent/child gone |
| L6 | cross-process global-state lock / linked test helper | 120s | exceeds L4 + L5 and ordinary host shutdown while preventing former 10m stall | below: acquire; at/above: diagnostic fixture failure, no test body | monotonic stopwatch; process-exit/domain-unload release |
| L7 | process-global headless-session lease acquisition / linked helper | 30s | no normal contention with `-m:1`; operational fail-closed bound | below: acquire/start; at/above: fail before session creation | constructor releases lease on start failure |
| L8 | accepted headless dispatch/drain/disposal / VSTest + route | no internal 60s claim; L4/L1/L3 govern | cancellation cannot safely isolate non-cooperative process-global work | pre-dispatch cancellation fails without running; after acceptance action+drain settle before reuse; non-cooperation terminates host at L4; fixture disposal is bounded by route | focused cancellation/non-overlap/reuse, full affected projects, fast, and all-slow passed |
| L9 | finite child process operation / test helper/caller | 5s generated failures/MSBuild; 10s Git/install/WSL/junction; 30s Windows artifact helper | operations are local and normally subsecond to a few seconds; nested aggregate outlier is multiple individually bounded calls | below: exit+EOF result; at/above: timeout or caller cancellation identity retained | owned tree kill; L10 reap/drain; parent-exit inherited-pipe, timeout, cancellation proofs passed |
| L10 | child process kill/reap/stream drain / test helper | 5s | local forced-kill cleanup; long enough for pipe EOF/reap without hiding a wedged cleanup | below: original timeout/cancellation reports successful cleanup; at/above: cleanup failure added to same exception identity | focused tree/EOF tests passed |
| L11 | changed local network/state/provider waits / test owners | 2–5s local state/notification; 5s redirect/server-handler cleanup; 10s pinned process exit; 60s ordinary live RuntimeSmoke provider/request/readiness; 45s only for task parity | retained TRX shows ordinary smoke worst 18.14s and task parity previously ~33s; 60s avoids unsupported equivalence while parity 45s retains 36% headroom | below: observed result; at/above: operation-specific assertion/cancellation failure before host termination | focused server held-read/held-response cleanup passed; affected union and all-slow passed |
| L12 | multi-stage test aggregate / RuntimeSmoke and nested MSBuild | 75s RuntimeSmoke; 45s nested MSBuild | task parity observed ~33s and retained nested-MSBuild TRX 16.66s; both leave at least 15s before L4 | below: each stage receives min(local, remaining); at/above: the current stage fails with stage-qualified timeout or cancellation and cleanup runs; no later stage starts | deterministic wrapper overrun/stage/child-cleanup proof passed; production direct-token call shape may report stage-qualified cancellation; nested-MSBuild and slowest/parity RuntimeSmoke repeats passed; affected union/all-slow passed |
| L13 | slow external preflight / slow helper | 30s | normal current-RID/Bun probe is subsecond; this is a liveness cap for external `dotnet --info`/tool discovery, not a latency SLO | below: RID/Bun output is consumed; at: TERM; above 15s grace: KILL/nonzero, no provision starts | normal current-RID and resistant fake-child timeout proofs passed |
| L14 | Windows native RuntimeWslLifecycle wrapper / operator | 180s | reached native test readiness/command stages use up to 20s; includes L4 and finite cleanup without an unbounded route | below: exact risk result; at: tree kill; post-15s reap: cleanup failure/nonzero | static command/docs proof only; native Windows execution not run |
| L15 | test server accepted-handler cleanup / fixtures | 5s | reuses L10 local forced cleanup class; handlers are local and cancellation/close should settle immediately | below: all handlers drained and sockets closed; at/above: disposal reports cleanup failure and does not claim success | held request-read and held response-gate tests passed with zero active handlers |

## Validation Receipts

| Command/proof | Status | Current result |
| --- | --- | --- |
| `dotnet test --help` option verification | passed | installed SDK states `--blame-hang-timeout` is per-test and renewed after each xUnit case; `--blame-hang-dump-type none` terminates without dump |
| Focused process/headless/generated-runner filter | passed | 9/9 after Runtime assembly fixture consolidation |
| Initial focused compile attempt | failed | malformed newly authored C# shell literal; repaired before any test executed |
| First combined headless proof | failed then repaired | exposed async overload/second PerAssembly-session restart; explicit awaited overload plus one Runtime collection fixture now pass |
| VSTest over-bound probe | passed | expected nonzero 1 in 5s; exact test named; outer 30s stage reported ordinary failure, not timeout; TRX/sequence only, no dump |
| Shell TERM→KILL process-group proof | passed | expected nonzero 137 after 1s + 15s; stage named; parent and child absent |
| Forced source-workspace-cold provision under 300s supervisor | passed | 44.48s; shared dependency cache retained; no dependency-cache-cold claim |
| Bash syntax / diff check during implementation | passed | scripts parse; no whitespace/conflict issue at checkpoint |
| Pre-current-repair helper-driven all-slow | passed | 40/40 in 205.23s; retained only as invalidated timing/selection evidence |
| Aggregate/process/server/headless focused exact set | passed | 7/7 in 0.79s after repair; earlier compile failed on two newly authored string literals, repaired before this pass |
| Fake-child shell route tests | passed | no-arg/pre-boundary/post-boundary/quoting/nonzero/current-RID artifact and resistant `slow-preflight` timeout checks passed under a 75s outer watchdog |
| Initial full Controls owner wrapper | timed out | ad hoc 180s combined fast+slow project wrapper reached its bound; rerun under existing L3 360s passed 568/568 in 2m41s; no repository limit changed |
| Initial full Runtime project | failed | aggregate proof timeout race, expected startup-server close race, and pending-activity timer publication race; repaired by aggregate timeout translation, cancellation-close handling, and observable timer creation; exact 4/4 then full 1389/8 pass |
| Initial full Zellij with sidecar env | failed | two release-package settings tests correctly rejected ambient dev overrides; exact 2/2 and full 327/327 passed after running the project in its supported environment |
| Normal slow preflight dry run | passed | distro RID normalized to `linux-x64`; Bun resolved; named 30s stage passed |
| Reclassified tests through slow helper | passed | BuildIntegration 1 plus TranscriptRendering/TranscriptScroll 2 passed through helper; nested MSBuild project result 17s and Controls result 8s |
| Full affected Controls/Runtime/DebugHost/Zellij projects | passed | Controls 568/568 in 2m41s after an ad hoc 180s owner-wrapper timeout; Runtime final 1389 passed/8 skipped in 2m6s after repairing 3 actionable test-infrastructure failures; DebugHost 85/85 in 7s; Zellij 327/327 in 1m2s after clearing incompatible dev-sidecar env from the package-profile route |
| Final solution build | passed | 6.93s wall, 0 warnings/errors |
| Final canonical fast warm pass 1 and pass 2 | passed | 183.33s and 186.70s; each 2,400 passed/8 skipped across 7 projects; fresh ignored TRX paths retained; 1.84% wall variance |
| Every affected slow risk and all-agent-runnable slow suite | passed | risk union BuildIntegration/TranscriptRendering/TranscriptScroll/RuntimeSidecar/RuntimeReconnect/RuntimeLifecycle/ControlRichSurface: Runtime 69 + Controls 143 in 213.69s wall; all-slow 40/40 in 200.48s wall |
| `Risk=RuntimeWslLifecycle` | not run | operator-owned Windows-native checkpoint; WSL interoperability prohibited |
| Native PowerShell execution/parser | blocked | WSL-native `pwsh` absent per packet; deterministic parser/source/workflow tests are committed for a capable PowerShell host; WSL static binding/boundary/workflow agreement proof passed |
| Final hygiene/diff/commit | passed | original shell/static/policy/artifact hygiene remains recorded; targeted successor `git diff --check`, conflict/stale/agreement scans, and complete diff/status/staged/secret/unrelated-change review passed; product tests are not applicable because only this plan changed; the original local task commit and this docs-only successor together form the durable handoff, with the successor identity recorded in Git history and the QA receipt |

## Done Ledger

- [x] Read repository authority in full and load `worktree-flow`, Avalonia, and Avalonia expert rules.
- [x] Accept sequential ownership of the assigned existing task worktree; verify exact path, branch, baseline, dirt, and no conflicts without allocating another worktree.
- [x] Reconcile supplied baseline timings and complete the admitted producer-to-consumer mechanism/sibling inventory.
- [x] Implement supervised fast/slow routes, no-dump VSTest policy, and bounded measured PowerShell forwarding/cleanup.
- [x] Close README, merge-helper, and Windows manual-CI full-suite consumer siblings without changing publication guards.
- [x] Repair process exit+EOF deadline, process-tree ownership, cancellation identity, cleanup diagnostics, and reached finite-command siblings.
- [x] Repair headless async dispatch completion and consolidate one shared session fixture per affected assembly with PerTest application isolation without a recovery state machine.
- [x] Replace directly reached timing sleeps with observable state/notification/disposal edges.
- [x] Close render-publication siblings immediately before every reached pre-input hit-test route.
- [x] Reclassify the three measured intrinsic tests and retain meaningful risks.
- [x] Measure forced source-workspace-cold provisioning without deleting caches or claiming dependency-cache-cold.
- [x] Prove focused process/headless and deterministic watchdog failure paths.
- [x] Add measured aggregate deadlines to every reached multi-stage RuntimeSmoke and nested-MSBuild path; retain 60s ordinary operation bounds and 45s only for measured parity.
- [x] Reuse runtime Windows Job Object containment for finite Windows test commands and add static-compile parent-exit/inherited-pipe proof.
- [x] Track/cancel/close/drain accepted test-server clients and handlers; prove held-read and held-response disposal.
- [x] Repair PowerShell binding/boundary behavior and Bash `--` handling; bound all slow external preflight and prove fake-child routes.
- [x] Prove headless acquisition timeout, startup-failure release, disposal ordering, and second-fixture acquisition.
- [x] Run exact repaired reliability/render tests and all three reclassified tests through the slow helper.
- [x] Run full affected Runtime, Controls, DebugHost, and Zellij projects.
- [x] Run final solution build, two final warm fast passes with fresh result paths, affected risk groups, and helper-driven all-slow.
- [x] Run final selection listing, script/static/docs agreement, stale wording, conflict, whitespace, secret, artifact, and complete-diff checks.
- [x] Update this plan with final timings/results and close every ledger item; this post-proof mutation is docs-only and does not stale application/test-route evidence.
- [x] Stage only task files, create the normal local task commit, and inspect post-hook status/diff; commit identity and post-hook state are reported in the QA receipt.
- [x] Reconcile the final mechanism-inventory rows and aggregate-proof wording through a docs-only successor; validate and commit only this plan without embedding the successor commit SHA in its own contents.

## Manual Blocker And Bypass Ledger

| Item | State | Effect | Bypass |
| --- | --- | --- | --- |
| Windows-native `Risk=RuntimeWslLifecycle`, Windows wrapper execution, Windows junction execution, and Windows launch/UI validation | operator-owned / native `pwsh` unavailable; not run from WSL | no Windows runtime/parser/UI acceptance claim | none; WSL interoperability prohibited; static cross-platform source/config proof remains agent-owned |
| External provider/LLM evaluation | not applicable and prohibited for this unit | deterministic application tests only | none |
| Publication/merge/cleanup | not authorized | local task commit and retained worktree only | none |
| Dependency-cache-cold sidecar provision | not required and not claimed | 300s remains an external-dependency operational cap rather than measured p95 | no cache deletion; forced source-workspace-cold proof is the accepted narrow evidence |
| Hang dump retention | rejected for canonical routes | timeout evidence is TRX/sequence/stage output only | none; route rejects non-`none` dump overrides |
| Independent post-candidate publication-boundary review | coordinator-owned next step after local candidate | does not authorize this owner to self-certify independent review | no bypass; return commit/receipt for targeted review |

## Decisions For Review

- **L1–L15 used:** the numeric/semantic boundaries in `Adopted Technical Limits` are the complete current decision set. They are reversible constants/route options, have below/at/above semantics and focused proof as recorded, and introduce no retry or degraded fallback.
- **Headless host-termination route used:** accepted dispatch is primary/coequal normal work until it settles; host termination at L4 is visible fail-closed isolation for non-cooperative work, not recovery. The failed host is not reused, diagnostics identify the test, and removal would require an isolation mechanism that can actually stop process-global work.
- **No-dump policy used:** canonical shell and PowerShell routes enforce `none`; sequence/TRX diagnostics remain. Retained dumps would require separate current authority and sensitive-artifact handling.
- **300s provisioning cap used:** this is an operational liveness cap for external dependency/cache/build behavior, not a latency SLO or p95 claim. The measured source-workspace-cold run was 44.48s with shared caches retained.
