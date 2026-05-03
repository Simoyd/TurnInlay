# Shared Sidecar Topology Lock Plan

Date: 2026-05-03

## Scope

Lock the promoted requirement that OpenCodeAvalonia should target automatic app/process-level shared custom sidecar topology for multiple controls/sessions, after xhigh read-only investigation of OpenCode Desktop and current OpenCodeAvalonia runtime topology.

This work unit is a documentation/decision lock only. It does not implement the shared runtime manager.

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
| Avoid false implementation claim | Complete | Current-state, compatibility, release-readiness, and plan routing mark implementation/proof as incomplete. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Implementation Requirements For Future Work

- Add a runtime-owned shared sidecar manager under `src/OpenCodeAvalonia.Runtime`.
- Key leases by compatible custom sidecar identity/provenance and launch options.
- Coalesce concurrent startup.
- Make runtime sessions hold leases instead of directly owning process lifetime.
- Keep one active upstream session per control instance.
- Define duplicate same-session attachment policy before claiming it supported.
- Start with same-workspace sharing unless cross-workspace isolation is proven.
- Validate two controls/two sessions/one process with local current-RID custom-sidecar proof before completion claims.

## Validation

Docs-only validation for this work unit:

- `git diff --check`: passed with normal LF-to-CRLF working-tree warnings only.
- `git grep -n -E '^(<<<<<<<|=======$|>>>>>>>)' -- <edited files>`: passed with no conflict markers in edited files.
- Stale-claim review: edited authority docs consistently mark shared sidecar topology as promoted direction/current gap, not implemented support.

Product build/test and live sidecar proof are not required for this documentation lock, but they are required for the future implementation claim.
