# Dump MCP — Path Access and Concurrent Session Correction

**Status: Plan v1 — completed and accepted for the requested correction.**
Deployed code `260acef79` passed core actual-MCP checks and the fresh operator-native
session/Unicode suite. Actual MCP also opened the new Unicode-named fixture path.
Native expiry was exercised with the explicit test-only five-second lease; controlled
clock tests cover the production 900-second policy, which live status confirms.
No implementation/acceptance blocker remains. Local closeout was subsequently
authorized as recorded below; Internet publication remains outside this task.

## Requested Outcome

The operator starts `Start-DumpMcp.cmd` once, without a dump argument. An agent sends
an existing Windows dump path through MCP and receives a session ID. Independent
agents can use independent debugger sessions, including the same dump. Explicit
close and 15-minute idle caching/refresh distinguish preserved debugger state from
a reopened dump. Repository-local registration and generic command text remain.
Normal use requires no import, copied inbox bundle, per-dump restart, manifest,
manual debugger commands, or output relay by the operator.

This is the sole active plan for that correction. The completed
`2026-07-16-windows-dump-analysis-mcp-plan.md` remains historical acceptance evidence;
its inbox-only/single-session/absolute-lifetime restrictions do not override the
user's newly explicit requirements. Do not revive typed inspection catalogues,
private tool installers, a custom debugger engine, or Unicode reconstruction.

## Workspace and Authority

- Retained worktree: `$HOME/source/repos/worktrees/OpenCodeAvalonia-dump-mcp-probe`.
- Branch: `ai/dump-mcp-probe`; clean starting tip: `5f4f03c8eea1020dcd0afe1581bdb17e0e76d9ac`.
- Planning handoff `870120361` changed only this plan. Current implementation is
  authorized by the later `doit` prompt; no external profile changes, Windows
  interop, integration, publication or worktree cleanup are authorized.
- The repository requires a durable plan and focused independent boundary review
  for this filesystem/session-ownership change. No max-confidence review requested.
- Build remains confined to the non-product tool, matching tests, its launcher and
  affected operating docs/AGENTS exception. Preserve endpoint/token, repository
  registration, existing settings, dumps, old results and installed CDB/SOS.
- No global registration, arbitrary filesystem browser/read API, live capture,
  shell/host administration, native-engine rewrite, installer, per-command result
  framing or unrelated product/upstream work. The agent must know the dump path
  from its task context; path discovery is not silently added to this correction.

## Current Mechanism and Required Change

`DumpTools` currently accepts a discovered inbox ID; `DumpInbox` verifies the
manifest/file identity and holds a read lease. `JobService` has one `activeId`,
input gate and cancellation source, and applies the 600-second whole-run timer.
`AnalyzerRunner` already owns each worker/process/output invocation locally;
`OwnedWorker`/`WindowsJob` contain and reap it. `StoredResult` already supplies
independent immutable-ID output pages and retained receipts. Reuse those real
process/output boundaries rather than replacing the debugger.

Current controlled consumers: `UnicodeSmoke`/`KnownValueFixture`, job/inbox/import,
HTTP schema, process and retention tests, startup/configuration and the playbook.
The existing job tests explicitly assert the obsolete single-admission rule and
absolute timeout. Update these reached consumers, not just the MCP tool signatures.

## MCP Contract

Cleanly replace the selection/session API; no old dump-ID overload or tool aliases.
Keep **session identity separate from analyzer-run/output identity**:

| Tool | Required behavior |
| --- | --- |
| `open_dump(path, name?)` | Accept an existing Windows-local dump path; create a new independent session and return server-generated `sessionId` plus its `jobId` for output. Optional name is a display label, never an overwrite/ownership key. Same path/name may have independent sessions. |
| `send_command(sessionId, text)` | Forward text plus Enter to that active session, serializing its writes only. Preserve raw/multiline behavior; acknowledge writing, not command success or completion. Cached sessions return an explicit inactive/refresh-required result, never silently reopen or replay. |
| `read_output(jobId, cursor?)` | Keep the existing per-run paging contract, including old retained results. Reading the current live run renews its session's activity lease; reading older/closed results does not. |
| `refresh_session(sessionId)` | Return `preserved` and the same `jobId` only while the same analyzer survives. For a cached session, reacquire the unchanged source and start a new run: same `sessionId`, new `jobId`, `reopened`, debugger state lost. Never replay commands. |
| `list_sessions(cursor?)` | Page bounded session ID/name/state/current-run metadata for active and cached sessions. Reuse the existing discovery-page budget so configured session capacity cannot overflow the client envelope. Do not expose dump content, command transcripts or unbounded path lists. |
| `close_dump(sessionId)` | Terminate/reap only that session's analyzer, then forget its cached path/reference. Also closes an already cached session. Retained output and original files are untouched. |
| `forget_result(jobId)` | Preserve existing explicit completed-output disposal. It neither closes a live session nor deletes a dump; forgetting a cached session's old output does not invalidate its remembered file identity. |
| `server_status()` | Preserve readiness/limits/retained-result reporting; report concurrent session capacity rather than a singleton busy gate. Runtime observations belong to their runs, not a misleading last-writer global target. |

