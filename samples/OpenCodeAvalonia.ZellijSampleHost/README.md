# OpenCodeAvalonia Zellij Sample Host

This non-packable sample demonstrates host-owned Zellij-style shell composition around real `OpenCodeControl` instances.

Current first pass:

- ordinary sample tabs with per-tab workspace paths
- pane-level workspace override display/configuration
- sample-local `swap_tiled_layout` parser and layout cycling
- deterministic pane assignment with an overflow-hidden pane list
- pane chrome/header and explicit pane `Start` / `Reset` actions
- built-in runtime configuration with `WorkspacePath` and `ServerEndpoint == null`

Deferred and not claimed here:

- no pane off kill/archive behavior
- no provider/account UI
- no persistence/recovery proof
- no host tool mediation
- no embedded editor, browser, viewer, or terminal
- no WU11 Windows/current-RID live-validation claim

Tests instantiate the shell and parser without clicking `Start`, so they do not launch the sidecar.
