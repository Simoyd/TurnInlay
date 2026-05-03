# Debug Host Usability Pass Plan

Date: 2026-05-03

## Scope
- Rework the DebugHost window into a side-by-side debug container with `OpenCodeControl` as the primary left surface and host/debug controls in a fixed right panel.
- Widen the default window and remove the top-stacked setup layout and red control border.
- Improve polish and usability with sample-local styling, concise sections, wrapping debug log rows, tooltips, and automation names.
- Keep one active `OpenCodeControl` instance and avoid product-control, Zellij parity, editor/browser/viewer/terminal, or sample-orchestration work.

## Assumptions And Unknowns
- The main layout file after the rename is `samples/OpenCodeAvalonia.DebugHost/MainWindow.axaml`.
- A fixed right panel around 440px balances setup/debug controls with the reusable control at a roughly 1500px default width.
- Headless UI tests can prove structure, accessibility metadata presence, and key behavior, but they cannot prove subjective visual quality.
- Manual visual QA is not available in this agent run.

## Done Checklist
| Item | Status | Verification | Notes |
| --- | --- | --- | --- |
| Replace top-stacked layout with left control plus right debug/setup panel | Complete | Headless test and reviewed XAML | Preserved existing `x:Name` values where practical |
| Widen default/minimum window and remove red debug border | Complete | XAML review and headless property test | Control is visually primary in the left star column |
| Group workspace/storage/start/reset/back/status/context/diagnostics/debug log in right panel | Complete | Headless structure test | Actions remain ordinary keyboard-reachable controls |
| Add sample-local styling, section cards, concise helper copy, and wrapping log rows | Complete | XAML review and headless test where practical | Product control style resources were not edited |
| Add automation names and useful tooltips for touched UI | Complete | Headless accessibility metadata test | Formal accessibility validation remains post-RC |
| Update docs and commit local task branch handoff | Ready | Stale-reference search, validation, commit hash | Do not push or merge |

## Validation
- Headless DebugHost tests for one-control layout, side panel affordances, accessibility metadata, diagnostics behavior, and existing host wiring.
- Targeted stale-reference searches for old active names, paths, and routes.
- `git diff --check`.
- `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` when feasible with a wide timeout.

## Validation Results
- Passed: `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- Passed: `dotnet test tests/OpenCodeAvalonia.DebugHost.Tests/OpenCodeAvalonia.DebugHost.Tests.csproj --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` with 20 tests, including side-by-side layout and accessibility metadata coverage.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` with Core 15, Runtime 120, Controls 170, and DebugHost 20 tests.
- Passed with normal line-ending normalization warnings only: `git diff --check`.
- Not run: manual visual QA and full Debug sidecar ensure. The manual visual QA limitation is the resolved bypass ledger row below; no manual visual acceptance or one-step sidecar proof is claimed.

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Visual polish manual QA | Subjective visual acceptance of the redesigned DebugHost window | Human visual review of the running Avalonia window on the target display | This agent can edit XAML and run headless/build/test validation, but cannot visually inspect the rendered app in a real desktop session | Use reviewed XAML plus headless structure/accessibility tests as scoped proof; do not claim manual visual acceptance | Accepted by task instruction to record this bypass when manual visual QA is unavailable | Resolved bypass, no open blocker for code handoff | Report the nuance in final validation and leave optional manual smoke review to the coordinator |
