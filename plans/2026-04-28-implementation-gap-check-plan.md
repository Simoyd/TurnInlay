# Implementation Gap Check Plan

Date: 2026-04-28

## Supersession Note
This plan records the gap state before the route-first turn-boundary seam landed. For the current post-route-boundary gap view, use `plans/2026-04-28-post-route-boundary-gap-check-plan.md`.

The authoritative turn/work-boundary gap described below was later materially closed for the current-RID development path by `plans/2026-04-28-route-first-turn-boundary-seam-plan.md`. Session-scoped event cursor replay was later removed as an OpenCodeAvalonia-owned roadmap/gap item; current transport truth is best-effort session-filtered SSE plus local filtering, refresh/reconciliation, unfiltered fallback, and polling fallback. The remaining route-first gaps are compose resolution, command/action resolution, capability/session snapshot, tool display descriptors, and stronger validation/release proof.

Wave 1-6 cleanup supersession, 2026-05-02: this plan predates the cleanup-readiness waves recorded in `plans/2026-05-01-cleanup-readiness-lockdown-plan.md`. Treat stale body entries about public host command/list APIs, optional list methods, no package metadata/CI/accessibility/compatibility docs, incomplete `/turns` state, and `SampleOrchestration` routing as historical audit inputs unless repeated in the current cleanup-readiness plan or current authority docs.

## Purpose
Record the post-land implementation gap check for the work governed by:

- `plans/2026-04-27-code-reduction-deknot-options-plan.md`
- `plans/2026-04-27-locked-in-incomplete-work-plan.md`

The latest `origin/dev` work was merged into this thread's assigned worktree and reviewed with six focused xhigh review lanes. This plan is the new durable gap ledger for what did not reach 100% completion, with specific reasoning for why each gap remains incomplete.

This plan does not replace the original options and incomplete-work plans as history. It supersedes their stale completion status for the current post-land gap view.

## Review Method
- Fetched and merged latest `origin/dev` into the assigned task worktree.
- Dispatched six xhigh review lanes over runtime seams, locked incomplete work, docs truth, validation, control/API/sample cleanup, and sidecar artifact proof.
- Compared current code, tests, docs, CI/package metadata, and `plans/2026-04-27-deknot-closure-implementation-plan.md` against the two governing plans.
- Treated fake-server tests, source inspection, and documentation as insufficient for support claims that require current-RID custom sidecar artifact proof.

## Current Completion Judgment
The landed work completed a bounded deknot/readiness slice, not the full scope of either governing plan.

Completed or materially improved:
- Custom-sidecar-only policy and resolver posture are implemented and documented.
- Visible context sample path is aligned around no-reply message append, not provider-only staged context.
- Safe control cleanup removed dead converter/handler usage and replaced stringly block visibility binding.
- Release, accessibility, and compatibility reference docs now exist.
- Product package metadata and a first Windows CI workflow now exist.
- Sample/reference docs mostly distinguish landed `SampleHost` from rejected `SampleOrchestration`.

Not completed:
- The highest-benefit route-first runtime/code-reduction seams remain unimplemented or artifact-unproven.
- Several locked incomplete areas are now documented more honestly but still not proven, minimized, or release-ready.

## Major Remaining Gaps

### 1. Authoritative Runtime Seam Reduction Is Not Implemented
Status: incomplete.

