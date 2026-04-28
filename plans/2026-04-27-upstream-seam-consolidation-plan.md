# Upstream Seam Consolidation Plan

Date: 2026-04-27

## Supersession Note
This plan is historical for current runtime/artifact policy. Its official resolver/package wording and official-sidecar matrices are superseded by the custom-sidecar-only policy, the one-step current-RID dev sidecar workflow, the first-RC current-RID scope decision, and the route-first `/turns` implementation record.

Visible-context `/context/history` remains source history, not the supported sample path; the sample path uses visible no-reply message append through the custom sidecar path.

## Status
- Status: implemented and validated; pending parent task-branch commit
- Owner: current implementation agent thread
- Branch: `ai/staged-context-default-sidecar`
- Upstream branch target: `avalonia/staged-context-v1.14.24`
- Upstream commit: `5a259e60eb` (`add avalonia integration seams`), pushed to `https://github.com/Simoyd/opencode.git`

## User Requirement
Implement the OpenCode runtime seams that were researched and planned to reduce OpenCodeAvalonia duplication, push the upstream OpenCode changes to the user's GitHub branch, and remove obsolete fake or overcorrected context-button work from the parent branch.

## Current Rebaseline
- Latest `origin/dev` supersedes the sample/debug provider-only staged-context button path with visible normal conversation/history context injection in `plans/2026-04-27-visible-context-history-remediation-plan.md`.
- The sidecar remains the product runtime authority; the obsolete part is the checked-in Windows x64 staged-context archive as the sample-button completion path.
- Six read-only investigations found that official/fork OpenCode already has many useful routes, but the missing/high-value upstream seams are visible history append, compaction recall, compaction replay metadata, command preview, session-filtered events, and optional tool display descriptors.

## Implementation Scope
| Status | Seam | Upstream change | OpenCodeAvalonia change | Done when |
| --- | --- | --- | --- | --- |
| completed | Visible context-history append | Added `POST /session/:sessionID/context/history`, backed by existing `PromptInput.noReply` behavior | Added `OpenCodeVisibleContext`, `IOpenCodeVisibleContextSession`, `OpenCodeControl.AppendVisibleContextAsync`, runtime route adapter, and sample-host button rewrite | Fake-server/sample tests prove visible append does not call prompt submit or mutate composer |
| completed | Compaction recall range | Added `GET /session/:sessionID/compacted_range` using the compaction marker and `tail_start_id` to return archived/hidden transcript messages | Existing recall adapter shape remains compatible | Upstream server test covers range before retained tail |
| completed | Compaction replay metadata | Marked auto-replayed text prompt parts with stable `compaction_replay`, `compaction_replay_source_message_id`, and `source_message_id` metadata | Existing parser already preserves these keys | Upstream exact replay test verifies deterministic metadata |
| deferred | Command preview | Not added in this pass because the current command execution path does not expose a narrow non-mutating preview boundary without risking duplicated command semantics | Adapter execution delegation remains intact | Future work needs a separate parity-intake plan before adding preview |
| completed | Session-filtered events | Added optional `sessionID` and comma-separated `type` query filtering to `/event` | Current adapter may keep local filtering until consumed | Global stream remains backward-compatible when query params are absent |
| deferred | Tool display descriptors | Not added in this pass because existing tool payloads already carry enough normalized display detail and a new descriptor layer would risk UI-port scope creep | Current tool rendering remains backed by normalized parsed tool parts | Future work needs a narrow descriptor source-of-truth review |
| completed | Obsolete context artifacts | Removed default staged-context archive packaging from parent branch through the `origin/dev` merge result | Docs/tests stop claiming the sample button needs provider-only staging | Branch diff no longer ships the obsolete binary archive |

