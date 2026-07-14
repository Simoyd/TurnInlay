# Tool And Foreground-Task Collapsed Transcript Parity — Plan v6

> **Acceptance reopened:** operator candidate smoke at `41c4ffdda6f773944b4b9b7bc3c5b657ffb55c2a` shows the Task primary grammar but no live or completed secondary line, including a fresh tool-using Task. The evidence-first repair route is `plans/2026-07-13-task-secondary-line-regression-plan.md`. This execution record remains implementation history and must not be read as current visual acceptance for the secondary-line outcome.

## Status

- Task ID: `TTC-PARITY-2026-07-13`
- Packet intent: original `EXECUTE`; current terminal wave `REVIEW-AND-REPAIR`.
- Phase: implementation, locked G01-G22, and accepted H01-H10 successor repairs are committed with final owner proof complete. Operator-owned GUI smoke remains external.
- Last updated: 2026-07-13
- Authoritative workspace: `/home/operator/source/repos/worktrees/tool-task-parity`
- Branch: `ai/tool-task-parity`
- Base: `origin/dev` at `474eb7e39236648008096b8181cd01831fa1eb04`
- Selected OpenCode precedent/artifact source: `41d309a55549038fe99669670735ffda34584d79`
- Upstream change: none planned or authorized. If the selected artifact lacks required existing route/origin behavior, stop and report instead of changing `upstream/opencode`.
- Human decisions: the supplied Plan v6 grammar, identity, security, layout, persistence, proof, and no-GUI boundaries are explicit current scope.
- Implementation shape: Core owns ephemeral facts/structural identities, Runtime owns exact binding and private acquisition/receipts, Controls owns one canonical projection/presentation/focus path, and SampleHost consumes canonical v2 identities with legacy import-only promotion.
- Next action: freeze clean and return the candidate receipt without push, merge, cleanup, or GUI launch.

## Outcome

Implement TUI-like collapsed transcript presentation for known tool calls and exactly bound foreground Task calls while preserving raw expanded details and all established interaction, ordering, scroll, focus, todo, copy/open, nested-working, compaction, and navigation behavior. Runtime child acquisition and aggregation must be bounded, private, authenticated, same-origin, off the UI thread, structurally keyed, and incapable of turning ambiguous or resumed calls into authoritative totals.

## Acceptance IDs

- **A1 — Grammar:** Existing expandable rows use the frozen known-tool grammar, and exact-bound foreground Task rows use `<Agent> Task — <description> — <Status>`.
- **A2 — Task activity/totals:** Active detail is retry, latest titled child tool, then observed count. A fresh non-resumed completed Task receives authoritative exact-task count/duration only after complete safe acquisition. Supplied, malformed, ambiguous, unknown, or unavailable `task_id` calls get no child activity or totals because upstream has no per-invocation message boundary.
- **A3 — Bounded presentation/raw preservation:** New collapsed, tooltip, help, and automation strings contain only bounded single-line allowlisted facts. Existing expanded input/output/error/details, Todo visible detail, copy/open behavior, and navigation sources remain unchanged.
- **A4 — Typed counts only:** Counts come only from typed Glob matches, Grep matches, valid Question array length, existing deterministic Todo items, or a complete child aggregate. WebSearch requested `numResults` is never presented as delivered count.
- **A5 — Interaction/layout preservation:** Preserve row order, exactly one disclosure Button, current caret, pointer/Enter/Space behavior, expansion state, focus, viewport anchoring, top-level and nested Working/compaction rendering, Todo detail, copy/open, and safe child navigation.
- **A6 — Status:** Literal `Pending`, `Running`, `Completed`, or `Error` remains visibly non-trimmed. Canceled maps to `Error`.
- **A7 — Canonical exact binding:** One canonical binding drives Task header, summary, `SessionBoundTasks`, `TaskStarted`, `TaskFinished`, and navigation. Inferred/imported/ambiguous/background/contradictory calls remain generic with no task event or navigation. A verified completed receipt may preserve an immutable old completed header/summary after child reuse, but never stale navigation or acquisition.
- **A8 — Evidence:** Source, focused tests, headless rendering, selected-current-RID artifact, matching risk groups, docs, and handoff proof are separately traced and honestly recorded.

## Non-Negotiable Execution Boundaries

- Keep network, HTTP streaming, JSON parsing, canonicalization, and aggregation off the UI thread; use no sync-over-async. Publish only small normalized row state for existing dispatcher synchronization.
- Use structural identities in every product map/set/group/fingerprint/event: task key `{ parentSessionId, messageId, toolCallId }`; tool key `{ messageId, toolCallId }`. Never use delimiter-concatenated identity.
- Preserve complete source/render fingerprints for raw detail/copy/open changes and add only the presentation/binding fingerprint needed for exact row invalidation.
- Do not persist normalized facts, activity, acquisition state, or verified receipts.
- Do not expose child prompt/output/error/body, child identifiers, cursor, URI, headers, parser detail, or raw successful-response content through state, snapshots, errors, diagnostics, or exceptions.
- Do not launch DebugHost, Zellij SampleHost, Windows launchers, provider TUI, or any interactive GUI. Manual Windows pointer/keyboard/focus/tooltip/copy/open/navigation/narrow proof remains operator-owned.

## UI Affordance Precedent Brief

### External precedent

- The selected OpenCode TUI at commit `41d309a55549038fe99669670735ffda34584d79` supplies known-tool/Task wording and the two-line active Task activity model.

### Local authority and constraints

- Keep the current OpenCodeAvalonia compact one-Button disclosure, `>`/`v` caret, literal status, optional Task secondary line, retained completed rows, expanded details/actions/navigation, typography, brushes, resources, tight density, and no host-shell changes.
- This is text-only substitution in current slots. Add no TUI/Fluent icons, checkmarks, spinners, cards, rows, focus targets, or chrome.
- The visible-status requirement justifies the same-row reserved status slot. Leading status, icon-only status, and an extra status row are rejected.
- Internal primary layout is `Grid ColumnDefinitions="Auto,*,Auto"`: caret column 0, trimming `BodyText` column 1, non-wrapping/non-trimming `StatusText` column 2. Task secondary remains row 1/column 1.

### Accessibility

- Preserve the same focusable disclosure Button and pointer/Enter/Space behavior.
- Communicate state with literal non-color status text.
- Automation joins bounded body + status with `expanded`/`collapsed`; Task help/tooltip uses the bounded secondary line.
- Preserve exact non-pointer child navigation and never steal focus.
- Formal accessibility certification remains outside first-RC scope; deterministic semantics and interaction proof are in scope.

### Validation status

- Source/headless/automation/narrow-width validation: passed on the final implementation tree; both required PNGs were generated and owner-inspected.
- Theme, pointer, keyboard, focus, tooltip, copy/open, and navigation manual Windows smoke: not run; operator-owned and unauthorized for agent launch.
- Disabled/selected visual states: not applicable beyond existing Button behavior because no new state/chrome is introduced.

## Frozen Tool Grammar

Canonical tool id is trim + invariant lowercase. Known ids are exactly `bash`, `glob`, `read`, `grep`, `webfetch`, `websearch`, `write`, `edit`, `task`, `apply_patch`, `todowrite`, `question`, and `skill`. `shell` and plugin tools are generic.

Presentation is split into trimming `BodyText` and fixed `StatusText`:

| Tool | Body grammar |
| --- | --- |
| Bash | `Bash — <description>`; else command; else `Bash` |
| Glob | `Glob "<pattern>"` plus optional ` in <path>` plus typed `(N match|matches)` |
| Read | `Read <path>` plus optional `[offset=N, limit=N]` |
| Grep | Glob shape using typed matches; omit include from collapsed text |
| WebFetch | `WebFetch <url>` |
| WebSearch | allowlisted `Exa Web Search`, `Parallel Web Search`, or `Web Search` plus quoted query; no count |
| Write | `Write <path>` |
| Edit | `Edit <path>` plus supplied typed `[replaceAll=true|false]` |
| Exact Task | `<Agent> Task — <description>` |
| ApplyPatch | `Patch` |
| TodoWrite | existing `Todos` / `Todos — completed/total complete` and current structured visible list |
| Question | `Asked N question(s)` or `Questions` |
| Skill | `Skill "<name>"` |
| Malformed known | known display name only |
| Generic | `Tool — <bounded tool[: safe distinct title]>`; never arbitrary payload enumeration |

