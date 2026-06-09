# Sidecar Tool Environment Isolation Plan

## Status

- Phase: max-confidence reviewed; ready for implementation planning, with no product/code implementation in this slice
- Last updated: 2026-06-09
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-sidecar-tool-env-plan`
- Branch: `ai/sidecar-tool-env-plan`
- Current confidence: high for direction; implementation still requires authorized upstream/custom-sidecar source work and live artifact proof.
- Next action: start a separate implementation-planning or implementation slice that initializes/inspects `upstream/opencode`, designs the isolated-root seam, updates parent runtime launch paths, then validates with source tests plus selected-artifact Windows/WSL proof.

## Goal

Fix the design gap where OpenCodeAvalonia sidecar state isolation can leak into non-OpenCode tools executed by the sidecar.

The intended boundary is:

- OpenCode sidecar/runtime-owned configuration, database, plugin metadata, cache, and state may be isolated under OpenCodeAvalonia-owned roots.
- The OpenCode sidecar process itself should run in the correct platform-native user environment so shell commands and tools inherit the expected user context by default.
- User tools executed by OpenCode, including `gh`, must use the normal user environment for the target platform unless the host explicitly overrides that tool environment.
- No manual `GH_CONFIG_DIR` or tool-specific operator workaround is accepted as the product fix.

## Locked Problem Statement

Observed Windows symptom: GitHub CLI creates or reads state under an OpenCodeAvalonia sidecar state root such as `%LOCALAPPDATA%/OpenCodeAvalonia/<label>/sidecar-state/state/gh`, and sidecar-executed `gh auth status` can report unauthenticated even when a normal Windows `cmd.exe` for the same user is authenticated.

That means the sidecar launch environment is currently too broad for the desired boundary: generic process-wide variables such as XDG roots can be inherited by downstream tools, so sidecar state isolation affects more than OpenCode-owned state. The target model is not "launch OpenCode in an isolated fake environment and then repair tools later." The target model is "launch OpenCode in the normal user environment, and make OpenCode itself explicitly route only its own internal files to OpenCodeAvalonia-owned roots."

This is a product/runtime design gap, not a GitHub CLI setup problem.

## Platform Boundary To Preserve

### Windows sidecar path

- Sidecar-owned OpenCode state may remain under the Windows OpenCodeAvalonia environment root.
- The Windows OpenCode sidecar process should start with the normal Windows user environment rather than a sidecar-scoped `%USERPROFILE%`, `%APPDATA%`, `%LOCALAPPDATA%`, XDG root, or tool config root.
- Tools launched by the sidecar must see the normal Windows user tool environment: normal `%USERPROFILE%`, `%APPDATA%`, `%LOCALAPPDATA%`, PATH/credential stores, and default per-user tool config locations.
- A Windows-authenticated `gh` in a normal user terminal should be the same auth context seen by sidecar-executed `gh`, without asking the operator to set `GH_CONFIG_DIR` manually.

### Managed WSL sidecar path

- Sidecar-owned OpenCode state may remain under OpenCodeAvalonia-managed WSL sidecar roots.
- The WSL OpenCode sidecar process should start with the target distro user's normal environment rather than an isolated sidecar `HOME`/XDG/tool config environment.
- Tools launched by the WSL sidecar must use the user's normal WSL environment, not an isolated sidecar `HOME`/XDG/tool config space.
- A `gh` authenticated in the target WSL distro's normal user shell should be the same auth context seen by sidecar-executed `gh`, without copying credentials between Windows and WSL and without tool-specific env overrides.

## Likely Fix Direction

The correct fix is probably not a `gh` special case.

Preferred direction, locked by user decision on 2026-06-09:

1. Launch the OpenCode sidecar process in the correct platform-native user environment.
2. Stop using generic process environment remapping such as `HOME`/XDG roots as the main way to isolate OpenCodeAvalonia sidecar state.
3. Make OpenCode itself explicitly route its own internal config, lock files, databases, plugin metadata, cache, and state to OpenCodeAvalonia-owned paths through a narrow OpenCode-specific isolated-root setting rather than generic process environment variables.
4. Ensure shell/tool subprocesses inherit the normal user environment by default, not the OpenCode internal-state roots.
5. Treat `gh` as a regression probe, not as the only affected tool.

Important implication: this is likely more than an Avalonia launcher cleanup. If upstream OpenCode currently decides its own internal paths by reading generic `HOME`/XDG process variables, the repo-selected custom OpenCode sidecar needs a narrow internal-state configuration seam so OpenCode-owned files can move without changing the whole process environment seen by tools.

### Locked isolated-root shape

The preferred OpenCode-side seam is a two-mode model:

1. **Normal mode:** when no OpenCode-specific isolated root is set, OpenCode uses the normal user environment and its normal platform-specific directories.
2. **Isolated-root mode:** when one OpenCode-specific isolated-root variable or equivalent setting is set, OpenCode treats that value as the OpenCode-owned root and derives every OpenCode-owned config/data/cache/state/plugin/lock path from it.

The isolated-root mode should be all-or-none. Do not add host/user-facing partial overrides for individual OpenCode folders unless source investigation proves an existing product requirement. OpenCodeAvalonia's use case is not a split profile with config in one arbitrary location, cache in another, and state in a third; it is either normal user profile behavior or one isolated OpenCode-owned root.

The isolated root is already the OpenCode namespace. Therefore its derived layout should avoid redundant app-name nesting unless a concrete collision or sharing reason exists. Preferred concise shape:

```text
<isolated-root>/config/...
<isolated-root>/data/...
<isolated-root>/cache/...
<isolated-root>/state/...
<isolated-root>/plugins/...
<isolated-root>/locks/...
```

Avoid this shape unless investigation finds a true reason for the extra layer:

```text
<isolated-root>/config/opencode/...
<isolated-root>/data/opencode/...
<isolated-root>/state/opencode/...
```

If OpenCode already has legacy specific variables such as config/database/plugin-file overrides, the next implementation plan must define precedence or conflict behavior. OpenCodeAvalonia should prefer setting only the single isolated-root seam once it exists.

## Max-Confidence Review Synthesis

Review wave run on 2026-06-09 using five read-only `investigate` lanes:

| Lane | Task/session | Scope |
| --- | --- | --- |
| Runtime architecture/contracts | `session-id-0405` | Runtime architecture, contracts, product-boundary fit, launch paths, lease identity. |
| Custom OpenCode seam | `session-id-0403` | OpenCode path-resolution feasibility, isolated-root precedence, upstream/submodule handoff. |
| Windows/WSL environment | `session-id-0404` | Platform process environment behavior, managed WSL runner, tool subprocess inheritance. |
| Security/data safety | `session-id-0402` | OPENCODE env allowlist, generated auth, diagnostics/logging, conflict handling. |
| Validation/proof quality | `session-id-0401` | Acceptance measurability, source tests, live selected-artifact proof, manual `gh` gates. |

Synthesized findings:

- Launcher-only cleanup is dangerous and likely insufficient. Current parent runtime launch paths set generic XDG/HOME-style state roots, while reviewed upstream evidence indicates OpenCode internal path resolution depends on generic process environment and shell tools inherit `process.env`. The implementation must include a custom OpenCode sidecar path-resolution seam or OpenCode-owned files will either contaminate tools or fall back into the normal user profile.
- The single isolated-root setting remains the preferred seam. When present, it should be authoritative for OpenCode-owned files; normal user `HOME`, `%USERPROFILE%`, `%APPDATA%`, `%LOCALAPPDATA%`, and XDG values should remain normal tool-environment inputs, not OpenCode internal path roots.
- Legacy OpenCode per-path/content overrides are not a host-facing compatibility goal for this fix. Conservative default: fail closed or scrub unsupported inherited `OPENCODE_*` control variables when they conflict with the single isolated-root mode; do not silently let legacy `OPENCODE_CONFIG_DIR`, `OPENCODE_DB`, `OPENCODE_PLUGIN_META_FILE`, `OPENCODE_CONFIG`, `OPENCODE_CONFIG_CONTENT`, `OPENCODE_AUTH_CONTENT`, or similar inherited values win.
- The upstream seam must cover all OpenCode-owned internal file classes: config lookup, database, plugin metadata, plugin/cache/state data, lock files, and any home-config lookup that would otherwise use the normal user home. Workspace/project `.opencode` discovery can remain workspace-relative.
- If the isolated-root seam is passed as an environment variable, the implementation must prove shell/tool subprocesses do not receive sidecar state roots by default, or explicitly document and retain the current child-process environment visibility caveat. Prefer filtering sidecar-only variables from tool children when feasible.
- Update all sidecar launch/probe paths, not only the current-RID `serve` launch: current-RID binary launch, dev-source launch, current-RID `--version` validation, managed WSL launch, managed WSL version/provenance/provisioning probes, and shared sidecar lease identity/fingerprints.
- Manual/package OpenCode launcher scripts are adjacent risk. Default implementation stance: include them in source investigation and update them to the same isolated-root seam when they execute repo-selected custom OpenCode with isolated state; if not updated, record an explicit known limitation rather than silently leaving the same tool-environment bug there.
- Diagnostics and validation must avoid printing secrets, env dumps, credential files, `gh` account details, private URLs, or full absolute paths unless redacted. Probes should report allowlisted variable classifications and path-location booleans.

## Human Decisions

None for the current plan. The conservative defaults above are safe enough to carry into the next implementation-planning slice.

## Non-Goals

- Do not require users to manually set `GH_CONFIG_DIR`, `XDG_*`, `HOME`, or other tool-specific variables.
- Do not copy credentials between Windows and WSL.
- Do not make GitHub CLI authentication an OpenCodeAvalonia-managed credential store.
- Do not remove OpenCode-owned sidecar state isolation.
- Do not widen support to arbitrary/official sidecars; this remains within the repo-selected custom sidecar path.

## Acceptance Criteria

- Windows: sidecar-executed probes show `gh` using the normal Windows user's GitHub CLI auth/config/state, with no new `gh` state under the OpenCodeAvalonia sidecar state/config/cache roots.
- Managed WSL: sidecar-executed probes show `gh` using the target WSL user's normal GitHub CLI auth/config/state, with no new `gh` state under the OpenCodeAvalonia sidecar state/config/cache roots.
- Sidecar launch probes show OpenCode starts with the platform-native user environment for ordinary shell/tool variables while OpenCode-owned files still resolve to OpenCodeAvalonia-owned roots.
- Launch/probe assertions explicitly check that generic user/tool variables are not rewritten to sidecar roots: Windows `%USERPROFILE%`, `%APPDATA%`, `%LOCALAPPDATA%`, `PATH`; WSL `HOME`, `XDG_CONFIG_HOME`, `XDG_DATA_HOME`, `XDG_CACHE_HOME`, `XDG_STATE_HOME`, and `PATH`.
- OpenCodeAvalonia sets only the approved OpenCode/runtime variables needed for the built-in sidecar path: generated sidecar auth, workspace-routing/diagnostic controls, and the single OpenCode isolated-root seam.
- Tool-environment handling is generic: validation includes at least one non-`gh` XDG/HOME-sensitive probe or fixture so the fix is not a GitHub-only exception.
- Tool-subprocess proof checks that sidecar state roots and sidecar-only OpenCode controls are not exposed to user tools by default where the custom sidecar can filter them; any unavoidable inherited visibility is explicitly documented as a retained caveat.
- OpenCode-owned state remains isolated under the intended OpenCodeAvalonia roots.
- OpenCodeAvalonia uses a single OpenCode-specific isolated-root seam for isolated OpenCode-owned files rather than generic `HOME`/XDG/%APPDATA%-style process remapping or many host-facing per-folder overrides.
- Isolated-root layout is concise and avoids redundant `opencode` nesting inside derived child folders unless a concrete collision/sharing reason is documented.
- Legacy OpenCode per-path/content overrides either fail closed or are scrubbed when they conflict with isolated-root mode; they do not silently override the single-root model.
- Existing sidecar startup/security guarantees remain intact: selected custom sidecar only, loopback-only endpoint handling, generated auth, and fail-closed unsafe launch behavior.
- Current docs record the distinction between OpenCode-owned sidecar state and user tool environment.

## Investigation Questions For Next Slice

- Which generic variables does the repo-selected custom OpenCode sidecar actually require for its own config/state isolation on Windows and WSL?
- Does the OpenCode code path that executes shell/tool commands already have an environment-construction seam?
- Can Avalonia launch OpenCode in the normal Windows/WSL user environment while passing only narrow OpenCode-specific internal-state roots?
- Does custom OpenCode need new internal path-resolution seams so it no longer depends on generic XDG/HOME remapping for its own files?
- Can custom OpenCode support a single isolated-root setting that derives all OpenCode-owned internal paths without adding unnecessary `opencode` subfolders under every derived directory?
- Which existing OpenCode-specific per-path overrides, if any, must be deprecated, ignored, or precedence-ordered when the single isolated-root setting is present?
- For managed WSL, can the runner preserve the target distro user's normal `HOME`, XDG defaults, PATH, and shell environment while still giving OpenCode explicit OpenCodeAvalonia-owned internal state paths?
- What source/runtime tests can prove the boundary without reading or printing real credentials?
- Which parent launch/probe paths still apply old state-root env remapping: `OpenCodeServerProcess`, `OpenCodeRuntimeSidecarResolver`, `OpenCodeManagedWslRunnerSupervisor`, shared sidecar lease fingerprinting, dev-source launch, and managed WSL provisioning/version probes?
- Which adjacent manual/package launcher scripts run repo-selected custom OpenCode with isolated state and should move to the same isolated-root seam?
- Can the custom sidecar filter the isolated-root seam and generated sidecar auth variables out of shell/tool subprocess environments without breaking supported OpenCode behavior?

## Implementation Handoff

Recommended next implementation sequence:

1. Initialize/inspect `upstream/opencode` only in the assigned task worktree under an explicit implementation/upstream-submodule slice.
2. Audit OpenCode path consumers for config, home config, database, plugin metadata, plugin/cache/state data, lock files, and shell/tool subprocess environment construction.
3. Add the single OpenCode isolated-root resolver in the custom sidecar, keeping normal user environment variables as tool inputs and deriving concise child folders under the isolated root.
4. Define fail-closed or scrub behavior for conflicting inherited `OPENCODE_*` variables and ensure user tools do not receive sidecar state roots by default.
5. Update parent runtime launch/probe/lease paths to stop setting generic `HOME`, `%USERPROFILE%`, `%APPDATA%`, `%LOCALAPPDATA%`, and XDG roots for sidecar state isolation.
6. Update old tests that assert isolated generic roots, then add source/fake-sidecar tests for launch env construction and selected-artifact/runtime probes for Windows and managed WSL.
7. Update current docs after the implementation changes land, including any explicit limitation for adjacent manual launchers if they are not moved to the new seam.

## Flat Done Ledger

- [x] Recorded the Windows design gap: sidecar state isolation must not redirect normal Windows tool config/state/auth.
- [x] Recorded the managed WSL design gap: sidecar-isolated `HOME`/XDG state must not become the ambient tool environment for WSL user tools.
- [x] Locked out manual `GH_CONFIG_DIR` or tool-specific operator setup as the accepted product fix.
- [x] Recorded likely need for a generic tool-execution environment boundary, potentially inside the custom OpenCode sidecar.
- [x] Locked the preferred direction: OpenCode runs in the normal user environment; OpenCode itself explicitly routes only its own internal files to OpenCodeAvalonia-owned roots.
- [x] Locked the preferred OpenCode-side seam as one all-or-none isolated-root setting, not many host-facing per-folder overrides.
- [x] Locked the isolated-root layout preference: direct concise child folders under the isolated root, with no redundant `opencode` nesting unless investigation proves a concrete need.
- [x] Ran five read-only max-confidence review lanes and recorded task/session IDs, scopes, synthesis, defaults, and human-decision state.
- [x] Confirmed no current human decision is needed before the next implementation-planning slice; conservative defaults are recorded above.
- [ ] Investigate exact sidecar/tool execution environment construction points.
- [ ] Choose implementation strategy.
- [ ] Implement and validate in a later slice.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Real Windows `gh` auth proof | Prove sidecar-executed `gh` sees normal Windows user auth without leaking into sidecar state | Operator-owned Windows user environment with authenticated `gh` | Agent cannot safely inspect or print credentials and is not authorized to run GUI/app smoke here | Use redacted `gh auth status` and filesystem location probes only when authorized | User rejected manual env workaround and promoted product fix | Manual-gated for implementation slice | Design validation that proves status/location without exposing tokens. |
| Real WSL `gh` auth proof | Prove managed WSL sidecar tools see normal WSL user auth | Target WSL distro with authenticated `gh` | Agent must not copy credentials between Windows and WSL; live WSL proof needs authorized environment | Use redacted WSL `gh auth status` and location probes when authorized | User explicitly requires WSL normal-user environment behavior | Manual-gated for implementation slice | Add WSL proof route after implementation strategy is chosen. |
| Custom sidecar source availability | Determine exact OpenCode path-resolution and tool-subprocess seams | Authorized implementation/upstream-submodule slice that can initialize/inspect `upstream/opencode` in the assigned task worktree | Max-confidence review was read-only and could not initialize the currently empty submodule | Review lanes used parent source plus read-only selected-commit evidence where available | User asked for max-confidence only, not implementation | Open | Initialize/inspect the submodule only after explicit implementation/upstream work begins. |
| Adjacent manual/package launcher scope | Avoid silently leaving the same tool-env bug in direct OpenCode launcher paths | Implementation-scope classification of scripts/manual launchers that execute repo-selected custom OpenCode with isolated state | The plan slice is not implementing or fully auditing launcher behavior | Default: include in investigation and update when the same seam applies; otherwise document as a known limitation | No separate user decision needed for planning | Open | Classify during implementation planning before claiming full fix. |

## Validation Results

- Passed: `git diff --check` after locking the single isolated-root and concise-layout decisions.
- Passed: changed-file conflict-marker scan for `^(<<<<<<<|=======$|>>>>>>>)` returned no matches after locking the single isolated-root and concise-layout decisions.
- Passed: five read-only max-confidence review lanes completed and were synthesized into this plan.
- Not applicable: product build/tests; this slice is plan-only and intentionally does not implement code changes.
