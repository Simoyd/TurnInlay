# Task Row State Indicator Plan

Date: 2026-07-26

Task ID: `TASK-ROW-STATE-INDICATOR-2026-07-26`

Status: **reopened logical attempt 2 direct QA repair and evidence complete; normal additive local handoff commit prepared**

Baseline: `origin/dev` / `7baa8ba5e9623cd5b984e2a0ac9bf365d937679e` in retained planning worktree `/home/operator/source/repos/worktrees/task-row-state-plan`, branch `ai/plan-task-row-state`.

## Decisions for Review

- **D1 — adopted for review:** Running uses the same `0.9s` infinite linear rotation cycle as the existing local startup-spinner precedent. Scope is the realized Running indicator only; Pending and terminal indicators remain static. Controls owns the choice; no public contract fixes the cycle duration. It is a reversible style-only value and is covered by AXAML compilation plus Running-only class-selection/teardown proof. No alternate animation path was added.
- **D2 — latest user decision, used in reopened follow-up:** A canonical Pending Task that cannot qualify for trusted title specialization uses the TUI-safe passive `~` plus `Delegating…` placeholder. Controls owns this bounded presentation path; it suppresses untrusted title, agent, description, and activity while retaining normalized literal `Pending` in assistive, detail, and diagnostic consumers. It replaces the prior generic Pending fallback and prior visible `⋯`, is reversible in Controls presentation, and is covered by direct presentation, headless template, lifecycle, and snapshot semantic proof.
- **D3 — latest user decision, used in reopened follow-up:** The existing Running arc keeps its authored 8×8 local coordinates and rotates around the existing 8×8 Grid center. `Stretch=None` removes fitting; no CenterX/CenterY offset, measurement path, timer, second algorithm, package, or layout animation is added. Controls owns the realization; the fixed geometry is covered by headless object-property proof and snapshot inspection.

## Blockers

None for deterministic implementation/QA. Windows-native interactive visual acceptance remains operator-owned and is not required for this Controls/headless completion scope.

## Human Decisions

None outstanding.

## Reopened Follow-Up Authority And Scope

The latest user request reopens this same Task-row mechanism at stable baseline `86afa326a347ccc2fbaa181d498a2122b1c4a944`. It supersedes only the prior Pending `⋯` choice, the exclusion of a practically unqualified canonical Pending Task fallback, and the spinner arc's prior `Stretch=Uniform` realization. All other one-Button, Task-only, exact-title qualification, literal assistive state, title trimming, activity alignment, no-timer/no-package, declarative Running animation, shared top-level/Working/recall, generic non-Pending, and lifecycle behavior remains locked.

The sections from **Prior Accepted Outcome** through **Prior Acceptance Criteria** retain the accepted first implementation and its QA history. Within those explicitly historical sections, `⋯` and universal generic Pending fallback wording describe superseded behavior rather than current truth. Current implementation and acceptance are defined only by this reopened section, the latest user packet, current docs, source, tests, and refreshed evidence.

The reopened packet began as strategy generation 1, logical attempt 1, with zero counted canonical completion-claim failures and no prior root-cause investigation. Its canonical QA completion claim at `d9febb7a371197c98ca7c13c7960bbd6570999ee` was then directly disproved by a complete fresh QA review: indicator-bearing Task automation names and tooltips carried literal normalized state, but the Button HelpText producer carried only Enter/Space guidance plus optional trusted activity. That review closes logical attempt 1 and counts as the first material failure in strategy generation 1. Current work is strategy generation 1, logical attempt 2, counted failures 1, with the root cause already resolved and no investigation barrier. The earlier first-feature QA closure miss at `f9d73d13` and additive docs repair at `86afa326` remain preserved below as prior packet history; they are not erased or independently recounted into this reopened packet.

### Reopened acceptance set

- **A1:** Canonical unqualified Pending Task renders passive `~` plus `Delegating…`, no visible Pending suffix, and no untrusted agent/description/title/activity disclosure.
- **A2:** Qualified specialized Pending Task renders `~` before trusted `<Agent> Task — <description>`; no current Task product/test/doc/snapshot truth uses `⋯` outside clearly labeled historical prose.
- **A3:** Both Pending paths retain normalized literal `Pending` in automation, tooltip/help, expanded raw status/details, and diagnostics; the placeholder ignores arbitrary display-descriptor status.
- **A4:** Exact Task qualification/replacement authority is unchanged. Unqualified non-Pending Task rows and non-Task tools retain current literal behavior. Core, Runtime, samples, upstream, and public APIs remain unchanged.
- **A5:** Qualified Running Task uses only the existing declarative animation, with one 8×8 arc authored around `(4,4)`, `Stretch=None`, and the existing centered Grid render transform.
- **A6:** One disclosure Button retains marker, input/focus/automation ownership, expansion persistence, details/actions, title ellipsis, density, and optional trusted activity alignment. The placeholder reuses the passive indicator/gap slots.
- **A7:** Top-level, Working, and recalled-compaction consumers share one realization; Pending-placeholder → Running → Completed/Error replacement uses existing immutable same-key rendering and focus/expansion behavior.
- **A8:** Current deterministic tests, semantic snapshot preflight, inspected 900×700 and 360×700 images, docs, routing, ledger, and committed tree agree with A1–A7.
- **A9:** Focused, solution build, matching `Risk=TranscriptRendering`, snapshot, and canonical fast proof pass at the final candidate. Windows-native motion/assistive proof is honestly `not run`; Runtime/sidecar slow proof is `not applicable` for this Controls-only change.
- **A10:** Final Git state/diff/history/staging/secret/conflict checks pass and a normal task-scoped local commit is created without push, merge, root mutation, cleanup, or Windows interop.

