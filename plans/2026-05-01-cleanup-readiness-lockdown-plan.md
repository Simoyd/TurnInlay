# Cleanup Readiness And Lockdown Plan

Date: 2026-05-01

Branch: `ai/cleanup-readiness-plan`

Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-cleanup-readiness-plan`

Status: Wave 1 closure packages W1E-W1G are implemented and validated, including the final residual bridge external-open redaction and historical-plan supersession fixes on branch `ai/wave1-final-gap-fix`; W1H structured diagnostics redaction hardening is implemented and validated on `ai/structured-diagnostics-redaction`; Wave 2 is implemented, validated, and locally committed on `ai/wave2-cleanup-readiness`; Wave 3 is implemented on `ai/wave3-cleanup-readiness`; Wave 4 retry commit `40b9907` is preserved as partial Wave 4 baseline progress, 4A is complete on commit `0c5f567faf0f95154c54f67ad364394150ea91d8`, 4B projection extraction is implemented on `ai/wave4-4b-projection`, 4D code-behind partial continuation is implemented on `ai/wave4-4d-codebehind`, 4C render/view-item splitting is implemented on `ai/wave4-4c-render-split`, Wave 5B route-support truth is implemented on the coordinator branch, Wave 5A minimal command/action fail-closed hardening is implemented on the coordinator branch without adding fake resolver routes, Wave 5C minimal fallback-only session-filtered SSE is implemented on the coordinator branch and full cursor replay is removed as an OpenCodeAvalonia-owned roadmap item, Wave 5D local descriptor rendering is implemented on the coordinator branch without runtime parser or sidecar support claims, Wave 6A fuller `OpenCodeRuntimeSession` partial decomposition is implemented on the coordinator branch as a move-only split, Wave 6B diagnostics builder isolation is implemented on the coordinator branch without behavior/API/sample endpoint changes, Wave 6D XAML resource/style extraction is implemented on the coordinator branch without visual/behavior changes, the docs-only future-consideration promotion gate is implemented on the coordinator branch, the docs-only debug-host/Zellij-sample-host split decision is implemented on the coordinator branch, the docs-only sample common-code product-boundary decision is implemented on the coordinator branch, and the docs-only `SampleOrchestration` rejection is implemented on the coordinator branch.

Host split update, 2026-05-02: the user promoted the host direction after Wave 5: keep a separate one-control debug host and make the richer public sample host the Zellij-parity shell. This docs-only update records the decision and routing without physically renaming or splitting projects and without creating `SampleOrchestration`; project renames are deferred until sample-host implementation work resumes. Follow-up user decision: `SampleOrchestration` is rejected, not deferred.

## Purpose

This plan turns the 2026-05-01 cleanup/readiness audit into a structured, agent-dispatchable implementation program. The goal is to make the repo clean and locked down before any later move from the current one-control debug/proof host toward a fuller sample layout host.

The cleanup target is current code/design quality, API discipline, capability truth, sample/debug boundary clarity, and validation posture. This plan does not design the next host.

## Non-Goals

- Do not design or implement a new sample layout host.
- Do not create `samples/OpenCodeAvalonia.SampleOrchestration`, its tests, or an equivalent sample orchestration layer.
- Do not add host tool override/control, host slash command execution, a host command provider, or an embedded terminal.
- Do not claim release-grade sidecar distribution, package-managed sidecar acquisition, multi-RID sidecar support, stable `1.0` API compatibility, or formal accessibility validation.
- Do not rewrite historical plans wholesale; add targeted supersession notes only when old current-routed text is hazardous.
- Do not port upstream TUI/app-shell logic into the Avalonia control.

The host split decision changes future routing, not current cleanup implementation scope: the debug host and Zellij-parity sample host split still needs a later implementation plan for project naming, migration order, tests, README updates, and the actual sample shell work.

## Current Evidence

This plan began from two read-only xhigh-intent investigation waves and now also records post-implementation read-only Wave 1 closure reviews. The investigation agents did not mutate files, fetch, restore, build, test, initialize submodules, commit, or clean up worktrees.

| Wave | Lane | Task id | Scope | Result summary |
| --- | --- | --- | --- | --- |
| 1 | API surface lane | `session-id-1178` | Core/control public surface | Found public future-only command/navigation/list/selection/staged/model/helper surfaces and docs classification gaps. |
| 1 | Runtime seam lane | `session-id-1177` | Runtime capability and sidecar seams | Found optimistic visible-context/runtime-action capabilities, recall discovery mismatch, stale runtime-cache tests, and the `OpenCodeRuntimeSession` knot. |
| 1 | Control compaction lane | `session-id-1176` | Control/transcript cleanup | Found dead `CompactionEvent` residue, projection/XAML/test monoliths, diagnostics coupling, and non-virtualized transcript risk. |
| 1 | Sample docs lane | `session-id-1175` | Sample/debug host and docs | Found machine-specific sample defaults, diagnostics wording/exposure issues, stale plan routing, deferred path hazards, and placeholder files. |
| 2 | API work packages | `session-id-1174` | API implementation packaging | Produced command-surface, dead-member, list-method, helper-lockdown, and preview-classification packages. |
| 2 | Runtime work packages | `session-id-1173` | Runtime implementation packaging | Produced sidecar cleanup, route latch, recall, command/action resolver, snapshot, event transport, descriptor, and runtime split packages. |
| 2 | Control work packages | `session-id-1172` | Control implementation packaging | Produced preflight, compaction-event removal, test split, projection split, partial split, diagnostics isolation, virtualization, and XAML extraction packages. |
| 2 | Sample docs packages | `session-id-1171` | Sample/docs implementation packaging | Produced sample startup, diagnostics, visible-context fallback, docs-routing, and `.gitkeep` cleanup packages. |
| Wave 1 closure | Gap review | `session-id-1170` | Read-only Wave 1 implementation gap analysis | Found one blocking diagnostics path-redaction gap, one visible `ControlBuiltin` label gap, and one current-routed stale-plan gap. |
| Wave 1 closure | Closure planning | `session-id-1169` | Read-only Wave 1 remaining-gap closure planning | Bottomed out W1E-W1G as the minimal packages needed to make Wave 1 100%. |
| Wave 2 closure | Final gap review | `session-id-1168` | Read-only Wave 2 implementation gap analysis after coordinator integration | Found no Wave 2 blocking gaps; residual risk limited to relying on recorded validation because the lane was read-only. |
| Future-consideration gate | Workflow policy lane 1 | `session-id-1167` | Read-only xhigh review of speculative/future-context workflow risks | Proposed a stop/ask gate, practical taxonomy, decision record, playbook, AGENTS updates, active-plan ledger, and plan-index routing. |
| Future-consideration gate | Workflow policy lane 2 | `session-id-1166` | Independent read-only xhigh review of promotion-only gate wording | Recommended a concise promotion-only gate, decision record, playbook, plan ledger, and docs routing without broad workflow rewrites. |

## Dispatch Rules For This Plan

- Use at most four subagents at once.
- Each subagent owns one bounded work package or review lane.
- Read-only lanes may inspect the coordinator's current task worktree and must not mutate files.
- Write-capable parallel implementation requires separate agent threads with separate task worktrees and task branches. The coordinating integration agent remains responsible for synthesis, durable docs, validation, branch handoff, and completion integrity.
- Each nontrivial write package must have a flat done ledger and `Manual Blocker And Bypass Ledger` in its active plan or branch handoff.
- Any upstream OpenCode source package must follow the upstream submodule publication and runtime artifact intake policies, including a source-vs-artifact matrix and live current-RID custom-sidecar proof or fail-closed gating.

## Future Consideration Promotion Gate Policy Update

Date: 2026-05-02

Scope: docs-only semantic workflow-policy update. No product code, tests, scripts, sample behavior, sidecar policy, branch/worktree mechanics, merge/cleanup procedure, or completion-integrity semantics changed beyond adding the promotion gate.

Lane synthesis:

- Lane count: 2 read-only xhigh lanes, satisfying the foundational workflow-policy change gate.
- Lane 1 (`session-id-1167`) emphasized a stop/ask rule, practical taxonomy, decision record, playbook, compact `AGENTS.md` additions, plan ledger, and `plans/README.md` route.
- Lane 2 (`session-id-1166`) independently recommended a promotion-only gate with concise `AGENTS.md` wording, a decision record, playbook, plan ledger, and docs routing.
- Coordinator synthesis selected the shared minimal path: add one durable decision record, one focused playbook, compact `AGENTS.md` mandatory rules, docs/plan routing, and this active-plan evidence section.

Policy result: future-looking, deferred, maybe-someday, research-only, historical, external/upstream-owned, or transient conversational items are not current obligations by default. Agents must stop and ask before promoting one into active implementation scope, a current gap, roadmap obligation, public API or compatibility promise, validation requirement, current-plan routing, or completion criteria. Routine current-scope work, targeted supersession notes, and wording that clearly labels items as future-only or out of scope do not require stopping.

Future-consideration classification ledger:

| Item | Classification | Promotion decision needed? | Current-scope effect | User decision/evidence | Durable record |
| --- | --- | --- | --- | --- | --- |
| Speculative future/deferred/transient items in plans and chat | User decision needed before promotion | No for this docs-only gate; yes for future work that would depend on one | Adds a workflow stop/ask rule only; no future item was promoted into implementation scope | Current user explicitly requested this gate and supplied two read-only xhigh lane ids | `docs/decisions/2026-05-02-future-consideration-promotion-gate.md`, `docs/playbooks/future-consideration-promotion-gate.md`, `AGENTS.md`, and this plan |
| Event cursor replay | Superseded/removed external/upstream-owned possibility | No | Remains removed as an OpenCodeAvalonia-owned roadmap item; the new gate does not reintroduce it | User explicitly said not to reintroduce event cursor replay as a roadmap item | Existing event cursor replay cleanup section plus `docs/playbooks/future-consideration-promotion-gate.md` examples |

Future-consideration gate done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Verify assigned worktree and branch | Complete | `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short` showed `C:/Users/operator/source/repos/worktrees/OpenCodeAvalonia-cleanup-readiness-plan`, branch `ai/cleanup-readiness-plan`, and clean initial status. | None. |
| Record review-lane evidence | Complete | Lane ids, scopes, and synthesis are recorded in the evidence table and this section. | None. |
| Add future-consideration decision record | Complete | Added `docs/decisions/2026-05-02-future-consideration-promotion-gate.md`. | None. |
| Add future-consideration playbook | Complete | Added `docs/playbooks/future-consideration-promotion-gate.md` with taxonomy, stop/ask rule, transient conversation handling, ledger template, and examples. | None. |
| Update `AGENTS.md` compact mandatory rules | Complete | Added current-truth route, fundamental guardrails, a focused workflow subsection, and workflow-policy gate routing. | None. |
| Update docs and plan routing | Complete | Updated `docs/README.md`, `docs/decisions/README.md`, `plans/README.md`, `docs/playbooks/agent-dispatch-prompt-standard.md`, and `docs/playbooks/docs-maintenance.md`. | None. |
| Preserve scope constraints | Complete | No product code, tests, scripts, sample behavior, sidecar policy, branch/worktree mechanics, merge/cleanup procedure, or broader completion-integrity semantics changed; event cursor replay remains removed. | None. |
| Validate docs-only change | Complete after final validation | Required docs-only validation commands are recorded below. | None after local commit. |
| Commit local handoff | Complete after local commit | Final response records the commit hash. | None after commit. |

Future-consideration gate validation evidence:

- `git status --short`: reviewed before commit; final status after commit is recorded in the final response.
- `git diff --check`: passed with LF-to-CRLF normalization warnings only for touched docs files; no whitespace errors.
- `git grep -n -E "^(<<<<<<<|=======|>>>>>>>)" -- AGENTS.md docs plans/README.md plans/2026-05-01-cleanup-readiness-lockdown-plan.md`: passed, no matches.
- Targeted gate/routing grep for `Future Consideration Promotion Gate|future-consideration promotion gate|future-looking|transient conversational|promotion decision`: passed, with matches in `AGENTS.md`, the new decision, the new playbook, docs indexes/playbooks, `plans/README.md`, and this plan.
- Build/tests: not run, not applicable because this was docs-only and changed no code, scripts, tests, samples, or sidecar behavior.

Future-consideration gate Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Debug Host And Zellij Sample Host Split Update

Date: 2026-05-02

Scope: docs-only product/sample routing update. No project rename, file move, sample-host implementation, Zellij layout implementation, `SampleOrchestration` creation, code, tests, scripts, sidecar behavior, release claim, or public control/runtime contract changed.

Decision result: keep a separate one-control debug host role for smoke/debug/dev-sidecar proof, and route the richer public sample host direction toward Zellij parity. The currently landed `samples/OpenCodeAvalonia.SampleHost` remains the debug/proof implementation until sample-host work resumes and a later implementation plan handles physical project naming, migration order, tests, and README/run-command updates.

`SampleOrchestration` clarification: it is rejected, not deferred. It is not a current project, not required by the host split, not something to create from old canonical-layout plans, and not future sample-host scope.

Host split done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Record durable decision | Complete | Added `docs/decisions/2026-05-02-debug-host-and-zellij-sample-host-split.md`. | None for docs routing. |
| Promote Zellij sample direction without implementation creep | Complete | Updated the Zellij decision, decision index, product boundary, current-state, repo map, docs index, README, website handoff, `AGENTS.md`, and plan routing to say Zellij parity is the future richer sample-host direction, not current code or reusable-control scope. | Implement only in a later sample-host plan. |
| Preserve debug-host role | Complete | Docs now route the landed one-control `SampleHost` behavior to the future debug-host role and defer physical renaming/splitting until sample-host work resumes. | Later implementation should decide whether to rename or copy the current project. |
| Clarify `SampleOrchestration` | Superseded by rejection | The later user decision rejects `SampleOrchestration`; see the rejection section below. | Do not create it. |
| Validate docs-only update | Complete after final validation | Required docs-only validation is recorded below. | None after local commit. |
| Commit local handoff | Complete after local commit | Final response records the commit hash. | None after commit. |

Host split validation evidence:

- `git diff --check`: passed with LF-to-CRLF normalization warnings only.
- `git grep -n -E "^(<<<<<<<|=======|>>>>>>>)" -- .`: passed, no matches.
- Targeted routing grep for `debug host`, `Zellij`, `SampleOrchestration`, and `2026-05-02-debug-host-and-zellij-sample-host-split`: reviewed after edits.
- Build/tests: not run, not applicable because this was docs-only and changed no code, scripts, tests, samples, sidecar behavior, or runtime/control contracts.

Host split Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | User explicitly promoted the split and deferred renames until sample-host work resumes | Clear | Continue |

## Sample Common-Code Product Boundary Update

Date: 2026-05-02

Scope: docs-only product/sample policy update. No project rename, file move, sample-host implementation, `SampleOrchestration` creation, code, tests, scripts, sidecar behavior, release claim, or public control/runtime contract changed.

Decision result: no sample orchestration layer by default. If DebugHost and SampleHost repeat runtime/session/control integration code, that is evidence to improve product code under `src/`, not to add a layered sample project. Shared sample code is allowed only for sample-shell/demo convenience such as sample CLI parsing, debug log display, demo panel models, or Zellij sample layout loading.

Sample common-code done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Record durable decision | Complete | Added `docs/decisions/2026-05-02-sample-common-code-product-boundary.md`. | None for docs routing. |
| Update product/sample policy docs | Complete | Updated `AGENTS.md`, current-state, product-boundary, repo-map, README, decision index, and plan routing. | None. |
| Preserve `SampleOrchestration` non-default posture | Superseded by rejection | Product-worthy integration duplication still belongs under `src`, but `SampleOrchestration` is rejected. | Do not create it. |
| Validate docs-only update | Complete after final validation | Required docs-only validation is recorded below. | None after local commit. |
| Commit local handoff | Complete after local commit | Final response records the commit hash. | None after commit. |

Sample common-code validation evidence:

- `git diff --check`: passed with LF-to-CRLF normalization warnings only.
- `git grep -n -E "^(<<<<<<<|=======|>>>>>>>)" -- .`: passed, no matches.
- Targeted routing grep for `sample common-code`, `SampleOrchestration`, `belongs under src`, and `sample-shell/demo`: reviewed after edits.
- Build/tests: not run, not applicable because this was docs-only and changed no code, scripts, tests, samples, sidecar behavior, or runtime/control contracts.

Sample common-code Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | User explicitly requested this policy lock | Clear | Continue |

## SampleOrchestration Rejection Update

Date: 2026-05-02

Scope: docs-only product/sample policy update. No project rename, file move, sample-host implementation, code, tests, scripts, sidecar behavior, release claim, or public control/runtime contract changed.

Decision result: `samples/OpenCodeAvalonia.SampleOrchestration` is rejected, not deferred. Do not create that project, a test project, layer, package, namespace, or equivalent shared sample orchestration engine. Reusable integration belongs under `src/`; sample-shell/demo convenience stays inside DebugHost or the Zellij sample host.

SampleOrchestration rejection done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Record durable rejection decision | Complete | Added `docs/decisions/2026-05-02-sample-orchestration-rejected.md`. | None. |
| Update current authority docs | Complete | Updated `AGENTS.md`, README, current-state, product-boundary, repo-map, decision index, future-consideration playbook, website handoff, plan routing, and this active plan. | None. |
| Preserve historical evidence without routing through it | Complete after validation | Historical plans may still mention the old idea as history, but current authority rejects it. | None. |
| Validate docs-only update | Complete after final validation | Required docs-only validation is recorded below. | None after local commit. |
| Commit local handoff | Complete after local commit | Final response records the commit hash. | None after commit. |

SampleOrchestration rejection validation evidence:

- `git diff --check`: passed with LF-to-CRLF normalization warnings only.
- `git grep -n -E "^(<<<<<<<|=======|>>>>>>>)" -- .`: passed, no matches.
- File/project search for `SampleOrchestration`: no physical files, `.cs`, `.csproj`, `.sln`, `.props`, or `.targets` references; Markdown references are current rejection/policy text or historical evidence.
- Build/tests: not run, not applicable because this was docs-only and changed no code, scripts, tests, samples, sidecar behavior, or runtime/control contracts.

SampleOrchestration rejection Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | User explicitly rejected `SampleOrchestration` permanently | Clear | Continue |

## Local Current-RID Sidecar Proof Hardening

Date: 2026-05-02

Scope: local current-RID sidecar proof only. No CI, multi-RID, release packaging, release signing, release download, or real LLM/provider proof is added or claimed. The proof path uses the existing Debug SampleHost ensure-sidecar target and the selected app-local/override custom sidecar artifact for the host RID.

Implementation result: `Risk=RuntimeSidecar` live artifact tests no longer silently return when `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` is missing or invalid. Strict helper coverage accepts either an artifact-root directory or the exact executable path, matching resolver behavior. Shared resolver assertions now require current RID metadata, a selected custom `1.14.24-avalonia.20260427.1` or stamped `1.14.24-avalonia.dev` version, an existing executable, containment under the supplied artifact root or exact executable match, override-source resolution, no poisoned `PATH` resolution, and no `upstream/opencode` source-launch path. The start/create/stream/cancel smoke test now uses the local fake OpenAI-compatible provider with `OPENCODE_CONFIG_CONTENT`, `OPENCODE_DISABLE_PROJECT_CONFIG=1`, and `PreferredModel = test/test-model` instead of real provider credentials. The strict fake-provider cancel proof exposed and fixed a runtime local-state issue where a successfully aborted latest prompt could continue to be treated as an unfinished latest turn after upstream returned idle.

Proof asset root: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-cleanup-readiness-plan\samples\OpenCodeAvalonia.SampleHost\bin\Debug\net8.0\runtimes\win-x64\native`.

