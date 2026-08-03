# Custom-Code Limit Superficial Investigation

Date: 2026-08-03

Status: **Closed investigation record — no implementation scope accepted**

This is a separate deferred evidence record, not an active implementation plan, roadmap, gap ledger, or compatibility promise. The selected-sidecar transcript-size plan remains the sole authority for its completed, narrowly selected historical page/exact-message work.

## Decisions for Review

- **None currently.** Every item below is deferred for possible later human review.
- A listed limit is not presumed defective, removable, or in scope merely because a scout found it.

## Blockers

- **None.** No implementation or validation was requested.

## Human Decision

- The user explicitly directed that none of these candidates be addressed now.

## Purpose and Method

Capture one intentionally superficial, read-only scout wave over custom OpenCodeAvalonia code to identify finite limits that a human may later choose to retain, raise, remove, replace, or investigate more deeply.

The coordinator performed no follow-up source investigation and dispatched no second wave. Scouts inspected production source and used tests/docs only for obvious rationale. They did not build, test, restore, initialize submodules, execute sidecars, or mutate repository/application state.

| Lane | Scout task | Boundary |
| --- | --- | --- |
| Runtime session data | `session-id-0013` | HTTP profiles, transcript/catalog/child acquisition, events, queues, persistence |
| Runtime platform | `session-id-0012` | Resolver, launch, WSL, provenance, process/output/security limits |
| Core contracts | `session-id-0011` | DTO normalization, snapshots, contract/persistence caps |
| Controls | `session-id-0010` | Markdown, caches, rendering, composer, presentation limits |
| Sample hosts | `session-id-0009` | DebugHost, Zellij SampleHost, common sample policies |
| Tooling/build | `session-id-0008` | SidecarEnsure, LSP, LiveSmoke, packaging, scripts, watchdogs |

## Highest-Signal Deferred Candidates

These were the scouts' strongest superficial review candidates, not accepted work:

| Candidate | Current boundary | Why it may deserve later review |
| --- | --- | --- |
| Streaming Markdown visible fallback | 1,000,000 UTF-16 units | Visible fallback retains only the prefix, so the tail is not shown. |
| Markdown inline traversal | 4,000 inline nodes | Tail inline content can be truncated. |
| Approval-history persistence/reuse | 32 patterns; 1,000 units/text field | A current producer-valid 33-pattern request can exceed local retained/reuse policy. |
| Advanced selected-event SSE | 4 MiB/event; 1 MiB/line | Analogous managed global-event transport accepts 80 MiB; topology rationale was not established in this wave. |
| Portable package leak scan | Content scan skipped above 100,000,000 bytes | Large files retain name/location checks but bypass content inspection. |
| LiveSmoke frame retention | 600 frames at about 500 ms cadence | Evidence stops after about five minutes although runs may be configured for thirty minutes. |
| LSP result/text output | 200 results; 4,000 characters | References, symbols, diagnostics, and hover data can be truncated. |
| Tool presentation normalization | 4,096-unit scan; 160 graphemes retained | Distinguishing suffixes can disappear or displayed values can collide. |
| Completed Markdown rich rendering | 200,000 characters or 800 blocks | Crossing a boundary replaces rich rendering with plain fallback. |
| Sample pane-operation settlement | No deadline | Certain cleanup/close waits can remain pending indefinitely; this is a missing bound rather than one to remove. |

## Runtime Session-Data Inventory

