namespace TurnInlay.Core;

public enum TurnInlayBackgroundActivityKind { Shell, Subagent, Image, Video, CodeMode }
public enum TurnInlayBackgroundActivityState { Running, WaitingForApproval, WaitingForQuestion, Settled }
public enum TurnInlayBackgroundOutcome { Completed, Error, Cancelled, Compacted }

public sealed record TurnInlayBackgroundResult(
    TurnInlayBackgroundActivityKind Kind,
    string? Description,
    TurnInlayBackgroundOutcome Outcome,
    TurnInlaySessionReference? ChildSession = null);

// Activity is independent of the parent's transcript window and execution/thinking state.
public sealed record TurnInlayBackgroundActivity(
    string Id,
    TurnInlayBackgroundActivityKind Kind,
    string? Title,
    TurnInlayBackgroundActivityState State,
    DateTimeOffset? StartedAt,
    TurnInlaySessionReference? ChildSession = null)
{
    public TurnInlaySessionBoundTaskKey? TaskKey { get; init; }
    public string? CompletionMessageId { get; init; }
    public TurnInlayBackgroundOutcome? Outcome { get; init; }
    public bool CanReadShellOutput => ShellReadIdentity is not null;
    internal object? ShellReadIdentity { get; init; }
}

// Cursor and Size are native byte offsets, not string character offsets. Truncated is
// the native loss flag; Cursor < Size means another explicitly requested page exists.
// Decode the raw bytes incrementally across pages; a UTF-8 scalar may span pages.
public sealed record TurnInlayBackgroundShellOutputPage(ReadOnlyMemory<byte> Output, long Cursor, long Size, bool Truncated)
{
    // Demand-read with the first page from the same exact shell/location, not its display title.
    public string? Command { get; init; }
}

public interface ITurnInlayBackgroundActivitySession
{
    // Outstanding work/notifications, independent of the transcript window. A settled
    // activity remains here until its result is admitted; this is not a history ledger.
    IReadOnlyList<TurnInlayBackgroundActivity> BackgroundActivities { get; }

    // Demand-driven only. Pass an activity from this session, retain its identity while
    // paging, and stop at the first page's Size for a bounded snapshot of a running shell.
    // Missing historical launch location makes CanReadShellOutput false; no directory is guessed.
    Task<TurnInlayBackgroundShellOutputPage> ReadBackgroundShellOutputAsync(
        TurnInlayBackgroundActivity activity, long cursor, int limit, CancellationToken cancellationToken = default);
}
