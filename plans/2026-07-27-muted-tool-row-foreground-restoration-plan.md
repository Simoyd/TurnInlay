# Muted Tool-Row Foreground Restoration Plan

Date: 2026-07-27
Status: QA complete; local handoff committed
Baseline: `origin/dev` / `6a26dbcbcdc041c711d83a3c8305914e02bbc433`
Assigned worktree: `/home/operator/source/repos/worktrees/mute-tool-rows`
Assigned branch: `ai/mute-tool-rows`

## Decisions for Review

None.

## Blockers

None.

## Goal

Restore the established muted visual hierarchy for every collapsed transcript tool-row consumer without recoloring unrelated text or changing tool, Task, status, expansion, interaction, layout, or runtime behavior.

The required result is:

- every ordinary tool title/body in the shared collapsed tool row uses `OpenCodeControlTextMutedBrush` (`#9AA6B4` by default);
- every qualified Task title, safe Pending Task placeholder, generic/unqualified Task title, nested `Working` tool title, and recalled-compaction tool title uses that same muted tool-header authority;
- the optional child/tool activity summary continues to use `OpenCodeControlTextFaintBrush` (`#6F7B89` by default);
- the disclosure marker and literal generic status remain muted as they are today;
- the Task Pending/Running/Completed indicators remain muted, and the intentional Task error indicator remains error-colored;
- normal assistant prose, user text, todo-detail headers, expanded tool-detail values, error text, buttons, and other bright chrome remain unchanged.

No current requirement, decision, contract, or precedent authorizes white tool titles. This work is restoration, not a new theme or blanket grayscale pass.

## Locked User Decisions

1. Fix all tool-row cases; do not exempt Task tools.
2. Do not leave qualified Task titles, Pending placeholders, generic Task titles, nested `Working` tools, or recalled tools white.
3. Do not make any surface gray that was not already intended to be muted or faint before the regression.
4. Preserve intentional status/error distinctions, including the red Task error indicator.
5. Do not change glyphs, spacing, rows, disclosure behavior, text grammar, or interaction.

## Root Cause And Baseline Evidence

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml` defines the existing hierarchy: normal text `#E8ECF2`, muted text `#9AA6B4`, and faint text `#6F7B89`.
- The shared tool-row template in `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` binds the marker, title/body, literal status, optional activity summary, and Task status indicator for top-level, nested `Working`, and recalled-compaction projection.
- Before commit `f9d73d13b08debcff6824b79ff5997a5a597da5f` (`feat: add task row state indicators`, authored by Simoyd), the title/body and activity TextBlocks did not carry the broad `ocaChrome` TextBlock class.
- That commit restructured the shared row and introduced `Classes="ocaChrome toolHeaderText"` and `Classes="ocaChrome toolActivityText"` for semantic lookup while the broad `:is(TextBlock).ocaChrome` style supplies `OpenCodeControlTextBrush`, the bright normal foreground.
- The template still contained inline dynamic muted/faint foreground values, but the earliest realized-control test proved the broad `:is(TextBlock).ocaChrome` style was the effective foreground owner: ordinary and qualified Task titles both computed as bright `#E8ECF2` on the exact baseline. The prior source-only local-value precedence inference was therefore false for this realized DynamicResource/style combination.
- Baseline Controls tests located `toolHeaderText` and `toolActivityText` and verified text, layout, trimming, status, indicators, automation, and shared-template behavior, but did not assert the computed tool-row foreground colors. The snapshot semantic preflight still checks tool structure and state while deterministic Controls tests now lock the brush hierarchy.
- Samples contain no override for `OpenCodeControlTextBrush`, `OpenCodeControlTextMutedBrush`, or `OpenCodeControlTextFaintBrush`.
- Removing only `ocaChrome` from the `toolHeaderText` and `toolActivityText` leaves made the exact falsifier pass while preserving the semantic classes, inherited UI font, dynamic muted/faint resource ownership, and every shared-template consumer.
- The repo previously repaired a separate cross-checkout compiled-AXAML contamination seam in `d7b01ffa`; stale/mixed output was not reached because current baseline source itself reproduced the bright foreground deterministically.

## Acceptance Set

### Required behavior

