# Branch-Added Limit Repair Plan

Date: 2026-07-17

## Outcome

Repair the safely removable branch-added limit families identified after the fresh-pane provider catalog regression, and leave the managed transport deadline unchanged where removing it would create indefinite-hang risk.

## Scope

1. Replace built-in `/provider` full-catalog consumption with a selected-sidecar compact connected-model projection containing only Runtime-owned fields.
2. Remove schema-blind JSON rules that reject arrays or strings solely from generic property names while retaining strict JSON, duplicate-property, route-envelope, and real byte/depth boundaries.
3. Evaluate removing the fixed 30-second total deadline from managed built-in HTTP operations. The cumulative review established that shared bootstrap and ordinary managed calls do not yet have a guaranteed independent cancellation owner, so the user-directed safe result is to retain the existing deadline and advise that this item is blocked rather than ship indefinite behavior.
4. Separate WSL stdout/stderr retention and derive stdout capacity from the maximum accepted provenance envelope instead of a shared 64 KiB budget.
5. Keep docs, selected-sidecar pins, tests, and provenance aligned with the resulting upstream commit.

## Non-Goals

- Do not redesign event replay/backpressure, transcript paging, child-task receipts, approvals, rendering, or pre-existing limit families.
- Do not weaken immutable launch, selected-sidecar provenance, archive validation, external endpoint defenses, strict UTF-8, duplicate-property rejection, or process cleanup.
- Do not add retries, fallbacks, polling, or reconciliation to hide failures.

## Acceptance

- The selected built-in sidecar exposes only connected provider/model selection facts on the Runtime bootstrap route; raw provider options, headers, costs, auth, and disconnected catalog rows are absent.
- Managed Runtime uses that compact route through the existing `Facts8M` byte/depth/complexity/normalized-memory boundary instead of sending the full provider catalog through that boundary.
- Valid long descriptions, large arrays, and more than 32 permission patterns are not rejected based only on property names.
- The existing 30-second transport deadline remains on managed and external endpoints because managed shared operations lack a guaranteed cancellation owner; deadline removal is explicitly blocked rather than replaced with indefinite hangs.
- The maximum accepted WSL provenance envelope fits the stdout contract independently of stderr diagnostics.
- Parent gitlink, Runtime pin, SidecarEnsure pin, docs, and tests identify one exact local upstream commit.

## Done Ledger

- [x] Source-only root-cause wave completed and synthesized.
- [x] Four branch-added mechanisms compared against the merge base.
- [x] Safe root-level candidate selected; no arbitrary limit increase selected.
- [x] Compact selected-sidecar provider projection implemented and tested upstream.
- [x] Runtime transport/schema/process changes implemented with focused deterministic coverage.
- [x] Selected-sidecar gitlink/pins/docs aligned in the parent candidate.
- [x] Focused, fast, matching slow-risk, and selected-artifact validation completed.
- [x] Required independent hard-risk review completed and findings resolved.
- [x] Task-branch handoff commits created.

## Manual Blocker And Bypass Ledger

| Item | Required proof | Blocker | Bypass | Status |
| --- | --- | --- | --- | --- |
| Windows native launch/provider catalog | Normal Windows SampleHost launch and fresh-pane catalog | WSL agent cannot use Windows interop | None | Operator-owned, not run |
| Managed Windows-to-WSL lifecycle | Real packaged managed-WSL provisioning and launch | WSL agent cannot invoke Windows WSL host route | None | Operator-owned, not run |
| Upstream publication | Remote-reachable selected gitlink | Push not authorized | None | Local-only; retain worktree |
| Avalonia Developer Tools | Optional diagnostics tooling | Superseded after this plan's validation by `docs/decisions/2026-07-17-no-avalonia-devtools.md` | Removed from repository and WSL | No longer part of current repository truth |
| Managed transport deadline removal | Guaranteed cancellation owner for shared bootstrap and ordinary managed requests | Current shared operations can outlive a cancelled waiter or remain pending while the sidecar stays alive | Retain the existing 30-second deadline | Safety-blocked; unchanged and advised |

Selected local upstream commit: `8f0aa6adab51a8d1004dd64414a530736794db58` on `avalonia/event-runtime-convergence`.

## Validation Route

