# Portable Versioned Packaging Plan

Date: 2026-06-07

## Status

- Phase: reviewed / ready for implementation handoff
- Current confidence: high for a local/manual alpha portable ZIP; medium for any stronger public release claim because sidecar release provenance and live Windows+WSL proof remain external gates.
- Next action: implement the portable package/profile slice in a new write prompt or continuation, then run artifact/source validation and request manual GUI smoke only when explicitly authorized.

## Goal

Provide a simple versioned release/dev operating model so the operator can:

- run an extracted release package as the stable/main OpenCodeAvalonia environment;
- run agents from both Windows and WSL against that release package where appropriate;
- keep developing and testing a separate dev build from source or task worktrees;
- avoid accidental state, sidecar, process, package-output, and runtime-storage interference between the release environment and the dev environment; and
- keep first packaging deliberately superficial: a portable ZIP/extracted folder is preferred over installer/MSIX/MSI/update infrastructure.

## Scope

- Windows current-RID portable app/demo artifact as the first packaging target.
- Release/dev profile separation for SampleHost shell state, runtime storage, app-local sidecar assets, managed Ubuntu WSL packaged sidecar assets, logs/diagnostics, and build/publish outputs.
- Product package version and app artifact version naming sufficient for pre-release use.
- Release package execution against a WSL workspace path while source/dev builds continue to operate independently.
- Package-facing operator notes and validation evidence for the release-vs-dev separation story.

## Out Of Scope

- Stable installer/MSIX/MSI, auto-updater, app store packaging, signing, notarization, or enterprise deployment policy.
- Multi-RID sidecar publication or download infrastructure.
- Bundling sidecars in product NuGet packages.
- Stable `1.0` API compatibility promises.
- Provider OAuth/account/settings ownership.
- Bypassing repo task-worktree discipline when the packaged app edits this repository as a workspace.

## Authority Inputs

- `AGENTS.md`: WSL-first protected-root/task-worktree workflow and plan/ledger requirements.
- `docs/reference/release-readiness.md`: product NuGets are packable, sample hosts are not product packages, v0 alpha tech-demo may produce a separate extracted app/demo artifact.
- `docs/reference/compatibility-versioning.md`: package versioning and sidecar versioning are distinct but support claims are pinned together.
- `plans/2026-05-31-pre-release-self-hosting-isolation-plan.md`: existing extracted-app/self-hosting isolation gate.
- `plans/2026-05-31-managed-ubuntu-wsl-self-provisioning-plan.md`: managed Ubuntu WSL package asset/provisioning direction and live-proof gates.
- `docs/decisions/2026-05-03-repo-sidecar-version-lock-policy.md`: one repo/package version supports one repo-selected custom sidecar identity; no arbitrary sidecar negotiation.
- `docs/decisions/2026-04-28-first-rc-current-rid-sidecar-scope.md`: first RC is current-RID-only and does not claim broad multi-RID sidecar distribution.

## Current Repo Orientation

- Product projects under `src/` are packable via shared `Directory.Build.props` with `PackageVersion` currently `0.1.0-preview.1`.
- `samples/OpenCodeAvalonia.DebugHost` and `samples/OpenCodeAvalonia.ZellijSampleHost` are `IsPackable=false` app hosts, not product NuGet packages.
- Debug/Zellij sample projects already have MSBuild targets that can stage current-RID dev sidecars in Debug and stage managed Ubuntu WSL `linux-x64` package assets for `win-x64` build/publish output.
- `run-windows.cmd` and `debug-windows.cmd` are source-checkout development launchers. They build/provision into `%TEMP%\OpenCodeAvalonia\dotnet-artifacts\...` and then launch built executables; they are not portable release launchers.
- Runtime sidecar resolution already prefers `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` and app-local layouts including `runtimes/<rid>/native` and `opencode-runtime/<rid>`.
- Managed WSL packaged provisioning looks for `opencode-runtime/linux-x64` or `runtimes/linux-x64/native` package assets and installs/verifies them inside the selected Ubuntu WSL distro.
- Zellij SampleHost default shell state currently resolves to `%LOCALAPPDATA%/OpenCodeAvalonia/ZellijSampleHost/shell-state.json`; pane runtime storage derives from that shell-state directory as `runtime-storage`.
- The already-recorded self-hosting isolation plan identifies this default shell-state path as a release/dev collision risk and calls for a package-owned isolated state profile.