Remove `list_dumps`: the path supplied by the agent replaces discovery/import IDs.
`open_dump`/`refresh_session` report admission/start, not semantic target readiness.
Retained `jobId` output/cursors must never be redirected to a replacement run.
Session IDs are trusted-user handles, not separate authenticated tenants. No new
bulk-close tool is needed; operator server shutdown still terminates all owned runs.

## Direct File Boundary

- Resolve a fully qualified Windows-local path on Windows, in the server user's
  account. No inbox/root allowlist, copy, manifest, source-directory private-ACL
  requirement, dump-size limit or extension/runtime guess in the bridge. CDB owns
  format support; OS permissions and normal file errors remain visible failures.
- Validate an ordinary readable file, hold a read-sharing lease denying writes
  and deletion for the active run, and record its existing Windows file identity.
  Two read leases on the same dump must work concurrently. Never modify the source.
- Resolve local link/junction aliases through the opened file's final local path
  before passing it to CDB; compare identity at that boundary, including in the
  worker handoff. Ordinary extended-DOS file paths (`\\?\C:\...`) are local file
  representations, not automatically forbidden device targets; normalize/validate
  them accordingly. Do not weaken the strict guards for service-owned state/results.
  Actual device targets, alternate streams and UNC/network targets are outside
  this local-file route, including aliases resolving to them; reject explicitly
  rather than falling back or copying.
- On refresh, reacquire through the original requested path and compare the
  admitted identity (file identity/length/last-write). Deleted/moved/replaced/changed
  files fail without substituting another dump. No hostile same-user writer or
  cryptographic-content-identity guarantee is added.
- Keep exact authentication/Host/peer/Origin checks, ordinary-user execution,
  `ProcessStartInfo.ArgumentList`, isolated worker environment and `-noshell`.
  File paths never become shell commands or ordinary console log payloads.
- Update the narrow AGENTS/playbook boundary to explicitly allow agent-supplied
  saved-dump paths through this MCP, not generic Windows filesystem/shell access.

## Session Lifecycle and Idle Meaning

**Idle means client inactivity, not inferred debugger command completion.** Use a
monotonic 900-second lease renewed by successful send, refresh and reads of the
current live run. Opening starts that lease. Status/list calls, historical-result
reads and autonomous debugger output do not renew it. There is no absolute session
lifetime. Agents waiting on long commands keep the lease alive with their normal
output reads or refresh; no operator heartbeat is required.

A silent command with no agent contact for 15 minutes may be cancelled as an
abandoned session, even if CDB was still executing. Report `idle_expired`, not
command completion. This is the explicit operational default needed by the
unframed text transport; do not invent prompt matching, completion markers,
semantic error catalogues or a new native backend to hide that distinction.

- Idle expiry terminates/reaps the run and releases its file lease, retaining only
  session metadata and the originally requested path/identity. The session becomes
  cached only after cleanup; completed/partial output remains independently readable.
- Native `q`/ordinary process exit also leaves a cached reference with its actual
  exit reason. Explicit API close forgets it. Refresh does not claim readiness or
  restore thread/runtime selections, extensions, symbols or command history.
- Cache refers to the original `open_dump` path. Raw commands are not parsed to
  infer a different target selected inside CDB; reopen never silently changes it.
- Renew/expire/refresh/close must have one winner per session. Concurrent refreshes
  cannot launch duplicate processes; stale run callbacks cannot mutate a new run.
  Do not hold shared admission or session-state locks across analyzer execution,
  blocked stdin writes or reap/drain. Closing/expiring a session must interrupt a
  blocked write; one session must not block another's commands, reads or close.
  Input cancellation belongs to its run as well as the request; receipt state alone
  must not produce `preserved` after actual process exit. Coordinate read/forget
  so disposal cannot race an admitted output read.
