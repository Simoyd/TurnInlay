# Transcript Projection Reference

Current native V2 read-model and Controls rendering rules, not reliability or release proof. [Control contract](control-contract.md) owns host-facing APIs; [current state](../architecture/current-state.md) owns engineering status. Historical Candidate B/V1 plans are evidence, not protocol constraints.

## Native Body Authority And Read Model

- Canonical native messages and their existing sequence numbers are the only transcript-body authority. The generic experimental `/api/experimental/session/{id}/transcript` read model atomically returns event watermark, current rows, pending inbox and completed-region descriptors. It derives compaction metadata without a duplicate body table or additional OCA sequencing protocol.
- Startup subscribes before baseline acquisition and never requests archived bodies. Native covered/newer events reconcile with the baseline before coherent publication. Complete updates, deltas, inbox and execution facts reduce into the same session-owned state; there is no old `{info,parts}` reducer, marker/summary pairing, replay-copy classifier or polling fallback.
- Required object arrays, unique message/inbox/region identities and sequences, nonnegative positions, ordered region linkage, current/archive separation and positive representable counts are validated before replacing state. Invalid data is rejected, not silently deduplicated, skipped or truncated.
- `/api/experimental/session/{id}/transcript/{marker}` returns one complete selected region. It must match the catalog descriptor including sequence, count, first identity and completed summary endpoint. An optional preceding completed summary is separate continuity data, not a member of the selected body's counts.
- Exact selected-current-RID transcript/event paths accept complete large source bodies. External/managed SSE retains its 80 MiB UTF-8 event and 80 MiB + 4 KiB line bounds; snapshot, context and Controls renderer budgets remain distinct. A successful large-body read does not promise rich rendering at every size.

## Compaction And Selection

- Native compaction is a typed message with running/failed/interrupted/completed state, not a V1 synthetic user marker plus assistant-summary pair. Partial text/reasoning remains visible while running. Failure/cancellation does not manufacture a descriptor, successful Final or collapsed history.
- Completed descriptors render as `Compacted - <summary preview>`. Preview whitespace is normalized and capped at **80 UTF-16 code units**, shortened as **77 plus `...`**; full selected summary/source content is not shortened.
- A descriptor expansion calls `IOpenCodeTranscriptHistorySession.SelectCompactionRegionAsync`. Runtime owns `Loading`, `Complete` or `Error`; Controls uses the same canonical nested transcript template, not a second loader or success state. Collapse/re-expand is explicit demand after error, not automatic retry.
- One Runtime can have one presentation owner and one selected region. Selection, catalog replacement, collapse, detach/hide, reset, conversation switch, shutdown and disposal retire stale reads. Cancellation, generation/selection fencing and drain prevent held A→B or old-lifetime responses from resurrecting state.
- The newest completed summary remains once in the current view. A selected region includes its own completed summary once; a later region may separately prepend its predecessor summary once. Revert visibility is applied before publishing current rows, descriptors, selected content and actions. Staged revert hides; Redo restores; committed retirement physically removes known owners.
- The current read-model rows start at the latest completed canonical summary, not after it. Runtime requires that boundary row's exact descriptor identity, sequence and completed state; older rows, duplicates and missing/mismatched summaries reject before publication. Controls retains the current full summary top-level and omits its exact identity from expanded region presentation, while leaving the canonical selected body and older/predecessor summaries intact. No archived body fetch or duplicated persisted summary is needed.
- Selected rows are **copy-only**, even for failed/interrupted prompts: no Retry, fork/revert, code/tool/reasoning scoped actions, external/file/child opens or runtime mutation. Whole-message copy and inspection remain. No nested vertical scroller or whole-timeline virtualization is introduced.
- Ordinary scrolling does not load history. Selected child activity shares the current presentation owner and retires with selection; it does not retain an independent child transcript cache.

## Semantic Rows And Retry

