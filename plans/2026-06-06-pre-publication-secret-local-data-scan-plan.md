# Pre-Publication Secret And Local-Data Scan Plan

> **Historical, non-authoritative execution evidence.** This long plan preserves dated construction, investigation, QA, and prior receipt evidence; it does not own current lifecycle status, remaining actions, or completion authority. The **Pre-publication secret/local-data scan** row in `plans/README.md` is the sole candidate current-status owner. Interpret every temporal or procedural statement in the body—including “current,” “next,” “still,” “pending,” phase ownership, ledgers, and completion claims—only as evidence from the stage at which it was recorded, not as current instruction or status.

**Planning state:** Local rewrite construction and canonical local QA are complete. Immutable source `adc2dbc25ac51a8cf96910759b787914567d6505` maps through the frozen 1,656-entry transformation to rewritten base `2403a8f03037c11c88e8a71835acc664baa89fa7` / tree `4c9813183b2536f7d032b37ff2e0fd9297dfddb9`; the current candidate is that mapped base plus one direct, sanitized documentation-only reconciliation commit. The additive commit changes only this routed plan and `plans/README.md`, so it is intentionally outside the source-to-rewritten-base map and does not alter product code, tests, configuration, gitlinks, or mapped history. Required local transformation/privacy proof, build, fast/slow suites, scanner lanes, bundle, and fresh-clone proof were renewed for the resulting exact candidate. No remote mutation occurred. Human force-push to `main`, parent-ref cleanup, visibility transition, Windows-native checks, GitHub security/wiki/settings verification, and post-closeout review remain pending and operator-owned.

## Reactivated User Outcome And Constraints

- Prepare OpenCodeAvalonia for public source visibility only after the intended code/documentation changes are complete.
- Keep `dev` as the working integration authority during preparation. Promote the final sanitized candidate to `main` only as the last branch step before changing repository visibility.
- Remove large historical files through one deliberate history rewrite rather than independently rewriting multiple branches.
- Before that rewrite, inventory the branches and tags that could carry publication-intended work, retain already-contained sources as no-ops, fast-forward ancestor cases, and integrate divergent publication-intended tips through real two-parent merges into one rewrite-source branch. Do not use cherry-pick, squash, rebase, manual replay, or silent branch omission as an integration substitute.
- After successful integration, rewrite only the frozen rewrite-source branch. Old refs that retain pre-rewrite objects must not remain exposed by the public repository; remote ref deletion/retention is a separately verified destructive closeout step, not an automatic consequence of rewriting one branch.
- Preserve sanitized reporting. The user's permission to discuss privacy categories in this session does not authorize printing credential values, raw scanner output, or unnecessary personal data.

## Initial Reactivation Scope And Exclusions

- In scope for planning: privacy-category detail; parent and upstream-fork ownership boundaries; branch/ref inventory and integration predicates; large-file/history rewrite proof; final scanner and publication sequencing.
- Provisionally recommended upstream scope: scan OpenCodeAvalonia-owned commits/diffs and final selected trees in the `Simoyd/opencode` fork independently from the parent repository. Treat unchanged official OpenCode history as inherited already-public history unless a separate full-upstream audit is explicitly requested.
- Completed in the build investigation: refreshed parent/fork/official refs; parent history/tree scans; available custom-fork commit and retained-tree scans; local-path/session/risky-file/large-object discovery; GitHub branch/release/issue/PR/Actions/artifact/deployment/environment discovery; scanner/tool readiness; integration of latest `origin/dev` into this task branch; and focused Q20 custom-commit/final-tree scanning.
- Completed: normal non-force integration of reviewed task tip `30e8347e...` into private `origin/dev`, followed by containment of the additive receipt; private `origin/dev` is consolidated at `2c4f3d14...`.
- Still excluded from agent execution: deleting parent refs/tags or the 12 remaining contained fork refs without separate authorization, changing the GitHub default branch, changing visibility, force-pushing, rotating credentials, or enabling GitHub settings. The authorized local rewrite is complete; the five divergent obsolete fork refs received separate deletion authorization and are absent.
- Resolved inputs: proceed without an invented custom private-term list; normalize exact maintainer-specific Windows/WSL absolute directory paths and actual run/session identifiers; retain the selected Q20 reachability ref; and accept byte-identical official-upstream findings as inherited already-public risk. Five divergent obsolete fork refs are deleted; the other 12 contained cleanup candidates remain advertised.
- Resolved limitations: retain the two unavailable historical gitlink pointers without recovery or substitution and make no historical recursive-checkout support claim; this repository's first public release is the current sanitized candidate, not historical submodule reproducibility.
- Immediate next action after local candidate acceptance: the operator follows the force-push/ref-cleanup/visibility sequence using the exact accepted candidate identity from the local handoff. Current private `dev` consolidation does **not** sanitize history and must not be copied to public `main`. Agents do not perform or simulate that closeout.

## Decisions for Review

- Locked by the user on 2026-08-21: make all intended changes before the public transition; keep final `main` promotion until the end; remove large historical files; consolidate publication-intended branch history before performing one rewrite.
- Locked by the user on 2026-08-21: existing email exposure is low concern and does not by itself require commit-metadata rewriting. First inventory exact repository email addresses and their roles; retain them if the operator confirms they are already-public/acceptable. A future separate personal email migration is outside this repository plan.
- Email disposition resolved on 2026-08-21: retain both historical addresses unchanged. `siroyd@gmail.com` is a typo and is not the operator's email; `sirnoyd@gmail.com` is the operator-approved, already-public address. Do not add email-address replacement to the rewrite specification.
- Locked workflow direction: use a dedicated `build` investigation phase to freeze evidence and the rewrite specification; only then hand a frozen candidate/specification to `implementation`; hand the exact rewritten candidate to `qa` for old-vs-new tree/history/proof reconciliation before any remote replacement or visibility change.
- Resolved on 2026-08-21: no custom customer/project/domain/machine term comes to mind, so do not invent a list. Default scanners and path/category checks remain the accepted discovery boundary; a later concrete remembered term reopens only that search.
- Resolved on 2026-08-21: use targeted sanitization. Normalize exact maintainer-specific Windows/WSL absolute directory paths and real plan/run/session identifiers. The Windows profile name is an accepted public username, and standalone user/machine names are not rewrite targets merely because they occur. Retain generic platform examples, public repository/account references, Git object identities, and clearly synthetic test/sample identifiers.
- Resolved on 2026-08-21: the original 18 `avalonia/*` branches were in the separate `Simoyd/opencode` submodule fork, not OpenCodeAvalonia. Keep `avalonia/opencode-1-18-20` so current gitlink `66744099...` remains fetchable. The five reviewed divergent obsolete refs were deleted after fresh identity proof. Twelve contained cleanup candidates remain advertised and require separate deletion authorization.
- Resolved on 2026-08-21: accept the five byte-identical official-v1.18.20 selected-tree findings as inherited already-public upstream risk; no broader upstream remediation audit is required.
- Resolved on 2026-08-21: accept the two unavailable historical gitlinks as an explicit historical-checkout/scan limitation. Do not recover, replace, or guess them; they do not block the first public release claim.
- Resolved on 2026-08-21: agents prepare and validate the local rewritten candidate but never force-push it. The operator will manually force-push the accepted candidate to parent `main`, delete obsolete parent branches, and request a separate post-closeout review. Current authorization covers only the normal private push of this task tip into `origin/dev`.

## Blockers

- Local candidate prerequisites are complete: branch/tag disposition, publication-intended integration, frozen source/specification, mandatory large-file rewrite, privacy classification, parent/custom-fork scans, build/tests, bundle, and fresh-clone proof all have current local evidence.
- A final public-surface attestation does not exist because remote closeout and post-closeout review have not occurred. The exact local candidate has complete local scan evidence. Absence of a custom private-term list is an accepted limitation rather than an unresolved input.
- Parent truth is privately integrated: exact two-parent merge `433c7c16...` preserved pre-merge task tip `1da88524...` first and then-current `origin/dev 35632fb4...` second. The final reviewed pre-receipt tip `30e8347e...` and its additive receipt are contained by consolidated private `origin/dev 2c4f3d14...`. Q20 gitlink `66744099...` and merge ancestor `6578e4cf...` are available, the submodule is clean at the recorded gitlink, and the focused Q20 scan is recorded below.
- Two retained historical parent gitlinks, `4123ddab...` and `8befb640...`, are unavailable locally and from the public fork. The operator accepts that those old snapshots cannot restore or scan their exact OpenCode source; retain the pointers unchanged and make no historical recursive-checkout support claim. This accepted limitation is not a current publication blocker.
- Promoting `main` now is intentionally excluded rather than a defect: GitHub still defaults to obsolete `main`, and the user selected final sanitized-candidate promotion as the last branch step before visibility changes.
- **Rewrite construction hard stop — satisfied before construction:** implementation was prohibited from beginning if either relevant repository had an unclassified divergent branch/tag, publication-intended work remained unintegrated, a registered worktree had unresolved include/discard state, a retained candidate-namespace ref preserved another truth history, or the intended parent rewrite source was not one frozen branch. The construction receipt proved those predicates before the single rewrite. Human closeout must still remove or replace public-facing old-history refs before visibility changes.
- No technical blocker remains for private integration; private `origin/dev` is consolidated at `2c4f3d14...`. The separate five-ref fork-cleanup authorization is complete and does not extend to history rewrite, further ref deletion, force-push, `main` promotion, or visibility changes.

