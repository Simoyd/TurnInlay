# Branch-Added Limit Repair Plan

Date: 2026-07-17

## Outcome

Repair the four branch-added limit families identified after the fresh-pane provider catalog regression without replacing them with unbounded behavior at real external or artifact boundaries.

## Scope

1. Replace built-in `/provider` full-catalog consumption with a selected-sidecar compact connected-model projection containing only Runtime-owned fields.
2. Remove schema-blind JSON rules that reject arrays or strings solely from generic property names while retaining strict JSON, duplicate-property, route-envelope, and real byte/depth boundaries.
3. Remove the fixed 30-second total deadline from managed built-in HTTP operations; retain a bounded deadline for advanced external endpoints and preserve caller/disposal/terminal cancellation.
4. Separate WSL stdout/stderr retention and derive stdout capacity from the maximum accepted provenance envelope instead of a shared 64 KiB budget.
5. Keep docs, selected-sidecar pins, tests, and provenance aligned with the resulting upstream commit.

## Non-Goals

- Do not redesign event replay/backpressure, transcript paging, child-task receipts, approvals, rendering, or pre-existing limit families.
- Do not weaken immutable launch, selected-sidecar provenance, archive validation, external endpoint defenses, strict UTF-8, duplicate-property rejection, or process cleanup.
- Do not add retries, fallbacks, polling, or reconciliation to hide failures.

## Acceptance

- The selected built-in sidecar exposes only connected provider/model selection facts on the Runtime bootstrap route; raw provider options, headers, costs, auth, and disconnected catalog rows are absent.
- Managed Runtime uses that compact route and no longer subjects it to `Facts8M`.
- Valid long descriptions, large arrays, and more than 32 permission patterns are not rejected based only on property names.
- Managed built-in HTTP honors caller/disposal/terminal cancellation without a total wall-clock deadline; advanced external endpoints retain the explicit deadline.
- The maximum accepted WSL provenance envelope fits the stdout contract independently of stderr diagnostics.
- Parent gitlink, Runtime pin, SidecarEnsure pin, docs, and tests identify one exact local upstream commit.

## Done Ledger

- [x] Source-only root-cause wave completed and synthesized.
- [x] Four branch-added mechanisms compared against the merge base.
- [x] Safe root-level candidate selected; no arbitrary limit increase selected.
- [x] Compact selected-sidecar provider projection implemented and tested upstream.
- [x] Runtime transport/schema/process changes implemented with focused deterministic coverage.
- [x] Selected-sidecar gitlink/pins/docs aligned in the parent candidate.
- [ ] Focused, fast, matching slow-risk, and selected-artifact validation completed.
- [ ] Required independent hard-risk review completed and findings resolved.
- [ ] Task-branch handoff commit created.

## Manual Blocker And Bypass Ledger

| Item | Required proof | Blocker | Bypass | Status |
| --- | --- | --- | --- | --- |
| Windows native launch/provider catalog | Normal Windows SampleHost launch and fresh-pane catalog | WSL agent cannot use Windows interop | None | Operator-owned, not run |
| Managed Windows-to-WSL lifecycle | Real packaged managed-WSL provisioning and launch | WSL agent cannot invoke Windows WSL host route | None | Operator-owned, not run |
| Upstream publication | Remote-reachable selected gitlink | Push not authorized | None | Local-only; retain worktree |
| Avalonia Developer Tools installation | `AvaloniaUI.DeveloperTools` available | No blocker | None | Already installed; package and required app hooks present |

Selected local upstream commit: `a344f8573ded7a9ac9cab355ea37ff7d06748f03` on `avalonia/event-runtime-convergence`.

## Validation Route

- Upstream focused provider HTTP test and formatting/typecheck applicable to touched files.
- Focused Runtime bootstrap, event-envelope, process-output, managed-WSL provenance, pin, and diagnostics tests.
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`
- `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`
- Any additional exact slow test selected by touched route risk.
- `git diff --check`, pin/gitlink equality, submodule cleanliness, and final secret/conflict scans.

## Validation Evidence

- Upstream provider HTTP test: passed 6, skipped 1, failed 0, 247 assertions.
- Upstream changed-file Prettier check: passed.
- Upstream JavaScript SDK regeneration: passed; generated client includes `/provider/runtime`.
- Upstream JavaScript SDK typecheck and generated-file Prettier check: passed.
- Upstream package typecheck: blocked by the same four pre-existing errors in `src/mcp/index.ts`, `src/tool/task.ts`, and `test/session/compaction.test.ts`; no touched provider file error was reported.
- Focused .NET limit/bootstrap/lifecycle tests: passed 6/6 after correcting stdout reservation and shared-bootstrap client lifetime issues found by the first run.
- Serialized solution build before the parent validation commit: passed with 0 warnings and 0 errors, but its SidecarEnsure step realigned the initialized submodule to the prior committed parent gitlink; it is build proof only, not selected-artifact proof for `a344f8573ded7a9ac9cab355ea37ff7d06748f03`, and must be rerun after the parent records the new gitlink.
- Focused SidecarEnsure suite before the parent validation commit: failed 14, passed 331, skipped 1 because the tests correctly observed the prior committed parent gitlink while the Runtime and SidecarEnsure pins already selected `a344f8573ded7a9ac9cab355ea37ff7d06748f03`; rerun is required after recording the coherent parent gitlink.
