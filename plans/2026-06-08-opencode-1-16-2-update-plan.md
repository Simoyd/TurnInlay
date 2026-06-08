# 2026-06-08 OpenCode 1.16.2 Max-Confidence Update Plan

## Status

- Phase: Latest `origin/dev` merge committed. Parent `HEAD:upstream/opencode` records final upstream commit `d1b30fa52bb9225e936bd3fa65deb0662d76ba65`, and that commit is published/fetchable from `https://github.com/Simoyd/opencode.git` branch `avalonia/opencode-1-16-2`.
- Last updated: 2026-06-08.
- Current confidence: high for target/ref selection, upstream route/typecheck proof, upstream fetchability, current-RID `1.16.2-avalonia.dev` artifact proof from committed parent state, clean parent `Speed!=Slow` validation after the headless test-infrastructure fixes, and post-merge build/fast/runtime-risk validation after integrating `origin/dev` commit `96dea5aa828ab36ac630caee99100cbb7d5a4f6d`.
- Next action: keep release-asset/provenance claims blocked until separately published/proven; if integration is desired, use the repo closeout flow after explicit `push it` authorization.

## Goal

Update OpenCodeAvalonia's repo-selected custom OpenCode sidecar lineage from the prior `1.15.10-avalonia.*` fork to an OpenCode `v1.16.2`-based custom sidecar, while minimizing the seam against upstream changes.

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
| Pre-update selected sidecar identities | release `1.15.10-avalonia.20260524.1`; dev `1.15.10-avalonia.dev` |
| Pre-update parent gitlink / resolver expected fork commit | `6b9b5b22d3cca9c119188f7fb1ce02bff22f523b` |
| Pre-update official baseline | OpenCode `v1.15.10` tag commit `d74d166acf40e51146f8547216913a4e787a4bc1` |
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

