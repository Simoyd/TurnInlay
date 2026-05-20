# Context Header And Footer Help Removal Plan

Date: 2026-05-20
Status: Implementation, review, and validation evidence recorded in the existing task worktree. Not committed, merged, pushed, or cleaned up by request.

## Request

Remove the bottom composer help text and move the context-size readout to the top chrome immediately left of the pane close `X`. The visible context text should omit the leading word `Context`; a normal populated value should read like `123.2K (12%)`.

## Pre-Implementation Findings

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` renders the top header row in `ToolbarTitleRow`; the host-provided right-side chrome is `ToolbarPresenter` at the far right.
- The Zellij sample close `X` is a `HoldToCloseButton` assigned through `pane.Control.ToolbarContent` in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`, so placing the context readout immediately before `ToolbarPresenter` puts it to the left of the `X` without sample-specific layout code.
- The bottom help/context row is `ComposerHelperRow` in `OpenCodeControl.axaml`, with the help copy on the left and `ContextSizeTextBlock` on the right.
- `OpenCodeControlViewModel.RefreshContextSizeText()` currently prefixes all values with `Context`, including `Context --`, `Context 4.1K (1%)`, and `Context 6.1K (+~2K staged) (1%)`.
- Existing control tests assert the current bottom helper-row placement and prefixed context text, especially in `OpenCodeControlTests.BaselineLayout`, `OpenCodeControlTests.Composer`, and `OpenCodeControlTests.Lifecycle`.
- Current docs explicitly describe the old header/footer shape: `docs/architecture/current-state.md` says the normal header is status dot/title/session menu/right-edge `ToolbarContent`, and `docs/reference/control-contract.md` says compact context-size text is below the input surface.

## Max-Confidence Review

- Lane count: 3 read-only `investigate` review lanes.
- Lane scopes:
  - UI/control integration feasibility and hidden coupling, task `session-id-0951`.
  - Test coverage, validation strategy, and acceptance criteria, task `session-id-0950`.
  - User outcome, Zellij visual intent, accessibility, and product/sample boundary, task `session-id-0949`.
- Synthesis: no human-needed decisions or true blockers were found. The material refinements are to update docs during implementation, cover the `_contextSizeText` initializer, bound/truncate the header context readout so host toolbar content/close buttons stay visible, preserve accessible naming despite dropping the visible `Context` label, and expand tests to prove both absence of the bottom help row and header ordering before the host toolbar slot.

## Completed Lane Evidence

