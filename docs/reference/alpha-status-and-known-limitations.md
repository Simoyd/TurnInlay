# Alpha Status And Known Limitations

## Read This First

TurnInlay is an **early, security-unaudited alpha intended for education and evaluation**. Main scenarios can run, but the project is buggy and incomplete. Substantial portions were AI-assisted and have not received comprehensive human review or end-to-end validation.

Some major features have source implementations without meaningful live proof. Some observed features are known broken or unusable. Many medium and minor features are unavailable or have not been classified. Do not use this project with sensitive data, in production, or for critical workflows. No support or response-time commitment is provided. Use it at your own risk under the [MIT License](../../LICENSE).

“Educational and evaluation use only” is safety guidance. It does not modify or narrow the permissions granted by the MIT License.

## What this means for you

- **Exploring the UI?** [Render the control with sample data](../../README.md#preview-the-control-without-a-provider). This exercises the view, not provider access, permissions or task execution.
- **Trying a live session?** Use a disposable environment with no sensitive files or accounts. A selected workspace is not a sandbox. Start with [DebugHost](../../samples/TurnInlay.DebugHost/README.md); the [multi-pane sample](../../samples/TurnInlay.ZellijSampleHost/README.md) can restore workspaces and start several panes automatically.
- **Building an integration?** Expect breaking changes to [public APIs and persisted formats](compatibility-versioning.md). Pin the parent revision and its OpenCode submodule together. Don't assume a package includes a runnable sidecar.
- **Upgrading?** Stop the application and sidecar and back up the whole private profile first. Startup can resume work and a one-time migration clears old private session permission overrides, including restrictive ones. There is no V1 session import. Read the [activation notes](../architecture/current-state.md#native-251).

Use the [feature matrix](#current-feature-matrix) below to assess a specific path. Source files, tests, plans and implementation records are not product-readiness guarantees.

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
| Basic single-session `AgentSessionView` plus built-in runtime | `alpha-working-buggy` | Native `E3 exact-artifact`; prior maintainer observation is historical | Local Linux/current-RID with scripted provider | The selected sidecar was exercised with isolated fixtures, not real accounts. No production, broad desktop or security claim. | [Selected identity and local evidence](../architecture/current-state.md#native-251) |
| Native retry/failure transcript | `implemented-unvalidated` | Representative `E3 exact-artifact`, deterministic/headless and native TestClock policy proof | Local Linux/current-RID scripted-provider path | Recovery/cancel/nonretryable persistence, reattach and recall passed; ten live backoffs/live exhaustion not run. Producer budget is ten general retries with separate three-timeout allowance. No clock repair or Windows/manual quality claim. | [Native proof and retained failures](../architecture/2026-11-01-sidecar-validation-history.md#final-integrated-native-proof-reported-by-the-primary) |
| Reusable Core/Controls/Runtime API surface | `implemented-unvalidated` | `E0 source` / `E1 deterministic` / `E2 headless/fake` | Source and automated test graph | Public API is unstable; source-level contracts do not prove host integration reliability. | 2026-08-21 docs review; `docs/reference/control-contract.md`; `docs/reference/compatibility-versioning.md` |
| Linux current-RID exact sidecar startup and selected runtime routes | `alpha-working-buggy` | Native `E3 exact-artifact` | Exact selected development artifact with deterministic scripted provider | Bounded artifact/transport/control proof is recorded by candidate; the risk group also includes identity/provenance cases, not only live providers. No exhaustive reliability claim. | [Current proof](../architecture/current-state.md); [release posture](release-readiness.md) |
| Opt-in native API connection scopes | `alpha-working-buggy` | `E3 exact-artifact` plus targeted source review | Linux/current-RID isolated profiles on nonprivileged ports | Generic HTTP/SSE/RPC and owner/borrower paths exercised. Full-authority local grant, not a sandbox. Live port-80 proof is blocked by host permissions; AuthSwitcher, real credentials and Windows/managed-WSL execution are not claimed. | [Interface and limitations](native-api-access.md); [current proof](../architecture/current-state.md) |
| Windows built-in sidecar startup | `implemented-unvalidated` | `E1 deterministic` | Source and focused tests | The corrected normal Windows catalog/pane startup route still requires operator proof. | 2026-07-17; `plans/2026-07-17-windows-createprocess-error87-diagnostics-plan.md` |
| Managed Ubuntu WSL acquisition, packaging, lifecycle, and UI route | `implemented-unvalidated` | `E1 deterministic` / `E2 headless/fake` | Source/fake process and headless paths | Live Windows+WSL package staging, networking, lifecycle cleanup, catalog, and UI proof is incomplete. | 2026-08-21 docs review; `docs/architecture/current-state.md`; `docs/reference/release-readiness.md` |
| macOS built-in sidecar launch | `unavailable` | `E0 source` | None | Built-in launch is unsupported until an equivalent immutable launch primitive exists. | 2026-08-21 docs review; `docs/architecture/current-state.md` |
| Shared sidecar leasing, global events, and cross-workspace isolation | `implemented-unvalidated` | `E1 deterministic` / `E2 headless/fake` / limited `E3 exact-artifact` | Local current-RID engineering paths | Broad Windows/current-RID and release-safety closeout remains incomplete; security is unaudited. | 2026-08-21 docs review; `docs/architecture/current-state.md`; `docs/reference/release-readiness.md` |
| Transcript rendering, composer, approvals/questions, tools, model selection, snapshots, and resume | `implemented-unvalidated` | mixed `E1`–`E3` | Deterministic, headless/fake, and selected-artifact subsets | These are source-present mechanisms, not a claim that every combination is usable; many secondary paths are unclassified. | 2026-08-21 docs review; `docs/architecture/current-state.md`; `docs/reference/control-contract.md` |
| Native repeated compaction/history convergence | `implemented-unvalidated` | Bounded native `E3 exact-artifact`; historical V1 Live Smoke failures retained | Canonical native current/selected read model | Multiple summaries, complete large bodies and failed/interrupted compaction passed; targeted source review is complete. The historical false-active incident is not a current native reproduction or a claimed Windows symptom fix; manual quality remains unproved. | [Native history proof](../architecture/2026-11-01-sidecar-validation-history.md#native-history-and-persisted-retry--bounded-edeep-f-qa); historical `plans/2026-07-21-second-compaction-runtime-stall-investigation.md` |
| Other maintainer-reported major and secondary paths | `tested-known-broken` or `unknown` | Maintainer observation; incomplete inventory | Not individually classified | Additional major features are known unusable, while many medium/minor features are broken, unavailable, or unknown. They must not be relied on until individually named and reclassified. | 2026-08-21 maintainer classification |
| DebugHost | `alpha-working-buggy` | mixed `E2`–`E3` plus maintainer observation | Contributor smoke/debug paths | It is a proof host, not a supported application or release-quality starter. Some platform/operator routes remain unproved. | 2026-08-21 maintainer classification and docs review; `docs/architecture/current-state.md`; `docs/reference/release-readiness.md` |
| Zellij SampleHost shell, persistence, tabs, panes, and lifecycle | `implemented-unvalidated` | `E2 headless/fake` | Headless parser/layout/shell tests | Automated shell tests replace pane lifecycle delegates and do not launch or provision the sidecar; many parity and recovery features are unavailable. | 2026-08-21 docs review; `samples/TurnInlay.ZellijSampleHost/README.md` |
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
- Share/Unshare actions on the selected native sidecar; no native route is advertised or dispatched.
- Formal accessibility certification.
- A finished or canonical ADE/IDE shell.

## Evidence Limits

- The public review baseline dates to 2026-09-07. The 2026-11-02 native review and the [2026-12-13 sidecar update](../architecture/current-state.md#native-251) cover specific paths, not a new assessment of every feature. Older rows keep their original scope. [Historical V1 results](../architecture/2026-11-01-sidecar-validation-history.md) do not establish current V2 behavior.
- Parent and sidecar GitHub workflow YAML has been removed from the local candidate, including manual-dispatch jobs. Validation is local-only; remote GitHub job state has not been changed or verified by this file-only cleanup.
- Many automated tests are deterministic, headless, fake-server/provider, or stub-lifecycle tests.
- Exact-sidecar tests commonly use a deterministic or fake provider and do not prove model/provider quality.
- Historical V1 retry acceptance after user-reported synchronization remains in [the original receipt](../../plans/2026-10-08-retry-failure-transcript-ui-plan.md#17-primary-local-acceptance-receipt-2026-10-31): the original processor case and six artifacts passed, with 23,561 samples showing no backward step over 120.003 monotonic seconds. Earlier marker order `[2,3,4,5,1]` and 2.6–2.7-second reversals are preserved, not erased or all assigned as stall causes. That old timestamp/model-turn mechanism is not today's native sequence-bearing read model; the upgrade nevertheless claims neither clock repair nor permanent stability. Current native retry proof is representative artifact behavior plus TestClock policy, not live exhaustion. The original Windows approximately 15-minute provider reset remains unresolved/out of scope; Windows GUI/package/deployment and manual real-provider quality are **not run**.
- Windows UI, Windows packaging, managed WSL lifecycle, and assistive-technology checks contain unrun operator checkpoints.
- Test counts and historical “completed” plan entries show engineering activity, not current usability.
- This classification did not perform a security audit or secrets review.

## Reporting Problems

- Report suspected vulnerabilities privately as described in [SECURITY.md](../../SECURITY.md). Do not disclose vulnerability details in a public issue.
- For non-security defects, see the best-effort posture in [SUPPORT.md](../../SUPPORT.md).
- When reporting behavior, name the platform, runtime path, sidecar identity if applicable, evidence tier, and whether the result came from source inspection, a fake/headless test, an exact artifact, or a live manual path.

## Promotion Rule

A feature moves to a stronger status only when current evidence proves the named real path. Adding source, more mocks, or a historical plan entry does not by itself promote a feature. Any unclassified feature remains `unknown`.
