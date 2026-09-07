# Child Task compaction result fix — 2026-09-07

## Assignment and candidate

SOURCE-FIRST implementation record of the supplied fixed scope, not a redesign or QA acceptance.
Sole sequential source owner; no incident IDs/content/live DB access, delegation, live profile changes, publication, closeout, or cleanup.

- Parent baseline: `918ca1afa82d3207590fc8b7df322b3ecd269159` on protected `dev_local`.
- Upstream baseline: `8b5013a9c1f36f1f3a2d28f2e22a59f0c4a17471`; version stays `1.18.29-avalonia.dev`.
- Assigned worktree: `$HOME/source/repos/worktrees/OpenCodeAvalonia-compaction-task-result`.
- Parent branch: `ai/compaction-task-result`; upstream branch: `compaction-task-result`.
- Upstream provisional source commit: `c95a7376400e5c7fd077758758ad2d62ba3d11b5`, tree `f481d4d9e354950a049f77189eb8130242dcf362`; direct parent is the upstream baseline. Clean tracked/untracked status; ignored syntax output retained.
- Parent provisional candidate: `9d22965e9a2c7780326c7d4506e0bac4abd7634f`, tree `81af09c2049337b3435e7b2663a56e8774fb4e9a`; `HEAD:upstream/opencode` and both operational pins select the upstream commit above. The additive source-receipt commit containing this ledger changes no production source.
- State: **SOURCE READY** — whole first-pass production foundation and local parent connection exist; not QA acceptance. Final handoff identity is the task branch tip containing this receipt.

## Admitted scope and decisions

- D1 used: patch the current 1.18.29 fork; no downgrade or historical replay.
- D2 used: hand the exact compaction-owned persisted assistant to its same run; retain continuation, provenance, lifecycle ownership, and public HTTP/SDK/plugin shapes. Later ordinary output can replace it. Failed/unusable summaries use existing error channels without discarding admitted later external work. Preserve `childTurnMessageId` as the admitted user prompt identity.
- D3 used: create local upstream and aligned parent provisional commits for exact-gitlink QA; publication is not required. Deterministic regressions and live rebuilt artifact proof remain mandatory QA, not source-stage claims.
- D4 used (coordinator-adopted): for compaction-summary Task results only, retain every nonblank text part verbatim and join with two newlines. This closes trailing-empty/multipart loss in the shared foreground/background producer without changing ordinary Task extraction. QA must prove exact multipart delivery; no new wire contract or size limit is introduced.
- D5 used (coordinator-adopted): an otherwise error-free unusable compaction becomes an existing Unknown message/event error, while provider/overflow/abort errors are preserved. The visible outcome is failure rather than a successful empty summary; existing compaction usability owns the condition. QA must prove whitespace, failure, and cancellation behavior.
- D6 used (coordinator-adopted): the same run's failed summary and its exact parent marker stop the exhausted pre-marker model target; later admitted external targets remain eligible. Retained history otherwise reselects the exhausted target. This local guard adds no retry, runner, durable state, or numeric threshold; QA must prove both no-repeat and later-work behavior. Its implementation remains revisable if executable evidence supports a simpler repair within the existing owner.
- No new thresholds, retries, polling, provider calls, runner, durable state, or general result protocol. Examine Task summary multipart extraction only; ordinary tool-only output remains supported.

## Required path and terminal subtraction

Task admission → child prompt/single runner → ordinary assistant/tool turn → automatic compaction marker → exact persisted summary → runLoop result → shared Task extraction → foreground/background delivery.
Removed the disposition-only internal compaction handoff, its mapping wrapper, and the unpersisted processor-message/empty-parts fallback; replaced directly, without aliases or a parallel path. No subsystem replacement, candidate-baseline merge, or other subtraction required.

## Flat done ledger

