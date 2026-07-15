# Persistent Generic Task-Row Investigation

Date: 2026-07-15

Status: Active bounded Live Smoke reproduction; product diagnosis and repair are not authorized

## Goal

Preserve the current evidence and diagnosis for portable Zellij SampleHost conversations whose Task rows render persistently as generic tool rows without child activity or elapsed time. The 2026-07-15 follow-up explicitly authorizes Live Smoke-only harness changes and up to 50 live LLM invocations to reproduce the visible symptom. It does not authorize product, sidecar, control, runtime, or SampleHost repair or a full diagnosis in this pass.

## Live Smoke Reproduction Authorization

- Authorized maximum: 50 total LLM invocations, conservatively counting parent and child agent turns.
- Initial prompt: `Use the task tool exactly once to dispatch a scout for one bounded read-only check: report whether this workspace has a top-level AGENTS.md. Wait for the scout to finish, then answer in one sentence. Do not edit files.`
- Initial topology: one continuously mounted rendered `OpenCodeControl`; add a Live Smoke-only detach/remount or background-control emulation only if the baseline is inconclusive.
- Stop condition: the first rendered completed `Tool — task:` row with no activity-summary second line.
- On the first match, abort the active run immediately, preserve the triggering ignored local frame/evidence, make no further provider invocation, and report only the basic reproduction sequence. Root-cause analysis is deferred to a later user instruction.

### Provider Invocation Ledger

- Authorized: 50 total parent/child LLM invocations.
- Used before the first reproduction run: 0.
- Remaining before the first reproduction run: 50.

After the mounted-control baseline:

- Conservatively used: 4 LLM invocations (parent before Task, Scout before/after its tool, parent after Task).
- Remaining: at least 46.
- Result: operationally complete and healthy; the exact `Scout Task — Check top-level AGENTS` row retained `↳ 1 toolcall · 3.7s`, so the generic-row stop condition did not occur.

After one hide-until-complete cycle:

- Conservatively used: 4 more LLM invocations; 8 cumulative, at least 42 remaining.
- Result: the same target control detached while the exact Scout Task was active, remounted after it finished, and retained `↳ 1 toolcall · 3.2s`; the generic-row stop condition did not occur.
- Next narrowing: repeat target/idle remount cycles while one exact Task is still active, then leave it hidden until completion.

After repeated target/idle switching:

- Conservatively used: 4 more LLM invocations; 12 cumulative, at least 38 remaining.
- Result: six requested remount cycles produced twelve actual target/idle switches before completion; the Scout row retained `↳ 1 toolcall · 4.0s`, so the generic-row stop condition did not occur.
- Next narrowing: request one real Scout Task with explicit background scheduling and let the existing immediate-stop detector judge only the rendered row shape.

After requesting background scheduling through the normal built-in launch:

- Conservatively used: 4 more LLM invocations; 16 cumulative, at least 34 remaining.
- Result: the selected sidecar's normal launch scrub kept the experimental feature disabled, the exposed Task schema omitted `background`, and the model used a normal foreground Scout Task that retained `↳ 1 toolcall · 3.7s`; the generic-row stop condition did not occur.
- Next narrowing: a Live Smoke-only dedicated launch of the same selected artifact, retaining generated Basic authentication and isolated state while explicitly enabling the experimental flag. Runtime product launch policy remains unchanged.

## UI Affordance Precedent Brief

