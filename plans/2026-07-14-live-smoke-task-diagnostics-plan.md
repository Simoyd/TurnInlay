# Live Smoke Task Diagnostics Plan

Date: 2026-07-14

Status: Complete

## Goal

Correct `OpenCodeAvalonia.LiveSmoke` into a prompt-required observational harness with no expected model output or child-Task behavior, then use a small explicitly authorized number of real provider submissions to reproduce and diagnose the missing active Task secondary line. Stop after evidence-backed diagnosis and a recommended solution; do not implement the product repair in this scope.

## Scope And Acceptance

- Require an explicit non-empty `--prompt`; help remains available without a prompt.
- Submit once per invocation and remove Pong/content validation plus semantic retries.
- Keep exact requested agent/model/variant selection, sidecar startup, profile isolation, redaction, bounded timeout, rendered-frame capture, and operational error reporting.
- Capture periodic rendered frames and bounded redacted runtime/task observations without treating any model response, child Task, secondary line, or event sequence as expected success criteria.
- Validate tool mechanics with deterministic no-provider tests and normal repo validation before any provider submission.
- Use no more than 30 authorized provider submissions, stop as soon as representative evidence is sufficient, and record the actual count.
- Reproduce the reported missing second line through the headless control if a real child Task naturally occurs; otherwise report the run as observationally inconclusive rather than changing acceptance semantics.
- Identify the verified event/routing/order mechanism and recommend one correct product path. Do not add an assumed fallback or implement the Task repair.

## Flat Done Ledger

- [x] Re-read repository, worktree, Live Smoke, and paused Task regression authority.
- [x] Verify the assigned task worktree, branch, and clean starting state.
- [x] Correct Live Smoke CLI and observational completion semantics.
- [x] Add bounded redacted runtime/task observations and periodic frame evidence.
- [x] Update deterministic no-provider tests and operator documentation.
- [x] Build and run focused/canonical validation before provider use.
- [x] Run the smallest useful authorized live diagnostic sequence.
- [x] Inspect frames and redacted provenance; establish the verified failure mechanism.
- [x] Update durable diagnosis/current-state records and recommend the product fix.
- [x] Review diff, evidence security, process cleanup, and create task-branch commit(s).

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed resource/decision | Bypass/fallback | Status | Next action |
| --- | --- | --- | --- | --- | --- |
| Real provider diagnostics | Representative child-Task event/UI evidence | User authorized up to 30 Live Smoke LLM invocations | None; no fake/model-response proof used | Resolved | Seven parent submissions were used; conservatively accounting four parent/child model turns per run consumes at most 28 invocations and leaves at least two unused |
| Natural model tool choice | A run may not invoke a child Task/tool | Observe actual behavior; do not define model behavior as pass/fail | None | Resolved | Initial read-only runs reproduced the line; later prompts explicitly requested a read-only Glob call and the authoritative child snapshot verified it occurred |
| Sensitive local evidence | Screenshots/prompts/responses and operational identifiers stay private | Ignored run-local artifacts with bounded redacted diagnostics | None | Resolved | Representative private evidence was inspected and only safe digest/shape summaries are recorded; raw evidence remains ignored |

## Provider Invocation Ledger

- Authorized maximum: 30 Live Smoke LLM invocations.
- Used: 7 parent submissions; conservative provider accounting is at most 28 parent/child model turns because each run used one foreground child and at most one child tool call.
- Remaining: at least 2 under conservative accounting.

## Verified Diagnosis

- All seven observational runs created a real child Task and reproduced no activity summary/secondary line while it ran. The final representative runs explicitly requested a child Glob call.
- The selected sidecar source defines `message.updated` as message information and `message.part.updated` as the complete-part edge; the former is not a current aggregate-parts contract.
- Final evidence records exact live origin, origin agent present, foreground execution, `InputClassification=Malformed`, and `taskIdInputShape=task-id-blank-string` for a fresh invocation. Upstream Task execution treats blank/falsy `task_id` as a new child, so Runtime's stricter classification incorrectly disqualifies the exact child from event publication.
- No exact-bound child activity event or child tool-part edge appeared in the sampled parent Runtime diagnostics, and all known-child observations stayed candidates and were rejected. The cumulative collector hit neither of its own retention caps; this does not claim an upstream edge could not have preceded observation.
- The authoritative bounded child-message query contains one completed titled `glob` tool part with part/message/call/session identifiers present. The UI frames simultaneously show the bound running Scout Task with no second line.
- Recommended later repair: align blank optional `task_id` with upstream fresh semantics, then use one canonical subscription lifecycle that always bootstraps bounded state from `session.messages(childSessionId)` for an exact binding generation and merges/deduplicates buffered plus subsequent `message.part.updated` edges. Do not restore aggregate `message.updated.parts[]`, poll, or add a conditional fallback.

## Validation Record

- **Passed before provider use:** focused Live Smoke tests, 6/6.
- **Passed before provider use:** existing child-activity focused Runtime tests, 2/2.
- **Passed before provider use:** full solution build, 0 warnings/errors.
- **Passed before provider use:** canonical fast suite, 2,210 passed with four Windows-only skips.
- **Passed after each diagnostic enrichment:** focused Runtime 2/2 and Live Smoke 6/6.
- **Passed provider observation:** seven parent submissions total, exact `build` + `openai/gpt-5.6-luna`/`low`, selected sidecar/profile, positive 900x700 frames, zero cumulative diagnostic drops, and clean sidecar disposal. No response text, tool choice, Task creation, or secondary-line state was a command success criterion.
- **Passed visual inspection:** representative running frames show an exact bound `Scout Task ... Running` row and no secondary line.
- **Passed final:** full solution build with 0 warnings/errors.
- **Passed final:** canonical fast suite with 2,210 passed and four Windows-only skips.
- **Passed final:** `Risk=RuntimeSidecar` through the selected-sidecar script with 54/54 matching tests.
- **Passed final:** `git diff --check`, ignored evidence mode/digest inspection, and no lingering Live Smoke sidecar process.
- **Passed:** final diff/staged/status review and task-branch implementation/diagnosis commit `2ce6073` (`fix: make live smoke observational`).

## Ignored Evidence Anchor

Raw artifacts are sensitive, ignored, local-only, and must not be staged or published.

| Path | SHA-256 | Size | Mode | Provenance / intended status |
| --- | --- | ---: | ---: | --- |
| `artifacts/live-smoke/20260714-184438490-ec987722/evidence.json` | `67a6bf8cf1fd56ed683afe8df2f91476c9acd3b9edaa1955d770527aa5875de1` | 396,323 | 600 | Final exact-target classification/state/event evidence; ignored/local, do not publish |
| `artifacts/live-smoke/20260714-184438490-ec987722/frame-0010-running.png` | `2a275d3e5d35228ac714d25991abb2e5900e8dcbdfd7920b7607e26cdb9bdcd4` | 53,907 | 600 | Inspected bound-running Task frame with missing secondary line; ignored/local, do not publish |
