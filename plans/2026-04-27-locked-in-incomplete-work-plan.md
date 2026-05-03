# Locked-In But Incomplete Work Plan

Date: 2026-04-27

## Supersession Note
This plan remains the historical inventory of locked incomplete work, but later work partially supersedes several entries. Use `plans/2026-04-28-post-route-boundary-gap-check-plan.md` and `plans/README.md` for the current gap state.

Known updates: visible context is the sample/debug path, `/turns` is landed for the current-RID dev slice, package metadata and first CI scaffolding exist, first RC is single/current-RID only, release-grade multi-RID sidecar publication is post-RC work, `SampleOrchestration` is rejected/not present, and the retained host-provided session/direct-runtime APIs are now classified as `EditorBrowsable(Advanced)` escape hatches.

## Purpose
Record work that docs, plans, contracts, or source have locked in as intended or required, but that is not complete yet and is not primarily a code-reduction/deknot task. This is the companion to `plans/2026-04-27-code-reduction-deknot-options-plan.md` and includes the follow-up six-agent refresh after latest `origin/dev` landed visible conversation/history context.

The point of this plan is completion integrity: agents must not report these areas as done merely because related scaffolding, local proof, fake-server proof, or historical plan checklists exist.

## Dispatch Evidence
- One broad xhigh audit identified six high-level incomplete categories.
- Six focused xhigh audits validated details across docs, plans, source, tests, sample host, runtime resolver, and public contracts.
- A later six-agent refresh found that visible context via `POST /session/{sessionID}/message` with `PromptInput.noReply = true` supersedes provider-only staged context as the sample/debug context-button completion path.
- Supersession note: later sidecar policy narrowed support to this repo's selected release `1.14.24-avalonia.20260427.1` or stamped dev `1.14.24-avalonia.dev` sidecar for the built-in runtime path. Historical official-sidecar or wildcard custom-family proof language is not current product proof; advanced external-server mode remains a separate explicit escape hatch.
- No implementation validation was run as part of the research-only agent passes.

## Current Judgment
The repo is at the start of the host interface stage, but several locked pieces remain incomplete or only locally proven. The most important correction from latest code/docs is that the sample context feature is no longer blocked by staged-context sidecar intake: it is implemented through visible conversation/history context on the normal no-reply message route through the custom sidecar path. Source-vs-artifact remains a major truth gap for provider-only staged context, compaction recall, filtered events, and future fork-only seams whenever a specific custom artifact has not been proven. The second biggest gap is release/reference readiness: the repo has a strong debug sample host and tests, not a finished package/release story.

Follow-up artifact proof note: `plans/2026-04-27-fork-sidecar-artifact-provenance-plan.md` records a local Windows x64 fork sidecar artifact built from `5a259e60eb27d570874a9a44c06c82829b2db093` with artifact version `1.14.24-avalonia.20260427.1`. The custom-sidecar-only lock and one-step dev workflow now make app-local current-RID custom sidecars the normal local development path, but a published multi-RID custom release remains incomplete.

## Locked-In Incomplete Categories

### 1. Provider-Only Staged-Context Sidecar Intake
Status: incomplete.

What is locked in:
- Hidden provider-only staged context is a real normalized runtime/control seam.
- It is no longer the sample/debug context-button completion path. The sample path now uses visible conversation/history context through OpenCode no-reply message append on the custom sidecar path.
- Unsupported sidecars must fail closed.
- Runtime source changes that product code depends on require runnable artifact intake, not source gitlink claims.

What is incomplete:
- The built-in resolver is now custom-sidecar-only and rejects official `anomalyco/opencode` binaries, but provider-only staged-context support is still advanced and artifact-specific.
- The durable local proof is current-RID custom sidecar proof, either app-local through the one-step dev workflow or explicit custom override when that is the support claim.
- Published multi-RID custom artifacts for this advanced seam are not proven.
- Cross-RID route-containing artifacts are not proven.
- Release cache/provenance and downloaded sidecar checksum/integrity policy are not implemented for a published downstream custom release.