- **Comparable/local precedent:** Zellij SampleHost removes inactive pane controls from their `Panel`, `Decorator`, or `ContentControl` parent while preserving each control/session instance; DebugHost has a same-instance detach/remount probe.
- **Icons/chrome:** none. No icon candidate, glyph, tab, button, row, tooltip, or control slot is added; invented chrome is rejected because this is headless instrumentation rather than a host UI feature.
- **Constraints:** preserve the exact target `OpenCodeControl` and session, leave session synchronization active while detached, use an idle host-managed control as the temporarily visible workspace, and make no product/control/runtime behavior change.
- **Recommended pattern:** after the first exact Task becomes active, replace `Window.Content` with the idle control; when that same Task finishes, remount the original control and inspect its first rendered frame.
- **Rejected alternatives:** a new fake session, product-level tab API, hidden visibility toggle, or synthetic Task data would not exercise the SampleHost detach/remount path.
- **Accessibility/validation:** no interactive affordance is introduced, so automation, keyboard, hover, focus, and disabled-state requirements are not applicable. Deterministic CLI parsing/build/tests plus the headless mounted/detached/remounted evidence prove the harness path; product visual review remains not applicable.

## Operator Report

- The operator builds with `scripts/package-zellij-samplehost-portable.cmd` / `scripts/package-zellij-samplehost-portable.ps1`, fully closes the prior app, and runs the newly built portable executable.
- Other current UI/product changes are visible, so a stale SampleHost executable is not a useful default explanation.
- The issue can occur in a new conversation while workspace tabs are switched repeatedly and work continues in an inactive workspace.
- Compaction may also occur near the failure, so tab detachment, hidden execution, and compaction have not yet been separated experimentally.
- Once a conversation appears broken, later Task rows appear to remain broken.
- Representative visible grammar is `Tool — task: <description> — Running|Completed`, with no second line containing child tool activity, tool count, or duration.
- The operator expects the established two-line Task presentation. The later follow-up authorizes only the bounded Live Smoke reproduction and harness support described above; product implementation remains unauthorized.

## Highest-Value Diagnostic Fact

The generic first line is more informative than the missing second line.

- `OpenCodeToolPresentation.CreateBody(...)` uses exact Task wording only when it receives a usable `OpenCodeSessionBoundTask`; otherwise it deliberately falls back to generic tool wording (`src/OpenCodeAvalonia.Controls/OpenCodeToolPresentation.cs:95-108`, `135-160`, `242-257`).
- `OpenCodeTranscriptDetailViewItems.CreateReplacement(...)` attaches both Task specialization and its activity summary through the same exact replacement (`src/OpenCodeAvalonia.Controls/OpenCodeTranscriptDetailViewItems.cs:759-784`).
- Therefore `Tool — task: ...` proves that the visible row did not have a usable exact Task projection at that synchronization point. The absent second line is a downstream consequence, not merely a hidden-duration rendering defect.
- A child-activity initialization or completion-aggregation failure by itself can suppress the second line, but it does not explain generic first-line wording when exact Task authority remains available.

The intended eligible presentation remains:

```text
+ <Agent> Task — <description> — Running
  ↳ <latest safe child tool activity or observed tool count>

+ <Agent> Task — <description> — Completed
  ↳ <N toolcall(s)> · <duration>
```

The parent row intentionally does not embed the complete raw child transcript or every child tool call. Current behavior is summary-only; child navigation is a separate exact-binding affordance.

## Portable Build And Sidecar Conclusion

The normal Windows portable route substantially lowers the stale-artifact hypothesis:

- Unless `-SkipPublish` is supplied, the script removes the publish root, restores, cleans, and republishes the SampleHost and launcher (`scripts/package-zellij-samplehost-portable.ps1:357-376`).
- Unless `-SkipSidecarEnsure` is supplied, it runs SidecarEnsure against the package publish root and refuses package success when required Windows and managed-WSL assets are absent (`scripts/package-zellij-samplehost-portable.ps1:386-405`).
- The package marker records the parent repository commit (`scripts/package-zellij-samplehost-portable.ps1:407-418`).
- Current Runtime and SidecarEnsure pins select upstream commit `fa96147280336cf82c3d5befdb13f8a9571e84b8`.

Consequently, stale app/sidecar remains only a conditional check when packaging used `-SkipPublish`, `-SkipSidecarEnsure`, an old extracted directory, or mismatched package provenance. It is not the leading explanation for the reported default route.

## Static Findings

### Tab switching does not intentionally reset the control or session

