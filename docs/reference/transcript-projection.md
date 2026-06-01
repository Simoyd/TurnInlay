# Transcript Projection Reference

This reference is the current agent route for transcript rendering, work-boundary collapse, and compaction projection behavior. It keeps detailed projection rules out of dashboard and plan-index docs.

## Authority

- `docs/reference/control-contract.md` owns public host-facing API and lifecycle contracts.
- This file owns current transcript projection rules for agents reviewing or changing rendering behavior.
- Dated compaction plans are execution evidence only unless `plans/README.md` routes to them for current gap context.

## Current Rendering Contract

- One normalized `OpenCodeMessage` projects as one compact top-level plain-rail group.
- Child blocks preserve normalized part order. Text/markdown parts coalesce only while no non-text part intervenes.
- Tool rows prefer `OpenCodeToolMessagePart.DisplayDescriptor` display hints when present, then fall back to the existing `apply_patch` parser and generic raw tool detail rendering. Descriptor hints are presentation-only and must not imply host tool execution, mediation, decisions, or overrides.
- User rails align to the right-side content edge; assistant, tool, `Working`, and compaction rows use the left rail tier stack.
- Active-run follow-up user messages can show a compact `Queued` adornment above the user bubble while normalized transcript order shows them behind an unfinished assistant message. This adornment scrolls with the message, is not transcript content, and is removed when normalized local facts show the prior assistant completed, later assistant activity started after the follow-up, or a prompt-scoped terminal row closes the follow-up. It is recomputed from current transcript/session facts and is not persisted in `StorageRoot`, snapshots, terminal-row files, SampleHost shell state, or any local steering queue. It does not prove exact provider-request consumption.
- Transcript density is a core guardrail: collapsed operational affordances stay as compact rows, not large cards; spacing should be reasoned about in text lines.
- Message-level copy is one compact side action anchored to the selected content block; scoped code/tool copy and external-open affordances stay on the content that owns the target.
- Diagnostics are secondary rail metadata, not normal transcript rows or footer actions.
- Markdown renders as structured transcript content when supported and enabled. The Controls layer uses Markdig internally with an explicit CommonMark/core-GFM pipeline for headings, paragraphs, emphasis/strong/strikethrough text flattening, inline code text, links/autolinks, lists, read-only task-list markers, block quotes/callouts, thematic breaks, fenced/indented code, and pipe tables. Markdig types do not leave the Controls assembly or become public API. Raw HTML remains literal/inert text, images render as visible alt/target placeholders without fetch/decode/cache, Mermaid/math fences stay on the code-block path, inline math remains literal text, and unsupported or over-budget content falls back to visible text rather than executing or silently dropping content.
- Transcript text selection remains island-scoped by design and uses native Avalonia `SelectableTextBlock` behavior. Compatible same-bubble, link-free heading/paragraph/conservative simple-flat-list prose now groups into one `SelectableRichProseText` native rich owner so headings, paragraphs, and simple list lines can be selected in adjacent source order, including paragraph-to-heading and heading-to-heading permutations. Single safe paragraphs, headings, and list items remain their original block shape instead of being promoted to a rich owner. The rich owner implements the original Option 2 with `Text == null` and top-level styled `Run` inlines; because an Avalonia product-template hang occurred when `LineBreak` inlines were proofed, block separation is represented by trailing newline characters in runs rather than `LineBreak` elements. Link-bearing blocks/buttons, fenced code, quotes/callouts, horizontal rules, table surfaces, action chrome, tool/generated-context/reasoning surfaces, non-text content, and message boundaries remain hard selection boundaries. Fenced code blocks remain separate through `SelectableCodeBlockText`, with syntax-colored inlines, horizontal scroll, and exact whole-block `Copy code` behavior. Pipe tables render as bounded read-only monospaced native text surfaces with horizontal overflow rather than editable grid/browser surfaces. External-open affordances are created only after renderer-side target filtering; `http`, `https`, `file`, and relative/path-like targets remain host-routed with the real target exposed in tooltip/help text, while unsafe absolute schemes such as `javascript:` and `data:` stay visible text only. The custom transcript selection host, custom hit testing, parent bubble pointer forwarding, and custom copy path are removed. Automated headless tests cover native pointer selection, focus, keyboard `Ctrl+C`, compatible rich-prose grouping, code syntax/copy/scroll behavior, link boundaries, safe Markdown fallback, and scroll preservation; manual desktop drag-selection/visible-highlight proof and formal accessibility validation are not claimed.
- Rendering uses stable item reuse and bounded caches; normal refreshes must not rebuild the whole transcript when a targeted update is enough.

## Work Boundaries

