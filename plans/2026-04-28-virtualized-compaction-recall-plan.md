# Virtualized Compaction Recall Plan

Date: 2026-04-28

Status: ready for implementation.

Branch: `ai/compaction-virtualized-recall`

Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-compaction-virtualized-recall`

## Implementation Goal

Make compaction expansion dense, local-topology-preserving, and performant:

- `Compacted - <summary preview>` is the primary archive disclosure.
- Local projected compacted detail is required and primary.
- Backend `compacted_range` recall is fallback only when no safe local archived messages exist for that row.
- `Show compacted range` disappears from normal UI.
- Only one `Compacted` row may be expanded at a time.
- Expanded compacted internals always start collapsed.
- Reasoning trace uses the same dense disclosure grammar as tool rows.

## Non-Negotiable Decisions

- Do not remove the local compacted-detail projection. `/turns` cannot be relied on to expose older compactions as separate top-level facts, so local nested detail is required to preserve older compaction topology.
- Do not call backend recall when safe local archived detail exists.
- Do not synthesize older top-level `Compacted` rows from recall data.
- Do not append recalled messages to the transcript. Fallback recall hydrates only the expanded row.
- Do not persist `Compacted` internals or `Compaction` event expansion through snapshot/import.
- Do not add runtime-side special handling for prompt replay. Prompt display is control projection over normalized facts.
- Do not implement full Avalonia item virtualization in this work unit; `virtualized` means lazy hydration/realization of compacted archive contents.

## Current Source Facts

- Current control embeds local archive detail in `OpenCodeCompactionSummaryMessagePart.Messages` and recursively renders it. Keep that source of truth conceptually, but lazy-realize it only for the active expanded `Compacted` row.
- Current `OpenCodeControl.RecallCompactedRangeAsync(...)` appends recalled messages. Replace that behavior for normal UI with row-local fallback hydration.
- Upstream `GET /session/{sessionID}/compacted_range` returns `{ reference, messages, complete, notice }` and does not mutate session state.
- Upstream `/turns` exposes one `compaction` object per turn. Repeated compaction can prefer the latest boundary, so older compaction topology must not depend on top-level `/turns` rows.
- Upstream compaction creates replay prompts only when a replay source exists. Normal compaction creates synthetic `compaction_continue`, so the control may need a display-only `Original prompt` row for orientation.

## Target Presentation

First automatic compaction:

```text
Compacted - <summary preview>
Compaction
Original prompt  (display-only, only if OpenCode did not replay it)
Working
<final assistant output>
```

Repeated compaction:

```text
Compacted - <summary preview>
Compaction
Original prompt  (display-only, only if OpenCode did not replay it)
Working
<final assistant output>
```

Older compaction topology appears inside expanded local compacted detail when present. Do not invent a top-level chain like `Compacted`, `Compacted`, `Compaction` unless safe route/projection facts already produce it.

## Row Semantics

- `Compacted`: owns archived pre-compaction context. Expands from local projected detail first; fallback recall only when no safe local archived messages exist.
- `Compaction`: owns the compaction marker/user message plus assistant summary response. It is one collapsed event row that expands to intact original messages.
- `Original prompt`: display-only user-style bubble with clear `Original prompt` label, copy allowed, no retry/resubmit/history semantics.
- `Working`: owns post-compaction non-final operational messages.
- Final output: remains a normal visible assistant message.
- Empty successful fallback recall: show `No earlier messages were archived for this compaction.` or equivalent concise empty state.

## Implementation Phases

| Phase | Scope | Done when | Tests |
| --- | --- | --- | --- |
| 1 | Reasoning trace density | Reasoning trace is a one-line disclosure, expands to muted assistant-output-style text bubble, and has normal copy affordance | Focused controls test/snapshot assertion |
| 2 | Compaction model cleanup | View-model distinguishes local detail, fallback recall state, loading/error/empty, and stable row keys | Focused view-model/control tests |
| 3 | Remove explicit recall buttons | No normal compaction UI contains `Show compacted range` | Existing assertions updated; negative UI assertion |
| 4 | Local-first expansion | Safe local detail expands without backend recall; only active row realizes nested detail | Controls tests prove no recall call and single active realization |
| 5 | Fallback recall | No-local-detail row calls `compacted_range`; result hydrates row-local detail only; no transcript append | Fake session/fake server tests |
| 6 | Single-open/reset behavior | Opening row B closes row A, discards loaded fallback data, and resets nested expansion state | Async/race and snapshot tests |
| 7 | Compaction event row | Compaction marker and assistant summary render as intact messages inside collapsed `Compaction` row | Controls tests |
| 8 | Original prompt projection | Display-only `Original prompt` user-style bubble appears only when facts identify a hidden prompt and no replay prompt is present | Controls tests |
| 9 | Docs | `docs/reference/control-contract.md` and current-state docs match implemented behavior | Docs review |

## Key File Areas

- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`: compaction projection, local detail realization, expansion state, fallback recall row state.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`: remove recall buttons, add row states, reason trace disclosure styling.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`: replace append-based recall UI path with row-local fallback recall actions.
- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`: only if row-state/contracts require a small normalized addition.
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`: primary proof surface.
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`: fallback recall route shape if existing coverage is insufficient.

## Validation Plan

- Run focused controls tests covering reasoning trace, local-first compaction expansion, fallback recall, single-open behavior, stale recall result handling, snapshot reset, compaction event row, and `Original prompt` projection.
- Run focused runtime tests for `compacted_range` complete/incomplete/notice behavior if touched or insufficient.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` unless a narrower validation scope is explicitly accepted.
- After implementation, ask a manual QA acceptance checkpoint for real provider auto-compaction recall, repeated compaction visual behavior, restore/resume recall, and overall visual acceptance.

## Acceptance Checklist

- No `Show compacted range` button remains in normal compaction UI.
- Expanding a row with local archived detail does not call backend recall.
- Expanding a row with no local archived messages attempts backend recall.
- Recalled fallback messages render inside the expanded row and are not appended to transcript.
- Failed fallback recall shows inline retry/error.
- Late fallback recall results are ignored after close/switch.
- Only one `Compacted` row is expanded at a time.
- Nested compacted details start collapsed on every open.
- `Compaction` event row starts collapsed and is not snapshot-persisted.
- `Original prompt` row is user-style, labeled, copyable, and display-only.
- Reasoning trace matches dense tool disclosure style with muted output-style expanded text and copy.
- Docs match implementation.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