1. An ordinary non-Task tool collapsed row renders its body/title with the muted brush and its complete literal status with the muted brush.
2. A qualified Task collapsed row renders its title with the muted brush for Pending, Running, Completed, and Error; its passive state indicator keeps the existing muted/error mapping.
3. The safe unqualified Pending Task placeholder (`Delegating…`) is muted.
4. Generic/unqualified non-Pending Task rows remain on the generic tool path and are muted.
5. The same computed title/activity colors hold when the shared tool row is realized inside expanded `Working` content and recalled compact-region content.
6. Optional activity summaries remain faint, not promoted to normal bright text and not changed to the less-faint muted token.
7. Host overrides of the existing muted/faint dynamic resources continue to flow to the reached tool-row surfaces.
8. Pointer-over, focus, expansion, keyboard, automation, tooltip, trimming, and Task indicator behavior remain unchanged.

### Explicit non-goals

- No Runtime, Core, sidecar, upstream, persistence, snapshot-schema, or public API change.
- No new brush, theme, host override, converter, attached property, custom control, or compatibility layer.
- No recoloring of assistant Markdown, reasoning rows, todo contents, tool detail bubbles, child-session cards, composer/header chrome, or sample shell UI.
- No change to error/success semantics, Task glyphs/spinner, activity text, tool grammar, density, row count, or layout.
- No attempt to solve a stale external executable by adding a second rendering path or host-specific override.

## UI Affordance Precedent Brief

### External and user precedent

- The supplied before/target evidence uses compact tool disclosures whose tool text is visually subordinate to assistant prose.
- The user explicitly requires restoration across all tools, including Task tools, while rejecting broad recoloring.
- No new icon, glyph, interaction, or chrome precedent is needed because this repair changes only the established foreground hierarchy.

### Local precedent and ownership

- `OpenCodeControl` owns transcript tool presentation; host/sample shells do not own this color repair.
- The existing muted and faint dynamic resources are the established local design-system tokens.
- One focusable disclosure Button remains the pointer, Enter, Space, focus, tooltip, and automation owner.
- The shared tool template is the correct ownership point for ordinary, Task, nested `Working`, and recalled tool rows.
- Error remains distinguishable by both glyph and assistive literal state; this repair does not make state color-only.

### Recommended pattern

- Remove the accidental coupling between semantic lookup classes and the broad bright `ocaChrome` TextBlock foreground.
- Preferred minimal realization: retain `toolHeaderText` and `toolActivityText` as semantic/test hooks, keep dynamic muted/faint resource ownership, and either remove only the unnecessary `ocaChrome` class from those two leaves or give those semantic classes explicit later muted/faint styles with one unambiguous foreground authority.
- Do not narrow or rewrite the global `ocaChrome` style because unrelated controls legitimately depend on its normal bright foreground.

### Rejected alternatives

- Exempting Task rows: violates the user decision and the shared tool hierarchy.
- Muting every `ocaChrome` TextBlock: would recolor unrelated UI.
- Changing `OpenCodeControlTextBrush` or `OpenCodeControlTextMutedBrush` globally: would alter unrelated surfaces and host theme behavior.
- Hard-coding a new gray on tool rows: duplicates existing theme authority.
- Adding per-tool-type styles or conditionals: unnecessary because one shared template owns all reached cases.
- Fixing only the screenshot's ordinary tools: would leave same-mechanism Task/nested/recall consumers exposed.
- Treating a stale executable as product behavior and layering a host override: would hide provenance failure rather than repair or rebuild the controlled artifact.

### Accessibility and visual validation

- Preserve the disclosure Button's current automation name/help, tooltip, focus, pointer, Enter, and Space paths.
- Preserve literal status in assistive/detail surfaces even when qualified Task rows use compact visible indicators.
- Verify dark-theme normal and narrow captures; no light-theme redesign is introduced, but dynamic-resource override proof must remain intact.
- Windows-native desktop inspection is useful final perceptual confirmation but is operator-owned and cannot be run from this WSL agent context.

## Selected Realization

1. In `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`, remove only the unnecessary `ocaChrome` class from `toolHeaderText` and `toolActivityText`, preserving those semantic classes and their existing dynamic muted/faint tokens.
2. Leave `taskStatusGlyph`/`taskRunningIndicator` class and color behavior untouched; their dedicated muted/error styles are intentional.
3. Do not change view-model projection or create tool-type branches. The existing shared template must remain the sole title/activity color owner.
4. In `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptProjection.cs`, computed `SolidColorBrush` assertions using the existing `AssertBrushColor` helper cover:
   - ordinary/generic tool title and literal status (`#9AA6B4`);
   - qualified Task title across representative active/terminal state and the unchanged muted/error indicator mapping;
   - safe Pending placeholder title (`#9AA6B4`);
   - optional activity summary (`#6F7B89`);
   - at least one nested `Working` and one recalled-compaction realization, proving the shared template did not fork.
