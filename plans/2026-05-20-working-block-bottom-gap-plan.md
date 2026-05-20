# Working Block Bottom Gap Plan

Date: 2026-05-20

## Status

- Phase: implementation, review, validation, and local task-branch handoff commit complete; push/merge/cleanup remain out of scope.
- User request: there appears to be extra vertical space after the `Working` disclosure row in both expanded and collapsed states; make a Markdown plan to fix it.
- Branch: `ai/working-block-spacing-plan`.
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-working-block-spacing-plan`.
- Current confidence: high for a small control-layer spacing fix after geometry proof. The collapsed and expanded gaps likely share the synthetic `Working` message row trailing margin; compact-row bracket/rail height may also contribute visible slack, and expanded mode can additionally stack the last nested message margin with the outer synthetic row margin.
- Implementation lane result: added an internal resource-backed tight trailing presentation hint for synthetic `Working` rows and only the last expanded nested `Working` message. Normal transcript rows still use `OpenCodeControlTranscriptGroupMargin`; tight rows use `OpenCodeControlTranscriptTightTrailingGroupMargin` through XAML style class binding.
- Review lane result: approved with no required changes; normal spacing remains resource-backed, XAML scope is narrow, only synthetic `Working` rows and the final expanded nested `Working` message get tight trailing spacing, and geometry tests are meaningful.
- Max-confidence lanes: 4 read-only `investigate`/xhigh reviews: Avalonia layout (`session-id-0955`), projection/presentation state (`session-id-0954`), validation strategy (`session-id-0953`), and UX/scope/workflow (`session-id-0952`).

## Screenshot Reading

- Expanded screenshot: the `Working` disclosure is open, shows nested original tool rows, then a visible blank band before the next `Used tools successfully:` assistant text.
- Collapsed screenshot: the `Working` disclosure is closed and there is still a visible blank band before the same next assistant text.
- The screenshots suggest the problem is not the detail bubble itself; it appears at the boundary after the synthetic `Working` transcript message, and expansion likely stacks the nested-detail row's final message margin with the outer synthetic row margin.

## Current Evidence

- `OpenCodeControl.axaml` renders every top-level and nested transcript row through the same `TranscriptMessageTemplate`.
- `TranscriptMessageRoot` always uses `OpenCodeControlTranscriptGroupMargin`, currently `0,0,0,4`, so a synthetic `Working` message contributes a bottom margin even when collapsed.
- Expanded `Working` content is rendered recursively by `WorkingTranscriptDetailRegion` with `ItemTemplate="{StaticResource TranscriptMessageTemplate}"`, so hidden original messages inside the expanded detail also inherit the same message group margin.
- `OpenCodeControlTranscriptBlockSpacing` is `5`; it applies inside a message group between transcript blocks and the inline thinking indicator. This is probably not the collapsed-only issue because a collapsed `Working` synthetic message usually has just the disclosure block.
- `OpenCodeControlTranscriptBracketMargin` is `0,3,0,3`; together with the rail `MinHeight` and `toolDetailToggle` minimum height, the compact `Working` row can have row-height slack below the visible toggle text before the root margin is applied.
- `OpenCodeControlMessageFooterContentLaneMargin` is `24,1,0,0`. Footer spacing was intentionally left alone by the transcript top-gap fix and should not be changed unless geometry proves the visible gap is actually footer-adjacent.
- Existing geometry test `TranscriptMessageSpacingIsTightBetweenFooterAndNextMessage` locks ordinary footer-to-next-message spacing at roughly 3-4.75 px after `OpenCodeControlTranscriptGroupMargin` was reduced to 4.
- Existing projection tests prove expanded `Working` rows must reveal original hidden messages through the normal message template; the fix must preserve that original-message rendering and only tighten spacing.

## Max-Confidence Synthesis

- Human-needed decisions: none before implementation. Pixel targets can default from current headless geometry evidence and the screenshot concern; manual screenshot acceptance remains useful but non-blocking.
- True blockers: none.
- Dangerous ambiguity resolved by default: do not globally remove transcript group margin and do not compress every nested message inside expanded `Working`; target the outer synthetic row first, then only the last nested row if geometry proves an expanded-only double-stack remains.
- Material plan refinement: keep normal spacing resource-backed. Avoid a C# `Thickness` property that hard-codes the default margin and bypasses host theming/resource overrides. Prefer a narrow internal boolean/class-style presentation hint or scoped XAML resource behavior that keeps the default margin resource-backed.
- Material plan refinement: geometry tests need numeric caps, not post-change snapshot assertions. The collapsed boundary should be capped around `0` to `2.5` DIP from the visible toggle surface to the next text bubble when the outer synthetic trailing margin is removed. The expanded boundary from the last visible nested original-message surface to the next outer bubble should be no looser than the existing ordinary message cap (`<= 4.75` DIP) unless implementation explicitly preserves a named nested-detail separation.
- Material plan refinement: bracket/rail row-height slack is a plausible contributor. The first implementation pass should measure `WorkingDetailToggleButton`, `TranscriptMessageGroup`, and rail/bracket bounds before deciding whether margin-only tightening is sufficient.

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
   - row contributors: `TranscriptMessageGroup`, `TranscriptMessageBracket`, and rail bounds around the compact `Working` row, so bracket-driven slack is visible in test diagnostics/assertions;
   - compare against ordinary message spacing already covered by `TranscriptMessageSpacingIsTightBetweenFooterAndNextMessage`.
3. Prefer a targeted control-layer spacing fix over global resource changes:
   - collapsed `Working` should not pay the same trailing message-group bottom margin as a completed normal message;
   - expanded `Working` should avoid stacking the outer synthetic row margin with the last nested original-message margin.
4. Candidate low-risk fixes, in preferred order after measurement:
   - add a narrow internal presentation hint on `OpenCodeMessageViewItem` for tight trailing spacing and bind it through XAML in a way that keeps normal spacing resource-backed for ordinary rows;
   - if needed, mark only the last nested message created for expanded `Working` detail with a tight trailing presentation context so spacing between hidden original messages remains normal;
   - use a scoped resource override around `WorkingTranscriptDetailRegion` only if Avalonia resource lookup proves it reliably affects the needed final boundary without compressing all nested messages;
   - avoid setting `OpenCodeControlTranscriptGroupMargin` globally to zero unless tests prove all normal message boundaries still read correctly.
5. Keep the implementation data-first and local:
   - no public control API;
   - no converter unless XAML binding cannot express the narrow state cleanly;
   - no host/sample workaround;
   - no runtime/projection behavior change beyond internal presentation metadata if required.

## Acceptance Criteria

- Collapsed `Working` followed by the next visible assistant/user message has no obvious blank band; automated geometry should cap the boundary to the intended tight range established by the implementation test.
- Collapsed `WorkingDetailToggleButton` bottom to the next visible text bubble top is in the intended tight range, expected `0` to `2.5` DIP after the synthetic trailing margin is removed.
- Expanded `Working` followed by the next visible assistant/user message is no looser than the existing ordinary message cap, expected `<= 4.75` DIP from the last visible nested original-message surface to the next outer text bubble unless the implementation documents and tests an intentional nested-detail separation.
- Normal message-to-message and footer-to-next-message spacing remains within the existing tested ranges.
- Expanded `Working` still shows original hidden messages with rails and nested tool details, not a summary-only rendering.
- Disclosure button hit target, padding, min height, automation name, pointer handlers, and keyboard handlers remain intact.
- No public API, runtime, sidecar, sample orchestration, provider/account, or host-owned shell behavior changes.

## Implementation Notes

- Changed `src/OpenCodeAvalonia.Controls/OpenCodeMessageViewItem.cs` and `src/OpenCodeAvalonia.Controls/OpenCodeMessageRenderState.cs` to carry an internal `UsesTightTrailingSpacing` presentation hint. Synthetic `Working` rows set it to `true`; ordinary rows remain `false`.
- Changed expanded `Working` nested-message projection so only the last hidden original message is marked tight. Earlier hidden messages keep ordinary message spacing, preserving normal nested original-message rhythm.
- Changed `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`, `src/OpenCodeAvalonia.Controls/OpenCodeControl.Styles.axaml`, and `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml` so `TranscriptMessageRoot` margin is style/resource driven: normal rows use `OpenCodeControlTranscriptGroupMargin`; tight rows use new `OpenCodeControlTranscriptTightTrailingGroupMargin`.
- Added focused headless geometry tests in `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptRendering.cs` for collapsed and expanded `Working` boundaries. The collapsed test verifies the `WorkingDetailToggleButton` to next text bubble gap stays within `0` to `2.5` DIP and records bracket/group slack. The expanded test verifies only the final hidden nested row is tight, hidden-to-hidden spacing remains in the normal `3` to `4.75` DIP range, the last hidden bubble to next outer bubble stays within `0` to `4.75` DIP, and expanded original-message rails remain visible.
- Expanded `Working` did need last-nested-only tightening after the outer synthetic row fix to avoid preserving the last nested message's own trailing group margin at the boundary. The implementation leaves all non-final nested hidden messages on normal resource-backed spacing.
- No public control APIs, runtime behavior, work-boundary detection semantics, host/sample shell behavior, provider/account flows, disclosure button padding/min-height/automation/pointer/keyboard handlers, markdown spacing, footer metadata spacing, or message action layout were changed.

## Validation Plan

- Focused new Controls geometry tests for collapsed and expanded `Working` bottom boundary spacing.
- New geometry tests should use unique fixture text for hidden and final messages, include at least two hidden messages if nested-message tightening is introduced, and prove spacing between hidden original messages is not accidentally collapsed.
- Focused exact Controls test command for the new collapsed/expanded geometry tests, `TranscriptMessageSpacingIsTightBetweenFooterAndNextMessage`, and `TranscriptCollapsesCompletedRuntimeWorkBoundaryToWorkingRow`.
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
- [x] Ran 4 max-confidence read-only `investigate`/xhigh review lanes and synthesized material findings into this plan.
- [x] Implement collapsed and expanded `Working` spacing fix.
- [x] Add focused geometry tests.
- [x] Run implementation validation.
- [x] Commit implementation handoff.

## Planning Validation Evidence

- Source inspection plus max-confidence review only; no product build/test was run for this plan-only change.
- Max-confidence read-only review lanes returned no human-needed decisions and no true blockers. Material findings were incorporated into the current evidence, synthesis, implementation shape, acceptance criteria, and validation plan sections.
- Product tests are not applicable until code/test implementation begins.

## Implementation Validation Evidence

- passed: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~CollapsedWorkingRowUsesTightTrailingSpacingBeforeNextMessage|FullyQualifiedName~ExpandedWorkingRowOnlyTightensLastNestedMessageBeforeNextMessage|FullyQualifiedName~TranscriptMessageSpacingIsTightBetweenFooterAndNextMessage|FullyQualifiedName~TranscriptCollapsesCompletedRuntimeWorkBoundaryToWorkingRow" -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false -- RunConfiguration.MaxCpuCount=1` (`4` passed, `0` failed).
- passed: `dotnet build OpenCodeAvalonia.sln -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false` (`0` warnings, `0` errors).
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering|Risk=TranscriptScroll" -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false -- RunConfiguration.MaxCpuCount=1` (`21` matching Controls tests passed; other projects reported no matching tests).
- passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false -- RunConfiguration.MaxCpuCount=1` (Core `15`, Runtime `244`, Controls `200`, DebugHost `20`, ZellijSampleHost `60`; `539` total passed, `0` failed).
- passed: `git diff --check`.
- passed: changed-file conflict-marker scan using ripgrep for `^(<<<<<<<|=======|>>>>>>>)` returned no matches.
- not run: post-fix manual screenshot/operator visual acceptance.
- not applicable: runtime/current-RID live sidecar proof for this UI-only spacing scope.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Exact visual acceptance | The screenshots identify perceived excess space, not a numeric pixel target | User/operator comparison screenshot after implementation | Headless geometry tests can quantify layout but not fully prove subjective visual feel | Use tight automated geometry thresholds and report manual screenshot acceptance separately | User supplied before-fix screenshots only | Open, non-blocking for planning | Do not claim screenshot acceptance until a post-fix visual check exists. |
| Collapsed vs expanded root cause | Avoid fixing only one state if the two gaps have different contributors | Geometry measurements from focused tests | Static XAML inspection shows likely contributors but not final rendered bounds | Add tests before changing resources and preserve separate collapsed/expanded assertions | Not yet requested beyond plan | Clear default | Implementation should measure both states first. |
| Sidecar/toolchain build path | Broad build may trigger sidecar ensure in environments with incompatible Node/Vite | Fixed local sidecar toolchain or approved sidecar-ensure opt-out for UI-only validation | Prior task showed sidecar ensure can fail for environment reasons unrelated to UI spacing | Use `-p:OpenCodeAvaloniaEnsureDevSidecar=false` for UI-only build/tests unless sidecar proof is explicitly required | Not separately confirmed for this task | Known non-blocking bypass | Record exact validation command and status during implementation. |
| Implementation lane handoff commit | Repo normal write flow expects a local task-branch commit for durable handoff | Handoff-mode coordinator/user authorization after implementation lane | The implementation lane was explicitly forbidden from committing, but this handoff lane is authorized to create the local commit | Review status/diff/conflicts/secrets, update final evidence, then create the local task-branch commit | Handoff request explicitly authorized local commit only | Clear | Do not push, merge, rebase, amend, reset, cleanup, or delete branches. |