- `StatusText` is exactly ` — Pending|Running|Completed|Error` and fixed tokens/status are never truncated.
- Field limit: 160 Unicode text elements. Body limit: 320. Secondary limit: 240.
- Strip Unicode control/format characters, collapse whitespace, use text-element-safe ellipsis and invariant culture.

## Typed Facts And Raw Preservation

- Add optional Core `OpenCodeToolPresentationFacts`, marked `[JsonIgnore]`, as ephemeral Runtime → Controls normalized projection data.
- Built-in Runtime populates facts only from canonical protocol `state.input` / `state.metadata`. A sole source or exact-equal part/state duplicate is accepted; conflict or wrong type omits that field. Provider/count claims require typed facts and never recursively inspect arbitrary `Details`.
- Host/imported rows without facts may parse only allowlisted `Input`, bounded to 64 KiB and depth 16; no metadata-derived count/provider claim.
- Preserve raw `Input`, `Details`, `DisplayDescriptor`, expanded/copy/open behavior, and descriptor detail text. Descriptor status cannot override literal collapsed status.
- Existing Todo parser/source/detail/automation remains the explicit unchanged exception.
- Export clones every tool part with `PresentationFacts = null`. Import preparation clones/strips caller-supplied facts before validation or state mutation. Direct-object and JSON round trips must prove no fact survives and schema remains 1.

## Binding, Identity, And Child Reuse

- Add preview authority values `Inferred`, `ExactLiveOrigin`, and `VerifiedCompletedReceipt`, and exact task-origin agent, to the smallest coherent lifecycle/bound-task contract.
- Built-in Runtime assigns exact authority only from current same-workspace `/children`. Host claims are presentation-owned and never authorize built-in child HTTP.
- Exact foreground requires background absent or literal `false` in both input and origin. `true`, wrong type, disagreement, or ambiguity fails closed.
- Change the activity interface to task-keyed; child id remains Runtime-internal.
- Controls builds one canonical Task list per synchronization and passes it to replacement projection. Remove the duplicate lifecycle join. The same exact list drives header, activity, events, and top/nested navigation.
- Inferred/imported remains generic with no event/navigation. A verified receipt can render only immutable completed header/summary. Navigation always requires a current exact live origin.
- Agent comparison trims/collapses whitespace and uses ordinal-ignore-case without separator folding. Display titlecases word starts while preserving separators. Input `subagent_type` is displayed only when equivalent to origin; conflict is generic. Fallback origin agent, then `General`. Description fallback order is input description, parent title, then `task`.
- Input classification is tri-state. Pending/unknown input is not interpreted as absent `task_id`. Any supplied, malformed, ambiguous, or unavailable `task_id` makes the invocation ineligible for child events, hydration, acquisition, activity, and totals, though a currently exact live origin may still supply exact label/navigation.
- For a proven fresh non-resumed call, active detail is retry → latest canonically ordered titled running/completed child tool observed after exact origin → observed unique identified tool count. Never fabricate `Thinking`.
- On parent `Completed`, preflight `/children`, complete child pages, postflight `/children`, then local generation/revision/status revalidation atomically freezes `VerifiedCompletedReceipt` and optional summary. Origin movement before apply drops the result. Error/cancel never finalizes.
- A prior verified header/summary remains immutable after later child reuse, but navigation disappears unless the old call is still current exact. A new resumed call never gets old activity/totals.

## Canonical Aggregate

- Count unique identified child parts with `type=tool`.
- Canonical message ordering is created time, then message id, then original part order.
- Identical duplicates collapse. Conflicting identity/role/time/ownership/tool facts or any missing part id fail the complete aggregate.
- Duration is first canonical user-created timestamp to latest canonical assistant-completed timestamp. Invalid time or incomplete latest assistant makes duration unavailable.
- Positive count displays count and optional duration; zero displays duration only; zero with no duration displays no summary.
- Duration formatting is invariant and floor-based: 0..999 exact ms; 1,000..59,999 one decimal second; then `Xm Ys`, `Xh Ym`, and `Xd Yh`.

## Secure Off-UI-Thread Paginator And Scheduler

### Transport security

- Runtime owns a dedicated same-endpoint `HttpClient`/handler for every new `/children` pre/postflight and child-message request.
- Apply exact current generated auth through the existing security helper and exact encoded `x-opencode-directory`. Set `AllowAutoRedirect = false`. Internal injected test transport must model the same request contract and is supplemental, not product-security proof.
- Send with `HttpCompletionOption.ResponseHeadersRead`.
- Accept exactly `200 OK`, exact final scheme/host/effective port and expected escaped path/query, JSON content type, identity/no `Content-Encoding`, no `Content-Range`, no multipart ranges, and no transformed/partial indicators. Reject every other status.
- Page 1 is exactly `/session/{escapedChild}/message?limit=100`. A valid single ASCII base64url `X-Next-Cursor` of at most 1024 characters produces exactly `/session/{escapedChild}/message?limit=100&before=<URL-encoded cursor>`.
- Never follow `Link`. If present with the cursor, parse only one bounded `rel=next` and require the same endpoint/path/session/limit/before. Link without cursor, duplicates, disagreement, malformed links, userinfo, fragments, or cycles fail closed. No cursor and no next Link means complete.
- Precheck `Content-Length` against the remaining 8 MiB and wrap the response stream in a byte-counting limit before JSON parsing so chunked/no-length overage fails without over-limit buffering.
- Hard limits: 20 pages, 2,000 messages, 10,000 parts, and 8 MiB. Page 20 with no continuation succeeds; continuation or any cap exceedance fails.
- Acquire the existing endpoint/lease `OpenCodeSlowLaneLimiter` (limit 2) per request and release/yield between requests.

### Scheduler/lifetime

- FIFO scheduler capacity is 64 structural task keys inclusive of running/trailing work. One active and one dirty trailing revision per key; ten-second deadline starts at enqueue and includes limiter wait. Overflow omits a new key and never evicts existing work.
- Global/event callbacks only revise/enqueue and return; they never await network or acquisition.
- Track workers. Cancel work on binding removal, background transition, reset, new session, switch, revert, or dispose. Drain workers before transport, lease, or lock disposal. Perform no I/O while holding Runtime state locks.
- Origin receipt includes structural task key, child id, exact origin agent/background, workspace target, parent generation, and task revision. A fresh authoritative `/children` postflight must exactly match before local revalidation/apply.

### Privacy

- Successful acquisition stores only bounded aggregate role/time/tool identity/status/title/count facts needed for normalized state.
- Never retain or expose child prompt/output/error/body, child identifier, cursor, request URI, headers, parser detail, or response payload.
- Non-200 response bodies may be read/discarded up to 4 KiB solely for disposal; outward error/session error/diagnostic uses a fixed classification and numeric status only, no unsanitized inner exception or `Data`.
- Malformed success data uses fixed error codes. Credential redaction is defense in depth, not the privacy mechanism.
- Existing parent Task output/error/references/details/actions stay unchanged.

## Presentation, Focus, And Invalidation

- Introduce one pure presentation record that owns bounded `BodyText`, `StatusText`, `SecondaryText`, tooltip/help, and automation text.
- Preserve current complete source/render fingerprints for raw input/output/error/details/descriptor/open/copy changes. Add a distinct presentation/binding fingerprint so exact header/activity changes repaint without hiding source-only changes.
- Restore focus using the reasoning-row precedent: exact expansion key plus original focused element, Loaded-post restoration, monotonic generation, and abort on newer refresh, missing/different target, removed row, or operator focus movement. Never steal focus.
- Preserve viewport anchoring and the existing expansion/click/keyboard handlers.

