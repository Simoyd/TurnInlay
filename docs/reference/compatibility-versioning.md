# Compatibility And Versioning

**Expect breaking changes.** TurnInlay is in initial development. Public types, method signatures, startup behavior and stored formats can change or disappear between revisions. A public API describes what you can call in this checkout, not a compatibility guarantee. All projects currently target .NET 10. See [alpha status](alpha-status-and-known-limitations.md) for the limits of testing and security review.

## Before updating an integration

The [TurnInlay cutover](turninlay-cutover.md) starts with a fresh profile and new assembly, type and configuration names. There is no automatic transfer or compatibility mode.

1. Record the parent commit and the OpenCode submodule revision that worked for you. Keep the control, runtime, contracts and custom sidecar together when updating. Matching a version string alone isn't enough.
2. Stop the application and sidecar. Back up the **entire private profile** before using the new build. Schema 3 snapshots can't restore conversations, and reverting the executable doesn't undo a database migration.
3. Read the [activation notes](../architecture/current-state.md#native-251). Startup can resume unfinished work. The one-time [permission reset](../decisions/2026-11-05-tui-parity-phase-one.md#authorized-one-time-permission-loss) removes existing private session allow, ask and deny overrides. Losing restrictive overrides can broaden access.
4. Rebuild your host and check startup, approvals, persistence and shutdown with disposable data before trying an existing profile.

## Public API

- The experimental default is black-box `AgentSessionView` startup. `Automatic` is the default startup mode; `HostManaged` leaves choreography to the host. Workspace selection, runtime configuration, storage/persistence, host bridge and lifecycle methods remain the normal integration surface.
- Repo-owned preview API shape is not compatibility-locked unless a current decision, active contract or explicit user instruction locks it. Change controlled callers/tests/docs directly; do not add speculative aliases/adapters. Stable `1.0` compatibility is not claimed; after stable release use SemVer and prefer additive optional contracts.
- `Session`, direct Runtime constructors, base/optional `IOpenCode*Session` interfaces, staged-context APIs and session-changed models are advanced preview escape hatches, not a hardened third-party adapter framework. Host-provided sessions remain host-owned across reset/shutdown.
- Optional interfaces require coherent capabilities; unsupported paths are absent or fail closed. Route-state facts are selected-artifact operational guards, not dynamic negotiation with arbitrary OpenCode versions.
- Task identities use structural `TurnInlaySessionBoundTaskKey` and canonical base64url StableIds. Native typed origins/receipts replace old V1 metadata/crawler authority without changing host shell ownership.
- `TurnInlayToolPresentationFacts` is ephemeral normalized projection data, `[JsonIgnore]`, not persisted/wire-compatible authority. Display descriptors remain optional display-only input. Native IDs normalize into existing Core tool presentation; no new UI chrome contract is implied.
- Host slash execution, host tool mediation, provider/account/config ownership, stable adapter compatibility and multi-RID acquisition remain excluded/deferred unless explicitly promoted.

## Native Protocol Clean Break

The [accepted clean break](../decisions/2026-11-01-native-v2-clean-break.md) replaces the V1 engine and routes with native V2. There is no V1/V2 hybrid, protocol alias, old snapshot reader, backfill or legacy-session migration. Existing external profiles/credentials/data are left untouched.

- Native `/api/session` owns durable inbox admission, execution, permissions/Forms, actions and catalog facts. Native `/api/event` is the shared stream; exact location/session routing and subscribe-before-baseline reconciliation preserve isolation without client replay.
- Advanced external transient recovery stays on the same native route with a one-second delay and fresh authoritative baseline; built-in/managed terminal stream failure is fail-closed. No plain/legacy event fallback or active polling is supported.
- Provider/model/default/agent/command discovery uses native `/api/*` routes and exposes only normalized allowlisted facts. Raw provider settings, headers, bodies and secrets are not retained as public catalog data. External mode is not a legacy-protocol exception.
- Generic experimental transcript, staged/visible context and subagent receipt/interaction seams are selected-source contracts, not an arbitrary-server support promise. Canonical native messages/sequence remain body/order authority; no second compaction body store exists.
- Native retry metadata supplies budget/timing/disposition: ten general retries, a separate three-timeout allowance and a one-hour window for unreachable networks. Proof boundaries are in [current state](../architecture/current-state.md).
- Native Share/Unshare is unavailable and rejects before HTTP. General action types remain only for a host-provided session that supports them.

## Snapshots And Storage

- `TurnInlaySessionSnapshot` schema **3** is a body-free exact-session reference with bounded preferences, title/status/error, notices/checkpoints and optional presentation overrides. The serialized ceiling remains 8 MiB. It contains no transcript/archive bodies, pending actions, inbox, task observations, tool activity, render caches or raw diagnostics.
- Older schemas are unsupported. Controlled consumers move to schema 3 directly; message display metadata does not make message bodies snapshot content.
- Runtime import validates schema, identity, workspace and quiescence, then attaches live native authority. It does not replay snapshot execution state or reconstruct old sessions.
- Autosave requires both host persistence opt-ins and an approved root. Native references use the separate `native-v2` namespace; explicit `ExistingSessionId` wins over startup autosave. `/new` deletes the active reference, not the old native session/data/rules.
- Stable tool/Working/generated-context presentation overrides retain only rendered owners. Legacy expansion-key aliases, reasoning expansion and selected-region bodies are not imported. Sample shell-state compatibility is a separate sample-owned format, not session-data migration authority.
- Approval display history belongs to the native session. **Always** can save a project grant that applies beyond the current session. Neither is stored in a TurnInlay snapshot. Routed history belongs to the child and projects only into its exact parent invocation. This is not an audit log or revocation UI.
- Native storage uses `data/opencode-v2.db` in the private profile. Existing private V2 databases can be upgraded in place. V1 sessions are not imported. Host-owned external data is not deleted or silently converted.

## Runtime Sidecar Identity And Security

- Current source/gitlink and both operational pins select the identity recorded in [current state](../architecture/current-state.md), stamped `2.5.1-turninlay.dev`. One repo version supports one exact selected custom source/version/RID/executable-name/hash/build-provenance identity.
- Official OpenCode binaries, old official caches, ambient PATH, release-version-only artifacts, arbitrary custom suffixes and source-launch fallbacks are unsupported. First RC is single/current-RID; resolver seams do not claim a published/downloaded/bundled/validated multi-RID matrix.
- Strict provenance and detached authority are checked before one-shot immutable launch. Linux/managed WSL execute sealed copied bytes; Windows retains verified namespaces/file identity and validates the suspended process image before resume. macOS built-in launch remains unsupported.
- Loopback-only generated Basic authentication uses fixed username `opencode`, owned `OPENCODE_PASSWORD` and headers only. Query/cookie fallback is rejected. Credentials stay out of ordinary control APIs, provenance and diagnostics; [explicit native API scopes](native-api-access.md) are the sole deliberate connection-grant exception. `PureMode` uses the existing empty plugin source, not `--pure`.
- `TURNINLAY_ENVIRONMENT_ROOT` isolates private sidecar state without rewriting generic HOME/XDG/user roots. Managed WSL derives its own native non-DrvFS state scope from approved environment metadata and rejects unsafe/missing scope. Controlled subprocess environments scrub sidecar-only variables while retaining normal user/provider variables; this is not an in-process plugin sandbox guarantee.
- SidecarEnsure builds `packages/cli` with `--skip-web-ui`, consumes `cli-*` build directories and `cliPackageJsonSha256` provenance, while executable/archive names remain `opencode-*`. Native Bun 1.4.4 and frozen disposable inputs underpin the recorded Linux proof. These source paths do not authorize deployment to other platforms.

## Packages And Evidence

NuGet metadata remains pre-release. First-RC NuGet packages do not bundle a runnable sidecar; hosts provide the validated current-RID app-local/override artifact. Sample artifact staging is separate and does not supply a complete multi-RID matrix. Package and sidecar versions are mechanically distinct but support claims must name the exact selected identity. Parent/upstream GitHub workflow YAML remains absent; local tooling is not CI-backed release acceptance.

[Current state](../architecture/current-state.md) records accepted local source/build/fast/all-slow results and completed targeted independent review. [Validation history](../architecture/2026-11-01-sidecar-validation-history.md) preserves intermediate failures, resolved Core fixture ancestry, warning-bearing upstream checks and prior V1 evidence. Scripted-provider artifacts prove named routes, not real provider/account/model quality. Windows/managed-WSL execution, GUI/manual provider quality and release readiness remain unclaimed; native PowerShell execution is blocked by unavailable `pwsh`.
