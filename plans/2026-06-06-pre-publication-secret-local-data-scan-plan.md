# Pre-Publication Secret And Local-Data Scan Plan

## Decisions for Review

- Current decision required: none. On 2026-07-28 the user explicitly deferred publication-secret work until after the planned sidecar upgrade and subsequent refactoring.
- Before future publication, the operator must still choose the public default-branch shape, whether repository-local identity/path/execution-plan history is acceptable, whether to retain the historical executable archive, and whether the already-public upstream fork receives a complete independent scan or an explicit inherited-risk acceptance.

## Blockers

- Scan execution is intentionally deferred. Do not resume from this plan until the user reauthorizes it after the sidecar upgrade and refactoring and names the intended publication candidate.
- A final publication attestation does not exist. The 2026-07-28 advisory snapshot was useful but was not run against a frozen final candidate, used no custom known-private term list, and did not complete the GitGuardian submodule-history lane.
- A visibility change is unsafe as a blind operation while GitHub still defaults to the obsolete `main` branch rather than the current `dev` authority.

## Intent

Prepare a future, operator-authorized scan before making the repository public or treating it as a public tech-demo source snapshot.

The goal is not to create a compliance evidence package. The goal is to use multiple automated scanners plus conservative local-data history checks to surface any obvious secret, credential, private-path, personal-data, generated-artifact, or binary-history risk that existing human review missed.

The final scan has not been run. This plan records how to run it after the remaining work is merged into the intended publication branch. A read-only advisory snapshot was completed on 2026-07-28 and is recorded below; it narrows current risk but does not replace the final candidate scan.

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

## Current Tool Readiness Snapshot

Read-only readiness checks before this plan found the minimum tool stack available in WSL; the same minimum versions/routes were reconfirmed on 2026-07-28:

- `gitleaks` 8.30.1
- `trufflehog` 3.95.5
- `ggshield` 1.51.0
- `git-filter-repo` available
- `gh` 2.92.0 authenticated as `Simoyd`
- GitGuardian quota check succeeded with available quota

Optional tools were still missing at readiness-check time and are not blockers for the minimum scan: `detect-secrets`, `pre-commit`, `git-sizer`, `git-secrets`, `bfg`, `git-lfs`, `docker`, and `java`.

## Safety Rules For The Future Scan

1. Run only after the user explicitly reauthorizes the scan following the planned sidecar upgrade/refactoring and names or confirms the intended publication checkout.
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

### Phase 0 - Preflight

Run from the selected publication checkout.

Activation gate: confirm that the sidecar-upgrade/refactoring deferral is over, the user has reauthorized this work, the publication candidate is frozen, and the intended GitHub default branch is named. If any condition is absent, stop without scanning.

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
- [ ] Run the scan after final pre-publication merges and explicit user authorization.
- [ ] Classify scanner/local-data findings with sanitized output only.
- [ ] Decide and perform any manual remediation after findings, if any.

## Manual Blocker And Bypass Ledger

- Scan execution is blocked by user instruction until the sidecar upgrade and refactoring are complete, more work is merged as intended, and the user explicitly reauthorizes the final scan.
- No persistent report files are intentionally planned. This is a safety choice, not an evidence-preservation route.
- Custom known-private terms are optional and user-owned; if not supplied, the scan will rely on default path/content patterns and scanner detectors.
- Submodule scanning requires an initialized/fetchable `upstream/opencode` checkout or separate user authorization to initialize/scan it; the GitGuardian lane also needs a bounded cache-isolated route and enough time/quota to complete.
- Real secret rotation/revocation, GitHub security settings, and any history rewrite are manual follow-up decisions and are not part of the automated scan itself.
