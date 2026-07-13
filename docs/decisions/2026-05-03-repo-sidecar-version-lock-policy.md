# Repo Sidecar Version Lock Policy

Date: 2026-05-03

## Status

Accepted. The selected source/gitlink and both operational pins advance to published upstream commit `41d309a55549038fe99669670735ffda34584d79` on `Simoyd/opencode` branch `avalonia/workflow-policy-streamline`. That commit changes only the upstream developer `/commit` command to stop after a local commit; its parent `737a16a012f4c08a5234e00b2d77ac1fd883fccf` remains the previously validated runtime-semantic source. The selected release identity remains `1.16.2-avalonia.20260608.1` and stamped dev remains `1.16.2-avalonia.dev`; the policy remains 1:1 version lock, not dynamic sidecar negotiation. Exact-selected-source local dev-sidecar revalidation passed and is recorded below and in `plans/2026-07-12-proportional-workflow-policy-plan.md`; no release artifact built from the new source has been built, published, or proven.

## Current Evidence

- Published upstream commit `41d309a55549038fe99669670735ffda34584d79` is reachable from the task-scoped branch and is runtime-source-equivalent to its validated parent except for `.opencode/command/commit.md`.
- The forced `linux-x64` selected-source build passed with stamp source/gitlink `41d309a55549038fe99669670735ffda34584d79`, identity hash `64E61230D693236F3C76D25C1603E1AC0B8810362CE5F0EBF3340B38447B600E`, source-lock SHA-256 `25047d9bbbe2ec453af514f25e7df00cd9b505e0d97bcbc5b006265c969722aa`, and normalization-plan fingerprint `21eefd4b3257ed0300b0e64f5d3aea02d2b7dda9a858599fb91eca0477511ac1`. The executable SHA-256 is `682d91517aa8799853eb8ba9ae4b85d2bd60e3c143a8b0018e5eae605b3ecd8d`, mode `0755`, and size `150386816` bytes.
- Focused SidecarEnsure tests passed 323 with 1 Windows-only skip; the final fast suite passed 1,986 with 1 Windows-only skip; helper-driven `Risk=RuntimeSidecar` passed 52/52. This is local dev-artifact/runtime proof, not release, OAuth/provider, GUI/UI, or live Windows/managed-WSL proof.

## Decision

OpenCodeAvalonia first-release runtime support is 1:1 with this repository's custom OpenCode sidecar.

One OpenCodeAvalonia repo version supports one repo-pinned custom sidecar identity: the recorded `upstream/opencode` gitlink/source lineage plus the selected custom sidecar version/provenance for that repo version. For this repo state, the selected accepted runtime identities are release `1.16.2-avalonia.20260608.1` and stamped dev `1.16.2-avalonia.dev`. The built-in runtime is not a dynamic compatibility client for arbitrary OpenCode sidecar versions.

Runtime proof happens at research and development time:

- source research validates the upstream/custom-fork route and event semantics for the recorded gitlink;
- dev/live validation proves the selected current-RID custom sidecar artifact built from this repo exposes those researched semantics;
- when the sidecar version, gitlink, source lineage, or resolver pin changes, the task making that change must reevaluate and record the affected sidecar truth statements.

The product runtime must not add capability negotiation, route matrices, or fallback layers merely to support unknown sidecar versions. Operational route-state latches may still exist to fail closed on missing, malformed, or stale route behavior in the selected sidecar, but they are safety guards for the repo-owned sidecar path, not a promise of multi-version sidecar compatibility.

## Scope

This decision narrows earlier custom-sidecar and artifact-intake wording:

- `1.16.2-avalonia.*` is a custom family marker, not permission to accept arbitrary custom suffixes as support-equivalent.
- App-local dev sidecars and override artifacts are supported only when they are the repo-selected custom sidecar identity for the current task/repo version.
- Host-provided `ServerEndpoint` remains an advanced external-server escape hatch. It is not the normal supported path, not a bypass around repo-pinned sidecar identity, and not a reason to add current runtime support for arbitrary standalone OpenCode servers.
- Future standalone or multi-version OpenCode sidecar compatibility is deferred. It requires explicit promotion, a compatibility/version policy, and its own validation plan.

## Consequences

Agents should stop treating sidecar truth as an open runtime-negotiation problem for first-release work. For the current parity sequence, implementation should depend on the repo-pinned custom sidecar semantics that were researched and proven for this repo version.

New upstream/runtime seams still require artifact proof, but that proof is against the repo-selected runnable custom sidecar artifact, not a dynamic matrix of possible sidecar versions.

Work Unit 1 of `plans/2026-05-03-first-release-parity-implementation-plan.md` should not introduce a new `/global/capabilities` route merely to negotiate arbitrary sidecar support. A new upstream capability or snapshot route may be proposed later only if it is independently justified for the repo-pinned sidecar contract, code reduction, or coherent bootstrap semantics, and it must still follow the upstream/source artifact gate.
