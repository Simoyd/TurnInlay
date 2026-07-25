# Terminal-Bounded Working Projection Plan

Date: 2026-07-24
Last revised: 2026-07-25

Status: **QA complete locally; focused, build, fast, sidecar-aware risk, all-slow, hygiene, and task-branch handoff are complete; publication not requested**

Authority: the user's latest decision in this task supersedes the earlier run-root/D1, prospective-admission, inferred-recovery, and run-reconstruction designs in this plan. Current repository authority remains `AGENTS.md`, `docs/reference/transcript-projection.md`, `docs/reference/control-contract.md`, and `docs/architecture/current-state.md`.

## Decisions For Review

- none

## Blockers

- none

## Human Decisions

- none; the user selected terminal-boundary-only projection and accepted that a suffix without a persisted semantic terminal row remains raw indefinitely.

## Goal

Make deferred `Working` collapse a deterministic display projection over the ordered semantic transcript:

1. Persisted semantic terminal rows are the only collapse boundaries.
2. Every completed interval between terminal rows may be projected into prompt-based `Working` regions.
3. The suffix after the latest terminal row always remains raw.
4. Recovery, reattach, a new pane, and an already-open pane produce the same display from the same semantic rows.

No logical run identity, admission history, prompt provenance, or recovery inference is required.

## Locked Acceptance Set

| ID | Required behavior |
| --- | --- |
| P1 | A semantic terminal row is the sole boundary that authorizes collapse. Use the existing normalized `OpenCodeTranscriptSemanticRowKind.Final` result, including an existing persisted negative terminal row when Runtime already classifies it as `Final`. Do not infer a boundary from `CompletedAt`, raw `FinishReason`, session status, idle state, prompt count, timestamps, parent IDs, detach, or recovery. |
| P2 | All rows after the latest semantic terminal row remain ordinary/raw. This includes one prompt, multiple prompts, follow-ups, partial assistant text, reasoning, tools, and an abandoned or aborted suffix for which no persisted terminal row exists. |
| P3 | A later prompt received while the suffix is raw simply extends that suffix. The implementation does not decide whether it was a follow-up or a new logical run. If a later terminal row appears, it closes the entire suffix since the previous terminal boundary. |
| P4 | Within a completed interval, chronological user prompts divide presentation segments. Each prompt remains top-level. Eligible intermediate `Working` rows after that prompt and before the next prompt or interval terminal are grouped under one collapsed `Working` disclosure. |
| P5 | The interval's terminal row remains top-level outside the final `Working` disclosure. Existing successful, cancellation, failure, and interruption presentation is reused only when such a semantic terminal row already exists. Projection does not synthesize terminal outcomes. |
| P6 | Empty segments produce no `Working` disclosure. A passive `Continued with follow-up` row appears before a later prompt only when the preceding segment contains nonempty eligible work; no orphan continuation row is emitted. |
| P7 | Multiple completed intervals in the current semantic transcript are projected independently. A terminal row closes only the interval since the previous terminal row. |
| P8 | Reattach, reopen, process restart, snapshot/import, and a newly opened pane perform the same pure projection. They do not manufacture interruption, terminal cause, run membership, or collapse authority. |
| P9 | Previously completed history, replay/revert semantics, compaction descriptors, selected historical regions, copy/tool actions, unread behavior, and terminal wording remain unchanged except for the directly controlled current-row `Working` grouping. |
| P10 | Stable child message/display identities are preserved before and after grouping. Only the enclosing `Working` disclosure receives a deterministic collision-free group identity derived from the segment prompt stable id plus that run's first original child stable id. Never encode child identity into a delimiter protocol or replace physical/action identity during grouping. |
| P11 | The implementation is internal and display-only. It adds no D1 metadata, prompt-payload change, run registry, provenance index, pending-event queue, alias map, journal, second transcript body, snapshot field, admission gate, polling/retry, public run API, sidecar change, compatibility migration, or Avalonia Developer Tools. |

## Explicit Product Tradeoff

An unfinished suffix without a persisted semantic terminal row may remain raw permanently. That is accepted behavior, not a recovery gap.

If another prompt is later appended, it remains part of the same raw display suffix. If a semantic terminal row eventually appears, the full suffix is then projected into prompt-based segments. The display never guesses a missing historical boundary.