### Reopened mechanism and causal signature

Producer remains canonical `OpenCodeToolMessagePart.ToolName` plus authoritative `OpenCodeToolStatus`. `TryCreateTaskBody` remains the only trusted title-specialization authority; `CreateBody` owns the safe unqualified Pending placeholder. `OpenCodeToolPresentation` hands immutable specialization/placeholder facts to `OpenCodeToolDetailViewItem`; expanded status and assistive strings remain literal consumers; the shared AXAML template binds marker/indicator/literal/title/activity; the existing style owns the only animation; render fingerprints and expansion keys own replacement lifecycle. Top-level, Working, and recalled compaction are same-template consumers. Unqualified non-Pending Task and non-Task rows remain generic alternate dispositions.

Selected causal signature: canonical Task identity plus enum status; primary path is unqualified Pending placeholder or qualified Task indicator; lifecycle is immutable same-key replacement; handoff is existing shared bindings; alternate path is generic non-Pending behavior; focused falsifier is headless Controls presentation/layout/lifecycle proof. Reduction Check remains **not-triggered**: the candidate removes Stretch fitting and adds one direct internal presentation fact without another state owner, lifecycle, synchronization path, alternate algorithm, timer, package, or fallback.

### Reopened follow-up flat done ledger

- [x] Verify exclusive retained worktree/branch, exact `86afa326` baseline, and three-file inherited production dirt before mutation.
- [x] Rebuild producer-to-consumer, sibling, test, snapshot, diagnostics, docs, and validation-route inventory.
- [x] Run the earliest representative proof for unqualified Pending, qualified Pending, and fixed Running geometry/animation activation; passed 3/3.
- [x] Add focused placeholder presentation/template, literal assistive/detail, geometry, and Pending → Running → terminal lifecycle proof.
- [x] Update semantic snapshot fixture/preflight for both Pending paths and unqualified non-Pending fallback.
- [x] Reconcile current docs and plan routing; preserve prior accepted history while marking superseded Pending prose historical.
- [x] Run consolidated focused proof and exact reruns for any failures; passed 54/54 with no failed-test rerun needed.
- [x] Run solution build and matching helper-driven `Risk=TranscriptRendering` proof; passed 0-warning build and 106/106 risk tests.
- [x] Generate semantic snapshot proof at 900×700 and 360×700 and directly inspect both images.
- [x] Run canonical `bash scripts/run-fast-tests.sh`; passed 2,463 tests with 8 platform skips and no failures before this evidence-only ledger update.
- [x] Complete final gap/diff/status/staging/conflict/private-content/history review and prepare the normal local task commit; the non-self-referential commit identity and post-hook state are reported in the external QA receipt.
- [x] Record the reopened packet's first counted QA failure at `d9febb7a`, close logical attempt 1, and start strategy-generation-1 logical attempt 2 without erasing prior history.
- [x] Directly add normalized literal Task state to the existing HelpText producer only for qualified Pending/Running/Completed/Error and the controlled unqualified Pending placeholder; keep generic HelpText and trusted guidance/activity wording unchanged.
- [x] Run the earliest producer/headless HelpText proof before broad work; passed 7/7 in 1 s.
- [x] Run the affected presentation and top-level/Working/replacement/activity/recall shared-consumer proof; passed 55/55 in 2 s.
- [x] Run final solution build, matching `Risk=TranscriptRendering`, canonical fast suite, docs checks, and exact snapshot applicability disposition. The first solution build hit transient PDB locks and the exact rerun passed; the first fast suite had one unrelated headless initialization race whose exact rerun passed; the exact-final-tree fast rerun follows this ledger update and is reported externally.
- [x] Complete final A1-A10/mechanism/diff/status/staging/conflict/private-content/history review and prepare one normal additive local commit without amendment or publication; its non-self-referential identity and post-hook state are reported externally.

## Reopened QA Evidence

