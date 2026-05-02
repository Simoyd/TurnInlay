using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

[EditorBrowsable(EditorBrowsableState.Advanced)]
public sealed class OpenCodeRuntimeSession : IOpenCodeSession,
    IOpenCodePromptSubmissionSession,
    IOpenCodeStagedContextSession,
    IOpenCodeStagedContextStatusSession,
    IOpenCodeVisibleContextSession,
    IOpenCodeSnapshotSession,
    IOpenCodeAgentSession,
    IOpenCodeCommandSession,
    IOpenCodeShellCommandSession,
    IOpenCodeFileMentionSession,
    IOpenCodeConversationLifecycleSession,
    IOpenCodeCompactionRecallSession,
    IOpenCodeRuntimeActionSession,
    IOpenCodeTaskProgressSession,
    IOpenCodeTranscriptWorkBoundarySession
{
    private static readonly Regex DefaultSessionTitlePattern = new(
        "^(New session|Child session) - \\d{4}-\\d{2}-\\d{2}T\\d{2}:\\d{2}:\\d{2}\\.\\d{3}Z$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly TimeSpan EventReconnectDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan PollDelay = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan RefreshDebounceDelay = TimeSpan.FromMilliseconds(75);
    private static readonly TimeSpan StreamingDeltaNotifyInterval = TimeSpan.FromMilliseconds(50);
    private const int StreamingDeltaNotifyCharacterThreshold = 12;
    private const string PendingCompactionSummaryText = "Compacted";
    private const string UpstreamIdentifierAlphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
    private const int UpstreamIdentifierRandomLength = 14;
    private static readonly UpstreamSessionStatus IdleStatus = new("idle");
    private const int MaxDiagnosticEvents = 500;
    private const int MaxDiagnosticRefreshes = 300;
    private const int MaxStoredRawPayloadChars = 4000;
    private static readonly JsonSerializerOptions SnapshotJsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };
    private static readonly object UpstreamMessageIdSync = new();
    private static long _lastUpstreamMessageIdTimestamp;
    private static int _lastUpstreamMessageIdCounter;

    private readonly OpenCodeRuntimeConfiguration _configuration;
    private readonly string _normalizedWorkspacePath;
    private readonly string? _storageRoot;
    private readonly OpenCodePersistenceOptions _persistenceOptions;
    private readonly CancellationTokenSource _disposeCts = new();
    private readonly SemaphoreSlim _sessionLifecycleLock = new(1, 1);
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private readonly object _pollingSync = new();
    private readonly object _eventLoopSync = new();
    private readonly object _refreshSync = new();
    private readonly object _stagedContextSync = new();
    private readonly object _diagnosticSync = new();
    private readonly List<OpenCodeMessage> _restoredMessagePrefix = [];
    private readonly Queue<OpenCodeRuntimeDiagnosticEvent> _diagnosticEvents = new();
    private readonly Queue<OpenCodeRuntimeDiagnosticRefresh> _diagnosticRefreshes = new();
    private readonly Dictionary<string, StagedContextMeasurement> _stagedContexts = new(StringComparer.Ordinal);
    private HttpClient? _httpClient;
    private OpenCodeServerProcess? _serverProcess;
    private Task? _eventLoopTask;
    private CancellationTokenSource? _eventLoopCts;
    private string? _eventLoopSessionId;
    private long _eventLoopGeneration;
    private bool _eventStreamUseUnfiltered;
    private Task? _pollingTask;
    private Task? _refreshTask;
    private int _refreshQueued;
    private OpenCodeSessionChangeKind _queuedRefreshKind = OpenCodeSessionChangeKind.None;
    private bool _disposed;
    private bool _upstreamBusy;
    private int? _retryAttempt;
    private string? _retryMessage;
    private OpenCodeModelSelection? _preferredModel;
    private string? _preferredAgent;
    private IReadOnlyList<OpenCodeMessage> _liveMessages = Array.Empty<OpenCodeMessage>();
    private Dictionary<string, List<string>> _livePartIdsByMessageId = new(StringComparer.Ordinal);
    private OpenCodeApprovalRequest? _livePendingApproval;
    private OpenCodeQuestionRequest? _livePendingQuestion;
    private OpenCodeApprovalRequest? _restoredPendingApproval;
    private OpenCodeQuestionRequest? _restoredPendingQuestion;
    private OpenCodeSessionSnapshot? _lastRecoverableSnapshot;
    private string? _lastAutosaveFingerprint;
    private Uri? _shareUri;
    private string? _revertMessageId;
    private bool _hasImportedWorkBoundaryFacts;
    private readonly RuntimeRouteSupportEnvelope _routeSupport = new();
    private int _pendingStreamingDeltaCharacters;
    private DateTimeOffset _lastStreamingDeltaNotificationUtc = DateTimeOffset.MinValue;
    private long _diagnosticSequence;

    [EditorBrowsable(EditorBrowsableState.Advanced)]
    public OpenCodeRuntimeSession(OpenCodeRuntimeConfiguration configuration)
        : this(configuration, null, null, null)
    {
    }

    [EditorBrowsable(EditorBrowsableState.Advanced)]
    public OpenCodeRuntimeSession(
        OpenCodeRuntimeConfiguration configuration,
        string? storageRoot,
        OpenCodePersistenceOptions? persistenceOptions)
        : this(configuration, null, storageRoot, persistenceOptions)
    {
    }

    internal OpenCodeRuntimeSession(
        OpenCodeRuntimeConfiguration configuration,
        HttpClient? httpClient,
        string? storageRoot = null,
        OpenCodePersistenceOptions? persistenceOptions = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        if (string.IsNullOrWhiteSpace(configuration.WorkspacePath))
        {
            throw new ArgumentException("WorkspacePath is required.", nameof(configuration));
        }

        _configuration = configuration;
        _normalizedWorkspacePath = NormalizeWorkspacePath(configuration.WorkspacePath);
        _storageRoot = string.IsNullOrWhiteSpace(storageRoot) ? null : storageRoot;
        _persistenceOptions = persistenceOptions ?? OpenCodePersistenceOptions.Disabled;
        _httpClient = httpClient;
        _preferredModel = configuration.PreferredModel;
        _preferredAgent = configuration.PreferredAgent;
        StatusText = "Not started";
        Messages = Array.Empty<OpenCodeMessage>();
        ToolActivities = Array.Empty<OpenCodeToolActivity>();
        TodoItems = Array.Empty<OpenCodeTodoItem>();
        WorkBoundaries = Array.Empty<OpenCodeTranscriptWorkBoundary>();
        Capabilities = OpenCodeSessionCapabilities.Empty;
    }

    public string SessionId { get; private set; } = string.Empty;

    public string? Title { get; private set; }

    public OpenCodeSessionState State { get; private set; } = OpenCodeSessionState.Uninitialized;

    public string StatusText { get; private set; }

    public bool IsBusy => State is OpenCodeSessionState.Initializing or OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForApproval or OpenCodeSessionState.WaitingForTool or OpenCodeSessionState.Cancelling;

    public bool CanCancel => (_restoredPendingApproval is null && _restoredPendingQuestion is null)
                             && State is OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForApproval or OpenCodeSessionState.WaitingForTool or OpenCodeSessionState.Cancelling;

    public string? LastError { get; private set; }

    public IReadOnlyList<OpenCodeMessage> Messages { get; private set; }

    public IReadOnlyList<OpenCodeToolActivity> ToolActivities { get; private set; }

    public IReadOnlyList<OpenCodeTodoItem> TodoItems { get; private set; }

    public IReadOnlyList<OpenCodeTranscriptWorkBoundary> WorkBoundaries { get; private set; }

    public OpenCodeApprovalRequest? PendingApproval { get; private set; }

    public OpenCodeQuestionRequest? PendingQuestion { get; private set; }

    public OpenCodeSessionCapabilities Capabilities { get; private set; }

    public OpenCodeStagedContextStatus StagedContextStatus
    {
        get
        {
            lock (_stagedContextSync)
            {
                return _stagedContexts.Count == 0
                    ? OpenCodeStagedContextStatus.Empty
                    : new OpenCodeStagedContextStatus(
                        _stagedContexts.Count,
                        _stagedContexts.Values.Sum(static context => context.ByteCount),
                        _stagedContexts.Values.Sum(static context => context.EstimatedTokenCount));
            }
        }
    }

    public event EventHandler<OpenCodeSessionChangedEventArgs>? Changed;

    internal OpenCodeRuntimeDiagnosticSnapshot ExportDiagnosticSnapshot(
        int historyLimit = 200,
        bool includeRawPayload = false,
        int maxPayloadChars = 1000)
    {
        historyLimit = Math.Clamp(historyLimit, 0, 1000);
        maxPayloadChars = Math.Clamp(maxPayloadChars, 0, MaxStoredRawPayloadChars);
        lock (_diagnosticSync)
        {
            return new OpenCodeRuntimeDiagnosticSnapshot(
                SessionId,
                State,
                StatusText,
                DateTimeOffset.UtcNow,
                _diagnosticEvents
                    .TakeLast(historyLimit)
                    .Select(entry => includeRawPayload || entry.RawPayload is null
                        ? entry with { RawPayload = Truncate(entry.RawPayload, maxPayloadChars) }
                        : entry with { RawPayload = null })
                    .ToArray(),
                _diagnosticRefreshes
                    .TakeLast(historyLimit)
                    .ToArray());
        }
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        if (State != OpenCodeSessionState.Uninitialized)
        {
            return;
        }

        SetState(OpenCodeSessionState.Initializing, "Starting OpenCode runtime...");

        try
        {
            if (_httpClient is null)
            {
                if (_configuration.ServerEndpoint is not null)
                {
                    _httpClient = CreateHttpClient(_configuration.ServerEndpoint);
                }
                else
                {
                    _serverProcess = await OpenCodeServerProcess.StartAsync(
                        _normalizedWorkspacePath,
                        _configuration.Hostname,
                        _configuration.Port,
                        _configuration.PureMode,
                        cancellationToken).ConfigureAwait(false);
                    _httpClient = CreateHttpClient(_serverProcess.Endpoint);
                }
            }

            await EnsureHealthyAsync(cancellationToken).ConfigureAwait(false);
            Capabilities = await LoadCapabilitiesAsync(cancellationToken).ConfigureAwait(false);
            NotifyChanged(OpenCodeSessionChangeKind.Capabilities);

            if (!string.IsNullOrWhiteSpace(_configuration.ExistingSessionId))
            {
                var sessionInfo = await AttachSessionAsync(_configuration.ExistingSessionId!, cancellationToken).ConfigureAwait(false);
                ApplySessionInfo(sessionInfo);
                StartEventLoopIfNeeded();
                await RestoreLatestAutosaveIfEnabledAsync(cancellationToken).ConfigureAwait(false);
                await RefreshAllAsync(OpenCodeSessionChangeKind.Transcript, cancellationToken).ConfigureAwait(false);
                return;
            }

            if (_configuration.CreateSessionOnStart)
            {
                await EnsureActiveSessionAsync(cancellationToken).ConfigureAwait(false);
                await RestoreLatestAutosaveIfEnabledAsync(cancellationToken).ConfigureAwait(false);
                await RefreshAllAsync(OpenCodeSessionChangeKind.Transcript, cancellationToken).ConfigureAwait(false);
                return;
            }

            await RestoreLatestAutosaveIfEnabledAsync(cancellationToken).ConfigureAwait(false);
            if (!HasActiveSession)
            {
                SetState(OpenCodeSessionState.Ready, "Runtime ready");
                NotifyChanged(OpenCodeSessionChangeKind.State);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LastError = ex.Message;
            SetState(OpenCodeSessionState.Faulted, ex.Message);
            NotifyChanged(OpenCodeSessionChangeKind.Error);
            throw;
        }
    }

    public Task SubmitAsync(string text, CancellationToken cancellationToken = default)
    {
        return SubmitAsync(new OpenCodePromptSubmission(text, Array.Empty<OpenCodePromptAttachment>()), cancellationToken);
    }

    public async Task StartNewConversationAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        EnsureRuntimeInitialized();

        await _sessionLifecycleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (State is OpenCodeSessionState.Running
                or OpenCodeSessionState.WaitingForApproval
                or OpenCodeSessionState.WaitingForTool
                or OpenCodeSessionState.Cancelling
                || _upstreamBusy)
            {
                throw new InvalidOperationException("A new conversation can be started only when the current OpenCode session is idle.");
            }

            await _refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                ClearQueuedRefresh();
                ClearActiveSessionState();
            }
            finally
            {
                _refreshLock.Release();
            }
        }
        finally
        {
            _sessionLifecycleLock.Release();
        }
    }

    public async Task SubmitAsync(OpenCodePromptSubmission submission, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(submission);

        var text = submission.Text ?? string.Empty;
        var attachments = submission.Attachments ?? Array.Empty<OpenCodePromptAttachment>();
        var promptParts = submission.Parts ?? Array.Empty<OpenCodePromptPart>();
        if (string.IsNullOrWhiteSpace(text) && attachments.Count == 0 && promptParts.Count == 0)
        {
            throw new ArgumentException("Prompt text or at least one attachment is required.", nameof(submission));
        }

        await EnsureActiveSessionAsync(cancellationToken).ConfigureAwait(false);
        if (IsPromptSubmissionBlocked())
        {
            throw new InvalidOperationException($"Prompt submission is not allowed while the OpenCode session is '{State}'.");
        }

        SetState(OpenCodeSessionState.Running, "Submitting prompt...");

        var model = submission.Model ?? _preferredModel ?? Capabilities.CurrentModel;
        var parts = BuildPromptPartPayloads(text, attachments, promptParts);

        var promptMessageId = CreateUpstreamMessageId();
        var body = new Dictionary<string, object?>
        {
            ["messageID"] = promptMessageId,
            ["parts"] = parts,
        };

        if (model is not null)
        {
            body["model"] = new Dictionary<string, object?>
            {
                ["providerID"] = model.ProviderId,
                ["modelID"] = model.ModelId,
            };
        }

        var variant = string.IsNullOrWhiteSpace(submission.Variant) ? model?.Variant : submission.Variant;
        if (!string.IsNullOrWhiteSpace(variant))
        {
            body["variant"] = variant;
        }

        var agent = string.IsNullOrWhiteSpace(submission.Agent) ? _preferredAgent : submission.Agent;
        if (!string.IsNullOrWhiteSpace(agent))
        {
            body["agent"] = agent;
        }

        try
        {
            await SendAsync(HttpMethod.Post, $"/session/{SessionId}/prompt_async", body, cancellationToken).ConfigureAwait(false);
            ClearWorkBoundaries();
            ClearTrackedStagedContexts();
            QueueRefresh(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State);
            EnsurePollingLoop();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await RecoverFromCommandFailureAsync(
                ex,
                OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State,
                cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    public async Task StageContextAsync(OpenCodeStagedContext context, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(context);
        if (string.IsNullOrWhiteSpace(context.Text))
        {
            throw new ArgumentException("Staged context text is required.", nameof(context));
        }

        if (State is OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForApproval or OpenCodeSessionState.WaitingForTool or OpenCodeSessionState.Cancelling)
        {
            throw new InvalidOperationException("Context can be staged only when the OpenCode session is idle.");
        }

        await EnsureActiveSessionAsync(cancellationToken).ConfigureAwait(false);
        var body = new Dictionary<string, object?>
        {
            ["mode"] = "next_prompt",
            ["visibility"] = "provider_only",
            ["consume"] = "once",
            ["parts"] = new[]
            {
                new Dictionary<string, object?>
                {
                    ["type"] = "text",
                    ["text"] = context.Text,
                    ["label"] = string.IsNullOrWhiteSpace(context.Label) ? null : context.Label,
                },
            },
        };

        if (!string.IsNullOrWhiteSpace(context.Id))
        {
            body["id"] = context.Id;
        }

        if (IsRouteUnsupported(_routeSupport.StagedContext))
        {
            throw new NotSupportedException("The active OpenCode runtime does not expose staged context staging.");
        }

        using var staged = await SendAndReadOptionalDocumentAsync(HttpMethod.Post, $"/session/{SessionId}/context/stage", body, cancellationToken).ConfigureAwait(false);
        if (staged is null)
        {
            MarkStagedContextRouteUnsupported();
            throw new NotSupportedException("The active OpenCode runtime does not expose staged context staging.");
        }

        MarkStagedContextRouteSupported();
        TrackStagedContext(GetOptionalString(staged.RootElement, "id") ?? context.Id ?? Guid.NewGuid().ToString("N"), context.Text);
        NotifyChanged(OpenCodeSessionChangeKind.State);
    }

    public async Task ClearStagedContextAsync(string? contextId = null, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        EnsureActiveSession();
        var path = string.IsNullOrWhiteSpace(contextId)
            ? $"/session/{SessionId}/context/stage"
            : $"/session/{SessionId}/context/stage/{Uri.EscapeDataString(contextId)}";
        if (IsRouteUnsupported(_routeSupport.StagedContext))
        {
            throw new NotSupportedException("The active OpenCode runtime does not expose staged context staging.");
        }

        var deleted = await SendOptionalAsync(HttpMethod.Delete, path, null, cancellationToken).ConfigureAwait(false);
        if (!deleted)
        {
            MarkStagedContextRouteUnsupported();
            throw new NotSupportedException("The active OpenCode runtime does not expose staged context staging.");
        }

        MarkStagedContextRouteSupported();
        if (string.IsNullOrWhiteSpace(contextId))
        {
            ClearTrackedStagedContexts();
        }
        else
        {
            RemoveTrackedStagedContext(contextId);
        }

        NotifyChanged(OpenCodeSessionChangeKind.State);
    }

    public async Task AppendVisibleContextAsync(OpenCodeVisibleContext context, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(context);
        if (string.IsNullOrWhiteSpace(context.Text))
        {
            throw new ArgumentException("Visible context text is required.", nameof(context));
        }

        if (State is OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForApproval or OpenCodeSessionState.WaitingForTool or OpenCodeSessionState.Cancelling)
        {
            throw new InvalidOperationException("Visible context history can be appended only when the OpenCode session is idle.");
        }

        await EnsureActiveSessionAsync(cancellationToken).ConfigureAwait(false);
        if (IsRouteUnsupported(_routeSupport.VisibleContextHistory))
        {
            throw new NotSupportedException("The active OpenCode runtime does not expose visible context history append.");
        }

        var model = context.Model ?? _preferredModel ?? Capabilities.CurrentModel;
        var textPart = new Dictionary<string, object?>
        {
            ["type"] = "text",
            ["text"] = context.Text,
        };
        if (!string.IsNullOrWhiteSpace(context.Label))
        {
            textPart["metadata"] = new Dictionary<string, object?>
            {
                ["source"] = "host_visible_context",
                ["label"] = context.Label,
            };
        }

        var body = new Dictionary<string, object?>
        {
            ["messageID"] = CreateUpstreamMessageId(),
            ["parts"] = new[] { textPart },
            ["noReply"] = true,
        };
        if (model is not null)
        {
            body["model"] = new Dictionary<string, object?>
            {
                ["providerID"] = model.ProviderId,
                ["modelID"] = model.ModelId,
            };
        }

        var variant = string.IsNullOrWhiteSpace(context.Variant) ? model?.Variant : context.Variant;
        if (!string.IsNullOrWhiteSpace(variant))
        {
            body["variant"] = variant;
        }

        var agent = string.IsNullOrWhiteSpace(context.Agent) ? _preferredAgent : context.Agent;
        if (!string.IsNullOrWhiteSpace(agent))
        {
            body["agent"] = agent;
        }

        using var document = await SendAndReadOptionalDocumentAsync(HttpMethod.Post, $"/session/{SessionId}/message", body, cancellationToken).ConfigureAwait(false);
        if (document is null)
        {
            MarkVisibleContextHistoryRouteUnsupported();
            throw new NotSupportedException("The active OpenCode runtime does not expose visible context history append.");
        }

        MarkVisibleContextHistoryRouteSupported();
        await ApplyReturnedMessageAsync(document.RootElement, cancellationToken).ConfigureAwait(false);
    }

    private void TrackStagedContext(string contextId, string text)
    {
        var measurement = new StagedContextMeasurement(
            Encoding.UTF8.GetByteCount(text),
            EstimateTokenCount(text));

        lock (_stagedContextSync)
        {
            _stagedContexts[contextId] = measurement;
        }
    }

    private void ClearTrackedStagedContexts()
    {
        lock (_stagedContextSync)
        {
            _stagedContexts.Clear();
        }
    }

    private void RemoveTrackedStagedContext(string contextId)
    {
        lock (_stagedContextSync)
        {
            _stagedContexts.Remove(contextId);
        }
    }

    private static long EstimateTokenCount(string text)
    {
        return Math.Max(0, (long)Math.Round((text?.Length ?? 0) / 4d, MidpointRounding.AwayFromZero));
    }

    internal static string CreateUpstreamMessageId()
    {
        long sortableValue;
        lock (UpstreamMessageIdSync)
        {
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (timestamp < _lastUpstreamMessageIdTimestamp)
            {
                timestamp = _lastUpstreamMessageIdTimestamp;
            }

            if (timestamp == _lastUpstreamMessageIdTimestamp)
            {
                _lastUpstreamMessageIdCounter++;
            }
            else
            {
                _lastUpstreamMessageIdTimestamp = timestamp;
                _lastUpstreamMessageIdCounter = 1;
            }

            sortableValue = (timestamp * 0x1000L) + _lastUpstreamMessageIdCounter;
        }

        Span<byte> random = stackalloc byte[UpstreamIdentifierRandomLength];
        RandomNumberGenerator.Fill(random);

        var builder = new StringBuilder("msg_".Length + 12 + UpstreamIdentifierRandomLength);
        builder.Append("msg_");
        for (var index = 0; index < 6; index++)
        {
            var shift = 40 - (8 * index);
            builder.Append(((byte)((sortableValue >> shift) & 0xff)).ToString("x2", CultureInfo.InvariantCulture));
        }

        foreach (var value in random)
        {
            builder.Append(UpstreamIdentifierAlphabet[value % UpstreamIdentifierAlphabet.Length]);
        }

        return builder.ToString();
    }

    private async Task SendRuntimeCommandAsync(string path, object body, CancellationToken cancellationToken)
    {
        try
        {
            await SendAsync(HttpMethod.Post, path, body, cancellationToken).ConfigureAwait(false);
            QueueRefresh(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State);
            EnsurePollingLoop();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await RecoverFromCommandFailureAsync(
                ex,
                OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State,
                cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    private static List<Dictionary<string, object?>> BuildPromptPartPayloads(
        string text,
        IReadOnlyList<OpenCodePromptAttachment> attachments,
        IReadOnlyList<OpenCodePromptPart> parts)
    {
        if (parts.Count > 0)
        {
            return parts.Select(SerializePromptPart).ToList();
        }

        var payloads = new List<Dictionary<string, object?>>
        {
            new()
            {
                ["type"] = "text",
                ["text"] = text,
            },
        };

        payloads.AddRange(attachments.Select(attachment => new Dictionary<string, object?>
        {
            ["type"] = "file",
            ["mime"] = attachment.MimeType,
            ["filename"] = attachment.FileName,
            ["url"] = attachment.Url,
        }));
        return payloads;
    }

    private static Dictionary<string, object?> SerializePromptPart(OpenCodePromptPart part)
    {
        return part switch
        {
            OpenCodePromptTextPart text => new Dictionary<string, object?>
            {
                ["type"] = "text",
                ["text"] = text.Text,
            },
            OpenCodePromptFilePart file => SerializePromptFilePart(file),
            OpenCodePromptAgentMentionPart agent => new Dictionary<string, object?>
            {
                ["type"] = "agent",
                ["name"] = agent.AgentName,
                ["source"] = new Dictionary<string, object?>
                {
                    ["value"] = agent.SourceText,
                    ["start"] = agent.Start,
                    ["end"] = agent.End,
                },
            },
            _ => throw new NotSupportedException($"Prompt part type '{part.GetType().Name}' is not supported by the OpenCode runtime adapter."),
        };
    }

    private static Dictionary<string, object?> SerializePromptFilePart(OpenCodePromptFilePart file)
    {
        var payload = new Dictionary<string, object?>
        {
            ["type"] = "file",
            ["mime"] = file.MimeType,
            ["filename"] = file.FileName,
            ["url"] = file.Url,
        };

        if (!string.IsNullOrWhiteSpace(file.SourceText) || !string.IsNullOrWhiteSpace(file.SourcePath))
        {
            var source = new Dictionary<string, object?> { ["type"] = "file" };
            if (!string.IsNullOrWhiteSpace(file.SourcePath))
            {
                source["path"] = file.SourcePath;
            }

            if (!string.IsNullOrWhiteSpace(file.SourceText))
            {
                source["text"] = new Dictionary<string, object?>
                {
                    ["value"] = file.SourceText,
                    ["start"] = 0,
                    ["end"] = file.SourceText.Length,
                };
            }

            payload["source"] = source;
        }

        return payload;
    }

    public async Task CancelAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        EnsureActiveSession();

        SetState(OpenCodeSessionState.Cancelling, "Cancelling...");
        try
        {
            await SendAsync(HttpMethod.Post, $"/session/{SessionId}/abort", null, cancellationToken).ConfigureAwait(false);
            QueueRefresh(OpenCodeSessionChangeKind.State);
            EnsurePollingLoop();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await RecoverFromCommandFailureAsync(ex, OpenCodeSessionChangeKind.State, cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    public async Task RetryLastTurnAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        var lastPrompt = Messages
            .LastOrDefault(message => message.Role == OpenCodeMessageRole.User)?
            .Parts
            .OfType<OpenCodeTextMessagePart>()
            .Select(part => part.Text)
            .Where(text => !string.IsNullOrWhiteSpace(text))
            .ToArray();

        if (lastPrompt is null || lastPrompt.Length == 0)
        {
            throw new InvalidOperationException("There is no previous prompt to retry.");
        }

        await SubmitAsync(string.Join(Environment.NewLine, lastPrompt), cancellationToken).ConfigureAwait(false);
    }

    public Task SetModelAsync(OpenCodeModelSelection selection, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        var variant = ResolveSelectedModelVariant(selection, _preferredModel?.Variant ?? Capabilities.CurrentModel?.Variant);
        _preferredModel = new OpenCodeModelSelection(selection.ProviderId, selection.ModelId, variant);
        UpdateCapabilitiesFromMessages(Messages);
        NotifyChanged(OpenCodeSessionChangeKind.Capabilities);
        return Task.CompletedTask;
    }

    public Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        var model = _preferredModel ?? Capabilities.CurrentModel;
        _preferredModel = model is null
            ? null
            : new OpenCodeModelSelection(
                model.ProviderId,
                model.ModelId,
                ResolveSelectedModelVariant(new OpenCodeModelSelection(model.ProviderId, model.ModelId, variant), null));
        UpdateCapabilitiesFromMessages(Messages);
        NotifyChanged(OpenCodeSessionChangeKind.Capabilities);
        return Task.CompletedTask;
    }

    public Task SetAgentAsync(string agentName, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        if (string.IsNullOrWhiteSpace(agentName))
        {
            throw new ArgumentException("Agent name is required.", nameof(agentName));
        }

        _preferredAgent = agentName.Trim();
        Capabilities = Capabilities with { CurrentAgent = _preferredAgent };
        NotifyChanged(OpenCodeSessionChangeKind.Capabilities);
        return Task.CompletedTask;
    }

    public async Task ExecuteCommandAsync(OpenCodeCommandInvocation invocation, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(invocation);

        if (string.IsNullOrWhiteSpace(invocation.Name))
        {
            throw new ArgumentException("Command name is required.", nameof(invocation));
        }

        var commandName = invocation.Name.Trim();
        var command = ResolveExecutableRuntimeCommand(commandName);
        await EnsureActiveSessionAsync(cancellationToken).ConfigureAwait(false);

        SetState(OpenCodeSessionState.Running, $"Running /{commandName}...");
        var body = new Dictionary<string, object?>
        {
            ["command"] = command.Name,
            ["arguments"] = invocation.Arguments ?? string.Empty,
        };

        var agent = string.IsNullOrWhiteSpace(invocation.Agent) ? _preferredAgent : invocation.Agent;
        if (!string.IsNullOrWhiteSpace(agent))
        {
            body["agent"] = agent;
        }

        var model = invocation.Model ?? _preferredModel ?? Capabilities.CurrentModel;
        if (model is not null)
        {
            body["model"] = $"{model.ProviderId}/{model.ModelId}";
        }

        var variant = string.IsNullOrWhiteSpace(invocation.Variant) ? model?.Variant : invocation.Variant;
        if (!string.IsNullOrWhiteSpace(variant))
        {
            body["variant"] = variant;
        }

        if (invocation.FileParts.Count > 0)
        {
            body["parts"] = invocation.FileParts.Select(SerializePromptFilePart).ToArray();
        }

        await SendRuntimeCommandAsync($"/session/{SessionId}/command", body, cancellationToken).ConfigureAwait(false);
    }

    public async Task ExecuteShellCommandAsync(OpenCodeShellCommandInvocation invocation, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(invocation);
        await EnsureActiveSessionAsync(cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(invocation.Command))
        {
            throw new ArgumentException("Shell command is required.", nameof(invocation));
        }

        SetState(OpenCodeSessionState.Running, "Running shell command...");
        var agent = string.IsNullOrWhiteSpace(invocation.Agent) ? _preferredAgent : invocation.Agent;
        var body = new Dictionary<string, object?>
        {
            ["agent"] = string.IsNullOrWhiteSpace(agent) ? Capabilities.CurrentAgent ?? "build" : agent,
            ["command"] = invocation.Command,
        };

        var model = invocation.Model ?? _preferredModel ?? Capabilities.CurrentModel;
        if (model is not null)
        {
            body["model"] = new Dictionary<string, object?>
            {
                ["providerID"] = model.ProviderId,
                ["modelID"] = model.ModelId,
            };
        }

        await SendRuntimeCommandAsync($"/session/{SessionId}/shell", body, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<OpenCodeFileMentionOption>> SearchFilesAsync(
        string query,
        bool includeDirectories = true,
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        EnsureRuntimeInitialized();

        var safeLimit = Math.Clamp(limit, 1, 200);
        var path = $"/find/file?query={Uri.EscapeDataString(query ?? string.Empty)}&dirs={includeDirectories.ToString().ToLowerInvariant()}&limit={safeLimit.ToString(CultureInfo.InvariantCulture)}";
        using var document = await SendAndReadDocumentAsync(HttpMethod.Get, path, null, cancellationToken).ConfigureAwait(false);
        return ParseFileMentionOptions(document.RootElement).ToReadOnly();
    }

    public async Task<OpenCodeCompactedTranscriptRange> RecallCompactedRangeAsync(OpenCodeCompactionRangeReference reference, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        EnsureActiveSession();
        ArgumentNullException.ThrowIfNull(reference);

        var query = $"marker={Uri.EscapeDataString(reference.MarkerId)}";
        if (!string.IsNullOrWhiteSpace(reference.TailStartMessageId))
        {
            query += $"&tail_start_id={Uri.EscapeDataString(reference.TailStartMessageId)}";
        }

        if (IsRouteUnsupported(_routeSupport.CompactionRecall))
        {
            throw new NotSupportedException("The active OpenCode runtime does not expose compacted transcript range recall.");
        }

        using var document = await SendAndReadOptionalDocumentAsync(HttpMethod.Get, $"/session/{SessionId}/compacted_range?{query}", null, cancellationToken).ConfigureAwait(false);
        if (document is null)
        {
            MarkCompactionRecallRouteUnsupported();
            throw new NotSupportedException("The active OpenCode runtime does not expose compacted transcript range recall.");
        }

        MarkCompactionRecallRouteSupported();
        return ParseCompactedTranscriptRange(document.RootElement, reference);
    }

    public async Task<OpenCodeRuntimeActionResult> ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind action, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        EnsureActiveSession();

        var actionOption = ResolveExecutableRuntimeAction(action);

        if (action == OpenCodeRuntimeActionKind.Share && _shareUri is not null)
        {
            return new OpenCodeRuntimeActionResult(action, "Share URL already exists.") { ShareUri = actionOption.ShareUri ?? _shareUri };
        }

        var model = GetRuntimeActionModel();
        var request = action switch
        {
            OpenCodeRuntimeActionKind.Compact when model is not null => (HttpMethod.Post, $"/session/{SessionId}/summarize", (object?)new { providerID = model.ProviderId, modelID = model.ModelId }),
            OpenCodeRuntimeActionKind.Compact => throw new InvalidOperationException("A selected model is required to compact the active session."),
            OpenCodeRuntimeActionKind.Undo => (HttpMethod.Post, $"/session/{SessionId}/revert", (object?)new { messageID = GetLastVisibleUserMessageId() }),
            OpenCodeRuntimeActionKind.Redo => (HttpMethod.Post, $"/session/{SessionId}/unrevert", (object?)new { }),
            OpenCodeRuntimeActionKind.Fork => (HttpMethod.Post, $"/session/{SessionId}/fork", (object?)new { }),
            OpenCodeRuntimeActionKind.Share => (HttpMethod.Post, $"/session/{SessionId}/share", (object?)new { }),
            OpenCodeRuntimeActionKind.Unshare => (HttpMethod.Delete, $"/session/{SessionId}/share", (object?)null),
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
        };

        using var document = await SendAndReadDocumentAsync(request.Item1, request.Item2, request.Item3, cancellationToken).ConfigureAwait(false);
        QueueRefresh(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.Capabilities);
        return ParseRuntimeActionResult(action, document.RootElement);
    }

    private string GetLastVisibleUserMessageId()
    {
        var message = GetVisibleUserMessages(Messages).LastOrDefault();
        if (message is null)
        {
            throw new InvalidOperationException("There is no user message to undo in the active session.");
        }

        return message.Id;
    }

    private OpenCodeModelSelection? GetRuntimeActionModel()
    {
        if (_preferredModel is not null)
        {
            return _preferredModel;
        }

        if (Capabilities.CurrentModel is not null
            && (Capabilities.AvailableModels.Count == 0 || Capabilities.AvailableModels.Any(model => IsSameModel(model, Capabilities.CurrentModel))))
        {
            return Capabilities.CurrentModel;
        }

        var fallback = Capabilities.AvailableModels.FirstOrDefault();
        return fallback is null ? null : new OpenCodeModelSelection(fallback.ProviderId, fallback.ModelId, fallback.Variants.FirstOrDefault());
    }

    private static bool IsSameModel(OpenCodeModelOption option, OpenCodeModelSelection selection)
    {
        return string.Equals(option.ProviderId, selection.ProviderId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(option.ModelId, selection.ModelId, StringComparison.OrdinalIgnoreCase);
    }

    private string? ResolveSelectedModelVariant(OpenCodeModelSelection selection, string? fallbackVariant)
    {
        var selectedModel = Capabilities.AvailableModels.FirstOrDefault(option => IsSameModel(option, selection));
        var requestedVariant = NormalizeVariant(selection.Variant);
        if (!string.IsNullOrWhiteSpace(requestedVariant))
        {
            if (selectedModel is null || selectedModel.Variants.Count == 0)
            {
                return requestedVariant;
            }

            return selectedModel.Variants.FirstOrDefault(variant => string.Equals(variant, requestedVariant, StringComparison.OrdinalIgnoreCase));
        }

        var normalizedFallbackVariant = NormalizeVariant(fallbackVariant);
        if (selectedModel is null || string.IsNullOrWhiteSpace(normalizedFallbackVariant))
        {
            return null;
        }

        return selectedModel.Variants.FirstOrDefault(variant => string.Equals(variant, normalizedFallbackVariant, StringComparison.OrdinalIgnoreCase));
    }

    private static string? ResolveAvailableVariant(OpenCodeModelOption selectedModel, string? variant)
    {
        var normalizedVariant = NormalizeVariant(variant);
        if (string.IsNullOrWhiteSpace(normalizedVariant))
        {
            return null;
        }

        return selectedModel.Variants.Count == 0
            ? normalizedVariant
            : selectedModel.Variants.FirstOrDefault(available => string.Equals(available, normalizedVariant, StringComparison.OrdinalIgnoreCase));
    }

    private static string? NormalizeVariant(string? variant)
    {
        return string.IsNullOrWhiteSpace(variant) ? null : variant;
    }

    public Task<OpenCodeSessionSnapshot> ExportSnapshotAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        EnsureActiveSession();
        cancellationToken.ThrowIfCancellationRequested();

        if (TryBuildStableSnapshotForCurrentState(State, out var snapshot))
        {
            return Task.FromResult(snapshot);
        }

        if (_lastRecoverableSnapshot is null)
        {
            throw new InvalidOperationException("There is no recoverable snapshot boundary available to export.");
        }

        var notices = _lastRecoverableSnapshot.RestoreNotices
            .Append(CreateInterruptedNotice(State))
            .ToReadOnly();
        return Task.FromResult(_lastRecoverableSnapshot with
        {
            CapturedAtUtc = DateTimeOffset.UtcNow,
            CapturedState = State,
            RestoreNotices = notices,
        });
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

        if (HasSnapshotCapabilities(snapshot.Capabilities))
        {
            Capabilities = NormalizeImportedRouteCapabilities(snapshot.Capabilities);
        }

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

    public async Task RespondToApprovalAsync(OpenCodeApprovalDecision decision, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        EnsureActiveSession();

        if (_restoredPendingApproval is not null
            && string.Equals(_restoredPendingApproval.RequestId, decision.RequestId, StringComparison.Ordinal))
        {
            _restoredPendingApproval = null;
            _restoredMessagePrefix.Add(CreateNoticeMessage(
                "restored-approval-resolved",
                $"Restored approval '{decision.RequestId}' was answered with '{decision.Reply}'."));
            RebuildCombinedState();
            SetState(OpenCodeSessionState.Ready, "Ready");
            await CaptureRecoverableBoundaryAsync(cancellationToken).ConfigureAwait(false);
            NotifyChanged(OpenCodeSessionChangeKind.Transcript);
            NotifyChanged(OpenCodeSessionChangeKind.Approval);
            NotifyChanged(OpenCodeSessionChangeKind.State);
            return;
        }

        var reply = decision.Reply switch
        {
            OpenCodeApprovalReply.Once => "once",
            OpenCodeApprovalReply.Always => "always",
            OpenCodeApprovalReply.Reject => "reject",
            _ => throw new ArgumentOutOfRangeException(nameof(decision)),
        };

        try
        {
            await SendAsync(HttpMethod.Post, $"/permission/{decision.RequestId}/reply", new
            {
                reply,
                message = decision.Message ?? string.Empty,
            }, cancellationToken).ConfigureAwait(false);
            QueueRefresh(OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.State);
            EnsurePollingLoop();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await RecoverFromCommandFailureAsync(
                ex,
                OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.State,
                cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    public async Task RespondToQuestionAsync(OpenCodeQuestionResponse response, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        EnsureActiveSession();

        if (_restoredPendingQuestion is not null
            && string.Equals(_restoredPendingQuestion.RequestId, response.RequestId, StringComparison.Ordinal))
        {
            _restoredPendingQuestion = null;
            var answerSummary = string.Join(
                "; ",
                response.Answers.Select(answer => string.Join(", ", answer.Where(item => !string.IsNullOrWhiteSpace(item)))));
            _restoredMessagePrefix.Add(CreateNoticeMessage(
                "restored-question-resolved",
                string.IsNullOrWhiteSpace(answerSummary)
                    ? $"Restored question '{response.RequestId}' was answered."
                    : $"Restored question '{response.RequestId}' was answered with: {answerSummary}."));
            RebuildCombinedState();
            SetState(OpenCodeSessionState.Ready, "Ready");
            await CaptureRecoverableBoundaryAsync(cancellationToken).ConfigureAwait(false);
            NotifyChanged(OpenCodeSessionChangeKind.Transcript);
            NotifyChanged(OpenCodeSessionChangeKind.Question);
            NotifyChanged(OpenCodeSessionChangeKind.State);
            return;
        }

        try
        {
            await SendAsync(HttpMethod.Post, $"/question/{response.RequestId}/reply", new
            {
                answers = response.Answers,
            }, cancellationToken).ConfigureAwait(false);
            QueueRefresh(OpenCodeSessionChangeKind.Question | OpenCodeSessionChangeKind.State);
            EnsurePollingLoop();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await RecoverFromCommandFailureAsync(
                ex,
                OpenCodeSessionChangeKind.Question | OpenCodeSessionChangeKind.State,
                cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    public async Task RejectQuestionAsync(string requestId, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        EnsureActiveSession();

        if (_restoredPendingQuestion is not null
            && string.Equals(_restoredPendingQuestion.RequestId, requestId, StringComparison.Ordinal))
        {
            _restoredPendingQuestion = null;
            _restoredMessagePrefix.Add(CreateNoticeMessage(
                "restored-question-rejected",
                $"Restored question '{requestId}' was rejected after resume."));
            RebuildCombinedState();
            SetState(OpenCodeSessionState.Ready, "Ready");
            await CaptureRecoverableBoundaryAsync(cancellationToken).ConfigureAwait(false);
            NotifyChanged(OpenCodeSessionChangeKind.Transcript);
            NotifyChanged(OpenCodeSessionChangeKind.Question);
            NotifyChanged(OpenCodeSessionChangeKind.State);
            return;
        }

        try
        {
            await SendAsync(HttpMethod.Post, $"/question/{requestId}/reject", null, cancellationToken).ConfigureAwait(false);
            QueueRefresh(OpenCodeSessionChangeKind.Question | OpenCodeSessionChangeKind.State);
            EnsurePollingLoop();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await RecoverFromCommandFailureAsync(
                ex,
                OpenCodeSessionChangeKind.Question | OpenCodeSessionChangeKind.State,
                cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _disposeCts.Cancel();

        if (_eventLoopTask is not null)
        {
            try
            {
                await _eventLoopTask.ConfigureAwait(false);
            }
            catch
            {
            }
        }

        _eventLoopCts?.Dispose();

        if (_pollingTask is not null)
        {
            try
            {
                await _pollingTask.ConfigureAwait(false);
            }
            catch
            {
            }
        }

        _httpClient?.Dispose();
        if (_serverProcess is not null)
        {
            await _serverProcess.DisposeAsync().ConfigureAwait(false);
        }

        _sessionLifecycleLock.Dispose();
        _refreshLock.Dispose();
        _disposeCts.Dispose();
        SetState(OpenCodeSessionState.Disposed, "Disposed");
    }

    private HttpClient CreateHttpClient(Uri endpoint)
    {
        var client = new HttpClient
        {
            BaseAddress = endpoint,
            Timeout = Timeout.InfiniteTimeSpan,
        };
        client.DefaultRequestHeaders.Add("x-opencode-directory", Uri.EscapeDataString(_normalizedWorkspacePath));
        return client;
    }

    private async Task EnsureHealthyAsync(CancellationToken cancellationToken)
    {
        using var response = await _httpClient!.GetAsync("/global/health", cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
    }

    private bool HasActiveSession => !string.IsNullOrWhiteSpace(SessionId);

    private async Task EnsureActiveSessionAsync(CancellationToken cancellationToken)
    {
        EnsureRuntimeInitialized();
        if (HasActiveSession)
        {
            return;
        }

        await _sessionLifecycleLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (HasActiveSession)
            {
                return;
            }

            SetState(OpenCodeSessionState.Initializing, "Creating OpenCode session...");
            NotifyChanged(OpenCodeSessionChangeKind.State);
            var sessionInfo = await CreateSessionAsync(cancellationToken).ConfigureAwait(false);
            ApplySessionInfo(sessionInfo);
            Capabilities = ApplySessionScopedCapabilities(Capabilities);
            StartEventLoopIfNeeded();
            SetState(OpenCodeSessionState.Ready, "Ready");
            NotifyChanged(OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.Capabilities | OpenCodeSessionChangeKind.Title);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LastError = ex.Message;
            SetState(OpenCodeSessionState.Faulted, ex.Message);
            NotifyChanged(OpenCodeSessionChangeKind.Error | OpenCodeSessionChangeKind.State);
            throw;
        }
        finally
        {
            _sessionLifecycleLock.Release();
        }
    }

    private void StartEventLoopIfNeeded()
    {
        if (_disposed || !HasActiveSession)
        {
            return;
        }

        var sessionId = SessionId;
        lock (_eventLoopSync)
        {
            if (_disposed || string.IsNullOrWhiteSpace(sessionId) || !string.Equals(SessionId, sessionId, StringComparison.Ordinal))
            {
                return;
            }

            if (_eventLoopTask is { IsCompleted: false }
                && string.Equals(_eventLoopSessionId, sessionId, StringComparison.Ordinal))
            {
                return;
            }

            _eventLoopCts?.Cancel();
            var loopCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token);
            _eventLoopCts = loopCts;
            _eventLoopSessionId = sessionId;
            var generation = ++_eventLoopGeneration;
            _eventLoopTask = Task.Run(() => RunEventLoopAsync(sessionId, generation, loopCts.Token), loopCts.Token);
        }
    }

    private void CancelEventLoopForSessionChange()
    {
        lock (_eventLoopSync)
        {
            _eventLoopGeneration++;
            _eventLoopCts?.Cancel();
            _eventLoopCts = null;
            _eventLoopSessionId = null;
        }
    }

    private bool IsCurrentEventLoopSession(string sessionId, long generation)
    {
        lock (_eventLoopSync)
        {
            return !_disposed
                   && generation == _eventLoopGeneration
                   && HasActiveSession
                   && string.Equals(SessionId, sessionId, StringComparison.Ordinal);
        }
    }

    private void ApplySessionInfo(UpstreamSessionInfo sessionInfo)
    {
        SessionId = sessionInfo.Id;
        _shareUri = sessionInfo.ShareUri;
        _revertMessageId = sessionInfo.RevertMessageId;
        UpdateTitle(sessionInfo.Title);
        Capabilities = ApplySessionScopedCapabilities(Capabilities);
    }

    private async Task<UpstreamSessionInfo> CreateSessionAsync(CancellationToken cancellationToken)
    {
        var title = string.IsNullOrWhiteSpace(_configuration.SessionTitle) ? null : _configuration.SessionTitle.Trim();
        object body = title is null ? new { } : new { title };
        using var document = await SendAndReadDocumentAsync(
            HttpMethod.Post,
            "/session",
            body,
            cancellationToken).ConfigureAwait(false);
        return ParseSessionInfo(document.RootElement);
    }

    private async Task<UpstreamSessionInfo> AttachSessionAsync(string sessionId, CancellationToken cancellationToken)
    {
        SessionId = sessionId.Trim();
        return await LoadSessionInfoAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<UpstreamSessionInfo> LoadSessionInfoAsync(CancellationToken cancellationToken)
    {
        using var document = await SendAndReadDocumentAsync(HttpMethod.Get, $"/session/{SessionId}", null, cancellationToken).ConfigureAwait(false);
        return ParseSessionInfo(document.RootElement);
    }

    private static UpstreamSessionInfo ParseSessionInfo(JsonElement info)
    {
        Uri? shareUri = null;
        if (info.TryGetProperty("share", out var share)
            && share.ValueKind == JsonValueKind.Object
            && Uri.TryCreate(GetOptionalString(share, "url"), UriKind.Absolute, out var parsedShareUri))
        {
            shareUri = parsedShareUri;
        }

        var revertMessageId = info.TryGetProperty("revert", out var revert) && revert.ValueKind == JsonValueKind.Object
            ? GetOptionalString(revert, "messageID") ?? GetOptionalString(revert, "messageId")
            : null;

        return new UpstreamSessionInfo(
            GetOptionalString(info, "id") ?? throw new InvalidOperationException("OpenCode did not return a session id."),
            NormalizeUpstreamSessionTitle(GetOptionalString(info, "title")),
            shareUri,
            revertMessageId);
    }

    private bool TryApplySessionInfoFromProperties(JsonElement properties)
    {
        if (!properties.TryGetProperty("info", out var info) || info.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var parsed = ParseSessionInfo(info);
        _shareUri = parsed.ShareUri;
        _revertMessageId = parsed.RevertMessageId;
        Capabilities = ApplySessionScopedCapabilities(Capabilities);
        return UpdateTitle(parsed.Title);
    }

    private bool UpdateTitle(string? title)
    {
        title = string.IsNullOrWhiteSpace(title) ? null : title.Trim();
        if (string.Equals(Title, title, StringComparison.Ordinal))
        {
            return false;
        }

        Title = title;
        return true;
    }

    private static string? NormalizeUpstreamSessionTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return null;
        }

        var trimmed = title.Trim();
        var match = DefaultSessionTitlePattern.Match(trimmed);
        return match.Success ? match.Groups[1].Value : trimmed;
    }

    private async Task RunEventLoopAsync(string sessionId, long generation, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            if (!IsCurrentEventLoopSession(sessionId, generation))
            {
                return;
            }

            try
            {
                await RunEventStreamOnceAsync(sessionId, generation, cancellationToken).ConfigureAwait(false);
                if (!cancellationToken.IsCancellationRequested)
                {
                    throw new IOException("OpenCode event stream disconnected unexpectedly.");
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception) when (!_disposed)
            {
                EnsurePollingLoop();

                try
                {
                    await Task.Delay(EventReconnectDelay, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return;
                }
            }
        }
    }

    private async Task RunEventStreamOnceAsync(string sessionId, long generation, CancellationToken cancellationToken)
    {
        var path = CreateEventStreamPath(sessionId);
        var filtered = !string.Equals(path, "/event", StringComparison.Ordinal);
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        using var response = await SendEventStreamRequestAsync(request, filtered, cancellationToken).ConfigureAwait(false);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var reader = new StreamReader(stream);
        var builder = new StringBuilder();
        var receivedEvent = false;

        while (!cancellationToken.IsCancellationRequested)
        {
            if (!IsCurrentEventLoopSession(sessionId, generation))
            {
                return;
            }

            var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (line is null)
            {
                if (filtered && !receivedEvent)
                {
                    MarkEventStreamUnfilteredFallback("filtered-stream-ended-before-event");
                }

                return;
            }

            if (line.Length == 0)
            {
                if (builder.Length > 0)
                {
                    receivedEvent = true;
                    await HandleServerSentEventAsync(builder.ToString(), sessionId, generation, cancellationToken).ConfigureAwait(false);
                    builder.Clear();
                }

                continue;
            }

            if (!line.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append('\n');
            }

            builder.Append(line[5..].TrimStart());
        }
    }

    private async Task<HttpResponseMessage> SendEventStreamRequestAsync(
        HttpRequestMessage request,
        bool filtered,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await _httpClient!
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var statusCode = response.StatusCode;
                var reasonPhrase = response.ReasonPhrase;
                response.Dispose();
                throw new HttpRequestException(
                    $"OpenCode event stream returned {(int)statusCode} ({reasonPhrase}).",
                    null,
                    statusCode);
            }

            return response;
        }
        catch (Exception ex) when (filtered && ex is not OperationCanceledException)
        {
            MarkEventStreamUnfilteredFallback("filtered-stream-connect-failed");
            throw;
        }
    }

    private string CreateEventStreamPath(string sessionId)
    {
        lock (_eventLoopSync)
        {
            return _eventStreamUseUnfiltered || string.IsNullOrWhiteSpace(sessionId)
                ? "/event"
                : $"/event?sessionID={Uri.EscapeDataString(sessionId)}";
        }
    }

    private void MarkEventStreamUnfilteredFallback(string reason)
    {
        lock (_eventLoopSync)
        {
            _eventStreamUseUnfiltered = true;
        }

        RecordDiagnosticEvent("sse", "event.filtered-fallback", null, reason, null, null, null, null);
    }

    private async Task HandleServerSentEventAsync(string payload, string eventLoopSessionId, long generation, CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(payload);
        var root = document.RootElement;
        if (!root.TryGetProperty("type", out var typeProperty) || typeProperty.ValueKind != JsonValueKind.String)
        {
            return;
        }

        var type = typeProperty.GetString();
        if (string.IsNullOrWhiteSpace(type))
        {
            return;
        }

        if (type == "server.heartbeat")
        {
            return;
        }

        if (!IsCurrentEventLoopSession(eventLoopSessionId, generation))
        {
            return;
        }

        var hasProperties = root.TryGetProperty("properties", out var properties) && properties.ValueKind == JsonValueKind.Object;
        var sessionMatched = hasProperties && IsCurrentSessionEvent(properties);
        RecordDiagnosticEvent(
            "sse",
            type,
            hasProperties ? sessionMatched : null,
            !hasProperties || type == "server.connected" || sessionMatched ? "received" : "ignored-session-mismatch",
            hasProperties ? GetDiagnosticMessageId(properties) : null,
            hasProperties ? GetDiagnosticPartId(properties) : null,
            null,
            payload);

        if (type == "server.connected")
        {
            if (HasActiveSession)
            {
                QueueRefresh(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Title);
            }

            return;
        }

        if (!hasProperties)
        {
            return;
        }

        if (!sessionMatched)
        {
            return;
        }

        switch (type)
        {
            case "session.status":
                if (!TryParseUpstreamStatusFromProperties(properties, out var status))
                {
                    return;
                }

                UpdateUpstreamStatus(status);
                QueueRefresh(OpenCodeSessionChangeKind.State);
                return;
            case "session.idle":
                UpdateUpstreamStatus(IdleStatus);
                QueueRefresh(OpenCodeSessionChangeKind.State);
                return;
            case "permission.asked":
            case "permission.updated":
            case "permission.replied":
                QueueRefresh(OpenCodeSessionChangeKind.Approval);
                return;
            case "question.asked":
            case "question.replied":
            case "question.rejected":
                QueueRefresh(OpenCodeSessionChangeKind.Question);
                return;
            case "message.updated":
                if (!await TryApplyMessageUpdatedAsync(properties, cancellationToken).ConfigureAwait(false))
                {
                    QueueRefresh(OpenCodeSessionChangeKind.Transcript);
                }

                return;
            case "message.removed":
                if (!await TryApplyMessageRemovedAsync(properties, cancellationToken).ConfigureAwait(false))
                {
                    QueueRefresh(OpenCodeSessionChangeKind.Transcript);
                }

                return;
            case "message.part.updated":
                if (!await TryApplyPartUpdatedAsync(properties, cancellationToken).ConfigureAwait(false))
                {
                    QueueRefresh(OpenCodeSessionChangeKind.Transcript);
                }

                return;
            case "message.part.delta":
                if (!await TryApplyPartDeltaAsync(properties, cancellationToken).ConfigureAwait(false))
                {
                    QueueRefresh(OpenCodeSessionChangeKind.Transcript);
                }

                return;
            case "message.part.removed":
                if (!await TryApplyPartRemovedAsync(properties, cancellationToken).ConfigureAwait(false))
                {
                    QueueRefresh(OpenCodeSessionChangeKind.Transcript);
                }

                return;
            case "session.updated":
                if (TryApplySessionInfoFromProperties(properties))
                {
                    NotifyChanged(OpenCodeSessionChangeKind.Title);
                }

                QueueRefresh(OpenCodeSessionChangeKind.Transcript);
                return;
            case "todo.updated":
                if (TryApplyTodoUpdated(properties))
                {
                    NotifyChanged(OpenCodeSessionChangeKind.TaskProgress | OpenCodeSessionChangeKind.Capabilities);
                    return;
                }

                QueueRefresh(OpenCodeSessionChangeKind.TaskProgress | OpenCodeSessionChangeKind.Capabilities);
                return;
            case "session.created":
            case "session.deleted":
            case "session.diff":
            case "session.compacted":
            case "session.error":
                QueueRefresh(OpenCodeSessionChangeKind.Transcript);
                return;
            default:
                return;
        }
    }

    private bool IsCurrentSessionEvent(JsonElement properties)
    {
        return HasActiveSession
               && properties.TryGetProperty("sessionID", out var sessionIdProperty)
               && sessionIdProperty.ValueKind == JsonValueKind.String
               && string.Equals(sessionIdProperty.GetString(), SessionId, StringComparison.Ordinal);
    }

    private static bool TryParseUpstreamStatusFromProperties(JsonElement properties, out UpstreamSessionStatus status)
    {
        status = IdleStatus;
        return properties.TryGetProperty("status", out var statusElement)
               && TryParseUpstreamStatus(statusElement, out status);
    }

    private static bool TryParseUpstreamStatus(JsonElement statusElement, out UpstreamSessionStatus status)
    {
        status = IdleStatus;
        if (statusElement.ValueKind != JsonValueKind.Object
            || !statusElement.TryGetProperty("type", out var typeProperty)
            || typeProperty.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        var type = typeProperty.GetString();
        if (string.IsNullOrWhiteSpace(type))
        {
            return false;
        }

        status = new UpstreamSessionStatus(
            type,
            statusElement.TryGetProperty("attempt", out var attempt) && attempt.ValueKind == JsonValueKind.Number
                ? attempt.GetInt32()
                : null,
            statusElement.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String
                ? message.GetString()
                : null);
        return true;
    }

    private void UpdateUpstreamStatus(UpstreamSessionStatus status)
    {
        _upstreamBusy = string.Equals(status.Type, "busy", StringComparison.Ordinal)
                        || string.Equals(status.Type, "retry", StringComparison.Ordinal);
        if (string.Equals(status.Type, "retry", StringComparison.Ordinal))
        {
            _retryAttempt = status.RetryAttempt;
            _retryMessage = status.RetryMessage;
            return;
        }

        _retryAttempt = null;
        _retryMessage = null;
    }

    private async Task<bool> TryApplyMessageUpdatedAsync(JsonElement properties, CancellationToken cancellationToken)
    {
        if (!properties.TryGetProperty("info", out var info) || info.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var messageId = GetOptionalString(info, "id");
        if (string.IsNullOrWhiteSpace(messageId))
        {
            return false;
        }

        await _refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureInitialized();
            var existing = _liveMessages.FirstOrDefault(message => string.Equals(message.Id, messageId, StringComparison.Ordinal));
            var message = ParseMessageInfo(info, existing?.Parts ?? Array.Empty<OpenCodeMessagePart>());
            _liveMessages = UpsertLiveMessage(_liveMessages, message);
            if (!_livePartIdsByMessageId.ContainsKey(message.Id))
            {
                _livePartIdsByMessageId[message.Id] = [];
            }

            ApplyLiveTranscriptMutation();
        }
        finally
        {
            _refreshLock.Release();
        }

        NotifyChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity | OpenCodeSessionChangeKind.Capabilities);
        return true;
    }

    private async Task<bool> TryApplyMessageRemovedAsync(JsonElement properties, CancellationToken cancellationToken)
    {
        var messageId = GetOptionalString(properties, "messageID");
        if (string.IsNullOrWhiteSpace(messageId))
        {
            return false;
        }

        await _refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        var changed = false;
        try
        {
            EnsureInitialized();
            var messages = _liveMessages.ToList();
            if (messages.RemoveAll(message => string.Equals(message.Id, messageId, StringComparison.Ordinal)) == 0)
            {
                return false;
            }

            _liveMessages = messages.ToReadOnly();
            _livePartIdsByMessageId.Remove(messageId);
            ApplyLiveTranscriptMutation();
            changed = true;
        }
        finally
        {
            _refreshLock.Release();
        }

        if (changed)
        {
            NotifyChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity | OpenCodeSessionChangeKind.Capabilities);
        }

        return changed;
    }

    private async Task<bool> TryApplyPartUpdatedAsync(JsonElement properties, CancellationToken cancellationToken)
    {
        if (!properties.TryGetProperty("part", out var partElement) || partElement.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (!TryParseLivePartIdentity(partElement, out var partId, out var messageId))
        {
            return false;
        }

        await _refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureInitialized();
            var messageIndex = FindLiveMessageIndex(messageId);
            if (messageIndex < 0)
            {
                return false;
            }

            var message = _liveMessages[messageIndex];
            if (!TryParseMessagePart(partElement, GetDefaultTextFormat(message.Role), out var part))
            {
                return false;
            }

            var parts = message.Parts.ToList();
            var partIds = GetLivePartIds(message.Id, parts.Count);
            var partIndex = partIds.FindIndex(id => string.Equals(id, partId, StringComparison.Ordinal));
            if (partIndex >= 0)
            {
                parts[partIndex] = MergeLivePartUpdate(parts[partIndex], part);
            }
            else
            {
                partIndex = GetPartInsertIndex(partIds, partId);
                partIds.Insert(partIndex, partId);
                parts.Insert(partIndex, part);
            }

            ReplaceLiveMessagePartList(messageIndex, message with { Parts = new ReadOnlyCollection<OpenCodeMessagePart>(parts) }, partIds);
            ApplyLiveTranscriptMutation();
        }
        finally
        {
            _refreshLock.Release();
        }

        NotifyChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity | OpenCodeSessionChangeKind.Capabilities);
        return true;
    }

    private async Task<bool> TryApplyPartRemovedAsync(JsonElement properties, CancellationToken cancellationToken)
    {
        var messageId = GetOptionalString(properties, "messageID");
        var partId = GetOptionalString(properties, "partID");
        if (string.IsNullOrWhiteSpace(messageId) || string.IsNullOrWhiteSpace(partId))
        {
            return false;
        }

        await _refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        var changed = false;
        try
        {
            EnsureInitialized();
            var messageIndex = FindLiveMessageIndex(messageId);
            if (messageIndex < 0)
            {
                return false;
            }

            var message = _liveMessages[messageIndex];
            var parts = message.Parts.ToList();
            var partIds = GetLivePartIds(message.Id, parts.Count);
            var partIndex = partIds.FindIndex(id => string.Equals(id, partId, StringComparison.Ordinal));
            if (partIndex < 0 || partIndex >= parts.Count)
            {
                return false;
            }

            partIds.RemoveAt(partIndex);
            parts.RemoveAt(partIndex);
            ReplaceLiveMessagePartList(messageIndex, message with { Parts = new ReadOnlyCollection<OpenCodeMessagePart>(parts) }, partIds);
            ApplyLiveTranscriptMutation();
            changed = true;
        }
        finally
        {
            _refreshLock.Release();
        }

        if (changed)
        {
            NotifyChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity | OpenCodeSessionChangeKind.Capabilities);
        }

        return changed;
    }

    private async Task<bool> TryApplyPartDeltaAsync(JsonElement properties, CancellationToken cancellationToken)
    {
        var messageId = GetOptionalString(properties, "messageID");
        var partId = GetOptionalString(properties, "partID");
        var field = GetOptionalString(properties, "field");
        var delta = GetOptionalString(properties, "delta");
        if (string.IsNullOrWhiteSpace(messageId)
            || string.IsNullOrWhiteSpace(partId)
            || !string.Equals(field, "text", StringComparison.Ordinal)
            || string.IsNullOrEmpty(delta))
        {
            return false;
        }

        var shouldNotify = false;
        await _refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureInitialized();
            var messageIndex = FindLiveMessageIndex(messageId);
            if (messageIndex < 0 || !_livePartIdsByMessageId.TryGetValue(messageId, out var partIds))
            {
                return false;
            }

            var partIndex = partIds.FindIndex(id => string.Equals(id, partId, StringComparison.Ordinal));
            var message = _liveMessages[messageIndex];
            if (partIndex < 0 || partIndex >= message.Parts.Count)
            {
                return false;
            }

            var parts = message.Parts.ToList();
            OpenCodeMessagePart? updated = parts[partIndex] switch
            {
                OpenCodeTextMessagePart text => text with { Text = text.Text + delta },
                OpenCodeReasoningMessagePart reasoning => reasoning with { Text = reasoning.Text + delta },
                _ => null,
            };
            if (updated is null)
            {
                return false;
            }

            parts[partIndex] = updated;
            ReplaceLiveMessagePartList(messageIndex, message with { Parts = new ReadOnlyCollection<OpenCodeMessagePart>(parts) }, partIds);
            RebuildCombinedState();
            RefreshStreamingCompactionBoundaries();
            _pendingStreamingDeltaCharacters += delta.Length;
            var now = DateTimeOffset.UtcNow;
            shouldNotify = _pendingStreamingDeltaCharacters >= StreamingDeltaNotifyCharacterThreshold
                || now - _lastStreamingDeltaNotificationUtc >= StreamingDeltaNotifyInterval;
            if (shouldNotify)
            {
                _pendingStreamingDeltaCharacters = 0;
                _lastStreamingDeltaNotificationUtc = now;
            }
        }
        finally
        {
            _refreshLock.Release();
        }

        if (shouldNotify)
        {
            NotifyChanged(OpenCodeSessionChangeKind.Transcript);
        }

        return true;
    }

    private void ApplyLiveTranscriptMutation()
    {
        RebuildCombinedState();
        UpdateCapabilitiesFromMessages(Messages);
        RefreshStreamingCompactionBoundaries();
        _pendingStreamingDeltaCharacters = 0;
        _lastStreamingDeltaNotificationUtc = DateTimeOffset.MinValue;
    }

    private void RefreshStreamingCompactionBoundaries(bool clearWhenNoLiveCompactionCandidate = false, bool preserveExistingCompactionOnly = false)
    {
        var hasLiveSummaryOverlay = TryOverlayLiveCompactionSummaryText(WorkBoundaries, Messages, out var updatedBoundaries);
        var provisionalBoundaries = CreateProvisionalStreamingCompactionBoundaries(Messages, _upstreamBusy && IsLiveTranscriptState(State));
        if (provisionalBoundaries.Count > 0)
        {
            WorkBoundaries = MergeStreamingCompactionBoundaries(updatedBoundaries, provisionalBoundaries, Messages, preserveExistingCompactionOnly);
            if (!Capabilities.SupportsAuthoritativeWorkBoundaries)
            {
                Capabilities = Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            }

            return;
        }

        if (hasLiveSummaryOverlay)
        {
            WorkBoundaries = updatedBoundaries;
            if (!Capabilities.SupportsAuthoritativeWorkBoundaries)
            {
                Capabilities = Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            }

            return;
        }

        if (!clearWhenNoLiveCompactionCandidate)
        {
            return;
        }

        WorkBoundaries = Array.Empty<OpenCodeTranscriptWorkBoundary>();
        if (!HasEffectiveWorkBoundarySupport() && Capabilities.SupportsAuthoritativeWorkBoundaries)
        {
            Capabilities = Capabilities with { SupportsAuthoritativeWorkBoundaries = false };
        }
    }

    private static bool TryOverlayLiveCompactionSummaryText(
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> boundaries,
        IReadOnlyList<OpenCodeMessage> messages,
        out IReadOnlyList<OpenCodeTranscriptWorkBoundary> updatedBoundaries)
    {
        updatedBoundaries = boundaries;
        if (boundaries.Count == 0 || messages.Count == 0)
        {
            return false;
        }

        Dictionary<string, OpenCodeMessage>? messagesById = null;
        OpenCodeMessage? FindMessage(string id)
        {
            messagesById ??= messages.ToDictionary(message => message.Id, StringComparer.Ordinal);
            return messagesById.GetValueOrDefault(id);
        }

        var hasLiveSummary = false;
        OpenCodeTranscriptWorkBoundary[]? rewritten = null;
        for (var index = 0; index < boundaries.Count; index++)
        {
            var boundary = boundaries[index];
            var collapse = boundary.CompactionCollapse;
            if (collapse is null)
            {
                continue;
            }

            var summaryMessage = FindMessage(collapse.SummaryMessageId);
            if (summaryMessage is null || !summaryMessage.Metadata.IsSummaryMessage)
            {
                continue;
            }

            var liveSummary = GetMessageText(summaryMessage);
            if (string.IsNullOrWhiteSpace(liveSummary))
            {
                continue;
            }

            hasLiveSummary = true;
            var livePreview = CreateSummaryPreview(liveSummary);
            if (string.Equals(collapse.FullSummary, liveSummary, StringComparison.Ordinal)
                && string.Equals(collapse.SummaryPreview, livePreview, StringComparison.Ordinal))
            {
                continue;
            }

            rewritten ??= boundaries.ToArray();
            rewritten[index] = boundary with
            {
                CompactionCollapse = collapse with
                {
                    SummaryPreview = livePreview,
                    FullSummary = liveSummary,
                },
            };
        }

        if (rewritten is not null)
        {
            updatedBoundaries = rewritten;
        }

        return hasLiveSummary;
    }

    private void ClearWorkBoundaries()
    {
        WorkBoundaries = Array.Empty<OpenCodeTranscriptWorkBoundary>();
        _hasImportedWorkBoundaryFacts = false;
    }

    private static IReadOnlyList<OpenCodeTranscriptWorkBoundary> MergeImportedAndLoadedWorkBoundaries(
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> priorWorkBoundaries,
        IReadOnlyList<OpenCodeTranscriptWorkBoundary>? loadedWorkBoundaries)
    {
        if (loadedWorkBoundaries is null || loadedWorkBoundaries.Count == 0)
        {
            return priorWorkBoundaries;
        }

        var loadedIds = loadedWorkBoundaries
            .Select(boundary => boundary.WorkId)
            .ToHashSet(StringComparer.Ordinal);
        return loadedWorkBoundaries
            .Concat(priorWorkBoundaries.Where(boundary => !loadedIds.Contains(boundary.WorkId)))
            .ToReadOnly();
    }

    private static IReadOnlyList<OpenCodeTranscriptWorkBoundary> CreateProvisionalStreamingCompactionBoundaries(
        IReadOnlyList<OpenCodeMessage> messages,
        bool allowPendingSummary)
    {
        var boundaries = new List<OpenCodeTranscriptWorkBoundary>();
        for (var summaryIndex = messages.Count - 1; summaryIndex >= 0; summaryIndex--)
        {
            var summaryMessage = messages[summaryIndex];
            if (summaryMessage.Role != OpenCodeMessageRole.Assistant
                || !summaryMessage.Metadata.IsSummaryMessage
                || string.IsNullOrWhiteSpace(summaryMessage.Metadata.ParentMessageId))
            {
                continue;
            }

            var summaryText = GetMessageText(summaryMessage);
            if (string.IsNullOrWhiteSpace(summaryText))
            {
                if (!allowPendingSummary
                    || summaryIndex != messages.Count - 1
                    || !string.IsNullOrWhiteSpace(summaryMessage.Metadata.FinishReason))
                {
                    continue;
                }

                summaryText = PendingCompactionSummaryText;
            }

            var compactionIndex = FindMessageIndex(messages, summaryMessage.Metadata.ParentMessageId!);
            if (compactionIndex <= 0 || compactionIndex >= summaryIndex)
            {
                continue;
            }

            var compactionMessage = messages[compactionIndex];
            var compactionPart = compactionMessage.Parts.OfType<OpenCodeCompactionMessagePart>().SingleOrDefault();
            if (compactionPart is null)
            {
                continue;
            }

            var startIndex = FindStreamingCompactionStartIndex(messages, compactionIndex);
            if (startIndex < 0)
            {
                continue;
            }

            var preCompactionIds = messages
                .Skip(startIndex + 1)
                .Take(compactionIndex - startIndex - 1)
                .Where(static message => message.Role != OpenCodeMessageRole.User)
                .Select(static message => message.Id)
                .ToArray();
            boundaries.Add(new OpenCodeTranscriptWorkBoundary(
                $"provisional-compaction:{compactionMessage.Id}",
                messages[startIndex].Id,
                preCompactionIds,
                [compactionMessage.Id],
                null,
                OpenCodeTranscriptWorkBoundaryStatus.Incomplete)
            {
                CompactionCollapse = new OpenCodeTranscriptCompactionCollapse(
                    compactionMessage.Id,
                    summaryMessage.Id,
                    CreateSummaryPreview(summaryText),
                    summaryText,
                    preCompactionIds,
                    Array.Empty<string>(),
                    Array.Empty<string>(),
                    Array.Empty<string>(),
                    compactionPart.MarkerId,
                    compactionPart.TailStartMessageId),
            });
        }

        return boundaries
            .OrderBy(boundary => FindMessageIndex(messages, boundary.CompactionCollapse!.CompactionMessageId))
            .ToArray();
    }

    private static IReadOnlyList<OpenCodeTranscriptWorkBoundary> MergeStreamingCompactionBoundaries(
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> existingBoundaries,
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> provisionalBoundaries,
        IReadOnlyList<OpenCodeMessage> messages,
        bool preserveExistingCompactionOnly)
    {
        var existingKeys = existingBoundaries
            .Select(GetCompactionRepresentationKey)
            .Where(key => key is not null)
            .Select(key => key!)
            .ToHashSet(StringComparer.Ordinal);
        var candidates = provisionalBoundaries
            .Where(boundary => GetCompactionRepresentationKey(boundary) is { } key && !existingKeys.Contains(key))
            .ToArray();
        if (candidates.Length == 0)
        {
            return existingBoundaries;
        }

        var messagesById = messages.ToDictionary(message => message.Id, StringComparer.Ordinal);
        var merged = new List<OpenCodeTranscriptWorkBoundary>(existingBoundaries.Count + candidates.Length);
        foreach (var boundary in existingBoundaries)
        {
            if ((!preserveExistingCompactionOnly || boundary.CompactionCollapse is not null)
                && HasConsistentStreamingBoundaryMessages(boundary, messagesById))
            {
                merged.Add(boundary);
            }
        }

        merged.AddRange(candidates);

        var seen = new HashSet<string>(StringComparer.Ordinal);
        return merged
            .OrderBy(boundary => FindMessageIndex(messages, boundary.CompactionCollapse?.CompactionMessageId ?? boundary.StartMessageId))
            .Where(boundary =>
            {
                var key = GetCompactionRepresentationKey(boundary) ?? $"boundary:{boundary.WorkId}";
                return seen.Add(key);
            })
            .ToArray();
    }

    private static string? GetCompactionRepresentationKey(OpenCodeTranscriptWorkBoundary boundary)
    {
        return boundary.CompactionCollapse is { } compaction
            ? $"{compaction.CompactionMessageId}\u001f{compaction.SummaryMessageId}"
            : null;
    }

    private static bool HasConsistentStreamingBoundaryMessages(
        OpenCodeTranscriptWorkBoundary boundary,
        IReadOnlyDictionary<string, OpenCodeMessage> messagesById)
    {
        if (!messagesById.ContainsKey(boundary.StartMessageId)
            || boundary.IntermediateMessageIds.Any(id => !messagesById.ContainsKey(id))
            || boundary.CompactionBoundaryMessageIds.Any(id => !messagesById.ContainsKey(id))
            || (!string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId) && !messagesById.ContainsKey(boundary.FinalOutputMessageId!)))
        {
            return false;
        }

        if (boundary.CompactionCollapse is not { } compaction)
        {
            return true;
        }

        return messagesById.ContainsKey(compaction.CompactionMessageId)
               && messagesById.ContainsKey(compaction.SummaryMessageId)
               && compaction.PreCompactionMessageIds.All(messagesById.ContainsKey)
               && compaction.PostCompactionMessageIds.All(messagesById.ContainsKey)
               && compaction.SyntheticPromptMessageIds.All(messagesById.ContainsKey)
               && compaction.ReplayPromptMessageIds.All(messagesById.ContainsKey);
    }

    private static bool IsLiveTranscriptState(OpenCodeSessionState state)
    {
        return state is OpenCodeSessionState.Initializing
            or OpenCodeSessionState.Running
            or OpenCodeSessionState.WaitingForTool
            or OpenCodeSessionState.Cancelling;
    }

    private static int FindStreamingCompactionStartIndex(IReadOnlyList<OpenCodeMessage> messages, int compactionIndex)
    {
        for (var index = compactionIndex - 1; index >= 0; index--)
        {
            var message = messages[index];
            if (message.Role == OpenCodeMessageRole.User
                && !message.Parts.OfType<OpenCodeCompactionMessagePart>().Any())
            {
                return index;
            }
        }

        return -1;
    }

    private static string GetMessageText(OpenCodeMessage message)
    {
        return string.Join(
            Environment.NewLine,
            message.Parts.Select(part => part switch
                {
                    OpenCodeTextMessagePart text => text.Text,
                    OpenCodeReasoningMessagePart reasoning => reasoning.Text,
                    _ => null,
                })
                .Where(static text => !string.IsNullOrWhiteSpace(text)))
            .Trim();
    }

    private static string CreateSummaryPreview(string summary)
    {
        var compact = Regex.Replace(summary.Trim(), @"\s+", " ");
        return compact.Length <= 96
            ? compact
            : compact[..93] + "...";
    }

    private int FindLiveMessageIndex(string messageId)
    {
        for (var index = 0; index < _liveMessages.Count; index++)
        {
            if (string.Equals(_liveMessages[index].Id, messageId, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private List<string> GetLivePartIds(string messageId, int partCount)
    {
        if (_livePartIdsByMessageId.TryGetValue(messageId, out var partIds))
        {
            return partIds;
        }

        partIds = Enumerable.Range(0, partCount)
            .Select(index => index.ToString(CultureInfo.InvariantCulture))
            .ToList();
        _livePartIdsByMessageId[messageId] = partIds;
        return partIds;
    }

    private void ReplaceLiveMessagePartList(int messageIndex, OpenCodeMessage message, List<string> partIds)
    {
        var messages = _liveMessages.ToList();
        messages[messageIndex] = message;
        _liveMessages = messages.ToReadOnly();
        _livePartIdsByMessageId[message.Id] = partIds;
    }

    private static OpenCodeMessagePart MergeLivePartUpdate(OpenCodeMessagePart existing, OpenCodeMessagePart next)
    {
        return (existing, next) switch
        {
            (OpenCodeTextMessagePart current, OpenCodeTextMessagePart updated)
                when ShouldPreserveAccumulatedLiveText(current.Text, updated.Text) => updated with { Text = current.Text },
            (OpenCodeReasoningMessagePart current, OpenCodeReasoningMessagePart updated)
                when ShouldPreserveAccumulatedLiveText(current.Text, updated.Text) => updated with { Text = current.Text },
            _ => next,
        };
    }

    private static bool ShouldPreserveAccumulatedLiveText(string current, string updated)
    {
        return current.Length > 0 && updated.Length < current.Length;
    }

    private static IReadOnlyList<OpenCodeMessage> UpsertLiveMessage(IReadOnlyList<OpenCodeMessage> messages, OpenCodeMessage message)
    {
        var next = messages.ToList();
        var existingIndex = next.FindIndex(item => string.Equals(item.Id, message.Id, StringComparison.Ordinal));
        if (existingIndex >= 0)
        {
            next[existingIndex] = message;
            return next.ToReadOnly();
        }

        var insertIndex = next.FindIndex(item => item.CreatedAt > message.CreatedAt
            || (item.CreatedAt == message.CreatedAt && string.CompareOrdinal(item.Id, message.Id) > 0));
        if (insertIndex < 0)
        {
            next.Add(message);
        }
        else
        {
            next.Insert(insertIndex, message);
        }

        return next.ToReadOnly();
    }

    private static int GetPartInsertIndex(IReadOnlyList<string> partIds, string partId)
    {
        for (var index = 0; index < partIds.Count; index++)
        {
            if (string.CompareOrdinal(partIds[index], partId) > 0)
            {
                return index;
            }
        }

        return partIds.Count;
    }

    private void QueueRefresh(OpenCodeSessionChangeKind kind)
    {
        if (_disposed)
        {
            return;
        }

        RecordDiagnosticEvent("refresh", null, null, "queued", null, null, kind.ToString(), null);

        lock (_refreshSync)
        {
            _queuedRefreshKind |= kind;
            _refreshQueued = 1;
            if (_refreshTask is { IsCompleted: false })
            {
                return;
            }

            _refreshTask = Task.Run(() => RefreshLoopAsync(_disposeCts.Token), _disposeCts.Token);
        }
    }

    private async Task RefreshLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            OpenCodeSessionChangeKind refreshKind;
            lock (_refreshSync)
            {
                if (_refreshQueued == 0)
                {
                    return;
                }

                refreshKind = _queuedRefreshKind;
                _queuedRefreshKind = OpenCodeSessionChangeKind.None;
                _refreshQueued = 0;
            }

            if (refreshKind == OpenCodeSessionChangeKind.None)
            {
                continue;
            }

            await RefreshAllAsync(refreshKind, cancellationToken).ConfigureAwait(false);

            try
            {
                await Task.Delay(RefreshDebounceDelay, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    private void EnsurePollingLoop()
    {
        if (_disposed)
        {
            return;
        }

        lock (_pollingSync)
        {
            if (_pollingTask is { IsCompleted: false })
            {
                return;
            }

            _pollingTask = Task.Run(() => PollLoopAsync(_disposeCts.Token), _disposeCts.Token);
        }
    }

    private async Task PollLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            await RefreshAllAsync(OpenCodeSessionChangeKind.Transcript, cancellationToken).ConfigureAwait(false);

            if (!ShouldContinuePolling())
            {
                return;
            }

            try
            {
                await Task.Delay(PollDelay, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    private bool ShouldContinuePolling()
    {
        return State is OpenCodeSessionState.Running or OpenCodeSessionState.Cancelling or OpenCodeSessionState.WaitingForTool;
    }

    private void ClearQueuedRefresh()
    {
        lock (_refreshSync)
        {
            _queuedRefreshKind = OpenCodeSessionChangeKind.None;
            _refreshQueued = 0;
        }
    }

    private async Task RefreshAllAsync(OpenCodeSessionChangeKind kind, CancellationToken cancellationToken)
    {
        await _refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        var messagesBefore = Messages.Count;
        var workBoundariesBefore = WorkBoundaries.Count;
        RecordDiagnosticRefresh("start", kind, messagesBefore, messagesBefore, workBoundariesBefore, workBoundariesBefore, GetAuthoritativeWorkBoundaryRouteState(), null);
        try
        {
            EnsureRuntimeInitialized();
            if (!HasActiveSession)
            {
                SetState(OpenCodeSessionState.Ready, "Runtime ready");
                NotifyChanged(kind | OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.Capabilities);
                RecordDiagnosticRefresh("complete", kind, messagesBefore, Messages.Count, workBoundariesBefore, WorkBoundaries.Count, GetAuthoritativeWorkBoundaryRouteState(), null);
                return;
            }

            var sessionInfoTask = LoadSessionInfoAsync(cancellationToken);
            var messagesTask = LoadMessagesAsync(cancellationToken);
            var statusTask = LoadSessionStatusAsync(cancellationToken);
            var approvalTask = LoadPendingApprovalAsync(cancellationToken);
            var questionTask = LoadPendingQuestionAsync(cancellationToken);
            var todoTask = LoadTodoItemsAsync(cancellationToken);

            await Task.WhenAll(sessionInfoTask, messagesTask, statusTask, approvalTask, questionTask, todoTask).ConfigureAwait(false);

            var changedKind = kind
                | OpenCodeSessionChangeKind.State
                | OpenCodeSessionChangeKind.ToolActivity
                | OpenCodeSessionChangeKind.TaskProgress
                | OpenCodeSessionChangeKind.Capabilities;
            var sessionInfo = sessionInfoTask.Result;
            _shareUri = sessionInfo.ShareUri;
            _revertMessageId = sessionInfo.RevertMessageId;
            if (UpdateTitle(sessionInfo.Title))
            {
                changedKind |= OpenCodeSessionChangeKind.Title;
            }

            var messageSnapshot = MergeRefreshedSnapshotWithLiveState(messagesTask.Result);
            _liveMessages = messageSnapshot.Messages;
            _livePartIdsByMessageId = messageSnapshot.PartIdsByMessageId;
            _livePendingApproval = approvalTask.Result;
            _livePendingQuestion = questionTask.Result;
            TodoItems = todoTask.Result;
            RebuildCombinedState();
            ApplyStatus(statusTask.Result);
            var priorWorkBoundaries = WorkBoundaries;
            var loadedWorkBoundaries = await LoadAuthoritativeWorkBoundariesAsync(cancellationToken).ConfigureAwait(false);
            WorkBoundaries = _hasImportedWorkBoundaryFacts
                ? MergeImportedAndLoadedWorkBoundaries(priorWorkBoundaries, loadedWorkBoundaries)
                : loadedWorkBoundaries ?? priorWorkBoundaries;
            RefreshStreamingCompactionBoundaries(
                clearWhenNoLiveCompactionCandidate: !_hasImportedWorkBoundaryFacts && (loadedWorkBoundaries is null || loadedWorkBoundaries.Count == 0),
                preserveExistingCompactionOnly: loadedWorkBoundaries is null);

            UpdateCapabilitiesFromMessages(Messages);
            if (WorkBoundaries.Any(boundary => boundary.CompactionCollapse is not null)
                && !Capabilities.SupportsAuthoritativeWorkBoundaries)
            {
                Capabilities = Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            }

            await CaptureRecoverableBoundaryAsync(cancellationToken).ConfigureAwait(false);

            NotifyChanged(changedKind);
            RecordDiagnosticRefresh("complete", kind, messagesBefore, Messages.Count, workBoundariesBefore, WorkBoundaries.Count, GetAuthoritativeWorkBoundaryRouteState(), null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            RecordDiagnosticRefresh("cancelled", kind, messagesBefore, Messages.Count, workBoundariesBefore, WorkBoundaries.Count, GetAuthoritativeWorkBoundaryRouteState(), null);
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            SetState(OpenCodeSessionState.Faulted, ex.Message);
            NotifyChanged(OpenCodeSessionChangeKind.Error);
            RecordDiagnosticRefresh("failed", kind, messagesBefore, Messages.Count, workBoundariesBefore, WorkBoundaries.Count, GetAuthoritativeWorkBoundaryRouteState(), ex.Message);
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private void ApplyStatus(UpstreamSessionStatus status)
    {
        UpdateUpstreamStatus(status);

        if (State == OpenCodeSessionState.Cancelling && !_upstreamBusy)
        {
            _retryAttempt = null;
            _retryMessage = null;
        }

        var nextState = OpenCodeSessionState.Ready;
        var statusText = "Ready";

        if (PendingApproval is not null || PendingQuestion is not null)
        {
            nextState = OpenCodeSessionState.WaitingForApproval;
            statusText = PendingApproval is not null ? "Waiting for approval" : "Waiting for input";
        }
        else if (ToolActivities.Any(activity => activity.Status is OpenCodeToolStatus.Pending or OpenCodeToolStatus.Running))
        {
            nextState = OpenCodeSessionState.WaitingForTool;
            statusText = "Using tools";
        }
        else if (HasUnfinishedLatestUserTurn())
        {
            nextState = OpenCodeSessionState.Running;
            statusText = ResolveLatestTurnActivityStatusText() ?? "Working";
        }
        else if (State == OpenCodeSessionState.Cancelling && _upstreamBusy)
        {
            nextState = OpenCodeSessionState.Cancelling;
            statusText = "Cancelling...";
        }
        else if (_retryAttempt.HasValue)
        {
            nextState = OpenCodeSessionState.Running;
            statusText = string.IsNullOrWhiteSpace(_retryMessage)
                ? $"Retrying (attempt {_retryAttempt.Value})"
                : $"Retrying (attempt {_retryAttempt.Value}): {_retryMessage}";
        }
        else if (_upstreamBusy)
        {
            nextState = OpenCodeSessionState.Running;
            statusText = ResolveLatestTurnActivityStatusText() ?? "Working";
        }

        SetState(nextState, statusText);
    }

    private bool IsPromptSubmissionBlocked()
    {
        return _upstreamBusy
               || State != OpenCodeSessionState.Ready
               || HasUnfinishedLatestUserTurn();
    }

    private bool HasUnfinishedLatestUserTurn()
    {
        if (!TryGetLatestTurnMessages(out var turnMessages))
        {
            return false;
        }

        var assistantMessages = turnMessages
            .Where(message => message.Role == OpenCodeMessageRole.Assistant)
            .ToArray();
        return assistantMessages.Length == 0 || !HasTerminalAssistantTurnMessage(assistantMessages);
    }

    private string? ResolveLatestTurnActivityStatusText()
    {
        if (!TryGetLatestTurnMessages(out var turnMessages))
        {
            return null;
        }

        for (var index = turnMessages.Count - 1; index >= 0; index--)
        {
            var message = turnMessages[index];

            if (message.Role == OpenCodeMessageRole.Assistant)
            {
                return ResolveAssistantActivityStatusText(message);
            }

            if (IsCompactionActivityMessage(message))
            {
                return "Compacting context";
            }

            if (IsCompactionContinuationMessage(message))
            {
                return "Working";
            }
        }

        return "Starting response";
    }

    private static string ResolveAssistantActivityStatusText(OpenCodeMessage message)
    {
        if (IsCompactionActivityMessage(message))
        {
            return "Compacting context";
        }

        if (HasActiveToolPart(message))
        {
            return "Using tools";
        }

        if (HasToolContinuationEvidence(message))
        {
            return "Working";
        }

        if (HasVisibleAssistantText(message))
        {
            return "Responding";
        }

        if (HasReasoningOnlyActivity(message) || HasReasoningActivity(message))
        {
            return "Thinking";
        }

        return "Working";
    }

    private bool TryGetLatestTurnMessages(out IReadOnlyList<OpenCodeMessage> turnMessages)
    {
        var latestUserIndex = -1;
        for (var index = 0; index < Messages.Count; index++)
        {
            if (IsAssistantReplyExpectedUserMessage(Messages[index]))
            {
                latestUserIndex = index;
            }
        }

        if (latestUserIndex < 0)
        {
            turnMessages = Array.Empty<OpenCodeMessage>();
            return false;
        }

        turnMessages = Messages.Skip(latestUserIndex + 1).ToArray();
        return true;
    }

    private static bool IsCompactionActivityMessage(OpenCodeMessage message)
    {
        return message.Metadata.IsSummaryMessage
               || message.Parts.OfType<OpenCodeCompactionMessagePart>().Any();
    }

    private static bool IsCompactionContinuationMessage(OpenCodeMessage message)
    {
        return message.Parts
            .OfType<OpenCodeTextMessagePart>()
            .Any(part => part.IsCompactionContinue || part.IsCompactionReplay);
    }

    private static bool HasActiveToolPart(OpenCodeMessage message)
    {
        return message.Parts
            .OfType<OpenCodeToolMessagePart>()
            .Any(part => part.Status is OpenCodeToolStatus.Pending or OpenCodeToolStatus.Running);
    }

    private static bool HasToolContinuationEvidence(OpenCodeMessage message)
    {
        var finishReason = NormalizeToken(message.Metadata.FinishReason);
        return finishReason is "toolcalls" or "toolcall"
               || message.Parts.OfType<OpenCodeToolMessagePart>().Any(part => part.Status is OpenCodeToolStatus.Completed or OpenCodeToolStatus.Error);
    }

    private static bool HasVisibleAssistantText(OpenCodeMessage message)
    {
        return message.Parts
            .OfType<OpenCodeTextMessagePart>()
            .Any(part => !string.IsNullOrWhiteSpace(part.Text)
                         && !part.IsSynthetic
                         && !part.IsCompactionContinue
                         && !part.IsCompactionReplay);
    }

    private static bool HasReasoningOnlyActivity(OpenCodeMessage message)
    {
        return HasReasoningActivity(message)
               && !HasVisibleAssistantText(message)
               && !message.Parts.OfType<OpenCodeToolMessagePart>().Any();
    }

    private static bool HasReasoningActivity(OpenCodeMessage message)
    {
        return message.Parts
            .OfType<OpenCodeReasoningMessagePart>()
            .Any(part => !string.IsNullOrWhiteSpace(part.Text));
    }

    private static bool HasTerminalAssistantTurnMessage(IReadOnlyList<OpenCodeMessage> assistantMessages)
    {
        for (var index = 0; index < assistantMessages.Count; index++)
        {
            var message = assistantMessages[index];
            if (!IsTerminalAssistantTurnMessage(message)
                || IsDuplicateImplicitTerminalAssistantReply(message, assistantMessages.Take(index)))
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private static bool IsAssistantReplyExpectedUserMessage(OpenCodeMessage message)
    {
        if (message.Role != OpenCodeMessageRole.User
            || message.Parts.OfType<OpenCodeCompactionMessagePart>().Any())
        {
            return false;
        }

        var textParts = message.Parts.OfType<OpenCodeTextMessagePart>().ToArray();
        return textParts.Any(part => !string.IsNullOrWhiteSpace(part.Text))
               && textParts.All(part =>
                   !part.IsSynthetic
                   && !part.IsCompactionContinue
                   && !part.IsCompactionReplay
                   && (!part.Metadata.TryGetValue("source", out var source)
                       || !string.Equals(source, "host_visible_context", StringComparison.Ordinal)));
    }

    private static bool IsTerminalAssistantTurnMessage(OpenCodeMessage message)
    {
        var finishReason = NormalizeToken(message.Metadata.FinishReason);
        if (finishReason is "stop" or "endturn" or "end_turn" or "complete" or "completed" or "done")
        {
            return true;
        }

        return string.IsNullOrWhiteSpace(finishReason)
               && message.Parts.Any(part => part is OpenCodeTextMessagePart or OpenCodeReasoningMessagePart)
               && !message.Parts.OfType<OpenCodeToolMessagePart>().Any();
    }

    private static bool IsImplicitTerminalAssistantTurnMessage(OpenCodeMessage message)
    {
        return message.Role == OpenCodeMessageRole.Assistant
               && string.IsNullOrWhiteSpace(NormalizeToken(message.Metadata.FinishReason))
               && message.Parts.Any(part => part is OpenCodeTextMessagePart or OpenCodeReasoningMessagePart)
               && !message.Parts.OfType<OpenCodeToolMessagePart>().Any();
    }

    private static bool DuplicatesIntermediateAssistantText(
        string finalOutputMessageId,
        IReadOnlyList<string> intermediateIds,
        IReadOnlyDictionary<string, OpenCodeMessage> messagesById)
    {
        if (!messagesById.TryGetValue(finalOutputMessageId, out var finalMessage))
        {
            return false;
        }

        var finalText = GetTextBearingContent(finalMessage);
        if (string.IsNullOrWhiteSpace(finalText))
        {
            return false;
        }

        foreach (var intermediateId in intermediateIds)
        {
            if (!messagesById.TryGetValue(intermediateId, out var intermediate)
                || intermediate.Role != OpenCodeMessageRole.Assistant)
            {
                continue;
            }

            if (string.Equals(finalText, GetTextBearingContent(intermediate), StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsDuplicateImplicitTerminalAssistantReply(
        OpenCodeMessage candidate,
        IEnumerable<OpenCodeMessage> previousAssistantMessages)
    {
        if (!IsImplicitTerminalAssistantTurnMessage(candidate))
        {
            return false;
        }

        var candidateText = GetTextBearingContent(candidate);
        return !string.IsNullOrWhiteSpace(candidateText)
               && previousAssistantMessages.Any(previous =>
                   string.Equals(candidateText, GetTextBearingContent(previous), StringComparison.Ordinal));
    }

    private static string GetTextBearingContent(OpenCodeMessage message)
    {
        return string.Join(
            "\n",
            message.Parts.Select(part => part switch
                {
                    OpenCodeTextMessagePart text => text.Text,
                    OpenCodeReasoningMessagePart reasoning => reasoning.Text,
                    _ => null,
                })
                .Where(static text => !string.IsNullOrWhiteSpace(text)))
            .Trim();
    }

    private LiveMessageSnapshot MergeRefreshedSnapshotWithLiveState(LiveMessageSnapshot refreshed)
    {
        if (_liveMessages.Count == 0 || !ShouldPreserveLiveStateOnRefresh(refreshed.Messages))
        {
            return refreshed;
        }

        var messages = refreshed.Messages.ToList();
        var partIdsByMessageId = refreshed.PartIdsByMessageId.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.ToList(),
            StringComparer.Ordinal);

        foreach (var liveMessage in _liveMessages)
        {
            var refreshedIndex = messages.FindIndex(message => string.Equals(message.Id, liveMessage.Id, StringComparison.Ordinal));
            var livePartIds = GetLivePartIdsSnapshot(liveMessage, _livePartIdsByMessageId);
            if (refreshedIndex < 0)
            {
                messages = UpsertLiveMessage(messages, liveMessage).ToList();
                partIdsByMessageId[liveMessage.Id] = livePartIds;
                continue;
            }

            var refreshedMessage = messages[refreshedIndex];
            var refreshedPartIds = GetLivePartIdsSnapshot(refreshedMessage, partIdsByMessageId);
            var merged = PreserveLongerLiveTextParts(refreshedMessage, refreshedPartIds, liveMessage, livePartIds);
            messages[refreshedIndex] = merged.Message;
            partIdsByMessageId[merged.Message.Id] = merged.PartIds;
        }

        return new LiveMessageSnapshot(messages.ToReadOnly(), partIdsByMessageId);
    }

    private bool ShouldPreserveLiveStateOnRefresh(IReadOnlyList<OpenCodeMessage> refreshedMessages)
    {
        return ShouldPreserveLiveStreamingTextOnRefresh()
            || HasLiveTerminalAssistantReplyNotCaughtUpByRefresh(refreshedMessages);
    }

    private bool ShouldPreserveLiveStreamingTextOnRefresh()
    {
        return _upstreamBusy
            || State is OpenCodeSessionState.Running
                or OpenCodeSessionState.WaitingForTool
                or OpenCodeSessionState.Cancelling;
    }

    private bool HasLiveTerminalAssistantReplyNotCaughtUpByRefresh(IReadOnlyList<OpenCodeMessage> refreshedMessages)
    {
        var latestLiveUserIndex = FindLatestAssistantReplyExpectedUserIndex(_liveMessages);
        if (latestLiveUserIndex < 0)
        {
            return false;
        }

        var latestLiveUserId = _liveMessages[latestLiveUserIndex].Id;
        var refreshedUserIndex = FindMessageIndex(refreshedMessages, latestLiveUserId);
        if (refreshedUserIndex < 0)
        {
            return false;
        }

        foreach (var liveMessage in _liveMessages.Skip(latestLiveUserIndex + 1))
        {
            if (liveMessage.Role != OpenCodeMessageRole.Assistant || !IsTerminalAssistantTurnMessage(liveMessage))
            {
                continue;
            }

            var refreshedMessage = refreshedMessages
                .Skip(refreshedUserIndex + 1)
                .FirstOrDefault(message => string.Equals(message.Id, liveMessage.Id, StringComparison.Ordinal));
            if (refreshedMessage is null
                || GetTextBearingContentLength(liveMessage) > GetTextBearingContentLength(refreshedMessage))
            {
                return true;
            }
        }

        return false;
    }

    private static int FindLatestAssistantReplyExpectedUserIndex(IReadOnlyList<OpenCodeMessage> messages)
    {
        for (var index = messages.Count - 1; index >= 0; index--)
        {
            if (IsAssistantReplyExpectedUserMessage(messages[index]))
            {
                return index;
            }
        }

        return -1;
    }

    private static int FindMessageIndex(IReadOnlyList<OpenCodeMessage> messages, string messageId)
    {
        for (var index = 0; index < messages.Count; index++)
        {
            if (string.Equals(messages[index].Id, messageId, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private static int GetTextBearingContentLength(OpenCodeMessage message)
    {
        var length = 0;
        foreach (var part in message.Parts)
        {
            length += part switch
            {
                OpenCodeTextMessagePart text => text.Text.Length,
                OpenCodeReasoningMessagePart reasoning => reasoning.Text.Length,
                _ => 0,
            };
        }

        return length;
    }

    private static (OpenCodeMessage Message, List<string> PartIds) PreserveLongerLiveTextParts(
        OpenCodeMessage refreshedMessage,
        IReadOnlyList<string> refreshedPartIds,
        OpenCodeMessage liveMessage,
        IReadOnlyList<string> livePartIds)
    {
        var parts = refreshedMessage.Parts.ToList();
        var partIds = refreshedPartIds.ToList();
        for (var liveIndex = 0; liveIndex < liveMessage.Parts.Count; liveIndex++)
        {
            var livePartId = liveIndex < livePartIds.Count
                ? livePartIds[liveIndex]
                : liveIndex.ToString(CultureInfo.InvariantCulture);
            var refreshedIndex = partIds.FindIndex(id => string.Equals(id, livePartId, StringComparison.Ordinal));
            if (refreshedIndex < 0 && liveIndex < parts.Count && HasSameTextPartKind(parts[liveIndex], liveMessage.Parts[liveIndex]))
            {
                refreshedIndex = liveIndex;
            }

            if (refreshedIndex < 0 || refreshedIndex >= parts.Count)
            {
                continue;
            }

            if (!TryPreserveLongerLiveTextPart(parts[refreshedIndex], liveMessage.Parts[liveIndex], out var mergedPart))
            {
                continue;
            }

            parts[refreshedIndex] = mergedPart;
            partIds[refreshedIndex] = livePartId;
        }

        return (refreshedMessage with { Parts = new ReadOnlyCollection<OpenCodeMessagePart>(parts) }, partIds);
    }

    private static bool HasSameTextPartKind(OpenCodeMessagePart refreshedPart, OpenCodeMessagePart livePart)
    {
        return refreshedPart is OpenCodeTextMessagePart && livePart is OpenCodeTextMessagePart
            || refreshedPart is OpenCodeReasoningMessagePart && livePart is OpenCodeReasoningMessagePart;
    }

    private static bool TryPreserveLongerLiveTextPart(
        OpenCodeMessagePart refreshedPart,
        OpenCodeMessagePart livePart,
        out OpenCodeMessagePart mergedPart)
    {
        switch (refreshedPart, livePart)
        {
            case (OpenCodeTextMessagePart refreshedText, OpenCodeTextMessagePart liveText)
                when liveText.Text.Length > refreshedText.Text.Length:
                mergedPart = refreshedText with { Text = liveText.Text };
                return true;
            case (OpenCodeReasoningMessagePart refreshedReasoning, OpenCodeReasoningMessagePart liveReasoning)
                when liveReasoning.Text.Length > refreshedReasoning.Text.Length:
                mergedPart = refreshedReasoning with { Text = liveReasoning.Text };
                return true;
            default:
                mergedPart = refreshedPart;
                return false;
        }
    }

    private static List<string> GetLivePartIdsSnapshot(
        OpenCodeMessage message,
        IReadOnlyDictionary<string, List<string>> partIdsByMessageId)
    {
        return partIdsByMessageId.TryGetValue(message.Id, out var partIds)
            ? partIds.ToList()
            : Enumerable.Range(0, message.Parts.Count).Select(index => index.ToString(CultureInfo.InvariantCulture)).ToList();
    }

    private async Task<LiveMessageSnapshot> LoadMessagesAsync(CancellationToken cancellationToken)
    {
        using var document = await SendAndReadDocumentAsync(HttpMethod.Get, $"/session/{SessionId}/message", null, cancellationToken).ConfigureAwait(false);
        var messages = new List<OpenCodeMessage>();
        var partIdsByMessageId = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var item in document.RootElement.EnumerateArray())
        {
            var parsed = ParseMessageWithPartIds(item);
            messages.Add(parsed.Message);
            partIdsByMessageId[parsed.Message.Id] = parsed.PartIds.ToList();
        }

        return new LiveMessageSnapshot(messages.ToReadOnly(), partIdsByMessageId);
    }

    private async Task<UpstreamSessionStatus> LoadSessionStatusAsync(CancellationToken cancellationToken)
    {
        using var document = await SendAndReadDocumentAsync(HttpMethod.Get, "/session/status", null, cancellationToken).ConfigureAwait(false);
        if (!document.RootElement.TryGetProperty(SessionId, out var value)
            || !TryParseUpstreamStatus(value, out var status))
        {
            return IdleStatus;
        }

        return status;
    }

    private async Task<IReadOnlyList<OpenCodeTodoItem>> LoadTodoItemsAsync(CancellationToken cancellationToken)
    {
        if (IsRouteUnsupported(_routeSupport.TaskProgress))
        {
            return Array.Empty<OpenCodeTodoItem>();
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, $"/session/{SessionId}/todo");
        using var response = await _httpClient!.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            MarkTaskProgressRouteUnsupported();
            return Array.Empty<OpenCodeTodoItem>();
        }

        await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
        var items = ParseTodoItems(document.RootElement);
        MarkTaskProgressRouteSupported();
        return items;
    }

    private async Task<IReadOnlyList<OpenCodeTranscriptWorkBoundary>?> LoadAuthoritativeWorkBoundariesAsync(CancellationToken cancellationToken)
    {
        if (IsRouteUnsupported(_routeSupport.AuthoritativeWorkBoundary))
        {
            RecordDiagnosticEvent("turns", null, true, "skipped-unsupported", null, null, null, null);
            return null;
        }

        JsonDocument? document;
        try
        {
            document = await SendAndReadOptionalDocumentAsync(
                HttpMethod.Get,
                $"/session/{SessionId}/turns",
                null,
                cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException)
        {
            MarkAuthoritativeWorkBoundaryFactsInvalid();
            RecordDiagnosticEvent("turns", null, true, "invalid-json", null, null, null, null);
            return null;
        }

        using (document)
        {
            if (document is null)
            {
                MarkAuthoritativeWorkBoundaryRouteUnsupported();
                RecordDiagnosticEvent("turns", null, true, "route-unsupported", null, null, null, null);
                return null;
            }

            if (!TryParseAuthoritativeWorkBoundaries(document.RootElement, Messages, out var boundaries))
            {
                MarkAuthoritativeWorkBoundaryFactsInvalid();
                RecordDiagnosticEvent("turns", null, true, "facts-invalid", null, null, null, null);
                return null;
            }

            MarkAuthoritativeWorkBoundaryRouteSupported();
            RecordDiagnosticEvent("turns", null, true, $"loaded:{boundaries.Count.ToString(CultureInfo.InvariantCulture)}", null, null, null, null);
            return boundaries;
        }
    }

    private static bool TryParseAuthoritativeWorkBoundaries(
        JsonElement root,
        IReadOnlyList<OpenCodeMessage> messages,
        out IReadOnlyList<OpenCodeTranscriptWorkBoundary> boundaries)
    {
        boundaries = Array.Empty<OpenCodeTranscriptWorkBoundary>();
        var turns = root.ValueKind == JsonValueKind.Array
            ? root
            : root.ValueKind == JsonValueKind.Object && root.TryGetProperty("turns", out var nested)
                ? nested
                : default;
        if (turns.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        var messagesById = messages.ToDictionary(message => message.Id, StringComparer.Ordinal);
        var indexById = messages
            .Select((message, index) => new { message.Id, Index = index })
            .ToDictionary(item => item.Id, item => item.Index, StringComparer.Ordinal);
        var parsed = new List<OpenCodeTranscriptWorkBoundary>();
        foreach (var turn in turns.EnumerateArray())
        {
            if (turn.ValueKind != JsonValueKind.Object
                || !TryParseAuthoritativeWorkBoundary(turn, messagesById, indexById, out var boundary))
            {
                return false;
            }

            parsed.Add(boundary);
        }

        boundaries = parsed.ToReadOnly();
        return true;
    }

    private static bool TryParseAuthoritativeWorkBoundary(
        JsonElement turn,
        IReadOnlyDictionary<string, OpenCodeMessage> messagesById,
        IReadOnlyDictionary<string, int> indexById,
        out OpenCodeTranscriptWorkBoundary boundary)
    {
        boundary = default!;
        var startMessageId = GetOptionalString(turn, "startMessageID") ?? GetOptionalString(turn, "startMessageId");
        if (string.IsNullOrWhiteSpace(startMessageId)
            || !messagesById.TryGetValue(startMessageId, out var startMessage)
            || startMessage.Role != OpenCodeMessageRole.User)
        {
            return false;
        }

        var startIndex = indexById[startMessageId];

        var finalOutputMessageId = GetOptionalString(turn, "finalOutputMessageID") ?? GetOptionalString(turn, "finalOutputMessageId");
        var status = ParseWorkBoundaryStatus(GetOptionalString(turn, "status"), finalOutputMessageId);
        if (status == OpenCodeTranscriptWorkBoundaryStatus.Complete
            && (string.IsNullOrWhiteSpace(finalOutputMessageId)
                || !messagesById.TryGetValue(finalOutputMessageId, out var finalMessage)
                || finalMessage.Role == OpenCodeMessageRole.User
                || !IsTerminalAssistantTurnMessage(finalMessage)
                || indexById[finalOutputMessageId] <= startIndex))
        {
            return false;
        }

        var finalIndex = string.IsNullOrWhiteSpace(finalOutputMessageId) || !indexById.TryGetValue(finalOutputMessageId, out var parsedFinalIndex)
            ? -1
            : parsedFinalIndex;
        if (!TryReadStringArray(turn, out var intermediateIds, "intermediateMessageIDs", "intermediateMessageIds")
            || !TryReadStringArray(turn, out var compactionBoundaryIds, "compactionBoundaryMessageIDs", "compactionBoundaryMessageIds")
            || !ValidateOperationalMessageIds(intermediateIds, messagesById, indexById, startIndex, finalIndex)
            || !ValidateCompactionBoundaryMessageIds(compactionBoundaryIds, messagesById, indexById, startIndex, finalIndex))
        {
            return false;
        }

        if (status == OpenCodeTranscriptWorkBoundaryStatus.Complete
            && IsImplicitTerminalAssistantTurnMessage(messagesById[finalOutputMessageId!])
            && DuplicatesIntermediateAssistantText(finalOutputMessageId!, intermediateIds, messagesById))
        {
            return false;
        }

        OpenCodeTranscriptCompactionCollapse? compactionCollapse = null;
        if (turn.TryGetProperty("compaction", out var compaction)
            && compaction.ValueKind == JsonValueKind.Object)
        {
            if (!TryParseCompactionCollapse(compaction, messagesById, indexById, startIndex, finalIndex, out var parsedCollapse))
            {
                return false;
            }

            compactionCollapse = parsedCollapse;
        }

        if (status == OpenCodeTranscriptWorkBoundaryStatus.Complete
            && !HasValidFinalOutputParent(startMessageId, finalOutputMessageId!, compactionCollapse, messagesById, indexById, startIndex, finalIndex))
        {
            return false;
        }

        boundary = new OpenCodeTranscriptWorkBoundary(
            GetOptionalString(turn, "id") ?? $"turn:{startMessageId}",
            startMessageId,
            intermediateIds,
            compactionBoundaryIds,
            status == OpenCodeTranscriptWorkBoundaryStatus.Complete ? finalOutputMessageId : null,
            status)
        {
            CompactionCollapse = compactionCollapse,
        };
        return true;
    }

    private static bool HasValidFinalOutputParent(
        string startMessageId,
        string finalOutputMessageId,
        OpenCodeTranscriptCompactionCollapse? compactionCollapse,
        IReadOnlyDictionary<string, OpenCodeMessage> messagesById,
        IReadOnlyDictionary<string, int> indexById,
        int startIndex,
        int finalIndex)
    {
        if (!messagesById.TryGetValue(finalOutputMessageId, out var finalMessage))
        {
            return false;
        }

        var allowedPromptIds = new[] { startMessageId }
            .Concat(compactionCollapse?.SyntheticPromptMessageIds ?? Array.Empty<string>())
            .Concat(compactionCollapse?.ReplayPromptMessageIds ?? Array.Empty<string>())
            .ToHashSet(StringComparer.Ordinal);
        if (IsDescendantOfAnyPrompt(finalMessage, allowedPromptIds, messagesById))
        {
            return true;
        }

        return string.IsNullOrWhiteSpace(finalMessage.Metadata.ParentMessageId)
               && !HasInterveningUserMessage(messagesById, indexById, startIndex, finalIndex);
    }

    private static bool IsDescendantOfAnyPrompt(
        OpenCodeMessage message,
        IReadOnlySet<string> allowedPromptIds,
        IReadOnlyDictionary<string, OpenCodeMessage> messagesById)
    {
        var parentId = message.Metadata.ParentMessageId;
        var visited = new HashSet<string>(StringComparer.Ordinal);
        while (!string.IsNullOrWhiteSpace(parentId) && visited.Add(parentId))
        {
            if (allowedPromptIds.Contains(parentId))
            {
                return true;
            }

            if (!messagesById.TryGetValue(parentId, out var parentMessage))
            {
                return false;
            }

            parentId = parentMessage.Metadata.ParentMessageId;
        }

        return false;
    }

    private static bool HasInterveningUserMessage(
        IReadOnlyDictionary<string, OpenCodeMessage> messagesById,
        IReadOnlyDictionary<string, int> indexById,
        int startIndex,
        int finalIndex)
    {
        return messagesById.Values.Any(message =>
            message.Role == OpenCodeMessageRole.User
            && indexById.TryGetValue(message.Id, out var index)
            && index > startIndex
            && index < finalIndex);
    }

    private static bool TryParseCompactionCollapse(
        JsonElement compaction,
        IReadOnlyDictionary<string, OpenCodeMessage> messagesById,
        IReadOnlyDictionary<string, int> indexById,
        int startIndex,
        int finalIndex,
        out OpenCodeTranscriptCompactionCollapse collapse)
    {
        collapse = default!;
        var compactionMessageId = GetOptionalString(compaction, "compactionMessageID") ?? GetOptionalString(compaction, "compactionMessageId");
        var summaryMessageId = GetOptionalString(compaction, "summaryMessageID") ?? GetOptionalString(compaction, "summaryMessageId");
        var summaryPreview = GetOptionalString(compaction, "summaryPreview");
        var fullSummary = GetOptionalString(compaction, "fullSummary");
        if (string.IsNullOrWhiteSpace(compactionMessageId)
            || string.IsNullOrWhiteSpace(summaryMessageId)
            || string.IsNullOrWhiteSpace(summaryPreview)
            || string.IsNullOrWhiteSpace(fullSummary)
            || !messagesById.TryGetValue(compactionMessageId, out var compactionMessage)
            || !compactionMessage.Parts.OfType<OpenCodeCompactionMessagePart>().Any()
            || !messagesById.TryGetValue(summaryMessageId, out var summaryMessage)
            || summaryMessage.Role != OpenCodeMessageRole.Assistant
            || !summaryMessage.Metadata.IsSummaryMessage)
        {
            return false;
        }

        if (!TryReadStringArray(compaction, out var preCompactionIds, "preCompactionMessageIDs", "preCompactionMessageIds")
            || !TryReadStringArray(compaction, out var postCompactionIds, "postCompactionMessageIDs", "postCompactionMessageIds")
            || !TryReadStringArray(compaction, out var syntheticPromptIds, "syntheticPromptMessageIDs", "syntheticPromptMessageIds")
            || !TryReadStringArray(compaction, out var replayPromptIds, "replayPromptMessageIDs", "replayPromptMessageIds")
            || !ValidateOperationalMessageIds(preCompactionIds, messagesById, indexById, startIndex, finalIndex)
            || !ValidateOperationalMessageIds(postCompactionIds, messagesById, indexById, startIndex, finalIndex)
            || !ValidatePromptMessageIds(syntheticPromptIds, messagesById, indexById, startIndex, finalIndex)
            || !ValidatePromptMessageIds(replayPromptIds, messagesById, indexById, startIndex, finalIndex))
        {
            return false;
        }

        collapse = new OpenCodeTranscriptCompactionCollapse(
            compactionMessageId,
            summaryMessageId,
            summaryPreview,
            fullSummary,
            preCompactionIds,
            postCompactionIds,
            syntheticPromptIds,
            replayPromptIds,
            GetOptionalString(compaction, "recallMarkerID") ?? GetOptionalString(compaction, "recallMarkerId"),
            GetOptionalString(compaction, "recallTailStartMessageID") ?? GetOptionalString(compaction, "recallTailStartMessageId"));
        return collapse.IsComplete;
    }

    private static OpenCodeTranscriptWorkBoundaryStatus ParseWorkBoundaryStatus(string? status, string? finalOutputMessageId)
    {
        return NormalizeToken(status) switch
        {
            "complete" or "completed" or "done" => OpenCodeTranscriptWorkBoundaryStatus.Complete,
            "incomplete" or "running" or "pending" or "working" => OpenCodeTranscriptWorkBoundaryStatus.Incomplete,
            _ => string.IsNullOrWhiteSpace(finalOutputMessageId)
                ? OpenCodeTranscriptWorkBoundaryStatus.Incomplete
                : OpenCodeTranscriptWorkBoundaryStatus.Complete,
        };
    }

    private static bool TryReadStringArray(JsonElement element, out IReadOnlyList<string> values, params string[] propertyNames)
    {
        foreach (var propertyName in propertyNames)
        {
            if (!element.TryGetProperty(propertyName, out var value))
            {
                continue;
            }

            if (value.ValueKind != JsonValueKind.Array)
            {
                values = Array.Empty<string>();
                return false;
            }

            var parsed = new List<string>();
            foreach (var item in value.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(item.GetString()))
                {
                    values = Array.Empty<string>();
                    return false;
                }

                parsed.Add(item.GetString()!);
            }

            values = parsed.ToReadOnly();
            return true;
        }

        values = Array.Empty<string>();
        return false;
    }

    private static bool ValidateOperationalMessageIds(
        IReadOnlyList<string> ids,
        IReadOnlyDictionary<string, OpenCodeMessage> messagesById,
        IReadOnlyDictionary<string, int> indexById,
        int startIndex,
        int finalIndex)
    {
        return ids.All(id =>
            messagesById.TryGetValue(id, out var message)
            && message.Role != OpenCodeMessageRole.User
            && IsInsideTurn(id, indexById, startIndex, finalIndex));
    }

    private static bool ValidateCompactionBoundaryMessageIds(
        IReadOnlyList<string> ids,
        IReadOnlyDictionary<string, OpenCodeMessage> messagesById,
        IReadOnlyDictionary<string, int> indexById,
        int startIndex,
        int finalIndex)
    {
        return ids.All(id =>
            messagesById.TryGetValue(id, out var message)
            && message.Parts.OfType<OpenCodeCompactionMessagePart>().Any()
            && IsInsideTurn(id, indexById, startIndex, finalIndex));
    }

    private static bool ValidatePromptMessageIds(
        IReadOnlyList<string> ids,
        IReadOnlyDictionary<string, OpenCodeMessage> messagesById,
        IReadOnlyDictionary<string, int> indexById,
        int startIndex,
        int finalIndex)
    {
        return ids.All(id =>
            messagesById.TryGetValue(id, out var message)
            && message.Role == OpenCodeMessageRole.User
            && IsInsideTurn(id, indexById, startIndex, finalIndex));
    }

    private static bool IsInsideTurn(string id, IReadOnlyDictionary<string, int> indexById, int startIndex, int finalIndex)
    {
        if (!indexById.TryGetValue(id, out var index) || index <= startIndex)
        {
            return false;
        }

        return finalIndex < 0 || index < finalIndex;
    }

    private bool TryApplyTodoUpdated(JsonElement properties)
    {
        if (TryGetTodoPayload(properties, out var payload))
        {
            TodoItems = ParseTodoItems(payload);
            MarkTaskProgressRouteSupported();
            Capabilities = Capabilities with
            {
                SupportsTaskProgress = HasActiveSession && IsRouteSupported(_routeSupport.TaskProgress),
                TaskProgressRouteState = _routeSupport.TaskProgress,
                TodoItems = TodoItems,
            };
            return true;
        }

        return false;
    }

    private static bool TryGetTodoPayload(JsonElement properties, out JsonElement payload)
    {
        if (properties.TryGetProperty("todo", out payload)
            || properties.TryGetProperty("todos", out payload)
            || properties.TryGetProperty("items", out payload))
        {
            return true;
        }

        payload = default;
        return false;
    }

    private static IReadOnlyList<OpenCodeTodoItem> ParseTodoItems(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object && TryGetTodoPayload(element, out var nested))
        {
            element = nested;
        }

        if (element.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<OpenCodeTodoItem>();
        }

        return element.EnumerateArray()
            .Where(static item => item.ValueKind == JsonValueKind.Object)
            .Select(ParseTodoItem)
            .Where(static item => !string.IsNullOrWhiteSpace(item.Content))
            .ToReadOnly();
    }

    private static OpenCodeTodoItem ParseTodoItem(JsonElement item)
    {
        var rawStatus = GetOptionalString(item, "status");
        var rawPriority = GetOptionalString(item, "priority");
        return new OpenCodeTodoItem(
            GetOptionalString(item, "content") ?? string.Empty,
            ParseTodoStatus(rawStatus),
            ParseTodoPriority(rawPriority))
        {
            RawStatus = rawStatus,
            RawPriority = rawPriority,
        };
    }

    private static OpenCodeTodoStatus ParseTodoStatus(string? status)
    {
        return NormalizeToken(status) switch
        {
            "pending" or "todo" or "open" => OpenCodeTodoStatus.Pending,
            "inprogress" or "running" or "active" or "doing" => OpenCodeTodoStatus.InProgress,
            "completed" or "complete" or "done" => OpenCodeTodoStatus.Completed,
            "cancelled" or "canceled" or "skipped" => OpenCodeTodoStatus.Cancelled,
            "failed" or "error" => OpenCodeTodoStatus.Failed,
            _ => OpenCodeTodoStatus.Unknown,
        };
    }

    private static OpenCodeTodoPriority ParseTodoPriority(string? priority)
    {
        return NormalizeToken(priority) switch
        {
            "low" => OpenCodeTodoPriority.Low,
            "medium" or "normal" => OpenCodeTodoPriority.Medium,
            "high" or "urgent" => OpenCodeTodoPriority.High,
            _ => OpenCodeTodoPriority.Unknown,
        };
    }

    private static string NormalizeToken(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim()
                .Replace("-", string.Empty, StringComparison.Ordinal)
                .Replace("_", string.Empty, StringComparison.Ordinal)
                .Replace(" ", string.Empty, StringComparison.Ordinal)
                .ToLowerInvariant();
    }

    private async Task<OpenCodeApprovalRequest?> LoadPendingApprovalAsync(CancellationToken cancellationToken)
    {
        using var document = await SendAndReadDocumentAsync(HttpMethod.Get, "/permission", null, cancellationToken).ConfigureAwait(false);
        foreach (var item in document.RootElement.EnumerateArray())
        {
            if (!string.Equals(item.GetProperty("sessionID").GetString(), SessionId, StringComparison.Ordinal))
            {
                continue;
            }

            return new OpenCodeApprovalRequest(
                item.GetProperty("id").GetString()!,
                SessionId,
                item.GetProperty("permission").GetString() ?? string.Empty,
                item.TryGetProperty("patterns", out var patterns)
                    ? patterns.EnumerateArray().Select(value => value.GetString() ?? string.Empty).ToReadOnly()
                    : Array.Empty<string>(),
                item.TryGetProperty("tool", out var tool) && tool.ValueKind == JsonValueKind.Object && tool.TryGetProperty("callID", out var callId)
                    ? callId.GetString()
                    : null,
                item.TryGetProperty("tool", out tool) && tool.ValueKind == JsonValueKind.Object && tool.TryGetProperty("messageID", out var messageId)
                    ? messageId.GetString()
                    : null,
                item.TryGetProperty("metadata", out var metadata)
                    ? metadata.EnumerateObject().ToDictionary(property => property.Name, property => property.Value.ToString(), StringComparer.Ordinal)
                    : new Dictionary<string, string>(StringComparer.Ordinal));
        }

        return null;
    }

    private async Task<OpenCodeQuestionRequest?> LoadPendingQuestionAsync(CancellationToken cancellationToken)
    {
        using var document = await SendAndReadDocumentAsync(HttpMethod.Get, "/question", null, cancellationToken).ConfigureAwait(false);
        foreach (var item in document.RootElement.EnumerateArray())
        {
            if (!string.Equals(item.GetProperty("sessionID").GetString(), SessionId, StringComparison.Ordinal))
            {
                continue;
            }

            var questions = item.GetProperty("questions")
                .EnumerateArray()
                .Select(question => new OpenCodeQuestionPrompt(
                    question.GetProperty("header").GetString() ?? string.Empty,
                    question.GetProperty("question").GetString() ?? string.Empty,
                    question.GetProperty("options")
                        .EnumerateArray()
                        .Select(option => new OpenCodeQuestionOption(
                            option.GetProperty("label").GetString() ?? string.Empty,
                            option.GetProperty("description").GetString() ?? string.Empty))
                        .ToReadOnly(),
                    question.TryGetProperty("multiple", out var multiple) && multiple.GetBoolean(),
                    !question.TryGetProperty("custom", out var custom) || custom.GetBoolean()))
                .ToReadOnly();

            return new OpenCodeQuestionRequest(
                item.GetProperty("id").GetString()!,
                SessionId,
                questions,
                item.TryGetProperty("tool", out var tool) && tool.ValueKind == JsonValueKind.Object && tool.TryGetProperty("callID", out var callId)
                    ? callId.GetString()
                    : null,
                item.TryGetProperty("tool", out tool) && tool.ValueKind == JsonValueKind.Object && tool.TryGetProperty("messageID", out var messageId)
                    ? messageId.GetString()
                    : null);
        }

        return null;
    }

    private async Task<OpenCodeSessionCapabilities> LoadCapabilitiesAsync(CancellationToken cancellationToken)
    {
        using var document = await SendAndReadDocumentAsync(HttpMethod.Get, "/provider", null, cancellationToken).ConfigureAwait(false);
        var agents = await LoadAgentsAsync(cancellationToken, tolerateFailure: true).ConfigureAwait(false);
        var commands = await LoadCommandsAsync(cancellationToken, tolerateFailure: true).ConfigureAwait(false);
        var models = new List<OpenCodeModelOption>();
        var connectedProviderIds = ReadConnectedProviderIds(document.RootElement, out var hasConnectedProviderList);
        var providerDefaults = ReadProviderDefaults(document.RootElement);

        if (document.RootElement.TryGetProperty("all", out var providers))
        {
            foreach (var provider in providers.EnumerateArray())
            {
                var providerId = GetOptionalString(provider, "id");
                if (string.IsNullOrWhiteSpace(providerId))
                {
                    continue;
                }

                if (hasConnectedProviderList && !connectedProviderIds.Contains(providerId))
                {
                    continue;
                }

                if (!provider.TryGetProperty("models", out var modelObject) || modelObject.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var providerName = GetOptionalString(provider, "name") ?? providerId;
                foreach (var modelProperty in modelObject.EnumerateObject())
                {
                    var model = modelProperty.Value;
                    if (string.Equals(GetOptionalString(model, "status"), "deprecated", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var modelProviderId = GetOptionalString(model, "providerID") ?? providerId;
                    if (hasConnectedProviderList && !connectedProviderIds.Contains(modelProviderId))
                    {
                        continue;
                    }

                    IReadOnlyList<string> variants = model.TryGetProperty("variants", out var variantObject) && variantObject.ValueKind == JsonValueKind.Object
                        ? variantObject.EnumerateObject().Select(property => property.Name).ToReadOnly()
                        : Array.Empty<string>();
                    var supportsReasoning = model.TryGetProperty("capabilities", out var capabilities)
                        && capabilities.TryGetProperty("reasoning", out var reasoning)
                        && reasoning.ValueKind is JsonValueKind.True or JsonValueKind.False
                        && reasoning.GetBoolean();
                    models.Add(new OpenCodeModelOption(
                        modelProviderId,
                        GetOptionalString(model, "id") ?? modelProperty.Name,
                        GetOptionalString(model, "name") ?? modelProperty.Name,
                        variants,
                        supportsReasoning)
                    {
                        ProviderName = providerName,
                        ContextWindowTokens = ReadContextWindowTokens(model),
                    });
                }
            }
        }

        var current = _preferredModel ?? ResolveDefaultModel(models, providerDefaults);
        var selected = current is null
            ? null
            : models.FirstOrDefault(option =>
                string.Equals(option.ProviderId, current.ProviderId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(option.ModelId, current.ModelId, StringComparison.OrdinalIgnoreCase));
        if (selected is null && current is not null && models.Count > 0)
        {
            current = ResolveDefaultModel(models, providerDefaults);
            selected = current is null
                ? null
                : models.FirstOrDefault(option =>
                    string.Equals(option.ProviderId, current.ProviderId, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(option.ModelId, current.ModelId, StringComparison.OrdinalIgnoreCase));
        }

        var currentSelection = selected is null
            ? null
            : new OpenCodeModelSelection(selected.ProviderId, selected.ModelId, ResolveAvailableVariant(selected, current?.Variant));
        _preferredModel = currentSelection;

        var loadedCapabilities = new OpenCodeSessionCapabilities
        {
            SupportsModelSelection = models.Count > 0,
            SupportsVariantSelection = selected?.Variants.Count > 0,
            SupportsMarkdown = false,
            SupportsReasoning = models.Any(option => option.SupportsReasoning),
            SupportsCompactionMarkers = true,
            SupportsApprovalHandling = true,
            SupportsDiagnostics = true,
            SupportsMessageActions = true,
            SupportsAgentSelection = agents.Any(agent => agent.IsPrimarySelectable),
            SupportsAgentMentions = agents.Any(agent => agent.IsMentionable),
            SupportsFileMentions = true,
            SupportsSlashCommands = commands.Count > 0,
            SupportsShellCommands = true,
            SupportsChildSessions = HasActiveSession,
            SupportsRuntimeActions = HasActiveSession,
            SupportsTaskProgress = HasActiveSession && IsRouteSupported(_routeSupport.TaskProgress),
            SupportsStagedContext = HasActiveSession && IsRouteSupported(_routeSupport.StagedContext),
            SupportsVisibleContextHistory = HasActiveSession && IsRouteSupported(_routeSupport.VisibleContextHistory),
            TaskProgressRouteState = _routeSupport.TaskProgress,
            StagedContextRouteState = _routeSupport.StagedContext,
            VisibleContextHistoryRouteState = _routeSupport.VisibleContextHistory,
            CompactionRecallRouteState = _routeSupport.CompactionRecall,
            AuthoritativeWorkBoundariesRouteState = _routeSupport.AuthoritativeWorkBoundary,
            AvailableModels = new ReadOnlyCollection<OpenCodeModelOption>(models),
            CurrentModel = currentSelection,
            AvailableVariants = selected?.Variants ?? Array.Empty<string>(),
            CurrentVariant = currentSelection?.Variant,
            AvailableAgents = new ReadOnlyCollection<OpenCodeAgentOption>(agents.ToList()),
            CurrentAgent = ResolveCurrentAgent(agents),
            AvailableCommands = new ReadOnlyCollection<OpenCodeCommandOption>(commands.ToList()),
            RuntimeActions = HasActiveSession ? CreateRuntimeActionOptions(Messages) : Array.Empty<OpenCodeRuntimeActionOption>(),
            TodoItems = HasActiveSession ? TodoItems : Array.Empty<OpenCodeTodoItem>(),
        };

        return ApplySessionScopedCapabilities(loadedCapabilities);
    }

    private OpenCodeSessionCapabilities ApplySessionScopedCapabilities(OpenCodeSessionCapabilities capabilities)
    {
        if (!HasActiveSession)
        {
            return capabilities with
            {
                SupportsChildSessions = false,
                ChildSessions = Array.Empty<OpenCodeSessionReference>(),
                SupportsCompactionRecall = false,
                SupportsAuthoritativeWorkBoundaries = false,
                SupportsRuntimeActions = false,
                RuntimeActions = Array.Empty<OpenCodeRuntimeActionOption>(),
                SupportsTaskProgress = false,
                SupportsStagedContext = false,
                SupportsVisibleContextHistory = false,
                TodoItems = Array.Empty<OpenCodeTodoItem>(),
                TaskProgressRouteState = _routeSupport.TaskProgress,
                StagedContextRouteState = _routeSupport.StagedContext,
                VisibleContextHistoryRouteState = _routeSupport.VisibleContextHistory,
                CompactionRecallRouteState = _routeSupport.CompactionRecall,
                AuthoritativeWorkBoundariesRouteState = _routeSupport.AuthoritativeWorkBoundary,
            };
        }

        return capabilities with
        {
            SupportsChildSessions = true,
            SupportsCompactionRecall = IsRouteSupported(_routeSupport.CompactionRecall),
            SupportsAuthoritativeWorkBoundaries = HasEffectiveWorkBoundarySupport(),
            SupportsRuntimeActions = true,
            RuntimeActions = CreateRuntimeActionOptions(Messages),
            SupportsTaskProgress = IsRouteSupported(_routeSupport.TaskProgress),
            SupportsStagedContext = IsRouteSupported(_routeSupport.StagedContext),
            SupportsVisibleContextHistory = IsRouteSupported(_routeSupport.VisibleContextHistory),
            TaskProgressRouteState = _routeSupport.TaskProgress,
            StagedContextRouteState = _routeSupport.StagedContext,
            VisibleContextHistoryRouteState = _routeSupport.VisibleContextHistory,
            CompactionRecallRouteState = _routeSupport.CompactionRecall,
            AuthoritativeWorkBoundariesRouteState = _routeSupport.AuthoritativeWorkBoundary,
            TodoItems = TodoItems,
        };
    }

    private async Task ApplyReturnedMessageAsync(JsonElement element, CancellationToken cancellationToken)
    {
        await _refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureInitialized();
            var parsed = ParseMessageWithPartIds(element);
            _liveMessages = UpsertLiveMessage(_liveMessages, parsed.Message);
            _livePartIdsByMessageId[parsed.Message.Id] = parsed.PartIds.ToList();
            ApplyLiveTranscriptMutation();
        }
        finally
        {
            _refreshLock.Release();
        }

        NotifyChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Capabilities);
    }

    private void MarkStagedContextRouteSupported()
    {
        SetRouteState(RuntimeRoute.StagedContext, OpenCodeRuntimeRouteSupport.Supported);
    }

    private void MarkStagedContextRouteUnsupported()
    {
        SetRouteState(RuntimeRoute.StagedContext, OpenCodeRuntimeRouteSupport.Unsupported);
    }

    private void MarkVisibleContextHistoryRouteSupported()
    {
        SetRouteState(RuntimeRoute.VisibleContextHistory, OpenCodeRuntimeRouteSupport.Supported);
    }

    private void MarkVisibleContextHistoryRouteUnsupported()
    {
        SetRouteState(RuntimeRoute.VisibleContextHistory, OpenCodeRuntimeRouteSupport.Unsupported);
    }

    private void MarkCompactionRecallRouteSupported()
    {
        SetRouteState(RuntimeRoute.CompactionRecall, OpenCodeRuntimeRouteSupport.Supported);
    }

    private void MarkCompactionRecallRouteUnsupported()
    {
        SetRouteState(RuntimeRoute.CompactionRecall, OpenCodeRuntimeRouteSupport.Unsupported);
    }

    private void MarkAuthoritativeWorkBoundaryRouteSupported()
    {
        SetRouteState(RuntimeRoute.AuthoritativeWorkBoundary, OpenCodeRuntimeRouteSupport.Supported);
    }

    private void MarkAuthoritativeWorkBoundaryRouteUnsupported()
    {
        SetRouteState(RuntimeRoute.AuthoritativeWorkBoundary, OpenCodeRuntimeRouteSupport.Unsupported);
    }

    private void MarkAuthoritativeWorkBoundaryFactsInvalid()
    {
        SetRouteState(RuntimeRoute.AuthoritativeWorkBoundary, OpenCodeRuntimeRouteSupport.Unknown);
    }

    private void MarkTaskProgressRouteSupported()
    {
        SetRouteState(RuntimeRoute.TaskProgress, OpenCodeRuntimeRouteSupport.Supported);
    }

    private void MarkTaskProgressRouteUnsupported()
    {
        SetRouteState(RuntimeRoute.TaskProgress, OpenCodeRuntimeRouteSupport.Unsupported);
    }

    private void MarkCommandListRouteSupported()
    {
        SetRouteState(RuntimeRoute.CommandList, OpenCodeRuntimeRouteSupport.Supported);
    }

    private void MarkCommandListRouteUnsupported()
    {
        SetRouteState(RuntimeRoute.CommandList, OpenCodeRuntimeRouteSupport.Unsupported);
    }

    private void SetRouteState(RuntimeRoute route, OpenCodeRuntimeRouteSupport state)
    {
        if (!_routeSupport.Set(route, state))
        {
            return;
        }

        Capabilities = ApplySessionScopedCapabilities(Capabilities);
        NotifyChanged(OpenCodeSessionChangeKind.Capabilities);
    }

    private static bool IsRouteSupported(OpenCodeRuntimeRouteSupport state)
    {
        return state == OpenCodeRuntimeRouteSupport.Supported;
    }

    private static bool IsRouteUnsupported(OpenCodeRuntimeRouteSupport state)
    {
        return state == OpenCodeRuntimeRouteSupport.Unsupported;
    }

    private enum RuntimeRoute
    {
        VisibleContextHistory,
        StagedContext,
        CompactionRecall,
        AuthoritativeWorkBoundary,
        TaskProgress,
        CommandList,
    }

    private sealed class RuntimeRouteSupportEnvelope
    {
        public OpenCodeRuntimeRouteSupport VisibleContextHistory { get; private set; } = OpenCodeRuntimeRouteSupport.Unknown;

        public OpenCodeRuntimeRouteSupport StagedContext { get; private set; } = OpenCodeRuntimeRouteSupport.Unknown;

        public OpenCodeRuntimeRouteSupport CompactionRecall { get; private set; } = OpenCodeRuntimeRouteSupport.Unknown;

        public OpenCodeRuntimeRouteSupport AuthoritativeWorkBoundary { get; private set; } = OpenCodeRuntimeRouteSupport.Unknown;

        public OpenCodeRuntimeRouteSupport TaskProgress { get; private set; } = OpenCodeRuntimeRouteSupport.Unknown;

        public OpenCodeRuntimeRouteSupport CommandList { get; private set; } = OpenCodeRuntimeRouteSupport.Unknown;

        public bool Set(RuntimeRoute route, OpenCodeRuntimeRouteSupport state)
        {
            var current = route switch
            {
                RuntimeRoute.VisibleContextHistory => VisibleContextHistory,
                RuntimeRoute.StagedContext => StagedContext,
                RuntimeRoute.CompactionRecall => CompactionRecall,
                RuntimeRoute.AuthoritativeWorkBoundary => AuthoritativeWorkBoundary,
                RuntimeRoute.TaskProgress => TaskProgress,
                RuntimeRoute.CommandList => CommandList,
                _ => OpenCodeRuntimeRouteSupport.Unknown,
            };
            if (current == state)
            {
                return false;
            }

            switch (route)
            {
                case RuntimeRoute.VisibleContextHistory:
                    VisibleContextHistory = state;
                    break;
                case RuntimeRoute.StagedContext:
                    StagedContext = state;
                    break;
                case RuntimeRoute.CompactionRecall:
                    CompactionRecall = state;
                    break;
                case RuntimeRoute.AuthoritativeWorkBoundary:
                    AuthoritativeWorkBoundary = state;
                    break;
                case RuntimeRoute.TaskProgress:
                    TaskProgress = state;
                    break;
                case RuntimeRoute.CommandList:
                    CommandList = state;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(route), route, null);
            }

            return true;
        }
    }

    private bool HasEffectiveWorkBoundarySupport()
    {
        return IsRouteSupported(_routeSupport.AuthoritativeWorkBoundary) || WorkBoundaries.Count > 0;
    }

    private IReadOnlyList<OpenCodeRuntimeActionOption> CreateRuntimeActionOptions(IReadOnlyList<OpenCodeMessage> messages)
    {
        var hasUserMessages = GetVisibleUserMessages(messages).Any();
        var needsUserMessage = hasUserMessages ? null : "A prior user message is required for this session action.";
        var needsRevert = string.IsNullOrWhiteSpace(_revertMessageId) ? "There is no reverted message to restore." : null;
        var needsShare = _shareUri is null ? "The active session is not shared." : null;

        return new OpenCodeRuntimeActionOption[]
        {
            new(OpenCodeRuntimeActionKind.Compact, "Compact") { DisabledReason = needsUserMessage },
            new(OpenCodeRuntimeActionKind.Undo, "Undo") { DisabledReason = needsUserMessage },
            new(OpenCodeRuntimeActionKind.Redo, "Redo") { DisabledReason = needsRevert },
            new(OpenCodeRuntimeActionKind.Fork, "Fork") { DisabledReason = needsUserMessage },
            new(OpenCodeRuntimeActionKind.Share, "Share", RequiresHostPolicy: true) { ShareUri = _shareUri },
            new(OpenCodeRuntimeActionKind.Unshare, "Unshare", RequiresHostPolicy: true) { DisabledReason = needsShare, ShareUri = _shareUri },
        };
    }

    private OpenCodeCommandOption ResolveExecutableRuntimeCommand(string commandName)
    {
        if (!IsRouteSupported(_routeSupport.CommandList))
        {
            throw new NotSupportedException("The active OpenCode runtime does not expose slash command discovery.");
        }

        var command = Capabilities.AvailableCommands.FirstOrDefault(item => string.Equals(item.Name, commandName, StringComparison.OrdinalIgnoreCase));
        if (command is null)
        {
            throw new NotSupportedException($"The runtime slash command '/{commandName}' is not available.");
        }

        if (command.IsDisabled)
        {
            var reason = string.IsNullOrWhiteSpace(command.DisabledReason) ? "The command is disabled." : command.DisabledReason;
            throw new InvalidOperationException($"The runtime slash command '/{command.Name}' is disabled: {reason}");
        }

        return command;
    }

    private OpenCodeRuntimeActionOption ResolveExecutableRuntimeAction(OpenCodeRuntimeActionKind action)
    {
        if (!Capabilities.SupportsRuntimeActions)
        {
            throw new NotSupportedException("The active OpenCode runtime does not support runtime-backed actions.");
        }

        var option = Capabilities.RuntimeActions.FirstOrDefault(item => item.Kind == action);
        if (option is null)
        {
            throw new NotSupportedException($"The runtime action '{action}' is not available.");
        }

        if (option.IsDisabled)
        {
            var reason = string.IsNullOrWhiteSpace(option.DisabledReason) ? "The action is disabled." : option.DisabledReason;
            throw new InvalidOperationException($"The runtime action '{option.DisplayName}' is disabled: {reason}");
        }

        return option;
    }

    private IReadOnlyList<OpenCodeMessage> GetVisibleUserMessages(IReadOnlyList<OpenCodeMessage> messages)
    {
        return messages
            .Where(message => message.Role == OpenCodeMessageRole.User && IsBeforeRevertBoundary(message.Id))
            .ToReadOnly();
    }

    private bool IsBeforeRevertBoundary(string messageId)
    {
        return string.IsNullOrWhiteSpace(_revertMessageId)
            || string.CompareOrdinal(messageId, _revertMessageId) < 0;
    }

    private async Task<IReadOnlyList<OpenCodeAgentOption>> LoadAgentsAsync(CancellationToken cancellationToken, bool tolerateFailure)
    {
        try
        {
            using var document = await SendAndReadDocumentAsync(HttpMethod.Get, "/agent", null, cancellationToken).ConfigureAwait(false);
            return document.RootElement.ValueKind == JsonValueKind.Array
                ? document.RootElement.EnumerateArray().Select(ParseAgentOption).Where(agent => agent is not null).Select(agent => agent!).ToReadOnly()
                : Array.Empty<OpenCodeAgentOption>();
        }
        catch (InvalidOperationException) when (tolerateFailure)
        {
            return Array.Empty<OpenCodeAgentOption>();
        }
    }

    private async Task<IReadOnlyList<OpenCodeCommandOption>> LoadCommandsAsync(CancellationToken cancellationToken, bool tolerateFailure)
    {
        try
        {
            using var document = await SendAndReadOptionalDocumentAsync(HttpMethod.Get, "/command", null, cancellationToken).ConfigureAwait(false);
            if (document is null)
            {
                MarkCommandListRouteUnsupported();
                return Array.Empty<OpenCodeCommandOption>();
            }

            MarkCommandListRouteSupported();
            return document.RootElement.ValueKind == JsonValueKind.Array
                ? document.RootElement.EnumerateArray().Select(ParseCommandOption).Where(command => command is not null).Select(command => command!).ToReadOnly()
                : Array.Empty<OpenCodeCommandOption>();
        }
        catch (InvalidOperationException) when (tolerateFailure)
        {
            return Array.Empty<OpenCodeCommandOption>();
        }
    }

    private static OpenCodeAgentOption? ParseAgentOption(JsonElement agent)
    {
        var name = GetOptionalString(agent, "name");
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        return new OpenCodeAgentOption(
            name,
            GetOptionalString(agent, "description"),
            ParseAgentMode(GetOptionalString(agent, "mode")),
            GetOptionalBoolean(agent, "native") ?? false,
            GetOptionalBoolean(agent, "hidden") ?? false)
        {
            Color = GetOptionalString(agent, "color"),
            DefaultModel = TryParseAgentDefaultModel(agent, out var model) ? model : null,
            DefaultVariant = GetOptionalString(agent, "variant"),
        };
    }

    private static OpenCodeCommandOption? ParseCommandOption(JsonElement command)
    {
        var name = GetOptionalString(command, "name");
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        return new OpenCodeCommandOption(
            name,
            GetOptionalString(command, "description"),
            ParseCommandSource(GetOptionalString(command, "source")))
        {
            Agent = GetOptionalString(command, "agent"),
            Model = GetOptionalString(command, "model"),
            RunsAsSubtask = GetOptionalBoolean(command, "subtask"),
            Hints = command.TryGetProperty("hints", out var hints) && hints.ValueKind == JsonValueKind.Array
                ? hints.EnumerateArray().Select(value => value.GetString()).Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value!).ToReadOnly()
                : Array.Empty<string>(),
            DisabledReason = GetOptionalString(command, "disabledReason")
                ?? GetOptionalString(command, "disabled_reason")
                ?? (GetOptionalBoolean(command, "disabled") == true ? "Disabled by the runtime." : null),
        };
    }

    private static IReadOnlyList<OpenCodeFileMentionOption> ParseFileMentionOptions(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("files", out var files))
        {
            return ParseFileMentionOptions(files);
        }

        if (root.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<OpenCodeFileMentionOption>();
        }

        return root.EnumerateArray()
            .Select(ParseFileMentionOption)
            .Where(option => option is not null)
            .Select(option => option!)
            .ToReadOnly();
    }

    private static OpenCodeFileMentionOption? ParseFileMentionOption(JsonElement item)
    {
        if (item.ValueKind == JsonValueKind.String)
        {
            var path = item.GetString();
            return string.IsNullOrWhiteSpace(path)
                ? null
                : new OpenCodeFileMentionOption(path, path, path.EndsWith("/", StringComparison.Ordinal) || path.EndsWith("\\", StringComparison.Ordinal));
        }

        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var filePath = GetOptionalString(item, "path") ?? GetOptionalString(item, "name");
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return null;
        }

        var kind = GetOptionalString(item, "type") ?? GetOptionalString(item, "kind");
        var directory = string.Equals(kind, "directory", StringComparison.OrdinalIgnoreCase)
                        || filePath.EndsWith("/", StringComparison.Ordinal)
                        || filePath.EndsWith("\\", StringComparison.Ordinal);
        return new OpenCodeFileMentionOption(filePath, GetOptionalString(item, "display") ?? filePath, directory);
    }

    private static IReadOnlyList<OpenCodeSessionReference> ParseSessionReferences(
        JsonElement root,
        string? parentSessionId,
        string? sourceMessageId,
        string? sourceToolCallId)
    {
        var items = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("children", out var children)
            ? children
            : root;
        if (items.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<OpenCodeSessionReference>();
        }

        return items.EnumerateArray()
            .Select(item => ParseSessionReference(item, parentSessionId, sourceMessageId, sourceToolCallId))
            .Where(reference => reference is not null)
            .Select(reference => reference!)
            .ToReadOnly();
    }

    private static OpenCodeSessionReference? ParseSessionReference(
        JsonElement item,
        string? parentSessionId,
        string? sourceMessageId,
        string? sourceToolCallId)
    {
        if (item.ValueKind == JsonValueKind.String)
        {
            var stringId = item.GetString();
            return string.IsNullOrWhiteSpace(stringId)
                ? null
                : new OpenCodeSessionReference(stringId, parentSessionId, null, null, null, null, sourceMessageId, sourceToolCallId);
        }

        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var id = GetOptionalString(item, "id")
                 ?? GetOptionalString(item, "sessionID")
                 ?? GetOptionalString(item, "sessionId");
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        return new OpenCodeSessionReference(
            id,
            GetOptionalString(item, "parentID") ?? GetOptionalString(item, "parentSessionID") ?? parentSessionId,
            NormalizeUpstreamSessionTitle(GetOptionalString(item, "title")),
            GetOptionalString(item, "description") ?? GetOptionalString(item, "summary"),
            GetOptionalString(item, "agent"),
            ParseModel(item),
            GetOptionalString(item, "messageID") ?? GetOptionalString(item, "sourceMessageID") ?? sourceMessageId,
            GetOptionalString(item, "callID") ?? GetOptionalString(item, "toolCallID") ?? sourceToolCallId);
    }

    private static IReadOnlyList<OpenCodeSessionReference> ExtractChildSessionReferences(IEnumerable<OpenCodeMessage> messages)
    {
        return messages
            .SelectMany(message => message.Parts.OfType<OpenCodeChildSessionMessagePart>().Select(part => part.Reference))
            .ToReadOnly();
    }

    private static IReadOnlyList<OpenCodeSessionReference> MergeChildSessionReferences(
        IReadOnlyList<OpenCodeSessionReference> existing,
        IReadOnlyList<OpenCodeSessionReference> discovered)
    {
        return existing
            .Concat(discovered)
            .Where(reference => !string.IsNullOrWhiteSpace(reference.SessionId))
            .GroupBy(reference => reference.SessionId, StringComparer.Ordinal)
            .Select(group => group.First())
            .ToReadOnly();
    }

    private OpenCodeCompactedTranscriptRange ParseCompactedTranscriptRange(JsonElement root, OpenCodeCompactionRangeReference requestedReference)
    {
        var messagesElement = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("messages", out var messages)
            ? messages
            : root;
        var parsedMessages = new List<OpenCodeMessage>();
        if (messagesElement.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in messagesElement.EnumerateArray())
            {
                parsedMessages.Add(ParseMessageWithPartIds(item).Message);
            }
        }

        var reference = requestedReference;
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("reference", out var referenceElement) && referenceElement.ValueKind == JsonValueKind.Object)
        {
            reference = new OpenCodeCompactionRangeReference(
                GetOptionalString(referenceElement, "markerID") ?? GetOptionalString(referenceElement, "markerId") ?? requestedReference.MarkerId,
                GetOptionalString(referenceElement, "tailStartID") ?? GetOptionalString(referenceElement, "tail_start_id") ?? requestedReference.TailStartMessageId,
                GetOptionalString(referenceElement, "messageID") ?? requestedReference.SourceMessageId);
        }

        return new OpenCodeCompactedTranscriptRange(
            reference,
            parsedMessages.ToReadOnly(),
            !root.TryGetProperty("complete", out var complete) || complete.ValueKind != JsonValueKind.False,
            root.ValueKind == JsonValueKind.Object ? GetOptionalString(root, "notice") : null);
    }

    private static OpenCodeRuntimeActionResult ParseRuntimeActionResult(OpenCodeRuntimeActionKind action, JsonElement root)
    {
        var status = root.ValueKind == JsonValueKind.Object
            ? GetOptionalString(root, "status") ?? "Action completed"
            : "Action completed";
        var result = new OpenCodeRuntimeActionResult(action, status);
        if (root.ValueKind != JsonValueKind.Object)
        {
            return result;
        }

        var sessionElement = root.TryGetProperty("session", out var session) ? session : root;
        var reference = ParseSessionReference(sessionElement, null, null, null);
        if (reference is not null && action == OpenCodeRuntimeActionKind.Fork)
        {
            result = result with { SessionReference = reference };
        }

        if (root.TryGetProperty("url", out var url) && url.ValueKind == JsonValueKind.String && Uri.TryCreate(url.GetString(), UriKind.Absolute, out var shareUri))
        {
            result = result with { ShareUri = shareUri };
        }
        else if (root.TryGetProperty("share", out var share)
            && share.ValueKind == JsonValueKind.Object
            && share.TryGetProperty("url", out var shareUrl)
            && shareUrl.ValueKind == JsonValueKind.String
            && Uri.TryCreate(shareUrl.GetString(), UriKind.Absolute, out var nestedShareUri))
        {
            result = result with { ShareUri = nestedShareUri };
        }

        return result;
    }

    private static OpenCodeAgentMode ParseAgentMode(string? mode)
    {
        return mode?.ToLowerInvariant() switch
        {
            "subagent" => OpenCodeAgentMode.Subagent,
            "all" => OpenCodeAgentMode.All,
            _ => OpenCodeAgentMode.Primary,
        };
    }

    private static OpenCodeCommandSource ParseCommandSource(string? source)
    {
        return source?.ToLowerInvariant() switch
        {
            "mcp" => OpenCodeCommandSource.Mcp,
            "skill" => OpenCodeCommandSource.Skill,
            _ => OpenCodeCommandSource.RuntimeCommand,
        };
    }

    private static bool TryParseAgentDefaultModel(JsonElement agent, out OpenCodeModelSelection? model)
    {
        model = null;
        if (!agent.TryGetProperty("model", out var value))
        {
            return false;
        }

        if (value.ValueKind == JsonValueKind.String)
        {
            return TryParseModelSelection(value.GetString(), out model);
        }

        if (value.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var providerId = GetOptionalString(value, "providerID");
        var modelId = GetOptionalString(value, "modelID");
        if (string.IsNullOrWhiteSpace(providerId) || string.IsNullOrWhiteSpace(modelId))
        {
            return false;
        }

        model = new OpenCodeModelSelection(providerId, modelId, GetOptionalString(agent, "variant"));
        return true;
    }

    private static bool TryParseModelSelection(string? value, out OpenCodeModelSelection? model)
    {
        model = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var slash = value.IndexOf('/', StringComparison.Ordinal);
        if (slash <= 0 || slash >= value.Length - 1)
        {
            return false;
        }

        model = new OpenCodeModelSelection(value[..slash], value[(slash + 1)..]);
        return true;
    }

    private string? ResolveCurrentAgent(IReadOnlyList<OpenCodeAgentOption> agents)
    {
        if (!string.IsNullOrWhiteSpace(_preferredAgent))
        {
            return _preferredAgent;
        }

        return agents.FirstOrDefault(agent => agent.IsPrimarySelectable)?.Name;
    }

    private static HashSet<string> ReadConnectedProviderIds(JsonElement root, out bool hasConnectedProviderList)
    {
        hasConnectedProviderList = root.TryGetProperty("connected", out var connected) && connected.ValueKind == JsonValueKind.Array;
        if (!hasConnectedProviderList)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        return connected.EnumerateArray()
            .Select(provider => provider.GetString())
            .Where(provider => !string.IsNullOrWhiteSpace(provider))
            .Select(provider => provider!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static Dictionary<string, string> ReadProviderDefaults(JsonElement root)
    {
        if (!root.TryGetProperty("default", out var defaults) || defaults.ValueKind != JsonValueKind.Object)
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        return defaults.EnumerateObject()
            .Where(property => property.Value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(property.Value.GetString()))
            .ToDictionary(property => property.Name, property => property.Value.GetString()!, StringComparer.OrdinalIgnoreCase);
    }

    private static OpenCodeModelSelection? ResolveDefaultModel(
        IReadOnlyList<OpenCodeModelOption> models,
        IReadOnlyDictionary<string, string> providerDefaults)
    {
        var configuredDefault = models.FirstOrDefault(model =>
            providerDefaults.TryGetValue(model.ProviderId, out var modelId)
            && string.Equals(model.ModelId, modelId, StringComparison.OrdinalIgnoreCase));
        var selected = configuredDefault ?? models.FirstOrDefault();
        return selected is null ? null : new OpenCodeModelSelection(selected.ProviderId, selected.ModelId);
    }

    private static string? GetOptionalString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static bool? GetOptionalBoolean(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null,
        };
    }

    private static long? ReadContextWindowTokens(JsonElement model)
    {
        return GetOptionalLong(model, "context")
            ?? GetOptionalLong(model, "contextWindow")
            ?? GetOptionalLong(model, "contextWindowTokens")
            ?? GetOptionalLong(model, "context_length")
            ?? GetNestedOptionalLong(model, "limit", "context")
            ?? GetNestedOptionalLong(model, "limits", "context")
            ?? GetNestedOptionalLong(model, "tokens", "context");
    }

    private static long? GetNestedOptionalLong(JsonElement element, string propertyName, string nestedPropertyName)
    {
        return element.TryGetProperty(propertyName, out var nested) && nested.ValueKind == JsonValueKind.Object
            ? GetOptionalLong(nested, nestedPropertyName)
            : null;
    }

    private static long? GetOptionalLong(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetInt64(out var number) && number > 0 => number,
            JsonValueKind.String when long.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) && number > 0 => number,
            _ => null,
        };
    }

    private void UpdateCapabilitiesFromMessages(IReadOnlyList<OpenCodeMessage> messages)
    {
        var model = _preferredModel ?? messages
            .LastOrDefault(message => message.Metadata.Model is not null)?.Metadata.Model
            ?? Capabilities.CurrentModel;

        var selected = model is null
            ? null
            : Capabilities.AvailableModels.FirstOrDefault(option =>
                string.Equals(option.ProviderId, model.ProviderId, StringComparison.OrdinalIgnoreCase)
                && string.Equals(option.ModelId, model.ModelId, StringComparison.OrdinalIgnoreCase));
        var currentModel = model is null
            ? null
            : selected is null
                ? Capabilities.AvailableModels.Count == 0 ? model : null
                : new OpenCodeModelSelection(selected.ProviderId, selected.ModelId, ResolveAvailableVariant(selected, model.Variant));
        if (_preferredModel is not null)
        {
            _preferredModel = currentModel;
        }

        Capabilities = Capabilities with
        {
            SupportsMarkdown = messages.Any(message => message.HasMarkdownContent) || Capabilities.SupportsMarkdown,
            SupportsReasoning = messages.Any(message => message.HasReasoning) || Capabilities.AvailableModels.Any(option => option.SupportsReasoning),
            SupportsCompactionMarkers = messages.Any(message => message.HasCompactionMarker) || Capabilities.SupportsCompactionMarkers,
            SupportsChildSessions = HasActiveSession && (messages.Any(message => message.Parts.OfType<OpenCodeChildSessionMessagePart>().Any()) || Capabilities.SupportsChildSessions),
            ChildSessions = HasActiveSession ? MergeChildSessionReferences(Capabilities.ChildSessions, ExtractChildSessionReferences(messages)) : Array.Empty<OpenCodeSessionReference>(),
            CurrentModel = currentModel,
            AvailableVariants = selected?.Variants ?? Array.Empty<string>(),
            CurrentVariant = currentModel?.Variant,
            CurrentAgent = ResolveCurrentAgent(Capabilities.AvailableAgents),
            SupportsVariantSelection = selected?.Variants.Count > 0,
            SupportsRuntimeActions = HasActiveSession,
            RuntimeActions = HasActiveSession ? CreateRuntimeActionOptions(messages) : Array.Empty<OpenCodeRuntimeActionOption>(),
            SupportsTaskProgress = HasActiveSession && IsRouteSupported(_routeSupport.TaskProgress),
            TaskProgressRouteState = _routeSupport.TaskProgress,
            StagedContextRouteState = _routeSupport.StagedContext,
            VisibleContextHistoryRouteState = _routeSupport.VisibleContextHistory,
            CompactionRecallRouteState = _routeSupport.CompactionRecall,
            AuthoritativeWorkBoundariesRouteState = _routeSupport.AuthoritativeWorkBoundary,
            SupportsStagedContext = Capabilities.SupportsStagedContext,
            TodoItems = HasActiveSession ? TodoItems : Array.Empty<OpenCodeTodoItem>(),
        };

        Capabilities = ApplySessionScopedCapabilities(Capabilities);
    }

    private void RebuildCombinedState()
    {
        Messages = _restoredMessagePrefix.Count == 0 && _liveMessages.Count == 0
            ? Array.Empty<OpenCodeMessage>()
            : NormalizeRetryMessageActions(new ReadOnlyCollection<OpenCodeMessage>(_restoredMessagePrefix.Concat(_liveMessages).ToList()));
        PendingApproval = _restoredPendingApproval ?? _livePendingApproval;
        PendingQuestion = _restoredPendingQuestion ?? _livePendingQuestion;
        ToolActivities = ExtractToolActivities(Messages);
    }

    private void ClearActiveSessionState()
    {
        CancelEventLoopForSessionChange();
        SessionId = string.Empty;
        Title = null;
        LastError = null;
        _shareUri = null;
        _revertMessageId = null;
        _upstreamBusy = false;
        _retryAttempt = null;
        _retryMessage = null;
        _liveMessages = Array.Empty<OpenCodeMessage>();
        _livePartIdsByMessageId = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        _livePendingApproval = null;
        _livePendingQuestion = null;
        _restoredPendingApproval = null;
        _restoredPendingQuestion = null;
        _restoredMessagePrefix.Clear();
        _lastRecoverableSnapshot = null;
        _lastAutosaveFingerprint = null;
        TodoItems = Array.Empty<OpenCodeTodoItem>();
        ClearWorkBoundaries();
        ClearTrackedStagedContexts();
        RebuildCombinedState();
        Capabilities = ApplySessionScopedCapabilities(Capabilities);
        SetState(OpenCodeSessionState.Ready, "Runtime ready");
        NotifyChanged(OpenCodeSessionChangeKind.All);
    }

    private IReadOnlyList<OpenCodeMessage> NormalizeRetryMessageActions(IReadOnlyList<OpenCodeMessage> messages)
    {
        var retryMessageId = messages
            .LastOrDefault(message => message.Role == OpenCodeMessageRole.User && IsBeforeRevertBoundary(message.Id))
            ?.Id;
        var normalized = new List<OpenCodeMessage>(messages.Count);
        var changed = false;

        foreach (var message in messages)
        {
            var actions = message.AvailableActions & ~OpenCodeMessageActionAvailability.Retry;
            if (retryMessageId is not null
                && message.Role == OpenCodeMessageRole.User
                && string.Equals(message.Id, retryMessageId, StringComparison.Ordinal))
            {
                actions |= OpenCodeMessageActionAvailability.Retry;
            }

            changed |= actions != message.AvailableActions;
            normalized.Add(actions == message.AvailableActions ? message : message with { AvailableActions = actions });
        }

        return changed ? normalized.ToReadOnly() : messages;
    }

    private void ResetRestoredState()
    {
        _restoredMessagePrefix.Clear();
        _restoredPendingApproval = null;
        _restoredPendingQuestion = null;
        RebuildCombinedState();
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
               || capabilities.VisibleContextHistoryRouteState != OpenCodeRuntimeRouteSupport.Unknown
               || capabilities.StagedContextRouteState != OpenCodeRuntimeRouteSupport.Unknown
               || capabilities.CompactionRecallRouteState != OpenCodeRuntimeRouteSupport.Unknown
               || capabilities.AuthoritativeWorkBoundariesRouteState != OpenCodeRuntimeRouteSupport.Unknown
               || capabilities.TaskProgressRouteState != OpenCodeRuntimeRouteSupport.Unknown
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

    private static OpenCodeSessionCapabilities NormalizeImportedRouteCapabilities(OpenCodeSessionCapabilities capabilities)
    {
        return capabilities with
        {
            SupportsVisibleContextHistory = false,
            SupportsStagedContext = false,
            SupportsCompactionRecall = false,
            SupportsAuthoritativeWorkBoundaries = false,
            SupportsTaskProgress = false,
            VisibleContextHistoryRouteState = OpenCodeRuntimeRouteSupport.Unknown,
            StagedContextRouteState = OpenCodeRuntimeRouteSupport.Unknown,
            CompactionRecallRouteState = OpenCodeRuntimeRouteSupport.Unknown,
            AuthoritativeWorkBoundariesRouteState = OpenCodeRuntimeRouteSupport.Unknown,
            TaskProgressRouteState = OpenCodeRuntimeRouteSupport.Unknown,
            TodoItems = Array.Empty<OpenCodeTodoItem>(),
        };
    }

    private async Task CaptureRecoverableBoundaryAsync(CancellationToken cancellationToken)
    {
        if (!TryBuildStableSnapshotForCurrentState(State, out var snapshot))
        {
            return;
        }

        _lastRecoverableSnapshot = snapshot;
        await MaybeAutosaveAsync(snapshot, cancellationToken).ConfigureAwait(false);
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

    private OpenCodeMessage ParseMessage(JsonElement element)
    {
        return ParseMessageWithPartIds(element).Message;
    }

    private ParsedMessage ParseMessageWithPartIds(JsonElement element)
    {
        var info = element.GetProperty("info");
        var role = ParseRole(info.GetProperty("role").GetString());
        var defaultTextFormat = GetDefaultTextFormat(role);
        var parts = new List<OpenCodeMessagePart>();
        var partIds = new List<string>();
        var partIndex = 0;

        foreach (var part in element.GetProperty("parts").EnumerateArray())
        {
            var type = GetOptionalString(part, "type");
            if (string.Equals(type, "step-finish", StringComparison.Ordinal))
            {
                continue;
            }

            if (TryParseMessagePart(part, defaultTextFormat, out var messagePart))
            {
                parts.Add(messagePart);
                partIds.Add(GetOptionalString(part, "id") ?? partIndex.ToString(CultureInfo.InvariantCulture));
                partIndex++;
            }
        }

        return new ParsedMessage(ParseMessageInfo(info, new ReadOnlyCollection<OpenCodeMessagePart>(parts), element), partIds);
    }

    private OpenCodeMessage ParseMessageInfo(
        JsonElement info,
        IReadOnlyList<OpenCodeMessagePart> parts,
        JsonElement? fullMessage = null)
    {
        var role = ParseRole(info.GetProperty("role").GetString());
        var createdAt = ParseUnixTime(info.GetProperty("time").GetProperty("created").GetInt64());
        var model = ParseModel(info);
        var agent = info.TryGetProperty("agent", out var agentProperty) ? agentProperty.GetString() : null;
        var diagnostics = new List<OpenCodeDiagnosticItem>();

        if (fullMessage is { } message && message.TryGetProperty("parts", out var messageParts))
        {
            foreach (var part in messageParts.EnumerateArray())
            {
                if (string.Equals(GetOptionalString(part, "type"), "step-finish", StringComparison.Ordinal))
                {
                    AddDiagnostics(part, diagnostics);
                }
            }
        }

        var finishReason = GetOptionalString(info, "finish");
        if (!string.IsNullOrWhiteSpace(finishReason))
        {
            diagnostics.Add(new OpenCodeDiagnosticItem("finish", finishReason));
        }

        var actions = OpenCodeMessageActionAvailability.None;
        if (parts.OfType<OpenCodeTextMessagePart>().Any() || parts.OfType<OpenCodeReasoningMessagePart>().Any())
        {
            actions |= OpenCodeMessageActionAvailability.Copy;
        }

        if (parts.OfType<OpenCodeFileMessagePart>().Any())
        {
            actions |= OpenCodeMessageActionAvailability.OpenExternal;
        }

        if (role == OpenCodeMessageRole.User)
        {
            actions |= OpenCodeMessageActionAvailability.Retry;
        }

        return new OpenCodeMessage(
            info.GetProperty("id").GetString() ?? string.Empty,
            role,
            createdAt,
            parts,
            new OpenCodeMessageMetadata(model, agent)
            {
                ParentMessageId = GetOptionalString(info, "parentID") ?? GetOptionalString(info, "parentId"),
                FinishReason = finishReason,
                IsSummaryMessage = GetOptionalBoolean(info, "summary") ?? false,
            },
            new ReadOnlyCollection<OpenCodeDiagnosticItem>(diagnostics),
            actions);
    }

    private static bool TryParseLivePartIdentity(JsonElement part, out string partId, out string messageId)
    {
        partId = GetOptionalString(part, "id") ?? string.Empty;
        messageId = GetOptionalString(part, "messageID") ?? string.Empty;
        return !string.IsNullOrWhiteSpace(partId) && !string.IsNullOrWhiteSpace(messageId);
    }

    private static bool TryParseMessagePart(JsonElement part, OpenCodeTextFormat defaultTextFormat, out OpenCodeMessagePart messagePart)
    {
        messagePart = null!;
        var type = GetOptionalString(part, "type");
        switch (type)
        {
            case "text":
                messagePart = new OpenCodeTextMessagePart(
                    GetOptionalString(part, "text") ?? string.Empty,
                    ParseTextFormat(part, defaultTextFormat))
                {
                    IsSynthetic = GetOptionalBoolean(part, "synthetic") ?? false,
                    Metadata = ParseTextPartMetadata(part),
                };
                return true;
            case "reasoning":
                messagePart = new OpenCodeReasoningMessagePart(
                    GetOptionalString(part, "text") ?? string.Empty,
                    ParseTextFormat(part, OpenCodeTextFormat.PlainText));
                return true;
            case "compaction":
                messagePart = new OpenCodeCompactionMessagePart(
                    part.TryGetProperty("auto", out var auto) && auto.ValueKind == JsonValueKind.True,
                    part.TryGetProperty("overflow", out var overflow) && overflow.ValueKind == JsonValueKind.True)
                {
                    MarkerId = GetOptionalString(part, "id") ?? GetOptionalString(part, "markerID") ?? GetOptionalString(part, "markerId"),
                    TailStartMessageId = GetOptionalString(part, "tail_start_id") ?? GetOptionalString(part, "tailStartID") ?? GetOptionalString(part, "tailStartId"),
                };
                return true;
            case "file":
                messagePart = new OpenCodeFileMessagePart(
                    GetOptionalString(part, "url") ?? string.Empty,
                    GetOptionalString(part, "mime") ?? string.Empty,
                    GetOptionalString(part, "filename"));
                return true;
            case "tool":
                messagePart = ParseToolPart(part);
                return true;
            case "subtask":
                if (ParseSessionReference(part, null, null, GetOptionalString(part, "callID")) is { } childReference)
                {
                    messagePart = new OpenCodeChildSessionMessagePart(childReference);
                    return true;
                }

                messagePart = new OpenCodeTextMessagePart(GetOptionalString(part, "description") ?? string.Empty);
                return true;
            default:
                return false;
        }
    }

    private static OpenCodeTextFormat GetDefaultTextFormat(OpenCodeMessageRole role)
    {
        return role == OpenCodeMessageRole.Assistant ? OpenCodeTextFormat.Markdown : OpenCodeTextFormat.PlainText;
    }

    private static OpenCodeTextFormat ParseTextFormat(JsonElement part, OpenCodeTextFormat defaultFormat)
    {
        if (part.TryGetProperty("format", out var format) && format.ValueKind == JsonValueKind.String)
        {
            var value = format.GetString();
            if (string.Equals(value, "markdown", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "md", StringComparison.OrdinalIgnoreCase))
            {
                return OpenCodeTextFormat.Markdown;
            }

            if (string.Equals(value, "text", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "plain", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "plaintext", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "text/plain", StringComparison.OrdinalIgnoreCase))
            {
                return OpenCodeTextFormat.PlainText;
            }
        }

        if (part.TryGetProperty("markdown", out var markdown)
            && markdown.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            return markdown.GetBoolean() ? OpenCodeTextFormat.Markdown : OpenCodeTextFormat.PlainText;
        }

        return defaultFormat;
    }

    private static IReadOnlyDictionary<string, string> ParseTextPartMetadata(JsonElement part)
    {
        if (!part.TryGetProperty("metadata", out var metadata) || metadata.ValueKind != JsonValueKind.Object)
        {
            return new Dictionary<string, string>();
        }

        var safeMetadata = new Dictionary<string, string>(StringComparer.Ordinal);
        AddSafeMetadataValue(metadata, safeMetadata, "compaction_continue");
        AddSafeMetadataValue(metadata, safeMetadata, "compaction_replay");
        AddSafeMetadataValue(metadata, safeMetadata, "compaction_replay_source_message_id");
        AddSafeMetadataValue(metadata, safeMetadata, "source_message_id");
        AddSafeMetadataValue(metadata, safeMetadata, "source");
        AddSafeMetadataValue(metadata, safeMetadata, "label");
        return safeMetadata;
    }

    private static void AddSafeMetadataValue(JsonElement metadata, IDictionary<string, string> target, string key)
    {
        if (!metadata.TryGetProperty(key, out var value))
        {
            return;
        }

        switch (value.ValueKind)
        {
            case JsonValueKind.True:
                target[key] = "true";
                break;
            case JsonValueKind.False:
                target[key] = "false";
                break;
            case JsonValueKind.String:
                var text = value.GetString();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    target[key] = text;
                }

                break;
        }
    }

    private static OpenCodeToolMessagePart ParseToolPart(JsonElement part)
    {
        var state = part.GetProperty("state");
        var status = state.GetProperty("status").GetString();
        var mappedStatus = status switch
        {
            "pending" => OpenCodeToolStatus.Pending,
            "running" => OpenCodeToolStatus.Running,
            "completed" => OpenCodeToolStatus.Completed,
            "error" => OpenCodeToolStatus.Error,
            _ => OpenCodeToolStatus.Pending,
        };

        var title = state.TryGetProperty("title", out var titleProperty) ? titleProperty.GetString() : null;
        var summary = state.TryGetProperty("output", out var output) ? output.GetString() : null;
        var errorText = state.TryGetProperty("error", out var error) ? error.GetString() : null;
        var input = TryReadToolDetail(part, state, "input")
                    ?? TryReadToolDetail(part, state, "arguments")
                    ?? TryReadToolDetail(part, state, "args")
                    ?? TryReadToolDetail(part, state, "params")
                    ?? TryReadToolDetail(part, state, "parameters");
        var details = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        AddToolDetail(details, part, state, "description");
        AddToolDetail(details, part, state, "metadata");
        AddToolDetail(details, part, state, "time");

        return new OpenCodeToolMessagePart(
            part.GetProperty("callID").GetString() ?? string.Empty,
            part.GetProperty("tool").GetString() ?? string.Empty,
            mappedStatus,
            title,
            summary,
            errorText)
        {
            Input = input,
            Details = new ReadOnlyDictionary<string, string>(details),
        };
    }

    private static void AddToolDetail(Dictionary<string, string> details, JsonElement part, JsonElement state, string propertyName)
    {
        var value = TryReadToolDetail(part, state, propertyName);
        if (!string.IsNullOrWhiteSpace(value))
        {
            details[propertyName] = value;
        }
    }

    private static string? TryReadToolDetail(JsonElement part, JsonElement state, string propertyName)
    {
        if (part.TryGetProperty(propertyName, out var partValue))
        {
            return FormatToolDetail(partValue);
        }

        return state.TryGetProperty(propertyName, out var stateValue)
            ? FormatToolDetail(stateValue)
            : null;
    }

    private static string? FormatToolDetail(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            JsonValueKind.String => value.GetString(),
            _ => JsonSerializer.Serialize(value, SnapshotJsonOptions),
        };
    }

    private static OpenCodeMessageRole ParseRole(string? role)
    {
        return role?.ToLowerInvariant() switch
        {
            "assistant" => OpenCodeMessageRole.Assistant,
            "system" => OpenCodeMessageRole.System,
            "tool" => OpenCodeMessageRole.Tool,
            _ => OpenCodeMessageRole.User,
        };
    }

    private static OpenCodeModelSelection? ParseModel(JsonElement info)
    {
        if (info.TryGetProperty("model", out var userModel) && userModel.ValueKind == JsonValueKind.Object)
        {
            return new OpenCodeModelSelection(
                userModel.GetProperty("providerID").GetString() ?? string.Empty,
                userModel.GetProperty("modelID").GetString() ?? string.Empty,
                GetOptionalString(userModel, "variant") ?? GetOptionalString(info, "variant"));
        }

        if (info.TryGetProperty("providerID", out var providerId)
            && info.TryGetProperty("modelID", out var modelId))
        {
            return new OpenCodeModelSelection(
                providerId.GetString() ?? string.Empty,
                modelId.GetString() ?? string.Empty,
                GetOptionalString(info, "variant"));
        }

        return null;
    }

    private static DateTimeOffset ParseUnixTime(long value)
    {
        return DateTimeOffset.FromUnixTimeMilliseconds(value);
    }

    private static IReadOnlyList<OpenCodeToolActivity> ExtractToolActivities(IEnumerable<OpenCodeMessage> messages)
    {
        var activities = messages
            .SelectMany(message => message.Parts.OfType<OpenCodeToolMessagePart>().Select(part => new OpenCodeToolActivity(
                part.CallId,
                part.ToolName,
                part.Status,
                part.Title,
                part.Summary ?? part.ErrorText,
                message.CreatedAt)))
            .OrderByDescending(activity => activity.Timestamp)
            .ToList();

        return new ReadOnlyCollection<OpenCodeToolActivity>(activities);
    }

    private static void AddDiagnostics(JsonElement part, ICollection<OpenCodeDiagnosticItem> diagnostics)
    {
        if (part.TryGetProperty("cost", out var cost))
        {
            diagnostics.Add(new OpenCodeDiagnosticItem("cost", cost.ToString()));
        }

        if (!part.TryGetProperty("tokens", out var tokens))
        {
            return;
        }

        foreach (var property in tokens.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.Object)
            {
                foreach (var nested in property.Value.EnumerateObject())
                {
                    diagnostics.Add(new OpenCodeDiagnosticItem($"{property.Name}.{nested.Name}", nested.Value.ToString()));
                }

                continue;
            }

            diagnostics.Add(new OpenCodeDiagnosticItem(property.Name, property.Value.ToString()));
        }
    }

    private async Task RecoverFromCommandFailureAsync(
        Exception exception,
        OpenCodeSessionChangeKind refreshKind,
        CancellationToken cancellationToken)
    {
        LastError = exception.Message;
        NotifyChanged(OpenCodeSessionChangeKind.Error);

        try
        {
            await RefreshAllAsync(refreshKind | OpenCodeSessionChangeKind.Error, _disposeCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (_disposeCts.IsCancellationRequested || cancellationToken.IsCancellationRequested)
        {
        }
    }

    private async Task SendAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        using var response = await _httpClient!.SendAsync(request, cancellationToken).ConfigureAwait(false);
        await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> SendOptionalAsync(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        using var response = await _httpClient!.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }

        await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private async Task<JsonDocument> SendAndReadDocumentAsync(
        HttpMethod method,
        string path,
        object? body,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        using var response = await _httpClient!.SendAsync(request, cancellationToken).ConfigureAwait(false);
        await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private async Task<JsonDocument?> SendAndReadOptionalDocumentAsync(
        HttpMethod method,
        string path,
        object? body,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        using var response = await _httpClient!.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        await EnsureSuccessAsync(response, cancellationToken).ConfigureAwait(false);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        throw new InvalidOperationException(
            string.Format(
                CultureInfo.InvariantCulture,
                "OpenCode request failed with status {0}: {1}",
                (int)response.StatusCode,
                body));
    }

    private static string NormalizeWorkspacePath(string path)
    {
        return Path.GetFullPath(path)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static bool PathsEqual(string left, string right)
    {
        return string.Equals(
            NormalizeWorkspacePath(left),
            NormalizeWorkspacePath(right),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    private void RecordDiagnosticEvent(
        string kind,
        string? eventType,
        bool? sessionMatched,
        string action,
        string? messageId,
        string? partId,
        string? queuedRefreshKind,
        string? rawPayload)
    {
        var entry = new OpenCodeRuntimeDiagnosticEvent(
            Interlocked.Increment(ref _diagnosticSequence),
            DateTimeOffset.UtcNow,
            kind,
            eventType,
            sessionMatched,
            action,
            messageId,
            partId,
            queuedRefreshKind,
            Truncate(rawPayload, MaxStoredRawPayloadChars));
        lock (_diagnosticSync)
        {
            _diagnosticEvents.Enqueue(entry);
            while (_diagnosticEvents.Count > MaxDiagnosticEvents)
            {
                _diagnosticEvents.Dequeue();
            }
        }
    }

    private void RecordDiagnosticRefresh(
        string phase,
        OpenCodeSessionChangeKind requestedKind,
        int messagesBefore,
        int messagesAfter,
        int workBoundariesBefore,
        int workBoundariesAfter,
        string? turnsRouteState,
        string? error)
    {
        var entry = new OpenCodeRuntimeDiagnosticRefresh(
            Interlocked.Increment(ref _diagnosticSequence),
            DateTimeOffset.UtcNow,
            phase,
            requestedKind.ToString(),
            messagesBefore,
            messagesAfter,
            workBoundariesBefore,
            workBoundariesAfter,
            turnsRouteState,
            error);
        lock (_diagnosticSync)
        {
            _diagnosticRefreshes.Enqueue(entry);
            while (_diagnosticRefreshes.Count > MaxDiagnosticRefreshes)
            {
                _diagnosticRefreshes.Dequeue();
            }
        }
    }

    private string GetAuthoritativeWorkBoundaryRouteState()
    {
        return _routeSupport.AuthoritativeWorkBoundary switch
        {
            OpenCodeRuntimeRouteSupport.Supported => "supported",
            OpenCodeRuntimeRouteSupport.Unsupported => "unsupported",
            _ => "unknown",
        };
    }

    private static string? GetDiagnosticMessageId(JsonElement properties)
    {
        if (properties.TryGetProperty("messageID", out var direct) && direct.ValueKind == JsonValueKind.String)
        {
            return direct.GetString();
        }

        if (properties.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.Object)
        {
            var id = GetOptionalString(message, "id") ?? GetOptionalString(message, "messageID");
            if (!string.IsNullOrWhiteSpace(id))
            {
                return id;
            }
        }

        return properties.TryGetProperty("info", out var info) && info.ValueKind == JsonValueKind.Object
            ? GetOptionalString(info, "id") ?? GetOptionalString(info, "messageID")
            : null;
    }

    private static string? GetDiagnosticPartId(JsonElement properties)
    {
        if (properties.TryGetProperty("partID", out var direct) && direct.ValueKind == JsonValueKind.String)
        {
            return direct.GetString();
        }

        if (properties.TryGetProperty("part", out var part) && part.ValueKind == JsonValueKind.Object)
        {
            var id = GetOptionalString(part, "id") ?? GetOptionalString(part, "partID");
            if (!string.IsNullOrWhiteSpace(id))
            {
                return id;
            }
        }

        return properties.TryGetProperty("info", out var info) && info.ValueKind == JsonValueKind.Object
            ? GetOptionalString(info, "partID")
            : null;
    }

    private static string? Truncate(string? value, int maxChars)
    {
        if (string.IsNullOrEmpty(value) || maxChars <= 0)
        {
            return null;
        }

        return value.Length <= maxChars ? value : value[..maxChars];
    }

    private void NotifyChanged(OpenCodeSessionChangeKind kind)
    {
        Changed?.Invoke(this, new OpenCodeSessionChangedEventArgs(kind));
    }

    private void SetState(OpenCodeSessionState state, string statusText)
    {
        State = state;
        StatusText = statusText;
    }

    private void EnsureInitialized()
    {
        EnsureActiveSession();
    }

    private void EnsureRuntimeInitialized()
    {
        if (_httpClient is null)
        {
            throw new InvalidOperationException("The OpenCode runtime has not been initialized.");
        }
    }

    private void EnsureActiveSession()
    {
        EnsureRuntimeInitialized();
        if (!HasActiveSession)
        {
            throw new InvalidOperationException("No active OpenCode session has been created yet.");
        }
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    private sealed record LiveMessageSnapshot(
        IReadOnlyList<OpenCodeMessage> Messages,
        Dictionary<string, List<string>> PartIdsByMessageId);

    private sealed record ParsedMessage(OpenCodeMessage Message, IReadOnlyList<string> PartIds);

    private sealed record StagedContextMeasurement(long ByteCount, long EstimatedTokenCount);

    private sealed record UpstreamSessionInfo(string Id, string? Title, Uri? ShareUri, string? RevertMessageId);

    private readonly record struct UpstreamSessionStatus(string Type, int? RetryAttempt = null, string? RetryMessage = null);
}

internal static class ReadOnlyCollectionExtensions
{
    public static ReadOnlyCollection<T> ToReadOnly<T>(this IEnumerable<T> items)
    {
        return new ReadOnlyCollection<T>(items.ToList());
    }
}
