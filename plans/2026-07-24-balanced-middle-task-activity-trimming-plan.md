# Balanced-Middle Task Activity Trimming Plan

Date: 2026-07-24

Task ID: `TASK-ACTIVITY-BALANCED-TRIM-2026-07-24`

Status: **QA completion freshness cycle is closed on current-authority integrated product/proof anchor `2c82b218958f35935d4d8b0c3265dadc3f4d892e`; the containing additive evidence closeout changes only current documentation**

Baseline: retained task worktree `/home/operator/source/repos/worktrees/task-row-inline-middle-trim`, branch `ai/task-row-inline-middle-trim`. The prior frozen validated implementation/proof anchor is `b5345d8ae5563c5e41d303fe9067860570a5496a`, whose containing plan-only closeout is `dd6ae575197a96d98b70bca7e78d8ae7b2903548`. Current-authority merge `2c82b218958f35935d4d8b0c3265dadc3f4d892e` integrates fetched `origin/dev` repair `9e088d675cf06ab089f2212447453d1cb3f6c1aa` over merge base `26fb0c13e9e02f2914c7feb92e50bdd394072182` without conflict. The incoming repair preserves Controls and adds physical-only selected-region convergence plus containing-message replay/continuation marker identity. The exact identity and post-commit cleanliness of the containing documentation successor are reported by Git history and the coordinator final response, not embedded in this plan.

Authority: the user-requested balanced-middle visual behavior, the current accessibility status-reservation contract, current repository policy, and current controlled callers. This plan is an execution record, not independent scope authority. QA attempt 2 directly repairs the shared row-0 status layout because current authority requires complete literal statuses at narrow width.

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
- The shared row-0 `Auto,*,Auto` body/status layout required by current accessibility acceptance.
- Current transcript-projection, control-contract, current-state, test-selection, and snapshot-playbook wording after implementation.

### Locked behavior

- The first-line task/tool status remains inline in the same disclosure Button, with `Tool.BodyText` in the trimming stretch slot and complete `Tool.StatusText` in the reserved non-trimming slot.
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

- `ToolDetailToggleButton` owns one `Auto,*,Auto`, two-row disclosure layout.
- Column 0 remains the fixed disclosure marker.
- Column 1 row 0 is the bounded `NoWrap`/`CharacterEllipsis` body.
- Column 2 row 0 is the complete `NoWrap`/non-trimming literal status.
- Row 1 starts in column 1 and spans columns 1-2 so the optional nonfocusable activity text keeps the complete post-marker width.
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
| First-line body/status | use the shared `Auto,*,Auto` row: body `CharacterEllipsis`, complete non-trimming status |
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

Trace aliases for the current request:

| ID | Current acceptance |
| --- | --- |
| A1 | Full fitting activity source renders unchanged. |
| A2 | Overflow renders exactly one inline U+2026 between complete logical endpoint clusters. |
| A3 | Endpoint selection follows measured half-budget balance and residual use rather than character counts. |
| A4 | Exact width is deterministic and width changes may substitute endpoints without resize-history state. |
| A5 | Tiny widths preserve below-symbol, symbol-only, and first-two-endpoint-cluster semantics without partial glyphs. |
| A6 | Combining, surrogate, ZWJ/default-ignorable, variation, ligature, distinct-typeface/multi-run, inherited RTL, and mixed-BiDi seams receive executable proof. |
| A7 | Producer → `FormatSummaryLine` → `SecondaryText` → `ActivitySummaryText` → shared row-1 owner remains complete and covers top-level, Working, compaction, retry/count/duration/final summaries. |
| A8 | One native text surface and one disclosure Button preserve density, tooltips, automation, focus, pointer, Enter/Space, expansion, details/actions, and navigation. |
| A9 | The same shared template reserves a non-trimming literal status slot for Pending/Running/Completed/Error while body text trims first; row-1 spans the full post-marker width. |
| A10 | Current docs, snapshots, artifacts, exact failures, broad validation, diff/range hygiene, and local handoff truth are reconciled without Developer Tools, host/sample workarounds, or unapproved assets. |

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

### Pre-merge QA validation record (2026-07-25)