Evidence paths:
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `samples/OpenCodeAvalonia.SampleHost/MainWindow.axaml.cs`
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSmokeTests.cs`
- `plans/2026-04-27-context-byte-injection-real-implementation-plan.md`
- `docs/decisions/2026-04-27-upstream-runtime-artifact-intake-gate.md`

Done when:
- A route-containing sidecar is either the documented default/fetchable supported artifact with provenance/cache handling and live validation for provider-only staged context, or staged context is explicitly locked as override/dev-source-only until release artifact work is done.
- Default-path and unsupported-artifact tests clearly distinguish official, custom, app-local, override, and dev-source paths.

Validation required:
- App-local custom sidecar smoke without `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` if sample/dev default support is claimed.
- Override proof tests only when an override artifact is intentionally used.
- Provider-once proof for the supported artifact path.
- Unsupported route tests for fail-closed behavior.
- Visible-context sample tests are not proof of provider-only staged context, and provider-only staged-context tests are not required to claim the current sample button works.

### 2. Real Automatic Compaction And Restored Collapse Proof
Status: incomplete or under-proven.

What is locked in:
- The control must only collapse transcript content from deterministic runtime-backed facts.
- Missing, inconsistent, imported-without-facts, historical, ambiguous, disabled-marker, and unmarked replay content must remain raw.
- Expanded `Working` and `Compacted` rows must reveal original transcript messages through the normal transcript UI, not summary-only substitute content.
- Compaction recall is optional, read-only, route-gated, and separate from collapse.

What is incomplete or suspect:
- Current deterministic collapse is OpenCodeAvalonia-side reconstruction over normalized facts, not a first-class upstream turn/compaction seam.
- Snapshot preservation is documented, but direct proof for exporting/importing a compaction-collapse-bearing session and reprojecting `Compacted`, nested `Working`, final output, and expansion state is thin.
- Positive live provider overflow replay collapse proof remains incomplete. A source test now proves `SessionCompaction.Service.process(...)` writes `compaction_replay` and `compaction_replay_source_message_id`, and the local fork binary is compiled with those metadata keys, but a packaged-binary provider overflow run has not been reproduced end to end.
- Older plan wording still describes a top-level prompt-first compaction projection that does not match current control behavior.

Evidence paths:
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`
- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`
- `tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeRuntimeSessionTests.cs`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`
- `tests/OpenCodeAvalonia.Core.Tests/OpenCodeContractsTests.cs`
- `plans/2026-04-26-compaction-collapse-summary-ui-plan.md`
- `docs/reference/control-contract.md`

Done when:
- Tests prove compaction-collapse snapshot export/import reprojects correctly from persisted facts.
- Negative cases cover missing summary, multiple markers, missing final output, non-ready state, later prompt crossing, and ambiguous overflow behavior.
- Any claim of automatic context-pressure compaction is backed by real runtime/source/artifact evidence, not sample staged-context proof.

Validation required:
- Runtime/control/core tests around compaction facts, snapshot roundtrip, raw fallback, and compaction recall.
- Live artifact proof only if runtime automatic compaction behavior is claimed beyond local deterministic tests.

### 3. Release Packaging, CI, And Runtime Provenance Readiness
Status: incomplete.

What is locked in:
- The repo is publicly positioned as a control-first ADE framework foundation.
- The sample host exists as a runnable debug container and baseline integration proof.
- Runtime sidecar startup is a supported product path.

What is incomplete:
- No GitHub Actions workflow exists.
- Product `.csproj` files do not carry package metadata such as `PackageId`, versioning, repository metadata, package readme/license, symbols, Source Link, or pack policy.
- `dotnet pack`/package content validation is not established.
- Cross-platform CI/build/test matrix is not implemented.
- Sidecar download integrity/signature/checksum stance is not implemented as a release policy.
- Runtime sidecar packaging and app-local/native asset rules remain under-specified for release consumers.

Evidence paths:
- `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md`
- `plans/2026-04-24-reference-integration-epic-closure-plan.md`
- `.github/`
- `src/OpenCodeAvalonia.Core/OpenCodeAvalonia.Core.csproj`
- `src/OpenCodeAvalonia.Runtime/OpenCodeAvalonia.Runtime.csproj`
- `src/OpenCodeAvalonia.Controls/OpenCodeAvalonia.Controls.csproj`
- `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs`

