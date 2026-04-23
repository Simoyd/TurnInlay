# 2026-04-23 Pre-Reference Integration Closure Plan

## Status
Completed

## Why This Plan Exists
The active forward plan says the next implementation step is the `Reference Integration Slice`.

A fresh repo-state review on `2026-04-23` verified that the current build/test baseline is green, the product-side runtime/control path is largely closed for the current goal, and the sample/reference path is still not landed.

That same review also confirmed that there is still a small but real pre-sample closure pass worth doing first: two already-documented control correctness gaps, a small amount of front-door doc drift, and a short list of narrow hardening items that are still reasonable to pull forward before host/sample integration.

This plan existed to turn the documented pre-sample closure work into one explicit sequencing authority before sample/reference implementation starts.

## Closure Verdict
This plan is closed.

Landed in this pass:
- blocked-state prompt submission now rejects non-empty prompts during `Initializing`, `Running`, `WaitingForTool`, `WaitingForApproval`, and `Cancelling` in both UI and method paths
- remaining async UI interaction paths now use shared exception routing through `ErrorRaised`
- focused control regressions now cover blocked submit behavior and UI-triggered error routing
- focused runtime regressions now cover safe pending-question restore, unsafe pending-approval downgrade, and corrupted autosave fallback
- front-door docs and forward plans now reflect landed truth, and the next honest step is `Reference Integration Slice`

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/architecture/repo-map.md`
- `docs/reference/control-contract.md`
- `README.md`
- `docs/reference/website-content-and-seo-handoff.md`
- `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md`
- `plans/2026-04-23-pre-reference-integration-full-review.md`
- current code under `src/`
- current tests under `tests/`

## Verified Baseline At Start
- `dotnet build OpenCodeAvalonia.sln` passes in the current workspace.
- `dotnet test OpenCodeAvalonia.sln --no-build` passes in the current workspace.
- `samples/` still contains only `.gitkeep`; the reference starter projects are not landed yet.
- `tests/OpenCodeAvalonia.SampleOrchestration.Tests` is still not landed.
- The current control submit gating still only blocks `Initializing` and `Cancelling`, which leaves active/pending run states insufficiently protected for a second submission.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs` still contains remaining `async void` UI handlers that do not all route failures through `ErrorRaised`.
- `README.md` still describes the pre-reference closure pass as in progress; `docs/reference/website-content-and-seo-handoff.md` was rechecked during execution and did not require markdown/rendering truth updates.

## Scope
In scope:
- close the documented pre-reference control correctness gate
- sync front-door docs to current landed truth
- pull forward only the narrow hardening items that materially reduce reference-integration risk without reopening product-boundary decisions
- leave a clean go/no-go checkpoint for starting the sample/reference slice

Out of scope:
- implementing `samples/OpenCodeAvalonia.SampleOrchestration`
- implementing `samples/OpenCodeAvalonia.SampleHost`
- advanced host-provided `Session` hardening
- host tool override/control mediation
- full release-readiness work beyond the targeted pre-sample hardening below

## Assumptions
- The black-box control path remains the real supported v1 path.
- Sample/reference work should demonstrate the settled product boundary, not compensate for missing product work.
- Minimal correct fixes are preferred over widening the public control contract.
- Front-door docs should reflect landed truth before sample/reference assets are introduced.

## Resolved During Execution
- Blocked programmatic `SubmitPromptAsync(...)` calls now fail explicitly via `InvalidOperationException`, and that behavior is covered in focused control tests plus the control contract doc.
- The only narrow runtime hardening pulled forward was focused regression coverage for safe pending-question restore, unsafe pending-approval downgrade, and corrupted autosave fallback; the remaining reviewed items stay deferred below.

## Sequenced Work

### 1. Repo Truth Sync
Scope:
- update `README.md` so it no longer claims markdown/rendering polish is still in progress
- update current-state/repo-map references so this plan is visible as the focused pre-reference execution authority
- update any other front-door/reference docs that still describe markdown/rendering work as unfinished

Why first:
- the repo should describe the actual landed product before adding sample/reference artifacts on top of it

### 2. Control Submit-State Closure
Scope:
- block second prompt submission while the session is already in active/pending states such as `Running`, `WaitingForTool`, `WaitingForApproval`, and `Cancelling`
- apply the same rule in command/method paths, not only button enabled state, so keyboard/programmatic paths cannot bypass it
- document or test the locked behavior for blocked programmatic submit attempts

Why second:
- this is the clearest remaining product-side correctness gap still sitting between the current control and honest host integration

### 3. Async UI Safety Closure
Scope:
- make remaining `async void` UI handlers exception-safe
- ensure failures from submit/retry/copy/open/model/variant/keyboard interaction paths route through `ErrorRaised` instead of escaping the UI thread
- prefer one small shared pattern/helper over repetitive ad hoc wrappers if that is the smallest correct implementation

