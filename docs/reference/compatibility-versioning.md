# Compatibility And Versioning

This note records the current compatibility posture for OpenCodeAvalonia consumers.

OpenCodeAvalonia's current package, sample, and test baseline is `.NET 10` only. Multi-targeting and earlier target framework baselines are not retained in the active project graph.

## Public API
- The normal supported integration path is the black-box `OpenCodeControl` with built-in runtime startup.
- `OpenCodeControl.StartupMode`, `OpenCodeControlStartupMode`, `WorkspacePath`, and the narrow reusable `OpenCodeWorkspaceSelector` control are new pre-release public API in this slice. `Automatic` is the default and `HostManaged` is the compatibility path for hosts that already own startup choreography.
- Public control properties, methods, events, and core contracts are pre-release and may still change before a stable package release.
- Compatibility-sensitive removals should be made before a stable `1.0` package; after that, use SemVer and prefer additive optional contracts.
- Unbacked public placeholders should be trimmed before stable package claims rather than preserved as compatibility debt.
- The public `Session` property, `SessionProperty`, `StageContextAsync`, base/optional `IOpenCode*Session` contracts including `IOpenCodeApprovalHistorySession`, staged-context and approval-history models, session-changed event args/kind, and direct `OpenCodeRuntimeSession` constructors are advanced preview escape hatches marked `EditorBrowsable(Advanced)`, not a hardened third-party adapter framework.
- Agent, command, and child-session discovery is capability/model-based; pre-stable list-method placeholders such as public agent/command/child-session list APIs have been removed instead of carried as compatibility debt. The retained session catalog API is an advanced route-backed host-navigation contract, not a control-owned router or fake autosave catalog.

## API Classification
| Classification | Current examples | Compatibility posture |
| --- | --- | --- |
| Recommended/default | automatic black-box `OpenCodeControl` startup with optional `WorkspacePath`, plus `RuntimeConfiguration`, `StorageRoot`, `PersistenceOptions`, `HostBridge`, lifecycle methods, and current events | pre-release but intended as the normal host path |
| Advanced preview | host-provided `Session`, `StageContextAsync`, base/optional session interfaces, staged-context models, session-changed event args/kind, and direct `OpenCodeRuntimeSession` construction | retained for power users and marked `EditorBrowsable(Advanced)`, but not a hardened third-party adapter framework |
| Capability-gated | visible context, compaction recall, runtime actions, task progress, authoritative work boundaries, session catalog, slash/shell/file/agent affordances | show or call only when coherent capabilities and interfaces are present; route-backed optional seams use explicit unknown/supported/unsupported state and unsupported paths fail closed |
| Design-only/deferred | host slash command execution, host tool mediation/override, stable third-party session adapter suite, release-grade multi-RID sidecar acquisition, host-owned PTY terminal panes | do not claim as shipped API |
| Internal/default runtime behavior | automatic shared app/process custom sidecar leasing for compatible built-in controls | same-workspace and cross-workspace sharing are implemented as transparent details for the recommended built-in path, with focused request/event/session/directory isolation and no public manager, endpoint lease, PID, or binary-path API |
| Private runtime persistence | built-in per-session approval-history store under host-approved `StorageRoot` when persistence is enabled | private implementation detail for sanitized approval display history and OCA-local exact same-session `Always allowed` reuse; independent of snapshot autosave and not a compliance/audit-log, revocation, global/cross-session policy, sidecar approved-rule store, policy editor, or broad wildcard/path-matching compatibility promise |

## Optional Session Interfaces
- Optional interfaces advertise capability only when paired with coherent `OpenCodeSessionCapabilities` data.
- Unsupported optional behavior should be absent or fail closed, not partially advertised.
- For route-backed optional seams, `OpenCodeSessionCapabilities` route-state properties distinguish unknown support from known unsupported artifacts; `Supports*` booleans are effective affordance flags, not the durable artifact-support ledger by themselves. Runtime provider/model, agent, and slash-command discovery keeps its route-support truth internal: successful `GET /provider`, `GET /agent`, or `GET /command` with valid parse populates current rows, `404` leaves rows unavailable, malformed/incompatible/transient failures leave rows unknown/empty/hidden with diagnostics, and direct runtime command execution fails closed when current command discovery is not supported.
- On the built-in runtime path, route-state properties are operational fail-closed guards for the repo-selected custom sidecar. They are not a dynamic compatibility contract for arbitrary sidecar versions.
- Minimal session-filtered SSE connection is an internal runtime transport optimization only: it falls back to plain `/event` on filtered connection rejection/early failure and does not add public capability flags, route-support snapshot state, cursor replay compatibility, or sidecar support promises.
- Host-provided sessions are host-owned for lifetime and must survive explicit reset/rebind rules documented in `docs/reference/control-contract.md`.
- `IOpenCodeApprovalHistorySession` is an additive advanced optional interface. Hosts that do not implement it still get current pending approval UI and in-memory control-recorded decisions for the active control lifetime; they do not get built-in persisted approval history.

