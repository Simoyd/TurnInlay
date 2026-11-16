# Demand-driven transcript materialization

Status: **Implementation-ready draft (unversioned)** — ordinary planning, not an implementation or runtime-correctness claim.

## 1. Outcome and scope

Make tab activation and compacted-history expansion construct the **visible transcript frontier**, not an expanded transcript that is subsequently hidden. A collapsed Working row should cost its header and lightweight source membership; it must not construct descendant message/detail view models, request their Markdown parsing, or instantiate their visuals. Repeated unchanged activation/layout should reuse accepted state rather than redo grouping, parsing and whole-list construction.

Preserve the agreed behavior: one Working interval per human message within hard compaction boundaries; only the latest eligible final outside; unfinished/failed intervals close at the next human message; native completion still gates live collapse; pending results and running background activity remain separate. Preserve original message/tool/action identities, complete copy, retained-file/child navigation, current execution-directory link resolution, operator expansion choices, keyboard/accessibility, selection and scroll anchoring. No UI redesign.

The reusable repair belongs in Controls. SampleHost changes are limited to eliminating its proven redundant tab/slot remount and chrome work. Runtime canonical bodies, protocol and sidecar selection remain unchanged. No new whole-timeline virtualization, background prefetch, timer, polling, persisted body store, public cache API, dependency or increased cache limit.

## 2. Workspace and evidence

- Sole active plan: `plans/2026-11-15-transcript-materialization-plan.md`.
- Workspace: `$HOME/source/repos/worktrees/OpenCodeAvalonia-transcript-materialization`; branch `ai/transcript-materialization`.
- Parent baseline: `05c962a669a46bd55628080b6bfcf9643faae34e`; native gitlink `1102e0fbb1f8a3fd6b69152f7d93ee23c45b49ea`.
- Only the plan was authored. No product/test/config/docs edits, app launch, build/test, user-profile access or commit. Repository-prescribed task allocation initialized the exact submodule offline.
- Read-only specialist `review-1eef3eb3d7ba` traced host activation/lifecycle and test seams. Primary reconciled its evidence below; it did not review/own this plan.

### What the code establishes

Paths in the first four rows are under `src/OpenCodeAvalonia.Controls/`.

| Mechanism | Current evidence and consequence |
| --- | --- |
| Eager hidden descendants | `OpenCodeMessageRenderState.cs:162-176,657-698` recursively creates every Working child before restoring expansion; nested items bypass the normal message-view-item cache. `OpenCodeTranscriptDetailViewItems.cs:47-95` exposes those children even while collapsed; `OpenCodeControl.axaml:729-736` hides the ItemsControl but supplies all its items. Collapsed is currently a visibility state, not a construction boundary. |
| Compaction repeats that work | `OpenCodeTranscriptDetailViewItems.cs:181-219` already projects a selected body before publishing it, but its MessageFactory recursively takes the eager Working path. Its unchanged-body identity fast path is useful and should remain. |
| Repeated projection/replacement | `OpenCodeControlViewModel.cs:1598-1643` computes projection, then owner reconciliation recomputes it (`SemanticProjection.cs:198-211`). Fingerprints recursively inspect group children (`OpenCodeMessageRenderState.cs:736-950`); task fingerprints also descend through them. Structural changes clear/re-add all top-level rows (`ViewModel.cs:1946-1988`). Nested render changes preserve only disclosure state with linear matching, not child identity (`OpenCodeMessageViewItem.cs:188-284`). |
| Oversized templates | `OpenCodeControl.axaml:272-752` creates a template containing all block variants behind visibility bindings; Markdown alternatives do the same at `:376-425`. Tool/result, reasoning and generated-context bodies use visibility-only gating too. Existing block/text kind discriminants can select only the matching template. |
| Tab controls are retained | `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSamplePane.cs:40-69` retains one control per pane; `MainWindow.cs:5364-5389` mounts/updates that same control. Tab switching is not snapshot re-import and does not reconstruct the entire OpenCodeControl constructor. |
| Hide invalidates useful work but keeps old rows | `OpenCodeControl.SessionLifecycle.cs:303-425` retires the lifetime, marks Transcript catch-up, detaches history and clears rendering through `OpenCodeControlViewModel.Rendering.cs:97-107,271-280`. Invalidation only marks the old message graph dirty; it does not unload it. Reattach queues Background catch-up (`SessionLifecycle.cs:343-368,688-698`). This permits old layout/content to be attachable before current grouping is reconciled. |
| Unchanged panes unnecessarily detach | `MainWindow.cs:3589-3639,4453-4527`: stacked layouts fail stable-grid admission and a newly selected pane has no retained slot host, so stack selection rebuilds the grid and drains even continuously visible siblings. `:4773-4864` hydrates already-mounted panes again. `:484-543,4230-4239` schedules renders even for same-selection clicks; general renders recreate header/detail controls. |
| Outgoing collapse can be visible | `MainWindow.cs:3598-3618` awaits drain before removing the old grid. `OpenCodeControl.SelectedCompactionRegion.cs:167-199` deselects/collapses selected history during that drain and waits for parse/publication. This transition order is proven; the precise user-observed flash and its timing are not reproduced. |