Why third:
- sample/reference integration should not be the first place that UI-thread exception behavior gets pressure-tested

### 4. Focused Regression Coverage
Scope:
- add control tests for blocked-state submit behavior
- add control tests for exception-safe UI handler behavior and `ErrorRaised` routing
- keep the validation narrow and directly tied to the closure work above

Why fourth:
- the gate only closes cleanly if the known regressions are covered

### 5. Targeted Pre-Sample Hardening Sweep
Scope:
- evaluate and pull forward the small remaining hardening items that are still reasonable before sample/reference work:
  - restore regression gaps called out in the readiness review: safe pending-question restore, unsafe pending-approval downgrade, corrupted autosave fallback
  - upstream-drift hardening around handwritten runtime contracts/event parsing where narrow tests can cheaply reduce future churn
  - packaging/distribution posture beyond cache-download fallback only if the work is still small and directly helps the upcoming sample/reference story
- explicitly leave the following documented items deferred unless the user promotes them:
  - secured-remote `ServerEndpoint` auth/header hardening
  - sidecar integrity/signature verification
  - advanced `Session` path hardening
  - host tool override/control mediation
  - broader autosave-discovery convenience APIs

Why fifth:
- these are real documented gaps, but they are lower priority than the known control correctness gate and should only move forward if they reduce near-term integration risk without reopening boundaries

### 6. Pre-Reference Go/No-Go Recheck
Scope:
- rerun the solution build/test baseline
- confirm docs, control behavior, and any pulled-forward hardening are aligned
- either start `Reference Integration Slice` immediately after this checkpoint or record the exact residual blocker

Why last:
- this is the explicit handoff point from product-side closure into sample/reference work

## Execution Order
1. Repo Truth Sync
2. Control Submit-State Closure
3. Async UI Safety Closure
4. Focused Regression Coverage
5. Targeted Pre-Sample Hardening Sweep
6. Pre-Reference Go/No-Go Recheck

## Work Board
- [x] status: completed | owner: root | file scope: `README.md`, `docs/architecture/current-state.md`, `docs/architecture/repo-map.md`, `docs/reference/website-content-and-seo-handoff.md`, this plan | deliverable: repo-truth sync and focused-plan completion record | verification: doc review against current landed state | blocker: none | done-when: front-door docs reflect landed truth, and the website handoff is explicitly rechecked
- [x] status: completed | owner: root | file scope: `src/OpenCodeAvalonia.Controls`, `docs/reference/control-contract.md` | deliverable: blocked-state submit closure across UI and programmatic paths | verification: focused control tests plus full solution build/test | blocker: none | done-when: a second prompt cannot be accepted during active/pending run states, and blocked programmatic submits fail explicitly
- [x] status: completed | owner: root | file scope: `src/OpenCodeAvalonia.Controls` | deliverable: exception-safe async UI handler closure | verification: focused control tests plus full solution build/test | blocker: none | done-when: remaining UI-triggered async failures surface through `ErrorRaised` instead of escaping the UI thread
- [x] status: completed | owner: root | file scope: `tests/OpenCodeAvalonia.Controls.Tests` | deliverable: regression coverage for blocked submit and async-handler failure routing | verification: `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --no-build`; `dotnet test OpenCodeAvalonia.sln --no-build` | blocker: none | done-when: the known control gaps are covered by durable tests
- [x] status: completed | owner: root | file scope: `tests/OpenCodeAvalonia.Runtime.Tests`, relevant docs/plans | deliverable: targeted pre-sample hardening sweep and explicit defer list | verification: `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --no-build`; `dotnet test OpenCodeAvalonia.sln --no-build` | blocker: none | done-when: cheap high-value runtime/restore hardening is landed as narrow regression coverage or explicitly deferred with rationale
- [x] status: completed | owner: root | file scope: solution-wide docs/tests/plans | deliverable: pre-reference go/no-go checkpoint | verification: `dotnet build OpenCodeAvalonia.sln`; `dotnet test OpenCodeAvalonia.sln --no-build` | blocker: none | done-when: the repo is ready to begin `Reference Integration Slice` without known unresolved product-side correctness gaps

## Explicit Defers After Closure
- secured-remote `ServerEndpoint` auth/header hardening
- sidecar integrity/signature verification
- advanced `Session` path hardening
- host tool override/control mediation
- broader autosave-discovery convenience APIs

## Done When
- current docs match the actual landed product state
- blocked-state prompt submission is closed in both UI and method paths
- remaining async UI handlers are exception-safe and route through `ErrorRaised`
- the known control regressions have focused automated coverage
- any cheap pre-sample runtime/restore hardening has either landed or been explicitly deferred
- the next step after this plan is honestly `Reference Integration Slice`
