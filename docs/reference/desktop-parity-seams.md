# Desktop Parity Seams

This is a source/seam classification, not platform or release acceptance. See [alpha status](alpha-status-and-known-limitations.md), [control contract](control-contract.md) and [current proof](../architecture/current-state.md). The native V2 clean break changes protocol integration, not host/control/security boundaries.

## Mental Model

OpenCode Desktop and OpenCodeAvalonia consume native runtime HTTP/SSE. Desktop's IPC exists for its web/native shell split; Avalonia/.NET does not need that IPC layer to consume Runtime or host callbacks. Reusable parity means one embedded operator session and its runtime foundation, not a permanent one-to-one wrapper for every upstream route or an Avalonia clone of Desktop.

| Concern | Current OpenCodeAvalonia seam |
| --- | --- |
| Process topology | Compatible built-in sessions share one validated custom sidecar through private Runtime leases; hosts do not supply a singleton endpoint. |
| Event delivery | Manager-owned `/api/event`, exact location/session routing and native sequence-bearing reconciliation. |
| Session lifecycle | Native `/api/session`, lazy create, exact attach/catalog/child facts, `/new` selection reset and host-owned navigation. |
| Prompt/follow-up/Stop | Durable native inbox admission with preallocated IDs, steer/queue, interrupt and pending-item cancellation. |
| Approvals/questions | Native permissions and Forms behind normalized UI/host bridge; native project Always and exact routed-child guards. The phase-one candidate adds child rejection feedback and the authorized one-time private session-override reset; see the control contract and active QA ledger. |
| Tools | Native tool facts normalized into existing Core presentation; visibility, not host tool override. |
| Compaction/history | Native compact admission and generic canonical transcript read model; one selected historical region, no duplicate body store. |
| Retry | Native producer history/budget/disposition; current UI presents facts, not a separate retry policy. |
| Catalogs | Native provider/model/default/agent/command display facts, with provider overlays/secrets excluded. |
| Composer | Current C# draft-to-parts resolver, `@`, runtime `/` commands, private control action aliases and one-shot `!`. |
| Shell command | `/api/session/{id}/shell`, not embedded PTY UI. |
| Persistence | Host-opt-in schema-3 exact-session reference under `native-v2`; native session database/rules remain native-owned. |
| External open | Contextual control event/HostBridge, otherwise guarded OS default opening. |

## Shared Runtime And Safety

- One normalized session object per control/session; compatible same/cross-workspace built-in sessions share private process/hub ownership. Disposing one consumer leaves siblings alive; last lease release owns process retirement.
- Built-in launch remains loopback-only, exact source/version/RID/hash/provenance locked and immutable. Generated header-only Basic auth uses fixed `opencode` user and owned `OPENCODE_PASSWORD`. Normal controls keep connection internals private; [opt-in native API scopes](native-api-access.md) deliberately grant trusted local clients a native connection without transferring process ownership.
- The manager consumes native `type`/`data`/`location` envelopes. Exact session/verified-child routing survives directory moves. Catalog reads remain location scoped; empty catalog invalidations from deferred plugin registration can reach all loaded locations as described in the [control contract](control-contract.md#native-session-and-event-transport). Location shutdown is checked in the ordered consumer against canonical session placement, but idle eviction/reload does not fault the conversation or its healthy event subscription; native services are reacquired on demand. Invalid identities/ownership or stream shape still fail closed.
- Subscribe-before-baseline and existing native watermark/sequence facts reconcile volatile delivery. No polling, client durable replay, alternate endpoint, V1 compatibility route or silent separate sidecar pool is provided.
- Advanced host-owned external endpoints bypass process acquisition but use native protocol. Classified transient loss may reconnect on the same `/api/event` after one second with writes closed until a fresh baseline; malformed/auth/read-model failure and owned built-in/managed terminal failures remain terminal.
- Private profile isolation and controlled child-environment scrubbing remain. In-process plugins can observe their process environment; no sandbox/security-audit claim is made. Native fresh `data/opencode-v2.db` does not import/delete old external data.
- Runtime isolation tests and scripted artifacts do not establish manual instruction-context isolation, Windows/managed-WSL execution, GUI/provider quality or comprehensive security. Those broader claims require their own proof.

## Composer And Navigation

- Preserve normalized text/files/agent mentions, runtime command discovery at `/api/command`, session command execution at `/api/session/{id}/command`, file search at `/api/fs/find`, and one-shot shell.
- `/compact` and `/summarize` are control aliases for native `/compact`, not a legacy summarize route. Admission is distinct from provider completion; native events/read models own history. Undo/Redo/fork use native revert/fork semantics. Sharing is unavailable on the selected native sidecar.
- `/new` retains transport and clears active selection/autosave, not native data or session rules. Lazy subsequent content creates a fresh conversation. Host shell owns tabs/panes/back stacks and actual navigation after `SessionNavigationRequested`.
- Exact typed native Subagent origins/receipts govern fresh/resumed/background activity, invocation results and guarded parent-routed requests. Child history/rules remain child-owned. This is not a sample-only runtime workaround.
- Do not port Desktop TypeScript/Solid composer internals. Richer file ranges/comments/template previews or a generic compose-resolution seam require a concrete promoted need. Host slash executors are not current public APIs.

## Provider And Tool Boundary

Provider/model display and selection facts are the first-RC surface. Credential storage, provider auth/OAuth/account policy, config mutation and settings UI remain OpenCode/provider/host-owned. Optional non-secret status/pass-through work needs explicit privacy-classified promotion; missing credential UI is not itself a product gap.

Tools execute in the native runtime. Controls presents normalized activity/results, safe collapsed facts, raw expanded details and existing patch/Todo/Task surfaces. It does not acquire tool-policy authority or a host override framework. Runtime and Controls remain reusable under `src/`; a `SampleOrchestration` project is prohibited.

## Locked-Out And Host-Owned Surfaces

- No full Desktop shell, native IPC clone, updater/window-control framework, or embedded editor/browser/file-viewer/PTY in product or bundled samples.
- Downstream hosts own shell/layout/workspace chrome, navigation, preferences, storage/retention, approval policy, optional dialogs and surrounding tools.
- Provider/account UI, command/MCP/skill configuration and organization policy are not reusable-control ownership.
- Zellij is a separately scoped early sample shell, not proof of final parity or the canonical product workflow. Its later archive/recovery/provider/final-live work is not silently promoted by this upgrade.
- Host commands/tool mediation, niche route wrappers, multi-RID distribution, signing/release acquisition, formal accessibility and a stable third-party adapter framework require separately promoted work. No new obligation is created here.

## Proof Rule

Each changed runtime seam names native producer, normalized consumer and exact selected artifact. Fake/wire tests supplement but cannot replace required artifact proof. Accepted native Linux/current-RID source/build/fast/all-slow results and completed targeted independent review are recorded in [current state](../architecture/current-state.md). Windows/managed-WSL native execution and manual quality are not run. Historical first-release/Candidate B ledgers preserve their original evidence but no longer prescribe V1 engines, endpoint spellings or data migration.
