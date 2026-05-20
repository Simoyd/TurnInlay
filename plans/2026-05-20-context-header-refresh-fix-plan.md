# Context Header Refresh Fix Plan

Date: 2026-05-20
Status: Implemented and validated; local commit pending.

## Request

The bottom help-text removal is good, but the context readout now shown in the top header stays at `--` even after a message appears. Investigate, plan, and fix the stale context display.

## Investigation Findings

- `ContextSizeTextBlock` is still bound to `ContextSizeText` in the top `ToolbarTitleRow`, so the header move did not remove the binding path.
- `OpenCodeControlViewModel.SyncMessages(...)` refreshes `_contextTokenCount` on transcript changes, so the update path runs when transcript messages change.
- The live runtime parser flattens `step-finish.tokens` diagnostics to keys such as `input` and nested keys such as `cache.read`; it does not add a `tokens.` prefix for direct token properties.
- Before this fix, `OpenCodeControlViewModel` recognized only `tokens.total` and `total`. If the sidecar emitted an input-only token diagnostic, the control saw a transcript message but kept the context readout at `--`.

## Plan

1. Update context-token extraction to recognize current sidecar input-token diagnostics.
   - Prefer explicit totals (`tokens.total`, `total`) when present.
   - Fall back to input/prompt-style token diagnostics (`input`, `tokens.input`, `prompt_tokens`, etc.) when no total is available.
   - Do not sum output/completion tokens into the context readout; the readout is intended to approximate current context consumed by the prompt/input side.
2. Add a regression test where the control starts at `--`, a transcript message with an input-token diagnostic arrives, and the header readout updates to the compact percentage text.
3. Keep the existing header placement, bottom-help removal, and visible no-`Context` label behavior unchanged.
4. Validate with focused lifecycle/control tests, `Risk=ControlRichSurface`, fast suite, build with sidecar ensure disabled if the local Node/Vite sidecar blocker persists, and docs checks.

## Acceptance Criteria

- Header context readout updates from `--` when a transcript change introduces a message with current sidecar-style input token diagnostics.
- Existing total-token diagnostics continue to work.
- The readout remains in the top header and the bottom help text remains absent.
- No runtime route, sidecar startup, public API, or sample-shell workaround is added.

## Flat Done Ledger

- [x] Created dedicated task worktree `OpenCodeAvalonia-context-header-refresh-fix` on branch `ai/context-header-refresh-fix`.
- [x] Inspected header binding, view-model context update path, runtime token diagnostic parsing, and existing tests.
- [x] Identified likely root cause: context extraction ignores direct `input` token diagnostics emitted from `step-finish.tokens`.
- [x] Implemented extraction fallback for total-token diagnostics plus input/prompt-token diagnostics.
- [x] Added regression test for transcript-change update from direct `input` token diagnostics.
- [x] Ran validation:
  - passed: `dotnet build OpenCodeAvalonia.sln -m:1 -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
  - passed: `dotnet test OpenCodeAvalonia.sln --no-build --filter "FullyQualifiedName~ContextHeaderUpdatesFromInputTokenDiagnosticOnTranscriptChange" -m:1 -- RunConfiguration.MaxCpuCount=1`.
  - passed: `dotnet test OpenCodeAvalonia.sln --no-build --filter "FullyQualifiedName~ContextHeader" -m:1 -- RunConfiguration.MaxCpuCount=1`.
  - passed: `dotnet test OpenCodeAvalonia.sln --no-build --filter "Risk=ControlRichSurface" -m:1 -- RunConfiguration.MaxCpuCount=1`.
  - passed: `dotnet test OpenCodeAvalonia.sln --no-build --filter "Speed!=Slow" -m:1 -- RunConfiguration.MaxCpuCount=1`.
  - passed: `git diff --check`, Markdown conflict-marker scan, and targeted stale wording scan.
- [ ] Commit task branch handoff.

## Manual Blocker And Bypass Ledger

- Manual blockers: none identified for code/test fix.
- Bypasses used: sidecar ensure was disabled for build/test validation because this is a control-only diagnostic parsing/display fix and the prior closeout already identified local Node.js/Vite requirements as blocking sidecar-inclusive build proof.
- Known environment caveat: sidecar-inclusive build remains unclaimed unless rerun in a Node-compatible environment.
