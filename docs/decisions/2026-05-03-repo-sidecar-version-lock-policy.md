# Repo Sidecar Version Lock Policy

Date: 2026-05-03

## Status

Accepted. Local merge `b49bd35920761a1d119f7e431086ef772521c75e`, with parents `d524aa5140a016e7a8c43c96723145271b2adee0` then `77fa9bc6c8dadc01eb052cbf9a40d04f080c4e29`, records published upstream source/gitlink and both operational pins at `737a16a012f4c08a5234e00b2d77ac1fd883fccf`. The merge tree is content-preserving relative to the accepted candidate that passed cumulative review, remediation, normalized exact-source build proof, and selected-binary runtime validation, so that evidence applies to the merge. Upstream parent `1057d1e051942c572d5c329af5eeb1aa1a86ba02` remains the historical GPT-5.6 behavior commit. The selected release identity remains `1.16.2-avalonia.20260608.1` and stamped dev remains `1.16.2-avalonia.dev`; the policy remains 1:1 version lock, not dynamic sidecar negotiation. The earlier local/unpushed state remains historical evidence, but its task-specific no-push restriction was superseded by the user's explicit bare `push` authorization on 2026-07-12. The commit containing this update is the authorized integration payload; exact remote integration, guarded protected-root sync/gitlink alignment, and cleanup results are reported in the external Git handoff rather than predicted here. No release artifact built from that source has been built, published, or proven; release-artifact availability is not claimed.

## Current Evidence

- The app-local `linux-x64` dev sidecar used to validate the content now recorded by `b49bd35920761a1d119f7e431086ef772521c75e` reported `1.16.2-avalonia.dev`; its stamp recorded source/gitlink `737a16a012f4c08a5234e00b2d77ac1fd883fccf`, identity hash `C8C579D37CB168C2561D5E00A900E9A304B78FA968FDE2A77A37AB6DA1760183`, source-lock SHA-256 `25047d9bbbe2ec453af514f25e7df00cd9b505e0d97bcbc5b006265c969722aa`, and normalization-plan fingerprint `21eefd4b3257ed0300b0e64f5d3aea02d2b7dda9a858599fb91eca0477511ac1`. The executable had SHA-256 `16f3df688069b0ad3c4daf430f0c96cd74a1a32edc39e5f35027b1bd9e6ee760`, mode `0755`, and size `150370432` bytes.
- The final forced exact-selected-source build passed with frozen install and normalization evidence; the selected checkout stayed clean and aligned. The fast suite passed 1,986 tests with 1 Windows-only skip, and `Risk=RuntimeSidecar` passed all 52 matching tests. No task-owned process remained.
- This evidence satisfies the local dev-artifact/runtime gate for this exact merged content/source lineage. Subsequent docs-only reconciliation does not stale it. It is not real OAuth/provider, GUI/UI, live Windows/managed-WSL, immutable release-artifact, or release-publication proof.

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