## Terminology And Ownership

- **Terminal boundary:** an existing semantic row whose kind is `Final`; this is the only collapse authority.
- **Completed interval:** rows after the previous terminal boundary through the next terminal boundary.
- **Raw suffix:** rows after the latest terminal boundary, or the whole transcript when no terminal boundary exists.
- **Prompt segment:** one user prompt plus rows after it up to the next user prompt or the interval terminal.
- **Eligible work:** existing lower-classifier `Working` rows with visible content; user prompts, the terminal row, replay/summary rows that are not already work, and contentless rows are not newly hidden.
- Runtime owns the pure semantic-row projection.
- Controls owns rendering the projected rows, disclosure state, selection/focus, actions, and viewport behavior.
- The lower semantic classifier remains the authority for `Final`, replay, summary, revert, protocol, and baseline `Working` facts.

## Adopted Design

### D1 — Preserve the lower classifier

Do not change `OpenCodeTranscriptSemanticClassifier` terminal rules, replay/source identity, summary/revert handling, or public semantic-row contracts merely to implement this feature.

### D2 — Add one pure terminal-bounded projector

The projector accepts the ordered lower semantic rows and returns projected rows without session state or I/O.

Its algorithm is:

1. Scan rows in order and identify existing `Final` rows.
2. For every completed interval ending at a `Final`, preserve chronological order and prompt boundaries.
3. Keep user prompts and the interval terminal top-level.
4. Keep eligible lower `Working` rows as `Working` within their prompt segment.
5. Preserve every child's original stable identity.
6. Insert a continuation row only for a completed nonempty segment followed by another prompt in the same interval.
7. Demote lower `Working` rows in the raw suffix to ordinary presentation so the suffix remains fully expanded.

The projector does not read session status, message metadata keys, parent IDs, transport IDs, timestamps, snapshots, or Controls state.

### D3 — Current semantic rows only

Apply the projector only at the shared current-row classification boundary used by initial current hydration, current convergence, and live current publication.

Preserve the merged `9e088d67` boundary:

- compaction `MarkerId` remains the physical source message ID;
- exact selected-region convergence does not replace `CurrentRows`;
- selected historical region rows remain on existing lower classification and are not reinterpreted by this feature.

### D4 — Contiguous per-prompt grouping

Controls groups contiguous projected visible `Working` rows after one prompt until the next non-visible-`Working` row. A contentless `Working` row remains top-level and may split one prompt into multiple maximal visible runs. Each enclosing disclosure identity derives from the preceding prompt's existing stable ID plus that run's first original child stable ID. Child message IDs, stable IDs, action IDs, tool IDs, and replay/source identities remain unchanged.

No Runtime-to-Controls packed ID codec is introduced.

### D5 — Minimal continuation presentation

Reuse the existing compact muted protocol-row precedent for `Continued with follow-up`:

- transparent and borderless;
- non-focusable;
- no icon, action, copy affordance, disclosure, or nested scroller;
- automation name matches visible text;
- existing theme resources and narrow-width wrapping.

### D6 — Existing terminal and completion semantics

The projector consumes existing `Final` rows and does not create, relabel, or persist cancellation, failure, interruption, or success.

Controls continues to use Runtime's authoritative semantic `Final` rows for successful footer/unread behavior where that contract already applies. Continuation and `Working` rows never create successful completion unread.

### D7 — Stable interaction behavior without new systems

Preserve child identities so existing selection, focus, tool/reasoning expansion, copy/actions, and viewport anchors continue to target the same child before and after regrouping.

If an actively focused nonempty selection would be hidden when a completed interval collapses, reuse the existing direct disclosure/expansion mechanism for only its containing group. Do not add recursive ownership, alias tracking, in-place collection reconciliation, or a separate selection state system.

## Removed And Rejected Designs

Historical clarification: the failed-attempt wording in the prior plan revision referred to the older D1/provenance generation. That generation was removed before the current terminal-bounded candidate was authored. The inherited nine-file production candidate reviewed by the terminal Runtime and Controls source scouts is the current QA candidate and must not be reset to `HEAD`.

Specifically rejected:

