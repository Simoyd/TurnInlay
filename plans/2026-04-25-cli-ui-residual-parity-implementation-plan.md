# 2026-04-25 CLI UI Residual Parity Implementation Plan

## Goal
Plan the simple and medium CLI/TUI UI parity fixes that are not already owned by the CLI parity deduplication/lazy-lifecycle work.

This plan is implementation-ready for the residual control/sample-host UX slice only. It does not reopen lazy new-session lifecycle, command-resolution preview, draft-to-parts upstream seams, full undo/redo cursor restoration, session snapshots, tool display descriptors, or compacted-range retrieval. Session-scoped event cursor replay is not retained as a future item from this historical plan.

## Current Baseline
- `origin/dev` now includes lazy new-session lifecycle parity: built-in new conversations can start runtime-ready with no active upstream session, first prompt/command/shell lazily creates the session, and `CreateSessionOnStart` is the explicit eager-session opt-in.
- Runtime action availability is already partially gated by the landed lifecycle work: no active session hides runtime actions, no user message disables compact/undo/fork, no revert cursor disables redo, and no share URL disables unshare.
- The remaining residual gaps are in the control/sample UX around slash fallback behavior, command argument hints, command attachment forwarding, question composer precedence, draft/attachment preservation, share confirmation/copy behavior, and sample-host navigation proof tests.
- The above-input composer suggestion card remains the command discovery surface. This plan keeps that layout and does not move suggestions below the input.

## User Decisions Captured
- Scope only the simple/medium residual UI parity work that is not already in the code deduplication plan.
- Follow upstream behavior for unknown or unavailable slash input: if the command/action is not currently an enabled autocomplete command, the text falls through as a normal prompt.
- Add passive visual guidance for known runtime command arguments without changing submit behavior, requiring extra keystrokes, or adding clicks.
- Pending questions should replace normal composer input like approvals do.
- Share behavior should match upstream TUI closely: explicit first-share confirmation, create/reuse share URL, copy URL to clipboard, and never auto-open the URL.
- Do not reopen the whole runtime action availability system that just landed; fix the residual manual-typing behavior for unavailable built-in slash actions.

## Parity Intake
| Requirement | Answer |
| --- | --- |
| User behavior being matched | OpenCode TUI slash autocomplete and submit routing, command argument entry, question-as-active-input behavior, share confirm/copy flow, and host-owned child navigation proof |
| Upstream source of truth | `upstream/opencode/packages/opencode/src/cli/cmd/tui/component/prompt/index.tsx`, `upstream/opencode/packages/opencode/src/cli/cmd/tui/component/prompt/autocomplete.tsx`, `upstream/opencode/packages/opencode/src/cli/cmd/tui/component/dialog-command.tsx`, `upstream/opencode/packages/opencode/src/cli/cmd/tui/routes/session/index.tsx`, `upstream/opencode/packages/opencode/src/server/routes/instance/session.ts`, `upstream/opencode/packages/opencode/src/command/index.ts`, and `upstream/opencode/packages/web/src/content/docs/commands.mdx` |
| Normalized OpenCodeAvalonia contract | Existing `OpenCodeCommandInvocation`, `OpenCodePromptFilePart`, `OpenCodeRuntimeActionOption`, `OpenCodeRuntimeActionResult`, `IOpenCodeCommandSession`, and `IOpenCodeRuntimeActionSession`; one additive share-state field on `OpenCodeRuntimeActionOption` is allowed if needed to distinguish copy-existing-share from create-share |
| Capability and feature-toggle gate | `SupportsSlashCommands`, `SupportsRuntimeActions`, `SupportsShellCommands`, `FeatureToggles.ShowSlashCommands`, `FeatureToggles.ShowRuntimeActions`, pending approval/question state, and existing active-session lifecycle gates |
| App/TUI code that must not be copied | Do not port TUI prompt/autocomplete/dialog code, TUI clipboard utility, app command palette code, or upstream command template resolution logic into Avalonia; use them only as behavior evidence |
| Delegation proof tests | Control tests prove known runtime commands route through `IOpenCodeCommandSession`, unknown/unavailable slash text submits as prompt, attachments are forwarded as file parts, passive command hints do not intercept Enter, share calls `IOpenCodeRuntimeActionSession` and clipboard only after confirmation, and sample-host navigation delegates around one embedded control |

## Work Package 1: Slash Submit Fallback And Command Argument Hint
Status: implementation-ready.