| Mechanism | Current limit(s) | Superficial disposition |
| --- | --- | --- |
| HTTP success profiles | Metadata 512 KiB; Facts 8 MiB; Large 80 MiB; depths 32/32/64; normalized estimates 1.5/24/192 MiB | Review by route only. Active `BuiltInCurrentRid` historical page/exact work is owned by the separate active plan; do not globally remove. |
| JSON complexity profiles | 1M tokens/250k nodes; Large 4M/1.5M | Same route-specific disposition as HTTP profiles. |
| General transport | 30-second deadline | Reviewable but likely necessary to prevent stuck operations. |
| Error retention | 64 KiB error body; 2,000 public characters | Likely retain for redaction and bounded diagnostics. |
| Ordinary transcript/catalog pages | 50 messages or descriptors/page; no total-page cap | Pagination batch, not total history cap; likely retain. |
| Compaction summary preview | 80 UTF-16 units | Upstream metadata contract; retain unless upstream changes. |
| Transcript GET retry | 3 attempts; 500 ms and 1 s delays; 30-second aggregate | Reviewable; likely retain narrow transient recovery. |
| Completed child aggregation | 100/page; 20 pages; 2,000 messages; 10,000 parts; 8 MiB | Separate summary feature; retain pending concrete loss evidence. |
| Child aggregate scheduler | 64 keys; 2 workers; 10-second enqueue-to-completion | Review under proven fan-out pressure; removal risks runaway backlog. |
| Child activity bootstrap | 80 messages; 512 parts; 1 MiB | Reviewable but likely retain as feature-local summary bound. |
| Pending child facts | 64 children; 64 parts; 512-unit identities; 10-second lifetime | Likely retain ownership/privacy race boundary. |
| Managed global SSE | 80 MiB; 80M code units; 192 MiB normalized estimate; depth 64 | Separate event contract; values reviewable, wholesale removal risky. |
| Advanced selected-event SSE | 4 MiB event; 1 MiB physical line | Strong deferred consistency review candidate. |
| SSE liveness | 30-second startup/read-idle; 1-second reconnect | Likely retain; tune only with evidence. |
| Product event queues | Unbounded | Intentional lossless correctness posture; monitor rather than bound casually. |
| Diagnostic observer queue | 256, drop oldest | Likely retain bounded expendable diagnostics. |
| Runtime diagnostic histories | Roughly 300–500 rows; text/payload truncation | Values reviewable; bounded/sanitized retention likely necessary. |
| Staged context | 512 KiB item/set; 4,096-unit IDs/labels | Review only if visible-context parity is separately promoted. |
| File search | Clamp 1–200; default 50 | Review silent clamp and sidecar authority; larger results increase filesystem/UI work. |
| Child cursor/header | 1,024-character cursor; 4,096-character Link | Likely retain header/parser integrity. |
| Snapshot | 8 MiB; depth 64 | Body-free persistence envelope; likely retain. |
| Snapshot presentation state | 2,048 entries; 1,024 units/key | Review values; retain some imported-state bound. |
| Snapshot references | 4,096 entries; 4,096 units/target | Likely retain storage/path-scan safety. |
| Autosave retention | Configured maximum with effective latest-per-session floor | Review policy semantics; removal permits disk growth. |
| Approval history | 32 patterns; 1,000 units/text field; record count unbounded | Strong deferred review candidate for producer mismatch and missing record/file-size cap. |
| Patch-progress derivation | 10,000 lines; 256 files; 1,024-unit paths | Likely retain bounded derived parsing; raw details remain elsewhere. |

Primary sources: `OpenCodeRuntimeSession.Transport.cs`, `OpenCodeRuntimeSession.Windowing.cs`, `OpenCodeRuntimeSession.ChildTaskAcquisition.cs`, `OpenCodeRuntimeSession.ChildTaskActivity.cs`, `OpenCodeGlobalEventHub.cs`, `OpenCodeRuntimeSession.Snapshots.cs`, and `OpenCodeRuntimeSession.ProtocolParsing.cs`.

## Runtime Platform and Sidecar Inventory

| Mechanism | Current limit(s) | Superficial disposition |
| --- | --- | --- |
| Selected sidecar identity | Exactly `1.16.2-avalonia.dev`, one source commit/current RID, six recognized RID descriptors | Accepted immutable-artifact policy; review only through policy change. |
| Resolver candidates | Override/app-local roots; at most one matching executable/root | Retain ambiguity rejection; search breadth is reviewable. |
| Provenance stamp | 1 MiB; 4,096-unit scalar/property; depth 16/32; schema 1/2 | Tune only with evidence; strict bounded provenance likely necessary. |
| Managed provenance command | 15 seconds | Review/tune; do not make indefinite. |
| Windows launch paths | Application path below 260 characters; final-path buffer 32,768 | Review only with equivalent immutable process binding. |
| Managed WSL scope | Ubuntu/`Ubuntu-*`, WSL2, non-root, packaged `linux-x64` | Strong future platform-scope candidate, not a simple cap removal. |
| Managed package manifest | Schema 2; 1 MiB; depth 32 | Likely retain strict provenance parsing. |
| Managed sidecar archive | 32 entries; 512 MiB uncompressed | Numeric values reviewable; archive-bomb/type defense should remain. |
| WSL commands | Commonly 5–60 seconds | Consolidation/tuning candidate; finite deadlines likely necessary. |
| WSL output | Provenance about 1.4M chars; stderr/workspace budgets around 64 Ki chars | Review asymmetric/shared budgets and documented units. |
| Runner facts | 16,384 encoded chars; stamp 1 MiB; field 4,096; depth 32 | Consolidate with resolver authority where useful. |
| Runner output line | 8,192 bytes | Review against readiness marker maximum; unbounded lines are risky. |
| Image transition | 200 polls × 10 ms, about 2 seconds | Tune with evidence. |
| Runner shutdown | Repeated 5-second budgets; parent grace 7 seconds | Consolidate/tune; retain targeted escalation. |
| Port selection | 16 attempts; rejects 4096 | Clear numeric/rationale review candidate. |
| Startup/health | 30-second readiness; 10-second health; 250 ms exited-output drain | Review as one startup budget. |
| Startup output | 16 Ki UTF-16/line; 32 omission-marker lines | Likely retain omission-only secret-safe diagnostics; values reviewable. |
| Health error body | 64 KiB | Likely retain safe error retention. |
| Process cleanup | Several 5-second waits | Consolidation/tuning candidate. |
| Built-in auth/endpoint | 32 random credential bytes; loopback hosts only; HTTP; exact root; no redirects | Security boundary; retain absent explicit decision. |
| Startup failure latch | Indefinite until reset/restart | Strong UX/recovery review candidate; removing can create retry storms. |
| Lease retention | Immediate disposal at zero references; no idle grace | Review if measured startup churn warrants added lifecycle complexity. |

