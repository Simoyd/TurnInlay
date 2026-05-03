# Post Route-Boundary Implementation Gap Check Plan

Date: 2026-04-28

## Purpose
Record the implementation gap check after the route-first turn-boundary work landed on `origin/dev` at parent commit `12409de3c789d08c9b1ca5fb335ff8921bb5e2a9`.

This plan supersedes `plans/2026-04-28-implementation-gap-check-plan.md` as the current gap view for route-first seam work. The older plan remains useful history for the pre-route-boundary state, but its claim that authoritative turn/work-boundary facts are unimplemented is now stale.

This plan does not implement the remaining gaps. It is a durable review and next-work ledger.

## Review Method
- Fetched latest `origin/dev` and created task worktree `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-post-land-gap-check-20260428` on branch `ai/post-land-gap-check-20260428`.
- Read `AGENTS.md`, `docs/playbooks/implementation-gap-check-skill.md`, current architecture docs, the older implementation gap check, and the new route-first turn-boundary plan.
- Dispatched six implementation-gap review lanes over runtime seams, locked incomplete work, docs truth, validation, control/API/sample behavior, and sidecar artifact provenance.
- Compared current code/docs/tests/plans against `plans/2026-04-27-code-reduction-deknot-options-plan.md`, `plans/2026-04-27-locked-in-incomplete-work-plan.md`, and `plans/2026-04-28-route-first-turn-boundary-seam-plan.md`.
- Asked the user confidence questions where the review found product/proof posture choices instead of routine engineering facts.

## User Confidence Answers Integrated
- Sidecar proof confusion: treat the recorded current-RID `win-x64` app-local/override live sidecar proof in `plans/2026-04-28-route-first-turn-boundary-seam-plan.md` as sufficient for this route-boundary slice. Later hard-descope below narrows follow-up validation to Windows/current-RID engineering proof only; release multi-RID sidecar readiness is future-plan scope.
- `StageContextAsync` confusion: keep it public for now as an advanced pre-release/custom-artifact seam. Later hard-descope below defers API classification/minimization until after route-first seams, reduction, major features, and review.
- Collapse toggle: route-backed `Working` and `Compacted` collapse remains core transcript presentation for now when capability-proven; advanced styling/host customization can come later and is not a current blocker.
- Sample direction: keep `SampleHost` as a debug/proof sample. Do not spend this gap check trying to convert it into a polished minimal starter.
- Provider-overflow proof: treat this as later manual/user proof of live compaction behavior under real provider pressure. Current agent work can prove route-backed compaction snapshot handling without provider credentials.
- Accessibility: do not descope accessibility as a repo value. Keep obvious accessibility improvements in normal UI work, but defer formal Windows accessibility validation and acceptance evidence until after first RC.
- SampleHost: no upgrade in this plan. Keep it as a debug host for one control while the first publishable control remains the priority; sample-host starter work happens later.

## Latest Origin Dev Rebaseline
- Merged latest `origin/dev` into `ai/manual-blocker-ledger` after commits `e4b9956` and `f8ed611` landed.
- New plan `plans/2026-04-28-compaction-overflow-raw-rendering-plan.md` records the completed overflow compaction raw-rendering fix.
- Parent `upstream/opencode` gitlink now points at upstream commit `22e515ae8b2b64d766ae2fd198aa0b68eb50c71b`, published on `Simoyd/opencode` branch `avalonia/2026-04-28-compact-overflow-replay-boundary`.
- The landed fix corrects `/turns` overflow replay classification so replay prompts marked with `metadata.compaction_replay` stay inside compaction facts even when they are not synthetic provider input.
- New runtime/control tests prove overflow replay metadata reaches `ReplayPromptMessageIds` and the control projects a valid overflow compaction boundary into `Compacted - <summary preview>` instead of raw `Compacted - context overflow` transcript groups.
- Rebaseline result: overflow raw rendering is closed for complete route facts and current-RID custom sidecar proof, but snapshot export/import reprojection of compaction-collapse facts remains incomplete.
- Local sidecar-startup check after the merge: the worktree initially had no initialized `upstream/opencode` submodule or built dev sidecar, matching the sample-host startup error `Failed to resolve a supported custom OpenCodeAvalonia sidecar`. Running `dotnet build samples/OpenCodeAvalonia.SampleHost/OpenCodeAvalonia.SampleHost.csproj -c Debug -v:minimal` initialized/built/copied the current-RID custom sidecar, smoke-tested `opencode --version` as `1.14.24-avalonia.dev`, and restored the app-local sidecar path.