Sidecar version/provenance: `opencode.exe --version` reported `1.14.24-avalonia.dev`; app-local stamp recorded `runtimeIdentifier=win-x64`, `parentGitlink=22e515ae8b2b64d766ae2fd198aa0b68eb50c71b`, `upstreamCommit=22e515ae8b2b64d766ae2fd198aa0b68eb50c71b`, and executable SHA-256 `98AB397880DD38F33FFEBE154F72E2B86116D9966570504745C1604DCFD2C2B4`.

Validation evidence:

- `Remove-Item Env:\OpenCodeAvaloniaEnsureDevSidecar -ErrorAction SilentlyContinue; dotnet build "samples/OpenCodeAvalonia.SampleHost/OpenCodeAvalonia.SampleHost.csproj" -c Debug -m:1`: passed; refreshed app-local `win-x64` sidecar and smoke-tested `1.14.24-avalonia.dev`.
- `$rid = "win-x64"; $env:OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT = <proof asset root>; $env:OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH = "0"; $env:OpenCodeAvaloniaEnsureDevSidecar = "false"; dotnet build "OpenCodeAvalonia.sln" -m:1 /p:OpenCodeAvaloniaEnsureDevSidecar=false`: passed, 0 warnings, 0 errors, after the final runtime cancellation-state fix.
- Initial `dotnet test "OpenCodeAvalonia.sln" --no-build --filter "Risk=RuntimeSidecar" -m:1` attempt failed the converted fake-provider cancel proof because runtime state stayed `Running` after `/abort` succeeded and upstream settled idle; the runtime now records the cancelled latest prompt so an aborted prompt is not treated as an unfinished latest turn once upstream is idle.
- Focused rerun `dotnet test "OpenCodeAvalonia.sln" --no-build --filter "FullyQualifiedName~CustomSidecarArtifactCanStartCreateStreamAndCancelWithFakeProvider" -m:1`: passed, 1 test.
- `dotnet test "OpenCodeAvalonia.sln" --no-build --filter "Speed!=Slow" -m:1`: passed after the final fix, 324 tests across Core, Runtime, Controls, and SampleHost projects.
- `dotnet test "OpenCodeAvalonia.sln" --no-build --filter "Risk=RuntimeSidecar" -m:1`: passed, 9 Runtime tests; other projects reported no matching tests.
- `git diff --check`: passed with line-ending normalization warnings only.
- Conflict-marker search `^(<<<<<<< .+|=======$|>>>>>>> .+)` across code/docs/project/script file types: passed, no matches.

Local current-RID sidecar proof done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Verify assigned worktree and branch | Complete | `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short` showed the assigned worktree on `ai/cleanup-readiness-plan` with clean initial status. | None. |
| Strict asset-root handling | Complete | `GetRequiredArtifactRoot(testName)` fails when `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` is missing/invalid and accepts a directory root or exact executable path; `Risk=RuntimeSidecar` passed with the app-local native directory set. | None. |
| Centralized resolver assertions | Complete | `AssertResolvedCustomOverrideSidecarAsync` checks current RID, custom version prefix, executable existence, artifact-root containment/exact path, override source, poisoned `PATH` avoidance, and no `upstream/opencode` source path. | None. |
| Fake-provider start/stream/cancel proof | Complete | `CustomSidecarArtifactCanStartCreateStreamAndCancelWithFakeProvider` uses fake provider config and delayed fake response for cancellation proof; focused rerun and full RuntimeSidecar group passed. | None. |
| Runtime cancellation state after abort | Complete | Runtime now records the cancelled latest prompt so a successfully aborted prompt is not treated as an unfinished latest turn once upstream is idle. | None. |
| Keep route tests fake/local and strict | Complete | Staged-context route, staged injection, visible context, and authoritative turn tests use strict asset-root helper; provider-request tests continue using the fake provider. | None. |
| Preserve non-live metadata/fail-closed tests | Complete | Current-RID metadata, official-version rejection, gitlink match, and no-custom-sidecar fail-closed tests do not require asset root; the fail-closed test still unsets it. | None. |
| Update docs and active plan | Complete | Updated test-selection, current-state, compatibility/versioning, release-readiness, and this plan with local/current-RID-only strict proof posture; final diff/conflict checks passed. | None. |
| Validate and commit local handoff | Complete after local commit | Required proof/build/test/diff checks are recorded here and final response records the commit hash. | None after commit. |

Local current-RID sidecar proof Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Real LLM/provider quality proof | Real provider behavior, model quality, quota, auth, and live LLM output quality | Later manual live LLM testing by the user | This scoped lane is explicitly local current-RID sidecar proof only and must not require provider credentials | Fake OpenAI-compatible provider proves artifact startup, resolver identity, route behavior, request injection, streaming, and cancellation only | User-approved scope says no real LLM/provider requirement; user will test manually later | Out of scope for this lane; no open blocker | Do not add provider credentials; report fake-provider proof boundary |

## Final Local Plan Closeout

Date: 2026-05-02

Scope: local closeout of this six-wave cleanup/readiness lockdown plan before the requested merge-to-`origin/dev` handoff. This closeout records that Waves 1-6, Wave 6E, Wave 2-5 gap closure, final deep-dive audit follow-up, and local current-RID sidecar proof hardening are complete on the task branch. It does not claim release-grade sidecar distribution, CI coverage, multi-RID support, real LLM/provider quality, formal accessibility validation, stable `1.0`, transcript virtualization, merge/push/root sync, or worktree cleanup until those workflows actually occur.

Final closeout evidence:

| Evidence | Result |
| --- | --- |
| Final read-only deep-dive audit | `session-id-1165` found no unresolved six-wave plan gaps and answered that the plan can be closed locally. |
| Local sidecar proof follow-up | Commit `4db3f14` hardened strict current-RID sidecar tests and recorded app-local `win-x64` proof with fake provider, not real LLM/provider proof. |
| Plan index/current-state routing | `plans/README.md` now labels this plan as a closed local implementation record, and `docs/architecture/current-state.md` says the six-wave supersession cleanup scope is closed while retaining `plans/README.md` as the route for old dated plans. |

Final local closeout done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Confirm six-wave scope closure | Complete | Final xhigh deep-dive audit found no unresolved gaps after the sidecar proof hardening follow-up. | None for local closeout. |
| Preserve future-scope boundaries | Complete | This plan keeps transcript virtualization, real LLM/manual QA, release-grade sidecar distribution, CI, multi-RID, stable API, formal accessibility, debug/sample host split implementation, and Zellij host implementation out of completed scope. | Reopen only through future explicit plans/user promotion. |
| Update repo docs for closeout | Complete | This final closeout section, `plans/README.md`, and `docs/architecture/current-state.md` record the closed-local status. | None after local closeout commit. |
| Validate docs-only closeout | Complete after validation | `git diff --check` and conflict-marker search are required for this final docs-only closeout. | None after validation. |
| Commit local closeout handoff | Complete after local commit | Final response records the commit hash and any merge-to-`origin/dev` result. | None after commit. |

Final local closeout Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue to requested merge-to-`origin/dev` workflow |

## Done Ledger

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Read AGENTS/current authority docs before substantive work | Complete | Coordinator read `AGENTS.md`, `docs/README.md`, current-state, product-boundary, control-contract, and `plans/README.md`. | None for this plan branch. |
| Create isolated task worktree | Complete | `ai/cleanup-readiness-plan` in `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-cleanup-readiness-plan`. | None. |
| Run xhigh investigation waves with max four agents at once | Complete | Wave table above; two waves of four agents each. | Future implementation waves should follow the same cap. |
| Create durable cleanup/readiness plan | Complete | This file plus the `plans/README.md` current-routing row. | None for the planning artifact; implementation packages remain pending. |
| Implement Wave 1 cleanup packages | Complete | Packages 1A-1D completed in the coordinator branch; W1E-W1G completed in closure branches, with final residual fixes on `ai/wave1-final-gap-fix`. | None for Wave 1. |
| Validate Wave 1 cleanup packages | Complete | Original 1A-1D validation plus final W1E/W1G validation evidence recorded below. | None for Wave 1. |
| Commit Wave 1 implementation packages | Complete | Coordinator commits `c5d77ab5d74d` and `53244a2f3d9d`; final residual closure is committed by the `ai/wave1-final-gap-fix` local task branch handoff. | None for Wave 1. |
| Harden SampleHost diagnostics debug-log redaction metadata | Complete | W1H branch `ai/structured-diagnostics-redaction` adds structured debug-log metadata while preserving visible `_debugEntries` strings; validation evidence is recorded below. | None after the task-branch handoff commit. |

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

Status: Complete. Read-only closure review verified that packages 1A-1D moved the branch in the right direction; implementation branch `ai/wave1-closure-impl` then closed W1E-W1G on top of coordinator commit `003452cbc6bc`.

Questions for user before implementation: none. The remaining items are routine repo-local corrections under the existing Wave 1 scope.

Manual blocker/bypass ledger impact: none. No provider credential, live sidecar proof, upstream publication, external mutation, formal accessibility validation, or manual QA is required for this closure.

| Gap | Severity | Expected done state | Current evidence | Missing proof | Next closure step |
| --- | --- | --- | --- | --- | --- |
| Diagnostics path redaction is closed | High | `IncludePaths=false` diagnostics contain no file target, workspace/storage root, control external-open target, bridge external-open target, bearer token, or path-bearing debug-log text. | `SampleHostDiagnosticsRequest.IncludePaths` now flows to control capture options; file diagnostics gate `FileTarget` on `IncludePaths`; sample debug-log export redacts diagnostics tokens and path-bearing workspace/storage/control external-open/bridge external-open text unless paths are explicitly requested. | Controls/SampleHost tests cover file-target path suppression, explicit path opt-in, and debug-log path/token redaction including the bridge `bridge external open: {Kind} {Target}{context}` shape. | None. |
| Private composer built-in labels are closed | Medium | User-facing composer suggestion metadata does not show `ControlBuiltin`. | Control-local `/new` shows `Control`; runtime-backed action slash affordances show `Session action`; tests assert the user-facing labels and negatively assert the stale placeholder. | Controls tests passed. | None. |
| Current-routed historical plan supersession is closed | Low | Current-routed docs do not contradict removed `OpenCodeCommandSource.Host` or no-arg SampleHost default behavior. | The code-reduction and locked-in incomplete plans now have targeted supersession notes for both stale current facts while preserving historical context. | Stale-wording search found remaining hits only as supersession notes, completion evidence, or historical work-package context. | None. |

| Package | Status | Owner model | Likely files | Implementation steps | Required validation | Done when |
| --- | --- | --- | --- | --- | --- | --- |
| W1E. Diagnostics path-redaction closure | Complete | Closure implementation branch `ai/wave1-closure-impl`; final residual bridge redaction branch `ai/wave1-final-gap-fix`. | `src/OpenCodeAvalonia.Controls/OpenCodeControlDiagnostics.cs`; `src/OpenCodeAvalonia.Controls/OpenCodeControl.Diagnostics.cs`; `samples/OpenCodeAvalonia.SampleHost/SampleHostDiagnostics.cs`; `samples/OpenCodeAvalonia.SampleHost/MainWindow.axaml.cs`; Controls and SampleHost tests; diagnostics playbook; this plan. | Added `IncludePaths` to control diagnostic capture options; passed `SampleHostDiagnosticsRequest.IncludePaths` through using named arguments; gated file diagnostic `FileTarget` on `IncludePaths`; redacted path-bearing debug-log content when `IncludePaths=false`; added bridge external-open target redaction for `bridge external open: {Kind} {Target}{context}`; updated diagnostics wording. | Build, focused redaction test, SampleHost tests, fast suite, `git diff --check`, and stale-wording search recorded below. | Copy/HTTP diagnostics with `includePaths=false` contain no file targets, workspace/storage roots, control external-open targets, bridge external-open targets, bearer tokens, or path-bearing debug-log text; `includePaths=true` remains explicit opt-in. |
| W1F. Composer private-label cleanup | Complete | Closure implementation branch `ai/wave1-closure-impl`. | `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`; Controls tests; this plan. | Replaced visible `KindText` values of `ControlBuiltin` with `Control` for `/new` and `Session action` for runtime-action slash affordances; kept private internal type names; updated assertions and added negative assertions. | Controls tests and fast suite recorded below. | No visible composer suggestion row shows `ControlBuiltin`, and control/runtime action execution behavior is unchanged. |
| W1G. Current-routed plan supersession | Complete | Closure implementation branch `ai/wave1-closure-impl`; final residual supersession branch `ai/wave1-final-gap-fix`. | `plans/2026-04-27-code-reduction-deknot-options-plan.md`; `plans/2026-04-27-locked-in-incomplete-work-plan.md`; `plans/2026-04-28-post-route-boundary-gap-check-plan.md`; this plan. | Added targeted supersession notes so current-routed docs no longer state the removed command-source placeholder or old no-arg SampleHost workspace/autostart default as current facts; preserved historical context and kept the sample preferred model default out of this stale-default issue. | `git diff --check`; stale-wording search recorded below; bundled with full Wave 1 closure validation. | Current-routed docs agree with current Wave 1 code facts while preserving historical execution evidence. |

Wave 1 closure boundaries:
- Do not design or implement a future host layout.
- Do not add a host command provider, host command executor, host tool override, embedded terminal, or mutating diagnostics endpoint.
- Do not move Wave 2+ items into this closure, including optional list-method collapse, runtime capability latches, recall cleanup, visible-context fallback cleanup, API preview classification, helper lockdown, decomposition, virtualization, or runtime route additions.
- Do not change upstream OpenCode or sidecar artifact behavior.
- Do not remove or redesign the SampleHost debug diagnostics surface; only make its current redaction claims true.
- Do not remove the sample default preferred model as part of Wave 1 unless scope is explicitly expanded; the Wave 1 default-workspace issue is only the old no-arg workspace/autostart posture.
- Do not rewrite historical plans wholesale; only correct current-routed hazardous stale wording.

Wave 1 100% gate: packages 1A-1D plus W1E-W1G are implemented, docs are current, required validation passes or is honestly recorded, the manual blocker/bypass ledger is clear, and the task branch is committed locally.

Closure validation evidence from `ai/wave1-closure-impl`:
- `dotnet build OpenCodeAvalonia.sln`: passed with existing `NU1900` package-vulnerability feed warnings for `https://www.myget.org/F/discord-net/api/v3/index.json`; the Debug sample build refreshed the repo-local current-RID dev sidecar in the task worktree.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --no-build`: passed, 172 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.SampleHost.Tests/OpenCodeAvalonia.SampleHost.Tests.csproj --no-build`: passed, 16 tests.
- First `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test OpenCodeAvalonia.sln --no-build --filter "Speed!=Slow"` attempt failed one runtime streaming timeout and one Avalonia headless cross-thread initialization failure during parallel project execution; both failed tests passed when rerun by exact name.
- Rerun `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test OpenCodeAvalonia.sln --no-build --filter "Speed!=Slow"`: passed, 292 tests across Core, Runtime, Controls, and SampleHost test projects.
- `git diff --check`: passed with line-ending normalization warnings only.
- Stale-wording search for exact hazardous current claims found no exact public-command-source claim; remaining machine-specific workspace-default wording is in a targeted supersession note or historical context rather than current fact.

