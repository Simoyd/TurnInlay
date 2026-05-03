# Deknot Closure Implementation Plan

## Supersession Note
This plan records the pre-route-boundary deknot closure state. Its statements that no authoritative turn/work-boundary route exists are superseded by `plans/2026-04-28-route-first-turn-boundary-seam-plan.md` and the current post-route gap view in `plans/2026-04-28-post-route-boundary-gap-check-plan.md`.

Use this file as historical execution context, not as current evidence that the `/session/{sessionID}/turns` seam is still blocked.

Date: 2026-04-27

## Purpose
This is the active coordinating plan for the remaining work governed by:

- `plans/2026-04-27-code-reduction-deknot-options-plan.md`
- `plans/2026-04-27-locked-in-incomplete-work-plan.md`

This plan does not replace those authority records. It is the live done ledger for this task worktree and must stay honest about implemented work, validation, docs, sidecar artifact proof, and task-branch handoff.

## Phase 1 Rebaseline
Six focused research agents audited the current repo state before implementation:

| Agent | Scope | Integrated finding |
| --- | --- | --- |
| 1 | Turn/work-boundary/compaction facts | Current `Working` and `Compacted` projection is still rebuilt locally from prompt ids, parent/final metadata, summary/synthetic metadata, compaction markers, and idle boundaries. No authoritative upstream `turns` route exists in OpenCodeAvalonia code. The `upstream/opencode` submodule is not initialized in this task worktree, so route-source inspection must initialize that submodule before upstream edits. |
| 2 | Sidecar artifact/provenance | Built-in runtime support is custom-sidecar-only. App-local dev proof through the one-step workflow is enough for local implementation claims, but published multi-RID custom release proof remains incomplete. Fake-server/source tests cannot prove a new runtime seam is available through the supported sidecar. |
| 3 | Safe control/API cleanup | Safe near-term cleanup includes dead bubble-era converters, unused `OnRuntimeActionClick`, direct boolean bindings instead of `TranscriptBlockKindVisibilityConverter`, and internal simplification. Public API cleanup around `OpenCodeCommandSource.Host`, optional list methods, and staged context needs compatibility-aware treatment. |
| 4 | Docs/product truth | README/current-state/older plans still contain some stale packaged/official-sidecar wording; product-boundary and website/cold-start docs still blur landed `SampleHost` versus rejected `SampleOrchestration`; contract docs need cleaner current-vs-planned wording. |
| 5 | Release/compat/accessibility gaps | Release metadata/CI/pack readiness, advanced host-session compatibility, host slash/tool boundary, API inventory, accessibility acceptance, and compatibility/versioning guidance remain incomplete. |
| 6 | Validation strategy | All implementation slices need `dotnet build` and fast tests at minimum. Runtime seam claims require fake-server tests plus live custom-sidecar proof or explicit fail-closed documentation. UI/projection changes require exact controls tests and relevant risk groups. |

## Integrated Implementation Order
1. Preserve the route-first priority, but do not delete runtime/control fallback reconstruction until a current-RID app-local custom sidecar exposes and validates an authoritative turn/work-boundary seam.
2. Initialize and inspect `upstream/opencode` only inside this task worktree before any upstream source design or edit.
3. If the route seam cannot be fully source-and-artifact proven in this pass, implement only capability-gated/fail-closed .NET-facing scaffolding or leave the item incomplete with evidence; do not claim default support.
4. Take safe local cleanup/API/docs wins that are compile-backed and do not expand public host surface or delay the route seam.
5. Close locked incomplete docs and release/compatibility posture as far as current scope allows, especially truths that prevent future agents from treating stale official sidecar or SampleOrchestration wording as live authority.
6. Validate touched code with the strongest targeted commands from `docs/playbooks/test-selection.md`, then commit the safe task-branch state locally.

## Assumptions And Blockers
| Item | State | Evidence / handling |
| --- | --- | --- |
| Explicit model/reasoning controls for subagents | Tool-limited | The available task tool does not expose model or reasoning parameters. Dispatch prompts requested repo-standard `gpt-5.5`/`xhigh` where exposed. |
| `upstream/opencode` in this worktree | Initialized | Phase 1 found it uninitialized; the coordinator then ran `git submodule update --init upstream/opencode` in this task worktree and checked out `5a259e60eb27d570874a9a44c06c82829b2db093`. |
| Published custom multi-RID sidecar | Incomplete | Out of scope unless the user explicitly promotes release publication. Local dev proof can use app-local current-RID custom sidecar only. |
| Provider-backed automatic overflow compaction | Blocked/credentials-dependent | Do not claim automatic provider compaction without a deterministic live provider harness and artifact proof. |
| External cache cleanup or artifact publishing | Blocked from this repo context | No out-of-repo mutation is allowed. Provide a separate outside-operator prompt if external publication/cleanup is needed. |