- `opencodeavalonia_run_root_prompt_id` or any replacement run-root metadata;
- prompt payload or optimistic-message provenance changes;
- prospective event admission and settled-run mutation gates added for this display feature;
- run membership reconstruction, provenance normalization, alias/source lineage, retired-root maps, or pending-event quarantine;
- inferred or synthesized recovery interruption used to authorize collapse;
- current-run paging added solely to find a marked root;
- Runtime/Controls packed segment-ID protocols;
- Controls-side D1 parsing, physical-alias ownership, selected-history filtering, broad recursive selection restoration, or in-place collection reconciliation;
- changes to the lower semantic classifier made solely to support marked-run provenance;
- all prior failed candidates and barrier-driven repairs in the current dirty tree.

## End-To-End Mechanism Map

| Edge | Current source surface | Planned disposition |
| --- | --- | --- |
| Lower semantic classification | `OpenCodeTranscriptSemanticClassifier` | Preserve existing `Final`, `Working`, replay, summary, revert, and protocol classification. |
| Current classification seam | Current hydration, current convergence, and `PublishLiveTranscriptBaseline` paths in `OpenCodeRuntimeSession.Windowing` | Route all three through one terminal-bounded projection helper. Keep selected exact scopes unchanged. |
| Completed interval detection | Ordered `TranscriptBaseline.CurrentRows` candidate | Partition only at existing semantic `Final` rows. |
| Raw suffix | Rows after latest `Final` | Present every row expanded; demote lower `Working` rows to ordinary presentation without changing child identity. |
| Prompt segmentation | User-role semantic rows inside one completed interval | Prompt rows divide contiguous work groups; do not infer logical run membership. |
| Working presentation | Existing Controls semantic projection and Working detail item | Create one disclosure per nonempty contiguous prompt segment; host ID from prompt, children unchanged. |
| Continuation presentation | Existing protocol notice family | Insert passive `Continued with follow-up` only between completed nonempty segments. |
| Terminal rendering | Existing `Final` row rendering | Keep final/outcome top-level; do not create or reinterpret terminal facts. |
| Recovery/reopen | Same ordered semantic rows after hydration | Re-run the same pure projection; no recovery-specific branch. |
| Interaction preservation | Existing expansion, selection, copy/tool, and viewport seams | Reuse stable child identities and existing direct disclosure mechanics; no general new subsystem. |

## Earliest Falsifier

Before expanding implementation beyond the pure projector and minimal grouping seam, prove this representative sequence:

```text
Prompt A
Working-classified intermediate A
Prompt B
Working-classified intermediate B
Final B
Prompt C
Working-classified intermediate C
```

Required result:

- the completed interval through `Final B` renders Prompt A, one collapsed Working A, continuation, Prompt B, one collapsed Working B, then Final B;
- Prompt C and intermediate C remain fully raw because no later `Final` exists;
- child stable/action identities are unchanged;
- reopening from the same rows produces the identical projection.

Failure of this proof blocks continuation, broad selection, recovery, and documentation expansion; repair the pure projection rather than adding authority or state.

## Implementation Sequence

### Phase 0 — Remove every failed attempt (complete before current source generation)

- The older D1/provenance candidate was removed before the current terminal-bounded source generation.
- No helper, metadata key, codec, admission gate, recovery flag, or rejected UI machinery was retained.

### Phase 1 — Implement the pure projection

- Add one small internal pure helper over ordered semantic rows.
- Preserve lower-classifier output for completed intervals except for prompt-segment grouping/continuation.
- Demote `Working` rows only in the raw suffix.
- Preserve row order, child stable IDs, `SourceMessageId`, `OwnerMarkerId`, message objects, actions, and terminal facts.
- Apply the helper at all current-row classification sites and nowhere in selected historical classification.

### Phase 2 — Implement minimal Controls grouping

- Group contiguous `Working` rows by the preceding prompt in the projected order.
- Keep child identities unchanged and derive only the disclosure host identity from the prompt.
- Render the passive continuation through the existing protocol notice family.
- Reuse current synchronous reconciliation, expansion, selection, copy/tool, and viewport behavior.

### Phase 3 — Proof, documentation, and handoff

- Add focused Runtime and Controls tests for the proof matrix below.
- Update `docs/reference/transcript-projection.md`, `docs/reference/control-contract.md`, and `docs/architecture/current-state.md` to the final validated behavior.
- Update this ledger and `plans/README.md` only after final evidence exists.
- Run required validation and create the normal local task-branch handoff commit.

