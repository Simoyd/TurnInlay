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

- `control-transcript-loading-{light,dark}`: a synthetic transcript held at the real preparation commit, with pane-local loading and an enabled composer. Capture at `900x700,360x700`; this proves the displayed loading slot, not parser duration or native readiness. Prepared current/Working/history siblings use the explicit finite preparation drain before capture, not elapsed-time readiness.

- `control-pending-reply-{light,dark}`: a held synthetic approval reply through the real Allow once handler; inspect truthful pending heading, disabled reply buttons, normal/narrow measured wrapping and host-theme contrast at `900x700,360x700`. No native request or provider is involved.

- `control-normal-dropdown`: standalone Fluent ComboBox dropdown reference for popup pixel capture.
- `control-agent-picker-open`: `OpenCodeControl` with the agent selector dropdown open.
- `control-run-target-flyout`: `OpenCodeControl` with the run-target flyout open.
- `control-run-target-model-dropdown-open`: run-target flyout plus nested model dropdown open.
- `control-selector-parity-normal`: closed composer agent/run-target selectors with no pointer-over selector state.
- `control-selector-parity-agent-hover`: closed composer agent/run-target selectors with pointer over the agent selector.
- `control-selector-parity-run-target-hover`: closed composer agent/run-target selectors with pointer over the run-target selector.
- `control-constrained-width`: narrow/control composer layout proof.
- `control-mixed-transcript`: mixed sanitized transcript density proof.
- `control-working-{collapsed,expanded}-{light,dark}`: one human-message Working region with a superseded answer and native notices, the latest answer outside and an independent active background row. Capture at `900x700,360x700`; inspect the existing disclosure, keyboard focus, nested copy/notice surfaces and unchanged density. Static fixtures do not prove native scheduling or Windows interaction.
- `control-phase-one-light` and `control-phase-one-dark`: sanitized expanded instruction notice, collapsed skill/internal notices and retained-file copy card. Capture at `900x700,360x700`; inspect complete disclosure text, focus, filename trimming and unchanged density. This static scene is not selected-history, clipboard, native scheduling or desktop association proof.
- `control-phase-one-selected-{light,dark}`: one selected compaction region, expanded two-file instruction group, full first disclosure, collapsed internal notice, keyboard focus and retained-copy hover. `control-phase-one-feedback-{light,dark}`: the real child Reject entry opens the focused optional-feedback card, with hovered Cancel and a disabled unavailable-file card. Capture both at `900x700,360x700`; verify wrapping, contrast and reachable actions. These scenes use synthetic session state, not native scheduling or desktop applications.
- `control-reasoning-lines`: sanitized collapsed/expanded completed reasoning rows, active `Thinking`, long-title trimming, title-free expanded body, visible sibling copy, and generic inline activity-indicator coexistence.
- `control-retry-failure` and `control-retry-success`: sanitized persisted retry boundaries, separate attempt rails, closed title-only thoughts, one whole-source copy owner, inline cause/budget, and stopped versus successful completion. Capture at `900x700,360x700`; inspect wrapping and retained historical failure text. These static scenes do not prove live scheduling or Windows deployment.
- `control-session-error-light` and `control-session-error-dark`: visible session fault plus preserved unsent draft with the session menu closed. Capture at `900x700,360x700`; inspect wrapped/selectable explanation, the trailing underlined Clear action, composer reachability and unchanged permanent row density. These scenes do not prove Windows interaction or native recovery.
- `control-tool-projection`: sanitized qualified Pending/Running/Completed/Error Task rows, one unqualified Pending `~ Delegating…` placeholder, one unqualified non-Pending generic Task, known-tool zero/one/many/long/unknown grammar, all four generic literal statuses, narrow-width title/body trimming, a genuinely overflowing cluster-sensitive Task activity line, final summary lines, and a normal-width expanded Bash row preserving raw detail/actions. Its semantic preflight separately verifies the shared adaptive header, complete generic literal status owners, both Pending paths, qualified passive symbols/Running animation-class selection with hidden literal header status, placeholder activity/descriptor suppression, active and completed summary text, intentionally inexact supplied/resumed summary omission, and the production-valid blank-child completed receipt.
- `control-background-{active,results,expanded}-{light,dark}`: sanitized independent active shell/child/image stack with a Ready parent, queued and consumed collapsed result notices, and expanded full result with Copy/Open child actions. Capture at `900x700,360x700`; inspect title trimming, visible Queued badges, absent collapsed body preview, and wrapped expanded actions. Theme suffixes select the host variant; existing fixed control resources remain dark. These static fixtures do not contact providers or prove live job scheduling.

Deferred first-pass target:

- `sample-zellij-shell`: skipped until it can remain sidecar-free without public product APIs, sample orchestration, or broad sample-host seams.

## Review And Reporting

Review `index.html` first, then open individual PNGs when needed. For popup/flyout targets, verify the marker dropdown or flyout labels are visible in the PNG, not merely that the base control rendered.

For `control-tool-projection`, inspect both required PNGs. Confirm the overflowing Task activity line uses one contiguous measured middle ellipsis with retained beginning and ending content, active and final Task secondary lines stay subordinate, the inexact resumed row has no inherited summary, the normal-width expanded row retains raw fields/actions, no arbitrary generic payload value appears, and no extra disclosure/focus target or standalone activity row was introduced. Confirm qualified Task rows show marker, passive state indicator, and trusted title with no literal status suffix/far-right slot; the title trims at 360 DIPs while the indicator remains complete. Confirm the unqualified Pending row shows `~ Delegating…` with no invented or untrusted title/activity, and the unqualified non-Pending Task remains generic with a complete literal status. Deterministic snapshots prove static geometry/state selection, not Running motion smoothness.

Report snapshot validation as `passed`, `failed`, `timed out`, `blocked`, or `not run`. If PNGs were generated but not visually inspected, say snapshot generation `passed` and visual acceptance `not run` or `not claimed`.

Do not use external AI/vision services unless explicitly authorized for the current task. Do not use real sessions, provider/account labels, prompts, workspace paths, timestamps, or raw test data as snapshot fixtures.
