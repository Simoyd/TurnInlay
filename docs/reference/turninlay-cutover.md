# Moving to TurnInlay

**This is a breaking change, not an in-place upgrade.** Existing profiles, credentials, shell state, tool settings and caches are not discovered, copied or deleted. The application starts with new defaults. You do not need to move anything to preview the UI.

## Applications

Use `TurnInlay.sln` and the `TurnInlay.Core`, `TurnInlay.Runtime` and `TurnInlay.Controls` assemblies together. Recompile your host against this revision. There are no forwarding assemblies, type aliases or resource redirects. Check XAML namespace declarations, `avares://` resource paths, styles and any explicit bindings to class names.

```xml
<controls:AgentSessionView
    xmlns:controls="clr-namespace:TurnInlay.Controls;assembly=TurnInlay.Controls"
    StartupMode="HostManaged" />
```

Review [the control contract](control-contract.md) before starting a session. For automatic startup, set the workspace before visual attachment. Rebuild the exact `2.5.1-turninlay.dev` sidecar from the [selected source](../architecture/current-state.md#native-251). Don't mix old executables, stamps, package markers or helper programs with this build. Use a new extraction directory for a portable package. The marker is `turninlay-package.json`.

Update provider setup shortcuts to the [sidecar launchers](../playbooks/agent-workflow-scripts.md#sidecar-launchers): `sidecar-dev-windows.cmd` or `sidecar-dev-wsl.cmd` in a checkout; `sidecar-package-windows.cmd` or `sidecar-package-wsl.cmd` in an extracted package. There are no forwarding scripts. The launcher rename does not change the selected profile or require moving credentials.

## Local state

Start fresh with a disposable workspace. If you need anything from another installation:

1. Stop every application, helper and sidecar using either profile. Back up the **whole** stopped profile outside the repository. Keep the original intact. A shell file or a session reference is not a database backup.
2. Identify the appropriate destination below. Re-enter provider access and review configuration manually. Don't copy runtime locks, connection grants, tool caches, old launch overrides or build outputs. Do not commit private files. Check saved paths before restoring any shell settings: eligible panes can start automatically.
3. There is no supported data importer. If you choose to test a moved native V2 profile, use a separate copy, review [database and permission changes](../architecture/current-state.md#native-251) **before starting**, and check for resumable work and scheduled automation. Earlier approval display metadata isn't imported. A failed upgrade is not a reason to delete the database. To go back, stop the new processes and use the original application with its untouched backup.

| Owner | New default |
| --- | --- |
| Built-in runtime without an explicit profile | OS local application data, then `TurnInlay/sidecar-state` on Windows or `turninlay/sidecar-state` on Linux. If local application data is unavailable, the base is the system temp directory. |
| Zellij sample | OS local application data, then `TurnInlay/<label>/` on Windows or `turninlay/<label>/` on Linux. The label is `source-dev` or the package install ID. Shell state, runtime storage and `sidecar-state/` are distinct. |
| Managed Ubuntu WSL | Inside the chosen distro: `$HOME/.local/state/turninlay/<label>/sidecar-state/`. Configure that profile separately. The runtime reads the exact `installId` from `environment-metadata.json` beside the runtime storage directory. A missing or invalid label stops startup; trailing `-` and `_` are significant. Zellij rejects metadata for a different installation even when the shell-state path is overridden. |

Check launch scripts and local environment settings. Project-owned variables start with `TURNINLAY_`. A host can still explicitly select a private profile. The fork uses `TURNINLAY_ENVIRONMENT_ROOT`; keep it separate from the executable location `TURNINLAY_RUNTIME_ASSET_ROOT`. Use the [native API instructions](native-api-access.md) only for a trusted local client. `experimental.turninlay.native_api_access` is off by default; opt in again deliberately, never by copying a connection file.

OpenCode remains the upstream engine. Its command, standard `opencode.json(c)` configuration files, authentication protocol and upstream source references retain their actual names. Historical development records describe the revisions at which they were written, not current setup instructions.
