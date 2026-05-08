# OpenCodeAvalonia Zellij Sample Host

This non-packable sample demonstrates host-owned Zellij-style shell composition around real `OpenCodeControl` instances.

Current first pass:

- ordinary sample tabs with per-tab workspace paths
- pane-level workspace override display/configuration
- sample-local `swap_tiled_layout` parser and layout cycling
- percent-aware sibling split sizing for `size="N%"` hints, including unsized panes sharing the remaining space
- deterministic pane assignment with an overflow-hidden pane list
- dynamic sample-owned `+ Pane` creation for layout testing without starting a sidecar or session
- hold-to-close visible pane removal; started idle panes first attempt graceful `OpenCodeControl` shutdown and remain visible if shutdown fails
- pane chrome/header and explicit pane `Start` / `Reset` actions
- built-in runtime configuration with `WorkspacePath` and `ServerEndpoint == null`
- Debug builds ensure and copy the repo-selected current-RID dev sidecar into the app-local `runtimes/<rid>/native` layout before launch, matching DebugHost behavior
- window close shuts down started or pending panes through a sample-local delegate seam that defaults to `OpenCodeControl.ShutdownAsync`, including panes that are not visible in the active shell view
- re-rendered `Start` / `Reset` buttons stay disabled while a pane operation is pending and update when that operation completes without replacing the final operation status text

Deferred and not claimed here:

- no pane off kill/archive behavior
- no runtime archive/delete/retention cleanup or force-kill behavior
- no provider/account UI
- no persistence/recovery proof
- no host tool mediation
- no embedded editor, browser, viewer, or terminal
- no WU11 Windows/current-RID live-validation claim

Future staged direction, not implemented here:

- Stage B may add host/sample-owned archived pane/session metadata and reopen UX after sample shell state requirements are explicit; still no runtime deletion.
- Stage C may add real runtime archive/delete/retention only after normalized runtime APIs, catalog archived-state fields, sidecar proof, safety policy, and snapshot/recovery truth are implemented.
- Future automatic destructive deletion should remain disabled unless explicitly enabled. If enabled, the default should keep the most recent `100` archived root sessions or all archived root sessions from the last `30 days`, whichever keeps more, and delete only archived inactive candidates outside both rules.

Tests instantiate the shell and parser without clicking `Start`, and the test project opts out of the SampleHost Debug sidecar target, so automated shell tests do not launch or provision the sidecar.
