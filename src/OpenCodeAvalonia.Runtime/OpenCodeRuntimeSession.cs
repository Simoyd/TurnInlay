using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using OpenCodeAvalonia.Core;

namespace OpenCodeAvalonia.Runtime;

[EditorBrowsable(EditorBrowsableState.Advanced)]
public sealed partial class OpenCodeRuntimeSession : IOpenCodeSession,
    IOpenCodePromptSubmissionSession,
    IOpenCodeActiveRunPromptSession,
    IOpenCodeStagedContextSession,
    IOpenCodeStagedContextStatusSession,
    IOpenCodeVisibleContextSession,
    IOpenCodeSnapshotSession,
    IOpenCodeAgentSession,
    IOpenCodeCommandSession,
    IOpenCodeShellCommandSession,
    IOpenCodeFileMentionSession,
    IOpenCodeConversationLifecycleSession,
    IOpenCodeSessionCatalogSession,
    IOpenCodeChildTaskLifecycleSession,
    IOpenCodeChildTaskActivitySession,
    IOpenCodeTranscriptWindowSession,
    IOpenCodeRuntimeActionSession,
    IOpenCodeTaskProgressSession,
    IOpenCodeTranscriptWorkBoundarySession,
    IOpenCodeApprovalHistorySession,
    IOpenCodeRoutedPendingInteractionSession
{
    private static readonly Regex DefaultSessionTitlePattern = new(
        "^(New session|Child session) - \\d{4}-\\d{2}-\\d{2}T\\d{2}:\\d{2}:\\d{2}\\.\\d{3}Z$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly TimeSpan EventReconnectDelay = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan AdvancedPollingDelay = TimeSpan.FromMilliseconds(750);
    private static readonly TimeSpan AdvancedPollingMaxDelay = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan RefreshDebounceDelay = TimeSpan.FromMilliseconds(75);
    private static readonly TimeSpan StreamingDeltaNotifyInterval = TimeSpan.FromMilliseconds(50);
    private const int StreamingDeltaNotifyCharacterThreshold = 12;
    private const string PendingCompactionSummaryText = "Compacted";
    private const string UpstreamIdentifierAlphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
    private const int UpstreamIdentifierRandomLength = 14;
    private static readonly UpstreamSessionStatus IdleStatus = new("idle");
    private const int MaxDiagnosticEvents = 500;
    private const int MaxDiagnosticRefreshes = 300;
    private const int MaxTaskMetadataTransitions = 500;
    private const int MaxStoredRawPayloadChars = 4000;
    private const int MaxRuntimeOwnedErrorTextChars = 2000;
    private const int RuntimeTerminalPromptRowsSchemaVersion = 1;
    private const int ApprovalHistorySchemaVersion = 1;
    private const int MaxRuntimeTerminalPromptRowsPerSession = 128;
    private const int MaxApprovalHistoryPatterns = 32;
    private const int MaxApprovalHistoryTextChars = 1000;
    private const string ActiveSessionDeletedError = "The active OpenCode session was deleted. Retained transcript state remains inspectable, but this Runtime cannot recreate the deleted session.";
    private const string RuntimeTerminalPromptMetadataSourceKey = "source";
    private const string RuntimeTerminalPromptErrorSource = "opencodeavalonia_runtime_prompt_error";
    private const string RuntimeTerminalPromptInterruptedSource = "opencodeavalonia_runtime_prompt_interrupted";
    private const string RuntimeTerminalPromptMessageIdMetadataKey = "prompt_message_id";
    private static readonly JsonSerializerOptions SnapshotJsonOptions = new(JsonSerializerDefaults.Web)
    {
        MaxDepth = 64,
        WriteIndented = true,
    };
    private static readonly object UpstreamMessageIdSync = new();
    private static long _lastUpstreamMessageIdTimestamp;
    private static int _lastUpstreamMessageIdCounter;
    private static readonly ConcurrentDictionary<string, OpenCodeSlowLaneLimiter> DirectEndpointSlowLaneLimiters = new(StringComparer.Ordinal);
    private static readonly OpenCodeSlowLaneLimiter DirectFallbackSlowLaneLimiter = new();

    private readonly OpenCodeRuntimeConfiguration _configuration;
    private readonly string _normalizedWorkspacePath;
    private readonly string _requestWorkspacePath;
    private readonly bool _usesExplicitServerWorkspacePath;
    private readonly OpenCodeRuntimeAcquisitionKind _acquisitionKind;
    private readonly OpenCodeRuntimeExecutionTarget _executionTarget;
    private readonly string? _storageRoot;
    private readonly OpenCodePersistenceOptions _persistenceOptions;
    private readonly IOpenCodeSidecarLeaseProvider _sidecarLeaseProvider;
    private readonly Func<Uri, HttpClient>? _httpClientFactory;
    private readonly TimeProvider _timeProvider;
    private readonly OpenCodeWorkspaceIdentityComparer _workspaceIdentityComparer;
    private readonly object _observerRegistrationSync = new();
    private readonly List<ObserverRegistration<OpenCodeSessionChangedEventArgs>> _changedObservers = [];
    private readonly List<ObserverRegistration<OpenCodeSessionCatalogInvalidatedEventArgs>> _catalogObservers = [];
    private readonly CancellationTokenSource _disposeCts = new();
    private readonly CancellationTokenSource _mutationAdmissionCts = new();
    private readonly SemaphoreSlim _sessionLifecycleLock = new(1, 1);
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private readonly SemaphoreSlim _transcriptWindowOperationLock = new(1, 1);
    private readonly SemaphoreSlim _stagedContextOperationLock = new(1, 1);
    private readonly SemaphoreSlim _sessionMutationLock = new(1, 1);
    private readonly SemaphoreSlim _eventApplicationLock = new(1, 1);
    private readonly SemaphoreSlim _terminalBoundaryLock = new(1, 1);
    // Serializes live transcript/session refresh merge state shared by refresh, SSE handlers, and submit rollback.
    // Callers must release it before raising Changed; route-state updates under this lock suppress direct notification.
    private readonly SemaphoreSlim _stateLock = new(1, 1);
    private readonly object _pollingSync = new();
    private readonly object _eventLoopSync = new();
    private readonly object _globalConnectionBaselineSync = new();
    private readonly object _refreshSync = new();
    private readonly object _operatorSafetySync = new();
    private readonly object _eventPersistenceSync = new();
    private readonly object _terminalSubscriptionDisposalSync = new();
    private readonly object _terminalTransitionSync = new();
    private readonly object _notificationSuppressionSync = new();
    private readonly object _streamingDeltaFlushSync = new();
    private readonly object _stagedContextSync = new();
    private readonly object _diagnosticSync = new();
    private readonly object _approvalHistorySync = new();
    private readonly SemaphoreSlim _approvalHistoryOperationLock = new(1, 1);
    private readonly TaskCompletionSource _disposeCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Queue<OpenCodeRuntimeDiagnosticEvent> _diagnosticEvents = new();
    private readonly Queue<OpenCodeRuntimeDiagnosticRefresh> _diagnosticRefreshes = new();
    private readonly Queue<OpenCodeRuntimeDiagnosticRefreshSummary> _diagnosticRefreshSummaryHistory = new();
    private readonly Queue<OpenCodeRuntimePermissionRouteDiagnostic> _permissionRouteDiagnostics = new();
    private readonly Queue<OpenCodeRuntimeTaskMetadataTransition> _taskMetadataTransitions = new();
    private readonly Dictionary<string, StagedContextMeasurement> _stagedContexts = new(StringComparer.Ordinal);
    private bool _stagedContextOutcomeUnknown;
    private string? _stagedPendingPromptMessageId;
    private string? _stagedNormalAssistantCandidateId;
    private bool _stagedNormalAssistantDisqualified;
    private RuntimeTerminalPhase _terminalPhase;
    private string? _terminalPromptMessageId;
    private string? _terminalAssistantMessageId;
    private HttpClient? _httpClient;
    private OpenCodeSidecarLease? _serverLease;
    private OpenCodeSidecarConnectionCredentials? _sidecarCredentials;
    private Task? _eventLoopTask;
    private Task? _catalogGlobalEventTask;
    private CancellationTokenSource? _eventLoopCts;
    private OpenCodeGlobalEventSubscription? _globalEventSubscription;
    private OpenCodeGlobalEventSubscription? _catalogGlobalEventSubscription;
    private OpenCodeGlobalEventHub? _diagnosticGlobalEventHub;
    private Action<OpenCodeGlobalEventHubDiagnosticEvent>? _diagnosticGlobalEventHubHandler;
    private CancellationTokenSource? _catalogGlobalEventCts;
    private long _globalConnectionBaselineEventLoopGeneration;
    private long _globalConnectionBaselineEpoch;
    private long _initializedGlobalConnectionBaselineEventLoopGeneration;
    private Task _globalConnectionBaselineTask = Task.CompletedTask;
    private string? _eventLoopSessionId;
    private long _eventLoopGeneration;
    private long _catalogGlobalEventGeneration;
    private bool _eventStreamUseUnfiltered;
    private Task? _pollingTask;
    private Task? _refreshTask;
    private Task _operatorSafetyTask = Task.CompletedTask;
    private Task _eventPersistenceTask = Task.CompletedTask;
    private Task _terminalSubscriptionDisposalTask = Task.CompletedTask;
    private Task _terminalTransitionTask = Task.CompletedTask;
    private bool _eventPersistenceClosed;
    private bool _terminalSubscriptionDisposalClosed;
    private int _operatorSafetyQueued;
    private CancellationTokenSource? _streamingDeltaFlushCts;
    private Task? _streamingDeltaFlushTask;
    private int _refreshQueued;
    private OpenCodeSessionChangeKind _queuedRefreshKind = OpenCodeSessionChangeKind.None;
    private RuntimeRefreshPlan _queuedRefreshPlan = RuntimeRefreshPlan.None;
    private DateTimeOffset _advancedPollingKeepAliveUntilUtc = DateTimeOffset.MinValue;
    private bool _disposed;
    private bool _upstreamBusy;
    private int? _retryAttempt;
    private string? _retryMessage;
    private string? _latestSubmittedPromptMessageId;
    private string? _cancelledPromptMessageId;
    private bool _classifyIdleUnfinishedLatestUserTurnAsInterrupted;
    private IReadOnlyList<RuntimeTerminalPromptRowRecord> _runtimeTerminalPromptRowsToRestore = Array.Empty<RuntimeTerminalPromptRowRecord>();
    private OpenCodeModelSelection? _preferredModel;
    private bool _hasExplicitPreferredModel;
    private string? _preferredAgent;
    private bool _hasExplicitPreferredAgent;
    private IReadOnlyList<OpenCodeMessage> _liveMessages = Array.Empty<OpenCodeMessage>();
    private IReadOnlyList<OpenCodeMessage> _localPresentationMessages = Array.Empty<OpenCodeMessage>();
    private Dictionary<string, List<string>> _livePartIdsByMessageId = new(StringComparer.Ordinal);
    private readonly HashSet<string> _pendingLiveMessageIds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _pendingLivePartIdsByMessageId = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _completedLiveStreamingPartIdsByMessageId = new(StringComparer.Ordinal);
    private readonly HashSet<string> _optimisticRollbackMessageIds = new(StringComparer.Ordinal);
    private readonly HashSet<string> _activePendingSubmittedPromptPreexistingMessageIds = new(StringComparer.Ordinal);
    private SubmittedPromptTurnState? _activeSubmittedPromptTurn;
    private long _submittedPromptGeneration;
    private string? _activePendingSubmittedPromptProvisionalMessageId;
    private readonly Dictionary<int, string> _activePendingSubmittedPromptProvisionalPartIdsByIndex = [];
    private readonly Dictionary<string, long> _removedLiveMessageRevisions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Dictionary<string, long>> _removedLivePartRevisionsByMessageId = new(StringComparer.Ordinal);
    private OpenCodeApprovalRequest? _livePendingApproval;
    private OpenCodeQuestionRequest? _livePendingQuestion;
    private IReadOnlyList<OpenCodeApprovalRequest> _liveRoutedChildPendingApprovals = Array.Empty<OpenCodeApprovalRequest>();
    private IReadOnlyList<OpenCodeQuestionRequest> _liveRoutedChildPendingQuestions = Array.Empty<OpenCodeQuestionRequest>();
    private IReadOnlyList<RuntimeRoutedPendingInteraction> _liveRoutedChildPendingInteractionOrder = Array.Empty<RuntimeRoutedPendingInteraction>();
    private readonly Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary> _retainedChildTaskActivitySummaries = [];
    private readonly Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary> _retryChildTaskActivitySummaries = [];
    private readonly Dictionary<OpenCodeSessionBoundTaskKey, ChildTaskObservedActivityState> _observedChildTaskActivity = [];
    private const int PendingChildTaskActivityMaxChildren = 64;
    private const int PendingChildTaskActivityMaxParts = 64;
    private const int PendingChildTaskActivityMaxIdentityLength = 512;
    private static readonly TimeSpan PendingChildTaskActivityLifetime = TimeSpan.FromSeconds(10);
    private readonly Dictionary<string, PendingChildTaskActivityState> _pendingChildTaskActivity = new(StringComparer.Ordinal);
    private long _childTaskActivityGeneration;
    private readonly object _pendingChildTaskActivityTimerSync = new();
    private ITimer? _pendingChildTaskActivityTimer;
    private long _pendingChildTaskActivityTimerGeneration;
    private int _pendingChildTaskActivityTimerCallbacks;
    private TaskCompletionSource? _pendingChildTaskActivityTimerDrained;
    private OpenCodeApprovalRequest? _restoredPendingApproval;
    private OpenCodeQuestionRequest? _restoredPendingQuestion;
    private IReadOnlyList<OpenCodeApprovalHistoryRecord> _approvalHistory = Array.Empty<OpenCodeApprovalHistoryRecord>();
    private OpenCodeSessionSnapshot? _lastRecoverableSnapshot;
    private string? _lastAutosaveFingerprint;
    private Uri? _shareUri;
    private string? _revertMessageId;
    private bool _hasImportedWorkBoundaryFacts;
    private OpenCodeRuntimeBootstrapFacts _runtimeBootstrapFacts = OpenCodeRuntimeBootstrapFacts.Empty;
    private readonly RuntimeRouteSupportEnvelope _routeSupport = new();
    private string? _lastStableWorkBoundaryRepairFingerprint;
    private int _pendingStreamingDeltaCharacters;
    private DateTimeOffset _lastStreamingDeltaNotificationUtc = DateTimeOffset.MinValue;
    private long _diagnosticSequence;
    private long _liveTranscriptRevision;
    private long _refreshGeneration;
    private long _sessionInfoRevision;
    private long _statusRevision;
    private long _todoRevision;
    private long _childrenRevision;
    private long _pollingRequestGeneration;
    private long _streamingDeltaFlushGeneration;
    private long _operatorStateRevision;
    private long _terminalFaultRefreshGeneration = -1;
    private Exception? _terminalRuntimeFailure;
    private long _terminalGeneration;
    private int _terminalBoundaryIntentCount;
    private int _notificationSuppressionCount;
    private OpenCodeSessionChangeKind _suppressedNotificationKind;
    private int _disposeStarted;
    private readonly object _interactionResponseSync = new();
    private readonly HashSet<InteractionResponseKey> _attemptedInteractionResponses = [];
    private readonly Dictionary<(string Kind, string SessionId, string RequestId), InteractionRevisionState> _interactionRequestRevisions = [];
    private long _interactionRequestRevisionSequence;
    private long _diagnosticRefreshSummarySequence;
    private long _diagnosticRefreshQueueSequence;
    private DateTimeOffset? _diagnosticRefreshQueuedAtUtc;
    private string _diagnosticQueuedRefreshSource = "unknown";
    private int _diagnosticQueuedRefreshCoalescedCount;
    private DateTimeOffset? _diagnosticLastRefreshCompletedAtUtc;
    private DateTimeOffset? _diagnosticLastSubmitStartedAtUtc;
    private OpenCodeRuntimeDiagnosticSidecarProvenance? _diagnosticSidecarProvenance;
    private string? _diagnosticActiveCorrelationLabel;
    private OpenCodeStreamingProtocolProbe? _diagnosticProtocolProbe;
    private DateTimeOffset _lastOptimisticMessageCreatedAtUtc = DateTimeOffset.MinValue;
    private DateTimeOffset _lastUsefulTranscriptEventUtc = DateTimeOffset.MinValue;
    private int _advancedPollingAttempt;

    [Flags]
    private enum RuntimeRefreshRoute
    {
        None = 0,
        SessionInfo = 1,
        Messages = 2,
        Status = 4,
        Approval = 8,
        Question = 16,
        Todo = 32,
        Children = 64,
        All = SessionInfo | Messages | Status | Approval | Question | Todo | Children,
    }

    private enum RuntimeRefreshPlanKind
    {
        None,
        LiveEventOnly,
        FastTranscriptRepair,
        TargetedStatus,
        TargetedSessionInfo,
        TargetedChildren,
        TargetedApprovalQuestion,
        ChildOperatorRepair,
        TaskProgress,
        SlowReconcile,
        RuntimeAction,
        FinalReconcile,
        FullReconcile,
        Coalesced,
    }

    private enum RuntimePromptTerminalKind
    {
        Error,
        Interrupted,
    }

    private enum RuntimeTerminalPhase
    {
        None,
        AdmittedNoBusy,
        RunningNoProcessor,
        PreProcessorErrorPending,
        ProcessorActive,
        ProcessorErrorPending,
        CleanupCommitted,
        Closed,
    }

    private enum RuntimeRoutedPendingKind
    {
        Approval,
        Question,
    }

    private readonly record struct RuntimeRoutedPendingInteraction(RuntimeRoutedPendingKind Kind, string SessionId, string RequestId);

    private readonly record struct CompletedTranscriptTurn(string StartMessageId, string FinalOutputMessageId);

    private readonly record struct RuntimeQueuedRefreshDiagnosticSnapshot(
        bool IsChildOperatorRepairQueued,
        string Source,
        RuntimeRefreshPlan Plan,
        int CoalescedCount);

    private sealed record PendingApprovalLoadResult(
        OpenCodeApprovalRequest? Active,
        IReadOnlyList<OpenCodeApprovalRequest> Requests);

    private sealed record PendingQuestionLoadResult(
        OpenCodeQuestionRequest? Active,
        IReadOnlyList<OpenCodeQuestionRequest> Requests);

    private enum RuntimeTerminalPromptAppendResult
    {
        Appended,
        NoEligiblePrompt,
        RequiredPromptMismatch,
        TerminalOutputExists,
        AlreadyExists,
    }

    private readonly record struct RuntimeRefreshPlan(
        RuntimeRefreshPlanKind Kind,
        RuntimeRefreshRoute Routes,
        bool SuppressRoutedChildApprovalReuse = false)
    {
        public static RuntimeRefreshPlan None => new(RuntimeRefreshPlanKind.None, RuntimeRefreshRoute.None);

        public RuntimeRefreshPlan Union(RuntimeRefreshPlan other)
        {
            if (Kind == RuntimeRefreshPlanKind.None)
            {
                return other;
            }

            if (other.Kind == RuntimeRefreshPlanKind.None)
            {
                return this;
            }

            var routes = Routes | other.Routes;
            var kind = Kind == other.Kind ? Kind : RuntimeRefreshPlanKind.Coalesced;
            return new RuntimeRefreshPlan(kind, routes, SuppressRoutedChildApprovalReuse || other.SuppressRoutedChildApprovalReuse);
        }
    }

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
        OpenCodePersistenceOptions? persistenceOptions = null,
        IOpenCodeSidecarLeaseProvider? sidecarLeaseProvider = null,
        Func<Uri, HttpClient>? httpClientFactory = null,
        OpenCodeWorkspaceIdentityComparer? workspaceIdentityComparer = null,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        if (string.IsNullOrWhiteSpace(configuration.WorkspacePath))
        {
            throw new ArgumentException("WorkspacePath is required.", nameof(configuration));
        }

        var acquisitionKind = ResolveAcquisitionKind(configuration);
        if (configuration.ServerEndpoint is null && !string.IsNullOrWhiteSpace(configuration.ServerWorkspacePath))
        {
            throw new ArgumentException(
                "ServerWorkspacePath is supported only with an external ServerEndpoint.",
                nameof(configuration));
        }

        var executionTarget = ResolveExecutionTarget(configuration, acquisitionKind);

        _configuration = configuration;
        _workspaceIdentityComparer = workspaceIdentityComparer ?? OpenCodeWorkspaceIdentityComparer.Default;
        _normalizedWorkspacePath = _workspaceIdentityComparer.NormalizePath(configuration.WorkspacePath);
        _acquisitionKind = acquisitionKind;
        _executionTarget = executionTarget;
        _usesExplicitServerWorkspacePath = (configuration.ServerEndpoint is not null
            && !string.IsNullOrWhiteSpace(configuration.ServerWorkspacePath))
            || acquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl;
        _requestWorkspacePath = _usesExplicitServerWorkspacePath
            ? NormalizeExternalServerWorkspacePath(acquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl
                ? executionTarget.WorkspacePath!
                : configuration.ServerWorkspacePath!)
            : _normalizedWorkspacePath;
        _storageRoot = string.IsNullOrWhiteSpace(storageRoot) ? null : storageRoot;
        _persistenceOptions = persistenceOptions ?? OpenCodePersistenceOptions.Disabled;
        _sidecarLeaseProvider = sidecarLeaseProvider ?? OpenCodeSharedSidecarLeaseManager.Shared;
        _httpClientFactory = httpClientFactory;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _httpClient = httpClient;
        _preferredModel = configuration.PreferredModel;
        _hasExplicitPreferredModel = _preferredModel is not null;
        _preferredAgent = string.IsNullOrWhiteSpace(configuration.PreferredAgent) ? null : configuration.PreferredAgent.Trim();
        _hasExplicitPreferredAgent = _preferredAgent is not null;
        StatusText = "Not started";
        Messages = Array.Empty<OpenCodeMessage>();
        TranscriptWindow = OpenCodeTranscriptWindow.Empty(string.Empty);
        ToolActivities = Array.Empty<OpenCodeToolActivity>();
        ChildTaskActivitySummaries = new ReadOnlyDictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>(
            new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>());
        TodoItems = Array.Empty<OpenCodeTodoItem>();
        WorkBoundaries = Array.Empty<OpenCodeTranscriptWorkBoundary>();
        Capabilities = OpenCodeSessionCapabilities.Empty;
    }

    private static string? ResolveSidecarEnvironmentRoot(string? storageRoot, OpenCodeRuntimeAcquisitionKind acquisitionKind)
    {
        if (acquisitionKind == OpenCodeRuntimeAcquisitionKind.ExternalEndpoint
            || acquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl
            || string.IsNullOrWhiteSpace(storageRoot))
        {
            return null;
        }

        var environmentRoot = ResolveVersionedEnvironmentRoot(storageRoot);
        return environmentRoot is null ? null : Path.Combine(environmentRoot, "sidecar-state");
    }

    private static OpenCodeManagedWslStateScope? ResolveManagedWslStateScope(string? storageRoot, OpenCodeRuntimeAcquisitionKind acquisitionKind)
    {
        if (acquisitionKind != OpenCodeRuntimeAcquisitionKind.ManagedWsl)
        {
            return null;
        }

        var environmentRoot = ResolveVersionedEnvironmentRoot(storageRoot)
            ?? throw new InvalidOperationException(
                "Managed WSL acquisition requires a versioned OpenCodeAvalonia environment storage root with environment-metadata.json so mutable sidecar state can be isolated under the WSL user's native Linux state directory.");
        var labelSource = TryReadEnvironmentInstallId(environmentRoot);
        if (string.IsNullOrWhiteSpace(labelSource))
        {
            labelSource = Path.GetFileName(environmentRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        }

        var label = CreateSafeManagedWslStateLabel(labelSource);
        return new OpenCodeManagedWslStateScope(label);
    }

    private static string? ResolveVersionedEnvironmentRoot(string? storageRoot)
    {
        if (string.IsNullOrWhiteSpace(storageRoot))
        {
            return null;
        }

        var storageDirectory = new DirectoryInfo(Path.GetFullPath(storageRoot));
        var environmentRoot = storageDirectory.Parent?.FullName;
        if (string.IsNullOrWhiteSpace(environmentRoot)
            || !File.Exists(Path.Combine(environmentRoot, "environment-metadata.json")))
        {
            return null;
        }

        return environmentRoot;
    }

    private static string? TryReadEnvironmentInstallId(string environmentRoot)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(environmentRoot, "environment-metadata.json")));
            if (document.RootElement.TryGetProperty("installId", out var installId)
                && installId.ValueKind == JsonValueKind.String)
            {
                return installId.GetString();
            }
        }
        catch
        {
        }

        return null;
    }

    private static string CreateSafeManagedWslStateLabel(string? value)
    {
        var source = string.IsNullOrWhiteSpace(value) ? "environment" : value.Trim();
        var builder = new StringBuilder(source.Length);
        var previousWasSeparator = false;
        foreach (var character in source)
        {
            if (char.IsAsciiLetterOrDigit(character) || character is '.' or '_' or '-')
            {
                builder.Append(char.ToLowerInvariant(character));
                previousWasSeparator = false;
                continue;
            }

            if (!previousWasSeparator)
            {
                builder.Append('-');
                previousWasSeparator = true;
            }
        }

        var label = builder.ToString().Trim('.', '-', '_');
        if (label.Length == 0 || label is "." or "..")
        {
            return "environment";
        }

        return label.Length <= 96 ? label : label[..96].Trim('.', '-', '_');
    }

    private static OpenCodeRuntimeAcquisitionKind ResolveAcquisitionKind(OpenCodeRuntimeConfiguration configuration)
    {
        if (configuration.ServerEndpoint is not null)
        {
            if (configuration.AcquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl)
            {
                throw new ArgumentException("Managed WSL acquisition must not specify ServerEndpoint; endpoint/auth/process details are runtime-owned.", nameof(configuration));
            }

            return OpenCodeRuntimeAcquisitionKind.ExternalEndpoint;
        }

        if (configuration.AcquisitionKind == OpenCodeRuntimeAcquisitionKind.ExternalEndpoint)
        {
            throw new ArgumentException("External endpoint acquisition requires ServerEndpoint.", nameof(configuration));
        }

        return configuration.AcquisitionKind;
    }

    private static OpenCodeRuntimeExecutionTarget ResolveExecutionTarget(
        OpenCodeRuntimeConfiguration configuration,
        OpenCodeRuntimeAcquisitionKind acquisitionKind)
    {
        if (acquisitionKind == OpenCodeRuntimeAcquisitionKind.ManagedWsl)
        {
            var target = configuration.ExecutionTarget;
            if (target?.Kind != OpenCodeRuntimeTargetKind.WslDistro)
            {
                throw new ArgumentException("Managed WSL acquisition requires a WSL distro execution target.", nameof(configuration));
            }

            var authority = target.Authority ?? string.Empty;
            if (!OpenCodeManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(authority))
            {
                throw new ArgumentException("Managed WSL acquisition requires an explicit WSL distro/authority matching exactly 'Ubuntu' or 'Ubuntu-' followed by ASCII letters, digits, dot, underscore, or hyphen.", nameof(configuration));
            }

            var workspacePath = NormalizeExternalServerWorkspacePath(target.WorkspacePath ?? string.Empty);
            if (!workspacePath.StartsWith("/", StringComparison.Ordinal))
            {
                throw new ArgumentException("Managed WSL acquisition requires an absolute Linux workspace path.", nameof(configuration));
            }

            return new OpenCodeRuntimeExecutionTarget(OpenCodeRuntimeTargetKind.WslDistro, authority, workspacePath);
        }

        if (configuration.ExecutionTarget is { Kind: OpenCodeRuntimeTargetKind.WslDistro } explicitTarget)
        {
            if (acquisitionKind != OpenCodeRuntimeAcquisitionKind.ExternalEndpoint)
            {
                throw new ArgumentException("WSL distro execution target requires managed WSL acquisition or an external ServerEndpoint.", nameof(configuration));
            }

            var authority = explicitTarget.Authority;
            if (authority is not null && !OpenCodeManagedWslWorkspaceInput.IsSupportedManagedUbuntuDistroName(authority))
            {
                throw new ArgumentException("WSL distro authority must match exactly 'Ubuntu' or 'Ubuntu-' followed by ASCII letters, digits, dot, underscore, or hyphen.", nameof(configuration));
            }
            var workspacePath = string.IsNullOrWhiteSpace(explicitTarget.WorkspacePath)
                ? configuration.ServerWorkspacePath
                : explicitTarget.WorkspacePath;
            return new OpenCodeRuntimeExecutionTarget(
                OpenCodeRuntimeTargetKind.WslDistro,
                authority,
                string.IsNullOrWhiteSpace(workspacePath) ? null : NormalizeExternalServerWorkspacePath(workspacePath));
        }

        return new OpenCodeRuntimeExecutionTarget(OpenCodeRuntimeTargetKind.CurrentProcess, null, null);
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

    public OpenCodeTranscriptWindow TranscriptWindow { get; private set; }

    public IReadOnlyList<OpenCodeToolActivity> ToolActivities { get; private set; }

    public IReadOnlyList<OpenCodeChildTaskLifecycle> ChildTaskLifecycles => GetChildTaskLifecycles();

    public IReadOnlyDictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary> ChildTaskActivitySummaries { get; private set; }

    public IReadOnlyList<OpenCodeTodoItem> TodoItems { get; private set; }

    public IReadOnlyList<OpenCodeTranscriptWorkBoundary> WorkBoundaries { get; private set; }

    public IReadOnlyList<OpenCodeApprovalHistoryRecord> ApprovalHistory
    {
        get
        {
            lock (_approvalHistorySync)
            {
                return _approvalHistory;
            }
        }
    }

    public OpenCodeApprovalRequest? PendingApproval { get; private set; }

    public OpenCodeQuestionRequest? PendingQuestion { get; private set; }

    public OpenCodeApprovalRequest? RoutedPendingApproval
    {
        get
        {
            var routed = ResolveFirstRoutedChildPendingInteraction();
            return routed?.Kind == RuntimeRoutedPendingKind.Approval
                ? _liveRoutedChildPendingApprovals.FirstOrDefault(request => RoutedPendingInteractionMatches(routed.Value, request))
                : null;
        }
    }

    public OpenCodeQuestionRequest? RoutedPendingQuestion
    {
        get
        {
            var routed = ResolveFirstRoutedChildPendingInteraction();
            return routed?.Kind == RuntimeRoutedPendingKind.Question
                ? _liveRoutedChildPendingQuestions.FirstOrDefault(request => RoutedPendingInteractionMatches(routed.Value, request))
                : null;
        }
    }

    public OpenCodeSessionCapabilities Capabilities { get; private set; }

    internal OpenCodeRuntimeBootstrapFacts RuntimeBootstrapFacts => _runtimeBootstrapFacts;

    internal OpenCodeRuntimeAcquisitionKind AcquisitionKind => _acquisitionKind;

    internal OpenCodeRuntimeExecutionTarget ExecutionTarget => _executionTarget;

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

    public event EventHandler<OpenCodeSessionChangedEventArgs>? Changed
    {
        add
        {
            if (value is null)
            {
                return;
            }

            lock (_observerRegistrationSync)
            {
                _changedObservers.Add(new ObserverRegistration<OpenCodeSessionChangedEventArgs>(
                    value,
                    new BoundedSemanticObserverLane<OpenCodeSessionChangedEventArgs>(
                        1,
                        static _ => "changed",
                        static (existing, next) => new OpenCodeSessionChangedEventArgs(existing.Kind | next.Kind),
                        args => value(this, args))));
            }
        }
        remove => RemoveObserver(_changedObservers, value);
    }

    public event EventHandler<OpenCodeSessionCatalogInvalidatedEventArgs>? SessionCatalogInvalidated
    {
        add
        {
            if (value is null)
            {
                return;
            }

            lock (_observerRegistrationSync)
            {
                _catalogObservers.Add(new ObserverRegistration<OpenCodeSessionCatalogInvalidatedEventArgs>(
                    value,
                    new BoundedSemanticObserverLane<OpenCodeSessionCatalogInvalidatedEventArgs>(
                        4,
                        static notification => notification.Kind.ToString(),
                        static (existing, next) => new OpenCodeSessionCatalogInvalidatedEventArgs(
                            next.Kind,
                            string.Equals(existing.SessionId, next.SessionId, StringComparison.Ordinal) ? next.SessionId : null),
                        args => value(this, args))));
            }
        }
        remove => RemoveObserver(_catalogObservers, value);
    }

    internal OpenCodeRuntimeDiagnosticSnapshot ExportDiagnosticSnapshot(
        int historyLimit = 200,
        bool includeRawPayload = false,
        int maxPayloadChars = 1000)
    {
        historyLimit = Math.Clamp(historyLimit, 0, 1000);
        maxPayloadChars = 0;
        lock (_diagnosticSync)
        {
            return new OpenCodeRuntimeDiagnosticSnapshot(
                SessionId,
                State,
                StatusText,
                DateTimeOffset.UtcNow,
                _diagnosticEvents
                    .TakeLast(historyLimit)
                    .Select(static entry => entry with { RawPayload = null })
                    .ToArray(),
                _diagnosticRefreshes
                    .TakeLast(historyLimit)
                    .ToArray());
        }
    }

    internal OpenCodeRuntimePermissionDebugProjection ExportPermissionDebugProjection(
        string targetRequestId,
        string targetSessionId,
        int historyLimit = 80)
    {
        historyLimit = Math.Clamp(historyLimit, 0, 300);
        var queuedRefreshSnapshot = CapturePermissionDebugQueuedRefreshSnapshot();
        lock (_diagnosticSync)
        {
            var relevantEvents = _diagnosticEvents
                .Where(static entry => entry.EventType is "permission.asked" or "permission.updated" or "permission.replied" or "question.asked" or "question.replied" or "question.rejected")
                .TakeLast(historyLimit)
                .ToArray();
            var refreshSummaries = _diagnosticRefreshSummaryHistory
                .Where(static refresh => refresh.SelectedRoutes.Contains("permission", StringComparison.Ordinal)
                    || string.Equals(refresh.Source, "sse-child-operator-event", StringComparison.Ordinal)
                    || string.Equals(refresh.RoutePlan, RuntimeRefreshPlanKind.ChildOperatorRepair.ToString(), StringComparison.Ordinal))
                .TakeLast(12)
                .Select(static refresh => new OpenCodeRuntimePermissionDebugRefreshProjection(
                    refresh.Source,
                    refresh.RoutePlan,
                    refresh.SelectedRoutes,
                    refresh.Status,
                    refresh.DurationMs,
                    refresh.Routes.FirstOrDefault(static route => string.Equals(route.Label, "permission", StringComparison.Ordinal))?.ItemCount))
                .ToArray();
            var routeDiagnostics = _permissionRouteDiagnostics.TakeLast(historyLimit).ToArray();
            var matchingRouteDiagnostics = routeDiagnostics
                .Where(route => ContainsPermissionRouteTarget(route.RequestTargets, targetRequestId, targetSessionId))
                .ToArray();
            var latestPermissionRoute = routeDiagnostics.LastOrDefault();
            var latestRelevantPermissionRoute = matchingRouteDiagnostics.LastOrDefault() ?? latestPermissionRoute;
            var latestPermissionRouteContainsTarget = latestPermissionRoute is null
                ? (bool?)null
                : ContainsPermissionRouteTarget(latestPermissionRoute.RequestTargets, targetRequestId, targetSessionId);
            var latestRoutedSelectedContainsTarget = latestPermissionRoute is null
                ? (bool?)null
                : ContainsPermissionRouteTarget(latestPermissionRoute.RoutedSelectedTargets, targetRequestId, targetSessionId);
            var targetPresenceCount = matchingRouteDiagnostics.Length;
            var targetSessionRequests = latestPermissionRoute?.RequestTargets
                .Where(target => string.Equals(target.SessionId, targetSessionId, StringComparison.Ordinal))
                .ToArray() ?? Array.Empty<OpenCodeRuntimePermissionRouteTarget>();
            var childOperatorEvents = relevantEvents
                .Where(static entry => string.Equals(entry.Kind, "sse", StringComparison.Ordinal)
                    && string.Equals(entry.Action, "received", StringComparison.Ordinal)
                    && entry.SessionMatched == false)
                .ToArray();
            var safeTaskProjection = CreatePermissionDebugSafeTaskProjection(targetSessionId);
            var childOperatorRepairProjection = CreatePermissionDebugChildOperatorRepairProjection(refreshSummaries, queuedRefreshSnapshot);

            return new OpenCodeRuntimePermissionDebugProjection(
                relevantEvents.Length,
                relevantEvents.LastOrDefault()?.EventType,
                relevantEvents.LastOrDefault()?.Action,
                childOperatorEvents.Length > 0,
                refreshSummaries.Any(static refresh => string.Equals(refresh.Source, "sse-child-operator-event", StringComparison.Ordinal)
                    && string.Equals(refresh.RoutePlan, RuntimeRefreshPlanKind.ChildOperatorRepair.ToString(), StringComparison.Ordinal)),
                relevantEvents.Any(static entry => string.Equals(entry.RouteMode, "managed-global-event", StringComparison.Ordinal)
                    && entry.DirectoryMatched == true
                    && entry.SessionMatched == false),
                routeDiagnostics.Length > 0,
                latestPermissionRouteContainsTarget,
                routeDiagnostics.Length == 0 ? null : targetPresenceCount,
                latestPermissionRoute?.RequestIds.Count,
                latestPermissionRoute?.RoutedSelectedTargets.Count,
                latestRoutedSelectedContainsTarget,
                latestRelevantPermissionRoute?.ApplyStatus,
                latestPermissionRoute is null ? null : targetSessionRequests.Length,
                CountIds(targetSessionRequests.Select(static target => target.RequestId), onlyDuplicates: false),
                CountIds(latestPermissionRoute?.RequestTargets.Select(static target => target.RequestId) ?? Array.Empty<string>(), onlyDuplicates: true),
                CountIds(latestPermissionRoute?.RequestTargets.Select(static target => target.SessionId) ?? Array.Empty<string>(), onlyDuplicates: true),
                safeTaskProjection,
                childOperatorRepairProjection,
                refreshSummaries);
        }
    }

    private OpenCodeRuntimePermissionDebugSafeTaskProjection CreatePermissionDebugSafeTaskProjection(string targetSessionId)
    {
        if (string.IsNullOrWhiteSpace(targetSessionId))
        {
            return new OpenCodeRuntimePermissionDebugSafeTaskProjection(null, 0, 0, 0, [new OpenCodeRuntimePermissionDebugIdCount("target-session-id-missing", 1)]);
        }

        var target = targetSessionId.Trim();
        var targetTasks = ExtractChildTaskLifecycles(_liveMessages, SessionId, Capabilities.ChildSessions)
            .Where(lifecycle => string.Equals(lifecycle.ChildSession.SessionId, target, StringComparison.Ordinal))
            .Select(lifecycle => new OpenCodeSessionBoundTask(
                new OpenCodeSessionBoundTaskKey(lifecycle.ParentSessionId, lifecycle.SourceMessageId, lifecycle.ToolCallId),
                lifecycle.ChildSession,
                lifecycle.Status,
                null,
                null,
                null,
                null,
                lifecycle.Timestamp)
            {
                Authority = lifecycle.Authority,
                OriginAgent = lifecycle.OriginAgent,
                OriginBackground = lifecycle.OriginBackground,
                InputClassification = lifecycle.InputClassification,
                ChildTurnMessageId = lifecycle.ChildTurnMessageId,
                InvocationActivityAuthorized = lifecycle.InvocationActivityAuthorized,
            })
            .ToArray();
        var safeCandidateCount = targetTasks.Count(task => IsSafeActiveChildTask(task));
        var selectedSafeTaskCount = GetSafeActiveChildTasksInOrder()
            .Count(task => string.Equals(task.ChildSession.SessionId, target, StringComparison.Ordinal));
        var reasons = new List<string>();
        if (targetTasks.Length == 0)
        {
            reasons.Add("no-safe-task");
        }

        foreach (var task in targetTasks)
        {
            if (!task.IsActive)
            {
                reasons.Add("inactive");
            }

            if (!task.CanNavigate)
            {
                reasons.Add(task.ChildSession.TaskOriginAmbiguous ? "ambiguous-task-origin" : "non-exact-task-origin");
            }

            if (task.IsFinished)
            {
                reasons.Add("terminal");
            }

            if (string.IsNullOrWhiteSpace(SessionId))
            {
                reasons.Add("parent-session-id-missing");
            }

            if (string.IsNullOrWhiteSpace(task.ChildSession.SessionId))
            {
                reasons.Add("child-session-id-missing");
            }
            else if (string.Equals(task.ChildSession.SessionId, SessionId, StringComparison.Ordinal))
            {
                reasons.Add("self-session");
            }

            if (!string.Equals(task.ParentSessionId, SessionId, StringComparison.Ordinal)
                || !string.Equals(task.ChildSession.ParentSessionId, SessionId, StringComparison.Ordinal))
            {
                reasons.Add("cross-parent");
            }

            if (!string.Equals(task.ChildSession.SourceMessageId, task.SourceMessageId, StringComparison.Ordinal)
                || !string.Equals(task.ChildSession.SourceToolCallId, task.ToolCallId, StringComparison.Ordinal))
            {
                reasons.Add("source-mismatch");
            }
        }

        if (targetTasks.GroupBy(static task => task.TaskKey).Any(static group => group.Count() > 1))
        {
            reasons.Add("ambiguous-task-key");
        }

        if (safeCandidateCount > 1 && selectedSafeTaskCount == 0)
        {
            reasons.Add("duplicate-child-session");
        }

        if (selectedSafeTaskCount == 0 && reasons.Count == 0)
        {
            reasons.Add("no-safe-task");
        }

        return new OpenCodeRuntimePermissionDebugSafeTaskProjection(
            target,
            targetTasks.Length,
            safeCandidateCount,
            selectedSafeTaskCount,
            CountIds(reasons, onlyDuplicates: false));
    }

    private OpenCodeRuntimePermissionDebugChildOperatorRepairProjection CreatePermissionDebugChildOperatorRepairProjection(
        IReadOnlyList<OpenCodeRuntimePermissionDebugRefreshProjection> refreshSummaries,
        RuntimeQueuedRefreshDiagnosticSnapshot queuedRefreshSnapshot)
    {
        if (queuedRefreshSnapshot.IsChildOperatorRepairQueued)
        {
            return new OpenCodeRuntimePermissionDebugChildOperatorRepairProjection(
                queuedRefreshSnapshot.CoalescedCount > 0 ? "coalesced" : "queued",
                NormalizeDiagnosticRefreshSource(queuedRefreshSnapshot.Source),
                queuedRefreshSnapshot.Plan.Kind.ToString(),
                FormatRefreshRoutes(queuedRefreshSnapshot.Plan.Routes),
                "queued",
                queuedRefreshSnapshot.Plan.Routes.HasFlag(RuntimeRefreshRoute.Children),
                queuedRefreshSnapshot.CoalescedCount);
        }

        var latestRepair = refreshSummaries
            .LastOrDefault(static refresh => string.Equals(refresh.Source, "sse-child-operator-event", StringComparison.Ordinal)
                || string.Equals(refresh.RoutePlan, RuntimeRefreshPlanKind.ChildOperatorRepair.ToString(), StringComparison.Ordinal));
        if (latestRepair is null)
        {
            return new OpenCodeRuntimePermissionDebugChildOperatorRepairProjection("none", null, null, null, null, false, 0);
        }

        var state = latestRepair.Status switch
        {
            "completed" => latestRepair.SelectedRoutes.Contains("children", StringComparison.Ordinal) ? "completed" : "completed-without-children",
            "cancelled" => "discarded",
            "failed" => "failed",
            _ => latestRepair.Status,
        };
        return new OpenCodeRuntimePermissionDebugChildOperatorRepairProjection(
            state,
            latestRepair.Source,
            latestRepair.RoutePlan,
            latestRepair.SelectedRoutes,
            latestRepair.Status,
            latestRepair.SelectedRoutes.Contains("children", StringComparison.Ordinal),
            0);
    }

    private RuntimeQueuedRefreshDiagnosticSnapshot CapturePermissionDebugQueuedRefreshSnapshot()
    {
        lock (_refreshSync)
        {
            var isChildOperatorRepairQueued = _refreshQueued != 0
                && (string.Equals(_diagnosticQueuedRefreshSource, "sse-child-operator-event", StringComparison.Ordinal)
                    || _queuedRefreshPlan.Kind == RuntimeRefreshPlanKind.ChildOperatorRepair);
            return new RuntimeQueuedRefreshDiagnosticSnapshot(
                isChildOperatorRepairQueued,
                _diagnosticQueuedRefreshSource,
                _queuedRefreshPlan,
                _diagnosticQueuedRefreshCoalescedCount);
        }
    }

    private static IReadOnlyList<OpenCodeRuntimePermissionDebugIdCount> CountIds(IEnumerable<string?> ids, bool onlyDuplicates)
    {
        return ids
            .Where(static id => !string.IsNullOrWhiteSpace(id))
            .Select(static id => id!.Trim())
            .GroupBy(static id => id, StringComparer.Ordinal)
            .Where(group => !onlyDuplicates || group.Count() > 1)
            .OrderBy(static group => group.Key, StringComparer.Ordinal)
            .Select(static group => new OpenCodeRuntimePermissionDebugIdCount(group.Key, group.Count()))
            .ToArray();
    }

    private static bool ContainsPermissionRouteTarget(
        IReadOnlyList<OpenCodeRuntimePermissionRouteTarget> targets,
        string requestId,
        string sessionId)
    {
        if (string.IsNullOrWhiteSpace(requestId) || string.IsNullOrWhiteSpace(sessionId))
        {
            return false;
        }

        return targets.Any(target => string.Equals(target.RequestId, requestId, StringComparison.Ordinal)
            && string.Equals(target.SessionId, sessionId, StringComparison.Ordinal));
    }

    private void RecordPermissionRouteDiagnostic(
        long refreshSequence,
        string source,
        RuntimeRefreshPlan plan,
        string selectedRoutes,
        string applyStatus,
        IReadOnlyList<OpenCodeApprovalRequest> requests,
        IReadOnlyList<OpenCodeApprovalRequest> routedSelectedRequests)
    {
        lock (_diagnosticSync)
        {
            _permissionRouteDiagnostics.Enqueue(new OpenCodeRuntimePermissionRouteDiagnostic(
                refreshSequence,
                DateTimeOffset.UtcNow,
                NormalizeDiagnosticRefreshSource(source),
                plan.Kind.ToString(),
                selectedRoutes,
                applyStatus,
                requests.Select(static request => request.RequestId).Where(static id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToArray(),
                requests.Select(static request => request.SessionId).Where(static id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToArray(),
                routedSelectedRequests.Select(static request => request.RequestId).Where(static id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToArray(),
                routedSelectedRequests.Select(static request => request.SessionId).Where(static id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToArray(),
                CreatePermissionRouteTargets(requests),
                CreatePermissionRouteTargets(routedSelectedRequests)));
            while (_permissionRouteDiagnostics.Count > MaxDiagnosticRefreshes)
            {
                _permissionRouteDiagnostics.Dequeue();
            }
        }
    }

    private static IReadOnlyList<OpenCodeRuntimePermissionRouteTarget> CreatePermissionRouteTargets(
        IReadOnlyList<OpenCodeApprovalRequest> requests)
    {
        return requests
            .Where(static request => !string.IsNullOrWhiteSpace(request.RequestId)
                && !string.IsNullOrWhiteSpace(request.SessionId))
            .Select(static request => new OpenCodeRuntimePermissionRouteTarget(request.RequestId, request.SessionId))
            .ToArray();
    }

    internal IReadOnlyList<OpenCodeRuntimeTaskMetadataTransition> ExportTaskMetadataTransitions(int historyLimit = 300)
    {
        historyLimit = Math.Clamp(historyLimit, 0, MaxTaskMetadataTransitions);
        lock (_diagnosticSync)
        {
            return _taskMetadataTransitions.TakeLast(historyLimit).ToArray();
        }
    }

    internal async Task<IReadOnlyList<OpenCodeRuntimeChildMessageDiagnostic>> ExportChildMessageDiagnosticsAsync(
        CancellationToken cancellationToken = default)
    {
        (OpenCodeChildTaskLifecycle Lifecycle, string TaskIdInputShape)[] children;
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            children = ExtractChildTaskLifecycles(_liveMessages, SessionId, Capabilities.ChildSessions)
                .Where(static lifecycle => !string.IsNullOrWhiteSpace(lifecycle.ChildSession.SessionId))
                .GroupBy(static lifecycle => lifecycle.ChildSession.SessionId, StringComparer.Ordinal)
                .Select(static group => group.OrderBy(lifecycle => lifecycle.Timestamp).Last())
                .OrderBy(static lifecycle => lifecycle.Timestamp)
                .Take(16)
                .Select(lifecycle => (lifecycle, GetTaskIdInputShape(_liveMessages, lifecycle)))
                .ToArray();
        }
        finally
        {
            _stateLock.Release();
        }

        var diagnostics = new List<OpenCodeRuntimeChildMessageDiagnostic>(children.Length);
        for (var childIndex = 0; childIndex < children.Length; childIndex++)
        {
            var (lifecycle, taskIdInputShape) = children[childIndex];
            var childSessionId = lifecycle.ChildSession.SessionId;
            using var document = await SendAndReadDocumentAsync(
                HttpMethod.Get,
                $"/session/{Uri.EscapeDataString(childSessionId)}/message?limit=64",
                null,
                cancellationToken).ConfigureAwait(false);
            var messageCount = 0;
            var partCount = 0;
            var toolParts = new List<OpenCodeRuntimeChildToolPartDiagnostic>();
            foreach (var message in document.RootElement.EnumerateArray())
            {
                messageCount++;
                if (!message.TryGetProperty("parts", out var parts) || parts.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (var part in parts.EnumerateArray())
                {
                    partCount++;
                    if (!string.Equals(GetOptionalString(part, "type"), "tool", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var hasState = part.TryGetProperty("state", out var state) && state.ValueKind == JsonValueKind.Object;
                    toolParts.Add(new OpenCodeRuntimeChildToolPartDiagnostic(
                        NormalizeToken(GetOptionalString(part, "tool")) ?? "unknown",
                        hasState ? NormalizeToken(GetOptionalString(state, "status")) ?? "unknown" : "missing",
                        hasState && !string.IsNullOrWhiteSpace(GetOptionalString(state, "title")),
                        HasNonBlankString(part, "id"),
                        HasNonBlankString(part, "messageID"),
                        HasNonBlankString(part, "callID"),
                        HasNonBlankString(part, "sessionID")));
                }
            }

            diagnostics.Add(new OpenCodeRuntimeChildMessageDiagnostic(
                childIndex,
                lifecycle.Authority == OpenCodeTaskBindingAuthority.ExactLiveOrigin,
                lifecycle.IsFreshForegroundInvocation,
                !string.IsNullOrWhiteSpace(lifecycle.OriginAgent),
                lifecycle.OriginBackground,
                lifecycle.InputClassification,
                taskIdInputShape,
                lifecycle.IsActive,
                messageCount,
                partCount,
                toolParts.ToArray()));
        }

        return diagnostics;
    }

    private static string GetTaskIdInputShape(
        IReadOnlyList<OpenCodeMessage> messages,
        OpenCodeChildTaskLifecycle lifecycle)
    {
        var input = messages
            .Where(message => string.Equals(message.Id, lifecycle.SourceMessageId, StringComparison.Ordinal))
            .SelectMany(static message => message.Parts.OfType<OpenCodeToolMessagePart>())
            .FirstOrDefault(part => string.Equals(part.CallId, lifecycle.ToolCallId, StringComparison.Ordinal))
            ?.Input;
        if (string.IsNullOrWhiteSpace(input))
        {
            return "input-missing";
        }

        try
        {
            using var document = JsonDocument.Parse(input);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return "input-not-object";
            }

            var values = document.RootElement.EnumerateObject()
                .Where(static property => string.Equals(property.Name, "task_id", StringComparison.Ordinal))
                .Select(static property => property.Value)
                .ToArray();
            if (values.Length == 0)
            {
                return "task-id-absent";
            }

            if (values.Length > 1)
            {
                return "task-id-duplicate";
            }

            return values[0].ValueKind switch
            {
                JsonValueKind.String when string.IsNullOrWhiteSpace(values[0].GetString()) => "task-id-blank-string",
                JsonValueKind.String => "task-id-nonblank-string",
                _ => "task-id-non-string",
            };
        }
        catch (JsonException)
        {
            return "input-invalid-json";
        }
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);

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
                    var endpoint = OpenCodeSidecarConnectionSecurity.ValidateAdvancedEndpoint(_configuration.ServerEndpoint);
                    _httpClient = CreateHttpClient(endpoint, credentials: null);
                }
                else
                {
                    _serverLease = await _sidecarLeaseProvider.AcquireAsync(
                        new OpenCodeSidecarLeaseRequest(
                            _requestWorkspacePath,
                            _configuration.Hostname,
                            _configuration.Port,
                            _configuration.PureMode,
                            _acquisitionKind,
                            _executionTarget.Kind,
                            _executionTarget.Authority,
                            OpenCodeRuntimeStreamDiagnostics.IsEnabled(),
                            OpenCodeRuntimeStreamDiagnostics.SchemaMarker,
                            ResolveSidecarEnvironmentRoot(_storageRoot, _acquisitionKind),
                            ResolveManagedWslStateScope(_storageRoot, _acquisitionKind)),
                        cancellationToken).ConfigureAwait(false);
                    var endpoint = OpenCodeSidecarConnectionSecurity.ValidateBuiltInEndpoint(
                        _serverLease.Endpoint,
                        _configuration.Hostname,
                        _configuration.Port);
                    _sidecarCredentials = _serverLease.Credentials;
                    _diagnosticSidecarProvenance = _serverLease.Provenance;
                    _httpClient = CreateHttpClient(endpoint, _sidecarCredentials);
                }
            }

            await EnsureHealthyAsync(cancellationToken).ConfigureAwait(false);
            Capabilities = await LoadCapabilitiesAsync(cancellationToken).ConfigureAwait(false);
            NotifyChanged(OpenCodeSessionChangeKind.Capabilities);

            if (!string.IsNullOrWhiteSpace(_configuration.ExistingSessionId))
            {
                var sessionInfo = await AttachSessionAsync(_configuration.ExistingSessionId!, cancellationToken).ConfigureAwait(false);
                ApplySessionInfo(sessionInfo);
                _classifyIdleUnfinishedLatestUserTurnAsInterrupted = true;
                _runtimeTerminalPromptRowsToRestore = await LoadRuntimeTerminalPromptRowsAsync(cancellationToken).ConfigureAwait(false);
                await StartEventLoopIfNeededAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    await RefreshInitialSessionBaselineAsync(cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    _runtimeTerminalPromptRowsToRestore = Array.Empty<RuntimeTerminalPromptRowRecord>();
                }
                return;
            }

            if (_configuration.CreateSessionOnStart)
            {
                await EnsureActiveSessionAsync(cancellationToken).ConfigureAwait(false);
                await RestoreLatestAutosaveIfEnabledAsync(cancellationToken).ConfigureAwait(false);
                await RefreshInitialSessionBaselineAsync(cancellationToken).ConfigureAwait(false);
                return;
            }

            await RestoreLatestAutosaveIfEnabledAsync(cancellationToken).ConfigureAwait(false);
            if (!HasActiveSession)
            {
                SetState(OpenCodeSessionState.Ready, "Runtime ready");
                NotifyChanged(OpenCodeSessionChangeKind.State);
            }
        }
        catch (Exception ex)
        {
            if (ex is not OperationCanceledException)
            {
                LastError = ex.Message;
                SetState(OpenCodeSessionState.Faulted, ex.Message);
                NotifyChanged(OpenCodeSessionChangeKind.Error);
            }

            await CleanupFailedInitializationResourcesAsync().ConfigureAwait(false);
            throw;
        }
    }

    private async Task CleanupFailedInitializationResourcesAsync()
    {
        OpenCodeGlobalEventSubscription? globalEventSubscription;
        OpenCodeGlobalEventSubscription? catalogGlobalEventSubscription;
        CancellationTokenSource? eventLoopCts;
        CancellationTokenSource? catalogGlobalEventCts;
        lock (_eventLoopSync)
        {
            if (Volatile.Read(ref _terminalBoundaryIntentCount) == 0)
            {
                _eventLoopGeneration++;
                _catalogGlobalEventGeneration++;
            }

            globalEventSubscription = _globalEventSubscription;
            catalogGlobalEventSubscription = _catalogGlobalEventSubscription;
            eventLoopCts = _eventLoopCts;
            catalogGlobalEventCts = _catalogGlobalEventCts;
            _globalEventSubscription = null;
            _catalogGlobalEventSubscription = null;
            _eventLoopTask = null;
            _eventLoopSessionId = null;
            _eventLoopCts = null;
            _catalogGlobalEventCts = null;
            eventLoopCts?.Cancel();
            catalogGlobalEventCts?.Cancel();
        }

        try
        {
            if (globalEventSubscription is not null)
            {
                await globalEventSubscription.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch
        {
        }

        try
        {
            if (catalogGlobalEventSubscription is not null)
            {
                await catalogGlobalEventSubscription.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch
        {
        }

        eventLoopCts?.Dispose();
        catalogGlobalEventCts?.Dispose();
        ITimer? pendingChildTaskActivityTimer;
        await _stateLock.WaitAsync().ConfigureAwait(false);
        try
        {
            pendingChildTaskActivityTimer = InvalidatePendingChildTaskActivity();
            ClearChildTaskActivitySummaries();
        }
        finally
        {
            _stateLock.Release();
        }

        await DrainPendingChildTaskActivityTimerAsync(pendingChildTaskActivityTimer).ConfigureAwait(false);
        await DrainChildTaskActivityInitializationsAsync().ConfigureAwait(false);
        await DisposeChildTaskAcquisitionAsync().ConfigureAwait(false);

        _httpClient?.Dispose();
        _httpClient = null;
        _diagnosticSidecarProvenance = null;

        var serverLease = _serverLease;
        _serverLease = null;
        _sidecarCredentials = null;
        if (serverLease is not null)
        {
            try
            {
                await serverLease.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
            }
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
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);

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

            Interlocked.Increment(ref _childTaskActivityGeneration);
            ITimer? pendingChildTaskActivityTimer = null;
            OpenCodeGlobalEventSubscription? retiredEventSubscription = null;
            await _refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                await ClearApprovalHistoryForActiveSessionAsync(cancellationToken).ConfigureAwait(false);
                mutation.ThrowIfTerminalBoundaryCrossed();

                await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    retiredEventSubscription = DetachEventLoopForSessionChange();
                    ClearQueuedRefresh();
                    pendingChildTaskActivityTimer = InvalidatePendingChildTaskActivity();
                    ClearActiveSessionState();
                }
                finally
                {
                    _stateLock.Release();
                }

                if (retiredEventSubscription is not null)
                {
                    await retiredEventSubscription.DisposeAsync().ConfigureAwait(false);
                }
            }
            finally
            {
                _refreshLock.Release();
                await DrainPendingChildTaskActivityTimerAsync(pendingChildTaskActivityTimer).ConfigureAwait(false);
                await DrainChildTaskActivityInitializationsAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            _sessionLifecycleLock.Release();
        }

        NotifyChanged(OpenCodeSessionChangeKind.All);
        await StartCatalogGlobalEventSubscriptionIfNeededAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task SubmitAsync(OpenCodePromptSubmission submission, CancellationToken cancellationToken = default)
    {
        await SubmitPromptCoreAsync(submission, activeRunFollowUp: false, cancellationToken).ConfigureAwait(false);
    }

    public async Task SubmitActiveRunPromptAsync(OpenCodePromptSubmission submission, CancellationToken cancellationToken = default)
    {
        await SubmitPromptCoreAsync(submission, activeRunFollowUp: true, cancellationToken).ConfigureAwait(false);
    }

    private async Task SubmitPromptCoreAsync(OpenCodePromptSubmission submission, bool activeRunFollowUp, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);
        ArgumentNullException.ThrowIfNull(submission);

        var text = submission.Text ?? string.Empty;
        var attachments = submission.Attachments ?? Array.Empty<OpenCodePromptAttachment>();
        var promptParts = submission.Parts ?? Array.Empty<OpenCodePromptPart>();
        if (string.IsNullOrWhiteSpace(text) && attachments.Count == 0 && promptParts.Count == 0)
        {
            throw new ArgumentException("Prompt text or at least one attachment is required.", nameof(submission));
        }

        if (activeRunFollowUp)
        {
            EnsureActiveSession();
        }
        else
        {
            await EnsureActiveSessionAsync(cancellationToken).ConfigureAwait(false);
        }

        if (IsPromptSubmissionBlocked(activeRunFollowUp))
        {
            var operation = activeRunFollowUp ? "Active-run follow-up" : "Prompt submission";
            var terminalDetail = State == OpenCodeSessionState.Faulted && !string.IsNullOrWhiteSpace(LastError)
                ? $" {LastError}"
                : string.Empty;
            throw new InvalidOperationException($"{operation} is not allowed while the OpenCode session is '{State}'.{terminalDetail}");
        }

        var model = submission.Model ?? GetExecutableCurrentModel();
        var agent = string.IsNullOrWhiteSpace(submission.Agent) ? GetExecutableCurrentAgent() : submission.Agent;
        var parts = BuildPromptPartPayloads(text, attachments, promptParts);

        var promptMessageId = CreateUpstreamMessageId();
        _diagnosticActiveCorrelationLabel = OpenCodeRuntimeStreamDiagnostics.IsEnabled()
            ? OpenCodeRuntimeStreamDiagnostics.CreateCorrelationLabel()
            : null;
        StartDiagnosticTraceWindow("submit", promptMessageId);
        RecordDiagnosticTraceEvent(
            "submit",
            "accepted",
            eventType: null,
            messageId: promptMessageId,
            partId: null,
            deltaLength: null,
            applied: null,
            rejectReason: null,
            refreshKind: null,
            status: null,
            durationMs: null,
            messagesBefore: null,
            messagesAfter: null,
            workBoundariesBefore: null,
            workBoundariesAfter: null);

        await ApplyOptimisticSubmittedMessageAsync(
            promptMessageId,
            text,
            attachments,
            promptParts,
            model,
            agent,
            activeRunFollowUp,
            cancellationToken).ConfigureAwait(false);
        RecordDiagnosticTraceEvent(
            "submit",
            "optimistic-message-applied",
            eventType: null,
            messageId: promptMessageId,
            partId: null,
            deltaLength: null,
            applied: null,
            rejectReason: null,
            refreshKind: null,
            status: null,
            durationMs: null,
            messagesBefore: null,
            messagesAfter: Messages.Count,
            workBoundariesBefore: null,
            workBoundariesAfter: WorkBoundaries.Count);
        NotifyChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.Capabilities);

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

        if (!string.IsNullOrWhiteSpace(agent))
        {
            body["agent"] = agent;
        }

        try
        {
            await StartStreamingDiagnosticsProbeIfNeededAsync(cancellationToken).ConfigureAwait(false);
            RecordPromptPostTrace("start");
            _diagnosticProtocolProbe?.MarkPromptPostStarted();
            var postStarted = Stopwatch.GetTimestamp();
            await _stagedContextOperationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            HttpStatusCode statusCode;
            try
            {
                EnsureStagedContextOutcomeKnown();
                cancellationToken.ThrowIfCancellationRequested();
                await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    MarkRunAdmitted(promptMessageId);
                }
                finally
                {
                    _stateLock.Release();
                }

                statusCode = await SendAndReturnStatusAsync(HttpMethod.Post, $"/session/{SessionId}/prompt_async", body, _disposeCts.Token).ConfigureAwait(false);
                mutation.ThrowIfTerminalBoundaryCrossed();
                MarkStagedPromptAdmitted(promptMessageId);
            }
            finally
            {
                _stagedContextOperationLock.Release();
            }
            await CaptureStreamingDiagnosticsAfterPromptAsync(_disposeCts.Token).ConfigureAwait(false);
            RecordPromptPostTrace(
                "complete",
                (int)statusCode,
                Stopwatch.GetElapsedTime(postStarted, Stopwatch.GetTimestamp()).TotalMilliseconds,
                parts.Count,
                attachments.Count,
                model is not null,
                !string.IsNullOrWhiteSpace(variant),
                !string.IsNullOrWhiteSpace(agent));
            await CompleteActiveSubmittedPromptSubmitAsync(promptMessageId, _disposeCts.Token).ConfigureAwait(false);
            QueueRefresh(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State, "submit", CreateSubmittedPromptRepairPlan());
            if (_serverLease?.GlobalEventHub is null)
            {
                EnsureAdvancedPollingLoop();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            CloseRunAdmission(promptMessageId);
            await CaptureStreamingDiagnosticsAfterPromptAsync(_disposeCts.Token).ConfigureAwait(false);
            RecordPromptPostTrace("cancelled");
            RequestDiagnosticTraceWindowCompletion("cancelled", "submit-cancelled");
            await RollBackOptimisticSubmittedMessageAsync(promptMessageId, _disposeCts.Token).ConfigureAwait(false);
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            CloseRunAdmission(promptMessageId);
            await CaptureStreamingDiagnosticsAfterPromptAsync(_disposeCts.Token).ConfigureAwait(false);
            RecordPromptPostTrace("failed");
            RequestDiagnosticTraceWindowCompletion("failed", "submit-failed");
            await RollBackOptimisticSubmittedMessageAsync(promptMessageId, _disposeCts.Token).ConfigureAwait(false);
            await RecoverFromCommandFailureAsync(
                ex,
                OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State,
                cancellationToken,
                terminalPromptFailure: true,
                terminalPromptMessageId: promptMessageId).ConfigureAwait(false);
            throw;
        }
    }

    public async Task StageContextAsync(OpenCodeStagedContext context, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);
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
        await _stagedContextOperationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureStagedContextOutcomeKnown();
            var contextId = string.IsNullOrWhiteSpace(context.Id) ? Guid.NewGuid().ToString("N") : context.Id.Trim();
            var body = new Dictionary<string, object?>
            {
                ["id"] = contextId,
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

            if (IsRouteUnsupported(_routeSupport.StagedContext))
            {
                throw new NotSupportedException("The active OpenCode runtime does not expose staged context staging.");
            }

            ValidateStagedContextMutationFits(body, contextId, context.Text, context.Label);
            var before = SnapshotStagedContexts();
            var expectedItem = CreateStagedContextMeasurement(context.Text, context.Label);
            var expected = new Dictionary<string, StagedContextMeasurement>(before, StringComparer.Ordinal)
            {
                [contextId] = expectedItem,
            };
            JsonDocument? staged;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                staged = await SendAndReadOptionalDocumentAsync(HttpMethod.Post, $"/session/{SessionId}/context/stage", body, _disposeCts.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _stagedContextOutcomeUnknown = true;
                if (await ReconcileUnknownStagedMutationAsync(before, expected, _disposeCts.Token).ConfigureAwait(false))
                {
                    return;
                }

                throw;
            }
            using (staged)
            {
                if (staged is null)
                {
                    MarkStagedContextRouteUnsupported();
                    throw new NotSupportedException("The active OpenCode runtime does not expose staged context staging.");
                }

                StagedContextMeasurement returnedItem;
                try
                {
                    returnedItem = ParseStagedContextItem(staged.RootElement, contextId, requireCurrentSession: true);
                }
                catch (InvalidDataException)
                {
                    _stagedContextOutcomeUnknown = true;
                    if (await ReconcileUnknownStagedMutationAsync(before, expected, _disposeCts.Token).ConfigureAwait(false))
                    {
                        return;
                    }

                    throw new InvalidDataException("The staged-context response did not identify the exact preallocated item.");
                }

                if (returnedItem != expectedItem)
                {
                    _stagedContextOutcomeUnknown = true;
                    if (await ReconcileUnknownStagedMutationAsync(before, expected, _disposeCts.Token).ConfigureAwait(false))
                    {
                        return;
                    }

                    throw new InvalidDataException("The staged-context response did not match the exact preallocated item profile.");
                }

                mutation.ThrowIfTerminalBoundaryCrossed();
                MarkStagedContextRouteSupported();
                TrackStagedContext(contextId, context.Text, context.Label);
                NotifyChanged(OpenCodeSessionChangeKind.State);
            }
        }
        finally
        {
            _stagedContextOperationLock.Release();
        }
    }

    public async Task ClearStagedContextAsync(string? contextId = null, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);
        EnsureActiveSession();
        await _stagedContextOperationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureStagedContextOutcomeKnown();
            var path = string.IsNullOrWhiteSpace(contextId)
                ? $"/session/{SessionId}/context/stage"
                : $"/session/{SessionId}/context/stage/{Uri.EscapeDataString(contextId)}";
            if (IsRouteUnsupported(_routeSupport.StagedContext))
            {
                throw new NotSupportedException("The active OpenCode runtime does not expose staged context staging.");
            }

            var before = SnapshotStagedContexts();
            var expected = new Dictionary<string, StagedContextMeasurement>(before, StringComparer.Ordinal);
            if (string.IsNullOrWhiteSpace(contextId))
            {
                expected.Clear();
            }
            else
            {
                expected.Remove(contextId);
            }

            HttpStatusCode? status;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                status = await SendOptionalAndReturnStatusAsync(HttpMethod.Delete, path, null, _disposeCts.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _stagedContextOutcomeUnknown = true;
                if (await ReconcileUnknownStagedMutationAsync(before, expected, _disposeCts.Token).ConfigureAwait(false))
                {
                    return;
                }

                throw;
            }
            if (status is null)
            {
                MarkStagedContextRouteUnsupported();
                throw new NotSupportedException("The active OpenCode runtime does not expose staged context staging.");
            }

            if (status != HttpStatusCode.NoContent)
            {
                _stagedContextOutcomeUnknown = true;
                if (await ReconcileUnknownStagedMutationAsync(before, expected, _disposeCts.Token).ConfigureAwait(false))
                {
                    return;
                }

                throw new InvalidDataException("The staged-context clear route returned an unexpected success status.");
            }

            mutation.ThrowIfTerminalBoundaryCrossed();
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
        finally
        {
            _stagedContextOperationLock.Release();
        }
    }

    public async Task AppendVisibleContextAsync(OpenCodeVisibleContext context, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);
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

        var model = context.Model ?? GetExecutableCurrentModel();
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

        cancellationToken.ThrowIfCancellationRequested();
        using var document = await SendAndReadOptionalBoundedDocumentAsync(
            HttpMethod.Post,
            $"/session/{SessionId}/message",
            TranscriptWindowBodyLimitBytes,
            body,
            _disposeCts.Token).ConfigureAwait(false);
        if (document is null)
        {
            MarkVisibleContextHistoryRouteUnsupported();
            throw new NotSupportedException("The active OpenCode runtime does not expose visible context history append.");
        }

        mutation.ThrowIfTerminalBoundaryCrossed();
        MarkVisibleContextHistoryRouteSupported();
        await ApplyReturnedMessageAsync(document.RootElement, _disposeCts.Token).ConfigureAwait(false);
    }

    private void TrackStagedContext(string contextId, string text, string? label = null)
    {
        var measurement = CreateStagedContextMeasurement(text, label);

        lock (_stagedContextSync)
        {
            _stagedContexts[contextId] = measurement;
        }
    }

    private static StagedContextMeasurement CreateStagedContextMeasurement(string text, string? label)
    {
        return new StagedContextMeasurement(
            Encoding.UTF8.GetByteCount(text),
            EstimateTokenCount(text),
            text,
            label,
            "next_prompt",
            "provider_only",
            "once",
            CreateStagedContextPartsFingerprint([new StagedContextPart("text", text, label)]));
    }

    private Dictionary<string, StagedContextMeasurement> SnapshotStagedContexts()
    {
        lock (_stagedContextSync)
        {
            return new Dictionary<string, StagedContextMeasurement>(_stagedContexts, StringComparer.Ordinal);
        }
    }

    private async Task<bool> ReconcileUnknownStagedMutationAsync(
        IReadOnlyDictionary<string, StagedContextMeasurement> before,
        IReadOnlyDictionary<string, StagedContextMeasurement> expected,
        CancellationToken cancellationToken)
    {
        await ReconcileStagedContextsAsync(cancellationToken, clearUnknownOutcome: false).ConfigureAwait(false);
        var actual = SnapshotStagedContexts();
        if (StagedContextSetsEqual(actual, expected))
        {
            _stagedContextOutcomeUnknown = false;
            return true;
        }

        if (StagedContextSetsEqual(actual, before))
        {
            _stagedContextOutcomeUnknown = true;
            return false;
        }

        _stagedContextOutcomeUnknown = true;
        throw new InvalidDataException("The staged-context mutation outcome conflicts with both the prior and intended exact sets; further mutation and prompt admission are blocked.");
    }

    private static bool StagedContextSetsEqual(
        IReadOnlyDictionary<string, StagedContextMeasurement> left,
        IReadOnlyDictionary<string, StagedContextMeasurement> right)
    {
        return left.Count == right.Count
               && left.All(pair => right.TryGetValue(pair.Key, out var candidate) && pair.Value == candidate);
    }

    private void EnsureStagedContextOutcomeKnown()
    {
        if (_stagedContextOutcomeUnknown)
        {
            throw new InvalidOperationException("A staged-context mutation has an unknown outcome and must be reconciled before another mutation or prompt can be admitted.");
        }
    }

    private void ValidateStagedContextMutationFits(
        IReadOnlyDictionary<string, object?> item,
        string contextId,
        string text,
        string? label)
    {
        if (contextId.Length > 4_096 || text.Length > 512 * 1024 || (label?.Length ?? 0) > 4_096)
        {
            throw new InvalidDataException("The staged context exceeds the safe metadata profile.");
        }

        var itemBytes = JsonSerializer.SerializeToUtf8Bytes(item).Length;
        long resultingBytes;
        lock (_stagedContextSync)
        {
            resultingBytes = _stagedContexts.Values.Sum(static context => context.ByteCount)
                             + itemBytes
                             + 256L * (_stagedContexts.Count + 1);
        }

        if (itemBytes > 512 * 1024 || resultingBytes > 512 * 1024)
        {
            throw new InvalidDataException("The staged context or resulting staged set exceeds the safe metadata profile.");
        }
    }

    private async Task ReconcileStagedContextsAsync(
        CancellationToken cancellationToken,
        bool clearUnknownOutcome = true)
    {
        using var document = await SendAndReadOptionalDocumentAsync(
            HttpMethod.Get,
            $"/session/{SessionId}/context/stage",
            null,
            cancellationToken).ConfigureAwait(false);
        if (document is null)
        {
            MarkStagedContextRouteUnsupported();
            ClearTrackedStagedContexts();
            if (clearUnknownOutcome)
            {
                _stagedContextOutcomeUnknown = false;
            }
            return;
        }

        var root = document.RootElement;
        if (root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty("items", out var items))
        {
            root = items;
        }

        if (root.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException("The staged-context set response is malformed.");
        }

        var reconciled = new Dictionary<string, StagedContextMeasurement>(StringComparer.Ordinal);
        foreach (var item in root.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object
                || GetOptionalString(item, "id") is not { Length: > 0 } id
                || reconciled.ContainsKey(id))
            {
                throw new InvalidDataException("The staged-context set contains ambiguous item identity.");
            }

            reconciled[id] = ParseStagedContextItem(item, id, requireCurrentSession: false);
        }

        lock (_stagedContextSync)
        {
            _stagedContexts.Clear();
            foreach (var pair in reconciled)
            {
                _stagedContexts[pair.Key] = pair.Value;
            }
        }

        MarkStagedContextRouteSupported();
        if (clearUnknownOutcome)
        {
            _stagedContextOutcomeUnknown = false;
        }
        if (reconciled.Count == 0)
        {
            ClearStagedPromptConsumptionTracking();
        }

        NotifyChanged(OpenCodeSessionChangeKind.State);
    }

    private static string CreateStagedContextPartsFingerprint(IReadOnlyList<StagedContextPart> parts)
    {
        return JsonSerializer.Serialize(parts);
    }

    private StagedContextMeasurement ParseStagedContextItem(
        JsonElement item,
        string expectedId,
        bool requireCurrentSession)
    {
        if (item.ValueKind != JsonValueKind.Object
            || !string.Equals(GetOptionalString(item, "id"), expectedId, StringComparison.Ordinal)
            || requireCurrentSession
            && !string.Equals(GetOptionalString(item, "sessionID"), SessionId, StringComparison.Ordinal))
        {
            throw new InvalidDataException("The staged-context item identity is incomplete or mismatched.");
        }

        var mode = GetOptionalString(item, "mode");
        var visibility = GetOptionalString(item, "visibility");
        var consume = GetOptionalString(item, "consume");
        if (mode is null || visibility is null || consume is null
            || !item.TryGetProperty("parts", out var parts)
            || parts.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException("The staged-context item contains an incomplete profile.");
        }

        var parsedParts = parts.EnumerateArray()
            .Select(static part => part.ValueKind == JsonValueKind.Object
                && GetOptionalString(part, "type") is { } type
                && GetOptionalString(part, "text") is { } text
                    ? new StagedContextPart(type, text, GetOptionalString(part, "label"))
                    : null)
            .ToArray();
        if (parsedParts.Length == 0 || parsedParts.Any(static part => part is null))
        {
            throw new InvalidDataException("The staged-context item contains an invalid part profile.");
        }

        var exactParts = parsedParts.Select(static part => part!).ToArray();
        var text = string.Join("\n", exactParts.Select(static part => part.Text));
        var label = exactParts.Length == 1 ? exactParts[0].Label : null;
        return new StagedContextMeasurement(
            Encoding.UTF8.GetByteCount(text),
            EstimateTokenCount(text),
            text,
            label,
            mode,
            visibility,
            consume,
            CreateStagedContextPartsFingerprint(exactParts));
    }

    private void MarkStagedPromptAdmitted(string promptMessageId)
    {
        lock (_stagedContextSync)
        {
            if (_stagedContexts.Count == 0)
            {
                return;
            }

            _stagedPendingPromptMessageId = promptMessageId;
            _stagedNormalAssistantCandidateId = null;
            _stagedNormalAssistantDisqualified = false;
        }
    }

    private void ClearStagedPromptConsumptionTracking()
    {
        _stagedPendingPromptMessageId = null;
        _stagedNormalAssistantCandidateId = null;
        _stagedNormalAssistantDisqualified = false;
    }

    private void ObserveStagedAssistantCandidate(JsonElement properties)
    {
        if (_stagedPendingPromptMessageId is null
            || !properties.TryGetProperty("info", out var info)
            || info.ValueKind != JsonValueKind.Object
            || !string.Equals(GetOptionalString(info, "role"), "assistant", StringComparison.Ordinal)
            || !string.Equals(GetOptionalString(info, "parentID"), _stagedPendingPromptMessageId, StringComparison.Ordinal)
            || info.TryGetProperty("summary", out var summary) && summary.ValueKind == JsonValueKind.True
            || info.TryGetProperty("time", out var time) && time.ValueKind == JsonValueKind.Object && time.TryGetProperty("completed", out _))
        {
            return;
        }

        _stagedNormalAssistantCandidateId = GetOptionalString(info, "id");
        _stagedNormalAssistantDisqualified = string.Equals(GetOptionalString(info, "finish"), "tool-calls", StringComparison.Ordinal);
    }

    private void ObserveStagedAssistantPart(JsonElement properties)
    {
        if (_stagedNormalAssistantCandidateId is null
            || !properties.TryGetProperty("part", out var part)
            || part.ValueKind != JsonValueKind.Object
            || !string.Equals(GetOptionalString(part, "messageID"), _stagedNormalAssistantCandidateId, StringComparison.Ordinal))
        {
            return;
        }

        if (string.Equals(GetOptionalString(part, "type"), "tool", StringComparison.Ordinal)
            && string.Equals(GetOptionalString(part, "tool"), "task", StringComparison.OrdinalIgnoreCase))
        {
            _stagedNormalAssistantDisqualified = true;
        }
    }

    private bool TryConfirmStagedContextConsumedOnProcessorBusy()
    {
        lock (_stagedContextSync)
        {
            if (_stagedPendingPromptMessageId is null
                || _stagedNormalAssistantCandidateId is null
                || _stagedNormalAssistantDisqualified)
            {
                return false;
            }

            _stagedContexts.Clear();
            ClearStagedPromptConsumptionTracking();
            return true;
        }
    }

    private void ClearTrackedStagedContexts()
    {
        lock (_stagedContextSync)
        {
            _stagedContexts.Clear();
            _stagedContextOutcomeUnknown = false;
            ClearStagedPromptConsumptionTracking();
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
        cancellationToken.ThrowIfCancellationRequested();
        var operationMessageId = CreateUpstreamMessageId();
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            MarkRunAdmitted(operationMessageId);
        }
        finally
        {
            _stateLock.Release();
        }

        try
        {
            await SendAsync(HttpMethod.Post, path, body, _disposeCts.Token).ConfigureAwait(false);
            QueueRefresh(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State, "runtime-command", CreateRefreshPlan(RuntimeRefreshPlanKind.FastTranscriptRepair));
            if (_serverLease?.GlobalEventHub is null)
            {
                EnsureAdvancedPollingLoop();
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            CloseRunAdmission(operationMessageId);
            await RecoverFromCommandFailureAsync(
                ex,
                OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State,
                cancellationToken).ConfigureAwait(false);
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            CloseRunAdmission(operationMessageId);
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

    private async Task ApplyOptimisticSubmittedMessageAsync(
        string messageId,
        string text,
        IReadOnlyList<OpenCodePromptAttachment> attachments,
        IReadOnlyList<OpenCodePromptPart> promptParts,
        OpenCodeModelSelection? model,
        string? agent,
        bool activeRunFollowUp,
        CancellationToken cancellationToken)
    {
        var parts = BuildOptimisticSubmittedMessageParts(text, attachments, promptParts);
        var actions = OpenCodeMessageActionAvailability.None;
        if (parts.OfType<OpenCodeTextMessagePart>().Any())
        {
            actions |= OpenCodeMessageActionAvailability.Copy;
        }

        if (parts.OfType<OpenCodeFileMessagePart>().Any())
        {
            actions |= OpenCodeMessageActionAvailability.OpenExternal;
        }

        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureInitialized();
            if (activeRunFollowUp && !CanSubmitActiveRunPromptFollowUpNow())
            {
                throw new InvalidOperationException($"Active-run follow-up is not allowed while the OpenCode session is '{State}'.");
            }

            ClearStaleActivePendingSubmittedPromptProvisionalAliasForNewSubmit();
            _latestSubmittedPromptMessageId = messageId;
            _cancelledPromptMessageId = null;
            SetState(OpenCodeSessionState.Running, "Submitting prompt...");
            var createdAt = GetNextOptimisticMessageCreatedAtUtc();
            var message = new OpenCodeMessage(
                messageId,
                OpenCodeMessageRole.User,
                createdAt,
                parts,
                new OpenCodeMessageMetadata(model, string.IsNullOrWhiteSpace(agent) ? null : agent),
                Array.Empty<OpenCodeDiagnosticItem>(),
                actions);
            _activePendingSubmittedPromptPreexistingMessageIds.Clear();
            ClearActivePendingSubmittedPromptProvisionalAlias();
            foreach (var liveMessage in _liveMessages)
            {
                _activePendingSubmittedPromptPreexistingMessageIds.Add(liveMessage.Id);
            }

            _activeSubmittedPromptTurn = new SubmittedPromptTurnState(
                ++_submittedPromptGeneration,
                messageId,
                parts);

            _revertMessageId = null;
            _liveMessages = UpsertLiveMessage(_liveMessages, message);
            _livePartIdsByMessageId[messageId] = Enumerable.Range(0, parts.Count)
                .Select(index => index.ToString(CultureInfo.InvariantCulture))
                .ToList();
            MarkPendingLiveMessage(messageId);
            _optimisticRollbackMessageIds.Add(messageId);
            ApplyLiveTranscriptMutation();
        }
        finally
        {
            _stateLock.Release();
        }
    }

    private async Task RollBackOptimisticSubmittedMessageAsync(string messageId, CancellationToken cancellationToken)
    {
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        var changeKind = OpenCodeSessionChangeKind.None;
        try
        {
            if (!_optimisticRollbackMessageIds.Remove(messageId))
            {
                if (TryClearActiveSubmittedPromptSubmitHandoff(messageId))
                {
                    changeKind |= OpenCodeSessionChangeKind.State;
                }
                else if (IsCoalescedSubmittedPromptRollbackMiss(messageId)
                    && TryRecomputeSubmittedPromptHandoffState())
                {
                    changeKind |= OpenCodeSessionChangeKind.State;
                }
            }
            else
            {
                ClearPendingLiveMessage(messageId);
                _activePendingSubmittedPromptPreexistingMessageIds.Clear();
                ClearActivePendingSubmittedPromptProvisionalAlias();
                ClearActiveSubmittedPromptTurn(messageId);
                var messages = _liveMessages.ToList();
                if (messages.RemoveAll(message => string.Equals(message.Id, messageId, StringComparison.Ordinal)) > 0)
                {
                    _liveMessages = messages.ToReadOnly();
                    _livePartIdsByMessageId.Remove(messageId);
                    changeKind |= ApplyLiveTranscriptMutation();
                    MarkLiveMessageRemoved(messageId);
                    changeKind |= OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Capabilities;
                }

                if (TryRecomputeSubmittedPromptHandoffState())
                {
                    changeKind |= OpenCodeSessionChangeKind.State;
                }
            }
        }
        finally
        {
            _stateLock.Release();
        }

        if (changeKind != OpenCodeSessionChangeKind.None)
        {
            NotifyChanged(changeKind);
        }
    }

    private async Task ApplyRuntimeTerminalPromptFailureAsync(
        string? rawText,
        RuntimePromptTerminalKind kind,
        bool setLastError,
        CancellationToken cancellationToken,
        string? requiredPromptMessageId = null,
        bool deferPersistence = false)
    {
        var safeText = kind == RuntimePromptTerminalKind.Interrupted
            ? NormalizeRuntimeOwnedErrorText(rawText ?? "Previous run did not finish.")
            : NormalizeRuntimeOwnedErrorText(rawText);
        var changeKind = OpenCodeSessionChangeKind.None;
        var transcriptChanged = false;
        OpenCodeMessage? terminalPromptMessageToPersist = null;

        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (setLastError)
            {
                LastError = safeText;
                changeKind |= OpenCodeSessionChangeKind.Error;
            }

            _upstreamBusy = false;
            _retryAttempt = null;
            _retryMessage = null;

            if (TryAppendRuntimeTerminalPromptMessage(
                    safeText,
                    kind,
                    out terminalPromptMessageToPersist,
                    requiredPromptMessageId) == RuntimeTerminalPromptAppendResult.Appended)
            {
                transcriptChanged = true;
                changeKind |= ApplyLiveTranscriptMutation();
                changeKind |= OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Capabilities;
            }

            changeKind |= ApplyStatus(
                IdleStatus,
                out var statusTerminalPromptMessageToPersist,
                interruptedRequiredPromptMessageId: requiredPromptMessageId);
            terminalPromptMessageToPersist ??= statusTerminalPromptMessageToPersist;
            changeKind |= OpenCodeSessionChangeKind.State;
        }
        finally
        {
            _stateLock.Release();
        }

        if (changeKind != OpenCodeSessionChangeKind.None)
        {
            NotifyChanged(changeKind);
        }

        if (deferPersistence)
        {
            QueueRuntimeTerminalPersistence(terminalPromptMessageToPersist, transcriptChanged);
            return;
        }

        if (terminalPromptMessageToPersist is not null)
        {
            await PersistRuntimeTerminalPromptMessageAsync(terminalPromptMessageToPersist, cancellationToken).ConfigureAwait(false);
        }

        if (transcriptChanged)
        {
            try
            {
                await CaptureRecoverableBoundaryAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested || _disposeCts.IsCancellationRequested)
            {
            }
        }
    }

    private void QueueRuntimeTerminalPersistence(OpenCodeMessage? terminalPromptMessage, bool captureRecoverableBoundary)
    {
        lock (_eventPersistenceSync)
        {
            if (_eventPersistenceClosed)
            {
                return;
            }

            var predecessor = _eventPersistenceTask;
            _eventPersistenceTask = Task.Run(async () =>
            {
                try
                {
                    await predecessor.ConfigureAwait(false);
                }
                catch
                {
                }

                if (terminalPromptMessage is not null)
                {
                    await PersistRuntimeTerminalPromptMessageAsync(terminalPromptMessage, CancellationToken.None).ConfigureAwait(false);
                }

                if (captureRecoverableBoundary && !_disposed)
                {
                    await CaptureRecoverableBoundaryAsync(CancellationToken.None).ConfigureAwait(false);
                }
            });
        }
    }

    private bool QueueTerminalSubscriptionDisposal(OpenCodeGlobalEventSubscription subscription)
    {
        lock (_terminalSubscriptionDisposalSync)
        {
            if (_terminalSubscriptionDisposalClosed)
            {
                return false;
            }

            var predecessor = _terminalSubscriptionDisposalTask;
            _terminalSubscriptionDisposalTask = Task.Run(async () =>
            {
                try
                {
                    await predecessor.ConfigureAwait(false);
                }
                catch
                {
                }

                try
                {
                    await subscription.DisposeAsync().ConfigureAwait(false);
                }
                catch
                {
                }
            });
            return true;
        }
    }

    private void QueueTerminalBoundaryFailure(
        string? expectedSessionId,
        string error,
        RuntimeTerminalBoundaryExpectation expectation)
    {
        if (!IsTerminalBoundaryExpectationCurrent(expectedSessionId, expectation))
        {
            return;
        }

        Interlocked.Increment(ref _terminalBoundaryIntentCount);
        lock (_terminalTransitionSync)
        {
            var predecessor = _terminalTransitionTask;
            _terminalTransitionTask = Task.Run(async () =>
            {
                try
                {
                    await predecessor.ConfigureAwait(false);
                }
                catch
                {
                }

                if (!await TryLatchTerminalBoundaryFailureAsync(
                        expectedSessionId,
                        error,
                        activeSessionDeleted: false,
                        expectation: expectation,
                        terminalIntentAlreadyRegistered: true).ConfigureAwait(false))
                {
                    return;
                }

                NotifyChanged(OpenCodeSessionChangeKind.Error | OpenCodeSessionChangeKind.State);
                var subscription = DetachEventLoopForSessionChange();
                if (subscription is not null)
                {
                    try
                    {
                        await subscription.DisposeAsync().ConfigureAwait(false);
                    }
                    catch
                    {
                    }
                }

                try
                {
                    await DisposeCatalogGlobalEventSubscriptionAsync().ConfigureAwait(false);
                }
                catch
                {
                }
            });
        }
    }

    private RuntimeTerminalPromptAppendResult TryAppendRuntimeTerminalPromptMessage(
        string text,
        RuntimePromptTerminalKind kind,
        out OpenCodeMessage? terminalPromptMessageToPersist,
        string? requiredPromptMessageId = null)
    {
        terminalPromptMessageToPersist = null;
        var latestUserIndex = FindLatestAssistantReplyExpectedUserIndex(_liveMessages);
        if (latestUserIndex < 0)
        {
            return RuntimeTerminalPromptAppendResult.NoEligiblePrompt;
        }

        var latestUser = _liveMessages[latestUserIndex];
        if (!string.IsNullOrWhiteSpace(requiredPromptMessageId)
            && !string.Equals(latestUser.Id, requiredPromptMessageId, StringComparison.Ordinal))
        {
            return RuntimeTerminalPromptAppendResult.RequiredPromptMismatch;
        }

        var turnMessages = _liveMessages.Skip(latestUserIndex + 1).ToArray();
        if (turnMessages.Any(message => message.Role == OpenCodeMessageRole.Assistant && IsTerminalAssistantTurnMessageForPrompt(message, latestUser.Id)))
        {
            return RuntimeTerminalPromptAppendResult.TerminalOutputExists;
        }

        var messageId = CreateRuntimeTerminalPromptMessageId(kind, latestUser.Id);
        if (_liveMessages.Any(message => string.Equals(message.Id, messageId, StringComparison.Ordinal)))
        {
            return RuntimeTerminalPromptAppendResult.AlreadyExists;
        }

        var source = kind == RuntimePromptTerminalKind.Error
            ? RuntimeTerminalPromptErrorSource
            : RuntimeTerminalPromptInterruptedSource;
        var createdAt = _liveMessages.Count == 0
            ? DateTimeOffset.UtcNow
            : _liveMessages[^1].CreatedAt.AddTicks(1);
        if (createdAt <= DateTimeOffset.UtcNow.AddYears(-1))
        {
            createdAt = DateTimeOffset.UtcNow;
        }

        var message = new OpenCodeMessage(
            messageId,
            OpenCodeMessageRole.Assistant,
            createdAt,
            [new OpenCodeTextMessagePart(text)
            {
                IsSynthetic = true,
                Metadata = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    [RuntimeTerminalPromptMetadataSourceKey] = source,
                    [RuntimeTerminalPromptMessageIdMetadataKey] = latestUser.Id,
                },
            }],
            new OpenCodeMessageMetadata(null, null)
            {
                FinishReason = kind == RuntimePromptTerminalKind.Error ? "error" : "interrupted",
            },
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.Copy);

        _liveMessages = UpsertLiveMessage(_liveMessages, message);
        _livePartIdsByMessageId[message.Id] = ["0"];
        terminalPromptMessageToPersist = message;
        var terminalMatchesTrackedPrompt = string.Equals(_latestSubmittedPromptMessageId, latestUser.Id, StringComparison.Ordinal)
            || _activeSubmittedPromptTurn?.MatchesMessageId(latestUser.Id) == true;
        _optimisticRollbackMessageIds.Remove(latestUser.Id);
        ClearPendingLiveMessage(latestUser.Id);
        _activePendingSubmittedPromptPreexistingMessageIds.Clear();
        ClearActiveSubmittedPromptTurn(latestUser.Id);
        ClearActivePendingSubmittedPromptProvisionalAlias();
        if (terminalMatchesTrackedPrompt)
        {
            _latestSubmittedPromptMessageId = null;
        }

        _classifyIdleUnfinishedLatestUserTurnAsInterrupted = false;
        return RuntimeTerminalPromptAppendResult.Appended;
    }

    private string NormalizeRuntimeOwnedErrorText(string? value)
    {
        var sanitized = SanitizeSnapshotOwnedText(value) ?? string.Empty;
        sanitized = sanitized.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Trim();
        if (string.IsNullOrWhiteSpace(sanitized))
        {
            sanitized = "OpenCode reported an error.";
        }

        if (sanitized.Length > MaxRuntimeOwnedErrorTextChars)
        {
            sanitized = sanitized[..MaxRuntimeOwnedErrorTextChars].TrimEnd() + "...";
        }

        return sanitized;
    }

    private static string CreateRuntimeTerminalPromptMessageId(RuntimePromptTerminalKind kind, string promptMessageId)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{kind}:{promptMessageId}"));
        var hash = Convert.ToHexString(bytes, 0, 8).ToLowerInvariant();
        return $"oca-runtime-terminal-{kind.ToString().ToLowerInvariant()}-{hash}";
    }

    private DateTimeOffset GetNextOptimisticMessageCreatedAtUtc()
    {
        var createdAt = DateTimeOffset.UtcNow;
        if (_liveMessages.Count > 0 && _liveMessages[^1].CreatedAt >= createdAt)
        {
            createdAt = _liveMessages[^1].CreatedAt.AddTicks(1);
        }

        if (_lastOptimisticMessageCreatedAtUtc >= createdAt)
        {
            createdAt = _lastOptimisticMessageCreatedAtUtc.AddTicks(1);
        }

        _lastOptimisticMessageCreatedAtUtc = createdAt;
        return createdAt;
    }

    private static IReadOnlyList<OpenCodeMessagePart> BuildOptimisticSubmittedMessageParts(
        string text,
        IReadOnlyList<OpenCodePromptAttachment> attachments,
        IReadOnlyList<OpenCodePromptPart> promptParts)
    {
        var parts = new List<OpenCodeMessagePart>();
        if (promptParts.Count > 0)
        {
            foreach (var promptPart in promptParts)
            {
                switch (promptPart)
                {
                    case OpenCodePromptTextPart textPart when !string.IsNullOrEmpty(textPart.Text):
                        parts.Add(new OpenCodeTextMessagePart(textPart.Text));
                        break;
                    case OpenCodePromptFilePart filePart:
                        parts.Add(new OpenCodeFileMessagePart(filePart.Url, filePart.MimeType, filePart.FileName));
                        break;
                    case OpenCodePromptAgentMentionPart agentMention when !string.IsNullOrWhiteSpace(agentMention.SourceText):
                        parts.Add(new OpenCodeTextMessagePart(agentMention.SourceText));
                        break;
                }
            }

            return parts.ToReadOnly();
        }

        if (!string.IsNullOrEmpty(text))
        {
            parts.Add(new OpenCodeTextMessagePart(text));
        }

        parts.AddRange(attachments.Select(attachment => new OpenCodeFileMessagePart(
            attachment.Url,
            attachment.MimeType,
            attachment.FileName)));
        return parts.ToReadOnly();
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
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);
        EnsureActiveSession();

        cancellationToken.ThrowIfCancellationRequested();
        SetState(OpenCodeSessionState.Cancelling, "Cancelling...");
        try
        {
            await MarkLatestSubmittedPromptCancelledAsync(CancellationToken.None).ConfigureAwait(false);
            await SendAsync(HttpMethod.Post, $"/session/{SessionId}/abort", null, _disposeCts.Token).ConfigureAwait(false);
            if (_stagedPendingPromptMessageId is not null)
            {
                await _stagedContextOperationLock.WaitAsync(_disposeCts.Token).ConfigureAwait(false);
                try
                {
                    await ReconcileStagedContextsAsync(_disposeCts.Token).ConfigureAwait(false);
                }
                finally
                {
                    _stagedContextOperationLock.Release();
                }
            }

            await RefreshAllAsync(
                OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.Question,
                _disposeCts.Token,
                "abort",
                direct: true,
                routePlan: CreateTranscriptBoundaryRepairPlan(),
                mutationLockAlreadyHeld: true).ConfigureAwait(false);
            mutation.ThrowIfTerminalBoundaryCrossed();
            _terminalPhase = RuntimeTerminalPhase.Closed;
            if (_serverLease?.GlobalEventHub is null)
            {
                EnsureAdvancedPollingLoop();
            }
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

    public async Task SetModelAsync(OpenCodeModelSelection selection, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);
        var variant = ResolveSelectedModelVariant(selection, _preferredModel?.Variant ?? Capabilities.CurrentModel?.Variant);
        _preferredModel = new OpenCodeModelSelection(selection.ProviderId, selection.ModelId, variant);
        _hasExplicitPreferredModel = true;
        UpdateCapabilitiesFromMessages(Messages);
        NotifyChanged(OpenCodeSessionChangeKind.Capabilities);
    }

    public async Task SetVariantAsync(string? variant, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);
        var model = _preferredModel ?? Capabilities.CurrentModel;
        _preferredModel = model is null
            ? null
            : new OpenCodeModelSelection(
                model.ProviderId,
                model.ModelId,
                ResolveSelectedModelVariant(new OpenCodeModelSelection(model.ProviderId, model.ModelId, variant), null));
        _hasExplicitPreferredModel = _preferredModel is not null;
        UpdateCapabilitiesFromMessages(Messages);
        NotifyChanged(OpenCodeSessionChangeKind.Capabilities);
    }

    public async Task SetAgentAsync(string agentName, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(agentName))
        {
            throw new ArgumentException("Agent name is required.", nameof(agentName));
        }

        _preferredAgent = agentName.Trim();
        _hasExplicitPreferredAgent = true;
        Capabilities = Capabilities with { CurrentAgent = _preferredAgent };
        NotifyChanged(OpenCodeSessionChangeKind.Capabilities);
    }

    public async Task ExecuteCommandAsync(OpenCodeCommandInvocation invocation, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);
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

        var agent = string.IsNullOrWhiteSpace(invocation.Agent) ? GetExecutableCurrentAgent() : invocation.Agent;
        if (!string.IsNullOrWhiteSpace(agent))
        {
            body["agent"] = agent;
        }

        var model = invocation.Model ?? GetExecutableCurrentModel();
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
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);
        ArgumentNullException.ThrowIfNull(invocation);
        await EnsureActiveSessionAsync(cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(invocation.Command))
        {
            throw new ArgumentException("Shell command is required.", nameof(invocation));
        }

        var agent = string.IsNullOrWhiteSpace(invocation.Agent) ? GetExecutableCurrentAgent() : invocation.Agent.Trim();
        agent = string.IsNullOrWhiteSpace(agent) ? GetDefaultExecutableAgent() : agent;
        if (string.IsNullOrWhiteSpace(agent))
        {
            throw new InvalidOperationException("Shell command execution requires an available primary agent.");
        }

        SetState(OpenCodeSessionState.Running, "Running shell command...");
        var body = new Dictionary<string, object?>
        {
            ["agent"] = agent,
            ["command"] = invocation.Command,
        };

        var model = invocation.Model ?? GetExecutableCurrentModel();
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

    public async Task<OpenCodeCompactedTranscriptRange> RecallCompactedRangeAsync(OpenCodeCompactionArchiveDescriptor descriptor, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        EnsureActiveSession();
        ArgumentNullException.ThrowIfNull(descriptor);
        var window = TranscriptWindow;
        if (!window.IsArchiveEligible || string.IsNullOrWhiteSpace(window.SourceGeneration))
        {
            throw new InvalidOperationException("The current transcript window is not eligible for archive recall.");
        }

        var query = $"marker={Uri.EscapeDataString(descriptor.MarkerId)}"
                    + $"&message_id={Uri.EscapeDataString(descriptor.MarkerId)}"
                    + $"&source_generation={Uri.EscapeDataString(window.SourceGeneration)}"
                    + $"&archive_id={Uri.EscapeDataString(descriptor.ArchiveId)}"
                    + $"&archive_revision={Uri.EscapeDataString(descriptor.ArchiveRevision)}"
                    + $"&source_message_id={Uri.EscapeDataString(descriptor.SourceMessageId)}";
        if (!string.IsNullOrWhiteSpace(descriptor.TailStartMessageId))
        {
            query += $"&tail_start_id={Uri.EscapeDataString(descriptor.TailStartMessageId)}";
        }

        if (IsRouteUnsupported(_routeSupport.CompactionRecall))
        {
            throw new NotSupportedException("The active OpenCode runtime does not expose compacted transcript range recall.");
        }

        using var operationCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _disposeCts.Token);
        operationCts.CancelAfter(TranscriptWindowOperationTimeout);
        await _transcriptWindowOperationLock.WaitAsync(operationCts.Token).ConfigureAwait(false);
        try
        {
            using var document = await SendAndReadOptionalBoundedDocumentAsync(
                HttpMethod.Get,
                $"/session/{SessionId}/compacted_range?{query}",
                TranscriptWindowBodyLimitBytes,
                operationCts.Token).ConfigureAwait(false);
            if (document is null)
            {
                MarkCompactionRecallRouteUnsupported();
                throw new NotSupportedException("The active OpenCode runtime does not expose compacted transcript range recall.");
            }

            MarkCompactionRecallRouteSupported();
            var result = ParseCompactedTranscriptRange(document.RootElement, descriptor, window.SourceGeneration);
            var current = TranscriptWindow;
            if (!string.Equals(current.SourceGeneration, window.SourceGeneration, StringComparison.Ordinal)
                || !string.Equals(current.WindowRevision, window.WindowRevision, StringComparison.Ordinal)
                || !current.ArchiveDescriptors.Any(candidate => candidate == descriptor))
            {
                return new OpenCodeCompactedTranscriptRange(
                    new OpenCodeCompactionRangeReference(descriptor.MarkerId, descriptor.TailStartMessageId, descriptor.MarkerId),
                    Array.Empty<OpenCodeMessage>(),
                    false,
                    "Compacted transcript range became stale while loading.")
                {
                    Status = OpenCodeCompactedTranscriptRangeStatus.Stale,
                    SourceGeneration = current.SourceGeneration,
                    ArchiveId = descriptor.ArchiveId,
                    ArchiveRevision = descriptor.ArchiveRevision,
                };
            }

            return result;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested
                                                 && !_disposeCts.IsCancellationRequested
                                                 && operationCts.IsCancellationRequested)
        {
            throw new TimeoutException("OpenCode compacted transcript recall exceeded the 30 second safety deadline.");
        }
        finally
        {
            _transcriptWindowOperationLock.Release();
        }
    }

    public Task<OpenCodeRuntimeActionResult> ExecuteRuntimeActionAsync(OpenCodeRuntimeActionKind action, CancellationToken cancellationToken = default)
    {
        return ExecuteRuntimeActionAsync(new OpenCodeRuntimeActionInvocation(action), cancellationToken);
    }

    public async Task<OpenCodeRuntimeActionResult> ExecuteRuntimeActionAsync(OpenCodeRuntimeActionInvocation invocation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        ThrowIfDisposed();
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);
        EnsureActiveSession();

        var action = invocation.Kind;
        var actionOption = ResolveExecutableRuntimeAction(action);
        string? sourceMessageId = null;
        object? forkRequestBody = null;
        if (action == OpenCodeRuntimeActionKind.Undo)
        {
            sourceMessageId = ResolveRuntimeActionSourceMessageId(invocation);
        }
        else if (action == OpenCodeRuntimeActionKind.Fork)
        {
            var forkBoundaryMessageId = ResolveForkRuntimeActionBoundaryMessageId(invocation, out sourceMessageId);
            forkRequestBody = forkBoundaryMessageId is null ? null : new { messageID = forkBoundaryMessageId };
        }

        if (action == OpenCodeRuntimeActionKind.Share && _shareUri is not null)
        {
            return new OpenCodeRuntimeActionResult(action, "Share URL already exists.") { ShareUri = actionOption.ShareUri ?? _shareUri };
        }

        var model = GetRuntimeActionModel();
        var request = action switch
        {
            OpenCodeRuntimeActionKind.Compact when model is not null => (HttpMethod.Post, $"/session/{SessionId}/summarize", (object?)new { providerID = model.ProviderId, modelID = model.ModelId }),
            OpenCodeRuntimeActionKind.Compact => throw new InvalidOperationException("A selected model is required to compact the active session."),
            OpenCodeRuntimeActionKind.Undo => (HttpMethod.Post, $"/session/{SessionId}/revert", (object?)new { messageID = sourceMessageId }),
            OpenCodeRuntimeActionKind.Redo => (HttpMethod.Post, $"/session/{SessionId}/unrevert", (object?)new { }),
            OpenCodeRuntimeActionKind.Fork => (HttpMethod.Post, $"/session/{SessionId}/fork", forkRequestBody),
            OpenCodeRuntimeActionKind.Share => (HttpMethod.Post, $"/session/{SessionId}/share", (object?)new { }),
            OpenCodeRuntimeActionKind.Unshare => (HttpMethod.Delete, $"/session/{SessionId}/share", (object?)null),
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
        };

        try
        {
            var forkParentSessionId = action == OpenCodeRuntimeActionKind.Fork ? SessionId : null;
            cancellationToken.ThrowIfCancellationRequested();
            using var document = await SendAndReadDocumentAsync(request.Item1, request.Item2, request.Item3, _disposeCts.Token).ConfigureAwait(false);
            if (action is OpenCodeRuntimeActionKind.Undo or OpenCodeRuntimeActionKind.Redo)
            {
                await ApplyAcceptedRuntimeRevertCursorAsync(action == OpenCodeRuntimeActionKind.Undo ? sourceMessageId : null).ConfigureAwait(false);
            }

            QueueRefresh(
                OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.Capabilities,
                "runtime-action",
                CreateRuntimeActionRefreshPlan(action));
            return ParseRuntimeActionResult(action, document.RootElement, forkParentSessionId, sourceMessageId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await RecoverFromCommandFailureAsync(
                ex,
                OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.Capabilities,
                cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    private async Task ApplyAcceptedRuntimeRevertCursorAsync(string? revertMessageId)
    {
        ITimer? pendingChildTaskActivityTimer = null;
        try
        {
            await _stateLock.WaitAsync().ConfigureAwait(false);
            try
            {
                pendingChildTaskActivityTimer = InvalidatePendingChildTaskActivity();
                _revertMessageId = string.IsNullOrWhiteSpace(revertMessageId) ? null : revertMessageId;
                RebuildCombinedState();
                UpdateCapabilitiesFromMessages(Messages);
            }
            finally
            {
                _stateLock.Release();
            }
        }
        finally
        {
            await DrainPendingChildTaskActivityTimerAsync(pendingChildTaskActivityTimer).ConfigureAwait(false);
            await DrainChildTaskActivityInitializationsAsync().ConfigureAwait(false);
        }

        NotifyChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Capabilities);
    }

    public async Task<IReadOnlyList<OpenCodeSessionCatalogItem>> ListSessionsAsync(
        OpenCodeSessionCatalogQuery? query = null,
        CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        EnsureRuntimeInitialized();

        if (IsRouteUnsupported(_routeSupport.SessionCatalog))
        {
            throw new NotSupportedException("The active OpenCode runtime does not expose session catalog listing.");
        }

        using var document = await SendAndReadOptionalDocumentAsync(HttpMethod.Get, "/session", null, cancellationToken).ConfigureAwait(false);
        if (document is null)
        {
            MarkSessionCatalogRouteUnsupported();
            throw new NotSupportedException("The active OpenCode runtime does not expose session catalog listing.");
        }

        MarkSessionCatalogRouteSupported();
        await StartCatalogGlobalEventSubscriptionIfNeededAsync(cancellationToken).ConfigureAwait(false);
        var items = ParseSessionCatalogItems(document.RootElement, _requestWorkspacePath, _workspaceIdentityComparer, _usesExplicitServerWorkspacePath);
        if (query is null)
        {
            return items;
        }

        var filtered = items.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(query.SearchText))
        {
            var search = query.SearchText.Trim();
            filtered = filtered.Where(item =>
                item.Reference.SessionId.Contains(search, StringComparison.OrdinalIgnoreCase)
                || (item.Reference.Title?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                || (item.Reference.Description?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        if (query.Limit is > 0)
        {
            filtered = filtered.Take(query.Limit.Value);
        }

        return filtered.ToReadOnly();
    }

    public async Task<OpenCodeSessionCatalogItem?> GetSessionAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        EnsureRuntimeInitialized();
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            throw new ArgumentException("Session id is required.", nameof(sessionId));
        }

        using var document = await SendAndReadOptionalDocumentAsync(HttpMethod.Get, $"/session/{Uri.EscapeDataString(sessionId.Trim())}", null, cancellationToken).ConfigureAwait(false);
        if (document is null)
        {
            return null;
        }

        MarkSessionCatalogRouteSupported();
        await StartCatalogGlobalEventSubscriptionIfNeededAsync(cancellationToken).ConfigureAwait(false);
        var item = ParseSessionCatalogItem(document.RootElement, null, null, null);
        return IsSessionCatalogItemInWorkspace(item) ? item : null;
    }

    public async Task<IReadOnlyList<OpenCodeSessionReference>> ListChildSessionsAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        EnsureRuntimeInitialized();
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            throw new ArgumentException("Session id is required.", nameof(sessionId));
        }

        var normalizedSessionId = sessionId.Trim();
        var routeChildren = await LoadChildSessionReferencesAsync(normalizedSessionId, failClosed: true, cancellationToken).ConfigureAwait(false);
        if (HasActiveSession && string.Equals(normalizedSessionId, SessionId, StringComparison.Ordinal))
        {
            return MergeChildSessionReferences(routeChildren, ExtractChildSessionReferences(_liveMessages, normalizedSessionId));
        }

        return routeChildren;
    }

    private string ResolveRuntimeActionSourceMessageId(OpenCodeRuntimeActionInvocation invocation)
    {
        var visibleLiveUserMessages = GetVisibleUserMessages(_liveMessages);
        if (!string.IsNullOrWhiteSpace(invocation.SourceMessageId))
        {
            var sourceMessageId = invocation.SourceMessageId.Trim();
            if (visibleLiveUserMessages.Any(message => string.Equals(message.Id, sourceMessageId, StringComparison.Ordinal)))
            {
                return sourceMessageId;
            }

            throw new InvalidOperationException("The selected source message is not a current live user message in the active session.");
        }

        var message = visibleLiveUserMessages.LastOrDefault();
        if (message is null)
        {
            throw new InvalidOperationException("There is no current live user message for the selected runtime action in the active session.");
        }

        return message.Id;
    }

    private string? ResolveForkRuntimeActionBoundaryMessageId(OpenCodeRuntimeActionInvocation invocation, out string? resultSourceMessageId)
    {
        resultSourceMessageId = null;
        var visibleLiveUserMessages = GetVisibleUserMessages(_liveMessages);
        if (!string.IsNullOrWhiteSpace(invocation.SourceMessageId))
        {
            var sourceMessageId = invocation.SourceMessageId.Trim();
            if (visibleLiveUserMessages.Any(message => string.Equals(message.Id, sourceMessageId, StringComparison.Ordinal)))
            {
                resultSourceMessageId = sourceMessageId;
                return sourceMessageId;
            }

            throw new InvalidOperationException("The selected source message is not a current live user message in the active session.");
        }

        if (visibleLiveUserMessages.Count == 0)
        {
            throw new InvalidOperationException("There is no current live user message for the selected runtime action in the active session.");
        }

        return string.IsNullOrWhiteSpace(_revertMessageId) ? null : _revertMessageId.Trim();
    }

    private OpenCodeModelSelection? GetRuntimeActionModel()
    {
        if (Capabilities.AvailableModels.Count == 0)
        {
            return null;
        }

        if (_hasExplicitPreferredModel && _preferredModel is not null)
        {
            var preferred = Capabilities.AvailableModels.FirstOrDefault(model => IsSameModel(model, _preferredModel));
            return preferred is null
                ? null
                : new OpenCodeModelSelection(preferred.ProviderId, preferred.ModelId, ResolveAvailableVariant(preferred, _preferredModel.Variant));
        }

        if (Capabilities.CurrentModel is not null
            && Capabilities.AvailableModels.Any(model => IsSameModel(model, Capabilities.CurrentModel)))
        {
            return Capabilities.CurrentModel;
        }

        var fallback = Capabilities.AvailableModels.FirstOrDefault();
        return fallback is null ? null : new OpenCodeModelSelection(fallback.ProviderId, fallback.ModelId, fallback.Variants.FirstOrDefault());
    }

    private OpenCodeModelSelection? GetExecutableCurrentModel()
    {
        if (Capabilities.AvailableModels.Count == 0)
        {
            return null;
        }

        var model = (_hasExplicitPreferredModel ? _preferredModel : null) ?? Capabilities.CurrentModel;
        if (model is null)
        {
            return null;
        }

        var selected = Capabilities.AvailableModels.FirstOrDefault(option => IsSameModel(option, model));
        return selected is null
            ? null
            : new OpenCodeModelSelection(selected.ProviderId, selected.ModelId, ResolveAvailableVariant(selected, model.Variant));
    }

    private string? GetExecutableCurrentAgent()
    {
        var agent = _hasExplicitPreferredAgent ? _preferredAgent : Capabilities.CurrentAgent;
        if (string.IsNullOrWhiteSpace(agent))
        {
            return null;
        }

        return Capabilities.AvailableAgents.Any(option => option.IsPrimarySelectable && string.Equals(option.Name, agent, StringComparison.OrdinalIgnoreCase))
            ? agent
            : null;
    }

    private string? GetDefaultExecutableAgent()
    {
        return Capabilities.AvailableAgents.FirstOrDefault(option => option.IsPrimarySelectable)?.Name;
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

    public async Task RespondToApprovalAsync(OpenCodeApprovalDecision decision, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);
        ArgumentNullException.ThrowIfNull(decision);
        EnsureActiveSession();

        if (_restoredPendingApproval is not null
            && string.Equals(_restoredPendingApproval.RequestId, decision.RequestId, StringComparison.Ordinal))
        {
            var request = _restoredPendingApproval;
            _restoredPendingApproval = null;
            RebuildCombinedState();
            SetState(OpenCodeSessionState.Ready, "Ready");
            if (request is not null)
            {
                await RecordApprovalDecisionAsync(request, decision, cancellationToken).ConfigureAwait(false);
            }

            await CaptureRecoverableBoundaryAsync(cancellationToken).ConfigureAwait(false);
            NotifyChanged(OpenCodeSessionChangeKind.Transcript);
            NotifyChanged(OpenCodeSessionChangeKind.Approval);
            NotifyChanged(OpenCodeSessionChangeKind.State);
            return;
        }

        EnsureCurrentPendingApprovalRequest(decision.RequestId);
        var pendingApproval = _livePendingApproval!;

        var reply = MapApprovalReplyToSidecarReply(decision.Reply);

        InteractionResponseKey? responseClaim = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            responseClaim = await ClaimInteractionResponseAsync("permission", pendingApproval.SessionId, decision.RequestId, cancellationToken).ConfigureAwait(false);
            await SendAsync(HttpMethod.Post, $"/permission/{decision.RequestId}/reply", new
            {
                reply,
                message = decision.Message ?? string.Empty,
            }, _disposeCts.Token).ConfigureAwait(false);
            mutation.ThrowIfTerminalBoundaryCrossed();
            await RecordApprovalDecisionAsync(pendingApproval, decision, CancellationToken.None).ConfigureAwait(false);
            var changedKind = await ClearResolvedLiveOperatorStateAsync(decision.RequestId, questionRequestId: null, _disposeCts.Token).ConfigureAwait(false);
            if (changedKind != OpenCodeSessionChangeKind.None)
            {
                NotifyChanged(changedKind);
            }

            QueueRefresh(OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.State, "operator-reply", CreateRefreshPlan(RuntimeRefreshPlanKind.TargetedApprovalQuestion));
            if (_serverLease?.GlobalEventHub is null)
            {
                EnsureAdvancedPollingLoop();
            }
        }
        catch (OperationCanceledException)
        {
            if (responseClaim is { } claim)
            {
                if (await ReconcileCancelledInteractionResponseAsync(claim).ConfigureAwait(false))
                {
                    await RecordApprovalDecisionAsync(pendingApproval, decision, CancellationToken.None).ConfigureAwait(false);
                }
            }

            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (responseClaim is { } claim
                && await ReconcileCancelledInteractionResponseAsync(claim).ConfigureAwait(false))
            {
                mutation.ThrowIfTerminalBoundaryCrossed();
                await RecordApprovalDecisionAsync(pendingApproval, decision, CancellationToken.None).ConfigureAwait(false);
                return;
            }

            await RecoverFromCommandFailureAsync(
                ex,
                OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.State,
                cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    private static string MapApprovalReplyToSidecarReply(OpenCodeApprovalReply reply)
    {
        return reply switch
        {
            OpenCodeApprovalReply.Once => "once",
            OpenCodeApprovalReply.Always => "once",
            OpenCodeApprovalReply.Reject => "reject",
            _ => throw new ArgumentOutOfRangeException(nameof(reply)),
        };
    }

    public async Task RespondToQuestionAsync(OpenCodeQuestionResponse response, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);
        ArgumentNullException.ThrowIfNull(response);
        EnsureActiveSession();

        if (_restoredPendingQuestion is not null
            && string.Equals(_restoredPendingQuestion.RequestId, response.RequestId, StringComparison.Ordinal))
        {
            _restoredPendingQuestion = null;
            RebuildCombinedState();
            SetState(OpenCodeSessionState.Ready, "Ready");
            await CaptureRecoverableBoundaryAsync(cancellationToken).ConfigureAwait(false);
            NotifyChanged(OpenCodeSessionChangeKind.Transcript);
            NotifyChanged(OpenCodeSessionChangeKind.Question);
            NotifyChanged(OpenCodeSessionChangeKind.State);
            return;
        }

        EnsureCurrentPendingQuestionRequest(response.RequestId);

        InteractionResponseKey? responseClaim = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            responseClaim = await ClaimInteractionResponseAsync("question", _livePendingQuestion!.SessionId, response.RequestId, cancellationToken).ConfigureAwait(false);
            await SendAsync(HttpMethod.Post, $"/question/{response.RequestId}/reply", new
            {
                answers = response.Answers,
            }, _disposeCts.Token).ConfigureAwait(false);
            mutation.ThrowIfTerminalBoundaryCrossed();
            var changedKind = await ClearResolvedLiveOperatorStateAsync(approvalRequestId: null, response.RequestId, _disposeCts.Token).ConfigureAwait(false);
            if (changedKind != OpenCodeSessionChangeKind.None)
            {
                NotifyChanged(changedKind);
            }

            QueueRefresh(OpenCodeSessionChangeKind.Question | OpenCodeSessionChangeKind.State, "operator-reply", CreateRefreshPlan(RuntimeRefreshPlanKind.TargetedApprovalQuestion));
            if (_serverLease?.GlobalEventHub is null)
            {
                EnsureAdvancedPollingLoop();
            }
        }
        catch (OperationCanceledException)
        {
            if (responseClaim is { } claim)
            {
                _ = await ReconcileCancelledInteractionResponseAsync(claim).ConfigureAwait(false);
            }

            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (responseClaim is { } claim
                && await ReconcileCancelledInteractionResponseAsync(claim).ConfigureAwait(false))
            {
                return;
            }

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
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);
        EnsureActiveSession();

        if (_restoredPendingQuestion is not null
            && string.Equals(_restoredPendingQuestion.RequestId, requestId, StringComparison.Ordinal))
        {
            _restoredPendingQuestion = null;
            RebuildCombinedState();
            SetState(OpenCodeSessionState.Ready, "Ready");
            await CaptureRecoverableBoundaryAsync(cancellationToken).ConfigureAwait(false);
            NotifyChanged(OpenCodeSessionChangeKind.Transcript);
            NotifyChanged(OpenCodeSessionChangeKind.Question);
            NotifyChanged(OpenCodeSessionChangeKind.State);
            return;
        }

        EnsureCurrentPendingQuestionRequest(requestId);

        InteractionResponseKey? responseClaim = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            responseClaim = await ClaimInteractionResponseAsync("question", _livePendingQuestion!.SessionId, requestId, cancellationToken).ConfigureAwait(false);
            await SendAsync(HttpMethod.Post, $"/question/{requestId}/reject", null, _disposeCts.Token).ConfigureAwait(false);
            mutation.ThrowIfTerminalBoundaryCrossed();
            var changedKind = await ClearResolvedLiveOperatorStateAsync(approvalRequestId: null, requestId, _disposeCts.Token).ConfigureAwait(false);
            if (changedKind != OpenCodeSessionChangeKind.None)
            {
                NotifyChanged(changedKind);
            }

            QueueRefresh(OpenCodeSessionChangeKind.Question | OpenCodeSessionChangeKind.State, "operator-reply", CreateRefreshPlan(RuntimeRefreshPlanKind.TargetedApprovalQuestion));
            if (_serverLease?.GlobalEventHub is null)
            {
                EnsureAdvancedPollingLoop();
            }
        }
        catch (OperationCanceledException)
        {
            if (responseClaim is { } claim)
            {
                _ = await ReconcileCancelledInteractionResponseAsync(claim).ConfigureAwait(false);
            }

            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (responseClaim is { } claim
                && await ReconcileCancelledInteractionResponseAsync(claim).ConfigureAwait(false))
            {
                mutation.ThrowIfTerminalBoundaryCrossed();
                return;
            }

            await RecoverFromCommandFailureAsync(
                ex,
                OpenCodeSessionChangeKind.Question | OpenCodeSessionChangeKind.State,
                cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    private async Task<OpenCodeSessionChangeKind> ClearResolvedLiveOperatorStateAsync(
        string? approvalRequestId,
        string? questionRequestId,
        CancellationToken cancellationToken)
    {
        var changedKind = OpenCodeSessionChangeKind.None;
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _operatorStateRevision++;
            if (!string.IsNullOrWhiteSpace(approvalRequestId)
                && _livePendingApproval is { } approval
                && string.Equals(approval.RequestId, approvalRequestId, StringComparison.Ordinal)
                && string.Equals(approval.SessionId, SessionId, StringComparison.Ordinal))
            {
                _livePendingApproval = null;
                changedKind |= OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.State;
            }

            if (!string.IsNullOrWhiteSpace(questionRequestId)
                && _livePendingQuestion is { } question
                && string.Equals(question.RequestId, questionRequestId, StringComparison.Ordinal)
                && string.Equals(question.SessionId, SessionId, StringComparison.Ordinal))
            {
                _livePendingQuestion = null;
                changedKind |= OpenCodeSessionChangeKind.Question | OpenCodeSessionChangeKind.State;
            }

            if (changedKind != OpenCodeSessionChangeKind.None)
            {
                RebuildCombinedState();
                var currentStatus = _retryAttempt.HasValue
                    ? new UpstreamSessionStatus("retry", _retryAttempt, _retryMessage)
                    : _upstreamBusy
                        ? new UpstreamSessionStatus("busy")
                        : IdleStatus;
                changedKind |= ApplyStatus(currentStatus, out _);
            }
        }
        finally
        {
            _stateLock.Release();
        }

        if ((changedKind & OpenCodeSessionChangeKind.Approval) != 0)
        {
            RetireInteractionRequestRevision("permission", SessionId, approvalRequestId!);
        }

        if ((changedKind & OpenCodeSessionChangeKind.Question) != 0)
        {
            RetireInteractionRequestRevision("question", SessionId, questionRequestId!);
        }

        return changedKind;
    }

    private void EnsureCurrentPendingApprovalRequest(string requestId)
    {
        if (string.IsNullOrWhiteSpace(requestId)
            || _livePendingApproval is null
            || !string.Equals(_livePendingApproval.RequestId, requestId, StringComparison.Ordinal)
            || !string.Equals(_livePendingApproval.SessionId, SessionId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The approval request is not pending for the active OpenCode session.");
        }
    }

    private void EnsureCurrentPendingQuestionRequest(string requestId)
    {
        if (string.IsNullOrWhiteSpace(requestId)
            || _livePendingQuestion is null
            || !string.Equals(_livePendingQuestion.RequestId, requestId, StringComparison.Ordinal)
            || !string.Equals(_livePendingQuestion.SessionId, SessionId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The question request is not pending for the active OpenCode session.");
        }
    }

    private async Task<InteractionResponseKey> ClaimInteractionResponseAsync(
        string kind,
        string sessionId,
        string requestId,
        CancellationToken cancellationToken,
        bool requirePending = true)
    {
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (requirePending)
            {
                var pending = kind == "permission"
                    ? _livePendingApproval is { } approval
                      && string.Equals(approval.SessionId, sessionId, StringComparison.Ordinal)
                      && string.Equals(approval.RequestId, requestId, StringComparison.Ordinal)
                      || _liveRoutedChildPendingApprovals.Any(approval =>
                          string.Equals(approval.SessionId, sessionId, StringComparison.Ordinal)
                          && string.Equals(approval.RequestId, requestId, StringComparison.Ordinal))
                    : _livePendingQuestion is { } question
                      && string.Equals(question.SessionId, sessionId, StringComparison.Ordinal)
                      && string.Equals(question.RequestId, requestId, StringComparison.Ordinal)
                      || _liveRoutedChildPendingQuestions.Any(question =>
                          string.Equals(question.SessionId, sessionId, StringComparison.Ordinal)
                          && string.Equals(question.RequestId, requestId, StringComparison.Ordinal));
                if (!pending)
                {
                    throw new InvalidOperationException("The exact interaction request is no longer pending.");
                }
            }

            lock (_interactionResponseSync)
            {
            var revisionKey = (kind, sessionId, requestId);
            if (!_interactionRequestRevisions.TryGetValue(revisionKey, out var revision))
            {
                    throw new InvalidOperationException("The exact interaction request revision is not authoritative.");
            }

            var key = new InteractionResponseKey(
                kind,
                sessionId,
                requestId,
                Interlocked.Read(ref _refreshGeneration),
                revision.Revision);
            if (!_attemptedInteractionResponses.Add(key))
            {
                throw new InvalidOperationException("The exact interaction response has already been sent or has an unknown outcome; it will not be posted again.");
            }

            return key;
            }
        }
        finally
        {
            _stateLock.Release();
        }
    }

    private async Task<bool> ReconcileCancelledInteractionResponseAsync(InteractionResponseKey claim)
    {
        await TryApplyOperatorSafetyRoutesImmediatelyAsync(CancellationToken.None).ConfigureAwait(false);
        if (claim.RefreshGeneration != Interlocked.Read(ref _refreshGeneration))
        {
            return false;
        }

        lock (_interactionResponseSync)
        {
            return !_interactionRequestRevisions.TryGetValue((claim.Kind, claim.SessionId, claim.RequestId), out var current)
                   || current.Revision != claim.RequestRevision;
        }
    }

    private void UpdateInteractionRequestRevisions(
        IReadOnlyList<OpenCodeApprovalRequest>? approvals,
        IReadOnlyList<OpenCodeQuestionRequest>? questions)
    {
        lock (_interactionResponseSync)
        {
            UpdateInteractionRequestRevisionsLocked(
                "permission",
                approvals?.Select(request => (request.SessionId, request.RequestId, JsonSerializer.Serialize(request))).ToArray());
            UpdateInteractionRequestRevisionsLocked(
                "question",
                questions?.Select(request => (request.SessionId, request.RequestId, JsonSerializer.Serialize(request))).ToArray());
        }
    }

    private void UpdateInteractionRequestRevisionsLocked(
        string kind,
        IReadOnlyList<(string SessionId, string RequestId, string Fingerprint)>? requests)
    {
        if (requests is null)
        {
            return;
        }

        var current = requests
            .GroupBy(static request => (request.SessionId, request.RequestId))
            .ToDictionary(static group => group.Key, static group => group.Last().Fingerprint);
        foreach (var key in _interactionRequestRevisions.Keys.Where(key => key.Kind == kind).ToArray())
        {
            if (!current.ContainsKey((key.SessionId, key.RequestId)))
            {
                _interactionRequestRevisions.Remove(key);
            }
        }

        foreach (var request in current)
        {
            var key = (kind, request.Key.SessionId, request.Key.RequestId);
            if (!_interactionRequestRevisions.TryGetValue(key, out var existing)
                || existing.Terminal
                || !string.Equals(existing.Fingerprint, request.Value, StringComparison.Ordinal))
            {
                _interactionRequestRevisions[key] = new InteractionRevisionState(request.Value, ++_interactionRequestRevisionSequence, Terminal: false);
            }
        }
    }

    private void ObserveInteractionEvent(string type, JsonElement properties)
    {
        var kind = IsPermissionSseEventType(type) ? "permission" : "question";
        var sessionId = GetOptionalString(properties, "sessionID");
        var requestId = GetOptionalString(properties, "requestID") ?? GetOptionalString(properties, "id");
        if (string.IsNullOrWhiteSpace(sessionId) || string.IsNullOrWhiteSpace(requestId))
        {
            return;
        }

        var terminal = type is "permission.replied" or "question.replied" or "question.rejected";
        var fingerprint = terminal ? string.Empty : properties.GetRawText();
        lock (_interactionResponseSync)
        {
            var key = (kind, sessionId, requestId);
            if (terminal)
            {
                if (_interactionRequestRevisions.TryGetValue(key, out var existing))
                {
                    _interactionRequestRevisions[key] = existing with { Terminal = true };
                }
                else
                {
                    _interactionRequestRevisions[key] = new InteractionRevisionState(string.Empty, ++_interactionRequestRevisionSequence, Terminal: true);
                }

                return;
            }

            if (!_interactionRequestRevisions.TryGetValue(key, out var current)
                || current.Terminal
                || !string.Equals(current.Fingerprint, fingerprint, StringComparison.Ordinal))
            {
                _interactionRequestRevisions[key] = new InteractionRevisionState(fingerprint, ++_interactionRequestRevisionSequence, Terminal: false);
            }
        }
    }

    private void RetireInteractionRequestRevision(string kind, string sessionId, string requestId)
    {
        lock (_interactionResponseSync)
        {
            _interactionRequestRevisions.Remove((kind, sessionId, requestId));
        }
    }

    private void PruneInteractionResponseClaims(
        IReadOnlyList<OpenCodeApprovalRequest>? approvals,
        IReadOnlyList<OpenCodeQuestionRequest>? questions,
        long refreshGeneration)
    {
        HashSet<(string SessionId, string RequestId)>? currentApprovals = approvals?
            .Select(static request => (request.SessionId, request.RequestId))
            .ToHashSet();
        HashSet<(string SessionId, string RequestId)>? currentQuestions = questions?
            .Select(static request => (request.SessionId, request.RequestId))
            .ToHashSet();
        lock (_interactionResponseSync)
        {
            _attemptedInteractionResponses.RemoveWhere(claim =>
                claim.RefreshGeneration == refreshGeneration
                && (claim.Kind == "permission" ? currentApprovals is not null : currentQuestions is not null)
                && (!_interactionRequestRevisions.TryGetValue((claim.Kind, claim.SessionId, claim.RequestId), out var currentRevision)
                    || currentRevision.Revision != claim.RequestRevision));
        }
    }

    public async Task RespondToRoutedApprovalAsync(
        OpenCodeApprovalRequest request,
        OpenCodeApprovalDecision decision,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(decision);
        if (!string.Equals(request.RequestId, decision.RequestId, StringComparison.Ordinal))
        {
            throw new ArgumentException("The approval decision must target the supplied approval request.", nameof(decision));
        }

        if (string.Equals(request.SessionId, SessionId, StringComparison.Ordinal))
        {
            await RespondToApprovalAsync(decision, cancellationToken).ConfigureAwait(false);
            return;
        }

        ThrowIfDisposed();
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);
        EnsureActiveSession();
        EnsureCurrentRoutedChildApprovalRequest(request);

        var reply = MapApprovalReplyToSidecarReply(decision.Reply);
        InteractionResponseKey? responseClaim = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            responseClaim = await ClaimInteractionResponseAsync("permission", request.SessionId, decision.RequestId, cancellationToken).ConfigureAwait(false);
            await SendAsync(HttpMethod.Post, $"/permission/{decision.RequestId}/reply", new
            {
                reply,
                message = decision.Message ?? string.Empty,
            }, _disposeCts.Token).ConfigureAwait(false);
            mutation.ThrowIfTerminalBoundaryCrossed();
            await RecordApprovalDecisionAsync(request, decision, CancellationToken.None).ConfigureAwait(false);
            var changedKind = await ClearResolvedRoutedChildOperatorStateAsync(request, questionRequest: null, _disposeCts.Token).ConfigureAwait(false);
            if (changedKind != OpenCodeSessionChangeKind.None)
            {
                NotifyChanged(changedKind);
            }

            QueueRefresh(OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.State, "operator-reply", CreateRefreshPlan(RuntimeRefreshPlanKind.TargetedApprovalQuestion));
            if (_serverLease?.GlobalEventHub is null)
            {
                EnsureAdvancedPollingLoop();
            }
        }
        catch (OperationCanceledException)
        {
            if (responseClaim is { } claim)
            {
                if (await ReconcileCancelledInteractionResponseAsync(claim).ConfigureAwait(false))
                {
                    await RecordApprovalDecisionAsync(request, decision, CancellationToken.None).ConfigureAwait(false);
                }
            }

            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (responseClaim is { } claim
                && await ReconcileCancelledInteractionResponseAsync(claim).ConfigureAwait(false))
            {
                mutation.ThrowIfTerminalBoundaryCrossed();
                await RecordApprovalDecisionAsync(request, decision, CancellationToken.None).ConfigureAwait(false);
                return;
            }

            await RecoverFromCommandFailureAsync(
                ex,
                OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.State,
                cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    public async Task RespondToRoutedQuestionAsync(
        OpenCodeQuestionRequest request,
        OpenCodeQuestionResponse response,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(response);
        if (!string.Equals(request.RequestId, response.RequestId, StringComparison.Ordinal))
        {
            throw new ArgumentException("The question response must target the supplied question request.", nameof(response));
        }

        if (string.Equals(request.SessionId, SessionId, StringComparison.Ordinal))
        {
            await RespondToQuestionAsync(response, cancellationToken).ConfigureAwait(false);
            return;
        }

        ThrowIfDisposed();
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);
        EnsureActiveSession();
        EnsureCurrentRoutedChildQuestionRequest(request);

        InteractionResponseKey? responseClaim = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            responseClaim = await ClaimInteractionResponseAsync("question", request.SessionId, response.RequestId, cancellationToken).ConfigureAwait(false);
            await SendAsync(HttpMethod.Post, $"/question/{response.RequestId}/reply", new
            {
                answers = response.Answers,
            }, _disposeCts.Token).ConfigureAwait(false);
            mutation.ThrowIfTerminalBoundaryCrossed();
            var changedKind = await ClearResolvedRoutedChildOperatorStateAsync(approvalRequest: null, request, _disposeCts.Token).ConfigureAwait(false);
            if (changedKind != OpenCodeSessionChangeKind.None)
            {
                NotifyChanged(changedKind);
            }

            QueueRefresh(OpenCodeSessionChangeKind.Question | OpenCodeSessionChangeKind.State, "operator-reply", CreateRefreshPlan(RuntimeRefreshPlanKind.TargetedApprovalQuestion));
            if (_serverLease?.GlobalEventHub is null)
            {
                EnsureAdvancedPollingLoop();
            }
        }
        catch (OperationCanceledException)
        {
            if (responseClaim is { } claim)
            {
                _ = await ReconcileCancelledInteractionResponseAsync(claim).ConfigureAwait(false);
            }

            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (responseClaim is { } claim
                && await ReconcileCancelledInteractionResponseAsync(claim).ConfigureAwait(false))
            {
                mutation.ThrowIfTerminalBoundaryCrossed();
                return;
            }

            await RecoverFromCommandFailureAsync(
                ex,
                OpenCodeSessionChangeKind.Question | OpenCodeSessionChangeKind.State,
                cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    public async Task RejectRoutedQuestionAsync(OpenCodeQuestionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.Equals(request.SessionId, SessionId, StringComparison.Ordinal))
        {
            await RejectQuestionAsync(request.RequestId, cancellationToken).ConfigureAwait(false);
            return;
        }

        ThrowIfDisposed();
        using var mutation = await EnterSessionMutationAsync(cancellationToken).ConfigureAwait(false);
        EnsureActiveSession();
        EnsureCurrentRoutedChildQuestionRequest(request);

        InteractionResponseKey? responseClaim = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            responseClaim = await ClaimInteractionResponseAsync("question", request.SessionId, request.RequestId, cancellationToken).ConfigureAwait(false);
            await SendAsync(HttpMethod.Post, $"/question/{request.RequestId}/reject", null, _disposeCts.Token).ConfigureAwait(false);
            mutation.ThrowIfTerminalBoundaryCrossed();
            var changedKind = await ClearResolvedRoutedChildOperatorStateAsync(approvalRequest: null, request, _disposeCts.Token).ConfigureAwait(false);
            if (changedKind != OpenCodeSessionChangeKind.None)
            {
                NotifyChanged(changedKind);
            }

            QueueRefresh(OpenCodeSessionChangeKind.Question | OpenCodeSessionChangeKind.State, "operator-reply", CreateRefreshPlan(RuntimeRefreshPlanKind.TargetedApprovalQuestion));
            if (_serverLease?.GlobalEventHub is null)
            {
                EnsureAdvancedPollingLoop();
            }
        }
        catch (OperationCanceledException)
        {
            if (responseClaim is { } claim)
            {
                _ = await ReconcileCancelledInteractionResponseAsync(claim).ConfigureAwait(false);
            }

            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (responseClaim is { } claim
                && await ReconcileCancelledInteractionResponseAsync(claim).ConfigureAwait(false))
            {
                mutation.ThrowIfTerminalBoundaryCrossed();
                return;
            }

            await RecoverFromCommandFailureAsync(
                ex,
                OpenCodeSessionChangeKind.Question | OpenCodeSessionChangeKind.State,
                cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    private async Task<OpenCodeSessionChangeKind> ClearResolvedRoutedChildOperatorStateAsync(
        OpenCodeApprovalRequest? approvalRequest,
        OpenCodeQuestionRequest? questionRequest,
        CancellationToken cancellationToken)
    {
        var changedKind = OpenCodeSessionChangeKind.None;
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _operatorStateRevision++;
            if (approvalRequest is not null)
            {
                var remaining = _liveRoutedChildPendingApprovals
                    .Where(request => !SameRoutedApprovalRequest(request, approvalRequest))
                    .ToReadOnly();
                if (remaining.Count != _liveRoutedChildPendingApprovals.Count)
                {
                    _liveRoutedChildPendingApprovals = remaining;
                    changedKind |= OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.State;
                }
            }

            if (questionRequest is not null)
            {
                var remaining = _liveRoutedChildPendingQuestions
                    .Where(request => !SameRoutedQuestionRequest(request, questionRequest))
                    .ToReadOnly();
                if (remaining.Count != _liveRoutedChildPendingQuestions.Count)
                {
                    _liveRoutedChildPendingQuestions = remaining;
                    changedKind |= OpenCodeSessionChangeKind.Question | OpenCodeSessionChangeKind.State;
                }
            }

            if (changedKind != OpenCodeSessionChangeKind.None)
            {
                RefreshRoutedChildPendingInteractionOrder();
            }
        }
        finally
        {
            _stateLock.Release();
        }

        if ((changedKind & OpenCodeSessionChangeKind.Approval) != 0 && approvalRequest is not null)
        {
            RetireInteractionRequestRevision("permission", approvalRequest.SessionId, approvalRequest.RequestId);
        }

        if ((changedKind & OpenCodeSessionChangeKind.Question) != 0 && questionRequest is not null)
        {
            RetireInteractionRequestRevision("question", questionRequest.SessionId, questionRequest.RequestId);
        }

        return changedKind;
    }

    private OpenCodeSessionChangeKind RefilterRoutedChildPendingState()
    {
        var previousOrder = _liveRoutedChildPendingInteractionOrder;
        var filteredApprovals = SelectSafeRoutedChildApprovals(_liveRoutedChildPendingApprovals);
        var filteredQuestions = SelectSafeRoutedChildQuestions(_liveRoutedChildPendingQuestions);
        var approvalsChanged = !SameRoutedApprovalRequestSequence(_liveRoutedChildPendingApprovals, filteredApprovals);
        var questionsChanged = !SameRoutedQuestionRequestSequence(_liveRoutedChildPendingQuestions, filteredQuestions);

        if (approvalsChanged)
        {
            _liveRoutedChildPendingApprovals = filteredApprovals;
        }

        if (questionsChanged)
        {
            _liveRoutedChildPendingQuestions = filteredQuestions;
        }

        RefreshRoutedChildPendingInteractionOrder();
        var orderChanged = !SameRoutedPendingInteractionSequence(previousOrder, _liveRoutedChildPendingInteractionOrder);
        if (!approvalsChanged && !questionsChanged && !orderChanged)
        {
            return OpenCodeSessionChangeKind.None;
        }

        var changedKind = OpenCodeSessionChangeKind.State;
        if (approvalsChanged || orderChanged)
        {
            changedKind |= OpenCodeSessionChangeKind.Approval;
        }

        if (questionsChanged || orderChanged)
        {
            changedKind |= OpenCodeSessionChangeKind.Question;
        }

        return changedKind;
    }

    private static bool SameRoutedApprovalRequestSequence(
        IReadOnlyList<OpenCodeApprovalRequest> left,
        IReadOnlyList<OpenCodeApprovalRequest> right)
    {
        return left.Count == right.Count
            && left.Zip(right).All(pair => SameRoutedApprovalRequest(pair.First, pair.Second));
    }

    private static bool SameRoutedQuestionRequestSequence(
        IReadOnlyList<OpenCodeQuestionRequest> left,
        IReadOnlyList<OpenCodeQuestionRequest> right)
    {
        return left.Count == right.Count
            && left.Zip(right).All(pair => SameRoutedQuestionRequest(pair.First, pair.Second));
    }

    private static bool SameRoutedPendingInteractionSequence(
        IReadOnlyList<RuntimeRoutedPendingInteraction> left,
        IReadOnlyList<RuntimeRoutedPendingInteraction> right)
    {
        return left.Count == right.Count
            && left.Zip(right).All(pair => pair.First.Equals(pair.Second));
    }

    private void EnsureCurrentRoutedChildApprovalRequest(OpenCodeApprovalRequest request)
    {
        if (!SelectSafeRoutedChildApprovals(_liveRoutedChildPendingApprovals).Any(candidate => SameRoutedApprovalRequest(candidate, request)))
        {
            throw new InvalidOperationException("The approval request is not safely routed through an active child OpenCode session.");
        }
    }

    private void EnsureCurrentRoutedChildQuestionRequest(OpenCodeQuestionRequest request)
    {
        if (!SelectSafeRoutedChildQuestions(_liveRoutedChildPendingQuestions).Any(candidate => SameRoutedQuestionRequest(candidate, request)))
        {
            throw new InvalidOperationException("The question request is not safely routed through an active child OpenCode session.");
        }
    }

    private RuntimeRoutedPendingInteraction? ResolveFirstRoutedChildPendingInteraction()
    {
        return _liveRoutedChildPendingInteractionOrder.Count == 0
            ? null
            : _liveRoutedChildPendingInteractionOrder[0];
    }

    private void RefreshRoutedChildPendingInteractionOrder()
    {
        var approvalsBySession = _liveRoutedChildPendingApprovals
            .GroupBy(static request => request.SessionId, StringComparer.Ordinal)
            .ToDictionary(static group => group.Key, static group => group.ToArray(), StringComparer.Ordinal);
        var questionsBySession = _liveRoutedChildPendingQuestions
            .GroupBy(static request => request.SessionId, StringComparer.Ordinal)
            .ToDictionary(static group => group.Key, static group => group.ToArray(), StringComparer.Ordinal);
        var ordered = new List<RuntimeRoutedPendingInteraction>();
        foreach (var task in GetSafeActiveChildTasksInOrder())
        {
            var childSessionId = task.ChildSession.SessionId;
            if (approvalsBySession.TryGetValue(childSessionId, out var approvals))
            {
                ordered.AddRange(approvals.Select(static request => new RuntimeRoutedPendingInteraction(RuntimeRoutedPendingKind.Approval, request.SessionId, request.RequestId)));
            }

            if (questionsBySession.TryGetValue(childSessionId, out var questions))
            {
                ordered.AddRange(questions.Select(static request => new RuntimeRoutedPendingInteraction(RuntimeRoutedPendingKind.Question, request.SessionId, request.RequestId)));
            }
        }

        _liveRoutedChildPendingInteractionOrder = ordered.ToReadOnly();
    }

    private IReadOnlyList<OpenCodeApprovalRequest> SelectSafeRoutedChildApprovals(IReadOnlyList<OpenCodeApprovalRequest> requests)
    {
        return SelectSafeRoutedChildRequests(requests, IsSafeRoutedChildApprovalRequest, SameRoutedApprovalRequest);
    }

    private IReadOnlyList<OpenCodeQuestionRequest> SelectSafeRoutedChildQuestions(IReadOnlyList<OpenCodeQuestionRequest> requests)
    {
        return SelectSafeRoutedChildRequests(requests, IsSafeRoutedChildQuestionRequest, SameRoutedQuestionRequest);
    }

    private IReadOnlyList<TRequest> SelectSafeRoutedChildRequests<TRequest>(
        IReadOnlyList<TRequest> requests,
        Func<TRequest, OpenCodeSessionBoundTask, bool> isSafeMatch,
        Func<TRequest, TRequest, bool> sameRequest)
    {
        var safeTasks = GetSafeActiveChildTasksInOrder();
        if (safeTasks.Count == 0 || requests.Count == 0)
        {
            return Array.Empty<TRequest>();
        }

        var selected = new List<TRequest>();
        foreach (var task in safeTasks)
        {
            var matches = requests.Where(request => isSafeMatch(request, task)).ToArray();
            foreach (var match in matches)
            {
                if (selected.All(existing => !sameRequest(existing, match)))
                {
                    selected.Add(match);
                }
            }
        }

        return selected.ToReadOnly();
    }

    private IReadOnlyList<OpenCodeSessionBoundTask> GetSafeActiveChildTasksInOrder(bool includeResumedActivity = false)
    {
        var tasks = ExtractChildTaskLifecycles(_liveMessages, SessionId, Capabilities.ChildSessions)
            .Where(static lifecycle => lifecycle.IsActive)
            .Select(lifecycle => new OpenCodeSessionBoundTask(
                new OpenCodeSessionBoundTaskKey(lifecycle.ParentSessionId, lifecycle.SourceMessageId, lifecycle.ToolCallId),
                lifecycle.ChildSession,
                lifecycle.Status,
                null,
                null,
                null,
                null,
                lifecycle.Timestamp)
            {
                Authority = lifecycle.Authority,
                OriginAgent = lifecycle.OriginAgent,
                OriginBackground = lifecycle.OriginBackground,
                InputClassification = lifecycle.InputClassification,
                ChildTurnMessageId = lifecycle.ChildTurnMessageId,
                InvocationActivityAuthorized = lifecycle.InvocationActivityAuthorized,
            })
            .Where(task => IsSafeActiveChildTask(task, includeResumedActivity))
            .OrderBy(static task => task.Timestamp)
            .ToArray();

        return tasks
            .GroupBy(static task => task.TaskKey)
            .Where(static group => group.Select(task => task.ChildSession.SessionId).Distinct(StringComparer.Ordinal).Count() == 1)
            .Select(static group => group.Last())
            .GroupBy(static task => task.ChildSession.SessionId, StringComparer.Ordinal)
            .Where(static group => group.Count() == 1)
            .Select(static group => group.Single())
            .OrderBy(static task => task.Timestamp)
            .ToReadOnly();
    }

    private bool IsSafeActiveChildTask(OpenCodeSessionBoundTask task, bool includeResumedActivity = false)
    {
        return task.IsActive
            && (includeResumedActivity ? task.CanPublishInvocationActivity : task.CanPublishTaskEvents)
            && !string.IsNullOrWhiteSpace(SessionId)
            && !string.IsNullOrWhiteSpace(task.ChildSession.SessionId)
            && !string.Equals(task.ChildSession.SessionId, SessionId, StringComparison.Ordinal)
            && string.Equals(task.ParentSessionId, SessionId, StringComparison.Ordinal)
            && string.Equals(task.ChildSession.ParentSessionId, SessionId, StringComparison.Ordinal)
            && string.Equals(task.ChildSession.SourceMessageId, task.SourceMessageId, StringComparison.Ordinal)
            && string.Equals(task.ChildSession.SourceToolCallId, task.ToolCallId, StringComparison.Ordinal);
    }

    private static bool IsSafeRoutedChildApprovalRequest(OpenCodeApprovalRequest request, OpenCodeSessionBoundTask task)
    {
        return !string.IsNullOrWhiteSpace(request.RequestId)
            && string.Equals(request.SessionId, task.ChildSession.SessionId, StringComparison.Ordinal);
    }

    private static bool IsSafeRoutedChildQuestionRequest(OpenCodeQuestionRequest request, OpenCodeSessionBoundTask task)
    {
        return !string.IsNullOrWhiteSpace(request.RequestId)
            && string.Equals(request.SessionId, task.ChildSession.SessionId, StringComparison.Ordinal);
    }

    private static bool SameRoutedApprovalRequest(OpenCodeApprovalRequest left, OpenCodeApprovalRequest right)
    {
        return string.Equals(left.RequestId, right.RequestId, StringComparison.Ordinal)
            && string.Equals(left.SessionId, right.SessionId, StringComparison.Ordinal);
    }

    private static bool SameRoutedQuestionRequest(OpenCodeQuestionRequest left, OpenCodeQuestionRequest right)
    {
        return string.Equals(left.RequestId, right.RequestId, StringComparison.Ordinal)
            && string.Equals(left.SessionId, right.SessionId, StringComparison.Ordinal);
    }

    private static bool RoutedPendingInteractionMatches(RuntimeRoutedPendingInteraction interaction, OpenCodeApprovalRequest request)
    {
        return interaction.Kind == RuntimeRoutedPendingKind.Approval
            && string.Equals(interaction.SessionId, request.SessionId, StringComparison.Ordinal)
            && string.Equals(interaction.RequestId, request.RequestId, StringComparison.Ordinal);
    }

    private static bool RoutedPendingInteractionMatches(RuntimeRoutedPendingInteraction interaction, OpenCodeQuestionRequest request)
    {
        return interaction.Kind == RuntimeRoutedPendingKind.Question
            && string.Equals(interaction.SessionId, request.SessionId, StringComparison.Ordinal)
            && string.Equals(interaction.RequestId, request.RequestId, StringComparison.Ordinal);
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.CompareExchange(ref _disposeStarted, 1, 0) != 0)
        {
            await _disposeCompletion.Task.ConfigureAwait(false);
            return;
        }

        try
        {
            _mutationAdmissionCts.Cancel();
            StopObservers();
            await _sessionMutationLock.WaitAsync().ConfigureAwait(false);
            _disposed = true;
            _disposeCts.Cancel();
            await DrainScheduledStreamingDeltaFlushAsync().ConfigureAwait(false);
            var refreshTask = _refreshTask;
            if (refreshTask is not null)
            {
                try
                {
                    await refreshTask.ConfigureAwait(false);
                }
                catch
                {
                }
            }

            Task operatorSafetyTask;
            lock (_operatorSafetySync)
            {
                operatorSafetyTask = _operatorSafetyTask;
            }

            try
            {
                await operatorSafetyTask.ConfigureAwait(false);
            }
            catch
            {
            }

            var productSubscription = DetachEventLoopForSessionChange();
            if (productSubscription is not null)
            {
                try
                {
                    await productSubscription.DisposeAsync().ConfigureAwait(false);
                }
                catch
                {
                }
            }

            Task terminalTransitionTask;
            lock (_terminalTransitionSync)
            {
                terminalTransitionTask = _terminalTransitionTask;
            }

            try
            {
                await terminalTransitionTask.ConfigureAwait(false);
            }
            catch
            {
            }

            Task terminalSubscriptionDisposalTask;
            lock (_terminalSubscriptionDisposalSync)
            {
                _terminalSubscriptionDisposalClosed = true;
                terminalSubscriptionDisposalTask = _terminalSubscriptionDisposalTask;
            }

            try
            {
                await terminalSubscriptionDisposalTask.ConfigureAwait(false);
            }
            catch
            {
            }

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

            Task eventPersistenceTask;
            lock (_eventPersistenceSync)
            {
                _eventPersistenceClosed = true;
                eventPersistenceTask = _eventPersistenceTask;
            }

            try
            {
                await eventPersistenceTask.ConfigureAwait(false);
            }
            catch
            {
            }

            await _approvalHistoryOperationLock.WaitAsync().ConfigureAwait(false);
            _approvalHistoryOperationLock.Release();

            ITimer? pendingChildTaskActivityTimer;
            await _stateLock.WaitAsync().ConfigureAwait(false);
            try
            {
                pendingChildTaskActivityTimer = InvalidatePendingChildTaskActivity();
                ClearChildTaskActivitySummaries();
            }
            finally
            {
                _stateLock.Release();
            }

            await DrainPendingChildTaskActivityTimerAsync(pendingChildTaskActivityTimer).ConfigureAwait(false);
            await DrainChildTaskActivityInitializationsAsync().ConfigureAwait(false);
            await DisposeChildTaskAcquisitionAsync().ConfigureAwait(false);

        if (_diagnosticProtocolProbe is not null)
        {
            try
            {
                await _diagnosticProtocolProbe.DisposeAsync().ConfigureAwait(false);
            }
            catch
            {
            }
        }

            try
            {
                await DisposeCatalogGlobalEventSubscriptionAsync().ConfigureAwait(false);
            }
            catch
            {
            }

            if (_catalogGlobalEventTask is not null)
            {
                try
                {
                    await _catalogGlobalEventTask.ConfigureAwait(false);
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
            if (_serverLease is not null)
            {
                await _serverLease.DisposeAsync().ConfigureAwait(false);
            }

            _pendingLiveMessageIds.Clear();
            _pendingLivePartIdsByMessageId.Clear();
            _completedLiveStreamingPartIdsByMessageId.Clear();
            _optimisticRollbackMessageIds.Clear();
            _activePendingSubmittedPromptPreexistingMessageIds.Clear();
            _activeSubmittedPromptTurn = null;
            ClearActivePendingSubmittedPromptProvisionalAlias();
            _removedLiveMessageRevisions.Clear();
            _removedLivePartRevisionsByMessageId.Clear();
            _sessionLifecycleLock.Dispose();
            _refreshLock.Dispose();
            _transcriptWindowOperationLock.Dispose();
            _eventApplicationLock.Dispose();
            _approvalHistoryOperationLock.Dispose();
            _sessionMutationLock.Dispose();
            _stateLock.Dispose();
            _mutationAdmissionCts.Dispose();
            _disposeCts.Dispose();
            SetState(OpenCodeSessionState.Disposed, "Disposed");
        }
        catch (Exception exception)
        {
            _disposeCompletion.TrySetException(exception);
            throw;
        }
        finally
        {
            _disposeCompletion.TrySetResult();
        }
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
            await StartEventLoopIfNeededAsync(cancellationToken).ConfigureAwait(false);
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

    private async Task StartEventLoopIfNeededAsync(CancellationToken cancellationToken)
    {
        if (_serverLease?.GlobalEventHub is { } globalEventHub)
        {
            await StartCatalogGlobalEventSubscriptionIfNeededAsync(cancellationToken).ConfigureAwait(false);
            await StartGlobalEventSubscriptionIfNeededAsync(globalEventHub, cancellationToken).ConfigureAwait(false);
            return;
        }

        StartPerSessionEventLoopIfNeeded();
    }

    private async Task RefreshInitialSessionBaselineAsync(CancellationToken cancellationToken)
    {
        if (_serverLease?.GlobalEventHub is not { } globalEventHub)
        {
            await RefreshAllAsync(
                OpenCodeSessionChangeKind.Transcript,
                cancellationToken,
                mutationLockAlreadyHeld: true).ConfigureAwait(false);
            return;
        }

        string sessionId;
        long eventLoopGeneration;
        lock (_eventLoopSync)
        {
            sessionId = _eventLoopSessionId ?? SessionId;
            eventLoopGeneration = _eventLoopGeneration;
        }

        var connectionEpoch = globalEventHub.CaptureRouteObservation().ConnectionEpoch;
        if (connectionEpoch <= 0)
        {
            throw new InvalidOperationException("The managed global event hub did not establish a connection epoch before session baseline initialization.");
        }

        await EnsureGlobalConnectionBaselineAsync(sessionId, eventLoopGeneration, connectionEpoch, cancellationToken).ConfigureAwait(false);
    }

    private async Task EnsureGlobalConnectionBaselineAsync(
        string sessionId,
        long eventLoopGeneration,
        long connectionEpoch,
        CancellationToken cancellationToken)
    {
        TaskCompletionSource? ownerCompletion = null;
        Task baselineTask;
        lock (_globalConnectionBaselineSync)
        {
            if (_globalConnectionBaselineEventLoopGeneration == eventLoopGeneration
                && _globalConnectionBaselineEpoch == connectionEpoch)
            {
                baselineTask = _globalConnectionBaselineTask;
            }
            else
            {
                ownerCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                _globalConnectionBaselineEventLoopGeneration = eventLoopGeneration;
                _globalConnectionBaselineEpoch = connectionEpoch;
                _globalConnectionBaselineTask = baselineTask = ownerCompletion.Task;
            }
        }

        if (ownerCompletion is not null)
        {
            try
            {
                if (!IsCurrentEventLoopSession(sessionId, eventLoopGeneration))
                {
                    throw new OperationCanceledException("The managed global event baseline belongs to a retired Runtime session generation.");
                }

                var initialBaseline = Volatile.Read(ref _initializedGlobalConnectionBaselineEventLoopGeneration) != eventLoopGeneration;
                await ApplyGlobalConnectionBaselineAsync(initialBaseline, eventLoopGeneration, cancellationToken).ConfigureAwait(false);
                Volatile.Write(ref _initializedGlobalConnectionBaselineEventLoopGeneration, eventLoopGeneration);
                ownerCompletion.TrySetResult();
            }
            catch (OperationCanceledException exception)
            {
                ownerCompletion.TrySetCanceled(exception.CancellationToken);
            }
            catch (Exception exception)
            {
                ownerCompletion.TrySetException(exception);
            }
        }

        await baselineTask.WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task ApplyGlobalConnectionBaselineAsync(
        bool initialBaseline,
        long eventLoopGeneration,
        CancellationToken cancellationToken)
    {
        if (_stagedPendingPromptMessageId is not null)
        {
            await _stagedContextOperationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                await ReconcileStagedContextsAsync(cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _stagedContextOperationLock.Release();
            }
        }

        if (HasActiveSession)
        {
            await RefreshAllAsync(
                OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.Question,
                cancellationToken,
                "sse-reconnect",
                direct: false,
                routePlan: CreateRefreshPlan(RuntimeRefreshPlanKind.FullReconcile),
                deferTerminalLatch: true,
                terminalEventLoopGeneration: eventLoopGeneration).ConfigureAwait(false);
        }

        if (!initialBaseline)
        {
            var childActivityChanged = await RestartChildTaskActivitySubscriptionsAsync(cancellationToken).ConfigureAwait(false);
            if (childActivityChanged)
            {
                NotifyChanged(OpenCodeSessionChangeKind.ToolActivity);
            }
        }
    }

    private void StartPerSessionEventLoopIfNeeded()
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

    private async Task StartGlobalEventSubscriptionIfNeededAsync(
        OpenCodeGlobalEventHub globalEventHub,
        CancellationToken cancellationToken)
    {
        if (_disposed || !HasActiveSession)
        {
            return;
        }

        AttachGlobalEventHubDiagnostics(globalEventHub);

        var sessionId = SessionId;
        CancellationTokenSource loopCts;
        long generation;
        OpenCodeGlobalEventSubscription? oldSubscription = null;
        lock (_eventLoopSync)
        {
            if (_disposed || string.IsNullOrWhiteSpace(sessionId) || !string.Equals(SessionId, sessionId, StringComparison.Ordinal))
            {
                return;
            }

            if (_eventLoopTask is { IsCompleted: false }
                && _globalEventSubscription is not null
                && string.Equals(_eventLoopSessionId, sessionId, StringComparison.Ordinal))
            {
                return;
            }

            _eventLoopCts?.Cancel();
            oldSubscription = _globalEventSubscription;
            loopCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token, cancellationToken);
            _eventLoopCts = loopCts;
            _eventLoopSessionId = sessionId;
            generation = ++_eventLoopGeneration;
            _globalEventSubscription = null;
            _eventLoopTask = null;
        }

        if (oldSubscription is not null)
        {
            await oldSubscription.DisposeAsync().ConfigureAwait(false);
        }

        try
        {
            var subscription = await globalEventHub.SubscribeAsync(
                _requestWorkspacePath,
                sessionId,
                (delivery, token) => HandleGlobalEventDeliveryAsync(delivery, sessionId, generation, token),
                loopCts.Token).ConfigureAwait(false);

            var disposeImmediately = false;
            lock (_eventLoopSync)
            {
                if (IsCurrentEventLoopSession(sessionId, generation))
                {
                    _globalEventSubscription = subscription;
                    _eventLoopTask = SuperviseGlobalEventSubscriptionAsync(subscription, sessionId, generation, loopCts.Token);
                }
                else
                {
                    disposeImmediately = true;
                }
            }

            if (disposeImmediately)
            {
                await subscription.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch
        {
            lock (_eventLoopSync)
            {
                if (generation == _eventLoopGeneration)
                {
                    _eventLoopCts?.Cancel();
                    _eventLoopCts = null;
                    _eventLoopSessionId = null;
                    _eventLoopTask = null;
                    _globalEventSubscription = null;
                }
            }

            throw;
        }
    }

    private async Task SuperviseGlobalEventSubscriptionAsync(
        OpenCodeGlobalEventSubscription subscription,
        string sessionId,
        long generation,
        CancellationToken lifetimeToken)
    {
        try
        {
            await subscription.Completion.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (lifetimeToken.IsCancellationRequested)
        {
            return;
        }
        catch (Exception exception)
        {
            lock (_eventLoopSync)
            {
                if (!IsCurrentEventLoopSession(sessionId, generation)
                    || !ReferenceEquals(_globalEventSubscription, subscription))
                {
                    return;
                }

                _globalEventSubscription = null;
                _eventLoopCts?.Cancel();
            }

            var error = RedactSensitiveTransportText(exception.Message)
                        ?? "The managed OpenCode event boundary failed.";
            if (error.Length > 2_000)
            {
                error = error[..2_000];
            }

            if (await TryLatchTerminalBoundaryFailureAsync(
                    sessionId,
                    error,
                    activeSessionDeleted: false,
                    expectation: new RuntimeTerminalBoundaryExpectation(EventLoopGeneration: generation)).ConfigureAwait(false))
            {
                NotifyChanged(OpenCodeSessionChangeKind.Error | OpenCodeSessionChangeKind.State);
                await DisposeCatalogGlobalEventSubscriptionAsync().ConfigureAwait(false);
            }
        }
    }

    private async Task<bool> TryLatchTerminalBoundaryFailureAsync(
        string? expectedSessionId,
        string error,
        bool activeSessionDeleted,
        bool mutationLockAlreadyHeld = false,
        RuntimeTerminalBoundaryExpectation expectation = default,
        bool terminalIntentAlreadyRegistered = false)
    {
        var terminalIntentRegistered = terminalIntentAlreadyRegistered;
        var terminalBoundaryLockAcquired = false;
        var mutationLockAcquired = false;
        try
        {
            if (!terminalIntentRegistered)
            {
                if (!IsTerminalBoundaryExpectationCurrent(expectedSessionId, expectation))
                {
                    return false;
                }

                Interlocked.Increment(ref _terminalBoundaryIntentCount);
                terminalIntentRegistered = true;
            }

            if (mutationLockAlreadyHeld)
            {
                terminalBoundaryLockAcquired = _terminalBoundaryLock.Wait(0);
                if (!terminalBoundaryLockAcquired)
                {
                    QueueTerminalBoundaryFailure(expectedSessionId, error, expectation);
                    return false;
                }
            }
            else
            {
                try
                {
                    await _terminalBoundaryLock.WaitAsync(_disposeCts.Token).ConfigureAwait(false);
                    terminalBoundaryLockAcquired = true;
                    await _sessionMutationLock.WaitAsync(_disposeCts.Token).ConfigureAwait(false);
                    mutationLockAcquired = true;
                }
                catch (OperationCanceledException) when (_disposeCts.IsCancellationRequested)
                {
                    return false;
                }
            }

            await _stateLock.WaitAsync(CancellationToken.None).ConfigureAwait(false);
            try
            {
                if (!IsTerminalBoundaryExpectationCurrent(expectedSessionId, expectation)
                    || _terminalFaultRefreshGeneration == _refreshGeneration)
                {
                    return false;
                }

                _mutationAdmissionCts.Cancel();
                ClearQueuedRefresh();
                _refreshGeneration++;
                _terminalFaultRefreshGeneration = _refreshGeneration;
                if (activeSessionDeleted)
                {
                    ApplyActiveSessionDeletedState();
                }

                LastError = error;
                _terminalRuntimeFailure = new InvalidOperationException(error);
                Interlocked.Increment(ref _terminalGeneration);
                SetState(OpenCodeSessionState.Faulted, error);
                return true;
            }
            finally
            {
                _stateLock.Release();
            }
        }
        finally
        {
            if (mutationLockAcquired)
            {
                _sessionMutationLock.Release();
            }

            if (terminalBoundaryLockAcquired)
            {
                _terminalBoundaryLock.Release();
            }

            if (terminalIntentRegistered)
            {
                Interlocked.Decrement(ref _terminalBoundaryIntentCount);
            }
        }
    }

    private bool IsTerminalBoundaryExpectationCurrent(
        string? expectedSessionId,
        RuntimeTerminalBoundaryExpectation expectation)
    {
        lock (_eventLoopSync)
        {
            return !_disposed
                   && Volatile.Read(ref _disposeStarted) == 0
                   && (expectation.EventLoopGeneration is null
                       || expectation.EventLoopGeneration == _eventLoopGeneration)
                   && (expectation.CatalogGeneration is null
                       || expectation.CatalogGeneration == _catalogGlobalEventGeneration)
                   && (expectation.RefreshGeneration is null
                       || expectation.RefreshGeneration == _refreshGeneration)
                   && (expectedSessionId is null
                       || string.Equals(SessionId, expectedSessionId, StringComparison.Ordinal));
        }
    }

    private void ApplyActiveSessionDeletedState()
    {
        CancelAllChildTaskAcquisition();
        _childTaskParentGeneration++;
        ClearVerifiedCompletedTaskReceipts();
        _upstreamBusy = false;
        _retryAttempt = null;
        _retryMessage = null;
        _latestSubmittedPromptMessageId = null;
        _cancelledPromptMessageId = null;
        _terminalPhase = RuntimeTerminalPhase.Closed;
        _terminalPromptMessageId = null;
        _terminalAssistantMessageId = null;
        _activeSubmittedPromptTurn = null;
        _activePendingSubmittedPromptPreexistingMessageIds.Clear();
        ClearActivePendingSubmittedPromptProvisionalAlias();
        _livePendingApproval = null;
        _livePendingQuestion = null;
        _restoredPendingApproval = null;
        _restoredPendingQuestion = null;
        lock (_interactionResponseSync)
        {
            _attemptedInteractionResponses.Clear();
            _interactionRequestRevisions.Clear();
        }

        ClearRoutedChildPendingState();
        ClearChildTaskActivitySummaries();
        TodoItems = Array.Empty<OpenCodeTodoItem>();
        ClearTrackedStagedContexts();
        RebuildCombinedState();
        Messages = Messages
            .Select(static message => message with { AvailableActions = OpenCodeMessageActionAvailability.None })
            .ToReadOnly();
        PendingApproval = null;
        PendingQuestion = null;
        ToolActivities = Array.Empty<OpenCodeToolActivity>();
        Capabilities = Capabilities with
        {
            ChildSessions = Array.Empty<OpenCodeSessionReference>(),
            TodoItems = Array.Empty<OpenCodeTodoItem>(),
        };
    }

    private async Task StartCatalogGlobalEventSubscriptionIfNeededAsync(CancellationToken cancellationToken)
    {
        if (_serverLease?.GlobalEventHub is not { } globalEventHub
            || _disposed
            || Volatile.Read(ref _disposeStarted) != 0
            || Volatile.Read(ref _terminalBoundaryIntentCount) != 0
            || _terminalRuntimeFailure is not null
            || !IsRouteSupported(_routeSupport.SessionCatalog))
        {
            return;
        }

        CancellationTokenSource subscriptionCts;
        long generation;
        lock (_eventLoopSync)
        {
            if (_disposed
                || Volatile.Read(ref _disposeStarted) != 0
                || Volatile.Read(ref _terminalBoundaryIntentCount) != 0
                || _terminalRuntimeFailure is not null
                || _catalogGlobalEventSubscription is not null)
            {
                return;
            }

            subscriptionCts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token, cancellationToken);
            _catalogGlobalEventCts = subscriptionCts;
            generation = ++_catalogGlobalEventGeneration;
        }

        try
        {
            var subscription = await globalEventHub.SubscribeCatalogAsync(
                _requestWorkspacePath,
                (delivery, token) => HandleCatalogGlobalEventDeliveryAsync(delivery, generation, token),
                subscriptionCts.Token).ConfigureAwait(false);

            var disposeImmediately = false;
            lock (_eventLoopSync)
            {
                if (!_disposed
                    && generation == _catalogGlobalEventGeneration
                    && _catalogGlobalEventSubscription is null)
                {
                    _catalogGlobalEventSubscription = subscription;
                    var installedRefreshGeneration = Interlocked.Read(ref _refreshGeneration);
                    _catalogGlobalEventTask = SuperviseCatalogGlobalEventSubscriptionAsync(
                        subscription,
                        generation,
                        installedRefreshGeneration,
                        subscriptionCts.Token);
                }
                else
                {
                    disposeImmediately = true;
                }
            }

            if (disposeImmediately)
            {
                await subscription.DisposeAsync().ConfigureAwait(false);
            }
        }
        catch
        {
            lock (_eventLoopSync)
            {
                if (generation == _catalogGlobalEventGeneration)
                {
                    _catalogGlobalEventCts?.Cancel();
                    _catalogGlobalEventCts = null;
                    _catalogGlobalEventSubscription = null;
                }
            }

            throw;
        }
    }

    private async Task SuperviseCatalogGlobalEventSubscriptionAsync(
        OpenCodeGlobalEventSubscription subscription,
        long generation,
        long refreshGeneration,
        CancellationToken lifetimeToken)
    {
        try
        {
            await subscription.Completion.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (lifetimeToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            var terminalIntentRegistered = false;
            lock (_eventLoopSync)
            {
                if (_disposed
                    || generation != _catalogGlobalEventGeneration
                    || !ReferenceEquals(_catalogGlobalEventSubscription, subscription))
                {
                    return;
                }

                _catalogGlobalEventSubscription = null;
                _catalogGlobalEventCts?.Cancel();
                Interlocked.Increment(ref _terminalBoundaryIntentCount);
                terminalIntentRegistered = true;
            }

            var error = RedactSensitiveTransportText(exception.Message)
                        ?? "The managed OpenCode catalog event boundary failed.";
            if (error.Length > 2_000)
            {
                error = error[..2_000];
            }

            if (await TryLatchTerminalBoundaryFailureAsync(
                    expectedSessionId: null,
                    error,
                    activeSessionDeleted: false,
                    expectation: new RuntimeTerminalBoundaryExpectation(
                        CatalogGeneration: generation,
                        RefreshGeneration: refreshGeneration),
                    terminalIntentAlreadyRegistered: terminalIntentRegistered).ConfigureAwait(false))
            {
                NotifyChanged(OpenCodeSessionChangeKind.Error | OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.SessionCatalog);
            }
        }
    }

    private async Task DisposeCatalogGlobalEventSubscriptionAsync()
    {
        OpenCodeGlobalEventSubscription? subscription;
        CancellationTokenSource? cts;
        Task? supervisorTask;
        lock (_eventLoopSync)
        {
            _catalogGlobalEventGeneration++;
            subscription = _catalogGlobalEventSubscription;
            cts = _catalogGlobalEventCts;
            supervisorTask = _catalogGlobalEventTask;
            _catalogGlobalEventSubscription = null;
            _catalogGlobalEventCts = null;
            _catalogGlobalEventTask = null;
            cts?.Cancel();
        }

        if (subscription is not null)
        {
            await subscription.DisposeAsync().ConfigureAwait(false);
        }

        if (supervisorTask is not null)
        {
            try
            {
                await supervisorTask.ConfigureAwait(false);
            }
            catch
            {
            }
        }

        cts?.Dispose();
    }

    private OpenCodeGlobalEventSubscription? DetachEventLoopForSessionChange()
    {
        OpenCodeGlobalEventSubscription? subscription;
        lock (_eventLoopSync)
        {
            _eventLoopGeneration++;
            _eventLoopCts?.Cancel();
            _eventLoopCts = null;
            _eventLoopSessionId = null;
            subscription = _globalEventSubscription;
            _globalEventSubscription = null;
        }

        DetachGlobalEventHubDiagnostics();
        return subscription;
    }

    private void AttachGlobalEventHubDiagnostics(OpenCodeGlobalEventHub globalEventHub)
    {
        lock (_eventLoopSync)
        {
            if (ReferenceEquals(_diagnosticGlobalEventHub, globalEventHub) && _diagnosticGlobalEventHubHandler is not null)
            {
                return;
            }

            DetachGlobalEventHubDiagnosticsLocked();
            _diagnosticGlobalEventHub = globalEventHub;
            _diagnosticGlobalEventHubHandler = RecordDiagnosticGlobalHubEvent;
            globalEventHub.DiagnosticRecorded += _diagnosticGlobalEventHubHandler;
        }
    }

    private void DetachGlobalEventHubDiagnostics()
    {
        lock (_eventLoopSync)
        {
            DetachGlobalEventHubDiagnosticsLocked();
        }
    }

    private void DetachGlobalEventHubDiagnosticsLocked()
    {
        if (_diagnosticGlobalEventHub is not null && _diagnosticGlobalEventHubHandler is not null)
        {
            _diagnosticGlobalEventHub.DiagnosticRecorded -= _diagnosticGlobalEventHubHandler;
        }

        _diagnosticGlobalEventHub = null;
        _diagnosticGlobalEventHubHandler = null;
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
        if (!string.Equals(SessionId, sessionInfo.Id, StringComparison.Ordinal))
        {
            _refreshGeneration++;
        }

        ClearRoutedChildPendingState();

        SessionId = sessionInfo.Id;
        _shareUri = sessionInfo.ShareUri;
        _revertMessageId = sessionInfo.RevertMessageId;
        UpdateTitle(sessionInfo.Title);
        RebuildCombinedState();
        UpdateCapabilitiesFromMessages(Messages);
        Capabilities = ApplySessionScopedCapabilities(Capabilities);
    }

    private async Task<UpstreamSessionInfo> CreateSessionAsync(CancellationToken cancellationToken)
    {
        var title = string.IsNullOrWhiteSpace(_configuration.SessionTitle) ? null : _configuration.SessionTitle.Trim();
        object body = title is null ? new { } : new { title };
        cancellationToken.ThrowIfCancellationRequested();
        using var document = await SendAndReadDocumentAsync(
            HttpMethod.Post,
            "/session",
            body,
            _disposeCts.Token).ConfigureAwait(false);
        return ParseSessionInfo(document.RootElement);
    }

    private async Task<UpstreamSessionInfo> AttachSessionAsync(string sessionId, CancellationToken cancellationToken)
    {
        var previousSessionId = SessionId;
        SessionId = sessionId.Trim();
        var sessionInfo = await LoadSessionInfoAsync(cancellationToken).ConfigureAwait(false);
        if (!IsSessionInfoInWorkspace(sessionInfo))
        {
            SessionId = previousSessionId;
            throw new InvalidOperationException($"OpenCode session '{sessionInfo.Id}' belongs to a different workspace.");
        }

        return sessionInfo;
    }

    private async Task<UpstreamSessionInfo> LoadSessionInfoAsync(CancellationToken cancellationToken)
    {
        using var document = await SendAndReadDocumentAsync(HttpMethod.Get, $"/session/{SessionId}", null, cancellationToken).ConfigureAwait(false);
        return ParseSessionInfo(document.RootElement);
    }

    private async Task<(bool Complete, bool Changed)> TryApplySessionInfoFromPropertiesAsync(JsonElement properties, CancellationToken cancellationToken)
    {
        if (!properties.TryGetProperty("info", out var info) || info.ValueKind != JsonValueKind.Object)
        {
            return default;
        }

        var eventSessionId = GetOptionalString(info, "id");
        if (string.IsNullOrWhiteSpace(eventSessionId))
        {
            return default;
        }

        if (!string.Equals(eventSessionId, SessionId, StringComparison.Ordinal))
        {
            throw new InvalidDataException("OpenCode session update contains contradictory session identity.");
        }

        UpstreamSessionInfo parsed;
        try
        {
            parsed = ParseSessionInfo(info);
        }
        catch (InvalidDataException)
        {
            return default;
        }

        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _shareUri = parsed.ShareUri;
            _revertMessageId = parsed.RevertMessageId;
            RebuildCombinedState();
            UpdateCapabilitiesFromMessages(Messages);
            Capabilities = ApplySessionScopedCapabilities(Capabilities);
            return (true, UpdateTitle(parsed.Title));
        }
        finally
        {
            _stateLock.Release();
        }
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

    private async Task RunEventLoopAsync(string sessionId, long generation, CancellationToken cancellationToken)
    {
        if (_serverLease?.GlobalEventHub is not null)
        {
            throw new InvalidOperationException("Managed sidecar topology uses the shared global event hub and cannot start the advanced per-session event/polling loop.");
        }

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
            catch (RuntimeTerminalEventException)
            {
                return;
            }
            catch (Exception) when (!_disposed)
            {
                await _stateLock.WaitAsync().ConfigureAwait(false);
                try
                {
                    if (IsCurrentEventLoopSession(sessionId, generation))
                    {
                        TranscriptWindow = TranscriptWindow with { Status = OpenCodeTranscriptWindowStatus.Stale };
                    }
                }
                finally
                {
                    _stateLock.Release();
                }
                NotifyChanged(OpenCodeSessionChangeKind.Transcript);
                QueueRefresh(
                    OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.Question,
                    "sse-reconnect",
                    CreateReconnectRepairPlan());
                EnsureAdvancedPollingLoop();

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
        var boundedReader = new BoundedSseLineReader(reader, 1_048_576);
        var builder = new StringBuilder();
        var receivedEvent = false;

        while (!cancellationToken.IsCancellationRequested)
        {
            if (!IsCurrentEventLoopSession(sessionId, generation))
            {
                return;
            }

            var line = await boundedReader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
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
                    try
                    {
                        await HandleServerSentEventAsync(builder.ToString(), sessionId, generation, cancellationToken).ConfigureAwait(false);
                    }
                    catch (RuntimeTerminalEventException terminalEvent)
                    {
                        await LatchAndNotifyTerminalEventAsync(sessionId, generation, terminalEvent).ConfigureAwait(false);
                        throw;
                    }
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
                if (builder.Length >= 4_194_304)
                {
                    throw new InvalidDataException("OpenCode event stream payload exceeds the safe event limit.");
                }

                builder.Append('\n');
            }

            var data = line[5..].TrimStart();
            if (builder.Length + data.Length > 4_194_304)
            {
                throw new InvalidDataException("OpenCode event stream payload exceeds the safe event limit.");
            }

            builder.Append(data);
        }
    }

    private sealed class BoundedSseLineReader
    {
        private readonly TextReader _reader;
        private readonly int _maxLineLength;
        private readonly char[] _buffer = new char[4_096];
        private int _bufferOffset;
        private int _bufferLength;

        public BoundedSseLineReader(TextReader reader, int maxLineLength)
        {
            _reader = reader;
            _maxLineLength = maxLineLength;
        }

        public async Task<string?> ReadLineAsync(CancellationToken cancellationToken)
        {
            var line = new StringBuilder(Math.Min(_maxLineLength, 4_096));
            while (true)
            {
                if (_bufferOffset >= _bufferLength)
                {
                    _bufferLength = await _reader.ReadAsync(_buffer.AsMemory(), cancellationToken).ConfigureAwait(false);
                    _bufferOffset = 0;
                    if (_bufferLength == 0)
                    {
                        return line.Length == 0 ? null : line.ToString();
                    }
                }

                var character = _buffer[_bufferOffset++];
                if (character == '\n')
                {
                    if (line.Length > 0 && line[^1] == '\r')
                    {
                        line.Length--;
                    }

                    return line.ToString();
                }

                if (line.Length >= _maxLineLength)
                {
                    throw new InvalidDataException("OpenCode event stream line exceeds the safe line limit.");
                }

                line.Append(character);
            }
        }
    }

    private async Task<HttpResponseMessage> SendEventStreamRequestAsync(
        HttpRequestMessage request,
        bool filtered,
        CancellationToken cancellationToken)
    {
        try
        {
            EnsureServerLeaseRunning();
            var response = await _httpClient!
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var statusCode = response.StatusCode;
                var reasonPhrase = RedactSensitiveTransportText(response.ReasonPhrase);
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

    private async Task HandleServerSentEventAsync(
        string payload,
        string eventLoopSessionId,
        long generation,
        CancellationToken cancellationToken,
        bool? managedGlobalDirectoryMatched = null,
        long managedGlobalConnectionEpoch = 0)
    {
        var childTaskActivityGeneration = Interlocked.Read(ref _childTaskActivityGeneration);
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

        var eventReceivedTimestamp = Stopwatch.GetTimestamp();
        if (type == "server.heartbeat")
        {
            return;
        }

        if (!IsCurrentEventLoopSession(eventLoopSessionId, generation))
        {
            return;
        }

        var hasProperties = root.TryGetProperty("properties", out var properties) && properties.ValueKind == JsonValueKind.Object;
        var propertiesSessionIDPresent = hasProperties && properties.TryGetProperty("sessionID", out _);
        var propertiesSessionIdPresent = hasProperties && properties.TryGetProperty("sessionId", out _);
        var sessionIdSource = propertiesSessionIDPresent
            ? "properties.sessionID"
            : propertiesSessionIdPresent
                ? "properties.sessionId"
                : null;
        var sessionMatched = hasProperties && IsCurrentSessionEvent(properties);
        var parentChildSessionEventMatched = hasProperties
            && !sessionMatched
            && IsCurrentSessionParentChildLifecycleEvent(type, properties, managedGlobalDirectoryMatched);
        var parentChildOperatorEventMatched = hasProperties
            && !sessionMatched
            && IsCurrentSessionSafeChildOperatorEvent(type, properties, managedGlobalDirectoryMatched);
        var parentChildOperatorEventCandidate = hasProperties
            && !sessionMatched
            && !parentChildOperatorEventMatched
            && IsSameDirectoryChildOperatorEventCandidate(type, properties, managedGlobalDirectoryMatched);
        var parentChildActivityEventMatched = hasProperties
            && !sessionMatched
            && IsCurrentSessionSafeChildActivityEvent(type, properties, managedGlobalDirectoryMatched);
        var parentChildActivityEventCandidate = hasProperties
            && !sessionMatched
            && !parentChildActivityEventMatched
            && IsSameDirectoryChildActivityEventCandidate(type, properties, managedGlobalDirectoryMatched);
        var receiveAction = ResolveSseReceiveAction(type, hasProperties, sessionMatched || parentChildSessionEventMatched || parentChildOperatorEventMatched || parentChildOperatorEventCandidate || parentChildActivityEventMatched || parentChildActivityEventCandidate);
        var receiveState = receiveAction switch
        {
            "received" => "parsed",
            "ignored-session-mismatch" => "session-mismatch",
            "unsupported-event" => "unsupported-event",
            _ => receiveAction,
        };
        RecordDiagnosticEvent(
            "sse",
            type,
            hasProperties ? sessionMatched : null,
            receiveAction,
            hasProperties ? GetDiagnosticMessageId(properties) : null,
            hasProperties ? GetDiagnosticPartId(properties) : null,
            null,
            payload,
            routeMode: _serverLease?.GlobalEventHub is null
                ? (_eventStreamUseUnfiltered ? "session-event-unfiltered" : "session-event-filtered")
                : "managed-global-event",
            sessionIdSource,
            propertiesSessionIDPresent,
            propertiesSessionIdPresent,
            activeSubscriptionMatched: IsCurrentEventLoopSession(eventLoopSessionId, generation),
            directoryHeaderPresent: true,
            directoryMatched: _serverLease?.GlobalEventHub is null ? true : managedGlobalDirectoryMatched,
            receiveState: receiveState);

        if (type == "server.connected")
        {
            if (managedGlobalConnectionEpoch > 0)
            {
                await EnsureGlobalConnectionBaselineAsync(
                    eventLoopSessionId,
                    generation,
                    managedGlobalConnectionEpoch,
                    cancellationToken).ConfigureAwait(false);
                return;
            }

            if (_stagedPendingPromptMessageId is not null)
            {
                await _stagedContextOperationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    await ReconcileStagedContextsAsync(cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    _stagedContextOperationLock.Release();
                }
            }

            var childActivityChanged = await RestartChildTaskActivitySubscriptionsAsync(cancellationToken).ConfigureAwait(false);
            if (childActivityChanged)
            {
                NotifyChanged(OpenCodeSessionChangeKind.ToolActivity);
            }

            if (HasActiveSession)
            {
                QueueRefresh(
                    OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.Question,
                    "sse-reconnect",
                    CreateReconnectRepairPlan());
            }

            return;
        }

        if (type == "server.instance.disposed")
        {
            const string error = "The managed OpenCode workspace instance was disposed unexpectedly.";
            throw new RuntimeTerminalEventException(error, activeSessionDeleted: false);
        }

        if (type == "global.disposed")
        {
            const string error = "The managed OpenCode global service was disposed unexpectedly.";
            throw new RuntimeTerminalEventException(error, activeSessionDeleted: false);
        }

        if (!hasProperties)
        {
            return;
        }

        if (!sessionMatched)
        {
            if (parentChildSessionEventMatched)
            {
                Interlocked.Increment(ref _childrenRevision);
                QueueRefresh(OpenCodeSessionChangeKind.Children | OpenCodeSessionChangeKind.SessionCatalog | OpenCodeSessionChangeKind.Capabilities, "sse-parent-child-event", CreateChildLifecycleReconcilePlan());
            }

            if (parentChildOperatorEventMatched || parentChildOperatorEventCandidate)
            {
                // Parent-routed child operator events must refresh parent transcript/child truth
                // before selecting an actionable routed pending request.  Even a currently
                // safe local child match can be stale by the time the child event arrives.
                var repairPlan = CreateRefreshPlan(RuntimeRefreshPlanKind.ChildOperatorRepair);
                if (IsPermissionSseEventType(type))
                {
                    QueueRefresh(OpenCodeSessionChangeKind.Approval, "sse-child-operator-event", repairPlan);
                }
                else if (IsQuestionSseEventType(type))
                {
                    QueueRefresh(OpenCodeSessionChangeKind.Question, "sse-child-operator-event", repairPlan);
                }
            }

            if ((parentChildActivityEventMatched || parentChildActivityEventCandidate)
                && await TryApplySafeChildTaskActivityAsync(
                    type,
                    properties,
                    parentChildActivityEventCandidate,
                    eventLoopSessionId,
                    generation,
                    childTaskActivityGeneration,
                    cancellationToken).ConfigureAwait(false))
            {
                NotifyChanged(OpenCodeSessionChangeKind.ToolActivity);
            }

            return;
        }

        switch (type)
        {
            case "session.status":
                Interlocked.Increment(ref _statusRevision);
                if (!TryParseUpstreamStatusFromProperties(properties, out var status))
                {
                    QueueRefresh(
                        OpenCodeSessionChangeKind.State,
                        "sse-incomplete-status",
                        CreateRefreshPlan(RuntimeRefreshPlanKind.TargetedStatus));
                    return;
                }

                if (string.Equals(status.Type, "busy", StringComparison.OrdinalIgnoreCase)
                    && TryConfirmStagedContextConsumedOnProcessorBusy())
                {
                    NotifyChanged(OpenCodeSessionChangeKind.State);
                }

                if (string.Equals(status.Type, "busy", StringComparison.OrdinalIgnoreCase))
                {
                    ObserveRunBusy();
                }
                else if (string.Equals(status.Type, "idle", StringComparison.OrdinalIgnoreCase)
                         && !ObserveRunIdle())
                {
                    return;
                }

                if (IsTerminalPromptErrorStatus(status))
                {
                    await ApplyRuntimeTerminalPromptFailureAsync(
                        status.RetryMessage,
                        RuntimePromptTerminalKind.Error,
                        setLastError: true,
                        cancellationToken,
                        deferPersistence: true).ConfigureAwait(false);
                    QueueRefresh(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.Error, "sse-event", CreateTranscriptBoundaryRepairPlan());
                    return;
                }

                await ApplyUpstreamStatusAsync(status, cancellationToken).ConfigureAwait(false);
                if (string.Equals(status.Type, "idle", StringComparison.OrdinalIgnoreCase))
                {
                    QueueRefresh(OpenCodeSessionChangeKind.State, "sse-event", CreateTranscriptBoundaryRepairPlan());
                }
                if (_serverLease?.GlobalEventHub is null
                    && !string.Equals(status.Type, "idle", StringComparison.OrdinalIgnoreCase))
                {
                    EnsureAdvancedPollingLoop();
                }
                return;
            case "session.idle":
                // Deprecated compatibility indication only. Canonical session.status idle
                // owns terminal phase transitions and authoritative finalization.
                return;
            case "permission.asked":
            case "permission.updated":
            case "permission.replied":
                ObserveInteractionEvent(type, properties);
                QueueOperatorSafetyRefresh();
                QueueRefresh(OpenCodeSessionChangeKind.Approval, "sse-event", CreateRefreshPlan(RuntimeRefreshPlanKind.TargetedApprovalQuestion));
                return;
            case "question.asked":
            case "question.replied":
            case "question.rejected":
                ObserveInteractionEvent(type, properties);
                QueueOperatorSafetyRefresh();
                QueueRefresh(OpenCodeSessionChangeKind.Question, "sse-event", CreateRefreshPlan(RuntimeRefreshPlanKind.TargetedApprovalQuestion));
                return;
            case "message.updated":
                ObserveStagedAssistantCandidate(properties);
                ObserveRunMessage(properties);
                if (!await TryApplyMessageUpdatedAsync(properties, cancellationToken).ConfigureAwait(false))
                {
                    QueueRefresh(OpenCodeSessionChangeKind.Transcript, "sse-apply-failed", CreateTranscriptBoundaryRepairPlan());
                }
                else
                {
                    MarkUsefulTranscriptEvent();
                }
                return;
            case "message.removed":
                if (!await TryApplyMessageRemovedAsync(properties, cancellationToken).ConfigureAwait(false))
                {
                    QueueRefresh(OpenCodeSessionChangeKind.Transcript, "sse-apply-failed", CreateTranscriptBoundaryRepairPlan());
                }
                else
                {
                    MarkUsefulTranscriptEvent();
                }
                return;
            case "message.part.updated":
                ObserveStagedAssistantPart(properties);
                if (!await TryApplyPartUpdatedAsync(properties, cancellationToken).ConfigureAwait(false))
                {
                    QueueRefresh(OpenCodeSessionChangeKind.Transcript, "sse-apply-failed", CreateTranscriptBoundaryRepairPlan());
                }
                else
                {
                    MarkUsefulTranscriptEvent();
                }
                return;
            case "message.part.delta":
                if (!await TryApplyPartDeltaAsync(properties, eventReceivedTimestamp, cancellationToken).ConfigureAwait(false))
                {
                    QueueRefresh(OpenCodeSessionChangeKind.Transcript, "sse-apply-failed", CreateRefreshPlan(RuntimeRefreshPlanKind.FastTranscriptRepair));
                }
                else
                {
                    MarkUsefulTranscriptEvent();
                }
                return;
            case "message.part.removed":
                if (!await TryApplyPartRemovedAsync(properties, cancellationToken).ConfigureAwait(false))
                {
                    QueueRefresh(OpenCodeSessionChangeKind.Transcript, "sse-apply-failed", CreateTranscriptBoundaryRepairPlan());
                }
                else
                {
                    MarkUsefulTranscriptEvent();
                }
                return;
            case "session.updated":
                Interlocked.Increment(ref _sessionInfoRevision);
                var sessionInfoResult = await TryApplySessionInfoFromPropertiesAsync(properties, cancellationToken).ConfigureAwait(false);
                if (!sessionInfoResult.Complete)
                {
                    QueueRefresh(
                        OpenCodeSessionChangeKind.Title | OpenCodeSessionChangeKind.Capabilities,
                        "sse-incomplete-session",
                        CreateRefreshPlan(RuntimeRefreshPlanKind.TargetedSessionInfo));
                    return;
                }

                if (sessionInfoResult.Changed)
                {
                    NotifyChanged(OpenCodeSessionChangeKind.Title);
                }

                NotifyChanged(OpenCodeSessionChangeKind.Capabilities);
                return;
            case "todo.updated":
                Interlocked.Increment(ref _todoRevision);
                if (await TryApplyTodoUpdatedAsync(properties, cancellationToken).ConfigureAwait(false))
                {
                    NotifyChanged(OpenCodeSessionChangeKind.TaskProgress | OpenCodeSessionChangeKind.Capabilities);
                    return;
                }

                QueueRefresh(OpenCodeSessionChangeKind.TaskProgress | OpenCodeSessionChangeKind.Capabilities, "sse-event", CreateRefreshPlan(RuntimeRefreshPlanKind.TaskProgress));
                return;
            case "session.created":
                Interlocked.Increment(ref _childrenRevision);
                QueueRefresh(OpenCodeSessionChangeKind.Children | OpenCodeSessionChangeKind.SessionCatalog | OpenCodeSessionChangeKind.Capabilities, "sse-event", CreateRefreshPlan(RuntimeRefreshPlanKind.SlowReconcile));
                return;
            case "session.deleted":
                throw new RuntimeTerminalEventException(ActiveSessionDeletedError, activeSessionDeleted: true);
            case "session.diff":
                QueueRefresh(OpenCodeSessionChangeKind.Children | OpenCodeSessionChangeKind.SessionCatalog | OpenCodeSessionChangeKind.Capabilities, "sse-event", CreateChildLifecycleReconcilePlan());
                return;
            case "session.compacted":
                QueueRefresh(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State, "sse-event", CreateTranscriptBoundaryRepairPlan());
                return;
            case "session.error":
                var errorText = ExtractPromptErrorText(properties);
                if (ObserveRunError())
                {
                    await ApplyRuntimeTerminalPromptFailureAsync(
                        errorText,
                        RuntimePromptTerminalKind.Error,
                        setLastError: true,
                        cancellationToken,
                        deferPersistence: true).ConfigureAwait(false);
                    QueueRefresh(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.Error, "sse-event", CreateTranscriptBoundaryRepairPlan());
                }
                else
                {
                    LastError = NormalizeRuntimeOwnedErrorText(errorText);
                    NotifyChanged(OpenCodeSessionChangeKind.Error | OpenCodeSessionChangeKind.State);
                }
                return;
            default:
                return;
        }
    }

    private async Task MarkTranscriptWindowStaleAsync(CancellationToken cancellationToken)
    {
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (TranscriptWindow.Status != OpenCodeTranscriptWindowStatus.Stale)
            {
                TranscriptWindow = TranscriptWindow with { Status = OpenCodeTranscriptWindowStatus.Stale };
            }
        }
        finally
        {
            _stateLock.Release();
        }

        NotifyChanged(OpenCodeSessionChangeKind.Transcript);
    }

    private static string ResolveSseReceiveAction(string type, bool hasProperties, bool sessionMatched)
    {
        if (!hasProperties || type == "server.connected")
        {
            return IsSupportedSseEventType(type) ? "received" : "unsupported-event";
        }

        if (!sessionMatched)
        {
            return "ignored-session-mismatch";
        }

        return IsSupportedSseEventType(type) ? "received" : "unsupported-event";
    }

    private static bool IsSupportedSseEventType(string type)
    {
        return type is "server.connected"
            or "server.instance.disposed"
            or "global.disposed"
            or "session.status"
            or "session.idle"
            or "permission.asked"
            or "permission.updated"
            or "permission.replied"
            or "question.asked"
            or "question.replied"
            or "question.rejected"
            or "message.updated"
            or "message.removed"
            or "message.part.updated"
            or "message.part.delta"
            or "message.part.removed"
            or "session.updated"
            or "todo.updated"
            or "session.created"
            or "session.deleted"
            or "session.diff"
            or "session.compacted"
            or "session.error";
    }

    private async Task HandleGlobalEventDeliveryAsync(
        OpenCodeGlobalEventDelivery delivery,
        string eventLoopSessionId,
        long generation,
        CancellationToken cancellationToken)
    {
        RuntimeTerminalEventException? terminalEvent = null;
        await _eventApplicationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!IsCurrentEventLoopSession(eventLoopSessionId, generation))
            {
                return;
            }

            if (_terminalRuntimeFailure is not null)
            {
                return;
            }

            if (delivery.DiagnosticOnly)
            {
                RecordDiagnosticEvent("global-sse", null, null, "ignored-sync", null, null, null, delivery.PayloadJson);
                return;
            }

            if (delivery.ParentRouteRetraction)
            {
                QueueRefresh(
                    OpenCodeSessionChangeKind.Children
                    | OpenCodeSessionChangeKind.ToolActivity
                    | OpenCodeSessionChangeKind.Approval
                    | OpenCodeSessionChangeKind.Question
                    | OpenCodeSessionChangeKind.State,
                    "child-route-retracted",
                    CreateRefreshPlan(RuntimeRefreshPlanKind.TargetedChildren));
                return;
            }

            await HandleServerSentEventAsync(
                delivery.PayloadJson,
                eventLoopSessionId,
                generation,
                cancellationToken,
                delivery.DirectoryMatched,
                delivery.ConnectionEpoch).ConfigureAwait(false);
        }
        catch (RuntimeTerminalEventException exception)
        {
            terminalEvent = exception;
        }
        finally
        {
            _eventApplicationLock.Release();
        }

        if (terminalEvent is null)
        {
            return;
        }

        await LatchAndNotifyTerminalEventAsync(eventLoopSessionId, generation, terminalEvent).ConfigureAwait(false);
        throw terminalEvent;
    }

    private async Task LatchAndNotifyTerminalEventAsync(
        string eventLoopSessionId,
        long eventLoopGeneration,
        RuntimeTerminalEventException terminalEvent)
    {
        if (await TryLatchTerminalBoundaryFailureAsync(
                eventLoopSessionId,
                terminalEvent.Message,
                terminalEvent.ActiveSessionDeleted,
                expectation: new RuntimeTerminalBoundaryExpectation(EventLoopGeneration: eventLoopGeneration)).ConfigureAwait(false))
        {
            var changeKind = OpenCodeSessionChangeKind.Error | OpenCodeSessionChangeKind.State;
            if (terminalEvent.ActiveSessionDeleted)
            {
                changeKind |= OpenCodeSessionChangeKind.Approval
                    | OpenCodeSessionChangeKind.Question
                    | OpenCodeSessionChangeKind.Children
                    | OpenCodeSessionChangeKind.TaskProgress
                    | OpenCodeSessionChangeKind.ToolActivity
                    | OpenCodeSessionChangeKind.Capabilities
                    | OpenCodeSessionChangeKind.Transcript;
            }

            NotifyChanged(changeKind);
        }
    }

    private Task HandleCatalogGlobalEventDeliveryAsync(
        OpenCodeGlobalEventCatalogSignal signal,
        long generation,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_terminalRuntimeFailure is not null)
        {
            return Task.CompletedTask;
        }
        lock (_eventLoopSync)
        {
            if (_disposed || _terminalRuntimeFailure is not null || generation != _catalogGlobalEventGeneration)
            {
                return Task.CompletedTask;
            }
        }

        OpenCodeSessionCatalogInvalidationKind? kind = signal.EventType switch
        {
            "server.connected" => OpenCodeSessionCatalogInvalidationKind.ServerConnected,
            "session.created" or "session.updated" or "session.deleted" => OpenCodeSessionCatalogInvalidationKind.SessionsChanged,
            _ => null,
        };
        if (kind is not null)
        {
            PublishObservers(_catalogObservers, new OpenCodeSessionCatalogInvalidatedEventArgs(kind.Value, signal.SessionId));
            NotifyChanged(OpenCodeSessionChangeKind.SessionCatalog);
        }

        return Task.CompletedTask;
    }

    private bool IsCurrentSessionEvent(JsonElement properties)
    {
        if (!HasActiveSession)
        {
            return false;
        }

        var sessionId = GetPreferredEventSessionId(properties);
        return string.Equals(sessionId, SessionId, StringComparison.Ordinal);
    }

    private bool IsCurrentSessionParentChildLifecycleEvent(string type, JsonElement properties, bool? managedGlobalDirectoryMatched)
    {
        if (type is not "session.created" and not "session.updated" and not "session.deleted"
            || !HasActiveSession
            || managedGlobalDirectoryMatched == false)
        {
            return false;
        }

        var childSessionId = GetPreferredEventSessionId(properties);
        if (string.IsNullOrWhiteSpace(childSessionId)
            || string.Equals(childSessionId.Trim(), SessionId, StringComparison.Ordinal))
        {
            return false;
        }

        var parentSessionId = GetParentSessionIdFromEventProperties(properties);
        return !string.IsNullOrWhiteSpace(parentSessionId)
            && string.Equals(parentSessionId.Trim(), SessionId, StringComparison.Ordinal);
    }

    private bool IsCurrentSessionSafeChildOperatorEvent(string type, JsonElement properties, bool? managedGlobalDirectoryMatched)
    {
        if (!IsChildOperatorSseEventType(type)
            || !HasActiveSession
            || managedGlobalDirectoryMatched == false)
        {
            return false;
        }

        var childSessionId = GetPreferredEventSessionId(properties);
        if (string.IsNullOrWhiteSpace(childSessionId)
            || string.Equals(childSessionId.Trim(), SessionId, StringComparison.Ordinal))
        {
            return false;
        }

        return GetSafeActiveChildTasksInOrder()
            .Any(task => string.Equals(task.ChildSession.SessionId, childSessionId.Trim(), StringComparison.Ordinal));
    }

    private bool IsSameDirectoryChildOperatorEventCandidate(string type, JsonElement properties, bool? managedGlobalDirectoryMatched)
    {
        if (!IsChildOperatorSseEventType(type)
            || !HasActiveSession
            || managedGlobalDirectoryMatched != true)
        {
            return false;
        }

        var childSessionId = GetPreferredEventSessionId(properties);
        return !string.IsNullOrWhiteSpace(childSessionId)
            && !string.Equals(childSessionId.Trim(), SessionId, StringComparison.Ordinal);
    }

    private bool IsCurrentSessionSafeChildActivityEvent(string type, JsonElement properties, bool? managedGlobalDirectoryMatched)
    {
        if (!IsChildActivitySseEventType(type)
            || !HasActiveSession
            || managedGlobalDirectoryMatched == false)
        {
            return false;
        }

        var childSessionId = GetPreferredEventSessionId(properties);
        if (string.IsNullOrWhiteSpace(childSessionId)
            || string.Equals(childSessionId.Trim(), SessionId, StringComparison.Ordinal))
        {
            return false;
        }

        return GetSafeActiveChildTasksInOrder(includeResumedActivity: true)
            .Any(task => string.Equals(task.ChildSession.SessionId, childSessionId.Trim(), StringComparison.Ordinal));
    }

    private bool IsSameDirectoryChildActivityEventCandidate(string type, JsonElement properties, bool? managedGlobalDirectoryMatched)
    {
        if (!IsChildActivitySseEventType(type)
            || !HasActiveSession
            || managedGlobalDirectoryMatched != true)
        {
            return false;
        }

        var childSessionId = GetPreferredEventSessionId(properties)?.Trim();
        return IsBoundedChildTaskActivityIdentity(childSessionId)
            && !string.Equals(childSessionId, SessionId, StringComparison.Ordinal);
    }

    private static bool IsChildOperatorSseEventType(string type)
    {
        return IsPermissionSseEventType(type) || IsQuestionSseEventType(type);
    }

    private static bool IsChildActivitySseEventType(string type)
    {
        return type is "message.updated" or "message.part.updated" or "message.part.delta" or "session.status";
    }

    private static bool IsPermissionSseEventType(string type)
    {
        return type is "permission.asked" or "permission.updated" or "permission.replied";
    }

    private static bool IsQuestionSseEventType(string type)
    {
        return type is "question.asked" or "question.replied" or "question.rejected";
    }

    private static string? GetParentSessionIdFromEventProperties(JsonElement properties)
    {
        if (properties.TryGetProperty("info", out var info) && info.ValueKind == JsonValueKind.Object)
        {
            var parentSessionId = GetParentSessionIdFromEventObject(info);
            if (!string.IsNullOrWhiteSpace(parentSessionId))
            {
                return parentSessionId;
            }
        }

        return GetParentSessionIdFromEventObject(properties);
    }

    private static string? GetParentSessionIdFromEventObject(JsonElement element)
    {
        return GetOptionalString(element, "parentSessionID")
               ?? GetOptionalString(element, "parentSessionId")
               ?? GetOptionalString(element, "parentID")
               ?? GetOptionalString(element, "parentId")
               ?? GetOptionalString(element, "parent_id");
    }

    private static string? GetPreferredEventSessionId(JsonElement properties)
    {
        string? sessionId = null;
        var found = false;
        foreach (var property in properties.EnumerateObject())
        {
            if (property.Name is not ("sessionID" or "sessionId"))
            {
                continue;
            }

            if (found
                || property.Value.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(property.Value.GetString()))
            {
                return null;
            }

            found = true;
            sessionId = property.Value.GetString();
        }

        return found ? sessionId : null;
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

    private void MarkRunAdmitted(string promptMessageId)
    {
        _terminalPhase = RuntimeTerminalPhase.AdmittedNoBusy;
        _terminalPromptMessageId = promptMessageId;
        _terminalAssistantMessageId = null;
    }

    private void CloseRunAdmission(string promptMessageId)
    {
        if (string.Equals(_terminalPromptMessageId, promptMessageId, StringComparison.Ordinal))
        {
            _terminalPhase = RuntimeTerminalPhase.Closed;
        }
    }

    private void ObserveRunBusy()
    {
        switch (_terminalPhase)
        {
            case RuntimeTerminalPhase.AdmittedNoBusy:
                _terminalPhase = RuntimeTerminalPhase.RunningNoProcessor;
                break;
            case RuntimeTerminalPhase.RunningNoProcessor when _terminalAssistantMessageId is not null:
                _terminalPhase = RuntimeTerminalPhase.ProcessorActive;
                break;
            case RuntimeTerminalPhase.ProcessorErrorPending:
            case RuntimeTerminalPhase.CleanupCommitted:
                _terminalPhase = RuntimeTerminalPhase.RunningNoProcessor;
                _terminalAssistantMessageId = null;
                break;
        }
    }

    private void ObserveRunMessage(JsonElement properties)
    {
        if (_terminalPromptMessageId is null
            || !properties.TryGetProperty("info", out var info)
            || info.ValueKind != JsonValueKind.Object
            || !string.Equals(GetOptionalString(info, "role"), "assistant", StringComparison.Ordinal)
            || !string.Equals(GetOptionalString(info, "parentID"), _terminalPromptMessageId, StringComparison.Ordinal)
            || GetOptionalString(info, "id") is not { } assistantId)
        {
            return;
        }

        if (_terminalAssistantMessageId is not null
            && !string.Equals(_terminalAssistantMessageId, assistantId, StringComparison.Ordinal))
        {
            return;
        }

        _terminalAssistantMessageId ??= assistantId;
        if (_terminalPhase == RuntimeTerminalPhase.RunningNoProcessor)
        {
            return;
        }

        var completed = info.TryGetProperty("time", out var time)
                        && time.ValueKind == JsonValueKind.Object
                        && time.TryGetProperty("completed", out _);
        var terminalFinish = GetOptionalString(info, "finish") is { Length: > 0 };
        if (_terminalPhase == RuntimeTerminalPhase.ProcessorErrorPending && completed && terminalFinish)
        {
            _terminalPhase = RuntimeTerminalPhase.CleanupCommitted;
        }
    }

    private bool ObserveRunError()
    {
        switch (_terminalPhase)
        {
            case RuntimeTerminalPhase.None:
            case RuntimeTerminalPhase.AdmittedNoBusy:
                _terminalPhase = RuntimeTerminalPhase.Closed;
                return true;
            case RuntimeTerminalPhase.Closed:
                return false;
            case RuntimeTerminalPhase.RunningNoProcessor:
                _terminalPhase = RuntimeTerminalPhase.PreProcessorErrorPending;
                return false;
            case RuntimeTerminalPhase.ProcessorActive:
                _terminalPhase = RuntimeTerminalPhase.ProcessorErrorPending;
                return false;
            case RuntimeTerminalPhase.CleanupCommitted:
            case RuntimeTerminalPhase.PreProcessorErrorPending:
            case RuntimeTerminalPhase.ProcessorErrorPending:
                return false;
            default:
                return false;
        }
    }

    private bool ObserveRunIdle()
    {
        switch (_terminalPhase)
        {
            case RuntimeTerminalPhase.None:
            case RuntimeTerminalPhase.AdmittedNoBusy:
            case RuntimeTerminalPhase.RunningNoProcessor:
            case RuntimeTerminalPhase.ProcessorActive:
            case RuntimeTerminalPhase.PreProcessorErrorPending:
                _terminalPhase = RuntimeTerminalPhase.Closed;
                return true;
            case RuntimeTerminalPhase.ProcessorErrorPending:
                return false;
            case RuntimeTerminalPhase.CleanupCommitted:
                _terminalPhase = RuntimeTerminalPhase.Closed;
                return true;
            case RuntimeTerminalPhase.Closed:
                return false;
            default:
                return false;
        }
    }

    private static bool IsTerminalPromptErrorStatus(UpstreamSessionStatus status)
    {
        var type = NormalizeToken(status.Type);
        return type is "error" or "failed" or "failure"
            && !string.IsNullOrWhiteSpace(status.RetryMessage);
    }

    private static string? ExtractPromptErrorText(JsonElement properties)
    {
        var prefix = TryExtractPromptErrorText(properties, "error")
            ?? TryExtractPromptErrorText(properties, "message")
            ?? TryExtractPromptErrorText(properties, "reason");
        var detail = TryExtractPromptErrorText(properties, "detail")
            ?? TryExtractPromptErrorText(properties, "details")
            ?? TryExtractPromptErrorText(properties, "cause");

        if (!string.IsNullOrWhiteSpace(prefix) && !string.IsNullOrWhiteSpace(detail))
        {
            return string.Equals(prefix, detail, StringComparison.Ordinal) ? prefix : $"{prefix}: {detail}";
        }

        if (!string.IsNullOrWhiteSpace(prefix))
        {
            return prefix;
        }

        if (!string.IsNullOrWhiteSpace(detail))
        {
            return detail;
        }

        foreach (var propertyName in new[] { "status", "data", "body", "response" })
        {
            if (properties.TryGetProperty(propertyName, out var nested)
                && TryExtractPromptErrorText(nested, out var nestedText))
            {
                return nestedText;
            }
        }

        return properties.GetRawText();
    }

    private static string? TryExtractPromptErrorText(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object
            || !element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        return TryExtractPromptErrorText(value, out var text) ? text : null;
    }

    private static bool TryExtractPromptErrorText(JsonElement element, out string text)
    {
        text = string.Empty;
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                text = element.GetString() ?? string.Empty;
                return !string.IsNullOrWhiteSpace(text);
            case JsonValueKind.Object:
                foreach (var propertyName in new[] { "detail", "message", "error", "reason", "cause" })
                {
                    if (TryExtractPromptErrorText(element, propertyName) is { } nested
                        && !string.IsNullOrWhiteSpace(nested))
                    {
                        text = nested;
                        return true;
                    }
                }

                text = element.GetRawText();
                return true;
            case JsonValueKind.Array:
                var values = element.EnumerateArray()
                    .Select(item => TryExtractPromptErrorText(item, out var itemText) ? itemText : null)
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .Select(value => value!)
                    .ToArray();
                if (values.Length > 0)
                {
                    text = string.Join(Environment.NewLine, values);
                    return true;
                }

                break;
        }

        return false;
    }

    private async Task ApplyUpstreamStatusAsync(UpstreamSessionStatus status, CancellationToken cancellationToken)
    {
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            UpdateUpstreamStatus(status);
        }
        finally
        {
            _stateLock.Release();
        }
    }

    private async Task<bool> TryApplySafeChildTaskActivityAsync(
        string type,
        JsonElement properties,
        bool allowPendingObservation,
        string eventLoopSessionId,
        long eventLoopGeneration,
        long childTaskActivityGeneration,
        CancellationToken cancellationToken)
    {
        void RecordDecision(string action)
        {
            var source = allowPendingObservation ? "candidate" : "exact-bound";
            RecordDiagnosticEvent(
                "child-task-activity",
                type,
                false,
                $"{source}:{action}",
                GetDiagnosticMessageId(properties),
                GetDiagnosticPartId(properties),
                null,
                null,
                routeMode: "managed-global-event");
        }

        var normalizedChildSessionId = GetPreferredEventSessionId(properties)?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedChildSessionId))
        {
            RecordDecision("rejected:missing-child-session-id");
            return false;
        }
        var childSessionKey = normalizedChildSessionId!;
        ChildTaskActivityObservation? observation = null;
        ChildTaskMessageOwnership? messageOwnership = null;
        OpenCodeTaskActivitySummary? summary = null;
        UpstreamSessionStatus? childStatus = null;
        var hasActivityFact = type switch
        {
            "message.part.updated" => properties.TryGetProperty("part", out var part)
                                      && TryReadChildTaskActivityObservationFromPart(part, childSessionKey, out observation),
            _ => false,
        };
        var hasMessageOwnership = TryReadChildTaskMessageOwnership(
            type,
            properties,
            childSessionKey,
            out messageOwnership);
        if (type == "session.status" && TryParseUpstreamStatusFromProperties(properties, out var status))
        {
            childStatus = status;
            summary = TryCreateChildRetryActivitySummary(status);
        }

        if (!hasActivityFact && !hasMessageOwnership && childStatus is null)
        {
            var knownLifecycleCount = string.Equals(type, "message.part.updated", StringComparison.Ordinal)
                ? CountChildTaskLifecyclesForSession(childSessionKey)
                : 0;
            RecordDecision($"rejected:no-complete-activity-fact:{DescribeChildActivityPartShape(properties)}:known{knownLifecycleCount}");
            return false;
        }

        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (childTaskActivityGeneration != Interlocked.Read(ref _childTaskActivityGeneration)
                || !IsCurrentEventLoopSession(eventLoopSessionId, eventLoopGeneration))
            {
                RecordDecision("rejected:stale-generation");
                return false;
            }

            var safeMatches = GetSafeActiveChildTasksInOrder(includeResumedActivity: true)
                .Where(task => string.Equals(task.ChildSession.SessionId, childSessionKey, StringComparison.Ordinal))
                .ToArray();
            if (safeMatches.Length == 0 && allowPendingObservation)
            {
                var knownLifecycleCount = CountChildTaskLifecyclesForSession(childSessionKey);
                if (GetDefinitivelyDisqualifiedChildSessionIds().Contains(childSessionKey))
                {
                    RemovePendingChildTaskActivity(childSessionKey);
                    RecordDecision($"rejected:definitively-disqualified-child:known{knownLifecycleCount}");
                }
                else
                {
                    RetainPendingChildTaskActivity(
                        childSessionKey,
                        observation,
                        childStatus is not null,
                        summary,
                        messageOwnership);
                    RecordDecision($"buffered:awaiting-exact-binding:known{knownLifecycleCount}");
                }

                return false;
            }

            if (safeMatches.Length != 1 || !safeMatches[0].CanPublishInvocationActivity)
            {
                RemovePendingChildTaskActivity(childSessionKey);
                var cleared = ClearChildTaskActivityStateForChild(childSessionKey);
                RecordDecision(cleared
                    ? "cleared:ambiguous-or-unauthorized-binding"
                    : "rejected:ambiguous-or-unauthorized-binding");
                return cleared;
            }

            if (safeMatches[0].Status != OpenCodeToolStatus.Running)
            {
                RetainPendingChildTaskActivity(
                    childSessionKey,
                    observation,
                    childStatus is not null,
                    summary,
                    messageOwnership);
                RecordDecision("buffered:awaiting-running-binding");
                return false;
            }

            var task = safeMatches[0];
            var taskKey = task.TaskKey;
            var subscription = EnsureChildTaskActivitySubscription(
                task,
                out var subscriptionChanged,
                allowDurableBoundaryBootstrap: hasActivityFact,
                messageOwnership: messageOwnership);
            if (subscription.Failed)
            {
                var cleared = ClearChildTaskActivityStateForTask(taskKey);
                RecordDecision($"rejected:{subscription.FailureReason ?? "state-init-failed"}");
                return subscriptionChanged || cleared;
            }

            var promotedObservation = TakeAuthorizedUnownedChildTaskActivity(subscription);
            var bufferedUnownedObservation = observation?.Tools.Any(tool =>
                !subscription.AuthorizedAssistantMessageIds.Contains(tool.Identity.MessageId)
                && !subscription.MessageOwnership.ContainsKey(tool.Identity.MessageId)) == true;
            observation = FilterChildTaskActivityObservation(subscription, observation);
            if (subscription.Failed)
            {
                var cleared = ClearChildTaskActivityStateForTask(taskKey);
                RecordDecision($"rejected:{subscription.FailureReason ?? "state-init-failed"}");
                return subscriptionChanged || cleared;
            }
            if (promotedObservation is not null)
            {
                observation = observation is null
                    ? promotedObservation
                    : new ChildTaskActivityObservation(promotedObservation.Tools.Concat(observation.Tools).ToArray());
            }

            if (!subscription.Initialized)
            {
                BufferChildTaskActivityObservation(
                    subscription,
                    observation,
                    childStatus is not null,
                    summary);
                if (subscription.Failed)
                {
                    var cleared = ClearChildTaskActivityStateForTask(taskKey);
                    RecordDecision($"rejected:{subscription.FailureReason ?? "state-init-failed"}");
                    return subscriptionChanged || cleared;
                }

                RecordDecision(subscription.Failed
                    ? "rejected:state-init-failed"
                    : "buffered:state-init-in-flight");
                return subscriptionChanged && RebuildChildTaskActivitySummaries();
            }

            if (observation is not null)
            {
                var activitySummary = ApplyChildTaskActivityObservation(taskKey, observation);
                if (_observedChildTaskActivity.TryGetValue(taskKey, out var observed)
                    && observed.ConflictDetected)
                {
                    MarkChildTaskActivitySubscriptionFailed(subscription);
                    var cleared = ClearChildTaskActivityStateForTask(taskKey);
                    RecordDecision("rejected:conflicting-tool-identity");
                    return cleared;
                }

                var changed = SetRetainedChildTaskActivitySummary(taskKey, activitySummary);
                RecordDecision(changed ? "applied:tool-observation" : "observed:tool-no-change");
                return changed;
            }

            if (hasActivityFact)
            {
                RecordDecision(subscription.RequiresExactTurnBoundary
                    ? bufferedUnownedObservation
                        ? "buffered:awaiting-message-ownership"
                        : "rejected:tool-outside-exact-turn"
                    : "rejected:tool-outside-exact-turn");
                return subscriptionChanged;
            }

            if (hasMessageOwnership)
            {
                RecordDecision(subscription.InitializationStarted
                    ? "observed:message-ownership"
                    : "buffered:awaiting-turn-boundary");
                return subscriptionChanged;
            }

            if (subscription.RequiresExactTurnBoundary && childStatus is not null)
            {
                var cleared = SetRetryChildTaskActivitySummary(taskKey, null);
                RecordDecision("rejected:retry-outside-exact-turn");
                return cleared;
            }

            var retryChanged = SetRetryChildTaskActivitySummary(taskKey, summary);
            RecordDecision(retryChanged
                ? summary is null ? "applied:retry-cleared" : "applied:retry"
                : summary is null ? "observed:retry-clear-no-change" : "observed:retry-no-change");
            return retryChanged;
        }
        finally
        {
            _stateLock.Release();
        }
    }

    private static OpenCodeTaskActivitySummary? TryCreateChildRetryActivitySummary(UpstreamSessionStatus status)
    {
        var normalized = new OpenCodeToolPresentationFacts { Description = status.RetryMessage };
        return string.Equals(status.Type, "retry", StringComparison.OrdinalIgnoreCase) && status.RetryAttempt is > 0
            ? new OpenCodeTaskActivitySummary("retry", OpenCodeToolStatus.Running, normalized.Description, DateTimeOffset.UtcNow)
            {
                Kind = OpenCodeTaskActivitySummaryKind.Retry,
                RetryAttempt = status.RetryAttempt,
            }
            : null;
    }

    private static bool TryReadChildTaskActivityObservationFromPart(
        JsonElement part,
        string expectedChildSessionId,
        out ChildTaskActivityObservation? observation)
    {
        observation = null;
        if (!TryReadOptionalSingleText(part, out var messageId, "messageID")
            || string.IsNullOrWhiteSpace(messageId)
            || !TryReadObservedChildToolPart(
                part,
                messageId.Trim(),
                expectedChildSessionId,
                TryReadChildActivityMessageCreatedAt(part),
                TryReadChildActivityPartOrdinal(part),
                out var observed))
        {
            return false;
        }

        observation = new ChildTaskActivityObservation([observed]);
        return true;
    }

    private static bool TryReadChildTaskMessageOwnership(
        string type,
        JsonElement properties,
        string expectedChildSessionId,
        out ChildTaskMessageOwnership? ownership)
    {
        ownership = null;
        if (!string.Equals(type, "message.updated", StringComparison.Ordinal)
            || !TryGetSingleProperty(properties, "info", out var info, out var duplicateInfo)
            || duplicateInfo
            || info.ValueKind != JsonValueKind.Object
            || !TryGetRequiredSingleString(info, "id", out var messageId)
            || !TryGetRequiredSingleString(info, "role", out var role)
            || role is not ("user" or "assistant")
            || !TryReadOptionalSingleText(info, out var ownerSessionId, "sessionID")
            || !string.IsNullOrWhiteSpace(ownerSessionId)
                && !string.Equals(ownerSessionId, expectedChildSessionId, StringComparison.Ordinal)
            || !TryReadOptionalSingleText(info, out var parentMessageId, "parentID")
            || !IsBoundedChildTaskActivityIdentity(messageId)
            || !string.IsNullOrWhiteSpace(parentMessageId)
                && !IsBoundedChildTaskActivityIdentity(parentMessageId))
        {
            return false;
        }

        ownership = new ChildTaskMessageOwnership(
            messageId.Trim(),
            string.IsNullOrWhiteSpace(parentMessageId) ? null : parentMessageId.Trim(),
            role == "user" ? OpenCodeMessageRole.User : OpenCodeMessageRole.Assistant);
        return true;
    }

    private static string DescribeChildActivityPartShape(JsonElement properties)
    {
        if (!properties.TryGetProperty("part", out var part) || part.ValueKind != JsonValueKind.Object)
        {
            return "part-missing";
        }

        var type = NormalizeToken(GetOptionalString(part, "type")) ?? "missing";
        if (!string.Equals(type, "tool", StringComparison.Ordinal))
        {
            return $"part-{type}";
        }

        var hasState = part.TryGetProperty("state", out var state) && state.ValueKind == JsonValueKind.Object;
        var status = hasState ? NormalizeToken(GetOptionalString(state, "status")) ?? "missing" : "missing";
        var hasTitle = hasState && !string.IsNullOrWhiteSpace(GetOptionalString(state, "title"));
        return $"part-tool:id{HasNonBlankString(part, "id")}:call{HasNonBlankString(part, "callID")}:msg{HasNonBlankString(part, "messageID")}:owner{HasNonBlankString(part, "sessionID")}:name{HasNonBlankString(part, "tool")}:state{hasState}:title{hasTitle}:status-{status}";
    }

    private static bool HasNonBlankString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var value)
            && value.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(value.GetString());
    }

    private int CountChildTaskLifecyclesForSession(string childSessionId)
    {
        return ExtractChildTaskLifecycles(_liveMessages, SessionId, Capabilities.ChildSessions)
            .Count(lifecycle => string.Equals(lifecycle.ChildSession.SessionId, childSessionId, StringComparison.Ordinal));
    }

    private static bool TryReadObservedChildToolPart(
        JsonElement part,
        string expectedMessageId,
        string expectedChildSessionId,
        DateTimeOffset? messageCreatedAt,
        int partOrdinal,
        out ObservedChildToolPart observed)
    {
        observed = default;
        if (!IsToolPart(part)
            || !TryGetRequiredSingleString(part, "id", out var partId)
            || !TryGetRequiredSingleString(part, "callID", out var callId)
            || !TryReadOptionalSingleText(part, out var partMessageId, "messageID")
            || !TryReadOptionalSingleText(part, out var partOwner, "sessionID")
            || !string.IsNullOrWhiteSpace(partMessageId)
                && !string.Equals(partMessageId, expectedMessageId, StringComparison.Ordinal)
            || !string.IsNullOrWhiteSpace(partOwner)
                && !string.Equals(partOwner, expectedChildSessionId, StringComparison.Ordinal))
        {
            return false;
        }

        if (!TryGetSingleProperty(part, "state", out var state, out var duplicateState)
            || duplicateState
            || state.ValueKind != JsonValueKind.Object
            || !TryGetRequiredSingleString(state, "status", out var status)
            || !TryParseCurrentOrCompletedToolActivityStatus(status, out _))
        {
            return false;
        }

        TryReadTitledChildTaskActivitySummaryFromToolPart(part, out var titledSummary);
        observed = new ObservedChildToolPart(
            new ObservedChildToolIdentity(expectedMessageId, partId.Trim(), callId.Trim()),
            callId.Trim(),
            new ChildTaskActivityOrder(messageCreatedAt, expectedMessageId, Math.Max(0, partOrdinal), partId.Trim()),
            titledSummary);
        return true;
    }

    private static DateTimeOffset? TryReadChildActivityMessageCreatedAt(JsonElement source)
    {
        if (!TryGetSingleProperty(source, "time", out var time, out var duplicateTime)
            || duplicateTime
            || time.ValueKind != JsonValueKind.Object
            || !TryGetSingleProperty(time, "created", out var created, out var duplicateCreated)
            || duplicateCreated
            || created.ValueKind != JsonValueKind.Number
            || !created.TryGetInt64(out var milliseconds)
            || milliseconds < 0)
        {
            return null;
        }

        try
        {
            return DateTimeOffset.FromUnixTimeMilliseconds(milliseconds);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static int TryReadChildActivityPartOrdinal(JsonElement part)
    {
        foreach (var name in new[] { "index", "ordinal" })
        {
            if (TryGetSingleProperty(part, name, out var value, out var duplicate)
                && !duplicate
                && value.ValueKind == JsonValueKind.Number
                && value.TryGetInt32(out var ordinal)
                && ordinal >= 0)
            {
                return ordinal;
            }
        }

        return int.MaxValue;
    }

    private OpenCodeTaskActivitySummary? ApplyChildTaskActivityObservation(
        OpenCodeSessionBoundTaskKey taskKey,
        ChildTaskActivityObservation observation)
    {
        if (!_observedChildTaskActivity.TryGetValue(taskKey, out var state))
        {
            state = new ChildTaskObservedActivityState();
            _observedChildTaskActivity.Add(taskKey, state);
        }

        ApplyChildTaskActivityObservation(state, observation, ChildTaskMaxParts);
        return SelectChildTaskActivitySummary(state);
    }

    private static void ApplyChildTaskActivityObservation(
        ChildTaskObservedActivityState state,
        ChildTaskActivityObservation observation,
        int maxParts)
    {
        if (state.ConflictDetected)
        {
            return;
        }

        foreach (var tool in observation.Tools)
        {
            var callIdentity = new ObservedChildToolCallIdentity(tool.Identity.MessageId, tool.Identity.ToolCallId);
            if (state.Parts.TryGetValue(tool.Identity.PartId, out var existingPartIdentity)
                    && existingPartIdentity != tool.Identity
                || state.Calls.TryGetValue(callIdentity, out var existingCallIdentity)
                    && existingCallIdentity != tool.Identity)
            {
                state.MarkConflict();
                return;
            }

            if (state.Tools.TryGetValue(tool.Identity, out var existing))
            {
                if (!string.Equals(existing.CallId, tool.CallId, StringComparison.Ordinal))
                {
                    state.MarkConflict();
                    return;
                }

                var order = MergeChildTaskActivityOrder(existing.Order, tool.Order);
                state.Tools[tool.Identity] = tool.TitledSummary is null
                    ? existing with { Order = order }
                    : tool with { Order = order };
                continue;
            }

            if (state.Tools.Count >= maxParts)
            {
                continue;
            }

            state.Parts.Add(tool.Identity.PartId, tool.Identity);
            state.Calls.Add(callIdentity, tool.Identity);
            state.Tools.Add(tool.Identity, tool);
        }
    }

    private static ChildTaskActivityOrder MergeChildTaskActivityOrder(
        ChildTaskActivityOrder existing,
        ChildTaskActivityOrder incoming)
    {
        return new ChildTaskActivityOrder(
            existing.MessageCreatedAt ?? incoming.MessageCreatedAt,
            existing.MessageId,
            existing.PartOrdinal == int.MaxValue ? incoming.PartOrdinal : existing.PartOrdinal,
            existing.PartId);
    }

    private static OpenCodeTaskActivitySummary? SelectChildTaskActivitySummary(ChildTaskObservedActivityState state)
    {
        var latestTitled = state.Tools.Values
            .Where(static tool => tool.TitledSummary is not null)
            .OrderBy(static tool => tool.Order, ChildTaskActivityOrderComparer.Instance)
            .LastOrDefault();
        return latestTitled.TitledSummary
            ?? (state.Tools.Count > 0
                ? CreateToolCallCountSummary(
                    state.Tools.Count,
                    OpenCodeToolStatus.Running)
                : null);
    }

    private static bool IsToolPart(JsonElement part)
    {
        return string.Equals(GetOptionalString(part, "type"), "tool", StringComparison.Ordinal);
    }

    private static bool TryReadTitledChildTaskActivitySummaryFromToolPart(JsonElement part, out OpenCodeTaskActivitySummary? summary)
    {
        summary = null;
        if (!part.TryGetProperty("state", out var state)
            || state.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var normalized = new OpenCodeToolPresentationFacts
        {
            Name = GetOptionalString(part, "tool"),
            Description = GetOptionalString(state, "title"),
        };
        if (string.IsNullOrWhiteSpace(normalized.Name)
            || string.IsNullOrWhiteSpace(normalized.Description))
        {
            return false;
        }

        if (!TryParseCurrentOrCompletedToolActivityStatus(GetOptionalString(state, "status"), out var status))
        {
            return false;
        }

        summary = new OpenCodeTaskActivitySummary(
            normalized.Name,
            status,
            normalized.Description,
            DateTimeOffset.UtcNow);
        return true;
    }

    private static OpenCodeTaskActivitySummary CreateToolCallCountSummary(int toolCallCount, OpenCodeToolStatus status)
    {
        return new OpenCodeTaskActivitySummary("toolcalls", status, null, DateTimeOffset.UtcNow)
        {
            Kind = OpenCodeTaskActivitySummaryKind.ToolCallCount,
            ToolCallCount = toolCallCount,
        };
    }

    private static bool TryParseCurrentOrCompletedToolActivityStatus(string? status, out OpenCodeToolStatus parsed)
    {
        switch (status)
        {
            case "running":
                parsed = OpenCodeToolStatus.Running;
                return true;
            case "completed":
                parsed = OpenCodeToolStatus.Completed;
                return true;
            default:
                parsed = OpenCodeToolStatus.Pending;
                return false;
        }
    }

    private static string? TryReadToolInputDescription(JsonElement part, JsonElement state)
    {
        foreach (var container in new[] { state, part })
        {
            foreach (var propertyName in new[] { "input", "arguments", "args", "params", "parameters" })
            {
                if (container.TryGetProperty(propertyName, out var value)
                    && TryReadDescriptionValue(value) is { } description)
                {
                    return description;
                }
            }
        }

        return null;
    }

    private static string? FirstNonBlankOrNull(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }

    private static string? TryReadDescriptionValue(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            return FirstNonBlankOrNull(
                GetOptionalString(value, "description"),
                GetOptionalString(value, "title"),
                GetOptionalString(value, "command"));
        }

        if (value.ValueKind == JsonValueKind.String)
        {
            var text = value.GetString();
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            try
            {
                using var document = JsonDocument.Parse(text);
                return document.RootElement.ValueKind == JsonValueKind.Object
                    ? TryReadDescriptionValue(document.RootElement)
                    : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        return null;
    }

    private static bool IsBoundedChildTaskActivityIdentity(string? value)
    {
        return !string.IsNullOrWhiteSpace(value)
            && value.Length <= PendingChildTaskActivityMaxIdentityLength;
    }

    private static bool IsBoundedPendingChildTaskActivityObservation(ChildTaskActivityObservation observation)
    {
        return observation.Tools.All(static tool =>
            IsBoundedChildTaskActivityIdentity(tool.Identity.MessageId)
            && IsBoundedChildTaskActivityIdentity(tool.Identity.PartId)
            && IsBoundedChildTaskActivityIdentity(tool.Identity.ToolCallId)
            && IsBoundedChildTaskActivityIdentity(tool.CallId)
            && IsBoundedChildTaskActivityIdentity(tool.Order.MessageId)
            && IsBoundedChildTaskActivityIdentity(tool.Order.PartId));
    }

    private static OpenCodeTaskActivitySummary? NormalizePendingChildTaskActivitySummary(OpenCodeTaskActivitySummary? summary)
    {
        if (summary is null)
        {
            return null;
        }

        var normalized = new OpenCodeToolPresentationFacts
        {
            Name = summary.ToolName,
            Description = summary.Title,
        };
        if (string.IsNullOrWhiteSpace(normalized.Name))
        {
            return null;
        }

        return summary with
        {
            ToolName = normalized.Name,
            Title = normalized.Description,
        };
    }

    private void RetainPendingChildTaskActivity(
        string childSessionId,
        ChildTaskActivityObservation? observation,
        bool replaceRetrySummary,
        OpenCodeTaskActivitySummary? retrySummary,
        ChildTaskMessageOwnership? messageOwnership)
    {
        if (observation is not null && !IsBoundedPendingChildTaskActivityObservation(observation))
        {
            return;
        }

        if (messageOwnership is not null
            && (!IsBoundedChildTaskActivityIdentity(messageOwnership.MessageId)
                || !string.IsNullOrWhiteSpace(messageOwnership.ParentMessageId)
                    && !IsBoundedChildTaskActivityIdentity(messageOwnership.ParentMessageId)))
        {
            return;
        }

        observation = observation is null
            ? null
            : new ChildTaskActivityObservation(observation.Tools
                .Select(static tool => tool with
                {
                    TitledSummary = NormalizePendingChildTaskActivitySummary(tool.TitledSummary),
                })
                .ToArray());
        retrySummary = NormalizePendingChildTaskActivitySummary(retrySummary);

        if (!_pendingChildTaskActivity.TryGetValue(childSessionId, out var pending))
        {
            if (observation is null && (!replaceRetrySummary || retrySummary is null) && messageOwnership is null
                || _pendingChildTaskActivity.Count >= PendingChildTaskActivityMaxChildren)
            {
                return;
            }

            pending = new PendingChildTaskActivityState();
            _pendingChildTaskActivity.Add(childSessionId, pending);
        }

        if (!pending.ConflictDetected && observation is not null)
        {
            ApplyChildTaskActivityObservation(pending.ObservedActivity, observation, PendingChildTaskActivityMaxParts);
            if (pending.ObservedActivity.ConflictDetected)
            {
                pending.ConflictDetected = true;
            }
        }

        if (!pending.ConflictDetected
            && messageOwnership is not null
            && (pending.MessageOwnership.ContainsKey(messageOwnership.MessageId)
                || pending.MessageOwnership.Count < PendingChildTaskActivityMaxParts))
        {
            if (pending.MessageOwnership.TryGetValue(messageOwnership.MessageId, out var existingOwnership)
                && existingOwnership != messageOwnership)
            {
                pending.ConflictDetected = true;
            }
            else
            {
                pending.MessageOwnership.TryAdd(messageOwnership.MessageId, messageOwnership);
            }
        }

        if (pending.ConflictDetected)
        {
            pending.ObservedActivity.Clear();
            pending.MessageOwnership.Clear();
            pending.RetrySummary = null;
        }
        else if (replaceRetrySummary)
        {
            pending.RetrySummary = retrySummary;
        }

        if (pending.ObservedActivity.Tools.Count == 0
            && pending.MessageOwnership.Count == 0
            && pending.RetrySummary is null
            && !pending.ConflictDetected)
        {
            _pendingChildTaskActivity.Remove(childSessionId);
            SchedulePendingChildTaskActivityExpiry();
            return;
        }

        pending.ObservedAtTimestamp = _timeProvider.GetTimestamp();
        SchedulePendingChildTaskActivityExpiry();
    }

    private void RemovePendingChildTaskActivity(string childSessionId)
    {
        if (_pendingChildTaskActivity.Remove(childSessionId))
        {
            SchedulePendingChildTaskActivityExpiry();
        }
    }

    private void SchedulePendingChildTaskActivityExpiry()
    {
        var nowTimestamp = _timeProvider.GetTimestamp();
        var dueTime = _pendingChildTaskActivity.Values
            .Select(pending => PendingChildTaskActivityLifetime - _timeProvider.GetElapsedTime(pending.ObservedAtTimestamp, nowTimestamp))
            .DefaultIfEmpty(Timeout.InfiniteTimeSpan)
            .Min();
        if (dueTime != Timeout.InfiniteTimeSpan && dueTime < TimeSpan.Zero)
        {
            dueTime = TimeSpan.Zero;
        }

        lock (_pendingChildTaskActivityTimerSync)
        {
            if (_disposed)
            {
                return;
            }

            if (_pendingChildTaskActivityTimer is null)
            {
                if (dueTime == Timeout.InfiniteTimeSpan)
                {
                    return;
                }

                var registration = new PendingChildTaskActivityTimerRegistration(
                    this,
                    _pendingChildTaskActivityTimerGeneration);
                _pendingChildTaskActivityTimer = _timeProvider.CreateTimer(
                    static state =>
                    {
                        var timerRegistration = (PendingChildTaskActivityTimerRegistration)state!;
                        timerRegistration.Owner.OnPendingChildTaskActivityExpiry(timerRegistration.Generation);
                    },
                    registration,
                    Timeout.InfiniteTimeSpan,
                    Timeout.InfiniteTimeSpan);
            }

            _pendingChildTaskActivityTimer.Change(dueTime, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnPendingChildTaskActivityExpiry(long generation)
    {
        lock (_pendingChildTaskActivityTimerSync)
        {
            if (_disposed || generation != _pendingChildTaskActivityTimerGeneration)
            {
                return;
            }

            _pendingChildTaskActivityTimerCallbacks++;
            _pendingChildTaskActivityTimerDrained ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        _ = ExpirePendingChildTaskActivityAsync(generation);
    }

    private async Task ExpirePendingChildTaskActivityAsync(long generation)
    {
        try
        {
            await _stateLock.WaitAsync(_disposeCts.Token).ConfigureAwait(false);
            try
            {
                lock (_pendingChildTaskActivityTimerSync)
                {
                    if (_disposed || generation != _pendingChildTaskActivityTimerGeneration)
                    {
                        return;
                    }
                }

                var now = _timeProvider.GetTimestamp();
                foreach (var childSessionId in _pendingChildTaskActivity
                             .Where(pair => _timeProvider.GetElapsedTime(pair.Value.ObservedAtTimestamp, now) >= PendingChildTaskActivityLifetime)
                             .Select(static pair => pair.Key)
                             .ToArray())
                {
                    _pendingChildTaskActivity.Remove(childSessionId);
                }

                SchedulePendingChildTaskActivityExpiry();
            }
            finally
            {
                _stateLock.Release();
            }
        }
        catch (OperationCanceledException) when (_disposeCts.IsCancellationRequested)
        {
        }
        finally
        {
            lock (_pendingChildTaskActivityTimerSync)
            {
                _pendingChildTaskActivityTimerCallbacks--;
                if (_pendingChildTaskActivityTimerCallbacks == 0)
                {
                    _pendingChildTaskActivityTimerDrained?.TrySetResult();
                    _pendingChildTaskActivityTimerDrained = null;
                }
            }
        }
    }

    private ITimer? DetachPendingChildTaskActivityTimer()
    {
        lock (_pendingChildTaskActivityTimerSync)
        {
            _pendingChildTaskActivityTimerGeneration++;
            var timer = _pendingChildTaskActivityTimer;
            _pendingChildTaskActivityTimer = null;
            return timer;
        }
    }

    private ITimer? InvalidatePendingChildTaskActivity()
    {
        Interlocked.Increment(ref _childTaskActivityGeneration);
        CancelAllChildTaskActivitySubscriptions();
        _pendingChildTaskActivity.Clear();
        return DetachPendingChildTaskActivityTimer();
    }

    private async Task DrainPendingChildTaskActivityTimerAsync(ITimer? timer)
    {
        if (timer is not null)
        {
            await timer.DisposeAsync().ConfigureAwait(false);
        }

        Task drain;
        lock (_pendingChildTaskActivityTimerSync)
        {
            drain = _pendingChildTaskActivityTimerCallbacks == 0
                ? Task.CompletedTask
                : _pendingChildTaskActivityTimerDrained!.Task;
        }

        await drain.ConfigureAwait(false);
    }

    private bool SetRetainedChildTaskActivitySummary(OpenCodeSessionBoundTaskKey taskKey, OpenCodeTaskActivitySummary? summary)
    {
        if (summary is { Kind: OpenCodeTaskActivitySummaryKind.ToolCallCount }
            && _retainedChildTaskActivitySummaries.TryGetValue(taskKey, out var retained)
            && IsTitledToolActivitySummary(retained))
        {
            return false;
        }

        var changed = summary is null
            ? _retainedChildTaskActivitySummaries.Remove(taskKey)
            : !_retainedChildTaskActivitySummaries.TryGetValue(taskKey, out var existing) || !TaskActivitySummariesVisiblyEqual(existing, summary);
        if (!changed)
        {
            return false;
        }

        if (summary is not null)
        {
            _retainedChildTaskActivitySummaries[taskKey] = summary;
        }

        return RebuildChildTaskActivitySummaries();
    }

    private static bool IsTitledToolActivitySummary(OpenCodeTaskActivitySummary summary)
    {
        return summary.Kind == OpenCodeTaskActivitySummaryKind.Tool
               && summary.Status is OpenCodeToolStatus.Running or OpenCodeToolStatus.Completed
               && !string.IsNullOrWhiteSpace(summary.ToolName)
               && !string.IsNullOrWhiteSpace(summary.Title);
    }

    private bool SetRetryChildTaskActivitySummary(OpenCodeSessionBoundTaskKey taskKey, OpenCodeTaskActivitySummary? summary)
    {
        var changed = summary is null
            ? _retryChildTaskActivitySummaries.Remove(taskKey)
            : !_retryChildTaskActivitySummaries.TryGetValue(taskKey, out var existing) || !TaskActivitySummariesVisiblyEqual(existing, summary);
        if (!changed)
        {
            return false;
        }

        if (summary is not null)
        {
            _retryChildTaskActivitySummaries[taskKey] = summary;
        }

        return RebuildChildTaskActivitySummaries();
    }

    private bool ClearChildTaskActivityStateForChild(string childSessionId)
    {
        var matchingKeys = ExtractChildTaskLifecycles(_liveMessages, SessionId, Capabilities.ChildSessions)
            .Where(lifecycle => string.Equals(lifecycle.ChildSession.SessionId, childSessionId, StringComparison.Ordinal))
            .Select(lifecycle => new OpenCodeSessionBoundTaskKey(
                lifecycle.ParentSessionId,
                lifecycle.SourceMessageId,
                lifecycle.ToolCallId))
            .ToHashSet();
        var changed = false;
        foreach (var key in matchingKeys)
        {
            changed |= _retainedChildTaskActivitySummaries.Remove(key);
            changed |= _retryChildTaskActivitySummaries.Remove(key);
            changed |= _observedChildTaskActivity.Remove(key);
        }

        return changed && RebuildChildTaskActivitySummaries();
    }

    private bool ClearChildTaskActivityStateForTask(OpenCodeSessionBoundTaskKey taskKey)
    {
        var changed = _retainedChildTaskActivitySummaries.Remove(taskKey);
        changed |= _retryChildTaskActivitySummaries.Remove(taskKey);
        changed |= _observedChildTaskActivity.Remove(taskKey);
        return changed && RebuildChildTaskActivitySummaries();
    }

    private OpenCodeSessionChangeKind PruneChildTaskActivitySummariesToSafeActiveTasks()
    {
        var safeActiveTasks = GetPublishableChildTasks();
        var changed = ReconcileChildTaskActivitySubscriptions(safeActiveTasks);
        DropDisqualifiedPendingChildTaskActivity();
        var safeActiveTaskKeys = safeActiveTasks
            .Select(static task => task.TaskKey)
            .ToHashSet();
        changed |= RemoveInactiveChildActivitySummaries(_retainedChildTaskActivitySummaries, safeActiveTaskKeys);
        changed |= RemoveInactiveChildActivitySummaries(_retryChildTaskActivitySummaries, safeActiveTaskKeys);
        changed |= RemoveInactiveObservedChildActivity(_observedChildTaskActivity, safeActiveTaskKeys);
        return changed && RebuildChildTaskActivitySummaries()
            ? OpenCodeSessionChangeKind.ToolActivity
            : OpenCodeSessionChangeKind.None;
    }

    private void DropDisqualifiedPendingChildTaskActivity()
    {
        if (_pendingChildTaskActivity.Count == 0)
        {
            return;
        }

        var disqualifiedChildSessionIds = GetDefinitivelyDisqualifiedChildSessionIds();

        foreach (var childSessionId in _pendingChildTaskActivity.Keys
                     .Where(disqualifiedChildSessionIds.Contains)
                     .ToArray())
        {
            _pendingChildTaskActivity.Remove(childSessionId);
        }

        SchedulePendingChildTaskActivityExpiry();
    }

    private HashSet<string> GetDefinitivelyDisqualifiedChildSessionIds()
    {
        var lifecycleGroups = ExtractChildTaskLifecycles(_liveMessages, SessionId, Capabilities.ChildSessions)
            .Where(static lifecycle => !string.IsNullOrWhiteSpace(lifecycle.ChildSession.SessionId))
            .GroupBy(static lifecycle => lifecycle.ChildSession.SessionId, StringComparer.Ordinal)
            .ToArray();
        var uniquelyEligibleActiveChildSessionIds = lifecycleGroups
            .Where(static group =>
            {
                var active = group.Where(static lifecycle => lifecycle.IsActive).ToArray();
                return active.Length == 1 && IsEligiblePendingChildTaskActivity(active[0]);
            })
            .Select(static group => group.Key)
            .ToHashSet(StringComparer.Ordinal);
        var disqualifiedChildSessionIds = lifecycleGroups
            .Where(group => !uniquelyEligibleActiveChildSessionIds.Contains(group.Key))
            .Select(static group => group.Key)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var child in Capabilities.ChildSessions)
        {
            if (!string.IsNullOrWhiteSpace(child.SessionId)
                && (child.TaskOriginAmbiguous || child.TaskOrigin?.Background == true))
            {
                disqualifiedChildSessionIds.Add(child.SessionId);
            }
        }

        foreach (var part in _liveMessages
                     .SelectMany(static message => message.Parts.OfType<OpenCodeToolMessagePart>())
                     .Where(static part => IsTaskToolPart(part)))
        {
            if (part.PresentationFacts is not { TaskChildSessionId: { } childSessionId } facts
                || uniquelyEligibleActiveChildSessionIds.Contains(childSessionId)
                || part.Status is not (OpenCodeToolStatus.Completed or OpenCodeToolStatus.Error)
                    && facts.TaskInputClassification is not (OpenCodeTaskInputClassification.Malformed
                        or OpenCodeTaskInputClassification.Ambiguous)
                    && facts.Background != true
                    && !facts.BackgroundMalformed
                    && facts.TaskMetadataBackground != true
                    && !facts.TaskMetadataMalformed)
            {
                continue;
            }

            disqualifiedChildSessionIds.Add(childSessionId);
        }

        return disqualifiedChildSessionIds;
    }

    private static bool IsEligiblePendingChildTaskActivity(OpenCodeChildTaskLifecycle lifecycle)
    {
        return lifecycle.InputClassification is not (OpenCodeTaskInputClassification.Malformed
                   or OpenCodeTaskInputClassification.Ambiguous)
               && lifecycle.OriginBackground != true
               && (lifecycle.Authority != OpenCodeTaskBindingAuthority.ExactLiveOrigin
                   || lifecycle.InputClassification != OpenCodeTaskInputClassification.Supplied
                   || lifecycle.InvocationActivityAuthorized);
    }

    private static bool RemoveInactiveChildActivitySummaries(
        Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary> summaries,
        HashSet<OpenCodeSessionBoundTaskKey> safeActiveTaskKeys)
    {
        var changed = false;
        foreach (var taskKey in summaries.Keys.ToArray())
        {
            if (!safeActiveTaskKeys.Contains(taskKey))
            {
                changed |= summaries.Remove(taskKey);
            }
        }

        return changed;
    }

    private static bool RemoveInactiveObservedChildActivity(
        Dictionary<OpenCodeSessionBoundTaskKey, ChildTaskObservedActivityState> observations,
        HashSet<OpenCodeSessionBoundTaskKey> safeActiveTaskKeys)
    {
        var changed = false;
        foreach (var taskKey in observations.Keys.ToArray())
        {
            if (!safeActiveTaskKeys.Contains(taskKey))
            {
                changed |= observations.Remove(taskKey);
            }
        }

        return changed;
    }

    private bool RebuildChildTaskActivitySummaries()
    {
        var next = new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>(_retainedChildTaskActivitySummaries);
        foreach (var pair in _retryChildTaskActivitySummaries)
        {
            next[pair.Key] = pair.Value;
        }

        foreach (var receipt in SnapshotVerifiedCompletedTaskReceipts())
        {
            if (receipt.Summary is not null)
            {
                next[receipt.TaskKey] = receipt.Summary;
            }
        }

        if (ChildTaskActivitySummaryDictionariesEqual(ChildTaskActivitySummaries, next))
        {
            return false;
        }

        ChildTaskActivitySummaries = new ReadOnlyDictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>(next);
        return true;
    }

    private static bool ChildTaskActivitySummaryDictionariesEqual(
        IReadOnlyDictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary> left,
        IReadOnlyDictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary> right)
    {
        return left.Count == right.Count
               && left.All(pair => right.TryGetValue(pair.Key, out var candidate) && TaskActivitySummariesVisiblyEqual(pair.Value, candidate));
    }

    private static bool TaskActivitySummariesVisiblyEqual(OpenCodeTaskActivitySummary left, OpenCodeTaskActivitySummary right)
    {
        return left.Kind == right.Kind
               && left.Status == right.Status
               && string.Equals(left.ToolName, right.ToolName, StringComparison.Ordinal)
               && string.Equals(left.Title, right.Title, StringComparison.Ordinal)
               && left.ToolCallCount == right.ToolCallCount
               && left.Duration == right.Duration
               && left.RetryAttempt == right.RetryAttempt;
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

        var beforeAssistantLength = 0;
        var beforeReasoningLength = 0;
        var afterAssistantLength = 0;
        var afterReasoningLength = 0;
        var publishState = false;
        var routedPendingChangeKind = OpenCodeSessionChangeKind.None;
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureInitialized();
            beforeAssistantLength = GetAssistantAnswerTextLength(Messages);
            beforeReasoningLength = GetAssistantReasoningTextLength(Messages);
            var existing = _liveMessages.FirstOrDefault(message => string.Equals(message.Id, messageId, StringComparison.Ordinal));
            var message = ParseMessageInfo(info, existing?.Parts ?? Array.Empty<OpenCodeMessagePart>());
            var candidateMessages = UpsertLiveMessage(_liveMessages, message);
            if (!FitsBoundedLiveTail(candidateMessages))
            {
                return false;
            }
            var activeSubmittedPromptMessageUpdate = IsActiveSubmittedPromptMessageId(message.Id);
            if (TryBeginActivePendingSubmittedPromptProvisionalAlias(message))
            {
                MarkPendingLiveMessage(message.Id);
                routedPendingChangeKind |= ApplyLiveTranscriptMutation();
            }
            else
            {
                _liveMessages = candidateMessages;
                TryCoalesceEquivalentActivePendingSubmittedPrompt(message.Id);
                if (!activeSubmittedPromptMessageUpdate || IsActiveSubmittedPromptAccepted(message.Id))
                {
                    _optimisticRollbackMessageIds.Remove(message.Id);
                }

                ClearActivePendingSubmittedPromptProvisionalAliasWhenNoRollbackPending();
                if (!_livePartIdsByMessageId.ContainsKey(message.Id))
                {
                    _livePartIdsByMessageId[message.Id] = [];
                }

                ClearLiveMessageRemovalTombstone(message.Id);
                MarkPendingLiveMessage(message.Id);
                routedPendingChangeKind |= ApplyLiveTranscriptMutation();
            }

            afterAssistantLength = GetAssistantAnswerTextLength(Messages);
            afterReasoningLength = GetAssistantReasoningTextLength(Messages);
            publishState = TryApplySubmittedPromptAssistantActivityState();
        }
        finally
        {
            _stateLock.Release();
        }

        RecordDiagnosticSnapshotSseTextGrowth("message.updated", afterAssistantLength - beforeAssistantLength, afterReasoningLength - beforeReasoningLength);
        var changeKind = OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity | OpenCodeSessionChangeKind.Capabilities | routedPendingChangeKind;
        if (publishState)
        {
            changeKind |= OpenCodeSessionChangeKind.State;
        }

        NotifyChanged(changeKind);
        return true;
    }

    private async Task<bool> TryApplyMessageRemovedAsync(JsonElement properties, CancellationToken cancellationToken)
    {
        var messageId = GetOptionalString(properties, "messageID");
        if (string.IsNullOrWhiteSpace(messageId))
        {
            return false;
        }

        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        var changed = false;
        var routedPendingChangeKind = OpenCodeSessionChangeKind.None;
        try
        {
            EnsureInitialized();
            ClearPendingLiveMessage(messageId);
            _completedLiveStreamingPartIdsByMessageId.Remove(messageId);
            _optimisticRollbackMessageIds.Remove(messageId);
            ClearActivePendingSubmittedPromptProvisionalAlias(messageId);
            ClearActiveSubmittedPromptTurn(messageId);
            var messages = _liveMessages.ToList();
            if (messages.RemoveAll(message => string.Equals(message.Id, messageId, StringComparison.Ordinal)) == 0)
            {
                _liveTranscriptRevision++;
                MarkLiveMessageRemoved(messageId);
                return false;
            }

            _liveMessages = messages.ToReadOnly();
            _livePartIdsByMessageId.Remove(messageId);
            routedPendingChangeKind |= ApplyLiveTranscriptMutation();
            MarkLiveMessageRemoved(messageId);
            changed = true;
        }
        finally
        {
            _stateLock.Release();
        }

        if (changed)
        {
            NotifyChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity | OpenCodeSessionChangeKind.Capabilities | routedPendingChangeKind);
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

        var beforeAssistantLength = 0;
        var beforeReasoningLength = 0;
        var afterAssistantLength = 0;
        var afterReasoningLength = 0;
        var publishState = false;
        var routedPendingChangeKind = OpenCodeSessionChangeKind.None;
        var queueTaskMetadataRepair = false;
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        var activeSubmittedPromptPartApplied = false;
        try
        {
            EnsureInitialized();
            beforeAssistantLength = GetAssistantAnswerTextLength(Messages);
            beforeReasoningLength = GetAssistantReasoningTextLength(Messages);
            ClearPendingLivePart(messageId, partId);
            var sourceMessageId = messageId;
            if (TryApplyActiveSubmittedPromptPartUpdate(sourceMessageId, partId, partElement, out var activeSubmittedPromptMessageId))
            {
                ClearLivePartRemovalTombstone(activeSubmittedPromptMessageId!, partId);
                MarkPendingLivePart(sourceMessageId, partId);
                routedPendingChangeKind |= ApplyLiveTranscriptMutation();
                activeSubmittedPromptPartApplied = true;
            }

            if (!activeSubmittedPromptPartApplied)
            {
                var partWasParsedForProvisionalAlias = TryParseProvisionalSubmittedPromptPart(
                    sourceMessageId,
                    partId,
                    partElement,
                    out var provisionalAliasMessageId,
                    out var provisionalAliasPartIndex,
                    out var part);
                if (partWasParsedForProvisionalAlias)
                {
                    messageId = provisionalAliasMessageId!;
                }

                var messageIndex = FindLiveMessageIndex(messageId);
                if (messageIndex < 0)
                {
                    return false;
                }

                var message = _liveMessages[messageIndex];
                if (!partWasParsedForProvisionalAlias
                    && !TryParseMessagePart(partElement, GetDefaultTextFormat(message.Role), messageId, out part))
                {
                    return false;
                }

                RecordTaskMetadataTransitionFromPartElement(
                    "sse.message.part.updated",
                    "part-updated",
                    messageId,
                    partId,
                    partElement);
                queueTaskMetadataRepair = ShouldQueueMissingTaskMetadataRepair(part);

                var parts = message.Parts.ToList();
                var partIds = _livePartIdsByMessageId.TryGetValue(message.Id, out var retainedPartIds)
                    ? retainedPartIds.ToList()
                    : Enumerable.Range(0, parts.Count).Select(index => index.ToString(CultureInfo.InvariantCulture)).ToList();
                var isCompletedStreamingBoundary = IsCompletedStreamingPartBoundary(partElement, part);
                var partIndex = partWasParsedForProvisionalAlias
                    ? provisionalAliasPartIndex
                    : partIds.FindIndex(id => string.Equals(id, partId, StringComparison.Ordinal));
                if (partIndex >= 0 && partIndex < parts.Count)
                {
                    parts[partIndex] = isCompletedStreamingBoundary
                        ? part
                        : MergeLivePartUpdate(parts[partIndex], part);
                    if (partWasParsedForProvisionalAlias)
                    {
                        partIds[partIndex] = partId;
                    }
                }
                else
                {
                    partIndex = GetPartInsertIndex(partIds, partId);
                    partIds.Insert(partIndex, partId);
                    parts.Insert(partIndex, part);
                }

                var updatedMessage = message with { Parts = new ReadOnlyCollection<OpenCodeMessagePart>(parts) };
                var candidateMessages = _liveMessages.ToArray();
                candidateMessages[messageIndex] = updatedMessage;
                if (!FitsBoundedLiveTail(candidateMessages))
                {
                    return false;
                }

                ReplaceLiveMessagePartList(messageIndex, updatedMessage, partIds);
                UpdateCompletedLiveStreamingPartBoundary(message.Id, partId, isCompletedStreamingBoundary);
                ClearLivePartRemovalTombstone(message.Id, partId);
                MarkPendingLivePart(sourceMessageId, partId);
                TryCoalesceEquivalentActivePendingSubmittedPrompt(message.Id);
                TryCompleteActivePendingSubmittedPromptProvisionalAlias(sourceMessageId);
                routedPendingChangeKind |= ApplyLiveTranscriptMutation();
            }

            afterAssistantLength = GetAssistantAnswerTextLength(Messages);
            afterReasoningLength = GetAssistantReasoningTextLength(Messages);
            publishState = TryApplySubmittedPromptAssistantActivityState();
        }
        finally
        {
            _stateLock.Release();
        }

        RecordDiagnosticSnapshotSseTextGrowth("message.part.updated", afterAssistantLength - beforeAssistantLength, afterReasoningLength - beforeReasoningLength);
        var changeKind = OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity | OpenCodeSessionChangeKind.Capabilities | routedPendingChangeKind;
        if (publishState)
        {
            changeKind |= OpenCodeSessionChangeKind.State;
        }

        NotifyChanged(changeKind);
        if (queueTaskMetadataRepair)
        {
            QueueRefresh(
                OpenCodeSessionChangeKind.Children | OpenCodeSessionChangeKind.SessionCatalog | OpenCodeSessionChangeKind.Capabilities,
                "task-metadata-missing",
                CreateChildLifecycleReconcilePlan());
        }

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

        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        var changed = false;
        var routedPendingChangeKind = OpenCodeSessionChangeKind.None;
        try
        {
            EnsureInitialized();
            ClearPendingLivePart(messageId, partId);
            ClearCompletedLiveStreamingPart(messageId, partId);
            ClearActivePendingSubmittedPromptProvisionalAlias(messageId);
            ClearActiveSubmittedPromptPartAlias(messageId, partId);
            var messageIndex = FindLiveMessageIndex(messageId);
            if (messageIndex < 0)
            {
                _liveTranscriptRevision++;
                MarkLivePartRemoved(messageId, partId);
                return false;
            }

            var message = _liveMessages[messageIndex];
            var parts = message.Parts.ToList();
            var partIds = GetLivePartIds(message.Id, parts.Count);
            var partIndex = partIds.FindIndex(id => string.Equals(id, partId, StringComparison.Ordinal));
            if (partIndex < 0 || partIndex >= parts.Count)
            {
                _liveTranscriptRevision++;
                MarkLivePartRemoved(messageId, partId);
                return false;
            }

            partIds.RemoveAt(partIndex);
            parts.RemoveAt(partIndex);
            ReplaceLiveMessagePartList(messageIndex, message with { Parts = new ReadOnlyCollection<OpenCodeMessagePart>(parts) }, partIds);
            routedPendingChangeKind |= ApplyLiveTranscriptMutation();
            MarkLivePartRemoved(messageId, partId);
            changed = true;
        }
        finally
        {
            _stateLock.Release();
        }

        if (changed)
        {
            NotifyChanged(OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity | OpenCodeSessionChangeKind.Capabilities | routedPendingChangeKind);
        }

        return changed;
    }

    private async Task<bool> TryApplyPartDeltaAsync(JsonElement properties, long eventReceivedTimestamp, CancellationToken cancellationToken)
    {
        var messageId = GetOptionalString(properties, "messageID");
        var partId = GetOptionalString(properties, "partID");
        var field = GetOptionalString(properties, "field");
        var delta = GetOptionalString(properties, "delta");
        var deltaLength = delta?.Length;
        var activeRefreshOverlap = _refreshLock.CurrentCount == 0;
        var rejectReason = GetPartDeltaRejectReason(messageId, partId, field, delta);
        if (rejectReason is not null)
        {
            var receiveToApplyMs = Stopwatch.GetElapsedTime(eventReceivedTimestamp, Stopwatch.GetTimestamp()).TotalMilliseconds;
            RecordStreamingDeltaDiagnosticEvent(
                "rejected",
                messageId,
                partId,
                deltaLength,
                applied: false,
                rejectReason,
                pendingCharactersBefore: null,
                pendingCharactersAfter: null,
                transcriptNotifyEmitted: false,
                millisecondsSincePreviousNotification: null,
                receiveToApplyMs: receiveToApplyMs,
                activeRefreshOverlap: activeRefreshOverlap);
            return false;
        }

        var validMessageId = messageId!;
        var validPartId = partId!;
        var validDelta = delta!;

        var shouldNotify = false;
        var applied = false;
        var ignoredCompletedPart = false;
        var publishState = false;
        int? pendingCharactersBefore = null;
        int? pendingCharactersAfter = null;
        double? millisecondsSincePreviousNotification = null;
        double? stateLockWaitMs = null;
        double? stateLockDurationMs = null;
        var stateLockWaitStarted = Stopwatch.GetTimestamp();
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        stateLockWaitMs = Stopwatch.GetElapsedTime(stateLockWaitStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
        var stateLockStarted = Stopwatch.GetTimestamp();
        try
        {
            EnsureInitialized();
            pendingCharactersBefore = _pendingStreamingDeltaCharacters;
            if (IsCompletedLiveStreamingPart(validMessageId, validPartId))
            {
                rejectReason = "completed-part";
                ignoredCompletedPart = true;
            }
            else
            {
                var messageIndex = FindLiveMessageIndex(validMessageId);
                if (messageIndex < 0 || !_livePartIdsByMessageId.TryGetValue(validMessageId, out var partIds))
                {
                    rejectReason = "message-not-found";
                }
                else
                {
                    var partIndex = partIds.FindIndex(id => string.Equals(id, validPartId, StringComparison.Ordinal));
                    var message = _liveMessages[messageIndex];
                    if (partIndex < 0 || partIndex >= message.Parts.Count)
                    {
                        rejectReason = "part-not-found";
                    }
                    else
                    {
                        var parts = message.Parts.ToList();
                        OpenCodeMessagePart? updated = parts[partIndex] switch
                        {
                            OpenCodeTextMessagePart text => text with { Text = text.Text + validDelta },
                            OpenCodeReasoningMessagePart reasoning => reasoning with { Text = reasoning.Text + validDelta },
                            _ => null,
                        };
                        if (updated is null)
                        {
                            rejectReason = "unsupported-part-kind";
                        }
                        else
                        {
                            parts[partIndex] = updated;
                            var updatedMessage = message with { Parts = new ReadOnlyCollection<OpenCodeMessagePart>(parts) };
                            var candidateMessages = _liveMessages.ToArray();
                            candidateMessages[messageIndex] = updatedMessage;
                            if (!FitsBoundedLiveTail(candidateMessages))
                            {
                                rejectReason = "tail-limit";
                            }
                            else
                            {
                                ReplaceLiveMessagePartList(messageIndex, updatedMessage, partIds);
                                MarkPendingLivePart(message.Id, validPartId);
                                _liveTranscriptRevision++;
                                PublishBoundedStaleLiveTranscriptWindow();
                                RebuildCombinedState();
                                RefreshStreamingCompactionBoundaries();
                                _pendingStreamingDeltaCharacters += validDelta.Length;
                                var now = DateTimeOffset.UtcNow;
                                millisecondsSincePreviousNotification = _lastStreamingDeltaNotificationUtc == DateTimeOffset.MinValue
                                    ? null
                                    : (now - _lastStreamingDeltaNotificationUtc).TotalMilliseconds;
                                shouldNotify = _pendingStreamingDeltaCharacters >= StreamingDeltaNotifyCharacterThreshold
                                    || now - _lastStreamingDeltaNotificationUtc >= StreamingDeltaNotifyInterval;
                                if (shouldNotify)
                                {
                                    _pendingStreamingDeltaCharacters = 0;
                                    _lastStreamingDeltaNotificationUtc = now;
                                }

                                pendingCharactersAfter = _pendingStreamingDeltaCharacters;
                                applied = true;
                                publishState = TryApplySubmittedPromptAssistantActivityState();
                            }
                        }
                    }
                }
            }

            if (!applied)
            {
                pendingCharactersAfter = _pendingStreamingDeltaCharacters;
            }
        }
        finally
        {
            stateLockDurationMs = Stopwatch.GetElapsedTime(stateLockStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
            _stateLock.Release();
        }

        var applyCompletedTimestamp = Stopwatch.GetTimestamp();
        var receiveToApplyAfterLockMs = Stopwatch.GetElapsedTime(eventReceivedTimestamp, applyCompletedTimestamp).TotalMilliseconds;

        if (!applied)
        {
            RecordStreamingDeltaDiagnosticEvent(
                "rejected",
                messageId,
                partId,
                deltaLength,
                applied: false,
                rejectReason,
                pendingCharactersBefore,
                pendingCharactersAfter,
                transcriptNotifyEmitted: false,
                millisecondsSincePreviousNotification: null,
                receiveToApplyMs: receiveToApplyAfterLockMs,
                stateLockWaitMs: stateLockWaitMs,
                stateLockDurationMs: stateLockDurationMs,
                activeRefreshOverlap: activeRefreshOverlap);
            return ignoredCompletedPart;
        }

        double? applyToNotifyMs = null;
        if (shouldNotify)
        {
            _ = CancelScheduledStreamingDeltaFlush();
            NotifyChanged(OpenCodeSessionChangeKind.Transcript);
            applyToNotifyMs = Stopwatch.GetElapsedTime(applyCompletedTimestamp, Stopwatch.GetTimestamp()).TotalMilliseconds;
        }
        else
        {
            ScheduleStreamingDeltaFlush();
        }

        RecordStreamingDeltaDiagnosticEvent(
            "applied",
            messageId,
            partId,
            deltaLength,
            applied: true,
            rejectReason: null,
            pendingCharactersBefore,
            pendingCharactersAfter,
            transcriptNotifyEmitted: shouldNotify,
            millisecondsSincePreviousNotification,
            receiveToApplyMs: receiveToApplyAfterLockMs,
            stateLockWaitMs: stateLockWaitMs,
            stateLockDurationMs: stateLockDurationMs,
            applyToNotifyMs: applyToNotifyMs,
            activeRefreshOverlap: activeRefreshOverlap);

        if (publishState)
        {
            NotifyChanged(OpenCodeSessionChangeKind.State);
        }

        return true;
    }

    private void ScheduleStreamingDeltaFlush()
    {
        if (_disposed)
        {
            return;
        }

        lock (_streamingDeltaFlushSync)
        {
            if (_streamingDeltaFlushCts is { IsCancellationRequested: false })
            {
                return;
            }

            var cts = CancellationTokenSource.CreateLinkedTokenSource(_disposeCts.Token);
            var generation = ++_streamingDeltaFlushGeneration;
            _streamingDeltaFlushCts = cts;
            _streamingDeltaFlushTask = Task.Run(() => FlushStreamingDeltaAfterDelayAsync(cts, cts.Token, generation), CancellationToken.None);
        }
    }

    private Task? CancelScheduledStreamingDeltaFlush()
    {
        CancellationTokenSource? cts;
        Task? task;
        lock (_streamingDeltaFlushSync)
        {
            cts = _streamingDeltaFlushCts;
            task = _streamingDeltaFlushTask;
            _streamingDeltaFlushCts = null;
        }

        if (cts is null)
        {
            return task;
        }

        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }

        return task;
    }

    private async Task DrainScheduledStreamingDeltaFlushAsync()
    {
        var task = CancelScheduledStreamingDeltaFlush();
        if (task is null)
        {
            return;
        }

        try
        {
            await task.ConfigureAwait(false);
        }
        catch
        {
        }
    }

    private async Task FlushStreamingDeltaAfterDelayAsync(CancellationTokenSource scheduledCts, CancellationToken cancellationToken, long generation)
    {
        try
        {
            await Task.Delay(StreamingDeltaNotifyInterval, cancellationToken).ConfigureAwait(false);
            lock (_streamingDeltaFlushSync)
            {
                if (!ReferenceEquals(_streamingDeltaFlushCts, scheduledCts)
                    || generation != _streamingDeltaFlushGeneration)
                {
                    return;
                }

                _streamingDeltaFlushCts = null;
            }

            var shouldNotify = false;
            await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (_pendingStreamingDeltaCharacters > 0)
                {
                    _pendingStreamingDeltaCharacters = 0;
                    _lastStreamingDeltaNotificationUtc = DateTimeOffset.UtcNow;
                    shouldNotify = true;
                }
            }
            finally
            {
                _stateLock.Release();
            }

            if (shouldNotify)
            {
                NotifyChanged(OpenCodeSessionChangeKind.Transcript);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        finally
        {
            lock (_streamingDeltaFlushSync)
            {
                if (generation == _streamingDeltaFlushGeneration)
                {
                    _streamingDeltaFlushTask = null;
                    _streamingDeltaFlushCts = null;
                }
            }

            scheduledCts.Dispose();
        }
    }

    private static string? GetPartDeltaRejectReason(string? messageId, string? partId, string? field, string? delta)
    {
        if (string.IsNullOrWhiteSpace(messageId))
        {
            return "missing-message-id";
        }

        if (string.IsNullOrWhiteSpace(partId))
        {
            return "missing-part-id";
        }

        if (!string.Equals(field, "text", StringComparison.Ordinal))
        {
            return "unsupported-field";
        }

        return string.IsNullOrEmpty(delta) ? "empty-delta" : null;
    }

    private OpenCodeSessionChangeKind ApplyLiveTranscriptMutation()
    {
        _liveTranscriptRevision++;
        PublishBoundedStaleLiveTranscriptWindow();
        RebuildCombinedState();
        UpdateCapabilitiesFromMessages(Messages);
        RefreshStreamingCompactionBoundaries();
        _pendingStreamingDeltaCharacters = 0;
        _lastStreamingDeltaNotificationUtc = DateTimeOffset.MinValue;
        return RefilterRoutedChildPendingState() | PruneChildTaskActivitySummariesToSafeActiveTasks();
    }

    private void MarkPendingLiveMessage(string messageId)
    {
        _pendingLiveMessageIds.Add(messageId);
    }

    private void MarkPendingLivePart(string messageId, string partId)
    {
        if (!_pendingLivePartIdsByMessageId.TryGetValue(messageId, out var partIds))
        {
            partIds = new HashSet<string>(StringComparer.Ordinal);
            _pendingLivePartIdsByMessageId[messageId] = partIds;
        }

        partIds.Add(partId);
    }

    private void ClearPendingLiveMessage(string messageId)
    {
        _pendingLiveMessageIds.Remove(messageId);
        _pendingLivePartIdsByMessageId.Remove(messageId);
    }

    private void ClearPendingLivePart(string messageId, string partId)
    {
        if (!_pendingLivePartIdsByMessageId.TryGetValue(messageId, out var partIds))
        {
            return;
        }

        partIds.Remove(partId);
        if (partIds.Count == 0)
        {
            _pendingLivePartIdsByMessageId.Remove(messageId);
        }
    }

    private static bool IsCompletedStreamingPartBoundary(
        JsonElement partElement,
        OpenCodeMessagePart part)
    {
        return part is OpenCodeTextMessagePart or OpenCodeReasoningMessagePart
            && partElement.TryGetProperty("time", out var time)
            && time.ValueKind == JsonValueKind.Object
            && time.TryGetProperty("end", out var end)
            && end.TryGetInt64(out var completedAt)
            && completedAt >= 0;
    }

    private void UpdateCompletedLiveStreamingPartBoundary(string messageId, string partId, bool completed)
    {
        if (!completed)
        {
            ClearCompletedLiveStreamingPart(messageId, partId);
            return;
        }

        if (!_completedLiveStreamingPartIdsByMessageId.TryGetValue(messageId, out var partIds))
        {
            partIds = new HashSet<string>(StringComparer.Ordinal);
            _completedLiveStreamingPartIdsByMessageId[messageId] = partIds;
        }

        partIds.Add(partId);
    }

    private bool IsCompletedLiveStreamingPart(string messageId, string partId)
    {
        return _completedLiveStreamingPartIdsByMessageId.TryGetValue(messageId, out var partIds)
            && partIds.Contains(partId);
    }

    private void ClearCompletedLiveStreamingPart(string messageId, string partId)
    {
        if (!_completedLiveStreamingPartIdsByMessageId.TryGetValue(messageId, out var partIds))
        {
            return;
        }

        partIds.Remove(partId);
        if (partIds.Count == 0)
        {
            _completedLiveStreamingPartIdsByMessageId.Remove(messageId);
        }
    }

    private void MarkLiveMessageRemoved(string messageId)
    {
        _removedLiveMessageRevisions[messageId] = _liveTranscriptRevision;
        _removedLivePartRevisionsByMessageId.Remove(messageId);
    }

    private void MarkLivePartRemoved(string messageId, string partId)
    {
        if (!_removedLivePartRevisionsByMessageId.TryGetValue(messageId, out var partRevisions))
        {
            partRevisions = new Dictionary<string, long>(StringComparer.Ordinal);
            _removedLivePartRevisionsByMessageId[messageId] = partRevisions;
        }

        partRevisions[partId] = _liveTranscriptRevision;
    }

    private void ClearLiveRemovalTombstones(string messageId)
    {
        ClearLiveMessageRemovalTombstone(messageId);
        _removedLivePartRevisionsByMessageId.Remove(messageId);
    }

    private void ClearLiveMessageRemovalTombstone(string messageId)
    {
        _removedLiveMessageRevisions.Remove(messageId);
    }

    private void ClearLivePartRemovalTombstone(string messageId, string partId)
    {
        if (!_removedLivePartRevisionsByMessageId.TryGetValue(messageId, out var partRevisions))
        {
            return;
        }

        partRevisions.Remove(partId);
        if (partRevisions.Count == 0)
        {
            _removedLivePartRevisionsByMessageId.Remove(messageId);
        }
    }

    private void RefreshStreamingCompactionBoundaries(bool clearWhenNoLiveCompactionCandidate = false, bool preserveExistingCompactionOnly = false)
    {
        var boundaryUpdate = BuildStreamingCompactionBoundaries(
            WorkBoundaries,
            clearWhenNoLiveCompactionCandidate,
            preserveExistingCompactionOnly);
        WorkBoundaries = boundaryUpdate.Boundaries;
        ApplyStreamingCompactionBoundaryCapabilities(boundaryUpdate);
    }

    private StreamingCompactionBoundaryUpdate BuildStreamingCompactionBoundaries(
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> baseBoundaries,
        bool clearWhenNoLiveCompactionCandidate = false,
        bool preserveExistingCompactionOnly = false)
    {
        var hasLiveSummaryOverlay = TryOverlayLiveCompactionSummaryText(baseBoundaries, Messages, out var updatedBoundaries);
        var provisionalBoundaries = CreateProvisionalStreamingCompactionBoundaries(Messages, _upstreamBusy && IsLiveTranscriptState(State));
        if (provisionalBoundaries.Count > 0)
        {
            return new StreamingCompactionBoundaryUpdate(
                MergeStreamingCompactionBoundaries(updatedBoundaries, provisionalBoundaries, Messages, preserveExistingCompactionOnly),
                EnablesWorkBoundarySupport: true,
                ClearsWorkBoundarySupport: false);
        }

        if (hasLiveSummaryOverlay)
        {
            return new StreamingCompactionBoundaryUpdate(
                updatedBoundaries,
                EnablesWorkBoundarySupport: true,
                ClearsWorkBoundarySupport: false);
        }

        if (!clearWhenNoLiveCompactionCandidate)
        {
            return new StreamingCompactionBoundaryUpdate(
                baseBoundaries,
                EnablesWorkBoundarySupport: false,
                ClearsWorkBoundarySupport: false);
        }

        return new StreamingCompactionBoundaryUpdate(
            Array.Empty<OpenCodeTranscriptWorkBoundary>(),
            EnablesWorkBoundarySupport: false,
            ClearsWorkBoundarySupport: !HasEffectiveWorkBoundarySupport());
    }

    private void ApplyStreamingCompactionBoundaryCapabilities(StreamingCompactionBoundaryUpdate update)
    {
        if (update.EnablesWorkBoundarySupport && !Capabilities.SupportsAuthoritativeWorkBoundaries)
        {
            Capabilities = Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
            return;
        }

        if (update.ClearsWorkBoundarySupport && Capabilities.SupportsAuthoritativeWorkBoundaries)
        {
            Capabilities = Capabilities with { SupportsAuthoritativeWorkBoundaries = false };
        }
    }

    private readonly record struct StreamingCompactionBoundaryUpdate(
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> Boundaries,
        bool EnablesWorkBoundarySupport,
        bool ClearsWorkBoundarySupport);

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
            if (string.Equals(collapse.SummaryPreview, livePreview, StringComparison.Ordinal))
            {
                continue;
            }

            rewritten ??= boundaries.ToArray();
            rewritten[index] = boundary with
            {
                CompactionCollapse = collapse with
                {
                    SummaryPreview = livePreview,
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
        _lastStableWorkBoundaryRepairFingerprint = null;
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
            .Select(key => key.GetValueOrDefault())
            .ToHashSet();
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

        var seen = new HashSet<WorkBoundaryRepresentationKey>();
        return merged
            .OrderBy(boundary => FindMessageIndex(messages, boundary.CompactionCollapse?.CompactionMessageId ?? boundary.StartMessageId))
            .Where(boundary =>
            {
                var key = GetCompactionRepresentationKey(boundary) is { } compactionKey
                    ? new WorkBoundaryRepresentationKey(true, compactionKey.CompactionMessageId, compactionKey.SummaryMessageId)
                    : new WorkBoundaryRepresentationKey(false, boundary.WorkId, null);
                return seen.Add(key);
            })
            .ToArray();
    }

    private static CompactionRepresentationKey? GetCompactionRepresentationKey(OpenCodeTranscriptWorkBoundary boundary)
    {
        return boundary.CompactionCollapse is { } compaction
            ? new CompactionRepresentationKey(compaction.CompactionMessageId, compaction.SummaryMessageId)
            : null;
    }

    private readonly record struct CompactionRepresentationKey(string CompactionMessageId, string SummaryMessageId);

    private readonly record struct WorkBoundaryRepresentationKey(bool IsCompaction, string First, string? Second);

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
            (OpenCodeReasoningMessagePart current, OpenCodeReasoningMessagePart updated) => MergeReasoningParts(updated, current),
            _ => next,
        };
    }

    private static OpenCodeReasoningMessagePart MergeReasoningParts(
        OpenCodeReasoningMessagePart preferred,
        OpenCodeReasoningMessagePart candidate)
    {
        preferred = NormalizeReasoningTiming(preferred);
        candidate = NormalizeReasoningTiming(candidate);
        var text = candidate.Text.Length > preferred.Text.Length ? candidate.Text : preferred.Text;
        var timing = SelectRicherReasoningTiming(preferred, candidate);
        return preferred with
        {
            Text = text,
            StartedAt = timing.StartedAt,
            CompletedAt = timing.CompletedAt,
        };
    }

    private static OpenCodeReasoningMessagePart SelectRicherReasoningTiming(
        OpenCodeReasoningMessagePart preferred,
        OpenCodeReasoningMessagePart candidate)
    {
        var preferredRank = GetReasoningTimingRank(preferred);
        var candidateRank = GetReasoningTimingRank(candidate);
        if (candidateRank > preferredRank)
        {
            return candidate;
        }

        if (preferredRank > candidateRank)
        {
            return preferred;
        }

        if (preferred.StartedAt == candidate.StartedAt
            && preferred.CompletedAt is null
            && candidate.CompletedAt is not null)
        {
            return candidate;
        }

        return preferred;
    }

    private static OpenCodeReasoningMessagePart MergeRefreshedReasoningPartPreservingLiveTiming(
        OpenCodeReasoningMessagePart refreshed,
        OpenCodeReasoningMessagePart live)
    {
        refreshed = NormalizeReasoningTiming(refreshed);
        live = NormalizeReasoningTiming(live);
        var timing = SelectRefreshReasoningTiming(refreshed, live);
        return refreshed with
        {
            Text = live.Text.Length > refreshed.Text.Length ? live.Text : refreshed.Text,
            StartedAt = timing.StartedAt,
            CompletedAt = timing.CompletedAt,
        };
    }

    private static OpenCodeReasoningMessagePart SelectRefreshReasoningTiming(
        OpenCodeReasoningMessagePart refreshed,
        OpenCodeReasoningMessagePart live)
    {
        if (live.StartedAt is null)
        {
            return refreshed;
        }

        if (refreshed.StartedAt is null || refreshed.StartedAt != live.StartedAt)
        {
            return live;
        }

        if (live.CompletedAt is not null)
        {
            return live;
        }

        return refreshed.CompletedAt is not null ? refreshed : live;
    }

    private static OpenCodeReasoningMessagePart NormalizeReasoningTiming(OpenCodeReasoningMessagePart part)
    {
        return part.StartedAt is null && part.CompletedAt is not null
            ? part with { CompletedAt = null }
            : part;
    }

    private static int GetReasoningTimingRank(OpenCodeReasoningMessagePart part)
    {
        return (part.StartedAt, part.CompletedAt) switch
        {
            (not null, not null) => 3,
            (not null, null) => 2,
            _ => 0,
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

        var insertIndex = FindLiveMessageInsertIndex(next, message);
        if (insertIndex >= next.Count)
        {
            next.Add(message);
        }
        else
        {
            next.Insert(insertIndex, message);
        }

        return next.ToReadOnly();
    }

    private static int FindLiveMessageInsertIndex(IReadOnlyList<OpenCodeMessage> messages, OpenCodeMessage message)
    {
        var insertIndex = messages.Count;
        var parentIndex = -1;
        var firstChildIndex = -1;
        for (var index = 0; index < messages.Count; index++)
        {
            var item = messages[index];
            if (insertIndex == messages.Count
                && (item.CreatedAt > message.CreatedAt
                    || item.CreatedAt == message.CreatedAt && string.CompareOrdinal(item.Id, message.Id) > 0))
            {
                insertIndex = index;
            }

            if (parentIndex < 0
                && !string.IsNullOrWhiteSpace(message.Metadata.ParentMessageId)
                && string.Equals(item.Id, message.Metadata.ParentMessageId, StringComparison.Ordinal))
            {
                parentIndex = index;
            }

            if (firstChildIndex < 0
                && string.Equals(item.Metadata.ParentMessageId, message.Id, StringComparison.Ordinal))
            {
                firstChildIndex = index;
            }
        }

        if (parentIndex >= 0 && insertIndex <= parentIndex)
        {
            insertIndex = parentIndex + 1;
        }

        if (firstChildIndex >= 0 && insertIndex > firstChildIndex)
        {
            insertIndex = firstChildIndex;
        }

        return insertIndex;
    }

    private bool IsActiveSubmittedPromptMessageId(string messageId)
    {
        return _activeSubmittedPromptTurn?.MatchesMessageId(messageId) == true;
    }

    private bool IsActiveSubmittedPromptAccepted(string messageId)
    {
        return _activeSubmittedPromptTurn is { Accepted: true } turn && turn.MatchesMessageId(messageId);
    }

    private async Task CompleteActiveSubmittedPromptSubmitAsync(string messageId, CancellationToken cancellationToken)
    {
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_activeSubmittedPromptTurn?.MatchesMessageId(messageId) == true)
            {
                _activeSubmittedPromptTurn.MarkSubmitCompleted();
            }
        }
        finally
        {
            _stateLock.Release();
        }
    }

    private bool TryApplySubmittedPromptAssistantActivityState()
    {
        if (!CanApplySubmittedPromptAssistantActivityState())
        {
            return false;
        }

        if (!HasAssistantActivityAfterLatestSubmittedPrompt())
        {
            return false;
        }

        var statusText = ResolveLatestTurnActivityStatusText() ?? "Working";
        var nextState = OpenCodeSessionState.Running;
        if (State == nextState && string.Equals(StatusText, statusText, StringComparison.Ordinal))
        {
            return false;
        }

        SetState(nextState, statusText);
        return true;
    }

    private bool CanApplySubmittedPromptAssistantActivityState()
    {
        return State == OpenCodeSessionState.Running
               && (string.Equals(StatusText, "Submitting prompt...", StringComparison.Ordinal)
                   || string.Equals(StatusText, "Starting response", StringComparison.Ordinal)
                   || string.Equals(StatusText, "Working", StringComparison.Ordinal)
                   || string.Equals(StatusText, "Thinking", StringComparison.Ordinal));
    }

    private bool TryClearActiveSubmittedPromptSubmitHandoff(string messageId)
    {
        var turn = _activeSubmittedPromptTurn;
        if (turn is not { SubmitPending: true } || !turn.MatchesMessageId(messageId))
        {
            return false;
        }

        turn.MarkSubmitCompleted();
        return TryRecomputeSubmittedPromptHandoffState();
    }

    private bool IsCoalescedSubmittedPromptRollbackMiss(string messageId)
    {
        return State == OpenCodeSessionState.Running
               && string.Equals(StatusText, "Submitting prompt...", StringComparison.Ordinal)
               && !string.IsNullOrWhiteSpace(_latestSubmittedPromptMessageId)
               && !string.Equals(_latestSubmittedPromptMessageId, messageId, StringComparison.Ordinal)
               && !_optimisticRollbackMessageIds.Contains(_latestSubmittedPromptMessageId)
               && FindLiveMessageIndex(_latestSubmittedPromptMessageId) >= 0;
    }

    private bool TryRecomputeSubmittedPromptHandoffState()
    {
        if (State != OpenCodeSessionState.Running
            || !string.Equals(StatusText, "Submitting prompt...", StringComparison.Ordinal))
        {
            return false;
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
        else if (HasUnfinishedLatestUserTurn() || _upstreamBusy)
        {
            nextState = OpenCodeSessionState.Running;
            statusText = ResolveLatestTurnActivityStatusText() ?? "Working";
        }

        SetState(nextState, statusText);
        return true;
    }

    private bool HasAssistantActivityAfterLatestSubmittedPrompt()
    {
        if (string.IsNullOrWhiteSpace(_latestSubmittedPromptMessageId))
        {
            return false;
        }

        var submittedPromptIndex = -1;
        for (var index = Messages.Count - 1; index >= 0; index--)
        {
            var message = Messages[index];
            if (string.Equals(message.Id, _latestSubmittedPromptMessageId, StringComparison.Ordinal)
                || _activeSubmittedPromptTurn?.MatchesMessageId(message.Id) == true)
            {
                submittedPromptIndex = index;
                break;
            }
        }

        return submittedPromptIndex >= 0
               && Messages.Skip(submittedPromptIndex + 1).Any(static message => message.Role == OpenCodeMessageRole.Assistant);
    }

    private bool TryApplyActiveSubmittedPromptPartUpdate(
        string sourceMessageId,
        string partId,
        JsonElement partElement,
        out string? activeSubmittedPromptMessageId)
    {
        activeSubmittedPromptMessageId = null;
        var turn = _activeSubmittedPromptTurn;
        if (turn is null || !turn.MatchesMessageId(sourceMessageId))
        {
            return false;
        }

        var messageIndex = FindLiveMessageIndex(turn.PublicSubmittedMessageId);
        if (messageIndex < 0)
        {
            return false;
        }

        var message = _liveMessages[messageIndex];
        if (message.Role != OpenCodeMessageRole.User
            || !TryParseMessagePart(partElement, GetDefaultTextFormat(message.Role), message.Id, out var part))
        {
            RecordDiagnosticEvent("submitted-prompt-slot", null, true, "rejected:unsupported-part", sourceMessageId, partId, null, $"generation:{turn.Generation}");
            return false;
        }

        if (!TryGetActiveSubmittedPromptPartSlot(turn, sourceMessageId, partId, part, message.Parts.Count, out var slotIndex))
        {
            return false;
        }

        var parts = message.Parts.ToList();
        var partIds = GetLivePartIds(message.Id, parts.Count);
        if (partIds.Where((id, index) => index != slotIndex && string.Equals(id, partId, StringComparison.Ordinal)).Any())
        {
            RecordDiagnosticEvent("submitted-prompt-slot", null, true, "rejected:part-id-conflict", sourceMessageId, partId, turn.PublicSubmittedMessageId, $"generation:{turn.Generation};slot:{slotIndex}");
            return false;
        }

        if (!turn.TrySetRawPartId(slotIndex, partId))
        {
            RecordDiagnosticEvent("submitted-prompt-slot", null, true, "rejected:slot-conflict", sourceMessageId, partId, turn.PublicSubmittedMessageId, $"generation:{turn.Generation};slot:{slotIndex}");
            return false;
        }

        parts[slotIndex] = MergeLivePartUpdate(parts[slotIndex], part);
        if (slotIndex < partIds.Count)
        {
            partIds[slotIndex] = partId;
        }
        else
        {
            partIds.Add(partId);
        }

        turn.Accept();
        _optimisticRollbackMessageIds.Remove(turn.PublicSubmittedMessageId);
        ClearPendingLiveMessage(turn.PublicSubmittedMessageId);
        ReplaceLiveMessagePartList(messageIndex, message with { Parts = new ReadOnlyCollection<OpenCodeMessagePart>(parts) }, partIds);
        activeSubmittedPromptMessageId = turn.PublicSubmittedMessageId;
        RecordDiagnosticEvent("submitted-prompt-slot", null, true, "accepted:same-id-part", sourceMessageId, partId, turn.PublicSubmittedMessageId, $"generation:{turn.Generation};slot:{slotIndex}");
        return true;
    }

    private bool TryAdoptActiveSubmittedPromptRefresh(
        OpenCodeMessage refreshedMessage,
        IReadOnlyList<string> refreshedPartIds,
        OpenCodeMessage liveMessage,
        IReadOnlyList<string> livePartIds,
        out (OpenCodeMessage Message, List<string> PartIds) merged)
    {
        merged = default;
        var turn = _activeSubmittedPromptTurn;
        if (turn is null
            || !turn.MatchesMessageId(liveMessage.Id)
            || !turn.MatchesMessageId(refreshedMessage.Id))
        {
            return false;
        }

        if (refreshedMessage.Role != OpenCodeMessageRole.User || liveMessage.Role != OpenCodeMessageRole.User)
        {
            RecordDiagnosticEvent("submitted-prompt-slot", null, true, "rejected:refresh-unsupported-message", refreshedMessage.Id, null, turn.PublicSubmittedMessageId, $"generation:{turn.Generation}");
            return false;
        }

        var parts = liveMessage.Parts.ToList();
        var partIds = livePartIds.ToList();
        var adoptedAnyPart = false;
        for (var index = 0; index < refreshedMessage.Parts.Count; index++)
        {
            var part = refreshedMessage.Parts[index];
            var partId = index < refreshedPartIds.Count
                ? refreshedPartIds[index]
                : index.ToString(CultureInfo.InvariantCulture);
            if (!TryGetActiveSubmittedPromptPartSlot(turn, refreshedMessage.Id, partId, part, parts.Count, out var slotIndex))
            {
                return false;
            }

            if (partIds.Where((id, partIndex) => partIndex != slotIndex && string.Equals(id, partId, StringComparison.Ordinal)).Any())
            {
                RecordDiagnosticEvent("submitted-prompt-slot", null, true, "rejected:refresh-part-id-conflict", refreshedMessage.Id, partId, turn.PublicSubmittedMessageId, $"generation:{turn.Generation};slot:{slotIndex}");
                return false;
            }

            if (!turn.TrySetRawPartId(slotIndex, partId))
            {
                RecordDiagnosticEvent("submitted-prompt-slot", null, true, "rejected:refresh-slot-conflict", refreshedMessage.Id, partId, turn.PublicSubmittedMessageId, $"generation:{turn.Generation};slot:{slotIndex}");
                return false;
            }

            parts[slotIndex] = MergeLivePartUpdate(parts[slotIndex], part);
            if (slotIndex < partIds.Count)
            {
                partIds[slotIndex] = partId;
            }
            else
            {
                partIds.Add(partId);
            }

            adoptedAnyPart = true;
            RecordDiagnosticEvent("submitted-prompt-slot", null, true, "accepted:same-id-refresh-part", refreshedMessage.Id, partId, turn.PublicSubmittedMessageId, $"generation:{turn.Generation};slot:{slotIndex}");
        }

        if (!adoptedAnyPart)
        {
            RecordDiagnosticEvent("submitted-prompt-slot", null, true, "rejected:refresh-no-parts", refreshedMessage.Id, null, turn.PublicSubmittedMessageId, $"generation:{turn.Generation}");
            return false;
        }

        turn.Accept();
        _optimisticRollbackMessageIds.Remove(turn.PublicSubmittedMessageId);
        ClearPendingLiveMessage(turn.PublicSubmittedMessageId);
        merged = (refreshedMessage with { Parts = new ReadOnlyCollection<OpenCodeMessagePart>(parts) }, partIds);
        return true;
    }

    private bool TryGetActiveSubmittedPromptPartSlot(
        SubmittedPromptTurnState turn,
        string sourceMessageId,
        string partId,
        OpenCodeMessagePart part,
        int partCount,
        out int slotIndex)
    {
        slotIndex = turn.FindSlotIndex(partId);
        if (slotIndex < 0)
        {
            slotIndex = turn.FindCompatibleUnmappedSlotIndex(part);
        }

        if (slotIndex < 0)
        {
            slotIndex = turn.FindOnlyCompatibleSlotIndex(part);
        }

        if (slotIndex < 0
            && turn.Slots.Count == 1
            && IsSubmittedPromptPartSlotCompatible(part, turn.Slots[0].SubmittedPart))
        {
            slotIndex = 0;
        }

        if (slotIndex < 0 || slotIndex >= partCount)
        {
            RecordDiagnosticEvent("submitted-prompt-slot", null, true, "rejected:unexpected-part", sourceMessageId, partId, turn.PublicSubmittedMessageId, $"generation:{turn.Generation}");
            return false;
        }

        if (!IsEquivalentSubmittedPromptPart(part, turn.Slots[slotIndex].SubmittedPart)
            && !IsSubmittedPromptPartSlotCompatible(part, turn.Slots[slotIndex].SubmittedPart))
        {
            RecordDiagnosticEvent("submitted-prompt-slot", null, true, "rejected:not-equivalent", sourceMessageId, partId, turn.PublicSubmittedMessageId, $"generation:{turn.Generation};slot:{slotIndex}");
            return false;
        }

        return true;
    }

    private void ClearActiveSubmittedPromptTurn(string messageId)
    {
        if (_activeSubmittedPromptTurn?.MatchesMessageId(messageId) == true)
        {
            _activeSubmittedPromptTurn = null;
        }
    }

    private void ClearActiveSubmittedPromptPartAlias(string messageId, string partId)
    {
        if (_activeSubmittedPromptTurn?.MatchesMessageId(messageId) == true)
        {
            _activeSubmittedPromptTurn.ClearRawPartId(partId);
        }
    }

    private bool TryCoalesceEquivalentActivePendingSubmittedPrompt(string authoritativeMessageId)
    {
        if (string.IsNullOrWhiteSpace(_latestSubmittedPromptMessageId)
            || string.Equals(authoritativeMessageId, _latestSubmittedPromptMessageId, StringComparison.Ordinal)
            || !_optimisticRollbackMessageIds.Contains(_latestSubmittedPromptMessageId))
        {
            return false;
        }

        var optimisticIndex = FindLiveMessageIndex(_latestSubmittedPromptMessageId);
        var authoritativeIndex = FindLiveMessageIndex(authoritativeMessageId);
        if (optimisticIndex < 0 || authoritativeIndex < 0)
        {
            return false;
        }

        if (!CanCoalesceActivePendingSubmittedPromptCandidate(authoritativeMessageId, _latestSubmittedPromptMessageId))
        {
            return false;
        }

        var optimistic = _liveMessages[optimisticIndex];
        var authoritative = _liveMessages[authoritativeIndex];
        if (!IsEquivalentSubmittedPrompt(authoritative, optimistic))
        {
            return false;
        }

        var partIds = GetLivePartIdsSnapshot(authoritative, _livePartIdsByMessageId);
        var messages = _liveMessages.ToList();
        messages.RemoveAt(optimisticIndex);
        _liveMessages = messages.ToReadOnly();
        _livePartIdsByMessageId[authoritative.Id] = partIds;
        _livePartIdsByMessageId.Remove(optimistic.Id);
        CompleteActivePendingSubmittedPromptCoalescence(optimistic.Id, authoritative.Id);
        return true;
    }

    private bool TryBeginActivePendingSubmittedPromptProvisionalAlias(
        OpenCodeMessage candidate,
        IReadOnlyList<string>? candidatePartIds = null)
    {
        if (!IsActivePendingSubmittedPrompt(candidate, out var optimistic)
            || candidate.Role != OpenCodeMessageRole.User)
        {
            return false;
        }

        if (_activePendingSubmittedPromptPreexistingMessageIds.Contains(candidate.Id))
        {
            RecordDiagnosticEvent("pending-prompt-alias", null, true, "rejected:preexisting", candidate.Id, null, null, null);
            return false;
        }

        if (!string.IsNullOrWhiteSpace(_activePendingSubmittedPromptProvisionalMessageId)
            && !string.Equals(_activePendingSubmittedPromptProvisionalMessageId, candidate.Id, StringComparison.Ordinal))
        {
            RecordDiagnosticEvent("pending-prompt-alias", null, true, "rejected:provisional-already-active", candidate.Id, null, null, null);
            return false;
        }

        if (!AreSubmittedPromptPartsEquivalentPrefix(candidate.Parts, optimistic.Parts))
        {
            RecordDiagnosticEvent("pending-prompt-alias", null, true, "rejected:not-equivalent", candidate.Id, null, null, null);
            return false;
        }

        if (candidate.Parts.Count >= optimistic.Parts.Count && optimistic.Parts.Count > 0)
        {
            return false;
        }

        var sameProvisionalMessage = string.Equals(
            _activePendingSubmittedPromptProvisionalMessageId,
            candidate.Id,
            StringComparison.Ordinal);
        _activePendingSubmittedPromptProvisionalMessageId = candidate.Id;
        if (!sameProvisionalMessage)
        {
            _activePendingSubmittedPromptProvisionalPartIdsByIndex.Clear();
        }

        if (candidatePartIds is not null)
        {
            for (var index = 0; index < candidate.Parts.Count && index < candidatePartIds.Count; index++)
            {
                if (!TrySetActivePendingSubmittedPromptProvisionalPartId(candidatePartIds[index], index, optimistic.Parts.Count))
                {
                    RecordDiagnosticEvent("pending-prompt-alias", null, true, "rejected:part-id-conflict", candidate.Id, candidatePartIds[index], null, null);
                    ClearActivePendingSubmittedPromptProvisionalAlias();
                    return false;
                }
            }
        }

        RecordDiagnosticEvent(
            "pending-prompt-alias",
            null,
            true,
            candidate.Parts.Count == 0 ? "accepted:parts-not-ready" : "accepted:partial-parts",
            candidate.Id,
            null,
            _latestSubmittedPromptMessageId,
            null);
        return true;
    }

    private bool TryParseProvisionalSubmittedPromptPart(
        string sourceMessageId,
        string partId,
        JsonElement partElement,
        out string? aliasMessageId,
        out int aliasPartIndex,
        out OpenCodeMessagePart part)
    {
        aliasMessageId = null;
        aliasPartIndex = -1;
        part = null!;
        if (string.IsNullOrWhiteSpace(_activePendingSubmittedPromptProvisionalMessageId)
            || !string.Equals(sourceMessageId, _activePendingSubmittedPromptProvisionalMessageId, StringComparison.Ordinal)
            || !IsActivePendingSubmittedPrompt(null, out var optimistic))
        {
            return false;
        }

        if (!TryParseMessagePart(partElement, GetDefaultTextFormat(optimistic.Role), optimistic.Id, out part))
        {
            RecordDiagnosticEvent("pending-prompt-alias", null, true, "rejected:unsupported-part", sourceMessageId, partId, null, null);
            ClearActivePendingSubmittedPromptProvisionalAlias();
            return false;
        }

        var partIndex = GetActivePendingSubmittedPromptProvisionalPartIndex(partId);
        if (partIndex < 0)
        {
            partIndex = FindUnmatchedEquivalentSubmittedPromptPartIndex(part, optimistic.Parts);
        }

        if (partIndex < 0 || partIndex >= optimistic.Parts.Count)
        {
            RecordDiagnosticEvent("pending-prompt-alias", null, true, "rejected:unexpected-part", sourceMessageId, partId, null, null);
            ClearActivePendingSubmittedPromptProvisionalAlias();
            return false;
        }

        if (!IsEquivalentSubmittedPromptPart(part, optimistic.Parts[partIndex]))
        {
            RecordDiagnosticEvent("pending-prompt-alias", null, true, "rejected:not-equivalent", sourceMessageId, partId, null, null);
            ClearActivePendingSubmittedPromptProvisionalAlias();
            return false;
        }

        aliasMessageId = optimistic.Id;
        aliasPartIndex = partIndex;
        if (!TrySetActivePendingSubmittedPromptProvisionalPartId(partId, partIndex, optimistic.Parts.Count))
        {
            RecordDiagnosticEvent("pending-prompt-alias", null, true, "rejected:part-id-conflict", sourceMessageId, partId, null, null);
            ClearActivePendingSubmittedPromptProvisionalAlias();
            return false;
        }

        RecordDiagnosticEvent("pending-prompt-alias", null, true, "accepted:part", sourceMessageId, partId, optimistic.Id, null);
        return true;
    }

    private int GetActivePendingSubmittedPromptProvisionalPartIndex(string partId)
    {
        foreach (var pair in _activePendingSubmittedPromptProvisionalPartIdsByIndex)
        {
            if (string.Equals(pair.Value, partId, StringComparison.Ordinal))
            {
                return pair.Key;
            }
        }

        return -1;
    }

    private int FindUnmatchedEquivalentSubmittedPromptPartIndex(
        OpenCodeMessagePart part,
        IReadOnlyList<OpenCodeMessagePart> optimisticParts)
    {
        for (var index = 0; index < optimisticParts.Count; index++)
        {
            if (!_activePendingSubmittedPromptProvisionalPartIdsByIndex.ContainsKey(index)
                && IsEquivalentSubmittedPromptPart(part, optimisticParts[index]))
            {
                return index;
            }
        }

        return -1;
    }

    private bool TrySetActivePendingSubmittedPromptProvisionalPartId(string partId, int partIndex, int optimisticPartCount)
    {
        if (partIndex < 0 || partIndex >= optimisticPartCount)
        {
            return false;
        }

        foreach (var pair in _activePendingSubmittedPromptProvisionalPartIdsByIndex)
        {
            if (string.Equals(pair.Value, partId, StringComparison.Ordinal) && pair.Key != partIndex)
            {
                return false;
            }
        }

        if (_activePendingSubmittedPromptProvisionalPartIdsByIndex.TryGetValue(partIndex, out var existingPartId)
            && !string.Equals(existingPartId, partId, StringComparison.Ordinal))
        {
            return false;
        }

        _activePendingSubmittedPromptProvisionalPartIdsByIndex[partIndex] = partId;
        return true;
    }

    private bool TryBuildActivePendingSubmittedPromptProvisionalPartIds(
        int optimisticPartCount,
        out List<string> partIds)
    {
        partIds = new List<string>(optimisticPartCount);
        for (var index = 0; index < optimisticPartCount; index++)
        {
            if (!_activePendingSubmittedPromptProvisionalPartIdsByIndex.TryGetValue(index, out var partId))
            {
                return false;
            }

            partIds.Add(partId);
        }

        return true;
    }

    private void TryCompleteActivePendingSubmittedPromptProvisionalAlias(string sourceMessageId)
    {
        if (string.IsNullOrWhiteSpace(_activePendingSubmittedPromptProvisionalMessageId)
            || !string.Equals(sourceMessageId, _activePendingSubmittedPromptProvisionalMessageId, StringComparison.Ordinal)
            || !IsActivePendingSubmittedPrompt(null, out var optimistic)
            || !TryBuildActivePendingSubmittedPromptProvisionalPartIds(optimistic.Parts.Count, out var partIds))
        {
            return;
        }

        var optimisticMessageId = optimistic.Id;
        var authoritativeMessageId = _activePendingSubmittedPromptProvisionalMessageId;
        var messages = _liveMessages.ToList();
        var optimisticIndex = messages.FindIndex(message => string.Equals(message.Id, optimisticMessageId, StringComparison.Ordinal));
        if (optimisticIndex < 0)
        {
            return;
        }

        messages[optimisticIndex] = optimistic with { Id = authoritativeMessageId };
        _liveMessages = messages.ToReadOnly();
        _livePartIdsByMessageId.Remove(optimisticMessageId);
        _livePartIdsByMessageId[authoritativeMessageId] = partIds;
        CompleteActivePendingSubmittedPromptCoalescence(optimisticMessageId, authoritativeMessageId);
    }

    private bool IsActivePendingSubmittedPrompt(OpenCodeMessage? candidate, out OpenCodeMessage optimistic)
    {
        optimistic = default!;
        if (string.IsNullOrWhiteSpace(_latestSubmittedPromptMessageId)
            || candidate is not null && string.Equals(candidate.Id, _latestSubmittedPromptMessageId, StringComparison.Ordinal)
            || !_optimisticRollbackMessageIds.Contains(_latestSubmittedPromptMessageId))
        {
            return false;
        }

        var optimisticIndex = FindLiveMessageIndex(_latestSubmittedPromptMessageId);
        if (optimisticIndex < 0)
        {
            return false;
        }

        optimistic = _liveMessages[optimisticIndex];
        return true;
    }

    private static bool AreSubmittedPromptPartsEquivalentPrefix(
        IReadOnlyList<OpenCodeMessagePart> candidateParts,
        IReadOnlyList<OpenCodeMessagePart> optimisticParts)
    {
        if (candidateParts.Count > optimisticParts.Count)
        {
            return false;
        }

        for (var index = 0; index < candidateParts.Count; index++)
        {
            if (!IsEquivalentSubmittedPromptPart(candidateParts[index], optimisticParts[index]))
            {
                return false;
            }
        }

        return true;
    }

    private bool CanCoalesceActivePendingSubmittedPromptCandidate(string candidateMessageId, string optimisticMessageId)
    {
        var activeLiveIndex = FindLiveMessageIndex(optimisticMessageId);
        var candidateLiveIndex = FindLiveMessageIndex(candidateMessageId);
        if (activeLiveIndex < 0
            || candidateLiveIndex < 0
            || _activePendingSubmittedPromptPreexistingMessageIds.Contains(candidateMessageId))
        {
            return false;
        }

        return true;
    }

    private async Task MarkLatestSubmittedPromptCancelledAsync(CancellationToken cancellationToken)
    {
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _cancelledPromptMessageId = _latestSubmittedPromptMessageId;
            if (!string.IsNullOrWhiteSpace(_latestSubmittedPromptMessageId))
            {
                ClearActiveSubmittedPromptTurn(_latestSubmittedPromptMessageId);
            }
        }
        finally
        {
            _stateLock.Release();
        }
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

    private void QueueRefresh(OpenCodeSessionChangeKind kind, string source = "queued-refresh", RuntimeRefreshPlan? plan = null)
    {
        if (_disposed
            || State == OpenCodeSessionState.Faulted
            && Interlocked.Read(ref _terminalFaultRefreshGeneration) == Interlocked.Read(ref _refreshGeneration))
        {
            return;
        }

        var requestedPlan = plan ?? InferRefreshPlan(kind, source, direct: false);
        lock (_refreshSync)
        {
            if (_refreshQueued == 0)
            {
                _diagnosticRefreshQueueSequence = Interlocked.Increment(ref _diagnosticRefreshSummarySequence);
                _diagnosticRefreshQueuedAtUtc = DateTimeOffset.UtcNow;
                _diagnosticQueuedRefreshSource = source;
                _diagnosticQueuedRefreshCoalescedCount = 0;
            }
            else
            {
                _diagnosticQueuedRefreshCoalescedCount++;
            }

            _queuedRefreshKind |= kind;
            _queuedRefreshPlan = _queuedRefreshPlan.Union(requestedPlan);
            _refreshQueued = 1;
            RecordDiagnosticEvent("refresh", null, null, "queued", null, null, _queuedRefreshKind.ToString(), null);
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
            RuntimeRefreshPlan refreshPlan;
            long refreshSequence;
            DateTimeOffset queuedAtUtc;
            string source;
            int coalescedCount;
            lock (_refreshSync)
            {
                if (_refreshQueued == 0)
                {
                    _refreshTask = null;
                    return;
                }

                refreshKind = _queuedRefreshKind;
                refreshPlan = _queuedRefreshPlan;
                refreshSequence = _diagnosticRefreshQueueSequence == 0
                    ? Interlocked.Increment(ref _diagnosticRefreshSummarySequence)
                    : _diagnosticRefreshQueueSequence;
                queuedAtUtc = _diagnosticRefreshQueuedAtUtc ?? DateTimeOffset.UtcNow;
                source = _diagnosticQueuedRefreshSource;
                coalescedCount = _diagnosticQueuedRefreshCoalescedCount;
                _queuedRefreshKind = OpenCodeSessionChangeKind.None;
                _queuedRefreshPlan = RuntimeRefreshPlan.None;
                _refreshQueued = 0;
                _diagnosticRefreshQueueSequence = 0;
                _diagnosticRefreshQueuedAtUtc = null;
                _diagnosticQueuedRefreshSource = "unknown";
                _diagnosticQueuedRefreshCoalescedCount = 0;
            }

            if (refreshKind == OpenCodeSessionChangeKind.None)
            {
                continue;
            }

            await RefreshAllAsync(refreshKind, cancellationToken, source, direct: false, refreshSequence, queuedAtUtc, coalescedCount, null, refreshPlan).ConfigureAwait(false);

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

    private void EnsureAdvancedPollingLoop()
    {
        if (_serverLease?.GlobalEventHub is not null)
        {
            throw new InvalidOperationException("Managed sidecar topology must not start the advanced external-endpoint polling loop.");
        }

        if (_disposed)
        {
            return;
        }

        Task? existingTask = null;
        long generation;
        lock (_pollingSync)
        {
            generation = ++_pollingRequestGeneration;
            _advancedPollingKeepAliveUntilUtc = DateTimeOffset.UtcNow + AdvancedPollingMaxDelay;
            if (_pollingTask is { IsCompleted: false })
            {
                existingTask = _pollingTask;
            }
            else
            {
                StartAdvancedPollingLoopLocked(generation);
            }
        }

        if (existingTask is not null)
        {
            _ = existingTask.ContinueWith(
                _ => TryStartPollingLoopAfterCompletion(generation),
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }
    }

    private void StartAdvancedPollingLoopLocked(long generation)
    {
        _pollingTask = Task.Run(() => AdvancedPollingLoopAsync(generation, _disposeCts.Token), _disposeCts.Token);
    }

    private void TryStartPollingLoopAfterCompletion(long generation)
    {
        lock (_pollingSync)
        {
            if (_disposed
                || _serverLease?.GlobalEventHub is not null
                || generation != _pollingRequestGeneration
                || _pollingTask is { IsCompleted: false }
                || !ShouldContinuePolling())
            {
                return;
            }

            StartAdvancedPollingLoopLocked(generation);
        }
    }

    private async Task AdvancedPollingLoopAsync(long generation, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            if (_serverLease?.GlobalEventHub is not null || !ShouldContinuePolling())
            {
                return;
            }

            try
            {
                await Task.Delay(GetAdvancedPollingDelay(), cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            if (!ShouldContinuePolling() || !ShouldRunAdvancedPollingRepair())
            {
                continue;
            }

            RecordDiagnosticEvent("advanced-polling", null, null, "fast-transcript-repair", null, null, null, null);
            var refreshSequence = Interlocked.Increment(ref _diagnosticRefreshSummarySequence);
            await RefreshAllAsync(
                OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.Question,
                cancellationToken,
                "advanced-polling",
                direct: true,
                refreshSequence,
                DateTimeOffset.UtcNow,
                0,
                null,
                CreateReconnectRepairPlan()).ConfigureAwait(false);
            _advancedPollingAttempt = Math.Min(_advancedPollingAttempt + 1, 4);
        }
    }

    private bool ShouldContinuePolling()
    {
        return State is OpenCodeSessionState.Running or OpenCodeSessionState.Cancelling or OpenCodeSessionState.WaitingForTool
            || DateTimeOffset.UtcNow <= _advancedPollingKeepAliveUntilUtc;
    }

    private TimeSpan GetAdvancedPollingDelay()
    {
        var multiplier = 1 << Math.Clamp(_advancedPollingAttempt, 0, 4);
        var delay = TimeSpan.FromMilliseconds(AdvancedPollingDelay.TotalMilliseconds * multiplier);
        return delay <= AdvancedPollingMaxDelay ? delay : AdvancedPollingMaxDelay;
    }

    private bool ShouldRunAdvancedPollingRepair()
    {
        var lastUseful = _lastUsefulTranscriptEventUtc;
        return lastUseful == DateTimeOffset.MinValue || DateTimeOffset.UtcNow - lastUseful >= GetAdvancedPollingDelay();
    }

    private void MarkUsefulTranscriptEvent()
    {
        _lastUsefulTranscriptEventUtc = DateTimeOffset.UtcNow;
        _advancedPollingAttempt = 0;
    }

    private void ClearQueuedRefresh()
    {
        lock (_refreshSync)
        {
            _queuedRefreshKind = OpenCodeSessionChangeKind.None;
            _queuedRefreshPlan = RuntimeRefreshPlan.None;
            _refreshQueued = 0;
        }
    }

    private static RuntimeRefreshPlan CreateRefreshPlan(RuntimeRefreshPlanKind kind)
    {
        return kind switch
        {
            RuntimeRefreshPlanKind.LiveEventOnly => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.None),
            RuntimeRefreshPlanKind.FastTranscriptRepair => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.Messages | RuntimeRefreshRoute.Status),
            RuntimeRefreshPlanKind.TargetedStatus => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.Status),
            RuntimeRefreshPlanKind.TargetedSessionInfo => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.SessionInfo),
            RuntimeRefreshPlanKind.TargetedChildren => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.Children),
            RuntimeRefreshPlanKind.TargetedApprovalQuestion => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.Status | RuntimeRefreshRoute.Approval | RuntimeRefreshRoute.Question),
            RuntimeRefreshPlanKind.ChildOperatorRepair => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.Messages | RuntimeRefreshRoute.Status | RuntimeRefreshRoute.Approval | RuntimeRefreshRoute.Question | RuntimeRefreshRoute.Children, SuppressRoutedChildApprovalReuse: true),
            RuntimeRefreshPlanKind.TaskProgress => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.Todo),
            RuntimeRefreshPlanKind.SlowReconcile => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.SessionInfo | RuntimeRefreshRoute.Status | RuntimeRefreshRoute.Todo | RuntimeRefreshRoute.Children),
            RuntimeRefreshPlanKind.RuntimeAction => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.SessionInfo | RuntimeRefreshRoute.Messages | RuntimeRefreshRoute.Status | RuntimeRefreshRoute.Children),
            RuntimeRefreshPlanKind.FinalReconcile => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.All),
            RuntimeRefreshPlanKind.FullReconcile => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.All),
            RuntimeRefreshPlanKind.Coalesced => new RuntimeRefreshPlan(kind, RuntimeRefreshRoute.None),
            _ => RuntimeRefreshPlan.None,
        };
    }

    private static RuntimeRefreshPlan CreateTranscriptBoundaryRepairPlan()
    {
        return new RuntimeRefreshPlan(
            RuntimeRefreshPlanKind.FinalReconcile,
            RuntimeRefreshRoute.Messages
            | RuntimeRefreshRoute.Status
            | RuntimeRefreshRoute.Approval
            | RuntimeRefreshRoute.Question);
    }

    private static RuntimeRefreshPlan CreateStableWorkBoundaryRepairPlan()
    {
        return new RuntimeRefreshPlan(
            RuntimeRefreshPlanKind.FinalReconcile,
            RuntimeRefreshRoute.Messages | RuntimeRefreshRoute.Status);
    }

    private static RuntimeRefreshPlan CreateChildLifecycleReconcilePlan()
    {
        return CreateRefreshPlan(RuntimeRefreshPlanKind.SlowReconcile)
            .Union(CreateRefreshPlan(RuntimeRefreshPlanKind.FastTranscriptRepair));
    }

    private RuntimeRefreshPlan CreateSubmittedPromptRepairPlan()
    {
        return WorkBoundaries.Count > 0 || _hasImportedWorkBoundaryFacts || ShouldAttemptStableWorkBoundaryRepairForCurrentState()
            ? CreateTranscriptBoundaryRepairPlan()
            : CreateRefreshPlan(RuntimeRefreshPlanKind.FastTranscriptRepair);
    }

    private static RuntimeRefreshPlan CreateReconnectRepairPlan()
    {
        return CreateRefreshPlan(RuntimeRefreshPlanKind.FastTranscriptRepair)
            .Union(CreateRefreshPlan(RuntimeRefreshPlanKind.TargetedApprovalQuestion));
    }

    private static RuntimeRefreshPlan CreateRuntimeActionRefreshPlan(OpenCodeRuntimeActionKind action)
    {
        var routes = action switch
        {
            OpenCodeRuntimeActionKind.Share or OpenCodeRuntimeActionKind.Unshare => RuntimeRefreshRoute.SessionInfo | RuntimeRefreshRoute.Status,
            OpenCodeRuntimeActionKind.Fork => RuntimeRefreshRoute.SessionInfo | RuntimeRefreshRoute.Status | RuntimeRefreshRoute.Children,
            OpenCodeRuntimeActionKind.Compact or OpenCodeRuntimeActionKind.Undo or OpenCodeRuntimeActionKind.Redo => RuntimeRefreshRoute.SessionInfo | RuntimeRefreshRoute.Messages | RuntimeRefreshRoute.Status,
            _ => RuntimeRefreshRoute.SessionInfo | RuntimeRefreshRoute.Messages | RuntimeRefreshRoute.Status | RuntimeRefreshRoute.Children,
        };

        return new RuntimeRefreshPlan(RuntimeRefreshPlanKind.RuntimeAction, routes);
    }

    private static RuntimeRefreshPlan InferRefreshPlan(OpenCodeSessionChangeKind kind, string source, bool direct)
    {
        if (kind == OpenCodeSessionChangeKind.None)
        {
            return RuntimeRefreshPlan.None;
        }

        if (kind.HasFlag(OpenCodeSessionChangeKind.All) || direct && string.Equals(source, "manual-refresh", StringComparison.Ordinal))
        {
            return CreateRefreshPlan(RuntimeRefreshPlanKind.FullReconcile);
        }

        if (string.Equals(source, "poll-tick", StringComparison.Ordinal)
            || string.Equals(source, "advanced-polling", StringComparison.Ordinal)
            || string.Equals(source, "submit", StringComparison.Ordinal)
            || string.Equals(source, "sse-reconnect", StringComparison.Ordinal)
            || string.Equals(source, "sse-apply-failed", StringComparison.Ordinal))
        {
            return CreateRefreshPlan(RuntimeRefreshPlanKind.FastTranscriptRepair);
        }

        if ((kind & (OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.Question)) != OpenCodeSessionChangeKind.None)
        {
            return CreateRefreshPlan(RuntimeRefreshPlanKind.TargetedApprovalQuestion);
        }

        if ((kind & OpenCodeSessionChangeKind.TaskProgress) != OpenCodeSessionChangeKind.None)
        {
            return CreateRefreshPlan(RuntimeRefreshPlanKind.TaskProgress);
        }

        if ((kind & (OpenCodeSessionChangeKind.Children | OpenCodeSessionChangeKind.SessionCatalog)) != OpenCodeSessionChangeKind.None)
        {
            return CreateRefreshPlan(RuntimeRefreshPlanKind.SlowReconcile);
        }

        if ((kind & OpenCodeSessionChangeKind.Capabilities) != OpenCodeSessionChangeKind.None)
        {
            return CreateRefreshPlan(RuntimeRefreshPlanKind.RuntimeAction);
        }

        if ((kind & OpenCodeSessionChangeKind.Transcript) != OpenCodeSessionChangeKind.None)
        {
            return CreateRefreshPlan(RuntimeRefreshPlanKind.FastTranscriptRepair);
        }

        return CreateRefreshPlan(RuntimeRefreshPlanKind.TargetedStatus);
    }

    private static bool HasRefreshRoute(RuntimeRefreshPlan plan, RuntimeRefreshRoute route)
    {
        return (plan.Routes & route) == route;
    }

    private bool ShouldAttemptStableWorkBoundaryRepairForCurrentState()
    {
        return HasActiveSession
            && _routeSupport.AuthoritativeWorkBoundary != OpenCodeRuntimeRouteSupport.Unsupported
            && IsStableForWorkBoundaryRepair(State)
            && TryGetMissingCompletedWorkBoundaryFingerprint(Messages, WorkBoundaries, out _);
    }

    private bool TryMarkStableWorkBoundaryRepairNeeded(string source)
    {
        if (!ShouldAllowStableWorkBoundaryRepairSource(source)
            || !HasActiveSession
            || _routeSupport.AuthoritativeWorkBoundary == OpenCodeRuntimeRouteSupport.Unsupported
            || !IsStableForWorkBoundaryRepair(State)
            || !TryGetMissingCompletedWorkBoundaryFingerprint(Messages, WorkBoundaries, out var fingerprint)
            || string.Equals(_lastStableWorkBoundaryRepairFingerprint, fingerprint, StringComparison.Ordinal))
        {
            return false;
        }

        _lastStableWorkBoundaryRepairFingerprint = fingerprint;
        RecordDiagnosticEvent("transcript-window", null, true, "queued:stable-boundary-repair", null, null, null, null);
        return true;
    }

    private bool ShouldAllowStableWorkBoundaryRepairSource(string source)
    {
        return string.Equals(source, "submit", StringComparison.Ordinal)
            || string.Equals(source, "advanced-polling", StringComparison.Ordinal)
            || (string.Equals(source, "manual-refresh", StringComparison.Ordinal)
                && !string.IsNullOrWhiteSpace(_configuration.ExistingSessionId));
    }

    private static bool IsStableForWorkBoundaryRepair(OpenCodeSessionState state)
    {
        return state is not (OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForTool or OpenCodeSessionState.Cancelling);
    }

    private static bool TryGetMissingCompletedWorkBoundaryFingerprint(
        IReadOnlyList<OpenCodeMessage> messages,
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> workBoundaries,
        out string fingerprint)
    {
        fingerprint = string.Empty;
        var missing = GetCompletedTranscriptTurns(messages)
            .Where(turn => !HasCompletedWorkBoundary(workBoundaries, turn))
            .Select(turn => $"{turn.StartMessageId}>{turn.FinalOutputMessageId}")
            .ToArray();
        if (missing.Length == 0)
        {
            return false;
        }

        fingerprint = string.Join("|", missing);
        return true;
    }

    private static IReadOnlyList<CompletedTranscriptTurn> GetCompletedTranscriptTurns(IReadOnlyList<OpenCodeMessage> messages)
    {
        var completedTurns = new List<CompletedTranscriptTurn>();
        for (var index = 0; index < messages.Count; index++)
        {
            var startMessage = messages[index];
            if (!IsAssistantReplyExpectedUserMessage(startMessage))
            {
                continue;
            }

            var nextStartIndex = messages.Count;
            for (var nextIndex = index + 1; nextIndex < messages.Count; nextIndex++)
            {
                if (IsAssistantReplyExpectedUserMessage(messages[nextIndex]))
                {
                    nextStartIndex = nextIndex;
                    break;
                }
            }

            var assistantMessages = messages
                .Skip(index + 1)
                .Take(nextStartIndex - index - 1)
                .Where(static message => message.Role == OpenCodeMessageRole.Assistant)
                .ToArray();
            OpenCodeMessage? finalMessage = null;
            for (var assistantIndex = 0; assistantIndex < assistantMessages.Length; assistantIndex++)
            {
                var assistantMessage = assistantMessages[assistantIndex];
                if (IsTerminalAssistantTurnMessageForPrompt(assistantMessage, startMessage.Id)
                    && !IsDuplicateImplicitTerminalAssistantReply(assistantMessage, assistantMessages.Take(assistantIndex)))
                {
                    finalMessage = assistantMessage;
                }
            }

            if (finalMessage is not null)
            {
                completedTurns.Add(new CompletedTranscriptTurn(startMessage.Id, finalMessage.Id));
            }
        }

        return completedTurns;
    }

    private static bool HasCompletedWorkBoundary(
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> workBoundaries,
        CompletedTranscriptTurn turn)
    {
        return workBoundaries.Any(boundary => boundary.IsComplete
            && string.Equals(boundary.StartMessageId, turn.StartMessageId, StringComparison.Ordinal)
            && string.Equals(boundary.FinalOutputMessageId, turn.FinalOutputMessageId, StringComparison.Ordinal));
    }

    private static bool ShouldCaptureRecoverableSnapshot(RuntimeRefreshPlan plan)
    {
        return plan.Routes == RuntimeRefreshRoute.All
            || (plan.Routes & RuntimeRefreshRoute.Messages) != RuntimeRefreshRoute.None
            || ((plan.Routes & (RuntimeRefreshRoute.Approval | RuntimeRefreshRoute.Question)) != RuntimeRefreshRoute.None
                && (plan.Routes & RuntimeRefreshRoute.Messages) == RuntimeRefreshRoute.None);
    }

    private OpenCodeSlowLaneLimiter ResolveSlowLaneLimiter()
    {
        if (_serverLease is { } lease)
        {
            return lease.SlowLaneLimiter;
        }

        var key = _httpClient?.BaseAddress?.GetLeftPart(UriPartial.Authority);
        return string.IsNullOrWhiteSpace(key)
            ? DirectFallbackSlowLaneLimiter
            : DirectEndpointSlowLaneLimiters.GetOrAdd(key, static _ => new OpenCodeSlowLaneLimiter());
    }

    private static string FormatRefreshRoutes(RuntimeRefreshRoute routes)
    {
        if (routes == RuntimeRefreshRoute.None)
        {
            return "none";
        }

        return string.Join(",", Enum.GetValues<RuntimeRefreshRoute>()
            .Where(route => route != RuntimeRefreshRoute.None && route != RuntimeRefreshRoute.All && (routes & route) == route)
            .Select(static route => route switch
            {
                RuntimeRefreshRoute.SessionInfo => "session.info",
                RuntimeRefreshRoute.Messages => "session.transcript-window",
                RuntimeRefreshRoute.Status => "session.status",
                RuntimeRefreshRoute.Approval => "permission",
                RuntimeRefreshRoute.Question => "question",
                RuntimeRefreshRoute.Todo => "todo",
                RuntimeRefreshRoute.Children => "children",
                _ => "unknown",
            }));
    }

    private async Task RefreshAllAsync(
        OpenCodeSessionChangeKind kind,
        CancellationToken cancellationToken,
        string source = "manual-refresh",
        bool direct = true,
        long refreshSequence = 0,
        DateTimeOffset? queuedAtUtc = null,
        int coalescedCount = 0,
        double? debounceWaitMs = null,
        RuntimeRefreshPlan? routePlan = null,
        bool mutationLockAlreadyHeld = false,
        bool deferTerminalLatch = false,
        long? terminalEventLoopGeneration = null)
    {
        if (refreshSequence == 0)
        {
            refreshSequence = Interlocked.Increment(ref _diagnosticRefreshSummarySequence);
        }

        var summaryStartedAtUtc = DateTimeOffset.UtcNow;
        var plan = routePlan ?? InferRefreshPlan(kind, source, direct);
        var selectedRoutes = FormatRefreshRoutes(plan.Routes);
        var skippedRoutes = FormatRefreshRoutes(RuntimeRefreshRoute.All & ~plan.Routes);
        var summaryQueuedAtUtc = queuedAtUtc ?? summaryStartedAtUtc;
        var refreshStartedTimestamp = Stopwatch.GetTimestamp();
        var refreshLockWaitStarted = Stopwatch.GetTimestamp();
        var refreshLockWaitMs = 0d;
        var routeSummaries = new ConcurrentBag<RuntimeDiagnosticRouteSummaryBuilder>();
        var slowLaneDiagnostics = new RuntimeSlowLaneDiagnosticAccumulator();
        var loadedSnapshotAssistantLength = 0;
        var loadedSnapshotReasoningLength = 0;
        var preMergeAssistantLength = 0;
        var preMergeReasoningLength = 0;
        var postMergeAssistantLength = 0;
        var postMergeReasoningLength = 0;
        var preflightStateLockWaitMs = 0d;
        var preflightStateLockDurationMs = 0d;
        var mergeStateLockWaitMs = 0d;
        var mergeStateLockDurationMs = 0d;
        double? routeFanOutDurationMs = null;
        double? recoverableSnapshotDurationMs = null;
        double? notifyDurationMs = null;
        double? catalogSubscriptionDurationMs = null;
        var refreshStartedLiveRevision = 0L;
        var refreshCompletedLiveRevision = 0L;
        var pendingLiveMessageCountBeforeMerge = 0;
        var pendingLivePartCountBeforeMerge = 0;
        var pendingLiveMessageCountAfterMerge = 0;
        var pendingLivePartCountAfterMerge = 0;
        var mergeOutcome = "unknown";
        var refreshStartedOperatorStateRevision = 0L;
        var shouldCaptureCompletedStableRepair = false;
        var queueStableWorkBoundaryRepair = false;
        var summaryStatus = "cancelled";
        var refreshLockAcquired = false;
        Exception? pendingException = null;
        Exception? terminalRefreshException = null;
        OpenCodeGlobalEventSubscription? terminalSubscriptionToDispose = null;
        var disposeTerminalCatalogSubscription = false;
        var messagesBefore = 0;
        var workBoundariesBefore = 0;
        var changedKind = OpenCodeSessionChangeKind.None;
        var startCatalogSubscription = false;
        var skipRouteFanOut = false;
        var shouldCaptureOperatorState = false;
        OpenCodeMessage? terminalPromptMessageToPersist = null;
        var terminalExpectedSessionId = HasActiveSession ? SessionId : null;
        var terminalExpectation = new RuntimeTerminalBoundaryExpectation(
            EventLoopGeneration: terminalEventLoopGeneration,
            RefreshGeneration: Interlocked.Read(ref _refreshGeneration));
        try
        {
            await _refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            refreshLockAcquired = true;
            refreshLockWaitMs = Stopwatch.GetElapsedTime(refreshLockWaitStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
            var sessionId = string.Empty;
            var refreshGeneration = 0L;
            var refreshStartedRevision = 0L;
            var refreshStartedSessionInfoRevision = 0L;
            var refreshStartedStatusRevision = 0L;
            var refreshStartedTodoRevision = 0L;
            var refreshStartedChildrenRevision = 0L;
            var taskProgressRouteState = OpenCodeRuntimeRouteSupport.Unknown;
            var childSessionsRouteState = OpenCodeRuntimeRouteSupport.Unknown;
            var preflightStateLockWaitStarted = Stopwatch.GetTimestamp();
            await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            preflightStateLockWaitMs = Stopwatch.GetElapsedTime(preflightStateLockWaitStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
            var preflightStateLockStarted = Stopwatch.GetTimestamp();
            try
            {
                messagesBefore = Messages.Count;
                workBoundariesBefore = WorkBoundaries.Count;
                preMergeAssistantLength = GetAssistantAnswerTextLength(Messages);
                preMergeReasoningLength = GetAssistantReasoningTextLength(Messages);
                RecordDiagnosticRefresh("start", kind, messagesBefore, messagesBefore, workBoundariesBefore, workBoundariesBefore, GetAuthoritativeWorkBoundaryRouteState(), null);
                EnsureRuntimeInitialized();
                if (!HasActiveSession)
                {
                    SetState(OpenCodeSessionState.Ready, "Runtime ready");
                    changedKind = kind | OpenCodeSessionChangeKind.State | OpenCodeSessionChangeKind.Capabilities;
                    postMergeAssistantLength = GetAssistantAnswerTextLength(Messages);
                    postMergeReasoningLength = GetAssistantReasoningTextLength(Messages);
                    summaryStatus = "no-active";
                    skipRouteFanOut = true;
                    RecordDiagnosticRefresh("complete", kind, messagesBefore, Messages.Count, workBoundariesBefore, WorkBoundaries.Count, GetAuthoritativeWorkBoundaryRouteState(), null);
                }
                else
                {
                    sessionId = SessionId;
                    refreshGeneration = _refreshGeneration;
                    refreshStartedRevision = _liveTranscriptRevision;
                    refreshStartedLiveRevision = refreshStartedRevision;
                    refreshStartedOperatorStateRevision = _operatorStateRevision;
                    refreshStartedSessionInfoRevision = Interlocked.Read(ref _sessionInfoRevision);
                    refreshStartedStatusRevision = Interlocked.Read(ref _statusRevision);
                    refreshStartedTodoRevision = Interlocked.Read(ref _todoRevision);
                    refreshStartedChildrenRevision = Interlocked.Read(ref _childrenRevision);
                    taskProgressRouteState = _routeSupport.TaskProgress;
                    childSessionsRouteState = _routeSupport.ChildSessions;
                }
            }
            finally
            {
                preflightStateLockDurationMs = Stopwatch.GetElapsedTime(preflightStateLockStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
                _stateLock.Release();
            }

            if (changedKind != OpenCodeSessionChangeKind.None && !skipRouteFanOut)
            {
                var notifyStarted = Stopwatch.GetTimestamp();
                NotifyChanged(changedKind);
                notifyDurationMs = Stopwatch.GetElapsedTime(notifyStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
                changedKind = OpenCodeSessionChangeKind.None;
                summaryStatus = "complete";
                skipRouteFanOut = true;
            }

            if (!skipRouteFanOut)
            {
                var routeFanOutStarted = Stopwatch.GetTimestamp();
                Task<UpstreamSessionInfo>? sessionInfoTask = null;
                Task<LiveMessageSnapshot>? messagesTask = null;
                Task<UpstreamSessionStatus>? statusTask = null;
                Task<PendingApprovalLoadResult>? approvalTask = null;
                Task<PendingQuestionLoadResult>? questionTask = null;
                Task<TodoItemsLoadResult>? todoTask = null;
                Task<ChildSessionReferencesLoadResult>? childrenTask = null;

                if (HasRefreshRoute(plan, RuntimeRefreshRoute.Messages))
                {
                    messagesTask = MeasureDiagnosticRouteAsync("session.transcript-window", () => LoadMessagesAsync(cancellationToken), routeSummaries, static result => result.Messages.Count);
                }

                if (HasRefreshRoute(plan, RuntimeRefreshRoute.Children))
                {
                    childrenTask = MeasureDiagnosticSlowLaneRouteAsync("children", () => FetchChildSessionReferencesAsync(sessionId, childSessionsRouteState, failClosed: false, cancellationToken), routeSummaries, slowLaneDiagnostics, static result => result.References.Count, cancellationToken);
                }

                if (HasRefreshRoute(plan, RuntimeRefreshRoute.SessionInfo))
                {
                    sessionInfoTask = MeasureDiagnosticSlowLaneRouteAsync("session.info", () => LoadSessionInfoAsync(cancellationToken), routeSummaries, slowLaneDiagnostics, static _ => 1, cancellationToken);
                }

                if (HasRefreshRoute(plan, RuntimeRefreshRoute.Status))
                {
                    statusTask = MeasureDiagnosticRouteAsync("session.status", () => LoadSessionStatusAsync(cancellationToken), routeSummaries, static _ => 1);
                }

                if (HasRefreshRoute(plan, RuntimeRefreshRoute.Approval))
                {
                    approvalTask = MeasureDiagnosticRouteAsync(
                        "permission",
                        () => LoadPendingApprovalAsync(
                            cancellationToken,
                            refreshStartedOperatorStateRevision,
                            plan.SuppressRoutedChildApprovalReuse),
                        routeSummaries,
                        static result => result.Active is null ? 0 : 1);
                }

                if (HasRefreshRoute(plan, RuntimeRefreshRoute.Question))
                {
                    questionTask = MeasureDiagnosticRouteAsync("question", () => LoadPendingQuestionAsync(cancellationToken), routeSummaries, static result => result.Active is null ? 0 : 1);
                }

                if (HasRefreshRoute(plan, RuntimeRefreshRoute.Todo))
                {
                    todoTask = MeasureDiagnosticSlowLaneRouteAsync("todo", () => FetchTodoItemsAsync(sessionId, taskProgressRouteState, cancellationToken), routeSummaries, slowLaneDiagnostics, static result => result.Items.Count, cancellationToken);
                }

                var routeTasks = new Task?[]
                {
                    sessionInfoTask,
                    messagesTask,
                    statusTask,
                    approvalTask,
                    questionTask,
                    todoTask,
                    childrenTask,
                }.Where(static task => task is not null).Cast<Task>().ToArray();

                if (routeTasks.Length > 0)
                {
                    var allRouteTasks = Task.WhenAll(routeTasks);
                    if (childrenTask is not null && routeTasks.Length > 1)
                    {
                        var firstCompletedRouteSet = await Task.WhenAny(childrenTask, allRouteTasks).ConfigureAwait(false);
                        if (ReferenceEquals(firstCompletedRouteSet, childrenTask) && childrenTask.Status == TaskStatus.RanToCompletion)
                        {
                            var earlyChildrenChangeKind = OpenCodeSessionChangeKind.None;
                            var earlyMergeStateLockWaitStarted = Stopwatch.GetTimestamp();
                            await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                            mergeStateLockWaitMs += Stopwatch.GetElapsedTime(earlyMergeStateLockWaitStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
                            var earlyMergeStateLockStarted = Stopwatch.GetTimestamp();
                            try
                            {
                                if (string.Equals(SessionId, sessionId, StringComparison.Ordinal)
                                    && _refreshGeneration == refreshGeneration
                                    && Interlocked.Read(ref _childrenRevision) == refreshStartedChildrenRevision)
                                {
                                    var earlyApplyResult = ApplyChildSessionReferencesLoadResult(childrenTask.Result);
                                    startCatalogSubscription |= earlyApplyResult.StartCatalogSubscription;
                                    earlyChildrenChangeKind = earlyApplyResult.ChangedKind;
                                }
                            }
                            finally
                            {
                                mergeStateLockDurationMs += Stopwatch.GetElapsedTime(earlyMergeStateLockStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
                                _stateLock.Release();
                            }

                            if (earlyChildrenChangeKind != OpenCodeSessionChangeKind.None)
                            {
                                var earlyNotifyStarted = Stopwatch.GetTimestamp();
                                NotifyChanged(earlyChildrenChangeKind);
                                notifyDurationMs = (notifyDurationMs ?? 0) + Stopwatch.GetElapsedTime(earlyNotifyStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
                            }
                        }
                    }

                    await allRouteTasks.ConfigureAwait(false);
                }

                routeFanOutDurationMs = Stopwatch.GetElapsedTime(routeFanOutStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
                LiveMessageSnapshot? loadedMessages = messagesTask is null ? null : messagesTask.Result;
                if (loadedMessages is not null)
                {
                    loadedSnapshotAssistantLength = GetAssistantAnswerTextLength(loadedMessages.Messages);
                    loadedSnapshotReasoningLength = GetAssistantReasoningTextLength(loadedMessages.Messages);
                    shouldCaptureCompletedStableRepair = statusTask is not null && loadedMessages.Messages.Count > 0;
                }

                var mergeStateLockWaitStarted = Stopwatch.GetTimestamp();
                await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                mergeStateLockWaitMs = Stopwatch.GetElapsedTime(mergeStateLockWaitStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
                var mergeStateLockStarted = Stopwatch.GetTimestamp();
                try
                {
                    if (!string.Equals(SessionId, sessionId, StringComparison.Ordinal) || _refreshGeneration != refreshGeneration)
                    {
                        summaryStatus = "cancelled";
                        RecordDiagnosticRefresh("cancelled", kind, messagesBefore, Messages.Count, workBoundariesBefore, WorkBoundaries.Count, GetAuthoritativeWorkBoundaryRouteState(), null);
                    }
                    else
                    {
                        changedKind = kind;
                        if (sessionInfoTask is not null
                            && Interlocked.Read(ref _sessionInfoRevision) == refreshStartedSessionInfoRevision)
                        {
                            var sessionInfo = sessionInfoTask.Result;
                            _shareUri = sessionInfo.ShareUri;
                            _revertMessageId = sessionInfo.RevertMessageId;
                            Capabilities = ApplySessionScopedCapabilities(Capabilities);
                            changedKind |= OpenCodeSessionChangeKind.Capabilities;
                            if (UpdateTitle(sessionInfo.Title))
                            {
                                changedKind |= OpenCodeSessionChangeKind.Title;
                            }
                        }

                        if (loadedMessages is not null)
                        {
                            changedKind |= OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.ToolActivity | OpenCodeSessionChangeKind.Capabilities;
                            pendingLiveMessageCountBeforeMerge = _pendingLiveMessageIds.Count;
                            pendingLivePartCountBeforeMerge = CountPendingLivePartIds();
                            loadedMessages = MergeRefreshedSnapshotWithLiveState(loadedMessages, refreshStartedRevision);
                            _liveMessages = loadedMessages.Messages;
                            _livePartIdsByMessageId = loadedMessages.PartIdsByMessageId;
                            TranscriptWindow = loadedMessages.Window
                                               ?? OpenCodeTranscriptWindow.Empty(SessionId, OpenCodeTranscriptWindowStatus.Stale);
                            RebuildCombinedState();
                            if (TranscriptWindow.Status == OpenCodeTranscriptWindowStatus.Complete
                                && loadedMessages.WorkBoundaries is not null)
                            {
                                WorkBoundaries = loadedMessages.WorkBoundaries;
                                SetRouteState(
                                    RuntimeRoute.AuthoritativeWorkBoundary,
                                    loadedMessages.WorkBoundaryFactsValid
                                        ? OpenCodeRuntimeRouteSupport.Supported
                                        : OpenCodeRuntimeRouteSupport.Unknown,
                                    notify: false);
                                var boundaryUpdate = BuildStreamingCompactionBoundaries(
                                    WorkBoundaries,
                                    clearWhenNoLiveCompactionCandidate: false,
                                    preserveExistingCompactionOnly: false);
                                WorkBoundaries = boundaryUpdate.Boundaries;
                                ApplyStreamingCompactionBoundaryCapabilities(boundaryUpdate);
                                SetRouteState(RuntimeRoute.CompactionRecall, OpenCodeRuntimeRouteSupport.Supported, notify: false);
                            }
                            else
                            {
                                var messagesById = Messages.ToDictionary(message => message.Id, StringComparer.Ordinal);
                                WorkBoundaries = WorkBoundaries
                                    .Where(boundary => HasConsistentStreamingBoundaryMessages(boundary, messagesById))
                                    .ToReadOnly();
                                QueueRefresh(OpenCodeSessionChangeKind.Transcript, "window-revision-discard", CreateTranscriptBoundaryRepairPlan());
                            }

                            pendingLiveMessageCountAfterMerge = _pendingLiveMessageIds.Count;
                            pendingLivePartCountAfterMerge = CountPendingLivePartIds();
                        }

                        refreshCompletedLiveRevision = _liveTranscriptRevision;
                        RebuildCombinedState();
                        if (_runtimeTerminalPromptRowsToRestore.Count > 0)
                        {
                            var rows = _runtimeTerminalPromptRowsToRestore;
                            _runtimeTerminalPromptRowsToRestore = Array.Empty<RuntimeTerminalPromptRowRecord>();
                            if (TryMergeRuntimeTerminalPromptRows(rows))
                            {
                                changedKind |= OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Capabilities;
                            }
                        }

                        if (childrenTask is not null
                            && Interlocked.Read(ref _childrenRevision) == refreshStartedChildrenRevision)
                        {
                            var childApplyResult = ApplyChildSessionReferencesLoadResult(childrenTask.Result);
                            startCatalogSubscription |= childApplyResult.StartCatalogSubscription;
                            changedKind |= childApplyResult.ChangedKind;
                        }

                        changedKind |= PruneChildTaskActivitySummariesToSafeActiveTasks();

                        var canApplyOperatorResults = _operatorStateRevision == refreshStartedOperatorStateRevision;
                        var appliedOperatorResult = false;
                        if (approvalTask is not null)
                        {
                            var approvalResult = approvalTask.Result;
                            var approval = approvalResult.Active;
                            if (canApplyOperatorResults)
                            {
                                changedKind |= OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.State;
                                _livePendingApproval = approval;
                                _liveRoutedChildPendingApprovals = SelectSafeRoutedChildApprovals(approvalResult.Requests);
                                RefreshRoutedChildPendingInteractionOrder();
                                appliedOperatorResult = true;
                                shouldCaptureOperatorState |= _livePendingApproval is not null;
                            }

                            RecordPermissionRouteDiagnostic(
                                refreshSequence,
                                source,
                                plan,
                                selectedRoutes,
                                canApplyOperatorResults ? "applied" : "discarded:operator-state-revision",
                                approvalResult.Requests,
                                canApplyOperatorResults ? _liveRoutedChildPendingApprovals : Array.Empty<OpenCodeApprovalRequest>());
                        }

                        if (questionTask is not null)
                        {
                            var question = questionTask.Result.Active;
                            if (canApplyOperatorResults)
                            {
                                changedKind |= OpenCodeSessionChangeKind.Question | OpenCodeSessionChangeKind.State;
                                _livePendingQuestion = question;
                                _liveRoutedChildPendingQuestions = SelectSafeRoutedChildQuestions(questionTask.Result.Requests);
                                RefreshRoutedChildPendingInteractionOrder();
                                appliedOperatorResult = true;
                                shouldCaptureOperatorState |= _livePendingQuestion is not null;
                            }
                        }

                        if (canApplyOperatorResults && (approvalTask is not null || questionTask is not null))
                        {
                            UpdateInteractionRequestRevisions(
                                approvalTask?.Result.Requests,
                                questionTask?.Result.Requests);
                            PruneInteractionResponseClaims(
                                approvalTask?.Result.Requests,
                                questionTask?.Result.Requests,
                                refreshGeneration);
                        }

                        if (appliedOperatorResult)
                        {
                            _operatorStateRevision++;
                            RebuildCombinedState();
                        }

                        if (todoTask is not null
                            && Interlocked.Read(ref _todoRevision) == refreshStartedTodoRevision)
                        {
                            changedKind |= OpenCodeSessionChangeKind.TaskProgress | OpenCodeSessionChangeKind.Capabilities;
                            var todoResult = todoTask.Result;
                            if (todoResult.RouteState is { } todoRouteState)
                            {
                                SetRouteState(RuntimeRoute.TaskProgress, todoRouteState, notify: false);
                            }

                            TodoItems = todoResult.Items;
                        }

                        if (statusTask is not null
                            && Interlocked.Read(ref _statusRevision) == refreshStartedStatusRevision)
                        {
                            changedKind |= OpenCodeSessionChangeKind.State;
                            changedKind |= ApplyStatus(statusTask.Result, out terminalPromptMessageToPersist);
                            if (loadedMessages is not null)
                            {
                                RefreshStreamingCompactionBoundaries();
                                changedKind |= OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Capabilities;
                            }
                        }

                        if (loadedMessages is not null)
                        {
                            UpdateCapabilitiesFromMessages(Messages);
                            changedKind |= RefilterRoutedChildPendingState();
                        }

                        if (WorkBoundaries.Any(boundary => boundary.CompactionCollapse is not null)
                            && !Capabilities.SupportsAuthoritativeWorkBoundaries)
                        {
                            Capabilities = Capabilities with { SupportsAuthoritativeWorkBoundaries = true };
                        }

                        postMergeAssistantLength = GetAssistantAnswerTextLength(Messages);
                        postMergeReasoningLength = GetAssistantReasoningTextLength(Messages);
                        mergeOutcome = loadedMessages is null
                            ? "no-transcript-route"
                            : ClassifyDiagnosticRefreshMergeOutcome(
                                refreshStartedLiveRevision,
                                refreshCompletedLiveRevision,
                                pendingLiveMessageCountBeforeMerge,
                                pendingLivePartCountBeforeMerge,
                                pendingLiveMessageCountAfterMerge,
                                pendingLivePartCountAfterMerge,
                                loadedSnapshotAssistantLength,
                                preMergeAssistantLength,
                                postMergeAssistantLength);
                        summaryStatus = "complete";
                        RecordDiagnosticRefresh("complete", kind, messagesBefore, Messages.Count, workBoundariesBefore, WorkBoundaries.Count, GetAuthoritativeWorkBoundaryRouteState(), null);
                        queueStableWorkBoundaryRepair = TryMarkStableWorkBoundaryRepairNeeded(source);
                    }
                }
                finally
                {
                    mergeStateLockDurationMs = Stopwatch.GetElapsedTime(mergeStateLockStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
                    _stateLock.Release();
                }

                if (summaryStatus == "complete" && (ShouldCaptureRecoverableSnapshot(plan) || shouldCaptureOperatorState || shouldCaptureCompletedStableRepair))
                {
                    var recoverableStarted = Stopwatch.GetTimestamp();
                    await CaptureRecoverableBoundaryAsync(cancellationToken).ConfigureAwait(false);
                    recoverableSnapshotDurationMs = Stopwatch.GetElapsedTime(recoverableStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            summaryStatus = "cancelled";
            RecordDiagnosticRefresh("cancelled", kind, messagesBefore, Messages.Count, workBoundariesBefore, WorkBoundaries.Count, GetAuthoritativeWorkBoundaryRouteState(), null);
            pendingException = new OperationCanceledException(cancellationToken);
        }
        catch (Exception ex) when (refreshLockAcquired)
        {
            terminalRefreshException = ex;
        }
        finally
        {
            if (refreshLockAcquired)
            {
                _refreshLock.Release();
            }
        }

        if (terminalRefreshException is not null)
        {
            var error = NormalizeRuntimeOwnedErrorText(terminalRefreshException.Message);
            if (deferTerminalLatch)
            {
                QueueTerminalBoundaryFailure(terminalExpectedSessionId, error, terminalExpectation);
                pendingException = terminalRefreshException;
            }
            else if (await TryLatchTerminalBoundaryFailureAsync(
                         expectedSessionId: terminalExpectedSessionId,
                         error,
                         activeSessionDeleted: false,
                         mutationLockAlreadyHeld,
                         terminalExpectation).ConfigureAwait(false))
            {
                changedKind = OpenCodeSessionChangeKind.Error | OpenCodeSessionChangeKind.State;
                terminalSubscriptionToDispose = DetachEventLoopForSessionChange();
                disposeTerminalCatalogSubscription = true;
            }

            summaryStatus = "failed";
            terminalPromptMessageToPersist = null;
            queueStableWorkBoundaryRepair = false;
            startCatalogSubscription = false;
            RecordDiagnosticRefresh("failed", kind, messagesBefore, Messages.Count, workBoundariesBefore, WorkBoundaries.Count, GetAuthoritativeWorkBoundaryRouteState(), error);
        }

        if (terminalSubscriptionToDispose is not null)
        {
            if (!QueueTerminalSubscriptionDisposal(terminalSubscriptionToDispose))
            {
                await terminalSubscriptionToDispose.DisposeAsync().ConfigureAwait(false);
            }
        }

        if (disposeTerminalCatalogSubscription)
        {
            await DisposeCatalogGlobalEventSubscriptionAsync().ConfigureAwait(false);
        }

        if (changedKind != OpenCodeSessionChangeKind.None)
        {
            var notifyStarted = Stopwatch.GetTimestamp();
            NotifyChanged(changedKind);
            notifyDurationMs = Stopwatch.GetElapsedTime(notifyStarted, Stopwatch.GetTimestamp()).TotalMilliseconds;
        }

        if (pendingException is null && queueStableWorkBoundaryRepair)
        {
            QueueRefresh(OpenCodeSessionChangeKind.Transcript, "stable-work-boundary", CreateStableWorkBoundaryRepairPlan());
        }

        if (terminalPromptMessageToPersist is not null)
        {
            await PersistRuntimeTerminalPromptMessageAsync(terminalPromptMessageToPersist, cancellationToken).ConfigureAwait(false);
        }

        if (pendingException is null)
        {
            var catalogStarted = Stopwatch.GetTimestamp();
            try
            {
                await ApplyDeferredCatalogSubscriptionAsync(startCatalogSubscription, cancellationToken).ConfigureAwait(false);
                catalogSubscriptionDurationMs = startCatalogSubscription
                    ? Stopwatch.GetElapsedTime(catalogStarted, Stopwatch.GetTimestamp()).TotalMilliseconds
                    : null;
            }
            catch (OperationCanceledException ex) when (cancellationToken.IsCancellationRequested)
            {
                summaryStatus = "cancelled";
                catalogSubscriptionDurationMs = startCatalogSubscription
                    ? Stopwatch.GetElapsedTime(catalogStarted, Stopwatch.GetTimestamp()).TotalMilliseconds
                    : null;
                RecordDiagnosticRefresh("cancelled", kind, messagesBefore, Messages.Count, workBoundariesBefore, WorkBoundaries.Count, GetAuthoritativeWorkBoundaryRouteState(), null);
                pendingException = ex;
            }
            catch (Exception ex)
            {
                summaryStatus = "failed";
                catalogSubscriptionDurationMs = startCatalogSubscription
                    ? Stopwatch.GetElapsedTime(catalogStarted, Stopwatch.GetTimestamp()).TotalMilliseconds
                    : null;
                RecordDiagnosticRefresh("failed", kind, messagesBefore, Messages.Count, workBoundariesBefore, WorkBoundaries.Count, GetAuthoritativeWorkBoundaryRouteState(), ex.Message);
                pendingException = ex;
            }
        }

        var completedAtUtc = DateTimeOffset.UtcNow;
        var previousGapMs = _diagnosticLastRefreshCompletedAtUtc is { } previousCompletedAtUtc
            ? (completedAtUtc - previousCompletedAtUtc).TotalMilliseconds
            : (double?)null;
        _diagnosticLastRefreshCompletedAtUtc = completedAtUtc;
        var assistantDelta = postMergeAssistantLength - preMergeAssistantLength;
        var reasoningDelta = postMergeReasoningLength - preMergeReasoningLength;
        var routes = routeSummaries
            .OrderBy(static route => route.StartedAtUtc)
            .Take(MaxDiagnosticRoutesPerRefresh)
            .Select(static route => route.ToSummary())
            .ToArray();
        var maxRouteDurationMs = routes.Select(static route => route.DurationMs).DefaultIfEmpty().Max();
        var effectiveDebounceWaitMs = direct ? (double?)null : Math.Max(0, (summaryStartedAtUtc - summaryQueuedAtUtc).TotalMilliseconds);
        var normalizedSource = NormalizeDiagnosticRefreshSource(source);
        var slowLaneSnapshot = slowLaneDiagnostics.ToSnapshot();
        var summary = new OpenCodeRuntimeDiagnosticRefreshSummary(
            refreshSequence,
            summaryQueuedAtUtc,
            summaryStartedAtUtc,
            completedAtUtc,
            normalizedSource,
            kind.ToString(),
            plan.Kind.ToString(),
            selectedRoutes,
            skippedRoutes,
            direct,
            coalescedCount,
            summaryStatus,
            Stopwatch.GetElapsedTime(refreshStartedTimestamp, Stopwatch.GetTimestamp()).TotalMilliseconds,
            effectiveDebounceWaitMs,
            previousGapMs,
            refreshLockWaitMs,
            preflightStateLockWaitMs,
            preflightStateLockDurationMs,
            routeFanOutDurationMs,
            maxRouteDurationMs,
            slowLaneSnapshot.MaxQueuedCount,
            slowLaneSnapshot.MaxInFlightCount,
            slowLaneSnapshot.Limit,
            routes,
            loadedSnapshotAssistantLength,
            postMergeAssistantLength,
            assistantDelta,
            reasoningDelta,
            WorkBoundaries.Count - workBoundariesBefore,
            mergeStateLockWaitMs,
            mergeStateLockDurationMs,
            recoverableSnapshotDurationMs,
            notifyDurationMs,
            catalogSubscriptionDurationMs,
            ClassifyRefreshLimiter(refreshLockWaitMs, preflightStateLockWaitMs, mergeStateLockWaitMs, maxRouteDurationMs, mergeStateLockDurationMs, notifyDurationMs, Stopwatch.GetElapsedTime(refreshStartedTimestamp, Stopwatch.GetTimestamp()).TotalMilliseconds, normalizedSource, previousGapMs),
            refreshStartedLiveRevision,
            refreshCompletedLiveRevision,
            pendingLiveMessageCountBeforeMerge,
            pendingLivePartCountBeforeMerge,
            pendingLiveMessageCountAfterMerge,
            pendingLivePartCountAfterMerge,
            mergeOutcome);
        RecordDiagnosticRefreshSummary(summary);
        if (pendingException is null && IsDiagnosticTraceTerminalState())
        {
            await CaptureStreamingDiagnosticsAfterPromptAsync(cancellationToken).ConfigureAwait(false);
        }

        if (pendingException is not null)
        {
            ExceptionDispatchInfo.Capture(pendingException).Throw();
        }
    }

    private (OpenCodeSessionChangeKind ChangedKind, bool StartCatalogSubscription) ApplyChildSessionReferencesLoadResult(
        ChildSessionReferencesLoadResult childrenResult)
    {
        if (childrenResult.SessionCatalogRouteState is { } sessionCatalogRouteState)
        {
            SetRouteState(RuntimeRoute.SessionCatalog, sessionCatalogRouteState, notify: false);
        }

        if (childrenResult.ChildSessionsRouteState is { } childSessionRouteState)
        {
            SetRouteState(RuntimeRoute.ChildSessions, childSessionRouteState, notify: false);
        }

        Capabilities = Capabilities with
        {
            ChildSessions = MergeChildSessionReferences(childrenResult.References, ExtractChildSessionReferences(_liveMessages, SessionId)),
        };
        if (childrenResult.RouteObservation is { } routeObservation
            && _serverLease?.GlobalEventHub is { } globalEventHub
            && !string.IsNullOrWhiteSpace(SessionId))
        {
            globalEventHub.ReplaceChildRoutes(
                _requestWorkspacePath,
                SessionId,
                childrenResult.References.Select(static child => child.SessionId),
                routeObservation);
        }
        ReconcileChildTaskAcquisitionQueue();

        var changedKind = OpenCodeSessionChangeKind.Children | OpenCodeSessionChangeKind.Capabilities | RefilterRoutedChildPendingState();
        return (changedKind, childrenResult.StartCatalogSubscription);
    }

    private OpenCodeSessionChangeKind ApplyStatus(
        UpstreamSessionStatus status,
        out OpenCodeMessage? terminalPromptMessageToPersist,
        string? interruptedRequiredPromptMessageId = null)
    {
        terminalPromptMessageToPersist = null;
        var changeKind = OpenCodeSessionChangeKind.None;
        UpdateUpstreamStatus(status);

        if (State == OpenCodeSessionState.Cancelling && !_upstreamBusy)
        {
            _retryAttempt = null;
            _retryMessage = null;
        }

        if (ShouldEvaluateIdleUnfinishedLatestUserTurnInterruption(status))
        {
            var consumeIdleInterruptionClassifier = true;
            if (HasUnfinishedLatestUserTurn())
            {
                var appendResult = TryAppendRuntimeTerminalPromptMessage(
                    "Previous run did not finish.",
                    RuntimePromptTerminalKind.Interrupted,
                    out terminalPromptMessageToPersist,
                    interruptedRequiredPromptMessageId);
                if (appendResult == RuntimeTerminalPromptAppendResult.Appended)
                {
                    changeKind |= ApplyLiveTranscriptMutation();
                    changeKind |= OpenCodeSessionChangeKind.Transcript | OpenCodeSessionChangeKind.Capabilities;
                }
                else if (appendResult == RuntimeTerminalPromptAppendResult.RequiredPromptMismatch)
                {
                    consumeIdleInterruptionClassifier = false;
                }
            }

            if (consumeIdleInterruptionClassifier)
            {
                _classifyIdleUnfinishedLatestUserTurnAsInterrupted = false;
            }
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
        else if (HasPendingSubmittedPromptSubmitHandoff())
        {
            nextState = OpenCodeSessionState.Running;
            statusText = "Submitting prompt...";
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
        return changeKind | OpenCodeSessionChangeKind.State;
    }

    private bool ShouldEvaluateIdleUnfinishedLatestUserTurnInterruption(UpstreamSessionStatus status)
    {
        return _classifyIdleUnfinishedLatestUserTurnAsInterrupted
            && string.Equals(status.Type, "idle", StringComparison.OrdinalIgnoreCase)
            && !_upstreamBusy
            && _activeSubmittedPromptTurn is null
            && !HasPendingSubmittedPromptSubmitHandoff();
    }

    private void QueueOperatorSafetyRefresh()
    {
        Interlocked.Exchange(ref _operatorSafetyQueued, 1);
        lock (_operatorSafetySync)
        {
            if (_operatorSafetyTask.IsCompleted)
            {
                _operatorSafetyTask = RunQueuedOperatorSafetyRefreshAsync();
            }
        }
    }

    private async Task RunQueuedOperatorSafetyRefreshAsync()
    {
        try
        {
            while (Interlocked.Exchange(ref _operatorSafetyQueued, 0) != 0
                   && !_disposeCts.IsCancellationRequested
                   && _terminalRuntimeFailure is null)
            {
                await TryApplyOperatorSafetyRoutesImmediatelyAsync(_disposeCts.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (_disposeCts.IsCancellationRequested)
        {
        }
        finally
        {
            lock (_operatorSafetySync)
            {
                if (Volatile.Read(ref _operatorSafetyQueued) != 0
                    && !_disposeCts.IsCancellationRequested
                    && _terminalRuntimeFailure is null)
                {
                    _operatorSafetyTask = RunQueuedOperatorSafetyRefreshAsync();
                }
            }
        }
    }

    private async Task TryApplyOperatorSafetyRoutesImmediatelyAsync(CancellationToken cancellationToken)
    {
        string sessionId;
        long refreshGeneration;
        long refreshStartedOperatorStateRevision;
        long refreshStartedStatusRevision;
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!HasActiveSession)
            {
                return;
            }

            sessionId = SessionId;
            refreshGeneration = _refreshGeneration;
            refreshStartedOperatorStateRevision = _operatorStateRevision;
            refreshStartedStatusRevision = Interlocked.Read(ref _statusRevision);
        }
        finally
        {
            _stateLock.Release();
        }

        try
        {
            var statusTask = LoadSessionStatusAsync(cancellationToken);
            var approvalTask = LoadPendingApprovalAsync(cancellationToken, refreshStartedOperatorStateRevision);
            var questionTask = LoadPendingQuestionAsync(cancellationToken);
            await Task.WhenAll(statusTask, approvalTask, questionTask).ConfigureAwait(false);

            var shouldCaptureOperatorState = false;
            var statusChangeKind = OpenCodeSessionChangeKind.None;
            OpenCodeMessage? terminalPromptMessageToPersist = null;
            await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (!string.Equals(SessionId, sessionId, StringComparison.Ordinal)
                    || _refreshGeneration != refreshGeneration
                    || _operatorStateRevision != refreshStartedOperatorStateRevision)
                {
                    return;
                }

                _livePendingApproval = approvalTask.Result.Active;
                _livePendingQuestion = questionTask.Result.Active;
                _liveRoutedChildPendingApprovals = SelectSafeRoutedChildApprovals(approvalTask.Result.Requests);
                _liveRoutedChildPendingQuestions = SelectSafeRoutedChildQuestions(questionTask.Result.Requests);
                RefreshRoutedChildPendingInteractionOrder();
                UpdateInteractionRequestRevisions(approvalTask.Result.Requests, questionTask.Result.Requests);
                PruneInteractionResponseClaims(approvalTask.Result.Requests, questionTask.Result.Requests, refreshGeneration);
                _operatorStateRevision++;
                shouldCaptureOperatorState = _livePendingApproval is not null
                    || _livePendingQuestion is not null
                    || _liveRoutedChildPendingApprovals.Count > 0
                    || _liveRoutedChildPendingQuestions.Count > 0;
                RebuildCombinedState();
                if (Interlocked.Read(ref _statusRevision) == refreshStartedStatusRevision)
                {
                    statusChangeKind = ApplyStatus(statusTask.Result, out terminalPromptMessageToPersist);
                }
            }
            finally
            {
                _stateLock.Release();
            }

            if (shouldCaptureOperatorState)
            {
                await CaptureRecoverableBoundaryAsync(cancellationToken).ConfigureAwait(false);
            }

            if (terminalPromptMessageToPersist is not null)
            {
                await PersistRuntimeTerminalPromptMessageAsync(terminalPromptMessageToPersist, cancellationToken).ConfigureAwait(false);
            }

            NotifyChanged(OpenCodeSessionChangeKind.Approval | OpenCodeSessionChangeKind.Question | OpenCodeSessionChangeKind.State | statusChangeKind);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // The queued refresh remains the fail-closed repair path if the immediate operator path fails.
        }
    }

    private static async Task<T> MeasureDiagnosticRouteAsync<T>(
        string label,
        Func<Task<T>> route,
        ConcurrentBag<RuntimeDiagnosticRouteSummaryBuilder> summaries,
        Func<T, int?> getItemCount)
    {
        var startedAtUtc = DateTimeOffset.UtcNow;
        var started = Stopwatch.GetTimestamp();
        var status = "complete";
        int? itemCount = null;
        try
        {
            var result = await route().ConfigureAwait(false);
            itemCount = getItemCount(result);
            return result;
        }
        catch (OperationCanceledException)
        {
            status = "cancelled";
            throw;
        }
        catch
        {
            status = "failed";
            throw;
        }
        finally
        {
            summaries.Add(new RuntimeDiagnosticRouteSummaryBuilder(
                label,
                status,
                Stopwatch.GetElapsedTime(started, Stopwatch.GetTimestamp()).TotalMilliseconds,
                itemCount,
                ContentLength: null,
                startedAtUtc));
        }
    }

    private async Task<T> MeasureDiagnosticSlowLaneRouteAsync<T>(
        string label,
        Func<Task<T>> route,
        ConcurrentBag<RuntimeDiagnosticRouteSummaryBuilder> summaries,
        RuntimeSlowLaneDiagnosticAccumulator slowLaneDiagnostics,
        Func<T, int?> getItemCount,
        CancellationToken cancellationToken)
    {
        using var lease = await ResolveSlowLaneLimiter().AcquireAsync(cancellationToken).ConfigureAwait(false);
        slowLaneDiagnostics.Record(lease);
        return await MeasureDiagnosticRouteAsync(label, route, summaries, getItemCount).ConfigureAwait(false);
    }

    private static int GetAssistantAnswerTextLength(IReadOnlyList<OpenCodeMessage> messages)
    {
        return messages
            .Where(static message => message.Role == OpenCodeMessageRole.Assistant)
            .SelectMany(static message => message.Parts)
            .OfType<OpenCodeTextMessagePart>()
            .Where(static part => !part.IsSynthetic)
            .Sum(static part => part.Text?.Length ?? 0);
    }

    private static int GetAssistantReasoningTextLength(IReadOnlyList<OpenCodeMessage> messages)
    {
        return messages
            .Where(static message => message.Role == OpenCodeMessageRole.Assistant)
            .SelectMany(static message => message.Parts)
            .OfType<OpenCodeReasoningMessagePart>()
            .Sum(static part => part.Text?.Length ?? 0);
    }

    private static string NormalizeDiagnosticRefreshSource(string source)
    {
        return source switch
        {
            "submit" => "submit",
            "poll-tick" => "poll-tick",
            "advanced-polling" => "advanced-polling",
            "sse-event" => "sse-event",
            "sse-reconnect" => "sse-reconnect",
            "sse-child-operator-event" => "sse-child-operator-event",
            "sse-parent-child-event" => "sse-parent-child-event",
            "sse-apply-failed" => "sse-apply-failed",
            "state-transition" => "state-transition",
            "manual-refresh" => "manual-refresh",
            "reconciliation" => "reconciliation",
            "queued-refresh" => "queued-refresh",
            _ => "unknown",
        };
    }

    private static string ClassifyRefreshLimiter(
        double refreshLockWaitMs,
        double preflightStateLockWaitMs,
        double mergeStateLockWaitMs,
        double? maxRouteDurationMs,
        double? mergeStateLockDurationMs,
        double? notifyDurationMs,
        double wallDurationMs,
        string source,
        double? previousCompletionGapMs)
    {
        if (wallDurationMs <= 0)
        {
            return "unknown";
        }

        if (refreshLockWaitMs >= Math.Max(100, wallDurationMs * 0.5))
        {
            return "refresh-lock-limited";
        }

        if (Math.Max(preflightStateLockWaitMs, mergeStateLockWaitMs) >= Math.Max(100, wallDurationMs * 0.5))
        {
            return "state-lock-limited";
        }

        if (maxRouteDurationMs.GetValueOrDefault() >= Math.Max(150, wallDurationMs * 0.5))
        {
            return "route-response-limited";
        }

        if (mergeStateLockDurationMs.GetValueOrDefault() + notifyDurationMs.GetValueOrDefault() >= Math.Max(100, wallDurationMs * 0.5))
        {
            return "merge/notify-limited";
        }

        if (source == "advanced-polling"
            && previousCompletionGapMs is { } previousGapMs
            && previousGapMs >= AdvancedPollingDelay.TotalMilliseconds - 50
            && previousGapMs <= AdvancedPollingMaxDelay.TotalMilliseconds + Math.Max(100, wallDurationMs)
            && maxRouteDurationMs.GetValueOrDefault() < 100
            && refreshLockWaitMs < 50
            && preflightStateLockWaitMs < 50
            && mergeStateLockWaitMs < 50)
        {
            return "advanced-polling/idle-limited";
        }

        return "unknown";
    }

    private bool IsPromptSubmissionBlocked(bool activeRunFollowUp)
    {
        if (!activeRunFollowUp)
        {
            return _upstreamBusy
                   || State != OpenCodeSessionState.Ready
                   || HasUnfinishedLatestUserTurn();
        }

        return !CanSubmitActiveRunPromptFollowUpNow();
    }

    private bool CanSubmitActiveRunPromptFollowUpNow()
    {
        return HasActiveSession
               && Capabilities.SupportsActiveRunPromptFollowUp
               && State is OpenCodeSessionState.Running or OpenCodeSessionState.WaitingForTool
               && PendingApproval is null
               && PendingQuestion is null
               && CanCancel
               && _activeSubmittedPromptTurn is not { SubmitPending: true }
               && _optimisticRollbackMessageIds.Count == 0;
    }

    private bool HasUnfinishedLatestUserTurn()
    {
        var latestExpectedUserMessage = Messages.LastOrDefault(IsAssistantReplyExpectedUserMessage);
        if (latestExpectedUserMessage is not null
            && !_upstreamBusy
            && string.Equals(latestExpectedUserMessage.Id, _cancelledPromptMessageId, StringComparison.Ordinal))
        {
            return false;
        }

        if (!TryGetLatestTurnMessages(out var turnMessages))
        {
            return false;
        }

        var assistantMessages = turnMessages
            .Where(message => message.Role == OpenCodeMessageRole.Assistant)
            .ToArray();
        return assistantMessages.Length == 0 || !HasTerminalAssistantTurnMessage(assistantMessages, latestExpectedUserMessage?.Id);
    }

    private bool HasPendingSubmittedPromptSubmitHandoff()
    {
        return _activeSubmittedPromptTurn is { SubmitPending: true }
               && !HasAssistantActivityAfterLatestSubmittedPrompt();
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

    private static bool HasTerminalAssistantTurnMessage(IReadOnlyList<OpenCodeMessage> assistantMessages, string? promptMessageId = null)
    {
        for (var index = 0; index < assistantMessages.Count; index++)
        {
            var message = assistantMessages[index];
            if (!IsTerminalAssistantTurnMessageForPrompt(message, promptMessageId)
                || IsDuplicateImplicitTerminalAssistantReply(message, assistantMessages.Take(index)))
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private static bool IsTerminalAssistantTurnMessageForPrompt(OpenCodeMessage message, string? promptMessageId)
    {
        if (!IsTerminalAssistantTurnMessage(message))
        {
            return false;
        }

        return string.IsNullOrWhiteSpace(promptMessageId)
            || !IsRuntimeTerminalPromptMessage(message)
            || !TryGetRuntimeTerminalPromptMessageId(message, out var terminalPromptMessageId)
            || string.Equals(terminalPromptMessageId, promptMessageId, StringComparison.Ordinal);
    }

    private static bool IsAssistantReplyExpectedUserMessage(OpenCodeMessage message)
    {
        if (message.Role != OpenCodeMessageRole.User
            || message.Parts.OfType<OpenCodeCompactionMessagePart>().Any())
        {
            return false;
        }

        return message.Parts.OfType<OpenCodeFileMessagePart>().Any()
               || message.Parts.OfType<OpenCodeTextMessagePart>().Any(IsRealPromptTextPart);
    }

    private static bool IsRealPromptTextPart(OpenCodeTextMessagePart part)
    {
        return !string.IsNullOrWhiteSpace(part.Text)
               && !part.IsSynthetic
               && !part.IsCompactionContinue
               && !part.IsCompactionReplay
               && (!part.Metadata.TryGetValue("source", out var source)
                   || !string.Equals(source, "host_visible_context", StringComparison.Ordinal));
    }

    private static bool IsTerminalAssistantTurnMessage(OpenCodeMessage message)
    {
        var finishReason = NormalizeToken(message.Metadata.FinishReason);
        if (finishReason is "stop" or "endturn" or "end_turn" or "complete" or "completed" or "done" or "error" or "failed" or "interrupted" or "cancelled" or "canceled")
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

    private LiveMessageSnapshot MergeRefreshedSnapshotWithLiveState(LiveMessageSnapshot refreshed, long refreshStartedRevision)
    {
        var preserveLiveTranscriptRace = _liveTranscriptRevision != refreshStartedRevision;
        refreshed = ApplyLiveRemovalTombstones(refreshed, refreshStartedRevision);
        if (_liveMessages.Count == 0)
        {
            return refreshed;
        }

        var preserveGeneralLiveState = preserveLiveTranscriptRace || ShouldPreserveLiveStateOnRefresh(refreshed.Messages);
        var hasPendingLiveSseState = HasPendingLiveSseState();
        if (!preserveGeneralLiveState && !hasPendingLiveSseState)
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
            var hasPendingLiveMessage = IsPendingLiveMessage(liveMessage.Id);
            if (refreshedIndex < 0)
            {
                if (TryCoalesceEquivalentActivePendingSubmittedPrompt(messages, partIdsByMessageId, liveMessage))
                {
                    continue;
                }

                if (TrySuppressRefreshedProvisionalActivePendingSubmittedPrompt(messages, partIdsByMessageId, liveMessage))
                {
                    messages = messages
                        .Where(message => !string.Equals(message.Id, _activePendingSubmittedPromptProvisionalMessageId, StringComparison.Ordinal))
                        .ToList();
                    if (!string.IsNullOrWhiteSpace(_activePendingSubmittedPromptProvisionalMessageId))
                    {
                        partIdsByMessageId.Remove(_activePendingSubmittedPromptProvisionalMessageId);
                    }
                }

                if (!preserveGeneralLiveState
                    && !hasPendingLiveMessage
                    && !IsRuntimeTerminalPromptMessage(liveMessage)
                    && !IsPromptForRuntimeTerminalPromptMessage(liveMessage.Id))
                {
                    continue;
                }

                messages = UpsertLiveMessage(messages, liveMessage).ToList();
                partIdsByMessageId[liveMessage.Id] = livePartIds;
                continue;
            }

            var refreshedMessage = messages[refreshedIndex];
            var refreshedPartIds = GetLivePartIdsSnapshot(refreshedMessage, partIdsByMessageId);
            var isAuthoritativeCompletedFinalOutput = refreshed.WorkBoundaryFactsValid
                && refreshed.WorkBoundaries?.Any(boundary =>
                    boundary.IsComplete
                    && string.Equals(boundary.FinalOutputMessageId, refreshedMessage.Id, StringComparison.Ordinal)) == true;
            var activeSubmittedPromptRefresh = IsActiveSubmittedPromptMessageId(liveMessage.Id)
                && IsActiveSubmittedPromptMessageId(refreshedMessage.Id)
                && _optimisticRollbackMessageIds.Contains(liveMessage.Id);
            (OpenCodeMessage Message, List<string> PartIds) adoptedSubmittedPromptRefresh = (liveMessage, livePartIds.ToList());
            var activeSubmittedPromptRefreshAccepted = activeSubmittedPromptRefresh
                && TryAdoptActiveSubmittedPromptRefresh(refreshedMessage, refreshedPartIds, liveMessage, livePartIds, out adoptedSubmittedPromptRefresh);
            if (!activeSubmittedPromptRefresh || activeSubmittedPromptRefreshAccepted || IsActiveSubmittedPromptAccepted(liveMessage.Id))
            {
                _optimisticRollbackMessageIds.Remove(liveMessage.Id);
                ClearActivePendingSubmittedPromptProvisionalAliasWhenNoRollbackPending();
            }

            ClearCaughtUpPendingLiveState(
                refreshedMessage,
                refreshedPartIds,
                liveMessage,
                livePartIds,
                isAuthoritativeCompletedFinalOutput);
            (OpenCodeMessage Message, List<string> PartIds) merged;
            if (isAuthoritativeCompletedFinalOutput)
            {
                merged = (refreshedMessage, refreshedPartIds.ToList());
            }
            else if (activeSubmittedPromptRefreshAccepted)
            {
                merged = adoptedSubmittedPromptRefresh;
            }
            else if (activeSubmittedPromptRefresh)
            {
                merged = (liveMessage, livePartIds.ToList());
            }
            else
            {
                merged = preserveGeneralLiveState
                    ? PreserveLongerLiveTextParts(refreshedMessage, refreshedPartIds, liveMessage, livePartIds)
                    : (refreshedMessage, refreshedPartIds.ToList());
                if (IsPendingLiveMessage(liveMessage.Id))
                {
                    merged = PreservePendingLiveState(merged.Message, merged.PartIds, liveMessage, livePartIds);
                }
            }

            messages[refreshedIndex] = merged.Message;
            partIdsByMessageId[merged.Message.Id] = merged.PartIds;
        }

        var mergedMessages = messages.ToReadOnly();
        var window = refreshed.Window;
        if (window is not null
            && (preserveLiveTranscriptRace
                || HasPendingLiveSseState()
                || !mergedMessages.SequenceEqual(refreshed.Messages)))
        {
            window = window with { Status = OpenCodeTranscriptWindowStatus.Stale };
        }

        return refreshed with
        {
            Messages = mergedMessages,
            PartIdsByMessageId = partIdsByMessageId,
            Window = window,
        };
    }

    private int CountPendingLivePartIds()
    {
        return _pendingLivePartIdsByMessageId.Values.Sum(static partIds => partIds.Count);
    }

    private static string ClassifyDiagnosticRefreshMergeOutcome(
        long startedRevision,
        long completedRevision,
        int pendingMessagesBefore,
        int pendingPartsBefore,
        int pendingMessagesAfter,
        int pendingPartsAfter,
        int loadedAssistantLength,
        int preMergeAssistantLength,
        int postMergeAssistantLength)
    {
        var pendingBefore = pendingMessagesBefore + pendingPartsBefore;
        var pendingAfter = pendingMessagesAfter + pendingPartsAfter;
        if (pendingBefore > 0 && pendingAfter < pendingBefore)
        {
            return "pending-live-caught-up";
        }

        if (postMergeAssistantLength > loadedAssistantLength)
        {
            return "live-text-preserved";
        }

        if (startedRevision != completedRevision)
        {
            return "live-revision-overlap";
        }

        if (preMergeAssistantLength > loadedAssistantLength && postMergeAssistantLength <= loadedAssistantLength)
        {
            return "snapshot-replaced-live";
        }

        return "snapshot-current";
    }

    private bool TrySuppressRefreshedProvisionalActivePendingSubmittedPrompt(
        IReadOnlyList<OpenCodeMessage> messages,
        Dictionary<string, List<string>> partIdsByMessageId,
        OpenCodeMessage optimisticMessage)
    {
        if (string.IsNullOrWhiteSpace(_latestSubmittedPromptMessageId)
            || !string.Equals(optimisticMessage.Id, _latestSubmittedPromptMessageId, StringComparison.Ordinal)
            || !_optimisticRollbackMessageIds.Contains(optimisticMessage.Id))
        {
            return false;
        }

        var activeLiveIndex = FindLiveMessageIndex(optimisticMessage.Id);
        var previousLiveMessageId = activeLiveIndex > 0 ? _liveMessages[activeLiveIndex - 1].Id : null;
        var reachedPendingSubmitWindow = previousLiveMessageId is null;
        foreach (var message in messages)
        {
            if (!reachedPendingSubmitWindow)
            {
                if (string.Equals(message.Id, previousLiveMessageId, StringComparison.Ordinal))
                {
                    reachedPendingSubmitWindow = true;
                }

                continue;
            }

            if (string.Equals(message.Id, optimisticMessage.Id, StringComparison.Ordinal)
                || _activePendingSubmittedPromptPreexistingMessageIds.Contains(message.Id)
                || message.Role != OpenCodeMessageRole.User
                || message.Parts.Count >= optimisticMessage.Parts.Count
                || !AreSubmittedPromptPartsEquivalentPrefix(message.Parts, optimisticMessage.Parts))
            {
                continue;
            }

            var partIds = GetLivePartIdsSnapshot(message, partIdsByMessageId);
            return TryBeginActivePendingSubmittedPromptProvisionalAlias(message, partIds);
        }

        return false;
    }

    private bool TryCoalesceEquivalentActivePendingSubmittedPrompt(
        IReadOnlyList<OpenCodeMessage> messages,
        Dictionary<string, List<string>> partIdsByMessageId,
        OpenCodeMessage optimisticMessage)
    {
        if (string.IsNullOrWhiteSpace(_latestSubmittedPromptMessageId)
            || !string.Equals(optimisticMessage.Id, _latestSubmittedPromptMessageId, StringComparison.Ordinal)
            || !_optimisticRollbackMessageIds.Contains(optimisticMessage.Id))
        {
            return false;
        }

        var activeLiveIndex = FindLiveMessageIndex(optimisticMessage.Id);
        var previousLiveMessageId = activeLiveIndex > 0 ? _liveMessages[activeLiveIndex - 1].Id : null;
        var reachedPendingSubmitWindow = previousLiveMessageId is null;
        foreach (var message in messages)
        {
            if (!reachedPendingSubmitWindow)
            {
                if (string.Equals(message.Id, previousLiveMessageId, StringComparison.Ordinal))
                {
                    reachedPendingSubmitWindow = true;
                }

                continue;
            }

            if (string.Equals(message.Id, optimisticMessage.Id, StringComparison.Ordinal)
                || _activePendingSubmittedPromptPreexistingMessageIds.Contains(message.Id)
                || !IsEquivalentSubmittedPrompt(message, optimisticMessage))
            {
                continue;
            }

            partIdsByMessageId[message.Id] = GetLivePartIdsSnapshot(message, partIdsByMessageId);
            CompleteActivePendingSubmittedPromptCoalescence(optimisticMessage.Id, message.Id);
            return true;
        }

        return false;
    }

    private void CompleteActivePendingSubmittedPromptCoalescence(string optimisticMessageId, string authoritativeMessageId)
    {
        ClearPendingLiveMessage(optimisticMessageId);
        ClearPendingLiveMessage(authoritativeMessageId);
        _optimisticRollbackMessageIds.Remove(optimisticMessageId);
        _activePendingSubmittedPromptPreexistingMessageIds.Clear();
        ClearActivePendingSubmittedPromptProvisionalAlias();
        ClearActiveSubmittedPromptTurn(optimisticMessageId);
        _latestSubmittedPromptMessageId = authoritativeMessageId;
        if (string.Equals(_cancelledPromptMessageId, optimisticMessageId, StringComparison.Ordinal))
        {
            _cancelledPromptMessageId = authoritativeMessageId;
        }
    }

    private void ClearStaleActivePendingSubmittedPromptProvisionalAliasForNewSubmit()
    {
        if (string.IsNullOrWhiteSpace(_latestSubmittedPromptMessageId)
            || string.IsNullOrWhiteSpace(_activePendingSubmittedPromptProvisionalMessageId)
            || !_optimisticRollbackMessageIds.Contains(_latestSubmittedPromptMessageId))
        {
            return;
        }

        var staleOptimisticMessageId = _latestSubmittedPromptMessageId;
        var staleProvisionalMessageId = _activePendingSubmittedPromptProvisionalMessageId;
        ClearPendingLiveMessage(staleOptimisticMessageId);
        ClearPendingLiveMessage(staleProvisionalMessageId);
        _optimisticRollbackMessageIds.Remove(staleOptimisticMessageId);

        var messages = _liveMessages.ToList();
        if (messages.RemoveAll(message => string.Equals(message.Id, staleOptimisticMessageId, StringComparison.Ordinal)) > 0)
        {
            _liveMessages = messages.ToReadOnly();
            _livePartIdsByMessageId.Remove(staleOptimisticMessageId);
        }

        _activePendingSubmittedPromptPreexistingMessageIds.Clear();
        ClearActiveSubmittedPromptTurn(staleOptimisticMessageId);
        ClearActivePendingSubmittedPromptProvisionalAlias();
    }

    private void ClearActivePendingSubmittedPromptProvisionalAlias()
    {
        _activePendingSubmittedPromptProvisionalMessageId = null;
        _activePendingSubmittedPromptProvisionalPartIdsByIndex.Clear();
    }

    private void ClearActivePendingSubmittedPromptProvisionalAliasWhenNoRollbackPending()
    {
        if (!string.IsNullOrWhiteSpace(_latestSubmittedPromptMessageId)
            && !_optimisticRollbackMessageIds.Contains(_latestSubmittedPromptMessageId))
        {
            ClearActivePendingSubmittedPromptProvisionalAlias();
        }
    }

    private void ClearActivePendingSubmittedPromptProvisionalAlias(string messageId)
    {
        if (string.Equals(_activePendingSubmittedPromptProvisionalMessageId, messageId, StringComparison.Ordinal))
        {
            _activePendingSubmittedPromptPreexistingMessageIds.Add(messageId);
            ClearActivePendingSubmittedPromptProvisionalAlias();
        }
    }

    private static bool IsEquivalentSubmittedPrompt(OpenCodeMessage candidate, OpenCodeMessage optimistic)
    {
        return candidate.Role == OpenCodeMessageRole.User
            && optimistic.Role == OpenCodeMessageRole.User
            && candidate.Parts.Count > 0
            && AreSubmittedPromptPartsEquivalent(candidate.Parts, optimistic.Parts);
    }

    private static bool AreSubmittedPromptPartsEquivalent(
        IReadOnlyList<OpenCodeMessagePart> candidateParts,
        IReadOnlyList<OpenCodeMessagePart> optimisticParts)
    {
        if (candidateParts.Count != optimisticParts.Count)
        {
            return false;
        }

        for (var index = 0; index < candidateParts.Count; index++)
        {
            if (!IsEquivalentSubmittedPromptPart(candidateParts[index], optimisticParts[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsSubmittedPromptPartSlotCompatible(OpenCodeMessagePart candidate, OpenCodeMessagePart optimistic)
    {
        return candidate is OpenCodeTextMessagePart && optimistic is OpenCodeTextMessagePart
            || candidate is OpenCodeFileMessagePart candidateFile
                && optimistic is OpenCodeFileMessagePart optimisticFile
                && string.Equals(candidateFile.Target, optimisticFile.Target, StringComparison.Ordinal);
    }

    private static bool IsEquivalentSubmittedPromptPart(OpenCodeMessagePart candidate, OpenCodeMessagePart optimistic)
    {
        return (candidate, optimistic) switch
        {
            (OpenCodeTextMessagePart candidateText, OpenCodeTextMessagePart optimisticText) =>
                string.Equals(candidateText.Text, optimisticText.Text, StringComparison.Ordinal)
                && candidateText.Format == optimisticText.Format
                && candidateText.IsSynthetic == optimisticText.IsSynthetic,
            (OpenCodeFileMessagePart candidateFile, OpenCodeFileMessagePart optimisticFile) =>
                string.Equals(candidateFile.Target, optimisticFile.Target, StringComparison.Ordinal)
                && string.Equals(candidateFile.MimeType, optimisticFile.MimeType, StringComparison.Ordinal)
                && string.Equals(candidateFile.FileName, optimisticFile.FileName, StringComparison.Ordinal),
            _ => false,
        };
    }

    private LiveMessageSnapshot ApplyLiveRemovalTombstones(LiveMessageSnapshot refreshed, long refreshStartedRevision)
    {
        if (_removedLiveMessageRevisions.Count == 0 && _removedLivePartRevisionsByMessageId.Count == 0)
        {
            return refreshed;
        }

        var messages = new List<OpenCodeMessage>(refreshed.Messages.Count);
        var partIdsByMessageId = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var refreshedMessageIds = new HashSet<string>(StringComparer.Ordinal);
        var caughtUpRemovedMessageIds = new List<string>();
        var caughtUpRemovedPartIds = new List<(string MessageId, string PartId)>();
        foreach (var message in refreshed.Messages)
        {
            refreshedMessageIds.Add(message.Id);
            if (_removedLiveMessageRevisions.ContainsKey(message.Id))
            {
                continue;
            }

            var partIds = GetLivePartIdsSnapshot(message, refreshed.PartIdsByMessageId);
            if (_removedLivePartRevisionsByMessageId.TryGetValue(message.Id, out var removedPartRevisions))
            {
                var originalPartIds = partIds.ToList();
                var parts = message.Parts.ToList();
                var filtered = false;
                for (var index = partIds.Count - 1; index >= 0; index--)
                {
                    if (removedPartRevisions.ContainsKey(partIds[index]))
                    {
                        partIds.RemoveAt(index);
                        if (index < parts.Count)
                        {
                            parts.RemoveAt(index);
                        }

                        filtered = true;
                    }
                }

                foreach (var pair in removedPartRevisions)
                {
                    if (refreshStartedRevision >= pair.Value
                        && !originalPartIds.Contains(pair.Key, StringComparer.Ordinal))
                    {
                        caughtUpRemovedPartIds.Add((message.Id, pair.Key));
                    }
                }

                if (filtered)
                {
                    messages.Add(message with { Parts = new ReadOnlyCollection<OpenCodeMessagePart>(parts) });
                    partIdsByMessageId[message.Id] = partIds;
                    continue;
                }

                messages.Add(message);
                partIdsByMessageId[message.Id] = partIds;
                continue;
            }

            messages.Add(message);
            partIdsByMessageId[message.Id] = partIds;
        }

        foreach (var pair in _removedLiveMessageRevisions)
        {
            if (refreshStartedRevision >= pair.Value && !refreshedMessageIds.Contains(pair.Key))
            {
                caughtUpRemovedMessageIds.Add(pair.Key);
            }
        }

        foreach (var pair in _removedLivePartRevisionsByMessageId)
        {
            if (refreshedMessageIds.Contains(pair.Key))
            {
                continue;
            }

            foreach (var partPair in pair.Value)
            {
                if (refreshStartedRevision >= partPair.Value)
                {
                    caughtUpRemovedPartIds.Add((pair.Key, partPair.Key));
                }
            }
        }

        foreach (var messageId in caughtUpRemovedMessageIds)
        {
            _removedLiveMessageRevisions.Remove(messageId);
        }

        foreach (var (messageId, partId) in caughtUpRemovedPartIds)
        {
            ClearLivePartRemovalTombstone(messageId, partId);
        }

        var mergedMessages = messages.ToReadOnly();
        var window = refreshed.Window;
        if (window is not null && !mergedMessages.SequenceEqual(refreshed.Messages))
        {
            window = window with { Status = OpenCodeTranscriptWindowStatus.Stale };
        }

        return refreshed with
        {
            Messages = mergedMessages,
            PartIdsByMessageId = partIdsByMessageId,
            Window = window,
        };
    }

    private bool HasPendingLiveSseState()
    {
        return _pendingLiveMessageIds.Count > 0 || _pendingLivePartIdsByMessageId.Count > 0;
    }

    private bool IsPendingLiveMessage(string messageId)
    {
        return _pendingLiveMessageIds.Contains(messageId) || _pendingLivePartIdsByMessageId.ContainsKey(messageId);
    }

    private bool ShouldPreserveLiveStateOnRefresh(IReadOnlyList<OpenCodeMessage> refreshedMessages)
    {
        return ShouldPreserveLiveStreamingTextOnRefresh()
            || HasLiveTerminalAssistantReplyNotCaughtUpByRefresh(refreshedMessages)
            || HasLiveReasoningNotCaughtUpByRefresh(refreshedMessages)
            || HasRuntimeTerminalPromptStateNotCaughtUpByRefresh(refreshedMessages);
    }

    private bool HasLiveReasoningNotCaughtUpByRefresh(IReadOnlyList<OpenCodeMessage> refreshedMessages)
    {
        foreach (var liveMessage in _liveMessages)
        {
            var refreshedMessage = refreshedMessages.FirstOrDefault(message => string.Equals(message.Id, liveMessage.Id, StringComparison.Ordinal));
            if (refreshedMessage is null)
            {
                continue;
            }

            var livePartIds = GetLivePartIdsSnapshot(liveMessage, _livePartIdsByMessageId);
            var refreshedPartIds = Enumerable.Range(0, refreshedMessage.Parts.Count)
                .Select(index => index.ToString(CultureInfo.InvariantCulture))
                .ToArray();
            for (var liveIndex = 0; liveIndex < liveMessage.Parts.Count; liveIndex++)
            {
                if (liveMessage.Parts[liveIndex] is not OpenCodeReasoningMessagePart liveReasoning)
                {
                    continue;
                }

                var livePartId = liveIndex < livePartIds.Count
                    ? livePartIds[liveIndex]
                    : liveIndex.ToString(CultureInfo.InvariantCulture);
                var refreshedIndex = FindMatchingPartIndex(
                    refreshedPartIds,
                    refreshedMessage.Parts,
                    livePartId,
                    liveIndex,
                    liveReasoning);
                if (refreshedIndex < 0 || refreshedIndex >= refreshedMessage.Parts.Count)
                {
                    return true;
                }

                if (refreshedMessage.Parts[refreshedIndex] is OpenCodeReasoningMessagePart refreshedReasoning
                    && !IsReasoningPartCaughtUp(refreshedReasoning, liveReasoning))
                {
                    return true;
                }
            }
        }

        return false;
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

    private bool HasRuntimeTerminalPromptStateNotCaughtUpByRefresh(IReadOnlyList<OpenCodeMessage> refreshedMessages)
    {
        foreach (var terminalMessage in _liveMessages.Where(IsRuntimeTerminalPromptMessage))
        {
            if (FindMessageIndex(refreshedMessages, terminalMessage.Id) < 0)
            {
                return true;
            }

            if (TryGetRuntimeTerminalPromptMessageId(terminalMessage, out var promptMessageId)
                && FindMessageIndex(refreshedMessages, promptMessageId) < 0)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsPromptForRuntimeTerminalPromptMessage(string messageId)
    {
        return _liveMessages.Any(message =>
            IsRuntimeTerminalPromptMessage(message)
            && TryGetRuntimeTerminalPromptMessageId(message, out var promptMessageId)
            && string.Equals(promptMessageId, messageId, StringComparison.Ordinal));
    }

    private static bool IsRuntimeTerminalPromptMessage(OpenCodeMessage message)
    {
        return message.Role == OpenCodeMessageRole.Assistant
            && message.Parts.OfType<OpenCodeTextMessagePart>().Any(IsRuntimeTerminalPromptTextPart);
    }

    private static bool TryGetRuntimeTerminalPromptMessageId(OpenCodeMessage message, out string promptMessageId)
    {
        promptMessageId = message.Parts
            .OfType<OpenCodeTextMessagePart>()
            .Select(part => part.Metadata.TryGetValue(RuntimeTerminalPromptMessageIdMetadataKey, out var value) ? value : null)
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? string.Empty;
        return !string.IsNullOrWhiteSpace(promptMessageId);
    }

    private static bool IsRuntimeTerminalPromptTextPart(OpenCodeTextMessagePart part)
    {
        return part.Metadata.TryGetValue(RuntimeTerminalPromptMetadataSourceKey, out var source)
            && (string.Equals(source, RuntimeTerminalPromptErrorSource, StringComparison.Ordinal)
                || string.Equals(source, RuntimeTerminalPromptInterruptedSource, StringComparison.Ordinal));
    }

    private bool TryMergeRuntimeTerminalPromptRows(IReadOnlyList<RuntimeTerminalPromptRowRecord> rows)
    {
        if (rows.Count == 0 || string.IsNullOrWhiteSpace(SessionId))
        {
            return false;
        }

        var merged = false;
        foreach (var row in rows
                     .OrderBy(row => FindMessageIndex(_liveMessages, row.PromptMessageId))
                     .ThenBy(row => string.Equals(row.Kind, "error", StringComparison.Ordinal) ? 0 : 1)
                     .ThenBy(row => row.CreatedAtUtc)
                     .ThenBy(row => row.MessageId, StringComparer.Ordinal))
        {
            if (!TryCreateRuntimeTerminalPromptMessageFromRow(row, out var message))
            {
                continue;
            }

            _liveMessages = UpsertLiveMessage(_liveMessages, message);
            _livePartIdsByMessageId[message.Id] = ["0"];
            merged = true;
        }

        if (merged)
        {
            ApplyLiveTranscriptMutation();
        }

        return merged;
    }

    private bool TryCreateRuntimeTerminalPromptMessageFromRow(RuntimeTerminalPromptRowRecord row, out OpenCodeMessage message)
    {
        message = default!;
        if (row.SchemaVersion != RuntimeTerminalPromptRowsSchemaVersion
            || !string.Equals(row.SessionId, SessionId, StringComparison.Ordinal)
            || !TryParseRuntimeTerminalPromptKind(row.Kind, out var kind)
            || string.IsNullOrWhiteSpace(row.PromptMessageId)
            || string.IsNullOrWhiteSpace(row.MessageId)
            || !string.Equals(row.MessageId, CreateRuntimeTerminalPromptMessageId(kind, row.PromptMessageId), StringComparison.Ordinal)
            || _liveMessages.Any(item => string.Equals(item.Id, row.MessageId, StringComparison.Ordinal)))
        {
            return false;
        }

        var promptIndex = FindMessageIndex(_liveMessages, row.PromptMessageId);
        if (promptIndex < 0 || !IsAssistantReplyExpectedUserMessage(_liveMessages[promptIndex]))
        {
            return false;
        }

        if (TurnAfterPromptContainsTerminalAssistantOutput(_liveMessages, promptIndex))
        {
            return false;
        }

        var safeText = NormalizeRuntimeOwnedErrorText(row.Text);
        if (string.IsNullOrWhiteSpace(safeText)
            || !string.Equals(row.Text, safeText, StringComparison.Ordinal))
        {
            return false;
        }

        var promptCreatedAt = _liveMessages[promptIndex].CreatedAt;
        var createdAt = row.CreatedAtUtc > promptCreatedAt
            ? row.CreatedAtUtc
            : promptCreatedAt.AddTicks(1);
        var source = kind == RuntimePromptTerminalKind.Error
            ? RuntimeTerminalPromptErrorSource
            : RuntimeTerminalPromptInterruptedSource;
        message = new OpenCodeMessage(
            row.MessageId,
            OpenCodeMessageRole.Assistant,
            createdAt,
            [new OpenCodeTextMessagePart(safeText)
            {
                IsSynthetic = true,
                Metadata = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    [RuntimeTerminalPromptMetadataSourceKey] = source,
                    [RuntimeTerminalPromptMessageIdMetadataKey] = row.PromptMessageId,
                },
            }],
            new OpenCodeMessageMetadata(null, null)
            {
                FinishReason = kind == RuntimePromptTerminalKind.Error ? "error" : "interrupted",
            },
            Array.Empty<OpenCodeDiagnosticItem>(),
            OpenCodeMessageActionAvailability.Copy);
        return true;
    }

    private static bool TryParseRuntimeTerminalPromptKind(string? value, out RuntimePromptTerminalKind kind)
    {
        if (string.Equals(value, "error", StringComparison.Ordinal))
        {
            kind = RuntimePromptTerminalKind.Error;
            return true;
        }

        if (string.Equals(value, "interrupted", StringComparison.Ordinal))
        {
            kind = RuntimePromptTerminalKind.Interrupted;
            return true;
        }

        kind = default;
        return false;
    }

    private static bool TurnAfterPromptContainsTerminalAssistantOutput(IReadOnlyList<OpenCodeMessage> messages, int promptIndex)
    {
        for (var index = promptIndex + 1; index < messages.Count; index++)
        {
            var message = messages[index];
            if (message.Role == OpenCodeMessageRole.User && IsAssistantReplyExpectedUserMessage(message))
            {
                return false;
            }

            if (message.Role == OpenCodeMessageRole.Assistant && IsTerminalAssistantTurnMessage(message))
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
        var changed = false;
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
                if (liveMessage.Parts[liveIndex] is OpenCodeReasoningMessagePart)
                {
                    var insertIndex = Math.Min(liveIndex, parts.Count);
                    parts.Insert(insertIndex, liveMessage.Parts[liveIndex]);
                    partIds.Insert(insertIndex, livePartId);
                    changed = true;
                }

                continue;
            }

            if (!TryPreserveLongerLiveTextPart(parts[refreshedIndex], liveMessage.Parts[liveIndex], out var mergedPart))
            {
                continue;
            }

            if (!Equals(parts[refreshedIndex], mergedPart)
                || !string.Equals(partIds[refreshedIndex], livePartId, StringComparison.Ordinal))
            {
                parts[refreshedIndex] = mergedPart;
                partIds[refreshedIndex] = livePartId;
                changed = true;
            }
        }

        return changed
            ? (refreshedMessage with { Parts = new ReadOnlyCollection<OpenCodeMessagePart>(parts) }, partIds)
            : (refreshedMessage, refreshedPartIds.ToList());
    }

    private (OpenCodeMessage Message, List<string> PartIds) PreservePendingLiveState(
        OpenCodeMessage refreshedMessage,
        IReadOnlyList<string> refreshedPartIds,
        OpenCodeMessage liveMessage,
        IReadOnlyList<string> livePartIds)
    {
        if (!IsPendingLiveMessage(liveMessage.Id))
        {
            return (refreshedMessage, refreshedPartIds.ToList());
        }

        var preserveMessageInfo = _pendingLiveMessageIds.Contains(liveMessage.Id);
        _pendingLivePartIdsByMessageId.TryGetValue(liveMessage.Id, out var pendingPartIds);

        var message = preserveMessageInfo
            ? refreshedMessage with
            {
                Role = liveMessage.Role,
                CreatedAt = liveMessage.CreatedAt,
                Metadata = liveMessage.Metadata,
                Diagnostics = MergeRefreshedDiagnostics(refreshedMessage.Diagnostics, liveMessage.Diagnostics),
                AvailableActions = liveMessage.AvailableActions,
            }
            : refreshedMessage;
        var parts = refreshedMessage.Parts.ToList();
        var partIds = refreshedPartIds.ToList();
        for (var liveIndex = 0; liveIndex < liveMessage.Parts.Count; liveIndex++)
        {
            var livePartId = liveIndex < livePartIds.Count
                ? livePartIds[liveIndex]
                : liveIndex.ToString(CultureInfo.InvariantCulture);
            if (pendingPartIds is null || !pendingPartIds.Contains(livePartId))
            {
                continue;
            }

            var refreshedIndex = FindMatchingPartIndex(partIds, parts, livePartId, liveIndex, liveMessage.Parts[liveIndex]);
            if (refreshedIndex >= 0 && refreshedIndex < parts.Count)
            {
                parts[refreshedIndex] = MergePendingLivePart(parts[refreshedIndex], liveMessage.Parts[liveIndex]);
                partIds[refreshedIndex] = livePartId;
                continue;
            }

            var insertIndex = Math.Min(liveIndex, parts.Count);
            parts.Insert(insertIndex, liveMessage.Parts[liveIndex]);
            partIds.Insert(insertIndex, livePartId);
        }

        return (message with { Parts = new ReadOnlyCollection<OpenCodeMessagePart>(parts) }, partIds);
    }

    private void ClearCaughtUpPendingLiveState(
        OpenCodeMessage refreshedMessage,
        IReadOnlyList<string> refreshedPartIds,
        OpenCodeMessage liveMessage,
        IReadOnlyList<string> livePartIds,
        bool isAuthoritativeCompletedFinalOutput)
    {
        if (isAuthoritativeCompletedFinalOutput)
        {
            _pendingLiveMessageIds.Remove(liveMessage.Id);
            _pendingLivePartIdsByMessageId.Remove(liveMessage.Id);
            return;
        }

        if (_pendingLiveMessageIds.Contains(liveMessage.Id)
            && IsMessageInfoCaughtUp(refreshedMessage, liveMessage))
        {
            _pendingLiveMessageIds.Remove(liveMessage.Id);
        }

        if (!_pendingLivePartIdsByMessageId.TryGetValue(liveMessage.Id, out var pendingPartIds))
        {
            return;
        }

        var caughtUpPartIds = new List<string>();
        for (var liveIndex = 0; liveIndex < liveMessage.Parts.Count; liveIndex++)
        {
            var livePartId = liveIndex < livePartIds.Count
                ? livePartIds[liveIndex]
                : liveIndex.ToString(CultureInfo.InvariantCulture);
            if (!pendingPartIds.Contains(livePartId))
            {
                continue;
            }

            var refreshedIndex = FindMatchingPartIndex(
                refreshedPartIds,
                refreshedMessage.Parts,
                livePartId,
                liveIndex,
                liveMessage.Parts[liveIndex]);
            if (refreshedIndex < 0 || refreshedIndex >= refreshedMessage.Parts.Count)
            {
                continue;
            }

            if (IsPartCaughtUp(refreshedMessage.Parts[refreshedIndex], liveMessage.Parts[liveIndex]))
            {
                caughtUpPartIds.Add(livePartId);
            }
        }

        foreach (var partId in caughtUpPartIds)
        {
            pendingPartIds.Remove(partId);
        }

        if (pendingPartIds.Count == 0)
        {
            _pendingLivePartIdsByMessageId.Remove(liveMessage.Id);
        }
    }

    private static int FindMatchingPartIndex(
        IReadOnlyList<string> partIds,
        IReadOnlyList<OpenCodeMessagePart> parts,
        string livePartId,
        int liveIndex,
        OpenCodeMessagePart livePart)
    {
        var refreshedIndex = partIds.ToList().FindIndex(id => string.Equals(id, livePartId, StringComparison.Ordinal));
        if (refreshedIndex < 0 && liveIndex < parts.Count && HasSameTextPartKind(parts[liveIndex], livePart))
        {
            refreshedIndex = liveIndex;
        }

        return refreshedIndex;
    }

    private static bool IsMessageInfoCaughtUp(OpenCodeMessage refreshedMessage, OpenCodeMessage liveMessage)
    {
        return refreshedMessage.Role == liveMessage.Role
            && refreshedMessage.CreatedAt == liveMessage.CreatedAt
            && Equals(refreshedMessage.Metadata, liveMessage.Metadata)
            && HasCaughtUpDiagnostics(refreshedMessage.Diagnostics, liveMessage.Diagnostics)
            && refreshedMessage.AvailableActions == liveMessage.AvailableActions;
    }

    private static bool HasCaughtUpDiagnostics(
        IReadOnlyList<OpenCodeDiagnosticItem> refreshedDiagnostics,
        IReadOnlyList<OpenCodeDiagnosticItem> liveDiagnostics)
    {
        if (liveDiagnostics.Count == 0)
        {
            return true;
        }

        return liveDiagnostics.All(liveDiagnostic => refreshedDiagnostics.Contains(liveDiagnostic));
    }

    private static IReadOnlyList<OpenCodeDiagnosticItem> MergeRefreshedDiagnostics(
        IReadOnlyList<OpenCodeDiagnosticItem> refreshedDiagnostics,
        IReadOnlyList<OpenCodeDiagnosticItem> liveDiagnostics)
    {
        if (liveDiagnostics.Count == 0)
        {
            return refreshedDiagnostics;
        }

        if (refreshedDiagnostics.Count == 0)
        {
            return liveDiagnostics;
        }

        return refreshedDiagnostics
            .Concat(liveDiagnostics.Where(liveDiagnostic => !refreshedDiagnostics.Contains(liveDiagnostic)))
            .ToArray();
    }

    private static bool IsPartCaughtUp(OpenCodeMessagePart refreshedPart, OpenCodeMessagePart livePart)
    {
        return (refreshedPart, livePart) switch
        {
            (OpenCodeTextMessagePart refreshedText, OpenCodeTextMessagePart liveText) => refreshedText.Text.Length >= liveText.Text.Length
                && refreshedText.Format == liveText.Format
                && refreshedText.IsSynthetic == liveText.IsSynthetic
                && MetadataEquals(refreshedText.Metadata, liveText.Metadata),
            (OpenCodeReasoningMessagePart refreshedReasoning, OpenCodeReasoningMessagePart liveReasoning) => IsReasoningPartCaughtUp(refreshedReasoning, liveReasoning),
            (OpenCodeToolMessagePart refreshedTool, OpenCodeToolMessagePart liveTool) => ToolPartEquals(refreshedTool, liveTool),
            _ => Equals(refreshedPart, livePart),
        };
    }

    private static bool IsReasoningPartCaughtUp(
        OpenCodeReasoningMessagePart refreshedReasoning,
        OpenCodeReasoningMessagePart liveReasoning)
    {
        return refreshedReasoning.Text.Length >= liveReasoning.Text.Length
            && refreshedReasoning.Format == liveReasoning.Format
            && (liveReasoning.StartedAt is null || refreshedReasoning.StartedAt == liveReasoning.StartedAt)
            && (liveReasoning.CompletedAt is null || refreshedReasoning.CompletedAt == liveReasoning.CompletedAt);
    }

    private static bool IsTaskToolPart(OpenCodeToolMessagePart toolPart)
    {
        return OpenCodeToolIdentity.Is(toolPart.ToolName, "task");
    }

    private bool ShouldQueueMissingTaskMetadataRepair(OpenCodeMessagePart part)
    {
        return part is OpenCodeToolMessagePart toolPart
            && IsTaskToolPart(toolPart)
            && IsActiveToolStatus(toolPart.Status)
            && !TryGetTaskToolMetadataIdentity(toolPart, SessionId, out _, out _);
    }

    private static bool IsActiveToolStatus(OpenCodeToolStatus status)
    {
        return status is OpenCodeToolStatus.Pending or OpenCodeToolStatus.Running;
    }

    private static bool TryGetTaskToolMetadataIdentity(
        OpenCodeToolMessagePart toolPart,
        string? expectedParentSessionId,
        out string sessionId,
        out string parentSessionId)
    {
        sessionId = string.Empty;
        parentSessionId = string.Empty;
        var facts = toolPart.PresentationFacts;
        if (facts is null
            || facts.TaskMetadataMalformed
            || facts.TaskMetadataBackground == true
            || string.IsNullOrWhiteSpace(facts.TaskChildSessionId))
        {
            return false;
        }

        var normalizedExpectedParentSessionId = string.IsNullOrWhiteSpace(expectedParentSessionId)
            ? null
            : expectedParentSessionId.Trim();
        var normalizedParentSessionId = string.IsNullOrWhiteSpace(facts.TaskParentSessionId)
            ? normalizedExpectedParentSessionId
            : facts.TaskParentSessionId.Trim();
        if (string.IsNullOrWhiteSpace(normalizedParentSessionId)
            || normalizedExpectedParentSessionId is not null
                && !string.Equals(normalizedParentSessionId, normalizedExpectedParentSessionId, StringComparison.Ordinal))
        {
            return false;
        }

        var normalizedChildSessionId = facts.TaskChildSessionId.Trim();
        if (string.Equals(normalizedChildSessionId, normalizedParentSessionId, StringComparison.Ordinal))
        {
            return false;
        }

        sessionId = normalizedChildSessionId;
        parentSessionId = normalizedParentSessionId;
        return true;
    }

    private OpenCodeMessagePart MergePendingLivePart(OpenCodeMessagePart refreshedPart, OpenCodeMessagePart livePart)
    {
        return (refreshedPart, livePart) switch
        {
            (OpenCodeTextMessagePart refreshedText, OpenCodeTextMessagePart liveText)
                when refreshedText.Text.Length > liveText.Text.Length => liveText with { Text = refreshedText.Text },
            (OpenCodeReasoningMessagePart refreshedReasoning, OpenCodeReasoningMessagePart liveReasoning) => MergeReasoningParts(liveReasoning, refreshedReasoning),
            (OpenCodeToolMessagePart refreshedTool, OpenCodeToolMessagePart liveTool)
                when TryMergeRouteRicherTaskToolMetadata(refreshedTool, liveTool, out var mergedTool) => mergedTool,
            _ => livePart,
        };
    }

    private bool TryMergeRouteRicherTaskToolMetadata(
        OpenCodeToolMessagePart refreshedTool,
        OpenCodeToolMessagePart liveTool,
        out OpenCodeToolMessagePart mergedTool)
    {
        mergedTool = liveTool;
        if (!IsTaskToolPart(refreshedTool)
            || !IsTaskToolPart(liveTool)
            || !string.Equals(refreshedTool.CallId, liveTool.CallId, StringComparison.Ordinal)
            || !TryGetTaskToolMetadataIdentity(refreshedTool, SessionId, out _, out _)
            || TryGetTaskToolMetadataIdentity(liveTool, SessionId, out _, out _)
            || !refreshedTool.Details.TryGetValue("metadata", out var metadataText)
            || string.IsNullOrWhiteSpace(metadataText))
        {
            return false;
        }

        var details = new Dictionary<string, string>(liveTool.Details, StringComparer.OrdinalIgnoreCase);
        foreach (var detail in refreshedTool.Details)
        {
            if (string.Equals(detail.Key, "metadata", StringComparison.OrdinalIgnoreCase)
                || string.IsNullOrWhiteSpace(detail.Value))
            {
                continue;
            }

            details.TryAdd(detail.Key, detail.Value);
        }

        details["metadata"] = metadataText;
        var refreshedFacts = refreshedTool.PresentationFacts;
        var liveFacts = liveTool.PresentationFacts ?? new OpenCodeToolPresentationFacts();
        mergedTool = liveTool with
        {
            Details = new ReadOnlyDictionary<string, string>(details),
            PresentationFacts = refreshedFacts is null
                ? liveFacts
                : liveFacts with
                {
                    TaskChildSessionId = refreshedFacts.TaskChildSessionId,
                    TaskParentSessionId = refreshedFacts.TaskParentSessionId,
                    TaskChildTurnMessageId = refreshedFacts.TaskChildTurnMessageId,
                    TaskMetadataTitle = refreshedFacts.TaskMetadataTitle,
                    TaskMetadataDescription = refreshedFacts.TaskMetadataDescription,
                    TaskMetadataAgent = refreshedFacts.TaskMetadataAgent,
                    TaskMetadataModel = refreshedFacts.TaskMetadataModel,
                    TaskMetadataBackground = refreshedFacts.TaskMetadataBackground,
                    TaskMetadataMalformed = refreshedFacts.TaskMetadataMalformed,
                },
        };
        RecordTaskMetadataTransitionFromParsedToolPart(
            "refresh.merge",
            "route-metadata-adopted",
            null,
            null,
            mergedTool);
        return true;
    }

    private static bool MetadataEquals(IReadOnlyDictionary<string, string> left, IReadOnlyDictionary<string, string> right)
    {
        return left.Count == right.Count
            && left.All(pair => right.TryGetValue(pair.Key, out var value) && string.Equals(value, pair.Value, StringComparison.Ordinal));
    }

    private static bool ToolPartEquals(OpenCodeToolMessagePart left, OpenCodeToolMessagePart right)
    {
        return string.Equals(left.CallId, right.CallId, StringComparison.Ordinal)
            && string.Equals(left.ToolName, right.ToolName, StringComparison.Ordinal)
            && left.Status == right.Status
            && string.Equals(left.Title, right.Title, StringComparison.Ordinal)
            && string.Equals(left.Summary, right.Summary, StringComparison.Ordinal)
            && string.Equals(left.ErrorText, right.ErrorText, StringComparison.Ordinal)
            && string.Equals(left.Input, right.Input, StringComparison.Ordinal)
            && MetadataEquals(left.Details, right.Details)
            && Equals(left.DisplayDescriptor, right.DisplayDescriptor);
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
            case (OpenCodeReasoningMessagePart refreshedReasoning, OpenCodeReasoningMessagePart liveReasoning):
                mergedPart = MergeRefreshedReasoningPartPreservingLiveTiming(refreshedReasoning, liveReasoning);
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
        return await LoadTranscriptWindowSnapshotAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<UpstreamSessionStatus> LoadSessionStatusAsync(CancellationToken cancellationToken, string? targetSessionId = null)
    {
        using var document = await SendAndReadDocumentAsync(HttpMethod.Get, "/session/status", null, cancellationToken).ConfigureAwait(false);
        if (!document.RootElement.TryGetProperty(targetSessionId ?? SessionId, out var value)
            || !TryParseUpstreamStatus(value, out var status))
        {
            return IdleStatus;
        }

        return status;
    }

    private async Task<TodoItemsLoadResult> FetchTodoItemsAsync(
        string sessionId,
        OpenCodeRuntimeRouteSupport routeState,
        CancellationToken cancellationToken)
    {
        if (IsRouteUnsupported(routeState))
        {
            return new TodoItemsLoadResult(Array.Empty<OpenCodeTodoItem>(), null);
        }

        using var document = await SendAndReadOptionalDocumentAsync(
            HttpMethod.Get,
            $"/session/{Uri.EscapeDataString(sessionId)}/todo",
            null,
            cancellationToken).ConfigureAwait(false);
        if (document is null)
        {
            return new TodoItemsLoadResult(Array.Empty<OpenCodeTodoItem>(), OpenCodeRuntimeRouteSupport.Unsupported);
        }

        var items = ParseTodoItems(document.RootElement);
        return new TodoItemsLoadResult(items, OpenCodeRuntimeRouteSupport.Supported);
    }

    private async Task<ChildSessionReferencesLoadResult> FetchChildSessionReferencesAsync(
        string sessionId,
        OpenCodeRuntimeRouteSupport routeState,
        bool failClosed,
        CancellationToken cancellationToken)
    {
        var routeObservation = _serverLease?.GlobalEventHub?.CaptureRouteObservation();
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return new ChildSessionReferencesLoadResult(Array.Empty<OpenCodeSessionReference>(), null, null, StartCatalogSubscription: false, RouteObservation: routeObservation);
        }

        if (IsRouteUnsupported(routeState))
        {
            if (failClosed)
            {
                throw new NotSupportedException("The active OpenCode runtime does not expose child session listing.");
            }

            return new ChildSessionReferencesLoadResult(Array.Empty<OpenCodeSessionReference>(), null, null, StartCatalogSubscription: false, RouteObservation: routeObservation);
        }

        using var document = await SendAndReadOptionalDocumentAsync(
            HttpMethod.Get,
            $"/session/{Uri.EscapeDataString(sessionId.Trim())}/children",
            null,
            cancellationToken).ConfigureAwait(false);
        if (document is null)
        {
            if (failClosed)
            {
                throw new NotSupportedException("The active OpenCode runtime does not expose child session listing.");
            }

            return new ChildSessionReferencesLoadResult(
                Array.Empty<OpenCodeSessionReference>(),
                null,
                OpenCodeRuntimeRouteSupport.Unsupported,
                StartCatalogSubscription: false,
                RouteObservation: routeObservation);
        }

        return new ChildSessionReferencesLoadResult(
            ParseSessionReferences(document.RootElement, sessionId.Trim(), null, null, _requestWorkspacePath, _workspaceIdentityComparer, _usesExplicitServerWorkspacePath),
            OpenCodeRuntimeRouteSupport.Supported,
            OpenCodeRuntimeRouteSupport.Supported,
            StartCatalogSubscription: true,
            RouteObservation: routeObservation);
    }

    private async Task<IReadOnlyList<OpenCodeSessionReference>> LoadChildSessionReferencesAsync(
        string sessionId,
        bool failClosed,
        CancellationToken cancellationToken)
    {
        var result = await FetchChildSessionReferencesAsync(sessionId, _routeSupport.ChildSessions, failClosed, cancellationToken).ConfigureAwait(false);
        if (result.SessionCatalogRouteState is { } sessionCatalogRouteState)
        {
            SetRouteState(RuntimeRoute.SessionCatalog, sessionCatalogRouteState);
        }

        if (result.ChildSessionsRouteState is { } childSessionRouteState)
        {
            SetRouteState(RuntimeRoute.ChildSessions, childSessionRouteState);
        }

        if (result.StartCatalogSubscription)
        {
            await StartCatalogGlobalEventSubscriptionIfNeededAsync(cancellationToken).ConfigureAwait(false);
        }

        if (result.RouteObservation is { } routeObservation
            && _serverLease?.GlobalEventHub is { } globalEventHub)
        {
            globalEventHub.ReplaceChildRoutes(
                _requestWorkspacePath,
                sessionId,
                result.References.Select(static child => child.SessionId),
                routeObservation);
        }

        return result.References;
    }

    private async Task<IReadOnlyList<OpenCodeTodoItem>> LoadTodoItemsAsync(CancellationToken cancellationToken)
    {
        var result = await FetchTodoItemsAsync(SessionId, _routeSupport.TaskProgress, cancellationToken).ConfigureAwait(false);
        if (result.RouteState is { } routeState)
        {
            SetRouteState(RuntimeRoute.TaskProgress, routeState);
        }

        return result.Items;
    }

    private async Task<IReadOnlyList<OpenCodeTranscriptWorkBoundary>?> LoadAuthoritativeWorkBoundariesAsync(CancellationToken cancellationToken)
    {
        using var result = await FetchAuthoritativeWorkBoundaryDocumentAsync(SessionId, _routeSupport.AuthoritativeWorkBoundary, cancellationToken).ConfigureAwait(false);
        if (result.RouteState is { } routeState)
        {
            SetRouteState(RuntimeRoute.AuthoritativeWorkBoundary, routeState);
        }

        return ParseLoadedAuthoritativeWorkBoundaries(result.Document);
    }

    private async Task<AuthoritativeWorkBoundaryDocumentLoadResult> FetchAuthoritativeWorkBoundaryDocumentAsync(
        string sessionId,
        OpenCodeRuntimeRouteSupport routeState,
        CancellationToken cancellationToken)
    {
        if (IsRouteUnsupported(routeState))
        {
            RecordDiagnosticEvent("turns", null, true, "skipped-unsupported", null, null, null, null);
            return new AuthoritativeWorkBoundaryDocumentLoadResult(null, null);
        }

        try
        {
            var document = await SendAndReadOptionalDocumentAsync(
                HttpMethod.Get,
                $"/session/{Uri.EscapeDataString(sessionId)}/turns",
                null,
                cancellationToken).ConfigureAwait(false);
            if (document is null)
            {
                RecordDiagnosticEvent("turns", null, true, "route-unsupported", null, null, null, null);
                return new AuthoritativeWorkBoundaryDocumentLoadResult(null, OpenCodeRuntimeRouteSupport.Unsupported);
            }

            return new AuthoritativeWorkBoundaryDocumentLoadResult(document, null);
        }
        catch (JsonException)
        {
            RecordDiagnosticEvent("turns", null, true, "invalid-json", null, null, null, null);
            return new AuthoritativeWorkBoundaryDocumentLoadResult(null, OpenCodeRuntimeRouteSupport.Unknown);
        }
        catch (HttpRequestException ex)
        {
            RecordDiagnosticEvent("turns", null, true, $"request-failed:{ex.GetType().Name}", null, null, null, null);
            return new AuthoritativeWorkBoundaryDocumentLoadResult(null, OpenCodeRuntimeRouteSupport.Unknown);
        }
        catch (InvalidOperationException ex)
        {
            RecordDiagnosticEvent("turns", null, true, $"request-failed:{ex.GetType().Name}", null, null, null, null);
            return new AuthoritativeWorkBoundaryDocumentLoadResult(null, OpenCodeRuntimeRouteSupport.Unknown);
        }
    }

    private async Task<JsonDocument?> LoadAuthoritativeWorkBoundaryDocumentAsync(CancellationToken cancellationToken)
    {
        var result = await FetchAuthoritativeWorkBoundaryDocumentAsync(SessionId, _routeSupport.AuthoritativeWorkBoundary, cancellationToken).ConfigureAwait(false);
        if (result.RouteState is { } routeState)
        {
            SetRouteState(RuntimeRoute.AuthoritativeWorkBoundary, routeState);
        }

        return result.Document;
    }

    private async Task ApplyDeferredCatalogSubscriptionAsync(bool shouldStart, CancellationToken cancellationToken)
    {
        if (shouldStart)
        {
            await StartCatalogGlobalEventSubscriptionIfNeededAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private IReadOnlyList<OpenCodeTranscriptWorkBoundary>? ParseLoadedAuthoritativeWorkBoundaries(
        JsonDocument? document,
        IReadOnlyList<OpenCodeMessage>? messages = null,
        bool notifyRouteStateChanges = true)
    {
        if (document is null)
        {
            return null;
        }

        if (!TryParseAuthoritativeWorkBoundaries(document.RootElement, messages ?? Messages, out var boundaries))
        {
            MarkAuthoritativeWorkBoundaryFactsInvalid(notifyRouteStateChanges);
            RecordDiagnosticEvent("turns", null, true, "facts-invalid", null, null, null, null);
            return null;
        }

        MarkAuthoritativeWorkBoundaryRouteSupported(notifyRouteStateChanges);
        RecordDiagnosticEvent("turns", null, true, $"loaded:{boundaries.Count.ToString(CultureInfo.InvariantCulture)}", null, null, null, null);
        return boundaries;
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

    private bool TryCarryForwardPriorCompletedWorkBoundariesForPendingSubmit(
        IReadOnlyList<OpenCodeTranscriptWorkBoundary> priorWorkBoundaries,
        IReadOnlyList<OpenCodeMessage> messages,
        out IReadOnlyList<OpenCodeTranscriptWorkBoundary> carriedWorkBoundaries,
        out int retainedCount,
        out int droppedCount,
        out string dropReason)
    {
        carriedWorkBoundaries = Array.Empty<OpenCodeTranscriptWorkBoundary>();
        retainedCount = 0;
        droppedCount = 0;
        dropReason = "none";
        if (priorWorkBoundaries.Count == 0 || !TryGetActivePendingSubmittedPromptBoundaryIndex(messages, out var pendingPromptIndex))
        {
            return false;
        }

        var messagesById = messages.ToDictionary(message => message.Id, StringComparer.Ordinal);
        var indexById = messages
            .Select((message, index) => new { message.Id, Index = index })
            .ToDictionary(item => item.Id, item => item.Index, StringComparer.Ordinal);
        var retained = new List<OpenCodeTranscriptWorkBoundary>();
        foreach (var boundary in priorWorkBoundaries)
        {
            if (IsValidCarriedCompletedWorkBoundary(boundary, messagesById, indexById, pendingPromptIndex))
            {
                retained.Add(boundary);
            }
            else
            {
                droppedCount++;
            }
        }

        retainedCount = retained.Count;
        carriedWorkBoundaries = retained.ToReadOnly();
        dropReason = droppedCount == 0 ? "none" : "invalid-prior-boundary";
        return retained.Count > 0 || droppedCount > 0;
    }

    private bool TryGetActivePendingSubmittedPromptBoundaryIndex(IReadOnlyList<OpenCodeMessage> messages, out int pendingPromptIndex)
    {
        pendingPromptIndex = -1;
        if (string.IsNullOrWhiteSpace(_latestSubmittedPromptMessageId))
        {
            return false;
        }

        pendingPromptIndex = FindMessageIndex(messages, _latestSubmittedPromptMessageId);
        if (pendingPromptIndex < 0)
        {
            return false;
        }

        if (_optimisticRollbackMessageIds.Contains(_latestSubmittedPromptMessageId)
            || _upstreamBusy
            || IsLiveTranscriptState(State))
        {
            return true;
        }

        var assistantMessages = messages
            .Skip(pendingPromptIndex + 1)
            .Where(message => message.Role == OpenCodeMessageRole.Assistant)
            .ToArray();
        return assistantMessages.Length == 0 || !HasTerminalAssistantTurnMessage(assistantMessages);
    }

    private static bool IsValidCarriedCompletedWorkBoundary(
        OpenCodeTranscriptWorkBoundary boundary,
        IReadOnlyDictionary<string, OpenCodeMessage> messagesById,
        IReadOnlyDictionary<string, int> indexById,
        int pendingPromptIndex)
    {
        if (!boundary.IsComplete
            || string.IsNullOrWhiteSpace(boundary.FinalOutputMessageId)
            || !messagesById.TryGetValue(boundary.StartMessageId, out var startMessage)
            || startMessage.Role != OpenCodeMessageRole.User
            || !messagesById.TryGetValue(boundary.FinalOutputMessageId, out var finalMessage)
            || finalMessage.Role == OpenCodeMessageRole.User
            || !IsTerminalAssistantTurnMessage(finalMessage))
        {
            return false;
        }

        var startIndex = indexById[boundary.StartMessageId];
        var finalIndex = indexById[boundary.FinalOutputMessageId];
        if (startIndex >= pendingPromptIndex || finalIndex >= pendingPromptIndex || finalIndex <= startIndex)
        {
            return false;
        }

        if (!ValidateOperationalMessageIds(boundary.IntermediateMessageIds, messagesById, indexById, startIndex, finalIndex)
            || !ValidateCompactionBoundaryMessageIds(boundary.CompactionBoundaryMessageIds, messagesById, indexById, startIndex, finalIndex))
        {
            return false;
        }

        if (boundary.IntermediateMessageIds.Any(id => indexById[id] >= pendingPromptIndex)
            || boundary.CompactionBoundaryMessageIds.Any(id => indexById[id] >= pendingPromptIndex))
        {
            return false;
        }

        if (boundary.CompactionCollapse is { } compaction)
        {
            if (!HasConsistentStreamingBoundaryMessages(boundary, messagesById)
                || !ValidateOperationalMessageIds(compaction.PreCompactionMessageIds, messagesById, indexById, startIndex, finalIndex)
                || !ValidateOperationalMessageIds(compaction.PostCompactionMessageIds, messagesById, indexById, startIndex, finalIndex)
                || !ValidatePromptMessageIds(compaction.SyntheticPromptMessageIds, messagesById, indexById, startIndex, finalIndex)
                || !ValidatePromptMessageIds(compaction.ReplayPromptMessageIds, messagesById, indexById, startIndex, finalIndex)
                || !HasValidFinalOutputParent(boundary.StartMessageId, boundary.FinalOutputMessageId!, compaction, messagesById, indexById, startIndex, finalIndex))
            {
                return false;
            }
        }
        else if (!HasValidFinalOutputParent(boundary.StartMessageId, boundary.FinalOutputMessageId!, null, messagesById, indexById, startIndex, finalIndex))
        {
            return false;
        }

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
        if (string.IsNullOrWhiteSpace(compactionMessageId)
            || string.IsNullOrWhiteSpace(summaryMessageId)
            || string.IsNullOrWhiteSpace(summaryPreview)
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

    private async Task<bool> TryApplyTodoUpdatedAsync(JsonElement properties, CancellationToken cancellationToken)
    {
        if (!TryGetTodoPayload(properties, out var payload))
        {
            return false;
        }

        var todoItems = ParseTodoItems(payload);
        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            TodoItems = todoItems;
            SetRouteState(RuntimeRoute.TaskProgress, OpenCodeRuntimeRouteSupport.Supported, notify: false);
            Capabilities = Capabilities with
            {
                SupportsTaskProgress = HasActiveSession && IsRouteSupported(_routeSupport.TaskProgress),
                TaskProgressRouteState = _routeSupport.TaskProgress,
                TodoItems = TodoItems,
            };
            return true;
        }
        finally
        {
            _stateLock.Release();
        }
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

    private async Task<PendingApprovalLoadResult> LoadPendingApprovalAsync(
        CancellationToken cancellationToken,
        long? expectedOperatorStateRevision = null,
        bool suppressRoutedChildApprovalReuse = false,
        string? targetSessionId = null,
        bool allowPersistedReuse = true)
    {
        using var document = await SendAndReadDocumentAsync(HttpMethod.Get, "/permission", null, cancellationToken).ConfigureAwait(false);
        var requests = new List<OpenCodeApprovalRequest>();
        OpenCodeApprovalRequest? activeRequest = null;
        foreach (var item in document.RootElement.EnumerateArray())
        {
            var requestSessionId = item.GetProperty("sessionID").GetString();
            if (string.IsNullOrWhiteSpace(requestSessionId))
            {
                continue;
            }

            var request = new OpenCodeApprovalRequest(
                item.GetProperty("id").GetString()!,
                requestSessionId.Trim(),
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

            requests.Add(request);
            if (activeRequest is null && string.Equals(request.SessionId, targetSessionId ?? SessionId, StringComparison.Ordinal))
            {
                activeRequest = request;
            }
        }

        UpdateInteractionRequestRevisions(requests, questions: null);
        var requestsToReuse = new List<OpenCodeApprovalRequest>();
        if (activeRequest is not null)
        {
            requestsToReuse.Add(activeRequest);
        }

        foreach (var routedRequest in suppressRoutedChildApprovalReuse
                     ? Array.Empty<OpenCodeApprovalRequest>()
                     : SelectSafeRoutedChildApprovals(requests))
        {
            if (requestsToReuse.All(existing => !SameRoutedApprovalRequest(existing, routedRequest)))
            {
                requestsToReuse.Add(routedRequest);
            }
        }

        foreach (var request in allowPersistedReuse ? requestsToReuse : [])
        {
            if (!await TryReusePersistedAlwaysApprovalAsync(request, expectedOperatorStateRevision, cancellationToken).ConfigureAwait(false))
            {
                continue;
            }

            requests.RemoveAll(candidate => SameRoutedApprovalRequest(candidate, request));
            if (activeRequest is not null && SameRoutedApprovalRequest(activeRequest, request))
            {
                activeRequest = null;
            }
        }

        return new PendingApprovalLoadResult(activeRequest, requests.ToReadOnly());
    }

    private async Task<bool> TryReusePersistedAlwaysApprovalAsync(
        OpenCodeApprovalRequest request,
        long? expectedOperatorStateRevision,
        CancellationToken cancellationToken)
    {
        if (!IsSafePendingApprovalForReuse(request)
            || !IsCurrentOperatorStateRevision(expectedOperatorStateRevision))
        {
            return false;
        }

        var records = await LoadApprovalHistoryRecordsAsync(request.SessionId, cancellationToken).ConfigureAwait(false);
        var matchingGrant = records.LastOrDefault(record => IsReusableAlwaysApprovalGrant(record, request));
        if (matchingGrant is null)
        {
            return false;
        }

        if (!IsCurrentOperatorStateRevision(expectedOperatorStateRevision)
            || !IsStillSafePendingApprovalForReuse(request))
        {
            return false;
        }

        var reusedDecision = new OpenCodeApprovalDecision(
            request.RequestId,
            OpenCodeApprovalReply.Always,
            $"Automatically reused matching session grant from {matchingGrant.RequestId}");
        InteractionResponseKey? responseClaim = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            responseClaim = await ClaimInteractionResponseAsync(
                "permission",
                request.SessionId,
                request.RequestId,
                cancellationToken,
                requirePending: false).ConfigureAwait(false);
            await SendAsync(HttpMethod.Post, $"/permission/{request.RequestId}/reply", new
            {
                reply = MapApprovalReplyToSidecarReply(OpenCodeApprovalReply.Always),
                message = string.Empty,
            }, _disposeCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            var resolved = false;
            if (responseClaim is { } claim
                && await ReconcileCancelledInteractionResponseAsync(claim).ConfigureAwait(false))
            {
                await RecordApprovalDecisionAsync(request, reusedDecision, CancellationToken.None).ConfigureAwait(false);
                resolved = true;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            return resolved;
        }
        catch
        {
            if (responseClaim is { } claim
                && await ReconcileCancelledInteractionResponseAsync(claim).ConfigureAwait(false)
                && _terminalRuntimeFailure is null)
            {
                await RecordApprovalDecisionAsync(request, reusedDecision, CancellationToken.None).ConfigureAwait(false);
                return true;
            }

            return false;
        }

        await RecordApprovalDecisionAsync(
            request,
            reusedDecision,
            CancellationToken.None).ConfigureAwait(false);
        return true;
    }

    private bool IsCurrentOperatorStateRevision(long? expectedOperatorStateRevision)
    {
        return expectedOperatorStateRevision is null
            || Volatile.Read(ref _operatorStateRevision) == expectedOperatorStateRevision.Value;
    }

    private bool IsStillSafePendingApprovalForReuse(OpenCodeApprovalRequest request)
    {
        return string.Equals(request.SessionId, SessionId, StringComparison.Ordinal)
            || SelectSafeRoutedChildApprovals([request]).Any(candidate => SameRoutedApprovalRequest(candidate, request));
    }

    private static bool IsReusableAlwaysApprovalGrant(OpenCodeApprovalHistoryRecord record, OpenCodeApprovalRequest request)
    {
        return record.Status == OpenCodeApprovalRecordStatus.AlwaysAllowed
               && record.Reply == OpenCodeApprovalReply.Always
               && string.Equals(record.SessionId, request.SessionId, StringComparison.Ordinal)
               && string.Equals(record.Permission, request.Permission, StringComparison.Ordinal)
               && ApprovalPatternsEqual(record.Patterns, request.Patterns);
    }

    private static bool IsSafePendingApprovalForReuse(OpenCodeApprovalRequest request)
    {
        return !string.IsNullOrWhiteSpace(request.RequestId)
               && !string.IsNullOrWhiteSpace(request.SessionId)
               && !string.IsNullOrWhiteSpace(request.Permission)
               && request.Patterns is not null
               && request.Patterns.Count <= MaxApprovalHistoryPatterns
               && IsSafeApprovalHistoryText(request.RequestId)
               && IsSafeApprovalHistoryText(request.SessionId)
               && IsSafeApprovalHistoryText(request.Permission)
               && request.Patterns.All(pattern => !string.IsNullOrWhiteSpace(pattern) && IsSafeApprovalHistoryText(pattern))
               && IsSafeApprovalHistoryText(request.ToolCallId)
               && IsSafeApprovalHistoryText(request.MessageId);
    }

    private static bool ApprovalPatternsEqual(IReadOnlyList<string> grantPatterns, IReadOnlyList<string> requestPatterns)
    {
        if (grantPatterns.Count != requestPatterns.Count)
        {
            return false;
        }

        for (var index = 0; index < grantPatterns.Count; index++)
        {
            if (!string.Equals(grantPatterns[index], requestPatterns[index], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private async Task<PendingQuestionLoadResult> LoadPendingQuestionAsync(CancellationToken cancellationToken, string? targetSessionId = null)
    {
        using var document = await SendAndReadDocumentAsync(HttpMethod.Get, "/question", null, cancellationToken).ConfigureAwait(false);
        var requests = new List<OpenCodeQuestionRequest>();
        OpenCodeQuestionRequest? activeRequest = null;
        foreach (var item in document.RootElement.EnumerateArray())
        {
            var requestSessionId = item.GetProperty("sessionID").GetString();
            if (string.IsNullOrWhiteSpace(requestSessionId))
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

            var request = new OpenCodeQuestionRequest(
                item.GetProperty("id").GetString()!,
                requestSessionId.Trim(),
                questions,
                item.TryGetProperty("tool", out var tool) && tool.ValueKind == JsonValueKind.Object && tool.TryGetProperty("callID", out var callId)
                    ? callId.GetString()
                    : null,
                item.TryGetProperty("tool", out tool) && tool.ValueKind == JsonValueKind.Object && tool.TryGetProperty("messageID", out var messageId)
                    ? messageId.GetString()
                    : null);

            requests.Add(request);
            if (activeRequest is null && string.Equals(request.SessionId, targetSessionId ?? SessionId, StringComparison.Ordinal))
            {
                activeRequest = request;
            }
        }

        return new PendingQuestionLoadResult(activeRequest, requests.ToReadOnly());
    }

    private async Task<OpenCodeSessionCapabilities> LoadCapabilitiesAsync(CancellationToken cancellationToken)
    {
        var bootstrapFacts = await LoadRuntimeBootstrapFactsAsync(cancellationToken).ConfigureAwait(false);
        _runtimeBootstrapFacts = bootstrapFacts;
        _routeSupport.Set(RuntimeRoute.ProviderList, bootstrapFacts.ProviderRouteState);
        _routeSupport.Set(RuntimeRoute.AgentList, bootstrapFacts.AgentRouteState);
        _routeSupport.Set(RuntimeRoute.CommandList, bootstrapFacts.CommandRouteState);

        var models = bootstrapFacts.Models;
        var agents = bootstrapFacts.Agents;
        var commands = bootstrapFacts.CommandRouteState == OpenCodeRuntimeRouteSupport.Supported
            ? bootstrapFacts.Commands
            : Array.Empty<OpenCodeCommandOption>();
        var currentSelection = ResolveCurrentModelSelection(Array.Empty<OpenCodeMessage>(), Capabilities with
        {
            AvailableModels = new ReadOnlyCollection<OpenCodeModelOption>(models.ToList()),
        });
        var selected = currentSelection is null
            ? null
            : models.FirstOrDefault(option => IsSameModel(option, currentSelection));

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
            SupportsSlashCommands = bootstrapFacts.CommandRouteState == OpenCodeRuntimeRouteSupport.Supported && commands.Count > 0,
            SupportsShellCommands = true,
            SupportsChildSessions = HasActiveSession,
            SupportsRuntimeActions = HasActiveSession,
            SupportsTaskProgress = HasActiveSession && IsRouteSupported(_routeSupport.TaskProgress),
            SupportsStagedContext = HasActiveSession && IsRouteSupported(_routeSupport.StagedContext),
            SupportsVisibleContextHistory = HasActiveSession && IsRouteSupported(_routeSupport.VisibleContextHistory),
            SupportsSessionCatalog = HasActiveSession && IsRouteSupported(_routeSupport.SessionCatalog),
            SupportsActiveRunPromptFollowUp = HasActiveSession,
            TaskProgressRouteState = _routeSupport.TaskProgress,
            StagedContextRouteState = _routeSupport.StagedContext,
            VisibleContextHistoryRouteState = _routeSupport.VisibleContextHistory,
            CompactionRecallRouteState = _routeSupport.CompactionRecall,
            AuthoritativeWorkBoundariesRouteState = _routeSupport.AuthoritativeWorkBoundary,
            SessionCatalogRouteState = _routeSupport.SessionCatalog,
            AvailableModels = new ReadOnlyCollection<OpenCodeModelOption>(models.ToList()),
            CurrentModel = currentSelection,
            AvailableVariants = selected?.Variants ?? Array.Empty<string>(),
            CurrentVariant = currentSelection?.Variant,
            AvailableAgents = new ReadOnlyCollection<OpenCodeAgentOption>(agents.ToList()),
            CurrentAgent = ResolveCurrentAgent(agents, Array.Empty<OpenCodeMessage>()),
            AvailableCommands = new ReadOnlyCollection<OpenCodeCommandOption>(commands.ToList()),
            RuntimeActions = HasActiveSession ? CreateRuntimeActionOptions(_liveMessages) : Array.Empty<OpenCodeRuntimeActionOption>(),
            TodoItems = HasActiveSession ? TodoItems : Array.Empty<OpenCodeTodoItem>(),
        };

        return ApplySessionScopedCapabilities(loadedCapabilities);
    }

    private Task<OpenCodeRuntimeBootstrapFacts> LoadRuntimeBootstrapFactsAsync(CancellationToken cancellationToken)
    {
        if (_serverLease?.BootstrapCache is { } cache)
        {
            EnsureServerLeaseRunning();
            var endpoint = _serverLease.Endpoint;
            var credentials = _serverLease.Credentials;
            return cache.GetOrLoadAsync(
                token => FetchRuntimeBootstrapFactsForLeaseAsync(endpoint, credentials, token),
                cancellationToken);
        }

        return FetchRuntimeBootstrapFactsAsync(_httpClient!, _sidecarCredentials, cancellationToken);
    }

    private async Task<OpenCodeRuntimeBootstrapFacts> FetchRuntimeBootstrapFactsForLeaseAsync(
        Uri endpoint,
        OpenCodeSidecarConnectionCredentials? credentials,
        CancellationToken cancellationToken)
    {
        using var httpClient = CreateHttpClient(endpoint, credentials);
        return await FetchRuntimeBootstrapFactsAsync(httpClient, credentials, cancellationToken).ConfigureAwait(false);
    }

    private async Task<OpenCodeRuntimeBootstrapFacts> FetchRuntimeBootstrapFactsAsync(
        HttpClient httpClient,
        OpenCodeSidecarConnectionCredentials? credentials,
        CancellationToken cancellationToken)
    {
        var providerTask = LoadProviderBootstrapAsync(httpClient, credentials, cancellationToken);
        var agentTask = LoadAgentBootstrapAsync(httpClient, credentials, cancellationToken);
        var commandTask = LoadCommandBootstrapAsync(httpClient, credentials, cancellationToken);

        await Task.WhenAll(providerTask, agentTask, commandTask).ConfigureAwait(false);

        var provider = providerTask.Result;
        var agents = agentTask.Result;
        var commands = commandTask.Result;
        return new OpenCodeRuntimeBootstrapFacts(
            provider.RouteState,
            agents.RouteState,
            commands.RouteState,
            provider.Models,
            provider.ProviderDefaults,
            agents.Agents,
            commands.Commands);
    }

    private async Task<ProviderBootstrapResult> LoadProviderBootstrapAsync(
        HttpClient httpClient,
        OpenCodeSidecarConnectionCredentials? credentials,
        CancellationToken cancellationToken)
    {
        try
        {
            var selectedSidecarRoute = _serverLease is not null;
            using var document = selectedSidecarRoute
                ? await SendAndReadSelectedSidecarDocumentAsync(httpClient, "/provider/runtime", credentials, cancellationToken).ConfigureAwait(false)
                : await SendAndReadOptionalDocumentAsync(httpClient, HttpMethod.Get, "/provider", null, credentials, cancellationToken).ConfigureAwait(false);
            if (document is null)
            {
                return ProviderBootstrapResult.Unsupported;
            }

            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                RecordBootstrapDiagnostic("provider", "unknown", $"The {(selectedSidecarRoute ? "/provider/runtime" : "/provider")} route returned a non-object JSON payload.");
                return ProviderBootstrapResult.Unknown;
            }

            IReadOnlyDictionary<string, string> providerDefaults;
            var models = selectedSidecarRoute
                ? ParseSelectedSidecarProviderModels(document.RootElement, out providerDefaults)
                : ParseProviderModels(document.RootElement, out providerDefaults);
            return new ProviderBootstrapResult(OpenCodeRuntimeRouteSupport.Supported, models, providerDefaults);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            RecordBootstrapDiagnostic("provider", "unknown", ex.Message);
            return ProviderBootstrapResult.Unknown;
        }
    }

    private async Task<AgentBootstrapResult> LoadAgentBootstrapAsync(
        HttpClient httpClient,
        OpenCodeSidecarConnectionCredentials? credentials,
        CancellationToken cancellationToken)
    {
        try
        {
            using var document = await SendAndReadOptionalDocumentAsync(httpClient, HttpMethod.Get, "/agent", null, credentials, cancellationToken).ConfigureAwait(false);
            if (document is null)
            {
                return AgentBootstrapResult.Unsupported;
            }

            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                RecordBootstrapDiagnostic("agent", "unknown", "The /agent route returned a non-array JSON payload.");
                return AgentBootstrapResult.Unknown;
            }

            var agents = document.RootElement.EnumerateArray()
                .Select(ParseAgentOption)
                .Where(agent => agent is not null)
                .Select(agent => agent!)
                .ToReadOnly();
            return new AgentBootstrapResult(OpenCodeRuntimeRouteSupport.Supported, agents);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            RecordBootstrapDiagnostic("agent", "unknown", ex.Message);
            return AgentBootstrapResult.Unknown;
        }
    }

    private async Task<CommandBootstrapResult> LoadCommandBootstrapAsync(
        HttpClient httpClient,
        OpenCodeSidecarConnectionCredentials? credentials,
        CancellationToken cancellationToken)
    {
        try
        {
            using var document = await SendAndReadOptionalDocumentAsync(httpClient, HttpMethod.Get, "/command", null, credentials, cancellationToken).ConfigureAwait(false);
            if (document is null)
            {
                return CommandBootstrapResult.Unsupported;
            }

            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                RecordBootstrapDiagnostic("command", "unknown", "The /command route returned a non-array JSON payload.");
                return CommandBootstrapResult.Unknown;
            }

            var commands = document.RootElement.EnumerateArray()
                .Select(ParseCommandOption)
                .Where(command => command is not null)
                .Select(command => command!)
                .ToReadOnly();
            return new CommandBootstrapResult(OpenCodeRuntimeRouteSupport.Supported, commands);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            RecordBootstrapDiagnostic("command", "unknown", ex.Message);
            return CommandBootstrapResult.Unknown;
        }
    }

    private IReadOnlyList<OpenCodeModelOption> ParseProviderModels(JsonElement root, out IReadOnlyDictionary<string, string> providerDefaults)
    {
        var models = new List<OpenCodeModelOption>();
        var connectedProviderIds = ReadConnectedProviderIds(root, out var hasConnectedProviderList);
        providerDefaults = ReadProviderDefaults(root);

        if (!root.TryGetProperty("all", out var providers))
        {
            return models.ToReadOnly();
        }

        if (providers.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException("The /provider route returned an incompatible 'all' provider payload.");
        }

        foreach (var provider in providers.EnumerateArray())
        {
            if (provider.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException("The /provider route returned an incompatible provider row.");
            }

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
                if (model.ValueKind != JsonValueKind.Object)
                {
                    throw new InvalidOperationException("The /provider route returned an incompatible model row.");
                }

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

        return models.ToReadOnly();
    }

    private static IReadOnlyList<OpenCodeModelOption> ParseSelectedSidecarProviderModels(
        JsonElement root,
        out IReadOnlyDictionary<string, string> providerDefaults)
    {
        EnsureOnlyCompactProviderProperties(root, "root", "all", "connected", "default");
        if (!root.TryGetProperty("all", out var providers) || providers.ValueKind != JsonValueKind.Array
            || !root.TryGetProperty("connected", out var connected) || connected.ValueKind != JsonValueKind.Array
            || !root.TryGetProperty("default", out var defaults) || defaults.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException("The /provider/runtime route returned an incompatible envelope.");
        }

        var connectedProviderIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var value in connected.EnumerateArray())
        {
            var providerId = ReadRequiredCompactIdentity(value, "connected provider ID");
            if (!connectedProviderIds.Add(providerId))
            {
                throw new InvalidOperationException("The /provider/runtime route returned a duplicate connected provider ID.");
            }
        }

        var parsedDefaults = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in defaults.EnumerateObject())
        {
            var providerId = ValidateCompactIdentity(property.Name, "default provider ID");
            var modelId = ReadRequiredCompactIdentity(property.Value, "default model ID");
            if (!connectedProviderIds.Contains(providerId) || !parsedDefaults.TryAdd(providerId, modelId))
            {
                throw new InvalidOperationException("The /provider/runtime route returned incompatible provider defaults.");
            }
        }

        var parsedModels = new List<OpenCodeModelOption>();
        var providerModelIds = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var provider in providers.EnumerateArray())
        {
            if (provider.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException("The /provider/runtime route returned an incompatible provider row.");
            }

            EnsureOnlyCompactProviderProperties(provider, "provider", "id", "models", "name");
            var providerId = ReadRequiredCompactIdentity(provider, "id", "provider ID");
            var providerName = ReadRequiredCompactString(provider, "name", "provider name");
            if (!connectedProviderIds.Contains(providerId)
                || !provider.TryGetProperty("models", out var modelObject)
                || modelObject.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException("The /provider/runtime route returned an incompatible connected provider row.");
            }

            var modelIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!providerModelIds.TryAdd(providerId, modelIds))
            {
                throw new InvalidOperationException("The /provider/runtime route returned a duplicate provider row.");
            }

            foreach (var modelProperty in modelObject.EnumerateObject())
            {
                var modelKey = ValidateCompactIdentity(modelProperty.Name, "model key");
                var model = modelProperty.Value;
                if (model.ValueKind != JsonValueKind.Object)
                {
                    throw new InvalidOperationException("The /provider/runtime route returned an incompatible model row.");
                }

                EnsureOnlyCompactProviderProperties(
                    model,
                    "model",
                    "capabilities",
                    "id",
                    "limit",
                    "name",
                    "providerID",
                    "variants");
                var modelId = ReadRequiredCompactIdentity(model, "id", "model ID");
                var modelProviderId = ReadRequiredCompactIdentity(model, "providerID", "model provider ID");
                var modelName = ReadRequiredCompactString(model, "name", "model name");
                if (!string.Equals(modelKey, modelId, StringComparison.Ordinal)
                    || !string.Equals(providerId, modelProviderId, StringComparison.OrdinalIgnoreCase)
                    || !modelIds.Add(modelId))
                {
                    throw new InvalidOperationException("The /provider/runtime route returned inconsistent model identity.");
                }

                if (!model.TryGetProperty("capabilities", out var capabilities)
                    || capabilities.ValueKind != JsonValueKind.Object)
                {
                    throw new InvalidOperationException("The /provider/runtime route returned incompatible model capabilities.");
                }

                EnsureOnlyCompactProviderProperties(capabilities, "model capabilities", "reasoning");
                if (!capabilities.TryGetProperty("reasoning", out var reasoning)
                    || reasoning.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                {
                    throw new InvalidOperationException("The /provider/runtime route returned incompatible reasoning capability.");
                }

                if (!model.TryGetProperty("limit", out var limit)
                    || limit.ValueKind != JsonValueKind.Object)
                {
                    throw new InvalidOperationException("The /provider/runtime route returned incompatible model limits.");
                }

                EnsureOnlyCompactProviderProperties(limit, "model limit", "context");
                if (!limit.TryGetProperty("context", out var context)
                    || context.ValueKind != JsonValueKind.Number
                    || !context.TryGetInt64(out var contextWindowTokens)
                    || contextWindowTokens <= 0)
                {
                    throw new InvalidOperationException("The /provider/runtime route returned an incompatible context limit.");
                }

                IReadOnlyList<string> variants = Array.Empty<string>();
                if (model.TryGetProperty("variants", out var variantObject))
                {
                    if (variantObject.ValueKind != JsonValueKind.Object)
                    {
                        throw new InvalidOperationException("The /provider/runtime route returned incompatible model variants.");
                    }

                    var parsedVariants = new List<string>();
                    var variantIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var variant in variantObject.EnumerateObject())
                    {
                        var variantId = ValidateCompactIdentity(variant.Name, "variant ID");
                        if (!variantIds.Add(variantId))
                        {
                            throw new InvalidOperationException("The /provider/runtime route returned case-ambiguous model variants.");
                        }

                        parsedVariants.Add(variantId);
                        if (variant.Value.ValueKind != JsonValueKind.Null)
                        {
                            throw new InvalidOperationException("The /provider/runtime route returned incompatible model variant data.");
                        }
                    }

                    variants = parsedVariants.ToReadOnly();
                }

                parsedModels.Add(new OpenCodeModelOption(
                    modelProviderId,
                    modelId,
                    modelName,
                    variants,
                    reasoning.GetBoolean())
                {
                    ProviderName = providerName,
                    ContextWindowTokens = contextWindowTokens,
                });
            }

            if (modelIds.Count == 0)
            {
                throw new InvalidOperationException("The /provider/runtime route returned a provider without selectable models.");
            }
        }

        if (!providerModelIds.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(connectedProviderIds)
            || parsedDefaults.Count != connectedProviderIds.Count
            || parsedDefaults.Any(entry => !providerModelIds.TryGetValue(entry.Key, out var modelIds) || !modelIds.Contains(entry.Value)))
        {
            throw new InvalidOperationException("The /provider/runtime route returned inconsistent connected-provider defaults.");
        }

        providerDefaults = parsedDefaults;
        return parsedModels.ToReadOnly();
    }

    private static string ReadRequiredCompactIdentity(JsonElement element, string propertyName, string description)
    {
        return element.TryGetProperty(propertyName, out var value)
            ? ReadRequiredCompactIdentity(value, description)
            : throw new InvalidOperationException($"The /provider/runtime route omitted its required {description}.");
    }

    private static string ReadRequiredCompactIdentity(JsonElement value, string description)
    {
        return value.ValueKind == JsonValueKind.String
            ? ValidateCompactIdentity(value.GetString(), description)
            : throw new InvalidOperationException($"The /provider/runtime route returned an incompatible {description}.");
    }

    private static string ValidateCompactIdentity(string? value, string description)
    {
        const int maxIdentityCodeUnits = 4_096;
        return !string.IsNullOrWhiteSpace(value) && value.Length <= maxIdentityCodeUnits
            ? value
            : throw new InvalidOperationException($"The /provider/runtime route returned an invalid {description}.");
    }

    private static string ReadRequiredCompactString(JsonElement element, string propertyName, string description)
    {
        return element.TryGetProperty(propertyName, out var value)
               && value.ValueKind == JsonValueKind.String
               && !string.IsNullOrWhiteSpace(value.GetString())
            ? value.GetString()!
            : throw new InvalidOperationException($"The /provider/runtime route returned an invalid {description}.");
    }

    private static void EnsureOnlyCompactProviderProperties(JsonElement element, string description, params string[] allowed)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (!allowed.Contains(property.Name, StringComparer.Ordinal))
            {
                throw new InvalidOperationException($"The /provider/runtime route returned an unexpected {description} property '{property.Name}'.");
            }
        }
    }

    private void RecordBootstrapDiagnostic(string route, string state, string message)
    {
        RecordDiagnosticEvent(
            "bootstrap",
            route,
            null,
            state,
            null,
            null,
            null,
            message);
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
                SupportsSessionCatalog = IsRouteSupported(_routeSupport.SessionCatalog),
                SupportsActiveRunPromptFollowUp = false,
                TodoItems = Array.Empty<OpenCodeTodoItem>(),
                TaskProgressRouteState = _routeSupport.TaskProgress,
                StagedContextRouteState = _routeSupport.StagedContext,
                VisibleContextHistoryRouteState = _routeSupport.VisibleContextHistory,
                CompactionRecallRouteState = _routeSupport.CompactionRecall,
                AuthoritativeWorkBoundariesRouteState = _routeSupport.AuthoritativeWorkBoundary,
                SessionCatalogRouteState = _routeSupport.SessionCatalog,
            };
        }

        return capabilities with
        {
            SupportsChildSessions = true,
            SupportsCompactionRecall = IsRouteSupported(_routeSupport.CompactionRecall),
            SupportsAuthoritativeWorkBoundaries = HasEffectiveWorkBoundarySupport(),
            SupportsRuntimeActions = true,
            RuntimeActions = CreateRuntimeActionOptions(_liveMessages),
            SupportsTaskProgress = IsRouteSupported(_routeSupport.TaskProgress),
            SupportsStagedContext = IsRouteSupported(_routeSupport.StagedContext),
            SupportsVisibleContextHistory = IsRouteSupported(_routeSupport.VisibleContextHistory),
            SupportsSessionCatalog = IsRouteSupported(_routeSupport.SessionCatalog),
            SupportsActiveRunPromptFollowUp = true,
            TaskProgressRouteState = _routeSupport.TaskProgress,
            StagedContextRouteState = _routeSupport.StagedContext,
            VisibleContextHistoryRouteState = _routeSupport.VisibleContextHistory,
            CompactionRecallRouteState = _routeSupport.CompactionRecall,
            AuthoritativeWorkBoundariesRouteState = _routeSupport.AuthoritativeWorkBoundary,
            SessionCatalogRouteState = _routeSupport.SessionCatalog,
            TodoItems = TodoItems,
        };
    }

    private async Task ApplyReturnedMessageAsync(JsonElement element, CancellationToken cancellationToken)
    {
        _ = element;
        await MarkTranscriptWindowStaleAsync(cancellationToken).ConfigureAwait(false);
        await RefreshAllAsync(
            OpenCodeSessionChangeKind.Transcript,
            cancellationToken,
            "returned-message-authoritative-window",
            direct: true,
            routePlan: CreateTranscriptBoundaryRepairPlan(),
            mutationLockAlreadyHeld: true).ConfigureAwait(false);
        EnsureRuntimeInitialized();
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

    private void MarkAuthoritativeWorkBoundaryRouteSupported(bool notify = true)
    {
        SetRouteState(RuntimeRoute.AuthoritativeWorkBoundary, OpenCodeRuntimeRouteSupport.Supported, notify);
    }

    private void MarkAuthoritativeWorkBoundaryRouteUnsupported(bool notify = true)
    {
        SetRouteState(RuntimeRoute.AuthoritativeWorkBoundary, OpenCodeRuntimeRouteSupport.Unsupported, notify);
    }

    private void MarkAuthoritativeWorkBoundaryFactsInvalid(bool notify = true)
    {
        SetRouteState(RuntimeRoute.AuthoritativeWorkBoundary, OpenCodeRuntimeRouteSupport.Unknown, notify);
    }

    private void MarkTaskProgressRouteSupported()
    {
        SetRouteState(RuntimeRoute.TaskProgress, OpenCodeRuntimeRouteSupport.Supported);
    }

    private void MarkTaskProgressRouteUnsupported()
    {
        SetRouteState(RuntimeRoute.TaskProgress, OpenCodeRuntimeRouteSupport.Unsupported);
    }

    private void MarkSessionCatalogRouteSupported()
    {
        SetRouteState(RuntimeRoute.SessionCatalog, OpenCodeRuntimeRouteSupport.Supported);
    }

    private void MarkSessionCatalogRouteUnsupported()
    {
        SetRouteState(RuntimeRoute.SessionCatalog, OpenCodeRuntimeRouteSupport.Unsupported);
    }

    private void MarkChildSessionsRouteSupported()
    {
        SetRouteState(RuntimeRoute.ChildSessions, OpenCodeRuntimeRouteSupport.Supported);
    }

    private void MarkChildSessionsRouteUnsupported()
    {
        SetRouteState(RuntimeRoute.ChildSessions, OpenCodeRuntimeRouteSupport.Unsupported);
    }

    private void MarkCommandListRouteSupported()
    {
        SetRouteState(RuntimeRoute.CommandList, OpenCodeRuntimeRouteSupport.Supported);
    }

    private void MarkCommandListRouteUnsupported()
    {
        SetRouteState(RuntimeRoute.CommandList, OpenCodeRuntimeRouteSupport.Unsupported);
    }

    private void SetRouteState(RuntimeRoute route, OpenCodeRuntimeRouteSupport state, bool notify = true)
    {
        if (!_routeSupport.Set(route, state))
        {
            return;
        }

        Capabilities = ApplySessionScopedCapabilities(Capabilities);
        if (notify)
        {
            NotifyChanged(OpenCodeSessionChangeKind.Capabilities);
        }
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
        ProviderList,
        AgentList,
        VisibleContextHistory,
        StagedContext,
        CompactionRecall,
        AuthoritativeWorkBoundary,
        TaskProgress,
        CommandList,
        SessionCatalog,
        ChildSessions,
    }

    private sealed class RuntimeRouteSupportEnvelope
    {
        public OpenCodeRuntimeRouteSupport ProviderList { get; private set; } = OpenCodeRuntimeRouteSupport.Unknown;

        public OpenCodeRuntimeRouteSupport AgentList { get; private set; } = OpenCodeRuntimeRouteSupport.Unknown;

        public OpenCodeRuntimeRouteSupport VisibleContextHistory { get; private set; } = OpenCodeRuntimeRouteSupport.Unknown;

        public OpenCodeRuntimeRouteSupport StagedContext { get; private set; } = OpenCodeRuntimeRouteSupport.Unknown;

        public OpenCodeRuntimeRouteSupport CompactionRecall { get; private set; } = OpenCodeRuntimeRouteSupport.Unknown;

        public OpenCodeRuntimeRouteSupport AuthoritativeWorkBoundary { get; private set; } = OpenCodeRuntimeRouteSupport.Unknown;

        public OpenCodeRuntimeRouteSupport TaskProgress { get; private set; } = OpenCodeRuntimeRouteSupport.Unknown;

        public OpenCodeRuntimeRouteSupport CommandList { get; private set; } = OpenCodeRuntimeRouteSupport.Unknown;

        public OpenCodeRuntimeRouteSupport SessionCatalog { get; private set; } = OpenCodeRuntimeRouteSupport.Unknown;

        public OpenCodeRuntimeRouteSupport ChildSessions { get; private set; } = OpenCodeRuntimeRouteSupport.Unknown;

        public bool Set(RuntimeRoute route, OpenCodeRuntimeRouteSupport state)
        {
            var current = route switch
            {
                RuntimeRoute.ProviderList => ProviderList,
                RuntimeRoute.AgentList => AgentList,
                RuntimeRoute.VisibleContextHistory => VisibleContextHistory,
                RuntimeRoute.StagedContext => StagedContext,
                RuntimeRoute.CompactionRecall => CompactionRecall,
                RuntimeRoute.AuthoritativeWorkBoundary => AuthoritativeWorkBoundary,
                RuntimeRoute.TaskProgress => TaskProgress,
                RuntimeRoute.CommandList => CommandList,
                RuntimeRoute.SessionCatalog => SessionCatalog,
                RuntimeRoute.ChildSessions => ChildSessions,
                _ => OpenCodeRuntimeRouteSupport.Unknown,
            };
            if (current == state)
            {
                return false;
            }

            switch (route)
            {
                case RuntimeRoute.ProviderList:
                    ProviderList = state;
                    break;
                case RuntimeRoute.AgentList:
                    AgentList = state;
                    break;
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
                case RuntimeRoute.SessionCatalog:
                    SessionCatalog = state;
                    break;
                case RuntimeRoute.ChildSessions:
                    ChildSessions = state;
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
        var sourceMessageIds = GetVisibleUserMessages(messages)
            .Select(static message => message.Id)
            .ToArray();
        var hasUserMessages = sourceMessageIds.Length > 0;
        var needsUserMessage = hasUserMessages ? null : "A prior user message is required for this session action.";
        var needsRevert = string.IsNullOrWhiteSpace(_revertMessageId) ? "There is no reverted message to restore." : null;
        var needsShare = _shareUri is null ? "The active session is not shared." : null;

        return new OpenCodeRuntimeActionOption[]
        {
            new(OpenCodeRuntimeActionKind.Compact, "Compact") { DisabledReason = needsUserMessage },
            new(OpenCodeRuntimeActionKind.Undo, "Undo") { DisabledReason = needsUserMessage, SupportedSourceMessageIds = sourceMessageIds },
            new(OpenCodeRuntimeActionKind.Redo, "Redo") { DisabledReason = needsRevert },
            new(OpenCodeRuntimeActionKind.Fork, "Fork") { DisabledReason = needsUserMessage, SupportedSourceMessageIds = sourceMessageIds },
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
        if (HasMissingRevertBoundary(messages))
        {
            return Array.Empty<OpenCodeMessage>();
        }

        return GetVisibleLiveMessages(messages)
            .Where(message => message.Role == OpenCodeMessageRole.User)
            .ToReadOnly();
    }

    private IReadOnlyList<OpenCodeMessage> GetVisibleLiveMessages(IReadOnlyList<OpenCodeMessage> messages)
    {
        return TryGetRevertBoundaryIndex(messages, out var revertIndex)
            ? messages.Take(revertIndex).ToReadOnly()
            : messages;
    }

    private bool HasMissingRevertBoundary(IReadOnlyList<OpenCodeMessage> messages)
    {
        return !string.IsNullOrWhiteSpace(_revertMessageId)
            && !TryGetRevertBoundaryIndex(messages, out _);
    }

    private bool TryGetRevertBoundaryIndex(IReadOnlyList<OpenCodeMessage> messages, out int index)
    {
        index = -1;
        if (string.IsNullOrWhiteSpace(_revertMessageId))
        {
            return false;
        }

        for (var candidate = 0; candidate < messages.Count; candidate++)
        {
            if (string.Equals(messages[candidate].Id, _revertMessageId, StringComparison.Ordinal))
            {
                index = candidate;
                return true;
            }
        }

        return false;
    }

    private sealed record ProviderBootstrapResult(
        OpenCodeRuntimeRouteSupport RouteState,
        IReadOnlyList<OpenCodeModelOption> Models,
        IReadOnlyDictionary<string, string> ProviderDefaults)
    {
        public static ProviderBootstrapResult Unsupported { get; } = new(
            OpenCodeRuntimeRouteSupport.Unsupported,
            Array.Empty<OpenCodeModelOption>(),
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

        public static ProviderBootstrapResult Unknown { get; } = new(
            OpenCodeRuntimeRouteSupport.Unknown,
            Array.Empty<OpenCodeModelOption>(),
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
    }

    private sealed record AgentBootstrapResult(
        OpenCodeRuntimeRouteSupport RouteState,
        IReadOnlyList<OpenCodeAgentOption> Agents)
    {
        public static AgentBootstrapResult Unsupported { get; } = new(OpenCodeRuntimeRouteSupport.Unsupported, Array.Empty<OpenCodeAgentOption>());

        public static AgentBootstrapResult Unknown { get; } = new(OpenCodeRuntimeRouteSupport.Unknown, Array.Empty<OpenCodeAgentOption>());
    }

    private sealed record CommandBootstrapResult(
        OpenCodeRuntimeRouteSupport RouteState,
        IReadOnlyList<OpenCodeCommandOption> Commands)
    {
        public static CommandBootstrapResult Unsupported { get; } = new(OpenCodeRuntimeRouteSupport.Unsupported, Array.Empty<OpenCodeCommandOption>());

        public static CommandBootstrapResult Unknown { get; } = new(OpenCodeRuntimeRouteSupport.Unknown, Array.Empty<OpenCodeCommandOption>());
    }

    private static IReadOnlyList<OpenCodeSessionReference> ExtractChildSessionReferences(IEnumerable<OpenCodeMessage> messages, string? parentSessionId = null)
    {
        var references = new List<OpenCodeSessionReference>();
        foreach (var message in messages)
        {
            references.AddRange(message.Parts
                .OfType<OpenCodeChildSessionMessagePart>()
                .Select(part => string.IsNullOrWhiteSpace(part.Reference.ParentSessionId) && !string.IsNullOrWhiteSpace(parentSessionId)
                    ? part.Reference with { ParentSessionId = parentSessionId }
                    : part.Reference));

            foreach (var toolPart in message.Parts.OfType<OpenCodeToolMessagePart>())
            {
                if (TryExtractTaskToolChildLifecycle(message, toolPart, parentSessionId, out var lifecycle))
                {
                    references.Add(lifecycle.ChildSession);
                }
            }
        }

        return references.ToReadOnly();
    }

    private static IReadOnlyList<OpenCodeChildTaskLifecycle> ExtractChildTaskLifecycles(
        IEnumerable<OpenCodeMessage> messages,
        string? parentSessionId = null,
        IReadOnlyList<OpenCodeSessionReference>? childSessions = null)
    {
        var candidatesByTaskCall = new Dictionary<OpenCodeSessionBoundTaskKey, Dictionary<string, OpenCodeChildTaskLifecycle>>();
        var messagesSnapshot = messages as IReadOnlyList<OpenCodeMessage> ?? messages.ToArray();
        var childSessionEnrichmentById = childSessions is null
            ? null
            : MergeChildSessionReferences(Array.Empty<OpenCodeSessionReference>(), childSessions)
                .Where(static reference => !string.IsNullOrWhiteSpace(reference.SessionId))
                .ToDictionary(static reference => reference.SessionId.Trim(), StringComparer.Ordinal);
        foreach (var message in messagesSnapshot)
        {
            foreach (var toolPart in message.Parts.OfType<OpenCodeToolMessagePart>())
            {
                if (TryExtractTaskToolChildLifecycle(message, toolPart, parentSessionId, out var lifecycle))
                {
                    lifecycle = EnrichChildTaskLifecycleFromChildSession(lifecycle, childSessionEnrichmentById);
                    AddChildTaskLifecycleCandidate(candidatesByTaskCall, lifecycle, replaceExistingChildCandidate: true);
                }
            }
        }

        if (childSessions is not null)
        {
            var taskToolPartsByKey = BuildTaskToolPartIndex(messagesSnapshot, parentSessionId);
            foreach (var childSession in childSessions)
            {
                if (TryCreateExactOriginChildSessionLifecycle(childSession, taskToolPartsByKey, parentSessionId, out var lifecycle))
                {
                    AddChildTaskLifecycleCandidate(candidatesByTaskCall, lifecycle, replaceExistingChildCandidate: true);
                }
            }
        }

        return candidatesByTaskCall.Values
            .Where(static candidates => candidates.Count == 1)
            .Select(static candidates => candidates.Values.First())
            .ToReadOnly();
    }

    private static IReadOnlyDictionary<OpenCodeSessionBoundTaskKey, TaskToolPartReference> BuildTaskToolPartIndex(
        IReadOnlyList<OpenCodeMessage> messages,
        string? expectedParentSessionId)
    {
        if (string.IsNullOrWhiteSpace(expectedParentSessionId))
        {
            return new Dictionary<OpenCodeSessionBoundTaskKey, TaskToolPartReference>();
        }

        var parentSessionId = expectedParentSessionId.Trim();
        return messages
            .Where(static message => !string.IsNullOrWhiteSpace(message.Id))
            .SelectMany(message => message.Parts
                .OfType<OpenCodeToolMessagePart>()
                .Where(static toolPart => IsTaskToolPart(toolPart) && !string.IsNullOrWhiteSpace(toolPart.CallId))
                .Select(toolPart => new
                {
                    Key = new OpenCodeSessionBoundTaskKey(parentSessionId, message.Id.Trim(), toolPart.CallId.Trim()),
                    Value = new TaskToolPartReference(message, toolPart),
                }))
            .GroupBy(static candidate => candidate.Key)
            .Where(static group => group.Count() == 1)
            .ToDictionary(static group => group.Key, static group => group.Single().Value);
    }

    private static bool TryCreateExactOriginChildSessionLifecycle(
        OpenCodeSessionReference childSession,
        IReadOnlyDictionary<OpenCodeSessionBoundTaskKey, TaskToolPartReference> taskToolPartsByKey,
        string? expectedParentSessionId,
        out OpenCodeChildTaskLifecycle lifecycle)
    {
        lifecycle = null!;
        if (string.IsNullOrWhiteSpace(expectedParentSessionId)
            || string.IsNullOrWhiteSpace(childSession.SessionId)
            || string.IsNullOrWhiteSpace(childSession.ParentSessionId)
            || string.IsNullOrWhiteSpace(childSession.SourceMessageId)
            || string.IsNullOrWhiteSpace(childSession.SourceToolCallId))
        {
            return false;
        }

        var parentSessionId = expectedParentSessionId.Trim();
        if (!string.Equals(parentSessionId, childSession.ParentSessionId.Trim(), StringComparison.Ordinal))
        {
            return false;
        }

        var sourceMessageId = childSession.SourceMessageId.Trim();
        var sourceToolCallId = childSession.SourceToolCallId.Trim();
        var origin = childSession.TaskOrigin;
        var taskKey = new OpenCodeSessionBoundTaskKey(parentSessionId, sourceMessageId, sourceToolCallId);
        if (childSession.TaskOriginAmbiguous
            || origin is null
            || origin.AgentProvenance == OpenCodeTaskOriginAgentProvenance.Malformed
            || origin.Background
            || !string.Equals(origin.ParentSessionId, parentSessionId, StringComparison.Ordinal)
            || !string.Equals(origin.SourceMessageId, sourceMessageId, StringComparison.Ordinal)
            || !string.Equals(origin.ToolCallId, sourceToolCallId, StringComparison.Ordinal)
            || !string.Equals(origin.ChildSessionId, childSession.SessionId.Trim(), StringComparison.Ordinal)
            || !taskToolPartsByKey.TryGetValue(taskKey, out var taskTool)
            || IsBackgroundTaskToolPart(taskTool.ToolPart)
            || taskTool.ToolPart.PresentationFacts is not { } presentationFacts
            || presentationFacts.BackgroundMalformed
            || presentationFacts.Background == true)
        {
            return false;
        }

        var normalizedInputAgent = NormalizeTaskAgent(presentationFacts.SubagentType);
        var inputAgentProvenance = presentationFacts.InputAgentProvenance == OpenCodeTaskInputAgentProvenance.Absent
            && !string.IsNullOrEmpty(normalizedInputAgent)
                ? OpenCodeTaskInputAgentProvenance.Valid
                : presentationFacts.InputAgentProvenance;
        var normalizedOriginAgent = NormalizeTaskAgent(origin.Agent);
        if (inputAgentProvenance == OpenCodeTaskInputAgentProvenance.Malformed
            || inputAgentProvenance == OpenCodeTaskInputAgentProvenance.Valid && string.IsNullOrEmpty(normalizedInputAgent)
            || origin.AgentProvenance == OpenCodeTaskOriginAgentProvenance.Valid
                && (string.IsNullOrEmpty(normalizedOriginAgent)
                    || inputAgentProvenance == OpenCodeTaskInputAgentProvenance.Valid
                        && !string.Equals(normalizedInputAgent, normalizedOriginAgent, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        var resolvedAgent = origin.AgentProvenance == OpenCodeTaskOriginAgentProvenance.Valid
            ? normalizedOriginAgent
            : inputAgentProvenance == OpenCodeTaskInputAgentProvenance.Valid ? normalizedInputAgent : "general";
        var childTurnMessageId = presentationFacts.TaskChildTurnMessageId;
        var hasExactChildTurn = !string.IsNullOrWhiteSpace(childTurnMessageId)
            && string.Equals(childTurnMessageId, origin.ChildTurnMessageId, StringComparison.Ordinal);
        var invocationActivityAuthorized = presentationFacts.TaskInputClassification == OpenCodeTaskInputClassification.Fresh
            || presentationFacts.TaskInputClassification == OpenCodeTaskInputClassification.Supplied
                && string.Equals(presentationFacts.TaskSuppliedSessionId, childSession.SessionId.Trim(), StringComparison.Ordinal)
                && hasExactChildTurn;

        var reference = childSession with
        {
            SessionId = childSession.SessionId.Trim(),
            ParentSessionId = parentSessionId,
            SourceMessageId = sourceMessageId,
            SourceToolCallId = sourceToolCallId,
        };
        lifecycle = new OpenCodeChildTaskLifecycle(
            reference,
            parentSessionId,
            sourceMessageId,
            sourceToolCallId,
            taskTool.ToolPart.Status,
            taskTool.Message.CreatedAt)
        {
            Authority = OpenCodeTaskBindingAuthority.ExactLiveOrigin,
            OriginAgent = resolvedAgent,
            OriginAgentProvenance = origin.AgentProvenance,
            InputAgentProvenance = inputAgentProvenance,
            OriginBackground = false,
            InputClassification = presentationFacts.TaskInputClassification,
            ChildTurnMessageId = hasExactChildTurn ? childTurnMessageId : null,
            InvocationActivityAuthorized = invocationActivityAuthorized,
        };
        return true;
    }

    private static bool IsBackgroundTaskToolPart(OpenCodeToolMessagePart toolPart)
    {
        return toolPart.PresentationFacts is { TaskMetadataBackground: true };
    }

    private static OpenCodeChildTaskLifecycle EnrichChildTaskLifecycleFromChildSession(
        OpenCodeChildTaskLifecycle lifecycle,
        IReadOnlyDictionary<string, OpenCodeSessionReference>? childSessionEnrichmentById)
    {
        var childSessionId = NormalizeLifecycleChildSessionId(lifecycle);
        if (childSessionId is null
            || childSessionEnrichmentById is null
            || !childSessionEnrichmentById.TryGetValue(childSessionId, out var enrichment))
        {
            return lifecycle;
        }

        if (!string.IsNullOrWhiteSpace(enrichment.ParentSessionId)
            && !string.Equals(enrichment.ParentSessionId.Trim(), lifecycle.ParentSessionId, StringComparison.Ordinal))
        {
            return lifecycle;
        }

        return lifecycle with
        {
            ChildSession = lifecycle.ChildSession with
            {
                SessionId = childSessionId,
                ParentSessionId = lifecycle.ParentSessionId,
                Title = SelectRicherString(lifecycle.ChildSession.Title, enrichment.Title),
                Description = SelectRicherString(lifecycle.ChildSession.Description, enrichment.Description),
                Agent = SelectRicherString(lifecycle.ChildSession.Agent, enrichment.Agent),
                Model = enrichment.Model ?? lifecycle.ChildSession.Model,
                SourceMessageId = lifecycle.SourceMessageId,
                SourceToolCallId = lifecycle.ToolCallId,
                TaskOrigin = enrichment.TaskOrigin,
                TaskOriginAmbiguous = enrichment.TaskOriginAmbiguous,
            },
        };
    }

    private static void AddChildTaskLifecycleCandidate(
        Dictionary<OpenCodeSessionBoundTaskKey, Dictionary<string, OpenCodeChildTaskLifecycle>> candidatesByTaskCall,
        OpenCodeChildTaskLifecycle lifecycle,
        bool replaceExistingChildCandidate)
    {
        if (!TryCreateChildTaskCallKey(lifecycle, out var taskCallKey))
        {
            return;
        }

        var childSessionId = NormalizeLifecycleChildSessionId(lifecycle);
        if (childSessionId is null)
        {
            return;
        }

        if (!candidatesByTaskCall.TryGetValue(taskCallKey, out var candidatesByChild))
        {
            candidatesByChild = new Dictionary<string, OpenCodeChildTaskLifecycle>(StringComparer.Ordinal);
            candidatesByTaskCall.Add(taskCallKey, candidatesByChild);
        }

        if (replaceExistingChildCandidate)
        {
            candidatesByChild[childSessionId] = lifecycle;
        }
        else
        {
            candidatesByChild.TryAdd(childSessionId, lifecycle);
        }
    }

    private static bool TryCreateChildTaskCallKey(OpenCodeChildTaskLifecycle lifecycle, out OpenCodeSessionBoundTaskKey key)
    {
        key = null!;
        if (string.IsNullOrWhiteSpace(lifecycle.ParentSessionId)
            || string.IsNullOrWhiteSpace(lifecycle.SourceMessageId)
            || string.IsNullOrWhiteSpace(lifecycle.ToolCallId))
        {
            return false;
        }

        key = new OpenCodeSessionBoundTaskKey(
            lifecycle.ParentSessionId.Trim(),
            lifecycle.SourceMessageId.Trim(),
            lifecycle.ToolCallId.Trim());
        return true;
    }

    private static string? NormalizeLifecycleChildSessionId(OpenCodeChildTaskLifecycle lifecycle)
    {
        return string.IsNullOrWhiteSpace(lifecycle.ChildSession.SessionId)
            ? null
            : lifecycle.ChildSession.SessionId.Trim();
    }

    private static bool TryExtractTaskToolChildLifecycle(
        OpenCodeMessage message,
        OpenCodeToolMessagePart toolPart,
        string? expectedParentSessionId,
        out OpenCodeChildTaskLifecycle lifecycle)
    {
        lifecycle = null!;
        if (!OpenCodeToolIdentity.Is(toolPart.ToolName, "task")
            || !TryGetTaskToolMetadataIdentity(toolPart, expectedParentSessionId, out var sessionId, out var parentSessionId))
        {
            return false;
        }

        var sourceMessageId = string.IsNullOrWhiteSpace(message.Id) ? null : message.Id;
        var toolCallId = string.IsNullOrWhiteSpace(toolPart.CallId) ? null : toolPart.CallId;
        if (string.IsNullOrWhiteSpace(sourceMessageId) || string.IsNullOrWhiteSpace(toolCallId))
        {
            return false;
        }

        var reference = new OpenCodeSessionReference(
            sessionId,
            parentSessionId,
            NormalizeUpstreamSessionTitle(toolPart.PresentationFacts?.TaskMetadataTitle),
            toolPart.PresentationFacts?.TaskMetadataDescription,
            toolPart.PresentationFacts?.TaskMetadataAgent,
            toolPart.PresentationFacts?.TaskMetadataModel,
            sourceMessageId,
            toolCallId);
        lifecycle = new OpenCodeChildTaskLifecycle(
            reference,
            parentSessionId,
            sourceMessageId,
            toolCallId,
            toolPart.Status,
            message.CreatedAt)
        {
            Authority = OpenCodeTaskBindingAuthority.Inferred,
            OriginAgent = reference.Agent,
            OriginBackground = null,
            InputClassification = toolPart.PresentationFacts?.TaskInputClassification ?? OpenCodeTaskInputClassification.Unknown,
            ChildTurnMessageId = toolPart.PresentationFacts?.TaskChildTurnMessageId,
        };
        return true;
    }

    private static bool TryGetTaskMetadataIdentity(
        JsonElement metadata,
        string? expectedParentSessionId,
        out string sessionId,
        out string parentSessionId)
    {
        sessionId = string.Empty;
        parentSessionId = string.Empty;
        if (IsBackgroundTaskMetadata(metadata))
        {
            return false;
        }

        var rawSessionId = GetOptionalString(metadata, "sessionID") ?? GetOptionalString(metadata, "sessionId");
        if (string.IsNullOrWhiteSpace(rawSessionId))
        {
            return false;
        }

        var metadataParentSessionId = GetOptionalString(metadata, "parentSessionID")
                                      ?? GetOptionalString(metadata, "parentSessionId")
                                      ?? GetOptionalString(metadata, "parentID")
                                      ?? GetOptionalString(metadata, "parentId");
        var normalizedExpectedParentSessionId = string.IsNullOrWhiteSpace(expectedParentSessionId)
            ? null
            : expectedParentSessionId.Trim();
        var normalizedParentSessionId = string.IsNullOrWhiteSpace(metadataParentSessionId)
            ? normalizedExpectedParentSessionId
            : metadataParentSessionId.Trim();
        if (string.IsNullOrWhiteSpace(normalizedParentSessionId))
        {
            return false;
        }

        var normalizedSessionId = rawSessionId.Trim();
        if (string.Equals(normalizedSessionId, normalizedParentSessionId, StringComparison.Ordinal)
            || (normalizedExpectedParentSessionId is not null
                && !string.Equals(normalizedParentSessionId, normalizedExpectedParentSessionId, StringComparison.Ordinal)))
        {
            return false;
        }

        sessionId = normalizedSessionId;
        parentSessionId = normalizedParentSessionId;
        return true;
    }

    private static bool IsBackgroundTaskMetadata(JsonElement metadata)
    {
        return TryGetOptionalBoolean(metadata, "background") == true;
    }

    private static bool? TryGetOptionalBoolean(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String when bool.TryParse(value.GetString(), out var parsed) => parsed,
            _ => null,
        };
    }

    private static JsonDocument? TryParseJsonObject(string json)
    {
        try
        {
            var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                return document;
            }

            document.Dispose();
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static IReadOnlyList<OpenCodeSessionReference> MergeChildSessionReferences(
        IReadOnlyList<OpenCodeSessionReference> existing,
        IReadOnlyList<OpenCodeSessionReference> discovered)
    {
        var merged = new Dictionary<string, OpenCodeSessionReference>(StringComparer.Ordinal);
        foreach (var reference in existing.Concat(discovered))
        {
            if (string.IsNullOrWhiteSpace(reference.SessionId))
            {
                continue;
            }

            var sessionId = reference.SessionId.Trim();
            if (!merged.TryGetValue(sessionId, out var current))
            {
                merged[sessionId] = string.Equals(reference.SessionId, sessionId, StringComparison.Ordinal)
                    ? reference
                    : reference with { SessionId = sessionId };
                continue;
            }

            merged[sessionId] = MergeChildSessionReference(current, reference);
        }

        return merged.Values.ToReadOnly();
    }

    private static OpenCodeSessionReference MergeChildSessionReference(OpenCodeSessionReference current, OpenCodeSessionReference next)
    {
        var taskOriginAmbiguous = current.TaskOriginAmbiguous
            || next.TaskOriginAmbiguous
            || current.TaskOrigin is not null && next.TaskOrigin is not null && current.TaskOrigin != next.TaskOrigin;
        return current with
        {
            ParentSessionId = SelectRicherString(current.ParentSessionId, next.ParentSessionId),
            Title = SelectRicherString(current.Title, next.Title),
            Description = SelectRicherString(current.Description, next.Description),
            Agent = SelectRicherString(current.Agent, next.Agent),
            Model = next.Model ?? current.Model,
            SourceMessageId = SelectRicherString(current.SourceMessageId, next.SourceMessageId),
            SourceToolCallId = SelectRicherString(current.SourceToolCallId, next.SourceToolCallId),
            TaskOrigin = taskOriginAmbiguous ? null : next.TaskOrigin ?? current.TaskOrigin,
            TaskOriginAmbiguous = taskOriginAmbiguous,
        };
    }

    private static string? SelectRicherString(string? current, string? next)
    {
        return string.IsNullOrWhiteSpace(next) ? current : next.Trim();
    }

    private string? ResolveCurrentAgent(IReadOnlyList<OpenCodeAgentOption> agents, IReadOnlyList<OpenCodeMessage> messages)
    {
        var selectableAgents = agents.Where(agent => agent.IsPrimarySelectable).ToArray();
        if (selectableAgents.Length == 0)
        {
            _preferredAgent = null;
            _hasExplicitPreferredAgent = false;
            return null;
        }

        if (_hasExplicitPreferredAgent && !string.IsNullOrWhiteSpace(_preferredAgent))
        {
            if (selectableAgents.Any(agent => string.Equals(agent.Name, _preferredAgent, StringComparison.OrdinalIgnoreCase)))
            {
                return _preferredAgent;
            }

            _preferredAgent = null;
            _hasExplicitPreferredAgent = false;
        }

        for (var index = messages.Count - 1; index >= 0; index--)
        {
            var messageAgent = messages[index].Metadata.Agent;
            if (!string.IsNullOrWhiteSpace(messageAgent)
                && selectableAgents.Any(agent => string.Equals(agent.Name, messageAgent, StringComparison.OrdinalIgnoreCase)))
            {
                return messageAgent;
            }
        }

        if (!string.IsNullOrWhiteSpace(Capabilities.CurrentAgent)
            && selectableAgents.Any(agent => string.Equals(agent.Name, Capabilities.CurrentAgent, StringComparison.OrdinalIgnoreCase)))
        {
            return Capabilities.CurrentAgent;
        }

        return selectableAgents[0].Name;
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

    private void UpdateCapabilitiesFromMessages(IReadOnlyList<OpenCodeMessage> messages)
    {
        var visibleLiveMessages = GetVisibleLiveMessages(_liveMessages);
        var visibleChildSessions = ExtractChildSessionReferences(visibleLiveMessages, SessionId);
        var currentModel = ResolveCurrentModelSelection(messages, Capabilities);
        var selected = currentModel is null
            ? null
            : Capabilities.AvailableModels.FirstOrDefault(option => IsSameModel(option, currentModel));

        Capabilities = Capabilities with
        {
            SupportsMarkdown = messages.Any(message => message.HasMarkdownContent) || Capabilities.SupportsMarkdown,
            SupportsReasoning = messages.Any(message => message.HasReasoning) || Capabilities.AvailableModels.Any(option => option.SupportsReasoning),
            SupportsCompactionMarkers = messages.Any(message => message.HasCompactionMarker) || Capabilities.SupportsCompactionMarkers,
            SupportsChildSessions = HasActiveSession && (visibleChildSessions.Count > 0 || Capabilities.SupportsChildSessions),
            ChildSessions = HasActiveSession ? MergeChildSessionReferences(Capabilities.ChildSessions, visibleChildSessions) : Array.Empty<OpenCodeSessionReference>(),
            CurrentModel = currentModel,
            AvailableVariants = selected?.Variants ?? Array.Empty<string>(),
            CurrentVariant = currentModel?.Variant,
            CurrentAgent = ResolveCurrentAgent(Capabilities.AvailableAgents, messages),
            SupportsVariantSelection = selected?.Variants.Count > 0,
            SupportsRuntimeActions = HasActiveSession,
            RuntimeActions = HasActiveSession ? CreateRuntimeActionOptions(_liveMessages) : Array.Empty<OpenCodeRuntimeActionOption>(),
            SupportsTaskProgress = HasActiveSession && IsRouteSupported(_routeSupport.TaskProgress),
            TaskProgressRouteState = _routeSupport.TaskProgress,
            StagedContextRouteState = _routeSupport.StagedContext,
            VisibleContextHistoryRouteState = _routeSupport.VisibleContextHistory,
            CompactionRecallRouteState = _routeSupport.CompactionRecall,
            AuthoritativeWorkBoundariesRouteState = _routeSupport.AuthoritativeWorkBoundary,
            SessionCatalogRouteState = _routeSupport.SessionCatalog,
            SupportsStagedContext = Capabilities.SupportsStagedContext,
            TodoItems = HasActiveSession ? TodoItems : Array.Empty<OpenCodeTodoItem>(),
        };

        Capabilities = ApplySessionScopedCapabilities(Capabilities);
    }

    private OpenCodeModelSelection? ResolveCurrentModelSelection(IReadOnlyList<OpenCodeMessage> messages, OpenCodeSessionCapabilities capabilities)
    {
        if (capabilities.AvailableModels.Count == 0)
        {
            _preferredModel = null;
            _hasExplicitPreferredModel = false;
            return null;
        }

        if (_hasExplicitPreferredModel && _preferredModel is not null)
        {
            var preferred = ResolveAvailableModelSelection(_preferredModel, capabilities.AvailableModels);
            if (preferred is not null)
            {
                _preferredModel = preferred;
                return preferred;
            }

            _preferredModel = null;
            _hasExplicitPreferredModel = false;
        }

        for (var index = messages.Count - 1; index >= 0; index--)
        {
            var restoredOrLiveModel = ResolveAvailableMessageModelSelection(messages[index].Metadata.Model, capabilities.AvailableModels);
            if (restoredOrLiveModel is not null)
            {
                return restoredOrLiveModel;
            }
        }

        var currentModel = ResolveAvailableModelSelection(capabilities.CurrentModel, capabilities.AvailableModels);
        if (currentModel is not null)
        {
            return currentModel;
        }

        return ResolveAvailableModelSelection(
            ResolveDefaultModel(capabilities.AvailableModels, _runtimeBootstrapFacts.ProviderDefaults),
            capabilities.AvailableModels);
    }

    private static OpenCodeModelSelection? ResolveAvailableModelSelection(
        OpenCodeModelSelection? selection,
        IReadOnlyList<OpenCodeModelOption> availableModels)
    {
        if (selection is null)
        {
            return null;
        }

        var selected = availableModels.FirstOrDefault(option => IsSameModel(option, selection));
        return selected is null
            ? null
            : new OpenCodeModelSelection(selected.ProviderId, selected.ModelId, ResolveAvailableVariant(selected, selection.Variant));
    }

    private static OpenCodeModelSelection? ResolveAvailableMessageModelSelection(
        OpenCodeModelSelection? selection,
        IReadOnlyList<OpenCodeModelOption> availableModels)
    {
        if (selection is null)
        {
            return null;
        }

        var selected = availableModels.FirstOrDefault(option => IsSameModel(option, selection));
        if (selected is null)
        {
            return null;
        }

        var variant = ResolveAvailableVariant(selected, selection.Variant);
        if (!string.IsNullOrWhiteSpace(selection.Variant) && selected.Variants.Count > 0 && string.IsNullOrWhiteSpace(variant))
        {
            return null;
        }

        return new OpenCodeModelSelection(selected.ProviderId, selected.ModelId, variant);
    }

    private void RebuildCombinedState()
    {
        var visibleLiveMessages = GetVisibleLiveMessages(_liveMessages);
        var visibleMessages = _localPresentationMessages.Count == 0
            ? visibleLiveMessages
            : visibleLiveMessages.Concat(_localPresentationMessages).ToReadOnly();
        Messages = visibleMessages.Count == 0
            ? Array.Empty<OpenCodeMessage>()
            : NormalizeRetryMessageActions(new ReadOnlyCollection<OpenCodeMessage>(visibleMessages.ToList()));
        PendingApproval = _restoredPendingApproval ?? _livePendingApproval;
        PendingQuestion = _restoredPendingQuestion ?? _livePendingQuestion;
        ToolActivities = ExtractToolActivities(Messages);
        ReconcileChildTaskAcquisitionQueue();
    }

    private void ClearActiveSessionState()
    {
        CancelAllChildTaskAcquisition();
        _childTaskParentGeneration++;
        ClearVerifiedCompletedTaskReceipts();
        _refreshGeneration++;
        SessionId = string.Empty;
        TranscriptWindow = OpenCodeTranscriptWindow.Empty(string.Empty);
        Title = null;
        LastError = null;
        _shareUri = null;
        _revertMessageId = null;
        _upstreamBusy = false;
        _retryAttempt = null;
        _retryMessage = null;
        _latestSubmittedPromptMessageId = null;
        _cancelledPromptMessageId = null;
        _terminalPhase = RuntimeTerminalPhase.None;
        _terminalPromptMessageId = null;
        _terminalAssistantMessageId = null;
        _classifyIdleUnfinishedLatestUserTurnAsInterrupted = false;
        _liveMessages = Array.Empty<OpenCodeMessage>();
        _localPresentationMessages = Array.Empty<OpenCodeMessage>();
        _livePartIdsByMessageId = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        _pendingLiveMessageIds.Clear();
        _pendingLivePartIdsByMessageId.Clear();
        _completedLiveStreamingPartIdsByMessageId.Clear();
        _optimisticRollbackMessageIds.Clear();
        _activePendingSubmittedPromptPreexistingMessageIds.Clear();
        _activeSubmittedPromptTurn = null;
        ClearActivePendingSubmittedPromptProvisionalAlias();
        _removedLiveMessageRevisions.Clear();
        _removedLivePartRevisionsByMessageId.Clear();
        _lastOptimisticMessageCreatedAtUtc = DateTimeOffset.MinValue;
        _livePendingApproval = null;
        _livePendingQuestion = null;
        lock (_interactionResponseSync)
        {
            _attemptedInteractionResponses.Clear();
            _interactionRequestRevisions.Clear();
        }
        ClearRoutedChildPendingState();
        ClearChildTaskActivitySummaries();
        _restoredPendingApproval = null;
        _restoredPendingQuestion = null;
        _lastRecoverableSnapshot = null;
        _lastAutosaveFingerprint = null;
        TodoItems = Array.Empty<OpenCodeTodoItem>();
        ClearWorkBoundaries();
        ClearTrackedStagedContexts();
        RebuildCombinedState();
        Capabilities = ApplySessionScopedCapabilities(Capabilities);
        SetState(OpenCodeSessionState.Ready, "Runtime ready");
    }

    private IReadOnlyList<OpenCodeMessage> NormalizeRetryMessageActions(IReadOnlyList<OpenCodeMessage> messages)
    {
        var retryMessageId = messages
            .LastOrDefault(message => message.Role == OpenCodeMessageRole.User)
            ?.Id;
        var normalized = new List<OpenCodeMessage>(messages.Count);
        var changed = false;

        foreach (var message in messages)
        {
            var actions = message.AvailableActions & ~OpenCodeMessageActionAvailability.Retry;
            if (retryMessageId is not null
                && message.Role == OpenCodeMessageRole.User
                && !_optimisticRollbackMessageIds.Contains(message.Id)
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
        _restoredPendingApproval = null;
        _restoredPendingQuestion = null;
        _localPresentationMessages = Array.Empty<OpenCodeMessage>();
        ClearRoutedChildPendingState();
        RebuildCombinedState();
    }

    private void ClearRoutedChildPendingState()
    {
        _liveRoutedChildPendingApprovals = Array.Empty<OpenCodeApprovalRequest>();
        _liveRoutedChildPendingQuestions = Array.Empty<OpenCodeQuestionRequest>();
        _liveRoutedChildPendingInteractionOrder = Array.Empty<RuntimeRoutedPendingInteraction>();
    }

    private void ClearChildTaskActivitySummaries()
    {
        CancelAllChildTaskActivitySubscriptions();
        _retainedChildTaskActivitySummaries.Clear();
        _retryChildTaskActivitySummaries.Clear();
        _observedChildTaskActivity.Clear();
        _pendingChildTaskActivity.Clear();
        if (ChildTaskActivitySummaries.Count == 0)
        {
            return;
        }

        ChildTaskActivitySummaries = new ReadOnlyDictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>(
            new Dictionary<OpenCodeSessionBoundTaskKey, OpenCodeTaskActivitySummary>());
    }

    private sealed class ChildTaskObservedActivityState
    {
        public Dictionary<ObservedChildToolIdentity, ObservedChildToolPart> Tools { get; } = [];

        public Dictionary<string, ObservedChildToolIdentity> Parts { get; } = new(StringComparer.Ordinal);

        public Dictionary<ObservedChildToolCallIdentity, ObservedChildToolIdentity> Calls { get; } = [];

        public bool ConflictDetected { get; private set; }

        public void MarkConflict()
        {
            ConflictDetected = true;
            Clear();
        }

        public void Clear()
        {
            Tools.Clear();
            Parts.Clear();
            Calls.Clear();
        }
    }

    private sealed class PendingChildTaskActivityState
    {
        public ChildTaskObservedActivityState ObservedActivity { get; } = new();

        public Dictionary<string, ChildTaskMessageOwnership> MessageOwnership { get; } = new(StringComparer.Ordinal);

        public bool ConflictDetected { get; set; }

        public OpenCodeTaskActivitySummary? RetrySummary { get; set; }

        public long ObservedAtTimestamp { get; set; }
    }

    private sealed record PendingChildTaskActivityTimerRegistration(OpenCodeRuntimeSession Owner, long Generation);

    private sealed record ChildTaskActivityObservation(IReadOnlyList<ObservedChildToolPart> Tools);

    private sealed record ChildTaskMessageOwnership(
        string MessageId,
        string? ParentMessageId,
        OpenCodeMessageRole Role);

    private readonly record struct ObservedChildToolIdentity(string MessageId, string PartId, string ToolCallId);

    private readonly record struct ObservedChildToolCallIdentity(string MessageId, string ToolCallId);

    private readonly record struct ChildTaskActivityOrder(
        DateTimeOffset? MessageCreatedAt,
        string MessageId,
        int PartOrdinal,
        string PartId);

    private readonly record struct ObservedChildToolPart(
        ObservedChildToolIdentity Identity,
        string CallId,
        ChildTaskActivityOrder Order,
        OpenCodeTaskActivitySummary? TitledSummary);

    private sealed class ChildTaskActivityOrderComparer : IComparer<ChildTaskActivityOrder>
    {
        public static ChildTaskActivityOrderComparer Instance { get; } = new();

        public int Compare(ChildTaskActivityOrder left, ChildTaskActivityOrder right)
        {
            var created = (left.MessageCreatedAt ?? DateTimeOffset.MaxValue)
                .CompareTo(right.MessageCreatedAt ?? DateTimeOffset.MaxValue);
            if (created != 0)
            {
                return created;
            }

            var message = string.Compare(left.MessageId, right.MessageId, StringComparison.Ordinal);
            if (message != 0)
            {
                return message;
            }

            var ordinal = left.PartOrdinal.CompareTo(right.PartOrdinal);
            return ordinal != 0
                ? ordinal
                : string.Compare(left.PartId, right.PartId, StringComparison.Ordinal);
        }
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
                message.CreatedAt)
            {
                SourceMessageId = message.Id,
            }))
            .OrderByDescending(activity => activity.Timestamp)
            .ToList();

        return new ReadOnlyCollection<OpenCodeToolActivity>(activities);
    }

    private static string NormalizeWorkspacePath(string path)
    {
        return OpenCodeWorkspaceIdentityComparer.Default.NormalizePath(path);
    }

    private static string NormalizeExternalServerWorkspacePath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var normalized = path.Trim();
        if (normalized == "/")
        {
            return normalized;
        }

        normalized = normalized.TrimEnd('/', '\\');
        if (normalized.Length == 0)
        {
            throw new ArgumentException("Server workspace path is invalid.", nameof(path));
        }

        return normalized;
    }

    private static bool PathsEqual(string left, string right)
    {
        return string.Equals(
            NormalizeWorkspacePath(left),
            NormalizeWorkspacePath(right),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    private bool IsSessionCatalogItemInWorkspace(OpenCodeSessionCatalogItem? item)
    {
        return item is not null
               && (string.IsNullOrWhiteSpace(item.WorkspacePath) || WorkspacePathsAreEquivalentToRequestPath(item.WorkspacePath));
    }

    private bool IsSessionInfoInWorkspace(UpstreamSessionInfo sessionInfo)
    {
        return string.IsNullOrWhiteSpace(sessionInfo.WorkspacePath)
               || WorkspacePathsAreEquivalentToRequestPath(sessionInfo.WorkspacePath);
    }

    private bool WorkspacePathsAreEquivalentToRequestPath(string workspacePath)
    {
        if (!_usesExplicitServerWorkspacePath)
        {
            return _workspaceIdentityComparer.AreEquivalent(workspacePath, _requestWorkspacePath);
        }

        return string.Equals(
            NormalizeExternalServerWorkspacePath(workspacePath),
            _requestWorkspacePath,
            StringComparison.Ordinal);
    }

    private void NotifyChanged(OpenCodeSessionChangeKind kind)
    {
        lock (_notificationSuppressionSync)
        {
            if (_notificationSuppressionCount > 0)
            {
                _suppressedNotificationKind |= kind;
                return;
            }
        }

        RecordDiagnosticTraceEvent(
            "notify",
            kind.ToString(),
            eventType: null,
            messageId: null,
            partId: null,
            deltaLength: null,
            applied: null,
            rejectReason: null,
            refreshKind: null,
            status: null,
            durationMs: null,
            messagesBefore: null,
            messagesAfter: Messages.Count,
            workBoundariesBefore: null,
            workBoundariesAfter: WorkBoundaries.Count);
        PublishObservers(_changedObservers, new OpenCodeSessionChangedEventArgs(kind));
    }

    private void BeginNotificationSuppression()
    {
        lock (_notificationSuppressionSync)
        {
            _notificationSuppressionCount++;
        }
    }

    private void EndNotificationSuppression()
    {
        OpenCodeSessionChangeKind pending = OpenCodeSessionChangeKind.None;
        lock (_notificationSuppressionSync)
        {
            if (_notificationSuppressionCount <= 0)
            {
                throw new InvalidOperationException("Runtime notification suppression is unbalanced.");
            }

            _notificationSuppressionCount--;
            if (_notificationSuppressionCount == 0)
            {
                pending = _suppressedNotificationKind;
                _suppressedNotificationKind = OpenCodeSessionChangeKind.None;
            }
        }

        if (pending != OpenCodeSessionChangeKind.None)
        {
            PublishObservers(_changedObservers, new OpenCodeSessionChangedEventArgs(pending));
        }
    }

    private void PublishObservers<TArgs>(
        List<ObserverRegistration<TArgs>> registrations,
        TArgs args)
        where TArgs : EventArgs
    {
        ObserverRegistration<TArgs>[] snapshot;
        lock (_observerRegistrationSync)
        {
            snapshot = registrations.ToArray();
        }

        foreach (var registration in snapshot)
        {
            registration.Lane.Publish(args);
        }
    }

    private void RemoveObserver<TArgs>(
        List<ObserverRegistration<TArgs>> registrations,
        EventHandler<TArgs>? handler)
        where TArgs : EventArgs
    {
        if (handler is null)
        {
            return;
        }

        ObserverRegistration<TArgs>? removed = null;
        lock (_observerRegistrationSync)
        {
            for (var index = registrations.Count - 1; index >= 0; index--)
            {
                if (!Equals(registrations[index].Handler, handler))
                {
                    continue;
                }

                removed = registrations[index];
                registrations.RemoveAt(index);
                break;
            }
        }

        removed?.Lane.Stop();
    }

    private void StopObservers()
    {
        ObserverRegistration<OpenCodeSessionChangedEventArgs>[] changed;
        ObserverRegistration<OpenCodeSessionCatalogInvalidatedEventArgs>[] catalog;
        lock (_observerRegistrationSync)
        {
            changed = _changedObservers.ToArray();
            catalog = _catalogObservers.ToArray();
            _changedObservers.Clear();
            _catalogObservers.Clear();
        }

        foreach (var registration in changed)
        {
            registration.Lane.Stop();
        }

        foreach (var registration in catalog)
        {
            registration.Lane.Stop();
        }
    }

    private void SetState(OpenCodeSessionState state, string statusText)
    {
        State = state;
        StatusText = statusText;
        RecordDiagnosticTraceEvent(
            "state",
            state.ToString(),
            eventType: null,
            messageId: null,
            partId: null,
            deltaLength: null,
            applied: null,
            rejectReason: null,
            refreshKind: null,
            status: state.ToString(),
            durationMs: null,
            messagesBefore: null,
            messagesAfter: Messages.Count,
            workBoundariesBefore: null,
            workBoundariesAfter: WorkBoundaries.Count);
    }

    private void EnsureInitialized()
    {
        EnsureActiveSession();
    }

    private void EnsureRuntimeInitialized()
    {
        if (_terminalRuntimeFailure is { } terminalFailure)
        {
            throw new InvalidOperationException(
                $"The OpenCode Runtime is terminally faulted and cannot perform further operations. {terminalFailure.Message}",
                terminalFailure);
        }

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
        ObjectDisposedException.ThrowIf(_disposed || Volatile.Read(ref _disposeStarted) != 0, this);
        if (_terminalRuntimeFailure is { } terminalFailure)
        {
            throw new InvalidOperationException(
                $"The OpenCode Runtime is terminally faulted and cannot perform further operations. {terminalFailure.Message}",
                terminalFailure);
        }
    }

    private async Task<SessionMutationLease> EnterSessionMutationAsync(CancellationToken cancellationToken)
    {
        ThrowIfTerminalBoundaryPending();
        using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _mutationAdmissionCts.Token);
        await _sessionMutationLock.WaitAsync(linkedCancellation.Token).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();
            ThrowIfTerminalBoundaryPending();
            return new SessionMutationLease(this, _sessionMutationLock, Interlocked.Read(ref _terminalGeneration));
        }
        catch
        {
            _sessionMutationLock.Release();
            throw;
        }
    }

    private void ThrowIfTerminalBoundaryPending()
    {
        if (Volatile.Read(ref _terminalBoundaryIntentCount) != 0)
        {
            throw new InvalidOperationException(
                "The OpenCode Runtime is crossing a terminal boundary and cannot admit another mutation.",
                _terminalRuntimeFailure);
        }
    }

    private sealed class SessionMutationLease(
        OpenCodeRuntimeSession? owner,
        SemaphoreSlim? semaphore,
        long terminalGeneration) : IDisposable
    {
        private SemaphoreSlim? _semaphore = semaphore;

        public static SessionMutationLease Unowned() => new(null, null, 0);

        public void ThrowIfTerminalBoundaryCrossed()
        {
            if (owner is not null
                && (terminalGeneration != Interlocked.Read(ref owner._terminalGeneration)
                    || owner._terminalRuntimeFailure is not null))
            {
                throw new InvalidOperationException(
                    "The OpenCode Runtime crossed a terminal boundary before the admitted mutation could commit.",
                    owner._terminalRuntimeFailure);
            }
        }

        public void Dispose()
        {
            Interlocked.Exchange(ref _semaphore, null)?.Release();
        }
    }

    private sealed class SubmittedPromptTurnState
    {
        private readonly List<SubmittedPromptPartSlot> _slots;
        private readonly HashSet<string> _rawMessageIds = new(StringComparer.Ordinal);

        public SubmittedPromptTurnState(long generation, string publicSubmittedMessageId, IReadOnlyList<OpenCodeMessagePart> submittedParts)
        {
            Generation = generation;
            PublicSubmittedMessageId = publicSubmittedMessageId;
            SubmitPending = true;
            _rawMessageIds.Add(publicSubmittedMessageId);
            _slots = submittedParts
                .Select((part, index) => new SubmittedPromptPartSlot(index, part))
                .ToList();
        }

        public long Generation { get; }

        public string PublicSubmittedMessageId { get; }

        public bool Accepted { get; private set; }

        public bool SubmitPending { get; private set; }

        public IReadOnlyList<SubmittedPromptPartSlot> Slots => _slots;

        public bool MatchesMessageId(string messageId)
        {
            return string.Equals(PublicSubmittedMessageId, messageId, StringComparison.Ordinal)
                || _rawMessageIds.Contains(messageId);
        }

        public int FindSlotIndex(string rawPartId)
        {
            for (var index = 0; index < _slots.Count; index++)
            {
                if (string.Equals(_slots[index].RawPartId, rawPartId, StringComparison.Ordinal))
                {
                    return index;
                }
            }

            return -1;
        }

        public int FindCompatibleUnmappedSlotIndex(OpenCodeMessagePart part)
        {
            return FindOnlyCompatibleSlotIndex(part, requireUnmapped: true);
        }

        public int FindOnlyCompatibleSlotIndex(OpenCodeMessagePart part)
        {
            return FindOnlyCompatibleSlotIndex(part, requireUnmapped: false);
        }

        public bool TrySetRawPartId(int slotIndex, string rawPartId)
        {
            if (slotIndex < 0 || slotIndex >= _slots.Count)
            {
                return false;
            }

            for (var index = 0; index < _slots.Count; index++)
            {
                if (index != slotIndex && string.Equals(_slots[index].RawPartId, rawPartId, StringComparison.Ordinal))
                {
                    return false;
                }
            }

            _slots[slotIndex].RawPartId = rawPartId;
            return true;
        }

        public void ClearRawPartId(string rawPartId)
        {
            foreach (var slot in _slots)
            {
                if (string.Equals(slot.RawPartId, rawPartId, StringComparison.Ordinal))
                {
                    slot.RawPartId = null;
                    return;
                }
            }
        }

        public void Accept()
        {
            Accepted = true;
        }

        public void MarkSubmitCompleted()
        {
            SubmitPending = false;
        }

        private int FindOnlyCompatibleSlotIndex(OpenCodeMessagePart part, bool requireUnmapped)
        {
            var matchIndex = -1;
            for (var index = 0; index < _slots.Count; index++)
            {
                if (requireUnmapped && !string.IsNullOrWhiteSpace(_slots[index].RawPartId))
                {
                    continue;
                }

                if (!IsEquivalentSubmittedPromptPart(part, _slots[index].SubmittedPart))
                {
                    continue;
                }

                if (matchIndex >= 0)
                {
                    return -1;
                }

                matchIndex = index;
            }

            return matchIndex;
        }
    }

    private sealed class SubmittedPromptPartSlot
    {
        public SubmittedPromptPartSlot(int index, OpenCodeMessagePart submittedPart)
        {
            Index = index;
            SubmittedPart = submittedPart;
        }

        public int Index { get; }

        public OpenCodeMessagePart SubmittedPart { get; }

        public string? RawPartId { get; set; }
    }

    private sealed record LiveMessageSnapshot(
        IReadOnlyList<OpenCodeMessage> Messages,
        Dictionary<string, List<string>> PartIdsByMessageId,
        OpenCodeTranscriptWindow? Window = null,
        IReadOnlyList<OpenCodeTranscriptWorkBoundary>? WorkBoundaries = null,
        bool WorkBoundaryFactsValid = true);

    private sealed record TodoItemsLoadResult(
        IReadOnlyList<OpenCodeTodoItem> Items,
        OpenCodeRuntimeRouteSupport? RouteState);

    private sealed record ChildSessionReferencesLoadResult(
        IReadOnlyList<OpenCodeSessionReference> References,
        OpenCodeRuntimeRouteSupport? SessionCatalogRouteState,
        OpenCodeRuntimeRouteSupport? ChildSessionsRouteState,
        bool StartCatalogSubscription,
        OpenCodeGlobalEventRouteObservation? RouteObservation);

    private sealed record TaskToolPartReference(
        OpenCodeMessage Message,
        OpenCodeToolMessagePart ToolPart);

    private readonly record struct InteractionResponseKey(
        string Kind,
        string SessionId,
        string RequestId,
        long RefreshGeneration,
        long RequestRevision);

    private readonly record struct InteractionRevisionState(string Fingerprint, long Revision, bool Terminal);

    private sealed class RuntimeTerminalEventException(string message, bool activeSessionDeleted) : Exception(message)
    {
        public bool ActiveSessionDeleted { get; } = activeSessionDeleted;
    }

    private readonly record struct RuntimeTerminalBoundaryExpectation(
        long? EventLoopGeneration = null,
        long? CatalogGeneration = null,
        long? RefreshGeneration = null);

    private sealed record ObserverRegistration<TArgs>(
        EventHandler<TArgs> Handler,
        BoundedSemanticObserverLane<TArgs> Lane)
        where TArgs : EventArgs;

    private sealed record AuthoritativeWorkBoundaryDocumentLoadResult(
        JsonDocument? Document,
        OpenCodeRuntimeRouteSupport? RouteState) : IDisposable
    {
        public void Dispose()
        {
            Document?.Dispose();
        }
    }

    private sealed record RuntimeDiagnosticRouteSummaryBuilder(
        string Label,
        string Status,
        double DurationMs,
        int? ItemCount,
        long? ContentLength,
        DateTimeOffset StartedAtUtc)
    {
        public OpenCodeRuntimeDiagnosticRouteSummary ToSummary()
        {
            return new OpenCodeRuntimeDiagnosticRouteSummary(Label, Status, DurationMs, ItemCount, ContentLength);
        }
    }

    private sealed class RuntimeSlowLaneDiagnosticAccumulator
    {
        private readonly object _sync = new();
        private int _maxQueuedCount;
        private int _maxInFlightCount;
        private int _limit;

        public void Record(OpenCodeSlowLaneLimiter.Lease lease)
        {
            lock (_sync)
            {
                _maxQueuedCount = Math.Max(_maxQueuedCount, Math.Max(lease.QueuedBeforeWait, lease.QueuedAfterAcquire));
                _maxInFlightCount = Math.Max(_maxInFlightCount, lease.InFlightAfterAcquire);
                _limit = lease.Limit;
            }
        }

        public RuntimeSlowLaneDiagnosticSnapshot ToSnapshot()
        {
            lock (_sync)
            {
                return new RuntimeSlowLaneDiagnosticSnapshot(_maxQueuedCount, _maxInFlightCount, _limit);
            }
        }
    }

    private sealed record RuntimeSlowLaneDiagnosticSnapshot(int MaxQueuedCount, int MaxInFlightCount, int Limit);

    private sealed record StagedContextMeasurement(
        long ByteCount,
        long EstimatedTokenCount,
        string Text,
        string? Label,
        string Mode,
        string Visibility,
        string Consume,
        string PartsFingerprint);

    private sealed record StagedContextPart(string Type, string Text, string? Label);
}

internal static class ReadOnlyCollectionExtensions
{
    public static ReadOnlyCollection<T> ToReadOnly<T>(this IEnumerable<T> items)
    {
        return new ReadOnlyCollection<T>(items.ToList());
    }
}
