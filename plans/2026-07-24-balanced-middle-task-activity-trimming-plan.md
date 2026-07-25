# Balanced-Middle Task Activity Trimming Plan

Date: 2026-07-24

Task ID: `TASK-ACTIVITY-BALANCED-TRIM-2026-07-24`

Status: **implementation paused after source-only candidate review; human allocation-priority decision recorded; candidate revision and validation pending**

Baseline: retained task worktree `/home/operator/source/repos/worktrees/task-row-inline-middle-trim`, branch `ai/task-row-inline-middle-trim`, commit `543f98dcc823f2506f951f07955358b9ddbaddc4`.

Authority: the user-requested balanced-middle visual behavior, current repository policy, and current controlled callers. This plan is an execution record, not independent scope authority. It follows the completed inline-status and responsive activity-summary repair at the baseline above; it does not reopen that repair.

Decision update (2026-07-25): prioritize measured visual balance and usable residual width over nested endpoint retention. For the same source text, shaping context, and exact available width, output must be deterministic. As width changes, the selected complete beginning or ending clusters may be replaced at discrete thresholds to produce a better-balanced, space-efficient result; the allocator must not depend on resize history or retain cross-width state.

## Outcome

Replace the task activity/detail line's fixed-prefix `PrefixCharacterEllipsis` policy with one reusable Controls-internal balanced-middle trimming policy modeled on Avalonia 12.0.1's native text-collapsing pipeline.

The required visible behavior is:

1. Show the complete activity text unchanged whenever it fits.
2. On overflow, show exactly one inline U+2026 ellipsis between complete retained beginning and ending shaping clusters.
3. Allocate approximately equal measured visual width to the retained beginning and ending, then spend residual measured capacity only on another complete cluster.
4. Keep the ellipsis visually centered and contiguous with both retained runs as ordinary inline typography. Unavoidable discrete-glyph slack belongs at the outside edges, not beside the ellipsis.
5. Produce deterministic output at each exact width, permit endpoint-cluster substitution while rebalancing across widths, and restore the full source at the fit threshold.
6. Preserve one semantic/native text surface with no duplicate or overlay text, partial glyph clipping, arbitrary visible character cap, or width-driven view-model rewriting.

## Current Problem

The current activity line correctly fills the available post-marker width and uses Avalonia layout-driven trimming, but `TextTrimming.PrefixCharacterEllipsis` preserves a fixed small prefix before spending the remaining measured width on the suffix. Avalonia 12.0.1 defines that policy with an eight-UTF-16-unit prefix. The activity grammar prefix, such as `↳ Read:`, consumes most of that allowance, so the ellipsis appears near the beginning rather than near the visual middle.

The complete source, tooltip, automation help, one-line density, and responsive layout are already correct. This plan changes only the collapse-selection policy.

## Scope And Locked Contracts

### In scope

- One Controls-internal reusable balanced-middle `TextTrimming` policy.
- The existing task activity/detail `TextBlock` in the shared tool transcript template.
- Focused text-formatting, control-layout, accessibility, input, snapshot, and regression proof.
- Current transcript-projection wording after implementation.

### Locked behavior

- The first-line task/tool status remains inline through `Tool.Header`.
- `OpenCodeTaskActivitySummaryProjection.FormatSummaryLine(...)`, `OpenCodeToolPresentation.SecondaryText`, and `ActivitySummaryText` continue carrying complete normalized source text.
- The activity line remains a single nonfocusable text surface inside the existing focusable disclosure button.
- The complete activity tooltip, button tooltip, automation name/help, pointer behavior, Enter/Space behavior, focus, expansion state, typography, brush, spacing, and row count remain unchanged.
- Top-level, expanded `Working`, and compaction-recall task rows continue sharing one template and one implementation.
- The 4,096 UTF-16 source-inspection safeguard and independent ToolName, presentation-facts, body, and automation-help bounds remain unchanged.
- Avalonia Developer Tools remain prohibited.

