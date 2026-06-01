# Pre-Release Self-Hosting Isolation Plan

Date: 2026-05-31

## User Outcome

The first pre-release tech-demo must be usable as a functional, extracted or locally installed environment outside the source checkout, for example from a folder under the user's Documents directory, while targeting this repository in the normal WSL workspace. Running that demo environment must not interfere with the protected WSL checkout, task worktrees, or source-run/debug-run host state except for the intentional edits made inside the selected target workspace.

The required user experience is natural by default: the operator can run the packaged `OpenCodeAvalonia.ZellijSampleHost.exe` directly from the release/extracted package location and get a package-owned isolated state profile without passing hidden state arguments, and can still separately run `run-windows.cmd` from PowerShell against the WSL source directory for the source-checkout development route. Those two launch modes must not share SampleHost shell state or derived runtime storage by accident.

This is a required v0 alpha/pre-release tech-demo gate before any stronger RC claim. It is not a stable installer, multi-RID distribution, package-managed sidecar acquisition, CI-backed release, provider-account flow, or `1.0` API claim.

## Investigation Summary

### Already present

- `samples/OpenCodeAvalonia.ZellijSampleHost` accepts `--workspace <path>` and a first positional workspace path, validates that it exists, and passes the normalized path into `OpenCodeRuntimeConfiguration.WorkspacePath` for each pane.
- `samples/OpenCodeAvalonia.DebugHost` and `samples/OpenCodeAvalonia.ZellijSampleHost` are non-packable app hosts that can run against an explicit workspace; the reusable product assemblies under `src/` are already NuGet-packable.
- `ZellijSampleHostSettings` supports `--shell-state <file>`, `--no-shell-state`, `--reset-shell-state`, `--recover-shell-state`, and `--no-recover-shell-state`.
- Zellij SampleHost derives pane runtime storage from the selected shell-state file directory: `<shell-state-dir>/runtime-storage`. That gives us an existing narrow seam for isolating demo shell state and runtime snapshots/autosaves without adding new product APIs.
- The shell-state store uses a sibling lock file with exclusive file sharing and in-process path tracking, so two processes pointed at the same shell-state file should not silently write the same state concurrently.
- Runtime sidecar resolution already supports app-local current-RID sidecar assets and `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`, while rejecting official/ambient sidecars and arbitrary custom versions.
- Current routing docs record that UNC, mapped-drive, and local-drive workspace smoke has operator proof from the latest default-home DebugHost route, with remaining neutral-startup follow-up owned separately.

### Not complete yet

- There is no first-class extracted demo artifact. `dotnet pack` creates product NuGet packages only; sample hosts are explicitly `IsPackable=false` and there is no documented self-contained or framework-dependent app ZIP intended to be extracted outside the repo.
- The current repo-local `run-windows.cmd` and `debug-windows.cmd` are source-checkout launchers. They enter the repo root, run/build projects, and provision the dev sidecar into temp build artifacts. They are useful for development smoke, but they are not an extracted package launch path.
- The default Zellij SampleHost shell-state path is `%LOCALAPPDATA%/OpenCodeAvalonia/ZellijSampleHost/shell-state.json`. A source-run host and an extracted demo host on the same Windows user profile can therefore share shell state and derived runtime storage unless the demo launch path supplies an explicit isolated `--shell-state`.
- There is no package-facing quick-start that says how to run the packaged EXE naturally from Documents (or another extracted folder), how to point it at the WSL repo path through normal UI/arguments, which package-owned state root is used by default, how to reset that state, or what not to claim.
- There is no recorded artifact-level proof that an extracted app-local current-RID sidecar plus isolated demo state can start against the WSL checkout path and remain separate from source-run/debug-run state.

## Required First Tech-Demo Work

### 1. Define and produce a demo app artifact

Create a v0 alpha tech-demo app artifact separate from the product NuGet packages. Preferred shape for the first checkpoint:

- a Windows current-RID ZIP or extracted directory containing `OpenCodeAvalonia.ZellijSampleHost` and optionally `OpenCodeAvalonia.DebugHost`;
- product assemblies resolved from the exact package/demo commit;
- the selected current-RID custom sidecar in the app-local resolver layout, or explicit package notes requiring `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` for the demo path;
- a package-facing README or launch note explaining that this is an alpha/manual-review artifact, not a stable installer or RC.

