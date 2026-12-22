# TurnInlay

TurnInlay is an independent project built on a fork of [OpenCode](https://github.com/anomalyco/opencode). It is not built by, affiliated with or endorsed by the OpenCode team.

> [!WARNING]
> **Early alpha — use at your own risk.** This project is still in initial development. Basic scenarios can run, but some major features are broken or untested and many others are unavailable or unclassified. **Expect breaking API changes**, including changes to how you start sessions and store state.
>
> Substantial portions were AI-assisted and have not had comprehensive human review or end-to-end testing. There has been no comprehensive security audit. **Do not use this with sensitive data, in production or for critical work.** Tools can modify files and run commands.
>
> For learning and evaluation. Provided **“AS IS”** under the [MIT License](LICENSE), with no guarantee of support, fixes or response times.

[Known limitations](docs/reference/alpha-status-and-known-limitations.md) · [Security](SECURITY.md) · [Support](SUPPORT.md) · [Contributing](CONTRIBUTING.md)

TurnInlay lets you embed an OpenCode session in your own Avalonia/.NET application. `AgentSessionView` puts the conversation, prompt editor, tool activity and approval requests in one view. Your application supplies the workspace, layout and policies.

## Quick start

### Preview the control without a provider

With Git and the **.NET 10 SDK**, run the following in a shell. The first build needs access to NuGet unless the dependencies are cached.

```bash
git clone https://github.com/Simoyd/TurnInlay.git
cd TurnInlay
dotnet run --project tools/TurnInlay.UiSnapshots -- --only control-mixed-transcript --sizes 1000x560
```

Open `.ui-snapshots/run-local/index.html` in a browser. You'll see the actual Avalonia control rendered with a synthetic conversation, a code block, a tool result and the prompt editor. This is a **static preview**: it doesn't open a desktop window, start OpenCode or send a prompt. No API key or Bun installation is needed for this step.

### Try an interactive session

Start with the [single-control DebugHost](samples/TurnInlay.DebugHost/README.md) in a disposable environment. Most testing has been on Linux x64 with headless or scripted sessions. You'll need a graphical desktop, **Bun 1.4.4** and network access for uncached dependencies. A real response also requires a configured model provider and may incur charges. The samples don't provide an account setup UI.

The preview above needs only the parent repository. The interactive samples and full build need the OpenCode submodule. **Before downloading it**, review the [third-party terms](#license), including the separate terms for Figma skills.

> [!CAUTION]
> **TurnInlay starts with new storage and configuration names.** There is no automatic migration. Start with a fresh profile. See [the cutover guide](docs/reference/turninlay-cutover.md) before manually transferring anything.
>
> **Before using an existing profile**, stop the application and sidecar and back up the entire private profile. Startup can upgrade the database in place and resume unfinished work. A one-time upgrade removes old session-level **allow, ask and deny** overrides, which can broaden permissions. Project grants remain. Session snapshots are references, not conversation backups. Read the [upgrade notes](docs/architecture/current-state.md#native-251) first.

```bash
git submodule update --init -- upstream/opencode
dotnet run --project samples/TurnInlay.DebugHost
```

1. The Debug build prepares the pinned OpenCode executable (the **sidecar**). The window opens idle.
2. Replace the **Workspace** value, which can default to your home directory, with an existing, disposable folder containing no secrets. Select **Start / Restart**.
3. Check the provider and model before sending anything. Prompts and file contents may leave your machine. Review tool requests carefully. A workspace path is **not** a sandbox.

For an example of tabs, split panes and multiple sessions, see the [Zellij-style sample](samples/TurnInlay.ZellijSampleHost/README.md). Unlike DebugHost, it can start multiple panes on launch and restore previous workspaces. By default it can save drafts and attachments in cleartext. On Windows, use the [sidecar launchers](docs/playbooks/agent-workflow-scripts.md#sidecar-launchers) to configure providers for its Windows or managed Ubuntu WSL profile.

## What works today?

| Area | What to expect |
| --- | --- |
| Single-session control and runtime | Basic flows have run on Linux x64 with the pinned sidecar and a scripted provider. Bugs remain. This doesn't establish reliability with your provider. |
| Multi-pane sample, session recovery and long conversations | Partial test coverage. Don't rely on these paths to preserve important work. |
| Windows and managed Ubuntu WSL | Implementation exists, but desktop, packaging and lifecycle validation is incomplete. |
| macOS | Built-in sidecar launch is unavailable. |
| Packages | Experimental. NuGet packages do **not** include the runnable sidecar. Local Windows previews are unsigned, not release artifacts. See [release readiness](docs/reference/release-readiness.md). |

See the [feature matrix](docs/reference/alpha-status-and-known-limitations.md#current-feature-matrix) for what was tested and how. Treat anything unclassified as **unknown**. A passing test, a sample or a completed plan isn't a support guarantee.

## Embedding in your application

TurnInlay is a control-first framework for building your own agentic development environment, not a finished IDE. For example, you could put a session beside a code review and open file references in your existing editor. Owning that integration can reduce vendor lock-in, dependence on another application's roadmap and the cost of switching later. You still own maintenance and any recurring provider costs.

| Component | Responsibility |
| --- | --- |
| [Controls](src/TurnInlay.Controls) | `AgentSessionView` presents one active session and handles user interaction. |
| [Runtime](src/TurnInlay.Runtime) | Starts or connects to OpenCode, streams events and manages session state. |
| [Core](src/TurnInlay.Core) | Defines the session interfaces, messages, permissions and other data exchanged with the host. |
| Your host | Chooses workspaces, navigation, credentials, approval policy, storage, retention and external tools. |

The [DebugHost layout](samples/TurnInlay.DebugHost/MainWindow.axaml) is a small starting point. It uses `StartupMode="HostManaged"` so the host can choose a workspace before starting. A bare control defaults to `Automatic` and can start when attached to the visual tree. See the [control contract](docs/reference/control-contract.md) for startup and shutdown responsibilities.

### Why Avalonia?

If your team works in C# and XAML, you can compose and style the session alongside your existing Avalonia controls without embedding a browser or adopting a separate desktop shell. Avalonia can target multiple platforms, but that doesn't mean the OpenCode runtime works on all of them.

### API stability

**Pin the whole checkout when experimenting.** The built-in runtime requires this revision's custom OpenCode `2.5.1-turninlay.dev` sidecar. A stock installation on `PATH` is not a substitute. There is no V1 session import. Public types, methods and persisted formats can change or disappear before 1.0; plan to revisit your integration when updating. See [compatibility and versioning](docs/reference/compatibility-versioning.md).

## Build and test

Use Git, the **.NET 10 SDK** (not just the runtime) and **Bun 1.4.4** in the environment doing the build. Allow network access for uncached NuGet and Bun dependencies. Read the [third-party terms](#license) before initializing the submodule.

- **Linux x64 or Ubuntu in WSL:** use Linux tools and a Linux filesystem. The test helpers also need Bash, GNU `timeout`, GNU tar, Python 3 and `setsid` (util-linux). The preview and automated tests run headlessly. A sample window needs a graphical session.
- **Windows x64 (experimental):** use Windows Git, the Windows SDK for .NET 10 and Windows Bun from a Windows terminal. For the [Windows launchers](docs/playbooks/agent-workflow-scripts.md#windows-app-launchers), also have PowerShell and Ubuntu on WSL 2 with a non-root default user, Git, tar, Python 3 and Bun 1.4.4 inside Ubuntu for managed Linux assets. Windows and Linux profiles are separate. The Bash test helpers below do not validate the Windows desktop.

From the repository root on Linux or WSL:

```bash
git submodule update --init -- upstream/opencode
dotnet build TurnInlay.sln -m:1
bash scripts/run-fast-tests.sh
```

The solution build includes the samples and can build the sidecar. See [Contributing](CONTRIBUTING.md) for the slower sidecar tests, troubleshooting and what to include with a change. The [documentation index](docs/README.md) separates public references from maintainer notes and historical plans.

## License

TurnInlay is [MIT licensed](LICENSE), provided **“AS IS”** without warranty. The evaluation guidance does not restrict the permissions granted by that license. See [NOTICE](NOTICE) for OpenCode, Feather, Bootstrap Icons and Markdig attribution.

Third-party components retain their own licenses and terms. The pinned OpenCode submodule includes [Figma skill materials](https://github.com/Simoyd/opencode/blob/c4cb8d880e8496db1538621e4a5f2d30f73cfdd3/packages/plugins/figma/skills/NOTICE.md) that are **not** covered by the MIT grant. Their notice says access, download or use is subject to the [Figma Developer Terms](https://www.figma.com/legal/developer-terms/).