### Explicit exclusions

- Other `CharacterEllipsis` callers.
- Generic path trimming or application-wide trimming replacement.
- Runtime or Core text/protocol changes.
- A public host-configurable trimming API.
- Three-column prefix/ellipsis/suffix composition.
- Duplicate or overlaid `TextBlock`s.
- Pre-truncated view-model strings or `SizeChanged` string rewriting.
- Custom `DrawingContext` glyph rendering.
- Partial clipping, fades, horizontal scrolling, wrapping, or extra “show more” interaction.
- New chrome, rows, icons, focus targets, gestures, or sample-host workarounds.
- Broad RTL or formal accessibility certification beyond focused correctness of this controlled text surface.

## Avalonia 12.0.1 API And Source Evidence

The preferred route uses Avalonia's intended public extension seam rather than reproducing a second layout engine.

| Surface | Visibility | Planning conclusion |
| --- | --- | --- |
| `TextTrimming` | public abstract | Own the reusable collapse policy here. |
| `TextBlock.TextTrimming` | public styled property | Apply the custom policy directly to the existing `TextBlock`. |
| `TextTrimming.CreateCollapsingProperties(TextCollapsingCreateInfo)` | public abstract | Receives current collapsing width, default run properties, and flow direction. |
| `TextCollapsingProperties` | public abstract | Owns width, symbol, flow direction, and `Collapse(TextLine)`. |
| `TextLine.Collapse(...)` | public abstract | Integrates custom collapsing with the native line pipeline. |
| `TextLayout` | public | Requests collapsing only when the line overflows and recreates properties from the current measured width. No resize handler is needed. |
| `TextFormatter.CreateSymbol(...)` | public | Shape the standard ellipsis with the current run properties. |
| `ShapedTextRun.TryMeasureCharacters(...)` | public | Supplies measured leading-fit evidence. |
| `ShapedBuffer.Split(...)` | public | Supplies cluster-aware split support for viability characterization. |
| `TextLeadingPrefixCharacterEllipsis` | public | Reference/delegation candidate for contiguous prefix/ellipsis/suffix construction after choosing a measured prefix boundary. |
| `TextTrailingCharacterEllipsis` and `TextPathSegmentEllipsis` | public | Reference implementations only; their selection policies do not satisfy this requirement. |
| Backward-measure convenience, logical-run enumeration, multi-run split helpers, and `TextLineImpl` finalization | internal in relevant paths | Exact mixed-BiDi and fallback-font/multi-run behavior must pass a public-seam viability gate before the design is frozen. |

Official Avalonia tag `12.0.1` source for `TextTrimming`, `TextLayout`, `TextCollapsingProperties`, `TextLeadingPrefixCharacterEllipsis`, `TextPathSegmentEllipsis`, `ShapedTextRun`, `ShapedBuffer`, `TextLineImpl`, `TextBlock`, and `TextBlockAutomationPeer` is the implementation reference.

The public attachment seam is verified. Public sufficiency for the exact balanced algorithm across mixed-BiDi and multi-run fallback text remains a deterministic implementation proof obligation, not a planning assumption.

## UI Affordance Precedent Brief

### External precedent

- Apple middle truncation and .NET MAUI `MiddleTruncation` establish the semantic convention of preserving identifying content from both ends in one line.
- Avalonia's built-in trailing, leading-prefix, and path-segment policies establish native inline collapse, shaped ellipsis, complete-line fit behavior, and responsive width handling.
- These precedents support one inline middle omission marker; they do not authorize fixed character allocation or duplicate layout.

### Local precedent and ownership

- `ToolDetailToggleButton` owns one `Auto,*`, two-row disclosure layout.
- Column 0 remains the fixed disclosure marker.
- Column 1 row 0 remains the combined first-line header.
- Column 1 row 1 remains the optional, nonfocusable, `NoWrap` activity text using the complete post-marker width.
- The parent button remains the sole pointer, keyboard, focus, and automation interaction owner.
- `OpenCodeAvalonia.Controls` owns the visual policy. Core, Runtime, hosts, and samples do not.