## Source Vs Artifact Matrix
| Item | Current value |
| --- | --- |
| Upstream source commit and base | `5a259e60eb` on `avalonia/staged-context-v1.14.24`, based on official OpenCode `v1.14.24` plus earlier fork commit `c130b40e08d244b68303c85526c546d5f66916f4` |
| Parent gitlink | Updated in this task worktree to `5a259e60eb`; final parent commit pending |
| Resolver release repository/tag | Historical value: packaged sidecar source `anomalyco/opencode` `v1.14.24`; current built-in policy is custom-sidecar-only |
| Supported packaged artifact route availability | Historical value: official `anomalyco/opencode` `v1.14.24` did not contain `/context/history`, `/context/stage`, or `/compacted_range` |
| Runtime cache key | Historical value: official packaged sidecar cache under `1.14.24/<rid>`; current built-in resolver rejects old official caches |
| Supported visible-context behavior | Visible context no longer depends on fork-only `/context/history`; OpenCodeAvalonia uses official `POST /session/{sessionID}/message` with `PromptInput.noReply = true` in packaged `v1.14.24` |
| Supported behavior on unsupported sidecars | `SupportsStagedContext` and `SupportsCompactionRecall` remain false until a route call succeeds; staged/recall route `404` marks the capability unsupported and throws `NotSupportedException`. Visible context fails closed only if the official no-reply message route is missing or rejected. |
| Route-containing launch paths | Dev-only repo-local source launch with `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=1`, or a future explicit `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`/packaged artifact proven to contain the pushed fork commit |
| Live-sidecar validation | Later remediation proved the final visible-context path against the normal packaged sidecar via `SupportedPackagedRuntimeAppendsVisibleContextHistoryWithoutProviderRequestAndNextPromptIncludesIt`; fork-only staged/recall seams still require dev-source or override artifact validation when used |

## Out Of Scope
- Porting upstream app/TUI UI code into Avalonia.
- Host-side tool override/control mediation.
- Fake diagnostics, fake compaction facts, fake `Working`/`Compacted` rows, or composer draft byte injection.
- Claiming official release sidecar support for fork-only routes without artifact validation.

## Validation Plan
- Upstream source tests for every new seam added.
- `bun test` focused upstream seam tests from `upstream/opencode/packages/opencode`.
- Build a route-containing sidecar if OpenCodeAvalonia product code depends on the new route in the supported path.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- Targeted runtime/control/sample tests for visible-history context injection and compaction recall.
- Live provider-capture/default-sidecar proof when runtime behavior must be proven through the runnable artifact.

## Completion Ledger
| Status | Work item | Verification | Blocker |
| --- | --- | --- | --- |
| completed | Six-agent seam inventory | Agent reports in chat | none |
| completed | Merge latest `origin/dev` and remove obsolete sidecar packaging | merge conflicts resolved; parent diff removes checked-in archive and app-local archive resolver changes | none |
| completed | Implement upstream seams | `bun run typecheck`; targeted upstream server/staged-context/exact compaction replay tests | command preview and tool descriptors explicitly deferred |
| completed | Push upstream branch | `git push origin avalonia/staged-context-v1.14.24` after temporary Windows symlink materialization; hook `bun turbo typecheck` passed | none |
| completed | Update parent gitlink/runtime/sample/docs/tests | targeted .NET visible-context runtime/sample tests plus full build/fast suite pass | none |
| pending | Commit parent branch | git status/log | none |

## Validation Results So Far
- Upstream `bun run typecheck` in `packages/opencode`: passed.
- Upstream `bun test test/server/session-messages.test.ts --timeout 30000`: passed, 6 tests.
- Upstream `bun test test/session/staged-context.test.ts --timeout 30000`: passed, 1 test.
- Upstream `bun test test/session/compaction.test.ts -t "replays the prior user turn" --timeout 30000`: passed, 1 test.
- Upstream full `bun test test/session/compaction.test.ts --timeout 30000`: failed twice on existing timing-sensitive `stops quickly when aborted during retry backoff` assertion (`497ms < 250ms`/timeout); the exact modified replay metadata test passed.
- Parent `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "AppendVisibleContextCreatesSessionAndDoesNotSubmitAssistantPrompt|AppendVisibleContextFailsClosedWhenRuntimeRouteIsMissing"`: passed, 2 tests.
- Parent `dotnet test tests/OpenCodeAvalonia.SampleHost.Tests/OpenCodeAvalonia.SampleHost.Tests.csproj --filter "SampleHostAppendsVisibleContextWithoutSubmittingPromptOrEditingComposer|SampleHostReportsUnsupportedVisibleContextWithoutSubmittingPrompt"`: passed, 2 tests.
- Parent `dotnet build OpenCodeAvalonia.sln`: passed with 0 warnings/errors.
- Parent `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed, 220 tests.
