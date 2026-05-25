# Mapped Drive Global Event Routing Plan

## Status

- Phase: implementation-validated-uncommitted
- Last updated: 2026-05-25
- Current confidence: high for the implemented code route and DebugHost diagnostic sanitizer follow-up; automated runtime/global-event validation passed, while manual mapped-drive UI proof remains not authorized in this turn
- Next action: coordinator review and handoff decision after sanitizer/plan cleanup; no push, merge, rebase, cleanup, or commit was authorized for this implementation turn

## Goal

Fix OpenCodeAvalonia-side event delivery when Windows hosts use a mapped-drive workspace path that aliases the WSL/UNC path used by the sidecar/global event stream. The immediate user-visible failure is an accepted prompt that remains `Working ...` and never shows the provider/model error because `session.error` is emitted upstream but dropped by OpenCodeAvalonia as a directory mismatch before the active session receives it.

## Scope

- Product runtime/global event routing under `src/OpenCodeAvalonia.Runtime`.
- Managed built-in sidecar `/global/event` dispatch and subscriber relevance only.
- Session-scoped events with authoritative `properties.sessionID` for the active session.
- Conservative handling of directory mismatches for mapped-drive/UNC/WSL alias cases.
- Diagnostics that clearly record when a session-scoped event was delivered despite directory mismatch or alias tolerance.
- Focused runtime tests around global event hub dispatch, directory mismatch, and prompt error delivery.
- Current-state/control-contract docs only if behavior or support expectations change.

## Out Of Scope

- No upstream OpenCode changes. The live proof shows upstream emitted `session.error`; OpenCodeAvalonia dropped it.
- No sample-host workaround, Zellij-only behavior, or DebugHost-only special case.
- No provider/model picker changes.
- No broad path canonicalization service for every host feature unless reviewers find it necessary.
- No official-sidecar support, ambient sidecar fallback, dynamic sidecar negotiation, or multi-RID claim.
- No GUI/manual launch by agents unless a later implementation prompt explicitly authorizes that exact launch.

## Authority Inputs

- User report and DebugHost screenshot on 2026-05-25: `OpenAI · GPT-5.5 Pro` prompt `test` remains `Working ...` with no visible error.
- DebugHost live diagnostics from `debug-windows.cmd` against mapped drive workspace `Z:\home\operator\source\repos\OpenCodeAvalonia`:
  - active session `session-id-0773`
  - runtime state `Running`, status `Working`, `LastError = null`
  - prompt POST `session.prompt_async` returned `204`
  - transcript has a user text message and an empty assistant message with no finish reason
  - `session.error` arrived in the global hub but was recorded as `directory-mismatch` / `drop-no-subscriber`