- Failure in one run does not cancel another. Preserve fail-closed new-admission
  behavior for actual cleanup/retention corruption; existing other sessions can
  still be read/closed. Never report cached/reopened while an old writer survives.
- Server shutdown/owner loss reaps all owned processes. Session caches are memory
  only and do not survive restart. Existing retained output remains readable;
  interrupted receipts are not represented as resumed sessions.
  Signal every owned run before awaiting cleanup; one failure cannot skip others.

## Resource Decisions

These are operator-owned operational defaults, not format/compatibility promises;
status reports effective values. No automatic eviction, queuing or RAM ceiling.

| Control | Planned default / ownership and breach behavior | Rationale and proof |
| --- | --- | --- |
| Client inactivity | 900 seconds; session owner cancels/reaps to cached, reset by live-session activity above. Replace the 600-second absolute cutoff. | Requested idle cleanup, without killing an actively used session at a fixed age. Controlled-clock boundary/race tests; native expiry/reopen proof. |
| Session records | 8 active + cached combined; new open returns capacity error, never replaces another session. Close releases a slot; refresh uses its existing slot. | Bounds the newly retained session/process owners while permitting concurrent agents; operator-adjustable, not a measured RAM guarantee. Prove at/over boundary and failed-open rollback. |
| Retained runs | New default 16 results instead of 8; explicit forgetting only. Preserve operator-configured overrides rather than silently raising them. | The starter-generated settings omit explicit limits; the new default leaves room for the existing seven results plus required concurrent runs. Prove both default and explicitly limited settings; lower custom capacity remains an honest admission limit, not permission to delete evidence. |
| Output | Retain 64 MiB/run and 512 MiB combined. Reserve a full per-run allowance at admission; account sealed results plus all active reservations plus the candidate. Safe finalization converts reservation to retained actual bytes; uncertain cleanup remains fail-closed. Refresh failure leaves its cache intact. | Single-producer admission arithmetic is insufficient with concurrency. Prove simultaneous admissions, failed-start rollback and isolated limit cancellation. Eight sessions is a record maximum, not a promise eight live runs fit beside retained evidence. The existing growth fuse is not a hard filesystem quota. |
| Cleanup/paging | Retain 5-second cleanup, 2,048-scalar output pages and the existing 16-entry discovery-page default for session inventory; bounded labels reuse current metadata rules. | Preserve tested process/output owners and client envelope. Additional entries use a continuation cursor, not silent truncation. New run IDs fence output cursors; no old data rewriting. |

## Complete First-Pass Foundation and Subtraction

1. Replace inbox-ID acquisition with the direct immutable-file lease path and
   connect it to real CDB startup. Remove `DumpInbox`/manifest discovery and normal
   `DumpImport`/`-ImportDump` startup routing; retain all existing on-disk data.
2. Replace singleton active fields/global input gate/whole-run deadline with
   independent session/run ownership, scoped serialization, idle caching,
   explicit refresh/close and bounded concurrent admission. Reuse existing
   worker/Job Object/capture code; adjust only shared mutable assumptions reached.
3. Connect the MCP surface, per-run output IDs, retained-result handling, startup
   and existing synthetic comparison consumers end-to-end. Keep old receipts
   readable/forgettable without pretending they are new sessions.
4. Existing endpoint/token/settings must still start without manual editing. Accept
   old persisted `inbox` and `limits.deadlineSeconds` inertly at the settings
   boundary, including the PowerShell starter; an absent old inbox must not block
   startup. Retain `limits.discoveryEntries` for the session inventory's existing
   pagination budget. Keep strict unknown-field validation elsewhere
   (especially receipts/worker messages). Do not map the old absolute deadline to
   the new idle policy, rewrite explicit capacity choices, or retain an import
   analysis path. No global profile change, new registration or general migration.
5. Update relevant tests and the playbook/current-state/repo-map/plan routing.
   Preserve optional evidence-backed debugging guidance, not a prescribed recipe.

Terminal subtraction is the old acquisition/singleton/deadline mechanism and its
obsolete tools, startup options and tests—not the whole backend. Delete superseded
task-owned code before replacing it; no shims/aliases or parallel inbox implementation.
No candidate merge is needed. Build is the end-to-end owner for this bounded tool
correction; if a coordinated route is chosen, implementation supplies all five
foundation connections and QA owns executable finishing/tests/docs.