Final residual validation evidence from `ai/wave1-final-gap-fix`:
- First focused redaction-test attempt hit a local `VBCSCompiler` file lock before test execution; `dotnet build-server shutdown` cleared the lock.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.SampleHost.Tests/OpenCodeAvalonia.SampleHost.Tests.csproj --filter "FullyQualifiedName~DiagnosticsLogExportRedactsPathsWhenPathInclusionIsDisabled"`: passed, 1 test.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build OpenCodeAvalonia.sln`: passed with 0 warnings and 0 errors.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.SampleHost.Tests/OpenCodeAvalonia.SampleHost.Tests.csproj`: passed, 16 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed, 292 tests.
- `git diff --check`: passed with line-ending normalization warnings only.
- Stale-wording search across `plans/2026-04-27-code-reduction-deknot-options-plan.md`, `plans/2026-04-27-locked-in-incomplete-work-plan.md`, and this plan found remaining hits only as supersession notes, completion evidence, or historical work-package context.
- Manual blocker/bypass ledger: clear.

## Wave 1 Follow-Up Package: Structured SampleHost Diagnostics Log Redaction

Date: 2026-05-01

Status: Implemented and validated on branch `ai/structured-diagnostics-redaction`.

Trigger evidence: the earlier W1E/W1G parser-based closure was insufficient for the stronger `IncludePaths=false` claim because the control and bridge external-open debug logs had already collapsed path-bearing fields into free-form visible strings. The string parser could redact the exact current prefix/suffix shapes, but it was not a durable structured export basis for known SampleHost path-bearing fields such as external-open target and `DisplayContext`.

| Package | Status | Owner model | Likely files | Implementation steps | Required validation | Done when |
| --- | --- | --- | --- | --- | --- | --- |
| W1H. Structured SampleHost diagnostics log redaction | Complete | Single write-capable implementation agent on `ai/structured-diagnostics-redaction` in `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-structured-diagnostics-redaction`. | `samples/OpenCodeAvalonia.SampleHost/MainWindow.axaml.cs`; `samples/OpenCodeAvalonia.SampleHost/SampleHostBridge.cs`; `samples/OpenCodeAvalonia.SampleHost/SampleHostDebugLogEntry.cs`; `tests/OpenCodeAvalonia.SampleHost.Tests/SampleHostTests.cs`; diagnostics playbook; this plan. | Kept visible `_debugEntries` strings for the ListBox and tests; added internal structured metadata entries for diagnostics export; converted start/restart workspace and control/bridge external-open logs to structured entries; preserved the public bridge string-logger constructor while adding an internal structured logger path; mapped structured entries to diagnostic strings with token redaction always and path-sensitive fields redacted only when `IncludePaths=false`; kept known workspace/storage path replacement as legacy/simple-entry defense without external-open string parsing. | Build passed; focused diagnostics log export tests passed after a longest-first redaction fix; full SampleHost tests passed; fast suite passed; `git diff --check` passed with line-ending normalization warnings only. | Diagnostics export no longer depends on external-open prefix/suffix string parsing for the supported `IncludePaths=false` claim; `includePaths=true` preserves structured target/context paths; bearer token redaction remains unconditional; visible sample debug-log strings remain effectively unchanged; docs and validation evidence are recorded; task branch is handed off by local commit. |

W1H validation evidence:
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build OpenCodeAvalonia.sln`: passed, 0 warnings, 0 errors.
- First `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.SampleHost.Tests/OpenCodeAvalonia.SampleHost.Tests.csproj --filter "FullyQualifiedName~DiagnosticsLogExport"` attempt failed one new assertion because target-path redaction ran before a longer `DisplayContext` value that shared the same prefix; fixed by ordering structured field redaction longest-first.
- Rerun `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.SampleHost.Tests/OpenCodeAvalonia.SampleHost.Tests.csproj --filter "FullyQualifiedName~DiagnosticsLogExport"`: passed, 3 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.SampleHost.Tests/OpenCodeAvalonia.SampleHost.Tests.csproj`: passed, 18 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed, 294 tests across Core, Runtime, Controls, and SampleHost test projects.
- `git diff --check`: passed with line-ending normalization warnings only.

W1H done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Create isolated task worktree and integrate coordinator branch | Complete | `ai/structured-diagnostics-redaction` was created from `origin/dev` and fast-forwarded to coordinator commit `304fa04beaef` from `ai/cleanup-readiness-plan`. | None. |
| Preserve visible debug log behavior | Complete | `DebugLogEntries` still exposes timestamped strings from `_debugEntries`, and structured entries feed the same visible line text. | None. |
| Add structured diagnostics metadata | Complete | New internal `SampleHostDebugLogEntry` and `SampleHostDebugLogSensitiveField` records carry redaction metadata. | None. |
| Convert known path-bearing log sites | Complete | Start/restart workspace logs and control/bridge external-open logs attach structured path-sensitive fields. | None. |
| Preserve bridge string logger behavior | Complete | Existing public `SampleHostBridge(Func<Window?>, Action<string>, ...)` remains and existing bridge external-open test still covers it; internal structured overload is used by `MainWindow`. | None. |
| Update diagnostics export redaction tests | Complete | Structured redaction tests cover target path, `DisplayContext`, bridge external open, `includePaths=true`, and token redaction. | None. |
| Update docs and active plan | Complete | Diagnostics playbook and this W1H package section describe structured redaction and the parser insufficiency. | None. |
| Run required validation and commit | Complete | Build, focused diagnostics tests, full SampleHost tests, fast suite, and `git diff --check` passed as recorded above; final handoff is the local task branch commit. | None after the task-branch handoff commit. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None for planning branch and W1H | None | None | None | None | Not needed | Clear | Continue |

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
| 1A. Command surface placeholder trim | Yes | Completed Wave 1 removal of public `OpenCodeCommandSource.Host`, `ControlBuiltin`, and unbacked `OpenCodeCommandOption.KeyBinding`; control built-ins stay private to Controls. | `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`, `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`, Core/Controls tests, control-contract/product-boundary/compat docs. | Build; fast suite; focused slash-command/composer tests. | Do not add host command execution or route `/new` through runtime commands. |
| 1B. Dead contract member trim | Yes | Remove unbacked `OpenCodeTextRange`, `OpenCodePromptFilePart.Selection`, `OpenCodeModelOption.SupportsToolCalls`, and unsupported `OpenCodeStagedContext.ConsumeOnNextPrompt`. | Core contracts, runtime prompt/staged serialization, Core/Runtime/Controls tests, control-contract docs. | Build; fast suite; structured prompt and staged-context tests. | Do not change upstream payload semantics or add staged-context modes. |
| 1C. Remove `CompactionEvent` residue | Yes | Delete dead synthetic compaction-event creator, view item, block kind, XAML sections, and negative-only tests. | `OpenCodeControlViewModel.cs`, `OpenCodeControl.axaml`, compaction controls tests. | Build; fast suite; focused compaction projection tests. | Do not change `Working`, `Compacted - <summary preview>`, recall, original prompt, or final output projection. |
| 1D. Sample startup and diagnostics lockdown | Yes | Completed Wave 1 removal of old machine-specific no-arg workspace/autostart behavior; made diagnostics copy/redaction explicit; corrected debug-only wording. | `samples/OpenCodeAvalonia.SampleHost`, sample tests, README, diagnostics playbook, current-state/control-contract docs. | SampleHost tests with `OpenCodeAvaloniaEnsureDevSidecar=false`; fast suite. | Do not design new host layout, add mutating diagnostics endpoints, or change control startup semantics. |

Wave 1 gate: all four packages either committed and validated, or explicitly deferred with blockers. The plan/index/current docs must not imply new host design or stable API claims.

### Wave 2: API Coherence, Capability Truth, And Sample Glue

Wave 2 can use up to four concurrent agents once Wave 1 removes obvious dead/public clutter.

| Package | Can run in parallel | Scope | Likely files | Required validation | Dependencies |
| --- | --- | --- | --- | --- | --- |
| 2A. Optional list-method collapse | Yes | Make capabilities the public discovery source for agents, commands, and child sessions; remove `ListAgentsAsync`, `ListCommandsAsync`, and empty navigation listing surface if no longer needed. | Core contracts, runtime session, control code, runtime/control tests, contract/compat docs. | Build; fast suite; focused command/agent/navigation tests. | Best after 1A. |
| 2B. Runtime capability route latches | Yes | Keep existing `Supports*` booleans as effective affordance flags while adding explicit supported/unsupported/unknown route state for visible context, staged context, recall, authoritative work boundaries, and task progress. Runtime-action route latching remains Wave 5 resolver/snapshot work. | `OpenCodeRuntimeSession.cs`, runtime tests, contract docs. | Runtime fake-server tests for initial false/unknown, success flip, `404` fail-closed; fast suite. | Before recall/action resolver claims. |
| 2C. Compaction recall discovery cleanup | No before 2B | Keep local archive detail primary; gate row-local runtime recall on capability/toggle and prevent retry churn after unsupported route. | Controls VM/control code, runtime session, transcript/control-contract docs, controls/runtime tests. | Focused compaction recall tests; fast suite. | Strictly after 2B. |
| 2D. Sample visible-context fallback and external-open formatting verification | Yes | Make sample visible-context fallback start only from known unstarted/reset state; preserve and verify W1H's centralized `SampleHostDebugLogEntry.CreateExternalOpenEntry` external-open formatting path. | `MainWindow.axaml.cs`, `SampleHostBridge.cs`, sample tests. | Visible-context and external-open sample tests; SampleHost project tests. | Independent after 1D. |

Wave 2 gate: known-unsupported optional route artifacts must fail closed without optimistic UI affordances for the routes covered by 2B; runtime action resolver/latching remains Wave 5; sample/debug behavior must stay explicitly sample-owned.

Wave 2 done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Create isolated task worktree from `origin/dev` | Complete | `ai/wave2-cleanup-readiness` in `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-wave2-cleanup-readiness`. | None. |
| Integrate Wave 1 base dependency | Complete | Fast-forwarded to Wave 1 commit `f16c547a9e68`. | None. |
| Tighten Wave 2 plan wording before implementation | Complete | This section narrows 2B route-latch claims, marks 2C sequential after 2B, preserves W1H external-open formatting, and records ledgers. | None. |
| Implement 2A optional list-method collapse | Complete | Removed public agent/command list methods and the empty child-session listing interface; capabilities remain the discovery source for agents, commands, and child sessions. | None. |
| Implement 2B route-state contract | Complete | Added explicit `Unknown`/`Supported`/`Unsupported` route-state properties for visible context, staged context, compaction recall, authoritative work boundaries, and task progress while keeping existing `Supports*` affordance booleans. | None. |
| Implement 2C compaction recall cleanup | Complete | Row-local recall now requires enabled recall, known supported route/capability state, valid reference, and no safe local archive detail; protocol-only compaction machinery does not count as safe local detail. | None. |
| Implement 2D sample fallback and formatting verification | Complete | Replaced exception-message-based visible-context fallback with sample-owned unstarted/reset state and preserved `SampleHostDebugLogEntry.CreateExternalOpenEntry` at control and bridge log sites. | None. |
| Update durable docs | Complete | Updated control contract, transcript projection, compatibility/current-state docs, and targeted historical supersession notes. | None. |
| Validate and commit | Complete | Validation evidence is recorded below; task-branch handoff commits were created locally without pushing. | None. |

Wave 2 validation evidence:

- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build OpenCodeAvalonia.sln`: passed, 0 warnings, 0 errors.
- `dotnet test tests/OpenCodeAvalonia.Core.Tests/OpenCodeAvalonia.Core.Tests.csproj --no-build --filter "FullyQualifiedName~OpenCodeContractsTests"`: passed, 12 tests.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter <focused route-latch tests>`: first no-build rerun used stale test binaries after an assertion edit; rebuilt rerun passed, 18 tests.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --no-build --filter "FullyQualifiedName~CompactionSummary|FullyQualifiedName~PublicCompactionRecallReturnsReadOnlyRangeWithoutAppending"`: passed, 4 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.SampleHost.Tests/OpenCodeAvalonia.SampleHost.Tests.csproj --no-build --filter "FullyQualifiedName~VisibleContext|FullyQualifiedName~ExternalOpen"`: passed, 5 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed, 301 tests across Core, Runtime, Controls, and SampleHost test projects.
- `git diff --check`: passed with line-ending normalization warnings only.
- Stale-wording search for removed list APIs and exception-message fallback found only active-plan scope text, negative API guard assertions, sample test fixture text, live control error text, and centralized external-open formatting call sites after targeted supersession notes were added to current-routed historical plans.
- Local handoff commits: `ede3bf6a9b5f` implements Wave 2; the follow-up docs-only commit records that the handoff commit is complete.

Coordinator integration validation evidence:

- The coordinator fast-forwarded `ai/wave2-cleanup-readiness` into `ai/cleanup-readiness-plan` and fixed one post-integration snapshot import regression: imported route-state capability values are scrubbed before projection and do not mutate the runtime's private route-state latches; the focused snapshot test imports from a fresh lazy runtime session without promoting route facts from restored capabilities.
- The coordinator also widened one streaming-event test wait from 3 seconds to 10 seconds after the exact test passed alone but timed out under project-suite load; this records a test timing hardening, not a product behavior change.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build OpenCodeAvalonia.sln -m:1`: passed, 0 warnings, 0 errors.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --no-build --filter "Speed!=Slow"`: passed, 110 tests after the snapshot and streaming timing fixes.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test OpenCodeAvalonia.sln --no-build --filter "Speed!=Slow" -m:1`: passed, 301 tests across Core, Runtime, Controls, and SampleHost projects.
- Final read-only xhigh gap review `session-id-1168`: no Wave 2 blocking gaps; no recommended ledger rows.

Wave 2 gap-analysis follow-up done ledger, 2026-05-02:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Prove initial compaction recall route state | Complete | `RuntimeRecallsCompactedRangeAndExecutesActionsThroughRoutes` and `CompactionRecallFailsClosedWhenRuntimeRouteIsMissing` now assert initial `SupportsCompactionRecall == false` and `CompactionRecallRouteState == Unknown` before recall attempts. | None after validation and local commit. |
| Correct stale Wave 2 plan wording | Complete | Coordinator integration wording now records that imported route-state capability values are scrubbed and do not mutate private route-state latches. | None. |
| Validate and commit follow-up | Complete | Required build, focused Runtime tests, fast suite, whitespace, and conflict-marker checks are recorded below; local task-branch commit is the durable handoff. | None after local commit. |

Wave 2 gap-analysis follow-up validation evidence, 2026-05-02:

- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build "OpenCodeAvalonia.sln" -m:1`: passed, 0 warnings, 0 errors.
- `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~CompactionRecall|FullyQualifiedName~RuntimeRecallsCompactedRangeAndExecutesActionsThroughRoutes" -m:1`: passed, 2 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow" -m:1`: passed Core 15, Runtime 120, Controls 170, SampleHost 19.
- `git diff --check`: passed with LF-to-CRLF normalization warnings only.
- `git grep -n -E '^(<<<<<<<|=======$|>>>>>>>)' -- . ':!upstream/opencode/node_modules' ':!**/bin/**' ':!**/obj/**'`: passed with no matches.

Wave 2 gap-analysis follow-up Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

Wave 2 Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

### Wave 3: Docs Routing, Sidecar Posture, And Helper Lockdown

This wave is largely local but should run after the first behavior/API trims so docs can point at the final current truth.

| Package | Can run in parallel | Scope | Likely files | Required validation | Dependencies |
| --- | --- | --- | --- | --- | --- |
| 3A. Internal helper and converter lockdown | Yes | Make XAML helper/converter implementation types internal where Avalonia permits; add API guard tests. | Controls code, Core utility if touched, Controls/Core tests. | Build/XAML compile; API reflection guard tests; fast suite. | After 1A/1B. |
| 3B. Preview and advanced API classification | Yes | Keep necessary advanced escape hatches public but classify `Session`, staged context, and optional advanced interfaces with docs and `EditorBrowsable` where useful. | Controls/Core code, control-contract/compat/current-state/README docs, reflection tests. | Build; reflection tests; focused lifecycle/session tests. | After API trim packages. |
| 3C. Sidecar test and current-RID cleanup | Yes | Remove stale runtime-cache env setup; narrow full-matrix test wording; align first-RC current-RID docs. | Runtime sidecar tests, resolver docs/release docs. | `Risk=RuntimeSidecar` when runtime sidecar code changes; otherwise focused runtime tests and docs checks. | Independent unless resolver behavior changes. |
| 3D. Docs routing and historical lockdown | Yes | Update `plans/README.md`, repo-map deferred-path wording, current-routed stale plan warnings, Zellij optional wording, and `.gitkeep` cleanup. | `plans/README.md`, repo-map, product-boundary/current-state, historical plan supersession notes, `.gitkeep` files. | `git diff --check`; stale-wording/conflict-marker search; no build unless claims/contracts changed. | After 1D if sample defaults changed. |

Wave 3 gate: current authority docs should route future agents away from stale host/sample/sidecar/API claims.

Wave 3 decision and focused cleanup note, 2026-05-01:
- 3B uses `EditorBrowsableState.Advanced` for retained advanced escape hatches rather than `Never`; advanced hosts may legitimately use those APIs, but normal consumers should be steered toward the main control/runtime path.
- `OpenCodeCollections` was a stateless extension helper that copied an enumerable into a new read-only collection; Wave 3A removed it from the public Core surface and duplicated the tiny internal helper locally in Runtime and Controls.
- The optional 3C current-RID sidecar wording cleanup is implemented in this coordinator branch: runtime/test/script/playbook wording now says current-RID sidecar metadata/provenance rather than implying first-RC broad sidecar coverage.
- Focused 3C wording validation passed: `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build OpenCodeAvalonia.sln -m:1`; focused runtime sidecar identity/current-RID tests, 3 passed; `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test OpenCodeAvalonia.sln --no-build --filter "Speed!=Slow" -m:1`, 301 passed; `git diff --check` passed with line-ending normalization warnings only; stale exact wording search returned no matches.
- Manual blocker/bypass ledger impact: none.

Wave 3 implementation log, 2026-05-01:

| Package | Status | Evidence | Validation |
| --- | --- | --- | --- |
| 3A. Internal helper and converter lockdown | Implemented | `MessageSideActionPanel`, `MessageHorizontalAlignmentConverter`, `MessageRoleForegroundConverter`, `PositiveCountVisibilityConverter`, and `SyntaxTokenForegroundConverter` are internal implementation types; public Core `OpenCodeCollections` was removed; Runtime and Controls each carry a tiny local internal `ToReadOnly()` helper; reflection guards prove helper/converter types are not exported and `OpenCodeCollections` is not public. | Build, focused Core/Controls API guards, fast suite, and public-helper stale search passed as recorded below. |
| 3B. Preview and advanced API classification | Implemented | `EditorBrowsableState.Advanced` marks retained advanced escape hatches: `OpenCodeControl.SessionProperty`, `Session`, `StageContextAsync`, base/optional session contracts, staged-context models/status, session changed args/kind, `OpenCodeRuntimeSession`, and public runtime-session constructors. Mainline control/runtime contracts remain unhidden; docs now describe the classification. | Build, focused API classification guards, and fast suite passed as recorded below. |
| 3C. Sidecar test and current-RID cleanup | Implemented | Preserved coordinator current-RID wording cleanup and removed stale `OPENCODE_AVALONIA_RUNTIME_CACHE_ROOT` setup/restore/assertions from runtime smoke tests; resolver behavior was not changed. | Build, focused runtime sidecar identity/current-RID tests, fast suite, and stale runtime-cache search passed as recorded below; `Risk=RuntimeSidecar` was not required because resolver behavior did not change. |
| 3D. Docs routing and historical lockdown | Implemented | Current docs route away from stale SampleOrchestration/API/sidecar claims; `SampleOrchestration` was removed from current path-map/project entries and is now rejected by the 2026-05-02 decision; Zellij was treated as historical optional sample-layout planning during cleanup and is now promoted only as future richer sample-host direction by the 2026-05-02 split decision; selected historical plans/decision records have targeted supersession notes; tracked placeholder `.gitkeep` files were deleted. | `git diff --check`, `.gitkeep` search, conflict-marker search, and stale-wording review passed as recorded below. |

Wave 3 done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Create isolated task worktree from `origin/dev` | Complete | `ai/wave3-cleanup-readiness` in `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-wave3-cleanup-readiness`. | None. |
| Integrate coordinator base | Complete | Fast-forwarded task branch to coordinator commit `44238152de30ebe882800e566d7eb05d72906398`, including Waves 1-2 and focused 3C current-RID wording cleanup. | None. |
| Implement Wave 3A | Complete | Internalized helper/converter types, removed public `OpenCodeCollections`, duplicated tiny internal collection helper in Runtime and Controls, and added reflection guards. | None after final validation/commit. |
| Implement Wave 3B | Complete | Added advanced classification attributes/tests and updated README/control-contract/compat/current-state docs. | None after final validation/commit. |
| Implement remaining Wave 3C | Complete | Removed stale runtime-cache env variable test setup/assertions without resolver behavior changes. | None after final validation/commit. |
| Implement Wave 3D | Complete | Updated routing docs and selected historical supersession notes; deleted placeholder `.gitkeep` files. | None after final validation/commit. |
| Validate Wave 3 | Complete | Build, focused API/runtime tests, fast suite, `git diff --check`, and stale/conflict-marker searches passed as recorded below. | None. |
| Commit Wave 3 | Complete | The local task-branch commit is created after this final plan update; final handoff records the commit hash. | None after local commit. |

Wave 3 validation evidence:

- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build OpenCodeAvalonia.sln -m:1`: passed, 0 warnings, 0 errors.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.Core.Tests/OpenCodeAvalonia.Core.Tests.csproj --no-build --filter "FullyQualifiedName~OpenCodeCollectionsIsNotPublicContractSurface|FullyQualifiedName~AdvancedSessionContractTypesAreEditorBrowsableAdvanced|FullyQualifiedName~MainlineCoreContractsRemainEditorBrowsableByDefault" -m:1`: passed, 3 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --no-build --filter "FullyQualifiedName~XamlHelperImplementationTypesAreNotExportedPublicApi|FullyQualifiedName~ControlAdvancedEscapeHatchesAreEditorBrowsableAdvanced|FullyQualifiedName~ControlMainlineApiRemainsEditorBrowsableByDefault" -m:1`: passed, 3 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --no-build --filter "FullyQualifiedName~RuntimeSessionConstructorsAreAdvancedWhileStartFactoryRemainsMainline|FullyQualifiedName~CurrentRidUsesForkReleaseMetadata|FullyQualifiedName~OfficialSidecarVersionIsRejectedByIdentityGate|FullyQualifiedName~SidecarGitlinkMatchesResolverExpectedCommit|FullyQualifiedName~ResolverFailsClosedWhenNoCustomSidecarIsAvailable" -m:1`: passed, 5 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test OpenCodeAvalonia.sln --no-build --filter "Speed!=Slow" -m:1`: passed, 308 tests across Core, Runtime, Controls, and SampleHost projects.
- `git diff --check`: passed with line-ending normalization warnings only.
- Stale/conflict-marker searches: no public helper/converter declarations; no conflict markers; no tracked `.gitkeep` files; `OpenCodeCollections`, removed list API names, `OPENCODE_AVALONIA_RUNTIME_CACHE_ROOT`, `SampleOrchestration`, and `Zellij` remain only in negative guard tests, active-plan completion evidence, existing `InternalsVisibleTo` assembly attributes unrelated to the helper decision, or clearly superseded historical docs.
- Commit evidence: local task-branch handoff commit created after this final plan update; final response records the hash.

Wave 3 Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

Wave 3 stale routed-docs cleanup follow-up, 2026-05-02:

This follow-up closes residual stale routed/historical wording before Wave 6E. It is docs-only and limited to historical plan claims that could still route later work toward `SampleOrchestration` or removed composer list-refresh APIs.

Wave 3 stale routed-docs cleanup done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Replace stale `SampleOrchestration` helper/superseded wording in reference integration plans | Complete | `plans/2026-04-23-reference-integration-slice-design-plan.md`, `plans/2026-04-24-reference-integration-epic-closure-plan.md`, and `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md` now say `SampleOrchestration` is rejected and repeated product-worthy integration belongs under `src/`. | None. |
| Strengthen old canonical layout supersession | Complete | `plans/2026-04-22-opencode-avalonia-control-first-plan.md` now says old layout blocks cannot create `SampleOrchestration` paths unless a later durable decision reverses the 2026-05-02 rejection. | None. |
| Correct stale gap/deknot sample truth rows | Complete | `plans/2026-04-27-deknot-closure-implementation-plan.md`, `plans/2026-04-28-implementation-gap-check-plan.md`, and `plans/2026-04-27-locked-in-incomplete-work-plan.md` now describe `SampleOrchestration` as rejected rather than old sample/reference scope. | None. |
| Correct composer command seam discovery wording | Complete | `plans/2026-04-24-composer-runtime-command-seam-plan.md` now routes agent/command discovery through `OpenCodeSessionCapabilities.AvailableAgents` and `AvailableCommands`, not removed public list-refresh APIs. | None. |
| Validate and commit | Complete after local handoff commit | Validation evidence is recorded below; final response records the commit hash. | None after local commit. |

Wave 3 stale routed-docs cleanup validation evidence:

- `git diff --check` passed with LF-to-CRLF normalization warnings only.
- The required stale-wording grep returned only explicit rejection, supersession, negative-guard, or unrelated Zellij/sample-layout supersession matches; no active deferred `SampleOrchestration` routing and no removed composer list-method support claim remained.
- `git grep -n -E '^(<<<<<<<|=======$|>>>>>>>)' -- '*.md'` returned no conflict-marker matches.

Wave 3 stale routed-docs cleanup Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

### Wave 4: Control Decomposition Without Behavior Change

These are move-only or near-move-only packages. They should not be mixed with projection behavior changes unless the coordinator records why.

Wave 4 partial baseline and 4A locked decisions, 2026-05-02:

- Scope is behavior-preserving control decomposition only.
- Option 2 is included: exact synthetic transcript ID, expansion-key, block-key, fallback diagnostic, and touched copy-action string values are centralized in a Controls-internal helper while preserving the generated values/formulas.
- Retry commit `40b990750bc0b13ab19b98647d7d5c819fc2cf5e` is preserved as partial Wave 4 progress, not full Wave 4 completion.
- Option 3, imported volatile compaction expansion, and the nested disclosure trim gap behavior fix are deferred to later package 6F Control state hardening; Wave 4 must not change that behavior.
- Public API, transcript behavior, runtime/sidecar/route behavior, XAML names, resource keys, automation names, virtualization, sample-host layout, and rejected SampleOrchestration paths are out of scope.
- The prior failed lane is not reused; this retry branch owns its own isolated worktree and branch.

| Package | Can run in parallel | Scope | Likely files | Required validation | Dependencies |
| --- | --- | --- | --- | --- | --- |
| 4A. Split controls test monolith | Selected/implemented by this pass | Move `OpenCodeControlTests.cs` into focused partial-class files and shared fixtures without changing assertions, traits, method names, or fake-session/helper behavior. | Controls test project. | Controls fast tests; solution fast suite; targeted Controls risk suites. | After 1C so stale compaction tests are gone. |
| 4B. Extract transcript projection | Implemented by `ai/wave4-4b-projection` | Continue extracting work-boundary/compaction projection helpers into a partial or internal projection module with behavior unchanged. | `OpenCodeControlViewModel.cs` plus projection files, projection diagnostics tests. | Focused compaction/working/projection diagnostics tests; fast suite. | After 4A and before recall/virtualization rewrites if possible. |
| 4C. Split render/view-item types | Implemented by `ai/wave4-4c-render-split` | Move transcript block/detail/message render state/markdown renderer into focused files without renaming bound properties only after projection/tests are calmer. | Controls source files; no XAML edits. | Build/XAML compile; controls rendering tests. | After 4D exact-base continuation. |
| 4D. Split `OpenCodeControl.axaml.cs` partials | Implemented by `ai/wave4-4d-codebehind` | Continued code-behind partial extraction for lifecycle/session, transcript scroll/detail/diagnostics/recall, composer, command palette/actions, startup overlay visual state, and XAML helper code. | Controls code. | Focused lifecycle/composer/scroll/action tests; fast suite; risk suites recorded below. | After 4B exact-base continuation. |

Wave 4 gate: file-size reduction is complete without behavior regression and docs/repo-map mention new source shape only if it helps wayfinding.

Wave 4 partial baseline and 4A done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Create isolated retry worktree from coordinator commit | Complete | `ai/wave4-control-decomposition-retry` in `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-wave4-control-decomposition-retry` at `a865e7d0c28e7c07527e0540756eec290abd22c5`; initial status clean. | None. |
| Record Wave 4 decisions and ledger | Complete | This section records Option 2 inclusion, Option 3 deferral, scope constraints, validation matrix, and manual ledger. | None after local commit. |
| Centralize synthetic transcript key constants | Complete | Added `OpenCodeTranscriptProjectionKeys` for exact existing prefixes, span IDs, expansion keys, block keys, fallback diagnostics, and touched copy-action keys; focused stability guard passed. | None. |
| Split `OpenCodeControlViewModel.cs` conservatively | Complete | `OpenCodeControlViewModel` is partial; projection records and synthetic projection-message helper methods moved to `OpenCodeControlViewModel.Projection.cs`. Render/view item/XAML-bound types remain in place to avoid risky renames. | None. |
| Split `OpenCodeControl.axaml.cs` conservatively | Complete | Nested event args, `EmptySession`, debug shutdown timing, and transcript anchor type moved to `OpenCodeControl.SessionTypes.cs`; constructor lookups, XAML names, handlers, direct properties, and public API remain in the root code-behind. | None. |
| Add focused tests in retry baseline | Complete with one scoped deferral | Added public export allowlist, mainline `EditorBrowsable` expansion, synthetic key stability, and working-detail snapshot round-trip guard. A proposed compaction-summary import guard exposed current imported volatile-key expansion behavior; fixing it would be a behavior change, so that guard was removed and the issue stays deferred to 6F with Option 3/control-state hardening. Existing export assertions still prove compaction summary expansion is not exported from normal presentation state. | 6F should decide/fix imported volatile compaction key behavior. |
| Implement 4A test monolith split | Complete | `OpenCodeControlTests.cs` was split into focused partial files: `Shared`, `Api`, `BaselineLayout`, `Composer`, `Lifecycle`, `TranscriptRendering`, `TranscriptProjection`, and `TranscriptScroll`; test method names, traits, assertions, fake session, and helpers were moved without behavior edits. | None after local commit. |
| Update wayfinding docs | Complete | `docs/architecture/repo-map.md` now mentions Controls partials, projection/key helpers, and the split Controls test file shape. | None unless file shape changes again. |
| Validate and commit | Complete | Required validation for the 4A split passed as recorded below; local task-branch commit `0c5f567faf0f95154c54f67ad364394150ea91d8` was created. | None. |

Wave 4 retry validation matrix:

| Command | Status | Evidence |
| --- | --- | --- |
| `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build OpenCodeAvalonia.sln -m:1` | Passed | 0 warnings, 0 errors. |
| Focused Controls tests for public API, synthetic keys, projection/snapshot, and moved code-behind/session types | Passed after scoped corrections | Initial `ControlsPublicExportSurfaceMatchesAllowlist` assertion included Avalonia-generated `CompiledAvaloniaXaml` exported types; guard was narrowed to `OpenCodeAvalonia.Controls.*`. A proposed compaction-summary import guard failed because it asserted a deferred behavior change and was removed. Final focused rerun passed 6 tests. |
| `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow" -m:1` | Passed | 166 tests. |
| `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` | Passed after exact rerun | First run had one Runtime snapshot route-state test report `Unknown` instead of `Supported`; exact rerun passed; full fast solution rerun passed Core 15, Runtime 111, Controls 166, SampleHost 19. |
| `Risk=TranscriptRendering`, `Risk=TranscriptScroll`, and `Risk=ControlRichSurface` targeted suites | Passed | `Risk=TranscriptRendering`: 4 tests; `Risk=TranscriptScroll`: 13 tests; `Risk=ControlRichSurface`: 7 tests. |
| `git diff --check` | Passed with line-ending warnings only | Warnings reported LF-to-CRLF normalization for touched files; no whitespace errors. |

Wave 4A validation evidence from `ai/wave4-4a-test-split`:

- `git diff --check`: passed with LF-to-CRLF normalization warnings only for touched docs files; no whitespace errors.
- Conflict-marker search across tracked leaf files: passed, no matches.
- Stale phrase search for the requested Wave 4 retry/completion and old 6A hardening wording: passed, no matches.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build OpenCodeAvalonia.sln -m:1`: passed, 0 warnings, 0 errors.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow" -m:1`: passed, 166 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: passed, 311 tests across Core, Runtime, Controls, and SampleHost projects.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering" -m:1`: passed, 4 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptScroll" -m:1`: passed, 13 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=ControlRichSurface" -m:1`: passed, 7 tests.

Wave 4B implementation evidence from `ai/wave4-4b-projection`, 2026-05-02:

- Base and branch: created exclusive worktree `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-wave4-4b-projection` on branch `ai/wave4-4b-projection` from exact 4A commit `0c5f567faf0f95154c54f67ad364394150ea91d8`.
- Scope completed: moved remaining projection orchestration and helpers from `OpenCodeControlViewModel.cs` into `OpenCodeControlViewModel.Projection.cs`, including `ProjectMessagesForWorkBoundaries`, work-boundary/final-output helper gates, compaction projection contexts/fact gates, compaction archive/detail builders, synthetic working/compaction/original-prompt message creation, projection diagnostics row/block/decision builders, and tightly related id/index/source lookup helpers.
- Scope preserved: root `OpenCodeControlViewModel.cs` keeps session sync orchestration, render caches, expansion/snapshot/public view-model methods, and render/view-item types; `ExportProjectionDiagnostics(...)` remains a public view-model method and delegates to projection-partial diagnostics helpers.
- Constants preserved: all synthetic message ids, expansion keys, block keys, fallback diagnostics, and copy-action values continue to flow through `OpenCodeTranscriptProjectionKeys`; no generated values or formulas were changed.
- Out-of-scope kept out: no Option 3/imported volatile compaction expansion behavior, nested disclosure trim behavior, public API, transcript behavior, runtime/sidecar/route behavior, XAML names/resources/automation, SampleHost behavior, test method names, or validation traits were changed.
- Wayfinding docs: `docs/architecture/repo-map.md` already described Controls partials and projection/key helpers after 4A; no material path/source-shape wayfinding change was needed for this move-only continuation.

Wave 4B validation evidence:

- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build OpenCodeAvalonia.sln -m:1`: passed, 0 warnings, 0 errors.
- Focused Controls projection/compaction tests by exact/FQN filter covering working rows, compaction archive, recall, projection diagnostics, snapshot presentation state, and synthetic key stability: passed, 13 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow" -m:1`: passed, 166 tests.
- First `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` run failed the existing runtime snapshot capability test `ImportSnapshotPreservesAuthoritativeWorkBoundaryCapability`, matching the 4A-recorded intermittent pattern; exact rerun passed, 1 test.
- Rerun `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: passed Core 15, Runtime 111, Controls 166, SampleHost 19.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering" -m:1`: passed, 4 tests.
- `Risk=TranscriptScroll`: not run/not applicable because 4B did not touch scroll anchoring, detail expansion behavior, resize/reflow, or scroll code.
- `Risk=ControlRichSurface`: not run/not applicable because 4B did not touch rich surface, XAML layout, resources, or automation.
- `git diff --check`: passed with LF-to-CRLF normalization warnings only for the two moved source files; no whitespace errors.
- Conflict-marker search across the worktree: passed, no matches.

