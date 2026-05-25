# OpenCodeAvalonia Zellij Sample Host

This non-packable sample demonstrates host-owned Zellij-style shell composition around real `OpenCodeControl` instances.

Current first pass:

- ordinary sample tabs with per-tab workspace paths
- compact workspace bar controls with top-tab/left-rail workspace header toggling, workspace-tab context menus for rename/path actions, hold-`X` workspace removal inside tab chrome, and a compact `+` add-workspace control
- pane-level workspace override display/configuration
- pane-level workspace display and empty-session workspace switching through a typed path plus browse dialog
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
- constructor-seeded panes start automatically on window open across both sample workspaces by starting eligible controls in parallel through normal `OpenCodeControl.StartAsync`; panes added later with `+ Pane` auto-start through the same sample pane startup path and keep the reusable control's centered startup affordance as the retry fallback after startup failures
- built-in runtime configuration with `WorkspacePath` and `ServerEndpoint == null`
- Debug builds ensure and copy the repo-selected current-RID dev sidecar into the app-local `runtimes/<rid>/native` layout before launch, matching DebugHost behavior
- window close shuts down started or pending panes through a sample-local delegate seam that defaults to `OpenCodeControl.ShutdownAsync`, including panes that are not visible in the active shell view
- no-argument/manual-smoke launches persist sample shell state by default under local app data at `OpenCodeAvalonia/ZellijSampleHost/shell-state.json`; first run seeds workspaces from the process current directory or `--workspace`, later launches restore persisted tabs/panes/workspaces/layout/session bindings plus exact-session `sessionRunTarget` metadata when present, and corrupt/default state is moved under `corruption/<timestamp>/` before a clean state starts
- workspace-tab context menus show the SampleHost-owned workspace default for future panes, can set the active workspace default from the last pointer/key-interacted visible pane's current control run target when observable, and can persist an explicit cleared state so default startup seeding does not silently recreate a cleared workspace default; workspace defaults are future-fresh-pane policy and do not override exact restored sessions
- exact restored panes persist and restore pane/session run-target metadata separately from workspace defaults; fresh panes ignore that metadata, and malformed optional run-target metadata is dropped without quarantining otherwise valid shell state
- shell-state switches: `--shell-state <path>` uses a custom state file with file-scoped corruption/reset backups, `--no-shell-state` disables load/save/quarantine/reset, `--no-recover-shell-state` starts fresh without overwriting an ignored existing state file, and `--reset-shell-state` moves existing state under `reset/<timestamp>/` before starting fresh
- re-rendered close/workspace toolbar buttons stay disabled while a pane operation is pending and update when that operation completes without replacing the final operation status text

Agent mode note: launching this sample host is side-effecting in Debug builds because it can initialize/verify `upstream/opencode`, build/cache the current-RID dev sidecar, and copy app-local runtime assets. Do not run it in read-only investigation mode.

From Windows PowerShell against the WSL checkout, launch this sample with the repo-local UNC-safe command wrapper:

```powershell
& "\\wsl.localhost\Ubuntu-24.04\home\operator\source\repos\OpenCodeAvalonia\run-windows.cmd"
```

When the wrapper is launched without arguments, it passes the caller's current directory as the first-run workspace seed so wrapper no-arg behavior matches direct EXE no-arg behavior. Use `--workspace "<path-to-workspace>"` to choose a different fresh/no-state/reset seed; persisted state wins on later launches unless reset or no-recover is requested.

Deferred and not claimed here:

- no pane off kill/archive behavior
- no persisted archived-pane list or retention cleanup
- no provider/account UI
- no host tool mediation
- no embedded editor, browser, viewer, or terminal
- no WU11 Windows/current-RID live-validation claim

Tests replace pane lifecycle delegates when they need startup proof without a real runtime. The test project opts out of the SampleHost Debug sidecar target, so automated shell tests do not launch or provision the sidecar.