This evidence applies to feature commit `16d12217058485510e07ef673c4d8b09fa620bbc`. It established the accepted mechanism but became stale for final acceptance when merge `15cb0feed46f0064b4da7571571b162cee1c26af` incorporated test-suite reliability and test-file changes. It was not disproved and did not count as a QA strategy failure.

DC1 is accepted. Avalonia 12.0.1 public collapse APIs compiled and passed full-fit, overflow, objective-order, exact-width determinism, endpoint substitution, tiny-width, cluster, fallback/multi-run, inherited RTL, mixed-BiDi, and native finalization proof. DC2 remains inactive; no inaccessible-public-seam failure was found.

Pre-merge commands and outcomes:

- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~BalancedMiddle|FullyQualifiedName~ToolRowUsesInlineHeaderAndResponsiveMiddleEllipsisWithoutChangingExpansionSemantics" -m:1`: **passed**, 6/6.
- Shared top-level/Working/compaction/activity regression filter: **passed**, 4/4. Its exact historical shell string is not retained in the durable evidence, so this record does not reconstruct it.
- `dotnet build OpenCodeAvalonia.sln -m:1`: **passed**, 0 warnings/errors in 14.76s.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: **passed**, 2,398 passed and 8 existing platform skips.
- `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptRendering"`: **passed**, current `linux-x64` sidecar provision/build passed and Controls slow group passed 105/105 in 16s.
- `dotnet run --project tools/OpenCodeAvalonia.UiSnapshots -- --out .ui-snapshots --only control-tool-projection --sizes 900x700,360x700`: generation **passed** after fixture compile repair; manifest/gallery and both PNGs were inspected and visual review **passed**. Artifacts remain ignored under `.ui-snapshots/run-local/`.

Initial failure and repair evidence:

- The first focused run found one test-source character-literal compile error; the literals were repaired before executable proof.
- The first executable focused run exposed a real mixed fallback/ZWJ seam plus two test-width assumptions. Production now groups complete text elements across shaped runs and preserves zero-glyph/default-ignorable run content; the three exact failing tests then passed individually.
- The first snapshot run found fixture visibility/character-literal compile errors; the fixture was repaired and the exact snapshot command passed.
- The first proportional substitution fixture used the headless mock font whose glyph advances were uniformly one em; it was replaced with native variable-size shaped runs so the public collapse path exercises a real measured non-nested endpoint substitution. Its exact test and final focused group passed.

Headless/manual status:

- Headless deterministic interaction/accessibility and snapshot visual inspection: **passed**.
- Interactive Windows/manual live UI, host font override sweep, and rendering-scale sweep: **not run**; they are operator-owned and were not required as a substitute for the authorized headless proof. No Windows interop was attempted.

### Post-merge QA revalidation record (2026-07-25)

Merge `15cb0feed46f0064b4da7571571b162cee1c26af` was revalidated on the exact merged tree after integrating `origin/dev` parent `26fb0c13e9e02f2914c7feb92e50bdd394072182`. The merge preserved every feature file. The sole same-file overlap was `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptProjection.cs`; incoming changes only added `Speed=Slow` and `Risk=TranscriptRendering` traits to the unrelated `ReplayStableOwnerAloneSurvivesLiveReconciliationAndPresentationSnapshotRoundTrip` test. No feature source, acceptance behavior, or focused test was altered by merge resolution.

Current canonical commands and exact outcomes:

- `bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~BalancedMiddle|FullyQualifiedName~ToolRowUsesInlineHeaderAndResponsiveMiddleEllipsisWithoutChangingExpansionSemantics"`: **passed**, 6/6, 0 skipped, 35.06s wall time. This covers every exact feature test that failed during the earlier QA cycle; merged HEAD produced no new focused failure.
- `bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~TranscriptTaskReplacementShowsLiveChildActivitySummaryWithoutStandaloneRows|FullyQualifiedName~ToolActivityNarrowSyncUpdatesTaskReplacementNestedInWorkingRow|FullyQualifiedName~RepeatedCompactionRendersPredecessorNestedAndNewestSummaryTopLevelExactlyOnce|FullyQualifiedName~TaskActivitySummaryChangeUpdatesOnlyOwningTranscriptTaskRowAfterInputYield"`: **passed**, 4/4, 0 skipped, 10.58s wall time.
- `dotnet build OpenCodeAvalonia.sln -m:1`: **passed**, 0 warnings/errors, 4.45s wall time.
- `bash scripts/run-fast-tests.sh`: **passed** through the canonical 8-minute whole-route and renewed 90-second per-test supervision, 2,409 passed and 8 existing platform skips, 155.88s wall time.
- `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptRendering"`: **passed**, verified current `linux-x64` app-local sidecar provisioning/build and 106/106 Controls tests, 0 skipped, 31.06s wall time.
- `dotnet run --project tools/OpenCodeAvalonia.UiSnapshots -- --out .ui-snapshots --only control-tool-projection --sizes 900x700,360x700`: generation **passed** in 3.59s. Manifest/gallery inspection **passed**; both entries were `captured` with `open-state-observed`. The balanced activity line visibly passed at both sizes. The 360-DIP image also exposed that the then-current combined header could trim literal status text, contradicting the already-current accessibility contract; QA attempt 2 repairs that shared row-0 defect directly.

Freshness and artifact status:

- These executable results supersede the stale pre-merge acceptance evidence and apply to merged candidate `15cb0feed46f0064b4da7571571b162cee1c26af`. QA attempt 2 later superseded this candidate with frozen validated implementation/proof anchor `b5345d8ae5563c5e41d303fe9067860570a5496a`.
- Interactive Windows/manual live UI remains **not run** and operator-owned. No Windows interop or interactive app launch was attempted.
- Ignored `.ui-snapshots/run-local/`, `artifacts/opencode-sidecars/dev/`, and normal `bin/`/`obj/` outputs are classified validation artifacts and remain untracked. Ignored test-project `TestResults/` trees are present and contain empty per-run directories; no retained `.trx` is claimed or demonstrated. Raw TRX retention is not a separate acceptance requirement, and artifact cleanup is not authorized. No unexplained artifact was found.
- Outgoing-range whitespace, conflict, stale wording, prohibited Developer Tools, secret-signature, gitlink, and generated-artifact hygiene passed after the routing correction. The broad conflict scan match in `OpenCodeMarkdownRendererTests.cs` is the intentional `==============` Setext-heading fixture, not a conflict marker. Historical policy documents mention prohibited Developer Tools only as rejected/superseded history; production, sample, and tool code/project scans are clear.
- That post-merge pass found no row-1 balanced-trimming defect, but its conclusion about row-0 status visibility was superseded when current accessibility authority was reconciled in QA attempt 2.

### QA completion attempt 2 repair record (2026-07-25)

This record supersedes the completion claims above where the reconciled gap inventory and current accessibility authority disproved them. Attempt 2 started from `fc914b1aa52c468a453addc307dd930cd0fc9e38` and closed on frozen validated implementation/proof anchor `b5345d8ae5563c5e41d303fe9067860570a5496a`. The A1–A10/G1–G3 product implementation, test, snapshot, and current product-documentation proof is complete at that anchor; this containing additive plan-only successor reconciles only the durable closeout record and changes no product, build, test, runtime, or snapshot input. Git history and the coordinator final response report the successor's exact identity and post-commit cleanliness.

The plan-only closeout uses QA strategy generation 2, logical attempt 1, with zero within-generation failures. Two lifetime counted failures remain preserved. QA root-cause barrier 1 selected this one-file state-model repair; no counter is reset or independently incremented by this closeout.

Gap disposition:

