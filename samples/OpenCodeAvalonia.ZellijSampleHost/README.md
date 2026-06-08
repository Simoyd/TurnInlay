# OpenCodeAvalonia Zellij Sample Host

This non-packable sample demonstrates host-owned Zellij-style shell composition around real `OpenCodeControl` instances.

Current first pass:

- ordinary sample tabs with per-tab workspace paths
- compact workspace bar controls with top-tab/left-rail workspace header toggling, workspace-tab context menus ordered as rename/path/default-model actions, hold-`X` workspace removal inside tab chrome, and a compact `+` add-workspace control
- pane-level workspace override display/configuration
- pane-level workspace display and empty-session workspace switching through a typed path plus browse dialog, plus a pane toolbar `Tab default` reset action that retargets a pane back to the owning workspace tab's current default
- sample-local `swap_tiled_layout` parser and layout cycling with deterministic embedded layout definitions: built-in `test1`/`test2`, imported local tiled layouts `vertical3`, `vertical4`, `vertical`, `horizontal`, and `stacked`, plus visible disabled catalog entries for unsupported floating layouts `staggered`, `enlarged`, and `spread`; imported `tab_template` chrome panes are excluded from sample user-pane count matching
- corner layout selector validity is evaluated per active workspace; unsupported floating layouts, layouts without a matching variant, and layouts that would hide panes remain visible but disabled with status/accessibility reasons, while forced compatible layout changes synchronize the selected layout only to real selectable tiled layouts
- percent-aware sibling split sizing for `size="N%"` hints, including unsized panes sharing the remaining space
- `+ Pane` for adding sample panes to the active workspace so layouts can be tested with changing pane counts
- `+` for adding a sample-local workspace with a validated existing directory; generated workspace ids/titles are monotonic and new workspaces start with one initial pane
- workspace rename changes sample-shell chrome only and does not rename panes, control `HeaderTitle`, runtime session titles, or persisted identity
- workspace removal is deliberate, keeps the final workspace, blocks in-progress panes, gracefully shuts down started idle panes first, and keeps the workspace if shutdown fails; it does not archive/delete repositories or kill runtime state
- hold-to-close visible pane removal from pane chrome; idle started panes shut down gracefully before removal, but no archive/delete/runtime kill is claimed
- pane title/action chrome placed in the reusable control toolbar, with the visible title sourced from the configured Zellij role/name through `HeaderTitle`
- deterministic pane assignment with overflow-hidden pane accounting
- startup loads SampleHost-owned provider/model/variant catalogs from OpenCode through no-active-session runtime bootstraps scoped to the pane/workspace target for the current simple route; same Windows/local targets share one catalog/default, same managed WSL distro targets share one catalog/default, and different WSL distros stay separate. External endpoint catalog/default expansion remains out of scope, and stale external/manual WSL records are legacy-safe instead of replaying endpoint target state. Catalog failure or empty results mark panes as configuration-blocked with visible retry/status instead of falling back to a null model default
- constructor-seeded panes start automatically on window open after catalog seed/repair across both sample workspaces by starting eligible controls in parallel through normal `OpenCodeControl.StartAsync`; panes added later with `+ Pane` auto-start through the same sample pane startup path, and built-in sidecar startup failures remain off with no pane-level retry or workspace-switch path until app restart or a host-level runtime reset outside this sample host
- default/local built-in runtime configuration uses `WorkspacePath`, explicit SampleHost-owned provider/model/variant default for future fresh panes, and `ServerEndpoint == null`; managed Ubuntu WSL targets use `AcquisitionKind = ManagedWsl` plus a WSL `ExecutionTarget` with Ubuntu distro and Linux workspace path while keeping generated connection/process details runtime-owned and redacted
- Debug builds ensure and copy the repo-selected current-RID dev sidecar into the app-local `runtimes/<rid>/native` layout before launch, matching DebugHost behavior
- window close shuts down started or pending panes through a sample-local delegate seam that defaults to `OpenCodeControl.ShutdownAsync`, including panes that are not visible in the active shell view
- no-argument/manual-smoke launches persist sample shell state by default under local app data at `OpenCodeAvalonia/source-dev/shell-state.json` on Windows or `opencodeavalonia/source-dev/shell-state.json` on non-Windows for source/dev runs, and `OpenCodeAvalonia/<install-id>/shell-state.json` on Windows or `opencodeavalonia/<install-id>/shell-state.json` on non-Windows for direct packaged runs with an adjacent package marker; first run seeds workspaces from the process current directory or `--workspace`, records a stable primary workspace id, explicitly seeds workspace default model metadata from each effective target catalog, later launches restore persisted tabs/panes/workspaces/layout/session bindings, SampleHost-owned workspace default model metadata, pane preferred model metadata, non-secret workspace target/acquisition metadata, and exact-session `sessionRunTarget` metadata when present, and corrupt/default state is moved under `corruption/<timestamp>/` before a clean state starts
- workspace-tab context menus expose only `Rename workspace`, `Change workspace path`, and `Change default model...`; the default-model dialog uses dependent Provider, Model, and Variant selectors from the clicked workspace target catalog, has no runtime-default/clear action, and applies only to future fresh panes
- the persisted primary workspace id seeds future workspace defaults and is reassigned to a remaining workspace if that primary workspace is removed; workspace removal is count-based, so any tab can be removed while another workspace remains, and the final workspace is always kept. New workspaces, workspace target changes, and retargeted panes treat existing model selections as preferences and reuse them only when the exact provider/model/variant resolves in the new effective target catalog. Windows/current-RID defaults are not silently seeded into managed WSL workspaces, same-distro WSL defaults can be reused after catalog validation, and provider/model matches with missing variants fall back to the new target default rather than silently changing the variant
- exact restored panes persist and restore pane/session run-target metadata separately from workspace defaults; fresh panes ignore that metadata, and malformed optional model/run-target metadata is dropped without quarantining otherwise valid shell state
- managed Ubuntu WSL dialogs use operator labels (`Managed Ubuntu WSL`, `Ubuntu WSL distro`, `Linux workspace path`), disable the Windows folder picker for Linux paths, warn when `/mnt/<drive>` is used, and describe the first-use app-owned WSL cache install with no sudo, system/profile/workspace writes, Windows credential copying, or provider/config mixing for metadata-owned `source-dev` and packaged marker roots; managed WSL mutable sidecar config/data/cache/state is rooted under the selected distro user's native `$HOME/.local/state/opencodeavalonia/<label>/sidecar-state/`, not under the Windows `%LOCALAPPDATA%` environment root or `/mnt/<drive>`, and Linux/non-Windows app-owned filesystem roots use lowercase one-word `opencodeavalonia` while Windows roots remain `OpenCodeAvalonia`; old Linux roots are intentionally stranded during this pre-release iteration with no migration
- shell-state switches: `--shell-state <path>` uses a custom state file with file-scoped corruption/reset backups, `--no-shell-state` disables load/save/quarantine/reset, `--no-recover-shell-state` starts fresh without overwriting an ignored existing state file, and `--reset-shell-state` moves existing state under `reset/<timestamp>/` before starting fresh; custom `--shell-state` currently overrides shell state and derived runtime storage only, while full current-process sidecar XDG/OpenCode config/data/cache/state/plugin-metadata isolation is claimed only for the default metadata-owned `source-dev` and packaged marker roots
- re-rendered close/workspace toolbar buttons stay disabled while a pane operation is pending and update when that operation completes without replacing the final operation status text