Framework precedent: Controls pins Avalonia **12.0.1** (ItemsRepeater **12.0.0**). The matching [ContentPresenter source](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.0.1/src/Avalonia.Controls/Presenters/ContentPresenter.cs) builds an explicitly supplied template even with null content; nulling Content alone is not a reliable deferral mechanism. The [nonvirtualizing container generator](https://raw.githubusercontent.com/AvaloniaUI/Avalonia/12.0.1/src/Avalonia.Controls/Presenters/PanelContainerGenerator.cs) clears/recreates containers on Reset. Source proves avoidable construction paths, not their desktop latency or exact realized-control count.

## 3. Decisions for Review

- **D1 — planned: expansion before materialization.** Keep source membership/identity separately from realized children. Render only the visible frontier, including nested Working groups inside the selected compacted region. No new persisted model messages or duplicated bodies.
- **D2 — planned: suspend work, retain bounded reusable data.** Temporary hide/detach cancels publication ownership but does not blanket-invalidate unchanged current rows/accepted parses. Reuse the existing cache ceilings (256 message entries/32 MiB estimated, 128 Markdown entries/16 MiB estimated); no new TTL/cap. Closed/detached visual trees are not a new cache. Source removal, reset, session replacement and selected-history retirement release their owned entries and references. Eviction remains ordinary cold reconstruction on later demand, never truncation or loss of content.
- **D3 — planned: reconcile by identity.** Compute a projection once for its canonical inputs, share source-owner membership with consumers, update changed rows/blocks in place, and change only the selected stacked slot. Same-selection clicks and unchanged mounted hydration do no redundant work.
- **D4 — planned: preserve ownership/interaction contracts.** Keep one selected Runtime compaction body and its current hide/collapse/deselect retirement. Preserve below-input-priority catch-up, dispatcher ownership and stale-result fencing. No permanent all-tabs/all-archives body cache. Existing runtime actions/background facts must not depend on whether their transcript details are realized.

These decisions need no new human product choice. The user has requested a plan, not execution; a subsequent implementation prompt is still required.

## 4. Concrete implementation

### A. Lightweight projection and lazy body realization

1. Retain the current pure user/compaction-bounded grouping algorithm. Produce/reuse its lightweight projected rows and source-membership lookup once per relevant current/selected input. Reuse that result for rendering, ownership/presentation-state pruning, source lookups and diagnostics instead of independently regrouping. Key reuse to the actual canonical input and control lifetime; changes to membership, source content, pending state, capabilities/toggles or tool presentation must invalidate only their affected work. For unchanged built-in snapshots, visibility/size changes must not require body hashing or reprojection. Do not invent an upstream revision protocol.
2. A Working disclosure initially contains its source IDs/references, label and effective expansion state. It does **not** call the child render factory until demanded. Restore saved overrides and any focused-selection forced expansion before publishing its item source. Ordinary diagnostics, membership inspection, action eligibility and override pruning must never materialize a body as a side effect.
3. Expansion materializes only direct visible children. Nested closed disclosures remain lightweight. Closing releases child bindings/visual content and stops new body work; preserve the current explicit-collapse reset of nested expansion overrides. Already-started parsing from a source moved into Working may finish into source-owned bounded data without recreating closed visuals. Do not change full-source copy or retry segment identities.
4. Use the same demand/reuse path for selected compaction bodies. Runtime still fetches/validates the one requested canonical body. Controls projects it before exposure, realizing only prompts, eligible final/summary rows and disclosure headers. Opening a Working child realizes that child's body, not all other groups. Keep current full summary once and the predecessor/selection guards.

### B. Real template construction boundaries

Select one block template using `OpenCodeTranscriptBlockKind`, and one applicable Markdown render template using its existing discriminant. Keep common rail/action layout shared where genuinely common. Replace visibility-only heavy detail bodies with deferred template content; collapsed controls should have no active body template/item source. Use Avalonia's existing data/content templating, with at most a narrow internal selector/deferred presenter if required by the framework—not a general rendering service or new public control API.

Apply this to Working, tool results/patch details, reasoning, generated-context notices and compaction children reached by the same transcript template. Keep a tool's cheap collapsed title/status/todo facts available; materialize expanded result/detail surfaces on demand. A plain `IsVisible=false` wrapper or null Content with an explicit non-null template is not sufficient. Preserve existing action DataContexts, source parameters and ancestor-based bindings when extracting templates; adding a presenter must not silently rebind Copy/Open-child or selected-history guards. Verify the actual visual tree, not only booleans.

### C. Correct suspension, resume and cache lifecycle

Separate temporary visibility suspension from final retirement in the existing lifetime owner. Retire asynchronous callbacks/selected history on hide as today, and release the outgoing presentation surface without exposing an intermediate archive-collapse frame. Keep the session, draft, current lightweight projection, disclosure overrides and valid accepted current render data. Retained lazy factories must not capture an obsolete session, selected body, render options or presentation lifetime.

On return, if inputs are unchanged, rebind the cached visible shape without starting parsers again. If updates arrived while hidden, coalesce to the latest snapshot and reconcile grouping/expansion **before exposing the transcript surface**; don't briefly attach stale raw rows. Use the current catch-up pump, not synchronous Markdown parsing, a timer, a new overlay or a second scheduler. Composer/approvals/background observation stays responsive. Size changes still perform necessary Avalonia layout but do not rebuild data or templates.

Keep the lifecycle distinctions explicit:

| Transition | Reuse / retirement |
| --- | --- |
| Unchanged resize or chrome update | no projection, parser, child-factory or collection-reset work; normal layout is allowed |
| Same-session tab away/back | retain current lightweight rows/overrides and budgeted accepted current data; retire pending lifetime work and detach visuals; do one latest reconciliation before first visible publication |
| Working close/reopen | no new closed-body work; nested overrides reset as today; compatible already-rendered data can be reused within existing bounds, otherwise rebuild on demand |
| Selected history hide/collapse/deselect/replacement | release selected body, dependent render entries and pending operations; do not retain a historical body through a cached closure or selected-only Markdown entry |
| Conversation switch, committed retirement, reset/shutdown | release corresponding source graphs/caches/overrides; old completions cannot publish; drains still own already-running parsers |

Avoid the current global Markdown-cache clear when retiring a single unrelated owner. Scope invalidation to the true current/selected owners, preserving shared valid current results without extending historical-body retention. Existing budgets remain enforced; caching is an optimization, not correctness authority.

### D. Preserve stable rows and pane slots

Replace clear-and-repopulate transcript reconciliation with stable-ID insert/remove/update/move operations. Preserve unchanged top-level and materialized nested message/block identity; a single tool/Markdown change must not recreate every sibling in an expanded Working region. Reuse existing ID lookup/collection conventions; no general diff framework is needed. Keep parser ownership correct when the same source changes presentation level, and update scroll/focus mapping before retiring old containers.

In SampleHost, retain the existing stack container/selected slot so Reviewer→Planner does not drain/detach the continuously visible Operator pane. Drain only genuinely outgoing controls, keep the existing superseded-hydration checks, and do not mount inactive panes. Suppress same-selection render requests; omit already-updated mounted panes from hydration; reuse header/toolbar-detail controls when their inputs did not change. Real layout changes can still require remounting—do not cache every inactive grid to avoid them.

## 5. Subtraction and phase handoff

No candidate integration is required at this baseline; recheck ancestry before later work if `dev_local` advances. Remove the task-scoped obsolete eager Working child factory, always-live hidden-body/template alternatives, duplicate projection-for-owner path, blanket temporary-hide cache invalidation and structural clear/re-add path before connecting replacements. Remove the stack-selection full-grid rebuild coupling and duplicate hydration/chrome updates. Preserve true disposal, archive retirement, canonical body fetching, stale callback rejection and unrelated user work; no compatibility branch.

The first-pass foundation must connect **all four mechanisms A–D**, including child/history realization and action/ownership consumers. On a coordinated route, implementation can hand ordinary local defects and unrun execution forward as required QA Starting Issues once these central paths exist. QA owns executable finishing and docs; a genuinely absent major mechanism/material departure requires the human checkpoint. The intended next primary is direct **`build`**, which owns the complete end-to-end repair.

## 6. Proof before expansion of the design

**Earliest executable falsifier:** mount a real OpenCodeControl with a delivered prompt, many mixed tool/Markdown source rows, a completed semantic Final and one default-collapsed Working group. Use the existing controlled Markdown renderer and actual templates. Assert zero descendant parse starts, zero descendant message/detail visuals and no eager child-view-model creation; the visible shape is prompt → Working → final from its first publication. Open the group and prove complete contents/actions appear, then close and prove those visuals are released. Use genuine eligible Final/compaction fixtures: a lone Working hint without completion is deliberately raw and does not test a collapsed group.

Add deterministic no-extra-work checks, not subjective timing-only assertions:

- Unchanged hide/show with warm entries inside the existing cache budgets, and repeated resize: zero new parsing, no full-list Reset and stable retained data identity; visual reattachment may allocate the required visible surface, never closed descendants. Evicted entries are separately tested as legitimate visible-only cold work.
- Changed-while-hidden: no hidden materialization; one latest catch-up; a new Final is folded before the first returning transcript publication.
- Selected archive containing several closed Working groups: one requested body, only the outer visible frontier realized; expanding one group does not parse other groups. Collapse/deselect releases selected-only references. A→B/late A completion cannot resurrect A.
- Open group with one changed tool/result/text: unchanged sibling view-model/block identity and parser counts; same-key disclosure/selection/copy/navigation remains correct. Existing background-stack and queued-result behaviors remain independent.
- Actual stacked-pane selection: unchanged Operator has zero detach/attach and zero parse starts, with unchanged presentation lifetime; only outgoing/incoming selected panes transfer. Same-selection creates no render generation; rapid switches retain newest-only hydration.
- Hold parser/history completion across hide/reset/removal and verify stale-publication rejection, terminal drain completion and weak-reference release. Exercise cache eviction within unchanged budgets and ensure reopening reconstructs correct full content. Test owner/export/action paths without triggering lazy materialization.

Reuse `OpenCodeControlTests.WorkingRegions`, `Responsiveness`, `Lifecycle`, `Retention`, `TranscriptProjection`, `Reasoning`, `Retry`, plus SampleHost stable-layout/stack/hydration tests (`ZellijSampleHostTests.cs:5897-6027,11258-11493`). Update obsolete eager-materialization assumptions explicitly, not by dropping identity/action/retention coverage. Measure construction/parse/allocation counts and tab-switch elapsed time on the same synthetic candidate fixture before/after for evidence; no new production thresholds, timers, recurring benchmark service or LLM evaluation.

Finishing: solution build; canonical `bash scripts/run-fast-tests.sh`; all matching slow `TranscriptScroll`, `TranscriptRendering`, `ControlRichSurface` cases through `run-slow-tests-with-sidecar.sh`; relevant Runtime history tests if lifecycle contracts are touched. Native current-RID live proof is required if Runtime/protocol behavior actually changes, not as a substitute for Controls construction tests. Inspect normal/narrow light/dark current, selected, expanded/collapsed and keyboard-focus captures. Windows live tab-switch/compaction reproduction remains operator-owned; do not claim desktop latency from headless evidence. Preserve deadlines and record failures honestly.

## 7. UI Affordance Precedent Brief

Reuse the existing Working/compaction/tool/reasoning/native-notice disclosures and the current [Working brief](../docs/reference/transcript-projection.md#working-region-regrouping--2026-11-15), not new chrome. Preserve `toolDetailToggle`, marker width, lane margins, spacing/padding/resources, rail hierarchy, single vertical scroller, Copy/Open-child controls and automation expanded/collapsed/help labels. Both current and selected history must use the same deferred templates. Pointer and Enter/Space remain equal paths; focused selection still expands its containing region before exposure, and lazy content must never steal focus.

External framework precedent is conditional data-template construction and recycling (sources in §2); no icon/metaphor change is applicable. Reject all-tabs visual caching, delayed auto-collapse, hidden full-body trees and whole-timeline virtualization as heavier solutions that retain the proven waste or change unrelated contracts. Required visual/keyboard/scroll/selection checks are described above; all execution/visual validation is **not run** in planning.

## 8. Flat done ledger

- [x] Orient, allocate planning workspace and save bootstrap before substantive discovery.
- [x] Trace producer → projection → body construction → templates → activation/retirement and current callers/tests.
- [x] Reconcile bounded specialist evidence, adopt D1–D4 and identify protected contracts/subtraction.
- [x] Specify complete first-pass foundation, earliest falsifier and finishing validation.
- [ ] Implementation and executable acceptance — next `build`, not part of this planning task.

## 9. Manual Blocker And Bypass Ledger

| Item | Exact status and affected claim | Bypass |
| --- | --- | --- |
| Source investigation | passed; establishes reached eager work and invalidation/remount paths, not runtime speed | none |
| Build/tests/visual captures | not run; required during implementation/finishing | none |
| Exact reported flash and Windows responsiveness | not run; operator reproduction/timing needed for that platform claim | none |
| Artifact | saved unversioned in the task workspace; no commit or product change | none |

**Blockers:** none to the proposed repair. **Human Decisions:** none beyond implementation direction. **Review: not run - ordinary planning mode.** The read-only consultation is mechanism discovery, not independent plan acceptance.

**Expansion Options:** whole-timeline virtualization only if visible-frontier cost remains material after this repair; retaining multiple compacted bodies or all inactive visual trees would require an explicit memory/lifecycle contract change. Neither is unfinished current work.

**Next primary action:** `build` in this same task workspace, read this plan, run the earliest falsifier, implement A–D, finish tests/docs and locally commit. Do not push/close out without separate authority.