## Snapshots
- `OpenCodeSessionSnapshot` is versioned and must reject unsupported schema versions clearly.
- Snapshot evolution should be additive where possible and should preserve raw fallback behavior for unknown optional state.
- Snapshot restore carries normalized transcript/operator state, not arbitrary raw upstream in-flight execution internals.
- Imported snapshot route-state values are historical facts only and do not prove the current selected runtime artifact still supports that route. Valid imported work-boundary facts may be used as local restored projection data while current route support remains unknown/unsupported until the runtime proves it; invalid, stale, or inconsistent imported work-boundary facts are dropped with a restore notice and raw transcript fallback. Imported provider/model/agent/command/action/todo/child-session rows are historical only; the built-in runtime exposes current rows only from current bootstrap/session facts and otherwise imports them as false/empty. Imported preferred model/variant and restored message model metadata are not executable when current provider bootstrap has zero current model rows.
- Additive message-part presentation metadata such as `OpenCodeToolMessagePart.DisplayDescriptor` is snapshot-safe display state. Consumers should treat it as optional and display-only, with raw tool input/details and existing parser fallbacks remaining the compatibility path when descriptors are absent.
- Approval history is not part of `OpenCodeSessionSnapshot` schema version `1`. The built-in runtime stores it in a private per-session approval-history document under `StorageRoot/OpenCodeAvalonia/approval-history/...` when persistence is enabled, so this slice does not require a snapshot schema version change. Persisted safe `AlwaysAllowed` records with `Reply == Always` are active only as OCA-local same-session grants under exact permission and pattern matching; manual `Always allowed` and OCA auto-reuse post sidecar `once`, not sidecar `always`, and other statuses or uncertain matches fail closed by surfacing the pending approval.

## Runtime Sidecars
- The built-in resolver supports only the repo-selected custom sidecar identities for this repo version: release `1.15.10-avalonia.20260524.1` or stamped dev `1.15.10-avalonia.dev`.
- Official `anomalyco/opencode` sidecars, old official runtime caches, and ambient `PATH` executables are unsupported fallbacks.
- Built-in runtime support is 1:1 version-locked: one OpenCodeAvalonia repo version supports one repo-selected custom sidecar identity. A custom version prefix alone does not make an arbitrary sidecar suffix supported.
- Selected dev sidecars require matching provenance stamps for RID, version, parent gitlink, upstream commit, and executable hash; release-grade multi-RID custom artifacts, checksum/signature policy, and cache/download identity remain incomplete.
- For the first RC, compatibility is scoped to the repo-selected custom sidecar for the host's current RID, selected through the existing app-local or override resolver path.
- Same-workspace and cross-workspace shared app/process sidecar leasing, manager-owned `/global/event` fanout, shared runtime bootstrap facts, route-backed session catalog/navigation facts, focused request/event/session/directory isolation, and sidecar startup/connection security are implemented inside the built-in custom sidecar path and are transparent to normal hosts. Catalog invalidation can run after a route-backed catalog read even before an active session exists; direct child-session listing fails closed when `/session/{id}/children` is unsupported while broader list/get catalog routes remain usable when supported. These seams do not add public sidecar manager/event/bootstrap APIs, dynamic sidecar negotiation, control-owned catalog/router UI, or support for arbitrary standalone servers.
- RID-specific probing and provenance fields are preserved as compatibility seams for future multi-RID packaging, but RC consumers should not expect package-managed sidecar acquisition or a published multi-RID artifact matrix.
- Fork-only or future route seams must be proven against the repo-selected custom sidecar through the supported launch path, or fail closed until the repo sidecar/source alignment task lands. Command/action resolver parity beyond the current local command-list and action capability guards remains blocked until the repo-selected sidecar exposes a real upstream/current-sidecar resolver route. Session-scoped event cursor replay is not a retained OpenCodeAvalonia compatibility promise; if upstream later ships stable replay, evaluate it then as a new external capability.
- Local current-RID sidecar proof may use a fake OpenAI-compatible provider to validate artifact startup, resolver identity, route behavior, staged/visible context injection, authoritative turn projection, streaming, and cancellation without real provider credentials. That proof validates the selected artifact/runtime route behavior, not real LLM quality, provider account behavior, quota, latency, or model-specific output quality.

## Packages
- Product assemblies currently use pre-release package metadata.
- NuGet packages do not bundle a runnable OpenCode sidecar for the first RC; host/sample workflows must provide a validated app-local or override custom sidecar for the current RID.
- Package versioning and sidecar versioning remain mechanically distinct, but support claims are pinned together: a package/repo version must name the selected custom sidecar identity it supports, and unavailable sidecar seams fail closed until that repo-owned sidecar alignment lands.
- Desktop parity does not imply Tauri/Electron IPC, PTY terminal, updater, window-control, editor, browser, or file-viewer compatibility for the reusable control.

## Current Status
- Compatibility guidance is now documented, but stable-package compatibility is not claimed.
- CI and pack smoke are present as readiness scaffolding, while release publication and sidecar integrity remain incomplete.
- First RC does not claim stable runtime compatibility until package version, sidecar version, and route capability expectations are pinned together.
