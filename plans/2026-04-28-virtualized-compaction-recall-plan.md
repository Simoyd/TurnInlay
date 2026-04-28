# Virtualized Compaction Recall Plan

Date: 2026-04-28

Status: ready for implementation.

Branch: `ai/compaction-virtualized-recall`

Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-compaction-virtualized-recall`

## Locked Direction

- Remove the separate user-facing `Show compacted range` affordance from normal transcript flow.
- Treat `Compacted - <summary preview>` as the primary disclosure surface for archived compacted context.
- Remove the eager local compacted-detail cache/projection. Collapsed `Compacted` rows must not pre-store full archived message lists.
- Expanded `Compacted` archive detail comes from runtime `compacted_range` recall, loaded on demand into the row.
- If runtime recall is unavailable, incomplete, or insufficient, fail closed with inline unavailable/error UI instead of reconstructing archived history from local visible transcript shape.
- `Virtualized` means lazy hydration and release of compacted archive contents inside the existing transcript renderer, not full Avalonia item virtualization.
- Only one `Compacted` region may be expanded at a time. Opening a different one closes the previous one and discards its loaded messages immediately.
- Everything inside an expanded `Compacted` region starts collapsed every time, including nested `Working`, reasoning, and completed tool/details rows.
- Manual provider QA is not blocking the main implementation pass. Agents can inspect source, implement fake-server/control tests, and wire the UI without user interaction. User QA comes after wiring as a scoped manual QA acceptance checkpoint.
- The control-only original prompt row label is `Original prompt`.
- A successful runtime recall with zero archived messages shows an empty state such as `No earlier messages were archived for this compaction.`
- For repeated compactions, show every safe top-level `Compacted` row exposed by route facts. If older archives are only discoverable inside recall, keep them nested there instead of inventing top-level rows.

## Target Transcript Shape

First automatic compaction:

```text
Compacted - <summary preview>
Compaction
<display-only original prompt if OpenCode did not replay it>
Working
<final assistant output>
```

Repeated compaction:

```text
Compacted - <older summary preview>
Compacted - <newer summary preview>
Compaction
<display-only original prompt if OpenCode did not replay it>
Working
<final assistant output>
```

## Boundary Ownership

- `Compacted` owns archived/virtualized pre-compaction context and loads detail from runtime recall on expansion.
- `Compaction` owns the runtime compaction event: the compaction marker/user message plus assistant summary response, rendered as intact original messages inside one collapsed event row.
- The original prompt should appear after `Compaction` when it would otherwise be hidden and OpenCode did not already replay it. If projected by the control, it is display-only, labeled `Original prompt`, copyable, and has no retry/resubmit/history semantics.
- `Working` owns post-compaction non-final operational messages.
- Final assistant output stays a normal visible assistant message.

## Source Analysis Captured

- Current OpenCodeAvalonia control eagerly embeds local archive detail in `OpenCodeCompactionSummaryMessagePart.Messages` and renders it recursively. This is the deletion target.
- Current `OpenCodeControl.RecallCompactedRangeAsync(...)` appends recalled messages to the transcript. This should be replaced by row-local hydration.
- Upstream fork source exposes `GET /session/{sessionID}/compacted_range`, which returns `{ reference, messages, complete, notice }` without mutating session state.
- The recall route returns messages before the compaction marker or before `tail_start_id` when present, so runtime recall is the right source for archived context.
- Upstream `/turns` returns compaction facts needed for collapsed rows and projection: summary preview/full summary, compaction/summary ids, pre/post ids, synthetic/replay prompt ids, and recall marker/tail ids.
- Upstream compaction creates a replay prompt only when replay source exists, mainly overflow/replay cases. Otherwise it creates a synthetic `compaction_continue` prompt. Therefore normal compaction may need a control-only display prompt after `Compaction` for user orientation.

## Implementation Checklist

| Status | Item | Done when | Validation |
| --- | --- | --- | --- |
| pending | Remove explicit recall button UX | No visible `Show compacted range` button remains in normal compaction UI | Focused controls tests |
| pending | Replace append recall with row-local hydration | Recalled messages render inside the expanded `Compacted` row and are not appended as transcript messages | Controls + runtime fake-server tests |
| pending | Delete eager local archive detail | `Compacted` rows keep metadata/recall coordinates only; no full archive message list is embedded in collapsed row state/cache | Controls tests and render-cache assertions |
| pending | Enforce single-open `Compacted` archive | Opening row B closes row A and discards A's loaded messages/state | Controls async tests |
| pending | Add loading/error/retry and stale-result protection | Loading is row-scoped; failed recall shows inline retry; late results after close/switch are ignored | Controls async/race tests |
| pending | Project `Compaction` event row | Compaction marker/user message and assistant summary response render as whole original messages inside one collapsed row | Controls tests |
| pending | Add original prompt display projection | Existing replay prompt is used when present; otherwise a display-only `Original prompt` row appears only when facts identify the prompt safely | Controls tests based on source facts |
| pending | Reset compacted internals and compaction event state | `Compacted` internals reset every open; `Compaction` event always starts collapsed and is not snapshot-persisted | Snapshot/control tests |
| pending | Restyle reasoning trace | Reasoning trace becomes a dense one-line disclosure, expands to a muted assistant-output-style text bubble, and has a normal copy affordance under it | Controls tests/snapshot assertions |
| pending | Update docs | Contract/current docs describe runtime-recall-backed archive detail, fail-closed behavior, compaction event row, display-only prompt, and reasoning-trace styling | Docs review |
| pending | Ask manual QA checkpoint after wiring | User is asked to accept live-provider proof for covered scenarios only | Manual QA checkpoint recorded if accepted |

## Validation Plan

- Inspect source/route facts before deleting local archive detail if implementation finds a missing required field.
- Run focused `OpenCodeAvalonia.Controls.Tests` for compaction projection, row-local recall, single-open behavior, stale async recall, failure/retry, snapshot reset, original prompt display, and reasoning trace disclosure/copy.
- Run focused `OpenCodeAvalonia.Runtime.Tests` fake-server coverage for `compacted_range` complete/incomplete/notice behavior if existing tests do not cover the new row-local path sufficiently.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` unless a narrower validation scope is explicitly accepted.
- After implementation, ask a manual QA acceptance checkpoint for real provider auto-compaction recall, repeated compaction if available in the new UI, restore/resume recall, and visual acceptance.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Question Resolution

- Display-only original prompt label: `Original prompt`.
- Empty successful archive recall: show a concise empty state, not an error.
- Repeated compactions: render safe top-level `Compacted` rows from route facts; keep older archives nested inside recall when the route does not expose a safe top-level chain.
