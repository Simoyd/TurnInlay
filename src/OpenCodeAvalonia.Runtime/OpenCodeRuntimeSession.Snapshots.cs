using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

public sealed partial class OpenCodeRuntimeSession
{
    private const int SnapshotPresentationStateLimit = 2_048;
    private const int SnapshotPresentationKeyLimit = 1_024;
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> ApprovalHistoryPathLocks = new(StringComparer.Ordinal);

    public async Task<OpenCodeSessionSnapshot> ExportSnapshotAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);

        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureActiveSession();
            if (TryBuildStableSnapshotForCurrentState(State, out var snapshot))
            {
                EnsureSnapshotSerializedSize(snapshot);
                return snapshot;
            }

            if (_lastRecoverableSnapshot is null)
            {
                throw new InvalidOperationException("There is no recoverable snapshot boundary available to export.");
            }

            var currentRecoverableSnapshot = FilterSnapshotForCurrentVisibility(_lastRecoverableSnapshot);
            var notices = currentRecoverableSnapshot.RestoreNotices
                .Append(CreateInterruptedNotice(State))
                .ToReadOnly();
            var interruptedSnapshot = currentRecoverableSnapshot with
            {
                CapturedAtUtc = DateTimeOffset.UtcNow,
                CapturedState = State,
                RestoreNotices = notices,
            };
            EnsureSnapshotSerializedSize(interruptedSnapshot);
            return interruptedSnapshot;
        }
        finally
        {
            _stateLock.Release();
        }
    }

    public Task ImportSnapshotAsync(OpenCodeSessionSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        return ImportSnapshotCoreAsync(snapshot, acquireMutation: true, cancellationToken);
    }

    private async Task ImportSnapshotCoreAsync(
        OpenCodeSessionSnapshot snapshot,
        bool acquireMutation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();

        var prepared = await Task.Run(() => PrepareSnapshotImport(snapshot), cancellationToken).ConfigureAwait(false);
        snapshot = prepared.Snapshot;
        using var mutation = acquireMutation
            ? await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false)
            : SessionMutationLease.Unowned();

        EnsureCanImportSnapshot();
        if (!PathsEqual(snapshot.WorkspacePath, _normalizedWorkspacePath))
        {
            throw new InvalidOperationException("The snapshot workspace does not match the active workspace.");
        }

        await _sessionLifecycleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        BeginNotificationSuppression();
        var switchedSubscription = false;
        var eventApplicationLockAcquired = false;
        var mutationCommitted = false;
        var transitionCancellationToken = _disposeCts.Token;
        var receiptChangeKind = OpenCodeSessionChangeKind.None;
        var snapshotBaselineOwnership = default(RuntimeEventConnectionOwnership);
        CompactRequestObserverRetirement? compactRequestObserverRetirement = null;
        try
        {
            try
            {
                await _eventApplicationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                eventApplicationLockAcquired = true;
                compactRequestObserverRetirement = RetireCompactRequestObservers();
                var initialCommit = await MutatePublicStateAsync(
                    () =>
                    {
                    mutation.ThrowIfTerminalBoundaryCrossed();
                    cancellationToken.ThrowIfCancellationRequested();
                    mutationCommitted = true;
                    _ = RetireSelectedRegionDemand();
                    RetireTranscriptAcquisitionsForSessionChange();
                    RetireTranscriptPresentationForSessionChange();
                    var retiredEventSubscription = DetachEventLoopForSessionChange();
                    ClearTrackedStagedContexts();
                    var sessionChanged = !string.Equals(SessionId, snapshot.SessionId, StringComparison.Ordinal);
                    if (sessionChanged)
                    {
                        ClearActiveSessionState();
                    }
                    else
                    {
                        ResetRestoredState();
                    }

                    SessionId = snapshot.SessionId;
                    _localPresentationMessages = CreateNoticeMessages(prepared.Notices);
                    _preferredModel = snapshot.PreferredModel is null
                        ? null
                        : new OpenCodeModelSelection(
                            snapshot.PreferredModel.ProviderId,
                            snapshot.PreferredModel.ModelId,
                            NormalizeVariant(snapshot.PreferredVariant ?? snapshot.PreferredModel.Variant));
                    _hasExplicitPreferredModel = _preferredModel is not null;
                    _preferredAgent = string.IsNullOrWhiteSpace(snapshot.PreferredAgent) ? null : snapshot.PreferredAgent.Trim();
                    _hasExplicitPreferredAgent = _preferredAgent is not null;
                    RebuildCombinedState();
                    UpdateCapabilitiesFromMessages(Messages);
                    _refreshGeneration++;
                    return retiredEventSubscription;
                    },
                    cancellationToken).ConfigureAwait(false);
                var retiredEventSubscription = initialCommit.Result;
                receiptChangeKind |= initialCommit.ChangeKind;

                _eventApplicationLock.Release();
                eventApplicationLockAcquired = false;
                await RetireGlobalConnectionBaselineAsync().ConfigureAwait(false);
                if (retiredEventSubscription is not null)
                {
                    await retiredEventSubscription.DisposeAsync().ConfigureAwait(false);
                }

                await StartEventLoopIfNeededAsync(
                    receiptChangeKind,
                    transitionCancellationToken).ConfigureAwait(false);
                receiptChangeKind = OpenCodeSessionChangeKind.None;
                switchedSubscription = true;

                using var sessionDocument = await SendAndReadBoundedDocumentAsync(
                    HttpMethod.Get,
                    $"/session/{Uri.EscapeDataString(snapshot.SessionId)}",
                    64 * 1024,
                    null,
                    transitionCancellationToken).ConfigureAwait(false);
                var sessionInfo = ParseSessionInfo(sessionDocument.RootElement);
                if (!string.Equals(sessionInfo.Id, snapshot.SessionId, StringComparison.Ordinal)
                    || !IsSessionInfoInWorkspace(sessionInfo))
                {
                    throw new InvalidOperationException("The snapshot source response does not match the requested session and workspace.");
                }

                snapshotBaselineOwnership = await RefreshInitialSessionBaselineAsync(transitionCancellationToken).ConfigureAwait(false);

                await _eventApplicationLock.WaitAsync(transitionCancellationToken).ConfigureAwait(false);
                eventApplicationLockAcquired = true;

                var publicStateCommit = await MutatePublicStateAsync(
                    () =>
                    {
                    EnsureCurrentEventConnectionOwnership(snapshot.SessionId, snapshotBaselineOwnership);
                    SetRouteState(RuntimeRoute.CompactionRecall, OpenCodeRuntimeRouteSupport.Supported);
                    RebuildCombinedState();
                    UpdateCapabilitiesFromMessages(Messages);
                    return true;
                    },
                    transitionCancellationToken).ConfigureAwait(false);
                PublishCommittedProjectionChange(
                    publicStateCommit.ChangeKind,
                    snapshotBaselineOwnership,
                    snapshot.SessionId);

                _eventApplicationLock.Release();
                eventApplicationLockAcquired = false;

                await _stagedContextOperationLock.WaitAsync(transitionCancellationToken).ConfigureAwait(false);
                try
                {
                    await ReconcileStagedContextsAsync(
                        transitionCancellationToken,
                        evidenceOwnership: snapshotBaselineOwnership).ConfigureAwait(false);
                }
                finally
                {
                    _stagedContextOperationLock.Release();
                }

                mutation.ThrowIfTerminalBoundaryCrossed();
                OpenCodeGlobalEventSubscription? targetSubscription;
                lock (_eventLoopSync)
                {
                    targetSubscription = _globalEventSubscription;
                }

                if (targetSubscription is not null)
                {
                    var publicationWatermark = targetSubscription.CaptureEnqueuedWatermark();
                    await targetSubscription.WaitForAppliedWatermarkAsync(publicationWatermark, transitionCancellationToken).ConfigureAwait(false);
                }

                await CaptureRecoverableBoundaryAsync(
                    transitionCancellationToken,
                    snapshot.SessionId,
                    snapshotBaselineOwnership).ConfigureAwait(false);

                await _eventApplicationLock.WaitAsync(transitionCancellationToken).ConfigureAwait(false);
                eventApplicationLockAcquired = true;
                await _stateLock.WaitAsync(transitionCancellationToken).ConfigureAwait(false);
                try
                {
                    EnsureCurrentEventConnectionOwnership(snapshot.SessionId, snapshotBaselineOwnership);
                }
                finally
                {
                    _stateLock.Release();
                }

                _eventApplicationLock.Release();
                eventApplicationLockAcquired = false;
            }
            catch when (!mutationCommitted)
            {
                throw;
            }
            catch (OperationCanceledException) when (Volatile.Read(ref _disposeStarted) != 0)
            {
                throw;
            }
            catch
            {
                if (!eventApplicationLockAcquired)
                {
                    await _eventApplicationLock.WaitAsync(CancellationToken.None).ConfigureAwait(false);
                    eventApplicationLockAcquired = true;
                }

                OpenCodeGlobalEventSubscription? failedSubscription = null;
                if (switchedSubscription)
                {
                    failedSubscription = DetachEventLoopForSessionChange();
                }

                _eventApplicationLock.Release();
                eventApplicationLockAcquired = false;
                await RetireGlobalConnectionBaselineAsync().ConfigureAwait(false);
                if (failedSubscription is not null)
                {
                    try
                    {
                        await failedSubscription.DisposeAsync().ConfigureAwait(false);
                    }
                    catch
                    {
                    }
                }

                await _eventApplicationLock.WaitAsync(CancellationToken.None).ConfigureAwait(false);
                eventApplicationLockAcquired = true;
                var failureCommit = await MutatePublicStateAsync(
                    () =>
                    {
                    ClearActiveSessionState();
                    const string error = "Snapshot import failed before a complete target-session baseline could be published.";
                    LastError = error;
                    _terminalRuntimeFailure = new InvalidOperationException(error);
                    Interlocked.Increment(ref _terminalGeneration);
                    _mutationAdmissionCts.Cancel();
                    SetState(OpenCodeSessionState.Faulted, error);
                    return true;
                    },
                    CancellationToken.None).ConfigureAwait(false);
                NotifyChanged(failureCommit.ChangeKind);

                throw;
            }
        }
        finally
        {
            try
            {
                if (eventApplicationLockAcquired)
                {
                    _eventApplicationLock.Release();
                }
                if (compactRequestObserverRetirement is not null)
                {
                    ReplaceCompactRequestObservers(compactRequestObserverRetirement);
                }
            }
            finally
            {
                try
                {
                    EndNotificationSuppression();
                }
                finally
                {
                    _sessionLifecycleLock.Release();
                    if (acquireMutation)
                    {
                        mutation.Dispose();
                    }
                    if (compactRequestObserverRetirement is not null)
                    {
                        // Initialization calls this method under its outer mutation lease,
                        // before any Compact request can be admitted. That unowned path keeps
                        // the outer lease and only releases lifecycle ownership here.
                        await DrainCompactRequestObserversAsync(compactRequestObserverRetirement).ConfigureAwait(false);
                    }
                }
            }
        }
    }

    private SnapshotImportPlan PrepareSnapshotImport(OpenCodeSessionSnapshot snapshot)
    {
        if (snapshot.SchemaVersion != OpenCodeSessionSnapshot.CurrentSchemaVersion)
        {
            throw new NotSupportedException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Snapshot schema version {0} is not supported. Expected version {1}.",
                    snapshot.SchemaVersion,
                    OpenCodeSessionSnapshot.CurrentSchemaVersion));
        }

        if (snapshot.RestoredState != OpenCodeSessionState.Ready)
        {
            throw new InvalidDataException("Body-free snapshot schema 2 restores only a ready source reference.");
        }

        EnsureSnapshotSerializedSize(snapshot);
        snapshot = snapshot with
        {
            RestoreNotices = snapshot.RestoreNotices ?? Array.Empty<OpenCodeSnapshotNotice>(),
            CheckpointReferences = snapshot.CheckpointReferences ?? Array.Empty<OpenCodeSnapshotCheckpointReference>(),
        };
        ValidateSnapshotStructure(snapshot);
        ValidateSnapshotOwnedMetadataSafety(snapshot);

        RequireText(snapshot.SessionId, "SessionId");
        RequireText(snapshot.WorkspacePath, "WorkspacePath");
        var notices = SanitizeSnapshotNotices(BuildImportNotices(snapshot));
        return new SnapshotImportPlan(snapshot, notices);
    }

    private static void ValidateSnapshotStructure(OpenCodeSessionSnapshot snapshot)
    {
        RequireText(snapshot.SessionId, "SessionId");
        RequireText(snapshot.WorkspacePath, "WorkspacePath");
        RequireText(snapshot.StatusText, "StatusText");
        RequireNotNull(snapshot.CheckpointReferences, "CheckpointReferences");
        RequireNotNull(snapshot.RestoreNotices, "RestoreNotices");
        foreach (var reference in snapshot.CheckpointReferences)
        {
            RequireNotNull(reference, "CheckpointReferences[]");
            RequireText(reference.Target, "CheckpointReferences[].Target");
        }

        foreach (var notice in snapshot.RestoreNotices)
        {
            RequireNotNull(notice, "RestoreNotices[]");
            RequireText(notice.Code, "RestoreNotices[].Code");
            RequireText(notice.Message, "RestoreNotices[].Message");
        }

        if (snapshot.TranscriptPresentationState is not null)
        {
            RequireNotNull(snapshot.TranscriptPresentationState.DetailExpansionStates, "TranscriptPresentationState.DetailExpansionStates");
            if (snapshot.TranscriptPresentationState.DetailExpansionStates.Count > SnapshotPresentationStateLimit)
            {
                throw new InvalidDataException("Snapshot transcript presentation state exceeds the safe entry limit.");
            }

            foreach (var state in snapshot.TranscriptPresentationState.DetailExpansionStates)
            {
                RequireNotNull(state, "TranscriptPresentationState.DetailExpansionStates[]");
                RequireText(state.DetailKey, "TranscriptPresentationState.DetailExpansionStates[].DetailKey");
                if (state.DetailKey.Length > SnapshotPresentationKeyLimit)
                {
                    throw new InvalidDataException("Snapshot transcript presentation key exceeds the safe length limit.");
                }
            }
        }
    }

    private static void EnsureSnapshotSerializedSize(OpenCodeSessionSnapshot snapshot) =>
        OpenCodeSessionSnapshotEnvelope.EnsureWithinSizeLimit(snapshot);

    private static T RequireNotNull<T>(T? value, string fieldName)
        where T : class
    {
        return value ?? throw new InvalidDataException($"Snapshot field {fieldName} is required.");
    }

    private static void RequireText(string? value, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidDataException($"Snapshot field {fieldName} is required.");
        }
    }

    private void EnsureCanImportSnapshot()
    {
        if (State is OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForTool or OpenCodeSessionState.Cancelling
            || _upstreamBusy
            || _liveMessages.Count > 0
            || _livePendingApproval is not null
            || _livePendingQuestion is not null
            || _restoredPendingApproval is not null
            || _restoredPendingQuestion is not null)
        {
            throw new InvalidOperationException("Snapshot import requires a fresh, quiescent built-in runtime session.");
        }
    }

    private IReadOnlyList<OpenCodeSnapshotNotice> BuildImportNotices(OpenCodeSessionSnapshot snapshot)
    {
        var notices = snapshot.RestoreNotices.ToList();

        var unresolvedReferences = snapshot.CheckpointReferences.Count(reference => !IsCheckpointReferenceUsable(reference, snapshot.WorkspacePath));
        if (unresolvedReferences > 0)
        {
            notices.Add(new OpenCodeSnapshotNotice(
                "checkpoint-reference-unavailable",
                $"{unresolvedReferences} checkpoint reference(s) were unavailable during restore. Resume fidelity was reduced, but the snapshot import still succeeded."));
        }

        return notices.ToReadOnly();
    }

    private bool IsCheckpointReferenceUsable(OpenCodeSnapshotCheckpointReference reference, string snapshotWorkspacePath)
    {
        if ((reference.Kind == OpenCodeSnapshotCheckpointKind.Workspace || reference.IsRelativeToWorkspace)
            && !PathsEqual(snapshotWorkspacePath, _normalizedWorkspacePath))
        {
            return false;
        }

        var path = reference.Kind switch
        {
            OpenCodeSnapshotCheckpointKind.Workspace => _normalizedWorkspacePath,
            OpenCodeSnapshotCheckpointKind.File => ResolveCheckpointReferencePath(reference),
            _ => null,
        };

        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        return reference.Kind == OpenCodeSnapshotCheckpointKind.Workspace
            ? Directory.Exists(path)
            : File.Exists(path);
    }

    private string? ResolveCheckpointReferencePath(OpenCodeSnapshotCheckpointReference reference)
    {
        if (reference.Kind == OpenCodeSnapshotCheckpointKind.Workspace)
        {
            return _normalizedWorkspacePath;
        }

        if (string.IsNullOrWhiteSpace(reference.Target))
        {
            return null;
        }

        if (reference.IsRelativeToWorkspace)
        {
            return Path.Combine(_normalizedWorkspacePath, reference.Target);
        }

        if (Uri.TryCreate(reference.Target, UriKind.Absolute, out var uri) && uri.IsFile)
        {
            return uri.LocalPath;
        }

        return reference.Target;
    }

    private async Task CaptureRecoverableBoundaryAsync(
        CancellationToken cancellationToken,
        string? expectedEventSessionId = null,
        RuntimeEventConnectionOwnership? connectionOwnership = null)
    {
        OpenCodeSessionSnapshot? snapshot;
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (expectedEventSessionId is not null && connectionOwnership is { } ownership)
            {
                EnsureCurrentEventConnectionOwnership(expectedEventSessionId, ownership);
            }
            snapshot = CaptureRecoverableBoundaryUnderStateLock();
        }
        finally
        {
            _stateLock.Release();
        }

        if (snapshot is null)
        {
            return;
        }

        if (expectedEventSessionId is not null && connectionOwnership is { } publicationOwnership)
        {
            EnsureCurrentEventConnectionOwnership(expectedEventSessionId, publicationOwnership);
        }

        await MaybeAutosaveAsync(
            snapshot,
            cancellationToken,
            expectedEventSessionId,
            connectionOwnership).ConfigureAwait(false);
    }

    private OpenCodeSessionSnapshot? CaptureRecoverableBoundaryUnderStateLock()
    {
        if (!TryBuildStableSnapshotForCurrentState(State, out var snapshot))
        {
            return null;
        }

        try
        {
            EnsureSnapshotSerializedSize(snapshot);
        }
        catch (InvalidDataException)
        {
            return null;
        }

        _lastRecoverableSnapshot = snapshot;
        return snapshot;
    }

    private bool TryBuildStableSnapshotForCurrentState(OpenCodeSessionState capturedState, out OpenCodeSessionSnapshot snapshot)
    {
        snapshot = default!;
        if (capturedState != OpenCodeSessionState.Ready || !HasActiveSession)
        {
            return false;
        }

        snapshot = BuildStableSnapshot(
            capturedState,
            OpenCodeSessionState.Ready,
            "Ready",
            Array.Empty<OpenCodeSnapshotNotice>());
        return true;
    }

    private OpenCodeSessionSnapshot BuildStableSnapshot(
        OpenCodeSessionState capturedState,
        OpenCodeSessionState restoredState,
        string statusText,
        IReadOnlyList<OpenCodeSnapshotNotice> restoreNotices)
    {
        var model = _hasExplicitPreferredModel ? _preferredModel : null;
        var variant = model?.Variant;

        return new OpenCodeSessionSnapshot(
            OpenCodeSessionSnapshot.CurrentSchemaVersion,
            SessionId,
            DateTimeOffset.UtcNow,
            _normalizedWorkspacePath,
            capturedState,
            restoredState,
            SanitizeSnapshotOwnedText(statusText) ?? string.Empty,
            SanitizeSnapshotOwnedText(LastError),
            SanitizeSnapshotModel(model),
            SanitizeSnapshotOwnedText(variant),
            SanitizeSnapshotOwnedText(_preferredAgent),
            BuildCheckpointReferences(Messages),
            SanitizeSnapshotNotices(restoreNotices),
            SanitizeSnapshotOwnedText(Title));
    }

    private OpenCodeSessionSnapshot FilterSnapshotForCurrentVisibility(OpenCodeSessionSnapshot snapshot)
    {
        var checkpointReferences = snapshot.CheckpointReferences
            .Where(reference => string.IsNullOrWhiteSpace(reference.MessageId)
                || IsInteractionVisible(reference.MessageId, toolCallId: null))
            .ToReadOnly();
        return snapshot with { CheckpointReferences = checkpointReferences };
    }

    private IReadOnlyList<OpenCodeSnapshotCheckpointReference> BuildCheckpointReferences(IReadOnlyList<OpenCodeMessage> messages)
    {
        var references = new List<OpenCodeSnapshotCheckpointReference>
        {
            new(OpenCodeSnapshotCheckpointKind.Workspace, _normalizedWorkspacePath, false, null),
        };

        foreach (var message in messages)
        {
            foreach (var part in message.Parts.OfType<OpenCodeFileMessagePart>())
            {
                if (TryCreateFileCheckpointReference(part, message.Id, out var reference))
                {
                    if (reference.Target.Length > 4_096 || references.Count >= 4_096)
                    {
                        throw new InvalidDataException("Snapshot checkpoint references exceed the safe limit.");
                    }

                    references.Add(reference);
                }
            }
        }

        return references.Distinct().ToReadOnly();
    }

    private static bool TryCreateFileCheckpointReference(
        OpenCodeFileMessagePart part,
        string messageId,
        out OpenCodeSnapshotCheckpointReference reference)
    {
        reference = default!;
        if (string.IsNullOrWhiteSpace(part.Target))
        {
            return false;
        }

        if (Uri.TryCreate(part.Target, UriKind.Absolute, out var uri))
        {
            if (!uri.IsFile)
            {
                return false;
            }

            reference = new OpenCodeSnapshotCheckpointReference(
                OpenCodeSnapshotCheckpointKind.File,
                uri.LocalPath,
                false,
                messageId);
            return true;
        }

        reference = new OpenCodeSnapshotCheckpointReference(
            OpenCodeSnapshotCheckpointKind.File,
            part.Target,
            !Path.IsPathRooted(part.Target),
            messageId);
        return true;
    }

    private static OpenCodeSnapshotNotice CreateInterruptedNotice(OpenCodeSessionState state)
    {
        var (code, message) = state switch
        {
            OpenCodeSessionState.Running => (
                "running-downgraded",
                "The snapshot was captured during a running turn and restored from the last recoverable stable boundary."),
            OpenCodeSessionState.Cancelling => (
                "cancelling-downgraded",
                "The snapshot was captured while cancellation was still in progress and restored from the last recoverable stable boundary."),
            OpenCodeSessionState.WaitingForTool => (
                "tool-wait-downgraded",
                "The snapshot was captured while tools were still active and restored from the last recoverable stable boundary."),
            _ => (
                "state-downgraded",
                "The snapshot restored from the last recoverable stable boundary."),
        };

        return new OpenCodeSnapshotNotice(code, message);
    }

    private IReadOnlyList<OpenCodeSnapshotNotice> SanitizeSnapshotNotices(IReadOnlyList<OpenCodeSnapshotNotice> notices)
    {
        return notices
            .Select(notice => new OpenCodeSnapshotNotice(
                SanitizeSnapshotOwnedText(notice.Code) ?? "snapshot-notice",
                SanitizeSnapshotOwnedText(notice.Message) ?? string.Empty))
            .ToReadOnly();
    }

    private OpenCodeModelSelection? SanitizeSnapshotModel(OpenCodeModelSelection? model)
    {
        return model is null
            ? null
            : new OpenCodeModelSelection(
                SanitizeSnapshotOwnedText(model.ProviderId) ?? string.Empty,
                SanitizeSnapshotOwnedText(model.ModelId) ?? string.Empty,
                SanitizeSnapshotOwnedText(model.Variant));
    }

    private string? SanitizeSnapshotOwnedText(string? value)
    {
        var redacted = OpenCodeSidecarConnectionSecurity.RedactSensitiveText(value, _sidecarCredentials);
        return SanitizeSnapshotOwnedTextWithoutCredentials(redacted);
    }

    private static string? SanitizeSnapshotOwnedTextWithoutCredentials(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        var redacted = Regex.Replace(
            value,
            @"https?://(?:127\.0\.0\.1|localhost|\[::1\]|::1)(?::\d+)?[^\s,'""\)]*",
            "<redacted sidecar endpoint>",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        redacted = Regex.Replace(
            redacted,
            @"(?i)(?<![\w.:-])(?:127\.0\.0\.1|localhost):\d{1,5}(?!\d)",
            "<redacted sidecar endpoint>",
            RegexOptions.CultureInvariant);
        redacted = Regex.Replace(
            redacted,
            @"(?i)(?<![\w:])\[::1\]:\d{1,5}(?!\d)",
            "<redacted sidecar endpoint>",
            RegexOptions.CultureInvariant);
        redacted = Regex.Replace(
            redacted,
            @"(?i)(?<![\w:])::1:\d{1,5}(?![\w:])",
            "<redacted sidecar endpoint>",
            RegexOptions.CultureInvariant);
        redacted = Regex.Replace(
            redacted,
            @"(?i)([""']?Authorization[""']?\s*[:=]\s*[""']?)(?:Bearer|Basic)\s+[^\s,'""\)]+",
            "$1<redacted>",
            RegexOptions.CultureInvariant);
        redacted = Regex.Replace(
            redacted,
            @"(?i)(OPENCODE_SERVER_(?:USERNAME|PASSWORD)\s*=\s*)[^\s,'""\)]+",
            "$1<redacted>",
            RegexOptions.CultureInvariant);
        redacted = Regex.Replace(
            redacted,
            @"(?i)([""']?(?:api[_-]?key|access[_-]?token|refresh[_-]?token|auth[_-]?token|client[_-]?secret|token|base[_-]?url|headers|config|account(?:[_-]?id)?|organization(?:[_-]?id)?|org(?:[_-]?id)?)[""']?\s*[:=]\s*[""']?)[^\s,'""\)]+",
            "$1<redacted>",
            RegexOptions.CultureInvariant);
        redacted = Regex.Replace(
            redacted,
            @"(?i)([""']?(?:pid|processId)[""']?\s*[:=]\s*[""']?)\d+",
            "$1<redacted>",
            RegexOptions.CultureInvariant);
        redacted = Regex.Replace(
            redacted,
            @"(?i)([""']?(?:processPath|binaryPath)[""']?\s*[:=]\s*[""']?)[^\s,'""\)]+",
            "$1<redacted>",
            RegexOptions.CultureInvariant);
        redacted = Regex.Replace(
            redacted,
            @"(?i)\bauth\.json\b",
            "<redacted credential file>",
            RegexOptions.CultureInvariant);
        redacted = Regex.Replace(
            redacted,
            @"SECRET_[A-Za-z0-9_./:\-]+",
            "<redacted>",
            RegexOptions.CultureInvariant);
        return redacted;
    }

    private static bool IsSafeSnapshotOwnedText(string? value)
    {
        return string.Equals(value, SanitizeSnapshotOwnedTextWithoutCredentials(value), StringComparison.Ordinal);
    }

    private static void ValidateSnapshotOwnedMetadataSafety(OpenCodeSessionSnapshot snapshot)
    {
        EnsureSafeSnapshotOwnedText(snapshot.SessionId, "SessionId");
        EnsureSafeSnapshotOwnedText(snapshot.WorkspacePath, "WorkspacePath");
        EnsureSafeSnapshotOwnedText(snapshot.StatusText, "StatusText");
        EnsureSafeSnapshotOwnedText(snapshot.LastError, "LastError");
        EnsureSafeSnapshotOwnedText(snapshot.Title, "Title");
        EnsureSafeSnapshotModel(snapshot.PreferredModel, "PreferredModel");
        EnsureSafeSnapshotOwnedText(snapshot.PreferredVariant, "PreferredVariant");
        EnsureSafeSnapshotOwnedText(snapshot.PreferredAgent, "PreferredAgent");
        foreach (var notice in snapshot.RestoreNotices)
        {
            EnsureSafeSnapshotOwnedText(notice.Code, "RestoreNotices.Code");
            EnsureSafeSnapshotOwnedText(notice.Message, "RestoreNotices.Message");
        }
    }

    private static void EnsureSafeSnapshotModel(OpenCodeModelSelection? model, string fieldName)
    {
        if (model is null)
        {
            return;
        }

        EnsureSafeSnapshotOwnedText(model.ProviderId, $"{fieldName}.ProviderId");
        EnsureSafeSnapshotOwnedText(model.ModelId, $"{fieldName}.ModelId");
        EnsureSafeSnapshotOwnedText(model.Variant, $"{fieldName}.Variant");
    }

    private static void EnsureSafeSnapshotOwnedText(string? value, string fieldName)
    {
        if (!string.Equals(value, SanitizeSnapshotOwnedTextWithoutCredentials(value), StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Snapshot field {fieldName} contains sidecar, auth, process, or credential-adjacent metadata and cannot be imported.");
        }
    }

    private static IReadOnlyList<OpenCodeMessage> CreateNoticeMessages(IEnumerable<OpenCodeSnapshotNotice> notices)
    {
        return notices.Select(notice => CreateNoticeMessage(notice.Code, notice.Message)).ToReadOnly();
    }

    private static OpenCodeMessage CreateNoticeMessage(string code, string message)
    {
        return new OpenCodeMessage(
            $"snapshot-{code}-{Guid.NewGuid():N}",
            OpenCodeMessageRole.System,
            DateTimeOffset.UtcNow,
            new OpenCodeMessagePart[]
            {
                new OpenCodeTextMessagePart(message),
            },
            new OpenCodeMessageMetadata(null, null),
            new OpenCodeDiagnosticItem[]
            {
                new("snapshotNotice", code),
            },
            OpenCodeMessageActionAvailability.Copy);
    }

    private async Task RestoreLatestAutosaveIfAvailableAsync(CancellationToken cancellationToken)
    {
        var snapshot = await TryLoadLatestAutosaveAsync(cancellationToken).ConfigureAwait(false);
        if (snapshot is null)
        {
            return;
        }

        await ImportSnapshotCoreAsync(snapshot, acquireMutation: false, cancellationToken).ConfigureAwait(false);
    }

    private Task RestoreLatestAutosaveIfEnabledAsync(CancellationToken cancellationToken)
    {
        return _configuration.RestoreLatestAutosaveOnStart
            ? RestoreLatestAutosaveIfAvailableAsync(cancellationToken)
            : Task.CompletedTask;
    }

    private async Task<OpenCodeSessionSnapshot?> TryLoadLatestAutosaveAsync(CancellationToken cancellationToken)
    {
        if (!CanRestoreFromStorageRoot())
        {
            return null;
        }

        var workspaceAutosaveRoot = GetWorkspaceAutosaveRootDirectory();
        if (workspaceAutosaveRoot is null || !Directory.Exists(workspaceAutosaveRoot))
        {
            return null;
        }

        foreach (var file in EnumerateAutosaveSnapshotFiles(workspaceAutosaveRoot)
                     .OrderByDescending(path => Path.GetFileName(path), StringComparer.Ordinal)
                     .ThenByDescending(path => path, StringComparer.Ordinal))
        {
            var snapshot = await TryReadSnapshotAsync(file, cancellationToken).ConfigureAwait(false);
            if (snapshot is not null)
            {
                return snapshot;
            }
        }

        return null;
    }

    private async Task<OpenCodeSessionSnapshot?> TryReadSnapshotAsync(string filePath, CancellationToken cancellationToken)
    {
        try
        {
            if (new FileInfo(filePath).Length > OpenCodeSessionSnapshotEnvelope.MaxSerializedBytes)
            {
                return null;
            }

            await using var stream = File.OpenRead(filePath);
            var snapshot = await JsonSerializer.DeserializeAsync<OpenCodeSessionSnapshot>(stream, SnapshotJsonOptions, cancellationToken).ConfigureAwait(false);
            if (snapshot is not { SchemaVersion: OpenCodeSessionSnapshot.CurrentSchemaVersion })
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(snapshot.SessionId)
                || string.IsNullOrWhiteSpace(snapshot.WorkspacePath))
            {
                return null;
            }

            var prepared = PrepareSnapshotImport(snapshot);
            return PathsEqual(prepared.Snapshot.WorkspacePath, _normalizedWorkspacePath)
                ? prepared.Snapshot
                : null;
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private async Task MaybeAutosaveAsync(
        OpenCodeSessionSnapshot snapshot,
        CancellationToken cancellationToken,
        string? expectedEventSessionId = null,
        RuntimeEventConnectionOwnership? connectionOwnership = null)
    {
        if (!CanAutosave())
        {
            return;
        }

        try
        {
            var fingerprintSnapshot = snapshot with
            {
                CapturedAtUtc = DateTimeOffset.UnixEpoch,
            };
            EnsureSnapshotSerializedSize(fingerprintSnapshot);
            var fingerprint = JsonSerializer.Serialize(fingerprintSnapshot, SnapshotJsonOptions);
            if (string.Equals(_lastAutosaveFingerprint, fingerprint, StringComparison.Ordinal))
            {
                return;
            }

            var workspaceAutosaveRoot = GetWorkspaceAutosaveRootDirectory();
            var autosaveDirectory = GetSessionAutosaveDirectory();
            if (workspaceAutosaveRoot is null || autosaveDirectory is null)
            {
                return;
            }

            Directory.CreateDirectory(workspaceAutosaveRoot);
            Directory.CreateDirectory(autosaveDirectory);
            var persistedSnapshot = snapshot with
            {
                CapturedAtUtc = DateTimeOffset.UtcNow,
            };
            EnsureSnapshotSerializedSize(persistedSnapshot);
            var filePath = Path.Combine(
                autosaveDirectory,
                $"snapshot-{persistedSnapshot.CapturedAtUtc.UtcDateTime:yyyyMMddTHHmmssfffffffZ}.json");
            var json = JsonSerializer.Serialize(persistedSnapshot, SnapshotJsonOptions);
            await WriteSnapshotAtomicallyAsync(
                filePath,
                json,
                cancellationToken,
                autosaveFingerprint: fingerprint,
                workspaceAutosaveRoot: workspaceAutosaveRoot,
                expectedEventSessionId: expectedEventSessionId,
                connectionOwnership: connectionOwnership).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException) when (
            expectedEventSessionId is not null
            && connectionOwnership is { } retiredOwnership
            && !IsCurrentEventConnectionOwnership(expectedEventSessionId, retiredOwnership))
        {
        }
        catch (Exception ex)
        {
            await PublishAutosaveFailureAsync(
                ex,
                expectedEventSessionId,
                connectionOwnership).ConfigureAwait(false);
        }
    }

    private async Task PublishAutosaveFailureAsync(
        Exception exception,
        string? expectedEventSessionId,
        RuntimeEventConnectionOwnership? connectionOwnership)
    {
        var applicationLockAcquired = false;
        if (expectedEventSessionId is not null && connectionOwnership is { })
        {
            await _eventApplicationLock.WaitAsync(CancellationToken.None).ConfigureAwait(false);
            applicationLockAcquired = true;
        }

        try
        {
            var commit = await MutatePublicStateAsync(
                () =>
                {
                if (expectedEventSessionId is not null && connectionOwnership is { } ownership)
                {
                    if (!IsCurrentEventConnectionOwnership(expectedEventSessionId, ownership))
                    {
                        return false;
                    }
                }

                LastError = $"Autosave failed: {exception.Message}";
                return true;
                },
                CancellationToken.None).ConfigureAwait(false);

            if (expectedEventSessionId is not null && connectionOwnership is { } ownership)
            {
                PublishCommittedProjectionChange(commit.ChangeKind, ownership, expectedEventSessionId);
            }
            else
            {
                NotifyChanged(commit.ChangeKind);
            }
        }
        finally
        {
            if (applicationLockAcquired)
            {
                _eventApplicationLock.Release();
            }
        }
    }

    public async Task<IReadOnlyList<OpenCodeApprovalHistoryRecord>> LoadApprovalHistoryAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        await _approvalHistoryOperationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var records = await LoadApprovalHistoryRecordsAsync(cancellationToken).ConfigureAwait(false);
            lock (_approvalHistorySync)
            {
                _approvalHistory = records;
                return _approvalHistory;
            }
        }
        finally
        {
            _approvalHistoryOperationLock.Release();
        }
    }

    private async Task RecordApprovalDecisionAsync(
        OpenCodeApprovalRequest request,
        OpenCodeApprovalDecision decision,
        CancellationToken cancellationToken = default,
        RuntimeEventWriteAdmission? writeAdmission = null)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(decision);
        if (!string.Equals(request.RequestId, decision.RequestId, StringComparison.Ordinal))
        {
            throw new ArgumentException("The approval decision must target the supplied approval request.", nameof(decision));
        }

        if (string.IsNullOrWhiteSpace(SessionId))
        {
            return;
        }

        var targetSessionId = string.IsNullOrWhiteSpace(request.SessionId) ? SessionId : request.SessionId.Trim();
        var record = CreateApprovalHistoryRecord(request with { SessionId = targetSessionId }, decision);
        var filePath = GetSessionApprovalHistoryFilePath(targetSessionId);
        var pathLock = filePath is null ? null : ApprovalHistoryPathLocks.GetOrAdd(Path.GetFullPath(filePath), static _ => new SemaphoreSlim(1, 1));
        var pathLockAcquired = false;
        await _approvalHistoryOperationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (pathLock is not null)
            {
                await pathLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                pathLockAcquired = true;
            }

            var existingRecords = await LoadApprovalHistoryRecordsAsync(targetSessionId, cancellationToken).ConfigureAwait(false);
            var records = existingRecords
                .Where(existing => !string.Equals(existing.RequestId, record.RequestId, StringComparison.Ordinal))
                .Append(record)
                .OrderBy(existing => existing.RecordedAtUtc)
                .ThenBy(existing => existing.RequestId, StringComparer.Ordinal)
                .ToReadOnly();

            EnsureEventWriteResponseOwnership(writeAdmission);
            if (string.Equals(targetSessionId, SessionId, StringComparison.Ordinal))
            {
                lock (_approvalHistorySync)
                {
                    _approvalHistory = records;
                }
            }

            if (filePath is null || !CanPersistApprovalHistory())
            {
                return;
            }

            var directory = Path.GetDirectoryName(filePath);
            if (string.IsNullOrWhiteSpace(directory))
            {
                return;
            }

            EnsureEventWriteResponseOwnership(writeAdmission);
            Directory.CreateDirectory(directory);
            var document = new ApprovalHistoryDocument(
                ApprovalHistorySchemaVersion,
                GetWorkspaceStorageIdentity(),
                targetSessionId,
                records);
            var json = JsonSerializer.Serialize(document, SnapshotJsonOptions);
            EnsureEventWriteResponseOwnership(writeAdmission);
            await WriteSnapshotAtomicallyAsync(
                filePath,
                json,
                cancellationToken,
                writeAdmission: writeAdmission).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException or InvalidDataException)
        {
            var commit = await MutatePublicStateAsync(
                () =>
                {
                    EnsureEventWriteResponseOwnership(writeAdmission);
                    LastError = $"Approval history persistence failed: {ex.Message}";
                    return true;
                },
                CancellationToken.None).ConfigureAwait(false);
            if (writeAdmission is { } admission)
            {
                EnsureCommittedChangeOwnership(admission);
                PublishCommittedProjectionChange(
                    commit.ChangeKind,
                    admission.ConnectionOwnership,
                    admission.SessionId);
            }
            else
            {
                NotifyChanged(commit.ChangeKind);
            }
            throw new InvalidOperationException(LastError, ex);
        }
        finally
        {
            if (pathLockAcquired)
            {
                pathLock!.Release();
            }

            _approvalHistoryOperationLock.Release();
        }
    }

    private async Task ClearApprovalHistoryForSessionAsync(
        string sessionId,
        CancellationToken cancellationToken)
    {
        var filePath = GetSessionApprovalHistoryFilePath(sessionId);
        var pathLock = filePath is null ? null : ApprovalHistoryPathLocks.GetOrAdd(Path.GetFullPath(filePath), static _ => new SemaphoreSlim(1, 1));
        var pathLockAcquired = false;
        await _approvalHistoryOperationLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (pathLock is not null)
            {
                await pathLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                pathLockAcquired = true;
            }

            lock (_approvalHistorySync)
            {
                _approvalHistory = Array.Empty<OpenCodeApprovalHistoryRecord>();
            }

            if (filePath is null || !CanPersistApprovalHistory(sessionId))
            {
                return;
            }

            var directory = Path.GetDirectoryName(filePath);
            if (string.IsNullOrWhiteSpace(directory))
            {
                return;
            }

            Directory.CreateDirectory(directory);
            var document = new ApprovalHistoryDocument(
                ApprovalHistorySchemaVersion,
                GetWorkspaceStorageIdentity(),
                sessionId,
                Array.Empty<OpenCodeApprovalHistoryRecord>());
            var json = JsonSerializer.Serialize(document, SnapshotJsonOptions);
            await WriteSnapshotAtomicallyAsync(filePath, json, cancellationToken).ConfigureAwait(false);

            try
            {
                File.Delete(filePath);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException or InvalidDataException)
        {
            throw new InvalidOperationException("Failed to clear session approval history before starting a new conversation.", ex);
        }
        finally
        {
            if (pathLockAcquired)
            {
                pathLock!.Release();
            }

            _approvalHistoryOperationLock.Release();
        }
    }

    private async Task<IReadOnlyList<OpenCodeApprovalHistoryRecord>> LoadApprovalHistoryRecordsAsync(CancellationToken cancellationToken)
    {
        return await LoadApprovalHistoryRecordsAsync(SessionId, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<OpenCodeApprovalHistoryRecord>> LoadApprovalHistoryRecordsAsync(
        string sessionId,
        CancellationToken cancellationToken)
    {
        if (!CanPersistApprovalHistory())
        {
            return Array.Empty<OpenCodeApprovalHistoryRecord>();
        }

        var filePath = GetSessionApprovalHistoryFilePath(sessionId);
        if (filePath is null || !File.Exists(filePath))
        {
            return Array.Empty<OpenCodeApprovalHistoryRecord>();
        }

        try
        {
            await using var stream = File.OpenRead(filePath);
            var document = await JsonSerializer.DeserializeAsync<ApprovalHistoryDocument>(stream, SnapshotJsonOptions, cancellationToken).ConfigureAwait(false);
            if (document is null
                || document.SchemaVersion != ApprovalHistorySchemaVersion
                || !string.Equals(document.SessionId, sessionId, StringComparison.Ordinal)
                || !string.Equals(document.WorkspacePath, GetWorkspaceStorageIdentity(), StringComparison.Ordinal)
                || document.Records is null)
            {
                return Array.Empty<OpenCodeApprovalHistoryRecord>();
            }

            return document.Records
                .Where(IsSafeApprovalHistoryRecord)
                .GroupBy(record => record.RequestId, StringComparer.Ordinal)
                .Select(group => group.OrderBy(record => record.RecordedAtUtc).Last())
                .OrderBy(record => record.RecordedAtUtc)
                .ThenBy(record => record.RequestId, StringComparer.Ordinal)
                .ToReadOnly();
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException or UnauthorizedAccessException)
        {
            return Array.Empty<OpenCodeApprovalHistoryRecord>();
        }
    }

    private OpenCodeApprovalHistoryRecord CreateApprovalHistoryRecord(OpenCodeApprovalRequest request, OpenCodeApprovalDecision decision)
    {
        var recordedAt = DateTimeOffset.UtcNow;
        var status = decision.Reply switch
        {
            OpenCodeApprovalReply.Once => OpenCodeApprovalRecordStatus.AllowedOnce,
            OpenCodeApprovalReply.Always => OpenCodeApprovalRecordStatus.AlwaysAllowed,
            OpenCodeApprovalReply.Reject => OpenCodeApprovalRecordStatus.Rejected,
            _ => throw new ArgumentOutOfRangeException(nameof(decision)),
        };

        return new OpenCodeApprovalHistoryRecord(
            TruncateApprovalHistoryText(SanitizeSnapshotOwnedText(request.RequestId) ?? string.Empty) ?? string.Empty,
            TruncateApprovalHistoryText(SanitizeSnapshotOwnedText(request.SessionId) ?? string.Empty) ?? string.Empty,
            TruncateApprovalHistoryText(SanitizeSnapshotOwnedText(request.Permission) ?? string.Empty) ?? string.Empty,
            request.Patterns
                .Where(static pattern => !string.IsNullOrWhiteSpace(pattern))
                .Take(MaxApprovalHistoryPatterns)
                .Select(pattern => TruncateApprovalHistoryText(SanitizeSnapshotOwnedText(pattern) ?? string.Empty) ?? string.Empty)
                .Where(static pattern => !string.IsNullOrWhiteSpace(pattern))
                .ToReadOnly(),
            TruncateApprovalHistoryText(SanitizeSnapshotOwnedText(request.ToolCallId)),
            TruncateApprovalHistoryText(SanitizeSnapshotOwnedText(request.MessageId)),
            status,
            recordedAt)
        {
            Reply = decision.Reply,
            DecisionMessage = TruncateApprovalHistoryText(SanitizeSnapshotOwnedText(decision.Message)),
            ResolvedAtUtc = recordedAt,
        };
    }

    private static bool IsSafeApprovalHistoryRecord(OpenCodeApprovalHistoryRecord record)
    {
        return !string.IsNullOrWhiteSpace(record.RequestId)
               && !string.IsNullOrWhiteSpace(record.SessionId)
               && !string.IsNullOrWhiteSpace(record.Permission)
               && record.Patterns is not null
               && record.Patterns.Count <= MaxApprovalHistoryPatterns
               && record.Patterns.All(IsSafeApprovalHistoryText)
               && IsSafeApprovalHistoryText(record.RequestId)
               && IsSafeApprovalHistoryText(record.SessionId)
               && IsSafeApprovalHistoryText(record.Permission)
               && IsSafeApprovalHistoryText(record.ToolCallId)
               && IsSafeApprovalHistoryText(record.MessageId)
               && IsSafeApprovalHistoryText(record.DecisionMessage)
               && (record.Status is OpenCodeApprovalRecordStatus.AllowedOnce
                   or OpenCodeApprovalRecordStatus.AlwaysAllowed
                   or OpenCodeApprovalRecordStatus.Rejected);
    }

    private static bool IsSafeApprovalHistoryText(string? value)
    {
        return value is null || (value.Length <= MaxApprovalHistoryTextChars && IsSafeSnapshotOwnedText(value));
    }

    private static string? TruncateApprovalHistoryText(string? value)
    {
        return value is { Length: > MaxApprovalHistoryTextChars }
            ? value[..MaxApprovalHistoryTextChars]
            : value;
    }

    private async Task WriteSnapshotAtomicallyAsync(
        string filePath,
        string json,
        CancellationToken cancellationToken,
        string? autosaveFingerprint = null,
        string? workspaceAutosaveRoot = null,
        string? expectedEventSessionId = null,
        RuntimeEventConnectionOwnership? connectionOwnership = null,
        RuntimeEventWriteAdmission? writeAdmission = null)
    {
        var directory = Path.GetDirectoryName(filePath) ?? throw new InvalidOperationException("Snapshot path must include a directory.");
        var tempPath = Path.Combine(directory, $".{Path.GetFileName(filePath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            await using (var stream = new FileStream(
                             tempPath,
                             FileMode.CreateNew,
                             FileAccess.Write,
                             FileShare.None,
                             bufferSize: 16 * 1024,
                             FileOptions.WriteThrough))
            {
                var bytes = Encoding.UTF8.GetBytes(json);
                await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
                stream.Flush(flushToDisk: true);
            }

            var applicationLockAcquired = false;
            if (expectedEventSessionId is not null && connectionOwnership is { })
            {
                await _eventApplicationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                applicationLockAcquired = true;
            }

            try
            {
                EnsureEventWriteResponseOwnership(writeAdmission);
                if (expectedEventSessionId is not null && connectionOwnership is { } ownership)
                {
                    EnsureCurrentEventConnectionOwnership(expectedEventSessionId, ownership);
                }

                File.Move(tempPath, filePath, overwrite: true);
                if (autosaveFingerprint is not null && workspaceAutosaveRoot is not null)
                {
                    _lastAutosaveFingerprint = autosaveFingerprint;
                    TrimWorkspaceAutosaveFiles(workspaceAutosaveRoot, Math.Max(1, _persistenceOptions.MaxAutosaveSnapshots));
                }
            }
            finally
            {
                if (applicationLockAcquired)
                {
                    _eventApplicationLock.Release();
                }
            }
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }
    }

    private bool CanAutosave()
    {
        return _persistenceOptions.Enabled
               && _persistenceOptions.AutosaveEnabled
               && !string.IsNullOrWhiteSpace(_storageRoot);
    }

    private bool CanRestoreFromStorageRoot()
    {
        return _persistenceOptions.Enabled
               && !string.IsNullOrWhiteSpace(_storageRoot);
    }

    private bool CanPersistApprovalHistory()
    {
        return CanPersistApprovalHistory(SessionId);
    }

    private bool CanPersistApprovalHistory(string sessionId)
    {
        return _persistenceOptions.Enabled
               && !string.IsNullOrWhiteSpace(_storageRoot)
               && !string.IsNullOrWhiteSpace(sessionId);
    }

    private string? GetWorkspaceAutosaveRootDirectory()
    {
        if (string.IsNullOrWhiteSpace(_storageRoot))
        {
            return null;
        }

        var workspaceHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(GetWorkspaceStorageIdentity()))).ToLowerInvariant();
        return Path.Combine(_storageRoot, OpenCodeRuntimeFilesystemNames.AppDataDirectoryName, "stable-resume", workspaceHash);
    }

    private string? GetSessionAutosaveDirectory()
    {
        var workspaceAutosaveRoot = GetWorkspaceAutosaveRootDirectory();
        if (workspaceAutosaveRoot is null || string.IsNullOrWhiteSpace(SessionId))
        {
            return null;
        }

        return Path.Combine(workspaceAutosaveRoot, SessionId);
    }

    private string? GetSessionApprovalHistoryFilePath(string sessionId)
    {
        if (string.IsNullOrWhiteSpace(_storageRoot) || string.IsNullOrWhiteSpace(sessionId))
        {
            return null;
        }

        var workspaceHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(GetWorkspaceStorageIdentity()))).ToLowerInvariant();
        return Path.Combine(
            _storageRoot,
            OpenCodeRuntimeFilesystemNames.AppDataDirectoryName,
            "approval-history",
            workspaceHash,
            sessionId.Trim(),
            "approval-history.json");
    }

    private string GetWorkspaceStorageIdentity()
    {
        if (_acquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl)
        {
            return $"managed-wsl:{_executionTarget.Authority}|{_requestWorkspacePath}";
        }

        if (_configuration.ServerEndpoint is null)
        {
            return _normalizedWorkspacePath;
        }

        var endpoint = _configuration.ServerEndpoint;
        var host = string.IsNullOrWhiteSpace(endpoint.IdnHost) ? endpoint.Host : endpoint.IdnHost;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"external:{endpoint.Scheme.ToLowerInvariant()}://{host.ToLowerInvariant()}:{endpoint.Port}|{_requestWorkspacePath}");
    }

    private static void TrimWorkspaceAutosaveFiles(string workspaceAutosaveRoot, int maxSnapshots)
    {
        if (!Directory.Exists(workspaceAutosaveRoot))
        {
            return;
        }

        var filesBySession = EnumerateAutosaveSnapshotFiles(workspaceAutosaveRoot)
            .GroupBy(path => Path.GetDirectoryName(path) ?? workspaceAutosaveRoot, StringComparer.Ordinal)
            .ToArray();
        var protectedLatestBySession = filesBySession
            .Select(group => group
                .OrderByDescending(path => Path.GetFileName(path), StringComparer.Ordinal)
                .ThenByDescending(path => path, StringComparer.Ordinal)
                .First())
            .ToHashSet(StringComparer.Ordinal);
        var additionalKeepCount = Math.Max(0, maxSnapshots - protectedLatestBySession.Count);
        var additionalKept = filesBySession
            .SelectMany(group => group.Where(path => !protectedLatestBySession.Contains(path)))
            .OrderByDescending(path => Path.GetFileName(path), StringComparer.Ordinal)
            .ThenByDescending(path => path, StringComparer.Ordinal)
            .Take(additionalKeepCount)
            .ToHashSet(StringComparer.Ordinal);

        foreach (var file in filesBySession.SelectMany(static group => group))
        {
            if (!protectedLatestBySession.Contains(file) && !additionalKept.Contains(file))
            {
                File.Delete(file);
            }
        }

        foreach (var sessionDirectory in Directory
                     .GetDirectories(workspaceAutosaveRoot, "*", SearchOption.TopDirectoryOnly)
                     .OrderBy(path => path, StringComparer.Ordinal))
        {
            if (!Directory.EnumerateFileSystemEntries(sessionDirectory).Any())
            {
                Directory.Delete(sessionDirectory);
            }
        }
    }

    private static IEnumerable<string> EnumerateAutosaveSnapshotFiles(string workspaceAutosaveRoot)
    {
        return Directory
            .EnumerateFiles(workspaceAutosaveRoot, "snapshot-*.json", SearchOption.AllDirectories)
            .Where(path => string.Equals(Path.GetExtension(path), ".json", StringComparison.OrdinalIgnoreCase));
    }

    private sealed record SnapshotImportPlan(
        OpenCodeSessionSnapshot Snapshot,
        IReadOnlyList<OpenCodeSnapshotNotice> Notices);

    private sealed record ApprovalHistoryDocument(
        int SchemaVersion,
        string WorkspacePath,
        string SessionId,
        IReadOnlyList<OpenCodeApprovalHistoryRecord> Records);

}
