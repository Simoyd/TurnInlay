using System.Collections.ObjectModel;
using System.Net.Sockets;

namespace OpenCodeAvalonia.Runtime;

internal enum TranscriptEventFactKind
{
    MessageUpdated,
    MessageRemoved,
    PartUpdated,
    PartRemoved,
    PartDelta,
    CatalogInvalidated,
}

internal sealed record TranscriptEventFact(
    TranscriptEventFactKind Kind,
    string Directory,
    string SessionId,
    string? MessageId = null,
    string? PartId = null,
    string? Field = null,
    string? Value = null)
{
    public static TranscriptEventFact PartUpdated(string sessionId, string messageId, string partId, string value) =>
        new(TranscriptEventFactKind.PartUpdated, string.Empty, sessionId, messageId, partId, null, value);

    public static TranscriptEventFact PartDelta(
        string directory,
        string sessionId,
        string messageId,
        string partId,
        string field,
        string value) =>
        new(TranscriptEventFactKind.PartDelta, directory, sessionId, messageId, partId, field, value);

    public static TranscriptEventFact CatalogInvalidated(string sessionId) =>
        new(TranscriptEventFactKind.CatalogInvalidated, string.Empty, sessionId);
}

internal static class TranscriptEventCoalescer
{
    public static IReadOnlyList<TranscriptEventFact> Coalesce(IEnumerable<TranscriptEventFact> source)
    {
        var result = new List<TranscriptEventFact>();
        foreach (var next in source)
        {
            if (result.Count > 0 && TryMerge(result[^1], next, out var merged))
            {
                result[^1] = merged;
            }
            else
            {
                result.Add(next);
            }
        }

        return result;
    }

    private static bool TryMerge(TranscriptEventFact current, TranscriptEventFact next, out TranscriptEventFact merged)
    {
        if (current.Kind == TranscriptEventFactKind.PartUpdated
            && next.Kind == TranscriptEventFactKind.PartUpdated
            && SamePart(current, next))
        {
            merged = next;
            return true;
        }

        if (current.Kind == TranscriptEventFactKind.PartDelta
            && next.Kind == TranscriptEventFactKind.PartDelta
            && SamePart(current, next)
            && string.Equals(current.Directory, next.Directory, StringComparison.Ordinal)
            && string.Equals(current.Field, next.Field, StringComparison.Ordinal))
        {
            merged = next with { Value = (current.Value ?? string.Empty) + (next.Value ?? string.Empty) };
            return true;
        }

        merged = next;
        return false;
    }

    private static bool SamePart(TranscriptEventFact left, TranscriptEventFact right) =>
        string.Equals(left.SessionId, right.SessionId, StringComparison.Ordinal)
        && string.Equals(left.MessageId, right.MessageId, StringComparison.Ordinal)
        && string.Equals(left.PartId, right.PartId, StringComparison.Ordinal);
}

internal enum TranscriptAcquisitionScopeKind
{
    Baseline,
    CatalogRefresh,
    ExactMessage,
    Region,
    NoReply,
}

internal sealed record TranscriptAcquisitionScope(
    TranscriptAcquisitionScopeKind Kind,
    string SessionId,
    string? Identity = null)
{
    public static TranscriptAcquisitionScope Baseline(string sessionId) => new(TranscriptAcquisitionScopeKind.Baseline, sessionId);
    public static TranscriptAcquisitionScope CatalogRefresh(string sessionId) => new(TranscriptAcquisitionScopeKind.CatalogRefresh, sessionId);
    public static TranscriptAcquisitionScope ExactMessage(string sessionId, string messageId) => new(TranscriptAcquisitionScopeKind.ExactMessage, sessionId, messageId);
    public static TranscriptAcquisitionScope Region(string sessionId, string markerId) => new(TranscriptAcquisitionScopeKind.Region, sessionId, markerId);
    public static TranscriptAcquisitionScope NoReply(string sessionId, string messageId) => new(TranscriptAcquisitionScopeKind.NoReply, sessionId, messageId);
}

internal readonly record struct TranscriptPartKey(string MessageId, string PartId);
internal readonly record struct TranscriptMessageValue<T>(string MessageId, T Value);
internal readonly record struct TranscriptPartValue<T>(string MessageId, string PartId, T Value);

