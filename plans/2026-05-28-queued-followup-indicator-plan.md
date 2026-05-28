# Queued Follow-Up Indicator Plan

Date: 2026-05-28

## Scope

Implement a small transcript adornment that labels an active-run follow-up user message as `Queued` while normalized transcript facts indicate it is waiting behind an unfinished assistant message. This is CLI-style visible state, not transcript content, not a local queue, and not exact provider-consumption tracing.

## Route

- Keep the model as control projection metadata on `OpenCodeMessageViewItem`, not a new message part, not a queue collection, and not public sidecar internals.
- Derive queued status from normalized message order: a real user prompt after the latest unfinished assistant in the active run is queued until that assistant completes or a later assistant message starts after the user message.
- Treat assistant completion as a narrow normalized fact: accepted terminal finish reasons remain completion evidence, and parsed upstream `info.time.completed` should be preserved if present so finish-less completed assistant messages can clear the adornment without guessing.
- For host-provided sessions, only the normalized message facts they expose are used; no provider request inclusion or consumption timing is inferred.
- Render `Queued` as a compact accessible pill above the user bubble, aligned with the user message lane so it scrolls with the message.

## No-Provider-Consumption Caveat

The indicator means "queued behind visible active-run transcript state" only. It does not prove the selected provider has consumed the follow-up, and it does not expose or depend on provider request internals. The label is removed when normalized local transcript facts show the prior unfinished assistant completed or later assistant activity has started after the follow-up.

## Validation Plan

