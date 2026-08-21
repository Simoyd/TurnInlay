# Repo Sidecar Version Lock Policy

Date: 2026-05-03

## Status

Accepted and narrowed by `docs/decisions/2026-07-16-exact-dev-sidecar-immutable-launch.md`. The selected gitlink and both operational pins now identify local upstream commit `66744099780f2a379219f23a4eb972e73a91a00f`; the built-in identity is stamped dev `1.18.20-avalonia.dev`. The active v1.18.20 update ledger has closed exact-source, forced current-RID artifact, detached-authority, and live Runtime proof while preceding compaction/permission ledgers remain component evidence. Earlier selected commits, executable hashes, and release identities remain historical rather than current resolver acceptance proof. The policy remains a 1:1 version/source/hash lock, not dynamic sidecar negotiation.

## Historical Evidence From Earlier Selected Identities

- In the earlier integration recorded by this decision, both then-selected parent commits were published and retained their separately recorded source, deterministic, selected-artifact, fast-suite, and risk evidence; that historical evidence is not attributed to either the former merge commit or final local-only `ef0d4a3c709b22de11ef8b722e325227d17ff196` identity.
- The then-current resumed-Task candidate passed its deterministic Runtime/Controls suites, selected-sidecar 54/54 risk group, and one approved real-provider fresh/resumed observation before that earlier integration. Those results are historical only and do not claim real-provider validation for final local-only `ef0d4a3c709b22de11ef8b722e325227d17ff196`.
- Historical exact combined-source proof for `fa96147280336cf82c3d5befdb13f8a9571e84b8` passed: the solution build produced 0 warnings/errors, the canonical fast suite passed 2,270 with four Windows-only skips, `Risk=RuntimeSidecar` passed 54/54, and `Risk=TranscriptScroll` passed 18/18. Its executable and stamp digests remain historical evidence for that former selected identity only and do not prove the current source/artifact.

## Decision

OpenCodeAvalonia first-release runtime support is 1:1 with this repository's custom OpenCode sidecar.

One OpenCodeAvalonia repo version supports one repo-pinned custom sidecar identity: the recorded `upstream/opencode` gitlink/source lineage, stamped dev version `1.18.20-avalonia.dev`, current RID, executable name/hash, and required build provenance. The built-in runtime is not a dynamic compatibility client for arbitrary OpenCode sidecar versions and does not accept release-version-only identity.

Runtime proof happens at research and development time:

- source research validates the upstream/custom-fork route and event semantics for the recorded gitlink;
- dev/live validation proves the selected current-RID custom sidecar artifact built from this repo exposes those researched semantics;
- when the sidecar version, gitlink, source lineage, or resolver pin changes, the task making that change must reevaluate and record the affected sidecar truth statements.

The product runtime must not add capability negotiation, route matrices, or fallback layers merely to support unknown sidecar versions. Operational route-state latches may still exist to fail closed on missing, malformed, or stale route behavior in the selected sidecar, but they are safety guards for the repo-owned sidecar path, not a promise of multi-version sidecar compatibility.

## Scope

This decision narrows earlier custom-sidecar and artifact-intake wording:

- Historical `1.16.2-avalonia.*` naming was a custom family marker, not permission to accept arbitrary custom suffixes as support-equivalent.
- App-local dev sidecars and override artifacts are supported only when they are the repo-selected custom sidecar identity for the current task/repo version.
- Host-provided `ServerEndpoint` remains an advanced external-server escape hatch. It is not the normal supported path, not a bypass around repo-pinned sidecar identity, and not a reason to add current runtime support for arbitrary standalone OpenCode servers.
- Future standalone or multi-version OpenCode sidecar compatibility is deferred. It requires explicit promotion, a compatibility/version policy, and its own validation plan.

## Consequences

Agents should stop treating sidecar truth as an open runtime-negotiation problem for first-release work. For the current parity sequence, implementation should depend on the repo-pinned custom sidecar semantics that were researched and proven for this repo version.

New upstream/runtime seams still require artifact proof, but that proof is against the repo-selected runnable custom sidecar artifact, not a dynamic matrix of possible sidecar versions.

Work Unit 1 of `plans/2026-05-03-first-release-parity-implementation-plan.md` should not introduce a new `/global/capabilities` route merely to negotiate arbitrary sidecar support. A new upstream capability or snapshot route may be proposed later only if it is independently justified for the repo-pinned sidecar contract, code reduction, or coherent bootstrap semantics, and it must still follow the upstream/source artifact gate.
