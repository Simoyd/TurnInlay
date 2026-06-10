# Transcript Activity And Todo Parity Plan

## Scope

Plan a transcript-only parity pass for active tool/task/subagent activity and todo output.

Hard exclusions:
- Do not change the prompt editor/composer layout, visibility, sizing, Send/Stop behavior, or active-run follow-up UX.
- Do not change the session menu, top pop-down todo list, or host shell chrome.
- Do not add editable todo controls.

## Current Findings

- OpenCode CLI/TUI renders todo output as an expanded transcript block headed `# Todos` with every item visible.
- OpenCodeAvalonia currently has todo/task progress data through `OpenCodeTodoItem`, `IOpenCodeTaskProgressSession`, and runtime `todo.updated` handling.
- OpenCodeAvalonia currently emphasizes todo/task progress outside the transcript; this plan only concerns transcript rendering.
- Existing activity wording already includes phase-safe labels such as `Thinking`, `Using tools`, `Responding`, `Working`, and `Compacting context`.

## Target Transcript Behavior

When a run is active, transcript rows should make work visible without relying on prompt-editor changes.

Example active work row:

```text
⠙ Using tools… bash: git status --short
```

Example subagent/task row:

```text
⠙ Task running… Explore repo
```

Example todo block:

```text
# Todos
[✓] Inspect current transcript activity behavior
[•] Render expanded todo output in transcript
[ ] Add transcript tests for read-only todo states
```

Todo blocks should stay expanded in the transcript while work continues. Compact activity rows may summarize current work, but must not replace or hide the expanded todo block.

## Implementation Direction

1. Add transcript projection/view items for read-only todo output.
2. Prefer upstream parity text semantics: `# Todos`, `[✓]` completed, `[•]` active/in-progress, `[ ]` pending.
3. Use existing runtime/control facts where possible: transcript tool parts, `TodoItems`, active tool parts, and child task lifecycle/session-bound task projection.
4. Render active tool/task/subagent activity as transcript-local activity rows/cards, not prompt-editor UI.
5. Keep session-menu/top-dropdown todo work out of this lane.

## Max-Confidence Review Questions

- What exact upstream event/tool shape should be treated as authoritative for transcript todo blocks: `todowrite` tool parts, live `TodoItems`, or both with deterministic de-duplication?
- Where should transcript todo blocks be anchored when updates arrive without a new visible tool part?
- Should completed todo blocks remain in-place, append updated blocks, or update the latest block in-place?
- What is the least noisy transcript activity row cadence for active tools/subagents?
- How should unknown todo statuses render while staying read-only and non-editable?

## Test Plan

- Controls transcript test: todo block appears in transcript without opening session menu.
- Controls transcript test: completed, active, pending, cancelled/failed/unknown statuses render read-only.
- Controls transcript test: todo block remains expanded while active work rows update.
- Controls transcript test: no `CheckBox`, edit button, reorder affordance, or completion action appears in the transcript todo block.
- Controls transcript/activity test: active tool/subagent rows render in transcript and do not affect prompt editor controls.

## Done Ledger

- [x] Captured user constraint: transcript-only lane; do not touch prompt editor.
- [x] Captured user constraint: do not route this lane through session menu/top pop-down todo work.
- [x] Captured parity target: expanded transcript `# Todos` block.
- [ ] Max-confidence review lanes completed.
- [ ] Implementation plan refined after max-confidence synthesis.
- [ ] Transcript rendering implemented.
- [ ] Targeted controls tests added/updated.
- [ ] Validation completed and recorded.

## Manual Blocker And Bypass Ledger

- No manual blocker is known for this planning artifact.
- Future implementation must record any manual UI validation requirement before claiming visual parity.