5. Preserve existing semantic class lookups used by Controls tests, Runtime sidecar smoke, and `tools/OpenCodeAvalonia.UiSnapshots`.
6. Deterministic Controls tests own computed-brush identity; the existing `control-tool-projection` semantic preflight remains unchanged and normal/narrow snapshots are regenerated and inspected during QA.
7. Audit current docs after the source fix. Update `docs/architecture/current-state.md`, `docs/reference/transcript-projection.md`, or `docs/reference/control-contract.md` only if current wording is false; a pure restoration with already-correct behavior wording should not create explanatory churn. Route this plan in `plans/README.md` when implementation makes it the current execution ledger.

## Earliest Representative Proof And Contingency Gate

The earliest falsifier is one headless realized ordinary tool row plus one qualified Task row asserting the actual computed `Foreground` colors, not merely the AXAML resource strings.

Result: the exact baseline failed both representative assertions with actual bright `#E8ECF2`. After the two-class subtraction, the same exact route passed 2/2. Expanded sibling coverage then passed 7/7, including live direct-control resource overrides.

- If current baseline proof reproduces bright `#E8ECF2` on the tool title, apply the direct shared-template/style repair and rerun the same proof before expanding tests.
- If current baseline proof already resolves tool title `#9AA6B4` and activity `#6F7B89`, do not invent a broader color change. Confirm a clean rebuild/snapshot from the assigned checkout, then classify the reported executable by its package manifest/checkout-scoped artifact identity and repair only a proven remaining artifact-provenance route. The product source acceptance remains the same, and no host override or second template is authorized.
- In either disposition, the final candidate must have deterministic computed-brush tests so a future semantic-class/layout refactor cannot silently brighten tool rows again.

## Validation Plan

Report each route exactly as `passed`, `failed`, `timed out`, `not run`, `blocked`, or `not applicable`.

1. Focused headless computed-brush test for ordinary and qualified Task tool rows.
2. Focused safe Pending, nested `Working`, and recalled-compaction sibling tests.
3. Existing Task state-indicator and tool projection tests to prove glyph/status/layout/automation non-regression.
4. Build `OpenCodeAvalonia.sln` because AXAML/style compilation changes.
5. Run `bash scripts/run-fast-tests.sh`.
6. Run the matching Controls risk group through the repo test route, at minimum `Risk=TranscriptRendering`; add `Risk=ControlRichSurface` only if the changed/tested surface reaches that tagged set.
7. Generate the existing tool-projection UI snapshots at normal and narrow widths, verify semantic preflight/dimensions, and inspect the images for muted titles, faint activity, unchanged Task indicators, unchanged density, and no unrelated recoloring.
8. Run `git diff --check`, unresolved-conflict scan, changed-file secret scan, and final scope review.
9. Windows-native live visual check: `not run` unless performed separately by the operator; automated/headless proof must not be relabeled as Windows desktop acceptance.

## Documentation And Handoff

- Product behavior docs should change only if the implementation audit finds stale wording; the requested outcome restores the already-intended hierarchy.
- The implementation/QA owner must update this plan's ledger with the selected realization, computed-brush evidence, snapshot inspection status, validation results, and any artifact-provenance disposition.
- Complete implementation in this assigned worktree, validate, update required current docs, and create the local task-branch handoff commit. Do not push or merge without later explicit authorization.

## QA Evidence

