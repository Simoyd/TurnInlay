# Parallel Control Startup Coordinator Plan

Date: 2026-05-19

## Status

- Phase: implementation and validation record for parallel control startup in task worktree.
- Last updated: 2026-05-19 after independent validation of focused concurrency tests, fast suite, DebugHost sidecar staging, live `Risk=RuntimeSidecar`, and docs hygiene checks.
- Current confidence: high for focused fake-server/headless coverage, normal fast suite coverage, and local current-RID live sidecar proof for the runtime sidecar risk group.
- Next action: review and any later authorized handoff; manual Windows/Zellij visual smoke remains open evidence if screenshot-level UX confirmation is needed.

## Scope

Capture and implement the user-corrected requirement that host/sample code should be able to call multiple `OpenCodeControl.StartAsync(...)` operations in parallel, while OpenCodeAvalonia's hidden runtime-owned coordination handles shared sidecar startup and safe multi-session initialization.

This implementation slice adds focused control/runtime/sample tests and changes Zellij SampleHost seeded startup to use parallel normal control startup. It does not expose a public coordinator API or introduce sample-owned sidecar/runtime coordination.

## User Requirement

- The normal host API should permit a host to start many controls with `Task.WhenAll(controls.Select(control => control.StartAsync(...)))`.
- Hosts should not need a sample-local startup scheduler, singleton sidecar manager, manually supplied endpoint, or serialized first-pane/remaining-pane workaround for the supported built-in path.
- Any required "magic" coordinator belongs inside `src/OpenCodeAvalonia.Runtime` and remains hidden/internal for normal hosts.
- The Zellij SampleHost should exercise the product contract rather than encoding host-side serialization as the expected integration pattern.

## Current Authority And Evidence

- `docs/decisions/2026-05-03-shared-app-process-sidecar-topology.md` already requires automatic app/process-level shared sidecar topology, internal runtime-owned lease acquisition, concurrent-control sidecar startup coalescing, one manager-owned global event hub, and validation for two controls starting concurrently.
- `docs/decisions/2026-05-03-desktop-parity-seam-decisions.md` locks the shared sidecar coordinator as magic/internal for the normal host path: if no coordinator is running when a control starts, runtime should start one with defaults.
- `docs/reference/desktop-parity-seams.md` repeats that normal hosts should not require a pre-started coordinator or manually supplied endpoint.
- `docs/architecture/product-boundary.md` places shared sidecar lifecycle under runtime/control, not host shell orchestration.
- Existing runtime tests prove important lower-level behavior: concurrent runtime sessions share one selected sidecar process, compatible lease acquisition coalesces startup, one global event stream is shared, and disposal of one session does not break another.

## Current Implementation Assessment

Implemented in this branch:

- `OpenCodeSharedSidecarLeaseManager.Shared` is the hidden internal coordinator for built-in sidecar process leasing.
- Compatible built-in runtime sessions automatically acquire reference-counted leases when `ServerEndpoint` is null.
- Compatible sidecar process startup is coalesced through one shared startup task.
- Managed leases share one internal `/global/event` hub per lease key/process.
- Per-workspace bootstrap facts are single-flighted by `OpenCodeRuntimeBootstrapCache`.
- Shared managed bootstrap discovery now uses a lease-scoped HTTP client rather than the first startup caller's disposable session client.
- Successful bootstrap facts with any `Unknown` provider/agent/command route state are retried instead of cached indefinitely.
- Focused control tests prove different `OpenCodeControl` instances can enter built-in startup concurrently and that one failed control startup does not block other concurrent controls.
- Focused runtime tests prove fixed-port same-key lease sharing, cancellation isolation during shared startup, cold parallel managed session startup, cancellation after lease acquisition during bootstrap, and retry behavior for `Unknown` bootstrap facts.
- Zellij SampleHost constructor-seeded panes now start eligible panes in parallel through each pane/control's normal startup path, with headless tests covering parallel startup, failure aggregation, close cancellation, and workspace-removal guards.

Still intentionally not part of this slice:

- No public startup coordinator API, sidecar manager, lease, credential, endpoint, PID, or event-hub surface was added.
- Same-control `OpenCodeControl.StartAsync(...)` calls remain lifecycle-gated; the concurrent startup contract is for different control instances.
- Manual Windows/Zellij visual smoke was not run in this implementation lane.

## Correct Product Direction

Treat parallel host startup as a product-contract gap, not as a sample-host scheduling problem.

The supported shape should be:

1. Hosts configure each control normally.
2. Hosts may call all desired `StartAsync(...)` tasks in parallel.
3. Runtime-owned internal coordination coalesces compatible shared sidecar startup, coordinates bootstrap/event-hub setup, and keeps session state isolated; launch resolution/provenance currently occurs before lease lookup, so residual pressure there remains a performance risk rather than an implemented coalescing guarantee.
4. Controls remain one active session surface each; no public sidecar manager, lease, credential, endpoint, PID, event hub, or sample pane coordinator is exposed.

## Implemented Route

This route has been executed in this branch and is retained as implementation history.

1. Add tests that lock the intended host API contract before changing sample behavior.
   - Controls fast test: create several `OpenCodeControl` instances, inject gated built-in startup delegates, call `StartAsync(...)` for all controls with `Task.WhenAll`, prove startup delegates enter concurrently, and prove each control binds its own control-owned runtime session object or safely reports its own failure. Do not conflate that with an upstream active conversation id, because default startup may leave `ActiveSessionId == null` until first prompt.
   - Controls cancellation/failure isolation test: one control startup can fail or cancel without preventing other concurrently started controls from binding.
   - Runtime manager test: start many same-key lease acquires concurrently, including fixed-port same-key, and assert one process startup, shared endpoint/credentials/hub, correct refcounts, and clean disposal.
   - Cancellation race test: begin multiple same-key acquires, cancel one waiter before startup completes, then prove remaining waiters still succeed and the shared startup is not incorrectly cancelled.
   - Runtime/session cold-parallel fake-server test: start several runtimes concurrently from no active lease/hub/cache and prove one process/hub, one bootstrap load per workspace, unique session objects or upstream session ids when `CreateSessionOnStart = true`, and isolated state.
   - Runtime/session cancellation-after-lease test: cancel one concurrent startup after lease acquisition but during health/bootstrap/global-event setup and prove remaining starts still get coherent capabilities and event subscriptions.

2. Add or harden an internal runtime startup coordinator only where tests expose gaps.
   - Preferred location: `src/OpenCodeAvalonia.Runtime`, behind `OpenCodeRuntime.StartSessionAsync(...)` and before/around `OpenCodeRuntimeSession.InitializeAsync(...)`.
   - Cover `OpenCodeRuntimeSessionRunner` automatically through its existing `OpenCodeRuntime.StartSessionAsync(...)` use.
   - Decide during implementation whether public advanced direct `OpenCodeRuntimeSession.InitializeAsync(...)` should share the same internal coordination seam or be explicitly documented as an advanced bypass; conservative default is to avoid divergent behavior when it can be covered internally without public API expansion.
   - Keep `OpenCodeSharedSidecarLeaseManager` focused on process/lease topology; do not turn it into host workflow orchestration.
   - Prefer minimal hardening of shared prerequisites before introducing a broad new object: coalesce launch resolution/provenance for compatible launch keys only if tests show pressure, bound health/bootstrap/global-event startup pressure where needed, and do not coalesce or serialize independent per-control upstream session creation unless tests prove the sidecar requires it.
   - Preserve cancellation isolation: one cancelled host/control startup must not cancel the shared startup required by other controls.
   - If bootstrap facts are single-flighted, avoid letting the first caller's cancellation/disposal poison the shared load or cache successful transient `Unknown` results indefinitely without an intentional recovery story.

3. Update Zellij SampleHost seeded startup after product tests are in place.
   - Capture a stable eligible seeded-pane snapshot and start all eligible panes through the normal public control API in parallel with `Task.WhenAll`.
   - Keep sample-local bookkeeping only for pane ownership, workspace configuration, failure aggregation, close/shutdown cancellation, and UI status summaries.
   - Keep workspace removal conservative while pane operations are in progress rather than adding a sample-side scheduler/cancellation policy.
   - Remove or replace tests that encode sequential seeded startup as expected behavior; retain tests for shutdown safety, aggregate status, close during in-flight startup, and per-pane failure isolation.

4. Clarify docs.
   - Update `docs/reference/control-contract.md` so the lifecycle rule saying concurrent `StartAsync(...)` calls are serialized explicitly means concurrent calls on the same control instance.
   - Add a positive statement that multiple different controls may be started concurrently in the normal built-in path and runtime-owned coordination handles compatible sidecar sharing internally.
   - Update Zellij SampleHost docs and current-state wording after implementation so they describe parallel seeded startup through normal control startup without promoting Zellij shell behavior into the reusable product API.
   - Keep host-owned shell boundaries intact: the host chooses panes/tabs/workspaces, but does not own sidecar/startup coordination for the normal black-box path.