Evidence paths:
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`
- `plans/2026-04-27-deknot-closure-implementation-plan.md`
- `plans/2026-04-27-code-reduction-deknot-options-plan.md`

What remains:
- Authoritative turn/work-boundary/compaction facts.
- Runtime compose resolver.
- Runtime command/action resolver.
- Coherent startup capability/session snapshot route.
- Tool display descriptors.

Why it is not 100% complete:
- The runtime still reconstructs work boundaries and compaction facts locally from message ids, parent/final-output relationships, compaction metadata, synthetic/replay markers, and idle state.
- The runtime transport intentionally preserves local filtering/reconnect/reconciliation and polling fallback instead of owning a replay protocol.
- The control still owns composer semantic parsing, command/action classification, and `apply_patch` display parsing.
- No route-containing custom sidecar artifact is proven for these seams, so deleting local fallback/reconstruction would violate the source-vs-artifact gate.

Done when:
- Each seam has an upstream/runtime route or event, normalized OpenCodeAvalonia contract, capability/fallback behavior, fake-server tests, and current-RID custom sidecar proof before fallback deletion or default-support claims.

### 2. Compaction Snapshot And Automatic Provider Compaction Proof Remain Incomplete
Status: incomplete.

Evidence paths:
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`
- `docs/reference/control-contract.md`
- `plans/2026-04-27-locked-in-incomplete-work-plan.md`

Why it is not 100% complete:
- Deterministic fake-server/runtime reconstruction and UI projection are covered, but the repo still lacks direct export/import reprojection proof for a compaction-collapse-bearing snapshot that restores `Compacted`, nested `Working`, final output, and expansion state from persisted facts.
- Live automatic provider overflow/replay through a packaged custom sidecar remains unproven and credentials/model-limit dependent.
- Current behavior is still OpenCodeAvalonia-side deterministic reconstruction, not an authoritative upstream turn/compaction seam.

Done when:
- Snapshot roundtrip tests prove compaction-collapse facts reproject correctly.
- Negative tests cover missing summary, multiple markers, missing final output, non-ready state, later prompt crossing, and ambiguous overflow behavior.
- Any automatic context-pressure compaction claim has live provider/custom-sidecar evidence or remains explicitly unclaimed.

### 3. Custom Sidecar Artifact Readiness Is Local/Advanced, Not Release-Grade
Status: incomplete.

Evidence paths:
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs`
- `scripts/ensure-opencode-dev-sidecar.ps1`
- `docs/reference/release-readiness.md`
- `docs/reference/compatibility-versioning.md`
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSmokeTests.cs`

Why it is not 100% complete:
- The custom-sidecar-only resolver exists, but published multi-RID custom sidecars are not available.
- Release download/cache behavior and checksum/signature or integrity policy are not implemented.
- Some live runtime smoke tests skip when `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` is unset, so they do not prove the default app-local one-step sidecar path by themselves.
- Unstamped custom artifacts rely mainly on custom version identity; that is acceptable for current advanced/dev posture but not a full artifact-integrity story.

Done when:
- Release posture either publishes reachable multi-RID custom artifacts with cache/integrity behavior and validation, or docs continue to explicitly limit the claim to pre-release local/dev custom sidecar support.

### 4. Provider-Only Staged Context Is Still Advanced, Not Default Public Support
Status: incomplete by design.

Evidence paths:
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `docs/reference/control-contract.md`
- `plans/2026-04-27-locked-in-incomplete-work-plan.md`

Why it is not 100% complete:
- The sample/debug context path no longer depends on provider-only staged context, which is correct.
- Provider-only staged context remains public/advanced and capability-gated, but release/default artifacts are not proven.
- Existing proof is current-RID or override-style, not published multi-RID release proof.

Done when:
- `StageContextAsync` is either locked as advanced custom-artifact/override-only in public API guidance or promoted only after default/release artifact proof exists.

### 5. Public API Minimization Is Documented, Not Closed
Status: incomplete.

Evidence paths:
- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `docs/reference/control-contract.md`
- `docs/reference/compatibility-versioning.md`

Why it is not 100% complete:
- `OpenCodeCommandSource.Host` remains public while host slash command execution is filtered and design-only.
- `StageContextAsync` remains public beside normal control methods even though it is advanced/provider-only.
- Supersession note, 2026-05-01 Wave 2 cleanup: optional public agent/command list methods have been removed; capabilities are now the discovery source for available agents and commands.
- Advanced host-provided `Session` compatibility is documented as preview/deferred, but there is no third-party session compatibility fixture or acceptance suite.