### Width semantics

- **Full fit:** render the original line with no ellipsis.
- **First overflow:** render exactly one inline U+2026 between legal retained endpoint clusters.
- **Responsive overflow:** choose endpoint sets whose measured visual widths are approximately balanced; add complete clusters as room grows.
- **Deterministic rebalancing:** the same source, shaping context, and exact width produce the same output. Width changes may replace previously retained endpoint clusters to improve measured balance and residual use; nested retention is not required.
- **Ellipsis-only range:** when the ellipsis fits but one complete cluster from each endpoint does not, render only the ellipsis.
- **Below ellipsis width:** render no partial symbol or glyph.
- **Restored fit:** return the complete original line at the measured fit threshold.

“Approximately balanced” means measured half-budget allocation plus complete-cluster residual fill. Selection at each exact width prioritizes filling both measured endpoint budgets and then uses remaining capacity only with complete clusters. Exact ties must resolve deterministically without resize-history state. This does not introduce a numerical tolerance, character count, or fixed width threshold.

### Accessibility and interaction

- Keep complete source text bound to the visual owner; collapse only the rendered line.
- Keep complete child and button tooltips.
- Keep the existing button automation name/help and one text owner; do not expose duplicate prefix/suffix automation leaves.
- Add no focus target or alternative pointer/keyboard path.
- Pass inherited flow direction and current run properties through the native pipeline.
- Derive measurements from Avalonia DIPs and shaped font metrics; do not cache pixel thresholds or assume one font/theme/scale.

### Rejected affordances

- Current fixed-prefix `PrefixCharacterEllipsis`.
- Equal character counts instead of measured visual widths.
- Three columns, duplicate text, overlays, or visibility switching.
- Path-segment semantics for heterogeneous activity prose.
- Fade/clip or partially rendered glyphs.
- Additional disclosure or “show more” UI.
- New iconography; no icon candidate applies. The only omission symbol remains native U+2026.

Manual visual status: **not run** during planning.

## Design

### DC1 — Preferred public collapsing policy

Add a stateless Controls-internal `TextTrimming` policy whose `CreateCollapsingProperties(...)` captures only current Avalonia create information. Its `TextCollapsingProperties.Collapse(TextLine)` implementation will:

1. Shape one ellipsis using current run properties.
2. Reserve its measured width.
3. Allocate the remaining measured width approximately equally to the logical source beginning and end.
4. Select legal complete cluster boundaries from measured run data.
5. Spend residual capacity only when another complete endpoint cluster fits.
6. Select the best deterministic admissible endpoint pair independently at each exact width; permit complete endpoint clusters to be replaced across width thresholds when that improves measured balance and residual use.
7. Prefer delegation to Avalonia's public leading-prefix collapse construction after dynamically selecting the measured prefix boundary, where characterization proves that route preserves logical order, suffix selection, clusters, and flow direction.
8. Return logical-order runs and let Avalonia perform native line finalization and visual ordering.

The policy remains internal and reusable but is initially assigned only to the task activity line.

### DC1 viability gate

Before completing the implementation, a production-shaped compile/headless gate must prove that public APIs alone satisfy:

- complete full-fit output;
- one balanced inline ellipsis on overflow;
- legal cluster boundaries for combining text, surrogate pairs, emoji/ZWJ sequences, variation selectors, ligatures, and fallback-font runs;
- LTR, inherited RTL, and mixed-BiDi logical endpoint retention and visual ordering;
- multi-run suffix selection;
- current-width responsiveness, same-width determinism, and permitted endpoint substitution during rebalancing;
- ellipsis-only and below-symbol widths.

If a required case needs inaccessible formatter internals, copied broad formatter machinery, pre-applied visual ordering, or partial clipping, stop DC1 and record the exact failed case and API limitation.

