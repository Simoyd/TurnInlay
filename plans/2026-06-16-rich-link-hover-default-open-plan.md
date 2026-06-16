# Rich Link Hover Tooltip And Default File Open Plan

## Status

- Phase: follow-up implemented
- Last updated: 2026-06-16
- Current confidence: high after follow-up implementation, focused validation, and unrelated fast-suite failure rerun proof
- Next action: separate review/commit handoff lane; this lane intentionally leaves changes uncommitted per request

## Goal

Fix Markdown link interaction in `OpenCodeControl` so link disclosure belongs to the actual link span and Ctrl/Cmd-clicking a relative file link like `Assets/Scripts/GameObjectBridge/OrbitalMissionRuntimeBridge.Presentation.cs:552` opens the file through the control-owned default OS/app route.

## Scope

- `SelectableRichProseText` visual tooltip behavior for rendered rich Markdown links.
- Default-only external open handling in `OpenCodeControl` / `OpenCodeDefaultExternalOpenLauncher` for safe file targets.
- Relative file target resolution against the control's effective workspace.
- Conservative parsing of `:line` / `:line:column` suffixes for file default-open targets.
- Conservative parsing of local-file line fragments such as `#L3`, `#L3C4`, and `#L3-L10` for file default-open targets.
- DebugHost's unspecialized external-open bridge fallback should use the same control-owned/default-open normalization instead of raw `Process.Start` target handling.
- Controls tests and reference docs that currently describe/assert whole-owner target-list tooltips.

## Out Of Scope

- Editor-specific line navigation. Default OS/app open only needs the file path.
- SampleHost-specific workaround or new sample orchestration.
- Embedded editor/browser/file viewer behavior.
- Changing host override precedence for reusable control hosts: `ExternalOpenRequested` subscribers and `HostBridge` still own handling before control fallback. DebugHost's sample-local bridge fallback is narrowed to the shared control default opener only when no explicit DebugHost external-open override handles the request.
- New visible chrome, icons, rows, or per-link buttons.
- Managed WSL file default-open enablement; existing file suppression remains unless separately promoted.

## Authority Inputs

- User request: tooltip only on actual link hover; Ctrl-click relative file links with `:line` suffixes should shell-open the file; control should own this default behavior.
- `AGENTS.md`: product boundary is reusable control/runtime/contracts under `src/`; hosts own shells, but control owns presentation/interactions for an active session.
- `docs/reference/control-contract.md`: external opens are notified to hosts; default open happens only when no host bridge/event subscriber is wired.
- Follow-up user request: strip local-file line fragments such as `#L3` for Windows/local path default opens, and make DebugHost use the same control-owned/default-open normalization when it is not doing special host handling.
- Current code evidence:
  - Whole-owner tooltip currently set in `src/OpenCodeAvalonia.Controls/SelectableRichProseText.cs` `UpdateLinkDisclosure`.
  - Link hit-testing and Ctrl/Cmd-click activation already exist in `SelectableRichProseText`.
  - Host/event/bridge/default-open precedence lives in `OpenCodeControl.Transcript.cs`.
  - Default shell opener is `OpenCodeDefaultExternalOpenLauncher`.
  - `OpenCodeExternalOpenRequest` metadata is flat and host-facing.

## Current Plan

1. **Tooltip behavior**
   - Remove visual whole-owner tooltip assignment for link-bearing rich prose.
   - On pointer hover/move, use the existing actual-link hit test to set a short tooltip only while over the link span.
   - Tooltip text: `Ctrl-click opens this link` or `Cmd-click opens this link` on macOS.
   - Clear and explicitly close the tooltip on non-link text, source/visual gaps, blank rows, and pointer exit.
   - Keep context menu actions (`Open link`, `Copy link target`, `Copy link text`) as target disclosure/copy fallback.
   - Keep a generic automation/help-text path for accessibility without reintroducing a visual whole-message tooltip.

