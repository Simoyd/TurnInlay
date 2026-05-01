# Current State

Last updated: 2026-05-01

This note is the shortest durable answer to "what is true right now?" Use it as a live dashboard, not as a changelog. Historical implementation detail belongs in dated plans under `plans/`.

## Authority Stack

When docs disagree, use this order:

1. `AGENTS.md` for workflow, write boundaries, branch/worktree rules, completion integrity, and agent operating policy.
2. `docs/decisions/` for locked product, runtime, sidecar, and process decisions.
3. `docs/architecture/product-boundary.md` for the normative product-vs-sample and host-vs-control split.
4. This file for current implementation truth and current gaps.
5. `docs/reference/control-contract.md` for host-facing control/runtime contract details.
6. `plans/README.md` for current plan routing and historical-plan warnings.
7. Dated plans as execution evidence only, unless a current authority explicitly routes to one.

## Product Truth

- The supported product boundary is a control-first ADE framework foundation anchored by the reusable Avalonia `OpenCodeControl`.
- Product code lives under `src/`: normalized contracts in `OpenCodeAvalonia.Core`, the reusable Avalonia control in `OpenCodeAvalonia.Controls`, and the OpenCode-backed adapter/runtime in `OpenCodeAvalonia.Runtime`.
- The repo does not ship one finished canonical ADE shell, editor, browser, file viewer, or workflow doctrine.
- Host apps own shell composition, workspace identity, storage policy, auth/secrets, approval policy, surrounding tools, and cross-session navigation.
- The sample path is secondary. `samples/OpenCodeAvalonia.SampleHost` is a debug/proof host for one control, not a canonical ADE shell or current starter-polish target; `samples/OpenCodeAvalonia.SampleOrchestration` remains deferred unless repeated sample glue justifies a tiny replaceable helper.
- OpenCode upstream code is treated as a black-box runtime behind normalized contracts. Fork seams should be additive, generic, and merge-friendly.

See `docs/architecture/product-boundary.md` for the normative product/sample split.

## Runtime And Sidecar Truth

- The built-in runtime path is custom-sidecar-only. Official `anomalyco/opencode` binaries, old official caches, and ambient `PATH` executables are unsupported fallbacks.
- Accepted built-in sidecars must report a custom `1.14.24-avalonia.*` version and pass provenance checks when an app-local dev stamp is present.
- First RC is single/current-RID only: it supports a validated custom `1.14.24-avalonia.*` sidecar supplied through the app-local or override path for the host's current RID, preserves RID-aware resolver/provenance seams for future multi-RID packaging, and does not publish, download, bundle, validate, or claim a complete multi-RID sidecar matrix.
- `dotnet run --project samples/OpenCodeAvalonia.SampleHost` is the one-step development smoke loop. In Debug builds it can initialize/verify `upstream/opencode`, build or refresh the current-RID dev sidecar, cache it under ignored `artifacts/opencode-sidecars/dev/`, copy it into `runtimes/<rid>/native`, and write provenance stamps.
- Upstream source changes that product runtime code depends on still require runnable custom-sidecar proof or fail-closed capability gating. A submodule gitlink alone is not runtime availability proof.
- The parent repo currently records `upstream/opencode` on the additive `/turns` route lineage, including the generic `GET /session/{sessionID}/turns` route and the overflow replay classification correction needed for deterministic compaction-collapse facts.
- Nontrivial write or durable handoff work units must record missing manual decisions/resources and any bypass/fallback behavior in the active plan's `Manual Blocker And Bypass Ledger`; clean completion requires that ledger to be clear or explicitly resolved. Read-only investigations report recommended ledger rows in their response instead of creating plans. User manual QA is valid validation evidence only after an explicit manual QA acceptance checkpoint records the claim, covered scope, uncovered scope, and direct user acceptance.
- Routine agent workflow operations are now script-backed: task worktree creation, local task commits, `upstream/opencode` publication/reachability checks, full merge-to-`origin/dev` closeout, and strict fast-path prepared-branch closeout should use the `scripts/agent-*.ps1` entrypoints and `docs/playbooks/agent-workflow-scripts.md` unless a script blocker is being fixed or reported. Fast-path closeout can run from the protected root with `-TaskWorktree <task-worktree>` so cleanup is not deleting the executing task-copy script or the process current directory; recovery handles the Windows partial-cleanup case where only a residual non-Git task directory remains after reachability proof.
- Read-only investigations and reviews do not require task-worktree, plan-file, docs-update, commit, or mutation mechanics; they must stay non-mutating and report stale docs or recommended edits unless the user explicitly asks for implementation.
- Foundational workflow-policy changes require `2` to `3` read-only `gpt-5.5`/`xhigh` investigate lanes before implementation unless the user explicitly scopes a smaller emergency fix.
- User shorthand such as `xhigh agent` or `xhigh review lane` means a read-only `investigate` subagent by default, with the requested `gpt-5.5`/`xhigh` intent included in the prompt when the tool does not expose explicit model/reasoning selectors.
- DayTrading, BurnWindow, and PnL-Drive are historical source inspirations already incorporated into current docs; they do not override OpenCodeAvalonia's current authority stack.