## Snapshot, Expansion Keys, And Sample Caller Migration

- Snapshot schema remains 1. Direct and serialized export/import strip presentation facts. Activity and verified receipts are not persisted.
- Imported Task rows never fetch, summarize, specialize, emit task events, navigate, or show a verified header. Known non-Task rows may use bounded Input fallback. A later independent live binding is a new live fact, not imported authority.
- Persist new call expansion keys only as:
  - structural: `v2:tool|m:<unpadded-base64url UTF8 message>|c:<unpadded-base64url UTF8 call>`
  - ordinal fallback: `v2:tool|m:<b64 message>|o:<invariant nonnegative ordinal>|n:<b64 normalized tool>`
- If Task `StableId` remains public/internal contract, its canonical shape is `v2:<b64 parent>.<b64 message>.<b64 call>`.
- New exports use v2 only. Legacy schema-1 v1 presentation-state import builds aliases from projected structural rows and applies only unique resolution; zero/multiple matches are dropped to default collapsed. The live candidate uses v2 for refresh, focus, and persistence.
- Update `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` `IsStableSubagentActivationKey` and every format-interpreting `StableId` consumer. Validate exact v2 three unpadded-base64url components, retain legacy v1 recognition only for existing persisted sample state, and promote accepted legacy state by writing canonical v2.
- Add focused sample tests for promotion, v2 + legacy Fixed Recent dedupe, malformed/ambiguous fail-closed behavior, and adjacent current scenarios. This is a caller migration, not sample orchestration.

## Implementation Phases

### Phase 1 — Map and lock current contracts

- Trace normalized tool parts, protocol state/part merge, snapshots, lifecycle binding, child events/activity, control projection, detail view items, AXAML, expansion persistence/focus, sample StableId consumers, diagnostics, and current tests.
- Record exact current callers before preview API edits and update all tightly coupled callers in one candidate.

### Phase 2 — Core facts, keys, authority, and sanitization

- Add ephemeral typed presentation facts and structural key/authority contracts.
- Add bounded Unicode-safe presentation primitives and v2 key codecs.
- Implement export/import stripping and compatibility alias rules.
- Add Core/snapshot/unit tests before Runtime acquisition.

### Phase 3 — Runtime canonical binding and presentation-fact intake

- Normalize allowlisted facts from canonical protocol sources with conflict/wrong-type omission.
- Produce one exact foreground binding model from same-workspace current `/children`, task-origin agent/background, structural keys, and tri-state `task_id` classification.
- Convert existing activity/events to task-keyed semantics and preserve privacy.

### Phase 4 — Runtime paginator, aggregate, scheduler, and immutable receipt

- Implement dedicated secure transport, bounded paginator, canonical aggregate, FIFO/coalescing scheduler, lifecycle cancellation/drain, generation/revision checks, and receipt freezing.
- Ensure callbacks are nonblocking and no network/parser work reaches the UI thread.

### Phase 5 — Controls canonical projection and visible row substitution

- Build one canonical exact task list per synchronization and use it for headers, secondary activity/summary, events, and navigation at top-level and nested projections.
- Add the pure known-tool presentation projection and current-slot `Auto,*,Auto` layout.
- Preserve raw expanded behavior, Todo detail, keyboard/pointer, focus, scroll, copy/open, and exact-only navigation.

### Phase 6 — Persistence/sample migration and snapshot fixture

- Emit v2 expansion/StableId shapes, import unique legacy aliases, and update every sample parser/dedupe/promotion caller.
- Add sanitized `control-tool-projection` fixture with known groups, active/completed/error/resumed Tasks, zero/one/many/long/unknown cases, and an expanded row at 900×700 and 360×700.

### Phase 7 — Docs, proof, freeze, and receipt

- Update current docs listed below, run all focused/broad/risk/artifact/headless proof, inspect screenshots and manifest sanitation, update ledgers, review complete diff/outgoing range, commit the task-scoped candidate, inspect post-hook state, and freeze without push/merge/cleanup.

## Test Matrix

### Tool presentation

- Every known id and all four literal statuses, including canceled→Error.
- Valid, missing, conflicting, malformed, 64 KiB boundary, depth-16 boundary, over-limit/depth fail closed, Unicode control/format stripping, text-element-safe 160/320/240 truncation, 319/320/321 body boundary, fixed-status reservation, zero/plural counts, unknown/plugin/shell generic grammar, and secret-like arbitrary payload non-enumeration.
- Typed facts survive normal in-memory Runtime→Controls flow but never JSON/direct snapshot; descriptor/part/state conflicts omit typed claims; current Todo list/detail/automation remains unchanged.

### Runtime/Core

- Exact/inferred/host authority and built-in network isolation.
- Cross-workspace/parent/agent/background/disagreement/ambiguity rejection.
- `task_id` unknown/absent/supplied/malformed/ambiguous/resumed cases; no old activity/totals for resume.
- Immutable prior receipt and no stale navigation after child reuse.
- Structural delimiter-collision regressions.
- Paginator boundaries 0/99/100/101/2000/2001; exact `before`; Link/cursor/cycle; redirect/final-origin/header capture; only 200 (reject 203/206/226); Content-Length/chunked/no-length/stream caps; canonical ordering; identical duplicate collapse; conflicting/missing ids fail.
- Scheduler 65th-key overflow, limiter concurrency, callback nonblocking, cancellation/disposal/drain.
- Ordinary child sentinel absent from exception, `LastError`, diagnostics, and snapshot.
- Imported Task: no fetch/summary/task events/navigation.

### Controls

- Canonical binder header/events/navigation for exact, inferred, and verified receipt at top-level and nested Working/compaction locations.
- Full-source-only and presentation-only refresh both repaint correctly.
- Expansion/focus carry-forward, no-steal, viewport anchoring, pointer/Enter/Space, tooltip/help/automation, raw detail equality, Todo regression, copy/open/navigation equality.
- Every status has visible non-clipped bounds at 360 DIP.

### Sample

- Canonical v2 parse/promotion, legacy v1 recognition, v2+legacy Fixed Recent dedupe, malformed/ambiguous fail closed, and adjacent activation-key tests.

## Selected-Artifact Proof

Using only the repo-selected current-RID custom sidecar and existing supported routes:

1. Fresh foreground Task → exact child → safe Glob child tool → child final → parent Completed must produce exact agent/current/final facts and a verified summary.
2. A resumed `task_id` call to the same child must not inherit old activity or totals.
3. Production paginator must exercise a test-owned selected-artifact session with more than 100 messages through supported routes and deterministic fake provider.
4. If the selected artifact cannot seed/exercise the required existing route/origin behavior, record validation `blocked` and stop. Do not weaken the claim, substitute fake transport as artifact proof, or edit upstream.

## Documentation Scope

Update behavior actually implemented in:

- `docs/reference/transcript-projection.md`
- `docs/reference/control-contract.md`
- `docs/reference/compatibility-versioning.md`
- `docs/architecture/current-state.md`
- `docs/playbooks/ui-snapshot-vision.md`
- accessibility acceptance wording if semantics changed
- snapshot/privacy/import-loss wording
- this plan and `plans/README.md`

Document preview API changes, ephemeral facts, `task_id` summary exclusion, import losses, v2 expansion/StableId keys and legacy unique-alias route, no upstream change, proof tiers, and manual status.

## Required Validation Commands

Run from the task worktree, with timeout guidance from `docs/playbooks/test-selection.md`:

```bash
dotnet build OpenCodeAvalonia.sln -m:1
# Focused Core/Runtime/Controls/Sample tests selected by exact implemented names
dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1
bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptRendering"
bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=TranscriptScroll"
bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=ControlRichSurface"
bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimePolling"
bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"
bash scripts/run-slow-tests-with-sidecar.sh
dotnet run --project tools/OpenCodeAvalonia.UiSnapshots -- --out .ui-snapshots --only control-tool-projection --sizes 900x700,360x700
git diff --check
```

