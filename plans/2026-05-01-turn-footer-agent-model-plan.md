# Turn Footer Agent Model Plan

Date: 2026-05-01

## Status
- Status: implemented and committed locally on `ai/turn-footer-agent-model`; initial implementation commit `09393b62b05d`, with this plan-only correction recorded as follow-up handoff cleanup.
- Owner: current write-capable implementation lane.
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-turn-footer-agent-model`.
- Branch relation at correction start: `ahead 1, behind 6` relative to `origin/dev`; no push or merge has been requested.
- Deliverable: completed assistant turns show a compact muted footer with the message primary agent and normalized connector model variant string, including deterministic behavior through compaction and expanded archive detail.

## Parity Intake
- Upstream source of truth: upstream message metadata stores prompt `agent` and nested `model.providerID`/`model.modelID`/`model.variant`, and assistant metadata stores top-level `agent`, `providerID`, `modelID`, `variant`, `finish`, and timing fields. Upstream TUI renders final assistant footers only for terminal, non-tool-call assistant messages.
- Normalized OpenCodeAvalonia contract: reuse `OpenCodeMessageMetadata.Model`, `OpenCodeMessageMetadata.Agent`, `FinishReason`, `IsSummaryMessage`, and route-backed `OpenCodeTranscriptWorkBoundary.FinalOutputMessageId` without exposing raw upstream objects or adding public API.
- Capability/toggle gate: no new host-facing toggle; the footer is transcript presentation for metadata already present on messages. Synthetic `Working` and `Compacted` rows remain excluded by message shape and metadata rules.
- App/TUI code not copied: do not port upstream TUI components or timing UI. Use the existing control formatter grammar for provider/model/variant and the existing Avalonia transcript template.
- Tests proving delegation rather than porting: runtime parser tests for top-level assistant variant preservation; control rendering/projection tests for terminal assistant footer eligibility, missing fields, no footer on tool-call/intermediate/summary/synthetic rows, and expanded compaction/working detail behavior.

## Assumptions And Unknowns
- The existing connector run-target grammar is the display grammar to reuse: `provider/model` or `provider/model/variant`, with provider/model display names when available in capability model options and raw ids for per-message metadata.
- Per-message metadata is authoritative for historical turns. Current capability selections are not used for footer content because model/agent may change between turns.
- Terminal footer eligibility should accept normal final finish reasons such as `stop` and reject `tool-calls`, `tool_calls`, `unknown`, and blank/in-flight finishes unless the message is explicitly the final output of a complete work boundary.
- Synthetic original-prompt fallback rows are user-role and therefore excluded.

## Flat Done Ledger
| Item | Status | Evidence | Verification | Blocker |
| --- | --- | --- | --- | --- |
| Preserve assistant top-level variant in runtime parser metadata | Implemented and validated | `OpenCodeRuntimeSession.ParseModel` preserves top-level `variant`; `RuntimePreservesAssistantTopLevelVariantInMessageMetadata` added | Focused runtime test passed | None |
| Reuse connector model variant grammar for per-message footer text | Implemented and validated | `OpenCodeModelDisplayFormatter` is shared by run-target summary and turn footer text | Focused control tests passed | None |
| Render footer only on eligible completed assistant turns | Implemented and validated | View model footer eligibility plus `TurnFooterTextBlock` muted XAML row | Focused control tests passed | None |
| Exclude synthetic compaction/working rows while allowing expanded archived originals | Implemented and validated | Synthetic rows return no footer; nested original messages reuse normal render state | Focused compaction/working control tests passed | None |
| Update render fingerprints/cache invalidation for footer metadata | Implemented and validated | Fingerprint includes agent/model/variant/finish/final-output eligibility; refresh test updates same message id footer | Focused control test passed | None |
| Update durable docs | Implemented | `docs/reference/control-contract.md` and `docs/architecture/current-state.md` updated | Docs review complete | None |
| Validate | Implemented and validated | Build, focused tests, fast suite, and `Risk=ControlRichSurface` passed after sequential rerun | Commands recorded below | None |
| Commit locally without push | Implemented | Initial implementation commit `09393b62b05d`; follow-up plan-only correction committed separately | Workflow script/safe commit, final status reported in chat | None |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Verification Plan
- Focused runtime test for parsing assistant `providerID`, `modelID`, and top-level `variant` into `OpenCodeMessageMetadata.Model.Variant`.
- Focused control tests for footer rendering with agent/model/variant, model-only, agent-only, tool-call/intermediate exclusion, summary/synthetic exclusion, and expanded compaction/working archived original rendering.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` with at least a 600s timeout.
- Run relevant slow risk coverage if the final UI/layout diff touches broad transcript rendering risk beyond the compact footer template.

## Validation Result
- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~RuntimePreservesAssistantTopLevelVariantInMessageMetadata"` passed: 1 passed.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~CompletedAssistantTurnShowsAgentAndConnectorModelFooter|FullyQualifiedName~CompletedAssistantTurnFooterHandlesMissingFieldsAndExclusions|FullyQualifiedName~TranscriptCollapsesCompletedRuntimeWorkBoundaryToWorkingRow|FullyQualifiedName~TranscriptProjectsOverflowReplayCompactionBoundaryAsArchiveRow"` passed after sequential rerun: 4 passed.
- `dotnet build OpenCodeAvalonia.sln` initially failed only because it ran concurrently with targeted tests and hit `CS2012` file locks on test/runtime build outputs; after fixing the nullable warning and rerunning sequentially, `dotnet build OpenCodeAvalonia.sln` passed with 0 warnings and 0 errors.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed: Core 10, Runtime 100, SampleHost 15, Controls 156.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` passed: Controls 7; other projects reported no matching tests.
- Follow-up plan-only correction: product validation not rerun because no product, test, or contract code changed.