Primary decisions: `docs/decisions/2026-04-27-custom-sidecar-only-runtime-policy.md`, `docs/decisions/2026-04-27-one-step-dev-sidecar-workflow.md`, `docs/decisions/2026-04-27-upstream-runtime-artifact-intake-gate.md`, `docs/decisions/2026-04-28-first-rc-current-rid-sidecar-scope.md`, `docs/decisions/2026-04-28-manual-blocker-and-bypass-ledger.md`, `docs/decisions/2026-04-28-manual-qa-acceptance-checkpoints.md`, `docs/decisions/2026-04-28-agent-workflow-scripts.md`, `docs/decisions/2026-04-30-agent-baseline-policy-tweaks.md`, and `docs/decisions/2026-05-01-philosophy-and-agent-workflow-hardening.md`.

## Implemented Capabilities

- `OpenCodeAvalonia.sln` includes product, sample, and test projects for the first-wave control/runtime foundation.
- `OpenCodeControl` is an embeddable `UserControl` with black-box startup/reset/shutdown lifecycle, transcript, composer, status, cancellation, approvals, questions, diagnostics, markdown, dense reasoning disclosure with copy, compaction markers, read-only compaction recall, completed-turn agent/model footers, message actions, copy/open affordances, and external-open requests.
- The built-in runtime uses HTTP plus SSE, lazy upstream session creation, existing-session attach, autosave restore, bounded snapshot import/export, active-run polling fallback, model/variant/agent/command/file capability metadata, and custom sidecar resolution.
- The composer supports structured prompt submissions, file/image attachments, `@` file/subagent mentions, runtime `/` commands, control-local slash built-ins including `/new`, and one-shot runtime-owned `!` shell commands without becoming an embedded terminal.
- Runtime-backed session actions such as compact, summarize, undo/redo, fork, share, and unshare are capability-gated and execute through normalized runtime-action contracts rather than upstream app-shell code.
- Transcript projection uses one normalized message as one compact plain-rail group inside a non-selecting `ScrollViewer`/`ItemsRepeater` host, keeps user rails on the right content edge while assistant and `Working` rails use the left tier stack, labels settled empty assistant protocol envelopes as `Response opened. No visible Content.` while suppressing that notice for the live assistant tail until the run settles or a later message arrives, shows compact muted agent/model footers below the rail group for completed terminal assistant outputs, and includes dense tool rows, bounded render caches, stable scroll anchoring, bottom-follow behavior, and route-backed work-span/compaction projection only when authoritative facts are available.
- Visible generated context uses `AppendVisibleContextAsync` and the OpenCode message route with `noReply = true`; it appends real visible history, leaves the composer alone, does not submit a prompt, and does not fabricate diagnostics or compaction facts.
- Provider-only `StageContextAsync` remains an advanced custom-artifact seam, not the normal sample/debug context path.
- The sample host demonstrates one embedded control, host-owned workspace/storage/configuration, delegated external opens, optional approval/question bridge routing, host-owned child-session navigation proof, and current-RID dev-sidecar smoke startup.
- The sample host now has an opt-in debug-only local HTTP diagnostics surface for live transcript/runtime/control inspection. It is disabled by default, loopback-only, bearer-token gated, read-only, redacted by default, and documented in `docs/playbooks/sample-host-live-diagnostics.md`; it is not a stable product API or host tool-control seam.

Contract detail lives in `docs/reference/control-contract.md`.

## Current Gaps

Compaction projection details below are current behavior summaries for route-backed `/turns`; the full host-facing contract lives in `docs/reference/control-contract.md`, and dated plans remain execution evidence rather than separate product authority.

