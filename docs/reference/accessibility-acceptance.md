# Accessibility Acceptance

This note defines the current acceptance bar for the reusable control before public release claims strengthen.

Current policy: accessibility remains a repo value, and obvious accessibility affordances should be included when UI is touched. Formal accessibility validation and acceptance evidence are deferred until after first RC unless a later plan explicitly opts in. See `docs/decisions/2026-04-28-accessibility-post-rc-validation-policy.md`.

## Scope
- Applies to `AgentSessionView` and sample-host proof surfaces that embed it.
- Focuses on the single active-session operator surface, not host-owned shell chrome.
- Complements automated tests; it does not replace manual assistive-technology checks.

## Automated Criteria
- Primary interactive controls expose stable, non-empty automation names: composer input, send/stop, approvals/questions, command palette, model/agent/run-target controls, the read-only task-progress disclosure panel, transcript disclosure rows, copy/open actions, diagnostics, and startup/reset surfaces.
- Keyboard-only operation can reach and use composer submit, cancellation, approvals/questions, command palette, suggestion navigation, the task-progress disclosure panel, transcript disclosure toggles, and message/tool copy/open affordances without relying on hover-only UI.
- Pending approval and question states make normal composer entry unavailable and expose named decision actions.
- Transcript disclosure controls preserve focusable/toggleable behavior for reasoning, tool details, `Working`, generated-context rows, and expandable `Compacted - <summary preview>` region rows.
- Known-tool and Task rows retain exactly one disclosure Button. Its automation name joins the bounded body with the complete literal status and expanded/collapsed state; help text describes the existing Enter/Space toggle and optional bounded Task secondary line without exposing raw child content. Task indicators are passive, raw-automation-only, nonfocusable, and not a second action or assistive owner.
- A canonical unqualified Pending Task uses `~ Delegating…`, suppresses untrusted title/agent/description/activity content, and forces literal `Pending` in automation, tooltip/help, and expanded status. Successfully qualified exact Task rows use distinct `~`, rotating arc, `✓`, and error-colored `✕` visuals while their title alone trims; those parent Buttons likewise retain literal `Pending`, `Running`, `Completed`, or `Error`. Unqualified non-Pending Task rows and non-Task tools retain a complete non-trimming literal status while the body trims. Same-key Pending-placeholder-to-qualified and Running-to-terminal replacement restores expansion and focus only when the original disclosure still owned focus; newer refresh, row removal/key change, or operator focus movement aborts restoration.
- Diagnostics remain reachable by keyboard/focus and do not become the only way to access required operator actions.

## Manual Checklist
- Windows Narrator or NVDA can identify the composer, major toolbar controls, pending approval/question actions, command palette rows, and transcript disclosure rows.
- macOS VoiceOver and Linux AT-SPI/Orca checks are required before claiming equivalent platform accessibility quality.
- Focus order follows the visible operator flow: status/toolbar, transcript actions as encountered, composer/decision controls, and debug diagnostics last.
- Color contrast and text sizing remain readable in long-session transcript, tool-detail, generated-context, approval/question, and diagnostics surfaces.
- No required action is hover-only; pointer hover can reveal convenience UI, but keyboard/touch alternatives must remain present.

## Current Status
- Deterministic Controls tests cover the safe unqualified Pending placeholder, qualified and generic status presentation, keyboard-compatible disclosure retention, Pending-to-Running-to-terminal animation-state replacement, expansion refresh focus restoration, and no-steal behavior. The sanitized `control-tool-projection` headless target covers normal/narrow generic literal status, both Pending paths, and qualified Task indicator geometry, but it does not prove animation smoothness or provide assistive-technology certification.
- The control already includes many automation names and keyboard affordances, but this acceptance matrix is new and not yet fully automated.
- Screen-reader announcement quality remains a manual validation gap.
- Formal Windows accessibility validation is intentionally post-RC work, not a blocker for the current post-route/reduction plan.
- First-RC accessibility claims should be limited to the platform and current-RID runtime path actually validated. Current-RID runtime readiness does not imply equivalent screen-reader or keyboard quality across unvalidated operating systems.
- Accessibility should be reported as incomplete for public release until the automated checks and manual platform checklist are executed and recorded.

## Evidence To Record
| Area | Current evidence state | Required evidence before stronger claim |
| --- | --- | --- |
| Automation names | partial automated coverage in control/sample tests | exact test names or traits covering primary controls and transcript affordances |
| Keyboard operation | partial automated and implementation coverage | focused keyboard traversal/action tests plus manual smoke notes |
| Windows screen reader | not yet recorded | Narrator or NVDA result with date, commit, platform, and runtime path |
| macOS VoiceOver | not yet recorded | VoiceOver result before any equivalent macOS accessibility claim |
| Linux AT-SPI/Orca | not yet recorded | Orca/AT-SPI result before any equivalent Linux accessibility claim |
| Color/text readability | not yet recorded as release evidence | manual review notes for long transcript, tool detail, generated context, approval/question, and diagnostics surfaces |
