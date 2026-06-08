# OpenCode Interactive Launchers Implementation Plan

## Status

- Phase: post-fix validation/triage recorded; focused launcher/runtime validation and serial build passed; aggregate fast-suite remains not clean because of unrelated Zellij headless render hydration timeouts; live RuntimeSidecar risk and manual interactive smoke remain blocked/not run
- Last updated: 2026-06-07
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-opencode-launchers-implementation`
- Branch: `ai/opencode-launchers-implementation`

## Scope

- Add conservative manual/operator launchers for repo-selected custom OpenCode provider setup in source-dev and portable-package profiles.
- Keep launchers out of `OpenCodeControl`, host provider UI, and public reusable control APIs.
- Reuse existing runtime sidecar validation/provisioning for packaged WSL interactive execution through a narrow non-product helper.
- Update only implementation-worktree files, docs, and source/static regression tests.

## Done Ledger

- [x] Read repo instructions, loaded `worktree-flow`, verified assigned implementation worktree/branch/status.
- [x] Read max-confidence plan and relevant launcher, package, settings, runtime sidecar, managed WSL, docs, and test files.
- [x] Add source-dev Windows and WSL OpenCode launchers.
- [x] Add portable-package Windows and WSL OpenCode launchers to package output.
- [x] Add narrow helper/provision route for package/script use without duplicating manifest/archive extraction in scripts.
- [x] Add regression/static tests for launcher safety, package marker/profile behavior, no ambient `opencode`, no server runner TUI, and leak exclusions.
- [x] Update durable docs.
- [x] Run safe targeted validation and record result.
- [x] Apply fix-required review findings for Windows process home isolation, all-`OPENCODE_*` scrubbing, and WSL child-root native/non-DrvFs verification.
- [x] Run focused regression/static validation for the launcher security fixes and record result.
- [x] Apply re-review fixes so current-RID helper version probes and managed WSL provision/resolve `--version` probes run only after isolated profile/state environment setup.
- [x] Add focused regression tests for current-RID version-probe env scrubbing, PowerShell helper ordering, and managed WSL provision/resolve version wrapper ordering.
- [x] Record latest validation lane evidence, unrelated-flake triage verdict, residual scoped risk, and manual blockers without changing product code/scripts/tests/general docs/package files.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Provider credential setup | Proving the OpenCode TUI/CLI writes usable provider auth/config | Operator credentials and interactive OpenCode flow | Agents must not handle provider secrets and user forbade interactive OpenCode launch | Static/script tests plus manual smoke checklist/docs | User requested implementation but no manual smoke | Pending manual validation | Do not launch; report manual validation not run. |
| GUI/TUI/app launch | Proving launchers open interactive consoles | Operator-authorized Windows PowerShell/WSL run | User explicitly forbade GUI/TUI/app/interactive OpenCode launches | Non-interactive build/tests only | Not authorized | Pending manual validation | Keep validation non-interactive. |
| Same-profile concurrent SampleHost/provider setup | Avoiding concurrent config/auth/DB mutation | Operator closes SampleHost or a future lock is added | No real lock is in this implementation scope | Document close SampleHost before setup | Plan default accepted | Documented default | Ensure docs/readme warn clearly. |
| Packaged WSL provision | Safe package WSL interactive executable resolution | Runtime-equivalent manifest/archive validation/provisioning route | Scripts must not duplicate tar/hash logic | Added narrow non-product helper calling runtime resolver/provisioner | User requested helper if needed | Implemented; live WSL launch not run | Manual/package smoke later. |
| Validation submodule/build side effect | User asked not to initialize/update `upstream/opencode` | Avoiding submodule mutation during validation | A full `dotnet build OpenCodeAvalonia.sln -m:1` ran SampleHost Debug ensure targets and used the initialized upstream checkout/sidecar build path | Tracked parent/submodule state remains clean; record as validation caveat | Not preauthorized as an interactive launch; no GUI/TUI run | Caveat recorded | Handoff/review lane should decide whether additional validation should use sidecar-disabled build properties. |
| Live RuntimeSidecar risk suite | Proving live current-RID custom sidecar behavior | `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` pointing at a built repo-selected current-RID sidecar | User forbade submodule/update/interactive routes and this lane should not build/provision live sidecar artifacts | Focused static/fake-sidecar env/order tests only | Not supplied | Blocked for live sidecar tests | Operator/handoff lane can rerun risk tests with the required artifact env. |
| No-clean aggregate fast-suite validation | Clean repo-wide fast test pass after launcher changes | Stable aggregate headless Zellij render hydration run or accepted unrelated-flake triage | Aggregate `Speed!=Slow` runs failed in Zellij headless tests that reran cleanly by exact/subset scope; this ledger lane must not change UI/test code | Triage recorded as unrelated flake with focused/subset reruns passing | Review lanes accepted with residual scoped risk | Caveat recorded | Coordinator should decide whether to accept unrelated-flake evidence or rerun later in a stable environment. |
| No-root current-RID resolver/runtime policy risk | Full confidence in optional-root current-RID runtime behavior outside launcher entry points | Product decision/validation for no-root runtime resolver behavior | Reviews scoped launcher fixes only; policy risk is outside this launcher implementation scope | Record residual risk; do not broaden launcher scope | Reviews accepted after two fix lanes with this residual risk | Out of launcher scope | Track under a separate runtime policy task if desired. |

## Validation Notes

### Passed

- Worktree/branch/status preflight passed for `/home/operator/source/repos/worktrees/OpenCodeAvalonia-opencode-launchers-implementation` on `ai/opencode-launchers-implementation`.
- `git diff --check` passed.
- Scoped conflict-marker scans passed. A broader scan produced false positives in ignored/submodule dependency documentation and is not treated as product/source conflict evidence.
- `bash -n scripts/package-zellij-samplehost-portable.sh` passed.
- Focused runtime/package/launcher/resolver validation passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsureManagedWslPackageTests|FullyQualifiedName~OpenCodeManagedWslSidecarProvisionerTests|FullyQualifiedName~OpenCodeRuntimeSidecarResolverIsolationTests"` reported 69 passed, 0 failed.
- Serial build passed: `dotnet build OpenCodeAvalonia.sln -m:1`. Caveat: the serial build ran Debug SampleHost sidecar ensure/build targets and used the initialized `upstream/opencode` checkout; tracked status remained clean afterward.
- Aggregate fast-suite flake triage subset evidence passed: exact pane-header rerun passed, exact runtime autosave rerun passed, and the latest six failed Zellij tests passed as a subset.

