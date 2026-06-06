# Pre-Publication Secret And Local-Data Scan Plan

## Intent

Prepare a future, operator-authorized scan before making the repository public or treating it as a public tech-demo source snapshot.

The goal is not to create a compliance evidence package. The goal is to use multiple automated scanners plus conservative local-data history checks to surface any obvious secret, credential, private-path, personal-data, generated-artifact, or binary-history risk that existing human review missed.

The scan has not been run. This plan records how to run it after the remaining work is merged into the intended publication branch.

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

## Current Tool Readiness Snapshot

Read-only readiness checks before this plan found the minimum tool stack available in WSL:

- `gitleaks` 8.30.1
- `trufflehog` 3.95.5
- `ggshield` 1.51.0
- `git-filter-repo` available
- `gh` 2.92.0 authenticated as `Simoyd`
- GitGuardian quota check succeeded with available quota

Optional tools were still missing at readiness-check time and are not blockers for the minimum scan: `detect-secrets`, `pre-commit`, `git-sizer`, `git-secrets`, `bfg`, `git-lfs`, `docker`, and `java`.

## Safety Rules For The Future Scan

1. Run only after the user explicitly authorizes the scan and names or confirms the intended publication checkout.
2. Do not fetch or mutate refs unless the user explicitly authorizes refreshing remote refs for the audit.
3. Keep scan output transient. Prefer stdout through redaction/sanitization pipelines over files.
4. If a scanner cannot be made to emit sanitized output, stop and ask the user to run that scanner locally or approve a temporary outside-repo report path.
5. Never use `--show-secrets`, scanner debug logging, shell tracing, or report formats that include raw values in the agent transcript.
6. Treat every scanner report as sensitive even when redacted.
7. If a real credential is detected, report only the category/location and tell the user to rotate/revoke it manually before any history-rewrite decision.
8. If local/private data is detected, report the path/commit category and ask whether it should be public, rewritten, or left as accepted local-path documentation.
9. Scanner nonzero exit codes caused by findings are expected scan results, not command-validation failures; nonzero scan/tool errors still count as blocked or partial execution.

## Execution Plan

### Phase 0 - Preflight

Run from the selected publication checkout.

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
- [ ] Run the scan after final pre-publication merges and explicit user authorization.
- [ ] Classify scanner/local-data findings with sanitized output only.
- [ ] Decide and perform any manual remediation after findings, if any.

## Manual Blocker And Bypass Ledger

- Scan execution is blocked by user instruction until more work is merged and the user explicitly authorizes the scan.
- No persistent report files are intentionally planned. This is a safety choice, not an evidence-preservation route.
- Custom known-private terms are optional and user-owned; if not supplied, the scan will rely on default path/content patterns and scanner detectors.
- Submodule scanning requires an initialized/fetchable `upstream/opencode` checkout or separate user authorization to initialize/scan it.
- Real secret rotation/revocation, GitHub security settings, and any history rewrite are manual follow-up decisions and are not part of the automated scan itself.
