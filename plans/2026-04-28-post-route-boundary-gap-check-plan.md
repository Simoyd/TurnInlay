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

## Current Hard Descope
This section reflects the 2026-04-28 follow-up direction and narrows this plan. Only these items are hard-descoped from the post-route/reduction plan:

- No text-to-speech or speech-to-text work.
- No non-Windows validation, packaging, sidecar, accessibility, or platform-readiness work.
- No CI/release-readiness, release publication, NuGet release, package-signing, checksum/signature, or release-grade sidecar distribution work.
- No stable API decision pass, API minimization, or stable compatibility gate. API stabilization happens later after refactoring, reduction, major feature implementation, and review.

If a future agent believes any current route-seam or compaction/snapshot task requires one of those descoped items, that is not a workaround opportunity. It must be recorded as a `Manual Blocker And Bypass Ledger` item and hard-stopped until the user confirms a new plan/scope.

## Discussion Items Not Hard-Descoped
These items were mistakenly treated as removed scope in the first hard-descope pass. They are not silently removed by this plan; they need explicit discussion or a ledger row if they become acceptance criteria for the next work slice:

- Live provider-overflow proof for automatic provider compaction. This may need provider credentials, quota, cost acceptance, and a safe test design before it becomes current work.
- Windows-only accessibility/manual validation. Non-Windows accessibility is out of scope, but Windows accessibility proof is still discussable.
- `SampleHost` starter posture. Current direction keeps it debug/proof, but polished starter conversion is a product/scope choice rather than a hard-descope side effect.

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
- Provider-overflow proof, Windows accessibility/manual proof, and sample-starter posture are discussion items, not hard-descoped by this correction.
- Some validation is sufficient for the route slice but not strong enough for broader runtime-sidecar claims; current follow-up validation should stay Windows/current-RID and engineering-focused.
- Historical docs now need supersession cleanup because older gap/deknot plans still describe the route-boundary seam as blocked.

## Major Remaining Gaps

### 1. Other Route-First Runtime Seams Remain Incomplete
Status: incomplete.

Expected done state:
- Route-first authoritative runtime seams replace parent-side reconstruction for session-scoped event replay, compose resolution, command/action resolution, capability/session snapshot, and tool display descriptors.

Current evidence:
- `plans/2026-04-28-route-first-turn-boundary-seam-plan.md` explicitly rejected/deferred those seams for this slice.
- `OpenCodeRuntimeSession` still owns broad event stream filtering, reconnect/poll fallback, and local capability/session refresh choreography.
- `OpenCodeControl.axaml.cs` still owns prompt-part composition, attachment/mention handling, slash/action parsing, and command fallback semantics.
- `OpenCodeControlViewModel.cs` still derives `apply_patch` display/progress from tool input rather than a runtime descriptor seam.

Missing proof:
- Upstream routes/events for those seams, normalized contracts, fail-closed behavior, focused tests, current-RID custom sidecar proof, and fallback deletion review.

Why not complete:
- The landed `/turns` seam intentionally addressed only the highest-impact work-boundary knot.

Next closure step:
- Pick the next highest-value seam from event replay, compose resolver, command/action resolver, capability snapshot, or tool descriptors and repeat the source-vs-artifact workflow.

### 2. Runtime Sidecar Proof Is Slice-Sufficient; Current Follow-Up Is Windows/Current-RID Only
Status: engineering validation remains for Windows/current-RID runtime confidence.

Expected done state:
- The supported Windows/current-RID launch path proves relevant runtime routes through the required runtime risk group.

