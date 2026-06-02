# Managed WSL Error Surfacing Implementation Plan

Date: 2026-06-02

## Status

- Phase: max-confidence planning complete; ready for a separate implementation prompt.
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-wsl-error-surfacing-audit`.
- Branch: `ai/wsl-error-surfacing-investigation`.
- Parent branch: `ai/wsl-windows-sidecar-investigation`.
- Current confidence: high for a narrow SampleHost-first display fix; lower for optional runtime wording polish until implementation reproduces which messages actually reach the UI.
- Next action: implement P0 only unless the user explicitly promotes optional P1/P2 items during implementation.

## Goal

Make already-detected Zellij SampleHost and managed WSL startup failures visible and actionable, especially the user-reported case where changing a started pane to a Managed Ubuntu WSL workspace attempts startup and then leaves the pane showing the generic `OpenCode not started` overlay without a failure modal or details.

## Scope

This should be an error-display and diagnostics-surfacing slice, not a managed WSL architecture rewrite. The reviewed default is to fix the missing SampleHost display path first and avoid changing runtime semantics, public control contracts, rollback behavior, or WSL provisioning behavior.

In scope:

- Show a failure modal/details surface when pane workspace switching fails during startup.
- Preserve and display existing `LastStartupErrorDetails` / exception details through existing SampleHost modal patterns.
- Make failure state visible enough that the generic embedded-control `OpenCode not started` overlay does not become the only apparent result after a failed switch.
- Improve closely related SampleHost failure text where the current code already knows a runtime/catalog/managed WSL failure reason but hides it behind generic status.
- Add focused source tests for those surfaces.
- Preserve current redaction rules for endpoint/auth/process details.

## Out Of Scope

- Do not change managed WSL provisioning semantics, package layout, sidecar selection, or process lifecycle.
- Do not add WSL/Ubuntu/toolchain installation or downloads.
- Do not add official/ambient sidecar fallbacks.
- Do not change public `OpenCodeControl` contracts unless explicitly promoted by the user.
- Do not implement broad rich retry/repair/wizard flows.
- Do not add host-side WSL file-open mapping or path conversion.
- Do not launch GUI/WSL validation as part of implementation unless explicitly authorized for that exact run.

## Authority Inputs

- `AGENTS.md` and `worktree-flow` for branch/worktree/validation/handoff rules.
- `plans/2026-06-02-wsl-samplehost-error-surfacing-investigation.md` for the recorded investigation.
- `plans/2026-05-31-managed-ubuntu-wsl-self-provisioning-plan.md` for managed WSL support posture and live-proof blockers.
- `plans/2026-06-01-managed-wsl-linux-sidecar-auto-build-plan.md` for dev launcher auto-build scope.
- `docs/architecture/current-state.md` and `docs/reference/control-contract.md` for current product/control/runtime truth.

## Review Lanes

Read-only `investigate`/xhigh review lanes used on 2026-06-02:

| Lane | Session | Lens |
| --- | --- | --- |
| 1 | `session-id-0534` | Product/user outcome and scope boundary. |
| 2 | `session-id-0532` | Implementation feasibility, sequencing, and hidden coupling. |
| 3 | `session-id-0530` | Edge cases, failure modes, state, concurrency, and rollback. |
| 4 | `session-id-0529` | Validation strategy, diagnostics quality, security/redaction, and acceptance criteria. |

## Current Plan

### P0: Fix the reported workspace-switch startup failure surface

- In `ChangePaneWorkspaceAsync(ZellijSamplePane, ZellijSampleWorkspaceReference)`, after `StartControlAsync(...)` throws and `MarkPaneRuntimeStartupFailed(pane, ex)` records details, show a modal using the existing failure-detail pipeline.
- Prefer reusing `ShowPaneStartupFailureAsync(pane)` or a narrow helper that accepts a context-specific message while preserving `pane.LastStartupErrorDetails`.
- Keep the status text actionable: switching failed, the pane is off, and built-in/managed startup may need app restart or host-level reset after fail-stop.
- Ensure the UI refresh path still exposes the pane error badge/status after failure.
- Preserve existing switch-start failure semantics: after the new target is applied and startup fails, the pane remains off/failed on the attempted target. Do not silently roll back to the previous workspace unless the user explicitly promotes that behavior.
- Ensure only one failure modal is shown for a single switch failure and only after operation-generation checks confirm the pane is still current.

### P1: Preserve root-cause details for catalog/bootstrap failure surfaces

- Optional but recommended if touched tests confirm the bug: when built-in/managed runtime catalog bootstrap fails, include `_modelCatalog.ErrorMessage` in pane-level details/status instead of only generic restart/reset guidance.
- Fix the delayed/deferred catalog failure edge so runtime/external catalog failures are classified through `MarkPaneCatalogBootstrapBlocked(...)` rather than downgraded to configuration-blocked.
- Keep pure missing model/default configuration blocks as configuration-blocked and status-only unless a separate user decision promotes broader modal coverage.

### P2: Tighten managed WSL diagnostic wording that reaches the UI

- Conditional, not a blocker for P0. Translate raw runtime WSL preflight markers such as non-Ubuntu/root-user into human-readable messages only if implementation/tests prove those raw markers reach the user-facing details surface.
- Wrap WSL command timeout/cancellation with operation/distro-specific wording only when the failure is timeout-shaped rather than caller cancellation.
- Do not add new WSL operations solely for diagnostics unless separately accepted.

### P0/P1 Tests

- Add a Zellij SampleHost test for started pane workspace switch to Managed Ubuntu WSL where `StartControlAsync` throws; assert modal/details, failure classification, error badge/state, and actionable status.
- Assert the modal/details include runtime acquisition/target/distro/Linux path context and exception/root-cause text, and do not include runtime-owned generated endpoint/auth/process internals.
- Assert exactly one modal/details surface for one switch failure.
- Assert the failed pane is off and marked failed on the attempted target, not silently rolled back.
- Add a test for deferred catalog runtime failure classification/details.
- Add targeted runtime/provisioner tests only for diagnostic string shaping if Phase 3 changes runtime wording.
- Prefer exact focused tests before broad fast-suite validation.

## Synthesized Review Findings

- Human decisions: none for the minimal display-only fix.
- The safe default is SampleHost-first. The reported symptom comes from an operator-triggered SampleHost workspace-switch path that already records failure details but does not show them.
- Do not change public `OpenCodeControl` contracts or control overlay semantics in this slice. The generic `OpenCode not started` overlay after failed explicit startup is expected control behavior; SampleHost must add the missing host-owned error surface.
- Do not change managed WSL provisioning, launch, package, fail-stop, or reset behavior.
- Do not add WSL-side workspace existence preflight in this slice. That would add runtime behavior and WSL commands beyond display work.
- Do not change rollback semantics without user approval. Reset failure currently rolls back to the previous started pane; start failure after applying the new target leaves the pane off/failed on that target.
- Avoid broad modal expansion. Simple guards and pure configuration blocks can remain status-only unless separately promoted. Indiscriminate modals risk duplicate/stale dialogs because SampleHost does not have a broad modal dedupe/queue policy.
- Redaction is a must-have acceptance criterion. `CreateStartupFailureDetails(...)` is a details builder, not a sanitizer, so tests should prove generated endpoint/auth/process internals are absent from the new details surface.

## Defaults And Decisions Made

- Default to SampleHost-first fixes because the reported problem is SampleHost failing to display an already-recorded failure.
- Default to no public `OpenCodeControl` contract changes in this slice.
- Default to modal/details for operator-triggered workspace-switch startup failures.
- Default to status-only for simple guard failures such as invalid local path or operation blocked, unless review finds a severe silent failure path.
- Default to no WSL-side workspace existence preflight in this slice; record as future/proposed only if reviewers find it necessary for error display correctness.

## Human Decisions

None for the minimal P0 display-only fix.

Ask the user before any of these scope expansions:

- Rolling back failed workspace switches to the previous workspace/session configuration instead of leaving the pane off on the attempted target.
- Adding or changing public `OpenCodeControl` error APIs, event args, or failed-start state.
- Adding WSL-side workspace existence preflight or other new WSL operations solely for diagnostics.
- Adding broad modal coverage for reset, close, workspace removal, background runtime `ErrorRaised`, or pure model/default configuration blocks.
- Running live Windows GUI/WSL validation from an agent.

## Gaps, Concerns, And Blockers

- Exact root cause of the user's live failed WSL start remains unknown because the current UI did not show details.
- Live Windows/WSL validation remains manual/operator-owned and not part of planning.
- Public control-level failed-start state may be useful but is intentionally out of initial scope because it is a broader product/API compatibility question.
- Pending shell-state saves may persist a failed switch target because the new workspace override is applied before startup and successful switch is the only path that marks shell state dirty. This should be characterized by the focused workspace-switch failure test if persistence semantics matter, but it should not block the display fix.

## Acceptance Criteria

- A failed workspace switch to Managed Ubuntu WSL no longer leaves the user with only the generic `OpenCode not started` overlay; exactly one modal/details surface appears for the failure.
- Details include pane/workspace/runtime target/acquisition/path context and the exception/root-cause message, with secrets redacted.
- Built-in/managed WSL catalog bootstrap failures preserve root-cause text in pane details/status.
- Deferred catalog runtime failures remain classified as runtime/external startup failures, not generic configuration blocks.
- Tests cover the reported path and any changed diagnostic-shaping path.
- New details surfaces do not expose generated endpoint, auth header/password, assigned port, PID, runner metadata, process handles, or other managed sidecar internals.

## Validation Strategy

Implementation validation, when separately authorized:

- Focused Zellij SampleHost tests for workspace-switch failure and catalog failure classification.
- Focused runtime/provisioner tests for any changed managed WSL diagnostic wording.
- `dotnet build OpenCodeAvalonia.sln -m:1`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- Live Windows/GUI/WSL validation remains `not run` unless explicitly authorized.

## Implementation Handoff

Recommended minimal implementation order:

1. Add/adjust tests for the workspace-switch failure modal/details path, including single-modal behavior, failure state, attempted-target state, and redaction expectations.
2. Implement the smallest SampleHost change to show details from the existing failure record.
3. Add/adjust tests for catalog failure classification/details if in scope after P0 or if the implementation touches catalog bootstrap paths.
4. Implement catalog detail/classification changes.
5. Only then touch runtime/provisioner wording if focused tests show raw WSL marker/timeout text reaches the user-facing details surface and needs shaping.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Live managed WSL root cause | Knowing the exact failure in the user's run | Reproduce after details surface exists, or provide logs/details | Current UI hid the details; planning does not launch GUI/WSL | Source-level fix for details first | User reported missing modal | Blocked for exact root cause | Implement display fix, then capture details manually. |
| Public control failed-start contract | Whether to add richer `OpenCodeControl` error APIs/state | User/product compatibility decision if promoted | Public API changes exceed display-only scope | Keep SampleHost-first and internal/display-only | Not requested | Deferred | Ask only if later implementation cannot solve UX without API change. |
| Live GUI/WSL validation | Proving actual Windows+Ubuntu WSL behavior | Explicit operator authorization and environment | Agents must not launch GUI/WSL by default | Source tests and manual later proof | Not authorized for planning | Not run | Request/perform only after implementation if user authorizes exact run. |
| Failed-switch rollback semantics | Whether failed workspace switch should restore prior workspace/session config | User/product decision if rollback is desired | Current source behavior leaves failed target applied; changing it alters user-visible state semantics | Preserve current semantics and only surface the error | Not requested | Deferred | Ask before implementing rollback. |

## Lifecycle Ledger

- [x] Created this max-confidence implementation plan draft.
- [x] Ran read-only max-confidence review lanes.
- [x] Synthesized review findings and updated plan.
- [x] Froze plan as ready for separate implementation prompt.
- [x] Implemented P0 SampleHost workspace-switch startup failure modal/details surfacing in the child worktree without changing rollback, runtime, WSL provisioning, or public control contracts.
- [x] Added a focused managed WSL workspace-switch startup failure test covering exactly one modal, attempted-target failed state, actionable details, and absence of external endpoint/auth detail fields.
- [x] Validation passed: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~WorkspaceSwitchStartupFailureShowsSingleDetailsModalAndKeepsAttemptedManagedWslTarget"`.
- [x] Validation passed: `dotnet test "tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj" --filter "FullyQualifiedName~WorkspaceSwitch"`.
- [x] Validation passed: `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow"`.
- [x] GUI/WSL app launch validation not run; it remains manual/operator-owned and out of scope for this implementation prompt.