Scope:
- Keep the existing above-input suggestion card for `/`, `@`, and `!` discovery.
- Change slash submit routing so only enabled known runtime commands call `IOpenCodeCommandSession.ExecuteCommandAsync`.
- Keep control built-in actions executable only when the exact built-in or alias is enabled and no arguments are present.
- If a slash-looking input is unknown, disabled, or a built-in with arguments, submit it as a normal prompt with normal prompt parts and attachments.
- Filter disabled runtime commands out of suggestions, matching upstream visible-option filtering.
- Add a passive command argument hint row after a known runtime command token has been typed or selected and the user is typing arguments.
- The passive hint row should show command name/source, description, hints such as `$ARGUMENTS` or `$1`, agent/model/subtask metadata, and should not be selectable or intercept Enter/Tab.
- Preserve upstream submit semantics: command arguments can be freeform text after the first command token, including multiline text where the current composer can represent it.
- Stop if this starts becoming command template resolution or preview; that belongs to a future upstream seam.

Implementation notes:
- `TryParseSlashCommandInput` should preserve the argument remainder more faithfully than the current trim-heavy path.
- `SubmitComposerInputAsync` should use command/action lookup before choosing command/action dispatch; raw slash shape alone is not enough.
- The passive hint can reuse the suggestion-card visual language only if it is non-interactive and `CanApplyFromKeyboard` stays false.

Validation:
- Control test: selecting `/review` inserts `/review `, hides the selectable suggestions, shows the passive hint while args are typed, and Enter executes `IOpenCodeCommandSession` with the argument text.
- Control test: `/notacommand hello` submits as normal prompt text and does not call `ExecuteCommandAsync`.
- Control test: disabled or unavailable `/redo` submits as normal prompt text when no autocomplete command is visible.
- Control test: enabled `/compact` with no args executes the runtime action; `/compact now` submits as a prompt.
- Control test: disabled runtime command rows do not appear in suggestions.

## Work Package 2: Runtime Command Attachment Forwarding
Status: implementation-ready.

Scope:
- When submitting a known runtime slash command, include both selected `@file` mention parts and current composer attachment chips in `OpenCodeCommandInvocation.FileParts`.
- Preserve file, folder, and clipboard image/data URL attachment shape already used for normal prompt submissions.
- Do not create a file tree, file viewer, or local command parser.

Validation:
- Control test: `/review branch` with a selected file mention and a pasted/picked image attachment sends both as command file parts.
- Runtime test: command file parts serialize to upstream-compatible `parts` payload for `/session/{id}/command`.
- Negative control test: `!shell` does not consume prompt attachments unless a later explicit shell-attachment contract is added.

## Work Package 3: Pending Question Composer Replacement
Status: implementation-ready.

Scope:
- Move or project pending question UI into the composer input surface so it replaces normal prompt entry like approvals do.
- While a question is pending, hide or disable normal prompt text entry, attachment input, slash/file/agent suggestions, and normal send action.
- Keep question submit/reject actions reset-aware and compatible with opt-in `HostBridge` question routing.
- Keep Stop available when the session can cancel.
- Do not add modal sample dialogs or host-owned question policy by default.

Validation:
- Control test: pending question hides normal prompt entry and suggestions.
- Control test: Enter in normal composer does not submit a prompt while a question is pending.
- Control test: question submit/reject still calls `RespondToQuestionAsync`/`RejectQuestionAsync`.
- Existing stale question completion and host-bridge opt-in tests continue to pass.

## Work Package 4: Composer Draft And Attachment Preservation
Status: implementation-ready.

Scope:
- Treat prompt, runtime command, shell command, and selected built-in action submissions as composer transactions.
- Clear draft text, attachments, and suggestions only after the selected operation is accepted successfully.
- Preserve or restore draft text and attachment chips on failures.
- Fix selected runtime-action suggestions so they do not clear the draft before `ExecuteRuntimeActionAsync` completes successfully.
- Preserve current successful-submit behavior: after accepted prompt/command/shell/action dispatch, the composer clears exactly once.

Validation:
- Control tests for prompt, runtime command, shell command, and selected runtime action failures preserving draft text and attachments.
- Control tests for successful prompt, command, shell, and selected runtime action clearing draft text and attachments exactly once.
- Existing async error routing through `ErrorRaised` remains intact.

## Work Package 5: Share Confirmation And Clipboard Copy
Status: implementation-ready with one small contract note.