- Earliest representative focused route: **passed 3/3 Controls tests in 999 ms**. It directly covered the unqualified Pending `~ Delegating…` placeholder, qualified Pending `~`, and the existing Running declarative-animation class with 8×8 Grid/Path geometry, centered render origin, and `Stretch=None`.
- Consolidated presentation/layout/lifecycle/shared-consumer route: **passed 54/54 Controls tests in 2 s**. Coverage includes literal automation/tooltip/expanded state, untrusted descriptor/activity suppression, exact qualification, generic non-Pending fallback, one-Button interaction ownership, Pending-placeholder → qualified Running → Completed focus/expansion retention, Running teardown, top-level, Working, and recalled compaction realization.
- Exact solution build: **passed** with 0 warnings and 0 errors in `4.11s`.
- Helper-driven matching `Risk=TranscriptRendering`: sidecar preflight/provision **passed** and Controls risk proof **passed 106/106 in 20 s**; other projects correctly reported no matching tests. This remains Controls rendering proof, not a Runtime/sidecar behavior claim.
- `control-tool-projection` semantic preflight and generation: **passed** for exact `900x700` and `360x700` captures; the manifest records matching pixel sizes and `captured` status. Direct inspection confirmed qualified marker-first `~`/fixed arc/`✓`/red `✕`, unqualified `~ Delegating…` without leaked title/activity, generic non-Pending literal status, centered indicator geometry, trusted activity alignment, narrow title/activity ellipsis, one disclosure owner, and normal-width expanded Bash details/actions.
- Canonical fast route before the evidence-only plan update: **passed 2,463 tests with 8 platform skips and 0 failures**. Project totals were Core 36; Runtime 1,394 passed/8 skipped; Controls 575; DebugHost 89; Zellij SampleHost 327; LSP Broker 13; LiveSmoke 24; Controls shaping 5.
- An exact-final-tree canonical fast rerun follows this ledger update and is reported externally without another self-staling plan edit. Windows-native interactive motion/glyph/assistive proof remains **not run** under the WSL boundary and is nonblocking. Runtime/sidecar all-slow behavior proof is **not applicable** because no Runtime/Core/upstream behavior changed.

## Reopened QA Completion Failure And Logical Attempt 2

- **Counted failure:** the canonical logical-attempt-1 QA completion claim at `d9febb7a371197c98ca7c13c7960bbd6570999ee` claimed A1-A10, including literal state in tooltip/help. A complete fresh QA review directly disproved A3/A8 because `OpenCodeToolPresentation.AutomationHelpText` omitted the literal state even though automation name, tooltip, expanded status, diagnostics, docs, and visible indicators were correct. This is the first counted material failure in strategy generation 1 and closes logical attempt 1.
- **Direct repair:** logical attempt 2 extends only the existing assistive string consumer after normalized `FormatStatus(...)`. Qualified Task rows and the safe unqualified Pending placeholder now append `Current task status: <Pending|Running|Completed|Error>.` after the unchanged Enter/Space guidance and before unchanged optional trusted activity wording. Generic non-indicator tool HelpText remains exactly unchanged. No title, description, agent, raw input, descriptor status, child fact, new owner, lifecycle, synchronization, alternate path, limit, package, or public API enters the mechanism.
- **Tests:** producer tests assert positive literal HelpText state across qualified Pending/Running/Completed/Error, exact safe unqualified Pending HelpText with trust suppression, and byte-exact generic HelpText non-regression. Headless tests traverse the same four qualified siblings plus the unqualified Pending Button binding; the trusted-activity assertions preserve guidance, literal Running state, bounded output, and optional activity wording.
- **Earliest proof:** the direct producer/headless route passed 7/7 in 1 s before plan or broad-validation work. The affected presentation plus top-level, nested `Working`, same-key replacement, trusted activity, and recalled-compaction route then passed 55/55 in 2 s.
- **Docs and snapshots:** current accessibility, control-contract, transcript-projection, current-state, snapshot-playbook, and plan-routing wording already requires literal state in HelpText and remains accurate. `plans/README.md` already routes this active plan and needs no change. Snapshot semantic generation and direct image inspection are **not applicable** to this repair because only the non-rendered Button automation HelpText string changes; AXAML, visible presentation facts, layout, styles, fixture, and semantic snapshot preflight are byte-identical to `d9febb7a`, so that candidate's inspected 900x700/360x700 evidence remains applicable. Final validation and Git evidence are recorded below without rewriting this failure history.
- **Broad proof:** the first solution build encountered transient Avalonia/MSBuild PDB locks in DebugHost and Zellij SampleHost; its exact unchanged rerun passed with 0 warnings and 0 errors in 7.62 s. Helper-driven sidecar preflight/provision passed and `Risk=TranscriptRendering` passed 106/106 Controls tests in 21 s. The first canonical fast route passed all 575 affected Controls tests and 2,462 other tests but encountered one unrelated DebugHost Avalonia.Headless dispatcher-ownership initialization race; the exact failed test rerun passed 1/1 in 767 ms. An exact-final-tree canonical fast rerun follows this final ledger update and is reported externally without another self-staling plan edit.
- **Precommit proof:** `git diff --check`, conflict/unmerged scans, changed-file secret-pattern scans, task-file classification, staged-diff inspection, full `d9febb7a`-to-candidate diff review, and recent-history review passed. Only the Controls producer, two Controls test files, and this plan are intended. Existing ignored `.ui-snapshots/`, `artifacts/`, and sample build directories remain transient and untracked; none is staged or candidate-relevant.
- **Strategy accounting:** strategy generation 1; logical attempt 2; counted failures 1; no prior root-cause investigation; no independently applied counter increment in this attempt. The selected causal signature is unchanged and the Reduction Check remains **not-triggered** because this is one direct string projection repair with no material footprint expansion.

