# WSL And Windows Sidecar/Workspace Investigation

Date: 2026-05-28

## Status

Investigation, max-confidence review, and conservative manual external WSL implementation slice complete. This file remains the option-tracking and handoff record; it does not accept first-class managed WSL sidecar launch or expand the first-RC current-RID built-in sidecar scope.

2026-06-01 Controls follow-up: investigating and fixing recurring headless fast-suite failure in `OpenCodeControlTests.RichMarkdownLinkCtrlClickRoutesThroughExternalOpenEventAndHostBridgeExactlyOnce` without weakening managed WSL external-open suppression or URL default-open behavior.

Current recommendation: treat Windows and WSL as separate execution environments. A mixed Windows+WSL SampleHost should not start one sidecar per pane, but it likely needs one shared sidecar/server per active execution environment, for example one Windows sidecar for Windows workspaces and one manually supplied WSL external server for a chosen WSL distro in this slice. Workspace target/path selection is overridable at the pane level. First-class built-in WSL launch would require new product/runtime seams beyond this slice. Near-term manual WSL use is implemented as explicit external `ServerEndpoint` plus `ServerWorkspacePath` exploration; it still has auth, provenance, lifecycle, and shared-manager limitations and remains operator-owned.

## Questions Being Answered

1. What would be needed for a toggle that can run the sidecar and workspaces in WSL?
2. If one SampleHost needs both WSL and Windows agents, do we start two sidecars?
3. Is mixed Windows+WSL possible with the current architecture?
4. What does OpenCode Desktop do?
5. What patterns do other ADEs use for WSL/local/remote execution?
6. What are plausible implementation options and risks for OpenCodeAvalonia?

## Current Repo Evidence

### Current runtime configuration has no execution target

`OpenCodeRuntimeConfiguration` now carries `WorkspacePath`, optional `ServerEndpoint`, optional external-endpoint-only `ServerWorkspacePath`, host/port/pure mode, preferred model/agent, and session options (`src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`). It still has no first-class execution target model or managed WSL launcher.

Implication: a WSL toggle still cannot be represented as supported built-in launch. The manual external slice can preserve a WSL Linux server path for `x-opencode-directory` and exact external session/catalog matching without overloading local `WorkspacePath` semantics.

### Built-in sidecar selection is host-process/current-RID based

Current docs and decisions lock first-RC built-in startup to the repo-selected custom current-RID sidecar (`docs/architecture/current-state.md:33-42`, `docs/decisions/2026-04-28-first-rc-current-rid-sidecar-scope.md:15-36`). The resolver path is current-process/RID oriented; official OpenCode sidecars, old caches, ambient `PATH`, arbitrary suffixes, and dynamic sidecar negotiation remain rejected fallbacks (`docs/reference/compatibility-versioning.md:39-48`).

Implication: a Windows-running Avalonia host cannot simply flip a boolean and launch a Linux/WSL sidecar through the current built-in resolver. Supporting that as a built-in path means explicitly expanding sidecar acquisition/provenance to a Linux target reached from a Windows process, or keeping WSL on the advanced external-server route.

### Built-in shared leasing already handles multiple workspaces per sidecar

`OpenCodeSharedSidecarLeaseManager` acquires a launch, keys compatible leases by launch options/selected sidecar identity/environment fingerprint, and keeps per-workspace state inside one process (`src/OpenCodeAvalonia.Runtime/OpenCodeSharedSidecarLeaseManager.cs:120-176`, `270-348`, `364-413`). The accepted shared-topology decision says multiple compatible controls should use one runtime-owned app/process sidecar, not one sidecar per control (`docs/decisions/2026-05-03-shared-app-process-sidecar-topology.md:15-35`).

Implication: if WSL support is first-class, the lease key needs to distinguish execution environment, but the target topology remains one shared sidecar per compatible environment/key, not per pane/control.

### Workspace routing is HTTP-header based

