# UI Snapshot Vision

This playbook covers the opt-in UI snapshot vision workflow for visual review of Avalonia control changes. It is a write-mode validation aid, not a product API, golden-image approval system, CI gate, or replacement for deterministic tests.

## When To Run

Run UI snapshots when a change affects visible control layout, dropdowns, flyouts, transcript density, composer chrome, or sample-local visual surfaces and a rendered image would reduce source-only styling risk.

Do not run this workflow during read-only investigation. It writes transient artifacts under ignored `.ui-snapshots/`.

## Commands

List available and deferred targets:

```bash
dotnet run --project tools/OpenCodeAvalonia.UiSnapshots -- --list
```

Capture the first popup/flyout proof targets:

```bash
dotnet run --project tools/OpenCodeAvalonia.UiSnapshots -- --out .ui-snapshots --only control-agent-picker-open,control-run-target-flyout,control-run-target-model-dropdown-open
```

Capture selected targets at explicit DIP sizes:

```bash
dotnet run --project tools/OpenCodeAvalonia.UiSnapshots -- --out .ui-snapshots --only control-constrained-width,control-mixed-transcript --sizes 900x700,360x700,1600x980
```

Capture the dedicated reasoning-line target at its required normal and narrow sizes:

```bash
dotnet run --project tools/OpenCodeAvalonia.UiSnapshots -- --out .ui-snapshots --only control-reasoning-lines --sizes 900x700,360x700
```

Capture the dedicated known-tool/exact-Task projection target at normal and narrow sizes:

```bash
dotnet run --project tools/OpenCodeAvalonia.UiSnapshots -- --out .ui-snapshots --only control-tool-projection --sizes 900x700,360x700
```

The runner initializes Avalonia.Headless with Skia rendering and writes artifacts under `.ui-snapshots/run-local/` by default.

Snapshots compile and render the current source checkout, so they prove candidate AXAML shape but not the provenance of a separately staged Windows launcher executable. When operator live UI disagrees with an accepted snapshot, treat the live mismatch as failed evidence. The Windows-native operator verifies the launcher's checkout-scoped artifact root/identity and reruns the exact Windows route; a WSL agent records that checkpoint as `not run` or `blocked on operator validation` and does not invoke or probe the launcher. Do not dismiss the mismatch as a visual-only discrepancy.

## Outputs

Each run writes:

- `manifest.json` with target id, requested DIP size, actual PNG pixel size, status, run-relative output path, popup-proof status where relevant, reviewer notes, and environment/capture metadata.
- `index.html` as a self-contained local gallery with relative image links and no external scripts, styles, or services.
- PNG files grouped by target id and size.

The manifest and gallery must not contain absolute repo, home, temp, provider/account, or workspace paths. Generated artifacts remain transient and ignored; do not stage PNGs or galleries for normal implementation work.

## Target Catalog

Available first-pass targets:

- `control-normal-dropdown`: standalone Fluent ComboBox dropdown reference for popup pixel capture.
- `control-agent-picker-open`: `OpenCodeControl` with the agent selector dropdown open.
- `control-run-target-flyout`: `OpenCodeControl` with the run-target flyout open.
- `control-run-target-model-dropdown-open`: run-target flyout plus nested model dropdown open.
- `control-selector-parity-normal`: closed composer agent/run-target selectors with no pointer-over selector state.
- `control-selector-parity-agent-hover`: closed composer agent/run-target selectors with pointer over the agent selector.
- `control-selector-parity-run-target-hover`: closed composer agent/run-target selectors with pointer over the run-target selector.
- `control-constrained-width`: narrow/control composer layout proof.
- `control-mixed-transcript`: mixed sanitized transcript density proof.
- `control-reasoning-lines`: sanitized collapsed/expanded completed reasoning rows, active `Thinking`, long-title trimming, title-free expanded body, visible sibling copy, and generic inline activity-indicator coexistence.
- `control-tool-projection`: sanitized exact active/completed/error/resumed Task rows, known-tool zero/one/many/long/unknown grammar, all four literal statuses in reserved non-trimming slots, narrow-width body-first trimming, a genuinely overflowing cluster-sensitive Task activity line, final summary lines, and an expanded Bash row preserving raw detail/actions. Its semantic preflight requires all statuses plus the active and completed summary text, verifies the shared three-column template and complete rendered status slots, requires its intentionally inexact supplied/resumed fixture summary to remain absent, and uses a production-valid blank-child completed receipt.

Deferred first-pass target:

- `sample-zellij-shell`: skipped until it can remain sidecar-free without public product APIs, sample orchestration, or broad sample-host seams.

## Review And Reporting

Review `index.html` first, then open individual PNGs when needed. For popup/flyout targets, verify the marker dropdown or flyout labels are visible in the PNG, not merely that the base control rendered.

For `control-tool-projection`, inspect both required PNGs. Confirm the overflowing Task activity line uses one contiguous measured middle ellipsis with retained beginning and ending content, active and final Task secondary lines stay subordinate, the inexact resumed row has no inherited summary, the expanded row retains raw fields/actions, no arbitrary generic payload value appears, and no extra disclosure/focus target or standalone activity row was introduced. Confirm all four first-line statuses remain complete at both widths and that body text, not the reserved status slot, trims at 360 DIPs. Treat any clipped or ellipsized literal status as failed evidence.

Report snapshot validation as `passed`, `failed`, `timed out`, `blocked`, or `not run`. If PNGs were generated but not visually inspected, say snapshot generation `passed` and visual acceptance `not run` or `not claimed`.

Do not use external AI/vision services unless explicitly authorized for the current task. Do not use real sessions, provider/account labels, prompts, workspace paths, timestamps, or raw test data as snapshot fixtures.
