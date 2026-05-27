# Neutral Sidecar Startup Directory Plan

## Status

This plan supersedes the prior mapped-drive UNC-canonicalization and mounted-path sidecar-startup attempts for this lane. Those attempts treated UNC or mapped-drive workspace identity as the likely inherent failure mode. Latest user/operator evidence points instead to the sidecar process startup/current directory being unsafe when it depends on the selected workspace path.

Implementation in this lane now makes the built-in binary sidecar launch use a neutral existing local/app-data/home-like startup directory resolved by `OpenCodeServerProcess.ResolveNeutralSidecarStartupDirectory()` instead of the selected workspace. Workspace/session routing remains selected-workspace-based through the lease request, per-workspace lease state, and `x-opencode-directory` HTTP header.

## Latest Evidence

- `origin/dev` at `4922499822cd97d3fd5e5b6d88d0fff7e200e1cf` includes `Fix browse folder defaults`, which changes DebugHost default startup/workspace behavior toward the user profile instead of the repo checkout.
- User/operator Windows proof on the latest default-home startup reports DebugHost can select UNC, mapped-drive, or local-drive workspaces and receives instant correct responses.
- The same operator proof reports correct workspace context and `AGENTS.md` loading for those selected paths.
- This evidence is operator-provided manual proof. Agents must not claim an agent-run DebugHost/Zellij UI smoke for it and must not launch the UI without explicit authorization.

## Superseded Direction

- Superseded: forcing UNC-everywhere canonical workspace identity as the primary fix.
- Superseded: split launch-path/canonical-identity implementation attempts that changed runtime/session parsing, path identity, sidecar lease behavior, streaming probes, and related tests.
- Superseded: old diagnostic/instrumentation stacks tied to snapshot/provider-tail diagnosis when they change `upstream/opencode`, resolver identity, sidecar behavior, or runtime diagnostics outside the new minimal target.
- Historical branch commits `c860e87`, `d492532`, `6e11d46`, `50cc136`, `7e2bcdb`, `cd9974a`, and the later diagnostic stack are cleanup evidence, not current implementation authority.

## Current Model

- Built-in sidecar process startup/current directory should be neutral: user home, app data, or another safe local runtime-owned directory that does not depend on the selected workspace.
- Workspace/session path remains the host-selected UNC, mapped-drive, or local path passed to OpenCode for workspace context, `AGENTS.md` discovery, routes, session identity, and transcript behavior.
- UNC workspaces remain supported unless a later live proof demonstrates a specific UNC-only defect.
- Mapped-drive workspaces remain supported as selected workspace paths; resolving them to UNC may still be useful for diagnostics or duplicate detection only if a later implementation proves the need without changing workspace semantics.

## Implementation Target

- Minimal product change: ensure built-in sidecar process startup/CWD does not depend on the selected workspace path.
- Preserve existing session/workspace routing so OpenCode still receives and uses the selected workspace path for context loading and session behavior.
- Prefer a small runtime-owned helper or option at the sidecar process-start boundary only if the current implementation lacks a single obvious local startup directory seam.
- Do not introduce fake sidecars, placeholder APIs, official/ambient sidecar support, dynamic sidecar negotiation, or broader workspace canonicalization as part of this fix.

## Validation Target

- Source validation should cover that sidecar process start info uses a neutral local working directory while workspace/session requests still carry the selected workspace path.
- Product tests should be selected by touched runtime/process-start code in the implementation lane.
- Manual Windows DebugHost proof remains operator-owned. Record any new manual proof as user/operator evidence unless the user explicitly authorizes an agent-run UI launch.

## Validation

- Passed: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeServerProcessLaunchTests|FullyQualifiedName~OpenCodeSidecarConnectionSecurityTests.BuiltInRequestNormalizationPreservesSelectedWorkspacePath|FullyQualifiedName~OpenCodeRuntimeSessionSharedSidecarTests.BuiltInRuntimeRequestsUseGeneratedAuthorizationAndWorkspaceHeader"` on 2026-05-27.
- Not run: manual Windows DebugHost/Zellij UI smoke; repo policy keeps this operator-owned unless explicitly authorized for an exact launch.

## Done Ledger

- Done: classified prior UNC-everywhere and mounted-path attempts as superseded for the current evidence.
- Done: recorded latest user/operator evidence that UNC, mapped-drive, and local-drive workspaces succeed when DebugHost starts from the latest default-home behavior.
- Done: narrowed the next implementation target to neutral sidecar process startup/current directory while preserving selected workspace/session path routing.
- Done: moved this lane from planning into focused product runtime implementation; no agent UI launch occurred.
- Done: changed built-in binary sidecar launch CWD selection from the selected workspace to a neutral existing local/app-data/home-like directory.
- Done: preserved selected workspace/session routing through lease requests, per-workspace state, and `x-opencode-directory` transport behavior.
- Done: added focused runtime tests for neutral binary sidecar launch CWD, workspace path preservation during built-in request normalization, and existing selected-workspace HTTP header routing.

## Manual Blocker And Bypass Ledger

- Manual Windows DebugHost evidence is operator-provided, not agent-run. No bypass is claimed.
- Agent UI launch remains blocked by repo policy unless explicitly authorized for an exact launch.
- No provider credential, custom sidecar artifact, or external mutation blocker is introduced by this plan.

## Next Action

Review/validation lanes should inspect the focused diff, rerun targeted runtime tests as needed, and decide whether broader fast-suite or Windows/operator proof is needed before handoff commit. Manual Windows DebugHost proof remains unclaimed by this implementation lane.
