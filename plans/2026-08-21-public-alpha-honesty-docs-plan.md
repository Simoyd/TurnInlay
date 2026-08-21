# Public Alpha Honesty Documentation Plan

**Status:** Implemented and locally validated; manual publication/parser checkpoints remain
**Date:** 2026-08-21
**Mode:** Documentation/publication implementation record
**Workspace:** `/home/operator/source/repos/worktrees/OpenCodeAvalonia-public-alpha-docs-plan`
**Branch:** `ai/public-alpha-docs-plan`

## Decisions for Review

- **Locked:** `SECURITY.md` will direct vulnerability reports to GitHub Private Vulnerability Reporting. The repository owner will enable that setting before or as part of the authorized public/default-branch publication closeout.
- Use **alpha — educational and evaluation use only** as non-binding project guidance while retaining the MIT license. Do not present it as an enforceable field-of-use restriction.
- Replace `landed`, `implemented`, `supported`, and test-count language as availability claims with a two-axis functional-status/evidence model.
- Keep engineering dashboards, plans, decisions, and playbooks public if desired, but clearly classify them as contributor/agent evidence rather than product-readiness material.
- Add one authoritative public alpha-status and known-limitations reference, then link every public/package entry point to it.

## Blockers

- **None for local documentation implementation or handoff.**
- **PowerShell parser proof is blocked in this WSL environment:** WSL-native `pwsh` is unavailable. A Windows/native-PowerShell operator parser confirmation remains required before publication; Windows interop was not attempted.
- Enabling GitHub Private Vulnerability Reporting is a required manual publication checkpoint, not an implementation blocker.

## Human Decisions

- **None for the current plan.** If future scope changes “educational use only” from guidance into a legal restriction, obtain legal/licensing advice before changing the MIT posture.

## User Outcome

Make the repository suitable for honest public evaluation by stating prominently that:

- it is an early alpha;
- main scenarios may work but remain buggy;
- substantial portions were AI-assisted and have not received comprehensive human review;
- some major features are source-present but meaningfully untested;
- some tested features are known broken or unusable;
- many medium/minor features are unavailable, broken, or unclassified;
- the project has not received a comprehensive security audit and vulnerabilities may exist;
- it is not suitable for production, sensitive data, or critical workflows;
- no support, fix-time, or response-time commitment is provided; and
- use is at the operator's own risk under the MIT “AS IS” warranty/liability terms.

## Explicit Constraints

- Documentation/publication honesty only; do not repair product features in this unit.
- Secrets remediation and secret scanning are owned by a separate concurrent unit and are excluded here.
- Do not claim a security audit or security correctness from existing source/tests.
- Do not use source presence, plans, test counts, headless tests, fake providers, or stub lifecycle tests as automatic proof that a feature works.
- Do not add LLM-judged documentation tests, wording scorecards, canary prompts, or subjective Markdown fixtures.
- Keep current non-affiliation and third-party attribution language.
- Preserve the repo's control/runtime/sample product boundary; this plan changes maturity claims, not architecture.

## Authority And Evidence Baseline

- `AGENTS.md` is the repository operating and validation authority.
- `README.md` is the public and package-propagated front door.
- `docs/architecture/current-state.md` is an agent engineering dashboard, not release evidence.
- `docs/architecture/product-boundary.md` remains normative for ownership/non-goals, not feature readiness.
- `docs/reference/release-readiness.md` owns release-evidence posture.
- `LICENSE` already contains the controlling MIT “AS IS,” no-warranty, and no-liability terms.
- Current evidence limitations include manual-only CI (`.github/workflows/ci.yml`), extensive headless/fake/stub coverage, unrun Windows/UI/managed-WSL checkpoints, unsupported macOS built-in launch, and open behavior recorded in current plan routing such as the persistent second-compaction false-active trigger.
- The root README is packed into product NuGet packages through `Directory.Build.props`; generated portable-package wording is owned by `scripts/package-zellij-samplehost-portable.ps1`.

## Scope

### In Scope