- Parent task worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-opencode-1-16-2-plan`.
- Parent task branch: `ai/opencode-1-16-2-plan`.
- Upstream branch/ref: local and remote `avalonia/opencode-1-16-2` at final commit `d1b30fa52bb9225e936bd3fa65deb0662d76ba65`; publication to `https://github.com/Simoyd/opencode.git` succeeded after refreshing ignored Bun dependency symlinks and rerunning the Husky pre-push `bun turbo typecheck` hook without bypass.
- Target official tag commit: `76c631d198f9ff620e15468e45f3457d50481b57` (`v1.16.2`).
- Upstream custom commit: final published `d1b30fa52bb9225e936bd3fa65deb0662d76ba65` (`Harden Avalonia sidecar auth seams`) on top of the initial port commit; no new upstream source commit was needed for the publication triage lane.
- Parent gitlink commit: local parent handoff commit records `upstream/opencode` as `d1b30fa52bb9225e936bd3fa65deb0662d76ba65`; this commit is for validation stabilization and is not pushed or merged.
- Parent handoff commit: created in the handoff/stabilization lane after the publish attempt failed, recording the final gitlink and parent changes locally for post-commit validation; the parent branch remains local and unpushed.
- New release identity: `1.16.2-avalonia.20260608.1`.
- New dev identity: `1.16.2-avalonia.dev`.
- Current-RID artifact path: default parent build produced app-local DebugHost artifact `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode`, app-local Zellij SampleHost artifact `samples/OpenCodeAvalonia.ZellijSampleHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode`, cache artifact `artifacts/opencode-sidecars/dev/1.16.2-avalonia.dev/linux-x64/runtimes/linux-x64/native/opencode`, and stamp `artifacts/opencode-sidecars/dev/1.16.2-avalonia.dev/linux-x64/opencode-dev-sidecar.stamp.json` from committed parent state.
- Artifact SHA-256: `57564c43fddbc813e29ec28161c368e5a1d1312fbfc605fd8377de8802f780e0` for both DebugHost app-local and cache artifacts; `opencode --version` returned `1.16.2-avalonia.dev`, and stamp identity records `parentGitlink`/`upstreamCommit` `d1b30fa52bb9225e936bd3fa65deb0662d76ba65`, `upstreamPackageVersion` `1.16.2`, identity hash `EFCC9A8F17966051AF9F1585C5EA3BBC964B6994A2CD18B60B88B2595060B127`, and Bun `1.3.14`.
- Managed WSL package proof: source/package identity constants updated; live/package proof not run in this lane.
- Release asset URLs/checksums/provenance: not published/proven; do not claim release-artifact availability.
- Validation commands/results: post-commit final validation and Zellij headless triage lane results are recorded below. Upstream package validation, parent no-ensure build, default build/sidecar ensure, `Risk=RuntimeSidecar`, `Risk=RuntimePolling`, parent/submodule `git diff --check`, conflict-marker scan, stale identity scan, upstream fetchability proof, exact failed-test reruns, Zellij assembly rerun, and solution-level `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed after the narrow test-infrastructure fix.
- Live sidecar proof path/results: passed against DebugHost app-local `linux-x64` artifact with `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=0`, `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` pointing to `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native`, and isolated XDG/plugin roots under `/tmp/opencode/oca-opencode-1-16-2-postcommit-validation`.
- Docs updated: current-state, sidecar policy/version/readiness references, README, plan/index.
- Manual blocker ledger status: upstream publication/fetchability, current-RID artifact proof, and clean solution-level fast-suite validation are resolved; release provenance remains open. The parent handoff commit plus the follow-up publication-proof commit are local and not pushed or merged.
- Protected root/submodule alignment status if merged: not applicable; no merge/push/root sync in this lane.
- Post-`origin/dev` merge handoff commit: local parent commit `ab48487c84c2aecc674dc16cc9bbf5c8b93da5e4` (`Merge origin/dev into OpenCode 1.16.2 update`) records `origin/dev` commit `96dea5aa828ab36ac630caee99100cbb7d5a4f6d` integrated into this task branch after the conflict resolutions and validations below. This commit is local and not pushed or merged to `origin/dev`.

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
- [x] Implementation lane preflight passed in assigned worktree on branch `ai/opencode-1-16-2-plan` before edits.
- [x] Initialized `upstream/opencode` only inside the assigned task worktree and verified remote `origin` is `https://github.com/Simoyd/opencode.git`.
- [x] Fetched and verified official `v1.16.2` tag commit `76c631d198f9ff620e15468e45f3457d50481b57` and package version `1.16.2`.
- [x] Created local upstream branch `avalonia/opencode-1-16-2` from `v1.16.2`.
- [x] Ported required custom sidecar seams onto `v1.16.2`: turn/compaction/staged-context routes, raw `/debug/stream-diagnostics`, Basic-only auth hardening, public UI/PTTY/static/SSE auth behavior, workspace-routing isolation, global/instance event diagnostics, stream diagnostics producer chain, and matching HttpApi exercise/test coverage.
- [x] Adapted `/event` to upstream `EventV2`/`EventV2Bridge` instead of resurrecting the removed legacy `Bus` service; retained session/type filters and diagnostics.
- [x] Kept `/global/event` on upstream `GlobalBus`/EventV2 bridge behavior and retained diagnostics without duplicate old `bus/index.ts` producers.
- [x] Kept `/debug/stream-diagnostics` as a raw Basic-auth-protected route because adding it to `RootHttpApi` left unsatisfied Effect API group requirements in `v1.16.2` tests; the route is still covered by `test:httpapi` as an extra raw route.
- [x] Removed upstream `auth_token` acceptance from custom Basic auth and added parent redaction for any leaked `auth_token=` query text.
- [x] Created initial local upstream port commit on `avalonia/opencode-1-16-2`; no upstream push was attempted by user constraint.
- [x] Updated parent sidecar resolver/tool/script identities to release `1.16.2-avalonia.20260608.1`, dev `1.16.2-avalonia.dev`, expected fork commit `d1b30fa52bb9225e936bd3fa65deb0662d76ba65`, and dev-source package version `1.16.2`.
- [x] Updated parent environment scrubbing for new upstream `OPENCODE_CLIENT` and `OPENCODE_DISABLE_CHANNEL_DB` flags.
- [x] Updated parent tests/docs for selected sidecar identity and policy truth.
- [x] Post-review auth-fix lane preflight passed in assigned parent worktree and upstream submodule before edits.
- [x] Removed the PTY websocket ticket Basic-auth bypass so ticketed `/pty/{id}/connect` requests still pass through Basic auth before the application-layer ticket guard.
- [x] Removed V2 `/api/*` `auth_token` query credential acceptance from `@opencode-ai/server` authorization so V2 routes are Basic-only when server auth is required.
- [x] Added V2 `auth_token` query rejection coverage and reran the targeted upstream auth/listen tests plus upstream typecheck.
- [x] Committed the post-review auth hardening fixes locally in `upstream/opencode` as `d1b30fa52bb9225e936bd3fa65deb0662d76ba65` on `avalonia/opencode-1-16-2`.
- [x] Advanced the parent working-tree gitlink and parent resolver/tool/docs/plan references to `d1b30fa52bb9225e936bd3fa65deb0662d76ba65` without staging or committing the parent branch.
- [x] Handoff/stabilization lane reloaded `worktree-flow`, reread `AGENTS.md`, reread upstream publication policy, and verified the assigned parent task worktree/branch before mutation.
- [x] Verified upstream submodule branch `avalonia/opencode-1-16-2` was clean at `d1b30fa52bb9225e936bd3fa65deb0662d76ba65` with remote `origin` set to `https://github.com/Simoyd/opencode.git`.
- [x] Verified `git -C upstream/opencode ls-remote origin refs/heads/avalonia/opencode-1-16-2` returned no remote ref before the publish attempt.
- [x] Attempted the authorized non-force upstream publication command `git -C upstream/opencode push -u origin HEAD:refs/heads/avalonia/opencode-1-16-2`; it failed before updating the remote because the submodule Husky pre-push hook ran `bun turbo typecheck` and exited with code `2`.
- [x] Verified the upstream branch remained unfetchable after the failed publish attempt; `git -C upstream/opencode ls-remote origin refs/heads/avalonia/opencode-1-16-2` still returned no matching ref.
- [x] Created the local parent task-branch handoff commit for stabilization with the final `upstream/opencode` gitlink and parent changes; this does not satisfy the submodule fetchability gate.
- [x] Reproduced the upstream pre-push `bun turbo typecheck` failure and captured that the errors came from stale ignored Bun dependency symlinks resolving duplicate `drizzle-orm` and `effect` package instances, not from the custom sidecar/auth source diff.
- [x] Refreshed the upstream Bun install with `bun install --frozen-lockfile`, reran `bun turbo typecheck`, and confirmed the root typecheck passed without source changes.
- [x] Published upstream branch `avalonia/opencode-1-16-2` to `https://github.com/Simoyd/opencode.git` at `d1b30fa52bb9225e936bd3fa65deb0662d76ba65`; the Husky pre-push hook reran `bun turbo typecheck` and passed without bypass.
- [x] Proved upstream fetchability with `git ls-remote origin refs/heads/avalonia/opencode-1-16-2` returning `d1b30fa52bb9225e936bd3fa65deb0662d76ba65`.
- [x] Post-commit final validation lane reran upstream package validation, parent builds, parent fast/risk tests, docs/static/provenance checks, and recorded exact results without source fixes, commits, pushes, merges, or cleanup.
- [x] Proved current-RID `linux-x64` `1.16.2-avalonia.dev` sidecar artifact from committed parent state with matching stamp/gitlink/package identity and live `Risk=RuntimeSidecar` validation.
- [x] Recorded remaining validation blockers: solution-level Zellij headless hydration failures in the fast suite and unavailable release asset/provenance proof.
- [x] Zellij headless triage lane reproduced the hydration failures at Zellij assembly scope and confirmed the changed `v1.16.2` sidecar source was not the cause; the update commit only changed Zellij test sidecar identity strings.
- [x] Added a narrow headless test-infrastructure fix: serialize shared Avalonia.Headless sessions within a VSTest process, keep project-reference builds non-parallel, and give render-hydration waits a broad-run-safe timeout.
- [x] Reran exact failed Zellij tests, the Zellij fast assembly, and the solution-level `Speed!=Slow` fast suite successfully after the fix.
- [x] Fetched latest integration authority and merged `origin/dev` commit `96dea5aa828ab36ac630caee99100cbb7d5a4f6d` into task branch `ai/opencode-1-16-2-plan` inside the assigned worktree.
- [x] Resolved merge conflicts in `docs/playbooks/test-selection.md` and `tests/OpenCodeAvalonia.Testing/SharedHeadlessTestSession.cs` by preserving `origin/dev`'s explicit `-m:1` fast-suite policy and dispatch/drain wrapper while preserving this branch's `BuildInParallel=false` and AppDomain-wide Avalonia.Headless semaphore safeguards.
- [x] Ran post-merge hygiene checks, no-sidecar-ensure build, serialized fast suite, live current-RID `Risk=RuntimeSidecar` proof, and `Risk=RuntimePolling` successfully after the merge; the first sidecar-risk attempt failed only because the artifact root env var was relative and was rerun with the absolute path.