Retain the existing finite capture/comparison safeguards for the operator-owned
fixture separately from live-session idle policy. Removing the old shared deadline
must not leave those native test operations unbounded or keep normal-use manifests.

## Proof and Handoff

**Earliest executable falsifier in build:** focused portable API/owner test opens
two sessions on a direct test-file path (including the same file), forwards distinct
commands, and closes one while the other remains usable. Run before expanding
refresh/recovery machinery. Extend the existing nondeterministic execution seam,
not a new harness or an LLM-based evaluation.

Then prove with deterministic clock/process/HTTP tests: activity past the old
600-second age; 900-second idle transition; current vs historical read activity;
preserved vs reopened IDs/state; same-session races; cancellation of blocked writes;
changed/missing-file refresh; same-file readers; bounded concurrent reservations;
startup failure/cleanup failure/shutdown; old receipts/settings preservation.
Make execution fixtures per invocation rather than retaining one shared test writer.
Path proof includes spaces/Unicode and Windows-local alias resolution; source
tests do not prove native Windows sharing or final-path semantics.

Use the existing focused test command, canonical `bash scripts/run-fast-tests.sh`
and `bash tools/OpenCodeAvalonia.DumpMcp/publish-portable.sh`; rerun exact failures.
No product slow-risk group is reached unless implementation expands that seam.
After local validation/commit, one operator copy/start of the new delivery and a
client catalogue refresh may be necessary for the changed schemas—not per dump.

Actual MCP acceptance on the deployed identity must open an existing known Windows
dump path without import, keep two independent same-dump sessions with different
pseudo-register state, read output while active, close one without affecting the
other, refresh preserved state, then demonstrate idle expiry and reopened state
with distinct run output. Observe idle expiry through non-renewing list/status,
not `read_output`/refresh. Prove native blocked-input close/isolation, source-file
sharing/identity, the original file unchanged, and native Unicode output intact.
A controlled-clock test may shorten policy testing, but
native reaping/reopening and actual-MCP routing still need Windows evidence; record
that distinction rather than calling portable fixtures full Windows proof.

Update only the existing operator test route if native expiry proof needs a
test-owned short idle setting; production remains 900 seconds and no MCP tool can
change limits. No manual debugger-output relay, WSL Windows interop or new analysis API.

## Decisions for Review

| ID | State | Decision |
| --- | --- | --- |
| P1 | used | Preserve raw CDB/SOS transport and repository-local pairing. Direct Windows-local file path replaces inbox IDs; no arbitrary filesystem browser or backend rewrite. |
| P2 | used | Stable generated session IDs plus existing per-run `jobId` output IDs; optional names are labels, not replacement keys. One independent analyzer per active session, including the same file. |
| P3 | used | Define idle as client inactivity and renew on live send/read/refresh. No command-completion inference; disclose possible cancellation after 15 minutes without contact even during a silent command. |
| P4 | used | Use the explicit resource defaults/reservations above; preserve raw evidence and existing settings at their real persistence boundary, not legacy analysis APIs. |
| P5 | used | Scoped close forgets only the session; idle/native exit caches the original file reference. Refresh reports preserved/reopened truthfully; caches are not durable across server restart. |
| P6 | used | If input delivery fails/cancels after writing starts, stop that run as `input_failed` and require explicit refresh, rather than letting a later command complete a partial line. Cancellation while merely queued does not stop the run. This uses the existing scoped cancellation owner, with no parsing/replay; focused proof passed. |
| P7 | used | Extend only the optional operator check: a private test service uses a 5-second idle lease, fixed native commands and a 60-second CDB sleep for blocked-input cancellation; 16-KiB input chunks stay below the normal request envelope, with the existing output allowance bounding the test input attempt. The existing 600-second operator-test deadline bounds all stages. Native checks passed on `260acef79`; normal service policy remains 900 seconds. |

## Flat Done Ledger