## Current Hard Descope
This section reflects the 2026-04-28 follow-up direction and narrows this plan. Only these items are hard-descoped from the post-route/reduction plan:

- No text-to-speech or speech-to-text work.
- No non-Windows validation, packaging, sidecar, accessibility, or platform-readiness work.
- No CI/release-readiness, release publication, NuGet release, package-signing, checksum/signature, or release-grade sidecar distribution work.
- No stable API decision pass, API minimization, or stable compatibility gate. API stabilization happens later after refactoring, reduction, major feature implementation, and review.

If a future agent believes any current route-seam or compaction/snapshot task requires one of those descoped items, that is not a workaround opportunity. It must be recorded as a `Manual Blocker And Bypass Ledger` item and hard-stopped until the user confirms a new plan/scope.

## Deferred Or Discussion Items Not Hard-Descoped
These items were mistakenly treated as removed scope in the first hard-descope pass. They are not silently removed by this plan, but the user clarified how to route them:

- Live provider-overflow proof for automatic provider compaction is essentially manual/user proof of live compaction under real provider pressure. It is not needed for current route-backed compaction snapshot tests and should be discussed later if the user wants live compaction proof.
- Accessibility remains desired repo policy. Obvious accessibility improvements should be sprinkled into normal UI work, but formal Windows accessibility testing and acceptance evidence are deferred until after the first RC.
- `SampleHost` starter posture is decided for now: no upgrade in this plan. It remains a debug host for one control while the first publishable control is prioritized.

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue with Windows/current-RID engineering-only route, validation, and compaction/snapshot work |

## Current Completion Judgment
The latest landed work materially closes the highest-priority authoritative turn/work-boundary seam for the current-RID development path.

Completed or materially improved:
- Upstream OpenCode commit `6946c54e5d8160ecc16620770cd7dfbfd57590b6` on `avalonia/2026-04-28-turn-boundary-seam` is fetchable from `Simoyd/opencode` and adds generic `GET /session/{sessionID}/turns` route behavior.
- Parent commit `12409de3c789d08c9b1ca5fb335ff8921bb5e2a9` records the submodule gitlink and validation record.
- `OpenCodeRuntimeSession` consumes `/turns`, maps facts into normalized work-boundary/compaction contracts, and fails closed for missing, malformed, inconsistent, or temporarily invalid route facts.
- `OpenCodeSessionCapabilities.SupportsAuthoritativeWorkBoundaries` gates projection, and the control does not collapse from static transcript shape alone.
- Local prompt/work-boundary reconstruction was removed for the built-in runtime path where authoritative facts are required.
- Current-RID `win-x64` dev sidecar proof is recorded for the route seam.

Still not 100% complete:
- The other route-first seams from the original code-reduction plan remain deferred.
- Release-grade sidecar, package, CI, stable API, non-Windows, and speech claims are hard-descoped from this current plan and must move to future plans if ever requested.
- Provider-overflow live proof and formal Windows accessibility/manual proof are deferred until later discussion; SampleHost upgrade is explicitly not part of this plan.
- Overflow compaction raw rendering is no longer a current gap when complete `/turns` facts are present.
- Some validation is sufficient for the route slice but not strong enough for broader runtime-sidecar claims; current follow-up validation should stay Windows/current-RID and engineering-focused.
- Historical docs now need supersession cleanup because older gap/deknot plans still describe the route-boundary seam as blocked.
- 2026-05-02 Wave 4 supersession: composer and tool-display evidence should be followed through the split Controls files recorded in `docs/architecture/repo-map.md` and `plans/2026-05-01-cleanup-readiness-lockdown-plan.md`, including 4C implementation commit `59f664c3f272a2a3c6f67f3f70257761136a4338` and 4C evidence commit `2df485fe3458cf1ea8d58c18498d79f53400e0f7`; stale references below to `OpenCodeControl.axaml.cs` or `OpenCodeControlViewModel.cs` are historical evidence of where the gap lived before Wave 4 decomposition, not current file-routing guidance.
- 2026-05-02 event replay supersession: session-scoped event cursor replay is no longer an OpenCodeAvalonia-owned current gap, next seam, or maybe-someday obligation. The current runtime uses best-effort `/event?sessionID=...`, local filtering, refresh/reconciliation, unfiltered `/event` fallback, and polling fallback; any future upstream stable replay protocol should be evaluated then as a new external capability.