internal sealed class TranscriptConvergenceKernel<TMessage, TPart>
    where TMessage : notnull
    where TPart : notnull
{
    private readonly Dictionary<string, TMessage> _messages = new(StringComparer.Ordinal);
    private readonly Dictionary<TranscriptPartKey, TPart> _parts = [];
    private readonly HashSet<string> _messageTombstones = new(StringComparer.Ordinal);
    private readonly HashSet<TranscriptPartKey> _partTombstones = [];
    private readonly Func<TPart, string, TPart> _appendTextDelta;
    private TranscriptAcquisition? _active;
    private long _ownerGeneration;

    public TranscriptConvergenceKernel(Func<TPart, string, TPart> appendTextDelta)
    {
        _appendTextDelta = appendTextDelta;
        Messages = new ReadOnlyDictionary<string, TMessage>(_messages);
        Parts = new ReadOnlyDictionary<TranscriptPartKey, TPart>(_parts);
    }

    public IReadOnlyDictionary<string, TMessage> Messages { get; }
    public IReadOnlyDictionary<TranscriptPartKey, TPart> Parts { get; }
    public bool HasActiveAcquisition => _active is not null;

    public TranscriptAcquisition BeginAcquisition(long ownerGeneration, TranscriptAcquisitionScope scope)
    {
        if (_active is not null)
        {
            throw new InvalidOperationException("Only one transcript synchronization acquisition may be active.");
        }

        _ownerGeneration = ownerGeneration;
        _active = new TranscriptAcquisition(this, ownerGeneration, scope);
        return _active;
    }

    public void RetireOwner(long nextGeneration)
    {
        _ownerGeneration = nextGeneration;
        _active?.Retire();
        _active = null;
    }

    public void ApplyMessage(string messageId, TMessage value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        _messageTombstones.Remove(messageId);
        _messages[messageId] = value;
        _active?.TouchMessage(messageId);
        PromoteOrphans(messageId);
    }

    public void RemoveMessage(string messageId)
    {
        _messages.Remove(messageId);
        _messageTombstones.Add(messageId);
        foreach (var key in _parts.Keys.Where(key => string.Equals(key.MessageId, messageId, StringComparison.Ordinal)).ToArray())
        {
            _parts.Remove(key);
            _partTombstones.Add(key);
        }

        _active?.ClearParent(messageId);
    }

    public bool ApplyPart(string messageId, string partId, TPart value)
    {
        var key = new TranscriptPartKey(messageId, partId);
        if (_messageTombstones.Contains(messageId))
        {
            return false;
        }

        if (!_messages.ContainsKey(messageId))
        {
            return _active?.RetainOrphan(key, value) == true;
        }

        _partTombstones.Remove(key);
        _parts[key] = value;
        _active?.TouchPart(key);
        _active?.RetainParent(messageId);
        return true;
    }

    public bool ApplyTextDelta(string messageId, string partId, string delta)
    {
        var key = new TranscriptPartKey(messageId, partId);
        if (_messageTombstones.Contains(messageId) || _partTombstones.Contains(key))
        {
            return false;
        }

        if (_parts.TryGetValue(key, out var existing))
        {
            _parts[key] = _appendTextDelta(existing, delta);
            _active?.TouchPart(key);
            _active?.RetainParent(messageId);
            return true;
        }

        return _active?.AppendOrphanDelta(key, delta, _appendTextDelta) == true;
    }

    public void RemovePart(string messageId, string partId)
    {
        var key = new TranscriptPartKey(messageId, partId);
        _parts.Remove(key);
        _partTombstones.Add(key);
        _active?.TouchPart(key);
        if (_messages.ContainsKey(messageId))
        {
            _active?.RetainParent(messageId);
        }
    }

    private void InstallPage(
        TranscriptAcquisition acquisition,
        IReadOnlyList<TranscriptMessageValue<TMessage>> messages,
        IReadOnlyList<TranscriptPartValue<TPart>> parts,
        bool complete)
    {
        acquisition.ThrowIfRetired(_ownerGeneration, _active);
        var fetchedMessageIds = messages.Select(static item => item.MessageId).ToHashSet(StringComparer.Ordinal);
        foreach (var item in messages)
        {
            if (_messageTombstones.Contains(item.MessageId)
                || acquisition.TouchedMessages.Contains(item.MessageId)
                || acquisition.RetainedParents.Contains(item.MessageId))
            {
                continue;
            }

            _messages[item.MessageId] = item.Value;
        }

        foreach (var item in parts)
        {
            var key = new TranscriptPartKey(item.MessageId, item.PartId);
            if (_messageTombstones.Contains(item.MessageId)
                || _partTombstones.Contains(key)
                || acquisition.TouchedParts.Contains(key)
                || acquisition.ClearedParents.Contains(item.MessageId))
            {
                continue;
            }

            if (_messages.ContainsKey(item.MessageId) || fetchedMessageIds.Contains(item.MessageId))
            {
                _parts[key] = item.Value;
            }
        }

        foreach (var parent in acquisition.RetainedParents)
        {
            if (!_messages.ContainsKey(parent) && acquisition.InitialMessages.TryGetValue(parent, out var retained))
            {
                _messages[parent] = retained;
            }
        }

        if (complete)
        {
            Complete(acquisition);
        }
    }

    private void PromoteOrphans(string messageId)
    {
        if (_active is null)
        {
            return;
        }

        foreach (var orphan in _active.TakeOrphans(messageId))
        {
            if (!_partTombstones.Contains(orphan.Key))
            {
                _parts[orphan.Key] = orphan.Value;
                _active.TouchPart(orphan.Key);
            }
        }
    }

    private void Complete(TranscriptAcquisition acquisition)
    {
        acquisition.ThrowIfRetired(_ownerGeneration, _active);
        acquisition.ClearOrphans();
        _active = null;
    }

    private void Fail(TranscriptAcquisition acquisition)
    {
        if (ReferenceEquals(_active, acquisition))
        {
            acquisition.ClearOrphans();
            _active = null;
        }
    }

    internal sealed class TranscriptAcquisition
    {
        private readonly TranscriptConvergenceKernel<TMessage, TPart> _owner;
        private readonly Dictionary<TranscriptPartKey, TPart> _orphans = [];
        private bool _retired;
        private bool _settled;

        internal TranscriptAcquisition(
            TranscriptConvergenceKernel<TMessage, TPart> owner,
            long ownerGeneration,
            TranscriptAcquisitionScope scope)
        {
            _owner = owner;
            OwnerGeneration = ownerGeneration;
            Scope = scope;
            InitialMessages = new Dictionary<string, TMessage>(owner._messages, StringComparer.Ordinal);
        }

        public long OwnerGeneration { get; }
        public TranscriptAcquisitionScope Scope { get; }
        internal Dictionary<string, TMessage> InitialMessages { get; }
        internal HashSet<string> TouchedMessages { get; } = new(StringComparer.Ordinal);
        internal HashSet<TranscriptPartKey> TouchedParts { get; } = [];
        internal HashSet<string> RetainedParents { get; } = new(StringComparer.Ordinal);
        internal HashSet<string> ClearedParents { get; } = new(StringComparer.Ordinal);

        public void InstallPage(
            IReadOnlyList<TranscriptMessageValue<TMessage>> messages,
            IReadOnlyList<TranscriptPartValue<TPart>> parts,
            bool complete) => _owner.InstallPage(this, messages, parts, complete);

        public void Complete()
        {
            if (_settled)
            {
                return;
            }

            _owner.Complete(this);
            _settled = true;
        }

        public void Fail()
        {
            if (_settled)
            {
                return;
            }

            _owner.Fail(this);
            _settled = true;
        }

        internal void TouchMessage(string messageId) => TouchedMessages.Add(messageId);
        internal void TouchPart(TranscriptPartKey key) => TouchedParts.Add(key);
        internal void RetainParent(string messageId) => RetainedParents.Add(messageId);

        internal void ClearParent(string messageId)
        {
            TouchedMessages.Add(messageId);
            ClearedParents.Add(messageId);
            foreach (var key in _orphans.Keys.Where(key => string.Equals(key.MessageId, messageId, StringComparison.Ordinal)).ToArray())
            {
                _orphans.Remove(key);
            }
        }

        internal bool RetainOrphan(TranscriptPartKey key, TPart value)
        {
            if (_retired || _settled)
            {
                return false;
            }

            _orphans[key] = value;
            return true;
        }

        internal bool AppendOrphanDelta(
            TranscriptPartKey key,
            string delta,
            Func<TPart, string, TPart> append)
        {
            if (_retired || _settled || !_orphans.TryGetValue(key, out var value))
            {
                return false;
            }

            _orphans[key] = append(value, delta);
            return true;
        }

        internal IEnumerable<KeyValuePair<TranscriptPartKey, TPart>> TakeOrphans(string messageId)
        {
            foreach (var pair in _orphans.Where(pair => string.Equals(pair.Key.MessageId, messageId, StringComparison.Ordinal)).ToArray())
            {
                _orphans.Remove(pair.Key);
                yield return pair;
            }
        }

        internal void ClearOrphans() => _orphans.Clear();
        internal void Retire() => _retired = true;

        internal void ThrowIfRetired(long currentGeneration, TranscriptAcquisition? active)
        {
            if (_retired || _settled || currentGeneration != OwnerGeneration || !ReferenceEquals(active, this))
            {
                throw new OperationCanceledException("The transcript acquisition belongs to a retired owner or scope.");
            }
        }
    }
}