- [x] Confirm requested scope, retained workspace, baseline and plan ownership.
- [x] Trace the affected path and specify the minimal contract, subtraction and proof.
- [x] Complete required independent boundary review and owner reconciliation.
- [x] Save the implementation-ready plan and complete plan-only validation.
- [x] Implement the complete direct-file/concurrent-session/idle-refresh path and subtract obsolete admission/timeout code.
- [x] Update controlled consumers/tests/docs and pass focused/canonical portable checks and managed publishing.
- [x] Complete implementation boundary review and any affected repairs/reproof.
- [x] Commit and restamp the validated local handoff at `260acef79268624baefa194f676c1e642df5a1cc`.
- [x] Verify deployed identity/catalogue and the core actual-MCP path/session workflow.
- [x] Complete operator-native and actual-MCP acceptance on the changed deployed identity, with the documented timing-proof split.

## Manual Blocker And Bypass Ledger

| Item | Current state / next action | Bypass |
| --- | --- | --- |
| Boundary review | Planning and implementation reviews **passed**. Exact reviewed implementation tree and one comment-only finishing correction are recorded below. | No competing plans, implementation by reviewers or unrelated review campaign. |
| Idle semantics | **passed**: controlled-clock 900-second boundaries, live configured lease/read renewal, and actual Windows expiry/reopen under the report's explicit test-only five-second lease. A 15-minute wall-clock Windows soak is **not run** and is not claimed. | No invented command completion, changed production timeout or substitution of native `q` for expiry proof. |
| Windows proof | **passed** on `260acef79`: fresh native suite, direct/bridge Unicode comparison, existing actual-MCP workflow and a final actual-MCP open/read/quit of the Unicode-named fixture. | No WSL Windows interop, manual debugger-output relay or use of the stale report as new proof. |
| Existing artifacts/settings | Preserve original dumps/results/token/endpoint and make existing saved settings readable without operator editing. Explicit configured resource limits are respected. | No cleanup, secret/profile mutation or legacy analysis dual path. |
| Native PowerShell parser/startup | WSL-native parser check remains **blocked** by absent `pwsh`; the actual operator-native `Test-Unicode.cmd`/PowerShell startup and changed suite **passed**, satisfying the required Windows route. No remaining product blocker. | No installation or Windows interoperability fallback. |

## Planning Review and Validation

Required independent read-only review of frozen Plan v1 against source tip
`5f4f03c8eea1020dcd0afe1581bdb17e0e76d9ac`:

| Lane | Evidence / result | Primary reconciliation |
| --- | --- | --- |
| Direct-file/settings/authorization — `review-c57ffb51eb49` | **passed**, no major omissions. Traced acquisition, strict JSON, starter, worker final path and fixture consumers. | Adopted explicit retired-setting handling at both startup layers, defaults versus configured limits, extended-DOS local-file handling, and fixture budgets. Owner retains the existing discovery-page setting for paged session inventory rather than retiring it. |
| Concurrent session/idle/output ownership — `review-e4aa9bb8bf27` | **passed**, no major omissions. Traced per-run containment, send/cancel, receipts, reservations and tests. | Adopted non-renewing native expiry observation, blocked-input native proof, run-scoped cancellation, read/forget lifetime and signal-all shutdown clarification. |

These clarify mechanisms/proof already in the plan; no architecture departure,
new feature or material review invalidation. One owner reconciliation is complete;
no max-confidence or additional review campaign. Source review is not runtime proof.

At planning handoff: **Decisions for Review:** P1–P5, especially client inactivity
and resource defaults. **Human Decisions:** none required before implementation.
**Planning blockers:** none. Implementation/runtime checks were **not run** then.
Plan-only scope/diff/conflict checks **passed**; product tests are **not applicable**.
The containing plan-only task commit is the repository-required local handoff;
no product, test, configuration, playbook or historical-plan file is changed.

## Implementation Evidence

Implementation baseline: `8701203612374b16b18eb393656a65d345e52940`. Only the authorized
non-product tool, matching tests, operating docs/AGENTS exception and this ledger change.
No product/upstream, registration, external profile, source dump or old result mutation.

- Subtraction completed first: removed inbox/import classes, old singleton owner and
  obsolete inbox/single-admission tests; replaced the reached callers instead of
  retaining an alternate inbox route. Existing persistent settings/results remain
  readable at their actual boundaries.
- Earliest two-session/same-file/close-isolation falsifier **passed**, 1/1, before
  adding the expanded regression and native-proof finishing checks.
