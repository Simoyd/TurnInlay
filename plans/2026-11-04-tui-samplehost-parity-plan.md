# TUI / SampleHost Parity — Research And Discussion Record

Date: 2026-11-04
Status: **Research draft (unversioned)** — investigation captured for discussion; not an approved implementation plan.

The initial `Bootstrap draft (unversioned)` was saved before consolidation. No `Plan vN` review barrier has been requested. Git retention of this document does not freeze a design or authorize implementation.

## Current Request And Boundaries

The user requested one durable parity document containing the preceding investigation's details, source evidence, limitations and discussion points. They explicitly do **not** want fixes planned for every finding or the research divided into implementation chunks yet. Individual planning and any extraction into later work will follow their direction.

- Preserve the user's intentional compaction behavior while investigating other TUI parity differences.
- Keep this as the sole active artifact for this request; no work packages, phases, priorities, implementation assignments or approved fix designs are established here.
- Earlier conversational repair suggestions are research candidates, not adopted product decisions or implementation authorization.
- No product source, tests, configuration, existing documentation or historical plans are changed by this task.
- The earlier response's suggested next step of `build` is superseded by this document-first request. The next step is user-led discussion and selection of the first subject, not implementation.

The user's original questions were: why instruction files appear as large transcript blurbs; why reasoning-effort changes create repeated lines before the next submission; why directory approvals repeat across workspaces/subagents; what other TUI parity is missing; whether V2 enables less duplication; and how new upstream features can be assessed without repeatedly discovering gaps in ordinary use. The user wants the intentional compaction differences retained. This record preserves findings and uncertainty rather than treating existing policy as proof that a mismatch is desirable.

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

The identifiers below are stable discussion references only. They do not define chunks, priorities, implementation phases, ownership assignments or a dependency schedule. All findings are **captured, unplanned**.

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
- **Compaction remains an explicit user-retained difference.** Current native continuation pause and independent summary-only retention, compacted-child checkpoint outcomes, canonical current/selected read models, one presentation owner/expanded region, body-free snapshots, Working grouping and retry history are described in `docs/architecture/current-state.md:34-47`, `docs/reference/native-compaction.md` and `docs/reference/transcript-projection.md`. The audit supplies no reason to discard them for opaque stock compaction.
- **Profile isolation, exact-sidecar identity and host/control separation are not themselves proven mistakes.** F08 identifies a reached filesystem-home coupling; it does not authorize merging credentials/databases or attaching to arbitrary services.
- **No removal list is adopted.** General sharing surfaces illustrate why source presence on a non-native supported path must be checked before calling code dead. Research does not authorize source subtraction, migration, compatibility adapters or rebuilding V1 owners.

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

## Decisions For Review

Product decisions adopted: **none**. Authoring defaults used: one unversioned research/discussion draft, stable finding references without work packages, explicit evidence limits, and preservation of the user's compaction preference.

Questions captured for later discussion are not current authoring blockers or a questionnaire the user must answer now. They include permission scope and precedence, Stop/inbox behavior, what constitutes exact versus intentionally different TUI presentation, structured draft retention, and which optional host surfaces belong in SampleHost. Their technical alternatives remain in the relevant findings rather than being repeated as an approved decision register.

**Human decisions required to finish this document:** none. The user will choose the first subject to discuss; this record does not preselect or divide that work.

**Expansion options:** the host/setup/editor/tool/notification surfaces recorded above are investigated differences, not silently promoted implementation obligations. Promotion would require the user's later selection and an agreed product/host boundary. No new capability or compatibility promise follows from inclusion in this document.

## Flat Done Ledger

| Item | State | Evidence / remaining action |
| --- | --- | --- |
| Original parity source investigation | completed | Prior turn; exact scope, consulted researchers and source limits retained above. |
| Authorized artifact workspace | completed | Repository helper allocated the exact local baseline and initialized its unchanged gitlink offline. |
| Bootstrap artifact | completed | This file. |
| Detailed research consolidation | completed | Flat F01-F26 inventory plus no-findings, reuse/upgrade research, precedent, source references and uncertainty; no fix plan or work-package split. |
| Document-only checks and owner reconciliation | completed | Entire record read back; 216 source/link references checked for path/line-range validity; staged whitespace and conflict checks passed. |
| Work-package selection / fix planning / implementation | not requested | Await later user direction; do not create a chunk map now. |

## Manual Blocker And Bypass Ledger

| Item | Status | Effect / disposition |
| --- | --- | --- |
| Artifact authoring | none | Permitted workspace allocated; no current authoring blocker. |
| Runtime/manual TUI versus SampleHost proof | not run | Findings remain source-backed, not deployed-symptom reproductions. |
| Actual user configuration / same-directory repeat attribution | unknown | No real profile, credential or persistent-session inspection performed. |
| Bypasses | none | No launch, approval-policy change, profile mutation or validation substitution. |

Historical/current-state platform limits, including Windows/managed-WSL/operator proof, are not new blockers to saving this research. No credentials, provider account, sidecar artifact construction or runtime resource was required to author the document. No permission-scope or Stop decision was bypassed.

## Validation And Review Status

| Check / claim | Status | Scope |
| --- | --- | --- |
| Original Git/source comparison | passed | Recorded baseline inspection and scoped consultations; source evidence only. |
| Artifact workspace identity | passed | Exact parent baseline, branch and unchanged initialized submodule verified. |
| Research completeness / source-reference reconciliation | passed | Primary read the complete record and reconciled the three research returns, direct observations, qualifications and user constraints. No independent implementation verdict is implied. |
| Documentation whitespace/conflict/reference checks | passed | Staged diff whitespace check and scoped conflict scan; 216 source/link references checked for path existence and cited line ranges. No subjective wording test suite was added. |
| Product build/tests for this document-only capture | not applicable | Product, contracts, runtime behavior, test code and build inputs are unchanged. |
| Candidate runtime falsifiers listed in findings | not run | Observations for possible later work, not execution performed here. |
| Interactive TUI/SampleHost, Windows/managed-WSL and real-provider comparison | not run | No app launch, live profile inspection or symptom reproduction. |

Documentation-check tooling note: the first untracked-file check wrapper exited with code 1 because `git diff --no-index` reports a new file as a difference, stopping that command sequence before its reference checker. The ordinary staged `git diff --cached --check` route and the reference checker then passed; this was a command-wrapper issue, not a product/test failure.

**Review: not run - ordinary planning mode.** The three prior research consultations are evidence contributions, not an independent review/approval of this draft. This capture changes no workflow policy or product contract and does not invoke max-confidence or a new review barrier.

## Next Planning Action

Await the user's first selected subject for discussion and any subsequent request to extract related research. No `build`, `implementation` or `qa` dispatch is authorized by this research capture. No work chunks have been carved out. The required local documentation handoff is retained through this file's task-branch Git history; it does not freeze the draft or authorize protected-root integration, publication or cleanup.
