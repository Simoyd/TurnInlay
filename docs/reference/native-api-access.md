# Native API Access

This preview integration exposes the selected OpenCode sidecar's own APIs, not an Avalonia authentication facade. It is opt-in, local, and grants **full native API authority**, including credentials, sessions, files and execution. Only give the connection to trusted local software. [Current state](../architecture/current-state.md) owns validation status; [the decision](../decisions/2026-11-02-opt-in-native-api-attachment.md) owns policy.

## Enable Attachment To A Running Frontend

Set `OpenCodeRuntimeConfiguration.AllowNativeApiAccess = true` before starting its sessions. Alternatively set `OPENCODE_AVALONIA_NATIVE_API_ACCESS=1` in the **frontend host process** before launch. The explicit environment opt-in applies consistently to all Runtime/catalog startup paths, including both samples; a configuration `false` does not override that process opt-in. Do not change the setting while a profile is running.

Default-off owners still acquire exclusive profile ownership but do not publish a connection grant. A client cannot bypass that choice by starting another server against the same profile. Access is per profile/server, not per pane or workspace; native location parameters are routing, not access restrictions.

Deploy the matching app, launcher and sidecar together, with older processes for that profile stopped first. Pre-attachment builds do not participate in profile ownership; concurrent mixed-generation access is unsupported. Sessions sharing a profile must agree on launch settings; changing access/plugin mode requires retiring its current owner.

## Acquire A Connection Scope

Use the `OpenCodeAvalonia.OpenCodeLauncher` helper staged with the corresponding app/artifacts:

```text
OpenCodeAvalonia.OpenCodeLauncher connect-current --root <app-or-artifact-root> --profile-root <private-profile>
OpenCodeAvalonia.OpenCodeLauncher connect-managed-wsl --package-root <app-root> --state-label <label> --distro <Ubuntu-distro>
```

For a Linux framework-dependent build, invoke `dotnet <path>/OpenCodeAvalonia.OpenCodeLauncher.dll` with the same arguments. The Windows helper uses the adjacent installed .NET runtime. Managed WSL invocation is Windows-native/operator-owned, never WSL-to-Windows interop.

The caller must redirect stdin, stdout and preferably stderr separately. Keep stdin open while using the connection. Read exactly one JSON line from stdout; do not copy it into logs, a terminal, Git, screenshots or telemetry. Do not merge stderr into the JSON stream.

EOF during acquisition cancels startup instead of publishing a late grant. Failure to write the connection envelope releases the temporary owner. The inherited 30-second readiness and 10-second health-probe budgets are unchanged; there is no recurring auth synchronization timer.

The helper validates the exact selected artifact. If the profile is unowned it starts a contained foreground sidecar; otherwise it borrows only an opted-in, authenticated, same-source/hash/RID owner. It does not use native shared-service `ensure`, stop/restart another owner, accept an ambient executable, or replace an incompatible server. Startup/disabled/incompatible contention fails closed. No command starts a second application database owner.

Current-RID profile selection is `--profile-root`, then `OPENCODE_AVALONIA_ENVIRONMENT_ROOT`, then Runtime's private default. **An artifact root does not select a package's profile.** Supply the actual profile explicitly:

| Target | Profile |
| --- | --- |
| Windows source-dev | `%LOCALAPPDATA%/OpenCodeAvalonia/source-dev/sidecar-state` |
| Windows installed label | `%LOCALAPPDATA%/OpenCodeAvalonia/<installId>/sidecar-state` |
| Managed WSL | `$HOME/.local/state/opencodeavalonia/<label>/sidecar-state` in the selected distro; the command takes the label, not a Windows path |

### Connection Envelope

Schema version 1 contains:

| Field | Meaning |
| --- | --- |
| `schemaVersion` | `1` |
| `url`, `username`, `password` | Native HTTP root and Basic credentials; username is `opencode` |
| `id`, `version`, `pid` | Native server instance identity; PID belongs to the native sidecar, not the helper/Windows wrapper |
| `identity.source`, `identity.sha256`, `identity.rid` | Exact selected source, executable hash and portable artifact RID |
| `borrowed` | `true`: another foreground owner controls the server; `false`: this helper scope started it |
| `target`, `distro`, `profile` | `current` with an absolute profile root, or `managed-wsl` with resolved distro and profile label |
| `lifetime` | `stdin-eof` |

Use `url` and an `Authorization: Basic ...` header with a normal HTTP client or `@opencode/client`. Use native `location[directory]` parameters for location-scoped operations. HTTP, `/api/event` SSE, `/openapi.json` and configured plugin RPC stay native; there is no per-endpoint wrapper. Keep redirects disabled and do not put credentials in URLs or process arguments.

The protected native `state/native-api.json` registration has the standard native service connection fields plus exact `identity` facts. It is **not** the normal OpenCode service registration: never pass it to `Service.ensure()`/`stop()` or edit it. Native discovery alone neither validates the extra immutable identity nor acquires a lifetime; the helper is the supported acquisition route.

## Lifetime And Completion

- Close stdin only after all intended requests, streams and operation-specific completion checks finish. This releases the scope and stops only a server that scope started. A borrowed owner stays alive.
- HTTP admission is not task completion. For prompts, native wait/event/result contracts distinguish idle, success, failure and interruption. Plugin RPC may itself admit background work. The helper cannot infer those semantics from an endpoint name or HTTP success.
- Borrowing does not extend a frontend's lifetime. Frontend shutdown/crash can end requests and streams; do not report uncertain mutations as completed or silently retry them.
- A connection scope is a process-ownership lifetime, not a separately scoped authorization token. Closing a borrowed scope does not revoke its copy of the owner's credential; retire the owner and restart with access disabled to revoke that grant.
- A frontend starting while a temporary helper owns the profile reports busy rather than adopting a process that could disappear at helper exit. Close the temporary scope, then retry frontend startup. Profile contention does not latch an artifact failure for unrelated profiles.
- Every private owner holds a SQLite exclusive transaction in `state/native-owner.sqlite` before native application boot. This coordination file contains no account/session rows. Never remove it: the OS releases ownership on process death. Only the next exclusive owner can replace a stale registration.
- Short offline administrative writes persist through native APIs and are visible on the next normal startup. No direct application database edits, credential-file copying, startup synchronization with another application, or auth polling is performed.

Existing `launch-current` / `launch-managed-wsl` commands now borrow-or-start through the same ownership mechanism, then execute the verified native CLI with an explicit server. Their command lifetime ends at CLI exit; use `connect-*` for a caller-managed multi-request or asynchronous scope. Temporary ordinary launcher owners retain PureMode; temporary `connect-*` owners enable native external plugins. Borrowed connections use the owner's configuration unchanged.

## Limits And Separate Owners

AuthSwitcher integration, token refresh/selection policy, live credentials and deployment are not implemented here. Browser cookie/query-token/pairing and ticket-only WebSocket authentication remain disabled for private profiles; header-capable clients use the retained native APIs. TUI/Electron/Solid UI plugins are not Avalonia UI plugins. There is no detached daemon, cross-frontend lifetime transfer, automatic recovery after owner loss or arbitrary-version compatibility promise. Windows and Windows-hosted managed-WSL execution require their separate operator checkpoint.
