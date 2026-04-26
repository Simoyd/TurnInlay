# Transcript Message Group Layout Plan

Date: 2026-04-25

## Status
- Status: message-group layout implemented in WP12; runtime-backed work-span collapse remains blocked on deterministic boundary data
- Owner: current OpenCodeAvalonia task thread
- Branch: `ai/transcript-message-groups`
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-transcript-message-groups`
- Deliverable: durable UX and implementation target for a future transcript presentation refactor
- Verification: docs review plus git cleanliness for this planning commit

## WP12 Implementation Addendum
- The control now projects one normalized `OpenCodeMessage` into one transcript group rail with ordered child blocks for text/markdown, reasoning, tools, compaction markers, child-session references, and files.
- Adjacent text/markdown parts coalesce into one child block only while no non-text part intervenes.
- Text and code copy actions are block-local; diagnostics and retry remain message-footer surfaces.
- Tool expansion identity, default expansion rules, snapshot export/import, and message-level scroll anchoring remain message/tool-key based.
- Prompt-to-output work-span collapse was not implemented because current runtime events cannot identify deterministic final-output boundaries without guessing.

## Goal
Keep the normalized OpenCode message boundary intact while changing the visible transcript from one large all-purpose message bubble into one compact message group rail with ordered child bubbles for the meaningful parts inside that message.

The important invariant is:

```text
one OpenCodeMessage = one transcript group rail
```

The desired visual projection is:

```text
message group rail / bracket
  reasoning bubble or expander when present
  assistant text or markdown bubble
  tool bubble or expander
  additional assistant text or markdown bubble when it appears after a tool
  file, compaction, or child-session bubble when present
  message-level metadata and retry at the group footer