## Manual Blocker And Bypass Ledger

| Item | Type | Needed For | Current State | Bypass/Decision | Status |
| --- | --- | --- | --- | --- | --- |
| Separate implementation authorization | User/workflow decision | Any source, submodule, runtime, tooling, test, artifact, or product-doc implementation changes | User later requested `Implement` | Implementation lane proceeded in assigned worktree | Resolved for this lane |
| Upstream fork branch publish/fetchability | External mutation | Fetchable parent gitlink when upstream custom commit changes | Published and proven: `git ls-remote origin refs/heads/avalonia/opencode-1-16-2` returns `d1b30fa52bb9225e936bd3fa65deb0662d76ba65` from configured remote `https://github.com/Simoyd/opencode.git` | No bypass used; pre-push `bun turbo typecheck` passed after ignored Bun install state was refreshed | Resolved |
| Custom release asset publication | External resource/release | Claiming `1.16.2-avalonia.20260608.1` release artifact availability | Not available/proven in implementation lane | Block release claims or get explicit dev-only scope change | Blocker for release availability claim |
| Current-RID custom sidecar build prerequisites | Tooling/runtime resource | Live selected-artifact proof | Resolved in post-commit final validation: default build rebuilt/staged `1.16.2-avalonia.dev` for `linux-x64` with stamp `parentGitlink`/`upstreamCommit` `d1b30fa52bb9225e936bd3fa65deb0662d76ba65`, package version `1.16.2`, identity hash `EFCC9A8F17966051AF9F1585C5EA3BBC964B6994A2CD18B60B88B2595060B127`, executable SHA-256 `57564c43fddbc813e29ec28161c368e5a1d1312fbfc605fd8377de8802f780e0`, and `Risk=RuntimeSidecar` passed with dev-source launch disabled | No bypass used | Resolved |
| Solution-level fast-suite Zellij headless hydration failures | Test/infrastructure validation | Clean final parent `Speed!=Slow` validation | Resolved in Zellij headless triage: the failures reproduced at Zellij assembly scope, were unrelated to the `v1.16.2` sidecar update, and passed after the narrow headless test-infrastructure fix | No bypass used | Resolved |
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
- Passed during implementation: upstream `bun install --frozen-lockfile` in `upstream/opencode`.
- Passed during implementation: upstream `bun run typecheck` in `upstream/opencode/packages/opencode`.
- Passed during implementation with expected raw-route inventory note: upstream `bun run test:httpapi` in `upstream/opencode/packages/opencode` reported `pass=178 fail=0 skip=0 missing=0 extra=1` for coverage/auth/effect; the extra route is the intentionally raw custom `/debug/stream-diagnostics` route.
- Passed during implementation: upstream `git diff --check`.
- Passed during implementation: parent `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false`.
- Failed as expected for no-parent-commit lane: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Risk=RuntimeSidecar&Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false` passed 31 tests and failed `OpenCodeRuntimeSmokeTests.SidecarGitlinkMatchesResolverExpectedCommit` because `HEAD:upstream/opencode` still records the old gitlink until the later parent handoff commit is created.
- Passed during implementation: parent and upstream `git diff --check` after parent docs/code updates.
- Not run in implementation lane: parent fast tests, full `Risk=RuntimeSidecar`, `Risk=RuntimePolling`, current-RID sidecar build/proof, managed WSL live proof, release asset proof, parent final handoff commit.
- Passed during post-review auth-fix lane: `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short` in the assigned parent worktree and upstream submodule before edits.
- Passed during post-review auth-fix lane: upstream `bun test --timeout 30000 test/server/httpapi-authorization.test.ts test/server/httpapi-listen.test.ts` in `upstream/opencode/packages/opencode` reported `21 pass, 0 fail`.
- Passed during post-review auth-fix lane: upstream `bun run typecheck` in `upstream/opencode/packages/opencode`.
- Passed during post-review auth-fix lane: upstream and parent `git diff --check`.
- Passed during upstream finalization lane: committed the post-review auth hardening fixes in `upstream/opencode` as `d1b30fa52bb9225e936bd3fa65deb0662d76ba65`, advanced the parent working-tree gitlink to that commit, and updated parent resolver/tool/docs/plan references without staging or committing the parent branch.
- Passed during upstream finalization lane: upstream `bun test --timeout 30000 test/server/httpapi-authorization.test.ts test/server/httpapi-listen.test.ts` in `upstream/opencode/packages/opencode` reported `21 pass, 0 fail` after the local upstream commit.
- Passed during upstream finalization lane: upstream `bun run typecheck` in `upstream/opencode/packages/opencode` after the local upstream commit.
- Passed during upstream finalization lane: parent `git diff --check` and upstream `git diff --check`; upstream `git status --short` was clean.
- Passed with intentional historical findings during upstream finalization lane: tracked parent stale-SHA/old-identity scans found no remaining pre-auth-fix upstream commit references; remaining `6b9b5b22`, `1.15.10`, and `20260524` references are pre-update baseline rows in this plan, validation-scan examples, or historical prior-plan evidence.
- Not run during upstream finalization lane by user constraint/scope: parent commit/staging, remote push, current-RID sidecar build/proof, release asset proof, parent fast/risk validation reruns.

## Validation For 2026-06-08 Final Validation Lane

- Passed: preflight in parent task worktree reported root `/home/operator/source/repos/worktrees/OpenCodeAvalonia-opencode-1-16-2-plan`, branch `ai/opencode-1-16-2-plan`, and expected modified parent files plus `upstream/opencode`; upstream submodule started on branch `avalonia/opencode-1-16-2`.
- Passed: `bun install --frozen-lockfile` in `upstream/opencode` completed with `Checked 2322 installs across 2603 packages (no changes)`.
- Passed: `bun run typecheck` in `upstream/opencode/packages/opencode` completed with `tsgo --noEmit` and no errors.
- Passed with intentional raw-route inventory note: `bun run test:httpapi` in `upstream/opencode/packages/opencode` reported `summary pass=178 fail=0 skip=0 missing=0 extra=1` for coverage, auth, and effect modes; the extra scenario remains raw custom `GET /debug/stream-diagnostics`.
- Passed: `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false` completed in `00:00:15.12` with `0 Warning(s)` and `0 Error(s)`.
- Passed with invalid-artifact caveat: `dotnet build OpenCodeAvalonia.sln` completed in `00:00:22.98` with `0 Warning(s)` and `0 Error(s)`, built/smoke-tested `opencode-linux-x64` and `opencode-linux-x64-baseline` as `1.16.2-avalonia.dev`, wrote stamp `artifacts/opencode-sidecars/dev/1.16.2-avalonia.dev/linux-x64/opencode-dev-sidecar.stamp.json`, and refreshed DebugHost/Zellij app-local binaries. The stamp records old `parentGitlink`/`upstreamCommit` `6b9b5b22d3cca9c119188f7fb1ce02bff22f523b` and `upstreamPackageVersion` `1.15.10`, so this build does **not** prove the final `d1b30fa52bb9225e936bd3fa65deb0662d76ba65` current-RID artifact.
- Evidence: DebugHost app-local `opencode --version` returned `1.16.2-avalonia.dev`; DebugHost and cache executable SHA-256 both were `d1c9f489ac594fc248cec78bfd420fc89ec76edb6c264717b39d5685e43fc948`. Resolver live tests rejected the same artifact because its provenance stamp did not match the required final fork identity.
- Failed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed 1246 tests and failed 10 tests: 8 `SidecarEnsureManagedWslPackageTests` failed because sidecar packaging refused mismatched parent gitlink `6b9b5b22d3cca9c119188f7fb1ce02bff22f523b` vs expected `d1b30fa52bb9225e936bd3fa65deb0662d76ba65`; `OpenCodeRuntimeSmokeTests.SidecarGitlinkMatchesResolverExpectedCommit` failed for the same mismatch; `ZellijSampleHostTests.PaneHeaderTitleSurfaceStartsRealDragDropAndKeyboardSwapMenuUsesSameTabSwap` timed out waiting for render hydration.
- Failed: isolated `Risk=RuntimeSidecar` command with `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=0`, `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` pointing to the DebugHost app-local linux-x64 native directory, isolated XDG roots under `/tmp/opencode/oca-opencode-1-16-2-final-validation`, and `-p:OpenCodeAvaloniaEnsureDevSidecar=false` passed 32 tests and failed 12 runtime sidecar tests. Failures were the same gitlink/provenance blocker: `SidecarGitlinkMatchesResolverExpectedCommit` reads old `HEAD:upstream/opencode`, and live artifact tests reject the stale stamp.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling"` passed the 2 matching runtime polling tests.
- Passed: parent and upstream `git diff --check` returned no output.
- Passed with intentional false-positive note: conflict-marker scan over touched Markdown/source areas found no real merge markers; the broad `^(<<<<<<<|=======|>>>>>>>)` scan matched only the intentional Setext-heading underline `==============` in `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeMarkdownRendererTests.cs`.
- Passed with intentional historical/dependency findings: tracked stale-version/SHA scan found old `1.15.10`, `6b9b5b22`, `20260524`, and `v1.15.10` only in historical plans, the pre-update baseline rows/current validation-scan examples in this plan, `plans/README.md` routing to prior-plan evidence, and upstream dependency-version strings in `bun.lock` (`@types/serve-static@1.15.10` and `h3@^1.15.10`). The pre-auth finalization SHA was not found in tracked source/docs when explicitly searched.
- Blocked: remote fetchability proof. `git -C upstream/opencode ls-remote origin refs/heads/avalonia/opencode-1-16-2` against configured remote `https://github.com/Simoyd/opencode.git` returned no matching ref for `d1b30fa52bb9225e936bd3fa65deb0662d76ba65`; parent integration remains blocked until the upstream branch is published or otherwise made fetchable.
- Blocked/not run: release asset/provenance proof for `1.16.2-avalonia.20260608.1`; no release publication was authorized or proven.
- Restored after validation side effect: default parent build temporarily checked out `upstream/opencode` at old gitlink `6b9b5b22d3cca9c119188f7fb1ce02bff22f523b` and created generated `packages/opencode/config.json`; the submodule was restored to branch `avalonia/opencode-1-16-2` at `d1b30fa52bb9225e936bd3fa65deb0662d76ba65` and the generated validation output file was removed.