Done when:
- A release-readiness plan or implementation covers package metadata, `dotnet pack`, CI, sidecar provenance/integrity, cross-platform validation, and manual sample smoke expectations.
- Public README/status wording does not imply release assurances that are only local-history claims.

Validation required:
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- `dotnet pack` for packageable product assemblies once metadata is added.
- Cross-platform CI or explicit documented lack of CI.
- Manual or automated runtime sidecar matrix validation.

### 4. Sample/Reference Starter Truth
Status: incomplete/stale docs.

What is locked in:
- The sample host is a secondary starter/debug path, not the architecture authority.
- `SampleOrchestration` is rejected; repeated product-worthy integration glue belongs under `src/`, while sample-shell/demo convenience stays inside sample host projects.
- Host apps own workspace identity, persistence policy, approvals policy, shell UI, navigation, and business workflow.

What is incomplete or stale:
- Superseded 2026-05-02 Wave 6E: `docs/architecture/product-boundary.md` now rejects `OpenCodeAvalonia.SampleOrchestration` instead of presenting it as a planned deliverable.
- Some website/cold-start docs still say the sample/reference path is planned or in progress when `SampleHost` is landed but `SampleOrchestration` is not.
- Superseded 2026-05-01: the old no-arg SampleHost machine-specific workspace/autostart default was removed. The sample preferred model default remains a separate local starter convenience, not part of that stale no-arg default issue.
- The sample context button now appends visible conversation/history context through the custom sidecar's no-reply message route. Remaining internal staged-context naming or stale docs are risky because they can make future agents revive provider-only staging for the sample path.
- The visible-context payload controls are still debug chrome unless public starter docs intentionally promote them.

Evidence paths:
- `README.md`
- `docs/architecture/product-boundary.md`
- `docs/architecture/current-state.md`
- `docs/architecture/repo-map.md`
- `docs/reference/website-content-and-seo-handoff.md`
- `docs/architecture/cold-start-discovery-feature-considerations.md`
- `samples/OpenCodeAvalonia.SampleHost/*`
- `tests/OpenCodeAvalonia.SampleHost.Tests/*`

Done when:
- Docs consistently say `SampleHost` is landed as a debug-container starter and `SampleOrchestration` is rejected, not future sample-host scope.
- Public starter docs avoid machine-specific no-arg workspace/autostart defaults or clearly mark any local operator convenience as explicit opt-in.
- Sample context docs consistently describe visible conversation/history append for the sample path, while provider-only staged context remains advanced/fork-artifact work.

Validation required:
- Docs truth review across README/current-state/repo-map/product-boundary/website handoff/cold-start docs.
- Sample host deterministic tests after any sample behavior changes.

### 5. Advanced Host-Provided Session Compatibility
Status: public but preview/deferred.

What is locked in:
- Normal embedding should use the black-box control without raw OpenCode runtime objects.
- `Session` remains a public advanced escape hatch.
- Host-provided sessions are not disposed by the control and are mutually exclusive with built-in startup in one active instance.

What is incomplete:
- There is no full compatibility guide for host-provided session implementations.
- Optional session interfaces are public and broadly used by tests, but minimum support/migration/version expectations are not hardened.
- Advanced session behavior is not a first-class supported lane with an acceptance suite.