### Failed

- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` failed in aggregate runs. Triage verdict: unrelated flake, because failures were Zellij headless `WaitForRenderHydrationAsync` timeouts, exact/subset reruns passed, and there were no source diffs in Zellij UI/test files. This means there is no clean aggregate fast-suite pass for the coordinator to claim.

### Blocked

- PowerShell parser checks for `scripts/open-opencode-dev.ps1`, `scripts/open-opencode-package.ps1`, and `scripts/package-zellij-samplehost-portable.ps1` are blocked in this environment because neither `pwsh` nor `powershell` is available.
- Broad `Risk=RuntimeSidecar` live validation is blocked/not run because `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` is unset. Earlier attempted `Risk=RuntimeSidecar` validation failed on the missing artifact environment, with live sidecar tests requiring that variable rather than indicating a launcher source failure.

### Not Run

- Manual provider auth/config smoke is not run; it requires operator credentials and must not be handled by agents.
- Interactive launcher smoke is not run; the user forbade GUI/TUI/app/interactive OpenCode launches for this lane.

### Review/Triage Disposition

- Review lanes accepted after the two fix lanes.
- Residual scoped risk remains: no-root current-RID resolver/runtime path is an optional-root policy risk outside launcher scope, not a blocker this plan can close without broadening scope.