- Public alpha/risk/support/AI-assistance wording.
- One authoritative feature-status and evidence matrix.
- Security-unaudited and vulnerability-reporting posture, excluding secrets implementation.
- Package/sample warning propagation.
- Release-evidence and compatibility wording corrections.
- Demotion of engineering evidence from product-readiness claims.
- Documentation validation and package-readme inspection.
- A pre-publication operator checklist for the GitHub default branch.

### Excluded

- Product/runtime/control/sample code fixes.
- Secrets scanning, credential cleanup, auth redesign, or secret-handling implementation.
- Security audit or penetration testing.
- New CI automation, releases, signing, installers, SBOM, or artifact publication.
- GitHub visibility/default-branch mutation, push, merge, or release creation without separate authorization.
- Comprehensive feature-by-feature runtime validation.

## Status And Evidence Vocabulary

Use two independent columns. Never allow an evidence label to imply functional fitness.

### Functional Status

| Label | Meaning |
| --- | --- |
| `alpha-working-buggy` | A named path has been manually exercised, but defects are expected and known. |
| `implemented-unvalidated` | Source exists, but adequate current end-to-end proof does not. |
| `tested-known-broken` | Some tests or observations exist, but a material path is known broken or unusable. |
| `unavailable` | Missing, disabled, unsupported, or intentionally fail-closed. |
| `unknown` | Evidence is absent, stale, contradictory, or not yet classified. |

### Evidence Tier

| Tier | Meaning |
| --- | --- |
| `E0 source` | Source/API shape only. |
| `E1 deterministic` | Unit/contract/parser tests. |
| `E2 headless/fake` | Avalonia.Headless, fake server/provider, or stub lifecycle proof. |
| `E3 exact-artifact` | Repo-selected sidecar exercised, possibly with a fake provider. |
| `E4 manual-live` | Named real platform/UI/provider path manually observed. |
| `E5 release` | Current release commit, artifact inspection, current CI, and required manual gates. |

Apply `security-unaudited` independently to the repository and every feature until a separately scoped review says otherwise.

## Implementation Shape

### 1. Establish the public front-door warning

**Files:** `README.md`, `Directory.Build.props`

- Put a concise alpha warning immediately below the title/non-affiliation note and before the product pitch.
- State AI assistance and incomplete human review/testing directly.
- Remove the issue-triage/regression-response promise.
- Replace broad “already landed,” “working,” “automated validation,” and “serious reusable foundation” claims with qualified status/evidence language.
- Keep the useful existing pre-release, unstable API, unsigned-artifact, sample-boundary, and “Not claimed yet” sections; expand rather than contradict them.
- Shorten the public capability catalogue and link to the authoritative status/limitations document.
- Update package description metadata to say experimental alpha; retain the root README as the package README so the same warning propagates.

Required warning content, with copy editing allowed but no semantic weakening:

> **Alpha — educational and evaluation use only.** Main scenarios can run, but the project is buggy and incomplete. Substantial portions were AI-assisted and have not received comprehensive human review or end-to-end validation. Some major features are known broken or unusable, and many secondary features are unavailable or unclassified. The project has not received a comprehensive security audit; vulnerabilities may exist. Do not use it with sensitive data, in production, or for critical workflows. No support or response-time commitment is provided. Use at your own risk. The software is provided “AS IS” under the MIT License.

### 2. Add the authoritative alpha status and limitations reference

**File:** `docs/reference/alpha-status-and-known-limitations.md` (new)

- Make this the only public feature-readiness source of truth.
- Put a plain-language summary, intended-use warning, AI-assistance disclosure, security-unaudited overlay, support posture, and evidence-model explanation first.
- Add a feature matrix with columns: area/path, functional status, evidence tier, verified platform/path, known limitation or failure, and last evidence date/commit.
- Classify every capability highlighted in the README. When current evidence does not prove usability, default to `unknown` or `implemented-unvalidated`, never “working.”
- Include currently evidenced examples: macOS built-in launch unavailable; managed WSL and corrected Windows startup not live-proven; Zellij shell tests use stub lifecycle/no sidecar; persistent second-compaction false-active behavior remains open.
- Name known-broken areas rather than relying solely on a generic disclaimer.
- Separate unsupported/non-goal surfaces from broken promised surfaces.
- Link to release readiness for evidence details and to MIT for controlling legal terms.

