# Test Selection

This playbook records the current slow-test gating workflow for the tests measured over `1s` in the 2026-04-25 timing pass.

The goal is faster iteration without hiding relevant regressions. Do not treat this as permission to skip risky coverage when the touched code can affect it.

## Traits

The currently measured slow tests are tagged with:

- `Speed=Slow`: excluded from the normal fast iteration command.
- `Risk=TranscriptScroll`: transcript scroll anchoring, bottom-locking, resize, and huge mixed transcript visual stress.
- `Risk=TranscriptRendering`: long transcript realization and stable StackPanel rendering.
- `Risk=RuntimeSidecar`: packaged runtime sidecar startup/create/stream/cancel smoke and live upstream asset reachability checks.
- `Risk=RuntimePolling`: event-stream disconnect, fallback polling, and active-run settling.
- `Risk=ControlRichSurface`: rich control capability/toggle surface rendering.

## Fast Iteration

Run the current sub-1s/default suite during normal edit loops:

```powershell
dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"
```

If a fast test fails, fix the issue and rerun that single failed test first:

```powershell
dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~ExactFailingTestName"
```

## Risk-Targeted Slow Tests

Run only the slow risk group that matches the changed code.

| Changed area | Command |
| --- | --- |
| Transcript scroll anchoring, bottom-locking, resize/reflow, detail expansion, huge transcript fixtures | `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` |
| Long transcript item realization or transcript panel selection | `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"` |
| Runtime sidecar resolver, upstream asset reachability, packaged runtime startup, session create/submit/cancel smoke | `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar"` |
| Runtime SSE disconnect handling, polling fallback, active run status settling | `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling"` |
| Rich control capability/toggle display surfaces | `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` |

When the risk is narrower than the group, run the exact at-risk slow test instead of the whole group:

```powershell
dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~HugeMixedTranscriptHostResizePreservesCorrectScrollMode"
```

## Final Validation For Normal Work

Before committing normal work, run:

```powershell
dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"
```

Also run:

- Every test that failed at any point in the session, by exact test name after the fix.
- Every slow risk group or exact slow test that matches the changed code.
- The full suite only when the change spans multiple slow risk groups, changes shared test/product infrastructure, or the user explicitly asks for full validation.

Do not use `Speed!=Slow` as the only validation when the touched code can affect one of the tagged slow risk groups.
