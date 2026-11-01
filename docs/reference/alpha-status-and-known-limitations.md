# Alpha Status And Known Limitations

Last reviewed: 2026-09-07

Selected-source and workflow/evidence routing updated: 2026-09-22; feature-readiness classifications are unchanged.

Selected source updated 2026-11-01 to 1.19.5 with a corrected single-target build under native Bun 1.4.4. Current Linux/current-RID exact-artifact proof passed; the initial Ready-timeout failure and unchanged successful reruns remain recorded. This restores bounded alpha-working-buggy evidence for the named built-in paths, not release or broad reliability acceptance. Other E3/manual records below retain their named historical scopes.

Retry/failure local QA acceptance recorded: 2026-10-31; accepted COMPLETE for Linux/current-RID scope, no public-readiness or security promotion.

## Read This First

OpenCodeAvalonia is an **early, security-unaudited alpha intended for education and evaluation**. Main scenarios can run, but the project is buggy and incomplete. Substantial portions were AI-assisted and have not received comprehensive human review or end-to-end validation.

Some major features have source implementations without meaningful live proof. Some observed features are known broken or unusable. Many medium and minor features are unavailable or have not been classified. Do not use this project with sensitive data, in production, or for critical workflows. No support or response-time commitment is provided. Use it at your own risk under the [MIT License](../../LICENSE).

“Educational and evaluation use only” is safety guidance. It does not modify or narrow the permissions granted by the MIT License.

This document is the public feature-readiness authority. Architecture dashboards, source files, tests, plans, and implementation ledgers are engineering evidence; they are not product-readiness guarantees.

## How To Read Status

Functional status and evidence are independent. A feature with extensive tests can still be broken in real use.

| Functional status | Meaning |
| --- | --- |
| `alpha-working-buggy` | A named path has been exercised, but defects are expected and known. |
| `implemented-unvalidated` | Source exists, but adequate current end-to-end proof does not. |
| `tested-known-broken` | Some tests or observations exist, but a material path is known broken or unusable. |
| `unavailable` | Missing, disabled, unsupported, or intentionally fail-closed. |
| `unknown` | Evidence is absent, stale, contradictory, or not classified. |

| Evidence tier | Meaning |
| --- | --- |
| `E0 source` | Source or API shape only. |
| `E1 deterministic` | Unit, contract, parser, or source-level tests. |
| `E2 headless/fake` | Avalonia.Headless, fake server/provider, or stub lifecycle integration. |
| `E3 exact-artifact` | Repo-selected sidecar exercised, possibly with a fake provider. |
| `E4 manual-live` | Named real platform, UI, or provider path manually observed. |
| `E5 release` | Current release commit, artifact inspection, recorded local validation, and required manual gates; no GitHub CI is configured in this candidate. |

Every feature currently has the independent overlay **`security-unaudited`**.

See [Release Readiness](release-readiness.md) for CI, package, platform, sidecar, and manual-proof boundaries. Local tests or exact-artifact evidence do not establish production readiness, broad platform support, UI usability, provider quality, or security.

## Current Feature Matrix

