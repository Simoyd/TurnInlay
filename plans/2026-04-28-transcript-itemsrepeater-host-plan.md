# Transcript ItemsRepeater Host Plan

Date: 2026-04-28

## Goal

Remove the visible top-level selector/list chrome from the transcript so messages read as floating transcript groups while scrolling: no top-level hover wash, no selected row state, and no apparent `ListBox`/`ListView` container.

The implementation target is to replace `ListBox#TranscriptItems` with an explicit `ScrollViewer` plus `ItemsRepeater`, preserve the existing dense message-group template and scroll behavior, and update tests so future regressions cannot reintroduce selector chrome.

## Current Evidence

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml:401` hosts the transcript as `ListBox#TranscriptItems` with `ScrollViewer.*` attached properties and a `StackPanel` items panel.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml:412-855` contains the large transcript message `DataTemplate` that nested `Working`, `Compacted`, and compaction-event detail regions reuse through `#TranscriptItems.ItemTemplate` at lines `749`, `764`, and `773`.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:119` and `:235` store/find the transcript host as `ListBox`.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:1681-1692` discovers the internal `ScrollViewer` through the `ListBox` visual tree.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:1757-1777` calls `ListBox.ScrollIntoView` before forcing the bottom offset.
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs:1890-1932` captures/restores viewport anchors by enumerating realized `ListBoxItem` containers.
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs` has direct `ListBox` assumptions at lines `104`, `3729`, `3798`, `3846`, `3896`, `3942`, `4213`, `4638`, and helper assumptions around lines `7667-7802`.
- `docs/reference/control-contract.md:180` records that a previous variable-height virtualization direction caused disruptive scrollbar extent jumps. The migration must remove selector chrome without blindly reintroducing that failure mode.

## Analysis Threads

Read-only xhigh analysis was split by task:

| Track | Scope | Result |
| --- | --- | --- |
| XAML transcript host | Template extraction, nested template reuse, host shape | Extract the existing transcript item template into `TranscriptMessageTemplate`, replace the outer `ListBox` with named `ScrollViewer` + `ItemsRepeater`, and replace nested `#TranscriptItems.ItemTemplate` bindings with the named template. |
| Code-behind scroll behavior | `ListBox`, `ScrollIntoView`, internal scroller discovery, viewport anchors | Find the named scroll viewer directly, remove `ScrollIntoView`, retain bottom-lock correction passes, and replace `ListBoxItem` anchor lookup with top-level message-root lookup. |
| Test impact | Direct casts, scroll helpers, anchor helpers, chrome coverage | Replace `ListBox` helpers with named scroll/repeater helpers, anchor against `TranscriptMessageGroup`, preserve slow scroll tests, and add a no-selector-chrome regression test. |
| Avalonia API | `ItemsRepeater`, layout, realization, virtualization, pitfalls | `ItemsRepeater` is the right non-selecting host. Because this repo is on Avalonia `12.0.1` and already backed away from variable-height virtualization, implementation should verify layout API at compile time and prefer measured/non-virtualizing behavior unless the slow scroll suite proves virtualized layout stable. |

## Decisions

- Replace the top-level selector. Do not keep `ListBox` as the transcript host once the migration is implemented.
- Keep `x:Name="TranscriptItems"` for the repeater where practical so existing naming and tests have a stable conceptual target.
- Add `x:Name="TranscriptScrollViewer"` to the explicit scroll host and make code-behind depend on that named scroll viewer rather than template discovery.
- Extract the transcript message template into a named resource, `TranscriptMessageTemplate`, and use that resource for top-level messages and nested expanded detail message regions.
- Preserve the existing measured variable-height behavior first. Use `ItemsRepeater` with an Avalonia 12-supported non-virtualizing vertical layout, such as `NonVirtualizingStackLayout` or `StackLayout DisableVirtualization="True"`, after compile-time API confirmation. Do not enable virtualized `StackLayout` in the same slice unless the existing slow transcript scroll suite proves bottom-follow, off-bottom anchoring, resize, and huge mixed transcript behavior remain stable.
- Keep all visual identity, grouping, hover/focus affordance, and actions inside message templates. No top-level item background, border, hover, pressed, selected, or focus fill should exist.
- Keep keyboard accessibility explicit. If a transcript container must receive keyboard scroll events, make the scroll host focusable and preserve a quiet visible keyboard focus cue only where needed; do not add a full-row selected/focus background.

