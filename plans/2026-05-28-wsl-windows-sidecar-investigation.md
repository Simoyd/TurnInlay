# WSL And Windows Sidecar/Workspace Investigation

Date: 2026-05-28

## Status

Investigation and max-confidence review complete. This file is a research and option-tracking record, not an accepted implementation decision.

Current recommendation: treat Windows and WSL as separate execution environments. A mixed Windows+WSL SampleHost should not start one sidecar per pane, but it likely needs one shared sidecar/server per active execution environment, for example one Windows sidecar for Windows workspaces and one WSL sidecar/server for a chosen WSL distro. Workspace target/path selection must be overridable at the pane level. First-class built-in WSL launch would require new product/runtime seams; near-term manual WSL use should default to an explicit external `ServerEndpoint` exploration, but that path still needs a target-aware server-path seam before a Windows host can safely send WSL Linux paths, and it has auth, provenance, and shared-manager limitations today.

## Questions Being Answered

1. What would be needed for a toggle that can run the sidecar and workspaces in WSL?
2. If one SampleHost needs both WSL and Windows agents, do we start two sidecars?
3. Is mixed Windows+WSL possible with the current architecture?
4. What does OpenCode Desktop do?
5. What patterns do other ADEs use for WSL/local/remote execution?
6. What are plausible implementation options and risks for OpenCodeAvalonia?

## Current Repo Evidence

### Current runtime configuration has no execution target

`OpenCodeRuntimeConfiguration` currently carries `WorkspacePath`, optional `ServerEndpoint`, host/port/pure mode, preferred model/agent, and session options, but no target environment or path-mapping field (`src/OpenCodeAvalonia.Core/OpenCodeContracts.cs:6-29`).

Implication: a WSL toggle cannot be represented safely today without either overloading `WorkspacePath`/`ServerEndpoint` or adding a new target model.

### Built-in sidecar selection is host-process/current-RID based

Current docs and decisions lock first-RC built-in startup to the repo-selected custom current-RID sidecar (`docs/architecture/current-state.md:33-42`, `docs/decisions/2026-04-28-first-rc-current-rid-sidecar-scope.md:15-36`). The resolver path is current-process/RID oriented; official OpenCode sidecars, old caches, ambient `PATH`, arbitrary suffixes, and dynamic sidecar negotiation remain rejected fallbacks (`docs/reference/compatibility-versioning.md:39-48`).

Implication: a Windows-running Avalonia host cannot simply flip a boolean and launch a Linux/WSL sidecar through the current built-in resolver. Supporting that as a built-in path means explicitly expanding sidecar acquisition/provenance to a Linux target reached from a Windows process, or keeping WSL on the advanced external-server route.

### Built-in shared leasing already handles multiple workspaces per sidecar

`OpenCodeSharedSidecarLeaseManager` acquires a launch, keys compatible leases by launch options/selected sidecar identity/environment fingerprint, and keeps per-workspace state inside one process (`src/OpenCodeAvalonia.Runtime/OpenCodeSharedSidecarLeaseManager.cs:120-176`, `270-348`, `364-413`). The accepted shared-topology decision says multiple compatible controls should use one runtime-owned app/process sidecar, not one sidecar per control (`docs/decisions/2026-05-03-shared-app-process-sidecar-topology.md:15-35`).

Implication: if WSL support is first-class, the lease key needs to distinguish execution environment, but the target topology remains one shared sidecar per compatible environment/key, not per pane/control.

### Workspace routing is HTTP-header based

Runtime HTTP clients add `x-opencode-directory` from the normalized workspace path (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.Transport.cs:11-22`). OpenCode's JS SDK and current server docs/source also show `x-opencode-directory` as the request-scoped directory/workspace selection mechanism.

Implication: a WSL target must send the WSL-side path in the header, not the Windows display path, and must compare incoming events/catalog/session metadata using the WSL-side workspace identity.

### Path identity currently covers Windows mapped-drive/UNC, not WSL mappings

`OpenCodeWorkspaceIdentityComparer` normalizes paths and can treat a Windows mapped drive and resolved UNC root as equivalent when running on Windows (`src/OpenCodeAvalonia.Runtime/OpenCodeWorkspaceIdentityComparer.cs:7-63`). It does not model `C:\...` vs `/mnt/c/...`, `\\wsl.localhost\Distro\...` vs `/home/...`, or `{target,distro,path}` identity.

Implication: WSL support needs a remote/workspace identity model. It should not silently equate Windows and WSL paths by string normalization.

### Advanced ServerEndpoint is the existing external-server escape hatch

`OpenCodeRuntimeSession.InitializeAsync(...)` bypasses the built-in shared lease if `ServerEndpoint` is present and otherwise acquires the built-in lease (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:368-391`). The security decision explicitly says advanced `ServerEndpoint` is a host-owned external-server trust boundary with only URI-shape validation, not public auth settings or built-in lease/provenance management (`docs/decisions/2026-05-04-sidecar-startup-connection-security.md:23-24`, `38-47`).