| Area | Functional status | Evidence | Verified path | Known limitation or failure | Last evidence date/commit |
| --- | --- | --- | --- | --- | --- |
| Basic single-session `OpenCodeControl` plus built-in runtime | `alpha-working-buggy` | `E3 exact-artifact` for the selected source; prior maintainer observation remains historical | Local Linux/current-RID development path | Defects are expected. One initial Ready wait failed; the exact test and final sidecar group passed unchanged. No production, broad desktop, or security claim. | Current selection `cdc77abf2ea24c182abd6ea4060a3f303d2daccf` evidence in [Sidecar 1.19.5 Intake](../architecture/current-state.md#sidecar-1195-intake) |
| Retry/failure transcript | `implemented-unvalidated` | Local QA accepted COMPLETE; targeted, directed, rendered, exact-artifact and cumulative proof remains current | Local Linux/current-RID scripted-provider and headless paths | Bounded engineering acceptance does not promote public readiness. After user-reported synchronization, original processor case and six artifact cases passed with no backward realtime observed over 120.003 monotonic seconds. Stable-clock operation remains assumed; inherited backward-clock vulnerability is not repaired, and permanent stability/Windows deployment are not claimed. | `plans/2026-10-08-retry-failure-transcript-ui-plan.md`, section 17 primary acceptance / section 16 evidence (2026-10-31) |
| Reusable Core/Controls/Runtime API surface | `implemented-unvalidated` | `E0 source` / `E1 deterministic` / `E2 headless/fake` | Source and automated test graph | Public API is unstable; source-level contracts do not prove host integration reliability. | 2026-08-21 docs review; `docs/reference/control-contract.md`; `docs/reference/compatibility-versioning.md` |
| Linux current-RID exact sidecar startup and selected runtime routes | `alpha-working-buggy` | `E3 exact-artifact` | Exact selected development artifact with a deterministic scripted provider | Final 79/79 sidecar group passed after one initial failure passed unchanged in isolation; that does not establish clock stability or exhaustive reliability. Windows deployment, real-provider quality and release packaging remain separate. | Current selection `cdc77abf2ea24c182abd6ea4060a3f303d2daccf` evidence in [Sidecar 1.19.5 Intake](../architecture/current-state.md#sidecar-1195-intake); `docs/reference/release-readiness.md` |
| Windows built-in sidecar startup | `implemented-unvalidated` | `E1 deterministic` | Source and focused tests | The corrected normal Windows catalog/pane startup route still requires operator proof. | 2026-07-17; `plans/2026-07-17-windows-createprocess-error87-diagnostics-plan.md` |
| Managed Ubuntu WSL acquisition, packaging, lifecycle, and UI route | `implemented-unvalidated` | `E1 deterministic` / `E2 headless/fake` | Source/fake process and headless paths | Live Windows+WSL package staging, networking, lifecycle cleanup, catalog, and UI proof is incomplete. | 2026-08-21 docs review; `docs/architecture/current-state.md`; `docs/reference/release-readiness.md` |
| macOS built-in sidecar launch | `unavailable` | `E0 source` | None | Built-in launch is unsupported until an equivalent immutable launch primitive exists. | 2026-08-21 docs review; `docs/architecture/current-state.md` |
| Shared sidecar leasing, global events, and cross-workspace isolation | `implemented-unvalidated` | `E1 deterministic` / `E2 headless/fake` / limited `E3 exact-artifact` | Local current-RID engineering paths | Broad Windows/current-RID and release-safety closeout remains incomplete; security is unaudited. | 2026-08-21 docs review; `docs/architecture/current-state.md`; `docs/reference/release-readiness.md` |
| Transcript rendering, composer, approvals/questions, tools, model selection, snapshots, and resume | `implemented-unvalidated` | mixed `E1`–`E3` | Deterministic, headless/fake, and selected-artifact subsets | These are source-present mechanisms, not a claim that every combination is usable; many secondary paths are unclassified. | 2026-08-21 docs review; `docs/architecture/current-state.md`; `docs/reference/control-contract.md` |
| Repeated compaction/history convergence | `tested-known-broken` | `E3 exact-artifact` / recorded Live Smoke | Selected development sidecar path | The persistent false-active trigger remains open despite multiple investigations and repairs. | 2026-07-21 incident record, routing reviewed 2026-08-21; `plans/2026-07-21-second-compaction-runtime-stall-investigation.md` |
| Other maintainer-reported major and secondary paths | `tested-known-broken` or `unknown` | Maintainer observation; incomplete inventory | Not individually classified | Additional major features are known unusable, while many medium/minor features are broken, unavailable, or unknown. They must not be relied on until individually named and reclassified. | 2026-08-21 maintainer classification |
| DebugHost | `alpha-working-buggy` | mixed `E2`–`E3` plus maintainer observation | Contributor smoke/debug paths | It is a proof host, not a supported application or release-quality starter. Some platform/operator routes remain unproved. | 2026-08-21 maintainer classification and docs review; `docs/architecture/current-state.md`; `docs/reference/release-readiness.md` |
| Zellij SampleHost shell, persistence, tabs, panes, and lifecycle | `implemented-unvalidated` | `E2 headless/fake` | Headless parser/layout/shell tests | Automated shell tests replace pane lifecycle delegates and do not launch or provision the sidecar; many parity and recovery features are unavailable. | 2026-08-21 docs review; `samples/OpenCodeAvalonia.ZellijSampleHost/README.md` |
| Portable Windows Zellij package | `implemented-unvalidated` | source packaging logic; local/manual evidence only | Windows operator route when explicitly run | Unsigned, unattested, no installer/updater/SBOM, framework-dependent, and not a public release artifact. | 2026-08-21 docs and package-source review; `docs/reference/release-readiness.md` |
| Provider/account/OAuth/settings UI | `unavailable` | `E0 source boundary` | None | Intentionally host/OpenCode/provider-owned; no reusable product UI is supplied. | 2026-08-21 docs review; `docs/architecture/product-boundary.md` |
| Multi-RID sidecar distribution and automatic downstream acquisition | `unavailable` | `E0 source seams` | None | No published, downloaded, bundled, validated multi-RID matrix or release-grade integrity policy. | 2026-08-21 docs review; `docs/reference/release-readiness.md` |
| Accessibility quality | `unknown` | partial `E1` / `E2` | Automated names/keyboard subsets | Formal screen-reader, platform, color, and manual accessibility acceptance is incomplete. | 2026-08-21 docs review; `docs/reference/accessibility-acceptance.md` |
| Advanced host-provided session/direct runtime integration | `implemented-unvalidated` | `E0 source` / limited deterministic tests | Advanced preview seams | Not a hardened third-party adapter framework; lifecycle and compatibility remain unstable. | 2026-08-21 docs review; `docs/reference/compatibility-versioning.md` |
| Anything not listed here | `unknown` | varies | Unclassified | Do not infer availability from source code, plans, test names, or historical completion language. | 2026-08-21 classification rule; no feature evidence recorded |

## Known Unavailable Or Explicitly Excluded Areas

- Production support, SLA, or guaranteed issue response/fix times.
- Production-ready, security-reviewed, or sensitive-data-safe operation.
- Stable `1.0` API compatibility.
- Signed/certified artifacts, installer, updater, attestation, or SBOM.
- Complete multi-platform and multi-RID runtime distribution.
- Provider/account/OAuth/settings ownership.
- Embedded editor, browser, file viewer, or PTY terminal surfaces.
- Share/Unshare actions on the selected built-in 1.19.5 sidecar; upstream discontinued publishing and its remaining unshare route only clears a local link.
- Formal accessibility certification.
- A finished or canonical ADE/IDE shell.

## Evidence Limits

- Parent and sidecar GitHub workflow YAML has been removed from the local candidate, including manual-dispatch jobs. Validation is local-only; remote GitHub job state has not been changed or verified by this file-only cleanup.
- Many automated tests are deterministic, headless, fake-server/provider, or stub-lifecycle tests.
- Exact-sidecar tests commonly use a deterministic or fake provider and do not prove model/provider quality.
- Retry/failure local Linux/current-RID QA is **accepted COMPLETE** by the primary, not a public-readiness or security promotion: after user-reported time synchronization, the original processor ordering case and six named artifact cases passed while 23,561 native samples recorded zero backward realtime steps over 120.003 monotonic seconds. The [primary receipt](../../plans/2026-10-08-retry-failure-transcript-ui-plan.md#17-primary-local-acceptance-receipt-2026-10-31) accepts section 16's bounded evidence; prior actual marker order `[2,3,4,5,1]` and 2.6–2.7-second clock reversals remain historical evidence, not erased failures. Backward realtime can still reverse inherited IDs and defeat timestamp-based model-turn selection; Runtime/Controls retain canonical order. Stable-clock operation remains assumed; this bounded sample does not prove permanent stability or absolute time accuracy. Earlier stalls are not all attributed, and no clock workaround, ordering repair or speculative Runner repair is included. Backward-clock tolerance is optional separately authorized scope, not unfinished local work. Unchanged broad proof remains applicable. The original Windows approximately 15-minute provider reset remains unresolved/out of scope; Windows GUI/package/deployment and optional-theme/live-provider proof remain **not run**.
- Windows UI, Windows packaging, managed WSL lifecycle, and assistive-technology checks contain unrun operator checkpoints.
- Test counts and historical “completed” plan entries show engineering activity, not current usability.
- This classification did not perform a security audit or secrets review.

## Reporting Problems

- Report suspected vulnerabilities privately as described in [SECURITY.md](../../SECURITY.md). Do not disclose vulnerability details in a public issue.
- For non-security defects, see the best-effort posture in [SUPPORT.md](../../SUPPORT.md).
- When reporting behavior, name the platform, runtime path, sidecar identity if applicable, evidence tier, and whether the result came from source inspection, a fake/headless test, an exact artifact, or a live manual path.

## Promotion Rule

A feature moves to a stronger status only when current evidence proves the named real path. Adding source, more mocks, or a historical plan entry does not by itself promote a feature. Any unclassified feature remains `unknown`.
