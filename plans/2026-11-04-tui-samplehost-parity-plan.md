# TUI / SampleHost Parity — Remaining Work

Updated: 2026-11-05
Status: **Draft (unversioned selection list). No next feature group is selected.**

Phase one is accepted for the local Linux/headless/current-RID scope; its implementation and required local QA are not remaining work. This document now contains only selectable follow-ups, outstanding operator checks and documentation cleanup. Choosing a group may choose just one of its bullets; these are not mandatory bundles or a newly approved roadmap.

Current behavior and protected contracts remain in [current state](../docs/architecture/current-state.md#accepted-local-phase-one--tui-parity), the [control contract](../docs/reference/control-contract.md), [transcript projection](../docs/reference/transcript-projection.md) and the [phase-one decision](../docs/decisions/2026-11-05-tui-parity-phase-one.md). Completed design and QA receipts are retained in Git, not repeated here; see [record retrieval](#record-retrieval). The original detailed research for unfinished items is restored below each group, rather than replaced by the short choice summaries.

## Restored Evidence Baseline And Notation

The detailed F-sections below are restored from this file at `e3c5d861096366d9ebdc72928b2414bfd4ce4332`, without re-investigation. Entire unfinished findings are retained; mixed findings F15/F17/F25 retain only their unfinished portions. Their source line references describe the **original research trees**, not current line numbers: parent `3e6e0d7e79a9045ea8749f9ae60cbe56bb9adc95`, custom native `3b4ef7bf2473bf325b61b358322f6accf5604870`, and official full-TUI comparator `9bbb8ce18c80f099e0e448775f59d965ead40a21`. Recover original source with Git when lines have moved. Restoring this evidence does not rerun its candidate observations or turn unselected work into a commitment.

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

**Evidence language:** source-backed findings are not deployed-behavior proof. Existing test pointers and proposed observations are evidence entry points, not newly run tests or adopted acceptance gates. The comparison is with the matched **full TUI**, not an assumption that Mini/Desktop behave identically.

## Selectable Feature Groups

All G1–G8 items are **unselected expansion options**, not defects left in the accepted phase-one scope. F-numbers identify the original research at the retained Git revision. This cleanup reconciles that research with the accepted scope and targeted current-source checks; it is not a new full-product audit or runtime proof of the deferred features.

### G1 — Forms And MCP Interactions

- Complete native Form handling: external URL acknowledgment, field identity/types, visible defaults, conditions, validation and distinct values behind duplicate labels.
- Surface location-global MCP Forms/elicitation instead of leaving requests outside the active-session interaction path.

**Ownership / choice:** reusable Core/Runtime/Controls; decide which host/control owns location-global requests before connecting them. These are related but separable: complete session Forms can precede global routing. Reuse native Forms, not another approval engine.

**First proof when selected:** complete a native external field and a conditional/duplicate-label form; separately surface and settle a global MCP request without misrouting it to another session. Sources: F10–F11; `OpenCodeRuntimeSession.NativeActions.cs` (`NormalizeForm`/`FormAnswer`), `OpenCodeGlobalEventHub.cs` and `HandleCatalogEventAsync` still show these gaps.

#### F10 — Native Forms are narrowed into legacy question-shaped contracts

**External fields are a concrete completion gap:** normalization loses the external URL (`R/OpenCodeRuntimeSession.NativeActions.cs:307-314`), and answer construction skips external fields (`:330-335`). Native validation requires `{ fieldKey: true }` for an external field (`U/packages/core/src/form.ts:240-244`). A session-owned external Form therefore cannot successfully complete through that conversion. TUI opens/copies the URL and requires explicit acknowledgment: `T/routes/session/form.tsx:482-533`.

**Other fidelity losses:** the Core question contract lacks native field keys/types, defaults, conditions and validation constraints: `C/OpenCodeContracts.cs:779-801`.

- Conditional fields can remain visible even when their answers are later omitted.
- Defaults can be submitted without corresponding visible initialization.
- Option values are reduced to labels; duplicate labels can map back to the first native value.
- Required/type/format/range constraints may appear only during conversion or server rejection.

Evidence: `R/OpenCodeRuntimeSession.NativeActions.cs:307-358`; `V/OpenCodePendingInteractionViewItems.cs:336-366`. TUI preserves typed values/defaults/conditions and validates them: `T/util/form.ts:19-109`; `T/routes/session/form.tsx:97-109`.

**Existing proof limit:** `RT/NativeDirectInteractionTests.cs:59-75` covers ordinary scalar/multiselect conversion, not external acknowledgment or the complete typed Form surface. Discussion may consider preserving typed native Forms rather than further emulating them as questions, but no replacement public contract or implementation design is chosen.

#### F11 — Location-global MCP Forms are not surfaced

MCP can create Forms owned by the temporary `"global"` sentinel, including URL forms: `U/packages/core/src/mcp/index.ts:274-307`. The TUI includes Location-global Forms alongside session interactions: `T/routes/session/index.tsx:214-219`.

OCA loads active-session Forms, its exact-session event subscription excludes `"global"`, and the catalog handler does not handle Forms: `R/OpenCodeRuntimeSession.cs:263-278,355-362`; `R/OpenCodeGlobalEventHub.cs:155-162,280`. An MCP tool awaiting elicitation can therefore wait without an actionable prompt in OCA.

This is a separate routing/ownership concern from F10's field conversion. The question is which existing host/control surface should own Location-global elicitation; it is not evidence that provider/account settings must be embedded in the control. The audit retained typed handling or an explicit unsupported/fail-closed outcome as possibilities, not a selected fallback design.

### G2 — Session And Workspace Management

- Browse/search saved native sessions and open a selected conversation.
- Reopen a closed pane/session and rename the actual native conversation, distinct from pane-title changes.
- Move an existing conversation to another directory, rather than reset it to change the next conversation's workspace.
- Optionally add archive/unarchive; treat permanent deletion and retention as a separate explicit policy choice.

**Ownership / choice:** host-owned navigation over reusable native catalog/lifecycle contracts. Choose browse/reopen, rename, move or archive independently. Close, archive and delete must stay distinct; archive is a native possibility, not a verified full-TUI parity requirement.

**First proof when selected:** browse → exact attach → close/reopen preserves identity; for move, move → submit → return → reopen retains the same conversation and correct project policy. Sources: F12–F13/F18; Runtime already has catalog/attach/move-following mechanisms, but the sample has no session-catalog consumer.

#### F12 — Session browsing is not connected to existing catalog support

The TUI searches native sessions and opens an exact selected ID: `T/component/dialog-session-list.tsx:63,249`. Runtime already offers paginated/searchable catalog reads: `R/OpenCodeRuntimeSession.NativeActions.cs:204-258`, but the audit found no Controls/SampleHost catalog caller. Exact-session restore and lazy fresh conversations already exist: `R/OpenCodeRuntimeSession.cs:180-183,563-585`.

This is an absent frontend connection, not justification for a second session store. A later selected-session browse/reopen observation could reuse the existing native catalog and host navigation. `RT/NativeCatalogActionTests.cs:56` and host exact-binding tests are existing evidence entry points; they do not establish an implemented session browser.

#### F13 — Pane close/rename, native lifecycle, archive and reopening are different operations

TUI's session list renames/deletes native sessions, and tab state maintains closed-tab reopening: `T/component/dialog-session-list.tsx:260-290`; `T/context/session-tabs.tsx:444-469`. SampleHost close is explicitly not archive/delete, and rename changes pane chrome rather than the native session: `H/MainWindow.cs:6510,7183`.

Native archive/unarchive endpoints exist at `U/packages/protocol/src/groups/session.ts:314-323`, but the bounded audit did **not** find an equivalent full-TUI archive action. Therefore archive, native deletion, close-tab, reopen-tab and recovering an exact persisted pane must not be collapsed into one “archive parity” claim.

No deletion/retention policy or native rename/archive feature is approved here. Questions for later discussion include which entity the user means to rename/close and whether reopening should recover a recently closed pane identity or browse all native sessions. Current exact persisted-pane restart recovery should not be described as absent.

#### F18 — Native move continuity exists, but the operator cannot initiate an equivalent move

TUI moves the existing session: `T/component/prompt/index.tsx:303`; `T/component/dialog-workspaces.tsx:318`. SampleHost's workspace picker instead blocks a pane with prompt history and requires a fresh/reset conversation: `H/MainWindow.cs:7354-7358`.

Runtime already follows native canonical placement and refreshes location-scoped catalogs: `R/OpenCodeRuntimeSession.cs:346,470`. Thus operator-initiated move is missing, not the native movement engine or all move handling. Native move and changing the default workspace of a new pane remain different operations, including their permission implications in F06.

A later move → submit → return → cold reopen observation could extend `RT/NativeSessionMoveArtifactTests.cs:10`. No move control, workspace lifetime change or shell layout design is selected in this record.

F06's old session-grant divergence is not reopened: the current native project-grant contract governs a future move feature.

### G3 — Pending Input And Draft Stash

- Choose queue versus steer and inspect/manage individual pending prompts: edit/restore, cancel or promote.
- Decide separately whether blank Enter should promote queued input.
- Add an explicit Stash for temporarily parking/restoring rich drafts, distinct from submitted history and automatic unfinished-draft recovery.

**Ownership / choice:** control interaction over native inbox operations and the existing typed prompt value; host owns any stash persistence policy. No second queue/scheduler. Default steer and native Stop/compaction-pause behavior remain unchanged unless a later request explicitly changes them.

**First proof when selected:** hold execution, manipulate one exact pending ID, and prove siblings/drafts are preserved; stash/restore text, files and mentions without submitting. Sources: remaining F15/F17; pending-input APIs exist, while Controls/SampleHost do not expose their management UI.

#### F15 — Remaining pending-input management

TUI supports queue/steer selection, promotion, deletion and restoring a pending prompt to the composer for editing: `T/component/prompt/index.tsx:447-455`; `T/routes/session/index.tsx:749-829,1640`.

Runtime already supports explicit delivery and ID-specific update/cancel: `R/OpenCodeRuntimeSession.cs:599,620-626`; `C/OpenCodeContracts.cs:1324-1328`. The audit found no Controls/SampleHost callers of those pending-input mutation methods. Composer submissions default to steer. Blank submission returns rather than performing the TUI's commit-and-promote path: `V/OpenCodeControl.Composer.cs:149-154`.

Research suggested connecting the existing inbox capability rather than introducing a client-owned queue. The retained discriminating observation is held execution with multiple pending inputs and individual edits/promotions/cancellation. The old Stop-clears-inbox and status-label findings are removed because phase one completed them; their established behavior must be preserved by future pending-management work.

#### F17 — Remaining explicit Stash

The original TUI reference retains structured files, agents and skills in history/stash: `T/prompt/history.tsx:23-25,93-104`; `T/prompt/stash.tsx:36-45`. The unimplemented piece is explicit user-facing stash/restore, not rich history, skill mentions or unfinished-draft recovery.

The original persistence distinction still applies: editable draft storage is host-owned and distinct from canonical native session-message storage. No stash storage/retention promise or migration is selected. The old text-only history, missing-skill and attachment-recall findings are intentionally not restored as gaps.

### G4 — Background Work And Advanced Commands

- Background a blocking operation, interrupt one child, or stop one selected shell job without stopping unrelated work.
- Expose native goal status/pause controls and a separate `/btw`-style one-shot interaction.

**Ownership / choice:** native operations remain authoritative; add only the required normalized action/interaction consumers. Per-job controls, goal controls and `/btw` are independently selectable. Ordinary server commands already work; do not rebuild their execution loop.

**First proof when selected:** mutate only the selected job/invocation; goal status survives reattach; a side question does not alter the main session history. Sources: F16/F19; `OpenCodeBackgroundContracts.cs` currently exposes observation/output reads, not per-job mutation.

#### F16 — Server commands are reused; TUI feature commands need separate consumers

C# discovers `/api/command` and invokes native command/shell operations: `R/OpenCodeRuntimeSession.NativeActions.cs:21,40,124-138`; `V/OpenCodeControl.Composer.cs:177-197`. It is incorrect to classify all upstream slash commands as absent.

In particular, server `/goal` execution can flow through the existing catalog; the native implementation is in `U/packages/core/src/plugin/goal.ts:343-365`. What lacks parity is goal RPC status/pause presentation, and TUI `/btw`'s separate one-shot generation interaction: `T/feature-plugins/prompt/goal.tsx:12-46`; `T/feature-plugins/prompt/btw.tsx:53-70`.

This distinction matters on upgrades: importing server functionality does not automatically register TUI plugin command handlers in Avalonia. Native command/RPC/generation capabilities are reuse points; duplicating the goal loop was not identified as necessary. Later proof could distinguish catalog-driven execution, status after reattach and a `/btw` interaction that leaves session history unchanged.

#### F19 — Background observation is present; per-job controls are narrower

Runtime exposes independent background activity and lossless demand-read shell output: `R/OpenCodeRuntimeSession.NativeBackground.cs:79-145`. SampleHost routes child navigation: `H/MainWindow.cs:8778-8798`. Recent restart integration reuses native recovery; it must not be reclassified as a wholly missing background/restart subsystem.

TUI additionally allows backgrounding blocking foreground tools, interrupting an individual child and terminating a selected shell: `T/routes/session/index.tsx:1377-1383`; `T/routes/session/composer/subagents-tab.tsx:186-192`; `T/routes/session/composer/shell-tab.tsx:98-107`. `C/OpenCodeBackgroundContracts.cs:38-46` exposes observation/output reads, not corresponding per-job mutations.

Native operations are the identified reuse points; no additional scheduler is implied. Candidate later proof would distinguish one child's interruption from sibling/parent cancellation and verify exact selected-shell termination. No destructive operation or new job-control UI is authorized here.

### G5 — Export And Usage Insights

- Export the canonical transcript as Markdown/JSON, including retained compacted content; this is different from a body-free session snapshot.
- Show native session cost, budget/limit facts and usage statistics beyond the existing context-token display.

**Ownership / choice:** reusable native read/normalization seams with host-owned destinations/policy. Export and metrics can be selected separately. Displaying a budget does not authorize a frontend spending-enforcement engine; no native sharing service is implied.

**First proof when selected:** compare multi-compaction export with canonical retained messages; reconcile known usage/cost facts against the selected artifact. Sources: F20–F21.

#### F20 — Body-free snapshot persistence is not transcript export; sharing is not a native gap

TUI exports canonical transcript JSON/Markdown: `T/routes/session/index.tsx:1315-1369`. `R/OpenCodeRuntimeSession.NativePersistence.cs:16-25` deliberately exports a body-free exact-session reference. Those operations solve different problems.

Any future transcript export must respect actual retained native content and the user's compaction policy; discarded history cannot be reconstructed merely for export. A multi-compaction export versus reference-snapshot comparison is a candidate observation, not a selected persistence redesign.

Native sharing has no selected route and rejects before HTTP: `R/OpenCodeRuntimeSession.NativeActions.cs:162-163`. General Share/Unshare API/UI machinery still exists (`V/OpenCodeControl.axaml.cs:1269-1287`) because host-supplied sessions may explicitly support it; `docs/reference/control-contract.md:116` confirms that boundary. Consequently the initial consultation's possible deletion of unreachable native sharing surfaces is **not adopted** as a blanket deletion recommendation. Current non-native consumers must be checked before calling those general surfaces obsolete. Sharing is not reported as an Avalonia-only TUI omission.

The retained phase-one correction applies: `compaction.keep:false` changes model-visible context, not stored transcript retention; “discarded” above means genuinely unavailable content, not ordinary compacted history.

#### F21 — Context/todos exist; cost, limits and statistics lack equivalent consumers

C# normalizes native assistant token totals and presents context usage/staged estimates: `R/OpenCodeNativeSessionState.cs:626-642`; `V/OpenCodeControlViewModel.cs:2473-2503`. It also consumes native todos: `R/OpenCodeNativeSessionState.cs:501,648`.

TUI additionally presents session cost, remaining budget and usage statistics: `T/feature-plugins/sidebar/context.tsx:14,36`; `T/feature-plugins/sidebar/limit.tsx:12-20`; `T/feature-plugins/system/stats.tsx:197-200`. This is not a finding that all context reporting is absent. Native usage facts are available for reuse; no frontend budget-enforcement engine or accounting guarantee is proposed. Known usage/cost fixtures followed by exact-artifact reconciliation could distinguish display fidelity later.

### G6 — Host Integrations And Setup Handoffs

- Connect external diff/review targets and editor-selection context through host callbacks.
- Add optional OS notifications/sounds, distinct from existing unread badges.
- Consider host commands/client tools or tool mediation as their own explicitly scoped integration.
- Consider delegated reload/setup actions and approved non-secret provider/MCP status where useful; credential, account and configuration management stays host/OpenCode/provider-owned.

**Ownership / choice:** choose the particular downstream integration and its public boundary first. This group does not authorize an embedded editor/browser/viewer/terminal, a provider-settings app, or a generic host-tool framework. Setup/management differences are not missing reusable-control obligations.

**First proof when selected:** one exact-session host callback with correct ownership, no duplicate context admission, no focus theft or credential disclosure. Sources: F22–F24; current [host/product boundary](../docs/architecture/product-boundary.md) and [desktop seam classification](../docs/reference/desktop-parity-seams.md) remain controlling.

#### F22 — Diff review and editor context are host-surface differences

TUI review consumes native session/VCS diff APIs: `T/feature-plugins/system/diff-viewer.tsx:146-167`; editor selection enters the composer at `T/component/prompt/index.tsx:228-245`. C# projects patch progress/file counts rather than a comparable review browser: `R/OpenCodeNativeSessionState.cs:694-725`.

Reusable staged/visible context APIs already exist at `V/OpenCodeControl.axaml.cs:1074-1117`, but SampleHost has no corresponding editor-selection consumer. Native diff data and external-open/context callbacks are existing seams. Whether the SampleHost should demonstrate such integration is a later scope question; recording the difference does not authorize embedding an editor/browser/file viewer or change reusable-control ownership. A host-target open and exactly-once selected-context admission are possible focused observations.

#### F23 — Catalog refresh exists; setup and management interactions are separate

Runtime refreshes provider/model/agent/command catalogs from native events: `R/OpenCodeRuntimeSession.cs:355-361`. The TUI separately provides explicit reload, provider connection/settings and MCP management: `T/app.tsx:967-970,1019-1047,1104-1113`; `T/component/dialog-mcp.tsx:113-124`.

Catalog enumeration alone does not supply those management workflows. Their native operations are reuse candidates; implementing a second C# configuration-merging or provider-auth engine was not identified as necessary. Host-owned credentials/configuration remain separate from control presentation. `RT/NativeLocationLifecycleArtifactTests.cs:11` already covers underlying native location reload continuity; it is not proof of a management UI. Later comparison could observe config-change catalog refresh and explicit reload without losing the attached session.

#### F24 — Notifications and client tools are optional host integration differences

TUI supplies blurred-window notifications/sounds and terminal-facing client MCP tools: `T/feature-plugins/system/notifications.ts:13-17,71-95`; `T/context/client-mcp.tsx:11-19,76-103`. SampleHost provides unread-input badges/state subscriptions, not equivalent OS notifications or client-tool mediation: `H/MainWindow.cs:3883-3885,8815-8828`.

`C/OpenCodeContracts.cs:1394-1406` gives `IOpenCodeHostBridge` approval/question/external-open responsibilities, not arbitrary host tool execution. These are possible host-owned expansion surfaces rather than missing native tool execution. No generic host-tool framework, notification preference system or automatic focus behavior is approved. Exact owning-session tool routing and background attention without focus theft would be useful later observations if selected.

### G7 — Connection Recovery (Investigate Before Committing To A Redesign)

- Evaluate recovery from built-in/managed event-stream or process loss, beyond the existing advanced external-endpoint reconnect path.

**Ownership / choice:** Runtime/native ownership decision, not a small missing control. Distinguish healthy location reload, stream loss, process death and restart recovery; existing fail-closed built-in behavior is deliberate, not an unproved bug to hide with retries.

**First proof when selected:** reproduce the exact supported failure and define session identity, admission fencing and recovery authority before changing behavior. Source: F26. Shared-service attachment, alternate sidecars and new lifecycle architecture are not preapproved.

#### F26 — Transport/process lifecycle is intentionally narrower than TUI recovery

TUI's client uses shared `createClientConnection` and `createData`: `T/context/client.tsx:32-47`; `T/context/data.tsx:15-21`. Its connection layer owns reconnect attempts and invalidation/resynchronization behavior: `U/packages/client/src/solid/connection.ts:147-183`; `U/packages/client/src/solid/data.ts:1-4`.

OCA's manager-owned hub treats a broken stream as terminal for its consumers: `R/OpenCodeGlobalEventHub.cs:8-10,169-179`. Runtime offers authoritative-baseline reconnect only for classified transient `ExternalEndpoint` failures, not owned built-in/managed terminal failure: `R/OpenCodeRuntimeSession.cs:373-439`. Native API attachment also deliberately borrows or temporarily owns an exact private-profile process, not the ordinary detached shared service: `docs/reference/native-api-access.md:47,75-90`.

Startup recovery of native work, location idle-eviction continuity, event-stream reconnect and ownership of a long-lived background server are different mechanisms. Recent restart work does not establish parity for all of them. This is an architectural difference recorded from primary inspection, not a diagnosis of the user's reported blurbs/approvals, nor a recommendation to add retries/restarts. Any later discussion would first distinguish a healthy location reload, a lost stream and loss of the actual process owner; no live failure comparison was run.

### G8 — Optional Presentation Follow-Ups

- Evaluate attachment/image previews beyond the existing external **Open copy** behavior; any embedded-viewer boundary change needs an explicit decision.
- Address the retained light-host palette/placeholder contrast limitation if desired.

**Ownership / choice:** these were excluded from phase one. No preview engine or new chrome is selected here. Establish a scoped UI precedent brief and preserve host theming, accessibility and current/selected-history behavior before visible changes.

**First proof when selected:** actual normal/narrow light/dark rendering and keyboard/focus behavior; preview content must remain retained native bytes, not a reread of the original file. Sources: deferred preview portion of F25 and the retained visual-QA limitation.

#### F25 — Remaining preview choice

The original comparison points to TUI file names/URIs and image previews at `T/routes/session/index.tsx:2567-2571,2630-2639`; native image/PDF reads can return text and file content at `U/packages/core/src/tool/plugin/read.ts:202-212`.

Preserving a native file result and offering an external target is distinct from choosing inline image/PDF rendering. The original research did not approve a preview design. Its lost-file-normalization finding is completed and is not restored here; only the deferred presentation choice remains.

The retained visual-QA limitation was that the control palette remains dark under both host variants and light-host composer placeholder contrast remains inherited. Existing inspected notice/file/feedback captures are not a new light-theme redesign or formal accessibility claim.

## Unselected Technical Research — Retained Detail, Not Another Feature Commitment

The original integration-reuse options below remain unselected. They are restored for continuity, not as prerequisites for G1–G8 or as authorization for a new architecture or recurring evaluation process.

### Direct TypeScript Reuse Versus Wire-Contract Reuse

`@opencode/client` generates its Promise/Effect surfaces from protocol/schema contracts: `U/packages/client/script/generate.ts:63-74,125-156`; `U/packages/client/package.json:18-40`. The HTTP API has a checked-in OpenAPI document: `U/packages/protocol/openapi.json`; native public events derive from `U/packages/schema/src/event-manifest.ts:41-85` and `U/packages/protocol/src/groups/event.ts:23-36,61-83`.

The inspected OpenAPI document is 3.1.0. The primary's read-only parse counted 144 paths and 373 component schemas; `Session.Message.Info` has 11 union members. The examined message unions use `anyOf` without an explicit OpenAPI discriminator. These are baseline observations, not generated-client compatibility proof.

No generated .NET wire client/type surface was found in the inspected product projects; Runtime uses manual JSON mapping. Schema/OpenAPI-derived C# wire types, or deterministic schema agreement for a narrow manually retained boundary, are **unselected research options**. A future evaluation would need to establish union/optional-field/SSE fidelity on a representative subset before choosing a generator or claiming reduced maintenance. Generating every upstream endpoint is not automatically necessary.

The existing TypeScript/Solid data layer is not directly usable as C# Avalonia code. `@opencode/session-ui` is a private Solid/web package, not a framework-neutral .NET UI library (`U/packages/session-ui/package.json:3-5,69-86`). An embedded JS runtime, bridge process or WebView would be a material architectural choice; none was found necessary to explain the current defects and none is selected. Likewise, the JavaScript SDK hosts the native engine/router; it does not make TUI widgets and interaction policy appear in Avalonia.

Shared generic native read models can be useful where there is an actual missing server fact, as with the current transcript extension (`U/packages/schema/src/session-transcript.ts:10-40`). This does not imply that every TUI presentation rule should move to the server or that a new presentation protocol is approved.

### Possibilities Retained For Later Discussion, Not A New Workflow Policy

The prior advisory response suggested checking both changed native contracts and their reference-client consumers on each selected upgrade; keeping deliberate differences explicit; and using matched deterministic application scenarios against the same exact sidecar/profile conditions. Candidate scenarios already appear beside the findings: notices, target changes before send, siblings/pending permissions, moves, Forms, queue/Stop, restart and compaction. The existing opt-in native API/launcher boundary can provide a controlled same-source comparison route (`docs/reference/native-api-access.md:32-47,71-90`); this is not permission to attach to the user's live server, copy real credentials or launch either UI during this task.

Those suggestions are not adopted here as a new recurring process, mandatory checklist, CI system, scorecard, LLM evaluation, benchmark or review gate. If later selected, ordinary application fixtures can compare protocol/actions/state/rendering without asking a model to judge agent/prompt behavior. UI expectations would still need an intentional client design; code generation cannot grant automatic UI parity with every future feature.

The phase-one emulation cleanup is complete; that fact does not select any of these broader future-upgrade research directions.

## Operator Validation And Activation — Separate From Feature Choices

These checks are **not run** and remain outside accepted local phase-one claims. They do not require selecting G1–G8.

| ID | Remaining work | Required context / boundary |
| --- | --- | --- |
| V1 | Windows-native and managed-WSL startup/lifecycle, including fresh private-database startup. | Separate Windows-native operator context; no WSL-to-Windows interop. |
| V2 | Interactive desktop workflow and default-app file associations; opened copies remain usable after frontend closure. | Explicitly authorized app/platform validation; headless/recording-launcher proof is not real application usability. |
| V3 | Real-provider/account behavior and deployed instruction/config isolation. | Explicit account/provider/profile authorization; synthetic provider tests are not this proof. |
| V4 | Assistive-technology/manual accessibility validation. | Separately scoped operator check; no certification is implied by existing keyboard/headless tests. |
| V5 | Deployment/real-profile activation and any local closeout/publication. | Separately authorized operations, not unfinished implementation or authority granted by this document. |

**Before V5 activation:** disclose the authorized one-time removal of **all existing private session allow/ask/deny overrides, including restrictive overrides**. Conversations, configuration and native project grants are preserved. No real-profile activation/reset has occurred. Temporary files already handed to an external app have no guaranteed automatic deletion deadline.

## Documentation Follow-Up

**H1 — pending, documentation only.** A later documentation-capable `build` pass should reconcile directly reached stale statements without reopening accepted behavior:

- `docs/reference/transcript-projection.md` still calls A1–A12 unaccepted/outstanding.
- `samples/OpenCodeAvalonia.ZellijSampleHost/README.md` still calls aggregate validation/primary acceptance unresolved.
- `docs/architecture/product-boundary.md` retains obsolete text-only/non-replayed history and PATCH-plus-once/session-grant descriptions, plus a blanket read-only compaction description. Keep its host/control ownership rules; align only these superseded behavior statements with the current control contract and phase-one decision.
- `plans/README.md` and incoming evidence links still describe this file as the full execution ledger. Route them to the retained Git record when reconciling docs; existing linked anchors below remain usable in the meantime.

This planning pass changes only this designated plan, not those documents or product behavior.

## Selection And Remaining-Work Ledger

| Work | State | Next owner action |
| --- | --- | --- |
| G1–G8 | unselected | User chooses groups or individual bullets; `build` then closes the selected scope, checks current native seams/callers and obtains UI precedent where needed. |
| H1 | pending | `build` reconciles the named documentation statements and evidence routing; no product tests for wording-only corrections. |
| V1–V5 | not run | Operator chooses the platform/claim and separately authorizes execution or activation. |

**Flat done ledger:** no open phase-one implementation/required-local-QA item; completed entries are removed from this working list and retained in Git. This cleanup does not adopt any G1–G8 feature or reopen D1–D9.

### Manual Blocker And Bypass Ledger

- **Blockers:** none to this plan cleanup or the accepted local phase-one result. Missing V1–V4 proof blocks only corresponding platform/provider/accessibility claims.
- **Human Decisions:** choose any G1–G8 sub-scope; archive/delete policy, preview boundaries and G7 recovery semantics need their own decisions only if selected. No unanswered phase-one product choice.
- **Bypasses:** none. No skipped platform proof is represented as passed; no second engine, compatibility mode or cleanup authority is introduced.
- **Review: not run - ordinary planning mode.** Direct source/contract/document reconciliation informs this selection list; no new runtime validation or independent plan review was requested.
- **Next primary action:** `build` for an explicitly selected feature or H1; `qa` for separately authorized validation. No implementation starts from this selection list alone.

<a id="2-decisions-for-review"></a>
<a id="14-qa-finishing-evidence--2026-11-05"></a>
<a id="canonical-aggregate-observability-and-final-qa-candidate"></a>

## Record Retrieval

The complete pre-cleanup file is retained unchanged at **`e3c5d861096366d9ebdc72928b2414bfd4ce4332`**. Its section 2 owns D1–D9; section 14 contains A1–A12, all failures/resolutions, exact artifacts, acceptance and the initial fixture-ancestry disclosure (external content access was not established). Original F01–F26 research follows it. None of that evidence is deleted from history or converted into new work.

```bash
git show e3c5d861096366d9ebdc72928b2414bfd4ce4332:plans/2026-11-04-tui-samplehost-parity-plan.md
```

The retained anchors serve existing document references. For present behavior use the linked current references above; for exact historical decisions/proof use this Git revision, not the unselected feature menu.