## Human Decisions

- **Recommended privacy default:** do not rewrite commit emails merely because they are non-noreply. Inventory them and retain operator-confirmed public/acceptable addresses. Normalize exact maintainer-specific Windows/WSL absolute directory paths and actual plan/session identifiers; retain accepted public user/machine names, public repository-owner references, generic cross-platform path examples, synthetic test identifiers, and synthetic sample-local domains.
- **Plan-history posture — resolved:** retain useful engineering history and use targeted sanitization instead of wholesale plan deletion. The final manifest replaces exact maintainer-local absolute directory paths and actual run/session identifiers while preserving accepted public usernames/machine names and generic/synthetic/public technical evidence.
- **Custom fork refs — resolved:** 13 `avalonia/*` refs remain advertised. Keep selected branch `avalonia/opencode-1-18-20`; the other 12 remaining names are Q20-contained cleanup candidates. The five divergent refs were not merge inputs and are now deleted: `staged-context-v1.14.24` was the old v1.14 integration base; `2026-04-28-turn-boundary-seam` added the later-deleted `/turns` route; `2026-04-28-compact-overflow-replay-boundary` added one fix dependent on that removed route; `stream-root-diagnostics` added temporary opt-in diagnostics absent from Q20; and `2026-07-16-local-sidecar-build-probe` added only a probe sentinel absent from Q20.
- **Unavailable historical gitlinks — accepted limitation:** parent history retains the two missing pointers unchanged. No recovery check or substitute-commit rewrite is required. Public release claims cover the current candidate, not recursive restoration or secret attestation of those two old submodule snapshots.
- **Path/session privacy — resolved:** targeted normalization is approved. The exact manifest is frozen only after private integration so it covers every retained commit once; one current Q20-ledger path is already known, and the history-wide category search remains required.
- **Inherited official-upstream boundary — resolved:** focused Q20 custom commits produced zero GitGuardian incidents. The five selected-tree findings are byte-identical to official `v1.18.20` and already public under another project's ownership. Retain them as an explicit inherited-risk limitation; no OpenCodeAvalonia remediation is required.
- **Remote closeout ownership — resolved:** agent workflow stops after producing and validating an exact local rewritten candidate. The operator manually force-pushes that candidate to parent `main`, removes obsolete parent refs, controls any private rollback copy, changes visibility, and requests post-closeout review. Agent policy still forbids force-push and this decision does not authorize agents to perform it.

### Plain-Language Gitlink And Remote-Rewrite Explanation

- A **gitlink** is the one-line submodule pointer stored by an OpenCodeAvalonia commit for `upstream/opencode`. It records an exact OpenCode commit ID, not the OpenCode files themselves. When Git checks out that parent revision recursively, it asks the separate fork repository for the recorded commit.
- Parent history references 88 distinct OpenCode commits. The current selected commit and 85 other historical commits are available. Two old pointers (`4123ddab...` and `8befb640...`) name commits that are absent from the current local object database and advertised public fork refs. This usually means they were once local-only or were reachable only through a branch/ref that was never published or was later removed. The parent history is readable, but those two exact old snapshots cannot currently restore or scan their OpenCode source.
- Rewriting history produces new commit IDs. GitHub will reject an ordinary push that tries to move existing `dev` or `main` to unrelated rewritten history, and repository policy forbids bypassing that rejection with force-push.
- For this repository, the operator selected a human-owned force-push route instead of an agent-operated non-force replacement. The agent handoff must identify the exact locally validated rewritten commit/tree and the refs that still expose old history. The operator then force-pushes that exact candidate to parent `main`, deletes obsolete parent branches/tags, keeps or destroys any private recovery copy under operator control, changes visibility, and asks for a read-only verification. Agents do not perform or simulate that force-push.
- **Rollback retention** only means keeping the old private history long enough to recover if validation discovers a rewrite mistake. Any recovery copy must stay outside refs that will become public and must not survive the visibility change unless the operator deliberately keeps it in separately private storage.

## End-Of-Implementation Operator Reminder

At the end of implementation/QA and again during public-visibility closeout, explicitly remind the operator to establish a private security-reporting inbox through GitHub:

1. Open the repository on GitHub.
2. Open **Settings**.
3. Open **Security → Code security and analysis**.
4. Enable **Private vulnerability reporting** when GitHub makes that setting available for the repository's visibility/state.
5. Verify that the private reporting route is actually available before claiming the security-reporting documentation is complete.
6. Finalize or verify `SECURITY.md` directs suspected vulnerabilities to GitHub's private vulnerability reporting feature, tells reporters not to open a public issue, and honestly states that the project is maintained on a best-effort basis with no guaranteed response or remediation timeline.

This is an operator-owned external GitHub setting. Agents must not enable it without separate external-mutation authorization. It does not block investigation, source/document preparation, branch consolidation, history rewrite, or QA; it blocks the final public-security-reporting readiness claim until the setting and matching `SECURITY.md` route agree.

## Intent

Prepare a future, operator-authorized scan before making the repository public or treating it as a public tech-demo source snapshot.

The goal is not to create a compliance evidence package. The goal is to use multiple automated scanners plus conservative local-data history checks to surface any obvious secret, credential, private-path, personal-data, generated-artifact, or binary-history risk that existing human review missed.

The final local rewritten-candidate scan is complete. The 2026-07-28 read-only advisory snapshot remains historical evidence only; it does not replace the renewed exact-candidate scan. A separate post-closeout scan of actual advertised/public surfaces remains pending because human remote closeout has not occurred.

## 2026-08-22 Local Rewrite And QA Status

- Frozen source remains `adc2dbc25ac51a8cf96910759b787914567d6505` / tree `c1a93051e0820c95c5abb430512f2f3b0970fd7a`. The original one-to-one rewrite map remains exact for its mapped base `2403a8f03037c11c88e8a71835acc664baa89fa7` / tree `4c9813183b2536f7d032b37ff2e0fd9297dfddb9`.
- The final local candidate is the mapped base plus one direct documentation-only commit that repairs stale lifecycle status in this plan and its `plans/README.md` route. The final handoff records the resulting exact commit/tree without making this tracked document self-referential.
- Mapped-base proof still has `1,656` commits, `248` merges, one root, complete ordered-parent/header/message reconciliation, exactly `370` transformed source-tip paths, zero historical ZIP reachability, zero recognized profile selectors, zero occurrences of all `1,198` raw execution identifiers, stable placeholders, unchanged mapped gitlinks, and selected Q20 `66744099...`.
- Additive-delta proof establishes one parent equal to the mapped base, exactly two changed Markdown paths, no mode/type/gitlink change, no product/test/configuration delta, and zero reintroduction of the frozen profile/identifier selectors or removed ZIP path/blob.
- Required WSL-local validation was renewed on the exact additive candidate: solution build, canonical fast tests, complete sidecar-aware slow tests, sanitized parent history/current-tree scans, selected-Q20 scans and official-v1.18.20 comparison, complete bundle verification, and genuinely fresh-clone integrity/privacy proof all passed under the accepted scanner and two-unavailable-gitlink limitations.
- No raw scanner report/cache, scanner-owned ignore mutation, Python proof cache, replacement/backup/alternate candidate ref, remote, tag, or compatibility history is retained in the candidate namespace. No remote contact or mutation was performed during this reconciliation.
- Local QA completion is not public readiness. The operator still owns exact-candidate force-push to parent `main`, old parent-ref cleanup, rollback-copy disposition, visibility transition, Windows-native checks, GitHub security/wiki/settings verification, and post-closeout review.

## Accepted Scope