Agent mode note: launching this sample host is side-effecting in Debug builds because it can initialize/verify `upstream/opencode`, build/cache the current-RID dev sidecar, and copy app-local runtime assets. Do not run it in read-only investigation mode.

From Windows PowerShell against the WSL checkout, launch this sample with the repo-local UNC-safe command wrapper:

```powershell
& "\\wsl.localhost\Ubuntu-24.04\home\operator\source\repos\OpenCodeAvalonia\run-windows.cmd"
```

When the wrapper is launched without arguments, it passes the Windows user home directory as the first-run workspace seed so WSL UNC launches do not inherit `C:\Windows` or another shell fallback as the workspace. Use `--workspace "<path-to-workspace>"` to choose a different fresh/no-state/reset seed; persisted state wins on later launches unless reset or no-recover is requested.

To create the local/manual alpha portable ZIP from Windows, prefer the `.cmd` packaging wrapper instead of invoking the `.ps1` directly when execution policy or script-signature rules block PowerShell script execution:

```powershell
& "\\wsl.localhost\Ubuntu-24.04\home\operator\source\repos\OpenCodeAvalonia\scripts\package-zellij-samplehost-portable.cmd" main -Channel local-alpha
```

The first argument is the required release ID/profile label used in the package marker and mutable state root; it must be a safe lowercase directory segment. The wrapper is headless, forwards all arguments to `package-zellij-samplehost-portable.ps1`, and uses process-scoped `powershell.exe -ExecutionPolicy Bypass`; it does not launch the sample host GUI. The package is a framework-dependent extracted-folder ZIP: it keeps direct `.exe` launch and app-local sidecar layouts, but the target Windows machine must already have the .NET 10 x64 Runtime or SDK installed. Unless `-SkipSidecarEnsure` is explicit, the PowerShell route fails before package marker/ZIP creation if the release ID is missing/invalid or if restore, clean, publish, SidecarEnsure, the app-local Windows sidecar, the managed Ubuntu WSL package assets, or framework-dependent package validation fail or are missing.

Manual provider setup uses OpenCode's own TUI/CLI through separate operator launchers rather than SampleHost or `OpenCodeControl` provider UI. From the source checkout, run `opencode-dev-windows.cmd` or `opencode-dev-wsl.cmd` only after `run-windows.cmd` has staged the repo-selected custom artifacts and the `OpenCodeAvalonia.OpenCodeLauncher.exe` helper into the Windows-local source-dev artifact directory; the provider launchers execute that staged helper directly and do not build it from source at launch time. Portable packages include `opencode-package-windows.cmd` and `opencode-package-wsl.cmd` next to `opencodeavalonia-package.json`; they require that marker and never fall back to `source-dev`. No-argument launch opens the OpenCode TUI in an isolated profile-owned home/cwd. Raw CLI arguments require the explicit `-Cli` switch. Close SampleHost before configuring providers for the same profile unless a future lock is added.

Deferred and not claimed here:

- no pane off kill/archive behavior
- no persisted archived-pane list or retention cleanup
- no provider/account UI
- no host tool mediation
- no embedded editor, browser, viewer, or terminal
- no WU11 Windows/current-RID live-validation claim
- no managed WSL first-RC support claim until Linux sidecar provenance/hash, Windows+WSL networking, concurrent Windows+WSL, WSL cleanup, and unpacked-package smoke proof are explicitly run and recorded

Tests replace pane lifecycle delegates when they need startup proof without a real runtime. The test project opts out of the SampleHost Debug sidecar target, so automated shell tests do not launch or provision the sidecar.