## Prior Accepted Outcome (Historical; Pending behavior superseded above)

Replace the far-right literal status on exact foreground Task transcript rows with a compact TUI-like state indicator immediately after the existing `+` / `-` disclosure marker. Keep the complete Task title as the final stretch element so it remains naturally left-aligned and uses ordinary trailing ellipsis without custom measurement.

Target first-line grammar:

```text
[+/-] [state] [<Agent> Task — <description>…]
```

State mapping:

| Normalized Task status | Visible indicator | Behavior |
| --- | --- | --- |
| `Pending` | `⋯` (U+22EF, midline horizontal ellipsis) | Static, muted, vertically centered. |
| `Running` | Small rotating arc | Declarative Avalonia render-transform animation only. |
| `Completed` | `✓` | Static, muted success indicator. |
| `Error` | `✕` | Static error-colored failure indicator; no enclosing circle. |

## Prior Locked User Decisions (Historical; Pending behavior superseded above)

- Keep the existing `+` / `-` disclosure marker at the very start of the line.
- Put the Task state indicator in the next fixed slot.
- Remove visible `Pending`, `Running`, `Completed`, and `Error` words from specialized Task row headers.
- Keep `<Agent> Task — <description>` after the state indicator as one normal stretch/ellipsis title surface.
- Use `⋯`, an animated spinner, `✓`, and red `✕` for Pending, Running, Completed, and Error respectively.
- Do not use a circled-X icon.
- Do not add manual timers, dispatcher ticks, frame counters, view-model animation loops, or width-measurement logic.
- Retain literal state and expanded/collapsed semantics in automation and tooltip text.

## Current Problem And History

- Commit `e8dad3b2` removed the far-right gap by combining the Task body and status into one inline header.
- Commit `b5345d8a` later restored the shared `Auto,*,Auto` marker/body/status layout so literal statuses could never trim at narrow widths. This was not a Git revert, but it semantically reintroduced the reported alignment problem.
- Current `OpenCodeControl.axaml` therefore stretches the body column and reserves a final `Auto` status column, placing `— Running` or `— Completed` at the far edge.
- Current tests, snapshot semantic preflight, `docs/reference/transcript-projection.md`, and `docs/reference/accessibility-acceptance.md` intentionally lock that reserved literal-status behavior and must change coherently rather than leaving a source-only visual patch.

## Scope

### In scope

- Specialized exact Task rows projected through the existing Task replacement path, including exact live-origin and verified completed-receipt presentation.
- The shared top-level, expanded `Working`, and compaction-recall tool-row template consumers.
- Internal Controls presentation state needed to bind one of the four indicators from authoritative `OpenCodeToolStatus`.
- Task-row XAML layout, declarative spinner style, theme-resource use, automation/tooltip wording, focused tests, snapshots, and current documentation.
- Preservation of balanced-middle trimming for the optional Task activity line.

### Explicitly out of scope

- Generic/ambiguous Task tool rows that do not qualify for specialized Task replacement.
- Non-Task known tools, unknown tools, Todo rows, task-progress chips outside the transcript, session header status, and sample-host shell chrome.
- Changes to `OpenCodeToolStatus`, Runtime status derivation, Core contracts, sidecar/upstream code, persistence, snapshots, or public host APIs.
- A new icon package, `ProgressRing` dependency, Avalonia Developer Tools, custom drawing engine, composition subsystem, or general animation service.
- A distinct Aborted/Cancelled Task state. The normalized model has only Pending, Running, Completed, and Error; interruption remains Error presentation unless a future promoted contract adds a distinct state.
- A host-configurable animation/reduced-motion API or formal accessibility certification.

## Prior UI Affordance Precedent Brief (Historical; latest accepted brief is summarized in D2-D3)

### External precedent

- The selected OpenCode TUI Task renderer places status before the title: running Tasks use the shared leading spinner; completed Tasks use `✓`; title content remains `<Agent> Task — <description>`; literal `Running`/`Completed` suffixes are absent.
- The TUI spinner uses animated Braille frames and a static `⋯` fallback when animations are disabled. This plan adopts the status-before-title structure and static midline ellipsis vocabulary, not terminal-specific frame rendering.
- The current TUI error path emphasizes the row/icon with error color and expandable error details. It does not establish a circled-X Task icon. The user selected a plain red `✕` as the Avalonia failure marker.
- Avalonia render transforms are the appropriate inexpensive animation mechanism because they do not alter layout each frame. Declarative style animation lets Avalonia own scheduling and lifecycle.

