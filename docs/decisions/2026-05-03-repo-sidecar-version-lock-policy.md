# Repo Sidecar Version Lock Policy

Date: 2026-05-03

## Status

Accepted. Supersession note: exact validated product/alignment commit `dd659cf844d71f2b6a37bdee602b9dc3736bf77a` records the source/gitlink lineage at published, buildable upstream commit `737a16a012f4c08a5234e00b2d77ac1fd883fccf`; subsequent task-branch commits are docs-only handoff evidence and do not alter that validated product state. Its parent `1057d1e051942c572d5c329af5eeb1aa1a86ba02` remains the historical GPT-5.6 behavior commit. The selected release identity remains `1.16.2-avalonia.20260608.1` and stamped dev remains `1.16.2-avalonia.dev`; the policy remains 1:1 version lock, not dynamic sidecar negotiation. Exact-gitlink local current-RID dev-artifact/runtime proof passed against `737a16a012f4c08a5234e00b2d77ac1fd883fccf`. No release artifact built from that source has been built, published, or proven; release-artifact availability is not claimed.

## Current Evidence

- The app-local `linux-x64` dev sidecar reported `1.16.2-avalonia.dev`; its provenance stamp recorded source/gitlink `737a16a012f4c08a5234e00b2d77ac1fd883fccf`, and the executable had SHA-256 `4766f910c153198f1b691bec12c9f373083fa02925b45b0dbf5a0c5a7f77d99d`, mode `0755`, and size `150366336` bytes.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed 1,512 tests across six assemblies with 0 failed and 0 skipped.
- `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"` passed all 45 matching `Runtime.Tests` tests with 0 failed and 0 skipped. Its live selected-binary fake-provider coverage included process/readiness/version/authenticated health, session/event routes, stream/cancel/fork/follow-up, leasing/isolation, catalog/context/turn boundaries, shutdown, and clean task-owned process hygiene.
- This evidence satisfies the local dev-artifact/runtime gate for this exact parent/source lineage. It is not real OAuth/provider, GUI, immutable release-artifact, or release-publication proof.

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
