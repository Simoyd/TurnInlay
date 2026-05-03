# Desktop Parity Seam Decisions

Date: 2026-05-03

## Status

Accepted.

## Decision

OpenCodeAvalonia should pursue desktop parity at the sidecar/runtime seam, not at the desktop shell implementation seam.

The reusable product should keep the same kind of runtime communication as OpenCode Desktop: HTTP/SSE route consumption over a local OpenCode server/sidecar, with one validated custom sidecar able to host many sessions. It should intentionally differ where Desktop is a native app shell around a web renderer: Tauri/Electron IPC, window/updater/native-settings plumbing, terminal panes, file/editor/browser surfaces, and app-wide routing remain outside the reusable control boundary.

## Locked Classifications

| Seam | Classification | Product posture |
| --- | --- | --- |
| HTTP routes and SSE events | Runtime seam | Keep and normalize behind `OpenCodeAvalonia.Runtime` and `OpenCodeAvalonia.Core`. |
| Shared one-server-many-session sidecar | Runtime topology | Implement through a runtime-owned shared custom sidecar manager; do not require host singleton management. |
| `/global/event` | Desktop-compatible event fanout candidate | Prefer for future shared-manager evaluation, but do not swap directly into per-control session code without a parser/demux plan. |
| Tauri/Electron native IPC | Shell bridge | Do not port. Avalonia/.NET is already the native layer. |
| `Platform.openLink/openPath` behavior | Host-owned shell action | Keep equivalent as `ExternalOpenRequested`/`HostBridge`, not embedded viewers. |
| PTY terminal WebSocket UI | External terminal surface | Do not implement inside the reusable control. Host/sample shells may own terminal panes later if explicitly planned. |
| One-shot `!` shell command | Runtime session behavior | Keep through `/session/{sessionID}/shell`; it is not an embedded terminal. |
| Desktop app command palette/session router | Shell UI | Do not port. Control-local palette may expose current-control actions only. |
| Provider/auth/updater/window/storage settings | Host/app policy | Do not make core control contract surface unless a narrow normalized runtime status is proven necessary. |

## Rationale

Desktop IPC exists because the upstream UI is a web renderer that cannot directly own native process, OS, picker, updater, and window operations. OpenCodeAvalonia is native .NET/Avalonia code, so adding a Tauri/Electron-like IPC bridge would duplicate indirection without improving runtime parity.

PTY terminal support is an interactive console surface, not the LLM/session transport. It belongs in the same ownership bucket as external editors, browsers, and file viewers. The reusable `OpenCodeControl` should continue to expose one-shot runtime shell execution as transcript/tool output without becoming a terminal emulator.

## Consequences

- Future parity work should start by naming the upstream route/event/source of truth and the normalized OpenCodeAvalonia contract.
- If a desktop behavior is only app shell code, do not port it unless there is a generic runtime seam or a host-facing control event that preserves product boundaries.
- Shared sidecar event fanout should be solved in `OpenCodeAvalonia.Runtime`, not by making hosts wire `/global/event` themselves.
- Release and compatibility docs must not claim PTY terminal, desktop shell, or native IPC parity for the reusable control.