Evidence paths:
- `docs/reference/control-contract.md`
- `docs/architecture/product-boundary.md`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`

Done when:
- Docs state exact support posture for host-provided sessions: what is supported, preview, unsupported, required, and intentionally host-owned.
- A compatibility test checklist or fixture contract exists if the repo chooses to support custom session implementations beyond internal testing.

Validation required:
- Control lifecycle/host-session tests.
- API docs review before host interface stage claims expand.

### 6. Host Slash Commands And Host Tool Mediation Boundary
Status: intentionally deferred; the previous public command-source placeholder risk was superseded by Wave 1 cleanup.

What is locked in:
- Host-provided slash command execution is design-only in this phase.
- Host tool override/control mediation is outside v1.
- Runtime slash commands and shell execution remain runtime-owned through normalized optional session interfaces.

What is incomplete or risky:
- Superseded 2026-05-01: public `OpenCodeCommandSource.Host` was removed; future host command support must reintroduce a host source only with a concrete executor/discovery contract.
- Docs reserve collision/source separation and future host command behavior without a concrete executor contract.
- There is no host tool mediation contract, and docs should keep that as explicitly out-of-scope rather than half-promised.

Evidence paths:
- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `docs/reference/control-contract.md`
- `docs/architecture/product-boundary.md`

Done when:
- The repo keeps host command support deferred without a public placeholder until a real host command stage defines discovery, execution, collision, result-routing, and transcript/status behavior.
- Docs keep host tool mediation out of v1 unless a future decision changes product scope.

Validation required:
- Build/API review if enum/API changes.
- Focused composer command tests if host source handling changes.

### 6A. Host Interface API Inventory And Minimization
Status: incomplete.

What is locked in:
- The host interface stage should keep the public surface small and honest.
- The normal embedding path is black-box control first, not a broad session adapter framework.

What is incomplete or risky:
- `ActiveSessionId` is public and used by sample navigation/status, but the current control-contract public input/method inventory does not list it explicitly.
- `StageContextAsync` remains public even though provider-only staged context is advanced/override-only and visible context is the normal sample path.
- Supersession note, 2026-05-01 Wave 2 cleanup: optional public agent/command list methods have been removed; capabilities are now the discovery source for available agents and commands.

Evidence paths:
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`
- `docs/reference/control-contract.md`
- `samples/OpenCodeAvalonia.SampleHost/MainWindow.axaml.cs`

Done when:
- The public contract inventory lists all real public control properties/methods/events or explicitly explains why a member is not part of the recommended black-box host surface.
- Provider-only staged context is either documented as advanced/override-only or moved out of the primary host path in a later API decision.
- Optional list methods are kept, removed, or marked adapter-internal based on the host-interface decision.

Validation required:
- Build/API review and focused control tests if any public API changes.

### 7. Accessibility Acceptance Criteria
Status: partially implemented, not maturely locked.

What is locked in:
- The control has automation names and keyboard affordances for important surfaces.
- Accessibility is named in feature-idea and control-contract docs.

What is incomplete:
- No acceptance criteria define what accessibility quality means for the reusable control.
- No durable validation matrix exists for keyboard-only operation, screen reader labels, focus order, disclosure behavior, command palette navigation, approvals/questions, and transcript actions.