Done when:
- Every public control member, enum value, and optional session interface is classified as recommended, advanced preview, internal candidate, or deferred, and compatibility-sensitive removals/internalization decisions are made before stronger release claims.

### 6. Validation Coverage Is Not Sufficient For Stronger Claims
Status: incomplete.

Evidence paths:
- `docs/playbooks/test-selection.md`
- `.github/workflows/ci.yml`
- `plans/2026-04-27-deknot-closure-implementation-plan.md`

Why it is not 100% complete:
- `Risk=RuntimeSidecar` was not recorded for the latest landed state, and app-local default sidecar proof without `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` is not established in the current gap check.
- `Risk=ControlRichSurface` and `Risk=TranscriptScroll` were not recorded after transcript visibility/layout binding changes.
- CI workflow exists, but no actual GitHub Actions run evidence is recorded.
- Package validation is a pack smoke, not package content inspection for nuspec metadata, Source Link/symbol behavior, README/NOTICE inclusion, or sample package exclusion beyond observed pack output.
- Accessibility acceptance criteria exist, but manual screen-reader/focus checklist execution is not recorded.

Required validation for closure:
```powershell
dotnet restore OpenCodeAvalonia.sln
dotnet build OpenCodeAvalonia.sln --configuration Release --no-restore
dotnet test OpenCodeAvalonia.sln --configuration Release --no-build --filter "Speed!=Slow"
dotnet pack OpenCodeAvalonia.sln --configuration Release --no-build --output artifacts/packages
dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"
dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"
dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"
dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"
```

### 7. Docs Are Improved But Still Have Historical Contradiction Risk
Status: incomplete.

Evidence paths:
- `plans/2026-04-27-locked-in-incomplete-work-plan.md`
- `plans/2026-04-27-code-reduction-deknot-options-plan.md`
- `plans/2026-04-27-visible-context-history-remediation-plan.md`
- `plans/2026-04-27-context-byte-injection-real-implementation-plan.md`
- `plans/2026-04-27-staged-context-sidecar-completion-plan.md`
- `plans/2026-04-26-compaction-collapse-summary-ui-plan.md`
- `README.md`

Why it is not 100% complete:
- The locked-in incomplete plan still contains items that are now partially stale, including no-CI, no-package-metadata, no-accessibility-criteria, no-compatibility-doc, and missing `ActiveSessionId` inventory claims.
- Older visible-context and staged-context plans still contain official-sidecar or no-reply/staged-context wording that conflicts with the current custom-sidecar-only and visible-context sample truth.
- Older compaction UI plan wording still describes historical prompt-first or detail-bubble behavior rather than the current `Compacted - <summary preview>` disclosure-first projection.
- README links do not fully route readers to the newest release, accessibility, compatibility, and deknot implementation records.

Done when:
- Historical plans that contain hazardous stale instructions have clear supersession banners near the stale guidance, and current front-door docs route to the latest authority files.

### 8. Sample/Reference Starter Is Honest But Not Fully Simplified
Status: incomplete.

Evidence paths:
- `samples/OpenCodeAvalonia.SampleHost/MainWindow.axaml.cs`
- `samples/OpenCodeAvalonia.SampleHost/SampleHostSettings.cs`
- `tests/OpenCodeAvalonia.SampleHost.Tests/SampleHostTests.cs`
- `README.md`

Why it is not 100% complete:
- Sample docs now mostly describe `SampleHost` as landed and `SampleOrchestration` as rejected, but the host still carries debug chrome, navigation stack behavior, visible-context payload controls, and local operator defaults.
- The default workspace path remains machine-specific and the default preferred model remains local-operator-oriented.
- Runtime/sample tests cover visible context, but direct control-level tests for `AppendVisibleContextAsync` are thinner than staged-context method coverage.

Done when:
- Sample defaults are parameterized or clearly isolated as local debug defaults, debug chrome is explicitly framed as non-authoritative, and public `AppendVisibleContextAsync` has focused control-level coverage.