2. **Default file open behavior**
   - Preserve raw `OpenCodeExternalOpenRequest.Target` and metadata for `ExternalOpenRequested` and `HostBridge`.
   - Only after there is no `ExternalOpenRequested` subscriber and no `HostBridge`, derive a default-open candidate.
   - For file-kind targets only, conservatively strip a trailing positive numeric `:line` or `:line:column` suffix.
   - Do not strip URL ports or Windows drive prefixes; URLs keep current behavior.
   - Resolve safe relative file targets against the effective workspace: `RuntimeConfiguration?.WorkspacePath` first, then `WorkspacePath`.
   - Shell-open the resolved candidate via `ProcessStartInfo { UseShellExecute = true }`; do not route through command strings.
   - Run the existing safety gate on the resolved candidate and continue rejecting CR/LF/NUL, leading angle-bracket pseudo-targets, unsupported absolute schemes, and unsafe source surfaces.

3. **Docs/tests**
   - Update docs that currently state Markdown targets are disclosed in tooltip/help text.
   - Update tests that assert the old owner tooltip contains accepted targets.
   - Add focused tests for hover-only tooltip and default file target normalization/resolution.

## Defaults And Decisions Made

- Human decisions required before implementation: none.
- Default behavior remains host-first: any `ExternalOpenRequested` subscriber suppresses default open; a `HostBridge` handles the request before default open.
- Default path normalization is default-open-only; hosts receive the original target, including line/column suffix.
- Local-file line fragment stripping is default-open-only; raw host/event requests preserve the original target and `DisplayContext`.
- Managed WSL file target default-open suppression remains in place.
- Relative resolution uses the control's effective workspace because the control already owns that context for built-in runtime/default behavior.
- The line suffix is parsed only to make default OS open find the file; no line jump is claimed.
- DebugHost's explicit `openExternalAsync` hook remains raw/special host handling; the no-special-handler fallback delegates to the same Controls default-open helper with captured opener tests instead of launching GUI apps.

## UI Affordance Precedent Brief

- External precedent: editor-like surfaces commonly use Ctrl/Cmd-click as an activation affordance for links/navigation; platform tooltip guidance favors concise hover/focus help; WCAG hover-content guidance requires predictable, dismissible, non-essential hover help.
- Local constraints: link text is already blue/underlined and selectable; message-level context menu must remain on non-link text; existing link context menu provides open/copy target actions; no new chrome, icons, layout rows, or control slots should be added.
- Recommendation: show a short modifier tooltip only over the actual link span; keep target disclosure in context menu/copy target, not a whole-message target-list tooltip.
- Rejected alternatives: owner-wide tooltip, accepted-targets list tooltip, inline link buttons, icons/chips, custom popup/flyout, or new row/chrome.
- Accessibility: preserve a generic automation help path and non-pointer context-menu/copy paths; do not make hover the only way to discover/open/copy links.
- Validation: targeted headless/control tests for hover vs non-hover behavior are sufficient; manual visual validation is not required unless implementation adds visible chrome/layout changes.

## Synthesized Review Findings

- All four reviewers agreed the implementation belongs in the reusable control/default-open path, not in SampleHost.
- All reviewers warned not to mutate the host-facing request before event/bridge routing.
- The most important regression risk is confusing default-only normalization with host override semantics.
- Current DebugHost always uses a `HostBridge`, so default-open fallback will not run there unless DebugHost changes; that is expected and not part of this scope.
- If an input is plain text that only looks like a path rather than an actual Markdown link destination, making it clickable is additional scope and not part of this fix.

## Human Decisions

None.

## Gaps, Concerns, And Blockers

- No true implementation blocker found.
- Manual desktop visual validation is not claimed by this plan and is not required for the no-new-chrome change.
- Exact platform shell behavior is not proven by planning; implementation validation should use captured default-open calls rather than launching GUI apps.

## Acceptance Criteria

- Hovering non-link text in a rich Markdown message with links shows no visual tooltip.
- Hovering the actual link text shows only the short Ctrl/Cmd-click tooltip.
- Leaving the link or moving over source/visual gaps closes/clears the tooltip.
- Existing right-click link menu and Ctrl/Cmd-click activation still work only on actual link spans.
- Ctrl/Cmd-clicking a Markdown file link `relative/path.cs:552` default-opens `workspace/relative/path.cs` when no event subscriber/host bridge is present.
- Ctrl/Cmd-clicking `relative/path.cs:552:17` default-opens `workspace/relative/path.cs`.
- Ctrl/Cmd-clicking or otherwise default-opening a file target like `C:\Users\operator\source\repos\chat\AGENTS.md#L3` opens `C:\Users\operator\source\repos\chat\AGENTS.md` only.
- Common bounded local-file line fragments `#L3C4` and `#L3-L10` are stripped for default file opens; arbitrary HTTP/HTTPS URL fragments are not stripped by the file default-open normalizer.
- Host event subscribers and `HostBridge` still receive the original target with suffix and suppress default open.
- DebugHost's unspecialized bridge fallback uses the shared Controls default-open normalization; explicit DebugHost external-open overrides still receive raw requests.
- Managed WSL file requests remain default-open suppressed.
- URL links and unsafe target rejection behavior remain unchanged.

