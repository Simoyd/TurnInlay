# SampleHost Live Diagnostics Capture Plan

## Status

- Phase: implemented-pending-review
- Last updated: 2026-07-06
- Current confidence: high for diagnostics plan shape; live root cause remains unproven until operator capture during lag.
- Next action: review the implementation diff and run any handoff validation/commit lane; live lag capture remains operator-owned.

## Goal

Add a removable, Zellij SampleHost-only diagnostic capture path for the long-running input-lag issue where restarting the app restores persisted conversations/transcripts and typing becomes fast again. The capture must make process-lifetime accumulation visible at the moment the operator experiences lag.

## Scope

- Add Zellij SampleHost diagnostics code isolated behind a compile symbol so it can be removed or disabled later.
- Keep that symbol enabled for current Zellij SampleHost builds, including the current portable packaging path used by the operator, until the operator disables it later.
- Add one hidden `Ctrl+Alt+Shift+D` keyboard chord in `samples/OpenCodeAvalonia.ZellijSampleHost` that copies a sanitized diagnostic snapshot to the clipboard.
- Maintain lightweight always-on rolling counters and bounded ring buffers while the app runs so the hotkey can capture recent activity without a visible button or HTTP endpoint.
- Prefer sample-local instrumentation. Add narrow internal/source diagnostics only when SampleHost cannot otherwise observe the required count/rate safely.

## Out Of Scope

- No bug fixes in this task.
- No visible UI button, menu item, toolbar item, or HTTP diagnostic endpoint.
- No transcript, prompt, prompt-draft, raw SSE payload, raw HTTP payload, shell command, tool input/output, credential, environment variable, or path capture by default.
- No public product diagnostics API unless a later review proves there is no safe internal/sample-local route.
- No app launch/manual UI validation by agents unless explicitly authorized in a later implementation prompt.

## Authority Inputs

- `AGENTS.md`: SampleHost is starter/proof path; reusable product code stays under `src/`; no UI app launch by default; dated plans require flat ledger and blocker ledger.
- User direction: hidden hotkey is acceptable; no visible UI/HTTP endpoint; instrumentation should be removable/ifdefed; compile symbol should remain enabled for current portable build; diagnostics only, no fixes.
- Prior investigation signal: restart restores transcripts and is fast, so primary target is live process accumulation: panes, runtime sessions, event fanout, polling/refresh loops, save/render churn, and input-path scanning.

## Max-Confidence Review Lanes

- Build/MSBuild/portable packaging lane: `session-id-0329`.
- Runtime/control diagnostics hooks lane: `session-id-0328`.
- Zellij SampleHost instrumentation coverage lane: `session-id-0327`.
- Security/privacy/sanitization lane: `session-id-0326`.
- Validation/testability lane: `session-id-0325`.
- Hotkey/input/performance lane: `session-id-0324`.

## Current Plan

### 1. Compile-symbol isolation

- Use a Zellij-qualified compile symbol: `OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS`.
- Define/enable it in `samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj`, not in `Directory.Build.props` by default.
- Add one obvious project-local property, e.g. `OpenCodeAvaloniaZellijSampleHostDiagnosticsEnabled`, defaulting to `true` for now, and append the symbol to `DefineConstants` only for the Zellij SampleHost project.
- Do not depend on `DEBUG`; portable packaging uses Release-style publishing.
- Do not change portable scripts merely to pass the symbol unless implementation discovers the project-local property is insufficient. The scripts publish the Zellij SampleHost project directly, so project-local default `true` should flow into normal portable publish outputs.
- Important implementation caveat: a symbol defined only in the Zellij project does not automatically compile conditional code inside referenced `src/` projects. Therefore source-level hooks should be avoided unless needed. If needed, choose one deliberate route and validate it:
  - Prefer narrow internal diagnostics hooks that are inert and cheap unless the sample recorder subscribes or asks for a snapshot.
  - If those hooks must also be compile-symbol-gated, introduce an explicit MSBuild propagation path and validate that Runtime/Controls receive the symbol during Zellij portable publish without widening product package builds accidentally.

### 2. Hidden hotkey capture

- Register one `MainWindow`-level `KeyDown` tunnel handler under the diagnostics symbol.
- Match exact `Ctrl+Alt+Shift+D`; ignore nonmatching keys with only a cheap key/modifier comparison.
- On match, mark the event handled, suppress auto-repeat/reentrant captures, and allow only one capture at a time.
- Do not add per-pane hotkey handlers, global OS hooks, `KeyUp`, `TextInput`, visible UI, or a server endpoint.
- Capture a bounded UI-thread snapshot of counters/simple pane/session counts, then format the report off the UI thread if formatting is nontrivial, and return to the UI thread only for clipboard copy.
- Target UI-thread capture under roughly one frame budget; if a section is too expensive, omit it and report omission counts.