### Local precedent and constraints

- `OpenCodeControl` already has a declarative infinite `RotateTransform.Angle` style animation for `StartupSpinner`; no application timer drives it.
- Transcript reasoning, `Working`, compaction, generated-context, and tool rows use one leading `+` / `-` marker with the same marker width and content gap.
- Tool/Task expansion is owned by one focusable disclosure Button with pointer, Enter, Space, focus, tooltip, and automation behavior. The state indicator must not become a second focus or click target.
- The Task activity line is a passive second row with complete source text, tooltip, and balanced-middle collapse. Under the new first-line slots, it aligns with the Task title rather than beneath the status indicator.
- Existing theme brushes own muted and error colors. No hard-coded status palette or host-side template fork is needed.

### Recommended pattern

- Retain one disclosure Button.
- Arrange specialized Task row content as fixed disclosure marker, fixed state-indicator slot, then one stretch title slot.
- Use a small simple arc visual for Running and declarative rotation of its render transform. Apply the animation only while the row is Running; terminal and pending rows remain static.
- Keep generic/non-Task rows on their current presentation path unless separately promoted.

### Rejected alternatives

- Far-right literal status: reproduces the reported alignment defect.
- Combined `<title> — status` TextBlock: restores adjacency but can trim the status at narrow widths.
- Reordered literal `<Agent> Task — status — title`: workable, but less faithful to the chosen TUI state-indicator presentation.
- Removing or replacing `+` / `-`: contradicts the explicit user decision and weakens the existing disclosure affordance.
- Animated text/Braille frame mutation: adds unnecessary text/layout churn and frame-selection machinery.
- Manual timer, dispatcher callback, or view-model tick: unnecessary lifecycle and UI-thread cost.
- Layout-transform animation: can trigger repeated layout and is unnecessary for a fixed-size spinner.
- New `ProgressRing`/third-party control package: no such dependency is present, and the existing local declarative spinner precedent is sufficient.
- Circled X: rejected by the user and unsupported by current TUI precedent.

### Accessibility and interaction requirements

- The state visual is passive, nonfocusable, and not an independent automation leaf; the disclosure Button remains the sole interaction and assistive owner.
- Button automation includes complete Task title, literal normalized state, and `expanded` / `collapsed` state even though the literal status is no longer drawn.
- Tooltip/help retains complete title, literal state, optional activity summary, and existing Enter/Space guidance.
- State is not color-only: `⋯`, rotating arc shape, `✓`, and `✕` are visually distinct, while automation supplies the literal meaning.
- Pointer, Enter, Space, focus retention/restoration, expansion persistence, child navigation, details/actions, and error expansion remain unchanged.

## Prior End-To-End Mechanism (Historical; current mechanism is stated above)

1. Core/Runtime continue producing authoritative `OpenCodeToolStatus` on the Task tool part and exact Task lifecycle/receipt facts.
2. Existing Task replacement eligibility continues deciding whether a row is specialized. No indicator may upgrade an ambiguous or generic Task row.
3. Controls presentation carries the complete bounded Task body and literal normalized state separately from the visual indicator kind.
4. The specialized Task template binds the disclosure glyph, indicator, and title in that order. The indicator is a pure projection of the normalized status.
5. Running status activates only the declarative render-transform animation. Status replacement removes that running animation state and selects the static terminal indicator without a timer handoff.
6. Top-level, nested `Working`, and recalled compaction Task rows consume the same presentation/template and therefore transition identically.
7. Automation, tooltip, expanded raw status/details, diagnostics, and render invalidation continue using literal status facts even though specialized Task headers omit visible status words.

Ownership remains entirely in `OpenCodeAvalonia.Controls`; hosts, Runtime, Core, and samples do not gain status-animation responsibilities.

## Implementation And QA Outcome

- `OpenCodeToolPresentation.TryCreateTaskBody` is the sole visual-specialization authority; replacement kind alone never selects indicator chrome.
- `OpenCodeToolDetailViewItem` carries the authoritative enum and exposes the minimum internal bindable indicator facts while retaining literal status for automation, tooltip/help, expanded details, diagnostics, and generic rows.
- The shared one-Button template uses an adaptive marker/content grid with a DockPanel header. Generic rows show body plus a complete right-docked literal status; specialized rows replace that status with a passive left-docked indicator and leave the title as the only stretching text. The activity row uses the same indicator-width and existing gap resources so it aligns under the specialized title.
- The initial inherited conditional-grid realization failed the earliest proof at AXAML compile because `Grid.ColumnDefinitions` is not style-settable (`AVLN3000`). QA replaced only that invalid layout realization with the adaptive DockPanel shape; qualification authority, declarative animation, lifecycle, assistive ownership, and focused falsifier stayed unchanged. The exact representative proof then passed.
- Task-truth detail diagnostics normalize the carried `OpenCodeToolStatus` enum rather than reparsing decorated presentation text.
- No Core, Runtime, public API, package, sample, sidecar source, or upstream source change was introduced.

