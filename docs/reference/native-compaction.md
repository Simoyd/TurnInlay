# Native Compaction Controls

These are native OpenCode engine options in the selected custom sidecar, not Avalonia runtime properties. They are not yet options in stock OpenCode 2.2.5 or its published editor schema. Merge them into the applicable `opencode.json(c)` without replacing unrelated settings; this task does not edit or propagate real configuration.

```jsonc
{
  "compaction": {
    "auto": true,
    "auto_continue": false,
    "keep": false
  }
}
```

| Setting | Default | Meaning |
| --- | --- | --- |
| `auto_continue` | `true` | `false` pauses after successful automatic, overflow-recovery or manual compaction. |
| `keep` | `{ "tokens": 15000 }` | `false` keeps only the readable summary as the old conversation context. |
| `keep.tokens` | `15000` | Existing approximate tail budget. Zero still retains the latest exchange; it is not summary-only mode. |

The options are independent. Existing configurations retain their behavior. Normal OpenCode config precedence and reload apply; changing a setting does not retroactively erase a checkpoint or release an existing pause.

## Pause And Resume

A fresh explicit user input admitted after compaction starts releases the pause, including input submitted while the summary is being written. The runner promotes input before its next model request. Older queued input, an exact retry of an existing input ID, visible-only context, scheduled automation, synthetic notifications, idle plugins and forced resume do not release it. The pause survives process restart.

Background work is not cancelled. Its results remain pending in the existing durable inbox. Once fresh user input resumes execution, ordinary natural-idle/background wakeups work again until the next successful compaction. Failed or cancelled compaction does not install a new pause.

Compacted subagents return `state="compacted"` and an explicit unfinished notice with the actual checkpoint, not an error or stale assistant answer. The checkpoint includes retained recent text when enabled; with `keep:false`, it contains just the summary apart from the status wrapper. This applies to foreground, background and command-launched children. An explicit parent follow-up can resume a child.

## Summary-Only Boundary

The summary replaces old model-visible conversation, not stored transcript history, current instructions or tool definitions. Inputs/results not included in the compaction snapshot remain in the inbox and are not discarded or duplicated.

`keep:false` bypasses speculative `experimental.background_compaction`, including already-held summaries. It summarizes the current conversation when compaction happens rather than preserving an unsummarized intervening tail.

Either opt-in requires readable text-summary compaction. If a selected provider/model explicitly uses opaque native compaction, the operation fails with an actionable configuration error. Set that policy to `{"type":"summary"}`; no provider is silently changed and no extra model call translates an opaque checkpoint.

## Integration And Proof

Runtime recognizes a compacted child as a successfully ended invocation, without treating it as a completed assignment or an error. It does not synthesize a final task activity summary. No Avalonia compaction setting, new UI control or background-approval routing fix is introduced.

[Current state](../architecture/current-state.md) records exact source/artifact validation. [The decision](../decisions/2026-11-03-native-compaction-controls.md) owns adopted behavior and proof limits. Windows, real-provider quality and deployment require separate operator validation.