Evidence paths:
- `docs/reference/control-contract.md`
- `docs/architecture/power-user-control-feature-ideas.md`
- `docs/architecture/cold-start-discovery-feature-considerations.md`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`

Done when:
- Accessibility acceptance criteria and focused tests/manual checklist exist before public release claims strengthen.

Validation required:
- Focused control automation/keyboard tests where feasible.
- Manual accessibility checklist for Avalonia-specific screen-reader behavior if automated coverage is insufficient.

### 8. Compatibility And Versioning Guidance
Status: incomplete beyond snapshot schema.

What is locked in:
- `OpenCodeSessionSnapshot` is versioned.
- Sidecar artifact compatibility is policy-relevant because fork-only routes may be present or absent depending on artifact.
- Host-facing contract stability matters for downstream ADE builders.

What is incomplete:
- There is no broader compatibility/versioning reference covering public API evolution, optional session interfaces, snapshot schema migration, sidecar compatibility, fork-only route gating, and package versioning.

Evidence paths:
- `src/OpenCodeAvalonia.Core/OpenCodeContracts.cs`
- `docs/reference/control-contract.md`
- `docs/decisions/2026-04-27-upstream-runtime-artifact-intake-gate.md`

Done when:
- A compatibility/versioning doc exists and is referenced from control contract or current state.
- Package/release metadata aligns with the compatibility stance.

Validation required:
- Docs review and package metadata review when packaging work begins.

## Stale Or Contradictory Docs To Fix
- Historical staged-context/context-byte plans should be marked superseded for the sample context-button path by `plans/2026-04-27-visible-context-history-remediation-plan.md`; provider-only staged context remains a separate advanced/fork-artifact record.
- `plans/2026-04-27-context-byte-injection-real-implementation-plan.md` contains stale instructions such as not using a no-reply prompt; that is wrong for the current visible-context sample path but remains historical for the provider-only staged-context attempt.
- `plans/2026-04-26-compaction-collapse-summary-ui-plan.md` should distinguish historical intended top-level prompt-first projection from current implemented `Compacted`-first projection for compaction-bearing collapse.
- Superseded 2026-05-02 Wave 6E: `docs/architecture/product-boundary.md` now frames `SampleOrchestration` as rejected, not a current planned component or future sample-host criterion.
- `docs/reference/website-content-and-seo-handoff.md` and `docs/architecture/cold-start-discovery-feature-considerations.md` should distinguish landed `SampleHost` from rejected `SampleOrchestration`.
- `docs/reference/control-contract.md` planned sections should be reconciled with implemented names such as `RecallCompactedRangeAsync` and should not leave obsolete planned signals looking active.
- `docs/architecture/repo-map.md` should avoid describing the context-byte plan as the current staged-context button path; the current sample path is visible context.

## Work Ledger
| Status | Work item | Type | Done when |
| --- | --- | --- | --- |
| pending | Decide and implement provider-only staged-context artifact strategy | runtime/artifact | default support is proven or override/dev-source-only status is explicitly locked |
| pending | Add published-release artifact identity/provenance/cache handling for custom sidecars | runtime/release | release custom artifacts have explicit cache and integrity behavior beyond local app-local dev stamps |
| pending | Add default and unsupported staged-context live validation matrix | validation | official/custom/override/dev-source behavior is distinguishable |
| pending | Add compaction-collapse snapshot restore proof tests | tests | export/import reprojects deterministic `Compacted`/`Working` facts correctly |
| pending | Add negative compaction-boundary tests | tests | ambiguous/missing/inconsistent facts stay raw |
| pending | Audit real automatic compaction source/artifact behavior | runtime/research | claims are backed by route/source/artifact evidence |
| pending | Create release-readiness implementation plan | release | package/CI/provenance/cross-platform/manual-smoke scope is explicit |
| pending | Add package metadata and `dotnet pack` smoke | release | product assemblies can be packaged with correct metadata |
| pending | Establish CI or explicitly document no-CI status | release | build/fast tests run durably or limitation is explicit |
| superseded 2026-05-02 Wave 6E | Reconcile sample/reference docs | docs | SampleHost landed and SampleOrchestration rejected are consistently stated in current docs; remaining references are historical/rejection context |
| pending | Rename or qualify remaining staged-context sample references | sample/runtime | default users and future agents see visible context as the sample path and provider-only staged context as advanced/fork-artifact work |
| pending | Define advanced host-provided session compatibility posture | contracts | supported/preview/unsupported custom-session expectations are explicit |
| superseded 2026-05-01 | Decide public `OpenCodeCommandSource.Host` posture | contracts | public placeholder was removed during Wave 1 cleanup; future host command work must define a real contract before reintroduction |
| pending | Reconcile host-interface API inventory and minimization | contracts | `ActiveSessionId`, `StageContextAsync`, optional list methods, and advanced session posture are honestly documented or changed |
| pending | Define accessibility acceptance criteria | quality | keyboard/screen-reader/focus/disclosure expectations are testable |
| pending | Write compatibility/versioning guidance | contracts/release | API, snapshot, sidecar, route, and package compatibility posture is documented |

## Dispatch Guidance
If the next work is host interface planning, dispatch contract-boundary work first: advanced `Session` compatibility, host command placeholder posture, API inventory/minimization, accessibility criteria, and compatibility/versioning. If the next work is product proof, dispatch visible-context only for regression/provenance and dispatch provider-only staged-context artifact intake only if that advanced seam is explicitly revived. If the next work is transcript truth, dispatch compaction snapshot/automatic-proof tests before adding more UI behavior.
