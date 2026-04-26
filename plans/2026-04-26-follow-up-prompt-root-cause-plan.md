# Follow-Up Prompt Root Cause Plan

Date: 2026-04-26

## Scope
- Diagnose why the sample host accepts follow-up prompts after a successful first response but no assistant reply appears.
- Keep the fix inside the OpenCodeAvalonia runtime adapter unless current evidence proves a control or sample-host bug.
- Preserve the control-first boundary and continue using upstream OpenCode server routes instead of copying app/TUI code.

## Findings
- The control submit path did accept the follow-up prompts; the sample log showed `PromptSubmitted` after the session had returned to `Ready`.
- Upstream OpenCode's app sends prompt IDs through `Identifier.ascending("message")`, which produces lexicographically time-sortable `msg_` identifiers.
- Upstream OpenCode's session loop compares message IDs to decide whether the latest assistant output is newer than the latest user message.
- OpenCodeAvalonia generated prompt IDs as `msg_` plus a random GUID. That passed upstream's prefix validation but did not preserve lexical chronology, so follow-up turns could be treated as already answered and the upstream loop could exit without producing a reply.

## Implementation
- Replace random GUID prompt message IDs with upstream-compatible ascending `msg_` IDs: 12 lowercase hex time/counter characters plus 14 base62 random characters.
- Keep the generator runtime-local and internal to avoid adding public contract surface.
- Add runtime tests proving the generated IDs match upstream shape and sort ascending across consecutive prompt submissions.

## Assumptions And Unknowns
- The screenshot is from the built-in black-box runtime path using `/session/{id}/prompt_async`.
- The upstream ID ordering dependency is intentional current OpenCode behavior; OpenCodeAvalonia should match it rather than ask hosts to work around it.
- A separate UI polish may still be useful later to raise a state event immediately when a prompt is accepted, but it is not the root cause of the missing assistant reply.

## Verification
- Passed: `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~RuntimePromptMessageIdsMatchUpstreamAscendingIdentifierShape|FullyQualifiedName~FirstPromptCreatesSessionAndUsesPromptAsyncRoute|FullyQualifiedName~RuntimeWorkBoundaryDoesNotCaptureAssistantOutputAfterNextSubmittedPrompt"`
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
