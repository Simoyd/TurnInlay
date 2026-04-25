# Confirmed Gap Closure Plan

Date: 2026-04-25

## Purpose

Close the concrete gaps confirmed by the six-unit code review of the recent power-user composer, runtime-action, and sample-host navigation work. This plan is intentionally limited to verified remaining gaps in current `dev`; it does not reopen findings that were already superseded by later commits or unsupported by repository evidence.

## Confirmed Remaining Gaps

1. Runtime action visible-message gating does not honor upstream revert boundaries.
   - Current evidence: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs` enables `/compact`, `/undo`, and `/fork` from any user message and selects the last user message without filtering messages at or after `_revertMessageId`.
   - Upstream evidence: `upstream/opencode/packages/app/src/pages/session/use-session-commands.tsx` filters visible user messages before `info()?.revert?.messageID` and gates undo/compact/fork from that visible set.

2. Typed `/` and `!` submissions are intercepted even when the active capability/toggle state does not expose slash or shell affordances.
   - Current evidence: `OpenCodeControl.SubmitComposerInputAsync(...)` parses slash and shell prefixes before checking `ShowSlashCommands` or `ShowShellCommands`, so unsupported sessions or disabled feature toggles can convert normal prompts into unsupported-command errors.

3. Runtime-action suggestion execution clears composer draft state before the action succeeds.
   - Current evidence: `ApplyComposerSuggestion(...)` clears `_composerTextBox`, attachments, and suggestions before fire-and-forget runtime action execution; typed submit clears only after awaited success.

4. Sample-host child/fork navigation has implementation but not the plan-required sample-host test proof.
   - Current evidence: `samples/OpenCodeAvalonia.SampleHost/MainWindow.axaml.cs` handles `SessionNavigationRequested` by resetting and reopening an existing session id, but `tests/OpenCodeAvalonia.SampleHost.Tests/SampleHostTests.cs` has no navigation/back-stack/existing-session coverage.

## Cleared Findings Not In Scope

- Runtime action route/payload mistakes from the original power-user roadmap commit are already fixed in current `dev`; `Compact`, `Undo`, and `Unshare` have route/body/method coverage in runtime tests.
- Compaction recall remains capability-gated until a sidecar exposes archived ranges; current docs already describe that limitation, so this plan does not force runtime advertisement of `SupportsCompactionRecall`.
- The inline run indicator and composer-suggestions-above-input units had no verified implementation/doc/test gaps.
- No concrete disk-space-related shortcut was found; this plan does not add disk-space remediation work beyond normal validation discipline.

## Parity Intake

- Upstream route/event/source of truth: use upstream app session command behavior in `packages/app/src/pages/session/use-session-commands.tsx` for visible-message/revert action gating, and existing OpenCode server routes for runtime action execution. Do not import or port upstream UI components.
- Normalized OpenCodeAvalonia contract: keep using `OpenCodeSessionCapabilities.RuntimeActions`, `OpenCodeRuntimeActionOption.DisabledReason`, `IOpenCodeRuntimeActionSession`, `IOpenCodeCommandSession`, and `IOpenCodeShellCommandSession`.
- Capability/toggle gate: typed composer dispatch must respect `ShowSlashCommands`, `ShowShellCommands`, and `ShowRuntimeActions`; UI suggestions and typed submission must agree about what is executable.
- App/TUI code that must not be copied: do not copy Solid app components, router/dialog code, TUI command palette code, or shell-level command manager logic into the Avalonia control.
- Tests proving delegation rather than porting: runtime tests should assert normalized disabled reasons and upstream-shaped route payloads; controls tests should assert capability/toggle-gated typed submit and draft preservation; sample-host tests should exercise host-owned navigation through public/sample seams without live credentials.

## Work Packages

### 1. Revert-Aware Runtime Action Gating

Status: completed in `ai/parity-runtime-foundations`.

Scope:
- Add a runtime helper that returns visible user messages using upstream-compatible `_revertMessageId` filtering.
- Use that visible set for `/compact`, `/undo`, and `/fork` disabled reasons.
- Use the last visible user message for undo target selection.
- Preserve current route/payload fixes for summarize, revert, unrevert, fork, share, and unshare.

Validation:
- Add runtime tests for no user messages, normal user messages, reverted visible boundary, undo target selection before `_revertMessageId`, redo disabled/enabled state, and existing route payloads.

### 2. Capability-Gated Typed Composer Dispatch

Scope:
- Ensure typed slash input is treated as command/runtime action input only when the active view state exposes slash commands or runtime-action slash built-ins.
- Ensure typed shell input is treated as shell input only when the active view state exposes shell commands.
- Preserve normal prompt submission for unsupported or disabled `/...` and `!...` text.
- Keep unknown runtime command fallback aligned with the documented runtime-owned command path when slash commands are supported.

Validation:
- Add controls tests for basic/custom sessions submitting `/plain` and `!plain` as normal prompts when unsupported.
- Add controls tests for disabled `ShowSlashCommands` and `ShowShellCommands` toggles preserving plain prompt submission.
- Add controls tests proving enabled command/runtime-action/shell paths still execute through their optional session interfaces.

### 3. Runtime-Action Draft Preservation

Scope:
- Make selected runtime-action suggestions clear the composer only after successful awaited runtime action execution.
- Preserve draft text and attachments when the selected action fails and routes through `ErrorRaised`.
- Keep successful selected-suggestion behavior matching typed submit behavior.

Validation:
- Add controls tests for selected runtime-action success clearing the composer.
- Add controls tests for selected runtime-action failure preserving draft text and attachments while surfacing `ErrorRaised`.

### 4. Sample-Host Navigation Proof Tests

Scope:
- Add deterministic sample-host tests around `SessionNavigationRequested` handling, existing-session restart configuration, navigation status, and back-stack behavior.
- Prefer public or `internal` test-visible seams over reflection-heavy UI poking if a small seam is needed.
- Keep this sample proof non-authoritative: one embedded control, host-owned reset/restart, no tabs, no shell router.

Validation:
- Add sample-host tests that do not require live OpenCode credentials or a live sidecar.
- Assert the sample maps navigation to `OpenCodeRuntimeConfiguration.ExistingSessionId` and preserves the back-stack behavior described by the sample UI.

## Checklist

- [x] status: done | owner: Runtime foundations lane | file scope: `src/OpenCodeAvalonia.Runtime`, `tests/OpenCodeAvalonia.Runtime.Tests`, docs | deliverable: revert-aware visible-user runtime action gating | verification: focused runtime tests, full build, and full test passed | blocker: none | done-when: compact/undo/fork disabled state and undo target match upstream visible-message behavior
- [ ] status: pending | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Controls`, `tests/OpenCodeAvalonia.Controls.Tests`, docs | deliverable: typed `/` and `!` dispatch respects capability/toggle state | verification: controls tests plus full build/test | blocker: none known | done-when: unsupported or disabled prefix text submits as a normal prompt instead of throwing unsupported-command errors
- [ ] status: pending | owner: implementation agent | file scope: `src/OpenCodeAvalonia.Controls`, `tests/OpenCodeAvalonia.Controls.Tests`, docs | deliverable: selected runtime-action suggestions preserve draft on failure | verification: controls tests plus full build/test | blocker: none known | done-when: selected action success clears draft and selected action failure preserves draft/attachments
- [ ] status: pending | owner: implementation agent | file scope: `samples/OpenCodeAvalonia.SampleHost`, `tests/OpenCodeAvalonia.SampleHost.Tests`, docs | deliverable: sample-host navigation proof tests | verification: sample-host tests plus full build/test | blocker: testability seam may need a small internal API | done-when: navigation request, existing-session configuration, status, and back-stack behavior are covered without live credentials
- [ ] status: pending | owner: implementation agent | file scope: repo docs | deliverable: current-state/control-contract updates for closed gaps | verification: docs review | blocker: none known | done-when: docs no longer overstate behavior and reference the completed closure work

## Validation Target

```text
dotnet build OpenCodeAvalonia.sln
dotnet test OpenCodeAvalonia.sln
```

## Planning Validation

- This planning pass is docs-only.
- The six-unit review immediately preceding this plan verified current `dev` with `dotnet build OpenCodeAvalonia.sln` and `dotnet test OpenCodeAvalonia.sln`; both passed with no skipped tests after the full-test timeout was rerun with a longer timeout.
- No skipped tests, obvious test-softening markers, whitespace errors in the reviewed commits, or concrete disk-space-related shortcuts were found.