### 3. Add public security and support posture

**Files:** `SECURITY.md` (new), `SUPPORT.md` (new)

- `SECURITY.md`: state security-unaudited alpha status, reject production/sensitive-data suitability claims, identify the monitored private disclosure route, request minimal reproduction details without secrets, and make no response-time promise.
- Lock the reporting instruction to GitHub Private Vulnerability Reporting and tell reporters not to disclose vulnerabilities in public issues.
- `SUPPORT.md`: state best-effort community maintenance only, no SLA, no guaranteed response/fix, no production support, and no reliance on roadmap/issue timing.
- Reference MIT rather than paraphrasing it as a replacement legal instrument.
- Do not document secret storage/remediation details owned by the separate secrets unit.

### 4. Correct release and compatibility evidence claims

**Files:** `docs/reference/release-readiness.md`, `docs/reference/compatibility-versioning.md`

- Add a concise current-evidence table: current branch/commit field, manual-only CI, no release-grade artifact claim, local/headless/fake/exact-artifact evidence boundaries, and unrun Windows/UI/provider/accessibility paths.
- Replace “acceptable under current protections” with “experimental and security-unaudited despite intended safeguards.”
- Replace “supported/recommended” consumer wording with “experimental default” unless the sentence describes a narrow protocol capability rather than product fitness.
- Keep API instability, single-current-RID limits, unsigned-artifact, fake-provider, and unclaimed-feature cautions.
- State explicitly that local test or exact-artifact proof does not establish production readiness, broad platform support, UI usability, provider quality, or security.

### 5. Separate API/source contracts from availability guarantees

**Files:** `docs/reference/control-contract.md`, `docs/architecture/product-boundary.md`

- Add a banner to the control contract: it documents intended/current source-level API behavior, not reliability, feature availability, platform fitness, or release support.
- Keep exact API details but link to alpha status for availability.
- Keep product-boundary ownership and non-goals normative.
- Remove or heavily reduce the large product-boundary “Current Implementation Slice”; readiness belongs in the status matrix.
- Replace broad `landed/implemented/supported product` phrasing where readers could infer usability.

### 6. Demote engineering dashboards and marketing drafts

**Files:** `docs/architecture/current-state.md`, `docs/architecture/repo-map.md`, `docs/README.md`, `docs/reference/website-content-and-seo-handoff.md`, `plans/README.md`

- Mark current-state unmistakably as an agent/contributor mechanism dashboard.
- Rename `Implemented Capabilities` to `Source-Present Mechanisms And Recorded Evidence` and surface known failures/evidence limits before the mechanism inventory.
- Describe test projects in repo-map as test intent/evidence type, not working-product proof.
- Keep docs index agent-facing and add a public-evaluator route to alpha status/limitations.
- Mark website/SEO handoff as internal marketing research; remove “safe claims,” “shipped capabilities,” and `landed = shipped product truth`. Make the alpha status matrix its claim authority.
- Strengthen the plan-index banner that plans are historical engineering evidence and never product-readiness proof.

### 7. Propagate warnings into samples and generated packages

**Files:** `samples/OpenCodeAvalonia.ZellijSampleHost/README.md`, `scripts/package-zellij-samplehost-portable.ps1`

- Put the same alpha/security/support warning before the sample feature catalogue.
- Classify the catalogue as source-present/experimental behavior and retain the explicit fake-lifecycle/no-sidecar test caveat.
- Correct the inaccurate `-SkipSidecarEnsure` wording: the PowerShell package route rejects that switch.
- Add the warning and status/limitations pointer to generated `README-PORTABLE.md` content.
- Keep checksum, signing, attestation, installed-.NET, and local/manual-alpha caveats.

### 8. Add publication checks without performing publication