```

The rail replaces the current big message bubble as the message-level boundary. It must not group multiple `OpenCodeMessage` instances together.

## Current Behavior Summary
- `OpenCodeMessage` is the normalized transcript root with `Role`, stable `Id`, ordered `Parts`, diagnostics, and available actions.
- The current `OpenCodeControl` item template renders one large card per `OpenCodeMessage` and places reasoning, text, tools, compaction markers, files, diagnostics, thinking, and actions inside that card.
- The control currently applies a local `Tool` display role when an upstream assistant message has only tool parts.
- Scroll follow and off-bottom restore are anchored to top-level message items by message id.
- Tool detail expansion identity is keyed by stable privacy-safe message/tool identity and already defaults pending/running tools open while completed/error tools collapse.

## Decisions

### Message Boundary
- Preserve one top-level transcript item per normalized `OpenCodeMessage`.
- Do not flatten tool/text/reasoning parts into independent top-level transcript rows in the first implementation.
- Do not group multiple messages under one rail.
- Treat the rail as the message boundary and child bubbles as the visible action/content units.

### Part Ordering
- Preserve the upstream normalized part order when projecting child bubbles.
- Do not use a fixed bucket order such as all reasoning, then all text, then all tools if the actual part order differs.
- Adjacent compatible text or markdown parts may be coalesced into one tight text bubble when there is no intervening non-text part.
- A tool, file, compaction marker, child session, or reasoning part between text parts splits the text into separate child bubbles so the visible chronology remains clear.

### Text And Markdown Blocks
- Keep a consistent assistant text or markdown run together as one compact child bubble.
- Continue rendering markdown inside that child bubble using the existing safe text-oriented markdown renderer.
- Do not split every markdown paragraph, list item, or code block into separate transcript-level bubbles.
- Keep code-block copy behavior on the code block itself.

### Tool Blocks
- Render each tool part as its own compact child bubble/expander inside the owning message group.
- Preserve current tool expansion defaults: pending/running tools open by default, completed/error tools collapsed by default.
- Preserve existing tool expansion persistence keys and snapshot behavior.
- Tool copy should be block-local, not message-global. The first implementation should expose obvious block copy targets such as tool input, tool output, error text, or a clearly defined whole-tool visible-detail copy if the UI can label it precisely.

### Copy Actions
- Do not keep a broad message-level copy action in the first group-rail implementation.
- Copy actions should live on the child block where the copied content is unambiguous.
- Text/markdown blocks can expose copy for that text run.
- Code blocks continue to expose code-copy.
- Tool blocks can expose copy for specific visible fields or the visible tool detail payload.
- Avoid a group-level copy that produces a jumble of text, reasoning, tool input, tool output, diagnostics, and file metadata.

### Retry Action
- Keep retry as a message-level action at the group footer when the message exposes retry availability.
- In the current public control contract, `RetryLastTurnAsync` retries the last turn; the per-message button currently raises a message action event and then calls that last-turn retry path.
- Do not move retry to the originating user prompt unless a future runtime/session contract can reliably link and retry from that prompt or from a specific mid-transcript boundary.
- If a future contract supports true retry-from-message or retry-from-turn, the footer action should be relabeled and wired to that specific target rather than silently using last-turn semantics.

### Role Labels
- Avoid inventing a group-level `Tool` role label for tool-only assistant messages in the new layout.
- The group rail may show the actual normalized message role in a subdued way when useful, but the functional labels should primarily live at the child-bubble level.
- Tool child bubbles should label themselves as tools with tool name and status.
- Assistant text child bubbles can be visually understood as assistant output inside the assistant group and should not need a heavy repeated label.
- If the rail role label creates confusion for tool-only messages, prefer making the rail label minimal or optional rather than replacing the actual role with a fabricated role.

### Metadata And Message-Level Details
- Keep diagnostics, token totals, cost, finish reason, timestamp, and any other message-level metadata attached to the rail/root, not inside the last child bubble.
- Render metadata as a compact line item or chip at the bottom of the group rail.
- Keep message-level retry near that footer metadata.

### Thinking Indicator
- Keep the thinking/activity indicator presentation-owned and derived from session state.
- Place it where it reads as active work without implying a separate server message.
- Preferred placement is inside or adjacent to the latest active child bubble when that active block is obvious; otherwise place it near the bottom of the current message group above the footer metadata/actions.

### Scroll Stability
- Initial implementation should keep top-level transcript anchoring per message id.
- Do not introduce block-level anchoring in the first pass unless the actual layout proves message-level anchoring insufficient.
- Because top-level items remain one-to-one with messages, the existing bottom-lock and off-bottom anchor strategy should be adaptable without a wholesale scroll-system rewrite.
- Tall message groups may still produce coarse restoration when the operator is reading a deep child bubble. That is an accepted first-pass tradeoff unless testing shows unacceptable jumps.

### Visual Density
- Child bubbles should be compact, refined, and vertically efficient.
- The rail should communicate grouping without turning the whole message into a large card.
- Tool and reasoning expanders should remain tight by default, with rich detail available on demand.
- Completed tool history should stay compact by collapsing after completion unless the operator explicitly expanded it.

## Implementation Shape
The likely control-layer projection is:

```text
OpenCodeMessageGroupViewItem
  Id
  Role
  Timestamp
  Blocks
  DiagnosticItems
  MessageActions

TranscriptBlockViewItem
  Key
  MessageId
  Kind
  DisplayRoleOrHeader
  Text/Markdown/Tool/File/Compaction/ChildSession payload
```

This should remain a presentation model in `OpenCodeAvalonia.Controls`. The core `OpenCodeMessage` contract should not be renamed or split merely to support this layout.

## Test Impact Expectations
Expected test updates are mostly presentation tests:
- tests that inspect `OpenCodeMessageViewItem.HasText`, `HasToolSegments`, or `HasDiagnostics` should shift toward group plus child-block assertions
- reasoning-before-output tests should assert ordered child blocks rather than fixed template section positions
- tool-only presentation tests should assert a tool child block inside one message group instead of a fabricated top-level `Tool` role
- tool expander default/persistence tests should continue to pass semantically if expansion keys are preserved
- scroll tests should remain message-count and message-anchor oriented in the first pass
- context-size and diagnostic tests should continue to treat diagnostics as message-level data

Runtime and core contract tests should not need broad changes if this remains a controls presentation refactor.

## Open Follow-Up Questions
- Whether the rail should show a subdued actual role label, only timestamp/metadata, or no role label when child bubbles already communicate type clearly.
- Whether tool block copy should copy only selected fields through separate buttons or one normalized visible-detail payload through a single tool-block copy button.
- Whether message footer retry should be hidden unless the active session can retry that specific message/turn, or shown with explicit last-turn semantics matching the current contract.
