# 2026-06-08 OpenCode 1.16.2 Max-Confidence Update Plan

## Status

- Phase: max-confidence planning complete; ready for a separate implementation prompt.
- Last updated: 2026-06-08.
- Current confidence: high for target/ref selection and update boundaries; moderate-high for affected seam inventory until implementation initializes/fetches the submodule and performs source-level diffs; no runtime/artifact claim is made by this plan-only pass.
- Next action: if explicitly authorized in a later prompt, start the upstream/submodule implementation route in this task worktree, verify the target commit, port/minimize custom seams, validate, and commit the upstream and parent handoffs.

## Goal

Update OpenCodeAvalonia's repo-selected custom OpenCode sidecar lineage from the current `1.15.10-avalonia.*` fork to an OpenCode `v1.16.2`-based custom sidecar, while minimizing the seam against upstream changes.

The intended implementation must:

- find and use the correct official OpenCode `v1.16.2` source commit;
- update `upstream/opencode` to a fetchable custom fork commit based on that source;
- thoroughly investigate upstream changes that affect OpenCodeAvalonia runtime/control requirements or existing custom sidecar seams;
- remove custom code that is now redundant only when source plus live artifact proof shows the upstream behavior satisfies the current OpenCodeAvalonia contract;
- refactor/fix only the update-affected seams, not conduct generic repo cleanup;
- preserve the custom-sidecar-only, 1:1 repo-selected version-lock policy.

## Scope

- Upstream OpenCode source work under `upstream/opencode`, in this thread's assigned parent task worktree only.
- Parent repo changes needed to align resolver identity, sidecar ensure tooling, managed WSL package identity, runtime parsers/state, tests, and docs with the new selected sidecar.
- Update-related seam minimization: classify each current custom seam as **port**, **adapt**, **remove as redundant**, or **retire/fail closed**, with evidence.
- Source, generated route/API, current-RID artifact, and parent validation needed for the updated selected custom sidecar.

## Out Of Scope

- Implementation during this planning pass.
- Generic refactors unrelated to the `v1.16.2` update.
- Official OpenCode sidecar support, ambient `PATH` sidecars, arbitrary custom suffixes, dynamic sidecar negotiation, or broad multi-version compatibility.
- New product scope for upstream Desktop/TUI shell, PTY terminal, editor/browser/file-viewer surfaces, provider/account/config UI, MCP/resource browsers, LSP surfaces, workspace control-plane UI, or package-managed sidecar acquisition unless explicitly promoted later.
- Parent branch push/merge, release creation, tag push, or release-asset publication unless separately authorized by the repo workflow/user.

## Human Decisions

None for planning or for the default implementation route.

Human input is needed only if implementation cannot publish/prove the custom release identity and wants to continue as a deliberately dev-only update, or if it proposes to promote an upstream-only feature into OpenCodeAvalonia product scope.

## Authority Inputs

- `AGENTS.md`: workflow, product boundary, sidecar policy, validation, plan/ledger, and final-state rules.
- `worktree-flow` skill: protected-root/task-worktree/submodule/publish/commit procedure.
- `max-confidence` skill: read-only investigate review lanes and plan-artifact synthesis.
- `docs/architecture/current-state.md`: current sidecar/runtime truth.
- `docs/decisions/2026-04-27-custom-sidecar-only-runtime-policy.md`.
- `docs/decisions/2026-05-03-repo-sidecar-version-lock-policy.md`.
- `docs/decisions/2026-04-27-upstream-runtime-artifact-intake-gate.md`.
- `docs/decisions/2026-04-28-upstream-submodule-task-branch-publication.md`.
- `docs/playbooks/test-selection.md` and `docs/playbooks/docs-maintenance.md`.
- Precedent plan: `plans/2026-05-24-opencode-1-15-10-update-plan.md`.

## Current And Target Facts