## Focused Proof Matrix

| Area | Required proof |
| --- | --- |
| No terminal rows | Entire transcript remains raw; no Working or continuation. |
| Active suffix | Completed earlier intervals collapse; every row after latest Final remains raw. |
| Single prompt completion | Prompt, optional Working, Final; final remains top-level. |
| Multiple prompts before one Final | One optional Working per prompt segment, continuation only after nonempty prior work, one final outside. |
| Multiple completed intervals | Each Final independently closes only its preceding interval. |
| Later completion | A previously raw multi-prompt suffix collapses only when a new Final row appears. |
| Recovery/new pane | Identical semantic rows produce identical projection; no synthetic interruption or recovered run identity. |
| Abandoned/aborted no-Final suffix | Remains raw indefinitely and after recovery. |
| Empty segments | No empty Working and no orphan continuation. |
| Existing terminal outcomes | Existing Final cancellation/failure/interruption rows remain outside Working with unchanged wording; projector creates none. |
| Identity | Working host identity is prompt-derived; every child stable/message/action/tool identity is unchanged. |
| History boundaries | Selected compaction regions and exact-scope classification remain unchanged; current rows are not duplicated. |
| Controls behavior | Existing expansion, selection, focus, copy/tool actions, viewport anchoring, automation, narrow width, theming, and single vertical scroller remain intact. |

## Validation Route

1. Focused deterministic Runtime projection tests for no-final, one-final, multiple-final, multiple-prompt, empty-segment, and later-final sequences.
2. Focused Avalonia headless Controls tests for contiguous grouping, child identity, continuation presentation, selection/focus, copy/tool, and viewport behavior.
3. `dotnet build OpenCodeAvalonia.sln -m:1`.
4. `bash scripts/run-fast-tests.sh`.
5. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeReconnect"` for identical reattach projection from persisted semantic rows.
6. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptRendering"`.
7. `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptScroll"`.
8. Run the complete sidecar-aware slow suite because shared Runtime/Controls transcript projection is touched.
9. Run docs hygiene, conflict-marker scans, final diff/status/staged review, secret/generated-artifact checks, and completion-integrity review.

No external provider or LLM-response evaluation is authorized or needed. Interactive UI launch is not routine validation. Windows-native visual/accessibility proof remains operator-owned and is `not run` unless separately performed.

### QA Validation Evidence — 2026-07-25

- Focused Runtime terminal projection: 14/14 passed (13 pure projector cases plus hydration/live-convergence integration).
- Focused Controls projection/interaction: 8/8 passed after the reached presentation-owner inventory was updated to use real-prompt authority and prompt-plus-first-child host identity.
- `dotnet build OpenCodeAvalonia.sln -m:1`: passed with 0 warnings and 0 errors in 11.90 seconds.
- Canonical fast route: final rerun passed Core 34, Runtime 1,386 with 8 expected platform skips, Controls 554, DebugHost 85, Zellij SampleHost 327, LSP Broker 13, and deterministic LiveSmoke 24 (2,423 passed, 8 skipped, 0 failed). The first fast run found one stale current-owner fixture and one Avalonia headless isolated-application thread-affinity failure. The owner fixture was repaired and passed exact reproof; the headless failure passed exact reproof without code change and did not recur in the final fast route.
- Sidecar-aware `Risk=RuntimeReconnect`: 1/1 passed.
- Sidecar-aware `Risk=TranscriptRendering`: 106/106 passed.
- Sidecar-aware `Risk=TranscriptScroll`: 19/19 passed.
- Complete sidecar-aware slow suite: Runtime 19/19 and Controls 21/21 passed.
- Every sidecar-aware route provisioned and verified the current portable `linux-x64` app-local custom sidecar; no fake, ambient, or official sidecar substitution was used.
- Windows-native visual/accessibility/lifecycle validation and interactive UI launch: not run; operator-owned outside WSL. External provider/LLM evaluation: not applicable and not run.

## Flat Done Ledger