- [x] Read authority, verify clean current baselines and permanent filesystem authority, allocate guarded exclusive worktree offline.
- [x] Persist admitted scope/proof/decisions before product mutation.
- [x] Trace current production references, result/error/lifecycle siblings and identity consumers.
- [x] Replace compaction result handoff and summary-only Task extraction; inspect complete foundation.
- [x] Run permitted source diagnostics and inspect commit hooks/diffs.
- [x] Commit upstream; align parent gitlink and Runtime/SidecarEnsure source pins without version change.
- [x] Commit provisional parent candidate and record source receipt with required QA Starting Issues.
- [x] Coordinator IMPLEMENTATION-REVIEW: inspect complete source delta and parent connection; adopt bounded implementation choices and hand off as READY_FOR_QA.
- [ ] QA-owned deterministic tests, identity fixtures/docs, rebuilt artifact/live proof, canonical suites and acceptance.

## Source diagnostics / proof limits

Allocation: passed via `bash scripts/agent-start-task-worktree.sh compaction-task-result $HOME/source/repos/worktrees` from protected root after read-only prerequisites.
From upstream `packages/opencode`: `bun typecheck` blocked (exit 127: Bun absent from shell PATH); `$HOME/.bun/bin/bun typecheck` blocked (exit 127: `tsgo` absent; assigned checkout has no `node_modules`). Existing native Bun was used directly; no tooling/dependencies installed or profiles changed.
From upstream root: `$HOME/.bun/bin/bun build --no-bundle --target=bun --outdir=dist/source-diagnostic packages/opencode/src/session/compaction.ts packages/opencode/src/session/prompt.ts packages/opencode/src/tool/task.ts` passed. This is syntax/transpilation only, not resolved-import/type or sidecar artifact proof; ignored output stays under upstream `dist/source-diagnostic`.
Upstream and parent `git diff --check` plus staged `git diff --cached --check`: passed, with complete source/staged diff review and no unresolved conflicts. Both repositories have no configured `core.hooksPath`; Git hook directories contain sample hooks only. No hook bypass or hook-authored test/doc changes.
Parent `git rev-parse HEAD:upstream/opencode`: passed, exact upstream candidate above. Parent .NET compilation: not run (only source identity literals changed; full build belongs to QA).
Tests, artifact build, provider/app/UI launch: not run (QA-owned or excluded). Public Protocol/HTTP/SDK generation: not applicable (unchanged).
The inherited 1.18.29 upgrade ledger proves its baseline only, not this changed candidate.

## Source mechanism evidence and narrow implementation choices

- `SessionCompaction.process` now returns `{ disposition, message }`; its sole production execution caller is `session/prompt.ts`. Existing exact-ID persisted-summary read is reused, and the processor-message/empty-parts fallback is removed. Missing persisted assistant fails instead of manufacturing a result.
- Existing provider/overflow/abort errors are retained on the exact assistant. Only an otherwise error-free unusable compaction gets the existing Unknown error via `MessageV2.fromError`, persisted terminal finish and completion, and `Session.Event.Error`. No ordinary tool-only-output prohibition.
- `runLoop` adopts that message before continuing. Source trace found that failed compaction retains the exhausted prefix in `selectCompacted`, so an unconditional next iteration could select the same high-usage ordinary assistant and compact again. The existing run-owned failed summary and exact parent-marker physical order now stop only that exhausted target; later external targets and pending Task branches still drain. No new state/lifecycle owner, retry, or global newest-message lookup.
- Task summary extraction retains every nonblank text part in persisted order, preserves each retained part's text bytes, and separates parts with two newlines. Empty/whitespace-only parts contribute nothing. Ordinary result extraction is unchanged. This feeds the existing foreground output and BackgroundJob terminal-delivery paths; errors use their existing failure paths.
- Runner `finishCurrent`/Deferred completion, successor handoff, interruption callbacks, lifecycle prepared admission, plugin/replay production, model projection, and Task origin metadata remain unchanged. Core V2 compaction is a different mechanism and is not a caller of this legacy selected Task path.

## Required QA Starting Issues

