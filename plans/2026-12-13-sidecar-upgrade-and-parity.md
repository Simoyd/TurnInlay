# OpenCode 2.2.5 → 2.5.1: upgrade & parity decisions

Draft (unversioned) · 2026-12-13 · Planning only. **One workflow choice now.**

Goal: get upstream's reliability, provider, MCP and background-work improvements without making Windows maintain a second OpenCode. Keep existing conversations and workflows. No optional features selected.

## Human Decisions

**1. Must a specialist ever block the parent agent? — Open, before changing delegation.**

- **A · Background work (recommended).** The parent can do unrelated work while a specialist runs. It must still wait for the result before relying on it. OpenCode does not enforce that ordering.
- **B · Require a hard wait.** For example, the parent must be unable to continue until a review returns. [Upstream removed this mode](https://github.com/anomalyco/opencode/blob/v2.5.1/packages/core/src/tool/plugin/subagent.ts#L29-L56). Choose B only for a concrete workflow; it needs a separate native design, not a Windows workaround.

**Settings, not design blockers.** These recommendations are reversible, not recorded answers. Respect explicit operator settings; no profile edits here.

| Choice | Recommendation | Trade-off |
| --- | --- | --- |
| 2 · Scheduled work — before activation | Keep unattended work opt-in via native configuration. | Upstream enables automations by default. Configured tasks can run while the private server is open, even without a management screen. |
| 3 · Long chats — can wait | Use upstream background summaries where compatible with existing compaction choices. | Less waiting, but unused summaries can cost tokens. Turn off to favor cost. |

## Decisions for Review

- **D1 · planned — Thin client, one engine.** Upgrade the pinned custom sidecar, not a stock binary swap. OpenCode owns execution, permissions, scheduling and history. Runtime translates only what current callers use; Controls presents one conversation; SampleHost owns panes and navigation. Remove superseded custom logic where upstream proves equivalent. No parallel scheduler, compatibility bridge, speculative API or client copy of history.
- **D2 · planned — Fix the shared cause, defer the feature.** For old and new parity alike, ask: would deferring this lose information or force us to replace the same working mechanism later? If yes, fix that specific loss once now. If adding a consumer later is enough, defer it. If the answer needs a new system, record the concrete example before expanding scope.

### Core upgrade — what must still work

| Protect now | Why this avoids rework |
| --- | --- |
| Correct job, child and result identity across follow-ups, moves and restarts. Route approvals to the right invocation; signal completion only after actual final work. | The [new job API](https://github.com/anomalyco/opencode/blob/v2.5.1/packages/schema/src/job.ts) lacks our [invocation receipts](../docs/reference/control-contract.md#L131). Cover admitted video, Code Mode, renamed image and timed-out shell work without mislabeling it. Individual cancellation can follow later. |
| Canonical message order and identity across compaction, retry, queue/steer and reattach. Keep staged input, explicit pauses, summary-only behavior and accurate retry limits. | Search, export and usage views can read native facts later. Do not rebuild history from visible rows or treat a snapshot as a backup. |
| Preserve prompt, attachment and answer identity when translating changed data. Distinguish a loading model list from a genuinely empty one. | Two answers with the same label must not become the same choice. A partial [startup snapshot](../samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleModelCatalog.cs#L195) must not strand a configured workspace. |
| Preserve verified launch, private profile and helper access, exclusive restart recovery, process isolation and existing V2 data. | Check the changed shell daemon and scheduler paths. No second database owner, wider access, silent resets or automatic reconnect workaround. |

## Expansion Options — parked, not upgrade requirements

The [earlier parity list](2026-11-04-tui-samplehost-parity-plan.md#selectable-feature-groups) owns G1–G8 detail. This is a cross-reference, not an exhaustive audit. Pick or decline **individual** items only when useful. Recheck the current native capability first.

| Existing group | Options, including additions since 2.2.5 |
| --- | --- |
| G1 · Questions | Complete native Forms, location-wide MCP requests, formatted questions and multiline answers. |
| G2 · Navigation | Browse by title or ID, reopen, rename, move or archive. Separately: find text or jump to earlier prompts across retained history. |
| G3 · Input | Manage pending prompts, stash drafts, take back an early send, reference attachments inline. |
| G4 · Work | Cancel one job, goal controls, side questions. New: inspect or manage automations. |
| G5 · Insights | Export, cost and limits. New: context breakdown by files, tools, instructions and chat, without exposing raw prompts by default. |
| G6 · Host | External diff/editor handoff, notifications, non-secret setup status. |
| G7 · Recovery | Automatic recovery from lost connections needs a separate ownership decision; it is not the existing restart path. |
| G8 · Presentation | Attachment previews, contrast, math rendering. |

Already present: Working groups, child monitors, completion attention, project approvals, model/agent updates and fork support. Preserve rather than duplicate. [Outside scope](../docs/architecture/product-boundary.md#non-goals): embedded browser/editor/terminal, provider administration and a Desktop clone.

## Evidence and done ledger

- [x] Compare parent `6b68a6bfc`, `2.2.5-avalonia.dev` (`1102e0fbb1`) and [v2.5.1](https://github.com/anomalyco/opencode/blob/v2.5.1/CHANGELOG.md) (`d98c6c183c`). The [tagged API](https://github.com/anomalyco/opencode/blob/v2.5.1/packages/protocol/openapi.json) lacks all nine fork operations; [binding a session](../src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs#L285) already needs one. Recheck the target when work starts.
- [x] Reconcile earlier options with the upgrade. No G-group selected. Next discussion: choice 1; record answers here.
- [ ] After explicit authorization, `build` owns the native and parent changes together. First prove the selected binary opens an isolated prior-version session, runs a child that asks permission and accepts a follow-up, and finishes once on the correct pane. Failures here challenge the integration before any optional UI work.
- [ ] Prove fresh and upgraded private fixtures, compaction/restart, delayed catalogs, jobs and isolation; run repository build, fast and relevant selected-sidecar slow checks. Windows/managed WSL and real-provider checks are separate operator evidence.

## Manual Blocker And Bypass Ledger

- Planning blockers / bypasses: none. Review: not run - ordinary planning mode. Runtime, migration and platform checks: not run. No live profile inspected.
- Before real activation: protect a restorable private profile. [Schedule conversion](https://github.com/anomalyco/opencode/blob/v2.5.1/packages/core/src/database/migration/20261116043204_automation.ts#L36-L74) drops unsupported schedules and the old table; replacing the executable alone cannot undo that. Stop for operator disposition if data would be lost. [Earlier one-time reset](../docs/decisions/2026-11-05-tui-parity-phase-one.md#L18), if still pending, clears **all private session allow/ask/deny overrides**, including restrictions, not conversations or project grants. Do not repeat it.