internal enum TranscriptAcquisitionPriority
{
    None,
    CatalogRefresh,
    Baseline,
    SelectedRegion,
}

internal sealed class TranscriptAcquisitionCoordinator
{
    private TranscriptAcquisitionScope? _active;
    private bool _catalogDirty;
    private bool _baselineRequired;
    private string? _selectedRegion;

    public int StartCount { get; private set; }

    public TranscriptAcquisitionPriority NextPriority => _catalogDirty
        ? TranscriptAcquisitionPriority.CatalogRefresh
        : _baselineRequired
            ? TranscriptAcquisitionPriority.Baseline
            : _selectedRegion is not null
                ? TranscriptAcquisitionPriority.SelectedRegion
                : TranscriptAcquisitionPriority.None;

    public TranscriptAcquisitionAdmission TryBegin(long generation, TranscriptAcquisitionScope scope)
    {
        if (_active is not null)
        {
            return new TranscriptAcquisitionAdmission(
                Started: false,
                Joined: _active == scope,
                Lease: null);
        }

        _active = scope;
        StartCount++;
        return new TranscriptAcquisitionAdmission(true, false, new Lease(this, generation, scope));
    }

    public void MarkCatalogDirty() => _catalogDirty = true;
    public void RequireBaseline() => _baselineRequired = true;
    public void SelectRegion(string? markerId) => _selectedRegion = string.IsNullOrWhiteSpace(markerId) ? null : markerId;

