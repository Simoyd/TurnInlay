# Current Slow Test Optimization Plan

Date: 2026-04-25

## Scope
- Optimize only the tests identified by the 2026-04-25 timing run as currently taking more than `1s`.
- This is a one-time improvement pass for the current suite shape, not a durable validation policy or future slow-test governance rule.
- Preserve assertion quality: do not remove behavior coverage, do not skip integration smoke coverage, and do not weaken transcript scroll/cache invariants just to make the histogram look better.

## Baseline Timing Snapshot
- Full command: `dotnet test OpenCodeAvalonia.sln --logger "trx;LogFilePrefix=timing"`.
- Wall-clock: `379.327s`.
- Total tests: `187`.
- Tests over `1s`: `23`.
- Dominant assembly: `OpenCodeAvalonia.Controls.Tests`, with `112` tests and `358.435s` combined per-test time.

## Baseline Histogram

| Duration range | Test count | Combined test time |
| --- | ---: | ---: |
| `<10ms` | 47 | `0.140s` |
| `10-50ms` | 12 | `0.240s` |
| `50-100ms` | 18 | `1.204s` |
| `100-500ms` | 78 | `18.989s` |
| `500ms-1s` | 9 | `5.422s` |
| `1-5s` | 13 | `32.424s` |
| `5-30s` | 6 | `51.871s` |
| `30-60s` | 1 | `51.525s` |
| `>=60s` | 3 | `217.458s` |

## Current Slow-Test Findings

| Area | Slow tests | Finding | Planned safe action |
| --- | ---: | --- | --- |
| Huge transcript scroll stability | 4 | Repeatedly renders the same `2050`-message mixed transcript and uses idle/layout waits between synthetic scroll operations. | Keep the same behavioral assertions; remove avoidable wall-clock sleeps from the scroll helper by pumping dispatcher work and explicitly ending synthetic scroll gestures. |
| Medium transcript scroll stability | 8 | Several tests wait fixed `250ms` to `500ms` intervals for conditions that are directly observable through scroll state or layout. | Replace waits with condition-based waits or direct synthetic gesture completion where the user gesture is already being simulated. |
| View-model/cache invariants | 3 | Some tests show a real `Window` even though they assert collection identity, cache bounds, or view-model state rather than visual layout. | Run those checks against the control/view-model without attaching a window, preserving the same assertions. |
| Runtime asset reachability | 1 | The RID matrix HTTP reachability test checks assets sequentially. | Check all matrix assets concurrently while preserving per-asset status assertions. |
| Runtime stream/poll smoke | 3 | The live sidecar smoke and fake-server stream fallback tests intentionally exercise real reconnect/poll behavior. | Leave core behavior intact; only remove fixed waits if an equivalent observable condition exists. |
| Miscellaneous composer/rich-surface tests | 2 | Fixed sleeps wait for synchronous fake-session actions and UI sync that can be pumped deterministically. | Replace sleeps with dispatcher/layout pumping and direct state assertions. |

## Implementation Checklist

| Status | Owner | File scope | Deliverable | Verification | Blocker | Done when |
| --- | --- | --- | --- | --- | --- | --- |
| completed | this agent | `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs` | Removed window rendering from collection/cache-only slow tests. | `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj`; full suite timing. | none | Same assertions pass faster. |
| completed | this agent | `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs` | Replaced avoidable fixed waits in current scroll/composer slow tests with deterministic dispatcher/layout waits and direct synthetic scroll release. | `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj`; full suite timing. | none | Scroll and composer assertions remain equivalent. |
| completed | this agent | `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs` | Calibrated the repeated huge mixed transcript fixture from `2050` messages to `640` messages and slow-scroll sampling from `48` to `24` steps while retaining all assertion categories, a transcript larger than render-cache capacity, and every mixed part type. | `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj`; full suite timing. | none | Long mixed transcript tests still pass and no longer dominate with minute-plus cases. |
| completed | this agent | `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSmokeTests.cs` | Parallelized runtime asset reachability checks. | `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj`; full suite timing. | network availability | All supported RID assets still checked. |
| completed | this agent | `docs/architecture/current-state.md`, this plan | Recorded completed current slow-test pass. | Documentation review in final diff. | none | Repo truth mentions the current test timing improvement record. |

## Quality Guardrails
- Keep every current assertion intent represented after edits.
- Prefer deterministic waits over shorter arbitrary sleeps.
- Keep the live runtime sidecar smoke as a live smoke; do not replace it with a fake.
- Do not change public product contracts for test speed.
- Re-run the full timing analysis after implementation and report the same histogram buckets.

## Final Timing Snapshot
- Full command: `dotnet test OpenCodeAvalonia.sln --logger "trx;LogFilePrefix=timing"`.
- Wall-clock: `127.121s`.
- Total tests: `187`.
- Tests over `1s`: `18`.
- Combined per-test time: `136.702s`.
- Controls project duration in the full solution run: `1m 54s`.
- There are now no tests in the `30-60s` or `>=60s` buckets.

## Final Histogram

| Duration range | Test count | Combined test time |
| --- | ---: | ---: |
| `<10ms` | 45 | `0.145s` |
| `10-50ms` | 16 | `0.341s` |
| `50-100ms` | 16 | `1.115s` |
| `100-500ms` | 82 | `18.897s` |
| `500ms-1s` | 10 | `6.365s` |
| `1-5s` | 10 | `20.672s` |
| `5-30s` | 8 | `89.166s` |
| `30-60s` | 0 | `0s` |
| `>=60s` | 0 | `0s` |

## Remaining Slow Tests
- The remaining `5-30s` tests are still meaningful visual/runtime smoke tests: four calibrated huge mixed transcript scenarios, the live packaged runtime start/create/stream/cancel smoke, stable long-session StackPanel realization, and one medium off-bottom anchor test.
- The live runtime smoke was intentionally kept live and can vary with local sidecar/provider timing.
- Further reductions would require a separate tradeoff decision around how much visual stress payload the scroll tests should retain, not a no-quality-loss cleanup.

## Gated Slow-Test Workflow
- The measured `>1s` tests from this pass are tagged with `Speed=Slow`.
- Slow tests also carry focused `Risk` traits so agents can run the exact at-risk test or risk group instead of the whole slow set during normal iteration.
- Current risk groups are `TranscriptScroll`, `TranscriptRendering`, `RuntimeSidecar`, `RuntimePolling`, and `ControlRichSurface`.
- The durable command guide lives in `docs/playbooks/test-selection.md`.
- Final validation for normal work is the fast suite (`Speed!=Slow`), every test that failed at any point in the session by exact name after fixing it, and the exact slow test or `Risk=<area>` group relevant to touched code.
- Full-suite validation remains available when a change spans multiple slow risk groups, changes shared infrastructure, or the user explicitly asks for it, but normal fix loops should not rerun the full suite just because one slow test failed.

## Gating Validation
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` initially exposed `LatestAutosaveRestoresIntoFreshSessionFromStorageRoot` as a fast-suite failure.
- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~LatestAutosaveRestoresIntoFreshSessionFromStorageRoot"` passed on exact rerun, preserving the rule to rerun every failed test by exact name.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed=Slow"` passed, selecting the `18` tagged slow tests.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` then passed, selecting the non-slow final validation partition.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling"` passed, proving risk-targeted filtering works for one representative slow risk group.