## Strategy Falsifier

Before broad test/doc expansion, add the narrowest headless Controls proof that realizes Pending, Running, Completed, and Error specialized Task rows at normal and narrow widths. It must prove:

- `+` / `-` remains the first fixed slot;
- the state indicator is second and complete;
- the title is last, left-aligned, and trims rather than pushing the indicator;
- no literal Task status word is rendered in the first line;
- only Running selects the animated render-transform style/state;
- activity remains aligned under the title and keeps the existing balanced-middle policy;
- parent Button automation still exposes literal state and expansion semantics.

If this representative proof cannot activate animation declaratively without hidden terminal animations or cannot retain one disclosure/automation owner, stop and reduce the template strategy before adding lifecycle, snapshot, or documentation work. Do not add timers or a second animation algorithm.

## Implementation Shape

### 1. Presentation state

- Derive an internal Task-status indicator projection directly from `OpenCodeToolStatus` in the existing Controls presentation path.
- Preserve literal status for automation, tooltips, expanded details, diagnostics, and generic/non-Task rows.
- Expose only the minimum bindable state needed for the shared template; do not add a public property or host extension seam.
- Ensure same-key status replacement participates in the existing render fingerprint/update path so Running-to-terminal changes repaint without losing expansion or focus state.

### 2. Shared Task-row template

- Give specialized Task rows the selected marker/indicator/title arrangement while preserving the existing generic row path.
- Retain the current marker width, content gap, typography, density, row count, brushes, and one-Button ownership.
- Keep the optional activity line in row 1, aligned at the title start, with its complete tooltip and `BalancedMiddleTextTrimming` behavior unchanged.
- Do not duplicate title text, status text, buttons, or accessibility owners.

### 3. Spinner and terminal indicators

- Use one small fixed-size arc or equivalent simple geometry with a centered `RotateTransform`.
- Apply an infinite linear declarative Avalonia style animation only for Running specialized Task rows.
- Do not animate width, height, margin, grid placement, or any other layout property.
- Pending, Completed, and Error indicators are static; the Running visual becomes non-animated/unrealized when status changes or its row leaves the visual tree.
- Use existing dynamic muted/error resources so themes remain supported.

### 4. Accessibility and documentation reconciliation

- Rewrite the current literal-status reservation rule in `docs/reference/transcript-projection.md` for specialized Task rows while retaining accurate generic-tool wording.
- Update `docs/reference/accessibility-acceptance.md` from visible literal Task status to distinct visual indicators plus literal parent-Button automation/tooltip state.
- Update `docs/architecture/current-state.md` with the resulting current Task-row presentation truth.
- Update `plans/README.md` routing and this plan ledger during implementation/QA handoff as repository policy requires.
- Update `docs/reference/control-contract.md` only if implementation changes a statement there; no public control contract change is planned.

## Proof Plan

### Focused deterministic tests

- Presentation mapping for all four statuses, including literal automation/tooltip state and no invented Aborted state.
- Specialized Task layout at normal and narrow widths: fixed marker, fixed indicator, stretch title, trailing title ellipsis, and no far-right status slot.
- Generic/non-Task rows retain their controlled current behavior.
- Running-only animation activation; Pending/Completed/Error remain static and no manual timer/dispatcher machinery exists.
- Same-key Pending → Running → Completed and Running → Error replacement updates the indicator while preserving expansion and focused disclosure behavior.
- Pointer, Enter, Space, tooltip, automation, and child-navigation behavior remain unchanged.
- Top-level, expanded `Working`, and compaction-recall specialized Task consumers share the same mapping.
- Optional activity summary remains on one passive second row, aligned under the title, with complete tooltip and balanced-middle native collapse.
- Error rows remain visibly non-color-only and retain raw error detail/copy behavior.

### Snapshot and visual proof

- Update the `control-tool-projection` semantic preflight so generic rows and specialized Task indicators are validated according to their separate contracts.
- Capture exact `900x700` and `360x700` headless snapshots in the existing target.
- Inspect both theme/density-relevant frames for marker-first order, centered indicator geometry, title alignment/trimming, activity indentation, terminal symbol legibility, error color, and absence of a far-right Task status.
- A deterministic snapshot can prove geometry and static states, not motion smoothness. Report animated/manual proof separately and honestly.

### Validation route

