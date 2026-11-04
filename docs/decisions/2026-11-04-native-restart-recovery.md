# Native Restart Recovery For Private Owners

Date: 2026-11-04
Status: accepted locally; native recovery integration, final executable proof and targeted ownership verification complete.

## Scope And Decisions For Review

The user approved reuse of OpenCode's native restart behavior after interrupted children appeared as Running in the activity stack and All Active panes. Deployment and disposition of real existing sessions remain outside this local implementation.

- **R1 (used): Reuse native recovery behind ownership.** After `PrivateProfile.acquire` holds the exclusive lifetime lock, the CLI passes the trusted in-process `ServerOptions.experimental.restartContinuity` option. Startup invokes the existing `SessionRestart.resumeSuspendedSessions`, as managed-service startup does. Ordinary unowned standalone servers remain excluded; borrowers return before application boot. This is not an HTTP endpoint, profile setting or new recovery engine. The private database and lock resolve inside the same isolated profile. A temporary native-API helper that becomes the owner also runs recovery; a borrower does not.
- **R2 (used): Preserve native outcomes and scheduling.** Recoverable background children and claimed top-level sessions use native recovery's existing ten-attempt budget and at-least-once continuation semantics. Lost shell/image executions are reported cancelled, not replayed. Compaction pauses and next-safe-step STEER delivery remain unchanged. Unrecoverable foreground-child claims now receive native aborted terminal events before release; completed checkpoints retain their compacted outcome and locally active children are excluded. Lack of activity never becomes successful assignment completion.
- **R3 (used): Reconcile existing automatic panes.** All Active consumes current child-lifecycle snapshots, including removal of settled invocations whose launch is archived. Vanished idle slots retire through the existing five-second grace path, without deleting sessions or declaring task success. Busy children and faulted/initializing sources remain protected. Repeated terminal snapshots do not override a child's pending interaction. No new timer, widget, polling loop or retention limit is introduced.
- **R4 (used): Prepare recovery before admission.** Independent review found that a forked sweep could still settle old claims after new requests began executing. The process, fetch and embedded-SDK startup boundaries now await native recovery preparation before exposing request admission (and, for the process route, starting schedules). The existing native engine still forks resumed execution; startup does not wait for model/tool completion. This is ordering, not another lock, scheduler or recovery policy. Startup failure remains visible instead of silently publishing an incompletely prepared owner.
- **R5 (used): Keep completion facts independent of elapsed-time availability.** A verified completed receipt retains its tool count even when native start/end timestamps are missing or reversed. Runtime omits only the nullable duration, using the existing milliseconds-to-TimeSpan calculation when ordered; it does not clamp, fabricate or repair clocks. Controls already supports count-only final summaries. This replaces an invalid whole-summary timing gate, changes no stored data, and retains compacted/unfinished exclusion.

Subtraction: replace the managed-only recovery gate, silent unrecoverable-child claim clearing and stale All Active membership. No alternate scheduler or compatibility path remains. The native recovery budget and pane grace are unchanged, not newly selected thresholds.

## Behavior And Deployment Boundary

A new private owner can automatically resume eligible stored work, including when it is a temporary connection helper. Recovery is at-least-once, not an exactly-once guarantee for external tool side effects. Borrowing neither reruns recovery nor extends the owner's lifetime. Do not change private launch to global service mode, bypass its lock, delete session data or invent a C# recovery layer.