- Scan the selected publication checkout after final pre-publication merges.
- Scan local Git history for all refs present in the selected checkout unless the operator narrows scope explicitly.
- Scan the current working tree, including ignored/untracked files, for accidental local artifacts before publication.
- Scan `upstream/opencode` separately when it is initialized and intended to be public/tryable as part of the parent repo story.
- Use cloud-backed GitGuardian/ggshield scanning; the user explicitly accepted cloud scanning for this audit route.
- Output only sanitized findings to the agent transcript: detector/category, verified/unknown status, commit/ref/path/line when available, and a short risk classification.

## Non-Goals

- Do not run the scan during plan creation.
- Do not create persistent scanner report files by default.
- Do not print raw secret values, tokens, private keys, cookies, or credential-bearing JSON.
- Do not commit scanner output, generated reports, logs, audit clones, or remediation artifacts.
- Do not rotate secrets, rewrite history, delete files, enable GitHub settings, or push changes unless separately authorized after findings are classified.
- Do not claim absence of secrets; report only that the selected tools did or did not detect findings.

## 2026-07-28 Advisory Snapshot

### Candidate And Status

- Examined parent candidate: clean local `dev` equal to `origin/dev` at `c18e80b6bb413d243e25c654f3646c847e16d386`.
- GitHub repository visibility remained private.
- GitHub's default branch remained stale `main`; current repository integration authority remained `dev`.
- No repository, submodule, GitHub, or publication mutation was retained. A GitGuardian submodule attempt created its standard local cache and `.gitignore` entry; both were removed immediately and parent/submodule cleanliness was reverified.

### Parent History Results

| Tool | Result | Sanitized classification |
| --- | --- | --- |
| Gitleaks 8.30.1 | 6 heuristic `generic-api-key` findings | Agent/session identifiers and high-entropy planning prose; no credential was confirmed. |
| TruffleHog 3.95.5 | 4 unverified URI findings | Test-fixture URI material; zero verified findings. |
| ggshield 1.51.0 / GitGuardian engine 2.168.0 | 0 incidents, 0 occurrences across 1,545 scanned commits | No GitGuardian parent-history finding. |

This is evidence of no confirmed parent-history secret from these scanners, not proof that the history contains no secret.

### Current Working-Tree Results

- Gitleaks reported 161 heuristic findings: 146 in ignored generated upstream source archives, 11 in the initialized already-public upstream checkout, and 4 in parent planning documents.
- TruffleHog reported 60 unverified findings and zero verified findings: 39 in ignored artifacts, 18 in ignored copied sidecar binaries under sample build output, and 3 URI findings in tests.
- The ignored build/archive/binary material would not be published by a repository visibility change, but it makes the current development checkout a noisy final-audit target. The future final scan should use a clean publication candidate and separately classify any intentionally retained ignored evidence.

### Upstream Submodule Results

- The parent gitlink targeted a publicly reachable commit in the already-public `Simoyd/opencode` fork.
- Gitleaks reported 77 heuristic history findings: 75 generic-key patterns, one authorization-header example, and one Google-key-pattern fixture. Spot checks reached public client identifiers, documentation placeholders, deliberate secret-detection fixtures, and ordinary high-entropy source identifiers; the complete set was not individually dispositioned.
- TruffleHog reported 52 unverified findings and zero verified findings.
- The full ggshield repository scan timed out after 20 minutes and produced no accepted result. Parent cleanliness therefore does not establish complete submodule-history cleanliness.

### Non-Secret Public-Readiness Findings

- The private GitHub repository's default `main` branch was approximately 1,531 commits behind current `dev`; changing visibility without first aligning the public front door would expose obsolete code/docs/workflow as canonical.
- Exact maintainer-local home/UNC path examples, agent/session identifiers, and non-noreply Git author identities are present in current files/history. These are privacy and publication-policy decisions, not confirmed credentials.
- History contains a removed 48,134,041-byte ZIP with one unencrypted executable entry of 140,639,744 bytes uncompressed. Scanners did not identify a secret there, but provenance, redistribution, history-size, and retention remain operator decisions.
- MIT `LICENSE`, upstream/third-party `NOTICE`, preview package metadata, and independence wording are present. Public-operation gaps include `SECURITY.md`, contribution/community templates, branch/ruleset protection, configured security-analysis settings, constrained Actions policy, and repository description/homepage.
- The repository can be prepared for pre-release source visibility independently of package release. It is not release-ready: current CI is manual-only, and tags/releases/NuGet publication, stable API, signing/attestation/SBOM, complete Windows/manual proof, and release-sidecar provenance remain unclaimed.

### Snapshot Conclusion

- No confirmed parent-repository secret was found.
- Public-source safety is not yet attestable because the candidate is not frozen, the submodule GitGuardian lane is incomplete, privacy/history decisions remain open, and GitHub's default branch is stale.
- Release readiness is a separate later workstream and is not implied by completing this plan.

## 2026-08-21 Privacy Posture Detail

The privacy question is broader than credentials. Current evidence distinguishes the following categories; counts are advisory snapshots and must be refreshed on the frozen candidate.

| Category | Current evidence | Public-risk interpretation | Recommended disposition |
| --- | --- | --- | --- |
| Maintainer-local absolute directory paths | Hundreds of current/history paths, concentrated in workflow and planning documentation | Not treated as credentials; exact checkout layouts are unnecessary public implementation detail | Normalize exact Windows/WSL absolute directory paths during current-tree edits plus the single rewrite. The public Windows profile name and standalone machine/user names remain accepted unless an independent secret/personal-data finding establishes otherwise. |
| Git author/committer identity | All current commits carry non-noreply metadata; no `.mailmap` exists | Normal Git provenance; the operator currently considers established public email exposure low concern | Inventory exact addresses and roles, then retain those explicitly accepted. Rewrite commit metadata only if an address is rejected; `.mailmap` alone changes display, not stored commit bytes. |
| Agent/session identifiers | Common in plans; smaller numbers occur in source/tests/samples | Opaque ids are not credentials, but actual run ids can correlate internal sessions and operational history; synthetic ids may be necessary fixtures | Remove or replace actual plan/run identifiers; retain clearly synthetic source/test identifiers that prove product behavior. |
| Plan, prompt, transcript, and incident prose | Primarily under `plans/`, with smaller docs/test representation | Filenames alone do not prove raw conversations, but detailed execution records can expose internal workflow, exact prompts, provider/account facts, local paths, or decision chronology | Keep useful engineering plans; normalize only exact maintainer-specific Windows/WSL directory paths and actual run/session identifiers. Any separately detected secret, account datum, or personal-data item remains a classified finding requiring explicit disposition before it enters the manifest. |
| Historical archive/binary | One removed 48,134,041-byte ZIP contains one 140,639,744-byte uncompressed executable | No scanner-confirmed secret, but it is unnecessary history weight and creates provenance/redistribution risk | Mandatory removal across rewritten history. Do not extract or execute it as part of the rewrite. |
| Customer/internal terms | No customer/tenant evidence was established; sample-local domain patterns appear synthetic; the operator identified no concrete additional term | Absence cannot be proven from memory, but inventing generic terms would add scanner noise without protecting a known asset | Proceed without a custom list using default scanner/category checks. Reopen only if a concrete private name/domain/machine/project term is later remembered. |
| Credential/config syntax | Prior parent scanners found heuristic or unverified fixtures, no confirmed credential | Syntax in code/tests/docs is not itself a secret; a verified credential remains urgent even if history will later be rewritten | On any confirmed hit, rotate/revoke first, then include removal in the rewrite. Never treat rewriting as credential invalidation. |
| Ignored local artifacts | Development checkouts may contain archives, build output, screenshots, logs, or copied runtime binaries | Ignored files are not published by a visibility toggle, but may contain sensitive evidence and make final scans noisy | Use a clean candidate for publication proof and separately classify/delete only authorized local artifacts; never infer tracked-history safety from ignored status. |

Recommended current posture is **targeted sanitization**, not wholesale removal of engineering history: normalize exact maintainer-specific Windows/WSL absolute directory paths and actual run/session identifiers; preserve accepted public user/machine names, generic technical examples, synthetic fixtures, public account/repository references, and useful sanitized plans. Any newly detected secret or other personal/account datum requires separate classification and explicit disposition rather than automatic prose removal.

### Exact Email Inventory

Current available parent refs contain exactly two commit-metadata addresses:

| Address | Parent author commits | Parent committer commits | Observed names | Current assessment |
| --- | ---: | ---: | --- | --- |
| `siroyd@gmail.com` | 1,149 | 1,149 | `Mr.`, `Simoyd` | Operator-confirmed typo and not the operator's email. Retain unchanged; it is also already present in advertised history of the public fork, including selected ancestry. |
| `sirnoyd@gmail.com` | 497 | 497 | `Mr. Moyd` | Operator-approved public historical identity. Retain unchanged; it is already present in advertised history of the public fork. |

At exact scanner/review anchor `986af55d...`, the parent counts total 1,646 reachable commits, and author/committer distributions are identical. The additive review-remediation successor changes only this ledger; its final tip identity and resulting one-commit approved-address increment belong in the local handoff rather than a self-referential plan hash. Outside this publication ledger's approved inventory, current tracked file content contains neither accepted address as personal application data: other email-shaped values are `.invalid` test sentinels, a Git SSH URL, or package/version syntax. Historical patch content likewise yielded only those synthetic/technical forms. This does not establish where else the addresses may exist on the internet; it establishes that both are already reachable through current remote refs of an independently public fork.

The operator approved retaining both exact addresses, so the rewrite specification must leave commit metadata unchanged unless a later explicit decision supersedes this one. A future migration to a new private/personal address changes future Git configuration and account practice; it does not require rewriting these accepted historical identities.

## Parent Branch And Single-Rewrite Shape

- Refreshed parent evidence is locally consolidated but not remotely single-truth: `origin/dev 35632fb4...` and stale `origin/main cd564646...` are ancestors of scanner/review anchor `986af55d...`; at that anchor, `main` has zero unique commits and is 1,632 commits behind. Only the protected-root `dev` worktree and this task worktree remain registered.
- Freeze only after this branch is integrated into the private truth branch, every branch/tag receives an inclusion/discard disposition, and all intended task tips are contained by the final source.
- Build one frozen rewrite-source branch from final `dev`. For every later branch: already-contained is a no-op, an ancestor may fast-forward, and genuine divergence requires a real two-parent merge when the work is publication-intended.
- Rewrite that one frozen source while preserving merge topology. At minimum remove the historical ZIP path; add commit-metadata and content replacements only from the approved privacy specification.
- Rewriting one branch does not make old objects disappear while pre-rewrite branches/tags remain advertised. After proof and separate destructive authorization, old public-facing refs must be deleted/recreated or otherwise replaced while the repository is still private. Private rollback evidence must have an explicit owner, location, retention period, and destruction decision; do not leave a remote backup branch that becomes public accidentally.

## Upstream Fork Scan Boundary

Yes: the parent and `upstream/opencode` need separate treatment. A parent Git commit stores only the submodule URL and one gitlink commit id; it does not embed or scan the fork's tree/history.

The recommended independent fork audit is not a claim that all official OpenCode history is this repository's responsibility. It should:

1. freeze authoritative official OpenCode refs/tags;
2. identify custom commits reachable from the final selected gitlink, retained `avalonia/*` refs, and historical gitlinks that remain in rewritten parent history;
3. subtract commits proven reachable from official upstream;
4. scan the resulting OpenCodeAvalonia-owned commit diffs; and
5. separately scan each retained custom final tree.

The fork originally advertised 18 `avalonia/*` branches in `Simoyd/opencode`, not the parent repository. Five divergent obsolete branches are now deleted. Thirteen remain and are contained by selected `66744099...`; keep selected `avalonia/opencode-1-18-20`, while the other 12 remain cleanup candidates. The prior exact official-ref boundary produced a 100-commit available custom ownership set; Q20 adds exactly two custom commits relative to Q15 after excluding official target ancestry, and both received focused GitGuardian scanning. Parent history at `986af55d...` names 88 distinct gitlinks: 86 objects are available and the two missing values are an accepted historical limitation.

#### Five Divergent Fork Refs In Plain English

| Fork ref | Unique graph commits | What it contains | Why it is not merged into Q20 | Disposition |
| --- | ---: | --- | --- | --- |
| `staged-context-v1.14.24` | 3 | Old v1.14.24 release ancestry plus the first staged-context/Avalonia seams | Q20 already carries the current staged-context implementation through later selected lineage; merging this old release line would reintroduce superseded history | Deleted 2026-08-21 after exact tip proof |
| `2026-04-28-turn-boundary-seam` | 5 | The old staged-context line plus `GET /session/{sessionID}/turns` | Candidate B explicitly deleted `/turns`; current transcript/history authority does not use that route | Deleted 2026-08-21 after exact tip proof |
| `2026-04-28-compact-overflow-replay-boundary` | 6 | One overflow replay fix on top of the old `/turns` route | The fix depends on the removed route and has no current consumer | Deleted 2026-08-21 after exact tip proof |
| `stream-root-diagnostics` | 11 | The old route line plus temporary stream-correlation diagnostic endpoints/files | Current Q20 omits those diagnostic files/routes; durable incident evidence lives in parent plans/docs instead | Deleted 2026-08-21 after exact tip proof |
| `2026-07-16-local-sidecar-build-probe` | 1 | One diagnostic text sentinel used to prove local-only build behavior | The sentinel file is absent from Q20 and has no product/runtime role | Deleted 2026-08-21 after exact tip proof |

#### 2026-08-21 Divergent Fork Ref Deletion Receipt

- Fresh remote evidence matched every reviewed cleanup tip before deletion: `staged-context-v1.14.24` at `5a259e60...`, `2026-04-28-turn-boundary-seam` at `6946c54e...`, `2026-04-28-compact-overflow-replay-boundary` at `22e515ae...`, `stream-root-diagnostics` at `6f849bc2...`, and `2026-07-16-local-sidecar-build-probe` at `27372681...`.
- One normal authenticated push deleted only those five exact `refs/heads/avalonia/*` names from `https://github.com/Simoyd/opencode.git`.
- Post-deletion refetch and `ls-remote` proof found none of the five names. It found 13 remaining `avalonia/*` refs: selected `avalonia/opencode-1-18-20` at `66744099...` plus 12 cleanup candidates, each freshly proven an ancestor of selected Q20.
- This cleanup changed no parent file, parent gitlink, upstream commit, tag, selected branch, product/runtime surface, or GitHub visibility/default-branch setting.

Because `Simoyd/opencode` is already public, custom-fork scanning is still necessary hygiene and rotation evidence, but it cannot prevent first exposure of anything already published there. Unchanged official upstream history is an explicit inherited-public-risk boundary unless the operator separately requests a full third-party audit.

## Current Tool Readiness Snapshot

Read-only readiness checks before this plan found the minimum tool stack available in WSL; the same minimum versions/routes were reconfirmed on 2026-07-28:

- `gitleaks` 8.30.1
- `trufflehog` 3.95.5
- `ggshield` 1.51.0
- `git-filter-repo` available
- `gh` 2.92.0 authenticated as `Simoyd`
- GitGuardian quota check succeeded with available quota

Optional tools were still missing at readiness-check time and are not blockers for the minimum scan: `detect-secrets`, `pre-commit`, `git-sizer`, `git-secrets`, `bfg`, `git-lfs`, `docker`, and `java`.

## 2026-08-21 Build Investigation Snapshot

This is a current-ref investigation snapshot, not the final rewritten-candidate attestation. Raw scanner reports remained transient outside the repository and are not committed.

### Tool And Candidate Evidence

- Available locally: Gitleaks `8.30.1`, TruffleHog `3.95.5`, ggshield `1.51.0` / refreshed GitGuardian quota `5,558` before the latest lanes, `git-filter-repo`, `jq 1.7`, and authenticated GitHub CLI `2.92.0`.
- No additional scanner/rewrite package installation is required. `git-sizer` remains optional because direct object enumeration found the exact large-blob set.
- Parent remote branches remain only `dev` and stale default `main`; no parent tags are advertised. Both are contained by exact scanner/review anchor `986af55d...`, with no `main`-only commit.
- Parent snapshot scans cover exact commit `986af55dae1b87091141bbaeeede7c321717a3b3`, tree `8847c2a1f527cc62807f279e4a4ac950aa947596`, including fetched `origin/dev 35632fb4...`, Q20 parent changes, and the publication investigation commits. Q20 submodule source `66744099...` is available and separately scanned. The additive review-remediation successor is a ledger-only delta and receives targeted final-tree scanning before handoff.

### Latest Parent Integration Evidence