## Validation For 2026-06-08 Handoff/Stabilization Lane

- Passed: parent preflight reported root `/home/operator/source/repos/worktrees/OpenCodeAvalonia-opencode-1-16-2-plan`, branch `ai/opencode-1-16-2-plan`, expected modified parent files plus `upstream/opencode`, no unresolved conflicts, and recent parent history ending at `8ac267f Add OpenCode 1.16.2 update plan` before the handoff commit.
- Passed: submodule preflight reported root `/home/operator/source/repos/worktrees/OpenCodeAvalonia-opencode-1-16-2-plan/upstream/opencode`, branch `avalonia/opencode-1-16-2`, clean status, HEAD `d1b30fa52bb9225e936bd3fa65deb0662d76ba65`, and remote `origin` as `https://github.com/Simoyd/opencode.git`.
- Passed: parent and upstream `git diff --check` returned no output before staging.
- Passed with intentional test/redaction findings: changed-diff secret-looking scan matched only documentation/test strings for `auth_token`, `token("opencode", "secret")`, `Flag.OPENCODE_SERVER_PASSWORD = undefined`, and the parent redaction pattern; no credential file or literal private key was found in the changed diff.
- Failed/blocked: `git -C upstream/opencode push -u origin HEAD:refs/heads/avalonia/opencode-1-16-2` failed before publication because the submodule Husky pre-push hook ran `bun turbo typecheck`; `@opencode-ai/server#typecheck` exited `2` with TypeScript errors involving duplicated `drizzle-orm` types and related server/core test-session-runner errors. The hook was not bypassed.
- Blocked: upstream fetchability proof. `git -C upstream/opencode ls-remote origin refs/heads/avalonia/opencode-1-16-2` returned no matching ref both before and after the failed push, so upstream commit `d1b30fa52bb9225e936bd3fa65deb0662d76ba65` is not yet fetchable from `Simoyd/opencode` through that branch.
- Passed: local parent task-branch handoff commit created after staging only the intended parent files and the `upstream/opencode` gitlink; the parent branch was not pushed, merged, or cleaned up.
- Not run by lane scope: full parent fast suite, full `Risk=RuntimeSidecar`, `Risk=RuntimePolling`, current-RID sidecar rebuild/proof, release asset/provenance proof, and parent integration/cleanup.

