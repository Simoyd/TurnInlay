# Persistent Generic Task-Row Investigation

Date: 2026-07-15

Status: Historical broad investigation; current root-cause routing is `plans/2026-07-15-session-local-task-binding-failure-handoff.md`

Current routing note: the later correctly parented pong reproduction supersedes this file as the active diagnosis route. Preserve this file for earlier Live Smoke and lookalike evidence, but do not use its Day Trading cross-parent resume or Windows-managed-WSL narrowing as the current root-cause direction.

## Goal

Preserve the evidence and complete the corrected diagnosis for portable Zellij SampleHost conversations whose Task rows render persistently as generic tool rows without child activity or elapsed time. The earlier Live Smoke work proved that upstream experimental `background=true` can create the same visible row, but the operator clarified that “background” means a normal foreground Task continuing while its SampleHost workspace tab is inactive. The experimental-background run is therefore a ruled-out lookalike unless actual incident metadata later proves otherwise. Current authorization covers Live Smoke-only harness changes and up to 50 newly submitted provider prompts to reproduce the real inactive-workspace lifecycle. Product, sidecar, control, runtime, SampleHost, or launcher repair remains unauthorized.

## Corrected Problem Statement And Authorization

- “Background workspace” means the SampleHost removes the inactive tab's existing `OpenCodeControl` from the rendered pane tree while its normal session continues running.
- It does not mean the upstream Task tool's experimental `background=true` mode.
- Use normal product launch policy with experimental background subagents disabled.
- Emulate the real SampleHost pane lifecycle in Live Smoke: detach the target control from a pane `Border`, remove that pane host from the persistent pane grid, mount another workspace's host/control, then recreate a target placeholder host and asynchronously remount the same target control instance.
- Submit at most 50 new parent prompts. Stop immediately on the first completed generic Task row without an activity summary and preserve the ignored local evidence.
- Start with one normal foreground Scout Task, switch away only after exact Task activation, perform bounded target/idle workspace cycles, leave the target inactive through completion, then return.
- Keep a second normal runtime session attached to the alternate workspace control so both controls have the same shared-sidecar/session topology as SampleHost tabs; submit no prompt to that alternate session.
- For the concurrent-activity narrowing only, accept one explicit alternate-workspace prompt, verify its exact run target independently, submit it once, and record it in the provider-prompt ledger and sensitive ignored evidence.
- If tab-only execution stays healthy, isolate compaction separately; do not combine it with the first reproduction attempt.
- For compaction isolation, submit one explicit setup prompt while mounted, wait for terminal ready, execute the normal Compact runtime action, capture the compacted state, then submit the foreground inactive-workspace observation prompt in that same target session.
- Do not use `--enable-background-subagents` in this corrected pass.

### Corrected Provider Prompt Ledger