- Confirm the corrected documentation commit is contained by the branch GitHub will expose as default before visibility changes.
- Current audit fact: GitHub defaults to `main`, while `origin/main` is an ancestor of the current `origin/dev`; do not make the repo public while only stale `main` carries the public front door.
- Do not change the default branch, push, merge, or alter visibility in this unit without explicit authorization.

## Earliest Falsification Proof

Before broad wording cleanup, implement and review the root warning plus the first status-matrix rows. The strategy fails if a reasonable reader can still infer that source presence or test existence means the listed feature is usable, supported, secure, or production-ready. Gate package/sample propagation and secondary-doc cleanup on that representative review.

## Acceptance Criteria

- The first screen of the root README states alpha, buggy/incomplete, AI-assisted/incompletely reviewed, known-broken/unavailable, security-unaudited, no-production/no-sensitive-data, no-support, use-at-own-risk, and MIT `AS IS` posture.
- No public entry point promises rapid triage, fixes, support, production suitability, security assurance, or broad platform readiness.
- Every capability highlighted in the README has an explicit functional status and evidence tier, or is removed from the public feature list.
- Known-broken and unavailable areas are named in the authoritative status document.
- Tests/plans/source presence are never equated with working product behavior.
- Root/package/sample/generated-package wording agrees.
- Security and support posture is discoverable from the README.
- Existing cautious API, signing, accessibility, sidecar, sample, and non-affiliation language is retained where still accurate.
- Secrets work remains untouched and unclaimed.
- No license restriction is implied while MIT remains the license.

## Validation And Proof Route

Report every route as `passed`, `failed`, `timed out`, `not run`, `blocked`, or `not applicable`.

1. Directly review the complete diff against this plan; subjective wording receives human review, not automated model scoring.
2. Run `git diff --check` and the repo-prescribed conflict-marker and stale-wording scans from `docs/playbooks/docs-maintenance.md`.
3. Search public/main docs for readiness-sensitive terms (`working`, `landed`, `implemented`, `supported`, `recommended`, `safe`, `validated`, `shipped`, `production`) and review each remaining occurrence in context; do not blindly delete protocol-level uses.
4. Verify all new links and named file paths resolve.
5. Parse the changed PowerShell script with WSL-native `pwsh` if available; if absent, report `blocked` and require Windows/operator parser confirmation rather than invoking Windows interop.
6. Run a release `dotnet pack` for product assemblies and inspect the produced package metadata/readme to prove the alpha warning propagates. Product tests are not required solely for wording/package-description changes unless implementation touches executable behavior.
7. Do not run GUI, provider, Windows interop, security tests, or secrets scans for this unit.

## Flat Done Ledger