Implication: manual WSL server connection is the narrowest current exploration path, but it does not preserve all built-in guarantees.

### Zellij SampleHost persists paths, not execution targets

The SampleHost shell state stores tab workspace paths, pane workspace overrides, existing session ids, model/run-target metadata, and layout state, but no environment target (`samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleShellState.cs:37-58`). Pane runtime configuration always sets `ServerEndpoint = null` and only passes the selected workspace path (`samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:1634-1647`). Workspace validation uses host-process `Path.GetFullPath`/`Directory.Exists` semantics (`samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs:1603-1624`, `3293-3320` per local audit).

Implication: mixed Windows+WSL recovery would currently risk rebinding saved sessions to the wrong sidecar/environment. SampleHost would need to persist target identity with each workspace/pane/session binding.

## OpenCode Desktop Findings

Primary sources reviewed:

- OpenCode WSL docs: <https://opencode.ai/docs/windows-wsl>
- OpenCode server docs: <https://opencode.ai/docs/server>
- Desktop server source: <https://raw.githubusercontent.com/anomalyco/opencode/dev/packages/desktop/src/main/server.ts>
- Desktop main source: <https://raw.githubusercontent.com/anomalyco/opencode/dev/packages/desktop/src/main/index.ts>
- Desktop WSL/path helper source: <https://raw.githubusercontent.com/anomalyco/opencode/dev/packages/desktop/src/main/apps.ts>
- Desktop renderer/platform source: <https://raw.githubusercontent.com/anomalyco/opencode/dev/packages/desktop/src/renderer/index.tsx>
- App server-context source: <https://raw.githubusercontent.com/anomalyco/opencode/dev/packages/app/src/context/server.tsx>
- SDK client source: <https://raw.githubusercontent.com/anomalyco/opencode/dev/packages/sdk/js/src/v2/client.ts>
- Serve command source: <https://raw.githubusercontent.com/anomalyco/opencode/dev/packages/opencode/src/cli/cmd/serve.ts>
- Workspace-routing middleware source: <https://raw.githubusercontent.com/anomalyco/opencode/dev/packages/opencode/src/server/routes/instance/httpapi/middleware/workspace-routing.ts>

Findings:

- OpenCode's WSL documentation recommends running OpenCode in WSL for Windows users. For Desktop+WSL, it says to start `opencode serve --hostname 0.0.0.0 --port 4096` inside WSL and connect Desktop to `http://localhost:4096`; if localhost forwarding fails, use the WSL IP. It cautions that `OPENCODE_SERVER_PASSWORD` should be set when binding to `0.0.0.0`.
- OpenCode server defaults to `127.0.0.1:4096`, supports `--hostname`/`--port`, and uses `OPENCODE_SERVER_PASSWORD`/`OPENCODE_SERVER_USERNAME` for Basic auth.
- Desktop's local sidecar path spawns an Electron utility process on loopback with generated auth and a random/configured port, then passes the sidecar URL/credentials into the app.
- Desktop source has a persisted `wslEnabled` setting and WSL path conversion helpers using `wslpath`; the renderer uses those helpers for picker results and for opening paths on Windows when WSL mode is enabled.
- The app-side server model supports arbitrary HTTP servers and has a `ServerConnection.Sidecar` union with `variant: "base"` and `variant: "wsl"`, but this investigation did not find source proof that the current Desktop auto-spawns a WSL sidecar. The documented route remains manual WSL `opencode serve` plus Desktop connection.
- OpenCode server itself is multi-workspace-per-server: the SDK sends `x-opencode-directory`, the `serve` command notes that instances are loaded per request by directory header, and workspace-routing middleware plans local or remote workspace routing per request.

Implication for OpenCodeAvalonia: OpenCode Desktop supports a one-server-many-workspaces topology and WSL path affordances, but the primary documented WSL story is explicit server selection/connection. That argues against a hidden WSL fallback and toward explicit target/server UX.

## Other ADE Pattern Findings