- Authorized: 50 newly submitted parent prompts.
- Used: 10 submitted parent prompts plus one completed provider-backed compaction action.
- Remaining: 40 submitted parent prompts.
- First corrected run: one normal foreground Scout Task, six requested remount cycles producing twelve SampleHost-style workspace switches, target left inactive through completion, then remounted. Result was healthy: `Scout Task — Check top-level AGENTS — Completed` with `↳ 1 toolcall · 3.5s`, one exact lifecycle, one bound Task, and a 3,526 ms final summary (`artifacts/live-smoke/20260715-203516554-8f13f2b1`).
- First-run limitation: the alternate workspace control was host-managed but had no runtime session. The next harness candidate attaches a second normal shared-sidecar runtime session to that control without submitting another prompt.
- Second corrected run: both workspace controls had normal shared-sidecar runtime sessions; six requested cycles produced fourteen switches. Result remained healthy with exact foreground origin and `↳ 1 toolcall · 4.0s` (`artifacts/live-smoke/20260715-204753317-033d7475`).
- Second-run limitation: the harness remounted the target as soon as the first child Task completed. The next candidate remains inactive until the whole parent turn finishes so later Task rows can be created, run, and complete while detached.
- Third corrected run: the target stayed inactive for the entire parent turn while three sequential foreground Scout Tasks ran; the second and third rows were created and completed while detached. Remount published three exact foreground lifecycles, three bound Tasks, and final one-tool summaries of 4,351 ms, 4,470 ms, and 4,936 ms. No generic row appeared (`artifacts/live-smoke/20260715-205316692-dc9d6253`).
- Third-run limitation: only the target session had provider activity. The next distinct candidate submits an explicitly supplied prompt to the alternate live workspace session so both controls and shared-sidecar parent sessions are active during switching.
- Fourth corrected run: target and alternate parent prompts ran concurrently, creating three and two foreground Scout Tasks respectively, while the harness performed twenty-two SampleHost-style workspace switches. The target remounted with three exact foreground lifecycles and final summaries of 5,389 ms, 10,274 ms, and 8,414 ms; no generic row appeared (`artifacts/live-smoke/20260715-210037579-52319483`).
- Tab-only reproduction is saturated across one/three target Tasks, one/two active parent sessions, Tasks born while detached, full-turn detachment, and 12/14/22 switches. The next distinct candidate isolates the operator-reported compaction factor with one setup prompt, one manual compaction action, and one foreground inactive-workspace observation prompt in the same target session.
- First compaction-sequence attempt was inconclusive before compaction: the setup Scout requested approval for `external_directory /*`, remained in `waitingForTool`, and timed out after 600 seconds. One setup parent prompt was submitted; compaction and the observation prompt were not reached (`artifacts/live-smoke/20260715-210810060-f0e57ef5`). No approval was granted or bypassed. Retry with exact authorized in-workspace file paths and explicit no-glob/no-other-path constraints.
- Successful compaction sequence: two foreground setup Tasks completed while mounted, the normal Compact action completed, and three new foreground Tasks ran while the target stayed inactive through its full turn. Remount retained the compaction summary plus five exact lifecycles/bound Tasks with final durations of 5,290 ms, 4,391 ms, 3,343 ms, 11,593 ms, and 7,391 ms; no generic row appeared (`artifacts/live-smoke/20260715-211938405-84cf1bd0`).
- Compaction plus inactive-workspace execution is healthy in this bounded sequence. The next distinct candidate tests same-child resume (`task_id`) while inactive because moving one child's current `taskOrigin` can affect prior invocation binding differently from unrelated fresh child sessions.
- Same-child resume sequence: one new foreground Scout Task completed, then the parent resumed that exact child with a nonblank `task_id` while the workspace remained inactive. Remount retained two exact bound Tasks with 3,574 ms and 2,948 ms summaries after fourteen switches; no generic row appeared (`artifacts/live-smoke/20260715-212152760-1e876989`).
- High-churn sequence: ten sequential fresh foreground Scout Tasks completed while the target stayed inactive, with twenty requested remount cycles producing forty-two switches. Remount retained ten exact foreground lifecycles/bindings and ten final summaries between 3,104 ms and 8,295 ms; no generic row appeared (`artifacts/live-smoke/20260715-212328085-3ab04192`).
- The corrected Linux current-RID selected-sidecar path is saturated across fresh/resumed Tasks, one/ten Tasks per turn, one/two active parent sessions, Tasks born while detached, full-turn detachment, compaction, and 12-42 switches. The remaining incident-specific topology difference is the Windows portable managed-WSL route. Repo policy makes that an explicitly authorized manual/operator launch, and this WSL-hosted Live Smoke process cannot acquire the Windows-owned managed-WSL route because Runtime resolves `%SystemRoot%\\System32\\wsl.exe` rather than ambient or Linux-side WSL access.

## Diagnostic Follow-up Authorization

- Scope: complete the causal trace and recommend the narrow correct repair; do not implement product behavior.
- Additional provider-prompt budget: 30 submitted prompts.
- Used: one mixed background-then-foreground prompt.
- Remaining: 29 submitted prompts. No further provider use is needed because the mixed run and source trace are conclusive for the reproduced mechanism.
- Required distinction: proving the background-row mechanism does not by itself prove how the operator's portable managed-WSL launch enabled the experimental background schema.