## Validation For 2026-06-08 Upstream Publication Triage Lane

- Passed: parent preflight reported root `/home/operator/source/repos/worktrees/OpenCodeAvalonia-opencode-1-16-2-plan`, branch `ai/opencode-1-16-2-plan`, clean status, HEAD `452e918e86b765355ca42df5789d2efb33e9b84c`, and `upstream/opencode` at recorded gitlink `d1b30fa52bb9225e936bd3fa65deb0662d76ba65` before mutation.
- Passed: submodule preflight reported root `/home/operator/source/repos/worktrees/OpenCodeAvalonia-opencode-1-16-2-plan/upstream/opencode`, branch `avalonia/opencode-1-16-2`, clean status, HEAD `d1b30fa52bb9225e936bd3fa65deb0662d76ba65`, and remote `origin` as `https://github.com/Simoyd/opencode.git`.
- Failed/reproduced: `bun turbo typecheck` initially failed with duplicate ignored dependency symlink state: workspace packages resolved both `drizzle-orm@1.0.0-rc.2+40d8d480c5855e95` and `drizzle-orm@1.0.0-rc.2+e8813cb8064741af`, plus `effect@4.0.0-beta.66` and `effect@4.0.0-beta.74`, causing TypeScript errors in `@opencode-ai/core`, `@opencode-ai/cli`, and server V2 handlers such as `packages/server/src/handlers/v2/provider.ts`, `question.ts`, `session.ts`, and `skill.ts`. This was not caused by the custom auth/source diff; refreshed symlinks aligned all checked workspace packages to the locked `effect@4.0.0-beta.74` and one `drizzle-orm` instance.
- Passed: `bun install --frozen-lockfile` in `upstream/opencode` completed with `Checked 2322 installs across 2603 packages (no changes)` and refreshed ignored package symlink state.
- Passed: `bun turbo typecheck` in `upstream/opencode` completed with `22 successful, 22 total` before publishing.
- Passed/published: `git push -u origin HEAD:refs/heads/avalonia/opencode-1-16-2` ran the Husky pre-push `bun turbo typecheck` hook, reported `22 successful, 22 total`, and created remote branch `avalonia/opencode-1-16-2` at `d1b30fa52bb9225e936bd3fa65deb0662d76ba65` without bypass.
- Passed/fetchability proof: `git ls-remote origin refs/heads/avalonia/opencode-1-16-2` returned `d1b30fa52bb9225e936bd3fa65deb0662d76ba65`, `git rev-parse origin/avalonia/opencode-1-16-2` returned the same SHA, `git merge-base --is-ancestor HEAD origin/avalonia/opencode-1-16-2` succeeded, and `git branch -r --contains HEAD` listed `origin/avalonia/opencode-1-16-2`.
- Not applicable: upstream source commit, parent gitlink SHA, resolver expected SHA, and sidecar identity updates; no tracked upstream source changes were needed beyond the already-recorded `d1b30fa52bb9225e936bd3fa65deb0662d76ba65` commit.
- Not run: parent fast tests, full `Risk=RuntimeSidecar`, current-RID sidecar rebuild/proof, release asset/provenance proof, parent branch push/merge, and cleanup remain outside this publication triage lane.