Primary sources: `OpenCodeRuntimeSidecarResolver.cs`, `VerifiedSidecarLaunchTicket.cs`, `OpenCodeManagedWslSidecarProvisioner.cs`, `OpenCodeManagedWslRunnerSupervisor.cs`, `OpenCodeManagedWslWorkspaceSupport.cs`, `OpenCodeServerProcess.cs`, `OpenCodeManagedSidecarProcessLauncher.cs`, `OpenCodeSidecarConnectionSecurity.cs`, and `OpenCodeSharedSidecarLeaseManager.cs`.

## Core Contract Inventory

| Mechanism | Current limit(s) | Superficial disposition |
| --- | --- | --- |
| Snapshot envelope | 8,388,608 UTF-8 bytes; depth 64 | Intentionally bounded body-free persistence; likely retain. |
| Presentation state | 2,048 entries; 1,024 units/key | Review values/duplicated ownership; retain some import bound. |
| Autosave | Default one snapshot; latest-per-session floor | Policy review, not simple removal. |
| Normalization scan | 4,096 UTF-16 source units/string | Review where meaningful suffixes may be hidden. |
| Presentation retention | 160 Unicode text elements/string | Strong review candidate for collisions/hidden distinctions. |
| Approval persistence | 32 patterns; 1,000 units/text field | Strong review candidate due valid producer mismatch. |
| File mentions | Default 50; hard clamp 1–200 | Review sidecar authority and silent rewriting. |
| Stable task key | Exactly three canonical non-empty base64url components | Structural integrity, not an arbitrary size cap; retain. |
| Snapshot compatibility | Schema exactly 2; restored state `Ready` | Deliberate compatibility contract; not removable without migration design. |

No Core transcript message count, part count, text/reasoning length, prompt attachment, checkpoint-reference, restore-notice, capability-collection, or approval-record-count cap was found in this superficial lane.

Primary sources: `OpenCodeSessionSnapshotEnvelope.cs`, `OpenCodeTextNormalization.cs`, `OpenCodeContracts.cs`, and Runtime snapshot enforcement.

## Controls Inventory

### Fidelity-affecting candidates

| Mechanism | Current limit(s) | Effect |
| --- | --- | --- |
| Completed Markdown input | 200,000 UTF-16 characters | Exact plain-text fallback replaces rich rendering. |
| Rendered blocks | 800 | Whole-document plain fallback after crossing the budget. |
| Inline traversal | 4,000 nodes | Tail inline content can be truncated. |
| Links | 64/block | Excess links lose interactive handling. |
| Tables | 128 rows; 16 columns; 1,024 cells | Truncation markers replace excess content. |
| Streaming Markdown | 1,000,000 units/slot | Parser is skipped and only the first 1,000,000 units are visibly retained. |
| Todo specialization | 64 KiB UTF-8; depth 16; 256 items | Entire specialized parse falls back to ordinary tool details. |
| Tool/accessibility text | 160/320 graphemes | Visible/assistive text is normalized and truncated. |
| Blank-line normalization | Arbitrary run represented by one gap marker | Exact source spacing is visually collapsed. |

### Resource and presentation candidates