5. Validate with the right layers.
   - Focused controls tests for public `OpenCodeControl.StartAsync(...)` concurrency.
   - Focused runtime tests for cold parallel lease/coordinator concurrency, cancellation, bootstrap, and global event fanout.
   - Zellij SampleHost tests for parallel seeded startup and close/failure behavior without real sidecar provisioning.
   - Fast suite after implementation.
   - `Risk=RuntimeSidecar` or equivalent live current-RID proof if runtime startup/coordinator semantics change or release claims are updated.

## Ramifications And Guardrails

- Do not expose public coordinator APIs unless a separate advanced-host requirement is explicitly promoted.
- Do not add sample-only runtime fallbacks or sidecar endpoint plumbing.
- Do not use separate sidecar pools as a speculative fix; current authority targets one compatible app/process sidecar with per-directory/session isolation.
- Keep duplicate writable attachment to the same upstream session unsupported until an explicit block/serialize/mirror policy is implemented.
- Protect shared `/global/event` fanout from one slow/faulting subscriber delaying or breaking unrelated sessions if the implementation touches global-event fanout or claims broader fanout failure isolation. Do not silently defer this while making stronger multi-control resilience claims.
- Avoid caching transient unknown/empty bootstrap facts indefinitely if concurrent startup exposes provider/agent/command route flakiness; promote this to acceptance criteria if bootstrap coordination changes.

## Investigation Lanes

Read-only xhigh investigation lanes used for this planning decision:

- Historical requirement lane: `session-id-0987`.
- Runtime/control architecture lane: `session-id-0986`.
- Contract/test lane: `session-id-0985`.
- Earlier runtime startup audit lane: `session-id-0994`.
- Earlier UI startup audit lane: `session-id-0993`.
- Earlier sidecar concurrency risk lane: `session-id-0992`.
- Max-confidence contract/API lane: `session-id-0984`.
- Max-confidence runtime concurrency lane: `session-id-0983`.
- Max-confidence validation lane: `session-id-0982`.
- Max-confidence Zellij/sample UX lane: `session-id-0981`.
- Max-confidence sequencing/minimality lane: `session-id-0980`.

Original synthesis before implementation: the hidden coordinator requirement existed and was partially implemented at the shared sidecar lease/event/bootstrap layer. This branch closed the identified test and Zellij sample-behavior gaps without adding a public coordinator API.

## Max-Confidence Review Synthesis

Human-needed decisions: none. All review lanes converged on the same safe defaults: no public coordinator API, no sample-local sidecar orchestration, no separate sidecar pools, no duplicate-writable-session support expansion, same-control `StartAsync(...)` remains guarded, and different control instances should be startable concurrently through the normal built-in path.

Material refinements from review:

- Add cold parallel runtime/session tests, not only warm tests after one runtime is already active.
- Distinguish control-owned runtime session objects from upstream active session ids in tests and docs because lazy startup can succeed with `ActiveSessionId == null`.
- Treat cancellation isolation as a shared-task invariant across lease acquisition, health checks, bootstrap, and global-event startup.
- Prefer minimal hardening of existing shared prerequisites before adding a broad new coordinator object; introduce a named internal coordinator only if tests show that lease/bootstrap/hub-local hardening is not enough.
- If global-event fanout is touched or stronger fanout resilience is claimed, per-subscriber slow/fault isolation must be tested or the claim must be narrowed.
- Switch Zellij seeded startup to parallel `Task.WhenAll` only after product/runtime tests lock the intended public host behavior.
- Update `plans/README.md` because this plan is now a current routing artifact for the parallel control startup gap.

## Flat Done Ledger