## Source-Vs-Artifact Matrix
| Seam / claim | Source state | Artifact state | Capability / fallback | Required live proof |
| --- | --- | --- | --- | --- |
| Authoritative turn/work-boundary facts | Not implemented in OpenCodeAvalonia; upstream submodule was initialized in this task worktree for route inspection at the parent-recorded gitlink `5a259e60eb27d570874a9a44c06c82829b2db093`. | No known route-containing custom sidecar for this seam. | Keep current local reconstruction and raw fallback. Add a distinct capability only if/when route support is detected. | Current-RID app-local custom sidecar launched through the supported path, plus `Risk=RuntimeSidecar` or exact live route smoke. |
| Session-scoped event cursor/replay | Removed from OpenCodeAvalonia-owned roadmap/gap tracking. | No retained artifact obligation. | Keep best-effort session-filtered SSE, local filtering, unfiltered fallback, polling, and reconciliation fallback. | Evaluate only if upstream independently ships stable replay as a new external capability. |
| Compose resolver | Not implemented. | No route-containing sidecar. | Keep UI-local draft/caret/selection and existing local prompt-part fallback. | Live custom sidecar resolver proof before claiming route-backed support. |
| Command/action resolver | Not implemented. | No route-containing sidecar. | Keep `/new` control-local; keep current runtime-action/command fallback and disabled semantics. | Live custom sidecar resolver proof before deleting local classification. |
| Capability/session snapshot | Not implemented beyond existing normalized startup/snapshot behavior. | No route-containing sidecar. | Keep current route choreography and stable-resume envelope. | Live custom sidecar proof before reducing startup choreography. |
| Tool display descriptors | Not implemented upstream; current control derives `apply_patch` progress locally. | No descriptor-bearing sidecar. | Keep raw tool fallback; descriptor support must be optional. | Fake-server descriptor tests plus live custom sidecar proof before deleting parser. |
| Visible context sample path | Implemented through normal no-reply message append in current custom fork path. | Local custom app-local path is supported; official sidecars remain unsupported. | Unsupported sidecars fail closed; no staged-context fallback. | Existing and future `Risk=RuntimeSidecar` visible-context custom proof. |
| Provider-only staged context | Advanced fork-artifact seam only. | Not published as multi-RID default. | Keep capability-gated/fail-closed and document as advanced/custom-artifact-only. | Provider-once proof for whichever custom artifact path is claimed. |

## Acceptance Criteria
| Area | Done when |
| --- | --- |
| Phase 1 plan | This plan records integrated order, assumptions, blockers, source-vs-artifact matrix, validation plan, and flat ledger. |
| Route-first seam | Either an authoritative turn/work-boundary seam is implemented, capability-gated, fake-server-tested, and live-proven through the current-RID custom sidecar path, or it is explicitly marked incomplete/blocked with fallback preserved. |
| Runtime fallback safety | No fallback/reconstruction code is deleted unless the matching custom sidecar artifact is live-proven through the supported launch path. |
| Control cleanup | Only compile-backed dead-code/API/docs cleanup is applied; risky move-only extractions are deferred unless validation can cover them. |
| Docs truth | Durable docs reflect current custom-sidecar-only policy, visible-context sample path, rejected `SampleOrchestration`, advanced staged-context posture, and incomplete release/compatibility/accessibility state. |
| Validation | Build, fast tests, and touched-risk groups or exact tests are run with playbook timeouts; unavailable validation is recorded honestly. |
| Handoff | Safe changes are committed locally on the task branch; no task branch push or merge to `origin/dev` occurs without explicit user authorization. |