- [x] Root README warning and claim correction implemented.
- [x] Package description/readme propagation updated.
- [x] Authoritative alpha status/known-limitations document added and populated.
- [x] `SECURITY.md` added with GitHub Private Vulnerability Reporting as the locked private route.
- [x] `SUPPORT.md` added with no-SLA/best-effort posture.
- [x] Release-readiness and compatibility wording corrected.
- [x] Control contract and product-boundary readiness disclaimers corrected.
- [x] Current-state/repo-map/docs index/plan index demoted to contributor evidence where applicable.
- [x] Website/SEO handoff marked internal and unsafe shipped claims removed.
- [x] Zellij sample README warning added and `-SkipSidecarEnsure` wording corrected.
- [x] Generated portable README warning added.
- [x] Docs validation passed.
- [x] Package metadata/readme inspection passed.
- [x] Manual blocker/bypass ledger reconciled.
- [x] Final diff reviewed for scope, consistency, accidental legal restriction, and secrets-unit overlap.
- [x] Local task-branch implementation/QA handoff commit created after validation (this plan's containing commit).

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Current state | Allowed route | Bypass/fallback | Status |
| --- | --- | --- | --- | --- | --- |
| GitHub Private Vulnerability Reporting | Honest actionable `SECURITY.md` | Route is locked; repository setting is not changed by this docs plan | Repository owner enables the setting before or during authorized public/default-branch closeout | Do not make the repository public with a `SECURITY.md` route that is still disabled | Accepted manual publication checkpoint |
| Secrets remediation | Public safety and privacy | Owned by a separate agent/unit | Coordinate only on overlapping wording/file ownership | No claim that this docs pass completed secrets work | Excluded, not blocked |
| Windows PowerShell parser/package route | Generated portable README script confidence | WSL-native `pwsh` is unavailable; Windows interop was not attempted | Operator runs native PowerShell parser/package confirmation before publication | Source review alone is recorded and is not relabeled as Windows proof | Blocked locally; operator checkpoint pending |
| Legal effect of “educational only” | License consistency | Repo is MIT | Use non-binding intended-use wording and link MIT | No enforceable use restriction without separate legal/license decision | Default resolved |
| GitHub default branch/visibility | Visitors must see corrected docs | Default is stale `main`; current authority is `dev` | Separate authorized publication closeout after docs approval | Do not change visibility/default branch in this unit | Deferred external action |

## Expansion Options

Not required for this public-honesty MVP:

- Minimal `CONTRIBUTING.md`, issue templates, and privacy-safe bug-report guidance.
- Initial changelog/release-notes format.
- A dedicated DebugHost README.
- Automated link checking for machine-verifiable paths.
- Later feature-by-feature validation that can promote individual status rows.
- Independent security review and platform/manual proof that can remove the `security-unaudited` overlay or promote evidence tiers.

## Current Decisions And Assumptions

- The user's stated maturity assessment is authoritative for public positioning.
- Unclassified behavior defaults to `unknown`, not working.
- Compatibility is not preserved merely to keep optimistic historical wording.
- MIT remains unchanged; plain-language risk wording is subordinate to `LICENSE`.
- Security safeguards may be described as intended mechanisms only when paired with the unaudited/evidence limitation.
- Ordinary planning mode applies; no plan-review/remediation cycle is required.

## Open Investigation Questions

- Which user-known broken/unusable major features, beyond the currently evidenced examples, should be named in the first matrix? Until named, they remain `unknown` rather than silently working.
- Are any external NuGet packages already published whose metadata/readme also needs correction? External registry inspection is outside this plan's current evidence.

## Owner Reconciliation

- The plan covers the public front door, package propagation, sample/generated-package entry points, release/compatibility claims, contributor dashboards, marketing guidance, support/security posture, license consistency, evidence classification, validation, and publication handoff.
- Secrets remediation remains explicitly excluded without weakening the public security-unaudited warning.
- Known evidence limitations and same-mechanism public-doc siblings are covered; unclassified features default to `unknown` rather than creating speculative status claims.
- No product repair, new release machinery, or compatibility architecture was added to scope.

## Implementation And Validation Evidence

- Direct final review found every README-highlighted capability either represented in the authoritative matrix or removed from the public capability claim surface.
- `git diff --check`, changed-Markdown conflict-marker scanning, local-link resolution, required-warning/content checks, and targeted stale-readiness scans passed on 2026-08-21.
- `dotnet pack OpenCodeAvalonia.sln --configuration Release --output artifacts/packages` passed and produced Core, Runtime, and Controls `0.1.0-preview.1` packages.
- Package inspection passed for all three product packages: experimental-alpha description, MIT license metadata, packed root README, alpha/security/no-support warning, and status-reference pointer were present.
- WSL-native PowerShell parser validation is `blocked` because `pwsh` is unavailable. Windows/operator parser confirmation remains pending; no Windows interop route was attempted.
- Product build/tests are `not applicable` for this documentation/package-description-only unit. No runtime, control, contract, test, sidecar, or product implementation behavior changed.
- Secrets scanning/remediation was not run and remains excluded; final scope review confirmed this unit did not edit the separate secrets-remediation surfaces.

## Exact Next Primary-Agent Action

No implementation action remains. A separately authorized publication closeout must confirm the operator checkpoints above, place the exact approved commit on the public default branch, and only then change visibility or publish artifacts.
