# Compaction Archive Restore Plan

Superseded/narrowed on 2026-05-01 by `plans/2026-05-01-compaction-archive-nested-summary-prompt-plan.md` where this plan describes the real summary message, original prompt, or replay prompt as separate root rows after the archive. Current valid compaction projection nests those summary and replay/fallback prompt details inside the expanded archive row.

## Supersession Note
- `plans/2026-04-30-compaction-replay-summary-projection-plan.md` supersedes this plan for post-archive ordering and prompt-anchor provenance. Current projection keeps the archive row first, always re-adds the real summary assistant row after it when available, prefers real `compaction_replay` prompt content after the archive/summary region, hides `compaction_continue` text without using it as an early fake prompt trigger, and marks complete no-replay original/source fallback as display-only projection diagnostics.

## Scope
- Supersede `plans/2026-04-30-compaction-normal-message-plan.md` for compaction projection shape.
- Restore the expandable `Compacted - <summary preview>` archive row as the first projected compaction surface, with original compacted transcript messages available when expanded.
- Keep the original prompt after the compaction archive row, keep optional post-compaction `Working`, keep final assistant output visible, and preserve live summary streaming behavior without reintroducing the complete-compaction event wrapper unless current tests require it.

## Assumptions And Unknowns
- The useful live-summary route-backed behavior from `f5d3a47` should remain: live summary text can still update summary data, blank live summary rows should not show `Response opened. No visible Content.`, represented raw archive rows should stay hidden, invalid facts should fall back to raw transcript, and recall remains read-only.
- Complete compactions do not need a separate `Compaction` event wrapper because the explicit user requirement is the archive row plus original prompt ordering, not an extra summary/event row.
- In-progress compactions may still project the real summary assistant row after the archive/original-prompt surface so the existing inline `Thinking` indicator and live streamed text remain attached to the runtime summary message.
- No upstream OpenCode source or sidecar artifact change is expected; this is control projection, tests, and docs only.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Dedicated task worktree from `origin/dev` | Complete | `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-compaction-archive-restore` on `ai/compaction-archive-restore` |
| Restore compaction archive projection order | Complete | `AddCompactionProjection(...)` now creates the synthetic compaction summary/archive row before original prompt, post-compaction `Working`, and final output |
| Restore expansion content from original compacted messages | Complete | Compaction tests expand archive rows and assert original archived messages plus nested `Working`/tool details are present |
| Preserve duplicate replay/fallback/live-summary behavior | Complete | Focused compaction tests cover duplicate replay suppression, raw fallback for invalid facts, live summary text/thinking, blank live summary, and final-output visibility |
| Update durable docs away from normal-message truth | Complete | Updated current state, product boundary, control contract, accessibility note, plan index, and supersession note on the normal-message plan |
| Run targeted compaction tests | Complete | Initial run failed one over-specific detail-region count assertion; rerun passed: `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Compaction"` |
| Run fast suite per test-selection playbook | Complete | Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` |
| Run matching slow risk group per test-selection playbook | Complete | Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` |
| Commit local task branch without push | Complete | Local task-branch commit created by `scripts/agent-commit-task.ps1`; final handoff records the current commit hash |

## Validation
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Compaction"` initially failed `TranscriptProjectsCompactionBoundaryWithExpandableArchiveFirst` because the assertion expected one `WorkingTranscriptDetailRegion`; after updating the assertion to expect both archive and post-compaction nested detail regions, the rerun passed: 13 passed, 0 failed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` passed because transcript detail expansion is in the touched risk area.

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
