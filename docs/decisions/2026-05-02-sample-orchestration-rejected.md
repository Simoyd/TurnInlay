# Sample Orchestration Rejected

Date: 2026-05-02

Status: Accepted

## Decision
`samples/OpenCodeAvalonia.SampleOrchestration` is permanently rejected for this repo.

Do not create a `SampleOrchestration` project, test project, layer, package, namespace, or shared sample orchestration engine in future work.

## Rationale
Any common runtime, session, lifecycle, diagnostics, persistence, contract, or control-integration code that would be useful to DebugHost and SampleHost belongs in the actual reusable product under `src/`.

Any remaining shared code between sample hosts should stay local to the sample shell and be clearly about demo presentation, debug display, command-line parsing, fixture data, or Zellij sample layout behavior. That does not justify a separate orchestration layer.

## Consequences
- Historical plans that mention `samples/OpenCodeAvalonia.SampleOrchestration` are superseded for implementation routing.
- The future-consideration promotion gate cannot promote `SampleOrchestration`; changing this would require a new explicit decision record that reverses this one.
- The debug-host/Zellij-sample-host split proceeds without a shared sample orchestration project.
- Agents should move reusable integration behavior into `src/` or keep sample-shell convenience code inside the relevant sample host project.