The app artifact may remain Windows/current-RID only for this checkpoint. It must not imply NuGet packages include the sidecar or that downstream hosts get package-managed sidecar acquisition.

### 2. Add an isolated demo launch route

The packaged EXE path must naturally select a package/demo-owned state profile when launched directly from the extracted release location. Do not require the operator to pass `--shell-state` for ordinary demo use.

Ship or document a normal demo launch path that can run from the extracted directory and target an explicit workspace path, including a WSL UNC path such as:

```text
\\wsl.localhost\Ubuntu-24.04\home\operator\source\repos\OpenCodeAvalonia
```

The launch route must not use the extracted app directory or `%CD%` as the target workspace by accident. It should support a deliberate workspace selection through normal UI and/or `--workspace <path>`.

The release package must supply or derive an isolated shell-state file by default, for example under one of these acceptable first-demo shapes:

- `%LOCALAPPDATA%\OpenCodeAvalonia\TechDemo\<package-id>\shell-state.json`, or
- `%LOCALAPPDATA%\OpenCodeAvalonia\TechDemo\<user-profile-name>\shell-state.json`, or
- an operator-selected state root passed through documented `--shell-state` arguments.

Because pane runtime storage is derived from the shell-state directory, this also isolates the SampleHost runtime-storage directory from the source-run default state.

The source-checkout route must remain independently usable: `run-windows.cmd` from PowerShell against the WSL checkout may keep its source-run/default behavior, but it must not reuse the packaged EXE's release/demo state profile unless the operator explicitly points both modes at the same shell-state path.

### 3. Preserve source/worktree non-interference boundaries

The demo environment may intentionally read and write the chosen target workspace because that is the point of using it to work on this repo. It must not otherwise mutate the protected source checkout, task worktree directories, or repo-local build artifacts just to launch.

Concrete requirements:

- extracted app launch must not call `dotnet run`, `dotnet build`, source-checkout helper scripts, sidecar ensure scripts, or repo-local temp artifact paths as part of normal startup;
- app-local sidecar resolution or an explicit runtime asset root must be used instead of rebuilding/provisioning from the source repo;
- shell state, runtime-storage, logs/diagnostics intentionally created by the demo path must land under the demo state root or operator-selected output paths, not under the source checkout;
- if the operator opens the WSL repo as the target workspace, OpenCode/tool/file edits inside that workspace are expected and should follow normal agent/worktree discipline.

### 4. Add package-facing operator notes

The tech-demo notes must include:

- exact artifact commit and package/app version;
- how to run from an extracted folder;
- how to point the demo at the WSL repo path;
- that directly running the packaged EXE uses a release/demo-owned state profile by default;
- that `run-windows.cmd` from the WSL source checkout remains the separate source-run development route;
- where isolated package shell state and runtime storage live;
- how to reset demo state;
- current-RID custom sidecar identity/provenance and whether it is a release asset or local/dev artifact;
- unsupported claims: stable installer, multi-RID sidecar, package-managed sidecar, provider OAuth/account/settings ownership, CI-backed release quality, formal accessibility, WU11/RC completion;
- a reminder that two agents editing the same target checkout can still conflict at the workspace/Git level, so normal task-worktree discipline remains required for work on this repo.

### 5. Validate the extracted self-hosting path

Agent-safe validation before manual UI launch:

- release build/publish or equivalent artifact creation at the exact commit;
- artifact inspection proving host binaries, product assemblies, notes, and current-RID sidecar layout or override instructions are present;
- product package inspection remains separate and must not accidentally make sample hosts packable product packages;
- docs-only checks for launch notes and caveats;
- automated tests relevant to any code added for launch/profile/state routing.

Manual/operator validation for this gate:

- extract/copy the demo artifact outside the source checkout, for example under Documents;
- launch the packaged EXE directly from the extracted location and target the WSL repo path through normal UI and/or explicit workspace argument;
- verify the app starts, can create/use a session, and can perform a small intentional workspace operation under normal safety/approval rules;
- verify shell-state and runtime-storage files are written under the isolated demo state root, not the source-run default Zellij state path and not the source checkout;
- optionally run a source-checkout DebugHost/SampleHost afterwards and confirm it does not pick up the demo shell state;
- run `run-windows.cmd` from PowerShell against the WSL source directory afterwards and confirm it remains a separate source-run route that does not pick up the packaged EXE's demo shell state;
- review screenshots/logs/diagnostics/snapshots/shell state for secrets or unintended local-path leakage before public sharing.

