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
    private const int SnapshotSerializedLimitBytes = 8 * 1024 * 1024;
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

            var notices = _lastRecoverableSnapshot.RestoreNotices
                .Append(CreateInterruptedNotice(State))
                .ToReadOnly();
            var interruptedSnapshot = _lastRecoverableSnapshot with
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
        var eventApplicationLockAcquired = false;
        await _eventApplicationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        eventApplicationLockAcquired = true;
        try
        {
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
            try
            {
            var retiredEventSubscription = DetachEventLoopForSessionChange();
            if (retiredEventSubscription is not null)
            {
                await retiredEventSubscription.DisposeAsync().ConfigureAwait(false);
            }

            SessionId = snapshot.SessionId;
            _refreshGeneration++;
            await StartEventLoopIfNeededAsync(cancellationToken).ConfigureAwait(false);
            switchedSubscription = true;

            using var sessionDocument = await SendAndReadBoundedDocumentAsync(
            HttpMethod.Get,
            $"/session/{Uri.EscapeDataString(snapshot.SessionId)}",
            64 * 1024,
            null,
            cancellationToken).ConfigureAwait(false);
        var sessionInfo = ParseSessionInfo(sessionDocument.RootElement);
        if (!IsSessionInfoInWorkspace(sessionInfo))
        {
            throw new InvalidOperationException("The snapshot source session belongs to a different workspace.");
        }

        var candidate = await LoadTranscriptWindowSnapshotAsync(snapshot.SessionId, cancellationToken).ConfigureAwait(false);

        if (candidate.Window is not { Status: OpenCodeTranscriptWindowStatus.Complete } candidateWindow
            || !string.Equals(candidateWindow.SourceGeneration, snapshot.SourceGeneration, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The snapshot source generation is missing, stale, or was recreated.");
        }

        var statusTask = LoadSessionStatusAsync(cancellationToken, snapshot.SessionId);
        var approvalTask = LoadPendingApprovalAsync(
            cancellationToken,
            suppressRoutedChildApprovalReuse: true,
            targetSessionId: snapshot.SessionId,
            allowPersistedReuse: false);
        var questionTask = LoadPendingQuestionAsync(cancellationToken, snapshot.SessionId);
        await Task.WhenAll(statusTask, approvalTask, questionTask).ConfigureAwait(false);
        var stagedStatus = statusTask.Result;
        var stagedApprovals = approvalTask.Result;
        var stagedQuestions = questionTask.Result;

        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ResetRestoredState();
            ClearWorkBoundaries();
            ApplySessionInfo(sessionInfo);
            var noticeMessages = CreateNoticeMessages(prepared.Notices);
            _liveMessages = candidate.Messages;
            _localPresentationMessages = noticeMessages;
            _livePartIdsByMessageId = candidate.PartIdsByMessageId.ToDictionary(
                pair => pair.Key,
                pair => pair.Value.ToList(),
                StringComparer.Ordinal);
            TranscriptWindow = candidateWindow;
            WorkBoundaries = candidate.WorkBoundaries ?? Array.Empty<OpenCodeTranscriptWorkBoundary>();
            SetRouteState(RuntimeRoute.CompactionRecall, OpenCodeRuntimeRouteSupport.Supported, notify: false);
            SetRouteState(
                RuntimeRoute.AuthoritativeWorkBoundary,
                candidate.WorkBoundaryFactsValid
                    ? OpenCodeRuntimeRouteSupport.Supported
                    : OpenCodeRuntimeRouteSupport.Unknown,
                notify: false);
            _preferredModel = snapshot.PreferredModel is null
                ? null
                : new OpenCodeModelSelection(
                    snapshot.PreferredModel.ProviderId,
                    snapshot.PreferredModel.ModelId,
                    NormalizeVariant(snapshot.PreferredVariant ?? snapshot.PreferredModel.Variant));
            _hasExplicitPreferredModel = _preferredModel is not null;
            _preferredAgent = string.IsNullOrWhiteSpace(snapshot.PreferredAgent) ? null : snapshot.PreferredAgent.Trim();
            _hasExplicitPreferredAgent = _preferredAgent is not null;
            UpdateTitle(snapshot.Title ?? sessionInfo.Title);
            LastError = snapshot.LastError;
            _livePendingApproval = stagedApprovals.Active;
            _liveRoutedChildPendingApprovals = SelectSafeRoutedChildApprovals(stagedApprovals.Requests);
            _livePendingQuestion = stagedQuestions.Active;
            _liveRoutedChildPendingQuestions = SelectSafeRoutedChildQuestions(stagedQuestions.Requests);
            RefreshRoutedChildPendingInteractionOrder();
            RebuildCombinedState();
            UpdateCapabilitiesFromMessages(Messages);
            SetState(OpenCodeSessionState.Ready, snapshot.StatusText);
            _ = ApplyStatus(stagedStatus, out _);
            RebuildCombinedState();
        }
        finally
        {
            _stateLock.Release();
        }

        await _stagedContextOperationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await ReconcileStagedContextsAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _stagedContextOperationLock.Release();
        }

        _eventApplicationLock.Release();
        eventApplicationLockAcquired = false;
        await RefreshInitialSessionBaselineAsync(cancellationToken).ConfigureAwait(false);
        mutation.ThrowIfTerminalBoundaryCrossed();
        OpenCodeGlobalEventSubscription? targetSubscription;
        lock (_eventLoopSync)
        {
            targetSubscription = _globalEventSubscription;
        }

        if (targetSubscription is not null)
        {
            var publicationWatermark = targetSubscription.CaptureEnqueuedWatermark();
            await targetSubscription.WaitForAppliedWatermarkAsync(publicationWatermark, cancellationToken).ConfigureAwait(false);
        }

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
            catch (OperationCanceledException) when (Volatile.Read(ref _disposeStarted) != 0)
            {
                throw;
            }
            catch
            {
            if (switchedSubscription)
            {
                var failedSubscription = DetachEventLoopForSessionChange();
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
            }

            await _stateLock.WaitAsync(CancellationToken.None).ConfigureAwait(false);
            try
            {
                ClearActiveSessionState();
                const string error = "Snapshot import failed before a complete target-session baseline could be published.";
                LastError = error;
                _terminalRuntimeFailure = new InvalidOperationException(error);
                Interlocked.Increment(ref _terminalGeneration);
                _mutationAdmissionCts.Cancel();
                SetState(OpenCodeSessionState.Faulted, error);
                NotifyChanged(OpenCodeSessionChangeKind.All | OpenCodeSessionChangeKind.Error);
            }
            finally
            {
                _stateLock.Release();
            }

                throw;
            }
            finally
            {
                _sessionLifecycleLock.Release();
                EndNotificationSuppression();
            }
        }
        finally
        {
            if (eventApplicationLockAcquired)
            {
                _eventApplicationLock.Release();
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
            Messages = snapshot.Messages ?? Array.Empty<OpenCodeMessage>(),
            ToolActivities = snapshot.ToolActivities ?? Array.Empty<OpenCodeToolActivity>(),
            Capabilities = snapshot.Capabilities ?? OpenCodeSessionCapabilities.Empty,
            WorkBoundaries = snapshot.WorkBoundaries ?? Array.Empty<OpenCodeTranscriptWorkBoundary>(),
            RestoreNotices = snapshot.RestoreNotices ?? Array.Empty<OpenCodeSnapshotNotice>(),
            CheckpointReferences = snapshot.CheckpointReferences ?? Array.Empty<OpenCodeSnapshotCheckpointReference>(),
        };
        ValidateSnapshotStructure(snapshot);
        ValidateSnapshotOwnedMetadataSafety(snapshot);
        if (snapshot.Messages.Count > 0
            || snapshot.ToolActivities.Count > 0
            || HasSnapshotCapabilities(snapshot.Capabilities)
            || snapshot.PendingApproval is not null
            || snapshot.PendingQuestion is not null
            || snapshot.WorkBoundaries.Count > 0)
        {
            throw new InvalidDataException("Body-free snapshot schema 2 cannot contain transcript or actionable state.");
        }

        RequireText(snapshot.SessionId, "SessionId");
        RequireText(snapshot.WorkspacePath, "WorkspacePath");
        RequireText(snapshot.SourceGeneration, "SourceGeneration");
        var notices = SanitizeSnapshotNotices(BuildImportNotices(snapshot));
        return new SnapshotImportPlan(snapshot, Array.Empty<OpenCodeTranscriptWorkBoundary>(), notices);
    }

    private static OpenCodeSessionSnapshot MaterializeImportedPresentationFacts(OpenCodeSessionSnapshot snapshot)
    {
        return snapshot with
        {
            Messages = snapshot.Messages.Select(message => message with
            {
                Parts = message.Parts.Select(part => part is OpenCodeToolMessagePart tool
                    ? MaterializeImportedToolPresentation(tool)
                    : part).ToArray(),
            }).ToArray(),
        };
    }

    private static OpenCodeToolMessagePart MaterializeImportedToolPresentation(OpenCodeToolMessagePart tool)
    {
        var displayDescriptor = tool.DisplayDescriptor;
        if (displayDescriptor is null
            && OpenCodeToolIdentity.Is(tool.ToolName, "apply_patch"))
        {
            displayDescriptor = CreatePatchProgressDisplayDescriptor(tool.Status, ReadImportedPatchText(tool.Input));
        }

        return tool with
        {
            PresentationFacts = ParseImportedToolPresentationFacts(tool),
            DisplayDescriptor = displayDescriptor,
        };
    }

    private static string? ReadImportedPatchText(string? input)
    {
        if (string.IsNullOrWhiteSpace(input) || Encoding.UTF8.GetByteCount(input) > 64 * 1024)
        {
            return null;
        }

        var trimmed = input.Trim();
        if (trimmed.StartsWith("*** Begin Patch", StringComparison.Ordinal))
        {
            return trimmed;
        }

        try
        {
            using var document = JsonDocument.Parse(trimmed, new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = 16,
            });
            return document.RootElement.ValueKind == JsonValueKind.Object
                ? ReadImportedSingleString(document.RootElement, "patchText")
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static OpenCodeToolPresentationFacts ParseImportedToolPresentationFacts(OpenCodeToolMessagePart tool)
    {
        var canonicalId = OpenCodeToolIdentity.Canonicalize(tool.ToolName);
        if (string.IsNullOrWhiteSpace(tool.Input) || Encoding.UTF8.GetByteCount(tool.Input) > 64 * 1024)
        {
            return new OpenCodeToolPresentationFacts
            {
                TaskInputClassification = canonicalId == "task"
                    ? OpenCodeTaskInputClassification.Malformed
                    : OpenCodeTaskInputClassification.Unknown,
            };
        }

        try
        {
            using var document = JsonDocument.Parse(tool.Input, new JsonDocumentOptions
            {
                AllowTrailingCommas = false,
                CommentHandling = JsonCommentHandling.Disallow,
                MaxDepth = 16,
            });
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return new OpenCodeToolPresentationFacts
                {
                    TaskInputClassification = canonicalId == "task"
                        ? OpenCodeTaskInputClassification.Malformed
                        : OpenCodeTaskInputClassification.Unknown,
                };
            }

            var root = document.RootElement;
            var filePath = canonicalId is "read" or "write" or "edit" ? ReadImportedFilePath(root) : null;
            var query = canonicalId == "websearch"
                ? OpenCodeToolPresentationFacts.NormalizeString(ReadImportedSingleString(root, "query"))
                : null;
            var inputAgent = canonicalId == "task" ? ReadImportedTaskInputAgent(root) : (null, OpenCodeTaskInputAgentProvenance.Absent);
            return new OpenCodeToolPresentationFacts
            {
                Description = ReadImportedSingleString(root, "description"),
                Command = ReadImportedSingleString(root, "command"),
                Pattern = ReadImportedSingleString(root, "pattern"),
                Path = canonicalId is "glob" or "grep" ? ReadImportedSingleString(root, "path") : null,
                FilePath = filePath,
                Url = ReadImportedSingleString(root, "url"),
                Query = query,
                SearchProvider = query is null || HasUnsupportedWebSearchProviderAlias(root)
                    ? null
                    : NormalizeWebSearchProvider(ReadImportedSingleString(root, "provider")),
                Name = ReadImportedSingleString(root, "name"),
                SubagentType = inputAgent.Item1,
                InputAgentProvenance = inputAgent.Item2,
                Offset = canonicalId == "read" && filePath is not null ? ReadImportedSingleInt64(root, "offset") : null,
                Limit = canonicalId == "read" && filePath is not null ? ReadImportedSingleInt64(root, "limit") : null,
                ReplaceAll = canonicalId == "edit" && filePath is not null ? ReadImportedSingleBoolean(root, "replaceAll") : null,
                Background = ReadImportedSingleBoolean(root, "background"),
                BackgroundMalformed = ImportedBooleanMalformed(root, "background"),
                QuestionCount = canonicalId == "question" ? ReadImportedArrayLength(root, "questions") : null,
                TaskInputClassification = canonicalId == "task"
                    ? ClassifyTaskInputSource(root, out _)
                    : OpenCodeTaskInputClassification.Unknown,
            };
        }
        catch (JsonException)
        {
            return new OpenCodeToolPresentationFacts
            {
                TaskInputClassification = canonicalId == "task"
                    ? OpenCodeTaskInputClassification.Malformed
                    : OpenCodeTaskInputClassification.Unknown,
            };
        }
    }


    private static (string? Agent, OpenCodeTaskInputAgentProvenance Provenance) ReadImportedTaskInputAgent(JsonElement root)
    {
        var values = new List<string>();
        foreach (var name in new[] { "subagent_type", "subagentType", "agent" })
        {
            if (!TryGetSingleProperty(root, name, out var value, out var duplicate))
            {
                continue;
            }

            if (duplicate || value.ValueKind != JsonValueKind.String)
            {
                return (null, OpenCodeTaskInputAgentProvenance.Malformed);
            }

            var normalized = NormalizeTaskAgent(value.GetString());
            if (normalized.Length == 0)
            {
                return (null, OpenCodeTaskInputAgentProvenance.Malformed);
            }

            values.Add(normalized);
        }

        if (values.Count == 0)
        {
            return (null, OpenCodeTaskInputAgentProvenance.Absent);
        }

        if (values.Skip(1).Any(value => !string.Equals(value, values[0], StringComparison.OrdinalIgnoreCase)))
        {
            return (null, OpenCodeTaskInputAgentProvenance.Malformed);
        }

        return (values[0], OpenCodeTaskInputAgentProvenance.Valid);
    }

    private static string? ReadImportedSingleString(JsonElement root, string name)
    {
        return TryGetSingleProperty(root, name, out var value, out var duplicate)
            && !duplicate
            && value.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(value.GetString())
                ? value.GetString()!.Trim()
                : null;
    }

    private static string? ReadImportedFilePath(JsonElement root)
    {
        return ReadFilePathSource(root, out var present, out var malformed) is { } path && present && !malformed
            ? path
            : null;
    }

    private static long? ReadImportedSingleInt64(JsonElement root, string name)
    {
        return TryGetSingleProperty(root, name, out var value, out var duplicate)
            && !duplicate
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetInt64(out var result)
                ? result
                : null;
    }

    private static bool? ReadImportedSingleBoolean(JsonElement root, string name)
    {
        return TryGetSingleProperty(root, name, out var value, out var duplicate) && !duplicate
            ? value.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => null,
            }
            : null;
    }

    private static bool ImportedBooleanMalformed(JsonElement root, string name)
    {
        return TryGetSingleProperty(root, name, out var value, out var duplicate)
            && (duplicate || value.ValueKind is not (JsonValueKind.True or JsonValueKind.False));
    }

    private static int? ReadImportedArrayLength(JsonElement root, string name)
    {
        if (!TryGetSingleProperty(root, name, out var value, out var duplicate)
            || duplicate
            || value.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var count = value.GetArrayLength();
        return count <= 256 ? count : null;
    }

    private static OpenCodeSessionSnapshot StripSnapshotEphemeralFacts(OpenCodeSessionSnapshot snapshot)
    {
        return snapshot with
        {
            Messages = snapshot.Messages?.Select(message => message is null
                ? null!
                : message with
                {
                    Parts = message.Parts?.Select(part => part is null ? null! : StripMessagePartEphemeralFacts(part)).ToArray()!,
                }).ToArray()!,
            Capabilities = snapshot.Capabilities is null
                ? null!
                : snapshot.Capabilities with
                {
                    ChildSessions = snapshot.Capabilities.ChildSessions?
                        .Select(static child => child is null ? null! : child with { TaskOrigin = null, TaskOriginAmbiguous = false })
                        .ToArray()!,
                },
        };
    }

    private static OpenCodeMessagePart StripMessagePartEphemeralFacts(OpenCodeMessagePart part)
    {
        return part switch
        {
            OpenCodeToolMessagePart tool => tool with { PresentationFacts = null },
            OpenCodeChildSessionMessagePart child => child with
            {
                Reference = child.Reference with { TaskOrigin = null, TaskOriginAmbiguous = false },
            },
            _ => part,
        };
    }

    private static void ValidateSnapshotStructure(OpenCodeSessionSnapshot snapshot)
    {
        RequireText(snapshot.SessionId, "SessionId");
        RequireText(snapshot.WorkspacePath, "WorkspacePath");
        RequireText(snapshot.StatusText, "StatusText");
        RequireNotNull(snapshot.Messages, "Messages");
        RequireNotNull(snapshot.ToolActivities, "ToolActivities");
        RequireNotNull(snapshot.Capabilities, "Capabilities");
        RequireNotNull(snapshot.CheckpointReferences, "CheckpointReferences");
        RequireNotNull(snapshot.RestoreNotices, "RestoreNotices");
        RequireNotNull(snapshot.WorkBoundaries, "WorkBoundaries");

        var messageIds = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < snapshot.Messages.Count; index++)
        {
            var message = RequireNotNull(snapshot.Messages[index], $"Messages[{index}]");
            RequireText(message.Id, $"Messages[{index}].Id");
            if (!messageIds.Add(message.Id))
            {
                throw new InvalidDataException($"Snapshot field Messages[{index}].Id duplicates another message id.");
            }

            RequireNotNull(message.Parts, $"Messages[{index}].Parts");
            RequireNotNull(message.Metadata, $"Messages[{index}].Metadata");
            RequireNotNull(message.Diagnostics, $"Messages[{index}].Diagnostics");
            for (var partIndex = 0; partIndex < message.Parts.Count; partIndex++)
            {
                var part = RequireNotNull(message.Parts[partIndex], $"Messages[{index}].Parts[{partIndex}]");
                switch (part)
                {
                    case OpenCodeTextMessagePart text:
                        RequireNotNull(text.Metadata, $"Messages[{index}].Parts[{partIndex}].Metadata");
                        break;
                    case OpenCodeChildSessionMessagePart child:
                        RequireNotNull(child.Reference, $"Messages[{index}].Parts[{partIndex}].Reference");
                        break;
                }
            }
        }

        for (var index = 0; index < snapshot.ToolActivities.Count; index++)
        {
            var activity = RequireNotNull(snapshot.ToolActivities[index], $"ToolActivities[{index}]");
            RequireText(activity.CallId, $"ToolActivities[{index}].CallId");
            RequireText(activity.ToolName, $"ToolActivities[{index}].ToolName");
        }

        ValidateSnapshotCapabilitiesStructure(snapshot.Capabilities);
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

    private static void EnsureSnapshotSerializedSize(OpenCodeSessionSnapshot snapshot)
    {
        using var stream = new SizeLimitedWriteStream(SnapshotSerializedLimitBytes);
        try
        {
            JsonSerializer.Serialize(stream, snapshot, SnapshotJsonOptions);
        }
        catch (SnapshotSizeLimitExceededException)
        {
            throw new InvalidDataException("Snapshot exceeds the safe 8 MiB serialized limit.");
        }
    }

    private sealed class SnapshotSizeLimitExceededException : Exception;

    private sealed class SizeLimitedWriteStream(int maxBytes) : Stream
    {
        private long _length;

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => _length;
        public override long Position { get => _length; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count)
        {
            Add(count);
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            Add(buffer.Length);
        }

        private void Add(int count)
        {
            if (_length + count > maxBytes)
            {
                throw new SnapshotSizeLimitExceededException();
            }

            _length += count;
        }
    }

    private static void ValidateSnapshotCapabilitiesStructure(OpenCodeSessionCapabilities capabilities)
    {
        foreach (var model in RequireNotNull(capabilities.AvailableModels, "Capabilities.AvailableModels"))
        {
            RequireNotNull(model, "Capabilities.AvailableModels[]");
            RequireNotNull(model.Variants, "Capabilities.AvailableModels[].Variants");
            foreach (var variant in model.Variants)
            {
                RequireNotNull(variant, "Capabilities.AvailableModels[].Variants[]");
            }
        }

        foreach (var variant in RequireNotNull(capabilities.AvailableVariants, "Capabilities.AvailableVariants"))
        {
            RequireNotNull(variant, "Capabilities.AvailableVariants[]");
        }

        foreach (var agent in RequireNotNull(capabilities.AvailableAgents, "Capabilities.AvailableAgents"))
        {
            RequireNotNull(agent, "Capabilities.AvailableAgents[]");
        }

        foreach (var command in RequireNotNull(capabilities.AvailableCommands, "Capabilities.AvailableCommands"))
        {
            RequireNotNull(command, "Capabilities.AvailableCommands[]");
            RequireNotNull(command.Hints, "Capabilities.AvailableCommands[].Hints");
            foreach (var hint in command.Hints)
            {
                RequireNotNull(hint, "Capabilities.AvailableCommands[].Hints[]");
            }
        }

        foreach (var child in RequireNotNull(capabilities.ChildSessions, "Capabilities.ChildSessions"))
        {
            RequireNotNull(child, "Capabilities.ChildSessions[]");
        }

        foreach (var action in RequireNotNull(capabilities.RuntimeActions, "Capabilities.RuntimeActions"))
        {
            RequireNotNull(action, "Capabilities.RuntimeActions[]");
            RequireNotNull(action.SupportedSourceMessageIds, "Capabilities.RuntimeActions[].SupportedSourceMessageIds");
            foreach (var sourceMessageId in action.SupportedSourceMessageIds)
            {
                RequireNotNull(sourceMessageId, "Capabilities.RuntimeActions[].SupportedSourceMessageIds[]");
            }
        }

        foreach (var todo in RequireNotNull(capabilities.TodoItems, "Capabilities.TodoItems"))
        {
            RequireNotNull(todo, "Capabilities.TodoItems[]");
        }
    }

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
        if (capturedState != OpenCodeSessionState.Ready
            || TranscriptWindow is not { Status: OpenCodeTranscriptWindowStatus.Complete, SourceGeneration: not null })
        {
            return false;
        }

        snapshot = BuildStableSnapshot(
            capturedState,
            OpenCodeSessionState.Ready,
            "Ready",
            null,
            null,
            Array.Empty<OpenCodeSnapshotNotice>());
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
            Array.Empty<OpenCodeMessage>(),
            Array.Empty<OpenCodeToolActivity>(),
            OpenCodeSessionCapabilities.Empty,
            SanitizeSnapshotModel(model),
            SanitizeSnapshotOwnedText(variant),
            SanitizeSnapshotOwnedText(_preferredAgent),
            null,
            null,
            BuildCheckpointReferences(Messages),
            SanitizeSnapshotNotices(restoreNotices),
            SanitizeSnapshotOwnedText(Title))
        {
            SourceGeneration = TranscriptWindow.SourceGeneration,
            WorkBoundaries = Array.Empty<OpenCodeTranscriptWorkBoundary>(),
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

    private IReadOnlyList<OpenCodeMessage> SanitizeSnapshotMessages(IReadOnlyList<OpenCodeMessage> messages)
    {
        return messages
            .Select(message => message with
            {
                Parts = SanitizeSnapshotMessageParts(message.Parts),
                Metadata = SanitizeSnapshotMessageMetadata(message.Metadata),
            })
            .ToReadOnly();
    }

    private IReadOnlyList<OpenCodeMessagePart> SanitizeSnapshotMessageParts(IReadOnlyList<OpenCodeMessagePart> parts)
    {
        return parts
            .Select(part => part switch
            {
                OpenCodeTextMessagePart text => text with
                {
                    Metadata = SanitizeSnapshotOwnedDictionary(text.Metadata),
                },
                OpenCodeChildSessionMessagePart child => child with
                {
                    Reference = SanitizeSnapshotSessionReference(child.Reference),
                },
                OpenCodeToolMessagePart tool => tool with
                {
                    PresentationFacts = null,
                },
                _ => part,
            })
            .ToReadOnly();
    }

    private OpenCodeMessageMetadata SanitizeSnapshotMessageMetadata(OpenCodeMessageMetadata metadata)
    {
        return metadata with
        {
            Model = SanitizeSnapshotModel(metadata.Model),
            Agent = SanitizeSnapshotOwnedText(metadata.Agent),
            ParentMessageId = SanitizeSnapshotOwnedText(metadata.ParentMessageId),
            FinishReason = SanitizeSnapshotOwnedText(metadata.FinishReason),
        };
    }

    private OpenCodeSessionCapabilities SanitizeSnapshotCapabilities(OpenCodeSessionCapabilities capabilities)
    {
        return capabilities with
        {
            AvailableModels = capabilities.AvailableModels
                .Select(model => new OpenCodeModelOption(
                    SanitizeSnapshotOwnedText(model.ProviderId) ?? string.Empty,
                    SanitizeSnapshotOwnedText(model.ModelId) ?? string.Empty,
                    SanitizeSnapshotOwnedText(model.DisplayName) ?? string.Empty,
                    model.Variants.Select(variant => SanitizeSnapshotOwnedText(variant) ?? string.Empty).ToReadOnly(),
                    model.SupportsReasoning)
                {
                    ProviderName = SanitizeSnapshotOwnedText(model.ProviderName) ?? string.Empty,
                    ContextWindowTokens = model.ContextWindowTokens,
                })
                .ToReadOnly(),
            CurrentModel = SanitizeSnapshotModel(capabilities.CurrentModel),
            AvailableVariants = capabilities.AvailableVariants
                .Select(variant => SanitizeSnapshotOwnedText(variant) ?? string.Empty)
                .ToReadOnly(),
            CurrentVariant = SanitizeSnapshotOwnedText(capabilities.CurrentVariant),
            AvailableAgents = capabilities.AvailableAgents
                .Select(agent => new OpenCodeAgentOption(
                    SanitizeSnapshotOwnedText(agent.Name) ?? string.Empty,
                    SanitizeSnapshotOwnedText(agent.Description),
                    agent.Mode,
                    agent.IsNative,
                    agent.IsHidden)
                {
                    Color = SanitizeSnapshotOwnedText(agent.Color),
                    DefaultModel = SanitizeSnapshotModel(agent.DefaultModel),
                    DefaultVariant = SanitizeSnapshotOwnedText(agent.DefaultVariant),
                })
                .ToReadOnly(),
            CurrentAgent = SanitizeSnapshotOwnedText(capabilities.CurrentAgent),
            AvailableCommands = capabilities.AvailableCommands
                .Select(command => new OpenCodeCommandOption(
                    SanitizeSnapshotOwnedText(command.Name) ?? string.Empty,
                    SanitizeSnapshotOwnedText(command.Description),
                    command.Source)
                {
                    Agent = SanitizeSnapshotOwnedText(command.Agent),
                    Model = SanitizeSnapshotOwnedText(command.Model),
                    RunsAsSubtask = command.RunsAsSubtask,
                    Hints = command.Hints.Select(hint => SanitizeSnapshotOwnedText(hint) ?? string.Empty).ToReadOnly(),
                    DisabledReason = SanitizeSnapshotOwnedText(command.DisabledReason),
                })
                .ToReadOnly(),
            ChildSessions = capabilities.ChildSessions
                .Select(SanitizeSnapshotSessionReference)
                .ToReadOnly(),
            RuntimeActions = capabilities.RuntimeActions
                .Select(action => new OpenCodeRuntimeActionOption(
                    action.Kind,
                    SanitizeSnapshotOwnedText(action.DisplayName) ?? string.Empty,
                    action.RequiresHostPolicy)
                {
                    Description = SanitizeSnapshotOwnedText(action.Description),
                    DisabledReason = SanitizeSnapshotOwnedText(action.DisabledReason),
                    ShareUri = IsSafeSnapshotOwnedText(action.ShareUri?.ToString()) ? action.ShareUri : null,
                    SupportedSourceMessageIds = action.SupportedSourceMessageIds
                        .Select(id => SanitizeSnapshotOwnedText(id))
                        .Where(static id => !string.IsNullOrWhiteSpace(id))
                        .Select(static id => id!)
                        .ToReadOnly(),
                })
                .ToReadOnly(),
            TodoItems = capabilities.TodoItems
                .Select(todo => new OpenCodeTodoItem(
                    SanitizeSnapshotOwnedText(todo.Content) ?? string.Empty,
                    todo.Status,
                    todo.Priority)
                {
                    RawStatus = SanitizeSnapshotOwnedText(todo.RawStatus),
                    RawPriority = SanitizeSnapshotOwnedText(todo.RawPriority),
                })
                .ToReadOnly(),
        };
    }

    private OpenCodeSessionReference SanitizeSnapshotSessionReference(OpenCodeSessionReference reference)
    {
        return reference with
        {
            SessionId = SanitizeSnapshotOwnedText(reference.SessionId) ?? string.Empty,
            ParentSessionId = SanitizeSnapshotOwnedText(reference.ParentSessionId),
            Title = SanitizeSnapshotOwnedText(reference.Title),
            Description = SanitizeSnapshotOwnedText(reference.Description),
            Agent = SanitizeSnapshotOwnedText(reference.Agent),
            Model = SanitizeSnapshotModel(reference.Model),
            SourceMessageId = SanitizeSnapshotOwnedText(reference.SourceMessageId),
            SourceToolCallId = SanitizeSnapshotOwnedText(reference.SourceToolCallId),
            TaskOrigin = null,
            TaskOriginAmbiguous = false,
        };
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

    private IReadOnlyDictionary<string, string> SanitizeSnapshotOwnedDictionary(IReadOnlyDictionary<string, string> values)
    {
        return values.ToDictionary(
            pair => pair.Key,
            pair => SanitizeSnapshotOwnedText(pair.Value) ?? string.Empty,
            StringComparer.Ordinal);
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

        foreach (var message in snapshot.Messages)
        {
            EnsureSafeSnapshotModel(message.Metadata.Model, "Messages.Metadata.Model");
            EnsureSafeSnapshotOwnedText(message.Metadata.Agent, "Messages.Metadata.Agent");
            EnsureSafeSnapshotOwnedText(message.Metadata.ParentMessageId, "Messages.Metadata.ParentMessageId");
            EnsureSafeSnapshotOwnedText(message.Metadata.FinishReason, "Messages.Metadata.FinishReason");
            foreach (var part in message.Parts)
            {
                switch (part)
                {
                    case OpenCodeTextMessagePart text:
                        foreach (var value in text.Metadata.Values)
                        {
                            EnsureSafeSnapshotOwnedText(value, "Messages.Parts.Text.Metadata");
                        }

                        break;
                    case OpenCodeChildSessionMessagePart child:
                        EnsureSafeSnapshotSessionReference(child.Reference, "Messages.Parts.ChildSession.Reference");
                        break;
                }
            }
        }

        EnsureSafeSnapshotModel(snapshot.Capabilities.CurrentModel, "Capabilities.CurrentModel");
        EnsureSafeSnapshotOwnedText(snapshot.Capabilities.CurrentVariant, "Capabilities.CurrentVariant");
        EnsureSafeSnapshotOwnedText(snapshot.Capabilities.CurrentAgent, "Capabilities.CurrentAgent");

        foreach (var model in snapshot.Capabilities.AvailableModels)
        {
            EnsureSafeSnapshotModel(new OpenCodeModelSelection(model.ProviderId, model.ModelId), "Capabilities.AvailableModels");
            EnsureSafeSnapshotOwnedText(model.ProviderName, "Capabilities.AvailableModels.ProviderName");
            EnsureSafeSnapshotOwnedText(model.DisplayName, "Capabilities.AvailableModels.DisplayName");
            foreach (var variant in model.Variants)
            {
                EnsureSafeSnapshotOwnedText(variant, "Capabilities.AvailableModels.Variants");
            }
        }

        foreach (var variant in snapshot.Capabilities.AvailableVariants)
        {
            EnsureSafeSnapshotOwnedText(variant, "Capabilities.AvailableVariants");
        }

        foreach (var agent in snapshot.Capabilities.AvailableAgents)
        {
            EnsureSafeSnapshotOwnedText(agent.Name, "Capabilities.AvailableAgents.Name");
            EnsureSafeSnapshotOwnedText(agent.Description, "Capabilities.AvailableAgents.Description");
            EnsureSafeSnapshotOwnedText(agent.Color, "Capabilities.AvailableAgents.Color");
            EnsureSafeSnapshotModel(agent.DefaultModel, "Capabilities.AvailableAgents.DefaultModel");
            EnsureSafeSnapshotOwnedText(agent.DefaultVariant, "Capabilities.AvailableAgents.DefaultVariant");
        }

        foreach (var command in snapshot.Capabilities.AvailableCommands)
        {
            EnsureSafeSnapshotOwnedText(command.Name, "Capabilities.AvailableCommands.Name");
            EnsureSafeSnapshotOwnedText(command.Description, "Capabilities.AvailableCommands.Description");
            EnsureSafeSnapshotOwnedText(command.Agent, "Capabilities.AvailableCommands.Agent");
            EnsureSafeSnapshotOwnedText(command.Model, "Capabilities.AvailableCommands.Model");
            EnsureSafeSnapshotOwnedText(command.DisabledReason, "Capabilities.AvailableCommands.DisabledReason");
            foreach (var hint in command.Hints)
            {
                EnsureSafeSnapshotOwnedText(hint, "Capabilities.AvailableCommands.Hints");
            }
        }

        foreach (var action in snapshot.Capabilities.RuntimeActions)
        {
            EnsureSafeSnapshotOwnedText(action.DisplayName, "Capabilities.RuntimeActions.DisplayName");
            EnsureSafeSnapshotOwnedText(action.Description, "Capabilities.RuntimeActions.Description");
            EnsureSafeSnapshotOwnedText(action.DisabledReason, "Capabilities.RuntimeActions.DisabledReason");
            EnsureSafeSnapshotOwnedText(action.ShareUri?.ToString(), "Capabilities.RuntimeActions.ShareUri");
            foreach (var sourceMessageId in action.SupportedSourceMessageIds)
            {
                EnsureSafeSnapshotOwnedText(sourceMessageId, "Capabilities.RuntimeActions.SupportedSourceMessageIds");
            }
        }

        foreach (var child in snapshot.Capabilities.ChildSessions)
        {
            EnsureSafeSnapshotSessionReference(child, "Capabilities.ChildSessions");
        }

        foreach (var todo in snapshot.Capabilities.TodoItems)
        {
            EnsureSafeSnapshotOwnedText(todo.Content, "Capabilities.TodoItems.Content");
            EnsureSafeSnapshotOwnedText(todo.RawStatus, "Capabilities.TodoItems.RawStatus");
            EnsureSafeSnapshotOwnedText(todo.RawPriority, "Capabilities.TodoItems.RawPriority");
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

    private static void EnsureSafeSnapshotSessionReference(OpenCodeSessionReference reference, string fieldName)
    {
        EnsureSafeSnapshotOwnedText(reference.SessionId, $"{fieldName}.SessionId");
        EnsureSafeSnapshotOwnedText(reference.ParentSessionId, $"{fieldName}.ParentSessionId");
        EnsureSafeSnapshotOwnedText(reference.Title, $"{fieldName}.Title");
        EnsureSafeSnapshotOwnedText(reference.Description, $"{fieldName}.Description");
        EnsureSafeSnapshotOwnedText(reference.Agent, $"{fieldName}.Agent");
        EnsureSafeSnapshotModel(reference.Model, $"{fieldName}.Model");
        EnsureSafeSnapshotOwnedText(reference.SourceMessageId, $"{fieldName}.SourceMessageId");
        EnsureSafeSnapshotOwnedText(reference.SourceToolCallId, $"{fieldName}.SourceToolCallId");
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
            if (new FileInfo(filePath).Length > SnapshotSerializedLimitBytes)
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
                || string.IsNullOrWhiteSpace(snapshot.WorkspacePath)
                || string.IsNullOrWhiteSpace(snapshot.SourceGeneration))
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

    private async Task MaybeAutosaveAsync(OpenCodeSessionSnapshot snapshot, CancellationToken cancellationToken)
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
            await WriteSnapshotAtomicallyAsync(filePath, json, cancellationToken).ConfigureAwait(false);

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

    private async Task PersistRuntimeTerminalPromptMessageAsync(OpenCodeMessage message, CancellationToken cancellationToken)
    {
        if (!CanPersistRuntimeTerminalPromptRows()
            || !TryCreateRuntimeTerminalPromptRowRecord(message, out var row))
        {
            return;
        }

        try
        {
            var filePath = GetSessionRuntimeTerminalPromptRowsFilePath();
            if (filePath is null)
            {
                return;
            }

            var directory = Path.GetDirectoryName(filePath);
            if (string.IsNullOrWhiteSpace(directory))
            {
                return;
            }

            Directory.CreateDirectory(directory);
            var existingRows = await LoadRuntimeTerminalPromptRowsAsync(cancellationToken).ConfigureAwait(false);
            var rows = existingRows
                .Where(existing => !string.Equals(existing.MessageId, row.MessageId, StringComparison.Ordinal))
                .Append(row)
                .OrderBy(existing => existing.CreatedAtUtc)
                .ThenBy(existing => existing.MessageId, StringComparer.Ordinal)
                .TakeLast(MaxRuntimeTerminalPromptRowsPerSession)
                .ToReadOnly();
            var document = new RuntimeTerminalPromptRowsDocument(
                RuntimeTerminalPromptRowsSchemaVersion,
                GetWorkspaceStorageIdentity(),
                SessionId,
                rows);
            var json = JsonSerializer.Serialize(document, SnapshotJsonOptions);
            await WriteSnapshotAtomicallyAsync(filePath, json, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException or InvalidDataException)
        {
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
        CancellationToken cancellationToken = default)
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

            Directory.CreateDirectory(directory);
            var document = new ApprovalHistoryDocument(
                ApprovalHistorySchemaVersion,
                GetWorkspaceStorageIdentity(),
                targetSessionId,
                records);
            var json = JsonSerializer.Serialize(document, SnapshotJsonOptions);
            await WriteSnapshotAtomicallyAsync(filePath, json, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException or InvalidDataException)
        {
            LastError = $"Approval history persistence failed: {ex.Message}";
            NotifyChanged(OpenCodeSessionChangeKind.Error);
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

    private async Task ClearApprovalHistoryForActiveSessionAsync(CancellationToken cancellationToken)
    {
        var filePath = GetSessionApprovalHistoryFilePath();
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

            if (filePath is null || !CanPersistApprovalHistory())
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
                SessionId,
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

    private async Task<IReadOnlyList<RuntimeTerminalPromptRowRecord>> LoadRuntimeTerminalPromptRowsAsync(CancellationToken cancellationToken)
    {
        if (!CanPersistRuntimeTerminalPromptRows())
        {
            return Array.Empty<RuntimeTerminalPromptRowRecord>();
        }

        var filePath = GetSessionRuntimeTerminalPromptRowsFilePath();
        if (filePath is null || !File.Exists(filePath))
        {
            return Array.Empty<RuntimeTerminalPromptRowRecord>();
        }

        try
        {
            await using var stream = File.OpenRead(filePath);
            var document = await JsonSerializer.DeserializeAsync<RuntimeTerminalPromptRowsDocument>(stream, SnapshotJsonOptions, cancellationToken).ConfigureAwait(false);
            if (document is null
                || document.SchemaVersion != RuntimeTerminalPromptRowsSchemaVersion
                || !string.Equals(document.SessionId, SessionId, StringComparison.Ordinal)
                || !string.Equals(document.WorkspacePath, GetWorkspaceStorageIdentity(), StringComparison.Ordinal)
                || document.Rows is null)
            {
                return Array.Empty<RuntimeTerminalPromptRowRecord>();
            }

            return document.Rows
                .Where(IsSafeRuntimeTerminalPromptRowRecord)
                .TakeLast(MaxRuntimeTerminalPromptRowsPerSession)
                .ToReadOnly();
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException or UnauthorizedAccessException)
        {
            return Array.Empty<RuntimeTerminalPromptRowRecord>();
        }
    }

    private bool TryCreateRuntimeTerminalPromptRowRecord(OpenCodeMessage message, out RuntimeTerminalPromptRowRecord row)
    {
        row = default!;
        if (!IsRuntimeTerminalPromptMessage(message)
            || !TryGetRuntimeTerminalPromptMessageId(message, out var promptMessageId))
        {
            return false;
        }

        var textPart = message.Parts.OfType<OpenCodeTextMessagePart>().FirstOrDefault(IsRuntimeTerminalPromptTextPart);
        if (textPart is null)
        {
            return false;
        }

        var kind = message.Metadata.FinishReason switch
        {
            "error" => "error",
            "interrupted" => "interrupted",
            _ when textPart.Metadata.TryGetValue(RuntimeTerminalPromptMetadataSourceKey, out var source)
                && string.Equals(source, RuntimeTerminalPromptErrorSource, StringComparison.Ordinal) => "error",
            _ when textPart.Metadata.TryGetValue(RuntimeTerminalPromptMetadataSourceKey, out var source)
                && string.Equals(source, RuntimeTerminalPromptInterruptedSource, StringComparison.Ordinal) => "interrupted",
            _ => null,
        };
        if (kind is null
            || !TryParseRuntimeTerminalPromptKind(kind, out var parsedKind)
            || !string.Equals(message.Id, CreateRuntimeTerminalPromptMessageId(parsedKind, promptMessageId), StringComparison.Ordinal))
        {
            return false;
        }

        var safeText = NormalizeRuntimeOwnedErrorText(textPart.Text);
        if (!string.Equals(textPart.Text, safeText, StringComparison.Ordinal))
        {
            return false;
        }

        row = new RuntimeTerminalPromptRowRecord(
            RuntimeTerminalPromptRowsSchemaVersion,
            SessionId,
            promptMessageId,
            message.Id,
            kind,
            safeText,
            message.CreatedAt);
        return true;
    }

    private static bool IsSafeRuntimeTerminalPromptRowRecord(RuntimeTerminalPromptRowRecord row)
    {
        return row.SchemaVersion == RuntimeTerminalPromptRowsSchemaVersion
            && !string.IsNullOrWhiteSpace(row.SessionId)
            && !string.IsNullOrWhiteSpace(row.PromptMessageId)
            && !string.IsNullOrWhiteSpace(row.MessageId)
            && (string.Equals(row.Kind, "error", StringComparison.Ordinal)
                || string.Equals(row.Kind, "interrupted", StringComparison.Ordinal))
            && !string.IsNullOrWhiteSpace(row.Text)
            && IsSafeSnapshotOwnedText(row.SessionId)
            && IsSafeSnapshotOwnedText(row.PromptMessageId)
            && IsSafeSnapshotOwnedText(row.MessageId)
            && IsSafeSnapshotOwnedText(row.Kind)
            && IsSafeSnapshotOwnedText(row.Text);
    }

    private static async Task WriteSnapshotAtomicallyAsync(string filePath, string json, CancellationToken cancellationToken)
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

            File.Move(tempPath, filePath, overwrite: true);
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

    private bool CanPersistRuntimeTerminalPromptRows()
    {
        return _persistenceOptions.Enabled
               && !string.IsNullOrWhiteSpace(_storageRoot)
               && !string.IsNullOrWhiteSpace(SessionId);
    }

    private bool CanPersistApprovalHistory()
    {
        return _persistenceOptions.Enabled
               && !string.IsNullOrWhiteSpace(_storageRoot)
               && !string.IsNullOrWhiteSpace(SessionId);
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

    private string? GetSessionRuntimeTerminalPromptRowsFilePath()
    {
        if (string.IsNullOrWhiteSpace(_storageRoot) || string.IsNullOrWhiteSpace(SessionId))
        {
            return null;
        }

        var workspaceHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(GetWorkspaceStorageIdentity()))).ToLowerInvariant();
        return Path.Combine(
            _storageRoot,
            OpenCodeRuntimeFilesystemNames.AppDataDirectoryName,
            "runtime-terminal-rows",
            workspaceHash,
            SessionId,
            "terminal-rows.json");
    }

    private string? GetSessionApprovalHistoryFilePath()
    {
        return GetSessionApprovalHistoryFilePath(SessionId);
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
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> WorkBoundaries,
        IReadOnlyList<OpenCodeSnapshotNotice> Notices);

    private sealed record RuntimeTerminalPromptRowsDocument(
        int SchemaVersion,
        string WorkspacePath,
        string SessionId,
        IReadOnlyList<RuntimeTerminalPromptRowRecord> Rows);

    private sealed record ApprovalHistoryDocument(
        int SchemaVersion,
        string WorkspacePath,
        string SessionId,
        IReadOnlyList<OpenCodeApprovalHistoryRecord> Records);

    private sealed record RuntimeTerminalPromptRowRecord(
        int SchemaVersion,
        string SessionId,
        string PromptMessageId,
        string MessageId,
        string Kind,
        string Text,
        DateTimeOffset CreatedAtUtc);
}
