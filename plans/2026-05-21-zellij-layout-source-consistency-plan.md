# Zellij Layout Source Consistency Plan

## Status

- Phase: implementation validated; local handoff authorized
- Last updated: 2026-05-21
- Current confidence: high after four read-only max-confidence review lanes
- Next action: coordinator review/closeout after local task-branch commit; this handoff is not authorized to push, merge, rebase, amend, reset, clean, or delete worktrees/branches.

## Goal

Make the Zellij SampleHost consistent with the imported local Zellij layout source while keeping `vertical3` and `vertical4` visually correct. The previous `vertical4` fix changed the embedded sample layout text for one case; this follow-up plan moves the fix into sample-local layout semantics instead of carrying one-off config drift.

## Scope

- Sample-local layout data under `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleLayouts.cs`.
- Sample-local layout parser/engine semantics under `samples/OpenCodeAvalonia.ZellijSampleHost`.
- Focused parser/engine tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`.
- Durable plan/docs updates needed to prevent stale routing from the earlier `vertical4` layout-text-only plan.

## Out Of Scope

- Runtime loading from `/home/operator/.config/zellij` or any user profile path at app startup.
- Full Zellij parser parity, floating layout rendering, real stacked-pane UI semantics for `stacked=true`, archive/reopen, recovery, provider/account UI, final fork/select-turn parity, WU11 evidence, sidecar/runtime work, reusable control contracts, or any `src/` API change.
- Agent-run GUI/sample-host launch unless the user explicitly authorizes that exact launch in the implementation turn.

## Authority Inputs

- User concern: after the pushed `vertical4` fix, `vertical4` works but `vertical3` does not; the user needs consistency and asked whether config was changed instead of code.
- Pre-implementation source evidence:
  - Embedded `vertical4` differed from the original local layout: `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleLayouts.cs:110` had `pane split_direction="horizontal" { pane; pane; }`, while `/home/operator/.config/zellij/layouts/default.swap.kdl:82` had `pane { pane; pane; }`.
  - `vertical3` still contains anonymous nested groups such as `pane { pane; pane; }` in `ZellijSampleLayouts.cs:49`, `:55`, and `:56`.
  - `ZellijLayoutParser.cs:417-422` preserves omitted `split_direction` as `null`.
  - `ZellijLayoutEngine.cs:197` resolved omitted group split direction to `ZellijSplitDirection.Vertical` before this implementation.
  - `MainWindow.cs:978-1004` renders `Horizontal` as rows/top-bottom and `Vertical` as columns/side-by-side.
- Existing repo decision: `docs/decisions/2026-04-23-sample-host-zellij-swap-layout-subset.md:72` preserves Zellij orientation meanings: vertical = columns, horizontal = rows.
- Local layout import plan: `plans/2026-05-21-zellij-local-layouts-plan.md:88-89` says to add imported local layout text while preserving names/pane structures and not read `/home/operator/.config/zellij` at runtime.
- Prior plan hazard: `plans/2026-05-21-vertical4-fifth-pane-stack-plan.md` intentionally scoped a layout-text-only `vertical4` fix and rejected parser/engine default changes; that is now superseded as current routing for this consistency issue.

## Max-Confidence Review Lanes

| Lane | Task/session | Lens | Result |
| --- | --- | --- | --- |
| 1 | `session-id-0880` | Product/user outcome and consistency boundary | Recommended restoring embedded `vertical4` text and fixing omitted split-direction semantics in code while keeping deterministic embedded source. |
| 2 | `session-id-0879` | Parser/layout-engine semantics and hidden coupling | Recommended a general sample-local default of `Horizontal` for omitted logical pane-container split direction; avoid provenance-specific imported-only behavior. |
| 3 | `session-id-0878` | Validation strategy and proof quality | Recommended parser/model source-fidelity proof plus engine regressions for five-pane `vertical3` and `vertical4`; no brittle UI/pixel proof needed. |
| 4 | `session-id-0877` | Workflow/docs/product boundary | Confirmed deterministic embedded source remains the default; update plan routing/docs only where current truth changes. |

## Current Plan

1. Restore the embedded `vertical4` five-pane imported text in `ZellijSampleLayouts.LayoutText` so it matches the original imported local layout structure again:
   - from `pane split_direction="horizontal" { pane; pane; }`
   - back to `pane { pane; pane; }`.
2. Fix the sample-local layout semantics rather than editing imported layout text case-by-case:
   - keep parser behavior that stores omitted `split_direction` as `null`;
   - change resolve-time default for omitted logical pane containers to `ZellijSplitDirection.Horizontal`, so anonymous groups render as rows/top-bottom;
   - avoid imported-vs-built-in provenance flags because equivalent layout text should resolve consistently regardless of origin.
3. Keep existing explicit `split_direction="vertical"` roots as columns. The expected five-pane cases remain:
   - `vertical3`: three root columns; the two anonymous two-pane groups stack top/bottom within their columns;
   - `vertical4`: four root columns; panes four and five stack top/bottom within the fourth column.
4. Do not implement `stacked=true` semantics in this slice. High-pane `stacked=true` variants remain a separate Zellij parity item unless explicitly promoted.
5. Add focused tests:
   - a parser/model or source-fidelity test proving the embedded `vertical4` five-pane variant no longer carries the explicit workaround and preserves omitted nested `split_direction` like the imported config;
   - an engine regression for `vertical3` with five user panes, asserting no hidden panes, root `Vertical`, three root children, and the two grouped columns resolve as `Horizontal` with expected pane ids;
   - an engine regression for `vertical4` with five user panes, asserting no hidden panes, root `Vertical`, four root children, and the last grouped column resolves as `Horizontal` with `pane-4`/`pane-5`;
   - optionally a generic omitted split-direction resolver test to prove the default is not tied to a single layout name.
6. Update or supersede the earlier `vertical4` fifth-pane plan so future agents do not treat its layout-text-only route as current authority.

## Defaults And Decisions Made

- Keep deterministic embedded sample layout source; do not load the operator profile dynamically.
- Treat this as sample-host code/data/test work only.
- Prefer a general sample-local omitted split-direction default over imported-only or vertical3/vertical4-only special cases.
- Do not ask the user for a product decision unless they want live profile loading, full `stacked=true` semantics, floating layout rendering, or manual Windows/UI visual acceptance before merge.

## Synthesized Review Findings

- The previous `vertical4` fix changed embedded layout data, not interpreter semantics.
- The mismatch with the original local config is real and narrow: current embedded `vertical4` has one explicit `split_direction="horizontal"` that the local `default.swap.kdl` does not.
- `vertical3` exposes the same underlying issue because anonymous nested groups still resolve to `Vertical` columns.
- Changing all omitted logical container defaults to `Horizontal` is less brittle than adding provenance flags or patching individual layout text, and it aligns with Zellij's documented omitted `split_direction` default reported by review lanes.
- The fix should not claim full Zellij stack parity because `stacked=true` remains unsupported/diagnostic-only in the current sample subset.

## Human-Needed Decisions

- None for this consistency fix.

## Gaps, Concerns, And Blockers

- No true blockers found.
- Residual uncertainty: if the user's `vertical3` complaint specifically targets high-pane `stacked=true` behavior, this plan will not fully address that separate Zellij stack UI parity gap.
- Manual visual confirmation remains optional/operator-owned unless explicitly requested.

## Acceptance Criteria

- Embedded imported `vertical4` text matches the original local layout structure for the five-pane variant again.
- `vertical3` and `vertical4` five-user-pane arrangements render anonymous nested two-pane groups as top/bottom rows inside their parent columns.
- Existing explicit `split_direction="vertical"` roots continue to render side-by-side columns.
- No runtime profile loading, public API, runtime/sidecar, or reusable control contract changes are introduced.
- Earlier layout-text-only plan is clearly superseded for this consistency issue.

## Validation Strategy

For the later implementation task:

1. Focused tests first: run the exact new/changed Zellij layout parser/engine tests, or the whole Zellij SampleHost test project if exact filters are cumbersome.
2. Normal fast validation: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
3. Static checks: `git diff --check` and conflict-marker scan over changed text files.
4. Manual UI smoke: not run by default; only run if the user explicitly authorizes the exact GUI/app launch.

For this plan-only task:

- Product tests: not applicable because no product/source implementation was changed.
- Plan/docs validation: diff review, `git diff --check`, and conflict-marker scan.

## Implementation Handoff

- Start implementation from this plan in a normal write task worktree.
- Do not broaden into full Zellij profile loading or `stacked=true` behavior unless the user explicitly promotes that scope.
- Preserve exact imported layout text where feasible, and put behavior fixes in sample-local semantics/tests.
- Current handoff prompt authorizes only the durable local task-branch commit after validation and scope checks; push, merge, rebase, amend, reset, cleanup, and worktree/branch deletion remain out of scope.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Created planning task worktree | Done | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-plan-zellij-layout-consistency` on `ai/plan-zellij-layout-consistency`. |
| Inspected current embedded layouts and resolver/parser paths | Done | Reviewed `ZellijSampleLayouts.cs`, `ZellijLayoutEngine.cs`, `ZellijLayoutParser.cs`, and relevant tests/docs. |
| Compared original local layout source | Done | Read `/home/operator/.config/zellij/layouts/default.swap.kdl` to confirm embedded `vertical4` drift and `vertical3` anonymous groups. |
| Ran max-confidence review lanes | Done | Four read-only `investigate` lanes listed above. |
| Synthesized plan | Done | This artifact records defaults, evidence, acceptance criteria, validation, and handoff. |
| Implemented consistency fix | Done | Restored embedded `vertical4` anonymous five-pane group in `ZellijSampleLayouts.cs`; changed omitted logical group resolution to `Horizontal` in `ZellijLayoutEngine.cs`. |
| Added focused parser/engine regression coverage | Done | Added source-fidelity/model proof plus `vertical3`, `vertical4`, and generic omitted-split resolver engine tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`. |
| Ran implementation validation | Done | Validation lane verdict: validated. `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1` passed with 74 passed, 0 failed, 0 skipped; `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed with 647 total passed, 0 failed; `git diff --check` passed; conflict-marker scan over the five changed text files passed with no matches/output. |
| Completed handoff preflight | Done | Review lane verdict: approved. Handoff preflight found only the expected five modified files, no staged changes, no unresolved conflict files, and no conflict markers in changed `*.cs`/`*.md` files. |

## Manual Blocker And Bypass Ledger

| Item | Status | Bypass/Decision | Notes |
| --- | --- | --- | --- |
| Manual visual UI smoke | Not run | Bypass accepted for planning; deterministic parser/engine tests are the default proof. | Agents must not launch GUI/sample hosts without explicit authorization. |
| Runtime profile loading from `/home/operator/.config/zellij` | Not requested | Keep deterministic embedded sample source. | A dynamic local-profile loader requires explicit promotion. |
| Full `stacked=true` support | Not requested | Keep out of scope. | This plan addresses omitted split-direction consistency, not complete Zellij stack parity. |
| Local task-branch commit | Authorized for this handoff | Previous implementation prompt forbade commit; current handoff prompt explicitly authorizes a local task-branch commit only. | Commit hash is reported in the final handoff response after commit creation. |
| Product/source implementation | Done | Implementation prompt authorized sample-local data/code/test changes only. | No `src/`, runtime, sidecar, profile-loading, or reusable control contract changes were made. |