### 3. Rolling counters and ring buffers

Maintain bounded counters/ring buffers for recent activity. Long-run usefulness should come from counters, rates, watermarks, and dropped counts, not unbounded event rows.

Initial targets:

- App uptime and capture timestamp.
- Pane inventory across all tabs: total panes, active-tab panes, inactive-tab panes, visible panes, hidden panes, mounted panes, unmounted panes, started panes, started-but-unmounted panes, pending-operation panes.
- All-Active state: transient slot count, orphan/stale transient slots, slots whose source pane is missing or no longer AllActive, active keys count, terminal keys count, grace timers count, close-intent count, explicit cleanup intents count, per-source transient slot counts, slot age if cheaply recorded.
- Subagent source state: per-source `SubagentActivationRegistry` size, `LastKnownChildSessions` count, source generation count, fixed-recent slot counts, monitor child counts.
- Runtime/session state observable from SampleHost: active/started session count, session state distribution, started hidden session count, started inactive-workspace session count.
- Runtime/global-hub source hook candidates when SampleHost cannot infer them: current total hub subscribers, session-group count, catalog subscriber count, subscribe/unsubscribe totals, dispatch candidate count versus delivered count, same-directory child fanout additions, dispatch handler duration aggregates, reconnect/server-connected counts, diagnostic handler count.
- Runtime refresh/polling source hook candidates: refresh reason counts such as `watchdog`, `sse-event`, `sse-reconnect`, `sse-parent-child-event`, route plan kind counts, coalesced/queued refresh counts, refresh duration aggregates, `EnsurePollingLoop` calls, active polling task state, polling generation, watchdog keepalive-until, watchdog attempt/backoff, watchdog refresh count, polling continuations scheduled/fired/dropped.
- SampleHost render: request counts by canonical reason, pending-request overwrites, placeholder commit duration/item count, hydration item count, hydration start/completion/cancellation counts, render generation drops, CTS-disposal backlog if observable.
- Shell-state persistence: dirty reason counts by canonical category, immediate versus debounced dirty counts, save-loop iterations, save-loop reentry requests, force-snapshot requests, export/fingerprint/save duration, attempted write count, unchanged-fingerprint count, failures by broad category.
- Prompt draft polling: tick count, eligible/ineligible pane counts, scanned pane count, changed count, stale state removals, force-capture count, elapsed duration. Do not add extra draft scans outside existing tick/export paths.
- Input path: hotkey observed/matched/handled count, capture duration/failure count, `MarkPaneAsSourceCandidate` call count, accepted/rejected counts, owner/visibility scan aggregate/max duration, pane count and visible arrangement count at sample points. Avoid recording every key event in a ring buffer.
- Dispatcher responsiveness: one UI heartbeat at approximately one-second cadence, recent max/percentile delay, threshold buckets, about ten minutes of samples. Avoid high-frequency input-priority probes; if needed later, allow at most one outstanding probe every 5-10 seconds.
- Process summary: managed memory, GC collection counts, thread count, process uptime. Omit PID, executable path, command line, and environment.

### 4. Sanitization defaults

- Default to clipboard-only. Do not write a temp diagnostic file automatically.
- If clipboard copy fails, report a generic sanitized failure in existing status/log plumbing if available; do not spill to disk.
- If a future human explicitly requests file fallback, write only the same sanitized bounded report, never because the report is too large, never auto-open it, use a random per-user filename, and retain only a tiny number of files.
- Use process-scoped opaque tokens over raw IDs or deterministic hashes: e.g. `session:1`, `pane:3`, `workspace:1`.
- Keep token maps memory-only. Never serialize raw maps or salts.
- If hashing is unavoidable, use per-process random salt/HMAC and truncate; do not use unsalted deterministic hashes for workspace paths or IDs.
- Exclude prompts, transcripts, prompt drafts, shell commands, tool inputs/outputs/errors/summaries, raw SSE/HTTP payloads, headers, auth, endpoint URLs/query strings, environment variables, command lines, workspace/storage/appdata paths, filenames, shell-state/autosave/snapshot contents, provider/model/agent/account identifiers, raw session/message/tool/request/pane IDs, and raw exception/status text.
- Use allowlisted enum/state/reason labels and canonical categories. In particular, canonicalize shell-state dirty reasons and render reasons instead of reporting arbitrary raw reason strings.
- Include redaction metadata in the report: identifier mode, history limits, report cap, truncated sections, dropped counts, and omitted sections.
- Target report size under 128 KiB with a 256 KiB absolute cap. Truncate/omit low-priority recent-event sections instead of spilling to disk.

### 5. Source hooks if needed

Prefer SampleHost-local observation first. If source changes under `src/` are necessary, keep them narrow and non-public by default:

- Runtime/global-hub aggregate snapshots for subscribers, fanout, reconnects, event types, refresh reasons, route plans, watchdog/polling counters, and durations.
- Control bridge only if the SampleHost cannot infer state from existing control events/properties. Keep the bridge scalar/count oriented; do not export full per-control transcript diagnostics by default.
- Avoid reusing full `OpenCodeControl` diagnostic snapshots for all panes in the hotkey path because they are potentially large and message/projection-heavy.
- Avoid public product APIs, generic diagnostics frameworks, HTTP endpoints, or host-facing DTO sets unless a later explicit decision changes scope.

### 6. Tests and validation plan for later implementation

Automated validation should use three layers without agent-run app launch:

- Pure recorder/formatter tests:
  - counters continue beyond ring capacity;
  - recent-event buffers cap at N;
  - dropped/truncated counts increment;
  - high-cardinality labels are bounded/coalesced;
  - report size cap produces truncation metadata.
- Sanitization tests:
  - seed canaries for prompt text, transcript text, raw SSE JSON, auth headers, env vars, provider IDs, full paths, pane/session IDs;
  - assert final report omits raw values and uses only opaque tokens or safe labels.
- Avalonia.Headless/SampleHost tests where feasible:
  - route `Ctrl+Alt+Shift+D` through `MainWindow` key handling;
  - assert copied text via an internal clipboard setter/test hook;
  - assert handled event for exact chord;
  - assert near-miss chords are ignored;
  - assert no temp-file fallback by default.
- Runtime fake-server/internal-hook tests if source hooks are added:
  - subscriber counts increment/decrement;
  - dispatch/fanout counts are bounded/sanitized;
  - polling/watchdog counters reflect ensure/loop/refresh behavior without exposing raw payloads.
- Compile-symbol validation:
  - assert a symbol-gated diagnostics type/path exists in the Zellij SampleHost build;
  - if source hooks are symbol-gated, explicitly prove symbol propagation to referenced projects in the selected build route.
- Manual/operator validation remains required for real lag capture: when lag appears, press `Ctrl+Alt+Shift+D`, paste/send the report.
- Agents must not launch the SampleHost UI unless explicitly authorized in the implementation prompt.

## Defaults And Decisions Made

- Hidden keyboard chord is preferred over button/menu/HTTP endpoint.
- Diagnostics are Zellij SampleHost-local by default.
- Compile symbol is `OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS`, enabled via a Zellij project-local property defaulting to true for now.
- Clipboard-only is the default. No automatic temp-file fallback.
- Snapshot format should be human-readable Markdown with compact structured sections only where useful.
- Report size is bounded; target under 128 KiB, hard cap around 256 KiB.
- Process-scoped opaque tokens are preferred over raw IDs or deterministic hashes.
- Source hooks are narrow/internal only when SampleHost cannot observe the required data.
- No bug fixes should be mixed into the diagnostics implementation task.

## Synthesized Review Findings

- No reviewer found a blocker for hidden-hotkey diagnostics.
- All reviewers converged that transcript size is not the primary diagnostic target; the report must focus on live process state: transient panes, started hidden sessions, runtime subscriptions/fanout, polling/watchdog, render/save/draft churn, input-path scans, and dispatcher delay.
- Build review found that a Zellij-project-local symbol is the safest default for SampleHost diagnostics and portable publish inclusion, but source-level conditional hooks need explicit handling because referenced projects compile separately.
- Runtime/control review found no need for public product API changes; required unavailable data can be provided through narrow internal diagnostics hooks if SampleHost-local counters are insufficient.
- Privacy review rejected automatic temp-file fallback and deterministic/raw ID reporting; use clipboard-only, opaque process-local tokens, allowlisted categories, and truncation.
- Performance review warned against per-key event rows and full all-pane control diagnostic exports; use O(1) counters, sampling, aggregates, and omission counts.
- Validation review found headless SampleHost hotkey tests and pure recorder/sanitization tests feasible; real lag proof remains manual/operator-owned.

## Human Decisions

- None. The plan defaults resolve the open questions safely: clipboard-only, project-local diagnostics symbol enabled for now, no visible UI/HTTP endpoint, no product fix work.

## Gaps, Concerns, And Blockers

- No true blocker.
- Live root cause remains unknown until the operator captures a report during the lag.
- If implementation needs source-level `#if` hooks under `src/`, the implementation must explicitly prove symbol propagation or choose an inert internal hook approach. Do not assume the Zellij project symbol affects referenced projects.
- Clipboard platform behavior during real lag cannot be proven without manual/operator validation.
- The implementation must enforce report size and sanitization budgets; otherwise the diagnostic capture could worsen the lag or leak sensitive data.

## Acceptance Criteria