- A pane retains one `OpenCodeControl` instance in `ZellijSamplePane`.
- Workspace rendering removes inactive controls from their visual parent but does not replace, reset, or shut them down (`samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:5023-5069`).
- `OpenCodeControl.OnDetachedFromVisualTree(...)` stops visual timers/backdrop work only (`src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs:218-225`).
- The session `Changed` subscription remains active, and synchronization continues without an attachment gate (`src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs:109-183`, `233-299`).
- Child/capability changes explicitly request transcript reprojection (`src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs:773-819`).

Tab switching is therefore not a proven direct cause. A combined hidden-Task/remount regression remains untested and may still expose ordering or synchronization behavior indirectly.

### Compaction does not intentionally erase Task identity in Controls

- Working and compaction projection preserve original normalized messages inside nested message parts (`src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.Projection.cs:944-969`).
- Task replacement walks projected messages recursively, including nested Working and compaction detail (`src/OpenCodeAvalonia.Controls/OpenCodeTranscriptToolReplacementContext.cs:184-210`).
- Current docs require nested Task specialization/navigation to survive valid live compaction projection.

No direct source path was found where compaction intentionally converts all later fresh Tasks to generic rows. Compaction could still be an indirect trigger by causing route refresh, event reconnection, model behavior changes, or child-origin movement.

### `/new` is not equivalent to constructing a new runtime

- `StartNewConversationAsync(...)` clears active conversation state in the existing `OpenCodeRuntimeSession` (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:1281-1330`).
- `ClearActiveSessionState()` clears transcript, Task activity, receipts, and session state but does not recreate or reset the runtime route-support envelope (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:13167-13211`).
- A same-process `/new` result therefore cannot distinguish persisted-conversation corruption from all runtime-instance-scoped state.

## Ranked Candidate Mechanisms

The rankings below are evidence-guided hypotheses, not live diagnoses.

### 1. Background or promoted Task classification

This is the first and cheapest check because it is definitive per row.

- The selected sidecar supports explicit `background=true`, extension of an existing running background Task, and foreground-to-background promotion (`upstream/opencode/packages/opencode/src/tool/task.ts:24-60`, `278-355`).
- A background Task's parent tool invocation may become `Completed` after scheduling while the child job is still running. The parent status is not a child-duration receipt.
- Runtime exact lifecycle construction rejects background origin/input, and Controls independently rejects background Task projection (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:12632-12648`; `src/OpenCodeAvalonia.Controls/OpenCodeSessionBoundTaskEligibility.cs:98-101`, `197-202`).
- Repeated background work therefore produces generic rows by current design, regardless of tab visibility or compaction.

Safe observation: inspect locally only whether expanded Task input has `background=true|false|absent` and whether its output says `Background task started` or `Background task updated`. Do not paste raw prompt/input/output.

If confirmed, the behavior is not the foreground Task regression. Supporting equivalent two-line background lifecycle is a separate product decision and needs explicit promotion before implementation.

### 2. Sticky child-session route state after a transient 404

This is the strongest source-level fit for foreground Tasks that remain generic across later rows or same-process `/new` conversations.

- Optional-document transport maps any HTTP 404 to `null` (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.Transport.cs:245-280`).
- A null `/session/{id}/children` result marks the `ChildSessions` route `Unsupported` (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:10877-10921`).
- Future child requests short-circuit while that route state is unsupported (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:10888-10896`).
- The route envelope is runtime-instance state (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:12248-12367`) and is not reset by `ClearActiveSessionState()`.
- Parent Task metadata can still produce an inferred lifecycle, but Controls rejects non-exact binding authority (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:12802-12845`; `src/OpenCodeAvalonia.Controls/OpenCodeSessionBoundTaskEligibility.cs:83-101`).

This would create exactly the visible generic fallback for all later Tasks in that runtime. No current evidence proves that a 404 occurred, and neither tab switching nor compaction is known to make a valid parent session return 404. Live Task Truth or equivalent bounded route evidence is required before accepting this as root cause.