- Upstream focused provider HTTP test and formatting/typecheck applicable to touched files.
- Focused Runtime bootstrap, event-envelope, process-output, managed-WSL provenance, pin, and diagnostics tests.
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`
- `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`
- Any additional exact slow test selected by touched route risk.
- `git diff --check`, pin/gitlink equality, submodule cleanliness, and final secret/conflict scans.

## Validation Evidence

- Final upstream provider HTTP test: passed 6, skipped 1, failed 0, 688 assertions.
- Upstream changed-file Prettier check: passed.
- Upstream JavaScript SDK regeneration: passed; generated client includes `/provider/runtime`.
- Upstream JavaScript SDK typecheck and generated-file Prettier check: passed.
- Upstream package typecheck: blocked by the same four pre-existing errors in `src/mcp/index.ts`, `src/tool/task.ts`, and `test/session/compaction.test.ts`; no touched provider file error was reported.
- Focused .NET limit/bootstrap/lifecycle tests: passed 6/6 after correcting stdout reservation and shared-bootstrap client lifetime issues found by the first run.
- Serialized solution build before the parent validation commit: passed with 0 warnings and 0 errors, but its SidecarEnsure step realigned the initialized submodule to the prior committed parent gitlink; it is build proof only, not selected-artifact proof for `a344f8573ded7a9ac9cab355ea37ff7d06748f03`, and must be rerun after the parent records the new gitlink.
- Focused SidecarEnsure suite before the parent validation commit: failed 14, passed 331, skipped 1 because the tests correctly observed the prior committed parent gitlink while the Runtime and SidecarEnsure pins already selected `a344f8573ded7a9ac9cab355ea37ff7d06748f03`; rerun is required after recording the coherent parent gitlink.

## Independent Review

- Cumulative hard-risk review `session-id-0220` reviewed parent `51b1d0152cd47a4a752356d1188c8efdcf904430..79ae4d9959436d6cec949b07df92f16c88b16856` and upstream `91dd2fc84f8803c40efdff7c670d6ecf2aac0429..a344f8573ded7a9ac9cab355ea37ff7d06748f03`.
- Accepted repairs: restore bounded compact-route reading; retain the managed deadline because cancellation ownership is not guaranteed; make compact provider defaults/schema parsing coherent and strict; restore typed event identity checks at actual routing consumers; derive stdout capacity from the exact maximum LF/CRLF envelope and prove independent stderr retention; reconcile live docs and plan state.
- The review's broad aggregate-allocation concern is bounded by the retained 80 MiB global-event envelope and the HTTP byte/depth/token/normalized-memory profiles. This task restores typed routing identities but does not promote a redesign of the already accepted unbounded lossless event queue or every pre-existing parser consumer.
- Targeted re-review in the same session at parent `23f5d0321a2322aa78d8e4783c6799b0ec5cffdc` resolved OCA-CR-01, OCA-CR-02, OCA-CR-05, and OCA-CR-06, and left two P1 residuals: case-ambiguous compact variant IDs and malformed-present event identities falling back to nested/absent semantics. The candidate now rejects case-insensitive variant duplicates, rejects malformed-present outer and nested routing identities, and treats whitespace required tool identities as malformed; focused proof is pending final broad reruns.
- Final targeted remediation review in the same session verified candidate `715dc3c6d45da4067a04f48cb8a4e0ae5c010119`: OCA-RR-01 and OCA-RR-02 are resolved, no material P0/P1 finding remains, and no further source repair or remediation review is required.

## Safety Candidate Validation Before Targeted Residuals

- Final parent validation candidate: `2bfb995b7b974d141a167841a5341110c2e83120`.
- Final selected upstream source/gitlink: `8f0aa6adab51a8d1004dd64414a530736794db58`; upstream branch and worktree remained clean after forced exact-source build.
- Focused repaired-boundary tests: passed 9/9, covering strict compact provider rejection, over-limit compact provider body rejection, typed global-event session identity, producer-valid approval patterns, shared bootstrap, long descriptions/large arrays, and independent exact WSL output budgets.
- Focused SidecarEnsure source/identity tests: passed 345, skipped 1, failed 0.
- Forced exact-selected-source sidecar build: passed and recorded as source-workspace-cold; dependency-cache-cold is not claimed.
- Final serialized solution build: passed with 0 warnings and 0 errors.
- Canonical fast suite final run: passed 2,378, skipped 4, failed 0. Two earlier runs exposed three unrelated intermittent failures: `RuntimeOverlaysLiveCompactionSummaryTextWithoutDowngradingAuthoritativeBoundary`, `RenderedTranscriptRichProseIslandGroupsHeadingAndSafeAdjacentMarkdown`, and `RevertVisibilityCancelsInFlightAcquisitionAndRedoReacquiresCurrentTask`; each exact rerun passed 1/1 before the clean final suite.
- Final helper-driven all-slow suite: passed 36, skipped 0, failed 0. An earlier pre-review all-slow run had one timing-sensitive active-follow-up failure; its exact rerun passed 1/1 and its full `Risk=RuntimeSidecar` rerun passed 64/64. `Risk=RuntimePolling` passed 3/3.
- Final pin/gitlink equality, upstream cleanliness, `git diff --check`, unresolved-conflict scan, and targeted stale-wording scans: passed.
- Windows native provider/UI proof and managed Windows-to-WSL lifecycle proof remain operator-owned and not run. Upstream publication remains unauthorized; the retained task worktree is required.

## Targeted Residual Repair Validation

- Residual repair candidate: `7fbb1e48`.
- Solution build with sidecar provisioning disabled: passed with 0 warnings and 0 errors; the subsequent helper-driven RuntimeSidecar run refreshed and verified the selected app-local artifact.
- Focused case-ambiguous variant and malformed-present event identity tests: passed 14/14, including valid distinct variants and producer-valid event controls.
- Current Runtime test project in the canonical fast command: passed 1,357, skipped 4, failed 0. That command's other projects passed except for one unrelated Avalonia.Headless dispatcher-ownership failure in `WorkspaceSwitchUsesOwningTabWorkspaceWhenActiveTabChangesDuringRestart`; its exact rerun passed 1/1. The prior clean full fast run remains applicable to unchanged projects, while current affected Runtime coverage is fresh.
- Final matching `Risk=RuntimeSidecar` group: passed 64/64. The prior clean all-slow run remains applicable to unchanged slow surfaces; RuntimeSidecar evidence was refreshed after the residual source mutation.
