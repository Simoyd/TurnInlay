# Repo Sidecar Version Lock Policy

Date: 2026-05-03

## Status

Accepted policy; candidate source advancement validation in progress. The active resumed-Task candidate advances the selected gitlink and both operational pins from published commit `41d309a55549038fe99669670735ffda34584d79` to published commit `f6211c5e223b8f3a322d7b9ee2858025126145a2` on `avalonia/resumed-task-turn-boundary`. The selected release identity remains `1.16.2-avalonia.20260608.1` and stamped dev remains `1.16.2-avalonia.dev`; the policy remains 1:1 version lock, not dynamic sidecar negotiation. The candidate commit adds the private exact Task child-turn metadata contract and is now reachable for the parent gitlink; selected-source sidecar revalidation must still pass before this status can return to an unqualified accepted source state.

## Current Evidence

- Published upstream commit `41d309a55549038fe99669670735ffda34584d79` remains reachable and retains its earlier exact-source build/suite evidence.
- Candidate commit `f6211c5e223b8f3a322d7b9ee2858025126145a2` is published and reachable on `origin/avalonia/resumed-task-turn-boundary`; the parent candidate records the matching gitlink and operational pins. Its focused Bun test is blocked because the existing checkout lacks `@opentui/solid/preload`; no dependency installation is authorized.
- Candidate deterministic Runtime/Controls regressions pass and the solution builds with sidecar provisioning disabled. Exact-source sidecar provisioning, selected-sidecar tests, canonical fast/risk suites, and real-provider proof remain pending and cannot reuse the prior artifact evidence.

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
