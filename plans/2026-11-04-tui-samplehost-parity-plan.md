# TUI / SampleHost Parity — Phase One Plan

Date: 2026-11-04
Status: **ACCEPTED BY PRIMARY — bounded local Linux/headless/current-RID phase one at parent `0ffa5782d` / native `1102e0fbb1`.** Section 14 records primary acceptance, targeted verification and preserved earlier proof/failures. Section 12 preserves the historical source handoff and QA Starting Issues, now closed within the accepted local boundary.

The latest execution record is [QA finishing evidence](#14-qa-finishing-evidence--2026-11-05); [QA resume facts](#13-qa-resume-facts--2026-11-05) preserves the pre-QA checkpoint. Sections 1–9 retain agreed scope/design/proof obligations; section 12 retains source receipts. This remains the sole task plan.

## 1. Purpose, Baseline And Scope

This is the sole active plan. It turns the user's four selected discussion groups into one complete local implementation unit; the retained research below is evidence, not additional scope. No `Plan vN` review barrier or max-confidence review was requested.

Planning workspace: `$HOME/source/repos/worktrees/OpenCodeAvalonia-tui-parity-research`, branch `ai/tui-parity-research`. Planning starts at parent `2a3f4d5e3a4578150763206cea8d401b4ca711fa`, retaining product source from commit `3e6e0d7e79a9045ea8749f9ae60cbe56bb9adc95`; selected upstream is `3b4ef7bf2473bf325b61b358322f6accf5604870` / `2.2.5-avalonia.dev`. Official full-TUI comparison is `9bbb8ce18c80f099e0e448775f59d965ead40a21`. Exact source references use the C/R/V/H/U/T prefixes defined in the retained evidence legend.

| User discussion group | Included outcome | Research mapping |
| --- | --- | --- |
| 1. Transcript presentation/content | Typed short notices with complete disclosures; inspectable internal synthetics; move/selection notices; nonduplicated terminal errors; retained attachment/tool files opened as independent copies. | F01, F02, F25 |
| 2. Target selection | Draft agent/model/effort choices committed with submission; complete text-only and structured submission fidelity. | F03, F04 |
| 3. Prompt continuity | Typed prompt history, explicit skills, TUI undo/fork restoration, structured unfinished-draft recovery, truthful pending status and native manual Stop. | F14, F17; status/Stop subset of F15 |
| 4. Approvals/directories | Native project Always, deny precedence and pending settlement; scoped one-time permission reset; truthful save-pattern UI and child-rejection feedback; correct filesystem home with private discovery preserved. | F05-F09 |

**Not included:** user-facing Stash; queue/steer selector or pending-input edit/delete/promote UI; blank-Enter promotion; inline/enlarged previews; session browser/archive/rename/move UI; per-background-job controls; general Forms/global MCP elicitation repair; export/statistics/provider-management/editor/client-tool/notification features; connection recovery redesign; broad compaction/layout redesign; generated C# client/JavaScript bridge/WebView adoption. Existing native APIs may be exercised for proof without exposing these deferred features.

Preserve custom compaction pause/continuation behavior, canonical retained history, Working/Final and retry semantics, exact child ownership, one presentation owner, one selected compacted region, body-free session snapshots, private profiles and exact sidecar identity. Workspace tabs remain organizational/default-directory surfaces, not permission scopes.

**Important correction to the earlier discussion:** `compaction.keep:false` changes old **model-visible context**, not stored transcript history (`docs/reference/native-compaction.md:31-35`). It is not a reason to delete/hide historical attachments. Truly unavailable native media remains unavailable; no source-file substitution or extra archive is introduced.

## 2. Decisions For Review

This is the single primary-owned adopted-decision list. `used` records implementation of the choice; proof and primary acceptance are separately recorded in section 14. The user supplied the behavioral choices; narrowly necessary implementation defaults are called out explicitly. Section 12 preserves the historical source-stage finishing issues.

| ID / state | Adopted decision, rationale and follow-up |
| --- | --- |
| D1 / used | Use native human descriptions and typed provenance for compact notices, with existing OCA disclosures/full copy. Unlike TUI hiding, otherwise-undescribed internal synthetics render as collapsed **System message**. Preserve model-facing bodies and current/selected identity. |
| D2 / used | Open attachment/result entries from **retained native contents**, through a fresh managed temporary copy and existing host/default-app routing. Ordinary repository links open actual targets. No preview engine, writeback, original-file reread or temporary-path reuse. Successfully handed-off copies have no automatic deletion deadline because document-close acknowledgment is absent. |
| D3 / used | Picker/Ctrl+T choices are draft UI state; submission captures the final target before awaiting. Keep native session-owned selection, null/default variant semantics and genuine native switch notices. Default: public imperative setters and `CurrentRunTarget` remain committed-state APIs, not silently redefined draft APIs. |
| D4 / used | One typed editable-prompt representation serves submission, recall, action restoration and host persistence. Native-message undo/fork restoration follows TUI provenance rules; recalling an already-editable draft preserves that draft's own URI/bytes. Include structured submitted-history persistence and structured SampleHost unfinished drafts; no Stash. |
| D5 / used | For phase-one features, selected compacted history uses the same rendering, disclosures, copies/opens and eligible source-message actions as current history. Only the existing compaction wrapper/single-open-region presentation differs. This supersedes blanket historical prohibitions only on the reached features, not native action eligibility. |
| D6 / used | Manual Stop uses native TUI interrupt with `resume:true`, without clearing the inbox. Eligible steering/control work may resume; queued next-turn input stays parked in that drain. Existing compaction pause remains authoritative and is not released by Stop, background results or a synthetic wake. Default steer stays; no new delivery UI. |
| D7 / used | Direct/routed Always sends native `always`, uses only proposed save patterns and the owning native project, and retains native configured-deny precedence. Remove session-rule emulation. Child Reject uses the TUI optional-feedback stage; blank feedback remains plain rejection and Cancel sends nothing. |
| D8 / used | **Explicit user choice: Reset private session overrides.** Once per upgraded OCA private database, clear **all stored session-level permission overrides**, including intentional allow/ask/deny overrides. Preserve conversations, global/project configuration, native project-saved grants and display history. Never reset nonprivate databases or clear again on attach. This resolves early unmarked-grant ambiguity without guessing ownership or retaining legacy behavior. |
| D9 / used | Explicit user filesystem paths use OS home; automatic private config/credential discovery and application state retain their private anchor. Trace every consumer rather than replacing one global value blindly. Preserve normal nonprivate behavior and process HOME/XDG/tool environments. |

D8 is a deliberately reviewable data subtraction: it may remove restrictive overrides as well as allows. Thereafter configured/native project policy governs, so the visible effect is not necessarily only more approval prompts. It does not promote any old grant into project scope. Transaction rollback protects failed application; after a successful reset, removed overrides are not reconstructed by a compatibility layer.

## 3. Ownership And Integration Shape

| Owner | Responsibilities in this unit | Explicitly not its responsibility |
| --- | --- | --- |
| Native OpenCode | Canonical messages/bytes/provenance; project grants/evaluation; fork/revert/inbox/compaction; one-time private permission reset; filesystem/discovery home split. | Avalonia rendering, host shell-state policy, another session scheduler. |
| Core | Minimal typed notice, retained-file, editable-prompt, approval and action/navigation facts. Evolve existing contracts; avoid raw native JSON in UI-facing contracts. | Storage engines, OS launching, parsing configuration or implementing permissions. |
| Runtime | Live/HTTP normalization equivalence; catalogs including skills; canonical source lookup/restoration; native action/approval/Stop calls and existing identity/lifetime guards. | Reimplementing native grant matching, history mutation or queue scheduling. |
| Controls | Draft editing/selection/history interaction, shared transcript templates, contextual action dispatch, temporary-copy preparation and existing external-open routing. | A separate persisted transcript, sample-only runtime recovery, global credentials. |
| SampleHost | Existing pane navigation and single-writer shell persistence; typed draft/history payloads and failed-start/close preservation. | Native-message parsing or a shared sample orchestration engine. |

Keep bindable state thin; put nontrivial conversion/projection/I/O logic in narrow owning functions/helpers. Retain real framework/lifecycle boundaries. No DI/manager/service hierarchy is justified merely by the number of features.

Only two additional boundary needs are established: a typed draft handoff shared by real consumers, and a small retained-file copy preparation owner around filesystem/OS handoff. Native current/selected transcript endpoints already hydrate stored bytes. Native retained-row fork/revert already works across compaction boundaries. Neither a new media protocol nor a new upstream action subsystem is indicated.

## 4. Implementation Design

### 4.1 Shared native notice and transcript projection

Carry native message kind, short description, previous/current target facts, skill identity/name and instruction-source metadata through one normalized semantic path. Keep complete notice text in its existing canonical message body. Fix live reduction to match `U/packages/core/src/session/message-updater.ts:94-194`, including instruction-update descriptions derived from `delta`, genuine skill messages and location-switch messages. HTTP hydration, live events and selected-region projection must produce equivalent semantic facts.

- Use native short labels for instructions, skills, restart and selection/move facts. Group consecutive instruction **loads** by native file provenance/distinct files, preserving underlying message IDs and complete per-message bodies. Instruction updates/removals need not be falsely classified as loads.
- Use existing disclosure behavior for body-bearing notices, including the deliberate **System message** fallback. Pure typed facts without a native text body stay compact; do not fabricate an empty expandable body or raw-JSON inspector.
- Retain typed background-result handling, full copy and exact child navigation. Visible host context remains a different semantic kind. Do not infer kinds by parsing prose or broadly hiding all system/synthetic content.
- Suppress only the repeated terminal failure display already represented by the matching last failed step/compaction in that native interval. Keep canonical idle/error/retry facts; no conversation-wide error-text deduplication. Existing successful empty-idle filtering stays.
- Keep a single renderer/projection for current and selected content. Stable disclosure/source keys, scroll anchoring, off-thread body preparation, hidden-presentation deferral and stale-work retirement remain. Update affected fingerprints and size accounting for new semantic fields rather than serializing raw native payloads into UI keys.

Primary repair entry points: `R/OpenCodeNativeSessionState.cs:230-340,508-605`; `V/OpenCodeMessageRenderState.cs:280-358`; existing disclosure types/templates. Do not patch only SampleHost or only reattached history.

### 4.2 Retained file contents, provenance and default-app opening

Represent retained content separately from original provenance and ordinary links. Preserve native MIME/name/description/source/mention facts for prompt files and ordered text/file tool results. User-file normalization currently loses provenance and tool normalization drops file items (`R/OpenCodeNativeSessionState.cs:562-563,654-690`). Keep tool files under the actual tool/message owner and in source order; do not append a guessed text link and discard the file.

The three meanings must remain distinct:

| Operation | Authority |
| --- | --- |
| Open retained attachment/tool result | Actual native retained bytes, potentially normalized image/range/listing contents. |
| Restore native prompt for undo/fork | TUI source rules: original `source.uri` when URI-originated; retained inline contents otherwise. |
| Open ordinary source-code/file link | Existing actual-target resolution and host mapping. |

Current and selected transcript routes already hydrate native blob storage (`U/packages/core/src/session/history.ts:161-168,374-437`). Reuse those contents. Do not add opt-in media-reference negotiation/cache solely for this feature. A reference-only generic tool URI is not proof of a retained snapshot: preserve it as a reference, never fetch its present-day file/URL and call that historical content. Missing native media stays explicitly unavailable.

On explicit attachment activation, the reusable Controls path captures the originating payload/source identity, prepares a **fresh** host-local copy off the UI thread, closes its writer, rechecks lifetime and then uses existing HostBridge → event subscriber → default OS launcher precedence (`V/OpenCodeControl.Transcript.cs:1421-1466`). Native bytes/provenance and temporary paths never overwrite one another. A later open starts again from native bytes, not an edited previous copy.

- Use a unique application-prefixed directory under the host process's temporary root and generated file stems. Native display names cannot choose directories or become executable suffixes. Derive a document/media extension from retained MIME; text/listings use a text extension, unknown contents use a neutral extension with an honest association failure rather than a viewer fallback. No contents are executed by our own code.
- Mark the prepared path as **host-local retained copy** in contextual opening facts. A Windows UI copy is local even when bytes came from managed WSL. Update DebugHost's reached managed-WSL suppression accordingly; ordinary Linux source targets still require host mapping.
- Cancel/drain unfinished preparation on the originating owner’s retirement. Before handoff, delete only that operation's failed/cancelled partial copy. Once a host callback or OS dispatch begins, retain the copy: a callback can launch and then throw, and a returned process may be a broker.
- Do not delete handed-off files on collapse/reset/shutdown, infer document closure from file locks/process exit, or invent a timer/janitor. Later host/operator/system temp cleanup owns removal; there is **no guaranteed deletion deadline**. Copies are not indexed for history, saved into session snapshots or treated as a backup.
- Keep payload bytes/data URIs out of target strings, diagnostics, error text and DebugHost logs. Use safe display names; failures use the existing selectable error surface. OS association opening is not a sandbox or proof of native Windows behavior.

### 4.3 Draft target selection and complete submission

Use one control/session-owned next-submit selection with per-agent remembered choices during that UI lifetime. Picker/provider/model/agent/variant changes and Ctrl+T update this state synchronously; they must not POST native selection merely because a choice changed. Derive available variants from the draft model and preserve the semantic-null Default option.

`SyncCapabilities` currently rewrites picker state from committed capabilities (`V/OpenCodeControlViewModel.cs:2118-2196`). Reconcile catalogs/native echoes without erasing a newer dirty selection. Seed from the existing host/native resolved target; when no draft override exists, follow committed state. Do not introduce a persistent global preferences system. Existing public imperative setters remain immediate native operations and update the draft baseline deliberately; `CurrentRunTarget`, exact-session target persistence and existing context diagnostics remain committed/native facts. Message footers remain per-message facts.

Capture full text/parts/attachments plus agent/model/variant/delivery **before any await**, including automatic startup. Prepare the captured native selection in TUI order before normal prompt/command admission, avoiding redundant agent requests and letting native unchanged-model selection be a no-op. Existing shell/control-action special semantics stay explicit; do not commit drafts accidentally for `/new`, empty Enter or an action that does not submit that selection.

Use the complete structured submission whenever options or structured content are present. Eliminate the text-only branch that discards Model/Agent/Variant/Delivery (`V/OpenCodeControl.axaml.cs:1010-1017`). Unsupported host-supplied session capabilities reject explicitly rather than silently dropping options. Ordinary UI sends still steer; already-existing programmatic delivery support is not removed.

Success, failure, startup delay and native event echoes are owned by the captured session/lifecycle/draft revision. A completed old send cannot clear or restore over newer typed content or target edits. Do not fabricate an applied-switch transcript notice: actual native events own it, including separate agent/model changes. No blank-Enter behavior or per-queued-item model scheduler is added.

### 4.4 Typed editable prompts, skills, history and persistence

Evolve/reuse Core's prompt contracts so one editable payload preserves **complete editor text**, typed files with URI/bytes and source provenance, agent/skill IDs, descriptions and mention ranges. Keep native wire conversion in Runtime and editor-range conversion in Controls. Stop reconstructing selected identities from display names or concatenating only text parts into a different wire string. Append operations must shift ranges correctly for the actual editor/native encoding; prove Unicode and duplicate-name cases.

Distinguish two conversions, following `T/prompt/codec.ts:14-60` and `T/component/prompt/local-attachment.ts:49-70`:

- **Already-editable history/unfinished draft:** preserve its captured representation exactly. A draft may own captured inline bytes and also retain original source provenance.
- **Native message restoration:** URI-originated files restore the original URI, including range parameters; inline hydrated attachments restore owned data bytes. Temporary open-copy paths are never used for resubmission. If a reached source supplies a media reference, resolve it before an action can release its blob; current transcript hydration normally avoids that extra read.

Apply that distinction at attachment intake too: TUI local-file capture can retain bytes plus local provenance, whereas a file/reference mention remains a reference. Mirror the existing TUI local-server versus remote-server rule when sending provenance; a Windows-host path is not automatically a valid source URI for managed WSL or an external server. Clipboard/drop/picker data, stored native source metadata and ordinary file mentions must not be conflated merely because all have a display filename. No new path-mapping service or extra paste-size limit is required by this plan.

Add explicit skill catalog/mention support using native `/api/skill`, `skill.updated` and prompt/command `skills`. Preserve captured-location/stale-result catalog discipline. Native preparation owns current skill loading and unavailable-ID rejection; do not inject skill text or immediately activate a skill just because the user selected a mention. Connect the same complete payload through ordinary sends, active follow-ups and existing server commands; unrelated TUI plugin commands remain deferred.

Replace text-only recall slots/equality with structured live/edited/submitted drafts. Attachment-only and skill-only entries are real input; deduplicate consecutive history entries by the complete editable payload, not text alone. Match TUI structured prompt/shell/server-command history while excluding local navigation-only actions that are not prompt submissions. The existing 50-entry oldest-first eviction remains; no Stash is added.

For persistence, reuse host-approved storage and the existing SampleHost single-writer shell-state save owner. Store per-pane unfinished drafts and a host-owned structured submitted-history collection shared by its interactive panes, rather than letting multiple controls independently write a common file. Controls exposes only the narrow typed import/export/notification connection needed by those current consumers; Runtime does not gain a history store. Without a host persistence choice, the reusable control retains an in-memory history. Respect SampleHost's no-state/reset/custom-path choices. Persisted data can include attachment contents, as explicitly discussed with the user.

Keep existing shell layout/session bindings and load recovery; normalize previously saved text-only drafts into text-only instances of the structured value at the existing load boundary, then write the one current shape. This is narrowly for preserving current saved user drafts, not a parallel old editor, version bridge or permission compatibility path. Reuse revision/change tracking so unchanged base64 bodies are not repeatedly cloned/serialized on the UI thread merely to detect a change.

Repair the reached lifecycle path end-to-end: preserve captured structured drafts on startup failure/cancellation, existing workspace reset, submission failure and partially failed close/shutdown. A lifecycle-cleared empty composer must not overwrite the pre-close draft if the window remains open after another pane or disposal fails. Keep the existing atomic write/temp/flush/replace owner and surface save failure; no silent attachment dropping or truncation. Ordinary stored session references remain schema-3/body-free.

### 4.5 Undo/fork restoration and touched compacted-history parity

Native fork/revert finds retained rows by session/message ID, not the latest compaction window (`U/packages/core/src/session/revert.ts:83-111`; `U/packages/core/src/session.ts:349-392`). Existing artifact source already stages an archived boundary via HTTP (`RT/NativeArtifactTests.cs:391-400`). Use that foundation.

Replace the current-only/blanket-read-only chain coherently: Runtime source validation and advertised eligible IDs; selected-history action projection; nested view-item action rewriting; Controls source lookup/context dispatch; action result/navigation payload; SampleHost exact fork-pane seed. One source-identity/eligibility owner must recognize **retained, delivered user messages** from current or selected history. Pending inbox projections are not native fork/revert boundaries and must not acquire pending-management UI by accident. Retired/wrong-session/stale sources reject before mutation.

- Undo first prepares the restored prompt, follows the TUI interrupt/wait/stage route, and only after successful staging appends to the originating session's **then-current** draft, preserving text, attachments and shifted mentions. No automatic resend or eager revert commit; native Redo/next admission keep their ownership.
- Selected-message fork prepares its seed before native fork, returns the new exact identity plus typed seed through existing navigation, and initializes the destination composer without altering the source draft. Full-session fork has no excluded prompt to seed. Failed restoration/fork does not clear drafts or create a knowingly incomplete seeded fork.
- Match TUI's missing-media distinction where the native representation identifies that condition: Undo may omit specifically unavailable stored media with a visible warning; selected fork fails instead. Other read failures fail the action. Do not turn arbitrary errors into missing-media success or reread the original as a snapshot fallback.
- Permit phase-one disclosures/copy/file opening and eligible Undo/Fork on selected retained rows with the same templates and keyboard paths. Ordinary source links remain actual-target opens in both views. Do not globally enable every action by flipping a blanket flag: latest-failure Retry, busy/identity rules and unsupported actions remain governed by their real eligibility, not by where a row is displayed.
- Preserve one selected region and its compaction bar, single Runtime presentation owner, canonical sequence/watermark checks, cancellation/drain and stale-work retirement. Revert/Redo/commit must reconcile both current and selected owners so removed content/actions cannot remain clickable.

No compaction algorithm, transcript-body database, archive reader or historical execution emulator is added. `keep:false` leaves stored history available; custom auto-continue pause and summary semantics remain unchanged.

### 4.6 Pending status and manual Stop

Project native Starting/Steering/Queued/Stranded facts into the existing pending adornment/help instead of the hardcoded Queued label. Keep background-result pending consumption distinct from job completion; no new status-derived scheduler or queue panel is introduced. Default sends steer.

Manual Stop calls native interrupt with `resume:true` and removes the blanket inbox-delete loop (`R/OpenCodeRuntimeSession.cs:605-617`). Native `U/packages/core/src/session/execution.ts:162-178` resumes eligible steering/control work but does not drain ordinary queued next-turn prompts. Do not change shutdown/disposal into this manual action or automatically retry an uncertain interrupt. Preserve the separate `SessionContinuation` gate: older queued input, synthetic/background results and forced resume cannot release a compaction pause; fresh explicitly admitted user input follows the existing native rules.

### 4.7 Native project approvals, feedback and one-time clean cut

Direct replies send the actual native decision without PATCHing session rules. Routed replies pass the decision to the **child's actual Location** permission service, retaining exact invocation/prompt/tool, pending-wire-fact, generation and session guards. Native project identity—not pane/tab identity—owns saved grants. Native configured-rule evaluation precedes saved grants; do not replace it with an invented “any deny anywhere wins” algorithm. Native Always saves only nonempty proposed patterns and reevaluates pending requests in that Location; do not promise immediate cross-Location settlement or add polling.

Extend normalized request facts to include proposed saved patterns, explanation and enough owner/scope context to accurately display the grant. Offer Always only when native save patterns exist; remove the fallback from absent `save` to current resources. Guard against changed displayed request facts, including the new fields. Approval-manager rows must not manufacture an identity-only object and mistake it for the displayed immutable request.

Use the TUI optional-feedback stage for a **child-owned** request, whether routed through the parent or directly attached. Top-level Reject remains immediate. Child Confirm permits blank text (plain rejection), nonblank feedback uses native correction semantics, and Cancel/Escape sends no reply. Capture the exact request/lifecycle; a replacement request cannot inherit old feedback. Manager Reject enters the same editor rather than a second sample dialog. Direct/routed APIs already accept `decision.Message`; populate confirmed selected-response display history without fabricating feedback/actor provenance for requests automatically settled by native batch behavior.

**Data reset authorized during planning:** early native builds wrote unmarked allow rules, so matching them against display history cannot establish ownership. The user chose **Reset private session overrides**, not “identifiable grants only.” Implement one transaction using the existing native database upgrade owner, before recovery, schedule/admission or session execution can use old rules. In the trusted OCA private-profile context, reset the stored `session_v2.permission` overrides for all existing sessions; commit the completion marker atomically with the reset. Include marked/unmarked allow rules and intentional session ask/deny overrides, as authorized. Subsequent legitimate native session overrides must survive every later start/attach.

Establish the private-mode/database boundary from the existing trusted isolation/boot context, never folder spelling, session title or client-supplied metadata. Normal/nonprivate native profiles must not be reset. Test both sides of that guard, including reopening the same database after completion. Preserve native project-saved permissions, all global/project configuration, session/message/part/inbox/compaction data and `ocaApprovalHistory`. A failed migration must roll back and block that profile's admission rather than run with a partial reset. Do not add attach-time compatibility filtering or a blanket migration affecting ordinary native databases.

Remove both grant emulations, the custom inheritance-marker schema/generated surface and child/fork filters, and the “native once cannot downgrade local Always” exception. Retain ordinary native session-policy inheritance. Old display history remains historical evidence, not an effective grant or newly project-scoped permission; no history matching authorizes actions. This is a clean subtraction plus one-time authorized reset, not a retained legacy permission mode.

### 4.8 Filesystem home versus private discovery/state

Use two **semantic inputs**, with the smallest internal representation that fits current services: OS filesystem home (preserving existing test-home overrides) and the current private implicit-discovery/state anchor. Do not rewrite process HOME/XDG or ordinary child/provider environments. Outside private mode, preserve normal native behavior. Avoid creating a new public path API or accidentally exposing internal fields through CLI debug-path spreading.

| Reached producer/consumer | Required classification |
| --- | --- |
| `U/packages/core/src/file-access.ts:68-77` and callers | Real filesystem home for read/write/edit/patch, search paths, shell directories, explicit OpenCode move targets, image paths and schedule directory checks; include edit lock-key/source/move-path consistency. |
| `U/packages/core/src/config/plugin/agent.ts:83-85,121,140-160` | Real home for path-action `~`/`$HOME` rules. Do not rewrite raw shell command patterns. |
| `U/packages/core/src/session/move.ts:80`; config plugins `worktree.ts:28`, `skill.ts:97`, `reference.ts:35` | Real home for explicit user-configured destinations/sources. |
| `U/packages/core/src/config/plugin/instruction.ts:99` versus `:38-40` | Explicit instruction path/glob expansion uses real home; implicit ancestor discovery retains its intended private stop boundary. These are distinct consumers in one file. |
| `U/packages/core/src/config/discovery.ts:69-104` | Keep private global `.agents`/`.claude` roots and intended project discovery. Prove alias/ancestor re-entry does not accidentally import real-home global configuration. |
| `U/packages/core/src/plugin/plan.ts:31` | Keep private generated-plan storage and matching permission/reminder together. |
| `U/packages/core/src/plugin/provider/amazon-bedrock.ts:28-29`; `google-vertex.ts:63-72` | Keep implicit credential/config probes at their existing boundary. Explicit user paths such as `CLOUDSDK_CONFIG=~/...` use filesystem-home semantics. Preserve other existing branches/explicit environment settings; a home change is not authority to redesign Windows APPDATA discovery. |
| `U/packages/cli/src/services/updater.ts:190-195`; `U/packages/cli/src/commands/handlers/uninstall.ts:29,120-145` | Preserve existing private implicit installation/shell-profile discovery. Do not broaden private-mode mutation of real-home installations/profiles; no uninstall execution is part of this task. |
| `U/packages/cli/src/server-process.ts:51-52,68,91` | Preserve private service-mode rejection and normal service working-directory/installed-image behavior. |
| `U/packages/tui/src/app.tsx:347`; `U/packages/cli/src/commands/handlers/mini.ts:41` | Real filesystem/display home for completion, move expansion, path abbreviation and workspace/location presentation; state/log paths stay private. Trace downstream context consumers. |
| `U/packages/cli/src/commands/handlers/debug/paths.ts:12-20` | Reconcile the meaning of the existing home output; do not accidentally expose new internal properties by spreading the Global service. |

Already-OS-home consumers such as explicit `{file:~/...}` substitution, shell parsing, Git configuration and filesystem protection must not be redirected into the private profile. Use isolated fixtures with deliberately distinct roots; no trial-and-error against real credentials/configuration. A newly discovered consumer must be classified by its actual purpose before editing, not assigned by directory or name alone.

## 5. Scoped Contract Changes And Terminal Subtraction

The approved choices supersede only the reached current promises: session-local Always in `docs/reference/control-contract.md:120-126` and background B3; stop-and-clear at `:93`; no draft restoration at `:114`; volatile/text-only recall at `:155`; and selected-history blanket action/open restrictions in `docs/reference/transcript-projection.md:21,73`. They do not supersede exact child identity, private auth/profile, compaction pause, source body authority or native action eligibility.

Before replacement code, confirm any required candidate-baseline integration, then remove these task-scoped obsolete mechanisms. Temporary source breakage is acceptable; do not stabilize them with shims first.

- Session PATCH-plus-once grant owners, resource fallback, custom noninheritance marker/filtering, delayed-once emulation and assertions requiring old grant semantics.
- Lossy notice/file normalization, file-payload-as-target/diagnostic treatment, and duplicate terminal display projection.
- UI picker/Ctrl+T immediate-mutation paths and capability-refresh overwrites of draft choices; the text-only structured-send branch that drops options.
- Text-only editor/history/draft mirrors and lossy mention reconstruction; disconnected undo/fork draft handoffs; blanket historical prohibitions on phase-one eligible actions.
- Manual Stop's wholesale pending-inbox deletion.
- Private discovery-home reused as a filesystem expansion value; fix all reached consumers rather than retaining an alternate accidental-home route.

Retain native engines/stores, current event hub, canonical history readers, exact-sidecar launcher, shell-state atomic save owner, ordinary-link opener/host precedence, normal framework bindings/lifetimes and unrelated public optional capabilities. No general Share/Unshare deletion, sample orchestration project, extra body store, compatibility aliases or generated-client rewrite belongs to this subtraction.

## 6. UI Affordance Precedent Brief

**Reference and local basis:** matched full TUI notice/grouping, selection, prompt restoration and child-rejection flows; current OCA generated-context/background disclosures, filename/Open rows, wrapping tool targets, selector flyouts, approval card and question text entry. Relevant sources: `T/routes/session/group-view.tsx:234-262`, `T/routes/session/index.tsx:2060-2154,2436-2460`, `T/routes/session/permission.tsx:233-255,272-403`; `V/OpenCodeControl.axaml:320-345,673-710,882-923`.

| Surface | Selected pattern and interaction |
| --- | --- |
| Native notices | Existing `ocaChrome toolDetailToggle`, +/- marker, collapsed short label, complete selectable expanded body and Copy. No new icon or always-visible body preview. Consecutive instruction grouping preserves individual full bodies/identities. Correct the generated-context wording rather than calling native system instructions ordinary visible history. |
| Retained files | Existing filename/open-card vocabulary as one focusable activation surface, with concise **Open copy** wording and original display name. Tool files stay inside their tool disclosure. No nested interactive button, preview or extra toolbar. Filename ellipsis/full tooltip and wrapping use existing patterns, not a new length/count cap. |
| Selection and skills | Existing selector flyouts and Ctrl+T; only draft/commit semantics change. Skills join current typed mention suggestions/chips. No queue selector, Stash, new global settings UI or delivery panel. |
| Child rejection | Temporarily replace the existing approval card content with optional feedback text plus Confirm/Cancel. Reuse card resources and existing editor focus-return patterns; no permanent extra row, icon or modal. Approval-manager entry shares this editor. |
| Pending status/history | Existing adornment with native-derived text/help; same phase-one row templates/actions inside the existing compaction bar, with one expanded region. |

Preserve current density/resources: FontSize 12 for notice labels, disclosure spacing 2, toggle gap 6, marker width 8, detail padding `4,2`, transcript text padding `3,0,3,2` and inline-action margin `0,0,8,0` (`V/OpenCodeControl.Resources.axaml:131-154`; Avalonia layout values are DIP). These are reused styles, not new technical limits. Use existing semantic colors in touched file/feedback surfaces rather than extending hard-coded palettes.

Accessibility is part of each path: Enter/Space activation, visible keyboard focus, accurate expanded/collapsed names, full-text copy, name/tooltip/help that distinguishes a retained copy from an original target, and feedback Enter/Confirm versus Escape/Cancel equivalence. Reject stale/disabled actions without changing session/region focus. Do not steal focus on incoming notices; preserve scroll anchors during expansion. Normal/narrow, light/dark, hover/focus/disabled states require executable/headless proof and direct snapshot inspection. Manual visual/assistive validation is **not run**; formal accessibility certification is not claimed.

## 7. Limits, Lifetimes And Deliberate Defaults

| Boundary / ownership | Trigger and behavior | Effect, reversibility and proof |
| --- | --- | --- |
| Submitted history: existing 50-entry count | Host-owned structured collection evicts oldest entries after admission to history, matching TUI count. | Old recall entries disappear, not native messages. No new per-body byte cap. Prove full-payload dedup, eviction and multi-pane use. |
| Native attachment admission: existing 20 MiB decoded bytes per non-reference file | Native producer rejects oversize input; no truncation. | Unchanged native contract, not a UI/history/temporary-file retention cap. A 20 MiB binary is about 26.7 MiB base64 before JSON; exercise realistic payloads. Do not import TUI's separate 32-path/20 MiB-per-paste limits as new OCA restrictions. |
| Host autosave: existing 1 s observation, 2 s idle, 12 s maximum observed unsaved age | Existing host owner schedules capture/save and forces it on export/close. | Scheduling cadence, not crash-proof durability. Preserve previous valid file on failure and captured drafts across failed lifecycle operations. No new polling loop. |
| Session snapshots: existing schema 3 / 8 MiB envelope | Remain body-free exact-session references. | Do not use this as a draft budget or put attachments/history into snapshots. Shell draft data is separately host-owned. |
| Temporary open copies: explicit user action | New unique copy; pre-handoff failure/cancellation cleans owned partials; post-handoff copies remain for host/operator/system temp cleanup. | Edits cannot update source/transcript; reopen is pristine. No TTL, aggregate cap, janitor or document-close claim. Verify continued file existence after control retirement using a recording launcher; real app association is operator proof. |
| Private session override reset: one-time authorized upgrade | Trusted private context plus uncompleted migration; clear session overrides and record completion in one transaction before admission/recovery. | Intentional permission-state loss, including deny/ask overrides. No automatic reversal/promotion or recurring reset. Prove atomic rollback, reopen idempotence, private/nonprivate separation and survival of new post-upgrade overrides. |
| Home separation | Consumer purpose selects filesystem home versus existing private discovery/state anchor. | No environment rewrite or new public profile. Reversible source change, but never silently move/copy/delete user config. Verify both private and nonprivate fixtures and all reached classes. |

The data reset is the only newly authorized persistent native-data subtraction. Other new persistence is the explicitly requested editable history/drafts. No deployment or real-profile modification is performed as part of planning or fixture-based development; activation on a real profile must disclose the one-time reset before the operator starts the upgraded owner.

## 8. Construction, Phase Ownership And Proof

Default next primary: **`build`**, after an explicit implementation request. Reuse this retained task workspace, recheck current authority/tips/status, and perform any then-required local candidate integration with normal ancestry/provenance rules. No source integration was needed for this planning pass.

Recommended construction order is dependency-based, not separate acceptance islands:

1. Establish the normalized notice/file/editable-prompt/action/approval facts and identify the final subtraction against actual callers. On the executable-owning route, run the smallest representative falsifier before expanding the mechanism.
2. Complete native private upgrade, home separation and native permission replies/feedback; preserve upstream generation/type checks when schema/HttpApi changes. In parallel only if ownership is genuinely separate, complete the shared C# draft/selection and transcript foundations against those contracts.
3. Connect Controls and both affected hosts end-to-end: notices/files, selection capture, history/skills, undo/fork seed, structured persistence, selected-history eligibility and manual Stop. Keep tightly coupled contracts/consumers with one integration owner; directories alone do not justify parallel writers.
4. QA/executable owner finishes cases, docs, visual proof and current-RID artifact validation. Commit clean upstream changes, align the parent gitlink/pins in a local candidate before SidecarEnsure, and finish the complete local upstream-plus-parent handoff without publication.

**If a coordinated implementation/QA route is explicitly selected:** implementation must supply all substantial mechanisms and central connections in sections 4.1-4.8, including migration/profile gating, temporary-copy ownership, typed draft persistence/failure preservation, selected-history actions and host navigation. Stubs, interfaces without consumers or current-only happy paths are not a foundation. Ordinary defects, exact test migration, visual finishing, docs and unrun runtime proof become required QA Starting Issues; source readiness is not runtime acceptance. QA autonomously finishes those details, but a genuinely absent substantial system or necessary architectural departure requires the primary's human checkpoint. Do not bounce routine repairs back or disguise a missing mechanism with a fallback.

### Flat Acceptance And Falsifier Matrix

All executable rows are **not run** in planning. Use deterministic application fixtures/scripted providers, not LLM-based evaluation of prompts/agents.

| ID | Required observable result / earliest representative falsifier |
| --- | --- |
| A1 | Feed equivalent instruction-load/update/removal, skill, described/undescribed synthetic, selection/move and paired-failure facts through live reduction and HTTP hydration; compare semantic rows, complete bodies and dedup behavior. Repeat in selected compacted history. No new empty-idle rail. |
| A2 | Real headless controls show compact/disclosed notices, full-copy content, proper grouping/labels, keyboard/focus/scroll stability and matching current/selected presentation in normal/narrow light/dark captures. No preview, queue or stash chrome. |
| A3 | Normalize retained prompt/tool PDF/image/text bytes; change/delete the original; activate the production open path with recording launcher and inspect the actual file. Edit it, reopen, and prove pristine new copy plus unchanged native/source content. Include unavailable/malformed content, unsafe names, cancellation, post-handoff lifetime, diagnostics exclusion and host/event/default precedence. |
| A4 | Repeated picker/Ctrl+T changes cause no native writes until nonempty submission. Capture final target before held startup/HTTP; preserve null Default, per-agent choices and options on text-only sends. Delayed success/failure/echo cannot overwrite newer drafts. Committed target/context/footers remain accurate. |
| A5 | Exact structured payloads preserve text/ranges, file provenance, inline data, agent and skill identities through ordinary/active/command admission, history recall and append. Include duplicate names, Unicode, attachment/skill-only input and source file changed/missing before resend. |
| A6 | Invoke C# public Undo/Fork from a retained selected region, not only raw HTTP. Prove exact delivered source ID, structured result, Undo append, fork destination seed and untouched source draft, Redo/commit reconciliation, missing-media behavior and rejection of pending/stale/foreign/retired identities. |
| A7 | Persistent structured history/drafts survive restart and multi-pane updates with complete-payload changes. Prove atomic save failure, startup failure/cancellation, workspace reset, and actual control clearing followed by disposal/other-pane failure without later autosave erasing the captured draft. Preserve existing layout/session bindings and body-free snapshots. |
| A8 | Held native execution plus pending steer/queue/control input: manual Stop sends `resume:true`, performs no inbox deletion, resumes only native-eligible work and labels remaining pending input honestly. Separately prove automatic/manual compaction pause and background-result preservation under `auto_continue:false` and `keep:false`; Stop/old input does not release the pause. |
| A9 | Direct and routed Always use actual `always`, no grant PATCH or invented resources. Verify proposed patterns, project reuse across new/sibling sessions, same-Location pending reevaluation, configured denies, moved child's owning project and unchanged exact request/invocation guards. No immediate cross-Location settlement promise. |
| A10 | Synthetic private database contains marked/unmarked/intentional allow/ask/deny session rules, saved project grants and unrelated content. First startup resets only the authorized session column before recovery/admission; rollback is atomic, repeated startup is a no-op, new later overrides survive and nonprivate database remains unchanged. |
| A11 | Direct-child, routed-child and manager rejection enter one captured feedback flow. Empty/nonempty Confirm yields native decline/correction and expected batch behavior; Cancel/Escape makes no call; replacement/lifecycle changes cannot receive old text. Top-level immediate Reject and truthful history attribution remain. |
| A12 | Distinct fixture OS/private homes exercise every consumer class in 4.8, including explicit path expansion, source/move/lock consistency, global-discovery/ancestor re-entry negatives, private plan/credential/install defaults, CLI/TUI/Mini displays, nonprivate behavior and unchanged tool HOME/XDG. No real profiles/credentials are read. |

Existing starting points include `NativeProjectionTests`, `NativeBackgroundResultTests`, `NativeCatalogActionTests`, `NativeDirectInteractionTests`, `NativeChildTests`, `NativeArtifactTests`, `NativeChildArtifactTests`, `NativeHistoryTests`, `NativeCompactionPolicyArtifactTests`, `NativeRestartArtifactTests`, Controls composer/projection/headless tests and Zellij shell-state tests. Existing assertions encoding deliberately replaced behavior must be updated, not suppressed or used to reinstate it. Native package tests include permission, migrations, file-access/config/global/private-environment and retained-history cases.

Final executable route: appropriate solution build; `bash scripts/run-fast-tests.sh`; exact failing-test reruns after repairs; all matching slow groups through `bash scripts/run-slow-tests-with-sidecar.sh` (at least reached RuntimeSidecar, RuntimeLifecycle, TranscriptRendering/Scroll and ControlRichSurface paths, or full helper-driven all-slow). Do not report an empty filter as proof. Upstream public schema/HttpApi changes require `bun run generate` from `packages/client`; use package tests/typechecks and canonical root checks under upstream guidance. No dependency install, hook bypass, deadline expansion, provider call or interactive app launch is implicitly authorized by this plan.

Runtime claims require the exact newly selected current-RID custom artifact, not only fake-server tests or the old pin. Windows/managed-WSL association opening, external-file usability after frontend closure and interactive desktop UX remain separate operator-owned checks; WSL must not invoke Windows interop. Missing operator proof blocks only those claims, not source foundation or already-proved local behavior.

## 9. Required Documentation And Completion Record

The implementation/QA owner updates current truth, control contract, transcript projection and affected sample documentation in the same substantive change. Record the intentional differences (inspectable internal notices, snapshot-copy opening, structured host draft persistence), native permission/Stop choices, private-only one-time reset/loss, the full home classification and temporary-copy retention limitation. Update API callers/examples and plan routing where needed; add a durable product decision for changed policy. Do not rewrite historical evidence or claim this plan changed the running product.

A complete foundation includes all affected DebugHost/host bridge/diagnostic consumers, not only Zellij. Final local handoff must preserve upstream/parent history and exact pins, summarize changed preview APIs and recorded proof, and retain the task worktree. Internet publication, shared/protected integration and cleanup remain separately authorized operations.

## 10. Flat Done Ledger

| Item | State | Evidence / next owner |
| --- | --- | --- |
| Original full parity investigation and retained research | completed | Product baseline and F01-F26 evidence retained below; original docs-only commit `2a3f4d5e3`. |
| User phase-one scope and behavior reconciliation | completed | D1-D9; removed features explicitly excluded. |
| Permission reset ambiguity | completed | Explicit user choice **Reset private session overrides**; no live data changed. |
| Mechanism consultation and primary synthesis | completed | Native reuse, historical eligibility, draft/byte lifetimes and home consumers resolved; source-only. |
| Phase-one plan authoring | completed | Operative sections 1-9; no product edits. |
| Final document checks and owner reconciliation | completed | Operative plan read back against user decisions and consultation evidence; whitespace/conflict/source-reference checks passed. The final task-branch commit supplies the durable plan handoff. |
| Implementation foundation | completed (source stage) | Coordinator confirmed major capability coverage at product candidate `901effd79`; historical starting issues are closed by section 14's bounded QA evidence. |
| QA/tests/docs/artifact/visual finishing | completed; accepted by primary for bounded local scope | A1–A12 reconciled at parent `0ffa5782d` / native `1102e0fbb1`; targeted descendant-alias verification is clean. Final build/fast and canonical all-slow 96/96 passed. Section 14 owns the acceptance receipt and preserved failures/limits. |
| Windows/interactive association, provider/account, assistive and deployment proof | not run; outside local acceptance | Separate authorized operator context; no live-profile activation/reset. |

## 11. Manual Blocker And Bypass Ledger

| Item | Status | Effect / disposition |
| --- | --- | --- |
| Product-design or human choice blocker | none | Old unmarked-grant ambiguity resolved by the explicit private-session reset choice. |
| Required local QA/review gaps | none | Primary accepted A1–A12 within the documented Linux/headless/current-RID boundary after targeted verification; no unresolved required finding or human decision. |
| Build/test/current-RID artifact availability | passed | Normal pinned NuGet restore, frozen Bun restore and canonical SidecarEnsure work; final solution/AXAML build and canonical fast passed. Initial source-stage missing-assets blockers are resolved, not bypassed. |
| Final aggregate all-slow route | passed | New A12 candidate passed Runtime 75/75 and Controls 21/21 and completed every remaining project: 315.790s test stage, 318.039s whole route. Earlier 95-case pass and two 360-second timeouts remain preserved. No watchdog widening, test retagging or split-proof substitution; timing variation's cause remains unproven. |
| Real-profile reset/deployment | not run | No real-profile activation/reset or deliberate live-data inspection. Initial inherited fixture out-of-fixture discovery probes and their uncertainty are disclosed in the A12 receipt; corrected runs use synthetic ancestry. Later activation must disclose the authorized reset; no standalone data deletion now. |
| Windows/managed-WSL and interactive default-app behavior | not run | Operator-owned; no WSL interop. Required before related platform/UX claims. |
| Real provider/account and assistive certification | not run | Outside bounded local acceptance; deterministic provider fixtures and headless inspection do not certify these claims. |
| Automatic deletion of handed-off temporary files | not applicable | Not promised by this design; there is no reliable document-close acknowledgment. Host/operator/system cleanup remains an explicit limitation, not a hidden bypass. |
| Bypasses / silent fallback | none | No queue, grant, media or history workaround replaces missing required proof. |

## 12. Planning Evidence, Review And Next Action

Additional source consultations, all terminal and non-mutating:

- `review-69b930798e7d`: direct/routed permission reuse, historical unmarked writers, transactional reset owner, full reached home classification and child-feedback precedent. Primary adopted native reuse/home separation; the user's later all-private-session reset supersedes the narrower marked-only candidate.
- `review-3682db626d12`: retained native action eligibility, typed restoration distinctions, C# action/host handoffs, persistence failure paths and limits. Primary adopted these; submitted-history persistence is included by the user's TUI-history direction rather than left unpromoted as suggested by the consultation.
- `review-1f619fa98429`: hydrated attachment facts, source/snapshot distinction, default-open routing, host-local copies, realistic temp lifetime and bounded UI precedent. Primary adopted the narrow reusable route and explicit post-handoff retention limit.

Source/Git inspection and primary scope reconciliation: **passed**. Plan-only whitespace/conflict/source-reference checks: **passed** (rerun on the final staged artifact before commit). Product builds/tests, runtime falsifiers, snapshots and manual checks: **not run**; product test execution is **not applicable** to this document-only mutation. These consultations are evidence contributions, not independent approval of this plan. The plan's exact handoff identity is its task-branch Git commit, not a self-embedded future hash.

**Review: not run - ordinary planning mode.** No max-confidence/saturation or runtime-correctness claim is made. The request is product planning, not a mutation of agent workflow policy; do not manufacture a plan-review cycle from the presence of permission/data topics.

**Next primary action:** switch to **`@qa`** with the exact source candidate and required starting issues below. The manual phase boundary remains: source readiness is not acceptance, and no executable QA convergence has started in this implementation stage.

### Source-stage custody checkpoint — 2026-11-05

**PARTIAL / NOT READY.** This checkpoint preserves unfinished source work, not a completed plan step or whole foundation. Parent branch remains `ai/tui-parity-research` in the retained planning worktree. Source pass began at parent `d2de146aeea704b7b69259723f07f2ea87c433fe`; no baseline integration was needed. Upstream branch `tui-parity` now has provisional local commit `697fb4599995c2ca9c08cc34726366a3297b8ca8`, descended directly from the supplied `3b4ef7bf2473bf325b61b358322f6accf5604870`. Runtime/SidecarEnsure source pins and the parent gitlink are aligned to that checkpoint. Neither repository was published, protected-root integrated or cleaned up.

Source present (not runtime-proved):

- Native direct/routed project Always, removal of custom permission inheritance markers/filters and PATCH-plus-once emulation; normalized proposed save patterns/explanation, immutable manager request facts, and one child rejection-feedback card including the manager entry point. Selected confirmed feedback is retained in display history.
- Trusted private-launch context plus exact private database identity selects a one-time permission reset in the existing database bootstrap/migration owner, transactionally with its completion marker before the database service is supplied. All stored session overrides are cleared; unrelated state/project grants are untouched by this source operation. The upgraded owner has **not** been activated against any profile. The operator must be told about the authorized loss before future real-profile activation.
- Explicit filesystem home is separated from the existing implicit-discovery/state home across file resolution, configured path permissions, move, explicit instruction/skill/reference/worktree sources, explicit gcloud configuration and TUI/Mini display inputs. Private plan, credential, install/uninstall and service defaults remain on their original anchor. Private ancestor/alias discovery exclusions and explicit debug-path output are source changes, not isolation proof.
- Typed native notices retain descriptions, skill identity, instruction sources and previous selection/location facts. Live instruction/skill/move mapping and shared disclosures are connected; undescribed internal bodies use System message. Duplicate failed idle presentation is filtered within an idle-delimited interval without deleting canonical rows.
- Retained prompt/tool-file content and provenance are distinct from ordinary targets. Tool result text/files retain source order. Controls prepares unique MIME-suffixed host-local copies off-thread, cancels/drains pre-handoff work, cleans pre-handoff failures and retains handed-off copies without a deletion deadline. DebugHost and default managed-WSL opening recognize host-local copies. No viewer or preview was added.
- Picker/Ctrl+T target changes are UI-local, with per-agent model/variant memory and pre-await submission capture. Public setters remain native operations. Structured text-only options no longer select the lossy string overload; Runtime uses complete submission text and agent-before-model preparation. Command invocation now exposes `Parts` instead of `FileParts`; current production callers changed, test/doc reconciliation remains unrun.
- Manual Stop uses `resume:true` without deleting the inbox; existing pending adornments receive native status labels.

**Unfinished substantial source mechanisms — next source owner, not QA starting details:**

1. Consecutive instruction grouping; selected-history disclosure/copy/open parity remains behind the old historical guards. Do not claim complete 4.1/4.2 coverage.
2. The coherent typed editable prompt is not implemented: source provenance at intake/send, exact typed mention identity/range editing, skills catalog/event/admission/UI support, structured recall and full command-range conversion remain. Existing text-only editor/history mirrors and display-name reconstruction still exist.
3. SampleHost shared structured submitted-history persistence, per-pane structured unfinished drafts and complete startup/reset/failed-close preservation are not implemented. No SampleHost persistence files were changed; existing body-free session snapshots were preserved.
4. Retained delivered-row Undo/Fork source validation, restoration result, append/seed/navigation consumers and selected-region action eligibility are not implemented. Existing current-only validation still admits the old source shape; pending-ID exclusion must be repaired with that whole path.
5. Finish draft target/content ownership together with that typed payload, particularly startup/reset failure, non-submitting local/runtime actions and command mention offsets. Current changes are only the selection/submission portion, not a claim of complete lifecycle coverage.

Terminal subtraction is therefore **partial**. Removed owners are the direct/routed grant emulations and marker/filter schema (including regenerated surfaces), delayed-once exception, Stop inbox-deletion loop, immediate picker mutation, capability overwrite block, text-only options loss and raw retained-file target treatment. The remaining obsolete history/editor/action owners above must still be removed; no compatibility shim was added.

Diagnostics/provenance:

- `bun run generate` from `packages/client`: **passed**, rerun after the protocol description edit, using existing `$HOME/.bun/bin/bun` and cached module resolution. Resolution of schema/protocol imports was checked against this worktree. No generated client file was hand-edited.
- `bun run generate` from `packages/protocol`: **passed**, likewise rerun. Generated OpenAPI also catches up pre-existing background-view/raw-shell-output schema drift; generated client output includes optional-nullability drift. These tool-produced changes require QA reconciliation against pinned dependencies, not manual generated-file edits.
- Core/server `bun typecheck`: **failed**, stopping before source checking because `@types/bun` / `@tsconfig/bun` are unavailable to the local typecheck route. Compilation proof is **blocked**; no dependency installation was performed.
- Controls `dotnet build --no-restore`: **failed**, `NETSDK1004` for missing task-worktree NuGet assets. C#/AXAML binding compilation is **blocked**; no restore was performed.
- AXAML XML parsing: **passed**, not binding or rendering proof. Parent/upstream whitespace and unresolved-conflict checks: **passed** at checkpoint preflight, rerun before commits.
- Canonical suites, exact-artifact/sidecar/provider work, application launches, Windows/interactive checks and real-profile operations: **not run**. Tests were neither authored nor edited. User-document reconciliation remains with QA after the source foundation exists.

Required QA starting issues **after the missing source foundation is supplied**: A1-A12 remain unrun. First compile the complete candidate with available pinned dependencies; update deliberately superseded test assertions and `FileParts` callers. Then use matched live/hydrated/selected notice fixtures; actual temporary-file/recording-launcher lifetime and redacted-diagnostic checks; held selection/startup/failure checks; real structured multi-pane persistence and retained-row actions; direct/routed native approval/feedback and transactional private/nonprivate reset fixtures; and the complete home-consumer classification fixtures. Reconcile actual compiled bindings, keyboard/focus/normal/narrow themes and current-RID custom sidecar proof. Do not mistake these future proofs for permission to fill the absent substantial systems in QA.

Decision candidates within this source assignment: **used** — existing private bootstrap/journal owns the reset; exact isolation database identity gates it; existing private `home` remains discovery/state and `filesystemHome` is the explicit-path input; unknown retained MIME uses a neutral `.bin` suffix with no preview fallback. These implement D2/D8/D9 intent and are not additional primary-adopted decisions. Human decisions: **none**. Current blockers are compilation prerequisites and the unfinished source foundation, not local-only upstream reachability.

### Sequential source completion — 2026-11-05

**SOURCE READY / not accepted.** Exclusive sequential custody began at clean parent `c79793e52aaac4e0eda68ee327b80f8f445a6ead` after the preceding writer terminated. No integration was required. The upstream branch remains clean at `697fb4599995c2ca9c08cc34726366a3297b8ca8`; the parent gitlink and both source pins remain aligned. This continuation changes no upstream files or generated output. The additive task-branch commit containing this receipt is the exact source handoff; history is preserved, with no publication, shared-ref integration or cleanup.

Remaining foundation supplied:

- `Core/OpenCodeEditablePrompt.cs` and evolved prompt parts provide one typed editor value, full-payload equality, range-aware edits/appends and command argument offset conversion. Files retain captured data URI/reference, original provenance, description and mention; agents and skills retain IDs and optional typed mentions. Controls no longer reparses display names into identities or splits editor text into a different native wire string.
- Composer live/edited/submitted recall uses that value, including attachment/skill-only prompts and server commands. Consecutive dedup compares the complete payload, retaining the existing 50-entry eviction rule. Local file intake captures bytes; server mentions remain references. Runtime preserves native files/agents/skills and exact text for ordinary, active and command sends, discovers `/api/skill`, and refreshes on `skill.updated`. Skill-only input has existing chip/row presentation.
- SampleHost owns one shared structured submitted-history collection and structured per-pane unfinished drafts through its existing atomic shell-state save. Old persisted `promptDraftText` is read only at the existing load boundary into the new value; it is no longer written. Immutable draft references make unchanged observation cheap without body cloning or serialization for equality. No-state/reset/custom-path policy and body-free session snapshots are unchanged.
- The actual lifecycle erasure was removed: session reset/shutdown retires runtime/presentation state but does not clear the unfinished composer. The old host startup/workspace text capture-and-reapply paths were removed, so late startup and partially failed close/disposal cannot replace rich/newer edits with stale text or a lifecycle-produced empty value. Submission captures payload and target before awaiting; revision/lifetime checks gate clear, failure restoration and target acknowledgment. Non-submitting local actions and blank Enter do not acknowledge picker drafts.
- Runtime's one delivered-source lookup covers current and selected canonical user rows, excludes inbox/staged/retired sources, and supplies advertised IDs. Undo prepares the typed prompt before native interrupt/wait/stage, then Controls appends to the originating then-current draft. Selected fork returns its seed through the existing action/navigation contract to SampleHost's interactive destination pane; DebugHost's one-control navigation retains source drafts in memory. Full fork has no seed. Native source-URI restoration differs deliberately from editable-history recall; inline media remains captured bytes, and temporary open paths never become draft sources. A specifically missing media reference is omitted with a visible warning only for Undo; fork fails. Retry stays latest-only and uses complete restored payloads.
- Consecutive instruction loads group by distinct native paths using the existing nested disclosure template, retaining each underlying row/body/identity. Current and selected regions share the granular copy/open/disclosure renderer. Nested source lookup/action decoration reaches selected delivered rows; Retry and unrelated historical child/tool mutation restrictions remain. Retained-copy opening rechecks current/selected source identity before dispatch. Group/skill facts participate in fingerprints and byte estimates.

**Subtraction completed:** text-only recall/snapshots, display-name mention reconstruction, file source-text/path mirrors, redundant attachment snapshot ownership, host text-only startup/reset restoration, current-only action validation and reached blanket historical copy/open restrictions. Existing text convenience APIs operate on the same typed editor; they are not another editor implementation. Preview API changes include typed optional agent mentions, file provenance/mention fields, `GetDraft`/`SetDraft`/`AppendDraft`, history import/export/change notification, and action/navigation prompt seeds. Tests using replaced shapes remain for QA reconciliation, including the inherited `FileParts` → `Parts` change.

Diagnostics (source/API only):

- Direct Roslyn compilation with installed .NET SDK `10.0.114`, reference pack `10.0.14` and already-cached pinned Avalonia/Markdig references: **passed** for Core, Runtime, Controls, SampleHostCommon and Zellij production sources. The first Core attempt **failed** on a duplicated mention record; it was removed and compilation rerun. Controls emits the existing ItemsRepeater `12.0.0` versus Avalonia `12.0.1` reference warning and a compiler lambda-binding informational diagnostic. This is not MSBuild/AXAML binding or execution proof.
- Direct DebugHost C# diagnostic: **failed** at its AXAML-generated `InitializeComponent` member; a retry with the installed Avalonia generator and AXAML additional files has the same generated-member prerequisite. No replacement/stub was added. Normal generated/binding compilation is **blocked** pending the normal build environment.
- AXAML XML parsing and task whitespace/conflict checks: **passed** at final source preflight. Full MSBuild remains **blocked** by the inherited missing-assets state; the unchanged failed no-restore route was not repeated. Upstream checks/generation for this continuation: **not applicable** (upstream unchanged); inherited generation/typecheck receipts and drift remain above.
- Tests, current-RID sidecar/artifact/provider proof, app launches, live profile/reset operations and Windows/manual visual/association checks: **not run**. No tests or user-facing documentation were edited. Ignored `artifacts/source-check/` contains only compiler diagnostics inputs/outputs, not a runnable product/artifact proof.

Required **QA Starting Issues** (all A1-A12 remain required):

1. First run the normal restored solution/AXAML build; reconcile all changed test/API callers and fixtures (especially agent mention shape, command parts, shell `PromptDraft`, skill catalog responses and deliberately superseded behavioral assertions). Confirm generated-source/binding compilation; do not use direct C# compilation as that proof.
2. First structured composer falsifier: two identical display names with distinct skill IDs plus Unicode text, files and agent/skill ranges; edit, command-send, active-send, recall and append. Expected exact captured wire text/IDs/ranges and captured-versus-native-restored provenance. Exercise mentionless attachment/skill-only content and native unavailable-skill rejection.
3. Hold startup/send/action responses while editing text, attachments and targets. Expected newer edits survive success/failure/echo; null Default and draft-model variant lists are correct, public setters/current run target remain committed, and `/new`/blank/non-submitting actions do not commit picker drafts. Inspect command suggestion and compact-command failure restoration nuances under execution.
4. Use the real shell save/load owner with two interactive panes, complete-payload dedup/50-entry eviction, realistic retained bytes, old text-only load, no-state/custom-path/reset, startup cancellation/failure, workspace switch and actual reset followed by disposal/other-pane close failure. Expected rich drafts/history survive and unchanged ticks do not serialize bodies for equality; invalid persisted structured input must follow existing recovery/error policy.
5. Invoke public C# Undo/Fork on delivered selected rows across compactions. Expected exact source, interrupt/wait/stage order, Undo append, seeded destination and untouched source, full-fork no seed, pending/stale/retired rejection, Redo/commit reconciliation, missing-media distinction and latest-only Retry. Include DebugHost navigation/back and held selection retirement.
6. Matched live/hydrated/current/selected notices and retained files: grouping/counts/full bodies, internal System message, skill rows, background/host-context separation, all granular keyboard/copy/open paths, source-stale opens, pristine independent temp copies and post-handoff lifetime. Run normal/narrow light/dark headless/visual proof and affected source/cache accounting checks.
7. Finish inherited native approvals/reset/home/Stop A8-A12 fixtures, generated dependency drift reconciliation, exact current-RID artifact suites and durable product docs. Source readiness does not validate migration safety, native routes or UI behavior. Windows and real-profile activation remain operator-owned; disclose D8's one-time removal of all private session overrides before any real activation.

**Decision candidates:** used — preserve unfinished typed composers across session reset rather than adding host compensation; use UTF-16 editor/native string offsets and immutable body references; reject an uncaptured host-local directory for a different filesystem and direct the operator to a server mention rather than guessing a path mapping. Native `media:<64 hex>` reference reads occur only when the reached source actually supplies one and before staging/fork; only explicit not-found may be omitted for Undo. No new body cap, scheduler, polling owner, persistence store or compatibility layer was introduced. **Blockers:** normal build/generated-source prerequisites and all unrun QA claims, not a missing substantial source mechanism or unpublished gitlink. **Human decisions:** none. Primary adoption/acceptance remains with the coordinator.

### Coordinator readiness handoff — 2026-11-05

**READY_FOR_QA.** Reviewed product candidate: parent `901effd79754fc8d5c23cd902e112ea7519e09b2`, tree `356fc046a52e1a0bcb79f52755b74b9a65f50809`; upstream `tui-parity` at `697fb4599995c2ca9c08cc34726366a3297b8ca8`. The coordinator's subsequent commit changes only this handoff record. Preserve parent source commits `c79793e52` and `901effd79`, the upstream commit and their ancestry; no rewrite, publication or cleanup occurred. The upstream commit is locally retained and the parent gitlink/pins agree; remote publication was not requested and is not a local QA prerequisite.

Read-only `IMPLEMENTATION-REVIEW` consultation `review-fb5e15e0426d` inspected both complete baseline-to-candidate deltas and representative native → Runtime → Controls → host paths. It found **no major missing capability, absent central connection or fundamentally wrong ownership**. The coordinator reconciled that result with source/candidate evidence and adopts readiness for the whole phase-one foundation. This is a coarse source gate, not a cumulative correctness/security review; ordinary defects below are mandatory QA work, not accepted defects or reasons for another source cycle.

Major coverage includes native typed notices/instruction grouping and shared selected presentation; retained file identity/copy/open routing; UI-local target capture and typed skill/prompt admission; structured recall plus shared persisted history/rich pane drafts; delivered retained-row Undo/Fork and host seeds; native Stop/pending facts; project approvals/child feedback; and transactional private reset with home separation. Representative source owners are the paths in the sequential completion receipt. The known first-pass subtraction is complete at the mechanism level; ordinary stale callers/tests/docs remain for QA.

**Required QA Starting Issues, in addition to the full A1-A12 obligations and the seven source-owner items above:**

1. **Normal build first.** Restore/resolve the normal pinned build prerequisites under repository policy, then build the full solution with generated AXAML and reconcile changed test/API callers. Owner-reported direct Roslyn passes are source/API diagnostics only. DebugHost's direct generated-member failure and native typecheck prerequisites are not proof of normal compilation. Reconcile generator-produced nullable/schema drift against the selected dependencies; do not hand-edit generated output.
2. **Fresh Windows private-database startup defect.** `U/packages/core/src/database/database.ts:86` calls `realpath(file)` before SQLite opens the database, while `restrictToOwner` returns immediately on Windows (`:95-99`). The fresh-file path can therefore fail before creation. Repair this local bootstrap ordering within the existing private identity/reset mechanism, without removing the private/nonprivate guard. First proof: isolated fresh/existing database startup, then atomic reset rollback/reopen/new-override/nonprivate fixtures. Actual Windows execution remains operator-owned; do not use WSL interop.
3. **Suggestion-action failure lifecycle.** `V/OpenCodeControl.Composer.cs:1578-1646` uses draft revision checks for failed suggestion-action restoration without the lifecycle check used by ordinary submission. Hold an action, retire/change the session, then fail it: old content must not reappear in the replacement owner. Repair the existing transaction rather than introducing another draft store.
4. **Undo append separator parity.** `C/OpenCodeEditablePrompt.cs:53-58` currently appends nonempty text using one newline; the TUI `T/prompt/history.tsx:37-56` uses a blank-line separator. Match the TUI concatenation/range-shift behavior and reprove rich existing-draft Undo/append, including empty text with attachments. This is a local value-transform correction, not a missing restoration foundation.
5. **Execution, state and presentation finishing.** Run the recorded held-send/target, Unicode/duplicate-ID, two-pane persistence/failed-close, selected-history Undo/Fork/Redo, notice/file-copy lifetime, project approval/feedback/reset/home and compaction-pause checks. Finish user-facing contracts/current-state/sample docs and headless narrow/theme/accessibility proof. Required current-RID artifact proof is not replaced by source, direct compiler, XML or fake-server checks.

**Decisions for Review:** D1-D9 are now used in the source foundation. The coordinator adopts the source owners' bounded choices as implementations of those decisions: preserve unfinished typed composers rather than host text compensation; keep immutable bodies/range transformations; use a neutral `.bin` suffix for unknown retained MIME; reject unmapped host-local directory input rather than guess a server path; and use the existing private bootstrap/journal plus exact database identity for reset. Lifecycle parity and platform ordering remain required QA proof/repairs, not new product decisions.

**Blockers:** none to the source-stage handoff. Normal generated build/native typecheck prerequisites block their validation claims; runtime/sidecar/UI proof is **not run**. **Human decisions:** none. **Bypasses:** none. No actual profile was inspected/reset or upgraded owner launched.

**Proof status:** independent and coordinator source/Git review **passed**; coordinator whitespace checks for both source deltas **passed**. Focused C# compilation/generation/XML results are the owner-reported statuses above and were not relabeled as canonical build results. Direct DebugHost compilation **failed** on its generated-member prerequisite; normal MSBuild/AXAML and native typechecking remain **blocked** by their recorded prerequisites. Tests, sidecar/artifact/provider/interactive/platform validation are **not run**. Next owner is QA, not another source implementation pass.

## 13. QA Resume Facts — 2026-11-05

This index records repository state before conversation compaction. It adds no product requirement, runtime authority or proof result; the active repository guidance and the agreed plan remain their respective authorities.

| Item | Saved fact |
| --- | --- |
| Assigned checkout | `$HOME/source/repos/worktrees/OpenCodeAvalonia-tui-parity-research` |
| Parent branch | `ai/tui-parity-research` |
| Parent at documentation-checkpoint entry | `fe194c0ab6c7c139a6d7a25381775f6d7a72905e`, tree `39ab1ad8a76438d6dbac93d693dab835b49dd864`; subsequent checkpoint changes are documentation-only. |
| Reviewed product candidate | `901effd79754fc8d5c23cd902e112ea7519e09b2`, tree `356fc046a52e1a0bcb79f52755b74b9a65f50809` |
| Earlier partial source commit | `c79793e52aaac4e0eda68ee327b80f8f445a6ead`; its omissions were supplied by `901effd79`, not left for QA as absent systems. |
| Parent source-delta base | `d2de146aeea704b7b69259723f07f2ea87c433fe` |
| Upstream checkout / branch | Assigned checkout's `upstream/opencode`, branch `tui-parity` |
| Upstream candidate / delta base | `697fb4599995c2ca9c08cc34726366a3297b8ca8` / `3b4ef7bf2473bf325b61b358322f6accf5604870` |
| Gitlink and source pins | Parent gitlink, Runtime resolver and SidecarEnsure select `697fb4599995c2ca9c08cc34726366a3297b8ca8`; version label remains `2.2.5-avalonia.dev`. |
| Custody | Both source-writer invocations and the coarse read-only review invocation are finished. No source write or executable QA process is active in this session. |
| Working state at checkpoint entry | Parent and submodule tracked state clean; no unresolved merge. Ignored source diagnostic outputs remain. |
| Publication / integration | Local-only task/upstream commits; no push, protected-root integration, branch/worktree removal or cleanup occurred. |
| Current stage | **READY_FOR_QA**, not accepted; QA finishing has not begun. |

### What Is Still Outstanding

- Section 12's **Coordinator readiness handoff** is the latest source disposition. Its three concrete source-visible defects are fresh Windows private-DB creation/realpath ordering, lifecycle ownership of suggestion-action failure restoration, and the Undo append blank-line separator. The source-owner QA list also remains required.
- All **A1-A12** behavior proofs, normal generated solution/AXAML build, changed test/API callers, generated dependency-drift reconciliation, current-RID sidecar proof and affected user documentation are outstanding. The coarse source review found the mechanisms present; it did not certify them correct.
- Normal MSBuild was blocked by missing task-worktree NuGet assets; core/server typechecking was blocked by missing local `@types/bun` / `@tsconfig/bun`. Existing native Bun performed client/protocol generation. Direct Roslyn passes are not a replacement for restored MSBuild, bindings or execution; DebugHost's direct diagnostic failed on generated initialization.
- `artifacts/source-check/` currently contains `GlobalUsings.cs` plus Core, Runtime, Controls, SampleHostCommon and Zellij diagnostic DLLs. These are ignored, unversioned compiler outputs, not packaged applications, sidecar artifacts or runtime receipts. No canonical test results exist for this candidate because those suites were not run.
- `docs/architecture/current-state.md` now distinguishes this unaccepted local candidate from the previously accepted restart baseline. Detailed user-facing contract/test/doc reconciliation remains QA work; old baseline test counts and artifact hashes do not validate native `697fb45999`.

### Material Boundaries Already Settled

Scope and exclusions are in section 1; D1-D9 are the sole adopted-decision register. In particular, the user explicitly authorized a **one-time reset of all stored session permission overrides in OCA private databases**, including intentional allow/ask/deny rules. Nonprivate databases, conversations, configuration and native project-saved grants are preserved. No real profile was inspected/reset, and the upgraded owner was not launched against one.

Snapshot-copy opening is distinct from TUI-style original-URI prompt restoration. Handed-off copies have no automatic deletion deadline. Native project identity is distinct from workspace tabs. Default steer remains; queue controls, blank-Enter promotion, Stash and previews are excluded. Custom compaction pause and single-open-region behavior remain; `keep:false` changes model-visible context, not stored history. Windows/managed-WSL interactive execution remains unproved and operator-owned.

No unresolved product choice or source-foundation blocker remains. The outstanding work is recorded finishing repair, executable proof and documentation, with platform/manual limits retained explicitly.

## 14. QA Finishing Evidence — 2026-11-05

This section supersedes the pre-QA state in section 13, without rewriting historical receipts. Exclusive QA custody started at parent `37b7979c2`, clean upstream `697fb45999`; no baseline integration was needed. Additive upstream `262811bf02e7a9cacba019b969270128dc0403d7` (tree `9a4d420b8d574e60151c90d418453932a1258ff1`) fixes fresh database creation order and reconciles native tests. Parent candidate `d7bb27dcc` records that gitlink and both pins **before** canonical SidecarEnsure. Version remains `2.2.5-avalonia.dev`; no publication, protected-root integration or cleanup occurred.

### Repairs And Subtraction

- All three mandatory source-visible corrections are applied: create the database file before private realpath validation on Windows too; lifecycle-gate suggestion action/builtin failure restoration; use TUI blank-line append semantics even when the added payload is attachment-only. Five typed-transform cases and the held retired-action regression pass.
- Further ordinary corrections: native agent-switch `previous` is a scalar, not a location object (the exact artifact exposed the projection/disposal exception); stale direct approval completion must not assign old feedback to a replacement request; draft variant visibility must respect capability/toggle gates; retained-copy cards must retain the existing density resource after the Border-to-Button change; malformed persisted rich drafts/history must follow the existing recovery path.
- Test/API reconciliation removes old `FileParts`, four-argument agent mentions, `SourcePath` and text-only shell-draft assumptions. Superseded native session-only grant/noninheritance assertions are removed or replaced by native-project assertions; ordinary native policy-inheritance coverage remains. Picker and Ctrl+T tests assert draft state and zero immediate native mutations; server-command recall and lifecycle preservation tests use current behavior.
- Product references, sample documentation and the durable [phase-one decision](../docs/decisions/2026-11-05-tui-parity-phase-one.md) now state D1–D9 behavior, permission-reset loss, explicit-home classification and indefinite post-handoff copy lifetime. These describe the candidate, not acceptance.

### Executable Evidence And Failures

Raw logs are ignored under `artifacts/qa-tui-parity/`; generated images are ignored under `.ui-snapshots/phase-one/run-local/`. No source-check diagnostic DLL is treated as runtime proof.

- Normal `dotnet build OpenCodeAvalonia.sln -m:1`: initial **failed** on 16 stale test callers after production C#/AXAML compiled and inherited current-RID provisioning succeeded. After reconciliation, **passed**, 0 warnings/errors (`build-second.log`). NuGet restored pinned dependencies; installed native Bun `1.4.4` matches the upstream package-manager pin. Frozen `bun install --frozen-lockfile --ignore-scripts` restored workspace dependencies without lock changes or machine installation.
- Pinned client/protocol generation: **passed**, no further generated diff, confirming the inherited generator output against restored dependencies. Native root `bun run check`: initial **failed** on the removed server-test `experimental.inherit` field; final **passed**, 35 tasks (`upstream-check-final.log`). Core focused typecheck **passed**.
- Native database tests: first **failed** because the assertion expected SQLite's nested trigger message rather than the intentionally redacted query error. Corrected assertion, rollback/reopen/new-override/nonprivate/project-grant fixtures **passed** 40/40 over ten repetitions. Final realistic permission-row fixtures plus distinct-home agent/skill cases **passed** 52; ordinary native permission inheritance **passed** 1. Broader focused database/migration/permission/file-access/environment/agent/skill selection **passed** 203 before the final fixture refinements. Routed server ownership/project Always **passed** 2; isolated util global/root tests **passed** 5.
- Broader native Core/config run **failed**, 460 passed/17 failed (`native-core.log`). Three stale home fixtures were repaired and reproved. Two project-identity cases and twelve generic config-discovery cases still require isolation diagnosis: worktree-local TMPDIR places their fixtures beneath the repository's Git/config ancestors, changing their supposedly isolated discovery inputs. Do not treat a focused green subset as resolution, weaken production discovery, or use real profiles to work around this.
- Initial canonical fast route **failed**: 34 failures (7 Runtime, 27 Controls), four existing Windows-only skips. Runtime exact reproof **passed** 15; Controls exact first reproof had five remaining failures, then those exact five **passed** after fixture and density corrections. Newly added public selected Undo/Fork, duplicate-name skill command/prompt, typed selection notice and structured persistence/recovery checks **passed** 11 (`new-coverage.log`). Final cumulative fast proof remains required.
- Initial helper-driven all-slow: preflight/provision **passed** against native `262811bf02`; Runtime **failed** 7/68 (61 passed), Controls **passed** 21/21, whole test stage **timed out** at the unchanged 360-second watchdog before remaining projects completed. The Stop fixture still expected inbox deletion and spent its 60-second deadline; project-grant assertions were stale; two location cases exposed the scalar-previous projection defect. Corrections are applied; exact artifact reproof and a final all-slow run are required. No deadline was widened.
- Exact affected artifact reproof then **failed**, 13 passed/1 failed, on one remaining stale Stop assertion: preserved pending rows are intentionally visible in `Messages`, not absent. After checking `PendingInput` instead, exact Stop **passed** 1/1 (`stop-exact-final.log`). The next canonical fast run **failed** only in `AllActiveSubagentPanelsPendingApprovalRequestCancelsGraceAndClosesAfterInactiveGrace`, before its test delegate entered: Avalonia headless compositor initialization reported wrong-thread access. Its 2,342 other cases passed with four existing Windows-only skips; exact unchanged rerun and cumulative confirmation remain required. Do not dismiss the recorded failure or expand product lifecycle around this harness exception.
- Final helper-driven all-slow **passed** 89/89 (Runtime 68, Controls 21), including exact-current-RID native permissions, Stop, compaction retention/pause, restart, history and selected artifact routes; preflight/provision and the unchanged 360-second test watchdog all passed (`slow-final.log`). This closes the initial timed-out suite route, not every new A1–A12 scenario. The two failing native project-identity cases were rerun with a task-local `GIT_CEILING_DIRECTORIES` and still **failed** (`native-project-isolation.log`); native filesystem ancestry discovery is not bounded by that Git environment setting. Do not repeat that unchanged isolation attempt.
- The headless-bootstrap failure's exact unchanged rerun **passed** 1/1 (`headless-exact.log`), and the final canonical fast confirmation **passed**, 2,343 passed/4 existing Windows-only skips/0 failed (`fast-confirmation.log`). The original pre-delegate framework initialization failure remains recorded above; no product retry, test skip, retag or deadline change was added. Build, full fast and all-slow are now green for this checkpoint, while explicit matrix omissions below and the broader native fixture failures remain unfinished QA.
- Verified DebugHost linux-x64 executable SHA-256: `78a3d63e13ef7b69caffd7824348788a6da2f5bf3ae65e67ef3c39171713c514`, app-local `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode`. Stamp identifies parent gitlink/upstream `262811bf02e7a9cacba019b969270128dc0403d7`, `2.2.5-avalonia.dev`, frozen install and baseline CLI build. This is fixture-artifact provenance, not deployment.
- Headless phase-one snapshot generation **passed** for normal/narrow 900×700 and 360×700 under host light/dark, and all four PNGs were directly inspected. Expanded text wraps, compact skill/System message notices remain collapsed, file name trims with **Open copy**, and composer actions remain reachable. The inherited control palette remains dark under both host variants and the light-host placeholder contrast remains an inherited limitation. This scene does not prove selected-region, approval feedback or every focus/hover/disabled state; full A2 closure is not claimed.

### A1–A12 Closure Ledger

| ID | Current evidence and remaining closure |
| --- | --- |
| A1 | **passed** focused `NativeNoticeLiveHttpAndSelectedBodiesHaveEquivalentSemantics`: independent canonical load/update/removal, skill, described/internal synthetic and move bodies agree with live reduction and selected hydration. Agent/model cases also compare selected bodies. Interval-local paired assistant/compaction failures retain a later unmatched identical error and hide successful empty idle; no conversation-wide dedup. Real-control grouping preserves three source IDs/full bodies while counting two distinct files. These are deterministic adapter/control fixtures; existing artifact routes remain complementary. |
| A2 | **passed** `NativeNoticeGroupingDisclosureKeyboardCopyAndFocusMatchSelectedHistory` for current/selected: collapsed group, Enter/Space disclosure, full real clipboard copy, stable focus/scroll offset and underlying identities. Eight new normal/narrow host-light/dark selected/feedback captures were generated and directly inspected under `.ui-snapshots/phase-one-slice-final/run-local/`; visible keyboard focus, file/Cancel hover, disabled unavailable copy and feedback wrapping are covered. Initial captures exposed new-surface contrast/clipping defects, repaired with existing resources. Inherited dark palette and unrelated light-host composer placeholder limitation remain; Windows/assistive certification **not run**. |
| A3 | **passed** production prompt/tool activation with recorded existing OS boundary, event-only, HostBridge+event and throwing-event routes; PDF/image/text/unknown MIME suffixes, unsafe names, retained source order, changed/deleted originals, distinct pristine reopen and post-reset retained files. Selected-region copy is included. `RetainedCopyRejectsUnusableOrRetiredSourceWithoutDispatchOrOwnedPartials` proves unavailable/malformed, reset cancellation/drain and pre-dispatch source retirement; payload/name exclusion and owned-directory inventory checked. DebugHost host-local managed-WSL exception and ordinary-link policy remain covered. Real external-app association/usability after frontend closure **not run**; no TTL/preview/cleanup owner added. |
| A4 | **passed** focused held startup captures full payload/agent/model/null Default before awaiting; held send success/failure plus native capability echoes retain newer text/files/target. `PerAgentDraftMemoryAndNonSubmittingActionsNeverAcknowledgeTarget` covers per-agent choices and blank/Compact; the real control-owned `/new` test now checks unacknowledged target survival. `TextOnlyPublicSubmissionKeepsAllOptionsAndImperativeSelectionRemainsCommitted` proves text-only Model/Agent/Variant/Queue preservation and committed setters. `DraftModelDoesNotChangeCommittedContextPercentageOrMessageFooter` exposed and reproved the context-denominator correction; existing picker/Ctrl+T/null-Default and footer checks complement it. No draft-derived switch/footer facts were added. |
| A5 | **passed** focused `RichEditorIdentitySurvivesEditSubmissionRecallAndAppend` and `DuplicateSkillNamesKeepExactIdsUnicodeRangesAndCapturedFilesOnPromptAndCommand` cover ordinary/active/server-command exact text, UTF-16 edit/argument/append ranges and distinct same-label IDs. Real storage-provider file intake plus actual keyboard recall/resend retains bytes/provenance after changed/deleted originals; attachment-only and skill-only submission are included. Remote admission strips only host-local provenance, preserves captured bytes and rejects unmapped directories. Current-artifact unavailable-skill rejection occurs before provider admission; subsequent attachment-only admission retains captured bytes and same-filesystem provenance after original deletion. Real Skia keyboard/Unicode multiline append proof is separate from mock-shaper wire/value proof (failure disposition below). |
| A6 | **passed** `NativeArtifactPublicSelectedActionsRestoreRichSourceAndReconcileRedoAndCommit` invokes public C# selected Undo/Fork on canonical imported retained rows through the pinned current-RID sidecar: native exact fork boundary, original URI versus inline bytes, agent/skill ranges, full-fork no seed, staged removal, Redo restoration and next-admission commit retirement. HTTP fixtures independently assert interrupt/wait/stage order; pending/foreign/deselected/retired IDs reject before mutation, including retirement during held native wait. Explicit media 404 warns/omits only Undo; Fork and both 500 cases fail before mutation. Held control action appends to then-current rich content or navigates with seed without changing source; retired action cannot append. Zellij selected/full fork and DebugHost navigation/back preserve destination/source draft ownership. |
| A7 | **passed** focused `LivePaneRichHistorySharesFullPayloadDedupEvictionAndRestart` uses actual composer submissions in two host panes: 1 MiB captured attachment, full-payload consecutive dedup, 50-entry oldest eviction, cross-pane propagation, restart, layout preservation and unchanged observation with same draft/body references and no new saves. Old text imports once into current shape; custom/no-state/reset behavior preserves or moves the exact prior file. Real control startup failure/token cancellation and workspace reset retain rich drafts. `RealControlRetirementAndFailedShutdownCannotAutosaveOverRichDraft` executes actual owned-control shutdown/clearing with disposal failure or another pane failure, then later autosave and real store reload. Existing atomic-write failure, malformed-rich recovery, session bindings and body-free snapshot proof remain unchanged. |
| A8 | **passed** for the bounded native slice: existing no-inbox-read/delete wire proof, new exact-artifact held Stop drains steer/compaction but parks queued input, existing held queued preservation, and Stop-at-manual-pause with retained background notice. Native execution/compaction/plan selection passed 96; manual/auto/overflow checkpoint runner cases passed 3, preserving old queue/background inputs and `keep:false`. Four native pending-state cases passed; Controls' existing label mapping uses that enum (source trace, not new rendered UI proof). No Cartesian compaction matrix or scheduler was added. |
| A9 | **passed**: direct actual Always/no-PATCH, missing/empty save-pattern facts never invent resources (two new fast cases), current-artifact sibling/child/fork/new-session reuse, same-Location matching pending settlement/configured-deny preservation, and repeated moved-child owning-project/exact-wire guards. Routed move is canonically seeded in the server fixture; existing move artifact tests are complementary. No cross-Location immediate settlement claim. |
| A10 | **passed** for synthetic Linux fixtures: full allow/ask/deny/old-marked reset; body/part/summary/inbox/continuation/recovery-claim/display-history/project-grant/config preservation; rollback blocks service acquisition, reopen/new overrides survive, nonprivate/exact alternate DB stays untouched and external file alias rejects. `database.test.ts` is included in the 1,050 repeated cases below. Actual Windows startup **not run**; no real DB activation. |
| A11 | **passed** twelve real-control direct/routed/manager cases: blank/nonblank Confirm and real Enter, Cancel/Escape with focus return, changed SavePatterns/explanation/owner and reset reject stale feedback. Top-level immediate rejection remains in existing manager/direct coverage. Enter initially failed because TextBox consumed the bubble event; tunnel handling repairs the actual input path. Current-artifact child permission theory passed 13 cases including direct/routed correction, direct blank reject, native sibling batch settlement with feedback attributed only to the selected response, continuation receiving correction and exact request guards. Earlier replacement-history regression remains covered. No sample modal or human-checkpoint candidate. |
| A12 | **passed** within the finite shared-mechanism/source-classification boundary, after independent review reopened descendant aliases. Actual Config/agent/skill/compatibility/command/plugin-source fixtures prove private exclusion, ordinary/explicit positives and reload; selected-artifact HTTP Config/agent/skill proof and final cumulative suites passed below. Other finite-consumer evidence remains: explicit paths, permissions/raw shell distinction, instructions/references/worktrees/cloud paths, CLI output and unchanged tool environment. Private plan/credential/install/service and TUI/Mini classification remains source evidence, not execution. The initial broader fixture's out-of-fixture discovery probes are disclosed below; only the corrected synthetic runs supply isolation proof. |

Decision candidates: **none** beyond implementations of adopted D1–D9. Required local QA gaps and human-checkpoint candidates: **none**. The primary accepted the bounded local outcome after complete A1–A12 reconciliation and targeted verification, as recorded below; acceptance is not inferred from counts or successful subsets. Windows/managed-WSL execution, interactive association/usability, real profiles, real providers/accounts, assistive certification and deployment are **not run**, operator-owned and outside local acceptance.

### Earlier Sequential QA Checkpoint / Continuation

Historical handoff at `e4bfb9cf6`; the bounded native continuation below supersedes its outstanding native-slice items without accepting the rest of phase one.

**PARTIAL / NOT DONE.** The additive parent commit containing this section durably retains the repairs, tests and documentation; it is not whole-unit QA completion. The next sequential owner must finish the unproved portions of A1–A12 above, resolve the fourteen remaining native discovery/project fixture failures with task-local filesystem isolation, and reprove affected code plus canonical suites after further edits. In particular, prioritize complete notice/file projection, held draft/target lifetimes, real multi-pane history/failed-close behavior, selected C# action-to-host seeds and direct/routed/manager feedback; existing green suites do not establish those newly requested cases. No product-design decision or missing substantial foundation was found. All launched QA commands are terminal at this checkpoint; there is no retained writer or intentional background validation owner.

### Bounded Native QA Continuation — A8/A9/A10/A12

Exclusive sequential custody began at clean parent `e4bfb9cf6f3be5fda928129d1c09b183cad732c8` / tree `8ec9c2d6c1003a4e64609facf08b18299ef56ac6`, upstream `262811bf02`; the prior owner was terminal. No integration was needed. Native test-only commit `8553667b94473ee6845cd7c52d141ceffc321e20` / tree `e1395ae34742748e37786aacc5b03db70192c9e7` preserves that ancestry. No native product/protocol/schema changes, generation, publication or cleanup were needed. Parent pins/gitlink are aligned in a local candidate before the new exact-source artifact build. This is bounded QA, not A1–A12 acceptance.

- The first executable reproduced all fourteen failures (85 passed). `FSUtil.up` discovered the enclosing checkout's Git identity and configuration. `test/fixture/ancestry.ts` now decorates the existing filesystem service to stop real ancestry walks at the runner-owned synthetic temporary root; config/project/worktree fixtures use it. Production discovery is unchanged; this is not runtime isolation proof. Exact files then passed 99/99, and expanded config/reset/project fixtures passed 1,050 cases over ten repetitions.
- Expanded native Core/config selection **passed** 587, one existing platform skip, zero failures (`native-slice-broad-confirmation.log`). Initial broad attempts **failed** once because Bun was missing from child PATH (exact migration reproof **passed** with installed pinned Bun on PATH), and once on the pre-existing watcher wait in `loads references when ../.opencode/opencode.jsonc is first created and keeps watching it`; exact unchanged rerun **passed**, then full selection **passed**. No watchdog, skip or product retry was added.
- Worktree checks initially **failed** on two setup scripts using ambient `bun` and one enclosing-Git discovery. Fixtures now use the running Bun executable and the same ancestry seam; exact three reproof **passed**. Two new home fixtures initially **failed** on conflicting inherited private flags and the wrong observation surface for gcloud projects; corrected fixtures' exact reproof **passed**. CLI path checks initially **failed** on startup INFO logging, then **passed** 3/3 with fixture log level ERROR (errors remain visible). Root check initially **failed** on three test-only type errors; corrected final root `bun run check` **passed** 35 tasks. Logs retain those attempts.
- Routed server proof **passed** 30/30 over ten repetitions: native Always saves only proposed patterns in the child's current project after a seeded canonical move; the original parent project remains ungranted. Wrong invocation/prompt/session/resources/save/explanation and stale replies still reject. The move event is a fixture seed, not execution of a user move. Existing artifact move and sibling/fork grant proofs remain complementary.
- New held-provider Stop/steer/control and Stop-at-manual-pause artifact checks initially **passed** 5/5 on unchanged product source `262811bf02` (`stop-slice-first.log`), then passed in the final all-slow proof against newly pinned `8553667b94`. Existing native execution tests own steer-only/control eligibility; runner checkpoint cases (manual/auto/overflow) **passed** 3/3 with old input/background notices and forced drains. Their runner fixture has a simplified interrupt coordinator; do not label it an artifact Stop proof.

Provisional parent `4e455518dbb4f359815fad81db32265bb6c7ad09` / tree `fe3d368fcff936915bd3647abbe90ee00d4d4c22` selected the new native gitlink before provisioning. Normal solution build **passed**, zero warnings/errors (`slice-build-final.log`); canonical fast **passed** 2,343/four existing Windows-only skips (`slice-fast-final.log`); current-artifact helper all-slow **passed** 90/90 (Runtime 69, Controls 21; `slice-slow-final.log`) within unchanged watchdogs. Native execution/compaction/plan tests **passed** 96/96 (`native-continuation-plan.log`). DebugHost `linux-x64`, `2.2.5-avalonia.dev`, source/gitlink `8553667b94`, executable SHA-256 `6f4e65621bb2f57252d45effa521c9c4ad2c7fa5ea848e9ca5dd268c2ac6909b`; stamp and actual bytes agree. Older artifact hashes remain historical.

After adding six fast-only pending-status/save-pattern cases, their focused proof **passed** 6/6 (`slice-fast-tables.log`). Cumulative fast then **failed** once in `WorkspaceHeaderSelectionDoesNotShiftTabBounds`, before entering its delegate: `Avalonia.Headless.AvaloniaHeadlessPlatform.Initialize` / `DefaultRenderLoop.Add` raised wrong-thread access (`slice-fast-confirmation.log`; 2,348 passed, four existing skips). This matches the inherited headless bootstrap failure class, not evidence of a native-slice regression. Exact unchanged rerun **passed** 1/1 (`slice-headless-exact.log`), and full canonical confirmation **passed** 2,349/four existing Windows-only skips/zero failures (`slice-fast-reconfirmation.log`); no skip, retry or deadline change was added. The six fast-only tests do not change product source or the all-slow tests/artifact. Final subsequent changes are evidence documentation and a clarified test comment, not runtime changes.

Decision candidates: **none**. Human-checkpoint candidates: **none**. Terminal product subtraction for this continuation: **none** (only invalid fixture/environment assumptions replaced). A1–A7 and control-side A11 remain with the subsequent sequential owner; whole-unit acceptance remains with the primary.

**Bounded handoff: DONE, not whole-unit acceptance.** A8/A9/A10/A12 and all fourteen original native failures are closed to the proof boundaries above. Parent/upstream whitespace, conflict and task-scope checks plus local Markdown link targets **passed**. The additive parent commit containing this final receipt is the durable handoff; native gitlink and both source pins remain `8553667b94473ee6845cd7c52d141ceffc321e20`. No public schema change means regeneration for this continuation is **not applicable**; inherited pinned generation remains unchanged. All launched validation commands are terminal; custody is quiescent. Local slice blockers: **none**. Human decisions: **none**. No real profile activation, provider/account use, Windows/interactive execution, push, shared-ref integration or worktree cleanup occurred. Next action: the primary transfers this exact candidate/history to a fresh sequential owner for A1–A7 and control-side A11, retaining the recorded intermittent harness failures and all platform limits.

#### Finite Home-Consumer Proof Classification

This is the requested shared-mechanism plus finite-consumer proof boundary, not a claim that every tool, UI or platform was launched. All paths below are under `upstream/opencode/packages/` at the selected native commit. No uninstall, credential resolution, provider, interactive TUI/Mini or real-profile operation ran.

| §4.8 class | Evidence and boundary |
| --- | --- |
| File/access/search/source/edit-lock/patch-move/shell/image/schedule | **passed** executable `private-environment.test.ts` private/nonprivate child imports of `Global` and production `FileAccess.resolvePath`, plus existing `file-access.test.ts` authorization/resource cases. Source trace: `core/src/file-access.ts:68,96`; `tool/plugin/{read,write,edit,patch,glob,grep,shell,opencode,image-generate}.ts` all use `FileAccess`; edit lock keys and both patch source/move locks use the same `resolvePath`; `schedule/check.ts:352` also uses it. No per-tool Cartesian execution claim. |
| Configured path permissions versus raw shell patterns | **passed** existing distinct-home `config/agent.test.ts` POSIX and Windows-string cases: path actions expand `~`/`$HOME`, raw shell resources do not. This is Windows-string normalization on Linux, not Windows execution. |
| Explicit instructions/skills/references/worktrees/native move | **passed** explicit instruction/glob fixture with distinct home anchors, existing skill fixtures, new production reference-plugin case and real worktree creation under the explicit filesystem-home directory. Source trace `core/src/session/move.ts:80` uses that same service input for `~`/`~/...`; actual move routing remains covered by existing native artifact move tests, not by the reference-plugin fixture. |
| Implicit global/ancestor/alias discovery | **passed** actual discovery plus `private-discovery.test.ts` Config/plugin loading: project/private directory descendants resolving to OS-home `.agents`, `.claude`, `.opencode` or config roots are excluded; ordinary and explicit config/skill/plugin positives remain. File/directory aliases and reload transitions are covered, with selected-artifact Config/agent/skill proof. Instruction plugin's existing OS-home `AGENTS.md` alias exclusion/private positive remains. Corrected fixtures constrain ancestry to the synthetic runner tree; the initial broader fixture escape is disclosed below, not counted as isolation proof. |
| Explicit cloud paths versus implicit credential defaults | **passed** explicit `CLOUDSDK_CONFIG=~/cloud` through the real Google plugin, reading only synthetic project configuration and observing integration-form defaults. Source classification: `core/src/plugin/provider/amazon-bedrock.ts:28-29` retains private `Global.Path.home` defaults and unchanged explicit AWS overrides; `google-vertex.ts:63-72` uses filesystem home only for explicit tilde paths, preserving implicit private home and Windows APPDATA branches. Credential/provider execution **not run**. |
| Private generated plans, installation/uninstall, service defaults | Shared private/nonprivate `Global` producer proof **passed**. Source classification: `core/src/plugin/plan.ts:31` derives storage, permission and reminder from one private directory; `cli/src/services/updater.ts:190-195` and `commands/handlers/uninstall.ts:29,120-145` retain private implicit install/profile home and unchanged explicit XDG/ZDOTDIR branches; `cli/src/server-process.ts:51-52,68,91` retains private service rejection and ordinary service home/installed-image behavior. These operations **not run**. |
| CLI/TUI/Mini display and environment | **passed** subprocess `debug-paths.test.ts` private/nonprivate output, no leaked `filesystemHome` key or started service; private tool/PTY/Claude child-environment fixture and new producer child imports preserve HOME/XDG. Source classification: `tui/src/app.tsx:347` supplies filesystem home to completion (`component/prompt/autocomplete.tsx:357`), move expansion and prompt/recent-directory display (`component/prompt/index.tsx:283,1642,1996`), workspace abbreviation (`component/dialog-workspaces.tsx:168`); `cli/src/commands/handlers/mini.ts:41` supplies the same input to `tui/src/mini/runtime.lifecycle.ts` directory labels. State/log remain private. Interactive display **not run**. |

### Bounded Control QA Continuation — A1–A3/A11

Exclusive sequential custody started at clean parent `e928f43f85d3dbf8dd74960c9458b359722ed832` / tree `3bacb83f895ad0beae3de9e4201f2363d6229d43` after the prior owner was terminal. Upstream remains unchanged at `8553667b94473ee6845cd7c52d141ceffc321e20` / tree `e1395ae34742748e37786aacc5b03db70192c9e7`; no baseline integration or native generation was needed. A4–A7 are reserved for the next sequential owner; this continuation does not accept the whole unit.

- First focused executable **passed** two inherited selection-notice cases (`ui-slice-first.log`); the retained-file filter term matched no case, so it supplied no file proof. New notice fixtures first **failed** on test construction (shared JsonNode ownership, absent selected-region descriptor and missing step-start event); canonical independent fixtures now use valid selected summary boundaries and **passed** (`ui-slice-focused-second.log`). Compilation attempts **failed** on the test's incomplete Avalonia key signature and `DisplayName` instead of request `Title`; both were corrected without product changes.
- Real child feedback tests **failed** on Enter confirmation and an overbroad manager-button selector. The selector was narrowed to the actual manager overlay; the product AXAML bubble hookup was removed and replaced by the existing tunnel-key mechanism. Exact twelve-case reproof **passed** (`feedback-exact.log`). Grouped full-copy tests initially **failed** by observing a different clipboard seam; reading the actual headless clipboard fixed the fixture, and ten notice/copy cases **passed** (`notice-copy-exact.log`). Cumulative focused control proof **passed** 22 (`ui-slice-regressions.log`).
- First eight screenshots were generated but visual inspection **failed** on narrow feedback clipping and light-host hover/disabled contrast. The feedback editor now uses existing chrome/resources and wrapping; reached prompt/tool file and feedback-button template states use the existing semantic palette. Tool-result filenames use a constrained Grid rather than an unbounded horizontal StackPanel. Final eight screenshots were generated and directly inspected: **passed** (`ui-slice-snapshots-final.log`, directory above). This does not certify an interactive desktop or redesign the inherited palette.
- Exact helper-driven child artifact reproof **passed** 13 (`feedback-artifact-first.log`), then **passed** 13 with the native same-session batch/selected-attribution assertions (`feedback-artifact-batch.log`). The three added cases use a deterministic scripted provider, not a real provider/account or LLM judgment. Existing plain-reject, project-grant and moved-parent cases remain intact.

Final cumulative proof: normal solution/AXAML build **passed**, zero warnings/errors (`ui-slice-build-final.log`); canonical fast **passed** 2,381 with four existing Windows-only skips (`ui-slice-fast-final.log`); helper all-slow **passed** 93/93, Runtime 72 and Controls 21 (`ui-slice-slow-final.log`), under unchanged watchdogs. This final fast run includes the added assistant/compaction paired-failure case, selected-copy activation with changed/deleted original files, and DebugHost host-local suppression assertion. No headless bootstrap failure recurred. The current DebugHost linux-x64 artifact remains `2.2.5-avalonia.dev`, source/gitlink `8553667b94`, SHA-256 `6f4e65621bb2f57252d45effa521c9c4ad2c7fa5ea848e9ca5dd268c2ac6909b`; actual bytes, stamp, gitlink and both pins agree. Upstream generation/checks for this unchanged native source are **not applicable** to this continuation; earlier proof is inherited, not rerun.

**Bounded handoff: DONE for A1–A3/A11, not whole-unit acceptance.** Terminal product subtraction: the swallowed feedback bubble-key hookup and reached unbounded tool-file layout were replaced; no compatibility route, new product seam, limit, retry, skip or watchdog change. Decision candidates: **none**. Blockers: **none** for this finite Linux/headless/current-artifact slice. Human-checkpoint candidates: **none**. Whitespace, conflict, local Markdown links and task/artifact hygiene checks **passed**. The additive parent commit containing this receipt is the durable handoff; all launched commands are terminal and custody is quiescent. No upstream mutation, publication, protected-root integration or worktree cleanup occurred. Windows/managed-WSL interactive associations, real providers/profiles, deployment and assistive certification remain **not run**, not silently passed. Next owner: finish A4–A7 from this exact retained candidate/history; only the primary can accept the whole unit.

### Prompt Continuity QA Completion — A4–A7

Historical checkpoint: the aggregate-route limitation below is superseded by the final observability proof that follows; its original failures and proposed disposition remain preserved, not adopted as a split-proof bypass.

Exclusive sequential custody began at clean parent `a362933719c605ea9a906c16d8feac120b566a69`, tree `b5820ad5402aa31c7cf4a4bd631dba463398e06b`, after the prior writer was terminal/quiescent. No integration was needed. Upstream remains clean `tui-parity` at `8553667b94473ee6845cd7c52d141ceffc321e20`, tree `e1395ae34742748e37786aacc5b03db70192c9e7`; gitlink, Runtime and SidecarEnsure pins remain aligned. This continuation adds application tests/evidence and corrects the context percentage's draft-versus-committed ownership, without product API, native source/schema or dependency changes. Terminal product subtraction: the context header's coupling to draft `SelectedModel` and its picker-change refresh; committed native capability facts now supply its denominator. Inherited subtraction/repairs remain intact.

- Earliest focused held-start/send/failure checks **passed** 3 (`draft-slice-first.log`). Seven new target/payload cases initially had test compilation errors (incorrect helper/member names), then six passed and the non-submitting action case **failed** because its fixture did not advertise Compact: `/compact` correctly became ordinary text. Supplying the real capability fixed the fixture; exact reproof **passed** (`continuity-action-exact.log`). No product dispatch fallback was added.
- Current-artifact selected-action import first **failed** HTTP 400 because the fixture lacked required inline `source` and skill `name`; those canonical fields were supplied. Subsequent assertions **failed** by conflating child `parentID` with fork provenance, then by looking for `messageID` outside native `fork.boundary`. Correct native boundary assertions now **passed** (`continuity-artifact-fourth.log`). Public Undo/Fork/Redo/commit worked without product changes. Unavailable skill **passed** initially; its expanded missing-original attachment-only case **passed** (`continuity-artifact-file.log`). All provider traffic used the deterministic loopback provider.
- Media/identity tests initially hit an ambiguous target-typed invocation compile error; explicit invocation fixed it, and eight cases **passed** (`continuity-host-first.log`). Three held control append/fork/retirement cases **passed** (`continuity-actions-first.log`). Later held-native-wait retirement and actual startup token-cancellation checks **passed** 3 (`continuity-retirement-final.log`). Host tests first had one incorrect export-helper compile reference, then four lifecycle cases **failed** because direct host-managed startup lacked its required runtime configuration; corrected fixtures' exact reproof **passed** 4 (`continuity-host-exact.log`). Live multi-pane history/restart and selected/full fork cases passed on their first executable run.
- A fake `IStorageFile` was rejected by Avalonia's non-user-implementable interface contract at compilation. It was removed, using the actual headless window storage provider against task-local files instead; intake/recall/resend then **passed**. DebugHost seed/back **passed**, as did native ordinary/active/command Unicode identities and remote source mapping (`continuity-final-gaps-first.log` for those executable projects; its Controls compile failure is not counted as a pass).
- Rendering the Unicode payload test with the ordinary mock headless shaper **timed out** at the unchanged per-test 90-second fuse (`continuity-final-gaps-second.log`); exact unchanged rerun also **timed out** (`continuity-recall-exact.log`). Three diagnostic runs likewise timed out, localizing the synchronous stall to `TextBox.CaretIndex` during multiline append after successful recall; temporary instrumentation was removed. The same Unicode recall/blank-line append path through production controls **passed** with the already-established Skia/Inter shaping project (`continuity-real-shaping-first.log`). The payload/ordinary-active-command test remains in the mock project without a rendered caret; real keyboard/shaping proof lives in `PromptContinuityShapingTests`. This is test-backend evidence separation, not a product retry, skip, deadline expansion or assertion deletion. Exact payload test plus intake/text-options/`/new` and old-state checks **passed** 8 (`continuity-final-gaps-third.log`). No claim is made that the mock shaper itself was repaired.

- The first cumulative fast run **failed** only in `AllActiveSubagentPanelsPendingApprovalRequestCancelsGraceAndClosesAfterInactiveGrace` before entering its delegate (`DefaultRenderLoop.Add` / `AvaloniaHeadlessPlatform.Initialize` wrong-thread access); 2,413 cases passed with four existing Windows-only skips (`continuity-fast-final.log`). Exact unchanged reproof **passed** (`continuity-context-first.log`), preserving the inherited harness-failure disposition rather than adding retries/skips.
- Final A4 source trace found the context percentage still read draft `SelectedModel`. The new fixture first **failed** because its unmounted control correctly deferred transcript projection; a mounted fixture then reproduced the actual defect: choosing the uncommitted 200K model changed 4.1K (1%) to (2%). Removed the draft refresh/coupling and derive the context window from committed capabilities. Exact regression plus related context/footer checks **passed** 7 (`continuity-context-exact.log`); per-message footers remain unchanged while committed selection updates the percentage.

- The next cumulative fast run again **failed** at the same pre-delegate headless bootstrap (`continuity-fast-confirmation.log`), 2,414 passed/four existing skips. A detailed Zellij run and four-case predecessor selection reproduced it (`continuity-host-order-diagnostic.log`, `continuity-host-close-falsifier.log`): the preceding shell-state/transition fixtures returned while asynchronous window close was unfinished. Those reached fixtures and new persistence fixtures now await the existing close/drain helper. Exact predecessor/failing/new lifecycle selection **passed** 11 (`continuity-host-close-exact.log`). No shared dispatcher rewrite, sleep, retry, skip or deadline expansion was added. This diagnoses the reproduced sequence, not every historical framework exception.

Final corrected normal solution/AXAML build **passed**, zero warnings/errors (`continuity-build-terminal.log`); canonical fast **passed** 2,415, four existing Windows-only skips, zero failures (`continuity-fast-terminal.log`). Earlier A1–A3/A8–A12 bounded evidence is retained and included in that cumulative reproof. Native root/generation/package checks are **not applicable** to this unchanged-upstream continuation; prior 35-task root and 587-case Core/config proof remain inherited, not rerun.

Final helper all-slow **timed out** at the unchanged 360-second test-stage watchdog after Runtime **passed** 74/74 in 4m10s and before Controls finished (`continuity-slow-terminal.log`). A diagnostic attempt also **timed out**, Runtime **passed** 74/74 in 4m04s (`continuity-slow-timing.log`); its requested detailed logger was ineffective because the helper passes extra arguments after the RunSettings delimiter. The helper was not changed. A separately supervised direct Runtime timing diagnostic against the already helper-verified app-local artifact **passed** 74/74 in 4.26 minutes (`continuity-runtime-timing-diagnostic.log`): the new selected-action and missing-skill cases took about 2s and 1s; existing setup-owner-death proof took 36s and nested-MSBuild proof 19s. No individual failure or task-local causal timing defect was established. This diagnostic is not substituted for canonical helper acceptance. The remaining Controls slow selection through the helper **passed** 21/21 in 2m10s (`continuity-slow-controls-terminal.log`). All 95 slow cases have passing current-candidate outcomes, but the aggregate all-slow route has **not passed**. Do not rerun it unchanged, widen its watchdog, or silently accept split coverage on this receipt's authority.

The DebugHost `linux-x64` artifact remains `2.2.5-avalonia.dev`, source/gitlink `8553667b94473ee6845cd7c52d141ceffc321e20`, executable SHA-256 `6f4e65621bb2f57252d45effa521c9c4ad2c7fa5ea848e9ca5dd268c2ac6909b`; actual bytes/stamp/gitlink/pins agree. The local handoff commit containing this record preserves all inherited history. Final whitespace/conflict/link/task-scope checks **passed**; no active repository commit hook was present. All launched commands are terminal, watchdog-owned groups have terminated, and custody is quiescent.

**QA-COMPLETE: BLOCKED only on aggregate-route disposition, not a missing product subsystem.** Decision candidate (**proposed**, not adopted): accept the recorded complete per-case slow coverage as a bounded substitute only with explicit primary/user scope authority; otherwise investigate the existing route's cumulative timing without widening watchdogs or changing test selection to hide coverage. No major-gap human-checkpoint candidate was found. Windows/managed-WSL interactive associations, assistive certification, real providers/accounts/profiles and deployment remain **not run**. Before later real-profile activation the operator must be told D8 removes all old private session allow/ask/deny overrides. No publication, shared/protected-ref integration or cleanup occurred. Next owner: primary reviews this exact committed candidate and the aggregate proof limit; no acceptance is claimed here.

### Canonical Aggregate Observability And Final QA Candidate

Exclusive finishing custody began at clean parent `26bc5c203f78e09fef9dc42c642bc32688853dae`, tree `8ae2a4a49982ae11378a0020e93c49551aa1eb0e`, after both the prior writer and targeted investigator were terminal. Assigned worktree/branch remain `$HOME/source/repos/worktrees/OpenCodeAvalonia-tui-parity-research` / `ai/tui-parity-research`. No integration was needed. Upstream remains clean at `8553667b94473ee6845cd7c52d141ceffc321e20`, tree `e1395ae34742748e37786aacc5b03db70192c9e7`; gitlink and both pins agree. Product/native source, application tests, dependencies and artifact bytes are unchanged in this continuation. Terminal product subtraction: **none**.

The primary supplied terminal read-only investigation `review-b32ef325391b`: the two added Runtime cases did not explain the aggregate growth; no task-local needless wait was established, external contention remained unproven, and the previous extra logger argument was inert after the helper's RunSettings delimiter. The primary authorized only actual-route observability, not wider budgets or split acceptance. The helper now passes `--logger "console;verbosity=detailed"` **before** the existing delimiter. Extra arguments remain after it, preserving the no-dump boundary. The small retained change exposes completed case durations and project progress; it is not a performance repair or an alternate route.

- First executable **passed**: `bash tests/TestRouteScripts.Tests.sh`, with task-local `TMPDIR` (`artifacts/qa-tui-parity/aggregate-observability-script-fixture.log`). The existing fixture now also verifies the active logger boundary, default `Speed=Slow`, `-m:1`, `90s` per-case/no-dump arguments and actual watchdog invocations at 30/300/360 seconds with TERM/15-second KILL. Its recording timeout wrapper delegates to real GNU timeout; the existing TERM-resistant preflight termination check still passes. Bash parser checks **passed** for the helper, fixture and unchanged watchdog.
- Exactly one canonical `bash scripts/run-slow-tests-with-sidecar.sh` run **passed**, exit 0, starting `2026-11-05T17:21:44.446304Z`. A Python standard-library reader prefixed output with monotonic receipt elapsed times in ignored `artifacts/qa-tui-parity/aggregate-observability-slow.log`; the existing task-local `TMPDIR` isolation was retained, without test-selection or watchdog overrides or other environment workarounds. Preflight/provision **passed**, provisioning/build took 10.086s with zero warnings/errors. Test stage **passed** in 348.819s (11.181s below its unchanged 360s deadline); whole route 359.247s.
- Runtime **passed** 74/74, VSTest 218.490s; Controls **passed** 21/21, VSTest 98.244s. All 95 unique detailed case identities were counted: the Runtime set exactly matches the prior 74-case diagnostic and Controls matches all 21 source-tagged slow cases. Core and all six projects after Controls completed with their expected empty slow selection, including final DumpMcp; the route did not stop at the last passing Controls case. The opt-in Windows lifecycle case's guarded no-op is not Windows execution proof. No test failed, skipped, retagged or was deselected by this change.
- New output shows the existing setup-owner-death case at 50s, nested MSBuild at 14s and the four huge transcript cases at 13–17s. Controls started promptly after discovery and completed normally; no stuck lock or teardown was observed. Receipt timestamps are output-arrival observations, not lock instrumentation. Earlier 244–250s Runtime / 130s standalone Controls and both aggregate timeouts remain valid history. This pass closes the absent aggregate result but does **not** establish the cause of timing variation or promise repeatable timing headroom. No unchanged broad rerun, retry, timeout expansion, split substitute or speculative lifecycle repair followed.
- Artifact verification **passed**: app-local DebugHost `linux-x64` / `2.2.5-avalonia.dev`, source/gitlink `8553667b94`, executable SHA-256 `6f4e65621bb2f57252d45effa521c9c4ad2c7fa5ea848e9ca5dd268c2ac6909b`, actual bytes matching the stamp. Aggregate log SHA-256 `8ce55b6befffbc1415fed497e2ebd48ecb4ca49eeb2d342c4ca47ee76796037a`; fixture log SHA-256 `a3b448bf24c45522fa913aac138b88ba081950e67711d1de76b3b1f9313a0fe2`. These retained ignored logs are diagnostic evidence, not committed application data.

Inherited final solution/AXAML build **passed** with zero warnings/errors; canonical fast **passed** 2,415 with four existing Windows-only skips. They were **not run** again for this logging-only continuation; the affected script fixture and actual canonical slow route were reproved. Native generation/root/package reruns are **not applicable** to this unchanged native source; inherited 35-task root, 587-case Core/config (one existing platform skip), finite A1–A12 proof and inspected headless captures remain current within their recorded limits.

**QA-COMPLETE: DONE for the assigned aggregate finishing outcome; complete local QA candidate awaiting primary review/acceptance.** Decision candidates: **none** beyond the explicitly authorized logger. Blockers: **none** for the bounded local candidate. Human decisions / major-gap checkpoint candidates: **none**. Final whitespace/conflict/local-link/task-scope checks **passed**; no active commit hook was present. The additive task commit containing this record is the durable handoff. All launched commands are terminal; process inspection found no test host or route still running, and custody is quiescent. No publication, shared/protected-ref integration, history rewrite or worktree cleanup occurred. Windows/managed-WSL interactive associations, assistive certification, real providers/accounts/profiles and deployment remain **not run**; D8 disclosure remains required before real-profile activation. Next owner: primary performs complete-candidate reconciliation and targeted hard-risk review, then owns acceptance; this worker does not declare it.

### Targeted A12 Descendant-Alias Repair

Primary-adopted finding from terminal read-only reviewer `review-5cb36ffb02dc`, reviewing exact parent `8fde4d06f9175849e25c76420c19927a646812ea` / native `8553667b94473ee6845cd7c52d141ceffc321e20`: D9/§4.8 directory exclusion did not exclude descendant files resolving into filesystem-home global roots. An ordinary project `.opencode/opencode.json` symlink could override private settings; automatic agent/skill and compatibility scans shared the gap. This is an ordinary existing-mechanism correction, not an absent subsystem or new product decision.

Exclusive custody was reverified at those clean tips (parent tree `5640e30f593b384e5f8ccbc44040c8d33f0f5a10`, native tree `e1395ae34742748e37786aacc5b03db70192c9e7`). The primary reconciled the earlier observability owner's premature return while aggregate validation was active: that owner subsequently finished the expected seven-path commit `8fde4d06f`; attempted replacement `review-bd0dc11faddf` performed only read-only preflight, saw the late commit and stopped with no edits/commits. Primary inspected the final delta, clean state and absence of task processes; independent review then observed unchanged tips. No conflicting mutations occurred. This fresh owner independently verified clean tips and no active test route before writing.

- First executable **failed as expected**, through real `Config.layer`: an isolated project file alias imported `external-sentinel` instead of retaining `private-sentinel` (`alias-first.log`). No filtered-result mock or production ancestry cap was used.
- Reused the existing private exclusion set as one resolved implicit-source predicate. Config directory documents and automatic agent/command/skill/compatibility/plugin-source descendants now use it at their discovery/load boundaries, including reload. Explicit config files and configured skill/plugin paths retain their purpose; duplicate skill roots explicitly requested by configuration remain explicit. No symlink ban, new filesystem security framework, public schema, migration or alternate compatibility route was introduced. Terminal subtraction: the directory-only private exclusion implementation was replaced by its shared descendant-aware predicate; unrelated permission reset/Always mechanisms are unchanged.
- New actual Config/agent/skill/compatibility/plugin-source fixtures prove private exclusion, ordinary project positives, explicit-path positives, configured permission effects, file/directory aliases and allowed-file → excluded-alias reload. Command loading has a matching local/explicit/alias case. Initial expanded fixture/typecheck **failed** on missing exposed test services, branded IDs and incorrect clock-helper use; corrected exact four-case reproof **passed**. Final focused selection **passed** 85; repeated new fixtures **passed** 40/40.
- Broader regression initially **failed**, 496 passed/3 project cases failed: inherited additional project/reload fixtures still walked enclosing Git/config ancestors. Watch diagnostics also exposed out-of-fixture ancestor subscriptions. No raw configuration was deliberately inspected or copied; whether that initial run read external config contents was not established, so zero external access is **not claimed** and that run is not isolation proof. Applied the existing test-only ancestry decorator to the reached fixtures and disabled platform system config in their discovery setup, without changing production ancestry. Exact three failures **passed**; corrected broad Config/plugin/project/database/permission/file-access/private-environment/worktree selection **passed** 499/499 over 30 files (`alias-broad-final.log`), with zero logged watcher paths outside the synthetic runner root. Additional database-migration/environment/instruction/reference/session-create preservation **passed** 119, one existing platform skip (`alias-preservation.log`); the earlier command's nonexistent `migration.test.ts` argument supplied no migration proof. Root `bun run check` **passed**, 35 tasks (`alias-root-check.log`); no public schema/API change, so regeneration **not applicable**.

Native local commit `1102e0fbb1f8a3fd6b69152f7d93ee23c45b49ea`, tree `73152b6855e7fe0cc787b69d65664776ed3588ec`, descends directly from `8553667b94`. Parent gitlink and both pins are aligned in the local candidate containing this checkpoint **before** SidecarEnsure. New exact-artifact proof uses only synthetic distinct homes/private roots, real Config/agent/skill HTTP loading, implicit alias exclusion and an explicit skill positive; project discovery remains disabled there to exclude checkout ancestors, while source fixtures prove the project route.

Parent construction commit `ed102ae4585a3c5e7deb03d3af3885f21d12b80a`, tree `1f308a5165cdac5da1abbb6451f022930eb73c7b`, durably recorded native `1102e0fbb1` and both pins before SidecarEnsure. This final continuation changes only evidence docs after that product/test candidate.

- Canonical helper selected-artifact check **passed** 1/1 on its first run: `NativeArtifactPrivateImplicitDescendantsExcludeHomeAliasesButExplicitSkillsLoad` (`alias-artifact-first.log`). Real private HTTP config excludes the aliased document, local agent retains deny, automatic agent/skill and compatibility aliases are absent, ordinary local definitions and explicit filesystem-home skill are present. No provider/LLM or interactive launch is involved. This is private-global descendant artifact proof plus source-level project descendant proof, not an artifact project-ancestry claim.
- Normal `dotnet build OpenCodeAvalonia.sln -m:1` **passed**, zero warnings/errors (`alias-build-final.log`). Canonical fast **passed**, 2,415/four existing Windows-only skips (`alias-fast-final.log`). Canonical helper all-slow **passed** 96/96 (Runtime 75, Controls 21), with every remaining project completing and exit 0 (`alias-slow-final.log`), starting `2026-11-05T17:58:52.955692+00:00`: test stage 315.790s, whole route 318.039s, unchanged 360s watchdog. No repeat, widened deadline, retag, selection workaround or split substitute. Earlier aggregate failures remain historical; no causal timing claim is added.
- Artifact bytes/stamp/pins/gitlink **passed**: app-local `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode`, `linux-x64`, `2.2.5-avalonia.dev`, native/gitlink `1102e0fbb1f8a3fd6b69152f7d93ee23c45b49ea`, executable SHA-256 `01e5ab758719ea83636257504fdccdeacec32c643e0f3ecb05fab5ef4e0c2e60`. SidecarEnsure used frozen Bun install and the baseline current-RID CLI build; no lock/schema/generated API change. Native-only state is valid locally; publication remains not requested.

**REVIEW-AND-REPAIR: DONE for the assigned A12 defect, not primary acceptance.** Decision candidates: **none** beyond D1–D9. Blockers: **none** for this local candidate. Human decisions / major-gap candidates: **none**. Final whitespace/conflict/link/scope/pin checks **passed**; no active commit hook was present. All foreground validation is terminal and process inspection found no task test route; custody is quiescent. The additive task commit containing this final receipt is the durable handoff. No publication, shared/protected integration, history rewrite or worktree cleanup occurred. Windows/interactive/real-provider/deployment validation remains **not run**; no real-profile reset/activation occurred. The initial inherited fixture isolation limitation above is retained rather than asserting no external discovery probes. D8 disclosure remains required before later real activation. Next owner: primary performs targeted re-verification of the adopted descendant-alias finding and owns whole-unit acceptance; no new full review wave is requested.

### Primary Acceptance — Bounded Local Phase One

Primary `@qa` accepts the bounded local Linux/headless/current-RID phase-one product candidate at parent `0ffa5782d4c0387bd49cfa7b7e72f46e88a73ded`, tree `711a43f447408dd21dfe5bec0717f9cd5da88ba6`, with native `1102e0fbb1f8a3fd6b69152f7d93ee23c45b49ea`, tree `73152b6855e7fe0cc787b69d65664776ed3588ec`. The primary reconciled the complete A1–A12 ledger, actual candidate/history, final artifact and documentation. Product/test proof was run at `ed102ae4585a3c5e7deb03d3af3885f21d12b80a`; `0ffa5782d` and this acceptance reconciliation change documentation only and do not stale that product evidence. This records the primary's disposition, not independent acceptance by the documentation worker.

Terminal targeted reviewer `review-241c67d5895d` returned **TARGETED-CLEAN / targeted-verified** on `0ffa5782d` / `1102e0fbb1`. The prior P1 from `review-5cb36ffb02dc` is closed by the shared actual-source/reload predicate across Config, agent, skill, command, compatibility and automatic plugin loaders, preserving explicit and nonprivate positives. The reviewer read the complete bounded deltas/tests/logs and independently hash-verified the actual artifact; tests were **not run** again by that reviewer. The original reset/project-permission/home review had no other material findings. The primary adopts this closure as implementation of existing D9; D1–D9 remain the sole adopted decisions, all **used**, with no new defaults.

Final meaningful proof on the unchanged product candidate:

- Normal solution/AXAML build **passed**, zero warnings/errors; canonical fast **passed** 2,415 with four existing Windows-only skips. Canonical helper all-slow **passed** 96/96 (Runtime 75, Controls 21), all remaining projects completed, exit 0; test stage 315.790s / whole route 318.039s under the unchanged 360s test-stage deadline.
- Native root **passed** 35 tasks; corrected regression/preservation **passed** 618 with one existing platform skip; repeated alias fixtures **passed** 40/40; selected-current-artifact Config/agent/skill proof **passed** 1/1. Earlier generation proof is inherited and unaffected by the internal repair. Logger/script fixture **passed**, with no selector, deadline or dump-policy change. The proposed split slow-validation substitute is rejected/unneeded, not an adopted bypass.
- Current normal/narrow host-light/dark headless captures (four scenes) and selected/feedback captures (eight scenes) were directly inspected. The inherited dark palette and unrelated light-host placeholder limitation remain; no formal accessibility certification is claimed.
- Exact app-local DebugHost `linux-x64` artifact: `2.2.5-avalonia.dev`, source `1102e0fbb1f8a3fd6b69152f7d93ee23c45b49ea`, SHA-256 `01e5ab758719ea83636257504fdccdeacec32c643e0f3ecb05fab5ef4e0c2e60`. Actual bytes, stamp, gitlink and both source pins agree.

Historical source/generation/build failures, aggregate timeouts and their dispositions remain above. Initial inherited fixtures made out-of-fixture ancestry probes; external content access was not established, so zero external access is not claimed. Corrected synthetic isolation proof passed. Windows/managed-WSL execution, interactive default-app usability after frontend closure, real provider/account behavior, assistive certification and deployment are **not run** and are not part of local acceptance. No live-profile activation/reset occurred. **Before deployment/upgrade activation, warn the operator that D8 clears all stored private session allow/ask/deny overrides once, including restrictive overrides, while preserving conversations, global/project configuration and native project grants.** Nothing is activated by this receipt.

**Decisions for Review:** D1–D9 used. **Blockers:** none for the local unit. **Human Decisions:** none. **Bypasses:** none. Existing expansion exclusions remain unchanged. Publication, shared/protected-root closeout and cleanup are **not requested**. The additive docs-only commit containing this receipt supplies the final documentation handoff; product tests for that wording-only change are **not applicable**. Next owner: primary issues the overall handoff from the clean committed candidate; future operator/platform/deployment work requires separate authority and the warning above.

Documentation finishing checks **passed**: whitespace, conflict markers, 67 local Markdown links/anchors, current-wording/history classification and complete five-document scope/diff review. No active commit hook is installed; no source/test/script/upstream edits or executable QA reruns were made. The native checkout and both source pins remain unchanged; this foreground-only documentation assignment leaves no active command or writer after its local commit.

## Retained Research Record

The material below preserves the original broader research baseline and then-proposed alternatives. The operative scope/decisions above now control phase one; “unselected” or narrower baseline behavior below is not authority to undo later user choices. Deferred findings remain research, not implementation obligations. Original document-only checks validate that earlier capture, not the new product work.

## Evidence Baseline

| Item | Identity / status |
| --- | --- |
| Parent investigated source | `3e6e0d7e79a9045ea8749f9ae60cbe56bb9adc95` |
| Selected custom upstream | `3b4ef7bf2473bf325b61b358322f6accf5604870`, `2.2.5-avalonia.dev` |
| Official comparison source | OpenCode 2.2.5, `9bbb8ce18c80f099e0e448775f59d965ead40a21` |
| Artifact workspace | `$HOME/source/repos/worktrees/OpenCodeAvalonia-tui-parity-research` |
| Artifact branch | `ai/tui-parity-research`, allocated from the parent baseline above |
| Scope of evidence | Source/Git inspection and prior read-only consultations; no live user profiles or sessions inspected |
| User's deployed binaries / exact TUI profile | Unknown; not verified by the investigation |
| Runtime / interactive comparison | not run |

The original audit ran read-only in `$HOME/source/repos/OpenCodeAvalonia` on clean `dev_local`. This documentation workspace was subsequently allocated from exactly the same parent tip using the repository helper; its submodule was initialized offline at the unchanged selected gitlink. No network publication, product build, package restore, app launch or real-profile inspection was part of either the audit or this capture.

The comparator is the **full TUI** at the matched source, not an assumption that full TUI, Mini and Desktop have identical behavior. The consulted researchers compared the relevant full-TUI files with the official base and reported no custom differences in the examined notice, selection and broader operator features; custom TUI changes in the selected delta concern Mini. This is not an exhaustive Mini/Desktop audit or proof of the exact executable the user was running.

### Evidence Provenance

| Evidence source | Scope and disposition |
| --- | --- |
| Primary source inspection | Exact Git identities; native event/HTTP adapter and schema boundaries; generated-client and Solid data-layer architecture; current upgrade/proof records; direct reconciliation of decisive notice, picker, submission, permission, home-resolution, Form, queue/Stop and move paths. |
| Read-only consultation `review-6ac2931ce876` | Transcript, instruction/skill/synthetic notices, target-selection timing, submission options, tool-result content, existing test assertions and compact-notice precedent. Returned a completed bounded source investigation, not executable acceptance. |
| Read-only consultation `review-bd3836c759a4` | Native versus custom permission lifetime/precedence, sibling and move behavior, private-profile home semantics, direct/routed Forms and MCP elicitation. Returned completed source findings and unadopted alternatives. |
| Read-only consultation `review-d88e813479c7` | Remaining session/operator workflows, already-present capabilities, absent frontend connections, host surfaces and native reuse opportunities. Returned completed bounded source comparison, not a product-completeness verdict. |

These consultations supplied evidence, not competing plans or approved scope. This document is the primary-owned synthesis; it intentionally does not reproduce tool transcripts, raw user data or sensitive configuration.

### Source Notation

Line references below refer to the exact baseline trees, not to whatever a future branch happens to contain. Recover them with ordinary Git file inspection at the recorded parent/upstream tips if paths later move.

| Prefix | Repository-relative root |
| --- | --- |
| `C/` | `src/OpenCodeAvalonia.Core/` |
| `R/` | `src/OpenCodeAvalonia.Runtime/` |
| `V/` | `src/OpenCodeAvalonia.Controls/` |
| `H/` | `samples/OpenCodeAvalonia.ZellijSampleHost/` |
| `RT/` | `tests/OpenCodeAvalonia.Runtime.Tests/` |
| `VT/` | `tests/OpenCodeAvalonia.Controls.Tests/` |
| `HT/` | `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/` |
| `U/` | `upstream/opencode/` |
| `T/` | `upstream/opencode/packages/tui/src/` |

**Evidence language:** source-backed means the reached producer/consumer differs in the checked-in code. A user symptom remains unverified where timing, deployed version, configuration or a particular interaction sequence was not reproduced. Existing tests named here were inspected as source, not run in this audit. A candidate observation describes how a later owner could distinguish explanations; it is not a scheduled test task or an acceptance gate adopted by this document.

## Overall Synthesis

- OpenCodeAvalonia already uses the native V2 engine. The strongest remaining duplication is client-side event/message interpretation, selection state and custom approval semantics, not a second complete OpenCode engine.
- The user experiences these differences in SampleHost, but many originate in reusable Core/Runtime/Controls. Sample-local compensating state would not address that ownership.
- Native semantics sometimes survive transport but are discarded during normalization: short descriptions, instruction metadata, skill identities, typed Form fields and tool-result files are concrete examples.
- Some differences are deliberate and explicitly tested, especially session-local Always and immediate picker mutation. Those tests establish the current implementation contract, not TUI equivalence.
- Several features already have native or C# runtime support but no operator-facing consumer. Missing wiring is different from a missing subsystem.
- The upgrade did include substantial API/lifecycle/artifact analysis. The gap is not accurately described as “no analysis was done”; it is the absence of complete reference-client behavioral reconciliation across the reached user workflows.
- None of these findings establishes that the user's intended compaction customization must be removed.

## Flat Research Inventory

The identifiers below are stable research references. Section 1 maps the selected findings and the deliberately partial F15 scope; all other findings remain unplanned. The following alternatives and source observations describe the original audit, not a competing decision list.

### F01 — Instruction-file notices lose their display semantics

**Observed source path**

- Reading a file can discover instructions and emit full model-facing text, a short display description and instruction-source paths: `U/packages/core/src/tool/plugin/read.ts:82-103` and `U/packages/core/src/session/instructions.ts:75-79`.
- Instruction updates/removals freeze model-facing update text: `U/packages/core/src/session/instruction-state.ts:38-58`. Native projection produces a `system` message with `description`, `notice: "instructions"` and `instructionSources`: `U/packages/core/src/session/message-updater.ts:158-168`.
- Canonical HTTP messages preserve those facts; the C# global event hub delivers intact event envelopes: `U/packages/server/src/handlers/session.ts:140-149`, `R/OpenCodeGlobalEventHub.cs:119-163`.
- `R/OpenCodeNativeSessionState.cs:554-561` converts system/synthetic/skill text into Markdown and retains only text-part metadata named `source` and `label`. The native short description and grouping facts do not reach the presentation contract.
- Controls consequently uses ordinary prose rendering; special collapsed treatment is limited to recognized generated context/background results: `V/OpenCodeMessageRenderState.cs:318-358,548-552`.
- The TUI uses the description rather than the full instruction body and groups consecutive instruction loads by distinct file count: `T/routes/session/index.tsx:2102-2127`, `T/routes/session/group-view.tsx:234-262`.

**Additional live-versus-history difference:** `R/OpenCodeNativeSessionState.cs:332-340` copies `data.description` and `data.metadata` for `session.instructions.updated`, although those fields are not the canonical source of the instruction notice. The native message updater derives display information from `delta` and envelope metadata. Merely rendering a description after HTTP hydration would leave the live path inconsistent.

**Interpretation:** a source-backed explanation for the reported large blurbs; not evidence that instruction loading itself should change. Research suggested preserving native notice facts through shared contracts and using compact presentation without truncating model input. That direction is unselected. A useful later observation would compare load/update/removal live events with subsequent HTTP hydration and verify unchanged complete bodies.

### F02 — The same notice translation loses other message distinctions

| Native/TUI behavior | Current C# difference | Evidence |
| --- | --- | --- |
| Undescribed internal synthetic messages are excluded from the visible TUI transcript. | Generic synthetic text is rendered as a body. | `T/routes/session/rows.ts:388`; `U/packages/tui/test/cli/tui/session-rows.test.ts:402-435`; `R/OpenCodeNativeSessionState.cs:554-561`. |
| Skill activation has identity/name and compact `Skill {name}` presentation. | Full instructions become text; live `session.skill.activated` is converted to `system`, unlike canonical `skill`. | `U/packages/core/src/session/message-updater.ts:183-192`; `T/routes/session/index.tsx:2149-2154`; `R/OpenCodeNativeSessionState.cs:332-340,554-561`. |
| Native restart synthetic text has a human description, “Continuing after restart.” | Description loss exposes model-facing continuation text instead. | `U/packages/core/src/session/execution/restart.ts:102-106`; same normalization path as F01. |
| A move produces a typed location-switch message. | Live handling updates placement only; normalization has no location-switch body, so hydration can yield an empty ordinary row. | `U/packages/core/src/session/message-updater.ts:122-134`; `T/routes/session/index.tsx:2063-2069`; `R/OpenCodeNativeSessionState.cs:267-275,548-605`. |
| TUI suppresses a terminal error already represented by the matching assistant failure. | C# retains both assistant failure and failed-idle presentation. | `T/routes/session/rows.ts:373-385`; `R/OpenCodeNativeSessionState.cs:313-323,411-418,519-525`. |

These are related semantic losses, not evidence for a blanket “hide system/synthetic messages” rule. Typed background-result notices now intentionally remain visible and navigable; special compaction/retry behavior must not disappear as collateral cleanup. String matching on phrases such as “Instructions from:” would lose the native distinction and was not identified as a sound source of authority.

Candidate observations retained from the audit: compare live and hydrated skill/restart/move notices, preserve typed background results, and project a paired assistant/execution failure without duplicate terminal output.

### F03 — Reasoning/model/agent pickers commit immediately instead of retaining drafts

- Provider/model/agent/variant picker callbacks immediately invoke setters: `V/OpenCodeControl.Composer.cs:589-678`.
- Runtime POSTs native `/model` or `/agent`: `R/OpenCodeRuntimeSession.NativeActions.cs:74-98`.
- Native selection emits switch messages, and C# turns each into ordinary `Agent:` / `Model:` text: `U/packages/core/src/session/message-updater.ts:94-120`; `R/OpenCodeNativeSessionState.cs:259-265,595-596`.
- The TUI stores per-session/per-agent draft choices, including variants, and commits the captured choice at submission: `T/context/local.tsx:100-115,266-317,488-494`; `T/component/prompt/index.tsx:1281-1308,1375-1378`.
- Blank Enter in an existing TUI session also commits the current selection before handing off to queued-prompt promotion. Commands inherit the captured composer selection before server-owned command overrides: `T/component/prompt/index.tsx:1303-1333`.
- Native unchanged-model selection is idempotent; agent selection is not equivalently suppressed: `U/packages/core/src/session/session.ts:106-124`. The TUI checks the existing agent before switching it.

**What this proves:** rows accumulating while the user tries different choices have a concrete source explanation. It does not establish how many native requests/events one isolated click produces in the user's deployed UI. The TUI has separate agent/model switch presentations (`T/routes/session/index.tsx:2060-2086`), so one combined agent-plus-model line would be an additional UX choice, not a literal stock guarantee.

**Existing evidence:** `VT/OpenCodeControlTests.BaselineLayout.cs:1544-1550` explicitly expects immediate picker mutation; `U/packages/tui/test/context/local-selection.test.tsx:37-80` demonstrates per-agent choice retention.

**Discussion only:** draft-versus-committed selection is the actual behavioral question, not just hiding transcript rows. Public programmatic setters and UI draft interactions need not be assumed identical. A discriminating future observation is repeated picker changes with no send, followed by one submission and inspection of its captured target/native writes.

### F04 — Text-only structured submission drops supplied options

`V/OpenCodeControl.axaml.cs:1010-1017` sends a normalized `OpenCodePromptSubmission` through the string overload whenever attachments and parts are empty. That loses explicit Model, Agent, Variant and Delivery from the submitted object. `R/OpenCodeRuntimeSession.cs:588-601` supports those fields when it receives the structured object.

This is a concrete adapter defect independent of the decision about picker timing. It would also undermine any later use of explicit submission-bound choices. The smallest distinguishing observation is a text-only structured submission with an explicit target and `Delivery=Queue`, recording which values arrive at Runtime. That check was not run.

### F05 — “Always” has deliberately different scope from the TUI

**Native/TUI:** the TUI passes `decision: "always"` to the native permission reply and labels its confirmation as applying “for this project”: `T/routes/session/permission.tsx:136-139,233-245`; `T/util/permission.ts:154-159`. Native `Permission.reply` saves the tool's proposed patterns under `location.project.id`: `U/packages/core/src/permission.ts:332-355`. `U/packages/core/src/permission/saved.ts:59-83` owns durable saved approvals.

**OpenCodeAvalonia:** direct Always copies existing session rules, appends allow rules with `experimental.inherit=false`, PATCHes the owning session and replies `once`: `R/OpenCodeRuntimeSession.NativeActions.cs:275-295`. Parent-routed Always does the same on the child, not the parent: `U/packages/server/src/handlers/session.ts:110-117`. Child creation and fork projection filter these rules: `U/packages/core/src/session.ts:298-324`; `U/packages/core/src/session/projector.ts:156-171`.

This noninheritance marker/filter is custom relative to stock; the native saved-approval implementation itself is unchanged from the compared stock source. Current documentation explicitly requires the custom behavior: `docs/reference/control-contract.md:120-126`; `docs/architecture/current-state.md:35`.

| Operation | Current OCA grant behavior |
| --- | --- |
| Later matching request in the same session | Reused. |
| Reattach the same stored session | Retained. |
| Resume the same child | Retained. |
| Different sibling child | Not shared. |
| New child or fork | Explicitly excluded from inheritance. |
| Fresh conversation after `/new` | Not copied. |
| Parent answers a routed child request | Grant belongs only to that child. |

**Interpretation:** this materially explains repeated sibling approvals. It is not evidence of an accidental duplicate sidecar or parent-directory routing error.

**Unselected alternatives retained for discussion:** retain and accurately name session/child scope; use native project-scoped Always; or invent a session-family scope. The third is a separate policy, not TUI parity. Removing only `inherit=false` would not reproduce native saved-grant precedence or share grants with existing siblings.

**Existing tests:** `RT/NativeDirectInteractionTests.cs:15-38` asserts PATCH-plus-once; `RT/NativeArtifactTests.cs:58-63,193-227` expects sibling asks/no child or fork inheritance; `U/packages/core/test/session-create.test.ts:507-526` locks noninheritance. These were inspected, not run.

### F06 — Directory-move approval symptoms have several distinct explanations

**Native same-session move:** move projection changes placement without clearing session permissions: `U/packages/core/src/session/projector.ts:578-593,699-705`. Runtime consumes permission updates and adopts canonical moves: `R/OpenCodeNativeSessionState.cs:258`; `R/OpenCodeRuntimeSession.cs:337-346`. Therefore, “moving the same session clears Always” is not established. A matching custom session rule can even survive a move into a different native project; native project-saved approvals instead follow the destination project.

**SampleHost retarget:** its Change workspace operation is not the native move operation. It blocks recorded/submitted conversations, requires `/new` or reset, and clears restored-session binding: `H/MainWindow.cs:7347-7358,7403-7408,7448-7463`. A fresh session does not possess the previous session's custom grants.

**Different effective request:** external-directory checks consider both current Location and its non-root project worktree; resources/save patterns are canonicalized and may broaden to a repository boundary: `U/packages/core/src/file-access.ts:95-140`. Configuration discovery walks ancestors and applies agent rules: `U/packages/core/src/config/discovery.ts:59-80,119-142`; `U/packages/core/src/config/plugin/agent.ts:82-122`. Native project identity is not a SampleHost tab ID; worktrees/clones can share a native project identity: `U/packages/core/src/project.ts:299-304,345-362`.

Stock V2 defaults allow external directories; the base policy is broad allow with special `.env` read asks: `U/packages/schema/src/agent.ts:46-50`. Directory prompts require effective asking policy/plugin behavior. Their mere presence does not establish an adapter bug or justify disabling approvals.

**Unknown:** which combination occurred in the user's actual workflow. No real profile was inspected. A later diagnostic could compare sanitized session/project identity, Location, action, resources, proposed save patterns and grant ownership across each kind of move, keeping a matching absolute target distinct from a newly external target.

### F07 — Session-rule emulation changes pending-request settlement and deny precedence

**Pending requests:** native Always reevaluates other pending requests in that Location after saving the grant (`U/packages/core/src/permission.ts:339-355`). OCA's session PATCH only publishes a rules update (`U/packages/core/src/session/session.ts:99-105`), then its `once` reply resolves the selected request. Two matching requests already pending in the same session can therefore still require separate approvals. This is additional to deliberate sibling isolation.

**Precedence:** native evaluation first checks configured denies and only then appends saved approvals. OCA grants are instead appended to session policy, which follows agent policy before that deny check: `U/packages/core/src/permission.ts:86-95,161-180`. A broad allow approved under an asking agent can win over a later agent-level deny after switching agents. Native saved approvals would not override that configured deny. Hard-deny policy/plugin hooks remain separate. Session permissions also affect tool discovery: `U/packages/core/src/session/context.ts:132-142`.

**Classification:** source-backed semantic divergence with material policy consequences; not a completed security audit or a decision to widen permission scope. If session scope is retained, a server-owned grant operation preserving deny precedence and explicit matching-pending settlement was identified as a possible alternative. Native project Always is the simpler reuse candidate only if that scope is chosen. Client-side automatic approvals are not equivalent native semantics.

**Candidate observations, not run:** parallel same-session asks; ask → Always → switch to denying agent; reload adding a deny; failure between session PATCH and reply. Native persistence/deny precedents are in `U/packages/core/test/permission.test.ts:287-304,368-396,432-465`.

### F08 — Isolated configuration home is also used for filesystem-home expansion

- Custom `Global.Path.home` returns the private profile's config directory when isolation is enabled: `U/packages/util/src/global.ts:14-21`.
- Path-action permission resources beginning with `~` or `$HOME` expand against that home: `U/packages/core/src/config/plugin/agent.ts:83-85,140-159`.
- Tool `~` file paths use it too: `U/packages/core/src/file-access.ts:67-77`.
- Shell/tool child environments deliberately retain the actual operating-system HOME: `U/packages/util/src/sidecar-environment.ts:57-68`; `U/packages/core/test/private-environment.test.ts:23-38`.

Thus a rule such as `~/projects/*` can resolve under private-profile `config/projects/` while a shell operates under the actual home. This is a concrete source-level mismatch, separate from grant inheritance. It can cause an otherwise intended allow rule not to match, but the audit did not establish that the user's real rules use this syntax.

SampleHost also selects an isolated configuration/database profile rather than the stock TUI's usual profile (`H/MainWindow.cs:9159-9166`; `U/packages/util/src/sidecar-environment.ts:41-54`), and Runtime scrubs inherited OpenCode config overrides (`R/OpenCodeSidecarConnectionSecurity.cs:63-95`). Different effective profiles can explain differences without any permission evaluator defect.

**Discussion boundary:** preserving private configuration/credentials and using the correct filesystem home are separate concerns. The research did not recommend removing isolation. A future isolated fixture with deliberately distinct home/profile roots could compare permission matching, `read("~/...")` and shell `$HOME`; no real settings need be copied to establish that mechanism.

### F09 — Approval presentation omits proposed grant details and rejection feedback

- `R/OpenCodeNativeSessionState.cs:542-546` preserves current request resources but not the native `save` patterns or `message` explanation.
- `C/OpenCodeContracts.cs:744-755` has no proposed-save-pattern/scope field. The control displays current patterns and always offers Always: `V/OpenCodeControl.axaml:882-893`.
- This matters because an external subdirectory request may propose saving its containing repository's pattern: `U/packages/core/src/file-access.ts:119-120`. TUI presents proposed saved patterns and omits Always when none are offered.
- OCA falls back from missing `save` to `resources`; an explicitly empty `save` adds no lasting rule but still records Always: `R/OpenCodeRuntimeSession.NativeActions.cs:285-287`.
- Core/Runtime can transport rejection feedback, but the control builds a decision without a message: `V/OpenCodeControl.Composer.cs:328`. The TUI rejection flow can send feedback: `T/routes/session/permission.tsx:145-150,248-250`.
- Native rejection with feedback produces a corrected tool failure/model continuation path, whereas plain rejection has different interruption behavior: `U/packages/core/src/permission.ts:265-270,309-327`.

These are not merely label differences. Proposed pattern visibility, whether Always is available, chosen scope and correction-versus-interruption semantics remain discussion subjects. No new approval UI design or automatic response policy is selected here.

### F10 — Native Forms are narrowed into legacy question-shaped contracts

**External fields are a concrete completion gap:** normalization loses the external URL (`R/OpenCodeRuntimeSession.NativeActions.cs:307-314`), and answer construction skips external fields (`:330-335`). Native validation requires `{ fieldKey: true }` for an external field (`U/packages/core/src/form.ts:240-244`). A session-owned external Form therefore cannot successfully complete through that conversion. TUI opens/copies the URL and requires explicit acknowledgment: `T/routes/session/form.tsx:482-533`.

**Other fidelity losses:** the Core question contract lacks native field keys/types, defaults, conditions and validation constraints: `C/OpenCodeContracts.cs:779-801`.

- Conditional fields can remain visible even when their answers are later omitted.
- Defaults can be submitted without corresponding visible initialization.
- Option values are reduced to labels; duplicate labels can map back to the first native value.
- Required/type/format/range constraints may appear only during conversion or server rejection.

Evidence: `R/OpenCodeRuntimeSession.NativeActions.cs:307-358`; `V/OpenCodePendingInteractionViewItems.cs:336-366`. TUI preserves typed values/defaults/conditions and validates them: `T/util/form.ts:19-109`; `T/routes/session/form.tsx:97-109`.

**Existing proof limit:** `RT/NativeDirectInteractionTests.cs:59-75` covers ordinary scalar/multiselect conversion, not external acknowledgment or the complete typed Form surface. Discussion may consider preserving typed native Forms rather than further emulating them as questions, but no replacement public contract or implementation design is chosen.

### F11 — Location-global MCP Forms are not surfaced

MCP can create Forms owned by the temporary `"global"` sentinel, including URL forms: `U/packages/core/src/mcp/index.ts:274-307`. The TUI includes Location-global Forms alongside session interactions: `T/routes/session/index.tsx:214-219`.

OCA loads active-session Forms, its exact-session event subscription excludes `"global"`, and the catalog handler does not handle Forms: `R/OpenCodeRuntimeSession.cs:263-278,355-362`; `R/OpenCodeGlobalEventHub.cs:155-162,280`. An MCP tool awaiting elicitation can therefore wait without an actionable prompt in OCA.

This is a separate routing/ownership concern from F10's field conversion. The question is which existing host/control surface should own Location-global elicitation; it is not evidence that provider/account settings must be embedded in the control. The audit retained typed handling or an explicit unsupported/fail-closed outcome as possibilities, not a selected fallback design.

### F12 — Session browsing is not connected to existing catalog support

The TUI searches native sessions and opens an exact selected ID: `T/component/dialog-session-list.tsx:63,249`. Runtime already offers paginated/searchable catalog reads: `R/OpenCodeRuntimeSession.NativeActions.cs:204-258`, but the audit found no Controls/SampleHost catalog caller. Exact-session restore and lazy fresh conversations already exist: `R/OpenCodeRuntimeSession.cs:180-183,563-585`.

This is an absent frontend connection, not justification for a second session store. A later selected-session browse/reopen observation could reuse the existing native catalog and host navigation. `RT/NativeCatalogActionTests.cs:56` and host exact-binding tests are existing evidence entry points; they do not establish an implemented session browser.

### F13 — Pane close/rename, native lifecycle, archive and reopening are different operations

TUI's session list renames/deletes native sessions, and tab state maintains closed-tab reopening: `T/component/dialog-session-list.tsx:260-290`; `T/context/session-tabs.tsx:444-469`. SampleHost close is explicitly not archive/delete, and rename changes pane chrome rather than the native session: `H/MainWindow.cs:6510,7183`.

Native archive/unarchive endpoints exist at `U/packages/protocol/src/groups/session.ts:314-323`, but the bounded audit did **not** find an equivalent full-TUI archive action. Therefore archive, native deletion, close-tab, reopen-tab and recovering an exact persisted pane must not be collapsed into one “archive parity” claim.

No deletion/retention policy or native rename/archive feature is approved here. Questions for later discussion include which entity the user means to rename/close and whether reopening should recover a recently closed pane identity or browse all native sessions. Current exact persisted-pane restart recovery should not be described as absent.

### F14 — Fork/undo/redo exist, but composer restoration differs

Current user-message actions invoke native fork/revert, and SampleHost opens fork navigation in an interactive sibling: `V/OpenCodeControl.Transcript.cs:1222-1256`; `R/OpenCodeRuntimeSession.NativeActions.cs:176-195`; `H/MainWindow.cs:938-975`.

The TUI additionally restores the excluded prompt, including structured content, after selected-message fork/undo: `T/routes/session/dialog-fork.tsx:24-46`; `T/routes/session/index.tsx:1120-1127`. C# returns the session reference without that draft restoration. `docs/reference/control-contract.md:114` explicitly documents that the selected prompt is not restored.

The gap is the draft handoff, not a missing fork/revert engine. Candidate later observations include selected-message undo/fork with attachments, exact new session identity and unchanged source history; existing host proof begins at `HT/ZellijSampleHostTests.cs:6692`. Compacted-history mutation eligibility remains a separate current constraint, not silently expanded here.

### F15 — Pending-input management is unwired, and Stop clears the inbox

TUI supports queue/steer selection, promotion, deletion and restoring a pending prompt to the composer for editing: `T/component/prompt/index.tsx:447-455`; `T/routes/session/index.tsx:749-829,1640`.

Runtime already supports explicit delivery and ID-specific update/cancel: `R/OpenCodeRuntimeSession.cs:599,620-626`; `C/OpenCodeContracts.cs:1324-1328`. The audit found no Controls/SampleHost callers of those pending-input mutation methods. Composer submissions default to steer. Controls reduces pending states to `IsQueued`/a Queued badge, losing Starting/Steering/Stranded distinctions: `V/OpenCodeMessageRenderState.cs:462`; `V/OpenCodeControl.axaml:356-369`. Blank submission returns rather than performing the TUI's commit-and-promote path: `V/OpenCodeControl.Composer.cs:149-154`.

**Stop is a substantive divergence:** TUI interrupt sends `resume:true` (`T/component/prompt/index.tsx:523-527`); OCA sends `resume=false`, reads the inbox and deletes every still-pending item (`R/OpenCodeRuntimeSession.cs:605-617`). This is explicit behavior, not a claim that the native engine loses queued input.

Research suggested connecting the existing inbox capability rather than introducing a client-owned queue. Whether Stop should preserve, resume or discard pending input is a user-facing policy question. A held-execution scenario with multiple queued inputs, individual edits/promotions/cancellation and Stop would distinguish these outcomes; it has not been run for this comparison.

### F16 — Server commands are reused; TUI feature commands need separate consumers

C# discovers `/api/command` and invokes native command/shell operations: `R/OpenCodeRuntimeSession.NativeActions.cs:21,40,124-138`; `V/OpenCodeControl.Composer.cs:177-197`. It is incorrect to classify all upstream slash commands as absent.

In particular, server `/goal` execution can flow through the existing catalog; the native implementation is in `U/packages/core/src/plugin/goal.ts:343-365`. What lacks parity is goal RPC status/pause presentation, and TUI `/btw`'s separate one-shot generation interaction: `T/feature-plugins/prompt/goal.tsx:12-46`; `T/feature-plugins/prompt/btw.tsx:53-70`.

This distinction matters on upgrades: importing server functionality does not automatically register TUI plugin command handlers in Avalonia. Native command/RPC/generation capabilities are reuse points; duplicating the goal loop was not identified as necessary. Later proof could distinguish catalog-driven execution, status after reattach and a `/btw` interaction that leaves session history unchanged.

### F17 — Attachments work, but structured drafts/history and explicit skill mentions differ

C# supports attachments and file/agent mentions: `V/OpenCodeControl.Composer.cs:202-234,242`; `R/OpenCodeRuntimeSession.NativeActions.cs:101-115`. However, composer history and SampleHost draft recovery retain text only: `V/OpenCodeControl.Composer.cs:996-1031`; `H/MainWindow.cs:9951-9998`. TUI history/stash retains structured files, agents and skills, including persisted history: `T/prompt/history.tsx:23-25,93-104`; `T/prompt/stash.tsx:36-45`.

Native user messages carry `skills`: `U/packages/schema/src/session-message.ts:76-84`; TUI autocomplete can select them: `T/component/prompt/autocomplete.tsx:444-453`. Core prompt parts cover text/file/agent, not skill mentions (`C/OpenCodeContracts.cs:1283-1298`), and received skills are not projected equivalently.

`VT/OpenCodeControlTests.Composer.cs:2694` explicitly tests current text-only behavior. Richer draft persistence is a host-storage decision, distinct from canonical session message storage. Attachment/skill recall and restart are candidate observations, not a new retention promise or selected migration.

### F18 — Native move continuity exists, but the operator cannot initiate an equivalent move

TUI moves the existing session: `T/component/prompt/index.tsx:303`; `T/component/dialog-workspaces.tsx:318`. SampleHost's workspace picker instead blocks a pane with prompt history and requires a fresh/reset conversation: `H/MainWindow.cs:7354-7358`.

Runtime already follows native canonical placement and refreshes location-scoped catalogs: `R/OpenCodeRuntimeSession.cs:346,470`. Thus operator-initiated move is missing, not the native movement engine or all move handling. Native move and changing the default workspace of a new pane remain different operations, including their permission implications in F06.

A later move → submit → return → cold reopen observation could extend `RT/NativeSessionMoveArtifactTests.cs:10`. No move control, workspace lifetime change or shell layout design is selected in this record.

### F19 — Background observation is present; per-job controls are narrower

Runtime exposes independent background activity and lossless demand-read shell output: `R/OpenCodeRuntimeSession.NativeBackground.cs:79-145`. SampleHost routes child navigation: `H/MainWindow.cs:8778-8798`. Recent restart integration reuses native recovery; it must not be reclassified as a wholly missing background/restart subsystem.

TUI additionally allows backgrounding blocking foreground tools, interrupting an individual child and terminating a selected shell: `T/routes/session/index.tsx:1377-1383`; `T/routes/session/composer/subagents-tab.tsx:186-192`; `T/routes/session/composer/shell-tab.tsx:98-107`. `C/OpenCodeBackgroundContracts.cs:38-46` exposes observation/output reads, not corresponding per-job mutations.

Native operations are the identified reuse points; no additional scheduler is implied. Candidate later proof would distinguish one child's interruption from sibling/parent cancellation and verify exact selected-shell termination. No destructive operation or new job-control UI is authorized here.

### F20 — Body-free snapshot persistence is not transcript export; sharing is not a native gap

TUI exports canonical transcript JSON/Markdown: `T/routes/session/index.tsx:1315-1369`. `R/OpenCodeRuntimeSession.NativePersistence.cs:16-25` deliberately exports a body-free exact-session reference. Those operations solve different problems.

Any future transcript export must respect actual retained native content and the user's compaction policy; discarded history cannot be reconstructed merely for export. A multi-compaction export versus reference-snapshot comparison is a candidate observation, not a selected persistence redesign.

Native sharing has no selected route and rejects before HTTP: `R/OpenCodeRuntimeSession.NativeActions.cs:162-163`. General Share/Unshare API/UI machinery still exists (`V/OpenCodeControl.axaml.cs:1269-1287`) because host-supplied sessions may explicitly support it; `docs/reference/control-contract.md:116` confirms that boundary. Consequently the initial consultation's possible deletion of unreachable native sharing surfaces is **not adopted** as a blanket deletion recommendation. Current non-native consumers must be checked before calling those general surfaces obsolete. Sharing is not reported as an Avalonia-only TUI omission.

### F21 — Context/todos exist; cost, limits and statistics lack equivalent consumers

C# normalizes native assistant token totals and presents context usage/staged estimates: `R/OpenCodeNativeSessionState.cs:626-642`; `V/OpenCodeControlViewModel.cs:2473-2503`. It also consumes native todos: `R/OpenCodeNativeSessionState.cs:501,648`.

TUI additionally presents session cost, remaining budget and usage statistics: `T/feature-plugins/sidebar/context.tsx:14,36`; `T/feature-plugins/sidebar/limit.tsx:12-20`; `T/feature-plugins/system/stats.tsx:197-200`. This is not a finding that all context reporting is absent. Native usage facts are available for reuse; no frontend budget-enforcement engine or accounting guarantee is proposed. Known usage/cost fixtures followed by exact-artifact reconciliation could distinguish display fidelity later.

### F22 — Diff review and editor context are host-surface differences

TUI review consumes native session/VCS diff APIs: `T/feature-plugins/system/diff-viewer.tsx:146-167`; editor selection enters the composer at `T/component/prompt/index.tsx:228-245`. C# projects patch progress/file counts rather than a comparable review browser: `R/OpenCodeNativeSessionState.cs:694-725`.

Reusable staged/visible context APIs already exist at `V/OpenCodeControl.axaml.cs:1074-1117`, but SampleHost has no corresponding editor-selection consumer. Native diff data and external-open/context callbacks are existing seams. Whether the SampleHost should demonstrate such integration is a later scope question; recording the difference does not authorize embedding an editor/browser/file viewer or change reusable-control ownership. A host-target open and exactly-once selected-context admission are possible focused observations.

### F23 — Catalog refresh exists; setup and management interactions are separate

Runtime refreshes provider/model/agent/command catalogs from native events: `R/OpenCodeRuntimeSession.cs:355-361`. The TUI separately provides explicit reload, provider connection/settings and MCP management: `T/app.tsx:967-970,1019-1047,1104-1113`; `T/component/dialog-mcp.tsx:113-124`.

Catalog enumeration alone does not supply those management workflows. Their native operations are reuse candidates; implementing a second C# configuration-merging or provider-auth engine was not identified as necessary. Host-owned credentials/configuration remain separate from control presentation. `RT/NativeLocationLifecycleArtifactTests.cs:11` already covers underlying native location reload continuity; it is not proof of a management UI. Later comparison could observe config-change catalog refresh and explicit reload without losing the attached session.

### F24 — Notifications and client tools are optional host integration differences

TUI supplies blurred-window notifications/sounds and terminal-facing client MCP tools: `T/feature-plugins/system/notifications.ts:13-17,71-95`; `T/context/client-mcp.tsx:11-19,76-103`. SampleHost provides unread-input badges/state subscriptions, not equivalent OS notifications or client-tool mediation: `H/MainWindow.cs:3883-3885,8815-8828`.

`C/OpenCodeContracts.cs:1394-1406` gives `IOpenCodeHostBridge` approval/question/external-open responsibilities, not arbitrary host tool execution. These are possible host-owned expansion surfaces rather than missing native tool execution. No generic host-tool framework, notification preference system or automatic focus behavior is approved. Exact owning-session tool routing and background attention without focus theft would be useful later observations if selected.

### F25 — Native tool-result files disappear during normalization

Native image/PDF reads can return text **and file content**: `U/packages/core/src/tool/plugin/read.ts:202-212`. C# tool normalization retains only text from content: `R/OpenCodeNativeSessionState.cs:668`. TUI preserves file names/URIs and can show image previews: `T/routes/session/index.tsx:2567-2571,2630-2639`.

This differs from user prompt attachments in F17. Preserving a native file result and offering an external target is also distinct from choosing inline image/PDF rendering. The research identified normalized file/external-target presentation as a reuse possibility, not an approved preview design. A later image/PDF result observation should first establish content preservation before deciding richer rendering.

### F26 — Transport/process lifecycle is intentionally narrower than TUI recovery

TUI's client uses shared `createClientConnection` and `createData`: `T/context/client.tsx:32-47`; `T/context/data.tsx:15-21`. Its connection layer owns reconnect attempts and invalidation/resynchronization behavior: `U/packages/client/src/solid/connection.ts:147-183`; `U/packages/client/src/solid/data.ts:1-4`.

OCA's manager-owned hub treats a broken stream as terminal for its consumers: `R/OpenCodeGlobalEventHub.cs:8-10,169-179`. Runtime offers authoritative-baseline reconnect only for classified transient `ExternalEndpoint` failures, not owned built-in/managed terminal failure: `R/OpenCodeRuntimeSession.cs:373-439`. Native API attachment also deliberately borrows or temporarily owns an exact private-profile process, not the ordinary detached shared service: `docs/reference/native-api-access.md:47,75-90`.

Startup recovery of native work, location idle-eviction continuity, event-stream reconnect and ownership of a long-lived background server are different mechanisms. Recent restart work does not establish parity for all of them. This is an architectural difference recorded from primary inspection, not a diagnosis of the user's reported blurbs/approvals, nor a recommendation to add retries/restarts. Any later discussion would first distinguish a healthy location reload, a lost stream and loss of the actual process owner; no live failure comparison was run.

## Important No-Finding And Preservation Boundaries

- **Parent-routed child identity is not the demonstrated cause of repeated approvals.** Current routes resolve interactions in the child's actual Location and check exact invocation/prompt/tool ownership even across moves: `U/packages/server/src/handlers/session.ts:89-130`; `U/packages/core/src/session/history.ts:505-510,574-581`; `R/OpenCodeRuntimeSession.NativeChildren.cs:235-267`. Stricter exact-invocation routing differs from family-wide collection but is not automatically a defect.
- **New/exact restore, native fork/undo/redo, command execution, catalog refresh, context/todo presentation and background observation are already present.** Missing follow-on interactions must not be rewritten as missing entire subsystems.
- **Compaction remains an explicit user-retained difference.** Native continuation pause and independent summary-only model context, compacted-child checkpoint outcomes, canonical current/selected read models, one presentation owner/expanded region, body-free snapshots, Working grouping and retry history are described in `docs/architecture/current-state.md:34-47`, `docs/reference/native-compaction.md` and `docs/reference/transcript-projection.md`. Summary-only context does not erase stored transcript history. The audit supplies no reason to discard these behaviors for opaque stock compaction.
- **Profile isolation, exact-sidecar identity and host/control separation are not themselves proven mistakes.** F08 identifies a reached filesystem-home coupling; it does not authorize merging credentials/databases or attaching to arbitrary services.
- **The original audit did not adopt a removal list.** General sharing surfaces illustrate why source presence on a non-native supported path must be checked before calling code dead. Operative section 5 now owns phase-one subtraction; the wider research does not authorize additional migrations, compatibility adapters or rebuilding V1 owners.

Additional existing test-source pointers retained by the consultations: `RT/NativeChildArtifactTests.cs:20,200-206,214` covers routed ownership/noninheritance and moved-parent Form scenarios; `RT/NativeBackgroundResultTests.cs:19-44` supplies a typed compact-result presentation precedent. These support the distinction between established mechanisms and missing fidelity. Neither suite was executed by this audit, and neither substitutes for the external/global Form or native-TUI behavior comparisons identified above.

## Reuse And Duplication Research

### What V2 Already Shares

The native sidecar owns sessions, prompt admission/inbox delivery, execution, tools, permissions, Forms, compaction, retries and canonical history. OCA consumes HTTP/SSE through a normalized C# runtime; the sample does not own an alternate native engine.

The V2 clean-break record explicitly sought native replacement of obsolete custom behavior where adequate: `docs/decisions/2026-11-01-native-v2-clean-break.md:8-16`. Its validation history records an intermediate removal of roughly 34,000 lines and addition of roughly 1,500 in the reached integration slice (`docs/architecture/2026-11-01-sidecar-validation-history.md:283-295`). That is historical subtraction evidence, not a current code-size measurement or parity proof.

Existing reusable seams include native commands/catalogs, inbox delivery and cancellation, session catalog/attach/fork/revert/move, tool/background facts, typed native messages/Forms, usage data and exact-profile native API attachment. A missing C# consumer is not evidence that these operations need a new sidecar subsystem.

### What Is Still Interpreted Separately

- `R/NativeJson.cs`, `R/OpenCodeNativeSessionState.cs` and Runtime partials manually parse JSON and translate native event/message kinds into Core models.
- `C/OpenCodeContracts.cs:950-1019` represents generic message metadata/text and older continuity concepts, without the complete native notice/Form distinctions found by this audit.
- TUI instead consumes generated TypeScript contracts and a shared Solid client data layer; `U/packages/client/src/solid/data.ts:1-4,124-145` owns client projection/cache concerns, while TUI components own presentation and interaction choices.
- Keeping a rendering adapter in Avalonia is normal. Reimplementing native permission meaning or discarding semantics before rendering creates avoidable divergence. Not every C# class or normalized contract is therefore unwanted duplication.

### Direct TypeScript Reuse Versus Wire-Contract Reuse

`@opencode/client` generates its Promise/Effect surfaces from protocol/schema contracts: `U/packages/client/script/generate.ts:63-74,125-156`; `U/packages/client/package.json:18-40`. The HTTP API has a checked-in OpenAPI document: `U/packages/protocol/openapi.json`; native public events derive from `U/packages/schema/src/event-manifest.ts:41-85` and `U/packages/protocol/src/groups/event.ts:23-36,61-83`.

The inspected OpenAPI document is 3.1.0. The primary's read-only parse counted 144 paths and 373 component schemas; `Session.Message.Info` has 11 union members. The examined message unions use `anyOf` without an explicit OpenAPI discriminator. These are baseline observations, not generated-client compatibility proof.

No generated .NET wire client/type surface was found in the inspected product projects; Runtime uses manual JSON mapping. Schema/OpenAPI-derived C# wire types, or deterministic schema agreement for a narrow manually retained boundary, are **unselected research options**. A future evaluation would need to establish union/optional-field/SSE fidelity on a representative subset before choosing a generator or claiming reduced maintenance. Generating every upstream endpoint is not automatically necessary.

The existing TypeScript/Solid data layer is not directly usable as C# Avalonia code. `@opencode/session-ui` is a private Solid/web package, not a framework-neutral .NET UI library (`U/packages/session-ui/package.json:3-5,69-86`). An embedded JS runtime, bridge process or WebView would be a material architectural choice; none was found necessary to explain the current defects and none is selected. Likewise, the JavaScript SDK hosts the native engine/router; it does not make TUI widgets and interaction policy appear in Avalonia.

Shared generic native read models can be useful where there is an actual missing server fact, as with the current transcript extension (`U/packages/schema/src/session-transcript.ts:10-40`). This does not imply that every TUI presentation rule should move to the server or that a new presentation protocol is approved.

## Upgrade-Parity Research And Evidence Gaps

### What Existing Upgrade Work Did Establish

`docs/architecture/2026-11-01-sidecar-validation-history.md:260-295` records comparison of the native engine/API, inbox, transcript/events, compaction, child ownership, permissions/Forms, retry/context, catalog and build/startup boundaries. Its A-H coverage map (`:306-350`) and current-state records contain real deterministic and exact-artifact proof within named scopes.

`docs/decisions/2026-04-27-upstream-runtime-artifact-intake-gate.md:12-25,27-45` prevents confusing source selection with the running sidecar artifact. That is useful protection against binary/source drift, not a complete TUI interaction checklist.

No claim is made that all previous analysis was absent, that passing tests were fabricated, or that model intelligence explains the gaps. The evidence instead shows that preserving existing OCA contracts and proving native transport/lifecycle can still preserve a TUI mismatch.

### Where Parity Can Escape Those Checks

- Generated upstream types and TUI consumers evolve together, while handwritten C# event/message mappings do not automatically acquire new fields or behaviors.
- `RT/NativeWire.cs:8-10` identifies manually maintained native wire fixtures. Such tests are useful but cannot by themselves reveal a semantic field omitted from both adapter and fixture.
- Existing assertions sometimes intentionally require the divergent behavior: immediate picker mutation, session-only Always and text-only draft history are examples above.
- A server command can become available through the existing catalog while its TUI-specific status/pause/UI integration remains absent.
- Live event projection and canonical HTTP hydration are separate paths in C#; agreement after reattach is not enough to establish correct live behavior.
- Headless/sample tests and exact-sidecar scripted-provider checks do not establish the user's actual TUI version, effective profile, desktop presentation or approval workload. `docs/architecture/current-state.md:71` explicitly leaves GUI/TUI and real-provider/account proof unclaimed.

### Possibilities Retained For Later Discussion, Not A New Workflow Policy

The prior advisory response suggested checking both changed native contracts and their reference-client consumers on each selected upgrade; keeping deliberate differences explicit; and using matched deterministic application scenarios against the same exact sidecar/profile conditions. Candidate scenarios already appear beside the findings: notices, target changes before send, siblings/pending permissions, moves, Forms, queue/Stop, restart and compaction. The existing opt-in native API/launcher boundary can provide a controlled same-source comparison route (`docs/reference/native-api-access.md:32-47,71-90`); this is not permission to attach to the user's live server, copy real credentials or launch either UI during this task.

Those suggestions are not adopted here as a new recurring process, mandatory checklist, CI system, scorecard, LLM evaluation, benchmark or review gate. If later selected, ordinary application fixtures can compare protocol/actions/state/rendering without asking a model to judge agent/prompt behavior. UI expectations would still need an intentional client design; code generation cannot grant automatic UI parity with every future feature.

Maintaining one canonical native behavior where it already fits, deleting superseded task-scoped emulation only after its callers are understood, and keeping intentional compaction/profile differences narrow were discussion directions—not an approved replacement architecture or terminal subtraction set.

## UI Affordance Precedent Retained From The Audit

This is a bounded research brief for **compact notices**, not a finished UI design for every finding.

- **Comparator:** TUI description-first system/synthetic notices and consecutive instruction-file grouping, at `T/routes/session/index.tsx:2102-2127` and `T/routes/session/group-view.tsx:234-262`. The group already has disclosure; its terminal glyph is evidence of the comparator, not an approved Avalonia icon.
- **Local precedent:** existing compact generated-context/background notice/disclosure surfaces at `V/OpenCodeControl.axaml:320-352`, with existing theme resources, keyboard handlers, automation labels and full-copy/detail behavior. Source inspection supports reuse as a candidate; no new chrome, icon, row-height or spacing design was selected.
- **Semantic caveat:** generated-context details currently describe “ordinary visible history” (`V/OpenCodeTranscriptDetailViewItems.cs:364-370`), which is not suitable wording for native system instructions merely because the same visual template might be reused.
- **Interaction/accessibility subjects:** compact versus expanded text, full body copy, pointer and keyboard disclosure, automation naming, focus preservation and historical/live identity need to agree. A blanket hidden-body rule would lose legitimate background results and other meaningful notices.
- **Sibling reach:** instructions, skills, restart synthetics and location notices share normalization concerns but are not necessarily identical interactions; approval scope and typed Forms require their own later interaction decisions.
- **Proof:** themes, narrow width, hover/focus/disabled states, keyboard/screen-reader behavior and manual visual review were **not run**. No formal accessibility or rendered-pixel parity claim is made.

## Source Documents Consulted

Current repository references, read as evidence rather than reasons to dismiss the user's request:

- [Current state](../docs/architecture/current-state.md)
- [Control contract](../docs/reference/control-contract.md)
- [Transcript projection](../docs/reference/transcript-projection.md)
- [Desktop parity seams](../docs/reference/desktop-parity-seams.md)
- [Native V2 clean break](../docs/decisions/2026-11-01-native-v2-clean-break.md)
- [Native API access](../docs/reference/native-api-access.md)
- [Alpha status and known limitations](../docs/reference/alpha-status-and-known-limitations.md)
- [Retained native validation history](../docs/architecture/2026-11-01-sidecar-validation-history.md)
- [Upstream artifact intake gate](../docs/decisions/2026-04-27-upstream-runtime-artifact-intake-gate.md)
- [Repository map](../docs/architecture/repo-map.md) and [plans routing](README.md); older filename-similar parity plans were not selected as authority for this request.

Official V2 documentation fetched during the original investigation on 2026-11-04:

- <https://opencode.ai/v2/docs/cli> — client/server and default shared-service versus standalone model.
- <https://opencode.ai/v2/docs/build/client> — generated TypeScript network client, event lifecycle and local service APIs.
- <https://opencode.ai/v2/docs/build/sdk> — JavaScript embedded native host/router, not reusable Avalonia UI.
- <https://opencode.ai/v2/docs/migrate-v1> — API/client migration, native configuration changes, external-directory defaults and retained/nonretained capabilities.
- <https://opencode.ai/v2/docs/permissions> — project-saved Always, configured-deny precedence, external-directory defaults and home-relative resource expansion.

Public pages can change independently of the selected fork. Exact behavioral claims in the inventory rely on the recorded local source identities, not an assumption that the latest website describes every custom extension.

## Historical Capture And Expansion Status

The original research-only capture at `2a3f4d5e3` passed source/Git inspection, full owner readback and document checks, including 216 source/link path and line-range checks. Its first untracked-file command wrapper exited 1 on the normal `git diff --no-index` difference result; staged whitespace/reference checks then passed. No product/runtime/UI checks or live profile inspection were performed. Those receipts do not validate the phase-one implementation.

F10-F13/F16/F18-F24/F26 and the deferred parts of F15/F17 remain optional expansion subjects under the scope table, not unfinished phase-one obligations. A future user request would need to promote them and settle their owning boundary. The current adopted decisions and ledgers are in sections 2, 10 and 11; section 14 owns final primary acceptance and the next action. Sections 12–13 preserve historical handoffs.
