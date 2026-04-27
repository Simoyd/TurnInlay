# Sample Host Compaction Test Control Plan

Date: 2026-04-26

## Goal
Add a sample-host-only way to exercise the reusable control's compaction-collapse UI without sending a massive token payload to a real model.

## Context
- The reusable control already renders deterministic compaction-collapse facts from `IOpenCodeTranscriptWorkBoundarySession`.
- Real upstream automatic compaction is runtime/model-token dependent and expensive to force by adding giant prompt content.
- The sample host is an acceptable debug container for proof controls, as long as it does not become product architecture authority or add a host tool-control seam.

## Decision
Implement a fake compaction fixture in `samples/OpenCodeAvalonia.SampleHost` that binds a host-provided `IOpenCodeSession` instead of using the built-in runtime path.

The fixture will:
- accept a fake context token count from a top-level sample-host text box
- expose a current fake model with a fixed context window so the control's context-size text can show the requested size and percentage
- build deterministic prompt, hidden work, automatic compaction marker, summary, synthetic continuation, and final-output messages
- expose `OpenCodeTranscriptWorkBoundary` and `OpenCodeTranscriptCompactionCollapse` facts so the control projects `Working` and `Compacted - <summary preview>` rows
- state in the visible transcript that the content is for testing automatic compaction and no model call was made

## Non-Goals
- Do not change the product `OpenCodeControl` public contract.
- Do not infer compaction collapse from static transcript shape.
- Do not send a large prompt to OpenCode or any provider.
- Do not claim this proves upstream runtime automatic compaction thresholds.

## Implementation Checklist
- Add sample-host UI fields for fake context tokens and fixture loading.
- Add a sample-only fake compaction session implementing `IOpenCodeSession` plus `IOpenCodeTranscriptWorkBoundarySession`.
- Reset any active control instance before binding the fake host session, and restore normal input when returning to the built-in runtime path.
- Add sample-host headless tests proving the fixture binds without runtime startup and carries the requested fake token count plus compaction-collapse facts.
- Update durable docs for the new sample-host debug capability.

## Validation
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~OpenCodeAvalonia.SampleHost.Tests"`
- Mixed then recovered: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed sample-host, controls, and core fast tests, but one unrelated runtime streaming test timed out.
- Passed on exact rerun: `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.MessagePartUpdatesDoNotReplaceAccumulatedStreamingTextWithFragments"`
- Passed on aggregate rerun: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`

## Outcome
- Implemented in the sample host only.
- No product control contract change was required.
- The fixture tests the compaction-collapse UI and context-size display without provider token spend; it does not prove the upstream runtime's true automatic compaction threshold.