| Item | Value |
| --- | --- |
| Current selected sidecar identities | release `1.15.10-avalonia.20260524.1`; dev `1.15.10-avalonia.dev` |
| Current parent gitlink / resolver expected fork commit | `6b9b5b22d3cca9c119188f7fb1ce02bff22f523b` |
| Current official baseline | OpenCode `v1.15.10` tag commit `d74d166acf40e51146f8547216913a4e787a4bc1` |
| Target official tag | `v1.16.2` |
| Target official tag commit | `76c631d198f9ff620e15468e45f3457d50481b57` |
| Target tag package version proof | `packages/opencode/package.json` at `76c631d...` reports `1.16.2` |
| Release metadata caveat | GitHub release metadata names target commitish `9b09075bb75cdf75115f89b47c5707396c6a93bc`; raw package metadata at that commit reports `1.16.0`, so the tag commit is the authoritative default unless implementation-time verification proves otherwise. |
| Fork remote | `.gitmodules` points `upstream/opencode` at `https://github.com/Simoyd/opencode.git`. |
| Fork target caveat | A read-only `ls-remote` quick probe found no `v1.16.2` tag on `Simoyd/opencode`; implementation must publish a task-scoped `avalonia/...` branch with the custom fork commit before parent integration. |
| Planned custom release identity | `1.16.2-avalonia.20260608.1`, unless implementation deliberately updates the dated release identity before publication/proof. |
| Planned custom dev identity | `1.16.2-avalonia.dev` |
| Planned family marker | `1.16.2-avalonia.`; still not support for arbitrary custom suffixes. |
| Planned upstream branch | `avalonia/opencode-1-16-2` by default. |
| Plan-only worktree caveat | `upstream/opencode` was intentionally not initialized during read-only review lanes; implementation must inspect real source after submodule init/fetch. |

## Max-Confidence Review Lanes

| Lane | Session | Lens | Material synthesis |
| --- | --- | --- | --- |
| 1 | `session-id-0431` | Upstream source/custom seam delta | Use tag `76c631d...`; EventV2/global-event/workspace/storage shifts need adaptation; public UI/PTY/auth bypasses require fail-closed proof; source layout moved toward core packages. |
| 2 | `session-id-0430` | Parent runtime contracts/parsers/state | Main consumed route/event shapes remain present, but official `v1.16.2` does not contain OCA custom routes such as `/turns`, `/compacted_range`, staged context, debug stream diagnostics, `/agent`, and `/command`; parser audit must include new part kinds such as `patch`, `snapshot`, `agent`, `retry`, and `step-start`. |
| 3 | `session-id-0429` | Security/auth/isolation | Keep generated Basic auth and loopback endpoint validation; do not adopt `auth_token`; audit new env flags such as `OPENCODE_CLIENT` and `OPENCODE_DISABLE_CHANNEL_DB`; preserve managed WSL fail-closed state isolation. |
| 4 | `session-id-0428` | Artifact/provenance/workflow | Use tag commit, preserve asset names, push a fetchable `avalonia/...` submodule branch, update resolver/tool identities, and block release claims until release assets/provenance exist; consider making legacy PowerShell ensure delegate/fail closed. |
| 5 | `session-id-0427` | Validation/proof quality | Require upstream typecheck, HttpApi route inventory, focused tests, parent no-ensure build, default build, fast suite, `Risk=RuntimeSidecar`, and `Risk=RuntimePolling`; source-only and fake-server proof remain insufficient. |
| 6 | `session-id-0426` | Product boundary/minimality/docs | Keep v1.16.2 as a sidecar/source update, not product expansion; explicitly disposition every custom seam; update current-truth docs/tests only after behavior changes. |

## Defaults And Decisions Made

- **Target source ref:** use official `v1.16.2` tag commit `76c631d198f9ff620e15468e45f3457d50481b57`, not release target commitish `9b09075...`, unless write-mode verification proves the metadata discrepancy has a different explanation.
- **Policy posture:** keep custom-sidecar-only and 1:1 version lock. No official/ambient fallback, arbitrary suffix support, or dynamic route/version negotiation.
- **Identity path:** default to release `1.16.2-avalonia.20260608.1` plus dev `1.16.2-avalonia.dev`. If release assets cannot be published/proven, stop blocked or get an explicit dev-only scope decision; do not silently imply release artifact availability.
- **Upstream branch:** use `avalonia/opencode-1-16-2` or another task-scoped `avalonia/...` branch; do not use `ai/...`, tags, default branches, or hidden refs for submodule publication.
- **Redundancy rule:** remove custom sidecar code only when the implementation proves the upstream `v1.16.2` behavior covers OpenCodeAvalonia's current contract through source tests and the selected runnable artifact. Otherwise port or fail closed.
- **New upstream features:** classify as awareness/future unless needed to preserve existing normalized behavior.
- **`auth_token`:** OpenCodeAvalonia should not use upstream query auth. Treat any `auth_token` occurrence as a redaction/hardening audit item, not a new seam.
- **Models/dev generation:** if the v1.16.2 build route fetches model data during generation, either pin/supply the model snapshot input for reproducibility or record the external snapshot as an artifact-provenance caveat.