## Validation For 2026-06-08 Post-Commit Final Validation Lane

- Passed: preflight in parent task worktree reported root `/home/operator/source/repos/worktrees/OpenCodeAvalonia-opencode-1-16-2-plan`, branch `ai/opencode-1-16-2-plan`, clean status, recent parent history `a5dca4d Record upstream OpenCode publish proof` -> `452e918 Update OpenCode sidecar to 1.16.2` -> `8ac267f Add OpenCode 1.16.2 update plan`, parent `HEAD:upstream/opencode` `d1b30fa52bb9225e936bd3fa65deb0662d76ba65`, and clean upstream submodule branch `avalonia/opencode-1-16-2`.
- Passed: `bun install --frozen-lockfile` in `upstream/opencode` completed with `Checked 2322 installs across 2603 packages (no changes)`.
- Passed: `bun run typecheck` in `upstream/opencode/packages/opencode` completed with `tsgo --noEmit` and no errors.
- Passed with intentional raw-route inventory note: `bun run test:httpapi` in `upstream/opencode/packages/opencode` reported `summary pass=178 fail=0 skip=0 missing=0 extra=1`; the extra scenario remains raw custom `GET /debug/stream-diagnostics`.
- Not rerun/reused: upstream root `bun turbo typecheck`; publication triage proof already recorded the Husky pre-push `bun turbo typecheck` hook passing with `22 successful, 22 total`, and this lane reran the package-level typecheck plus HttpApi suite against the same clean upstream commit.
- Passed: `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false` completed in `00:00:13.86` with `0 Warning(s)` and `0 Error(s)`.
- Passed: `dotnet build OpenCodeAvalonia.sln` completed in `00:00:19.38` with `0 Warning(s)` and `0 Error(s)`, built/smoke-tested `opencode-linux-x64` and `opencode-linux-x64-baseline` as `1.16.2-avalonia.dev`, wrote stamp `artifacts/opencode-sidecars/dev/1.16.2-avalonia.dev/linux-x64/opencode-dev-sidecar.stamp.json`, and refreshed DebugHost/Zellij app-local binaries.
- Passed artifact proof: stamp records `parentGitlink` and `upstreamCommit` `d1b30fa52bb9225e936bd3fa65deb0662d76ba65`, `upstreamPackageVersion` `1.16.2`, `runtimeIdentifier` `linux-x64`, `identityHash` `EFCC9A8F17966051AF9F1585C5EA3BBC964B6994A2CD18B60B88B2595060B127`, Bun `1.3.14`, and executable SHA-256 `57564C43FDDBC813E29EC28161C368E5A1D1312FBFC605FD8377DE8802F780E0`. DebugHost app-local `opencode --version` returned `1.16.2-avalonia.dev`; DebugHost app-local and cache executable SHA-256 both were `57564c43fddbc813e29ec28161c368e5a1d1312fbfc605fd8377de8802f780e0`.
- Failed then exact-rerun-qualified: first `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` run passed Runtime.Tests `549`, Controls.Tests `342`, DebugHost.Tests `72`, Core.Tests `16`, and LspBroker.Tests `13`, but failed 4 tests: `OpenCodeControlTests.ComposerHistorySkipsExecutedRuntimeSlashCommands` with an Avalonia headless cross-thread `InvalidOperationException`, plus Zellij `WorkspaceHeaderSelectionDoesNotShiftTabBounds`, `PaneHeaderTitleSurfaceStartsRealDragDropAndKeyboardSwapMenuUsesSameTabSwap`, and `FixedRecentSubagentPanelsSameSessionMetadataDoesNotRestartOrReorderSlot` with `WaitForRenderHydrationAsync` timeouts.
- Passed exact reruns: the four exact failed tests from the first fast-suite run each passed individually (`1` passed each).
- Failed on broad rerun: second `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` run passed Runtime.Tests `549`, Controls.Tests `343`, DebugHost.Tests `72`, Core.Tests `16`, and LspBroker.Tests `13`, but failed Zellij SampleHost Tests `4` with `WaitForRenderHydrationAsync` timeouts: `WorkspaceHeaderSelectionDoesNotShiftTabBounds`, `MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome`, `PaneHeaderTitleSurfaceStartsRealDragDropAndKeyboardSwapMenuUsesSameTabSwap`, and `FixedRecentSubagentPanelsSameSessionMetadataDoesNotRestartOrReorderSlot`. `MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome` passed on exact rerun.
- Passed: `Risk=RuntimeSidecar` with `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=0`, `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` pointing to DebugHost app-local `linux-x64` native sidecar directory, isolated XDG roots under `/tmp/opencode/oca-opencode-1-16-2-postcommit-validation`, isolated `OPENCODE_PLUGIN_META_FILE`, and `-p:OpenCodeAvaloniaEnsureDevSidecar=false` passed Runtime.Tests `44`.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling"` passed Runtime.Tests `2`.
- Passed: parent and upstream `git diff --check` returned no output.
- Passed with intentional false-positive note: conflict-marker scan over Markdown/source areas found no real merge markers; the broad `^(<<<<<<<|=======|>>>>>>>)` scan matched only the intentional Setext-heading underline `==============` in `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeMarkdownRendererTests.cs`.
- Passed with intentional historical/dependency findings: stale identity/SHA scan found old `1.15.10`, `6b9b5b22`, `20260524`, and `v1.15.10` only in historical/prior-plan evidence, pre-update baseline rows and earlier validation records in this active plan, `plans/README.md` routing to prior-plan evidence, and upstream dependency-version strings in `bun.lock` (`@types/serve-static@1.15.10` and `h3@^1.15.10`). The explicit pre-auth finalization SHA scan had no product/source/docs matches.
- Passed/fetchability proof: `git -C upstream/opencode ls-remote origin refs/heads/avalonia/opencode-1-16-2` against configured remote `https://github.com/Simoyd/opencode.git` returned `d1b30fa52bb9225e936bd3fa65deb0662d76ba65`.
- Blocked: release asset/provenance proof for `1.16.2-avalonia.20260608.1`; `gh release view 1.16.2-avalonia.20260608.1 --repo Simoyd/opencode --json tagName,targetCommitish,assets,url` returned `release not found`, and no release publication was authorized or performed.
- Restored after validation side effect: default parent build created generated `upstream/opencode/packages/opencode/config.json`; the generated validation output file was removed, and parent/submodule status returned clean with submodule at `d1b30fa52bb9225e936bd3fa65deb0662d76ba65`.