- Required divergence handling passed: merge `433c7c1630a25f2af5d01363bc2073aabda384b0` has exact parents `1da88524bd348919da8c516b341a586d6bf90c3b` then `35632fb438de21134f58a31f110b84717082bfe2`; both are ancestors and there were no conflicts.
- The final task delta from `origin/dev` is limited to this publication ledger and two stale selected-source cells in the public-alpha matrix. The integrated code/doc source pin is internally consistent at `1.18.20-avalonia.dev` / `667440997...` after those cells are corrected in this task candidate.
- The inherited Q20 ledger records passed exact-source, current-RID artifact/runtime, focused/risk, canonical fast, and all-slow proof. This publication task did not rerun those product suites because the integration produced no product-tree delta relative to the already validated `origin/dev` candidate.

### Independent Hard-Risk Review

- Comprehensive read-only publication/security review `session-id-1191` covered exact candidate `986af55d...`, tree `8847c2a1...`, both merge parents, complete task/base deltas, branch/ref and large-object facts, Q20 ownership evidence, GitHub surfaces, privacy limitations, and the public-alpha correction.
- The review admitted two direct documentation repairs: anchor every inventory/scanner claim consistently to `986af55d...` and add an explicitly authorized private-integration phase before post-integration refresh/freeze. Both are repaired in the additive ledger successor; no product, scanner, rewrite, ref, or GitHub mutation was authorized by the review.
- Targeted read-only re-review `session-id-1190` verified exact repair candidate `f16866b7...`, tree `84605a8f...`, and closed both admitted mechanisms with no new decision or finding. This additive receipt does not change the evidence anchor, counts, phase order, product tree, scanner classes, refs, or GitHub state. Raw scanner reports remain transient, so detector totals are owner evidence; the comprehensive reviewer independently confirmed topology, ref classes, large-object facts, available/missing gitlink classes, GitHub surfaces, and absence of new raw private material in the candidate delta.
- Comprehensive read-only decision-recording review `session-id-1189` covered exact candidate `e55d9afe...`, tree `e521391c...`, and the complete user-disposition delta. It independently reproduced the 18-branch contained/divergent split and 88/86/2 gitlink inventory, confirmed the gitlink and non-force rewrite explanations, and admitted two bounded wording repairs: remove unapproved broad prose-deletion authority and reconcile private-integration plus branch-disposition ledgers.
- Both decision-recording findings are directly repaired in additive candidate `09dff2ab...`, tree `aecc7d8c...`. Targeted read-only re-review `session-id-1188` closed the sanitization-boundary and authority-ledger mechanisms with no new finding or decision; its receipt adds no execution authority and does not change the decision semantics.
- Comprehensive read-only private-integration handoff review `session-id-1187` covered exact candidate `92999d11...`, tree `d29fefcf...`, the accepted missing-object limitation, narrowed privacy selectors, all 18 fork refs, the five divergent-ref table, selected-Q20 retention, parent-versus-fork cleanup, authorized private integration, and human-only final closeout. It independently confirmed the fork topology/no-merge conclusion and admitted two direct plan reconciliations: remove stale agent-operated closeout authority and narrow two residual privacy clauses.
- Both private-integration review findings are repaired in additive candidate `152346f2...`, tree `b3f4828f...`. Targeted read-only re-review `session-id-1186` closed the phase-ownership and privacy-selector mechanisms with no new finding or decision and accepted the candidate for the authorized normal private `dev` integration gates.

### Parent Scanner Results

| Scope/tool | Sanitized result | Classification |
| --- | --- | --- |
| History / Gitleaks | 6 `generic-api-key` findings | Opaque agent/session ids and high-entropy planning prose in four plan files; no credential. |
| History / TruffleHog | 4 unverified URI findings; 0 verified | Two deliberate loopback-with-userinfo security fixtures represented across historical lines. |
| History / ggshield | 0 incidents / 0 occurrences | No GitGuardian parent-history finding. One 1.26 MiB historical Markdown plan was skipped by ggshield's fixed 1 MiB content ceiling, but Gitleaks/TruffleHog and direct object/path inspection covered the candidate class. |
| Current task tree / Gitleaks | 4 `generic-api-key` findings | Same plan/session-id heuristic class. |
| Current task tree / TruffleHog | 2 unverified URI findings; 0 verified | Same loopback test fixtures. |

No confirmed parent credential was found. Credential-like syntax remains widespread in code/tests/docs, but the independent scanners classified only the rows above.

### Parent Private-Data And Large-Object Results

- Default path-only history checks reach hundreds of operational/local-path files and hundreds of plan/session-id files. These are privacy-policy candidates, not credential findings; the bulk is workflow paths, generic platform examples, tests, and historical plans.
- No operator-provided private customer/project/domain/machine term list was available, so that semantic search remains the one content-discovery input scanners cannot infer.
- The latest integrated delta adds one tracked exact maintainer-local worktree path in `plans/2026-08-21-opencode-1-18-20-update-plan.md`; it adds no credential-syntax path and no unapproved email outside this ledger's approved inventory. This is a privacy-disposition item, not a credential finding.
- Historical risky-filename enumeration found exactly one path: `src/OpenCodeAvalonia.Runtime/runtimes/win-x64/native/opencode-windows-x64-baseline.zip`.
- Exact object enumeration found only two blobs at least 1 MiB: the mandatory-removal ZIP (`48,134,041` bytes) and retained Markdown plan `plans/2026-07-17-event-runtime-liveness-repair-max-confidence-plan.md` (`1,266,239` bytes).
- The approved rewrite categories are: mandatory ZIP-path removal; targeted replacement/removal of exact maintainer-specific Windows/WSL absolute directory paths and actual run/session identifiers; and no email, public-username, or standalone machine-name rewrite. The exact path/content selector manifest is derived once from the final integrated source and frozen before rewrite; generic/synthetic/public examples remain.

### Custom Fork Delta And Tree Results

- Fork and exact official OpenCode refs/tags were refreshed for the prior complete lane. Integrated parent history at `986af55d...` contains 88 distinct gitlinks: 86 objects are available; unavailable are only historical objects `4123ddab...` and `8befb640...`.
- The prior available ownership boundary contains 100 commits reachable from historical gitlinks or 17 then-advertised `avalonia/*` branches but not from refreshed official OpenCode heads/tags. Current Q20 contributes exactly two additional custom commits relative to Q15 after official-target subtraction.
- Custom-commit Gitleaks found one synthetic diagnostics-test `actionToken` fixture; TruffleHog found 0 custom findings; per-commit GitGuardian scans found 0 incidents / 0 occurrences across all 100 available custom commits.
- Prior selected `6f6ad604...` plus all five divergent branch-tip trees were scanned separately. TruffleHog found 272 unverified and 0 verified rows; Gitleaks found 52 heuristic rows; GitGuardian found 12 incidents. Every GitGuardian tree incident was in an official-upstream path untouched by the then-available 100 custom commits.
- Focused Q20 custom-commit GitGuardian scans found 0 incidents / 0 occurrences for merge `6578e4cf...` and additive QA commit `66744099...`. Selected Q20 tree `66744099...` produced 25 Gitleaks heuristics (`23` generic, one curl-header pattern, one GCP-key pattern), 54 TruffleHog unverified / 0 verified rows, and five GitGuardian incidents. All five GitGuardian paths have byte-identical blobs in exact official `v1.18.20`; they comprise one scanner-validated Google-key-pattern test fixture and four heuristic localization/community-link/CLI-help classes. They are inherited already-public upstream findings, not custom-authored secret evidence.
- The five divergent branches were current-authority-superseded/diagnostic-only, required no merge, and were deleted after fresh exact-tip proof. Q20 branch `avalonia/opencode-1-18-20` remains remotely reachable, contains selected `66744099...`, and remains required for public submodule fetchability.

### GitHub Non-Git Surface Results

- Repository remains private with stale default `main`; both advertised branches are unprotected. Relative to scanner/review anchor `986af55d...`, `main` is 1,632 commits behind with zero unique commits. There are 0 releases, 0 release artifacts, 0 issues/pull requests, 0 deployments, 0 environments, and 0 Pages site; the prior API snapshot also found 0 forks.
- There are 54 historical Actions runs and no Actions artifacts. All run logs are unavailable; the newest log endpoint returns HTTP `410`, and every run is older. No external scanner can recover expired GitHub logs unless the operator retained a separate copy.
- Wiki is enabled, but page content is not exposed through the repository API used here. The operator should verify in the GitHub UI whether any wiki pages exist before visibility changes.
- Secret-scanning, code-scanning, and Dependabot alert APIs are unavailable in the repository's current configuration. This is not evidence of zero alerts; enable/verify the intended GitHub security settings during authorized public closeout.

### What Still Requires Human Or External Input