### DC2 — Conditional narrow fallback

DC2 is not coequal and is inactive unless the DC1 gate fails with exact evidence.

The minimum fallback is one internal activity `TextBlock` subclass using protected `CreateTextLayout(...)` and public `TextLayout` to produce one measured synthetic `prefix + ellipsis + suffix` layout while preserving complete base `Text`, tooltip, and automation semantics.

DC2 must not introduce custom drawing, duplicate text controls, view-model truncation, a resize handler, a public API, or silent degraded behavior. The implementation ledger must record why DC1 failed and which fallback proof closes that failure.

## End-To-End Mechanism And Sibling Inventory

| Edge or instance | Planned disposition |
| --- | --- |
| Runtime/Core activity producer and normalization | preserve; regression proof only |
| `OpenCodeTaskActivitySummaryProjection.FormatSummaryLine(...)` | preserve complete formatted line |
| `OpenCodeToolPresentation.SecondaryText` | preserve complete presentation value |
| `ActivitySummaryText` | preserve complete bound value |
| Existing activity `TextBlock` | replace only its trimming policy; use DC2 type only after the gate |
| Task tool-title activity | adopt balanced policy |
| Retry activity | same shared slot and policy |
| Tool-call-count/final duration summaries | same slot; remain complete when fitting |
| Top-level task rows | covered by shared template |
| Nested `Working` and compaction-recall task rows | covered by shared template |
| Rows without activity | remain one line with no empty row |
| First-line header | retain `CharacterEllipsis` and inline status behavior |
| Tooltips and automation | retain complete values |
| Pointer/keyboard/focus/expansion | unchanged |
| DebugHost and Zellij SampleHost | no-edit consumers |
| `control-tool-projection` snapshot | add a genuinely overflowing, cluster-sensitive fixture during implementation |
| Other production `PrefixCharacterEllipsis` callers | none found |
| Other trimming callers | different requirements; excluded |

Sibling closure is complete for the current mechanism. Any broader adoption requires a separately promoted controlled caller with the same exact requirement.

## Implementation Phases

### Phase 0 — Preflight and baseline

- Verify the retained worktree, branch, clean status, base/tip identities, and exclusive ownership.
- Re-read current source, tests, docs, Avalonia package version, and the official 12.0.1 source surfaces named above.
- Preserve the completed baseline behavior and existing commits; do not amend them.

### Phase 1 — Public-seam viability

- Add the minimum production-shaped DC1 policy and focused headless characterization.
- Prove the complete viability-gate matrix before expanding implementation.
- Record one gate result: DC1 accepted, or DC1 rejected with exact evidence and DC2 activated.

### Phase 2 — Accepted text-formatting owner

- Complete only the accepted internal owner.
- Keep data and interaction owners unchanged.
- Remove exploratory code from any rejected route rather than retaining parallel strategies.

### Phase 3 — Controlled caller

- Replace `PrefixCharacterEllipsis` only on the task activity line.
- Preserve binding, tooltip, font, brush, `NoWrap`, visibility, grid placement, density, and surrounding button.
- Confirm all shared top-level and nested consumers receive the behavior through the one template.

### Phase 4 — Proof, snapshots, and current docs

- Add focused formatting and control-layout proof.
- Update normal and narrow `control-tool-projection` snapshots with a cluster-sensitive overflow fixture.
- Update `docs/reference/transcript-projection.md` to replace fixed-prefix wording with measured balanced-middle behavior and tiny-width semantics.
- Update `docs/architecture/current-state.md` only if the behavior remains material dashboard truth after implementation.
- Update `docs/reference/control-contract.md` only if its current public behavior wording needs correction; do not add a new public API promise.

### Phase 5 — Validation and handoff