- `OpenCodeGlobalEventHub.ParseEnvelope(...)` unwraps `{ directory, payload }`, extracts `payload.properties.sessionID`, and records `DirectoryMatches(eventDirectory)`.
- `OpenCodeGlobalEventHub.DispatchAsync(...)` filters subscribers by both session id and `SubscriberMatchesDirectory(...)`; when no subscriber matches because the directory differs, it drops the event.
- `OpenCodeRuntimeSession` already handles delivered `session.error` by applying a sanitized terminal prompt failure and queuing transcript/state/error refresh.
- Current repo workflow and product boundary authority: `AGENTS.md`, `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, and `docs/reference/transcript-projection.md`.

## Current Plan

1. Keep the fix inside OpenCodeAvalonia runtime/global-event routing.
2. Prefer delivering session-scoped managed global events by authoritative uppercase `properties.sessionID` when no same-session subscriber matches the event directory, even when directory comparison is mismatched or inconclusive. This intentionally makes session id the primary routing key for session-scoped events inside one managed built-in sidecar process, while diagnostics retain the directory mismatch.
3. Preserve directory filtering for non-session events, catalog invalidation, and diagnostic-only sync where session identity is absent.
4. Do not trust lowercase-only `properties.sessionId` as authoritative unless implementation review proves upstream emits only lowercase for required session events and a safe compatibility rule is needed; the observed failure had uppercase `sessionID`.
5. Add focused tests proving:
   - directory-matched same-session events keep the current directory-first route;
   - same-session `session.error` with mismatched directory is delivered to the active subscriber when no directory-matched same-session subscriber exists, and reaches runtime prompt-error recovery;
   - different-session events remain blocked;
   - directory-scoped non-session events still do not leak across workspaces;
   - diagnostics identify the directory mismatch / session-id-delivered path instead of making it look like an ordinary drop or ordinary directory match.
6. Update current tests that lock in same-session wrong-directory drops for session-scoped events; retain or add tests for different-session and non-session isolation.
7. Re-run the prompt-error tests plus relevant global-event/shared-sidecar risk tests in implementation.

## Defaults And Decisions Made

- Default fix location: `src/OpenCodeAvalonia.Runtime`, not upstream and not samples.
- Default product stance: uppercase `properties.sessionID` is the strongest routing key for session-scoped events in the managed global event stream; directory remains the strongest routing key for directory-scoped and catalog events.
- Default routing algorithm: try current session-id plus directory filtering first; if that yields no same-session subscriber and the event has authoritative uppercase `sessionID`, deliver only the matching session-id subscriber group through a clearly diagnosed tolerated-mismatch route.
- Default safety posture: fail closed for events without authoritative session id; never broadcast mismatched directory events to all sessions; keep lowercase-only `properties.sessionId` diagnostic-only for now.
- Default diagnostics posture: preserve mismatch evidence and add a clear delivery classification rather than hiding the alias problem or recording the delivered event as directory-matched.
- Default validation posture: automated tests first; manual DebugHost repro is useful evidence but implementation completion should not rely only on screenshots.
- Default path-alias posture: do not build a broad mapped-drive/UNC/WSL canonicalization service for this bug. Existing product runtime path normalization is syntactic only, and a robust alias service would be broader and platform-coupled.

## Synthesized Review Findings

Read-only xhigh/max-confidence review lanes used:

| Lane | Task/session id | Lens | Outcome |
| --- | --- | --- | --- |
| Routing safety | `session-id-0768` | Cross-workspace/session isolation and routing safety | Supported runtime-side fix; warned to explicitly document that same-session directory mismatch delivery is deliberate and to update docs/tests that currently say non-matching directories are ignored. |
| Implementation feasibility | `session-id-0767` | Minimal code path and hidden coupling | Supported changing `OpenCodeGlobalEventHub.DispatchAsync` to route authoritative session-scoped events by session id when directory filtering finds no subscriber; no implementation blocker found. |
| Diagnostics evidence | `session-id-0766` | Observability and trace quality | Emphasized diagnostics as acceptance criteria: update hub diagnostics, runtime relevance, and DebugHost sanitizer allowlists for new diagnostic labels. Suggested alias-gated delivery as most conservative, but noted this needs a concrete alias signal. |
| Validation strategy | `session-id-0765` | Test/risk proof | Identified specific shared-sidecar tests that currently lock in wrong-directory drops and recommended fast tests plus `Risk=RuntimeSidecar`; `Risk=RuntimePolling` only if polling/settling code is touched. |
| Path alias alternatives | `session-id-0764` | Mapped drive/UNC/WSL path identity | Recommended session-id fallback over platform path canonicalization; noted `WNetGetConnection` exists in SidecarEnsure tooling only, not product runtime. |

Synthesis:

- The highest-confidence implementation path is **directory-first, session-id fallback** for session-scoped managed global events.
- The plan intentionally supersedes the old invariant that same-session events with non-matching directories are always ignored. The new invariant is narrower and safer for the observed bug: authoritative same-session events may deliver despite directory mismatch; different-session events and non-session directory-scoped events remain isolated.
- Alias-gated delivery is attractive in principle but not the default because the product runtime does not currently have a reliable cross-platform alias signal for `Z:\...` ↔ UNC ↔ WSL paths. Adding one would broaden scope and still not protect against all upstream path representations.
- Diagnostics must change with behavior; otherwise the fix could work while trace windows still report `directory-mismatch` or hide delivered events from the active session's trace.
- Docs updates are required during implementation because `docs/reference/control-contract.md`, `docs/reference/desktop-parity-seams.md`, `docs/architecture/current-state.md`, and likely `docs/decisions/2026-05-03-shared-app-process-sidecar-topology.md` currently describe directory-plus-session routing with non-matching directories ignored.

## Human Decisions

None. The user has already confirmed the intended direction: receive the event properly on OpenCodeAvalonia's side and do not change upstream. The parent synthesis chooses the conservative implementation default as directory-first, authoritative-session-id fallback rather than broad path alias canonicalization.

## Gaps, Concerns, And Blockers

- Resolved in the uncommitted implementation: docs and runtime tests were updated to supersede the old same-session wrong-directory drop invariant with directory-first authoritative `properties.sessionID` fallback while preserving different-session and non-session isolation.
- Resolved in this follow-up: the DebugHost diagnostic-window sanitizer allowlists `delivered-session-id-directory-mismatch` as a trace `Status`, not only as an `Action`, and the DebugHost diagnostics test fixture proves the status is not redacted.
- Resolved in the uncommitted implementation: focused shared-sidecar/global-event tests were updated for same-session directory-mismatch fallback, runtime prompt-error recovery, different-session isolation, and directory-scoped non-session isolation.
- Superseded: `No implementation is authorized in this planning turn` was true for the initial planning pass only. The later implementation prompt authorized changes in this existing task worktree while still forbidding commit, push, merge, cleanup, and GUI/app launch.
- Remaining manual blocker: mapped-drive DebugHost UI/provider proof for the fixed route was not authorized and has not been run; automated tests are the implementation proof route for this turn.

## Acceptance Criteria

- A `session.error` event for the active `properties.sessionID` is delivered to the owning runtime session even when the envelope directory uses an equivalent but non-string-equal workspace representation.
- The existing prompt-result error recovery runs: sanitized `LastError`, `OpenCodeSessionChangeKind.Error`, transcript-visible terminal prompt error row, prompt handoff cleanup, and Ready/unblocked state when no other busy condition remains.
- Cross-workspace/session isolation is preserved: events for other session ids are not delivered, and directory-scoped non-session events are not leaked.
- Diagnostics make the tolerated mismatch visible enough for future debugging, including hub dispatch diagnostics, runtime relevance/trace-window diagnostics, and DebugHost sanitized exports where applicable.
- No upstream sidecar source or Zellij/DebugHost workaround is required.

## Validation Strategy

- Planning/docs validation for this plan:
  - `git diff --check`
  - Markdown conflict-marker scan under `AGENTS.md README.md docs plans samples`
- Implementation validation includes:
  - focused shared-sidecar/global-event tests in `OpenCodeRuntimeSessionSharedSidecarTests`, updating old same-session wrong-directory expectations and preserving different-session/non-session isolation
  - focused prompt-error recovery test proving managed `/global/event` `session.error` with mismatched directory reaches runtime recovery
  - existing prompt-error recovery tests, including `AcceptedPromptSessionErrorAddsSanitizedTerminalErrorAndUnblocksSubmission`
  - `dotnet build OpenCodeAvalonia.sln`
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
  - `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"` for live sidecar route/event confidence when prerequisites are available
  - `Risk=RuntimePolling` only if implementation touches reconnect, fallback polling, or active-run settling code
  - focused DebugHost diagnostic-window sanitizer test proving tolerated-mismatch trace status is not redacted
  - optional/manual DebugHost repro using mapped drive workspace if operator authorizes UI launch or provides evidence