No additional command-line tool must be installed or run externally to finish the automated investigation. Remaining non-agent inputs/actions are:

1. **Local rewrite and QA — completed:** the exact frozen source was transformed once, the mapped base received one direct documentation-only lifecycle reconciliation, and the resulting candidate passed renewed local proof without remote mutation.
2. **Human final closeout:** after the agent supplies an exact locally validated rewritten candidate, the operator force-pushes it to parent `main`, deletes old parent refs, changes visibility, and requests post-closeout review.
3. **Fork cleanup:** the five divergent obsolete refs are deleted. The 12 obsolete contained fork refs remain advertised and may be deleted only under separate authorization; retain `avalonia/opencode-1-18-20` or an equivalent ref containing `66744099...`.
4. **GitHub UI checks:** inspect the wiki, later enable Private Vulnerability Reporting plus secret scanning/push protection as available, and verify `SECURITY.md` matches the real private route.
5. **Adjacent public-doc proof:** the landed public-alpha plan records a Windows/native-PowerShell parser confirmation because WSL-native `pwsh` is unavailable. This is not a secrets-investigation tool requirement, but it remains a separate pre-publication operator checkpoint.

## Safety Rules For The Future Scan

1. Build investigation scanning and the latest parent merge were reauthorized on 2026-08-21 and are recorded above. Run the final attestation only after all intended work is integrated and the rewritten publication checkout is frozen.
2. Do not fetch or mutate refs unless the user explicitly authorizes refreshing remote refs for the audit.
3. Keep scan output transient. Prefer stdout through redaction/sanitization pipelines over files.
4. If a scanner cannot be made to emit sanitized output, stop and ask the user to run that scanner locally or approve a temporary outside-repo report path.
5. Never use `--show-secrets`, scanner debug logging, shell tracing, or report formats that include raw values in the agent transcript.
6. Treat every scanner report as sensitive even when redacted.
7. If a real credential is detected, report only the category/location and tell the user to rotate/revoke it manually before any history-rewrite decision.
8. If local/private data is detected, report the path/commit category and ask whether it should be public, rewritten, or left as accepted local-path documentation.
9. Scanner nonzero exit codes caused by findings are expected scan results, not command-validation failures; nonzero scan/tool errors still count as blocked or partial execution.
10. Do not run ggshield history scanning directly against the selected publication checkout until the executor has a repo-authorized transient route that prevents or contains its `.cache_ggshield`/`.gitignore` mutation. Reverify and restore exact cleanliness after every scanner lane; never commit scanner cache state.

## Execution Plan

### Agent Phase Ownership

1. **`build` — current investigation and decision packet.** Refresh authorized parent/fork refs; resolve worktree/branch/tag inventories; produce the exact email/private-term/large-object/custom-fork finding set; and record the operator decisions needed before shared-branch integration. This phase may construct the local task candidate but does not update shared `dev`, rewrite, delete, push, or change visibility.
2. **Completed private integration closeout — before freeze.** Repository `worktree-flow` re-fetched `origin/dev`, proved it was an ancestor of reviewed task tip `30e8347e...`, verified the unchanged selected gitlink was remotely reachable, validated the docs-only outgoing delta, pushed only task `HEAD` to private `origin/dev`, re-fetched, and proved exact equality/containment. No rewrite, ref deletion, `main` promotion, or visibility change occurred.
3. **Completed `build` post-integration refresh and frozen specification.** From the integrated private truth, refreshed parent/fork/GitHub evidence; proved every intended branch/tag/worktree disposition; and froze the single rewrite-source SHA, approved transformation manifest, expected tip-tree delta, commit/topology invariants, scanner routes, and human-closeout handoff requirements.
4. **Completed `implementation` rewrite construction.** Reproved the single-truth/no-divergence hard gate, applied the frozen manifest once in the isolated candidate, and passed the earliest large-blob/topology falsifier without a public/remote replacement.
5. **Completed `qa` exact reconciliation.** Reproved the mapped old/new history and tree, the authorized additive documentation delta, removed-object unreachability, build/tests, parent/custom-fork scans, bundle, and a fresh-clone candidate.
6. **Human rewritten-ref closeout — pending and still private.** After local candidate acceptance, the operator owns force-pushing that exact candidate to parent `main`, deleting obsolete parent refs, changing visibility, and requesting a separate read-only post-closeout review. Agents do not perform this phase.
7. **Operator security-reporting checkpoint.** At implementation handoff and public closeout, surface the manual reminder above. Do not claim `SECURITY.md` reporting readiness until GitHub private vulnerability reporting is enabled/verified and the documented route matches it.

### Phase A - Consolidate And Freeze Before Scanning/Rewriting

1. Refresh authorized parent/fork remote evidence while both repositories remain private/public in their current states; inventory every advertised branch/tag, registered worktree, historical parent gitlink, release/artifact surface, and GitHub non-Git surface relevant to visibility.
2. Resolve uncommitted worktree ownership and operator decisions. Under separate private-integration authorization, integrate every publication-intended parent branch into remote `dev` using contained/no-op, ancestor/fast-forward, or real divergent merge semantics. Record explicit abandonment for branches not intended for publication; do not silently omit unique work.
3. Prove remote `dev` contains this task tip, then return to post-integration investigation. Re-fetch all relevant refs and restart this phase if private `dev` moved after containment proof.
4. Completed: independently dispositioned and deleted the five divergent custom-fork branches after exact-tip proof; every retained selected/historical gitlink is remotely recoverable or covered by the accepted two-object limitation.
5. Completed: created and froze rewrite-source `adc2dbc2...`. The later additive candidate commit changes only the two routed lifecycle documents and does not alter or reopen the frozen source transformation.

### Phase B - Pre-Rewrite Discovery And Specification

1. Run the parent history/tree scanners and private-data checks below against the frozen source to find the complete transformation set. No custom known-private term list is required under the accepted limitation; rerun that lane only if a concrete term is later supplied.
2. Run the custom-fork delta/final-tree scan using the ownership boundary above. Rotate/revoke any confirmed credential before history work.
3. Freeze one reviewable rewrite specification: exact large-file paths/blob identities, approved content replacements/removals, approved commit-metadata mapping, merge-topology preservation, expected final tree, and rollback retention/destruction handling.

### Phase C - One Rewrite And Earliest Falsification Proof

1. Rewrite only the isolated frozen rewrite-source branch under explicit implementation authorization; preserve merge topology and do not publish it over existing refs yet.
2. Earliest falsifier: prove the historical ZIP path/blob is unreachable from every candidate ref and that expected merge parents/topology remain coherent. Stop before broad scan/validation if either predicate fails.
3. Prove final-tree equivalence except approved privacy edits, exact selected gitlink identity/reachability, approved commit-metadata mapping, no old source refs in the candidate namespace, and ordinary repository build/test validation on the exact rewritten tree.

### Phase D - Final Scan, Candidate Handoff, And Human Public Transition

1. Run the complete sanitized parent and custom-fork scan against the exact rewritten candidate. Repeat after any remediation.
2. Prove the exact local rewritten commit/tree through old/new reconciliation, build/tests, complete sanitized scans, selected gitlink reachability, and a fresh local clone. Produce an explicit handoff SHA plus old-ref exposure checklist; agents do not push rewritten refs.
3. The operator force-pushes that exact accepted candidate to parent `main`, deletes obsolete parent refs/tags, controls any private rollback copy, and changes visibility. The current private `dev` integration is unsanitized consolidation history and must not remain as a public advertised ref unless the operator deliberately replaces it with the accepted rewritten candidate.
4. After the operator closeout, run a separately requested read-only review of advertised heads/tags, hidden PR refs, forks, releases, Actions artifacts, packages, issues, wiki content, default branch, recursive submodule fetchability, and unauthenticated front-door behavior.
5. Enable/verify public security/community settings separately; do not claim readiness until the real GitHub settings and repository documentation agree.

### Phase 0 - Preflight

Run from the selected publication checkout.

Activation gate: planning has been reactivated, but scan execution remains later work. Confirm that all intended changes and branch/fork dispositions are complete, the rewrite-source or post-rewrite candidate is frozen for the applicable scan stage, and the intended final GitHub branch choreography is recorded. If any condition is absent, stop without scanning.

```bash
git rev-parse --show-toplevel
git branch --show-current
git status --short --ignored --untracked-files=all
git for-each-ref --format='%(objectname) %(refname)'
git submodule status --recursive
gitleaks version
trufflehog --version
ggshield --version
ggshield --no-check-for-updates quota
```

Report:

- checkout path
- branch/ref being scanned
- whether the working tree contains ignored/untracked files that are expected local artifacts
- whether `upstream/opencode` is initialized and has a clean status
- scanner versions

### Phase 1 - Git History Secret Scanners

Use at least three independent scanners: Gitleaks, TruffleHog, and ggshield.

#### Gitleaks

Gitleaks supports full redaction and stdout reporting.

```bash
gitleaks git . \
  --log-opts="--all --full-history" \
  --max-archive-depth=2 \
  --max-decode-depth=2 \
  --redact=100 \
  --no-banner \
  --report-format=json \
  --report-path=-
```

If findings appear, summarize only redacted finding metadata: rule id, description/category, commit, file, line, and redacted secret marker.

#### TruffleHog

TruffleHog JSON can contain sensitive fields, so pipe it through a sanitizer and do not print raw JSON.

```bash
trufflehog git "file://$PWD" \
  --results=verified,unknown,unverified \
  --archive-max-depth=2 \
  --json \
  --no-update \
  | jq -r '[
      .DetectorName,
      (.Verified | tostring),
      (.SourceMetadata.Data.Git.commit // ""),
      (.SourceMetadata.Data.Git.file // ""),
      (.SourceMetadata.Data.Git.line // ""),
      (.Redacted // "<redacted>")
    ] | @tsv'
```

If the JSON shape differs or sanitizer errors, stop before printing raw output.

#### ggshield

Do not pass `--show-secrets`. Use text output first because ggshield hides secrets by default.

```bash
ggshield --no-check-for-updates secret scan repo . \
  --all-secrets \
  --exit-zero
```

If detailed machine-readable parsing is needed, use JSON only through a sanitizer that drops secret-value fields before printing.

### Phase 2 - Current Working Tree Secret Scanners

Scan current files because ignored/untracked files are outside Git history.

```bash
gitleaks dir . \
  --max-archive-depth=2 \
  --max-decode-depth=2 \
  --redact=100 \
  --no-banner
```

```bash
trufflehog filesystem "$PWD" \
  --results=verified,unknown,unverified \
  --archive-max-depth=2 \
  --json \
  --no-update \
  | jq -r '[
      .DetectorName,
      (.Verified | tostring),
      (.SourceMetadata | tostring | gsub("[A-Za-z0-9_./:+-]{24,}"; "<redacted>")),
      (.Redacted // "<redacted>")
    ] | @tsv'
```

If current-tree scans flag ignored `bin/`, `obj/`, `artifacts/`, package outputs, logs, screenshots, archives, or shell state, classify whether they are untracked local-only artifacts or committed history risks.

If a filesystem scanner starts traversing VCS metadata such as `.git/` rather than the working tree, stop and rerun with that scanner's exclude mechanism or report the current-tree scan as partially blocked rather than dumping noisy or unsafe output.

### Phase 3 - Local Data And Private Path History Checks

These checks intentionally output paths/commits, not matching line content.

Historical risky filenames:

```bash
git log --all --full-history --find-renames --name-only --pretty=format: \
  | sort -u \
  | rg -n -i '(^|/)(\.env(\..*)?|appsettings.*\.json|launchSettings\.json|NuGet\.Config|.*\.(pfx|p12|pem|key|snk|sqlite|db|log|zip|7z|tar|tgz|gz|nupkg|snupkg|dll|exe|pdb|binlog|trx|png|jpg|jpeg|pdf)|bin|obj|artifacts|TestResults|screenshots?|logs?)($|/)'
```

Historical local/private content patterns, path-only output:

```bash
PRIVATE_PATTERN='(C:\\Users\\|C:/Users/|/home/[^[:space:]]+|/Users/[^[:space:]]+|/mnt/[a-z]/|AppData[\\/]|\.ssh[\\/]|\.aws[\\/]|\.azure[\\/]|Authorization:[[:space:]]*Bearer|Cookie:|password[[:space:]]*[=:]|token[[:space:]]*[=:]|api[_-]?key[[:space:]]*[=:]|secret[[:space:]]*[=:]|connectionstring|AccountKey=|SharedAccessSignature|BEGIN .*PRIVATE KEY)'

git rev-list --all | while read commit; do
  git grep -l -I -E "$PRIVATE_PATTERN" "$commit" -- . \
    | sed "s#^#$commit	#" || true
done | sort -u
```

Known-private term search, if the user provides terms:

```bash
# Terms must be supplied by the user in memory or a temporary, non-committed scratch file.
# Delete any temporary term file immediately after the check.
# Output only commit and path; do not print matching lines.
git rev-list --all | while read commit; do
  git grep -l -I -i -F -f /path/to/temporary-known-private-terms.txt "$commit" -- . \
    | sed "s#^#$commit	#" || true
done | sort -u
```

If the user does not provide extra terms, use the default pattern check and explicitly report that no custom user/machine/customer term list was supplied.

### Phase 4 - Submodule Scan

If `upstream/opencode` is initialized and intended to be part of the public tryable story, scan it from inside the submodule checkout with the same no-raw-output rules.

```bash
git -C upstream/opencode rev-parse --show-toplevel
git -C upstream/opencode status --short
git -C upstream/opencode for-each-ref --format='%(objectname) %(refname)'

gitleaks git upstream/opencode \
  --log-opts="--all --full-history" \
  --max-archive-depth=2 \
  --max-decode-depth=2 \
  --redact=100 \
  --no-banner \
  --report-format=json \
  --report-path=-

trufflehog git "file://$PWD/upstream/opencode" \
  --results=verified,unknown,unverified \
  --archive-max-depth=2 \
  --json \
  --no-update \
  | jq -r '[
      .DetectorName,
      (.Verified | tostring),
      (.SourceMetadata.Data.Git.commit // ""),
      (.SourceMetadata.Data.Git.file // ""),
      (.SourceMetadata.Data.Git.line // ""),
      (.Redacted // "<redacted>")
    ] | @tsv'

ggshield --no-check-for-updates secret scan repo upstream/opencode \
  --all-secrets \
  --exit-zero
```

If the submodule is not initialized, do not initialize it during a read-only scan unless the user explicitly authorizes that mutation. Report the submodule scan as blocked/not run and remind the user that parent-repo cleanliness does not prove submodule-history cleanliness.

Run the submodule ggshield lane only through the scanner-cache isolation rule above. The 2026-07-28 direct attempt both timed out and demonstrated that ggshield can write local cache/ignore state even when the intended outcome is read-only.

### Phase 5 - Optional Large/Binary History Check

If `git-sizer` is installed later, run:

```bash
git-sizer --verbose
```

If not installed, use path-history output from Phase 3 and current-tree status to identify obvious package/build/log/archive artifacts. Do not install `git-sizer` during the scan unless the user separately authorizes installation.

## Finding Classification

Classify each finding as one of:

- `confirmed-secret`: real credential/token/key/password or verified scanner hit
- `unknown-secret-risk`: scanner hit whose validity cannot be proven from redacted output
- `false-positive-or-test-fixture`: clearly synthetic or inert value
- `local-private-data`: username, machine path, internal path/domain, local workspace, private file name, or personal data
- `generated-artifact`: build output, package, archive, screenshot, log, dump, or copied runtime asset
- `submodule-risk`: issue lives in `upstream/opencode` or its history
- `tooling-limitation`: scanner could not be safely run or safely sanitized

## Reporting Format

Final scan report should be concise and sanitized:

```text
Scan status: passed | findings | blocked | partial
Checkout: <path>, branch/ref <name>, commit <sha>
Tools: gitleaks <version>, trufflehog <version>, ggshield <version>

Findings:
- <classification>: <tool/detector>, <commit/ref if available>, <path:line if available>, <sanitized explanation>

Not run / blocked:
- <tool or scope>: <reason>

Manual actions needed:
- <rotate/revoke / decide rewrite / approve local-path publication / initialize submodule / install optional tool>
```

Never include raw secret values in the final response.

## Remediation Gate

If findings appear, stop after sanitized classification. Do not perform remediation automatically.

Manual/user-owned actions may include:

- rotating/revoking credentials in provider dashboards
- deciding whether local paths/usernames are acceptable public documentation
- approving history rewrite with `git-filter-repo`
- confirming whether submodule findings belong to this repo's publication gate
- enabling GitHub secret scanning/push protection after the repository/publication target is ready

## Flat Done Ledger

