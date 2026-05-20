# Working Block Bottom Gap Plan

Date: 2026-05-20

## Status

- Phase: plan-only investigation complete; implementation not started.
- User request: there appears to be extra vertical space after the `Working` disclosure row in both expanded and collapsed states; make a Markdown plan to fix it.
- Branch: `ai/working-block-spacing-plan`.
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-working-block-spacing-plan`.
- Current confidence: medium-high that the collapsed and expanded gaps share the synthetic `Working` message row margin, with expanded mode adding one more nested-message margin source. Geometry proof is required before changing resources.

## Screenshot Reading

- Expanded screenshot: the `Working` disclosure is open, shows nested original tool rows, then a visible blank band before the next `Used tools successfully:` assistant text.
- Collapsed screenshot: the `Working` disclosure is closed and there is still a visible blank band before the same next assistant text.
- The screenshots suggest the problem is not the detail bubble itself; it appears at the boundary after the synthetic `Working` transcript message, and expansion likely stacks the nested-detail row's final message margin with the outer synthetic row margin.

## Current Evidence

- `OpenCodeControl.axaml` renders every top-level and nested transcript row through the same `TranscriptMessageTemplate`.
- `TranscriptMessageRoot` always uses `OpenCodeControlTranscriptGroupMargin`, currently `0,0,0,4`, so a synthetic `Working` message contributes a bottom margin even when collapsed.
- Expanded `Working` content is rendered recursively by `WorkingTranscriptDetailRegion` with `ItemTemplate="{StaticResource TranscriptMessageTemplate}"`, so hidden original messages inside the expanded detail also inherit the same message group margin.
- `OpenCodeControlTranscriptBlockSpacing` is `5`; it applies inside a message group between transcript blocks and the inline thinking indicator. This is probably not the collapsed-only issue because a collapsed `Working` synthetic message usually has just the disclosure block.
- `OpenCodeControlMessageFooterContentLaneMargin` is `24,1,0,0`. Footer spacing was intentionally left alone by the transcript top-gap fix and should not be changed unless geometry proves the visible gap is actually footer-adjacent.
- Existing geometry test `TranscriptMessageSpacingIsTightBetweenFooterAndNextMessage` locks ordinary footer-to-next-message spacing at roughly 3-4.75 px after `OpenCodeControlTranscriptGroupMargin` was reduced to 4.
- Existing projection tests prove expanded `Working` rows must reveal original hidden messages through the normal message template; the fix must preserve that original-message rendering and only tighten spacing.

## Scope

In scope:

- Remove or materially reduce the blank vertical band after `Working` rows in both collapsed and expanded states.
- Keep ordinary transcript message spacing from the previous top-gap fix intact.
- Keep expanded `Working` details rendering the original hidden message UI: normal rails, text/tool blocks, copy actions, diagnostics, and nested tool toggles.
- Add focused geometry tests for collapsed and expanded `Working` boundaries.
- Update this plan with implementation and validation evidence if implementation follows.

Out of scope:

- Changing runtime work-boundary detection, compaction projection semantics, sidecar behavior, or message ordering.
- Replacing expanded `Working` detail content with a summary/bubble template.
- Redesigning all transcript spacing, markdown spacing, footer metadata, or message action layout.
- Host/sample-shell changes unless a sample-only screenshot repro later proves a host override is responsible.

## Recommended Implementation Shape

1. Add geometry coverage first with a deterministic work-boundary fixture:
   - collapsed `Working` row followed by a final assistant text message;
   - expanded `Working` row containing at least one hidden tool/text message followed by the same final assistant text message.
2. Measure these boundaries separately:
   - collapsed: bottom of `WorkingDetailToggleButton` to top of the next visible `TranscriptTextBlock`/text bubble;
   - expanded: bottom of the last visible nested original-message surface inside `WorkingTranscriptDetailRegion` to top of the next visible outer message;
   - compare against ordinary message spacing already covered by `TranscriptMessageSpacingIsTightBetweenFooterAndNextMessage`.
3. Prefer a targeted control-layer spacing fix over global resource changes:
   - collapsed `Working` should not pay the same trailing message-group bottom margin as a completed normal message;
   - expanded `Working` should avoid stacking the outer synthetic row margin with the last nested original-message margin.
4. Candidate low-risk fixes, in preferred order after measurement:
   - add a narrow internal presentation property on `OpenCodeMessageViewItem` for the transcript root margin, returning a tighter bottom margin for synthetic `Working` rows while preserving the resource-backed default for normal rows;
   - if needed, mark nested messages created for expanded `Working` detail with a nested/tight-spacing presentation context so the last visible nested-detail boundary does not double-stack margins;
   - use a scoped resource override around `WorkingTranscriptDetailRegion` only if Avalonia resource lookup proves it reliably affects the recursive template without changing top-level rows;
   - avoid setting `OpenCodeControlTranscriptGroupMargin` globally to zero unless tests prove all normal message boundaries still read correctly.
5. Keep the implementation data-first and local:
   - no public control API;
   - no converter unless XAML binding cannot express the narrow state cleanly;
   - no host/sample workaround;
   - no runtime/projection behavior change beyond internal presentation metadata if required.

## Acceptance Criteria

- Collapsed `Working` followed by the next visible assistant/user message has no obvious blank band; automated geometry should cap the boundary to the intended tight range established by the implementation test.
- Expanded `Working` followed by the next visible assistant/user message is no looser than the collapsed boundary plus the normal nested-detail separation intentionally kept between hidden messages.
- Normal message-to-message and footer-to-next-message spacing remains within the existing tested ranges.
- Expanded `Working` still shows original hidden messages with rails and nested tool details, not a summary-only rendering.
- No public API, runtime, sidecar, sample orchestration, provider/account, or host-owned shell behavior changes.

## Validation Plan

- Focused new Controls geometry tests for collapsed and expanded `Working` bottom boundary spacing.
- Existing focused projection/rendering tests that cover expanded `Working` original-message UI, especially `TranscriptCollapsesCompletedRuntimeWorkBoundaryToWorkingRow`.
- Existing `TranscriptMessageSpacingIsTightBetweenFooterAndNextMessage` to guard the previous transcript top-gap fix.
- `dotnet build OpenCodeAvalonia.sln -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false` unless the sidecar toolchain is known fixed.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering|Risk=TranscriptScroll" -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false -- RunConfiguration.MaxCpuCount=1` after code changes because message geometry can affect transcript layout/scroll anchoring.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false -- RunConfiguration.MaxCpuCount=1` for normal code-write closeout.
- `git diff --check` and conflict-marker scan over changed files.
- Manual screenshot/operator acceptance remains useful because the reported issue is visual, but it should be reported as not run unless the user supplies a new screenshot or an operator smoke is performed.

## Flat Done Ledger

- [x] Created task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-working-block-spacing-plan` on branch `ai/working-block-spacing-plan` from `origin/dev`.
- [x] Inspected current transcript resources, `Working` XAML template, recursive expanded detail rendering, existing spacing geometry test, and historical working-detail plans.
- [x] Wrote this plan with current evidence, implementation shape, validation plan, and blocker ledger.
- [ ] Implement collapsed and expanded `Working` spacing fix.
- [ ] Add focused geometry tests.
- [ ] Run implementation validation.
- [ ] Commit implementation handoff.

