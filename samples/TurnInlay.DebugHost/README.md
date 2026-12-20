# DebugHost: one OpenCode session

DebugHost shows how an Avalonia window hosts a single `AgentSessionView`. The conversation is on the left and the host's startup settings and diagnostics are on the right. Start here if you're interested in embedding the control rather than building a multi-pane shell.

> [!WARNING]
> **Early alpha.** This debugging sample is not a supported application. The API will change, some paths are broken and the project hasn't been security-audited. Use at your own risk in a disposable environment. Tools can run commands and change files. Don't use sensitive data or a production account.

## Run from source

Follow the [root setup instructions](../../README.md#quick-start). For an interactive run you'll need a graphical desktop and the tools to build the pinned OpenCode sidecar. If you're reusing a profile, read the [upgrade warning](../../README.md#try-an-interactive-session) before starting: existing permissions can change and unfinished work may resume.

From the repository root, after reviewing the [submodule terms](../../README.md#license):

```bash
git submodule update --init -- upstream/opencode
dotnet run --project samples/TurnInlay.DebugHost
```

The build can download dependencies and stage the custom sidecar. With no arguments, the window waits for you to start the control. **Check the Workspace field first**: it can point at your home directory. Choose an existing disposable directory, then select **Start / Restart**. A workspace isn't an access boundary. Check your provider and model before sending a prompt.

| Option | What changes |
| --- | --- |
| `--workspace <directory>` | Starts the control automatically on window open. A positional workspace does the same. |
| `--autosave true --storage-root <directory>` | Enables host autosave at the chosen location. This saves references to native sessions, not a backup of their contents. Autosave defaults to off; OpenCode can still persist data. |

Pass sample options after `--` in `dotnet run`. For example, to start immediately in a new temporary workspace on Linux:

```bash
workspace="$(mktemp -d)" &&
  dotnet run --project samples/TurnInlay.DebugHost -- --workspace "$workspace"
```

Temporary workspaces are not deleted by the sample. Don't share the debug log, clipboard contents or saved state without reviewing them for sensitive data.

For the experimental Windows route, see [Windows launchers](../../docs/playbooks/agent-workflow-scripts.md#windows-app-launchers). Unlike the plain command above, `debug-windows.cmd` enables an HTTP diagnostics endpoint and requests managed Linux assets. Cold builds require Ubuntu WSL 2 with a non-root default user and Bun 1.4.4 in the distribution. Windows desktop behavior has not been fully validated.

## Follow the integration

1. [MainWindow.axaml](MainWindow.axaml) sets `StartupMode="HostManaged"` to avoid starting automatically when the control appears.
2. [DebugHostSettings.cs](DebugHostSettings.cs) parses launch options. [MainWindow.axaml.cs](MainWindow.axaml.cs) validates the workspace, supplies runtime and persistence settings, starts the control and awaits shutdown when closing.
3. [DebugHostBridge.cs](DebugHostBridge.cs) handles external opens through the OS. Approval requests and questions stay in the control unless the host opts into dialogs.

The sample's debug panel and policies are not required by the [control API](../../docs/reference/control-contract.md). For test coverage and limitations see [alpha status](../../docs/reference/alpha-status-and-known-limitations.md). For problems see [Support](../../SUPPORT.md) or [Security](../../SECURITY.md).
