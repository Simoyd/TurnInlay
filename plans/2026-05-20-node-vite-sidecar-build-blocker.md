# Node/Vite Sidecar Build Blocker Handoff

Status: superseded by 2026-05-21 retry evidence; the Node/Vite blocker is cleared for the WSL validation path.

Validation policy note added 2026-05-21: the DebugHost launch during this retry should not be treated as a precedent for routine agent-run UI validation. Current policy in `AGENTS.md`, `docs/playbooks/agent-workflow-scripts.md`, `docs/playbooks/debug-host-live-diagnostics.md`, and `docs/playbooks/test-selection.md` requires interactive app/UI launches to be manual/operator-owned unless the user explicitly authorizes that exact launch for the current task.

Date: 2026-05-20

Branch: `ai/refresh-route-routing`

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-refresh-route-routing`

## Summary

The refresh-route implementation passed runnable source/test validation, but full solution build/live sidecar proof is blocked by the local Node.js version used by the OpenCode sidecar UI build.

2026-05-21 retry: the validation shell now reports Node.js `v22.22.2`, npm `10.9.7`, and Bun `1.3.14`. The OpenCode sidecar UI `vite build` completed, the Linux current-RID sidecar smoke test reported `1.14.24-avalonia.dev`, and the exact warm `dotnet build OpenCodeAvalonia.sln` command passed in the isolated validation worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-retry-node-validation` on branch `ai/retry-node-validation`.

## Observed Failure

Command attempted during validation:

```bash
dotnet build OpenCodeAvalonia.sln
```

Observed blocker:

- Local Node.js version: `18.19.1`.
- Vite requires Node.js `20.19+` or `22.12+`.
- Sidecar UI build fails with `crypto.hash is not a function`.
- The .NET build fails when sidecar ensure attempts to build/copy the dev sidecar for DebugHost/ZellijSampleHost.

## Current Validation State

Passed on the refresh-route branch:

- `git diff --check`.
- Focused final-risk runtime tests: `11` passed.
- Runtime fast suite: `317` passed.
- Full solution fast suite: Core `15`, Runtime `317`, Controls `217`, DebugHost `22`, Zellij SampleHost `60`.

Blocked/not run:

- Cleared on 2026-05-21: full `dotnet build OpenCodeAvalonia.sln` after Node was updated. First cold retry reached Vite and sidecar smoke successfully but failed on a separate first-run parallel submodule-init race; a sequential `dotnet build OpenCodeAvalonia.sln -m:1` passed; a final warm rerun of the exact `dotnet build OpenCodeAvalonia.sln` command passed with `0` warnings and `0` errors.
- Manual/visual DebugHost launch proof on 2026-05-21: a bounded WSL DebugHost launch with diagnostics enabled opened the DebugHost GUI, initialized the control, and reached `runtime ready; no active session yet`; the operator closed the window normally. This proves the DebugHost launch path no longer fails on the Node/Vite sidecar build blocker. It was not a bearer-token HTTP diagnostics endpoint capture.

## Next Agent Action

1. No further Node action is required for the WSL sidecar build path while the validation shell continues to provide Node.js `v22.22.2` or another Vite-compatible `20.19+` / `22.12+` runtime.
2. If an HTTP diagnostics payload is required, run the Windows or GUI-capable route from `docs/playbooks/debug-host-live-diagnostics.md` and record the bearer-token endpoint result separately from this cleared Node blocker.

## Submodule / Upstream Note

The refresh-route implementation did not intentionally change `upstream/opencode`. Before pushing, `git submodule status -- upstream/opencode` reported the existing gitlink `6f849bc2a8a73fd4f00cdce1e7427fe26aa996df` with no parent gitlink diff.
