# Opt-In Native API Attachment

Date: 2026-11-02
Status: Implemented and reviewed; Linux/current-RID nonprivileged-port proof complete, with the explicit operator limits below

## Authority And Boundary

The user authorized implementing the OpenCodeAvalonia half of generic local native API attachment, including short-lived on-demand access when its frontend is closed. AuthSwitcher implementation, deployment, real credentials, normal OpenCode installations and their global configuration are outside this task.

This narrowly supersedes the blanket connection-detail prohibition in the startup-security decision. Private-by-default operation, exact selected artifact/immutable launch, loopback authentication, isolated profiles, contained foreground ownership and secret-safe diagnostics remain. This is not a shared machine-wide daemon, arbitrary-server support or a frontend plugin compatibility promise.

## Decisions For Review

- **N1 (used): Native API, not an authentication facade.** Explicitly enabled local clients use the existing HTTP, SSE and plugin RPC contracts. The connection grant carries full native API authority, including secret-returning and execution APIs; it is not an auth-only permission. Provider selection, refresh and account policy remain outside Avalonia. Connection credentials may travel only through the intentionally requested protected connection channel/registration, never incidental logs, provenance, snapshots or ordinary control contracts.
- **N2 (used): One foreground owner per profile.** Ownership is acquired before the native application database boots, even when external access is disabled. A client may borrow an enabled owner's endpoint but cannot stop, replace or extend the owner's lifetime. A frontend encountering a temporary owner reports busy rather than adopting it or opening a second server. There is no takeover of a live or uncertain owner. The existing heartbeat-expiring directory lock is insufficient for this invariant; a separate SQLite exclusive transaction provides an OS-released lifetime lock without PID-reclamation races. Its coordination file contains no account/session data and is not an alternative application database.
- **N3 (used): Caller-owned temporary lifetime.** An explicit connection scope can start the verified sidecar if no owner exists, retain it through multiple requests/streams and completion checks, and stop only what it started on scope exit. Borrowed connections never kill their owner. A completed HTTP response may mean admission, not completed work; clients own that distinction. No auth polling, startup callback, token broker or per-endpoint wrapper is introduced.

Opt-in is a deliberate host/operator choice, not an automatic consequence of upgrading. A successful offline API write is persisted by OpenCode itself and is available at the next normal startup; failed writes are not reported as synchronized. Independent frontend owners sharing one process across their lifetimes and background work surviving its foreground owner are excluded.

## Evidence And Limits

The pre-change current-RID provider-setup baseline passed 25 tests. A native Bun/Node-SQLite cross-process probe confirmed exclusion while the ownership transaction is held and acquisition after close. These are starting evidence, not acceptance of the new mechanism.

Source-backed pre-implementation consultation `review-403ffb904d7d` identified the native registration/election distinction, heartbeat-lock hazard, exact-artifact requirement and asynchronous admission/lifetime boundary. The primary adopted the narrow owner/borrower mechanism above rather than service replacement or a detached broker. Focused current-RID attachment/setup proof passes 45/45, including repaired EOF/broken-output behavior and native plugin RPC, SSE, delayed model execution and tool-environment isolation. Final-source canonical fast passes 2,239 (four existing Windows-only skips), all-slow passes 66/66, and solution build passes with no warnings/errors. Initial independent security/lifecycle review `review-69e1ede81bd8` found one explicit-default-port issue, repaired at both producer and validator with 140 passing native publication cases. Targeted verification `review-a6ae61bf9ab9` is clean on upstream `207e1398d4` and parent index `a6731a27fbf3dc3d62528dee3061ce7531115562`; unaffected initial coverage carries forward. Only acceptance documentation follows that verification. [The retained record](../architecture/2026-11-01-sidecar-validation-history.md#opt-in-native-api-attachment--2026-11-02) records failures and dispositions.

Current proof limitation: live binding on explicit HTTP port 80 is blocked by Linux `EACCES`; the native URL contract is covered by deterministic publication tests. No privilege changes or alternate-port substitution were used for that claim. Windows and Windows-hosted managed-WSL execution remain operator-owned and are not run in this WSL session. AuthSwitcher integration and deployment are explicitly deferred to their owner after the Avalonia work is deployed.