## Implementation Validation Results

- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~GlobalEventFanoutUsesAuthoritativeSessionIdFallbackForSameSessionDirectoryMismatch|FullyQualifiedName~ManagedSessionErrorWithAuthoritativeSessionIdAndDirectoryMismatchUnblocksPrompt|FullyQualifiedName~CrossWorkspaceManagedSessionsShareOneGlobalStreamAndKeepDifferentSessionEventsIsolated|FullyQualifiedName~CrossWorkspaceManagedApprovalsStaySessionScoped|FullyQualifiedName~CrossWorkspaceManagedQuestionsStaySessionScoped|FullyQualifiedName~GlobalSessionEventsInvalidateWorkspaceCatalogWithoutReplayCursorClaim|FullyQualifiedName~AcceptedPromptSessionErrorAddsSanitizedTerminalErrorAndUnblocksSubmission"` - passed, 7 tests.
- `dotnet build OpenCodeAvalonia.sln` - failed on first attempt with Avalonia `obj/Debug/net10.0/OpenCodeAvalonia.Controls.dll` file lock during parallel build; no code failure identified.
- `dotnet build OpenCodeAvalonia.sln -m:1` - passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` - passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"` - failed first because `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` was unset.
- `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT="/home/operator/source/repos/worktrees/OpenCodeAvalonia-mapped-drive-event-routing-plan/samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native" dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"` - passed, 17 runtime tests; non-runtime projects reported no matching tests.
- `git diff --check` - passed.
- Markdown/code conflict-marker scan for `^(<<<<<<<|=======|>>>>>>>)` - passed.
- `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "FullyQualifiedName~DiagnosticWindowEndpointsReturnRetainedWindowsWithoutLiveSnapshotCapture"` - passed, 1 DebugHost diagnostics sanitizer test.
- `git diff --check` - passed after DebugHost sanitizer and plan cleanup follow-up.
- Conflict-marker scan for touched follow-up files (`plans/2026-05-25-mapped-drive-event-routing-plan.md`, `samples/OpenCodeAvalonia.DebugHost/DebugHostDiagnostics.cs`, `tests/OpenCodeAvalonia.DebugHost.Tests/DebugHostTests.cs`) - passed.

