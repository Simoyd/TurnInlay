# 2026-04-23 Pre-Host-Integration Hardening Plan

## Status
Completed

## Why This Plan Exists
The six-lane host-integration readiness review found that the black-box control/runtime path is close to sample-host work, but not solid enough to call host integration ready without one narrow hardening gate.

This plan locks the work to complete before the `Reference Integration Slice` starts. It intentionally excludes release posture work, which the user wants to handle after host integration.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/architecture/repo-map.md`
- `docs/reference/control-contract.md`
- `docs/playbooks/agent-dispatch-prompt-standard.md`
- `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md`
- `plans/2026-04-23-host-integration-readiness-review.md`
- current code under `src/`
- current tests under `tests/`

## User Decisions Locked For This Plan
- Use a flags-based `OpenCodeSessionChangeKind` posture for multi-lane session change notifications.
- Raise public `OpenCodeControl` events on the Avalonia UI thread.
- Treat `HostBridge` as the handler when it is present; public events are notifications in that mode. Without `HostBridge`, events and built-in inline UI remain the host interaction path.
- On failed runtime commands, set `LastError`, notify error, force a refresh, and remain `Faulted` only if refresh cannot recover.
- Add focused regression tests for the hardening fixes now.
- Defer release posture, package/CI work, and full release-regression lanes until after host integration.

## In Scope
- core contract change-set notification hardening
- runtime refresh coalescing and command failure recovery
- control public event UI-thread safety
- control startup/reset race hardening and cleanup-on-bind-failure
- reset-aware host-bridge approval/question awaits
- programmatic submit gating alignment with `AllowUserInput` and valid session states
- public UI-affecting method dispatcher normalization where needed
- `HostBridge` versus event precedence documentation and behavior tests
- external-open double-handling prevention and exact `http`/`https` URL classification
- minimal sample-host readiness polish for accessibility/theming hooks where small and directly tied to embedding confidence
- a short Reference Integration Slice design before sample host code starts
- focused core/runtime/control tests for the hardening fixes
- durable docs updates in the same pass

## Out Of Scope Until After Host Integration
- CI workflow and cross-platform validation matrix
- NuGet/package metadata and `dotnet pack` validation
- native sidecar bundling policy and package include rules
- sidecar checksum/signature/manifest validation
- deterministic-vs-real-sidecar smoke taxonomy for release lanes
- full release-readiness regression matrix
- advanced host-provided `Session` hardening
- host tool override/control mediation
- secured remote `ServerEndpoint` auth/header hardening
- broad autosave-discovery convenience APIs
- full accessibility/theming maturity beyond minimal sample-host polish
- deep markdown/code-block size-based rendering limits unless a small safe guard naturally falls out of the control pass
- stable prompt/option ids for questions unless implementation proves the sample needs them now
- richer external-open correlation metadata unless implementation proves the sample needs it now

## Implementation Sequence

### 1. Core Change Notification Contract
Scope:
- convert `OpenCodeSessionChangeKind` to a `[Flags]` enum with `None`, individual lane values, and an `All` value if useful
- preserve existing lane names so downstream semantics remain readable
- update `OpenCodeSessionChangedEventArgs` and call sites to support multi-lane notifications
- update core/control/runtime tests and docs

Done when:
- one event can truthfully report multiple changed lanes
- existing single-lane behavior still works
- docs describe change-set semantics

### 2. Runtime Refresh And Command Recovery
Scope:
- replace single-kind refresh coalescing with accumulated flags
- ensure `RefreshAllAsync(...)` notifies all affected lanes after coalesced refreshes
- wrap submit, cancel, approval response, question response, and question reject paths with failure recovery
- on command failure, set `LastError`, notify `Error`, attempt a state refresh, and remain `Faulted` only if refresh cannot recover

Done when:
- approval/question/transcript/state/tool/capability lanes cannot be lost by refresh coalescing
- failed command calls do not strand local state in stale `Running`, `Cancelling`, or pending states
- focused runtime tests cover recovery behavior

### 3. Control Event, Lifecycle, And Host-Bridge Hardening
Scope:
- centralize public event raising so `PromptSubmitted`, `CancelRequested`, `SessionStateChanged`, `MessageInvoked`, `ApprovalRequested`, `ExternalOpenRequested`, and `ErrorRaised` are raised on `Dispatcher.UIThread`
- gate concurrent `StartAsync(...)` calls and reset/session replacement races
- dispose a started control-owned session if `BindSession(...)` fails
- add reset/disposal versioning and cancellation for host-bridge approval/question awaits
- pass cancellation tokens to `IOpenCodeHostBridge` calls
- align `SubmitPromptAsync(...)` with `AllowUserInput` and valid states; block `Uninitialized`, `Faulted`, and `Disposed` unless implementation proves a safer explicit exception path
- marshal public UI-affecting methods such as `SetDraftText`, `AppendDraftText`, and `FocusComposer` to the UI thread or document and enforce UI-thread requirements

Done when:
- host subscribers can update Avalonia UI from control events safely
- reset cancels or invalidates outstanding host-bridge work
- concurrent startup cannot leak sessions
- programmatic and built-in UI submission gates match
- focused control tests cover the hardening behaviors

### 4. HostBridge/Event Precedence And External Open Cleanup
Scope:
- lock behavior that `HostBridge` handles approvals/questions/external opens when present, while events are notifications in that mode
- when `HostBridge` is absent, preserve event and inline UI behavior for host integration
- prevent accidental double external-open handling
- fix URL classification to exact `http` or `https` schemes
- update `docs/reference/control-contract.md` with the locked semantics

Done when:
- the sample host has one obvious way to handle approvals/questions and external opens
- hosts wiring both bridge and events do not accidentally perform duplicate actions
- tests cover bridge-present and bridge-absent external-open behavior

### 5. Minimal Sample-Host Readiness Polish
Scope:
- add only small, high-value automation names or accessibility labels for composer, submit/cancel, approval/question actions, model/variant selectors, and major transcript actions
- introduce or document the first resource-key/theming hooks only where hardcoded values would make sample-host adoption misleading
- do not start a broad style/template redesign

Done when:
- the sample host will not copy obviously inaccessible or unthemeable patterns as the default example
- scope remains clearly smaller than a full accessibility/theming maturity pass

### 6. Reference Integration Slice Design
Scope:
- create or update a short dated plan for the upcoming sample/reference implementation
- lock black-box mode only for the sample host
- define workspace selection, storage-root placement, autosave posture, approval/question UX, OS external-open behavior, and sample smoke criteria
- explicitly state that sample code shows tool activity visibility but not host tool override/control mediation

Done when:
- another agent can implement the sample host without inventing product doctrine in code
- sample acceptance criteria are durable before sample projects are created

### 7. Validation And Docs
Scope:
- update `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, and `docs/architecture/repo-map.md` if public contract, lifecycle, or plan truth changes
- update this plan with final status, validation, blockers, and residual risks
- run `dotnet build OpenCodeAvalonia.sln`
- run `dotnet test OpenCodeAvalonia.sln`