- Rerun every observed failure by exact fully qualified test name after repair.
- Verify snapshot manifest dimensions/status/sanitation and inspect both PNGs; generated `.ui-snapshots/` outputs remain ignored and uncommitted.
- Manual Windows pointer/keyboard/focus/tooltip/copy/open/navigation/narrow smoke is `not run` unless separately authorized; do not launch GUI.

## Review Slots

| Slot | Scope | Owner/session | Status | Required disposition |
| --- | --- | --- | --- | --- |
| R1 | Cumulative Core/Runtime identity, paginator, scheduler, privacy, and lifecycle mechanism | Independent reviewer assigned by primary coordinator | Open | Findings or explicit no-finding review against frozen candidate |
| R2 | Cumulative Controls grammar, focus/scroll/layout/accessibility, snapshot, and sample migration | Independent reviewer assigned by primary coordinator | Open | Findings or explicit no-finding review against frozen candidate |
| R3 | Execution-owner complete-request/diff/proof gap check | `@executor-max` | Complete | Full mechanism/caller/test/docs review completed; owner repairs are incorporated and no unresolved in-scope owner finding remains. This is not independent review. |

This execution packet does not provide delegation. The execution owner completed R3 and leaves R1/R2 for the primary coordinator rather than self-certifying independent review.

### R3 Owner Gap-Check Evidence

The owner reviewed the complete Core → Runtime → Controls → SampleHost mechanism and all task files after proof. Repairs from that review include strict duplicate-safe origin/aggregate identity parsing, immediate message/part hard caps, normalized non-empty origin agents, immutable receipt preservation plus source-removal pruning, structural diagnostics keys, explicit scheduler coalescing/disposal tests, exact presentation boundaries, and SampleHost malformed-key rejection. No unresolved in-scope owner finding remains; R1/R2 are still independent-review gaps.

Observed implementation/proof failures were not hidden: receipt pruning initially removed a frozen receipt, one new malformed-key test accidentally used a valid v2 key, a control-character activity title initially joined tokens, and broad fast runs observed unrelated transient Avalonia-thread and provisional-alias timeout failures. The code/test defects were repaired, every named failure passed exact rerun, and the final full fast suite passed.

## Validation Ledger

| ID | Proof | Final-tree status | Evidence |
| --- | --- | --- | --- |
| V1 | Baseline/worktree preflight | passed | Fresh fetch; task worktree/branch at `474eb7e39236648008096b8181cd01831fa1eb04`; clean before plan write |
| V2 | Plan/index diff hygiene | passed | `git diff --check` and conflict scan passed before final ledger reconciliation; rerun after this update and before commit |
| V3 | Focused Core/Runtime/Controls/Sample tests | passed | Structural-key/snapshot, typed-fact/origin, paginator/aggregate/scheduler/receipt, tool grammar/focus/persistence, diagnostics, and SampleHost v2/legacy focused tests passed; exact repaired failures also passed |
| V4 | `dotnet build OpenCodeAvalonia.sln -m:1` | passed | Final product tree built with 0 warnings and 0 errors |
| V5 | Fast solution suite | passed | Final full run: 2,118 passed, 4 Windows-only skipped, 0 failed. Earlier unrelated headless-thread and provisional-alias timeout failures each passed exact rerun before this clean full pass |
| V6 | Five named focused risk groups | passed | TranscriptRendering 102; TranscriptScroll 18; ControlRichSurface 38; RuntimePolling 2; RuntimeSidecar 54; all 0 failed |
| V7 | All-slow sidecar-aware suite | passed | Runtime 16 plus Controls 19 = 35 passed, 0 failed |
| V8 | Selected-artifact fresh/resumed/>100-message proof | passed | Exact helper-driven final-tree run passed 1/1; fresh foreground Task + child Glob + 101 `noReply` messages exercised production pagination/receipt, and resumed `task_id` inherited no totals. No upstream change or fake-transport substitution |
| V9 | Headless `control-tool-projection` generation/manifest/sanitation | passed | Final-tree 900x700 and 360x700 entries are `captured`, exact dimensions, `open-state-observed`; manifest/gallery contain only relative sanitized fixture data |
| V10 | Owner visual inspection of both generated PNGs | passed | Executor inspected both local PNGs without an external vision service: literal statuses remain complete, body trims at 360 DIP, Task secondary lines remain subordinate, resumed row has no summary, expanded Bash raw fields/actions remain, and no extra disclosure/activity row appears |
| V11 | Manual Windows GUI smoke | not run | Operator-owned; no launch authorization |
| V12 | Final diff/outgoing-range/conflict/secret/gitlink review | passed | Complete task manifest/diff reviewed; no conflicts or real secret/private artifact; generated snapshots are ignored; `upstream/opencode` is clean at unchanged gitlink `41d309a55549038fe99669670735ffda34584d79`; local `origin/dev` is 13 commits ahead of the assigned base, with no task merge/push |
| V13 | Normal local task commit/post-hook clean state | passed | Provisional product candidate `09a5e526e4a685a8e3caad0afaf2a1943d216f1f` committed; commit hooks left the tree clean. This ledger-only closeout is additive and final post-hook identity belongs in the candidate receipt |

## Flat Done Ledger

- [x] Read repository `AGENTS.md` in full.
- [x] Loaded `worktree-flow`, `avalonia`, and `ui-precedent`; accepted the supplied current UI Affordance Precedent Brief.
- [x] Fetched `origin` and created one exclusive dynamic task worktree/branch from current `origin/dev`.
- [x] Verified worktree top-level, branch, cleanliness, and base identity.
- [x] Preserved Plan v6 outcome, acceptance IDs, grammar, typed-fact, identity, paginator, scheduler, privacy, focus, snapshot, sample, docs, proof, review, and blocker requirements in this active plan before code edits.
- [x] Update `plans/README.md` current routing.
- [x] Inspect complete current implementation/callers/tests and record the chosen coherent implementation shape.
- [x] Implement Core typed facts, structural keys, authorities, v2 codecs, and sanitization/import-export behavior.
- [x] Implement Runtime canonical exact binding, typed fact intake, task-keyed activity, secure acquisition/aggregation/scheduler, immutable receipts, privacy, and disposal.
- [x] Implement Controls canonical task list, known-tool/Task presentation, exact invalidation, layout, focus, automation, and preserved raw details/actions/navigation.
- [x] Migrate sample StableId consumers and legacy promotion/dedupe.
- [x] Add sanitized snapshot target and focused test matrix.
- [x] Update all required durable docs.
- [x] Run focused, build, fast, risk, all-slow, selected-artifact, and headless proof; inspect snapshots.
- [x] Reconcile validation and Manual Blocker ledgers.
- [x] Complete owner request/diff gap-check without claiming independent review.
- [x] Inspect status, complete task diff, conflicts, outgoing range, secrets/private artifacts, gitlinks, and generated/untracked files; staged-diff inspection follows task-only staging immediately before commit.
- [x] Create the normal task-scoped provisional product commit and inspect its post-hook clean state (`09a5e526e4a685a8e3caad0afaf2a1943d216f1f`).
- [ ] Freeze candidate and return receipt; do not push, merge, or clean the worktree.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| M1 | Manual Windows pointer/keyboard/focus/tooltip/copy/open/navigation/narrow smoke | Operator-authorized Windows GUI session and explicit acceptance checkpoint | Agent launch is expressly prohibited for this packet | None; automated/headless proof remains separately labeled and does not replace manual proof | User explicitly assigned this as operator-owned | Open / expected manual gap | Report `not run`; primary/operator may run after frozen candidate |
| M2 | Selected-current-RID route/origin and >100-message production paginator proof | Existing selected artifact must expose and permit deterministic exercise of required existing routes | Artifact capability required helper-driven live proof | None; fake transport/source tests remained supplemental and no upstream edit was used | User explicitly required fail-closed blocker reporting | Resolved | Exact final-tree helper run passed fresh/resumed/>100-message production-path proof |
| M3 | Independent cumulative review slots R1/R2 | Primary coordinator assigns independent read-only reviewers against frozen candidate | This executor packet has no delegation capability and cannot self-certify independent review | None | No acceptance of self-review as independent proof | Open | Return frozen candidate and exact owner evidence for coordinator review |