## Implementation Sequence

1. Verify Avalonia 12 `ItemsRepeater` layout API in the product project by compiling a minimal migration shape rather than guessing namespace/property names.
2. Move the body of `ListBox.ItemTemplate` into `UserControl.Resources` as `DataTemplate x:Key="TranscriptMessageTemplate"` without changing the inner message visual tree.
3. Replace nested detail-region template bindings with `ItemTemplate="{StaticResource TranscriptMessageTemplate}"`.
4. Replace outer `ListBox#TranscriptItems` with:
   - `ScrollViewer#TranscriptScrollViewer` in `Grid.Row="2"`
   - `HorizontalScrollBarVisibility="Disabled"`
   - `VerticalScrollBarVisibility="Auto"`
   - `AllowAutoHide="False"`
   - inner `ItemsRepeater#TranscriptItems` bound to `Messages` and `TranscriptMessageTemplate`
   - non-virtualizing vertical layout for the first migration pass unless slow scroll proof supports virtualized layout.
5. Remove `ListBox#TranscriptItems` and `ListBox#TranscriptItems > ListBoxItem` styles. Add only transcript-scoped `ItemsRepeater`/scroll-host layout styles if needed for stretch, clipping, or focus.
6. Change code-behind fields and constructor lookup from `ListBox` to `ItemsRepeater` plus named `ScrollViewer`.
7. Wire `ScrollChanged`, layout, size, wheel, pointer, and keyboard handlers to the explicit scroll host/repeater as appropriate.
8. Replace `EnsureTranscriptScrollViewer()` template discovery with direct named-scroll-host validation or a no-op guard.
9. Remove `ListBox.ScrollIntoView`; keep `ScrollViewer.ScrollToEnd()` plus explicit bottom offset and the existing queued correction passes.
10. Replace anchor discovery with top-level `TranscriptMessageGroup` anchors whose `DataContext` is an `OpenCodeMessageViewItem`, avoiding nested expanded transcript detail roots when capturing top-level scroll anchors.
11. Preserve detail-expander anchor logic because it already accepts arbitrary `Control` anchors and uses the scroll viewer directly.
12. Update tests to find `ItemsRepeater#TranscriptItems` and `ScrollViewer#TranscriptScrollViewer`, and to anchor against realized `TranscriptMessageGroup` controls instead of `ListBoxItem`.
13. Replace `TranscriptRenderingUsesStableStackPanelForLongSessions` with an ItemsRepeater host/no-selector test that asserts the repeater host exists, no named transcript `ListBox` exists, no `ListBoxItem` ancestors wrap `TranscriptMessageGroup`, and realized message roots remain positive after layout.
14. Preserve existing slow scroll behavior tests for bottom-follow, off-bottom anchoring, resize, huge mixed transcript monotonic scroll, and tail resize. Update only helpers and host assumptions.
15. Add an explicit visual-regression test named `TranscriptHostDoesNotExposeSelectableTopLevelChrome` or similar. It should prove the top-level transcript host is not a selector and that visible message roots are not wrapped by `ListBoxItem` containers.
16. Update `docs/reference/control-contract.md` after implementation to replace the current `ListBox` renderer truth with the new `ItemsRepeater` renderer truth, including the non-selector/no-top-level-chrome rule and whether the first pass is non-virtualizing or slow-suite-proven virtualizing.

## Validation Plan

Use the gated test-selection workflow from `docs/playbooks/test-selection.md`.

Minimum validation for implementation:

1. `dotnet build OpenCodeAvalonia.sln`
2. Targeted fast/control tests that cover transcript rendering and template behavior.
3. Slow transcript scroll risk group: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`
4. Fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
5. Re-run every test that fails during the session by exact test name after fixing it.

Manual visual smoke is useful but not required to close the automated implementation scope. If manual visual QA is later used as required evidence, record the explicit manual QA acceptance checkpoint before treating it as accepted.

## Implementation Notes

- Implemented the host migration with `ScrollViewer#TranscriptScrollViewer` plus `ItemsRepeater#TranscriptItems`.
- Added `Avalonia.Controls.ItemsRepeater` `12.0.0` because the repo-current `Avalonia` `12.0.1` base package does not expose `ItemsRepeater`; NuGet has no `Avalonia.Controls.ItemsRepeater` `12.0.1` package, and `12.0.0` builds cleanly against the repo.
- Used `NonVirtualizingStackLayout` for the repeater. A first compile/test pass with the virtualizing `StackLayout` path reproduced scroll/extent instability in the slow transcript risk tests, so the implementation follows the plan's measured non-virtualizing first-pass decision.
- Replaced `ListBoxItem` viewport anchors with top-level `TranscriptMessageGroup` anchors whose `DataContext` belongs to the top-level `Messages` collection, avoiding nested expanded detail message groups.