## Synthesized Review Findings

### Packaging and versioning

- Default the first artifact to a `win-x64` self-contained, folder-based `dotnet publish` output zipped afterward. This best matches the user's "extract and run" goal and avoids requiring an installed .NET 10 runtime.
- Do not use single-file, trimming, Native AOT, installer, MSIX, MSI, or auto-update infrastructure for the first slice. Loose folder output keeps app-local native sidecars, managed WSL assets, notes, and artifact inspection straightforward.
- Keep the ZIP separate from product NuGet packages. Product packages under `src/` remain packable; sample hosts stay `IsPackable=false`.
- Align app assembly metadata with product package versioning. `Directory.Build.props` currently sets `PackageVersion` for product packages but sample hosts do not have an explicit app/file/informational version source. Implementation should add a narrow shared version source or generated manifest so the EXE/package notes can report `0.1.0-preview.1` plus commit identity.
- Keep commit/build metadata in the portable ZIP filename, manifest, notes, and `InformationalVersion`, not as a NuGet package identity requirement. NuGet package version remains SemVer prerelease.

### Release/dev state isolation

- A packaged direct-EXE launch must select a release profile without wrapper-only hidden arguments. Prefer a package marker/manifest next to the EXE that tells `ZellijSampleHostSettings` it is running as a packaged release/demo artifact.
- Use LocalAppData for mutable state, not the source checkout, current directory, temp build output, or extracted app directory by default. Recommended shape: `%LOCALAPPDATA%/OpenCodeAvalonia/ZellijSampleHost/profiles/<channel>/<install-id>/shell-state.json`, with `runtime-storage` below the same profile root.
- Use a simple root shape rather than a deep app/channel/profile taxonomy: `%LOCALAPPDATA%/OpenCodeAvalonia/<install-id>/` for the packaged release environment and `%LOCALAPPDATA%/OpenCodeAvalonia/source-dev/` for source/dev runs. Record package/app version, commit, channel, and selected sidecar identity in metadata under that root, but do not make version the directory key unless a schema break requires a new root.
- Keep existing operator overrides authoritative: `--shell-state`, `--no-shell-state`, `--reset-shell-state`, `--recover-shell-state`, and `--no-recover-shell-state`. Consider a later `--state-root <dir>` only if logs/diagnostics also move under the same root.
- Source launchers should remain dev routes and either keep the existing source-run default or explicitly identify a `source-dev` profile. They must not silently use the packaged release profile unless the operator points both to the same state path.
- Existing shell-state locking remains the right same-profile concurrency guard: one writer per profile; separate profiles/channels/install ids can run concurrently.

### Sidecar, WSL, and runtime isolation

- Keep backend locality explicit: Windows/current-RID work uses the Windows sidecar; managed Ubuntu WSL work uses the Linux sidecar inside the selected Ubuntu distro with Linux workspace paths. Do not hide WSL execution behind a Windows/UNC workspace illusion.
- The portable ZIP must explicitly stage the Windows current-RID sidecar into an existing app-local resolver layout, or the notes must plainly label the artifact as requiring an intentional dev/local override. `dotnet publish` alone should not be assumed to include the Windows sidecar because current ensure behavior is Debug-source-launch oriented.
- Reuse the existing managed WSL asset layout (`opencode-runtime/linux-x64`) and runtime provisioner. Do not invent a second WSL package layout or sidecar negotiation path.
- Immutable WSL sidecar installs may remain content-addressed by sidecar version, fork commit, RID, archive hash, and executable hash. Mutable release/dev runtime state and processes still need profile/target separation.
- Implementation must explicitly address upstream OpenCode sidecar mutable state and configuration. Standalone OpenCode, the packaged release environment, and the source-dev environment are three separate owners and should not silently share one OpenCode config/data root. The intended default is one pinned sidecar identity per OpenCodeAvalonia environment root: the release root has its bundled release sidecar, `source-dev` has the current dev sidecar, and standalone OpenCode keeps its own auto-updated config/state outside OpenCodeAvalonia. If the sidecar identity recorded in an OpenCodeAvalonia environment root no longer matches, startup should fail closed, quarantine/reset, or run an explicit migration path rather than letting multiple sidecar versions reuse the same mutable config implicitly.
- Release/profile process sharing must not be defeated by ambient dev overrides. `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`, `OPENCODE_AVALONIA_WSL_LINUX_SIDECAR_PATH`, and `OPENCODE_AVALONIA_WSL_PACKAGE_ASSET_ROOT` should either be rejected/ignored for a release profile or treated as an explicit override mode that changes profile/provenance wording.
- Workspace edits, Git index state, generated files inside the chosen workspace, and two agents editing the same checkout remain workspace/Git coordination problems. Packaging can isolate app/runtime state; it cannot safely make one checkout concurrently editable by multiple agents.