Parent compaction retains genuine active-child linkage; stopped-after-compaction children remain unfinished checkpoints. `/new` detaches the old conversation and automatic panes, not a cancel-all/delete operation. Error history and exact links remain inspectable after live rows retire. The existing [background UI precedent](2026-11-03-background-activity.md#ui-affordance-precedent-brief) still applies; no chrome/layout changed.

The three real old jobs from investigation were not resumed, cancelled, edited or deleted. Deployment/restart may recover them under native rules. Their real-data disposition belongs to the operator before deployment if resumption is not desired; this does not block local code/test handoff.

## Proof And Failure Dispositions

Baseline parent `68a4ae02b` / native `10668f7c58` failed the actual-owner-restart regression at its post-restart wait (`baseline-artifact.log`). Minimal native startup connection `7ab13c81b7`, pinned by parent `cc142bb66`, passed the same selected-artifact case with no new prompt/resume request (`recovery-artifact-first.log`). Native root check passed 35 tasks with existing lint warnings (`native-first-check.log`).

QA then exposed the missing foreground-child terminal fact and snapshot-removal cleanup. Native `1632e1ac7921928e602953377eeeedc898482672` and parent `7119dff3c5234662b6de6202b59ad7f07d9a932a` contain the repairs, preserving previous background/compaction/native-API and location-idle work. Logs below are under task-owned ignored `artifacts/native-restart/`.

| Proof | Status | Evidence |
| --- | --- | --- |
| Native root checks | passed | 35 tasks; `qa-native-check-final.log` |
| Native execution/restart | passed | 39 cases repeated ten times; `qa-execution-final.log` |
| CLI ownership/profile | passed | 43; `qa-cli-final.log` |
| Server ownership/routing | passed | 10; `qa-server-final.log` |
| Supplemental native regressions | passed | 61; `qa-native-regressions.log` |
| Native compaction/retry | passed | 7; `qa-native-compaction-retry.log` |
| Canonical fast | passed | 2,322 passed, four existing Windows-only skips; `qa-fast-final.log` |
| Selected-RID `Risk=RuntimeSidecar` | passed | 113; `qa-risk-sidecar.log` |
| Canonical all-slow | passed | 89; `qa-all-slow.log` |
| Windows/interactive desktop/real-provider deployment | not run | Operator-owned |

Artifact proof covers fresh question routing after restart, stale-request rejection, original invocation identity, paused-parent notices, borrower lifetime independence, temporary-helper recovery, shell cancellation without replay and foreground-child terminal status. Native image recovery uses existing deterministic coverage, not a real image provider. Headless host cases cover removed idle slots and busy/approval/faulted protection. Initial fixture and grace-path failures remain in earlier logs and were repaired before final passes. Test profiles/provider transports are isolated; no real model is queried. A supplemental native fixture observed ancestor skill-directory watcher subscriptions despite isolated HOME: this is not a claim of zero external reads or host writes.

Blockers: none for foundation/QA. Human Decisions: none for local implementation; review stored work before deployment if it must not resume. Expansion Options: alternate recovery policies, new controls and manual cleanup of real sessions require separate requests.

## Independent Review Follow-up

Review `review-271d0c0e22dd` covered product parent `7119dff3c`, native `1632e1ac79` and documentation index `62d911e81253324358492d7eb3937222be30383b`. It found one material admission/settlement race: the sweep captured active IDs before asynchronous request admission could create another live child, then could publish a false terminal fact for that child. The primary adopted the finding and R4's direct startup-ordering repair across all three callers. Executable reproof and targeted verification below passed. Earlier passing totals above are pre-repair history.

Native correction `3b4ef7bf2473bf325b61b358322f6accf5604870` awaits preparation at all three callers and removes the single-use fork helper. SDK preparation is explicitly interruptible inside host acquisition; the existing error finalizer disposes a partial runtime. No public HttpApi/schema changed, so client regeneration is not applicable. Native recovery budgets, resumed-drain scopes and the unowned gate are unchanged.

Deterministic store-dependency barriers hold the real sweep before orphan enumeration while fetch/SDK clients attempt public prompt admission. Startup/admission remain pending and the new child's claim remains absent until release; afterward real SessionExecution owns the child without an idle/terminal event while recovered parent and child model resolution are held. Process tests inspect exhausted claims immediately on return (no polling), reject early HTTP admission and prove ready with recovered model I/O held on a local fixture. Restoring forked startup failed all three boundary regressions (`r4-{server,sdk}-forked-baseline.log`). Native source proof passed: server barrier/ownership 70 cases across ten runs, SDK barrier/failure/cancellation 30 across ten runs, execution 390 across ten runs, server process/fetch regressions 23, full SDK 42, CLI ownership 43 and root check 35 tasks (`r4-*.log` under `artifacts/native-restart/`).

Retained failures: the first command used an incorrect relative runner path; initial fixture code used the wrong Fiber/history APIs, encoded IDs and an insufficient child-claim barrier, all corrected and reproved. The SDK cancellation test timed out before the interruptibility repair; its exact test and repeated suite now pass. CLI connection proof initially failed because the inherited `OPENCODE_PRINT_LOGS=1` emitted an extra stderr line; the exact case and 43-case suite pass with that flag unset only for the test command. No external configuration changed. Existing listener-count/lint warnings remain nonfatal.

### Exact Selected-Source Reproof

Parent candidate `94cce7d16fce69f8e679b311c710fcb69706e8a1` records the clean native correction and both aligned pins before SidecarEnsure. The required helper materialized the frozen task-local build, not a deployed app or an ambient sidecar. Both sample artifacts/stamps now select native `3b4ef7bf2473bf325b61b358322f6accf5604870`, `linux-x64`, `2.2.5-avalonia.dev`, executable SHA-256 `190bd1f64918f78c02083959489fb7c6a806fac6052eeaef60f814580e3be38a`; byte/stamp/gitlink/pin agreement passed. Shared dependency caches were retained; no dependency-cache-cold claim is made.

| Reproof | Status | Evidence under `artifacts/native-restart/` |
| --- | --- | --- |
| Exact restart artifact cases | passed | 6; `r4-artifact-restart-exact.log` |
| Compaction pause/queued result across owner restart | passed | 1; `r4-artifact-restart-compaction.log` |
| Canonical fast | passed | 2,322 passed, four existing Windows-only skips; `r4-fast.log` |
| RuntimeSidecar first run | failed | 112 passed, one child-summary assertion failed; `r4-risk-sidecar.log` |
| Exact child-permissions family rerun, unchanged source | passed | 10; `r4-child-permissions-exact-rerun.log` |
| RuntimeSidecar full rerun, unchanged source | passed | 113; `r4-risk-sidecar-rerun.log` |
| Canonical all-slow | passed | 89 (Runtime 68, Controls 21); `r4-all-slow.log` |
| Final solution build | passed | zero warnings/errors; `r4-solution-build.log` |
| Windows/GUI/real-provider/deployment | not run | Outside this WSL-local assignment |

The first artifact filter used a partial-class filename and selected only the compaction case; the corrected method-name selection then ran all six restart cases. The one broad-suite failure was `NativeArtifactChildPermissionsAndBackgroundOwnership(Always, false, false, false)`: the post-settlement activity-summary collection was empty at line 159. Source inspection found the assertion follows lifecycle/Ready observation while receipt-driven summaries are refreshed separately; this is not a proven root cause. The exact ten-case family, complete risk group and all-slow suite passed unchanged; no test was suppressed or production fallback added. This intermittent observation remains visible for primary review rather than being represented as a repaired deterministic defect.

Bounded R4 finishing is complete with no missing foundation or required proof blocker. Primary owns targeted verification and final acceptance. All inherited documentation was preserved/reconciled; no real old job, live profile, external configuration or installed app was changed. Local-only native/parent commits are retained; publication, protected-root integration and cleanup were not performed.

## Primary Finishing Evidence

Targeted review `review-b74c42ab3ca5` **passed** R4 and its process/fetch/SDK failure/cancellation paths at native `3b4ef7bf24`, parent `88b02b022` and index `4479d9db34bcd5bde577fc7fd07666c8fa9a4b7f`. No finding remains in that ownership boundary. It also confirmed that waiting for the exact final-summary snapshot does not weaken the original deadline/tool-count assertion.

That stronger artifact wait then **failed** on a third repeated family run (`final-summary-readiness-3.log`): native receipt/lifecycle were completed but the expected summary did not arrive before the unchanged deadline. The subsequent all-slow command was **not run** because the command chain stopped. Added sanitized timing/count diagnostics and three further family runs **passed** (`summary-facts-{1,2,3}.log`), without reproducing the failure. The original failing run did not capture timestamps, so its exact clock/publication cause is not retrospectively proven.

Direct source inspection nevertheless identified a deterministic defect: the entire final summary was gated on usable elapsed time, even though the existing contract permits count-only summaries. New missing/reversed/equal/ordered-time cases produced three **failed**, two **passed** on the old projection (`summary-clock-baseline.log`). R5 removes only that coupling. The artifact test now captures the exact final-summary snapshot and checks any duration against native receipt times rather than assuming wall-clock monotonicity. No host clock change, product retry/polling, timeout increase, or success fabrication was introduced. Focused child tests **passed** 45/45 (`summary-clock-fixed.log`), exact selected-artifact permissions **passed** 10/10 (`summary-final-artifact.log`), followed by final cumulative proof below. The original intermittent run's exact cause remains an evidence limit, not a claim that host clock behavior was repaired.

## Final Primary Acceptance

Accepted parent product commit: `b0c74b498dee0d61a90ce7b86b5810169b279e2b`; selected native source: `3b4ef7bf2473bf325b61b358322f6accf5604870`. Subsequent changes only record acceptance. The primary adopted R1–R5, verified the completed command outputs and exact executable identity, and found no remaining local implementation or required-proof gap. R4's clean targeted review remains current: the subsequent parent-only summary/count projection change does not alter ownership, admission, recovery or native execution.

- **passed:** final solution build, zero warnings/errors (`final-build.log`); canonical fast 2,327 with four existing Windows-only skips (`final-fast.log`); canonical all-slow 89/89, Runtime 68 plus Controls 21 (`final-slow.log`). Earlier native root, repeated barrier/execution and selected-artifact risk proof above remains applicable. No failing test was skipped and no deadline changed.
- **passed:** both sample sidecar byte/stamp/gitlink/pin checks at `3b4ef7bf24`, `linux-x64`, `2.2.5-avalonia.dev`, SHA-256 `190bd1f64918f78c02083959489fb7c6a806fac6052eeaef60f814580e3be38a`; full diff/conflict hygiene and local handoff checks.
- **not run:** Windows/managed-WSL manual validation, interactive app launch, real-provider/image-provider execution, deployment or real-session cleanup. No claim of repairing the host clock or of exactly-once external side effects is made.

Blockers: **none** for the evidenced local scope. Human Decisions: **none** for implementation; deployment must account for native automatic resumption of eligible stored work. The actual old jobs, live profiles, AuthSwitcher and external configuration remain unchanged. All subagents were foreground. Next operator action is matching frontend/custom-sidecar deployment and platform/manual proof; publication, protected-root integration and cleanup were not performed.
