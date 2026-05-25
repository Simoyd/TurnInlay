# Zellij SampleHost Persistence And Recovery Investigation

Date: 2026-05-25
Status: Conservative P0 implementation review fixes completed in the assigned implementation lane; validation passed; no handoff commit/stage/push by request.
Branch: `ai/persistence-recovery-investigation`
Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-persistence-recovery`

## User Outcome

Investigate whether the Zellij SampleHost loses too much state when the app, sidecar, or active work crashes, plan professional recovery behavior, and implement the conservative P0 sample-local persistence/recovery slice plus review/validation fixes without corrupting or excessively rewriting the shell-state file.

## Scope

- Inspect current SampleHost shell-state persistence timing, file format, quarantine/reset behavior, and close-time save semantics.
- Inspect runtime/session/autosave/session-runner behavior relevant to host crash, sidecar crash, mid-execution shutdown, and exact-session recovery.
- Identify crash windows, corruption risks, data-loss risks, and recovery options.
- Recommend and implement a conservative P0 plan that keeps persistence sample-local unless a real reusable runtime/control gap is found.
- Fix review/validation findings around lock ordering, visible lock warnings, locked reset/corrupt startup coverage, deterministic waits, and focused headless UI-thread stability.

## Investigation Lanes

| Lane | Scope | Agent/task id | Status | Key output |
| --- | --- | --- | --- | --- |
| L1 | SampleHost shell-state persistence implementation and file-safety hazards | `session-id-0763` | Complete | Shell state is saved only on close/test helper; store uses same-directory temp + replace/move but no explicit flush/write-through, no dirty/debounce path, no lock, no temp retention cleanup. |
| L2 | Runtime/session/autosave behavior and exact-session recovery after host or sidecar interruption | `session-id-0762` | Complete | Exact `ExistingSessionId` recovery is the correct primary path; Zellij disables latest-autosave restore and does not set control storage/persistence, so crash recovery depends on saved pane/session bindings. |
| L3 | Sidecar/process failure modes, lifecycle shutdown, and mid-execution close/kill behavior | `session-id-0761` | Complete | Post-start sidecar death is not proactively promoted to active-session failure/restart; graceful SampleHost close saves before shutdown, but hard kill loses unsaved shell changes. |
| L4 | Failure-scenario matrix and professional product plan synthesis | `session-id-0760` | Complete | Recommended debounced save-as-you-work plus forced identity saves, exact-session-first recovery, fail-closed sidecar crash handling, and later policy decisions for retention/auto-restart. |

## Max-Confidence Review Lanes

| Lane | Scope | Agent/task id | Status | Material finding |
| --- | --- | --- | --- | --- |
| MC1 | SampleHost autosave scheduler feasibility and mutation-hook completeness | `session-id-0759` | Complete | P0 scheduler is feasible, but state capture must run on the UI thread; existing events do not fully cover run-target-only changes; active-session-id clearing must not fall back to stale restored ids. |
| MC2 | File-system safety, atomicity, locking, temp/quarantine/retention | `session-id-0758` | Complete | Lock failure must gate all shell-state writes, not only autosave; destructive removals need explicit durability semantics; power-loss claims need directory-durability scoping. |
| MC3 | Runtime sidecar liveness and exact attach/autosave boundary | `session-id-0757` | Complete | Sidecar death handling should be fail-closed first; global-hub terminal failure needs an explicit notification path because subscriber completion alone is insufficient. |
| MC4 | UX/recovery policy and human-decision pressure | `session-id-0756` | Complete | P0 can default to blocking busy close, blocking concurrent writers, stale metadata only for pending approval/question, no backup deletion, and no sidecar auto-restart. |
| MC5 | Validation strategy and proof boundaries | `session-id-0755` | Complete | Add deterministic scheduler/fault-injection seams; headless no-close tests prove autosave/reload only, not real process kill or power loss; runtime fake tests do not replace live sidecar proof. |
| MC6 | Product/sample boundary and sequencing | `session-id-0754` | Complete | Keep P0 sample-local, runtime liveness under `src` only if implemented, and run-target changed events/public API as optional promoted scope rather than P0 default. |

## Flat Done Ledger

- [x] Classified the task as investigation/planning only with a durable docs artifact, not implementation.
- [x] Created an exclusive WSL task worktree from `origin/dev` for the investigation ledger.
- [x] Dispatched multiple read-only xhigh investigation lanes.
- [x] Inspected current SampleHost persistence/runtime code directly in the coordinator lane.
- [x] Synthesized failure scenarios, recommended changes, validation plan, and open decisions.
- [x] Updated `plans/README.md` routing for this investigation record.
- [x] Ran docs-only validation for the investigation docs.
- [x] Prepared the investigation docs handoff for local task-branch commit with no product implementation changes.
- [x] Ran six additional read-only max-confidence review lanes.
- [x] Synthesized max-confidence findings into P0 defaults, deferred decisions, proof boundaries, and implementation handoff refinements.
- [x] Implemented a sample-local shell-state dirty scheduler with debounced/background saves, immediate identity saves, fingerprint deduplication, and close flush preservation under `samples/OpenCodeAvalonia.ZellijSampleHost`.
- [x] Hardened the SampleHost shell-state store with exclusive lock acquisition, write-through temp-file writes, stale SampleHost-owned temp cleanup, reserved lock/temp backup behavior, and narrow fault-injection seams for tests.
- [x] Implemented exact-session identity protection for active-session non-null to null clearing without expanding the reusable control API.
- [x] Implemented conservative close behavior for save failure, busy panes, and shutdown failure using sample-local behavior only.
- [x] Added focused Zellij SampleHost tests for no-close autosave, exact session persistence/clearing, background failure retry, lock suppression, stale temp cleanup, atomic temp failure preservation, and conservative close behavior.
- [x] Ran focused SampleHost validation: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "Speed!=Slow" -m:1` passed with 127 tests.
- [x] Fixed review findings for lock-gated reset/quarantine/temp cleanup/save ordering and visible lock warning preservation.
- [x] Added focused locked reset/corrupt startup no-mutation tests and replaced changed close-test timing sleeps with deterministic waits.
- [x] Re-ran required validation after review fixes: `git diff --check`, focused SampleHost fast tests with `-m:1`, and full fast suite all passed.

