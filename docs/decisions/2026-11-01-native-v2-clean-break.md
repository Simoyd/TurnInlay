# Native V2 And Clean Break

Date: 2026-11-01
Status: Accepted by explicit user direction; native implementation, Linux/current-RID proof and independent source review complete

## Decision

OpenCodeAvalonia moves to official OpenCode 2.2.5's native V2 protocol and engine. The user explicitly approved removing V1-only restrictions and continuing implementation, and stated that the V1 application was unpublished, single-user, all sessions were closed and no sessions needed preservation. This is user-provided disposition, not a claim of database inspection.

- Replace V1 protocol-specific integration directly. Do not preserve the deleted V1 engine, a V1/V2 hybrid, protocol aliases, compatibility shims, old snapshot readers, backfills or a legacy-session migration for this upgrade.
- Native upstream behavior should replace fork customizations where it satisfies current product behavior. Preserve needed transcript/compaction recall, child-task ownership, context, retry/failure presentation, operator interaction and lifecycle behavior through native integration and only justified generic extensions. A clean data break does not authorize silently dropping working features.
- The V1-only body, event, endpoint and compaction-representation requirements in Candidate B and older current references are superseded. They are historical implementation evidence, not constraints to recreate V1 on V2. Retain independently useful product behavior: one presentation owner, one expanded region, body-free snapshots, stale-work retirement and no protocol fallback. Native `/api/event` replaces the old endpoint-specific `/global/event` and `/event` requirements; shared manager-owned delivery, authenticated transport and session/workspace isolation remain required.
- Preserve exact custom-sidecar source/version/RID/hash selection and immutable launch, private profile isolation, header-only authentication, host/control ownership, and current-RID validation. This decision does not approve official binaries, ambient sidecars, Internet publication, unrelated cleanup or external profile/credential deletion.
- Use fresh V2-owned session storage rather than converting or silently opening V1 session data. Existing external data is left untouched. Repository-owned preview contracts and controlled callers/tests may change cleanly; no legacy compatibility promise is created.

This supersedes the V1-specific portions of the routed Candidate B plan, transcript/control/compatibility references, and the endpoint-specific wording of the shared-sidecar, startup-security and immutable-launch decisions. It does not supersede their other safety or product requirements. No separate design-approval gate remains from the earlier intake blocker.

## Evidence And Limits

Official `v2.2.5` is `9bbb8ce18c80f099e0e448775f59d965ead40a21`; it removes the V1 server and execution engine. Selected custom source is `4b7448b822769a4faf4f67e102cc1f8dd9516529`, stamped `2.2.5-avalonia.dev`. Current references now describe native routes/ownership directly; there is no remaining live V1 reference body to implement. [Current state](../architecture/current-state.md) owns the compact decision/blocker/proof summary; [validation history](../architecture/2026-11-01-sidecar-validation-history.md) preserves source comparison, A–H receipts, all failures and subsequent dispositions. This decision is not whole-upgrade or release acceptance.

Pre-edit read-only consultation `review-a52223768175` checked this scoped supersession, data disposition and directly reached current policy routes. The primary adopted the narrow supersession and preserved the unrelated boundaries. Approval is not build, runtime, migration, Windows or release proof. Human decisions and policy blockers: none for the authorized native upgrade; actual technical blockers must be reported from implementation evidence.