- Runtime-backed work-span collapse requires deterministic runtime data, currently authoritative `/turns` facts from the supported custom sidecar path.
- The runtime maps route facts to normalized `OpenCodeTranscriptWorkBoundary` values only when start message, intermediate ids, compaction boundary ids, final output id, and optional compaction-collapse facts are internally consistent and backed by visible transcript messages.
- Malformed, inconsistent, missing, stale, or unsupported route facts fail closed for that refresh. During pending-submit/current-turn instability, the runtime may carry forward previously valid completed boundaries after revalidating their referenced messages still exist, remain ordered, remain terminal, and do not point into the current pending prompt or turn. This instability window includes the active optimistic submitted prompt, upstream-busy/live transcript states, and the latest user turn before a terminal assistant output is visible; diagnostics mark any carry-forward as `carry-forward:pending-turn` rather than fresh `/turns` proof. The control renders raw message groups instead of guessing from static transcript shape when no valid or revalidated boundary exists.
- Snapshot restore may reuse validated imported work-boundary facts as local restored projection data, but those facts do not mark the current selected artifact's `/turns` route as supported. Malformed, stale, or inconsistent imported facts are dropped with the existing restore-notice/raw-transcript fallback.
- The control hides only message ids represented by valid collapse facts or explicit runtime machinery rules. It must not hide unrelated same-text user content.
- Runtime-owned terminal prompt-result rows are never hidden inside `Working` or compaction projection. Explicit prompt-result failures render as compact error rows after the accepted prompt; restored idle sessions whose latest user turn has no terminal assistant output render a neutral interrupted row such as `Previous run did not finish` instead of a provider-error row.
- Terminal prompt-result rows are represented internally with existing text message parts plus runtime-owned metadata. They are projection/rendering facts, not a new public message-part contract, and runtime-owned text is sanitized and bounded before it is stored or rendered.

## Compaction Projection

- Deterministic compactions project expandable `Compacted - <summary preview>` archive rows when authoritative collapse facts are available.
- Separate valid route-backed compaction-bearing boundaries project separate top-level archive rows. Opening one archive row closes other expanded archive rows without removing them.
- Archive-row expansion is operator-local and does not persist through snapshot presentation state. Collapsing a parent archive, `Working`, or generated-context row recursively clears nested detail expansion so reopening starts from current default detail behavior.
- Expanding an archive row reveals the original compacted transcript content with normal nested message/tool rendering.
- Local archive detail remains primary. Row-local runtime recall runs only when compaction recall is enabled, the active capability/route state is known supported, the row has a valid recall reference, and no safe local archive detail is available. Unsupported or unknown recall state must not create background retry churn; transient recall failures may remain user-retryable.
- Raw compaction markers, summary envelopes, `compaction_replay`, `compaction_continue`, and display-only original-prompt projections are protocol/projection machinery, not safe local archived transcript detail by themselves.
- Raw `compaction_replay`, raw `compaction_continue`, raw prompt-source, and raw compaction-marker machinery stay hidden when they are represented by semantic archive, summary, replay, or fallback projections.
- Filtering is id-based for represented prompt source/replay/fallback ids. Same visible text alone is not a reason to hide unrelated messages.
- Runtime replay prompt content is preferred when present before post-summary assistant output.
- If a complete no-replay boundary needs a readable prompt anchor, the control may project a display-only archived/source fallback with projection diagnostics. This fallback is not a real runtime message.
- Each non-latest compaction's real summary and replay/fallback prompt are carried into the following archive when one exists.
- The latest compaction keeps its real summary and replay/fallback prompt as top-level rows before optional post-compaction `Working` and final output rows because no following archive can absorb them yet.
- Final assistant output for the current turn stays visible unless a valid later boundary explicitly represents it.
- Prompt-result error and interrupted rows stay top-level even when their ids appear in route-backed compaction or work-span hidden ids; archive/working details may still include surrounding non-terminal operational messages.

## Live Compaction

- Live projection may start when the summary assistant envelope is open and explicit compaction marker plus summary-message parent metadata identify an in-progress boundary, even before summary text arrives.
- Blank live summaries keep the archive plus real-summary-row shape without fabricating an original prompt until replay metadata or a complete boundary is known.
- The real summary row owns the live inline activity indicator. It uses phase-safe wording such as `Compacting context` only while the latest relevant current-turn activity is the compaction marker or summary.
- Later same-turn assistant text, reasoning, tool activity, replay/continue waits, or ambiguous continuation replace compaction wording with `Responding`, `Thinking`, `Using tools`, or `Working` as appropriate.
- Existing route-backed facts keep their structure while live summary text overlays stale preview data. New unrepresented provisional compactions may merge with still-consistent boundaries instead of replacing the boundary set with a singleton.
- Invalid `/turns` still fails closed when there is no current live compaction candidate.

## Current Gaps

- Broader tool-display descriptor envelopes remain future route-first work beyond the imported work-boundary route-truth hardening, current bootstrap capability facts, and implemented route-backed session catalog/navigation facts.
- Provider-overflow proof is later user/manual live compaction proof and is not required for current route-backed compaction snapshot tests.
- Future route-first seams include compose resolution if richer file-range/comment/context semantics are promoted and an upstream/current-sidecar source for tool display descriptors. The current minimal SSE filtering slice is fallback-only transport behavior and does not change transcript projection or sidecar support truth; OpenCodeAvalonia does not own a session-scoped event replay protocol roadmap. Local Core/Controls descriptor rendering is available when normalized tool parts already carry display hints, but no current sidecar support is claimed by that local rendering slice.