Manual blocker/bypass ledger: 2 open operator/coordinator-owned items and 1 resolved artifact item; no fallback has been used.

## Review-And-Repair Wave — 2026-07-13

- Packet intent: `REVIEW-AND-REPAIR`.
- Continuity preflight: passed in `/home/operator/source/repos/worktrees/tool-task-parity` on `ai/tool-task-parity`, clean at `204ff7188d206de5c72f897513cc336b72e7e1f3` before repair mutation.
- Cumulative review sessions: `session-id-0282`, `session-id-0281`, `session-id-0280`.
- Finding synthesis: G02 consolidates F-01/R1-06; G03 consolidates F-02/R2-01. G01 and G04-G22 remain materially distinct. All groups are accepted current P0/P1 scope; no human decision is pending. Selected TUI wording is exactly `1 toolcall` / `N toolcalls`.
- Current phase: G01-G22 repaired, owner proof complete, and additive repair commit `b342e52446b49f6adfdf471c539c01440ca1a1a8` clean after hooks; this section is the final ledger closeout and freeze/receipt occurs outside the committed plan.

| Group | Canonical finding | Initial disposition | Required proof |
| --- | --- | --- | --- |
| G01 | Managed child-request lease liveness | fixed; owner proof passed | queued and between-page lease-stop tests; RuntimeSidecar and artifact proof |
| G02 | UI-thread parsing/canonicalization | fixed; owner proof passed | dispatcher-affinity instrumentation for imported fallback, task metadata, apply-patch |
| G03 | Canonical `filePath` | fixed; owner proof passed | Runtime/fallback/snapshot representative payload tests |
| G04 | Canonical child-event order/owner/container | fixed; owner proof passed | reorder/foreign-owner/alias/container tests |
| G05 | Malformed duplicate child origin | fixed; owner proof passed | valid+malformed/conflicting/absent row-order tests across authority consumers |
| G06 | Global callback bounded/enqueue-only | fixed; owner proof passed | blocked-lock sibling-delivery and oversized-enumeration tests |
| G07 | Scheduler revision/ABA/deadline | fixed; owner proof passed | identical, changed trailing deadline, and A→B→A tests |
| G08 | Aggregate call identity | fixed; owner proof passed | missing/conflicting/repeated/matching `callID` tests |
| G09 | Remaining structural identities | fixed; owner proof passed | Core/activity/menu/Zellij delimiter-collision tests and caller audit |
| G10 | Child ids in diagnostics | fixed; owner proof passed | runtime/control diagnostic sentinel exclusion tests |
| G11 | Todo header grammar | fixed; owner proof passed | zero/one/many complete, automation, narrow snapshot |
| G12 | Stale control-contract wording | fixed; owner proof passed | direct docs review and stale-wording scan |
| G13 | Agent provenance tri-state | fixed; owner proof passed | absent/valid/malformed/conflicting/equivalent tests |
| G14 | Revert visibility invalidation | fixed; owner proof passed | direct action, session-info event, full refresh, in-flight gate, redo tests |
| G15 | Verified receipt minimization | fixed; owner proof passed | child sentinel exclusion from lifecycle/events/diagnostics/snapshot |
| G16 | Receipt revision enforcement | fixed; owner proof passed | child/origin/revision replacement and stale-navigation tests |
| G17 | Teardown races | fixed; owner proof passed | deterministic CTS/client creation/disposal race tests |
| G18 | Transfer encoding | fixed; owner proof passed | ordinary chunked/no-length acceptance and transformed/ambiguous rejection tests |
| G19 | Nested expansion persistence | fixed; owner proof passed | recursive refresh/focus/viewport/export-import tests |
| G20 | Lazy compaction Task navigation | fixed; owner proof passed | immediate archive expansion navigation including nested Working/recall |
| G21 | Exact Todo tool id | fixed; owner proof passed | top/nested alias/plugin generic behavior tests |
| G22 | Exact Task count wording | fixed; owner proof passed | active/final unit, control, and snapshot proof |

### Review Repair Done Ledger

- [x] Verify continuity, ownership, clean state, branch, and starting candidate tip.
- [x] Read current repository authority, active Plan v6, and required Avalonia/worktree/UI-precedent guidance.
- [x] Record reviewer sessions, synthesis, accepted G01-G22 scope, and proof obligations.
- [x] Repair G01-G22 and audit affected siblings/callers.
- [x] Update durable architecture/reference truth for repaired behavior.
- [x] Run focused proof for every group and every observed failure.
- [x] Run solution build, canonical fast suite, five required risk groups, complete all-slow, exact selected-artifact/liveness proof, and final snapshots.
- [x] Inspect final source/diff/docs/conflicts/secrets/outgoing range/submodule/generated artifacts.
- [x] Commit additive repair candidate and inspect its post-hook state (`b342e52446b49f6adfdf471c539c01440ca1a1a8`).
- [ ] Freeze the final ledger-closeout tip and return a new complete receipt; do not push, merge, or clean the worktree.

### Review Repair Validation Evidence

- Focused repaired mechanisms: passed. Final focused hardening rerun covered global subscriber isolation/disposal, tokenized task diagnostics, global delivery timing, scheduler ABA/teardown, and structural projection diagnostics; earlier complete focused sets passed child acquisition 47/47, fact parsing 18/18, and Runtime session 364/364.
- Solution build: passed with 0 warnings and 0 errors.
- Canonical fast solution suite: passed on the final source tree with 2,149 passed, 4 Windows-only skipped, and 0 failed. Earlier broad runs exposed stale async/structural-key assertions, one scheduler reflection assertion, and unrelated headless/process flakes; repaired exact tests passed and the final cumulative run was clean.
- Required risk groups: passed — `TranscriptRendering` 103/103, `TranscriptScroll` 18/18, `ControlRichSurface` 38/38, `RuntimePolling` 2/2, and final `RuntimeSidecar` 54/54. The staged-context sidecar smoke initially exposed a contradictory one-step fixture for two asserted prompts; the fixture now permits two build steps, its exact rerun passed, and the full group then passed.
- Complete sidecar-aware slow suite: passed — Runtime 16/16 plus Controls 19/19.
- Selected current-RID artifact Task proof: passed 1/1 through the helper; fresh exact foreground Task, child Glob activity, 101 appended messages, complete pagination/receipt, and resumed `task_id` exclusion all used the selected runnable artifact.
- Headless `control-tool-projection` snapshots: generation passed at `900x700` and `360x700`; manifest entries are `captured`, exact-size, and `open-state-observed`. Owner visual inspection passed for literal statuses, narrow trimming, subordinate active/final Task lines, exact `toolcall(s)` grammar, resumed no-summary behavior, expanded raw Bash details/actions, and absence of a standalone activity row. Generated files remain ignored/transient.
- Manual Windows GUI smoke: not run; operator-owned and no launch authorization was provided.
- Final pre-commit review: passed. The 35-file additive repair manifest contains only intended source/tests/docs/plan changes; no additions/deletions/renames/mode changes, unresolved conflicts, secret-shaped added lines, real private artifacts, or gitlink changes were found. `upstream/opencode` is clean at `41d309a55549038fe99669670735ffda34584d79`; snapshots/build outputs are ignored. `origin/dev...HEAD` is intentionally divergent at 13 upstream-only and 2 existing task-only commits from merge base `474eb7e39236648008096b8181cd01831fa1eb04`; no push/merge/rebase is authorized.
- Additive repair commit: passed. Commit `b342e52446b49f6adfdf471c539c01440ca1a1a8` has tree `c064d1c5b5f716ab35217b67ed1ae65826fa6396`; hooks left the worktree clean. This ledger-only closeout is additive, and its final post-hook identity belongs in the candidate receipt.