- `Ctrl+Alt+Shift+D` in Zellij SampleHost copies a sanitized bounded diagnostic report.
- Current Zellij portable SampleHost build includes diagnostics because the compile symbol is enabled.
- Diagnostics can be disabled later by changing one obvious project property/symbol path.
- Captured report includes enough process-lifetime counters to evaluate SampleHost-observable All-Active pane accumulation, hidden/started sessions, save/render/draft churn, input-path cost, dispatcher delay, and process memory/GC/thread state.
- Captured report explicitly records that runtime/global-hub subscriber fanout and runtime polling/watchdog internals are omitted in the current sample-local-only scope; evaluating those internals requires a later narrow internal hook if operator captures show SampleHost-local counters are insufficient.
- Report excludes raw prompts, transcripts, raw payloads, secrets, full paths, provider/account identifiers, raw IDs, and raw exception/status text.
- No visible UI affordance or HTTP endpoint is added.
- No bug fixes are mixed into the diagnostics task.

## Validation Strategy

- Planning phase: read-only max-confidence review completed.
- Implementation phase later: focused unit/headless tests for recorder/ring buffer bounds, formatter, sanitization, hotkey route, compile-symbol inclusion, and any internal runtime hooks; fast suite if product/source hooks are touched.
- Manual validation: operator captures diagnostics with the hidden hotkey during the lag and shares the sanitized report.
- UI app launch is not agent-run unless explicitly authorized later.

## Implementation Handoff

- Implement diagnostics in a separate prompt/task branch from this plan.
- Start with SampleHost-local recorder, tokenization/sanitization, and one `MainWindow` hotkey.
- Keep nonmatching hotkey overhead effectively O(1) and allocation-free.
- Add source-level internal diagnostics only after SampleHost-local counters cannot answer a required question; likely candidates are global hub subscriber/fanout counts and runtime refresh/polling reasons.
- Keep every SampleHost diagnostics-only code path behind `OPENCODE_AVALONIA_ZELLIJ_SAMPLEHOST_DIAGNOSTICS` or the final reviewed symbol name.
- Do not fix suspected lag causes in the same task; capture first.

## Lifecycle Ledger

- [x] User clarified restart restores persisted transcripts and typing is fast, shifting focus to live process accumulation.
- [x] User accepted hidden hotkey and always-on rolling diagnostics concept.
- [x] User requested max-confidence plan only, no implementation.
- [x] Created initial draft plan artifact.
- [x] Completed six max-confidence read-only review lanes.
- [x] Updated plan from review synthesis.
- [x] Commit plan artifact for durable handoff.
- [x] Implemented Zellij project-local diagnostics compile property/symbol defaulting on for current SampleHost builds.
- [x] Implemented SampleHost-local rolling counters, bounded slow-event/dispatcher rings, process summary, opaque tokenization, and sanitized bounded Markdown formatter.
- [x] Implemented one hidden `MainWindow` tunnel `Ctrl+Alt+Shift+D` clipboard capture path with repeat/reentrant suppression and no file fallback.
- [x] Instrumented SampleHost pane inventory, All-Active/subagent source state, render/hydration, shell-state save/export, prompt-draft polling, input source-candidate scans, control event counters, dispatcher heartbeat, and process counters.
- [x] Added focused diagnostics tests for ring bounds/drop counts, formatter cap/sanitization, hotkey route/clipboard copy, and opaque-token snapshot behavior.
- [x] Validation run: focused diagnostics tests passed; full Zellij SampleHost test project passed; repository fast suite was run at final state but failed on one existing-flake-shaped unrelated test per attempt, and both exact failed tests passed on immediate rerun.
- [x] Review-required reconciliation pass removed extra per-key pane recounting from diagnostics input instrumentation, narrowed plan acceptance to sample-local diagnostics coverage, and strengthened the hotkey sanitization test to assert the real active pane id is omitted.
- [x] Review-required omission report fix made the clipboard formatter emit only allowlisted omission descriptions while explicitly naming omitted runtime/global-hub subscriber/fanout and runtime polling/watchdog internals.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Live lag capture | Blocked / future manual | Requires later implemented diagnostics and operator pressing the hotkey during the lag. |
| Agent-run UI smoke | Not authorized | Repo policy blocks launching SampleHost UI unless explicitly authorized for that exact launch. |
| Clipboard fallback file | Default rejected | No automatic temp-file fallback; truncate clipboard report instead. |
| Product fix | Out of scope | This plan intentionally captures diagnostics only. |
| Source-level symbol propagation | Not used | Implementation stayed SampleHost-local and did not add `src/` compile-symbol hooks; report records unavailable runtime/global-hub/polling internals as omitted. |
| Runtime/global-hub/polling internals | Accepted scoped limitation | No public/internal source hook was added in this diagnostics-only pass; the report records these internals as omitted, and a later narrow hook remains available only if operator captures show SampleHost-local counters are insufficient. |
| Bypasses | None | No fake proof or narrowed runtime proof claimed. |
