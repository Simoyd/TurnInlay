# Virtualized Compaction Recall Plan

Date: 2026-04-28

Status: ready for implementation.

Branch: `ai/compaction-virtualized-recall`

Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-compaction-virtualized-recall`

## Locked Direction

- Remove the separate user-facing `Show compacted range` affordance from normal transcript flow.
- Treat `Compacted - <summary preview>` as the primary disclosure surface for archived compacted context.
- Keep the local compacted-detail projection as a required part of the compaction feature. It is the primary expanded-detail source because `/turns` cannot be relied on to expose older compactions as separate top-level route facts.
- Runtime `compacted_range` recall is a secondary fallback for cases where the required local compacted detail is absent or insufficient, such as restored/imported or partially available sessions.
- If neither local detail nor runtime recall can provide archive messages, fail closed with clear inline unavailable/error UI.
- When safe local detail exists, expansion must skip backend recall entirely.
- Backend recall fallback is triggered only when there are no safe local archived messages for that row.
- `Virtualized` means lazy hydration and release of compacted archive contents inside the existing transcript renderer, not full Avalonia item virtualization.
- Only one `Compacted` region may be expanded at a time. Opening a different one closes the previous one and discards its loaded messages immediately.
- Everything inside an expanded `Compacted` region starts collapsed every time, including nested `Working`, reasoning, and completed tool/details rows.
- Manual provider QA is not blocking the main implementation pass. Agents can inspect source, implement fake-server/control tests, and wire the UI without user interaction. User QA comes after wiring as a scoped manual QA acceptance checkpoint.
- The control-only original prompt row label is `Original prompt`.
- A successful runtime recall with zero archived messages shows an empty state such as `No earlier messages were archived for this compaction.`
- For repeated compactions, preserve older compaction topology through local nested detail. Do not depend on `/turns` to expose older compactions as separate top-level rows, and do not invent top-level rows from recall.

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

- `Compacted` owns archived/virtualized pre-compaction context and expands from required local projected detail first, then runtime recall fallback.
- `Compaction` owns the runtime compaction event: the compaction marker/user message plus assistant summary response, rendered as intact original messages inside one collapsed event row.
- The original prompt should appear after `Compaction` when it would otherwise be hidden and OpenCode did not already replay it. If projected by the control, it renders like a user prompt bubble with a clear `Original prompt` label, is copyable, and has no retry/resubmit/history semantics.
- `Working` owns post-compaction non-final operational messages.
- Final assistant output stays a normal visible assistant message.

## Source Analysis Captured

- Current OpenCodeAvalonia control eagerly embeds local archive detail in `OpenCodeCompactionSummaryMessagePart.Messages` and renders it recursively. This should be retained conceptually as the primary archive-detail source, but tightened so only one expanded `Compacted` row is hydrated/realized at a time.
- Current `OpenCodeControl.RecallCompactedRangeAsync(...)` appends recalled messages to the transcript. This should be replaced by row-local fallback hydration.
- Upstream fork source exposes `GET /session/{sessionID}/compacted_range`, which returns `{ reference, messages, complete, notice }` without mutating session state.
- The recall route returns messages before the compaction marker or before `tail_start_id` when present, so runtime recall is a valid fallback source for archived context.
- Upstream `/turns` returns compaction facts needed for collapsed rows and projection: summary preview/full summary, compaction/summary ids, pre/post ids, synthetic/replay prompt ids, and recall marker/tail ids.
- Upstream compaction creates a replay prompt only when replay source exists, mainly overflow/replay cases. Otherwise it creates a synthetic `compaction_continue` prompt. Therefore normal compaction may need a control-only display prompt after `Compaction` for user orientation.
- Repeated-compaction route analysis shows `/turns` exposes one compaction object per turn and repeated compaction can prefer the latest boundary. Therefore local projected detail is required to preserve nested/older compaction topology that the route does not reliably expose as separate top-level rows.

## Implementation Checklist

| Status | Item | Done when | Validation |
| --- | --- | --- | --- |
| pending | Remove explicit recall button UX | No visible `Show compacted range` button remains in normal compaction UI | Focused controls tests |
| pending | Replace append recall with row-local fallback hydration | Recalled messages render inside the expanded `Compacted` row only when local detail is absent/insufficient, and are not appended as transcript messages | Controls + runtime fake-server tests |
| pending | Keep required local detail but lazy-realize it | Local compacted detail remains the required primary source; safe local detail skips backend recall, and only the active expanded `Compacted` row materializes nested view items/details | Controls tests and render-cache assertions |
| pending | Enforce single-open `Compacted` archive | Opening row B closes row A and discards A's loaded messages/state | Controls async tests |
| pending | Add fallback recall loading/error/retry and stale-result protection | Recall loading is row-scoped only when fallback is needed; failed recall shows inline retry; late results after close/switch are ignored | Controls async/race tests |
| pending | Project `Compaction` event row | Compaction marker/user message and assistant summary response render as whole original messages inside one collapsed row | Controls tests |
| pending | Add original prompt display projection | Existing replay prompt is used when present; otherwise a display-only `Original prompt` user-style bubble appears only when facts identify the prompt safely | Controls tests based on source facts |
| pending | Reset compacted internals and compaction event state | `Compacted` internals reset every open even when local detail exists; `Compaction` event always starts collapsed and is not snapshot-persisted | Snapshot/control tests |
| pending | Restyle reasoning trace | Reasoning trace becomes a dense one-line disclosure, expands to a muted assistant-output-style text bubble, and has a normal copy affordance under it | Controls tests/snapshot assertions |
| pending | Update docs | Contract/current docs describe local-detail-first expansion, recall fallback, fail-closed behavior, compaction event row, display-only prompt, and reasoning-trace styling | Docs review |
| pending | Ask manual QA checkpoint after wiring | User is asked to accept live-provider proof for covered scenarios only | Manual QA checkpoint recorded if accepted |

## Validation Plan

- Run focused `OpenCodeAvalonia.Controls.Tests` for compaction projection, local-detail-first expansion, row-local recall fallback, single-open behavior, stale async recall, failure/retry, snapshot reset, original prompt display, and reasoning trace disclosure/copy.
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
- Repeated compactions: `/turns` cannot be relied on for older top-level compaction rows. Preserve older compaction topology through required local projected detail, then use runtime recall as fallback only when local detail is absent/insufficient.
- Safe local detail skips backend recall entirely.
- Backend recall fallback triggers only when there are no safe local archived messages for the row.
- Display-only `Original prompt` renders like a user prompt bubble with a clear label and no retry/resubmit actions.
