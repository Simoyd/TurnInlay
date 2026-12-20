using System.Collections.ObjectModel;
using System.Text;
using TurnInlay.Core;

namespace TurnInlay.Controls;

internal sealed class TurnInlayBackgroundActivityViewItem(TurnInlayBackgroundActivity activity) : ViewModelBase
{
    private bool _isExpanded;
    private string _output = string.Empty;
    private string _readStatus = string.Empty;
    private string _command = string.Empty;
    public TurnInlayBackgroundActivity Activity { get; internal set; } = activity;
    internal CancellationTokenSource? ReadCancellation { get; set; }
    public bool IsExpanded { get => _isExpanded; internal set { if (SetField(ref _isExpanded, value)) { OnPropertyChanged(nameof(ToggleGlyph)); OnPropertyChanged(nameof(AutomationName)); } } }
    public string Output { get => _output; internal set => SetField(ref _output, value); }
    public string ReadStatus { get => _readStatus; internal set => SetField(ref _readStatus, value); }
    public string Command { get => _command; internal set => SetField(ref _command, value); }
    public bool IsShell => Activity.Kind == TurnInlayBackgroundActivityKind.Shell;
    public TurnInlaySessionReference? ChildSession { get; internal set; }
    public bool CanNavigate => ChildSession is not null;
    public bool IsPassive => !IsShell && !CanNavigate;
    public string ToggleGlyph => IsExpanded ? "-" : "+";
    public string Title => Activity.Title ?? Activity.Kind.ToString();
    public string DisplayText => $"{Activity.Kind} — {TurnInlayToolPresentation.BoundText(Title, TurnInlayToolPresentation.MaxBodyTextElements)} — {Activity.State switch
    {
        TurnInlayBackgroundActivityState.WaitingForApproval => "Waiting for approval",
        TurnInlayBackgroundActivityState.WaitingForQuestion => "Waiting for answer",
        _ => "Running",
    }}";
    public string AutomationName => IsShell ? $"{DisplayText}; {(IsExpanded ? "expanded" : "collapsed")}" : DisplayText;
    public string AutomationHelpText => IsShell ? "Press Enter or Space to show or hide the recorded shell command and an output snapshot. Collapse and reopen to read a new snapshot."
        : CanNavigate ? "Open the child session in the host." : "Background activity; no child navigation is available.";
    internal void NotifyActivityChanged()
    {
        foreach (var name in new[] { nameof(DisplayText), nameof(Title), nameof(AutomationName), nameof(AutomationHelpText), nameof(ChildSession), nameof(CanNavigate), nameof(IsPassive) })
            OnPropertyChanged(name);
    }
}

internal static class TurnInlayBackgroundActivityPresentation
{
    // Native Shell.output's default I/O chunk, in bytes; never a total-output cap.
    private const int OutputPageBytes = 65536;

    internal static string FormatOutcome(TurnInlayBackgroundOutcome outcome) => outcome switch
    {
        TurnInlayBackgroundOutcome.Completed => "Completed",
        TurnInlayBackgroundOutcome.Error => "Failed",
        TurnInlayBackgroundOutcome.Cancelled => "Cancelled",
        TurnInlayBackgroundOutcome.Compacted => "Compacted — unfinished",
        _ => outcome.ToString(),
    };

    // UI thread required. Keep row identity (and focus) stable without retaining bodies
    // for collapsed/removed rows. Runtime activity instances are never reconstructed.
    internal static void Sync(ObservableCollection<TurnInlayBackgroundActivityViewItem> rows,
        ITurnInlaySession session, IReadOnlyList<TurnInlaySessionBoundTask> tasks, bool showChildren)
    {
        var activities = (session as ITurnInlayBackgroundActivitySession)?.BackgroundActivities
            .Where(activity => activity.State != TurnInlayBackgroundActivityState.Settled).ToArray() ?? [];
        for (var index = rows.Count - 1; index >= 0; index--)
        {
            if (!activities.Any(activity => SameOwner(rows[index].Activity, activity)))
            {
                Collapse(rows[index]);
                rows.RemoveAt(index);
            }
        }
        for (var index = 0; index < activities.Length; index++)
        {
            var activity = activities[index];
            var row = rows.FirstOrDefault(row => SameOwner(row.Activity, activity));
            if (row is null) { row = new(activity); rows.Insert(index, row); }
            else if (rows.IndexOf(row) != index) rows.Move(rows.IndexOf(row), index);
            row.Activity = activity;
            var matches = tasks.Where(task => task.TaskKey == activity.TaskKey && task.CanNavigate
                && task.ChildSession.SessionId == activity.ChildSession?.SessionId).ToArray();
            row.ChildSession = showChildren && matches.Length == 1 ? matches[0].ChildSession : null;
            row.NotifyActivityChanged();
        }
    }

