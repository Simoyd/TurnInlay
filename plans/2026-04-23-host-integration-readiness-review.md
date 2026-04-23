# 2026-04-23 Host Integration Readiness Review

## Status
Completed

## Why This Plan Exists
The user requested a fresh six-lane review before starting host development, with the goal of making the repo as solid as possible before the Reference Integration Slice.

This plan captures the review tracks, findings, and any readiness work that should be considered before moving into host implementation.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/architecture/repo-map.md`
- `docs/reference/control-contract.md`
- `docs/architecture/upstream-opencode-investigation.md`
- `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md`
- current code under `src/`
- current tests under `tests/`
- current sample paths under `samples/`

## Review Rules
- Preserve the control-first ADE framework foundation boundary.
- Treat the black-box control path as the supported near-term host path.
- Keep advanced host-provided session mode preview/deferred unless the review finds a blocker that requires changing that stance.
- Do not turn sample orchestration or sample host code into product authority.
- Focus on risks and hardening work that would materially improve host-integration readiness.

## Six-Agent Review Checklist
- [x] status: done | owner: Agent 1 | file scope: `src/OpenCodeAvalonia.Core`, `docs/reference/control-contract.md`, contract tests | deliverable: review host-facing contracts for gaps before host integration | verification: compared code, tests, and docs | blocker: none | done-when: contract readiness risks are explicit
- [x] status: done | owner: Agent 2 | file scope: `src/OpenCodeAvalonia.Controls`, control tests, control docs | deliverable: review control embedding, lifecycle, UX, accessibility, theming, and host hookup readiness | verification: compared code, tests, and docs | blocker: none | done-when: control readiness risks are explicit
- [x] status: done | owner: Agent 3 | file scope: `src/OpenCodeAvalonia.Runtime`, runtime tests, upstream investigation docs | deliverable: review runtime startup, transport, sidecar packaging, restore, cancellation, and failure readiness | verification: compared code, tests, and docs | blocker: none | done-when: runtime readiness risks are explicit
- [x] status: done | owner: Agent 4 | file scope: `samples/`, sample-related docs/plans, product boundary docs | deliverable: review sample orchestration and sample host design before implementation | verification: compared planned sample behavior against boundary docs | blocker: none | done-when: sample design risks are explicit
- [x] status: done | owner: Agent 5 | file scope: tests, validation docs, solution/package metadata | deliverable: review validation, packaging, CI/release readiness, and missing smoke/perf coverage before host integration | verification: compared current validation against expected matrix | blocker: none | done-when: validation readiness risks are explicit
- [x] status: done | owner: Agent 6 | file scope: authority docs, decisions, README, active plans | deliverable: review repo-truth consistency, documentation drift, and integration sequencing | verification: compared durable docs against current implementation truth | blocker: none | done-when: docs/sequencing readiness risks are explicit

## Synthesis
The repo is close to the Reference Integration Slice, but the review does not support calling it perfect yet. The black-box control/runtime path is strong enough to continue, but one narrow hardening/design gate should close before host development starts.

Top pre-host hardening items:
- make session change notifications carry a change set or flags so coalesced refreshes cannot hide approval/question/transcript lanes from hosts
- make public control events UI-thread safe, or explicitly document background-safe event semantics and provide UI-safe alternatives
- gate concurrent `StartAsync` calls and reset races; dispose any session that starts successfully but fails to bind
- make host-bridge approval/question awaits reset-aware so abandoned host tasks cannot retain stale control/session state indefinitely
- align programmatic prompt submission with `AllowUserInput` and block uninitialized, faulted, and disposed states unless intentionally supported
- add runtime command failure recovery for submit, cancel, approval response, and question response commands so failed HTTP calls do not leave stale local state
- define event-vs-`HostBridge` precedence for approvals/questions and external opens to prevent double handling
- write a short Reference Integration Slice implementation design before sample code, including workspace selection, storage root policy, autosave posture, approval/question UX, OS external-open behavior, and smoke coverage

Validation/package work explicitly deferred until after host integration:
- add CI for deterministic build/test lanes on Windows, Linux, and macOS
- add package metadata and a first `dotnet pack` validation path
- split deterministic tests from real sidecar smoke tests with traits or an opt-in environment gate
- decide whether prerelease runtime distribution remains cache/download-first or starts bundling native sidecars into the runtime package

Validation run after review synthesis:
- `dotnet build OpenCodeAvalonia.sln` passed
- `dotnet test OpenCodeAvalonia.sln --no-build` passed

Explicit sample stance:
- sample code should demonstrate black-box control embedding, host-mediated approval/question decisions, external-open delegation, and tool activity visibility
- sample code must not introduce a sample-only host tool override/control framework or imply that v1 supports normalized host tool mediation

Confidence: `84%` that the repo is ready to begin host/sample work after the narrow hardening/design gate above. Confidence without that gate is lower because sample code would be likely to encode workarounds or ambiguous host patterns.

## Follow-Up Execution
The recommended hardening/design gate was completed in `plans/2026-04-23-pre-host-integration-hardening-plan.md`. The sample/reference implementation design now lives in `plans/2026-04-23-reference-integration-slice-design-plan.md`.

## Detailed Findings By Lane

### Agent 1: Core Contracts
- Medium-high: `OpenCodeSessionChangedEventArgs` carries a single `OpenCodeSessionChangeKind`, while runtime refresh coalescing can overwrite queued kinds and hide specific approval/question/transcript lanes from hosts.
- Medium: `HostBridge` and public events can both observe the same approval/question/external-open action, but the precedence and handling contract is not explicit.
- Medium: question responses are positional and do not carry stable prompt or option ids, so hosts must preserve prompt ordering exactly.
- Medium-low: external-open requests do not carry source/correlation metadata such as message id, session id, or tool call id, which limits host audit/policy decisions.
- Low: snapshot DTOs are versioned and runtime-tested, but core contract tests mostly cover happy-path JSON round trips rather than unknown/forward-compatible payload behavior.

### Agent 2: Avalonia Control Embedding
- High: public control events can be raised from background continuations after `ConfigureAwait(false)`, which is unsafe for typical Avalonia host UI subscribers.
- High: fire-and-forget approval/question `HostBridge` tasks can outlive `ResetAsync()` if the host never completes them; stale completion guards prevent wrong-session mutation but not retention.
- High/medium: concurrent `StartAsync()` calls or `StartAsync()` racing with reset/session assignment can start multiple runtime sessions and leak a started session if binding fails.
- Medium: programmatic `SubmitPromptAsync(...)` does not currently respect `AllowUserInput` and permits questionable states such as `Uninitialized`, `Faulted`, and `Disposed` under the shared submission rule.
- Medium: public UI-affecting methods such as `SetDraftText`, `AppendDraftText`, `FocusComposer`, and `Session` assignment assume UI-thread callers.
- Medium: external-open behavior can double-handle when both event subscribers and `HostBridge` are present; URL classification also accepts schemes like `httpx:` because it uses prefix matching.
- Medium: accessibility and theming hooks are not yet sample-host-ready; key surfaces still lack explicit automation names and resource-key-driven styling.
- Medium-low: markdown/render caches are bounded by entry count rather than rendered size, so one huge markdown/code block can still create large view-model graphs.

### Agent 3: Runtime Readiness
- High: failed submit/cancel/approval/question commands can leave local runtime state stale after a failed HTTP request.
- Medium-high: runtime refresh coalescing stores only one queued change kind even though `RefreshAllAsync(...)` reloads multiple lanes.
- Medium: the supported sidecar path still depends on online GitHub acquisition unless the host/app supplies app-local runtime assets.
- Medium: sidecar cache accepts an existing binary without checksum/signature/manifest validation; this is documented as deferred but remains a release posture gap.
- Medium: `ServerEndpoint` is public but remote auth/header/TLS policy remains unhardened and should stay out of sample-host UX unless explicitly marked experimental.

### Agent 4: Sample/Reference Design
- High: the sample implementation needs a tiny written design before code so workspace, storage, startup, approval, and orchestration choices do not become accidental product authority.
- Medium-high: sample/tool wording was ambiguous; v1 must show tool activity visibility and approval/question boundaries, not host tool override/control mediation.
- Medium: sample workspace and storage UX needs a minimal policy before implementation, including workspace selection, optional autosave, and a clearly sample-owned storage root.
- Medium: sample startup should demonstrate black-box mode only and should not duplicate runtime/session responsibilities in sample orchestration.
- Medium: sample host needs concrete approval/question and external-open affordances, with OS delegation rather than embedded viewers.
- Medium: sample smoke coverage needs to be defined before implementation.

### Agent 5: Validation, Packaging, And Release Readiness
- High: no CI workflow exists yet.
- High: product projects are not package/release-ready; package metadata and pack validation are missing.
- Medium-high: runtime sidecar resolution is implemented, but native sidecar assets are not currently packaged by project metadata.
- Medium-high: external sidecar downloads are version-pinned but not integrity verified.
- Medium: cross-platform validation is mostly declarative without CI execution on Windows, Linux, and macOS.
- Medium: real sidecar smoke tests are valuable but fragile as default test lanes and should eventually be separated from deterministic tests.
- Medium: sample smoke coverage cannot exist until the sample projects land.

### Agent 6: Docs And Sequencing
- High: sample/tool mediation wording needed to be narrowed so host integration does not imply a deferred product seam.
- Medium-high: the Reference Integration Slice needed a detailed implementation plan before host work starts.
- Medium: simultaneous active plans can confuse implementers; focused plans should clearly state their relationship to the broader active plan.
- Medium-low: the older broad roadmap checklist had stale unchecked items for work now completed in lock plans.
- Medium-low: README runtime packaging language needed to distinguish app-local sidecar support from cache/download fallback.

## Locked Follow-Up From User Answers
- Change notifications should use a flags-based `OpenCodeSessionChangeKind` posture.
- Public `OpenCodeControl` events should be raised on the Avalonia UI thread.
- When `HostBridge` is set, it is the handler and events are notifications; when no `HostBridge` is set, events and built-in inline UI remain the host interaction path.
- Runtime command failure recovery should set error state, force a refresh, and only remain `Faulted` if refresh cannot recover.
- Focused regression tests for the hardening fixes belong in the pre-host gate; CI/package/full release-regression posture is deferred until after host integration.

## Explicitly Deferred Until After Host Integration
- CI workflow and cross-platform build/test matrix
- NuGet/package metadata and `dotnet pack` validation
- native sidecar bundling policy and package include rules
- checksum/signature/manifest validation for downloaded or cached sidecars
- deterministic-vs-real-sidecar smoke test taxonomy for release lanes
- full release-readiness regression matrix

## Existing Deferred Product Items That Remain Deferred
- advanced host-provided `Session` hardening
- host tool override/control mediation
- secured remote `ServerEndpoint` auth/header hardening
- broader autosave-discovery convenience APIs
- full accessibility/theming maturity beyond the minimal sample-host hardening pass
- deep markdown/code-block size-based rendering limits beyond the current bounded-entry caches
- stable prompt/option ids for multi-question responses unless sample implementation proves they are needed now
- richer external-open source/correlation metadata unless sample implementation proves it is needed now