- Run focused proof, canonical fast tests, the exact `Risk=TranscriptRendering` slow group, and the documented snapshot route.
- Inspect the final changed-file set, diff, conflict markers, generated artifacts, secrets, and complete outgoing branch range.
- Create normal task-scoped commits without amend or push.
- Record the chosen route, exact validation, manual visual status, docs state, commit identity, cleanliness, and remaining blockers.

## Acceptance And Proof Matrix

| Acceptance | Required proof |
| --- | --- |
| Complete full-fit text | Direct policy test and real `TextBlock` headless layout at/above fit width |
| Exactly one centered ellipsis on overflow | Collapsed run/text inspection plus narrow visual snapshot |
| Measured visual balance | Proportional-font wide/narrow-glyph fixture; compare retained measured widths, not character counts |
| Contiguous inline output | Assert one text owner, one ellipsis, no overlay/columns, and no artificial center gap/overlap in snapshot inspection |
| Cluster safety | Combining marks, surrogate pairs, emoji/ZWJ, variation selectors, ligatures, and fallback-font boundaries |
| Responsive rebalancing | Repeated exact-width results proving determinism, ordered widths proving permitted endpoint substitution without partial clusters, and full restoration |
| Tiny-width safety | Below-symbol, symbol-only, and first-two-endpoint-clusters boundaries |
| Flow correctness | LTR, inherited RTL, and mixed-BiDi characterization through native visual finalization |
| Complete assistive source | Full tooltip and existing automation-help/name assertions |
| Interaction stability | Existing pointer, Enter/Space, focus, and expansion tests |
| Shared consumers | Top-level plus representative nested `Working`/compaction render proof |
| Existing limits | Regression proof for 4,096 source safeguard and independent ToolName/facts/body/help bounds |

## Test And Validation Plan

### Focused automated proof

- Full fit, first overflow, narrow, intermediate, near-fit, exact-fit, and wide widths.
- Repeated identical-width measurements proving stable output, plus pixel-by-pixel width sweeps proving deterministic rebalancing without resize-history state.
- Current proportional UI-font chain and one monospace family.
- A wide/narrow-glyph fixture proving measured allocation.
- Combining marks, surrogate-pair emoji, ZWJ emoji, variation selectors, ligatures, and fallback-font boundaries.
- LTR activity grammar with RTL title content and inherited RTL characterization.
- One activity visual owner; complete tooltip and automation text.
- Unchanged first-line header, disclosure marker, pointer, keyboard, focus, expansion, and row density.
- Top-level and nested shared-template consumers.

### Planned commands

All remain **not run** for the current unvalidated source candidate unless later QA records otherwise.

```bash
dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "<focused balanced-middle tests>" -m:1
dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1
bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptRendering"
```

Run the UI snapshot route documented by `docs/playbooks/ui-snapshot-vision.md`, including `control-tool-projection` at representative normal and narrow widths.

Manual visual validation should inspect slow width changes across the fit threshold, proportional and monospace fonts, default and host-overridden font/brush resources, and available rendering scales. Its current status is **not run**.

Docs/diff hygiene:

```bash
git diff --check
rg "^(<<<<<<<|=======|>>>>>>>)" AGENTS.md README.md docs plans samples -g "*.md"
rg "PrefixCharacterEllipsis|balanced-middle|balanced middle" docs plans src tests -g "*.md" -g "*.cs" -g "*.axaml"
```

## Commit And Handoff Plan

- Continue only in the retained task worktree after fresh preflight and exclusive ownership proof.
- Preserve existing commits `e8dad3b2` and `543f98dc`; do not amend or rewrite them.
- Commit the plan/routing artifacts separately from later implementation where practical.
- Commit production, tests, and current docs only after required final proof.
- Keep snapshot/build artifacts ignored and uncommitted.
- Do not push, merge, synchronize the protected root, or clean up without separate authorization.

## Done Ledger