## Flat Done Ledger
| Status | Work item | Owner | File scope | Deliverable | Verification | Blocker | Done when |
| --- | --- | --- | --- | --- | --- | --- | --- |
| completed | Phase 1 six-agent rebaseline | coordinator + six research agents | docs/plans/source inspection | Integrated findings in this plan | Research-only, no commands required | None | Findings captured and ledger created. |
| completed | Active implementation plan | coordinator | `plans/2026-04-27-deknot-closure-implementation-plan.md` | This dated plan | Git diff review | None | Plan committed or included in safe handoff. |
| completed | Initialize upstream submodule for route-source inspection | coordinator | `upstream/opencode` under this worktree | Verified source inspection baseline | `git submodule update --init upstream/opencode`; status checks | None | Submodule initialized at recorded gitlink. |
| incomplete | Authoritative turn/work-boundary seam | coordinator + Phase 2 agents | `upstream/opencode`, `src/OpenCodeAvalonia.Runtime`, `src/OpenCodeAvalonia.Core`, tests | Route-backed normalized seam or explicit incomplete state | Fake-server tests, live custom sidecar proof if claimed | No authoritative route exists and no route-containing custom sidecar is proven | Fallback reconstruction preserved; route seam remains future work. |
| blocked | Control projection over authoritative facts | coordinator + Phase 2 agents | `src/OpenCodeAvalonia.Controls`, controls tests | Prefer authoritative facts where available, raw fallback preserved | `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering" --no-build` passed after fallback-preserving cleanup | Depends on authoritative seam availability | No collapse occurs from ambiguous/incomplete facts; route-backed projection remains future work. |
| incomplete | Compaction snapshot proof | coordinator + Phase 2/5 agents | core/runtime/control tests | Export/import reprojection tests for compaction-collapse facts | Not run as new proof because no runtime/artifact seam changed | Automatic provider overflow proof remains blocked/credentials-dependent | Existing fallback behavior is preserved; stronger real compaction/snapshot proof remains future work. |
| removed from roadmap | Session event cursor/replay seam | coordinator + Phase 3 agents | upstream/runtime/tests | No design/implementation routed by this repo plan | Docs-only cleanup evidence | User decision removed this as an OpenCodeAvalonia-owned obligation | Current session-filtered SSE, local filtering, unfiltered fallback, polling, and reconciliation fallback preserved. |
| incomplete | Compose resolver seam | coordinator + Phase 3 agents | upstream/runtime/control/tests | Runtime-owned semantic resolver where proven | Composer focused tests | No sidecar route yet | UI-local policy retained; existing local fallback preserved. |
| incomplete | Command/action resolver seam | coordinator + Phase 3 agents | upstream/runtime/control/tests | Runtime-owned command/action facts where proven | Command focused tests | No sidecar route yet | `/new` remains control-local; existing command/action fallback preserved. |
| incomplete | Capability/session snapshot seam | coordinator + Phase 3 agents | upstream/runtime/tests | Startup choreography reduction where proven | Startup/runtime tests | No sidecar route yet | Current startup choreography preserved. |
| incomplete | Tool display descriptors | coordinator + Phase 3 agents | runtime/control/tests | Descriptor-backed patch display where proven | Descriptor/control tests | No sidecar descriptor route yet | Raw/derived patch fallback preserved. |
| completed | Dead converter/handler cleanup | coordinator + Phase 4 agents | `src/OpenCodeAvalonia.Controls` | Removed confirmed dead code and stringly visibility converter usage; removed Release-only unused exception warning | Build, fast tests, and transcript rendering tests passed | None | Compile-backed cleanup passes. |
| deferred | Markdown/syntax move-only cleanup | coordinator + Phase 4 agents | controls internals | No broad extraction taken because it was not needed for safe closure and would increase churn | Not applicable | Risky if broad | Deferred by design; no product behavior depends on it. |
| incomplete | Public API minimization | coordinator + Phase 4/5 agents | core/control/docs/tests | `ActiveSessionId`, advanced `StageContextAsync`, host-provided `Session`, slash/tool posture, and optional list methods are documented; compatibility-sensitive removals are not made | Build and fast tests passed | Compatibility uncertainty | Public surface is honestly documented; deeper minimization remains future work. |
| completed | Sample/reference truth cleanup | coordinator + Phase 4/5 agents | README/docs/sample names/tests | SampleHost landed, SampleOrchestration rejected, visible context wording, and debug button naming are aligned | `dotnet test tests\OpenCodeAvalonia.SampleHost.Tests\OpenCodeAvalonia.SampleHost.Tests.csproj --no-build` passed; fast suite passed | None known | No stale staged-context/sample orchestration implication remains in current authority docs. |
| completed | Provider-only staged-context posture | coordinator + Phase 5 agents | docs/runtime/tests | Locked as advanced custom-artifact/dev-source-only unless proven default | Docs review; no runtime behavior changed | Published artifact incomplete | Advanced posture documented and fail-closed. |
| completed | Release readiness slice | coordinator + Phase 5 agents | csproj/docs/.github | Added product package metadata, sample non-packability, CI workflow, and release-readiness posture as far as scope allows | `dotnet pack OpenCodeAvalonia.sln -c Release` passed; output created product packages only in pack output | Published release artifacts remain incomplete | Release state is honest and validated where applicable. |
| completed | Accessibility criteria | coordinator + Phase 5 agents | docs/tests/control | Added accessibility acceptance criteria and manual checklist | Focused transcript controls tests and fast suite passed | Manual AT automation limits | Criteria documented; unautomated checks explicit. |
| completed | Compatibility/versioning guidance | coordinator + Phase 5 agents | docs/reference | Added API/snapshot/sidecar/package compatibility guidance and linked it from contract docs | Docs review, build, fast tests | None for docs guidance | Guidance exists and is referenced. |
| completed | Final validation and completion integrity | coordinator + six review agents | full diff | Phase 6 review, validation, commit | Build/tests/pack passed; six-agent review completed and focused rechecks cleared blocking doc/CI findings; local task-branch commit created | None for this bounded slice | Safe local task-branch commit exists; remaining blocked/incomplete items are recorded explicitly. |

