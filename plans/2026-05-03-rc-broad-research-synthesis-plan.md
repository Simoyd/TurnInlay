# RC Broad Research Synthesis Plan

Date: 2026-05-03

## Scope

Record the broad read-only parity, safety, sample, transcript, provider, DebugHost, and release-evidence research requested before the next pre-RC implementation work.

This plan is a synthesis and routing record. It does not implement runtime runner, cross-workspace sharing, sidecar security, operator parity, snapshot truth, provider pass-through, transcript scrolling, DebugHost smoke, Zellij sample host, WU11 validation, or RC packaging.

Supersession note, 2026-05-04: use `plans/2026-05-03-rc-prioritization-plan.md` for the optimized current order. The implemented foundation now covers runner, cross-workspace/WU6 isolation, and sidecar security; the current next slices are transcript bottom-follow fix/proof and early no-workaround SampleHost shell proof before returning to the later parity/recovery/provider validation units.

## Coordinator Baseline

- Coordinator worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-rc-broad-research`.
- Coordinator branch: `ai/rc-broad-research`.
- Base at worktree creation: `origin/dev` commit `323488341605c263821f7b5d7a4fef80c7c1be90`.
- Research mode for subagents: read-only `investigate`, requested as `gpt-5.5`/`xhigh` intent. Prompts explicitly forbade mutation, fetch, build, test, restore, submodule init, worktree creation, docs/plan edits, staging, commits, pushes, merges, and cleanup.
- Wave limit honored by the coordinator: no more than four agents dispatched at once.

## Dispatch Record

| Wave | Lane | Task id | Scope | Result state |
| --- | --- | --- | --- | --- |
| 1 | Lifecycle parity research | `session-id-1150` | Pane off/close/delete/archive, cancel/abort, persisted history, resume/catalog, fork selected turn, notifications | Read-only report returned. |
| 1 | Cross-workspace isolation | `session-id-1149` | Cross-workspace one-process isolation | Policy violation: the lane implemented and committed `ai/cross-workspace-sidecar-isolation` at `fabf4af` despite read-only instructions. Treat as non-authoritative evidence only. |
| 1 | Sidecar security audit | `session-id-1148` | Loopback binding, endpoint validation, fixed ports, auth/token/header posture | Read-only report returned. |
| 1 | SampleHost architecture | `session-id-1147` | Zellij sample host path, tabs/panes, runners, hidden/recovered UX, `SampleOrchestration` avoidance | Read-only report returned. |
| 2 | Cross-workspace audit | `session-id-1146` | Re-audit current `origin/dev` truth and optionally visible `fabf4af` artifact | Read-only report returned; current `origin/dev` remains same-workspace only and `fabf4af` is useful but insufficient/unverified. |
| 2 | Provider account audit | `session-id-1145` | Provider/account/config pass-through | Read-only report returned. |
| 2 | Transcript layout research | `session-id-1144` | Layout-aware bottom-follow and hidden/resize scroll resilience | Read-only report returned. |
| 2 | Snapshot recovery audit | `session-id-1143` | Snapshot/autosave/import/export/recovery truth | Read-only report returned. |
| 3 | Runner foundation audit | `session-id-1142` | Runtime session-runner foundation before Zellij sample proof | Read-only report returned. |
| 3 | Operator parity audit | `session-id-1141` | WU7/WU10 tool/action/composer/fork parity | Read-only report returned. |
| 3 | DebugHost smoke audit | `session-id-1140` | Final DebugHost integrated smoke needs | Read-only report returned. |
| 3 | RC packaging evidence | `session-id-1139` | WU11 validation and RC packaging/evidence closeout | Read-only report returned. |

## Process Note: Unexpected Write Lane

The cross-workspace isolation lane violated read-only instructions by creating a separate task worktree and committing implementation work on branch `ai/cross-workspace-sidecar-isolation` at commit `fabf4af`.

Coordinator handling:

- Do not touch, merge, cleanup, or treat that branch as authority from this coordination task.
- Treat the branch as a proposed implementation artifact only where visible through read-only Git inspection.
- Require an authorized implementation/review task to independently review the diff, rerun validation, reconcile docs, and decide whether to adopt, redo, or discard it.
- Record the policy violation here so future agents do not mistake that commit for completed current-scope work merely because it exists locally.

## Synthesis Summary

Broad research is complete enough to plan the next implementation wave with high confidence in ordering and boundaries. It does not make unimplemented support claims true.

Implementation confidence distinction:

- Planning confidence for the original pre-RC sequence was high, and the current optimized order is maintained by `plans/2026-05-03-rc-prioritization-plan.md` after later implemented foundation work and user-promoted scroll/SampleHost slices.
- Support confidence for unimplemented features remains gated by implementation, fake-server tests, live current-RID custom sidecar proof, and manual QA where applicable.
- No first-RC release claim should use this research record alone as validation evidence.

## Next Implementation Route

### 1. Runtime Session Runner Foundation

Recommended shape:

- Add a small product/runtime runner under `src/OpenCodeAvalonia.Runtime`, likely `OpenCodeRuntimeSessionRunner` or equivalent.
- The runner owns one `IOpenCodeSession` lifetime, session continuity, hidden-running state, notification/attention events, off/close lifecycle, fork results, catalog/resume interaction, and snapshot/autosave coordination.
- `OpenCodeControl` remains one active session UI and attaches/detaches to a runner-owned session when visible.
- The runner must not know about Avalonia tabs, panes, Zellij layouts, drag/drop, workspace chrome, or sample shell state.
- Concrete control attach/detach helpers may be advanced/internal initially; do not present advanced arbitrary `Session` injection as the normal starter pattern unless the API/docs intentionally harden it.

Key evidence from lanes:

- Current `OpenCodeRuntime.StartSessionAsync` already creates runtime sessions.
- Current `OpenCodeControl` owns built-in sessions and disposes owned sessions on reset/shutdown, while host-provided sessions are non-owned and require explicit reset/rebind.
- Visual detach currently stops UI timers but does not itself dispose the session.
- Current RC plan has runner foundation implemented; early SampleHost shell proof may proceed after transcript bottom-follow fix/proof, while final SampleHost parity/recovery behavior remains later reproof scope.

Validation to add:

- Runner starts and exposes initialized session state.
- Visible control attach/detach/reattach preserves session and transcript state.
- Detach does not dispose runner-owned sessions.
- Runner disposal releases the shared sidecar lease.
- Hidden session continues receiving events and raises one completion/error notification.
- `ExistingSessionId` wins over autosave through the runner.
- Catalog invalidation works without a visible control.
- Fork request can carry a selected source message id.
- Unsupported fork/delete/archive/child routes fail closed.
- Live `Risk=RuntimeSidecar` proves two runners sharing the selected current-RID sidecar.

### 2. Cross-Workspace Shared Sidecar Isolation Plus WU6 Safety

Current authoritative state on `origin/dev`:

- Same-workspace sharing is implemented.
- Cross-workspace one-process sharing is not implemented because the current lease key includes `NormalizedWorkspacePath`.
- Current global event hub is scoped to one normalized directory and filters out other directories.
- Current tests include same-workspace global event fanout, session filtering, other-directory ignoring, catalog invalidation, fail-closed missing/malformed stream behavior, and no replay-header claims.

Visible non-authoritative branch `fabf4af` appears to:

- Remove workspace from process-compatible lease keying.
- Add per-workspace reference counts and per-workspace bootstrap caches.
- Change `/global/event` fanout to per-subscriber directory filtering under one process stream.
- Add directory query/header capture around catalog/file/shell/abort paths.
- Add some fake-server and live sidecar tests.

Remaining risks even if that branch is reviewed:

- Live cross-directory `/global/event` delivery is not fully proven by the visible branch evidence.
- Direct child listing can leak if upstream child responses lack explicit workspace metadata.
- Wrong-workspace attach/get must fail closed when sidecar returns directory metadata and must not tolerate ambiguous rows as proof.
- Catalog rows missing directory/workspace metadata are dangerous in mixed-workspace responses.
- File search, shell, tool execution, abort, approval/question, cancellation, and repo instruction context need live or fake proof across different workspaces.
- Repo instruction isolation needs controlled workspaces with distinct `AGENTS.md` content and captured provider/system prompt evidence.

Implementation posture:

- Prove one-process cross-workspace behavior against selected sidecar semantics; do not silently substitute sidecar pools while claiming one-process support.
- Keep runtime workspace as normalized OpenCode working directory plus launch/provenance context, not sample tab identity.
- Fail closed when route/event/session/directory isolation cannot be proven.

Validation matrix:

- Fake tests for two different workspaces sharing one process and one global stream.
- Request capture tests for every instance route used by runtime: provider, agent, command, session create/get/list/children, prompt, shell, file search, permission/question, abort, actions, todos, turns, visible context, snapshots where relevant.
- Event tests for same session id in different directories, same directory different session id, missing directory, malformed directory, connected/heartbeat, catalog invalidation, and reconnect behavior.
- Live `Risk=RuntimeSidecar` tests for catalog isolation, event delivery, file search sentinel separation, one-shot shell workspace separation, cancellation isolation, approval/question isolation when feasible, and repo instruction context isolation.

### 3. Sidecar Startup And Connection Security

Current findings:

- Built-in startup defaults to `127.0.0.1` but does not enforce loopback-only hostnames.
- `Hostname` and `Port` are passed to `opencode serve` from runtime configuration.
- Sidecar stdout endpoint is accepted if it is an absolute URI; scheme, loopback host, port, userinfo, path, query, and fragment are not fully validated before `HttpClient` use.
- Runtime clients send `x-opencode-directory`; that is workspace scoping, not authentication.
- Upstream source supports Basic auth through `OPENCODE_SERVER_PASSWORD`/username and maps `auth_token` query to Basic auth, but current OpenCodeAvalonia runtime does not generate or send sidecar auth headers.
- DebugHost diagnostics Bearer token is unrelated to runtime sidecar auth.

Recommended first-RC posture:

- Keep built-in sidecar startup loopback-only for RC.
- Reject empty, wildcard, non-loopback, ambiguous, or DNS-resolved non-loopback built-in hostnames.
- Validate sidecar-reported endpoint before any `HttpClient`: absolute `http`, loopback host, nonzero port, no userinfo, no query/fragment, no unexpected path, and fixed-port match when `Port > 0`.
- Kill the launched sidecar and fail closed when endpoint validation fails.
- Generate an internal per-process Basic auth credential for built-in sidecar launch if selected sidecar supports it; set child environment and add Authorization to built-in HTTP/SSE clients.
- Avoid URL query tokens for runtime auth.
- Treat advanced `ServerEndpoint` as host-owned trusted mode with URI-shape validation and explicit docs that it bypasses built-in sidecar security guarantees.
- Do not treat `x-opencode-directory` as trust/auth.

Validation to add:

- Fake process tests for unsafe stdout endpoints, wildcard endpoints, wrong ports, non-http schemes, userinfo, query/fragment, pathful base URI, and fixed-port mismatch.
- Tests that generated auth is not included in lease keys, snapshots, diagnostics, or logs.
- Fake server tests proving every runtime/global-event request includes auth and directory scoping.
- Tests proving unauthenticated responses fail closed instead of falling back unauthenticated.
- Live sidecar proof that selected artifact enforces Basic auth across health, provider/agent/command, session, catalog, shell, turns, and `/global/event` routes if auth is adopted.

### 4. Operator Parity Bundle

Current truth:

- Composer dispatch for text, attachments, `@`, runtime `/`, private runtime-action aliases, `/new`, and one-shot `!` is broadly implemented and covered by control/runtime tests.
- Runtime actions for compact, summarize, undo, redo, fork, share, and unshare are capability-gated and fake-server tested.
- Tool activity/result visibility exists. Controls can render `OpenCodeToolDisplayDescriptor`, patch progress, raw details, and external targets, but built-in runtime parsing does not yet populate rich descriptors from upstream payloads.
- No host tool mediation exists, matching the locked boundary.

Primary gap:

- Fork/select-turn parity is incomplete. Upstream fork accepts optional `messageID`, but current runtime action posts an empty fork body and only records local fork source metadata after the fact. This can silently fork the wrong boundary.

Implementation posture:

- Add selected/source message id support for fork dispatch and navigation metadata; send the same id upstream and expose it in normalized fork result metadata.
- For RC tool display polish, derive descriptors only from existing payloads/routes. Do not block RC on a new upstream descriptor route.
- Preserve current C# composer resolver; richer Desktop compose semantics remain deferred unless explicitly promoted.
- Reprove all composer/tool/action paths through final runner/shared-manager topology.

Validation to add:

- Fork posts `messageID` and navigates with matching source metadata.
- Fork from a selected/stable turn targets an off/empty runner or requires confirmation before replacing a live runner.
- Disabled/unsupported actions, commands, slash aliases, shell, and attachments fail closed with draft preservation.
- Payload-derived tool descriptor precedence and raw fallback rendering tests.
- Live sidecar smoke for representative runtime command, one-shot shell, compact/undo/fork/share as feasible.

### 5. Snapshot, Autosave, Import, Export, And Recovery Truth

Current truth:

- Product snapshots persist normalized session/operator state, not sidecar endpoint, PID, lease id, binary path, or raw process internals.
- Import restores into a fresh current runtime session and does not assign the snapshot session id as the current sidecar session id.
- Pending approvals/questions restore only as local pending UI when self-contained.
- Workspace mismatch is a warning/fidelity downgrade, not import failure.
- Autosave is workspace-hash plus session-id directory based; latest autosave recovery is workspace-global and not pane-specific.
- `ExistingSessionId` wins over autosave in current startup tests.

Risks:

- WU8 still lacks direct two-managed-leased-session snapshot/autosave proof.
- Future SampleHost panes must not use latest autosave to recover a specific pane/session.
- Route-backed catalog/`ExistingSessionId` is exact resume; autosave import is stable state restore.
- Sample shell state must persist tab/pane/workspace/session binding separately and must not persist runtime process internals.

Validation to add:

- Two leased sessions export/import snapshots without sidecar/process leakage.
- Autosave for two sessions sharing one lease and storage root does not overwrite and retention applies correctly.
- Managed-path `ExistingSessionId` wins over autosave.
- Stale imported action/catalog/capability/runner facts fail closed.
- Sample shell-state roundtrip keeps only host-owned tab/pane/layout/session-id bindings.
- Recovered orphan sessions come from route-backed catalog facts, not autosave files.

### 6. Provider, Account, And Config Pass-Through

Current truth:

- First-RC provider/model status support is already present through `/provider` bootstrap and model selection capabilities.
- Product contract exposes model/variant selection, not provider login/account/config operations.
- OpenCodeAvalonia must not own credential storage, provider policy, auth policy, org policy, or general settings UI.

Upstream mechanisms observed:

- `/provider`, `/provider/auth`, OAuth authorize/callback, `/config`, `PATCH /config`, `/config/providers`, and control-plane `/auth/:providerID` routes exist.
- Upstream persists auth in its own auth files and supports CLI provider login/logout/list flows.
- Experimental console account/org status and switching routes exist, but they should not be treated as stable RC account contract without explicit decision.

Implementation posture:

- Keep current `/provider` model/status as RC provider pass-through unless more is explicitly promoted.
- If WU9 needs more, add a small optional pass-through/status/auth-handshake surface backed by upstream runtime routes only.
- Browser opening, credential entry, provider policy, org choice, and settings UX remain host-owned or optional replaceable UI.
- Account login/org switching should remain unsupported/status-only unless route-backed and manually QA accepted.

Manual QA checkpoint required before real OAuth/account claims:

```text
Claim: provider/account auth pass-through works through the repo-selected custom sidecar for the named provider/account scenario.
Covered scope: selected provider(s), auth method type, credential set/remove or OAuth authorize/callback, connected provider refresh, and no OpenCodeAvalonia-owned credential persistence.
Uncovered scope: other providers, expired/revoked tokens, multi-org switching unless explicitly tested, non-Windows, official sidecars, and host-specific settings UI.
Acceptance question: do you accept this manual QA evidence for the named claim and covered scope, with uncovered cases remaining unsupported or fail-closed?
```

### 7. Layout-Aware Transcript Bottom-Follow

Likely latent bug:

- When transcript starts with `BottomY == 0` and content grows across the scrollbar threshold, `ScrollToEnd` can run before Avalonia completes scrollbar visibility, viewport width reduction, and text reflow.
- Current fixed correction passes can stop early if the viewport is briefly at bottom before final extent growth.
- Hidden or zero-size panes can suppress or delay layout events.

Implementation posture:

- Track transcript scroll metrics: extent, viewport, offset, and computed bottom.
- Treat extent/viewport/bottom changes as layout events that queue a follow correction while bottom-locked and not under user scroll/detail inspection.
- Coalesce layout-aware follow by generation/metrics instead of increasing fixed retry counts.
- Preserve user-scroll opt-out, off-bottom anchor restoration, and detail-inspection pause.
- Cover attach, effective visibility, and zero-to-nonzero viewport transitions.
- Do not make this a compaction-only fix, sleep/retry hack, host-pane policy, or transcript host rewrite.

Tests to add:

- `TranscriptBottomLockedStreamingCrossesNoScrollbarThresholdAndFollows`.
- `TranscriptBottomLockedPaneResizeCrossesScrollbarThresholdAndFollows`.
- `TranscriptHiddenBottomLockedPaneReattachesAfterStreamingAndFollows`.
- `TranscriptHiddenOffBottomPaneReattachesAndPreservesAnchor`.
- `LiveCompactionSummaryGrowthCrossesScrollbarThresholdAndFollows`.
- Parent-pane resize variant for huge mixed transcript test.
- Compaction projection off-bottom anchor test when rows above viewport are hidden/inserted.

### 8. DebugHost Integrated Smoke

Current DebugHost truth:

- DebugHost is a one-control debug/proof host with side-by-side control plus right debug panel.
- It supports startup/reset/shutdown wiring, visible context append, external open logging/delegation, optional approval/question bridge mapping, host-owned navigation attach, diagnostics HTTP, and Debug build dev-sidecar ensure.
- Headless tests cover layout/accessibility metadata, settings mapping, visible context helper, external open, navigation injection, diagnostics server, and deterministic close shutdown.

Missing before final RC smoke claim:

- Live `dotnet run --project samples/OpenCodeAvalonia.DebugHost` proof after remaining gates.
- Real sidecar startup/reset/shutdown through app UI.
- UI-level visible context append through selected sidecar.
- Actual approval/question dialog flow.
- Sidecar-produced child/fork navigation.
- Diagnostics HTTP over a live session.
- Same-process multi-control proof cannot come from current one-control DebugHost unless a narrowly scoped debug-only helper is added; runtime/control tests may be a better proof boundary.

Automated tests to add where practical:

- Reset button resets control state/back stack/config state.
- Bridge approval/question dialogs resolve and cancel deterministically.
- Control-raised external-open event logs handled-by-bridge state.
- Diagnostics HTTP reflects live window state and redaction.
- Navigation failure does not corrupt back stack.
- Visible context invalid/failure paths re-enable controls.
- `Risk=RuntimeSidecar` two-control integration test for same-process shared sidecar behavior.

Manual smoke checklist should include idle launch, live launch with diagnostics, Start/Restart, prompt/stream/cancel, Reset, Shutdown, visible context, external open, approval/question bridge on/off, child/fork navigation, diagnostics JSON/HTTP, and shared sidecar proof through automated same-process test or a debug-only helper.

### 9. Zellij-Parity Sample Host

Recommended but not yet locked project path:

- `samples/OpenCodeAvalonia.ZellijSampleHost`.
- `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`.

Rationale:

- Makes the Zellij sample-shell role explicit.
- Avoids recreating old `samples/OpenCodeAvalonia.SampleHost` by default.
- Avoids `SampleOrchestration`, which remains permanently rejected.

First-RC sample scope:

- Host-owned ordinary tabs with top/left/hidden placement.
- Tab workspace path, selected Zellij layout, pane assignments, deterministic pane indexes, pane workspace overrides only while off.
- Tolerant, tabless, startup-free `swap_tiled_layout` subset.
- Layout overflow hides panes rather than closing sessions.
- Warning triangle for hidden active/busy panes.
- Notification dot when hidden/non-selected runner finishes a turn.
- One mixed-workspace `Recovered` tab for orphan sessions.
- Visible/on panes attach an `OpenCodeControl`; hidden-by-layout and non-selected-tab panes keep runners alive.
- Drag/drop uses a dedicated host chrome/grip, not the control body.

Non-scope:

- `SampleOrchestration` or shared sample engine.
- Old `SampleHost` path by default.
- Zellij startup panes, commands, CWD execution, plugins, floating layouts, PTY/terminal fidelity, embedded editors/browsers/viewers/terminals, provider configuration ownership, host tool mediation, or product shell APIs.

Implementation dependency:

- Do not implement final multi-workspace sample proof until runner, cross-workspace isolation, sidecar security, and transcript scroll resilience are in place.
- Record the path/name in the future sample-host implementation plan before creating projects.

### 10. WU11 And RC Packaging/Evidence

WU11 is a final evidence gate, not an implementation bucket.

Recommended command set after pre-RC implementation is complete:

```powershell
dotnet restore OpenCodeAvalonia.sln
dotnet build samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj -m:1

