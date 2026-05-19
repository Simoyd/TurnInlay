using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

public sealed partial class OpenCodeRuntimeSession
{
    public async Task<OpenCodeSessionSnapshot> ExportSnapshotAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();

        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureActiveSession();
            if (TryBuildStableSnapshotForCurrentState(State, out var snapshot))
            {
                return snapshot;
            }

            if (_lastRecoverableSnapshot is null)
            {
                throw new InvalidOperationException("There is no recoverable snapshot boundary available to export.");
            }

            var notices = _lastRecoverableSnapshot.RestoreNotices
                .Append(CreateInterruptedNotice(State))
                .ToReadOnly();
            return _lastRecoverableSnapshot with
            {
                CapturedAtUtc = DateTimeOffset.UtcNow,
                CapturedState = State,
                RestoreNotices = notices,
            };
        }
        finally
        {
            _stateLock.Release();
        }
    }

    public async Task ImportSnapshotAsync(OpenCodeSessionSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        ThrowIfDisposed();
        await EnsureActiveSessionAsync(cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        if (snapshot.SchemaVersion != OpenCodeSessionSnapshot.CurrentSchemaVersion)
        {
            throw new NotSupportedException(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Snapshot schema version {0} is not supported. Expected version {1}.",
                    snapshot.SchemaVersion,
                    OpenCodeSessionSnapshot.CurrentSchemaVersion));
        }

        EnsureCanImportSnapshot();

        var importedWorkBoundaries = ValidateImportedWorkBoundaries(snapshot.WorkBoundaries, snapshot.Messages, out var droppedWorkBoundaryFacts)
            ? snapshot.WorkBoundaries
            : Array.Empty<OpenCodeTranscriptWorkBoundary>();
        var notices = BuildImportNotices(snapshot, droppedWorkBoundaryFacts);
        ResetRestoredState();
        ClearWorkBoundaries();

        _restoredMessagePrefix.AddRange(snapshot.Messages);
        _restoredMessagePrefix.AddRange(CreateNoticeMessages(notices));
        _restoredPendingApproval = CreateImportedApproval(snapshot);
        _restoredPendingQuestion = CreateImportedQuestion(snapshot);
        _preferredModel = snapshot.PreferredModel is null
            ? null
            : new OpenCodeModelSelection(
                snapshot.PreferredModel.ProviderId,
                snapshot.PreferredModel.ModelId,
                NormalizeVariant(snapshot.PreferredVariant ?? snapshot.PreferredModel.Variant));
        _preferredAgent = snapshot.PreferredAgent;
        WorkBoundaries = importedWorkBoundaries;
        _hasImportedWorkBoundaryFacts = importedWorkBoundaries.Count > 0;
        UpdateTitle(snapshot.Title);
        LastError = snapshot.LastError;

        RebuildCombinedState();
        UpdateCapabilitiesFromMessages(Messages);
        SetState(snapshot.RestoredState, snapshot.StatusText);
        await CaptureRecoverableBoundaryAsync(cancellationToken).ConfigureAwait(false);

            NotifyChanged(
                OpenCodeSessionChangeKind.Transcript
                | OpenCodeSessionChangeKind.Approval
                | OpenCodeSessionChangeKind.Question
                | OpenCodeSessionChangeKind.State
                | OpenCodeSessionChangeKind.ToolActivity
                | OpenCodeSessionChangeKind.Capabilities
                | OpenCodeSessionChangeKind.Title);
    }

    private void EnsureCanImportSnapshot()
    {
        if (State is OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForTool or OpenCodeSessionState.Cancelling
            || _upstreamBusy
            || _liveMessages.Count > 0
            || _restoredMessagePrefix.Count > 0
            || _livePendingApproval is not null
            || _livePendingQuestion is not null
            || _restoredPendingApproval is not null
            || _restoredPendingQuestion is not null)
        {
            throw new InvalidOperationException("Snapshot import requires a fresh, quiescent built-in runtime session.");
        }
    }

    private static bool ValidateImportedWorkBoundaries(
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> workBoundaries,
        IReadOnlyList<OpenCodeMessage> messages,
        out bool droppedWorkBoundaryFacts)
    {
        droppedWorkBoundaryFacts = false;
        if (workBoundaries.Count == 0)
        {
            return true;
        }

        var messagesById = new Dictionary<string, OpenCodeMessage>(StringComparer.Ordinal);
        var indexById = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var index = 0; index < messages.Count; index++)
        {
            var message = messages[index];
            if (string.IsNullOrWhiteSpace(message.Id)
                || !messagesById.TryAdd(message.Id, message)
                || !indexById.TryAdd(message.Id, index))
            {
                droppedWorkBoundaryFacts = true;
                return false;
            }
        }

        var valid = workBoundaries.All(boundary => ValidateImportedWorkBoundary(boundary, messagesById, indexById));
        droppedWorkBoundaryFacts = !valid;
        return valid;
    }

    private static bool ValidateImportedWorkBoundary(
        OpenCodeTranscriptWorkBoundary boundary,
        IReadOnlyDictionary<string, OpenCodeMessage> messagesById,
        IReadOnlyDictionary<string, int> indexById)
    {
        if (string.IsNullOrWhiteSpace(boundary.WorkId)
            || string.IsNullOrWhiteSpace(boundary.StartMessageId)
            || !messagesById.TryGetValue(boundary.StartMessageId, out var startMessage)
            || startMessage.Role != OpenCodeMessageRole.User)
        {
            return false;
        }

        var startIndex = indexById[boundary.StartMessageId];
        var finalOutputMessageId = boundary.FinalOutputMessageId;
        if (boundary.Status == OpenCodeTranscriptWorkBoundaryStatus.Complete)
        {
            if (string.IsNullOrWhiteSpace(finalOutputMessageId)
                || !messagesById.TryGetValue(finalOutputMessageId, out var finalMessage)
                || finalMessage.Role == OpenCodeMessageRole.User
                || !IsTerminalAssistantTurnMessage(finalMessage)
                || indexById[finalOutputMessageId] <= startIndex)
            {
                return false;
            }
        }

        var finalIndex = string.IsNullOrWhiteSpace(finalOutputMessageId) || !indexById.TryGetValue(finalOutputMessageId, out var parsedFinalIndex)
            ? -1
            : parsedFinalIndex;
        if (!ValidateOperationalMessageIds(boundary.IntermediateMessageIds, messagesById, indexById, startIndex, finalIndex)
            || !ValidateCompactionBoundaryMessageIds(boundary.CompactionBoundaryMessageIds, messagesById, indexById, startIndex, finalIndex))
        {
            return false;
        }

        if (boundary.Status == OpenCodeTranscriptWorkBoundaryStatus.Complete
            && IsImplicitTerminalAssistantTurnMessage(messagesById[finalOutputMessageId!])
            && DuplicatesIntermediateAssistantText(finalOutputMessageId!, boundary.IntermediateMessageIds, messagesById))
        {
            return false;
        }

        if (boundary.CompactionCollapse is not null
            && !ValidateImportedCompactionCollapse(boundary.CompactionCollapse, messagesById, indexById, startIndex, finalIndex))
        {
            return false;
        }

        return boundary.Status != OpenCodeTranscriptWorkBoundaryStatus.Complete
               || HasValidFinalOutputParent(
                   boundary.StartMessageId,
                   finalOutputMessageId!,
                   boundary.CompactionCollapse,
                   messagesById,
                   indexById,
                   startIndex,
                   finalIndex);
    }

    private static bool ValidateImportedCompactionCollapse(
        OpenCodeTranscriptCompactionCollapse collapse,
        IReadOnlyDictionary<string, OpenCodeMessage> messagesById,
        IReadOnlyDictionary<string, int> indexById,
        int startIndex,
        int finalIndex)
    {
        return collapse.IsComplete
               && messagesById.TryGetValue(collapse.CompactionMessageId, out var compactionMessage)
               && compactionMessage.Parts.OfType<OpenCodeCompactionMessagePart>().Any()
               && messagesById.TryGetValue(collapse.SummaryMessageId, out var summaryMessage)
               && summaryMessage.Role == OpenCodeMessageRole.Assistant
               && summaryMessage.Metadata.IsSummaryMessage
               && ValidateOperationalMessageIds(collapse.PreCompactionMessageIds, messagesById, indexById, startIndex, finalIndex)
               && ValidateOperationalMessageIds(collapse.PostCompactionMessageIds, messagesById, indexById, startIndex, finalIndex)
               && ValidatePromptMessageIds(collapse.SyntheticPromptMessageIds, messagesById, indexById, startIndex, finalIndex)
               && ValidatePromptMessageIds(collapse.ReplayPromptMessageIds, messagesById, indexById, startIndex, finalIndex);
    }

    private IReadOnlyList<OpenCodeSnapshotNotice> BuildImportNotices(OpenCodeSessionSnapshot snapshot, bool droppedWorkBoundaryFacts)
    {
        var notices = snapshot.RestoreNotices.ToList();
        if (droppedWorkBoundaryFacts)
        {
            notices.Add(new OpenCodeSnapshotNotice(
                "work-boundary-facts-dropped",
                "Imported work-boundary facts were missing, stale, or inconsistent with the restored transcript. Raw transcript messages were restored instead."));
        }

        if (!PathsEqual(snapshot.WorkspacePath, _normalizedWorkspacePath))
        {
            notices.Add(new OpenCodeSnapshotNotice(
                "workspace-mismatch",
                $"The snapshot workspace '{snapshot.WorkspacePath}' does not match the active workspace '{_normalizedWorkspacePath}'. Relative restore fidelity may be reduced, but the import still succeeded."));
        }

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

    private OpenCodeApprovalRequest? CreateImportedApproval(OpenCodeSessionSnapshot snapshot)
    {
        if (snapshot.RestoredState != OpenCodeSessionState.WaitingForApproval || snapshot.PendingApproval is null)
        {
            return null;
        }

        return snapshot.PendingApproval with
        {
            SessionId = SessionId,
        };
    }

    private OpenCodeQuestionRequest? CreateImportedQuestion(OpenCodeSessionSnapshot snapshot)
    {
        if (snapshot.RestoredState != OpenCodeSessionState.WaitingForApproval || snapshot.PendingQuestion is null)
        {
            return null;
        }

        return snapshot.PendingQuestion with
        {
            SessionId = SessionId,
        };
    }

    private static bool HasSnapshotCapabilities(OpenCodeSessionCapabilities capabilities)
    {
        return capabilities.SupportsModelSelection
               || capabilities.SupportsVariantSelection
               || capabilities.SupportsMarkdown
               || capabilities.SupportsReasoning
               || capabilities.SupportsCompactionMarkers
               || capabilities.SupportsApprovalHandling
               || capabilities.SupportsDiagnostics
               || capabilities.SupportsMessageActions
               || capabilities.SupportsAgentSelection
               || capabilities.SupportsAgentMentions
               || capabilities.SupportsFileMentions
               || capabilities.SupportsSlashCommands
               || capabilities.SupportsShellCommands
               || capabilities.SupportsChildSessions
               || capabilities.SupportsCompactionRecall
               || capabilities.SupportsAuthoritativeWorkBoundaries
               || capabilities.SupportsRuntimeActions
               || capabilities.SupportsTaskProgress
               || capabilities.SupportsStagedContext
               || capabilities.SupportsVisibleContextHistory
               || capabilities.SupportsSessionCatalog
               || capabilities.VisibleContextHistoryRouteState != OpenCodeRuntimeRouteSupport.Unknown
               || capabilities.StagedContextRouteState != OpenCodeRuntimeRouteSupport.Unknown
               || capabilities.CompactionRecallRouteState != OpenCodeRuntimeRouteSupport.Unknown
               || capabilities.AuthoritativeWorkBoundariesRouteState != OpenCodeRuntimeRouteSupport.Unknown
               || capabilities.TaskProgressRouteState != OpenCodeRuntimeRouteSupport.Unknown
               || capabilities.SessionCatalogRouteState != OpenCodeRuntimeRouteSupport.Unknown
               || capabilities.AvailableModels.Count > 0
               || capabilities.CurrentModel is not null
               || capabilities.AvailableVariants.Count > 0
               || !string.IsNullOrWhiteSpace(capabilities.CurrentVariant)
               || capabilities.AvailableAgents.Count > 0
               || capabilities.CurrentAgent is not null
               || capabilities.AvailableCommands.Count > 0
               || capabilities.ChildSessions.Count > 0
               || capabilities.RuntimeActions.Count > 0
               || capabilities.TodoItems.Count > 0;
    }

    private OpenCodeSessionCapabilities NormalizeImportedRouteCapabilities(OpenCodeSessionCapabilities capabilities)
    {
        var currentCommands = IsRouteSupported(_routeSupport.CommandList)
            ? Capabilities.AvailableCommands
            : Array.Empty<OpenCodeCommandOption>();

        return capabilities with
        {
            SupportsSlashCommands = currentCommands.Count > 0,
            SupportsVisibleContextHistory = false,
            SupportsStagedContext = false,
            SupportsCompactionRecall = false,
            SupportsAuthoritativeWorkBoundaries = false,
            SupportsTaskProgress = false,
            SupportsSessionCatalog = false,
            VisibleContextHistoryRouteState = OpenCodeRuntimeRouteSupport.Unknown,
            StagedContextRouteState = OpenCodeRuntimeRouteSupport.Unknown,
            CompactionRecallRouteState = OpenCodeRuntimeRouteSupport.Unknown,
            AuthoritativeWorkBoundariesRouteState = OpenCodeRuntimeRouteSupport.Unknown,
            TaskProgressRouteState = OpenCodeRuntimeRouteSupport.Unknown,
            SessionCatalogRouteState = OpenCodeRuntimeRouteSupport.Unknown,
            AvailableCommands = currentCommands,
            TodoItems = Array.Empty<OpenCodeTodoItem>(),
        };
    }

    private async Task CaptureRecoverableBoundaryAsync(CancellationToken cancellationToken)
    {
        OpenCodeSessionSnapshot? snapshot;
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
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

        await MaybeAutosaveAsync(snapshot, cancellationToken).ConfigureAwait(false);
    }

    private OpenCodeSessionSnapshot? CaptureRecoverableBoundaryUnderStateLock()
    {
        if (!TryBuildStableSnapshotForCurrentState(State, out var snapshot))
        {
            return null;
        }

        _lastRecoverableSnapshot = snapshot;
        return snapshot;
    }

    private bool TryBuildStableSnapshotForCurrentState(OpenCodeSessionState capturedState, out OpenCodeSessionSnapshot snapshot)
    {
        snapshot = default!;
        if (capturedState is not OpenCodeSessionState.Ready and not OpenCodeSessionState.WaitingForApproval)
        {
            return false;
        }

        var restoredState = capturedState;
        var statusText = capturedState == OpenCodeSessionState.Ready ? "Ready" : StatusText;
        OpenCodeApprovalRequest? pendingApproval = null;
        OpenCodeQuestionRequest? pendingQuestion = null;
        var notices = new List<OpenCodeSnapshotNotice>();

        if (capturedState == OpenCodeSessionState.WaitingForApproval)
        {
            if (PendingApproval is not null)
            {
                if (IsApprovalRestorable(PendingApproval))
                {
                    pendingApproval = PendingApproval;
                }
                else
                {
                    restoredState = OpenCodeSessionState.Ready;
                    statusText = "Ready";
                    notices.Add(new OpenCodeSnapshotNotice(
                        "pending-approval-downgraded",
                        "The pending approval could not be restored safely and was downgraded to a ready boundary."));
                }
            }
            else if (PendingQuestion is not null)
            {
                if (IsQuestionRestorable(PendingQuestion))
                {
                    pendingQuestion = PendingQuestion;
                }
                else
                {
                    restoredState = OpenCodeSessionState.Ready;
                    statusText = "Ready";
                    notices.Add(new OpenCodeSnapshotNotice(
                        "pending-question-downgraded",
                        "The pending question could not be restored safely and was downgraded to a ready boundary."));
                }
            }
            else
            {
                return false;
            }
        }

        snapshot = BuildStableSnapshot(capturedState, restoredState, statusText, pendingApproval, pendingQuestion, notices.ToReadOnly());
        return true;
    }

    private OpenCodeSessionSnapshot BuildStableSnapshot(
        OpenCodeSessionState capturedState,
        OpenCodeSessionState restoredState,
        string statusText,
        OpenCodeApprovalRequest? pendingApproval,
        OpenCodeQuestionRequest? pendingQuestion,
        IReadOnlyList<OpenCodeSnapshotNotice> restoreNotices)
    {
        var model = _preferredModel
            ?? Messages.LastOrDefault(message => message.Metadata.Model is not null)?.Metadata.Model
            ?? Capabilities.CurrentModel;
        var variant = model?.Variant ?? Capabilities.CurrentVariant;

        return new OpenCodeSessionSnapshot(
            OpenCodeSessionSnapshot.CurrentSchemaVersion,
            SessionId,
            DateTimeOffset.UtcNow,
            _normalizedWorkspacePath,
            capturedState,
            restoredState,
            statusText,
            LastError,
            Messages,
            ToolActivities,
            Capabilities,
            model,
            variant,
            _preferredAgent,
            pendingApproval,
            pendingQuestion,
            BuildCheckpointReferences(Messages),
            restoreNotices,
            Title)
        {
            WorkBoundaries = WorkBoundaries,
        };
    }

    private static bool IsApprovalRestorable(OpenCodeApprovalRequest request)
    {
        return !string.IsNullOrWhiteSpace(request.RequestId)
               && !string.IsNullOrWhiteSpace(request.Permission);
    }

    private static bool IsQuestionRestorable(OpenCodeQuestionRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.RequestId) || request.Questions.Count == 0)
        {
            return false;
        }

        return request.Questions.All(prompt =>
            !string.IsNullOrWhiteSpace(prompt.Question)
            && (prompt.AllowsCustomAnswer || prompt.Options.Any(option => !string.IsNullOrWhiteSpace(option.Label))));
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

        await ImportSnapshotAsync(snapshot, cancellationToken).ConfigureAwait(false);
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

        foreach (var file in Directory
                     .EnumerateFiles(workspaceAutosaveRoot, "snapshot-*.json", SearchOption.AllDirectories)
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

    private static async Task<OpenCodeSessionSnapshot?> TryReadSnapshotAsync(string filePath, CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = File.OpenRead(filePath);
            var snapshot = await JsonSerializer.DeserializeAsync<OpenCodeSessionSnapshot>(stream, SnapshotJsonOptions, cancellationToken).ConfigureAwait(false);
            return snapshot is { SchemaVersion: OpenCodeSessionSnapshot.CurrentSchemaVersion }
                ? snapshot
                : null;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private async Task MaybeAutosaveAsync(OpenCodeSessionSnapshot snapshot, CancellationToken cancellationToken)
    {
        if (!CanAutosave())
        {
            return;
        }

        try
        {
            var fingerprint = JsonSerializer.Serialize(snapshot with
            {
                CapturedAtUtc = DateTimeOffset.UnixEpoch,
            }, SnapshotJsonOptions);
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
            var filePath = Path.Combine(
                autosaveDirectory,
                $"snapshot-{persistedSnapshot.CapturedAtUtc.UtcDateTime:yyyyMMddTHHmmssfffffffZ}.json");
            var json = JsonSerializer.Serialize(persistedSnapshot, SnapshotJsonOptions);
            await File.WriteAllTextAsync(filePath, json, cancellationToken).ConfigureAwait(false);

            _lastAutosaveFingerprint = fingerprint;
            TrimWorkspaceAutosaveFiles(workspaceAutosaveRoot, Math.Max(1, _persistenceOptions.MaxAutosaveSnapshots));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            LastError = $"Autosave failed: {ex.Message}";
            NotifyChanged(OpenCodeSessionChangeKind.Error);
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

    private string? GetWorkspaceAutosaveRootDirectory()
    {
        if (string.IsNullOrWhiteSpace(_storageRoot))
        {
            return null;
        }

        var workspaceHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(_normalizedWorkspacePath))).ToLowerInvariant();
        return Path.Combine(_storageRoot, "OpenCodeAvalonia", "stable-resume", workspaceHash);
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

    private static void TrimWorkspaceAutosaveFiles(string workspaceAutosaveRoot, int maxSnapshots)
    {
        if (!Directory.Exists(workspaceAutosaveRoot))
        {
            return;
        }

        foreach (var file in Directory
                     .GetFiles(workspaceAutosaveRoot, "snapshot-*.json", SearchOption.AllDirectories)
                     .OrderByDescending(path => Path.GetFileName(path), StringComparer.Ordinal)
                     .ThenByDescending(path => path, StringComparer.Ordinal)
                     .Skip(maxSnapshots))
        {
            File.Delete(file);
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
}
