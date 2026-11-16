# Transcript materialization implementation record

## Current checkpoint — 2026-11-15

Implementation **in progress**. User authorized the [design](../../plans/2026-11-15-transcript-materialization-plan.md), with special care for memory/subscription leaks and durable progress recording. Design remains evidence; this document records actual outcomes, not a replacement plan.

- Retained task: `ai/transcript-materialization`, `$HOME/source/repos/worktrees/OpenCodeAvalonia-transcript-materialization`.
- Base: `05c962a669a46bd55628080b6bfcf9643faae34e`; upstream unchanged `1102e0fbb1f8a3fd6b69152f7d93ee23c45b49ea`.
- Preflight: parent tracked tree and submodule clean; inherited untracked design is task-owned and will be included in handoff.
- Current action: finish deferred-template binding/geometry repairs and suspension/retirement tests, then complete cache/owner reconciliation and memory proof.
- Host writer `review-954a93790d7d` is terminal: commit `f321668a8bc4b71a1f34ff7821b30edecdb24a02`, exclusive `ai/materialization-host` at `$HOME/source/repos/worktrees/OpenCodeAvalonia-materialization-host`. Owns only SampleHost/matching tests, unchanged public Controls API. Primary must integrate and guarded-clean its allocation before handoff. Host 391/391 passed; worker full-suite Controls failures were not acceptance.

## Progress

| Mechanism | State | Evidence / next action |
| --- | --- | --- |
| Lazy Working/selected-history bodies and shared projection | in progress | Earliest falsifier failed original and passed lazy factory; group sources separate from realized children; current projection reused by baseline identity |
| Type-selected/deferred visual templates | in progress | Internal subscription-free DeferredTranscriptContent gates actual template construction; newly nested templates require explicit inherited message scope for queued/alignment bindings |
| Temporary suspension versus final retirement | in progress | Preserve budgeted accepted data; coordinator reports pending owners; clear bound rows/maps on hide; selected source IDs retire nested parse-cache owners |
| Keyed transcript and stack-slot reconciliation | in progress | Transcript uses insert/remove/move; host worker independent |
| Memory/subscription proof and lifetime review | pending | Explicit checklist below |
| Final tests/docs/local commit | pending | No implementation acceptance yet |

## Memory/lifetime checklist

- [ ] Never-opened collapsed bodies create no child view models, parsers or visuals.
- [ ] Collapse/deselect clears realized child/selected-only references, without closures retaining selected bodies.
- [ ] Repeated tab switches keep bounded cache counts; hidden updates do no body work.
- [ ] Same-source warm remount reuses accepted data, but retired lifetimes cannot publish.
- [ ] Pane/session close/reset/shutdown clears caches, ID maps, bindings and subscriptions; weak references become collectable after drained work.
- [ ] Outgoing selected history releases its canonical body and render dependencies; no stale A→B completion resurrects A.
- [ ] Unchanged visible sibling panes retain their lifetime on stack selection; inactive panes are not mounted.
- [ ] No static owner registry, timer, event subscription or unlimited visual cache introduced.

## Decisions for Review

D1–D4 from the design are adopted **in use, validation incomplete**. Preserve original cache budgets. Temporary hiding retains only budgeted render/parse entries, not a second unlimited hidden view-model map. New template adapter has no subscriptions; inherited message scope replaces template-boundary-dependent ancestor lookup. No publication or protected-root integration requested.

## Attempts / evidence

- `artifacts/materialization/initial.log`: earliest collapsed-child test **failed**, exposing 20 eagerly created children before expansion.
- `lazy-first.log`: same regression **passed** after lazy Working realization, including 20 parses only after explicit expansion and no child visuals after collapse.
- `templates-first.log`: lazy, nested reasoning/tool/copy and relative-link checks **passed** 3/3 after initial block-template deferral.
- `controls-first.log`: broad Controls **failed** 369/737; dominant cause was newly setting ItemsRepeater.ItemsSource=null before recycle-pool release, which invalidated framework child ownership. Remaining failures include intentional eager-detail/Reset assumptions, template ancestor bindings, lazy action decoration and changed private test helper signature. No acceptance claim.
- Rejected suspension approach: changing ItemsSource and then releasing its recycle pool. Direct repair keeps the original bound collection and calls Clear on that collection, then releases the pool; no catch/retry/guard workaround. `retirement-repair.log`: reset/retirement, lazy body and link checks **passed** 3, queued/alignment geometry **failed** 2. An explicit inherited message scope is now patched but not yet reproven.
- Existing selected-history reset paths previously retired only top-level IDs. SourceMessageIds now includes nested/retry source identities without realizing bodies; final memory proof pending.
- `template-scope.log`: explicit inherited message scope repaired queued adornments/alignment; all four exact checks **passed**.
- `controls-second.log`: 717 passed/20 failed; remaining old tests expected eager hidden children, retained hidden view rows or full-list Reset. Updated those to demand bodies explicitly and retain identity/action/viewport assertions. Diagnosing closed source identities now reads source membership, not realized children. `exact-finishing.log` **passed** all 21 selected cases (including the second parameter of one regression).
- `memory-first.log` failed compilation (test FuncDataTemplate constructor), corrected to its supported typed constructor. `memory-second.log`: seven lifetime/GC checks **passed**; new owner-eviction fixture **failed** because it omitted SupportsMarkdown. Corrected fixture `memory-exact.log` **passed**. Proof includes 12 warm hide/remounts with one parse total, cleared hidden row/ID maps, collectable retired visuals, 20 deferred-body release cycles, reset cache clearing and held old-parser terminal drain.
- `controls-third.log`: 739 passed/one failed (source-summary fixture asserted before worker Markdown publication); added the existing parser-drain plus dispatcher/layout barrier, exact reproof pending. No product delay/retry introduced.

## Validation / blockers

Focused checks: mixed results recorded above. Final build/full suites, snapshots, memory proof and independent lifetime review: **not run**. Windows/manual validation: **not run**, operator-owned. Blockers: none currently. Human Decisions: none.