Wave 4B done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Create exact-base isolated worktree | Complete | Branch `ai/wave4-4b-projection` in `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-wave4-4b-projection`, based on `0c5f567faf0f95154c54f67ad364394150ea91d8`. | None. |
| Move projection-only production helpers | Complete | Projection orchestration, compaction fact/context gates, synthetic projection messages, diagnostics decisions, and lookup helpers now live in `OpenCodeControlViewModel.Projection.cs`. | None. |
| Preserve root state/sync/public VM methods | Complete | Root viewmodel retains `SyncMessages`, message collection/caches, expansion/snapshot state, and public export method surface. | None. |
| Avoid behavior scope creep | Complete | No Option 3, nested disclosure trim, XAML/code-behind/render split, public API, route/runtime, SampleHost, or test identity changes were made. | None. |
| Update durable plan evidence | Complete | This 4B section records implementation, validation, ledger state, and remaining Wave 4 routing. | None after local commit. |
| Validate and commit | Complete | Build, focused projection tests, Controls fast, solution fast after exact rerun, transcript-rendering risk, `git diff --check`, and conflict-marker search passed as recorded above; local task-branch commit `f8ded3abbf190d7029b87fcd10185be0fa3b6cfc` was created. | None. |

Wave 4B Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

Wave 4D implementation evidence from `ai/wave4-4d-codebehind`, 2026-05-02:

- Base and branch: created exclusive worktree `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-wave4-4d-codebehind` on branch `ai/wave4-4d-codebehind` from exact 4B commit `f8ded3abbf190d7029b87fcd10185be0fa3b6cfc`.
- Scope completed: split `OpenCodeControl.axaml.cs` into concern-based partials: `OpenCodeControl.SessionLifecycle.cs`, `OpenCodeControl.Transcript.cs`, `OpenCodeControl.Composer.cs`, `OpenCodeControl.CommandPalette.cs`, `OpenCodeControl.StartupOverlay.cs`, and `OpenCodeControl.XamlHelpers.cs`, while keeping existing `OpenCodeControl.SessionTypes.cs` intact.
- Root preservation: root `OpenCodeControl.axaml.cs` keeps the class declaration, public/styled/direct properties, public events, public host-facing methods, backing fields, named-control fields, constructor, exact `FindControl` lookups, `DataContext`, item-source setup, programmatic event hookups, and `InitializeComponent()`.
- Ordering-sensitive grouping: transcript message changes, scroll anchoring, detail disclosure anchoring, diagnostics disclosure, compaction fallback recall, transcript copy/open/child-session handlers, and external-open request creation moved together into `OpenCodeControl.Transcript.cs`.
- Composer/action grouping: composer text/history/suggestions, model/provider/agent/variant selection, attachments, paste/drop, approval/question composer actions, share confirmation/copy, command palette handlers/items, and control/runtime command descriptors moved without changing handler names, automation names, resource keys, XAML names, or bound property names.
- XAML helpers: `MessageSideActionPanel` and converter helper types moved to `OpenCodeControl.XamlHelpers.cs` as top-level internal types with their existing names preserved.
- Out-of-scope kept out: no Option 3, nested disclosure trim behavior, public API, transcript behavior, runtime/sidecar/route behavior, XAML layout/resources/automation, SampleHost behavior, test method names, or validation traits were changed.
- Wayfinding docs: `docs/architecture/repo-map.md` now names the concern-based code-behind partial groups for Controls wayfinding.

Wave 4D validation evidence:

- Initial post-split build exposed mechanical partial-file issues only: one overlapping move range, missing per-file `using` imports/aliases, and the omitted private `EnsureSession` helper. These were corrected without changing behavior.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build OpenCodeAvalonia.sln -m:1`: passed, 0 warnings, 0 errors.
- Focused Controls code-behind tests for lifecycle, startup overlay, composer, command palette/actions, transcript detail/diagnostics/scroll, external open, share, and session navigation: passed, 15 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow" -m:1`: passed, 166 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: passed Core 15, Runtime 111, Controls 166, SampleHost 19.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --no-build --filter "Risk=TranscriptScroll" -m:1`: passed, 13 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --no-build --filter "Risk=ControlRichSurface" -m:1`: passed, 7 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --no-build --filter "Risk=TranscriptRendering" -m:1`: passed, 4 tests.
- `git diff --check`: passed with an LF-to-CRLF normalization warning only for `docs/architecture/repo-map.md`; no whitespace errors.
- Anchored conflict-marker search with `git grep -n -E "^(<<<<<<<|=======|>>>>>>>)" -- .`: passed, no matches.

Wave 4D done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Create exact-base isolated worktree | Complete | Branch `ai/wave4-4d-codebehind` in `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-wave4-4d-codebehind`, based on `f8ded3abbf190d7029b87fcd10185be0fa3b6cfc`. | None. |
| Split code-behind partials conservatively | Complete | Concern partials listed above; root preserved required public/constructor/property/field/event-hook responsibilities. | None. |
| Preserve transcript ordering-sensitive logic | Complete | Transcript scroll/detail/diagnostics/recall/open/copy handlers and anchor helpers remain grouped in `OpenCodeControl.Transcript.cs`. | None. |
| Avoid behavior scope creep | Complete | No Option 3, behavior fix, public API, route/runtime, XAML, SampleHost, or test identity change was made. | None. |
| Update durable docs/plan | Complete | This 4D section plus `docs/architecture/repo-map.md` record the new source shape and evidence. | None after local commit. |
| Validate and commit | Complete | Build, focused Controls tests, Controls fast, solution fast, required risk suites, `git diff --check`, and conflict-marker search passed as recorded above; local task-branch commit `09e73158a88dcb4347149b778d8a33f54695aeb0` was created. | None. |

Wave 4D Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

Wave 4C implementation/evidence provenance from `ai/wave4-4c-render-split`, 2026-05-02:

- Base and branch: created exclusive worktree `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-wave4-4c-render-split` on branch `ai/wave4-4c-render-split` from exact 4D commit `09e73158a88dcb4347149b778d8a33f54695aeb0`; the helper script did not support `-BaseRef`, so raw `git worktree add -b ... <commit>` was used against the exact requested commit. This was a resolved repo-local worktree-creation fallback, not an open manual blocker.
- Provenance: implementation commit `59f664c3f272a2a3c6f67f3f70257761136a4338` split the control render/view-item types; evidence commit `2df485fe3458cf1ea8d58c18498d79f53400e0f7` recorded the 4C completion evidence and final Wave 4 routing.
- Scope completed: moved chrome view items, pending interaction view items, transcript block view items, transcript detail view items, message view item, text/code block view items, message render options/cache/state, markdown parse/spec/renderer, syntax token/spec/highlighter, model display formatter, and the local read-only collection helper out of `OpenCodeControlViewModel.cs` into focused same-namespace Controls files.
- View-model rendering partial: added `OpenCodeControlViewModel.Rendering.cs` for render-cache constants, render-cache fields, `GetOrCreateRenderState`, expansion override restore helpers, markdown cache helpers, and cache touch/trim helpers.
- Root preservation: `OpenCodeControlViewModel.cs` keeps VM state, public VM methods, session sync orchestration, expansion import/export state, capability/context/task sync, `SyncCollection`, `SetField`, and `OnPropertyChanged`.
- Out-of-scope kept out: no `OpenCodeControl.axaml` edit, no Option 3/imported volatile compaction expansion behavior, no nested disclosure trim behavior, no public API/XAML name/resource/automation/template/layout/binding change, no runtime/sidecar/route behavior change, no SampleHost behavior change, no synthetic ID/key change, no markdown/parser/syntax behavior change, no cache-size change, and no test name/trait change.
- Wayfinding docs: `docs/architecture/repo-map.md` now names the view-model rendering partial and focused internal Controls view-item/helper files.

Wave 4C validation evidence:

- First post-split build exposed a mechanical duplicate `OpenCodeCodeLineSpec`/`OpenCodeCodeTokenSpec` move only; the duplicate declarations were removed from the markdown file while keeping them in the syntax highlighter file as requested.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build OpenCodeAvalonia.sln -m:1`: passed, 0 warnings, 0 errors.
- Focused Controls FQN tests covering markdown/rendering/syntax/tool copy/cache/API/key stability: passed, 13 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --no-build --filter "Speed!=Slow" -m:1`: passed, 166 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: passed Core 15, Runtime 111, Controls 166, SampleHost 19.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --no-build --filter "Risk=TranscriptRendering" -m:1`: passed, 4 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --no-build --filter "Risk=ControlRichSurface" -m:1`: passed, 7 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --no-build --filter "Risk=TranscriptScroll" -m:1`: passed, 13 tests.
- `git diff --check`: passed with LF-to-CRLF normalization warnings only for touched docs/source files; staged diff whitespace check also passed before commit.
- Anchored conflict-marker search with `git grep -n -E "^(<<<<<<<|=======|>>>>>>>)" -- .`: passed, no matches.

Wave 4C done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Create exact-base isolated worktree | Complete | Branch `ai/wave4-4c-render-split` in `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-wave4-4c-render-split`, based on `09e73158a88dcb4347149b778d8a33f54695aeb0`; initial status clean. | None. |
| Split render/cache partial | Complete | `OpenCodeControlViewModel.Rendering.cs` owns render-cache constants/fields/methods and expansion/markdown cache helpers. | None. |
| Split view-item/helper declarations | Complete | Required new Controls files own chrome, pending interaction, transcript block/detail/message/text/render, markdown, syntax, model-display, and read-only collection helper declarations. | None. |
| Preserve root view-model responsibilities | Complete | Root VM keeps state, public methods, session sync orchestration, expansion import/export, capability/context/task sync, `SyncCollection`, `SetField`, and `OnPropertyChanged`. | None. |
| Avoid behavior scope creep | Complete | No XAML, Option 3, imported volatile compaction, nested disclosure trim, public API, route/runtime, SampleHost, synthetic key, cache-size, markdown/syntax behavior, test-name, or trait change was made. | None. |
| Update durable docs/plan | Complete | This 4C section plus `docs/architecture/repo-map.md` record source shape and final Wave 4 routing. | None after local commit. |
| Validate and commit | Complete | Build, focused Controls tests, Controls fast, solution fast, required risk suites, whitespace checks, and conflict-marker search passed as recorded above; local task-branch implementation commit `59f664c3f272a2a3c6f67f3f70257761136a4338` and evidence commit `2df485fe3458cf1ea8d58c18498d79f53400e0f7` were created. | None. |

Wave 4C Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

Final Wave 4 routing after 4C:

- Wave 4 remaining implementation scope is complete: 4A test split, 4B projection extraction, 4D code-behind partial continuation, and 4C render/view-item split are implemented and locally validated on their task branches.
- Option 3, imported volatile compaction expansion, and nested disclosure trim behavior remain deferred to `6F. Control state hardening`.

Wave 4 Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

Wave 4 pre-Wave 5 non-blocking cleanup, 2026-05-02:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Historical supersession notes | Complete | Added Wave 4 supersession/status notes to the stale monolith-knot and old file-routing passages in `plans/2026-04-27-code-reduction-deknot-options-plan.md` and `plans/2026-04-28-post-route-boundary-gap-check-plan.md`. | None. |
| Wave 4 underclaiming cleanup | Complete | Earlier Wave 4 package ledger rows now reference completed commits `0c5f567faf0f95154c54f67ad364394150ea91d8`, `f8ded3abbf190d7029b87fcd10185be0fa3b6cfc`, and `09e73158a88dcb4347149b778d8a33f54695aeb0` instead of saying local commit was still pending. | None. |
| Raw worktree fallback clarification | Complete | The 4C base/worktree note now states the raw `git worktree add` fallback was resolved and left no manual blocker. | None. |
| Cosmetic blank-line cleanup | Complete | Removed inflated blank-line-only spacing in `OpenCodeTranscriptBlockViewItems.cs`, `OpenCodeMessageViewItem.cs`, and `OpenCodeControlTests.Shared.cs` without changing declarations, names, assertions, traits, or behavior. | None. |
| Validate and commit cleanup | Complete | Cleanup handoff commit `da1619902430bef7c2de6ce4db18991c1ce093e2` was created on the Wave 4 cleanup branch and integrated by merge commit `761630cdb59df2e7ea1b33136425c74c8b372209`; durable validation evidence is recorded below. | None. |

Wave 4 pre-Wave 5 cleanup validation evidence:

- `git diff --check`: passed for the cleanup handoff with only line-ending normalization warnings; no whitespace errors were reported.
- Stale handoff placeholder grep for the cleanup plan/historical Wave 4 supersession files found only allowed historical or already-superseded wording after cleanup commit `da1619902430bef7c2de6ce4db18991c1ce093e2`; no active cleanup handoff row still depended on final-response-only evidence.
- Conflict-marker grep across the worktree passed before handoff; no merge markers were present in tracked files outside ignored build/dependency outputs.
- The cleanup branch was integrated into the coordinator branch by merge commit `761630cdb59df2e7ea1b33136425c74c8b372209`.

Wave 4 pre-Wave 5 cleanup Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

Wave 4 gap-analysis follow-up provenance repair, 2026-05-02:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Repair Wave 4 cleanup handoff evidence | Complete | The Wave 4 pre-Wave 5 cleanup row now names cleanup handoff commit `da1619902430bef7c2de6ce4db18991c1ce093e2`, integration merge `761630cdb59df2e7ea1b33136425c74c8b372209`, and durable validation evidence in this plan instead of relying on final-response-only wording. | None after this lane commit. |
| Repair 4C provenance in active plan | Complete | The 4C section now distinguishes implementation commit `59f664c3f272a2a3c6f67f3f70257761136a4338` from evidence commit `2df485fe3458cf1ea8d58c18498d79f53400e0f7`. | None. |
| Repair historical 4C supersession notes | Complete | `plans/2026-04-27-code-reduction-deknot-options-plan.md` and `plans/2026-04-28-post-route-boundary-gap-check-plan.md` now include enough 4C provenance for future agents to follow the split-file route without treating old root-file references as current wayfinding. | None. |
| Validate and commit follow-up | Complete | Required validation commands for this lane passed as recorded below; the local task-branch commit is the durable handoff for this lane. | None after local commit. |

Wave 4 gap-analysis follow-up validation evidence:

- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build "OpenCodeAvalonia.sln" -m:1`: passed, 0 warnings, 0 errors.
- First `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow" -m:1` run failed one Controls test, `TranscriptKeepsLaterFinalOutputVisibleWhenBoundaryIntermediateIdsAreBroad`, with an Avalonia headless dispatcher ownership error before executing the assertion body.
- Exact rerun `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~TranscriptKeepsLaterFinalOutputVisibleWhenBoundaryIntermediateIdsAreBroad" -m:1`: passed, 1 test.
- Rerun `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow" -m:1`: passed Core 15, Runtime 120, Controls 170, SampleHost 19.
- `git diff --check`: passed with LF-to-CRLF normalization warnings only for the three touched plan files; no whitespace errors.
- Scoped stale-handoff placeholder grep across `plans/2026-05-01-cleanup-readiness-lockdown-plan.md`, `plans/2026-04-27-code-reduction-deknot-options-plan.md`, and `plans/2026-04-28-post-route-boundary-gap-check-plan.md`: passed, no matches; there are no remaining active or allowed historical placeholder matches for the requested stale handoff phrases.
- `git grep -n -E '^(<<<<<<<|=======$|>>>>>>>)' -- . ':!upstream/opencode/node_modules' ':!**/bin/**' ':!**/obj/**'`: passed, no matches.

Wave 4 gap-analysis follow-up Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

### Wave 5: Runtime Route-First Seams Requiring Artifact Discipline

These packages are higher-risk and may require upstream OpenCode source edits plus live custom-sidecar proof. They should be dispatched only when the coordinator is ready to follow the upstream submodule policy.

| Package | Can run in parallel | Scope | Required proof | Do not do |
| --- | --- | --- | --- | --- |
| 5A. Command and runtime action resolver | Maybe, with one upstream lane and one .NET lane | Add generic runtime route(s) for command/action resolution; stop local hard-coded semantics when resolver facts are available. | Source-vs-artifact matrix, fake-server tests, live current-RID sidecar proof or fail-closed gating. | Do not add host command execution or port TUI/app code. |
| 5B. Capability/session snapshot envelope | Maybe | Add runtime-owned support/capability/session envelope to reduce route choreography and centralize route support truth. | Fake-server fallback/schema tests; live sidecar proof if route is claimed. | Do not expose raw runtime objects or replace stable resume with raw upstream internals. |
| 5C. Session-filtered event transport hardening | Complete | Implement fallback-only `/event?sessionID=...` connection behavior while preserving local filtering, refresh/reconciliation, unfiltered `/event` fallback, and polling fallback. Full cursor replay is removed from OpenCodeAvalonia-owned roadmap/gap tracking. | Existing fake-server filtering/fallback tests and runtime polling validation. | Do not add or retain a replay-route obligation unless upstream independently ships stable replay as a new external capability. |
| 5D. Tool display descriptors | Maybe | Move tool display details, especially patch progress, toward normalized runtime descriptors. | Fake descriptor tests; live proof if upstream artifact changes. | Do not add host tool mediation/control. |

Wave 5B implementation evidence, 2026-05-02:

- Scope completed: added a minimal runtime-internal route-support envelope and changed snapshot import so historical `OpenCodeSessionCapabilities` route states no longer mutate or prove current selected-artifact support.
- Snapshot semantics: validated imported work-boundary facts are preserved as local restored projection data, including across later unsupported/empty route refreshes, while the current `/turns` route state remains unknown or unsupported until the runtime proves it from the selected artifact.
- Fail-closed restore: imported work-boundary facts that are missing, stale, malformed, or inconsistent with restored transcript messages are dropped; raw snapshot transcript messages are restored and a `work-boundary-facts-dropped` restore notice is added.
- Out-of-scope kept out: no upstream routes, sidecar artifact claims, provider/manual proof, release artifact work, SampleOrchestration, host layout work, 5A command/action resolver, 5C full replay protocol, or 5D tool descriptor behavior was added.