### Review Repair Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Current status | Bypass | Next honest action |
| --- | --- | --- | --- | --- |
| RR-M1 | Manual Windows pointer/keyboard/focus/tooltip/copy/open/navigation smoke | not run / operator-owned | none; automated/headless proof is separate | report `not run`; do not launch GUI |
| RR-M2 | Current-RID selected sidecar and managed lease proof | resolved | none; fake transports remain supplemental | final `Risk=RuntimeSidecar` passed 54/54 and exact fresh/resumed/>100-message proof passed 1/1 |
| RR-M3 | New cumulative independent review after architecture repairs | coordinator-owned after repair receipt | none | return frozen candidate suitable for fresh cumulative review |

## Successor Review-And-Repair Wave — H01-H10

- Authorized owner task ID: `TTC-PARITY-H-REPAIR-2026-07-13`.
- Continuity preflight: passed in `/home/operator/source/repos/worktrees/tool-task-parity` on `ai/tool-task-parity`, clean at tip `d957ae52bb311af6e59c4a846d41449535179d64`, tree `bc8c6621356aafe90f0808f6d6ec09e70672b9fc`; no Git lock was present and the prior owner was user-declared terminal.
- Accepted cumulative reviewers: comprehensive `session-id-0282`, runtime `session-id-0281`, UI `session-id-0280`.
- Mapping: comprehensive F01-F06 → H01-H06; runtime RR01-RR03 → H07/H08/H04; UI RR2-01..05 → H02/H01/H09/H10/H02. No P0 finding and no human decision remains.

| Group | Repair disposition | Focused owner proof |
| --- | --- | --- |
| H01 | verified by authorized owner proof | shared trim+invariant-lower canonical predicate; exact Todo-only fallback; whitespace Task/ApplyPatch paths |
| H02 | verified by authorized owner proof | `FilePath` in recursive render fingerprints; Read/Write/Edit snapshot fixture and semantic preflight |
| H03 | verified by authorized owner proof | activity source/order and lifecycle/provenance fingerprints; duplicate no-op; lifecycle observation timestamp exception retained |
| H04 | verified by authorized owner proof | blank-child verified receipts retained in public lifecycle property/event, projected non-navigably, and diagnosed as valid receipts |
| H05 | verified by authorized owner proof | removable FIFO queue nodes and bounded semaphore cancellation/re-add/reset behavior |
| H06 | verified by authorized owner proof | injected `TimeProvider` monotonic timestamp/timer budget covering queue and slow-lane wait |
| H07 | verified by authorized owner proof | absent/valid/malformed input-agent provenance from parser through Runtime/Controls; malformed rows issue no child request |
| H08 | verified by authorized owner proof | exactly one structural-key origin candidate with requested-child equality at preflight and postflight |
| H09 | verified by authorized owner proof | Read/Edit/WebSearch adjunct gating in Runtime/import fallback and Controls presentation |
| H10 | verified by authorized owner proof | single classification reconciliation; lifecycle/source disagreement fails closed; effective result drives task projection/activity/events |

### H-Wave Done Ledger

- [x] Verify successor ownership, exact clean starting tip/tree, branch/worktree, and absence of Git locks before mutation.
- [x] Re-read repository authority and load worktree/Avalonia/UI-precedent guidance; re-accept the existing current UI Affordance Precedent Brief.
- [x] Repair H01-H10 mechanisms and audit coupled Runtime/Core/Controls/snapshot/diagnostic siblings.
- [x] Add focused deterministic H01-H10 tests and repair every focused failure encountered so far.
- [x] Update durable transcript/control/current-state truth.
- [x] Run final build, canonical fast suite, five risk groups, all-slow, selected-artifact proof, and final snapshot proof.
- [x] Complete final diff/conflict/secret/gitlink/stale/outgoing review and reconcile this ledger.
- [x] Create additive task-scoped repair commit and inspect post-hook clean state (`2525f29015269bda2d90486dd2dc98be92847533`, product tree `6f57f289541689b511d0597e4d70033fdafe296a`).
- [x] Commit this docs-only ledger closeout and inspect final post-hook state; the resulting commit/tree identity is recorded in the receipt, then freeze without push/merge/cleanup.

### H-Wave Manual Blocker And Bypass Ledger

| Item | Requirement | Status | Bypass | Next honest action |
| --- | --- | --- | --- | --- |
| H-M1 | Manual Windows pointer/keyboard/focus/tooltip/copy/open/navigation/narrow smoke | not run / operator-owned | none | report `not run`; do not launch GUI |
| H-M2 | Selected current-RID live route proof | resolved | none; fake transports remain supplemental | exact helper test passed fresh/resumed/>100 production pagination and receipt proof |
| H-M3 | Independent finding authority | resolved for assigned H01-H10 input | none | preserve reviewer IDs and return repaired candidate for coordinator acceptance/re-review |
### H-Wave Validation Evidence

- Focused H01-H10 proof: passed. Runtime fact parsing passed 20/20; child acquisition/scheduler/origin passed 54/54; tool presentation passed 37/37; focused Controls/API/FilePath/receipt/provenance/classification tests passed; Task Truth blank-child receipt diagnostics passed 1/1. Earlier focused runs exposed one presentation test that still bypassed the new canonical provenance binder, three scheduler fixtures that still supplied duplicate structural origins, one test-only inaccessible fake-session setter, and two new Controls fixtures with subscription/working-row setup errors. Those test defects were corrected; the changed trailing-deadline fixture received an additional exact rerun, and every affected focused set then passed cleanly.
- Solution build: passed with 0 warnings and 0 errors on the final product source tree.
- Canonical fast suite: passed on final product source tree with Core 34, Runtime 1,171 plus 4 Windows-only skips, Controls 536, DebugHost 85, Zellij SampleHost 325, and LSP Broker 13; total 2,164 passed, 4 skipped, 0 failed. An earlier run observed the unrelated `WslProcessRunnerKillsSpawnedProcessOnCallerCancellation` empty-PID process flake; its exact rerun passed and the final cumulative run was clean.
- Required risk groups: passed — TranscriptRendering 104/104, TranscriptScroll 18/18, ControlRichSurface 38/38, RuntimePolling 2/2, RuntimeSidecar 54/54.
- Complete all-slow helper suite: passed — Runtime 16/16 and Controls 19/19.
- Selected current-RID artifact proof: passed 1/1 through the helper for fresh foreground Task, child Glob, 101 appended messages, pagination/verified receipt, and resumed `task_id` exclusion. No upstream mutation or fake-transport substitution was used.
- Headless `control-tool-projection`: passed at 900x700 and 360x700. Semantic preflight proved Read/Write/Edit path text and bounded long Edit text before capture; manifest entries are captured/exact-size/open-state-observed and gallery paths are relative/sanitized. Owner inspection found complete literal statuses, narrow body trimming, active/final Task secondary lines, resumed no-summary behavior, expanded Bash raw input/output/actions, and visible representative Read/Write/Edit rows. Ignored outputs remain uncommitted.
- Manual Windows GUI smoke: not run; operator-owned and no GUI launch was authorized.

- Final repair diff/outgoing review: passed. The 27-file H-wave commit has 2 additions and 25 modifications, no deletions/renames/mode changes/symlinks/gitlinks, no unresolved conflicts, no secret-shaped added lines or private artifacts, and no change to `upstream/opencode` (`41d309a55549038fe99669670735ffda34584d79`). Ignored snapshot/build/artifact outputs remain uncommitted. `origin/dev...HEAD` remains intentionally divergent from merge base `474eb7e39236648008096b8181cd01831fa1eb04`; no merge/rebase/push is authorized.
- Additive H-wave repair commit: passed. Commit `2525f29015269bda2d90486dd2dc98be92847533` has product tree `6f57f289541689b511d0597e4d70033fdafe296a`; hooks left the worktree clean. This final ledger mutation is docs-only and does not stale product proof.