### Release provenance and evidence

- Name local alpha ZIPs with package/app version, RID, alpha/dev-snapshot status, and short commit. Record the full commit in a manifest/notes file.
- Only call an artifact a release/alpha package when built from a clean committed source state. Dirty/uncommitted output should be labeled `dev-snapshot`.
- Include `README-PORTABLE.md`, a compact package manifest, `LICENSE`, `NOTICE`, hashes/checksums, and sidecar provenance/caveats next to the app.
- Generate `SHA256SUMS.txt` for the ZIP and included sidecar assets. State clearly that checksums are tamper/corruption evidence, not signing or release-grade authenticity.
- If manual CI was not run, say `CI: not run`. If it was run, record the workflow URL/status. Do not imply CI-backed release quality from local packaging alone.
- Inspect the extracted ZIP tree for required files and forbidden leakage: no `.git`, `obj/`, repo-local `artifacts/`, source checkout paths, shell state, runtime storage, autosaves, snapshots, secrets, or wrapper-only build outputs.

## Implementation Handoff

Recommended implementation order:

1. **Sample-local release profile resolver**
   - Add a package marker/manifest detection path in `samples/OpenCodeAvalonia.ZellijSampleHost`, likely near `ZellijSampleHostSettings`.
   - Direct packaged EXE launch should select `%LOCALAPPDATA%/OpenCodeAvalonia/<install-id>/` without requiring `--shell-state`.
   - Source/dev launch defaults and explicit state overrides must keep current behavior unless intentionally set.
   - Add focused tests for source-dev default path, release marker/install-id path, explicit overrides, reset/recovery flags, lock behavior, and derived `runtime-storage` path.
2. **Version and artifact metadata**
   - Add a narrow shared version/manifest source so product version, app package version, commit, sidecar identity, RID, channel, and build cleanliness are visible in package notes/manifest.
   - Keep product NuGet metadata compatible with current package scope.
3. **Portable publish/ZIP route**
   - Add a side-effecting packaging route under repo tooling/scripts, not as product NuGet packing.
   - Publish `samples/OpenCodeAvalonia.ZellijSampleHost` for `win-x64` into an explicit artifact directory and ZIP the publish folder.
   - Stage the Windows current-RID sidecar app-locally when a valid selected artifact is available; otherwise generate alpha notes requiring explicit override and do not claim release sidecar availability.
   - Preserve the existing managed WSL package asset layout.
4. **Runtime-side mutable state audit/slice**
   - Determine and implement the narrowest safe way to keep upstream OpenCode sidecar DB/cache/session state profile-separated for release/dev runs, or narrow package claims if unsupported.
   - Keep generated endpoint/auth/process details private and redacted.
5. **Package notes and docs**
   - Add package-facing notes explaining extraction, direct EXE launch, WSL workspace selection, release profile path, reset route, source launcher separation, sidecar identity/provenance, checksums, manual validation state, and unsupported claims.
   - Update `docs/reference/release-readiness.md`, `docs/reference/compatibility-versioning.md`, and `plans/README.md` only if implementation changes current routing/truth.
6. **Validation and manual proof**
   - Run focused source tests, publish/ZIP artifact creation, file-tree inspection, product pack smoke, and docs checks.
   - Manual/operator GUI proof remains blocked/not run until explicitly delegated: extract outside the repo, launch direct EXE, target the WSL repo path, verify release profile state and runtime storage are separate from source/dev state, and review logs/state for secrets/path leakage.

## Review Lanes

Read-only online investigation lanes completed on 2026-06-07:

| Lane | Session | Lens | Material default |
| --- | --- | --- | --- |
| 1 | `session-id-0448` | .NET/Avalonia portable packaging and version metadata patterns | Self-contained loose `win-x64` publish folder ZIP; align app metadata; avoid single-file/trimming. |
| 2 | `session-id-0447` | Desktop app state/profile isolation for release/dev side-by-side installs | LocalAppData profile root keyed by channel/install identity; direct EXE release marker; keep overrides. |
| 3 | `session-id-0446` | WSL/Windows agent/runtime sidecar packaging, backend locality, and process isolation patterns | Keep backend locality explicit; isolate mutable sidecar state by profile; treat workspace edits as Git/worktree coordination. |
| 4 | `session-id-0445` | Release engineering/checksum/provenance/minimal ZIP artifact validation | Clean committed source for alpha; manifest/README/checksums; no public sidecar/CI claims without proof. |
| 5 | `session-id-0444` | Repo fit and implementation sequencing against current code/docs | Put profile resolver in SampleHost; add packaging route after tests; explicitly stage Windows sidecar. |

Online sources consulted by lanes included Microsoft .NET deployment/publish/versioning/RID docs, Avalonia desktop deployment docs, VS Code portable and Remote WSL docs, JetBrains directory/remote-development docs, Docker Desktop WSL integration docs, Microsoft WSL networking/command docs, GitHub Releases/artifact-attestation docs, NuGet package versioning/metadata docs, and NIST SHA-256 guidance.

## Defaults And Decisions Made So Far

- Prefer a `win-x64` self-contained, loose-folder portable ZIP, not an installer or single-file executable.
- Treat the release portable app artifact as separate from product NuGet packages.
- Keep current-RID-only first packaging claims.
- Keep source launchers as dev conveniences, not release architecture.
- Keep sidecar support 1:1 version-locked to the repo-selected custom sidecar identity.
- Isolate release/dev state with simple LocalAppData roots: `%LOCALAPPDATA%/OpenCodeAvalonia/<install-id>/` for release packages and `%LOCALAPPDATA%/OpenCodeAvalonia/source-dev/` for source/dev runs; do not try to prevent intentional workspace edits when both environments target the same repo path.
- Use package marker/manifest detection for direct packaged EXE release profile selection.
- Keep OpenCode sidecar config/data owned by each OpenCodeAvalonia environment root, not shared with standalone auto-updating OpenCode.
- Stage current-RID sidecar assets app-locally when proven; otherwise label the ZIP as local/dev-sidecar-dependent.
- Add checksums and manifest/notes, but do not claim signing, attestation, CI-backed release, or public sidecar availability unless those proofs exist.

## Human Decisions

None for the local/manual alpha portable ZIP direction.

Conditional future decisions only if scope changes:

- If the user wants a smaller framework-dependent ZIP, accept the global `.NET 10` runtime prerequisite explicitly.
- If the user wants true app-local portable state carried inside the extracted folder instead of LocalAppData-backed profiles, accept the backup/sync/collision tradeoffs explicitly.
- If the artifact should become a public GitHub Release or release-grade distribution, decide release tag naming, pre-release/latest flag, signing/attestation/SBOM expectations, and published sidecar provenance requirements before publication.

## Gaps, Concerns, And Blockers

- Need implement and test direct-EXE packaged profile detection; wrappers alone are insufficient.
- Need stage the Windows current-RID sidecar or generate honest local/dev override notes; current Debug-oriented sidecar ensure behavior should not be assumed for Release publish.
- Need explicitly isolate or narrow claims around upstream OpenCode sidecar mutable config/data state, not just OpenCodeAvalonia shell/runtime state.
- Need ensure a packaged direct-EXE launch can distinguish release profile from source/dev profile without relying on wrapper-only arguments.
- Need avoid changing product package claims while adding app/demo artifact packaging.
- Need build from clean committed source before calling an artifact release/alpha; dirty builds should be `dev-snapshot` only.
- Manual GUI proof remains operator-owned unless explicitly delegated.
- Managed Ubuntu WSL support claims remain blocked until unpacked-package live Windows+Ubuntu WSL proof with dev env vars cleared is recorded.

## Acceptance Criteria

- A documented implementation sequence exists for a versioned portable app artifact and release/dev state separation.
- The plan identifies what must change in code, build scripts, docs, and tests.
- The plan preserves current sidecar/versioning policy and product-vs-sample boundaries.
- Validation gates distinguish automated source/artifact proof from manual Windows/WSL GUI proof.
- Manual blockers and bypasses are recorded.

## Validation Strategy

