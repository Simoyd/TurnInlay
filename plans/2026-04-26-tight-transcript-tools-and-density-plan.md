# Tight Transcript Tools And Density Plan

Date: 2026-04-26

## Supersession Note
This remains the density/tool-detail implementation record. Its local deterministic work-boundary reconstruction details predate and are superseded by the route-first `GET /session/{sessionID}/turns` implementation for built-in runtime collapse facts. Current collapse authority is `docs/reference/control-contract.md` and `plans/2026-04-28-route-first-turn-boundary-seam-plan.md`.

## Status
- Status: implemented locally, validation passed
- Owner: current OpenCodeAvalonia task thread
- Branch: `ai/tight-transcript-density`
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-tight-transcript-density`
- Deliverable: tight transcript visual guardrail, tool-detail row/bubble redesign, runtime-backed work-span collapse path, backend-aligned compaction separator UX, and whole-control density exploration
- Verification: targeted controls/runtime tests, `dotnet build OpenCodeAvalonia.sln`, and gated fast test suite; full `dotnet test OpenCodeAvalonia.sln` if runtime/control projection changes are broad

## Locked User Intent
- Transcript and control UI density should be measured in lines of text, not card-era spacing.
- The vertical gap from the last line in one visible unit to the first line in the next should be minimized, aiming for roughly one half line or less where readability and hit testing allow it.
- Horizontal spacing must be tuned with vertical spacing so the control does not look lopsided or cramped only in one axis.
- The result must remain beautiful, modern, and control-quality; do not simplify the UI into a raw console transcript.
- Preserve the control-first product boundary: this is reusable control presentation work, not a host shell or editor/browser/file-viewer expansion.

## Investigation Findings
- Upstream `POST /session/{id}/prompt_async` accepts an optional `messageID` in the request body.
- Upstream assistant messages carry `parentID`, pointing to the user prompt message.
- Upstream assistant messages carry `finish` once the assistant step has a final finish reason; `tool-calls` and `unknown` are not final-output boundaries.
- Upstream assistant processor cleanup sets `time.completed`, and `session.status`/`session.idle` reports when a run returns idle.
- Current `OpenCodeRuntimeSession` does not pass a generated `messageID`, does not preserve `parentID` as normalized metadata, and does not expose runtime-produced `WorkBoundaries`.
- A deterministic non-compaction work boundary is available if the runtime generates the prompt message id, passes it to upstream, tracks assistant messages whose `parentID` matches that prompt id, and completes the boundary only after a final assistant finish plus idle.
- Static restored history must remain uncollapsed unless it carries deterministic persisted boundaries or a future upstream turn-boundary route/event.

## Core Guardrails
- Collapsed operational affordances render as compact text rows; container chrome appears only when expanded, selected, focused, or necessary for content separation.
- Collapsed transcript tool details are bare one-line rows, not cards, buttons, or boxed bubbles.
- The collapsed tool row text shape should remain close to `chevron tool - target/summary - status`.
- Collapsed tool rows stack with no extra vertical gap beyond line-height and must not create a visual card rhythm.
- The collapsed row should be horizontally forgiving as a click target across the transcript/content column, while the vertical hit area remains visually close to one text line.
- When a tool detail expands, the clicked title row becomes the labeled header of the expanded bubble, old-school group-box style.
- The expanded tool bubble may have a border/background, but its padding and internal spacing should target roughly one quarter to one half line where readable.
- The same header line collapses/expands the tool when clicked anywhere on that line.
- Hover and focus states should be clear but subtle; they must not reintroduce heavy card chrome for collapsed rows.

## Work-Span Collapse Scope
- Implement runtime-backed prompt-to-final work boundaries for live built-in runtime submissions using upstream `messageID`, assistant `parentID`, final `finish`, and idle facts.
- Complete a boundary only when it has a known user start message, deterministic intermediate message ids, and a final assistant output message id.
- Render completed non-compaction turns by default as `prompt`, collapsed `Working`, and final assistant output.
- Preserve final assistant output, pending approvals/questions, and other required operator decisions outside collapsed spans.
- Leave incomplete, missing, imported, or historical unbounded content uncollapsed.
- Do not use static transcript-shape heuristics such as last assistant before idle, adjacent role order, or timestamp guessing.

## Backend-Aligned Compaction UX
- Treat compaction as a durable separator row rather than forcing it to be a normal assistant bubble or pretending it belongs to the exact same prompt-to-final boundary.
- Preferred visible shape after compaction is `prompt`, `Working`, `Compacted - <one-line summary preview>`, `Working`, `final output`.
- The synthetic upstream compaction user message should stay hidden as implementation detail unless future diagnostics/debug UI explicitly reveals synthetic content.
- The compaction summary assistant output should be represented by the `Compacted` separator row preview and expandable detail, not as a large default bubble.
- Clicking or expanding `Compacted` should reveal the full compaction summary when available.
- A post-compaction expanded `Working` span may show the compaction summary first or immediately above the expanded work if that best preserves the user's mental model, but the default collapsed transcript should keep the summary preview on the separator row.
- Synthetic continue/replay prompts should stay hidden by default unless they contain real user-visible content that cannot be represented by the separator plus subsequent work span.
- If compaction boundary facts are incomplete, preserve visible raw transcript groups rather than hiding content.

## Whole-Control Density Exploration Requirement
- Before broad implementation, send out a few `xhigh` subagents to find creative ways to minimize verticality across the entire control while preserving a beautiful modern product feel.
- Use at least three bounded investigation lanes when practical: transcript/content rhythm, composer/status/action chrome, and shared spacing/theming tokens.
- Each subagent must read `AGENTS.md`, `docs/reference/control-contract.md`, `docs/architecture/current-state.md`, and this plan before proposing changes.
- Each subagent should look for ideas that reduce vertical space without making the control look like a terminal-only console.
- Each subagent should explicitly consider horizontal spacing, indentation, border weight, radius, line-height, typography, and hover/focus states so horizontal and vertical density remain visually balanced.
- The implementer must record the subagent ideas in this plan before applying them.
- Implement only ideas that are extremely obvious, clearly perfect, forced by the design direction, or low-risk with one obvious implementation path.
- Defer subjective or high-risk redesign ideas into the plan as future candidates instead of mixing them into the tool/work-span implementation.

## Subagent Idea Log
- Transcript/content rhythm lane: preserve the rail/bracket message-group model while tightening group and child-block gaps; make normal text/markdown text-first rather than card-first; implement collapsed tools and compaction as one-line rows with transparent default chrome and subtle hover/focus; keep expanded tool detail as a tight labeled group-box bubble with a 1px soft border, small radius, and roughly 6px internal rhythm.
- Composer/status/action chrome lane: prefer scoped compact chrome metrics instead of global control shrinking; reduce obvious root/toolbar/composer padding and row spacing only where touched; keep approval/question/share actions visibly distinct and large enough for confidence; defer hover-only action rows, icon-only controls, and responsive composer modes because they carry accessibility or behavior risk.
- Shared spacing/theming token lane: use density tokens or localized shared spacing patterns for touched transcript/tool areas; tighten transcript group bottom margin and content spacing before broad chrome changes; balance horizontal spacing by reducing gutters and label columns alongside vertical tightening; avoid aggressive markdown/code line-height changes because earlier clipping fixes make that risky.
- Safe implementation decision: apply the low-risk transcript/tool density ideas in this slice, including compact row affordances, tighter expanded tool padding, lighter passive chrome, and conservative message-group spacing. Defer global density modes, broad typography redesign, hover-reveal action footers, and whole-control tokenization beyond touched surfaces.

## Implementation Checklist
- [x] Update `OpenCodeRuntimeSession` to generate and pass a stable upstream-compatible prompt `messageID` for built-in prompt submissions.
- [x] Preserve enough runtime message metadata to identify assistant `parentID`, final `finish`, and completion/idle state without exposing raw upstream objects through host-facing contracts.
- [x] Implement `IOpenCodeTranscriptWorkBoundarySession.WorkBoundaries` in the built-in runtime for deterministic live prompt-to-final runs.
- [x] Add/update runtime tests for prompt body `messageID`, assistant `parentID` tracking, final finish handling, idle completion, and incomplete fallback.
- [x] Add control projection for complete work boundaries: prompt, collapsed `Working`, final output.
- [x] Add control tests proving incomplete/unavailable boundaries remain uncollapsed and pending approval/question surfaces stay visible.
- [x] Rework collapsed tool details into bare one-line rows with horizontal click targets and no container chrome.
- [x] Rework expanded tool details into tight labeled group-box-style bubbles using the same title row as the header/toggle.
- [x] Add visual/control tests for collapsed tool row text visibility, expansion persistence, and same-header expand/collapse behavior where feasible.
- [x] Add backend-aligned compaction separator projection if deterministic compaction facts are available in the implemented boundary model; otherwise leave this as documented follow-up without heuristic hiding.
- [x] Run focused runtime/control tests, build, and gated fast suite.

## Implementation Notes
- Runtime: `OpenCodeRuntimeSession` now generates an upstream-compatible prompt `messageID` for built-in prompt submissions, sends it to `/session/{id}/prompt_async`, preserves normalized `ParentMessageId` and `FinishReason` on `OpenCodeMessageMetadata`, and exposes `WorkBoundaries` for live submitted prompts.
- Boundary completion: live boundaries complete only when the generated user prompt id exists, assistant messages point back through normalized `parentID`, the final assistant output has a final `finish` other than `tool-calls`/`unknown`, and the session is idle/ready.
- Control projection: complete non-compaction boundaries project as the user prompt, a synthetic compact `Working` row, and the final assistant output; incomplete, missing, imported, historical, or compaction-bearing boundaries remain uncollapsed.
- Tool density: collapsed tools are now one-line toggle rows with transparent default chrome and full-width horizontal hit targets; expanded details use the same row as the header and render the existing normalized detail fields inside a tighter group-box-style bubble.
- Compaction: existing compaction markers now render as compact `Compacted - ...` separator rows. Full compaction work-span collapse remains deferred because the implemented boundary model can identify compaction message ids but does not yet carry enough deterministic summary metadata to hide synthetic compaction/continue messages safely.

## Validation Notes
- Runtime-backed collapse must be tested as an opt-in deterministic path, not by asserting that ordinary static role order collapses.
- Tool-density tests should prove semantic behavior and state persistence; pixel-perfect visual density remains review-driven unless a stable UI measurement test already exists.
- If the implementation touches broad control styles, run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` plus any relevant `Risk=Control` slow tests identified by `docs/playbooks/test-selection.md`.
- `dotnet build OpenCodeAvalonia.sln` passed after implementation.
- Targeted runtime tests for prompt `messageID` and work-boundary completion passed.
- Targeted control tests for complete-boundary projection, incomplete fallback, and tool detail expansion/persistence passed.
- `dotnet test OpenCodeAvalonia.sln --no-build --filter "Speed!=Slow"` passed: Core `9`, Runtime `58`, Controls `99`, SampleHost `7`.
- Relevant slow risk groups passed: `Risk=TranscriptScroll` Controls `13`, `Risk=TranscriptRendering` Controls `1`, and `Risk=ControlRichSurface` Controls `1`.

## Open Questions
- Complete compaction work-span separator projection should wait for a small additive compaction-boundary model that carries deterministic summary metadata; this slice keeps compact marker rows but does not hide compaction-bearing boundaries heuristically.
- Completed live work boundaries are not persisted into snapshots in this slice; restored/imported transcripts remain uncollapsed until a later snapshot-schema update carries deterministic persisted boundaries.
