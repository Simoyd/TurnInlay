# OpenCode 2.2.5 → 2.5.1: upgrade & parity decisions

Draft (unversioned) · 2026-12-13 · Planning only. **Core direction settled; implementation and validation pending.**

Goal: get upstream's reliability, provider, MCP and background-work improvements without making Windows maintain a second OpenCode. Keep existing conversations and workflows. No optional features selected.

## Human Decisions

None outstanding to start the core upgrade. User direction, 2026-12-13:

1. **Adopt [upstream background subagents](https://github.com/anomalyco/opencode/blob/v2.5.1/packages/core/src/tool/plugin/subagent.ts#L29-L56).** No custom blocking mode. A launch is not a result; dependent work still needs the actual report.
2. **Defer automations.** No management screen or client scheduler. This is not approval to enable unattended work. Upstream defaults on; check native settings and existing schedules before activation, without silently changing a profile.
3. **Custom compaction settings win.** Enable background summaries only when the session can use them. Skip incompatible work before spending tokens, not just when applying a summary.

## Decisions for Review

- **D1 · planned — Thin client, one engine.** Upgrade the pinned custom sidecar, not a stock binary swap. OpenCode owns execution, permissions, scheduling and history. Runtime translates only what current callers use; Controls presents one conversation; SampleHost owns panes and navigation. Remove superseded custom logic where upstream proves equivalent. No parallel scheduler, compatibility bridge, speculative API or client copy of history.
- **D2 · planned — Fix the shared cause, defer the feature.** For old and new parity alike, ask: would deferring this lose information or force us to replace the same working mechanism later? If yes, fix that specific loss once now. If adding a consumer later is enough, defer it. If the answer needs a new system, record the concrete example before expanding scope.
- **D3 · planned — Decide before the model call.** Keep this in OpenCode's [existing background summary path](https://github.com/anomalyco/opencode/blob/v2.5.1/packages/core/src/session/compaction.ts#L362-L468), not a client predictor. A prepared summary leaves newer messages unsummarized. Apply the [custom retention and pause rules](../docs/reference/native-compaction.md) both before starting and before reuse:
  - No speculative call when automatic or background compaction is off, `keep:false` requires summary-only context, the model uses opaque compaction, or the retained messages already make reuse impossible. Preserve `keep.tokens` semantics, including zero. Respect explicit settings and existing configuration errors; never silently change providers.
  - `auto_continue:false` alone can still benefit. Preparation must not start or release a pause. The actual checkpoint still pauses until qualifying fresh input, including after restart.
  - If settings or history change, retire incompatible work and do not repeatedly regenerate it under the same incompatible conditions. Use normal on-demand compaction when due. A conversation can still end before a usable summary is needed.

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
- [x] Reconcile earlier options and record the three decisions above. No G-group selected.
- [x] Checked native summary start and reuse against the custom rules. In 2.5.1 the reuse limit is based on model budget; it does not by itself enforce our retention choices.
- [ ] Before retiring fork code, match each currently used behavior to its upstream replacement or retained extension and a check. Include the nine operations, event routing, lossless shell output and private launch. Flag any other user-visible loss rather than silently trading it for a smaller fork.
- [ ] After explicit authorization, `build` owns the native and parent changes together. First prove the selected binary opens an isolated prior-version session, runs a child that asks permission and accepts a follow-up, and finishes once on the correct pane. Failures here challenge the integration before any optional UI work.
- [ ] Count scripted provider calls on the selected binary near the threshold: **zero speculative calls** for incompatible cases, one reused summary without duplicate generation for a stable compatible case. Verify pause-only, summary-only, both, disabled and mid-flight settings changes; check the actual retained context and restart behavior.
- [ ] Prove fresh and upgraded private fixtures, compaction/restart, delayed catalogs, jobs and isolation; run repository build, fast and relevant selected-sidecar slow checks. Windows/managed WSL and real-provider checks are separate operator evidence.

## Manual Blocker And Bypass Ledger

- Planning blockers / bypasses: none. Review: not run - ordinary planning mode. Runtime, migration and platform checks: not run. No live profile inspected.
- Before real activation: protect a restorable private profile. [Schedule conversion](https://github.com/anomalyco/opencode/blob/v2.5.1/packages/core/src/database/migration/20261116043204_automation.ts#L36-L74) drops unsupported schedules and the old table; replacing the executable alone cannot undo that. Stop for operator disposition if data would be lost. [Earlier one-time reset](../docs/decisions/2026-11-05-tui-parity-phase-one.md#L18), if still pending, clears **all private session allow/ask/deny overrides**, including restrictions, not conversations or project grants. Do not repeat it.