| Mechanism | Current limit(s) | Superficial disposition |
| --- | --- | --- |
| Streaming slots | 64 slots; 32 MiB estimate | Likely retain bounded state; tune with measurement. |
| Render caches | 256 messages/32 MiB; 128 Markdown results/16 MiB | Review combined policy; retain some memory bound. |
| Generated context | Collapse at 16 KiB; preview 640 characters | Non-destructive and configurable candidate; full content remains available. |
| Persisted detail state | 2,048 entries; 1,024 units/key | Likely retain import safety. |
| Approval summary | First 3 patterns | Low-risk presentation/configuration candidate; full detail remains elsewhere. |
| Composer history | 50 submitted text entries | Review/configure; unbounded prompt retention is undesirable. |
| Suggestions | Commands 8/10; agents 6; files 8; mentions 12 | Review fixed ranking cutoffs and popup usability. |
| Composer height | 2–7 visible lines | Presentation/theme candidate; submitted text itself is not truncated. |
| Chrome widths | Several fixed 128–520 px caps | Review as embeddable-host sizing assumptions. |
| Selection geometry | 640 px fallback width; 4 px drag tolerance; 2 px gap | Likely retain layout/pointer safeguards; values reviewable. |

No custom transcript message-count, general composer-character, attachment-count, or copy-length cap was found.

Primary sources: `OpenCodeMarkdownRenderer.cs`, `OpenCodeStreamingMarkdownRenderCoordinator.cs`, `OpenCodeControlViewModel.Rendering.cs`, `OpenCodeMessageRenderState.cs`, `OpenCodeTranscriptDetailViewItems.cs`, `OpenCodeToolPresentation.cs`, `OpenCodeControl.Composer.cs`, and control resources/styles.

## Sample-Host Inventory

All items in this section are sample-owned policy, not reusable product constraints.

| Mechanism | Current limit(s) | Superficial disposition |
| --- | --- | --- |
| Debug generated context | Default 800,000 bytes; accepted 1–10,000,000 | Review/configure rather than make unbounded. |
| Debug logs | 300 entries; 120-character prompt preview | Retention values reviewable; privacy favors keeping prompt previews narrow. |
| Debug diagnostics | Defaults around 200–300; hard 1,000 rows; text 240–4,000 | Review as one bounded diagnostics policy. |
| Diagnostic port fallback | 5 random attempts | Review only if real startup failures show insufficiency. |
| Autosave | 1 snapshot | Sample recovery/storage policy; reviewable. |
| Subagent monitor panes | 1–12; default 2 | Strong sample-parity review candidate; unbounded panes are risky. |
| Completion grace | 5 seconds | Tune with live evidence. |
| Draft persistence | Poll 1 s; idle 2 s; max age 12 s; save debounce 600 ms | Review as one durability/write-amplification policy. |
| Concurrent shutdown | 3 operations | Likely retain bounded teardown; tune with measurement. |
| Operation settlement | 10 ms polling; no deadline | Missing-bound review candidate. |
| Render/save queues | One latest pending/coalesced request | Likely retain convergence without backlog. |
| Temp cleanup | Older than 6 hours | Human-reviewable data-loss/litter threshold. |
| Backup collisions | 100 attempts | Low-priority finite failure guard. |
| Recovery schema/binding | Schema v1; at least one tab/pane; exact compatible binding | Designed recovery boundary, not simple cap removal. |
| Package/profile ID | 1–64 restricted characters | Path safety likely necessary; length reviewable. |
| Live diagnostics | 64 slow events; 600 heartbeat samples; 48 labels/group; 64 chars/label | Review as bounded evidence/cardinality policy. |
| Diagnostic export | 128 KiB target; 256 KiB hard; bounded rows/maps | Clipboard/disclosure boundary; values reviewable. |
| Capture suppression | 750 ms; one in flight | Likely retain reentrancy/churn protection. |
| Hold to close | 900 ms; 30 ms tick | Destructive affordance; duration reviewable, guard likely necessary. |
| Layout availability | Multiple pane-count thresholds through 15+ | Review only with sample layout redesign. |
| Window/chrome sizing | Debug minimum 1120×720; Zellij 1180×760; several fixed rails/panels | Clearest sample-local responsiveness/relaxation candidate. |

No hard global maximum was found for ordinary Zellij workspaces, tabs, panes, sessions, navigation depth, prompt text, or persisted prompt-draft length.

## Tooling, Build, and Workflow Inventory