Wave 5B done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Verify assigned worktree and branch | Complete | `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short` showed the assigned worktree, branch `ai/cleanup-readiness-plan`, and clean initial status. | None. |
| Inspect current runtime/snapshot capability implementation | Complete | Reviewed runtime route-state fields, capability projection, snapshot import/export, `/turns` validation, and focused Core/Runtime tests. | None. |
| Centralize selected-artifact route support truth in runtime internals | Complete | Route support is held in the runtime-internal `RuntimeRouteSupportEnvelope`; public capabilities are projected from it. | None. |
| Correct snapshot import route-state authority | Complete | Imported capability route states are scrubbed before projection and no longer call into runtime route-state mutation. | None. |
| Preserve valid local restored work-boundary facts | Complete | Valid imported work boundaries survive restore and later unsupported/empty `/turns` refreshes without marking `/turns` route support as supported. | None. |
| Drop invalid imported work-boundary facts safely | Complete | Invalid imported facts are rejected against restored messages, raw transcript messages remain, and a restore notice is projected. | None. |
| Update focused tests | Complete | Core snapshot round-trip now includes work-boundary facts; Runtime tests cover local import without route promotion and invalid imported fact fallback. | None. |
| Update durable docs | Complete | Updated current-state, control-contract, compatibility/versioning, transcript-projection, and this active plan. | None. |
| Validate and commit | Complete after local handoff commit | Build, focused tests, fast suite, and whitespace check are recorded below; final response records the commit hash. | None after local commit. |

Wave 5B validation evidence:

- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build OpenCodeAvalonia.sln -m:1`: passed, 0 warnings, 0 errors.
- `dotnet test tests/OpenCodeAvalonia.Core.Tests/OpenCodeAvalonia.Core.Tests.csproj --no-build --filter "FullyQualifiedName~SessionSnapshot|FullyQualifiedName~Capabilities" -m:1`: passed, 2 tests.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --no-build --filter "FullyQualifiedName~Snapshot|FullyQualifiedName~RouteState|FullyQualifiedName~VisibleContext|FullyQualifiedName~StageContext|FullyQualifiedName~CompactionRecall|FullyQualifiedName~TaskProgress|FullyQualifiedName~Authoritative" -m:1`: passed, 23 tests.
- First `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test OpenCodeAvalonia.sln --no-build --filter "Speed!=Slow" -m:1` run failed one SampleHost headless disposal `NullReferenceException`; exact rerun of `SampleConfigurationMapsHostDialogRoutingOnlyWhenOptedIn` passed.
- Second `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test OpenCodeAvalonia.sln --no-build --filter "Speed!=Slow" -m:1` run exposed a race where an unsupported/empty `/turns` refresh could clear valid imported local work-boundary facts; fixed by preserving imported facts across those refreshes.
- Final `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test OpenCodeAvalonia.sln --no-build --filter "Speed!=Slow" -m:1`: passed Core 15, Runtime 112, Controls 166, SampleHost 19.
- `git diff --check`: passed with LF-to-CRLF normalization warnings only.

Wave 5B Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

Wave 5A minimal hardening evidence, 2026-05-02:

- Scope completed: implemented only the local/fail-closed slice while full authoritative command/action resolver support remains blocked on a real upstream/current-sidecar resolver route and artifact proof.
- Runtime command discovery: `GET /command` success now records internal command-list route support truth; `404` records unsupported support truth, leaves slash command affordances unavailable, and prevents direct command execution from posting to `/session/{id}/command`.
- Direct runtime command execution: built-in runtime and control public command paths reject empty, unknown, disabled, or unsupported commands before posting to the runtime command route.
- Direct runtime action execution: built-in runtime and control public action paths reject missing or disabled current action capability rows before posting the existing local action routes.
- Scope kept out: no upstream OpenCode source changes, no fake resolver routes, no public resolver/API expansion, no host command execution, no host tool mediation, no TUI/app code ports, no sidecar claims, no provider/manual proof, no SampleOrchestration, and no host layout work.
- UX policy preserved: `/new`, Ctrl+P, retry/cancel/focus, history, share confirmation, transactional clearing, selected suggestions, runtime-action slash affordances, and fallback-to-prompt behavior remain in place.

Wave 5A done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Verify assigned worktree and branch | Complete | `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short` showed the assigned worktree, branch `ai/cleanup-readiness-plan`, and clean initial status. | None. |
| Inspect current command/action implementation | Complete | Reviewed built-in runtime command loading/execution, runtime-action mapping, command/action capability projection, composer slash handling, command palette handling, and focused Runtime/Controls tests. | None. |
| Add internal command-list route support truth | Complete | `RuntimeRouteSupportEnvelope` now tracks command-list route support internally; `GET /command` success/404 updates that truth without adding a public route-state property. | None. |
| Harden direct runtime command execution | Complete | Unknown, disabled, and unsupported runtime commands are rejected before lazy session creation or `/session/{id}/command` posting. | None. |
| Harden direct runtime action execution | Complete | Missing or disabled runtime actions are rejected before posting existing local action routes. | None. |
| Preserve local UX policy and boundaries | Complete | Composer fallback tests still prove unknown/disabled slash text remains a prompt; runtime-action slash and Ctrl+P rows still use local control descriptors and normalized action execution. | None. |
| Update focused tests | Complete | Runtime tests cover `/command` 404 fail-closed command behavior, unknown/disabled command rejection, and disabled/missing runtime-action rejection; Controls tests cover direct command/action guards inside existing composer/palette scenarios. | None. |
| Update durable docs | Complete | Updated current-state, control-contract, compatibility/versioning, and this active plan. | None. |
| Validate and commit | Complete after local handoff commit | Build, focused Runtime/Controls tests, fast suite after one expected test update, and whitespace check passed as recorded below; final commit hash is recorded in the final response. | None after local commit. |

Wave 5A validation evidence:

- First `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build OpenCodeAvalonia.sln -m:1` attempt failed with one compile error from using `OpenCodeRuntimeActionOption.Title`; fixed to `DisplayName`.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build OpenCodeAvalonia.sln -m:1`: passed, 0 warnings, 0 errors.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~Command|FullyQualifiedName~RuntimeAction|FullyQualifiedName~RouteState" -m:1`: passed, 11 tests.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerExecutesSlashAndShellCommandsThroughRuntimeSeams|FullyQualifiedName~ComposerFallsBackToPromptForUnknownDisabledOrHiddenSlashAndShellText|FullyQualifiedName~ComposerShowsRuntimeActionsAsBuiltinSlashCommands|FullyQualifiedName~CommandPaletteOpensWithCtrlPAndInvokesControlLocalRuntimeActions" -m:1`: passed, 4 tests.
- First `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` run failed existing `RuntimeRecallsCompactedRangeAndExecutesActionsThroughRoutes` because the new fail-closed guard correctly rejected `/unshare` when the fake server had no active share URI; the test was updated to establish an existing share before asserting the unshare route.
- Rerun `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~Command|FullyQualifiedName~RuntimeAction|FullyQualifiedName~RouteState" -m:1`: passed, 11 tests.
- Final `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: passed Core 15, Runtime 115, Controls 166, SampleHost 19.
- `git diff --check`: passed with LF-to-CRLF normalization warnings only.

Wave 5A Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

Wave 5C minimal fallback-only event filtering evidence, 2026-05-02:

- Scope completed: implemented only the safe fallback-only slice. Full cursor replay is no longer retained as an OpenCodeAvalonia-owned roadmap/gap item; any future upstream stable replay would be evaluated as a new external capability.
- Runtime connection behavior: the SSE loop now requests `/event?sessionID=<active session id>` when an active upstream session exists, does not add type filtering, and still applies local `IsCurrentSessionEvent(...)` filtering before mutating local session state.
- Fallback behavior: if the filtered SSE connection is rejected or fails before any event, the runtime records an internal diagnostic and falls back to plain `/event` for that runtime instance; `server.connected` refresh behavior, reconnect delay, full refresh reconciliation, and active-run polling fallback remain unchanged.
- Session replacement safety: active-session replacement cancels the previous event-loop generation and starts a new filtered loop for the replacement session so a stream is not left pinned to the old session id.
- Scope kept out: no cursor, replay, `Last-Event-ID`, event persistence, snapshot cursor state, route-support booleans, sidecar support claims, upstream/opencode init or source edits, fake cursor route, polling removal, SampleOrchestration, or host layout work.

Wave 5C done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Verify assigned worktree and branch | Complete | `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short` showed the assigned worktree, branch `ai/cleanup-readiness-plan`, and clean initial status. | None. |
| Inspect current runtime event implementation | Complete | Reviewed SSE loop, local session filtering, reconnect/polling fallback, active-session reset, diagnostics, and fake-server Runtime tests. | None. |
| Add filtered active-session event stream | Complete | `RunEventStreamOnceAsync` builds `/event?sessionID=<active session id>` while active-session filtering remains local and event type filtering is not added. | None. |
| Add filtered-stream fallback | Complete | Rejected/early-failed filtered connections flip the runtime instance to unfiltered `/event` and record an internal `event.filtered-fallback` diagnostic. | None. |
| Add session replacement safety | Complete | Event-loop generation/cancellation now cancels a stream for the old active session and starts a new stream for the replacement session. | None. |
| Preserve polling/reconciliation behavior | Complete | Existing `server.connected`, reconnect delay, queued/full refresh, and active-run polling paths are left in place; focused slow RuntimePolling tests are included in validation below. | None. |
| Update focused tests | Complete | Runtime fake-server tests cover filtered connection, local filtering, fallback to unfiltered, replacement-session reconnection, and existing polling fallback behavior. | None. |
| Update durable docs | Complete | Updated current-state, control-contract, compatibility/versioning, transcript-projection, and this active plan with fallback-only scope and removed cursor-replay roadmap wording. | None. |
| Validate and commit | Complete after local handoff commit | Validation evidence is recorded below; final response records the commit hash. | None after local commit. |

Wave 5C validation evidence:

- First `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~EventStream" -m:1` attempt failed `EventStreamConnectsWithActiveSessionFilterAndKeepsLocalSessionFiltering` because the test pushed a status event without updating the fake server's `/session/status` payload, so refresh reconciliation correctly restored idle state; the test was fixed to update server status before pushing the event.
- Rerun `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~EventStream" -m:1`: passed, 4 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build OpenCodeAvalonia.sln -m:1`: passed, 0 warnings, 0 errors.
- Final `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~EventStream" -m:1`: passed, 4 tests.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: passed Core 15, Runtime 118, Controls 168, SampleHost 19.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling" -m:1`: passed Runtime 2 tests; other projects reported no matching tests.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1`: passed as command-level validation; Runtime 9 tests were reported and other projects reported no matching tests, but this Wave 5C evidence does not claim live custom-sidecar artifact proof unless the historical output also proves asset-root-backed live assertions ran.
- `git diff --check`: passed with LF-to-CRLF normalization warnings only.

Wave 5C Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

Wave 5D local descriptor rendering evidence, 2026-05-02:

- Scope completed: implemented the descriptor-optional local Core/Controls rendering slice for tool display details.
- Core contract: `OpenCodeToolMessagePart.DisplayDescriptor` now carries additive display-only header, title, status text, detail rows, and patch-progress hints through `OpenCodeToolDisplayDescriptor` records.
- Controls rendering: tool detail rows prefer descriptor header/title/status/details/patch progress when present, then fall back to the existing `apply_patch` parser and generic raw detail rendering when descriptors are absent or incomplete.
- Expansion behavior: tool expansion keys still use the existing call-id/ordinal privacy-safe key path; descriptor text is not added to exported expansion keys.
- Scope kept out: no `SupportsToolDisplayDescriptors` capability, no runtime parser support, no upstream/opencode source or submodule init, no current-sidecar support claim, no host tool mediation/control, no SampleOrchestration, and no host layout work.

Wave 5D done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Verify assigned worktree and branch | Complete | `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short` showed the assigned worktree, branch `ai/cleanup-readiness-plan`, and clean initial status. | None. |
| Inspect current tool rendering and contract shape | Complete | Reviewed `OpenCodeToolMessagePart`, Controls tool-detail view items, existing `apply_patch` parser, rendering state, and focused Core/Controls/Runtime tests. | None. |
| Add descriptor-optional Core contract | Complete | Added `OpenCodeToolDisplayDescriptor`, detail descriptor, patch-progress descriptor, and patch-file descriptor records plus `OpenCodeToolMessagePart.DisplayDescriptor`. | None. |
| Prefer descriptors in Controls rendering | Complete | `OpenCodeToolDetailViewItem` now uses descriptor header/title/status/details/patch-progress first while preserving raw detail fallback and `apply_patch` parser fallback. | None. |
| Preserve existing parser/tests and keys | Complete | Existing `ApplyPatchToolDetailsShowDerivedPatchProgress`, copy-field, and expansion snapshot tests continue to pass; expansion-key generation was not changed. | None. |
| Update focused tests | Complete | Core snapshot JSON test covers descriptor round trip; Controls descriptor tests prove descriptor display precedence over derived patch details/raw details and incomplete descriptor patch-progress fallback to the existing parser. Runtime tests were not added because runtime parsing was not changed. | None. |
| Update durable docs | Complete | Updated current-state, control-contract, transcript-projection, compatibility/versioning, repo-map, and this active plan. | None. |
| Validate and commit | Complete after local handoff commit | Validation evidence is recorded below; final response records the commit hash. | None after local commit. |

Wave 5D validation evidence:

- First `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build OpenCodeAvalonia.sln -m:1` attempt failed with one compile error because descriptor patch-file hints initially used a display `ChangeText` string while the existing Controls view item requires addition/deletion counts; fixed by changing the descriptor to additive/deletion count hints.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build OpenCodeAvalonia.sln -m:1`: passed, 0 warnings, 0 errors.
- `dotnet test tests/OpenCodeAvalonia.Core.Tests/OpenCodeAvalonia.Core.Tests.csproj --filter "FullyQualifiedName~ToolDisplayDescriptor|FullyQualifiedName~SessionSnapshot" -m:1`: passed, 2 tests.
- First `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ToolDisplayDescriptor|FullyQualifiedName~ApplyPatchToolDetailsShowDerivedPatchProgress|FullyQualifiedName~ToolDetailCopyButtonsCopyOnlySelectedToolField|FullyQualifiedName~ToolDetailExpansionRoundTripsThroughControlSnapshotPresentationState" -m:1` attempt failed the new descriptor test because descriptor detail labels were still flowing through generic diagnostic label formatting; fixed so descriptor detail labels render as supplied while raw details keep existing formatting.
- Rerun `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ToolDisplayDescriptor|FullyQualifiedName~ApplyPatchToolDetailsShowDerivedPatchProgress|FullyQualifiedName~ToolDetailCopyButtonsCopyOnlySelectedToolField|FullyQualifiedName~ToolDetailExpansionRoundTripsThroughControlSnapshotPresentationState" -m:1`: passed, 5 tests.
- Runtime focused parser tests: not run/not applicable because runtime parser support was intentionally not added for this local Core/Controls slice.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering" -m:1`: passed, 4 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: passed Core 15, Runtime 115, Controls 168, SampleHost 19.
- `git diff --check`: passed with LF-to-CRLF normalization warnings only.
- `git grep -n -E "^(<<<<<<<|=======|>>>>>>>)" -- .`: passed, no matches.

Wave 5D Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

Wave 5 gate: every new runtime route/event/display seam is either live-proven through the supported custom sidecar path or capability-gated/fail-closed.

Wave 5 snapshot slash-command fail-closed follow-up evidence, 2026-05-02:

- Scope completed: snapshot import no longer trusts historical `SupportsSlashCommands` or `AvailableCommands` as current selected-artifact truth.
- Runtime behavior: imported command affordances now use current runtime `GET /command` discovery when the internal command-list route latch is supported; when that route is unsupported or unknown, imported command support is forced false/empty.
- Proof added: Runtime tests cover stale snapshot commands imported against an unsupported `/command` route, command execution failing closed before posting, and stale snapshot command names being replaced by current runtime discovery rows when `/command` is supported.
- Scope kept out: no upstream route changes, sidecar behavior changes, public API changes, Controls UI rewrites, host slash command execution, or product-policy changes.

Wave 5 snapshot slash-command fail-closed done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Verify assigned worktree and branch | Complete | `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short` showed the assigned worktree, branch `ai/cleanup-readiness-plan`, and clean initial status. | None. |
| Inspect snapshot and command capability behavior | Complete | Reviewed `OpenCodeRuntimeSession.Snapshots.cs`, command route latches/execution guards, Runtime tests, and command/snapshot docs. | None. |
| Fail closed stale imported slash-command facts | Complete | `NormalizeImportedRouteCapabilities(...)` now projects `SupportsSlashCommands` and `AvailableCommands` from current command-list route discovery only, otherwise false/empty. | None. |
| Preserve other snapshot scrubbing | Complete | Existing visible context, staged context, compaction recall, authoritative work-boundary route-state, task progress, and todo scrubbing remains in the same normalization block. | None. |
| Update focused tests | Complete | Added unsupported-route stale snapshot and supported-route current-discovery Runtime tests. | None. |
| Update durable docs | Complete | Updated current-state, control-contract, compatibility/versioning, and this active plan. | None. |
| Validate and commit | Complete after local handoff commit | Build, focused Runtime tests, fast suite, whitespace check, and conflict-marker grep are recorded below; final response records the commit hash. | None after local commit. |

Wave 5 snapshot slash-command fail-closed validation evidence:

- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build "OpenCodeAvalonia.sln" -m:1`: passed, 0 warnings, 0 errors.
- First focused Runtime command `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~ImportSnapshot|FullyQualifiedName~CommandListRoute404DisablesSlashCommandsAndCommandExecutionFailsClosed|FullyQualifiedName~RuntimeCommandExecutionRejectsUnknownAndDisabledCommandsBeforePosting" -m:1` failed existing `ImportSnapshotPreservesLocalWorkBoundariesWithoutPromotingRouteSupport` with an empty work-boundary assertion, matching prior plan-recorded intermittent snapshot timing behavior.
- Exact rerun `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~ImportSnapshotPreservesLocalWorkBoundariesWithoutPromotingRouteSupport" -m:1`: passed, 1 test.
- Rerun focused Runtime command `dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --filter "FullyQualifiedName~ImportSnapshot|FullyQualifiedName~CommandListRoute404DisablesSlashCommandsAndCommandExecutionFailsClosed|FullyQualifiedName~RuntimeCommandExecutionRejectsUnknownAndDisabledCommandsBeforePosting" -m:1`: passed, 6 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow" -m:1`: passed Core 15, Runtime 120, Controls 170, SampleHost 19.
- `git diff --check`: passed with LF-to-CRLF normalization warnings only.
- `git grep -n -E '^(<<<<<<<|=======$|>>>>>>>)' -- . ':!upstream/opencode/node_modules' ':!**/bin/**' ':!**/obj/**'`: passed, no matches.

Wave 5 snapshot slash-command fail-closed Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

Event cursor replay roadmap removal evidence, 2026-05-02:

- User decision applied: full session-scoped event cursor replay is removed as an OpenCodeAvalonia roadmap, current gap, deferred item, and maybe-someday obligation because it is an upstream/server transport feature and not known to be required by OpenCode desktop/app normal recovery.
- Current factual runtime behavior preserved: best-effort `/event?sessionID=<active session id>`, local current-session filtering, unfiltered `/event` fallback, refresh/reconciliation, and polling fallback remain the supported posture.
- Terminology boundary preserved: compaction replay/overflow replay terminology remains untouched because it describes transcript/compaction projection machinery, not session event transport replay.
- Future rule: if upstream independently ships stable replay, evaluate it then as a new external capability with normal source-vs-artifact proof rather than treating it as a retained obligation.

Event cursor replay cleanup done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Verify assigned worktree and branch | Complete | `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short` showed the assigned worktree, branch `ai/cleanup-readiness-plan`, and clean initial status. | None. |
| Search docs/plans for event cursor replay routing | Complete | Searched docs/plans for `event cursor`, `cursor replay`, `session-scoped event`, `event replay`, `future replay`, `replay.*gap`, `/event?sessionID`, and related fallback wording, while excluding compaction replay semantics from removal. | None. |
| Remove roadmap/gap/planned replay obligation | Complete | Updated current docs, plan routing, gap ledgers, and historical supersession language so event cursor replay is not listed as current/next/pending/deferred OpenCodeAvalonia work. | None. |
| Preserve factual 5C behavior | Complete | Kept documented best-effort session-filtered SSE, local filtering, unfiltered fallback, refresh/reconciliation, and polling fallback behavior. | None. |
| Validate docs-only cleanup | Complete | `git diff --check` passed with normal LF-to-CRLF warnings only; `git grep -n -E "^(<<<<<<<|=======|>>>>>>>)" -- .` found no conflict markers. No build/tests required because only docs/plans changed. | None. |
| Commit local handoff | Complete after local commit | Final response records the local task-branch commit hash. | None after commit. |

Event cursor replay cleanup Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Wave 2-5 Gap-Analysis Closure Before Wave 6E

Date: 2026-05-02

Scope: final pre-Wave 6E readiness sweep for Wave 2-5 gap-analysis closure only. This section does not perform or complete Wave 6E, does not change plan routing/current authority, and does not promote any new Wave 6E audit findings. The validation commands below passed, so the branch is ready to start Wave 6E; Wave 6E itself remains not started and not complete.

Commit evidence present locally:

| Wave | Gap-analysis follow-up commit | Subject |
| --- | --- | --- |
| Wave 2 | `3c696a6` | `Prove compaction recall route initial state` |
| Wave 3 | `4ebbba1` | `Clarify stale docs routing` |
| Wave 4 | `b5305ee` | `Repair Wave 4 evidence provenance` |
| Wave 5 | `68454ea` | `Harden snapshot slash command import` |

Pre-6E closure checklist:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Wave 2 gap fixes recorded and validated | Complete | Wave 2 route-state/snapshot import and compaction-recall follow-up evidence is recorded above; local commit evidence includes `3c696a6`; final readiness validation passed below. | None. |
| Wave 3 gap fixes recorded and validated | Complete | Wave 3 stale routed-docs cleanup evidence is recorded above; local commit evidence includes `4ebbba1`; final readiness validation passed below. | None. |
| Wave 4 gap fixes recorded and validated | Complete | Wave 4 provenance/handoff evidence repair is recorded above; local commit evidence includes `b5305ee`; final readiness validation passed below. | None. |
| Wave 5 gap fixes recorded and validated | Complete | Wave 5 snapshot slash-command fail-closed evidence is recorded above; local commit evidence includes `68454ea`; final readiness validation passed below. | None. |
| Docs/current-routing state | Complete | `plans/README.md` was reviewed and left unchanged because readiness routing/current authority did not change; stale-wording greps found no active stale claims. | None. |
| Validation state | Complete | Required validation commands passed as recorded below. | None. |
| Handoff state | Complete after local handoff commit | This readiness sweep changed only this plan section and commits locally on `ai/cleanup-readiness-plan`; final response records the commit hash. | None after local commit. |
| Manual blocker ledger state | Clear | Existing Wave 2-5 follow-up ledgers are clear, and this sweep needs no provider credential, live sidecar proof, upstream publication, external mutation, manual QA, release credential, or product decision. | None. |

Pre-6E readiness validation evidence:

- `git status --short`: showed one scoped edit to this active plan before final commit.
- Build with dev-sidecar enforcement disabled and serial MSBuild: passed, 0 warnings, 0 errors.
- Fast solution test suite with dev-sidecar enforcement disabled and serial MSBuild: passed Core 15, Runtime 120, Controls 170, SampleHost 19.
- Focused Runtime readiness test filter covering snapshot import, compaction recall, and command-list fail-closed behavior: passed, 6 tests.
- `git diff --check`: passed with LF-to-CRLF normalization warnings only; no whitespace errors.
- Exact stale route-state hydration wording grep: first run matched only the pending-command checklist row in this new section; after replacing literal pending commands with result wording, no active stale docs claim remains.
- Removed list-method stale wording grep: first run matched only the pending-command checklist row in this new section; after replacing literal pending commands with result wording, no active stale docs claim remains.
- `SampleOrchestration` stale-routing grep: remaining matches are allowed rejection, negative-guard, or historical/supersession text in `AGENTS.md`, `README.md`, current authority docs, the 2026-05-02 decisions, historical plans, and this active-plan evidence. No active deferred `SampleOrchestration` routing remains.
- Conflict-marker grep across the worktree excluding submodule dependencies and build outputs: passed, no matches.

Pre-6E readiness Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

### Wave 6: Final Refactors And Release Readiness Checks

| Package | Scope | Required validation | Dependencies |
| --- | --- | --- | --- |
| 6A. Split `OpenCodeRuntimeSession` | Move-only partial decomposition after behavior latches settle. | Focused runtime tests for moved areas, then fast suite. | After Wave 2 and any Wave 5 package touching runtime behavior. |
| 6B. Isolate diagnostics snapshot builder | Keep diagnostics internal/sample-only but reduce direct coupling. | Diagnostics/export/redaction/projection tests. | Easier after projection extraction. |
| 6D. XAML resource/style extraction | Move resources/styles out of monolithic XAML; leave recursive/event-heavy template until proven. | Build/XAML compile; controls rendering/layout tests. | After `CompactionEvent` deletion and event-sensitive splits. |
| 6E. Final readiness audit | Re-run read-only xhigh review lanes against completed cleanup. | Review findings plus full required validation evidence. | Last. |
| 6F. Control state hardening | Resolve Option 3, imported volatile compaction expansion, and nested disclosure trim behavior after projection/tests are calmer. | Focused projection/presentation-state snapshot tests; fast suite; targeted rendering tests if UI behavior changes. | After 4A and preferably after 4B. |

Wave 6A fuller runtime-session partial decomposition, 2026-05-02:

Scope: move-only `OpenCodeRuntimeSession` decomposition. This pass changes the root runtime session type to `partial` and moves existing method/record bodies into same-namespace partial files without renaming the class, changing constructors, changing implemented interfaces, changing `EditorBrowsable` posture, adding collaborators/services, changing public API, changing runtime routes, changing sidecar behavior, changing Controls/XAML/SampleHost behavior, or splitting tests.

Partial-file shape:

- `OpenCodeRuntimeSession.cs` remains the state/constructor/interface shell plus lifecycle, prompt/context/command/action methods, event-loop and refresh/polling loops, capability/route-state application, live transcript mutation, and work-boundary/provisional compaction logic that was too tightly interleaved to move safely without behavior edits.
- `OpenCodeRuntimeSession.ProtocolParsing.cs` contains moved JSON/model/protocol parsing helpers, message/part/tool parsing, agent/command/file/session reference parsing, todo parsing, runtime-action result parsing, optional JSON readers, token normalization, diagnostic extraction, and moved nested parsing records.
- `OpenCodeRuntimeSession.Snapshots.cs` contains moved snapshot export/import, import validation/notices, recoverable-boundary creation, checkpoint references, autosave restore/write/trim, and persistence path helpers.
- `OpenCodeRuntimeSession.Transport.cs` contains moved HTTP client/health/send helpers plus guarded diagnostic event/refresh recording helpers.

Wave 6A done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Verify assigned worktree and branch | Complete | `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short` showed the assigned worktree, branch `ai/cleanup-readiness-plan`, and clean initial status. | None. |
| Make runtime session partial without API changes | Complete | `OpenCodeRuntimeSession` is now `public sealed partial class`; constructors, interfaces, and `EditorBrowsable` attributes are unchanged. | None. |
| Move protocol parsing helpers | Complete | Added `OpenCodeRuntimeSession.ProtocolParsing.cs` with moved parser/helper/record bodies; no runtime parser behavior was edited. | None. |
| Move snapshot helpers | Complete | Added `OpenCodeRuntimeSession.Snapshots.cs` with moved snapshot/import/autosave/helper bodies; no snapshot or persistence behavior was edited. | None. |
| Move transport/diagnostic helpers | Complete | Added `OpenCodeRuntimeSession.Transport.cs` with moved HTTP send, health, and runtime diagnostic recording helpers. | Event-loop/SSE and polling loops intentionally remain in root. |
| Record root residuals honestly | Complete | The root still owns lifecycle, prompt/context/command/action public methods, event-loop/SSE, refresh/polling, capabilities/route state, live transcript mutation, and work-boundary/provisional compaction logic because those groups are tightly interleaved. | Future move-only passes may split them only if they remain compile-safe and behavior-neutral. |
| Update durable docs | Complete | This plan and `docs/architecture/repo-map.md` record the runtime partial-file shape. | None. |
| Validate and commit | Complete after local handoff commit | Required Wave 6A validation commands are recorded below; final response records the commit hash. | None after local commit. |

Wave 6A validation evidence:

- `git diff --check`: passed with LF-to-CRLF normalization warnings only.
- `git grep -n -E '^(<<<<<<<|=======$|>>>>>>>)' -- . ':!upstream/opencode/node_modules' ':!**/bin/**' ':!**/obj/**'`: passed, no matches.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build "OpenCodeAvalonia.sln" -m:1`: passed, 0 warnings, 0 errors.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test "tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj" --no-build --filter "Speed!=Slow" -m:1`: passed, 118 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test "OpenCodeAvalonia.sln" --no-build --filter "Speed!=Slow" -m:1`: passed, Core 15, Runtime 118, Controls 170, SampleHost 19 tests.
- `Risk=RuntimePolling`: not run because event-loop and polling code were intentionally not moved in this pass.

Wave 6A Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

Wave 6B diagnostics builder isolation, 2026-05-02:

Scope: move-only/internal Controls diagnostics extraction. This pass keeps `OpenCodeControl.ExportDiagnosticSnapshotAsync(...)` internal and behaviorally identical as the UI-thread/cancellation boundary, extracts control diagnostic snapshot composition into `OpenCodeControlDiagnosticSnapshotBuilder`, moves diagnostic text redaction into `OpenCodeDiagnosticTextRedactor`, and moves projection diagnostics methods into `OpenCodeControlViewModel.Diagnostics.cs` while preserving realized-message projection diagnostics, DTO records, JSON shape, option defaults, redaction hash/truncation behavior, path/tool/raw-payload gates, history limits, runtime diagnostic mapping, SampleHost diagnostics server routes, and public API posture.

Wave 6B done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Verify assigned worktree and branch | Complete | `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short` showed the assigned worktree, branch `ai/cleanup-readiness-plan`, and clean initial status. | None. |
| Preserve control export boundary | Complete | `OpenCodeControl.ExportDiagnosticSnapshotAsync(...)` remains internal, dispatches through `Dispatcher.UIThread.InvokeAsync(...)`, checks cancellation inside the UI-thread delegate, captures session/messages/work-boundaries/runtime/projection diagnostics, and delegates snapshot composition. | None. |
| Extract snapshot composition | Complete | Added internal `OpenCodeControlDiagnosticSnapshotBuilder` with the moved session/message/part/work-boundary/compaction/runtime mapping helpers and unchanged DTO construction. | None. |
| Centralize diagnostics redaction | Complete | Added internal `OpenCodeDiagnosticTextRedactor`; control snapshot building and projection diagnostics use it instead of redaction living on `OpenCodeControl`. | None. |
| Move projection diagnostics helpers | Complete | Added `OpenCodeControlViewModel.Diagnostics.cs` for `ExportProjectionDiagnostics(...)`, projection snapshot row/block builders, and realized `Messages`-based row export. | None. |
| Preserve excluded scopes | Complete | No Wave 6A runtime split, Wave 6D XAML, virtualization, upstream OpenCode, runtime routes, public API posture, SampleOrchestration, host tool-control seams, SampleHost routes, or endpoint DTO changes were made. | None. |
| Update durable docs | Complete | Updated this plan and `docs/architecture/repo-map.md` for the new internal Controls diagnostics file shape. | None. |
| Validate and commit | Complete after local handoff commit | Required Wave 6B validation is recorded below; final response records the commit hash. | None after local commit. |

Wave 6B validation evidence:

- `git diff --check`: passed with LF-to-CRLF normalization warnings only.
- `git grep -n -E '^(<<<<<<<|=======$|>>>>>>>)' -- . ':!upstream/opencode/node_modules' ':!**/bin/**' ':!**/obj/**'`: passed, no matches.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build "OpenCodeAvalonia.sln" -m:1`: passed, 0 warnings, 0 errors.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --no-build --filter "FullyQualifiedName~TranscriptCollapsesCompletedRuntimeWorkBoundaryToWorkingRow|Risk=TranscriptRendering" -m:1`: passed, 5 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test "tests/OpenCodeAvalonia.SampleHost.Tests/OpenCodeAvalonia.SampleHost.Tests.csproj" --no-build --filter "FullyQualifiedName~Diagnostics" -m:1`: passed, 7 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test "OpenCodeAvalonia.sln" --no-build --filter "Speed!=Slow" -m:1`: passed, Core 15, Runtime 118, Controls 170, SampleHost 19 tests.

Wave 6B Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

Wave 6D XAML resource/style extraction, 2026-05-02:

Scope: move-only Controls XAML extraction. This pass moves the exact current top-level `OpenCodeControl.axaml` resource entries into scoped `OpenCodeControl.Resources.axaml`, moves the exact current local style entries into scoped `OpenCodeControl.Styles.axaml`, and leaves `OpenCodeControl.axaml` with control-local `ResourceInclude`/`StyleInclude` references. It does not move `ScrollViewer.Resources`, `TranscriptMessageTemplate`, recursive template references, event handlers, named controls, automation names, bindings, resource key names, `ItemsRepeater`, `NonVirtualizingStackLayout`, public API, runtime behavior, SampleHost behavior, upstream OpenCode, or tests.

Wave 6D done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Verify assigned worktree and branch | Complete | `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short` showed the assigned worktree, branch `ai/cleanup-readiness-plan`, and clean initial status. | None. |
| Extract control resources | Complete | Added `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml` with the moved brush, thickness, and numeric resources from `OpenCodeControl.axaml` without key/value/type renames; build and representative resource tests passed. | None. |
| Extract control styles | Complete | Added `src/OpenCodeAvalonia.Controls/OpenCodeControl.Styles.axaml` with the moved local styles without selector/setter/animation/resource-reference changes; build and Controls risk suites passed. | None. |
| Keep includes scoped to the control | Complete | `OpenCodeControl.axaml` now contains only local `UserControl.Resources`/`UserControl.Styles` includes for the new files; no app/global resources or styles were introduced, and scoped resource/style resolution passed validation. | None. |
| Preserve excluded scopes | Complete | The transcript template, scroll-viewer resources, event-heavy XAML body, runtime/public API/SampleHost behavior, virtualization, upstream OpenCode, and `.csproj` were not changed. | None unless validation exposes packaging fallout. |
| Update durable docs | Complete | This plan records Wave 6D scope/done ledger/manual ledger, and `docs/architecture/repo-map.md` names the new Controls dictionaries. | None. |
| Validate and commit | Complete after local handoff commit | Required Wave 6D validation commands passed as listed below; final response records the commit hash. | None after local commit. |

Wave 6D validation evidence:

- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build "OpenCodeAvalonia.sln" -m:1`: passed, 0 warnings, 0 errors.
- `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --no-build --filter "FullyQualifiedName~VerticalitySpacingResourcesAreAppliedToRepresentativeSurfaces|FullyQualifiedName~ControlRendersBaselineTranscriptApprovalAndToolState|FullyQualifiedName~TranscriptHostDoesNotExposeSelectableTopLevelChrome|FullyQualifiedName~TranscriptProjectsCompactionBoundaryWithExpandableArchiveFirst|FullyQualifiedName~ControlsPublicExportSurfaceMatchesAllowlist" -m:1`: passed, 5 tests.
- `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --no-build --filter "Risk=ControlRichSurface|Risk=TranscriptRendering|Risk=TranscriptScroll" -m:1`: passed, 24 tests.
- `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --no-build --filter "Speed!=Slow" -m:1`: passed, 170 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test "OpenCodeAvalonia.sln" --no-build --filter "Speed!=Slow" -m:1`: passed, Core 15, Runtime 118, Controls 170, SampleHost 19 tests.
- `git diff --check`: passed with LF-to-CRLF normalization warnings only.
- `git grep -n -E '^(<<<<<<<|=======$|>>>>>>>)' -- . ':!upstream/opencode/node_modules' ':!**/bin/**' ':!**/obj/**'`: passed, no matches.

Wave 6D Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

Wave 6F control state hardening implementation, 2026-05-02:

Scope: repo-local Controls state hardening only. This pass filters non-persistent transcript detail expansion keys from imported/exported presentation state, preserves the single-open compaction archive policy across normal operator actions, recursively clears nested disclosure state when parent archive/detail rows collapse, and resets transcript scroll/detail anchor state across reset/rebind/shutdown. Virtualization, runtime route changes, sidecar behavior, public contract expansion, SampleHost layout work, and `SampleOrchestration` remain out of scope.

Wave 6F done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Verify assigned worktree and branch | Complete | `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short` showed the assigned worktree, branch `ai/cleanup-readiness-plan`, and clean initial status. | None. |
| Filter volatile imported expansion state | Complete | Presentation-state import/export now allows only persistent transcript-detail key families and ignores `v1:compaction-summary|...`/reasoning/unknown keys; focused snapshot test passed. | None. |
| Preserve single-open compaction archive behavior | Complete | Normal click behavior remains single-open; imported volatile compaction expansion and stale render-cache reuse no longer reopen archives outside operator action. | None. |
| Reset nested disclosure state recursively | Complete | Parent disclosure collapse now clears nested tool/working/generated-context/compaction state recursively; focused projection coverage passed. | None. |
| Reset transcript interaction state across lifecycle | Complete | Reset/rebind/shutdown now invalidate scroll follow/user/anchor/detail generations and clear pending detail anchors; lifecycle/scroll validation passed. | None. |
| Update durable docs | Complete | `docs/reference/control-contract.md`, `docs/reference/transcript-projection.md`, and this plan record the final state. | None. |
| Validate and commit | Complete after local handoff commit | Validation evidence is recorded below; final response records the commit hash. | None after local commit. |

Wave 6F validation evidence:

- `git diff --check` passed with LF-to-CRLF warnings only.
- `git grep -n -E '^(<<<<<<<|=======$|>>>>>>>)' -- . ':!upstream/opencode/node_modules' ':!**/bin/**' ':!**/obj/**'` returned no conflict-marker matches.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build "OpenCodeAvalonia.sln" -m:1` passed.
- Focused Wave 6F Controls filter passed after fixes: `SyntheticTranscriptProjectionKeysPreserveGeneratedValues`, `TranscriptProjectsCompactionBoundaryWithExpandableArchiveFirst`, `ImportedPresentationStateIgnoresVolatileCompactionSummaryExpansion`, `WorkingDetailExpansionRoundTripsThroughControlSnapshotPresentationState`, `ResetAsyncDisposesOwnedSessionsAndClearsControlState`, and `ShutdownAsyncDisposesOwnedSessionsAndClearsControlState`.
- `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "Speed!=Slow"` passed: 169 tests.
- `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --no-build --filter "Risk=TranscriptRendering|Risk=TranscriptScroll|Risk=ControlRichSurface"` passed: 24 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test "OpenCodeAvalonia.sln" --no-build --filter "Speed!=Slow" -m:1` passed: Core 15, Runtime 118, Controls 169, SampleHost 19 tests.

Wave 6F Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

Wave 6F follow-up stale same-control import fix, 2026-05-02:

Scope: address the review finding against commit `4126093` only. Same-control snapshot import after realized compaction archive/nested details must not retain stale volatile compaction archive state or nested tool/detail expansion state when projection fingerprints match. Virtualization scope remains unchanged and out of scope.

Wave 6F follow-up done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Add focused same-control import regression test | Complete | `SameControlSnapshotImportClearsRealizedCompactionNestedExpansionState` opens a compaction archive, expands a nested working row and nested tool detail, imports volatile/non-persistent presentation state on the same control, then verifies reopening uses collapsed defaults. | None. |
| Reset stale realized state during import | Complete | `ImportTranscriptPresentationState` resets realized transcript expansion/volatile state, clears render caches, and invalidates current message view items before applying imported persistent overrides. | None. |
| Keep scope narrow | Complete | Changes are limited to Controls import/render-state handling, the focused Controls test, and this plan update; virtualization and broader Wave 6 scope are unchanged. | None. |
| Validate and hand off | Complete after local handoff commit | Focused and Controls fast validation passed; `git diff --check` passed with LF-to-CRLF warnings only; conflict-marker search returned no matches. | Commit locally. |

Wave 6F follow-up validation evidence:

- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "FullyQualifiedName~SameControlSnapshotImportClearsRealizedCompactionNestedExpansionState"` passed: 1 test.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --no-build --filter "FullyQualifiedName~ImportedPresentationStateIgnoresVolatileCompactionSummaryExpansion|FullyQualifiedName~SameControlSnapshotImportClearsRealizedCompactionNestedExpansionState|FullyQualifiedName~WorkingDetailExpansionRoundTripsThroughControlSnapshotPresentationState|FullyQualifiedName~ToolDetailExpansionRoundTripsThroughControlSnapshotPresentationState|FullyQualifiedName~TranscriptProjectsCompactionBoundaryWithExpandableArchiveFirst"` passed: 5 tests.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --no-build --filter "Speed!=Slow"` passed: 170 tests.
- `git diff --check` passed with LF-to-CRLF warnings only.
- `git grep -n -E '^(<<<<<<<|=======$|>>>>>>>)' -- . ':!upstream/opencode/node_modules' ':!**/bin/**' ':!**/obj/**'` returned no conflict-marker matches.