Current evidence:
- The route plan records a passing focused live sidecar test with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` pointing at the app-local `win-x64` native directory.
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

### 3. Compaction Snapshot Proof Remains Incomplete; Provider Overflow Needs Discussion
Status: incomplete.

Expected done state:
- Snapshot export/import roundtrips route-backed compaction-collapse facts and reprojects `Compacted -> Working -> original message groups -> final output` exactly.
- Automatic provider overflow/replay is either discussed and scoped with required provider resources or explicitly remains unclaimed for the current slice.

Current evidence:
- Route-backed compaction-collapse facts are implemented for complete `/turns` facts and control projection is documented in `docs/reference/control-contract.md`.
- Control tests cover projection and expansion-key export surfaces, and runtime snapshot tests preserve authoritative-boundary capability for simpler non-compaction facts.
- Live provider overflow replay remains unclaimed until the provider/resource discussion is resolved.

Missing proof:
- Direct compaction-collapse-bearing snapshot export/import reprojection test.
- Negative tests for ambiguous or incomplete compaction facts after import.
- A decision on whether live provider-overflow proof is needed for the next acceptance target, plus credentials/quota/cost/test-design details if yes.

Why not complete:
- The route seam can expose compaction facts, but persisted restore proof is a separate engineering surface. Live provider-pressure behavior requires manual resource/scope discussion before it can be claimed.

Next closure step:
- Add focused runtime/control snapshot roundtrip tests for route-backed compaction facts before making stronger restore claims, and discuss whether provider-overflow proof belongs in the next acceptance slice.

### 4. Public API Minimization Is Hard-Deferred
Status: out of current plan.

Expected done state:
- No current done state in this plan. API classification/minimization happens later after route-first seams, reduction, major features, and review.

Current evidence:
- `StageContextAsync` remains public and is documented as advanced provider-only/custom-artifact behavior.
- `OpenCodeCommandSource.Host` remains public even though host slash-command execution is design-only.
- Optional `ListAgentsAsync` and `ListCommandsAsync` remain public optional-session methods while capabilities already project available agents/commands.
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
- The planned `Risk=RuntimeSidecar` command was not recorded as a full suite run.
- `Risk=TranscriptRendering` was approximated by `FullyQualifiedName~Transcript`, not the trait command.
- `Risk=TranscriptScroll` was not recorded; whether it is required depends on whether route-backed projection is considered a material row/scroll behavior change.
- CI run evidence, pack content inspection, and release evidence are out of scope for this plan. Windows accessibility/manual checks remain a separate discussion item if the next slice needs them.

Missing proof:
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"` with provenance recorded.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` if collapse projection is treated as scroll-material.
- Windows accessibility/manual validation only if it becomes explicit acceptance scope.

Why not complete:
- The validation supports the route slice but the exact Windows/current-RID engineering risk commands should still be recorded for the next validation closure slice.

Next closure step:
- Run and record the exact Windows/current-RID engineering risk trait commands in the next validation closure slice.

### 7. SampleHost Remains A Debug/Proof Sample By Design
Status: incomplete only for polished starter claims.

Expected done state:
- Either the sample remains explicitly framed as a debug/proof host, or a separate minimal starter path exists.

Current evidence:
- User direction for this gap check is to keep the debug sample.
- `SampleHost` still has debug chrome, red border, host debug log, navigation proof controls, visible-context controls, machine-specific default workspace, and local preferred model default.
- Docs generally frame it as a debug container rather than the authoritative ADE shell.

Missing proof:
- A separate polished starter if the repo later wants one.

Why not complete:
- This is not a defect under the current direction, but it remains a gap for polished sample/reference starter claims.

Next closure step:
- Keep docs explicit that SampleHost is a debug/proof path; defer minimal starter work until requested.

### 8. Stable Compatibility, CI, Release, Non-Windows, And Speech Are Future-Only; Windows Accessibility Needs Discussion
Status: mixed; the named release/platform/API/speech scopes are hard-descoped, while Windows accessibility/manual validation is a discussion item.

Expected done state:
- No current done state for stable compatibility, CI/release, non-Windows, or speech. Windows accessibility/manual validation needs an explicit acceptance decision before it becomes current work.

Current evidence:
- Reference docs exist for later release/accessibility/compatibility posture, but this plan must not turn release/API/non-Windows/speech docs into current work. Windows-only accessibility can be discussed separately.

Missing proof:
- None for hard-descoped release/API/non-Windows/speech items. For Windows accessibility, missing proof is not a blocker until the user accepts it as current scope.

Why not complete:
- The user explicitly does not want speech, non-Windows, CI/release, or stable API stabilization in this plan. The user did not hard-descope every manual topic.

Next closure step:
- Do not schedule the hard-descoped items in this plan. Discuss Windows accessibility/manual validation separately if it affects the next acceptance target.

## Updated Work Ledger
| Status | Work item | Current state | Done when |
| --- | --- | --- | --- |
| completed for current-RID dev slice | Authoritative turn/work-boundary seam | `/turns` route, parent gitlink, runtime mapping, control gating, fail-closed behavior, fast/focused/live proof recorded | Broader release proof is future-plan scope, not current work |
| incomplete | Session-scoped event replay | Still broad event stream plus local filtering/reconnect/polling | Cursor/replay seam, tests, sidecar proof, fallback deletion review |
| incomplete | Compose resolver | Prompt parts/attachments/mentions/MIME remain local | Route-backed resolver, diagnostics contract, tests, sidecar proof |
| incomplete | Command/action resolver | Slash/action/source/disabled semantics remain control-owned | Runtime resolver/preview facts, wrong-route tests, sidecar proof |
| incomplete | Capability/session snapshot | Startup/refresh still choreographs multiple calls and local capability projection | Coherent runtime envelope, fallback tests, sidecar proof |
| incomplete | Tool display descriptors | `apply_patch` parsing remains Avalonia-local | Runtime descriptor facts, fallback tests, sidecar proof |
| under-proven | Runtime sidecar validation | Focused current-RID proof recorded; exact Windows/current-RID risk/no-env proof absent | Full relevant Windows/current-RID risk group and optional no-env proof |
| incomplete | Compaction snapshot restore proof | Route-backed facts exist; direct collapse-bearing snapshot roundtrip absent | Runtime/control snapshot roundtrip tests with compaction facts |
| accepted pre-release posture | Provider-only staged context | Public advanced custom-artifact seam remains | No action in this plan unless it blocks a route-first seam; future API stabilization owns keep/demote decisions |
| future-only | Public API minimization | Several advanced/deferred surfaces remain public | Do not work in this plan; future API stabilization after major features/reduction/review |
| incomplete | Historical docs supersession | Older plans still carry stale route/official-sidecar wording | Targeted banners/front-door links updated |
| debug-by-design | Sample starter polish | SampleHost remains debug/proof sample per user direction | Separate minimal starter only if later requested |
| discussion-needed | Provider-overflow proof | Not currently claimed; may need provider credentials/quota/cost and safe live test design | Decide whether it is required for the next acceptance target |
| discussion-needed | Windows accessibility/manual validation | Non-Windows accessibility is out of scope; Windows accessibility remains undecided | Decide whether current Windows-only accessibility proof is required |
| future-only | Release/non-Windows/speech/stable compatibility | Docs may exist as future/reference posture; current plan does not attempt these hard-descoped items | Separate future plan only if explicitly requested |

## Recommended Next Order
1. Add supersession banners to `plans/2026-04-28-implementation-gap-check-plan.md`, `plans/2026-04-27-deknot-closure-implementation-plan.md`, and hazardous visible-context/staged-context historical sections so future agents do not revive stale route or official-sidecar assumptions.
2. Run/record exact Windows/current-RID engineering risk validation for `Risk=RuntimeSidecar` and `Risk=TranscriptRendering`; run `Risk=TranscriptScroll` if route-backed collapse is considered scroll-material.
3. Add direct compaction-collapse snapshot export/import reprojection tests.
4. Choose and implement the next route-first seam: session event replay is the likely next correctness win; compose/command/tool descriptor seams are likely next code-reduction wins.
5. Discuss whether provider-overflow proof or Windows accessibility/manual validation is required for the next acceptance target; if yes, record the needed resources and blocker/bypass state before implementing around it.
6. Keep SampleHost framed as debug/proof unless a separate minimal starter is explicitly requested.
7. Keep API stabilization, CI/release, non-Windows, speech, and multi-RID/release sidecar work out of this plan. If any of those becomes necessary to complete another item, hard-stop and record a manual blocker/bypass ledger item instead of working around it.

## Validation Notes For This Gap Check
- This is a docs/review change only.
- Minimum validation is git diff/status review.
- No product build or test is required for this plan-only gap check.

## Completion Integrity Note
This gap check is complete only as a review artifact once committed. It does not close the gaps listed above. Future agents must treat each gap as incomplete until implementation, docs, validation, artifact proof, and safe handoff evidence are present.