| Mechanism | Current limit(s) | Superficial disposition |
| --- | --- | --- |
| SidecarEnsure process output | About 32K/stream; 64K combined; smaller diagnostic fields | Review character-vs-byte documentation mismatch; retain bounded secret-safe output. |
| Managed WSL archive | 32 entries; 512 MiB uncompressed | Likely retain archive safety; values reviewable. |
| JSONC normalizer | Depth 128 | Review against actual upstream syntax; retain finite parser safety. |
| Ensure lock | 300 seconds | Configurability candidate; do not make indefinite. |
| External child deadlines | Probe 30 s; export 180 s; build 1,200 s; validation 60 s | Measurement-based review; finite containment likely necessary. |
| WSL/build retries | 3 attempts; reused workspace one refresh/retry | Review duplication with underlying tools; retain bounded recovery. |
| LSP timing | Startup 30 s; HTTP/LSP 10 s | Review/configure; unbounded semantic requests are undesirable. |
| LSP output | 200 results; 4,000 text chars; 512-char probe | Strong paging/configuration review candidate. |
| LiveSmoke duration | Default 180 s; allowed 1–1,800 s; remount 0–20 | Review maxima; retain some finite real-provider deadline. |
| LiveSmoke frames | 600 at roughly 500 ms | Strong mismatch candidate relative to maximum run duration. |
| LiveSmoke diagnostics | 500 history; 5,000 runtime events; 1,000 task transitions | Review for long runs; retain bounded sensitive evidence. |
| LiveSmoke visible text | 200 entries × 500 characters | Review for transcript-size investigations; disclosure/size rationale remains. |
| LiveSmoke cleanup | Abort 2 s; cleanup steps 5 s | Likely retain bounded shutdown; tune with evidence. |
| Package leak scan | Skips content above 100,000,000 bytes | Strong candidate to replace with bounded streaming inspection. |
| Package/install ID | 1–64 safe characters | Likely retain path safety; length reviewable. |
| UI snapshot capture | One retry after fixed layout pumps | Prefer readiness evidence over adding retries if future flakiness appears. |
| Build concurrency | One MSBuild node; project-reference parallelism disabled | Documented shared-output race; retain until root cause changes. |
| Closeout cleanup | 2 retries; 1-second delay; one gated force; 50-item unknown-artifact report | Protected-worktree safety; likely retain. |
| Fast validation watchdog | 480-second route; 90-second/test; 15-second kill grace | Measurement-based workflow limit, not product scope. |
| Slow validation watchdog | 30/300/360-second phases; 90-second/test; 15-second kill grace | Same measurement-based disposition. |
| Measured PowerShell test | Default 480 s; maximum 3,600 s | Retain finite supervision; maximum reviewable. |

## Missing-Bound Observations

These are not removal candidates but were surfaced by the same wave:

- product event subscriber queues are intentionally unbounded for lossless correctness;
- approval-history record count appears unbounded;
- some sample pane-operation waits have no deadline;
- sample reset/corruption backup directories have no retention/count cleanup cap.

No action is authorized by these observations.

## Evidence Limits

- This was source-level, superficial discovery only.
- No caller-by-caller correctness proof, performance measurement, real artifact exercise, platform smoke, or boundary test was performed.
- The wave does not prove that removing, raising, or retaining any value is safe.
- Upstream OpenCode internals were outside this custom-code inventory except where current docs/tests supplied obvious rationale.
- Every future proposal must re-establish current authority, producer/consumer ownership, failure behavior, same-mechanism siblings, and below/at/above-bound proof.

## Non-Promotion and Future Use

- None of these candidates changes the active selected-sidecar transcript-size acceptance set.
- None is a current gap, blocker, roadmap item, public contract, compatibility promise, or validation requirement.
- A future user decision may promote one bounded mechanism into a separate focused investigation or plan.
- Do not batch unrelated candidates merely because this record lists them together.

## Flat Done Ledger

- [x] Dispatched one superficial read-only wave across six custom-code boundaries.
- [x] Received one bounded scout receipt from each lane.
- [x] Consolidated duplicate limits by semantic mechanism.
- [x] Separated strongest review candidates, likely-retained safety bounds, sample policy, workflow watchdogs, and missing-bound observations.
- [x] Recorded explicit non-promotion and no-action disposition.
- [x] Preserved the active transcript-size plan without adding scope.
- [ ] Any deeper review, implementation, tests, validation, or documentation changes beyond this record.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Bypass/fallback | Status | Next honest action |
| --- | --- | --- | --- | --- | --- |
| Candidate promotion | None; no implementation is accepted | Explicit future human selection of one bounded mechanism | None | Deferred by user | Take no action unless a future request promotes a candidate. |
| Executable proof | None for this superficial record | Focused write-mode implementation/QA only after promotion | None; source inventory is not behavioral proof | Not run by design | Keep all implementation claims unmade. |

No bypass is accepted or needed.