- [x] Reframed the issue as a product/API startup coordination requirement rather than a sample-host workaround.
- [x] Verified existing docs already lock magic/internal shared sidecar coordination for the normal host path.
- [x] Verified current implementation partially satisfies the requirement through hidden shared sidecar leases, global-event fanout, and bootstrap caching.
- [x] Identified missing coverage for many public `OpenCodeControl.StartAsync(...)` calls running concurrently.
- [x] Identified Zellij sequential seeded startup as the wrong host-contract signal for the corrected requirement.
- [x] Captured the recommended implementation and validation route in this plan.
- [x] Ran five max-confidence read-only xhigh lanes and incorporated their synthesized refinements.
- [x] Updated current plan routing so future agents can find this handoff.
- [x] Added control tests proving different `OpenCodeControl` instances can enter built-in startup concurrently and that one failed control startup does not block other concurrent controls.
- [x] Added shared lease-manager tests for fixed-port concurrent same-key acquire and cancellation isolation for one waiter during shared startup.
- [x] Added cold parallel managed-runtime fake-server coverage proving shared bootstrap/global-event startup and independent upstream session creation.
- [x] Changed Zellij SampleHost constructor-seeded startup to start eligible panes in parallel through normal pane/control startup while retaining failure aggregation and shutdown/removal guards.
- [x] Updated control contract, current-state, and Zellij SampleHost docs for the concurrent multi-control startup contract.
- [x] Fixed the review-identified bootstrap single-flight ownership gap by loading shared managed bootstrap facts through a lease-scoped HTTP client rather than the first startup caller's disposable session client.
- [x] Hardened bootstrap caching so successful facts with any `Unknown` provider/agent/command route state are not retained indefinitely and later startup can retry coherent discovery.
- [x] Added focused runtime coverage for cancellation after lease acquisition while bootstrap is blocked, proving another concurrent startup still completes with coherent capabilities and the shared global event setup.
- [x] Added focused cache coverage proving `Unknown` bootstrap facts are retried while coherent facts remain cached.
- [x] Integrated latest `origin/dev` into the task branch for push closeout and resolved the `docs/architecture/current-state.md` conflict by preserving both the parallel seeded-startup truth and newer session-header/workspace-menu truth.

## Manual Blocker And Bypass Ledger

| Item | Required For | Blocker | Current Bypass/Scope | Status | Follow-up |
| --- | --- | --- | --- | --- | --- |
| Runtime implementation | Actual parallel startup fix | None for this slice | Existing hidden lease/global-event coordination remains sufficient, but shared bootstrap now uses a lease-scoped HTTP client and avoids indefinite `Unknown` caching; no public coordinator API was added | Closed | Reopen only if later validation exposes an untested startup phase gap. |
| Live current-RID sidecar proof | Runtime/coordinator release claim | None for this slice | `Risk=RuntimeSidecar` passed after DebugHost build staged the current-RID sidecar | Closed | Rerun if runtime sidecar semantics or sidecar artifacts change again. |
| Manual Windows/Zellij visual smoke | Screenshot-level UX confirmation after sample behavior changes | Manual Windows smoke not run by this agent | Automated headless sample tests cover startup semantics; visual smoke remains optional evidence | Open | Run `run-windows.cmd` manually if screenshot-level Zellij confirmation is needed. |
| Sidecar staging/submodule initialization | Validation side effects awareness | DebugHost build validation initialized/built `upstream/opencode` to stage the linux-x64 sidecar | Do not clean up in this docs/ledger cleanup lane | Open | Classify/handle during later authorized cleanup or handoff, not here. |

## Implementation Validation

- [x] Focused Controls concurrency tests passed: 2 tests, covering concurrent different-control built-in startup and one-control failure isolation.
- [x] Focused Runtime concurrency/bootstrap tests passed: 5 tests, covering fixed-port same-key lease sharing, cancelled waiter isolation, cold parallel managed session startup, cancellation after lease acquisition during bootstrap, and `Unknown` bootstrap-facts retry.
- [x] Focused Zellij parallel startup tests passed: 4 tests, covering parallel default seeded startup, close cancellation, workspace-removal guard, and per-pane failure aggregation.
- [x] Fast suite `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: Core 15, Runtime 233, Controls 192, DebugHost 20, ZellijSampleHost 58.
- [x] DebugHost sidecar staging `dotnet build samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj` passed and staged the linux-x64 sidecar.
- [x] Live current-RID `Risk=RuntimeSidecar` validation passed with required environment variables and filter: Runtime 17 tests.
- [x] `git diff --check` passed.
- [x] Conflict-marker scan passed.
- [x] Unresolved-conflict scan passed.
- [x] Validation note: DebugHost sidecar staging initialized/built `upstream/opencode`; this lane intentionally did not clean it up.
- [x] Post-`origin/dev` integration validation passed: focused Controls concurrency tests (2), focused Runtime concurrency/bootstrap tests (5), focused Zellij parallel startup tests (4), fast suite `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`, DebugHost sidecar staging build, live current-RID `Risk=RuntimeSidecar` (Runtime 17), `git diff --check`, and unresolved-conflict scan.

## Future Validation Guidance

- Rerun focused controls/runtime/Zellij startup tests if this concurrency behavior changes again.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` for normal code changes.
- Rerun matching `Risk=RuntimeSidecar` proof if runtime startup, shared lease behavior, global event fanout, sidecar artifacts, or sidecar claims change.
- Manual Windows/Zellij visual smoke remains optional evidence for screenshot-level UX claims and was not run here.