Primary sources reviewed:

- VS Code Remote WSL: <https://code.visualstudio.com/docs/remote/wsl>
- VS Code remote extension architecture: <https://code.visualstudio.com/api/advanced-topics/remote-extensions>
- Visual Studio .NET WSL debugging: <https://learn.microsoft.com/en-us/visualstudio/debugger/debug-dotnet-core-in-wsl-2?view=vs-2022>
- JetBrains WSL support: <https://www.jetbrains.com/help/idea/how-to-use-wsl-development-environment-in-product.html>
- JetBrains Gateway remote/WSL backend: <https://www.jetbrains.com/help/idea/remote-development-a.html>
- Claude Code setup: <https://code.claude.com/docs/en/setup.md>
- Claude Desktop Code tab: <https://code.claude.com/docs/en/desktop.md>

Observed design patterns:

1. **Backend/process locality follows the workspace.** VS Code installs/runs VS Code Server and workspace extensions in WSL; JetBrains runs/debugs WSL projects in WSL or runs a backend IDE in WSL/Gateway; Claude Code says to install/launch inside WSL when using WSL. Agent shell/file operations should run where the workspace lives.
2. **UI/client operations remain local.** VS Code distinguishes UI extensions from workspace extensions and routes clipboard/open-external behavior client-side. JetBrains and Claude Desktop similarly keep UI shell on the local client while backend work runs in the target environment.
3. **Identity is not just a path string.** Mature tools model remote identity as a URI/authority/profile: `vscode-remote://wsl+Ubuntu/...`, `code --remote wsl+Ubuntu /path`, `\\wsl.localhost\Ubuntu\...`, Visual Studio `distributionName`, JetBrains Gateway provider/project, or Claude environment selection.
4. **Switching is explicit.** VS Code exposes WSL status plus `Connect/Reopen in WSL/Reopen in Windows`; Visual Studio uses launch profiles and `distributionName`; JetBrains uses run targets or Gateway providers; Claude Desktop has an Environment selector (`Local`, `Remote`, `SSH`).
5. **Profiles beat global toggles.** The environment choice is per workspace/session/profile, not a single global app flag, because mixed local/remote work is normal.
6. **Path equivalence is avoided or explicit.** Tools do not silently treat `C:\repo`, `/mnt/c/repo`, `\\wsl.localhost\Distro\home\repo`, and `/home/repo` as the same workspace. They reopen, copy/sync, or bind a session to one environment authority.

Implication for OpenCodeAvalonia: model execution target as per workspace/session state and show it visibly. Do not make a hidden global "WSL mode" that changes the meaning of every path and recovered session.

## Answer: Do We Start Two Sidecars?

For a host with both Windows and WSL agents at the same time, the likely answer is **yes, at least two sidecars/servers**, but **not one sidecar per agent/pane**.

Recommended mental model:

- Windows workspaces share one compatible Windows built-in custom sidecar lease.
- WSL workspaces in the same WSL distro share one compatible WSL sidecar/server lease.
- A different WSL distro is a different authority and likely needs a separate sidecar/server.
- Future SSH/container/cloud targets would follow the same shape: one target-specific backend/server per compatible target lease, many sessions/workspaces behind request-scoped workspace routing.

Why one sidecar cannot safely serve both:

- Shell commands, file operations, Git, LSP/tooling, config, provider session data, and OpenCode session storage need to run in the workspace environment.
- A Windows sidecar receiving `/mnt/c/...` or `/home/...` paths cannot execute Linux tooling as WSL; a WSL sidecar receiving `C:\...` paths cannot use Windows tooling correctly.
- Event/catalog/session filtering depends on directory identity. Mixing Windows and WSL path dialects in one process without an explicit environment authority risks false matches, dropped events, or leakage.

Is it possible? Architecturally yes. Current OpenCode routing and OpenCodeAvalonia's shared lease manager already support many sessions/workspaces per server. The missing pieces are environment-aware launch/connection, target-aware path identity, target-aware persistence/recovery, and validation.

## Option A: Manual External WSL Server First

Shape:

- User starts `opencode serve` inside WSL, preferably with explicit password if bound beyond loopback.
- SampleHost lets a workspace/pane choose a WSL execution target, explicit external endpoint, and WSL Linux server path.
- `OpenCodeRuntimeConfiguration.ServerEndpoint` is used to connect.
- SampleHost persists target identity plus sanitized endpoint URL and workspace paths with pane/session state; do not persist secrets.

Pros:

- Smallest product change if kept sample/advanced-only.
- Matches OpenCode WSL docs.
- Avoids trying to package/prove Linux custom sidecar launch from a Windows host immediately.
- Useful for manual experimentation.

Cons/gaps:

- Current `ServerEndpoint` has no public auth/credential header support, while OpenCode WSL docs recommend `OPENCODE_SERVER_PASSWORD` for `0.0.0.0`.
- Advanced endpoint bypasses built-in shared lease/provenance/generated-auth/manager-owned global-event behavior.
- It does not prove repo-selected custom sidecar identity unless the user manually provides the correct fork artifact/server.
- It pushes lifecycle, security, and cleanup onto the operator/host.
- It may not satisfy first-RC runtime support claims.
- It is not purely sample-only if the host is Windows and the server path is Linux: current runtime path normalization is host-OS based before `x-opencode-directory`, so a target-aware `ServerPath` seam is likely needed even for manual WSL.

Use when:

- We want a quick manual smoke path and UX exploration without claiming first-class built-in WSL support.

Minimum follow-up before implementation:

- Decide whether to add a constrained advanced endpoint credential/header model or require unauthenticated localhost-only WSL server during manual experiments.
- Decide whether SampleHost may persist endpoint URLs, and how to avoid persisting secrets.
- Add or prove a target-aware server-path path through runtime configuration before sending WSL Linux paths from a Windows host.

## Option B: First-Class Managed WSL Sidecar Target

Shape:

- Add an execution target model, likely separate from raw `WorkspacePath`:
  - `LocalCurrentRid` / `WindowsLocal`
  - `WslDistro` with distro name/id
  - later target kinds such as `Ssh` or `Container` only when promoted; external HTTP remains a connection mode, not a target kind
- Add workspace references with both display/client path and target/server path, for example `{ kind: Wsl, authority: Ubuntu, serverPath: /home/operator/repo, displayPath: \\wsl.localhost\Ubuntu\home\operator\repo }`.
- Add a WSL sidecar process factory that launches the validated Linux custom sidecar inside a selected distro, captures the listening endpoint, applies generated Basic auth, and participates in the shared lease manager.
- Add target identity to lease keys so Windows and WSL sidecars can coexist in one process without racing or being treated as compatible.
- Add target-aware path conversion and event/session/catalog workspace matching.

Pros:

- Preserves the normal black-box built-in runtime model and generated-auth/shared-manager posture.
- Lets one SampleHost show Windows and WSL panes concurrently.
- Generalizes to SSH/container later without baking WSL into every control surface.
- Better matches VS Code/JetBrains/Claude environment-locality patterns.

Cons/gaps:

- Substantial product/runtime work.
- Conflicts with first-RC current-RID-only sidecar scope unless explicitly promoted beyond RC or scoped as post-RC.
- Requires a Linux custom sidecar artifact in WSL, plus provenance/version/hash validation for that target.
- Process management from Windows via `wsl.exe` needs careful stop/kill semantics; killing `wsl.exe` may not reliably kill the Linux child process tree without a wrapper/trap or explicit server stop path.
- Networking is nontrivial: localhost forwarding, WSL IP fallback, port allocation, endpoint reporting, and loopback validation all need proof.

Use when:

- We want supported mixed Windows+WSL agents in one host with current built-in guarantees.

Minimum follow-up before implementation:

- Explicit product decision to expand beyond first-RC current-RID-only built-in sidecar scope or defer until post-RC.
- Decide Linux sidecar artifact source and validation policy.
- Decide whether WSL launch is product `src/` runtime or sample-owned external helper. If normal built-in support is claimed, it belongs under `src/OpenCodeAvalonia.Runtime`, not sample-only code.

## Option C: Server/Environment Registry In SampleHost, Product Contract Later

Shape:

- SampleHost grows a host-owned environment registry: `Local Windows`, manual `WSL: Ubuntu endpoint`, future `SSH`.
- Each pane/workspace selects one environment and stores exact target/path/session binding.
- Product `src/` only changes when a concrete reusable runtime gap is proven, such as endpoint auth or target-aware workspace identity.

Pros:

- Keeps reusable control boundary intact while exploring host UX.
- Lets us learn from real WSL use before committing public contracts.
- Aligns with repo rule that host apps own shell/workspace identity.

Cons/gaps:

- The sample may need enough path/endpoint plumbing that a reusable seam becomes unavoidable.
- Risk of sample-only workaround if runtime gaps are hidden instead of raised.
- Still needs careful docs so it is not confused with supported product sidecar acquisition.