### 3. Same-child resume and `taskOrigin` movement

- A nonblank `task_id` reuses an existing child session.
- Each invocation writes that child's current `taskOrigin` to the new parent message/tool/turn tuple (`upstream/opencode/packages/opencode/src/tool/task.ts:147-200`).
- Exact projection requires the current origin to agree with the corresponding structural Task row (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:12608-12702`).
- Earlier completed rows remain specialized only when a verified completion receipt froze their presentation before origin movement.

This mechanism fits historical rows or repeated reuse of one child better than unrelated fresh rows. A generic row whose `task_id` is absent/blank excludes same-child reuse for that row.

### 4. Managed-WSL experimental background flag leakage

This is conditional on the pane using a managed-WSL target.

- Windows host launch filtering removes all inherited `OPENCODE_EXPERIMENTAL_*` variables (`src/OpenCodeAvalonia.Runtime/OpenCodeSidecarConnectionSecurity.cs:56-93`).
- The managed-WSL isolated shell explicitly unsets `OPENCODE_EXPERIMENTAL` but does not wildcard-unset `OPENCODE_EXPERIMENTAL_*` after the login shell initializes (`src/OpenCodeAvalonia.Runtime/OpenCodeManagedWslSidecarProvisioner.cs:62-85`, `216-219`).
- A distro profile that defines `OPENCODE_EXPERIMENTAL_BACKGROUND_SUBAGENTS=true` could therefore expose background Task input in managed WSL even though the Windows package launcher clears that prefix from its own environment (`scripts/open-opencode-package.ps1:59-95`).

Safe observation: determine locally only whether the pane uses managed WSL and whether that one flag is true. Do not share environment contents.

### 5. Compaction-triggered indirect failure

Direct Task identity deletion is not supported by the inspected source. Compaction remains plausible only as an indirect trigger for:

- a child-route refresh/reconnect ordering issue;
- a model choosing `background` or a nonblank `task_id` after context reconstruction;
- current child origin moving before a completion receipt freezes;
- a live projection gap not represented by existing deterministic compaction coverage.

Compaction must be isolated from tab switching before any compaction repair is planned.

### 6. Hidden-tab synchronization or remount defect

Static source argues against a direct detach/reset mechanism, but current tests do not publish Task running activity and completion while the owning Zellij control is unmounted and then verify the specialized row after remount. This remains a real coverage gap, not a proven root cause.

### 7. Per-invocation child activity initialization failure

Runtime intentionally fails one activity subscription closed after malformed/conflicting child state. That can remove running/final secondary text. It does not explain `Tool — task:` first-line fallback and therefore is not the primary mechanism shown by the screenshot.

## Safe Operator Decision Tree

Always judge a newly invoked Task row. Historical rows after app restart are not decisive because Task presentation facts, activity state, and verified receipts are intentionally not persisted.

### Step 1: Classify one fresh generic row

Inspect locally and record only:

| Fact | Allowed observation |
| --- | --- |
| `background` | `true`, `false`, or absent |
| `task_id` | absent/blank or nonblank |
| Background output wording | present or absent |
| Execution target | Windows app-local or managed WSL |

Interpretation:

- `background=true` or background-start/update output: current foreground-only projection policy explains the row.
- `background=false|absent` plus nonblank `task_id`: resume/origin movement remains plausible.
- `background=false|absent` plus absent/blank `task_id`: explicit background and same-child reuse are excluded for that fresh row. If background-start/update output is also absent, promotion is less likely and exact child route/binding becomes the primary seam; current metadata or Task Truth remains definitive.

### Step 2: Separate same-runtime state from process restart

1. In a broken pane, use `/new` without restarting the app and invoke one fresh foreground Task.
2. Fully exit the app, relaunch the same portable build, create a new conversation, and invoke one fresh foreground Task before compaction or tab switching.

| Same-process `/new` | Full restart/new Task | Interpretation |
| --- | --- | --- |
| Generic | Specialized | Strong evidence for sticky runtime-instance state, including child-route support |
| Specialized | Specialized | Conversation-local origin/reuse/compaction association |
| Generic | Generic | Check background classification and execution target; route may repeatedly become unavailable |

### Step 3: Separate compaction from tab switching

Use clean sessions and fresh foreground Tasks:

1. Baseline: keep the workspace active and avoid compaction for one Task.
2. Compaction-only: keep the workspace active, compact, then invoke another fresh Task.
3. Tab-only: avoid compaction, observe an exact Task first line before leaving, switch away while it runs, then return.

Interpretation:

- Exact before leaving, generic after return: direct remount/projection invalidation evidence.
- Exact first line remains but secondary text disappears: hidden activity synchronization evidence, not lost Task authority.
- Generic before leaving: tab switching is excluded for that invocation.
- Baseline specialized and first post-compaction fresh Task generic: compaction-triggered route/origin work rises sharply.

## Existing Diagnostic Surfaces

- Portable Zellij SampleHost `Ctrl+Alt+Shift+D` diagnostics are useful for pane inventory, mount state, render churn, dispatcher delay, and process accumulation. They intentionally omit Task lifecycle, exact-origin, route, and projection rejection facts, so they cannot identify this failure by themselves.
- DebugHost `Copy Task Truth JSON` is the current decisive redacted diagnostic when the generic row reproduces there. It can distinguish binding-authority rejection, background rejection, child/source mismatch, status mismatch, and published-exact-versus-generic projection failure.
- If the issue is Zellij-only, the safe A/B decision tree above is the available no-code route. Adding Task Truth to portable SampleHost would be a separate explicitly promoted diagnostics task.

## Conditional Future Repair Routes

These are not current obligations and must not be implemented without a later explicit user request plus live evidence selecting one branch.

| Proven future mechanism | Narrow candidate route |
| --- | --- |
| Background Task behavior is the desired product gap | Define a background-job lifecycle/identity contract; do not reinterpret parent tool `Completed` as child completion |
| Per-session 404 poisoned route support | Distinguish route absence from parent-session absence/transient lookup and restore a bounded retry/reset rule |
| Same-child origin movement lost valid rows | Repair receipt/origin reconciliation for the exact invocation without matching by title/order |
| Hidden execution loses exact projection | Add the combined Zellij unmount/activity/completion/remount regression, then repair the first divergent runtime/control synchronization stage |
| Compaction directly reproduces the first divergence | Repair only the selected route/origin/projection seam; do not weaken exact Task authority |

Do not fabricate duration, infer child identity from description/order, expose raw child transcripts, or make generic rows appear exact without verified structural authority.

## Review Evidence

- Read-only root-cause investigation task: `session-id-0258`.
- Initial review ruled down tab detachment as the direct reset path and identified the missing combined hidden-Task/remount test.
- Continuation incorporated the portable-build correction and classified background, sticky route support, same-child origin movement, managed-WSL environment, compaction, and hidden-tab mechanisms.
- Reviewer verdict: `comprehensive-incomplete` because source reach is mapped but no live row classification or Task Truth capture identifies the mechanism actually occurring.

## Flat Done Ledger

- [x] Capture the operator's portable-build, new-conversation, tab-switching, compaction, and persistent-failure observations.
- [x] Record what generic `Tool — task:` wording proves and what it rules out.
- [x] Verify normal portable packaging republishes the app and stages the selected sidecar by default.
- [x] Trace Zellij tab detach/remount and control session synchronization.
- [x] Trace compaction nesting, Task replacement, child-route support, `/new`, background Task, and same-child origin behavior.
- [x] Rank hypotheses without promoting one unproved mechanism to current truth.
- [x] Define a safe no-code operator decision tree.
- [x] Record existing diagnostic limitations and conditional future repair branches.
- [x] Preserve the research in this dated plan and route it from `plans/README.md`.
- [x] Add and deterministically validate a Live Smoke stop-on-first-matching-row mode.
- [x] Commit the validated harness before any provider use.
- [x] Run the smallest baseline scout-Task reproduction and account conservatively for parent/child invocations.
- [x] Emulate one inactive-control detach/remount during an exact Task and retry within the remaining budget.
- [x] Emulate repeated target/idle switching during one exact Task and retry within the remaining budget.
- [ ] Run one explicitly background-scheduled Scout Task and stop on the first matching generic completed row.
- [x] Validate and independently review the dedicated authenticated-sidecar Live Smoke route before provider use.
- [ ] Stop all live work on the first matching completed generic Task row and report only reproduction basics.
- [ ] Obtain one fresh-row `background` / `task_id` classification from the operator.
- [ ] Compare same-process `/new` with a full process restart using newly invoked Tasks.
- [ ] Isolate active-tab/no-compaction, compaction-only, and hidden-tab-only cases if still needed.
- [ ] Obtain redacted Task Truth only if the issue reproduces in DebugHost or a later explicitly authorized diagnostic surface.
- [ ] Select an implementation branch only after a later explicit user instruction.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed evidence or decision | Bypass/fallback | Status | Next action |
| --- | --- | --- | --- | --- | --- |
| Fresh Task classification | Cannot distinguish expected background exclusion from exact-binding failure | Local observation of `background`, blank/nonblank `task_id`, and background output wording only | None; do not infer from screenshot text | Blocked on operator observation | Inspect one newly invoked generic row without sharing raw content |
| Sticky route hypothesis | Source mechanism is plausible but no 404/route-state evidence exists | Same-process `/new` versus full-restart result or Task Truth route facts | Visual persistence alone is not sufficient | Blocked on manual reproduction | Run the two-step comparison |
| Compaction versus tab switching | Both occurred near reported behavior | Controlled A/B sequence with fresh foreground Tasks | Do not attribute by timing alone | Blocked on manual reproduction | Run baseline, compaction-only, then tab-only |
| Portable Zellij Task Truth | Current hidden diagnostics omit exact Task binding/rejection facts | Reproduce in DebugHost or explicitly promote a safe SampleHost diagnostic extension | Existing `Ctrl+Alt+Shift+D` is supplemental only | Blocked / no implementation authorized | Prefer DebugHost only if it reproduces naturally |
| Product behavior decision | Background Task parity may be desired | Explicit human promotion after background classification is proven | Keep current foreground-only policy | Not requested | No action in this plan |
| Live provider use | Reproduction requires real parent/child model turns | User authorized up to 50 total LLM invocations | None; stop at first match | Authorized; conservatively 16 used, at least 34 remain | Validate the dedicated background-enabled route, then run one Scout Task |
| Dedicated sidecar security | Experimental flag must not weaken selected-artifact, loopback, state isolation, auth, or disposal guarantees | Live Smoke-only direct launch using existing resolver plus a one-use Runtime lease carrying generated credentials, provenance, and liveness | Do not alter Runtime's inherited-environment scrub or use an unauthenticated endpoint | Resolved / targeted-verified | Run the one authorized background Scout reproduction |
| Live Smoke harness | Immediate stop and inactive-workspace emulation require mechanical row detection, cancellation, and same-instance remount | Live Smoke-only code/tests/docs changes are explicitly authorized | Do not alter product presentation or acceptance behavior | Resolved | Immediate stop `64fbc4c`; detach/remount `24ffe73`; repeated cycles `d1f2f87`; each validated and committed before provider use |
| Product implementation | Current request excludes diagnosis and repair | Later explicit implementation prompt after reproduction | None | Blocked by scope | Reproduce and stop |

## Validation Record

- Source inspection: passed for the cited current tree.
- Independent read-only root-cause coverage: completed with `comprehensive-incomplete` verdict.
- Product code and public contracts: unchanged; no product repair is included.
- Final focused Live Smoke tests: passed, 20/20 with a truly token-ignoring abort task returning within the bound.
- Live Smoke project build: passed with 0 warnings and 0 errors.
- Full solution build: passed with 0 warnings and 0 errors; the selected current-RID sidecar was ensured through the repository build route.
- Immediate-stop canonical fast suite: passed, 2,293 tests with four Windows-only skips.
- Detach/remount canonical fast suite: passed, 2,295 tests with four Windows-only skips.
- Repeated-switch canonical fast suite: passed, 2,296 tests with four Windows-only skips.
- Dedicated background-sidecar canonical fast suite: passed, 2,297 tests with four Windows-only skips.
- Security-remediated dedicated-route canonical fast suite: passed, 2,300 tests with four Windows-only skips.
- Final abort-boundary canonical fast suite was attempted twice. Each run passed 2,299 tests with four Windows-only skips and hit one unrelated Avalonia.Headless thread-ownership failure in a different untouched project: `BrowseWslWorkspaceKeepsExistingFieldsWhenPickerResultIsNotUsable` first, then `ControlRendersReadOnlyTaskProgressWhenCapabilityIsEnabled`. Their exact reruns passed 4/4 and 1/1 respectively. No Live Smoke test or touched security/lifecycle path failed.
- CLI help smoke: passed and lists the explicit `--stop-on-generic-task` flag.
- Pre-provider harness candidate: committed as `64fbc4c` (`test: stop live smoke on generic Task row`).
- Pre-provider detach/remount candidate: committed as `24ffe73` (`test: emulate hidden Task control lifecycle`).
- Pre-provider repeated-switch candidate: committed as `d1f2f87` (`test: repeat control remounts during live Task`).
- Portable SampleHost reproduction: not run; this pass uses the explicitly authorized headless Live Smoke path.
- Manual UI validation: not run.
- Live Smoke mounted-control baseline: passed operationally; one exact Scout Task completed with `1 toolcall · 3.7s` and did not reproduce the generic row.
- Live Smoke single inactive-control cycle: passed operationally; the target detached during the Task, remounted after completion with `1 toolcall · 3.2s`, and did not reproduce the generic row.
- Live Smoke repeated-switch reproduction: passed operationally; twelve actual control switches occurred and the row completed with `1 toolcall · 4.0s`, without reproducing the generic row.
- Live Smoke background request through normal launch: passed operationally but remained foreground because the feature flag was intentionally scrubbed; row completed with `1 toolcall · 3.7s`.
- Live Smoke dedicated background-enabled route and reproduction: pending validation/review.

### Dedicated Route Review

- Comprehensive security/lifecycle review `session-id-0245` on provisional commit `0395b1a` found three P1 blockers: injected clients bypassed Runtime lease liveness/redaction authority, cancellation/cleanup were not bounded strongly enough to preserve immediate-stop evidence, and tests overstated dedicated-route proof.
- Accepted remediation: supply the dedicated process through a one-use Live Smoke lease provider with credentials/provenance/liveness, bound abort and all post-trigger cleanup with process termination first, retain reproduction status despite cleanup failures, and add deterministic lease/abort/faulted-cleanup tests.
- Targeted re-review sequence completed through the same informed reviewer session below.
- First targeted re-review on `c7cc929` returned `targeted-failed`: lease security and cleanup ordering were resolved, but abort timeout still relied on cancellation cooperation. Accepted fix bounds the abort task itself and replaces the cooperative delay test with a token-ignoring task.
- Second targeted re-review on `7716b42` found no P0/P1 and one P2 race where a task faulting between timeout and the completion check could skip late-fault observation. The accepted fix attaches the observer whenever an abort task was created.
- Final targeted re-review on `b497442` returned `targeted-verified` with no P0-P2 findings and explicitly authorized the single provider reproduction run.

## Current Next Action

Submit one authorized background Scout prompt through the targeted-verified dedicated selected-sidecar route. If the completed generic Task row appears, abort immediately and report the minimal reproduction sequence without diagnosis.