## J-Wave Accepted Review Repair (2026-07-13)

- Packet intent: REVIEW-AND-REPAIR for accepted J01-J04 findings.
- Continuity preflight: passed in `/home/operator/source/repos/worktrees/tool-task-parity` on `ai/tool-task-parity`, clean at tip `2ac17358822760600cf7cb6577df26a4fc64f385`, tree `a13fcd2258bbacf4134d45d1adb8f237a44df2e8`; no Git lock or competing registered worktree was present.
- Accepted reviewers: comprehensive `session-id-0282`, runtime `session-id-0281`, UI `session-id-0280`.

| Finding | Repair disposition | Focused owner proof |
| --- | --- | --- |
| J01 | verified by authorized owner proof | deadline timer disposal now awaits queued callback drain before CTS disposal; deterministic late-callback fake proves no disposed-CTS cancellation and no worker fault |
| J02 | verified by authorized owner proof | production `SessionBoundTasks` and Task Truth diagnostics consume one source index and eligibility evaluator; exact/receipt authority, duplicate source, provenance, background, status, child binding, and classification rejection reasons are covered |
| J03 | verified by authorized owner proof | descriptor-free `patch` no longer receives patch-progress specialization; canonical `apply_patch` and explicit host descriptors remain authorized |
| J04 | verified by authorized owner proof | shared Core single-line normalization drives Controls bounded text, task-agent normalization, and live/imported WebSearch queries; empty/whitespace/control/format-only queries omit provider facts |

### J-Wave Done Ledger

- [x] Verify exact clean starting tip/tree, branch/worktree, exclusive ownership, and absence of Git locks before mutation.
- [x] Re-read repository authority and load worktree/Avalonia/UI-precedent guidance; no new visible affordance was introduced.
- [x] Repair J01-J04 mechanisms and audit coupled Runtime/Core/Controls/import/diagnostic siblings.
- [x] Add deterministic J01-J04 regression tests and repair encountered focused failures.
- [x] Update current-state, control-contract, and transcript-projection truth.
- [x] Run final build, focused proof, canonical fast suite, five risk groups, all-slow, and selected-artifact proof.
- [x] Decide snapshot applicability: no visible fixture/output changed, so regeneration is not applicable.
- [x] Complete final diff/conflict/secret/gitlink/stale/outgoing review and reconcile this ledger.
- [x] Create additive task-scoped repair commit and inspect post-hook state (`16aa4d9086be0ccc6523c1199afadd530ea6120d`, product tree `048e1d215fa537a7c1f89ff1cb7715c36b6b537e`); commit this docs-only closeout next, then freeze without push/merge/cleanup.

### J-Wave Manual Blocker And Bypass Ledger

| Item | Requirement | Status | Bypass | Next honest action |
| --- | --- | --- | --- | --- |
| J-M1 | Manual Windows pointer/keyboard/focus/tooltip/copy/open/navigation/narrow smoke | not run / operator-owned | none | report `not run`; no GUI launch was authorized |
| J-M2 | Selected current-RID live Task route/pagination proof | resolved | none; fake transports remained supplemental | exact helper test passed 1/1 against the selected runnable artifact |
| J-M3 | Independent acceptance/re-review | coordinator-owned | none | return committed candidate receipt for coordinator review |

### J-Wave Validation Evidence

- Focused J01-J04 proof: passed on the final product source tree. Runtime timer/query tests passed 5/5; Controls eligibility/patch/receipt/duplicate tests passed 4/4; Task Truth diagnostics passed 3/3. The streaming coordinator synchronization repair discovered during the fast suite passed its exact test 1/1 and complete coordinator group 8/8.
- Solution build: passed with 0 warnings and 0 errors.
- Canonical fast suite: passed on the final product source tree with Core 34, Runtime 1,176 plus 4 Windows-only skips, Controls 537, DebugHost 86, Zellij SampleHost 325, and LSP Broker 13; total 2,171 passed, 4 skipped, 0 failed. Earlier broad runs exposed two unrelated headless/sample timing flakes that passed exact reruns and a streaming coordinator test that waited for renderer idleness rather than notification completion; the latter exact rerun reproduced, its test synchronization was repaired without product behavior change, and the final cumulative run was clean.
- Required risk groups: passed on the final tree — TranscriptRendering 104/104, TranscriptScroll 18/18, ControlRichSurface 38/38, RuntimePolling 2/2, RuntimeSidecar 54/54.
- Complete all-slow helper suite: passed on the final tree — Runtime 16/16 and Controls 19/19.
- Selected current-RID artifact Task proof: passed 1/1 on the final tree for fresh exact foreground Task, child activity, 101 appended messages, complete pagination/verified receipt, and resumed `task_id` exclusion. No upstream mutation or fake-transport substitution was used.
- UI snapshots: not applicable. The snapshot fixture uses canonical `apply_patch`, whose visible output remains unchanged; no fixture uses the removed descriptor-free `patch` alias and no AXAML/layout/chrome changed.
- Manual Windows GUI smoke: not run; operator-owned and no GUI launch was authorized.

- Final J-wave repair diff/outgoing review: passed. The 19-file product commit has 2 additions and 17 modifications, no deletions/renames/mode changes/symlinks/gitlinks, no unresolved conflicts, no secret-shaped added lines or private artifacts, and no change to `upstream/opencode` (`41d309a55549038fe99669670735ffda34584d79`). Ignored build/sidecar outputs remain uncommitted. `origin/dev...HEAD` remains intentionally divergent from merge base `474eb7e39236648008096b8181cd01831fa1eb04`; no merge/rebase/push is authorized.
- Additive J-wave repair commit: passed. Commit `16aa4d9086be0ccc6523c1199afadd530ea6120d` has product tree `048e1d215fa537a7c1f89ff1cb7715c36b6b537e`; hooks left the worktree clean. This final ledger mutation is docs-only and does not stale product proof.

## K-Wave Final Runtime Review Repair (2026-07-13)

- Packet intent: REVIEW-AND-REPAIR for accepted K01-K02 findings from runtime reviewer `session-id-0281`.
- Continuity preflight: passed in `/home/operator/source/repos/worktrees/tool-task-parity` on `ai/tool-task-parity`, clean at tip `a7abea538f0b84b3296c6e1ab1ba00770bb028cd`, tree `5fe63a44ce599d33c78fb7213a242bbbc1e8bfb5`; no Git lock or competing registered worktree was present.
- Preservation fence: independently verified J01 timer and J02/J03 projection/patch behavior remain constraints and receive focused regression reruns.

| Finding | Repair target | Status |
| --- | --- | --- |
| K01 | bounded source work and normalized/capped typed presentation strings before Controls consumption | verified by authorized owner proof |
| K02 | field-specific normalized-equivalent WebSearch query/provider duplicate merge | verified by authorized owner proof |

### K-Wave Done Ledger

- [x] Verify exact clean starting tip/tree, branch/worktree, exclusive ownership, and absence of Git locks.
- [x] Re-read repository authority and preserve independently verified J01-J03 mechanisms.
- [x] Repair K01-K02 across Core model boundary, live Runtime parsing, imported fallback, and defensive Controls consumption.
- [x] Add oversized live/imported/host facts and normalized-equivalent duplicate tests.
- [x] Update durable source-budget and field-normalization contract docs.
- [x] Run focused K01-K02 plus J01-J04 preservation proof.
- [x] Run build, canonical fast suite, matching risk groups, all-slow, and selected-artifact proof.
- [x] Complete snapshot applicability and final hygiene/outgoing review.
- [x] Commit product/tests/docs (`134f0fd48b5208d1f08ac79ecc2554f66fd29cd3`, product tree `b0f915d24ff036dc6635611e3839e07cc0abc79d`); commit this docs-only final ledger next, then freeze clean without push/merge/rebase/cleanup.

### K-Wave Manual Blocker And Bypass Ledger