- Implementation lane verdict: implemented.
- Review lane verdict: approved; no material findings. Review validation was not run.
- Validation lane verdict: validated for the UI-only implementation route using `-p:OpenCodeAvaloniaEnsureDevSidecar=false` where build/test commands needed to avoid the local sidecar Web UI toolchain blocker.
- Sidecar-inclusive build status: blocked. A normal sidecar-inclusive `dotnet build OpenCodeAvalonia.sln -m:1` is blocked by the local Node/Vite toolchain because Node.js is `18.19.1`, while Vite requires `20.19+` or `22.12+`; the observed failure is `crypto.hash is not a function`.
- Scope of proof: no sidecar-inclusive runtime artifact proof is claimed. The accepted validation evidence is UI/control/sample-host focused, with the sidecar ensure disabled for commands that would otherwise enter the blocked sidecar Web UI build.
- Validation passed: `dotnet build OpenCodeAvalonia.sln -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false` with `0` warnings and `0` errors.
- Validation passed: `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~OpenCodeControlTests" -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false -- RunConfiguration.MaxCpuCount=1`; Controls `216/216`.
- Validation passed: `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~ZellijSampleHostTests" -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false -- RunConfiguration.MaxCpuCount=1`; ZellijSampleHost `51/51`.
- Validation passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false -- RunConfiguration.MaxCpuCount=1`; Controls `7/7`.
- Validation passed after intermittent fast-suite failures were rerun exactly: `dotnet test OpenCodeAvalonia.sln --no-build --filter "Speed!=Slow" -m:1 -- RunConfiguration.MaxCpuCount=1`; Core `15/15`, Runtime `244/244`, Controls `199/199`, DebugHost `20/20`, ZellijSampleHost `60/60`.
- Validation passed: `git diff --check`.
- Validation passed: Markdown conflict-marker scan.
- Validation passed: targeted stale footer wording scan in changed current docs.
- State artifact evidence: parent `git status --short` had only tracked modified task files and no parent untracked files at validation-lane handoff.
- State artifact evidence: `upstream/opencode` was initialized and its tracked/untracked non-ignored state was clean at validation-lane handoff.
- No-cleanup state: ignored submodule artifacts from sidecar ensure/build, including `node_modules/` and ignored model snapshot files, were left in place because cleanup was out of scope.

## Implementation Plan

1. In `OpenCodeControl.axaml`, move `ContextSizeTextBlock` from `ComposerHelperRow` into the top `ToolbarTitleRow` directly before `ToolbarPresenter`.
   - Use a right-side header cluster or extra grid column so the context text is visually left of host toolbar content.
   - Preserve `x:Name="ContextSizeTextBlock"` and `AutomationProperties.Name="Context size"` for tests and accessibility.
   - Keep text trimming, muted/faint styling, and a bounded width/measurement priority so narrow pane headers degrade safely and do not push `ToolbarPresenter` or a Zellij pane close `X` offscreen.
   - Add an accessibility-only affordance such as a tooltip or automation help/value text if the visible text no longer carries the `Context` word.
2. Remove the bottom help text row from the composer.
   - Delete `ComposerHelperRow` if it no longer contains visible content.
   - Do not add replacement helper copy elsewhere; the user asked for the bottom help text to be removed.
   - Tests should prove the old visible help text is absent, not merely moved.
3. In `OpenCodeControlViewModel`, drop only the leading `Context` label from the user-visible text.
   - Update both the `_contextSizeText` initializer and `RefreshContextSizeText()`.
   - Expected normal examples: `--`, `4.1K (1%)`, `123.2K (12%)`.
   - Preserve staged-context signal unless a follow-up product decision says to hide it: `6.1K (+~2K staged) (1%)`.
   - Preserve percentage calculation and compact-number formatting.
4. Update tests that encode the old placement/text.
   - Change text expectations from `Context 4.1K (1%)` to `4.1K (1%)` and from `Context 6.1K (+~2K staged) (1%)` to `6.1K (+~2K staged) (1%)`.
   - Add/update coverage for the initial `--` text and staged-only text when practical, because these are separate code paths from the normal token count.
   - Replace bottom-helper-row layout assertions with assertions that the context readout is in the header row and appears before `ToolbarPresenter` / host toolbar content.
   - For the Zellij sample host, extend the existing toolbar-content/close-button coverage to prove the context text is rendered to the left of the hold-close button in a sample pane.
5. Review whether docs need updates.
   - Update `docs/reference/control-contract.md` because it currently says compact context-size text is below the input surface.
   - Update `docs/architecture/current-state.md` if the header summary remains exhaustive after the context readout moves into the header.
   - No public API or product-boundary semantic change is expected if the change stays internal to existing control chrome.
   - Update this plan with final validation evidence if/when implementation occurs.

## Acceptance Criteria For Implementation

- Bottom composer help copy (`Enter sends...`, `/ commands`, `@ mentions`, `! shell`) is no longer visibly rendered.
- The context-size readout is visibly in the top header, immediately left of `ToolbarPresenter`; in the Zellij sample this places it left of the hold-close `X`.
- Visible context-size text drops the leading `Context` label and formats normal values like `123.2K (12%)`.
- Header layout keeps host toolbar content and close buttons visible in narrow panes by trimming/bounding the context readout.
- Accessibility preserves a clear programmatic identity for the context readout even though the visible label is implicit.
- Relevant current docs describe the new header/footer shape.

## Validation Plan For Implementation

- Run targeted control tests covering the changed layout and formatting, for example:
  - `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~OpenCodeControlTests"`
  - `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~ZellijSampleHostTests"`
