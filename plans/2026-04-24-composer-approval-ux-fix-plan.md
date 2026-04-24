# Composer Approval UX Fix Plan

## Problem
- The sample host can show both a modal approval dialog and an inline approval surface for the same pending runtime approval.
- The existing inline surface is a standalone amber card between transcript and composer, which makes approval feel separate from the blocked next operator input.
- Choosing `Allow once` can fail against upstream OpenCode because the runtime sends `message: null` in the permission reply body, while upstream expects `message` to be a string.

## Goal
- Make the built-in approval action live inside the composer/input area where the operator's next action belongs.
- Avoid sample-host approval popups by default while preserving host-bridge opt-in for hosts that explicitly want modal or external approval handling.
- Send upstream-compatible permission reply payloads for allow and reject decisions.

## Assumptions
- Pending approvals block normal prompt submission; the composer should present approve/reject actions instead of inviting a new prompt.
- `IOpenCodeHostBridge` remains useful for external-open handling and for host-driven approval/question flows when explicitly enabled.
- A blank approval message is acceptable for allow decisions and satisfies upstream's string requirement better than JSON `null`.

## Checklist
- status: completed
- owner: current task worktree `ai/fix-approval-ux`
- file scope: control XAML/view-model/control code, runtime approval reply body, tests, current contract docs
- deliverable: composer-contained approval UI, no default sample approval popup, valid permission reply JSON, updated validation
- verification: `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj`, `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj`, `dotnet build OpenCodeAvalonia.sln`, and `dotnet test OpenCodeAvalonia.sln` passed on 2026-04-24
- blocker: none currently
- done-when: approval requests show in the composer, host-dialog routing is opt-in, allow once posts a string `message`, tests pass, task branch is committed

## Implementation Plan
1. Add an explicit `RoutePendingRequestsToHostBridge` control property, defaulting false, so `HostBridge` continues to handle external opens but approvals/questions stay built-in unless a host opts into bridge-owned pending interactions.
2. Move `ApprovalCard` from the standalone pre-composer row into the composer panel and restyle it with composer/input colors rather than amber warning colors.
3. Hide the prompt text box while an approval is pending so the composer presents approve/reject as the active input.
4. Change permission replies to serialize `message` as `decision.Message ?? string.Empty`.
5. Update tests to cover composer-contained approval visibility, opt-in host bridge pending routing, and permission reply payload shape.
6. Update control contract/current-state docs to capture the new default approval behavior.
