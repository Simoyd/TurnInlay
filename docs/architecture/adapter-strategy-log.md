# Adapter Strategy Log

Last updated: 2026-04-22

## Supersession Note
This is a historical strategy log from the first implementation wave. Current adapter/runtime truth is summarized in `docs/architecture/current-state.md`, detailed in `docs/reference/control-contract.md`, and routed through `plans/README.md`.

This running log captures user answers and resulting adapter-strategy decisions as they are made.

## Current Status
- initial user decisions recorded
- six-agent xhigh review complete
- see `docs/architecture/adapter-strategy-decision-surface.md` for the current locked direction and remaining open questions

## 2026-04-22 Conversation Notes
- The current blocker is terminology clarity rather than a product-boundary disagreement.
- User asked for clarification on `adapter`, `upstream server`, and the decision framing before answering strategy questions.
- Next discussion step should use plain-language questions tied to concrete runtime shapes rather than transport jargon.

## Recorded User Answers

### Runtime topology direction
- User prefers the first working experience to be `start OpenCode for me` rather than `connect to an already-running OpenCode`.
- This implies the first runnable path should include local runtime bootstrapping somewhere in repo-owned code.

### Packaging and boundary direction
- User wants the first orchestration path to stay very bare bones for this planning pass.
- User does not want ADE feature planning expanded yet.
- User wants the repo to keep in mind a future minimal supported bare-bones ADE experience, but not let that future concern pull current planning into ADE-shell work now.

### Startup code location
- User wants the first `start OpenCode for me` path to live in reusable product code rather than sample-only glue.
- Working interpretation: a reusable runtime adapter or launcher package is likely needed under `src/`, while the control boundary still remains separate from orchestration and shell concerns.

### Session restore direction
- User does not want first-pass resume to depend on an already-running live OpenCode session.
- User wants a way to get context out of the control or session and set context back in later.
- User described the desired experience as saving session data to a file when the control closes and later restoring that context for an individual agent.
- Working interpretation: host should still own file location and persistence policy, but product code likely needs a serializable session snapshot import or export seam.
- User prefers that snapshot seam to be exposed through the `UserControl` API itself rather than through a directly consumed session layer.

### Capability baseline direction
- User wants the runtime-facing slice to cover the full underlying OpenCode CLI capability set, including tools and approvals.
- User does not need the wide-layout right-side panel now.
- User does want the control to expose enough data now so a future side panel can be built without reopening the core contract.
- User prefers to build most of the visible UI now rather than only exposing broader data and events.
- User marked all of the following as first-pass visible must-haves: transcript and composer, approval UI, tool activity UI, model picker, reasoning view, compaction markers, diagnostics, and message actions.

### Startup input direction
- User prefers the built-in black-box startup path to require a workspace path plus an optional set of runtime options.
- Working interpretation: the host should have a low-friction default path, but still be able to override runtime details when needed.

### Development runtime source direction
- User chose to use the repo-local `upstream/opencode` checkout as the development backing runtime source for the first runtime smoke path.
- Working interpretation: the first five execution steps should prove the runtime seam before solving consumer-facing runtime acquisition or packaging.

### Snapshot fidelity direction
- User wants snapshot restore to preserve as much state as possible rather than only the visible transcript.
- User called out virtualization and likely disk-backed storage as part of the needed long-session story.
- This creates a follow-up boundary question because current docs still place persistence policy with the host.
- User chose a shared boundary for disk persistence: the control or runtime package can own snapshot or cache format details, while the host still chooses the base storage root.
- User chose `stable resume point` as the first restore guarantee if exact in-flight runtime continuation is not practical.
- Working interpretation: restore should preserve full conversation and important metadata, then continue cleanly from the last stable point rather than trying to resume arbitrary in-flight runtime internals.