Scope:
- Match upstream TUI behavior while preserving reusable-control boundaries: share is operator-initiated, asks for confirmation before first creation, creates or reuses a share URL, copies the URL to clipboard, and never auto-opens it.
- Add a minimal way for the control to know whether the active session is already shared. Preferred shape: an additive `ShareUri` or equivalent on `OpenCodeRuntimeActionOption` for `Share`/`Unshare` state, populated by the runtime from upstream session info.
- If the active session already has a share URL, `/share` copies that existing URL without calling the share route and without showing first-share confirmation.
- If the active session is not shared and share consent has not been accepted for the current control instance, show a lightweight in-control confirmation before calling `ExecuteRuntimeActionAsync(Share)`.
- After a successful share route returns a URL, copy it to clipboard through Avalonia `TopLevel.Clipboard` and show a small control-owned success/failure notice.
- If clipboard is unavailable, keep the URL visible/copyable and report a friendly control error/notice.
- Do not add a host bridge requirement for this slice, do not auto-open the URL, and do not add organization policy UI.

Validation:
- Core contract test for the additive share-state field if added.
- Runtime tests that session info share URL populates the share action option and that `Share` returns existing URL without re-posting when already shared.
- Runtime test that a new share route result returns `OpenCodeRuntimeActionResult.ShareUri`.
- Control test that first share shows confirmation and cancel does not execute the runtime action.
- Control test that confirmed share executes the runtime action and copies the returned URL.
- Control test that existing share copies without confirmation or share route execution.
- Control test that clipboard failure surfaces a friendly notice without treating the session action as failed.

## Work Package 6: Sample-Host Navigation Proof Test
Status: implementation-ready.

Scope:
- Add sample-host tests proving `SessionNavigationRequested` is handled by the host, not by control-owned tabs or routing.
- The test should verify the sample uses `ExistingSessionId` and the existing reset/restart path around the single embedded `OpenCodeControl`.
- Keep this test at the sample boundary; do not move reusable runtime or navigation logic into `samples/`.

Validation:
- Sample-host test for navigation request handling, existing-session id configuration, debug log/status update, and no additional embedded controls/tabs.

## Explicit Non-Goals
- No lazy new-session lifecycle changes; that work already landed in `origin/dev`.
- No command-resolution preview, template expansion, or local command parser.
- No draft-to-parts upstream seam implementation.
- No full undo/redo revert-cursor restoration in this slice.
- No file mention line-range/MCP-resource implementation in this slice.
- No coherent session snapshot or tool display descriptor seam; session-scoped event cursor replay is not retained as a future item from this historical plan.
- No embedded terminal, file tree, editor, browser, diff viewer, global command palette, control-owned tabs, or host tool override/control mediation.

## Implementation Order
1. Slash submit fallback and passive command argument hint.
2. Runtime command attachment forwarding.
3. Pending question composer replacement.
4. Composer transaction/draft preservation.
5. Share confirmation/copy behavior.
6. Sample-host navigation proof test.
7. Docs updates for current-state and control contract changes.
8. Full validation.

## Validation Target
```text
dotnet build OpenCodeAvalonia.sln
dotnet test OpenCodeAvalonia.sln
```

## Checklist
| status | owner | file scope | deliverable | verification | blocker | done-when |
| --- | --- | --- | --- | --- | --- | --- |
| pending | implementation agent | `src/OpenCodeAvalonia.Controls`, controls tests | slash fallback and passive command hint | focused controls tests | none | unknown/unavailable slash input falls through to prompt and known command args are visually guided without extra interaction |
| pending | implementation agent | `src/OpenCodeAvalonia.Controls`, `src/OpenCodeAvalonia.Runtime`, controls/runtime tests | command attachment forwarding | focused controls/runtime tests | none | runtime command payload includes selected file mentions and attachment chips |
| pending | implementation agent | `src/OpenCodeAvalonia.Controls`, controls tests | question composer replacement | focused controls tests | none | pending question is the active composer input and normal prompt entry is unavailable |
| pending | implementation agent | `src/OpenCodeAvalonia.Controls`, controls tests | draft and attachment preservation | focused controls tests | none | failed submissions preserve draft/attachments and successful submissions clear once |
| pending | implementation agent | `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Runtime`, `src/OpenCodeAvalonia.Controls`, tests | share confirmation and clipboard copy | core/runtime/control tests | clipboard APIs can be headless-test-sensitive | share asks before first create, reuses/copies existing URL, copies successful URL, and never auto-opens |
| pending | implementation agent | `samples/OpenCodeAvalonia.SampleHost`, sample-host tests | sample-host navigation proof | sample-host tests | none | sample host handles navigation around one embedded control with `ExistingSessionId` |
| pending | implementation agent | docs | current-state/control-contract/repo-map updates | docs review | none | docs reflect new residual parity behavior without changing product boundary |
| pending | implementation agent | solution | full build/test | `dotnet build`; `dotnet test` | none | completed implementation validates end to end |
