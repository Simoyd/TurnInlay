# Cleanup Readiness And Lockdown Plan

Date: 2026-05-01

Branch: `ai/cleanup-readiness-plan`

Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-cleanup-readiness-plan`

Status: Wave 1 initial packages are implemented and validated, but Wave 1 closure is incomplete pending W1E-W1G below; later waves pending.

## Purpose

This plan turns the 2026-05-01 cleanup/readiness audit into a structured, agent-dispatchable implementation program. The goal is to make the repo clean and locked down before any later move from the current one-control debug/proof host toward a fuller sample layout host.

The cleanup target is current code/design quality, API discipline, capability truth, sample/debug boundary clarity, and validation posture. This plan does not design the next host.

## Non-Goals

- Do not design or implement a new sample layout host.
- Do not create `samples/OpenCodeAvalonia.SampleOrchestration` or its tests unless a later current plan explicitly promotes that work.
- Do not add host tool override/control, host slash command execution, a host command provider, or an embedded terminal.
- Do not claim release-grade sidecar distribution, package-managed sidecar acquisition, multi-RID sidecar support, stable `1.0` API compatibility, or formal accessibility validation.
- Do not rewrite historical plans wholesale; add targeted supersession notes only when old current-routed text is hazardous.
- Do not port upstream TUI/app-shell logic into the Avalonia control.

## Current Evidence

This plan began from two read-only xhigh-intent investigation waves and now also records post-implementation read-only Wave 1 closure reviews. The investigation agents did not mutate files, fetch, restore, build, test, initialize submodules, commit, or clean up worktrees.

| Wave | Lane | Task id | Scope | Result summary |
| --- | --- | --- | --- | --- |
| 1 | API surface lane | `session-id-1178` | Core/control public surface | Found public future-only command/navigation/list/selection/staged/model/helper surfaces and docs classification gaps. |
| 1 | Runtime seam lane | `session-id-1177` | Runtime capability and sidecar seams | Found optimistic visible-context/runtime-action capabilities, recall discovery mismatch, stale runtime-cache tests, and the `OpenCodeRuntimeSession` knot. |
| 1 | Control compaction lane | `session-id-1176` | Control/transcript cleanup | Found dead `CompactionEvent` residue, projection/XAML/test monoliths, diagnostics coupling, and non-virtualized transcript risk. |
| 1 | Sample docs lane | `session-id-1175` | Sample/debug host and docs | Found machine-specific sample defaults, diagnostics wording/exposure issues, stale plan routing, deferred path hazards, and placeholder files. |
| 2 | API work packages | `session-id-1174` | API implementation packaging | Produced command-surface, dead-member, list-method, helper-lockdown, and preview-classification packages. |
| 2 | Runtime work packages | `session-id-1173` | Runtime implementation packaging | Produced sidecar cleanup, route latch, recall, command/action resolver, snapshot, event replay, descriptor, and runtime split packages. |
| 2 | Control work packages | `session-id-1172` | Control implementation packaging | Produced preflight, compaction-event removal, test split, projection split, partial split, diagnostics isolation, virtualization, and XAML extraction packages. |
| 2 | Sample docs packages | `session-id-1171` | Sample/docs implementation packaging | Produced sample startup, diagnostics, visible-context fallback, docs-routing, and `.gitkeep` cleanup packages. |
| Wave 1 closure | Gap review | `session-id-1170` | Read-only Wave 1 implementation gap analysis | Found one blocking diagnostics path-redaction gap, one visible `ControlBuiltin` label gap, and one current-routed stale-plan gap. |
| Wave 1 closure | Closure planning | `session-id-1169` | Read-only Wave 1 remaining-gap closure planning | Bottomed out W1E-W1G as the minimal packages needed to make Wave 1 100%. |

## Dispatch Rules For This Plan

- Use at most four subagents at once.
- Each subagent owns one bounded work package or review lane.
- Read-only lanes may inspect the coordinator's current task worktree and must not mutate files.
- Write-capable parallel implementation requires separate agent threads with separate task worktrees and task branches. The coordinating integration agent remains responsible for synthesis, durable docs, validation, branch handoff, and completion integrity.
- Each nontrivial write package must have a flat done ledger and `Manual Blocker And Bypass Ledger` in its active plan or branch handoff.
- Any upstream OpenCode source package must follow the upstream submodule publication and runtime artifact intake policies, including a source-vs-artifact matrix and live current-RID custom-sidecar proof or fail-closed gating.

## Done Ledger

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Read AGENTS/current authority docs before substantive work | Complete | Coordinator read `AGENTS.md`, `docs/README.md`, current-state, product-boundary, control-contract, and `plans/README.md`. | None for this plan branch. |
| Create isolated task worktree | Complete | `ai/cleanup-readiness-plan` in `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-cleanup-readiness-plan`. | None. |
| Run xhigh investigation waves with max four agents at once | Complete | Wave table above; two waves of four agents each. | Future implementation waves should follow the same cap. |
| Create durable cleanup/readiness plan | Complete | This file plus the `plans/README.md` current-routing row. | None for the planning artifact; implementation packages remain pending. |
| Implement Wave 1 cleanup packages | Incomplete | Packages 1A-1D completed in this branch; W1E-W1G remain after read-only gap analysis. | Implement W1E-W1G before calling Wave 1 100%. |
| Validate Wave 1 cleanup packages | Incomplete | Original build, SampleHost tests, Controls tests, focused Runtime tests, and fast suite passed for 1A-1D; W1E-W1G are not implemented or validated yet. | Re-run W1E-W1G validation after closure implementation. |
| Commit Wave 1 implementation packages | Incomplete | Local task-branch commits `c5d77ab5d74d` and `53244a2f3d9d` exist for initial Wave 1 work and evidence; W1E-W1G are not yet implemented. | Commit closure implementation after validation. |

## Wave 1 Implementation Log

Date: 2026-05-01

Coordinator note: focused read-only xhigh-intent lanes were used before edits for API trim, SampleHost lockdown, and compaction-event removal confidence. The implementation itself stayed in this thread's assigned task worktree instead of shared write subagents because current workflow policy requires separate worktrees/branches for write-capable subagents, and Wave 1 touched overlapping API/docs/test files where extra branch integration would add risk without improving the result.

| Package | Status | Evidence | Validation |
| --- | --- | --- | --- |
| 1A. Command surface placeholder trim | Complete | Removed public `OpenCodeCommandSource.Host`, `OpenCodeCommandSource.ControlBuiltin`, and `OpenCodeCommandOption.KeyBinding`; control built-ins remain private control-side suggestion descriptors. | `dotnet build OpenCodeAvalonia.sln`; Controls tests; fast suite. |
| 1B. Dead contract member trim | Complete | Removed `OpenCodeTextRange`, `OpenCodePromptFilePart.Selection`, `OpenCodeModelOption.SupportsToolCalls`, and `OpenCodeStagedContext.ConsumeOnNextPrompt`; runtime serialization keeps existing source text and staged-context payload semantics. | `dotnet build OpenCodeAvalonia.sln`; focused Runtime staged/structured prompt tests; fast suite. |
| 1C. Remove `CompactionEvent` residue | Complete | Deleted synthetic compaction-event view/model/XAML/test residue without changing `Working`, `Compacted - <summary preview>`, recall, original-prompt, or final-output projection. | `dotnet build OpenCodeAvalonia.sln`; full Controls test project; fast suite. |
| 1D. Sample startup and diagnostics lockdown | Complete | Removed machine-specific no-arg workspace/autostart default, kept explicit workspace auto-start, changed UI/docs to `Start / Restart`, and made diagnostics copy/listener wording explicitly redacted/debug-only/read-only/loopback/token-gated. | SampleHost tests with `OpenCodeAvaloniaEnsureDevSidecar=false`; fast suite. |

Validation evidence:
- `dotnet build OpenCodeAvalonia.sln`: passed after one mechanical constructor-argument fix. The Debug sample build refreshed the repo-local current-RID dev sidecar through the normal sample-host target.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.SampleHost.Tests/OpenCodeAvalonia.SampleHost.Tests.csproj --no-build`: passed, 15 tests.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --no-build`: passed, 172 tests.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --no-build --filter "FullyQualifiedName~StageContextCreatesSessionAndDoesNotSubmitPrompt|FullyQualifiedName~StructuredPromptSubmissionPostsTextAndFileParts|FullyQualifiedName~StructuredPromptPartsArePostedInOrder|FullyQualifiedName~RuntimeLoadsAgentsAndCommandsIntoCapabilities"`: passed, 4 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test OpenCodeAvalonia.sln --no-build --filter "Speed!=Slow"`: passed, 290 tests.

## Wave 1 Closure Supplement: Remaining Verified Gaps

Date: 2026-05-01

Status: Pending. Read-only closure review verified that packages 1A-1D moved the branch in the right direction but did not make Wave 1 100% complete.

Questions for user before implementation: none. The remaining items are routine repo-local corrections under the existing Wave 1 scope.

Manual blocker/bypass ledger impact: none. No provider credential, live sidecar proof, upstream publication, external mutation, formal accessibility validation, or manual QA is required for this closure.

| Gap | Severity | Expected done state | Current evidence | Missing proof | Next closure step |
| --- | --- | --- | --- | --- | --- |
| Diagnostics path redaction is not complete | High | `IncludePaths=false` diagnostics contain no file target, workspace/storage root, external-open target, bearer token, or path-bearing debug-log text. | `SampleHostDiagnosticsRequest.IncludePaths` exists but `ToControlOptions()` drops it; control file diagnostics gate `FileTarget` on `IncludeText`; sample debug-log redaction only redacts the diagnostics token while log entries can contain workspace and external-open paths. | No test covers file targets or path-bearing debug log entries with `IncludePaths=false`. | Implement W1E. |
| Private composer built-ins leak old placeholder label | Medium | User-facing composer suggestion metadata does not show `ControlBuiltin`. | Public enum values were removed, but control/runtime built-in slash suggestions still set visible `KindText` to `ControlBuiltin`, and controls tests assert that string. | No negative assertion prevents the removed placeholder term from leaking into UI metadata. | Implement W1F. |
| Current-routed historical plan has stale current facts | Low | Current-routed docs do not contradict removed `OpenCodeCommandSource.Host` or no-arg SampleHost default behavior. | The post-route gap ledger still says `OpenCodeCommandSource.Host` remains public and still describes the old machine-specific SampleHost default, while Wave 1 changed both. | No supersession note or targeted correction reconciles the old current-routed text. | Implement W1G. |

| Package | Status | Owner model | Likely files | Implementation steps | Required validation | Done when |
| --- | --- | --- | --- | --- | --- | --- |
| W1E. Diagnostics path-redaction closure | Pending | Coordinator or one write-capable implementation agent; keep sequential with W1F because both can touch controls/sample tests. | `src/OpenCodeAvalonia.Controls/OpenCodeControlDiagnostics.cs`; `src/OpenCodeAvalonia.Controls/OpenCodeControl.Diagnostics.cs`; `samples/OpenCodeAvalonia.SampleHost/SampleHostDiagnostics.cs`; `samples/OpenCodeAvalonia.SampleHost/MainWindow.axaml.cs`; Controls and SampleHost tests; diagnostics playbook; this plan. | Add `IncludePaths` to control diagnostic capture options; pass `SampleHostDiagnosticsRequest.IncludePaths` through using named arguments; gate file diagnostic `FileTarget` on `IncludePaths`; redact or omit path-bearing debug-log content when `IncludePaths=false`; update diagnostics wording. | `dotnet build OpenCodeAvalonia.sln`; Controls test project; SampleHost tests with `OpenCodeAvaloniaEnsureDevSidecar=false`; fast suite with `Speed!=Slow`; focused redaction tests for file targets and debug log paths. | Copy/HTTP diagnostics with `includePaths=false` contain no file targets, workspace/storage roots, external-open targets, bearer tokens, or path-bearing debug-log text; `includePaths=true` remains explicit opt-in. |
| W1F. Composer private-label cleanup | Pending | Same implementation branch as W1E, or one small control-only package. | `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`; Controls tests; this plan. | Replace visible `KindText` values of `ControlBuiltin` with user-facing labels such as `Control` for `/new` and `Action` or `Session action` for runtime-action slash affordances; keep private internal type names if useful; update assertions and add a negative assertion. | Controls tests; fast suite. | No visible composer suggestion row shows `ControlBuiltin`, and control/runtime action execution behavior is unchanged. |
| W1G. Current-routed plan supersession | Pending | Coordinator docs package, ideally after W1E/W1F code fixes. | `plans/2026-04-28-post-route-boundary-gap-check-plan.md`; this plan; optionally `plans/README.md` if routing wording needs a caution. | Add targeted supersession notes or rewrite exact stale bullets so current-routed docs no longer state as current fact that `OpenCodeCommandSource.Host` remains public or that no-arg SampleHost still has a machine-specific workspace/autostart default; preserve historical context; do not rewrite unrelated historical plans wholesale. | `git diff --check`; stale-wording search for `OpenCodeCommandSource.Host remains public` and machine-specific default workspace wording in current-routed files; include full Wave 1 closure validation if bundled with code fixes. | Current-routed docs agree with current Wave 1 code facts while preserving historical execution evidence. |

Wave 1 closure boundaries:
- Do not design or implement a future host layout.
- Do not add a host command provider, host command executor, host tool override, embedded terminal, or mutating diagnostics endpoint.
- Do not move Wave 2+ items into this closure, including optional list-method collapse, runtime capability latches, recall cleanup, visible-context fallback cleanup, API preview classification, helper lockdown, decomposition, virtualization, or runtime route additions.
- Do not change upstream OpenCode or sidecar artifact behavior.
- Do not remove or redesign the SampleHost debug diagnostics surface; only make its current redaction claims true.
- Do not remove the sample default preferred model as part of Wave 1 unless scope is explicitly expanded; the Wave 1 default-workspace issue is only the no-arg machine-specific workspace/autostart posture.
- Do not rewrite historical plans wholesale; only correct current-routed hazardous stale wording.

Wave 1 100% gate: packages 1A-1D plus W1E-W1G are implemented, docs are current, required validation passes or is honestly recorded, the manual blocker/bypass ledger is clear, and the task branch is committed locally.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None for planning branch | None | None | None | None | Not needed | Clear | Continue |

Future implementation branches must add ledger rows if they require provider credentials, live sidecar/runtime proof the agent cannot run, upstream submodule publication credentials, release artifact signing/publishing, formal accessibility validation, or a product decision to keep/remove a public pre-release API for external consumers.

## Program Structure

The work is intentionally split into local cleanup first, runtime truth next, upstream-backed route seams later, then move-only decomposition and final validation. Later waves should not begin until the relevant earlier gate is complete unless the coordinator explicitly records a safe parallel exception.

### Wave 0: Branch Preflight And Local Plan

| Package | Owner model | Scope | Done when | Validation |
| --- | --- | --- | --- | --- |
| 0A. Active plan and ledger | Coordinator | Create/update dated plan, done ledger, manual blocker ledger, and `plans/README.md` route. | Plan and route are committed locally. | `git diff --check`; stale/conflict-marker search. |
| 0B. Implementation dispatch prompts | Coordinator | Prepare package prompts that reference current authority docs and this plan. | Every package has owned scope, no-host-design constraint, and validation gate. | Review prompts before dispatch. |

### Wave 1: Safe Local Trim And Sample Lockdown

These packages are mostly local and do not require upstream source edits or live sidecar proof unless they change runtime resolver behavior.

| Package | Can run in parallel | Scope | Likely files | Required validation | Do not do |
| --- | --- | --- | --- | --- | --- |
| 1A. Command surface placeholder trim | Yes | Remove/defer public `OpenCodeCommandSource.Host`, `ControlBuiltin`, and unbacked `OpenCodeCommandOption.KeyBinding`; keep control built-ins private to Controls. | `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`, `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`, Core/Controls tests, control-contract/product-boundary/compat docs. | Build; fast suite; focused slash-command/composer tests. | Do not add host command execution or route `/new` through runtime commands. |
| 1B. Dead contract member trim | Yes | Remove unbacked `OpenCodeTextRange`, `OpenCodePromptFilePart.Selection`, `OpenCodeModelOption.SupportsToolCalls`, and unsupported `OpenCodeStagedContext.ConsumeOnNextPrompt`. | Core contracts, runtime prompt/staged serialization, Core/Runtime/Controls tests, control-contract docs. | Build; fast suite; structured prompt and staged-context tests. | Do not change upstream payload semantics or add staged-context modes. |
| 1C. Remove `CompactionEvent` residue | Yes | Delete dead synthetic compaction-event creator, view item, block kind, XAML sections, and negative-only tests. | `OpenCodeControlViewModel.cs`, `OpenCodeControl.axaml`, compaction controls tests. | Build; fast suite; focused compaction projection tests. | Do not change `Working`, `Compacted - <summary preview>`, recall, original prompt, or final output projection. |
| 1D. Sample startup and diagnostics lockdown | Yes | Remove machine-specific default workspace/autostart behavior if accepted for implementation; make diagnostics copy/redaction explicit; correct debug-only wording. | `samples/OpenCodeAvalonia.SampleHost`, sample tests, README, diagnostics playbook, current-state/control-contract docs. | SampleHost tests with `OpenCodeAvaloniaEnsureDevSidecar=false`; fast suite. | Do not design new host layout, add mutating diagnostics endpoints, or change control startup semantics. |

Wave 1 gate: all four packages either committed and validated, or explicitly deferred with blockers. The plan/index/current docs must not imply new host design or stable API claims.

### Wave 2: API Coherence, Capability Truth, And Sample Glue

Wave 2 can use up to four concurrent agents once Wave 1 removes obvious dead/public clutter.

| Package | Can run in parallel | Scope | Likely files | Required validation | Dependencies |
| --- | --- | --- | --- | --- | --- |
| 2A. Optional list-method collapse | Yes | Make capabilities the public discovery source for agents, commands, and child sessions; remove `ListAgentsAsync`, `ListCommandsAsync`, and empty navigation listing surface if no longer needed. | Core contracts, runtime session, control code, runtime/control tests, contract/compat docs. | Build; fast suite; focused command/agent/navigation tests. | Best after 1A. |
| 2B. Runtime capability route latches | Yes | Replace optimistic capability booleans with explicit supported/unsupported/unknown route state for visible context, staged context, recall, work boundaries, and task progress. | `OpenCodeRuntimeSession.cs`, runtime tests, contract docs. | Runtime fake-server tests for initial false/unknown, success flip, `404` fail-closed; fast suite. | Before recall/action resolver claims. |
| 2C. Compaction recall discovery cleanup | Yes | Keep local archive detail primary; gate row-local runtime recall on capability/toggle and prevent retry churn after unsupported route. | Controls VM/control code, runtime session, transcript/control-contract docs, controls/runtime tests. | Focused compaction recall tests; fast suite. | After 2B. |
| 2D. Sample visible-context fallback and external-open formatting | Yes | Make sample visible-context fallback start only from known unstarted/reset state; deduplicate external-open context formatting. | `MainWindow.axaml.cs`, `SampleHostBridge.cs`, sample tests. | Visible-context and external-open sample tests; SampleHost project tests. | Independent after 1D. |

Wave 2 gate: unsupported runtime artifacts must fail closed without optimistic UI affordances; sample/debug behavior must stay explicitly sample-owned.

### Wave 3: Docs Routing, Sidecar Posture, And Helper Lockdown

This wave is largely local but should run after the first behavior/API trims so docs can point at the final current truth.

| Package | Can run in parallel | Scope | Likely files | Required validation | Dependencies |
| --- | --- | --- | --- | --- | --- |
| 3A. Internal helper and converter lockdown | Yes | Make XAML helper/converter implementation types internal where Avalonia permits; add API guard tests. | Controls code, Core utility if touched, Controls/Core tests. | Build/XAML compile; API reflection guard tests; fast suite. | After 1A/1B. |
| 3B. Preview and advanced API classification | Yes | Keep necessary advanced escape hatches public but classify `Session`, staged context, and optional advanced interfaces with docs and `EditorBrowsable` where useful. | Controls/Core code, control-contract/compat/current-state/README docs, reflection tests. | Build; reflection tests; focused lifecycle/session tests. | After API trim packages. |
| 3C. Sidecar test and current-RID cleanup | Yes | Remove stale runtime-cache env setup; narrow full-matrix test wording; align first-RC current-RID docs. | Runtime sidecar tests, resolver docs/release docs. | `Risk=RuntimeSidecar` when runtime sidecar code changes; otherwise focused runtime tests and docs checks. | Independent unless resolver behavior changes. |
| 3D. Docs routing and historical lockdown | Yes | Update `plans/README.md`, repo-map deferred-path wording, current-routed stale plan warnings, Zellij optional wording, and `.gitkeep` cleanup. | `plans/README.md`, repo-map, product-boundary/current-state, historical plan supersession notes, `.gitkeep` files. | `git diff --check`; stale-wording/conflict-marker search; no build unless claims/contracts changed. | After 1D if sample defaults changed. |

Wave 3 gate: current authority docs should route future agents away from stale host/sample/sidecar/API claims.

### Wave 4: Control Decomposition Without Behavior Change

These are move-only or near-move-only packages. They should not be mixed with projection behavior changes unless the coordinator records why.

| Package | Can run in parallel | Scope | Likely files | Required validation | Dependencies |
| --- | --- | --- | --- | --- | --- |
| 4A. Split controls test monolith | No, unless isolated by file scope | Move `OpenCodeControlTests.cs` into focused files and shared fixtures without changing assertions. | Controls test project. | Controls fast tests; then solution fast suite. | After 1C so stale compaction tests are gone. |
| 4B. Extract transcript projection | No | Move work-boundary/compaction projection helpers into a partial or internal projection module with behavior unchanged. | `OpenCodeControlViewModel.cs` plus new projection file, projection diagnostics tests. | Focused compaction/working/projection diagnostics tests; fast suite. | After 1C; before recall/virtualization rewrites if possible. |
| 4C. Split render/view-item types | Yes after 4B settles | Move transcript block/detail/message render state/markdown renderer into focused files without renaming bound properties. | Controls source files, XAML if namespace access changes. | Build/XAML compile; controls rendering tests. | After 4B. |
| 4D. Split `OpenCodeControl.axaml.cs` partials | Yes if each agent owns one concern | Move lifecycle/session, transcript scroll, composer, actions, visual state, and converter code into partial files. | Controls code. | Focused lifecycle/composer/scroll/action tests; fast suite. | After 4A or with careful file ownership. |

Wave 4 gate: file-size reduction is complete without behavior regression and docs/repo-map mention new source shape only if it helps wayfinding.

### Wave 5: Runtime Route-First Seams Requiring Artifact Discipline

These packages are higher-risk and may require upstream OpenCode source edits plus live custom-sidecar proof. They should be dispatched only when the coordinator is ready to follow the upstream submodule policy.

| Package | Can run in parallel | Scope | Required proof | Do not do |
| --- | --- | --- | --- | --- |
| 5A. Command and runtime action resolver | Maybe, with one upstream lane and one .NET lane | Add generic runtime route(s) for command/action resolution; stop local hard-coded semantics when resolver facts are available. | Source-vs-artifact matrix, fake-server tests, live current-RID sidecar proof or fail-closed gating. | Do not add host command execution or port TUI/app code. |
| 5B. Capability/session snapshot envelope | Maybe | Add runtime-owned support/capability/session envelope to reduce route choreography and centralize route support truth. | Fake-server fallback/schema tests; live sidecar proof if route is claimed. | Do not expose raw runtime objects or replace stable resume with raw upstream internals. |
| 5C. Session-scoped event cursor replay | Maybe | Prefer session-specific event replay/stream with cursor, keep polling fallback until proven. | Fake reconnect/replay tests and live event smoke. | Do not remove reconciliation/polling in the first pass without strong proof. |
| 5D. Tool display descriptors | Maybe | Move tool display details, especially patch progress, toward normalized runtime descriptors. | Fake descriptor tests; live proof if upstream artifact changes. | Do not add host tool mediation/control. |

Wave 5 gate: every new runtime route/event/display seam is either live-proven through the supported custom sidecar path or capability-gated/fail-closed.

### Wave 6: Final Refactors, Virtualization, And Release Readiness Checks

| Package | Scope | Required validation | Dependencies |
| --- | --- | --- | --- |
| 6A. Split `OpenCodeRuntimeSession` | Move-only partial decomposition after behavior latches settle. | Focused runtime tests for moved areas, then fast suite. | After Wave 2 and any Wave 5 package touching runtime behavior. |
| 6B. Isolate diagnostics snapshot builder | Keep diagnostics internal/sample-only but reduce direct coupling. | Diagnostics/export/redaction/projection tests. | Easier after projection extraction. |
| 6C. Transcript virtualization risk package | Dedicated measured attempt to replace `NonVirtualizingStackLayout` or otherwise prove long-session posture. | `Risk=TranscriptScroll`, rendering tests, memory/layout evidence if claiming improvement. | After scroll logic split. |
| 6D. XAML resource/style extraction | Move resources/styles out of monolithic XAML; leave recursive/event-heavy template until proven. | Build/XAML compile; controls rendering/layout tests. | After `CompactionEvent` deletion and event-sensitive splits. |
| 6E. Final readiness audit | Re-run read-only xhigh review lanes against completed cleanup. | Review findings plus full required validation evidence. | Last. |

## Validation Matrix

| Change class | Minimum validation | Stronger/risk validation |
| --- | --- | --- |
| Docs-only routing/supersession | `git diff --check`; stale-wording/conflict-marker search; reviewed diff. | Link/path review for current authority docs. |
| Core public contract trim | `dotnet build OpenCodeAvalonia.sln`; fast suite. | Core contract tests and reflection/API guard tests. |
| Controls UI/projection changes | Build; fast suite; focused controls tests. | `Risk=TranscriptRendering`, `Risk=TranscriptScroll`, `Risk=ControlRichSurface` when projection/scroll/layout changes. |
| Runtime capability/route changes | Build; fast suite; focused runtime fake-server tests. | `Risk=RuntimeSidecar`; live current-RID custom-sidecar proof for runtime route/event availability claims. |
| Sample/debug host changes | Build with `OpenCodeAvaloniaEnsureDevSidecar=false`; sample-host tests; fast suite. | Manual sample smoke only if behavior or docs claim a manual run path. |
| Upstream OpenCode source changes | Source tests plus parent gitlink/reachability proof. | Runnable sidecar artifact intake and live proof, or fail-closed capability gating. |

## Readiness Gates

| Gate | Required state |
| --- | --- |
| API lockdown gate | Future-only public placeholders are removed, internalized, or explicitly classified as advanced preview. Docs no longer imply host command/tool APIs are shipped. |
| Runtime truth gate | Capability UI is backed by current artifact support or fails closed. Interface presence alone is not treated as support. |
| Sample/debug gate | Sample defaults, diagnostics, and docs cannot be mistaken for a polished starter or product authority. |
| Control cleanliness gate | Dead compaction residue is gone, behavior-sensitive projection/tests are separated enough for safe future work, and no visual regression is knowingly accepted. |
| Sidecar/release gate | First-RC current-RID sidecar posture is preserved; no docs/tests imply complete multi-RID download/publication support. |
| Final gate | All requested implementation packages are committed on task branches, docs are current, validation evidence is recorded, and manual blocker/bypass ledgers are clear or explicitly resolved. |

## Known High-Risk Decisions To Avoid Guessing

| Decision | Default until changed |
| --- | --- |
| Keep/remove public `Session` escape hatch | Keep but classify as advanced preview; do not make sample expansion depend on it. |
| Keep/remove `StageContextAsync` | Keep only as advanced provider-only/custom-artifact seam; visible context remains normal sample/debug path. |
| Runtime route additions | Prefer generic upstream-friendly routes; require artifact proof or fail-closed gating. |
| Transcript virtualization | Treat as a dedicated risk package, not incidental cleanup. |
| SampleOrchestration | Deferred; do not create from historical plans. |
| Zellij-style layout | Historical optional sample planning only, not current cleanup scope. |

## Completion Notes For Future Agents

- Clean completion wording is allowed only after the requested package scope, docs, validation, ledger, and local branch handoff are satisfied.
- If a package is too large to finish in one branch, report it as incomplete or split it into a smaller committed branch rather than claiming the whole wave complete.
- The coordinating agent must synthesize subagent evidence against actual diffs and validation output before reporting completion.