1. Run the focused presentation/layout/lifecycle tests by exact name or narrow filter.
2. Run matching `Risk=TranscriptRendering` / control-rich-surface tests through the repo-prescribed test route where applicable.
3. Build the solution because AXAML, bindings, and internal presentation members change.
4. Run `bash scripts/run-fast-tests.sh` at the final implementation state.
5. Run the UI snapshot target and inspect generated evidence.
6. Slow selected-sidecar tests are not applicable unless implementation unexpectedly reaches Runtime/Core behavior; do not run them merely for this Controls-only visual change.
7. Windows desktop animation acceptance is operator-owned and should be reported `not run` until a separate Windows-native human context performs it. Do not invoke Windows interop from WSL.

Validation results must be reported only as `passed`, `failed`, `timed out`, `not run`, `blocked`, or `not applicable`.

## Prior Acceptance Criteria (Historical; Pending criteria superseded above)

- **A1:** Specialized exact Task headers show `+/-`, state indicator, and `<Agent> Task — <description>` in that order.
- **A2:** Specialized Task headers draw no literal `Pending`, `Running`, `Completed`, or `Error` suffix.
- **A3:** Pending uses centered `⋯`; Running uses a small declaratively animated arc; Completed uses `✓`; Error uses red `✕` without a circle.
- **A4:** The title is the sole stretch/trailing-ellipsis first-line text and no state indicator is pushed to the far edge.
- **A5:** No product code adds a timer, dispatcher tick, frame loop, width measurement, layout animation, or third-party spinner dependency.
- **A6:** Only visible/realized Running Task rows activate animation; all other statuses are static and terminal replacement stops the running animation state.
- **A7:** One disclosure Button retains `+/-`, pointer, keyboard, focus, expansion, tooltip, automation, detail actions, and navigation behavior.
- **A8:** Parent automation/tooltip exposes the complete title, literal normalized state, and expanded/collapsed state; the indicator does not create a duplicate focus/automation target.
- **A9:** Top-level, nested `Working`, and compaction-recall specialized Task rows share the same presentation and status transitions.
- **A10:** The optional activity line remains complete in source/tooltip, balanced-middle trimmed in rendering, and aligned under the title.
- **A11:** Generic/ambiguous Task and non-Task tool behavior remains unchanged unless a directly reached shared-template correction is necessary and explicitly documented.
- **A12:** Current docs, tests, semantic snapshot preflight, and inspected headless images agree with the new Task-only contract.

## Prior Flat Done Ledger (Historical first-feature closure)

- [x] Trace the reported alignment regression through `e8dad3b2`, `b5345d8a`, current XAML, tests, and docs.
- [x] Confirm current OpenCode TUI Task title/spinner/check precedent and local Avalonia startup-spinner precedent.
- [x] Record the user-selected layout, symbols, no-circle error marker, retained disclosure marker, and no-manual-timer constraint.
- [x] Close current planning scope, same-template consumers, accessibility ownership, proof routes, and exclusions.
- [x] Implement the internal Task indicator projection and specialized shared-template layout.
- [x] Add the declarative Running spinner and static Pending/Completed/Error indicators.
- [x] Reconcile automation, tooltip, expanded status, focus, and update lifecycle behavior.
- [x] Update focused tests, snapshot semantic preflight, current docs, plan routing, and this ledger.
- [x] Run focused, risk-matched, build, snapshot, and canonical fast-suite validation.
- [x] Run `bash scripts/run-fast-tests.sh` at the final exact candidate and record the result below.
- [x] Create the required local task-branch implementation/QA handoff commit; publication is not requested.
- [x] Record the first canonical QA completion claim and its stale-control-contract disproof as one counted strategy-generation-1 QA failure closing logical attempt 1.
- [x] Directly repair the stale universal literal-status statement and confirm all reached current same-mechanism docs agree.
- [x] Run targeted docs-only maintenance proof without ceremonially rerunning the byte-identical product tree.
- [x] Create the normal additive follow-up commit and report its non-self-referential identity in the QA receipt; no amendment, push, merge, or cleanup is authorized.

## Prior QA Evidence (Historical first-feature closure)

- Earliest representative Controls proof: inherited AXAML first **failed** at compile with `AVLN3000`; after the same-mechanism DockPanel repair, the exact rerun **passed 6/6 in 1s**.
- Consolidated focused Controls presentation/layout/Working/recall proof: **passed 51/51 in 1s**. The one reached recalled-width expectation was repaired to retain a complete measured endpoint under the intentionally narrower title-aligned activity width, then its exact rerun **passed 1/1 in 929ms** before the consolidated rerun.
- Focused DebugHost task-truth diagnostics: **passed 5/5 in 1s**, including all four enum-normalized states and the live Running detail capture.
- Solution build: **passed**, 0 warnings and 0 errors in `42.38s`.
- Matching helper-driven `Risk=TranscriptRendering`: **passed 106/106 Controls tests in 19s**; other solution projects correctly reported no matching tests. Sidecar preflight/provision phases passed, but this Controls-only task makes no Runtime/sidecar behavior claim.
- Canonical `bash scripts/run-fast-tests.sh`: **passed 2,460 tests with 8 Windows/platform skips and 0 failures** under the repository `480s` watchdog. Project totals were Core 36, Runtime 1,394 passed/8 skipped, Controls 572, DebugHost 89, Zellij SampleHost 327, LSP Broker 13, LiveSmoke 24, and Controls shaping 5.
- `control-tool-projection` snapshot semantic preflight and generation: **passed** for exact `900x700` and `360x700`; manifest recorded matching pixel sizes and `captured` status. Direct image inspection confirmed all four specialized symbols, dynamic error color, no specialized literal/far-right status, one title-aligned balanced-middle activity row, narrow Task title trimming, generic literal statuses, and retained normal-width expanded Bash details/actions. Static snapshots do not prove motion smoothness.
- Windows-native interactive motion/visual/assistive proof: **not run** under the WSL execution boundary; nonblocking and supplemental.