## Validation For 2026-06-08 Zellij Headless Hydration Triage Lane

- Passed preflight: parent worktree root `/home/operator/source/repos/worktrees/OpenCodeAvalonia-opencode-1-16-2-plan`, branch `ai/opencode-1-16-2-plan`, and current modified plan file were inspected before edits.
- Failed/reproduced at solution exact-filter scope: `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~ComposerHistorySkipsExecutedRuntimeSlashCommands|FullyQualifiedName~WorkspaceHeaderSelectionDoesNotShiftTabBounds|FullyQualifiedName~MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome|FullyQualifiedName~PaneHeaderTitleSurfaceStartsRealDragDropAndKeyboardSwapMenuUsesSameTabSwap|FullyQualifiedName~FixedRecentSubagentPanelsSameSessionMetadataDoesNotRestartOrReorderSlot"` hit a project-output file lock while solution-level test execution was overlapping builds; the matching Controls exact test still passed before the command failed.
- Passed exact failed-test reruns before source edits: Zellij exact filter for `WorkspaceHeaderSelectionDoesNotShiftTabBounds`, `MainWindowUsesCompactWorkspaceBarWithoutLegacyHeaderChrome`, `PaneHeaderTitleSurfaceStartsRealDragDropAndKeyboardSwapMenuUsesSameTabSwap`, and `FixedRecentSubagentPanelsSameSessionMetadataDoesNotRestartOrReorderSlot` passed `4` tests; Controls exact `ComposerHistorySkipsExecutedRuntimeSlashCommands` passed `1` test.
- Failed/reproduced at containing Zellij assembly scope before the fix: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "Speed!=Slow"` passed `261` tests and failed `2` tests: `WorkspaceHeaderSelectionDoesNotShiftTabBounds` timed out in `WaitForRenderHydrationAsync` at line `4333`, and `PaneHeaderTitleSurfaceStartsRealDragDropAndKeyboardSwapMenuUsesSameTabSwap` timed out in `WaitForRenderHydrationAsync` at line `5857`.
- Triage conclusion: the failures are not plausibly caused by the OpenCode `v1.16.2` sidecar update. Commit `452e918e86b765355ca42df5789d2efb33e9b84c` changed only two Zellij test sidecar identity strings in `ZellijSampleHostTests.cs`; the failing tests use stubbed headless sample-host UI paths rather than the live sidecar. The reproducible causes were headless/sample test infrastructure: solution-level test assemblies can overlap in one VSTest process, Avalonia.Headless has process-global dispatcher/platform state, project-reference builds were still able to overlap shared outputs, and the render-hydration helper used a `5s` per-render wait that was too tight for broad assembly/solution runs under load.
- Fixed narrowly: `SharedHeadlessTestSession` now stores an AppDomain-wide `SemaphoreSlim` lease so linked headless fixtures serialize inside a VSTest process; `Directory.Build.props` sets `BuildInParallel=false` to prevent shared project-output races in command-line test/build routes; `WaitForRenderHydrationAsync` now uses a `30s` hydration budget while keeping the generic `WaitUntilAsync` default at `5s`.
- Passed after fix: exact Zellij rerun for the four Zellij failures passed `4` tests.
- Passed after fix: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "Speed!=Slow"` passed Zellij SampleHost Tests `263`.
- Passed after fix: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed LspBroker.Tests `13`, Core.Tests `16`, ZellijSampleHost.Tests `263`, Controls.Tests `343`, DebugHost.Tests `72`, and Runtime.Tests `549`.
- Passed after fix: `git diff --check` returned no output; conflict-marker scan found no real merge markers, with the known false-positive Setext heading underline in `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeMarkdownRendererTests.cs`.
- Not applicable: upstream source changes, live sidecar rebuild, `Risk=RuntimeSidecar`, and `Risk=RuntimePolling`; this lane changed only parent test infrastructure/docs/plan and did not alter runtime sidecar behavior.
- Blocked/not run: release asset/provenance proof remains blocked exactly as in the post-commit validation lane; no release publication, push, merge, cleanup, GUI launch, or interactive smoke was performed.