## Implementation Handoff

- Inspect first:
  - `src/OpenCodeAvalonia.Runtime/OpenCodeGlobalEventHub.cs`
  - `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
  - `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.Diagnostics.cs`
  - `src/OpenCodeAvalonia.Runtime/OpenCodeSharedSidecarLeaseManager.cs`
  - `tests/OpenCodeAvalonia.Runtime.Tests/*GlobalEvent*` and shared-sidecar/runtime session tests
  - `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`
  - `samples/OpenCodeAvalonia.DebugHost/DebugHostDiagnostics.cs` if new diagnostic labels must be allowlisted
  - `docs/reference/control-contract.md`, `docs/reference/desktop-parity-seams.md`, `docs/architecture/current-state.md`, and `docs/decisions/2026-05-03-shared-app-process-sidecar-topology.md` for routing truth updates
- Preserve the current prompt-error recovery code unless tests prove a second runtime gap.
- Avoid broad public API changes.
- Avoid sample-only display changes; DebugHost/Zellij should benefit through reusable runtime/control behavior.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Live mapped-drive DebugHost evidence | Available | User launched `debug-windows.cmd`; diagnostics confirmed `session.error` dropped as directory mismatch. |
| Manual UI validation for the eventual fix | Not authorized for this implementation turn | User explicitly did not authorize GUI/sample host launches; automated runtime tests are the implementation proof route for this turn. |
| Upstream change | Not needed | User confirmed OpenCodeAvalonia should receive upstream's already-emitted event properly. |
| Implementation authorization | Available | User authorized implementation in the existing task worktree without push, merge, rebase, cleanup, or commit. |

## Flat Done Ledger

- [x] Recorded live DebugHost evidence from mapped-drive repro.
- [x] Confirmed upstream emitted `session.error` and OpenCodeAvalonia dropped it as directory mismatch.
- [x] Created initial plan artifact.
- [x] Ran max-confidence read-only review lanes.
- [x] Synthesized review findings into this plan.
- [x] Ran docs-only validation (`git diff --check`; Markdown conflict-marker scan).
- [x] Committed planning artifact to task branch (`0d01984`).
- [x] Implemented directory-first authoritative `properties.sessionID` fallback for managed global-event dispatch.
- [x] Updated runtime/global-hub diagnostics to expose `delivered-session-id-directory-mismatch` and `session-id-directory-mismatch-tolerated` instead of ordinary delivered/directory-matched state.
- [x] Updated focused runtime tests for same-session mismatched-directory prompt error recovery, diagnostics, and cross-session/directory-scoped isolation.
- [x] Updated current docs for managed global-event routing truth.
- [x] Ran focused runtime, solution build, fast-suite, RuntimeSidecar risk, whitespace, and conflict-marker validation.
- [x] Fixed DebugHost diagnostic-window status sanitizer allowlist for `delivered-session-id-directory-mismatch`.
- [x] Added DebugHost diagnostics sanitizer test coverage proving tolerated-mismatch trace status is not redacted.
- [x] Reconciled stale implementation-time gaps and blockers in this plan while keeping manual UI/provider proof not run.
- [x] Ran focused DebugHost sanitizer test plus follow-up diff/conflict-marker validation.
- [x] Handoff lane verified expected file scope, no unresolved conflicts, and commit readiness for local task-branch handoff.