## Implementation Work Packages

### 0. Preflight And Exact Target Lock

- Verify the parent task worktree root, branch, and clean status.
- Initialize/update `upstream/opencode` only inside the assigned task worktree.
- Verify submodule remote is `https://github.com/Simoyd/opencode.git`.
- Fetch only the refs needed for the task in write mode.
- Verify:
  - official `anomalyco/opencode` or `sst/opencode` tag `v1.16.2` resolves to `76c631d198f9ff620e15468e45f3457d50481b57`;
  - `packages/opencode/package.json` at the selected commit reports `1.16.2`;
  - release asset names still include the resolver names already used by OpenCodeAvalonia;
  - the release target commitish mismatch is recorded and not used accidentally.

### 1. Source Delta And Seam Inventory

Create an explicit seam-disposition table before editing upstream source.

Mandatory current custom seams to inventory:

- `/session/{id}/turns`, work-boundary facts, compaction replay, and final-output projection support.
- `/session/{id}/context/stage` and `/session/{id}/context/stage/{contextId}` provider-only context behavior.
- `/session/{id}/compacted_range` if compaction recall remains claimed.
- `/debug/stream-diagnostics` and the full sanitized producer chain.
- `/event`, filtered `/event?sessionID=...`, `/global/event`, EventV2/global bus integration, envelope directory/workspace/session routing, and diagnostic instrumentation.
- `x-opencode-directory` decoding, canonical directory emission, and workspace-routing disable/fail-closed behavior.
- Built-in Basic auth behavior for root, instance, raw/v2/doc/public UI/PTY/static routes, and SSE endpoints.
- `/agent`, `/command`, session action routes, `/session/{id}/children`, `/session/{id}/todo`, `/permission`, `/question`, `/provider`, and `/find/file` shape compatibility.
- Visible context through `POST /session/{id}/message` with `noReply = true`; do not reintroduce the retired `/context/history` route unless a current dependency is found.
- Dev-source custom-fork markers currently checked by `OpenCodeServerProcess.IsValidUpstreamRoot`.

Likely redundancy/minimization targets to prove or reject:

- Upstream EventV2/global-event directory/workspace payloads may replace parts of the custom `/global/event` wrapper, but only if the parent runtime's directory-first/session-fallback dispatch semantics remain exact.
- Upstream workspace/directory routing may replace parts of the custom workspace-routing middleware, but OCA still needs fail-closed selected-workspace isolation and `OPENCODE_AVALONIA_DISABLE_WORKSPACE_ROUTING` behavior unless proven unnecessary.
- Upstream background-job/subtask/session references may reduce child-task inference code only if deterministic foreground parent task lifecycle facts remain equivalent.
- Upstream compaction or message metadata may reduce custom `/turns` or `/compacted_range` code only with route/projection proof.
- Legacy `scripts/ensure-opencode-dev-sidecar.ps1` may be changed to delegate to `.NET` SidecarEnsure or fail closed if it is now redundant and stale.

### 2. Upstream Custom Sidecar Port

- Create a submodule branch from the selected official tag commit.
- Port only required OCA custom behavior that is not replaced by upstream-equivalent behavior.
- Keep upstream fork seams additive, generic, and merge-friendly.
- Update generated HttpApi/OpenAPI/SDK files only through the upstream-required generation route; do not commit transient local `openapi.json`, caches, or generated junk.
- Re-audit source areas likely changed by `v1.16.2`:
  - `packages/opencode/src/server/routes/instance/httpapi/**` and current equivalents;
  - `packages/opencode/src/session/**`, MessageV2, compaction, staged context, and tool/part handling;
  - bus/global event and EventV2 bridge sources;
  - auth/public UI/PTY/static route middleware;
  - workspace/project/core package layers;
  - provider/model/agent/command schema generation;
  - build/generation scripts and model data inputs.

Required upstream source proof before parent gitlink advance:

- Dependency install if needed for the upstream repo state.
- Upstream typecheck.
- Focused tests for touched session, event, auth, workspace routing, staged context, compaction, diagnostics, and HttpApi behavior.
- `bun run test:httpapi` or current equivalent with route coverage/auth/effect scenarios and no missing required routes.
- Upstream `git diff --check`.

### 3. Parent Runtime, Tooling, Tests, And Docs Refactor

After the upstream custom commit is validated and fetchable:

- Advance parent `upstream/opencode` gitlink to the fetchable custom fork commit.
- Update `OpenCodeRuntimeSidecarResolver` selected identity constants, release tag, expected fork commit, asset/provenance messages, and exact supported-version tests.
- Update `tools/OpenCodeAvalonia.SidecarEnsure` defaults, managed WSL package validation, stamp identity, and package manifest identity checks.
- Update or retire/delegate legacy sidecar ensure scripts that duplicate stale behavior.
- Update `OpenCodeServerProcess.IsValidUpstreamRoot` to require package version `1.16.2` plus current custom markers at the new source paths.
- Re-audit launch env scrub/fingerprint for new upstream behavior-changing flags, at minimum `OPENCODE_CLIENT`, `OPENCODE_DISABLE_CHANNEL_DB`, and any new `OPENCODE_*` workspace/config/auth/permission/provider/model/runtime flags.
- Preserve Basic auth only; add/update redaction for `auth_token` if any upstream URL or diagnostic path can surface it.
- Re-audit C# parsers for current `MessageV2` and event shapes:
  - part types `patch`, `snapshot`, `agent`, `retry`, `step-start`, richer tool/media/file fields, and nested provider/API/auth/context/output error fields;
  - `session.error`, `retry.action`, `retry.next`, status, idle, and action payloads;
  - provider/model/agent/command catalog shapes and stale snapshot import scrubbing;
  - approvals/questions and stale refresh race behavior;
  - child-session task lifecycle facts and fail-closed ambiguity handling.
- Update tests that assert exact sidecar identities, release URIs, expected fork commit, dev-source markers, managed WSL manifest identity, rejected official sidecars, stale cache rejection, auth behavior, and route/event proof.
- Update docs only after behavior is true:
  - `docs/architecture/current-state.md`;
  - `docs/reference/compatibility-versioning.md`;
  - `docs/reference/release-readiness.md`;
  - `docs/reference/control-contract.md` if public/advanced route-state behavior changes;
  - `docs/reference/transcript-projection.md` if `/turns`, compaction, replay, or final-output projection changes;
  - sidecar policy decisions with supersession notes;
  - `docs/playbooks/docs-maintenance.md` first-RC sidecar wording;
  - `README.md`, `NOTICE`, and `plans/README.md` when public/current routing wording changes.

### 4. Artifact, Provenance, And Live Proof

- Commit and push the upstream custom branch to `Simoyd/opencode` under `avalonia/...` before parent integration.
- Verify the exact custom fork commit is reachable from the configured submodule remote.
- Build the current-RID dev sidecar only after the parent gitlink records the new upstream commit.
- Record dev artifact proof:
  - sidecar `--version` = `1.16.2-avalonia.dev`;
  - parent gitlink;
  - upstream commit;
  - RID;
  - executable SHA-256;
  - stamp identity hash;
  - toolchain versions;
  - app-local or override path used for live tests.
- If resolver accepts `1.16.2-avalonia.20260608.1`, record release assets/provenance or stop blocked before claiming release-artifact availability.
- For managed WSL package identity changes, run exact source/manifest/package tests and record archive/manifest identity proof. Live Windows/Ubuntu WSL runtime proof remains manual/not run unless explicitly authorized.

### 5. Validation Strategy

Implementation validation must be run after final upstream commit, parent gitlink, resolver/tool constants, and artifact identity are aligned.

Minimum upstream validation:

```powershell
bun install --frozen-lockfile
bun run typecheck
bun run test:httpapi
```

Add focused upstream tests for touched auth/event/workspace/session/context/compaction/diagnostics files.

Minimum parent validation:

```powershell
dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false
dotnet build OpenCodeAvalonia.sln
dotnet test OpenCodeAvalonia.sln --filter 'Speed!=Slow'
```

Required slow/risk validation:

- `Risk=RuntimeSidecar` with `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=0`, explicit `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` pointing to the app-local/current-RID native artifact, isolated XDG/OpenCode roots, and sidecar ensure disabled for the test command.
- `Risk=RuntimePolling`, because SSE/event disconnect and polling fallback can be affected by sidecar event route changes.
- Exact parser/security/managed WSL package tests touched by the change.
- `Risk=TranscriptRendering`, `Risk=TranscriptScroll`, or `Risk=ControlRichSurface` only if transcript/control rendering/projection code changes materially.

Docs/check validation:

```powershell
git diff --check
rg '^(<<<<<<<|=======|>>>>>>>)' AGENTS.md README.md docs plans samples -g '*.md'
rg '1\.15\.10|6b9b5b22|20260524|v1\.15\.10' AGENTS.md README.md docs plans src tests tools scripts -g '*'
```

Failure triage rules:

- Source-only, fake-server-only, or dev-source-launch-only proof cannot satisfy supported runtime artifact claims.
- Missing custom artifact, official sidecar acceptance, arbitrary suffix acceptance, auth fail-open, workspace/session leakage, route inventory gaps, raw credential leakage, unfetchable gitlink, or release identity without provenance blocks the relevant claim.
- Intermittent failures are real until exact rerun and cause are recorded.
- Do not quarantine, skip, or retag tests to make the update pass unless test-governance scope is explicitly promoted.

## Acceptance Criteria

- Target commit selection is verified and recorded as official `v1.16.2` tag commit `76c631d...` or deliberately superseded with evidence.
- Upstream custom sidecar commit is based on the target tag, contains only required/adapted custom seams, removes proven redundant seams, and is pushed/fetchable from `Simoyd/opencode` under `avalonia/...`.
- Parent `upstream/opencode` gitlink records the fetchable custom fork commit.
- Resolver, sidecar ensure tooling, managed WSL package identity, dev-source guardrails, tests, and docs agree on `1.16.2-avalonia.*` and the new expected fork commit.
- Existing OpenCodeAvalonia runtime/control contracts continue to work or fail closed as documented.
- All current custom seams are ported, adapted, removed as redundant with proof, or retired/fail-closed with docs/tests.
- Current-RID custom sidecar artifact proof passes with dev-source launch disabled.
- Release artifact availability is not claimed unless release assets/provenance are published and recorded.
- Required upstream, parent, risk, live sidecar, and docs validations pass or are honestly recorded as blocked/failed.

## Known Blockers And Concerns For Implementation

| Item | Why It Matters | Default Handling |
| --- | --- | --- |
| Release metadata mismatch | Release `target_commitish` points at a commit whose package reports `1.16.0`; wrong ref would select the wrong source. | Use tag commit `76c631d...`; re-verify in write mode. |
| Missing fork ref/tag | `Simoyd/opencode` did not expose `v1.16.2` in the read-only quick probe. | Publish a task-scoped `avalonia/...` branch for the custom fork commit. |
| Custom release publication | Resolver release identity needs artifact/provenance before release availability can be claimed. | Block release claim or get explicit dev-only scope change. |
| Current-RID build prerequisites | Live route/event proof needs a runnable selected custom sidecar. | Stop blocked if Bun/.NET/toolchain/cache/provenance inputs fail. |
| External model generation inputs | Upstream generation may fetch `models.dev` unless supplied. | Pin/supply input or record the non-reproducible snapshot caveat. |
| Managed WSL live proof | Windows/Ubuntu WSL runtime proof is side-effecting/manual. | Do source/package tests by default; live WSL only with explicit authorization. |

## Upstream Features Awareness, Not Current Obligations

Treat these as future/deferred unless needed to preserve current behavior or explicitly promoted:

- Upstream workspace/control-plane UX and remote workspace behavior.
- Provider OAuth/account/config mutation/status UI.
- MCP/resource/tool browsers.
- PTY terminal/WebSocket UI and Desktop app shells.
- LSP/editor/browser/file-viewer surfaces.
- `v2` broad API wrapper adoption beyond routes needed for current runtime behavior.
- Package-managed sidecar download/update, official sidecar compatibility, or multi-RID release distribution.

## Implementation Handoff Checklist