- [x] D01 — Verify the retained planning worktree, branch, baseline, cleanliness, and filename availability.
- [x] D02 — Complete read-only Avalonia API/source and local mechanism synthesis.
- [x] D03 — Complete the UI Affordance Precedent Brief.
- [x] D04 — Write this dated plan and add current plan routing.
- [x] D05 — Run docs-only diff/conflict/routing checks and commit the plan artifact.
- [x] D06 — Re-establish implementation ownership and baseline before product edits.
- [ ] D07 — Complete the DC1 public-seam viability gate.
- [ ] D08 — Record the DC1 result and activate DC2 only after exact failure evidence.
- [ ] D09 — Implement the one accepted internal balanced-middle owner.
- [ ] D10 — Replace only the shared task activity caller.
- [ ] D11 — Prove full-fit, overflow, balance, responsiveness, tiny widths, and cluster safety.
- [ ] D12 — Prove LTR, RTL, mixed-BiDi, and fallback-font/multi-run behavior.
- [ ] D13 — Prove complete tooltip/automation source and unchanged input/focus/expansion behavior.
- [ ] D14 — Prove shared top-level/nested consumers and existing independent limits.
- [ ] D15 — Update and inspect `control-tool-projection` snapshots.
- [ ] D16 — Run focused, canonical fast, exact slow-risk, snapshot, and hygiene validation.
- [ ] D17 — Update current transcript docs justified by the final implementation.
- [ ] D18 — Commit the validated implementation and record final handoff state.
- [ ] D19 — Reconcile decisions, blockers, bypasses, unknowns, and expansion options.
- [x] D20 — Record the human decision to prioritize measured balance and residual use while permitting deterministic endpoint substitution across widths.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why the agent cannot supply it | Bypass/fallback | Confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Allocation priority conflict | Measured balance, residual use, and nested endpoint retention cannot all be guaranteed for arbitrary shaped-cluster widths | Choose which behavior has priority | The three requirements are jointly incompatible for a stateless deterministic allocator | Prioritize measured balance and residual use; permit deterministic endpoint substitution across widths | Confirmed by user on 2026-07-25 | Resolved | Revise the existing source candidate to the selected objective, then run the DC1 viability and QA proof |

Manual blocker and bypass ledger: **clear; the allocation-priority decision is resolved**.

## Decisions For Review

1. Adopt DC1 as the preferred public native-collapse route.
2. Admit DC2 only after an evidence-backed DC1 public-seam failure.
3. At physically tiny widths, show no partial symbol below ellipsis width, ellipsis only when it alone fits, and both endpoints only when one complete cluster from each side fits.
4. Define approximate balance by measured half-budget allocation plus complete-cluster residual fill, with no numerical tolerance or character threshold.
5. Require LTR, RTL, mixed-BiDi, fallback-font, and multi-run proof before declaring DC1 viable.
6. Keep broader trimming adoption out of scope.
7. Prioritize measured visual balance and usable residual width over nested endpoint retention. Require deterministic output for the same source, shaping context, and exact width; permit complete endpoint substitution at width thresholds without resize-history state.

## Human Decisions

Resolved on 2026-07-25: the user selected measured balance and residual use with deterministic endpoint substitution across widths. Nested endpoint retention is not required. Further human review is required only if an implementation owner proposes narrower cluster/BiDi behavior, different tiny-width semantics, resize-history state, copied broad formatter internals, or broader caller adoption.

## Blockers And Unknowns

- Blockers: **none after the allocation-priority decision**.
- Current candidate gap: the unvalidated source-only candidate still uses a nested lower-width-first progression and must be revised to the selected per-width balanced objective before QA.
- Unknown: whether Avalonia 12.0.1's public run APIs are sufficient for exact balanced suffix/logical-order behavior across mixed-BiDi and multi-run fallback-font lines. Phase 1 resolves this deterministically.
- Product validation: **not run** for the current source candidate; this decision-record update does not continue implementation or validation.

## Expansion Options

None currently. A broader caller may adopt the internal policy only after separate current evidence demonstrates the same balanced-middle requirement.