## Major Remaining Gaps

### 1. Other Route-First Runtime Seams Remain Incomplete
Status: incomplete.

Expected done state:
- Route-first authoritative runtime seams replace parent-side reconstruction for compose resolution, command/action resolution, capability/session snapshot, and tool display descriptors.

Current evidence:
- `plans/2026-04-28-route-first-turn-boundary-seam-plan.md` explicitly rejected/deferred those seams for this slice.
- `OpenCodeRuntimeSession` still owns local capability/session refresh choreography; event-stream correctness intentionally remains on best-effort session-filtered SSE, local filtering, refresh/reconciliation, unfiltered fallback, and polling fallback rather than an OpenCodeAvalonia-owned replay protocol.
- Historical pre-Wave 4 file-shape evidence: `OpenCodeControl.axaml.cs` owned prompt-part composition, attachment/mention handling, slash/action parsing, and command fallback semantics.
- Historical pre-Wave 4 file-shape evidence: `OpenCodeControlViewModel.cs` derived `apply_patch` display/progress from tool input rather than a runtime descriptor seam.
- Wave 4 file-shape update: those composer/tool-display responsibilities now route through concern split files such as `OpenCodeControl.Composer.cs`, `OpenCodeControl.CommandPalette.cs`, `OpenCodeControlViewModel.Rendering.cs`, and the focused transcript/tool view-item files from 4C implementation commit `59f664c3f272a2a3c6f67f3f70257761136a4338`; the runtime-seam gap remains, but the old root-file locations above are no longer current wayfinding.

Missing proof:
- Upstream routes/events for those remaining seams, normalized contracts, fail-closed behavior, focused tests, current-RID custom sidecar proof, and fallback deletion review.

Why not complete:
- The landed `/turns` seam intentionally addressed only the highest-impact work-boundary knot.

Next closure step:
- Pick the next highest-value seam from compose resolver, command/action resolver, capability snapshot, or tool descriptors and repeat the source-vs-artifact workflow.

### 2. Runtime Sidecar Proof Is Slice-Sufficient; Current Follow-Up Is Windows/Current-RID Only
Status: engineering validation remains for Windows/current-RID runtime confidence.

Expected done state:
- The supported Windows/current-RID launch path proves relevant runtime routes through the required runtime risk group.

Current evidence:
- The route plan records a passing focused live sidecar test with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` pointing at the app-local `win-x64` native directory.
- The overflow compaction plan records a passing `CustomSidecarArtifactExposesAuthoritativeTurnBoundaries` run against the corrected current-RID dev sidecar artifact.
- After merging latest `origin/dev`, the local Debug sample-host build successfully rebuilt/copied the current-RID `1.14.24-avalonia.dev` sidecar and smoke-tested `opencode --version`.
- `dotnet build OpenCodeAvalonia.sln` after the final parent gitlink commit reports cached and app-local `win-x64` `1.14.24-avalonia.dev` sidecars current.
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSmokeTests.cs` contains live sidecar proof but several `Risk=RuntimeSidecar` tests return early when `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` is unset.
- Published multi-RID custom sidecars, cache/download identity, and checksum/signature policy are future/release work and intentionally out of this plan.

Missing proof:
- Full `Risk=RuntimeSidecar` run with environment/provenance recorded.
- Optional no-env default app-local resolver smoke if the next claim is default sample-host launch proof rather than slice proof.

Why not complete:
- The current evidence is enough for the route-boundary current-RID dev slice, but the exact Windows/current-RID risk-group validation has not been recorded as a follow-up closure slice.

Next closure step:
- Add or run a non-skipping Windows/current-RID app-local sidecar smoke for the current gitlink, then run the relevant `Risk=RuntimeSidecar` command for engineering confidence only.