## Validation Plan
| Change area | Commands |
| --- | --- |
| Any code or docs handoff | `dotnet build OpenCodeAvalonia.sln`; `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` with at least `600000ms`. |
| Runtime route/event/seam | Fake-server exact tests, then `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"` with at least `600000ms`; use app-local custom sidecar proof for default sample/dev claims. |
| Runtime polling/event fallback | `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling"` with at least `600000ms`. |
| Transcript projection/rendering | Exact controls tests first; `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"` with at least `600000ms`. |
| Transcript scroll/anchor behavior | `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` with at least `1800000ms`. |
| Rich control surface | `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` with at least `600000ms`. |
| Sample host behavior | `dotnet test tests\OpenCodeAvalonia.SampleHost.Tests\OpenCodeAvalonia.SampleHost.Tests.csproj` with at least `600000ms`. |
| Package/release metadata | `dotnet pack` for packageable product projects after metadata changes. |
| Full-suite need | Use `dotnet test OpenCodeAvalonia.sln` with at least `1800000ms` only when shared infrastructure or multiple slow risk groups change. |

## Completion Integrity Notes
- Do not mark this plan complete while any requested phase remains unimplemented, unvalidated, undocumented, unsafe to commit, or only source/fake-server-proven when artifact proof is required.
- If time or artifact/tooling prevents full six-phase closure, final reporting must say `Incomplete` or `Blocked` and name remaining items with the current branch/worktree/commit state.

## Validation Results
| Command | Result | Notes |
| --- | --- | --- |
| `dotnet build OpenCodeAvalonia.sln` | Passed | Serial rerun after the earlier parallel build/test contention; 0 warnings, 0 errors after the Release warning fix. |
| `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering" --no-build` | Passed | 4 passed; validates the transcript projection binding cleanup. |
| `dotnet test tests\OpenCodeAvalonia.SampleHost.Tests\OpenCodeAvalonia.SampleHost.Tests.csproj --no-build` | Passed | 11 passed; validates the visible-context button rename and sample host tests. |
| `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" --no-build` | Passed | Core 10, Runtime 75, Controls 127, SampleHost 11 passed. |
| `dotnet pack OpenCodeAvalonia.sln -c Release` | Passed | Release pack succeeded without warnings after the catch-variable cleanup; pack output created product package artifacts and did not create a sample-host package. |
| `dotnet pack OpenCodeAvalonia.sln --configuration Release --no-build --output artifacts/packages` | Passed | Exact CI pack command succeeded and produced Core, Runtime, and Controls packages/symbol packages only. |

## Remaining Blocked Or Incomplete Items
- Blocked: authoritative turn/work-boundary, session replay, compose resolver, command/action resolver, capability snapshot, and tool descriptor runtime seams still require upstream route/source work plus current-RID custom sidecar artifact proof before fallback deletion is safe.
- Incomplete: provider-backed automatic compaction and real compaction/snapshot proof remain credentials/artifact dependent.
- Incomplete: published multi-RID custom sidecar release, checksum/integrity policy, full release publication, automated accessibility/assistive-technology proof, host-provided `Session` compatibility suite, and deeper host API minimization remain future work.

## Phase 6 Review Results
- Controls diff review: no blocking findings; residual risk is static review plus exercised `Risk=TranscriptRendering` and Release pack/build validation.
- Docs truth review: initially found stale README status, cold-start accessibility wording, and current-state validation wording; coordinator corrected them and the focused recheck found no remaining blockers.
- Release readiness review: no blocking findings; residual risk remains Windows-only fast CI and no published release artifact.
- Artifact posture review: no blocking findings; no runtime seam is claimed without custom-sidecar artifact proof and fallbacks remain preserved.
- Sample rename review: no blocking findings; sample-host button name, field, handler, and tests are aligned.
- Completion-gate review: initially found stale accessibility wording and exact CI pack command validation gap; coordinator corrected/validated both and focused recheck found no remaining blockers.

## Local Handoff
- The bounded deknot/readiness slice is committed locally on branch `ai/deknot-closure` in this task worktree.
- This branch has not been pushed or merged to `origin/dev`.
- Remaining blocked/incomplete items above are deliberately out of this bounded commit rather than hidden success claims.