- **G1 proof portability/strength: complete through split proof.** The isolated Skia project references test-only `Avalonia.Fonts.Inter` 12.0.1, configures `.WithInterFont()`, and uses `fonts:Inter#Inter`. Package-controlled real Inter shaping independently proves exhaustive objective ranking, zero-glyph/default-ignorable content, Regular/Bold distinct-typeface multi-run behavior, inherited RTL, mixed BiDi, and native finalization. A separate deterministic actual-Avalonia source uses that package-controlled Inter typeface with a real `ShapedBuffer`/`ShapedTextRun`, explicit clusters `0,1,3,4` for `AffMZ`, `ITextSource`, and `TextFormatter.Current.FormatLine`; production `CreateCollapsingProperties(...)` plus `TextLine.Collapse(...)` proves the atomic `A…Z` to `Aff…Z` transition, never `Af…Z`, with no boundary at source index 2. The split deliberately makes no claim that Inter itself forms that cluster.
- **G2 shared compaction proof: complete.** `RecalledCompactionTaskActivityUsesSharedBalancedTrimmingTemplate` drives genuine overflowing Task activity through `OpenCodeCompactionRegionBody` and `CompactionSummaryMessages`, then proves the shared policy, source, tooltips, native collapse, endpoints, reserved status, and row-1 span. Top-level and Working consumers pass the same focused proof.
- **G3 status/evidence/hygiene: complete.** The shared template is `Auto,*,Auto` inside the same Button: marker, body with `CharacterEllipsis`, complete non-trimming status, and row-1 activity spanning columns 1-2. All four statuses pass at 360 and 900 DIPs, body-first trimming passes, no-activity rows remain single-line, and pointer/Enter/Space/focus/automation/tooltips remain on the original Button. Current docs and snapshot playbook preserve that contract.

Current attempt-2 command evidence:

The exact historical shell strings are quoted only where already retained below. Exact invocation strings are not retained for the focused attempt-2 filters or snapshot generation; those entries therefore record outcomes and counts without reconstructing commands. Any source-derived product reproduction command is a reproduction route only and was **not run** during this docs-only closeout.

- Exact deterministic shaped-cluster production-collapse test through `scripts/run-fast-tests.sh`: **passed**, 1/1; exact historical invocation string not retained.
- Package-controlled Inter shaping plus deterministic shaped-cluster test filter: **passed**, 5/5; exact historical invocation string not retained.
- Focused balanced/status/top-level/Working/compaction filter: **passed**, Controls 8/8 and Shaping 5/5; exact historical invocation strings not retained.
- Shared top-level/Working/compaction activity filter: **passed**, 5/5; exact historical invocation string not retained.
- `dotnet build OpenCodeAvalonia.sln -m:1`: **passed**, 0 warnings/errors in 3.92s (4.07s wall).
- Canonical `bash scripts/run-fast-tests.sh`: **passed**, 2,416 passed and 8 existing platform skips in 2m35.80s wall.
- `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptRendering"`: **passed**, verified current `linux-x64` app-local sidecar provisioning/build and Controls 106/106 in 29.62s wall.
- Snapshot generation at 900x700 and 360x700: **passed** in 3.33s wall; exact historical invocation string not retained for this attempt. Both manifest entries are exact-size `captured` / `open-state-observed`; semantic preflight verifies three-column rows, all complete rendered statuses, and narrow body-first trimming. Direct inspection of both PNGs **passed** for all four complete statuses and the separate balanced row-1 activity line.
- Windows CI/manual live UI: **not run** and operator-owned; no Windows interop or interactive app launch was attempted. The package-controlled shaping route is statically portable and makes no Windows-runtime claim.

Failure and rerun record:

- Before the proof boundary was reviewed, an Inter-specific cluster assertion failed exactly because the package produced separate one-code-unit clusters. The review resolved that assertion as an over-constrained proof route rather than a product defect. The stale assertion was removed, not weakened or marked skipped.
- Its authorized replacement test passed 1/1, then the complete split shaping filter passed 5/5, focused Controls/Shaping passed 8/8 plus 5/5, and canonical fast passed with no failures.
- The earlier no-activity row test assumption failed twice while the status repair was being developed; the corrected single-line density geometry test passed its exact rerun before this final candidate. No current validation failure remains actionable.

Artifact and handoff state:

- Retained ignored artifacts are `.ui-snapshots/run-local/`; `artifacts/opencode-sidecars/dev/` and other sidecar build inputs; normal sample/source/test/tool `bin/` and `obj/`; and ignored test-project `TestResults/` trees containing empty per-run directories. A file scan found no retained content under those `TestResults/` trees, so no retained `.trx` is claimed or demonstrated; raw TRX retention is not required. These outputs remain uncommitted, and cleanup is not authorized.
- The frozen attempt-2 product/proof handoff is commit `b5345d8ae5563c5e41d303fe9067860570a5496a`. The containing additive plan-only closeout successor modifies only this plan and changes no product, build, test, runtime, or snapshot input. Its exact identity and post-commit cleanliness are reported by Git history and the coordinator final response. At that handoff, no push, later current-authority merge, protected-root sync, or cleanup had occurred.

Docs/diff hygiene for the plan-only closeout:

```bash
git diff --check
rg "^(<<<<<<<|=======|>>>>>>>)" plans/2026-07-24-balanced-middle-task-activity-trimming-plan.md
```

- The containing plan-only successor passed the targeted closeout-wording scan, one-file status/name/stat/full-diff review, staged diff/check, unresolved-conflict review, private-content review, and mode/gitlink review.
- Product tests are **not applicable** to this wording-only closeout because it changes no product code, contract, build input, test input, runtime behavior, or snapshot input. No product test or source-derived reproduction command was rerun for this docs-only mutation.
- All A1–A10/G1–G3 product and snapshot validation remains anchored to `b5345d8ae5563c5e41d303fe9067860570a5496a`.

## Commit And Handoff State

- Existing commits `e8dad3b2`, `543f98dc`, and all later branch history remain unchanged; no amend or rewrite occurred.
- The validated product/proof anchor is `b5345d8ae5563c5e41d303fe9067860570a5496a`.
- The containing additive successor changes only this active plan. Git history and the coordinator final response report its exact identity, parent, subject, one-file delta, and post-hook cleanliness.
- Snapshot, build, sidecar, and empty-directory test artifacts remain ignored and uncommitted; cleanup is not authorized.
- The current freshness cycle adds local current-authority merge `2c82b218`; no push, protected-root synchronization, publication, or cleanup occurred.

### Current-authority freshness QA record (2026-07-25)

Fresh QA ownership fetched `origin/dev` at `9e088d675cf06ab089f2212447453d1cb3f6c1aa` and integrated it through conflict-free merge `2c82b218958f35935d4d8b0c3265dadc3f4d892e`. The incoming repair changes Runtime selected-region convergence, compaction marker identity, replay/continuation regressions, and matching current docs. It does not replace the balanced-trimming Controls owner, its one shared template caller, shaping tests, or snapshots. No production or test repair was needed after integration.

Final integrated commands and outcomes:

- `bash scripts/run-fast-tests.sh --filter "FullyQualifiedName~BalancedMiddle|FullyQualifiedName~ToolRowUsesInlineHeaderAndResponsiveMiddleEllipsisWithoutChangingExpansionSemantics|FullyQualifiedName~ToolRowsReserveCompleteLiteralStatusesWhileBodiesTrimAtNarrowWidth|FullyQualifiedName~RecalledCompactionTaskActivityUsesSharedBalancedTrimmingTemplate|FullyQualifiedName~CompletedCompactionsProjectNewestSummaryTopLevelAndPredecessorOnceInSelectedRegion|FullyQualifiedName~NoCatalogLiveCompactionUsesContainingMessageIdentityForReplayOwnership"`: **passed**; Runtime 2/2, Controls 8/8, package-controlled shaping 5/5.
- Shared top-level, `Working`, genuine recalled compaction, retry/count/duration/final-summary, and complete-presentation filter: **passed**, Controls 6/6.
- `dotnet build OpenCodeAvalonia.sln -m:1`: **passed**, 0 warnings and 0 errors in 5.67s.
- `bash scripts/run-fast-tests.sh`: **passed**, 2,418 passed with 8 expected platform skips; Runtime 1,372, Controls 556, package-controlled shaping 5, and every other project passed.
- `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptRendering"`: **passed**, verified current `linux-x64` app-local sidecar provisioning/build and Controls 106/106 in 22s.
- `dotnet run --project tools/OpenCodeAvalonia.UiSnapshots -- --out .ui-snapshots --only control-tool-projection --sizes 900x700,360x700`: generation **passed**. Manifest/gallery inspection found both exact-size entries `captured` / `open-state-observed`. Direct inspection of both PNGs **passed**: one contiguous balanced inline ellipsis retained logical beginning/end content, all four literal statuses remained complete, the 360-DIP body trimmed before its reserved status, and no extra activity row or interaction surface appeared.
- Windows/manual live UI: **not run** and operator-owned. No Windows interop or interactive app launch was attempted.