## Manual Blocker And Bypass Ledger

| Item | Status | Impact | Resolution |
| --- | --- | --- | --- |
| Manual crash/Windows UI smoke | Not run for investigation | Real crash behavior still needs later operator validation because agents must not launch GUI SampleHost by default. | Record as required validation for implementation follow-up, not as proof in this plan. |
| Live sidecar crash proof | Not run for investigation | Current plan can reason from code, tests, and docs only. | Recommend explicit later current-RID sidecar validation scenarios. |
| Product decisions about retention/destructive recovery | Not needed for conservative P0; needed only to exceed defaults | Some recovery policies affect retention, orphan placement, automatic sidecar restart, and destructive close behavior. | Default P0 blocks busy close, blocks concurrent writers, keeps backups, cleans only stale temp files, and uses fail-closed sidecar faulting. Surface decisions only if the user wants to deviate. |
| Manual crash/Windows UI smoke after implementation | Not run by implementation lane | Real process-kill/window behavior still needs operator validation; the lane proved autosave/reload through headless tests only. | Remains a later manual validation item; no GUI launch was authorized. |
| Full fast suite | Passed after review fixes | Broader product fast-test coverage is proven for this slice. | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed. |
| Review-fix validation | Passed | Lock-order and headless-stability fixes have focused validation. | `git diff --check` and `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "Speed!=Slow" -m:1` passed. |

## Current Observations

### SampleHost shell state

