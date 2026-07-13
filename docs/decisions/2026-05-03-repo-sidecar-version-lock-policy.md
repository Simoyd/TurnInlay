# Repo Sidecar Version Lock Policy

Date: 2026-05-03

## Status

Accepted. The selected source/gitlink and both operational pins advance to published upstream merge commit `7a57a52fdb6d6f85cd56032daf03fadecfed1bdb` on `Simoyd/opencode` branch `ai/compaction-region-range`. Its first parent `2d657c4b54276b3909d6106d3ef2e6767659b006` provides row-local, fail-closed compacted-range recall; its second parent `41d309a55549038fe99669670735ffda34584d79` carries the root sidecar lineage, including frozen Bun install repair, GPT-5.6 Codex limits, and local-only developer commit-command behavior. The selected release identity remains `1.16.2-avalonia.20260608.1` and stamped dev remains `1.16.2-avalonia.dev`; the policy remains 1:1 version lock, not dynamic sidecar negotiation. Exact-selected-source local dev-sidecar validation passed for the combined source as recorded below; no release artifact built from this source has been built, published, or proven.

## Current Evidence

- The exact `41d309a55549038fe99669670735ffda34584d79` build hashes and 323/1,986/52 validation counts remain pre-merge evidence for that parent only; they are not attributed to `7a57a52fdb6d6f85cd56032daf03fadecfed1bdb`.
- The exact `2d657c4b54276b3909d6106d3ef2e6767659b006` focused compaction tests and fast-suite results remain pre-merge evidence for that parent only; its selected-artifact proof was blocked by the frozen-lock mismatch corrected in the root lineage.
- Combined-source proof for `7a57a52fdb6d6f85cd56032daf03fadecfed1bdb` passed: focused SidecarEnsure 324/325 with one Windows-only skip, a forced exact-selected-source `linux-x64` build, canonical fast validation with 2,024 passed and four Windows-only skips, `Risk=TranscriptScroll` 18/18, and helper-driven `Risk=RuntimeSidecar` 53/53.
- The live sidecar risk group does not currently call `/session/{sessionID}/compacted_range`; therefore these results prove selected artifact identity and the existing live risk surface, not the new route's third-compaction row-local response. That route-specific selected-binary assertion remains unclaimed until a matching live test is added and run.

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