- [x] Merge latest `origin/dev` production baseline `9e088d67` into the task branch as `77278742`.
- [x] Establish that existing semantic `Final` rows already provide the required display boundary.
- [x] User selected terminal-boundary-only projection and accepted a permanently raw suffix when no terminal row exists.
- [x] Reject D1, logical-run reconstruction, prospective admission, inferred recovery boundaries, and provenance/alias systems for this display feature.
- [x] Record and remove the older D1/provenance failed production generation before authoring the current candidate.
- [x] Replace the active plan with this terminal-bounded projection route.
- [x] Verify the current inherited nine-file source candidate contains no rejected D1/provenance machinery.
- [x] Implement the pure current-row projector without changing lower classification or event/session mechanics.
- [x] Implement minimal prompt-contiguous Controls grouping and passive continuation presentation.
- [x] Add focused Runtime/Controls proof: 13 pure Runtime projector cases, 1 Runtime hydration/convergence integration case, and 8 Controls grouping/rendering/interaction/owner-inventory cases pass.
- [x] Update current-state, transcript, control, and plan-index documentation after focused validated behavior exists.
- [x] Run build, focused, canonical fast, matching sidecar-aware risks, and all-slow validation.
- [x] Complete final docs/hygiene, generated-artifact, secret/private-data, conflict, and completion-integrity checks.
- [x] Complete fresh terminal Runtime and Controls source reviews; both traversed reached production siblings and classified P1-P11 present before executable QA.
- [x] Inspect final source/docs/tests/status/diff/staged state and create the normal local task-branch handoff commit.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Manual decision/resource | Bypass/fallback | Confirmation | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- |
| Collapse authority | Deterministic display and recovery | Choose terminal-only boundary versus inferred run recovery | No inference; raw suffix is accepted | User selected terminal-only boundary | Clear | Implement only from existing semantic Final rows |
| Older failed source generation | Minimal reviewable implementation | Decide patch versus discard | Older D1/provenance candidate was discarded before the current source generation | User handoff and completed source reviews identify the current terminal-bounded candidate as QA-authorized | Clear | Preserve and validate the inherited terminal-bounded candidate |
| No-terminal recovery | Abandoned or interrupted suffix presentation | Accept raw indefinite suffix | Leave suffix raw; do not synthesize interruption for collapse | User accepted simpler consistent behavior | Clear | Prove identical open/reopen projection |
| Exact sidecar artifact | Persisted semantic-row behavior on reattach | Current-RID sidecar provisioned by normal validation route | No fake/ambient/official substitute | Existing repo policy | Clear; RuntimeReconnect, transcript risks, and all-slow passed with verified app-local `linux-x64` artifact | Preserve evidence in the local handoff |
| Interactive/manual UI | Optional visual/accessibility confirmation | Separate Windows-native operator context | Automated headless/rendering/scroll proof | Not requested | Clear for local implementation | Report Windows manual proof as not run |
| Publication | Remote integration | Explicit later push authorization | No push | Not requested | Clear | Keep validated work in a local task commit |

Manual blocker/bypass ledger: clear for implementation. No recovery or authority bypass is hidden; the raw no-terminal suffix is the selected product behavior.

## Expansion Options

The following are excluded from current scope and must not influence implementation completion:

- inferred interruption or collapse during recovery without a semantic terminal row;
- D1 or any persisted logical-run/prompt-membership metadata;
- distinction between follow-up and new run inside one raw suffix;
- per-event provenance tracking, buffering, or settled-run admission policy;
- public run/segment APIs;
- storage journals, second transcript bodies, or snapshot run state;
- recursive selection ownership or broad collection reconciliation;
- new terminal cards, icons, actions, scrollers, or accessibility systems.

Promote one only through a new explicit human decision backed by a concrete current requirement.

## Locked Resume Handoff

1. Preserve plan and integration commits.
2. Preserve the current inherited terminal-bounded production candidate; only the older D1/provenance generation was rejected and removed.
3. Continue QA from the current candidate over the integrated `9e088d67` production baseline.
4. Keep implementation limited to terminal-bounded pure projection over current semantic rows.
5. Do not add D1, run identity, event admission, recovery inference, paging-to-root, alias/provenance machinery, or packed IDs.
6. Keep the raw suffix raw on every open/reopen until an existing semantic Final appears.
7. Preserve selected historical classification, child identities, existing terminal semantics, and current Controls interaction behavior.
8. Gate broader implementation on the earliest falsifier, then test, document, validate, review, and create the normal local task commit.

Focused and canonical executable validation, final hygiene reconciliation, and the local task handoff are complete. Publication was not requested.