Wave 6F follow-up Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

### Locked Future: Transcript Virtualization

Transcript virtualization remains a locked future product-quality goal, but it is no longer part of Wave 6 implementation scope. The next virtualization attempt should happen after the Zellij-parity host path has enough real multi-conversation usage to establish measured transcript performance, memory, scroll-stability, and operator-experience evidence.

Future virtualization work must not be treated as a maybe or incidental cleanup. It should be reopened as its own measured workstream with current `Risk=TranscriptScroll` coverage, transcript rendering tests, memory/layout evidence, and explicit acceptance criteria for bottom-lock, off-bottom anchoring, variable-height rows, compaction/working rows, diagnostics affordances, focus behavior, and long-session density.

Transcript virtualization scope-lock done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Remove virtualization from Wave 6 implementation scope | Complete | Wave 6 heading and package table no longer list transcript virtualization as a Wave 6 package. | None. |
| Preserve virtualization as locked future work | Complete | Added this locked-future section with post-Zellij-parity host usage and measured long-conversation evidence as the reopening condition. | Open a dedicated future virtualization workstream after real host usage evidence exists. |
| Preserve validation expectations for future virtualization | Complete | Future work still names `Risk=TranscriptScroll`, transcript rendering tests, memory/layout evidence, bottom-lock, anchoring, variable-height rows, compaction/working rows, diagnostics affordances, focus behavior, and density. | None until future workstream starts. |

Transcript virtualization scope-lock Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Future real-conversation performance evidence | Future virtualization acceptance criteria | Zellij-parity host usage across many conversations | The agent cannot create representative operator usage before the host exists and is exercised. | Remove from Wave 6 and reopen as a dedicated future workstream after usage evidence exists. | User directed deferral until after Zellij-parity host testing. | Deferred by scope | Continue Wave 6 without virtualization. |

## Wave 6E Final Readiness Audit Closure

Date: 2026-05-02

Scope: docs/routing final readiness closure only. This pass fixes stale historical-plan and current-doc wording traps identified by read-only Wave 6E audit lanes, records final readiness evidence, runs the requested validation matrix, and commits the scoped 6E closure locally. It does not change code behavior, product/runtime APIs, sample behavior, sidecar behavior, release posture, project layout, `plans/README.md` routing, merge/push state, protected-root state, or worktree cleanup.

Read-only audit lane evidence:

| Lane | Evidence supplied | Result |
| --- | --- | --- |
| Docs/routing audit | User supplied final 6E audit findings for historical plan and current-doc stale traps. | Found medium stale traps in `plans/2026-04-27-locked-in-incomplete-work-plan.md`, `plans/2026-04-22-control-transcript-performance-baseline-lock-plan.md`, `plans/2026-04-28-implementation-gap-check-plan.md`, `docs/architecture/product-boundary.md`, and `docs/reference/control-contract.md`. |
| Source/validation audit | User supplied source/validation audit result. | Found no blocking source findings and recommended the final validation commands below. |
| Branch/ledger audit | User supplied branch/ledger audit result. | Found no blocking handoff findings, with the requirement that 6E be durably recorded and committed locally without claiming push, merge, root sync, or cleanup. |

Findings fixed:

- `plans/2026-04-27-locked-in-incomplete-work-plan.md` no longer reads as if `product-boundary.md` still plans `SampleOrchestration`; the sample/reference reconciliation ledger row is marked superseded for current docs while preserving historical/rejection context.
- `plans/2026-04-22-control-transcript-performance-baseline-lock-plan.md` now has a Wave 6E historical correction that removes current claims of `ListBox`/`VirtualizingStackPanel` true virtualization and routes true transcript virtualization to future work.
- `plans/2026-04-28-implementation-gap-check-plan.md` now has a broader Wave 1-6 cleanup supersession note for stale body entries about host command/list APIs, optional list methods, no package metadata/CI/accessibility/compatibility docs, incomplete `/turns` state, and `SampleOrchestration` routing.
- `docs/architecture/product-boundary.md` replaces residual `sample engine` framing with `sample/debug starter` or rejected sample-orchestration-layer wording.
- `docs/reference/control-contract.md` replaces the residual V1 acceptance reference to adopting the `sample engine` with adopting any sample/debug starter shell.

Wave 6E done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Verify assigned worktree and branch | Complete | `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short` showed `C:/Users/operator/source/repos/worktrees/OpenCodeAvalonia-cleanup-readiness-plan`, branch `ai/cleanup-readiness-plan`, and clean initial status. | None. |
| Fix docs/routing stale traps | Complete | The five audit-identified files above were patched with targeted supersession/correction wording. | None. |
| Preserve scope boundaries | Complete | No code behavior, product/runtime APIs, sample behavior, sidecar behavior, release posture, project layout, or `plans/README.md` routing changed. | None. |
| Record final readiness evidence | Complete | This section records read-only audit evidence, findings fixed, validation, residual risks, done ledger, and manual blocker/bypass state. | None. |
| Validate Wave 6E closure | Complete | Requested validation commands passed as listed below. | None. |
| Commit local 6E handoff | Complete after local handoff commit | Commit hash will be recorded in final response. | None after commit. |

Wave 6E validation evidence:

- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet build "OpenCodeAvalonia.sln" -m:1`: passed, 0 warnings, 0 errors.
- `$env:OpenCodeAvaloniaEnsureDevSidecar='false'; dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow" -m:1`: passed; Core 15, Runtime 120, Controls 170, SampleHost 19 tests.
- `dotnet test "tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj" --filter "Risk=TranscriptRendering|Risk=TranscriptScroll|Risk=ControlRichSurface" -m:1`: passed, 24 tests.
- `dotnet test "OpenCodeAvalonia.sln" --filter "Risk=RuntimePolling" -m:1`: passed; Runtime 2 tests, with no matching tests in Core/Controls/SampleHost projects.
- `dotnet test "OpenCodeAvalonia.sln" --filter "Risk=RuntimeSidecar" -m:1`: passed as a test command; Runtime 9 tests were reported, with no matching tests in Core/Controls/SampleHost projects. This is command-level validation only unless the historical output also proves `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` was populated and the live asset-root assertions actually ran; Wave 6E does not claim live custom-sidecar artifact proof from this command alone.
- `git diff --check`: passed with LF-to-CRLF normalization warnings only for touched Markdown files; no whitespace errors.
- `git grep -n -E '^(<<<<<<<|=======$|>>>>>>>)' -- . ':!upstream/opencode/node_modules' ':!**/bin/**' ':!**/obj/**'`: passed, no matches.

Wave 6E targeted stale-term grep evidence:

- `SampleOrchestration` deferred/future grep returned only rejection, negative-guard, supersession, or historical-plan matches; no active route to create `SampleOrchestration` remained.
- Virtualization-current grep returned the newly corrected historical baseline plan, other historical virtualization execution records, future virtualization routing, and current non-authority upstream/research references; no current authority doc now claims true transcript virtualization is implemented.
- Removed list API/list method grep returned current capability-based control-contract wording, supersession/historical plan entries, Wave 2 completion evidence, and guard tests asserting `ListAgentsAsync`/`ListCommandsAsync` are absent.
- Route-state import authority grep returned current capability/snapshot authority docs, current runtime/tests, and Wave 2/5 completion evidence; stale route-state hydration wording was not revived.
- Official-sidecar, ambient `PATH`, multi-RID, stable `1.0`, formal accessibility, host tool override, and host command execution grep returned current rejection/deferral/scope-guard wording or historical plans; no current support claim for official sidecars, ambient PATH fallback, complete multi-RID first-RC support, stable `1.0`, formal accessibility validation, host tool override/control, or host command execution was found.

Residual risks:

- Historical plans may still contain old terms where they are explicitly historical, superseded, rejected, or future-only context; Wave 6E fixes the current-looking traps identified by the audit rather than rewriting historical records wholesale.
- `Risk=RuntimeSidecar` can prove only the test path that runs in this environment. Because the exact historical output recorded here does not prove runtime asset-root provenance, Wave 6E treats it as command-level validation and does not claim live custom-sidecar artifact proof; if environment gating skips live assertions, future reports must say skipped/not applicable rather than live sidecar proof.
- This closure does not claim release-grade sidecar distribution, multi-RID support, stable `1.0` API compatibility, formal accessibility validation, host tool override/control, host command execution, merge to `dev`, root sync, or worktree cleanup.

Wave 6E Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Final Deep-Dive Documentation Follow-Up

Date: 2026-05-02

Scope: docs-only wording correction for two final six-wave deep-dive audit findings. This pass improves sidecar validation wording in the Wave 6E record and supersedes stale active-authority/current-claim wording in `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md`. It does not run or require new live sidecar proof, change product/runtime APIs, change tests/scripts/code, weaken the custom current-RID sidecar-only policy, alter sample behavior, merge/push, root-sync, or clean up the worktree.

Follow-up done ledger:

| Item | Status | Evidence | Remaining action |
| --- | --- | --- | --- |
| Verify assigned worktree and branch | Complete | `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short` showed `C:/Users/operator/source/repos/worktrees/OpenCodeAvalonia-cleanup-readiness-plan`, branch `ai/cleanup-readiness-plan`, and clean initial status. | None. |
| Correct Wave 6E sidecar wording | Complete | Wave 6E now records `Risk=RuntimeSidecar` as command-level validation unless the historical output proves `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` was populated and live asset-root assertions ran. | None. |
| Supersede stale rebaseline active-authority wording | Complete | `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md` now has top-level supersession wording that routes to this plan, current-state, and current decisions. | None. |
| Supersede stale cross-platform sidecar matrix claims | Complete | The old rebaseline plan now marks cross-platform RID matrix wording as historical/superseded and routes first RC to current-RID custom-sidecar-only truth. | None. |
| Supersede stale true virtualization claims | Complete | The old rebaseline plan now stops claiming current true `ListBox`/`VirtualizingStackPanel` virtualization and routes transcript virtualization to future work after Zellij-parity host usage evidence. | None. |
| Validate docs-only follow-up | Complete after final validation | Required validation commands are recorded below. | None after local commit. |
| Commit local handoff | Complete after local handoff commit | Final response records the commit hash. | None after commit. |

Follow-up validation evidence:

- `git diff --check`: passed with LF-to-CRLF normalization warnings only for touched Markdown files; no whitespace errors.
- `git grep -n -E 'Status: Active|active execution authority|VirtualizingStackPanel|virtualized ListBox|cross-platform RID matrix|Risk=RuntimeSidecar.*passed' -- plans/2026-04-22-post-workpiece-3-rebaseline-plan.md plans/2026-05-01-cleanup-readiness-lockdown-plan.md docs/reference/compatibility-versioning.md docs/architecture/current-state.md`: reviewed after edits. Remaining matches are allowed only as superseded historical wording, future-scoped validation matrix wording, or current non-overclaim custom-sidecar policy wording.
- `git grep -n -E '^(<<<<<<<|=======$|>>>>>>>)' -- '*.md'`: passed, no matches.
- Build/tests: not run, not applicable because this is a docs-only wording correction and the user did not require new live sidecar proof.

Follow-up Manual Blocker And Bypass Ledger:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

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
| Transcript virtualization | Locked future work after Zellij-parity host usage produces real long-conversation performance evidence; not Wave 6 scope and not incidental cleanup. |
| SampleOrchestration | Rejected; do not create the project, tests, layer, package, namespace, or equivalent shared sample orchestration engine. |
| Zellij-style layout | Promoted future richer sample-host direction; not current cleanup implementation scope and not reusable-control scope. |

## Completion Notes For Future Agents

- Clean completion wording is allowed only after the requested package scope, docs, validation, ledger, and local branch handoff are satisfied.
- If a package is too large to finish in one branch, report it as incomplete or split it into a smaller committed branch rather than claiming the whole wave complete.
- The coordinating agent must synthesize subagent evidence against actual diffs and validation output before reporting completion.