### Packaging and distribution direction
- User is thinking in terms of a NuGet-distributed Avalonia product rather than a repo-local developer-only integration.
- User is unsure whether upstream OpenCode will eventually expose a packaging path that this repo can reuse.
- Until that exists, user is leaning toward building or including the OpenCode runtime dependency through this repo's own packaging story.
- User wants the first shipping story to aim for a self-contained package, but only as an interim posture if no usable upstream OpenCode NuGet dependency exists.
- If upstream OpenCode later exposes a suitable NuGet package, user wants this repo positioned to depend on it rather than remaining permanently self-bundled.
- For the interim self-contained path, user prefers bundling runtime assets rather than requiring a separate companion package.

### Advanced host mode direction
- User wants the public contract to keep an advanced escape hatch for power users.
- Working interpretation: the primary supported path stays black-box, but the design should leave room for advanced hosts to plug in their own runtime or session path later.
- User later chose to defer that advanced path from the first five implementation steps so it stays tracked in the broader plan without widening the immediate execution scope.

### Framework direction
- User prefers the latest stable .NET LTS supported by the latest stable Avalonia line.
- If Avalonia has an LTS line, prefer that line for the first implementation wave.

### Upstream hook direction
- User prefers adding upstream hooks early rather than strictly consuming the existing API surface first.
- Working interpretation: the fork should still stay disciplined and generic, but a small early seam set is acceptable if it produces a cleaner .NET integration, better packaging posture, or cleaner restore support.
- User marked all of the following as worth early upstream work during initial strategy: programmatic startup, snapshot import or export, richer event stream support, tool or approval hooks, and model or metadata hooks. Later v1 planning narrowed that stance: approval hooks and tool activity visibility remain relevant, while host tool override/control hooks are deferred until explicitly promoted.

## Current Working Interpretation
- Shift the primary supported embedding story toward one black-box control API.
- Allow the first runnable path to bootstrap a local OpenCode runtime.
- Put that local runtime bootstrap path in reusable product code rather than sample-only code.
- Keep orchestration logic intentionally thin and replaceable while the contract proves out.
- Use a shared persistence boundary where the host provides storage root or policy inputs while product code owns snapshot or cache format and restore mechanics.
- Target a stable-resume restore contract rather than exact in-flight runtime continuation for the first pass.
- Treat side-panel UI as deferred, but design data exposure now so later UI can subscribe without contract churn.
- Plan for broader first-pass visible UI coverage, including tools and approvals, while still excluding the separate wide-layout side panel for now.
- Use a startup shape centered on `workspace path + optional runtime options` rather than forcing full explicit configuration.
- Aim for a self-contained shipping story unless upstream later provides a usable NuGet dependency path.
- If self-contained shipping is needed first, keep bundled runtime assets behind the runtime package boundary rather than the control package boundary.
- Keep an advanced host escape hatch in the contract even while optimizing the primary supported path around the built-in black-box experience.
- Prefer a small early upstream seam set when it materially improves the supported runtime, restore, or packaging path.
- Treat the early seam set as broad but still generic: startup, restore, events, approval mediation, and model metadata all matter to the intended supported experience; host tool override/control is deferred for v1 unless a future generic runtime hook is explicitly promoted.
- Defer broader sample-ADE planning until a later pass.

## Six-Agent Review Synthesis
- The black-box control path and the advanced escape hatch need explicit mutual exclusivity and lifecycle rules.
- Snapshot semantics must live below the control API even if the control offers convenience passthrough methods.
- The supported capability set should be expressed as a normalized envelope, not as a promise of raw CLI parity.
- The first visible control pass should be phased instead of treating every rich surface as equal-fidelity day-one UI.
- Runtime packaging should stay separate from the control package even if the downstream UX is self-contained.
- Existing upstream surfaces already cover startup basics, approvals, and model metadata reasonably well; the most credible early seam gaps are snapshot import or export and reusable startup. Host tool mediation remains a future/deferred seam rather than a v1 sample requirement, and session-scoped event cursor replay is not retained as a roadmap item from this historical log.
