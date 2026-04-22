# Control Contract

This document captures the planned host-facing contract for the reusable Avalonia control.

## Core Rule
Host apps should consume one black-box control plus a narrow session adapter. They should not need raw OpenCode runtime objects to embed the experience.

The session adapter may wrap a CLI client, agent runtime, local service, remote service, or other black-box implementation. The control contract should not assume one canonical ADE shell or business workflow above that adapter.

The public integration surface should stay small and evented. A custom ADE should be able to subscribe to control signals, provide inputs, and handle external actions without the control embedding editors, browsers, or viewers itself.

If upstream OpenCode code needs new integration seams, those seams should live at a generic runtime or session layer rather than inside Avalonia-specific code. The goal is to minimize fork diff and keep future non-Avalonia controls possible.

## Ownership Split

| Concern | Host | Control | Session or runtime adapter |
| --- | --- | --- | --- |
| ADE workflow shape | yes | no | no |
| Editor, browser, or viewer surface | yes | no | no |
| workspace identity | yes | no | consumes host value |
| shell layout and navigation | yes | no | no |
| persistence location and retention | yes | no | optional implementation |
| transcript rendering | no | yes | supplies normalized message updates |
| input draft, focus, scroll, selection | no | yes | no |
| run loop, streaming, cancellation | initiates through control or commands | surfaces state | yes |
| approvals and tool policy | yes | surfaces approval UI | requests and consumes decisions |
| URL and file open behavior | yes | raises request only | may propose request |

## Planned Control Inputs
- `Session`: the active host-provided session adapter for one conversation
- `HostBridge`: optional host callback surface for approvals, tool mediation, or host-specific actions
- `AllowUserInput`: enables or disables prompt entry
- `PlaceholderText`: prompt placeholder text
- `CompactMode`: denser layout for smaller host surfaces
- `HeaderContent`: optional host-supplied content above the transcript
- `FooterContent`: optional host-supplied content below the composer
- `DiagnosticsEnabled`: shows or hides diagnostics affordances
- `FeatureToggles`: optional host-controlled toggles for built-in secondary surfaces such as model picker, reasoning, compaction markers, markdown, diagnostics, and default message actions
- `StyleKeys` or equivalent style resources: host theming hooks for transcript, markdown, selectors, traces, compaction markers, and status surfaces

## Planned Control Methods And Commands
- `SubmitPromptAsync(string text)`
- `SetDraftText(string text)`
- `AppendDraftText(string text)`
- `CancelCurrentRunAsync()`
- `RetryLastTurnAsync()`
- `FocusComposer()`
- `ClearTranscript()` only if the active session abstraction explicitly supports clearing
- `SetModelAsync(OpenCodeModelSelection selection)` only when the session exposes model-selection capability
- `SetVariantAsync(string? variant)` only when the session exposes variant capability
- `ExpandCompactedRangeAsync(...)` only if the host or adapter supports archived transcript recall

## Planned Control Events And Signals
- `PromptSubmitted`
- `CancelRequested`
- `SessionStateChanged`
- `MessageInvoked`
- `ApprovalRequested`
- `ExternalOpenRequested`
- `ErrorRaised`
- `ModelSelectionRequested`
- `VariantSelectionRequested`
- `CompactionInvoked`
- `TranscriptVirtualizationStateChanged` only if surfaced as diagnostics rather than purely internal behavior

The exact Avalonia shape is not locked yet. These may surface as CLR events, commands, callbacks, or observable state, but the public contract should support host subscription to these signals.

## Planned Control Outputs
- normalized transcript messages
- session state
- busy and cancelability state
- current status text
- pending approval state
- current tool activity
- last error surface
- external open requests for URLs or files that the host or sample can delegate to the operating system
- current model and variant metadata
- optional reasoning or thinking state and optional compacted-history markers
- capability metadata so the host can decide whether to use built-in surfaces or external ones

## Planned Session State Model
- `Uninitialized`
- `Initializing`
- `Ready`
- `Running`
- `WaitingForTool`
- `WaitingForApproval`
- `Cancelling`
- `Faulted`
- `Disposed`

## Planned Capability Surface

The control should be capability-driven rather than assumption-driven. If a session does not expose a capability, the built-in UI for that capability should disappear or stay read-only.

Likely capability groups:
- model and variant selection
- markdown rendering
- reasoning or thinking visibility
- compaction markers and archived-history recall
- approval handling
- diagnostics visibility
- message actions such as copy, retry, or external open

Illustrative direction:

```csharp
public interface IOpenCodeSessionCapabilities
{
    bool SupportsModelSelection { get; }
    bool SupportsVariantSelection { get; }
    bool SupportsReasoning { get; }
    bool SupportsCompactionMarkers { get; }
    bool SupportsArchivedHistoryRecall { get; }

    IReadOnlyList<OpenCodeModelOption> AvailableModels { get; }
    OpenCodeModelSelection? CurrentModel { get; }
    IReadOnlyList<string> AvailableVariants { get; }
    string? CurrentVariant { get; }
}
```

## Recommended Interface Direction

The adapter is the seam. The control should not know whether the backing implementation is a CLI client, a direct agent runtime, a local process, or a remote orchestrator.

When the runtime wants a URL or file opened, it should request that through the host boundary rather than expecting an embedded browser or file viewer.

When changes are needed inside upstream OpenCode code, prefer generic session, event, and request hooks over Avalonia-specific APIs or broad refactors. Investigate existing upstream hooks first, especially around the beta ADE client path, before designing new ones.

The first adapter should also normalize upstream session events into richer control-facing concepts for:
- text and markdown message content
- reasoning and thinking content
- compaction events and compacted transcript boundaries
- model and variant metadata
- approval and question states

```csharp
public interface IOpenCodeSession : IAsyncDisposable
{
    string SessionId { get; }
    OpenCodeSessionState State { get; }
    IReadOnlyList<OpenCodeMessage> Messages { get; }

    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task SubmitAsync(string text, CancellationToken cancellationToken = default);
    Task CancelAsync(CancellationToken cancellationToken = default);

    event EventHandler<OpenCodeSessionChangedEventArgs> Changed;
}

public interface IOpenCodeHostBridge
{
    Task<OpenCodeApprovalDecision> RequestApprovalAsync(OpenCodeApprovalRequest request, CancellationToken cancellationToken = default);
    Task<OpenCodeToolDecision> HandleToolRequestAsync(OpenCodeToolRequest request, CancellationToken cancellationToken = default);
    Task OpenExternalAsync(OpenCodeExternalOpenRequest request, CancellationToken cancellationToken = default);
}
```

## Rendering Expectations
The first control slice should render:

- transcript messages for user, assistant, system, and tool-status entries
- prompt composer
- submit and stop actions
- explicit busy or status indicator
- inline approval card when the session requests one
- friendly error surface with retry path

The full intended control should also support, when capabilities exist:

- markdown rendering with code-block copy affordances
- model and variant display or selection
- optional reasoning or thinking display
- visible compaction boundaries and summarized-history markers
- configurable diagnostics and message actions

It should not render:

- an embedded code editor
- an embedded browser
- a general file viewer pane

## Performance And Memory Requirements
- The transcript must be virtualized or otherwise bounded so long sessions do not realize the full visual tree at once.
- Markdown parsing should be incremental or cached per message revision rather than reparsing the whole transcript on every delta.
- Streaming updates should mostly touch the active tail message, not force full transcript rerenders.
- Compacted transcript ranges should render as lightweight markers or summary cards rather than retaining unlimited expanded history in memory.
- Reasoning or thinking surfaces should be collapsible and, by default, should not force heavy layout when hidden.
- The control should be able to evict rich render artifacts for older or compacted content without losing host-owned persistence.

## Built-In Surfaces And Host Overrides
- Built-ins such as model selector, markdown renderer, reasoning display, compaction marker UI, diagnostics chips, and message actions should exist in the control.
- Each built-in should be individually disableable.
- Hosts should be able to replace those built-ins with external UI while still driving the same underlying session methods and signals.
- Styling should use normal Avalonia theming primitives rather than requiring hosts to fork the control template just to restyle common surfaces.

## First Slice Exclusions
Defer these until the basic boundary is proven:

- canonical ADE shell abstractions such as pane managers, project explorers, or company-specific workflow surfaces
- embedded code editing, web browsing, or general file viewing surfaces
- multi-session management inside the control
- docked IDE shell behavior
- provider-specific settings UI inside the control
- persistent storage owned by the control itself
- plugin architecture or general extension marketplace concepts
- broad multimodal attachment workflows
- every optional rich built-in at once; phase them behind the same capability and override model

## Acceptance Bar For V1
- a host can embed the control without adopting a full OpenCode app shell
- a host can wrap the control around its own subjective ADE workflow without adopting the sample engine
- a host can subscribe to control signals and drive inputs programmatically for later custom ADE hookup
- URLs and file-open actions can be delegated outward instead of requiring embedded viewers
- any upstream OpenCode runtime changes are narrow, additive, and generic enough to preserve mergeability and future non-Avalonia reuse
- the control contract already leaves room for richer optional capabilities such as model selection, markdown, reasoning, and compaction without forcing hosts to use the built-in UI for them
- the host passes one session adapter and receives stable state back
- transcript updates stream live
- cancellation works cleanly
- the control can unload and rebind to a different session without leaking host assumptions
