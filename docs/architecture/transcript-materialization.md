# Transcript materialization implementation record

## Current checkpoint — 2026-11-16

Implementation, bounded local acceptance and terminal-worker consolidation/cleanup are **complete**. Product candidate: `26c3194df`. User authorized the [design](../../plans/2026-11-15-transcript-materialization-plan.md), with special care for memory/subscription leaks and durable progress recording. Design remains evidence; this document records actual outcomes, not a replacement plan.

- Retained task: `ai/transcript-materialization`, `$HOME/source/repos/worktrees/OpenCodeAvalonia-transcript-materialization`.
- Base: `05c962a669a46bd55628080b6bfcf9643faae34e`; upstream unchanged `1102e0fbb1f8a3fd6b69152f7d93ee23c45b49ea`.
- Preflight: parent tracked tree and submodule were clean; inherited task-owned design is preserved in `de743d603` as design evidence, not an active execution ledger.
- Current action: local handoff; no required implementation/proof remains in the bounded Linux/headless scope. Windows/manual confirmation is separately unclaimed.
- Host writer `review-954a93790d7d` completed commit `f321668a8bc4b71a1f34ff7821b30edecdb24a02`. Ordered merge `207f17f95` preserves it after Controls `de743d603`. After integrated proof and exact parent/upstream containment checks, guarded `--into-task` cleanup removed only `ai/materialization-host` and its worktree, validated/deleted 42 generated owners and rescanned with zero unknowns. Retained task and protected-root submodule registration/alignment remain valid; `dev_local` and Internet remotes were not advanced. Host 391/391 passed; worker full-suite Controls failures were not acceptance. Worker logs were disposable; source/tests, failure summary and integrated proof remain retained here.

## Progress

| Mechanism | State | Evidence / next action |
| --- | --- | --- |
| Lazy Working/selected-history bodies and shared projection | implemented | Earliest falsifier passed; group sources separate from realized children; current projection reused by baseline identity |
| Type-selected/deferred visual templates | implemented | Internal subscription-free DeferredTranscriptContent gates construction; inherited message scope preserves queued/alignment bindings |
| Temporary suspension versus final retirement | implemented | Preserve budgeted accepted data; coordinator reports pending owners; clear bound rows/maps on hide; selected source IDs retire nested parse-cache owners |
| Keyed transcript and stack-slot reconciliation | integrated | Transcript uses insert/remove/move; worker change preserves mounted siblings and releases outgoing slots/placeholders |
| Memory/subscription proof and lifetime review | passed for bounded scope | GC/cache/subscription and withheld-publication checks passed; targeted verification clean |
| Final tests/docs/local commit | passed | Product candidate `26c3194df`, final proof below; terminal worker cleaned |

## Memory/lifetime checklist

- [x] Never-opened collapsed bodies create no child view models, parsers or visuals.
- [x] Collapse releases body visuals; selected source IDs retire nested render dependencies. Independent scoped lifetime review found no remaining material issue.
- [x] Repeated tab switches keep bounded cache counts; hidden updates do no body work.
- [x] Same-source warm remount reuses accepted data; old lifetime/held-parser regressions passed.
- [x] Pane/session close/reset/shutdown clears caches/maps/subscriptions; weak references collect after drained work in tested paths.
- [x] Existing selected-history A→B/late old-owner checks passed.
- [x] Unchanged visible sibling panes do not detach on stack selection; inactive panes are not mounted.
- [x] No static owner registry, timer, explicit subscription mechanism or unlimited visual cache introduced.

## Decisions for Review

D1–D4 from the design are **used**. Preserve original cache budgets. Temporary hiding retains only budgeted render/parse entries, not a second unlimited hidden view-model map. New template adapter has no subscriptions; inherited message scope replaces template-boundary-dependent ancestor lookup. **D5 — used:** render-key and LRU retirement have one owner; completed-but-unpublished parses invalidate incomplete presentation on suspend; text decorations are dispatcher-local, not shared mutable framework singletons. These close observed lifetime/cross-thread defects without broader architecture. No publication or protected-root integration requested.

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
- `summary-exact.log`: corrected source-summary check **passed**.
- Controls preserved in provisional `de743d603`; host `f321668a8` is integrated through a task-first two-parent merge. Primary build **passed**, zero warnings/errors (`integrated-build.log`); canonical fast **passed**, 2,501/four existing Windows skips (`integrated-fast.log`); helper-selected slow UI risks **passed**, 21/21 (`integrated-slow-ui.log`). The worker's earlier full-suite Controls failures are superseded by this integrated run, not silently treated as passed.
- Fourteen 900×700/360×700 captures generated and inspected: Working collapsed/expanded with host-light/dark, selected-history, retry success and tool projection. Changed grouping, lazy detail reachability, rails and focus **passed** bounded visual review. Existing host-light composer placeholder contrast and the selected notice's narrow unwrapped metadata label remain limitations; no new palette/chrome claim. Captures are ignored under `.ui-snapshots/run-local/`.

## Current implementation contracts

Working retains canonical source membership without realized child view models until expanded. On replacement, unchanged materialized child IDs reuse their view items. The normal projection is reused by canonical baseline/source reference and is shared with owner reconciliation. Source-owner retirement evicts only dependent Markdown entries; source-identity plus presentation dependencies avoids rehashing unchanged cached bodies. All caches retain the existing budgets.

