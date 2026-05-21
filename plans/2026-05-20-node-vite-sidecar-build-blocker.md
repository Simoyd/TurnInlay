# Node/Vite Sidecar Build Blocker Handoff

Date: 2026-05-20

Branch: `ai/refresh-route-routing`

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-refresh-route-routing`

## Summary

The refresh-route implementation passed runnable source/test validation, but full solution build/live sidecar proof is blocked by the local Node.js version used by the OpenCode sidecar UI build.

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

- Full `dotnet build OpenCodeAvalonia.sln` after the final patch set.
- Live DebugHost/current-RID sidecar proof.

## Next Agent Action

1. Select or install Node.js `20.19+` or `22.12+` in the environment used by the sidecar ensure/build path.
2. Re-run:
   ```bash
   dotnet build OpenCodeAvalonia.sln
   ```
3. If build passes, run the live DebugHost/current-RID sidecar proof route from `docs/playbooks/debug-host-live-diagnostics.md` and record the result in the active plan.
4. If the build still fails, preserve the exact sidecar ensure output and update this blocker handoff or supersede it with the new root cause.

## Submodule / Upstream Note

The refresh-route implementation did not intentionally change `upstream/opencode`. Before pushing, `git submodule status -- upstream/opencode` reported the existing gitlink `6f849bc2a8a73fd4f00cdce1e7427fe26aa996df` with no parent gitlink diff.