- Run `dotnet build OpenCodeAvalonia.sln` because the implementation changes XAML and bindings/layout.
- Run the matching slow risk group or exact slow test for rich control surface layout, normally `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` unless exact changed tests provide narrower equivalent proof.
- Run the repo fast suite after fixing targeted failures:
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- Product tests are required for implementation because this changes control XAML, layout, and user-visible text.
- Manual screenshot/Windows smoke is optional visual acceptance evidence, not a blocker, unless a later prompt asks for it.

## Flat Done Ledger

- [x] Read repo instructions and loaded required workflow skill.
- [x] Created this plan-only task branch/worktree.
- [x] Inspected current XAML, view-model formatting, sample toolbar injection, and relevant tests.
- [x] Wrote the implementation plan without changing product code.
- [x] Ran three read-only max-confidence review lanes and synthesized material refinements.
- [x] Updated this plan with review results, docs obligations, acceptance criteria, and strengthened validation.
- [x] Recorded implementation lane verdict: implemented.
- [x] Recorded review lane verdict: approved with no material findings; review validation not run.
- [x] Implemented the header context readout directly before `ToolbarPresenter` in `OpenCodeControl.axaml`.
- [x] Removed the visible bottom composer helper/context row without adding replacement help text.
- [x] Updated `_contextSizeText` and `RefreshContextSizeText()` so all visible context-size strings omit the `Context` prefix.
- [x] Added bounded/trimming header context styling and preserved `Context size` automation identity with value help/tooltip text.
- [x] Updated control and Zellij tests for header placement, old helper absence, unprefixed normal/staged/staged-only text, and close-button ordering.
- [x] Updated `docs/reference/control-contract.md` and `docs/architecture/current-state.md` for the new header/footer shape.
- [x] Recorded validation lane verdict: validated for the UI-only implementation using `-p:OpenCodeAvaloniaEnsureDevSidecar=false`; no sidecar-inclusive proof claimed.
- [x] Validation passed: `dotnet build OpenCodeAvalonia.sln -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false` with `0` warnings and `0` errors.
- [x] Validation passed: `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~OpenCodeControlTests" -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false -- RunConfiguration.MaxCpuCount=1`; Controls `216/216`.
- [x] Validation passed: `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~ZellijSampleHostTests" -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false -- RunConfiguration.MaxCpuCount=1`; ZellijSampleHost `51/51`.
- [x] Validation passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false -- RunConfiguration.MaxCpuCount=1`; Controls `7/7`.
- [x] Validation passed after initial intermittent fast-suite failures were rerun exactly: `dotnet test OpenCodeAvalonia.sln --no-build --filter "Speed!=Slow" -m:1 -- RunConfiguration.MaxCpuCount=1`; Core `15/15`, Runtime `244/244`, Controls `199/199`, DebugHost `20/20`, ZellijSampleHost `60/60`.
- [x] Validation passed: `git diff --check`.
- [x] Validation passed: Markdown conflict-marker scan.
- [x] Validation passed: targeted stale footer wording scan in changed current docs.
- [x] Recorded validation-lane state artifacts: parent worktree had only tracked modified task files and no parent untracked files; initialized `upstream/opencode` tracked/untracked non-ignored state was clean; ignored sidecar ensure/build artifacts remained because cleanup was out of scope.

## Manual Blocker And Bypass Ledger

- Manual blockers: normal sidecar-inclusive `dotnet build OpenCodeAvalonia.sln -m:1` is blocked in this environment because the dev sidecar Web UI build uses Vite requiring Node.js `20.19+` or `22.12+`, while the available Node.js is `18.19.1`; the observed sidecar error is `crypto.hash is not a function`.
- Bypasses used: no code/runtime bypasses; validation used `-p:OpenCodeAvaloniaEnsureDevSidecar=false` for the UI-only implementation proof, and no sidecar-inclusive runtime artifact proof is claimed.
- Unavailable resources: manual screenshot/Windows smoke not requested or run.
- Cleanup blockers/constraints: cleanup was explicitly out of scope. The validation handoff recorded no parent untracked files and a tracked/untracked non-ignored clean `upstream/opencode`, but ignored submodule artifacts from sidecar ensure/build, including `node_modules/` and ignored model snapshot files, remained in place.
- Scope guard: no runtime/core sidecar behavior or public API changes were made.