## Prior QA Completion Review And Direct Repair (Historical first-feature closure)

- The first canonical QA completion claim at `f9d73d13b08debcff6824b79ff5997a5a597da5f` was disproved by the next complete QA review: `docs/reference/control-contract.md` still universally said every first row reserved a complete literal status after the body. That stale sentence contradicted qualified exact Task presentation, the later paragraph in the same contract, production, and the other current docs. This was one counted QA failure in strategy generation 1 and closed logical attempt 1.
- Logical attempt 2 directly repaired that documentation closure miss by separating generic, ambiguous, and presentation-rejected rows (trimming body plus adjacent complete literal status) from successfully qualified exact Task rows (marker, passive state indicator, stretching title, and literal state retained in automation, tooltip/help, expanded details, and diagnostics).
- The complete affected control-contract section and directly reached current-state, transcript-projection, accessibility, snapshot-playbook, and plan-routing wording were reinspected. No second current same-mechanism contradiction was found; older dated plans retain historical pre-indicator behavior as execution evidence rather than current authority.
- This follow-up changes only `docs/reference/control-contract.md` and this plan. Product source, tests, and tools remain byte-identical to `f9d73d13`; therefore product build, tests, `Risk=TranscriptRendering`, and snapshots are **not applicable** to this docs-only follow-up and were not rerun. The preceding QA evidence remains the product proof for the unchanged tree. Windows-native motion/glyph/screen-reader proof remains **not run** and nonblocking; static snapshot smoothness proof remains not applicable.
- Targeted docs maintenance for the repaired tree passed `git diff --check`, the Markdown conflict-marker scan, exact stale universal-status wording scans, affected-doc agreement review, and status/diff/staged/private-content inspection. An initial broader scan also found this section's intentional historical description of the disproved sentence; it is labeled as failure history rather than current behavior. The normal follow-up commit identity is reported in the external QA receipt because a commit cannot self-record its own SHA without amendment; the commit containing this paragraph is the durable local follow-up handoff.
- The selected product causal signature, source of truth, ownership, lifecycle, alternate-path set, and focused falsifier are unchanged. Reduction Check remains **not-triggered** because the disproof exposed only a documentation closure miss and required no retained realization machinery, new owner, lifecycle, synchronization, or alternate path.

Follow-up packet acceptance: A1-A8 remain supported by the unchanged product candidate and retained proof; A9 is closed by agreement across all reached current docs and this plan; A10 is closed by targeted docs proof plus the normal clean additive follow-up commit reported in the external QA receipt.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual resource/decision | Why the agent cannot supply it | Bypass/fallback | Confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Windows desktop motion/visual acceptance | Native desktop spinner smoothness, symbol rendering, and assistive announcement quality | Separate Windows-native operator run | Current WSL policy prohibits Windows interop and operator-owned GUI validation | Deterministic headless geometry/state tests and snapshots are supplemental, not a claim of Windows motion acceptance | Not requested for this completion scope | `not run`; nonblocking | Optionally inspect the committed task rows from a Windows-native operator context |

No bypass is accepted for source, deterministic Controls behavior, automation, generic-row non-regression, docs, or required local validation.

## Expansion Options

- A distinct Cancelled/Aborted indicator only after a promoted normalized status contract exists.
- A host-configurable/reduced-motion animation policy only after a concrete cross-control requirement is promoted; do not create it speculatively in this task.
- Applying state indicators to all known tool rows only through a separate user decision and same-mechanism audit; this plan is intentionally Task-specific.

## Prior Completion Confidence And Next Action (Historical first-feature closure)

Completion confidence: **high after direct QA repair**. The first canonical QA claim was disproved by one stale universal control-contract statement; the additive follow-up now reconciles that statement with source ownership, specialization authority, shared consumers, accessibility ownership, deterministic lifecycle/geometry proof, snapshots, current docs, validation, local handoff, and exclusions. The only intentionally unproven surface is operator-owned native desktop motion/assistive acceptance, which remains supplemental.

Next action: retain the committed task branch/worktree for coordinator review. No push, merge, or cleanup is authorized by this task.