- Earliest computed-brush falsifier: `failed` on the exact baseline as intended, with ordinary and qualified Task title `Foreground` both actually `#E8ECF2`; after the two-class subtraction, the exact route `passed` 2/2.
- Complete focused foreground sibling route: `passed` 7/7. It covers ordinary Pending/Running/Completed/Error title and literal status, qualified Task Pending/Running/Completed/Error title/hidden literal status/indicator, safe Pending `Delegating…`, generic Task, nested `Working`, recalled compaction, faint activity, intentional error color, UI-font inheritance, and live direct-control muted/faint resource overrides.
- Solution build: `passed`, 0 warnings and 0 errors.
- Canonical fast suite: `passed`, 2,478 passed and 8 skipped.
- Sidecar-aware `Risk=TranscriptRendering`: `passed`, 121/121.
- `Risk=ControlRichSurface`: `not applicable`; the repair reaches only the shared transcript tool-row template and its existing TranscriptRendering cases, not the rich capability/toggle surfaces in that risk group.
- `control-tool-projection` snapshot generation and semantic/dimension preflight: `passed` at 900x700 and 360x700. Transient ignored artifacts are `.ui-snapshots/run-local/control-tool-projection/900x700.png`, `.ui-snapshots/run-local/control-tool-projection/360x700.png`, and `.ui-snapshots/run-local/manifest.json`.
- Direct PNG inspection: `passed`; titles/literal statuses are subordinate muted text, activity is visibly fainter, the Task error indicator remains red, header/composer chrome remains bright, and glyphs/rows/density/expanded detail/narrow trimming are unchanged.
- Windows-native interactive visual validation: `not run` from WSL, as required; no Windows interop was invoked.
- Runtime/live-provider validation: `not applicable`; no Runtime, sidecar behavior, provider, or upstream source seam changed. The slow helper's sidecar provisioning is test-route setup only.
- Current product-doc audit: `passed`; `docs/architecture/current-state.md` and `docs/reference/transcript-projection.md` already describe muted tool-output hierarchy and unchanged Task presentation, so no product-doc change was warranted.
- Final Git hygiene: `passed`; the complete intended diff has no whitespace errors, unresolved conflicts, known secret/private patterns, accidental public/runtime changes, or tracked generated output. The initialized upstream submodule remains clean at the baseline gitlink; snapshot, sidecar-cache, and app-local build outputs are ignored validation artifacts.

## Flat Done Ledger

- [x] Read repository authority, current implementation truth, plan routing, shared tool template, resources, styles, tests, snapshot preflight, and Git history.
- [x] Identify the regression candidate, same-mechanism consumer set, intended brush hierarchy, and local-value/artifact-provenance caveat.
- [x] Record the user-locked all-tools/no-unrelated-recoloring acceptance boundary.
- [x] Record the UI Affordance Precedent Brief and accessibility/non-pointer preservation requirements.
- [x] Allocate the exclusive implementation handoff worktree and branch from current `origin/dev`.
- [x] Run the earliest computed-brush falsifier in implementation mode; exact baseline failed because ordinary and qualified Task titles computed as bright `#E8ECF2`.
- [x] Implement the narrow shared-template subtraction without view-model, resource, global-style, or per-tool branches; exact rerun passed 2/2.
- [x] Add ordinary, Task, Pending, activity, nested `Working`, recall, indicator, error-color, inherited-font, and dynamic-override computed-brush regression proof; focused sibling route passed 7/7.
- [x] Audit current product docs; existing current-state/reference wording already describes muted tool-output hierarchy and remains accurate. Route this ledger from `plans/README.md` without product-doc churn.
- [x] Run focused, build, fast, matching risk, and normal/narrow snapshot validation; all candidate proof passed.
- [x] Record Windows-native visual validation as `not run` from WSL without invoking interop.
- [x] Review final scope for unrelated recoloring, generated artifacts, secrets, conflicts, and accidental public/runtime changes; final hygiene passed.
- [x] Create the local task-branch handoff commit; do not publish without authorization.

## Manual Blocker And Bypass Ledger

| Item | Required proof | Owner/route | Current constraint | Safe implementation posture | Bypass allowed | Status | Follow-up |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Windows desktop perceptual confirmation | Real source/package host visibly shows muted ordinary/Task titles, faint activity, unchanged error indicator, and no unrelated recoloring | Separate Windows-native operator context | Current agent context is WSL and must not invoke Windows interop | Rely on computed-brush headless proof and inspected Skia snapshots for implementation acceptance; keep Windows claim separate | No WSL-to-Windows interop or synthetic relabeling | `not run`; nonblocking for source handoff | Operator may rerun the normal Windows route after the candidate is built |
| Reported executable provenance if baseline computed colors already pass | Exact running package manifest or checkout-scoped artifact identity matches the source candidate | Implementation owner source/headless gate, then operator artifact evidence if needed | The original screenshot does not identify its executable/launch route | Do not add a second style/template/host override; rebuild from assigned checkout and classify only if source proof is already correct | No stale-artifact assumption and no host override workaround | not applicable; baseline source reproduced bright `#E8ECF2` | No artifact repair or alternate path was reached |

## Expansion Options

None for current scope. A broader theme redesign, light-theme palette change, expanded-detail recoloring, or global `ocaChrome` cleanup requires a separate promoted request and affected-surface audit.

## Next Primary-Agent Action

Fresh independent QA-review scout: review the immutable local task commit before coordinator acceptance; no push or merge is authorized by this ledger.
