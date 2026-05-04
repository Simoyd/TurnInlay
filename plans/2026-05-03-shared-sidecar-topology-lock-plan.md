# Shared Sidecar Topology Lock Plan

Date: 2026-05-03

## Current Status Supersession

This remains the historical docs/decision lock record. Later WU1-5 work implemented same-workspace managed built-in shared sidecar leasing, manager-owned `/global/event` demux/fanout, shared bootstrap facts, and route-backed session lifecycle/catalog/navigation facts. Cross-workspace one-process sharing is now promoted to pre-RC by `plans/2026-05-03-rc-prioritization-plan.md`, but remains pending until directory/request/event/session isolation proof lands; public manager APIs, broader shared-topology safety/tool/snapshot/provider/composer claims, and release closeout remain pending unless a later plan explicitly closes them.

## Scope

Lock the promoted requirement that OpenCodeAvalonia should target automatic app/process-level shared custom sidecar topology for multiple controls/sessions, after xhigh read-only investigation of OpenCode Desktop and current OpenCodeAvalonia runtime topology.

This work unit was a documentation/decision lock only at execution time. Later WU1-5 work implemented the same-workspace managed built-in shared runtime manager path described in the supersession note above.

## Investigation Lanes

| Lane | Task id | Scope | Result |
| --- | --- | --- | --- |
| Desktop topology proof | `session-id-1164` | Prove OpenCode Desktop sidecar/session/event topology | Desktop uses one app-level server/sidecar with many sessions and app-level demux/sync. |
| Avalonia topology audit | `session-id-1163` | Audit current built-in control/runtime sidecar ownership | Current default is one control to one runtime session to one sidecar process; shared server is possible only through host-orchestrated advanced `ServerEndpoint`. |
| Lock wording recommendation | `session-id-1162` | Recommend authority docs and pitfalls | Add a decision, update current state, product boundary, control contract, sidecar decisions, compatibility, release readiness, and plan routing. |

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Prove desktop topology | Complete | Read-only xhigh lane found one app-level sidecar/server with many sessions and `/global/event` demux. |
| Audit current OpenCodeAvalonia topology | Complete | Read-only xhigh lane found current default launches one process per built-in control unless `ServerEndpoint` is manually supplied. |
| Promote shared sidecar topology | Complete | `docs/decisions/2026-05-03-shared-app-process-sidecar-topology.md`. |
| Keep control boundary intact | Complete | Product/control docs clarify each control remains one active session and hosts still own shell composition. |
| Avoid false implementation claim | Complete | At execution time, current-state, compatibility, release-readiness, and plan routing marked implementation/proof as incomplete; the supersession note above records the later WU1-5 same-workspace implementation while preserving remaining pending scope. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Remaining Implementation Requirements After WU1-5

- Keep the runtime-owned shared sidecar manager under `src/OpenCodeAvalonia.Runtime`; same-workspace is the proven landed path, and cross-workspace is pre-RC only after isolation proof lands.
- Keep leases keyed by compatible custom sidecar identity/provenance and launch options.
- Preserve coalesced concurrent startup behavior.
- Keep runtime sessions on leases instead of direct process lifetime ownership for managed built-in sessions.
- Keep one active upstream session per control instance.
- Define duplicate same-session attachment policy before claiming it supported.
- Do not claim cross-workspace sharing until cross-workspace isolation is proven, but treat that proof as pre-RC work rather than post-RC.
- Treat WU1-5 same-workspace two-session/shared-process proof as landed; require separate proof for broader safety/tool/snapshot/provider/composer/release claims.

## Validation

Docs-only validation for this work unit:

- `git diff --check`: passed with normal LF-to-CRLF working-tree warnings only.
- `git grep -n -E '^(<<<<<<<|=======$|>>>>>>>)' -- <edited files>`: passed with no conflict markers in edited files.
- Stale-claim review: edited authority docs originally marked shared sidecar topology as promoted direction/current gap rather than support; the current-status supersession records later WU1-5 same-workspace implementation without expanding into cross-workspace or broader safety/tool/composer/release claims.

Product build/test and live sidecar proof are not required for this documentation lock, but they are required for the future implementation claim.