Done when:
- focused tests and the full solution baseline pass, or blockers are recorded durably
- docs match the implemented behavior

## Work Board
- [x] status: done | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Core`, core tests, contract docs | deliverable: flags-based session change notifications | verification: focused core tests plus solution test baseline | blocker: none | done-when: multi-lane change events are supported and documented
- [x] status: done | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Runtime`, runtime tests | deliverable: refresh coalescing and command failure recovery | verification: focused runtime tests plus solution test baseline | blocker: none | done-when: coalesced refreshes and command failures recover safely
- [x] status: done | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Controls`, control tests | deliverable: UI-thread events, lifecycle race cleanup, reset-aware bridge awaits, submit gating, public UI method handling | verification: focused control tests plus solution test baseline | blocker: none | done-when: control embedding behavior is host-safe
- [x] status: done | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Controls`, control docs/tests | deliverable: `HostBridge`/event precedence and external-open cleanup | verification: focused control tests | blocker: none | done-when: no double handling and exact URL classification is covered
- [x] status: done | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Controls`, docs if needed | deliverable: minimal accessibility/theming readiness polish | verification: build plus source/test review | blocker: none | done-when: obvious sample-host adoption issues are reduced without broad redesign
- [x] status: done | owner: implementation agent | file scope: `plans/`, sample docs as needed | deliverable: Reference Integration Slice design plan | verification: doc review against product boundary | blocker: none | done-when: sample implementation scope and acceptance criteria are explicit
- [x] status: done | owner: implementation agent | file scope: docs and solution-wide validation | deliverable: docs sync and validation closeout | verification: `dotnet build OpenCodeAvalonia.sln`; `dotnet test OpenCodeAvalonia.sln` | blocker: none | done-when: plan is completed or blockers are explicit

## Completion Notes
- `OpenCodeSessionChangeKind` is now a `[Flags]` enum with `None` and `All`; `OpenCodeSessionChangedEventArgs` supports multi-lane flag checks.
- Runtime refresh queueing now accumulates change flags instead of overwriting the previous lane, and refresh notifications include the requested lanes plus state/tool/capability lanes touched by the refresh.
- Runtime submit, cancel, approval response, question response, and question rejection failures now set `LastError`, notify `Error`, force a refresh, and only remain `Faulted` if refresh cannot recover.
- `OpenCodeControl` raises public events on `Dispatcher.UIThread`, serializes concurrent `StartAsync(...)` calls, disposes started owned sessions that fail to bind, cancels reset-stale host-bridge approval/question awaits, and aligns programmatic submit with `AllowUserInput` plus `Ready` state.
- `HostBridge` is now the handler for approvals/questions/external opens when present; public events remain notifications and expose bridge-handled state where relevant.
- External-open classification now treats only exact `http` and `https` schemes as URLs.
- The control XAML now has first-pass automation names and resource-key brushes for major surfaces to avoid seeding inaccessible or unthemeable sample patterns.
- The Reference Integration Slice design plan was created at `plans/2026-04-23-reference-integration-slice-design-plan.md`.

## Validation
- `dotnet build OpenCodeAvalonia.sln` passed on 2026-04-23.
- `dotnet test OpenCodeAvalonia.sln` passed on 2026-04-23.

## Blockers And Residual Risk
- Blockers: none.
- Residual release-posture work remains intentionally deferred until after host integration: CI, package metadata, native sidecar package inclusion policy, sidecar integrity verification, deterministic-vs-real-sidecar smoke taxonomy, and the full release-readiness regression matrix.

## Historical Dispatch Prompt For Implementation Agent
This completed prompt predates the current worktree-first workflow and is retained as execution history only. Do not reuse it as live dispatch guidance; future write-task prompts must require the thread's assigned exclusive task worktree, creating one from fetched `origin/dev` only when the thread does not already have one, keep the root checkout protected on local `dev`, prohibit edits in other workspaces or sharing another thread's worktree, and prohibit feature edits directly on `main` or `dev`.

```text
You own the Pre-Host-Integration Hardening pass for OpenCodeAvalonia.

