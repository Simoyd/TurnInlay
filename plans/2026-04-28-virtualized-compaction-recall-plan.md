# Virtualized Compaction Recall Plan

Date: 2026-04-28

Status: planning complete for direction; implementation not started.

Branch: `ai/compaction-virtualized-recall`

Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-compaction-virtualized-recall`

Latest clarification checkpoint: 2026-04-28; user requested the plan to lock implementation direction, not implementation yet.

## User Direction

- Remove the separate user-facing `Show compacted range` affordance from normal transcript flow.
- Treat `Compacted - <summary preview>` as the only primary disclosure surface for compacted content.
- Expanding a `Compacted` row should automatically load the archived compacted range when the runtime supports recall and the row needs archived detail.
- Only one `Compacted` region should be expanded at a time.
- Opening one `Compacted` region should close the previously open `Compacted` region and release its loaded archived detail state.
- Everything inside an expanded `Compacted` region should start collapsed every time, including nested `Working` rows and tool/detail rows.
- Nested expansion state inside compacted recall content should not be remembered after closing/reopening a `Compacted` region.
- The design goal is predictable max performance with lightweight transcript summary rows and one hydrated archived compacted region at most.
- The first automatic compaction should make the transcript message area start with `Compacted`; no separate prompt/user group should remain above it when that prompt belongs to the compacted-away range.
- The visible top-level shape after an automatic compaction should be `Compacted`, `Compaction`, `Working`, then final assistant output.
- For later repeated compactions, the top-level shape should append compacted archive disclosures chronologically before the current compaction event, such as `Compacted`, `Compacted`, `Compaction`, `Working`, then final assistant output.
- `Compaction` should represent the runtime compaction event itself: the actual compaction user/marker message and the assistant summary response that the runtime produced.
- Reasoning trace should render like the dense tool rows: a one-line dropdown row that opens a text bubble with a copy button below it, using styling consistent with the existing assistant output bubble.
- Prior top-level `Compaction` event rows should be absorbed into newer `Compacted` archives when later compactions compact over them; repeated compactions should not leave a growing stack of old top-level event rows.
- The `Compaction` event row should be collapsed by default.
- Expanding `Compaction` should render the original runtime messages, not a synthetic summary-only substitute.
- Opening a different `Compacted` archive should discard the previous archive's loaded recalled messages immediately, not keep a small UI cache.
- Reasoning trace should use a muted assistant-output-bubble variant and persist expansion state like other normal top-level detail affordances.
- Next implementation pass should not start from assumptions about original prompt replay. First inspect how OpenCode/fork route facts represent the original prompt after compaction, then choose the presentation from observed runtime behavior.
- `Virtualized` means lazy hydration and release of compacted archive contents inside the existing transcript renderer, not reopening full Avalonia item virtualization for the whole transcript.
- A top-level `Compaction` disclosure may group multiple intact runtime messages for this specific compaction-event presentation, preserving original ids and rendering the original messages inside the disclosure.
- If a display-only prompt projection is needed after source/route discovery, it should be clearly labeled as display-only/projected, allow copy, and avoid retry/resubmit/history semantics.
- The `Compaction` event row should always reset collapsed rather than persisting expansion state across refresh/snapshot/import.
- Archived recall failure should render inline with a retry action on the affected `Compacted` row.
- Reasoning trace copy should use normal existing copy semantics, not a new host-facing action unless existing copy paths already provide one.
- Remove the eager local compacted-detail cache/projection as the target direction. Expanded `Compacted` archive detail should come from runtime `compacted_range` recall, while local state keeps only collapsed-row metadata, boundary ids, recall coordinates, and row-local loading/error/retry state.
- If runtime recall is unavailable or cannot return archive messages for a supported row, fail closed with inline unavailable/error UI rather than reconstructing archived history from local visible transcript shape.
- 95% of implementation should not be blocked on manual provider QA. Agents can inspect OpenCode source/route facts, wire fake-server/control tests, and implement the projection/recall UI without user interaction. User QA is reserved for live provider acceptance after the UI is wired.

## Current Repo Context

- Current contract docs describe compaction collapse as a compact `Compacted - <summary preview>` row with recall as a separate optional read-only archived-range action.
- Current UI exposes `Show compacted range` buttons in compaction marker/summary regions.
- Current control code calls `RecallCompactedRangeAsync(...)`, then appends the recalled range into the transcript as additional messages with a notice.
- Current route-backed collapse already avoids hiding content unless authoritative `/turns` facts are complete and internally consistent.
- Current performance guardrails require virtualization, bounded caches, and compaction-aware rendering for long sessions.
- Current reasoning trace UI is visually heavier/different from tool rows and should be reconciled with the dense transcript affordance style while preserving output-bubble consistency for expanded text.
- The current planning checkpoint has not yet re-inspected upstream/custom-sidecar compaction replay behavior, so prompt placement after `Compaction` remains a required discovery gate before implementation.
- The current plan does not claim full transcript item virtualization. Any future actual Avalonia virtualization work is separate from this lazy compacted-archive hydration plan.
- Current control projection eagerly embeds local compacted archive messages in `CompactionSummary.Messages`; this is now treated as deletion target, not as a fallback to preserve by default.

## Proposed Product Semantics

- `Compacted` is a virtualized transcript-history disclosure boundary, not a separate recall command surface.
- `Compaction` is a separate disclosure boundary for the runtime compaction event, not the archived context. It should contain the existing runtime compaction user/marker message and the summary assistant output as intact normalized messages.
- The collapsed row remains dense and summary-first.
- Expand means inspect compacted history by loading archived messages from runtime recall behind the disclosure interaction.
- Collapse means release operator inspection state for that compacted region.
- A different compacted-region expand request becomes an explicit region switch: close old region, clear old recalled detail, reset nested expansion overrides, then expand/load the new region.
- Recall failure should be shown inline on the affected `Compacted` row without appending unrelated transcript groups or pretending the archived range was loaded.
- If the runtime does not support recall, expansion remains fail-closed with a concise unavailable state rather than falling back to route-projected local archive details.
- Expanded `Compacted` archive detail should not use route-projected local message payloads as a supported fallback. Route facts remain authoritative for collapsed-row identity, summary preview, event grouping, prompt placement, and recall coordinates; runtime recall owns archive detail.
- The top-level compaction-bearing projection should be chronological and user-mental-model oriented: archived compacted context first, then the compaction event that summarized it, then post-compaction working details, then final output.
- The old `Working -> Compacted -> Working` hierarchy is not the target user flow for automatic compaction because it exposes internal pre/post work segmentation instead of the context compaction story.
- Message identity must remain intact. Implementation should regroup existing runtime facts by message id, not split a user message, split an assistant message, duplicate a summary, or create synthetic replacement messages that pretend to be runtime output.
- If source inspection shows required archive-detail data exists only in the current local projection and not in runtime recall, stop and report that specific missing data before deleting the local path.
- Reasoning trace should use the same general disclosure grammar as tools: compact one-line toggle by default, expanded detail below, copy affordance in the expanded area, and no oversized card treatment.
- Original/current prompt placement after compaction must be derived from actual OpenCode behavior, not guessed. If OpenCode already emits or replays the original prompt after the compaction summary, render that existing runtime message in sequence after `Compacted`/`Compaction`. If OpenCode does not emit it there, add a display-only control projection of the original prompt after `Compacted`/`Compaction` so the user can see what request the post-compaction work is answering.
- The original-prompt choice should live in control projection based on route facts discovered during implementation, not as a runtime-side conditional branch or new runtime behavior fork.

## Target Transcript Shapes

First automatic compaction:

```text
Compacted - <summary preview>
Compaction
Working
<final assistant output>
```

Later repeated compaction:

```text
Compacted - <older summary preview>
Compacted - <newer summary preview>
Compaction
Working
<final assistant output>
```

Boundary ownership:

- `Compacted` owns the archived/virtualized pre-compaction message ids.
- `Compacted` expanded archive messages are loaded from runtime recall on demand. The control should not pre-store the full archived message list in the collapsed row.
- `Compaction` owns the actual runtime compaction marker/user message plus the assistant summary response.
- A display-only prompt row may appear after `Compaction` only if OpenCode does not already replay the original prompt there and route facts prove the prompt being answered would otherwise be hidden inside compacted context.
- `Working` owns post-compaction non-final operational messages.
- The final assistant output remains a normal visible assistant message, not part of `Working` or `Compaction`.

Clarified state rules:

- `Compacted` archive internals reset on every close/reopen and are discarded when another `Compacted` archive opens.
- `Compaction` event expansion always starts collapsed and does not persist through snapshot/import.
- Reasoning trace expansion persists like normal top-level details.

## Required Discovery Gate

- Inspect the current custom-sidecar `/turns` route facts and/or upstream fork source/tests for automatic compaction to determine whether OpenCode emits a replay/continue user prompt after the compaction summary.
- Inspect runtime/source contracts for `compacted_range` to confirm the route returns the data needed for expanded archive detail. Do not require live provider QA before implementing fake-server/control wiring, but do stop if source/contract inspection shows archive data is unavailable or ambiguous.
- Record the observed message ids, roles, metadata flags, and ordering before changing projection behavior.
- If the original prompt is already present after the compaction summary, use that real runtime message and do not create a display-only prompt.
- If the original prompt is absent after the compaction summary but can be identified from authoritative route facts as the request being answered, create a control-only display projection after `Compaction` without changing runtime payloads or fabricating runtime history.
- If route facts cannot identify the prompt safely, stop and ask before inventing heuristics.

## Manual QA Acceptance Later

- Manual provider QA is not blocking the main implementation pass.
- After the UI is wired, ask a manual QA acceptance checkpoint for live runtime behavior using `docs/decisions/2026-04-28-manual-qa-acceptance-checkpoints.md`.
- Expected checkpoint scope: real provider auto-compaction recall, repeated compaction if available in the new UI, restore/resume recall, and visual acceptance of the new compacted/compaction/reasoning flow.
- Uncovered live-provider cases should fail closed or remain deferred rather than preserving the old eager local archive-detail projection.

## Non-Goals

- Do not add a host-side tool execution or override seam.
- Do not fabricate compacted transcript history from visible transcript shape when runtime recall/facts are unavailable.
- Do not copy upstream TUI/app shell UI.
- Do not change sidecar artifact policy or claim new live provider overflow proof as part of this UI plan.
- Do not preserve nested compacted-region expansion state across close/reopen.
- Do not keep the old appended recalled-range transcript behavior as the primary UX.
- Do not preserve the current `Working -> Compacted -> Working` presentation shape when authoritative facts can support the clearer `Compacted -> Compaction -> Working -> final output` flow.
- Do not break message-level boundaries; grouping may move whole messages into disclosures, but must not split or rewrite existing runtime messages.
- Do not redesign all transcript bubbles as part of the reasoning trace tweak; reuse the existing output bubble visual language where possible.
- Do not add an if-statement or special-case behavior to runtime code for prompt replay presentation. Runtime should continue normalizing OpenCode facts; the control projection owns display-only prompt placement if needed.
- Do not implement full transcript UI virtualization in this work unit unless a later decision explicitly expands scope beyond lazy compacted-archive hydration.
- Do not keep the eager local compacted-detail projection/cache as a defensive fallback merely because live provider QA has not been repeated by the agent.

## Implementation Checklist

| Status | Item | File scope | Done when | Validation |
| --- | --- | --- | --- | --- |
| pending | Inspect OpenCode prompt replay behavior | `upstream/opencode` if initialized, runtime tests/fixtures, `OpenCodeRuntimeSession` route parsing | Plan or implementation notes state whether OpenCode emits/replays the original prompt after compaction summary, with evidence from route/source/test shape | Source/fixture review before projection changes |
| pending | Inspect runtime recall data sufficiency | `upstream/opencode` if initialized, `OpenCodeRuntimeSession`, runtime tests/fixtures | Source/contract review confirms `compacted_range` can provide expanded archive messages or stops with exact missing data | Source/fixture review before deleting local detail path |
| pending | Replace explicit recall button UX with expand-triggered recall | `src/OpenCodeAvalonia.Controls` | No visible `Show compacted range` button remains in normal transcript compaction UI, and expand invokes recall when needed | Focused controls tests |
| pending | Enforce one expanded compacted region at a time | `OpenCodeControlViewModel` and related detail state | Expanding one compacted row closes prior compacted row and clears prior loaded archived detail | Focused controls tests |
| pending | Reset nested state inside compacted regions | `OpenCodeControlViewModel` detail expansion state | Reopening a compacted region starts nested `Working` and completed tool/details collapsed | Focused controls tests |
| pending | Keep recall content virtual/local to the expanded row | `OpenCodeControlViewModel` projection/appending path | Recalled archived messages render inside the expanded compacted disclosure, not as appended transcript messages | Focused controls tests |
| pending | Remove eager local compacted archive detail | `OpenCodeControlViewModel` compaction summary part/render cache/tests | Collapsed `Compacted` rows no longer embed full archive message lists; archive detail is loaded row-locally from runtime recall or fails closed | Focused controls/runtime fake-server tests |
| pending | Project compaction event as its own `Compaction` row | `OpenCodeControlViewModel`, `OpenCodeControl.axaml` | The actual runtime compaction marker/user message and assistant summary response render as one collapsed event row below compacted archive rows | Focused controls tests |
| pending | Start first autocompacted transcript with `Compacted` | `OpenCodeControlViewModel` projection | When the prompt belongs to compacted-away context, no separate prompt group remains above the first `Compacted` row | Focused controls tests |
| pending | Place original prompt after `Compaction` only as facts require | `OpenCodeControlViewModel` projection | Existing replay prompt is used if OpenCode provides it; otherwise a control-only display prompt appears after `Compaction` only when authoritative facts identify it safely | Focused controls tests based on discovered behavior |
| pending | Preserve message-level boundaries | `OpenCodeControlViewModel`, tests | Tests prove compaction marker/user and assistant summary messages are grouped whole, not split, duplicated, or fabricated | Focused controls tests |
| pending | Inline recall loading/error states | `OpenCodeControlViewModel`, `OpenCodeControl.axaml` | Loading/failure/unavailable states are row-scoped and concise | Focused controls tests |
| pending | Add inline recall retry | `OpenCodeControlViewModel`, `OpenCodeControl.axaml.cs`, `OpenCodeControl.axaml` | Recall failure keeps the `Compacted` row expanded with a concise error and retry action; stale async recall results are ignored after row switch/close | Focused controls async/race tests |
| pending | Restyle reasoning trace as a dense disclosure row | `OpenCodeControl.axaml`, view-model block state if needed | Reasoning trace is a one-line dropdown like tools, expands to an output-bubble-consistent text region, and exposes a copy button under the text | Focused controls tests/snapshot assertions |
| completed | Resolve local-detail versus archived-recall source policy | plan/user discussion, then `OpenCodeControlViewModel` if implemented | Direction is locked: remove eager local archive detail and use runtime recall for expanded archive content; fail closed when recall is unavailable or insufficient | Plan checkpoint plus future tests for chosen policy |
| pending | Update contract docs | `docs/reference/control-contract.md`, maybe `docs/architecture/current-state.md` | Docs describe expand-triggered recall, single-open compacted region, nested reset semantics, `Compacted -> Compaction -> Working -> final output` projection, and dense reasoning-trace disclosure styling | Docs review |
| pending | Update plan/index only if this becomes active routing authority | `plans/README.md` | Plan routing points here only after implementation starts or user wants it as current authority | Docs review |

## Acceptance Ledger

| Requested outcome | State | Evidence needed before completion |
| --- | --- | --- |
| New plan MD exists | in progress | This file is added under `plans/` |
| No implementation started | in progress | No product/test/docs behavior files are changed in this planning-only pass |
| Compaction UX direction recorded | in progress | User direction and proposed semantics are captured above |
| Reasoning trace UI direction recorded | in progress | Dense one-line disclosure plus output-bubble-consistent expanded text/copy behavior is captured above |
| Clarification answers recorded | in progress | This checkpoint captures prior-event absorption, collapsed/reset `Compaction`, original-message detail, immediate archive discard, lazy hydration meaning, display-only prompt labeling, inline retry, normal reasoning copy, muted reasoning bubble, reasoning expansion persistence, and plan-only next scope |
| Local detail versus recall source policy resolved | complete | Direction is remove local eager archive detail, use runtime recall for expanded detail, fail closed when unavailable/insufficient, and do not block 95% implementation on manual provider QA |
| Original prompt replay behavior resolved | pending | Future implementation must inspect OpenCode route/source/test facts before deciding whether a display-only prompt is needed |
| Future implementation scope is bounded | in progress | Checklist and non-goals are captured above |
| Manual blocker/bypass state is explicit | in progress | Ledger below is clear after local-detail policy resolution |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Validation Plan

- Planning-only pass: verify git worktree state and inspect the added plan diff.
- Future implementation: first inspect/record OpenCode compaction prompt replay behavior before projection changes.
- Future implementation: inspect/record `compacted_range` source/contract data sufficiency before deleting the eager local archive-detail path.
- Future implementation: run focused `OpenCodeAvalonia.Controls.Tests` cases covering compaction expansion, single-open behavior, recall loading/error/retry states, stale async recall results, nested reset semantics, original prompt placement, and reasoning trace disclosure/copy layout.
- Future implementation: use fake-server/runtime tests for row-local recall wiring; reserve user manual QA for live provider acceptance after implementation.
- Future implementation: run the fast gated suite with `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` unless a narrower accepted validation scope is explicitly recorded.

## Completion Notes

- This plan intentionally does not implement the compaction behavior.
- This plan intentionally does not update runtime sidecar artifacts.
- This plan records the product direction that future implementation should follow.
- This plan intentionally leaves original prompt placement behind an OpenCode behavior discovery gate because the implementation should follow actual route/source facts instead of guessing.
- This plan locks the direction to remove the eager local compacted archive-detail projection/cache and use runtime recall for expanded archive detail, with fail-closed behavior when recall is unavailable or insufficient.
