# Parallel Control Startup Coordinator Plan

Date: 2026-05-19

## Scope

Capture the user-corrected requirement that host/sample code should be able to call multiple `OpenCodeControl.StartAsync(...)` operations in parallel, while OpenCodeAvalonia's hidden runtime-owned coordination handles shared sidecar startup and safe multi-session initialization.

This is a planning/documentation handoff only. It does not implement the coordinator changes, modify runtime/control behavior, or change Zellij SampleHost startup in this commit.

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

Implemented today:

- `OpenCodeSharedSidecarLeaseManager.Shared` is the hidden internal coordinator for built-in sidecar process leasing.
- Compatible built-in runtime sessions automatically acquire reference-counted leases when `ServerEndpoint` is null.
- Compatible sidecar process startup is coalesced through one shared startup task.
- Managed leases share one internal `/global/event` hub per lease key/process.
- Per-workspace bootstrap facts are single-flighted by `OpenCodeRuntimeBootstrapCache`.

Missing or incomplete today:

- There is no higher-level internal `OpenCodeRuntimeStartupCoordinator` that coordinates all startup phases behind `OpenCodeRuntime.StartSessionAsync(...)`.
- `OpenCodeRuntime.StartSessionAsync(...)` is currently a direct session factory plus `InitializeAsync(...)` call.
- `OpenCodeControl.StartAsync(...)` serializes only same-control startup and does not provide cross-control coordination.
- Launch resolution/provenance work happens before the shared lease-manager lock, so heavy concurrent starts can repeat resolver work before coalescing on the lease.
- There is no control-level test proving many public `OpenCodeControl.StartAsync(...)` calls can run concurrently and bind independent sessions.
- Zellij seeded-pane startup currently serializes panes and therefore gives the wrong host-contract signal.

## Correct Product Direction

Treat parallel host startup as a product-contract gap, not as a sample-host scheduling problem.

The supported shape should be:

1. Hosts configure each control normally.
2. Hosts may call all desired `StartAsync(...)` tasks in parallel.
3. Runtime-owned internal coordination coalesces shared sidecar startup, protects launch resolution/provenance pressure, coordinates bootstrap/event-hub setup, and keeps session state isolated.
4. Controls remain one active session surface each; no public sidecar manager, lease, credential, endpoint, PID, event hub, or sample pane coordinator is exposed.

## Proposed Implementation Route

1. Add tests that lock the intended host API contract before changing sample behavior.
   - Controls fast test: create several `OpenCodeControl` instances, inject gated built-in startup delegates, call `StartAsync(...)` for all controls with `Task.WhenAll`, prove startup delegates enter concurrently, and prove each control binds its own session or safely reports its own failure.
   - Runtime manager test: start many same-key lease acquires concurrently, including fixed-port same-key, and assert one process startup, shared endpoint/credentials/hub, correct refcounts, and clean disposal.
   - Cancellation race test: begin multiple same-key acquires, cancel one waiter before startup completes, then prove remaining waiters still succeed and the shared startup is not incorrectly cancelled.
   - Runtime/session fake-server test: start one runtime first, then concurrently start several more against the already-active lease and prove unique sessions, one global event stream, one bootstrap load per workspace, and isolated state.

2. Add or harden an internal runtime startup coordinator only where tests expose gaps.
   - Preferred location: `src/OpenCodeAvalonia.Runtime`, behind `OpenCodeRuntime.StartSessionAsync(...)` and before/around `OpenCodeRuntimeSession.InitializeAsync(...)`.
   - Keep `OpenCodeSharedSidecarLeaseManager` focused on process/lease topology; do not turn it into host workflow orchestration.
   - Consider coalescing launch resolution/provenance for compatible launch keys, bounding pressure on health/bootstrap/session-create work, and prewarming or safely sharing global-event startup where necessary.
   - Preserve cancellation isolation: one cancelled host/control startup must not cancel the shared startup required by other controls.

3. Update Zellij SampleHost seeded startup after product tests are in place.
   - Start all eligible seeded panes through the normal public control API in parallel.
   - Keep sample-local bookkeeping only for pane ownership, workspace configuration, failure aggregation, close/shutdown cancellation, and UI status summaries.
   - Remove or replace tests that encode sequential seeded startup as expected behavior; retain tests for shutdown safety and per-pane failure isolation.