### 3. Overflow Compaction Projection Is Fixed; Snapshot Reprojection Remains Incomplete
Status: partially complete.

Expected done state:
- Snapshot export/import roundtrips route-backed compaction-collapse facts and reprojects `Compacted -> Working -> original message groups -> final output` exactly.
- Automatic provider overflow/replay remains unclaimed for the current slice and is treated as later user/manual compaction proof if needed.

Current evidence:
- Route-backed compaction-collapse facts are implemented for complete `/turns` facts and control projection is documented in `docs/reference/control-contract.md`.
- Control tests cover projection and expansion-key export surfaces, and runtime snapshot tests preserve authoritative-boundary capability for simpler non-compaction facts.
- `plans/2026-04-28-compaction-overflow-raw-rendering-plan.md` records the completed overflow raw-rendering correction.
- `RuntimeBuildsOverflowCompactionBoundaryFromReplayMetadata` proves replay metadata reaches `ReplayPromptMessageIds` for overflow compaction facts.
- `TranscriptProjectsOverflowReplayCompactionBoundaryAsSummaryRow` proves complete overflow compaction facts render as a compact `Compacted - <summary preview>` row, include the display-only `Original prompt`, and hide raw `Compacted - context overflow`/replay prompt text plus archived rows above the compacted row.
- Live provider overflow replay remains unclaimed until a later user/manual compaction proof is requested.

Missing proof:
- Direct compaction-collapse-bearing snapshot export/import reprojection test.
- Negative tests for ambiguous or incomplete compaction facts after import.
- No live provider-overflow proof is required for the current acceptance target.

Why not complete:
- The route seam now handles overflow replay facts correctly and the control projection is proven for complete facts, but persisted restore/reprojection is a separate engineering surface. Live provider-pressure behavior is closer to user/manual compaction testing than routine agent validation.

Next closure step:
- Add focused runtime/control snapshot roundtrip tests for route-backed compaction facts before making stronger restore claims. Do not require provider credentials for this slice.

### 4. Public API Minimization Is Hard-Deferred
Status: out of current plan.

Expected done state:
- No current done state in this plan. API classification/minimization happens later after route-first seams, reduction, major features, and review.

Current evidence:
- `StageContextAsync` remains public and is documented as advanced provider-only/custom-artifact behavior.
- Supersession note, 2026-05-01 Wave 1 cleanup: `OpenCodeCommandSource.Host` is no longer public; host slash-command execution remains design-only and should not be inferred from older API-placeholder wording.
- Supersession note, 2026-05-01 Wave 2 cleanup: optional public agent/command list methods have been removed; capabilities are now the discovery source for available agents and commands.
- Host-provided `Session` remains an advanced preview/deferred escape hatch without a third-party compatibility fixture.

Missing proof:
- None for this plan. API classification is future scope.

Why not complete:
- The user explicitly deferred stable API and minimization decisions until after refactoring, reduction, major features, and review.

Next closure step:
- Do not open API minimization inside this plan. Create a future API stabilization plan only when requested.

### 5. Docs Truth Needs Post-Route Supersession Cleanup
Status: incomplete.

Expected done state:
- Current front-door docs point to the route-first plan and this post-route gap check, while older plans that described the route seam as blocked have visible supersession notes.

Current evidence:
- `plans/2026-04-28-implementation-gap-check-plan.md` says authoritative turn/work-boundary facts are unimplemented and no route-containing sidecar is proven; this is stale after `plans/2026-04-28-route-first-turn-boundary-seam-plan.md`.
- `plans/2026-04-27-deknot-closure-implementation-plan.md` still says no authoritative route exists and projection is blocked.
- `plans/2026-04-27-visible-context-history-remediation-plan.md` still contains historical official-sidecar validation wording that conflicts with current custom-sidecar-only policy.
- `README.md` and `docs/architecture/product-boundary.md` have older wording that can blur landed route-backed collapse versus still-deferred seams.

Missing proof:
- Supersession banners or front-door doc updates that prevent future agents from reviving stale route or official-sidecar claims.

Why not complete:
- The route implementation updated major current-state docs, but historical high-traffic plans still contain hazardous stale wording.

Next closure step:
- Add targeted supersession banners rather than rewriting historical execution records wholesale.