- Focused `dotnet test tests/OpenCodeAvalonia.DumpMcp.Tests/OpenCodeAvalonia.DumpMcp.Tests.csproj --no-restore -m:1 --nologo`
  **passed**, 112/112: distinct session/run IDs, temporal/renewal boundaries, preserved
  and reopened state, concurrency/reservations, cancellation and input interruption,
  read/forget lifetime, settings/legacy results, direct paths and schema/auth contracts.
- Latest `bash scripts/run-fast-tests.sh` **passed**, 2,713 passed / 0 failed / 8
  existing skips. Matching product slow-risk groups are **not applicable**.
- `bash tools/OpenCodeAvalonia.DumpMcp/publish-portable.sh` and Bash syntax **passed**.
  This is managed delivery, not Windows execution. Restamp after the local commit.
- Native file sharing/final-path/junction semantics, 5-second test idle reap/reopen,
  real blocked-write cleanup and direct/bridge Unicode checks are implemented in
  the existing optional operator route but **not run** here. The report includes
  its own fixture path so subsequent actual-MCP proof needs no manual path/output relay.

### Implementation Boundary Review

Owner proof preceded the frozen staged candidate tree
`7cf033a09cac6f05c00824574eae6dea3e7ddf0b`, against baseline `870120361`.
Both reviewers independently confirmed index/worktree identity; no writes ran
during their review. Their findings are source evidence, not Windows acceptance.

| Lane | Result | Primary disposition |
| --- | --- | --- |
| Direct-file/settings/authorization — `review-3f576c4458dc` | **passed**, no material findings; one obsolete `-ImportDump` launcher comment. | Corrected that comment to describe MCP path opening. No code/API change or new proof boundary; source inspection and docs hygiene cover it. |
| Session/input/idle/output ownership — `review-114fe3a796b9` | **passed**, no material findings. | No repair needed. Windows-native/actual-MCP acceptance remains the explicit deployment checkpoint, not waived by this source review. |

The owner's final consistency check also excluded cleanup-failed/closing records
from the status cached count, asserted that fact in the existing cleanup-failure
test, and synchronized the fixture's receipt update like the real producer.
These are local metadata/test corrections, not a change to the reviewed ownership
or path mechanism; no new broad review is needed. The exact cleanup-failure test
**passed** 1/1, focused suite **passed** 112/112 and final canonical suite **passed**
2,713/0 failed/8 existing skips after that correction. Final subtraction removed
the unused inbox-root containment helper (no callers); the send-tool description
now explicitly distinguishes its session ID from output IDs. These do not alter
the execution mechanism; the focused build/schema suite covers the final delta.
Restamp the delivery from
the clean local handoff before copying; no executable change follows that commit.

At the local handoff, native Windows/launcher/actual-MCP proof was pending deployment.
The latest checkpoint below supersedes that deployment status. **Human Decisions:**
none; the requested scope and defaults are implemented.

### Actual-MCP Checkpoint — 2026-11-01

- **passed:** actual `server_status` reports `260acef79268624baefa194f676c1e642df5a1cc`,
  900-second inactivity, eight session records and sixteen retained outputs. New
  path/session tool signatures are available; no further catalogue refresh is needed.
- **passed:** two concurrent `open_dump(path, name)` calls opened the same previously
  captured synthetic fixture directly, without an import or server restart. Session
  `diagnostic-135eabf8945c` / run `diagnostic-d2f10c8a4614` produced
  `FIRST:41`; session `diagnostic-dd132587b0ab` / run
  `diagnostic-446ca48a883e` produced `SECOND:99`. Both were listed active.
- **passed:** closing the first left the second usable with `AFTER_CLOSE:99`.
  Refresh of the surviving analyzer returned `preserved` and the same output ID.
  Its native `%mu` output preserved the known Latin/CJK/combining/supplementary string.
- **passed:** `q` produced zero exits, complete capture, drained streams and an empty
  owned job; the session became cached. Refresh returned `reopened`, kept its session
  ID and created run `diagnostic-37b6377cf0e1`. That run produced `REOPENED:0`;
  old output remained attached to the original terminal run, not redirected.
- **passed:** explicit close interrupted a native 30-second `.sleep` after its
  command was observed active. Receipt state was `cancelled`, both streams drained
  and the owned job was empty. All test sessions were closed and only these three
  reviewed test-output results were forgotten. Final status showed zero active/cached
  sessions and the seven original results unchanged; source dumps were not deleted.