Runtime HTTP clients add `x-opencode-directory` from the built-in normalized workspace path, or from `ServerWorkspacePath` for advanced external endpoints when supplied (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.Transport.cs`). OpenCode's JS SDK and current server docs/source also show `x-opencode-directory` as the request-scoped directory/workspace selection mechanism.

Implication: a WSL target must send the WSL-side path in the header, not the Windows display path, and must compare incoming events/catalog/session metadata using the WSL-side workspace identity.

### Path identity currently covers Windows mapped-drive/UNC, not WSL mappings

`OpenCodeWorkspaceIdentityComparer` normalizes paths and can treat a Windows mapped drive and resolved UNC root as equivalent when running on Windows (`src/OpenCodeAvalonia.Runtime/OpenCodeWorkspaceIdentityComparer.cs:7-63`). Advanced external endpoints with `ServerWorkspacePath` use exact server-path matching instead of host path equivalence. The runtime still does not model `C:\...` vs `/mnt/c/...`, `\\wsl.localhost\Distro\...` vs `/home/...`, or reusable `{target,distro,path}` identity.

Implication: WSL support needs a remote/workspace identity model. It should not silently equate Windows and WSL paths by string normalization.

### Advanced ServerEndpoint is the existing external-server escape hatch

`OpenCodeRuntimeSession.InitializeAsync(...)` bypasses the built-in shared lease if `ServerEndpoint` is present and otherwise acquires the built-in lease (`src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs:368-391`). The security decision explicitly says advanced `ServerEndpoint` is a host-owned external-server trust boundary with only URI-shape validation, not public auth settings or built-in lease/provenance management (`docs/decisions/2026-05-04-sidecar-startup-connection-security.md:23-24`, `38-47`).

Implication: manual WSL server connection is the narrowest current exploration path, but it does not preserve all built-in guarantees.

### Zellij SampleHost persists target-aware workspace references for the manual slice

The SampleHost shell state now stores tab workspace target/path references, pane workspace target/path overrides, exact session binding target/path metadata, model/run-target metadata, and layout state. Manual WSL references persist target kind, authority/distro label, sanitized endpoint URL, display path, and server path; legacy path-only state loads as local/current target state. Pane runtime configuration passes `ServerEndpoint` and `ServerWorkspacePath` only for manual external WSL targets.

Implication: exact mixed Windows+WSL recovery now fails closed on target/endpoint/server-path mismatch for the manual external slice. This does not add managed WSL launch, WSL-side directory validation, external endpoint auth, or route-backed orphan recovery.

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

Minimum follow-up before implementation status:

- External endpoint credential/header support was not added; manual experiments remain unauthenticated/operator-owned unless a later security decision accepts a narrow auth contract.
- SampleHost persists sanitized endpoint URLs and does not persist secrets.
- A target-aware external server-path seam was added through `OpenCodeRuntimeConfiguration.ServerWorkspacePath` before sending WSL Linux paths from a Windows host.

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

Persistence keys should include target identity, endpoint identity for external targets, and server path. Snapshot/autosave/session recovery should not hash or restore by path alone.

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
- Existing session recovery fails closed when target/endpoint/path mismatch.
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
- **Managed implementation route remains undecided.** The implemented route is manual external WSL server first. Managed WSL sidecar launch remains a separate product decision; do not start coding managed launch as if that choice is settled.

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

1. **Support tier:** manual external WSL server first was selected for this implementation slice. Managed WSL remains post-RC or separate promotion unless explicitly accepted later.
2. **External endpoint auth:** choose whether the manual WSL slice supports password-protected external OpenCode servers. Recommended default without a security decision: unauthenticated loopback-only experiments; no persisted secrets.
3. **Supported-claim boundary:** manual official/user-started OpenCode WSL remains an experimental/operator-owned SampleHost route. Any first-class managed WSL support claim still needs the repo-selected custom Linux sidecar artifact with provenance proof.
4. **Managed proof environment, if promoted:** identify the Windows host + WSL distro + repo-selected Linux custom sidecar artifact/provenance route before claiming first-class managed WSL support.

Defaulted follow-up questions after review:

- Multi-distro should be modeled by authority/distro from the start, even if the first UI can preselect the only installed distro.
- Windows paths selected for WSL execution should not be converted silently; allow `/mnt/<drive>/...` only as an explicit WSL server path with warning.
- WSL file open/reveal should fail closed or expose/copy the target path until a host/editor-specific display route is selected.

## Dev Branch Compatibility Investigation

Date: 2026-05-29.

Context: local `dev` / `origin/dev` had moved to `1f9820a` with newer work around Windows managed sidecar process containment, runtime terminal-row persistence, queued follow-up UI, code-block gutter fixes, and SampleHost pane runtime persistence. The user warned that latest `dev` may contain active bugs, so this investigation treats it as design signal rather than known-good integration authority.

High-level conclusion:

- The newer `dev` work does **not** change the manual external WSL plan dramatically.
- The conservative WSL decisions remain valid: manual external WSL first, managed WSL launch out of scope, explicit execution target, target-aware server path, target/endpoint/server-path-aware exact recovery, no hidden global WSL toggle, no external endpoint auth/secret persistence.
- The newer work does require careful future integration because it overlaps runtime contracts, runtime persistence identity, SampleHost pane wiring, and docs/tests.
- The main strategic adjustment is not a WSL architecture change: dev's terminal/runtime persistence should respect the same target-aware identity rules introduced here, especially for manual external WSL endpoints.

Two-wave read-only investigation summary:

1. **Phase 1 high-level comparison** reviewed runtime/Core/sidecar contracts, SampleHost state/persistence, and Controls/docs/test surface. It identified five integration risk areas: runtime path/contracts, SampleHost state/persistence, Controls transcript behavior, sidecar containment boundary, and docs/tests.
2. **Phase 2 targeted review** investigated each risk area in more detail. It found the designs are compatible but need deliberate integration work once `dev` stabilizes.

Required future integration preservation checklist:

- Preserve both public contract additions: `OpenCodeRuntimeConfiguration.ServerWorkspacePath` from this branch and `OpenCodeMessageMetadata.CompletedAt` from `dev`.
- Preserve `_requestWorkspacePath` for external endpoint request headers, streaming diagnostics probes, session/catalog/child filtering, and existing-session attach validation.
- Keep `ServerWorkspacePath` fail-closed when supplied without `ServerEndpoint`; do not let WSL server paths enter built-in managed sidecar lease identity.
- Keep manual WSL exact-session restore gated by target kind, non-empty authority/distro, sanitized endpoint URL, and server path; missing binding metadata remains compatible only for legacy local/current-RID state.
- Port dev's pane runtime persistence wiring (`StorageRoot`, `PanePersistenceOptions`, and `ConfigurePanePersistence`) without losing WSL runtime config (`ServerEndpoint`, `ServerWorkspacePath`, `ExistingSessionId`, and disabled autosave restore on exact replay).
- Keep model catalog bootstrap target-aware for manual WSL primary workspaces; do not regress to `ServerEndpoint = null` for WSL targets.
- Preserve dev queued follow-up behavior: visible composer label remains `Send`, queued adornment is projection-only, `CompletedAt` participates in queue completion, and `tool-call(s)` finish reasons remain non-terminal for queued-follow-up purposes.
- Preserve dev code-block gutter/scroll fixes and transcript projection docs/tests.
- Preserve dev Windows managed sidecar process containment for built-in sidecars while keeping advanced external `ServerEndpoint` as a hard bypass; manual WSL external servers remain host/operator-owned.
- Preserve this WSL investigation plan and add dev's new plan/decision records during future docs reconciliation.

Likely future breakage modes if merged naively:

- External WSL server receives a Windows/display path instead of Linux `ServerWorkspacePath` in `x-opencode-directory`.
- `ServerWorkspacePath` is lost or no longer fails closed without `ServerEndpoint`.
- Exact WSL session recovery regresses to path-only or missing-binding replay.
- Runtime terminal-row persistence keys only by display/local path, allowing external WSL endpoint/server-path collisions.
- `CompletedAt` is overwritten or parser support is lost, breaking queued follow-up clearing.
- Dev pane persistence setup is dropped from SampleHost pane wiring.
- Manual external WSL is accidentally treated as a managed sidecar path covered by Windows process containment.
- Docs overclaim managed WSL support or lose the dev containment/queued-follow-up/runtime-persistence truth.

Future validation matrix after integrating stabilized `dev`:

- Hygiene: `git diff --check`, unresolved-conflict check, and conflict-marker scan over changed C#/Markdown/AXAML/project files.
- Build: `dotnet build OpenCodeAvalonia.sln -m:1`.
- Fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`.
- WSL runtime contract tests: external `ServerWorkspacePath` header/matching, root path preservation, all-slash rejection, and built-in fail-closed behavior.
- WSL SampleHost tests: manual WSL target persistence, blank-authority fallback, endpoint/server-path binding mismatch, missing-binding fail-closed behavior, menu/detail display, and pane persistence coexistence.
- Dev runtime/control tests: `CompletedAt`, queued adornment, stable `Send` label, code-block gutter, prompt-scoped terminal-row persistence, and exact-session terminal-row restore.
- Sidecar boundary tests: managed Windows process containment source tests plus external `ServerEndpoint` bypass tests.
- Manual/live WSL external server smoke remains `not run` unless explicitly authorized and available; user-facing WSL support beyond source-tested experimental/manual route still needs live proof.

Integration decisions after merge reconciliation:

- Terminal-row persistence for explicit external targets is keyed by endpoint plus request/server path plus session id, not by display/local path, to avoid cross-target collisions.
- External endpoint auth remains undecided and out of scope.
- Managed WSL built-in sidecar support remains unaccepted and out of scope.

## 2026-05-29 Merge Reconciliation Implementation

Merge target: fetched `origin/dev` at `b1b4901f3c31fb1ce1ad0f21dae8f48835c331bc` and merged it into `ai/wsl-windows-sidecar-investigation` in `/home/operator/source/repos/worktrees/OpenCodeAvalonia-wsl-windows-sidecar`.

Textual conflict encountered:

- `docs/architecture/current-state.md` conflicted between the manual external WSL SampleHost capability wording and latest dev's built-in startup failure UX wording. The resolution preserves both: SampleHost target/path references and manual WSL `ServerWorkspacePath` remain documented, while latest dev's no sample-local built-in reset/retry chrome and modal startup-failure UX also remain documented.

Semantic reconciliation completed:

- `OpenCodeRuntimeConfiguration.ServerWorkspacePath` remains present with fail-closed validation when supplied without `ServerEndpoint`.
- External endpoints still bypass built-in lease acquisition, Windows process containment, and built-in fail-stop latching; built-in paths keep the managed sidecar launcher, containment diagnostics, launch-resolution coalescing, and fail-stop reset API from latest dev.
- `_requestWorkspacePath` remains the server-request path for external endpoints, including `x-opencode-directory`, streaming diagnostics probe setup, session/catalog/child filtering, and attach matching.
- Manual external WSL SampleHost workspace references still require explicit target kind, authority/distro, sanitized endpoint URL, display path, and absolute Linux server path; `/` is preserved and all-slash paths remain rejected.
- Pane runtime persistence from latest dev (`StorageRoot`, `PanePersistenceOptions`, `ConfigurePanePersistence`) remains wired while exact manual WSL session replay stays target/authority/endpoint/server-path gated.
- Runtime terminal prompt-row persistence now keys explicit external endpoints by endpoint plus request/server workspace path plus session id; built-in/local behavior remains keyed by normalized workspace path plus session id.
- SampleHost model catalog bootstrap remains target-aware and passes `ServerEndpoint`/`ServerWorkspacePath` for manual WSL workspaces.
- Latest dev's queued follow-up UI/control behavior, `OpenCodeMessageMetadata.CompletedAt`, code-block rendering fixes, pane/catalog parallel startup, runtime active-run terminal-row persistence, and docs/plans/decisions were incorporated through the merge.
- Merge follow-up fixes preserved runtime prompt failure attribution, scoped SampleHost built-in vs manual external failure handling, surfaced catalog bootstrap fail-stop/external diagnostics, kept external endpoint terminal-row persistence identity target-aware, and updated README wording for the manual external WSL route.

No GUI app, WSL command, external sidecar, or server launch was run.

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
- [x] Added `OpenCodeRuntimeConfiguration.ServerWorkspacePath` for advanced external endpoint server-side workspace paths and fail-closed validation when supplied without `ServerEndpoint`.
- [x] Updated external endpoint request headers and session/catalog workspace matching to use exact server-path semantics when `ServerWorkspacePath` is supplied.
- [x] Added SampleHost target-aware workspace references for local/current-RID and manual WSL external-server targets, including target-aware workspace and pane dialogs.
- [x] Updated SampleHost shell-state persistence/recovery for workspace targets, pane overrides, sanitized endpoints, server paths, and exact session binding target/endpoint/path matching.
- [x] Fixed post-review endpoint identity binding so manual WSL exact session recovery drops bindings when endpoint URLs differ even if authority and server path match.
- [x] Fixed post-review server-root path normalization so `/` is preserved and all-slash paths that normalize empty are rejected.
- [x] Fixed follow-up review issue so missing session-binding metadata is accepted only for legacy local/current-RID state and manual WSL exact-session recovery drops instead of replaying `ExistingSessionId`.
- [x] Updated SampleHost workspace/pane menu/detail surfaces to display target, authority, and server path through existing entry points without adding new WSL pane chrome.
- [x] Added focused runtime and SampleHost tests for server-path headers/matching, fail-closed built-in misuse, target-aware persistence, session-binding mismatch, and menu/detail display.
- [x] Updated `docs/reference/control-contract.md` and `docs/architecture/current-state.md` for the manual external WSL target slice.
- [x] Fixed final review policy-alignment issue so manual WSL workspace references require non-empty persisted distro/authority; blank-authority restored state falls back to local and drops exact-session replay.
- [x] Recorded two-wave read-only compatibility investigation against local `dev` / `origin/dev` at `1f9820a`, including high-level conclusion, integration checklist, likely breakage modes, validation matrix, and remaining integration decisions.
- [x] Merge reconciliation fetched and merged `origin/dev` at `b1b4901f3c31fb1ce1ad0f21dae8f48835c331bc` into `ai/wsl-windows-sidecar-investigation`.
- [x] Resolved the `docs/architecture/current-state.md` conflict by preserving manual external WSL truth and latest dev SampleHost built-in startup failure UX truth.
- [x] Reconciled latest dev runtime terminal-row persistence with manual external WSL identity by keying explicit external rows by endpoint plus request/server workspace path plus session id.
- [x] Added focused runtime coverage for explicit external terminal-row persistence identity across endpoint/server-path mismatches.
- [x] Fixed merge-review prompt POST failure attribution so ordinary submit failures require the attempted prompt id before terminal-row recovery, preventing prior prompt terminal-row persistence.
- [x] Scoped SampleHost built-in sidecar fail-stop UX to built-in runtime configuration only; manual WSL external endpoint failures remain retryable and include endpoint/server-path diagnostics without secrets.
- [x] Preserved built-in sidecar startup failure identity through runtime startup exceptions so catalog bootstrap failures can surface built-in fail-stop diagnostics instead of generic provider/catalog failure.
- [x] Reconciled latest `origin/dev` Windows sidecar containment, fail-stop diagnostics/reset, launch coalescing, pane persistence, parallel catalog/pane startup, terminal-row persistence, `CompletedAt`, queued indicator, stable `Send` label, and code-block gutter changes with the manual external WSL work.
- [x] Accepted post-fix runtime review `session-id-0698`.
- [x] Accepted final SampleHost/docs review `session-id-0697`.
- [x] Investigated recurring headless Controls failure in `RichMarkdownLinkCtrlClickRoutesThroughExternalOpenEventAndHostBridgeExactlyOnce` and isolated it to test hit-test point readiness/selection before external-open routing.
- [x] Stabilized the shared rich-prose text point resolver so it waits for a candidate point that both resolves inside the link text range and hits the selectable owner before sending ctrl-click input.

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
- Dev compatibility phase-1 runtime/Core/sidecar comparison: `session-id-0711`.
- Dev compatibility phase-1 SampleHost/state comparison: `session-id-0710`.
- Dev compatibility phase-1 Controls/docs/test comparison: `session-id-0709`.
- Dev compatibility phase-2 runtime/path targeted review: `session-id-0708`.
- Dev compatibility phase-2 SampleHost/persistence targeted review: `session-id-0705`.
- Dev compatibility phase-2 Controls/transcript targeted review: `session-id-0704`.
- Dev compatibility phase-2 sidecar-boundary targeted review: `session-id-0703`.
- Dev compatibility phase-2 docs/tests targeted review: `session-id-0702`.
- Merge reconciliation runtime review accepted after fixes: `session-id-0698`.
- Merge reconciliation final SampleHost/docs review accepted: `session-id-0697`.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Product decision: manual external WSL server vs managed WSL sidecar | Manual external selected for this slice | Managed WSL sidecar launch remains unaccepted and out of scope. |
| Product decision: first-RC scope expansion | Open | Current docs keep first RC current-RID-only; managed WSL launch would expand this unless deferred. |
| Live Windows+WSL proof environment | Blocked/not run | No UI launch, WSL sidecar launch, or live Windows smoke was run in this investigation. |
| Linux custom sidecar artifact/provenance from Windows host | Blocked/not run | Needed before claiming managed WSL built-in support. |
| External endpoint auth model | Open | Current advanced endpoint has no public credential/header contract. |
| Runtime target/server path seam | Implemented for external endpoints | `ServerWorkspacePath` preserves the server-side path through `x-opencode-directory` and exact external session/catalog matching; it fails closed without `ServerEndpoint`. |
| Bypasses used | Source-test-only manual route proof | No live Windows+WSL external server smoke, WSL launch, or GUI launch was run; the manual route remains experimental/operator-owned until live proof is performed. |
| Merge reconciliation live proof | Blocked/not run by scope | This implementation lane ran source/headless tests only; no GUI app, WSL, external sidecar, or server launch was authorized or run. |
| `Risk=RuntimeSidecar` validation | Blocked by missing runtime asset root | Attempted after explicit authorization; command result was 11 failed, 7 passed, 18 total because the environment lacks `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` and the current-RID app-local sidecar path/executable required by those tests. |
| Controls headless rich-link fix | No manual blocker | Product external-open behavior was not changed; validation stayed in headless/source tests and did not launch GUI, WSL, sidecar, or server processes. |

## Validation Notes

This file began as a docs/research change, but the current slice includes runtime contract, runtime behavior, SampleHost, tests, and docs changes. Product build/tests are applicable; live Windows+WSL external server smoke and managed sidecar proof were not run.

Validation run during implementation:

- Post-review focused fix validation: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "ExternalServerEndpointUsesServerWorkspacePathHeaderAndWorkspaceMatching|ExternalServerEndpointPreservesRootServerWorkspacePath|ExternalServerEndpointRejectsServerWorkspacePathThatNormalizesEmpty" -m:1` passed: 3 tests.
- Post-review focused fix validation: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "ShellStatePersistsManualWslTargetAndPassesServerPathToRuntimeConfiguration|ShellStatePersistsManualWslRootServerPath|ExactSessionRestoreDropsBindingWhenTargetOrServerPathDiffers|ExactSessionRestoreDropsBindingWhenEndpointDiffers" -m:1` passed: 4 tests.
- Post-review local recovery guard validation: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "ShellStatePersistenceRecoversExactPaneSessionBindingsConservatively|ExactSessionRestoreUsesSessionRunTargetAndFreshPanesIgnoreIt" -m:1` passed: 2 tests.
- Post-review hygiene validation: `git diff --check` passed, `git diff --name-only --diff-filter=U` returned no files, and conflict-marker scan over changed C# files found no matches.

- `dotnet build OpenCodeAvalonia.sln -m:1` passed.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "ExternalServerEndpointUsesServerWorkspacePathHeaderAndWorkspaceMatching|BuiltInRuntimeIgnoresServerWorkspacePathByFailingClosedBeforeLeaseAcquire|BuiltInRuntimeRequestsUseGeneratedAuthorizationAndWorkspaceHeader" -m:1` passed: 3 tests.
- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "ShellStatePersistsManualWslTargetAndPassesServerPathToRuntimeConfiguration|ExactSessionRestoreDropsBindingWhenTargetOrServerPathDiffers|WorkspaceAndPaneMenusShowTargetAuthorityAndServerPath|WorkspaceSelectSurfaceContextMenuExposesWorkspaceActionsInOrderWithoutRejectedRows|WorkspaceEditorDialogUsesScrollableContentAndExposesBrowseAndApplyActions" -m:1` passed; filter matched 4 tests.
- `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj -m:1` passed: 135 tests.
- Final post-doc validation: `dotnet build OpenCodeAvalonia.sln -m:1` passed; `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 15, Runtime 376, Controls 243, DebugHost 25, ZellijSampleHost 135, LspBroker 13.
- Final hygiene validation: `git diff --check` passed, `git diff --name-only --diff-filter=U` returned no files, and an anchored conflict-marker scan over changed tracked files passed.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj -m:1` failed only the three smoke tests requiring `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`; this environment blocker is recorded and is not from the manual WSL target changes.
- Follow-up missing-binding fix validation: initial focused run of `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "ExactSessionRestoreDropsManualWslSessionWhenBindingIsMissing|ExactSessionRestoreDropsBindingWhenTargetOrServerPathDiffers|ExactSessionRestoreDropsBindingWhenEndpointDiffers|ShellStateWithoutModelDefaultsLoadsWithoutQuarantine" -m:1` failed only the new test's unrelated `RestoreLatestAutosaveOnStart` expectation; the assertion was removed because the review issue is exact-session replay.
- Final follow-up missing-binding validation after also gating explicit WSL target metadata: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "ExactSessionRestoreDropsManualWslSessionWhenBindingIsMissing|ExactSessionRestoreDropsBindingWhenTargetOrServerPathDiffers|ExactSessionRestoreDropsBindingWhenEndpointDiffers|ShellStateWithoutModelDefaultsLoadsWithoutQuarantine" -m:1` passed: 4 tests.
- Final follow-up normal validation after the targeted recovery fix: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 15, Runtime 378, Controls 243, DebugHost 25, ZellijSampleHost 138, LspBroker 13.
- Final follow-up hygiene validation: `git diff --check` passed, `git diff --name-only --diff-filter=U` returned no files, and repo-wide C#/Markdown conflict-marker scan returned no files.
- Final policy-alignment validation for explicit manual WSL authority: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "ShellStateWithBlankManualWslAuthorityFallsBackToLocalAndDropsExactSession|PaneOverrideWithBlankManualWslAuthorityFallsBackToLocalAndDropsExactSession|ShellStatePersistsManualWslTargetAndPassesServerPathToRuntimeConfiguration|ShellStatePersistsManualWslRootServerPath" -m:1` passed: 4 tests.
- Final policy-alignment normal validation: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 15, Runtime 378, Controls 243, DebugHost 25, ZellijSampleHost 140, LspBroker 13.
- Final policy-alignment hygiene validation: `git diff --check` passed, `git diff --name-only --diff-filter=U` returned no files, and repo-wide C#/Markdown conflict-marker scan returned no files.
- Merge reconciliation focused runtime validation: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "ExternalServerEndpointUsesServerWorkspacePathHeaderAndWorkspaceMatching|ExternalServerEndpointPreservesRootServerWorkspacePath|ExternalServerEndpointRejectsServerWorkspacePathThatNormalizesEmpty|BuiltInRuntimeIgnoresServerWorkspacePathByFailingClosedBeforeLeaseAcquire|ExactSessionRestoreScopesPersistedRuntimeTerminalRowsByExternalEndpointAndServerPath" -m:1` passed: 5 tests.
- Merge reconciliation focused SampleHost validation: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "ShellStatePersistsManualWslTargetAndPassesServerPathToRuntimeConfiguration|ShellStatePersistsManualWslRootServerPath|ExactSessionRestoreDropsManualWslSessionWhenBindingIsMissing|ExactSessionRestoreDropsBindingWhenTargetOrServerPathDiffers|ExactSessionRestoreDropsBindingWhenEndpointDiffers|ShellStatePersistenceConfiguresPaneRuntimeStorageRoot|WorkspaceAndPaneMenusShowTargetAuthorityAndServerPath" -m:1` passed: 6 tests; one filter term was stale and did not match.
- Merge reconciliation missed SampleHost persistence validation: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "ShellStateRecoveryConfiguresPaneRuntimePersistenceWithoutLatestAutosaveRestore|ShellStateWithBlankManualWslAuthorityFallsBackToLocalAndDropsExactSession|PaneOverrideWithBlankManualWslAuthorityFallsBackToLocalAndDropsExactSession" -m:1` passed: 3 tests.
- Merge reconciliation hygiene validation: `git diff --check`, `git diff --cached --check`, and `git diff --name-only --diff-filter=U` passed with no output; anchored conflict-marker scans over `*.cs`, `*.md`, and `*.axaml` returned no files.
- Merge-review targeted runtime prompt validation: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "ExactSessionOrdinaryPromptPostFailureAfterPriorTurnDoesNotPersistTerminalRowForPriorPrompt|ExactSessionActiveRunPromptFollowUpPromptPostFailureDoesNotClosePreviousPromptOrPersistTerminalRow|AcceptedActiveRunPromptFollowUpTerminalFailurePersistsForFollowUpPrompt" -m:1` passed: 3 tests after the new ordinary-prompt regression was corrected to use a completed prior turn.
- Merge-review targeted SampleHost validation: `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "ManualWslExternalEndpointStartupFailureDoesNotEnterBuiltInFailStopAndCanRetry|BuiltInSidecarCatalogBootstrapFailureUsesFailStopStatusInsteadOfProviderFailure|StartupCatalogFailureBlocksFreshPaneStartupWithoutGhostDefaults|RuntimeStartupFailureHidesWorkspaceButtonAndBlocksWorkspaceChange" -m:1` passed: 4 tests.
- Merge-review sidecar latch validation: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "LaunchResolutionFailureLatchesUntilExplicitReset|StartupFailureLatchesUntilExplicitReset|ConcurrentLaunchResolutionFailureWaveDoesNotCreateFreshAttemptsAfterLatch|ConcurrentStartupFailureWaveDoesNotStartFreshAttemptsAfterLatch|ParallelDistinctKeyStartupFailureRejectsSuccessfulInFlightLeaseAfterLatch|DirectLaunchResolutionCancellationWithoutManagerCancellationLatchesStartupFailure|ExitedProcessBeforeLeaseLatchesStartupFailure|BuiltInLeaseRejectsReportedEndpointPortMismatchForFixedPort" -m:1` passed: 8 tests.
- Merge-review endpoint validation: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "BuiltInLeaseRejectsNonLoopbackReportedEndpoint|BuiltInLeaseRejectsReportedEndpointPortMismatchForFixedPort" -m:1` passed: 2 tests.
- Merge-review build validation: `dotnet build OpenCodeAvalonia.sln -m:1` passed.
- Merge-review fast-suite validation: first `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` failed one unrelated headless-thread ownership error in `DefaultCorruptShellStateQuarantinesStateRootEntriesAndPreservesBackupDirectories`; exact rerun of that test passed: 1 test; final rerun of `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 16, Runtime 405, Controls 249, DebugHost 25, ZellijSampleHost 145, LspBroker 13.
- Merge-review final staged hygiene validation: `git diff --check`, `git diff --cached --check`, `git diff --name-only --diff-filter=U`, and staged-file conflict-marker scan passed with no output.
- Final reconciliation validation passed: hygiene checks and conflict scans; focused runtime/Core tests; focused SampleHost tests; focused Controls tests; `dotnet build OpenCodeAvalonia.sln -m:1`; and `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` with 854 total tests.
- Final reconciliation risk validation passed: `Risk=TranscriptRendering` 9 tests, `Risk=TranscriptScroll` 15 tests, `Risk=ControlRichSurface` 7 tests, and `Risk=RuntimePolling` 2 tests.
- Final reconciliation `Risk=RuntimeSidecar` validation was blocked after explicit authorization: `dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -m:1` reported 11 failed, 7 passed, 18 total, with common failure text requiring `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` and the current-RID app-local sidecar path/executable.
- No GUI validation, manual WSL external server smoke, or managed WSL launch was run.
- Controls headless link pre-fix signal: exact `RichMarkdownLinkCtrlClickRoutesThroughExternalOpenEventAndHostBridgeExactlyOnce` passed once, then passed 20/20 repeated exact runs; full Controls project passed 333 tests, so this lane did not reproduce the intermittent failure locally before the stability fix.
- Controls headless link fix validation: focused rich-prose link filter passed 3 tests; missed exact plain-click test `SelectableRichProseTextPlainClickSelectsAndContextMenuOpensLink` passed separately.
- Controls external-open validation after fix: `ManagedWslFileExternalOpenDoesNotUseDefaultHostShellButUrlsRemainDefaultOpenable|ExternalOpenWithoutHostRouteUsesDefaultOpen|ExternalOpenEventSubscriberSuppressesDefaultOpenWithoutHostBridge|DefaultExternalOpenGuardAllowsOnlyAcceptedTargets` passed 16 tests.
- Controls recurring-test validation after fix: exact `RichMarkdownLinkCtrlClickRoutesThroughExternalOpenEventAndHostBridgeExactlyOnce` passed 20/20 repeated runs.
- Controls project validation after fix: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --no-restore --no-build -m:1` passed 333 tests.

Future implementation validation should be option-split:

- SampleHost-only state/UX changes: focused Zellij SampleHost tests plus the normal fast suite.
- Runtime/contract path or target identity changes: focused runtime/control tests plus the normal fast suite.
- Managed WSL sidecar claims: live Windows+WSL proof against the repo-selected Linux custom sidecar artifact, including provenance/version/RID proof, concurrent Windows+WSL sidecars, target-aware event/session isolation, wrong-auth fail-closed behavior, and process cleanup proof.
- Manual external WSL route: source tests can prove state/path/auth handling, but any user-facing support claim still needs manual/live WSL server smoke or must be labeled experimental/operator-owned.