Temporary hide empties the bound transcript collection and releases its recycle pool, retaining only bounded accepted render/parse data plus the lightweight current source projection and existing disclosure overrides. It does not retain an unlimited hidden view-model map. Reattachment realizes the latest grouped shape, not the old raw visual tree. Pending parsers are retired/drained; a previously started parse whose source moves into closed Working may complete into bounded data without rebuilding hidden UI. Final reset/disposal clears projection references, owner sets, caches and ID maps even if already hidden.

Deferred templates use an inherited message scope for owner-dependent binding, not subscription forwarding. The adapter owns no timer/event subscription and drops its child when disabled. Compaction keeps the existing one-selected-region cancellation/retirement behavior; no new runtime protocol or body store. Host stack state belongs to its mounted grid, not an inactive-layout registry.

## Validation / blockers

Final build **passed**, zero warnings/errors; canonical fast **passed**, 2,505/four existing Windows skips; matching slow UI **passed** 21/21. Logs: `accepted-{build,fast,slow-ui}.log`. Independent initial review **failed**, repaired; targeted verification **passed**. Full all-slow, Windows/manual, desktop memory/latency measurement and real-provider execution: **not run**; no such claims. Blockers: **none**. Human Decisions: **none**. This is bounded lifecycle/GC proof, not a universal leak-free or measured desktop-latency claim.

## Independent lifetime review / finishing

`review-2ee575fab642` reviewed exact `207f17f956f534762d7be2df2fad83e99ad26369`, tree `82a52e867ab156f05aeada59f6e749e7cf8a8905`, with source frozen. Result **failed** for two accepted local findings: (1) suspension's pending classification misses parsed-but-unpublished results, allowing an incomplete cache entry to survive; (2) synthetic Working cache keys are absent from source retirement after hidden maps clear, and entry removal can leave LRU nodes. Both are repairable within the existing mechanisms. Reviewer found no other material issue in its scoped template/binding/selected-history/host closure review. Existing visual GC assertion ran after reset; new proof must also assert collection during continued warm operation. No human decision or architecture expansion needed.

Finishing correction: parsed-but-unpublished slots now count as pending; source retirement includes synthetic render-cache keys independently of mounted-row maps; cache-entry removal owns LRU-node removal centrally. New top-level/nested withheld-publication regressions failed before the correction and passed afterward. Warm visual collection now runs **before reset**, and actual bound Working child view/visual collection after collapse also passed.

The new hidden-source GC check initially still observed live weak targets despite empty entries/nodes. Read-only consultation `review-461b363ccf3a` identified a concrete headless fixture boundary: Avalonia's renderer retains detached visuals in its dirty set until composition publication, while layout barriers alone do not tick that timer. The test now uses existing `PublishHeadlessInputState()` plus a layout barrier before GC, keeping the control/session alive without reset. All five targeted cases **passed** (`review-regressions-rendered.log`); no product delay/GC workaround was added. Temporary bounded reflection diagnostics were inconclusive and removed. Earlier failures are preserved in `review-regressions-{before,after,final}.log`, `hidden-retirement-diagnostic.log`, `retention-path.log`. Cross-layer lifetime selection **passed** 13 cases and current-source slow UI reproof **passed** 21/21. Final cumulative build/fast and targeted independent verification remain pending; no worker cleanup yet.

### Final finishing — 2026-11-16

Final build passed, but canonical fast failed 43 cases, predominantly cross-dispatcher access to shared Avalonia `TextDecorations` objects, plus a bound-body GC test needing the same composition barrier and an asynchronous code-token fixture. All 49 exact cases passed after those two fixture barriers, but the next full run reproduced 44 cross-dispatcher failures. The shared-decoration mechanism is repaired directly: rich text creates per-owner decorations and the Clear label declares its own collection instead of using the framework static converter. Avalonia 12.0.1's static decoration factory creates mutable dispatcher-owned TextDecoration instances; this preserves identical Location/default styling without a timer, retry or isolation override. The 51 exact cases, including a new distinct-decoration-identity regression, **passed**, followed by final build/fast/slow UI proof above. Logs preserve the original failures: `final-fast.log`, `final-failure-{exact,all-exact,all-repaired}.log`, `final-fast-recheck.log`; final exact result: `decoration-exact.log`.

Targeted verification `review-5758e81e977d` is **clean** at `26c3194dffaeefc1a8dfd8787500282b9559ed01`, tree `18f9ed6386a7928e27c07c3abf8afcdc565d2a7b`. It verified the complete correction delta and immediate consumers, reviewed current proof logs and confirmed both original findings resolved; it was read-only/source verification, not independent execution or a new comprehensive review. Primary accepts the bounded local Controls/SampleHost outcome. Upstream/native source is unchanged. Next operator action is ordinary application use/manual Windows confirmation when desired; no real sessions, provider accounts or user storage were modified.

## Authorized local closeout revalidation — 2026-11-16

The user requested local closeout after task tip `91c9d8baa`. `dev_local` remained the original ancestor `05c962a66`; no additional candidate merge was needed. Exact candidate revalidation **passed** solution build with zero warnings/errors, canonical fast 2,505/four existing Windows skips, and helper-driven matching slow UI risks 21/21 under unchanged deadlines (`closeout-{build,fast,slow}.log`). Windows/manual and full all-slow remain **not run**. The guarded helper owns final readiness/integration/cleanup; actual operational state belongs in the final handoff, not a preclaimed result here.