Planning/docs validation for this task:

- `git diff --check`.
- Markdown conflict-marker scan.
- Targeted sidecar/release stale-wording scan.
- Product build/tests are not applicable unless this plan task changes product/source/build behavior.

Implementation validation for a later task:

- Focused settings/profile tests for packaged install-id vs `source-dev` shell-state selection.
- Version/manifest tests or source assertions for app package metadata.
- Publish/ZIP artifact creation and file-tree inspection, preferably from a clean committed source state.
- Product pack smoke proving sample hosts remain non-product packages.
- If build targets change: relevant build/publish target tests or source assertions.
- Checksum generation and manifest/README inspection.
- Sidecar asset/provenance inspection for current-RID and managed WSL package layouts, or explicit local/dev override caveat verification.
- Manual/operator Windows GUI smoke for extracted-folder release package targeting the WSL repo path.

## Planning Validation Results

- Passed: `git diff --check`.
- Passed: Markdown conflict-marker scan returned no matches.
- Passed with intentional matches: targeted stale-wording scan for release/sidecar terms returned only out-of-scope, unsupported-claim, future-public-release, or ambient-dev-override caveat wording in this plan.
- Product build/tests: not applicable for this planning-only docs artifact.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Extracted release package GUI proof | Confidence that direct EXE launch works outside the source checkout and targets WSL repo without state collision | Operator-run Windows GUI smoke from an extracted folder | Agents must not launch GUI apps without explicit authorization and cannot observe the operator desktop by default | Do automated artifact/source checks first; record manual proof as blocked/not run until delegated | User requested the capability, not manual launch in this turn | Pending | Plan validation route; request/record manual proof during implementation closeout. |
| Current-RID sidecar release asset provenance | Honest package notes and support claims | Published/fetchable release asset provenance, or explicit dev/local sidecar caveat | Agent cannot create public release assets/signing/provenance without release workflow authorization | Allow alpha portable ZIP with dev/local sidecar caveat if release asset unavailable | Existing release-readiness docs allow alpha caveat | Open | Choose conservative packaging notes during implementation. |
| Upstream sidecar config/data separation | Release/dev/standalone OpenCode could share mutable OpenCode config, DB, cache, or session state across different sidecar versions | Runtime implementation or narrowed package claim | Planning agents cannot prove runtime behavior without code changes and live artifact validation | Use OpenCodeAvalonia-owned config/data roots under `<install-id>/` and `source-dev/`; do not share standalone OpenCode state implicitly | User clarified the intended model on 2026-06-07 | Open | Audit runtime/upstream config/data roots during implementation. |
| Public release-grade provenance | Avoid overclaiming stable/public release quality | Human release workflow decision if publishing publicly | Agent cannot authorize public release, signing, attestation, SBOM, or release asset publication | Local/manual alpha ZIP with checksums and caveats only | No public release request in this turn | Clear for local alpha; blocked for public release | Keep public-release items out of current implementation unless promoted. |
| Workspace-level edit conflicts | Release/dev apps both targeting the same repo path can conflict on workspace files | Repo worktree/agent coordination | App packaging cannot prevent two agents from editing the same checkout | Isolate app state; keep normal task-worktree discipline for repo edits | Repo policy already requires task worktrees | Clear as caveat | Include in package notes and validation checklist. |

## Lifecycle Ledger

- 2026-06-07: Created task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-versioned-packaging-plan` on branch `ai/versioned-packaging-plan` from fetched `origin/dev`.
- 2026-06-07: Oriented on release/versioning docs, product/sample project packaging metadata, Windows development launchers, runtime sidecar resolution, managed WSL package asset/provisioning, and Zellij shell-state/runtime-storage derivation.
- 2026-06-07: Started this plan artifact before online investigation lanes.
- 2026-06-07: Ran five read-only online investigation lanes and synthesized the defaults above. No subagent mutated repo state.
- 2026-06-07: Ran docs-only validation: `git diff --check`, conflict-marker scan, and targeted stale-wording scan; product build/tests not applicable.
- 2026-06-07: User clarified the preferred folder model: use simple `%LOCALAPPDATA%/OpenCodeAvalonia/<install-id>/` and `%LOCALAPPDATA%/OpenCodeAvalonia/source-dev/` roots, with one intended sidecar identity per environment root and standalone auto-updating OpenCode kept separate.