## Validation For 2026-06-08 Merge From `origin/dev` Lane

- Passed: preflight in assigned task worktree reported root `/home/operator/source/repos/worktrees/OpenCodeAvalonia-opencode-1-16-2-plan`, branch `ai/opencode-1-16-2-plan`, and clean parent/submodule status before fetching and merging.
- Passed/fetched: `git fetch origin` updated `origin/dev` to `96dea5aa828ab36ac630caee99100cbb7d5a4f6d`.
- Required conflict resolution: `git merge --no-edit origin/dev` auto-merged the branch but conflicted in `docs/playbooks/test-selection.md` and `tests/OpenCodeAvalonia.Testing/SharedHeadlessTestSession.cs`.
- Passed review gate: two read-only conflict-intent review lanes inspected `HEAD` `d3e6d3bffbe6c1d58b55bd056a0bb9f3a6ee97dd`, `MERGE_HEAD`/`origin/dev` `96dea5aa828ab36ac630caee99100cbb7d5a4f6d`, and common base `3c780c1a1bb9ee5d7be36a2e61ca0e88659459f2`; both recommended preserving remote `-m:1`/dispatch-drain fixes plus task-side `BuildInParallel=false`/AppDomain semaphore fixes.
- Resolved: `docs/playbooks/test-selection.md` now documents explicit `-m:1` as the reliable solution-level fast-suite serialization and `BuildInParallel=false` as an additional repo-local project-reference guard.
- Resolved: `SharedHeadlessTestSession` now combines the remote `PerTest` dispatch/drain wrapper with the task-side AppDomain-wide headless session semaphore lease and release-on-constructor-failure/dispose behavior.
- Passed: no unresolved files remained after staging conflict resolutions.
- Passed: post-resolution `git diff --check`, `git diff --cached --check`, and changed-file conflict-marker scans returned no output.
- Passed: `dotnet build OpenCodeAvalonia.sln -p:OpenCodeAvaloniaEnsureDevSidecar=false` completed in `00:00:30.36` with `0 Warning(s)` and `0 Error(s)`.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed Core.Tests `16`, Runtime.Tests `552`, Controls.Tests `343`, DebugHost.Tests `74`, ZellijSampleHost.Tests `265`, and LspBroker.Tests `13`.
- Failed due command/env error, then rerun-qualified: first `Risk=RuntimeSidecar` attempt used relative `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT=samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native`; runtime tests resolved it under their bin directory and failed `11` artifact-root checks while passing `34` tests.
- Passed: rerun `Risk=RuntimeSidecar` with absolute `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT=/home/operator/source/repos/worktrees/OpenCodeAvalonia-opencode-1-16-2-plan/samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native`, `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=0`, isolated XDG/plugin roots under `/tmp/opencode/oca-opencode-1-16-2-merge-validation`, `-m:1`, and `-p:OpenCodeAvaloniaEnsureDevSidecar=false` passed Runtime.Tests `45`.
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimePolling" -m:1` passed Runtime.Tests `2`.
- Passed: local merge handoff commit `ab48487c84c2aecc674dc16cc9bbf5c8b93da5e4` was created on `ai/opencode-1-16-2-plan` after the successful post-merge validation commands.
- Blocked/not run: release asset/provenance proof for `1.16.2-avalonia.20260608.1` remains blocked exactly as before this merge lane; no release publication, parent push, integration push, cleanup, GUI launch, or interactive smoke was performed.