## Validation Results

- `dotnet build OpenCodeAvalonia.sln`: passed after adding the repeater package and switching to the available `12.0.0` package version; final rerun also passed with 0 warnings and 0 errors.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptHostDoesNotExposeSelectableTopLevelChrome"`: passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`: passed, 4 matching controls tests.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`: failed once on the default virtualizing layout path, then passed after switching to `NonVirtualizingStackLayout` and rerunning the failed exact tests.
- Failed exact tests rerun after the fix and passed: `TranscriptAutoFollowsOnlyWhileUserRemainsAtBottom`, `HugeMixedTranscriptSlowUserScrollTopToBottomStaysMonotonicAndRelocksOnlyAtBottom`, `HugeMixedTranscriptHostResizePreservesCorrectScrollMode`, and `TranscriptOffBottomAppendAndTailResizePreserveOperatorAnchor`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed, including 10 core tests, 85 runtime tests, 129 controls tests, and 11 sample-host tests.

## Done Ledger

| Item | Status | Owner | File scope | Deliverable | Verification | Blocker | Done when | Manual decision/resource need | Bypass/fallback used or proposed | User confirmation state |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Plan current migration | Completed | Coordinator | `plans/2026-04-28-transcript-itemsrepeater-host-plan.md`, `plans/README.md` | Durable implementation plan for ListBox-to-ItemsRepeater transcript host migration | Plan review plus local commit | None | Plan is committed on task branch | None | None | Not needed |
| Extract transcript template | Completed | Implementation agent | `OpenCodeControl.axaml` | `TranscriptMessageTemplate` resource used by top-level and nested detail regions | Build plus transcript rendering/scroll tests | None | Nested details render normal message groups from named template | None | None | Not needed |
| Replace selector host | Completed | Implementation agent | `OpenCodeControl.axaml` | `ScrollViewer#TranscriptScrollViewer` + `ItemsRepeater#TranscriptItems`; no outer `ListBox` | `TranscriptHostDoesNotExposeSelectableTopLevelChrome` | None | Transcript has no top-level `ListBoxItem` wrappers or selector state | None | `NonVirtualizingStackLayout` selected after virtualized layout reproduced extent instability | Not needed |
| Port scroll code | Completed | Implementation agent | `OpenCodeControl.axaml.cs` | Named scroller wiring, no `ScrollIntoView`, message-root anchor lookup | `Risk=TranscriptScroll` passed after failed exact tests were rerun | None | Bottom-follow and off-bottom anchor behavior match current tests | None | Existing correction passes preserved; captured-start-bottom relock rule retained | Not needed |
| Port tests | Completed | Implementation agent | `OpenCodeControlTests.cs` | Helpers and assertions updated from `ListBox`/`ListBoxItem` to `ItemsRepeater`/message roots | Targeted no-selector test, `Risk=TranscriptRendering`, and `Risk=TranscriptScroll` | None | Tests assert behavior rather than selector implementation | None | None | Not needed |
| Update durable docs after implementation | Completed | Implementation agent | `docs/reference/control-contract.md`, `docs/architecture/current-state.md`, this plan | Current transcript rendering truth reflects the new host | Docs diff review plus final validation | None | Docs no longer claim current top-level `ListBox` path after code changes land | None | None | Not needed |
| Commit implementation | Completed | Implementation agent | Task branch | Local task-branch commit | `scripts/agent-commit-task.ps1` summary | None | Completed implementation is committed locally and not pushed unless requested | None | None | Not needed |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Open Questions

None blocking. The implementation path is clear enough to proceed without another user decision.

## Completion Integrity Notes

- The migration implementation, tests, docs, validation, and local task-branch commit are complete for this work unit.
- Clean implementation completion requires code, tests, docs, validation, and a local task-branch commit.
- If Avalonia 12 `ItemsRepeater` layout APIs differ from the anticipated XAML, fix the implementation to compile against repo-current Avalonia `12.0.1` rather than changing the product decision back to a selector host.