Use when:

- We want exploration and a possible prototype while preserving current product policy.

## Option D: Single Cross-Environment Sidecar

Shape:

- Try to make one Windows or WSL sidecar service both Windows and WSL paths through path conversion.

Recommendation: reject for now.

Reasons:

- Violates backend locality: shell/tool/file operations would run in the wrong OS for one side.
- Makes workspace identity ambiguous.
- Encourages silent `C:\...` ↔ `/mnt/c/...` equivalence and session recovery mistakes.
- Does not match OpenCode docs or mature ADE patterns.

## Recommended Implementation Direction

### Follow-Up UX Stance From 2026-05-28 Discussion

The likely SampleHost UX should choose the execution environment at the same time the user chooses or changes a workspace. This should not be a hidden global application toggle.

Recommended workspace selection model:

- The Add Workspace / Change Workspace / pane workspace dialog starts with an explicit environment choice: `Windows` or `WSL`.
- For `WSL`, the dialog should choose a WSL distro/authority. If there is only one available distro, the UI may preselect it, but the persisted state should still record the distro explicitly.
- "WSL machine" should initially mean WSL distribution, for example `Ubuntu` or `Debian`. Different distros have different filesystems, installed tools, OpenCode config/session state, process lifetimes, and sidecar leases, so they must not be collapsed into one generic WSL bucket.
- Workspace identity should persist at least `{ targetKind, distroOrAuthority, serverPath, displayPath }`; the path alone is insufficient.
- The active target should be visible in workspace/pane chrome, for example `Windows · C:\repo` or `WSL: Ubuntu · /home/operator/repo`.

Target-aware browsing shape:

- Windows workspace target uses the existing Avalonia/OS folder picker and stores a Windows path.
- WSL workspace target should not reuse the normal Windows picker naively, because the sidecar needs the Linux path in `x-opencode-directory`, not a Windows display path.
- A pragmatic first WSL picker can be: distro dropdown + Linux path textbox + `Home` helper + validation by running a WSL-side directory existence check. Recent paths are useful for both Windows and WSL, but are explicitly deferred to a separate later slice.
- Do not canonicalize `\\wsl.localhost\<distro>\...` UNC paths into Linux server paths in this slice. If the user supplies a UNC path through the Windows workspace flow, treat that as a Windows-target workspace path. Running the Windows sidecar against a UNC workspace is acceptable as Windows-environment execution, subject to the existing Windows path behavior and validation.
- Selecting a Windows-mounted path for WSL execution should be explicit and warned. If allowed, the user should provide or accept the Linux path dialect, for example `/mnt/<drive>/...`, and the UI should label it as a mounted-Windows-filesystem workspace; do not silently treat it as the same workspace as the Windows target.

Locked UX direction: workspace-level target/path remains the default, but pane-level workspace target/path override is required. The SampleHost already has pane-level workspace override semantics; WSL support should extend that concept so an individual pane can intentionally run against a different Windows/WSL target and path than its owning workspace tab. The pane chrome must make the effective target/path visible so mixed panes are not mistaken for inherited workspace execution.

Existing SampleHost entry points are sufficient for the first UX slice. Workspace-level changes already live in the workspace tab right-click/context menu, and pane-level changes already live in the pane/session menu. Do not add new pane chrome or duplicate workspace controls for WSL. Instead, make the existing workspace display text in those two places target-aware, including the WSL distro when applicable, for example `Windows · C:\repo`, `Windows · \\wsl.localhost\Ubuntu\home\operator\repo`, or `WSL: Ubuntu · /home/operator/repo`.

### Phase 0: Confirm target model and support tier

Decision needed before code:

- Is first-class WSL built-in support current scope, or is this an exploratory/manual SampleHost feature?
- Are we willing to expand beyond first-RC current-RID-only sidecar scope?
- Is the first user value "connect to manually started WSL OpenCode server" or "SampleHost launches/manages WSL sidecar"?

Preferred answer unless explicitly promoted otherwise:

- Keep first-RC built-in sidecar scope unchanged.
- Start with a documented SampleHost investigation/prototype around explicit target/server selection.
- Promote reusable runtime changes only when needed: target identity, endpoint auth, path mapping, and eventually managed WSL launch.

Max-confidence defaults after review:

- Treat `ExternalHttp` as a connection/acquisition mode, not as the execution target. A manual WSL server is still target `WSL: <distro>` using an external endpoint.
- Default legacy path-only SampleHost shell state to the current local/Windows target; never infer WSL from path text.
- Do not support password-protected external WSL servers until a narrow auth contract is accepted. If no auth contract is accepted, keep manual experiments loopback-only and clearly operator-owned.
- Scope model/catalog/defaults, exact-session recovery, snapshots/autosave, and path comparisons by target identity before claiming mixed Windows+WSL recovery.
- For open/reveal of WSL paths, fail closed or show/copy the target path until a host-owned display/open route is explicitly designed.

### Phase 1: Model environment identity explicitly

Do not add a global `UseWsl` boolean. Add per-workspace/per-pane target identity. Keep execution target separate from connection/acquisition mode.

Candidate data shape:

```text
OpenCodeWorkspaceTarget
  Kind: LocalCurrentRid | WslDistro
  Authority: null | distro name
  DisplayName: "Windows" | "WSL: Ubuntu"

OpenCodeWorkspaceConnection
  Kind: BuiltInManaged | ExternalHttp
  Endpoint: null | sanitized endpoint URL without userinfo/query/fragment

OpenCodeWorkspaceReference
  Target: OpenCodeWorkspaceTarget
  Connection: OpenCodeWorkspaceConnection
  ServerPath: path dialect used in x-opencode-directory
  DisplayPath: path shown to the host/user
  LocalBrowsePath: optional path usable by Avalonia/Windows picker
```

Future SSH/container/cloud targets can follow the same shape later, but should not be added as public/current values before they are needed.

Persistence keys should include target identity plus server path. Snapshot/autosave/session recovery should not hash or restore by path alone.

### Phase 2: Add visible SampleHost affordances

Possible UI affordances:

- Environment picker on Add Workspace / Change Workspace / pane workspace dialog.
- Existing workspace display text in the workspace tab context menu and pane/session menu includes the target/distro, for example `Windows · C:\repo` or `WSL: Ubuntu · /home/operator/repo`.
- Explicit commands: `Open in WSL...`, `Reopen in Windows...`, not silent conversion.
- Warning when WSL target points to `/mnt/c/...`: allowed for experimentation, but WSL/native filesystem is preferred for performance and tool semantics.
- No recent-path picker in the first slice; track Windows and WSL recent paths as a later separate UX feature.
- No new pane chrome just for WSL; use the existing pane menu and existing workspace display affordances.

### Phase 3: Make runtime seams target-aware

Likely product changes if managed support is promoted:

- Add a runtime-owned target/launcher abstraction behind `OpenCodeRuntimeConfiguration` or an internal derived launch plan.
- Add target identity to `OpenCodeSidecarLeaseKey`.
- Add a path mapper before `x-opencode-directory` and before event/catalog/session workspace comparisons.
- Add target-aware `OpenCodeWorkspaceIdentityComparer` semantics keyed by environment authority.
- Ensure `OpenCodeRuntimeBootstrapCache`, snapshot/autosave hashes, catalog invalidation, and existing-session attach checks are target-aware.
- Make external-open/file-open host bridge requests carry target/display/server path metadata so Windows hosts can route opens appropriately; any later Linux-path-to-Windows-display mapping must stay a host display/open concern, not a workspace-target conversion rule.

### Phase 4: Managed WSL launch/proof, if promoted

Candidate launch strategy:

- Windows host enumerates WSL distros (`wsl.exe --list --quiet`) for UI selection.
- A WSL launcher resolves a validated Linux custom sidecar inside that distro.
- It starts a wrapper command in WSL with generated auth, selected port, and controlled environment.
- It captures the listening endpoint and maps it to a Windows-reachable endpoint.
- It stops via explicit process/wrapper control and validates no orphaned server remains.

Validation needed:

- Windows sidecar and WSL sidecar can run concurrently in one SampleHost.
- Multiple WSL panes in the same distro share one WSL server/lease.
- Windows panes still share the Windows server/lease.
- Cross-target events/catalog/session rows never leak.
- Existing session recovery fails closed when target/path mismatch.
- Wrong auth returns fail closed.
- WSL process stop actually tears down the server.
- Linux custom sidecar provenance/version/RID proof is recorded.

## Security And Trust Boundary Notes

- Built-in local sidecars are currently loopback-only with generated Basic auth. Preserve this for local Windows and any managed WSL target unless explicitly changed.
- Manual external WSL `opencode serve --hostname 0.0.0.0` must be treated as network-exposed unless proven otherwise. OpenCode docs require `OPENCODE_SERVER_PASSWORD` for that mode.
- Current `ServerEndpoint` lacks public credential storage/headers by design. Adding auth for external endpoints is a product/security decision, not a sample-only convenience.
- Do not persist generated sidecar credentials or provider credentials in shell state.
- Do not use WSL support to reintroduce official/ambient sidecar fallback for built-in support.