Use `gpt-5.5` if the tool exposes model controls. Use `xhigh` reasoning for contract/lifecycle decisions and at least `high` reasoning for implementation.

This prompt is procedural only. Do not treat it as product authority, and do not rely on pasted context over repo files.

Before substantive work, read `AGENTS.md` in full. Then read, in order:
1. `docs/architecture/current-state.md`
2. `docs/architecture/product-boundary.md`
3. `docs/architecture/repo-map.md`
4. `docs/reference/control-contract.md`
5. `docs/playbooks/agent-dispatch-prompt-standard.md`
6. `plans/2026-04-23-host-integration-readiness-review.md`
7. `plans/2026-04-23-pre-host-integration-hardening-plan.md`
8. current source under `src/`
9. current tests under `tests/`

Execute `plans/2026-04-23-pre-host-integration-hardening-plan.md` end to end. Derive scope, sequencing, locked decisions, deferrals, acceptance criteria, docs updates, and validation from that file and current repo state.

Keep docs current in the same pass. Update `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, `docs/architecture/repo-map.md`, and relevant plans whenever public contract, lifecycle, sequencing, validation, or boundary truth changes.

Run the strongest honest validation:
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`

If validation is blocked, record the exact blocker in the plan and final response. If any scoped item cannot close fully, make the residual risk durable in `plans/2026-04-23-pre-host-integration-hardening-plan.md` and explain the next honest step.
```
