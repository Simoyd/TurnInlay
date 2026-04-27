# One-Step Dev Sidecar Workflow

Date: 2026-04-27

## Decision
The normal developer workflow for the sample/debug host must be one command from a freshly cloned and tool-equipped repo:

```text
dotnet run --project samples/OpenCodeAvalonia.SampleHost
```

That command is allowed to perform a smart pre-build check for the forked OpenCode sidecar. If the sidecar needed by the app is missing or stale, the build must initialize/build the required sidecar from the repo-recorded `upstream/opencode` source and make the resulting executable available through a repo-local ignored dev artifact path and/or the app-local `runtimes/<rid>/native` layout that `OpenCodeRuntimeSidecarResolver` already understands.

This is a development workflow requirement, not a release packaging requirement. Release artifact publication, cache keys, checksums, and default remote resolver adoption remain governed by `docs/decisions/2026-04-27-upstream-runtime-artifact-intake-gate.md`.

## Rationale
The repo intentionally carries a custom OpenCode fork for runtime seams that OpenCodeAvalonia can depend on. A developer should not have to know which environment variable to set, copy binaries by hand, use an ambient `opencode` executable from `PATH`, or recover ignored artifacts from another agent's worktree before the sample host can run against the runtime behavior represented by the repo.

Manual one-off sidecar builds are acceptable proof artifacts, but they are not an acceptable steady-state development loop. The app needs the sidecar to run, so the dev build must know how to produce or refresh that sidecar when required.

## Rules
- The one-step sample-host command is the goal: `dotnet run --project samples/OpenCodeAvalonia.SampleHost`.
- Sidecar build integration should be scoped to the sample/debug host dev path first, not every library build, test build, or packaging operation.
- The check must be smartly cached. It should skip rebuilding when a valid sidecar already matches the recorded source commit, current RID, intended sidecar version or dev identity, relevant build script inputs, and lockfile/dependency inputs.
- Staleness must be based on durable inputs such as source commit, RID, build command identity, Bun lockfile/dependency state, and sidecar version/stamp values, not timestamps alone.
- If required build tools are missing, including Bun or native build tooling needed by upstream OpenCode on the current platform, the build must fail loudly with a direct error. It must not silently fall back to official sidecars, ambient `PATH` executables, or stale binaries.
- The pre-build path must not use an ambient `opencode` executable from `PATH`.
- The generated sidecar must live in repo-local ignored artifacts and/or the sample app output's app-local runtime layout. Do not preserve required dev artifacts in arbitrary out-of-repo folders as the normal workflow.
- The build output should record enough stamp/provenance data for a future agent to understand why a sidecar was considered current: upstream commit, RID, version/dev identity, build inputs, executable path, and hash when practical.
- The dev workflow can remain distinct from release packaging. Publishing fork artifacts for downstream/release consumption still requires a separate explicit artifact-intake decision, but the built-in resolver must already reject official sidecars and accept only validated custom fork sidecars.

## Non-Goals
- Building all supported RID artifacts on every local `dotnet run`.
- Turning normal product library builds into mandatory Bun builds.
- Making CI or NuGet packaging depend on local machine sidecar state unless a later decision opts into that explicitly.
- Using a user-machine global `opencode` executable as compatibility glue.

## Implementation Direction
The likely implementation shape is an MSBuild target or sample-host build hook that calls a repo script before the sample host runs. The script should:

- verify or initialize `upstream/opencode`
- verify the recorded upstream commit and current RID
- verify Bun and required native build tools
- compute/read a dev-sidecar stamp
- skip if the stamp and executable are current
- otherwise install dependencies with the documented platform-safe path, build the current-RID sidecar, copy it into a repo-local ignored sidecar cache and/or app-local runtime path, then write a new stamp
- fail the build if any required step fails

The first implementation should update developer docs and validation so clone plus `dotnet run --project samples/OpenCodeAvalonia.SampleHost` is proven as the intended local path.
