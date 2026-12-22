# TurnInlay Zellij Sample Host

This sample shows how a host can put several `AgentSessionView` instances in tabs and tiled panes. It demonstrates a Zellij-style layout, not a terminal or a complete Zellij implementation. For a simpler integration that opens idle, try [DebugHost](../TurnInlay.DebugHost/README.md).

> [!WARNING]
> **Early alpha. Use at your own risk.** This sample is buggy, incomplete and security-unaudited. Expect breaking changes to the API and saved state. Don't use it in production, for critical work or with sensitive data. There is no guaranteed support or response time. See [known limitations](../../docs/reference/alpha-status-and-known-limitations.md), [Security](../../SECURITY.md) and [Support](../../SUPPORT.md).

## Before opening the sample

- **Panes start automatically.** A fresh shell creates two workspace tabs with five panes in one and three in the other. Both initially use the same directory. Without an explicit workspace this can be your home directory. Saved workspaces can take precedence over `--workspace` on later launches.
- **Shell state is saved by default.** `shell-state.json` can contain cleartext prompt history, drafts, paths and attachment bytes. Closing a pane or removing a tab does not delete the underlying session.
- **Use a disposable environment.** Tools can run commands and modify files. Back up any existing stopped profile and read the [upgrade notes](../../docs/architecture/current-state.md#native-251) first. Startup can resume work and remove old session permission overrides, including denies.

## Try a fresh layout

After [setting up the source checkout and initializing the submodule](../../README.md#try-an-interactive-session), run this from the repository root on a Linux desktop:

```bash
workspace="$(mktemp -d)" &&
  dotnet run --project samples/TurnInlay.ZellijSampleHost -- --workspace "$workspace" --no-shell-state
```

`--no-shell-state` skips reading and writing the shell layout and drafts. It does **not** isolate the sidecar profile, disable OpenCode storage or sandbox commands. The sample does not delete the temporary directory. A missing provider or model catalog can prevent pane startup. To explore the UI without a provider, use the [static control preview](../../README.md#preview-the-control-without-a-provider).

The sample's [window](MainWindow.cs) owns tabs, layouts and recovery. [ZellijSamplePane](ZellijSamplePane.cs) hosts the control for each pane. Neither is part of the reusable API.

## What to explore

These are experiments in host design, not guarantees of working features.

| Try | Expected behavior |
| --- | --- |
| Switch between top tabs and the left rail | Each tab represents a workspace. Renaming a tab changes its label, not the directory, session titles or saved identity. |
| Select `+` or `+ Pane` | A new workspace starts with one pane. Adding a pane to the current workspace starts the new control automatically. |
| Change an empty pane's workspace | Type or browse for another directory. `Tab default` returns the pane to its tab's current path. |
| Select a tiled layout | The selector disables floating layouts and variants that don't fit or would hide panes. [Layout sizing](ZellijLayoutSizing.cs) divides the remaining space among panes without explicit percentages. |
| Choose `Change default model...` on a tab | Provider, model and variant choices apply to future fresh panes, not existing sessions. |
| Hold `X` to close | Busy panes can prevent removal. The shell keeps the last workspace and retains a workspace if shutdown fails. This isn't an archive, delete or kill command. |

On startup, the host loads the model catalog for each target, then calls `StartAsync` in parallel for eligible panes. An unavailable catalog blocks new sessions; it isn't the same as an empty catalog. If the built-in sidecar fails to start, there is no per-pane retry. Close the sample, check the error and restart. Closing the window calls `ShutdownAsync` for started or pending controls, including those in hidden tabs.

## Saved state and permissions

The default file is under local app data at `TurnInlay/source-dev/shell-state.json` on Windows or `turninlay/source-dev/shell-state.json` elsewhere. Packaged runs use the install ID in place of `source-dev`. Fresh runs use `--workspace` or the user home directory, falling back to the current directory when home is unavailable.

The shell restores tabs, panes, layouts, exact session bindings, model preferences, workspace targets and unfinished drafts. Interactive panes share submitted prompt history. Drafts can include attachment content, file provenance, agent and skill IDs and mention ranges. The sample saves on a delay and on close, not after every keystroke. The shell file does not contain transcripts, tool output or a copy of the session database.

**Open copy** creates a fresh copy of a retained attachment with no automatic deletion deadline. **Always** grants apply to the project. The [one-time permission reset](../../docs/decisions/2026-11-05-tui-parity-phase-one.md#authorized-one-time-permission-loss) removes all existing private session allow, ask and deny overrides, not project grants, conversations or configuration. Removing restrictions can broaden access.

| Option | Effect on shell state |
| --- | --- |
| `--no-shell-state` | Disable loading, saving, quarantine and reset. |
| `--shell-state <path>` | Use a custom file and its associated backups. This also changes derived runtime storage, **not** the sidecar profile. |
| `--no-recover-shell-state` | Start fresh without overwriting an existing state file that was skipped. |
| `--reset-shell-state` | Move existing state under `reset/<timestamp>/` and start fresh. |

Restored panes use exact session bindings and keep their run targets separate from workspace defaults. Legacy external or manual WSL targets can't reattach those sessions. When a workspace changes targets, the host reuses model preferences only if the new catalog has the exact provider, model and variant. Otherwise it uses the new target's default.

Managed Ubuntu WSL uses a separate catalog and profile per distribution. Enter a Linux workspace path, not a Windows path. Mutable sidecar data lives under `$HOME/.local/state/turninlay/<label>/sidecar-state/` inside the distribution. The sample does not copy Windows credentials or migrate older Linux profile roots.

`Ctrl+Alt+Shift+D` copies a bounded diagnostics report. **Copy Debug Info** on a child approval card reports its link to the parent approval. Review clipboard contents before sharing; don't post raw diagnostics.

## Windows launch and local packaging

These experimental steps are for a human using Windows PowerShell, not commands to run from WSL. Use the actual checkout path and an existing disposable workspace. Debug builds can initialize the submodule and build the sidecar. Local packages are unsigned, not supported releases.

Both the Windows launcher and portable ZIP build request managed Linux assets, even for a Windows-local session. A cold build needs an Ubuntu WSL 2 distribution with a non-root default user and Bun 1.4.4 installed there, in addition to the Windows .NET 10 SDK and native build prerequisites.

From the repository root in Windows PowerShell, replace the example path with an existing test directory:

```powershell
.\run-windows.cmd --workspace "C:\path\to\disposable-workspace" --no-shell-state
```

Without arguments, the wrapper uses the Windows user home directory for a fresh workspace. See [Windows launchers](../../docs/playbooks/agent-workflow-scripts.md#windows-app-launchers) for details.

For a local portable ZIP, review the [packaging requirements](../../docs/reference/release-readiness.md#current-package-scope) before running:

```powershell
.\scripts\package-zellij-samplehost-portable.cmd main -Channel local-alpha
```

The first argument is the required release ID/profile label used in the package marker and mutable state root; it must be a safe lowercase directory segment. The wrapper is headless, forwards all arguments to `package-zellij-samplehost-portable.ps1`, and uses process-scoped `powershell.exe -ExecutionPolicy Bypass`; it does not launch the sample host GUI. The package is a framework-dependent extracted-folder ZIP: it keeps direct `.exe` launch and app-local sidecar layouts, but the target Windows machine must already have the .NET 10 x64 Runtime or SDK installed. `-SkipSidecarEnsure` is rejected and cannot produce a portable package.

Close the sample before configuring providers for the same profile. The [sidecar launchers](../../docs/playbooks/agent-workflow-scripts.md#sidecar-launchers) open the OpenCode TUI without opening the sample. Choose the matching Windows PowerShell command:

| Run from | Windows | Managed Ubuntu WSL |
| --- | --- | --- |
| Source checkout (`source-dev`) | `.\sidecar-dev-windows.cmd` | `.\sidecar-dev-wsl.cmd` |
| Extracted package (install ID) | `.\sidecar-package-windows.cmd` | `.\sidecar-package-wsl.cmd` |

Source launchers stage missing files automatically. Windows and WSL use separate provider profiles.

## Limitations

The sample doesn't implement session archiving, destructive cleanup, provider account management, host tool mediation or an embedded editor, browser or terminal. Windows desktop, managed WSL lifecycle and unpacked-package behavior have not been fully validated.

Automated shell tests cover layout, pane lifecycle and draft recovery with controlled sessions. They don't build or launch the real sidecar and don't prove that a provider or a packaged desktop app works.