## Concerns To Carry Forward

These concerns are not blockers to continuing design discussion, but must stay visible before implementation planning:

- **Managed WSL sidecar is more than UX.** Launching/stopping a WSL sidecar from a Windows host needs deliberate process cleanup, auth handoff, port selection, endpoint mapping, and orphan-process handling.
- **External endpoint auth is unresolved.** OpenCode's documented WSL `serve --hostname 0.0.0.0` route should use `OPENCODE_SERVER_PASSWORD`, while current `OpenCodeRuntimeConfiguration.ServerEndpoint` has no public credential/header contract.
- **Session recovery must be target-aware.** Persisted `ExistingSessionId` bindings must never be replayed across different targets such as `Windows` and `WSL: Ubuntu`, even when paths look related or point at the same physical files.
- **Pane overrides must be obvious.** Because pane-level target/path override is required, the existing pane/session menu and workspace display text must make inherited vs overridden target/path unmistakable without adding new pane chrome.
- **Path validation is target-specific.** Windows paths can use host/.NET `Directory.Exists`; WSL paths need WSL-side validation in the selected distro. UNC paths supplied through the Windows flow remain Windows-target paths.
- **UNC is Windows target, not WSL conversion.** The plan intentionally rejects UNC-to-Linux workspace conversion for this slice; this needs tests/docs so a later cleanup does not reintroduce silent conversion.
- **First-class WSL support expands sidecar proof.** Managed WSL built-in support likely requires a repo-selected custom Linux sidecar artifact in the selected WSL environment plus provenance/version/RID validation, not just docs/source evidence.
- **`/mnt/c` under WSL is allowed only deliberately.** A WSL target may use `/mnt/<drive>/...`, but the UI should label/warn it as mounted Windows filesystem execution because performance and tool behavior differ from native WSL filesystem paths.
- **File open/reveal needs target metadata.** Runtime/host open requests involving WSL paths need enough target/display/server path metadata for the host to choose an appropriate display/open route; this is not a reason to convert workspace identity silently.
- **Implementation route remains undecided.** The next decision is still manual external WSL server first vs managed WSL sidecar launch; do not start coding as if that choice is settled.

## Max-Confidence Review Synthesis

Review lanes used: six read-only `investigate` lanes covering product/scope, runtime contracts, security/lifecycle, SampleHost UX/state, path semantics, and validation/handoff readiness.

Synthesized material findings:

- Conservative default is Option C / manual external WSL exploration first. Managed WSL launch remains a separate product decision because it expands current-RID sidecar scope and proof requirements.
- Manual external WSL is the smallest lifecycle/acquisition change, but not necessarily a pure SampleHost-only change: a Windows host cannot safely hand a Linux `/home/...` path through the current host-normalized `WorkspacePath` path without a target-aware `ServerPath` seam.
- `ExternalHttp` must not become a target identity. Execution target (`Windows`, `WSL: Ubuntu`) and connection/acquisition mode (`BuiltInManaged`, `ExternalHttp`) need separate fields.
- Session recovery, pane override matching, model/catalog/default selection, snapshots/autosave, event relevance, and file open/reveal behavior must use target-aware identity before mixed Windows+WSL support is claimed.
- Endpoint auth should be narrow and explicit if added. Prefer Basic auth for OpenCode external servers; avoid arbitrary headers, URL userinfo, query-token persistence, and shell-state secret storage.
- A non-loopback WSL HTTP endpoint is a network-exposed, operator-owned trust boundary unless managed launch/generated auth is implemented and proven. `0.0.0.0` is a bind address, not a client endpoint.
- Legacy path-only shell state should load as local/current target and drop or fail closed on exact-session bindings when target/path no longer match.

## Human Decisions Before Implementation

1. **Support tier:** choose manual external WSL server first, or promote managed WSL sidecar launch. Recommended default: manual external first; managed WSL is post-RC unless explicitly promoted.
2. **External endpoint auth:** choose whether the manual WSL slice supports password-protected external OpenCode servers. Recommended default without a security decision: unauthenticated loopback-only experiments; no persisted secrets.
3. **Supported-claim boundary:** decide whether manual official/user-started OpenCode WSL is only a non-product SampleHost experiment, or whether any WSL support claim must use the repo-selected custom Linux sidecar artifact with provenance proof. Recommended default: manual official/user-started server is experimental only.
4. **Managed proof environment, if promoted:** identify the Windows host + WSL distro + repo-selected Linux custom sidecar artifact/provenance route before claiming first-class managed WSL support.