- Parent task worktree:
- Parent task branch:
- Upstream branch/ref:
- Target official tag commit:
- Upstream custom commit:
- Parent gitlink commit:
- Parent handoff commit:
- New release identity:
- New dev identity:
- Current-RID artifact path:
- Artifact SHA-256:
- Managed WSL package proof:
- Release asset URLs/checksums/provenance:
- Validation commands/results:
- Live sidecar proof path/results:
- Docs updated:
- Manual blocker ledger status:
- Protected root/submodule alignment status if merged:

## Flat Done Ledger

- [x] Loaded `worktree-flow` and `max-confidence` skills.
- [x] Read repo `AGENTS.md` and routed the task as plan-only write work with read-only review lanes.
- [x] Created WSL task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-opencode-1-16-2-plan` on branch `ai/opencode-1-16-2-plan` from fetched `origin/dev`.
- [x] Verified the task worktree root, branch, and clean status before plan writes.
- [x] Read current sidecar policy/current-state docs, the prior `v1.15.10` update plan, test-selection guidance, release/compatibility references, and upstream submodule publication decision.
- [x] Verified by read-only remote/tag checks that official `anomalyco/opencode` and `sst/opencode` `v1.16.2` tags resolve to `76c631d198f9ff620e15468e45f3457d50481b57`.
- [x] Verified by raw package metadata that `76c631d...` reports package version `1.16.2` and release target commitish `9b09075...` reports package version `1.16.0`.
- [x] Verified the planning worktree's `upstream/opencode` submodule was not initialized; no submodule/source/artifact mutation was performed during planning.
- [x] Ran six read-only investigate/xhigh max-confidence review lanes and synthesized their material findings into this plan.
- [x] Created this dated max-confidence plan artifact.
- [x] Updated `plans/README.md` to route the current `v1.16.2` planning artifact while preserving the prior `v1.15.10` update plan as evidence.
- [x] Ran docs-only validation for this plan artifact and index update.

## Manual Blocker And Bypass Ledger

| Item | Type | Needed For | Current State | Bypass/Decision | Status |
| --- | --- | --- | --- | --- | --- |
| Separate implementation authorization | User/workflow decision | Any source, submodule, runtime, tooling, test, artifact, or product-doc implementation changes | User explicitly requested no implementation in this turn | Stop after plan artifact and local plan commit | Blocked for implementation |
| Upstream fork branch publish | External mutation | Fetchable parent gitlink when upstream custom commit changes | Not attempted in plan-only pass | Standing repo decision authorizes a safe task-scoped `avalonia/...` push during implementation; report exact failure if credentials/network/policy block it | Pending implementation |
| Custom release asset publication | External resource/release | Claiming `1.16.2-avalonia.20260608.1` release artifact availability | Not available/proven in planning | Block release claims or get explicit dev-only scope change | Blocker for release availability claim |
| Current-RID custom sidecar build prerequisites | Tooling/runtime resource | Live selected-artifact proof | Not attempted; no `1.16.2-avalonia.*` artifact exists in this plan | Required in implementation before runtime route/event support claims | Pending implementation |
| Managed WSL live proof | Manual/platform resource | Live Windows/Ubuntu WSL runtime claims | Not authorized/run | Run source/package tests by default; live WSL only with explicit authorization | Future/manual unless promoted |
| Real provider credentials/accounts | External account/resource | Real-provider quality claims | Not needed for fake-provider route/artifact proof | Use fake provider for route/runtime proof; do not claim model/provider quality | Future/out of scope |
| Manual UI smoke | Manual validation | DebugHost/Zellij visual or interactive claims | Not authorized/run | Operator-owned unless explicitly delegated | Future/out of scope |

## Validation For This Planning Pass

- Passed: `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short` in the protected root before worktree creation.
- Passed: task worktree creation from fetched `origin/dev`.
- Passed: `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short` in the task worktree before plan writes.
- Passed: read-only target evidence checks for the official `v1.16.2` tag and package version.
- Passed: `git diff --check` for the plan/index diff.
- Passed: conflict-marker scan across Markdown returned no files.
- Passed with intentional findings: targeted stale-version scan on the touched Markdown found only current-baseline, prior-plan, and planned future scan references.
- Not run: product build/tests; not applicable to plan-only docs changes before implementation.
- Not run: submodule init/fetch/source validation; intentionally deferred to implementation.
- Not run: sidecar artifact build/live proof; intentionally deferred to implementation.
