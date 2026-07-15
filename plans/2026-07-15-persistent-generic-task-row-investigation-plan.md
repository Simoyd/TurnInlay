# Persistent Generic Task-Row Investigation

Date: 2026-07-15

Status: Research checkpoint; implementation is not authorized

## Goal

Preserve the current evidence and diagnosis for portable Zellij SampleHost conversations whose Task rows render persistently as generic tool rows without child activity or elapsed time. This plan is a durable investigation handoff, not approval to change product behavior, sidecar behavior, diagnostics, tests, or UI.

## Operator Report

- The operator builds with `scripts/package-zellij-samplehost-portable.cmd` / `scripts/package-zellij-samplehost-portable.ps1`, fully closes the prior app, and runs the newly built portable executable.
- Other current UI/product changes are visible, so a stale SampleHost executable is not a useful default explanation.
- The issue can occur in a new conversation while workspace tabs are switched repeatedly and work continues in an inactive workspace.
- Compaction may also occur near the failure, so tab detachment, hidden execution, and compaction have not yet been separated experimentally.
- Once a conversation appears broken, later Task rows appear to remain broken.
- Representative visible grammar is `Tool — task: <description> — Running|Completed`, with no second line containing child tool activity, tool count, or duration.
- The operator expects the established two-line Task presentation and requested investigation/advice only. No implementation is authorized in this scope.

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
| Implementation | User explicitly requested advice/research preservation only | Later explicit implementation prompt | None | Blocked by scope | Preserve plan and stop |

## Validation Record

- Source inspection: passed for the cited current tree.
- Independent read-only root-cause coverage: completed with `comprehensive-incomplete` verdict.
- Product build/tests: not applicable; this plan changes no product, contract, build, script, runtime, test, or UI behavior.
- Live portable reproduction: not run by the agent; operator-owned evidence is recorded above.
- Manual UI validation: not run.

## Current Next Action

Preserve this checkpoint without implementation. The smallest decisive operator observation is one newly invoked generic Task row's safe `background` and blank/nonblank `task_id` classification, followed—only if it is foreground/fresh—by same-process `/new` versus a full process restart.
