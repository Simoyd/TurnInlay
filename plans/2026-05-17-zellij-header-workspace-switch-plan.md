# Zellij Header And Workspace Switch Plan

Date: 2026-05-17

## Scope

Plan the requested Zellij SampleHost chrome change without implementing it in this turn.

User request summary:

- Remove the outer circled header from the Zellij sample UI.
- Use the configured Zellij role/name, for example `Lead - Operator`, as the visible session title instead of `Workspace A / Operator`.
- Move the close `X` into the inner session title/action row after `Commands`.
- Remove redundant header `Start`; startup should use the existing centered start button shown when the control/session is off.
- Remove redundant `Reset`; users can close with `X` and start again, or use `/new`.
- Keep the workspace path under the title for now.
- Add workspace switching only while the session is off: place a workspace button beside the path on the left side, and hide that button once the session is running.
- Later, if other tools occupy the path line, collapse the path to a `workspace` bubble with a hover tooltip containing the full path.

## Product Boundary

- Treat this as `samples/OpenCodeAvalonia.ZellijSampleHost` shell/chrome work unless inspection finds a genuine reusable control/runtime gap.
- Do not create `samples/OpenCodeAvalonia.SampleOrchestration` or a shared sample orchestration layer.
- Do not change runtime sidecar policy, provider/account behavior, archive/reopen, retention, recovery, or final Zellij parity claims.
- Preserve the reusable `OpenCodeControl` public contract unless implementation inspection proves a narrow contract gap that must be separately planned.

## Proposed Implementation Shape

1. Inspect the Zellij SampleHost view/view-model paths that render the outer header, inner title row, command action, close action, workspace path, and off-state start control.
2. Remove or hide the outer header row from the sample shell, keeping any necessary state/bindings that are still used by the inner row.
3. Bind the inner title to the configured role display string (`Lead - Operator` style) instead of the workspace/operator placeholder string.
4. Keep the workspace path visually under the title.
5. Add a workspace-change affordance beside the path, visible only when the session/control is off.
6. Implement the workspace-change modal as sample-host UI. The modal should update the workspace selection/path before session startup, not during an active session.
7. Move the close action into the inner action row after `Commands`, with the workspace button remaining on the left path line rather than between `Commands` and `X` per the user's follow-up.
8. Remove the header `Start` and `Reset` affordances from the active chrome path.
9. Add or update focused Zellij SampleHost tests for title text, absence of the outer header controls, workspace button off/on visibility, and close action placement/availability if existing test infrastructure can observe it cleanly.

## Open Questions For Implementation Pass

- Confirm from code whether the configured Zellij role/name is already represented as a display string or must be projected from existing role/operator config fields.
- Confirm whether the current close action is session stop, pane close, or both; wire `X` to the intended existing close/session-off path without introducing destructive retention behavior.
- Confirm whether the modal should offer existing configured workspaces only or allow entering/browsing an arbitrary path. The current user wording says change the workspace, so default implementation should prefer existing configured workspace choices if present.

## Validation Plan

- Focused build for affected sample/test projects after implementation.
- Focused Zellij SampleHost tests covering changed chrome/state behavior.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` if product/shared code or test wiring changes, or if focused validation does not cover the binding/XAML risk.
- Manual screenshot/run smoke remains useful for final visual acceptance, but should be recorded as manual evidence only when the user/operator provides it.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create exclusive task worktree | Complete | Worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-zellij-header-plan` on branch `ai/zellij-header-plan` was created from `origin/dev`. |
| Capture requested UI behavior | Complete | This plan records the original screenshot-driven request and the follow-up change limiting workspace switching to the off state. |
| Define implementation sequence | Complete | `Proposed Implementation Shape` lists the intended code/test sequence for a later implementation pass. |
| Implement UI changes | Not started | User explicitly said not to implement in this turn. |
| Validate product/sample changes | Not applicable | No product/sample code was changed in this planning-only turn. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Workspace modal choice model | Avoid implementing the wrong workspace-change UX | Decide whether modal lists configured workspaces only, allows arbitrary path entry, or both | The screenshot/request specifies where/when the button appears, not the modal content model | Default later implementation to existing configured workspace choices if the code has them | Not yet confirmed | Open, non-blocking for planning | Ask/decide during implementation after inspecting existing config model. |
| Visual acceptance | Ensure the final chrome matches the intended screenshot correction | User/operator screenshot or manual smoke after implementation | Agent can run tests/builds but cannot guarantee subjective visual acceptance without rendered inspection/user review | Use focused UI tests plus request/record screenshot acceptance if needed | Not requested for planning-only turn | Deferred | Perform after implementation, not during this plan-only task. |

## Validation Evidence

- Passed: `git diff --check` returned no whitespace errors for tracked docs changes.
- Passed: anchored conflict-marker scan over Markdown returned no files.
- Reviewed: new plan content was read back after creation.
- Product/sample build and tests: not applicable because the user requested only worktree and plan creation, with no product/sample implementation changes.