1. First falsifier: one deterministic local fake-provider child run produces a high-usage tool-only ordinary assistant, then auto-compacts to a known nonempty summary with `experimental.compaction.autocontinue` false and no subsequent provider turn. Assert exact returned summary ID/text and foreground/background Task delivery. Preseeding a summary before runLoop does not exercise the cached-return bug.
2. Repeat with stale nonempty predecessor; multipart/trailing-empty summary; enabled continuation/replay; later admitted external work; concurrent/successor isolation; failed/whitespace-only compaction and cancellation. Explicitly assert failure does not recompact the exhausted high-usage prefix and that later external work still runs. Preserve error identity and single-runner lifecycle.
3. Reconcile internal service expectations and current selected-source identity fixtures/docs. Reprove reached upstream prompt/compaction/task/runner/lifecycle/processor suites and package typechecks.
4. After parent candidate commit, force-build current-RID exact-gitlink artifact through documented SidecarEnsure; prove changed behavior through that selected artifact. Run `Risk=RuntimeSidecar`, reached lifecycle/build groups, `bash scripts/run-fast-tests.sh`, and `bash scripts/run-slow-tests-with-sidecar.sh`.
5. Windows validation: not run (operator-owned). Real-LLM quality judging: not applicable; no LLM-judged workflow tests. No live user profiles/DB or incident evidence needed.

Current reconciliation inventory: upstream `test/session/compaction.test.ts` disposition-only assertions must use the new internal result; `test/session/prompt.test.ts` existing G3 producer coverage is supplemental, not the in-one-run regression. Parent identity consumers are primarily dynamic `ExpectedForkSourceCommit` fixtures in Runtime smoke/resolver/launch/security/shared-lease and SidecarEnsure Windows-workspace/managed-WSL tests; reprove these against the new committed gitlink. No test files were edited in source phase. QA must reconcile current-source prose in `README.md`, `docs/reference/{compatibility-versioning,release-readiness,alpha-status-and-known-limitations,control-contract}.md`, `docs/architecture/upstream-opencode-investigation.md`, and the current identity notes in `docs/decisions/{2026-04-27-custom-sidecar-only-runtime-policy,2026-04-28-first-rc-current-rid-sidecar-scope,2026-05-03-repo-sidecar-version-lock-policy,2026-05-03-shared-app-process-sidecar-topology,2026-07-16-exact-dev-sidecar-immutable-launch}.md`. Preserve historical proof in the upgrade ledger.

## Manual Blocker And Bypass Ledger

- Human decisions: none.
- Current source/candidate blockers: none. Typecheck proof is blocked by absent local dependencies; QA owns dependency preparation and full type proof. This is not a runtime acceptance claim.
- Bypasses: none.
- Publication/closeout/cleanup: not requested; retain local-only upstream and parent candidate for QA.

## Coordinator IMPLEMENTATION-REVIEW and handoff

- Review basis: upstream `c95a7376400e5c7fd077758758ad2d62ba3d11b5` against `8b5013a9c1f36f1f3a2d28f2e22a59f0c4a17471`, and parent `ff6bba6f8ae2dc6f517be733c8ebf593bd8a5b97` against `918ca1afa82d3207590fc8b7df322b3ecd269159`. The subsequent coordinator receipt changes this execution ledger only.
- Direct coarse source review found the required foundation present: exact persisted compaction message return, same-run adoption, shared foreground/background summary extraction, existing failure propagation, and committed parent gitlink plus both operational source pins. No major missing capability or central connection was found. No public wire/plugin shape, continuation setting, Task prompt provenance, dependency version, or unrelated source changed.
- Source owner's three implementation candidates are adopted as D4–D6 above, with their executable uncertainties retained as required QA Starting Issues rather than runtime claims. Decisions needing human resolution: none.
- Independent coordinator Git checks: source/parent baseline ancestry, exact committed gitlink, complete changed-path inventory, clean status/no unresolved index, and upstream diff whitespace all passed. These are source/identity checks only; syntax transpilation is the source owner's reported passed diagnostic and full typechecking remains blocked by absent dependencies.
- **READY_FOR_QA.** The next primary action is to switch to `@qa` in this retained task worktree, inherit the exact provisional history, run the single-run regression promptly, finish tests/docs and artifact/canonical proof, and add only necessary correction/handoff commits. No executable QA was run or accepted by implementation. No publication, local closeout, cleanup, or live-profile mutation is authorized by this handoff.