- Default no-argument SampleHost runs use a default state file under local app data: `OpenCodeAvalonia/ZellijSampleHost/shell-state.json` (`ZellijSampleHostSettings.cs:22-29`, `ZellijSampleHostSettings.cs:117-127`).
- The persisted schema currently stores active tab, optional primary workspace id, workspace header placement, next workspace ordinal, workspace tabs, selected layout, selected stacked pane ids, workspace defaults, pane ids/titles/workspace overrides, exact `ExistingSessionId`, pane preferred model, and exact-session run target (`ZellijSampleShellState.cs:5-58`, `MainWindow.cs:3240-3271`).
- Production saving happens on `Window.Closing` only. `MainWindow.OnClosing` cancels the close, saves configured shell state, then shuts down panes (`MainWindow.cs:691-727`). The actual save call is `TrySaveConfiguredShellStateAsync` -> `SaveShellState` -> `ZellijSampleShellStateStore.Save` (`MainWindow.cs:3343-3367`).
- There is a test helper `SaveShellStateForTesting`, but no production dirty flag, debounce timer, write coalescing, save-status state, or mutation-triggered autosave path (`MainWindow.cs:168-176`).
- Close-time save failure is already fail-closed: a modal is shown, the previous state is preserved, and the window remains open (`MainWindow.cs:3343-3360`; covered by `ZellijSampleHostTests.cs:556-592`).
- Current writes are reasonably atomic for normal crashes: the store writes a same-directory temp file, then `File.Replace` for existing targets or `File.Move` for first write, with best-effort temp cleanup (`ZellijSampleShellStateStore.cs:75-101`). It does not explicitly use write-through, `Flush(flushToDisk: true)`, directory flush, a save lock, or multi-instance coordination.
- Invalid/corrupt shell state is quarantined/reset instead of overwritten (`ZellijSampleShellStateStore.cs:15-73`, `ZellijSampleShellStateStore.cs:383-487`). Default-path quarantine/reset moves every non-reserved entry under the state root, not only `shell-state.json` (`ZellijSampleShellStateStore.cs:418-448`).
- Frequent shell mutations exist today without save hooks: active workspace selection (`MainWindow.cs:201-214`), layout changes (`MainWindow.cs:229-283`), pane/workspace add/remove/rename/path changes (`MainWindow.cs:314-427`, `MainWindow.cs:430-549`), header placement (`MainWindow.cs:608-613`), stacked pane selection (`MainWindow.cs:1286-1290`, `MainWindow.cs:1332-1358`), workspace default model changes (`MainWindow.cs:2494-2522`), pane workspace switches (`MainWindow.cs:2166-2252`), pane reset/session clearing (`MainWindow.cs:1847-1869`), and session/run-target capture (`MainWindow.cs:3240-3289`).

### Runtime/session recovery

- Runtime startup gives exact session attach priority. If `OpenCodeRuntimeConfiguration.ExistingSessionId` is present, runtime attaches that upstream session, starts events, refreshes transcript, and returns before latest-autosave restore (`OpenCodeRuntimeSession.cs:349-401`).
- Zellij SampleHost intentionally configures recovered panes with `ExistingSessionId = pane.RestoredSessionId` and `RestoreLatestAutosaveOnStart = false` (`MainWindow.cs:1557-1570`). This prevents a fresh/recovered pane from accidentally importing the latest autosave from another pane in the same workspace.
- `OpenCodeControl` defaults persistence to disabled during black-box startup unless the host sets `StorageRoot` and `PersistenceOptions` (`OpenCodeControl.axaml.cs:520-558`; `OpenCodeContracts.cs:31-40`). The Zellij SampleHost does not currently set those properties for its controls.
- Runtime autosave exists, but it captures stable boundaries only when persistence is enabled and a storage root exists. It writes stable snapshots with write-through temp files and trims retention (`OpenCodeRuntimeSession.Snapshots.cs:547-585`, `OpenCodeRuntimeSession.Snapshots.cs:1156-1379`).
- Exact reattach can classify an idle unfinished latest user turn as interrupted and unblock the session by adding a neutral `Previous run did not finish.` terminal row (`OpenCodeRuntimeSession.cs:394-400`, `OpenCodeRuntimeSession.cs:5949-6002`).
- An individual upstream session does not have a first-class durable `crashed` state in OpenCodeAvalonia. Locally, a session can be `Faulted` or `Disposed`, or an exact reattach can observe an unfinished latest user turn as interrupted (`OpenCodeContracts.cs:79-90`).

### Sidecar/process failure

- Built-in runtime sessions acquire a shared sidecar process lease keyed by compatible launch options; new acquires reuse an existing process only if startup succeeded and `process.IsRunning` is true (`OpenCodeSharedSidecarLeaseManager.cs:120-177`, `OpenCodeSharedSidecarLeaseManager.cs:327-337`).
- If the sidecar exits before startup readiness, startup fails and the process is killed on cancellation/failure (`OpenCodeServerProcess.cs:189-281`). After readiness, the `Exited` handler no longer reports a terminal failure to existing sessions (`OpenCodeServerProcess.cs:231-245`).
- Last lease release disposes the shared process and kills the process tree (`OpenCodeSharedSidecarLeaseManager.cs:198-251`, `OpenCodeServerProcess.cs:538-552`). This means pane/control shutdown is not merely a UI detach when the pane owns the last built-in lease.
- Built-in active sessions use the manager-owned global event hub. The hub reconnects after normal post-start disconnects, but an authorization failure fails closed by ending the loop without currently propagating a terminal session failure to all subscribers (`OpenCodeGlobalEventHub.cs:150-194`, `OpenCodeRuntimeSession.cs:2202-2331`). Direct/per-session SSE has a clearer disconnect repair path that queues refresh and polling (`OpenCodeRuntimeSession.cs:2568-2607`).
- SampleHost close saves state before pane shutdown (`MainWindow.cs:706-717`). Shutdown failures are recorded in status text, but the window still proceeds to close (`MainWindow.cs:719-727`). Individual pane close keeps the pane visible on shutdown failure (`ZellijSampleHostTests.cs:3332-3359`), so the whole-window path is currently less conservative than pane close.