## Planning Validation Evidence

- Source inspection only; no product build/test was run for this plan-only change.
- Product tests are not applicable until code/test implementation begins.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Exact visual acceptance | The screenshots identify perceived excess space, not a numeric pixel target | User/operator comparison screenshot after implementation | Headless geometry tests can quantify layout but not fully prove subjective visual feel | Use tight automated geometry thresholds and report manual screenshot acceptance separately | User supplied before-fix screenshots only | Open, non-blocking for planning | Do not claim screenshot acceptance until a post-fix visual check exists. |
| Collapsed vs expanded root cause | Avoid fixing only one state if the two gaps have different contributors | Geometry measurements from focused tests | Static XAML inspection shows likely contributors but not final rendered bounds | Add tests before changing resources and preserve separate collapsed/expanded assertions | Not yet requested beyond plan | Clear default | Implementation should measure both states first. |
| Sidecar/toolchain build path | Broad build may trigger sidecar ensure in environments with incompatible Node/Vite | Fixed local sidecar toolchain or approved sidecar-ensure opt-out for UI-only validation | Prior task showed sidecar ensure can fail for environment reasons unrelated to UI spacing | Use `-p:OpenCodeAvaloniaEnsureDevSidecar=false` for UI-only build/tests unless sidecar proof is explicitly required | Not separately confirmed for this task | Known non-blocking bypass | Record exact validation command and status during implementation. |