- Current native user/assistant/compaction facts normalize into existing Core semantic rows. Successful terminal assistant output owns Final; failure/interruption is not success. Working groups retain real source messages and original action/tool identities. Native durable follow-up uses actual user/working/final rows; no fabricated `Continued with follow-up` notice is emitted.
- Current prompts and final output remain top-level; nested Working is detail-preserving, not a summary or a new model message. Focused nonempty selections retain their child identity when a completed interval materializes; only the containing disclosure is expanded. One transcript scroll surface remains authoritative.
- Native assistant `experimental.retryHistory` and `session.retry.scheduled`/`session.retry.changed` own attempt position, producer budget, scheduled/started times, continuation message identity and disposition. Runtime maps them to `OpenCodeRetryMessagePart`, including native ordinal to Core zero-based attempt normalization, without a second persisted body store.
- Native producer policy permits **ten general retries and a separate three-timeout allowance**. Controls never derives or substitutes a budget. Missing facts remain unknown; only a producer exhaustion disposition authorizes exhausted wording.
- Retry parts split an assistant's presentation into visual attempt groups while retaining source identity and ordered parts. Notices stay outside Working and appear in recalled history without changing semantic counts. Same-message retries and real continuation messages preserve their actual source owners; no empty synthetic attempt or Final is created.
- The first segment owns whole-source copy; later segments do not duplicate message actions. Saved safe failure renders stopped/interrupted state, and a completed retry retains prior failure without claiming it is still pending. Raw provider response headers/body/stack and credentials are not failure-display fields.
- Only the eligible latest failed/interrupted prompt can dispatch Retry while execution/inbox is inactive. Historical and earlier failures remain copy-only. [Validation history](../architecture/2026-11-01-sidecar-validation-history.md#final-integrated-native-proof-reported-by-the-primary) distinguishes representative real-artifact recovery/cancel/nonretryable persistence from TestClock exhaustion-policy proof; ten live backoffs/exhaustion were not run.

## Native Tools And Exact Child Tasks

Runtime normalizes native tool IDs into existing Core presentation names (for example native `subagent` into Task). Controls consumes normalized names, not a V1 wire alias scheme. Known Core IDs are trimmed/invariant-lowercased `bash`, `glob`, `read`, `grep`, `webfetch`, `websearch`, `write`, `edit`, `task`, `apply_patch`, `todowrite`, `question`, `skill`; unknown/plugin IDs remain generic.

| Tool | Collapsed grammar |
| --- | --- |
| Bash | `Bash — <description>`, otherwise command or `Bash` |
| Glob/Grep | quoted pattern, optional path and typed match count; omit Grep include filters |
| Read | path and optional offset/limit |
| WebFetch | URL |
| WebSearch | allowlisted provider label plus query, never requested-result count |
| Write/Edit | path; Edit may show typed replaceAll |
| Exact Task | `<Agent> Task — <description>` |
| ApplyPatch | `Patch` |
| TodoWrite | `Todos — X/Y complete` and structured read-only details |
| Question | typed question count, otherwise `Questions` |
| Skill | quoted skill name |
| Generic | `Tool — <tool[: safe distinct title]>`, not arbitrary payload enumeration |

- Every row has one focusable disclosure Button, marker first (`+`/`-`), collapsed by default for every status. Generic rows retain an adjacent complete literal Pending/Running/Completed/Error token; expanded raw input/output/error/details and scoped actions stay source-preserving.
- Exact qualified Tasks use passive `~`, rotating arc, `✓` or error-colored `✕`, with the trusted title as the sole stretching first line and no literal status suffix. The same Button retains complete literal state in automation/help/details. Unqualified Pending Task uses `~ Delegating…`, suppresses untrusted title/agent/activity and forces Pending details. Other unqualified rows remain generic.
- Typed native Subagent origin and the generic invocation receipt agree on parent/message/call/child/prompt, agent and fresh/resumed/background ownership. No old child-message crawler, V1 task metadata fallback, or parentID-only membership grants authority. Missing, ambiguous, replaced or mismatched binding fails closed.
- Current foreground running receipts authorize routed interaction only after client and server pending-fact guards. Fresh/resumed receipts can expose per-invocation retry/latest titled tool/unique tool count and completed count/duration. Old invocations cannot borrow later child activity; background resumes do not gain foreground authority. Public TaskStarted/TaskFinished remains fresh-only.
- Full child output remains the parent native tool's result. Activity caches remove receipt output and retain only invocation/activity/pending/history facts; they never retain raw child prompt, output, error or transcript bodies. Current and selected history use the same owner and stale-work retirement.
- `OpenCodeToolPresentationFacts` is ephemeral `[JsonIgnore]` projection data. Its strings inspect at most 4,096 UTF-16 units and retain at most 160 text elements before dispatcher use. First-line tool bodies/help retain 320 elements. Conflicting/duplicate/malformed structured facts omit the affected claim; visible-prefix equality never proves complete source equivalence.
- Child activity treats control characters as word separators, retains complete normalized projected text within its source-inspection safeguard, and has no secondary 160/240-element output cap. Measured balanced-middle collapse preserves whole shaping clusters from both ends around one U+2026 ellipsis; tiny widths may yield empty/ellipsis-only output. Tooltip remains complete. The passive activity indicator adds no action owner.
- Exact Core `todowrite` rows parse row-local normalized payload first. Historical rows never borrow current TodoItems; current deterministic rows may use live TodoItems only as fallback. Native todo metadata feeds the read-only progress panel. No standalone active Todo/activity transcript rows are fabricated, and the control never edits/reorders/assigns tasks.
- Runtime materializes patch/display descriptors off the UI thread; Controls never reparses raw patch JSON. Descriptors are display-only, not tool mediation. Missing/empty descriptors retain safe generic detail behavior.

## Rendering And Interaction

- One normalized message normally renders as a compact plain-rail group. User content/right rails align to the right edge; assistant/tool/Working/compaction use the left tier stack. Preserve source part order: coalesce adjacent compatible text only until a non-text part intervenes.
- Density is one compact default, not a public mode. Operational rows stay text-line-sized, not large cards. Native adaptation changes no chrome/layout. Tool-only assistant messages retain their assistant group; completed empty messages use the existing non-copyable notice rather than invented source text.
- Completed output footers use per-message agent/model metadata, not current picker state, and exclude streaming/intermediate/summary/synthetic rows. Diagnostics remain secondary rail metadata, not normal transcript rows or footer actions.
- One message-copy action stays beside its selected body; on long bubbles it follows the viewport bottom only within that bubble's bounds. Scoped code/tool/reasoning copy and external-open actions remain on their owning surfaces. Current row context menus gate source-aware fork/revert; selected history exposes only whole-message copy.
- Reasoning preserves source ordinal, suppresses cleaned-empty `[REDACTED]` display without changing source, and extracts a leading bold title only before a blank line/end. Valid start without end renders Thinking; settled content renders Thought and valid complete timing may show duration. End-only timing is discarded. Expansion uses an unboxed selectable body plus separate full-source Copy reasoning; same-key expansion/focus survives text/timing replacement and is not persisted.
- Markdown is Controls-internal Markdig/CommonMark/core-GFM projection. Headings, paragraphs, inline styles, code, lists/task markers, quotes/callouts, rules and bounded tables are supported. HTML stays inert, images are non-fetching placeholders, math/Mermaid stay literal/code. Unsupported/over-budget content has visible safe text fallback, not execution or silent loss.
- Compatible same-bubble prose/list/link content joins a native `SelectableRichProseText` island; code, tables, quotes/callouts, rules, non-text/action surfaces and message boundaries remain separate. Native selection uses styled Runs with `Text == null`, not LineBreak elements. The earlier product-template LineBreak hang and newline-only SelectableTextBlock layout hang remain the reasons for Run newlines and non-text hard separators, not erased failures. Code/table horizontal scrolling remains local and reserves readable scrollbar space.
- Explicit compatible prose blank lines map to logical source gaps: compact visual spacing, logical blank-line copy, caret-width selected-gap marker, no link hit in the gap. Layout-only gaps do not create copy source. Heading typography stays hierarchical/descender-safe with pair-aware compact spacing.
- Rich links are selectable text. Plain click/drag selects; Ctrl/Cmd-click opens only when both hits resolve to the same accepted link within movement tolerance. Context actions preserve exact target and host routing. Unsafe schemes, image placeholders and gap hits cannot acquire an open action. See control contract for OS fallback and managed-WSL file handling.
- Stable reuse and bounded render/Markdown caches avoid whole-transcript reset for ordinary streaming. Pending off-thread Markdown keeps the last accepted structured result (initially empty), while latest source owns full copy. Identity/generation/lifetime checks reject stale results. Real renderer failure and existing size/budget fallbacks remain visible.
- Transcript presentation applies one batch below input priority, returns and reposts; urgent non-transcript state is not held behind it. Hidden/detached controls defer transcript work and catch up once. Reset/replacement releases retired recycling owners, and drains include already-retired unfinished parsers.
- The transcript uses one explicit ScrollViewer and non-selecting ItemsRepeater with NonVirtualizingStackLayout, not ListBox wrappers or whole-timeline virtualization. Bottom-follow is user-intent-owned: explicit scroll away unlocks, real return to bottom relocks. Non-following readers keep a realized message anchor; detail inspection anchors the clicked row and pauses follow.

## Presentation Identity And Persistence

Tool keys are structural `v2:tool|m:<base64url message>|c:<base64url call>` or ordinal fallback `v2:tool|m:<base64url message>|o:<ordinal>|n:<base64url tool>`. Task StableIds use the structural triple above. Legacy tool aliases are unsupported; raw inputs do not enter keys.

Schema **3** snapshots contain reference and bounded presentation overrides only: no messages, selected bodies, pending actions, child observations, activity cache or render cache. Retain overrides only for rendered owners: ordinary/final/predecessor stable IDs, Working disclosure source identity and its actual rendered children. Deselection/unloaded history and physical retirement retain no aliases. Reasoning and selected compaction state remain volatile. Tool replacement preserves expansion/anchor/focus by key, but stale restoration cannot steal focus after operator movement.

## Evidence Boundary

Native history/retry/child and large-body source/artifact checks are recorded in [validation history](../architecture/2026-11-01-sidecar-validation-history.md). Independent source review and targeted repair verification are complete. Windows visual/lifecycle and real-provider quality remain operator proof, not inferred from headless or scripted-provider tests. Broader compose resolution, tool mediation and descriptor-provider contracts require explicit promotion; no replay protocol roadmap is implied.