## Risk Summary

| Risk | Current severity | Why it matters |
| --- | --- | --- |
| Host/process crash before graceful close | High | All shell changes since previous close are lost, including newly created pane/session bindings. This is the main user concern. |
| Crash after session creation but before close save | High | Upstream session may exist, but SampleHost may not know the session id after restart, creating a practical orphan. |
| File corruption from normal save crash | Low/Medium | Same-directory temp + replace protects most process-crash cases, but power-loss durability is not hardened. |
| Excessive file churn after autosave is added | Medium | Without dirty fingerprinting/debounce, layout rendering and stack-selection repair could rewrite repeatedly. |
| Multi-instance same state path | Medium | No lock or generation check exists; last close/save wins. |
| Sidecar crash after startup | Medium/High | Existing sessions can stall/fault only after later route failures; no proactive dead-process signal or automatic reattach policy exists. |
| Mid-execution pane/window close | Medium | Disposal does not necessarily abort work before release; if last lease, sidecar process kill is destructive. Policy is not explicit enough. |
| Pending approval/question crash recovery | Medium | Live runtime can rediscover if exact session remains available; shell state does not preserve even a stale visible marker. Actions must never be trusted without live revalidation. |
| Stale restored-session fallback after `/new` | High | Current export uses `ActiveSessionId ?? RestoredSessionId`, so a control-level active-session clear can accidentally re-save an obsolete restored binding unless the sample detects and clears it. |
| Run-target-only changes | Medium | Existing control events do not reliably notify model/variant/agent-only changes; P0 should treat immediate run-target persistence as best-effort unless a new reusable control signal is promoted. |

## Failure Scenario Matrix

| Scenario | Current expected outcome | Professional target outcome |
| --- | --- | --- |
| Graceful close | Shell state saved once, then panes shut down. Save failure keeps window open; shutdown failure records status and closes. | Keep final flush and save-failure block. Also save continuously during the run. Whole-window shutdown failure should either keep the window open or require an explicit destructive close choice. |
| Process kill/SIGKILL | No close event; state reverts to last successful close/save. | Debounced save-as-you-work bounds routine state loss to the debounce window; critical identity changes are forced immediately. |
| OS/power loss | Same as process kill, plus latest in-flight write may not be durable despite temp/replace. | Durable temp-file write with write-through/flush, atomic replace/move, best-effort directory flush where practical, temp cleanup, and old-state preservation. |
| Partial temp/current file | Invalid current file is quarantined; temp files are ignored except that default-root quarantine may move them later. | Ignore and clean own stale temp files during normal startup; quarantine current file only when it is the authoritative target and invalid. |
| Corrupt JSON | Existing behavior quarantines/reset-starts fresh with notice. | Keep fail-closed quarantine. Add retention and optional operator restore path later if wanted. |
| Fresh pane added then host crashes before close | New pane and its future session binding can be lost. | Persist new pane immediately as unbound, then force-save again when first `ActiveSessionId` is visible. |
| Pane starts then host crashes mid-prompt | Recovery works only if pane/session id was already persisted. | Force-save after first session id, prompt submission/recorded-user transition, and run-target discovery; exact reattach marks unfinished idle turn as interrupted rather than fabricating output. |
| Recovered exact session fails to attach | Startup fails/marks pane failed; restored id is not intentionally cleared unless reset/switch occurs. | Preserve restored id and expose retry/new-session choices. Do not silently clear or overwrite the binding. |
| Sidecar crashes after startup | Existing sessions remain bound to dead endpoint/hub until later failures; new acquires can start a new process. | Minimum: runtime detects process/hub terminal failure and marks active sessions `Faulted` with clear `LastError`; user/host explicitly restarts. Optional later: proven auto-restart/rebind. |
| SSE/global event disconnect | Global hub retries normal disconnects; no replay cursor is claimed. | Keep no-replay claim; use refresh/polling repair and visible degraded/reconnecting status. Do not promise event-loss-free replay. |
| Pending approvals/questions across crash | Live pending state may be rediscovered only if exact attach to a still-valid session succeeds. | Persist only a stale informational marker if useful; re-enable actions only after live revalidation returns the exact pending request. |
| Hidden/nonvisible panes | Saved on close and shut down on close; hidden error/approval/completion visibility is limited. | Save hidden panes equally and consider badges/summary notifications for hidden waiting/error/completed states. |
| Workspace/model/default changes | Persisted only on close. Restored exact session run targets are preserved over later workspace-default changes. | Debounced save for all workspace/model/default changes; stale catalog/model handling should be visible and fail closed. |
| Multiple SampleHost instances | Last writer wins. | Acquire an exclusive state-path lock and suppress every shell-state write path for a second writer rather than silently racing. |
| Retention/quarantine | Quarantine/reset directories can accumulate. Runtime autosave retention exists but SampleHost does not enable it. | Define retention for shell-state temp files, reset/corruption backups, optional runtime autosaves, and future archived panes before cleanup implementation. |