Agents must not launch the GUI manually unless explicitly authorized for that exact launch; record UI validation as manual/operator-owned unless delegated.

## Acceptance Criteria

- A pre-release tech-demo artifact can be installed/extracted outside the repo and launched by directly running the packaged EXE without source-checkout build/provisioning steps.
- The launch route can target the WSL OpenCodeAvalonia checkout through an explicit workspace path.
- Packaged-EXE shell state and derived runtime storage are isolated by default from source-run/default SampleHost state, while the source checkout's `run-windows.cmd` remains separately usable from PowerShell.
- App-local or explicitly overridden selected current-RID custom sidecar resolution works without ambient official sidecars or source helper scripts.
- Package-facing notes clearly separate product NuGet packages from the demo app artifact and preserve all alpha caveats.
- Manual evidence records whether the Documents/extracted-folder-to-WSL-repo scenario worked, what path was used, where state was written, and any remaining blocker.

## Out Of Scope

- Stable installer/MSIX/MSI packaging.
- Auto-updates, signing/checksum policy, or public release distribution automation.
- Multi-RID sidecar publication or validation.
- Package-managed sidecar acquisition from NuGet packages.
- Provider OAuth/account/settings UX or credential storage.
- Bypassing repo worktree discipline when the demo app is used to edit this repository.
- Turning SampleHost into product shell doctrine or adding `SampleOrchestration`.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create isolated task worktree | Complete | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-self-host-rc-plan` on branch `ai/self-host-rc-plan` from fetched `origin/dev`. |
| Investigate existing workspace/state/package seams | Complete | Reviewed Zellij SampleHost settings/state/runtime-storage code, source checkout Windows launchers, sidecar resolver, package props, release readiness docs, RC routing, and sample README. |
| Classify whether this already exists | Complete | Partial support exists for explicit workspace, shell-state path, runtime-storage derivation, shell-state locking, and sidecar app-local/override resolution; missing pieces are extracted app artifact, isolated demo launcher/state profile, package-facing notes, and artifact/manual proof. |
| Route as first pre-release tech-demo requirement | Complete | This plan records the required work; `plans/README.md`, `plans/2026-05-03-rc-prioritization-plan.md`, and `docs/reference/release-readiness.md` route the tech-demo gate here. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Extracted Documents-to-WSL demo proof | First pre-release confidence that the app can run outside the repo and work on this repo without host-state interference | Operator-run extracted artifact UI smoke from an out-of-repo folder, targeting the WSL repo path | Agents must not launch GUI/app commands by default and cannot observe the operator's Windows desktop or Documents folder state without explicit delegation | Record automated artifact/package checks first; manual UI proof remains required before claiming this scenario works | User explicitly promoted this as first pre-release tech-demo scope on 2026-05-31 | Pending implementation/proof | Implement artifact/launcher/notes, then request/record manual validation evidence. |
| Current-RID sidecar release/provenance | Demo must not imply public release sidecar availability if only dev/local artifacts are used | Published/fetchable release asset provenance, or explicit dev/local sidecar caveat | Agent cannot create public release assets or signing/provenance evidence without release workflow authorization | Allow alpha demo with local/dev current-RID sidecar only if notes say so plainly | Already accepted for alpha caveat in current release-readiness posture | Open until packaging work | Revisit during artifact packaging; do not broaden resolver/version policy. |
| Workspace-level edit conflicts | User wants environments not to interfere while both can work on this repo | Normal repo task-worktree discipline and operator/agent coordination | If two agents edit the same checkout, conflicts are a workspace/Git workflow issue, not an app-state isolation issue | Launch path isolates app state; work on this repo should still target task worktrees for write work | User requested non-interference; repo policy already requires task worktrees | Clear as a documented caveat, not solved by app packaging | Put the caveat in package notes and manual checklist. |

## Validation

Planning/docs validation for this task:

- Passed: `git diff --check`.
- Passed: Markdown conflict-marker scan returned no matches.
- Product build/tests: not applicable because this task changes only planning/reference docs and does not change product code, contracts, build/test files, runtime behavior, or sidecar expectations.