- [x] Confirmed the user wants a plan only, not the scan itself.
- [x] Confirmed minimum scan tools are installed and GitGuardian quota/auth is usable.
- [x] Created this dated plan with no persistent raw-report requirement.
- [x] Recorded the sanitized 2026-07-28 parent-history, working-tree, submodule, GitHub-front-door, privacy, binary-history, and release-readiness advisory snapshot.
- [x] Reverified that the advisory scan left the parent and initialized submodule clean after removing scanner-owned transient state.
- [x] Recorded the user's explicit deferral until after the sidecar upgrade and refactoring.
- [x] Reactivated publication planning after the selected sidecar upgrade reached QA-complete current authority.
- [x] Recorded the user's final-`main`, all-changes-first, one-rewrite, and mandatory large-file-removal decisions.
- [x] Completed a fresh read-only privacy, parent-ref, historical-large-object, and custom-fork boundary investigation from currently available refs.
- [x] Recorded that email addresses are inventory/approval items rather than default rewrite targets, and that future personal-email migration is outside repository scope.
- [x] Inventoried the exact two parent commit-metadata addresses, proved that neither appears as personal tracked-content data, and established that both already occur in currently advertised history of the public upstream fork.
- [x] Recorded the operator's final email disposition: typo `siroyd@gmail.com` and approved public `sirnoyd@gmail.com` both remain unchanged.
- [x] Added the required end-of-implementation/public-closeout reminder to enable and verify GitHub Private Vulnerability Reporting and align `SECURITY.md` with that real private route.
- [x] Recorded the `build` investigation → `implementation` rewrite candidate → `qa` old/new reconciliation → separately authorized closeout workflow.
- [x] Refreshed parent/fork/official refs and scanner/tool readiness; no required external scanner installation remains.
- [x] Re-ran sanitized parent history/tree scans across current visible parent refs; no confirmed parent secret was found.
- [x] Completed exact risky-filename/large-object discovery and confirmed the ZIP is the sole mandatory-removal binary path.
- [x] Built the 100-commit available custom-fork ownership set and completed Gitleaks, TruffleHog, and per-commit GitGuardian custom-delta scans.
- [x] Scanned selected plus five divergent custom-fork trees and separated inherited official-upstream findings from custom-authored evidence.
- [x] Audited available GitHub branches/releases/issues/PRs/Actions/artifacts/deployments/environments/Pages/security-API posture and recorded inaccessible/manual surfaces.
- [x] Completed independent five-branch intent review; the operator adopted `obsolete-delete-ref-after-proof` for all five, conditional on fresh branch-by-branch no-publication-work-loss proof before deletion.
- [x] Merged fetched `origin/dev 35632fb4...` into this task branch through exact two-parent merge `433c7c16...`, aligned the selected submodule, and proved the resulting branch contains both source tips.
- [x] Scanned the two now-available Q20 custom commits and selected Q20 tree; recorded zero custom-commit GitGuardian incidents and separated five byte-identical official-upstream tree findings from custom-authored evidence.
- [x] Refreshed parent history/tree scanners, risky filename/large object inventory, email counts, branch/worktree state, and GitHub publication surfaces against integrated task `HEAD`.
- [x] Completed comprehensive independent publication/security review at `986af55d...`; admitted and directly repaired exact-evidence anchoring plus the missing pre-freeze private-integration owner/phase.
- [x] Completed targeted independent re-review at `f16866b7...`; both admitted documentation mechanisms are closed for local handoff with no new finding or decision.
- [x] Completed comprehensive independent review of the private-term, targeted-sanitization, branch-cleanup, gitlink, inherited-upstream, and non-force rewrite explanations at `e55d9afe...`; directly repaired its two bounded wording findings.
- [x] Completed targeted independent re-review at `09dff2ab...`; both decision-recording findings are closed for local handoff with no new finding or decision.
- [x] Recorded the operator's targeted path/session sanitization, contained/obsolete branch cleanup, and inherited official-upstream risk dispositions.
- [x] Explicitly declined an invented custom known-private term list; default scanner/category checks remain accepted and a later concrete term reopens only that lane.
- [x] Accepted the two unavailable historical gitlinks as an explicit unsupported-history limitation; retain their pointers unchanged without recovery or substitution.
- [x] Recorded operator ownership of the final force-push to parent `main`, parent-ref deletion, visibility change, and post-closeout review; agents stop at exact rewritten-candidate handoff.
- [x] Classified all five divergent fork refs in plain language; none contains current publication-intended work requiring merge.
- [x] Reproved all five reviewed divergent fork refs at their exact classified tips, deleted only those remote refs under separate authorization, verified all five names absent, and verified selected Q20 plus the 12 contained cleanup candidates remain advertised.
- [x] Completed comprehensive independent private-integration handoff review at `92999d11...`; directly repaired stale closeout-authority and privacy-selector wording before push.
- [x] Completed targeted independent re-review at `152346f2...`; both private-integration findings are closed and the normal non-force private-`dev` route is accepted subject to execution-time gates.
- [x] Froze exact path/session selector instances from final source `adc2dbc2...` under the narrowed targeted-sanitization categories.
- [x] Under the supplied private-integration closeout authorization, normally pushed reviewed tip `30e8347e...` to private `origin/dev`, re-fetched, and proved exact equality/containment; this additive proof receipt is included in the final task tip before cleanup.
- [x] Returned to post-integration build investigation, refreshed/rescanned the integrated source, and froze one implementation input packet with no unresolved single-truth predicate.
- [x] Created and froze rewrite-source `adc2dbc2...` from integrated private `dev` under local rewrite-preparation authorization.
- [x] Ran the pre-rewrite discovery scan after consolidation and explicit execution authorization.
- [x] Performed and proved the one-branch history rewrite, then added only the authorized routed-documentation reconciliation.
- [x] Ran the final complete scan against the exact additive rewritten candidate.
- [x] Classified scanner/local-data findings with sanitized output only; no confirmed parent or custom-owned credential was found.
- [x] Completed remediation disposition: no credential rotation or repository source remediation is required by the classified local findings; operator-owned closeout remains separate.
- [ ] Operator-owned after QA: force-push the exact accepted rewritten candidate to parent `main`, delete obsolete parent refs, change visibility, and request post-closeout review. Agents do not perform this item.

## Manual Blocker And Bypass Ledger

- The prior sidecar-upgrade planning deferral is lifted. Private-`dev` integration, post-integration freeze, local rewrite, additive documentation reconciliation, and canonical local QA are complete. Final force-push/ref deletion/visibility operations remain operator-owned.
- Reviewed pre-receipt tip `30e8347e...` and its additive proof receipt are contained by consolidated private `origin/dev 2c4f3d14...`. Current private `dev` remains unsanitized consolidation history.
- The selected custom fork had five divergent custom branches with unique obsolete/diagnostic commits. Fresh remote identities matched the reviewed tips and the five refs are deleted; no additional fork-ref deletion is authorized by that completed operation.
- Two historical gitlink objects remain unavailable in this task submodule and from the public fork. The operator accepts that limitation for unsupported historical recursive checkout; their pointers remain unchanged and they do not block first public release preparation.
- One-branch rewriting requires old parent refs to be removed before visibility changes. The operator explicitly owns the final force-push to `main` and deletion of old parent refs; agent workflow neither force-pushes nor claims that closeout complete.
- No persistent report files are intentionally planned. This is a safety choice, not an evidence-preservation route.
- The operator identified no concrete custom known-private terms and accepted proceeding without an invented list. The scan relies on default path/content categories and scanner detectors; a later remembered concrete term reopens only that search lane.
- Thirteen custom `avalonia/*` refs remain in the separate `Simoyd/opencode` fork after deletion of the five divergent obsolete refs. Keep `avalonia/opencode-1-18-20`; the other 12 remaining contained refs are still advertised cleanup candidates and require separate authorization before deletion.
- The five selected-tree official-v1.18.20 findings are accepted inherited already-public risk and do not require OpenCodeAvalonia remediation; this does not relabel them as absent or unverified.
- Custom-fork scanning requires initialized/fetchable official and fork evidence, a frozen ownership baseline, and a bounded cache-isolated GitGuardian route with enough time/quota. Final attestation covers the 86 available historical gitlinks and explicitly carries the accepted two-object limitation rather than claiming complete unavailable-object coverage.
- No confirmed finding requires secret rotation/revocation. GitHub security settings and rewritten-ref remote closeout remain manual follow-up; the authorized local rewrite and QA are complete.
- GitHub Private Vulnerability Reporting remains an operator-owned external setting. Its absence does not block repository investigation/rewrite/QA, but it blocks the final security-reporting readiness claim and must be surfaced at implementation handoff and public closeout.