## Recommended Changes

### P0: sample-local save-as-you-work without file spam

1. Add a small sample-local persistence scheduler owned by `MainWindow` or a narrow helper under `samples/OpenCodeAvalonia.ZellijSampleHost`.
   - `MarkShellStateDirty(reason, urgency)` for persisted shell mutations.
   - Debounced normal saves for UI/layout/workspace churn, with a bounded maximum staleness target.
   - Forced immediate saves for critical identity events: pane/workspace creation, successful first `ActiveSessionId`, active-session-id transition from non-null to null, exact restored id preservation, reset/session clearing, pane workspace switch, prompt submission/recorded-user transition, and best-effort current run-target discovery.
   - For pane/workspace removal, force-save only after the operation succeeds and the sample has either preserved a prior-good state or intentionally accepted that the removal is durable. Do not save a partially failed removal as final state.
   - Capture `ExportShellState()` on the UI thread because it reads Avalonia/control state and mutable UI collections; file I/O may run later against the immutable captured state.
   - Fingerprint/deduplicate exported state before writing so render-only loops and repeated state repair do not spam the file. Exclude volatile save metadata such as `lastSavedUtc` from the fingerprint.
   - Update the saved fingerprint only after a successful write; autosave failure must leave the dirty state pending for retry/close flush.
   - Serialize all writes through one gate; close-time save flushes or supersedes pending autosave and still blocks close on save failure.
2. Wire dirty marks at actual mutation points, not inside generic render paths unless the render path materially repairs persisted state.
   - Direct state changes: `SelectTab`, `SelectLayout`, `CycleLayout`, add/remove/rename/path/default-model workspace flows, add/close/reset/switch pane flows, header placement, selected stacked pane changes, and restored/session metadata changes.
   - Startup/repair mutations: constructor-restored layout/default repair, model-catalog default repair, `RenderActiveTab()` selected-layout sync, and stack-selection fallback/pruning when they materially change persisted state.
   - Control events: use `PromptSubmitted`, `RecordedUserMessageStateChanged`, `SessionStateChanged`, `ApprovalRequested`, and `ErrorRaised` as hooks to force-save session id, stale lifecycle markers, and error/waiting indicators after the control publishes them.
   - Treat current run-target changes as best-effort in P0. Existing public control events do not fully cover model/variant/agent-only capability changes; a new reusable `CurrentRunTargetChanged`-style event would be a separate promoted control contract decision.
3. Keep exact-session-first recovery.
   - Do not enable `RestoreLatestAutosaveOnStart` broadly in Zellij panes; latest-autosave is workspace-level and can choose the wrong pane in multi-pane workspaces.
   - Persist new pane bindings promptly enough that exact attach is the normal recovery path.
   - When a pane's control had a known active session and then reports no active session, clear the sample-owned `RestoredSessionId` and `SessionRunTarget` before saving so `/new` or equivalent active-session clearing does not resurrect a stale exact session.
4. Autosave failure UX should be non-modal during background saves: coalesce one visible warning/status, keep dirty state, retry/back off, and reserve the existing modal/keep-window-open behavior for final close flush failures.