The earliest integrated focused falsifier was the first command above and passed before broad validation or documentation edits. Current source still has exactly one production `BalancedMiddleTextTrimming` caller on the shared row-1 activity `TextBlock` and no production `PrefixCharacterEllipsis` caller. The fetched replay-region repair now proves its selected semantic rows independently in Runtime, while Controls' genuine `OpenCodeCompactionRegionBody` / `CompactionSummaryMessages` test proves that recalled Task activity still reaches the same complete `ActivitySummaryText` and native balanced collapse owner. DC2 remains inactive, no alternate path or technical limit was added, and the reduction check remains not triggered.

## Done Ledger

- [x] D01 — Verify the retained planning worktree, branch, baseline, cleanliness, and filename availability.
- [x] D02 — Complete read-only Avalonia API/source and local mechanism synthesis.
- [x] D03 — Complete the UI Affordance Precedent Brief.
- [x] D04 — Write this dated plan and add current plan routing.
- [x] D05 — Run docs-only diff/conflict/routing checks and commit the plan artifact.
- [x] D06 — Re-establish implementation ownership and baseline before product edits.
- [x] D07 — Complete the DC1 public-seam viability gate.
- [x] D08 — Record the DC1 result and activate DC2 only after exact failure evidence.
- [x] D09 — Implement the one accepted internal balanced-middle owner.
- [x] D10 — Replace only the shared task activity caller.
- [x] D11 — Prove full-fit, overflow, balance, responsiveness, tiny widths, and cluster safety.
- [x] D12 — Prove LTR, RTL, mixed-BiDi, and fallback-font/multi-run behavior.
- [x] D13 — Prove complete tooltip/automation source and unchanged input/focus/expansion behavior.
- [x] D14 — Prove shared top-level/nested consumers and existing independent limits.
- [x] D15 — Update and inspect `control-tool-projection` snapshots.
- [x] D16 — Run focused, canonical fast, exact slow-risk, snapshot, and hygiene validation.
- [x] D17 — Update current transcript docs justified by the final implementation.
- [x] D18 — Record the validated implementation handoff in branch history; the final product/proof anchor is `b5345d8ae5563c5e41d303fe9067860570a5496a`.
- [x] D19 — Reconcile decisions, blockers, bypasses, unknowns, and expansion options.
- [x] D20 — Record the human decision to prioritize measured balance and residual use while permitting deterministic endpoint substitution across widths.
- [x] D21 — Inspect merge `15cb0fee`, its parents, combined overlap, complete feature files, and current mechanism/sibling closure.
- [x] D22 — Re-establish focused, shared, build, canonical fast, exact slow-risk, and snapshot proof on the exact merged tree.
- [x] D23 — Refresh durable post-merge evidence and routing in evidence-only commit `fc914b1aa52c468a453addc307dd930cd0fc9e38`.
- [x] D24 — Admit the complete G1–G3 gap inventory and directly repair the shared row-0 status layout plus controlled tests/docs while preserving Runtime/Core and row-1 production logic.
- [x] D25 — Complete split shaping proof: independent package-controlled real Inter objective/default-ignorable/distinct-typeface/BiDi integration plus deterministic actual-Avalonia multi-character shaped-cluster production-collapse proof.
- [x] D26 — Add genuine recalled-compaction Task activity proof through `CompactionSummaryMessages` and preserve top-level/Working proof.
- [x] D27 — Reconcile snapshot, plan, first-line history, and ignored-artifact truth.
- [x] D28 — Run final focused, exact-replacement, build, canonical fast, exact slow-risk, snapshot, and hygiene proof on QA attempt 2.
- [x] D29 — Close QA attempt 2 on validated implementation/proof commit `b5345d8ae5563c5e41d303fe9067860570a5496a`.
- [x] D30 — Close the durable plan in the containing additive plan-only successor; Git history and the coordinator final response report successor identity and cleanliness.
- [x] D31 — Fetch and inspect current `origin/dev`, both ancestry directions, the complete incoming repair, outgoing range, and retained artifacts.
- [x] D32 — Integrate compaction replay-region recall repair `9e088d67` through conflict-free merge `2c82b218` and inspect its selected-region intent.
- [x] D33 — Pass the earliest integrated balanced/status/recalled/replay focused falsifier and complete shaping/shared-consumer matrix.
- [x] D34 — Pass zero-warning build, canonical fast, exact transcript-rendering slow risk, and both required directly inspected snapshots on the integrated product tree.
- [x] D35 — Reconcile current docs, closure inventory, artifacts, hygiene, and local QA handoff without push, root sync, or cleanup.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why the agent cannot supply it | Bypass/fallback | Confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Allocation priority conflict | Measured balance, residual use, and nested endpoint retention cannot all be guaranteed for arbitrary shaped-cluster widths | Choose which behavior has priority | The three requirements are jointly incompatible for a stateless deterministic allocator | Prioritize measured balance and residual use; permit deterministic endpoint substitution across widths | Confirmed by user on 2026-07-25 | Resolved | Preserve the selected objective and its executable oracle |
| Shaped-cluster proof boundary | Executable multi-character cluster safety must reach the production collapse consumer without depending on an incidental package-font substitution | Confirm whether the cluster witness must be font-produced or may be a deterministic actual-Avalonia shaped source | The package font integration and cluster-consumer mechanism are distinct proof obligations | No fallback used; split package-controlled real-shaping integration from deterministic actual-Avalonia shaped-cluster consumer proof | Confirmed by user on 2026-07-25 | Resolved | Keep both proof halves and make no package-font ligature claim |

