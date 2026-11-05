# TUI / SampleHost Parity — Remaining Work

Updated: 2026-11-05
Status: **Draft (unversioned selection list). No next feature group is selected.**

Phase one is accepted for the local Linux/headless/current-RID scope; its implementation and required local QA are not remaining work. This document now contains only selectable follow-ups, outstanding operator checks and documentation cleanup. Choosing a group may choose just one of its bullets; these are not mandatory bundles or a newly approved roadmap.

Current behavior and protected contracts remain in [current state](../docs/architecture/current-state.md#accepted-local-phase-one--tui-parity), the [control contract](../docs/reference/control-contract.md), [transcript projection](../docs/reference/transcript-projection.md) and the [phase-one decision](../docs/decisions/2026-11-05-tui-parity-phase-one.md). Completed design, research and QA receipts are retained in Git, not repeated here; see [record retrieval](#record-retrieval).

## Selectable Feature Groups

All G1–G8 items are **unselected expansion options**, not defects left in the accepted phase-one scope. F-numbers identify the original research at the retained Git revision. This cleanup reconciles that research with the accepted scope and targeted current-source checks; it is not a new full-product audit or runtime proof of the deferred features.

### G1 — Forms And MCP Interactions

- Complete native Form handling: external URL acknowledgment, field identity/types, visible defaults, conditions, validation and distinct values behind duplicate labels.
- Surface location-global MCP Forms/elicitation instead of leaving requests outside the active-session interaction path.

**Ownership / choice:** reusable Core/Runtime/Controls; decide which host/control owns location-global requests before connecting them. These are related but separable: complete session Forms can precede global routing. Reuse native Forms, not another approval engine.

**First proof when selected:** complete a native external field and a conditional/duplicate-label form; separately surface and settle a global MCP request without misrouting it to another session. Sources: F10–F11; `OpenCodeRuntimeSession.NativeActions.cs` (`NormalizeForm`/`FormAnswer`), `OpenCodeGlobalEventHub.cs` and `HandleCatalogEventAsync` still show these gaps.

### G2 — Session And Workspace Management

- Browse/search saved native sessions and open a selected conversation.
- Reopen a closed pane/session and rename the actual native conversation, distinct from pane-title changes.
- Move an existing conversation to another directory, rather than reset it to change the next conversation's workspace.
- Optionally add archive/unarchive; treat permanent deletion and retention as a separate explicit policy choice.

**Ownership / choice:** host-owned navigation over reusable native catalog/lifecycle contracts. Choose browse/reopen, rename, move or archive independently. Close, archive and delete must stay distinct; archive is a native possibility, not a verified full-TUI parity requirement.

**First proof when selected:** browse → exact attach → close/reopen preserves identity; for move, move → submit → return → reopen retains the same conversation and correct project policy. Sources: F12–F13/F18; Runtime already has catalog/attach/move-following mechanisms, but the sample has no session-catalog consumer.

### G3 — Pending Input And Draft Stash

- Choose queue versus steer and inspect/manage individual pending prompts: edit/restore, cancel or promote.
- Decide separately whether blank Enter should promote queued input.
- Add an explicit Stash for temporarily parking/restoring rich drafts, distinct from submitted history and automatic unfinished-draft recovery.

**Ownership / choice:** control interaction over native inbox operations and the existing typed prompt value; host owns any stash persistence policy. No second queue/scheduler. Default steer and native Stop/compaction-pause behavior remain unchanged unless a later request explicitly changes them.

**First proof when selected:** hold execution, manipulate one exact pending ID, and prove siblings/drafts are preserved; stash/restore text, files and mentions without submitting. Sources: remaining F15/F17; pending-input APIs exist, while Controls/SampleHost do not expose their management UI.

### G4 — Background Work And Advanced Commands

- Background a blocking operation, interrupt one child, or stop one selected shell job without stopping unrelated work.
- Expose native goal status/pause controls and a separate `/btw`-style one-shot interaction.

**Ownership / choice:** native operations remain authoritative; add only the required normalized action/interaction consumers. Per-job controls, goal controls and `/btw` are independently selectable. Ordinary server commands already work; do not rebuild their execution loop.

**First proof when selected:** mutate only the selected job/invocation; goal status survives reattach; a side question does not alter the main session history. Sources: F16/F19; `OpenCodeBackgroundContracts.cs` currently exposes observation/output reads, not per-job mutation.

### G5 — Export And Usage Insights

- Export the canonical transcript as Markdown/JSON, including retained compacted content; this is different from a body-free session snapshot.
- Show native session cost, budget/limit facts and usage statistics beyond the existing context-token display.

**Ownership / choice:** reusable native read/normalization seams with host-owned destinations/policy. Export and metrics can be selected separately. Displaying a budget does not authorize a frontend spending-enforcement engine; no native sharing service is implied.

**First proof when selected:** compare multi-compaction export with canonical retained messages; reconcile known usage/cost facts against the selected artifact. Sources: F20–F21.

### G6 — Host Integrations And Setup Handoffs

- Connect external diff/review targets and editor-selection context through host callbacks.
- Add optional OS notifications/sounds, distinct from existing unread badges.
- Consider host commands/client tools or tool mediation as their own explicitly scoped integration.
- Consider delegated reload/setup actions and approved non-secret provider/MCP status where useful; credential, account and configuration management stays host/OpenCode/provider-owned.

**Ownership / choice:** choose the particular downstream integration and its public boundary first. This group does not authorize an embedded editor/browser/viewer/terminal, a provider-settings app, or a generic host-tool framework. Setup/management differences are not missing reusable-control obligations.

**First proof when selected:** one exact-session host callback with correct ownership, no duplicate context admission, no focus theft or credential disclosure. Sources: F22–F24; current [host/product boundary](../docs/architecture/product-boundary.md) and [desktop seam classification](../docs/reference/desktop-parity-seams.md) remain controlling.

### G7 — Connection Recovery (Investigate Before Committing To A Redesign)

- Evaluate recovery from built-in/managed event-stream or process loss, beyond the existing advanced external-endpoint reconnect path.

**Ownership / choice:** Runtime/native ownership decision, not a small missing control. Distinguish healthy location reload, stream loss, process death and restart recovery; existing fail-closed built-in behavior is deliberate, not an unproved bug to hide with retries.

**First proof when selected:** reproduce the exact supported failure and define session identity, admission fencing and recovery authority before changing behavior. Source: F26. Shared-service attachment, alternate sidecars and new lifecycle architecture are not preapproved.

### G8 — Optional Presentation Follow-Ups

- Evaluate attachment/image previews beyond the existing external **Open copy** behavior; any embedded-viewer boundary change needs an explicit decision.
- Address the retained light-host palette/placeholder contrast limitation if desired.

**Ownership / choice:** these were excluded from phase one. No preview engine or new chrome is selected here. Establish a scoped UI precedent brief and preserve host theming, accessibility and current/selected-history behavior before visible changes.

**First proof when selected:** actual normal/narrow light/dark rendering and keyboard/focus behavior; preview content must remain retained native bytes, not a reread of the original file. Sources: deferred preview portion of F25 and the retained visual-QA limitation.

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