### P0/P1: harden the shell-state file store

1. Upgrade `ZellijSampleShellStateStore.Save` to write with `FileStream` using exclusive create, write-through where supported, UTF-8 bytes, `FlushAsync`, and `Flush(flushToDisk: true)` before atomic replace/move.
2. Keep same-directory temp files and atomic replace/move; preserve the previous target on any save failure.
3. Add startup cleanup for stale temp files matching the SampleHost-owned pattern after a valid load/fresh start. Cleanup should run only under the state-path lock and should be age-gated so a second live instance's in-flight temp is not deleted.
4. Add an in-process save gate and an exclusive lock file for the configured shell-state path to avoid multi-instance clobbering. If the lock cannot be acquired, default to fail-closed: suppress every shell-state write path for that instance, including close-time save, and warn the operator rather than silently racing.
   - Reserve the lock file and SampleHost-owned temp patterns from default-root quarantine/reset moves, or narrow default-root backup movement so new lock/temp artifacts are not treated as user state.
5. Add save metadata to state or adjacent sidecar metadata only if useful for UX/tests: generation, last saved UTC, and last save error. Avoid large append logs; the target remains one compact canonical state file.
6. Power-loss durability remains platform-scoped even after write-through file flush. If directory-entry flushing is not implemented/proven on a target OS/filesystem, avoid claiming stronger than best-effort power-loss recovery.

### P1: recovery UX and session identity safety

1. Preserve `RestoredSessionId` on exact attach failure and show clear pane-local actions: retry exact session, start a new session, or reset pane.
2. Persist minimal pane lifecycle status only if it improves recovery UX: last known state (`ready`, `running`, `waiting-for-approval`, `faulted`) and last status/error text. Treat it as stale display only until live runtime revalidates it.
3. For pending approvals/questions, persist at most stale metadata for display: kind, session id, request id, timestamp, and disabled/stale marker. Do not persist actionable approval/question payload text unless explicitly promoted; never allow approval/reply from persisted state without live route confirmation for the same active session/request id.
4. Add hidden pane/workspace badges for recovered or live waiting/error/completed states as P1 recovery UX, using live control events where possible. Keep it informational until live runtime state is confirmed.

### P1/P2: runtime sidecar failure professionalism

1. Add reusable runtime-side liveness reporting for built-in sidecars: post-start process exit, terminal global-hub authorization failure, or unrecoverable hub termination should notify active sessions and transition them to `Faulted` with a sanitized `LastError`.
   - Do not rely only on `OpenCodeGlobalEventSubscription.Completion`; current hub terminal failures can end the hub loop without completing subscribers.
   - Add an explicit lease/hub terminal notification mechanism for active managed sessions before claiming proactive sidecar-failure handling.
2. Treat automatic sidecar restart/reattach as an explicit later product decision, not a SampleHost workaround. Minimum professional behavior is fail-closed with clear retry/restart affordance; automatic recovery must prove every active exact session can safely reattach and reconcile missed state.
3. Revisit busy close policy. Conservative P0 default: block pane/window close while a pane is `Running`, `WaitingForTool`, `WaitingForApproval`, `Cancelling`, or otherwise operation-in-progress. Attempt-cancel-then-close or force-close are separate destructive UX choices.
4. Make whole-window shutdown failure at least as conservative as pane close: keep the window open on shutdown failure unless the user explicitly chooses force close after state is already saved.

### P2: optional runtime autosave fallback

Runtime autosave should not be the first fix for this concern. It is useful for stable transcript snapshots, but Zellij's multi-pane workspace model makes "latest autosave" ambiguous. Consider it only after P0 exact-session saves are in place, and only with a pane-specific design that cannot restore another pane's snapshot.

## Human Decisions

None are required for conservative P0 if the defaults below are accepted:

- Sidecar crash handling defaults to fail-closed session faulting with retry/restart affordances; automatic restart/reattach is not in P0.
- Busy close defaults to blocking while work is running, waiting on tool/approval/question, cancelling, or operation-in-progress; force-close/cancel-first UX is not in P0.
- Concurrent SampleHost instances default to blocking/suppressing writes for the second writer through an exclusive state-path lock; last-writer-wins is not accepted.
- Retention defaults to cleaning only stale temp files; `corruption/`, `reset/`, future archives, and autosave histories are not deleted in P0.
- Pending approval/question recovery defaults to stale metadata only, without persisting prompt/pattern payload text or enabling actions before live revalidation.
- Missing restored model/run-target metadata defaults to keeping exact-session run target visibly stale and blocking future fresh-pane startup until a catalog-backed default is selected; silent fallback is not accepted.