4. Clarify docs.
   - Update `docs/reference/control-contract.md` so the lifecycle rule saying concurrent `StartAsync(...)` calls are serialized explicitly means concurrent calls on the same control instance.
   - Add a positive statement that multiple different controls may be started concurrently in the normal built-in path and runtime-owned coordination handles compatible sidecar sharing internally.
   - Keep host-owned shell boundaries intact: the host chooses panes/tabs/workspaces, but does not own sidecar/startup coordination for the normal black-box path.

5. Validate with the right layers.
   - Focused controls tests for public `OpenCodeControl.StartAsync(...)` concurrency.
   - Focused runtime tests for lease/coordinator concurrency, cancellation, bootstrap, and global event fanout.
   - Zellij SampleHost tests for parallel seeded startup and close/failure behavior without real sidecar provisioning.
   - Fast suite after implementation.
   - `Risk=RuntimeSidecar` or equivalent live current-RID proof if runtime startup/coordinator semantics change or release claims are updated.

## Ramifications And Guardrails

- Do not expose public coordinator APIs unless a separate advanced-host requirement is explicitly promoted.
- Do not add sample-only runtime fallbacks or sidecar endpoint plumbing.
- Do not use separate sidecar pools as a speculative fix; current authority targets one compatible app/process sidecar with per-directory/session isolation.
- Keep duplicate writable attachment to the same upstream session unsupported until an explicit block/serialize/mirror policy is implemented.
- Protect shared `/global/event` fanout from one slow/faulting subscriber delaying or breaking unrelated sessions, or record that risk with tests if not addressed in the first slice.
- Avoid caching transient unknown/empty bootstrap facts indefinitely if concurrent startup exposes provider/agent/command route flakiness.

## Investigation Lanes

Read-only xhigh investigation lanes used for this planning decision:

- Historical requirement lane: `session-id-0987`.
- Runtime/control architecture lane: `session-id-0986`.
- Contract/test lane: `session-id-0985`.
- Earlier runtime startup audit lane: `session-id-0994`.
- Earlier UI startup audit lane: `session-id-0993`.
- Earlier sidecar concurrency risk lane: `session-id-0992`.

Synthesis: the hidden coordinator requirement exists and is partially implemented at the shared sidecar lease/event/bootstrap layer. The missing gap is broader runtime startup coordination plus tests and sample behavior that demonstrate hosts can simply start many controls in parallel.

## Flat Done Ledger

- [x] Reframed the issue as a product/API startup coordination requirement rather than a sample-host workaround.
- [x] Verified existing docs already lock magic/internal shared sidecar coordination for the normal host path.
- [x] Verified current implementation partially satisfies the requirement through hidden shared sidecar leases, global-event fanout, and bootstrap caching.
- [x] Identified missing coverage for many public `OpenCodeControl.StartAsync(...)` calls running concurrently.
- [x] Identified Zellij sequential seeded startup as the wrong host-contract signal for the corrected requirement.
- [x] Captured the recommended implementation and validation route in this plan.

## Manual Blocker And Bypass Ledger

| Item | Required For | Blocker | Current Bypass/Scope | Status | Follow-up |
| --- | --- | --- | --- | --- | --- |
| Runtime implementation | Actual parallel startup fix | This plan is documentation-only by current user request | Record implementation route without code changes | Open | Implement in a separate write slice using this plan as authority. |
| Live current-RID sidecar proof | Runtime/coordinator release claim | No runtime code changed in this plan, and live proof was not requested | Not applicable for this docs-only handoff | Closed for this plan | Run `Risk=RuntimeSidecar`/live proof if later runtime startup semantics change. |
| Manual Windows/Zellij visual smoke | Screenshot-level UX confirmation after sample behavior changes | No sample code changed in this plan | Not applicable for this docs-only handoff | Closed for this plan | Run after Zellij parallel startup implementation if visual behavior matters. |

## Validation Plan For Future Implementation

- Run focused controls concurrency tests after adding them.
- Run focused runtime shared-sidecar/coordinator tests after adding them.
- Run focused Zellij SampleHost startup tests after switching seeded startup to parallel host calls.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` for normal code changes.
- Run matching `Risk=RuntimeSidecar` proof if the runtime startup coordinator, shared lease behavior, global event fanout, or sidecar claims change.