    private void Release(TranscriptAcquisitionScope scope)
    {
        if (_active == scope)
        {
            _active = null;
        }
    }

    internal sealed class Lease : IDisposable
    {
        private TranscriptAcquisitionCoordinator? _owner;
        private readonly TranscriptAcquisitionScope _scope;

        internal Lease(TranscriptAcquisitionCoordinator owner, long generation, TranscriptAcquisitionScope scope)
        {
            _owner = owner;
            Generation = generation;
            _scope = scope;
        }

        public long Generation { get; }

        public void Dispose() => Interlocked.Exchange(ref _owner, null)?.Release(_scope);
    }
}

internal readonly record struct TranscriptAcquisitionAdmission(
    bool Started,
    bool Joined,
    TranscriptAcquisitionCoordinator.Lease? Lease);

internal static class TranscriptGetRetryPolicy
{
    private static readonly string[] TransientMessages =
    [
        "load failed",
        "network connection was lost",
        "network request failed",
        "failed to fetch",
        "econnreset",
        "econnrefused",
        "etimedout",
        "socket hang up",
    ];

    public const int MaximumAttempts = 3;
    public static TimeSpan AggregateDeadline { get; } = TimeSpan.FromSeconds(30);
    public static IReadOnlyList<TimeSpan> Delays { get; } = [TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(1)];

    public static bool ShouldRetry(HttpMethod method, Exception exception, int completedAttempt) =>
        method == HttpMethod.Get && completedAttempt < MaximumAttempts && IsTransient(exception);

    public static bool IsTransient(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is SocketException socket
                && socket.SocketErrorCode is SocketError.ConnectionReset
                    or SocketError.ConnectionRefused
                    or SocketError.TimedOut)
            {
                return true;
            }

            if (TransientMessages.Any(candidate => current.Message.Contains(candidate, StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
        }

        return false;
    }
}