Human decisions are needed only if implementation scope intentionally deviates from these defaults, promotes automatic sidecar restart/reattach, adds destructive force-close/force-remove UX, deletes recovery backups, permits concurrent writers, persists pending approval/question payload text, or adds a new public control event for exact current-run-target changes.

## Recommended Implementation Order

1. P0 SampleHost scheduler + save hooks + close flush + deterministic test seams.
2. P0/P1 shell-state store durability/temp cleanup/lock/fault-injection seams + tests.
3. P1 exact attach failure and stale recovery UX + tests.
4. P1 runtime sidecar liveness/fail-closed session faulting + runtime tests.
5. Optional P2 auto-restart/runtime-autosave fallback/retention/archive work after user decisions.

## Validation Plan For Follow-Up Implementation

Docs-only validation ran for this planning artifact. Product/runtime/manual validation was not run for this investigation by request; this section defines follow-up proof for implementation.

- SampleHost focused tests:
  - Deterministic scheduler seam: injectable debounce/clock or explicit flush-for-testing, save-attempt counting, and await-idle support so autosave tests are not timing-flaky.
  - Debounced autosave coalesces rapid layout/stack/workspace changes and writes only the final state.
  - Recovery without close: mutate state, flush/wait for autosave, construct a new `MainWindow`, and prove recent state survives without calling `Close()`. This proves bounded no-close persistence, not real process-kill or power-loss behavior.
  - Forced save after successful pane startup/session id publication persists exact pane/session binding.
  - Prompt submission and recorded-user changes become durable without waiting for close; supported run-target hooks are persisted best-effort unless a new control signal is promoted.
  - Active-session-id transition from non-null to null clears restored session/run-target metadata before save, so `/new` does not resurrect an old exact session.
  - `--no-shell-state`, fatal startup, and no-recover-existing-state continue to suppress autosave.
  - Background autosave failure does not clear dirty state or advance the saved fingerprint; close flush retries and preserves current save-failure modal behavior.
  - Stale temp files are ignored/cleaned without quarantining a valid state file.
  - Multi-instance lock/detection behaves according to the selected policy.
- Store/fault-injection tests:
  - Add a narrow file-operation seam or equivalent store test hook before claiming failure-after-temp or failure-during-replace proof.
  - Failure after temp write but before replace preserves the previous target.
  - Failure during replace reports an error and leaves a recoverable old or new state, never malformed current JSON.
  - Write-through path cleans temp files best-effort.
- Runtime/control tests if sidecar liveness changes:
  - Active built-in sidecar post-start crash transitions sessions to `Faulted` with sanitized `LastError`.
  - Global hub terminal authorization failure/fail-closed path reaches subscribers/sessions instead of leaving them indefinitely `Ready`.
  - Update existing global-hub post-start authorization tests that currently assert `Ready` after fail-closed hub termination.
  - New sidecar acquires after crash do not imply old active sessions silently recovered unless explicit reattach is implemented.
- Existing coverage to preserve:
  - Close save failure keeps window open (`ZellijSampleHostTests.cs:556-592`).
  - Exact pane/session rebinding is conservative and disables latest autosave (`ZellijSampleHostTests.cs:596-643`).
  - Close path saves before shutdown and preserves exact bindings (`ZellijSampleHostTests.cs:931-970`).
  - Pane close shutdown failure keeps the pane visible/started (`ZellijSampleHostTests.cs:3332-3359`).
- Command validation after code implementation:
  - `dotnet build OpenCodeAvalonia.sln` or explicitly record that the targeted `dotnet test` implicit build is the accepted build proof for the slice.
  - `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "Speed!=Slow"`
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
  - Add `Risk=RuntimePolling` if SSE/global event behavior changes.
  - Add `Risk=RuntimeSidecar` with current-RID custom sidecar proof if built-in sidecar liveness/restart behavior changes.
  - Manual/operator Windows SampleHost crash/kill/UI smoke remains required for real process-kill confidence; agents should not launch GUI routes without explicit authorization.
  - Fake-server/fake-process runtime tests are useful but do not replace live current-RID sidecar proof for stronger sidecar crash claims.