- Remaining route-first seams are incomplete: session-scoped event replay, compose resolution, command/action resolution, capability/session snapshot envelopes, and tool display descriptors.
- Overflow compaction raw rendering is fixed for route-backed `/turns` facts: replay prompts marked with compaction metadata stay inside compaction facts, raw `Compacted - context overflow` groups stay hidden, and deterministic compactions project an expandable `Compacted - <summary preview>` archive row followed by the real assistant summary row. Multiple separate valid route-backed compaction-bearing work boundaries can project separate top-level archive rows, and opening one archive row still closes any other expanded archive row without removing either row. If a real `compaction_replay` prompt appears before the first post-summary assistant output, the control projects that replay prompt content after the archive/summary region and suppresses the raw replay row; runtime replay text is preferred over archived/source original text. If no replay prompt exists and a complete boundary needs a readable prompt anchor, the control projects a display-only fallback from the archived/source prompt and adds projection diagnostics stating it is not a real runtime message. Expanding the archive row reveals the original compacted transcript content with normal nested message/tool detail rendering. The runtime overlays live summary-message text onto existing compaction-collapse facts while route refresh catches up, and the summary assistant row stays visible for complete and incomplete compactions so streamed text and phase-safe inline activity wording stay attached to the runtime summary message. Summary-backed compaction facts supersede overlapping earlier `Working` projections so represented archived transcript history stays hidden while the summary is streaming. The control hides `compaction_continue` text as runtime machinery, suppresses duplicate same-text replay prompts inside sufficiently complete compacted turns even when a sidecar omits that replay id from the collapse facts, keeps the current turn's final assistant output visible, and hides prior-turn final outputs that are already represented inside compaction facts. The public `compacted_range` recall path remains read-only and does not append recalled messages to the transcript.
- Active assistant activity wording is phase-safe and latest-activity-scoped within the current turn: the built-in runtime/control uses observable facts to show `Starting response`, `Compacting context`, `Responding`, `Thinking`, `Using tools`, or fallback `Working`; compaction wording applies only while the latest relevant turn activity is the compaction marker/summary, so later same-turn assistant text, reasoning, tool activity, replay/continue waits, or ambiguous continuation replace it. Defensive control normalization prevents legacy final-response waiting status text from surfacing in toolbar or inline transcript activity.
- Expanded compaction archive detail filters raw prompt source/replay/fallback ids represented by carried or top-level semantic prompt projections. The filter is id-based, not same-text-based, so replay/fallback machinery does not duplicate while unrelated same-text user messages remain eligible to render.
- Live compaction projection now starts when the summary assistant envelope is open even before the first summary text delta arrives; blank live summaries keep the archive plus real-summary-row shape without synthesizing the original prompt until replay metadata or a complete boundary is known, `compaction_continue` alone does not create an early fake/original prompt, the real summary row uses the normal live assistant activity state instead of a bogus empty-response notice, and settled blank-summary failures are not permanently hidden behind a placeholder. Runtime live/provisional compaction refresh now merges unrepresented provisional compactions with still-consistent existing compaction boundaries during stale, first-only, or temporarily invalid `/turns` windows instead of replacing the boundary set with a singleton; invalid `/turns` still fails closed when there is no current live compaction candidate.
- 2026-05-01 compaction archive carry-forward correction: separate valid compactions still project separate top-level `Compacted - <summary preview>` archive rows. A compaction's real summary and replay/fallback prompt are carried into the following compaction archive when one exists, while the latest compaction keeps its real summary row and projected replay/fallback prompt at the top level before optional post-compaction `Working` and final output rows. Expanded archives do not show their own raw marker, summary, replay, `compaction_continue`, or raw prompt source ids that are represented by carried/latest semantic prompt projections; `compaction_continue` remains internal and is not rendered as primary UI content. This supersedes the same-day self-nesting wording that moved every compaction's summary/prompt into its own archive.
- Release-grade sidecar distribution, multi-RID publication, package-managed acquisition, CI/release evidence, non-Windows validation, speech features, and stable API minimization are future-plan scope, not current post-route engineering work.
- Provider-overflow proof is deferred as later user/manual live compaction proof and is not required for current route-backed compaction snapshot tests.
- Accessibility remains a repo value: obvious accessibility improvements should be included when adjacent to touched UI, but formal Windows accessibility validation and evidence are deferred until after first RC.
- Public API minimization and classification are intentionally deferred until after route-first seams, reduction, major features, and review; current advanced/pre-release surfaces remain documented but are not being stabilized in the current plan.
- `SampleHost` remains a one-control debug/proof sample. Starter polish and any separate sample orchestration helper are future work, not current product authority.
- MCP diagnostics are future adapter work only; the current implemented live diagnostics transport is HTTP/copy JSON over the sample-owned provider.
- Historical-plan supersession cleanup is ongoing; use `plans/README.md` before relying on old dated plans.

The current post-route gap ledger is `plans/2026-04-28-post-route-boundary-gap-check-plan.md`. The branch-specific virtualized compaction recall gap analysis is `plans/2026-04-28-virtualized-compaction-recall-gap-analysis-plan.md`.

## Validation State

- Standard validation remains `dotnet build OpenCodeAvalonia.sln` plus `dotnet test OpenCodeAvalonia.sln`, with the gated test-selection workflow in `docs/playbooks/test-selection.md` for fast and risk-targeted slow suites.
- The route-first `/turns` slice has recorded current-RID live custom-sidecar proof in `plans/2026-04-28-route-first-turn-boundary-seam-plan.md`.
- Product packaging/CI scaffolding exists, but GitHub CI is currently manual-only through `workflow_dispatch` and does not run on push or pull request events. Release evidence and formal accessibility evidence are not part of the current post-route plan. Current validation closure should focus on local Windows/current-RID engineering risk groups and sidecar provenance for the seams being changed.
- Docs-only cleanup should at minimum run whitespace/link/stale-wording checks. Product build/tests are not required for wording-only changes unless commands, validation policy, or contract claims change.

## Current Reading Order

1. `AGENTS.md`
2. `docs/README.md`
3. `docs/architecture/product-boundary.md`
4. `docs/reference/control-contract.md`
5. `docs/architecture/repo-map.md`
6. `docs/architecture/upstream-opencode-investigation.md`
7. `plans/README.md`
