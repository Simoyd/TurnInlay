# Immediate Streaming Compaction Collapse Plan

Date: 2026-04-29

## Scope
- Enforce the operator-visible requirement that at the start of compaction summary/goal streaming, the transcript already has a collapsed compacted region.
- The compacted region must contain all pre-collapse messages.
- There must be no normal top-level transcript rows before the compacted region while the compaction summary is streaming.
- Avoid rendering a raw `Compacted - context overflow` marker as a substitute for the real collapsed archive.
- Use an xhigh read-only subagent to investigate implementation options before final implementation.
- Update regression coverage, durable docs, validation notes, and commit the task branch locally.

## Requirement Restatement
- Bad streaming state: prior tool/reasoning rows remain visible, then a raw/marker-like `Compacted - context overflow` line appears, then the streaming goal summary appears.
- Required streaming state: the first transcript row is the collapsed `Compacted - <summary preview>` archive row, the archive contains every pre-collapse message, and the open `Compaction` row below shows the streaming summary/goal text.

## Assumptions And Unknowns
- The runtime's explicit compaction marker plus summary-message parent relationship may be the earliest reliable signal before `/turns` exposes complete compaction-collapse facts.
- The implementation must remain bounded and must not introduce host-owned compaction behavior or upstream app-shell logic.
- If route facts are available, they remain preferred; fallback should be limited to explicit compaction marker plus summary metadata, not arbitrary transcript-shape guessing.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Create task worktree | Complete | `ai/immediate-compaction-collapse` at `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-immediate-compaction-collapse` |
| Run xhigh investigation | Complete | Read-only subagent `session-id-1185` identified live boundary clearing as the likely gap and recommended runtime provisional compaction boundaries |
| Implement immediate streaming collapse | Complete | `OpenCodeRuntimeSession` now creates a provisional incomplete compaction boundary from explicit compaction marker plus summary-message parent metadata during live streaming |
| Add regression coverage | Complete | Runtime provisional-boundary test added and covered by the fast suite; existing controls compaction projection coverage reran in the fast suite |
| Update durable docs | Complete | `current-state.md`, `control-contract.md`, and `plans/README.md` updated |
| Validation | Complete | `dotnet build "OpenCodeAvalonia.sln"` passed; `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow"` passed with 256 tests |
| Local task-branch commit | Complete on branch commit | This plan update is included in the local task-branch commit; final handoff reports the commit hash |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan
- Run targeted compaction projection tests including the new immediate streaming-collapse case.
- Run broader compaction controls slice.
- Run `dotnet build "OpenCodeAvalonia.sln"`.
- Run `dotnet test "OpenCodeAvalonia.sln" --filter "Speed!=Slow"`.