Manual blocker and bypass ledger: **clear. No bypass/fallback is active. Operator-owned Windows/manual live UI remains honestly not run and is not a blocker for this WSL-authorized package/static/headless scope.**

## Decisions For Review

1. Adopt DC1 as the preferred public native-collapse route.
2. Admit DC2 only after an evidence-backed DC1 public-seam failure.
3. At physically tiny widths, show no partial symbol below ellipsis width, ellipsis only when it alone fits, and both endpoints only when one complete cluster from each side fits.
4. Define approximate balance by measured half-budget allocation plus complete-cluster residual fill, with no numerical tolerance or character threshold.
5. Require LTR, RTL, mixed-BiDi, fallback-font, and multi-run proof before declaring DC1 viable.
6. Keep broader trimming adoption out of scope.
7. Prioritize measured visual balance and usable residual width over nested endpoint retention. Require deterministic output for the same source, shaping context, and exact width; permit complete endpoint substitution at width thresholds without resize-history state.
8. Prove shaping portability and cluster-consumer safety separately: package-controlled real Inter integration plus a deterministic actual-Avalonia shaped-cluster source through the production collapse path.

## Human Decisions

Resolved on 2026-07-25: the user selected measured balance and residual use with deterministic endpoint substitution across widths; nested endpoint retention is not required. The user also resolved the ligature proof boundary by authorizing package-controlled real Inter integration alongside deterministic actual-Avalonia shaped-cluster production-consumer proof, without requiring or claiming a particular Inter substitution. Remaining human decisions: **none**.

## Blockers And Unknowns

- Blockers: **none**.
- Candidate gaps: **none within assigned G1–G3/A1–A10 scope**.
- DC1 public-seam sufficiency: **passed** through public formatter/collapse APIs and split shaping proof; DC2 remains inactive.
- Product validation at current-authority integrated anchor `2c82b218958f35935d4d8b0c3265dadc3f4d892e`: focused, build, canonical fast, exact slow-risk, and snapshots **passed**. Product tests for the containing docs-only successor are **not applicable** because it changes no product/build/test/runtime/snapshot input. Windows CI/manual live UI remains **not run** and operator-owned.
- Consolidated-remediation gaps: **none**.

## Expansion Options

None. No expansion remains for this assignment.