- **not run:** fresh operator suite, including Unicode/space filename, local-junction
  resolution, write/delete denial, native idle expiry/reopen and blocked-input proof.
  `unicodeTest` is a retained earlier report with null new fields; its prior `completed`
  state is not evidence of running this version's test suite. Busy-command cancellation
  above is not claimed as a genuinely blocked-input test. No defect was demonstrated.

This follow-up is evidence/docs only; product tests and rebuilding are **not applicable**.
The executable/delivery remains `260acef79` (tree `99a432337cc869112280bc567c541356b0fb849b`).

### Final Native Acceptance — 2026-11-01

The operator ran `Test-Unicode.cmd`; actual `server_status` still identified
`260acef79268624baefa194f676c1e642df5a1cc` and now returned a fresh fixture path and
`sessions.state=completed`, `sessions.idleSeconds=5`, no failure, and all seven checks:

1. Direct Unicode/space path and independent same-file sessions.
2. Active source write and delete denial.
3. Close isolation and preserved refresh.
4. Local-junction resolution.
5. Native idle reap/reopen and old-output identity.
6. Native blocked-write cancellation and survival of the other session.
7. Source bytes unchanged.

All are **passed**. The private test service shortened only its own idle lease;
the normal server reports 900 seconds. This is the planned combination of
deterministic production-policy proof and native owner/expiry proof, not a claim
of waiting 15 minutes against the normal Windows service.

The fresh direct and bridge Unicode observations both reported complete output,
ASCII/mixed Unicode/native Unicode present, identical literal SOS `String:` lines
and the same installed SOS identity. `sameStringRendering=true`; the mixed-Unicode
SOS value is still blank on both routes, with exact native output. That documented
formatter limitation is not bridge text loss or an unimplemented feature.

Final actual-MCP path check **passed**: session `diagnostic-e678fb046518`
opened the freshly reported filename containing spaces, accented text, CJK and a
supplementary character. Run `diagnostic-642a65f25af3` returned
`UNICODE_PATH_OK:42`, then native `q` exited with both exit codes zero, drained
streams, an empty owned job and complete output. The cached session was explicitly
closed and only its reviewed test output forgotten. Final session inventory was empty;
the prior seven retained results and all source dumps were preserved.

Final acceptance updates only evidence/docs. Accepted executable/delivery remains
`260acef79`; no rebuild, copy, client restart or additional test run is required.
Product tests are **not applicable** to this follow-up; the recorded 112 focused and
2,713 fast passes remain applicable to unchanged code.

**Blockers:** none for the requested correction. **Human Decisions:** none.
**Next action:** normal use via `Start-DumpMcp.cmd` with no dump argument; agents
open paths and manage sessions through MCP. Root integration/publication/worktree
cleanup require separate authorization and are not implicit in acceptance.

### Authorized Local Closeout Preparation — 2026-11-01

The user's later `push` authorizes the documented guarded local `dev_local`
closeout and safe task cleanup, not Internet publication. Incoming protected-root
tip is `f6c1751fd923c80b292ad220686e40abcdcd8d28`; accepted task tip before this
preparation record is `060b50923ba205b61d3da72928cce81864bf94a3`. The root is an
ancestor of the task (0 behind / 20 ahead); no merge or history substitution is needed.

- Parent/task/root tracked state and provenance checks **passed**. Final/outgoing
  gitlink is unchanged at `86706faf99be0d88087172eb833a4a652208ee80`, equal to the
  canonical permanent upstream `dev_local`; no upstream source change/publication is needed.
- Complete outgoing path/history inspection and redacted Gitleaks scan **passed**
  for all 20 outgoing commits; no leaks found. The final tree preserves the accepted
  executable/test content of `260acef79`; later changes are evidence/docs only.
- Fresh `bash scripts/run-fast-tests.sh` **passed**: 2,713 passed, 0 failed,
  8 existing skips. Accepted native/MCP evidence above remains applicable.
- Standalone guarded `--cleanup-preflight` **passed**: 42 known generated owners,
  zero unknown leaves. This did not integrate or delete anything and does not
  replace the helper's mandatory fresh under-lock readiness gate.

This preparation record is committed before closeout. The helper must still run
its fixed readiness gate, local authority/root alignment, containment checks and
guarded cleanup. Post-closeout ref/root/worktree/provenance results belong in the
final operational response per repository procedure; do not create another docs
worktree after cleanup. The running Windows server, its dumps/results and the
private home pairing token are outside task-worktree cleanup and remain untouched.