### 9. Accessibility And Compatibility Guidance Exists, But Execution Is Incomplete
Status: incomplete.

Evidence paths:
- `docs/reference/accessibility-acceptance.md`
- `docs/reference/compatibility-versioning.md`
- `docs/reference/release-readiness.md`

Why it is not 100% complete:
- Accessibility criteria are now documented, but manual Narrator/NVDA or platform assistive-technology results are not recorded.
- Compatibility guidance exists, but it explicitly preserves pre-release posture and does not claim stable API/package/sidecar compatibility.
- Release readiness docs are honest that stable package and sidecar release claims remain future work.

Done when:
- Accessibility acceptance results and stable compatibility gates are tied to release notes/package metadata before any stable downstream claim.

## Updated Work Ledger
| Status | Work item | Why not complete | Done when |
| --- | --- | --- | --- |
| incomplete | Authoritative turn/work-boundary seam | No upstream route or route-containing sidecar proof; local reconstruction remains required. | Route, normalized contract, fake-server tests, live current-RID custom proof, fallback deletion review. |
| incomplete | Compose resolver | Composer prompt-part, attachment, mention, and MIME semantics remain local. | Route-backed resolver with fallback tests and live proof before local parser removal. |
| incomplete | Command/action resolver | Aliases, disabled reasons, source handling, and dispatch distinctions remain control-owned. | Runtime resolver facts with wrong-route prevention tests. |
| incomplete | Capability/session snapshot route | Startup/snapshot still choreographs multiple calls and local projections. | Coherent runtime envelope, fallback tests, and sidecar proof. |
| incomplete | Tool display descriptors | `apply_patch` display parsing remains Avalonia-local. | Descriptor-bearing runtime/tool parts with fallback and live proof. |
| incomplete | Compaction snapshot restore proof | Existing tests do not directly prove collapse-bearing export/import reprojection. | Snapshot roundtrip and negative compaction tests. |
| incomplete | Automatic provider compaction proof | No packaged-binary provider overflow harness. | Live provider/custom-sidecar proof or explicit unclaimed state. |
| incomplete | Release sidecar readiness | No published multi-RID artifacts, cache/download path, or integrity stance. | Release artifact matrix and resolver/cache/integrity validation. |
| incomplete | Provider-only staged context default support | Advanced/current-RID or override proof only. | Public posture locked as advanced or release artifacts proven. |
| incomplete | Public API minimization | Host command placeholder, staged context, optional list methods, and host session compatibility remain preview/deferred. | API classification and compatibility decisions. |
| incomplete | Validation matrix | Several required risk/live/CI/manual/package-content validations are absent. | Commands and manual checks above are run or blockers recorded. |
| incomplete | Historical docs cleanup | Older plans still contain hazardous stale wording. | Supersession banners and front-door links added. |
| incomplete | Sample starter polish | Debug defaults/chrome remain local-operator-oriented. | Defaults parameterized or isolated and direct visible-context control tests added. |

## Recommended Next Order
1. Add supersession banners to hazardous historical visible-context, staged-context, and compaction plan sections so future agents stop reviving stale routes or UI projections.
2. Add focused `AppendVisibleContextAsync` control tests and run `Risk=ControlRichSurface` / `Risk=TranscriptScroll` after the recent binding changes.
3. Run app-local one-step sidecar proof and `Risk=RuntimeSidecar` without relying on `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` when claiming default dev path behavior.
4. Decide public API posture for `OpenCodeCommandSource.Host`, `StageContextAsync`, optional list methods, and advanced host-provided `Session` before release hardening.
5. Implement the route-first authoritative turn/work-boundary seam with source-vs-artifact matrix and live custom sidecar proof before deleting local reconstruction.
6. Only after route-first proof, continue with compose resolver, command/action resolver, snapshot, and tool display descriptor reductions.

## Completion Integrity Note
This gap check is complete as a review and planning artifact only. It does not implement the remaining gaps. Future agents must not treat the existence of this plan as evidence that the listed gaps are closed.