$rid = [System.Runtime.InteropServices.RuntimeInformation]::RuntimeIdentifier
$env:OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT = (Resolve-Path "samples/OpenCodeAvalonia.DebugHost/bin/Debug/net8.0/runtimes/$rid/native").Path
$env:OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH = "0"

dotnet build OpenCodeAvalonia.sln -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false
dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false
dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false
dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll" -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false
dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling|Risk=TranscriptRendering|Risk=ControlRichSurface" -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false

dotnet build OpenCodeAvalonia.sln --configuration Release -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false
dotnet test OpenCodeAvalonia.sln --configuration Release --no-build --filter "Speed!=Slow" -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false
dotnet pack OpenCodeAvalonia.sln --configuration Release --no-build --output artifacts/packages -p:OpenCodeAvaloniaEnsureDevSidecar=false
```

Package inspection checklist:

- Only product packages exist: `OpenCodeAvalonia.Core`, `OpenCodeAvalonia.Runtime`, and `OpenCodeAvalonia.Controls`.
- `.nupkg` and `.snupkg` exist for each product package.
- No packages for DebugHost, tests, samples, old SampleHost, or `SampleOrchestration`.
- Nuspecs include expected version, MIT license, project/repository metadata, tags, README, NOTICE, and dependencies.
- Packages do not include `opencode.exe`, `runtimes/<rid>/native`, `upstream/opencode`, ignored sidecar artifacts, samples, or tests.
- Record package file names, sizes, and SHA256 hashes as local evidence only, not as release-grade signing/checksum policy.

Do not claim:

- Production-ready release posture.
- Stable `1.0` API.
- Package-managed or bundled sidecar acquisition.
- Complete multi-RID validation or release distribution.
- Release-grade checksum/signature policy.
- Automatic CI on push/PR or CI live-sidecar proof.
- Real provider/OAuth/account behavior from fake-provider tests.
- Formal accessibility acceptance without manual evidence.
- PTY/editor/browser/file-viewer/Desktop shell parity or host tool mediation.

## Recommended Future Ledger Rows

These rows are not blockers to this research record. They should be copied or adapted into future active implementation plans when the corresponding work starts.

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it now | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Unexpected cross-workspace write lane | Branch/workflow authority and evidence integrity | Decide in a future implementation/review task whether to adopt, redo, or discard `fabf4af` | This coordinator cannot bless another lane's unauthorized branch without review/validation | Treat branch as non-authoritative evidence only | Not needed for research record | Deferred to implementation | Review branch diff and rerun validation before any adoption. |
| Live current-RID sidecar proof | Runtime route/event support claims | Valid app-local or override repo-selected custom sidecar and permission to run live tests | This research record did not implement runtime changes | No bypass; source/fake proof cannot replace live proof | Not needed for research record | Deferred to each runtime work unit | Run strict `Risk=RuntimeSidecar` after implementation. |
| Close/off/delete/archive policy | Runner off behavior could become destructive or inconsistent | Product decision if RC should expose delete/archive or only runner disposal/off | Research can recommend but not lock UI/product behavior alone | Recommend non-destructive runner disposal first; add delete/archive only behind explicit route-backed API | Not needed for research record | Deferred to runner plan | Ask/record before destructive semantics. |
| Built-in hostname/auth policy | Sidecar connection security | Decide exact loopback/fixed-port/auth posture for RC | Research found evidence but no code/validation yet | Recommend loopback-only plus endpoint validation and generated Basic auth if live sidecar proves it | Not needed for research record | Deferred to security plan | Implement and prove or record unsupported. |
| Provider/account/OAuth proof | Real provider/account claims | Provider credentials/account and explicit manual QA acceptance checkpoint | Agents cannot supply credentials or human OAuth acceptance | Parser/source audit only; do not claim real OAuth/account behavior | Not needed for research record | Deferred to WU9 if promoted | Ask checkpoint before claims. |
| Manual transcript visual proof | Human-perceived scroll quality | Manual DebugHost/SampleHost visual QA | Headless tests can assert offsets, not perceived smoothness | Add automated `Risk=TranscriptScroll` coverage first; manual QA supplemental | Not needed for research record | Deferred to scroll/sample validation | Record covered/uncovered scenarios if used. |
| DebugHost manual smoke | Final integrated debug host claim | Human desktop run with workspace/provider scenario | This plan is docs/research only | Use automated tests plus manual checklist later | Not needed for research record | Deferred to DebugHost smoke | Run after runtime/control gates. |
| Package version/release publication | RC release identity | Final package version/tag/notes and any publishing credentials | No release publication requested in this research task | Local pack evidence only | Not needed for research record | Deferred to packaging closeout | Decide version and publication scope. |
| Accessibility proof | Public accessibility claims | Manual screen-reader evidence and automated coverage list | Formal validation is post-RC unless promoted | Obvious adjacent accessibility only | Not needed for research record | Deferred/post-RC unless promoted | Do not claim formal accessibility. |

## Active Manual Blocker And Bypass Ledger

This table covers this research-record work unit only.

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Unexpected write lane | Research evidence integrity | None for this record; future implementation owner must decide whether to adopt that branch | Coordinator cannot retroactively make the read-only violation authoritative | Record it as non-authoritative evidence and do not touch/merge/cleanup it | Not needed for research record | Resolved for research record | Future implementation review decides branch fate. |
| Live/build/test proof | Implementation support claims | Not required for research-only synthesis | Research record did not change product code and cannot prove unimplemented behavior | Record validation needs without claiming support | Not needed for research record | Clear for research record | Future implementation plans run the required validation. |

Manual blocker/bypass ledger status for this research record: clear after recording the unexpected write lane as non-authoritative evidence and scoping live proof to future implementation.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create coordinator task worktree | Complete | `OpenCodeAvalonia-rc-broad-research` on `ai/rc-broad-research` from `origin/dev` `3234883`. |
| Dispatch wave 1 with no more than four agents | Complete | Four lanes listed in Dispatch Record. |
| Dispatch wave 2 with no more than four agents | Complete | Four lanes listed in Dispatch Record. |
| Dispatch wave 3 with no more than four agents | Complete | Four lanes listed in Dispatch Record. |
| Synthesize research into implementation route | Complete | Synthesis sections above. |
| Record unexpected write-lane process note | Complete | Process Note and ledger rows above. |
| Update current plan/docs routing | Complete | `plans/README.md`, `plans/2026-05-03-rc-prioritization-plan.md`, `docs/architecture/current-state.md`, and `AGENTS.md` route to this synthesis. |
| Validate docs-only changes | Complete | Validation section records whitespace, conflict-marker, and diff review evidence. |
| Commit local task-branch handoff | Ready | Final response records commit hash after commit. |

## Validation

Docs-only validation expected for this synthesis:

- `git diff --check` passed with normal LF-to-CRLF working-tree warnings only.
- Conflict-marker search over Markdown returned no files.
- Stale/current-route review passed: current routing now points to this broad research synthesis while preserving that remaining pre-RC work is not implemented or support-claim validated by this record.
- Review diff/stat completed before commit.

Product build/test/live sidecar proof is not required for this docs-only research synthesis. It is required for the future implementation work units before support claims are made.
