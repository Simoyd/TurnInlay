# Compaction Summary Streaming Plan

Date: 2026-04-29

## Scope
- Restore live streaming inside the expanded `Compaction` row after the archive-first `Compacted` behavior lands.
- Preserve the current `Compacted - <summary preview>` archive behavior: the compacted archive must appear immediately, own pre-collapse rows, and not regress to raw marker rows.
- Add a one-line visible protocol label for empty assistant messages: `Response opened. No visible Content.`
- Use two xhigh read-only investigations before implementation.
- Update focused tests, durable docs, validation notes, and commit the task branch locally.

## Requirement Restatement
- Current good state: compacted archive behavior is correct and should not be undone.
- Current bad state: expanded `Compaction` row no longer streams summary text live; it can sit empty for several seconds and then pop in.
- Desired state: `Compaction` text updates while summary text streams, while `Compacted` still appears first and remains archive-first.

## Investigation Summary
- Runtime investigation found stale `/turns` `CompactionCollapse.FullSummary` can beat the live summary message once an authoritative boundary exists; live deltas should overlay only summary text/preview onto existing compaction collapse facts without replacing the boundary.
- Control investigation found synthetic `CompactionEvent` row fingerprints hash nested message ids but not nested message content, so stable synthetic row ids can reuse stale nested render state until later structural changes.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Create task worktree | Complete | `ai/compaction-summary-streaming` at `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-compaction-summary-streaming` |
| Run xhigh investigations | Complete | Runtime streaming audit `session-id-1184`; control projection audit `session-id-1183` |
| Implement streaming summary overlay | Complete | Runtime overlays live summary-message text/preview onto existing compaction-collapse facts without downgrading route-provided boundary fields |
| Fix synthetic compaction-event refresh | Complete | Synthetic compaction summary/event fingerprints now include nested message fingerprints so stable row ids refresh while nested summary text changes |
| Add empty assistant protocol label | Complete | Empty assistant messages render `Response opened. No visible Content.` as a non-copyable protocol notice block |
| Add regression coverage | Complete | Runtime overlay test, compaction-event nested refresh test, and empty assistant protocol notice test added |
| Update durable docs | Complete | `current-state.md`, `control-contract.md`, and `plans/README.md` updated |
| Validation | Complete | Targeted runtime/control tests passed; `dotnet build "OpenCodeAvalonia.sln"` passed; `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow"` passed with 259 tests |
| Local task-branch commit | Complete on branch commit | This plan update is included in the local task-branch commit; final handoff reports the commit hash |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan
- Run focused runtime tests for compaction summary streaming/overlay behavior.
- Run focused control tests for compaction-event nested refresh and empty assistant protocol labels.
- Run `dotnet build "OpenCodeAvalonia.sln"`.
- Run `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow"`.