- Focused control projection/rendering tests for label appears, disappears on assistant completion, disappears on later assistant start, and ordinary ready-state prompt has no label.
- Focused runtime parser test for `info.time.completed` preservation if a metadata property is added.
- `dotnet build OpenCodeAvalonia.sln` because public metadata/signatures and AXAML change.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- Docs hygiene: `git diff --check`, conflict-marker scan, and targeted queued/provider-consumption wording scan.
- Product live sidecar proof is not planned because the runtime route/sidecar contract is not changing; if implementation materially changes runtime route behavior, reroute to sidecar proof.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create WSL task worktree | Complete | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-queued-followup-indicator` on `ai/queued-followup-indicator` from `origin/dev` at `371047f`. |
| Inspect current instructions and projection/control/runtime areas | Complete | Read `AGENTS.md`, validation/docs playbooks, transcript/control references, current state, plans index, RC plan, and touched source/test areas. |
| Record implementation route and caveat | Complete | This plan. |
| Implement queued adornment | Complete | Added `CompletedAt` metadata parsing, transcript-derived queued id projection, `OpenCodeMessageViewItem.IsQueued`, and a compact accessible `Queued` pill above user text bubbles. |
| Apply reviewed tool-call completion fix | Complete | Queued completion detection now reuses accepted terminal finish semantics and excludes `tool-calls`, `tool-call`, and `unknown` unless `CompletedAt` is present. Added a focused WaitingForTool/tool-calls regression test. |
| Update durable docs | Complete | Updated `docs/reference/transcript-projection.md`, `docs/reference/control-contract.md`, `docs/architecture/current-state.md`, and `plans/README.md` with queued-adornment and no-provider-consumption caveats. |
| Validate | Complete | Results recorded below. |
| Commit local handoff | Complete | Local task-branch commits after validation, including the reviewed tool-call completion fix. |
| Repair branch onto current `origin/dev` | Complete | Fetched origin and rebased the queued-indicator commits from the older `371047f` baseline onto `origin/dev` at `8cfbc520de778113e990117a53425c6dd32c77d4`; rebase completed without Git conflicts. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Exact provider-consumption proof | Avoid overstating queued label semantics | Provider/request internals or upstream signal proving the provider consumed a follow-up | The current normalized route does not expose exact provider-request inclusion timing, and scope rejects fake provider-consumption signals/public internals | No bypass; document the indicator as transcript-derived CLI-style queued state only | User accepted the safe RC interpretation in task context | Clear for this slice | Implement adornment without consumption claims |
| Manual UI validation | Visual acceptance beyond automated headless/build proof | Human/operator UI smoke if desired | Agents must not launch GUI/app smoke without explicit authorization | Automated headless/control tests only; report manual UI as not run | No GUI launch authorized | Clear for this slice | Do not launch GUI; report not run |

## Validation Results

- Initial parallel focused test attempt: failed with project-output file locks on `OpenCodeAvalonia.Core.deps.json`/`.pdb`; reran sequentially.
- Focused tests: `dotnet test tests/OpenCodeAvalonia.Core.Tests/OpenCodeAvalonia.Core.Tests.csproj --filter "FullyQualifiedName~MessageMetadataCarriesAssistantCompletionFact"` passed 1/1; `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~RuntimePreservesAssistantCompletedTimeInMessageMetadata"` passed 1/1; `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~QueuedAdornment|FullyQualifiedName~ReadyStatePrompt"` passed 4/4.
- Focused rerun after using raw source messages for queued derivation: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~QueuedAdornment|FullyQualifiedName~ReadyStatePrompt|FullyQualifiedName~TranscriptKeepsPriorWorkingProjectionWhenRuntimeRetainsBoundaryForPendingPrompt"` passed 5/5.
- Build: `dotnet build OpenCodeAvalonia.sln` failed twice with transient Avalonia/sample-host PDB file-lock races after projects otherwise compiled; `dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 warnings and 0 errors.
- Fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed with LspBroker 13/13, Core 16/16, Runtime 370/370, Controls 247/247, ZellijSampleHost 132/132, and DebugHost 25/25.
- Risk groups: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"` passed Controls 9/9; `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` passed Controls 15/15; final combined rerun `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering|Risk=TranscriptScroll"` passed Controls 24/24.
- Docs hygiene: `git diff --check` passed; conflict-marker scan `rg "^(<<<<<<<|=======|>>>>>>>)" AGENTS.md README.md docs plans src tests samples -g "*.md" -g "*.cs" -g "*.axaml"` returned no matches; targeted queued/provider-consumption wording scans found only intentional current/historical matches.
- Live sidecar proof: not applicable for this slice because no runtime route, sidecar support, or provider-consumption semantics changed; the runtime parser only preserves an already-present message completion timestamp.
- Review-fix focused controls tests: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptShowsQueuedAdornmentForFollowUpBehindToolCallAssistant|FullyQualifiedName~TranscriptRemovesQueuedAdornmentWhenPriorAssistantCompletes"` passed 2/2.
- Review-fix fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed with LspBroker 13/13, Core 16/16, Runtime 370/370, Controls 248/248, ZellijSampleHost 132/132, and DebugHost 25/25.
- Review-fix hygiene: `git diff --check` passed; conflict-marker scans over `*.cs`, `*.md`, and `*.axaml` returned no matches.
- Branch repair: `git fetch origin`; `git rebase origin/dev` rebased cleanly onto `8cfbc520de778113e990117a53425c6dd32c77d4` with no conflict files.
- Post-rebase focused tests: `dotnet test tests/OpenCodeAvalonia.Core.Tests/OpenCodeAvalonia.Core.Tests.csproj --filter "FullyQualifiedName~MessageMetadataCarriesAssistantCompletionFact"` passed 1/1; `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~RuntimePreservesAssistantCompletedTimeInMessageMetadata"` passed 1/1; `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~QueuedAdornment|FullyQualifiedName~ReadyStatePrompt|FullyQualifiedName~TranscriptKeepsPriorWorkingProjectionWhenRuntimeRetainsBoundaryForPendingPrompt"` passed 6/6.
- Post-rebase build: `dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 warnings and 0 errors.
- Post-rebase fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed with LspBroker 13/13, Core 16/16, Runtime 375/375, Controls 248/248, ZellijSampleHost 132/132, and DebugHost 25/25.
- Post-rebase docs hygiene: `git diff --check` passed; `git grep -n -E '^(<<<<<<< |<<<<<<<$|=======$|>>>>>>> |>>>>>>>$)' -- '*.cs' '*.md' '*.axaml' '*.csproj' '*.sln'` returned no matches; queued/provider-consumption wording scan in `docs/` found only intentional caveats.
