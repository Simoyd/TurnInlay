# Repo Sidecar Version Lock Policy

Date: 2026-05-03

## Status

Accepted. The selected gitlink and both operational pins advance to published upstream commit `c86798d049182404ac3308e7a2719a80ca67b329` on `origin/avalonia/compaction-memory-windowing`. It extends the prior resumed-Task and row-local compaction lineage with bounded transcript windows, exclusive legacy indexing, revision-fenced archive recall, bounded current-turn facts, fail-closed repair semantics, message counters normalized through the emitted transport schema, optional turn fields omitted consistently before exact turn counting, exact two-unit/two-byte declarations for emitted empty transcript and turn arrays, operator-promoted legacy-fit bounds of 80 million text code units and 80 MiB decoded bytes while retaining the existing message, part, and descriptor caps, chronological `(created time, ID)` range ownership for imported legacy IDs that are not lexically ordered, and bounded paged count recomputation when one legacy prompt span contains multiple compaction markers. The selected release identity remains `1.16.2-avalonia.20260608.1` and stamped dev remains `1.16.2-avalonia.dev`; the policy remains 1:1 version lock, not dynamic sidecar negotiation.

## Current Evidence

- Both parent commits are published and retain their separately recorded source, deterministic, selected-artifact, fast-suite, and risk evidence; that evidence is not attributed to the new merge commit.
- The resumed-Task candidate passed its deterministic Runtime/Controls suites, selected-sidecar 54/54 risk group, and one approved real-provider fresh/resumed observation before integration.
- Exact combined-source proof for `fa96147280336cf82c3d5befdb13f8a9571e84b8` passed: the solution build produced 0 warnings/errors, the canonical fast suite passed 2,270 with four Windows-only skips, `Risk=RuntimeSidecar` passed 54/54, and `Risk=TranscriptScroll` passed 18/18. The selected executable SHA-256 is `5d2d0d002b528e5fee2e853e404ebcf4e71880677d86e4d54840cc6bb3fdf230`; its stamp SHA-256 is `678270d2f7f65f6e27ffbc52c3088e48e9ff50c54f2be6bb41745abf15d0c838`. The route-specific selected-binary third-compaction response remains unclaimed because no matching live test is present.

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