### 6. Validation Matrix Is Strong For The Slice But Not Complete For All Touched Risk Areas
Status: under-proven.

Expected done state:
- Required risk groups and live proof commands are run or explicitly marked not applicable with rationale.

Current evidence:
- Recorded commands include upstream Bun tests/typecheck, `dotnet build`, focused Core/Runtime/Controls tests, fast suite, and focused live route proof.
- The overflow compaction plan adds focused upstream, Runtime, Controls, fast-suite, build, and current-RID sidecar proof for the replay-classification fix.
- The current merge revalidation rebuilt the Debug sample-host sidecar path successfully; no product source changed on this branch beyond merged `origin/dev` and docs/plan updates.
- The planned `Risk=RuntimeSidecar` command was not recorded as a full suite run.
- `Risk=TranscriptRendering` was approximated by `FullyQualifiedName~Transcript`, not the trait command.
- `Risk=TranscriptScroll` was not recorded; whether it is required depends on whether route-backed projection is considered a material row/scroll behavior change.
- CI run evidence, pack content inspection, release evidence, and formal accessibility evidence are out of scope for this plan.

Missing proof:
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"` with provenance recorded.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` if collapse projection is treated as scroll-material.
- Formal accessibility validation is deferred until after first RC, while obvious accessibility fixes should still be included when adjacent to touched UI.

Why not complete:
- The validation supports the route slice but the exact Windows/current-RID engineering risk commands should still be recorded for the next validation closure slice.

Next closure step:
- Run and record the exact Windows/current-RID engineering risk trait commands in the next validation closure slice.

### 7. SampleHost Remains A One-Control Debug Host By Design
Status: intentionally deferred for starter/polish work.

Expected done state:
- The sample remains explicitly framed as a debug/proof host for one control while the first publishable control is prioritized.

Current evidence:
- User direction is to avoid SampleHost upgrade now and work on publishing one control first.
- Supersession note, 2026-05-01 Wave 1 cleanup: no-arg `SampleHost` no longer supplies a machine-specific workspace default or auto-starts; explicit workspace configuration still starts the current debug/proof host, and the local preferred model default remains sample-owned.
- `SampleHost` still has debug chrome, red border, host debug log, navigation proof controls, and visible-context controls.
- Docs generally frame it as a debug container rather than the authoritative ADE shell.

Missing proof:
- A separate polished starter only after the one-control path is ready and the user requests sample-host work.

Why not complete:
- This is not a defect under the current direction. Starter work is later, not a current acceptance gap.

Next closure step:
- Keep docs explicit that SampleHost is a debug/proof path for one control; defer sample-host starter work until after the control-first publish path is ready and requested.

### 8. Stable Compatibility, CI, Release, Non-Windows, Speech, And Formal Accessibility Are Future-Only
Status: hard-descoped or deferred from this plan.

Expected done state:
- No current done state for stable compatibility, CI/release, non-Windows, speech, or formal accessibility evidence. Obvious accessibility improvements remain expected in adjacent UI work.

Current evidence:
- Reference docs exist for later release/accessibility/compatibility posture, but this plan must not turn release/API/non-Windows/speech or formal accessibility docs into current work.

Missing proof:
- None for hard-descoped release/API/non-Windows/speech items. Formal Windows accessibility proof is intentionally deferred until after first RC.

Why not complete:
- The user explicitly does not want speech, non-Windows, CI/release, stable API stabilization, or formal accessibility testing in this plan. Accessibility remains a repo value, not a current formal validation blocker.

Next closure step:
- Do not schedule the hard-descoped/deferred items in this plan. Keep obvious accessibility affordances in adjacent UI work and plan formal accessibility validation after first RC.