Defaulted follow-up questions after review:

- Multi-distro should be modeled by authority/distro from the start, even if the first UI can preselect the only installed distro.
- Windows paths selected for WSL execution should not be converted silently; allow `/mnt/<drive>/...` only as an explicit WSL server path with warning.
- WSL file open/reveal should fail closed or expose/copy the target path until a host/editor-specific display route is selected.

## Done Ledger

- [x] Created exclusive task worktree `ai/wsl-windows-sidecar-investigation` at `/home/operator/source/repos/worktrees/OpenCodeAvalonia-wsl-windows-sidecar`.
- [x] Audited current runtime sidecar/shared lease/session/workspace path seams.
- [x] Audited Zellij SampleHost runtime configuration and shell-state assumptions.
- [x] Researched OpenCode WSL/server/Desktop/app source and docs.
- [x] Researched comparable ADE WSL/local/remote patterns.
- [x] Captured initial options and recommendation in this Markdown investigation record.
- [x] Recorded follow-up UX stance: choose Windows/WSL target during workspace selection, make WSL distro explicit, and make browsing target-aware.
- [x] Locked follow-up stance: defer recent paths, treat UNC input as Windows-target rather than converting to WSL, and require pane-level target/path overrides.
- [x] Locked follow-up stance: reuse existing workspace tab context menu and pane/session menu entry points; make their existing workspace displays include target/distro instead of adding new pane chrome.
- [x] Added carry-forward concerns for sidecar lifecycle/auth/proof, target-aware recovery/path validation, pane override display, UNC handling, `/mnt/c` warnings, file-open metadata, and the unresolved manual-vs-managed implementation route.
- [x] Ran max-confidence review with six read-only investigate lanes and recorded synthesized defaults, human decisions, blockers, and implementation handoff notes.

Read-only investigation lanes used as evidence:

- Local sidecar/workspace audit: `session-id-0736`.
- OpenCode Desktop/WSL topology research: `session-id-0735`.
- ADE WSL/local/remote pattern research: `session-id-0734`.
- Max-confidence product/scope review: `session-id-0729`.
- Max-confidence runtime/contracts review: `session-id-0728`.
- Max-confidence security/lifecycle review: `session-id-0727`.
- Max-confidence SampleHost UX/state review: `session-id-0726`.
- Max-confidence path semantics review: `session-id-0725`.
- Max-confidence validation/handoff review: `session-id-0724`.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Product decision: manual external WSL server vs managed WSL sidecar | Open | Required before implementation beyond docs/prototype planning. |
| Product decision: first-RC scope expansion | Open | Current docs keep first RC current-RID-only; managed WSL launch would expand this unless deferred. |
| Live Windows+WSL proof environment | Blocked/not run | No UI launch, WSL sidecar launch, or live Windows smoke was run in this investigation. |
| Linux custom sidecar artifact/provenance from Windows host | Blocked/not run | Needed before claiming managed WSL built-in support. |
| External endpoint auth model | Open | Current advanced endpoint has no public credential/header contract. |
| Runtime target/server path seam | Open implementation prerequisite | Manual external WSL from a Windows host needs a way to preserve the WSL Linux server path through `x-opencode-directory` instead of host-normalizing it as a local path. |
| Bypasses used | None | Research only; no sidecar/runtime proof was substituted for implementation validation. |

## Validation Notes

This is a docs/research change only. Product build/tests and runtime sidecar proof are not applicable until code/runtime behavior changes. Docs-only validation should check whitespace, conflict markers, and stale wording before handoff.

Future implementation validation should be option-split:

- SampleHost-only state/UX changes: focused Zellij SampleHost tests plus the normal fast suite.
- Runtime/contract path or target identity changes: focused runtime/control tests plus the normal fast suite.
- Managed WSL sidecar claims: live Windows+WSL proof against the repo-selected Linux custom sidecar artifact, including provenance/version/RID proof, concurrent Windows+WSL sidecars, target-aware event/session isolation, wrong-auth fail-closed behavior, and process cleanup proof.
- Manual external WSL route: source tests can prove state/path/auth handling, but any user-facing support claim still needs manual/live WSL server smoke or must be labeled experimental/operator-owned.
