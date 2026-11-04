# Background Activity And Parent Interaction

Status: implementation in progress; user-approved behavior, not acceptance evidence.

## Decisions for Review

- **B1 (used): Native ownership, unchanged scheduling.** The existing native Job and inbox lifecycles own running work and pending results. A body-free experimental session background read model plus native change events makes active work discoverable after parent completion, compaction and reattachment. No second queue, polling scheduler, auto-approval or external-process discovery is added. Results retain native STEER/next-safe-boundary delivery and the compaction pause; “Queued” means not consumed, not waiting for the entire turn to end.
- **B2 (planned): Three presentation states.** Active native background shell/subagent/image jobs stack beside the existing Thinking area at the bottom of the transcript, independently of parent execution. A settled result is a collapsed one-line notice, under Queued while still in the native inbox, then ordinary collapsed history after delivery. Full bodies remain selectable/expandable and unchanged for model input. Failed, cancelled and compacted/unfinished outcomes are distinct. A compacted invocation has ended; its assignment has not completed.
- **B3 (used): Exact child interaction authority.** Background mode no longer disqualifies an otherwise verified invocation. Native parent/message/call/child/prompt identity, running child-tool ownership and pending wire facts remain mandatory. Pending follow-ups cannot revoke approval of the still-delivered invocation. Always grants remain child-local/non-inheritable. Parent requests retain precedence; child monitor panes remain approval-only, not prompt/question editors.

## UI Affordance Precedent Brief

The current native TUI `packages/tui/src/routes/session/index.tsx` (`SessionNoticeMessageV2`) renders shell/subagent completions as compact status/description notices and child navigation. The local control already owns keyboard-accessible tool/reasoning disclosure buttons, selectable expanded bodies, Copy actions, an Open child session button, a Queued badge and a bottom-of-transcript Thinking indicator. These are the precedents, not a new task-manager shell.

Use the existing `toolDetailToggle`, `ghost`, transcript lane margins, disclosure spacing, detail padding, marker width and muted/faint/error resources. Active rows use one compact summary line with an existing disclosure for shell details or the existing child navigation action. Result notices reuse the existing disclosure interaction and full selectable body/copy conventions, without an always-visible body preview. No new glyph, floating bar, modal, terminal, fixed-height task list or density cap is introduced. Ordinary transcript scroll/follow and operator focus ownership remain unchanged; background changes must not steal focus.

Pointer and Enter/Space activation share the existing disclosure handlers; navigation continues through `SessionNavigationRequested` to the host's existing focus-or-open-pane route. Give rows/buttons status-specific automation names, help and tooltips. Preserve labels on narrow widths via normal trimming/wrapping, not hidden job loss. Shell detail reads are demand-driven, use the exact recorded launch location and native byte cursors, and surface unavailable/failed/truncated reads honestly. A page size is an I/O chunk, not an output retention limit; it must not silently omit output. Selection/session reset/disposal retires in-flight reads. Historical results remain readable without manufacturing live job ownership.

Siblings to prove: ordinary task details, active-row child navigation, completed-result child navigation, shell disclosure, queued user messages, queued synthetic results, current and selected compacted history, and SampleHost controlled monitor panes. Rejected alternatives: parsing XML to discover ownership, deriving live work from displayed transcript rows, automatic expansion/pane opening, duplicate completion entries, or turning background launches into foreground tasks.

## Validation And Limits

Native focused Core/Server/Schema/Protocol tests and root typechecks passed on upstream `044b53e501`; detailed logs remain under the task-owned ignored `upstream/opencode/artifacts/qa-native/`. Parent Runtime/Core compilation passed on provisional `fe4640076`. These are not integrated acceptance.

Required proof: deterministic native/Runtime ownership and inbox transitions, headless control/host navigation and disclosure tests, normal/narrow light/dark snapshots, selected-current-RID sidecar integration, canonical fast and matching slow groups. Integrated tests and snapshots: not run. Windows/manual desktop validation: not run (operator-owned). No deployment, external configuration, publication or cleanup is authorized.

Subtraction: foreground-only routing/navigation/presentation exclusions and launch-status-as-child-status coupling; replace heuristic queued classification on native messages with native inbox facts. No obsolete whole subsystem is retained behind compatibility paths.

Blockers: none identified for local implementation. Human Decisions: none. Expansion Options: direct question answering in monitor panes and arbitrary external-process tracking are excluded unless separately requested.