## Updated Work Ledger
| Status | Work item | Current state | Done when |
| --- | --- | --- | --- |
| completed for current-RID dev slice | Authoritative turn/work-boundary seam | `/turns` route, parent gitlink, runtime mapping, control gating, fail-closed behavior, fast/focused/live proof recorded | Broader release proof is future-plan scope, not current work |
| incomplete | Compose resolver | Prompt parts/attachments/mentions/MIME remain local | Route-backed resolver, diagnostics contract, tests, sidecar proof |
| incomplete | Command/action resolver | Slash/action/source/disabled semantics remain control-owned | Runtime resolver/preview facts, wrong-route tests, sidecar proof |
| incomplete | Capability/session snapshot | Startup/refresh still choreographs multiple calls and local capability projection | Coherent runtime envelope, fallback tests, sidecar proof |
| incomplete | Tool display descriptors | `apply_patch` parsing remains Avalonia-local | Runtime descriptor facts, fallback tests, sidecar proof |
| under-proven | Runtime sidecar validation | Focused current-RID proof recorded; exact Windows/current-RID risk/no-env proof absent | Full relevant Windows/current-RID risk group and optional no-env proof |
| partially complete | Compaction and overflow projection | Overflow replay raw rendering fixed and proven for complete route facts; direct collapse-bearing snapshot roundtrip absent | Runtime/control snapshot roundtrip tests with compaction facts |
| accepted pre-release posture | Provider-only staged context | Public advanced custom-artifact seam remains | No action in this plan unless it blocks a route-first seam; future API stabilization owns keep/demote decisions |
| future-only | Public API minimization | Several advanced/deferred surfaces remain public | Do not work in this plan; future API stabilization after major features/reduction/review |
| incomplete | Historical docs supersession | Older plans still carry stale route/official-sidecar wording | Targeted banners/front-door links updated |
| deferred by direction | Sample starter polish | SampleHost remains a debug host for one control while the publishable control is prioritized | Separate minimal starter only after control-first publish path is ready and requested |
| deferred user/manual proof | Provider-overflow proof | Not currently claimed; closest to user testing live compaction under real provider pressure | Do not require provider credentials for current route-backed compaction snapshot tests |
| post-RC deferred | Formal Windows accessibility/manual validation | Accessibility remains desired; obvious fixes should be included, but formal evidence waits until after first RC | Plan a Windows-first accessibility pass after first RC |
| future-only | Release/non-Windows/speech/stable compatibility | Docs may exist as future/reference posture; current plan does not attempt these hard-descoped items | Separate future plan only if explicitly requested |

## Recommended Next Order
1. Add supersession banners to `plans/2026-04-28-implementation-gap-check-plan.md`, `plans/2026-04-27-deknot-closure-implementation-plan.md`, and hazardous visible-context/staged-context historical sections so future agents do not revive stale route or official-sidecar assumptions.
2. Run/record exact Windows/current-RID engineering risk validation for `Risk=RuntimeSidecar` and `Risk=TranscriptRendering`; run `Risk=TranscriptScroll` if route-backed collapse is considered scroll-material.
3. Add direct compaction-collapse snapshot export/import reprojection tests; do not reopen overflow raw rendering unless a new failure appears with complete route facts.
4. Choose and implement the next route-first seam from compose, command/action, capability snapshot, or tool descriptor work; do not route future work toward session-scoped event cursor replay unless upstream independently ships stable replay as a new external capability.
5. Keep provider credentials out of the current scope; route-backed compaction snapshot tests are enough until a later user/manual live compaction proof is requested.
6. Keep SampleHost framed as a one-control debug/proof host; no starter upgrade in this plan.
7. Keep API stabilization, CI/release, non-Windows, speech, formal accessibility validation, and multi-RID/release sidecar work out of this plan. If any of those becomes necessary to complete another item, hard-stop and record a manual blocker/bypass ledger item instead of working around it.

## Validation Notes For This Gap Check
- This is a docs/review change only.
- Minimum validation is git diff/status review.
- No product build or test is required for this plan-only gap check.
- Rebaseline validation after merging latest `origin/dev`: `dotnet build samples/OpenCodeAvalonia.SampleHost/OpenCodeAvalonia.SampleHost.csproj -c Debug -v:minimal` passed and rebuilt/copied the current-RID custom sidecar; `git diff --check` passed with normal line-ending warnings only; `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~Compaction"` passed 3 tests; initial parallel Controls compaction test run hit a file-lock race on `OpenCodeAvalonia.Runtime.dll`, and the sequential rerun `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Compaction"` passed 6 tests.

## Completion Integrity Note
This gap check is complete only as a review artifact once committed. It does not close the gaps listed above. Future agents must treat each gap as incomplete until implementation, docs, validation, artifact proof, and safe handoff evidence are present.