Supersession note: this section records the earlier lookalike investigation. The corrected authorization above now governs active reproduction work.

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

After the dedicated background-enabled reproduction:

- Conservatively used: 4 more LLM invocations; 20 cumulative under the original budget, at least 30 remaining.
- Result: the exact completed generic row reproduced; immediate-stop preserved `artifacts/live-smoke/20260715-190940448-b9dd00ab`.
- The later diagnostic follow-up created a separate 30-submitted-prompt budget. One mixed background/foreground prompt was used from that budget; 29 remain.

## UI Affordance Precedent Brief

- **Comparable/local precedent:** Zellij SampleHost removes inactive pane controls from their `Panel`, `Decorator`, or `ContentControl` parent while preserving each control/session instance; DebugHost has a same-instance detach/remount probe.
- **Icons/chrome:** none. No icon candidate, glyph, tab, button, row, tooltip, or control slot is added; invented chrome is rejected because this is headless instrumentation rather than a host UI feature.
- **Constraints:** preserve the exact target `OpenCodeControl` and session, leave session synchronization active while detached, use an idle host-managed control as the temporarily visible workspace, and make no product/control/runtime behavior change.
- **Recommended pattern:** keep one persistent root/pane grid, host each workspace control under a pane `Border`, and emulate `CommitRenderPlaceholders(...)`: detach the inactive control, remove/prune its pane host, mount the other workspace host/control, then create a new target placeholder host and asynchronously reattach the same target control after the workspace becomes active again.
- **Rejected alternatives:** direct `Window.Content` replacement, a new fake session, product-level tab API, hidden visibility toggle, or synthetic Task data would not faithfully exercise the SampleHost pane-host pruning and placeholder/hydration path.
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

## Verified Experimental-Background Lookalike

The bounded selected-sidecar run reproduced the exact visible symptom without tab switching or compaction:

```text
Tool — task: Check top-level AGENTS — Completed
```

The matching frame had one capability child session, zero `OpenCodeChildTaskLifecycle` values, zero activity summaries, and zero bound Tasks (`artifacts/live-smoke/20260715-190940448-b9dd00ab/evidence.json`, frame 7). The causal chain is complete:

1. Upstream accepts `background=true` only when `OPENCODE_EXPERIMENTAL_BACKGROUND_SUBAGENTS` enables the experimental schema (`upstream/opencode/packages/opencode/src/effect/runtime-flags.ts:10-14`, `43`; `upstream/opencode/packages/opencode/src/tool/task.ts:56-61`, `123-128`, `372-379`).
2. The Task tool writes `taskOrigin.background=true`, starts the child asynchronously, and returns a parent tool result immediately with `Background task started` while the embedded child state is still running (`task.ts:185-207`, `295-329`). The parent tool invocation therefore becomes `Completed`; that status means scheduling returned, not that the child finished.
3. Runtime deliberately rejects background origin and metadata from exact and inferred Task lifecycle projection (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.ProtocolParsing.cs:348-386`; `OpenCodeRuntimeSession.cs:12632-12648`, `12848-12898`). Child activity and verified completion acquisition are likewise foreground-only (`OpenCodeRuntimeSession.ChildTaskAcquisition.cs:97-157`).
4. Controls independently reject background lifecycle/input (`src/OpenCodeAvalonia.Controls/OpenCodeSessionBoundTaskEligibility.cs:88-101`, `197-202`). With no usable bound Task, `OpenCodeToolPresentation` falls back to generic wording and cannot attach the child summary (`OpenCodeToolPresentation.cs:95-160`, `242-257`).
5. Upstream later injects child completion as a separate synthetic parent message instead of updating the original Task row (`task.ts:238-275`), so the original generic `Completed` row persists.

No tab-remount, compaction, stale artifact, route poisoning, or activity-only defect is required to explain this experimental-background row. That statement applies only to the deliberately enabled lookalike run, not to the operator's naturally occurring portable SampleHost incident.

## Mixed-Run Non-Poisoning Proof

The follow-up mixed run submitted one background Scout Task and then one foreground Scout Task in the same runtime (`artifacts/live-smoke/20260715-192332173-ba0e55a0/evidence.json`):

- The background row remained `Tool — task: Check top-level AGENTS — Completed`, with no lifecycle, binding, or summary.
- The immediately following foreground row became `Scout Task — Check top-level README — Completed` with `↳ 1 toolcall · 4.6s`.
- Diagnostics repeatedly showed no authoritative child for the background row while the foreground row acquired an exact authoritative child and final 4,680 ms summary.
- The background completion appeared separately as a synthetic parent message while its original row remained generic.

This rejects sticky runtime/session poisoning as a necessary cause of the deliberately enabled experimental-background lookalike and shows that run was row-local classification. It does not diagnose the operator's inactive-workspace incident or prove that a separate foreground route/projection defect cannot produce similar wording.

## Portable Managed-WSL Trigger Assessment

The earlier investigation found a real post-login environment-scrub asymmetry, but the operator reports never enabling background subagents and the portable build script does not set either experimental flag:

- Direct current-RID launch removes named unsupported variables and every `OPENCODE_EXPERIMENTAL_*` variable (`src/OpenCodeAvalonia.Runtime/OpenCodeSidecarConnectionSecurity.cs:56-93`, `175-184`, `260-271`).
- Managed WSL first allowlists the Windows host environment, then invokes `/bin/sh -lc` (`OpenCodeSidecarConnectionSecurity.cs:186-258`; `OpenCodeManagedWslRunnerSupervisor.cs:63`, `76-81`). A distro login profile can therefore export new variables after the Windows allowlist.
- The in-distro runner cleanup unsets broad `OPENCODE_EXPERIMENTAL` but not variables with the `OPENCODE_EXPERIMENTAL_*` prefix before launching the selected sidecar (`OpenCodeManagedWslRunnerSupervisor.cs:178-209`, `239`). Probe/install/version scripts and the manual WSL launcher have the same exact-list gap (`OpenCodeManagedWslSidecarProvisioner.cs:72-85`, `216-220`; `tools/OpenCodeAvalonia.OpenCodeLauncher/Program.cs:97-113`, `217-255`).
- Upstream reads `OPENCODE_EXPERIMENTAL_BACKGROUND_SUBAGENTS` independently, so a login source that exports that specific variable can expose background Task input even when broad `OPENCODE_EXPERIMENTAL` is absent.

The Windows environment is not the leak: it is cleared. A distro login profile remains a technically possible reintroduction point, but no user profile or environment contents were inspected and no incident evidence selected this route. Treat it as an unrelated hardening observation, not the current root cause.

## Superseded Lookalike Repair Recommendation

The recommendations below apply only if experimental background subagents are intentionally addressed later. They are not selected implementation work for the corrected inactive-workspace incident.

### Priority 1: stop unintended background enablement

If background Task parity is not product policy, a future hardening task could make every managed-WSL post-login cleanup remove all `OPENCODE_EXPERIMENTAL_*` variables, matching direct launch. Apply the same policy to final runner, probe/install/version paths, and the manual WSL launcher without discarding required login environment such as provider credentials, `HOME`, XDG defaults, or tool `PATH`.

Required implementation proof would include deterministic generated-shell tests for the known background flag plus an arbitrary experimental-prefix variable, the canonical fast suite, selected-sidecar schema proof that `background` is omitted, and the documented Windows-host `Risk=RuntimeWslLifecycle` route. Those changes and validations are future implementation scope, not part of this diagnostic pass.

### Priority 2: treat intentional background presentation as a separate product slice

A Controls-only wording fallback would be misleading because it would still show the parent scheduling result as child completion. Merely removing Runtime exclusions would also be incorrect because foreground completion acquisition would freeze partial child state as soon as scheduling returned.

Honest background support requires:

- separate dispatch/scheduling status from child execution status (`Queued|Running|Completed|Error|Cancelled|Unknown` or an equivalent explicit contract);
- valid exact background identity without weakening ambiguity/source checks;
- per-invocation parent/message/call, child-session, child-turn, job, and revision identity rather than description/order matching;
- running activity and duration derived from the exact child turn, not the parent tool status or whole reused child session;
- child navigation only while exact ownership remains current;
- terminal per-invocation receipts so later `taskOrigin` movement cannot rewrite prior rows;
- explicit promotion and extension semantics, including the current mismatch where promotion updates parent metadata while child `taskOrigin` may retain its prior mode;
- structured terminal updates carrying exact invocation identity instead of relying only on the current synthetic completion text; and
- `Unknown`/orphaned recovery after process-local background registry loss rather than fabricated `Completed` status.

Existing foreground `TaskStarted`/`TaskFinished` events can remain foreground-only unless hosts need a distinct background contract. Presentation should add an explicit background mode label only after child execution state is modeled, for example `Scout Task (background) — <description> — Running|Completed`, preserving current exact navigation, summary, automation, disclosure, and host-boundary rules.

## Ranked Candidate Mechanisms

The rankings below preserve the pre-reproduction hypothesis record. The later live evidence selected background classification for the reproduced mechanism as documented above; the other entries remain possible explanations only for distinct future reproductions with different row facts.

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
- Final independent root-cause/recommendation review: `session-id-0244`.
- Final reviewer verdict: `comprehensive-complete`; the reproduced background-classification chain is verified, the mixed run excludes sticky poisoning as necessary for this mechanism, and managed-WSL experimental-prefix leakage is a statically credible but operator-unconfirmed trigger.
- Final review found no P0. It classified the scheduling-versus-child-status conflation and managed-WSL post-login scrub gap as P1, and process-local background-registry recovery limits as P2.
- Scope correction after review: the reviewer verified only the deliberately enabled experimental-background lookalike. The operator clarified that the real incident concerns a normal foreground Task while its SampleHost workspace control is inactive. No review verdict currently diagnoses that incident.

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
- [x] Run one explicitly background-scheduled Scout Task and stop on the first matching generic completed row.
- [x] Validate and independently review the dedicated authenticated-sidecar Live Smoke route before provider use.
- [x] Stop the initial live work on the first matching completed generic Task row and preserve the ignored evidence.
- [x] Use the later diagnostic authorization for one mixed background/foreground run and preserve the ignored evidence.
- [x] Prove the reproduced mechanism is row-local rather than sticky runtime/session poisoning.
- [x] Trace background scheduling metadata through upstream, Runtime, Controls, and presentation fallback.
- [x] Verify the managed-WSL post-login experimental-prefix scrub gap statically without inspecting user environment.
- [x] Define separate narrow recommendations for unintended enablement and intentional background parity.
- [x] Obtain a final independent comprehensive root-cause/recommendation review.
- [x] Classify operator `background` / `task_id` observation as unnecessary for the reproduced Live Smoke mechanism; retain it only if the exact historical portable incident must be attributed.
- [x] Classify same-process `/new`, full restart, compaction-only, and tab-only comparisons as unnecessary for this reproduced mechanism after the mixed run; retain them only for a future foreground-classified generic row.
- [x] Classify DebugHost Task Truth as unnecessary for this reproduced mechanism; retain it only for a future row whose background classification is absent or ambiguous.
- [x] Correct the durable record so experimental background is a ruled-out lookalike rather than the operator-incident diagnosis.
- [x] Identify the fidelity gap between direct `Window.Content` replacement and SampleHost pane-host pruning plus placeholder/hydration.
- [x] Implement and deterministically validate faithful inactive-workspace pane-host lifecycle emulation in Live Smoke.
- [x] Commit the corrected harness before new provider use (`0e80da8`).
- [x] Run the smallest normal foreground inactive-workspace reproduction under the new 50-prompt budget.
- [x] Saturate the corrected Linux selected-sidecar path with dual active sessions, full-turn detachment, compaction, same-child resume, and a ten-Task high-churn turn.
- [x] Stop on the first exact generic-row match or document healthy evidence before any next narrowing; no corrected-path match occurred.
- [ ] Obtain a user decision between an explicitly authorized Windows managed-WSL manual/operator reproduction route and fresh redacted facts from an actual newly generic row.
- [ ] Select an implementation branch only after a later explicit user instruction.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed evidence or decision | Bypass/fallback | Status | Next action |
| --- | --- | --- | --- | --- | --- |
| Exact historical operator trigger | Experimental Live Smoke proves only a lookalike mechanism | Reproduce a normal foreground Task through faithful inactive-workspace control lifecycle | Do not attribute from similar screenshot wording | Corrected Linux path saturated without reproduction | Decide whether to run the remaining Windows managed-WSL/operator route or capture a fresh row's redacted facts |
| Sticky route hypothesis | A distinct foreground-classified generic row could still have another cause | Same-process `/new` versus full restart or Task Truth route facts | Do not generalize this background diagnosis to all possible rows | Deferred / not needed for reproduced mechanism | Reopen only if a fresh generic row has background absent/false |
| Compaction versus tab switching | Both occurred near the historical report | Controlled A/B sequence with fresh foreground Tasks | Do not attribute by timing alone | Deferred / ruled unnecessary for reproduced mechanism | Reopen only for a foreground-classified reproduction |
| Portable Zellij Task Truth | Current hidden diagnostics omit exact Task binding/rejection facts | Reproduce in DebugHost or explicitly promote a safe SampleHost diagnostic extension | Existing `Ctrl+Alt+Shift+D` is supplemental only | Deferred / unnecessary for current mechanism | No action unless future evidence disagrees |
| Product behavior decision | The actual inactive-workspace divergence is not yet known | First divergent Runtime/Controls/rendering evidence from a normal foreground Task | Do not select a repair before reproduction | Blocked on corrected reproduction | Await Windows managed-WSL/operator evidence decision |
| Additional live provider use | Further prompts no longer improve confidence in the selected mechanism | Later user authorized 30 additional submitted prompts | Preserve remaining budget; use source/evidence instead | Resolved; one used, 29 remain | No further provider use |
| Dedicated sidecar security | Experimental flag must not weaken selected-artifact, loopback, state isolation, auth, or disposal guarantees | Live Smoke-only direct launch using existing resolver plus a one-use Runtime lease carrying generated credentials, provenance, and liveness | Do not alter Runtime's inherited-environment scrub or use an unauthenticated endpoint | Resolved / targeted-verified and exercised | No further provider use |
| Live Smoke harness | Immediate stop and inactive-workspace emulation require mechanical row detection, cancellation, and same-instance remount | Live Smoke-only code/tests/docs changes are explicitly authorized | Do not alter product presentation or acceptance behavior | Resolved | Immediate stop `64fbc4c`; detach/remount `24ffe73`; repeated cycles `d1f2f87`; each validated and committed before provider use |
| Product implementation | Current request authorizes harness work and reproduction but excludes product repair | Later explicit implementation prompt after the corrected mechanism is proven | None | Blocked by scope | Stop after durable reproduction/diagnostic handoff |
| First compaction setup approval | Model attempted `external_directory /*` despite a read-only workspace check | Retry with exact `/home/operator/source/repos/chat/AGENTS.md` reads and explicit prohibition on globbing/other paths | Do not auto-approve or widen filesystem access | Bypassed safely by narrower prompt; first attempt timed out | Retry once with exact path |
| Windows managed-WSL reproduction | Remaining topology is Windows-host-owned and repo policy forbids agent-run app/UI launches without exact authorization | Explicit authorization for the exact Windows managed-WSL Live Smoke/manual route plus distro/workspace inputs, or fresh redacted row facts from the operator | Do not emulate Windows managed WSL from the Linux current-RID route or inspect private environment/profile contents | Blocked on user decision | Ask one targeted route question |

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
- Live Smoke dedicated background-enabled route: passed deterministic validation and targeted security/lifecycle review before provider use.
- Live Smoke dedicated background reproduction: passed; exact generic completed row reproduced with one capability child, zero lifecycles, zero summaries, and zero bound Tasks in `artifacts/live-smoke/20260715-190940448-b9dd00ab`.
- Live Smoke mixed background/foreground comparison: passed; background row remained generic while the same-runtime foreground row projected exactly with one tool call and 4,680 ms in `artifacts/live-smoke/20260715-192332173-ba0e55a0`.
- Final diagnostic source trace: passed for selected upstream, Runtime, Core, Controls, managed-WSL runner/probe/launcher, and existing exclusion tests.
- Final independent root-cause/recommendation review: passed with `comprehensive-complete` verdict (`session-id-0244`).
- Product build/tests for the final diagnostic-only plan update: not applicable; no product, contract, build, test, runtime, sidecar, or launcher behavior changed.
- Manual portable UI validation: not run; operator-specific managed-WSL profile enablement remains unconfirmed.
- Corrected inactive-workspace harness focused tests: passed, 20/20. The lifecycle test proves the persistent root, target-control detachment, old pane-host pruning, idle-host hydration, new target-host creation, and same target-control remount.
- Corrected inactive-workspace pre-provider canonical fast suite: passed, 2,300 tests with four Windows-only skips.
- Corrected inactive-workspace pre-provider harness candidate: committed as `0e80da8` (`test: emulate SampleHost inactive workspace lifecycle`).
- Dual-session alternate-workspace harness focused tests: passed, 20/20.
- Dual-session alternate-workspace canonical fast suite: passed, 2,300 tests with four Windows-only skips.
- Parent-terminal inactive-workspace harness focused tests: passed, 20/20.
- Parent-terminal inactive-workspace canonical fast suite: passed, 2,300 tests with four Windows-only skips.
- Concurrent-workspace prompt parsing focused tests: passed, 21/21.
- Concurrent-workspace prompt canonical fast suite: passed, 2,301 tests with four Windows-only skips.
- Compaction-sequence harness focused tests: passed, 22/22.
- Compaction-sequence canonical fast suite: failed one untouched Runtime concurrency test after 2,300 passes and four Windows-only skips: `StartingNewConversationRejectsActivityEventAlreadyWaitingForStateLock` expected zero late activity events and observed one. The exact test rerun passed 1/1. No Live Smoke test failed.
- First compaction-sequence live attempt: timed out after 600 seconds in setup because an `external_directory /*` approval remained pending; compaction and corrected observation were not run.
- Successful compaction-sequence live retry: passed operationally; compaction completed and all five pre/post-compaction foreground Tasks remained exact with final summaries after fourteen workspace switches.
- Same-child-resume live run: passed operationally; both exact invocations retained bindings and final summaries after fourteen switches.
- Ten-Task high-churn live run: passed operationally; all ten fresh foreground Tasks retained exact bindings and final summaries after forty-two switches.

### Dedicated Route Review

- Comprehensive security/lifecycle review `session-id-0245` on provisional commit `0395b1a` found three P1 blockers: injected clients bypassed Runtime lease liveness/redaction authority, cancellation/cleanup were not bounded strongly enough to preserve immediate-stop evidence, and tests overstated dedicated-route proof.
- Accepted remediation: supply the dedicated process through a one-use Live Smoke lease provider with credentials/provenance/liveness, bound abort and all post-trigger cleanup with process termination first, retain reproduction status despite cleanup failures, and add deterministic lease/abort/faulted-cleanup tests.
- Targeted re-review sequence completed through the same informed reviewer session below.
- First targeted re-review on `c7cc929` returned `targeted-failed`: lease security and cleanup ordering were resolved, but abort timeout still relied on cancellation cooperation. Accepted fix bounds the abort task itself and replaces the cooperative delay test with a token-ignoring task.
- Second targeted re-review on `7716b42` found no P0/P1 and one P2 race where a task faulting between timeout and the completion check could skip late-fault observation. The accepted fix attaches the observer whenever an abort task was created.
- Final targeted re-review on `b497442` returned `targeted-verified` with no P0-P2 findings and explicitly authorized the single provider reproduction run.

## Current Next Action

Follow `plans/2026-07-15-session-local-task-binding-failure-handoff.md`: review the pane-local process-state theories and build an automated deterministic reproducer for the correctly parented completed pong child before selecting any repair.