## Validation Strategy

- Add/update targeted Controls tests around `SelectableRichProseText` hover tooltip behavior.
- Add/update targeted Controls tests around `OpenExternalRequestAsync` / default opener capture for relative file suffix parsing and workspace resolution.
- Add regression tests preserving host event/bridge raw target behavior.
- Add regression tests preserving Managed WSL file suppression and URL behavior.
- Add follow-up tests for Windows path `#L3` normalization, local-file fragment variants, DebugHost default fallback normalization, and DebugHost managed WSL suppression.
- Later implementation validation should run focused tests first, then `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` from the implementation task worktree.
- Do not agent-launch GUI apps for validation; captured default-open delegates are the proof path.

## Manual Blocker And Bypass Ledger

- Manual visual validation: not required for this no-new-chrome/no-layout implementation; if requested later, record operator evidence separately.
- External default-app behavior: not live-launched by agents; validate by captured request/candidate values.
- Provider/accounts/credentials: not applicable.
- Sidecar artifacts: not applicable.
- Bypasses accepted: none.

## Implementation Handoff

- Primary files to inspect/edit:
  - `src/OpenCodeAvalonia.Controls/SelectableRichProseText.cs`
  - `src/OpenCodeAvalonia.Controls/OpenCodeControl.Transcript.cs`
  - `src/OpenCodeAvalonia.Controls/OpenCodeDefaultExternalOpenLauncher.cs`
  - `docs/reference/control-contract.md`
  - `docs/reference/transcript-projection.md`
  - `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.SelectableTextBlockCharacterization.cs`
  - `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptRendering.cs`
- Keep implementation local and boring; do not add new public API unless necessary.
- If a public contract wording changes, document it as a preview repo-owned behavior update rather than preserving old accepted-target tooltip text.

## Lifecycle Ledger

- 2026-06-16: User reported whole-message link tooltip and failed Ctrl-click for `relative/path.cs:line` targets.
- 2026-06-16: Initial read-only inspection identified whole-owner tooltip and unnormalized file target default-open behavior.
- 2026-06-16: Four read-only max-confidence lanes reviewed architecture, target parsing/security, UI/accessibility precedent, and validation strategy.
- 2026-06-16: Synthesized plan recorded; ready for a separate implementation prompt.
- 2026-06-16: Implemented hover-only rich-link tooltips, default-only file target suffix stripping/workspace resolution, docs updates, and Controls tests.
- 2026-06-16: Validation passed for focused Controls tests covering rich tooltip/default-open behavior (`17/17`) and broader Controls `Risk=ControlRichSurface|Risk=TranscriptRendering` tests (`106/106`). `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` failed on unrelated `OpenCodeRuntimeSessionSharedSidecarTests.GlobalEventFanoutUsesAuthoritativeSessionIdFallbackForSameSessionDirectoryMismatch` in the Runtime project; that exact test passed when rerun alone, and all Controls/DebugHost/Zellij/LspBroker/Core fast tests in the aggregate passed.
- 2026-06-16: Follow-up implementation stripped bounded local-file line fragments for default file opens, routed DebugHost's no-special-handler fallback through the shared Controls default-open helper, added Controls/DebugHost regression coverage, and updated reference/current-state docs. Focused Controls external-open tests passed (`12/12`) and focused DebugHost bridge tests passed (`4/4`). The first repo fast-suite run passed (`1462/1462`); after a constructor cleanup, the rerun of `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` failed only on the same previously observed unrelated Runtime test, while all Controls/DebugHost/Zellij/LspBroker/Core fast tests passed and that exact Runtime test passed when rerun alone (`1/1`). Changes are intentionally uncommitted for the separate handoff lane.