    private static bool SameOwner(TurnInlayBackgroundActivity left, TurnInlayBackgroundActivity right) =>
        left.Id == right.Id && left.Kind == right.Kind && left.StartedAt == right.StartedAt
        && left.TaskKey == right.TaskKey && left.ChildSession?.SessionId == right.ChildSession?.SessionId
        && left.CanReadShellOutput == right.CanReadShellOutput;

    internal static void Collapse(TurnInlayBackgroundActivityViewItem row)
    {
        var cancellation = row.ReadCancellation;
        row.ReadCancellation = null;
        cancellation?.Cancel();
        row.IsExpanded = false;
        row.Output = string.Empty;
        row.ReadStatus = string.Empty;
        row.Command = string.Empty;
    }

    internal static Task Toggle(TurnInlayBackgroundActivityViewItem row, ITurnInlayBackgroundActivitySession session)
    {
        if (row.IsExpanded) { Collapse(row); return Task.CompletedTask; }
        row.IsExpanded = true;
        if (!row.Activity.CanReadShellOutput)
        {
            row.ReadStatus = "Shell output unavailable: the exact launch location is not recorded.";
            return Task.CompletedTask;
        }
        var cancellation = new CancellationTokenSource();
        row.ReadCancellation = cancellation;
        row.ReadStatus = "Reading output snapshot…";
        return ReadAsync(row, session, row.Activity, cancellation);
    }

    private static async Task ReadAsync(TurnInlayBackgroundActivityViewItem row, ITurnInlayBackgroundActivitySession session,
        TurnInlayBackgroundActivity activity, CancellationTokenSource cancellation)
    {
        var output = new StringBuilder();
        var decoder = Encoding.UTF8.GetDecoder();
        var characters = new char[Encoding.UTF8.GetMaxCharCount(OutputPageBytes)];
        try
        {
            long cursor = 0;
            long? snapshotSize = null;
            var truncated = false;
            do
            {
                var limit = snapshotSize is { } size ? (int)Math.Min(OutputPageBytes, size - cursor) : OutputPageBytes;
                var page = await session.ReadBackgroundShellOutputAsync(activity, cursor, limit, cancellation.Token);
                cancellation.Token.ThrowIfCancellationRequested();
                if (snapshotSize is null && ReferenceEquals(row.ReadCancellation, cancellation))
                    row.Command = page.Command ?? "Command unavailable.";
                snapshotSize ??= page.Size;
                if (page.Cursor < cursor || page.Cursor > snapshotSize || page.Size < snapshotSize)
                    throw new InvalidDataException("The shell output snapshot changed during the read.");
                var count = decoder.GetChars(page.Output.Span, characters, page.Cursor == snapshotSize);
                output.Append(characters, 0, count);
                truncated |= page.Truncated;
                if (page.Cursor == cursor && cursor < snapshotSize)
                    throw new InvalidDataException("The shell output read made no progress; the snapshot is incomplete.");
                cursor = page.Cursor;
            } while (cursor < snapshotSize);
            if (!ReferenceEquals(row.ReadCancellation, cancellation)) return;
            row.Output = output.ToString();
            row.ReadStatus = truncated ? "Output snapshot contains native-reported truncation."
                : "Output snapshot; collapse and reopen to refresh.";
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception)
        {
            if (ReferenceEquals(row.ReadCancellation, cancellation))
            {
                row.Output = output.ToString();
                row.ReadStatus = "Shell output unavailable or incomplete. Collapse and reopen to retry.";
            }
        }
        finally
        {
            if (ReferenceEquals(row.ReadCancellation, cancellation)) row.ReadCancellation = null;
            cancellation.Dispose();
        }
    }
}
