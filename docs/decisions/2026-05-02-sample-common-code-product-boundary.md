# Sample Common Code Product Boundary

Date: 2026-05-02

Status: Accepted

## Decision
OpenCodeAvalonia does not use a separate sample orchestration layer by default.

When code is common between sample hosts, classify it before extracting it:

- Runtime/session/control integration belongs in product code under `src/`, usually `OpenCodeAvalonia.Runtime`, `OpenCodeAvalonia.Core`, or `OpenCodeAvalonia.Controls`.
- Host-facing reusable contracts, adapters, lifecycle behavior, persistence/restore behavior, diagnostics capture mechanics, and control integration APIs belong under `src/` rather than in `samples/`.
- Sample-only shell convenience may stay in samples when it is only about demonstrating a host shell, such as demo panel models, debug UI state, sample CLI argument parsing, sample-only logging display, or Zellij sample layout loading.
- A `SampleOrchestration` project must not be created merely because DebugHost and SampleHost share runtime/session/control setup code. That is evidence the reusable component or runtime contract likely needs improvement.

## Rationale
The supported product is the reusable control/runtime/contracts foundation. A layered sample orchestration helper would risk becoming a second unofficial framework and would hide integration work that downstream hosts should receive through the actual component.

Samples should teach and compose. They should not own reusable runtime behavior, host integration contracts, or policy that product code should expose cleanly.

## Consequences
- Before creating any shared sample helper, agents must ask whether the duplication is product-worthy integration code. If yes, move or add the capability under `src/`.
- Shared sample code is acceptable only when it is clearly sample-shell/demo convenience and remains replaceable without changing public product behavior.
- `samples/OpenCodeAvalonia.SampleOrchestration` remains not present and is not the default extraction target. It would require a later current plan that proves the code is sample-shell-only, tiny, replaceable, and not product-worthy.
- The debug-host/Zellij-sample-host split does not create permission for a sample orchestration layer.