| Item | Requirement | Status | Bypass | Next honest action |
| --- | --- | --- | --- | --- |
| K-M1 | Manual Windows UI smoke | not run / operator-owned | none | report `not run`; no GUI launch is authorized |
| K-M2 | Selected current-RID live Runtime parsing proof | resolved | none; fake transports remained supplemental | exact selected-artifact Task proof passed 1/1 |
| K-M3 | Coordinator acceptance/re-review | coordinator-owned | none | return committed frozen candidate receipt |

### K-Wave Validation Evidence

- Focused K01-K02 and J01-J04 preservation proof: passed. Core host-boundary proof passed 1/1; Runtime typed-fact/duplicate/timer proof passed 27/27 in the broad focused group and 7/7 in the final exact set; Controls presentation/eligibility/patch/receipt proof passed 43/43 in the broad focused group and 4/4 in the final exact set; Task Truth preservation passed 3/3. The first K02 fixture run failed because test JSON contained literal control characters; the fixture was corrected to JSON escapes and the implementation then passed without repair.
- Solution build: passed with 0 warnings and 0 errors.
- Canonical fast suite: passed on the final product/test tree with Core 35, Runtime 1,178 plus 4 Windows-only skips, Controls 539, DebugHost 86, Zellij SampleHost 325, and LSP Broker 13; total 2,176 passed, 4 skipped, 0 failed. Earlier broad runs observed unrelated headless SampleHost and autosave timeout flakes; both exact reruns passed and the final cumulative run was clean.
- Matching risk groups: passed — TranscriptRendering 104/104, ControlRichSurface 38/38, RuntimeSidecar 54/54. The first RuntimeSidecar run had one unrelated provider-request timeout; its exact rerun passed 1/1 and the full group rerun passed cleanly.
- Complete all-slow helper suite: passed — Runtime 16/16 and Controls 19/19.
- Selected current-RID artifact Task proof: passed 1/1 for fresh exact foreground Task, child activity, 101 appended messages, complete pagination/verified receipt, and resumed `task_id` exclusion. No upstream mutation or fake-transport substitution was used.
- UI snapshots: not applicable. Normal-value visual output and the existing `control-tool-projection` fixture are unchanged; K01 preserves the prior 160-element rendering and K02 changes only whether semantically equivalent Runtime sources publish the already-covered canonical WebSearch presentation.
- Manual Windows GUI smoke: not run; operator-owned and no GUI launch was authorized.

- Final K-wave diff/outgoing review: passed. The 11-file product commit has 11 modifications, no additions/deletions/renames/mode changes/symlinks/gitlinks, no unresolved conflicts, no secret-shaped added lines or private artifacts, and no change to `upstream/opencode` (`41d309a55549038fe99669670735ffda34584d79`). Ignored build/sidecar outputs remain uncommitted. `origin/dev...HEAD` remains intentionally divergent from merge base `474eb7e39236648008096b8181cd01831fa1eb04`; no merge/rebase/push is authorized.
- Additive K-wave repair commit: passed. Commit `134f0fd48b5208d1f08ac79ecc2554f66fd29cd3` has product tree `b0f915d24ff036dc6635611e3839e07cc0abc79d`; hooks left the worktree clean. This final ledger mutation is docs-only and does not stale product proof.

## L-Wave Final K02 Review Repair (2026-07-13)

- Packet intent: REVIEW-AND-REPAIR for accepted L01-L02 findings from runtime reviewer `session-id-0281`.
- Continuity preflight: passed in `/home/operator/source/repos/worktrees/tool-task-parity` on `ai/tool-task-parity`, clean at tip `e065e0a76618b7f8f82a14880e1264a20b7f6d6f`, tree `feae721d7d3bf9a90e8683d55c85c37b3017ecff`; no Git lock or competing registered worktree was present.
- Preservation fence: targeted-clean K01 and J01-J03 remain constraints and receive focused regression reruns.

| Finding | Repair target | Status |
| --- | --- | --- |
| L01 | compare complete normalized query values before 160-element display truncation; incomplete source-budget comparisons fail closed | verified by authorized owner proof |
| L02 | live/imported WebSearch provider is canonical `provider` only; `engine`/`service` presence cannot authorize provider | verified by authorized owner proof |

### L-Wave Done Ledger

- [x] Verify exact clean starting tip/tree, branch/worktree, exclusive ownership, and absence of Git locks.
- [x] Re-read repository authority and preserve targeted-clean K01/J01-J03 mechanisms.
- [x] Separate finite complete-comparison normalization from bounded display storage.
- [x] Remove provider aliases and fail closed on sole/mixed/cross-source alias presence.
- [x] Add L01/L02 boundary, conflict, equivalence, alias, and single-source oversized tests.
- [x] Update durable comparison/provider semantics.
- [x] Run focused L/K/J preservation proof, build, fast, matching risks, all-slow, and selected artifact.
- [x] Complete snapshot applicability and final hygiene/outgoing review.
- [x] Commit product/tests/docs (`93ffd89d62905a01f24976e03eba6e86a7949b45`, product tree `e1f6fc209948e2c826938ee89d541ba4b26c85eb`); commit this docs-only final ledger next, then freeze clean without push/merge/rebase/cleanup.

### L-Wave Manual Blocker And Bypass Ledger

| Item | Requirement | Status | Bypass | Next honest action |
| --- | --- | --- | --- | --- |
| L-M1 | Manual Windows UI smoke | not run / operator-owned | none | report `not run`; no GUI launch is authorized |
| L-M2 | Selected current-RID live Runtime proof | resolved | none; fake transports remained supplemental | exact selected-artifact Task proof passed 1/1 |
| L-M3 | Coordinator acceptance/re-review | coordinator-owned | none | return committed frozen candidate receipt |

### L-Wave Validation Evidence

- Focused L01-L02 and K/J preservation proof: passed. Core comparison/model proof passed 2/2; Runtime presentation/query/provider/timer proof passed 29/29; Controls presentation/eligibility/patch/receipt proof passed 43/43; Task Truth preservation passed 3/3.
- Solution build: passed with 0 warnings and 0 errors.
- Canonical fast suite: passed on the final product/test tree with Core 36, Runtime 1,180 plus 4 Windows-only skips, Controls 539, DebugHost 86, Zellij SampleHost 325, and LSP Broker 13; total 2,179 passed, 4 skipped, 0 failed. The first broad run observed one unrelated headless SampleHost dispatcher-ownership flake; its exact rerun passed and the final cumulative run was clean.
- Matching risk groups: passed — TranscriptRendering 104/104, ControlRichSurface 38/38, RuntimeSidecar 54/54.
- Complete all-slow helper suite: passed — Runtime 16/16 and Controls 19/19.
- Selected current-RID artifact Task proof: passed 1/1 for fresh exact foreground Task, child activity, 101 appended messages, complete pagination/verified receipt, and resumed `task_id` exclusion. No upstream mutation or fake-transport substitution was used.
- UI snapshots: not applicable. Normal-value visual output and existing snapshot fixtures are unchanged; L01 changes only duplicate authority before the existing 160-element presentation, and L02 removes unsupported provider metadata aliases.
- Manual Windows GUI smoke: not run; operator-owned and no GUI launch was authorized.

- Final L-wave diff/outgoing review: passed. The 9-file repair candidate has 9 modifications, no additions/deletions/renames/mode changes/symlinks/gitlinks, no unresolved conflicts, no secret-shaped content or private artifacts, and no change to `upstream/opencode` (`41d309a55549038fe99669670735ffda34584d79`). Tracked and untracked task state contains only the 9 intended files; ignored validation/build/sidecar outputs remain ephemeral and uncommitted. `origin/dev...HEAD` remains intentionally divergent from merge base `474eb7e39236648008096b8181cd01831fa1eb04`; no merge/rebase/push is authorized.
- Additive L-wave repair commit: passed. Commit `93ffd89d62905a01f24976e03eba6e86a7949b45` has product tree `e1f6fc209948e2c826938ee89d541ba4b26c85eb`; hooks left the worktree clean. This final ledger mutation is docs-only and does not stale product proof.
